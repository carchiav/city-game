using System;
using System.Collections.Generic;
using Godot;

namespace CityGame;

// Light industry, logistics and the tech campus. Rigid sheds on warped yards. Nothing here has a chimney.
sealed partial class Lot
{
    // ------------------------------------------------------------ yard items

    /// <summary>Semi-trailer without its truck, front towards local +z.</summary>
    void Trailer(float x, float z, float yaw, uint col = 0xC9CAC6)
    {
        var s = Save(); Rigid(x, z); _prop = true; Push(x, Ground, z, yaw); BoxC(0, 1.15f, 0, 2.5f, 2.75f, 12.5f, M(Tex.MetalRib, col), Side.Ring | Side.Top, M(Tex.Plain, 0xBFC0BC)); To &= Lod.Near;
        BoxC(0, 0.95f, 0, 2.3f, 0.2f, 12.2f, DarkSteel, Side.Ring | Side.Bottom); for (int i = 0; i < 2; i++) for (int k = -1; k <= 1; k += 2) { float wz = -4.6f + i * 1.3f; Tube(new(k * 0.75f, 0.5f, wz), new(k * 1.22f, 0.5f, wz), 0.5f, 10, Black); Push(k * 1.22f, 0.5f, wz, k * 90); Rnd2(0.5f, M(Tex.Plain, 0x3A3C3E)); Pop(); }
        for (int k = -1; k <= 1; k += 2) BoxC(k * 0.8f, 0, 3.6f, 0.15f, 1f, 0.15f, DarkSteel, Side.Ring); BoxC(0, 0.6f, -6.2f, 2.3f, 0.15f, 0.1f, M(Tex.Plain, 0xA8342A), Side.All); Pop(); Load(s);
    }
    void Container(float x, float z, float yaw, uint col, float y = 0)
    {
        var s = Save(); Rigid(x, z); _prop = true; Push(x, Ground + y, z, yaw); BoxC(0, 0, 0, 2.44f, 2.6f, 6.05f, M(Tex.MetalRib, col, true)); To &= Lod.Near; for (int k = -1; k <= 1; k += 2) for (int q = -1; q <= 1; q += 2) BoxC(k * 1.18f, 0, q * 2.98f, 0.14f, 2.6f, 0.14f, M(Tex.Plain, col).Mul(0.7f), Side.Ring); Pop(); Load(s);
    }
    void Pallets(float x, float z, int n)
    {
        for (int i = 0; i < n; i++) { float px = x + i % 3 * 1.5f, pz = z + i / 3 * 1.4f; int h = R.I(1, 5); uint c = R.Pick<uint>(0x9A7B54, 0x9A7B54, 0xB4A48C, 0x8C9AA3); Prop(px, pz, R.F(-6, 6), () => { for (int k = 0; k < h; k++) BoxC(0, k * 0.16f, 0, 1.2f, 0.13f, 1.0f, M(Tex.Plank, 0x9A7B54), Side.NoBottom); if (c != 0x9A7B54) BoxC(0, h * 0.16f, 0, 1.05f, 0.9f, 0.9f, M(Tex.Plain, c)); }); }
    }
    void Bundles(float x, float z, int n) { for (int i = 0; i < n; i++) { float px = x + i * 1.3f; Prop(px, z, 0, () => { for (int k = 0; k < 5; k++) Tube(new(-0.3f + k % 3 * 0.3f, 0.15f + k / 3 * 0.27f, -2f), new(-0.3f + k % 3 * 0.3f, 0.15f + k / 3 * 0.27f, 2f), 0.13f, 6, Steel); }); } }

    /// <summary>Truck dock in a wall frame: raised door, rubber surround, bumpers, number plate, lamp.</summary>
    void Dock(float x, int number, uint col)
    {
        RollDoor(x - 1.35f, x + 1.35f, 1.15f, 2.7f, col); var s = To; To &= Lod.Near; Box(x - 1.75f, 1.1f, 0, x - 1.4f, 4.2f, 0.45f, Black, Side.Front | Side.Left | Side.Right | Side.Top); Box(x + 1.4f, 1.1f, 0, x + 1.75f, 4.2f, 0.45f, Black, Side.Front | Side.Left | Side.Right | Side.Top); Box(x - 1.75f, 3.9f, 0, x + 1.75f, 4.35f, 0.45f, Black, Side.All);
        for (int k = -1; k <= 1; k += 2) Box(x + k * 1.1f - 0.15f, 0.75f, 0, x + k * 1.1f + 0.15f, 1.15f, 0.25f, Black, Side.Front | Side.Top | Side.Left | Side.Right); Digits(number, x, 4.85f, 0.7f, 0.04f); BoxC(x + 1.9f, 3.4f, 0.2f, 0.16f, 0.2f, 0.3f, LampCold, Side.All); To = s;
    }
    /// <summary>Number painted on a plate.</summary>
    void Digits(int n, float cx, float cy, float h, float z)
    {
        int i = SignIndex("0123456789"); float cu = 1f / BuildingLayers.SignCols, cv = 1f / BuildingLayers.SignRows, w = h * 0.5f; string t = n.ToString(); var m = M(Tex.Plain, 0x2B3550).As(Kind.Sign).WithTrim(Trim.White);
        for (int k = 0; k < t.Length; k++) { int d = t[k] - '0'; float u0 = (i % BuildingLayers.SignCols + d / 10f) * cu, v0 = i / BuildingLayers.SignCols * cv, x = cx + (k - t.Length / 2f) * w; Quad(new(x, cy - h / 2, z), new(x + w, cy - h / 2, z), new(x + w, cy + h / 2, z), new(x, cy + h / 2, z), m, new(u0, v0 + cv), new(u0 + cu / 10, v0), 0); }
    }

    /// <summary>Low-pitched metal roof with ridge vents and skylight strips, on a rectangular shed.</summary>
    void ShedTop(float x0, float z0, float x1, float z1, float h, bool ridgeX, float pitch, Mat roof, Mat wall, int vents)
    {
        GableRoof(x0, x1, z0, z1, h, pitch, ridgeX, roof, DarkSteel, wall, 0.25f, 0.2f, true); float len = ridgeX ? x1 - x0 : z1 - z0, half = (ridgeX ? z1 - z0 : x1 - x0) / 2; Push((x0 + x1) / 2, 0, (z0 + z1) / 2, ridgeX ? 0 : 90); float yr = h + half * pitch + 0.2f; var s = To; To &= Lod.Near;
        for (int i = 0; i < vents; i++) { float x = -len / 2 + (i + 0.5f) * len / vents; Cyl(x, 0, yr - 0.1f, yr + 0.35f, 0.38f, 0.38f, 10, Steel, false); Dome(x, yr + 0.35f, 0, 0.48f, 0.7f, 10, 2, Galv.Tint(0xB4B9BB)); for (int k = -1; k <= 1; k += 2) { float z = k * half * 0.5f, y = h + half * 0.5f * pitch + 0.24f, dy = 1.4f * pitch; Quad(new(x - 0.6f, y - k * dy, z + 1.4f), new(x + 0.6f, y - k * dy, z + 1.4f), new(x + 0.6f, y + k * dy, z - 1.4f), new(x - 0.6f, y + k * dy, z - 1.4f), M(Tex.Plain, 0xB9C6C8).Lit(0.5f)); } }
        To = s; Pop();
    }

    /// <summary>Two-storey glazed office corner on a shed.</summary>
    void OfficeCorner(float x0, float z0, float x1, float z1, float h, Mat wall, uint accent, float doorX)
    {
        var fp = Rect(x0, z0, x1, z1); Walls(fp, 0, h, wall.Facade(Fac.OfficeRibbon, Trim.DarkGrey), 3f, Math.Max(1, (int)(h / 3.4f))); FlatRoof(fp, h, 0.6f, Roofing, wall, M(Tex.Plain, accent)); AcUnit((x0 + x1) / 2, h, (z0 + z1) / 2, 2f, 1.1f, 1.4f); Push(0, 0, z1); var s = To; To &= Lod.Near;
        Box(doorX - 1.5f, 0, 0, doorX + 1.5f, 3.1f, 0.1f, DarkSteel, Side.Front); Push(0, 0, 0.1f); Door(doorX, 0.08f, 1.9f, 2.4f, 0, Steel, false, true); Pop(); Box(doorX - 1.9f, 2.85f, 0, doorX + 1.9f, 3.1f, 1.8f, M(Tex.Plain, accent), Side.All); BoxC(doorX, 2.8f, 0.9f, 2f, 0.05f, 0.3f, LampCold, Side.All); To = s; Pop();
    }

    void YardFence(float zFront, float gate0, float gate1, float h = 2.2f)
    {
        FenceSteel(-hw + 0.2f, zFront, -hw + 0.2f, -hd + 0.2f, h, 0x7E8486, 0.6f); FenceSteel(-hw + 0.2f, -hd + 0.2f, hw - 0.2f, -hd + 0.2f, h, 0x7E8486, 0.6f); FenceSteel(hw - 0.2f, -hd + 0.2f, hw - 0.2f, zFront, h, 0x7E8486, 0.6f); if (gate0 > -hw + 1) FenceSteel(-hw + 0.2f, zFront, gate0, zFront, h, 0x7E8486, 0.6f); if (gate1 < hw - 1) FenceSteel(gate1, zFront, hw - 0.2f, zFront, h, 0x7E8486, 0.6f);
    }

    static readonly uint[] ShedCols = { 0xA9ADAE, 0x8C979C, 0xB0A48F, 0x7E8A80, 0x6F7F8C, 0xB9B4A8, 0x8E5A4A };

    // ------------------------------------------------------------ workshop, warehouse

    void Workshop()
    {
        int v = Var; Base(M(Tex.Gravel, 0x8D877B), 0x7E7A70); float bw = Math.Clamp(W * 0.55f, 11f, 18f), bd = Math.Clamp(D * 0.42f, 9f, 14f), side = v % 2 == 0 ? 1 : -1, cx = -side * (hw - bw / 2 - 1.5f), zB = -hd + 2f, zF = zB + bd, h = 4.6f + S.Stage * 0.12f; bool brick = v % 3 == 1; var wall = brick ? M(Tex.Brick, 0x8A5A48, true) : M(Tex.MetalRib, R.Pick(ShedCols), true); var lod = To;
        Rigid(cx, (zB + zF) / 2); var fp = Rect(cx - bw / 2, zB, cx + bw / 2, zF); Walls(fp, 0, h, wall.Facade(Fac.ShedStrip, Trim.Grey), 3f, 1); if (v % 3 == 2) { SawRoof(cx - bw / 2, cx + bw / 2, zB, zF, h, 2, 2f, M(Tex.SeamRoof, 0x7A8082), wall); } else ShedTop(cx - bw / 2, zB, cx + bw / 2, zF, h, true, 0.22f, M(Tex.SeamRoof, R.Pick<uint>(0x7A8082, 0x8B5140, 0x5F6F66), true), wall, 2);
        BackWall(cx - bw / 2, cx + bw / 2, zB, h - 0.2f, DarkSteel, 18f, false); Push(OnWall(new(cx - bw / 2, 0, zF), new(cx + bw / 2, 0, zF))); int nd = bw > 14 ? 3 : 2; float slot = bw / (nd + 0.6f); for (int i = 0; i < nd; i++) { float x = slot * (i + 0.5f); RollDoor(x - 1.6f, x + 1.6f, 0.08f, 3.3f, i == 0 && v % 2 == 0 ? 0x3A3D3Fu : R.Pick<uint>(0x8A9094, 0x55707E, 0x8E4B3D)); } Door(bw - 1.1f, 0.08f, 1f, 2.1f, 0x4F6F7A, DarkSteel); To = lod & Lod.Near; Box(0.2f, 3.6f, 0, bw - 0.2f, 3.75f, 1.1f, M(Tex.SeamRoof, 0x7A8082), Side.All); To = lod; BrandSign(0, bw / 2, 4.22f, 3.6f, 0.9f, 0.08f); Pop();
        // second shed or a lean-to with materials
        float sx = side * (hw - 4.2f); if (W > 23) { Rigid(sx, zB + 3.5f); OpenShed(sx - 3.6f, zB, sx + 3.6f, zB + 6.5f, false); } Warped(); Pave(-hw + 1f, zF, hw - 1f, hd - 0.8f, M(Tex.Concrete, 0x86837B), 0.072f); Pave(-3.5f, hd - 0.8f, 3.5f, hd, M(Tex.Concrete, 0x86837B), 0.073f);
        Bays(side > 0 ? -hw + 1.5f : 3.7f, hd - 6.2f, side > 0 ? -3.7f : hw - 1.5f, hd - 1.2f, false, 1, 2.7f); Route((0, hd), (0, hd - 8.8f), (-side * (hw - 3.6f), hd - 8.8f)); Container(side * (hw - 2.2f), hd - 6f, 0, R.Pick<uint>(0x8E4B3D, 0x3E5F78, 0x55705A)); Pallets(side * (hw - 6.5f) - 1.5f, zF + 2f, 5); if (D > 30) { Bundles(cx - 2, zF + 2.4f, 2); Dumpster(-side * (hw - 1.8f), zF + 1.6f, side * 90); } Bin(cx + bw / 2 - 2.4f, zF + 0.6f); YardFence(hd - 0.3f, -3.6f, 3.6f, 1.9f); LampPost(side * (hw - 1.2f), hd - 1.6f, 5.5f, false, 0x5A5F62);
    }

    void Warehouse()
    {
        int v = Var; Base(M(Tex.Concrete, 0x86837B), 0x7E7A70); float bw = W - 5f, bd = Math.Clamp(D * 0.55f, 16f, 34f), zB = -hd + 2.5f, zF = zB + bd, h = 8.2f + S.Stage * 0.25f; var wall = M(Tex.MetalRib, R.Pick(ShedCols), true); var lod = To; float x0 = -bw / 2, x1 = bw / 2;
        Rigid(0, (zB + zF) / 2); Walls(Rect(x0, zB, x1, zF), 0, 1.2f, Conc); Walls(Rect(x0, zB, x1, zF), 1.2f, h, wall.Facade(Fac.ShedStrip, Trim.Grey), 3f, 1); ShedTop(x0, zB, x1, zF, h, true, 0.1f, M(Tex.SeamRoof, 0x9AA0A2, true), wall, Math.Max(3, (int)(bw / 11)));
        float ow = 9f; Push(OnWall(new(x0, 0, zF), new(x1, 0, zF))); int nd = Math.Max(3, (int)((bw - ow - 2) / 4.4f)); for (int i = 0; i < nd; i++) Dock(ow + 3f + i * (bw - ow - 4.5f) / Math.Max(1, nd - 1), i + 1, 0x9AA3A6); To = lod & Lod.Near; for (float x = ow; x < bw; x += 5.5f) Box(x - 0.1f, 1.2f, 0, x + 0.1f, h, 0.12f, wall.Mul(0.85f), Side.Front | Side.Left | Side.Right); To = lod; BrandSign(0, bw * 0.66f, h - 1.6f, 7f, 1.75f, 0.16f); Pop(); BackWall(x0, x1, zB, h - 0.3f, DarkSteel, 16f, false); OfficeCorner(x0 - 0.2f, zF - 8f, x0 + ow, zF + 1.4f, 6.8f, M(Tex.Panel, 0xB8BAB7), 0x3E5F78, x0 + ow * 0.5f); Warped();
        for (int i = 0; i < nd; i++) if ((i + v) % 3 != 0) Trailer(x0 + ow + 3f + i * (bw - ow - 4.5f) / Math.Max(1, nd - 1), zF + 6.9f, 0, R.Pick<uint>(0xC9CAC6, 0xC9CAC6, 0x4F6F8A, 0x9A4A3C)); Pave(-hw, zF + 1.5f, hw, hd, Tarmac, 0.07f); SideBays(-hw + 0.6f, zF + 2.4f, hd - 1.4f, -1); Route((-hw + 8.7f, hd), (-hw + 8.7f, zF + 3.8f)); Container(hw - 2.2f, hd - 5f, 0, 0x3E5F78); if (v % 2 == 0) Container(hw - 5f, hd - 5f, 0, 0x8E4B3D); Pallets(x1 - 6, zF + 1.4f, 3); YardFence(hd - 0.3f, -hw + 5.8f, -hw + 26f); FenceSteel(-hw + 11.6f, hd - 0.3f, -hw + 15.8f, hd - 0.3f, 2.2f, 0x7E8486, 0.6f); LampPost(MathF.Max(0, -hw + 27.4f), hd - 1.5f, 8f, true, 0x5A5F62); // a gate for cars and one for trucks
        LampPost(hw * 0.7f, hd - 1.5f, 8f, true, 0x5A5F62); Dumpster(-hw + 1.7f, zF - 9.5f, 90);
    }

    // ------------------------------------------------------------ light industry

    void LightFactory()
    {
        int v = Var; Base(Lawn, 0x7E7A70); bool tilt = v % 2 == 0; float bw = W - 7f, bd = Math.Clamp(D * 0.52f, 15f, 30f), zB = -hd + (D < 38 ? 2f : 5f), zF = zB + (bd = MathF.Min(bd, hd - 15f - zB)), h = 7f + S.Stage * 0.15f, x0 = -bw / 2, x1 = bw / 2; uint accent = R.Pick<uint>(0x3E5F78, 0x8E4B3D, 0x55705A, 0xB07A2A, 0x4A4C4F); var wall = tilt ? M(Tex.Concrete, R.Pick<uint>(0xB4AFA3, 0xA9A59B, 0xBFB8A6), true) : M(Tex.MetalRib, R.Pick(ShedCols), true); var lod = To;
        Rigid(0, (zB + zF) / 2); var fp = Rect(x0, zB, x1, zF); Walls(fp, 0, h, wall.Facade(tilt ? Fac.Clerestory : Fac.ShedStrip, Trim.Grey), 4f, 1); To = lod & Lod.Near; if (tilt) Fins(fp, 0, v % 3 == 2 ? h : h + 0.8f, 7f, 0.05f, 0.12f, wall.Mul(0.72f)); Band(fp, h - 0.9f, h - 0.35f, 0.04f, M(Tex.Plain, accent), 0, false); To = lod;
        if (v % 3 == 2) SawRoof(x0, x1, zB, zF, h, Math.Max(2, (int)(bd / 8f)), 2.4f, M(Tex.SeamRoof, 0x8A9092), wall); else FlatRoof(fp, h, 0.8f, RoofLight, wall, M(Tex.Plain, accent)); float ry = h;
        if (v % 3 != 2) { int nu = Math.Max(3, (int)(bw * bd / 130)); for (int i = 0; i < nu; i++) { float x = x0 + 3 + (i + 0.5f) * (bw - 6) / nu, z = Mathf.Lerp(zB + 3, zF - 3, i % 3 / 2f); if (i % 3 == 2) { Vent(x, ry, z, 0.9f); Skylight(x, ry, z - 3); } else AcUnit(x, ry, z, R.F(2f, 3f), 1.4f, 1.8f); } DuctRun(x0 + bw * 0.2f, x0 + bw * 0.75f, (zB + zF) / 2 + 1.5f, ry); }
        float ow = MathF.Min(bw * 0.36f, 14f); BackWall(x0, x1, zB, h, DarkSteel, 13f, false, D >= 38); OfficeCorner(x0 - 0.6f, zF - 7f, x0 + ow, zF + 2f, h + 0.9f, tilt ? wall.Mul(1.04f) : M(Tex.Panel, 0xB8BAB7), accent, x0 + ow * 0.55f); Push(OnWall(new(x0, 0, zF), new(x1, 0, zF))); int nd = Math.Max(2, (int)((bw - ow) / 7f)); for (int i = 0; i < nd; i++) { float x = ow + 2.8f + i * 4.6f; if (x > bw - 2) break; if (i == nd - 1) RollDoor(x - 1.8f, x + 1.8f, 0.08f, 4f, 0x8A9094); else Dock(x, i + 1, 0x9AA3A6); } BrandSign(0, ow + 1.2f + (bw - ow) / 2, h - 1.75f, MathF.Min((bw - ow) * 0.6f, 6.4f), 1.6f, 0.08f); Pop(); Warped();
        // yard in front of the docks, staff parking, planting to the street
        float yx = x0 + ow + 1; Pave(yx, zF, hw - 0.6f, hd, Tarmac, 0.073f); Pave(-hw + 1, zF + 2.1f, yx, hd - 3f, Tarmac, 0.072f); Bays(-hw + 1.2f, hd - 8.6f, yx - 0.5f, hd - 3.6f, false, 1); bool two = hd - 8.6f - (zF + 8.2f) > 4.4f; if (two) Bays(-hw + 1.2f, zF + 3.2f, yx - 0.5f, zF + 8.2f, false, -1); float gap = hd - 16.8f - zF, za = hd - 8.6f - (two ? MathF.Min(gap / 2, 3f) : 2.6f); float lane = yx + 1.7f; /* well clear of the trailer at the docks */ if (two && gap > 6.6f) Route((lane, hd), (lane, zF + 11f), (-hw + 3f, zF + 11f)); Route((lane, hd), (lane, za), (-hw + 3f, za)); Hedge(-hw + 0.8f, hd - 1.4f, yx - 1, hd - 1.4f, 0.8f, 0.8f); for (float x = -hw + 3; x < yx - 2; x += 7) Tree(x, hd - 2.2f, 5, 8);
        if (nd > 2 && hd - zF > 14) Trailer(x0 + ow + 7.4f, zF + 6.9f, 0); Pallets(hw - 6f, zF + 1.5f, 4); Dumpster(hw - 1.8f, zF + 5f, -90); Dumpster(hw - 1.8f, zF + 7.6f, -90, 0x4B5560); Container(hw - 2f, hd - 5f, 0, accent); for (int i = 0; i < 3; i++) Tree(-hw + 1.6f, zB + i * bd / 2.4f, 5, 9); FenceSteel(hw - 0.2f, hd - 1, hw - 0.2f, -hd + 0.3f, 2f, 0x7E8486, 0.7f); FenceSteel(-hw + 0.3f, -hd + 0.3f, hw - 0.3f, -hd + 0.3f, 2f, 0x7E8486, 0.7f); LampPost(yx - 0.7f, hd - 1.6f, 7f, true, 0x5A5F62);
    }
    void Skylight(float x, float y, float z) { var s = Save(); To &= Lod.Near; if (_fit == Fit.Warp) Rigid(x, z, Fit.RigidTop); BoxC(x, y, z, 1.4f, 0.35f, 2.4f, DarkSteel); BoxC(x, y + 0.35f, z, 1.3f, 0.08f, 2.3f, M(Tex.Plain, 0xB9C6C8).Lit(0.6f), Side.NoBottom); Load(s); }
    void DuctRun(float x0, float x1, float z, float y) { var s = Save(); To &= Lod.Near; if (_fit == Fit.Warp) Rigid((x0 + x1) / 2, z, Fit.RigidTop); Box(x0, y + 0.35f, z - 0.35f, x1, y + 1f, z + 0.35f, Galv.Tint(0xA9ADAE)); for (float q = x0 + 0.5f; q < x1; q += 2.4f) BoxC(q, y, z, 0.1f, 0.35f, 0.6f, DarkSteel, Side.Ring); Load(s); }

    void FlexIndustrial()
    {
        int v = Var; Base(M(Tex.Concrete, 0x86837B), 0x7E7A70); float bd = Math.Clamp(D * 0.46f, 10f, 15f), zB = -hd + 1.5f, zF = zB + bd, h = 5.6f, x0 = -hw + 1f, x1 = hw - 1f, bw = x1 - x0; int n = Math.Max(3, (int)MathF.Round(bw / 7f)); float u = bw / n; bool block = v % 2 == 0; var wall = block ? M(Tex.Ashlar, R.Pick<uint>(0xB0A690, 0xA59F95, 0xB9A88E)) : M(Tex.MetalRib, R.Pick(ShedCols), true); uint accent = R.Pick<uint>(0x3E5F78, 0x8E4B3D, 0x55705A, 0x4A4C4F); var lod = To; uint[] doors = { 0xB4B9BB, 0x55707E, 0x8E4B3D, 0x6E7A6A, 0xC9C5B9 };
        Rigid(0, (zB + zF) / 2); var fp = Rect(x0, zB, x1, zF); Walls(fp, 0, h, wall); FlatRoof(fp, h, v % 3 == 1 ? 1.2f : 0.6f, RoofLight, wall, M(Tex.Plain, accent)); Push(OnWall(new(x0, 0, zF), new(x1, 0, zF)));
        for (int i = 0; i < n; i++)
        {
            float a = i * u; RollDoor(a + 0.6f, a + 0.6f + MathF.Min(3.4f, u * 0.5f), 0.08f, 3.5f, v % 3 == 0 ? doors[(i + v) % doors.Length] : doors[v % doors.Length]); float ex = a + u - 1.35f; Door(ex, 0.08f, 1f, 2.15f, accent, DarkSteel); To = lod & Lod.Near; Pane(ex - 0.6f, 2.45f, ex + 0.6f, 3.3f, 0.03f, Fac.WinDark, Trim.DarkGrey); Box(a, 3.85f, 0, a + u, 4.0f, 0.9f, M(Tex.Plain, accent), Side.All & ~Side.Back); if (i > 0) Box(a - 0.12f, 0, 0, a + 0.12f, h + 0.5f, 0.14f, wall.Mul(0.85f), Side.Front | Side.Left | Side.Right); To = lod;
            if (i % 4 == 3) Sign("TO LET", a + u / 2, 4.6f, 3f, 0.6f, 0.05f, 0xC9C2B0, Trim.Black, false, false); else BrandSign(i, a + u / 2, 4.78f, MathF.Min(u * 0.66f, 4f), 1f, 0.06f); To = lod & Lod.Near; Digits(i + 1, ex + 0.85f, 2f, 0.4f, 0.03f); To = lod;
        }
        Pop(); for (int i = 0; i < n; i++) { AcUnit(x0 + (i + 0.5f) * u, h, zB + bd * 0.4f, 1.7f, 1f, 1.3f); if (i % 2 == 0) Skylight(x0 + (i + 0.5f) * u, h, zF - 3f); } Warped();
        Pave(-hw, zF, hw, hd - 1.6f, Tarmac, 0.07f); for (int i = 0; i < n; i++) { float a = x0 + i * u; Bays(a + u * 0.52f, zF + 0.9f, a + u - 0.1f, zF + 5.9f, false, 1, 2.6f); if ((i + v) % 2 == 0) Pallets(a + 0.8f, zF + 1.2f, Math.Min(2, R.I(1, 3))); else { Bin(a + 0.4f, zF + 0.6f); Bin(a + 1.1f, zF + 0.6f, 0x2F4A66); } } bool two = hd - 1.6f - (zF + 6) > 11; if (two) Bays(-hw + 3.4f, hd - 7f, hw - 8f, hd - 2f, false, 1); float ze = zF + 5.9f, za = ze + MathF.Min((hd - 1.8f - ze) / 2, 3f); Route((hw - 4.6f, hd), (hw - 4.6f, za), (-hw + 3f, za)); Route((hw - 4.6f, hd), (hw - 4.6f, za), (hw - 2.2f, za)); if (two && hd - 7f - ze > 9f) Route((hw - 4.6f, hd), (hw - 4.6f, hd - 10f), (-hw + 5f, hd - 10f)); Pave(-hw, hd - 1.6f, hw, hd, Lawn, 0.071f); Pave(hw - 7f, hd - 1.6f, hw - 0.8f, hd, Tarmac, 0.079f); Dumpster(-hw + 1.5f, hd - 4f, 90);
        for (float x = -hw + 3; x < hw - 9; x += 8) Tree(x, hd - 0.9f, 4.5f, 6.5f); TenantSign(hw - 9.8f, hd - 0.9f, Math.Min(n, 3)); LampPost(0, hd - 1.9f, 6.5f, true, 0x5A5F62);
    }

    void Distribution()
    {
        int v = Var; Base(M(Tex.Concrete, 0x7F7D77), 0x7E7A70); float bw = W - 5f, bd = Math.Clamp(D * 0.5f, 18f, 28f), zB = -hd + 2.5f, zF = zB + bd, h = 12.5f + (S.Stage > 5 ? 1.5f : 0), x0 = -bw / 2, x1 = bw / 2; var wall = M(Tex.MetalRib, R.Pick<uint>(0xA9ADAE, 0xB4B0A6, 0x9AA3A6), true); uint band = R.Pick<uint>(0x46586A, 0x5C6466, 0x6E5A48); var lod = To; Rigid(0, (zB + zF) / 2); var fp = Rect(x0, zB, x1, zF);
        Walls(fp, 0, 1.1f, Conc); Walls(fp, 1.1f, h - 2.4f, wall); Walls(fp, h - 2.4f, h, M(Tex.MetalRib, band, true)); FlatRoof(fp, h, 0.7f, RoofLight, M(Tex.MetalRib, band, true), DarkSteel); Fins(fp, 1.1f, h, 9f, 0.1f, 0.3f, wall.Mul(0.85f)); for (int i = 0; i < (int)(bw / 9); i++) { AcUnit(x0 + 5 + i * 9f, h, zB + bd * (0.3f + 0.35f * (i % 2)), 3f, 1.6f, 2f); Skylight(x0 + 8.5f + i * 9f, h, zB + bd * 0.5f); }
        float ow = 10f; Push(OnWall(new(x0, 0, zF), new(x1, 0, zF))); int nd = Math.Max(5, (int)((bw - ow - 3) / 3.9f)); float dx = (bw - ow - 5f) / (nd - 1); for (int i = 0; i < nd; i++) Dock(ow + 3f + i * dx, i + 1, 0xA4AAAC); To = lod & Lod.Near; Box(ow + 1f, 4.7f + 0.65f, 0, bw - 0.4f, 5.5f, 1.4f, DarkSteel, Side.All & ~Side.Back); To = lod; BrandSign(0, bw * 0.7f, h - 1.25f, 7.6f, 1.9f, 0.1f); Pop();
        OfficeCorner(x0 - 0.3f, zF - 6f, x0 + ow, zF + 2.4f, 7.4f, M(Tex.Panel, 0xA4A8A6), band, x0 + ow * 0.5f); Warped(); Pave(-hw, zF, hw, hd, Tarmac, 0.07f); for (int i = 0; i < nd; i++) if ((i * 7 + v) % 5 > 1) Trailer(x0 + ow + 3f + i * dx, zF + 7f, 0, R.Pick<uint>(0xC9CAC6, 0xBFC0BC, 0xA9ADAE, 0x46586A));
        if (hd - zF > 24) for (int i = 0; i < (int)((W - 22) / 3.6f); i++) if ((i + v) % 4 != 1) Trailer(-hw + 20f + i * 3.6f, hd - 8f, 180, R.Pick<uint>(0xC9CAC6, 0xBFC0BC, 0x8C979C)); SideBays(-hw + 0.6f, zF + 3.4f, hd - 1.4f, -1); Route((-hw + 8.4f, hd), (-hw + 8.4f, zF + 4.8f)); YardFence(hd - 0.3f, -hw + 5.8f, -hw + 19.5f, 2.6f); FenceSteel(-hw + 11f, hd - 0.3f, -hw + 12.5f, hd - 0.3f, 2.6f, 0x7E8486, 0.6f); GuardHut(-hw + 13.5f, hd - 3f); for (int k = 0; k < 3; k++) LampPost(MathF.Max(-hw * 0.5f, -hw + 20.6f) + k * hw * 0.65f, hd - 1.2f, 10f, true, 0x5A5F62);
    }
    void GuardHut(float x, float z) { Rigid(x, z); var s = To; BoxC(x, 0, z, 2.2f, 2.6f, 2.2f, M(Tex.Panel, 0xB8BAB7)); To &= Lod.Near; BoxC(x, 2.6f, z, 3f, 0.18f, 3f, DarkSteel, Side.All); Push(x, 0, z + 1.1f); Pane(-0.8f, 1f, 0.8f, 2.2f, 0.03f, Fac.WinShop, Trim.DarkGrey); Pop(); Bar(new(x + 1.4f, 1f, z), new(x + 6.5f, 1f, z), 0.1f, 0.14f, M(Tex.Stripe, 0xA8342A)); BoxC(x + 1.4f, 0, z, 0.3f, 1.2f, 0.3f, M(Tex.Plain, 0xD9A82E)); To = s; Warped(); }

    // ------------------------------------------------------------ tech campus

    void TechCampus()
    {
        int v = Var; Base(Lawn, 0x86827A); var lod = To; var white = M(Tex.Panel, 0xD0D1CD); int fl = S.Stage < 5 ? 2 : 3; const float fh = 4.1f; float h = fl * fh; uint wood = 0x9A7450; _lane = 1; Squeeze(6.8f); // a drive on the right to the parking behind
        // two or three pavilions around a garden court, joined by a glass link
        void Pavilion(float x0, float z0, float x1, float z1, int floors, int shape)
        {
            Rigid((x0 + x1) / 2, (z0 + z1) / 2); float ph = floors * fh; var fp = shape == 1 ? Rounded(x0, z0, x1, z1, 5f, 4) : shape == 2 ? Chamfer(x0, z0, x1, z1, 3.5f) : Rect(x0, z0, x1, z1); Walls(fp, 0, ph, white.Facade(Fac.TechGlass, Trim.SpandrelWhite), 3f, floors); To = lod & Lod.Near; for (int f = 0; f <= floors; f++) Band(fp, f * fh - 0.25f + (f == 0 ? 0.3f : 0), f * fh + 0.3f, f == floors ? 1.5f : 0.7f, white, f == floors ? 0.6f : 0, true); To = lod; FlatRoof(fp, ph, 0.3f, RoofLight, white, white); Fins(fp, 0.3f, ph, 3f, 0.6f, 0.06f, M(Tex.Plank, wood)); float mx = (x0 + x1) / 2, mz = (z0 + z1) / 2; PlantRoom(mx - 4, mz - 2.5f, mx + 4, mz + 2.5f, ph); for (int i = 0; x0 + 7.6f + i * 5.2f < x1 - 3; i++) RoofSolarFlat(x0 + 3.4f + i * 5.2f, mz + 5.2f, ph + 0.1f, 4, 1);
            Warped();
        }
        float w1 = W * 0.4f, d1 = Math.Clamp(D * 0.26f, 11f, 16f), cz = MathF.Max(-hd * 0.22f, -hd + 17.4f + d1 / 2), room = hd - cz - d1 / 2 - 5, py = cz + d1 / 2 + 5 + (room > 10 ? 3 : 1); bool garden = room > 11; Pavilion(-hw + 3, cz - d1 / 2 - 4, -hw + 3 + w1, cz + d1 / 2 - 4, fl, v % 3); Pavilion(hw - 3 - w1, cz - d1 / 2 + 5, hw - 3, cz + d1 / 2 + 5, fl + (v % 2), (v + 1) % 3); Rigid(0, cz); Walls(Rect(-W * 0.1f - 1.5f, cz - 1.8f, W * 0.1f + 1.5f, cz + 2.2f), 0, fh, M(Tex.Panel, 0x8F9498).Facade(Fac.OfficeGlass, Trim.SpandrelGrey), 2.6f, 1); Cap(Rect(-W * 0.1f - 1.5f, cz - 1.8f, W * 0.1f + 1.5f, cz + 2.2f), fh, white); To = lod & Lod.Near; Push(0, 0, cz + 2.2f); Door(0, 0.08f, 2.6f, 2.6f, 0, Steel, false, true); Box(-3f, 3.0f, 0, 3f, 3.2f, 2.6f, white, Side.All); Pop(); To = lod; Warped();
        var path = M(Tex.Paver, 0xB9B6AC); Pave(-1.8f, cz + 4.6f, 1.8f, hd, path, 0.084f); Pave(-hw + 4, py, hw - 4, py + 2.4f, path, 0.083f); float gz = (py + 2.4f + hd) / 2, pr = MathF.Min(5.2f, (hd - py - 2.4f) / 2 - 1f); if (garden) { Rigid(-hw * 0.5f, gz); Disc(-hw * 0.5f, gz, 0.088f, pr, 24, Pebbles); Disc(-hw * 0.5f, gz, 0.1f, pr * 0.87f, 24, Pond); Warped(); Rigid(hw * 0.4f, gz); Disc(hw * 0.4f, gz, 0.088f, pr * 0.87f, 24, M(Tex.Plank, 0x9A7450)); Warped(); for (int i = 0; i < 4; i++) { float a = i * MathF.Tau / 4 + 0.6f; TableSet(hw * 0.4f + MathF.Sin(a) * pr * 0.5f, gz + MathF.Cos(a) * pr * 0.5f, i % 2 == 0, 0xD8D5CC); } }
        for (int i = 0; i < 14; i++) { float x = R.F(-hw + 2, hw - 2), z = R.F(MathF.Min(py + 3, hd - 2), hd - 1.5f); if (MathF.Abs(x) < 3 || garden && MathF.Abs(MathF.Abs(x) - hw * 0.5f) < 6 && MathF.Abs(z - gz) < 6) continue; Tree(x, z, 6, 11); } for (int k = -1; k <= 1; k += 2) { LampPost(k * 2.4f, hd - 3, 3.2f); if (garden) { LampPost(k * 2.4f, gz, 3.2f); Bench(k * 3f, gz + 3, k * -90); } Hedge(k * 2.6f, hd - 0.6f, k * (hw - 0.6f), hd - 0.6f, 0.8f, 0.7f); }
        SkySign(new(-hw + 3, 0, cz + d1 / 2 - 4), new(-hw + 3 + w1, 0, cz + d1 / 2 - 4), fl * fh + 1.35f, 7.6f, 0.3f); StreetSign(4.8f, hd - 1.4f, 3, 3.4f);
        Unsqueeze(); float pz = cz - d1 / 2 - 5.4f; CarPark(-hw + 1, -hd + 0.6f, hw - 0.6f, pz, hw - 3.5f, 6f); Pave(hw - 6.4f, pz - 0.2f, hw - 0.6f, hd, Tarmac, 0.0705f);
    }
    /// <summary>Rows of tilted panels on a flat roof.</summary>
    void RoofSolarFlat(float x, float z, float y, int cols, int rows) { var s = Save(); To &= Lod.Near; if (_fit == Fit.Warp) Rigid(x, z, Fit.RigidTop); for (int j = 0; j < rows; j++) { float zz = z - j * 2f, w = cols * 1.05f; Quad(new(x, y + 0.15f, zz), new(x + w, y + 0.15f, zz), new(x + w, y + 0.6f, zz - 1.6f), new(x, y + 0.6f, zz - 1.6f), M(Tex.Solar, 0x4E5569)); Quad(new(x + w, y, zz - 1.6f), new(x, y, zz - 1.6f), new(x, y + 0.6f, zz - 1.6f), new(x + w, y + 0.6f, zz - 1.6f), DarkSteel); Tri(new(x + w, y, zz), new(x + w, y, zz - 1.6f), new(x + w, y + 0.6f, zz - 1.6f), DarkSteel); Tri(new(x, y, zz - 1.6f), new(x, y, zz), new(x, y + 0.6f, zz - 1.6f), DarkSteel); } Load(s); }
}
