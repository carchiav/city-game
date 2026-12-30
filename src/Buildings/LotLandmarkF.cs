using System;
using Godot;

namespace CityGame;

// Landmarks of San Diego, sixth part: the library with its lattice dome, the shell on the bay, the round museum of airplanes. Outlines from the map, heights from what is written about them.
sealed partial class Lot
{
    /// <summary>A flat ring, seen from above.</summary>
    void RingF(float x, float z, float r0, float r1, float y, int n, Mat m) { for (int i = 0; i < n; i++) { float a = MathF.Tau * i / n, b = MathF.Tau * (i + 1) / n; Vector3 P(float r, float t) => new(x + MathF.Sin(t) * r, y, z + MathF.Cos(t) * r); Quad(P(r1, a), P(r1, b), P(r0, b), P(r0, a), m); } }
    /// <summary>A round wall with what a facade has on it.</summary>
    void DrumF(float x, float z, float r, float y0, float y1, int n, Mat m) => Walls(Ngon(x, z, r, n, 0.5f), y0, y1, m);

    // ------------------------------------------------------------ the central library

    void LmLibrary()
    {
        Base(Slabs, 0x8B877E); Rigid(0, 0); var con = M(Tex.Concrete, 0xCFC8BA); var pale = M(Tex.Concrete, 0xDDD8CC); var dark = M(Tex.Panel, 0x6E7478); var steel = M(Tex.Plain, 0xC9D0D4); var sheet = M(Tex.MetalRib, 0xD3D8DA); var glass = M(Tex.Panel, 0x8FA6AE).Facade(Fac.OfficeGlass, Trim.SpandrelGrey);
        const float x0 = -41, x1 = 41, y1 = 13.2f, y2 = 35.5f, dx = 8; float zb = -hd + 1.5f, zf = hd - 7, m0 = zb + 1, m1 = zf - 6, dz = (m0 + m1) / 2, R = Math.Min(21.5f, (m1 - m0) / 2 - 0.2f), glassR = R - 5.5f;
        // the foot: three floors behind tall arches of bare concrete, a court cut out of the corner
        var low = Rect(x0, zb, x1, zf); Walls(low, 0, y1, con); FlatRoof(low, y1, 0.9f, RoofLight, con, pale, 0.4f);
        Push(0, 0, zf + 5.5f); { var h = new (float, float, float, float, float)[9]; for (int i = 0; i < 9; i++) h[i] = (-36.4f + i * 9.1f, 7.6f, 0, 7.6f, 3.8f); HoleWallB(x0, x1, 0, 13.2f, 0, pale, 0.9f, true, h); Box(x0, 13.2f, -5.6f, x1, 13.8f, 0.2f, pale, Side.All); NearA(() => { foreach (var (c, w, _, sp, ri) in h) RimB(c, 0, w, sp, ri, 0, 0.3f, 0.12f, con, 14); }); } Pop();
        Push(0, 0, zf); for (int i = 0; i < 9; i++) { float c = -36.4f + i * 9.1f; Pane(c - 3.6f, 0.2f, c + 3.6f, 5.2f, 0.05f, i % 3 == 1 ? Fac.WinDoor : Fac.WinShop, Trim.DarkGrey, 3, 1); Pane(c - 3.6f, 5.8f, c + 3.6f, 11.8f, 0.05f, Fac.WinPicture, Trim.DarkGrey, 4, 2); } Pop();
        for (int s = -1; s <= 1; s += 2) { Push(s * x1, 0, (zb + zf) / 2, s * 90); for (int i = -2; i <= 2; i++) { ArchPaneB(i * 9.4f, 0.4f, 6.4f, 8, 3.2f, 0.05f, Fac.WinArch, Trim.DarkGrey, 4, 4, 14); NearA(() => RimB(i * 9.4f, 0.4f, 6.4f, 8, 3.2f, 0, 0.4f, 0.2f, pale, 14)); } Pop(); }
        // the block of books: plain concrete frames with long windows between them, a glass seam at the corner, balconies
        var mid = Rect(-26, m0, 36, m1); Walls(mid, y1, y2, con); for (int k = 0; k < 4; k++)
        {
            bool side = k % 2 == 1; float len = side ? m1 - m0 : 62, c0 = k == 0 ? 5 : k == 2 ? -5 : 0; Push(side ? (k == 1 ? 36 : -26) : 0, 0, side ? dz : k == 0 ? m1 : m0, k * 90); int n = side ? 5 : 7; float bay = len / n; float left = (side ? 0 : c0) - len / 2;
            for (int f = 0; f < 5; f++) { float y = y1 + 1.2f + f * 4.3f; for (int i = 0; i < n; i++) { if ((i * 5 + f * 3 + k) % 11 == 4) continue; Pane(left + i * bay + 0.7f, y, left + (i + 1) * bay - 0.7f, y + 3, 0.05f, Fac.WinPicture, Trim.DarkGrey, 4, 1); } NearA(() => { Box(left, y + 3.05f, 0, left + len, y + 3.3f, 0.75f, pale, Side.NoBottom | Side.Bottom); }); }
            NearA(() => { for (int i = 0; i <= n; i++) Box(left + i * bay - 0.4f, y1, 0, left + i * bay + 0.4f, y2, 0.5f, pale, Side.Front | Side.Left | Side.Right); }); Pop();
        }
        FlatRoof(mid, y2, 1.2f, RoofLight, con, pale, 0.4f); Box(-26.6f, y1, 9, -25.4f, y2 + 3, 16.6f, dark); Box(-35, y1, zb + 3, -26, 24, -6, con); FlatRoof(Rect(-35, zb + 3, -26, -6), 24, 0.6f, RoofLight, con, pale); NearA(() => { for (int i = 0; i < 4; i++) { Box(-39, y1 + 0.05f, -2 + i * 5, -28, y1 + 0.5f, 1 + i * 5, M(Tex.Leaves, 0x55693A)); } });
        // the reading room, three floors of glass, and over it the dome: eight sails of steel lattice that never quite meet
        Walls(Ngon(dx, dz, glassR, 24, 0.5f), y2, y2 + 12.5f, glass, 3.4f, 3); FlatRoof(Ngon(dx, dz, glassR + 1.1f, 24, 0.5f), y2 + 12.5f, 0.3f, sheet, steel, steel, 0.4f); Band(Ngon(dx, dz, glassR + 0.9f, 24, 0.5f), y2 - 0.2f, y2 + 0.8f, 0.4f, pale, 1);
        Push(dx, y2 + 0.4f, dz); for (int k = 0; k < 8; k++)
        {
            float mid0 = MathF.Tau * (k + 0.5f) / 8, half = MathF.Tau / 16 * 1.12f, rr = k % 2 == 0 ? R : R - 1.1f, top = k % 2 == 0 ? 0.93f : 0.84f; Vector3 At(float u, float v) { float edge = 1 - 0.55f * MathF.Abs(u) * v, t = v * top * MathF.PI / 2 * (1 - 0.10f * u * u), a = mid0 + u * half * edge, r = MathF.Cos(t) * rr, y = MathF.Sin(t) * 25.5f; return new(MathF.Sin(a) * r, y, MathF.Cos(a) * r); }
            var s = To; To = s & Lod.Far; if (To != 0) Skin((u, v) => At(u * 2 - 1, 0.24f + v * 0.76f), 4, 6, sheet, default, 0.8f); To = s & Lod.Near; if (To != 0)
            {
                const int nu = 6, nv = 11; for (int j = 0; j <= nv; j++) for (int i = 0; i <= nu; i++) { var p = At(i * 2f / nu - 1, j / (float)nv); if (j < nv) Bar(p, At(i * 2f / nu - 1, (j + 1f) / nv), i == 0 || i == nu ? 0.42f : 0.2f, i == 0 || i == nu ? 0.42f : 0.2f, steel); if (i < nu && (j % 2 == 0 || j == nv)) Bar(p, At((i + 1) * 2f / nu - 1, j / (float)nv), 0.17f, 0.17f, steel); }
                for (int j = 3; j < nv; j++) for (int i = 0; i < nu; i++) { if ((i * 7 + j * 3 + k * 5) % 9 == 0) continue; const float g = 0.09f; Vector3 C(float a, float b) => At((i + a) * 2f / nu - 1, (j + b) / nv) * 1.008f; Vector3 q = C(g, g), r = C(1 - g, g), t = C(1 - g, 1 - g), w = C(g, 1 - g); Quad(q, r, t, w, sheet); Quad(r, q, w, t, sheet.Mul(0.8f)); }
            }
            To = s;
        }
        Pop();
        // the square in front: a small dome of its own over the cafe, trees, steps, a wall to sit on
        Warped(); Pave(x0, zf + 5.5f, x1, hd - 0.4f, M(Tex.Paver, 0xC4BAA8), 0.08f); Rigid(0, 0); for (int i = 0; i < 7; i++) { float x = -36 + i * 12; TreeOf(x, hd - 2, 8 + i % 3, 1); if (i % 2 == 0) Bench(x + 5.5f, hd - 2.2f, 180); LampPost(x + 6.5f, hd - 1.4f, 4.4f); }
        Top = 62;
    }

    // ------------------------------------------------------------ the shell

    void LmShell()
    {
        Base(Lawn, 0x86827A); Rigid(0, 0); var cloth = M(Tex.Membrane, 0xF3F2EE); var hoop = M(Tex.Plain, 0xF7F7F4); var stage = M(Tex.Plank, 0x8A6A48); var black = M(Tex.Plain, 0x24272A); var con = M(Tex.Concrete, 0xC8C4BA); var lit = Glow(0xE9F2FF);
        // rings one behind the other, each lower and narrower than the one in front, white cloth between them; they lean forward a little
        const float zs = -6; const int rings = 8; (float w, float h, float z) Ring(int i) { float t = i / (rings - 1f), e = 1 - MathF.Pow(t, 1.7f) * 0.62f; return (14.6f * e, 17.2f * (1 - MathF.Pow(t, 1.5f) * 0.55f), zs - t * 19); }
        Vector3 On(int i, float a, float o = 0) { var (w, h, z) = Ring(i); float c = MathF.Cos(a), s = MathF.Sin(a); float low = c * MathF.Abs(c) * 0.06f; return new(-(c + low) * (w + o), 1.2f + MathF.Pow(MathF.Max(s, 0), 0.82f) * (h + o - 1.2f), z + s * 3.2f * (1 - i / (float)rings)); }
        for (int i = 0; i + 1 < rings; i++) { int k = i; Skin((u, v) => { float a = MathF.PI * v, sag = MathF.Sin(MathF.PI * u) * -0.28f; return On(k + 1, a, sag).Lerp(On(k, a, sag), u); }, 2, 22, cloth, default, 0.94f); }
        for (int i = 0; i < rings; i++) { int seg = 26; for (int k = 0; k < seg; k++) { float a = MathF.PI * k / seg, b = MathF.PI * (k + 1) / seg; Bar(On(i, a, 0.1f), On(i, b, 0.1f), i == 0 ? 0.6f : 0.34f, i == 0 ? 0.7f : 0.4f, hoop); if (i > 0) NearA(() => Bar(On(i, a, -0.32f), On(i, b, -0.32f), 0.09f, 0.09f, lit)); } }
        // the stage and what stands behind it
        var (bw, bh, bz) = Ring(rings - 1); Push(0, 0, bz + 0.3f); Vector2[] back = new Vector2[15]; for (int i = 0; i < 15; i++) { var p = On(rings - 1, MathF.PI * i / 14); back[i] = new(p.X, p.Y); } Array.Reverse(back); Poly(Array.ConvertAll(back, p => new Vector3(p.X, p.Y, 0)), black); Array.Reverse(back); Poly(Array.ConvertAll(back, p => new Vector3(p.X, p.Y, -0.3f)), cloth); Pop();
        Box(-15.5f, 0, zs - 20.5f, 15.5f, 1.4f, zs + 6, con, Side.NoBottom, stage); Steps(-10, zs + 6, 4, 1.4f, con); Steps(10, zs + 6, 4, 1.4f, con); Box(-25, 0, zs - 17, -15.5f, 5.4f, zs - 1, M(Tex.Panel, 0xE8E7E2)); Box(15.5f, 0, zs - 17, 25, 5.4f, zs - 1, M(Tex.Panel, 0xE8E7E2)); FlatRoof(Rect(-25, zs - 17, -15.5f, zs - 1), 5.4f, 0.4f, RoofLight, White, White); FlatRoof(Rect(15.5f, zs - 17, 25, zs - 1), 5.4f, 0.4f, RoofLight, White, White); for (int s = -1; s <= 1; s += 2) { Push(s * 20.2f, 0, zs - 1); Pane(-4, 0.2f, 4, 4.4f, 0.05f, Fac.WinShop, Trim.DarkGrey, 4, 1); Pop(); }
        NearA(() =>
        {   // towers for lamps and speakers, chairs and desks for the players
            for (int s = -1; s <= 1; s += 2) { float x = s * 17.6f; for (int k = 0; k < 4; k++) Bar(new(x + (k % 2 - 0.5f) * 1.2f, 0, zs + 2 + (k / 2 - 0.5f) * 1.2f), new(x + (k % 2 - 0.5f) * 1.2f, 14, zs + 2 + (k / 2 - 0.5f) * 1.2f), 0.14f, 0.14f, Steel); for (int y = 1; y < 8; y++) { Bar(new(x - 0.6f, y * 1.8f, zs + 2.6f), new(x + 0.6f, y * 1.8f, zs + 2.6f), 0.1f, 0.1f, Steel); Bar(new(x - 0.6f, y * 1.8f, zs + 1.4f), new(x + 0.6f, y * 1.8f, zs + 1.4f), 0.1f, 0.1f, Steel); } for (int i = 0; i < 7; i++) BoxC(x, 6.4f + i * 0.95f, zs + 3.1f + i * i * 0.03f, 1.5f, 0.85f, 0.7f, black, Side.All); }
            for (int r = 0; r < 4; r++) for (int i = 0; i < 9 + r * 2; i++) { float a = MathF.PI * (i + 0.5f) / (9 + r * 2), q = 4 + r * 2.1f; BoxC(MathF.Cos(a) * q, 1.4f, zs + 2.4f - MathF.Sin(a) * q, 0.45f, 0.5f, 0.45f, black); }
            BoxC(0, 1.4f, zs + 3.4f, 1.4f, 0.3f, 1.4f, black);
        });
        // rows of white chairs on the lawn, paths, a walk along the water behind the shell
        Warped(); float z0 = zs + 10; Pave(-30, z0 - 2.6f, 30, z0 - 0.4f, con, 0.09f); Pave(-1.6f, z0 - 0.4f, 1.6f, hd - 1, con, 0.09f); Pave(-hw + 0.5f, -hd + 0.5f, hw - 0.5f, zs - 22, con, 0.09f); foreach (float x in new[] { -27.5f, 25f }) Pave(x, zs - 22, x + 2.5f, hd - 1, con, 0.09f); Rigid(0, 0);
        NearA(() => { for (float z = z0 + 1; z < hd - 5; z += 1.5f) for (int s = -1; s <= 1; s += 2) for (int b = 0; b < 2; b++) { float a = s * (b == 0 ? 2.4f : 13.4f), e = s * (b == 0 ? 12.4f : 23.6f), l = Math.Min(a, e), r = Math.Max(a, e); Box(l, 0.42f, z - 0.22f, r, 0.5f, z + 0.22f, White, Side.Top | Side.Front | Side.Back); Box(l, 0.5f, z + 0.2f, r, 0.95f, z + 0.26f, White, Side.Front | Side.Back | Side.Top); } });
        for (int i = 0; i < 5; i++) for (int s = -1; s <= 1; s += 2) { Palm(s * 30, zs - 14 + i * 12, 10 + (i * 3 + s) % 4); if (i % 2 == 0) LampPost(s * 28.6f, zs - 8 + i * 12, 5); } Railing(new(-hw + 0.6f, 0, -hd + 0.6f), new(hw - 0.6f, 0, -hd + 0.6f), 1.1f, Steel, 0.8f);
        Top = 19;
    }

    // ------------------------------------------------------------ the round museum of airplanes

    void LmAirSpace()
    {
        Base(Lawn, 0x86827A); Rigid(0, 0); var wall = M(Tex.Plaster, 0xEDEBE4); var trim = M(Tex.Plaster, 0xDAD8D0); var blue = M(Tex.Plain, 0x1D4FA0); var neon = Glow(0x3E8BFF); var roof = M(Tex.Membrane, 0xC9C7C0); const float R = 46, r0 = 23, sx = -32, sz = 36, S = 15.5f; const float bx = 1, bz = -3;
        // the big ring around an open court: a smooth wall in two steps with ribs, a blue line under the edge
        DrumF(bx, bz, R, 0, 9.6f, 64, wall); DrumF(bx, bz, R - 3.4f, 9.6f, 12.2f, 64, wall); RingF(bx, bz, R - 3.4f, R, 9.6f, 64, roof); RingF(bx, bz, r0, R - 3.4f, 12.2f, 64, roof); Band(Ngon(bx, bz, R, 64, 0.5f), 9.2f, 9.7f, 0.35f, trim, 0.4f); Band(Ngon(bx, bz, R, 64, 0.5f), 8.3f, 8.65f, 0.12f, blue, 0); Band(Ngon(bx, bz, R - 3.4f, 64, 0.5f), 11.9f, 12.4f, 0.3f, trim, 0.4f); Push(bx, 0, bz); InnerD(r0, 0, 12.2f, 40, wall.Facade(Fac.OfficeGlass, Trim.SpandrelWhite)); Pop();
        NearA(() => { for (int i = 0; i < 48; i++) { float a = MathF.Tau * i / 48; var p = new Vector2(bx + MathF.Sin(a) * R, bz + MathF.Cos(a) * R); if (p.DistanceTo(new(sx, sz)) < S + 3) continue; Push(p.X, 0, p.Y, a * 57.29578f); Box(-0.45f, 0, 0, 0.45f, 8.1f, 0.4f, trim, Side.Front | Side.Left | Side.Right | Side.Top); Pop(); } });
        Disc(bx, bz, 0.09f, r0, 40, M(Tex.Paver, 0xC6BBA5)); Disc(bx, bz, 0.12f, 7, 28, Pond); RingF(bx, bz, 7, 8, 0.6f, 28, trim); DrumF(bx, bz, 8, 0, 0.6f, 28, trim); Plane(bx, 5.2f, bz + 1, 24, 13, 0xC9CED2, 0x1D4FA0, false); Bar(new(bx, 0, bz + 1), new(bx, 5, bz + 1), 0.5f, 0.5f, Steel);
        // the rotunda at the entrance: drums stacked like the teeth of a gear, with rings of blue light at night
        Push(sx, 0, sz, -30); DrumF(0, 0, S, 0, 11, 40, wall); (float r, float y)[] step = { (S - 1.6f, 14.2f), (S - 2.9f, 17.4f), (S - 4.2f, 20.6f), (S - 5.5f, 23.8f), (S - 6.8f, 26.6f) }; float y = 11, r = S; foreach (var (q, up) in step) { RingF(0, 0, q, r, y, 40, roof); DrumF(0, 0, q, y, up, 40, wall); Band(Ngon(0, 0, r, 40, 0.5f), y - 0.5f, y + 0.1f, 0.35f, trim, 0.5f); NearA(() => Band(Ngon(0, 0, r, 40, 0.5f), y - 0.85f, y - 0.6f, 0.28f, neon, 0.2f)); y = up; r = q; } Disc(0, 0, y, r, 40, roof); Band(Ngon(0, 0, r, 40, 0.5f), y - 0.4f, y + 0.5f, 0.3f, trim, 0.5f);
        NearA(() => { for (int i = 0; i < 40; i++) { float a = MathF.Tau * (i + 0.5f) / 40, lo = 11, rr = S; if (i % 2 == 0) foreach (var (q, up) in step) { Push(MathF.Sin(a) * q, 0, MathF.Cos(a) * q, a * 57.29578f); Box(-0.42f, lo, 0, 0.42f, up - 0.55f, 0.55f, trim, Side.Front | Side.Left | Side.Right | Side.Top); Pop(); lo = up; rr = q; } } });
        Push(0, 0, S - 0.6f); Box(-7.5f, 0, -1.5f, 7.5f, 8.6f, 1.6f, wall, Side.NoBottom); for (int i = -1; i <= 1; i++) { Pane(i * 4.3f - 1.7f, 0.15f, i * 4.3f + 1.7f, 6.6f, 1.65f, Fac.WinDoor, Trim.DarkGrey, 2, 2); } Box(-8.6f, 7, 0, 8.6f, 7.5f, 4, trim, Side.All); Box(-8.6f, 6.9f, 3.9f, 8.6f, 7.55f, 4.1f, blue, Side.All); NearA(() => { for (int i = -2; i <= 2; i++) Box(i * 4.3f - 2.35f, 0, 1.6f, i * 4.3f - 1.95f, 7, 2.1f, trim, Side.Front | Side.Left | Side.Right); TextD("AIR & SPACE", 0, 7.75f, 0.75f, 1.65f, blue); }); Steps(0, 1.6f, 14, 0.15f, trim); Pop(); Pop();
        // the forecourt with the black spy plane on its stand and a seaplane beside it
        Warped(); Pave(-hw + 1, sz + 3, 14, hd - 0.5f, M(Tex.Paver, 0xC6BBA5), 0.08f); Rigid(0, 0); Plane(8, 5.6f, 48.5f, 31, 17, 0x1E2023, 0x1E2023, true); foreach (float x in new[] { 1f, 15f }) Bar(new(x, 0, 48.5f), new(x, 5.2f, 48.5f), 0.45f, 0.45f, Steel); Plane(34, 3.4f, 46, 15, 11, 0xE6E8E8, 0x2A5DB0, true); Bar(new(34, 0, 46), new(34, 3, 46), 0.4f, 0.4f, Steel);
        for (int i = 0; i < 6; i++) Palm(-46 + i * 6.4f, hd - 1.6f, 12 + i * 5 % 4); for (int i = 0; i < 5; i++) TreeOf(44, -40 + i * 15, 9 + i % 3, 1); for (int i = 0; i < 4; i++) TreeOf(-47, -44 + i * 14, 9 + i % 2, 1); LampPost(-20, hd - 2, 5); LampPost(0, hd - 2, 5);

        // an airplane lying along x, nose to the left: a long body with a chine, a delta, two engines on it or none
        void Plane(float px, float py, float pz, float len, float span, uint body, uint mark, bool delta)
        {
            Push(px, py, pz, 14); var b = M(Tex.Plain, body); var k = M(Tex.Plain, mark); float h = len / 2; Vector3 V(float x, float y, float z) => new(x, y, z); (float x, float w, float t)[] cut = { (-h, 0.02f, 0.02f), (-h * 0.72f, 0.75f, 0.55f), (-h * 0.35f, 1.05f, 0.95f), (h * 0.3f, 1.1f, 0.95f), (h * 0.8f, 0.8f, 0.6f), (h, 0.12f, 0.1f) }; float sc = len / 24;
            for (int i = 0; i + 1 < cut.Length; i++) { var (xa, wa, ta) = cut[i]; var (xb, wb, tb) = cut[i + 1]; wa *= sc; wb *= sc; ta *= sc; tb *= sc; const int n = 8; for (int q = 0; q < n; q++) { float a = MathF.Tau * q / n, e = MathF.Tau * (q + 1) / n; Quad(V(xa, MathF.Sin(a) * ta, MathF.Cos(a) * wa), V(xb, MathF.Sin(a) * tb, MathF.Cos(a) * wb), V(xb, MathF.Sin(e) * tb, MathF.Cos(e) * wb), V(xa, MathF.Sin(e) * ta, MathF.Cos(e) * wa), b); } }
            for (int s = -1; s <= 1; s += 2) { float tip = s * span / 2; var a = V(delta ? -h * 0.1f : -h * 0.2f, 0, s * 0.7f * sc); var c = V(delta ? h * 0.72f : h * 0.12f, 0, s * 0.7f * sc); var d = V(delta ? h * 0.72f : h * 0.1f, 0, tip); var e = V(delta ? h * 0.52f : -h * 0.08f, 0, tip); foreach (int up in new[] { 1, -1 }) { var o = Vector3.Up * 0.09f * up; if (s * up > 0) { Tri(a + o, e + o, d + o, b); Tri(a + o, d + o, c + o, b); } else { Tri(a + o, d + o, e + o, b); Tri(a + o, c + o, d + o, b); } }
                if (delta) { float ez = s * span * 0.27f; Cyl2(-h * 0.02f, h * 0.86f, ez, 0.62f * sc, b); Tri(V(h * 0.42f, 0.4f, ez), V(h * 0.86f, 0.4f, ez), V(h * 0.84f, 2.9f * sc, ez - s * 0.7f * sc), k); Tri(V(h * 0.86f, 0.4f, ez), V(h * 0.42f, 0.4f, ez), V(h * 0.84f, 2.9f * sc, ez - s * 0.7f * sc), k); }
                else { Tri(V(h * 0.7f, 0, 0), V(h, 0.05f, s * 3 * sc), V(h, 0.05f, 0), b); Tri(V(h, 0.05f, s * 3 * sc), V(h * 0.7f, 0, 0), V(h, 0.05f, 0), b); } }
            if (!delta) { Tri(V(h * 0.6f, 0.3f, 0), V(h, 0.3f, 0), V(h, 3.2f * sc, 0), k); Tri(V(h, 0.3f, 0), V(h * 0.6f, 0.3f, 0), V(h, 3.2f * sc, 0), k); } Pop();
            void Cyl2(float xa, float xb, float z, float r, Mat m) { const int n = 8; for (int q = 0; q < n; q++) { float a = MathF.Tau * q / n, e = MathF.Tau * (q + 1) / n; Vector3 P(float x, float t, float f) => V(x, MathF.Sin(t) * r * f, z + MathF.Cos(t) * r * f); Quad(P(xa, a, 1), P(xb, a, 1), P(xb, e, 1), P(xa, e, 1), m); Tri(P(xa, e, 1), V(xa - r * 1.6f, 0, z), P(xa, a, 1), m); Tri(P(xb, a, 0.8f), V(xb, 0, z), P(xb, e, 0.8f), m); } }
        }
        Top = 28;
    }
}
