using System;
using Godot;

namespace CityGame;

// The Santa Fe Depot of 1915, after the outline on the map and the survey in the Library of Congress (HABS CA-609).
sealed partial class Lot
{
    /// <summary>The front with the arch and the two towers looks at the street (in San Diego at the square on Broadway), the long hall runs back from it, tracks on the left. Lots up to 7.2 were wide and not deep: there the whole building lies sideways, its long side at the street.
    /// Wide enough, a lot brings tracks of its own; a narrow one (5 cells) stands beside real ones.</summary>
    void LmDepot()
    {
        Base(Slabs, 0x86827A); Rigid(0, 0); var wall = M(Tex.Plaster, 0xF0E9D9); var orn = M(Tex.Plaster, 0xDFD3B9); var clay = M(Tex.ClayTile, 0x9E5B42); var beam = M(Tex.Plank, 0x5A3D2A); var iron = M(Tex.Plain, 0x2E2C2A); var brick = M(Tex.Paver, 0x9C6A54); var stone = M(Tex.Paver, 0xB9AD98);
        var blue = M(Tex.Plain, 0x1F5497); var gold = M(Tex.Plain, 0xE0AC36); var green = M(Tex.Plain, 0x2F7D5C); var milk = M(Tex.Plain, 0xF2ECDC); var red = M(Tex.Plain, 0x7C4A38);
        bool lies = hw > hd; float w = hw, l = hd; if (lies) { Push(0, 0, 0, -90); (w, l) = (l, w); }
        bool tracks = w > 24; float cx = tracks ? w - 21 : 1, plaza = lies ? 13 : 16, f = l - plaza, back = -l + 0.6f; const float X = 18.5f, H = 8.9f, eave = 12.4f, pitch = 0.4f, Low = 6.1f; float hall0 = f - 58, lunch0 = hall0 - 18, bag1 = lunch0 - (lies ? 6.5f : 8.5f), stub = lies ? 0 : 11, bag0 = back + stub;
        Push(cx, 0, 0);
        void East(float x, float zc, Action a) { Push(x, 0, zc, 90); a(); Pop(); } void West(float x, float zc, Action a) { Push(x, 0, zc, -90); a(); Pop(); }
        void Cross(float x, float y, float r) { Push(x, y, 0.03f); Rnd2(r, gold); Push(0, 0, 0.03f); Rnd2(r * 0.86f, blue); Push(0, 0, 0.03f); NearA(() => { float a = r * 0.62f, b = r * 0.17f; Quad(new(-a, -b, 0), new(a, -b, 0), new(a, b, 0), new(-a, b, 0), milk); Quad(new(-b, -a, 0), new(b, -a, 0), new(b, a, 0), new(-b, a, 0), milk); }); Pop(); Pop(); Pop(); }
        void Half(float c, float y, float r, float z) { ArchPaneB(c, y, r * 2, y + 0.02f, r, z, Fac.WinArch, Trim.Brown, 6, 3, 20); NearA(() => { foreach (float s in new[] { -0.36f, 0.36f }) Box(c + s * r - 0.22f, y, z, c + s * r + 0.22f, y + r * 0.92f, z + 0.3f, orn, Side.Front | Side.Left | Side.Right); Box(c - r - 0.4f, y - 0.35f, z, c + r + 0.4f, y, z + 0.4f, orn, Side.All); }); }
        void Lamp(float x, float y, float z, float drop) { Bar(new(x, y, z), new(x, y - drop, z), 0.05f, 0.05f, iron); Cyl(x, z, y - drop - 0.6f, y - drop, 0.17f, 0.27f, 6, LampGlow); Cyl(x, z, y - drop, y - drop + 0.18f, 0.3f, 0.06f, 6, iron); }

        // ---- the front: a plain gable between the towers, and in it one arch as deep as a room
        Push(0, 0, f - 1); ArcadeA(-9.5f, 9.5f, 0, 13, 6, wall, 1, false, (0, 6.5f, 0, 5.6f)); ProfileA(new Vector2[] { new(-9.5f, 14.1f), new(-8.8f, 14.1f), new(0, 17.7f), new(8.8f, 14.1f), new(9.5f, 14.1f) }, 13, -0.9f, 0, wall, orn);
        RimB(0, 0, 13, 5.6f, 6.5f, 0, 0.5f, 0.3f, orn, 22); NearA(() => { RimB(0, 0, 14, 5.6f, 7, 0, 0.26f, 0.2f, blue, 22); RimB(0, 0, 14.5f, 5.6f, 7.25f, 0, 0.16f, 0.26f, gold, 22); for (int s = -1; s <= 1; s += 2) { Box(s * 7.4f - 0.95f, 0, 0, s * 7.4f + 0.95f, 1.5f, 0.42f, orn, Side.NoBottom); for (int i = 0; i < 6; i++) { float x = s * (7.6f + i * 0.32f); Bar(new(x, 13.15f + i * 0.02f, 0), new(x, 13.15f, 0.35f), 0.16f, 0.2f, orn); } } }); Cross(0, 14.7f, 1.05f);
        // in its shade five doors under arches, a half-round window over them, tiles as high as a man on both sides
        Push(0, 0, -5.95f); Quad(new(-6.5f, 0, 0), new(6.5f, 0, 0), new(6.5f, 12.2f, 0), new(-6.5f, 12.2f, 0), wall); Half(0, 6, 5.4f, 0.04f); for (int i = -2; i <= 2; i++) { float x = i * 2.45f; ArchPaneB(x, 0.08f, 1.75f, 3.1f, 0.87f, 0.05f, Fac.WinArch, Trim.Brown, 2, 3, 10); NearA(() => { RimB(x, 0, 1.75f, 3.1f, 0.87f, 0, 0.24f, 0.2f, orn); Box(x - 0.88f, 2.75f, 0.05f, x + 0.88f, 2.95f, 0.16f, beam); Box(x - 0.05f, 0.08f, 0.05f, x + 0.05f, 2.8f, 0.14f, beam); Box(x + 1.13f, 0, 0, x + 1.32f, 2.9f, 0.3f, orn); }); }
        NearA(() => { ZigTiles(-6.4f, 6.4f, 4.55f, 5.2f, 0.06f, 0.55f); Lamp(0, 11.9f, 3, 3.4f); HoopA(0, 7.9f, 3, 0.8f, 0.09f, 8, iron); }); Pop();
        NearA(() => { for (int s = -1; s <= 1; s += 2) { Push(s * 6.5f, 0, -3, s * -90); TilesD(-2.9f, 0, 2.9f, 2, 0.05f, 0.42f, 0x1F5497, 0xE0AC36, 0x2F7D5C, 0xF2ECDC); Box(-2.95f, 2, 0, 2.95f, 2.2f, 0.14f, orn); Pop(); } }); Quad(new(-6.5f, 0.085f, 0), new(6.5f, 0.085f, 0), new(6.5f, 0.085f, -6), new(-6.5f, 0.085f, -6), red); Pop();
        void ZigTiles(float x0, float x1, float y0, float y1, float z, float cell) { Quad(new(x0, y0, z), new(x1, y0, z), new(x1, y1, z), new(x0, y1, z), blue); int n = (int)MathF.Round((x1 - x0) / cell); float c = (x1 - x0) / n; for (int i = 0; i < n; i++) Tri(new(x0 + (i + 0.06f) * c, y0 + 0.06f, z + 0.03f), new(x0 + (i + 0.94f) * c, y0 + 0.06f, z + 0.03f), new(x0 + (i + 0.5f) * c, y1 - 0.06f, z + 0.03f), i % 2 == 0 ? gold : milk); }

        // ---- the towers: smooth shafts, an open belfry, a drum, and a dome of tiles in zigzags with a lantern of tiles
        uint[] zig = { 0x1F5497, 0x1F5497, 0xF2ECDC, 0xE0AC36, 0x2F7D5C, 0xE0AC36, 0xF2ECDC };
        uint Tile(float a, float v) { if (v < 0.07f) return 0xF2ECDC; if (v < 0.12f) return 0xE0AC36; float s = a * 8; s = MathF.Abs(s - MathF.Floor(s) - 0.5f) * 2; int k = (int)MathF.Floor(v * 11.5f - s * 2.6f + 21); return zig[k % 7]; }
        for (int s = -1; s <= 1; s += 2)
        {
            const float q = 4.5f; Push(s * 14, 0, f - q); var p = Rect(-q, -q, q, q); Walls(p, 0, 15.6f, wall); NearA(() => { Band(p, 0, 1.2f, 0.16f, orn, 0.1f, false); Band(p, 8.7f, 9, 0.12f, orn, 0.05f); }); CornB(p, 15.1f, 0.9f, 0.55f, orn, 1); Cap(Grow(p, 0.3f), 15.95f, orn);
            for (int k = 0; k < 4; k++)
            {
                if (k == (s > 0 ? 3 : 1)) continue; Push(0, 0, 0, k * 90); Push(0, 0, q); Cross(0, 12.4f, 1.15f); if (k != 2)
                {
                    ArchPaneB(0, 0.1f, 2.3f, 3.3f, 1.15f, 0.04f, Fac.WinArch, Trim.Brown, 2, 3); NearA(() => { RimB(0, 0, 2.3f, 3.3f, 1.15f, 0, 0.35f, 0.24f, orn); });
                    ArchPaneB(0, 6, 1.1f, 7.3f, 0.55f, 0.04f, Fac.WinDark, Trim.Brown, 1, 2, 8); NearA(() => { RimB(0, 6, 1.1f, 7.3f, 0.55f, 0, 0.24f, 0.18f, orn, 8); Box(-0.95f, 5.65f, 0, 0.95f, 6, 0.6f, orn, Side.All); for (int i = -2; i <= 2; i++) Bar(new(i * 0.2f, 6, 0.42f), new(i * 0.2f, 7.1f, 0.42f), 0.04f, 0.04f, iron); });
                }
                Pop(); Pop();
            }
            var bel = Rect(-3.6f, -3.6f, 3.6f, 3.6f); Walls(bel, 15.9f, 16.7f, orn); HoleRingB(bel, 16.7f, 21.5f, wall, 0.9f, 2.5f, 16.7f, 19.2f, 1.25f); Cap(bel, 21.5f, wall, true); Flat(-3.6f, -3.6f, 3.6f, 3.6f, 16.72f, orn);
            NearA(() => { for (int k = 0; k < 4; k++) { Push(0, 0, 0, k * 90); Push(0, 0, 3.6f); RimB(0, 16.7f, 2.5f, 19.2f, 1.25f, 0, 0.28f, 0.14f, orn); Railing(new(-1.2f, 16.7f, -0.3f), new(1.2f, 16.7f, -0.3f), 0.95f, iron, 0.2f); for (int e = -1; e <= 1; e += 2) { ColB(e * 2.05f, 0.3f, 16.7f, 21.1f, 0.2f, orn, 8); ColB(e * 3.05f, 0.3f, 16.7f, 21.1f, 0.2f, orn, 8); Box(e * 2.55f - 0.8f, 16.3f, 0, e * 2.55f + 0.8f, 16.7f, 0.62f, orn, Side.All); } Pop(); Pop(); } });
            CornB(bel, 21.2f, 0.95f, 0.7f, orn, 1); Cap(Grow(bel, 0.45f), 22.1f, orn); foreach (var (a, b) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) }) UrnB(a * 3.55f, 22.1f, b * 3.55f, 1.9f, orn);
            var oct = Ngon(0, 0, 3.35f, 8, 0.5f); Walls(oct, 22, 23.3f, wall); NearA(() => { ZigD(oct, 22.45f, 23.05f, 0.05f, blue, gold, 0.55f); }); Band(oct, 23.15f, 23.4f, 0.18f, orn, 0.4f); TileDomeB(0, 23.35f, 0, 3.2f, 0.94f, 80, 22, Tile);
            // the lantern
            Cyl(0, 0, 26.1f, 26.55f, 0.95f, 0.85f, 8, milk, true); Cyl(0, 0, 26.55f, 27.7f, 0.42f, 0.42f, 8, blue, false); NearA(() => { for (int i = 0; i < 8; i++) { float a = MathF.Tau * i / 8; Cyl(MathF.Sin(a) * 0.62f, MathF.Cos(a) * 0.62f, 26.55f, 27.7f, 0.09f, 0.09f, 5, i % 2 == 0 ? gold : milk, false); } }); Cyl(0, 0, 27.7f, 27.95f, 0.88f, 0.8f, 8, green, true); Dome(0, 27.95f, 0, 0.72f, 1, 10, 4, gold); Bar(new(0, 28.6f, 0), new(0, 29.6f, 0), 0.09f, 0.09f, iron); Pop();
        }

        // ---- the waiting hall: one long roof, round-headed windows under its eaves, the offices along the street side
        float hm = (hall0 + f - 7) / 2, hl = f - 7 - hall0; int nw = (int)MathF.Round(hl / 5.6f); float bay = hl / nw; var up = new (float, float, float, float, float)[nw]; for (int i = 0; i < nw; i++) up[i] = (-hl / 2 + (i + 0.5f) * bay, 2.7f, 8.7f, 9.9f, 1.35f);
        void High() { HoleWallB(-hl / 2, hl / 2, 0, eave, 0, wall, 0.5f, false, up); foreach (var (c, ww, yb, sp, ri) in up) { ArchPaneB(c, yb, ww, sp, ri, -0.4f, Fac.WinArch, Trim.Brown, 3, 2, 10); NearA(() => RimB(c, yb, ww, sp, ri, 0, 0.22f, 0.12f, orn)); } }
        East(H, hm, High); West(-H, hm, High); Box(-H, 0, hall0, H, eave, hall0 + 0.1f, wall, Side.Back); Box(-H, eave - 0.1f, f - 7.2f, H, eave, f - 1.9f, wall, Side.Left | Side.Right);
        GableRoof(-H, H, hall0, f - 1.9f, eave, pitch, false, clay, beam, wall, 1.1f, 0.45f, false); Push(0, 0, hall0, 180); Half(0, 11, 3.5f, 0.05f); Pop();
        NearA(() => { for (float z = hall0 + 0.7f; z < f - 9.6f; z += 1.2f) for (int s = -1; s <= 1; s += 2) Bar(new(s * H, eave + 0.05f, z), new(s * (H + 1.05f), eave - 0.36f, z), 0.18f, 0.26f, beam); });
        // offices: two low floors under a shed roof, arches below and small windows above
        float o1 = f - 9, ol = o1 - hall0, om = (o1 + hall0) / 2; int no = (int)MathF.Round(ol / 5.2f); var low = new (float, float, float, float, float)[no]; for (int i = 0; i < no; i++) low[i] = (-ol / 2 + (i + 0.5f) * ol / no, 3, 0.1f, 2.5f, 1.5f);
        East(X, om, () =>
        {
            HoleWallB(-ol / 2, ol / 2, 0, 6.65f, 0, wall, 0.5f, false, low); foreach (var (c, ww, yb, sp, ri) in low) { ArchPaneB(c, yb, ww, sp, ri, -0.42f, Fac.WinArch, Trim.Brown, 3, 3, 12); NearA(() => { RimB(c, 0, ww, sp, ri, 0, 0.26f, 0.14f, orn); foreach (float e in new[] { -0.95f, 0.95f }) { Pane(c + e - 0.55f, 4.9f, c + e + 0.55f, 6.05f, 0.04f, Fac.WinCasement, Trim.Brown); Box(c + e - 0.7f, 4.7f, 0, c + e + 0.7f, 4.9f, 0.25f, orn, Side.All); } }); }
            ShedRoof(-ol / 2 - 0.2f, ol / 2, -X + H, 0.9f, 6.5f, 8.2f, clay, beam, 0.22f, true); NearA(() => { for (float x = -ol / 2 + 0.5f; x < ol / 2; x += 1.2f) Bar(new(x, 6.6f, 0), new(x, 6.37f, 0.85f), 0.16f, 0.22f, beam); });
        });

        // ---- the lunch room: a house across the end of the hall, its gable at the street with three arches
        GableRoof(-H, X, lunch0, hall0, 7.4f, 0.4f, true, clay, beam, wall, 0.9f, 0.5f, false); Box(-H, 0, lunch0, X, 7.4f, hall0, wall, Side.Left | Side.Back); East(X, (lunch0 + hall0) / 2, () =>
        {
            HoleWallB(-9, 9, 0, 7.4f, 0, wall, 0.5f, false, (-5.4f, 4, 0.1f, 3, 2), (0, 4, 0.1f, 3, 2), (5.4f, 4, 0.1f, 3, 2)); foreach (float c in new[] { -5.4f, 0, 5.4f }) { ArchPaneB(c, 0.1f, 4, 3, 2, -0.42f, Fac.WinArch, Trim.Brown, 4, 3, 12); NearA(() => RimB(c, 0, 4, 3, 2, 0, 0.32f, 0.18f, orn, 12)); } NearA(() => Cross(0, 8.7f, 0.8f));
        });

        // ---- the carriage entrance, then the baggage hall with its freight doors
        float pm = (lunch0 + bag1) / 2, pw = lunch0 - bag1; East(X, pm, () => { float r = pw / 2 - 1.1f; HoleWallB(-pw / 2, pw / 2, 0, 6.6f, 0, wall, 0.9f, true, (0, r * 2, 0, 3.1f, Math.Min(r, 2.7f))); Box(-pw / 2, 6.6f, -1, pw / 2, 6.95f, 0.15f, clay, Side.All); NearA(() => { RimB(0, 0, r * 2, 3.1f, Math.Min(r, 2.7f), 0, 0.36f, 0.2f, orn, 14); Lamp(0, 5.7f, 0.5f, 0.5f); }); }); Quad(new(-H, 0.09f, lunch0), new(X, 0.09f, lunch0), new(X, 0.09f, bag1), new(-H, 0.09f, bag1), brick);
        float bl = bag1 - bag0, bm = (bag0 + bag1) / 2; int nb = Math.Max(2, (int)MathF.Round(bl / 5.6f)); var doors = new (float, float, float, float, float)[nb]; for (int i = 0; i < nb; i++) doors[i] = (-bl / 2 + (i + 0.5f) * bl / nb, 3.3f, 0.1f, 2.7f, 1.2f);
        void Freight(bool street) { HoleWallB(-bl / 2, bl / 2, 0, Low, 0, wall, 0.4f, false, doors); int i = 0; foreach (var (c, ww, yb, sp, ri) in doors) { if (street && i % 3 != 1) ArchPaneB(c, yb, ww, sp, ri, -0.34f, Fac.WinArch, Trim.Brown, 3, 3, 10); else { ArchPaneB(c, sp + 0.05f, ww, sp + 0.06f, ri - 0.06f, -0.33f, Fac.WinArch, Trim.Brown, 3, 1, 10); Quad(new(c - ww / 2, 0.1f, -0.34f), new(c + ww / 2, 0.1f, -0.34f), new(c + ww / 2, sp + 0.05f, -0.34f), new(c - ww / 2, sp + 0.05f, -0.34f), beam); } NearA(() => RimB(c, 0, ww, sp, ri, 0, 0.26f, 0.14f, orn)); i++; } }
        East(X, bm, () => Freight(true)); West(-H, bm, () => Freight(false)); Box(-H, 0, bag0, X, Low, bag1, wall, Side.Front | Side.Back); GableRoof(-H, X, bag0, bag1, Low, 0.36f, false, clay, beam, wall, 0.9f, 0.45f, false); Push((X - H) / 2, 0, bag0, 180); Half(0, 6.5f, 2.6f, 0.05f); if (stub > 0) foreach (float c in new[] { -8f, 0, 8 }) { ArchPaneB(c, 0.1f, 3.2f, 2.7f, 1.6f, 0.04f, Fac.WinArch, Trim.Brown, 3, 3, 10); NearA(() => RimB(c, 0, 3.2f, 2.7f, 1.6f, 0, 0.28f, 0.18f, orn)); } Pop(); Push((X - H) / 2, 0, bag1); Half(0, 6.5f, 2.6f, 0.05f); Pop();
        NearA(() => { for (float z = bag0 + 0.6f; z < bag1; z += 1.2f) Bar(new(X, Low + 0.05f, z), new(X + 0.85f, Low - 0.25f, z), 0.16f, 0.22f, beam); });

        // ---- the arcade beside the tracks, from the tower to the far end, one arch after the other
        void Arcade(float z0, float z1, float high, bool open)
        {
            float al = z1 - z0; int n = (int)MathF.Round(al / 5.2f); var b = new (float, float, float, float, float)[n]; for (int i = 0; i < n; i++) b[i] = (-al / 2 + (i + 0.5f) * al / n, 3.9f, 0, 2.7f, 1.95f);
            West(-X, (z0 + z1) / 2, () =>
            {
                HoleWallB(-al / 2, al / 2, 0, 5.4f, 0, wall, 0.85f, true, b); NearA(() => { foreach (var (c, ww, _, sp, ri) in b) { RimB(c, 0, ww, sp, ri, 0, 0.26f, 0.1f, orn, 8); Lamp(c, 5.2f, -4.6f, 1.3f); } });
                if (open) { Push(0, 0, -X + H, 180); HoleWallB(-al / 2, al / 2, 0, 5.4f, 0, wall, 0.85f, true, b); Pop(); GableRoof(-al / 2, al / 2, -X + H, 0, 5.4f, 0.36f, true, clay, beam, wall, 0.7f, 0.4f, false); }
                else { ShedRoof(-al / 2, al / 2, -X + H, 1, 5.25f, high, clay, beam, 0.22f, true); NearA(() => { for (float x = -al / 2 + 0.5f; x < al / 2; x += 1.2f) Bar(new(x, 5.35f, 0), new(x, 5.12f, 0.92f), 0.16f, 0.22f, beam); }); }
            }); Quad(new(-X, 0.088f, z1), new(-H, 0.088f, z1), new(-H, 0.088f, z0), new(-X, 0.088f, z0), red);
        }
        Arcade(lunch0, f - 9, 8, false); Arcade(bag0, lunch0, Low + 0.1f, false); if (stub > 0) Arcade(back, bag0, 0, true); Push(-13.7f, 0, back); HoleWallB(-4.8f, 4.8f, 0, 5.4f, 0.02f, wall, 0.7f, true, (0, 3.4f, 0, 2.7f, 1.7f)); Pop();
        West(-H, (hall0 + f - 9) / 2, () => { for (int i = -3; i <= 3; i++) { ArchPaneB(i * 6, 0.1f, 3.2f, 2.8f, 1.6f, 0.05f, Fac.WinDoor, Trim.Brown, 2, 2, 10); NearA(() => RimB(i * 6, 0, 3.2f, 2.8f, 1.6f, 0, 0.3f, 0.16f, orn)); } });

        // ---- the sign on the roof, blue on both sides
        float ry = eave + H * pitch; for (int s = 0; s < 2; s++) { Push(0, 0, hm, s == 0 ? 90 : -90); Box(-9.4f, ry + 0.7f, 0, 9.4f, ry + 4.1f, 0.14f, M(Tex.Plain, 0x1B4C93), Side.Front | Side.Top | Side.Left | Side.Right); NearA(() => { TextD("SANTA FE", 0, ry + 1.2f, 2.4f, 0.18f, Glow(0xF4F1E6)); for (int i = -3; i <= 3; i++) Bar(new(i * 3, ry - 0.6f, -0.05f), new(i * 3, ry + 4, -0.05f), 0.12f, 0.12f, iron); }); Pop(); }
        Pop();

        // ---- outside: platforms and tracks, palms, and the square with its fountain
        void Slab(float x0, float z0, float x1, float z1, float y, Mat m) => Flat(x0, z0, x1, z1, y, m); float wx = cx - X; Slab(-w + 0.3f, -l + 0.3f, wx, f - 9, 0.08f, tracks ? stone : brick); Slab(cx + X, -l + 0.3f, w - 0.3f, f, 0.08f, brick); Slab(-w + 0.3f, f - 9, w - 0.3f, l - 0.3f, 0.082f, brick);
        if (tracks)
        {
            float t0 = wx - 12.8f, zn = -l + 0.2f, zs = f - 4; Slab(t0 - 0.2f, zn, wx - 4.4f, zs, 0.1f, Pebbles); Box(wx - 4.6f, 0, zn, wx - 1.1f, 0.32f, zs - 4, Conc, Side.NoBottom, M(Tex.Concrete, 0xB2ADA2)); Box(-w + 0.4f, 0, zn, t0, 0.32f, zs - 4, Conc, Side.NoBottom, M(Tex.Concrete, 0xB2ADA2));
            NearA(() => { foreach (float x in new[] { wx - 6.6f, wx - 10.6f }) { for (float z = zn + 0.6f; z < zs; z += 1.4f) Box(x - 1.25f, 0.08f, z - 0.14f, x + 1.25f, 0.2f, z + 0.14f, DarkTimber); foreach (float r in new[] { -0.72f, 0.72f }) Box(x + r - 0.05f, 0.2f, zn, x + r + 0.05f, 0.34f, zs, Steel); Box(x - 1.3f, 0.1f, zs - 0.5f, x + 1.3f, 1.1f, zs, M(Tex.Plain, 0xC23A2C)); } Flat(wx - 4.5f, zn, wx - 4.05f, zs - 4, 0.335f, M(Tex.Plain, 0xE0B030)); Flat(t0 - 0.5f, zn, t0 - 0.05f, zs - 4, 0.335f, M(Tex.Plain, 0xE0B030)); });
            float px = -w + 2.1f; for (int s = -1; s <= 1; s += 2) { float c = -l + 60 * (lies ? 0.75f : 1) + s * 22; GableRoof(px - 1.4f, px + 1.4f, c - 14, c + 14, 3.8f, 0.32f, false, clay, beam, beam, 0.4f, 0.3f, false); NearA(() => { for (int i = 0; i < 7; i++) { float z = c - 13 + i * 4.33f; BoxC(px, 0.3f, z, 0.26f, 3.5f, 0.26f, iron, Side.Ring); Bar(new(px, 2.9f, z), new(px - 1.2f, 3.75f, z), 0.12f, 0.14f, iron); Bar(new(px, 2.9f, z), new(px + 1.2f, 3.75f, z), 0.12f, 0.14f, iron); } }); }
        }
        float mid = l - plaza / 2 - 0.5f, fr = lies ? 2.7f : 3.3f; NearA(() => { for (float x = -w + 3; x < w - 1; x += 4) Flat(x - 0.09f, f + 0.6f, x + 0.09f, l - 0.6f, 0.095f, orn); for (float z = f + 1.6f; z < l - 0.6f; z += 4) Flat(-w + 0.6f, z - 0.09f, w - 0.6f, z + 0.09f, 0.098f, orn); });
        Push(cx, 0, mid); var ob = Ngon(0, 0, fr, 8, 0.5f); Walls(ob, 0, 0.7f, orn); Band(ob, 0.6f, 0.75f, 0.12f, orn, 0.5f); Cap(Grow(ob, -0.4f), 0.73f, Pond); NearA(() => ZigD(ob, 0.12f, 0.52f, 0.03f, blue, gold, 0.43f)); LatheB(0, 0, 10, orn, (0.55f, 0.3f), (0.35f, 0.7f), (0.3f, 1.5f), (1.2f, 1.9f), (1.25f, 2.05f)); Cyl(0, 0, 1.95f, 1.97f, 1.15f, 1.15f, 10, orn, true, Pond); LatheB(0, 0, 8, orn, (0.2f, 1.9f), (0.15f, 2.6f), (0.55f, 2.8f), (0.57f, 2.9f)); Dome(0, 2.9f, 0, 0.28f, 1.4f, 6, 3, orn); Pop();
        // beds in rings of tile with a palm in each, benches of tile between them
        for (int s = -1; s <= 1; s += 2) for (int i = 0; i < 2; i++) { float x = cx + s * (9 + i * 8); if (MathF.Abs(x) > w - 2) continue; var bed = Rect(x - 1.7f, mid - 1.7f, x + 1.7f, mid + 1.7f); Walls(bed, 0, 0.55f, orn); NearA(() => ZigD(bed, 0.08f, 0.44f, 0.03f, green, milk, 0.45f)); Band(bed, 0.45f, 0.6f, 0.1f, milk, 0.45f); Cap(Grow(bed, -0.3f), 0.5f, M(Tex.Soil, 0x5B4636)); Palm(x, mid, 13 + i * 2); Shrub(x + 0.9f, mid + 0.8f, 0.5f, 0.6f, 0xB03A78u); Shrub(x - 0.9f, mid - 0.8f, 0.5f, 0.6f); if (i == 0) { LampPost(x + s * 4, mid + 3.4f, 4.2f); Bench(x, mid - 3.2f, 0); Bench(x, mid + 3.4f, 180); } }
        // palms along the street side and flowers climbing up the towers
        int np = lies ? 7 : 11; float ex = Math.Min(cx + X + 1.6f, w - 0.9f); if (w - (cx + X) > 1.2f) for (int i = 0; i < np; i++) Palm(ex, Mathf.Lerp(-l + 8, f - 12, i / (float)(np - 1)), 10 + i * 5 % 4); else for (int i = 0; i < 3; i++) Shrub(w - 0.5f, f - 20 - i * 14, 0.45f, 0.7f);
        NearA(() => { for (int s = -1; s <= 1; s += 2) foreach (float c in new[] { 11.2f, 16.9f }) for (int i = 0; i < 11; i++) { float y = 0.4f + i * 0.48f, r = 0.85f - i * 0.045f; Green(cx + s * (c + MathF.Sin(i * 1.9f) * 0.4f * r), y, f + 0.05f, r * (0.75f + i * 7 % 4 * 0.08f), i % 4 == 1 ? 0x47592Cu : i % 3 == 0 ? 0xC04A88u : 0xA83270u); } });
        if (lies) Pop(); Top = 30;
    }
}
