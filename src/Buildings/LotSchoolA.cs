using System;
using System.Collections.Generic;
using Godot;

namespace CityGame;

// San Dieguito Academy in Encinitas, drawn from the air photo and the map: 384 by 368 m between Nardo Road, Santa Fe Drive, Bonita Drive and Melba Road.
sealed partial class Lot
{
    void LmDieguito()
    {
        uint navy = 0x24406E, blue = 0x2F5FA8; var lod = To; var lawn = M(Tex.Grass, 0x66763C).As(Kind.Lawn); var dry = M(Tex.Grass, 0x8A8452).As(Kind.Lawn); var play = M(Tex.Grass, 0x5B7A38).As(Kind.Lawn); var walk = M(Tex.Concrete, 0xC4BCAC); var paver = M(Tex.Paver, 0xBFA98C); var road = Tarmac;
        var white = M(Tex.Plaster, 0xE4E0D6); var cream = M(Tex.Plaster, 0xD3C6AE); var dark = M(Tex.SeamRoof, 0x4B4A4C); var brown = M(Tex.Shingle, 0x6A5C50); var flat = M(Tex.Membrane, 0xD6D8D8); var grey = M(Tex.Membrane, 0xA5A49E); var tan = M(Tex.Membrane, 0x8F8778); var trim = Pt(navy); var sky = Pt(blue);
        // which floor is what: 0 track, 1-2 tennis, 3-6 parking off Nardo and the lane, 7-8 baseball, 9-10 gyms, 11 halls, 12 square, 13 round hall, 14-15 old building, 16-17 new building, 18 classrooms, 19 shops, 20 hall up the hill, 21-22 buses, 23-24 staff, 25 the big lot
        Hill(lawn, k => k switch { 0 => walk, 1 or 2 => M(Tex.Asphalt, 0x4F7350), >= 3 and <= 6 or >= 21 and <= 25 => road, 7 or 8 => play, 9 or 10 or 13 or 18 or 19 or 20 => walk, 11 => M(Tex.Asphalt, 0x77787A), 12 or 16 => paver, 14 or 15 or 17 => walk, _ => lawn });

        // ------------------------------------------------------------ the track and the field: green at one end, red at the other, the mustang in the middle
        OnFloor(-155, 161, () =>
        {
            var red = M(Tex.Asphalt, 0x8F4135); var turf = M(Tex.Grass, 0x2E4E38); const float cx = -155, cz = 161, r = 31.9f, s = 48.5f, w = 9.6f; int seg = To == Lod.Far ? 10 : 24; void Cap2(float z0, float dir, float rad, float y, Mat m) { Span<Vector3> p = stackalloc Vector3[25]; for (int i = 0; i <= 24; i++) { float a = i * MathF.PI / 24; p[i] = new(cx + MathF.Cos(a) * rad * dir, y, z0 - MathF.Sin(a) * rad * dir); } Poly(p, m); }
            Flat(cx - r - w, cz - s, cx + r + w, cz + s, 0.075f, red); Cap2(cz - s, 1, r + w, 0.075f, red); Cap2(cz + s, -1, r + w, 0.075f, red); Cap2(cz - s, 1, r - 1, 0.085f, turf); Flat(cx - 29.5f, cz - s - 1, cx + 29.5f, cz + 52.5f, 0.087f, turf); Flat(cx - r, cz - s - 9, cx + r - 3, cz - s - 1, 0.089f, red); _ = seg;
            NearA(() =>
            {
                for (int i = 0; i <= 8; i++) { float q = r + i * 1.2f; for (int e = 0; e < 2; e++) Ring(cx, cz + (e == 0 ? s : -s), 0.092f, q - 0.03f, q + 0.03f, 20, PaintW, e == 0 ? -MathF.PI / 2 : MathF.PI / 2, MathF.PI); for (int k = -1; k <= 1; k += 2) Line(cx + k * q, cz - s, cx + k * q, cz + s, 0.06f, 0xD6D6D2, 0.092f); }
                float x0 = cx - 28, x1 = cx + 28, z0 = cz - 46, z1 = cz + 50, zm = (z0 + z1) / 2; const uint c = 0xD6D6D2; const float y = 0.094f; Frame(x0, z0, x1, z1, 0.14f, c, y); Line(x0, zm, x1, zm, 0.14f, c, y); foreach (float z in new[] { z0, z1 }) { float d = z == z0 ? 1 : -1; Frame(cx - 20, MathF.Min(z, z + d * 16.5f), cx + 20, MathF.Max(z, z + d * 16.5f), 0.14f, c, y); Frame(cx - 9.2f, MathF.Min(z, z + d * 5.5f), cx + 9.2f, MathF.Max(z, z + d * 5.5f), 0.14f, c, y); Goal(cx, z, d); }
                Push(cx, 0.108f, zm); var ink = Pt(0xE8E8E4); foreach (float q in new[] { 9.1f, 13.6f }) Ring(0, 0, 0, q - 0.09f, q + 0.09f, 36, ink); Disc(0, 0, -0.001f, 9.1f, 30, Pt(0x2B4A66)); const float per = 0.158f; RingWords("SAN DIEGUITO", 11.4f, -per * 5.5f, per, 2.5f, ink); RingWords("MUSTANGS", 11.4f, -per * 3.5f, per, 2.5f, ink, true); Mustang(6.2f, ink); Pop();
            });
            void Goal(float x, float z, float d) { for (int k = -1; k <= 1; k += 2) { Bar(new(x + k * 3.7f, 0, z), new(x + k * 3.7f, 2.5f, z), 0.12f, 0.12f, White); Bar(new(x + k * 3.7f, 2.5f, z), new(x + k * 3.7f, 0, z - d * 2), 0.05f, 0.05f, White); } Bar(new(x - 3.7f, 2.5f, z), new(x + 3.7f, 2.5f, z), 0.12f, 0.12f, White); }
            // the stand: aluminum benches with a room for the announcer on top
            Bleachers(-112.9f, 175, -90, 88, 8, 0xC3C8CB); Box(-109, 3.9f, 168, -106.6f, 6.6f, 182, white, Side.All, flat); Push(-109, 0, 175, -90); Pane(-6.4f, 4.7f, 6.4f, 6.1f, 0.03f, Fac.WinDark, Trim.Navy, 6); Pop(); foreach (float z in new[] { 169f, 175, 181 }) Box(-108.6f, 0, z - 0.15f, -106.8f, 3.9f, z + 0.15f, Steel, Side.Ring);
            Box(-113.4f, 0, 224, -107, 3.2f, 231.5f, cream, Side.Ring); HipRoof(-113.4f, -107, 224, 231.5f, 3.2f, 0.35f, brown, trim); foreach (var (x, z, q) in new[] { (-111.4f, 124f, -125f), (-111.4f, 226, -55f), (-198, 104, 100f), (-198, 161, 90f), (-198, 218, 80f) }) Floodlight(x, z, 21, q);
        });
        Wire(1.2f, 0x5E6664, (-198.4f, 72), (-198.4f, 251.4f), (-114, 251.4f)); for (int i = 0; i < 9; i++) { T(-191 + i * 3.4f + R.F(-1, 1), 246 + R.F(-2, 3), R.F(5, 9), 5); T(-137 + i * 2.9f, 246 + R.F(-2, 3), R.F(5, 9), i % 3 == 0 ? 1 : 5); }

        // ------------------------------------------------------------ six tennis courts, green around blue
        OnFloor(-150, 30, () =>
        {
            uint green = 0x4F7350, inner = 0x5F7FA6; foreach (float x in new[] { -182.5f, -165, -148, -131.5f, -115 }) Court(x, 31, 0, 1, false, inner, green); Court(-125.5f, 58.9f, 90, 0.82f, false, inner, green);
            foreach (float x in new[] { -157f, -123 }) foreach (float z in new[] { 15f, 47 }) Floodlight(x, z, 11, z < 30 ? 0 : 180);
        });
        Wire(3.2f, 0x35503F, (-194.5f, 50.6f), (-194.5f, 12), (-107, 12), (-107, 66), (-143.6f, 66), (-143.6f, 50.6f), (-194.5f, 50.6f)); Wire(3.2f, 0x35503F, (-156.5f, 12), (-156.5f, 50.6f)); Wire(3.2f, 0x35503F, (-143.6f, 50.6f), (-107, 50.6f));

        // ------------------------------------------------------------ parking off Nardo Road: rows that run north to south
        Lean(3, () =>
        {
            foreach (var (x, d) in new[] { (-196.4f, 1), (-184.2f, -1), (-179f, 1), (-166.8f, -1), (-161.6f, 1), (-149.4f, -1), (-144.2f, 1), (-132f, -1) }) { Bays(x, -113, x + 5.2f, -55, true, d); Bays(x, x > -150 ? -23 : -31, x + 5.2f, -2, true, d); }
        });
        Lane(6.6f, road, 0.1f, 8, false, (-198.8f, -47), (-172, -44), (-126, -34), (-119, -9), (-103, -9)); foreach (float x in new[] { -187.7f, -170.3f, -152.9f, -135.5f }) { Drive((-102.6f, 252), (-102.6f, -8), (-119, -8), (-127, -36), (x, -43), (x, -110)); Drive((-102.6f, 252), (-102.6f, -8), (-119, -8), (-127, -36), (x, -43), (x, -4)); }
        for (int i = 0; i < 8; i++) { T(-120.6f, -108 + i * 8.6f, 5, 8); if (i < 6) T(-176 + i * 9.5f, 9, 4, 6); } foreach (float z in new[] { -98f, -70, -18 }) foreach (float x in new[] { -179f, -144.2f }) On(x, z, 0, () => YardLamp(0, 0, 0, 8, 2));

        // ------------------------------------------------------------ baseball in front, softball behind
        Diamond(-38, -38, -42, 27.4f, 64, play, true); Diamond(56, -36, -42, 18.3f, 56, play, false); Wire(1.6f, 0x4E5A54, (-113, -40), (-113, -107), (-17, -107), (-17, -30)); Wire(1.6f, 0x4E5A54, (1, -60), (1, -111), (79, -111), (79, -40)); On(-70, -106, 0, () => { Box(-5, 0, -1.4f, 5, 5.4f, -1.1f, Pt(navy), Side.All); BoxC(-4, 0, -1.7f, 0.3f, 5, 0.3f, DarkSteel); BoxC(4, 0, -1.7f, 0.3f, 5, 0.3f, DarkSteel); NearA(() => { Push(0, 0, -1.08f); Words("MUSTANGS", 0, 3.9f, 0.9f, Sans, White, White, 0, 0.01f, 8); for (int k = 0; k < 9; k++) foreach (float y in new[] { 1.3f, 2.4f }) Quad(new(-4.4f + k, y, 0.01f), new(-3.7f + k, y, 0.01f), new(-3.7f + k, y + 0.8f, 0.01f), new(-4.4f + k, y + 0.8f, 0.01f), Black); Pop(); }); });
        for (int i = 0; i < 12; i++) T(-108 + i * 15.6f, -113.6f, 6, 10);

        // ------------------------------------------------------------ the two gyms and the blue court
        OnFloor(-50, 60, () =>
        {
            var g1 = Rect(-51, 37, -5, 81); Walls(g1, 0, 11.4f, cream); EdgeRoof(g1, 11.4f, 0.7f, grey, cream, trim); Band(g1, 9.3f, 10.5f, 0.05f, trim); var g2 = Rect(-88, 35, -61, 81); Walls(g2, 0, 7.2f, cream.Mul(0.96f)); EdgeRoof(g2, 7.2f, 0.8f, tan, cream, trim); Band(g2, 5.9f, 6.5f, 0.05f, trim); Box(-61, 0, 40, -51, 4.2f, 52, white, Side.Ring | Side.Top, grey); // the way between them
            Faces(g1, (i, l) => { if (i == 0) { Words("MUSTANGS", l / 2, 5.4f, 2.6f, Sans, trim, trim, 0.03f, 0.05f, 30); Awning(l / 2, 22, 3.4f, 4, trim); Doors(l / 2 - 6, 3, navy, trim); Doors(l / 2 + 6, 3, navy, trim); } else { NearA(() => { for (float x = 4; x < l; x += 7.5f) Box(x - 0.3f, 0, 0, x + 0.3f, 9.3f, 0.35f, cream.Mul(0.93f), Side.NoBottom); }); if (i == 1) Doors(l / 2, 2, navy, trim, 2.4f, false); if (i == 2) Doors(8, 2, navy, trim, 2.4f, false); for (int k = 0; k < 5; k++) Glaze(5 + k * 8, 10 + k * 8, 7.0f, 8.6f, 4, Trim.Navy, trim); } });
            Faces(g2, (i, l) => { if (i == 0) { Awning(l / 2, 12, 3.2f, 3, trim); Doors(l / 2, 4, navy, trim); } else for (int k = 0; k < (int)(l / 9); k++) Glaze(2.6f + k * 9, 7.4f + k * 9, 3.8f, 5.3f, 4, Trim.Navy, trim); if (i == 3) { Doors(l * 0.3f, 2, navy, trim, 2.4f, false); Doors(l * 0.75f, 2, navy, trim, 2.4f, false); } });
            NearA(() => { for (int i = 0; i < 9; i++) BoxC(-75 + R.F(-5, 5), 7.2f, 58 + R.F(-5, 5), R.F(1.4f, 3), R.F(0.8f, 1.7f), R.F(1.4f, 2.4f), White); foreach (var (x, z) in new[] { (-30f, 57f), (-26, 57), (-30, 61), (-26, 61) }) BoxC(x, 11.4f, z, 1.6f, 0.4f, 1.6f, White); AcUnit(-83, 7.2f, 40, 3, 1.6f, 2); AcUnit(-66, 7.2f, 76, 3, 1.6f, 2); });
            Court(-60, 22, 90, 0.98f, true, 0x23479A, 0x4D8FD6); Flat(-86, 14, -78, 30, 0.085f, paver); PicnicTable(-84, 18, 20); PicnicTable(-81, 25, -30);
        });
        Wire(1.2f, 0x5E6664, (-76, 13), (-44, 13));

        // ------------------------------------------------------------ halls behind the gyms: the food hall and the boxes around the delivery yard
        OnFloor(0, 10, () =>
        {
            var a = Rect(-36, 8.5f, -13, 29.5f); Walls(a, 0, 4.8f, white); EdgeRoof(a, 4.8f, 0.7f, grey, white, trim); var b = Rect(-3, -8, 31, 29.5f); Walls(b, 0, 5.4f, white); EdgeRoof(b, 5.4f, 0.8f, flat, white, trim); Band(b, 4.4f, 5.0f, 0.05f, trim); Faces(a, (i, l) => { if (i % 2 == 0) for (int k = 0; k < 3; k++) Glaze(2 + k * 7, 6.4f + k * 7, 1.1f, 2.9f, 3, Trim.Navy, trim); else Doors(l / 2, 2, navy, trim, 2.3f, false); });
            Faces(b, (i, l) => { if (i == 0) { Awning(l / 2, 18, 3.1f, 3.4f, trim); Doors(l / 2, 5, navy, trim); Glaze(1.5f, 7, 0.9f, 3, 4, Trim.Navy, trim); Glaze(l - 7, l - 1.5f, 0.9f, 3, 4, Trim.Navy, trim); } else if (i == 1) for (int k = 0; k < 4; k++) Glaze(3 + k * 9, 9 + k * 9, 0.9f, 3, 5, Trim.Navy, trim); else if (i == 2) { Door(6, 0.02f, 3.4f, 3.2f, 0x9AA0A3, trim, false); Door(12, 0.02f, 3.4f, 3.2f, 0x9AA0A3, trim, false); Door(19, 0.02f, 1.1f, 2.2f, navy, trim, true); } }); Machines(0, -5, 28, 26, 5.4f, 9); Machines(-33, 11, -16, 27, 4.8f, 5); Dumpster(-9, -5, 0); Dumpster(-9, -7.6f, 0, 0x2F5FA8); for (int i = 0; i < 4; i++) On0(-34 + i * 3.4f, 1, () => { });
        });
        void On0(float x, float z, Action act) { act(); _ = x; _ = z; }

        // ------------------------------------------------------------ the paved square and the L-shaped building with two floors on it
        var ell = new Vector2[] { new(24, 115), new(77, 115), new(77, 58), new(53, 58), new(53, 89), new(24, 89) };
        OnFloor(30, 70, () =>
        {
            NewWing(ell, new[] { (4, 15f), (3, 12f) }, new[] { 0, 1 }); var tile = M(Tex.Paver, 0xE6DCC8); NearA(() => { for (int i = 0; i < 12; i++) for (int j = 0; j < 9; j++) if ((i + j) % 2 == 0) { float x = 1.4f + i * 4.4f, z = 47.4f + j * 4.4f; if (x > 48.5f && z > 53 || z > 84 && x > 19 || x is > 6 and < 34 && z is > 58 and < 83) continue; Push(x, 0, z, 45); Flat(-2.6f, -2.6f, 2.6f, 2.6f, 0.085f, tile); Pop(); } });
            var p = new Vector2[] { new(9, 75), new(20, 80), new(31, 71), new(25, 62), new(13, 64) }; Walls(p, 0, 0.45f, Conc); Cap(p, 0.45f, M(Tex.Grass, 0x3F7A3C).As(Kind.Lawn)); foreach (var (x, z, q) in new[] { (6f, 52f, 10f), (15, 50, 40), (35, 52, 0), (40, 63, 70), (38, 80, 20), (8, 86, 0), (44, 73, 45) }) { PicnicTable(x, z, q); } BikeRack(44, 46, 0, 8);
        });
        T(12, 77, 6, 8); T(24, 66, 6, 8); T(6, 62, 5, 7); T(48, 47, 6, 8); for (int i = 0; i < 4; i++) T(3 + i * 5.2f, 99 + i % 2 * 5, R.F(6, 9), 5);

        // ------------------------------------------------------------ the round hall: a drum of columns that looks over the lawn, low boxes behind
        OnFloor(-80, 120, () =>
        {
            var a = Rect(-97, 92, -74, 116); Walls(a, 0, 7.4f, white); EdgeRoof(a, 7.4f, 0.8f, flat, white, trim); var b = Rect(-94, 116, -76, 131); Walls(b, 0, 4.4f, cream); EdgeRoof(b, 4.4f, 0.5f, tan, cream, trim); var c = Rect(-95, 137, -76, 152); Walls(c, 0, 4.4f, white); EdgeRoof(c, 4.4f, 0.6f, flat, white, trim); Box(-90, 0, 131, -88.5f, 3, 137, white, Side.Ring | Side.Top); Box(-79, 0, 131, -77.5f, 3, 137, white, Side.Ring | Side.Top);
            Cyl(-74, 104, 0, 5.2f, 6.5f, 6.5f, 24, white.Facade(Fac.Lobby, Trim.Navy), true, flat, 0, MathF.Tau); Lathe(-74, 104, stackalloc Vector2[] { new(4.7f, 6.4f), new(4.7f, 10.2f), new(5.4f, 10.2f), new(5.4f, 7.5f) }, 28, white); NearA(() => { for (int i = 0; i < 11; i++) { float q = MathF.PI * i / 10; Cyl(-74 + MathF.Sin(q) * 9.7f, 104 - MathF.Cos(q) * 9.7f, 0, 4.7f, 0.28f, 0.28f, 10, white); } }); Disc(-74, 104, 0.088f, 12, 28, walk);
            Faces(a, (i, l) => { if (i == 3) { Doors(6, 2, navy, trim); for (int k = 0; k < 2; k++) Glaze(11 + k * 6, 15.5f + k * 6, 1, 3, 3, Trim.Navy, trim); } if (i == 2) for (int k = 0; k < 3; k++) Glaze(2.5f + k * 6.6f, 7 + k * 6.6f, 4.2f, 5.8f, 3, Trim.Navy, trim); }); Faces(b, (i, l) => { if (i % 2 == 1) for (int k = 0; k < 2; k++) Glaze(2 + k * 6, 6.4f + k * 6, 1, 2.9f, 3, Trim.Navy, trim); }); Faces(c, (i, l) => { if (i == 0) { Awning(l / 2, 7, 3, 2.4f, trim); Doors(l / 2, 2, navy, trim); Glaze(1.4f, 5, 1, 2.8f, 3, Trim.Navy, trim); Glaze(l - 5, l - 1.4f, 1, 2.8f, 3, Trim.Navy, trim); } else if (i != 2) for (int k = 0; k < 2; k++) Glaze(2 + k * 6, 6.4f + k * 6, 1, 2.9f, 3, Trim.Navy, trim); else Doors(4, 1, navy, trim, 2.2f, false); }); Machines(-95, 94, -84, 114, 7.4f, 4); Machines(-93, 139, -78, 150, 4.4f, 3);
        });

        // the lawn with walks that cross like a figure eight, and the way from the big lot up to the square
        Walk(3.4f, (-54, 92), (-42, 86), (-31, 96), (-32, 112), (-40, 128), (-30, 148), (-21, 167)); Walk(3.4f, (-54, 92), (-61, 104), (-60, 122), (-52, 133), (-40, 128), (-34, 128)); Lane(2.8f, walk, 0.092f, 7, true, (-29, 100), (-22, 90), (-8, 90), (-6, 102), (-18, 116), (-29, 118)); Walk(4, (-56, 158), (-52, 140), (-46, 134), (-40, 128)); Walk(3, (-40, 128), (-28, 122)); Walk(3.6f, (-98, 168), (-60, 164), (-19, 169)); On(-43, 128.5f, 0, () => { Disc(0, 0, 0.1f, 3.6f, 20, walk); Cyl(0, 0, 0, 0.6f, 1.3f, 1.3f, 14, Conc); Dome(0, 0.6f, 0, 0.9f, 0.7f, 10, 3, Hedging); }); foreach (var (x, z) in new[] { (-50f, 104f), (-47, 118), (-16, 98), (-14, 108), (-50, 150), (-35, 155), (-56, 96), (-20, 122) }) T(x, z, x < -40 ? 7 : 6, x < -40 ? 11 : 9); foreach (var (x, z) in new[] { (-58f, 87f), (-54, 87.5f), (-28, 88), (-24, 87.5f) }) T(x, z, R.F(7, 11), 5);

        // ------------------------------------------------------------ the old main building of 1937: one floor, brown roofs, two courts
        OnFloor(20, 160, () =>
        {
            void Low(float x0, float z0, float x1, float z1, float h, bool court) { Walls(Rect(x0, z0, x1, z1), 0, h, white); HipRoof(x0, x1, z0, z1, h, 0.3f, brown, trim, 1.1f, false); Faces(Rect(x0, z0, x1, z1), (i, l) => { if (!court && i == 0) return; int n = (int)(l / 7.2f); float w = l / Math.Max(1, n); for (int k = 0; k < n; k++) { if (l > 14 && k % 4 == 2) Door((k + 0.5f) * w, 0.02f, 1.2f, 2.3f, navy, trim, true); else Glaze((k + 0.14f) * w, (k + 0.86f) * w, 1.1f, 2.9f, 4, Trim.Navy, trim); } }); }
            Low(-22, 120.5f, 49, 130.5f, 3.9f, true); Low(-22, 130.5f, -5, 198, 3.9f, true); Low(-5, 168.5f, 49, 178.5f, 3.9f, true); Low(-3, 203, 46, 214, 4.2f, false); Low(49, 120.5f, 71, 198, 4.6f, true);
            var c1 = new[] { new Vector2(-3, 132), new Vector2(47, 167) }; Flat(-4, 131.5f, 48, 167.5f, 0.088f, lawn); Lane2((-3, 132), (47, 167)); Lane2((47, 132), (-3, 167)); Flat(-4, 147.5f, 48, 151.5f, 0.0935f, walk); void Lane2((float x, float z) a, (float x, float z) b) { var d = (new Vector2(b.x, b.z) - new Vector2(a.x, a.z)).Normalized() * 1.5f; Quad(new(a.x - d.Y, 0.093f, a.z + d.X), new(b.x - d.Y, 0.093f, b.z + d.X), new(b.x + d.Y, 0.093f, b.z - d.X), new(a.x + d.Y, 0.093f, a.z - d.X), walk); Quad(new(b.x + d.Y, 0.093f, b.z - d.X), new(b.x - d.Y, 0.093f, b.z + d.X), new(a.x - d.Y, 0.093f, a.z + d.X), new(a.x + d.Y, 0.093f, a.z - d.X), walk); } _ = c1; Flat(-4, 179.6f, 48, 200, 0.088f, dry);
            // the long white wall on the street with the running mustangs
            Push(-3, 0, 214); Quad(new(1, 0.5f, 0.02f), new(48, 0.5f, 0.02f), new(48, 1.3f, 0.02f), new(1, 1.3f, 0.02f), trim); Quad(new(1, 1.4f, 0.02f), new(48, 1.4f, 0.02f), new(48, 1.65f, 0.02f), new(1, 1.65f, 0.02f), sky); foreach (float x in new[] { 3f, 46 }) Door(x, 0.03f, 1.2f, 2.3f, navy, trim, true, false); NearA(() => { for (int i = 0; i < 4; i++) { float c = i < 2 ? 7 + i * 4.6f : 33 + i * 4.6f - 4.6f; Push(new Transform3D(new Basis(Vector3.Right, MathF.PI / 2), new Vector3(c, 2.62f, 0.03f))); Mustang(1.9f, i % 2 == 0 ? trim : sky); Pop(); } Words("SAN DIEGUITO", 24, 2.75f, 0.95f, Sans, trim, trim, 0.02f, 0.05f, 16); Words("HIGH SCHOOL ACADEMY", 24, 1.95f, 0.55f, Sans, sky, sky, 0.02f, 0.04f, 16); }); Pop(); NearA(() => { for (int i = 0; i < 5; i++) Bench(4 + i * 9, 182.5f, 0); PicnicTable(8, 143, 10); PicnicTable(36, 156, 60); });
        });
        T(2, 140, 8, 11); T(40, 142, 7, 10); T(6, 160, 7, 10); T(38, 161, 8, 12); T(30, 188, 9, 13); T(36, 194, 8, 12); T(20, 191, 5, 7);

        // ------------------------------------------------------------ the new building on Santa Fe Drive with its square under sails
        var big = new Vector2[] { new(50, 235), new(143, 235), new(143, 175), new(114, 175), new(114, 211), new(50, 211) };
        OnFloor(100, 200, () =>
        {
            NewWing(big, new[] { (3, 18f), (4, 32f), (0, 47f) }, new[] { 0, 1 }); for (int i = 0; i < 3; i++) for (int j = 0; j < 2; j++) Shade(82 + i * 11.5f, 182 + j * 15, 8.5f, j == 0 ? 0x2F5FA8u : 0xDAD4C4u); foreach (var (x, z) in new[] { (80f, 180f), (85, 184), (92, 181), (97, 199), (104, 184), (86, 198), (108, 200) }) PicnicTable(x, z, x * 7 % 90); Cyl(133, 168.6f, 0, 0.5f, 5.4f, 5.4f, 20, Conc, true, lawn);
        });
        void Shade(float x, float z, float w, uint c) { var m = M(Tex.Plain, c); float h = 3.4f, r = w / 2; Tri(new(x - r, h, z + r), new(x + r, h + 0.9f, z + r), new(x + r, h, z - r), m); Tri(new(x - r, h, z + r), new(x + r, h, z - r), new(x - r, h + 0.9f, z - r), m); Tri(new(x + r, h, z - r), new(x + r, h + 0.9f, z + r), new(x - r, h, z + r), m.Mul(0.7f)); Tri(new(x - r, h + 0.9f, z - r), new(x + r, h, z - r), new(x - r, h, z + r), m.Mul(0.7f)); NearA(() => { foreach (var (a, b) in new[] { (-1, 1), (1, 1), (1, -1), (-1, -1) }) Cyl(x + a * r, z + b * r, 0, 4.3f, 0.09f, 0.09f, 8, DarkSteel); }); }

        // ------------------------------------------------------------ up the hill: the long hall, classrooms, shops
        OnFloor(132, 118, () => { var p = Rect(118.3f, 87, 145, 149.5f); Walls(p, 0, 7.6f, cream); EdgeRoof(p, 7.6f, 0.8f, flat, cream, trim); Band(p, 3.7f, 4.1f, 0.05f, trim); Faces(p, (i, l) => { int n = (int)(l / 7.5f); float w = l / n; for (int k = 0; k < n; k++) { Glaze((k + 0.12f) * w, (k + 0.88f) * w, 4.7f, 6.5f, 5, Trim.Navy, trim); if (k % 3 == 1) { Awning((k + 0.5f) * w, 4, 2.9f, 1.8f, trim, false); Doors((k + 0.5f) * w, 2, navy, trim, 2.4f); } else Glaze((k + 0.12f) * w, (k + 0.88f) * w, 1, 2.9f, 5, Trim.Navy, trim); } }); Machines(121, 90, 142, 147, 7.6f, 18); });
        OnFloor(100, 70, () => { for (int i = 0; i < 4; i++) { float z = 48 + i * 12; var p = Rect(88.6f, z, 103, z + 9.4f); Walls(p, 0.4f, 3.7f, i % 2 == 0 ? white : cream); Walls(p, 0, 0.4f, DarkSteel); EdgeRoof(p, 3.7f, 0.15f, flat, white, trim); Faces(p, (f, l) => { if (f == 0) { Doors(3, 1, navy, trim, 2.4f, false); Glaze(6, 11, 1.3f, 2.8f, 3, Trim.Navy, trim); } if (f == 2) Glaze(3, 8, 1.3f, 2.8f, 3, Trim.Navy, trim); }); } var s = Rect(106, 52, 118, 92); Walls(s, 0, 4.6f, cream.Mul(0.95f)); EdgeRoof(s, 4.6f, 0.5f, flat, cream, trim); Faces(s, (f, l) => { if (f == 1) for (int k = 0; k < 4; k++) Door(5 + k * 10, 0.02f, 4, 3.4f, 0xA7ACAE, trim, false); else if (f == 3) for (int k = 0; k < 4; k++) Glaze(3 + k * 10, 8 + k * 10, 1.2f, 2.9f, 4, Trim.Navy, trim); }); Machines(107, 54, 117, 90, 4.6f, 6); });
        OnFloor(106, 20, () => { var p = Rect(94, 0, 119, 38); Walls(p, 0, 5, white); EdgeRoof(p, 5, 0.7f, flat, white, trim); Band(p, 4.1f, 4.6f, 0.05f, trim); Faces(p, (i, l) => { int n = (int)(l / 6.3f); float w = l / n; for (int k = 0; k < n; k++) if (k == n / 2) { Doors((k + 0.5f) * w, 2, navy, trim); Awning((k + 0.5f) * w, 4.4f, 2.9f, 2, trim, false); } else Glaze((k + 0.14f) * w, (k + 0.86f) * w, 1, 2.9f, 4, Trim.Navy, trim); }); Machines(96, 2, 117, 36, 5, 9); });
        // a garden with beds between the halls and the hill, trees on the bank below the ball fields
        for (int i = 0; i < 5; i++) Lane(1.4f, Sandy, 0.09f, 6, false, (42, 26 - i * 7), (52 + i * 2, 20 - i * 7), (64, 26 - i * 7), (78, 20 - i * 6)); for (int i = 0; i < 16; i++) T(44 + R.F(0, 40), -6 + R.F(0, 40), 4, 7); for (int i = 0; i < 10; i++) T(-10 + i * 9.6f, -14 + R.F(-2, 2), 5, 8); for (int i = 0; i < 8; i++) T(84, -100 + i * 11, 6, 10);

        // ------------------------------------------------------------ the yard of the school buses and the ways on the hill
        Lane(8, road, 0.1f, 14, false, (159.5f, 251.8f), (159.5f, 170), (160, 80), (150, 64), (146, 20), (140, -12), (150, -40), (156, -58), (156, -72)); Drive((159.5f, 252), (159.5f, 92)); Drive(14, new[] { (159.5f, 252f), (159.5f, 176), (160, 80), (150, 64), (146, 20), (140, -12), (150, -40), (156, -58), (156, -104) }); Lane(6, road, 0.1f, 8, false, (184.8f, 152), (160, 156)); Lane(6, road, 0.1f, 8, false, (184.8f, -18), (150, -26)); Lane(6, road, 0.1f, 8, false, (140, 43.5f), (90, 43.5f));
        Lean(23, () => { Bays(163.4f, 92, 168.6f, 168, true, -1); }); Lean(24, () => { Bays(150.4f, 184, 155.6f, 246, true, 1); Bays(163.4f, 184, 168.6f, 246, true, -1); });
        OnFloor(150, 20, () => { for (int i = 0; i < 9; i++) SchoolBus(133, 2 + i * 3.6f + (i > 5 ? 26 : 0) - (i > 5 ? 22 : 0), 90); for (int i = 0; i < 7; i++) SchoolBus(176, 18 + i * 3.8f, -90); Box(171, 0, -10, 181, 4.6f, 4, M(Tex.MetalRib, 0xB6BBBC), Side.Ring | Side.Top, flat); Push(176, 0, 4); Door(0, 0.02f, 4.4f, 3.8f, 0x8E9496, trim, false); Pop(); });
        OnFloor(156, -86, () => { for (int i = 0; i < 9; i++) { SchoolBus(136, -106 + i * 3.9f, 90); SchoolBus(177, -106 + i * 3.9f, -90); } }); Lean(21, () => { Bays(146.6f, -106, 151.8f, -72, true, 1); Bays(160.2f, -106, 165.4f, -72, true, -1); }); Wire(2.4f, 0x5E6664, (129, -37), (129, -111), (184, -111), (184, -16)); Wire(2.4f, 0x5E6664, (184, 8), (184, 78)); for (int i = 0; i < 9; i++) T(183.4f - 0.8f, 88 + i * 13 + (i > 4 ? 14 : 0), 5, 9);

        // ------------------------------------------------------------ the big parking lot on Santa Fe Drive
        Lean(25, () =>
        {
            foreach (var (z, d) in new[] { (173f, 1), (185.2f, -1), (190.4f, 1), (202.6f, -1), (207.8f, 1), (220, -1), (225.2f, 1), (237.4f, -1) }) Stalls(-93.4f, z, 22, d); foreach (float z in new[] { 190.4f, 207.8f, 225.2f }) foreach (float x in new[] { -96.1f, -35.8f }) Isle(x, z - 4.7f, x + 2, z + 4.7f, Bark, 0.9f); foreach (float x in new[] { -80f, -58, -36 }) foreach (float z in new[] { 190.4f, 225.2f }) YardLamp(x + 1.1f, z, 90, 8, 2);
        });
        Lane(5.6f, road, 0.092f, 0, false, (-102.6f, 251.9f), (-102.6f, -8)); foreach (float z in new[] { 181.7f, 199.1f, 216.5f, 233.9f }) { Drive((-102.6f, 252), (-102.6f, z), (-31, z)); Lane(7, road, 0.12f, 0, false, (-104, z), (-93.4f, z)); } Lane(6.4f, road, 0.1f, 8, false, (-8, 251.8f), (-22, 238), (-31, 224), (-31, 181)); LotTrees(); void LotTrees() { foreach (float z in new[] { 190.4f, 207.8f, 225.2f }) for (int i = 0; i < 5; i++) T(-88.2f + i * 10.4f, z, 5, 7); for (int i = 0; i < 6; i++) T(-90 + i * 10.4f, 246.3f, 5, 8); }
        // the lawn on the street with its old trees, the school's name on a low wall
        foreach (var (x, z, h) in new[] { (8f, 226f, 13f), (4, 237, 11), (28, 230, 14), (31, 240, 12), (40, 226, 11), (-8, 222, 9), (18, 243, 8), (66, 244, 7), (90, 244, 7), (118, 244, 7) }) T(x, z, h, 0); Walk(2.6f, (4, 246), (-6, 226), (-13, 212), (-16, 190), (-20, 170)); Walk(3, (24, 251.8f), (24, 236), (30, 224), (22, 215)); Walk(2.4f, (-96, 250.6f), (-10, 250.6f)); Walk(2.4f, (12, 249), (145, 249));
        On(10, 247, 0, () => { Box(-5.5f, 0, -0.35f, 5.5f, 1.7f, 0.35f, M(Tex.Stone, 0xA89C86), Side.All); Box(-5.7f, 1.7f, -0.45f, 5.7f, 1.9f, 0.45f, trim, Side.All); BothFaces(() => Words("SAN DIEGUITO ACADEMY", 0, 0.62f, 0.62f, Sans, White.Lit(0.4f), White, 0.36f, 0.04f, 10.2f)); }); On(20, 244, 0, () => Flagpole(0, 0, 11, 0x2D5C94));
        // steps between the terraces
        Stairs(-2.6f, 60, -0.6f, 60, 6); Stairs(40, 116.6f, 40, 120.2f, 5); Stairs(-52, 86, -52, 88.6f, 5); Stairs(-26, 140, -30, 140, 5); Stairs(94, 162.4f, 94, 158, 6); Stairs(75.4f, 190, 71.4f, 190, 4); Stairs(60, 58, 60, 56, 3); Stairs(-70, 9.6f, -70, 5, 4); Stairs(83.4f, 80, 80, 80, 4); Stairs(35, 0, 40, 0, 4); To = lod; Pop(); Top = 14 + MathF.Max(0, Terraces.Span(S).high);

        // a wing with two floors: white walls, ribbons of blue-framed glass, a dark roof that slopes to a flat middle
        void NewWing(Vector2[] p, (int face, float at)[] doors, int[] street)
        {
            const float fh = 4.1f; float h = fh * 2; Walls(p, 0, h, white); RimRoof(p, h, 3.4f, 1.9f, 1.2f, dark, trim, flat); Band(p, fh - 0.15f, fh + 0.35f, 0.07f, trim); Faces(p, (i, l) =>
            {
                int n = Math.Max(1, (int)MathF.Round(l / 8.2f)); float w = l / n; for (int k = 0; k < n; k++) for (int f = 0; f < 2; f++) { float c = (k + 0.5f) * w; bool door = false; foreach (var (face, at) in doors) if (f == 0 && face == i && MathF.Abs(c - at) < w * 0.55f) door = true; if (door) continue; Quad(new(c - w * 0.42f, f * fh + 0.7f, 0.015f), new(c + w * 0.42f, f * fh + 0.7f, 0.015f), new(c + w * 0.42f, f * fh + 3.25f, 0.015f), new(c - w * 0.42f, f * fh + 3.25f, 0.015f), trim); Glaze(c - w * 0.38f, c + w * 0.38f, f * fh + 1.0f, f * fh + 3.05f, 5, Trim.Navy, sky, 1); }
                NearA(() => { for (int k = 0; k <= n; k++) { float x = Math.Clamp(k * w, 0.35f, l - 0.35f); Box(x - 0.3f, 0, 0, x + 0.3f, h - 0.1f, 0.28f, white, Side.NoBottom); } }); foreach (var (face, at) in doors) if (face == i) { Awning(at, 10, 3.2f, 3.6f, sky); Doors(at, 4, navy, trim, 2.6f); }
            }); var inner = Grow(p, -5); for (int i = 0; i < 2; i++) { var a = i == 0 ? p[0] : p[2]; var b = i == 0 ? p[1] : p[3]; if (i == 0) Machines(a.X + 6, p[5].Y + 5, b.X - 6, a.Y - 5, h + 0.2f, 12); else Machines(p[3].X + 5, p[2].Y + 5, p[2].X - 5, p[4].Y, h + 0.2f, 8); } _ = inner; _ = street;
        }
    }
    /// <summary>A running horse, about 2 r long, lying on the ground.</summary>
    void Mustang(float r, Mat m)
    {
        var p = new Vector2[] { new(-1.0f, 0.02f), new(-0.72f, -0.10f), new(-0.55f, -0.30f), new(-0.35f, -0.38f), new(0.05f, -0.34f), new(0.28f, -0.42f), new(0.42f, -0.68f), new(0.50f, -0.92f), new(0.60f, -0.78f), new(0.78f, -0.68f), new(0.98f, -0.50f), new(0.92f, -0.40f), new(0.70f, -0.46f), new(0.60f, -0.30f), new(0.55f, -0.08f), new(0.80f, 0.10f), new(1.0f, 0.02f), new(1.04f, 0.10f), new(0.80f, 0.24f), new(0.46f, 0.10f), new(0.30f, 0.16f), new(0.52f, 0.44f), new(0.44f, 0.62f), new(0.36f, 0.46f), new(0.10f, 0.16f), new(-0.22f, 0.10f), new(-0.42f, 0.26f), new(-0.72f, 0.42f), new(-0.90f, 0.70f), new(-0.98f, 0.62f), new(-0.80f, 0.32f), new(-0.52f, 0.10f), new(-0.60f, -0.06f), new(-0.80f, 0.06f), new(-0.98f, 0.16f) };
        var t = Geometry2D.TriangulatePolygon(p); for (int i = 0; i + 2 < t.Length; i += 3) { var a = p[t[i]] * r; var b = p[t[i + 1]] * r; var c = p[t[i + 2]] * r; if ((b - a).Cross(c - a) > 0) (b, c) = (c, b); Tri(new(a.X, 0, a.Y), new(b.X, 0, b.Y), new(c.X, 0, c.Y), m); }
    }
}
