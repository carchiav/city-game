using System;
using System.Collections.Generic;
using Godot;

namespace CityGame;

/// <summary>Small deterministic random generator.</summary>
struct Rng
{
    uint _s;
    public Rng(int seed) { _s = (uint)seed * 2654435761u + 0x9E3779B9u; if (_s == 0) _s = 1; Next(); Next(); }
    uint Next() { _s ^= _s << 13; _s ^= _s >> 17; _s ^= _s << 5; return _s; }
    public float F() => (Next() & 0xFFFFFF) / 16777216f;
    public float F(float a, float b) => a + (b - a) * F();
    public int I(int n) => (int)(F() * n);
    /// <summary>Whole number from a to b inclusive.</summary>
    public int I(int a, int b) => a + I(b - a + 1);
    public bool Chance(float p) => F() < p;
    public float Sign() => F() < 0.5f ? -1 : 1;
    public T Pick<T>(params T[] a) => a[I(a.Length)];
}

[Flags] enum Lod { None = 0, Near = 1, Far = 2, Both = 3 }
[Flags] enum Side { Left = 1, Right = 2, Bottom = 4, Top = 8, Back = 16, Front = 32, All = 63, NoBottom = 59, Ring = 51, Open = 43 }

/// <summary>
/// A place where a parked car fits, in lot space. Drive: which of the lot's drives leads to it (BuildingFactory.Parking), or -1.
/// Along: metres from the street along that drive to the point in front of the bay.
/// </summary>
public readonly record struct ParkingSpot(Vector3 Pos, Vector3 Dir, int Drive = -1, float Along = 0);
/// <summary>Where cars stand on a lot and how they get there. Each drive is a line of points in lot space from the front edge of the lot to the end of an aisle, wide enough for a car all along.</summary>
public sealed record LotParking(ParkingSpot[] Spots, Vector3[][] Drives) { public static readonly LotParking None = new(Array.Empty<ParkingSpot>(), Array.Empty<Vector3[]>()); }

/// <summary>
/// Builds one lot into a near and a far mesh. This part holds the drawing primitives; the other parts hold
/// building parts (LotParts.cs) and the looks themselves (Lot*.cs).
/// Drawing state: X (local to lot transform), To (which meshes receive geometry), fit mode and pivot, Prop flag.
/// </summary>
sealed partial class Lot
{
    public readonly BuildingSpec S;
    public Rng R;
    /// <summary>Lot size and half size in metres.</summary>
    public readonly float D, hd; public float W, hw; /* these two shrink while a building makes room for a drive: see MakeLane */ readonly float _lotW;
    public readonly MeshBuf Near, Far;
    public readonly List<TreeInst> Trees = new();
    public readonly List<ParkingSpot> Spots = new();
    /// <summary>Top of the tallest part.</summary>
    public float Top;

    const float Ground = 0.06f;
    Transform3D X = Transform3D.Identity;
    readonly Transform3D[] _stack = new Transform3D[16]; int _sp;
    Lod To = Lod.Both;
    Fit _fit = Fit.Warp; byte _px = 128, _pz = 128; bool _prop, _rotor; int _blind;

    public Lot(BuildingSpec s, int variant, MeshBuf near, MeshBuf far)
    {
        S = s; Near = near; Far = far; near.Clear(); far.Clear(); _snug = Loose(s.Look);
        W = _lotW = s.WidthCells * 8f; D = s.DepthCells * 8f; hw = W / 2; hd = D / 2;
        R = new Rng(variant * 7919 + (int)s.Look * 104729 + s.WidthCells * 31 + s.DepthCells * 131 + s.Stage * 1009 + s.Wealth * 5003);
    }

    // ------------------------------------------------------------ state

    void Push(Transform3D t) { _stack[_sp++] = X; X = X * t; }
    void Push(float x, float y, float z, float yawDeg = 0) => Push(new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(yawDeg)), new Vector3(x, y, z)));
    void Pop() => X = _stack[--_sp];
    /// <summary>Frame on a wall: x along the wall (left to right seen from outside), y up, z outwards.</summary>
    static Transform3D OnWall(Vector3 a, Vector3 b)
    {
        var x = new Vector3(b.X - a.X, 0, b.Z - a.Z).Normalized();
        return new Transform3D(new Basis(x, Vector3.Up, x.Cross(Vector3.Up)), a);
    }

    void Warped() => _fit = Fit.Warp;
    /// <summary>What follows keeps its shape and hangs on this local point when the lot is bent.</summary>
    void Rigid(float x, float z, Fit fit = Fit.Rigid)
    {
        var p = X * new Vector3(x, 0, z); _fit = fit; _pivot = new Vector2(p.X, p.Z);
        _px = (byte)Math.Clamp((p.X / _lotW + 0.5f) * 255 + 0.5f, 0, 255); _pz = (byte)Math.Clamp((p.Z / D + 0.5f) * 255 + 0.5f, 0, 255);
    }
    (Fit, byte, byte, bool, Lod) Save() => (_fit, _px, _pz, _prop, To);
    void Load((Fit, byte, byte, bool, Lod) s) => (_fit, _px, _pz, _prop, To) = s;

    // ------------------------------------------------------------ polygons

    int Vert(MeshBuf b, Vector3 lotPos, Vector3 n, Vector2 uv, Vector2 g, in Mat m, float ao, byte bays)
        => b.Add(lotPos, n, uv, g, m, ao, _px, _pz, (byte)((int)_fit | (_prop ? 4 : 0) | (_rotor ? 16 : 0) | _blind | (_snug ? 128 : 0)), bays);

    static Vector2 AutoUv(Vector3 p, Vector3 n)
    {
        if (MathF.Abs(n.Y) > 0.9f) return new Vector2(p.X, -p.Z);
        var t = new Vector3(n.Z, 0, -n.X).Normalized(); var b = n.Cross(t);
        return new Vector2(p.Dot(t), p.Dot(b));
    }

    /// <summary>Quad seen from outside as bottom-left, bottom-right, top-right, top-left. Texture coordinates in metres.</summary>
    void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, in Mat m, float aoBottom = 1, float aoTop = 1)
        => Quad(a, b, c, d, m, default, default, 0, aoBottom, aoTop);

    /// <summary>Quad with a facade grid from g0 (bottom left) to g1 (top right).</summary>
    void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, in Mat m, Vector2 g0, Vector2 g1, int bays, float aoBottom = 1, float aoTop = 1)
    {
        a = X * a; b = X * b; c = X * c; d = X * d;
        var n = (b - a).Cross(d - a); if (n.LengthSquared() < 1e-10f) n = (c - b).Cross(d - b); n = n.Normalized();
        if ((To & Lod.Near) != 0) Emit(Near, m);
        if ((To & Lod.Far) != 0) Emit(Far, m);
        void Emit(MeshBuf buf, in Mat mm)
        {
            byte k = (byte)Math.Min(bays, 255);
            int i = Vert(buf, a, n, AutoUv(a, n), g0, mm, aoBottom, k); Vert(buf, b, n, AutoUv(b, n), new Vector2(g1.X, g0.Y), mm, aoBottom, k);
            Vert(buf, c, n, AutoUv(c, n), g1, mm, aoTop, k); Vert(buf, d, n, AutoUv(d, n), new Vector2(g0.X, g1.Y), mm, aoTop, k);
            buf.Tri(i, i + 1, i + 2); buf.Tri(i, i + 2, i + 3);
        }
    }

    /// <summary>Quad whose texture is stretched over it once (doors, signs, solar panels).</summary>
    void Decal(Vector3 a, Vector3 b, Vector3 c, Vector3 d, in Mat m, float u0 = 0, float v0 = 0, float u1 = 1, float v1 = 1)
    {
        a = X * a; b = X * b; c = X * c; d = X * d; var n = (b - a).Cross(d - a).Normalized();
        void Emit(MeshBuf buf, in Mat mm)
        {
            Span<Vector3> p = stackalloc[] { a, b, c, d }; int i0 = buf.Verts;
            for (int i = 0; i < 4; i++)
            {
                float u = i is 1 or 2 ? u1 : u0, v = i >= 2 ? v1 : v0;
                Vert(buf, p[i], n, new Vector2(u, v) * BuildingLayers.Size[(int)mm.Tex], new Vector2(u, 1 - v), mm, 1, 0);
            }
            buf.Tri(i0, i0 + 1, i0 + 2); buf.Tri(i0, i0 + 2, i0 + 3);
        }
        if ((To & Lod.Near) != 0) Emit(Near, m);
        if ((To & Lod.Far) != 0) Emit(Far, m);
    }

    /// <summary>Flat convex polygon, counter-clockwise seen from outside.</summary>
    void Poly(ReadOnlySpan<Vector3> pts, in Mat m, float ao = 1)
    {
        Span<Vector3> p = stackalloc Vector3[pts.Length];
        for (int i = 0; i < p.Length; i++) p[i] = X * pts[i];
        var n = Vector3.Zero; for (int i = 2; i < p.Length; i++) n += (p[i - 1] - p[0]).Cross(p[i] - p[0]); n = n.Normalized();
        for (int l = 0; l < 2; l++)
        {
            if ((To & (Lod)(1 << l)) == 0) continue;
            var buf = l == 0 ? Near : Far; int i0 = buf.Verts;
            for (int i = 0; i < p.Length; i++) Vert(buf, p[i], n, AutoUv(p[i], n), default, m, ao, 0);
            for (int i = 2; i < p.Length; i++) buf.Tri(i0, i0 + i - 1, i0 + i);
        }
    }
    void Tri(Vector3 a, Vector3 b, Vector3 c, in Mat m, float ao = 1) { Span<Vector3> p = stackalloc[] { a, b, c }; Poly(p, m, ao); }

    /// <summary>Box between two corners. A separate top material is optional.</summary>
    void Box(float x0, float y0, float z0, float x1, float y1, float z1, in Mat m, Side sides = Side.NoBottom, Mat? top = null, float aoBottom = 1)
    {
        if ((sides & Side.Front) != 0) Quad(new(x0, y0, z1), new(x1, y0, z1), new(x1, y1, z1), new(x0, y1, z1), m, aoBottom);
        if ((sides & Side.Back) != 0) Quad(new(x1, y0, z0), new(x0, y0, z0), new(x0, y1, z0), new(x1, y1, z0), m, aoBottom);
        if ((sides & Side.Right) != 0) Quad(new(x1, y0, z1), new(x1, y0, z0), new(x1, y1, z0), new(x1, y1, z1), m, aoBottom);
        if ((sides & Side.Left) != 0) Quad(new(x0, y0, z0), new(x0, y0, z1), new(x0, y1, z1), new(x0, y1, z0), m, aoBottom);
        if ((sides & Side.Top) != 0) Quad(new(x0, y1, z1), new(x1, y1, z1), new(x1, y1, z0), new(x0, y1, z0), top ?? m);
        if ((sides & Side.Bottom) != 0) Quad(new(x0, y0, z0), new(x1, y0, z0), new(x1, y0, z1), new(x0, y0, z1), m, 0.5f, 0.5f);
    }
    /// <summary>Box by centre (x, z), base height and size.</summary>
    void BoxC(float x, float y, float z, float w, float h, float d, in Mat m, Side sides = Side.NoBottom, Mat? top = null)
        => Box(x - w / 2, y, z - d / 2, x + w / 2, y + h, z + d / 2, m, sides, top);

    /// <summary>Level rectangle facing up.</summary>
    void Flat(float x0, float z0, float x1, float z1, float y, in Mat m, float ao = 1)
        => Quad(new(x0, y, z1), new(x1, y, z1), new(x1, y, z0), new(x0, y, z0), m, ao, ao);

    /// <summary>Square bar between two points.</summary>
    void Bar(Vector3 a, Vector3 b, float w, float h, in Mat m, bool caps = false)
    {
        var f = (b - a); float len = f.Length(); if (len < 1e-4f) return; f /= len;
        var r = MathF.Abs(f.Y) > 0.99f ? Vector3.Right : f.Cross(Vector3.Up).Normalized(); var u = r.Cross(f);
        r *= w / 2; u *= h / 2;
        Quad(a - r - u, b - r - u, b - r + u, a - r + u, m); Quad(b + r - u, a + r - u, a + r + u, b + r + u, m);
        Quad(a - r + u, b - r + u, b + r + u, a + r + u, m); Quad(b - r - u, a - r - u, a + r - u, b + r - u, m);
        if (caps) { Quad(a + r - u, a - r - u, a - r + u, a + r + u, m); Quad(b - r - u, b + r - u, b + r + u, b - r + u, m); }
    }

    /// <summary>Upright cylinder or cone with smooth sides.</summary>
    void Cyl(float x, float z, float y0, float y1, float r0, float r1, int seg, in Mat m, bool cap = true, Mat? capMat = null, float start = 0, float sweep = MathF.Tau)
    {
        var c = X * new Vector3(x, 0, z); float slope = (r0 - r1) / MathF.Max(0.01f, y1 - y0);
        bool full = sweep > 6.28f;
        for (int l = 0; l < 2; l++)
        {
            if ((To & (Lod)(1 << l)) == 0) continue;
            var buf = l == 0 ? Near : Far; int sg = l == 0 ? seg : Math.Min(seg, 8); int i0 = buf.Verts;
            for (int i = 0; i <= sg; i++)
            {
                float a = start + sweep * i / sg; var d = X.Basis * new Vector3(MathF.Sin(a), 0, MathF.Cos(a)); var n = new Vector3(d.X, slope, d.Z).Normalized();
                float u = a * MathF.Max(r0, r1);
                Vert(buf, new Vector3(c.X, X.Origin.Y + y0, c.Z) + d * r0, n, new Vector2(u, y0), default, m, 1, 0);
                Vert(buf, new Vector3(c.X, X.Origin.Y + y1, c.Z) + d * r1, n, new Vector2(u, y1), default, m, 1, 0);
            }
            for (int i = 0; i < sg; i++) { int k = i0 + i * 2; buf.Tri(k, k + 2, k + 3); if (r1 > 0.001f) buf.Tri(k, k + 3, k + 1); }
            if (cap && r1 > 0.05f && full)
            {
                var cm = capMat ?? m; int j = buf.Verts;
                for (int i = 0; i < sg; i++)
                {
                    float a = MathF.Tau * i / sg; var p = new Vector3(c.X, X.Origin.Y + y1, c.Z) + X.Basis * new Vector3(MathF.Sin(a), 0, MathF.Cos(a)) * r1;
                    Vert(buf, p, Vector3.Up, new Vector2(p.X, -p.Z), default, cm, 1, 0);
                }
                for (int i = 2; i < sg; i++) buf.Tri(j, j + i - 1, j + i);
            }
        }
    }

    /// <summary>Round pipe between two points.</summary>
    void Tube(Vector3 a, Vector3 b, float r, int seg, in Mat m)
    {
        a = X * a; b = X * b; var f = b - a; float len = f.Length(); if (len < 1e-4f) return; f /= len;
        var s = MathF.Abs(f.Y) > 0.9f ? Vector3.Right : f.Cross(Vector3.Up).Normalized(); var u = s.Cross(f);
        for (int l = 0; l < 2; l++)
        {
            if ((To & (Lod)(1 << l)) == 0) continue;
            var buf = l == 0 ? Near : Far; int i0 = buf.Verts; int sg = l == 0 ? seg : Math.Min(seg, 4);
            for (int i = 0; i <= sg; i++)
            {
                float an = MathF.Tau * i / sg; var n = s * MathF.Cos(an) + u * MathF.Sin(an);
                Vert(buf, a + n * r, n, new Vector2(an * r, 0), default, m, 1, 0); Vert(buf, b + n * r, n, new Vector2(an * r, len), default, m, 1, 0);
            }
            for (int i = 0; i < sg; i++) { int k = i0 + i * 2; buf.Tri(k, k + 1, k + 3); buf.Tri(k, k + 3, k + 2); }
        }
    }

    /// <summary>Part of a sphere, from the equator (or below) up to the pole. squash scales the height.</summary>
    void Dome(float x, float y, float z, float r, float squash, int seg, int rings, in Mat m, float from = 0)
    {
        for (int l = 0; l < 2; l++)
        {
            if ((To & (Lod)(1 << l)) == 0) continue;
            var buf = l == 0 ? Near : Far; int sg = l == 0 ? seg : Math.Min(seg, 8), rg = l == 0 ? rings : Math.Min(rings, 2); int i0 = buf.Verts;
            for (int j = 0; j <= rg; j++)
            {
                float t = Mathf.Lerp(from, MathF.PI / 2, (float)j / rg), cr = MathF.Cos(t), sy = MathF.Sin(t);
                for (int i = 0; i <= sg; i++)
                {
                    float a = MathF.Tau * i / sg; var d = new Vector3(MathF.Sin(a) * cr, sy, MathF.Cos(a) * cr);
                    var p = X * new Vector3(x + d.X * r, y + d.Y * r * squash, z + d.Z * r); var n = (X.Basis * new Vector3(d.X, d.Y / squash, d.Z)).Normalized();
                    Vert(buf, p, n, new Vector2(a * r, t * r), default, m, 1, 0);
                }
            }
            for (int j = 0; j < rg; j++) for (int i = 0; i < sg; i++)
                {
                    int k = i0 + j * (sg + 1) + i; buf.Tri(k, k + 1, k + sg + 2);
                    if (j < rg - 1) buf.Tri(k, k + sg + 2, k + sg + 1);
                }
        }
    }

    // ------------------------------------------------------------ footprints (counter-clockwise seen from above, starting front left)

    static Vector2[] Rect(float x0, float z0, float x1, float z1) => new Vector2[] { new(x0, z1), new(x1, z1), new(x1, z0), new(x0, z0) };
    static Vector2[] Chamfer(float x0, float z0, float x1, float z1, float c) => new Vector2[]
        { new(x0, z1 - c), new(x0 + c, z1), new(x1 - c, z1), new(x1, z1 - c), new(x1, z0 + c), new(x1 - c, z0), new(x0 + c, z0), new(x0, z0 + c) };
    static Vector2[] Rounded(float x0, float z0, float x1, float z1, float r, int seg)
    {
        var l = new List<Vector2>(); (float cx, float cz, float a)[] k = { (x0 + r, z1 - r, -90), (x1 - r, z1 - r, 0), (x1 - r, z0 + r, 90), (x0 + r, z0 + r, 180) };
        foreach (var (cx, cz, a) in k)
            for (int i = 0; i <= seg; i++) { float t = Mathf.DegToRad(a + 90f * i / seg); l.Add(new Vector2(cx + MathF.Sin(t) * r, cz + MathF.Cos(t) * r)); }
        return l.ToArray();
    }

    /// <summary>Polygon moved outwards by d (mitred corners).</summary>
    static Vector2[] Grow(Vector2[] p, float d)
    {
        int n = p.Length; var o = new Vector2[n];
        for (int i = 0; i < n; i++)
        {
            var e0 = (p[i] - p[(i + n - 1) % n]).Normalized(); var e1 = (p[(i + 1) % n] - p[i]).Normalized();
            var n0 = new Vector2(-e0.Y, e0.X); var n1 = new Vector2(-e1.Y, e1.X);
            var m = n0 + n1; float k = 2f / MathF.Max(0.3f, m.LengthSquared());
            o[i] = p[i] + m * (d * k);
        }
        return o;
    }

    /// <summary>Walls around a footprint with a facade grid. bayWidth 0 = plain wall. regrid lets the shader change the bay count on stretched walls.</summary>
    void Walls(Vector2[] p, float y0, float y1, Mat m, float bayWidth = 0, int floors = 1, bool regrid = false, int skipEdge = -1, float aoTop = 1)
    {
        for (int i = 0; i < p.Length; i++)
            if (i != skipEdge) Wall(new Vector3(p[i].X, y0, p[i].Y), new Vector3(p[(i + 1) % p.Length].X, y0, p[(i + 1) % p.Length].Y), y1, m, bayWidth, floors, regrid, aoTop);
    }

    /// <summary>One wall from a to b (left to right seen from outside). Returns the number of bays.</summary>
    int Wall(Vector3 a, Vector3 b, float y1, Mat m, float bayWidth = 0, int floors = 1, bool regrid = false, float aoTop = 1)
    {
        float len = new Vector2(b.X - a.X, b.Z - a.Z).Length();
        Vector3 c = new(b.X, y1, b.Z), d = new(a.X, y1, a.Z);
        if (bayWidth <= 0 || len < bayWidth * 0.55f || m.Kind != Kind.Facade) { if (m.Kind == Kind.Facade) m.Kind = Kind.Surface; Quad(a, b, c, d, m, 1, aoTop); return 0; }
        int n = Math.Max(1, (int)MathF.Round(len / bayWidth));
        m.Bay = len / n; m.Floor = (y1 - a.Y) / floors;
        Quad(a, b, c, d, m, Vector2.Zero, new Vector2(n, floors), regrid ? n : 0, 1, aoTop);
        return n;
    }

    /// <summary>Wall on a lot line: plain, but the shader gives it windows when that side of the lot faces a street. Elsewhere simply plain.</summary>
    void Blind(Vector3 a, Vector3 b, float y1, Mat m, Fac style, Trim frame, float bay, int floors)
    {
        float x = (X * ((a + b) / 2)).X; if (_lane != 0 && MathF.Abs(x - _lane * (_lotW / 2 - _laneW)) < 0.3f) { Wall(a, b, y1, m.Facade(style, frame), bay, Math.Max(1, floors), true); return; } // looks onto the drive
        if (MathF.Abs(x) < _lotW / 2 - 0.4f) { Wall(a, b, y1, m); return; }
        _blind = x < 0 ? 32 : 64; Wall(a, b, y1, m.Facade(style, frame), bay, Math.Max(1, floors), true); _blind = 0;
    }

    /// <summary>Level polygon facing up (any simple outline).</summary>
    void Cap(Vector2[] p, float y, in Mat m, bool down = false)
    {
        var idx = new List<int>(); for (int i = 0; i < p.Length; i++) idx.Add(i);
        var tris = new List<int>(); int guard = 0;
        static float Area(Vector2 a, Vector2 b, Vector2 c) => (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
        while (idx.Count > 2 && guard++ < 400)
        {
            bool cut = false;
            for (int i = 0; i < idx.Count; i++)
            {
                int ia = idx[(i + idx.Count - 1) % idx.Count], ib = idx[i], ic = idx[(i + 1) % idx.Count];
                Vector2 a = p[ia], b = p[ib], c = p[ic];
                if (Area(a, b, c) > -1e-5f) continue; // z points down on screen, so outlines run clockwise in (x, z)
                bool ok = true;
                foreach (int k in idx) { if (k == ia || k == ib || k == ic) continue; var q = p[k]; if (Area(a, b, q) < 0 && Area(b, c, q) < 0 && Area(c, a, q) < 0) { ok = false; break; } }
                if (!ok) continue;
                tris.Add(ia); tris.Add(ib); tris.Add(ic); idx.RemoveAt(i); cut = true; break;
            }
            if (!cut) { idx.RemoveAt(0); }
        }
        var n = down ? Vector3.Down : Vector3.Up;
        for (int l = 0; l < 2; l++)
        {
            if ((To & (Lod)(1 << l)) == 0) continue;
            var buf = l == 0 ? Near : Far; int i0 = buf.Verts;
            foreach (var v in p) { var q = X * new Vector3(v.X, y, v.Y); Vert(buf, q, n, new Vector2(q.X, -q.Z), default, m, 1, 0); }
            for (int i = 0; i < tris.Count; i += 3)
                if (down) buf.Tri(i0 + tris[i], i0 + tris[i + 2], i0 + tris[i + 1]); else buf.Tri(i0 + tris[i], i0 + tris[i + 1], i0 + tris[i + 2]);
        }
    }

    /// <summary>A band that sticks out of a footprint: cornices, plinths, floor slabs, parapet caps. inner is how far it reaches back over the wall top.</summary>
    void Band(Vector2[] p, float y0, float y1, float outBy, in Mat m, float inner = 0, bool under = true, int onlyEdge = -1)
    {
        var o = Grow(p, outBy); var inr = inner > 0 ? Grow(p, -inner) : p;
        for (int i = 0; i < p.Length; i++)
        {
            if (onlyEdge >= 0 && i != onlyEdge) continue;
            int j = (i + 1) % p.Length;
            Vector3 V(Vector2 v, float y) => new(v.X, y, v.Y);
            Quad(V(o[i], y0), V(o[j], y0), V(o[j], y1), V(o[i], y1), m);
            Quad(V(o[i], y1), V(o[j], y1), V(inr[j], y1), V(inr[i], y1), m);
            if (under) Quad(V(p[i], y0), V(p[j], y0), V(o[j], y0), V(o[i], y0), m, 0.6f, 0.6f);
        }
    }
}
