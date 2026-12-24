using System;
using System.Collections.Generic;
using Godot;

namespace CityGame;

/// <summary>
/// Shapes of the rail cars, made in code when the game starts. Origin on top of the running surface under the middle of the car, front at +Z.
/// Bodies are cross sections swept along the car; windows, doors, lamps and livery are painted by shaders/rail_common.gdshaderinc from the
/// position on the body, so the numbers here and there belong together.
/// </summary>
sealed class RailMesh
{
    /// <summary>Material codes in the red channel of the vertex colour.</summary>
    public const int Shell = 0, Under = 1, Wheel = 2, Bellows = 3, Roof = 4, Step = 5, Arm = 6, Gloss = 7, Paint = 8, White = 9;

    // Per kind: body from Back to Front, start and length of the nose (99 = no nose), door centres, family (0 train, 1 monorail, 2 streetcar), lamp place (x, y).
    public readonly record struct Spec(float Back, float Front, float Nose, float NoseLen, Vector4 Doors, int Family, Vector2 Lamp);
    const float No = 99;
    public static readonly Spec[] Specs =
    {
        new(-9.75f, 9.95f, 6.1f, 3.85f, new(2.6f, -5.6f, No, No), 0, new(0.80f, 1.43f)),
        new(-10.75f, 10.75f, No, 1, new(5.9f, -5.9f, No, No), 0, default),
        new(-10.75f, 10.95f, 7.1f, 3.85f, new(3.2f, -6.0f, No, No), 0, new(0.80f, 1.43f)),
        new(-6.25f, 6.45f, 2.9f, 3.55f, new(1.2f, -3.7f, No, No), 1, new(0.62f, 0.62f)),
        new(-5.75f, 5.75f, No, 1, new(2.9f, -2.9f, No, No), 1, default),
        new(-6.25f, 6.45f, 2.9f, 3.55f, new(1.2f, -3.7f, No, No), 1, new(0.62f, 0.62f)),
        new(-4.95f, 5.2f, 3.5f, 1.7f, new(1.9f, -2.7f, No, No), 2, new(0.84f, 0.72f)),
        new(-4.2f, 4.2f, No, 1, new(1.95f, -1.95f, No, No), 2, default),
        new(-4.95f, 5.2f, 3.5f, 1.7f, new(1.9f, -2.7f, No, No), 2, new(0.84f, 0.72f)),
    };

    // Half cross sections from the bottom middle to the top middle: x, y, lowest detail that keeps the point (0 near only, 2 always), sharp corner.
    static readonly (float x, float y, int lod, bool hard)[][] Profiles =
    {
        new[] { (0f, 0.50f, 2, false), (1.26f, 0.50f, 2, true), (1.43f, 0.57f, 0, false), (1.50f, 0.74f, 1, false), (1.55f, 1.05f, 2, false), (1.55f, 1.90f, 0, false), (1.545f, 2.55f, 1, false), (1.50f, 3.05f, 2, false), (1.42f, 3.34f, 0, false), (1.27f, 3.55f, 1, false), (1.05f, 3.69f, 0, false), (0.78f, 3.78f, 2, false), (0.40f, 3.84f, 1, false), (0f, 3.86f, 2, false) },
        new[] { (0f, 0.05f, 2, false), (0.47f, 0.05f, 1, true), (0.50f, -1.10f, 1, true), (0.84f, -1.10f, 2, true), (1.03f, -0.98f, 0, false), (1.14f, -0.62f, 1, false), (1.21f, 0.0f, 0, false), (1.25f, 0.62f, 2, false), (1.25f, 1.40f, 0, false), (1.225f, 2.05f, 1, false), (1.13f, 2.60f, 2, false), (0.94f, 2.92f, 0, false), (0.68f, 3.09f, 1, false), (0.36f, 3.17f, 0, false), (0f, 3.20f, 2, false) },
        new[] { (0f, 0.17f, 2, false), (1.10f, 0.17f, 2, true), (1.25f, 0.24f, 0, false), (1.29f, 0.42f, 1, false), (1.30f, 0.95f, 2, false), (1.295f, 1.70f, 0, false), (1.28f, 2.35f, 1, false), (1.22f, 2.78f, 2, false), (1.11f, 2.99f, 0, false), (0.92f, 3.11f, 1, false), (0.60f, 3.16f, 0, false), (0f, 3.18f, 2, false) },
    };
    // Nose curves: exponents for the plan width, the part above and the part below the belt line, and the height of that line.
    static readonly (float wa, float wb, float ua, float ub, float da, float db, float belt)[] Noses = { (2.8f, 2.4f, 1.6f, 1.4f, 5f, 3f, 1.15f), (2.6f, 2.2f, 1.75f, 1.45f, 2.4f, 1.7f, 0.72f), (3.4f, 2.7f, 2.5f, 1.75f, 7f, 4f, 0.72f) };

    readonly List<Vector3> _p = new(), _n = new(); readonly List<Color> _c = new(); readonly List<int> _i = new();
    public int Triangles => _i.Count / 3;

    public static ArrayMesh Build(int kind, int lod) { var m = new RailMesh(); m.Car(kind, lod); return m.ToMesh(); }

    // ------------------------------------------------------------ primitives

    int V(Vector3 p, Vector3 n, int mat, float ao = 1, float aux = 0) { _p.Add(p); _n.Add(n); _c.Add(new Color(mat / 255f, ao, aux, 1)); return _p.Count - 1; }
    /// <summary>Counter-clockwise seen from outside; Godot wants it the other way round.</summary>
    void T(int a, int b, int c) { _i.Add(a); _i.Add(c); _i.Add(b); }
    void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int mat, float ao = 1, float aux = 0) { var n = (b - a).Cross(d - a).Normalized(); int i = V(a, n, mat, ao, aux); V(b, n, mat, ao, aux); V(c, n, mat, ao, aux); V(d, n, mat, ao, aux); T(i, i + 1, i + 2); T(i, i + 2, i + 3); }
    void Box(float x0, float y0, float z0, float x1, float y1, float z1, int mat, bool bottom = false, float ao = 1, float aux = 0)
    {
        Quad(new(x0, y0, z1), new(x1, y0, z1), new(x1, y1, z1), new(x0, y1, z1), mat, ao, aux); Quad(new(x1, y0, z0), new(x0, y0, z0), new(x0, y1, z0), new(x1, y1, z0), mat, ao, aux); Quad(new(x1, y0, z1), new(x1, y0, z0), new(x1, y1, z0), new(x1, y1, z1), mat, ao, aux); Quad(new(x0, y0, z0), new(x0, y0, z1), new(x0, y1, z1), new(x0, y1, z0), mat, ao, aux); Quad(new(x0, y1, z1), new(x1, y1, z1), new(x1, y1, z0), new(x0, y1, z0), mat, ao, aux); if (bottom) Quad(new(x0, y0, z0), new(x1, y0, z0), new(x1, y0, z1), new(x0, y0, z1), mat, ao * 0.6f, aux);
    }
    /// <summary>Box with sloping sides, for roof equipment.</summary>
    void Hood(float hx, float y0, float z0, float z1, float y1, float slope, int mat)
    {
        Vector3 a = new(-hx, y0, z1), b = new(hx, y0, z1), c = new(hx, y0, z0), d = new(-hx, y0, z0), e = new(-hx + slope, y1, z1 - slope), f = new(hx - slope, y1, z1 - slope), g = new(hx - slope, y1, z0 + slope), h = new(-hx + slope, y1, z0 + slope);
        Quad(a, b, f, e, mat); Quad(b, c, g, f, mat); Quad(c, d, h, g, mat); Quad(d, a, e, h, mat); Quad(e, f, g, h, mat);
    }
    void Bar(Vector3 a, Vector3 b, float w, int mat) { var f = (b - a).Normalized(); var r = MathF.Abs(f.Y) > 0.99f ? Vector3.Right : f.Cross(Vector3.Up).Normalized(); var u = r.Cross(f); r *= w / 2; u *= w / 2; Quad(a - r - u, b - r - u, b - r + u, a - r + u, mat); Quad(b + r - u, a + r - u, a + r + u, b + r + u, mat); Quad(a - r + u, b - r + u, b + r + u, a + r + u, mat); Quad(b - r - u, a - r - u, a + r - u, b + r - u, mat); }
    /// <summary>Wheel with its axle along x; the outer face is at x.</summary>
    void WheelAt(float x, float z, float r, float width, int seg)
    {
        float s = MathF.Sign(x), xi = x - s * width; int i0 = _p.Count;
        for (int i = 0; i <= seg; i++) { float a = MathF.Tau * i / seg; var n = new Vector3(0, MathF.Sin(a), MathF.Cos(a)); V(new(x, r + n.Y * r, z + n.Z * r), n, Wheel); V(new(xi, r + n.Y * r, z + n.Z * r), n, Wheel); }
        for (int i = 0; i < seg; i++) { int k = i0 + i * 2; if (s > 0) { T(k, k + 2, k + 3); T(k, k + 3, k + 1); } else { T(k, k + 3, k + 2); T(k, k + 1, k + 3); } }
        int c = V(new(x, r, z), new(s, 0, 0), Under); for (int i = 0; i <= seg; i++) { float a = MathF.Tau * i / seg; V(new(x, r + MathF.Sin(a) * r, z + MathF.Cos(a) * r), new(s, 0, 0), Under); } for (int i = 0; i < seg; i++) if (s > 0) T(c, c + 2 + i, c + 1 + i); else T(c, c + 1 + i, c + 2 + i);
    }

    /// <summary>Sweeps a cross section along the car and closes both ends.</summary>
    void Sweep(in Spec s, int lod)
    {
        var half = new List<(float x, float y, bool hard)>(); foreach (var (x, y, l, h) in Profiles[s.Family]) if (l >= lod) half.Add((x, y, h && lod < 2)); var nz = Noses[s.Family];
        // full outline: up the right side (+x), then down the left; sharp corners get two points so their normals stay apart
        var ring = new List<Vector2>(); var cut = new List<bool>(); void Pt(Vector2 v, bool hard) { ring.Add(v); cut.Add(false); if (hard) { ring.Add(v); cut.Add(true); } }
        foreach (var (x, y, h) in half) Pt(new(x, y), h); for (int i = half.Count - 2; i >= 1; i--) Pt(new(-half[i].x, half[i].y), half[i].hard); int m = ring.Count;
        bool nose = s.Nose < No; var at = new List<(float z, float t)> { (s.Back, 0) }; int ns = lod switch { 0 => 15, 1 => 6, _ => 3 }; if (nose) for (int i = 0; i < ns; i++) { float u = (float)i / ns, t = 1 - MathF.Pow(1 - u, 1.7f); at.Add((s.Nose + t * s.NoseLen, t)); } else at.Add((s.Front, 0));
        int i0 = _p.Count; foreach (var (z, t) in at) for (int i = 0; i < m; i++)
            {
                float w = MathF.Pow(1 - MathF.Pow(t, nz.wa), 1 / nz.wb), up = MathF.Pow(1 - MathF.Pow(t, nz.ua), 1 / nz.ub), dn = MathF.Pow(1 - MathF.Pow(t, nz.da), 1 / nz.db); var q = ring[i]; float y = q.Y > nz.belt ? nz.belt + (q.Y - nz.belt) * up : nz.belt - (nz.belt - q.Y) * dn, x = q.X * w;
                if (s.Family == 1 && y < 0.06f && MathF.Abs(q.X) > 0.1f) x = MathF.Sign(q.X) * MathF.Max(MathF.Abs(x), 0.46f); // the beam runs between the skirts
                if (s.Family == 1 && q.Y is > 0.04f and < 0.06f) y = MathF.Max(q.Y, nz.belt - (nz.belt + 1.1f) * dn); // roof of the slot, level with the skirts once they have risen above the beam
                V(new(x, y, z), Vector3.Zero, Shell);
            }
        void Face(int a, int b, int c) { var n = (_p[b] - _p[a]).Cross(_p[c] - _p[a]); _n[a] += n; _n[b] += n; _n[c] += n; T(a, b, c); }
        for (int j = 0; j < at.Count - 1; j++) for (int i = 0; i < m; i++) { int k = (i + 1) % m; if (cut[k]) continue; int a = i0 + j * m + i, b = i0 + j * m + k, c = a + m, d = b + m; Face(a, b, d); Face(a, d, c); }
        if (nose) { int tip = V(new(0, nz.belt, s.Front), Vector3.Zero, Shell), l = i0 + (at.Count - 1) * m; for (int i = 0; i < m; i++) { int k = (i + 1) % m; if (!cut[k]) Face(l + i, l + k, tip); } _n[tip] = Vector3.Back; }
        for (int i = i0; i < _p.Count; i++) _n[i] = _n[i].LengthSquared() > 1e-12f ? _n[i].Normalized() : Vector3.Up;
        // flat ends
        for (int e = 0; e < (nose ? 1 : 2); e++)
        {
            float z = e == 0 ? s.Back : s.Front; var n = new Vector3(0, 0, e == 0 ? -1 : 1); int k0 = _p.Count; for (int i = 0; i < half.Count; i++) { V(new(half[i].x, half[i].y, z), n, Under, 0.8f); V(new(-half[i].x, half[i].y, z), n, Under, 0.8f); }
            for (int i = 0; i < half.Count - 1; i++)
            {
                if (s.Family == 1 && lod < 2 && MathF.Min(half[i].y, half[i + 1].y) < 0.04f) // leave the slot for the beam open
                {
                    if (i < 3) continue; var (ax, ay, _) = half[i]; var (bx, by, _) = half[i + 1]; foreach (int k in stackalloc[] { -1, 1 }) { Vector3 q = new(k * 0.49f, ay, z), r = new(k * ax, ay, z), u = new(k * bx, by, z), v = new(k * 0.49f, by, z); if (k > 0 == (e == 1)) Quad(q, r, u, v, Under, 0.8f); else Quad(r, q, v, u, Under, 0.8f); } continue;
                }
                int a = k0 + i * 2; if (e == 1) { T(a, a + 2, a + 3); T(a, a + 3, a + 1); } else { T(a, a + 3, a + 2); T(a, a + 1, a + 3); }
            }
        }
    }

    // ------------------------------------------------------------ whole cars

    void Car(int kind, int lod)
    {
        var s = Specs[kind]; float len = RailSizes.Length[kind], back = -len / 2, front = len / 2; bool nose = s.Nose < No; Sweep(s, lod);
        // folding gangway to the next car; reaches a little past the coupling point so bends stay closed
        float gx = s.Family switch { 0 => 0.85f, 1 => 0.95f, _ => 1.12f }, g0 = s.Family switch { 0 => 0.75f, 1 => 0.12f, _ => 0.3f }, g1 = s.Family switch { 0 => 3.3f, 1 => 2.85f, _ => 2.95f };
        Box(-gx, g0, back - 0.05f, gx, g1, s.Back, Bellows); if (!nose) Box(-gx, g0, s.Front, gx, g1, front + 0.05f, Bellows);
        if (s.Family == 1) foreach (int k in stackalloc[] { -1, 1 }) for (int e = 0; e < (nose ? 1 : 2); e++) Box(MathF.Min(k * 0.52f, k * 0.92f), -0.92f, e == 0 ? back - 0.05f : s.Front, MathF.Max(k * 0.52f, k * 0.92f), 0.14f, e == 0 ? s.Back : front + 0.05f, Bellows);
        if (s.Family == 0) TrainParts(kind, s, lod); else if (s.Family == 1) MonoParts(s, lod); else TramParts(kind, s, lod);
    }

    void TrainParts(int kind, in Spec s, int lod)
    {
        float b0 = s.Back + 2.9f, b1 = s.Nose < No ? s.Nose - 1.2f : s.Front - 2.9f, end = s.Nose < No ? s.Nose - 0.6f : s.Front; if (lod == 2) { Box(-1.1f, 0.1f, s.Back + 1, 1.1f, 0.5f, end, Under); return; }
        // running gear and boxes under the floor
        foreach (float z in stackalloc[] { b0, b1 })
        {
            Box(-1.12f, 0.36f, z - 1.75f, 1.12f, 0.62f, z + 1.75f, Under); if (lod > 0) { Box(-0.8f, 0.02f, z - 1.6f, 0.8f, 0.4f, z + 1.6f, Under); continue; }
            foreach (int k in stackalloc[] { -1, 1 }) { foreach (float w in stackalloc[] { -1.15f, 1.15f }) { WheelAt(k * 0.79f, z + w, 0.44f, 0.13f, 18); Box(MathF.Min(k * 0.98f, k * 1.2f), 0.28f, z + w - 0.17f, MathF.Max(k * 0.98f, k * 1.2f), 0.62f, z + w + 0.17f, Under, true); } Bar(new(k * 1.16f, 0.3f, z - 0.45f), new(k * 1.16f, 0.56f, z + 0.4f), 0.09f, Bellows); Box(MathF.Min(k * 0.72f, k * 0.86f), 0.035f, z - 0.42f, MathF.Max(k * 0.72f, k * 0.86f), 0.11f, z + 0.42f, Under, true); }
        }
        if (lod == 0) for (float z = b0 + 2.4f; z < b1 - 2.4f; z += 2.3f) { float w = 1.0f + 0.25f * MathF.Abs(MathF.Sin(z * 2.1f)); Box(-1.22f, 0.24f, z - w, 1.22f, 0.55f, z + w, Under, true); } else Box(-1.2f, 0.26f, b0 + 2, 1.2f, 0.5f, b1 - 2, Under);
        // roof: air conditioning, engine cooler, cable duct
        Hood(0.95f, 3.74f, -1.6f, 1.9f, 4.1f, 0.14f, Roof); if (kind != 1) { Hood(1.05f, 3.7f, s.Back + 1.2f, s.Back + 5.2f, 4.16f, 0.16f, Roof); } else { Hood(0.95f, 3.74f, s.Back + 1.4f, s.Back + 4f, 4.05f, 0.14f, Roof); Hood(0.95f, 3.74f, s.Front - 4f, s.Front - 1.4f, 4.05f, 0.14f, Roof); }
        if (lod > 0) return;
        Box(-0.7f, 3.76f, s.Back + 0.4f, -0.5f, 3.9f, end - 0.2f, Roof); foreach (float z in stackalloc[] { -0.6f, 0.8f }) for (int i = 0; i < 2; i++) Disc(new(i == 0 ? -0.35f : 0.35f, 4.105f, z), 0.3f, 12, Under);
        if (kind != 1) { for (int i = 0; i < 6; i++) Box(-0.85f, 4.16f, s.Back + 1.6f + i * 0.55f, 0.85f, 4.2f, s.Back + 1.85f + i * 0.55f, Under); Bar(new(0.4f, 3.7f, s.Nose - 0.2f), new(0.4f, 4.05f, s.Nose - 0.3f), 0.05f, Under); }
        // coupler hatch lip, plough, folding steps that bridge the gap to the platform
        if (s.Nose < No) { Quad(new(-1.15f, 0.16f, s.Nose + 2.1f), new(1.15f, 0.16f, s.Nose + 2.1f), new(1.0f, 0.62f, s.Nose + 2.5f), new(-1.0f, 0.62f, s.Nose + 2.5f), Under); foreach (int k in stackalloc[] { -1, 1 }) Quad(k > 0 ? new(1.15f, 0.16f, s.Nose + 2.1f) : new(-1.2f, 0.16f, s.Nose + 0.2f), k > 0 ? new(1.2f, 0.16f, s.Nose + 0.2f) : new(-1.15f, 0.16f, s.Nose + 2.1f), k > 0 ? new(1.25f, 0.62f, s.Nose + 0.2f) : new(-1.0f, 0.62f, s.Nose + 2.5f), k > 0 ? new(1.0f, 0.62f, s.Nose + 2.5f) : new(-1.25f, 0.62f, s.Nose + 0.2f), Under); }
        Steps(s, 1.28f, 0.57f, 0.74f); Cameras(s, 1.5f, 2.75f);
    }

    void MonoParts(in Spec s, int lod)
    {
        float end = s.Nose < No ? s.Nose - 0.3f : s.Front - 0.5f; if (lod == 2) return; Hood(0.72f, 3.08f, s.Back + 0.7f, end, 3.3f, 0.16f, White); if (lod == 1) return;
        for (int i = 0; i < 4; i++) { float z = Mathf.Lerp(s.Back + 1.6f, end - 0.9f, i / 3f); Disc(new(0, 3.305f, z), 0.24f, 12, Under); } Box(-0.5f, 3.3f, s.Back + 2.2f, 0.5f, 3.33f, s.Back + 3.0f, Under); Cameras(s, 1.2f, 2.5f);
        // guide wheels just visible under the skirts
        foreach (int k in stackalloc[] { -1, 1 }) foreach (float z in stackalloc[] { s.Back + 1.4f, end - 1.4f }) { Box(MathF.Min(k * 0.42f, k * 0.5f), -0.95f, z - 0.32f, MathF.Max(k * 0.42f, k * 0.5f), -0.72f, z + 0.32f, Bellows, true); }
    }

    void TramParts(int kind, in Spec s, int lod)
    {
        float end = s.Nose < No ? s.Nose + 0.1f : s.Front - 0.25f; bool mid = s.Nose >= No; if (lod == 2) { Hood(0.98f, 3.12f, s.Back + 0.3f, end, 3.5f, 0.14f, White); if (mid) Bar(new(0, 3.5f, -0.6f), new(0, 5.55f, 0.2f), 0.09f, Arm); return; }
        // roof boxes behind a low screen
        float a = s.Back + 0.35f; if (mid) { Hood(0.98f, 3.12f, a, -1.75f, 3.52f, 0.12f, White); Hood(0.98f, 3.12f, 1.75f, end, 3.52f, 0.12f, White); } else { Hood(1.0f, 3.12f, a, a + 3.1f, 3.52f, 0.12f, White); Hood(1.0f, 3.12f, a + 3.3f, end, 3.48f, 0.12f, White); }
        if (mid) Pantograph(lod); float bz = mid ? 0 : s.Back + 1.7f; Box(-1.0f, 0.02f, bz - 1.35f, 1.0f, 0.3f, bz + 1.35f, Under); if (!mid) Box(-1.0f, 0.02f, s.Nose - 1.3f, 1.0f, 0.3f, s.Nose + 0.2f, Under); if (lod > 0) return;
        foreach (int k in stackalloc[] { -1, 1 }) foreach (float w in stackalloc[] { -0.9f, 0.9f }) { WheelAt(k * 0.79f, bz + w, 0.3f, 0.11f, 16); if (!mid) WheelAt(k * 0.79f, s.Nose - 0.55f + w * 0.65f, 0.3f, 0.11f, 16); }
        for (int i = 0; i < 3; i++) { float z = mid ? (i == 0 ? -3f : i == 1 ? 2.6f : 3.4f) : s.Back + 1.2f + i * 1.5f; Disc(new(0, 3.525f, z), 0.33f, 12, Under); } Steps(s, 1.20f, 0.3f, 0.7f); Cameras(s, 1.26f, 2.6f);
    }

    /// <summary>Half pantograph with its head at 5.6 m, the height of the wire.</summary>
    void Pantograph(int lod)
    {
        Box(-0.7f, 3.2f, -1.2f, 0.7f, 3.3f, 1.2f, Roof); if (lod == 0) foreach (int k in stackalloc[] { -1, 1 }) foreach (float z in stackalloc[] { -1f, 1f }) Box(k * 0.6f - 0.07f, 3.28f, z - 0.07f, k * 0.6f + 0.07f, 3.52f, z + 0.07f, Paint);
        Vector3 foot = new(0, 3.55f, -0.8f), knee = new(0, 4.5f, 0.95f), top = new(0, 5.5f, -0.35f); Bar(foot, knee, 0.1f, Arm); foreach (int k in stackalloc[] { -1, 1 }) { Bar(knee, top + new Vector3(k * 0.32f, 0, 0), 0.05f, Arm); if (lod == 0) { Bar(new(k * 0.6f, 3.52f, -1f), new(k * 0.6f, 3.52f, 1f), 0.06f, Arm); Bar(new(-0.6f, 3.52f, k), new(0.6f, 3.52f, k), 0.06f, Arm); Bar(new(k * 0.6f, 5.56f, -0.52f), new(k * 0.86f, 5.4f, -0.52f), 0.04f, Arm); Bar(new(k * 0.6f, 5.56f, -0.18f), new(k * 0.86f, 5.4f, -0.18f), 0.04f, Arm); } }
        foreach (float z in stackalloc[] { -0.52f, -0.18f }) Box(-0.62f, 5.55f, z - 0.03f, 0.62f, 5.6f, z + 0.03f, Arm, true); if (lod == 0) { Bar(foot + new Vector3(0.12f, 0.02f, 0.4f), knee + new Vector3(0.12f, -0.25f, -0.2f), 0.025f, Arm); Bar(new(-0.4f, 5.5f, -0.5f), new(-0.4f, 5.5f, -0.2f), 0.04f, Arm); Bar(new(0.4f, 5.5f, -0.5f), new(0.4f, 5.5f, -0.2f), 0.04f, Arm); }
    }
    /// <summary>Plates hidden under the door sills; the shader slides them out when that side opens (aux 1: +x side, 2: -x side).</summary>
    void Steps(in Spec s, float x, float y, float hw)
    {
        for (int i = 0; i < 4; i++) { float z = s.Doors[i]; if (z >= No) continue; foreach (int k in stackalloc[] { -1, 1 }) Box(MathF.Min(k * (x - 0.8f), k * x), y - 0.05f, z - hw, MathF.Max(k * (x - 0.8f), k * x), y, z + hw, Step, true, 1, (k > 0 ? 1 : 2) / 255f); }
    }
    /// <summary>Rear-view cameras in place of mirrors.</summary>
    void Cameras(in Spec s, float x, float y) { if (s.Nose >= No) return; float z = s.Nose + 0.15f; foreach (int k in stackalloc[] { -1, 1 }) { Bar(new(k * (x - 0.05f), y, z), new(k * (x + 0.16f), y + 0.02f, z - 0.03f), 0.05f, Gloss); Box(k * (x + 0.19f) - 0.05f, y - 0.05f, z - 0.16f, k * (x + 0.19f) + 0.05f, y + 0.08f, z + 0.06f, Gloss, true); } }
    void Disc(Vector3 c, float r, int seg, int mat) { int i0 = V(c, Vector3.Up, mat); for (int i = 0; i <= seg; i++) { float a = MathF.Tau * i / seg; V(c + new Vector3(MathF.Sin(a) * r, 0, MathF.Cos(a) * r), Vector3.Up, mat); } for (int i = 0; i < seg; i++) T(i0, i0 + 1 + i, i0 + 2 + i); }

    ArrayMesh ToMesh()
    {
        using var a = new Godot.Collections.Array(); a.Resize((int)Mesh.ArrayType.Max); a[(int)Mesh.ArrayType.Vertex] = _p.ToArray(); a[(int)Mesh.ArrayType.Normal] = _n.ToArray(); a[(int)Mesh.ArrayType.Color] = _c.ToArray(); a[(int)Mesh.ArrayType.Index] = _i.ToArray();
        var m = new ArrayMesh(); m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a, null, null, Mesh.ArrayFormat.FlagCompressAttributes); return m;
    }
}
