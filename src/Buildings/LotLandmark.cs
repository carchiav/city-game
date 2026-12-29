using System;
using Godot;

namespace CityGame;

// Landmarks of San Diego: unique buildings (Core/Special.cs, group "Landmarks") drawn after the real ones, in their real size as far as lots of 8 m allow.
// Those that stand in the water have no Base: y = 0 is the quay, the water lies 1.5 to 4 m below it.
sealed partial class Lot
{
    // ------------------------------------------------------------ helpers

    static Mat Glow(uint c) => M(Tex.Plain, c).As(Kind.Lamp);
    /// <summary>A cone or a pointed roof on a round tower, with a ball on top.</summary>
    void Spire(float x, float z, float y, float h, float r, int seg, Mat m, Mat? ball = null) { Cyl(x, z, y, y + h, r, 0.06f, seg, m, false); if (ball is { } b) Dome(x, y + h, z, 0.35f, 1, 6, 3, b, -0.9f); Top = MathF.Max(Top, X.Origin.Y + y + h); }
    /// <summary>A round tower with floors of windows.</summary>
    void Drum(float x, float z, float r, float y, float fh, int floors, Mat wall, Fac f, Trim t, int n = 16) => Walls(Ngon(x, z, r, n, 0.5f), y, y + fh * floors, wall.Facade(f, t), FacadeStyles.BayWidth(f), floors);
    /// <summary>A row of columns from a to b.</summary>
    void Columns(Vector2 a, Vector2 b, int n, float y0, float y1, float r, Mat m) { for (int i = 0; i < n; i++) { var p = a.Lerp(b, n == 1 ? 0.5f : i / (float)(n - 1)); Cyl(p.X, p.Y, y0, y1, r, r * 0.88f, 8, m, false); } }
    /// <summary>A wing with a steep roof and dormers on both long sides.</summary>
    void DormerWing(float x0, float z0, float x1, float z1, int floors, float fh, Mat wall, Mat roof, float pitch)
    {
        float h = floors * fh; Walls(Rect(x0, z0, x1, z1), 0, h, wall.Facade(Fac.BrickSash, Trim.White), 2.9f, floors); HipRoof(x0, x1, z0, z1, h, pitch, roof, White, 0.8f, false); var s = To; To &= Lod.Near; bool along = x1 - x0 > z1 - z0; float len = along ? x1 - x0 : z1 - z0, wide = along ? z1 - z0 : x1 - x0;
        for (int side = 0; side < 2; side++) { Push((x0 + x1) / 2, 0, (z0 + z1) / 2, (along ? 0 : 90) + side * 180); int n = Math.Max(1, (int)((len - wide) / 6.5f)); for (int i = 0; i < n; i++) Dormer((i - (n - 1) / 2f) * 6.5f, wide / 2 - 1.2f, h + 1.2f * pitch, 2, 1.9f, 0.9f, 3.4f, wall, roof, White, Fac.WinSash, Trim.White); Pop(); } To = s;
    }
    void PalmRow(float x0, float z0, float x1, float z1, int n, float h) { for (int i = 0; i < n; i++) { float t = n == 1 ? 0.5f : i / (float)(n - 1); Palm(x0 + (x1 - x0) * t, z0 + (z1 - z0) * t, h + i * 7 % 3); } }
    /// <summary>A pier of planks or concrete on piles. y = 0 is what one walks on.</summary>
    void Jetty(float x0, float z0, float x1, float z1, Mat deck, Mat pile, float gap = 8) { Box(x0, -0.8f, z0, x1, 0.02f, z1, pile, Side.All, deck); for (float z = z0 + 1.5f; z < z1; z += gap) for (int k = 0; k < 2; k++) { float x = k == 0 ? x0 + 1 : x1 - 1; Cyl(x, z, -12, -0.8f, 0.45f, 0.45f, 6, pile, false); } }
    /// <summary>A parked airplane, nose towards -z.</summary>
    void Jet(float x, float y, float z, float yaw, uint col, float k = 1, bool prop = false)
    {
        Push(x, y, z, yaw); var m = M(Tex.Plain, col); var dark = m.Mul(0.72f); Vector2[] P(params float[] q) { var p = new Vector2[q.Length / 2]; for (int i = 0; i < p.Length; i++) p[i] = new(q[i * 2] * k, q[i * 2 + 1] * k); return p; }
        Tube(new(0, 1.9f * k, 6 * k), new(0, 1.9f * k, -4 * k), 0.95f * k, 8, m); Tube(new(0, 1.9f * k, -4 * k), new(0, 1.7f * k, -8 * k), 0.55f * k, 8, m); Dome(0, 2.4f * k, -3.4f * k, 0.75f * k, 0.9f, 8, 3, Black);
        var w = prop ? P(-7, 0.6f, 7, 0.6f, 7, -1.4f, -7, -1.4f) : P(-5.6f, 3.6f, -0.8f, 2.6f, 0.8f, 2.6f, 5.6f, 3.6f, 5.6f, 2.2f, 0.8f, -2.6f, -0.8f, -2.6f, -5.6f, 2.2f); Cap(w, 1.75f * k, dark); Cap(w, 1.6f * k, dark, true); var t = P(-2.6f, 6.8f, 2.6f, 6.8f, 0.8f, 4.6f, -0.8f, 4.6f); Cap(t, 2 * k, dark); Cap(t, 1.9f * k, dark, true);
        for (int s = -1; s <= 1; s += 2) { Vector3 a = new(s * 0.06f, 2.4f * k, 6.6f * k), b = new(s * 0.06f, 2.4f * k, 3.4f * k), c = new(s * 0.06f, 5.2f * k, 6.6f * k); if (s > 0) Tri(a, b, c, m); else Tri(b, a, c, m); } for (int i = 0; i < 3; i++) BoxC(i == 0 ? 0 : (i * 2 - 3) * 1.6f * k, 0, (i == 0 ? -5 : 1.6f) * k, 0.25f * k, 1.4f * k, 0.5f * k, Black); Pop();
    }

    // ------------------------------------------------------------ Coronado and the bay

    void LmHotelDel()
    {
        Base(Lawn, 0x86827A); Rigid(0, 0); var wall = M(Tex.Siding, 0xE9E5DA); var red = M(Tex.Shingle, 0xA2402F); var gold = M(Tex.Plain, 0xC9A24A); const float fh = 3.6f; float x0 = -62, x1 = 50, z0 = -46, z1 = 34, w = 15;
        DormerWing(x0, z0, x1, z0 + w, 4, fh, wall, red, 0.95f); DormerWing(x0, z1 - w, x1, z1, 4, fh, wall, red, 0.95f); DormerWing(x0, z0 + 4, x0 + w, z1 - 4, 5, fh, wall, red, 0.95f); DormerWing(x1 - w, z0 + 4, x1, z1 - 4, 4, fh, wall, red, 0.95f);
        // the big round ballroom at the corner towards the sea, and its famous roof
        float cx = x0 - 4, cz = z0 + 4; Drum(cx, cz, 18, 0, 4.2f, 3, wall, Fac.CivicTall, Trim.White, 20); Band(Ngon(cx, cz, 18, 20, 0.5f), 12.2f, 12.9f, 1.2f, White, 2); Cyl(cx, cz, 12.8f, 21, 19.4f, 10.5f, 20, red, false); Walls(Ngon(cx, cz, 10.4f, 20, 0.5f), 21, 24, wall.Facade(Fac.WinCasement, Trim.White), 2.2f, 1); Cyl(cx, cz, 23.8f, 34.5f, 11.6f, 3, 20, red, false); Walls(Ngon(cx, cz, 2.8f, 10, 0.5f), 34, 37.4f, wall.Facade(Fac.WinArch, Trim.White), 1.7f, 1); Spire(cx, cz, 37.2f, 6, 3.5f, 10, red, gold); Flagpole(cx, cz, 51, 0xB03A2A);
        // smaller turrets
        void Turret(float x, float z, float r, int floors, float cone) { Drum(x, z, r, 0, fh, floors, wall, Fac.BrickSash, Trim.White, 12); Band(Ngon(x, z, r, 12, 0.5f), floors * fh - 0.4f, floors * fh + 0.1f, 0.6f, White, 0.6f); Spire(x, z, floors * fh, cone, r + 0.9f, 12, red, gold); }
        Turret(x0, z1, 5, 6, 10); Turret(x1, z0, 4.4f, 5, 8.5f); Turret(x1, z1, 5.4f, 5, 10.5f); Turret(-9, z1 + 1, 3.4f, 5, 8); Turret(-9, z0, 3.4f, 5, 8);
        // verandas along the street and the sea
        for (int s = 0; s < 2; s++) { float z = s == 0 ? z1 : z0; float o = s == 0 ? 3.4f : -3.4f; Box(x0 + 7, 0, MathF.Min(z, z + o), x1 - 7, 0.5f, MathF.Max(z, z + o), Boards); Box(x0 + 7, 3.7f, MathF.Min(z, z + o), x1 - 7, 4, MathF.Max(z, z + o), White, Side.All, red); Columns(new(x0 + 8, z + o * 0.92f), new(x1 - 8, z + o * 0.92f), 24, 0.5f, 3.7f, 0.16f, White); }
        Fountain(-9, -6, 4); for (int k = 0; k < 4; k++) { Push(-9, 0, -6, k * 90); Pave(-1.4f, 4, 1.4f, k % 2 == 0 ? 24 : 40, Sandy); Pop(); } for (int i = 0; i < 6; i++) { Palm(-44 + i * 14, 8, 11 + i % 3); Palm(-44 + i * 14, -20, 12 - i % 3); } Tree(-32, -7, 10, 13); Tree(14, -6, 9, 12);
        // garden, pools and beach huts towards the sea, drive and palms towards the street
        Warped(); Pave(24, -hd + 5, 56, -hd + 17, PoolWater, 0.1f); Pave(20, -hd + 2, 60, -hd + 20, Slabs); Pave(-30, -hd + 6, -6, -hd + 15, PoolWater, 0.1f); Pave(-34, -hd + 3, -2, -hd + 18, Slabs); for (int i = 0; i < 6; i++) { float x = 62 + i % 2 * 12, z = -hd + 38 + i / 2 * 22; Rigid(x, z); Walls(Rect(x - 4, z - 4, x + 4, z + 4), 0, 5.6f, wall.Facade(Fac.BrickSash, Trim.White), 2.7f, 2); HipRoof(x - 4, x + 4, z - 4, z + 4, 5.6f, 0.9f, red, White, 0.5f, false); } Rigid(0, 0);
        Warped(); Pave(-hw + 4, hd - 17, hw - 4, hd - 9, Tarmac); Pave(-16, 37.6f, -2, hd - 17, Slabs); Pave(-hw + 8, hd - 9, -hw + 16, hd, Tarmac); Pave(hw - 16, hd - 9, hw - 8, hd, Tarmac); PalmRow(-hw + 22, hd - 5, hw - 22, hd - 5, 14, 13); PalmRow(hw - 5, 40, hw - 5, -hd + 8, 8, 11); for (int i = 0; i < 9; i++) Shrub(x0 + 10 + i * 11, z1 + 7, 1.2f, 1.1f, i % 2 == 0 ? 0x4C6130u : 0x8A5A6Au); Top = 51;
    }

    void LmMidway()
    {
        var hull = M(Tex.Plain, 0x7E868A); var gray = M(Tex.Plain, 0x8F979A); var boot = M(Tex.Plain, 0x3A3032); var deck = M(Tex.Asphalt, 0x55585A); var line = M(Tex.Plain, 0xD8D5C8); var yellow = M(Tex.Plain, 0xD0A83A); Rigid(0, 0); const float cx = -10, dy = 14;
        // the quay by the street and the pier beside the ship
        Box(-hw, -8, hd - 9, hw, 0.05f, hd, Conc, Side.All, Slabs); Jetty(30, -hd + 2, 58, hd - 9, Conc, M(Tex.Concrete, 0x8A877F), 12); for (int i = 0; i < 8; i++) LampPost(56, -hd + 20 + i * 38, 7); Flat(47, -hd + 24, 55, hd - 30, 0.06f, Tarmac); Box(33, 0, hd - 46, 44, 7, hd - 18, M(Tex.MetalRib, 0x9FA7AA));
        Vector2[] Hull(float k, float trim) { (float x, float z)[] q = { (-13, 146), (13, 146), (17, 128), (17.8f, 60), (17.8f, -50), (14.5f, -92), (8.5f, -124), (1.6f, -147), (-1.6f, -147), (-8.5f, -124), (-14.5f, -92), (-17.8f, -50), (-17.8f, 60), (-17, 128) }; var p = new Vector2[q.Length]; for (int i = 0; i < p.Length; i++) p[i] = new(cx + q[i].x * k, q[i].z + (q[i].z < -90 ? trim * (-90 - q[i].z) / 57 : 0)); return p; }
        Lean(Hull(0.8f, 14), -13, Hull(0.93f, 8), -1.6f, boot); Lean(Hull(0.93f, 8), -1.6f, Hull(1, 0), 7.5f, hull); Walls(Hull(1, 0), 7.5f, dy - 1.4f, gray); var near = To; To &= Lod.Near; for (int s = -1; s <= 1; s += 2) for (int i = 0; i < 5; i++) { float z = -30 + i * 32; Box(cx + s * 17.5f - 0.6f, 7.8f, z - 8, cx + s * 17.5f + 0.6f, dy - 2, z + 8, M(Tex.Plain, 0x2A2E30), Side.All); Box(cx + s * 18 - 1, 7.1f, z - 12, cx + s * 18 + 1.6f * s + 1, 7.6f, z + 12, gray, Side.All); } To = near;
        // flight deck: straight part to the bow, angled part out to port, the edge for the island on starboard
        (float x, float z)[] fd = { (-15, 151), (15, 151), (19.5f, 138), (20.5f, 62), (30, 48), (30, -22), (20.5f, -38), (16.5f, -90), (13, -149), (-13, -149), (-15, -96), (-20, -62), (-37, -34), (-38.5f, 8), (-20.5f, 104) }; var fl = new Vector2[fd.Length]; for (int i = 0; i < fl.Length; i++) fl[i] = new(cx + fd[i].x, fd[i].z); Cap(fl, dy - 1.4f, gray, true); Walls(fl, dy - 1.4f, dy, gray); Cap(fl, dy, deck);
        void Stripe_(float x, float z0, float z1, float w, Mat m) { for (float z = z0; z > z1; z -= 9) Flat(x - w / 2, z - 6, x + w / 2, z, dy + 0.03f, m); } Stripe_(cx + 2, -62, -144, 0.5f, line); Push(cx - 8.6f, 0, 40, 9.5f); Stripe_(0, 104, -74, 0.9f, line); Flat(-10.6f, -74, -10.1f, 106, dy + 0.03f, line); Flat(10.1f, -52, 10.6f, 106, dy + 0.03f, line); for (int i = 0; i < 4; i++) Flat(-10, 60 - i * 11, 10, 60.25f - i * 11, dy + 0.05f, yellow); Pop();
        // 41 on the bow, to be read from ahead
        Push(cx, dy + 0.04f, -128, 180); Flat(-6, -5, -5, 0.5f, 0, line); Flat(-6, -0.5f, -1, 0.5f, 0, line); Flat(-2.6f, -5, -1.6f, 5, 0, line); Flat(2.6f, -5, 3.8f, 5, 0, line); Pop();
        // the island
        float ix = cx + 23.5f; Storeys(Rect(ix - 4.5f, -14, ix + 5, 34), dy, 3, 2, gray, Fac.ShedStrip, Trim.DarkGrey, gray, 1); Storeys(Rect(ix - 4, -10, ix + 4.4f, 24), dy + 6, 3, 2, gray, Fac.ShedStrip, Trim.DarkGrey, gray, 1); Storeys(Rect(ix - 5.4f, -9, ix + 4, 6), dy + 12, 2.8f, 1, gray, Fac.OfficeRibbon, Trim.DarkGrey, gray, 1, true); Storeys(Rect(ix - 4, -6, ix + 3, 4), dy + 14.8f, 2.8f, 1, gray, Fac.OfficeRibbon, Trim.DarkGrey, gray, 1); Box(ix - 3, dy + 12, 9, ix + 3.4f, dy + 20, 20, gray); Box(ix - 2.4f, dy + 20, 10, ix + 2.8f, dy + 21.5f, 19, Black);
        for (int k = 0; k < 4; k++) Bar(new(ix + (k % 2 == 0 ? -2 : 2), dy + 17, k < 2 ? -2 : 2), new(ix, dy + 37, 0), 0.35f, 0.35f, gray); Cyl(ix, 0, dy + 36, dy + 43, 0.25f, 0.1f, 6, gray, false); for (int i = 0; i < 3; i++) Bar(new(ix - 4 + i, dy + 25 + i * 4.5f, 0), new(ix + 4 - i, dy + 25 + i * 4.5f, 0), 0.3f, 0.3f, gray); Box(ix - 4.5f, dy + 27, 1, ix + 4.5f, dy + 30.5f, 1.4f, DarkSteel, Side.All); Dome(ix, dy + 21.4f, 14.5f, 1.8f, 1, 10, 4, White, -0.3f); To = near & Lod.Near; for (int k = -1; k <= 1; k += 2) { Push(ix + k * 5.05f, dy + 6.5f, 14, k * 90); Bar(new(-3.2f, 0.3f, 0.05f), new(-3.2f, 3.4f, 0.05f), 0.5f, 0.05f, White); Bar(new(-4.8f, 1.6f, 0.05f), new(-2.4f, 1.6f, 0.05f), 0.5f, 0.05f, White); Bar(new(-4.7f, 1.6f, 0.05f), new(-4, 3.4f, 0.05f), 0.45f, 0.05f, White); Bar(new(-0.6f, 0.3f, 0.05f), new(-0.6f, 3.4f, 0.05f), 0.5f, 0.05f, White); Pop(); } To = near;
        // airplanes on deck
        (float x, float z, float yaw, uint col, float k, bool prop)[] jets = { (12, -118, 200, 0xB9BEC0, 1.05f, false), (-10, -112, 160, 0xD6D4CC, 0.9f, false), (11, -92, 205, 0x9AA3A8, 1, false), (-11, -86, 155, 0x3E5470, 0.85f, true), (15, -62, 210, 0xD6D4CC, 1.1f, false), (14.5f, 66, 250, 0x9AA3A8, 1.1f, false), (14, 84, 250, 0x36486A, 0.9f, true), (13.5f, 100, 250, 0xD6D4CC, 1, false), (13, 118, 250, 0xB9BEC0, 1.1f, false), (-9, 134, 120, 0x9AA3A8, 1, false), (6, 138, 230, 0x6E7A5C, 0.9f, false), (-30, -22, 100, 0xD6D4CC, 1, false), (-31, 2, 100, 0x9AA3A8, 1, false) }; foreach (var j in jets) Jet(cx + j.x, dy, j.z, j.yaw, j.col, j.k, j.prop);
        // gangways and the flag at the stern
        for (int i = 0; i < 2; i++) { float z = 96 - i * 130; Bar(new(34, 0.2f, z + 12), new(34, 7.6f, z - 6), 2.2f, 0.3f, Steel); Bar(new(34.8f, 7.6f, z - 6), new(cx + 17, 7.6f, z - 6), 2.4f, 0.3f, Steel); Box(32.6f, 0, z - 8, 35.6f, 7.4f, z - 4.6f, Steel, Side.Ring); } Push(cx, dy, 149); Flagpole(0, 0, 9, 0xB03A2A); Pop(); Warped(); PalmRow(-hw + 5, hd - 4, 26, hd - 4, 9, 11); Top = dy + 43;
    }

    void LmStarOfIndia()
    {
        Rigid(0, 0); var black = M(Tex.Plain, 0x2B2D2E); var stripe = M(Tex.Plain, 0xE4E0D4); var red = M(Tex.Plain, 0x7A3A30); var wood = M(Tex.Plank, 0xA77F52); var spar = M(Tex.Plain, 0xC49A5E); var cloth = M(Tex.Plaster, 0xDDD5C0); const float cx = -4; Box(-hw, -8, hd - 5, hw, 0.05f, hd, Conc, Side.All, Slabs); Jetty(9, -34, 14, hd - 5, Boards, Timber);
        Vector2[] Hull(float k, float trim) { (float x, float z)[] q = { (-2.8f, 33), (2.8f, 33), (4.6f, 26), (5.3f, 12), (5.3f, -10), (4, -21), (1.8f, -28), (0.3f, -31.5f), (-0.3f, -31.5f), (-1.8f, -28), (-4, -21), (-5.3f, -10), (-5.3f, 12), (-4.6f, 26) }; var p = new Vector2[q.Length]; for (int i = 0; i < p.Length; i++) p[i] = new(cx + q[i].x * k, q[i].z + (q[i].z < -20 ? trim * (-20 - q[i].z) / 11 : 0)); return p; }
        Lean(Hull(0.72f, 5), -8, Hull(0.94f, 2.5f), -1.4f, red); Lean(Hull(0.94f, 2.5f), -1.4f, Hull(0.99f, 1), 1.6f, black); Lean(Hull(0.99f, 1), 1.6f, Hull(1, 0.6f), 2.5f, stripe); Lean(Hull(1, 0.6f), 2.5f, Hull(1.01f, 0), 3.8f, black); Cap(Hull(0.97f, 0), 3, wood); Band(Hull(1.01f, 0), 3.7f, 3.95f, 0.1f, spar, 0.4f); Box(cx - 3, 3, 17, cx + 3, 5.2f, 27, stripe, Side.NoBottom, wood); Box(cx - 2.6f, 3, -16, cx + 2.6f, 5.2f, -9, stripe, Side.NoBottom, wood); Box(cx - 1.6f, 3, -2, cx + 1.6f, 4, 3, wood);
        Bar(new(cx, 4, -29), new(cx, 9.5f, -46), 0.55f, 0.55f, spar); (float z, float h)[] masts = { (-15, 34), (3, 38), (19, 30) }; var near = To;
        for (int i = 0; i < 3; i++) { var (z, h) = masts[i]; Cyl(cx, z, 3, h * 0.55f, 0.42f, 0.34f, 8, spar, false); Cyl(cx, z, h * 0.55f, h, 0.28f, 0.1f, 6, spar, false); int yards = i == 2 ? 0 : 5; for (int k = 0; k < yards; k++) { float y = 11 + k * (h - 14) / 4.6f, w = 9.5f - k * 1.35f; Bar(new(cx - w, y, z - 0.5f), new(cx + w, y, z - 0.5f), 0.26f, 0.26f, spar); Tube(new(cx - w * 0.9f, y + 0.32f, z - 0.5f), new(cx + w * 0.9f, y + 0.32f, z - 0.5f), 0.3f, 6, cloth); } if (i == 2) { Bar(new(cx, 7, z + 0.4f), new(cx, 7.4f, z + 13), 0.24f, 0.24f, spar); Bar(new(cx, 19, z + 0.4f), new(cx, 24, z + 8), 0.2f, 0.2f, spar); }
            To = near & Lod.Near; for (int s = -1; s <= 1; s += 2) for (int k = 0; k < 4; k++) Bar(new(cx + s * 5.2f, 3.9f, z + 1 + k * 1.1f), new(cx + s * 0.6f, h * 0.56f, z), 0.07f, 0.07f, Black); Bar(new(cx, h * 0.95f, z), i == 0 ? new(cx, 9.4f, -45) : new(cx, masts[i - 1].h * 0.6f, masts[i - 1].z), 0.07f, 0.07f, Black); Bar(new(cx, h * 0.56f, z), i == 0 ? new(cx, 7, -38) : new(cx, 4, masts[i - 1].z + 2), 0.07f, 0.07f, Black); To = near; }
        Bar(new(9.4f, 0.2f, 12), new(cx + 5, 3.4f, 12), 1.3f, 0.15f, Boards); Push(cx, 3.8f, 32.4f); Flagpole(0, 0, 5, 0xB03A2A); Pop(); Top = 38;
    }

    // ------------------------------------------------------------ Balboa Park and the missions

    /// <summary>A half round arch standing in a wall frame: a rim of blocks around an opening of that radius.</summary>
    void Vault2(float r, float y, float z, Mat m, int n = 9, float th = 0.7f) { for (int i = 0; i < n; i++) { float a = MathF.PI * i / n, b = MathF.PI * (i + 1) / n; Bar(new(MathF.Cos(a) * r, y + MathF.Sin(a) * r, z), new(MathF.Cos(b) * r, y + MathF.Sin(b) * r, z), th, th, m); } }

    void Rnd3(float x, float y, float z, float r, Mat m) => Disc(x, z, y, r, 8, m);

    // ------------------------------------------------------------ out of town

    // ------------------------------------------------------------ by the sea and downtown

    void LmCoaster()
    {
        Base(Paving, 0x86827A); Rigid(0, 0); var wood = M(Tex.Plank, 0xE9E5DA); var rail = M(Tex.Plain, 0xB03A2A); var tie = M(Tex.Plank, 0x8A6A4A); float A = hw - 7, B = hd - 8; const int N = 156; Vector3 P(int i)
        {
            float t = (i % N) / (float)N * 2, lap = t < 1 ? 0 : 1, a = MathF.Tau * t - MathF.PI * 0.75f, k = 1 - 0.17f * (0.5f - 0.5f * MathF.Cos(MathF.PI * t)), c = MathF.Cos(a), s = MathF.Sin(a), p = 0.72f; float x = MathF.Sign(c) * MathF.Pow(MathF.Abs(c), p) * A * k, z = MathF.Sign(s) * MathF.Pow(MathF.Abs(s), p) * B * (1 - 0.42f * (0.5f - 0.5f * MathF.Cos(MathF.PI * t)));
            float y = t < 0.10f ? 2.4f : t < 0.38f ? 2.4f + 19 * (t - 0.10f) / 0.28f : t < 0.42f ? 21.4f : 3.4f + (17.5f - 5.6f * (t - 0.42f)) * MathF.Pow(0.5f + 0.5f * MathF.Cos((t - 0.42f) * MathF.Tau * 3.4f), 1.3f) * (1.0f - 0.32f * (t - 0.42f)); if (t > 1.88f) y = Mathf.Lerp(y, 2.4f, (t - 1.88f) / 0.12f); return new(x, y, z);
        }
        var near = To; for (int i = 0; i < N; i++)
        {
            var a = P(i); var b = P(i + 1); var d = b - a; d.Y = 0; if (d.LengthSquared() < 0.01f) continue; d = d.Normalized(); var o = new Vector3(d.Z, 0, -d.X); for (int s = -1; s <= 1; s += 2) { Bar(a + o * s * 0.75f, b + o * s * 0.75f, 0.22f, 0.3f, rail); Bar(a + o * s * 1.7f + Vector3.Up, b + o * s * 1.7f + Vector3.Up, 0.12f, 0.12f, wood); } Bar(a - Vector3.Up * 0.35f, b - Vector3.Up * 0.35f, 3.2f, 0.16f, tie);
            for (int s = -1; s <= 1; s += 2) { var top = a + o * s * 1.5f; Bar(new(top.X + o.X * s * a.Y * 0.05f, 0, top.Z + o.Z * s * a.Y * 0.05f), top, 0.26f, 0.26f, wood); To = near & Lod.Near; for (float y = 3; y < a.Y - 0.6f; y += 3.6f) if (y < b.Y) Bar(new(a.X + o.X * s * 1.55f, y, a.Z + o.Z * s * 1.55f), new(b.X + o.X * s * 1.55f, MathF.Min(y + (i % 2 == 0 ? 3.4f : 0), b.Y), b.Z + o.Z * s * 1.55f), 0.16f, 0.16f, wood); To = near; } To = near & Lod.Near; for (float y = 3; y < a.Y; y += 3.6f) Bar(a + o * 1.5f + Vector3.Down * (a.Y - y), a - o * 1.5f + Vector3.Down * (a.Y - y), 0.16f, 0.16f, wood); To = near;
        }
        for (int i = 0; i < 6; i++) { var a = P(27 + i); var b = P(28 + i); var mid = (a + b) / 2; Push(mid.X, mid.Y + 0.35f, mid.Z, Mathf.RadToDeg(MathF.Atan2(b.X - a.X, b.Z - a.Z))); Box(-0.8f, 0, -1.1f, 0.8f, 1.1f, 1.1f, M(Tex.Plain, i == 5 ? 0xD0A83Au : 0x2C5F86u), Side.All); Pop(); }
        Walls(Rect(-18, -5, 18, 5), 0, 4.6f, M(Tex.Siding, 0xC8553D).Facade(Fac.Shopfront, Trim.White), 4, 1); GableRoof(-18, 18, -5, 5, 4.6f, 0.5f, true, M(Tex.Shingle, 0x3E7C8C), White, M(Tex.Siding, 0xC8553D)); for (int s = -1; s <= 1; s += 2) { Cyl(s * 18, 0, 0, 8, 2.4f, 2.4f, 12, M(Tex.Siding, 0xE0B04A), false); Spire(s * 18, 0, 8, 4, 3, 12, rail, White); } Warped(); for (int i = 0; i < 6; i++) Palm(-hw + 6 + i * (W - 12) / 5, hd - 2.4f, 9 + i % 3); Top = 23;
    }

    void LmDepot()
    {
        Base(Slabs, 0x86827A); Rigid(0, 0); var wall = M(Tex.Plaster, 0xE8DEC8); var clay = M(Tex.ClayTile, 0x965F4A); var tile = M(Tex.ClayTile, 0x3E7C8C); var gold = M(Tex.ClayTile, 0xD0A83A); float zf = hd - 12; Walls(Rect(-14, -16, 14, zf), 0, 13, wall); GableRoof(-14, 14, -16, zf - 1.4f, 13, 0.42f, false, clay, wall, wall, 0.4f, 0.1f, false); Box(-14, 0, zf - 1.4f, 14, 17, zf, wall); Box(-8, 17, zf - 1.4f, 8, 19.4f, zf, wall, Side.All); Push(0, 0, zf); Pane(-7, 0.1f, 7, 12.4f, 0.06f, Fac.WinArch, Trim.Brown, 3); Vault2(7.4f, 5.4f, 0.2f, M(Tex.Ashlar, 0xD3C29E), 14, 0.9f); Pop();
        for (int s = -1; s <= 1; s += 2) { float x = s * 18; Box(x - 4, 0, zf - 8, x + 4, 17.5f, zf, wall, Side.Ring); Band(Rect(x - 4, zf - 8, x + 4, zf), 17, 17.7f, 0.5f, wall, 1); Cap(Rect(x - 4.4f, zf - 8.4f, x + 4.4f, zf + 0.4f), 17.7f, wall); for (int k = 0; k < 4; k++) { Push(x, 0, zf - 4, k * 90); Push(0, 0, 4); Pane(-1.4f, 10.6f, 1.4f, 15.4f, 0.05f, Fac.WinArch, Trim.Brown); Pane(-0.6f, 4, 0.6f, 7, 0.05f, Fac.WinDark, Trim.Brown); Pop(); Pop(); } Walls(Ngon(x, zf - 4, 3.2f, 8, 0.5f), 17.7f, 20.4f, wall.Facade(Fac.WinArch, Trim.Brown), 2, 1); Dome(x, 20.4f, zf - 4, 3.5f, 0.95f, 16, 5, tile); for (int i = 0; i < 8; i++) { float a = i * MathF.Tau / 8; for (int k = 0; k < 4; k++) { Vector3 Q(float t) => new(x + MathF.Sin(a) * 3.58f * MathF.Cos(t), 20.4f + 3.4f * MathF.Sin(t), zf - 4 + MathF.Cos(a) * 3.58f * MathF.Cos(t)); Bar(Q(k * 0.35f), Q((k + 1) * 0.35f), 0.4f, 0.14f, gold); } } Cyl(x, zf - 4, 23.4f, 25, 0.7f, 0.5f, 8, wall, false); Dome(x, 25, zf - 4, 0.7f, 1, 8, 3, gold);
            // long low wing with an arcade
            float a0 = s < 0 ? -hw + 3 : 22, a1 = s < 0 ? -22 : hw - 3; Walls(Rect(a0, -10, a1, zf - 6), 0, 6, wall.Facade(Fac.WinCasement, Trim.Brown), 4, 1); GableRoof(a0, a1, -10, zf - 6, 6, 0.36f, true, clay, wall, wall, 0.7f, 0.3f, false); Box(a0, 4.2f, zf - 6, a1, 4.8f, zf - 1, wall, Side.All, clay); for (float q = a0 + 0.6f; q < a1; q += 4.4f) { BoxC(q, 0, zf - 1.4f, 0.9f, 4.2f, 0.9f, wall); } }
        // platforms behind
        for (int k = 0; k < 2; k++) { float z = -hd + 5 + k * 8; Pave(-hw + 2, z - 2.4f, hw - 2, z + 2.4f, Conc, 0.35f); Box(-40, 4.2f, z - 2.2f, 40, 4.5f, z + 2.2f, M(Tex.MetalRib, 0x8C4A3A), Side.All); for (int i = 0; i < 10; i++) BoxC(-38 + i * 8.4f, 0.3f, z, 0.3f, 3.9f, 0.3f, DarkSteel, Side.Ring); } Warped(); for (int i = 0; i < 9; i++) if (i != 4) Palm(-48 + i * 12, hd - 4, 12 + i % 2 * 2); Fountain(0, hd - 6, 2.2f); Top = 26;
    }

    void LmBallpark()
    {
        Base(Paving, 0x86827A); Rigid(0, 0); var sand = M(Tex.Stone, 0xC9B28C); var steel = M(Tex.Plain, 0xE2E1DB); var seat = M(Tex.Plain, 0x2A3F5F); var seatB = M(Tex.Plain, 0x33507A); var dirt = M(Tex.Soil, 0xA9744E); var chalk = M(Tex.Plain, 0xEDEBE2); const float hz = 48; Vector2[] f = { new(-83, -14), new(-59, 7), new(-37, 30), new(-21, 50), new(-9, 62), new(9, 62), new(21, 50), new(37, 30), new(59, 7), new(83, -14) }; int n = f.Length;
        Vector2 Out(int i, float by) { Vector2 N(int k) { var d = f[k + 1] - f[k]; return new Vector2(-d.Y, d.X).Normalized(); } var a = N(Math.Max(i - 1, 0)); var b = N(Math.Min(i, n - 2)); var m = (a + b).Normalized(); return f[i] + m * by / MathF.Max(0.6f, m.Dot(a)); } Vector3 V(int i, float by, float y) { var p = Out(i, by); return new(p.X, y, p.Y); }
        // field: grass, infield, lines
        var arc = new Vector2[15]; for (int i = 0; i <= 12; i++) { float a = -MathF.PI / 4 + MathF.PI / 2 * i / 12, r = 102 + 19 * MathF.Cos(a * 2); arc[13 - i - 1 + 0] = new(MathF.Sin(a) * r, hz - MathF.Cos(a) * r); } arc[13] = new(-12, 60); arc[14] = new(12, 60); { var lawn = new Vector2[15]; for (int i = 0; i < 15; i++) lawn[i] = arc[i]; Cap(lawn, 0.12f, M(Tex.Grass, 0x5E8A3C)); for (int i = 0; i < 12; i++) { var a = arc[i]; var b = arc[i + 1]; Bar(new(a.X, 1.3f, a.Y), new(b.X, 1.3f, b.Y), 0.4f, 2.6f, M(Tex.Plain, 0x2E4A38)); } }
        { var dia = new Vector2[14]; for (int i = 0; i <= 10; i++) { float a = MathF.PI / 4 - MathF.PI / 2 * i / 10; dia[i] = new(MathF.Sin(a) * 45, hz - MathF.Cos(a) * 45); } dia[11] = new(-4, hz + 3); dia[12] = new(0, hz + 5); dia[13] = new(4, hz + 3); Cap(dia, 0.14f, dirt); Push(0, 0, hz - 19.4f, 45); Flat(-11.6f, -11.6f, 11.6f, 11.6f, 0.16f, M(Tex.Grass, 0x66944A)); foreach (var (x, z) in new[] { (13.7f, 13.7f), (13.7f, -13.7f), (-13.7f, -13.7f), (-13.7f, 13.7f) }) Flat(x - 0.5f, z - 0.5f, x + 0.5f, z + 0.5f, 0.19f, chalk); Pop(); Disc(0, hz - 18.4f, 0.19f, 2.8f, 14, dirt); for (int s = -1; s <= 1; s += 2) Bar(new(0, 0.16f, hz), new(s * 72, 0.16f, hz - 72), 0.25f, 0.06f, chalk); }
        // stands in three decks, open towards the bay
        (float b0, float y0, float b1, float y1)[] deck = { (0, 1.4f, 17, 9), (14, 13, 25, 20.5f), (20, 25, 34, 38) }; for (int d = 0; d < 3; d++) { var (b0, y0, b1, y1) = deck[d]; int from = d == 2 ? 1 : 0, to = d == 2 ? n - 2 : n - 1; for (int i = from; i < to; i++) { for (int k = 0; k < 4; k++) { float t0 = k / 4f, t1 = (k + 1) / 4f; Quad(V(i + 1, Mathf.Lerp(b0, b1, t0), Mathf.Lerp(y0, y1, t0)), V(i, Mathf.Lerp(b0, b1, t0), Mathf.Lerp(y0, y1, t0)), V(i, Mathf.Lerp(b0, b1, t1), Mathf.Lerp(y0, y1, t1)), V(i + 1, Mathf.Lerp(b0, b1, t1), Mathf.Lerp(y0, y1, t1)), (k + d) % 2 == 0 ? seat : seatB); } Quad(V(i + 1, b0, y0 - 1.4f), V(i, b0, y0 - 1.4f), V(i, b0, y0 + 0.9f), V(i + 1, b0, y0 + 0.9f), steel); if (d > 0) Quad(V(i, b0, y0 - 0.4f), V(i + 1, b0, y0 - 0.4f), V(i + 1, b1, y1 - 0.6f), V(i, b1, y1 - 0.6f), steel); Quad(V(i, b1, y1 - 1), V(i + 1, b1, y1 - 1), V(i + 1, b1, y1 + 1.2f), V(i, b1, y1 + 1.2f), steel); Quad(V(i + 1, b1 - 0.05f, y1 - 1), V(i, b1 - 0.05f, y1 - 1), V(i, b1 - 0.05f, y1 + 1.2f), V(i + 1, b1 - 0.05f, y1 + 1.2f), steel); } }
        for (int i = 0; i < n - 1; i++) { var a = V(i, 29, 0); var b = V(i + 1, 29, 0); Wall(a, b, 11, sand.Facade(Fac.Shopfront, Trim.Bronze), 5.4f, 2); var c = Out(i, 29); var d = Out(i + 1, 29); var e = Out(i + 1, 16); var g = Out(i, 16); Quad(V(i, 29, 11), V(i + 1, 29, 11), V(i + 1, 16, 11), V(i, 16, 11), Slabs); if (i > 0 && i < n - 2) { Bar(V(i, 31, 0), V(i, 31, 34), 1.1f, 1.1f, steel); Bar(V(i, 31, 22), V(i, 40, 41), 0.6f, 0.6f, steel); } }
        for (int i = 1; i < n - 2; i++) { var a = V(i, 27, 43.5f); var b = V(i + 1, 27, 43.5f); var c = V(i + 1, 37, 41); var d = V(i, 37, 41); Quad(d, c, b, a, steel); Quad(a, b, c, d, steel.Mul(0.8f)); } // sun roof over the top rows
        // two ends that close the bowl, light towers, scoreboard, the old brick warehouse in left field
        for (int s = 0; s < 2; s++) { int i = s == 0 ? 0 : n - 1; var p = Out(i, 16); Box(p.X - 6, 0, p.Y - 7, p.X + 6, 24, p.Y + 7, sand); Box(p.X - 3, 24, p.Y - 4, p.X + 3, 30, p.Y + 4, sand); } foreach (var (x, z) in new[] { (-92f, -36f), (92f, -36f), (-52f, -84f), (52f, -84f) }) { for (int k = 0; k < 2; k++) Bar(new(x - 1.4f + k * 2.8f, 0, z), new(x - 0.6f + k * 1.2f, 40, z), 0.6f, 0.6f, steel); Push(x, 40, z, Mathf.RadToDeg(MathF.Atan2(-x, 10 - z))); Box(-5, 0, -0.4f, 5, 5, 0.4f, DarkSteel, Side.All); for (int a = 0; a < 5; a++) for (int b = 0; b < 3; b++) { Push(-4 + a * 2, 0.9f + b * 1.6f, 0.45f); Rnd2(0.62f, Glow(0xF4F1E0)); Pop(); } Pop(); }
        Push(44, 0, -78, -28); Box(-14, 8, -1, 14, 24, 1, Black, Side.All); Quad(new(-13, 9, 1.05f), new(13, 9, 1.05f), new(13, 23, 1.05f), new(-13, 23, 1.05f), Glow(0x2F5A3A)); for (int s = -1; s <= 1; s += 2) Bar(new(s * 9, 0, 0), new(s * 9, 9, 0), 1, 1, steel); Pop(); Storeys(Rect(-99, -52, -80, -24), 0, 4.6f, 4, M(Tex.Brick, 0x8E5440), Fac.BrickArch, Trim.DarkGreen, Boards, 1.2f); Storeys(Rect(-20, -hd + 4, 20, -hd + 14), 0, 4.5f, 2, sand, Fac.OfficeRibbon, Trim.Bronze, Sedum);
        Warped(); for (int i = 0; i < 9; i++) { PavedTree(-92 + i * 23, hd - 4, 8, 12); if (i is < 3 or > 5) Tree(-92 + i * 23, -hd + 7, 8, 13); } Pave(26, -hd + 4, 100, -hd + 16, Lawn, 0.1f); Top = 45;
    }

    /// <summary>An upright plate across the building with a round hole: o is its convex outline as (z, y), starting at the outer foot and going up; the first rim edges get a face.</summary>
    void Fin(float x, float w, Vector2[] o, Vector2 c, float r, int rim, Mat m)
    {
        var lod = To; w /= 2; Vector3 V(float s, Vector2 p) => new(x + s, p.Y, p.X); for (int e = 0; e < rim; e++) Quad(V(-w, o[e]), V(w, o[e]), V(w, o[(e + 1) % o.Length]), V(-w, o[(e + 1) % o.Length]), m);
        for (int l = 0; l < 2; l++)
        {
            To = lod & (l == 0 ? Lod.Near : Lod.Far); if (To == 0) continue; int seg = l == 0 ? 16 : 6; var a = new System.Collections.Generic.List<float>(); for (int i = 0; i < seg; i++) a.Add(MathF.Tau * i / seg); foreach (var q in o) a.Add(Mathf.PosMod((q - c).Angle(), MathF.Tau)); a.Sort();
            Vector2 Edge(float t) { var d = Vector2.FromAngle(t); float best = 1e9f; for (int e = 0; e < o.Length; e++) { var p = o[e] - c; var s = o[(e + 1) % o.Length] - o[e]; float k = d.Cross(s); if (MathF.Abs(k) < 1e-5f) continue; float far = p.Cross(s) / k; if (far > 0) best = MathF.Min(best, far); } return c + d * best; }
            for (int i = 0; i < a.Count; i++) { float t0 = a[i], t1 = i + 1 < a.Count ? a[i + 1] : a[0] + MathF.Tau; if (t1 - t0 < 1e-3f) continue; Vector2 p = Edge(t0), q = Edge(t1), u = c + Vector2.FromAngle(t0) * r, v = c + Vector2.FromAngle(t1) * r; Quad(V(w, q), V(w, p), V(w, u), V(w, v), m); Quad(V(-w, p), V(-w, q), V(-w, v), V(-w, u), m); if (l == 0) Quad(V(w, u), V(-w, u), V(-w, v), V(w, v), m.Mul(0.86f)); }
        }
        To = lod;
    }
    /// <summary>A smooth curved sheet: f gives the place for u and v from 0 to 1, seen from the side where u runs to the right and v up. grid: cells of a facade. under: how light the other side is, 0 leaves it out.</summary>
    void Skin(Func<float, float, Vector3> f, int nu, int nv, Mat m, Vector2 grid = default, float under = 0)
    {
        for (int l = 0; l < 2; l++) for (int s = 0; s < (under > 0 ? 2 : 1); s++)
            {
                if ((To & (Lod)(1 << l)) == 0) continue; var buf = l == 0 ? Near : Far; int a = l == 0 ? nu : Math.Max(1, nu / 2), b = l == 0 ? nv : Math.Max(1, nv / 2), i0 = buf.Verts; var mm = s == 0 ? m : m.Mul(under);
                for (int j = 0; j <= b; j++) for (int i = 0; i <= a; i++) { float u = i / (float)a, v = j / (float)b; const float e = 0.02f; var n = (X.Basis * (f(u + e, v) - f(u - e, v)).Cross(f(u, v + e) - f(u, v - e))).Normalized(); if (s == 1) n = -n; var p = X * f(u, v); Vert(buf, p, n, AutoUv(p, n), new Vector2(u, v) * grid, mm, 1, 0); }
                for (int j = 0; j < b; j++) for (int i = 0; i < a; i++) { int k = i0 + j * (a + 1) + i, t = k + a + 1; if (s == 0) { buf.Tri(k, k + 1, t + 1); buf.Tri(k, t + 1, t); } else { buf.Tri(k, t + 1, k + 1); buf.Tri(k, t, t + 1); } }
            }
    }

    void LmConvention()
    {
        Base(Paving, 0x86827A); Rigid(0, 0); var conc = M(Tex.Concrete, 0xD6D0C3); var glass = M(Tex.Panel, 0xA9BFC6); var white = M(Tex.Plain, 0xF4F3EE); const float roof = 14.8f, deck = 16.4f, zb = -30, zc = 22, r = 12, spring = 8, terrace = 5.5f;
        Storeys(Rect(-150, zb, 150, 13), 0, roof / 2, 2, conc, Fac.OfficeRibbon, Trim.DarkGrey, RoofLight, 0.9f);
        // street side: a half-round glass vault on a glass lobby, from one round corner to the other
        var pane = glass.Facade(Fac.OfficeGlass, Trim.SpandrelWhite); pane.Bay = 3; pane.Floor = 3.1f; pane = pane.Lit(0.25f); var dome = pane; dome.Bay = 2.2f; Walls(Rect(-132, 12, 132, zc + r), 0, spring, glass.Facade(Fac.Lobby, Trim.White), 4, 2); Band(Rect(-132, 12, 132, zc + r), spring - 0.5f, spring + 0.3f, 0.5f, conc, 0, true, 0); Skin((u, v) => new(-132 + u * 264, spring + MathF.Sin(v * 2.7f) * r, zc + MathF.Cos(v * 2.7f) * r), 1, 12, pane, new Vector2(88, 10));
        void Round(float x, float z, float q, float h) { const int n = 20; float g = h / 3; Drum(x, z, q, 0, g, 1, glass, Fac.Lobby, Trim.White, n); Drum(x, z, q, g, g / 2, 4, pane, Fac.OfficeGlass, Trim.SpandrelWhite, n); To = Lod.Near; Cyl(x, z, g - 0.4f, g + 0.4f, q + 0.5f, q + 0.5f, n, conc, false); Cyl(x, z, g * 2 - 0.25f, g * 2 + 0.25f, q + 0.3f, q + 0.3f, n, conc, false); To = Lod.Both; Band(Ngon(x, z, q, n, 0.5f), h - 0.6f, h + 0.9f, 0.7f, conc, 1, false); Skin((u, v) => { float a = u * MathF.Tau, e = v * 0.98f; return new(x + MathF.Sin(a) * q * (1 - e), h + q * 0.3f * (1 - (1 - e) * (1 - e)), z + MathF.Cos(a) * q * (1 - e)); }, 20, 3, dome, new Vector2(20, 3)); Cyl(x, z, h + q * 0.28f, h + q * 0.34f, q * 0.16f, q * 0.16f, 8, white); }
        for (int s = -1; s <= 1; s += 2) { Round(s * 143, 24, 14, 19.5f); Round(s * 49, 32, 9.5f, 19.5f); Round(s * 139, zb - 3, 11, 16.5f); }
        // the row of concrete fins with round holes, over the vault and down to the terrace
        Vector2[] front = { new(44, 0), new(44, 8.5f), new(23.5f, 22.4f), new(zc, 22.4f), new(zc, 0) }, back = { new(zb, terrace), new(zb, 18.2f), new(zb - 1.5f, 18.2f), new(-41, 11), new(-41, terrace) };
        for (int s = -1; s <= 1; s += 2) for (int i = 0; i < 9; i++) { float x = s * (7 + i * 14); if (i != 3) { Fin(x, 1.8f, front, new(38.6f, 6.4f), 3.7f, 3, conc); Stop(x - 0.9f, zc + r, x + 0.9f, 44); } if (i > 1) Fin(x, 1.8f, back, new(-35.4f, 10), 2.9f, 4, conc); }
        for (int s = -1; s <= 1; s += 2) for (int i = 0; i < 2; i++) Vault(MathF.Min(s * 56, s * 124), MathF.Max(s * 56, s * 124), -21 + i * 16, -13 + i * 16, roof, 3.4f, 6, glass, white);
        // the sails: five white tents, two peaks each, held up by masts on a deck
        Box(-48, roof, zb + 1, 48, deck, 9, conc, Side.NoBottom, Slabs); const float t0 = -26, t1 = 8, low = 20.6f, high = 33.5f, wide = 18; var cloth = white.Lit(0.3f);
        for (int i = 0; i < 5; i++)
        {
            float xa = -45 + i * wide; Skin((u, v) => { float a = MathF.Abs(u * 2 - 1), b = v * 2 - 1, d = MathF.Sqrt(a * a + MathF.Pow((MathF.Abs(b) - 0.5f) / 0.72f, 2)), peak = MathF.Pow(MathF.Max(0, 1 - d), 1.35f), ridge = 0.42f * MathF.Pow(MathF.Max(0, 1 - a), 1.3f) * (1 - 0.45f * b * b); float z = Mathf.Lerp(t1, t0, v) + b * -2.6f * (a * a - 0.4f); return new(xa + u * wide, low + (high - low) * (peak + ridge * (1 - peak)), z); }, 8, 8, cloth, default, 0.88f);
            for (int k = 0; k < 2; k++) { float z = Mathf.Lerp(t0, t1, 0.25f + k * 0.5f); Bar(new(xa + wide / 2, 25, z), new(xa + wide / 2, 37, z), 0.45f, 0.45f, white); }
        }
        for (int i = 0; i <= 5; i++) for (int k = -1; k <= 1; k += 2) { float x = -45 + i * wide, z = k < 0 ? t0 - 1.5f : t1 + 1.5f; Bar(new(x, deck - 1.6f, z - k * 1), new(x, low + 0.3f, z), 0.8f, 1.3f, conc); Bar(new(x, deck, z - k * 8), new(x, low, z - k * 0.6f), 0.6f, 0.9f, conc); }
        // bay side: a terrace and wide stairs, the middle ones all the way up to the sails
        Walls(Rect(-146, -46, 146, zb), 0, terrace, conc.Facade(Fac.Shopfront, Trim.DarkGrey), 6, 1); Box(-146, terrace - 0.4f, -46.4f, 146, terrace, zb, conc, Side.NoBottom, Slabs);
        void Flight(float x0, float x1, float z0, float z1, float y0, float y1)
        {
            var lod = To; To = lod & Lod.Far; Quad(new(x1, y0, z0), new(x0, y0, z0), new(x0, y1, z1), new(x1, y1, z1), Slabs); To = lod & Lod.Near; int n = (int)MathF.Round((y1 - y0) / 0.42f);
            for (int i = 0; i < n; i++) { float za = Mathf.Lerp(z0, z1, i / (float)n), zn = Mathf.Lerp(z0, z1, (i + 1) / (float)n), ya = Mathf.Lerp(y0, y1, i / (float)n), yn = Mathf.Lerp(y0, y1, (i + 1) / (float)n); Quad(new(x1, ya, za), new(x0, ya, za), new(x0, yn, za), new(x1, yn, za), conc.Mul(0.93f)); Flat(x0, za, x1, zn, yn, Slabs); }
            To = lod; Tri(new(x1, y0, z1), new(x1, y0, z0), new(x1, y1, z1), conc); Tri(new(x0, y0, z0), new(x0, y0, z1), new(x0, y1, z1), conc); foreach (float x in new[] { x0, x1 }) Bar(new(x, y0 + 0.5f, z0 - 0.4f), new(x, y1 + 0.5f, z1), 0.9f, 1.3f, conc, true);
        }
        Flight(-19, 19, -54.5f, -46, 0, terrace); Flight(-17, 17, -44.5f, zb + 1, terrace, deck); for (int s = -1; s <= 1; s += 2) Flight(s * 84 - 13, s * 84 + 13, -54.5f, -46, 0, terrace);
        // the main door under a half-round canopy
        Push(0, 0, 39.5f, 90); Vault(-5.5f, 5.5f, -6, 6, 5, 5.2f, 8, glass, pane); Box(-5.5f, 4.4f, -6, 5.5f, 5, 6, white, Side.All); Pop(); for (int s = -1; s <= 1; s += 2) Cyl(s * 5.2f, 44, 0, 4.4f, 0.35f, 0.35f, 8, white, false); Entrance(0, zc + r, 8, 4, white, 1.5f, 3);
        Warped(); Pave(-hw + 4, hd - 10, hw - 4, hd - 4, Tarmac); for (int s = -1; s <= 1; s += 2) Pave(s * 114 - 3.6f, hd - 4, s * 114 + 3.6f, hd, Tarmac); for (int i = 0; i < 22; i++) if (i is < 10 or > 11) Palm(-hw + 10 + i * (W - 20) / 21, hd - 2, 12 + i % 3); for (int i = 0; i < 4; i++) Flagpole(i < 2 ? -15 + i * 4 : 3 + i * 4, hd - 2, 12, i % 2 == 0 ? 0x2C4668u : 0xB03A2Au);
        for (int s = -1; s <= 1; s += 2) { PalmRow(s * 27, -hd + 4, s * 63, -hd + 4, 4, 11); PalmRow(s * 105, -hd + 4, s * 153, -hd + 4, 5, 11); } Top = 37;
    }

    void LmCounty()
    {
        Base(Lawn, 0x86827A); Rigid(0, 0); var wall = M(Tex.Plaster, 0xE6DDC8); var clay = M(Tex.ClayTile, 0x9A5F48); var tile = M(Tex.ClayTile, 0x3E7C8C); var gold = M(Tex.Plain, 0xC9A24A); const float fh = 4.2f; for (int s = -1; s <= 1; s += 2) { float a = s < 0 ? -58 : 16, b = s < 0 ? -16 : 58; Walls(Rect(a, -13, b, 11), 0, fh * 4, wall.Facade(Fac.CivicTall, Trim.Bronze), 4, 4); HipRoof(a, b, -13, 11, fh * 4, 0.3f, clay, wall, 0.8f, false); float x = s * 53; Walls(Rect(x - 7, -16, x + 7, 14), 0, 19.5f, wall.Facade(Fac.CivicTall, Trim.Bronze), 4, 4); HipRoof(x - 7, x + 7, -16, 14, 19.5f, 0.34f, clay, wall, 0.8f, false); }
        Walls(Rect(-16, -16, 16, 15), 0, fh * 5, wall.Facade(Fac.CivicTall, Trim.Bronze), 4, 5); Cap(Rect(-16, -16, 16, 15), fh * 5, RoofLight); Band(Rect(-16, -16, 16, 15), fh * 5 - 0.5f, fh * 5 + 1, 0.4f, wall, 0.8f); (float r, float h)[] t = { (11, 10), (8.6f, 8), (6.2f, 5) }; float y = fh * 5; foreach (var (r, h) in t) { var p = Chamfer(-r, -r - 0.5f, r, r - 0.5f, 1.4f); Walls(p, y, y + h, wall.Facade(Fac.CivicTall, Trim.Bronze), 3, h > 6 ? 2 : 1); y += h; Band(p, y - 0.7f, y, 0.35f, tile, 0.5f); Cap(p, y, wall); for (int k = 0; k < 4; k++) { float a = MathF.PI / 4 + k * MathF.PI / 2; BoxC(MathF.Sin(a) * r * 1.2f, y - 1, MathF.Cos(a) * r * 1.2f - 0.5f, 1.4f, 3, 1.4f, wall); } } PyramidTop(-5, -5.5f, 5, 4.5f, y, 0.55f * 5, tile); Cyl(0, -0.5f, y + 2.6f, y + 8, 0.12f, 0.05f, 5, gold, false); Push(0, 0, 15); for (int i = -1; i <= 1; i++) { Pane(-1.6f + i * 5, 1.2f, 1.6f + i * 5, 8, 0.06f, Fac.WinArch, Trim.Bronze); } Pop(); Steps(0, 15.2f, 20, 1.2f, wall); Top = y + 8;
        Warped(); Pave(-7, 16, 7, hd, Slabs); Pave(-hw + 6, 22, hw - 6, 26, Slabs); PalmRow(-58, 31, -12, 31, 7, 15); PalmRow(12, 31, 58, 31, 7, 15); PalmRow(-58, -24, 58, -24, 12, 13); Pave(-46, -hd + 5, 46, -hd + 12, PoolWater, 0.1f); for (int s = -1; s <= 1; s += 2) { Flagpole(s * 9, 22, 13, s < 0 ? 0xB03A2Au : 0x2C4668u); Tree(s * 40, hd - 5, 8, 11); Tree(s * 24, hd - 5, 8, 11); }
    }
}
