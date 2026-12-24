using System;
using System.Collections.Generic;
using Godot;

namespace CityGame;

// Homes in a shared garden: two-storey garden apartments and cottage courts, loose and tight.
sealed partial class Lot
{
    // ------------------------------------------------------------ garden apartments

    /// <summary>Flats on a lot of this size: about 8, 10 or 12 an acre by stage, always even, at least four.</summary>
    public static int GardenFlats(float w, float d, int stage) => Math.Clamp(2 * (int)MathF.Round(w * d / 4047f * (3 + Math.Clamp(stage, 1, 3))), 4, 12);

    const float FlatW = 7.6f, StairW = 2.8f, FlatD = 9.6f;
    static float BlockW(int flats) => flats / 2 * FlatW + StairW;
    /// <summary>Where the open stair of a block is, from its middle.</summary>
    static float StairX(int flats) => -BlockW(flats) / 2 + (flats / 2 + 1) / 2 * FlatW + StairW / 2;

    /// <summary>Half of an arch over a 2.8 m opening: in from the side, down from the top.</summary>
    static readonly Vector2[] Arch = { new(0, 1.5f), new(0.16f, 0.95f), new(0.5f, 0.42f), new(0.95f, 0.12f), new(1.4f, 0) };
    /// <summary>How a garden block is dressed. Rail: 0 iron, 1 white posts, 2 solid panel, 3 glass, 4 timber.</summary>
    struct BlockLook { public HouseLook H; public char Roof; public float Pitch; public int Rail; public bool Arch, Posts; public Mat Accent, Slab; }

    BlockLook PickBlock(int kind)
    {
        var b = new BlockLook { H = PickHouseLook(Math.Min(2, (int)S.Wealth)), Roof = 'G', Pitch = 0.42f, Slab = Conc }; ref var h = ref b.H; float worn = S.Wealth == 1 ? 0.86f : 1; h.Shutters = h.Corners = false; h.Y0 = 0.2f; h.Eave = 0.6f; h.Win = Fac.WinCasement; h.Frame = Trim.White; h.Trim = White; var clay = M(Tex.ClayTile, R.Pick(Clays), true); var wood = M(Tex.Plank, R.Pick<uint>(0x8B6240, 0x7A583C, 0x6F5038));
        switch (kind)
        {
            case 0: // Spanish: pale stucco, hipped clay roof, arches, iron rails
            case 5:
                h.Wall = M(Tex.Plaster, kind == 0 ? R.Pick<uint>(0xD9D2C2, 0xDAD5CA, 0xD6CCBA) : R.Pick<uint>(0xCDB08A, 0xC9A78A, 0xD2BC94), true); h.Roof = clay; h.Trim = M(Tex.Plain, 0x5E4636); h.Frame = Trim.Brown; b.Roof = 'H'; b.Arch = true; b.Rail = kind == 0 ? 0 : 2; b.Accent = h.Wall.Mul(0.93f).Unpainted(); break;
            case 1: // fifties: low gable, stucco, coloured panels under the windows
                h.Wall = M(Tex.Plaster, R.Pick<uint>(0xD5CDB8, 0xC7CFC4, 0xD8CDBD), true); h.Roof = M(Tex.Shingle, R.Pick<uint>(0x8A8478, 0x77736C)); b.Pitch = 0.22f; b.Rail = 2; b.Accent = M(Tex.Siding, R.Pick<uint>(0x6E9A98, 0xC98A4A, 0x7F9A6B, 0xB8624A)); h.Eave = 0.9f; break;
            case 2: // white walls, clay gables, timber balconies
                h.Wall = M(Tex.Plaster, 0xDEDAD0, true); h.Roof = clay; h.Trim = wood.Mul(0.8f); h.Frame = Trim.Brown; b.Rail = 4; b.Posts = b.Arch = true; b.Accent = wood; b.Slab = wood; break;
            case 3: // clapboard with white posts
                h.Wall = M(Tex.Siding, R.Pick<uint>(0xC6BCA4, 0xA3AFB2, 0xB3B79E, 0xCFC6B0), true); h.Roof = M(Tex.Shingle, R.Pick(Shingles), true); h.Corners = true; h.Win = Fac.WinSash; b.Pitch = 0.5f; b.Rail = 1; b.Posts = true; b.Accent = White; break;
            case 4: // flat roofs with a deep edge, stucco and timber
                h.Wall = M(Tex.Plaster, R.Pick<uint>(0xD9D6CE, 0xC4B8A4, 0xB9BDB6), true); h.Trim = M(Tex.Plain, 0x3B3F42); h.Frame = Trim.DarkGrey; h.Win = Fac.WinPicture; b.Roof = 'F'; b.Rail = 3; b.Accent = wood; break;
            case 6: // white boards, dark metal roof
                h.Wall = M(Tex.Siding, 0xD9D7D0, true); h.Roof = M(Tex.SeamRoof, 0x43484B); h.Trim = M(Tex.Plain, 0x33383A); h.Frame = Trim.Black; b.Pitch = 0.58f; b.Rail = 0; b.Posts = true; b.Accent = wood; break;
            default: // seventies: brown boards and stucco under a wide hipped roof
                h.Wall = M(Tex.Plaster, R.Pick<uint>(0xB9A486, 0xAE9A80, 0xC0AE94), true); h.Roof = M(Tex.Shingle, 0x5A5149); h.Trim = M(Tex.Plank, 0x5E4632); h.Frame = Trim.Brown; b.Roof = 'H'; b.Pitch = 0.34f; b.Rail = 4; b.Accent = M(Tex.Plank, 0x7A5C40); h.Eave = 0.95f; break;
        }
        h.Wall = h.Wall.Mul(worn); h.Casing = h.Trim; h.DoorCol = R.Pick(DoorCols); return b;
    }

    /// <summary>Two storeys of flats, one above the other, on both sides of an open stair. Faces local +z, stiff on its own pivot.</summary>
    void FlatBlock(float x, float z, float yaw, int flats, in BlockLook b)
    {
        Units += flats; var h = b.H; var lod = To; const float fh = 2.85f, zf = FlatD / 2; int m = flats / 2, left = (m + 1) / 2; float w = BlockW(flats), x0 = -w / 2, x1 = w / 2, s0 = x0 + left * FlatW, s1 = s0 + StairW, y0 = h.Y0, y1 = y0 + fh, ye = y0 + 2 * fh, sx = (s0 + s1) / 2;
        Push(x, 0, z, yaw); Rigid(0, 0); var vols = new List<Vol> { new(x0, s0, -zf, zf, 2, 'S', true, 0) { NoFrontWindows = true, Fh = fh }, new(s1, x1, -zf, zf, 2, 'S', true, 0) { NoFrontWindows = true, Fh = fh } }; HouseVol(vols, 0, h); HouseVol(vols, 1, h);
        if (b.Roof == 'H') HipRoof(x0, x1, -zf, zf, ye, b.Pitch, h.Roof, h.Trim, h.Eave);
        else if (b.Roof == 'G') { GableRoof(x0, x1, -zf, zf, ye, b.Pitch, true, h.Roof, h.Trim, h.Wall, h.Eave, 0.5f); GableRoof(sx - 2.3f, sx + 2.3f, 0, zf + 0.6f, ye, b.Pitch * 1.15f, false, h.Roof, h.Trim, h.Wall, 0.3f, 0.3f, false); Box(sx - 2.3f, ye - 0.5f, zf, sx + 2.3f, ye, zf + 0.6f, h.Wall, Side.All & ~Side.Back); for (int k = -1; k <= 1; k += 2) BoxC(sx + k * 1.95f, 0, zf + 0.3f, 0.6f, ye - 0.5f, 0.6f, h.Wall, Side.Ring); }
        else { var fp = Rect(x0 - 0.7f, -zf - 0.7f, x1 + 0.7f, zf + 0.9f); Walls(fp, ye - 0.08f, ye + 0.22f, h.Trim); Cap(fp, ye - 0.08f, h.Trim.Mul(0.8f), true); FlatRoof(fp, ye + 0.22f, 0.12f, RoofLight, h.Trim, h.Trim, 0.2f); AcUnit(x0 + 3, ye + 0.2f, 0, 1.4f, 0.9f, 1.1f); AcUnit(x1 - 3, ye + 0.2f, 0, 1.4f, 0.9f, 1.1f); }

        // the stair: open front and back, a landing upstairs, four doors
        var inside = h.Wall.Mul(0.8f); Flat(s0, -zf, s1, zf, 0.12f, Conc, 0.7f); Quad(new(s0, ye - 0.5f, zf), new(s1, ye - 0.5f, zf), new(s1, ye, zf), new(s0, ye, zf), h.Wall, 0.77f, 0.72f); Quad(new(s1, ye - 0.5f, -zf), new(s0, ye - 0.5f, -zf), new(s0, ye, -zf), new(s1, ye, -zf), h.Wall, 0.77f, 0.72f); Box(s0, ye - 0.5f, zf - 0.25f, s1, ye, zf, h.Wall, Side.Back | Side.Bottom); Box(s0, ye - 0.5f, -zf, s1, ye, -zf + 0.25f, h.Wall, Side.Front | Side.Bottom); Flat(s0, -zf, s1, zf, ye - 0.02f, inside, 0.6f);
        To = lod & Lod.Far; Quad(new(s0, 0, zf - 1.6f), new(s1, 0, zf - 1.6f), new(s1, ye, zf - 1.6f), new(s0, ye, zf - 1.6f), M(Tex.Plain, 0x4A443C)); Quad(new(s1, 0, -zf + 1.6f), new(s0, 0, -zf + 1.6f), new(s0, ye, -zf + 1.6f), new(s1, ye, -zf + 1.6f), M(Tex.Plain, 0x4A443C)); To = lod & Lod.Near;
        Box(s0, y1 - 0.2f, -zf, s1, y1, -0.4f, b.Slab, Side.Front | Side.Back | Side.Top | Side.Bottom); int n = 16; for (int i = 0; i < n; i++) { float t = (i + 0.5f) / n, zz = Mathf.Lerp(zf - 0.7f, -0.4f, t); Box(sx + 0.1f, y0 + t * fh - 0.1f, zz - 0.17f, s1 - 0.08f, y0 + t * fh + 0.08f, zz + 0.17f, Conc, Side.Front | Side.Top | Side.Bottom | Side.Left); }
        Bar(new(sx + 0.08f, y0 + 0.95f, zf - 0.7f), new(sx + 0.08f, y1 + 0.95f, -0.4f), 0.05f, 0.06f, h.Trim); Bar(new(sx + 0.08f, y0 - 0.1f, zf - 0.7f), new(sx + 0.08f, y1 - 0.1f, -0.4f), 0.07f, 0.26f, h.Trim); for (int i = 0; i <= 5; i++) { float t = i / 5f; BoxC(sx + 0.08f, y0 + t * fh, Mathf.Lerp(zf - 0.7f, -0.4f, t), 0.04f, 0.95f, 0.04f, h.Trim, Side.Ring); } Railing(new(s0 + 0.05f, y1, -0.42f), new(sx + 0.08f, y1, -0.42f), 0.95f, h.Trim, 0.2f); Railing(new(s0 + 0.05f, y1, -zf + 0.1f), new(s1 - 0.05f, y1, -zf + 0.1f), 0.95f, h.Trim, 0.2f);
        for (int k = -1; k <= 1; k += 2) { Push(k < 0 ? s0 : s1, 0, 0, -k * 90); Door(k * 1.6f, 0.12f, 0.95f, 2.05f, h.DoorCol, h.Trim, true); Door(-k * 2.6f, y1, 0.95f, 2.05f, h.DoorCol, h.Trim, true); Pop(); } BoxC(sx, y1 - 0.26f, -2.4f, 0.4f, 0.06f, 0.4f, LampGlow, Side.All); BoxC(sx, ye - 0.1f, 0.4f, 0.4f, 0.06f, 0.4f, LampGlow, Side.All);
        if (b.Arch) foreach (float q in stackalloc[] { zf + 0.01f, -zf - 0.01f }) for (int k = -1; k <= 1; k += 2) { float e = k < 0 ? s0 : s1; for (int i = 0; i < 4; i++) { Vector3 p = new(e - k * Arch[i].X, ye - 0.5f - Arch[i].Y, q), r = new(e - k * Arch[i + 1].X, ye - 0.5f - Arch[i + 1].Y, q), c = new(e, ye - 0.45f, q); Tri(p, r, c, h.Wall, 0.78f); Tri(r, p, c, h.Wall, 0.78f); } }
        To = lod;

        // each flat: a glazed door to its patio or balcony and a window beside it
        for (int i = 0; i < m; i++)
        {
            float cx = i < left ? x0 + (i + 0.5f) * FlatW : s1 + (i - left + 0.5f) * FlatW, f = i % 2 == 0 ? 1 : -1, dx = cx + f * 1.25f, wx = cx - f * 2.1f; const float bw = 3.3f, bd = 1.5f; Push(0, 0, zf);
            To = lod & Lod.Near; for (int s = 0; s < 2; s++) { float y = y0 + s * fh; Window(dx, y + 0.04f, 2.1f, 2.1f, Fac.WinDoor, h.Frame, h.Casing); Window(wx, y + 0.85f, 1.35f, 1.35f, h.Win, h.Frame, h.Casing); if (b.Accent.Tex == Tex.Siding) Box(wx - 0.8f, y + 0.05f, 0, wx + 0.8f, y + 0.72f, 0.05f, b.Accent, Side.Front | Side.Top | Side.Left | Side.Right); }
            To = lod & Lod.Far; Box(dx - bw / 2, y1 - 0.2f, 0, dx + bw / 2, y1 + (b.Rail is 0 or 1 or 3 ? 0.1f : 1.0f), bd, b.Rail is 2 or 4 ? b.Accent : b.Slab, Side.Open | Side.Bottom); To = lod & Lod.Near;
            if (b.Rail is 2 or 3) Balcony(dx, y1, bw, bd, b.Slab, b.Accent, b.Rail == 3, 1f);
            else
            {
                Box(dx - bw / 2, y1 - 0.2f, 0, dx + bw / 2, y1, bd, b.Slab, Side.Open & ~Side.Back | Side.Bottom); var rail = b.Rail == 0 ? Black : b.Rail == 1 ? White : b.Accent; float gap = b.Rail == 4 ? 0.13f : 0.17f; Railing(new(dx - bw / 2 + 0.05f, y1, bd - 0.06f), new(dx + bw / 2 - 0.05f, y1, bd - 0.06f), 0.98f, rail, gap); for (int k = -1; k <= 1; k += 2) Railing(new(dx + k * (bw / 2 - 0.05f), y1, 0.05f), new(dx + k * (bw / 2 - 0.05f), y1, bd - 0.06f), 0.98f, rail, gap); Hang(Haunt.Balcony, dx - bw / 2, 0.05f, dx + bw / 2, bd - 0.06f, y1, 0.98f);
            }
            var post = b.Rail == 1 || h.Trim.Tex != Tex.Plain ? h.Trim : b.Arch ? h.Wall : h.Trim; for (int k = -1; k <= 1; k += 2) BoxC(dx + k * (bw / 2 - 0.1f), 0, bd - 0.1f, b.Arch ? 0.3f : 0.15f, b.Posts ? ye - 0.35f : y1 - 0.2f, b.Arch ? 0.3f : 0.15f, post, Side.Ring);
            Flat(dx - 1.9f, 0, dx + 1.9f, 2.5f, 0.085f, S.Wealth == 1 ? Conc : Slabs); Hang(Haunt.Patio, dx - 1.9f, 0.1f, dx + 1.9f, 2.5f, 0.085f); BoxC(dx + f * 0.9f, 0.09f, 1.0f, 0.55f, 0.42f, 0.5f, b.Rail == 4 ? Timber : White); BoxC(dx + f * 0.9f, 0.5f, 0.78f, 0.55f, 0.45f, 0.06f, b.Rail == 4 ? Timber : White); Sit(dx + f * 0.9f, 1.03f, 0, false, 0.085f);
            if (S.Wealth > 1) for (int k = -1; k <= 1; k += 2) { if (b.Rail is 2 or 0) GardenWall(dx + k * 2f, 0.1f, dx + k * 2f, 2.6f, 0.75f, h.Wall.Unpainted(), Conc, 0.16f); else Hedge(dx + k * 2.1f, 0.3f, dx + k * 2.1f, 2.6f, 0.45f, 0.8f); }
            for (float q = wx - 1.4f; q < wx + 1.6f; q += 0.85f) if (!R.Chance(S.Wealth == 1 ? 0.6f : 0.15f)) Shrub(q, R.F(0.6f, 0.9f), R.F(0.32f, 0.5f), R.F(0.45f, 0.95f), R.Pick<uint>(0x4C6130, 0x3F5530, 0x6B7340, 0x8A5A5E, 0x7A7F48)); Pop();
            Push(0, 0, -zf, 180); BoxC(-cx + 0.8f, 0.05f, 0.7f, 0.8f, 0.75f, 0.7f, M(Tex.Panel, 0xA9ACAA)); if (S.Wealth == 1 && i % 2 == 0) BoxC(-cx - 1.5f, y1 + 0.9f, 0.2f, 0.65f, 0.45f, 0.45f, M(Tex.Panel, 0xB9BAB4), Side.All); Pop(); To = lod;
        }
        Box2Ground(vols); Pop(); Warped();
    }

    /// <summary>Thin roof over a whole number of bays, held from posts at the back that stand on the lines between them. Open to local +z.</summary>
    void Carport(float x0, float x1, float z0, float z1, Mat roof, Mat trim)
    {
        const float h = 2.35f, t = 0.2f; Box(x0, h, z0, x1, h + t, z1, trim, Side.All, roof); var s = To; To &= Lod.Near; int n = Math.Max(1, (int)MathF.Round((x1 - x0) / BayW)); for (int i = 0; i <= n; i++) { if (i % 2 == 1 && i < n) continue; float x = Mathf.Lerp(x0 + 0.07f, x1 - 0.07f, (float)i / n); BoxC(x, 0, z0 + 0.14f, 0.2f, h, 0.24f, trim, Side.Ring); Bar(new(x, 1.95f, z0 + 0.2f), new(x, h - 0.05f, z0 + 2f), 0.12f, 0.14f, trim); } for (int i = 1; i < n; i += 4) BoxC(Mathf.Lerp(x0, x1, (float)i / n), h - 0.05f, (z0 + z1) / 2, 0.9f, 0.05f, 0.16f, LampCold, Side.Bottom | Side.Front); To = s;
    }
    /// <summary>Shared letter boxes on two posts.</summary>
    void MailStand(float x, float z, float yaw = 0) => Prop(x, z, yaw, () => { for (int i = 0; i < 2; i++) BoxC(i * 0.7f - 0.35f, 0, 0, 0.06f, 0.9f, 0.06f, DarkSteel, Side.Ring); BoxC(0, 0.9f, 0, 1.0f, 0.62f, 0.4f, M(Tex.Panel, 0x5C6466), Side.All); BoxC(0, 1.62f, 0, 1.3f, 0.08f, 0.8f, DarkTimber, Side.All); for (int i = 0; i < 8; i++) BoxC(-0.36f + i % 4 * 0.24f, 0.96f + i / 4 * 0.27f, 0.2f, 0.2f, 0.22f, 0.02f, Steel, Side.Front); });
    /// <summary>Waste bins behind a low screen on three sides, open to local +z.</summary>
    void BinYard(float x, float z, float yaw, Mat wall)
    {
        var s = Save(); Rigid(x, z); Push(x, 0, z, yaw); for (int k = -1; k <= 1; k += 2) BoxC(k * 1.5f, 0, 0, 0.14f, 1.6f, 2.2f, wall); BoxC(0, 0, -1.1f, 3.14f, 1.6f, 0.14f, wall); Pop(); Load(s); float a = Mathf.DegToRad(yaw); Dumpster(x - MathF.Sin(a) * 0.2f, z - MathF.Cos(a) * 0.2f, yaw);
    }
    /// <summary>Swimming pool with a paved edge, deck chairs and a railing. Seen from far off as well.</summary>
    void GardenPool(float x, float z, float w, float d)
    {
        To &= Lod.Far; if (To != 0) { Rigid(x, z); Flat(x - w / 2 - 1.6f, z - d / 2 - 1.6f, x + w / 2 + 1.6f, z + d / 2 + 1.6f, 0.09f, Slabs); Flat(x - w / 2, z - d / 2, x + w / 2, z + d / 2, 0.1f, PoolWater); Warped(); } To = Lod.Both;
        Pool(x, z, w, d); float a = w / 2 + 1.9f, b = d / 2 + 1.9f; var s = Save(); Rigid(x, z); FenceSteel(x - a, z - b, x + a, z - b, 1.25f, 0x33383A, 0.24f); FenceSteel(x - a, z - b, x - a, z + b, 1.25f, 0x33383A, 0.24f); FenceSteel(x + a, z - b, x + a, z + b, 1.25f, 0x33383A, 0.24f); FenceSteel(x - a, z + b, x - 0.6f, z + b, 1.25f, 0x33383A, 0.24f); FenceSteel(x + 0.6f, z + b, x + a, z + b, 1.25f, 0x33383A, 0.24f); Load(s);
    }
    /// <summary>Picnic tables and a grill on a round of gravel.</summary>
    void PicnicSpot(float x, float z, bool two)
    {
        Rigid(x, z); Disc(x, z, 0.082f, two ? 3f : 2.2f, 16, Pebbles); Warped(); PicnicTable(x - (two ? 1.2f : 0), z - 0.3f, 12); if (two) PicnicTable(x + 1.3f, z + 0.7f, 70);
        Prop(x + (two ? 0.4f : 1.5f), z - (two ? 2f : 1.1f), 0, () => { BoxC(0, 0, 0, 0.1f, 0.8f, 0.1f, Black, Side.Ring); BoxC(0, 0.8f, 0, 0.6f, 0.25f, 0.4f, Black, Side.NoBottom); BoxC(0, 1.05f, 0, 0.56f, 0.02f, 0.36f, Steel, Side.Top); });
    }

    void GardenApartment()
    {
        int v = Var, flats = GardenFlats(W, D, S.Stage), plan = v % 4; bool rich = S.Wealth == 3, poor = S.Wealth == 1; float ds = (v + v / 4) % 2 == 0 ? 1 : -1; Base(Lawn, 0x8A867C); var look = PickBlock(v); // ds: side of the drive
        if (plan == 2 && (D < 39 || flats == 6 && D < 46)) plan = 0; if (plan == 3 && W < 13.4f + BlockW(flats)) plan = 0; if (plan == 1 && (flats < 8 || W < 46 || D < 39)) plan = 0;
        var tar = poor ? M(Tex.Concrete, 0x86837B) : Tarmac; var walk = poor ? M(Tex.Concrete, 0x98958C) : rich ? M(Tex.Brick, 0x935943) : R.Pick(Slabs, M(Tex.Concrete, 0xA3A097)); float X_(float x) => ds * x; void PaveX(float a, float z0, float b, float z1, Mat m, float y) => Pave(MathF.Min(X_(a), X_(b)), z0, MathF.Max(X_(a), X_(b)), z1, m, y); // x counted towards the drive
        const float dw = 3.6f; float fs = Math.Clamp(D * 0.17f, 5.6f, 8f), zF = hd - fs, green0 = -hw + 1.8f, green1 = hw - dw - 1.6f; int bays = Math.Min((int)MathF.Ceiling(flats * 1.75f), (int)((W - 1.4f) / BayW)); float cz = -hd + 11.9f; var roofM = look.Roof == 'F' ? RoofLight : look.H.Roof;

        if (plan == 3)
        {
            // parking along one side, the building far back behind a deep lawn
            float a = hw - 11.7f, z1 = hd - 3.6f; int n = Math.Min(bays, (int)((D - 7.3f) / BayW)); float z0 = z1 - n * BayW; PaveX(a, z0 - 0.4f, hw - 0.5f, z1, tar, 0.077f); PaveX(a, z1, a + 6, hd, tar, 0.0775f); float b0 = MathF.Min(X_(hw - 5.7f), X_(hw - 0.5f)); Bays(b0, z0, b0 + 5.2f, z1, true, (int)ds, BayW, true, tar); Route((X_(a + 3f), hd), (X_(a + 3f), z0 + 1.3f));
            float w = BlockW(flats), bx = X_((-hw + 1.6f + a - 1.4f) / 2), bz = -hd + 4f + FlatD / 2, sx = bx + StairX(flats), front = bz + FlatD / 2; FlatBlock(bx, bz, 0, flats, look); Path(sx - 0.8f, sx + 0.8f, hd, sx - 0.8f, sx + 0.8f, front - 0.2f, new(bx, bz), walk, 0.083f); PaveX(X_(sx), front + 3.2f, a, front + 4.6f, walk, 0.0825f);
            Hedge(X_(a - 0.7f), front + 5.4f, X_(a - 0.7f), z1, 0.7f, 0.9f); Hedge(X_(a + 6.7f), hd - 1.4f, X_(hw - 0.6f), hd - 1.4f, 0.8f, 0.8f); for (int i = 0; i < 2; i++) Tree(X_(a + 8.4f + i * 2.2f), hd - 2.2f, 5, 7); float lawn = hd - front - 6.5f, gx = X_(-hw * 0.52f);
            if (rich && lawn > 12 && W > 40) GardenPool(MathF.Abs(gx - sx) < 7 ? sx - ds * 9f : gx, front + 4.6f + lawn * 0.42f, 7.5f, 4f); else if (lawn > 6) PicnicSpot(MathF.Abs(gx - sx) < 4 ? sx - ds * 5f : gx, front + 4.4f + lawn * 0.4f, flats > 4);
            for (int i = 0; i < (poor ? 2 : 4); i++) Tree(X_(Mathf.Lerp(-hw + 2.5f, a - 3, (i + 0.5f) / 4)), hd - R.F(2.2f, MathF.Max(2.6f, lawn * 0.3f)), 6, 11); MailStand(sx + 1.8f, hd - 2.2f); BinYard(X_(a + 1.6f), z0 - 1.7f, 0, look.H.Wall); LampPost(X_(a - 0.4f), z0 + 3f, 3.6f); LampPost(X_(a - 0.4f), z1 - 1.5f, 3.6f); LampPost(sx - 1.4f, front + 6f, 2.8f); BikeRack(sx - 2.6f, front + 3.9f, 0, 4); BackEdge(-hd + 0.3f); return;
        }

        // drive along one side to a single row of bays at the back
        float d0 = hw - dw - 0.4f, r0 = hw - 0.6f - bays * BayW; Lane(MathF.Min(X_(d0), X_(d0 + dw)), cz - 1f, MathF.Max(X_(d0), X_(d0 + dw)), hd, tar); PaveX(r0 - 0.3f, -hd + 0.5f, hw - 0.4f, cz, tar, 0.077f); float bx0 = MathF.Min(X_(r0), X_(hw - 0.6f)); _neck = cz; _least = 0.8f; Bays(bx0, -hd + 0.7f, bx0 + bays * BayW, -hd + 5.9f, false, -1, BayW, true, tar); _least = 0; Route((X_(d0 + dw / 2), hd), (X_(d0 + dw / 2), -hd + 8.8f), (X_(r0 + 1.4f), -hd + 8.8f));
        if (!poor && v % 3 != 0) { int n = Math.Max(3, bays / 2); float e = X_(hw - 0.6f), q = X_(hw - 0.6f - n * BayW); Carport(MathF.Min(e, q), MathF.Max(e, q), -hd + 0.6f, -hd + 6f, look.Roof == 'F' || v == 6 ? RoofLight : M(Tex.SeamRoof, 0x8A8478), look.H.Trim); }
        var at = new List<(float x, float z, float yaw, int n)>(); float mid = (green0 + green1) / 2;
        if (plan == 0)
        {
            // one to three blocks beside each other, front doors to the street
            var parts = new List<int>(); if (flats <= 6 || v >= 4 && flats == 8 && BlockW(8) < green1 - green0) parts.Add(flats); else for (int left = flats; left > 0; left -= parts[^1]) parts.Add(left % 4 == 2 ? 6 : 4); float sum = (parts.Count - 1) * 4.5f; foreach (int p in parts) sum += BlockW(p); while (sum > green1 - green0 && parts.Count > 1) { sum -= BlockW(parts[^1]) + 4.5f; parts.RemoveAt(parts.Count - 1); }
            float x = mid - sum / 2; for (int i = 0; i < parts.Count; i++) { float w = BlockW(parts[i]), back = parts.Count == 2 && i == 1 && D > 40 ? 2.6f : 0; at.Add((X_(x + w / 2), zF - FlatD / 2 - back, 0, parts[i])); x += w + 4.5f; }
        }
        else if (plan == 1) { float w = BlockW(4), l = green0 + FlatD / 2; at.Add((X_(green1 - w / 2 - 0.4f), zF - FlatD / 2, 0, 4)); at.Add((X_(l), zF - 1.5f - w / 2, ds * 90, flats - 4 > 4 && D > 46 ? 6 : 4)); } // an L around the lawn
        else
        {
            // side walls to the street, fronts to a long green
            float w = BlockW(4); bool pair = flats >= 8 && green1 - green0 > 2 * FlatD + 9; int first = pair ? 4 : D - fs - 13 > BlockW(6) && flats >= 6 ? 6 : 4; at.Add((X_(green0 + 1 + FlatD / 2), zF - BlockW(first) / 2, ds * 90, first)); if (pair) at.Add((X_(green1 - 0.6f - FlatD / 2), zF - w / 2, -ds * 90, 4));
        }
        float zb = zF; foreach (var (x, z, yaw, n) in at)
        {
            FlatBlock(x, z, yaw, n, look); float sx = StairX(n); zb = MathF.Min(zb, z - (yaw == 0 ? FlatD : BlockW(n)) / 2);
            if (yaw == 0) { Path(x + sx - 0.8f, x + sx + 0.8f, hd, x + sx - 0.8f, x + sx + 0.8f, z + FlatD / 2 - 0.2f, new(x, z), walk, 0.083f); Path(x + sx - 0.7f, x + sx + 0.7f, cz, x + sx - 0.7f, x + sx + 0.7f, z - FlatD / 2 + 0.2f, new(x, z), walk, 0.083f); }
        }
        float lz = (zb + cz) / 2, room = zb - cz; var main = at[0]; float px = X_(mid);
        bool green = at.Exists(b => b.yaw != 0); if (green)
        {
            // a walk down the middle of the green with branches to the stairs
            px = plan == 1 ? X_(green0 + FlatD + 3.4f) : at.Count > 1 ? X_(mid) : X_(green0 + FlatD + 5.2f); Pave(px - 0.75f, cz, px + 0.75f, hd, walk, 0.083f);
        }
        foreach (var (x, z, yaw, n) in at) if (yaw != 0) { float s = MathF.Sign(yaw), zs = z - s * StairX(n), e = x + s * FlatD / 2; Pave(MathF.Min(e - s * 0.2f, px), zs - 0.7f, MathF.Max(e - s * 0.2f, px), zs + 0.7f, walk, 0.0825f); }
        // garden between the homes and the cars
        float gx2 = main.yaw != 0 ? X_((green0 + FlatD + green1) / 2 + 2.5f) : X_(green0 + (green1 - green0) * 0.24f); bool roomy = main.yaw != 0 && at.Count == 1;
        if (roomy) { lz = (zF + cz) / 2; room = zF - cz; }
        if (rich && room > 10.5f && W > 38) GardenPool(gx2, lz, roomy ? 6.4f : 7.5f, 4f); else if (room > 5.5f) PicnicSpot(gx2, lz, room > 8);
        float hx0 = MathF.Min(X_(-hw + 0.9f), X_(d0 - 0.6f)), hx1 = MathF.Max(X_(-hw + 0.9f), X_(d0 - 0.6f)), cut = main.yaw == 0 ? main.x + StairX(main.n) : px; if (!poor) { Hedge(hx0, cz + 0.6f, cut - 1f, cz + 0.6f, 0.7f, 1f); Hedge(cut + 1f, cz + 0.6f, hx1, cz + 0.6f, 0.7f, 1f); }
        int trees = poor ? 4 : 5 + (int)(W * D / 420); for (int i = 0, tries = trees * 5; i < tries && trees > 0; i++) { float x = R.F(-hw + 1.6f, hw - 1.6f), z = R.F(cz + 1.5f, hd - 1.6f); if (MathF.Abs(x - X_(d0 + dw / 2)) < 3.4f || MathF.Abs(x - px) < 2.2f && green || MathF.Abs(x - cut) < 2f || MathF.Abs(x - gx2) < 6.5f && MathF.Abs(z - lz) < 5f || at.Exists(b => { float ax = (b.yaw == 0 ? BlockW(b.n) : FlatD) / 2 + 2.4f, az = (b.yaw == 0 ? FlatD : BlockW(b.n)) / 2 + 2.6f; return MathF.Abs(x - b.x) < ax && MathF.Abs(z - b.z) < az; }) || Trees.Exists(t => MathF.Abs(t.X - x) + MathF.Abs(t.Z - z) < 5)) continue; Tree(x, z, z > zF ? 5.5f : 6, z > zF ? 9 : 12); trees--; }
        float spare = r0 + hw; if (spare > 4) { Tree(X_(-hw + 2.4f), -hd + 3f, 6, 10); if (spare > 8) Tree(X_(-hw + 5.4f), -hd + 6.5f, 5, 8); BinYard(X_(r0 - 2.4f), -hd + 6.9f, ds * 90, look.H.Wall); } else BinYard(X_(-hw + 2f), cz - 1.3f - 0.2f, 180, look.H.Wall);
        MailStand(px - ds * 1.9f, main.yaw == 0 ? hd - 1.7f : hd - 3f); LampPost(X_(d0 - 0.5f), hd - 3f, 3.6f); LampPost(X_(d0 - 0.5f), cz + 2f, 3.6f); LampPost(X_(MathF.Max(r0 + 2, -hw + 2)), cz + 0.1f, 3.6f); LampPost(cut + 1.2f, hd - 2f, 2.8f); if (!poor) BikeRack(X_(d0 - 2.6f), cz + 2f, 0, 4);
        if (!poor && v % 2 == 0) { Hedge(MathF.Min(X_(-hw + 0.5f), X_(green1 - 0.2f)), hd - 0.5f, cut - 1.1f, hd - 0.5f, 0.6f, 0.7f); Hedge(cut + 1.1f, hd - 0.5f, MathF.Max(X_(-hw + 0.5f), X_(green1 - 0.2f)), hd - 0.5f, 0.6f, 0.7f); } BackEdge(-hd + 0.2f);
        void BackEdge(float z) { FenceWood(hw - 0.15f, z, -hw + 0.15f, z, 1.7f, 0x8A6B4A); FenceWood(X_(-hw + 0.15f), -hd + 0.2f, X_(-hw + 0.15f), zF - 2f, 1.7f, 0x8A6B4A); }
    }

    // ------------------------------------------------------------ cottage courts

    /// <summary>Cottages in a court. Up to stage 2 it is loose: 4 to 6, about 8 an acre. Above that it is tight: 6 to 12, about 22 an acre.</summary>
    public static int CourtCottages(float w, float d, int stage) => stage < 3 ? Math.Clamp((int)MathF.Round(w * d / 506f), 4, 6) : Math.Clamp((int)MathF.Round(w * d / 184f), 6, 12);

    /// <summary>
    /// Small houses around a shared green. Loose: one storey, wide lawn with a loop path. Tight: narrow, some with an upper floor,
    /// along a planted walk. Cars stay out of the green: at the back, or along one side when the lot is wide.
    /// </summary>
    void CottageCourt()
    {
        bool tight = S.Stage >= 3, rich = S.Wealth == 3, poor = S.Wealth == 1; int n = CourtCottages(W, D, S.Stage), v = Var; float ds = v % 2 == 0 ? 1 : -1; Base(Lawn, 0x8A867C); float X_(float x) => ds * x; void PaveX(float a, float z0, float b, float z1, Mat m, float y) => Pave(MathF.Min(X_(a), X_(b)), z0, MathF.Max(X_(a), X_(b)), z1, m, y); // x counted towards the drive
        var tar = poor ? M(Tex.Concrete, 0x86837B) : Tarmac; var path = poor ? M(Tex.Concrete, 0x98958C) : rich ? M(Tex.Brick, 0x935943) : R.Pick(Slabs, Pebbles, M(Tex.Brick, 0x935943)); const float dw = 3.4f, y = 0.082f;
        bool side = tight && W > 38; float z1 = hd - (tight ? 2.4f : 3.4f), z0, g0 = -hw + 1f, g1; int bays; // the homes stand between z0 and z1, g0 and g1

        // cars
        if (side)
        {
            bays = Math.Min(Math.Min(n + 1, Want), (int)((D - 6f) / BayW)); float a = hw - 11.6f, zt = hd - 4.4f, zu = zt - bays * BayW, b0 = MathF.Min(X_(hw - 5.6f), X_(hw - 0.4f)); PaveX(a, zu - 0.3f, hw - 0.4f, zt, tar, 0.077f); PaveX(a, zt, a + 6, hd, tar, 0.0775f); Bays(b0, zu, b0 + 5.2f, zt, true, (int)ds, BayW, true, tar); Route((X_(a + 3f), hd), (X_(a + 3f), zu + 1.3f));
            Hedge(X_(a + 6.8f), hd - 1.2f, X_(hw - 0.5f), hd - 1.2f, 0.8f, 0.8f); Tree(X_(a + 8.6f), hd - 2.4f, 5, 7.5f); if (zu > -hd + 4.6f) BinYard(X_(a + 3f), zu - 1.7f, 0, M(Tex.Plank, 0x7A6248)); if (zu > -hd + 5f) Tree(X_(hw - 2.6f), zu - 2.4f, 5, 8); LampPost(X_(a - 0.4f), (zt + zu) / 2, 3.4f); g1 = a - 0.9f; z0 = -hd + 1.4f;
        }
        else
        {
            float cz = -hd + 11.5f; bays = Math.Min(tight ? Math.Min(n, Want) : (int)MathF.Ceiling(n * 1.6f), (int)((W - 1f) / BayW)); float r0 = hw - 0.5f - bays * BayW, b0 = MathF.Min(X_(r0), X_(hw - 0.5f)); Lane(MathF.Min(X_(hw - dw - 0.3f), X_(hw - 0.3f)), cz - 1, MathF.Max(X_(hw - dw - 0.3f), X_(hw - 0.3f)), hd, tar); PaveX(r0 - 0.3f, -hd + 0.4f, hw - 0.3f, cz, tar, 0.077f); _neck = cz; _least = 0.8f; Bays(b0, -hd + 0.6f, b0 + bays * BayW, -hd + 5.8f, false, -1, BayW, true, tar); _least = 0; Route((X_(hw - 0.3f - dw / 2), hd), (X_(hw - 0.3f - dw / 2), -hd + 8.7f), (X_(r0 + 1.4f), -hd + 8.7f));
            if (r0 + hw > 4.4f) { BinYard(X_(r0 - 2.2f), -hd + 2.4f, 0, M(Tex.Plank, 0x7A6248)); Tree(X_((r0 - hw) / 2), -hd + 7f, 5, 8); } LampPost(X_(MathF.Max(r0 + 1, -hw + 1)), cz + 0.3f, 3.4f); Hedge(MathF.Min(X_(-hw + 0.8f), X_(hw - dw - 1f)), cz + 0.7f, MathF.Max(X_(-hw + 0.8f), X_(hw - dw - 1f)), cz + 0.7f, 0.6f, 1.1f); g1 = hw - dw - 1f; z0 = cz + 1.4f;
        }

        // two rows facing each other, the rest across the far end
        float cd = tight ? 8.2f : 8.6f, inner = g1 - g0, green = Math.Clamp(inner - 2 * cd, 6.5f, tight ? 9.5f : 25f); cd = MathF.Min(cd, (inner - green) / 2); float gx = X_((g0 + g1) / 2), len = z1 - z0; int cap = Math.Max(1, (int)(len / (tight ? 5.5f : 7.7f))), bcap = green > 17 ? 2 : green > 7.4f ? 1 : 0, row = Math.Min(cap, n / 2), back = Math.Min(n - 2 * row, bcap); if (!tight && bcap == 2 && n == 6 && back == 0) { row = 2; back = 2; }
        float slot = (len - (back > 0 && !tight ? 3f : 0)) / row, cw = MathF.Min(slot - (tight ? 1.2f : 2.4f), tight ? 5.8f : 8.4f), bz = z0 + cd / 2; if (back > 0 && tight) { slot = (len - 1.5f) / row; cw = MathF.Min(slot - 1.2f, 5.8f); } int theme = v % 4, c0 = R.I(12), used = 0; uint roofCol = R.Pick(theme == 1 ? Clays : Shingles);
        for (int s = 0; s < 2; s++) for (int i = 0; i < row; i++) { float z = z1 - slot * (i + 0.5f), x = gx + (s == 0 ? -1 : 1) * (green + cd) / 2; CottageAt(x, z, s == 0 ? 90 : -90, cw, cd, theme, c0, roofCol, used++, tight && (i + s + v) % 3 == 1 ? 2 : 1); }
        for (int i = 0; i < back; i++) CottageAt(gx + (i - (back - 1) / 2f) * (green / back), bz, 0, MathF.Min(green / back - 1f, tight ? 6.4f : 8.4f), cd, theme, c0, roofCol, used++, tight && v % 3 != 0 ? 2 : 1);

        // the green
        float a0 = gx - green / 2, a1 = gx + green / 2, zg = back > 0 ? bz + cd / 2 + 1f : z0 + 0.6f, mid = (zg + hd - 3) / 2, deep = hd - 3 - zg;
        if (tight)
        {
            // a walk between flower beds, small trees, lights strung across
            Pave(gx - 0.9f, zg, gx + 0.9f, hd, path, y); if (deep > 9) { Rigid(gx, mid); Disc(gx, mid, 0.086f, 2.4f, 16, path); Warped(); if (rich) Prop(gx, mid, 0, () => Fountain(1.0f)); else if (!poor) Prop(gx, mid, 0, () => { Cyl(0, 0, 0, 0.5f, 1.1f, 1.1f, 12, M(Tex.Ashlar, 0xB5AC98), true, Bark); for (int i = 0; i < 5; i++) { Push(MathF.Sin(i * 1.257f) * 0.6f, 0.45f, MathF.Cos(i * 1.257f) * 0.6f); Dome(0, 0, 0, 0.45f, 1.1f, 6, 2, M(Tex.Leaves, i % 2 == 0 ? 0x5A6E34u : 0x9A5A66u)); Pop(); } }); }
            for (int i = 0; i < row; i++) { float z = z1 - slot * (i + 0.5f); Pave(a0 - 0.2f, z - 0.6f, a1 + 0.2f, z + 0.6f, path, y - 0.001f); float e = z + slot / 2; if (i == 0) continue; for (int k = -1; k <= 1; k += 2) { if (!poor) GardenBed(gx + k * 2.2f, e, 0.9f, 2.2f, i + k); Tree(gx + k * (green / 2 - 1.1f), e, 3.6f, poor ? 5 : 6.5f); Shrub(gx + k * (green / 2 - 0.6f), e + 0.9f, 0.4f, 0.6f, 0x6B7340); } }
            for (int k = -1; k <= 1; k += 2) { Bench(gx + k * 1.7f, mid + 3.2f, -k * 90); LampPost(gx + k * 1.4f, k < 0 ? hd - 4f : zg + 2f, 2.6f); } if (S.Wealth > 1) for (int i = 0; i < Math.Min(row, 4); i++) { float za = z1 - slot * (i + 0.35f), zb = z1 - slot * (i + 0.75f); foreach (float q in stackalloc[] { a0 + 0.3f, a1 - 0.3f }) { float e = q; Prop(e, i % 2 == 0 ? za : zb, 0, () => BoxC(0, 0, 0, 0.08f, 3.2f, 0.08f, DarkTimber, Side.Ring | Side.Top)); } Bulbs(new(a0 + 0.3f, 3.2f, i % 2 == 0 ? za : zb), new(a1 - 0.3f, 3.2f, i % 2 == 0 ? za : zb), 0.45f); }
        }
        else
        {
            // a loop around the lawn with something to do in the middle
            const float pw = 1.4f; float p0 = a0 + 1.4f, p1 = a1 - 1.4f, cwide = p1 - p0 - 2 * pw; Pave(p0, zg, p0 + pw, hd - 3, path, y); Pave(p1 - pw, zg, p1, hd - 3, path, y); Pave(p0, zg - pw, p1, zg, path, y); Pave(p0, hd - 3, p1, hd - 3 + pw, path, y); Pave(gx - 0.8f, hd - 3 + pw, gx + 0.8f, hd, path, y);
            if (deep > 14) Pave(p0 + pw, mid - 0.7f, p1 - pw, mid + 0.7f, path, y); Rigid(gx, mid); Disc(gx, mid, 0.086f, 2.6f, 16, path); Warped(); if (rich) Prop(gx, mid, 0, () => Fountain(1.3f)); else if (!poor) Gazebo(gx, mid, 1.9f, theme == 1 ? 0x8C5946u : roofCol); else Tree(gx, mid, 8, 11);
            for (int k = -1; k <= 1; k += 2) for (int j = 0; j < 2; j++) { float z = Mathf.Lerp(zg, hd - 3, j == 0 ? 0.22f : 0.78f), x = gx + k * cwide * 0.3f; Tree(x, z, 7, poor ? 9 : 12); if (cwide > 12 && !poor) Tree(gx + k * cwide * 0.12f, z + (j == 0 ? 2.6f : -2.6f), 4, 6); Bench(gx + k * (cwide / 2 - 0.6f), Mathf.Lerp(zg, hd - 3, j == 0 ? 0.38f : 0.62f), -k * 90); LampPost(gx + k * (cwide / 2 + pw + 0.4f), z, 2.7f); if (!poor) FlowerBed(gx + k * cwide * 0.24f, mid + (j == 0 ? -3.4f : 3.4f), 1.1f, R.Pick<uint>(0x9A5A66, 0xB08A3E, 0x7A6AA0)); }
            if (!poor && deep > 12) PicnicTable(gx + ds * cwide * 0.16f, zg + 2.4f, 8); if (v % 4 == 3 && W > 44) PlaySet(gx - ds * cwide * 0.2f, zg + 3.6f, false);
        }

        // gardens behind the homes, and the edge of the street
        float o0 = X_(g0) , o1 = X_(g1), h0 = MathF.Min(o0, o1), h1 = MathF.Max(o0, o1), room = a0 - cd - h0; foreach (float k in stackalloc[] { -1f, 1f }) { float e = k < 0 ? h0 : h1, inn = gx + k * (green / 2 + cd); if (room < 2.2f) continue; for (int i = 1; i < row; i++) { float z = z1 - slot * i; FenceWood(inn - k * 0.5f, z - 0.3f, e, z - 0.3f, 1.5f, 0x8A6B4A); if (room > 3 && (i + v) % 2 == 0) Tree((inn + e) / 2 + k * 0.4f, z - slot * 0.6f, 4.5f, 8); if (room > 3.4f && !poor && (i + v) % 3 == 0) TableSet((inn + e) / 2, z - slot * 0.3f, i % 2 == 0, R.Pick(AwningCols)); } }
        float ed = tight && side ? hw - 12f : hw - dw - 0.7f, s0 = MathF.Min(X_(-hw + 0.4f), X_(ed)), s1 = MathF.Max(X_(-hw + 0.4f), X_(ed)); void Edge(float a, float b) { if (b - a < 1) return; if (rich || theme == 1) Hedge(a, hd - 0.5f, b, hd - 0.5f, 0.6f, 0.8f); else if (poor) FenceSteel(a, hd - 0.2f, b, hd - 0.2f, 0.9f, 0x7E8486, 0.6f); else FencePicket(a, hd - 0.25f, b, hd - 0.25f); }
        Edge(s0, gx - 1.2f); Edge(gx + 1.2f, s1); if (!poor) Arbour(gx, hd - 1.1f); MailStand(gx - 2.2f, hd - 1.6f); FenceWood(hw - 0.1f, -hd + 0.12f, -hw + 0.1f, -hd + 0.12f, 1.7f, 0x8A6B4A); FenceWood(X_(-hw + 0.1f), -hd + 0.2f, X_(-hw + 0.1f), hd - 3f, 1.6f, 0x8A6B4A);
    }

    /// <summary>One small house of a court, facing local +z after turning. It has its own pivot, so courts fan out on bent lots. theme: 0 clapboard, 1 stucco and clay tile, 2 a mix, 3 white and black.</summary>
    void CottageAt(float x, float z, float yaw, float w, float d, int theme, int c0, uint roofCol, int idx, int floors)
    {
        Units++; Push(x, 0, z, yaw); Rigid(0, 0); bool poor = S.Wealth == 1, stucco = theme == 1 || theme == 2 && idx % 2 == 0; int kind = poor ? idx % 2 : (idx + Var) % 5; var h = PickHouseLook(S.Wealth); uint tone = stucco ? Sunny[(c0 + idx * 3) % Sunny.Length] : theme == 3 ? idx % 3 == 1 ? 0x55605Au : 0xD6D4CDu : Sidings[(c0 + idx * 5) % Sidings.Length];
        h.Wall = stucco ? M(Tex.Plaster, tone, true) : kind == 3 && theme != 3 ? M(Tex.Plank, tone) : M(Tex.Siding, tone, true); if (poor) h.Wall = h.Wall.Mul(0.86f); h.Corners = !stucco && kind != 3; h.Shutters = false; h.Roof = stucco ? M(Tex.ClayTile, theme == 1 ? roofCol : Clays[c0 % Clays.Length], true) : theme == 3 ? M(Tex.SeamRoof, 0x4A4F52) : M(Tex.Shingle, roofCol, true);
        h.Trim = theme == 3 ? M(Tex.Plain, 0x2F3336) : stucco ? M(Tex.Plain, 0x6E5440) : M(Tex.Plain, poor ? 0xBDB8AAu : 0xD6D3CAu); h.Casing = h.Trim; h.Frame = theme == 3 ? Trim.Black : stucco ? Trim.Brown : Trim.White; h.Eave = 0.38f; h.Y0 = 0.42f; h.Win = stucco ? Fac.WinCasement : Fac.WinSash; h.DoorCol = R.Pick(DoorCols);
        float hx = w / 2, porch = 1.7f, front = d / 2 - porch, turn = idx % 2 == 0 ? 1 : -1, doorX = turn * hx * 0.36f; bool gableFront = floors == 2 || kind is 0 or 3; float pitch = stucco ? 0.45f : poor ? 0.5f : floors == 2 ? 0.9f : kind == 4 ? 0.7f : R.F(0.85f, 1.05f); char roof = kind == 4 && floors == 1 ? 'H' : 'G';
        var vols = new List<Vol> { new(-hx, hx, -d / 2, front, floors, roof, !gableFront, pitch) { Fh = 2.6f, HasDoor = true, DoorX = doorX, Sides = true } }; HouseVol(vols, 0, h); float ye = vols[0].Eaves(h.Y0);
        Push(0, 0, front); Door(doorX, h.Y0, 0.95f, 2.05f, h.DoorCol, h.Trim); float a = kind == 1 && w > 5 ? MathF.Min(doorX - 1.3f, doorX + 1.3f) : -hx + 0.1f, b = kind == 1 && w > 5 ? doorX + 1.3f : hx - 0.1f; a = MathF.Max(a, -hx + 0.1f); b = MathF.Min(b, hx - 0.1f); Porch(a, b, porch - 0.05f, h.Y0 - 0.03f, h.Y0 + 2.3f, stucco ? Conc : M(Tex.Plank, 0x8C7A66), stucco ? h.Wall.Unpainted() : h.Trim, h.Roof, h.Trim, !poor && !stucco, doorX, false, stucco ? 0.32f : 0.15f);
        if (!poor) { var s = To; To &= Lod.Near; BoxC(-doorX, h.Y0 + 0.02f, 0.75f, 0.55f, 0.4f, 0.5f, Timber); BoxC(-doorX, h.Y0 + 0.42f, 0.55f, 0.55f, 0.5f, 0.07f, Timber); To = s; } Pop();
        if (!gableFront && roof == 'G' && !poor && !stucco && w > 5.5f) Dormer(0, front - 1f, ye + pitch * 1f + 0.05f, 1.7f, 1.1f, 0.9f, 2f, h.Wall, h.Roof, h.Trim, h.Win, h.Frame); if ((idx + Var) % 3 != 1) Chimney(-turn * hx * 0.5f, -d * 0.2f, ye, ye + (gableFront ? hx : d / 2) * pitch * 0.8f + 0.7f, 0.6f, 0.6f, stucco ? 0xB9A486u : 0x8E5140u);
        PlantBed(-hx, hx, front, doorX, porch, S.Wealth); Box2Ground(vols); Pave(doorX - 0.45f, front + porch - 0.1f, doorX + 0.45f, d / 2 + 1.5f, Slabs, 0.084f); Pop(); Warped();
    }
}
