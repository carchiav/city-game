using System;
using System.Collections.Generic;
using Godot;

namespace CityGame;

// What the campuses of the two high schools share: ground that follows a hillside (Core/Terraces.cs), wings with sloped rims around flat roofs, walks, drives, fields and courts.
sealed partial class Lot
{
    // ------------------------------------------------------------ ground

    Terraces.Land _g; float _k; const float Lift = 0.06f;
    /// <summary>From here on everything is drawn in meters of the map around the campus. Lays the lawn, the floors and the banks between them, and the wall around the edge.</summary>
    void Hill(Mat lawn, Func<int, Mat> floor)
    {
        _g = Terraces.Of(S.Look); _k = Terraces.Fall(S.Seed); Push(_g.Ox, 0, _g.Oz); Warped(); _snug = false; _lawn = true; var xs = _g.Xs; var zs = _g.Zs; var wall = M(Tex.Stone, 0xB9AD98); var bank = M(Tex.Grass, 0x7B8450).As(Kind.Lawn); var side = M(Tex.Concrete, 0x8F8B82);
        for (int k = 0; k < _g.Pads.Length; k++) { var p = _g.Pads[k]; float y(float x, float z) => p.At(x, z) * _k - (p.H - _g.G((p.X0 + p.X1) / 2, (p.Z0 + p.Z1) / 2)) * _k; Quad(new(p.X0, y(p.X0, p.Z1) + Lift, p.Z1), new(p.X1, y(p.X1, p.Z1) + Lift, p.Z1), new(p.X1, y(p.X1, p.Z0) + Lift, p.Z0), new(p.X0, y(p.X0, p.Z0) + Lift, p.Z0), floor(k)); }
        for (int j = 0; j + 1 < zs.Length; j++) for (int i = 0; i + 1 < xs.Length; i++)
        {
            if (_g.PadOf(i, j) >= 0) continue; Vector3 a = new(xs[i], _g.Node(i, j) * _k + Lift, zs[j]), b = new(xs[i + 1], _g.Node(i + 1, j) * _k + Lift, zs[j]), c = new(xs[i + 1], _g.Node(i + 1, j + 1) * _k + Lift, zs[j + 1]), d = new(xs[i], _g.Node(i, j + 1) * _k + Lift, zs[j + 1]); int e = i;
            // level or evenly sloping squares of a row go together
            if (MathF.Abs(a.Y - b.Y) < 0.002f && MathF.Abs(c.Y - d.Y) < 0.002f) { while (e + 2 < xs.Length && _g.PadOf(e + 1, j) < 0 && MathF.Abs(_g.Node(e + 2, j) * _k + Lift - a.Y) < 0.002f && MathF.Abs(_g.Node(e + 2, j + 1) * _k + Lift - d.Y) < 0.002f) e++; b.X = c.X = xs[e + 1]; }
            Half(d, c, b, a); i = e;
        }
        void Half(Vector3 d, Vector3 c, Vector3 b, Vector3 a) { Pick(a, c, b, a, d, c); }
        void Pick(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 q0, Vector3 q1, Vector3 q2) { var m = Of(p0, p1, p2); var n = Of(q0, q1, q2); if (MathF.Abs((p1 - p0).Cross(p2 - p0).Normalized().Dot((q1 - q0).Cross(q2 - q0).Normalized())) > 0.9999f) { Quad(q1, q2, p2, q0, m); return; } Tri(p0, p1, p2, m); Tri(q0, q1, q2, n); }
        Mat Of(Vector3 p, Vector3 q, Vector3 r) { float up = MathF.Abs((q - p).Cross(r - p).Normalized().Y); return up < 0.6f ? wall : up < 0.93f ? bank : lawn; }
        for (int i = 0; i + 1 < xs.Length; i++) { Skirt(xs[i], _g.Node(i, zs.Length - 1), xs[i + 1], _g.Node(i + 1, zs.Length - 1), zs[^1], true); Skirt(xs[i + 1], _g.Node(i + 1, 0), xs[i], _g.Node(i, 0), zs[0], true); } for (int j = 0; j + 1 < zs.Length; j++) { Skirt(zs[j + 1], _g.Node(xs.Length - 1, j + 1), zs[j], _g.Node(xs.Length - 1, j), xs[^1], false); Skirt(zs[j], _g.Node(0, j), zs[j + 1], _g.Node(0, j + 1), xs[0], false); }
        void Skirt(float u0, float h0, float u1, float h1, float at, bool alongX) { Vector3 P(float u, float y) => alongX ? new(u, y, at) : new(at, y, u); float y0 = h0 * _k + Lift, y1 = h1 * _k + Lift; Quad(P(u0, y0 - 14), P(u1, y1 - 14), P(u1, y1), P(u0, y0), side); }
    }
    float Gy(float x, float z) => _g.G(x, z) * _k;
    /// <summary>Draws around a spot on the ground, level, with x and z counted from there.</summary>
    void On(float x, float z, float yaw, Action act) { Push(x, Gy(x, z), z, yaw); act(); Pop(); }
    /// <summary>Draws on a level floor of the campus, still in meters of the map.</summary>
    void OnFloor(float x, float z, Action act) { Push(0, Gy(x, z), 0); act(); Pop(); }
    /// <summary>Draws on a sloping floor: what is put down level leans with it.</summary>
    void Lean(int pad, Action act) { var p = _g.Pads[pad]; float x = (p.X0 + p.X1) / 2, z = (p.Z0 + p.Z1) / 2, y = _g.G(x, z); Push(new Transform3D(new Vector3(1, p.Sx * _k, 0), Vector3.Up, new Vector3(0, p.Sz * _k, 1), new Vector3(0, (y - p.Sx * x - p.Sz * z) * _k, 0))); act(); Pop(); }
    void T(float x, float z, float h, int kind) => TreeOf(x + _g.Ox, z + _g.Oz, h, kind); void T(float x, float z, float a = 7, float b = 11) => Tree(x + _g.Ox, z + _g.Oz, a, b);

    // ------------------------------------------------------------ walks and drives

    static List<Vector2> Soft(IReadOnlyList<Vector2> p, float r, bool closed = false)
    {
        var l = new List<Vector2>(); int n = p.Count; for (int i = 0; i < n; i++)
        {
            if (!closed && (i == 0 || i == n - 1)) { l.Add(p[i]); continue; } var a = p[(i + n - 1) % n]; var b = p[i]; var c = p[(i + 1) % n]; float s = MathF.Min(r, MathF.Min(a.DistanceTo(b), b.DistanceTo(c)) * 0.49f); if (s < 0.3f || MathF.Abs((b - a).Normalized().Dot((c - b).Normalized())) > 0.995f) { l.Add(b); continue; } var u = b + (a - b).Normalized() * s; var v = b + (c - b).Normalized() * s; for (int k = 0; k <= 5; k++) { float t = k / 5f; l.Add(u.Lerp(b, t).Lerp(b.Lerp(v, t), t)); }
        }
        if (closed) l.Add(l[0]); return l;
    }
    /// <summary>A walk or drive that lies on the ground whatever that does. bend: how round its corners are.</summary>
    void Lane(float w, Mat m, float up, float bend, bool closed, params (float x, float z)[] pts)
    {
        var q = Soft(Array.ConvertAll(pts, p => new Vector2(p.x, p.z)), bend, closed); for (int l = 0; l < 2; l++)
        {
            if ((To & (Lod)(1 << l)) == 0) continue; var buf = l == 0 ? Near : Far; var s = new List<Vector2>(); float step = l == 0 ? 1.5f : 14; int across = l == 0 && _k != 0 ? w > 4 ? 4 : 2 : 1; for (int i = 0; i + 1 < q.Count; i++) { float d = q[i].DistanceTo(q[i + 1]); int n = _k == 0 ? 1 : Math.Max(1, (int)MathF.Ceiling(d / step)); if (l == 1 && d < 3 && i > 0 && i % 2 == 1) continue; for (int k = 0; k < n; k++) s.Add(q[i].Lerp(q[i + 1], k / (float)n)); } s.Add(q[^1]);
            int i0 = buf.Verts; for (int i = 0; i < s.Count; i++) { var d = (s[Math.Min(i + 1, s.Count - 1)] - s[Math.Max(i - 1, 0)]).Normalized(); if (closed && (i == 0 || i == s.Count - 1)) d = (s[1] - s[^2]).Normalized(); var r = new Vector2(-d.Y, d.X) * (w / 2); for (int k = 0; k <= across; k++) { var c = s[i] + r * (1 - 2f * k / across); float y = Gy(c.X, c.Y); if (l == 0 && _k != 0) { var f = d * 0.75f; var g = r / across; foreach (var q2 in stackalloc[] { c + f, c - f, c + g, c - g, c + f + g, c - f + g, c + f - g, c - f - g }) y = MathF.Max(y, Gy(q2.X, q2.Y)); } var p = X * new Vector3(c.X, y + up, c.Y); Vert(buf, p, Vector3.Up, new Vector2(p.X, -p.Z), default, m, 1, 0); } }
            for (int i = 0; i + 1 < s.Count; i++) for (int k = 0; k < across; k++) { int a = i0 + i * (across + 1) + k, b = a + across + 1; buf.Tri(a, b, b + 1); buf.Tri(a, b + 1, a + 1); }
        }
    }
    void Walk(float w, params (float x, float z)[] pts) => Lane(w, M(Tex.Concrete, 0xC4BCAC), 0.09f, 5, false, pts);
    /// <summary>The way of a car, for whoever drives there: from the front edge to the end of an aisle.</summary>
    void Drive(params (float x, float z)[] pts) => Drive(0, pts);
    /// <summary>The same with the corners rounded like those of the lane it runs on.</summary>
    void Drive(float bend, (float x, float z)[] pts)
    {
        if (bend > 0) pts = Soft(Array.ConvertAll(pts, p => new Vector2(p.x, p.z)), bend, false).ConvertAll(p => (p.X, p.Y)).ToArray();
        var l = new List<Vector3>(); for (int i = 0; i + 1 < pts.Length; i++) { Vector2 a = new(pts[i].x, pts[i].z), b = new(pts[i + 1].x, pts[i + 1].z); int n = _k == 0 ? 1 : Math.Max(1, (int)(a.DistanceTo(b) / 1.5f)); int last = 0; Add(a); for (int k = 1; k < n; k++) { float was = Gy2(a, b, last, n), next = Gy2(a, b, k + 1, n); bool bends = false; for (int j = last + 1; j <= k && !bends; j++) bends = MathF.Abs(Gy2(a, b, j, n) - Mathf.Lerp(was, next, (j - last) / (float)(k + 1 - last))) > 0.03f; if (bends || k - last >= 6) { Add(a.Lerp(b, k / (float)n)); last = k; } } } Add(new(pts[^1].x, pts[^1].z)); RouteUp(l); float Gy2(Vector2 a, Vector2 b, int k, int n) { var p = a.Lerp(b, k / (float)n); return Gy(p.X, p.Y); } void Add(Vector2 p) => l.Add(X * new Vector3(p.X, Gy(p.X, p.Y) + 0.08f, p.Y));
    }
    /// <summary>Steps down a bank, from the upper end a to the lower end b.</summary>
    void Stairs(float ax, float az, float bx, float bz, float w)
    {
        float ya = Gy(ax, az), yb = Gy(bx, bz); if (yb > ya) { (ax, bx) = (bx, ax); (az, bz) = (bz, az); (ya, yb) = (yb, ya); } if (ya - yb < 0.35f) { Lane(w, Slabs, 0.1f, 0, false, (ax, az), (bx, bz)); return; }
        var d = new Vector2(bx - ax, bz - az); float len = d.Length(), yaw = Mathf.RadToDeg(MathF.Atan2(d.X, d.Y)); int n = (int)MathF.Ceiling((ya - yb) / 0.16f); var con = M(Tex.Concrete, 0xC2BAAA); Push(ax, yb, az, yaw); float h = ya - yb; var lod = To;
        To = lod & Lod.Far; Quad(new(-w / 2, 0.1f, len), new(w / 2, 0.1f, len), new(w / 2, h + 0.1f, 0), new(-w / 2, h + 0.1f, 0), con); To = lod & Lod.Near; for (int i = 0; i < n; i++) { float y = h - h * i / n + 0.08f, z0 = len * i / n, z1 = len * (i + 1) / n; Quad(new(-w / 2, y, z1), new(w / 2, y, z1), new(w / 2, y, z0), new(-w / 2, y, z0), con); Quad(new(-w / 2, y - h / n, z1), new(w / 2, y - h / n, z1), new(w / 2, y, z1), new(-w / 2, y, z1), con.Mul(0.85f)); }
        for (int s = -1; s <= 1; s += 2) { float x = s * w / 2; Quad(new(s > 0 ? x : x - 0.25f, -1, len), new(s > 0 ? x + 0.25f : x, -1, len), new(s > 0 ? x + 0.25f : x, 0.35f, len), new(s > 0 ? x : x - 0.25f, 0.35f, len), con); Bar(new(x, h + 0.28f, 0), new(x, 0.28f, len), 0.25f, 0.4f, con, true); Railing(new(x, h + 0.1f, 0), new(x, 0.1f, len), 1.0f, DarkSteel, 1.4f); } To = lod; Pop();
    }

    // ------------------------------------------------------------ buildings

    /// <summary>The faces of a building in turn, each with its number, so that windows, doors and awnings go where they belong: x from 0 to its length, looking outwards.</summary>
    void Faces(Vector2[] p, Action<int, float> act) { for (int i = 0; i < p.Length; i++) { var a = p[i]; var b = p[(i + 1) % p.Length]; Push(OnWall(new(a.X, 0, a.Y), new(b.X, 0, b.Y))); act(i, a.DistanceTo(b)); Pop(); } }
    /// <summary>A roof that slopes up from the eaves all around and is flat and open to machines in the middle.</summary>
    void RimRoof(Vector2[] p, float y, float wide, float rise, float eave, Mat roof, Mat trim, Mat flat)
    {
        var o = Grow(p, eave); var q = Grow(p, -wide); var lod = To; float yo = y - 0.1f, top = y + rise; for (int i = 0; i < p.Length; i++) { int j = (i + 1) % p.Length; Quad(new(o[i].X, yo + 0.3f, o[i].Y), new(o[j].X, yo + 0.3f, o[j].Y), new(q[j].X, top, q[j].Y), new(q[i].X, top, q[i].Y), roof); Quad(new(o[i].X, yo, o[i].Y), new(o[j].X, yo, o[j].Y), new(o[j].X, yo + 0.3f, o[j].Y), new(o[i].X, yo + 0.3f, o[i].Y), trim); To = lod & Lod.Near; Quad(new(p[i].X, yo, p[i].Y), new(p[j].X, yo, p[j].Y), new(o[j].X, yo, o[j].Y), new(o[i].X, yo, o[i].Y), trim.Mul(0.9f)); To = lod; Quad(new(q[j].X, y + 0.2f, q[j].Y), new(q[i].X, y + 0.2f, q[i].Y), new(q[i].X, top, q[i].Y), new(q[j].X, top, q[j].Y), trim.Mul(0.8f)); }
        Cap(q, y + 0.2f, flat); Top = MathF.Max(Top, X.Origin.Y + top);
    }
    /// <summary>A flat roof with an edge.</summary>
    void EdgeRoof(Vector2[] p, float y, float edge, Mat skin, Mat wall, Mat cope) => FlatRoof(p, y, edge, skin, wall, cope, 0.35f);
    /// <summary>A band of windows between x0 and x1 on a wall, in a frame.</summary>
    void Glaze(float x0, float x1, float y0, float y1, int cols, Trim frame, Mat rim, int rows = 1, Fac f = Fac.WinDark)
    {
        Pane(x0, y0, x1, y1, 0.03f, f, frame, cols, rows); NearA(() => { Box(x0 - 0.1f, y1, 0, x1 + 0.1f, y1 + 0.12f, 0.12f, rim, Side.All); Box(x0 - 0.1f, y0 - 0.12f, 0, x1 + 0.1f, y0, 0.16f, rim, Side.All); });
    }
    /// <summary>A flat awning on thin posts over a door.</summary>
    void Awning(float cx, float w, float y, float deep, Mat m, bool posts = true) { Box(cx - w / 2, y, 0, cx + w / 2, y + 0.28f, deep, m, Side.All); if (posts) NearA(() => { foreach (float x in new[] { cx - w / 2 + 0.25f, cx + w / 2 - 0.25f }) Cyl(x, deep - 0.3f, 0, y, 0.1f, 0.1f, 8, DarkSteel, false); }); }
    void Doors(float cx, int n, uint col, Mat casing, float h = 2.4f, bool glass = true) { for (int i = 0; i < n; i++) Door(cx + (i - (n - 1) / 2f) * 1.9f, 0.02f, 1.8f, h, col, casing, true, glass); }
    /// <summary>Boxes, fans and pipes on a flat roof.</summary>
    void Machines(float x0, float z0, float x1, float z1, float y, int n) => NearA(() => { for (int i = 0; i < n; i++) { float x = R.F(x0 + 1.5f, x1 - 1.5f), z = R.F(z0 + 1.5f, z1 - 1.5f); if (R.Chance(0.7f)) AcUnit(x, y, z, R.F(1.8f, 3.2f), R.F(1, 1.7f), R.F(1.4f, 2.2f)); else Vent(x, y, z, R.F(0.5f, 1)); } });
    /// <summary>Words painted on the ground around a point, readable from the front.</summary>
    void RingWords(string t, float r, float from, float per, float size, Mat m, bool below = false) { for (int i = 0; i < t.Length; i++) { if (t[i] == ' ') continue; float a = below ? MathF.PI - from - i * per : from + i * per; Push(new Transform3D(new Basis(Vector3.Up, below ? MathF.PI - a : -a) * new Basis(Vector3.Right, -MathF.PI / 2), new Vector3(MathF.Sin(a) * r, 0, -MathF.Cos(a) * r))); Words(t[i].ToString(), 0, -size / 2, size, Sans, m, m, 0, 0.005f); Pop(); } }

    // ------------------------------------------------------------ sport

    /// <summary>Wire fence: posts, rails and a few wires.</summary>
    void Wire(float h, uint col, params (float x, float z)[] p) => NearA(() =>
    {
        var m = M(Tex.Plain, col); for (int i = 0; i + 1 < p.Length; i++) { Vector2 a = new(p[i].x, p[i].z), b = new(p[i + 1].x, p[i + 1].z); int n = Math.Max(1, (int)MathF.Round(a.DistanceTo(b) / 3.2f)); for (int k = 0; k < n; k++) { var u = a.Lerp(b, k / (float)n); var v = a.Lerp(b, (k + 1f) / n); float yu = Gy(u.X, u.Y), yv = Gy(v.X, v.Y); Bar(new(u.X, yu, u.Y), new(u.X, yu + h, u.Y), 0.07f, 0.07f, m); foreach (float q in h > 2 ? new[] { 0.1f, h * 0.35f, h * 0.68f, h } : new[] { 0.1f, h * 0.5f, h }) Bar(new(u.X, yu + q, u.Y), new(v.X, yv + q, v.Y), q == h ? 0.06f : 0.025f, q == h ? 0.06f : 0.025f, m); for (int w = 1; w < 4; w++) { var c = u.Lerp(v, w / 4f); float y = Mathf.Lerp(yu, yv, w / 4f); Bar(new(c.X, y + 0.1f, c.Y), new(c.X, y + h, c.Y), 0.02f, 0.02f, m); } } }
    });
    /// <summary>A tennis court at true size with its long side along z, on a floor.</summary>
    void Tennis(float cx, float cz, float yaw, uint inner, uint outer) => Court(cx, cz, yaw, 1, false, inner, outer);
    /// <summary>A baseball diamond: the point where the batter stands, which way second base lies (0: to the back, 90: to the right), how long the grass is to the fence.</summary>
    void Diamond(float x, float z, float yaw, float bases, float far, Mat grass, bool infield)
    {
        On(x, z, 0, () =>
        {
            float a0 = Mathf.DegToRad(yaw); Vector2 D(float r, float a) => new(MathF.Sin(a0 + a) * r, -MathF.Cos(a0 + a) * r); var dirt = M(Tex.Soil, 0xB0835C); const float q = MathF.PI / 4; var lod = To; Span<Vector3> f = stackalloc Vector3[17]; int n = 0; f[n++] = V(D(-3.5f, 0)); float skin = bases * 0.674f; var mid = D(bases * 0.62f, 0); for (int i = 0; i <= 14; i++) { float a = -q * 1.12f + i * q * 2.24f / 14; f[n++] = V(D(bases * (1.42f + 0.1f * MathF.Cos(a * 2)), a)); }
            static Vector3 V(Vector2 p, float y = 0.075f) => new(p.X, y, p.Y); var r = new Vector3[n]; for (int i = 0; i < n; i++) r[i] = f[n - 1 - i]; Poly(r, dirt); var first = D(bases, q); var third = D(bases, -q); var second = first + third;
            if (infield) { var c = (first + third) / 2; Vector3 G(Vector2 p) => V(c + (p - c) * 0.80f, 0.083f); Quad(G(Vector2.Zero), G(first), G(second), G(third), grass); Disc(c.X, c.Y, 0.09f, 2.7f, 14, dirt); }
            NearA(() => { Disc(0, 0, 0.088f, 3.9f, 16, dirt); foreach (var b in new[] { Vector2.Zero, first, second, third }) BoxC(b.X, 0.08f, b.Y, 0.45f, 0.06f, 0.45f, White); foreach (float s in new[] { -q, q }) { var e = D(far, s); var o = D(1, s + MathF.PI / 2) * 0.06f; var p0 = V(-o, 0.092f); var p1 = V(o, 0.092f); var p2 = V(e + o, 0.092f); var p3 = V(e - o, 0.092f); Quad(p0, p1, p2, p3, White); Quad(p3, p2, p1, p0, White); } });
            // the cage behind the batter and a shelter for each team
            NearA(() => { var pole = M(Tex.Plain, 0x5E6664); for (int i = 0; i < 8; i++) { float a = MathF.PI - 0.95f + i * 1.9f / 7; var p = D(9, a); Bar(new(p.X, 0, p.Y), new(p.X, 7, p.Y), 0.12f, 0.12f, pole); if (i == 7) break; var u = D(9, a + 1.9f / 7); foreach (float y in new[] { 0.2f, 1.7f, 3.4f, 5.2f, 7 }) Bar(new(p.X, y, p.Y), new(u.X, y, u.Y), 0.05f, 0.05f, pole); for (int k = 1; k < 5; k++) { var c = p.Lerp(u, k / 5f); Bar(new(c.X, 0.2f, c.Y), new(c.X, 7, c.Y), 0.02f, 0.02f, pole); } } });
            foreach (float s in new[] { -1f, 1f }) { var p = D(15, s * q) + D(6.5f, s * (q + MathF.PI / 2)); Push(p.X, 0, p.Y, -yaw - s * 45 + (s > 0 ? -90 : 90)); Box(-6, 0, -1.2f, 6, 2.3f, -1, M(Tex.Brick, 0xB9AE9C), Side.All); Box(-6, 2.3f, -1.4f, 6, 2.45f, 1.4f, M(Tex.SeamRoof, 0x2B3F5C), Side.All); NearA(() => { foreach (float x in new[] { -5.8f, 0, 5.8f }) Bar(new(x, 0, 1.2f), new(x, 2.3f, 1.2f), 0.1f, 0.1f, pole2); Box(-5.6f, 0, -0.9f, 5.6f, 0.45f, -0.4f, M(Tex.Plank, 0x9A7B56), Side.All); }); Pop(); }
        });
    }
    static readonly Mat pole2 = M(Tex.Plain, 0x5E6664);
    /// <summary>A yellow school bus, 11 m long, its nose along +z.</summary>
    void SchoolBus(float x, float z, float yaw)
    {
        Push(x, 0, z, yaw); var y = M(Tex.Plain, 0xE8A91C); Box(-1.22f, 0.55f, -5.5f, 1.22f, 3.05f, 4.1f, y, Side.All, OffWhite); Box(-1.1f, 0.55f, 4.1f, 1.1f, 1.75f, 5.5f, y, Side.All); var lod = To; To = lod & Lod.Near; for (int s = -1; s <= 1; s += 2) { Push(s * 1.23f, 0, 0, s * 90); for (int i = 0; i < 9; i++) Pane(-4.0f * 1 + i * 1.0f - (s > 0 ? 0 : 0) - 0.05f, 1.75f, -4.0f + i * 1.0f + 0.85f, 2.6f, 0.01f, Fac.WinDark, Trim.Black); foreach (float h in new[] { 1.05f, 1.55f }) Quad(new(-5.4f, h, 0.012f), new(5.4f, h, 0.012f), new(5.4f, h + 0.06f, 0.012f), new(-5.4f, h + 0.06f, 0.012f), Black); Pop(); foreach (float w in new[] { -3.4f, 4.5f }) { Push(s * 1.1f, 0.5f, w, 90); Tube(new(0, 0, -0.15f), new(0, 0, 0.15f), 0.5f, 10, Black); Pop(); } }
        Push(0, 0, 4.11f); Pane(-1.05f, 1.8f, 1.05f, 2.75f, 0.01f, Fac.WinDark, Trim.Black); Pop(); Push(0, 0, -5.51f, 180); Pane(-0.9f, 1.8f, 0.9f, 2.6f, 0.01f, Fac.WinDark, Trim.Black); Pop(); To = lod; Pop();
    }
}
