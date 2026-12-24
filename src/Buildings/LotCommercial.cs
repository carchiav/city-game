using System;
using System.Collections.Generic;
using Godot;

namespace CityGame;

// Shops, restaurants, offices and hotels.
sealed partial class Lot
{
    static readonly uint[] SignBoards = { 0x23282B, 0x4A2E22, 0x1F3A44, 0x35452F, 0x702C26, 0x2B3550, 0xC9C2B0, 0x8A5A2C };
    Trim LettersFor(uint board) => (board >> 16 & 255) > 0x90 ? Trim.Black : R.Pick(Trim.Cream, Trim.White, Trim.White);

    /// <summary>Asphalt with rows of bays along x, aisles, tree islands and lamps.</summary>
    void ParkingLot(float x0, float z0, float x1, float z1, bool trees = true)
    {
        Pave(x0, z0, x1, z1, Tarmac, 0.072f); float z = z1 - 0.3f, a = x0 + 0.4f, b = x1 - 0.4f; if (b - a < 5) return;
        bool island = trees && b - a > 16; float ia = island ? 1.6f : 0;
        for (int row = 0; z - 5f >= z0; row++)
        {
            // even rows are followed by an aisle, odd rows stand back to back with the next one
            Bays(a + ia, z - 5f, b - ia, z, false, row % 2 == 0 ? 1 : -1);
            if (island) for (int k = 0; k < 2; k++) { float ix = k == 0 ? a : b - ia; Pave(ix, z - 5f, ix + ia, z, Bark, 0.09f); Tree(ix + ia / 2, z - 2.5f, 4.5f, 7f); }
            z -= 5f; if (row % 2 == 0) z -= 6f; else if (trees && z - 5 > z0) LampPost((a + b) / 2, z, 6f, true, 0x5A5F62);
        }
    }

    // ------------------------------------------------------------ small shops

    void ShopSmall()
    {
        int floors = BuildingFactory.Floors(S.Look, S.Stage), v = Var, shop = 0; const float gh = 4.2f; float zF = hd - 0.6f, zB = MathF.Max(-hd + 1.2f, zF - Math.Clamp(D * 0.58f, 9f, 16f)); Base(M(Tex.Concrete, 0x8D8A83), 0x86827A); Forecourt(zF, Slabs, 0.8f); var at = Divide(W, v); var lod = To;
        for (int i = 0; i < at.Length - 1; i++)
        {
            float x0 = -hw + W * at[i], x1 = -hw + W * at[i + 1], w = x1 - x0; var f = PickFront((Idiom)((v + i * 3) % 7)); int up = floors - 1 + (floors > 1 && (v + i) % 4 == 1 ? 1 : 0); shop += Storefronts(f, x0, x1, zB, zF, gh, up > 0, shop);
            if (up > 0) { Slice(f, x0, x1, zB, zF, gh, 3.2f, up, new Cut { Left = true, Right = true, Well = w > 11 ? 1.4f : 0, Extra = (v + i) % 3 == 0 ? Extra.Bays : Extra.None, Top = (v + i) % 8 == 3 ? Topper.Pitched : Topper.Flat, Roof = (v + i) % 5 }); continue; }
            // one storey: the parapet carries the character
            var p = Rect(x0, zB, x1, zF); bool[] front = { true, false, false, false }, open = { true, false, true, false }; int kind = (v + i) % 4; float par = kind == 0 ? 1.1f : 0.8f; StreetRoof(p, open, gh, par, R.Pick(Roofing, RoofLight), f.Wall, f.Party, M(Tex.Ashlar, 0x9C9384)); float yt = gh + par, c = w / 2, r = MathF.Min(w * 0.3f, 2.6f);
            if (kind == 0) CrownMould(p, front, yt + 0.04f, 0.6f, f.Metal, 1.2f); Push(OnWall(new(x0, 0, zF), new(x1, 0, zF)));
            if (kind == 1) { Box(c - r, yt, -0.32f, c + r, yt + 0.9f, 0.02f, f.Wall, Side.Ring); Box(c - r - 0.07f, yt + 0.9f, -0.38f, c + r + 0.07f, yt + 1.02f, 0.1f, f.Trim, Side.All); Sign("LOGO", c, yt + 0.35f, 1.5f, 0.8f, 0.05f, 0x4A3A2C, Trim.Cream, false, false); Top = MathF.Max(Top, yt + 1); }
            else if (kind == 2) { float g = MathF.Min(w * 0.16f, 1.7f); Tri(new(0, yt, 0.02f), new(w, yt, 0.02f), new(c, yt + g, 0.02f), f.Wall); Tri(new(w, yt, -0.25f), new(0, yt, -0.25f), new(c, yt + g, -0.25f), f.Wall); To = lod & Lod.Near; for (int k = -1; k <= 1; k += 2) Bar(new(c + k * w / 2, yt + 0.02f, -0.12f), new(c, yt + g + 0.02f, -0.12f), 0.5f, 0.12f, f.Trim); To = lod; Top = MathF.Max(Top, yt + g); }
            else if (kind == 3) Box(0, gh + 0.25f, 0, w, gh + 0.6f, 0.16f, f.Metal, Side.Front | Side.Top | Side.Bottom);
            Pop(); AcUnit(x0 + w * 0.35f, gh, (zB + zF) / 2, 1.8f, 1.1f, 1.3f); if (w > 10) AcUnit(x0 + w * 0.7f, gh, zB + 3f, 1.5f, 1f, 1.2f); Vent(x0 + w * 0.6f, gh, zB + 2f, 1f); if (w > 6) { To = lod & Lod.Near; for (int k = 0; k < 2; k++) BoxC(x0 + w * (0.4f + k * 0.25f), gh, zF - 3f, 1.1f, 0.35f, 1.6f, M(Tex.Plain, 0x9DB4BF)); To = lod; }
        }
        Push(0, 0, zB, 180); Door(hw * 0.4f, 0.1f, 1f, 2.1f, 0x5C6466, DarkSteel); if (W > 14) RollDoor(-hw + 1.5f, -hw + 4.3f, 0.08f, 2.8f, 0x8A8F90); Pop(); RearCourt(zB, 1); if (R.Chance(0.6f)) Planter(-hw + 1.2f, hd - 0.35f, 1.4f, 0.45f);
    }

    /// <summary>Sign sticking out from a wall with a plain emblem.</summary>
    void BladeSign(float x, float y, float w, float h, uint col) { var s = To; To &= Lod.Near; Box(x - 0.09f, y, 0.15f, x + 0.09f, y + h, 0.15f + w, M(Tex.Plain, col).As(Kind.Surface), Side.All); Box(x - 0.1f, y + h * 0.3f, 0.15f + w * 0.2f, x + 0.1f, y + h * 0.7f, 0.15f + w * 0.8f, LampGlow, Side.Left | Side.Right); Bar(new(x, y + h * 0.9f, 0), new(x, y + h * 0.9f, 0.2f), 0.05f, 0.05f, DarkSteel); Bar(new(x, y + h * 0.1f, 0), new(x, y + h * 0.1f, 0.2f), 0.05f, 0.05f, DarkSteel); To = s; }

    // ------------------------------------------------------------ strip mall, diner, petrol station

    void StripMall()
    {
        int v = Var; Base(Lawn, 0x86827A); float bd = Math.Clamp(D * 0.36f, 12f, 17f), zB = -hd + 3.5f, zF = zB + bd, h = 5.2f; bool ell = v % 3 == 1 && W > 45; float wing = ell ? 13f : 0; Mat wall = v % 3 == 0 ? M(Tex.Brick, R.Pick(Bricks), true) : M(Tex.Plaster, R.Pick(Renders), true); Mat trim = M(Tex.Plain, R.Pick<uint>(0xC9C5B9, 0x4A4C4F, 0x6E4A34)); var lod = To;
        Vector2[] fp = ell ? new Vector2[] { new(-hw + 1, zF), new(hw - 1 - wing, zF), new(hw - 1 - wing, zF + 12), new(hw - 1, zF + 12), new(hw - 1, zB), new(-hw + 1, zB) } : Rect(-hw + 1, zB, hw - 1, zF); Walls(fp, 0, h, wall); FlatRoof(fp, h, 0.6f, RoofLight, wall, trim);
        // arcade with columns and lit fascia, shop units behind it
        float x0 = -hw + 1, x1 = ell ? hw - 1 - wing : hw - 1, len = x1 - x0; int n = Math.Max(3, (int)MathF.Round(len / 8.5f)); float u = len / n; int anchor = v % 2 == 0 ? 0 : n - 1; Pave(x0 - 1, zF, hw, zF + 3.4f, Slabs, 0.11f); Glow(0.25f, 0.8f); Push(OnWall(new(x0, 0, zF), new(x1, 0, zF)));
        for (int i = 0; i < n; i++)
        {
            uint board = R.Pick(SignBoards); bool big = i == anchor; string word = ShopWord(S.Look, v, big ? 0 : i + 1); Shopwindow(i * u + 0.2f, (i + 1) * u - 0.2f, 3.4f, wall, R.Chance(0.5f));
            if (big) { Box(i * u - 0.3f, 3.6f, -0.4f, (i + 1) * u + 0.3f, h + 2.4f, 3.1f, wall.Mul(0.94f), Side.All); Sign(word, (i + 0.5f) * u, h + 0.5f, u * 0.8f, 1.5f, 3.14f, board, LettersFor(board), true, false); To = lod & Lod.Near; Box(i * u - 0.4f, h + 2.4f, -0.5f, (i + 1) * u + 0.4f, h + 2.6f, 3.2f, trim, Side.All); To = lod; Top = MathF.Max(Top, h + 2.6f); }
            else Sign(word, (i + 0.5f) * u, 4.25f, u * 0.66f, 0.8f, 2.95f, board, LettersFor(board), false, false);
        }
        Box(0, 3.6f, 0, len, h - 0.2f, 2.9f, trim, Side.Front | Side.Left | Side.Right | Side.Top | Side.Bottom); To = lod & Lod.Near; for (int i = 0; i <= n * 2; i++) { float x = Math.Clamp(i * u / 2, 0.3f, len - 0.3f); BoxC(x, 0, 2.65f, 0.42f, 3.6f, 0.42f, i % 2 == 0 ? wall : trim, Side.Ring); BoxC(x, 0, 2.65f, 0.6f, 0.7f, 0.6f, M(Tex.Stone, 0x9C9384)); } for (int i = 0; i < n; i++) BoxC((i + 0.5f) * u, 3.55f, 1.5f, 1.6f, 0.06f, 0.3f, LampGlow, Side.All); To = lod; Pop();
        if (ell) { Push(OnWall(new(hw - 1 - wing, 0, zF + 12), new(hw - 1, 0, zF + 12))); Shopwindow(0.4f, wing - 0.4f, 3.4f, wall, true); uint b2 = R.Pick(SignBoards); Sign(ShopWord(S.Look, v, 9), wing / 2, 4.2f, wing * 0.6f, 0.9f, 0.1f, b2, LettersFor(b2)); Pop(); }
        for (int i = 0; i < n; i++) AcUnit(x0 + (i + 0.5f) * u, h, (zB + zF) / 2 + R.F(-2, 2), 2.4f, 1.3f, 1.7f); for (int i = 0; i < 4; i++) Vent(R.F(x0 + 2, x1 - 2), h, zB + R.F(1.5f, 4f));
        // parking, entrance, pylon
        float pz1 = hd - 2.6f, px1 = ell ? hw - 1 - wing : hw - 1; ParkingLot(-hw + 1, zF + 3.6f, px1, pz1); if (ell) Pave(px1, zF + 12.2f, hw - 1, pz1, Tarmac, 0.072f); Pave(-4f, pz1, 4f, hd, Tarmac, 0.074f); Pave(-hw, -hd, hw, zB, Tarmac, 0.07f); for (int i = 0; i < 3; i++) Dumpster(-hw + 5 + i * W * 0.33f, zB - 1.1f, 180);
        for (int k = -1; k <= 1; k += 2) { Hedge(k < 0 ? -hw + 0.6f : 5f, hd - 1.3f, k < 0 ? -5f : hw - 0.6f, hd - 1.3f, 0.9f, 0.8f); for (float x = 8; x < hw - 2; x += 8) Tree(k * x, hd - 1.4f, 5, 7.5f); } PylonSign(ShopWord(S.Look, v, 0), 6.4f, hd - 2.4f, 4.4f, 1.5f, 5f, 0x2B3550, Trim.White, 90); PylonSign("OPEN 24 H", 6.4f, hd - 2.4f, 4.4f, 1.0f, 3.7f, 0x702C26, Trim.White, 90);
    }

    /// <summary>Glazed shop front without its own sign, in a wall frame.</summary>
    void Shopwindow(float x0, float x1, float h, Mat pier, bool doorLeft)
    {
        var s = To; To = s & Lod.Far; if (To != 0) { var m = Glass.Facade(Fac.WinShop, Trim.DarkGrey); m.Bay = (x1 - x0) / 3; m.Floor = h - 0.4f; Quad(new(x0, 0.4f, 0.03f), new(x1, 0.4f, 0.03f), new(x1, h, 0.03f), new(x0, h, 0.03f), m, new(0, 0), new(3, 1), 0); }
        To = s & Lod.Near; float dw = 1.9f, d0 = doorLeft ? x0 + 0.4f : x1 - dw - 0.4f; Pane(d0, 0.1f, d0 + dw, 2.4f, 0.05f, Fac.WinDoor, Trim.DarkGrey); Pane(d0, 2.5f, d0 + dw, h, 0.05f, Fac.WinShop, Trim.DarkGrey);
        for (int k = 0; k < 2; k++) { float a = k == 0 ? x0 : d0 + dw + 0.1f, b = k == 0 ? d0 - 0.1f : x1; if (b - a < 0.6f) continue; Box(a, 0, 0, b, 0.45f, 0.08f, pier, Side.Front | Side.Top); Pane(a, 0.45f, b, h, 0.05f, Fac.WinShop, Trim.DarkGrey, Math.Max(1, (int)MathF.Round((b - a) / 1.9f))); } To = s;
    }

    void Diner()
    {
        int v = Var % 3; Base(Lawn, 0x86827A); bool side = Var >= 3; float k = side ? -1 : 1;
        if (v == 1) { FuelStation(k); return; }
        float bw = MathF.Min(W * 0.62f, 19f), bd = Math.Clamp(D * 0.34f, 8.5f, 11f), zB = -hd + 5f, zF = zB + bd, cx = -k * (hw - bw / 2 - 1.5f), x0 = cx - bw / 2, x1 = cx + bw / 2, h = 4.2f; var lod = To; Pave(-hw + 0.5f, -hd + 0.5f, hw - 0.5f, hd - 2.2f, Tarmac, 0.07f); Pave(x0 - 1.6f, zB - 0.6f, x1 + 1.6f, zF + 2.4f, Slabs, 0.1f); Glow(0.7f, 0.7f); Rigid(cx, (zB + zF) / 2);
        if (v == 0)
        {
            // railcar diner: steel skin, red bands, rounded ends, long window band
            var fp = Rounded(x0, zB, x1, zF, 2.2f, 3); var steel = M(Tex.SeamRoof, 0xB4B9BB); Walls(fp, 0, 1.05f, steel); Walls(fp, 1.05f, 2.75f, Glass.Facade(Fac.WinShop, Trim.Aluminium), 1.7f, 1); Walls(fp, 2.75f, h, steel); Cap(fp, h, RoofLight); To = lod & Lod.Near; Band(fp, 0.75f, 1.0f, 0.05f, M(Tex.Plain, 0x9E2B22)); Band(fp, 2.85f, 3.05f, 0.08f, LampGlow.Tint(0xFF5038)); Band(fp, 3.6f, 3.75f, 0.12f, M(Tex.Plain, 0x9E2B22)); Band(fp, h - 0.1f, h + 0.12f, 0.35f, steel, 0.4f); To = lod;
            Push(OnWall(new(x0, 0, zF), new(x1, 0, zF))); Box(bw / 2 - 1.5f, 0, 0, bw / 2 + 1.5f, 3.6f, 1.4f, steel, Side.NoBottom); Push(0, 0, 1.4f); Door(bw / 2, 0.1f, 1.8f, 2.3f, 0, Steel, false, true); Pop(); Sign("DINER", bw / 2, h + 1.1f, 7f, 1.7f, 0.3f, 0x8E2F27, Trim.Cream, true); Box(bw / 2 - 3.2f, h, 0.02f, bw / 2 - 3f, h + 0.4f, 0.2f, DarkSteel); Box(bw / 2 + 3f, h, 0.02f, bw / 2 + 3.2f, h + 0.4f, 0.2f, DarkSteel); Pop(); Top = h + 2;
        }
        else
        {
            // family restaurant with a drive-through and terrace
            var wall = M(Tex.Brick, R.Pick(Bricks), true); var fp = Rect(x0, zB, x1, zF); Walls(fp, 0, h, wall); FlatRoof(fp, h, 0.8f, RoofLight, wall, DarkSteel); PentRoofFront(x0, x1, zF, h, M(Tex.SeamRoof, 0x8E4A33)); Push(OnWall(new(x0, 0, zF), new(x1, 0, zF))); Shopwindow(1f, bw - 1f, 3f, wall, side); Sign(Var == 5 ? "PIZZA" : "BURGERS", bw / 2, h + 0.55f, 5.4f, 1.3f, 0.12f, 0xB0402A, Trim.Cream, true); Pop();
            Push(OnWall(new(x1, 0, zF), new(x1, 0, zB))); Window(bd * 0.6f, 1f, 1.5f, 1.3f, Fac.WinSmall, Trim.DarkGrey, DarkSteel); Pop(); Box(cx - 1.6f, 0, zF - 3f, cx + 1.6f, h + 2.6f, zF - 0.6f, M(Tex.Stone, 0x9C9384), Side.Ring | Side.Top); Top = h + 2.6f;
        }
        AcUnit(cx - 3, h, (zB + zF) / 2, 2.2f, 1.2f, 1.6f); AcUnit(cx + 3.4f, h, (zB + zF) / 2 - 1, 1.8f, 1.1f, 1.4f); Vent(cx, h, zB + 1.5f, 1.3f); Warped();
        for (int i = 0; i < 3; i++) TableSet(x0 + 2 + i * 2.6f, zF + 3.9f, true, 0xA8342A); Pave(x0, zF + 2.4f, x0 + 9, zF + 5.4f, Slabs, 0.095f);
        // bays along the free side and the front
        float fx = k > 0 ? x1 + 2.2f : -hw + 1, fw = k > 0 ? hw - 1 : x0 - 2.2f; if (fw - fx > 5) Bays(k > 0 ? hw - 6f : -hw + 1f, -hd + 2, k > 0 ? hw - 1f : -hw + 6f, zF + 2, true, (int)k); Bays(-hw + 6f, hd - 7.4f, hw - 6f, hd - 2.4f, false, -1); Pave(k * (hw - 4.5f) - 2.6f, hd - 2.4f, k * (hw - 4.5f) + 2.6f, hd, Tarmac, 0.073f); PylonSign(v == 0 ? "DINER" : Var == 5 ? "PIZZA" : "BURGERS", -k * (hw - 3f), hd - 2.2f, 4f, 1.6f, 4.6f, 0x8E2F27, Trim.Cream, 90); Hedge(-hw + 1, hd - 1.2f, hw - 8, hd - 1.2f, 0.7f, 0.7f); Dumpster(-k * (hw - 2.2f), -hd + 2f, 0); LampPost(k * hw * 0.3f, hd - 8.2f, 5.5f, true, 0x5A5F62); Tree(-k * (hw - 1.4f), hd - 4f, 5, 7); Tree(k * (hw - 1f), hd - 9f, 5, 7);
    }
    /// <summary>Metal awning roof along a front parapet.</summary>
    void PentRoofFront(float x0, float x1, float z, float y, Mat m) { ShedRoof(x0 - 0.4f, x1 + 0.4f, z, z + 1.5f, y - 0.95f, y - 0.1f, m, DarkSteel, 0.1f); }

    void FuelStation(float k)
    {
        Pave(-hw + 0.5f, -hd + 0.5f, hw - 0.5f, hd - 1.8f, M(Tex.Concrete, 0x8A8780), 0.07f); float sw = MathF.Min(W * 0.55f, 16f), zB = -hd + 2f, zF = zB + 8f, cx = -k * (hw - sw / 2 - 2); var wall = M(Tex.Panel, 0xC2C3BE); var lod = To; uint accent = Var >= 3 ? 0x2F6A4Au : 0xA8342Au;
        Rigid(cx, (zB + zF) / 2); var fp = Rect(cx - sw / 2, zB, cx + sw / 2, zF); Walls(fp, 0, 4.1f, wall); FlatRoof(fp, 4.1f, 0.5f, RoofLight, wall, M(Tex.Plain, accent)); Push(OnWall(new(cx - sw / 2, 0, zF), new(cx + sw / 2, 0, zF))); Shopwindow(0.6f, sw - 0.6f, 3f, wall, k > 0); Box(0, 3.15f, 0, sw, 3.95f, 0.12f, M(Tex.Plain, accent), Side.Front | Side.Bottom); Sign("MARKET", sw / 2, 3.55f, 4f, 0.7f, 0.15f, accent, Trim.White, false, false); Pop(); AcUnit(cx, 4.1f, zB + 3f, 2f, 1.1f, 1.5f); Quad(new(cx - sw / 2, 0.1f, zF + 2f), new(cx + sw / 2, 0.1f, zF + 2f), new(cx + sw / 2, 0.1f, zF), new(cx - sw / 2, 0.1f, zF), Slabs); Glow(0.3f, 0.8f);
        // canopy over the pumps
        float cz = (zF + 3 + hd - 3) / 2, cw = MathF.Min(W - 7, 18f), cd = MathF.Min(hd - zF - 6.5f, 9f), cy = 5.0f; Rigid(0, cz); Box(-cw / 2, cy, cz - cd / 2, cw / 2, cy + 0.95f, cz + cd / 2, M(Tex.Plain, 0xD0D0CB), Side.All, RoofLight); To = lod; Box(-cw / 2 - 0.03f, cy + 0.3f, cz - cd / 2 - 0.03f, cw / 2 + 0.03f, cy + 0.68f, cz + cd / 2 + 0.03f, M(Tex.Plain, accent).Lit(0.8f), Side.Ring); To = lod & Lod.Near;
        int np = cw > 14 ? 3 : 2; for (int i = 0; i < np; i++) { float x = (i - (np - 1) / 2f) * cw / np; BoxC(x, 0, cz, 0.4f, cy, 0.4f, Steel, Side.Ring); BoxC(x, 0.07f, cz, 1.3f, 0.16f, cd * 0.72f, Conc); for (int q = -1; q <= 1; q += 2) { BoxC(x, 0.22f, cz + q * cd * 0.22f, 0.55f, 1.75f, 0.9f, M(Tex.Plain, 0xC9CAC6)); BoxC(x, 1.35f, cz + q * cd * 0.22f, 0.58f, 0.45f, 0.6f, M(Tex.Plain, 0x1C1F22), Side.Left | Side.Right); BoxC(x, 1.97f, cz + q * cd * 0.22f, 0.6f, 0.3f, 0.95f, M(Tex.Plain, accent)); BoxC(x, cy - 0.05f, cz + q * cd * 0.28f, 1f, 0.06f, 1f, LampCold, Side.All); } }
        To = lod; Quad(new(-cw / 2, 0.076f, cz + cd / 2), new(cw / 2, 0.076f, cz + cd / 2), new(cw / 2, 0.076f, cz - cd / 2), new(-cw / 2, 0.076f, cz - cd / 2), M(Tex.Concrete, 0x9A978F)); Glow(1f, 1f); Warped(); Top = 6.2f;
        PylonSign("FUEL", k * (hw - 3f), hd - 2.2f, 3.4f, 1.6f, 4.8f, accent, Trim.White, 90); PylonSign("OPEN 24 H", k * (hw - 3f), hd - 2.2f, 3.4f, 1f, 3.6f, 0x23282B, Trim.Yellow, 90); for (int i = 0; i < 2; i++) { float x = (i * 2 - 1) * hw * 0.62f; Pave(x - 3f, hd - 1.8f, x + 3f, hd, M(Tex.Concrete, 0x8A8780), 0.073f); } Hedge(-hw * 0.62f + 3.6f, hd - 1f, hw * 0.62f - 3.6f, hd - 1f, 0.8f, 0.6f);
        float bx = k > 0 ? cx + sw / 2 + 1 : -hw + 1, ex = k > 0 ? hw - 1 : cx - sw / 2 - 1; if (ex - bx > 5) Bays(bx, zB, ex, zB + 5, false, 1); Dumpster(-k * (hw - 1.6f), -hd + 1.4f, 0); Tree(k * (hw - 1.2f), -hd + 9f, 5, 7);
    }

    // ------------------------------------------------------------ offices

    static Vector2[] Chamfer2(float x0, float z0, float x1, float z1, float c) => new Vector2[] { new(x0, z1), new(x1 - c, z1), new(x1, z1 - c), new(x1, z0), new(x0, z0) };

    /// <summary>Louvred plant enclosure on a big roof.</summary>
    void PlantRoom(float x0, float z0, float x1, float z1, float y) { if (x1 - x0 < 3 || z1 - z0 < 2) return; Box(x0, y, z0, x1, y + 3.1f, z1, M(Tex.Siding, 0x8A8F91), Side.Ring | Side.Top, Roofing); Top = MathF.Max(Top, y + 3.1f); AcUnit((x0 + x1) / 2, y + 3.1f, (z0 + z1) / 2, 2.8f, 1.4f, 1.9f); }

    /// <summary>Back side of a tall roof screen.</summary>
    void InnerScreen(Vector2[] p, float y, float h) { var s = To; To &= Lod.Near; var q = Grow(p, -0.3f); for (int i = 0; i < p.Length; i++) { int j = (i + 1) % p.Length; Quad(V3(q[j], y), V3(q[i], y), V3(q[i], y + h), V3(q[j], y + h), DarkSteel, 0.5f, 0.9f); Quad(V3(p[i], y + h), V3(p[j], y + h), V3(q[j], y + h), V3(q[i], y + h), Steel); } To = s; Top = MathF.Max(Top, y + h); }
    void PyramidTop(float x0, float z0, float x1, float z1, float y, float h, Mat m) { var t = new Vector3((x0 + x1) / 2, y + h, (z0 + z1) / 2); Vector3 a = new(x0, y, z1), b = new(x1, y, z1), c = new(x1, y, z0), d = new(x0, y, z0); Tri(a, b, t, m); Tri(b, c, t, m); Tri(c, d, t, m); Tri(d, a, t, m); Top = MathF.Max(Top, y + h); }
    /// <summary>Right triangle of facade: a-b along the base, c above one end.</summary>
    void TriFac(Vector3 a, Vector3 b, Vector3 c, Mat m, int bays, int floors, bool peakAtB)
    {
        a = X * a; b = X * b; c = X * c; var n = (b - a).Cross(c - a).Normalized(); for (int l = 0; l < 2; l++) { if ((To & (Lod)(1 << l)) == 0) continue; var buf = l == 0 ? Near : Far; int i = Vert(buf, a, n, AutoUv(a, n), new(0, 0), m, 1, 0); Vert(buf, b, n, AutoUv(b, n), new(bays, 0), m, 1, 0); Vert(buf, c, n, AutoUv(c, n), new(peakAtB ? bays : 0, floors), m, 1, 0); buf.Tri(i, i + 1, i + 2); }
    }
    /// <summary>Entrance to underground parking at the back of a tower.</summary>
    void RampDown(float x, float z) { Push(x, 0, z, 180); Box(-3.4f, 0, 0, 3.4f, 3.2f, 0.3f, Conc, Side.Front | Side.Top | Side.Left | Side.Right); RollDoor(-2.7f, 2.7f, 0.08f, 2.7f, 0x3E4345, 0.33f); Push(0, 0, 0.3f); Sign("PARKING", 0, 2.98f, 2.2f, 0.36f, 0.05f, 0x2B4F86, Trim.White, true, false); Pop(); Pop(); }

    // ------------------------------------------------------------ small and suburban offices

    void OfficeSmall()
    {
        int v = Var, floors = S.Stage < 4 ? 1 : 2; Base(Lawn, 0x8A867C); var h = PickHouseLook(2); h.Shutters = false; h.DoorCol = 0x2E4A38; bool flat = v % 3 == 1, modern = v % 3 == 2; h.Wall = flat ? M(Tex.Brick, R.Pick(Bricks), true) : modern ? M(Tex.Plaster, R.Pick<uint>(0xC9C6BE, 0xC4B499), true) : h.Wall; h.Corners = h.Wall.Tex == Tex.Siding; h.Win = flat ? Fac.WinCasement : h.Win; if (modern) { h.Trim = M(Tex.Plain, 0x2F3336); h.Casing = h.Trim; h.Frame = Trim.DarkGrey; h.Win = Fac.WinPicture; h.Y0 = 0.2f; }
        float side = v % 2 == 0 ? 1 : -1, bw = MathF.Min(W - 7.6f, 15f), cx = -side * ((W - bw) / 2 - 1.8f), fs = 5.2f, zF = hd - fs, bd = Math.Clamp(D * 0.38f, 8.5f, 12f), zB = zF - bd, fh = 3.2f, ye = h.Y0 + floors * fh; var vols = new List<Vol> { new(cx - bw / 2, cx + bw / 2, zB, zF, floors, flat ? 'N' : modern ? 'F' : v == 3 ? 'H' : 'G', true, 0.55f) { Fh = fh, HasDoor = true, DoorX = cx } }; if (!flat && !modern) vols.Add(new Vol(cx - 2f, cx + 2f, zF - 3f, zF + 1.4f, floors, 'G', false, 0.7f) { Fh = fh, HasDoor = true, DoorX = cx }); if (modern) vols.Add(new Vol(cx + side * bw * 0.1f, cx + side * bw / 2, zF - 5f, zF + 1.2f, floors, 'F', true, 0) { Fh = fh + 0.4f, Wall = M(Tex.Plank, 0x8B6240, true) });
        Rigid(cx, (zF + zB) / 2); for (int i = 0; i < vols.Count; i++) HouseVol(vols, i, h); var lod = To; if (flat) { var fp = Rect(cx - bw / 2, zB, cx + bw / 2, zF); FlatRoof(fp, ye, 0.8f, Roofing, h.Wall, h.Trim, 0.25f); Cornice(fp, ye + 0.7f, 0.5f, h.Trim, false); } if (flat || modern) AcUnit(cx, ye + (modern ? 0.1f : 0), zB + 3f, 1.8f, 1f, 1.3f);
        float dz = zF + (!flat && !modern ? 1.4f : 0), dx = modern ? cx - side * bw * 0.15f : cx; Push(0, 0, dz); Door(dx, h.Y0, 1.7f, 2.3f, 0, h.Trim, true, true); Box(dx - 1.3f, 0, 0, dx + 1.3f, h.Y0 - 0.02f, 1.3f, Conc, Side.Front | Side.Left | Side.Right | Side.Top); Steps(dx, 1.3f, 2.2f, h.Y0 - 0.02f, Conc); To &= Lod.Near; Box(dx - 1.5f, h.Y0 + 2.6f, 0, dx + 1.5f, h.Y0 + 2.8f, 1.5f, h.Trim, Side.All); To = lod; Pop(); string word = new[] { "CLINIC", "BANK", "OPTICIAN", "TO LET", "PHARMACY", "BANK" }[v]; Push(0, 0, zF); if (flat) Sign(word, cx, h.Y0 + 3f + (floors - 1) * 0.1f, 3.6f, 0.6f, 0.06f, 0x23282B, Trim.Cream); Pop();
        PlantBed(cx - bw / 2, cx + bw / 2, zF, dx, 0, 3); Box2Ground(vols); Warped(); Path(dx - 0.9f, dx + 0.9f, hd, dx - 0.9f, dx + 0.9f, dz + 2f, new(cx, (zF + zB) / 2), Slabs, 0.086f); Prop(dx - side * 3f, hd - 1.4f, 0, () => { var br = M(Tex.Brick, 0x8E5140); BoxC(0, 0, 0, 2.6f, 0.5f, 0.45f, br); for (int k = 0; k < 2; k++) { Push(0, 0, k == 0 ? 0.12f : -0.12f, k * 180); Sign(word, 0, 1.0f, 2.3f, 0.85f, 0.06f, 0xC9C2B0, Trim.DarkGreen, false); Pop(); } }); Shrub(dx - side * 1.4f, hd - 1.4f, 0.45f, 0.7f); Shrub(dx - side * 4.6f, hd - 1.4f, 0.45f, 0.7f);
        float x0 = side > 0 ? hw - 5.4f : -hw + 0.4f; Pave(x0, -hd + 0.4f, x0 + 5f, hd, Tarmac, 0.075f); if (zB + hd > 6.5f) { Pave(-hw + 0.6f, -hd + 0.4f, hw - 0.6f, -hd + 6f, Tarmac, 0.075f); Bays(side > 0 ? -hw + 1 : -hw + 6, -hd + 0.5f, side > 0 ? hw - 6 : hw - 1, -hd + 5.5f, false, 1); } Bays(x0 + (side > 0 ? 0 : 0), zB, x0 + 5f, zF + 1, true, (int)side); Hedge(-side * (hw - 0.5f), hd - 1f, -side * (hw - 0.5f), -hd + 6.6f, 0.6f, 1.3f); Tree(-side * (hw - 1.8f), hd - 2.2f, 5, 8); Tree(-side * (hw - 2.4f), zB - 2f, 6, 9); LampPost(x0 + (side > 0 ? -0.5f : 5.5f), hd - 2f, 3.6f);
    }

    void OfficePark()
    {
        int v = Var, floors = S.Stage < 3 ? 2 : S.Stage < 6 ? 3 : 4; const float gh = 4.2f, fh = 3.8f; Base(Lawn, 0x86827A); var lod = To; float ye = gh + (floors - 1) * fh; bool front = v % 2 == 0; // building at the back with parking in front, or the other way round
        float bd = Math.Clamp(D * 0.36f, 14f, 18f), zB = front ? hd - 8f - bd : -hd + 4.2f, zF = zB + bd, bw = MathF.Min(W - 10f, 44f), x0 = -bw / 2, x1 = bw / 2; Mat wall = v switch { 0 => M(Tex.Brick, 0x8A6656), 1 => M(Tex.Concrete, 0xB0ABA0), 2 => M(Tex.Panel, 0xBFC1BE), 3 => M(Tex.Brick, 0xAE9478), 4 => M(Tex.Plaster, 0xC4B499), _ => M(Tex.Panel, 0x6E777B) }; Fac st = v is 2 or 5 ? Fac.TechGlass : Fac.OfficeRibbon; Trim tt = v is 2 or 5 ? Trim.SpandrelGrey : Trim.DarkGrey;
        Vector2[] fp = v % 3 == 2 ? new Vector2[] { new(x0, zF), new(-4f, zF), new(-4f, zF - 2.5f), new(4f, zF - 2.5f), new(4f, zF), new(x1, zF), new(x1, zB), new(x0, zB) } : Chamfer(x0, zB, x1, zF, 2.5f); Rigid(0, (zB + zF) / 2); Walls(fp, 0, gh, wall.Facade(st, tt), 3f, 1); Walls(fp, gh, ye, wall.Facade(st, tt), 3f, floors - 1); SlabEdges(fp, gh - fh, fh, floors + 1, 1, 0.12f, 0.35f, wall.Mul(1.05f)); FlatRoof(fp, ye, 1.1f, RoofLight, wall, Steel); PlantRoom(-bw * 0.2f, zB + 3, bw * 0.16f, zF - 4, ye); AcUnit(bw * 0.3f, ye, zB + bd / 2, 2.4f, 1.3f, 1.7f); AcUnit(-bw * 0.34f, ye, zB + bd / 2, 2.4f, 1.3f, 1.7f);
        // glazed entrance bay with canopy, both sides
        for (int k = 0; k < 2; k++) { Push(0, 0, (zB + zF) / 2, k * 180); float zz = bd / 2 - (v % 3 == 2 && k == 0 ? 2.5f : 0); var gm = M(Tex.Panel, 0x8F9498).Facade(Fac.OfficeGlass, Trim.SpandrelGrey); var bay = Rect(-3.9f, zz - 1, 3.9f, zz + 0.9f); Walls(bay, 0, ye + 1.6f, gm, 2.6f, floors, false, 2); Cap(bay, ye + 1.6f, Steel); Push(0, 0, zz + 0.9f); To = lod & Lod.Near; Box(-3.6f, 3.2f, 0, 3.6f, 3.5f, 3f, Steel, Side.All); for (int q = -1; q <= 1; q += 2) BoxC(q * 3.2f, 0, 2.7f, 0.2f, 3.2f, 0.2f, Steel, Side.Ring); BoxC(0, 3.15f, 1.6f, 5f, 0.05f, 0.4f, LampCold, Side.All); Door(0, 0.08f, 2.8f, 2.6f, 0, DarkSteel, false, true); To = lod; Pop(); Pop(); } Top = MathF.Max(Top, ye + 1.6f); Warped();
        float py0 = front ? -hd + 1.5f : zF + 6f, py1 = front ? zB - 4f : hd - 6f; ParkingLot(-hw + 1.5f, py0, hw - 1.5f, py1); float dx = hw - 5f; Pave(dx - 3f, MathF.Min(py1, hd - 6f) - 1, dx + 3f, hd, Tarmac, 0.077f); Pave(-hw + 3, front ? zB - 3.4f : zF + 0.6f, hw - 3, front ? zB - 1.2f : zF + 2.8f, Slabs, 0.08f); Quad(new(-2f, 0.084f, hd), new(2f, 0.084f, hd), new(2f, 0.084f, front ? zF : py1), new(-2f, 0.084f, front ? zF : py1), Slabs); Glow(0.1f, 0.5f); if (!front) Pave(-2, zF, 2, py0, Slabs, 0.084f);
        // landscape
        for (int k = -1; k <= 1; k += 2) { for (int i = 0; i < 3; i++) Tree(k * (hw * (0.3f + 0.24f * i)) - (k > 0 && i == 2 ? 4 : 0), hd - R.F(2f, 4f), 6, 10); Tree(k * (bw / 2 + 2.6f), (zB + zF) / 2 + 4, 6, 10); Tree(k * (bw / 2 + 2.6f), (zB + zF) / 2 - 4, 6, 10); PlantBedRow(k < 0 ? x0 : 4.5f, k < 0 ? -4.5f : x1, zF + 0.9f); PlantBedRow(k < 0 ? x0 : 4.5f, k < 0 ? -4.5f : x1, zB - 0.8f); LampPost(k * 2.8f, hd - 3f, 3.4f); }
        if (front && W > 44) { Rigid(-hw * 0.5f, hd - 4.2f); Disc(-hw * 0.5f, hd - 4.2f, 0.09f, 3.1f, 18, Pebbles); Disc(-hw * 0.5f, hd - 4.2f, 0.1f, 2.6f, 18, Pond); Warped(); }
        Prop(5.5f, hd - 1.6f, 0, () => { BoxC(0, 0, 0, 4.4f, 0.35f, 0.7f, M(Tex.Stone, 0x9C9384)); BoxC(0, 0.35f, 0, 4f, 1.3f, 0.35f, wall); for (int k = 0; k < 2; k++) { Push(0, 0, 0, k * 180); Sign("LOGO", -1.3f, 1f, 1.1f, 0.9f, 0.2f, 0x2F3336, Trim.White, false, false); Pop(); } }); Dumpster(-hw + 2.5f, front ? -hd + 2f : zB, 90); BikeRack(8f, front ? zB - 2.2f : zF + 2f, 0, 6);
    }
    void PlantBedRow(float x0, float x1, float z) { for (float x = x0 + 0.8f; x < x1; x += 1.9f) Shrub(x, z, R.F(0.45f, 0.65f), R.F(0.5f, 0.9f), R.Pick<uint>(0x4C6130, 0x3F5530, 0x6B7340)); }
}
