using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// Roads, tracks and transit lines of the web map as flat ribbons (map_road.gdshader). The network is cut into 2 km squares and
/// each square into layers. All casings are drawn before all fills, layer by layer, so junctions flow together the way they do on
/// paper; whatever stands on a bridge comes after everything on the ground. Roads that run on across a local junction are drawn
/// once more on top of it while traffic is shown, so their traffic has no gap there (Across, Rebuild). Meshes stay while the map is off and are renewed
/// only where something was built.
/// </summary>
public sealed partial class MapRoads : Node3D
{
    /// <summary>What a ribbon looks like; the numbers stand in the shader as well.</summary>
    enum Class { Street, Avenue, Ramp, Highway, Path, Rail, Subway, Streetcar, Line }
    enum Layer { Path, Street, Avenue, Highway, Cross, Rail, Upper, UpperCross, Thin, Count }
    static int N => W.Tiles * 2; const float Square = 2048; const int OneWay = 1, OpenA = 2, OpenB = 4, CutA = 8, CutB = 16, Jammed = 32, Bands = 64;

    City _c; readonly bool[] _dirty = new bool[N * N]; readonly MeshInstance3D[,] _mesh = new MeshInstance3D[N * N, (int)Layer.Count * 2]; readonly ShaderMaterial[] _mat = new ShaderMaterial[(int)Layer.Count * 2 + 2]; readonly MeshInstance3D[] _lines = new MeshInstance3D[2];
    SlotTexture _slots; Shader _shader; Dictionary<RoadEdge, Color> _paint = new(); int _linesFor = -1;
    /// <summary>A track that no line uses.</summary>
    static readonly Color Idle = new(0.52f, 0.55f, 0.63f);

    public void Init(City c)
    {
        _c = c; _shader = GD.Load<Shader>("res://shaders/map_road.gdshader");
        // Two numbers for each layer. Casings of the three kinds of road, their fills, traffic across junctions, then tracks, bridges, traffic across junctions on bridges, thin lines and at last the transit lines.
        int[] order = { -22, 0, -21, -18, -20, -17, -19, -16, -15, 0, -14, 0, -13, -12, -11, 0, -10, 0, -9, -8 };
        for (int i = 0; i < _mat.Length; i++) { _mat[i] = new ShaderMaterial { Shader = _shader, RenderPriority = order[i] }; _mat[i].SetShaderParameter("part", (Cased(i / 2) || i >= _mat.Length - 2) && i % 2 == 0 ? 0 : 1); } _slots = new(RoadView.DataW, RoadView.DataW, Image.Format.Rgba8, "road_state", _mat); _slots.Hold(c.Net.Slots);
        for (int i = 0; i < 2; i++) { _lines[i] = new MeshInstance3D { MaterialOverride = _mat[_mat.Length - 2 + i], CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false, ExtraCullMargin = 60 }; AddChild(_lines[i]); }
        c.Net.Changed += Mark; c.Rail.Changed += Mark; Array.Fill(_dirty, true);
    }
    static bool Cased(int layer) => layer is (int)Layer.Street or (int)Layer.Avenue or (int)Layer.Highway or (int)Layer.Upper;
    public override void _ExitTree() { if (_c == null) return; _c.Net.Changed -= Mark; _c.Rail.Changed -= Mark; _c = null; foreach (var m in _mesh) m?.Mesh?.Dispose(); _lines[0].Mesh?.Dispose(); foreach (var m in _mat) m.Dispose(); }

    void Mark(HashSet<RoadEdge> edges, HashSet<RoadNode> nodes, HashSet<int> removed, Rect2 r)
    {
        for (int z = Math.Clamp((int)(r.Position.Y / Square), 0, N - 1); z <= Math.Clamp((int)(r.End.Y / Square), 0, N - 1); z++) for (int x = Math.Clamp((int)(r.Position.X / Square), 0, N - 1); x <= Math.Clamp((int)(r.End.X / Square), 0, N - 1); x++) _dirty[z * N + x] = true;
        foreach (var n in nodes) { _dirty[SquareOf(n.P)] = true; foreach (var e in n.Edges) _dirty[SquareOf(e)] = _dirty[SquareOf(e.Other(n).P)] = true; } // how a road ends depends on its neighbors, which may be drawn with another square
    }

    // ------------------------------------------------------------ what the map asks for

    public bool Traffic { set { foreach (var m in _mat) m.SetShaderParameter("traffic", value ? 1f : 0f); } }
    public bool Parking { set { foreach (var m in _mat) m.SetShaderParameter("parking", value ? 1f : 0f); } }
    /// <summary>How full the places along every road are now, both sides alike.</summary>
    public void PushParking()
    {
        _slots.Hold(_c.Net.Slots); var _state = _slots.Bits; foreach (var e in _c.Net.Edges.Values) { int k = e.Slot * 4; if (k < 0 || k + 3 >= _state.Length) continue; _state[k] = _state[k + 1] = (byte)(Math.Clamp(_c.ParkLook(e) / 2, 0, 1) * 255); _state[k + 2] = _state[k + 3] = 0; } _slots.Push();
    }
    public bool Transit { set { foreach (var l in _lines) l.Visible = value; } }
    public void Highlight(RoadEdge e) { foreach (var m in _mat) m.SetShaderParameter("lit_slot", e?.Slot ?? -1); }

    /// <summary>Brings the meshes up to date with the city.</summary>
    public void Refresh()
    {
        _slots.Hold(_c.Net.Slots); int now = LinesNow(); if (now != _linesFor)
        {
            _linesFor = now; var was = _paint; _paint = new(); foreach (var l in _c.Lines) foreach (var w in l.Way) _paint.TryAdd(w.e, RailRenderer.LineColor(l.Paint)); Strings();
            foreach (var e in was.Keys.Concat(_paint.Keys)) if (was.GetValueOrDefault(e) != _paint.GetValueOrDefault(e)) _dirty[SquareOf(e)] = true; // thin tracks carry the colour of their line
        }
        for (int i = 0; i < _dirty.Length; i++) if (_dirty[i]) { _dirty[i] = false; Rebuild(i); }
    }
    int LinesNow() { int h = _c.Lines.Count; foreach (var l in _c.Lines) h = HashCode.Combine(h, l.Paint, l.Way.Count, l.Stops.Count, l.Way.Count > 0 ? l.Way[0].e.Id : 0, l.Way.Count > 0 ? l.Way[^1].e.Id : 0, (int)l.Length); return h; }
    static int SquareOf(RoadEdge e) => SquareOf(e.C.At(e.Length / 2));
    static int SquareOf(Vector2 p) { return Math.Clamp((int)(p.Y / Square), 0, N - 1) * N + Math.Clamp((int)(p.X / Square), 0, N - 1); }

    /// <summary>How busy every road is right now, each direction for itself, and how far its queue reaches back.</summary>
    public void PushTraffic()
    {
        _slots.Hold(_c.Net.Slots); var _state = _slots.Bits; foreach (var e in _c.Net.Edges.Values)
        {
            int k = e.Slot * 4; if (k < 0 || k + 3 >= _state.Length) continue;
            for (int w = 0; w < 2; w++)
            {
                int lanes = e.T.Lanes(w); if (lanes == 0) { _state[k + w] = 0; if (!e.T.OneWay) _state[k + 2 + w] = 0; continue; }
                float busy = _c.Busy(e, w), each = Junctions.Real * Junctions.Room / Math.Max(1, e.Length), side = e.Now.Side[w] * each, queue = Math.Max(0, e.Queue[w] - e.Now.Side[w]) * each / Math.Max(1, lanes); /* who waits for a ramp stands in the exit lane alone, one behind the other: that line is as long as it is, not a third of it */
                _state[k + w] = (byte)(Math.Clamp(City.Looks(e, busy) / 2, 0, 1) * 255); byte Long(float q) => (byte)(q * e.Length < 26 ? 0 : Math.Clamp(q, 0, 1) * 255); _state[k + 2 + w] = Long(e.T.OneWay ? queue : Math.Max(queue, side)); if (e.T.OneWay) _state[k + 3] = Long(side); /* a one-way road has no other direction: its place says how far the line in the exit lane reaches */
            }
        }
        _slots.Push();
    }

    // ------------------------------------------------------------ ribbons

    sealed class Ribbons
    {
        readonly List<float> _at = new(); public HeightField Land; public readonly List<Vector3> P = new(); public readonly List<Vector2> Uv = new(), Uv2 = new(); public readonly List<Color> Col = new(); public readonly List<float> C0 = new(), C1 = new(); public readonly List<int> I = new();

        /// <summary>One stretch from s0 to s1 along a road. wide is the half width in metres, least the smallest one in interface units.</summary>
        public void Add(RoadEdge e, float s0, float s1, Vector3 origin, Class cls, float wide, float least, int flags, Color col = default, float shift = 0, Joint a0 = default, Joint b0 = default)
        {
            float len = s1 - s0; if (len < 0.05f) return; bool deep = e.T.IsSubway; /* a tunnel is shown on the ground above it */ float Up(float s) { if (!deep) return e.HeightAt(s); var q = e.C.At(s); return Math.Max(Land.Sample(q.X, q.Y), 0); }
            // As few steps as the curve and the hills allow.
            int n = 1; if (e.C.IsArc) n = Math.Max(n, (int)MathF.Ceiling(MathF.Abs(e.C.Sweep) * len / e.Length / Math.Clamp(MathF.Sqrt(1.6f / e.C.R), 0.06f, 0.3f)));
            for (; n * 8 < len; n *= 2) { bool ok = true; for (int i = 0; i < n && ok; i++) { float a = s0 + len * i / n, b = s0 + len * (i + 1) / n, ya = Up(a), yb = Up(b); for (int k = 1; k < 4 && ok; k++) ok = MathF.Abs(Up(Mathf.Lerp(a, b, k / 4f)) - Mathf.Lerp(ya, yb, k / 4f)) < (deep ? 1f : 0.35f); } if (ok) break; }
            _at.Clear(); for (int i = 0; i <= n; i++) _at.Add(i == n ? s1 : s0 + len * i / n); if (e.C.Links != null) Along(e.C.Links, s0, s1);
            void Along(Chain l, float a, float b) { for (int i = 0; i < l.P.Length; i++) { var c = l.P[i]; float from = Math.Max(a, l.S[i]), to = Math.Min(b, l.S[i + 1]); if (to - from < 0.05f) continue; int k = c.IsArc ? (int)MathF.Ceiling((to - from) / c.R / Math.Clamp(MathF.Sqrt(1.6f / c.R), 0.06f, 0.3f)) : 1; for (int j = 0; j < k; j++) { float s = from + (to - from) * j / k; if (s > a + 0.5f && s < b - 0.5f) _at.Add(s); } } _at.Sort(); for (int i = _at.Count - 2; i > 0; i--) if (_at[i + 1] - _at[i] < 0.5f) _at.RemoveAt(i); n = _at.Count - 1; }
            // Next to a road of another width both change over a short way and meet in the middle.
            float ease = Math.Min(24, e.Length * 0.4f); bool wa = a0.Meets && MathF.Abs(a0.Wide - wide) > 0.01f, wb = b0.Meets && MathF.Abs(b0.Wide - wide) > 0.01f; if (wa && ease > s0 && ease < s1) _at.Add(ease); if (wb && e.Length - ease > s0 && e.Length - ease < s1) _at.Add(e.Length - ease); if (wa || wb) { _at.Sort(); n = _at.Count - 1; }
            int at = P.Count; for (int i = -1; i <= n + 1; i++)
            {
                // The first and last pair repeat the end of the road: the shader moves them out to make room for a round cap.
                float s = _at[Math.Clamp(i, 0, n)], ka = wa ? Math.Max(0, 1 - s / ease) : 0, kb = wb ? Math.Max(0, 1 - (e.Length - s) / ease) : 0, half = wide + (a0.Wide - wide) * ka + (b0.Wide - wide) * kb, thin = least + (a0.Least - least) * ka + (b0.Least - least) * kb, slant = i <= 0 && s0 <= 0 ? a0.Slant : i >= n && s1 >= e.Length ? b0.Slant : 0; var p = e.Pos(s) - origin; p.Y = Up(s) + 0.25f; var r = e.C.Right(s); int end = i < 0 ? -1 : i > n ? 1 : 0;
                for (int side = -1; side <= 1; side += 2) { P.Add(p); Uv.Add(new Vector2(s, e.Length)); Uv2.Add(new Vector2(half, thin)); Col.Add(col); C0.Add(r.X); C0.Add(r.Y); C0.Add(side); C0.Add(end); C1.Add((float)cls); C1.Add(e.Slot); C1.Add(flags); C1.Add(cls <= Class.Highway ? slant : shift); }
                if (i < 0) continue; int o = at + (i + 1) * 2; I.Add(o - 2); I.Add(o - 1); I.Add(o); I.Add(o - 1); I.Add(o + 1); I.Add(o);
            }
        }

        public ArrayMesh Mesh()
        {
            if (I.Count == 0) return null; using var a = new Godot.Collections.Array(); a.Resize((int)Godot.Mesh.ArrayType.Max);
            a[(int)Godot.Mesh.ArrayType.Vertex] = P.ToArray(); a[(int)Godot.Mesh.ArrayType.TexUV] = Uv.ToArray(); a[(int)Godot.Mesh.ArrayType.TexUV2] = Uv2.ToArray(); a[(int)Godot.Mesh.ArrayType.Color] = Col.ToArray(); a[(int)Godot.Mesh.ArrayType.Custom0] = C0.ToArray(); a[(int)Godot.Mesh.ArrayType.Custom1] = C1.ToArray(); a[(int)Godot.Mesh.ArrayType.Index] = I.ToArray();
            var m = new ArrayMesh(); m.AddSurfaceFromArrays(Godot.Mesh.PrimitiveType.Triangles, a, null, null, (Mesh.ArrayFormat)((long)Godot.Mesh.ArrayCustomFormat.RgbaFloat << (int)Godot.Mesh.ArrayFormat.FormatCustom0Shift | (long)Godot.Mesh.ArrayCustomFormat.RgbaFloat << (int)Godot.Mesh.ArrayFormat.FormatCustom1Shift)); return m;
        }
    }

    /// <summary>Goes by what a road can do, not by its name, so new kinds of road find their place by themselves.</summary>
    static (Class cls, Layer layer, float wide, float least) Style(RoadType t) =>
        t.Kind == RoadKind.Subway ? (Class.Subway, Layer.Thin, 0, 1.3f) : t.IsRail ? (Class.Rail, Layer.Rail, 1.2f, 1.7f) : t.IsPath ? (Class.Path, Layer.Path, 0.6f, 0.8f)
        : t.Fast ? t.Fwd + t.Back < 2 ? (Class.Ramp, Layer.Highway, t.Asphalt, 1.3f) : (Class.Highway, Layer.Highway, t.Asphalt + 0.3f, 2.1f)
        : t.Divided || t.Fwd + t.Back > 3 ? (Class.Avenue, Layer.Avenue, t.Asphalt + 0.8f, 1.8f) : (Class.Street, Layer.Street, t.Asphalt + 0.6f, t.Rank > 1 ? 1.1f : 0.75f);

    /// <summary>How a road ends on the map. Meets: another one goes on from here, and both end on the same line with the same width, so their traffic flows on without a break. Cut: no round end, because it would cover the traffic of its neighbors.</summary>
    readonly record struct Joint(bool Meets, bool Cut, float Slant, float Wide, float Least);
    static Vector2 Out(RoadEdge e, RoadNode n) => e.A == n ? e.C.Dir(0) : -e.C.Dir(e.Length);
    /// <summary>
    /// The roads that run on across a local junction, two arms each, the least important first: the bigger road ends up on top, and of two equal ones always the same, so a street does not go over one neighbor and under the next.
    /// Only what drivers may really do counts: nearly straight on, in every direction both arms have. The stem of a T, a side street that may only turn right, ramps, and a one-way road that goes on as a two-way one stay out. Where only highways and ramps meet, Next decides.
    /// </summary>
    static List<(RoadEdge a, RoadEdge b)> Across(RoadNode n)
    {
        var way = new List<(RoadEdge a, RoadEdge b)>(); var L = n.Legs; if (L.Length < 3 || L.All(l => l.E.T.Fast)) return way; var all = new List<(float k, RoadEdge a, RoadEdge b)>();
        for (int i = 0; i < L.Length; i++) for (int j = i + 1; j < L.Length; j++)
        {
            var a = L[i].E; var b = L[j].E; if (a == b || a.A == a.B || b.A == b.B || a.T.IsRamp || b.T.IsRamp || a.T.OneWay != b.T.OneWay || a.T.Merges != b.T.Merges) continue;
            bool there = L[i].CanArrive && L[j].CanLeave, back = L[j].CanArrive && L[i].CanLeave; if (!there && !back || there && !n.May(i, j) || back && !n.May(j, i)) continue;
            float k = -Out(a, n).Dot(Out(b, n)); if (k < 0.8f || L[i].At(0).DistanceTo(L[j].At(0)) >= 0.3f) continue;
            // Of two that are about as straight, the one that is the same road.
            if (a.Name == b.Name && !string.IsNullOrEmpty(a.Name)) k += 0.1f; if (Style(a.T).cls == Style(b.T).cls) k += 0.05f; all.Add((k, a, b));
        }
        foreach (var (_, a, b) in all.OrderByDescending(x => x.k)) if (!way.Exists(w => w.a == a || w.b == a || w.a == b || w.b == b)) way.Add((a, b));
        if (way.Count > 1) way = way.OrderBy(w => Math.Max((int)Style(w.a.T).cls, (int)Style(w.b.T).cls)).ThenBy(w => w.a.T.Rank + w.b.T.Rank).ThenBy(w => string.CompareOrdinal(w.a.Name, w.b.Name) < 0 ? w.a.Name : w.b.Name, StringComparer.Ordinal).ThenBy(w => Math.Min(w.a.Id, w.b.Id)).ToList(); return way;
    }
    static RoadEdge Across(RoadEdge e, RoadNode n) { foreach (var (a, b) in Across(n)) { if (a == e) return b; if (b == e) return a; } return null; }
    /// <summary>How far from the middle of a junction the other arms still lie over this one, with some to spare: from high up roads look wider than they are. It never comes near the next junction.</summary>
    static float Reach(RoadEdge e, RoadEdge on, RoadNode n)
    {
        float w = Math.Max(Style(e.T).wide, Style(on.T).wide), far = w; var d = Out(e, n);
        foreach (var l in n.Legs) { if (l.E == e || l.E == on) continue; float q = Style(l.E.T).wide, k = d.Dot(Out(l.E, n)); far = Math.Max(far, k > 0 ? (q + w * k) / Math.Max(0.15f, MathF.Sqrt(Math.Max(0, 1 - k * k))) : q + w); }
        return Math.Min(far * 1.5f + 4, e.Length * (e.Other(n).Legs.Length > 2 ? 0.5f : 1));
    }
    /// <summary>The road that goes on from e at n: the only other one there, the one straight across a local junction, or where nothing but highways and ramps meet, the straightest of its own kind. Also how many others there are, and whether all are fast.</summary>
    static RoadEdge Next(RoadEdge e, RoadNode n, out int others, out bool fast)
    {
        RoadEdge only = null, best = null; float top = 0.9f; others = 0; fast = e.T.Fast; var mine = Style(e.T).cls; var d = Out(e, n);
        foreach (var o in n.Edges)
        {
            if (o == e || Style(o.T).cls > Class.Highway) continue; others++; only = o; fast &= o.T.Fast; if (Style(o.T).cls != mine || o.T.OneWay != e.T.OneWay || e.T.OneWay && (o.A == n) == (e.A == n)) continue;
            float k = -d.Dot(Out(o, n)); if (k > top) { top = k; best = o; }
        }
        return others == 1 ? only : fast ? best : Across(e, n);
    }
    static Joint End(RoadEdge e, bool start)
    {
        var st = Style(e.T); if (st.cls > Class.Highway || e.A == e.B) return default; var n = start ? e.A : e.B; var o = Next(e, n, out int others, out bool fast); if (others == 0) return default;
        if (o != null && o.A != o.B && Next(o, n, out _, out _) == e && (start ? e.C.A : e.C.B).DistanceTo(o.A == n ? o.C.A : o.C.B) < 0.3f)
        {
            // Both ends are cut along the line that halves the angle between them. A corner sharper than 60 degrees keeps its round ends.
            float s = start ? 0 : e.Length; var on = Out(o, n) * (start ? -1 : 1); float k = e.C.Dir(s).Dot(on); if (k > 0.5f) { var so = Style(o.T); return new(true, true, -e.C.Right(s).Dot(on) / (1 + k), (st.wide + so.wide) / 2, (st.least + so.least) / 2); }
        }
        // Where highways and ramps part or come together, each begins under the others.
        return new(false, fast && e.T.OneWay && (others > 1 || o != null && Out(e, n).Dot(Out(o, n)) < -0.5f), 0, 0, 0);
    }

    void Rebuild(int square)
    {
        var o = new Vector3(square % N * Square, 0, square / N * Square); var area = new Rect2(o.X, o.Z, Square, Square); var r = new Ribbons[(int)Layer.Count]; for (int i = 0; i < r.Length; i++) r[i] = new() { Land = _c.Hf };
        var here = _c.Net.EdgesIn(area).Concat(_c.Rail.EdgesIn(area)).Where(e => SquareOf(e) == square).Select(e => (e, st: Style(e.T))).OrderBy(x => x.st.cls).ThenBy(x => x.e.T.Rank).ToList(); var up = new List<(float y, RoadEdge e, float s0, float s1, bool a, bool b)>();
        foreach (var (e, st) in here)
        {
            int one = e.T.OneWay ? OneWay : 0; if (e.Has(RoadOpt.Tram)) r[(int)Layer.Thin].Add(e, 0, e.Length, o, Class.Streetcar, 0, 1.1f, 0, _paint.GetValueOrDefault(e, Idle).SrgbToLinear());
            if (st.layer == Layer.Thin) { r[(int)Layer.Thin].Add(e, 0, e.Length, o, st.cls, st.wide, st.least, 0, _paint.GetValueOrDefault(e, Idle).SrgbToLinear()); continue; }
            var ja = End(e, true); var jb = End(e, false); r[(int)st.layer].Add(e, 0, e.Length, o, st.cls, st.wide, st.least, one | (ja.Meets ? OpenA : 0) | (jb.Meets ? OpenB : 0) | (ja.Cut ? CutA : 0) | (jb.Cut ? CutB : 0), default, 0, ja, jb); if (!e.AnyBridge || e.T.IsPath) continue;
            // Every run of the road that stands on a bridge is drawn once more, above whatever passes below.
            int n = e.Bridge.Length - 1; for (int i = 0; i <= n; i++)
            {
                if (!e.Bridge[i]) continue; int j = i; while (j < n && e.Bridge[j + 1]) j++; float s0 = Math.Max(0, (i - 0.5f) / n) * e.Length, s1 = Math.Min(1, (j + 0.5f) / n) * e.Length; up.Add((e.HeightAt((s0 + s1) / 2), e, s0, s1, s0 > 0 || e.A.Edges.Count > 1, s1 < e.Length || e.B.Edges.Count > 1)); i = j;
            }
        }
        foreach (var (_, e, s0, s1, a, b) in up.OrderBy(x => x.y)) { var st = Style(e.T); var ja = End(e, true); var jb = End(e, false); r[(int)Layer.Upper].Add(e, s0, s1, o, st.cls, st.wide, st.least, (e.T.OneWay ? OneWay : 0) | (a ? OpenA : 0) | (b ? OpenB : 0) | (s0 > 0 || ja.Cut ? CutA : 0) | (s1 < e.Length || jb.Cut ? CutB : 0), default, 0, ja, jb); }
        // Roads that run on across a local junction once more, on top of whatever ends there. Where two of them cross, the bigger one hides the other at first; then both get their traffic back, the bigger one's on top.
        var cross = new List<(RoadNode n, List<(RoadEdge a, RoadEdge b)> ways, Ribbons to)>(); var seen = new HashSet<RoadNode>();
        foreach (var e in _c.Net.EdgesIn(area)) foreach (var n in new[] { e.A, e.B })
        {
            if (n.Legs.Length < 3 || SquareOf(n.P) != square || !seen.Add(n)) continue; var ways = Across(n); if (ways.Count == 0) continue; bool high = n.Legs.Any(l => l.E.BridgeAt(l.AtStart ? 0 : l.E.Length));
            if (high && Math.Min(_c.Net.DeckOver(n.P, n.Y, 20), _c.Rail.DeckOver(n.P, n.Y, 20)) < float.MaxValue) continue; /* a junction on a bridge under another bridge: it must not show through that one */ cross.Add((n, ways, r[(int)(high ? Layer.UpperCross : Layer.Cross)]));
        }
        void Again(Ribbons to, RoadEdge e, RoadEdge on, RoadNode n, int how) { var st = Style(e.T); float far = Reach(e, on, n); bool a = e.A == n; to.Add(e, a ? 0 : e.Length - far, a ? far : e.Length, o, st.cls, st.wide, st.least, (e.T.OneWay ? OneWay : 0) | CutA | CutB | how, default, 0, End(e, true), End(e, false)); }
        foreach (var (n, ways, to) in cross) foreach (var (a, b) in ways) { Again(to, a, b, n, Jammed); Again(to, b, a, n, Jammed); }
        foreach (var (n, ways, to) in cross) if (ways.Count > 1) foreach (var (a, b) in ways) { Again(to, a, b, n, Bands); Again(to, b, a, n, Bands); }
        for (int l = 0; l < r.Length; l++)
        {
            var m = r[l].Mesh(); for (int p = 0; p < (Cased(l) ? 2 : 1); p++)
            {
                ref var mi = ref _mesh[square, l * 2 + p]; if (mi == null) { if (m == null) continue; mi = new MeshInstance3D { Position = o, MaterialOverride = _mat[l * 2 + p], CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, ExtraCullMargin = 60 }; AddChild(mi); } if (p == 0) mi.Mesh?.Dispose(); mi.Mesh = m;
            }
        }
    }

    HashSet<int> _thick = new();
    /// <summary>These lines (numbers in City.Lines) are drawn thicker than the others, which step back a little. Nothing in it: all the same.</summary>
    public void Thick(HashSet<int> lines) { if (_thick.SetEquals(lines)) return; _thick = lines; Strings(); }
    /// <summary>The transit lines in their colours, side by side where they share a street.</summary>
    void Strings()
    {
        var r = new Ribbons { Land = _c.Hf }; var on = new Dictionary<RoadEdge, List<TransitLine>>(); foreach (var l in _c.Lines) foreach (var w in l.Way) { if (!on.TryGetValue(w.e, out var list)) on[w.e] = list = new(); if (!list.Contains(l)) list.Add(l); }
        // The thick ones last, so they lie on top.
        for (int pass = 0; pass < (_thick.Count > 0 ? 2 : 1); pass++) foreach (var (e, list) in on)
        {
            var d = e.C.Dir(e.Length / 2); float side = d.X > 0.01f || MathF.Abs(d.X) <= 0.01f && d.Y > 0 ? 5.2f : -5.2f; // the same side whichever way a road was drawn
            var fat = list.Select(l => _thick.Contains(_c.Lines.IndexOf(l))).ToArray(); float all = fat.Sum(f => f ? 2f : 1f), at = 0; // a thick line takes the room of two
            for (int i = 0; i < list.Count; i++) { bool thick = fat[i]; float room = thick ? 2 : 1, mid = at + room / 2 - all / 2; at += room; if (_thick.Count > 0 && thick != (pass == 1)) continue; var ink = RailRenderer.LineColor(list[i].Paint); r.Add(e, 0, e.Length, default, Class.Line, 0, thick ? 6.8f : _thick.Count > 0 ? 2.5f : 3.4f, 0, (thick || _thick.Count == 0 ? ink : ink.Lerp(Colors.White, 0.35f)).SrgbToLinear(), mid * side); }
        }
        _lines[0].Mesh?.Dispose(); _lines[0].Mesh = _lines[1].Mesh = r.Mesh();
    }
}