using System;
using Godot;

namespace CityGame;

// Landmarks of San Diego County, eighth part: the Leucadian on the coast highway. The two high schools are in LotSchoolA.cs and LotSchoolB.cs.
sealed partial class Lot
{
    /// <summary>A low roadside bar with three stripes that drop down its long side, a tall sign on one pole and one palm. The short side looks at the highway, the long one at the parking lot.</summary>
    void LmLeucadian()
    {
        var lod = To; var wall = M(Tex.Plaster, 0xDCD9D0); var trim = Pt(0x26282A); var frame = Pt(0x3A2A20); uint green = 0x20332C, gold = 0xE3A62B, orange = 0xDD6A1E; Base(M(Tex.Asphalt, 0x5A5B5E), 0x8A867C); Rigid(0, 0);
        const float x0 = -18.6f, x1 = -6.2f, z1 = 19, z0 = -6.4f, step = 3.4f, h = 3.5f, back = 4.0f; // the back part is a little higher
        Walls(Rect(x0, step, x1, z1), 0, h, wall); Walls(Rect(x0, z0, x1, step), 0, back, wall); var skin = M(Tex.Membrane, 0x8F969C); Cap(Rect(x0, step, x1, z1), h + 0.05f, skin); Cap(Rect(x0, z0, x1, step), back + 0.05f, skin); Top = 9.4f;
        // black eaves that stand out all around
        void Eaves(float a, float b, float y, float o) { Box(x0 - o, y - 0.12f, a, x1 + o, y + 0.3f, b, trim, Side.All, skin); } Eaves(step - 0.2f, z1 + 0.9f, h, 0.9f); Eaves(z0 - 0.35f, step + 0.35f, back, 0.45f);
        // two rooms added behind, and a store with its own roof
        Walls(Rect(-17.4f, -13.4f, -8.6f, z0), 0, 3.1f, wall.Mul(0.95f)); Box(-17.7f, 3.0f, -13.7f, -8.3f, 3.3f, z0, trim, Side.All, skin); Push(-13, 0, -13.4f, 180); Door(-2.2f, 0, 1f, 2.1f, 0x4B4B48, trim); Pane(1, 1.3f, 2.4f, 2.1f, 0.03f, Fac.WinDark, Trim.DarkGrey); OnlyNear(() => { Tube(new(3.6f, 0, 0.12f), new(3.6f, 3, 0.12f), 0.05f, 6, Galv); Tube(new(-3.6f, 1.2f, 0.1f), new(-3.6f, 3, 0.1f), 0.035f, 5, Galv); BoxC(-3.6f, 0.8f, 0.12f, 0.4f, 0.6f, 0.2f, Galv); }); Pop();

        // the three stripes: along the top of the street side and of the long side, down in one slant, and along its foot to the end
        void Stripes(Func<int, Vector2[]> line) { uint[] c = { green, gold, orange }; for (int k = 0; k < 3; k++) { var q = line(k); for (int i = 0; i + 1 < q.Length; i++) { Vector2 a = q[i], b = q[i + 1]; Quad(new(a.X, a.Y - 0.13f, 0.02f), new(b.X, b.Y - 0.13f, 0.02f), new(b.X, b.Y + 0.13f, 0.02f), new(a.X, a.Y + 0.13f, 0.02f), Pt(c[k])); } } }
        Push(OnWall(new(x0, 0, z1), new(x1, 0, z1))); Stripes(k => new Vector2[] { new(0, 3.12f - k * 0.26f), new(x1 - x0, 3.12f - k * 0.26f) });
        void Glazed(float cx, float y, float w, float t, int cols) { Pane(cx - w / 2, y, cx + w / 2, y + t, 0.03f, Fac.WinDark, Trim.Brown, cols, 1); OnlyNear(() => { foreach (var (a, b, c, d) in new[] { (cx - w / 2 - 0.12f, y - 0.12f, cx + w / 2 + 0.12f, y), (cx - w / 2 - 0.12f, y + t, cx + w / 2 + 0.12f, y + t + 0.12f), (cx - w / 2 - 0.12f, y, cx - w / 2, y + t), (cx + w / 2, y, cx + w / 2 + 0.12f, y + t) }) Box(a, b, 0, c, d, 0.1f, frame, Side.All); }); }
        Glazed(1.9f, 0.95f, 1.5f, 1.3f, 1); Door(4.7f, 0, 1.05f, 2.15f, 0x3A2A20, frame, false); Glazed(9.4f, 0.85f, 3.6f, 1.5f, 3); OnlyNear(() => { BoxC(6.2f, 1.9f, 0.08f, 0.18f, 0.3f, 0.16f, trim); BoxC(6.2f, 1.95f, 0.12f, 0.1f, 0.2f, 0.16f, LampGlow); }); Pop();
        Push(OnWall(new(x1, 0, z1), new(x1, 0, z0))); float len = z1 - z0, cut = z1 - step; Stripes(k => new Vector2[] { new(0, 3.12f - k * 0.26f), new(9.5f - k * 0.13f, 3.12f - k * 0.26f), new(11.9f - k * 0.13f, 0.98f - k * 0.26f), new(len, 0.98f - k * 0.26f) });
        Glazed(5.7f, 0.85f, 4.4f, 1.5f, 3); Door(14.0f, 0, 1.05f, 2.15f, 0x23272B, trim, false); Glazed(17.5f, 1.15f, 1.7f, 1.15f, 2); Door(19.6f, 0, 1.0f, 2.1f, 0x1F2324, trim, false); Glazed(21.9f, 1.15f, 1.5f, 1.15f, 2); Door(24.3f, 0, 0.95f, 2.1f, 0x23272B, trim);
        OnlyNear(() => { foreach (float q in new[] { 12.9f, 18.6f, 23.2f }) { BoxC(q, 2.45f, 0.1f, 0.2f, 0.3f, 0.2f, trim); BoxC(q, 2.4f, 0.12f, 0.14f, 0.14f, 0.16f, LampGlow); } Tube(new(12.4f, 0, 0.09f), new(12.4f, h, 0.09f), 0.05f, 6, trim); Tube(new(cut + 0.4f, 0, 0.09f), new(cut + 0.4f, back, 0.09f), 0.05f, 6, trim); BoxC(4.0f, 1.1f, 0.05f, 0.5f, 0.75f, 0.05f, White); }); Pop();
        // the side that faces the neighbor, plain but for two small windows and a pipe
        Push(OnWall(new(x0, 0, z0), new(x0, 0, z1))); foreach (float q in new[] { 6f, 19f }) Glazed(q, 1.9f, 1.1f, 0.6f, 1); OnlyNear(() => Tube(new(12.5f, 0, 0.09f), new(12.5f, h, 0.09f), 0.05f, 6, wall.Mul(0.85f))); Pop();
        // on the roof
        OnlyNear(() => { AcUnit(-12, back, -1.5f, 2.4f, 1.3f, 1.7f); AcUnit(-15.8f, back, 0.8f, 1.5f, 1.0f, 1.3f); Vent(-9, back, 1.2f, 0.9f); Vent(-14, h, 8, 0.7f); Vent(-10.5f, h, 12, 0.6f); });

        // the sign: one pole through the edge of the roof, a long white box with black letters, lit from inside at night
        const float px = -5.35f, pz = 15.0f; Cyl(px, pz, 0, 7.4f, 0.17f, 0.17f, 10, trim, false); Push(px, 0, pz, 90);
        Box(-2.75f, 7.35f, -0.24f, 2.75f, 8.95f, 0.24f, trim, Side.All); BothFaces(() => { Quad(new(-2.6f, 7.5f, 0.25f), new(2.6f, 7.5f, 0.25f), new(2.6f, 8.8f, 0.25f), new(-2.6f, 8.8f, 0.25f), Pt(0xF2F1EC).Lit(0.95f)); Words("LEUCADIAN", 0, 7.66f, 0.98f, Slim with { Thick = 0.225f, Thin = 0.17f, Gap = 0.13f }, Pt(0x141414), Pt(0x141414), 0.255f, 0.015f, 4.85f); }); Pop();

        // a bed of stones, cactus and agave along the wall, and the palm
        Flat(x1, z0 + 1, x1 + 1.75f, z1 + 1.2f, 0.12f, M(Tex.Gravel, 0x9C8E78)); Flat(x0, z1, x1 + 1.75f, z1 + 1.9f, 0.115f, M(Tex.Gravel, 0x9C8E78)); Box(x1 + 1.7f, 0, z0 + 1, x1 + 1.85f, 0.16f, z1 + 1.9f, Conc); Palm(x1 + 0.95f, 6.4f, 9.5f); Flat(x0 + 4.0f, z1, x0 + 5.6f, hd, 0.13f, Slabs);
        OnlyNear(() =>
        {
            var rock = M(Tex.Stone, 0x8D7F6E); for (int i = 0; i < 17; i++) { float z = i < 12 ? z0 + 2 + i * 2.15f + R.F(-0.5f, 0.5f) : z1 + 1.1f, x = i < 12 ? x1 + R.F(0.6f, 1.3f) : -11 + (i - 12) * 1.1f, r = R.F(0.22f, 0.5f); if (MathF.Abs(z - 5) < 0.9f) continue; Push(x, 0.08f, z, R.F(0, 360)); Dome(0, 0, 0, r, 0.65f, 6, 2, rock.Mul(R.F(0.8f, 1.1f)), -0.5f); Pop(); }
            foreach (float z in new[] { 17.3f, 12.4f, 9.6f, 2.4f, -1.2f, -3.6f }) { float t = R.F(1.0f, 2.1f); Cyl(x1 + 0.6f, z, 0.1f, t, 0.11f, 0.09f, 7, Pt(0x5C7A4E)); if (t > 1.4f) { Bar(new(x1 + 0.6f, t * 0.5f, z), new(x1 + 0.6f, t * 0.55f, z + 0.35f), 0.11f, 0.11f, Pt(0x5C7A4E)); Cyl(x1 + 0.6f, z + 0.35f, t * 0.5f, t * 0.85f, 0.07f, 0.06f, 6, Pt(0x5C7A4E)); } }
            foreach (float z in new[] { 11, 8.2f, -2.4f, 14 }) for (int k = 0; k < 9; k++) { float a = k * MathF.Tau / 9; var c = new Vector3(x1 + 1.0f, 0.1f, z); var d = new Vector3(MathF.Cos(a), 0, MathF.Sin(a)); var s = new Vector3(-d.Z, 0, d.X) * 0.07f; Tri(c - s, c + s, c + d * 0.55f + Vector3.Up * 0.45f, Pt(0x7D9A86)); Tri(c + s, c - s, c + d * 0.55f + Vector3.Up * 0.45f, Pt(0x6C8976)); }
            foreach (var (x, z) in new[] { (-14.9f, z1 + 2.4f), (-12.9f, z1 + 2.4f), (x1 + 2.3f, z1 + 1.6f), (x1 + 2.3f, z1 - 1.2f) }) Cyl(x, z, 0, 1.1f, 0.09f, 0.09f, 8, Pt(0xE0B21E));
        });

        // the parking lot: one drive from the highway, places along the building and along the fence
        Mouth(4.4f, 9.6f, hd); Bays(x1 + 2.2f, -5.6f, x1 + 7.2f, 12.6f, true, -1); Bays(14.4f, -16.6f, 19.4f, 17.6f, true, 1); Route((7, hd), (5, 19), (5, -13.8f), (-2.4f, -13.8f)); Route((7, hd), (10.4f, 19), (10.4f, -14.6f)); Bays(-3.6f, -22.6f, 9.4f, -17.6f, false, -1);
        FenceWood(hw - 0.3f, -hd + 0.5f, hw - 0.3f, 4, 1.7f, 0x7A5A40); Hedge(hw - 0.5f, 5, hw - 0.5f, hd - 3.5f, 0.6f, 0.7f); FenceWood(-hw + 0.4f, -hd + 0.4f, hw - 0.4f, -hd + 0.4f, 1.8f, 0x7A5A40); FenceWood(-hw + 0.35f, -hd + 0.4f, -hw + 0.35f, -2, 1.8f, 0x7A5A40);
        OnlyNear(() => { var block = M(Tex.Brick, 0xA5523C); Box(-17.4f, 0, -20.8f, -17.2f, 1.7f, -16.4f, block, Side.All); Box(-17.4f, 0, -21, -11.4f, 1.7f, -20.8f, block, Side.All); Box(-11.4f, 0, -21, -11.2f, 1.7f, -16.4f, block, Side.All); Box(-17.0f, 0.1f, -16.5f, -11.6f, 1.6f, -16.42f, Pt(0x2F5A43), Side.All); }); Dumpster(-15.8f, -18.8f, 0); Dumpster(-13, -18.8f, 0, 0x3E4E5C); To = lod; YardLamp(11.5f, -19.5f, 0, 6, 1); BikeRack(-1.2f, 16.6f, 90, 4); Warped();
    }
}
