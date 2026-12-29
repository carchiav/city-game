using System;
using System.Collections.Generic;
using Godot;

namespace CityGame;

// Power, water and waste: the only looks with chimneys, tanks and cooling towers.
sealed partial class Lot
{
    // ------------------------------------------------------------ shapes shared by the big sites

    /// <summary>Rectangular block with a window grid and a flat roof.</summary>
    void Block(float x0, float z0, float x1, float z1, float y0, float fh, int floors, Mat wall, Fac st, Trim t, Mat coping, float parapet = 0.8f, Mat? roof = null)
    {
        var fp = Rect(x0, z0, x1, z1); float h = y0 + fh * floors; Walls(fp, y0, h, wall.Facade(st, t), FacadeStyles.BayWidth(st), floors); FlatRoof(fp, h, parapet, roof ?? RoofLight, wall, coping);
    }
    /// <summary>Surface of revolution from a list of (height, radius). inside: seen from within.</summary>
    void Lathe(float x, float z, ReadOnlySpan<Vector2> prof, int seg, Mat m, bool inside = false)
    {
        for (int l = 0; l < 2; l++)
        {
            if ((To & (Lod)(1 << l)) == 0) continue;
            var buf = l == 0 ? Near : Far; int step = l == 0 ? 1 : Math.Max(1, (prof.Length - 1) / 2), sg = l == 0 ? seg : 8, rows = 0, i0 = buf.Verts;
            for (int j = 0; ; j = Math.Min(j + step, prof.Length - 1))
            {
                int a = Math.Max(0, j - step), b = Math.Min(prof.Length - 1, j + step); float slope = (prof[a].Y - prof[b].Y) / MathF.Max(0.01f, prof[b].X - prof[a].X); rows++;
                for (int i = 0; i <= sg; i++)
                {
                    float an = MathF.Tau * i / sg; var d = new Vector3(MathF.Sin(an), 0, MathF.Cos(an)); var n = (X.Basis * new Vector3(d.X, slope, d.Z)).Normalized();
                    Vert(buf, X * new Vector3(x + d.X * prof[j].Y, prof[j].X, z + d.Z * prof[j].Y), inside ? -n : n, new Vector2(an * prof[0].Y, prof[j].X), default, m, 1, 0);
                }
                if (j == prof.Length - 1) break;
            }
            for (int j = 0; j < rows - 1; j++) for (int i = 0; i < sg; i++)
                {
                    int k = i0 + j * (sg + 1) + i, u = k + sg + 1;
                    if (inside) { buf.Tri(k, u + 1, k + 1); buf.Tri(k, u, u + 1); } else { buf.Tri(k, k + 1, u + 1); buf.Tri(k, u + 1, u); }
                }
        }
        Top = MathF.Max(Top, prof[^1].X);
    }
    /// <summary>Rounded heap of loose material or earth with a lumpy outline.</summary>
    void Mound(float cx, float cz, float rx, float rz, float h, float flat, Mat m, float rough = 0.1f, float y = 0.05f)
    {
        float s0 = R.F(0, 50); float J(float a, float t) => 1 + rough * (MathF.Sin(a * 3 + s0) * 0.6f + MathF.Sin(a * 5 + s0 * 2 + t * 4) * 0.4f);
        Vector3 P(float a, float t) { float r = 1 - t * (1 - flat), k = J(a, t), up = MathF.Sin(MathF.Min(1, t) * MathF.PI / 2); up = Mathf.Lerp(t, up, 0.55f); return new(cx + MathF.Sin(a) * rx * r * k, y + h * up * (1 + 0.25f * rough * MathF.Sin(a * 4 + s0 * 3)), cz + MathF.Cos(a) * rz * r * k); }
        for (int l = 0; l < 2; l++)
        {
            if ((To & (Lod)(1 << l)) == 0) continue;
            var buf = l == 0 ? Near : Far; int sg = l == 0 ? 28 : 8, rg = l == 0 ? 6 : 1, i0 = buf.Verts;
            for (int j = 0; j <= rg; j++) for (int i = 0; i <= sg; i++)
                {
                    float a = MathF.Tau * i / sg, t = (float)j / rg; var p = P(a, t); var n = (P(a + 0.12f, t) - P(a - 0.12f, t)).Cross(P(a, MathF.Min(1, t + 0.06f)) - P(a, MathF.Max(0, t - 0.06f))).Normalized(); if (n.Y < 0) n = -n;
                    Vert(buf, X * p, X.Basis * n, new Vector2(p.X, -p.Z), default, m, j == 0 ? 0.7f : 1, 0);
                }
            for (int j = 0; j < rg; j++) for (int i = 0; i < sg; i++) { int k = i0 + j * (sg + 1) + i, u = k + sg + 1; buf.Tri(k, k + 1, u + 1); buf.Tri(k, u + 1, u); }
            int c = Vert(buf, X * new Vector3(cx, y + h * 1.02f, cz), Vector3.Up, new Vector2(cx, -cz), default, m, 1, 0), top = i0 + rg * (sg + 1); for (int i = 0; i < sg; i++) buf.Tri(top + i, top + i + 1, c);
        }
        Top = MathF.Max(Top, h);
    }
    /// <summary>Tall chimney with warning bands, ladder and lights.</summary>
    void Stack(float x, float z, float h, float r0, float r1, Mat m, bool bands)
    {
        float hb = bands ? h * 0.72f : h, rb = Mathf.Lerp(r0, r1, hb / h); Cyl(x, z, 0, hb, r0, rb, 18, m, !bands, Black); var s = To;
        if (bands) for (int i = 0; i < 4; i++) { float a = i / 4f, b = (i + 1) / 4f; Cyl(x, z, Mathf.Lerp(hb, h, a), Mathf.Lerp(hb, h, b), Mathf.Lerp(rb, r1, a), Mathf.Lerp(rb, r1, b), 18, M(Tex.Plain, i % 2 == 0 ? 0xA8342Au : 0xD0CEC8u), i == 3, Black); }
        To &= Lod.Near; for (int k = 1; k <= 3; k++) { float y = h * (0.3f * k + 0.06f), r = Mathf.Lerp(r0, r1, y / h); Cyl(x, z, y, y + 0.25f, r + 1f, r + 1f, 18, DarkSteel); Cyl(x, z, y + 0.25f, y + 1.2f, r + 1f, r + 1f, 18, M(Tex.Plain, 0x6E7476), false); Lathe(x, z, stackalloc Vector2[] { new(y + 0.25f, r + 0.95f), new(y + 1.2f, r + 0.95f) }, 18, M(Tex.Plain, 0x5A6062), true); for (int q = 0; q < 4; q++) { float a = q * MathF.PI / 2; Dome(x + MathF.Sin(a) * (r + 1), y + 1.25f, z + MathF.Cos(a) * (r + 1), 0.3f, 1, 6, 2, RedBeacon, -0.8f); } }
        Box(x - 0.3f, 0, z + r0 * 0.9f, x + 0.3f, h * 0.36f, z + r0 + 0.25f, DarkSteel, Side.Front | Side.Left | Side.Right); To = s; Top = MathF.Max(Top, h);
    }
    void CoolingTower(float x, float z, float r, float h)
    {
        var con = M(Tex.Concrete, 0xB4B1A8); Span<Vector2> p = stackalloc Vector2[13]; for (int i = 0; i < 13; i++) { float t = i / 12f, k = (t - 0.72f) / 0.72f; p[i] = new(6 + t * (h - 6), r * MathF.Sqrt(0.36f + 0.55f * k * k) / MathF.Sqrt(0.36f + 0.55f)); }
        Lathe(x, z, p, 40, con); var s = To; To &= Lod.Near; Lathe(x, z, p[8..], 40, M(Tex.Concrete, 0x6E6C66), true); float rt = p[12].Y; Ring(x, z, h, rt - 0.5f, rt + 0.3f, 40, con); Cyl(x, z, h - 1.2f, h, rt + 0.3f, rt + 0.3f, 40, con, false);
        for (int i = 0; i < 20; i++) { float a = i * MathF.Tau / 20, b = a + MathF.Tau / 40; Bar(new(x + MathF.Sin(a) * r * 1.02f, 0, z + MathF.Cos(a) * r * 1.02f), new(x + MathF.Sin(b) * r, 6.2f, z + MathF.Cos(b) * r), 0.8f, 0.8f, con); Bar(new(x + MathF.Sin(b + 0.157f) * r * 1.02f, 0, z + MathF.Cos(b + 0.157f) * r * 1.02f), new(x + MathF.Sin(b) * r, 6.2f, z + MathF.Cos(b) * r), 0.8f, 0.8f, con); }
        To = s; Cyl(x, z, 0, 1.2f, r + 2, r + 2, 32, ConcDark, false); To = s & Lod.Near; Ring(x, z, 1.2f, r + 1.6f, r + 2, 32, ConcDark); Lathe(x, z, stackalloc Vector2[] { new(1.1f, r + 1.6f), new(1.2f, r + 1.6f) }, 32, ConcDark, true); To = s; Disc(x, z, 1.1f, r + 1.9f, 16, Pond); Disc(x, z, h * 0.8f, rt * 1.0f, 16, M(Tex.Plain, 0x22262A)); To = Lod.Near & s; Cyl(x, z, 1f, 6.2f, r * 0.9f, r * 0.88f, 24, M(Tex.Plain, 0x2C3032), false); To = s;
    }
    /// <summary>Big storage tank with stairs, rim and dome or floating roof.</summary>
    void Tank(float x, float z, float r, float h, Mat m, bool dome = true)
    {
        Cyl(x, z, 0, h, r, r, 28, m, !dome, M(Tex.SeamRoof, 0xA9ADAE)); if (dome) Dome(x, h, z, r, 0.22f, 28, 3, M(Tex.SeamRoof, 0xB4B8B9)); var s = To; To &= Lod.Near; Cyl(x, z, h - 0.15f, h + 0.1f, r + 0.15f, r + 0.15f, 28, DarkSteel, false); Ring(x, z, h + 0.1f, r - 0.02f, r + 0.15f, 28, DarkSteel);
        for (int i = 0; i < 14; i++) { float a = 0.6f + i * 0.13f, y = h * (i + 0.5f) / 14; Push(x + MathF.Sin(a) * (r + 0.5f), y, z + MathF.Cos(a) * (r + 0.5f), Mathf.RadToDeg(a)); BoxC(0, 0, 0, r * 0.13f + 0.1f, 0.12f, 0.9f, DarkSteel, Side.All); BoxC(0, 0.12f, 0.42f, r * 0.13f, 0.9f, 0.05f, M(Tex.Plain, 0xB08A2A), Side.Front | Side.Back); Pop(); } To = s; Top = MathF.Max(Top, h + (dome ? r * 0.22f : 0));
    }
    /// <summary>Overhead pipes on frames.</summary>
    void PipeRack(float x0, float z0, float x1, float z1, float y, int n)
    {
        var a = new Vector3(x0, 0, z0); var b = new Vector3(x1, 0, z1); float len = (b - a).Length(); Push(OnWall(a, b)); var s = To; To &= Lod.Near; for (float x = 1; x < len; x += 6) { for (int k = -1; k <= 1; k += 2) BoxC(x, 0, k * n * 0.35f, 0.25f, y, 0.25f, DarkSteel, Side.Ring); BoxC(x, y, 0, 0.25f, 0.25f, n * 0.75f + 0.4f, DarkSteel, Side.All); }
        for (int i = 0; i < n; i++) Tube(new(0, y + 0.5f, (i - (n - 1) / 2f) * 0.75f), new(len, y + 0.5f, (i - (n - 1) / 2f) * 0.75f), 0.2f + 0.08f * (i % 2), 8, i % 3 == 1 ? M(Tex.Plain, 0xA9ADAE) : i % 3 == 2 ? M(Tex.Plain, 0x55707E) : Steel); To = s; Pop();
    }
    /// <summary>Transformers, bus bars and line gantries behind a fence.</summary>
    void Switchyard(float x0, float z0, float x1, float z1)
    {
        Pave(x0, z0, x1, z1, Pebbles, 0.08f); FenceSteel(x0, z1, x0, z0, 2.4f, 0x7E8486, 0.8f); FenceSteel(x0, z0, x1, z0, 2.4f, 0x7E8486, 0.8f); FenceSteel(x1, z0, x1, z1, 2.4f, 0x7E8486, 0.8f); FenceSteel(x1, z1, x0, z1, 2.4f, 0x7E8486, 0.8f); var s = Save(); To &= Lod.Near; var g = M(Tex.Plain, 0x8E9AA0); var ins = M(Tex.Plain, 0x6E4030);
        int nx = Math.Max(1, (int)((x1 - x0) / 9)); for (int i = 0; i < nx; i++)
        {
            float x = x0 + (i + 0.5f) * (x1 - x0) / nx, z = z1 - 4f; BoxC(x, 0, z, 4.4f, 0.4f, 3.4f, Conc); BoxC(x, 0.4f, z, 2.8f, 2.6f, 1.7f, g); for (int k = -1; k <= 1; k += 2) for (int q = 0; q < 5; q++) BoxC(x + k * 1.75f, 0.7f, z - 0.7f + q * 0.35f, 0.5f, 2f, 0.12f, g.Mul(0.85f)); Tube(new(x - 1f, 3.6f, z), new(x + 1f, 3.6f, z), 0.35f, 8, g); for (int k = -1; k <= 1; k++) Cyl(x + k * 0.8f, z + 0.4f, 3f, 4.2f, 0.14f, 0.08f, 6, ins);
            for (float zz = z0 + 3; zz < z - 4; zz += 6) { for (int k = -1; k <= 1; k += 2) { BoxC(x + k * 3f, 0, zz, 0.3f, 8f, 0.3f, Steel, Side.Ring); } BoxC(x, 7.8f, zz, 6.6f, 0.35f, 0.35f, Steel, Side.All); for (int k = -1; k <= 1; k++) { Cyl(x + k * 2f, zz, 6.7f, 7.8f, 0.08f, 0.12f, 6, ins, false); Cyl(x + k * 2f, zz - 2.4f, 0, 2.2f, 0.12f, 0.12f, 5, Steel, false); Cyl(x + k * 2f, zz - 2.4f, 2.2f, 3.6f, 0.16f, 0.1f, 6, ins); } }
            for (int k = -1; k <= 1; k++) Bar(new(x + k * 2f, 6.7f, z0 + 1), new(x + k * 2f, 6.7f, z - 1), 0.05f, 0.05f, DarkSteel);
        }
        Load(s);
    }
    /// <summary>Covered conveyor between two points.</summary>
    void Conveyor(Vector3 a, Vector3 b, Mat m)
    {
        Bar(a, b, 3f, 2.8f, m, true); var s = To; To &= Lod.Near; int n = Math.Max(1, (int)((b - a).Length() / 16)); for (int i = 1; i <= n; i++) { var p = a.Lerp(b, (i - 0.5f) / n); if (p.Y < 3) continue; for (int k = -1; k <= 1; k += 2) Bar(new(p.X + k * 1.6f, 0, p.Z + k * 0.8f), new(p.X + k * 0.7f, p.Y - 1.2f, p.Z), 0.35f, 0.35f, DarkSteel); } To = s;
    }
    void ParkedTruck(float x, float z, float yaw, uint cab, uint body) => Prop(x, z, yaw, () =>
    {
        BoxC(0, 0.55f, 3.2f, 2.4f, 2.1f, 1.9f, M(Tex.Plain, cab)); BoxC(0, 1.55f, 3.2f, 2.42f, 0.75f, 1.6f, Black, Side.Ring); BoxC(0, 0.9f, -0.9f, 2.45f, 2.2f, 5.8f, M(Tex.MetalRib, body)); BoxC(0, 0.5f, -0.6f, 1.6f, 0.4f, 6.6f, DarkSteel, Side.Ring);
        for (int i = 0; i < 3; i++) for (int k = -1; k <= 1; k += 2) { float wz = i == 0 ? 3f : -1.2f - i * 1.25f + 1.2f; Tube(new(k * 0.85f, 0.5f, wz), new(k * 1.2f, 0.5f, wz), 0.5f, 10, Black); Push(k * 1.2f, 0.5f, wz, k * 90); Rnd2(0.5f, M(Tex.Plain, 0x3A3C3E)); Pop(); }
    });
    void SiteFence(float gx0, float gx1, float h = 2.4f)
    {
        FenceSteel(-hw + 0.3f, hd - 0.4f, -hw + 0.3f, -hd + 0.3f, h, 0x7E8486, 1.1f); FenceSteel(-hw + 0.3f, -hd + 0.3f, hw - 0.3f, -hd + 0.3f, h, 0x7E8486, 1.1f); FenceSteel(hw - 0.3f, -hd + 0.3f, hw - 0.3f, hd - 0.4f, h, 0x7E8486, 1.1f); FenceSteel(-hw + 0.3f, hd - 0.4f, gx0, hd - 0.4f, h, 0x7E8486, 1.1f); FenceSteel(gx1, hd - 0.4f, hw - 0.3f, hd - 0.4f, h, 0x7E8486, 1.1f);
    }

    // ------------------------------------------------------------ power

    void CoalPlant()
    {
        Base(M(Tex.Gravel, 0x827C71), 0x7E7A70); float k = Var == 1 ? -1 : 1; var clad = M(Tex.MetalRib, Var == 2 ? 0xA79C88u : 0x9AA3A8u, true); var dark = M(Tex.MetalRib, 0x5C6B75, true); var lod = To;
        Pave(-hw, hd - 26, hw, hd, Tarmac, 0.075f); Pave(k * 6 - 5, -hd + 6, k * 6 + 5, hd - 26, Tarmac, 0.076f); Rigid(0, 0);
        // boiler houses, turbine hall
        for (int i = 0; i < 2; i++) { float x = k * (26 + i * 34); Block(x - 14, -14, x + 14, 14, 0, 10.5f, 5, clad, Fac.ShedStrip, Trim.Grey, dark, 1.2f, Roofing); Box(x - 14.1f, 40, -14.1f, x + 14.1f, 46, 14.1f, dark, Side.Ring); PlantRoom(x - 7, -8, x + 7, 6, 52.5f); To = lod & Lod.Near; for (int q = 0; q < 3; q++) Tube(new(x - 9 + q * 9, 30, -14.5f), new(x - 9 + q * 9, 30, -26), 1.6f, 10, Steel); Box(x - 12, 0, -30, x + 12, 24, -16, M(Tex.Panel, 0x7E888C), Side.Ring | Side.Top); To = lod; if (lod.HasFlag(Lod.Far)) { To = Lod.Far; Box(x - 12, 0, -30, x + 12, 24, -14, M(Tex.Panel, 0x7E888C), Side.Back | Side.Left | Side.Right | Side.Top); To = lod; } }
        float tx0 = MathF.Min(k * 10, k * 80), tx1 = MathF.Max(k * 10, k * 80); Block(tx0, 16, tx1, 42, 0, 12f, 2, clad.Mul(1.05f), Fac.IndustrialPanes, Trim.Grey, dark, 0.8f); To = lod & Lod.Near; for (int i = 0; i < 6; i++) { float x = Mathf.Lerp(tx0 + 6, tx1 - 6, i / 5f); Cyl(x, 29, 24, 25.6f, 1.6f, 1.6f, 12, Steel); } Push(0, 0, 42); RollDoor(tx0 + 4, tx0 + 10, 0.08f, 6.5f, 0x8A9094); RollDoor(tx1 - 10, tx1 - 4, 0.08f, 6.5f, 0x8A9094); Sign("POWER", (tx0 + tx1) / 2, 20f, 14f, 3.4f, 0.1f, 0x2B3550, Trim.White, false, false); Pop(); To = lod;
        Stack(k * 43, -46, 120, 5f, 3.2f, M(Tex.Concrete, 0xB4B1A8), true); To = lod & Lod.Near; Tube(new(k * 26, 20, -30), new(k * 43, 18, -46), 2.2f, 12, Steel); Tube(new(k * 60, 20, -30), new(k * 43, 18, -46), 2.2f, 12, Steel); To = lod;
        CoolingTower(-k * 32, -38, 22, 84); CoolingTower(-k * 72, -44, 22, 84);
        // coal yard and conveyors
        Pave(-hw + 4, 0, -k * 6 > 0 ? hw - 4 : -6, 50, M(Tex.Coal, 0x2A2A2C), 0.08f); if (k < 0) Pave(6, 0, hw - 4, 50, M(Tex.Coal, 0x2A2A2C), 0.081f); var coal = M(Tex.Coal, 0x303033); Mound(-k * 62, 26, 24, 18, 13, 0.12f, coal); Mound(-k * 32, 30, 15, 13, 8, 0.1f, coal); Conveyor(new(-k * 34, 2.5f, 14), new(-k * 14, 16, 6), dark); Conveyor(new(-k * 14, 16, 6), new(k * 12, 44, 2), dark); Box(-k * 14 - 3.5f, 0, 2.5f, -k * 14 + 3.5f, 20, 9.5f, clad, Side.Ring | Side.Top, Roofing);
        Warped(); Switchyard(MathF.Min(k * 62, k * 92), -74, MathF.Max(k * 62, k * 92), -38); PipeRack(k * 8, -30, k * 8, 14, 6, 4); Rigid(-k * 14, 60); Block(-k * 14 - 11, 56, -k * 14 + 11, 66, 0, 3.6f, 2, M(Tex.Brick, 0x83574A), Fac.OfficeRibbon, Trim.DarkGrey, Conc); Warped(); Tank(k * 88, 0, 6, 11, Galv); Bays(-hw + 8, hd - 8, -30, hd - 3, false, 1); Bays(34, hd - 8, hw - 8, hd - 3, false, 1); Route((-3, hd), (-3, hd - 11.4f), (-hw + 9.4f, hd - 11.4f)); Route((3, hd), (3, hd - 11.4f), (hw - 9.4f, hd - 11.4f)); for (int i = 0; i < 3; i++) ParkedTruck(-k * (30 + i * 9), 56, 90, 0x2F5A43, 0x4A4C4F); SiteFence(-8, 8); for (int i = 0; i < 6; i++) LampPost(-80 + i * 32, hd - 24, 9, true, 0x5A5F62);
    }

    void GasPlant()
    {
        Base(M(Tex.Gravel, 0x918B80), 0x7E7A70); float k = Var == 1 ? -1 : 1; uint accent = Var == 2 ? 0x55705Au : 0x3E6A8Au; var clad = M(Tex.MetalRib, 0xB4B9BA, true); var lod = To; Pave(-hw, hd - 16, hw, hd, Tarmac, 0.075f); Pave(-4, -hd + 6, 4, hd - 16, Tarmac, 0.076f);
        for (int i = 0; i < 2; i++)
        {
            float x = i == 0 ? -k * 28 : k * 26; Rigid(x, -4); Block(x - 12, 2, x + 12, 24, 0, 9f, 2, clad, Fac.ShedStrip, Trim.Grey, M(Tex.Plain, accent), 0.8f); Box(x - 12.1f, 1.5f, 1.9f, x + 12.1f, 3.2f, 24.1f, M(Tex.Plain, accent), Side.Ring); // turbine hall
            Box(x - 6, 0, -22, x + 6, 21, 2, M(Tex.Panel, 0x9AA3A8), Side.Ring | Side.Top); To = lod & Lod.Near; for (int q = 0; q < 5; q++) { Box(x - 6.4f, 0, -21 + q * 5f, x - 6, 21.3f, -20.5f + q * 5f, Steel, Side.All); Box(x + 6, 0, -21 + q * 5f, x + 6.4f, 21.3f, -20.5f + q * 5f, Steel, Side.All); } for (int q = 0; q < 3; q++) Tube(new(x - 3, 22.5f, -20 + q * 7), new(x + 3, 22.5f, -20 + q * 7), 1.1f, 12, Steel); // heat recovery boiler
            Box(x - 5, 18, 5, x + 5, 27, 14, M(Tex.Siding, 0x8A9094), Side.Ring | Side.Top); To = lod; Stack(x, -28, 42, 2.8f, 2.6f, M(Tex.Plain, 0xA9AEB0), false); Top = 44;
        }
        // air-cooled condenser on legs
        Rigid(0, -36); float cx = k * 2, cz = -36; To = lod; Box(cx - 13, 9, cz - 7, cx + 13, 12, cz + 7, M(Tex.MetalRib, 0x8C979C), Side.All); To = lod & Lod.Near; for (int i = 0; i < 4; i++) for (int j = 0; j < 2; j++) { BoxC(cx - 11 + i * 7.3f, 0, cz - 6 + j * 12, 0.5f, 9, 0.5f, DarkSteel, Side.Ring); if (i < 3) { Push(cx - 7.4f + i * 7.3f, 12, cz, 0); PentTop(3.4f, 7, 5); Pop(); } } To = lod; Warped();
        Tank(k * 46, -34, 5.5f, 10, M(Tex.Panel, 0xC2C4C2)); Tank(k * 34, -38, 3.6f, 8, M(Tex.Panel, 0xC2C4C2)); Switchyard(MathF.Min(-k * 54, -k * 30), -46, MathF.Max(-k * 54, -k * 30), -26 + 4); PipeRack(-20, -12, 20, -12, 5.5f, 5); PipeRack(k * 42, -28, k * 42, 14, 4.5f, 3); Rigid(0, 33); Block(-9, 28, 9, 36, 0, 3.6f, 2, M(Tex.Panel, 0xBFC1BE), Fac.OfficeRibbon, Trim.DarkGrey, M(Tex.Plain, accent)); Push(0, 0, 36); Sign("POWER", 0, 6.4f, 6f, 1.2f, 0.06f, accent, Trim.White, true); Door(0, 0.08f, 1.8f, 2.4f, 0, DarkSteel, false, true); Pop(); Warped(); Bays(14, hd - 7, hw - 6, hd - 2, false, 1); Route((3, hd), (3, hd - 9.8f), (hw - 7.4f, hd - 9.8f)); SiteFence(-6, 6); for (int i = 0; i < 4; i++) { LampPost(-42 + i * 28, hd - 14, 8, true, 0x5A5F62); Tree(-50 + i * 6, hd - 3, 6, 9); }
    }
    /// <summary>A-frame of cooling coils, ridge along z.</summary>
    void PentTop(float half, float hz, float h) { var m = M(Tex.MetalRib, 0xA9B0B3); Quad(new(half, 0, hz), new(half, 0, -hz), new(0, h, -hz), new(0, h, hz), m); Quad(new(-half, 0, -hz), new(-half, 0, hz), new(0, h, hz), new(0, h, -hz), m); Tri(new(-half, 0, hz), new(half, 0, hz), new(0, h, hz), DarkSteel); Tri(new(half, 0, -hz), new(-half, 0, -hz), new(0, h, -hz), DarkSteel); }

    void WindTurbine()
    {
        Base(Lawn, 0x7E7A70); var white = M(Tex.Plain, 0xD4D6D5); const float hub = 90f; Rigid(0, 0); Cyl(0, -3.4f, 0, 0.5f, 4.2f, 4f, 20, Conc); Cyl(0, -3.4f, 0.3f, 30, 2.2f, 1.9f, 20, white, false); Cyl(0, -3.4f, 30, 60, 1.9f, 1.6f, 20, white, false); Cyl(0, -3.4f, 60, hub - 1.4f, 1.6f, 1.25f, 20, white, false);
        Box(-1.8f, hub - 1.8f, -9.5f, 1.8f, hub + 1.9f, -0.9f, white, Side.All); var lod = To; To &= Lod.Near; Box(-1.2f, hub + 1.9f, -9f, 1.2f, hub + 2.5f, -6.5f, Steel); Dome(0, hub + 2.5f, -7.5f, 0.35f, 1, 6, 2, RedBeacon, -0.8f); Push(0, 0.5f, -1.3f); Door(0, 0, 0.9f, 2.1f, 0x8A9094, Steel); Steps(0, 0.1f, 1.4f, 0.45f, Conc); Pop(); To = lod;
        _rotor = true; Push(new Transform3D(new Basis(Vector3.Right, MathF.PI / 2), new Vector3(0, hub, -0.9f))); Dome(0, 0, 0, 1.7f, 1.4f, 12, 4, white, 0); Pop();
        for (int b = 0; b < 3; b++)
        {
            Push(new Transform3D(new Basis(Vector3.Back, b * MathF.Tau / 3), new Vector3(0, hub, 0))); // blade along +y: root circle to a twisted aerofoil
            for (int l = 0; l < 2; l++)
            {
                if ((To & (Lod)(1 << l)) == 0) continue; var buf = l == 0 ? Near : Far; int seg = l == 0 ? 9 : 2, i0 = buf.Verts;
                for (int i = 0; i <= seg; i++)
                {
                    float t = (float)i / seg, y = 1.2f + 43f * t, chord = t < 0.2f ? Mathf.Lerp(1.5f, 3.7f, t / 0.2f) : Mathf.Lerp(3.7f, 0.7f, (t - 0.2f) / 0.8f), th = Mathf.Lerp(1.3f, 0.14f, MathF.Sqrt(t)), tw = Mathf.Lerp(0.42f, 0.02f, t), lead = -0.32f; var ux = new Vector3(MathF.Cos(tw), 0, MathF.Sin(tw)); var uz = new Vector3(-MathF.Sin(tw), 0, MathF.Cos(tw)); float bend = 1.6f * t * t;
                    for (int q = 0; q <= 4; q++) { var (px, pz, nx, nz) = q switch { 0 => (lead, 0f, -1f, 0f), 1 => (0f, 0.5f, 0f, 1f), 2 => (0.68f, 0f, 1f, 0f), 3 => (0f, -0.5f, 0f, -1f), _ => (lead, 0f, -1f, 0f) }; var p = ux * px * chord + uz * pz * th + new Vector3(0, y, bend); Vert(buf, X * p, (X.Basis * (ux * nx + uz * nz)).Normalized(), new Vector2(q, y), default, white, 1, 0); }
                }
                for (int i = 0; i < seg; i++) for (int q = 0; q < 4; q++) { int k = i0 + i * 5 + q; buf.Tri(k, k + 6, k + 1); buf.Tri(k, k + 5, k + 6); }
            }
            Pop();
        }
        _rotor = false; Warped(); Top = hub + 44.5f; Pave(-2f, 2, 2f, hd, Pebbles, 0.075f); Ring(0, -3.4f, 0.074f, 4f, 6.2f, 20, Pebbles); Prop(6.5f, 1.5f, 0, () => { BoxC(0, 0, 0, 3f, 2.5f, 2.2f, M(Tex.Panel, 0x7E8A80)); BoxC(0, 2.5f, 0, 3.3f, 0.15f, 2.5f, DarkSteel); Push(0, 0, 1.1f); Sign("DANGER", 0, 1.6f, 1f, 0.25f, 0.03f, 0xD9A82E, Trim.Black); Pop(); });
    }

    void SolarFarm()
    {
        Base(Lawn, 0x7E7A70); var pan = M(Tex.Solar, 0x4E5569); var lod = To; float pitch = 6.4f; int rows = (int)((D - 14) / pitch); Pave(-2.5f, -hd + 3, 2.5f, hd, Pebbles, 0.075f); Pave(-hw + 3, hd - 7, hw - 3, hd - 3, Pebbles, 0.076f);
        for (int r = 0; r < rows; r++) for (int s = 0; s < 2; s++)
            {
                float z = -hd + 6 + r * pitch, x0 = s == 0 ? -hw + 3 : 4, x1 = s == 0 ? -4 : hw - 3; if (Var == 1 && r >= rows - 2 && s == 1) continue; const float lo = 0.7f, hi = 2.7f, dz = 3.44f;
                Quad(new(x0, lo, z + dz), new(x1, lo, z + dz), new(x1, hi, z), new(x0, hi, z), pan); To = lod & Lod.Near; Quad(new(x0, hi - 0.04f, z), new(x1, hi - 0.04f, z), new(x1, lo - 0.04f, z + dz), new(x0, lo - 0.04f, z + dz), M(Tex.Plain, 0x7E8486), 0.7f, 0.7f);
                for (float x = x0 + 2; x < x1; x += 8) { BoxC(x, 0, z + 0.7f, 0.14f, 2.25f, 0.14f, Steel, Side.Ring); BoxC(x, 0, z + 2.6f, 0.14f, 1.1f, 0.14f, Steel, Side.Ring); } To = lod;
            }
        for (int i = 0; i < 2; i++) { float x = i == 0 ? -9 : 9, z = hd - 11; Prop(x, z - 0.5f, 0, () => { BoxC(0, 0, 0, 6.05f, 0.3f, 2.6f, Conc); BoxC(0, 0.3f, 0, 6f, 2.6f, 2.44f, M(Tex.MetalRib, 0xC2C4C2)); for (int q = 0; q < 3; q++) BoxC(-2 + q * 2, 0.8f, 1.24f, 1.2f, 1.4f, 0.08f, DarkSteel, Side.Front); }); } SiteFence(-3, 3, 2f); Rigid(12, hd - 5); PylonSign("POWER", 7, hd - 2, 3f, 0.9f, 2.2f, 0x2F6A4A, Trim.White); Warped();
    }

    void Incinerator()
    {
        Base(Lawn, 0x7E7A70); uint accent = Var switch { 0 => 0x4E7A6Au, 1 => 0x3E6A8Au, _ => 0xA8663Au }; var clad = M(Tex.MetalRib, 0xB9BDBC, true); var dark = M(Tex.MetalRib, 0x54606A, true); var col = M(Tex.MetalRib, accent, true); var lod = To; Pave(-hw + 1, 14, hw - 1, hd, Tarmac, 0.075f); Pave(hw - 13, -hd + 2, hw - 1, 14, Tarmac, 0.076f); Rigid(-4, -8);
        Block(-38, -2, -4, 16, 0, 11f, 1, clad, Fac.ShedStrip, Trim.Grey, dark, 0.8f); Block(-38, -20, -4, -2, 0, 9.5f, 3, dark, Fac.ShedStrip, Trim.Grey, dark, 1f); // tipping hall, bunker
        Vector3 a = new(-4, 0, 10), b = new(26, 0, 10), c = new(26, 0, -24), d = new(-4, 0, -24); float y0 = 34, y1 = 24; // boiler hall under one sloping roof
        Quad(a, b, b + Vector3.Up * y1, a + Vector3.Up * y0, clad); Quad(b, c, c + Vector3.Up * y1, b + Vector3.Up * y1, col); Quad(c, d, d + Vector3.Up * y0, c + Vector3.Up * y1, clad); Quad(d, a, a + Vector3.Up * y0, d + Vector3.Up * y0, col); Quad(a + new Vector3(-0.6f, y0, 0.6f), b + new Vector3(0.6f, y1, 0.6f), c + new Vector3(0.6f, y1, -0.6f), d + new Vector3(-0.6f, y0, -0.6f), M(Tex.SeamRoof, 0x8A9094));
        Push(0, 0, 10); var gm = M(Tex.Panel, 0x8F9498).Facade(Fac.OfficeGlass, Trim.SpandrelGrey); gm.Bay = 3f; gm.Floor = 4f; Quad(new(2, 3, 0.1f), new(20, 3, 0.1f), new(20, 21, 0.1f), new(2, 21, 0.1f), gm, new(0, 0), new(6, 4.5f), 6); Pop(); To = lod & Lod.Near; Push(0, 0, 16); for (int i = 0; i < 5; i++) RollDoor(-36 + i * 6.4f, -31.6f + i * 6.4f, 0.08f, 6f, i == 2 ? 0x2A2D30u : accent); for (int i = 0; i < 5; i++) Digits(i + 1, -33.8f + i * 6.4f, 7.2f, 1.4f, 0.05f); Sign("RECYCLE", -21, 9.4f, 9f, 2.2f, 0.1f, accent, Trim.White, false, false); Pop();
        for (int i = 0; i < 4; i++) { Cyl(30, -20 + i * 6.5f, 4, 15, 2.2f, 2.2f, 14, Steel); Cyl(30, -20 + i * 6.5f, 1.4f, 4, 0.4f, 2.2f, 14, Steel, false); for (int q = 0; q < 4; q++) BoxC(30 + (q % 2 * 2 - 1) * 1.6f, 0, -20 + i * 6.5f + (q / 2 * 2 - 1) * 1.6f, 0.25f, 5, 0.25f, DarkSteel, Side.Ring); } Tube(new(30, 17, -22), new(30, 17, 2), 1f, 10, Steel); To = lod; if (lod.HasFlag(Lod.Far)) { To = Lod.Far; Box(28, 0, -22, 32, 15, 2, Steel, Side.Ring | Side.Top); To = lod; }
        Stack(30, -30, 68, 2.4f, 2.1f, M(Tex.Plain, 0xB4B9BA), false); PlantRoom(-32, -16, -12, -6, 28.5f); Warped(); for (int i = 0; i < 3; i++) ParkedTruck(-32 + i * 6.4f * (i == 2 ? 2 : 1), 21.5f + i, 180, 0xC9CAC6, 0x4E7A48); Rigid(20, hd - 9); Block(12, hd - 14, 28, hd - 6, 0, 3.4f, 2, M(Tex.Panel, 0xBFC1BE), Fac.OfficeRibbon, Trim.DarkGrey, M(Tex.Plain, accent)); Warped(); BoxC(-2, 0.05f, hd - 10, 3.4f, 0.08f, 16, Steel, Side.Top); Bays(32, hd - 7, hw - 3, hd - 2, false, 1); Route((3.6f, hd), (3.6f, 22.6f), (30.4f, 22.6f), (30.4f, 30), (hw - 4.4f, 30)); SiteFence(-8, 6); for (int i = 0; i < 6; i++) Tree(-hw + 5 + i * 6.5f, hd - 3, 6, 10); for (int i = 0; i < 7; i++) Tree(-hw + 3.5f, -hd + 5 + i * 8, 6, 11); LampPost(-10, hd - 2.5f, 8, true, 0x5A5F62);
    }

    void Landfill()
    {
        Base(M(Tex.Soil, 0x7A6A54), 0x6E6252); float k = Var == 1 ? -1 : 1; Rigid(0, 0); var trash = M(Tex.Trash, 0x8C8578); var earth = M(Tex.Soil, 0x75624A); var lod = To;
        Mound(-k * 24, -24, 34, 32, 14, 0.45f, Lawn.As(Kind.Surface).Tint(0x5A6A3A), 0.12f); Mound(k * 28, -20, 30, 36, 10, 0.5f, trash, 0.14f); Mound(k * 22, 18, 24, 16, 6, 0.45f, trash, 0.18f); Mound(-k * 34, 24, 13, 11, 4.5f, 0.2f, earth, 0.15f); Mound(k * 28, -20, 33, 39, 3.4f, 0.8f, earth, 0.1f); Warped();
        Ribbon(new Vector2[] { new(-6, hd), new(-6, 34), new(-k * 6, 14), new(k * 2, -8), new(-k * 2, -40), new(k * 10, -58) }, 6f, M(Tex.Gravel, 0x8D8270), 0.09f); To = lod & Lod.Near;
        for (int i = 0; i < 90; i++) { float a = R.F(0, MathF.Tau), q = MathF.Sqrt(R.F()); bool up = i % 3 != 0; float x = up ? k * 28 + MathF.Sin(a) * 24 * q : k * 22 + MathF.Sin(a) * 18 * q, z = up ? -20 + MathF.Cos(a) * 28 * q : 18 + MathF.Cos(a) * 12 * q, y = (up ? 10 : 6) * (1 - q * q * 0.55f); Push(x, y, z, R.F(0, 90)); float s = R.F(0.4f, 1.4f); BoxC(0, -0.2f, 0, s, s * 0.7f, s * R.F(0.5f, 1.2f), M(R.Chance(0.5f) ? Tex.Plain : Tex.Trash, R.Pick<uint>(0x8E9AA0, 0xB4A48C, 0x6E4A3C, 0x3E5F78, 0xC9C6BD, 0x4E5A4A, 0x23272B))); Pop(); }
        for (int i = 0; i < 7; i++) { float a = i * 0.9f; Cyl(-k * 24 + MathF.Sin(a) * 15, -24 + MathF.Cos(a) * 14, 10, 15.2f, 0.12f, 0.12f, 6, M(Tex.Plain, 0xB08A2A)); } To = lod;
        Dozer(k * 16, 6f, 22, 40); Dozer(k * 30, 10.4f, -18, 200); ParkedTruck(k * 5, 30, 0, 0xC9CAC6, 0x4E7A48); ParkedTruck(-6, 48, 180, 0xC9CAC6, 0x4E7A48); Rigid(-20, 52); Block(-26, 48, -12, 56, 0, 3.4f, 1, M(Tex.Panel, 0xBFC1BE), Fac.OfficePunched, Trim.DarkGrey, DarkSteel, 0.4f); Warped(); BoxC(-6, 0.06f, 54, 3.6f, 0.12f, 15, Steel, Side.NoBottom); GuardHut(-10.5f, 57); PylonSign("RECYCLE", 6, hd - 2.5f, 5f, 1.25f, 2f, 0x4E7A48, Trim.White); for (int i = 0; i < 4; i++) Container(18 + i * 5, 52, 0, R.Pick<uint>(0x4E7A48, 0x3E5F78, 0x8E4B3D, 0xB08A2A)); SiteFence(-10, 0, 2.6f); for (int i = 0; i < 18; i++) { Tree(-hw + 3, -hd + 4 + i * 7, 7, 12); if (i < 16) Tree(-hw + 8 + i * 7.5f, -hd + 3, 7, 12); }
    }
    void Dozer(float x, float y, float z, float yaw)
    {
        var s = Save(); To &= Lod.Near; _prop = true; Push(x, y, z, yaw); var ye = M(Tex.Plain, 0xD19A2A); for (int k = -1; k <= 1; k += 2) { BoxC(k * 1.15f, 0, 0, 0.65f, 1.0f, 4.2f, Black, Side.All); BoxC(k * 1.15f, 0.25f, 0, 0.68f, 0.5f, 3.2f, DarkSteel, Side.Left | Side.Right); } BoxC(0, 0.6f, 0.3f, 1.7f, 1.4f, 3.6f, ye); BoxC(0, 2f, -0.5f, 1.6f, 1.4f, 1.6f, Black); BoxC(0, 3.4f, -0.5f, 1.8f, 0.12f, 1.9f, ye, Side.All); BoxC(0, 0.1f, 2.7f, 3.6f, 1.3f, 0.25f, ye, Side.All); for (int k = -1; k <= 1; k += 2) Bar(new(k * 1.2f, 0.6f, 0.4f), new(k * 1.2f, 0.6f, 2.6f), 0.18f, 0.25f, ye); Pop(); Load(s);
    }

    // ------------------------------------------------------------ water

    void WaterPump()
    {
        Base(Lawn, 0x7E7A70); float k = Var == 1 ? -1 : 1; var brick = M(Tex.Brick, Var == 2 ? 0x9C7A62u : 0x83574Au, true); var stone = M(Tex.Ashlar, 0xB9AF9A); var lod = To; Pave(k * 9 - 4, -4, k * 9 + 4, hd, Tarmac, 0.075f); Rigid(-k * 4, -5); float x0 = -k * 4 - 8, x1 = -k * 4 + 8, z0 = -11, z1 = 0, h = 5.6f; var fp = Rect(x0, z0, x1, z1); Walls(fp, 0, h, brick); HipRoof(x0, x1, z0, z1, h, 0.55f, M(Tex.Shingle, 0x4A5350), stone, 0.5f); To = lod & Lod.Near; Band(fp, 0, 0.7f, 0.08f, stone); Band(fp, h - 0.5f, h, 0.12f, stone); To = lod;
        for (int e = 0; e < 4; e++) { var a = V3(fp[e]); var b = V3(fp[(e + 1) % 4]); float len = (b - a).Length(); int n = (int)(len / 3.6f); Push(OnWall(a, b)); for (int i = 0; i < n; i++) { float u = len * (i + 0.5f) / n; if (e == 0 && i == n / 2) { Door(u, 0.1f, 2f, 2.9f, 0x2C4533, stone, true); Sign("WATER", u, 4.1f, 3.2f, 0.7f, 0.08f, 0x2D5C94, Trim.White); } else Window(u, 1.3f, 1.4f, 2.9f, Fac.WinArch, Trim.White, stone); } Pop(); }
        Rigid(-k * 4, -5); Cyl(-k * 4, -5.5f, h + 2.4f, h + 4f, 1f, 1f, 10, stone, false); Cyl(-k * 4, -5.5f, h + 4f, h + 5.2f, 1.3f, 0.05f, 10, M(Tex.SeamRoof, 0x5E7F72), false); Top = h + 5.2f; Warped();
        var blue = M(Tex.Plain, 0x2D5C94); To = lod & Lod.Near; Rigid(-k * 4, 3); for (int i = 0; i < 3; i++) { float x = -k * 4 - 5 + i * 4; Tube(new(x, 0.9f, 0), new(x, 0.9f, 6.5f), 0.38f, 12, blue); Tube(new(x, 0.9f, 2.1f), new(x, 0.9f, 2.3f), 0.56f, 12, DarkSteel); Tube(new(x, 0.9f, 4.4f), new(x, 0.9f, 4.6f), 0.56f, 12, DarkSteel); Cyl(x, 3.4f, 0.9f, 2f, 0.12f, 0.12f, 6, DarkSteel); Cyl(x, 3.4f, 2f, 2.08f, 0.42f, 0.42f, 10, M(Tex.Plain, 0xA82E24)); BoxC(x, 0, 1.2f, 0.9f, 0.5f, 0.4f, Conc); BoxC(x, 0, 5.4f, 0.9f, 0.5f, 0.4f, Conc); } Tube(new(-k * 4 - 6.5f, 0.9f, 6.5f), new(-k * 4 + 6.5f, 0.9f, 6.5f), 0.5f, 12, blue); To = lod; Pave(-k * 4 - 7, 0.2f, -k * 4 + 7, 7.6f, Pebbles, 0.08f); Warped(); Tank(k * 10, -9, 4f, 5.5f, M(Tex.Panel, 0xB4BEC2)); FenceSteel(-hw + 0.3f, hd - 0.4f, k * 9 - 4.2f, hd - 0.4f, 1.8f, 0x2E3436, 0.5f); FenceSteel(k * 9 + 4.2f, hd - 0.4f, hw - 0.3f, hd - 0.4f, 1.8f, 0x2E3436, 0.5f); FenceSteel(-hw + 0.3f, hd - 0.4f, -hw + 0.3f, -hd + 0.3f, 1.8f, 0x2E3436, 0.7f); FenceSteel(hw - 0.3f, -hd + 0.3f, hw - 0.3f, hd - 0.4f, 1.8f, 0x2E3436, 0.7f); for (int i = 0; i < 3; i++) { Tree(-k * 13.5f, -10 + i * 8, 5, 8); } Shrub(-k * 13, 13, 0.6f, 0.9f); Shrub(-k * 11, 13.4f, 0.5f, 0.7f);
    }

    void WaterTower()
    {
        Base(Lawn, 0x7E7A70); var lod = To; Rigid(0, 0); uint paint = Var == 2 ? 0xA9C0C8u : 0xC9CDCCu; var tank = M(Tex.Plain, paint, true); Pave(-1.5f, 0, 1.5f, hd, Pebbles, 0.075f); float yb = 24;
        if (Var == 0)
        {
            // steel tank on braced legs
            const float r = 6.2f; Span<Vector2> p = stackalloc Vector2[] { new(yb - 3.2f, 0.7f), new(yb - 2.6f, 2.6f), new(yb - 1.4f, 4.6f), new(yb, r), new(yb + 7, r), new(yb + 8.6f, r * 0.82f), new(yb + 9.8f, r * 0.5f), new(yb + 10.4f, 0.3f) }; Lathe(0, 0, p, 28, tank); for (int i = 0; i < 6; i++) { float a = (i + 0.5f) * MathF.Tau / 6, b = (i + 1.5f) * MathF.Tau / 6; Vector3 L(float t, float ang) => new(MathF.Sin(ang) * Mathf.Lerp(8.4f, r, t), yb * t, MathF.Cos(ang) * Mathf.Lerp(8.4f, r, t)); To = lod; Bar(L(0, a), L(1.02f, a), 0.55f, 0.55f, tank); To = lod & Lod.Near; for (int q = 0; q < 3; q++) { float t0 = q / 3f, t1 = (q + 1) / 3f; Bar(L(t1, a), L(t1, b), 0.28f, 0.28f, tank); Tube(L(t0, a), L(t1, b), 0.05f, 4, Steel); Tube(L(t0, b), L(t1, a), 0.05f, 4, Steel); } BoxC(L(0, a).X, 0, L(0, a).Z, 1.3f, 0.5f, 1.3f, Conc); }
            To = lod; Cyl(0, 0, 0, yb - 3, 0.7f, 0.7f, 12, tank, false); To = lod & Lod.Near; Cyl(0, 0, yb - 0.1f, yb + 0.1f, r + 1f, r + 1f, 28, DarkSteel); Cyl(0, 0, yb + 0.1f, yb + 1.2f, r + 1f, r + 1f, 28, M(Tex.Plain, 0x8E9A9E), false); Box(2.6f, 0, 5.2f, 3.4f, 1.5f, 5.7f, Steel);
        }
        else if (Var == 1)
        {
            // smooth steel bulb on a slender stem
            Span<Vector2> p = stackalloc Vector2[] { new(0, 3.6f), new(2, 2.4f), new(6, 1.9f), new(18, 1.9f), new(21, 2.6f), new(23.5f, 5f), new(26, 7f), new(29, 7.7f), new(32, 7f), new(34.6f, 4.6f), new(35.9f, 1.8f), new(36.1f, 0.2f) }; Lathe(0, 0, p, 32, tank); To = lod & Lod.Near; Push(0, 0, 2.6f); Door(0, 0.1f, 1f, 2.1f, 0x5C6670, Steel); Pop();
        }
        else
        {
            // concrete mushroom with a window band
            var con = M(Tex.Concrete, 0xB4B1A8); Span<Vector2> p = stackalloc Vector2[] { new(0, 2.6f), new(20, 2.3f), new(23, 3.4f), new(27, 7.2f), new(29.5f, 9.4f), new(31, 9.6f) }; Lathe(0, 0, p, 32, con); Cyl(0, 0, 31, 33, 8.6f, 8.6f, 32, M(Tex.Plain, 0x4E6470), false); Cyl(0, 0, 33, 33.8f, 9.8f, 9.8f, 32, con, true, Roofing); To = lod & Lod.Near; for (int i = 0; i < 12; i++) { float a = i * MathF.Tau / 12; Bar(new(MathF.Sin(a) * 2.5f, 0, MathF.Cos(a) * 2.5f), new(MathF.Sin(a) * 2.4f, 20, MathF.Cos(a) * 2.4f), 0.35f, 0.35f, con); } Push(0, 0, 2.6f); Door(0, 0.1f, 1.2f, 2.2f, 0x5C6670, Steel); Pop();
        }
        To = lod; Mast(0, Var == 2 ? 33.8f : Var == 0 ? yb + 10.4f : 36f, 0, 3); Push(0, Var == 0 ? yb + 3.4f : Var == 1 ? 29f : 28f, 0); To = lod & Lod.Near; if (Var < 2) SignRound("WATER", Var == 0 ? 6.24f : 7.72f, Var == 0 ? 2.4f : 1.6f, 0x2D5C94, paint); Pop(); To = lod; Warped(); FenceSteel(-hw + 0.3f, hd - 0.4f, -2, hd - 0.4f, 2f, 0x7E8486, 0.6f); FenceSteel(2, hd - 0.4f, hw - 0.3f, hd - 0.4f, 2f, 0x7E8486, 0.6f); FenceSteel(-hw + 0.3f, hd - 0.4f, -hw + 0.3f, -hd + 0.3f, 2f, 0x7E8486, 0.8f); FenceSteel(hw - 0.3f, -hd + 0.3f, hw - 0.3f, hd - 0.4f, 2f, 0x7E8486, 0.8f); FenceSteel(-hw + 0.3f, -hd + 0.3f, hw - 0.3f, -hd + 0.3f, 2f, 0x7E8486, 0.8f); Prop(8, 6, 0, () => { BoxC(0, 0, 0, 2.6f, 2.4f, 2.2f, M(Tex.Brick, 0x83574A)); BoxC(0, 2.4f, 0, 3f, 0.18f, 2.6f, Conc); Push(0, 0, 1.1f); Door(0, 0.05f, 0.9f, 2f, 0x4A6472, Steel); Pop(); }); Shrub(-8, 8, 0.6f, 0.9f); Shrub(-6.6f, 9, 0.5f, 0.7f);
    }
    /// <summary>Lettering wrapped around a tank, facing the road and the back.</summary>
    void SignRound(string word, float r, float h, uint letters, uint board)
    {
        int id = SignIndex(word); float cu = 1f / BuildingLayers.SignCols, cv = 1f / BuildingLayers.SignRows, u0 = id % BuildingLayers.SignCols * cu, v0 = id / BuildingLayers.SignCols * cv, sweep = h * 4 / r; var m = M(Tex.Plain, board, true).As(Kind.Sign).WithTrim(letters == 0x2D5C94 ? Trim.Blue : Trim.DarkGrey); const int n = 8;
        for (int s = 0; s < 2; s++) for (int i = 0; i < n; i++) { float a = s * MathF.PI + (i / (float)n - 0.5f) * sweep, b = s * MathF.PI + ((i + 1) / (float)n - 0.5f) * sweep; Quad(new(MathF.Sin(a) * r, -h / 2, MathF.Cos(a) * r), new(MathF.Sin(b) * r, -h / 2, MathF.Cos(b) * r), new(MathF.Sin(b) * r, h / 2, MathF.Cos(b) * r), new(MathF.Sin(a) * r, h / 2, MathF.Cos(a) * r), m, new(u0 + cu * i / n, v0 + cv), new(u0 + cu * (i + 1) / n, v0), 0); }
    }
}
