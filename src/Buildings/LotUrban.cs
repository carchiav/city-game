using System;
using Godot;

namespace CityGame;

// Street-wall residential buildings: row houses, walk-ups, slabs and towers. Everything here bends with the lot.
sealed partial class Lot
{
    // ------------------------------------------------------------ helpers for multi-storey blocks

    static readonly string[] ShopWords = { "CAFE", "BAKERY", "BOOKS", "PHARMACY", "FLORIST", "HARDWARE", "GROCERY", "BARBER", "DELI", "RECORDS", "BIKES", "TAILOR", "PIZZA", "NOODLES", "OPTICIAN", "TOYS", "SHOES", "FASHION", "JEWELLER", "GALLERY", "TEA ROOM", "LAUNDRY", "PHONES", "PETS", "GIFTS", "FURNITURE" };
    static readonly string[] MallWords = { "MARKET", "ELECTRONICS", "SPORTS", "FURNITURE", "GROCERY", "KITCHENS" };
    static readonly string[] StudioWords = { "GALLERY", "BIKES", "TAILOR", "RECORDS", "FLORIST", "CAFE", "BARBER", "BOOKS" };
    /// <summary>The word on the first shop sign of a variant; names use it too so they match.</summary>
    public static string ShopWord(Look look, int variant, int i = 0) => look switch
    {
        Look.StripMall => i == 0 ? MallWords[variant % 6] : ShopWords[(variant * 5 + i * 7) % ShopWords.Length],
        Look.LiveWork => StudioWords[(variant + i * 3) % StudioWords.Length],
        _ => ShopWords[(variant * 5 + (int)look * 3 + i * 7) % ShopWords.Length]
    };

    /// <summary>Light on the last quad at night: at its bottom edge and at its top edge (0..1).</summary>
    void Glow(float bottom, float top)
    {
        for (int l = 0; l < 2; l++)
        {
            if ((To & (Lod)(1 << l)) == 0) continue;
            var b = l == 0 ? Near : Far; int i = (b.Verts - 4) * 4 + 3; if (i < 0) continue;
            byte g0 = (byte)(bottom * 255), g1 = (byte)(top * 255); b.C2[i] = g0; b.C2[i + 4] = g0; b.C2[i + 8] = g1; b.C2[i + 12] = g1;
        }
    }

    static Vector3 V3(Vector2 p, float y = 0) => new(p.X, y, p.Y);

    /// <summary>Vertical fins or pilasters on every bay line of a footprint. Near only.</summary>
    void Fins(Vector2[] p, float y0, float y1, float bayW, float depth, float width, Mat m, int every = 1)
    {
        var s = To; To &= Lod.Near;
        for (int e = 0; e < p.Length; e++)
        {
            Vector3 a = V3(p[e]), b = V3(p[(e + 1) % p.Length]); float len = (b - a).Length(); if (len < bayW * 0.55f) continue;
            int n = Math.Max(1, (int)MathF.Round(len / bayW)); Push(OnWall(a, b));
            for (int i = 0; i <= n; i += every)
            {
                float x = Math.Clamp(len * i / n, width / 2, len - width / 2);
                Box(x - width / 2, y0, 0, x + width / 2, y1, depth, m, Side.Front | Side.Left | Side.Right | (depth > 0.25f ? Side.Top : 0));
            }
            Pop();
        }
        To = s;
    }

    /// <summary>Projecting slab edges at every nth floor. Near only.</summary>
    void SlabEdges(Vector2[] p, float y0, float fh, int floors, int every, float outBy, float h, Mat m)
    {
        var s = To; To &= Lod.Near; for (int f = every; f < floors; f += every) Band(p, y0 + f * fh - h / 2, y0 + f * fh + h / 2, outBy, m); To = s;
    }

    /// <summary>Modelled sills and lintels for one wall whose windows come from the shader.</summary>
    void Sills(Vector3 a, Vector3 b, float y0, float fh, int floors, float bayW, Fac style, Mat m, bool lintels = true)
    {
        var s = To; To &= Lod.Near; var t = FacadeStyles.Rect(style); float len = new Vector2(b.X - a.X, b.Z - a.Z).Length(); int bays = Math.Max(1, (int)MathF.Round(len / bayW)); float bw = len / bays;
        Push(OnWall(a, b));
        for (int f = 0; f < floors; f++)
            for (int i = 0; i < bays; i++)
            {
                float x0 = (i + t.X) * bw, x1 = (i + t.Y) * bw, ys = y0 + (f + t.Z) * fh, yt = y0 + (f + t.W) * fh;
                Box(x0 - 0.08f, ys - 0.1f, 0, x1 + 0.08f, ys, 0.11f, m, Side.Front | Side.Top | Side.Bottom);
                if (lintels) Box(x0 - 0.12f, yt, 0, x1 + 0.12f, yt + 0.2f, 0.05f, m, Side.Front | Side.Top | Side.Bottom);
            }
        Pop(); To = s;
    }

    /// <summary>Stepped cornice; dentils on the first edge only.</summary>
    void Cornice(Vector2[] p, float y, float size, Mat m, bool dentils)
    {
        var s = To; To &= Lod.Near;
        Band(p, y - size * 1.1f, y - size * 0.6f, size * 0.25f, m); Band(p, y - size * 0.35f, y, size * 0.8f, m);
        if (dentils)
        {
            float len = (p[1] - p[0]).Length(); Push(OnWall(V3(p[0]), V3(p[1]))); int n = (int)(len / 0.55f);
            for (int i = 0; i < n; i++) { float x = (i + 0.5f) * len / n; Box(x - 0.11f, y - size * 0.62f, 0, x + 0.11f, y - size * 0.35f, size * 0.62f, m, Side.Front | Side.Left | Side.Right); }
            Pop();
        }
        To = s;
    }

    /// <summary>Canted bay window over several floors, in a wall frame.</summary>
    void BayStack(float cx, float w, float d, float y0, float fh, int floors, Mat wall, Fac style, Trim frame, Mat trim, Mat roof)
    {
        float x0 = cx - w / 2, x1 = cx + w / 2, c = d * 0.75f, y1 = y0 + floors * fh; var f = wall.Facade(style, frame); f.Floor = fh;
        Vector2[] q = { new(x0, 0), new(x0 + c, d), new(x1 - c, d), new(x1, 0) };
        for (int i = 0; i < 3; i++)
        {
            float len = (q[i + 1] - q[i]).Length(); int n = Math.Max(1, (int)MathF.Round(len / 2f)); f.Bay = len / n;
            Quad(V3(q[i], y0), V3(q[i + 1], y0), V3(q[i + 1], y1), V3(q[i], y1), f, new(i * 3, 0), new(i * 3 + n, floors), 0);
        }
        Span<Vector3> t = stackalloc Vector3[4]; for (int i = 0; i < 4; i++) t[i] = V3(q[i], y1 + 0.02f); Poly(t, roof);
        var s = To; To &= Lod.Near;
        for (int i = 0; i < 4; i++) t[i] = V3(q[3 - i], y0); Poly(t, trim, 0.5f);
        for (int k = 0; k <= floors; k++)
            for (int i = 0; i < 3; i++)
            {
                var e = q[i + 1] - q[i]; var n = new Vector2(-e.Y, e.X).Normalized() * 0.08f; float a = y0 + k * fh - 0.12f, b = a + (k == floors ? 0.35f : 0.24f);
                Quad(V3(q[i] + n, a), V3(q[i + 1] + n, a), V3(q[i + 1] + n, b), V3(q[i] + n, b), trim); Quad(V3(q[i] + n, b), V3(q[i + 1] + n, b), V3(q[i + 1], b), V3(q[i], b), trim);
            }
        To = s;
    }

    /// <summary>Iron fire escape in a wall frame.</summary>
    void FireEscape(float cx, float y0, float fh, int floors)
    {
        var s = To; To &= Lod.Near; const float w = 2.6f, d = 1.05f; var m = M(Tex.Plain, 0x2B2D2F);
        for (int f = 0; f < floors; f++)
        {
            float y = y0 + f * fh; Box(cx - w / 2, y - 0.07f, 0, cx + w / 2, y, d, m, Side.All & ~Side.Back); Railing(new(cx - w / 2, y, d - 0.03f), new(cx + w / 2, y, d - 0.03f), 0.95f, m, 0.42f);
            for (int k = -1; k <= 1; k += 2) Bar(new(cx + k * (w / 2 - 0.03f), y + 0.95f, 0), new(cx + k * (w / 2 - 0.03f), y + 0.95f, d), 0.04f, 0.04f, m);
            if (f < floors - 1) { float q = f % 2 == 0 ? 1 : -1; for (int k = 0; k < 2; k++) Bar(new(cx - q * w * 0.36f, y, d * 0.35f + k * 0.42f), new(cx + q * w * 0.36f, y + fh, d * 0.35f + k * 0.42f), 0.05f, 0.14f, m); }
        }
        Bar(new(cx - w * 0.3f, y0, d * 0.5f), new(cx - w * 0.3f, y0 - 2f, d * 0.5f), 0.3f, 0.05f, m); To = s;
    }

    /// <summary>Paved strip between the building and the road, warm where shop light falls on it.</summary>
    void Forecourt(float zBuilding, Mat m, float light)
    {
        if (hd - zBuilding < 0.05f) return;
        Quad(new(-hw, 0.075f, hd), new(hw, 0.075f, hd), new(hw, 0.075f, zBuilding), new(-hw, 0.075f, zBuilding), m); Glow(light * 0.35f, light);
    }

    static Vector2[] Notched(float x0, float z0, float x1, float z1, float c) => new Vector2[]
        { new(x0 + c, z1), new(x1 - c, z1), new(x1 - c, z1 - c), new(x1, z1 - c), new(x1, z0 + c), new(x1 - c, z0 + c), new(x1 - c, z0), new(x0 + c, z0), new(x0 + c, z0 + c), new(x0, z0 + c), new(x0, z1 - c), new(x0 + c, z1 - c) };

    // ------------------------------------------------------------ row houses

    enum Terrace { Brownstone, Georgian, Painted, Mansard, Modern }

    void RowHouse()
    {
        int n = Math.Max(1, (int)MathF.Round(W / 8f)), floors = Math.Clamp(BuildingFactory.Floors(S.Look, S.Stage) + StepUp[(Var * 2 + 1) % 7], 2, 4), v = Var; const float fh = 3.05f;
        float uw = W / n, fs = Math.Min(2.6f + (D > 26 ? 0.8f : 0), D * 0.14f), zF = hd - fs, bd = Math.Clamp(D * 0.42f, 9f, 12f), zB = zF - bd;
        var kind = v switch { 0 or 6 => Terrace.Brownstone, 1 or 5 => Terrace.Georgian, 2 or 7 => Terrace.Painted, 3 => Terrace.Mansard, _ => Terrace.Modern };
        Base(Lawn, 0x86827A); uint rowBrick = R.Pick(Bricks); var roof = M(Tex.Shingle, R.Pick(Shingles)); float y0 = kind switch { Terrace.Brownstone => 1.15f, Terrace.Modern => 0.12f, _ => 0.55f }, ye = y0 + floors * fh;
        for (int i = 0; i < n; i++)
        {
            float x0 = -hw + i * uw, x1 = x0 + uw, cx = (x0 + x1) / 2; bool flip = (i + v / 2) % 2 == 1, last = i == n - 1;
            Mat wall = kind switch
            {
                Terrace.Brownstone => M(Tex.Brick, R.Pick<uint>(0x6E4A40, 0x7E5648, 0x7E5144, 0x6A5A50, 0x8F6E5A)),
                Terrace.Georgian => v == 1 ? M(Tex.Brick, rowBrick) : M(Tex.Plaster, R.Pick<uint>(0xCFC6B0, 0xD2CFC6)),
                Terrace.Painted => v == 2 ? M(Tex.Siding, R.Pick(Sidings), true) : M(Tex.Plaster, R.Pick<uint>(0xB98870, 0xA0AE98, 0xC6B384, 0x8A9FAC, 0xCFC6B4, 0xB08982), true),
                Terrace.Mansard => M(Tex.Ashlar, 0xBAB09B),
                _ => M(Tex.Brick, R.Pick<uint>(0x5E5752, 0x80695B, 0xADA08D))
            };
            Mat trim = kind == Terrace.Brownstone ? M(Tex.Plain, R.Pick<uint>(0x5B4A3E, 0xC0B7A1, 0x3B4A44)) : kind == Terrace.Modern ? M(Tex.Plain, 0x2F3336) : M(Tex.Plain, 0xCFCCC3);
            Trim ft = kind == Terrace.Modern ? Trim.Black : Trim.White; Fac win = kind switch { Terrace.Georgian => Fac.WinColonial, Terrace.Modern => Fac.WinPicture, _ => Fac.WinSash };
            int bays = kind == Terrace.Modern ? 2 : uw > 7.2f ? 3 : 2; float bw = uw / bays, doorX = flip ? uw - bw / 2 : bw / 2;
            UnitFront(x0, x1, zF, y0, fh, floors, bays, wall, ft, kind == Terrace.Brownstone ? M(Tex.Ashlar, 0x7A6455) : Conc);
            Push(OnWall(new(x0, 0, zF), new(x1, 0, zF))); var lod = To; To &= Lod.Near;
            float bayC = flip ? bw * (bays == 3 ? 1f : 0.5f) : uw - bw * (bays == 3 ? 1f : 0.5f), bayW = MathF.Min(bays == 3 ? bw * 1.7f : bw * 0.95f, 3.2f); bool bay = kind is Terrace.Brownstone or Terrace.Painted && (i + v) % 3 != 2; int bayFl = Math.Max(1, kind == Terrace.Brownstone ? floors - 1 : Math.Min(2, floors));
            for (int f = 0; f < floors; f++)
                for (int b = 0; b < bays; b++)
                {
                    float u = (b + 0.5f) * bw, y = y0 + f * fh; if (f == 0 && (kind == Terrace.Modern || MathF.Abs(u - doorX) < 0.3f)) continue; if (bay && f < bayFl && MathF.Abs(u - bayC) < bayW / 2 + 0.4f) continue;
                    if (kind == Terrace.Modern)
                    {
                        Window(u, y + 0.35f, bw * 0.66f, 2.1f, win, ft, trim); if ((f + b + v) % 3 == 0) Railing(new(u - bw * 0.4f, y + 0.25f, 0.25f), new(u + bw * 0.4f, y + 0.25f, 0.25f), 1f, Black, 0.16f); continue;
                    }
                    float h = f == floors - 1 && floors > 2 ? 1.35f : 1.75f; Window(u, y + 0.75f, 1.05f, h, win, ft, trim);
                    if (kind is Terrace.Brownstone or Terrace.Mansard) Box(u - 0.72f, y + 0.87f + h, 0, u + 0.72f, y + 1.05f + h, 0.2f, trim, Side.Front | Side.Top | Side.Bottom | Side.Left | Side.Right);
                }
            To = lod; if (bay) BayStack(bayC, bayW, 0.95f, y0 - 0.1f, fh, bayFl, wall, Fac.HouseTall, ft, trim, M(Tex.SeamRoof, 0x5C6466)); To = lod & Lod.Near;
            if (kind == Terrace.Modern)
            {
                To = lod; GarageDoor(flip ? uw * 0.36f : uw * 0.64f, 0.08f, 2.7f, 2.3f, 0x4A4C4F, trim); To = lod & Lod.Near;
                Box(0, 2.62f, 0, uw, 2.8f, 0.5f, trim, Side.Front | Side.Top | Side.Bottom); Door(flip ? uw - 0.95f : 0.95f, 0.12f, 1.0f, 2.2f, 0x4A3323, trim);
            }
            else Stoop(doorX, y0, kind == Terrace.Brownstone ? M(Tex.Ashlar, 0x7A6455) : Conc, trim, ft);
            BoxC(flip ? 0.12f : uw - 0.12f, 0.1f, 0.06f, 0.1f, ye - 0.2f, 0.1f, trim, Side.Front | Side.Left | Side.Right); // downpipe
            To = lod; Pop();

            Wall(new(x1, 0, zB), new(x0, 0, zB), ye, wall.Facade(kind == Terrace.Modern ? Fac.SlabPunched : Fac.BrickSash, ft), uw / 2, floors);
            // rear wing, narrower and a floor lower than the house
            bool ell = zB + hd > 8 && kind != Terrace.Modern; float ex0 = flip ? x0 + 0.05f : x1 - uw * 0.5f, ex1 = flip ? x0 + uw * 0.5f : x1 - 0.05f; if (ell) { var fp = Rect(ex0, zB - 3.4f, ex1, zB + 0.02f); float h = y0 + (floors - 1) * fh; Walls(fp, 0, h, wall.Mul(0.94f).Facade(Fac.BrickSash, ft), 2.9f, floors - 1); FlatRoof(fp, h, 0.35f, Roofing, wall, Conc, 0.2f); }
            TerraceRoof(kind, x0, x1, zB, zF, ye, wall, roof, trim, ft, flip, last, floors > 2 || v == 1);
            // front garden
            if (kind == Terrace.Modern) { Pave(x0, zF, x1, hd, Setts, 0.075f); Spots.Add(new(new(x0 + (flip ? uw * 0.36f : uw * 0.64f), 0.08f, hd - 0.4f), Vector3.Back)); }
            else FrontPlot(x0, x1, zF, x0 + doorX, flip, kind == Terrace.Brownstone ? 0 : kind == Terrace.Georgian ? 1 : 2, wall);
            BackPlot(x0, x1, zB, last, ell ? (flip ? x1 - uw * 0.25f : x0 + uw * 0.25f) : cx); Bin(flip ? x0 + 0.5f : x1 - 0.5f, zF + 0.6f);
        }
        // end walls
        var end = kind switch { Terrace.Mansard => M(Tex.Plaster, 0xBAB09B), Terrace.Painted => M(Tex.Plaster, 0xC6BDAC), Terrace.Georgian when v == 5 => M(Tex.Plaster, 0xCFC9BA), _ => M(Tex.Brick, rowBrick) };
        EndWalls(zB, zF, y0, ye, floors, end); if (kind == Terrace.Georgian) { To = Lod.Far; EndGables(zB, zF, ye, 0.62f, end); To = Lod.Both; }
    }

    /// <summary>Front wall of one terrace unit: plain near (windows are modelled), window grid far.</summary>
    void UnitFront(float x0, float x1, float z, float y0, float fh, int floors, int bays, Mat wall, Trim frame, Mat plinth)
    {
        var lod = To; float ye = y0 + floors * fh; To = lod & Lod.Near;
        Quad(new(x0, 0, z), new(x1, 0, z), new(x1, ye, z), new(x0, ye, z), wall, 1, 0.8f); Push(OnWall(new(x0, 0, z), new(x1, 0, z))); Box(0, 0, 0, x1 - x0, y0 - 0.05f, 0.07f, plinth, Side.Front | Side.Top); Pop();
        To = lod & Lod.Far;
        if (To != 0)
        {
            var m = wall.Facade(Fac.HouseTall, frame); m.Bay = (x1 - x0) / bays; m.Floor = fh; int g = R.I(6);
            Quad(new(x0, y0, z), new(x1, y0, z), new(x1, ye, z), new(x0, ye, z), m, new(g, 0), new(g + bays, floors), 0, 1, 0.8f); Quad(new(x0, 0, z), new(x1, 0, z), new(x1, y0, z), new(x0, y0, z), wall);
        }
        To = lod;
    }

    /// <summary>Party walls on both lot lines.</summary>
    void EndWalls(float zB, float zF, float y0, float ye, int floors, Mat m)
    {
        for (int k = -1; k <= 1; k += 2) { Vector3 a = new(k * hw, 0, k > 0 ? zF : zB), b = new(k * hw, 0, k > 0 ? zB : zF); Wall(a, b, y0, m); Blind(a with { Y = y0 }, b with { Y = y0 }, ye, m, Fac.BrickSash, Trim.White, 3.4f, floors); }
    }
    void EndGables(float zB, float zF, float ye, float pitch, Mat m)
    {
        float zc = (zF + zB) / 2, yr = ye + (zF - zB) / 2 * pitch; Tri(new(hw, ye, zF), new(hw, ye, zB), new(hw, yr, zc), m); Tri(new(-hw, ye, zB), new(-hw, ye, zF), new(-hw, yr, zc), m);
    }

    /// <summary>Front door with a fanlight, hood, stone steps and handrails, in a wall frame.</summary>
    void Stoop(float doorX, float y0, Mat stone, Mat trim, Trim ft)
    {
        Door(doorX, y0, 1.05f, 2.15f, R.Pick(DoorCols), trim); Pane(doorX - 0.5f, y0 + 2.34f, doorX + 0.5f, y0 + 2.75f, 0.03f, Fac.WinSmall, ft); Box(doorX - 0.85f, y0 + 2.8f, 0, doorX + 0.85f, y0 + 3.0f, 0.45f, trim, Side.All);
        Box(doorX - 0.75f, 0, 0, doorX + 0.75f, y0 - 0.02f, 0.7f, stone, Side.Front | Side.Left | Side.Right | Side.Top); Steps(doorX, 0.7f, 1.35f, y0 - 0.02f, stone, 0.27f);
        if (y0 < 0.8f) return;
        for (int k = -1; k <= 1; k += 2)
        {
            float x = doorX + k * 0.7f; Bar(new(x, y0 + 0.85f, 0), new(x, y0 + 0.85f, 0.75f), 0.05f, 0.05f, Black); Bar(new(x, y0 + 0.85f, 0.7f), new(x, 0.95f, 2.3f), 0.05f, 0.05f, Black);
            BoxC(x, 0, 2.3f, 0.07f, 1f, 0.07f, Black); BoxC(x, y0, 0.7f, 0.07f, 0.85f, 0.07f, Black);
        }
    }

    void TerraceRoof(Terrace kind, float x0, float x1, float zB, float zF, float ye, Mat wall, Mat roof, Mat trim, Trim ft, bool flip, bool last, bool dormers)
    {
        float cx = (x0 + x1) / 2, uw = x1 - x0, bd = zF - zB; var fp = Rect(x0, zB, x1, zF); var lod = To;
        switch (kind)
        {
            case Terrace.Brownstone:
                FlatRoof(fp, ye, 0.55f, Roofing, wall, trim); To &= Lod.Near; Push(OnWall(new(x0, 0, zF), new(x1, 0, zF)));
                Box(0.02f, ye - 0.15f, 0, uw - 0.02f, ye + 0.62f, 0.16f, trim, Side.Front | Side.Bottom); Box(0, ye + 0.45f, 0, uw, ye + 0.68f, 0.55f, trim, Side.All);
                int br = (int)(uw / 0.75f); for (int b = 0; b <= br; b++) { float q = 0.1f + b * (uw - 0.2f) / br; Box(q - 0.07f, ye + 0.02f, 0.1f, q + 0.07f, ye + 0.45f, 0.46f, trim, Side.Front | Side.Left | Side.Right); }
                Pop(); To = lod; Chimney(flip ? x0 + 0.4f : x1 - 0.4f, zF - bd * 0.6f, ye, ye + 1.9f, 0.7f, 1.4f, 0x7A4A3C); if (R.Chance(0.5f)) RoofGarden(cx, ye, zF - bd * 0.42f, uw - 2.6f, 3.6f); else { AcUnit(cx, ye, zB + 2.4f, 1.3f, 0.9f, 1f); To &= Lod.Near; BoxC(cx, ye, zF - bd * 0.45f, 1.1f, 0.4f, 1.6f, M(Tex.Plain, 0x9DB4BF)); To = lod; } break;
            case Terrace.Georgian:
                RowRoof(x0, x1, zB, zF, ye, 0.62f, roof, trim); if (dormers) Dormer(cx, zF - 1.5f, ye + 1.5f * 0.62f + 0.1f, 1.5f, 1.35f, 0.7f, 2.8f, M(Tex.Plain, 0x7E8588), roof, trim, Fac.WinSash, ft);
                PartyWall(x0, zB, zF, ye, 0.62f, wall); if (last) PartyWall(x1 - 0.2f, zB, zF, ye, 0.62f, wall); Chimney(x0 + 0.45f, (zF + zB) / 2, ye, ye + bd / 2 * 0.62f + 1.5f, 0.75f, 1.7f, 0x7A4A3C); break;
            case Terrace.Painted:
                GableRoof(x0, x1, zB, zF, ye, 0.95f, false, roof, trim, wall, 0.02f, 0.4f, false); Push(cx, 0, zF); Window(0, ye + 0.5f, 1.1f, 1.4f, Fac.WinSash, ft, trim); Pop(); Chimney(x0 + 0.7f, zB + 2f, ye, ye + 3.4f, 0.7f, 0.7f, 0x7A4A3C); break;
            case Terrace.Mansard:
                Mansard(x0, x1, zB, zF, ye, M(Tex.Shingle, 0x4A5058), trim); To &= Lod.Near; Push(OnWall(new(x0, 0, zF), new(x1, 0, zF))); Box(0, ye - 0.25f, 0, uw, ye + 0.05f, 0.5f, trim, Side.All); Pop(); To = lod;
                for (int b = 0; b < 2; b++) Dormer(x0 + uw * (b + 0.5f) / 2, zF - 0.25f, ye + 0.45f, 1.35f, 1.6f, 0.55f, 1.4f, trim, M(Tex.SeamRoof, 0x5C6466), trim, Fac.WinSash, ft); Chimney(x0 + 0.4f, zF - bd * 0.5f, ye + 1f, ye + 4.2f, 0.7f, 1.6f, 0x9A8C78); break;
            default:
                FlatRoof(fp, ye, 0.4f, Roofing, wall, trim); LiftHouse(cx, ye, zB + 2.2f, 3f, 2.4f, 3f, wall); To &= Lod.Near; Railing(new(x0 + 0.4f, ye + 0.35f, zF - 0.3f), new(x1 - 0.4f, ye + 0.35f, zF - 0.3f), 0.8f, Black, 0.2f);
                Flat(x0 + 0.6f, zF - 4f, x1 - 0.6f, zF - 0.5f, ye + 0.05f, M(Tex.Plank, 0x8C7258)); To = lod; TableSet2(cx, ye + 0.05f, zF - 2.4f); break;
        }
    }

    /// <summary>Small garden between a terrace unit and the pavement. edge: 0 iron railing, 1 hedge, 2 wall.</summary>
    void FrontPlot(float x0, float x1, float zF, float doorX, bool flip, int edge, Mat wall)
    {
        Pave(doorX - 0.75f, zF, doorX + 0.75f, hd, Slabs, 0.08f); Pave(x0, zF, doorX - 0.75f, hd, Bark, 0.074f); Pave(doorX + 0.75f, zF, x1, hd, Bark, 0.074f);
        float a = flip ? x0 + 0.15f : doorX + 0.85f, b = flip ? doorX - 0.85f : x1 - 0.15f;
        if (edge == 0) FenceSteel(a, hd - 0.12f, b, hd - 0.12f, 1f, 0x202224, 0.16f); else if (edge == 1) Hedge(a, hd - 0.4f, b, hd - 0.4f, 0.55f, 0.95f); else GardenWall(a, hd - 0.15f, b, hd - 0.15f, 0.7f, wall, Conc);
        for (int k = 0; k < 3; k++) Shrub(Mathf.Lerp(a + 0.5f, b - 0.5f, (k + 0.5f) / 3), hd - 1.1f - R.F(0, 0.4f), 0.35f, R.F(0.4f, 0.8f), R.Pick<uint>(0x4C6130, 0x3F5530, 0x6B7340));
    }
    /// <summary>Fenced back garden of a terrace unit.</summary>
    void BackPlot(float x0, float x1, float zB, bool last, float tx)
    {
        float d = zB + hd; if (d < 1.5f) return;
        FenceWood(x0, zB, x0, -hd + 0.1f, 1.7f, 0x8A6B4A); if (last) FenceWood(x1 - 0.05f, zB, x1 - 0.05f, -hd + 0.1f, 1.7f, 0x8A6B4A); FenceWood(x1, -hd + 0.15f, x0, -hd + 0.15f, 1.7f, 0x8A6B4A);
        if (d < 4) return;
        Pave(x0 + 0.3f, zB - 2.6f, x1 - 0.3f, zB, R.Chance(0.5f) ? Slabs : M(Tex.Plank, 0x8C7258), 0.08f); if (R.Chance(0.6f)) TableSet(tx, zB - 1.4f, R.Chance(0.4f), R.Pick(AwningCols));
        if (d > 7 && R.Chance(0.6f)) Shed(x1 - 1.6f, -hd + 1.6f, 0, 1.8f, 2f, 0x7A6248); if (R.Chance(0.7f)) Tree(x0 + 1.6f, -hd + R.F(1.5f, 3f), 4.5f, 8f);
    }
    void TableSet2(float x, float y, float z)
    {
        var s = Save(); To &= Lod.Near; Rigid(x, z, Fit.RigidTop); BoxC(x, y + 0.68f, z, 1.4f, 0.05f, 0.8f, Timber, Side.All); BoxC(x, y, z, 0.1f, 0.68f, 0.5f, DarkSteel, Side.Ring); BoxC(x - 1.1f, y, z, 0.5f, 0.45f, 0.5f, DarkTimber); BoxC(x + 1.1f, y, z, 0.5f, 0.45f, 0.5f, DarkTimber); Load(s);
    }

    /// <summary>Pitched roof over a terrace unit, ridge along the street, no side overhang so units join.</summary>
    void RowRoof(float x0, float x1, float z0, float z1, float y, float pitch, Mat roof, Mat trim)
    {
        float zc = (z0 + z1) / 2, r = (z1 - z0) / 2, e = 0.4f, th = 0.16f, ye = y - e * pitch, yr = y + r * pitch;
        Quad(new(x0, ye + th, z1 + e), new(x1, ye + th, z1 + e), new(x1, yr + th, zc), new(x0, yr + th, zc), roof); Quad(new(x1, ye + th, z0 - e), new(x0, ye + th, z0 - e), new(x0, yr + th, zc), new(x1, yr + th, zc), roof);
        var s = To; To &= Lod.Near; Box(x0, ye - 0.02f, z1, x1, ye + th, z1 + e, trim, Side.Front | Side.Bottom); Box(x0, ye - 0.02f, z0 - e, x1, ye + th, z0, trim, Side.Back | Side.Bottom);
        Box(x0, ye + 0.03f, z1 + e, x1, ye + 0.15f, z1 + e + 0.11f, trim, Side.Front | Side.Top | Side.Bottom); Box(x0, yr + th - 0.02f, zc - 0.13f, x1, yr + th + 0.06f, zc + 0.13f, roof.Mul(0.85f), Side.Front | Side.Back | Side.Top); To = s; Top = MathF.Max(Top, yr + th);
    }

    /// <summary>Fire wall that sticks out above the roof between two units.</summary>
    void PartyWall(float x, float z0, float z1, float y, float pitch, Mat m)
    {
        var s = To; To &= Lod.Near; float zc = (z0 + z1) / 2, r = (z1 - z0) / 2, h = 0.45f, yr = y + r * pitch + h, x1 = x + 0.2f;
        Quad(new(x, y + h - 0.1f, z1), new(x1, y + h - 0.1f, z1), new(x1, yr, zc), new(x, yr, zc), Conc); Quad(new(x1, y + h - 0.1f, z0), new(x, y + h - 0.1f, z0), new(x, yr, zc), new(x1, yr, zc), Conc);
        Span<Vector3> q = stackalloc Vector3[5] { new(x1, y - 0.2f, z1), new(x1, y - 0.2f, z0), new(x1, y + h - 0.1f, z0), new(x1, yr, zc), new(x1, y + h - 0.1f, z1) }; Poly(q, m);
        q[0] = new(x, y - 0.2f, z0); q[1] = new(x, y - 0.2f, z1); q[2] = new(x, y + h - 0.1f, z1); q[3] = new(x, yr, zc); q[4] = new(x, y + h - 0.1f, z0); Poly(q, m);
        Quad(new(x, y - 0.2f, z1), new(x1, y - 0.2f, z1), new(x1, y + h - 0.1f, z1), new(x, y + h - 0.1f, z1), m); Quad(new(x1, y - 0.2f, z0), new(x, y - 0.2f, z0), new(x, y + h - 0.1f, z0), new(x1, y + h - 0.1f, z0), m); To = s;
    }

    /// <summary>Steep slate slope front and back with a flat top. Sides stay vertical so neighbours join.</summary>
    void Mansard(float x0, float x1, float z0, float z1, float y, Mat slate, Mat trim)
    {
        const float h = 2.7f, inn = 0.95f; Quad(new(x0, y, z1), new(x1, y, z1), new(x1, y + h, z1 - inn), new(x0, y + h, z1 - inn), slate); Quad(new(x1, y, z0), new(x0, y, z0), new(x0, y + h, z0 + inn), new(x1, y + h, z0 + inn), slate);
        Flat(x0, z0 + inn, x1, z1 - inn, y + h, Roofing); Span<Vector3> p = stackalloc Vector3[4] { new(x1, y, z1), new(x1, y, z0), new(x1, y + h, z0 + inn), new(x1, y + h, z1 - inn) }; Poly(p, slate);
        p[0] = new(x0, y, z0); p[1] = new(x0, y, z1); p[2] = new(x0, y + h, z1 - inn); p[3] = new(x0, y + h, z0 + inn); Poly(p, slate);
        var s = To; To &= Lod.Near; Box(x0, y + h - 0.08f, z1 - inn - 0.1f, x1, y + h + 0.12f, z1 - inn + 0.12f, trim, Side.Front | Side.Top | Side.Back); To = s; Top = MathF.Max(Top, y + h + 0.1f);
    }

    /// <summary>Shared entrance of a block of flats: stone surround, glazed doors, canopy, steps.</summary>
    void FlatEntrance(float y0, Mat trim)
    {
        var s = To; To &= Lod.Near; Box(-1.25f, 0, 0, 1.25f, y0 + 3.0f, 0.22f, trim, Side.Front | Side.Left | Side.Right | Side.Top); Push(0, 0, 0.22f); Door(0, y0, 1.7f, 2.3f, 0, DarkSteel, true, true);
        Box(-1.5f, y0 + 2.75f, 0, 1.5f, y0 + 2.95f, 1.2f, DarkSteel, Side.All); BoxC(0, y0 + 2.7f, 0.6f, 0.5f, 0.05f, 0.3f, LampGlow, Side.All); Box(-1.2f, 0, 0, 1.2f, y0 - 0.02f, 0.9f, Conc, Side.Front | Side.Left | Side.Right | Side.Top); Steps(0, 0.9f, 2.2f, y0 - 0.02f, Conc); Pop(); To = s;
    }
    void RoofGarden(float x, float y, float z, float w, float d)
    {
        var s = Save(); Rigid(x, z, Fit.RigidTop); Flat(x - w / 2, z - d / 2, x + w / 2, z + d / 2, y + 0.06f, M(Tex.Plank, 0x8C7A66)); To &= Lod.Near;
        for (int i = 0; i < 4; i++) { float px = x + (i % 2 * 2 - 1) * (w / 2 - 0.9f), pz = z + (i / 2 * 2 - 1) * (d / 2 - 0.5f); BoxC(px, y, pz, 1.7f, 0.55f, 0.8f, M(Tex.Plain, 0x5C5E60), Side.NoBottom, Bark); Push(px, y + 0.5f, pz); Dome(0, 0, 0, 0.6f, 1.2f, 6, 2, Hedging); Pop(); }
        for (int k = -1; k <= 1; k += 2) BoxC(x + k * w * 0.32f, y, z, 0.12f, 2.5f, 0.12f, Timber, Side.Ring); BoxC(x, y + 2.5f, z, w * 0.72f, 0.12f, 1.6f, Timber, Side.All); BoxC(x, y + 0.4f, z, 1.6f, 0.08f, 0.9f, Timber, Side.All); Load(s);
    }

}
