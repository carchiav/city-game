using System;
using Godot;

namespace CityGame;

// Railway station, monorail station and streetcar depot. The game draws the rails, beams and vehicles; the strips they need stay empty here.
sealed partial class Lot
{
    // ------------------------------------------------------------ shared parts

    static readonly uint[] LineCols = { 0x1D549E, 0x2F7A52, 0xA5402A };

    /// <summary>Flight of steps along x from its top end to its bottom end, with stringers, handrails and a soffit. smooth: an escalator.</summary>
    void Flight(float xt, float xb, float z0, float z1, float yt, float yb, Mat m, bool smooth = false)
    {
        var lod = To; float s = MathF.Sign(xb - xt), run = MathF.Abs(xb - xt); To = lod & Lod.Far; void Plane(float dy, Mat q, bool up) { Vector3 a = new(xt, yt + dy, z1), b = new(xb, yb + dy, z1), c = new(xb, yb + dy, z0), d = new(xt, yt + dy, z0); if (s > 0 == up) Quad(a, b, c, d, q); else Quad(b, a, d, c, q); }
        Plane(0, m, true); Plane(-0.3f, m, false); To = lod & Lod.Near; Plane(-0.32f, m, false); int n = Math.Max(1, (int)MathF.Round((yt - yb) / (smooth ? 0.21f : 0.172f)));
        for (int i = 0; i < n; i++) { float a = xt + s * run * i / n, b = xt + s * run * (i + 1) / n, y = yt - (yt - yb) * (i + 1) / n + 0.02f; Box(MathF.Min(a, b), y - (yt - yb) / n, z0 + 0.06f, MathF.Max(a, b), y, z1 - 0.06f, smooth ? DarkSteel : m, Side.Top | (s > 0 ? Side.Left : Side.Right)); }
        for (int k = 0; k < 2; k++)
        {
            float z = k == 0 ? z0 : z1; Bar(new(xt, yt - 0.1f, z), new(xb, yb - 0.1f, z), 0.1f, 0.44f, smooth ? Steel : m); Bar(new(xt, yt + 1f, z), new(xb, yb + 1f, z), smooth ? 0.09f : 0.05f, 0.06f, smooth ? Black : Steel); int p = Math.Max(2, (int)(run / 1.6f));
            if (smooth) { Vector3 a = new(xt, yt + 0.12f, z), b = new(xb, yb + 0.12f, z), c = new(xb, yb + 0.96f, z), d = new(xt, yt + 0.96f, z); Quad(a, b, c, d, M(Tex.Plain, 0x8FA9A8)); Quad(b, a, d, c, M(Tex.Plain, 0x8FA9A8)); }
            else { Bar(new(xt, yt + 0.55f, z), new(xb, yb + 0.55f, z), 0.035f, 0.035f, Steel); for (int i = 0; i <= p; i++) { float t = (float)i / p; BoxC(Mathf.Lerp(xt, xb, t), Mathf.Lerp(yt, yb, t), z, 0.05f, 1f, 0.05f, Steel, Side.Ring); } }
        }
        To = lod;
    }
    /// <summary>Glazed lift shaft with a door on the side given by yaw (0 = towards +z).</summary>
    void LiftShaft(float x, float z, float y0, float y1, float w, float d, uint accent, float yaw, params float[] stops)
    {
        var lod = To; var fp = Rect(x - w / 2, z - d / 2, x + w / 2, z + d / 2); var g = M(Tex.Panel, 0x9AA2A6).Facade(Fac.OfficeGlass, Trim.SpandrelGrey); Walls(fp, y0, y1, g, MathF.Min(w, d), Math.Max(1, (int)MathF.Round((y1 - y0) / 3))); Box(x - w / 2 - 0.15f, y1, z - d / 2 - 0.15f, x + w / 2 + 0.15f, y1 + 0.35f, z + d / 2 + 0.15f, M(Tex.Plain, accent), Side.All); Top = MathF.Max(Top, y1 + 0.35f); To = lod & Lod.Near;
        for (int i = 0; i < 4; i++) BoxC(x + (i % 2 * 2 - 1) * w / 2, y0, z + (i / 2 * 2 - 1) * d / 2, 0.16f, y1 - y0, 0.16f, Steel, Side.Ring); Push(x, 0, z, yaw); float h = (yaw % 180 == 0 ? d : w) / 2; foreach (float y in stops) { Box(-0.72f, y, h, 0.72f, y + 2.4f, h + 0.07f, Steel, Side.NoBottom); Box(-0.5f, y + 0.05f, h, -0.02f, y + 2.1f, h + 0.09f, M(Tex.Plain, 0xB9BDBE), Side.Front); Box(0.02f, y + 0.05f, h, 0.5f, y + 2.1f, h + 0.09f, M(Tex.Plain, 0xB9BDBE), Side.Front); } Pop(); To = lod;
    }
    /// <summary>Platform canopy along x: two slopes falling to a gutter at zc, on a row of posts there. Lights hang below it.</summary>
    void PlatformRoof(float x0, float x1, float z0, float zc, float z1, float yFloor, float yc, float ye, Mat skin, uint accent, float reach = 6)
    {
        var lod = To; const float t = 0.16f; var under = M(Tex.Plain, 0xC2C4C0).Lit(0.42f); var edge = M(Tex.Plain, accent);
        void Slope(float za, float ya, float zb, float yb) // za < zb
        {
            Quad(new(x0, yb + t, zb), new(x1, yb + t, zb), new(x1, ya + t, za), new(x0, ya + t, za), skin); Quad(new(x1, yb, zb), new(x0, yb, zb), new(x0, ya, za), new(x1, ya, za), under, 0.7f, 0.7f); Quad(new(x1, yb - 0.08f, zb), new(x1, ya - 0.08f, za), new(x1, ya + t + 0.03f, za), new(x1, yb + t + 0.03f, zb), edge); Quad(new(x0, ya - 0.08f, za), new(x0, yb - 0.08f, zb), new(x0, yb + t + 0.03f, zb), new(x0, ya + t + 0.03f, za), edge);
        }
        if (zc - z0 > 0.2f) { Slope(z0, ye, zc, yc); Box(x0, ye - 0.08f, z0 - 0.05f, x1, ye + t + 0.03f, z0, edge, Side.All); } if (z1 - zc > 0.2f) { Slope(zc, yc, z1, ye); Box(x0, ye - 0.08f, z1, x1, ye + t + 0.03f, z1 + 0.05f, edge, Side.All); }
        int n = Math.Max(2, (int)MathF.Round((x1 - x0) / 7.4f)); float gap = (x1 - x0) / n;
        for (int i = 0; i < n; i++)
        {
            float x = x0 + (i + 0.5f) * gap; To = lod & Lod.Far; BoxC(x, yFloor, zc, 0.3f, yc - yFloor, 0.3f, edge, Side.Ring); To = lod & Lod.Near; Cyl(x, zc, yFloor, yFloor + 0.45f, 0.24f, 0.24f, 10, ConcDark); Cyl(x, zc, yFloor + 0.45f, yc, 0.13f, 0.13f, 10, edge, false);
            if (zc - z0 > 0.2f) Bar(new(x, yc - 0.12f, zc), new(x, ye - 0.12f, z0 + 0.1f), 0.12f, 0.2f, edge); if (z1 - zc > 0.2f) Bar(new(x, yc - 0.12f, zc), new(x, ye - 0.12f, z1 - 0.1f), 0.12f, 0.2f, edge);
            for (int k = 0; k < 2; k++) { float z = k == 0 ? (z0 * 0.6f + zc * 0.4f) : (z1 * 0.6f + zc * 0.4f); if (MathF.Abs(z - zc) < 0.5f) continue; float y = Mathf.Lerp(yc, ye, 0.6f) - 0.14f; Box(x - gap * 0.36f, y, z - 0.07f, x + gap * 0.36f, y + 0.06f, z + 0.07f, LampCold, Side.All); }
            _pools.Add((X * new Vector3(x, yFloor, zc), reach, 0.34f));
        }
        To = lod;
    }
    /// <summary>Raised platform along x: concrete body, paving, pale coping and a yellow warning strip on the track side(s) (-1 back edge, +1 front edge).</summary>
    void Platform(float x0, float x1, float z0, float z1, float yb, float yt, int track, Mat? paving = null)
    {
        var lod = To; Box(x0, yb, z0, x1, yt, z1, M(Tex.Concrete, 0x9A978E), Side.Ring | (yb > 0 ? Side.Bottom : 0)); Tiles(x0, z0, x1, z1, paving ?? M(Tex.Paver, 0x9E9A91), yt, 3f); float e = track < 0 ? z0 : z1, s = track < 0 ? 1 : -1; Flat(x0, MathF.Min(e, e + s * 0.38f), x1, MathF.Max(e, e + s * 0.38f), yt + 0.012f, M(Tex.Concrete, 0xBDBAB0).Lit(0.4f)); Flat(x0, MathF.Min(e + s * 0.45f, e + s * 0.85f), x1, MathF.Max(e + s * 0.45f, e + s * 0.85f), yt + 0.013f, M(Tex.Plain, 0xD0A232).Lit(0.4f));
        To = lod & Lod.Near; Box(x0, yt - 0.16f, MathF.Min(e, e - s * 0.012f), x1, yt + 0.012f, MathF.Max(e, e - s * 0.012f), M(Tex.Concrete, 0xBDBAB0), track < 0 ? Side.Back : Side.Front); To = lod;
    }
    /// <summary>Clock in a wall frame.</summary>
    void Clock(float cx, float cy, float r, float z = 0)
    {
        var s = To; To &= Lod.Near; Tube(new(cx, cy, z), new(cx, cy, z + 0.12f), r * 1.14f, 18, DarkSteel); Push(cx, cy, z + 0.125f); Rnd2(r, OffWhite.Lit(0.75f)); BoxC(0, -0.04f, 0.02f, r * 0.09f, r * 0.85f, 0.02f, Black, Side.Front); Box(0, -r * 0.05f, 0, r * 0.6f, r * 0.05f, 0.03f, Black, Side.Front); for (int i = 0; i < 12; i++) { float a = i * MathF.Tau / 12; BoxC(MathF.Sin(a) * r * 0.85f, MathF.Cos(a) * r * 0.85f - r * 0.04f, 0.01f, r * 0.08f, r * 0.08f, 0.02f, Black, Side.Front); } Pop(); To = s & Lod.Far; if (To != 0) { Push(cx, cy, z + 0.08f); Rnd2(r, OffWhite.Lit(0.75f)); Pop(); } To = s;
    }
    /// <summary>Hanging or standing line board: coloured band, white field and a platform number.</summary>
    void PlatformSign(float x, float y, float z, float yaw, int number, uint col, bool posts)
    {
        var s = To; To &= Lod.Near; Push(x, y, z, yaw); for (int k = 0; k < 2; k++) { Push(0, 0, 0, k * 180); Board(-1.3f, 0, 1.3f, 0.62f, 0.06f, col); PlainDigit(number, -0.92f, 0.31f, 0.46f, 0.07f, col); Word("STATION", 0.35f, 0.31f, 0.27f, 0.07f, Trim.White); Pop(); } Box(-1.34f, -0.04f, -0.055f, 1.34f, 0.66f, 0.055f, DarkSteel, Side.All); for (int k = -1; k <= 1; k += 2) if (posts) BoxC(k * 1.1f, -1.6f, 0, 0.07f, 1.6f, 0.07f, DarkSteel, Side.Ring); else BoxC(k * 1.1f, 0.66f, 0, 0.03f, 0.7f, 0.03f, DarkSteel, Side.Ring); Pop(); To = s;
    }
    /// <summary>One digit on a board of the given colour.</summary>
    void PlainDigit(int d, float cx, float cy, float h, float z, uint col)
    {
        int i = SignIndex("0123456789"); float cu = 1f / BuildingLayers.SignCols, cv = 1f / BuildingLayers.SignRows, u0 = (i % BuildingLayers.SignCols + d / 10f) * cu, v0 = i / BuildingLayers.SignCols * cv, w = h * 0.5f; Quad(new(cx - w / 2, cy - h / 2, z), new(cx + w / 2, cy - h / 2, z), new(cx + w / 2, cy + h / 2, z), new(cx - w / 2, cy + h / 2, z), Lettering(Trim.White, col), new(u0, v0 + cv), new(u0 + cu / 10, v0), 0);
    }
    /// <summary>Small covered stand with parked bicycles.</summary>
    void BikeShelter(float x, float z, float yaw, float w)
    {
        var s = Save(); Rigid(x, z); Push(x, 0, z, yaw); Quad(new(-w / 2, 2.35f, 1.1f), new(w / 2, 2.35f, 1.1f), new(w / 2, 2.75f, -1.1f), new(-w / 2, 2.75f, -1.1f), M(Tex.SeamRoof, 0x8A9094)); To = s.Item5 & Lod.Near; _prop = true; Quad(new(w / 2, 2.3f, 1.1f), new(-w / 2, 2.3f, 1.1f), new(-w / 2, 2.7f, -1.1f), new(w / 2, 2.7f, -1.1f), M(Tex.Plain, 0xB9BCBD).Lit(0.5f)); int n = (int)(w / 2.6f);
        for (int i = 0; i <= n; i++) BoxC(-w / 2 + 0.1f + i * (w - 0.2f) / n, 0, -1f, 0.09f, 2.68f, 0.09f, DarkSteel, Side.Ring);
        for (int i = 0; i < (int)(w / 0.62f); i++)
        {
            float bx = -w / 2 + 0.4f + i * 0.62f; Bar(new(bx, 0, 0.1f), new(bx, 0.75f, 0.1f), 0.04f, 0.5f, Steel); if (R.Chance(0.3f)) continue; var c = M(Tex.Plain, R.Pick<uint>(0x8E2F27, 0x2D5C94, 0x232527, 0x3E7A5E, 0xC9A24A, 0xB4B8BB)); float q = bx + 0.12f; // two wheels, frame, bar
            foreach (float wz in stackalloc[] { -0.52f, 0.52f }) { Vector3 o = new(q, 0.34f, wz); for (int j = 0; j < 6; j++) { float a = j * MathF.Tau / 6, b = (j + 1) * MathF.Tau / 6; Bar(o + new Vector3(0, MathF.Sin(a), MathF.Cos(a)) * 0.32f, o + new Vector3(0, MathF.Sin(b), MathF.Cos(b)) * 0.32f, 0.035f, 0.035f, Black); } }
            Bar(new(q, 0.34f, -0.52f), new(q, 0.78f, -0.18f), 0.03f, 0.04f, c); Bar(new(q, 0.78f, -0.18f), new(q, 0.8f, 0.36f), 0.03f, 0.04f, c); Bar(new(q, 0.8f, -0.2f), new(q, 0.36f, 0f), 0.03f, 0.04f, c); Bar(new(q, 0.36f, 0), new(q, 0.8f, 0.36f), 0.03f, 0.04f, c); Bar(new(q, 0.34f, 0.52f), new(q, 1f, 0.34f), 0.03f, 0.04f, c); Bar(new(q - 0.24f, 1f, 0.34f), new(q + 0.24f, 1f, 0.34f), 0.03f, 0.03f, Black); BoxC(q, 0.9f, -0.26f, 0.12f, 0.06f, 0.24f, Black, Side.All);
        }
        Pop(); Load(s); _pools.Add((X * new Vector3(x, 0, z), 5, 0.35f));
    }

    // ------------------------------------------------------------ railway station

    void TrainStation()
    {
        // back to front: far platform, two tracks (left empty), near platform, station house, forecourt
        const float L = 47.2f, y = 1.0f, bx = -30; var lod = To; float k = Var == 1 ? -1 : 1; uint line = LineCols[Var]; Base(M(Tex.Gravel, 0x6E6A63), 0x7E7A70); var steps = M(Tex.Concrete, 0xA6A39A); Rigid(0, 0);
        Platform(-L, L, -16, -12, 0, y, 1); Platform(-L, L, -3, 2.5f, 0, y, -1);
        var skin = Var == 1 ? M(Tex.Membrane, 0xB4B6B4) : M(Tex.SeamRoof, Var == 0 ? 0x5E6A70u : 0x8A5A48u); PlatformRoof(-14.5f, 46, -2.85f, -0.35f, 2.35f, y, 4.65f, 5.05f, skin, line); PlatformRoof(-46.5f, -34.5f, -2.85f, -0.35f, 2.35f, y, 4.65f, 5.05f, skin, line); PlatformRoof(-14.5f, 46, -15.4f, -15.4f, -12.3f, y, 4.55f, 5.05f, skin, line, 5); PlatformRoof(-46.5f, -34.5f, -15.4f, -15.4f, -12.3f, y, 4.55f, 5.05f, skin, line, 5);

        // footbridge: covered deck between two lift towers, stairs along both platforms
        const float yd = 7.0f; LiftShaft(bx, 1.15f, 0, 10.4f, 2.5f, 2.5f, line, 90, y, yd); LiftShaft(bx, -14.65f, 0, 10.4f, 2.5f, 2.5f, line, 90, y, yd); float d0 = bx + 1.35f, d1 = d0 + 2.9f; Box(d0, yd - 0.38f, -15.92f, d1, yd, 2.45f, steps, Side.All); var gl = M(Tex.Panel, 0x9AA2A6).Facade(Fac.OfficeGlass, Trim.SpandrelGrey);
        Wall(new(d1, yd, -0.05f), new(d1, yd, -13.4f), yd + 2.5f, gl, 2.2f, 1); Wall(new(d0, yd, -13.35f), new(d0, yd, -0.15f), yd + 2.5f, gl, 2.2f, 1); Wall(new(d1, yd, -15.92f), new(d0, yd, -15.92f), yd + 2.5f, gl, 2.2f, 1); Wall(new(d0, yd, 2.45f), new(d1, yd, 2.45f), yd + 2.5f, gl, 2.2f, 1); Box(d0 - 0.2f, yd + 2.5f, -16f, d1 + 0.2f, yd + 2.75f, 2.65f, M(Tex.Plain, line), Side.All, skin); Box(d0 - 0.05f, yd - 0.42f, -13.4f, d0 + 0.02f, yd + 0.1f, 0, M(Tex.Plain, line), Side.All); Box(d1 - 0.02f, yd - 0.42f, -13.4f, d1 + 0.05f, yd + 0.1f, -0.05f, M(Tex.Plain, line), Side.All);
        Flight(d1, d1 + 10.4f, 0.55f, 2.35f, yd, y, steps); Flight(d1, d1 + 10.4f, -15.85f, -14.05f, yd, y, steps); To = lod & Lod.Near; for (int q = 0; q < 2; q++) { float z = q == 0 ? -0.35f : -13.6f; BoxC(d0 + 0.25f, y, z, 0.35f, yd - 1.35f, 0.35f, Steel, Side.Ring); BoxC(d1 - 0.25f, y, z, 0.35f, yd - 1.35f, 0.35f, Steel, Side.Ring); float zs = q == 0 ? 1.45f : -14.95f; BoxC(d1 + 5.2f, y, zs, 0.3f, 2.6f, 1.5f, steps, Side.Ring); } Box(d0 + 0.6f, yd + 2.42f, -13, d1 - 0.6f, yd + 2.48f, 0, LampCold, Side.Bottom); To = lod;

        // platform furniture
        Push(0, y - Ground, 0); for (int i = 0; i < 7; i++) { float x = -10 + i * 8.6f; Bench(x + 1.2f, 1.6f, 180); Bench(x + 1.2f, -15.35f, 0); if (i % 2 == 0) { Bin(x + 3f, 1.7f, 0x3A4044); Bin(x + 3f, -15.4f, 0x3A4044); } } Bench(-41, 1.6f, 180); Bench(-41, -15.35f, 0); PayMachine(18.6f, 1.9f, 180); PayMachine(-22.6f + 2.4f, -1.2f, 90); Pop();
        PlatformSign(6, y + 2.75f, -0.35f, 90, 1, line, false); PlatformSign(27, y + 2.75f, -0.35f, 90, 1, line, false); PlatformSign(6, y + 2.75f, -14.2f, 90, 2, line, false); PlatformSign(27, y + 2.75f, -14.2f, 90, 2, line, false); foreach (float x in stackalloc[] { -40f, -4f, 14f, 36f }) PlatformSign(x, y + 1.7f, -15.7f, 0, 2, line, true);
        Railing(new(-L, y, -15.92f), new(L, y, -15.92f), 1.15f, DarkSteel, 0.45f); Railing(new(-L, y, 2.42f), new(-21.5f, y, 2.42f), 1.1f, DarkSteel, 0.45f); Railing(new(25, y, 2.42f), new(L, y, 2.42f), 1.1f, DarkSteel, 0.45f); for (int s = -1; s <= 1; s += 2) { Railing(new(s * (L - 0.05f), y, -2.4f), new(s * (L - 0.05f), y, 2.4f), 1.1f, DarkSteel, 0.45f); Railing(new(s * (L - 0.05f), y, -15.9f), new(s * (L - 0.05f), y, -12.6f), 1.1f, DarkSteel, 0.45f); }
        foreach (float x in stackalloc[] { -24.2f, -18.6f }) { YardLamp(x, -13.4f, 90, 5.5f, 1, y); }

        StationHouse(k, line);

        // ways up to the platform beside the house
        Steps(20.4f, 2.5f, 3.2f, y, steps, 0.32f); Box(22.3f, 0, 2.5f, 24.6f, y, 3.0f, steps, Side.NoBottom); Quad(new(22.3f, 0.08f, 11), new(24.6f, 0.08f, 11), new(24.6f, y, 3), new(22.3f, y, 3), Slabs); To = lod & Lod.Near; Quad(new(24.6f, 0, 11), new(24.6f, 0, 3), new(24.6f, y, 3), new(24.6f, 0.08f, 11), steps); Quad(new(22.3f, 0, 3), new(22.3f, 0, 11), new(22.3f, 0.08f, 11), new(22.3f, y, 3), steps); Railing(new(24.55f, y, 2.6f), new(24.55f, 0.08f, 11), 0.95f, DarkSteel, 0.8f); Railing(new(22.35f, y, 3f), new(22.35f, 0.08f, 11), 0.95f, DarkSteel, 0.8f); To = lod; Steps(-19.8f, 2.5f, 3f, y, steps, 0.32f);
        Forecourt_(line); Warped(); Shine();
    }

    void StationHouse(float k, uint line)
    {
        var lod = To; const float zb = 2.6f, zf = 9.3f; string word = "STATION";
        if (Var == 1)
        {
            // glass hall under one wide timber roof, clock on a slab
            var pale = M(Tex.Panel, 0xC6C8C5); Block(-9, zb, 9, zf, 0, 3.6f, 2, M(Tex.Panel, 0x8F9498), Fac.OfficeGlass, Trim.SpandrelGrey, Steel, 0.1f); Block(-18, zb + 0.6f, -9, zf - 0.8f, 0, 4.2f, 1, pale, Fac.OfficePunched, Trim.DarkGrey, Steel, 0.4f); Block(9, zb + 0.6f, 18, zf - 0.8f, 0, 4.2f, 1, pale, Fac.Shopfront, Trim.DarkGrey, Steel, 0.4f); var wood = M(Tex.Plank, 0xA07A50);
            Quad(new(-12, 7.7f, 11.4f), new(12, 7.7f, 11.4f), new(12, 9.6f, 1.4f), new(-12, 9.6f, 1.4f), M(Tex.SeamRoof, 0x8A9094)); Quad(new(12, 7.35f, 11.4f), new(-12, 7.35f, 11.4f), new(-12, 9.25f, 1.4f), new(12, 9.25f, 1.4f), wood.Lit(0.6f), 0.8f, 0.8f); Quad(new(-12, 7.35f, 11.4f), new(12, 7.35f, 11.4f), new(12, 7.7f, 11.4f), new(-12, 7.7f, 11.4f), wood); Quad(new(12, 7.35f, 11.4f), new(12, 9.25f, 1.4f), new(12, 9.6f, 1.4f), new(12, 7.7f, 11.4f), wood); Quad(new(-12, 9.25f, 1.4f), new(-12, 7.35f, 11.4f), new(-12, 7.7f, 11.4f), new(-12, 9.6f, 1.4f), wood); Quad(new(12, 9.25f, 1.4f), new(-12, 9.25f, 1.4f), new(-12, 9.6f, 1.4f), new(12, 9.6f, 1.4f), wood);
            To = lod & Lod.Near; for (int i = 0; i < 9; i++) { float x = -9 + i * 2.25f; Bar(new(x, 7.25f, 11.2f), new(x, 9.1f, 1.6f), 0.14f, 0.3f, wood); } for (int s = -1; s <= 1; s += 2) for (int i = 0; i < 2; i++) Bar(new(s * (4 + i * 5), 0, 10.6f), new(s * (4 + i * 5), 7.4f, 10.9f), 0.26f, 0.26f, wood); To = lod;
            float cx = -k * 14; Box(cx - 1.3f, 0, zf - 0.9f, cx + 1.3f, 13.4f, zf, pale, Side.NoBottom); Push(0, 0, zf); Clock(cx, 12, 0.95f); Pop(); Push(0, 0, zf - 0.9f, 180); Clock(-cx, 12, 0.95f); Pop(); Push(0, 0, 11.42f); Word(word, 0, 7.95f, 1.0f, 0.02f, Trim.Navy); Pop(); Entrance(0, zf, 5.4f, 3.1f, Steel, 1.7f, 2); Top = MathF.Max(Top, 13.4f);
        }
        else
        {
            bool mission = Var == 2; var wall = mission ? M(Tex.Plaster, 0xD6CCB6) : M(Tex.Brick, 0x8A5547); var stone = mission ? M(Tex.Plaster, 0xC4B898) : M(Tex.Ashlar, 0xBDB39E); var roof = mission ? M(Tex.ClayTile, 0x965F4A) : M(Tex.Shingle, 0x4A5058); var arch = mission ? Trim.Brown : Trim.DarkGreen;
            // hall with a gable to the street, lower wings on both sides
            Walls(Rect(-7, zb, 7, zf), 0, 7.4f, wall); GableRoof(-7, 7, zb, zf, 7.4f, mission ? 0.42f : 0.62f, false, roof, stone, wall, 0.5f, 0.35f); foreach (int s in stackalloc[] { -1, 1 }) { float a = s < 0 ? -18 : 7, b = s < 0 ? -7 : 18; Walls(Rect(a, zb + 0.7f, b, zf - 0.7f), 0, 4.2f, wall); if (mission) GableRoof(a, b, zb + 0.7f, zf - 0.7f, 4.2f, 0.42f, true, roof, stone, wall, 0.5f, 0.3f); else HipRoof(a, b, zb + 0.7f, zf - 0.7f, 4.2f, 0.55f, roof, stone, 0.5f); }
            for (int f = 0; f < 2; f++) // street side, then platform side
            {
                Push(0, 0, (zb + zf) / 2, f * 180); float z = (zf - zb) / 2; Push(0, 0, z); foreach (int s in stackalloc[] { -1, 1 }) Window(s * 4.6f, 1.2f, 1.7f, 4.4f, Fac.WinArch, Trim.White, stone); Window(0, 4.3f, 3f, 2.3f, Fac.WinArch, Trim.White, stone); To = lod & Lod.Far; Pane(-5.5f, 1.2f, 5.5f, 6.2f, 0.04f, Fac.WinArch, Trim.White, 4); To = lod; Pop(); Push(0, 0, z - 0.7f);
                foreach (int s in stackalloc[] { -1, 1 }) { for (int i = 0; i < 4; i++) Window(s * (8.6f + i * 2.6f), 0.9f, 1.2f, 2.3f, mission ? Fac.WinArch : Fac.WinSash, Trim.White, stone); To = lod & Lod.Far; Pane(s < 0 ? -17.2f : 7.8f, 1f, s < 0 ? -7.8f : 17.2f, 3.1f, 0.04f, Fac.WinSash, Trim.White, 4); To = lod; } Pop(); Pop();
            }
            To = lod & Lod.Near; Band(Rect(-7, zb, 7, zf), 0, 0.7f, 0.09f, stone); Band(Rect(-7, zb, 7, zf), 6.9f, 7.2f, 0.12f, stone); To = lod;
            if (mission)
            {
                // twin towers with small domes and an arcade
                foreach (int s in stackalloc[] { -1, 1 }) { float cx = s * 8.4f; Box(cx - 1.5f, 0, zf - 2.6f, cx + 1.5f, 10.6f, zf + 0.4f, wall, Side.Ring); Box(cx - 1.8f, 10.6f, zf - 2.9f, cx + 1.8f, 11f, zf + 0.7f, stone, Side.All); Dome(cx, 11, zf - 1.1f, 1.45f, 1.05f, 14, 5, M(Tex.ClayTile, 0x3F7A8A)); To = lod & Lod.Near; for (int e = 0; e < 4; e++) { Push(cx, 0, zf - 1.1f, e * 90); Push(0, 0, 1.5f); Pane(-0.5f, 7.8f, 0.5f, 9.9f, 0.02f, Fac.WinDark, Trim.Brown); Pop(); Pop(); } Cyl(cx, zf - 1.1f, 12.4f, 13.4f, 0.08f, 0.02f, 6, Black, false); To = lod; }
                Push(0, 0, zf); Clock(0, 8.35f, 0.72f, 0.02f); Pop(); Top = MathF.Max(Top, 13.4f);
            }
            else
            {
                float cx = k * 9.6f, cz = zf - 2.4f; Box(cx - 2.1f, 0, cz - 2.1f, cx + 2.1f, 14.2f, cz + 2.1f, wall, Side.Ring); Box(cx - 2.4f, 14.2f, cz - 2.4f, cx + 2.4f, 14.8f, cz + 2.4f, stone, Side.All); PyramidTop(cx - 2.5f, cz - 2.5f, cx + 2.5f, cz + 2.5f, 14.8f, 4.6f, roof); for (int e = 0; e < 4; e++) { Push(cx, 0, cz, e * 90); Push(0, 0, 2.1f); Clock(0, 12.4f, 1.25f); To = lod & Lod.Near; Window(0, 6.4f, 0.8f, 2.6f, Fac.WinArch, Trim.White, stone); Box(-2.16f, 9.9f, 0, 2.16f, 10.2f, 0.12f, stone, Side.All); To = lod; Pop(); Pop(); }
            }
            Push(0, 0, zf); Door(-1.05f, 0.1f, 1.7f, 2.7f, 0, stone, true, true); Door(1.05f, 0.1f, 1.7f, 2.7f, 0, stone, true, true); Box(-4.4f, 3.25f, 0, 4.4f, 3.5f, 2.2f, M(Tex.Plain, line), Side.All); To = lod & Lod.Near; foreach (int s in stackalloc[] { -1, 1 }) Bar(new(s * 3.8f, 3.5f, 2f), new(s * 3.8f, 5f, 0.05f), 0.05f, 0.05f, DarkSteel); Box(-3.6f, 3.2f, 0.8f, 3.6f, 3.24f, 1.1f, LampGlow, Side.Bottom); Box(-3.3f, 3.62f, 2.02f, 3.3f, 4.2f, 2.1f, M(Tex.Plain, 0x23282B), Side.All); To = lod; Word(word, 0, 3.92f, 0.44f, 2.14f, Trim.Cream); Pop();
            Push(0, 0, zb, 180); Door(-1.05f, 1.0f, 1.7f, 2.5f, 0, stone, false, true); Door(1.05f, 1.0f, 1.7f, 2.5f, 0, stone, false, true); Pop();
        }
        _pools.Add((new(0, 0, 11), 9, 0.45f)); foreach (int s in stackalloc[] { -1, 1 }) Shrubs_(s * 12.5f, zf - 0.1f);
    }
    void Shrubs_(float x, float z) { for (int i = -3; i <= 3; i++) Shrub(x + i * 1.3f, z, R.F(0.4f, 0.55f), R.F(0.5f, 0.8f)); }

    /// <summary>Drop-off lane, short-stay bays, bicycle stands and planting in front of the station house.</summary>
    void Forecourt_(uint line)
    {
        var lod = To; Warped(); Tiles(-hw, 2.5f, hw, hd, Slabs, 0.075f); Tiles(-22, 11.3f, 46.6f, 15.1f, Tarmac, 0.08f); Tiles(19.4f, 8.6f, 46.6f, 11.3f, Tarmac, 0.0795f); Pave(-22, 15.1f, -17, hd, Tarmac, 0.081f); Pave(39.6f, 15.1f, 46, hd, Tarmac, 0.081f); Pave(25.2f, 2.6f, 46.8f, 3.3f, Lawn, 0.09f);
        AccessBays(25.4f, 3.4f, -1); Stalls(25.4f + 3 * BayW, 3.4f, 5, -1, null, true); Route((42.8f, hd), (42.8f, 11.4f), (26.8f, 11.4f)); LaneArrow(-10, 13.2f, 90); LaneArrow(10, 13.2f, 90); LaneArrow(-19.5f, 14.6f, 180, 2f); LaneArrow(42.8f, 14.4f, 0, 2.4f); LaneArrow(26, 12.6f, 90); PPost(24.9f, 10.4f, 90, 2.8f, 0.9f);
        // zebra in front of the doors
        To = lod & Lod.Near; for (int i = 0; i < 7; i++) Flat(-1.75f + i * 0.55f - 0.15f, 11.4f, -1.75f + i * 0.55f + 0.15f, 15f, 0.09f, PaintW); To = lod; Bollards(-14, -4, 11f, 2f); Bollards(4, 16, 11f, 2f);
        BikeShelter(-29, 6.2f, 0, 13); if (Var != 1) BikeShelter(-42.6f, 6.2f, 0, 7.4f); for (int i = 0; i < 4; i++) { float x = -45 + i * 6.6f; Isle(x - 1.5f, 11.3f, x + 1.5f, 13.4f, Bark, 0.9f); IslePlants(x - 1.3f, x + 1.3f, 12.3f, 0.9f); Tree(x, 12.3f, 5.5f, 8); if (i < 3) Bench(x + 3.3f, 12f, 0); }
        LampPost(-24, 14.8f, 4.4f); LampPost(-37, 14.8f, 4.4f); LampPost(-14, 15.5f, 4.4f); LampPost(8, 15.5f, 4.4f); LampPost(17.5f, 11, 4.4f); foreach (float x in stackalloc[] { -37f, -24f, -14f, 8f, 17.5f }) _pools.Add((new(x, 0, 14), 8.5f, 0.35f)); YardLamp(24.7f, 3.4f, 0, 6, 1); YardLamp(46.6f, 7.5f, 180, 6, 1); Hedge(24.5f, 15.6f, 38.8f, 15.6f, 0.5f, 0.7f); for (int i = 0; i < 3; i++) Tree(27 + i * 5, 15.4f, 4.5f, 6); Flags(-15.5f, 10.4f, 2);
        Prop(14, 10.4f, 0, () => { BoxC(0, 0, 0, 1.5f, 2.3f, 0.25f, DarkSteel); for (int q = 0; q < 2; q++) { Push(0, 0, 0, q * 180); Board(-0.62f, 0.7f, 0.62f, 2.1f, 0.135f, 0xAFC4CF); Pop(); } }); To = lod;
    }

    // ------------------------------------------------------------ monorail station

    /// <summary>Height of the monorail station roof across the lot (z), always at least 12.3 m.</summary>
    float MonoRoof(float z) { float t = (z + 3) / 8.8f; return Var switch { 0 => 12.35f + 2.6f * (1 - t * t), 1 => 12.4f + 2.0f * MathF.Pow(MathF.Abs(t), 1.4f), _ => 12.4f + 1.3f * (1 + MathF.Sin(t * 2.4f + 0.5f)) }; }

    void MonorailStation()
    {
        // beams run along x at z = -5.3 and -0.7 (tops at 7.5); z -6.6..0.6 and y 5.8..12 stay free
        const float yp = 7.6f, zb0 = -11.5f, zb1 = -6.6f, zf0 = 0.6f, zf1 = 5.3f, L = 30.4f; var lod = To; uint line = LineCols[Var]; var col = M(Tex.Plain, line); var pale = M(Tex.Panel, 0xCED1D0); var con = M(Tex.Concrete, 0xB9B6AC); Base(M(Tex.Concrete, 0x8D8A83), 0x86827A); Tiles(-hw, -hd, hw, hd, Slabs, 0.075f); Pave(-hw + 0.5f, -6.4f, hw - 0.5f, 0.4f, Pebbles, 0.085f); Rigid(0, 0);
        var floor = M(Tex.Paver, 0xA6A299); Platform(-L, L, zf0, zf1, yp - 0.5f, yp, -1, floor); Platform(-L, 15, zb0, zb1, yp - 0.5f, yp, 1, floor); Platform(15, L, -9.5f, zb1, yp - 0.5f, yp, 1, floor);
        Box(-L - 0.05f, yp - 0.75f, zf1, L + 0.05f, yp + 0.06f, zf1 + 0.18f, col, Side.All); Box(-L - 0.05f, yp - 0.75f, zb0 - 0.18f, 15, yp + 0.06f, zb0, col, Side.All);

        // portal frames: round columns, brackets, roof ribs
        const int nf = 7, seg = 10; const float z0 = -11.8f, z1 = 5.8f; float zAt(int i) => Mathf.Lerp(z0, z1, (float)i / seg);
        for (int i = 0; i < nf; i++)
        {
            float x = -27 + i * 9; To = lod & Lod.Far; BoxC(x, 0, 3.2f, 0.9f, yp - 0.5f, 0.9f, con, Side.Ring); BoxC(x, 0, -9f, 0.9f, yp - 0.5f, 0.9f, con, Side.Ring); BoxC(x, yp, zf1 - 0.2f, 0.3f, MonoRoof(zf1) - yp, 0.3f, White, Side.Ring); BoxC(x, 0, z0 + 0.1f, 0.3f, MonoRoof(z0), 0.3f, White, Side.Ring); To = lod & Lod.Near;
            foreach (float z in stackalloc[] { 3.2f, -9f }) { Cyl(x, z, 0, yp - 1.1f, 0.48f, 0.42f, 14, con, false); Cyl(x, z, yp - 1.1f, yp - 0.5f, 0.42f, 1.15f, 14, con, false); Box(x - 0.35f, yp - 0.95f, z - 2.2f, x + 0.35f, yp - 0.5f, z + 2f, con, Side.All); }
            Cyl(x, zf1 - 0.2f, yp, MonoRoof(zf1) - 0.1f, 0.12f, 0.12f, 8, White, false); Cyl(x, z0 + 0.1f, 0, MonoRoof(z0) - 0.1f, 0.15f, 0.12f, 8, White, false); for (int s = 0; s < seg; s++) Bar(new(x, MonoRoof(zAt(s)) + 0.02f, zAt(s)), new(x, MonoRoof(zAt(s + 1)) + 0.02f, zAt(s + 1)), 0.18f, 0.18f, White);
        }
        // light roof: membrane with a glazed band along the middle
        To = lod; const float rx = 31.2f; var skin = M(Tex.Membrane, 0xD6D8D6); var under = M(Tex.Plain, 0xD0D3D2).Lit(0.45f); var glass = Glass.Facade(Fac.OfficeGlass, Trim.SpandrelWhite); glass.Bay = 3; glass.Floor = 1.8f;
        for (int s = 0; s < seg; s++)
        {
            float a = zAt(s), b = zAt(s + 1), ya = MonoRoof(a) + 0.12f, yb = MonoRoof(b) + 0.12f; bool g = s is 4 or 5 or 6 == (Var != 1) && s is >= 4 and <= 6 || Var == 1 && s is 2 or 7; var top = g ? glass : skin; Vector3 A = new(-rx, yb + 0.1f, b), B = new(rx, yb + 0.1f, b), C = new(rx, ya + 0.1f, a), D = new(-rx, ya + 0.1f, a);
            if (g) Quad(A, B, C, D, top, new(0, 0), new(20, 1), 0); else Quad(A, B, C, D, top); if (g) Quad(new(rx, yb, b), new(-rx, yb, b), new(-rx, ya, a), new(rx, ya, a), top, new(0, 0), new(20, 1), 0); else Quad(new(rx, yb, b), new(-rx, yb, b), new(-rx, ya, a), new(rx, ya, a), under, 0.85f, 0.85f);
            foreach (int e in stackalloc[] { -1, 1 }) { float x = e * rx; Vector3 p = new(x, ya - 0.12f, a), q = new(x, yb - 0.12f, b), r = new(x, yb + 0.2f, b), t = new(x, ya + 0.2f, a); if (e < 0) Quad(p, q, r, t, col); else Quad(q, p, t, r, col); }
        }
        Box(-rx, MonoRoof(z1) - 0.02f, z1, rx, MonoRoof(z1) + 0.28f, z1 + 0.12f, col, Side.All); Box(-rx, MonoRoof(z0) - 0.02f, z0 - 0.12f, rx, MonoRoof(z0) + 0.28f, z0, col, Side.All); Top = 15.3f;

        // platforms: glass edge on the street side, benches, signs, lights
        To = lod & Lod.Near; var pane = M(Tex.Plain, 0x9DB4B6); void Screen(float a, float b, float z) { Box(a, yp + 0.08f, z - 0.02f, b, yp + 1.15f, z + 0.02f, pane, Side.Front | Side.Back); Box(a, yp + 1.15f, z - 0.05f, b, yp + 1.21f, z + 0.05f, Steel, Side.All); for (float x = a; x <= b + 0.01f; x += (b - a) / MathF.Max(1, MathF.Round((b - a) / 2.2f))) BoxC(x, yp, z, 0.06f, 1.2f, 0.09f, Steel, Side.Ring); }
        Screen(-L, 13.7f, zf1 - 0.06f); Screen(16.6f, L, zf1 - 0.06f); Screen(-L, 15, zb0 + 0.06f); Screen(15, L, -9.44f); Push(0, yp - Ground, 0); for (int i = 0; i < 6; i++) { float x = -24.5f + i * 9; if (i != 4) Bench(x, zf1 - 0.75f, 180); if (x < 14) Bench(x, zb0 + 0.75f, 0); if (i % 2 == 0) { Bin(x + 1.8f, zf1 - 0.6f, 0x3A4044); if (x < 10) Bin(x + 1.8f, zb0 + 0.7f, 0x3A4044); } } PayMachine(10.4f, zf1 - 0.7f, 180); Pop();
        for (int i = 0; i < 3; i++) { PlatformSign(-22 + i * 17, yp + 2.7f, 3.6f, 90, 1, line, false); PlatformSign(-22 + i * 17, yp + 2.7f, -9f, 90, 2, line, false); } for (int i = 0; i < nf - 1; i++) { float x = -22.5f + i * 9; foreach (float z in stackalloc[] { 2.9f, -8.9f }) { float y = MonoRoof(z) - 0.12f; Box(x - 2.6f, y, z - 0.08f, x + 2.6f, y + 0.07f, z + 0.08f, LampCold, Side.All); } }
        To = lod; for (int i = 0; i < nf - 1; i++) { float x = -22.5f + i * 9; _pools.Add((new(x, yp, 2.9f), 7, 0.32f)); _pools.Add((new(x, yp, -8.9f), 7, 0.32f)); _pools.Add((new(x, 0, -9f), 7, 0.3f)); }

        // ticket hall under the street platform, pushed forward a little
        var fp = Rect(-15, 1.4f, 10.4f, 8.2f); Walls(fp, 0, 4.3f, pale.Facade(Fac.Lobby, Trim.DarkGrey), 3.2f, 1); Box(-15.4f, 4.3f, 1, 10.8f, 4.75f, 9.4f, col, Side.All, Roofing); To = lod & Lod.Near; for (int i = 0; i < 5; i++) BoxC(-12.4f + i * 5, 4.26f, 8.8f, 1.6f, 0.05f, 0.2f, LampCold, Side.All); Push(0, 0, 8.2f); Door(-3.2f, 0.08f, 1.9f, 2.6f, 0, Steel, false, true); Door(-1.2f, 0.08f, 1.9f, 2.6f, 0, Steel, false, true); Pop(); To = lod;
        Box(-11.6f, 4.75f, 8.7f, 7, 6.5f, 8.95f, M(Tex.Plain, 0x2B3034), Side.All); Push(0, 0, 8.96f); Word("MONORAIL", -2.3f, 5.62f, 1.15f, 0.03f, Trim.White); Pop(); To = lod & Lod.Near; foreach (float x in stackalloc[] { -11f, -2.3f, 6.4f }) Bar(new(x, 4.75f, 7.6f), new(x, 6.3f, 8.7f), 0.08f, 0.08f, Steel); To = lod; _pools.Add((new(-2.2f, 0, 10), 9, 0.45f)); _pools.Add((new(-12, 0, 10), 7, 0.35f));

        // street side: landing, stairs, escalator, lift. Back: stairs at the end of the platform, lift
        Box(11, yp - 0.35f, zf1, 16.6f, yp, 9.1f, con, Side.All); To = lod & Lod.Near; Screen2(13.6f, 16.6f, 9.05f, yp); To = lod; Flight(16.6f, 29.8f, 5.75f, 7.45f, yp, 0.07f, con); Flight(16.6f, 29.8f, 7.8f, 8.9f, yp, 0.07f, con, true); To = lod & Lod.Near; BoxC(23.2f, 0, 7.2f, 0.5f, 3.4f, 2.6f, con, Side.Ring); BoxC(16f, 0, 8.6f, 0.45f, yp - 0.35f, 0.45f, con, Side.Ring); To = lod; LiftShaft(12.3f, 7.8f, 0, 11.2f, 2.3f, 2.3f, line, 0, 0.08f); To = lod & Lod.Near; Push(12.3f, 0, 7.8f, 90); Box(-0.72f, yp, 1.15f, 0.72f, yp + 2.4f, 1.22f, Steel, Side.NoBottom); Pop(); To = lod;
        Flight(15, 28.4f, -11.45f, -9.75f, yp, 0.07f, con); To = lod & Lod.Near; BoxC(21.6f, 0, -10.6f, 0.5f, 3.4f, 1.4f, con, Side.Ring); To = lod; LiftShaft(12.8f, -10.2f, 0, 11.2f, 2.2f, 2.2f, line, -90, 0.08f, yp);

        // street level: bicycles below the back platform, planting, seats
        Warped(); BikeShelter(-20, -9.4f, 180, 11); BikeRack(4, -9, 0, 9); Bench(-7, -8.6f, 0); Bench(-3.6f, -8.6f, 0); Bollards(-hw + 2, hw - 2, hd - 0.5f, 2.4f); for (int s = -1; s <= 1; s += 2) for (int i = 0; i < 2; i++) { float x = s * (20.5f + i * 6.6f); if (s > 0) { Planter(x, 10.7f, 3.2f, 0.9f); continue; } Isle(x - 1.6f, 7.4f, x + 1.6f, 9.8f, Bark, 0.9f); IslePlants(x - 1.4f, x + 1.4f, 8.6f, 0.9f); Tree(x, 8.6f, 4.5f, 6); }
        LampPost(-17, 10.6f, 4.2f); LampPost(14.4f, 10.8f, 4.2f); _pools.Add((new(-17, 0, 10.6f), 8, 0.35f)); _pools.Add((new(20, 0, 9), 9, 0.35f)); Prop(-17.4f, 7.8f, 0, () => { BoxC(0, 0, 0, 1.4f, 2.2f, 0.25f, DarkSteel); for (int q = 0; q < 2; q++) { Push(0, 0, 0, q * 180); Board(-0.6f, 0.7f, 0.6f, 2f, 0.135f, 0xAFC4CF); Pop(); } }); To = lod; Shine();
    }
    /// <summary>Glass guard along x at height y.</summary>
    void Screen2(float a, float b, float z, float y) { Box(a, y + 0.08f, z - 0.02f, b, y + 1.1f, z + 0.02f, M(Tex.Plain, 0x9DB4B6), Side.Front | Side.Back); Box(a, y + 1.1f, z - 0.05f, b, y + 1.16f, z + 0.05f, Steel, Side.All); }

    // ------------------------------------------------------------ streetcar depot

    /// <summary>Two embedded rails that swing from xa at z0 to xb at z1.</summary>
    void Rails(float xa, float z0, float xb, float z1, int seg)
    {
        var s = To; To &= Lod.Near; var steel = M(Tex.Plain, 0xA9ADAE); var groove = M(Tex.Plain, 0x2A2C2E); const float g = 0.7175f;
        Vector2 C(float t) => new(Mathf.Lerp(xa, xb, t * t * (3 - 2 * t)), Mathf.Lerp(z0, z1, t)); Vector2 N(float t) { var d = new Vector2((xb - xa) * 6 * t * (1 - t), z1 - z0).Normalized(); return new(d.Y, -d.X); }
        for (int k = -1; k <= 1; k += 2) for (int q = 0; q < 2; q++)
            {
                float a = k * g + (q == 0 ? 0 : -k * 0.075f), w = q == 0 ? 0.04f : 0.035f, y = q == 0 ? 0.096f : 0.094f;
                for (int i = 0; i < seg; i++) { float t0 = (float)i / seg, t1 = (i + 1f) / seg; Vector2 p = C(t0), r = C(t1), n0 = N(t0), n1 = N(t1); Vector3 V(Vector2 c, Vector2 n, float o) { var v = c + n * o; return new(v.X, y, v.Y); } Quad(V(r, n1, a - w), V(r, n1, a + w), V(p, n0, a + w), V(p, n0, a - w), q == 0 ? steel : groove); }
            }
        To = s;
    }
    /// <summary>A streetcar at rest, simple scenery for the yard. Nose towards local +z.</summary>
    void ParkedTram(float x, float z, float yaw, uint col) => Prop(x, z, yaw, () =>
    {
        var white = M(Tex.Plain, 0xD6D7D3); var paint = M(Tex.Plain, col); var glass = Glass.Facade(Fac.WinDark, Trim.Black);
        for (int i = 0; i < 2; i++)
        {
            float c = 4.6f - i * 9.2f, a = c - 4.3f, b = c + 4.3f; Box(-1.25f, 0.25f, a, 1.25f, 1.05f, b, paint, Side.Ring); glass.Bay = 1.43f; glass.Floor = 1.35f; Quad(new(1.24f, 1.05f, b), new(1.24f, 1.05f, a), new(1.24f, 2.4f, a), new(1.24f, 2.4f, b), glass, new(0, 0), new(6, 1), 0); Quad(new(-1.24f, 1.05f, a), new(-1.24f, 1.05f, b), new(-1.24f, 2.4f, b), new(-1.24f, 2.4f, a), glass, new(0, 0), new(6, 1), 0);
            Box(-1.25f, 2.4f, a, 1.25f, 2.95f, b, white, Side.Ring); Quad(new(-1.25f, 2.95f, b), new(1.25f, 2.95f, b), new(1.0f, 3.2f, b - 0.4f), new(-1.0f, 3.2f, b - 0.4f), white); Quad(new(1.25f, 2.95f, b), new(1.25f, 2.95f, a), new(1f, 3.2f, a), new(1f, 3.2f, b - 0.4f), white); Quad(new(-1.25f, 2.95f, a), new(-1.25f, 2.95f, b), new(-1f, 3.2f, b - 0.4f), new(-1f, 3.2f, a), white); Flat(-1f, a, 1f, b - 0.4f, 3.2f, white.Mul(0.9f)); BoxC(0, 3.2f, c - 1.5f, 1.5f, 0.28f, 2.4f, Steel);
        }
        Box(-1.05f, 0.3f, -0.35f, 1.05f, 2.85f, 0.35f, Black, Side.Left | Side.Right | Side.Top); Push(0, 0, 8.9f); Box(-1.2f, 1.05f, -0.05f, 1.2f, 2.4f, 0.03f, Black, Side.Front); foreach (int s in stackalloc[] { -1, 1 }) Box(s * 0.8f - 0.18f, 0.72f, 0, s * 0.8f + 0.18f, 0.84f, 0.03f, White, Side.Front); Pop(); Bar(new(0, 3.3f, -4), new(0, 4.4f, -5), 0.06f, 0.06f, DarkSteel); Bar(new(0, 4.4f, -5), new(0, 5.5f, -3.9f), 0.06f, 0.06f, DarkSteel); BoxC(0, 5.5f, -3.9f, 1.5f, 0.05f, 0.2f, DarkSteel, Side.All);
    });

    void TramDepot()
    {
        float k = Var == 1 ? -1 : 1; uint line = Var switch { 0 => 0x2F7C7Au, 1 => 0x8E2F27u, _ => 0x2B4F86u }; int n = Var == 2 ? 4 : 5; const float gap = 5.2f, zb = -22.6f, zf = 0.6f, h = 7.6f, wire = 5.6f; float bw = n * gap + 1.2f, cx = k * (hw - 1.4f - bw / 2), bx0 = cx - bw / 2, bx1 = cx + bw / 2; var lod = To; Base(M(Tex.Concrete, 0x86837B), 0x7E7A70); float T(int i) => cx + (i - (n - 1) / 2f) * gap;
        var brick = M(Tex.Brick, Var == 1 ? 0x83574Au : 0x9C7A62u); var clad = M(Tex.MetalRib, 0xB9BEBE, true); var wall = Var == 0 ? clad : brick; var stone = M(Tex.Ashlar, 0xB9AF9A); var accent = M(Tex.Plain, line); var deck = M(Tex.Concrete, 0x7C7972);
        Tiles(MathF.Min(bx0 - 0.8f, bx1 + 0.8f), zf, MathF.Max(bx0 - 0.8f, bx1 + 0.8f), hd, deck, 0.077f); float wx0 = k > 0 ? -hw + 1.4f : bx1 + 1.2f, wx1 = k > 0 ? bx0 - 1.2f : hw - 1.4f; Tiles(k > 0 ? -hw + 0.6f : bx1 + 0.8f, -4, k > 0 ? bx0 - 0.8f : hw - 0.6f, hd - 2.2f, Tarmac, 0.0765f);

        // the barn: one door per track, gable, monitor or saw-tooth roof
        Rigid(cx, -11); var fp = Rect(bx0, zb, bx1, zf); Walls(fp, 0, h, wall); To = lod & Lod.Near; for (int s = 0; s < 2; s++) { Push(OnWall(s == 0 ? new(bx1, 0, zf) : new(bx0, 0, zb), s == 0 ? new(bx1, 0, zb) : new(bx0, 0, zf))); for (int i = 0; i < 5; i++) { float x = 2.4f + i * 4.6f; Pane(x - 1.5f, 2.6f, x + 1.5f, 5.6f, 0.04f, Fac.IndustrialPanes, Trim.DarkGrey); Box(x - 1.65f, 2.42f, 0, x + 1.65f, 2.6f, 0.14f, stone, Side.All); } Pop(); } To = lod;
        var roof = M(Tex.SeamRoof, Var == 1 ? 0x5E6468u : 0x8A9094u); float yt = h;
        if (Var == 2) SawRoof(bx0, bx1, zb, zf, h, 4, 2.3f, roof, wall);
        else { GableRoof(bx0, bx1, zb, zf, h, 0.26f, false, roof, DarkSteel, wall, 0.4f, 0.35f); float ry = h + bw / 2 * 0.26f; Box(cx - 1.7f, ry - 0.7f, zb + 2.5f, cx + 1.7f, ry + 0.95f, zf - 2.5f, M(Tex.Plain, 0x6E7476).Facade(Fac.IndustrialPanes, Trim.Grey), Side.Ring); var mm = M(Tex.Plain, 0x6E7476).Facade(Fac.IndustrialPanes, Trim.DarkGrey); foreach (int s in stackalloc[] { -1, 1 }) { Vector3 a = s > 0 ? new(cx + 1.72f, ry - 0.5f, zf - 2.5f) : new(cx - 1.72f, ry - 0.5f, zb + 2.5f), b = s > 0 ? new(cx + 1.72f, ry - 0.5f, zb + 2.5f) : new(cx - 1.72f, ry - 0.5f, zf - 2.5f); Wall(a, b, ry + 0.9f, mm, 2.2f, 1); } Box(cx - 2.1f, ry + 0.95f, zb + 2.1f, cx + 2.1f, ry + 1.15f, zf - 2.1f, roof, Side.All); yt = ry + 1.2f; }
        Push(0, 0, zf);
        for (int i = 0; i < n; i++)
        {
            float x = T(i); bool open = i == n - 1 || i == 0 && Var != 1 || i == 2; if (open) { Box(x - 1.95f, 0.08f, 0.02f, x + 1.95f, 5.9f, 0.03f, M(Tex.Concrete, 0x3A3B3C).Lit(0.7f), Side.Front); To = lod & Lod.Near; Box(x - 1.95f, 5.2f, 0, x + 1.95f, 5.9f, 0.16f, M(Tex.Siding, line), Side.Front | Side.Bottom); for (int q = 0; q < 2; q++) BoxC(x, 4.4f - q * 0.7f, 0.04f, 1.6f - q * 0.5f, 0.09f, 0.02f, LampCold, Side.Front); To = lod; } else RollDoor(x - 1.95f, x + 1.95f, 0.08f, 5.8f, line, 0.04f);
            To = lod & Lod.Near; foreach (int s in stackalloc[] { -1, 1 }) Box(x + s * 2.32f - 0.27f, 0, 0, x + s * 2.32f + 0.27f, h - 0.6f, 0.22f, Var == 0 ? Steel : brick.Mul(0.9f), Side.NoBottom); Digits(i + 1, x + 0.28f, 6.5f, 0.85f, 0.06f); BoxC(x - 1.3f, 6.35f, 0.18f, 0.5f, 0.2f, 0.3f, LampCold, Side.All); To = lod; _pools.Add((X * new Vector3(x, 0, 2), 6.5f, 0.45f));
        }
        To = lod & Lod.Near; Box(bx0 - 0.06f, h - 0.55f, 0, bx1 + 0.06f, h - 0.2f, 0.16f, Var == 0 ? accent : stone, Side.All); To = lod; float sy = Var == 2 ? h + 1.0f : h + 0.95f; if (Var == 2) Box(cx - 6.4f, h - 0.1f, -0.3f, cx + 6.4f, h + 2.1f, 0.05f, brick, Side.All); Word("TRAM DEPOT", cx, sy, Var == 2 ? 1.15f : 0.95f, 0.09f, Var == 0 ? Trim.Navy : Trim.Cream); if (Var == 1) Clock(cx, h + 2.35f, 0.6f, 0.02f); Pop(); Top = MathF.Max(Top, yt); Warped();

        // workshop wing: big glazed doors, saw-tooth roof, offices upstairs
        float wf = -5.4f, wm = (wx0 + wx1) / 2; Rigid(wm, -14); Walls(Rect(wx0, zb, wx1, wf), 0, 6.2f, Var == 0 ? M(Tex.Panel, 0x7E888C) : brick); if (Var == 2) FlatRoof(Rect(wx0, zb, wx1, wf), 6.2f, 0.7f, Roofing, brick, stone); else SawRoof(wx0, wx1, zb, wf, 6.2f, 3, 1.9f, roof, Var == 0 ? M(Tex.Panel, 0x7E888C) : brick); Push(0, 0, wf); float ww = wx1 - wx0; RollDoor(wx0 + 1f, wx0 + 5f, 0.08f, 4.4f, 0x8A9094); Pane(wx0 + 6f, 0.9f, wx1 - 2.6f, 3f, 0.04f, Fac.WinShop, Trim.DarkGrey, Math.Max(1, (int)(ww / 4))); Pane(wx0 + 6f, 3.9f, wx1 - 0.8f, 5.4f, 0.04f, Fac.WinCasement, Trim.DarkGrey, Math.Max(1, (int)(ww / 3))); Door(wx1 - 1.5f, 0.08f, 1f, 2.2f, line, DarkSteel); To = lod & Lod.Near; Box(wx0, 3.3f, 0, wx1, 3.6f, 0.12f, Var == 0 ? accent : stone, Side.All); To = lod; Pop(); if (Var == 2) { AcUnit(wm - 2, 6.2f, -12, 2.2f, 1.2f, 1.5f); Skylight(wm + 2.5f, 6.2f, -11); Skylight(wm + 2.5f, 6.2f, -16); } Warped();

        // yard: tracks gather to two gates; wires above them hang from span wires between masts
        int[] gate = n == 5 ? new[] { 1, 1, 3, 3, 3 } : new[] { 0, 0, 3, 3 }; if (n == 4) { gate[1] = 1; gate[0] = 1; gate[2] = 2; gate[3] = 2; }
        for (int i = 0; i < n; i++) { float a = T(i), b = T(gate[i]); Rails(a, zf - 0.3f, a, 4, 1); Rails(a, 4, b, 21, MathF.Abs(a - b) < 0.1f ? 1 : 14); if (gate[i] == i) Rails(a, 21, a, hd, 1); To = lod & Lod.Near; int sg = MathF.Abs(a - b) < 0.1f ? 1 : 10; for (int q = 0; q < sg; q++) { float t0 = (float)q / sg, t1 = (q + 1f) / sg; float S(float t) => Mathf.Lerp(a, b, t * t * (3 - 2 * t)); Bar(new(S(t0), wire, Mathf.Lerp(4, 21, t0)), new(S(t1), wire, Mathf.Lerp(4, 21, t1)), 0.035f, 0.035f, Black); } Bar(new(a, wire, zf), new(a, wire, 4), 0.035f, 0.035f, Black); if (gate[i] == i) Bar(new(a, wire, 21), new(a, wire, hd), 0.035f, 0.035f, Black); To = lod; }
        foreach (float z in stackalloc[] { 4.2f, 12.5f, 20.8f }) { To = lod & Lod.Near; Bar(new(bx0 - 0.5f, wire + 0.75f, z), new(bx1 + 0.5f, wire + 0.75f, z), 0.03f, 0.03f, Black); for (int i = 0; i < n; i++) { float t = (z - 4) / 17, x = Mathf.Lerp(T(i), T(gate[i]), Math.Clamp(t * t * (3 - 2 * t), 0, 1)); Bar(new(x, wire, z), new(x, wire + 0.75f, z), 0.03f, 0.03f, Black); } To = lod; foreach (int s in stackalloc[] { -1, 1 }) { float x = s < 0 ? bx0 - 0.5f : bx1 + 0.5f; if (MathF.Abs(x) > hw - 0.3f) x = MathF.Sign(x) * (hw - 0.3f); Prop(x, z, 0, () => { BoxC(0, 0, 0, 0.55f, 0.35f, 0.55f, Conc); Cyl(0, 0, 0.3f, wire + 1.4f, 0.12f, 0.08f, 8, DarkSteel); BoxC(0, wire + 1.2f, 0, 0.9f, 0.1f, 0.3f, LampCold, Side.All); }); _pools.Add((new(x, 0, z), 9, 0.4f)); } }
        ParkedTram(T(n - 1), -3.5f + 9, 0, line); if (Var != 1) ParkedTram(T(0), -3.5f, 0, line);

        // staff cars, tools, fence, gate and trees
        float sx0 = k > 0 ? -hw + 1.2f : hw - 1.2f - 4 * BayW; Stalls(sx0, hd - 2.4f - BayL, 4, 1, null, true); float gx = k > 0 ? sx0 + 4 * BayW + 2.9f : sx0 - 2.9f; Route((gx, hd), (gx, hd - 10.6f), (k > 0 ? sx0 + 1.4f : sx0 + 4 * BayW - 1.4f, hd - 10.6f)); Pave(k > 0 ? sx0 + 4 * BayW + 0.4f : sx0 - 5.4f, hd - 2.3f, k > 0 ? sx0 + 4 * BayW + 5.4f : sx0 - 0.4f, hd, Tarmac, 0.078f); Pallets(k > 0 ? wx0 + 8 : wx1 - 8, -2.6f, 3); Bundles(k > 0 ? -hw + 4 : hw - 4, 2.5f, 3); Dumpster(k > 0 ? -hw + 2.4f : hw - 2.4f, 8, 90); var sd = DarkSteel; Prop(k > 0 ? bx0 - 4.4f : bx1 + 4.4f, 4.5f, 0, () => { for (int i = 0; i < 6; i++) { Tube(new(-1 + i * 0.4f, 0.4f, -0.7175f), new(-1 + i * 0.4f, 0.4f, -0.6f), 0.36f, 12, sd); Tube(new(-1 + i * 0.4f, 0.4f, 0.6f), new(-1 + i * 0.4f, 0.4f, 0.7175f), 0.36f, 12, sd); Tube(new(-1 + i * 0.4f, 0.4f, -0.7f), new(-1 + i * 0.4f, 0.4f, 0.7f), 0.07f, 6, Steel); } });
        float ga = MathF.Min(T(gate[0]), T(gate[n - 1])) - 2.6f, gb = MathF.Max(T(gate[0]), T(gate[n - 1])) + 2.6f; const uint fc = 0x4B5054; FenceSteel(-hw + 0.3f, hd - 0.4f, -hw + 0.3f, -hd + 0.3f, 2f, fc, 0.8f); FenceSteel(hw - 0.3f, -hd + 0.3f, hw - 0.3f, hd - 0.4f, 2f, fc, 0.8f); FenceSteel(-hw + 0.3f, -hd + 0.3f, hw - 0.3f, -hd + 0.3f, 2f, fc, 0.8f); if (k > 0) { FenceSteel(sx0 + 4 * BayW + 5.6f, hd - 0.4f, ga, hd - 0.4f, 2f, fc, 0.6f); FenceSteel(gb, hd - 0.4f, hw - 0.3f, hd - 0.4f, 2f, fc, 0.6f); } else { FenceSteel(gb, hd - 0.4f, sx0 - 5.6f, hd - 0.4f, 2f, fc, 0.6f); FenceSteel(-hw + 0.3f, hd - 0.4f, ga, hd - 0.4f, 2f, fc, 0.6f); }
        Hedge(sx0, hd - 1.1f, sx0 + 4 * BayW, hd - 1.1f, 0.7f, 0.9f); for (int i = 0; i < 2; i++) Tree(sx0 + 2.6f + i * 5.2f, hd - 1.3f, 5, 7); YardLamp(k > 0 ? -hw + 1f : hw - 1f, 12.5f, k > 0 ? 0 : 180, 7, 1); To = lod; Shine();
    }
}
