using System;
using Godot;

namespace CityGame;

// Landmarks of San Diego, seventh part: the museum on Presidio Hill, the church with the blue dome, the Balboa Theatre and the Louis Bank of Commerce.
sealed partial class Lot
{
    // ------------------------------------------------------------ helpers

    /// <summary>Draws in the wall frame of one side of an outline: x from 0 to its length, looking outwards.</summary>
    void FaceG(Vector2 a, Vector2 b, Action<float> act) { Push(OnWall(new(a.X, 0, a.Y), new(b.X, 0, b.Y))); act(a.DistanceTo(b)); Pop(); }
    /// <summary>A round-headed window on a wall, with molding and sill.</summary>
    void WinG(float cx, float y0, float w, float spring, float z, Mat trim, Fac f = Fac.WinArch, Trim t = Trim.Brown, int cols = 2, int rows = 3, float rim = 0.22f, bool sill = true)
    {
        ArchPaneB(cx, y0, w, spring, w / 2, z, f, t, cols, rows, 8); NearA(() => { if (rim > 0) RimB(cx, y0, w, spring, w / 2, z - 0.04f, rim, 0.18f, trim, 8); if (sill) Box(cx - w / 2 - rim - 0.1f, y0 - 0.22f, z - 0.04f, cx + w / 2 + rim + 0.1f, y0, z + 0.26f, trim, Side.All); });
    }
    /// <summary>A round pane in a wall frame and the molding around it.</summary>
    void RoundG(float x, float y, float z, float r, Mat glass, Mat rim, float w, int seg = 20)
    {
        Span<Vector3> p = stackalloc Vector3[seg]; for (int i = 0; i < seg; i++) { float a = MathF.Tau * i / seg; p[i] = new(x + MathF.Cos(a) * r, y + MathF.Sin(a) * r, z); } Poly(p, glass);
        for (int i = 0; i < seg; i++) { float a = MathF.Tau * i / seg, b = MathF.Tau * (i + 1) / seg; Vector3 V(float t, float q, float d) => new(x + MathF.Cos(t) * q, y + MathF.Sin(t) * q, z + d); Quad(V(a, r, w * 0.6f), V(a, r + w, w * 0.6f), V(b, r + w, w * 0.6f), V(b, r, w * 0.6f), rim); if ((To & Lod.Near) == 0) continue; var s = To; To &= Lod.Near; Quad(V(a, r + w, w * 0.6f), V(a, r + w, -0.05f), V(b, r + w, -0.05f), V(b, r + w, w * 0.6f), rim); Quad(V(a, r, -0.01f), V(a, r, w * 0.6f), V(b, r, w * 0.6f), V(b, r, -0.01f), rim); To = s; }
    }
    /// <summary>Blocks one over the other at the corners of an outline.</summary>
    void QuoinsG(Vector2[] p, float y0, float y1, float step, Mat m) => NearA(() => { for (int i = 0; i < p.Length; i++) { var a = p[i]; var b = p[(i + 1) % p.Length]; FaceG(a, b, len => { int n = (int)((y1 - y0) / step); float h = (y1 - y0) / n; for (int k = 0; k < n; k++) { float w = k % 2 == 0 ? 0.9f : 0.55f; Box(-0.07f, y0 + k * h + 0.03f, 0, w, y0 + (k + 1) * h - 0.03f, 0.07f, m, Side.NoBottom); Box(len - w, y0 + k * h + 0.03f, 0, len + 0.07f, y0 + (k + 1) * h - 0.03f, 0.07f, m, Side.NoBottom); } }); } });
    /// <summary>A cross on a rod.</summary>
    void CrossG(float x, float y, float z, float h, Mat m) { Bar(new(x, y, z), new(x, y + h, z), h * 0.07f, h * 0.07f, m, true); Bar(new(x - h * 0.24f, y + h * 0.7f, z), new(x + h * 0.24f, y + h * 0.7f, z), h * 0.07f, h * 0.07f, m, true); Top = MathF.Max(Top, X.Origin.Y + y + h); }

    /// <summary>The round ends of the clay tiles along an eave: a row of short half pipes going up the slope, in a wall frame.</summary>
    void EaveG(float x0, float x1, float y, float eave, float pitch, Mat m) => NearA(() => { int n = (int)((x1 - x0) / 0.62f); float w = (x1 - x0) / n; for (int i = 0; i < n; i++) { float x = x0 + (i + 0.5f) * w; Vector3 a = new(x, y - pitch * eave + 0.22f, eave + 0.05f), b = new(x, y + pitch * (0.9f - eave) + 0.2f, eave - 0.85f); Vector3 r = new(w * 0.3f, 0, 0), u = new(0, 0.13f, 0); Quad(a - r, a + u, b + u, b - r, m); Quad(a + u, a + r, b + r, b + u, m); Tri(a - r, a + r, a + u, m); } });

    // ------------------------------------------------------------ the museum on Presidio Hill, 1929

    /// <summary>From left to right along the street: the tower, the hall, the wing behind its arcade, and the arcade alone.</summary>
    void LmSerra()
    {
        Base(Lawn); Rigid(0, 0); var wall = M(Tex.Plaster, 0xF3EFE5); var trim = M(Tex.Plaster, 0xE4DCCB); var clay = M(Tex.ClayTile, 0xA4553B); var beam = M(Tex.Plank, 0x54392A); var iron = M(Tex.Plain, 0x2C2A28); var tile = M(Tex.Paver, 0xA8745A); var walk = M(Tex.Paver, 0xC4B59C);
        const float G = 0.6f, F = 3, B = -11, H0 = -30, H1 = 6, eave = 9.8f, W1 = 22, E = 39, low = 5, Mid = -2, ter = 11;
        // the terrace with its low wall, steps, the path to the street
        Box(-43, 0, -14, 43, G, ter, trim, Side.Ring | Side.Top, walk); void Wall3(float x0, float z0, float x1, float z1) { Box(x0, G, z0, x1, G + 0.75f, z1, wall); NearA(() => Box(x0 - 0.08f, G + 0.75f, z0 - 0.08f, x1 + 0.08f, G + 0.88f, z1 + 0.08f, tile, Side.All)); }
        Wall3(-43, ter - 0.45f, -15.5f, ter); Wall3(-8.5f, ter - 0.45f, 43, ter); Wall3(-43, -14, -42.55f, ter - 0.6f); Wall3(42.55f, -14, 43, ter - 0.6f);
        for (int i = 0; i < 3; i++) Box(-15, 0, ter, -9, G - (i + 1) * 0.15f, ter + (i + 1) * 0.36f, trim, Side.Front | Side.Left | Side.Right | Side.Top); for (int s = -1; s <= 1; s += 2) { Box(-12 + s * 3.45f - 0.45f, 0, ter - 0.5f, -12 + s * 3.45f + 0.45f, 1.7f, ter + 0.6f, wall); NearA(() => { Box(-12 + s * 3.45f - 0.55f, 1.7f, ter - 0.6f, -12 + s * 3.45f + 0.55f, 1.85f, ter + 0.7f, tile, Side.All); UrnB(-12 + s * 3.45f, 1.85f, ter, 1, trim); }); }
        Flat(-14.2f, ter + 1, -9.8f, hd - 0.3f, 0.06f, walk); Flat(-hw + 0.5f, 17.4f, hw - 0.5f, 19.4f, 0.05f, walk);
        Push(0, G, 0);

        // ---- the hall: thick walls with piers, deep round-headed windows, a big doorway
        float hl = H1 - H0, hm = (H0 + H1) / 2, bay = hl / 6; var up = new (float, float, float, float, float)[6]; var dn = new (float, float, float, float, float)[6]; for (int i = 0; i < 6; i++) { float c = -hl / 2 + (i + 0.5f) * bay; up[i] = (c, 2.5f, 4.9f, 7, 1.25f); dn[i] = i == 3 ? (c, 3.2f, 0, 2.3f, 1.6f) : (c, 1.3f, 1.2f, 2.5f, 0.65f); }
        for (int s = 0; s < 2; s++)
        {
            Push(hm, 0, s == 0 ? F : B, s * 180); HoleWallB(-hl / 2, hl / 2, 0, 4.2f, 0, wall, 0.8f, false, dn); HoleWallB(-hl / 2, hl / 2, 4.2f, eave, 0, wall, 0.9f, false, up);
            foreach (var (c, w, yb, sp, ri) in up) { ArchPaneB(c, yb, w, sp, ri, -0.84f, Fac.WinArch, Trim.Brown, 3, 4, 10); NearA(() => { Box(c - w / 2 - 0.2f, yb - 0.2f, 0, c + w / 2 + 0.2f, yb, 0.22f, trim, Side.All); }); }
            foreach (var (c, w, yb, sp, ri) in dn) { bool door = w > 2; ArchPaneB(c, yb + (door ? 0.05f : 0), w, sp, ri, -0.74f, door ? Fac.WinDoor : Fac.WinArch, Trim.Brown, 2, door ? 2 : 3, 10); NearA(() => { if (door) { RimB(c, 0, w, sp, ri, 0, 0.5f, 0.3f, trim, 14); Box(c - 2.3f, 4.45f, 0, c + 2.3f, 4.65f, 0.5f, trim, Side.All); } else for (int k = -2; k <= 2; k++) Bar(new(c + k * 0.24f, yb, -0.12f), new(c + k * 0.24f, sp + ri * 0.8f, -0.12f), 0.05f, 0.05f, iron); }); }
            for (int i = 0; i <= 6; i++) { float x = Math.Clamp(-hl / 2 + i * bay, -hl / 2 + 0.6f, hl / 2 - 0.6f); Box(x - 0.6f, 0, 0, x + 0.6f, 6.8f, 0.8f, wall, Side.Front | Side.Left | Side.Right); Quad(new(x - 0.6f, 6.8f, 0.8f), new(x + 0.6f, 6.8f, 0.8f), new(x + 0.6f, 7.9f, 0), new(x - 0.6f, 7.9f, 0), clay); NearA(() => { Tri(new(x + 0.6f, 6.8f, 0.8f), new(x + 0.6f, 6.8f, 0), new(x + 0.6f, 7.9f, 0), wall); Tri(new(x - 0.6f, 6.8f, 0), new(x - 0.6f, 6.8f, 0.8f), new(x - 0.6f, 7.9f, 0), wall); }); }
            NearA(() => { for (float x = -hl / 2 + 0.5f; x < hl / 2; x += 1.1f) Bar(new(x, eave - 0.02f, 0), new(x, eave - 0.32f, 0.72f), 0.16f, 0.22f, beam); }); EaveG(-hl / 2 - 0.4f, hl / 2 + 0.4f, eave, 0.8f, 0.42f, clay); Pop();
        }
        Box(H0, 0, B, H1, eave, F, wall, Side.Left | Side.Right); GableRoof(H0, H1, B, F, eave, 0.42f, true, clay, beam, wall, 0.8f, 0.4f, false); Push(H1, 0, (B + F) / 2, 90); RoundG(0, 10.4f, 0.05f, 0.8f, Shade, trim, 0.24f); Pop(); Push(H0, 0, (B + F) / 2, -90); RoundG(0, 10.4f, 0.05f, 0.8f, Shade, trim, 0.24f); Pop();

        // ---- the tower: a plain square shaft, three arches on every side under a low roof of tiles
        const float q = 4.3f, belf = 13.8f, topY = 18; Push(-34.2f, 0, -1.2f); var p = Rect(-q, -q, q, q); Walls(p, 0, belf, wall); Band(p, 0, 1.6f, 0.28f, wall, 0.1f, false); NearA(() => { Band(p, belf - 0.35f, belf, 0.22f, trim, 0.1f); Band(p, 9.1f, 9.3f, 0.1f, trim, 0.05f); });
        for (int k = 0; k < 4; k++)
        {
            Push(0, 0, 0, k * 90); Push(0, 0, q); HoleWallB(-q, q, belf, topY, 0, wall, 0.85f, true, (-2.55f, 1.6f, 14.7f, 16.4f, 0.8f), (0, 1.6f, 14.7f, 16.4f, 0.8f), (2.55f, 1.6f, 14.7f, 16.4f, 0.8f));
            NearA(() => { foreach (float x in new[] { -2.55f, 0, 2.55f }) { RimB(x, 14.7f, 1.6f, 16.4f, 0.8f, 0, 0.16f, 0.1f, trim, 8); Railing(new(x - 0.8f, 14.7f, -0.3f), new(x + 0.8f, 14.7f, -0.3f), 0.8f, iron, 0.2f); } Box(-q + 0.3f, 14.45f, 0, q - 0.3f, 14.7f, 0.2f, trim, Side.All); });
            if (k == 0) { WinG(0, 0.1f, 1.9f, 2.6f, 0.04f, trim, Fac.WinDoor, rim: 0.4f, sill: false); WinG(0, 5.6f, 1.1f, 7.4f, 0.04f, trim, cols: 1); NearA(() => { Box(-1.5f, 5.1f, 0, 1.5f, 5.35f, 1.1f, trim, Side.All); Railing(new(-1.4f, 5.35f, 1), new(1.4f, 5.35f, 1), 0.95f, iron, 0.2f); foreach (float x in new[] { -1.2f, 1.2f }) Bar(new(x, 5.1f, 0.9f), new(x, 4.4f, 0), 0.2f, 0.2f, beam); }); WinG(0, 10.2f, 0.7f, 11.4f, 0.04f, trim, Fac.WinDark, cols: 1); }
            else if (k != 1) { WinG(0, 6, 0.9f, 7.6f, 0.04f, trim, Fac.WinDark, cols: 1); WinG(0, 10.2f, 0.7f, 11.4f, 0.04f, trim, Fac.WinDark, cols: 1); }
            Pop(); Pop();
        }
        Flat(-q + 0.1f, -q + 0.1f, q - 0.1f, q - 0.1f, belf + 0.1f, tile); Cap(p, topY - 0.02f, wall, true); CornB(p, topY, 0.4f, 0.35f, trim, 0.5f); HipRoof(-q, q, -q, q, topY + 0.4f, 0.42f, clay, beam, 0.7f, false); Cyl(0, 0, 20.5f, 21, 0.3f, 0.16f, 6, trim); NearA(() => { Dome(0, 21.1f, 0, 0.2f, 1, 6, 3, iron, -1.2f); Bar(new(0, 21.1f, 0), new(0, 22, 0), 0.05f, 0.05f, iron); Bar(new(-0.5f, 21.8f, 0), new(0.5f, 21.8f, 0), 0.05f, 0.05f, iron); }); Pop();

        // ---- the arcade, eight round arches; behind the first half the low wing with its doors, then only the open walk
        float al = E - H1, am = (E + H1) / 2; var arch = new (float, float, float, float, float)[8]; for (int i = 0; i < 8; i++) arch[i] = (-al / 2 + (i + 0.5f) * al / 8, 3, 0, 2.5f, 1.5f); Push(am, 0, F); HoleWallB(-al / 2, al / 2, 0, low, 0, wall, 0.75f, true, arch); NearA(() => { foreach (var (c, w, _, sp, ri) in arch) { RimB(c, 0, w, sp, ri, 0, 0.2f, 0.08f, trim, 10); Bar(new(c, 4.9f, -2.5f), new(c, 4, -2.5f), 0.04f, 0.04f, iron); Cyl(c, -2.5f, 3.5f, 4, 0.14f, 0.24f, 6, LampGlow); } for (int i = 1; i < 8; i++) Box(-al / 2 + i * al / 8 - 0.62f, 2.3f, 0, -al / 2 + i * al / 8 + 0.62f, 2.5f, 0.12f, trim, Side.All); }); Pop();
        Push((W1 + E) / 2, 0, Mid, 180); float ol = E - W1; HoleWallB(-ol / 2, ol / 2, 0, low, 0, wall, 0.75f, true, arch[0..4].Shift(-(arch[0].Item1 + arch[3].Item1) / 2)); NearA(() => { foreach (var (c, w, _, sp, ri) in arch[0..4].Shift(-(arch[0].Item1 + arch[3].Item1) / 2)) RimB(c, 0, w, sp, ri, 0, 0.2f, 0.08f, trim, 10); }); Pop();
        Push(E, 0, (F + Mid) / 2, 90); HoleWallB(-2.5f, 2.5f, 0, low, 0, wall, 0.5f, true, (0, 2.8f, 0, 2.5f, 1.4f)); NearA(() => RimB(0, 0, 2.8f, 2.5f, 1.4f, 0, 0.2f, 0.08f, trim, 10)); Pop();
        GableRoof(W1, E, Mid, F, low, 0.4f, true, clay, beam, wall, 0.6f, 0.4f, false); GableRoof(H1, W1, B, F, low, 0.36f, true, clay, beam, wall, 0.6f, 0.3f, false);
        Push(am, 0, F); EaveG(-al / 2, al / 2 + 0.4f, low, 0.6f, 0.38f, clay); Pop(); Push((H1 + W1) / 2, 0, B, 180); EaveG(-8, 8, low, 0.6f, 0.36f, clay); Pop(); Push((W1 + E) / 2, 0, Mid, 180); EaveG(-ol / 2 - 0.4f, ol / 2, low, 0.6f, 0.4f, clay); Pop(); Push(-34.2f, 0, -1.2f); for (int k = 0; k < 4; k++) { Push(0, 0, 0, k * 90); Push(0, 0, q); EaveG(-q, q, topY + 0.4f + 0.29f, 0.7f, 0.42f, clay); Pop(); Pop(); } Pop(); Box(H1, 0, B, W1, low, Mid, wall, Side.Front | Side.Back | Side.Right); Push((H1 + W1) / 2, 0, Mid); foreach (float x in new[] { -5.6f, 0, 5.6f }) WinG(x, 0.08f, 2, 2.4f, 0.04f, trim, Fac.WinDoor, sill: false); Pop(); Push((H1 + W1) / 2, 0, B, 180); foreach (float x in new[] { -5.6f, 0, 5.6f }) WinG(x, 1.1f, 1.6f, 2.6f, 0.04f, trim); Pop(); Push(W1, 0, -6.5f, 90); WinG(0, 1.1f, 1.6f, 2.6f, 0.04f, trim); Pop(); Flat(H1, Mid, E, F, 0.02f, tile);
        NearA(() => { for (float x = H1 + 0.5f; x < E; x += 1.1f) { Bar(new(x, low - 0.02f, F), new(x, low - 0.24f, F + 0.55f), 0.14f, 0.2f, beam); Bar(new(x, low + 0.02f, x < W1 ? B : Mid), new(x, low - 0.22f, (x < W1 ? B : Mid) - 0.55f), 0.14f, 0.2f, beam); } });
        Pop();
        // ---- the garden
        foreach (float x in new[] { -38, -27, -19.5f, 1.5f, 9 }) Shrub(x, F + 1.9f, 0.6f, 0.9f + G, x < -30 ? 0xA83270u : 0x4C6130u); Bench(14, ter - 1.6f, 180); Bench(28, ter - 1.6f, 180);
        Tree(-42, 18, 7, 9); Tree(-30, 21.5f, 6, 8); Tree(20, 15.2f, 7, 9); Tree(38, 20.8f, 8, 10); Tree(-24, -19, 9, 11); Tree(2, -19.5f, 9, 12); Tree(30, -10, 8, 10); Tree(42, -19, 9, 11); Tree(-43, -20, 8, 10); Palm(3, 14.5f, 10); Palm(-20, 14.5f, 11);
        for (int s = -1; s <= 1; s += 2) for (int i = 0; i < 3; i++) Shrub(-12 + s * 3.2f, 13.6f + i * 1.3f, 0.45f, 0.6f, i % 2 == 0 ? 0x6E4A86u : 0x4C6130u); Top = 22;
    }

    // ------------------------------------------------------------ the church with the blue dome, 1959

    /// <summary>The front looks at the street, the bell tower stands on its right, the dome over the crossing two thirds of the way back.</summary>
    void LmImmaculata()
    {
        Base(Lawn); Rigid(0, 0); var wall = M(Tex.Plaster, 0xF1E8D4); var stone = M(Tex.Plaster, 0xDDD0B4); var clay = M(Tex.ClayTile, 0xA9583C); var beam = M(Tex.Plank, 0x5A4030); var gold = M(Tex.Plain, 0xD8AE4A); var white = M(Tex.Plain, 0xF3F1EA); var walk = M(Tex.Paver, 0xC7BBA4); var blue = M(Tex.Plain, 0x1E57A6);
        const float Z = 32, N = 8, A = 12, eave = 15.5f, zc = -12, K = 9.4f, T = 22.5f, tw = 7.4f, crown = 20, X0 = -4.6f;
        uint Tile(float a, float v) { if (v < 0.05f) return 0xE8E2CF; if (v < 0.09f) return 0xD8AE4A; float s = a * 8; s = MathF.Abs(s - MathF.Round(s)); if (s < 0.05f) return 0x9CC4E6; int h = (int)(a * 977) * 31 + (int)(v * 613) * 17; return (h % 5) switch { 0 => 0x2468BC, 1 => 0x1B4F9C, 2 => 0x2F78CC, _ => 0x1F5CAE }; }

        // ---- nave and aisles
        float nl = Z - 1 - (zc + K), nm = (Z - 1 + zc + K) / 2, sl = Z - 1 - X0, sm = (Z - 1 + X0) / 2; var cl = new (float, float, float, float, float)[7]; var lo = new (float, float, float, float, float)[7]; for (int i = 0; i < 7; i++) { cl[i] = (-nl / 2 + (i + 0.5f) * nl / 7, 1.7f, 10.6f, 13, 0.85f); lo[i] = (-sl / 2 + (i + 0.5f) * sl / 7, 1.8f, 2, 4.9f, 0.9f); }
        for (int s = -1; s <= 1; s += 2)
        {
            Push(s * N, 0, nm, s * 90); HoleWallB(-nl / 2, nl / 2, 9, eave, 0, wall, 0.5f, false, cl); foreach (var (c, w, yb, sp, ri) in cl) { ArchPaneB(c, yb, w, sp, ri, -0.44f, Fac.WinArch, Trim.Blue, 2, 4, 8); NearA(() => RimB(c, yb, w, sp, ri, 0, 0.2f, 0.12f, stone, 8)); } NearA(() => { Box(-nl / 2, eave - 0.75f, 0, nl / 2, eave - 0.3f, 0.3f, stone, Side.Front | Side.Bottom | Side.Top); for (int i = 1; i < 7; i++) Box(-nl / 2 + i * nl / 7 - 0.35f, 9, 0, -nl / 2 + i * nl / 7 + 0.35f, eave - 0.75f, 0.25f, wall, Side.Front | Side.Left | Side.Right); }); Pop();
            Push(s * A, 0, sm, s * 90); HoleWallB(-sl / 2, sl / 2, 0, 7.8f, 0, wall, 0.5f, false, lo); foreach (var (c, w, yb, sp, ri) in lo) { ArchPaneB(c, yb, w, sp, ri, -0.44f, Fac.WinArch, Trim.Blue, 2, 4, 8); NearA(() => { RimB(c, yb, w, sp, ri, 0, 0.22f, 0.14f, stone, 8); Box(c - 1.3f, yb - 0.25f, 0, c + 1.3f, yb, 0.28f, stone, Side.All); }); }
            for (int i = 0; i <= 7; i++) { float x = Math.Clamp(-sl / 2 + i * sl / 7, -sl / 2 + 0.5f, sl / 2 - 0.5f); Box(x - 0.45f, 0, 0, x + 0.45f, 6.4f, 0.7f, wall, Side.Front | Side.Left | Side.Right | Side.Top); } ShedRoof(-sl / 2, sl / 2, -A + N, 0.7f, 7.4f, 9.5f, clay, beam, 0.2f); Pop();
        }
        Quad(new(-A, 0, Z - 1), new(-N, 0, Z - 1), new(-N, 9.6f, Z - 1), new(-A, 7.8f, Z - 1), wall); Quad(new(N, 0, Z - 1), new(A, 0, Z - 1), new(A, 7.8f, Z - 1), new(N, 9.6f, Z - 1), wall); GableRoof(-N, N, zc + K, Z - 1.2f, eave, 0.4f, false, clay, beam, wall, 0.7f, 0, false);

        // ---- transept, choir, crossing
        for (int s = -1; s <= 1; s += 2)
        {
            float x0 = s * K, x1 = s * T; Push(0, 0, zc); for (int b = 0; b < 2; b++) { Push(s * (K + T) / 2, 0, b == 0 ? tw : -tw, b * 180); float h = (T - K) / 2; HoleWallB(-h, h, 0, 15, 0, wall, 0.5f, false, (-3, 1.9f, 6, 11, 0.95f), (3, 1.9f, 6, 11, 0.95f)); foreach (float c in new[] { -3f, 3 }) { ArchPaneB(c, 6, 1.9f, 11, 0.95f, -0.44f, Fac.WinArch, Trim.Blue, 2, 5, 8); NearA(() => { RimB(c, 6, 1.9f, 11, 0.95f, 0, 0.24f, 0.15f, stone, 8); Box(c - 1.4f, 5.7f, 0, c + 1.4f, 6, 0.3f, stone, Side.All); }); } NearA(() => Box(-h, 14.2f, 0, h, 14.7f, 0.3f, stone, Side.Front | Side.Bottom | Side.Top)); Pop(); }
            Push(x1, 0, 0, s * 90); Quad(new(-tw, 0, 0), new(tw, 0, 0), new(tw, 15, 0), new(-tw, 15, 0), wall); WinG(0, 0.1f, 2.6f, 3.4f, 0.04f, stone, Fac.WinDoor, rim: 0.5f, sill: false); foreach (float c in new[] { -4.2f, 4.2f }) WinG(c, 5.5f, 1.8f, 10.5f, 0.04f, stone, t: Trim.Blue, rows: 5); RoundG(0, 11.4f, 0.05f, 1.6f, blue, stone, 0.4f); foreach (float c in new[] { -tw + 0.6f, tw - 0.6f }) Box(c - 0.6f, 0, 0, c + 0.6f, 14.2f, 0.4f, wall, Side.NoBottom); NearA(() => CrossG(0, 6.2f, 0.12f, 2.6f, stone)); Pop();
            GableRoof(Math.Min(x0, x1), Math.Max(x0, x1), -tw, tw, 15, 0.4f, true, clay, beam, wall, 0.7f, 0.4f, false); for (int b = 0; b < 2; b++) { Push(s * (K + T) / 2, 0, b == 0 ? tw : -tw, b * 180); EaveG(-(T - K) / 2, (T - K) / 2, 15, 0.7f, 0.4f, clay); Pop(); } Pop();
        }
        GableRoof(-7, 7, zc - K - 7.6f, zc - K, 13.4f, 0.4f, false, clay, beam, wall, 0.6f, 0.3f, false); float zb = zc - K - 7.6f; Box(-7, 0, zb, 7, 13.4f, zc - K, wall, Side.Left | Side.Right | Side.Back); foreach (int s in new[] { -1, 1 }) { Push(s * 7, 0, zb + 3.8f, s * 90); WinG(0, 6, 1.8f, 10, 0.04f, stone, t: Trim.Blue, rows: 5); Pop(); }
        var aps = new Vector2[] { new(-6.2f, zb), new(6.2f, zb), new(6.2f, zb - 1.6f), new(3, zb - 5), new(-3, zb - 5), new(-6.2f, zb - 1.6f) }; Walls(aps, 0, 10.6f, wall, skipEdge: 0); CornB(aps, 10.1f, 0.5f, 0.4f, stone, 0.3f); var ag = Grow(aps, 0.5f); for (int i = 1; i < 6; i++) { var a = ag[i]; var b = ag[(i + 1) % 6]; Tri(new(a.X, 10.62f, a.Y), new(b.X, 10.62f, b.Y), new(0, 12.9f, zb + 0.02f), clay); } for (int i = 2; i < 5; i++) FaceG(aps[i], aps[i + 1], len => WinG(len / 2, 4, 1.4f, 7.4f, 0.04f, stone, t: Trim.Blue, rows: 4));
        Push(0, 0, zc); var cross = Rect(-K, -K, K, K); Walls(cross, 0, crown, wall); CornB(cross, crown - 0.9f, 0.9f, 0.6f, stone, 0.5f); Cap(cross, crown - 0.02f, stone); QuoinsG(cross, 9.8f, crown - 0.9f, 0.7f, stone); foreach (var c in Rect(-K + 0.5f, -K + 0.5f, K - 0.5f, K - 0.5f)) UrnB(c.X, crown, c.Y, 2.2f, stone);
        // the drum with a window on each of its eight sides, the dome of blue mosaic, the statue
        var oct = Ngon(0, 0, 8.6f, 8, 0.5f); Walls(oct, crown - 0.02f, 24.2f, wall); Band(oct, crown, crown + 0.5f, 0.25f, stone, 0.1f, false); for (int i = 0; i < 8; i++) { FaceG(oct[i], oct[(i + 1) % 8], len => { foreach (float d in new[] { -1.55f, 0, 1.55f }) WinG(len / 2 + d, 20.9f, 0.95f, 22.5f, 0.04f, stone, t: Trim.Blue, cols: 1, rows: 3, rim: 0.16f); }); Box(oct[i].X - 0.4f, crown, oct[i].Y - 0.4f, oct[i].X + 0.4f, 24.2f, oct[i].Y + 0.4f, stone, Side.NoBottom); }
        CornB(oct, 24, 0.7f, 0.65f, stone, 1.2f); TileDomeB(0, 24.68f, 0, 7.75f, 0.95f, 128, 18, Tile); LatheB(0, 0, 10, white, (1.25f, 31.85f), (1.25f, 32.2f), (0.75f, 32.4f), (0.7f, 33.3f), (1, 33.45f), (1, 33.65f), (0.02f, 33.66f)); FigureB(0, 33.6f, 0, 3.4f, white); NearA(() => { foreach (int s in new[] { -1, 1 }) { Bar(new(s * 0.4f, 36.2f, 0), new(s * 0.75f, 35.2f, 0.3f), 0.2f, 0.2f, white, true); } HoopA(0, 37.1f, 0, 0.42f, 0.06f, 10, gold); }); Pop();

        // ---- the front: a curved parapet, a tall portal of pale stone, a round window
        Box(-10, 0, Z - 1.2f, 10, 17, Z, wall, Side.Ring); var half = new Vector2[] { new(-10, 17.6f), new(-8.2f, 17.6f), new(-7.3f, 17.9f), new(-6.6f, 18.6f), new(-6.1f, 19.6f), new(-5.3f, 20.3f), new(-4.2f, 20.5f), new(-3.4f, 20.9f), new(-2.7f, 21.9f), new(-1.5f, 22.7f), new(0, 23) }; var top = new Vector2[21]; for (int i = 0; i < 11; i++) { top[i] = half[i]; top[20 - i] = new(-half[i].X, half[i].Y); } ProfileA(top, 17, Z - 1.2f, Z, wall, stone); CrossG(0, 23, Z - 0.6f, 2.8f, stone); UrnB(-9.4f, 17.7f, Z - 0.6f, 2.4f, stone);
        Push(0, 0, Z); foreach (int s in new[] { -1, 1 }) { Box(s * 9.4f - 0.6f, 0, 0, s * 9.4f + 0.6f, 16.2f, 0.35f, stone, Side.NoBottom); WinG(s * 6.9f, 7, 1.3f, 10, 0.04f, stone, t: Trim.Blue, rows: 4); WinG(s * 6.9f, 0.1f, 1.9f, 2.9f, 0.04f, stone, Fac.WinDoor, rim: 0.35f, sill: false); } Box(-10.1f, 16.2f, 0, 10.1f, 16.9f, 0.5f, stone, Side.NoBottom | Side.Bottom);
        HoleWallB(-4.7f, 4.7f, 0, 8.8f, 1, stone, 1, false, (0, 3.6f, 0, 5.2f, 1.8f)); Box(-4.7f, 0, 0, 4.7f, 8.8f, 1, stone, Side.Left | Side.Right); ArchPaneB(0, 0.1f, 3.6f, 5.2f, 1.8f, 0.05f, Fac.WinDoor, Trim.Brown, 2, 3, 12); Box(-5, 8.8f, 0, 5, 9.6f, 1.75f, stone, Side.All); NearA(() => { RimB(0, 0, 3.6f, 5.2f, 1.8f, 1, 0.3f, 0.22f, white, 14); RimB(0, 0, 4.3f, 5.2f, 2.15f, 1, 0.16f, 0.32f, stone, 14); foreach (float x in new[] { -4.15f, -2.85f, 2.85f, 4.15f }) { BoxC(x, 0, 1.35f, 0.9f, 1.3f, 0.7f, stone); ColB(x, 1.4f, 1.3f, 8.8f, 0.29f, stone, 10); } for (int i = 0; i < 24; i++) BoxC(-4.7f + i * 0.41f, 9, 1.8f, 0.2f, 0.25f, 0.16f, white, Side.All); });
        Box(-3.5f, 9.6f, 0, 3.5f, 13.6f, 0.7f, stone, Side.NoBottom); Box(-3.8f, 13.6f, 0, 3.8f, 14.15f, 1.35f, stone, Side.All); ArchPaneB(0, 10.1f, 1.6f, 12.1f, 0.8f, 0.73f, Fac.WinDark, Trim.Stone, 1, 1, 8); NearA(() => { RimB(0, 10.1f, 1.6f, 12.1f, 0.8f, 0.7f, 0.24f, 0.3f, white, 10); FigureB(0, 10.1f, 1, 2.3f, white); foreach (float x in new[] { -2.9f, -1.7f, 1.7f, 2.9f }) ColB(x, 1, 9.6f, 13.6f, 0.2f, stone, 8); foreach (int s in new[] { -1, 1 }) { UrnB(s * 4.4f, 9.6f, 0.9f, 1.9f, stone); for (int i = 0; i < 6; i++) { float a = i * 0.32f; Bar(new(s * (5 - MathF.Sin(a) * 1.4f), 9.7f + (1 - MathF.Cos(a)) * 2.4f, 0.3f), new(s * (5 - MathF.Sin(a + 0.32f) * 1.4f), 9.7f + (1 - MathF.Cos(a + 0.32f)) * 2.4f, 0.3f), 0.3f, 0.5f, stone); } for (int i = 0; i < 9; i++) { BoxC(s * 2.32f, 9.9f + i * 0.4f, 0.75f, 0.26f, 0.24f, 0.16f, white, Side.All); BoxC(s * 3.5f, 1.6f + i * 0.72f, 1.05f, 0.34f, 0.4f, 0.16f, white, Side.All); } } });
        RoundG(0, 17.6f, 0.52f, 1.35f, blue, stone, 0.45f, 24); NearA(() => { for (int i = 0; i < 8; i++) { float a = MathF.Tau * i / 8; Bar(new(MathF.Cos(a) * 0.3f, 17.6f + MathF.Sin(a) * 0.3f, 0.56f), new(MathF.Cos(a) * 1.35f, 17.6f + MathF.Sin(a) * 1.35f, 0.56f), 0.08f, 0.08f, stone); } }); Pop();
        for (int i = 0; i < 5; i++) Box(-9.6f - i * 0.12f, 0, Z, 9.6f + i * 0.12f, 0.6f - i * 0.12f, Z + 2.4f + i * 0.4f, walk, Side.Front | Side.Left | Side.Right | Side.Top);

        // ---- the bell tower on the right
        Push(14.1f, 0, 26.9f); const float q = 4.2f; var sh = Rect(-q, -q, q, q); Walls(sh, 0, 23, wall); Band(sh, 0, 1.6f, 0.25f, stone, 0.1f, false); QuoinsG(sh, 1.6f, 22, 0.85f, stone); NearA(() => { Band(sh, 11.6f, 12, 0.2f, stone, 0.1f); }); CornB(sh, 22.2f, 0.9f, 0.7f, stone, 1.2f); Cap(sh, 23, stone);
        for (int k = 0; k < 4; k++) { Push(0, 0, 0, k * 90); Push(0, 0, q); WinG(0, 15, 1.1f, 18.6f, 0.04f, stone, Fac.WinDark, cols: 1); if (k < 2) WinG(0, 5.5f, 1.1f, 8.5f, 0.04f, stone, t: Trim.Blue, cols: 1); if (k == 1) WinG(0, 0.1f, 1.5f, 2.6f, 0.04f, stone, Fac.WinDoor, sill: false); Pop(); Pop(); }
        void Stage(float r, float y0, float y1, float w, float spring, float wide)
        {
            var s = Rect(-r, -r, r, r); HoleRingB(s, y0, y1, wall, 0.7f, w, y0 + 0.9f, spring, w / 2); Cap(s, y0 + 0.1f, stone); Cap(s, y1 - 0.02f, wall, true); CornB(s, y1, 0.85f, 0.6f, stone, 1.2f); Cap(s, y1 + 0.84f, stone); foreach (var c in Rect(-wide, -wide, wide, wide)) UrnB(c.X, y0, c.Y, 2.4f, stone);
            for (int k = 0; k < 4; k++) { Push(0, 0, 0, k * 90); Push(0, 0, r); NearA(() => { RimB(0, y0 + 0.9f, w, spring, w / 2, 0, 0.28f, 0.16f, stone, 10); foreach (int e in new[] { -1, 1 }) { ColB(e * (w / 2 + 0.75f), 0.25f, y0, y1, 0.24f, stone, 8); } Railing(new(-w / 2, y0 + 0.9f, -0.35f), new(w / 2, y0 + 0.9f, -0.35f), 0.9f, stone, 0.3f); }); Pop(); Pop(); } NearA(() => { Bar(new(-r + 0.7f, spring + 0.4f, 0), new(r - 0.7f, spring + 0.4f, 0), 0.24f, 0.3f, beam); LatheB(0, 0, 10, M(Tex.Plain, 0x6E5A34), (0.8f, spring - 1.4f), (0.55f, spring - 0.9f), (0.42f, spring - 0.1f), (0.1f, spring + 0.25f)); });
        }
        Stage(3.6f, 23, 30.4f, 2.6f, 27.4f, 3.95f); Stage(2.85f, 31.2f, 37.4f, 2, 34.9f, 3.3f);
        var bo = Ngon(0, 0, 2.5f, 8, 0.5f); HoleRingB(bo, 38.2f, 41.4f, wall, 0.4f, 0.95f, 38.8f, 40.2f, 0.47f); Cap(bo, 38.25f, stone); Cap(bo, 41.35f, wall, true); CornB(bo, 41.3f, 0.5f, 0.35f, stone, 0.6f); foreach (var c in Rect(-2.6f, -2.6f, 2.6f, 2.6f)) UrnB(c.X, 38.2f, c.Y, 1.9f, stone);
        TileDomeB(0, 41.75f, 0, 2.35f, 1.1f, 64, 12, Tile); LatheB(0, 0, 8, stone, (0.6f, 44.1f), (0.5f, 44.4f), (0.45f, 45.6f), (0.65f, 45.7f), (0.6f, 45.9f), (0.06f, 47)); Dome(0, 47.1f, 0, 0.32f, 1, 8, 4, gold, -1.3f); CrossG(0, 47.3f, 0, 3.7f, gold); Pop();

        // ---- outside
        Flat(-hw + 0.4f, Z - 0.5f, hw - 0.4f, hd - 0.3f, 0.06f, walk); Flat(-hw + 1, -30, -hw + 3.4f, Z, 0.055f, walk); Flat(hw - 3.4f, -30, hw - 1, Z, 0.055f, walk);
        foreach (float x in new[] { -25, -19, -13.5f, 23.5f }) { var bed = Rect(x - 1.3f, 34.6f, x + 1.3f, 37.2f); Walls(bed, 0, 0.5f, stone); Cap(bed, 0.5f, M(Tex.Soil, 0x5B4636)); Palm(x, 35.9f, 12 + ((int)MathF.Abs(x) % 3)); } LampPost(-10.5f, 38.4f, 4.2f); LampPost(10.5f, 38.4f, 4.2f); Bench(-16.2f, 37.9f, 180); Bench(-22, 37.9f, 180);
        for (int i = 0; i < 5; i++) { Shrub(-13.8f, 26 - i * 5, 0.7f, 1.1f, i % 2 == 0 ? 0xA83270u : 0x4C6130u); Shrub(13.8f, 17 - i * 4, 0.7f, 1.1f); } Tree(-19, 22, 8, 10); Tree(-18.5f, 9, 8, 11); Tree(19, 13, 8, 10); Tree(20, 2, 7, 9); Tree(-17, -30, 9, 11); Tree(17, -30, 9, 11); Tree(-15, -36.5f, 7, 9); Tree(14, -36.5f, 7, 9); Top = 51;
    }

    // ------------------------------------------------------------ the Balboa Theatre, 1924

    /// <summary>Five storeys along two streets; the corner between them is cut off and rises two more, with a dome of tiles.</summary>
    void LmBalboa()
    {
        Base(Slabs); Rigid(0, 0); var wall = M(Tex.Plaster, 0xEADFC4); var orn = M(Tex.Plaster, 0xD9C8A0); var plain = M(Tex.Plaster, 0xD8CCB2); var clay = M(Tex.ClayTile, 0xA2563C); var dark = M(Tex.Plain, 0x2A2724); var gold = M(Tex.Plain, 0xD6A437); var teal = M(Tex.Plain, 0x2D7F86); var red = M(Tex.Plain, 0x7E2A24);
        const float L = -23, Rt = 23, F = 13, B = -15, C = 6, G0 = 5.8f, S = 3.65f, H = G0 + 4 * S; const float Tl = 13, Tb = F - C - 4.4f, H7 = H + 2 * S;
        var p = new Vector2[] { new(L, F), new(Rt - C, F), new(Rt, F - C), new(Rt, B), new(L, B) }; var tp = new Vector2[] { new(Tl, F), new(Rt - C, F), new(Rt, F - C), new(Rt, Tb), new(Tl, Tb) };

        void Ground(float len, int n, int gate)
        {
            var holes = new (float, float, float, float, float)[n]; float b = len / n; for (int i = 0; i < n; i++) holes[i] = ((i + 0.5f) * b, Math.Min(b - 0.85f, 3), 0, 2.9f, 1.25f); HoleWallB(0, len, 0, G0, 0, wall, 0.5f, false, holes);
            for (int i = 0; i < n; i++) { var (c, w, _, sp, ri) = holes[i]; bool way = i == gate || i == gate + 1; ArchPaneB(c, 0.06f, w, sp, ri, -0.45f, way ? Fac.WinDoor : Fac.WinShop, way ? Trim.Brown : Trim.Bronze, 2, way ? 2 : 1, 10); NearA(() => { RimB(c, 0, w, sp, ri, 0, 0.24f, 0.16f, orn, 10); Box(c - 0.2f, sp + ri - 0.05f, 0, c + 0.2f, sp + ri + 0.5f, 0.3f, orn, Side.All); if (!way) Box(c - w / 2, 0, -0.44f, c + w / 2, 0.55f, -0.3f, teal, Side.Front | Side.Top); Box(c - w / 2, 2.8f, -0.44f, c + w / 2, 2.92f, -0.34f, dark, Side.Front | Side.Top | Side.Bottom); }); }
            NearA(() => { for (int i = 0; i <= n; i++) { float x = Math.Clamp(i * b, 0.28f, len - 0.28f); Box(x - 0.28f, 0, 0, x + 0.28f, 2.7f, 0.12f, orn, Side.NoBottom); Box(x - 0.36f, 2.7f, 0, x + 0.36f, 2.95f, 0.22f, orn, Side.All); } });
        }
        void Floors(float len, int n)
        {
            Quad(new(0, G0, 0), new(len, G0, 0), new(len, H, 0), new(0, H, 0), wall); float b = len / n; for (int i = 0; i < n; i++) { float c = (i + 0.5f) * b; for (int k = 0; k < 3; k++) { float y = G0 + k * S + 0.95f; Pane(c - 0.9f, y, c + 0.9f, y + 2.05f, 0.04f, Fac.WinSash, Trim.Cream, 2, 1); NearA(() => { Box(c - 1.1f, y - 0.2f, 0, c + 1.1f, y, 0.24f, orn, Side.All); Box(c - 1.1f, y + 2.05f, 0, c + 1.1f, y + 2.25f, 0.18f, orn, Side.All); foreach (int s in new[] { -1, 1 }) Box(c + s * 1.0f - 0.09f, y, 0, c + s * 1.0f + 0.09f, y + 2.05f, 0.12f, orn, Side.Front | Side.Left | Side.Right); if (k == 2) { BoxC(c, y + 2.3f, 0.1f, 0.5f, 0.42f, 0.2f, orn); } }); } foreach (float d in new[] { -0.62f, 0.62f }) WinG(c + d, H - 2.75f, 1, H - 1.45f, 0.04f, orn, t: Trim.Cream, cols: 1, rows: 2, rim: 0.13f); NearA(() => ColB(c, 0.14f, H - 2.75f, H - 1.35f, 0.09f, orn, 6)); }
            NearA(() => { for (int i = 0; i <= n; i++) { float x = Math.Clamp(i * b, 0.2f, len - 0.2f); Box(x - 0.2f, H - 3.1f, 0, x + 0.2f, H - 0.7f, 0.2f, orn, Side.NoBottom); } int m = (int)(len / 0.62f); float w = len / m; for (int i = 0; i < m; i++) { BoxC((i + 0.5f) * w, H - 0.55f, 0.16f, 0.26f, 0.5f, 0.32f, orn, Side.NoBottom | Side.Bottom); Tri(new((i + 0.08f) * w, G0 + 0.12f, 0.2f), new((i + 0.92f) * w, G0 + 0.12f, 0.2f), new((i + 0.5f) * w, G0 + 0.52f, 0.2f), i % 2 == 0 ? teal : gold); } });
        }
        FaceG(p[0], p[1], len => { Ground(len, 11, 4); Floors(len, 11); }); FaceG(p[1], p[2], len => Ground(len, 2, 9)); FaceG(p[2], p[3], len => { Ground(len, 6, 9); Floors(len, 6); });
        // the bands along both streets, the cornice, a roof edge of tiles
        foreach (int e in new[] { 0, 1, 2 }) { Band(p, G0 - 0.25f, G0 + 0.05f, 0.32f, orn, 0.1f, true, e); Band(p, G0 + 0.05f, G0 + 0.6f, 0.18f, wall, 0.1f, false, e); if (e != 1) { Band(p, H - 3.15f, H - 2.95f, 0.2f, orn, 0.1f, true, e); Band(p, H, H + 0.35f, 0.75f, orn, 0.3f, true, e); } }
        FaceG(p[0], p[1], len => { len -= Rt - C - Tl; Quad(new(-0.1f, H + 0.36f, 0.85f), new(len, H + 0.36f, 0.85f), new(len, H + 1.35f, -0.4f), new(-0.1f, H + 1.35f, -0.4f), clay); Quad(new(len, H - 0.02f, -0.5f), new(0, H - 0.02f, -0.5f), new(0, H + 1.35f, -0.4f), new(len, H + 1.35f, -0.4f), plain); Tri(new(-0.1f, H + 0.36f, -0.4f), new(-0.1f, H + 0.36f, 0.85f), new(-0.1f, H + 1.35f, -0.4f), orn); });
        FaceG(new(Rt, Tb), p[3], len => { Quad(new(0, H + 0.36f, 0.85f), new(len + 0.1f, H + 0.36f, 0.85f), new(len + 0.1f, H + 1.35f, -0.4f), new(0, H + 1.35f, -0.4f), clay); Quad(new(len, H - 0.02f, -0.5f), new(0, H - 0.02f, -0.5f), new(0, H + 1.35f, -0.4f), new(len, H + 1.35f, -0.4f), plain); Tri(new(len + 0.1f, H + 0.36f, 0.85f), new(len + 0.1f, H + 0.36f, -0.4f), new(len + 0.1f, H + 1.35f, -0.4f), orn); });
        Cap(p, H, M(Tex.Gravel, 0xA59C8C));

        // ---- the corner, seven storeys: a tall ornate field on the cut, arched windows on top, the dome
        FaceG(p[1], p[2], len =>
        {
            Quad(new(0, G0, 0), new(len, G0, 0), new(len, H7, 0), new(0, H7, 0), wall); float m = len / 2; foreach (float s in new[] { 0.55f, len - 0.55f }) Box(s - 0.55f, G0 + 0.6f, 0, s + 0.55f, H7 - 0.6f, 0.3f, orn, Side.NoBottom);
            for (int k = 0; k < 4; k++) { float y = G0 + k * S + 1; foreach (float c in new[] { m - 1.6f, m + 1.6f }) { if (k == 3) WinG(c, y, 1.7f, y + 1.35f, 0.04f, orn, t: Trim.Cream); else { Pane(c - 0.95f, y, c + 0.95f, y + 2.05f, 0.04f, Fac.WinSash, Trim.Cream, 2, 1); NearA(() => { Box(c - 1.2f, y - 0.2f, 0, c + 1.2f, y, 0.3f, orn, Side.All); Box(c - 1.2f, y + 2.05f, 0, c + 1.2f, y + 2.3f, 0.26f, orn, Side.All); }); } } NearA(() => { ColB(m, 0.2f, y - 0.2f, y + 2.3f, 0.17f, orn, 8); if (k == 0) { Box(m - 3, y - 0.45f, 0, m + 3, y - 0.2f, 1.1f, orn, Side.All); Railing(new(m - 2.9f, y - 0.2f, 1), new(m + 2.9f, y - 0.2f, 1), 0.95f, dark, 0.22f); } }); }
        });
        for (int i = 0; i < 5; i++) FaceG(tp[i], tp[(i + 1) % 5], len =>
        {
            if (i != 1) Quad(new(0, H, 0), new(len, H, 0), new(len, H7, 0), new(0, H7, 0), wall); int n = Math.Max(1, (int)(len / 2.7f)); for (int k = 0; k < n; k++) { float c = (k + 0.5f) * len / n; if (i == 1) c = len / 2 + (k - (n - 1) / 2f) * 2.05f; WinG(c, H + 1.5f, 1.45f, H + 4.6f, 0.04f, orn, t: Trim.Cream, rows: 4, rim: 0.24f); NearA(() => { BoxC(c, H + 5.6f, 0.14f, 0.55f, 0.55f, 0.28f, orn, Side.All); }); } NearA(() => { int m = (int)(len / 0.55f); for (int k = 0; k < m; k++) BoxC((k + 0.5f) * len / m, H7 - 0.85f, 0.14f, 0.24f, 0.5f, 0.28f, orn, Side.All); });
        });
        Band(tp, H + 0.85f, H + 1.15f, 0.28f, orn, 0.1f); CornB(tp, H7 - 0.35f, 0.8f, 0.8f, orn, 1); Cap(tp, H7 + 0.43f, orn); foreach (var c in Grow(tp, -0.1f)) UrnB(c.X, H7 + 0.43f, c.Y, 2.1f, orn);
        uint[] ring = { 0x20282E, 0xD9A52E, 0x2D7F86, 0xEFE4C6, 0x20282E, 0xD9A52E, 0xA8452E }; uint Tile(float a, float v) { if (v < 0.07f) return 0xEFE4C6; float s = a * 8; s = MathF.Abs(s - MathF.Floor(s) - 0.5f) * 2; return ring[(int)MathF.Floor(v * 9 - s * 2.2f + 21) % 7]; }
        Push(17.9f, 0, 7.6f); var oct = Ngon(0, 0, 4.3f, 8, 0.5f); Walls(oct, H7 + 0.4f, H7 + 2, wall); NearA(() => ZigD(oct, H7 + 0.85f, H7 + 1.5f, 0.05f, teal, gold, 0.55f)); Band(oct, H7 + 1.8f, H7 + 2.1f, 0.25f, orn, 0.7f); TileDomeB(0, H7 + 2.08f, 0, 4, 0.98f, 96, 28, Tile);
        float yt = H7 + 5.9f; Cyl(0, 0, yt, yt + 0.4f, 0.95f, 0.8f, 8, orn); Cyl(0, 0, yt + 0.4f, yt + 1.5f, 0.4f, 0.4f, 8, teal, false); NearA(() => { for (int i = 0; i < 6; i++) { float a = MathF.Tau * i / 6; Cyl(MathF.Sin(a) * 0.62f, MathF.Cos(a) * 0.62f, yt + 0.4f, yt + 1.5f, 0.08f, 0.08f, 5, orn, false); } }); Cyl(0, 0, yt + 1.5f, yt + 1.7f, 0.85f, 0.8f, 8, orn); Dome(0, yt + 1.7f, 0, 0.7f, 1, 10, 4, gold); Bar(new(0, yt + 2.3f, 0), new(0, yt + 3.4f, 0), 0.08f, 0.08f, dark); Pop();

        // ---- the marquee over the entrance and the upright sign
        Push(L + 5.5f * 40 / 11, 0, F); var mq = new Vector2[] { new(-4.4f, 2.75f), new(4.4f, 2.75f), new(4.4f, 0.02f), new(-4.4f, 0.02f) }; Walls(mq, 4.75f, 6.1f, red, skipEdge: 2); Cap(mq, 6.1f, dark); Cap(mq, 4.75f, orn, true); Band(mq, 6, 6.2f, 0.12f, gold, 0.1f); Band(mq, 4.68f, 4.86f, 0.12f, gold, 0.1f);
        for (int i = 0; i < 4; i++) { if (i == 2) continue; FaceG(mq[i], mq[(i + 1) % 4], len => { Quad(new(0.25f, 4.98f, 0.03f), new(len - 0.25f, 4.98f, 0.03f), new(len - 0.25f, 5.88f, 0.03f), new(0.25f, 5.88f, 0.03f), Glow(0xF6EFD8)); if (i == 0) TextD("BALBOA", len / 2, 5.08f, 0.7f, 0.06f, dark); }); } NearA(() => { foreach (float x in new[] { -3.6f, 3.6f }) Bar(new(x, 6.1f, 2.5f), new(x, 9.2f, 0), 0.07f, 0.07f, dark); });
        Box(-0.28f, 8, 0.35f, 0.28f, 18.2f, 1.85f, red, Side.All); NearA(() => { foreach (float y in new[] { 8.8f, 13, 17.4f }) Bar(new(0, y, 0), new(0, y, 0.4f), 0.16f, 0.16f, dark); foreach (int s in new[] { -1, 1 }) { Push(s * 0.28f, 0, 1.1f, s * 90); for (int i = 0; i < 6; i++) TextD("BALBOA"[i].ToString(), 0, 16.5f - i * 1.58f, 1.15f, 0.04f, Glow(0xFFE9B0)); Pop(); } Box(-0.36f, 18.2f, 0.27f, 0.36f, 18.4f, 1.93f, gold, Side.All); Box(-0.36f, 7.8f, 0.27f, 0.36f, 8, 1.93f, gold, Side.All); }); Pop();

        // ---- behind: plain walls, the stage house, stairs for a fire
        FaceG(p[3], p[4], len => { Quad(new(0, 0, 0), new(len, 0, 0), new(len, H, 0), new(0, H, 0), plain); for (int k = 0; k < 4; k++) for (int i = 0; i < 4; i++) { float c = 3 + i * 3.6f, y = G0 + k * S + 0.95f; Pane(c - 0.7f, y, c + 0.7f, y + 1.9f, 0.04f, Fac.WinSash, Trim.Cream); NearA(() => Box(c - 0.85f, y - 0.16f, 0, c + 0.85f, y, 0.16f, orn, Side.All)); } foreach (float c in new[] { 6f, 26, 34 }) { Quad(new(c - 1.1f, 0.05f, 0.04f), new(c + 1.1f, 0.05f, 0.04f), new(c + 1.1f, 2.7f, 0.04f), new(c - 1.1f, 2.7f, 0.04f), dark); NearA(() => Box(c - 1.4f, 2.75f, 0, c + 1.4f, 2.9f, 0.7f, orn, Side.All)); }
            NearA(() => { for (int k = 0; k < 4; k++) { float y = G0 + k * S + 0.1f; Box(18.5f, y, 0, 24.5f, y + 0.1f, 1.2f, dark, Side.All); Railing(new(18.5f, y + 0.1f, 1.15f), new(24.5f, y + 0.1f, 1.15f), 1, dark, 0.4f); if (k > 0) Bar(new(19, y, 0.7f), new(23.5f, y - S + 0.1f, 0.7f), 0.7f, 0.12f, dark); Quad(new(23, y + 0.1f, 0.03f), new(24.1f, y + 0.1f, 0.03f), new(24.1f, y + 2.3f, 0.03f), new(23, y + 2.3f, 0.03f), dark); } }); });
        FaceG(p[4], p[0], len => { Quad(new(0, 0, 0), new(len, 0, 0), new(len, H, 0), new(0, H, 0), plain); NearA(() => { for (int i = 1; i < 5; i++) Box(i * len / 5 - 0.3f, 0, 0, i * len / 5 + 0.3f, H - 0.4f, 0.18f, plain, Side.NoBottom); Box(0, H - 0.4f, 0, len, H, 0.24f, orn, Side.All); }); });
        FaceG(p[3], p[4], len => { Box(0, H, -0.4f, len, H + 0.9f, 0, plain, Side.NoBottom); NearA(() => Box(0, H + 0.9f, -0.5f, len, H + 1.02f, 0.1f, orn, Side.All)); }); FaceG(p[4], p[0], len => { Box(0.4f, H, -0.4f, len, H + 0.9f, 0, plain, Side.NoBottom); NearA(() => Box(0.5f, H + 0.9f, -0.5f, len, H + 1.02f, 0.1f, orn, Side.All)); }); Box(L + 0.6f, H, B + 0.6f, L + 12, H + 3.6f, F - 5, plain); Box(L + 0.4f, H + 3.6f, B + 0.3f, L + 12.2f, H + 3.9f, F - 4.8f, orn, Side.All); NearA(() => { foreach (float x in new[] { -6f, 0, 6 }) { Box(x - 1.2f, H, -9, x + 1.2f, H + 1.3f, -6.8f, Steel); Cyl(x, -7.9f, H + 1.3f, H + 1.6f, 0.7f, 0.7f, 10, DarkSteel); } Box(9, H, -11, 13, H + 2.4f, -8, plain); }); LampPost(-14, hd - 1.1f, 4.2f); LampPost(12, hd - 1.1f, 4.2f); Top = 34;
    }

    // ------------------------------------------------------------ the Louis Bank of Commerce, 1888

    /// <summary>A narrow front of granite with two bay windows, each with a little tower over it.</summary>
    void LmLouisBank()
    {
        Base(Slabs); Rigid(0, 0); var gran = M(Tex.Ashlar, 0x999C9C); var lite = M(Tex.Concrete, 0xB4B5B1); var deep = M(Tex.Ashlar, 0x7F8384); var brick = M(Tex.Brick, 0x9A5B45); var slate = M(Tex.Shingle, 0x4B545C); var iron = M(Tex.Plain, 0x2B2D30); var gold = M(Tex.Plain, 0xCDA24A); var tan = M(Tex.Plain, 0xC9BB9C);
        const float W = 7.5f, F = 14.2f, B = -15.6f, G0 = 5.4f, S = 4.1f, H = G0 + 3 * S, U = 3.95f, Out = 1.05f; Push(0, 0, F);

        // ---- the ground floor: a tall arch between two shop windows
        HoleWallB(-W, W, 0, G0, 0, gran, 0.6f, false, (-4.6f, 3.6f, 0, 3.3f, 0.7f), (0, 2.9f, 0, 3.2f, 1.45f), (4.6f, 3.6f, 0, 3.3f, 0.7f)); foreach (float c in new[] { -4.6f, 4.6f }) { ArchPaneB(c, 0.05f, 3.6f, 3.3f, 0.7f, -0.54f, Fac.WinShop, Trim.DarkGreen, 2, 1, 10); NearA(() => { RimB(c, 0, 3.6f, 3.3f, 0.7f, 0, 0.26f, 0.16f, lite, 12); Box(c - 1.8f, 0, -0.52f, c + 1.8f, 0.6f, -0.36f, M(Tex.Plain, 0x29453A), Side.Front | Side.Top); Box(c - 1.8f, 2.95f, -0.52f, c + 1.8f, 3.1f, -0.38f, M(Tex.Plain, 0x29453A), Side.Front | Side.Top | Side.Bottom); Box(c - 0.22f, 3.9f, 0, c + 0.22f, 4.5f, 0.32f, lite, Side.All); }); }
        ArchPaneB(0, 0.12f, 2.9f, 3.2f, 1.45f, -0.54f, Fac.WinDoor, Trim.Brown, 2, 2, 12); Box(-1.45f, 0, -0.55f, 1.45f, 0.12f, 0.3f, lite, Side.Front | Side.Top | Side.Left | Side.Right); NearA(() => { RimB(0, 0, 2.9f, 3.2f, 1.45f, 0, 0.36f, 0.3f, lite, 16); RimB(0, 0, 3.62f, 3.2f, 1.81f, 0, 0.14f, 0.18f, deep, 16); foreach (int s in new[] { -1, 1 }) { ColB(s * 2.1f, 0.42f, 0.7f, 3.5f, 0.24f, M(Tex.Plain, 0x6F5148), 10); BoxC(s * 2.1f, 0, 0.42f, 0.75f, 0.7f, 0.75f, lite); BoxC(s * 2.1f, 3.5f, 0.35f, 0.8f, 0.4f, 0.8f, lite, Side.All); Box(s * 7.1f - 0.36f, 0, 0, s * 7.1f + 0.36f, G0 - 0.4f, 0.22f, deep, Side.NoBottom); } });
        void Ledge(float y, float h, float o) { Box(-W, y, 0, W, y + h, o, lite, Side.All); }
        Ledge(G0 - 0.45f, 0.45f, 0.4f); NearA(() => { for (int i = 0; i < 26; i++) { float x = -W + 0.3f + i * 0.576f; Box(x - 0.09f, G0 - 0.78f, 0, x + 0.09f, G0 - 0.45f, 0.3f, lite, Side.Front | Side.Left | Side.Right | Side.Bottom); } foreach (int s in new[] { -1, 1 }) for (int k = 0; k < 8; k++) { float w = k % 2 == 0 ? 0.5f : 0.36f; Box(s * 7.1f - w * 0.72f, 0.1f + k * 0.6f, 0.2f, s * 7.1f + w * 0.72f, 0.62f + k * 0.6f, 0.34f, gran, Side.NoBottom); } });

        // ---- three storeys: two bays that stand out, round-headed windows between them
        Quad(new(-W, G0, 0), new(W, G0, 0), new(W, H, 0), new(-W, H, 0), gran);
        foreach (int s in new[] { -1, 1 })
        {
            float c = s * U; var bay = new Vector2[] { new(c - 2.35f, 0.01f), new(c - 1.35f, Out), new(c + 1.35f, Out), new(c + 2.35f, 0.01f) }; var foot = new Vector2[] { bay[0], bay[1], bay[2], bay[3] };
            for (int i = 0; i < 3; i++) FaceG(bay[i], bay[i + 1], len =>
            {
                Quad(new(0, G0, 0), new(len, G0, 0), new(len, H, 0), new(0, H, 0), gran); for (int k = 0; k < 3; k++)
                {
                    float y = G0 + k * S, h = 2.35f; int n = i == 1 ? 2 : 1; float w = i == 1 ? 1 : 0.85f; for (int j = 0; j < n; j++) { float x = len / 2 + (j - (n - 1) / 2f) * 1.28f; if (k == 2) WinG(x, y + 1.05f, w, y + 2.75f, 0.04f, lite, Fac.WinSash, Trim.DarkGreen, 1, 1, 0.12f, false); else Pane(x - w / 2, y + 1.05f, x + w / 2, y + 1.05f + h, 0.04f, Fac.WinSash, Trim.DarkGreen); }
                    NearA(() => { Box(-0.04f, y + 0.82f, 0, len + 0.04f, y + 1.05f, 0.14f, lite, Side.All); if (k < 2) Box(0.1f, y + 3.4f, 0, len - 0.1f, y + 3.6f, 0.12f, lite, Side.All); foreach (float x in i == 1 ? new[] { 0.09f, len / 2, len - 0.09f } : new[] { 0.09f, len - 0.09f }) Cyl(x, 0.05f, y + 1.05f, y + 3.4f, 0.09f, 0.08f, 6, lite, false); if (i == 1) for (int j = 0; j < 4; j++) Box(0.25f + j * 0.6f, y + 0.25f, 0, 0.7f + j * 0.6f, y + 0.68f, 0.07f, lite, Side.NoBottom); });
                }
            });
            // a corbel under each bay and a ledge around it at every floor
            Cap(foot, G0, deep, true); NearA(() => { var q = Grow(foot, -0.25f); Box(c - 1.3f, G0 - 0.75f, 0.4f, c + 1.3f, G0 - 0.01f, 0.75f, lite, Side.All); }); for (int k = 1; k <= 3; k++) for (int e = 0; e < 3; e++) Band(bay, G0 + k * S - (k == 3 ? 0.55f : 0.35f), G0 + k * S + (k == 3 ? 0.25f : 0.05f), k == 3 ? 0.45f : 0.2f, lite, 0.3f, true, e); Cap(bay, H, lite);
        }
        for (int k = 0; k < 3; k++) { float y = G0 + k * S; foreach (float x in new[] { -0.68f, 0.68f }) WinG(x, y + 0.95f, 0.95f, y + 2.75f, 0.04f, lite, Fac.WinSash, Trim.DarkGreen, 1, 1, 0.13f); NearA(() => { ColB(0, 0.12f, y + 0.95f, y + 2.8f, 0.09f, lite, 6); if (k < 2) Box(-1.55f, y + S - 0.35f, 0, 1.55f, y + S, 0.25f, lite, Side.All); foreach (int s in new[] { -1, 1 }) Box(s * 6.95f - 0.42f, y + 0.1f, 0, s * 6.95f + 0.42f, y + S - 0.35f, 0.2f, deep, Side.NoBottom); }); }

        // ---- the heavy cornice, the parapet with its gable, the two towers
        Box(-W - 0.15f, H - 0.55f, 0, W + 0.15f, H - 0.15f, 0.55f, lite, Side.All); Box(-W - 0.3f, H - 0.15f, -0.6f, W + 0.3f, H + 0.28f, 0.95f, lite, Side.All); NearA(() => { for (int i = 0; i < 20; i++) { float x = -W + 0.35f + i * 0.752f; if (MathF.Abs(MathF.Abs(x) - U) > 2.3f) Box(x - 0.13f, H - 0.8f, 0, x + 0.13f, H - 0.15f, 0.8f, lite, Side.Front | Side.Left | Side.Right | Side.Bottom); } });
        ProfileA(new Vector2[] { new(-W, H + 1.3f), new(-1.75f, H + 1.3f), new(-1.5f, H + 1.9f), new(0, H + 2.9f), new(1.5f, H + 1.9f), new(1.75f, H + 1.3f), new(W, H + 1.3f) }, H + 0.27f, -0.5f, 0, gran, lite); RoundG(0, H + 1.7f, 0.03f, 0.42f, gold, lite, 0.16f, 14); UrnB(0, H + 2.95f, -0.25f, 1.6f, lite);
        foreach (int s in new[] { -1, 1 })
        {
            const float q = 1.75f; float y0 = H + 0.27f, y1 = H + 3.7f; Push(s * U, 0, -0.9f); var t = Rect(-q, -q, q, q); HoleRingB(t, y0, y1, gran, 0.3f, 1.35f, y0 + 1.15f, y0 + 2.2f, 0.67f); Flat(-q + 0.1f, -q + 0.1f, q - 0.1f, q - 0.1f, y0 + 0.9f, deep); Cap(t, y1 - 0.02f, deep, true); CornB(t, y1 - 0.1f, 0.5f, 0.42f, lite, 0.5f);
            NearA(() => { for (int k = 0; k < 4; k++) { Push(0, 0, 0, k * 90); Push(0, 0, q); RimB(0, y0 + 1.15f, 1.35f, y0 + 2.2f, 0.67f, 0, 0.16f, 0.12f, lite, 10); Box(-0.95f, y0 + 0.95f, 0, 0.95f, y0 + 1.15f, 0.2f, lite, Side.All); foreach (int e in new[] { -1, 1 }) Cyl(e * 1.5f, 0.06f, y0, y1 - 0.1f, 0.14f, 0.13f, 8, lite, false); Pop(); Pop(); } });
            // steep roofs, first bent outwards, then to a point
            float a = q + 0.38f, b = 1.25f, r0 = y1 + 0.4f, r1 = r0 + 1.3f; for (int k = 0; k < 4; k++) { Push(0, 0, 0, k * 90); Quad(new(-a, r0, a), new(a, r0, a), new(b, r1, b), new(-b, r1, b), slate); Tri(new(-b, r1, b), new(b, r1, b), new(0, r1 + 3.3f, 0), slate); NearA(() => { Bar(new(a, r0, a), new(b, r1, b), 0.12f, 0.12f, lite); Bar(new(b, r1, b), new(0, r1 + 3.3f, 0), 0.1f, 0.1f, lite); Quad(new(-0.42f, r0 + 0.4f, a + 0.02f), new(0.42f, r0 + 0.4f, a + 0.02f), new(0.42f, r0 + 1.1f, a + 0.02f), new(-0.42f, r0 + 1.1f, a + 0.02f), Shade); Tri(new(-0.6f, r0 + 1.1f, a + 0.04f), new(0.6f, r0 + 1.1f, a + 0.04f), new(0, r0 + 1.75f, a + 0.04f), lite); foreach (int e in new[] { -1, 1 }) Box(e * 0.5f - 0.08f, r0, 0.8f, e * 0.5f + 0.08f, r0 + 1.1f, a + 0.05f, lite, Side.Front | Side.Left | Side.Right); Quad(new(-0.6f, r0 + 1.1f, a + 0.04f), new(0, r0 + 1.75f, a + 0.04f), new(0, r0 + 1.75f, 0.6f), new(-0.6f, r0 + 1.1f, 0.6f), slate); Quad(new(0, r0 + 1.75f, a + 0.04f), new(0.6f, r0 + 1.1f, a + 0.04f), new(0.6f, r0 + 1.1f, 0.6f), new(0, r0 + 1.75f, 0.6f), slate); }); Pop(); }
            Cyl(0, 0, r1 + 3.1f, r1 + 3.5f, 0.16f, 0.12f, 6, lite); NearA(() => { Dome(0, r1 + 3.65f, 0, 0.2f, 1, 8, 4, gold, -1.3f); Bar(new(0, r1 + 3.7f, 0), new(0, r1 + 4.9f, 0), 0.06f, 0.06f, iron); }); Pop();
        }
        Pop();

        // ---- sides of plain brick, the back with windows and a stair
        const float R0 = H - 0.6f; foreach (int s in new[] { -1, 1 }) { float len = F - B; Push(s * W, 0, (F + B) / 2, s * 90); float f0 = s > 0 ? -len / 2 : len / 2, f1 = f0 + s * 0.9f; Quad(new(-len / 2, 0, 0), new(len / 2, 0, 0), new(len / 2, H + 0.4f, 0), new(-len / 2, H + 0.4f, 0), brick); NearA(() => { Box(Math.Min(f0, f1), 0, 0, Math.Max(f0, f1), H - 0.55f, 0.05f, gran, Side.NoBottom); Box(s > 0 ? -len / 2 + 0.7f : -len / 2, H + 0.4f, -0.4f, s > 0 ? len / 2 : len / 2 - 0.7f, H + 0.55f, 0.08f, lite, Side.All); foreach (float x in new[] { -5f, 5 }) { Box(x - 0.7f, H - 3, 0, x + 0.7f, H + 2, 0.12f, brick, Side.NoBottom); Box(x - 0.7f, H, -0.6f, x + 0.7f, H + 2, 0, brick, Side.Back | Side.Left | Side.Right | Side.Top); Box(x - 0.8f, H + 2, -0.7f, x + 0.8f, H + 2.2f, 0.2f, deep, Side.All); } }); Quad(new(len / 2, R0, -0.3f), new(-len / 2, R0, -0.3f), new(-len / 2, H + 0.4f, -0.3f), new(len / 2, H + 0.4f, -0.3f), brick); Pop(); }
        Push(0, 0, B, 180); Quad(new(-W, 0, 0), new(W, 0, 0), new(W, H + 0.4f, 0), new(-W, H + 0.4f, 0), brick); Quad(new(W, R0, -0.3f), new(-W, R0, -0.3f), new(-W, H + 0.4f, -0.3f), new(W, H + 0.4f, -0.3f), brick); for (int k = 0; k < 4; k++) foreach (float x in new[] { -5.2f, -1.8f, 1.8f, 5.2f }) { float y = k == 0 ? 1.4f : G0 + (k - 1) * S + 0.9f; if (k == 0 && x == 1.8f) { Quad(new(0.9f, 0.05f, 0.04f), new(2.7f, 0.05f, 0.04f), new(2.7f, 2.7f, 0.04f), new(0.9f, 2.7f, 0.04f), iron); continue; } Pane(x - 0.6f, y, x + 0.6f, y + 2.1f, 0.04f, Fac.WinSash, Trim.Cream); NearA(() => { Box(x - 0.8f, y - 0.16f, 0, x + 0.8f, y, 0.16f, tan, Side.All); Box(x - 0.8f, y + 2.1f, 0, x + 0.8f, y + 2.35f, 0.08f, tan, Side.All); }); } NearA(() => { Box(-W, H + 0.4f, -0.4f, W, H + 0.55f, 0.08f, lite, Side.All); }); Pop();
        Flat(-W, B, W, F, R0, M(Tex.Gravel, 0x8F8B84)); NearA(() => { Box(-3, R0, -9, 0.5f, R0 + 2.3f, -5, brick); Box(-3.15f, R0 + 2.3f, -9.15f, 0.65f, R0 + 2.45f, -4.85f, deep, Side.All); GableRoof(2.2f, 5, -4, 3, R0 + 0.6f, 0.7f, false, M(Tex.Plain, 0x9DB0B8), Steel, Steel, 0.05f, 0.05f, false); Box(2.2f, R0, -4, 5, R0 + 0.6f, 3, deep, Side.Ring); }); Top = 28;
    }
}

static class ArchesG
{
    /// <summary>The same openings, moved along the wall.</summary>
    public static (float cx, float w, float yb, float spring, float rise)[] Shift(this (float, float, float, float, float)[] a, float by) { var b = new (float cx, float w, float yb, float spring, float rise)[a.Length]; for (int i = 0; i < a.Length; i++) b[i] = (a[i].Item1 + by, a[i].Item2, a[i].Item3, a[i].Item4, a[i].Item5); return b; }
}
