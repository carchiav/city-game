using System;
using System.Collections.Generic;
using Godot;

namespace CityGame;

// Landmarks of San Diego, second part: the hotel, the ships, Balboa Park, the coaster, the depot, the ballpark, the convention center and the county building.
sealed partial class Lot
{
    // ------------------------------------------------------------ helpers

    /// <summary>Outline of an opening with a round head, in a wall frame: bottom left, bottom right, then over the arch back to the left.</summary>
    static Vector2[] ArchB(float cx, float y0, float w, float spring, float rise, int seg)
    {
        var p = new Vector2[seg + 3]; p[0] = new(cx - w / 2, y0); p[1] = new(cx + w / 2, y0); for (int i = 0; i <= seg; i++) { float a = MathF.PI * i / seg; p[2 + i] = new(cx + MathF.Cos(a) * w / 2, spring + MathF.Sin(a) * rise); } return p;
    }
    /// <summary>A flat window of any convex outline in a wall frame, with the grid of a facade.</summary>
    void FacPolyB(Vector2[] p, float z, Mat m, float bay, float floor, Vector2 from)
    {
        m.Bay = bay; m.Floor = floor; var n = (X.Basis * new Vector3(0, 0, 1)).Normalized(); var cell = new Vector2(R.I(12), R.I(12));
        for (int l = 0; l < 2; l++) { if ((To & (Lod)(1 << l)) == 0) continue; var b = l == 0 ? Near : Far; int i0 = b.Verts; foreach (var q in p) { var v = X * new Vector3(q.X, q.Y, z); Vert(b, v, n, AutoUv(v, n), new Vector2((q.X - from.X) / bay, (q.Y - from.Y) / floor) + cell, m, 1, 0); } for (int i = 2; i < p.Length; i++) b.Tri(i0, i0 + i - 1, i0 + i); }
    }
    /// <summary>Round-headed glass: cols by rows panes over the whole height.</summary>
    void ArchPaneB(float cx, float y0, float w, float spring, float rise, float z, Fac f, Trim t, int cols = 1, int rows = 1, int seg = 10) => FacPolyB(ArchB(cx, y0, w, spring, rise, seg), z, Glass.Facade(f, t), w / cols, (spring + rise - y0) / rows, new(cx - w / 2, y0));
    /// <summary>Molding around a round-headed opening: t wide, standing out by o.</summary>
    void RimB(float cx, float y0, float w, float spring, float rise, float z, float t, float o, Mat m, int seg = 10)
    {
        var p = ArchB(cx, y0, w, spring, rise, seg); var q = ArchB(cx, y0, w + t * 2, spring, rise + t, seg); int n = p.Length; Vector3 V(Vector2 a, float d) => new(a.X, a.Y, z + d);
        for (int i = 1; i < n; i++) { int j = (i + 1) % n; Quad(V(p[i], o), V(q[i], o), V(q[j], o), V(p[j], o), m); Quad(V(q[i], o), V(q[i], 0), V(q[j], 0), V(q[j], o), m); Quad(V(p[i], 0), V(p[i], o), V(p[j], o), V(p[j], 0), m); }
    }
    /// <summary>A wall in a wall frame with real openings. d is how thick it is, back draws the other side too (an arcade one walks through).</summary>
    void HoleWallB(float x0, float x1, float y0, float y1, float z, Mat wall, float d, bool back, params (float cx, float w, float yb, float spring, float rise)[] holes)
    {
        var lod = To; Stop(new Vector3(x0, y0, z), new Vector3(x1, y0, z), y1);
        for (int l = 0; l < 2; l++)
        {
            To = lod & (l == 0 ? Lod.Near : Lod.Far); if (To == 0) continue; int seg = l == 0 ? 10 : 4;
            for (int s = 0; s < (back ? 2 : 1); s++)
            {
                void F(float ax, float ay, float bx, float by, float cx, float cy, float dx, float dy) { if (s == 0) Quad(new(ax, ay, z), new(bx, by, z), new(cx, cy, z), new(dx, dy, z), wall); else Quad(new(bx, by, z - d), new(ax, ay, z - d), new(dx, dy, z - d), new(cx, cy, z - d), wall); }
                float at = x0; foreach (var (cx, w, yb, spring, rise) in holes)
                {
                    float a = cx - w / 2, b = cx + w / 2; if (a > at + 0.001f) F(at, y0, a, y0, a, y1, at, y1); if (yb > y0 + 0.01f) F(a, y0, b, y0, b, yb, a, yb); at = b;
                    for (int i = 0; i < seg; i++) { float t = MathF.PI * (1 - i / (float)seg), u = MathF.PI * (1 - (i + 1) / (float)seg); float ax = cx + MathF.Cos(t) * w / 2, ay = spring + MathF.Sin(t) * rise, bx = cx + MathF.Cos(u) * w / 2, by = spring + MathF.Sin(u) * rise; F(ax, ay, bx, by, bx, y1, ax, y1); if (s == 0) Quad(new(ax, ay, z - d), new(bx, by, z - d), new(bx, by, z), new(ax, ay, z), wall, 0.8f, 0.8f); }
                    if (s == 0) { Quad(new(a, yb, z), new(a, yb, z - d), new(a, spring, z - d), new(a, spring, z), wall); Quad(new(b, yb, z - d), new(b, yb, z), new(b, spring, z), new(b, spring, z - d), wall); if (yb > y0 + 0.01f) Quad(new(a, yb, z), new(b, yb, z), new(b, yb, z - d), new(a, yb, z - d), wall); }
                }
                if (at < x1 - 0.001f) F(at, y0, x1, y0, x1, y1, at, y1);
            }
        }
        To = lod;
    }
    /// <summary>The same opening in the middle of every side of an outline: belfries and lanterns.</summary>
    void HoleRingB(Vector2[] p, float y0, float y1, Mat wall, float d, float w, float yb, float spring, float rise) { for (int i = 0; i < p.Length; i++) { var a = p[i]; var b = p[(i + 1) % p.Length]; Push(OnWall(new(a.X, 0, a.Y), new(b.X, 0, b.Y))); float len = a.DistanceTo(b); HoleWallB(0, len, y0, y1, 0, wall, d, true, (len / 2, w, yb, spring, rise)); Pop(); } }
    /// <summary>A dome whose tiles have a pattern: col gives the color for a place around (0 to 1) and up (0 to 1).</summary>
    void TileDomeB(float x, float y, float z, float r, float squash, int seg, int rings, Func<float, float, uint> col, Tex tex = Tex.Plain)
    {
        for (int l = 0; l < 2; l++)
        {
            if ((To & (Lod)(1 << l)) == 0) continue; var buf = l == 0 ? Near : Far; int sg = l == 0 ? seg : Math.Max(12, seg / 4), rg = l == 0 ? rings : Math.Max(3, rings / 4);
            for (int j = 0; j < rg; j++) for (int i = 0; i < sg; i++)
                {
                    var m = M(tex, col((i + 0.5f) / sg, (j + 0.5f) / rg)); int i0 = buf.Verts; for (int k = 0; k < 4; k++) { float a = MathF.Tau * (i + (k is 1 or 2 ? 1 : 0)) / sg, t = MathF.PI / 2 * (j + (k >= 2 ? 1 : 0)) / rg, c = MathF.Cos(t), s = MathF.Sin(t); var d = new Vector3(MathF.Sin(a) * c, s, MathF.Cos(a) * c); Vert(buf, X * new Vector3(x + d.X * r, y + s * r * squash, z + d.Z * r), (X.Basis * new Vector3(d.X, d.Y / squash, d.Z)).Normalized(), new Vector2(a * r, t * r), default, m, 1, 0); }
                    buf.Tri(i0, i0 + 1, i0 + 2); if (j < rg - 1) buf.Tri(i0, i0 + 2, i0 + 3);
                }
        }
        Top = MathF.Max(Top, X.Origin.Y + y + r * squash);
    }
    /// <summary>A round body from a profile of (radius, height), from the bottom up.</summary>
    void LatheB(float x, float z, int seg, Mat m, params (float r, float y)[] p) { for (int i = 0; i + 1 < p.Length; i++) Cyl(x, z, p[i].y, p[i + 1].y, p[i].r, p[i + 1].r, seg, m, false); }
    /// <summary>A column with foot and head.</summary>
    void ColB(float x, float z, float y0, float y1, float r, Mat m, int seg = 10)
    {
        Cyl(x, z, y0, y1, r, r * 0.86f, seg, m, false); var s = To; To &= Lod.Near; BoxC(x, y0, z, r * 2.7f, r * 0.7f, r * 2.7f, m); Cyl(x, z, y1 - r * 2, y1 - r * 0.5f, r * 0.9f, r * 1.35f, seg, m, false); BoxC(x, y1 - r * 0.5f, z, r * 2.9f, r * 0.5f, r * 2.9f, m, Side.All); To = s;
    }
    /// <summary>A cornice in three steps along an outline.</summary>
    void CornB(Vector2[] p, float y, float h, float by, Mat m, float inner = 0.4f) { var s = To; To = s & Lod.Far; if (To != 0) Band(p, y, y + h, by, m, inner); To = s & Lod.Near; if (To != 0) { Band(p, y, y + h * 0.4f, by * 0.35f, m); Band(p, y + h * 0.4f, y + h * 0.7f, by * 0.7f, m); Band(p, y + h * 0.7f, y + h, by, m, inner); } To = s; }
    /// <summary>A stone balustrade.</summary>
    void BalB(Vector3 a, Vector3 b, float h, Mat m, float gap = 0.55f)
    {
        var s = To; float len = a.DistanceTo(b); if (len < 0.3f) return; To = s & Lod.Far; if (To != 0) Bar(a + Vector3.Up * h / 2, b + Vector3.Up * h / 2, 0.25f, h, m); To = s & Lod.Near;
        if (To != 0) { Bar(a + Vector3.Up * 0.1f, b + Vector3.Up * 0.1f, 0.3f, 0.2f, m); Bar(a + Vector3.Up * (h - 0.08f), b + Vector3.Up * (h - 0.08f), 0.34f, 0.16f, m, true); int n = Math.Max(2, (int)(len / gap)), post = Math.Max(1, (int)MathF.Round(len / 3.6f)); for (int i = 1; i < n; i++) { var p = a.Lerp(b, i / (float)n); Bar(p + Vector3.Up * 0.2f, p + Vector3.Up * (h - 0.16f), 0.16f, 0.16f, m); } for (int i = 0; i <= post; i++) { var p = a.Lerp(b, i / (float)post); BoxC(p.X, p.Y, p.Z, 0.42f, h + 0.06f, 0.42f, m); } }
        To = s;
    }
    /// <summary>An urn or finial on a parapet.</summary>
    void UrnB(float x, float y, float z, float h, Mat m) { var s = To; To &= Lod.Near; BoxC(x, y, z, h * 0.34f, h * 0.24f, h * 0.34f, m); Cyl(x, z, y + h * 0.24f, y + h * 0.55f, h * 0.07f, h * 0.2f, 6, m, false); Cyl(x, z, y + h * 0.55f, y + h, h * 0.2f, 0.01f, 6, m, false); To = s; }
    /// <summary>Upright piers between the windows of an outline, standing out by o.</summary>
    void PiersB(Vector2[] p, float y0, float y1, float bay, float w, float o, Mat m)
    {
        for (int i = 0; i < p.Length; i++) { var a = p[i]; var b = p[(i + 1) % p.Length]; float len = a.DistanceTo(b); if (len < bay * 0.55f) continue; int n = Math.Max(1, (int)MathF.Round(len / bay)); Push(OnWall(new(a.X, 0, a.Y), new(b.X, 0, b.Y))); for (int k = 0; k <= n; k++) { float x = Math.Clamp(len * k / n, w / 2, len - w / 2); Box(x - w / 2, y0, 0, x + w / 2, y1, o, m, Side.Front | Side.Left | Side.Right | Side.Top); } Pop(); }
    }
    /// <summary>Carved ornament on a wall: rows of small pointed bosses, large and small in turn.</summary>
    void CarveB(float x0, float y0, float x1, float y1, float z, float size, Mat m)
    {
        var s = To; To &= Lod.Near; int nx = Math.Max(1, (int)MathF.Round((x1 - x0) / size)), ny = Math.Max(1, (int)MathF.Round((y1 - y0) / size)); float w = (x1 - x0) / nx, h = (y1 - y0) / ny;
        for (int i = 0; i < nx; i++) for (int j = 0; j < ny; j++) { float cx = x0 + (i + 0.5f) * w, cy = y0 + (j + 0.5f) * h, k = (i + j) % 2 == 0 ? 0.5f : 0.33f, o = (i + j) % 2 == 0 ? 0.24f : 0.14f; var t = new Vector3(cx, cy, z + size * o * 1.5f); Vector3 a = new(cx, cy - h * k, z), b = new(cx + w * k, cy, z), c = new(cx, cy + h * k, z), d = new(cx - w * k, cy, z); Tri(a, b, t, m); Tri(b, c, t, m); Tri(c, d, t, m); Tri(d, a, t, m); }
        To = s;
    }
    /// <summary>A standing figure of stone.</summary>
    void FigureB(float x, float y, float z, float h, Mat m) { Cyl(x, z, y, y + h * 0.55f, h * 0.17f, h * 0.1f, 7, m, false); Cyl(x, z, y + h * 0.55f, y + h * 0.82f, h * 0.1f, h * 0.14f, 7, m); Dome(x, y + h * 0.91f, z, h * 0.075f, 1.15f, 6, 4, m, -1.2f); }

    /// <summary>Star of tiles for a dome: rays from the top down over a dark ground, a row of diamonds along the foot.</summary>
    static uint StarB(float a, float v, int rays, uint ground, uint star, uint edge, uint light)
    {
        float s = a * rays; s = MathF.Abs(s - MathF.Floor(s) - 0.5f) * 2; float q = a * rays * 2; q = MathF.Abs(q - MathF.Floor(q) - 0.5f) * 2; if (v < 0.05f) return edge; if (v < 0.2f) { float d = MathF.Abs(v - 0.125f) / 0.075f; return q + d < 0.55f ? light : q + d < 0.95f ? star : ground; } if (v < 0.24f) return star;
        float ray = (v - 0.3f) / 0.5f, small = 1 - s; if (s < ray * 0.62f) return light; if (s < ray) return star; if (small < (0.62f - v) * 0.9f && v > 0.27f) return small < (0.5f - v) * 0.8f ? light : edge; return ground;
    }

    // ------------------------------------------------------------ Balboa Park

    void LmCalifornia()
    {
        Base(Paving, 0x86827A); Rigid(0, 0); var stone = M(Tex.Plaster, 0xD5C7AB); var orn = M(Tex.Plaster, 0xCDBB98); var lite = M(Tex.Plaster, 0xDDD0B4); var clay = M(Tex.ClayTile, 0x965F4A); var gold = M(Tex.Plain, 0xD0A03A); var iron = M(Tex.Plain, 0x3A3530); const float cx = -8, cz = -6, arm = 9; var near = To;
        uint Blue(float a, float v) => StarB(a, v, 8, 0x2B5C8E, 0xD9A83C, 0x3E8A86, 0xEDE6D2); uint Small(float a, float v) => StarB(a, v, 6, 0x2B5C8E, 0xD9A83C, 0x3E8A86, 0xEDE6D2);
        // the museum: a cross with low corners between its arms
        var low = Rect(cx - 17, cz - 17, cx + 15, cz + 15); Walls(low, 0, 11, stone); FlatRoof(low, 11, 0.9f, RoofLight, stone, orn); CornB(low, 10.6f, 0.8f, 0.4f, orn, 0);
        foreach (var r in new[] { Rect(cx - arm, cz - 23, cx + arm, cz + 21), Rect(cx - 21, cz - arm, cx + 17, cz + arm) }) { Walls(r, 0, 17.2f, stone); FlatRoof(r, 17.2f, 1, RoofLight, stone, orn); CornB(r, 16.6f, 1, 0.55f, orn, 0); }
        for (int k = 1; k < 4; k++) { Push(cx, 0, cz, k * 90); float z = k == 2 ? 23 : k == 1 ? 17 : 21; if (k != 1) { Push(0, 0, z); RimB(0, 7.4f, 4, 12, 2, 0, 0.6f, 0.35f, orn); ArchPaneB(0, 7.4f, 4, 12, 2, 0.06f, Fac.WinArch, Trim.Stone, 2, 2); Pop(); } Pop(); }
        // half round chapels with tiled half domes
        foreach (var (x, z, r, h) in new[] { (cx - 21, cz, 5.6f, 11.5f), (cx, cz - 23, 5.6f, 11.5f) }) { Cyl(x, z, 0, h, r, r, 20, stone, false); LatheB(x, z, 20, orn, (r, h - 0.5f), (r + 0.5f, h), (r + 0.5f, h + 0.4f), (r, h + 0.5f)); TileDomeB(x, h + 0.4f, z, r, 0.85f, 48, 10, Small); }
        // octagon chapel in the back corner, with a dome of its own
        { var o = Ngon(cx + 13, cz - 15, 6, 8, 0.5f); Walls(o, 0, 14.5f, stone); CornB(o, 14, 0.9f, 0.45f, orn, 0.6f); TileDomeB(cx + 13, 14.9f, cz - 15, 5.5f, 0.8f, 48, 10, Small); Cyl(cx + 13, cz - 15, 19.2f, 20.6f, 0.5f, 0.4f, 8, orn, false); Dome(cx + 13, 20.6f, cz - 15, 0.6f, 1, 8, 3, gold); }
        // the drum with its ring of windows and the great dome
        var drum = Ngon(cx, cz, 10.6f, 16, 0.5f); Walls(drum, 17, 23.4f, stone); for (int i = 0; i < 16; i++) { var a = drum[i]; var b = drum[(i + 1) % 16]; Push(OnWall(new(a.X, 0, a.Y), new(b.X, 0, b.Y))); float c = a.DistanceTo(b) / 2; ArchPaneB(c, 18.9f, 1.6f, 21.2f, 0.8f, 0.05f, Fac.WinArch, Trim.Stone, 1, 2, 6); To = near & Lod.Near; RimB(c, 18.9f, 1.6f, 21.2f, 0.8f, 0, 0.28f, 0.22f, orn, 6); Box(-0.35f, 18.2f, 0, 0.35f, 23, 0.5f, orn, Side.Front | Side.Left | Side.Right | Side.Top); To = near; Pop(); }
        CornB(drum, 22.9f, 1, 0.7f, orn, 0.6f); LatheB(cx, cz, 32, gold, (10.45f, 23.7f), (10.45f, 24.1f)); LatheB(cx, cz, 32, M(Tex.Plain, 0xEDE6D2), (10.4f, 24.1f), (10.3f, 25)); TileDomeB(cx, 24.9f, cz, 10.25f, 0.9f, 128, 26, Blue);
        for (int i = 0; i < 8; i++) { float a = i * MathF.Tau / 8; ColB(cx + MathF.Sin(a) * 1.35f, cz + MathF.Cos(a) * 1.35f, 33.8f, 36.4f, 0.2f, lite, 6); } Cyl(cx, cz, 33.4f, 34, 1.9f, 1.8f, 16, orn); Cyl(cx, cz, 36.3f, 36.9f, 1.75f, 1.75f, 16, orn); TileDomeB(cx, 36.9f, cz, 1.5f, 1, 16, 5, (a, v) => v < 0.3f ? 0xD9A83Cu : 0x2B5C8Eu); Dome(cx, 38.6f, cz, 0.35f, 1, 6, 3, gold, -0.9f);
        // the front: plain walls and one tall sheet of carving, broken at the top like a crown
        float zf = cz + 21; Push(cx, 0, zf);
        HoleWallB(-8.4f, 8.4f, 0, 19.5f, 0.9f, stone, 0.9f, false, (0, 4.2f, 0, 5, 2.1f)); Box(-8.4f, 0, 0, 8.4f, 19.5f, 0.9f, stone, Side.Left | Side.Right | Side.Top); ArchPaneB(0, 0, 4.2f, 5, 2.1f, 0.05f, Fac.WinArch, Trim.Brown, 4, 5); Push(0, 0, 0.9f);
        Box(-6.6f, 0, 0, -2.9f, 18.4f, 0.5f, orn, Side.NoBottom); Box(2.9f, 0, 0, 6.6f, 18.4f, 0.5f, orn, Side.NoBottom); Box(-2.9f, 7.9f, 0, 2.9f, 18.4f, 0.5f, orn, Side.NoBottom | Side.Bottom); RimB(0, 0, 4.2f, 5, 2.1f, 0, 0.75f, 0.75f, lite, 14);
        To = near & Lod.Near; foreach (var (y0, y1) in new[] { (1.5f, 7.4f), (9.8f, 15.2f) }) for (int s = -1; s <= 1; s += 2) { CarveB(s * 4.75f - 1.75f, y0, s * 4.75f + 1.75f, y1, 0.5f, 0.55f, lite); } CarveB(-2.8f, 16.1f, 2.8f, 18.2f, 0.5f, 0.7f, lite); CarveB(-2.7f, 8, 2.7f, 9, 0.5f, 0.5f, lite); To = near;
        for (int s = -1; s <= 1; s += 2) { foreach (float x in new[] { 3.4f, 6.1f }) { ColB(s * x, 0.85f, 0.3f, 7.9f, 0.34f, lite); ColB(s * x, 0.8f, 9.4f, 15.6f, 0.29f, lite); } BoxC(s * 4.75f, 0, 0.8f, 3.6f, 0.9f, 1, orn); foreach (float y in new[] { 2.4f, 10.6f }) { Push(s * 4.75f, y, 0.52f); ArchPaneB(0, 0, 1.3f, 2.6f, 0.65f, 0, Fac.WinDark, Trim.Stone, 1, 1, 6); RimB(0, 0, 1.3f, 2.6f, 0.65f, 0, 0.22f, 0.3f, lite, 6); Box(-0.9f, -0.4f, 0, 0.9f, 0, 0.7f, lite, Side.All); FigureB(0, 0, 0.35f, 2.5f, lite); Pop(); } }
        Box(-7, 7.9f, 0, 7, 9.2f, 1.35f, lite, Side.All); Box(-6.9f, 15.6f, 0, 6.9f, 16.5f, 1.25f, lite, Side.All); To = near & Lod.Near; CarveB(-6.9f, 8.1f, 6.9f, 9, 1.35f, 0.8f, orn); CarveB(-6.8f, 15.7f, 6.8f, 16.4f, 1.25f, 0.7f, orn); To = near;
        Push(0, 0, 0.5f); ArchPaneB(0, 10.2f, 2.4f, 13, 1.2f, 0.05f, Fac.WinArch, Trim.Stone, 2, 3); RimB(0, 10.2f, 2.4f, 13, 1.2f, 0, 0.5f, 0.45f, lite); Box(-2.2f, 9.2f, 0, 2.2f, 9.5f, 1.6f, lite, Side.All); Railing(new(-2.1f, 9.5f, 1.5f), new(2.1f, 9.5f, 1.5f), 0.95f, iron, 0.25f); Pop();
        // the crown of the front
        void Slab(Vector2[] p, float z0, float z1, Mat m) { for (int s = 0; s < 2; s++) { var v = new Vector3[p.Length]; for (int i = 0; i < p.Length; i++) { var q = p[s == 0 ? i : p.Length - 1 - i]; v[i] = new(q.X, q.Y, s == 0 ? z1 : z0); } Poly(v, m); } for (int i = 0; i < p.Length; i++) { var a = p[i]; var b = p[(i + 1) % p.Length]; Quad(new(a.X, a.Y, z1), new(a.X, a.Y, z0), new(b.X, b.Y, z0), new(b.X, b.Y, z1), m); } }
        Slab(new Vector2[] { new(-8.4f, 19.5f), new(8.4f, 19.5f), new(7.2f, 20.3f), new(-7.2f, 20.3f) }, -0.9f, 0, stone); Slab(new Vector2[] { new(-6, 18.4f), new(6, 18.4f), new(5.6f, 20.4f), new(4.2f, 21.3f), new(3.2f, 23.2f), new(1.6f, 24.2f), new(0, 24.6f), new(-1.6f, 24.2f), new(-3.2f, 23.2f), new(-4.2f, 21.3f), new(-5.6f, 20.4f) }, -0.8f, 0.5f, orn); To = near & Lod.Near; CarveB(-3.8f, 18.9f, 3.8f, 21.2f, 0.5f, 0.75f, lite); CarveB(-2.2f, 21.4f, 2.2f, 23.4f, 0.5f, 0.6f, lite); To = near; Push(0, 21, 0.5f); FigureB(0, -1, 0.5f, 3, lite); Pop(); foreach (var (x, y) in new[] { (-8f, 20f), (8f, 20f), (-6f, 20f), (6f, 20f), (-3.6f, 22.6f), (3.6f, 22.6f) }) UrnB(x, y, -0.3f, 1.9f, lite); UrnB(0, 24.4f, -0.2f, 2.2f, lite); Pop(); Pop();
        Stop(cx - 8.4f, zf, cx + 8.4f, zf + 1.8f);
        // the tower: a bare shaft, then three stages, square, eight-sided and round, each narrower than the last
        float tx = 15.4f, tz = 7; const float h0 = 31; var foot = Rect(tx - 5.3f, tz - 5.3f, tx + 5.3f, tz + 5.3f); Walls(foot, 0, h0, stone); To = near & Lod.Near; Band(foot, 0, 1.6f, 0.25f, stone, 0.1f); To = near;
        for (int k = 0; k < 4; k++) { Push(tx, 0, tz, k * 90); Push(0, 0, 5.3f); foreach (float y in new[] { 7f, 15f, 22.5f }) { ArchPaneB(0, y, 1, y + 1.9f, 0.5f, 0.04f, Fac.WinDark, Trim.Stone, 1, 1, 6); To = near & Lod.Near; RimB(0, y, 1, y + 1.9f, 0.5f, 0, 0.25f, 0.2f, orn, 6); Box(-0.8f, y - 0.35f, 0, 0.8f, y, 0.35f, orn, Side.All); To = near; } /* the carved field under the balcony */ Box(-2.2f, 26.4f, 0, 2.2f, 30.4f, 0.25f, orn, Side.NoBottom | Side.Bottom); To = near & Lod.Near; CarveB(-2.1f, 26.6f, 2.1f, 30.2f, 0.25f, 0.6f, lite); To = near; Pop(); Pop(); }
        void Stage(Vector2[] p, float y, float h, float open, float thick) { HoleRingB(p, y, y + h, orn, thick, open, y + 0.9f, y + h - 1.1f - open / 2, open / 2); To = near & Lod.Near; for (int i = 0; i < p.Length; i++) { var a = p[i]; var b = p[(i + 1) % p.Length]; Push(OnWall(new(a.X, 0, a.Y), new(b.X, 0, b.Y))); float c = a.DistanceTo(b) / 2, side = c - open / 2; RimB(c, y + 0.9f, open, y + h - 1.1f - open / 2, open / 2, 0, 0.24f, 0.22f, lite, 8); ColB(c - open / 2 - side * 0.45f, 0.22f, y + 0.5f, y + h - 0.5f, side * 0.17f, lite, 7); ColB(c + open / 2 + side * 0.45f, 0.22f, y + 0.5f, y + h - 0.5f, side * 0.17f, lite, 7); Pop(); } To = near; }
        CornB(foot, h0 - 0.6f, 1.3f, 0.9f, orn); Cap(Grow(foot, 0.6f), h0 + 0.7f, stone); for (int i = 0; i < 4; i++) { var g = Grow(foot, 0.55f); var a = g[i]; var b = g[(i + 1) % 4]; Railing(new(a.X, h0 + 0.7f, a.Y), new(b.X, h0 + 0.7f, b.Y), 1.1f, iron, 0.4f); UrnB(a.X, h0 + 0.7f, a.Y, 2.4f, lite); }
        var s1 = Chamfer(tx - 4.3f, tz - 4.3f, tx + 4.3f, tz + 4.3f, 0.9f); for (int k = 0; k < 4; k++) { Push(tx, 0, tz, k * 90); Push(OnWall(new(-3.4f, 0, 4.3f), new(3.4f, 0, 4.3f))); HoleWallB(0, 6.8f, 31.7f, 41, 0, orn, 0.9f, true, (3.4f, 3, 32.6f, 37.8f, 1.5f)); To = near & Lod.Near; RimB(3.4f, 32.6f, 3, 37.8f, 1.5f, 0, 0.35f, 0.3f, lite); for (int s = -1; s <= 1; s += 2) { ColB(3.4f + s * 2.35f, 0.35f, 32.2f, 40.4f, 0.26f, lite, 8); CarveB(3.4f + s * 2.95f - 0.35f, 33, 3.4f + s * 2.95f + 0.35f, 40, 0, 0.5f, lite); } CarveB(1.6f, 39.6f, 5.2f, 40.8f, 0, 0.5f, lite); Railing(new(1.9f, 32.6f, -0.2f), new(4.9f, 32.6f, -0.2f), 1, iron, 0.3f); To = near; Pop(); Pop(); }
        for (int k = 0; k < 4; k++) { Push(tx, 0, tz, 45 + k * 90); float q = 5.45f; Box(-0.75f, 31.7f, q - 1.2f, 0.75f, 41, q, orn, Side.All); To = near & Lod.Near; ColB(0, q + 0.15f, 32.2f, 40.4f, 0.24f, lite, 8); To = near; Pop(); }
        Cyl(tx, tz, 33, 35.4f, 1.15f, 0.55f, 10, M(Tex.Plain, 0x6E7F6A)); Bar(new(tx - 3.6f, 35.6f, tz), new(tx + 3.6f, 35.6f, tz), 0.3f, 0.35f, DarkTimber); CornB(s1, 40.7f, 1.2f, 0.8f, orn); Cap(Grow(s1, 0.4f), 41.9f, stone); To = near & Lod.Near; Band(s1, 41.2f, 41.5f, 0.6f, M(Tex.Plain, 0x2B5C8E)); To = near; foreach (var (a, b) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) }) { UrnB(tx + a * 4.1f, 41.9f, tz + b * 4.1f, 3.4f, lite); }
        var s2 = Ngon(tx, tz, 3.7f, 8, 0.5f); Stage(s2, 41.9f, 7.4f, 1.35f, 0.5f); CornB(s2, 49, 1, 0.65f, orn); Cap(Grow(s2, 0.3f), 50, stone); foreach (var q in s2) UrnB(q.X, 50, q.Y, 1.9f, lite); To = near & Lod.Near; Band(s2, 49.4f, 49.65f, 0.5f, gold); To = near;
        for (int i = 0; i < 8; i++) { float a = i * MathF.Tau / 8; ColB(tx + MathF.Sin(a) * 2, tz + MathF.Cos(a) * 2, 50, 54.4f, 0.27f, lite, 8); } Cyl(tx, tz, 50, 54.4f, 0.8f, 0.8f, 8, orn, false); LatheB(tx, tz, 20, orn, (2.2f, 54.3f), (2.6f, 54.8f), (2.6f, 55.2f), (2.2f, 55.3f)); Cyl(tx, tz, 54.29f, 54.3f, 0.1f, 2.2f, 16, orn.Mul(0.8f), false);
        TileDomeB(tx, 55.2f, tz, 2.25f, 1.15f, 48, 9, (a, v) => { float s = a * 8; s = MathF.Abs(s - MathF.Floor(s) - 0.5f) * 2; return v < 0.12f ? 0xEDE6D2u : s < 0.3f ? 0xD9A83Cu : v > 0.85f ? 0xD9A83Cu : 0x2B5C8Eu; }); LatheB(tx, tz, 10, lite, (0.7f, 57.6f), (0.6f, 58.2f), (0.5f, 59.4f), (0.8f, 59.6f)); Dome(tx, 59.6f, tz, 0.75f, 0.9f, 10, 3, gold);
        // the weathervane is a ship
        Cyl(tx, tz, 60, 62.4f, 0.07f, 0.05f, 5, iron, false); To = near & Lod.Near; Push(tx, 61.2f, tz, 35); Box(-0.8f, 0, -0.05f, 0.7f, 0.25f, 0.05f, iron, Side.All); for (int i = 0; i < 2; i++) Box(-0.55f + i * 0.6f, 0.3f, -0.04f, -0.1f + i * 0.6f, 1, 0.04f, iron, Side.All); Pop(); To = near;
        // the arcade of the court on the left, with its tiled roof, and the yard
        Push(-33, 0, 12, 0); Box(-2, 0, -12, 4.5f, 6.4f, 20, stone, Side.Ring); Push(OnWall(new(8.2f, 0, 20), new(8.2f, 0, -12))); var bays = new (float, float, float, float, float)[7]; for (int i = 0; i < 7; i++) bays[i] = (2.5f + i * 4.5f, 3.1f, 0, 2.6f, 1.55f); HoleWallB(0, 32, 0, 5.4f, 0, stone, 0.7f, true, bays); To = near & Lod.Near; for (int i = 0; i < 7; i++) RimB(2.5f + i * 4.5f, 0, 3.1f, 2.6f, 1.55f, 0, 0.3f, 0.12f, orn, 8); To = near; Pop(); Push(4.5f, 0, 0, 90); for (int i = 0; i < 7; i++) Pane(-19 + i * 4.5f, 0.1f, -17.3f + i * 4.5f, 2.9f, 0.05f, Fac.WinDoor, Trim.Brown); Pop(); foreach (var (a, b) in new[] { (20f, 1), (-12f, -1) }) { Push(b > 0 ? 4.5f : 8.2f, 0, a, b > 0 ? 0 : 180); HoleWallB(0, 3.7f, 0, 5.4f, 0, stone, 0.6f, true, (1.7f, 2, 0, 2.6f, 1)); Pop(); } ShedRoofSideB(-2.6f, 8.9f, -12.5f, 20.5f, 7.3f, 5.2f, clay, orn); Pop();
        Warped(); Rigid(0, 0); To = near & Lod.Near; for (int i = 0; i < 5; i++) Flat(-22, 17.4f + i * 3.8f, 33, 17.7f + i * 3.8f, 0.08f, orn); for (int i = 0; i < 11; i++) Flat(-22 + i * 5.5f, 16.5f, -21.7f + i * 5.5f, 34, 0.081f, orn); To = near; Warped();
        for (int i = 0; i < 3; i++) { Tree(-31, -30 + i * 8, 9, 13); Palm(31, -28 + i * 10, 15); } Tree(27, -26, 9, 12); Tree(24, 24, 7, 10); Shrub(23, 24, 2, 1); for (int s = 0; s < 2; s++) { Bench(-17 + s * 22, 31, 180); LampPost(-19 + s * 20, 23, 4.6f); } GardenWall(22, -hd + 3, 34, -hd + 3, 1.2f, stone, orn); Top = 62.4f;
    }
    /// <summary>A tiled roof that falls towards +x, from y0 at x0 to y1 at x1, thick enough to be seen from below.</summary>
    void ShedRoofSideB(float x0, float x1, float z0, float z1, float y0, float y1, Mat roof, Mat trim)
    {
        const float t = 0.3f; Quad(new(x0, y0 + t, z1), new(x1, y1 + t, z1), new(x1, y1 + t, z0), new(x0, y0 + t, z0), roof); Quad(new(x0, y0, z0), new(x1, y1, z0), new(x1, y1, z1), new(x0, y0, z1), trim, 0.6f, 0.6f); Quad(new(x1, y1, z1), new(x1, y1, z0), new(x1, y1 + t, z0), new(x1, y1 + t, z1), trim); Quad(new(x0, y0 - 1, z0), new(x0, y0 - 1, z1), new(x0, y0 + t, z1), new(x0, y0 + t, z0), trim);
        Quad(new(x0, y0, z1), new(x1, y1, z1), new(x1, y1 + t, z1), new(x0, y0 + t, z1), trim); Quad(new(x1, y1, z0), new(x0, y0, z0), new(x0, y0 + t, z0), new(x1, y1 + t, z0), trim); Tri(new(x0 + 0.6f, y1, z1 - 0.5f), new(x1 - 0.6f, y1, z1 - 0.5f), new(x0 + 0.6f, y0 - 0.1f, z1 - 0.5f), trim); Tri(new(x1 - 0.6f, y1, z0 + 0.5f), new(x0 + 0.6f, y1, z0 + 0.5f), new(x0 + 0.6f, y0 - 0.1f, z0 + 0.5f), trim);
    }

    void LmBotanical()
    {
        Base(Lawn, 0x86827A); Rigid(0, 0); var lath = M(Tex.Plank, 0x8A5F47); var lath2 = M(Tex.Plank, 0x7A5340); var frame = M(Tex.Plain, 0x5E3F30); var cream = M(Tex.Plaster, 0xDCD0B6); var trim = M(Tex.Plaster, 0xE6DCC6); float z1 = -hd + 31, z0 = z1 - 21, zc = (z0 + z1) / 2; const float wall = 5.2f, rise = 6.6f, rad = 10.5f, dr = 12, dy = 8.2f; var near = To;
        // plants first: they show through the strips
        To = near & Lod.Near; for (int i = 0; i < 64; i++) { float x = R.F(-36, 36), z = zc + R.F(-7.6f, 7.6f), r = R.F(0.8f, 2.1f), y = R.F(0.5f, MathF.Abs(x) < 9 ? 7.5f : 5.4f); Green(x, y, z, r, i % 9 == 0 ? 0xA8506Cu : i % 3 == 0 ? 0x5B7A35u : 0x3F5C2Cu); if (y > 3) Cyl(x, z, 0, y, 0.14f, 0.1f, 5, Bark, false); } Flat(-37.5f, z0 + 0.4f, 37.5f, z1 - 0.4f, 0.09f, Bark); To = near;
        // two long vaults of thin strips on steel ribs
        Vector3 V(float x, float t, float o = 0) => new(x, wall + MathF.Sin(t) * (rise + o), zc + MathF.Cos(t) * (rad + o));
        for (int s = -1; s <= 1; s += 2)
        {
            float a = s < 0 ? -38 : 9.5f, b = s < 0 ? -9.5f : 38, end = s * 38; To = near & Lod.Far; if (To != 0) { Walls(Rect(a, zc - rad, b, zc + rad), 0, wall, lath); Vault(a, b, zc - rad, zc + rad, wall, rise, 8, lath, lath); } To = near & Lod.Near;
            const int n = 54; for (int i = 0; i < n; i++) { float t0 = MathF.PI * i / n, t1 = MathF.PI * (i + 0.62f) / n; var m = i % 3 == 0 ? lath2 : lath; Quad(V(a, t0), V(b, t0), V(b, t1), V(a, t1), m); Quad(V(b, t0, -0.05f), V(a, t0, -0.05f), V(a, t1, -0.05f), V(b, t1, -0.05f), m.Mul(0.7f)); }
            // the end and the back wall: upright strips
            for (int i = 0; i < 42; i++) { float z = zc - rad + (i + 0.2f) * rad * 2 / 42, w = 0.31f, q = (z + w / 2 - zc) / rad, h = wall + rise * MathF.Sqrt(MathF.Max(0, 1 - q * q)); Box(end - 0.04f, 0.8f, z, end + 0.04f, h, z + w, lath, Side.Left | Side.Right); } for (int i = 0; i < 56; i++) { float x = a + (i + 0.2f) * (b - a) / 56; Box(x, 0.8f, zc - rad - 0.04f, x + 0.31f, wall, zc - rad + 0.04f, lath, Side.Front | Side.Back); }
            To = near; Box(a, 0, zc - rad - 0.15f, b, 0.8f, zc - rad + 0.15f, cream); Box(end - 0.15f, 0, zc - rad, end + 0.15f, 0.8f, zc + rad, cream); To = near & Lod.Near; for (int i = 0; i <= 7; i++) { float x = a + (b - a) * i / 7; for (int k = 0; k < 14; k++) Bar(V(x, MathF.PI * k / 14, 0.1f), V(x, MathF.PI * (k + 1) / 14, 0.1f), 0.26f, 0.22f, frame); Bar(new(x, 0, zc - rad - 0.1f), new(x, wall, zc - rad - 0.1f), 0.26f, 0.22f, frame); if (i % 7 != 0 || x == end) { Bar(V(x, 0.5f), V(x, MathF.PI - 0.5f), 0.16f, 0.2f, frame); } } foreach (float t in new[] { 0.02f, 0.8f, MathF.PI / 2, MathF.PI - 0.8f, MathF.PI - 0.02f }) Bar(V(a, t, 0.12f), V(b, t, 0.12f), 0.2f, 0.2f, frame); To = near;
            // the front of the wing: an arcade of plaster with strips behind the arches
            Push(0, 0, zc + rad); var arch = new (float, float, float, float, float)[6]; float bay = (b - a - (s < 0 ? 2.5f : 2.5f)) / 6, a0 = s < 0 ? a : a + 2.5f; for (int i = 0; i < 6; i++) arch[i] = (a0 + (i + 0.5f) * bay, bay - 1.3f, 0.7f, 2.9f, (bay - 1.3f) / 2); HoleWallB(a, b, 0, wall + 0.6f, 0.5f, cream, 0.7f, true, arch); Box(a, wall + 0.6f, -0.35f, b, wall + 0.9f, 0.7f, trim, Side.All); Box(s < 0 ? a : b, 0, -0.2f, s < 0 ? a : b, wall + 0.6f, 0.5f, cream, s < 0 ? Side.Left : Side.Right);
            To = near & Lod.Near; foreach (var (cx, w, yb, sp, ri) in arch) { RimB(cx, yb, w, sp, ri, 0.5f, 0.24f, 0.12f, trim, 8); for (int i = 0; i < 9; i++) { float x = cx - w / 2 + (i + 0.15f) * w / 9, q = (x + w / 18 - cx) / (w / 2), h = sp + ri * MathF.Sqrt(MathF.Max(0, 1 - q * q)); Box(x, yb, -0.06f, x + w / 9 * 0.62f, h, 0, lath, Side.Front | Side.Back); } Box(cx - bay / 2 - 0.3f, 0, 0.5f, cx - bay / 2 + 0.3f, wall + 0.6f, 0.75f, trim, Side.Front | Side.Left | Side.Right); UrnB(cx - bay / 2, wall + 0.9f, 0.2f, 1.1f, trim); } To = near; Pop();
        }
        // the middle: a drum and a great dome of strips
        Vector3 D(float a, float t, float o = 0) => new(MathF.Sin(a) * (dr + o) * MathF.Cos(t), dy + (dr * 0.78f + o) * MathF.Sin(t), zc + MathF.Cos(a) * (dr + o) * MathF.Cos(t)); Vector3 W(float a, float y, float o = 0) => new(MathF.Sin(a) * (dr + o), y, zc + MathF.Cos(a) * (dr + o));
        To = near & Lod.Far; if (To != 0) { Walls(Ngon(0, zc, dr, 16, 0.5f), 0, dy, lath); Dome(0, dy, zc, dr, 0.78f, 16, 4, lath); } To = near & Lod.Near; const int sg = 48, rg = 30; for (int i = 0; i < sg; i++) { float a = MathF.Tau * i / sg, b = MathF.Tau * (i + 1) / sg, e = MathF.Tau * (i + 0.6f) / sg; for (int j = 0; j < rg; j++) { float t0 = 1.42f * j / rg, t1 = 1.42f * (j + 0.6f) / rg; var m = j % 3 == 0 ? lath2 : lath; Quad(D(a, t0), D(b, t0), D(b, t1), D(a, t1), m); if (i % 2 == 0 || j < rg * 2 / 3) Quad(D(b, t0, -0.05f), D(a, t0, -0.05f), D(a, t1, -0.05f), D(b, t1, -0.05f), m.Mul(0.7f)); } foreach (var (f0, f1) in new[] { (a, a + (b - a) * 0.3f), (a + (b - a) * 0.5f, a + (b - a) * 0.8f) }) { if (MathF.Cos(a) > 0.86f) { Quad(W(f0, 5.4f), W(f1, 5.4f), W(f1, dy), W(f0, dy), lath); Quad(W(f1, 5.4f, -0.05f), W(f0, 5.4f, -0.05f), W(f0, dy, -0.05f), W(f1, dy, -0.05f), lath2); } else { Quad(W(f0, 0), W(f1, 0), W(f1, dy), W(f0, dy), lath); Quad(W(f1, 0, -0.05f), W(f0, 0, -0.05f), W(f0, dy, -0.05f), W(f1, dy, -0.05f), lath2); } } }
        for (int i = 0; i < 16; i++) { float a = MathF.Tau * (i + 0.5f) / 16; for (int k = 0; k < 7; k++) Bar(D(a, 0.203f * k, 0.12f), D(a, 0.203f * (k + 1), 0.12f), 0.26f, 0.24f, frame); if (MathF.Cos(a) < 0.86f) Bar(W(a, 0, 0.1f), W(a, dy, 0.1f), 0.26f, 0.24f, frame); } To = near; foreach (float y in new[] { dy - 0.25f, dy + 0.15f }) LatheB(0, zc, 32, frame, (dr + 0.1f, y), (dr + 0.4f, y + 0.06f), (dr + 0.4f, y + 0.22f), (dr + 0.05f, y + 0.26f));
        // the lantern on top
        LatheB(0, zc, 16, lath, (2.4f, dy + 9), (2.2f, dy + 9.6f)); for (int i = 0; i < 8; i++) { float a = i * MathF.Tau / 8; Bar(new(MathF.Sin(a) * 1.9f, dy + 9.3f, zc + MathF.Cos(a) * 1.9f), new(MathF.Sin(a) * 1.9f, dy + 10.4f, zc + MathF.Cos(a) * 1.9f), 0.2f, 0.2f, frame); } Cyl(0, zc, dy + 9.2f, dy + 9.4f, 2.2f, 2.2f, 16, lath2); LatheB(0, zc, 16, lath2, (2.5f, dy + 10.3f), (2.5f, dy + 10.5f), (1.5f, dy + 11), (0.05f, dy + 11.5f)); Cyl(0, zc, dy + 10.29f, dy + 10.3f, 0.1f, 2.5f, 16, lath2, false);
        // the entrance: a plaster front with three tall arches and little domes on its ends
        Push(0, 0, z1 + 1.6f); HoleWallB(-9.2f, 9.2f, 0, 7.6f, 0, cream, 0.9f, true, (-4.6f, 3, 0, 3.7f, 1.5f), (0, 3.8f, 0, 4.1f, 1.9f), (4.6f, 3, 0, 3.7f, 1.5f)); foreach (var (c, w, sp) in new[] { (-4.6f, 3f, 3.7f), (0, 3.8f, 4.1f), (4.6f, 3f, 3.7f) }) { RimB(c, 0, w, sp, w / 2, 0, 0.35f, 0.18f, trim); Pane(c - w * 0.36f, 0.1f, c + w * 0.36f, 3, -2.2f, Fac.WinDoor, Trim.Brown, 2); } Box(-9.2f, 0, -3, 9.2f, 7.6f, 0, cream, Side.Left | Side.Right); Box(-9.6f, 7.6f, -3.2f, 9.6f, 8, 0.4f, trim, Side.All); Box(-3.2f, 8, -0.7f, 3.2f, 9.2f, 0, cream, Side.NoBottom); Vault3B(0, 9.2f, 3.2f, -0.7f, 0, 1.1f, cream);
        for (int s = -1; s <= 1; s += 2) { Box(s * 8 - 1.2f, 0, 0, s * 8 + 1.2f, 7.6f, 0.4f, trim, Side.NoBottom); Cyl(s * 8, -1.4f, 8, 9, 1.35f, 1.35f, 12, cream, false); Dome(s * 8, 9, -1.4f, 1.45f, 0.9f, 12, 5, trim); UrnB(s * 8, 10.2f, -1.4f, 1, trim); UrnB(s * 3.4f, 8, -0.3f, 1.4f, trim); } To = near & Lod.Near; CarveB(-2.6f, 6.5f, 2.6f, 7.4f, 0, 0.6f, trim); To = near; Pop();
        // the lily pond in front, with a broad rim, and the small round one by the door
        Warped(); float p0 = z1 + 11, p1 = hd - 9; Pave(-10.5f, p0 - 2, 10.5f, p1 + 2, trim, 0.09f); Rigid(0, 0); foreach (var r in new[] { new Vector4(-9.4f, p0 - 0.9f, 9.4f, p0), new Vector4(-9.4f, p1, 9.4f, p1 + 0.9f), new Vector4(-9.4f, p0, -8.5f, p1), new Vector4(8.5f, p0, 9.4f, p1) }) Box(r.X, 0, r.Y, r.Z, 0.55f, r.W, trim); Flat(-8.5f, p0, 8.5f, p1, 0.36f, Pond); Warped(); Pave(-hw + 8, z1 + 3.4f, hw - 8, z1 + 7.6f, Sandy); for (int s = -1; s <= 1; s += 2) { Pave(s < 0 ? -16 : 11.5f, z1 + 7.6f, s < 0 ? -11.5f : 16, hd, Sandy); Pave(s < 0 ? -11.5f : 0, hd - 4, s < 0 ? 0 : 11.5f, hd, Sandy); } Rigid(0, 0);
        To = near & Lod.Near; for (int i = 0; i < 90; i++) { float x = R.F(-7.8f, 7.8f), z = R.F(p0 + 0.8f, p1 - 0.8f); if (MathF.Abs(x) < 2.4f) x *= 2.2f; Rnd3(x, 0.38f + i % 3 * 0.005f, z, R.F(0.3f, 0.7f), M(Tex.Plain, i % 5 == 0 ? 0x7C8F4Au : 0x4F7038u)); if (i % 6 == 0) Dome(x, 0.4f, z, 0.2f, 1, 6, 2, M(Tex.Plain, i % 12 == 0 ? 0xE3A9BBu : 0xEFEAD8u)); } for (int s = -1; s <= 1; s += 2) for (int i = 0; i < 9; i++) Shrub(s * (13 + i * 3), z1 + 2.2f, 0.9f, 1.1f, i % 3 == 0 ? 0xA8506Cu : 0x4C6130u); To = near;
        Warped(); for (int s = -1; s <= 1; s += 2) { PalmRow(s * 20, z1 + 12, s * 20, hd - 6, 4, 14); for (int i = 0; i < 4; i++) { Tree(s * (30 + i % 2 * 10), z1 + 14 + i * 15, 9, 14); Bench(s * 17.4f, z1 + 14 + i * 14, s * -90); } Tree(s * 43, z0 + 6, 10, 14); LampPost(s * 11, p1 + 4, 4.4f); } Top = 20;
    }
    /// <summary>A half round gable: the head of a wall, w to both sides of cx.</summary>
    void Vault3B(float cx, float y, float w, float z0, float z1, float rise, Mat m) { const int n = 10; for (int i = 0; i < n; i++) { float a = MathF.PI * i / n, b = MathF.PI * (i + 1) / n; Vector3 P(float t, float z) => new(cx + MathF.Cos(t) * w, y + MathF.Sin(t) * rise, z); Tri(new(cx, y, z1), P(a, z1), P(b, z1), m); Tri(new(cx, y, z0), P(b, z0), P(a, z0), m); Quad(P(a, z1), P(a, z0), P(b, z0), P(b, z1), m); } }

    void LmOrgan()
    {
        Base(Lawn, 0x86827A); Rigid(0, 0); var cream = M(Tex.Plaster, 0xE2D7BE); var orn = M(Tex.Plaster, 0xD9CAA8); var lite = M(Tex.Plaster, 0xEDE4CF); var pipe = M(Tex.Plain, 0xC8A04C); var dark = M(Tex.Plain, 0x4A3A2C); var near = To; float zb = -hd + 17;
        // the round court with its rows of benches
        Warped(); Pave(-21, 14, 21, hd, Paving, 0.079f); Rigid(0, 0); Ring(0, zb + 24, 0.085f, 0, 29, 40, Paving); To = near & Lod.Near; Ring(0, zb + 24, 0.095f, 28, 29, 48, orn); Ring(0, zb + 24, 0.095f, 24.4f, 24.8f, 48, orn); var seat = M(Tex.Plain, 0x3E5A48); for (int r = 0; r < 13; r++) for (int b = 0; b < 4; b++) { float z = zb + 18 + r * 2.15f, x0 = new[] { -19.5f, -9.4f, 1.6f, 11.2f }[b], x1 = x0 + (b is 0 or 3 ? 8.3f : 7.8f), lim = MathF.Sqrt(MathF.Max(0, 27.5f * 27.5f - (z - zb - 24) * (z - zb - 24))); x0 = MathF.Max(x0, -lim); x1 = MathF.Min(x1, lim); if (x1 - x0 < 2) continue; Box(x0, 0.42f, z, x1, 0.5f, z + 0.5f, seat, Side.All); Box(x0, 0.55f, z + 0.48f, x1, 0.98f, z + 0.55f, seat, Side.All); for (float x = x0 + 0.3f; x < x1; x += 2.4f) Box(x, 0.06f, z + 0.05f, x + 0.08f, 0.5f, z + 0.5f, Black, Side.Left | Side.Right | Side.Front); } To = near;
        // the stage
        Push(0, 0, zb); Box(-13.5f, 0, 0, 13.5f, 1.6f, 9, orn, Side.NoBottom, Paving); To = near & Lod.Near; for (int i = 0; i < 5; i++) Box(-6 + i * 0.01f, 0, 9 + i * 0.4f, 6 - i * 0.01f, 1.6f - (i + 1) * 0.27f, 9.4f + i * 0.4f, lite, Side.Front | Side.Top | Side.Left | Side.Right); for (int s = -1; s <= 1; s += 2) { BalB(new(s * 13.3f, 1.6f, 8.8f), new(s * 6.4f, 1.6f, 8.8f), 1, lite); BalB(new(s * 13.3f, 1.6f, 1.6f), new(s * 13.3f, 1.6f, 8.8f), 1, lite); } To = near;
        // the house of the organ: a deep round arch, and the pipes standing in it
        const float r0 = 7.6f, spring = 9; Box(-12.6f, 0, -9, 12.6f, 19.4f, 0, cream, Side.Left | Side.Right | Side.Back | Side.Top); HoleWallB(-12.6f, 12.6f, 0, 19.4f, 0, cream, 4.6f, false, (0, r0 * 2, 1.6f, spring, r0)); { var b = ArchB(0, 1.6f, r0 * 2, spring, r0, 14); var v = new Vector3[b.Length]; for (int i = 0; i < v.Length; i++) v[i] = new(b[i].X, b[i].Y, -4.55f); Poly(v, dark); }
        To = near & Lod.Near; for (int i = 0; i < 3; i++) RimB(0, 1.6f, (r0 - 0.5f - i * 0.05f) * 2, spring, r0 - 0.5f - i * 0.05f, -1.2f - i * 1.3f, 0.5f, 0.45f, lite, 18); for (int i = 0; i < 16; i++) { float a = MathF.PI * (i + 0.5f) / 16; for (int k = 0; k < 2; k++) { Push(new Transform3D(new Basis(new Vector3(0, 0, 1), a), new Vector3(MathF.Cos(a) * (r0 - 0.04f), spring + MathF.Sin(a) * (r0 - 0.04f), -1.6f - k * 1.3f + 0.2f))); Box(-0.12f, -0.35f, -0.35f, 0, 0.35f, 0.35f, pipe, Side.Left | Side.Top | Side.Bottom | Side.Front | Side.Back); Pop(); } } To = near;
        // pipes in five fields, tallest in the middle, on a paneled case
        Box(-7.1f, 1.6f, -4.5f, 7.1f, 4.4f, -3.3f, M(Tex.Plank, 0x6E4E34), Side.NoBottom); foreach (var (c, half, n, top) in new[] { (0f, 1.9f, 9, 15.4f), (-3.55f, 1.35f, 7, 13), (3.55f, 1.35f, 7, 13), (-6, 0.85f, 5, 10.4f), (6, 0.85f, 5, 10.4f) }) for (int i = 0; i < n; i++) { float t = n == 1 ? 0 : i / (float)(n - 1) * 2 - 1, x = c + t * half, h = top - MathF.Abs(t) * 1.7f, r = half / n * 0.92f; Cyl(x, -3.7f, 5, h, r, r, 8, pipe); Cyl(x, -3.7f, 4.4f, 5, r * 0.3f, r, 8, pipe, false); To = near & Lod.Near; BoxC(x, 5.6f, -3.7f + r, r * 0.8f, 0.3f, 0.05f, dark, Side.Front); To = near; } To = near & Lod.Near; foreach (float x in new[] { -4.95f, -2.1f, 2.1f, 4.95f }) BoxC(x, 4.4f, -3.7f, 0.22f, 6.4f, 0.5f, M(Tex.Plank, 0x6E4E34)); BoxC(0, 1.6f, -1.6f, 2, 1.4f, 1, M(Tex.Plank, 0x5A3B26)); To = near;
        // carving around the arch, paired columns, a broad entablature and the flat gable with its finials
        RimB(0, 1.6f, r0 * 2, spring, r0, 0, 1, 0.45f, lite, 20); RimB(0, 1.6f, r0 * 2 + 2, spring, r0 + 1, 0, 0.35f, 0.7f, orn, 20); To = near & Lod.Near; for (int i = 0; i < 24; i++) { float a = MathF.PI * (i + 0.5f) / 24; Push(MathF.Cos(a) * (r0 + 0.5f), spring + MathF.Sin(a) * (r0 + 0.5f), 0.45f); Dome(0, 0, 0, 0.2f, 1, 6, 2, LampGlow, -0.8f); Pop(); } To = near;
        for (int s = -1; s <= 1; s += 2) { Box(s * 10.8f - 1.7f, 0, 0, s * 10.8f + 1.7f, 2.8f, 1.6f, orn, Side.NoBottom); foreach (float x in new[] { 9.8f, 11.8f }) ColB(s * x, 1, 2.8f, 14.6f, 0.46f, lite, 14); To = near & Lod.Near; CarveB(s * 10.8f - 0.6f, 4, s * 10.8f + 0.6f, 13.6f, 0, 0.6f, lite); CarveB(s * 7.9f - 1.3f, 15.6f, s * 7.9f + 1.3f, 17, 0, 0.8f, lite); To = near; }
        Box(-13.2f, 17.4f, -0.3f, 13.2f, 18.2f, 1.7f, lite, Side.All); Box(-13, 18.2f, -9.3f, 13, 19.4f, 1.4f, cream, Side.All); for (int s = -1; s <= 1; s += 2) Box(s * 10.8f - 1.8f, 14.6f, 0, s * 10.8f + 1.8f, 17.4f, 1.6f, orn, Side.All); To = near & Lod.Near; CarveB(-12.8f, 18.4f, 12.8f, 19.2f, 1.4f, 0.8f, lite); for (int i = 0; i < 27; i++) { Push(-13 + i, 17.3f, 1.7f); BoxC(0, -0.25f, -0.15f, 0.3f, 0.3f, 0.3f, lite, Side.All); Pop(); } To = near;
        Box(-13.6f, 19.4f, -9.6f, 13.6f, 20, 1.9f, lite, Side.All); { Vector2[] g = { new(-10, 20), new(10, 20), new(8.6f, 21.4f), new(4, 22.3f), new(2.6f, 23.8f), new(0, 24.6f), new(-2.6f, 23.8f), new(-4, 22.3f), new(-8.6f, 21.4f) }; for (int s = 0; s < 2; s++) { var v = new Vector3[g.Length]; for (int i = 0; i < g.Length; i++) { var q = g[s == 0 ? i : g.Length - 1 - i]; v[i] = new(q.X, q.Y, s == 0 ? 1.2f : -0.4f); } Poly(v, cream); } for (int i = 1; i < g.Length; i++) { var a = g[i]; var b = g[(i + 1) % g.Length]; Quad(new(a.X, a.Y, 1.5f), new(a.X, a.Y, -0.4f), new(b.X, b.Y, -0.4f), new(b.X, b.Y, 1.5f), lite); } To = near & Lod.Near; CarveB(-6.5f, 20.2f, 6.5f, 21.4f, 1.2f, 0.9f, lite); CarveB(-2, 21.6f, 2, 23.4f, 1.2f, 0.8f, lite); To = near; } foreach (float x in new[] { -12.8f, -9.4f, 9.4f, 12.8f }) UrnB(x, 20, 0.8f, 2.6f, lite); UrnB(0, 24.4f, 0.4f, 2.4f, lite); BalB(new(-13.2f, 20, 0.8f), new(-13.2f, 20, -9.2f), 1.1f, lite); BalB(new(13.2f, 20, -9.2f), new(13.2f, 20, 0.8f), 1.1f, lite); BalB(new(13.2f, 20, -9.2f), new(-13.2f, 20, -9.2f), 1.1f, lite);
        // the back: a big rolled door and windows
        Push(0, 0, -9, 180); for (int i = -2; i <= 2; i++) { ArchPaneB(i * 4.6f, 9.5f, 1.8f, 12.5f, 0.9f, 0.05f, Fac.WinArch, Trim.Stone, 2, 3, 8); To = near & Lod.Near; RimB(i * 4.6f, 9.5f, 1.8f, 12.5f, 0.9f, 0, 0.3f, 0.2f, orn, 8); To = near; if (i != 0) Box(i * 4.6f - 2.45f, 0, 0, i * 4.6f - 2.05f, 17, 0.4f, orn, Side.NoBottom); } Pane(-1.6f, 0.1f, 1.6f, 3.4f, 0.05f, Fac.WinDoor, Trim.Brown, 2); Box(-12.6f, 7.6f, 0, 12.6f, 8.2f, 0.5f, orn, Side.All); Pop(); Pop();
        // the colonnades: two rows of paired columns in a quarter circle, with a balustrade on top
        for (int s = -1; s <= 1; s += 2)
        {
            Vector3 C(float t, float r, float y) { float a = t * 1.5f; return new(s * (12.6f + MathF.Sin(a) * r), y, zb - 3 + 24 - MathF.Cos(a) * r - 0.5f + (r - 24) * 0); } const int n = 11; const float ro = 26.4f, ri = 21.4f; void Q(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Mat m) { if (s > 0) Quad(a, b, c, d, m); else Quad(b, a, d, c, m); }
            for (int i = 0; i < n; i++)
            {
                float t0 = i / (float)n, t1 = (i + 1f) / n; To = near;
                // floor, entablature with ceiling, coping
                Q(C(t0, ri, 1), C(t1, ri, 1), C(t1, ro, 1), C(t0, ro, 1), Paving); Q(C(t0, ri - 0.3f, 0), C(t1, ri - 0.3f, 0), C(t1, ri - 0.3f, 1), C(t0, ri - 0.3f, 1), orn); Q(C(t1, ro + 0.3f, 0), C(t0, ro + 0.3f, 0), C(t0, ro + 0.3f, 1), C(t1, ro + 0.3f, 1), orn); Q(C(t0, ri - 0.3f, 1), C(t1, ri - 0.3f, 1), C(t1, ri, 1), C(t0, ri, 1), orn);
                Q(C(t0, ri, 7), C(t1, ri, 7), C(t1, ri, 8.2f), C(t0, ri, 8.2f), lite); Q(C(t1, ro, 7), C(t0, ro, 7), C(t0, ro, 8.2f), C(t1, ro, 8.2f), lite); Q(C(t0, ro, 7), C(t1, ro, 7), C(t1, ri, 7), C(t0, ri, 7), cream); Q(C(t0, ri - 0.4f, 8.2f), C(t1, ri - 0.4f, 8.2f), C(t1, ri - 0.4f, 8.6f), C(t0, ri - 0.4f, 8.6f), orn); Q(C(t1, ro + 0.4f, 8.2f), C(t0, ro + 0.4f, 8.2f), C(t0, ro + 0.4f, 8.6f), C(t1, ro + 0.4f, 8.6f), orn); Q(C(t0, ri - 0.4f, 8.6f), C(t1, ri - 0.4f, 8.6f), C(t1, ro + 0.4f, 8.6f), C(t0, ro + 0.4f, 8.6f), cream); Q(C(t1, ri - 0.4f, 8.2f), C(t0, ri - 0.4f, 8.2f), C(t0, ri, 8.2f), C(t1, ri, 8.2f), orn); Q(C(t0, ro + 0.4f, 8.2f), C(t1, ro + 0.4f, 8.2f), C(t1, ro, 8.2f), C(t0, ro, 8.2f), orn);
                BalB(C(t0, ri, 8.6f), C(t1, ri, 8.6f), 1, lite, 0.6f); BalB(C(t0, ro, 8.6f), C(t1, ro, 8.6f), 1, lite, 0.6f); foreach (float r in new[] { ri + 0.55f, ro - 0.55f }) foreach (float d in new[] { 0.36f, 0.64f }) { var p = C(t0 + (t1 - t0) * d, r, 0); ColB(p.X, p.Z, 1, 7, 0.36f, lite, 10); } To = near & Lod.Near; { var g = C((t0 + t1) / 2, ri - 0.45f, 8); Dome(g.X, 7.8f, g.Z, 0.2f, 1, 6, 2, LampGlow, -1); } To = near;
            }
            // the pavilion at the end of each arm: a gate with an arch and a small gable
            var e = C(1, (ri + ro) / 2, 0); Push(e.X, 0, e.Z + 2.4f, 0); foreach (int k in new[] { 0, 180 }) { Push(0, 0, 0, k); Push(0, 0, 2.6f); HoleWallB(-3.6f, 3.6f, 0, 9.4f, 0, cream, 0.6f, true, (0, 3, 1, 5, 1.5f)); RimB(0, 1, 3, 5, 1.5f, 0, 0.4f, 0.25f, lite); To = near & Lod.Near; for (int q = -1; q <= 1; q += 2) ColB(q * 2.7f, 0.35f, 1, 8.4f, 0.3f, lite, 8); To = near; Pop(); Push(OnWall(new(3.6f, 0, 2.6f), new(3.6f, 0, -2.6f))); HoleWallB(0, 5.2f, 0, 9.4f, 0, cream, 0.6f, true, (2.6f, 2.4f, 1, 5, 1.2f)); Pop(); Pop(); } var top = Rect(-3.6f, -2.6f, 3.6f, 2.6f); Cap(top, 1, Paving); Cap(top, 8.6f, cream, true); CornB(top, 9, 1, 0.6f, lite); Cap(Grow(top, 0.3f), 10, cream); for (int k = 0; k < 2; k++) { Push(0, 0, 0, k * 180); Vault3B(0, 10, 2.6f, 1.9f, 2.6f, 1.6f, lite); Pop(); } foreach (var (x, z) in new[] { (-3.6f, -2.6f), (3.6f, -2.6f), (3.6f, 2.6f), (-3.6f, 2.6f) }) UrnB(x, 10, z, 1.9f, lite); Pop();
        }
        Warped(); for (int i = 0; i < 4; i++) for (int s = -1; s <= 1; s += 2) { Tree(s * (hw - 4), 4 + i * 11, 10, 15); if (i < 3) Tree(s * (18 + i * 11), -hd + 4, 12, 17); } for (int s = -1; s <= 1; s += 2) { LampPost(s * 22.5f, 32, 4.6f); Shrub(s * 25, 38, 1.4f, 1.2f); for (int i = 0; i < 5; i++) Shrub(s * (24 + i * 3), hd - 2.5f, 1, 1, i % 2 == 0 ? 0xA8506Cu : 0x4C6130u); } Top = 26;
    }
}
