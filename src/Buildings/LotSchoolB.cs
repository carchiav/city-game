using System;
using System.Collections.Generic;
using Godot;

namespace CityGame;

// La Costa Canyon High School in Carlsbad, drawn from the air photo and the map: 672 by 384 m on a ridge at the end of Maverick Way, with a canyon behind it.
sealed partial class Lot
{
    void LmCostaCanyon()
    {
        uint navy = 0x1F2F52, green = 0x1F5F4C; var lod = To; var lawn = M(Tex.Grass, 0x6C6F48).As(Kind.Lawn); var green2 = M(Tex.Grass, 0x6A7A40).As(Kind.Lawn); var play = M(Tex.Grass, 0x587A38).As(Kind.Lawn); var walk = M(Tex.Concrete, 0xC9BEA9); var road = Tarmac;
        var tan = M(Tex.Plaster, 0xC7B08F); var pale = M(Tex.Plaster, 0xD8C7AA); var block = M(Tex.Brick, 0xB49A78); var tile = M(Tex.Shingle, 0x7F5B49); var flat = M(Tex.Membrane, 0xC9BEA8); var white = M(Tex.Membrane, 0xDAD9D3); var trim = Pt(0x8C7A62); var gr = Pt(green); var nv = Pt(navy); var bank = Pt(0x3A5F4F);
        Hill(lawn, k => k switch { 0 or 1 or 2 => walk, 3 or 4 => walk, 6 or 7 or 11 or 12 or 13 or 14 or 18 => green2, 8 or 9 or 10 => road, 15 or 17 => play, _ => lawn });

        // ------------------------------------------------------------ the big lot: rows that slant, under roofs of solar panels
        const float cs = 0.9205f, sn = 0.3907f, ox = -45, oz = 215; (float x, float z) W2(float u, float v) => (ox + cs * u + sn * v, oz - sn * u + cs * v); static float Bottom(float u) => (-46.5f + 0.8141f * u) / 0.7408f; static float Upper(float u, float z) => (z - oz + sn * u) / cs;
        var glass = M(Tex.Solar, 0x24304A); float[] rows = { 30, 12.6f, -4.8f, -22.2f, -39.6f, -57 };
        Lean(9, () =>
        {
            Push(ox, 0, oz, 23); foreach (float c in rows)
            {
                float a = Bottom(c) + 9, b = Upper(c - 5, 242); if (c < -50) { Bays(c, Bottom(c + 5.2f) + 10, c + 5.2f, b - 6, true, 1); Bays(c - 5.2f, -112, c, -52, true, -1); Roofs(c, a + 7, -30, c - 6.6f, c + 6.6f); Roofs(c, -28, b - 7, c - 0.1f, c + 6.6f); continue; }
                Bays(c - 5.2f, a, c, b, true, -1); Bays(c, Bottom(c + 5.2f) + 10, c + 5.2f, b, true, 1); Roofs(c, a + 4, b - 1, c - 6.6f, c + 6.6f);
            }
            Pop(); // grass where the slanting rows leave corners
            Poly(stackalloc Vector3[] { new(-9, 0.09f, 181), new(11.9f, 0.09f, 239), new(11.9f, 0.09f, 157), new(-3, 0.09f, 157) }, lawn); Poly(stackalloc Vector3[] { new(-105.9f, 0.09f, 244), new(-95, 0.09f, 244), new(-105.9f, 0.09f, 219) }, lawn); Poly(stackalloc Vector3[] { new(-12, 0.09f, 179), new(-5, 0.09f, 156.2f), new(-62, 0.09f, 156.2f) }, green2);
            void Roofs(float c, float a, float b, float x0, float x1) { int n = Math.Max(1, (int)MathF.Round((b - a) / 36)); float l = (b - a) / n; for (int i = 0; i < n; i++) { float z0 = a + i * l + 0.8f, z1 = a + (i + 1) * l - 0.8f; Box(x0, 3.5f, z0, x1, 3.75f, z1, Steel, Side.All, glass); NearA(() => { for (float z = z0 + 3; z < z1; z += 9.4f) { BoxC(c, 0, z, 0.3f, 3.5f, 0.3f, Steel); Bar(new(x0 + 0.3f, 3.4f, z), new(x1 - 0.3f, 3.4f, z), 0.2f, 0.3f, Steel); } }); } }
        });
        // where the lot ends in the hillside
        Lean(8, () => { Poly(stackalloc Vector3[] { new(-165, 0.09f, 199.9f), new(-128, 0.09f, 199.9f), new(-141.5f, 0.09f, 168), new(-165, 0.09f, 168) }, lawn); Poly(stackalloc Vector3[] { new(-128, 0.09f, 125.6f), new(-70.1f, 0.09f, 152.2f), new(-70.1f, 0.09f, 122.1f), new(-128, 0.09f, 122.1f) }, green2); });
        for (int i = 0; i < 9; i++) { T(-122 + i * 6.4f, 125.6f + i * 1.4f, R.F(6, 10), i % 3); if (i < 6) T(9.4f, 164 + i * 11, R.F(5, 9), i % 3); if (i < 5) T(-52 + i * 9, 158.6f + i * 1.2f, R.F(5, 8), 1); }
        Lane(7, road, 0.1f, 5, false, (4, 254.9f), (4, 248), (-84, 248)); Lane(7, road, 0.1f, 5, false, (-62, 254.9f), (-62, 246)); { var a = W2(38.7f, Bottom(38.7f)); var b = W2(-48.3f, Bottom(-48.3f)); Lane(7, road, 0.1f, 0, false, a, b, (-153, 129)); }
        foreach (float u in new[] { 38.7f, 21.3f, 3.9f, -13.5f, -30.9f, -48.3f }) { float m = u > -5 ? 4 : -62; Drive((m, 255), (m, u > 30 ? 244 : 248), W2(u, Upper(u, u > 30 ? 236 : 248)), W2(u, Bottom(u))); }
        var turn = new[] { (-62f, 255f), (-62f, 248f), W2(-48.3f, Upper(-48.3f, 248)), W2(-48.3f, Bottom(-48.3f)) }; void Far2(params (float x, float z)[] more) { var l = new List<(float x, float z)>(turn); l.AddRange(more); Drive(l.ToArray()); } Far2(W2(-65.7f, -120), W2(-65.7f, -52));

        // ------------------------------------------------------------ the lot on the hill, five rows
        Lean(10, () =>
        {
            foreach (var (z, d) in new[] { (131.3f, -1), (136.5f, 1), (149f, -1), (154.2f, 1), (166.6f, -1) }) Stalls(-298, z, 52, d);
            foreach (var (z0, z1) in new[] { (129.6f, 136.3f), (136.7f, 143.4f), (147.4f, 161f) }) for (int i = 0; i < 3; i++) { float x0 = -297 + i * 45.4f, x1 = x0 + 43.6f; Box(x0, 3.5f, z0, x1, 3.75f, z1, Steel, Side.All, glass); float mid = z1 < 140 ? 136.1f : z0 < 140 ? 136.9f : 154.2f; NearA(() => { for (float x = x0 + 4; x < x1; x += 8.8f) { BoxC(x, 0, mid, 0.3f, 3.5f, 0.3f, Steel); Bar(new(x, 3.4f, z0 + 0.3f), new(x, 3.4f, z1 - 0.3f), 0.2f, 0.3f, Steel); } }); }
        });
        foreach (float z in new[] { 127.6f, 145.2f, 162.9f }) { float v = (z - oz + sn * -65.7f) / cs, x = W2(-65.7f, v).x; Lane(7, road, 0.1f, 0, false, (-163, z), (x, z)); if (z < 130) Far2((-153, z), (-300, z)); else Far2(W2(-65.7f, -120), (x, z), (-300, z)); }

        // ------------------------------------------------------------ Maverick Way: two lanes in, two out, palms between them, the circle at its end
        Lane(6.6f, road, 0.1f, 6, false, (57, 254.9f), (52, 236), (46, 217), (41, 196), (43, 184)); Lane(6.6f, road, 0.1f, 6, false, (20, 184), (27, 196), (33, 208), (39, 228), (45, 254.9f)); var circle = new (float x, float z)[16]; for (int i = 0; i < 16; i++) { float a = i * MathF.Tau / 16; circle[i] = (30.5f + MathF.Cos(a) * 14, 174 + MathF.Sin(a) * 14); } Lane(7.4f, road, 0.105f, 4, true, circle);
        On(30.5f, 174, 0, () => { Disc(0, 0, 0.12f, 10.2f, 28, M(Tex.Leaves, 0x4F5F36).As(Kind.Lawn)); Ring(0, 0, 0.2f, 9.9f, 10.3f, 28, Conc); for (int i = 0; i < 7; i++) Shrub(MathF.Cos(i * 0.9f) * 6.4f, MathF.Sin(i * 0.9f) * 6.4f, 1.3f, 1.1f, i % 2 == 0 ? 0x4C6130u : 0x8A4F5Au); });
        foreach (var (x, z, h) in new[] { (30f, 174f, 17f), (25, 171, 14), (36, 177, 15), (31, 180, 13), (27, 178, 16), (37, 170, 13), (35, 200, 14), (39, 211, 15), (44, 225, 14), (49, 240, 15), (62, 224, 13), (60, 208, 12), (66, 246, 14), (22, 206, 12), (31, 236, 13) }) T(x, z, h, 5); foreach (var (x, z) in new[] { (17f, 199f), (21, 214), (27, 226), (34, 246), (56, 200), (59, 216), (64, 232), (68, 238) }) T(x, z, R.F(6, 10), R.I(3));
        On(70, 251.5f, -8, () => { Box(-9, 0, -0.35f, 9, 1.9f, 0.35f, block, Side.All); Box(-8.2f, 1.1f, 0.33f, 6.2f, 1.75f, 0.42f, pale, Side.All); BothFaces(() => Words("LA COSTA CANYON HIGH SCHOOL", -1, 1.2f, 0.46f, Sans, gr, gr, 0.42f, 0.03f, 13.6f)); Box(6.6f, 0, -0.5f, 9, 2.3f, 0.5f, block.Mul(0.93f), Side.All); }); for (int i = 0; i < 6; i++) T(63 + i * 3.4f, 246.5f - i * 0.3f, R.F(4, 6), 1);

        // ------------------------------------------------------------ the gym: one huge tile roof with a flat middle, lower wings, the entrance towards the circle
        OnFloor(90, 137, () =>
        {
            Push(87, 0, 137, 24.3f); var main = Rect(-17, -37, 18, 35); Walls(main, -1, 9.4f, tan); RimRoof(main, 9.4f, 11.5f, 4.4f, 1.3f, tile, trim, flat); var left = Rect(-32.5f, -13, -17, 33); Walls(left, -1, 4.7f, pale); RimRoof(left, 4.7f, 4.4f, 1.7f, 1.2f, tile, trim, flat); var right = Rect(18, -12, 30, 35); Walls(right, -1, 4.9f, pale); RimRoof(right, 4.9f, 3.6f, 1.5f, 1.1f, tile, trim, white); Machines(-4, -24, 5, 22, 9.9f, 9); Machines(-28, -7, -22, 27, 5, 4); Machines(22, -6, 26, 28, 5.2f, 5);
            Faces(main, (i, l) => { if (i == 0 || i == 2) for (int k = 0; k < 4; k++) Glaze(3 + k * 7.6f, 8.6f + k * 7.6f, 6.4f, 8.2f, 4, Trim.Black, trim); if (i == 0) { Doors(l / 2, 3, green, trim); Awning(l / 2, 9, 3.1f, 3, tile); } if (i == 2) { Doors(l / 2, 2, green, trim, 2.4f, false); Door(6, 0.02f, 3.4f, 3.2f, 0x9AA0A3, trim, false); } });
            Faces(right, (i, l) => { if (i == 1) for (int k = 0; k < 6; k++) { float x = 4 + k * 7.6f; if (k % 3 == 1) Doors(x, 2, green, trim); else Glaze(x - 2.4f, x + 2.4f, 1.1f, 3, 3, Trim.Black, trim); } });
            Faces(left, (i, l) =>
            {
                if (i == 3) { float c = l * 0.42f; Box(c - 11, 3.4f, 0, c + 11, 3.8f, 4.6f, tile, Side.All); NearA(() => { foreach (float x in new[] { c - 10.4f, c - 5.6f, c + 5.6f, c + 10.4f }) BoxC(x, 0, 4, 0.9f, 3.4f, 0.9f, block); }); Doors(c - 6.4f, 3, green, trim); Doors(c + 6.4f, 3, green, trim); Box(c - 3.4f, 3.4f, 0, c + 3.4f, 9.2f, 5.4f, pale, Side.All); foreach (float x in new[] { c - 3, c + 3 }) BoxC(x, 0, 4.9f, 0.9f, 3.4f, 0.9f, block); Push(0, 0, 5.4f); Words("GYMNASIUM", c, 7.7f, 0.78f, Sans, gr, gr, 0.02f, 0.05f, 6); Words("MAVERICKS", c, 4.5f, 0.6f, Sans, nv, nv, 0.02f, 0.04f, 5); Pop(); Doors(c, 2, green, trim); Glaze(l - 9, l - 3, 1.2f, 3, 3, Trim.Black, trim); }
                else for (int k = 0; k < (int)(l / 7); k++) Glaze(1.6f + k * 7, 5.8f + k * 7, 1.2f, 3, 3, Trim.Black, trim);
            }); Pop();
        });
        On(112, 192, 6, () => { var p = Rect(-11, -7, 11, 7); Walls(p, -0.5f, 5, tan); EdgeRoof(p, 5, 0.4f, white, tan, trim); Faces(p, (i, l) => { if (i == 0) for (int k = 0; k < 3; k++) Door(4 + k * 7, 0.02f, 4, 3.6f, 0x9AA0A3, trim, false); else if (i == 2) Doors(5, 2, green, trim); }); }); // stores by the courts

        // ------------------------------------------------------------ halls with brown tile roofs: open galleries upstairs, block piers, green doors
        var halls = new List<Vector2[]>(); Vector2[] P(params (float x, float z)[] q) { var p = Array.ConvertAll(q, v => new Vector2(v.x, v.z)); float a = 0; for (int i = 0; i < p.Length; i++) a += p[i].Cross(p[(i + 1) % p.Length]); if (a > 0) Array.Reverse(p); return p; }
        void Hall(int floors, params (float x, float z)[] q)
        {
            var p = P(q); halls.Add(p); const float fh = 3.8f; float h = floors * fh, cx = 0, cz = 0, least = 99; foreach (var v in p) { cx += v.X / p.Length; cz += v.Y / p.Length; } for (int i = 0; i < p.Length; i++) least = MathF.Min(least, p[i].DistanceTo(p[(i + 1) % p.Length])); OnFloor(cx, cz, () =>
            {
                Walls(p, -1, h, floors > 1 ? tan : pale); RimRoof(p, h, MathF.Min(3.6f, least * 0.32f), 1.45f, floors > 1 ? 2.2f : 1.2f, tile, trim, flat); Faces(p, (i, l) =>
                {
                    int n = Math.Max(1, (int)MathF.Round(l / 6.4f)); float w = l / n; bool deck = floors > 1 && l > 15; for (int f = 0; f < floors; f++) for (int k = 0; k < n; k++) { float c = (k + 0.5f) * w, y = f * fh; if (l < 5) continue; if ((k + f + i) % 3 == 1 && l > 9) { if (f == 0 || deck) Door(c - w * 0.2f, y + 0.02f, 1.1f, 2.3f, green, trim, f == 0); Glaze(c + w * 0.08f, c + w * 0.4f, y + 1, y + 2.8f, 2, Trim.Black, trim); } else Glaze(c - w * 0.36f, c + w * 0.36f, y + 1, y + 2.8f, 4, Trim.Black, trim); }
                    if (!deck) return; Box(0.2f, fh - 0.3f, 0, l - 0.2f, fh, 2, pale, Side.All); NearA(() => { for (int k = 0; k <= n; k++) { float x = Math.Clamp(k * w, 0.5f, l - 0.5f); Box(x - 0.4f, 0, 1.4f, x + 0.4f, h - 0.1f, 2.05f, block, Side.NoBottom); } Railing(new(0.2f, fh, 1.9f), new(l - 0.2f, fh, 1.9f), 1.05f, bank, 0.8f); });
                }); NearA(() => { for (int i = 0; i < 3; i++) AcUnit(cx + R.F(-2, 2), h + 0.2f, cz + R.F(-1.6f, 1.6f), R.F(1.6f, 2.4f), 1.2f, 1.5f); });
            });
        }
        Hall(1, (2, 149), (-44, 120), (-55, 136), (-8, 166)); Hall(1, (-87, 110), (-78, 117), (-70, 104), (-54, 114), (-48, 104), (-73, 87)); Hall(2, (-23, 102), (-15, 90), (-62, 57), (-70, 70)); // offices
        Hall(1, (-140, 108), (-128, 110), (-125, 90), (-137, 87)); Hall(2, (-114, 84), (-111, 63), (-144, 58), (-146, 70), (-125, 74), (-126, 83)); Hall(1, (-150, 70), (-148, 58), (-171, 55), (-173, 66)); Hall(2, (-203, 103), (-145, 110), (-143, 98), (-201, 91));
        Hall(2, (-209.5f, 86), (-208, 76), (-218, 74), (-214, 54), (-225, 53), (-230, 83)); Hall(1, (-244, 107), (-236, 85), (-247, 81), (-255, 103)); Hall(1, (-260, 110), (-257, 99), (-275, 93), (-278, 104)); Hall(2, (-244, 77), (-233, 80), (-223, 49), (-242, 43), (-246, 54), (-237, 56)); Hall(2, (-285, 92), (-273, 88), (-288, 53), (-300, 58));
        Hall(1, (-297, 51), (-279, 44), (-283, 34), (-301, 40)); Hall(2, (-274, 44), (-246, 34), (-248, 22), (-279, 33)); Hall(2, (-251, 0), (-284, 3), (-283, 14), (-250, 11)); Hall(2, (-287, 7), (-317, 11), (-316, 22), (-287, 18)); Hall(2, (-325, 3), (-312, 2), (-316, -27), (-329, -26)); Hall(1, (-319, -31), (-304, -33), (-306, -44), (-324, -42));
        Hall(1, (-300, -32), (-283, -23), (-277, -34), (-295, -43)); Hall(2, (-280, -21), (-249, -6), (-244, -17), (-274, -32)); Hall(2, (-239, -17), (-229, -29), (-257, -60), (-269, -47)); Hall(1, (-251, -65), (-235, -73), (-229, -82), (-233, -92), (-260, -84), (-267, -76), (-262, -66)); Hall(1, (-227, -74), (-222, -36), (-208, -38), (-212, -76));
        Hall(1, (-201, 31), (-178, 35), (-174, 16), (-198, 12)); Hall(1, (-197, 5), (-173, 8), (-171, -11), (-194, -14)); Hall(2, (-228, -88), (-188, -83), (-187, -97), (-226, -101)); Hall(1, (-156, -54), (-149, -68), (-136, -61), (-143, -47)); Hall(1, (-193, -33), (-154, -28), (-151, -46), (-189, -52));
        // flat-roofed shops
        { var p = P((-186, -80), (-179, -95), (-131, -76), (-137, -62)); OnFloor(-160, -78, () => { Walls(p, -1, 5.4f, tan); EdgeRoof(p, 5.4f, 0.5f, white, tan, trim); Band(p, 4.4f, 4.8f, 0.05f, gr); Faces(p, (i, l) => { for (int k = 0; k < (int)(l / 7); k++) if (k % 3 == 1) Door(3.5f + k * 7, 0.02f, 3.4f, 3.3f, green, trim, false); else Glaze(1.4f + k * 7, 5.6f + k * 7, 1.1f, 3.2f, 3, Trim.Black, trim); }); NearA(() => { for (int i = 0; i < 8; i++) AcUnit(-178 + i * 5.6f, 5.4f, -84 + i * 1.9f, 2.4f, 1.3f, 1.8f); }); }); }

        // tall signs of the school on the quad
        foreach (var (x, z, q) in new[] { (-2f, 100f, 20f), (-103f, 70f, -30f), (-240f, 34f, 60f) }) On(x, z, q, () => { Box(-1.5f, -0.5f, -0.6f, 1.5f, 8.6f, 0.6f, pale, Side.All); Box(-1.9f, -0.5f, -0.9f, 1.9f, 1.1f, 0.9f, block, Side.All); BothFaces(() => { Quad(new(-0.9f, 2.2f, 0.62f), new(0.9f, 2.2f, 0.62f), new(0.9f, 7.9f, 0.62f), new(-0.9f, 7.9f, 0.62f), gr); NearA(() => { for (int i = 0; i < 3; i++) Words("LCC"[i].ToString(), 0, 6.2f - i * 1.7f, 1.3f, Sans, White, White, 0.63f, 0.01f, 1.5f); }); }); });

        // ------------------------------------------------------------ the library: half a disc with ribs along its edge and a drum of glass, and the open-air theater across from it
        OnFloor(-166, 13, () =>
        {
            var l = new List<(float, float)> { (-168, 37), (-164.5f, 13) , (-162, -10) }; for (int i = 1; i < 14; i++) { float a = Mathf.DegToRad(-82 + i * 164f / 14); l.Add((-160.5f + MathF.Cos(a) * 25 + MathF.Sin(a) * -1.5f, 13.5f + MathF.Sin(a) * 23.5f)); } var p = P(l.ToArray()); Walls(p, -1, 7.6f, tan); EdgeRoof(p, 7.6f, 0.9f, flat, tan, trim); Faces(p, (i, w) => { if (w > 9) { Doors(w / 2, 4, green, trim); Glaze(1.5f, w * 0.3f, 1, 5.6f, 4, Trim.Black, trim, 2); Glaze(w * 0.7f, w - 1.5f, 1, 5.6f, 4, Trim.Black, trim, 2); return; } Glaze(0.8f, w - 0.8f, 1.1f, 5.8f, 3, Trim.Black, trim, 2); NearA(() => Box(-0.35f, 0, 0, 0.35f, 8.8f, 1.1f, block, Side.All)); }); Cyl(-157, 13.5f, 7.6f, 11, 5, 5, 20, tan.Facade(Fac.Lobby, Trim.Black), false); Cyl(-157, 13.5f, 11, 12.6f, 6, 0.3f, 20, tile); Machines(-152, 2, -143, 24, 7.6f, 4);
        });
        OnFloor(-206, 8, () =>
        {
            const float X0 = -206, Z0 = 8; int n = lod == Lod.Far ? 8 : 16; static Vector2 D(float a) => new(MathF.Sin(a), MathF.Cos(a)); Vector3 A(float r, float a, float y) { var d = D(a); return new(X0 + d.X * r, y, Z0 + d.Y * r); } for (int k = 0; k < n; k++)
            {
                float a = -MathF.PI + 0.12f + k * (MathF.PI - 0.24f) / n, b = -MathF.PI + 0.12f + (k + 1) * (MathF.PI - 0.24f) / n; for (int i = 0; i < 5; i++) { float r = 12.4f + i * 1.7f, y = 0.08f + 0.42f * i; Quad(A(r, b, y), A(r, a, y), A(r, a, y + 0.42f), A(r, b, y + 0.42f), pale); Quad(A(r + 1.7f, a, y + 0.42f), A(r + 1.7f, b, y + 0.42f), A(r, b, y + 0.42f), A(r, a, y + 0.42f), Conc); }
                Quad(A(26, a, -1), A(26, b, -1), A(26, b, 3.5f), A(26, a, 3.5f), tan); Quad(A(25.7f, b, 0), A(25.7f, a, 0), A(25.7f, a, 3.5f), A(25.7f, b, 3.5f), pale); Quad(A(27, a, 3.3f), A(27, b, 3.3f), A(21, b, 5), A(21, a, 5), tile); Quad(A(21, a, 4.8f), A(21, b, 4.8f), A(27, b, 3.1f), A(27, a, 3.1f), trim); Quad(A(21, b, 4.6f), A(21, a, 4.6f), A(21, a, 5), A(21, b, 5), trim); Quad(A(27, a, 3), A(27, b, 3), A(27, b, 3.3f), A(27, a, 3.3f), trim); if (k % 2 == 0) NearA(() => { var c = A(21.4f, a, 0); Cyl(c.X, c.Z, 0, 4.8f, 0.3f, 0.3f, 10, pale, false); });
            }
            foreach (float a in new[] { -MathF.PI + 0.12f, -0.12f }) for (int s = 0; s < 1; s++) { var q0 = A(20.9f, a, 0); var q1 = A(26, a, 0); bool back = a < -2; Vector3 H(Vector3 v, float y) => new(v.X, y, v.Z); if (back) Quad(H(q0, -1), H(q1, -1), H(q1, 3.5f), H(q0, 4.8f), tan); else Quad(H(q1, -1), H(q0, -1), H(q0, 4.8f), H(q1, 3.5f), tan); if (back) Quad(H(q1, -1), H(q0, -1), H(q0, 4.8f), H(q1, 3.5f), tan); else Quad(H(q0, -1), H(q1, -1), H(q1, 3.5f), H(q0, 4.8f), tan); var e0 = A(12.4f, a, 0); for (int i = 0; i < 5; i++) { var u0 = A(12.4f + i * 1.7f, a, 0); var u1 = A(14.1f + i * 1.7f, a, 0); float y = 0.5f + i * 0.42f; if (back) Quad(H(u0, 0), H(u1, 0), H(u1, y), H(u0, y), pale); else Quad(H(u1, 0), H(u0, 0), H(u0, y), H(u1, y), pale); } _ = e0; }
            Disc(X0, Z0, 0.09f, 12.4f, 28, walk); Box(X0 + 1, 0, Z0 - 6, X0 + 7, 0.8f, Z0 + 6, Conc, Side.NoBottom);
        });

        // ------------------------------------------------------------ the food hall with its yard
        OnFloor(-90, -20, () =>
        {
            var a = P((-129, -18), (-105, -7), (-94, -30), (-118, -41)); var b = P((-104, -6.6f), (-67, 12), (-58, -7), (-93.6f, -23.6f)); foreach (var p in new[] { a, b }) { Walls(p, -1, 5.6f, tan); EdgeRoof(p, 5.6f, 0.6f, p == a ? white : flat, tan, trim); Band(p, 4.5f, 4.9f, 0.05f, trim); Faces(p, (i, l) => { for (int k = 0; k < (int)(l / 6.4f); k++) if (k % 3 == 1) Doors(3.2f + k * 6.4f, 2, green, trim); else Glaze(0.9f + k * 6.4f, 5.5f + k * 6.4f, 1, 3.3f, 4, Trim.Black, trim); }); } NearA(() => { for (int i = 0; i < 6; i++) { AcUnit(-116 + i * 2.4f, 5.6f, -26 + i * 1.2f, 2.2f, 1.4f, 1.8f); AcUnit(-92 + i * 4.6f, 5.6f, -9 + i * 1.9f, 2.4f, 1.3f, 1.8f); } }); Poly(stackalloc Vector3[] { new(-86, 0.085f, -26), new(-62, 0.085f, -14.8f), new(-58, 0.085f, -23), new(-84, 0.085f, -38) }, Tarmac); Dumpster(-82, -29, 25); Dumpster(-79, -27.6f, 25, 0x2F5FA8); for (int i = 0; i < 6; i++) PicnicTable(-112 + i * 5.6f, -1.5f + i * 2.6f, i * 25);
        });

        // ------------------------------------------------------------ the theater: blocks that step up to the tower over the stage, the great door to the lawn
        OnFloor(-20, 5, () =>
        {
            void Block(float h, Mat roof, params (float x, float z)[] q) { var p = P(q); Walls(p, -1, h, tan); EdgeRoof(p, h, 0.5f, roof, tan, trim); }
            var fan = P((-56, 14), (-46, 20), (-23, 20), (-23, -10), (-37, -7), (-42, 0)); Walls(fan, -1, 6.4f, tan); RimRoof(fan, 6.4f, 7, 2.6f, 0.4f, tile, trim, flat); Block(4.6f, flat, (-41, -13), (-15, -24), (-9, -24), (-9, -8), (-36, -5)); Block(5.6f, flat, (-9, 13), (8, 4), (17, -10), (9, -15), (1, -10), (-9, -9)); Block(9.5f, flat, (-31, 21), (-23, 22), (-23, -9), (-31, -6)); Block(12.6f, flat, (-8, 15), (-1, 13), (-1, -5), (-8, -7)); Block(17.4f, flat, (-24, 17), (-7, 17), (-7, -9), (-24, -9)); Block(14.8f, flat, (-27, 13), (-24, 13), (-24, -5), (-27, -5));
            Push(-15.5f, 0, 17); Door(0, 0.02f, 8.4f, 6.6f, green, trim, false); foreach (float x in new[] { -6.6f, 6.6f }) Box(x - 1, 0, 0, x + 1, 9.6f, 2.4f, tan, Side.All); Box(-7.6f, 8.4f, 0, 7.6f, 9.6f, 2.4f, pale, Side.All); Pop(); NearA(() => { for (int i = 1; i < 6; i++) Band(P((-24, 17), (-7, 17), (-7, -9), (-24, -9)), i * 2.9f, i * 2.9f + 0.08f, 0.02f, trim); }); // joints between the blocks
            { var d = P((-15.5f, 30), (-5, 26.5f), (-1, 19), (-2, 17), (-29, 17), (-30, 19), (-26, 26.5f)); Poly(Array.ConvertAll(d, v => new Vector3(v.X, 0.09f, v.Y)), walk); } Push(-51, 0, 17, -31); Doors(0, 4, green, trim); Awning(0, 10, 3.2f, 3, pale); Pop();
        });

        // ------------------------------------------------------------ the stadium: red track, green turf, dark blue end zones, seats on the bank below the tennis courts
        OnFloor(250, 96, () =>
        {
            var red = M(Tex.Asphalt, 0x9C4038); var turf = M(Tex.Grass, 0x3C6E3A); var turf2 = M(Tex.Grass, 0x447A41); Push(250, 0, 96, 90); const float r = 36.2f, s = 42.2f, w = 9.4f; void Half2(float z0, float dir, float rad, float y, Mat m) { Span<Vector3> p = stackalloc Vector3[25]; for (int i = 0; i <= 24; i++) { float a = i * MathF.PI / 24; p[i] = new(MathF.Cos(a) * rad * dir, y, z0 - MathF.Sin(a) * rad * dir); } Poly(p, m); }
            Flat(-r - w, -s, r + w, s, 0.075f, red); Half2(-s, 1, r + w, 0.075f, red); Half2(s, -1, r + w, 0.075f, red); Flat(-28, -56, 28, 56, 0.085f, turf); for (int i = 0; i < 10; i += 2) Flat(-24.4f, -45.72f + i * 9.144f, 24.4f, -45.72f + (i + 1) * 9.144f, 0.087f, turf2); foreach (float d in new[] { -1f, 1 }) Flat(-24.4f, MathF.Min(d * 45.72f, d * 54.86f), 24.4f, MathF.Max(d * 45.72f, d * 54.86f), 0.088f, nv);
            NearA(() =>
            {
                const uint c = 0xDADAD6; const float y = 0.095f; for (int i = 0; i <= 8; i++) { float q = r + i * 1.17f; for (int e = 0; e < 2; e++) Ring(0, e == 0 ? s : -s, y, q - 0.03f, q + 0.03f, 20, PaintW, e == 0 ? -MathF.PI / 2 : MathF.PI / 2, MathF.PI); for (int k = -1; k <= 1; k += 2) Line(k * q, -s, k * q, s, 0.06f, c, y); }
                Frame(-24.4f, -54.86f, 24.4f, 54.86f, 0.16f, c, y); for (int i = -10; i <= 10; i++) Line(-24.4f, i * 4.572f, 24.4f, i * 4.572f, 0.13f, c, y); var ink = Pt(0xE8E8E4); foreach (float d in new[] { -1f, 1 }) { Push(new Transform3D(new Basis(Vector3.Up, d > 0 ? 0 : MathF.PI) * new Basis(Vector3.Right, -MathF.PI / 2), new Vector3(0, 0.1f, d * 52.9f))); Words("MAVERICKS", 0, 0, 5.2f, Sans, ink, ink, 0, 0.01f, 44); Pop(); Bar(new(0, 0, d * 57), new(0, 3.05f, d * 57), 0.2f, 0.2f, Yellow2); Bar(new(-2.8f, 3.05f, d * 55.6f), new(2.8f, 3.05f, d * 55.6f), 0.14f, 0.14f, Yellow2); Bar(new(0, 3.05f, d * 57), new(0, 3.05f, d * 55.6f), 0.14f, 0.14f, Yellow2); foreach (float x in new[] { -2.8f, 2.8f }) Bar(new(x, 3.05f, d * 55.6f), new(x, 9, d * 55.6f), 0.1f, 0.1f, Yellow2); }
            }); Pop();
            // three blocks of seats with stairs between them
            float step = MathF.Max(0.42f, (Gy(260, 163) - Gy(260, 146)) / 14); foreach (float x in new[] { 239.5f, 260.5f, 281 }) for (int i = 0; i < 14; i++) { float z = 146.6f + i * 1.12f, y = (i + 1) * step; Box(x - 9, -0.2f, z, x + 9, y, z + 1.12f, Conc, i == 13 ? Side.NoBottom : Side.Front | Side.Top | Side.Left | Side.Right); NearA(() => Box(x - 8.8f, y, z + 0.5f, x + 8.8f, y + 0.12f, z + 0.85f, M(Tex.Plain, 0xB9A98C), Side.NoBottom)); if (i == 13) Quad(new(x + 9, 0, z + 1.12f), new(x - 9, 0, z + 1.12f), new(x - 9, y, z + 1.12f), new(x + 9, y, z + 1.12f), Conc); }
            Box(253, 0, 163.2f, 268, 14 * step + 3.2f, 167, tan, Side.All, white); Push(260.5f, 14 * step, 163.2f, 180); Pane(-6.8f, 0.9f, 6.8f, 2.5f, 0.03f, Fac.WinDark, Trim.Navy, 7); Pop(); foreach (var (x, z, q) in new[] { (206f, 145f, 200f), (314, 145, 160f), (206, 48.6f, -20f), (314, 48.6f, 20f) }) Floodlight(x, z, 24, q); Push(173, 0, 52, 45); Box(-6, 3, -0.4f, 6, 8.4f, 0.4f, nv, Side.All); foreach (float x in new[] { -4f, 4 }) BoxC(x, 0, 0, 0.4f, 3, 0.4f, DarkSteel); BothFaces(() => NearA(() => { Words("MAVERICKS", 0, 6.9f, 1, Sans, White, White, 0.41f, 0.02f, 10); for (int k = 0; k < 6; k++) Quad(new(-4.8f + k * 1.7f, 4, 0.42f), new(-3.7f + k * 1.7f, 4, 0.42f), new(-3.7f + k * 1.7f, 5.9f, 0.42f), new(-4.8f + k * 1.7f, 5.9f, 0.42f), Black); })); Pop();
            foreach (var (x0, x1) in new[] { (259f, 279f), (226, 235) }) { Box(x0, 0, 48.2f, x1, 2.7f, 50, pale, Side.All, tile); } // stores behind the track
        });
        foreach (float x in new[] { 229f, 250, 271, 291 }) Stairs(x, 164.6f, x, 146.6f, 2.2f); Wire(1.4f, 0x4E5A54, (161, 48.5f), (161, 145), (228, 145.6f)); Wire(1.4f, 0x4E5A54, (293, 145.6f), (341, 145.6f), (341, 48.5f), (161, 48.5f));

        // ------------------------------------------------------------ seven tennis courts, the ball courts and the roof over them
        OnFloor(260, 184, () =>
        {
            for (int i = 0; i < 7; i++) Court(236 + i * 16.2f, 184, 0, 0.94f, false, 0x4E5F96, 0x3F6F56); for (int i = 0; i < 4; i++) Court(149 + i * 19, 182.6f, 0, 0.94f, true, 0x9FA39C, 0xB9B6AA); foreach (float x in new[] { 244f, 277, 309 }) foreach (float z in new[] { 168f, 200 }) Floodlight(x, z, 11, z < 180 ? 0 : 180);
            Box(139.6f, 7.4f, 168.6f, 177.4f, 7.8f, 196.6f, Steel, Side.All, glass); NearA(() => { foreach (float x in new[] { 140.6f, 158.5f, 176.4f }) foreach (float z in new[] { 169.6f, 182.6f, 195.6f }) BoxC(x, 0, z, 0.5f, 7.4f, 0.5f, Steel); });
        }); Wire(3.2f, 0x35503F, (227.4f, 166.4f), (227.4f, 201.6f), (341.4f, 201.6f), (341.4f, 166.4f), (227.4f, 166.4f)); Lane(5.6f, road, 0.1f, 6, false, (341.8f, 206.6f), (193, 206.4f), (120, 206.6f), (84, 212), (62, 218), (50, 222)); for (int i = 0; i < 16; i++) T(110 + i * 14.6f, 211.4f + R.F(0, 2), R.F(5, 9), R.I(3));

        // ------------------------------------------------------------ soccer, softball and baseball
        OnFloor(133, 14, () =>
        {
            Push(133, 0, 14, 116); var g = M(Tex.Grass, 0x4F7E37); Flat(-27.5f, -45.5f, 27.5f, 45.5f, 0.075f, g); NearA(() => { const uint c = 0xD6D6D2; const float y = 0.09f; Frame(-26.5f, -44.5f, 26.5f, 44.5f, 0.13f, c, y); Line(-26.5f, 0, 26.5f, 0, 0.13f, c, y); Ring(0, 0, y, 8.2f, 8.33f, 26, PaintW); foreach (float d in new[] { -1f, 1 }) { Frame(-16, MathF.Min(d * 44.5f, d * 31), 16, MathF.Max(d * 44.5f, d * 31), 0.13f, c, y); foreach (float k in new[] { -3.66f, 3.66f }) Bar(new(k, 0, d * 44.5f), new(k, 2.4f, d * 44.5f), 0.12f, 0.12f, White); Bar(new(-3.66f, 2.4f, d * 44.5f), new(3.66f, 2.4f, d * 44.5f), 0.12f, 0.12f, White); } }); Pop();
        });
        Diamond(67, 67, 39, 18.3f, 34, play, false); Diamond(332, -22, -90, 27.4f, 78, play, true); Wire(1.6f, 0x4E5A54, (276, 42), (252, 26), (243, 4), (241, -22), (243, -48), (252, -70), (276, -86)); On(224, -20, 90, () => { Box(-5, 1.6f, -0.3f, 5, 6.4f, 0.3f, nv, Side.All); foreach (float x in new[] { -3.6f, 3.6f }) BoxC(x, 0, 0, 0.35f, 1.6f, 0.35f, DarkSteel); });

        // ------------------------------------------------------------ the ways of the campus
        Lane(6, road, 0.1f, 10, false, (12, 142), (-14, 125.5f), (-35, 112), (-47, 93), (-73, 74), (-87, 57), (-99, 55), (-122, 52), (-140, 49), (-176, 44), (-207, 39), (-223, 33), (-235, 19), (-236, -2), (-227, -15), (-213, -24), (-166, -19), (-143, -16), (-122, -4), (-91, 10), (-66, 22), (-74, 38), (-87, 57)); Lane(6, road, 0.1f, 8, false, (50, 100), (50, 83), (48, 57), (44, 17), (51, 0), (55, -17), (57, -28)); Lane(6, road, 0.1f, 8, false, (-128, 127), (-120, 114), (-104, 86), (-87, 57)); Lane(4.4f, M(Tex.Gravel, 0xA58F6C), 0.1f, 14, false, (55, -28), (30, -33), (-11, -38), (-47, -40), (-71, -52), (-118, -80), (-154, -99), (-203, -108), (-252, -106), (-330, -103)); // the fire road above the canyon
        Walk(2.6f, (-230, 113), (-224, 88), (-215.5f, 50), (-212, 40)); foreach (var q in new[] {
            new[] { (55f, 152f), (50, 138), (46, 131), (35, 116), (30, 94), (28, 80), (27, 67), (20, 57), (9, 39), (3, 21), (0, 12) }, new[] { (35f, 115f), (15, 116), (-4, 109), (-18, 106), (-40, 106) }, new[] { (-4f, 109f), (-10, 92), (-27, 29) }, new[] { (-10f, 92f), (-19, 86), (-56, 60), (-64, 55) }, new[] { (-66f, 22f), (-48, 25), (-26, 18), (-11, 24) },
            new[] { (-176f, 44f), (-175, 37), (-169, 40) }, new[] { (-207f, 39f), (-203, 26), (-201.5f, 8), (-198, -17), (-197, -24) }, new[] { (-176f, 44f), (-176, 54), (-180, 70), (-191, 89) }, new[] { (-180f, 70f), (-162, 74), (-140, 74), (-122, 87), (-109, 96) }, new[] { (-236f, 2f), (-252, -3), (-282, -19), (-306, -29) }, new[] { (-315f, 29f), (-297, 27), (-251, 17), (-236, 13) }, new[] { (-230f, 27f), (-244, 37), (-254, 50) }, new[] { (-291f, 1f), (-301, -14), (-306, -29) },
            new[] { (-197f, -24f), (-194, -55), (-172, -52), (-157, -56), (-158, -71) }, new[] { (-215f, -23f), (-226, -34), (-250, -62) }, new[] { (-132f, -19f), (-123, -40), (-112, -58), (-127, -64) }, new[] { (-60f, 142f), (-62, 128), (-67, 107), (-54, 115), (-40, 106) } }) Walk(2.8f, Array.ConvertAll(q, v => ((float)v.Item1, (float)v.Item2)));
        On(-260, 67, 0, () => { Ring(0, 0, 0.1f, 15.6f, 18, 32, walk); Disc(0, 0, 0.095f, 4, 20, walk); }); foreach (var (x, z, h) in new[] { (-260f, 67f, 11f), (-268, 74, 8), (-252, 74, 8), (-268, 60, 8), (-252, 60, 9) }) T(x, z, h, 0); // the round garden
        // a dry creek of stones along the lawn, with two bridges
        Lane(3.4f, M(Tex.Cobble, 0xA99B86), 0.085f, 8, false, (-118, 42), (-100, 38), (-72, 31), (-50, 29), (-27, 30), (-10, 26), (4, 15)); NearA(() => { for (int i = 0; i < 46; i++) { float t = i / 45f * 5.99f; var q = new[] { new Vector2(-118, 42), new(-100, 38), new(-72, 31), new(-50, 29), new(-27, 30), new(-10, 26), new(4, 15) }; var p = q[(int)t].Lerp(q[(int)t + 1], t - (int)t) + new Vector2(R.F(-1.8f, 1.8f), R.F(-1.8f, 1.8f)); if (MathF.Abs(p.X + 71) < 5 || MathF.Abs(p.X + 27) < 2.4f) continue; float s = R.F(0.4f, 1); BoxC(p.X, Gy(p.X, p.Y), p.Y, s, s * 0.6f, s * 0.8f, M(Tex.Stone, i % 3 == 0 ? 0xB8A78Fu : 0x9A8D7Cu)); } });
        Stairs(-64, 55, -50, 50, 3); Stairs(-132, -19, -124, -14, 3); Stairs(133, 163, 124, 152, 3);

        // ------------------------------------------------------------ trees: old ones between the halls, scrub on the canyon side
        foreach (var (x, z) in new[] { (-101f, 48f), (-12, 138), (-62, 39), (-41, 150), (-6, 127), (-25, 158), (24, 127), (-92, 26), (-75, 49), (7, 128), (-24, 115), (-51, 37), (-25, 128), (11, 88) }) T(x, z, 8, 12);
        foreach (var (x, z) in new[] { (-150f, 84f), (-156, 86), (-164, 82), (-178, 78), (-184, 82), (-154, 77), (-120, 98), (-117, 104), (-152, 52), (-128, 40), (-218, 46), (-198, 47), (-209, -42), (-200, -40), (-214, -30), (-243, 8), (-240, -8), (-268, 20), (-262, 14), (-290, 28), (-306, 6), (-300, -6), (-296, -14), (-262, -30), (-236, -48), (-216, -80), (-180, -62), (-168, -64), (-142, -36), (-140, -26), (-240, 62), (-206, 64), (-268, 86), (-264, 34), (-309, 45), (-306, 66), (-296, 78), (-312, -48), (-292, -52), (-283, -60), (-246, 92), (-226, 94), (-160, 62), (-88, 78), (-80, 84), (-54, 98), (-8, 102), (4, 100), (-34, 116), (-86, 40), (-55, 44), (-32, 42), (16, 70), (18, 44), (12, 30) }) T(x, z, 6, 11);
        // more of them wherever there is room between halls and ways
        var ways = new[] { new Vector2[] { new(12, 142), new(-14, 125.5f), new(-35, 112), new(-47, 93), new(-73, 74), new(-87, 57), new(-99, 55), new(-140, 49), new(-176, 44), new(-207, 39), new(-223, 33), new(-235, 19), new(-236, -2), new(-227, -15), new(-213, -24), new(-166, -19), new(-143, -16), new(-122, -4), new(-91, 10), new(-66, 22), new(-74, 38), new(-87, 57) }, new Vector2[] { new(-120, 114), new(-104, 86), new(-87, 57) }, new Vector2[] { new(-315, 29), new(-251, 17), new(-236, 13) }, new Vector2[] { new(-236, 2), new(-282, -19), new(-306, -29) }, new Vector2[] { new(-176, 54), new(-180, 70), new(-140, 74), new(-109, 96) }, new Vector2[] { new(-197, -24), new(-194, -55), new(-157, -56) }, new Vector2[] { new(-215, -23), new(-250, -62) }, new Vector2[] { new(-4, 109), new(-10, 92), new(-27, 29) }, new Vector2[] { new(-10, 92), new(-64, 55) }, new Vector2[] { new(50, 138), new(35, 116), new(-4, 109), new(-40, 106) } };
        float To2(Vector2 p, Vector2[] l, bool ring) { float d = 1e9f; for (int i = ring ? 0 : 1; i < l.Length; i++) d = MathF.Min(d, p.DistanceTo(Geometry2D.GetClosestPointToSegment(p, l[(i + l.Length - 1) % l.Length], l[i]))); return d; }
        for (int i = 0, n = 0; i < 700 && n < 130; i++) { var p = new Vector2(R.F(-328, 4), R.F(-94, 114)); if (p.DistanceTo(new(-206, 8)) < 31 || p.DistanceTo(new(-158, 13)) < 34 || p.DistanceTo(new(-260, 67)) < 20 || p.X > -132 && p.Y < 26 || p.X > -56 && p.Y < 60 && p.X < -4 || p.X > -186 && p.Y < -60) continue; bool free = true; foreach (var h in halls) if (Geometry2D.IsPointInPolygon(p, h) || To2(p, h, true) < 4.6f) { free = false; break; } if (free) foreach (var w in ways) if (To2(p, w, false) < 5) { free = false; break; } if (!free) continue; T(p.X, p.Y, R.F(6, 12), R.Chance(0.12f) ? 5 : R.I(3)); n++; }
        for (int i = 0; i < 26; i++) T(-318 + i * 7.4f, 119.6f + R.F(-1.4f, 1), R.F(5, 9), R.I(3)); for (int i = 0; i < 70; i++) { float x = R.F(-330, 200), z = R.F(-127, -108); T(x, z, R.F(2.6f, 5), 1); } for (int i = 0; i < 44; i++) { float x = R.F(-328, -130), z = R.F(180, 252); if (x > -150 + (252 - z) * -0.2f) continue; T(x, z, R.F(3, 7), R.I(3)); } for (int i = 0; i < 40; i++) T(R.F(74, 338), R.F(218, 252), R.F(3, 8), R.I(3)); for (int i = 0; i < 14; i++) T(24 + R.F(0, 12), R.F(-26, 90), R.F(4, 8), R.I(3));
        To = lod; Pop(); Top = 18 + MathF.Max(0, Terraces.Span(S).high);
    }
    static readonly Mat Yellow2 = M(Tex.Plain, 0xE0B32C);
}