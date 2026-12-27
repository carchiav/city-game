using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Godot;

namespace CityGame;

/// <summary>
/// The simple model of a lot as plain numbers (43 bytes a corner), from which the merged mesh of a block is made.
/// </summary>
sealed class FarShape
{
    public struct Corner { public Vector3 P; public uint N, Uv, Uv2, C0, C1, C2, C3; }
    /// <summary>One wall, roof or pipe: a run of corners and indices, and how wide it is in metres.</summary>
    public readonly record struct Part(int V0, int V1, int I0, int I1, float Wide, float Area);

    public Corner[] V; public ushort[] I; public Part[] Parts;
    public float Height; public Aabb Bounds; public TreeInst[] Trees; public byte[] Front; /// <summary>Bays and drives, which are laid out anew on a bent lot, and for each tree whether it keeps to the snug outline.</summary>
    public Piece[] Pieces = Array.Empty<Piece>(); public bool[] Snug = Array.Empty<bool>(); public LotPlan Plan = LotPlan.None;
    /// <summary>Has turning blades, so it can't be merged. Has a wall that gets windows when it faces a street.</summary>
    public bool Turns, Blind;

    static uint Snorm(Vector3 n) { static uint Q(float v) => (uint)(int)MathF.Round(Math.Clamp(v, -1, 1) * 511) & 1023; return Q(n.X) | Q(n.Y) << 10 | Q(n.Z) << 20; }
    public static Vector3 Normal(uint q) { static float U(uint v) => ((int)(v << 22) >> 22) / 511f; return new Vector3(U(q), U(q >> 10), U(q >> 20)).Normalized(); }
    static uint Halves(Vector2 v) => (uint)BitConverter.HalfToUInt16Bits((Half)v.X) | (uint)BitConverter.HalfToUInt16Bits((Half)v.Y) << 16;
    public static Vector2 Pair(uint q) => new((float)BitConverter.UInt16BitsToHalf((ushort)q), (float)BitConverter.UInt16BitsToHalf((ushort)(q >> 16)));

    public static FarShape From(MeshBuf m, float height, Aabb bounds, TreeInst[] trees)
    {
        var s = new FarShape { V = new Corner[m.Verts], I = new ushort[m.Indices], Height = height, Bounds = bounds, Trees = trees };
        for (int i = 0; i < m.Verts; i++)
        {
            int k = i * 4; uint B(byte[] c) => BitConverter.ToUInt32(c, k); int flags = m.C3[k + 2]; if ((flags & 16) != 0) s.Turns = true; if ((flags & 96) != 0) s.Blind = true;
            s.V[i] = new Corner { P = m.P[i], N = Snorm(m.N[i]), Uv = Halves(m.U[i]), Uv2 = Halves(m.G[i]), C0 = B(m.C0), C1 = B(m.C1), C2 = B(m.C2), C3 = B(m.C3) };
        }
        for (int i = 0; i < m.Indices; i++) s.I[i] = (ushort)m.I[i];
        s.Parts = Split(m).ToArray(); return s;
    }

    /// <summary>The parts of a mesh. Every part was written in one go, so a triangle that starts past the last corner begins the next one.</summary>
    public static List<Part> Split(MeshBuf m)
    {
        var parts = new List<Part>(); int v0 = 0, v1 = -1, i0 = 0;
        void End(int i1)
        {
            if (v1 < v0) return; Vector3 a = m.P[v0], b = a; for (int i = v0 + 1; i <= v1; i++) { a = a.Min(m.P[i]); b = b.Max(m.P[i]); }
            float area = 0; for (int i = i0; i < i1; i += 3) area += (m.P[m.I[i + 1]] - m.P[m.I[i]]).Cross(m.P[m.I[i + 2]] - m.P[m.I[i]]).Length() * 0.5f;
            var d = b - a; float big = Math.Max(d.X, Math.Max(d.Y, d.Z)), small = Math.Min(d.X, Math.Min(d.Y, d.Z)), mid = d.X + d.Y + d.Z - big - small, wide = small < 0.02f ? mid : Math.Max(mid * 0.5f, small);
            for (int i = v0 + 1; i <= v1; i++) if (((m.C3[i * 4 + 2] ^ m.C3[v0 * 4 + 2]) & 128) != 0) { wide = 8; area = 200; break; } // no size on a straight lot, a lawn on a bent one
            bool shines = (Kind)m.C1[v0 * 4] is Kind.Sign or Kind.Lamp or Kind.Beacon or Kind.Brand; parts.Add(new Part(v0, v1 + 1, i0, i1, shines ? wide * 2.5f : wide, shines ? area * 6 : area)); // lights show at night when their size no longer does
        }
        for (int i = 0; i < m.Indices; i += 3)
        {
            int lo = Math.Min(m.I[i], Math.Min(m.I[i + 1], m.I[i + 2])), hi = Math.Max(m.I[i], Math.Max(m.I[i + 1], m.I[i + 2]));
            if (lo > v1) { End(i); v0 = lo; i0 = i; } v1 = Math.Max(v1, hi);
        }
        End(m.Indices); return parts;
    }

    /// <summary>
    /// Triangle lists for a detailed mesh seen from farther away, for the engine to pick from: each leaves out the parts that are
    /// thinner than a pixel there. The keys are twice that width because the presets allow about two pixels.
    /// </summary>
    public static Godot.Collections.Dictionary Lods(MeshBuf m)
    {
        var parts = Split(m); var lods = new Godot.Collections.Dictionary(); int before = m.Indices;
        foreach (float w in new[] { 0.07f, 0.13f, 0.25f, 0.5f })
        {
            var idx = new List<int>(before); foreach (var p in parts) if (p.Wide >= w || p.Area > p.Wide * 8 && p.Wide >= w * 0.6f) for (int i = p.I0; i < p.I1; i++) idx.Add(m.I[i]);
            if (idx.Count > before * 0.9f || idx.Count == 0) continue; before = idx.Count; lods[w * 2] = idx.ToArray();
        }
        return lods.Count > 0 ? lods : null;
    }
}
/// <summary>One lot of a block that is about to be merged.</summary>
readonly record struct FarLot(FarShape Shape, Transform3D X, Vector4 Front, Vector4 Back, Vector2 Size, Vector2 Open, float TintSeed, int Row)
{
    public readonly Outline Line = Of(Shape?.Plan ?? LotPlan.None, new(Size, Front, Back)); static Outline Of(LotPlan plan, in Outline o) => o with { Shut = plan.Shut(o) };
}

/// <summary>Merges the simple models of a block into one mesh. Runs on any thread.</summary>
static class FarBaker
{
    [ThreadStatic] static MeshBuf _out;

    /// <summary>Corners end up relative to origin (keep its height at 0). Parts that look like nothing from where small metres are a pixel are left out.</summary>
    public static ArrayMesh Bake(Vector3 origin, FarLot[] lots, float small)
    {
        var o = _out ??= new MeshBuf(); o.Clear(); bool all = small == 0; var thin = all ? new[] { new List<int>(), new List<int>() } : null;
        foreach (var l in lots)
        {
            var s = l.Shape; uint luck = Luck(l.TintSeed); int next = 0;
            foreach (var p in s.Parts)
            {
                if (!Seen(p, small)) continue; while (next < s.Pieces.Length && s.Pieces[next].Far < p.V0) next++; Piece? piece = l.Line.Bent && next < s.Pieces.Length && s.Pieces[next].Far == p.V0 ? s.Pieces[next] : null;
                o.Room(p.V1 - p.V0, p.I1 - p.I0); int at = o.Verts - p.V0;
                for (int i = p.V0; i < p.V1; i++) Corner(o, l, s.V[i], luck, origin, piece, i - p.V0);
                for (int i = p.I0; i < p.I1; i++) o.I[o.Indices++] = at + s.I[i];
                if (all) for (int k = 0; k < 2; k++) if (Seen(p, Fine[k])) for (int i = p.I0; i < p.I1; i++) thin[k].Add(at + s.I[i]);
            }
        }
        if (o.Indices == 0) return null; Godot.Collections.Dictionary lods = null;
        if (all) { lods = new(); int before = o.Indices; for (int k = 0; k < 2; k++) if (thin[k].Count > 0 && thin[k].Count < before) { lods[Fine[k] * 1.2f] = thin[k].ToArray(); before = thin[k].Count; } if (lods.Count == 0) lods = null; }
        return o.ToMesh(null, lods);
    }
    /// <summary>Steps in between for blocks that show every part, picked by the engine.</summary>
    static readonly float[] Fine = { 0.35f, 0.7f };
    static bool Seen(in FarShape.Part p, float small) => p.Area >= small * small * 4 && (p.Wide >= small * 0.6f || p.Area >= small * small * 20);

    /// <summary>Four random bytes of a building: the same sums as luck() in bld_uber.gdshader.</summary>
    static uint Luck(float tintSeed) { uint h = BitConverter.SingleToUInt32Bits(tintSeed); h = unchecked((h ^ (h >> 15)) * 2654435761u); h = unchecked((h ^ (h >> 13)) * 3266489917u); return h ^ h >> 16; }

    /// <summary>Colour bytes to light and back, with the curve the shader uses. Back goes through the square root for even steps.</summary>
    static readonly float[] Lin = Enumerable.Range(0, 256).Select(i => i / 255f).Select(c => c * (c * (c * 0.305306011f + 0.682171111f) + 0.012522878f)).ToArray(); static readonly byte[] Unlin = MakeUnlin();
    static byte[] MakeUnlin() { var b = new byte[4097]; int i = 0; for (int k = 0; k <= 4096; k++) { float v = k * k / 16777216f; while (i < 255 && Math.Abs(Lin[i + 1] - v) <= Math.Abs(Lin[i] - v)) i++; b[k] = (byte)i; } return b; }

    /// <summary>The colour of a corner on this lot, with the small drift that paint has from lot to lot. Stored at 0.8 of its brightness: white paint may go over 1.</summary>
    static uint Tint(uint c0, bool paint, bool prop, uint luck)
    {
        float r = (luck & 255) / 255f - 0.5f, g = (luck >> 8 & 255) / 255f - 0.5f, b = (luck >> 16 & 255) / 255f - 0.5f, mean = (r + g + b) / 3, all = paint ? 1 + r * 0.20f : 1 + r * 0.05f, kr = all, kg = all, kb = all; if (paint) { kr += (r - mean) * 0.09f; kg += (g - mean) * 0.06f; kb += (b - mean) * 0.10f; }
        static uint E(uint v, float k) => Unlin[(int)(MathF.Sqrt(Math.Clamp(Lin[v] * k * 0.8f, 0, 1)) * 4096 + 0.5f)]; return E(c0 & 255, kr) | E(c0 >> 8 & 255, kg) << 8 | E(c0 >> 16 & 255, kb) << 16 | (c0 >> 24 | (prop ? 128u : 0)) << 24;
    }

    /// <summary>Fits a corner to the real shape of the lot: the same steps as the near version of vertex() in bld_uber.gdshader.</summary>
    internal static void Bend(in FarLot l, uint c3, ref Vector3 p, ref Vector3 n, ref Vector2 uv, ref Vector2 g, ref float bay, ref uint c2)
    {
        int mode = (int)(c3 >> 16) & 3; if (l.Line.Plain) return; var pivot = new Vector2(((c3 & 255) / 255f - 0.5f) * l.Size.X, ((c3 >> 8 & 255) / 255f - 0.5f) * l.Size.Y);
        var pos = l.Line.Map(mode == 0 ? p.X : pivot.X, mode == 0 ? p.Z : pivot.Y, (c3 >> 16 & 128) != 0, out var jx, out var jz);
        float det = Math.Max(jx.X * jz.Y - jx.Y * jz.X, 0.02f), lx = Math.Max(jx.Length(), 0.05f); var tdir = jx / lx;
        if (mode == 0)
        {
            p.X = pos.X; p.Z = pos.Y;
            if (MathF.Abs(n.Y) > 0.9f) uv = new Vector2(p.X, -p.Z);
            else
            {
                var t = new Vector2(n.Z, -n.X).Normalized(); float stretch = (jx * t.X + jz * t.Y).Length(), bays = c3 >> 24; uv.X *= stretch;
                if (bays > 0.5f) { float m = Math.Max(1, MathF.Floor(bays * stretch + 0.5f)) / bays; g.X *= m; bay *= stretch / m; } else bay *= stretch;
            }
            n = new Vector3((jz.Y * n.X - jx.Y * n.Z) / det, n.Y, (jx.X * n.Z - jz.X * n.X) / det).Normalized(); return;
        }
        float s = Math.Clamp(Math.Min(lx, det / lx), 0.3f, 1); var side = new Vector2(-tdir.Y, tdir.X); float dx = (p.X - pivot.X) * s, dz = (p.Z - pivot.Y) * s; p.X = pos.X + tdir.X * dx + side.X * dz; p.Z = pos.Y + tdir.Y * dx + side.Y * dz;
        if (mode == 1) { if (p.Y > 0) p.Y = 0.06f + (p.Y - 0.06f) * s; uint code = c2 >> 16 & 255; c2 = c2 & 0xff00ffff | (uint)(code * MathF.Sqrt(s) + 0.5f) << 16; }
        n = new Vector3(tdir.X * n.X + side.X * n.Z, n.Y, tdir.Y * n.X + side.Y * n.Z);
    }
    /// <summary>A wall on the lot line has windows only where a street runs along it.</summary>
    static uint Blinded(in FarLot l, uint c1, uint c3) => (c3 >> 16 & 32) != 0 && l.Open.X < 0.5f || (c3 >> 16 & 64) != 0 && l.Open.Y < 0.5f ? c1 & 0xffffff00 | (uint)Kind.Surface : c1;

    /// <summary>Bends a detailed mesh for good, for one lot.</summary>
    public static void Fit(MeshBuf m, in FarLot l, List<Piece> pieces)
    {
        int next = 0; for (int i = 0; i < m.Verts; i++)
        {
            int k = i * 4; uint c1 = BitConverter.ToUInt32(m.C1, k), c2 = BitConverter.ToUInt32(m.C2, k), c3 = BitConverter.ToUInt32(m.C3, k); float bay = (c1 >> 16 & 255) / 16f; while (next < pieces.Count && pieces[next].End <= i) next++;
            if (!l.Line.Bent || next == pieces.Count || i < pieces[next].Near) Bend(l, c3, ref m.P[i], ref m.N[i], ref m.U[i], ref m.G[i], ref bay, ref c2);
            else if (pieces[next].What == Stay.Line) pieces[next].Beside(l.Line, ref m.P[i], ref m.N[i], ref m.U[i]); else pieces[next].Corner(l.Line, i - pieces[next].Near, ref m.P[i], ref m.N[i], ref m.U[i], ref m.G[i], ref bay);
            c1 = Blinded(l, c1, c3) & 0xff00ffff | (uint)Math.Clamp(bay * 16 + 0.5f, 0, 255) << 16; BitConverter.TryWriteBytes(m.C1.AsSpan(k, 4), c1); BitConverter.TryWriteBytes(m.C2.AsSpan(k, 4), c2);
        }
    }

    /// <summary>One corner of a merged mesh: bent, turned to the world, with its colour and window pattern worked out.</summary>
    static void Corner(MeshBuf o, in FarLot l, in FarShape.Corner c, uint luck, Vector3 origin, in Piece? piece, int at)
    {
        var p = c.P; var n = FarShape.Normal(c.N); var uv = FarShape.Pair(c.Uv); var g = FarShape.Pair(c.Uv2); uint c1 = Blinded(l, c.C1, c.C3), c2 = c.C2, c3 = c.C3; int flags = (int)(c3 >> 16) & 255; float bay = (c1 >> 16 & 255) / 16f; if (piece is { } own) own.Corner(l.Line, at, ref p, ref n, ref uv, ref g, ref bay); else Bend(l, c3, ref p, ref n, ref uv, ref g, ref bay, ref c2);
        // One byte from the colour, the way the wall looks within the lot and the building: it picks the lit windows.
        static uint Half(float v) => (uint)((int)MathF.Round(v * 2, MidpointRounding.AwayFromZero) + 2); uint seed = ((c.C0 & 255) * 79 + (c.C0 >> 8 & 255) * 197 + (c.C0 >> 16 & 255) * 49 + Half(n.X) * 95 + Half(n.Z) * 182 + (luck >> 24)) & 255;
        int wide = Math.Clamp((int)(bay * 256 + 0.5f), 0, 65535); c1 = c1 & 0xff00ffff | (uint)(wide >> 8) << 16; c3 = (uint)l.Row | seed << 16 | (uint)(wide & 255) << 24;
        o.Put(l.X * p - origin, l.X.Basis * n, uv, g, Tint(c.C0, (flags & 8) != 0, (flags & 4) != 0, luck), c1, c2, c3);
    }
}

/// <summary>
/// What differs between the buildings of one merged block: a table of four numbers per building that the FAR part of
/// bld_uber.gdshader reads. A change shows at once, without touching any mesh.
/// </summary>
sealed class FarRows
{
    /// <summary>Rows a block can have; the same number stands in the shader. Lots are at least 8 m by 16 m, so a 256 m block with streets holds fewer than 400.</summary>
    public const int Most = 512; static readonly StringName Lots = "lots";
    int[] _v = new int[64 * 4]; int _next, _odd, _hidden; bool _still = true; readonly Stack<int> _free = new(); public readonly ShaderMaterial Mat = BuildingFactory.NewFarMaterial();

    /// <summary>A free row, or -1 when the block is full.</summary>
    public int Take() { if (_free.Count > 0) return _free.Pop(); if (_next == Most) return -1; if (_next * 4 == _v.Length) Array.Resize(ref _v, _v.Length * 2); return _next++; }
    /// <summary>Only when no mesh on screen mentions the row any more.</summary>
    public void Give(int row) { State(row, 1, true, false, 0, 0); _free.Push(row); }

    public void Place(int row, Vector3 across, float ground)
    {
        int k = row * 4; _v[k + 1] = BitConverter.SingleToInt32Bits(ground); _v[k + 2] = (int)MathF.Round(across.X * 32767) & 0xffff | (int)MathF.Round(across.Z * 32767) << 16;
    }
    /// <summary>worn: 0 kept up, 1 a little shabby, 2 abandoned. brand: number of the shop sign, 0 to 1023. lit: 1 selected here, 2 and up by the player in seat 0 and up.</summary>
    public void State(int row, float built, bool powered, bool hidden, int lit, int worn, int brand = 0)
    {
        int k = row * 4 + 3, now = (int)(Math.Clamp(built, 0, 1) * 255 + 0.5f) | (powered ? 256 : 0) | (hidden ? 512 : 0) | (lit == 1 ? 1024 : 0) | worn << 11 | (lit > 1 ? lit - 1 << 13 : 0); if (_v[k] != 0 && Odd(_v[k])) _odd--; if (Odd(now)) _odd++; _hidden += (now >> 9 & 1) - (_v[k] >> 9 & 1); _v[k] = now; _v[k - 3] = brand;
    }
    /// <summary>Detailed models stand in for the whole block.</summary>
    public bool AllHidden => _hidden > 0 && _hidden == _next - _free.Count;
    /// <summary>Not shown as it was baked: a building site, or switched off.</summary>
    static bool Odd(int state) => (state & 255) < 255 || (state & 512) != 0;

    /// <summary>Hands the table to the graphics card, with the cheaper shader when nothing in the block is out of the ordinary.</summary>
    public void Send() { bool still = _odd == 0; if (still != _still) { _still = still; Mat.Shader = BuildingFactory.FarShader(still); } Mat.SetShaderParameter(Lots, _v.AsSpan(0, _next * 4)); }
}

/// <summary>A few background threads that make meshes. Work that is needed soon goes first.</summary>
static class Crew
{
    static BlockingCollection<Action>[] _jobs; public static int Hands { get; private set; }
    public static int Waiting => _jobs == null ? 0 : _jobs[0].Count + _jobs[1].Count;

    public static void Start()
    {
        if (_jobs != null) return; var jobs = _jobs = new[] { new BlockingCollection<Action>(), new BlockingCollection<Action>() }; Hands = Math.Clamp(System.Environment.ProcessorCount / 3, 1, 6);
        for (int i = 0; i < Hands; i++) new Thread(() => Work(jobs)) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "builder" + i }.Start();
    }
    static void Work(BlockingCollection<Action>[] jobs)
    {
        try { while (BlockingCollection<Action>.TakeFromAny(jobs, out var job) >= 0) try { job(); } catch (Exception e) { GD.PushError(e.ToString()); } }
        catch (ArgumentException) { } // both lists were closed
    }
    /// <summary>More hands while a city opens behind the loading screen. They go when it is up.</summary>
    public static void Help()
    {
        if (_jobs is not { } jobs) return; for (int i = Hands; i < Math.Min(System.Environment.ProcessorCount - 3, 14); i++) new Thread(() => { try { while (Opening.On) if (BlockingCollection<Action>.TryTakeFromAny(jobs, out var job, 50) >= 0) try { job(); } catch (Exception e) { GD.PushError(e.ToString()); } } catch (ArgumentException) { } }) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "helper" + i }.Start();
    }
    public static void Do(Action job, bool soon = false) { var j = _jobs[soon ? 0 : 1]; if (!j.IsAddingCompleted) j.Add(job); }
    public static void Stop() { if (_jobs == null) return; foreach (var j in _jobs) { j.CompleteAdding(); while (j.TryTake(out _)) { } } }
}