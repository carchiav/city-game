using System;
using Godot;

namespace CityGame;

// Parts shared by the free-standing shops: materials per wealth tier, shop fronts, parking, drive-through lanes, planting along the road.
// Tier 1 is worn and loud, 2 is what you expect, 3 has better materials, planting and light.
sealed partial class Lot
{
    int Tier => S.Wealth;

    /// <summary>Materials of a free-standing shop.</summary>
    struct Dress { public Mat Wall, Feature, Trim, Coping, Base; public bool Flat; }

    static readonly uint[] CheapRender = { 0xD6C8A0, 0xC4CDC0, 0xD0B490, 0xCBC6BA, 0xB9C2C6 }, CheapMetal = { 0xB9B6AC, 0x9FA9A4, 0xC0B294 }, FineStone = { 0xB1A897, 0xA79D8B, 0xBDB5A5 };

    Dress DressUp(int v)
    {
        var s = new Dress(); v &= 3;
        if (Tier == 1)
        {
            s.Wall = v switch { 0 => M(Tex.Plaster, R.Pick(CheapRender), true), 1 => M(Tex.MetalRib, R.Pick(CheapMetal), true), 2 => M(Tex.Brick, 0xB59A84, true), _ => M(Tex.Plaster, R.Pick(CheapRender), true) };
            s.Feature = Fill(Hue.Board); s.Trim = Fill(Hue.Accent); s.Coping = M(Tex.Plain, 0xA9A69D); s.Base = M(Tex.Plaster, 0x8A857A);
        }
        else if (Tier == 2)
        {
            s.Wall = v switch { 0 => M(Tex.Brick, R.Pick(PaleBricks), true), 1 => M(Tex.Plaster, R.Pick(Renders), true), 2 => M(Tex.Brick, R.Pick(DarkBricks), true), _ => M(Tex.Panel, 0xBFC1BC) };
            s.Feature = v switch { 0 => M(Tex.Ashlar, 0xA79D8B), 1 => M(Tex.Plank, 0x8B6240, true), 2 => M(Tex.Plaster, 0xCDC4B2), _ => M(Tex.Plank, 0x7E5E42, true) }; s.Trim = DarkSteel; s.Coping = M(Tex.Plain, 0x4A4C4F); s.Base = M(Tex.Ashlar, 0x9C9384);
        }
        else
        {
            s.Wall = v switch { 0 => M(Tex.Ashlar, R.Pick(FineStone)), 1 => M(Tex.Panel, 0x3E4345), 2 => M(Tex.Brick, 0x5E5550), _ => M(Tex.Plaster, 0xCFCABF) };
            s.Feature = v switch { 0 => M(Tex.Panel, 0x33383A), 1 => M(Tex.Plank, 0x8A6444), 2 => M(Tex.Ashlar, 0xB1A897), _ => M(Tex.Plank, 0x6E5038) }; s.Trim = M(Tex.Plain, 0x2C2F31); s.Coping = M(Tex.Plain, 0x2C2F31); s.Base = M(Tex.Ashlar, 0x8C8678);
        }
        return s;
    }

    // ------------------------------------------------------------ building shells

    /// <summary>One-storey box: walls with a base course, parapet, flat roof with plant, a back door. h is the roof level.</summary>
    void Shell(float x0, float z0, float x1, float z1, float h, float par, in Dress s, int plant = -1, bool back = true)
    {
        var p = Rect(x0, z0, x1, z1); Walls(p, 0, h, s.Wall); FlatRoof(p, h, par, Tier == 1 ? Roofing : RoofLight, s.Wall, s.Coping); var lod = To; To = lod & Lod.Near; Band(p, 0, Tier == 3 ? 0.35f : 0.6f, 0.05f, s.Base, 0, false); To = lod; RoofPlant(x0, z0, x1, z1, h, plant);
        if (!back) return; Push((x0 + x1) / 2, 0, z0, 180); Door((x1 - x0) * 0.3f, 0.1f, 1f, 2.1f, 0x5C6466, DarkSteel); To = lod & Lod.Near; for (int k = -1; k <= 1; k += 2) BoxC(k * (x1 - x0) * 0.46f, 0.1f, 0.07f, 0.12f, h - 0.1f, 0.12f, Steel, Side.Front | Side.Left | Side.Right); BoxC((x1 - x0) * 0.12f, 1.0f, 0.14f, 0.7f, 1.1f, 0.26f, Steel); To = lod; Pop();
    }

    /// <summary>Rooftop units in tidy rows, vents, a hatch.</summary>
    void RoofPlant(float x0, float z0, float x1, float z1, float y, int count = -1)
    {
        float w = x1 - x0, d = z1 - z0; int n = count >= 0 ? count : Math.Clamp((int)(w * d / 110f) + 1, 1, 9), cols = Math.Max(1, (int)MathF.Ceiling(n / (d > 14 ? 2f : 1f)));
        for (int i = 0; i < n; i++) { float x = x0 + w * (i % cols + 0.5f) / cols + R.F(-0.4f, 0.4f), z = d > 14 ? z0 + d * (i / cols == 0 ? 0.32f : 0.66f) : z0 + d * 0.45f; AcUnit(x, y, z, R.F(1.8f, 2.6f), R.F(1f, 1.3f), R.F(1.3f, 1.7f)); }
        for (int i = 0; i < 1 + n / 2; i++) Vent(x0 + 1.2f + R.F() * (w - 2.4f), y, z0 + 1f + R.F() * 1.5f, R.F(0.6f, 1.1f));
    }

    /// <summary>Glass between piers with an entrance. Wall frame; the wall behind is already there. doors: 0 none, 1 left, 2 right, 3 middle.</summary>
    void ShopGlass(float x0, float x1, float y1, int doors, Mat sill, float y0 = 0.5f)
    {
        if (x1 - x0 < 1) return; var s = To; To = s & Lod.Far; if (To != 0) { var m = Glass.Facade(Fac.WinShop, Trim.DarkGrey); int c = Math.Max(1, (int)((x1 - x0) / 2.6f)); m.Bay = (x1 - x0) / c; m.Floor = y1 - y0; Quad(new(x0, y0, 0.04f), new(x1, y0, 0.04f), new(x1, y1, 0.04f), new(x0, y1, 0.04f), m, new(0, 0), new(c, 1), 0); }
        To = s & Lod.Near; float dw = MathF.Min(1.9f, x1 - x0), d0 = doors switch { 0 => x1 + 9, 1 => x0 + 0.25f, 2 => x1 - dw - 0.25f, _ => (x0 + x1 - dw) / 2 };
        if (doors > 0) { Pane(d0, 0.1f, d0 + dw, 2.35f, 0.05f, Fac.WinDoor, Trim.DarkGrey); Pane(d0, 2.42f, d0 + dw, y1, 0.05f, Fac.WinShop, Trim.DarkGrey); Box(d0 - 0.08f, 0.1f, 0, d0, y1, 0.1f, DarkSteel, Side.Front | Side.Left | Side.Right); Box(d0 + dw, 0.1f, 0, d0 + dw + 0.08f, y1, 0.1f, DarkSteel, Side.Front | Side.Left | Side.Right); Box(d0, 2.35f, 0, d0 + dw, 2.42f, 0.09f, DarkSteel, Side.Front | Side.Bottom); }
        void Part(float a, float b) { if (b - a < 0.5f) return; Pane(a, y0, b, y1, 0.05f, Fac.WinShop, Trim.DarkGrey, Math.Max(1, (int)MathF.Round((b - a) / 1.9f))); if (y0 < 2.2f) Box(a, 0, 0, b, y0, 0.09f, sill, Side.Front | Side.Top); }
        if (doors == 0) Part(x0, x1); else { Part(x0, d0 - 0.1f); Part(d0 + dw + 0.1f, x1); } Box(x0 - 0.06f, y1, 0, x1 + 0.06f, y1 + 0.1f, 0.12f, DarkSteel, Side.Front | Side.Bottom | Side.Top); To = s;
    }

    /// <summary>Flat canopy with a lit underside, in a wall frame.</summary>
    void FlatCanopy(float x0, float x1, float y, float d, Mat m, float th = 0.22f, bool rods = false)
    {
        Box(x0, y, 0, x1, y + th, d, m, Side.All & ~Side.Back); var s = To; To &= Lod.Near; int n = Math.Max(1, (int)((x1 - x0) / 2.4f)); for (int i = 0; i < n; i++) BoxC(x0 + (i + 0.5f) * (x1 - x0) / n, y - 0.03f, d * 0.6f, 0.9f, 0.05f, 0.14f, LampGlow, Side.Bottom | Side.Front);
        if (rods) for (int i = 0; i <= n; i += Math.Max(1, n / 2)) { float x = Math.Clamp(x0 + i * (x1 - x0) / n, x0 + 0.2f, x1 - 0.2f); Bar(new(x, y + th, d * 0.8f), new(x, y + 1.5f, 0), 0.05f, 0.05f, DarkSteel); } To = s;
    }

    /// <summary>Raised entrance block with glass doors and the sign above, in a wall frame. Sticks out by d.</summary>
    void Portal(float cx, float w, float h, float d, Mat m, Mat cap, float signW, Trim letters = Trim.Black, bool loose = false, float glassTop = 3.2f)
    {
        float x0 = cx - w / 2, x1 = cx + w / 2; Box(x0, 0, -1.2f, x1, h, d, m, Side.All & ~Side.Bottom, Roofing); Push(0, 0, d); ShopGlass(x0 + 0.9f, x1 - 0.9f, glassTop, 3, m, 0.1f); float sh = signW / 4, sy = MathF.Max(glassTop + 0.5f + sh / 2, (glassTop + h) / 2 + 0.05f);
        if (loose) BrandLetters(0, cx, sy, signW, 0.02f, m, letters); else BrandSign(0, cx, sy, signW, sh, 0.12f); var s = To; To &= Lod.Near; Box(x0 + 0.5f, glassTop + 0.12f, 0, x1 - 0.5f, glassTop + 0.3f, 1.1f, cap, Side.All & ~Side.Back); BoxC(cx, glassTop + 0.08f, 0.6f, w * 0.5f, 0.05f, 0.15f, LampGlow, Side.Bottom | Side.Front); To = s; Pop();
        To &= Lod.Near; Band(new Vector2[] { new(x0, d), new(x1, d), new(x1, -1.2f), new(x0, -1.2f) }, h - 0.02f, h + 0.12f, 0.08f, cap, 0.3f); To = s; Top = MathF.Max(Top, h + 0.12f);
    }

    /// <summary>Sale posters in the window (tier 1), in a wall frame.</summary>
    void Posters(float x0, float x1, float y) { var s = To; To &= Lod.Near; for (float x = x0 + 0.5f; x < x1 - 1.2f; x += R.F(1.6f, 2.6f)) { float w = R.F(0.7f, 1.1f), h = R.F(0.5f, 0.9f), q = y + R.F(-0.2f, 0.3f); var m = R.I(3) switch { 0 => Fill(Hue.Accent), 1 => Fill(Hue.Board), _ => M(Tex.Plain, R.Pick<uint>(0xF0D43C, 0xE8E4D8, 0xD9402E)) }; Quad(new(x, q, 0.075f), new(x + w, q, 0.075f), new(x + w, q + h, 0.075f), new(x, q + h, 0.075f), m); for (int i = 0; i < 2; i++) Quad(new(x + 0.1f, q + h * (0.25f + i * 0.35f), 0.08f), new(x + w * (0.9f - i * 0.2f), q + h * (0.25f + i * 0.35f), 0.08f), new(x + w * (0.9f - i * 0.2f), q + h * (0.42f + i * 0.35f), 0.08f), new(x + 0.1f, q + h * (0.42f + i * 0.35f), 0.08f), i == 0 ? Black : White); } To = s; }

    /// <summary>Row of small flags on a line between two poles.</summary>
    void Pennants(Vector3 a, Vector3 b, float sag = 0.8f)
    {
        var s = Save(); To &= Lod.Near; _prop = true; float len = (b - a).Length(); int n = Math.Max(2, (int)(len / 0.75f)); var dir = (b - a) / len; Vector3 P(float t) => a + (b - a) * t - Vector3.Up * (sag * 4 * t * (1 - t)); uint[] c = { 0xD9402E, 0xF0D43C, 0x2A66B0, 0xE8E4D8 };
        for (int i = 0; i < n; i++) { var p = P((float)i / n); var q = P((i + 1f) / n); Bar(p, q, 0.02f, 0.02f, Black); var m = M(Tex.Plain, c[i % 4]); Vector3 e = (p + q) / 2, t0 = e - dir * 0.2f, t1 = e + dir * 0.2f, tip = e - Vector3.Up * 0.5f; Tri(t0, tip, t1, m); Tri(t1, tip, t0, m); } Load(s);
    }

    /// <summary>Festoon of warm bulbs.</summary>
    void Bulbs(Vector3 a, Vector3 b, float sag = 0.5f)
    {
        var s = Save(); To &= Lod.Near; _prop = true; float len = (b - a).Length(); int n = Math.Max(2, (int)(len / 1.1f)); Vector3 P(float t) => a + (b - a) * t - Vector3.Up * (sag * 4 * t * (1 - t)); for (int i = 0; i < n; i++) { var p = P((float)i / n); var q = P((i + 1f) / n); Bar(p, q, 0.025f, 0.025f, Black); BoxC(q.X, q.Y - 0.17f, q.Z, 0.12f, 0.15f, 0.12f, LampGlow, Side.All); } Load(s);
    }
    /// <summary>Posts with bulbs strung over a terrace.</summary>
    void BulbTerrace(float x0, float z0, float x1, float z1, float h = 3.4f)
    {
        int n = Math.Max(1, (int)MathF.Round((x1 - x0) / 5f)); for (int i = 0; i <= n; i++) { float x = Mathf.Lerp(x0, x1, (float)i / n); foreach (float z in new[] { z0, z1 }) { float q = z; Prop(x, q, 0, () => BoxC(0, 0, 0, 0.12f, h, 0.12f, Timber, Side.Ring | Side.Top)); } Bulbs(new(x, h, z0), new(x, h, z1), 0.35f); if (i < n) { float x2 = Mathf.Lerp(x0, x1, (i + 1f) / n); Bulbs(new(x, h, z1), new(x2, h, z0), 0.4f); } }
    }

    // ------------------------------------------------------------ the site

    /// <summary>Planted strip along the road with driveways through it. gates: middle of each driveway, from left to right.</summary>
    void Verge(float depth, float gw, params float[] gates)
    {
        float z0 = hd - depth, a = -hw; for (int i = 0; i <= gates.Length; i++) { bool end = i == gates.Length; float b = end ? hw : gates[i] - gw / 2; Plant(a, MathF.Min(b, hw)); if (end) break; Pave(MathF.Max(-hw, b), z0 - 0.4f, MathF.Min(hw, b + gw), hd, Tarmac, 0.076f); a = b + gw; }
        void Plant(float p, float q)
        {
            if (q - p < 0.7f) return; float zm = hd - depth / 2; Pave(p, z0, q, z0 + 0.18f, Conc, 0.14f); if (Tier == 1) { Pave(p, z0 + 0.15f, q, hd, R.Chance(0.5f) ? Pebbles : Earth, 0.078f); for (float x = p + 1; x < q - 0.6f; x += R.F(2.2f, 5f)) Shrub(x, zm + R.F(-0.2f, 0.2f), R.F(0.25f, 0.45f), R.F(0.3f, 0.6f), R.Pick<uint>(0x7B7A46, 0x6B7340, 0x8A8250)); if (q - p > 9) Tree((p + q) / 2, zm, 4, 6); return; }
            if (Tier == 2) { Pave(p, z0 + 0.15f, q, hd, Lawn, 0.078f); if (q - p > 2) Hedge(p + 0.5f, z0 + 0.7f, q - 0.5f, z0 + 0.7f, 0.7f, 0.7f); for (float x = p + 3; x < q - 1.5f; x += 8.5f) Tree(x, hd - depth * 0.35f, 5, 8); return; }
            Pave(p, z0 + 0.15f, q, hd, Bark, 0.078f); if (q - p > 2) Hedge(p + 0.4f, z0 + 0.6f, q - 0.4f, z0 + 0.6f, 0.6f, 0.6f, 0x3F5530); for (float x = p + 0.7f; x < q - 0.4f; x += 1.05f) Shrub(x, hd - 0.65f + R.F(-0.1f, 0.1f), R.F(0.32f, 0.46f), R.F(0.35f, 0.55f), R.Pick<uint>(0x8A7A8C, 0x5A6E34, 0x4C6130, 0x9A8C5A)); for (float x = p + 3; x < q - 1.5f; x += 7f) Tree(x, zm, 6, 9);
        }
    }

    /// <summary>
    /// Car park with rows along x: row, aisle, row, row, aisle, row from the road inwards, as many as fit. The driveway at gate cuts through every row but the last.
    /// Accessible places are next to the building. Records the drives: from the street at gate down to each aisle and along it both ways.
    /// </summary>
    void CarPark(float x0, float z0, float x1, float z1, float gate, float gw = 6.6f, bool lamps = true)
    {
        Pave(x0, z0, x1, z1, Tarmac, 0.072f); float z = z1, d = z1 - z0; if (d < 5.2f || x1 - x0 < 5) return; bool isles = Tier > 1 && x1 - x0 > 19; float a = x0 + 0.4f, b = x1 - 0.4f;
        void Aisle(float za) { Route((gate, hd), (gate, za), (a + 1.3f, za)); Route((gate, hd), (gate, za), (b - 1.3f, za)); }
        if (d < 10.9f) { _open = d < 8.4f; Row(z0 + 0.2f, -1, false, true); if (!_open) Aisle((z0 + 5.2f + z1) / 2); _open = false; return; } // one row at the building, reached straight from the road when there is no room for an aisle
        for (int i = 0; ; i++)
        {
            float left = z - z0; if (left < 5f || i % 2 == 0 && left < 10.9f) break; bool last = left - 5f - (i % 2 == 0 ? 6f : 0) < 5f; Row(z - 5f, i % 2 == 0 ? 1 : -1, i % 2 == 0 || !last, i % 2 == 1 && last); if (i % 2 == 0) Aisle(z - 8f); z -= i % 2 == 0 ? 11f : 5f;
            if (lamps && i % 2 == 0) { for (float x = a + 6; x < b - 3; x += 17) if (MathF.Abs(x - gate) > gw) LampPost(x, z + 11f, Tier == 3 ? 4.6f : 6f, Tier < 3, 0x5A5F62); }
        }
        void Row(float zr, int dir, bool gap, bool ada)
        {
            if (!gap || gate > b || gate < a) { Part(a, b, zr, dir, ada); return; } Part(a, gate - gw / 2, zr, dir, false); Part(gate + gw / 2, b, zr, dir, false);
        }
        void Part(float p, float q, float zr, int dir, bool ada)
        {
            if (q - p < 2.8f) return; if (isles && q - p > 9) { for (int k = 0; k < 2; k++) { float ix = k == 0 ? p : q - 1.5f; Pave(ix, zr, ix + 1.5f, zr + 5, Tier == 3 ? Bark : Lawn, 0.1f); Tree(ix + 0.75f, zr + 2.5f, 4.5f, 7f); if (Tier == 3) { Shrub(ix + 0.75f, zr + 0.8f, 0.4f, 0.5f); Shrub(ix + 0.75f, zr + 4.2f, 0.4f, 0.5f); } } p += 1.5f; q -= 1.5f; }
            if (ada && q - p > 12) { float m = (p + q) / 2; Bays(p, zr, m - 2.7f, zr + 5, false, dir); Bays(m + 2.7f, zr, q, zr + 5, false, dir); Accessible(m, zr, dir); } else Bays(p, zr, q, zr + 5, false, dir);
        }
    }

    /// <summary>Two accessible places with a hatched strip between them.</summary>
    void Accessible(float cx, float z0, int dir)
    {
        Rigid(cx, z0 + 2.5f); for (int k = -1; k <= 1; k += 2) { Bays(cx + (k < 0 ? -2.7f : 0.6f), z0, cx + (k < 0 ? -0.6f : 2.7f), z0 + 5, false, dir); Pave(cx + k * 1.65f - 0.6f, z0 + 1.9f, cx + k * 1.65f + 0.6f, z0 + 3.1f, M(Tex.Plain, 0x2A5F9E), 0.092f); } Warped();
        var s = To; To &= Lod.Near; for (int i = 0; i < 6; i++) { float z = z0 + 0.3f + i * 0.8f; Quad(new(cx - 0.5f, 0.09f, z + 0.12f), new(cx + 0.5f, 0.09f, z + 0.62f), new(cx + 0.5f, 0.09f, z + 0.5f), new(cx - 0.5f, 0.09f, z), White); } To = s;
    }

    /// <summary>Column of bays along z with cars nosing towards dir (+1 right, -1 left).</summary>
    void SideBays(float x0, float z0, float z1, int dir) { if (z1 - z0 > 2.7f) Bays(x0, z0, x0 + 5, z1, true, dir); }

    /// <summary>Painted arrow on a lane, pointing to local +z.</summary>
    void LaneArrow(float x, float z, float yaw) { var s = To; To &= Lod.Near; Push(x, 0.088f, z, yaw); var m = M(Tex.Plain, 0xC9C8C2); Quad(new(-0.12f, 0, 0.4f), new(0.12f, 0, 0.4f), new(0.12f, 0, -1.1f), new(-0.12f, 0, -1.1f), m); Tri(new(0, 0, 1.2f), new(0.42f, 0, 0.35f), new(-0.42f, 0, 0.35f), m); Pop(); To = s; }
    /// <summary>Thin painted line.</summary>
    void LaneLine(float x0, float z0, float x1, float z1, uint col = 0xC9C8C2) { var s = To; To &= Lod.Near; Flat(MathF.Min(x0, x1) - 0.05f, MathF.Min(z0, z1) - 0.05f, MathF.Max(x0, x1) + 0.05f, MathF.Max(z0, z1) + 0.05f, 0.087f, M(Tex.Plain, col)); To = s; }

    /// <summary>
    /// Drive-through lane that comes in at the road, runs along one side, behind the building and back along the other side. side: the window side (+1 right).
    /// bx0..bx1 and bz0..bz1 is the building; lane is 3.6 m wide with a kerb and arrows.
    /// </summary>
    void DriveThrough(float bx0, float bx1, float bz0, float bz1, int side, bool full)
    {
        float lw = 3.6f, gap = 0.7f, o = side > 0 ? bx1 + gap : bx0 - gap - lw, zb = bz0 - gap - lw; var lane = M(Tex.Concrete, 0x8A8780); Pave(o, zb, o + lw, hd, lane, 0.079f); float i0 = full ? bx0 - gap - lw : -hw + 0.6f, i1 = full ? bx1 + gap + lw : hw - 0.6f; Pave(side > 0 ? i0 : o, zb, side > 0 ? o + lw : i1, zb + lw, lane, 0.079f);
        for (float z = bz1 - 2; z > zb + 5; z -= 7) LaneArrow(o + lw / 2, z, 0); LaneArrow(o + lw / 2, hd - 4, 0); LaneArrow((bx0 + bx1) / 2, zb + lw / 2, side > 0 ? 90 : -90); float e = side > 0 ? o + lw : o; LaneLine(e, zb + 1, e, hd - 3, 0xD0A63C);
        MenuBoard((bx0 + bx1) / 2 - side * 2.5f, zb - 0.5f, 0); Prop((bx0 + bx1) / 2 - side * MathF.Min(6f, (bx1 - bx0) / 2 + 1f), zb + 0.1f, 0, () => { BoxC(0, 0, 0, 0.14f, 2.9f, 0.14f, DarkSteel, Side.Ring); BoxC(0, 2.8f, lw / 2, 0.12f, 0.14f, lw, M(Tex.Stripe, 0xD9A82E), Side.All); });
    }

    /// <summary>Lit menu with a speaker post.</summary>
    void MenuBoard(float x, float z, float yaw) => Prop(x, z, yaw, () =>
    {
        for (int k = -1; k <= 1; k += 2) BoxC(k * 0.9f, 0, 0, 0.12f, 0.8f, 0.12f, DarkSteel, Side.Ring); Box(-1.4f, 0.75f, -0.12f, 1.4f, 2.35f, 0.12f, M(Tex.Plain, 0x23282B), Side.All); BrandSign(0, 0, 2.12f, 2.6f, 0.38f, 0.13f, false); for (int i = 0; i < 3; i++) { Box(-1.3f + i * 0.9f, 0.85f, 0.12f, -0.5f + i * 0.9f, 1.88f, 0.135f, i == 1 ? Fill(Hue.Accent).Lit(0.7f) : M(Tex.Plain, 0xE8E2D2).Lit(0.7f), Side.Front); for (int q = 0; q < 4; q++) Box(-1.22f + i * 0.9f, 0.95f + q * 0.22f, 0.135f, -0.7f + i * 0.9f, 1.03f + q * 0.22f, 0.14f, Black, Side.Front); }
        BoxC(2.1f, 0, 0.2f, 0.3f, 1.25f, 0.26f, Fill(Hue.Board)); BoxC(2.1f, 0.85f, 0.34f, 0.2f, 0.26f, 0.02f, Black, Side.Front);
    });

    /// <summary>Hatch where orders are handed out, in a wall frame.</summary>
    void PickupWindow(float cx, Mat trim) { var s = To; To &= Lod.Near; Box(cx - 1.2f, 0, 0, cx + 1.2f, 3.1f, 0.35f, trim, Side.Front | Side.Left | Side.Right | Side.Top); Push(0, 0, 0.35f); Pane(cx - 0.85f, 1f, cx + 0.85f, 2.3f, 0.03f, Fac.WinShop, Trim.DarkGrey, 2); Box(cx - 1f, 0.9f, 0, cx + 1f, 1f, 0.25f, Steel, Side.All); Pop(); Box(cx - 1.5f, 2.75f, 0, cx + 1.5f, 2.95f, 1.5f, Fill(Hue.Accent), Side.All); BoxC(cx, 2.72f, 0.95f, 1.6f, 0.05f, 0.3f, LampGlow, Side.Bottom); To = s; }

    // ------------------------------------------------------------ loose things

    static readonly uint[] CarCols = { 0xB8BCC0, 0x23262A, 0xE4E4E0, 0x7A1F1C, 0x2C4A70, 0x5E6468, 0x8A7A5E, 0x2F5A48 };
    /// <summary>Plain parked car for displays, nose to local +z.</summary>
    void ShowCar(float x, float z, float yaw, uint col, float y = 0, bool suv = false)
    {
        var s = Save(); To &= Lod.Near; _prop = true; Rigid(x, z); Push(x, Ground + y, z, yaw); var body = M(Tex.Plain, col); body.Trim = 0; float h = suv ? 1.05f : 0.86f, r = suv ? 1.72f : 1.42f, l = 2.2f, w = 0.92f, c0 = suv ? -2.05f : -1.45f, c1 = 0.95f, t0 = suv ? -1.75f : -0.85f, t1 = 0.25f;
        Box(-w, 0.28f, -l, w, h, l, body, Side.Ring | Side.Top); Box(-w + 0.04f, 0.16f, -l + 0.1f, w - 0.04f, 0.3f, l - 0.1f, Black, Side.Ring); var glass = M(Tex.Plain, 0x2A3238);
        Quad(new(-w + 0.06f, h, c1), new(w - 0.06f, h, c1), new(w - 0.2f, r, t1), new(-w + 0.2f, r, t1), glass); Quad(new(w - 0.06f, h, c0), new(-w + 0.06f, h, c0), new(-w + 0.2f, r, t0), new(w - 0.2f, r, t0), glass); Quad(new(w - 0.06f, h, c1), new(w - 0.06f, h, c0), new(w - 0.2f, r, t0), new(w - 0.2f, r, t1), glass); Quad(new(-w + 0.06f, h, c0), new(-w + 0.06f, h, c1), new(-w + 0.2f, r, t1), new(-w + 0.2f, r, t0), glass); Flat(-w + 0.18f, t0, w - 0.18f, t1, r + 0.01f, body);
        for (int k = -1; k <= 1; k += 2) { foreach (float q in new[] { -1.35f, 1.35f }) { Tube(new(k * (w - 0.18f), 0.32f, q), new(k * (w + 0.02f), 0.32f, q), 0.32f, 10, Black); Push(k * (w + 0.025f), 0.32f, q, k * 90); Rnd2(0.2f, Steel); Pop(); } Box(k * 0.62f - 0.2f, h - 0.3f, l, k * 0.62f + 0.2f, h - 0.14f, l + 0.015f, M(Tex.Plain, 0xE8EEF2), Side.Front); Box(k * 0.62f - 0.2f, h - 0.3f, -l - 0.015f, k * 0.62f + 0.2f, h - 0.16f, -l, M(Tex.Plain, 0x8A1F18), Side.Back); }
        Pop(); Load(s);
    }

    void CartRack(float x, float z, float yaw) => Prop(x, z, yaw, () => { for (int k = -1; k <= 1; k += 2) { Bar(new(k * 0.75f, 0.9f, -2.2f), new(k * 0.75f, 0.9f, 2.2f), 0.06f, 0.06f, Steel); for (int i = 0; i < 3; i++) BoxC(k * 0.75f, 0, -2.2f + i * 2.2f, 0.06f, 0.9f, 0.06f, Steel, Side.Ring); } for (int i = 0; i < 4; i++) { float q = -1.7f + i * 0.45f; BoxC(0, 0.45f, q, 0.6f, 0.5f, 0.85f, M(Tex.Plain, 0x9CA2A5), Side.Ring); BoxC(0, 0.98f, q - 0.45f, 0.62f, 0.05f, 0.06f, Fill(Hue.Board), Side.All); } BoxC(0, 0, 2.2f, 0.08f, 2.4f, 0.08f, Steel, Side.Ring); BoxC(0, 2f, 2.2f, 0.7f, 0.5f, 0.05f, Fill(Hue.Board), Side.All); });
    void IceBox(float x, float z, float yaw) => Prop(x, z, yaw, () => { BoxC(0, 0, 0, 1.7f, 1.9f, 0.8f, M(Tex.Plain, 0xDADFE2)); Box(-0.75f, 1.45f, 0.4f, 0.75f, 1.8f, 0.42f, M(Tex.Plain, 0x2A66B0), Side.Front); BoxC(1.6f, 0, 0, 1.1f, 1.7f, 0.7f, M(Tex.MetalRib, 0xB9BDBE)); for (int i = 0; i < 3; i++) Cyl(1.25f + i * 0.35f, 0.36f, 0.2f, 0.75f, 0.14f, 0.14f, 6, White); });
    void EvPost(float x, float z, float yaw) => Prop(x, z, yaw, () => { BoxC(0, 0, 0, 0.55f, 0.12f, 0.45f, Conc); BoxC(0, 0.12f, 0, 0.42f, 1.75f, 0.24f, White); Box(-0.15f, 1.2f, 0.12f, 0.15f, 1.6f, 0.135f, M(Tex.Plain, 0x1D2A30).Lit(0.6f), Side.Front); BoxC(0, 1.87f, 0, 0.44f, 0.05f, 0.26f, M(Tex.Plain, 0x6FE0A8).As(Kind.Lamp), Side.All); });
    void ShopBin(float x, float z) => Prop(x, z, 0, () => { Cyl(0, 0, 0, 0.95f, 0.28f, 0.3f, 8, Tier == 1 ? Fill(Hue.Accent) : DarkSteel, true, Black); });
    /// <summary>Tall lathe shape used for the giant bowling pin.</summary>
    void GiantPin(float x, float y, float z, float h)
    {
        ReadOnlySpan<Vector2> p = stackalloc Vector2[] { new(0.10f, 0), new(0.16f, 0.12f), new(0.185f, 0.28f), new(0.16f, 0.45f), new(0.09f, 0.62f), new(0.075f, 0.70f), new(0.10f, 0.80f), new(0.105f, 0.88f), new(0.075f, 0.96f), new(0.02f, 1f) }; for (int i = 0; i + 1 < p.Length; i++) Cyl(x, z, y + p[i].Y * h, y + p[i + 1].Y * h, p[i].X * h, p[i + 1].X * h, 14, i is 4 or 5 ? M(Tex.Plain, 0xB8291E) : M(Tex.Plain, 0xE4E1D8).Lit(0.35f), false); Top = MathF.Max(Top, y + h);
    }
}
