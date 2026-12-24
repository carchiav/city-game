using System;
using Godot;

namespace CityGame;

// Everything about cars: fuel, repairs, washing, dealers.
sealed partial class Lot
{
    // ------------------------------------------------------------ fuel station

    void GasStation()
    {
        int v = Var; float k = v % 2 == 0 ? 1 : -1; var s = DressUp(v); Base(Lawn, 0x86827A); var lod = To; var apron = M(Tex.Concrete, Tier == 1 ? 0x827E74u : 0x918E86u); Pave(-hw + 0.6f, -hd + 0.6f, hw - 0.6f, hd - 2.2f, apron, 0.07f);
        float sw = Math.Clamp(W * 0.5f, 12f, Tier == 1 ? 15f : 20f), sd = D < 38 ? 8f : 10f, h = Tier == 3 ? 4.4f : 4.1f, zB = -hd + 2f, zF = zB + sd, cx = v < 2 ? 0 : -k * (hw - sw / 2 - 2f), x0 = cx - sw / 2, x1 = cx + sw / 2; Rigid(cx, (zB + zF) / 2);
        Shell(x0, zB, x1, zF, h, 0.5f, s); Push(OnWall(new(x0, 0, zF), new(x1, 0, zF)));
        if (Tier == 1) { ShopGlass(0.6f, sw - 0.6f, 2.9f, v % 3 + 1, s.Base); Box(-0.05f, 3.05f, 0, sw + 0.05f, h + 0.55f, 0.18f, Fill(), Side.All & ~Side.Back); BrandSign(0, sw / 2, 3.85f, 5f, 1.25f, 0.2f, false); Posters(0.8f, sw - 1, 1.3f); IceBoxAt(sw - 2.4f); }
        else if (Tier == 2) { ShopGlass(0.6f, sw * 0.6f, 3f, 0, s.Base); FlatCanopy(-0.2f, sw * 0.62f, 3.15f, 1.6f, s.Trim); Portal(sw * 0.8f, sw * 0.36f, h + 1.3f, 0.7f, s.Feature, s.Coping, sw * 0.3f); }
        else { ShopGlass(0.5f, sw - 0.5f, 3.5f, 3, s.Base, 0.15f); Box(-1f, 3.7f, -sd * 0.4f, sw + 1f, 3.98f, 2.6f, M(Tex.Plank, 0x8A6444), Side.All, RoofLight); BrandLetters(0, sw / 2, 4.45f, 3.4f, 0.03f, s.Wall, Trim.Cream); FlatCanopy(-0.9f, sw + 0.9f, 3.62f, 2.5f, M(Tex.Plank, 0x8A6444), 0.08f); }
        Pop(); Warped(); Pave(x0 - 0.5f, zF, x1 + 0.5f, zF + 1.9f, Slabs, 0.1f); Glow(0.3f, 0.9f); if (zF + 7f < hd - 14f) Bays(x0, zF + 2f, x1, zF + 7f, false, -1, 2.7f, true, apron);
        // canopy with pumps
        bool bays = zF + 7f < hd - 14f; float ca = zF + (bays ? 7.5f : 3f), cb = hd - 4.4f, cz = (ca + cb) / 2, cd = MathF.Min(cb - ca, Tier == 3 ? 9f : 8f), cw = MathF.Min(W - 9f, 24f); if (bays) cz = MathF.Max(cz, zF + 10.8f + cd * 0.34f); float gx = k * (hw * 0.6f + 2f), za = zF + 8.7f; if (bays) Route((gx, hd), (gx, za), (k > 0 ? x0 + 1.3f : x1 - 1.3f, za)); FuelCanopy(cz, cw, cd, Tier == 3 ? v % 2 == 0 ? 2 : 1 : Tier == 1 ? (v == 3 ? 3 : 0) : v % 2, apron);
        Verge(2.2f, 7f, -hw * 0.6f, hw * 0.6f); PriceSign(k * 1.6f, hd - 1.3f, Tier == 1 ? 7.5f : Tier == 2 ? 6.4f : 4.6f);
        // edges of the lot
        Prop(-k * (hw - 1.5f), hd - 6f, 0, () => { BoxC(0, 0, 0, 0.5f, 1.4f, 0.4f, Fill(Hue.Accent)); BoxC(0, 1.4f, 0, 0.6f, 0.3f, 0.5f, White); }); Dumpster(-k * (hw - 1.8f), -hd + 1.8f, 0); ShopBin(k > 0 ? x0 - 0.8f : x1 + 0.8f, zF + 1.2f); for (int i = -1; i <= 1; i += 2) LampPost(i * (hw - 1f), hd - 3.4f, 7f, false, 0x5A5F62);
        if (Tier == 3) { float free = hw - 6.4f - (k > 0 ? x1 : -x0); if (bays && free > 3.4f) { _aisle = MathF.Min(free / 2, 3f); float lx = k * (hw - 6.4f - _aisle); for (int i = 0; i < 3; i++) EvPost(k * (hw - 0.9f), -hd + 5f + i * 2.8f, -k * 90); SideBays(k > 0 ? hw - 6.4f : -hw + 1.4f, -hd + 3.4f, -hd + 11.8f, (int)k); Route((gx, hd), (gx, za), (lx, za), (lx, -hd + 4.8f)); _aisle = 3; } Hedge(-k * (hw - 0.4f), hd - 4f, -k * (hw - 0.4f), -hd + 4f, 0.6f, 1.1f); Tree(-k * (hw - 1.2f), zF + 2f, 6, 8); Planter(k > 0 ? x0 - 0.2f : x1 + 0.2f, zF + 1.2f, 1.6f, 0.6f); }
        else if (Tier == 1) { Pennants(new(-hw + 1, 6.4f, hd - 3.4f), new(-cw / 2, 5.6f, cz + cd / 2)); Pennants(new(hw - 1, 6.4f, hd - 3.4f), new(cw / 2, 5.6f, cz + cd / 2)); }
        void IceBoxAt(float u) { var keep = _fit; Push(0, 0, 0.75f); BoxC(u, 0.1f, 0, 1.7f, 1.8f, 0.8f, M(Tex.Plain, 0xDADFE2)); Box(u - 0.75f, 1.4f, 0.4f, u + 0.75f, 1.75f, 0.42f, M(Tex.Plain, 0x2A66B0), Side.Front); Pop(); _fit = keep; }
    }

    /// <summary>Roof over the pumps. kind 0: flat box, 1: two wings rising from the middle, 2: slim timber-lined slab, 3: round mushrooms.</summary>
    void FuelCanopy(float cz, float cw, float cd, int kind, Mat apron)
    {
        var lod = To; Rigid(0, cz); float y = Tier == 3 ? 5.2f : 4.9f, x0 = -cw / 2, x1 = cw / 2, z0 = cz - cd / 2, z1 = cz + cd / 2; int np = Math.Clamp((int)MathF.Round(cw / 6.4f), 2, 4); float step = cw / np;
        Quad(new(x0, 0.077f, z1), new(x1, 0.077f, z1), new(x1, 0.077f, z0), new(x0, 0.077f, z0), apron.Mul(1.06f)); Glow(0.9f, 0.9f);
        switch (kind)
        {
            case 0:
                Box(x0, y, z0, x1, y + 1.05f, z1, Fill(), Side.All, RoofLight); Box(x0 - 0.03f, y + 0.08f, z0 - 0.03f, x1 + 0.03f, y + 0.24f, z1 + 0.03f, Fill(Hue.Accent).Lit(0.8f), Side.Ring); Push(0, 0, z1); BrandSign(0, 0, y + 0.64f, MathF.Min(cw * 0.5f, 3.2f), 0.76f, 0.02f, false); Pop(); Push(0, 0, z0, 180); BrandSign(0, 0, y + 0.64f, 3f, 0.76f, 0.02f, false); Pop(); for (int q = -1; q <= 1; q += 2) { Push(q * cw / 2, 0, cz, q * 90); BrandSign(0, 0, y + 0.64f, 3f, 0.76f, 0.02f, false); Pop(); } Top = MathF.Max(Top, y + 1.05f); break;
            case 1:
                for (int q = -1; q <= 1; q += 2)
                {
                    Vector3 a = new(0, y, z1), b = new(q * cw / 2, y + 1.7f, z1), c = new(q * cw / 2, y + 1.7f, z0), e = new(0, y, z0), up = new(0, 0.35f, 0); if (q > 0) { Quad(a + up, b + up, c + up, e + up, RoofLight); Quad(e, c, b, a, Tier == 3 ? M(Tex.Plank, 0x8A6444) : White, 0.8f, 0.8f); Quad(a, b, b + up, a + up, Fill()); Quad(b, c, c + up, b + up, Fill()); Quad(c, e, e + up, c + up, Fill()); }
                    else { Quad(b + up, a + up, e + up, c + up, RoofLight); Quad(c, e, a, b, Tier == 3 ? M(Tex.Plank, 0x8A6444) : White, 0.8f, 0.8f); Quad(b, a, a + up, b + up, Fill()); Quad(c, b, b + up, c + up, Fill()); Quad(e, c, c + up, e + up, Fill()); }
                }
                Box(-1.75f, y + 0.42f, z0 - 0.02f, 1.75f, y + 1.38f, z1 + 0.02f, DarkSteel, Side.NoBottom); for (int q = 0; q < 2; q++) { Push(0, 0, cz, q * 180); BrandSign(0, 0, y + 0.9f, 3.4f, 0.85f, cd / 2 + 0.04f, false); Pop(); } Top = MathF.Max(Top, y + 2.1f); break;
            case 2:
                Box(x0 - 0.6f, y, z0 - 0.4f, x1 + 0.6f, y + 0.42f, z1 + 0.4f, M(Tex.Plain, 0xD6D5D0), Side.Ring | Side.Top, RoofLight); Box(x0 - 0.6f, y - 0.02f, z0 - 0.4f, x1 + 0.6f, y, z1 + 0.4f, M(Tex.Plank, 0x9A7450), Side.Bottom); for (int q = 0; q < 2; q++) { Push(0, 0, cz, q * 180); BrandLetters(0, 0, y + 0.75f, 2.2f, cd / 2 + 0.3f, M(Tex.Plain, 0x2C2F31), Trim.White); Box(-1.2f, y + 0.42f, cd / 2 + 0.2f, 1.2f, y + 1.08f, cd / 2 + 0.29f, M(Tex.Plain, 0x2C2F31), Side.All); Pop(); } Top = MathF.Max(Top, y + 1.1f); RoofSolarFlat(x0 + 0.4f, z1 - 0.6f, y + 0.42f, (int)((cw - 1) / 1.05f), Math.Max(1, (int)(cd / 2.4f))); break;
            default:
                for (int i = 0; i < np; i++) { float x = (i - (np - 1) / 2f) * step, r = MathF.Min(step * 0.46f, cd / 2); Cyl(x, cz, y - 0.9f, y, 0.3f, r * 0.8f, 18, White, false); Cyl(x, cz, y, y + 0.7f, r, r, 18, Fill(), true, RoofLight); Cyl(x, cz, y + 0.18f, y + 0.36f, r + 0.03f, r + 0.03f, 18, Fill(Hue.Accent).Lit(0.8f), false); Push(x, 0, cz); BrandSign(0, 0, y + 1.6f, 1.6f, 1.6f, 0.1f, true, Logo.Icon); Push(0, 0, 0, 180); BrandSign(0, 0, y + 1.6f, 1.6f, 1.6f, 0.1f, true, Logo.Icon); Pop(); Pop(); } Top = MathF.Max(Top, y + 2.4f); break;
        }
        Stop(-cw / 2 + step / 2 - 0.6f, cz - cd * 0.4f, cw / 2 - step / 2 + 0.6f, cz + cd * 0.4f); To = lod & Lod.Near;
        for (int i = 0; i < np; i++)
        {
            float x = (i - (np - 1) / 2f) * step, il = cd * 0.68f; BoxC(x, 0.07f, cz, 1.2f, 0.16f, il, Conc); if (kind != 3) for (int q = -1; q <= 1; q += 2) BoxC(x, 0.2f, cz + q * il * 0.42f, 0.32f, y - 0.2f + (kind == 1 ? MathF.Abs(x) * 3.4f / cw : 0), 0.32f, Tier == 3 ? M(Tex.Plain, 0x2C2F31) : White, Side.Ring); else BoxC(x, 0.2f, cz, 0.5f, y - 0.9f, 0.5f, White, Side.Ring);
            for (int q = -1; q <= 1; q += 2) { float z = cz + q * il * 0.22f; BoxC(x, 0.22f, z, 0.55f, 1.6f, 0.95f, Tier == 3 ? M(Tex.Plain, 0x2C2F31) : White); BoxC(x, 1.2f, z, 0.58f, 0.42f, 0.62f, M(Tex.Plain, 0x1C1F22).Lit(0.3f), Side.Left | Side.Right); BoxC(x, 1.82f, z, 0.6f, 0.32f, 1f, Fill()); BoxC(x, 0.5f, z, 0.59f, 0.4f, 0.8f, Fill(Hue.Accent), Side.Left | Side.Right); float ly = kind == 1 ? y + MathF.Abs(x) * 3.4f / cw - 0.05f : y - 0.05f; if (kind != 3) BoxC(x + step * 0.24f * q, ly, z, 0.8f, 0.05f, 0.8f, LampCold, Side.Bottom); }
            foreach (float q in new[] { -1f, 1f }) Prop(x, cz + q * (il / 2 + 0.35f), 0, () => Cyl(0, 0, 0, 1f, 0.09f, 0.09f, 6, M(Tex.Plain, 0xD9A82E)));
        }
        To = lod; Warped();
    }

    /// <summary>Fuel prices on the street sign.</summary>
    void PriceSign(float x, float z, float h)
    {
        var s = Save(); _prop = true; Rigid(x, z); Push(x, Ground, z, 90); float w = 2.5f; bool fine = Tier == 3; Box(-w / 2, fine ? 0 : 1.6f, -0.2f, w / 2, h, 0.2f, fine ? M(Tex.Panel, 0x23272A) : Fill(), Side.All); if (!fine) for (int k = -1; k <= 1; k += 2) BoxC(k * 0.85f, 0, 0, 0.26f, 1.6f, 0.26f, Tier == 1 ? Fill(Hue.Accent) : DarkSteel, Side.Ring);
        for (int k = 0; k < 2; k++)
        {
            Push(0, 0, 0, k * 180); if (fine) { BrandLetters(0, 0, h - 0.9f, 1.3f, 0.21f, M(Tex.Panel, 0x23272A), Trim.Cream, Logo.LooseIcon); BrandLetters(0, 0, h - 1.95f, 2.2f, 0.21f, M(Tex.Panel, 0x23272A), Trim.Cream); } else { BrandSign(0, 0, h - 1.15f, 2.3f, 2.1f, 0.215f, false, Logo.Icon); BrandSign(0, 0, h - 2.6f, 2.42f, 0.62f, 0.215f, false); }
            var l = To; To &= Lod.Near; float y0 = fine ? h - 2.7f : h - 3.3f; for (int i = 0; i < 3 && y0 - i * 0.5f > (fine ? 0.4f : 1.7f); i++) { Box(-w / 2 + 0.12f, y0 - i * 0.5f - 0.2f, 0.2f, w / 2 - 0.12f, y0 - i * 0.5f + 0.2f, 0.215f, Black, Side.Front); Digits(349 + i * 26 + Var * 7, 0.45f, y0 - i * 0.5f, 0.36f, 0.225f); } To = l; Pop();
        }
        Pop(); Load(s);
    }

    // ------------------------------------------------------------ repairs and tires

    void AutoRepair()
    {
        int v = Var; float k = v % 2 == 0 ? 1 : -1; var s = DressUp(v == 3 ? 1 : v + 1); if (Tier == 1 && v == 2) s.Wall = M(Tex.MetalRib, 0xA9B0B2, true); Base(M(Tex.Concrete, 0x86837B), 0x7E7A70); Pave(-hw + 0.5f, -hd + 0.5f, hw - 0.5f, hd - 2f, Tarmac, 0.07f);
        bool wing = v >= 2 && D > 35; float dep = Math.Clamp(wing ? W * 0.4f : D * 0.32f, 9f, 12.5f), len = wing ? MathF.Min(D - 7f, 30f) : MathF.Min(W - 4f, 32f), h = 4.8f; Push(wing ? -k * (hw - 1.8f - dep) : 0, 0, wing ? -hd + 1.8f + len / 2 : -hd + 1.8f + dep, wing ? k * 90 : 0);
        Rigid(0, -dep / 2); Shell(-len / 2, -dep, len / 2, 0, h, 0.7f, s); float off = MathF.Min(6f, len * 0.26f); int nb = Math.Max(2, (int)((len - off - 0.6f) / 4.1f)); float bw = (len - off - 0.6f) / nb; bool flip = k < 0; Push(-len / 2, 0, 0); var lod = To;
        float ox = flip ? len - off : 0, bx = flip ? 0.3f : off + 0.3f; ShopGlass(ox + 0.5f, ox + off - 0.4f, 3f, flip ? 2 : 1, s.Base);
        for (int i = 0; i < nb; i++)
        {
            float a = bx + i * bw + 0.35f, b = a + bw - 0.7f; bool open = (i * 3 + v) % 4 == 1; if (open) { Quad(new(a, 0.08f, 0.02f), new(b, 0.08f, 0.02f), new(b, 3.5f, 0.02f), new(a, 3.5f, 0.02f), M(Tex.Plain, 0x15181A)); To = lod & Lod.Near; Box(a, 3.1f, 0, b, 3.5f, 0.1f, Steel, Side.Front | Side.Bottom); BoxC((a + b) / 2, 3.05f, 0.05f, b - a - 0.5f, 0.05f, 0.1f, LampCold, Side.All); To = lod; }
            else if (Tier == 3) { Pane(a, 0.1f, b, 3.5f, 0.04f, Fac.WinDark, Trim.DarkGrey, 1, 4); } else RollDoor(a, b, 0.08f, 3.4f, Tier == 1 ? R.Pick<uint>(0xB9BDBE, 0x9AA3A6, 0xC9C5B9) : 0xB4B9BB); if (!open) continue; ShowCar((a + b) / 2, wing ? -1.1f : 0.4f, 180, R.Pick(CarCols), 0.55f);
        }
        if (Tier == 1) { Box(-0.05f, h - 1.05f, 0, len + 0.05f, h + 0.72f, 0.16f, Fill(), Side.All & ~Side.Back); BrandSign(0, len / 2, h - 0.17f, MathF.Min(6.4f, len * 0.7f), 1.6f, 0.18f, false); }
        else if (Tier == 2) { Stop(ox, 0, ox + off, 0.5f); Box(ox, 0, -2f, ox + off, h + 1.7f, 0.22f, s.Feature, Side.All & ~Side.Bottom, Roofing); Push(0, 0, 0.22f); ShopGlass(ox + 0.5f, ox + off - 0.4f, 3f, flip ? 2 : 1, s.Base); Pop(); BrandSign(0, ox + off / 2, h + 0.4f, off - 0.7f, (off - 0.7f) / 4, 0.32f); FlatCanopy(bx, bx + nb * bw, 3.75f, 1.1f, Fill(Hue.Accent)); Top = MathF.Max(Top, h + 1.8f); }
        else { BrandLetters(0, ox + off / 2, h - 0.75f, off - 0.8f, 0.03f, s.Wall, v == 1 || v == 3 ? Trim.Black : Trim.Cream); FlatCanopy(-0.4f, len + 0.4f, 3.7f, 1.6f, s.Feature, 0.3f); }
        Pop();
        if (wing) { Push(!flip ? OnWall(new(-len / 2, 0, -dep), new(-len / 2, 0, 0)) : OnWall(new(len / 2, 0, 0), new(len / 2, 0, -dep))); ShopGlass(dep * 0.12f, dep * 0.88f, 2.9f, 0, s.Base, 0.9f); if (Tier == 3) BrandLetters(0, dep / 2, 3.95f, dep * 0.6f, 0.03f, s.Wall, Trim.Cream); else BrandSign(0, dep / 2, 4.05f, dep * 0.62f, dep * 0.155f, 0.12f); Pop(); }
        // tires, drums, tools
        if (Tier < 3 && (!wing || W > 30)) for (int i = 0; i < 3; i++) TireStack((flip ? -1 : 1) * (len / 2 - 0.8f - i * 0.85f) * -1, 0.7f, R.I(3, 6)); Pop(); Warped();
        if (wing) { SideBays(k > 0 ? hw - 5.8f : -hw + 0.8f, -hd + 2f, hd - 3f, (int)k); Route((k * (hw - 9f), hd), (k * (hw - 9f), -hd + 3.4f)); } else CarPark(-hw + 0.8f, -hd + 1.8f + dep + 6.5f, hw - 0.8f, hd - 2.1f, k * hw * 0.5f, 6.6f, false);
        Verge(2f, 7f, wing ? k * (hw - 9.6f) : k * hw * 0.5f); StreetSign(wing ? -k * (hw - 2.6f) : -k * (hw - 2.4f), hd - 1.1f, Tier == 1 ? v % 2 : Tier == 2 ? 2 : 4, Tier == 1 ? 6.6f : 4.6f); Dumpster(k * (hw - 1.8f), -hd + 1.6f, 0);
        if (Tier == 1) { FenceSteel(-hw + 0.3f, hd - 2.4f, -hw + 0.3f, -hd + 0.4f, 1.9f, 0x7E8486, 0.6f); FenceSteel(hw - 0.3f, -hd + 0.4f, hw - 0.3f, hd - 2.4f, 1.9f, 0x7E8486, 0.6f); Pennants(new(-hw + 1, 5f, hd - 2.3f), new(hw - 1, 5f, hd - 2.3f)); for (int i = -1; i <= 1; i += 2) Prop(i * (hw - 1), hd - 2.3f, 0, () => BoxC(0, 0, 0, 0.09f, 5f, 0.09f, Steel, Side.Ring)); } else Hedge(-k * (hw - 0.5f), -hd + 1, -k * (hw - 0.5f), hd - 3, 0.6f, 1.2f);
    }
    void TireStack(float x, float z, int n) { var s = Save(); To &= Lod.Near; _prop = true; for (int i = 0; i < n; i++) { Cyl(x, z, 0.08f + i * 0.24f, 0.3f + i * 0.24f, 0.36f, 0.36f, 10, Black, true, M(Tex.Plain, 0x3A3C3E)); } Load(s); }

    // ------------------------------------------------------------ car wash

    void CarWash()
    {
        int v = Var; float k = v % 2 == 0 ? 1 : -1; var s = DressUp(v); Base(Lawn, 0x86827A); Pave(-hw + 0.6f, -hd + 0.6f, hw - 0.6f, hd - 2f, M(Tex.Concrete, 0x8C8982), 0.07f); var lod = To; float tw = 5.8f, h = 4.4f;
        bool stalls = Tier == 1 && v >= 2;
        if (stalls)
        {
            // self-service: open bays under one roof
            int n = Math.Clamp((int)((W - 4f) / 5f), 3, 6); float len = n * 4.8f + 0.4f, dep = 7f, zc = -hd + 4f + dep / 2 + 4; Rigid(0, zc); Push(0, 0, zc); for (int i = 0; i <= n; i++) BoxC(-len / 2 + 0.2f + i * 4.8f, 0, 0, 0.36f, 3.6f, dep, s.Wall); Box(-len / 2 - 0.4f, 3.6f, -dep / 2 - 0.6f, len / 2 + 0.4f, 4.7f, dep / 2 + 0.6f, Fill(), Side.All, Roofing); Box(-len / 2 - 0.43f, 3.7f, -dep / 2 - 0.63f, len / 2 + 0.43f, 3.86f, dep / 2 + 0.63f, Fill(Hue.Accent).Lit(0.8f), Side.Ring); Push(0, 0, dep / 2 + 0.6f); BrandSign(0, 0, 5.1f, 6.8f, 1.7f, 0.1f); Pop();
            To = lod & Lod.Near; for (int i = 0; i < n; i++) { float x = -len / 2 + 2.6f + i * 4.8f; BoxC(x, 3.55f, 0, 2.6f, 0.05f, 0.3f, LampCold, Side.Bottom); BoxC(x + 2.1f, 1f, 1f, 0.3f, 1.1f, 0.6f, Fill(Hue.Accent), Side.All); Bar(new(x, 3.4f, 0), new(x + 1.6f, 3.2f, 1), 0.05f, 0.05f, Steel); } To = lod; Top = MathF.Max(Top, 6); Pop(); Warped(); if (v == 2) ShowCar(-len / 2 + 2.6f, zc + 0.6f, 180, R.Pick(CarCols));
            float vx = hw * 0.6f - 3.7f; VacuumRow(-vx, vx, hd - 9.2f, hw * 0.6f); Verge(2f, 7f, -hw * 0.6f, hw * 0.6f); StreetSign(0, hd - 1.1f, v % 2, 7f); return;
        }
        bool deep = v < 2; float tl = deep ? MathF.Min(D - 10.5f, 30f) : MathF.Min(W - 7f, 30f); Vector3 at = deep ? new(k * (hw - 1.6f - tw / 2), 0, -hd + 5.4f + tl / 2) : new(0, 0, -hd + 5.6f + tw / 2); if (deep) Warped(); else Rigid(at.X, at.Z); Push(at.X, 0, at.Z, deep ? 90 : 0); // tunnel along local x; exit at the road end. Along the side of the lot it follows that, like its lane
        var p = Rect(-tl / 2, -tw / 2, tl / 2, tw / 2); var glass = M(Tex.Panel, 0x8F9498).Facade(Tier == 1 ? Fac.WinShop : Fac.OfficeGlass, Trim.SpandrelGrey);
        Wall(new(-tl / 2, 0, tw / 2), new(tl / 2, 0, tw / 2), h, Tier == 1 ? s.Wall : glass, 2.8f); Wall(new(tl / 2, 0, -tw / 2), new(-tl / 2, 0, -tw / 2), h, s.Wall); for (int q = -1; q <= 1; q += 2) { Push(q * tl / 2, 0, 0, q * 90); Quad(new(-tw / 2, 3.2f, 0), new(tw / 2, 3.2f, 0), new(tw / 2, h, 0), new(-tw / 2, h, 0), s.Wall); foreach (float e in new[] { -1f, 1f }) Quad(new(e < 0 ? -tw / 2 : 1.9f, 0, 0), new(e < 0 ? -1.9f : tw / 2, 0, 0), new(e < 0 ? -1.9f : tw / 2, 3.2f, 0), new(e < 0 ? -tw / 2 : 1.9f, 3.2f, 0), s.Wall); Quad(new(-1.9f, 0.08f, -0.5f), new(1.9f, 0.08f, -0.5f), new(1.9f, 3.2f, -0.5f), new(-1.9f, 3.2f, -0.5f), M(Tex.Plain, 0x14202A)); To = lod & Lod.Near; for (int i = 0; i < 7; i++) Quad(new(-1.8f + i * 0.52f, 0.7f, -0.3f), new(-1.36f + i * 0.52f, 0.7f, -0.3f), new(-1.36f + i * 0.52f, 3.2f, -0.3f), new(-1.8f + i * 0.52f, 3.2f, -0.3f), i % 2 == 0 ? Fill() : Fill(Hue.Accent)); BrandSign(0, 0, 3.75f, 3f, 0.75f, 0.06f, false); To = lod; Pop(); }
        if (Tier == 1) { Vault(-tl / 2 - 0.4f, tl / 2 + 0.4f, -tw / 2 - 0.3f, tw / 2 + 0.3f, h, 1.5f, 10, Fill(Hue.Board, 0, Tex.SeamRoof), Fill(Hue.Accent)); }
        else { FlatRoof(p, h, 0.5f, RoofLight, s.Wall, s.Coping); RoofPlant(-tl / 2, -tw / 2, tl / 2, tw / 2, h, 3); if (Tier == 2) Box(-tl / 2 - 0.03f, h + 0.05f, -tw / 2 - 0.03f, tl / 2 + 0.03f, h + 0.4f, tw / 2 + 0.03f, Fill(Hue.Accent).Lit(0.6f), Side.Ring); }
        // tower at the exit with the name
        float te = deep ? -tl / 2 : k * tl / 2, th = Tier == 1 ? 8.6f : Tier == 2 ? 7.6f : 6.8f; Stop(te - 1.5f, 0, te + 1.5f, tw / 2 + 1.5f); Box(te - 1.5f, 0, tw / 2 - 0.3f, te + 1.5f, th, tw / 2 + 1.5f, Tier == 1 ? Fill(Hue.Accent) : s.Feature, Side.NoBottom); Push(te, 0, tw / 2 + 0.6f); foreach (float yaw in new[] { 0f, 90f, -90f, 180f }) { Push(0, 0, 0, yaw); float e = yaw is 0 or 180 ? 0.9f : 1.5f, z = yaw is 90 or -90 ? 1.5f : 0.9f; if (Tier == 3) BrandLetters(0, 0, th - 1.2f, 1.5f, z + 0.02f, s.Feature, Trim.Cream, Logo.LooseIcon); else BrandSign(0, 0, th - 1.3f, 1.7f, 1.7f, z + 0.06f, true, Logo.Icon); Pop(); } Pop(); Top = MathF.Max(Top, th);
        Push(0, 0, tw / 2); BrandSign(0, Tier == 1 ? 0 : te * -0.35f, h - 0.75f, 5.2f, 1.3f, 0.14f); Pop(); Pop(); Warped();
        // queue behind, vacuums, exit
        if (deep) { float lx = k * (hw - 1.6f - tw / 2); Pave(lx - 1.9f, -hd + 0.6f, lx + 1.9f, hd, M(Tex.Concrete, 0x9A978F), 0.078f); LaneArrow(lx, hd - 4, 0); float a = k > 0 ? -hw + 1.4f : -hw + tw + 10f, b = k > 0 ? hw - tw - 10f : hw - 1.4f; LaneArrow(k * (hw - tw - 6.2f), 2, 180); if (b - a > 7) { float gx = k * (hw - tw - 6.2f); VacuumRow(a, b, -hd + 8f, gx); if (D > 37) VacuumRow(a, b, hd - 12.5f, gx); } Verge(2f, 6f, k > 0 ? new[] { hw - tw - 6.2f, lx } : new[] { lx, -hw + tw + 6.2f }); StreetSign(-k * hw * 0.55f, hd - 1.1f, Tier == 1 ? v : Tier == 2 ? 2 : 3, Tier == 1 ? 7.2f : 4.8f); }
        else { Pave(-hw + 1, -hd + 6.6f, hw - 1, -hd + 10.4f, M(Tex.Concrete, 0x9A978F), 0.077f); VacuumRow(-hw + 8f, hw - 8f, hd - 9.4f, k * (hw - 3.6f)); LaneArrow(-k * (hw - 3f), 0, 180); LaneArrow(k * (hw - 3f), 2, 0); Verge(2f, 5.6f, -hw + 3.6f, hw - 3.6f); StreetSign(0, hd - 1.1f, Tier == 1 ? v % 2 : Tier == 2 ? 2 : 3, Tier == 1 ? 7.2f : 4.8f); }
        for (int i = 0; i < 2; i++) Tree(-k * (hw - 0.9f), -hd + 3 + i * D * 0.4f, 4, 7);
    }

    /// <summary>Vacuum places under a light arched frame. Cars nose to the road and come in behind the row, from the gate at gx.</summary>
    void VacuumRow(float x0, float x1, float z0, float gx)
    {
        int n = Math.Max(1, (int)((x1 - x0) / 3.6f)); float w = (x1 - x0) / n; Warped(); Bays(x0, z0, x1, z0 + 5, false, 1, 3.6f); Route((gx, hd), (gx, z0 - 2.8f), (gx > x1 ? x0 + 1.8f : x1 - 1.8f, z0 - 2.8f)); var lod = To; To = lod & Lod.Near; bool keep = _prop; _prop = true;
        for (int i = 0; i <= n; i++) { float x = x0 + i * w; BoxC(x, 0, z0 + 5.3f, 0.16f, 3.3f, 0.16f, Fill(Hue.Accent), Side.Ring); BoxC(x, 0.06f, z0 + 5.05f, 0.5f, 1.1f, 0.5f, Fill()); Cyl(x, z0 + 5.05f, 1.1f, 1.5f, 0.22f, 0.12f, 8, Steel); Bar(new(x, 3.2f, z0 + 5.3f), new(x, 3.7f, z0 + 1.2f), 0.12f, 0.14f, Fill(Hue.Accent), true); }
        To = lod; Quad(new(x0 - 0.2f, 3.4f, z0 + 5.5f), new(x1 + 0.2f, 3.4f, z0 + 5.5f), new(x1 + 0.2f, 3.85f, z0 + 1.1f), new(x0 - 0.2f, 3.85f, z0 + 1.1f), Tier == 3 ? M(Tex.Plank, 0x8A6444) : Fill(Hue.Board, 0, Tex.SeamRoof)); Quad(new(x1 + 0.2f, 3.36f, z0 + 5.5f), new(x0 - 0.2f, 3.36f, z0 + 5.5f), new(x0 - 0.2f, 3.8f, z0 + 1.1f), new(x1 + 0.2f, 3.8f, z0 + 1.1f), White, 0.8f, 0.8f); _prop = keep;
    }

    /// <summary>Barrel roof with its ridge along x. Ends are closed walls.</summary>
    void Vault(float x0, float x1, float z0, float z1, float y, float rise, int seg, Mat roof, Mat end)
    {
        float cz = (z0 + z1) / 2, r = (z1 - z0) / 2; Span<Vector3> a = stackalloc Vector3[seg + 1], b = stackalloc Vector3[seg + 1]; Vector3 P(float x, int i) { float t = MathF.PI * i / seg; return new(x, y + MathF.Sin(t) * rise, cz + MathF.Cos(t) * r); }
        for (int i = 0; i < seg; i++) Quad(P(x0, i), P(x1, i), P(x1, i + 1), P(x0, i + 1), roof); for (int i = 0; i <= seg; i++) { a[i] = P(x1, seg - i); b[i] = P(x0, i); } Poly(a, end); Poly(b, end); Top = MathF.Max(Top, X.Origin.Y + y + rise);
    }

    // ------------------------------------------------------------ car dealer

    void CarDealer()
    {
        int v = Var; float k = v % 2 == 0 ? 1 : -1; var s = DressUp(v + 1); Base(Lawn, 0x86827A); var lod = To; Pave(-hw + 0.6f, -hd + 0.6f, hw - 0.6f, hd - 2.4f, Tier == 3 ? M(Tex.Concrete, 0x9A978F) : Tarmac, 0.07f);
        float bw = Tier == 1 ? MathF.Min(W * 0.36f, 17f) : MathF.Min(W * 0.46f, 30f), bd = Tier == 1 ? 9f : Math.Clamp(D * 0.36f, 13f, 18f), h = Tier == 1 ? 4f : 6.2f, zB = -hd + 2.4f, zF = zB + bd, cx = v < 2 ? -k * (hw - bw / 2 - 2f) : 0, x0 = cx - bw / 2, x1 = cx + bw / 2; Rigid(cx, (zB + zF) / 2);
        if (Tier == 1)
        {
            Shell(x0, zB, x1, zF, h, 0.6f, s); Push(OnWall(new(x0, 0, zF), new(x1, 0, zF))); ShopGlass(0.5f, bw - 0.5f, 3f, 3, s.Base); Box(-0.3f, 3.2f, 0, bw + 0.3f, h + 1.7f, 0.3f, Fill(), Side.All & ~Side.Back); BrandSign(0, bw / 2, h + 0.45f, MathF.Min(bw - 1, 9f), 2.1f, 0.32f, false); Posters(1, bw - 2, 1.4f); Pop(); Top = MathF.Max(Top, h + 1.7f);
        }
        else
        {
            // glass hall with a strong roof edge; workshop wing with doors on the free side
            var gl = M(Tex.Panel, 0x9BA3A6); var fp = v % 2 == 1 && Tier == 3 ? Rounded(x0, zB + 4, x1, zF, 4f, 4) : Rect(x0, zB + 4, x1, zF); Walls(fp, 0, h, gl.Facade(Fac.Lobby, Trim.DarkGrey), 3.4f, 1); Box(x0, 0, zB, x1, h, zB + 4.02f, s.Wall, Side.Ring | Side.Top, RoofLight); var o = Grow(fp, Tier == 3 ? 1.9f : 0.5f); Cap(o, h + 0.9f, RoofLight); To = lod; Band(fp, h, h + 0.9f, Tier == 3 ? 1.9f : 0.5f, Tier == 3 ? M(Tex.Plain, 0xD6D5D0) : s.Wall.Unpainted(), 0, true); RoofPlant(x0, zB, x1, zF, h + 0.9f, 4); Top = MathF.Max(Top, h + 0.9f);
            Push(OnWall(new(x0, 0, zF), new(x1, 0, zF))); if (Tier == 2) { Portal(bw * 0.5f, 8.4f, h + 2.4f, 1f, Fill(), s.Coping, 7.6f, Trim.White, false, 3.6f); BrandSign(0, bw * 0.14f, h + 0.42f, MathF.Min(3f, bw * 0.24f), 0.7f, 0.56f, false); }
            else { Box(bw / 2 - 3.9f, h - 0.15f, 1.6f, bw / 2 + 3.9f, h + 1.85f, 2.05f, M(Tex.Plain, 0x2C2F31), Side.All); BrandLetters(0, bw / 2, h + 0.85f, 7.2f, 2.07f, M(Tex.Plain, 0x2C2F31), Trim.Cream); To = lod & Lod.Near; Box(bw / 2 - 2f, 0, 0, bw / 2 + 2f, 3.4f, 0.25f, M(Tex.Plain, 0x2C2F31), Side.NoBottom); Push(0, 0, 0.25f); Door(bw / 2, 0.08f, 3f, 2.8f, 0, DarkSteel, false, true); Pop(); To = lod; }
            Pop(); float sx = v < 2 ? cx + k * (bw / 2 + 7f) : k * (bw / 2 + 6f); if (MathF.Abs(sx) + 7f < hw) { Rigid(sx, zB + 5f); var w2 = Rect(sx - 7f, zB, sx + 7f, zB + 10f); Walls(w2, 0, 4.6f, s.Wall); FlatRoof(w2, 4.6f, 0.5f, RoofLight, s.Wall, s.Coping); RoofPlant(sx - 7, zB, sx + 7, zB + 10, 4.6f, 2); Push(sx, 0, zB + 10f); for (int i = 0; i < 3; i++) if (Tier == 3) Pane(-6.4f + i * 4.4f, 0.1f, -2.4f + i * 4.4f, 3.4f, 0.04f, Fac.WinDark, Trim.DarkGrey, 1, 4); else RollDoor(-6.4f + i * 4.4f, -2.4f + i * 4.4f, 0.08f, 3.4f, 0xB4B9BB); Pop(); }
        }
        Warped(); Pave(x0 - 1.5f, zF, x1 + 1.5f, zF + 2.6f, Slabs, 0.1f); Glow(0.3f, 0.9f);
        // display rows
        float gx = v < 2 ? k * (hw * 0.3f) : k * hw * 0.62f, z1 = hd - 2.6f; void RowOf(float a, float b, float z, int dir) { if (b - a > 3) Bays(a, z, b, z + 5, false, dir, 2.75f, true, Tier == 3 ? M(Tex.Concrete, 0x9A978F) : null); } float ramp = hw * 0.84f, l0 = -hw + 1.4f, r1 = hw - 1.4f; // rows leave room for the two cars on show
        void Aisle(float za, bool left, bool right) { if (left) Route((gx, hd), (gx, za), (l0 + 1.4f, za)); if (right) Route((gx, hd), (gx, za), (r1 - 1.4f, za)); }
        RowOf(MathF.Abs(-ramp - gx) < 6 ? l0 : -ramp + 2.4f, gx - 3.6f, z1 - 5, 1); RowOf(gx + 3.6f, MathF.Abs(ramp - gx) < 6 ? r1 : ramp - 2.4f, z1 - 5, 1); Aisle(z1 - 8.2f, true, true); float z2 = z1 - 16.4f; bool second = z2 > zF + 2.8f, third = z2 - 5 > zF + 9.4f; if (second) { RowOf(l0, gx - 3.6f, z2, -1); RowOf(gx + 3.6f, r1, z2, -1); }
        if (third) { RowOf(-hw + 8f, gx - 3.6f, z2 - 5, 1); RowOf(gx + 3.6f, hw - 8f, z2 - 5, 1); Aisle(z2 - 6.8f, true, true); }
        if (v < 2 && Tier == 1 && zB + 9.6f < z2 - (third ? 5 : 0)) { float a = k > 0 ? x1 + 2.5f : l0, b = k > 0 ? r1 : x0 - 2.5f; RowOf(a, b, zB, -1); Aisle(zB + 8f, k < 0, k > 0); Route((gx, hd), (gx, zB + 8f), (k > 0 ? a + 1.4f : b - 1.4f, zB + 8f)); }
        // cars on show: at the door, on ramps by the road
        if (z2 > zF + 6.4f) { ShowCar(x0 + 2.4f, zF + 3.4f, 25, 0xA82E24); ShowCar(x1 - 2.4f, zF + 3.4f, -25, 0xE4E4E0, 0, true); } foreach (float q in new[] { -0.84f, 0.84f }) { float x = q * hw; if (MathF.Abs(x - gx) < 6) continue; Rigid(x, hd - 1.9f); if (Tier == 3) { Disc(x, hd - 3f, 0.13f, 2.9f, 18, M(Tex.Ashlar, 0xB9B4A8)); Warped(); ShowCar(x, hd - 3f, 40 * MathF.Sign(q), 0x2A2D30, 0.08f); } else { BoxC(x, 0, hd - 3.6f, 2.4f, 0.9f, 4.6f, Tier == 1 ? Fill(Hue.Accent) : Conc); Warped(); ShowCar(x, hd - 3.6f, 0, R.Pick<uint>(0xA82E24, 0xD9A82E, 0x2C5C94), 0.86f, q > 0); } }
        Verge(2.4f, 7f, gx); for (float x = -hw + 8; x < hw - 5; x += 15) if (MathF.Abs(x - gx) > 4.4f) LampPost(x, z1 + 0.15f, 7.5f, true, 0x5A5F62); StreetSign(gx + (gx > 0 ? -6f : 6f), hd - 1.2f, Tier == 1 ? 0 : Tier == 2 ? 1 : 3, Tier == 1 ? 8.4f : Tier == 2 ? 8f : 5.4f);
        if (Tier == 1) { for (float x = -hw + 8; x < hw - 16; x += 15) Pennants(new(x, 7f, z1 + 0.15f), new(x + 15, 7f, z1 + 0.15f), 1.1f); Pennants(new(-hw + 8, 7f, z1 + 0.15f), new(x0, h + 1.5f, zF), 1.2f); Pennants(new(hw - 9, 7f, z1 + 0.15f), new(x1, h + 1.5f, zF), 1.2f); } else for (int i = 0; i < 3; i++) Flagpole(gx + (gx > 0 ? -9f : 9f) + i * 1.6f, hd - 1f, 8f, i == 1 ? 0xE4E4E0u : 0x2C4A70u);
    }
}