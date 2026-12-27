using System;
using Godot;

namespace CityGame;

// The sizes between a block and a skyscraper, and public services on small city lots.
sealed partial class Lot
{
    /// <summary>Base of a tall building from lot line to lot line: shops on both sides of a lobby. Returns the height of its roof.</summary>
    float Podium(in Front foot, float zB, float zF, float gh, float fh, int pf)
    {
        float xl = -hw + W * 0.34f, xr = -hw + W * 0.66f; int k0 = Storefronts(foot, -hw, xl, zB, zF, gh, false, 0); LobbyBase(foot, xl, xr, zB, zF, gh, 0); Storefronts(foot, xr, hw, zB, zF, gh, false, k0);
        if (pf > 0) Slice(foot, -hw, hw, zB, zF, gh, fh, pf, new Cut { Left = true, Right = true, Roof = -1 }); Gateway(foot, zB, zF, gh, fh, Math.Max(1, pf)); return gh + pf * fh;
    }

    // ------------------------------------------------------------ apartments of 13 to 33 floors

    void ApartmentMid()
    {
        int floors = BuildingFactory.Floors(S.Look, S.Stage) + StepUp[Var % 7], v = Var; const float fh = 3.05f, gh = 4.6f; float zF = hd - 1.4f, zB = MathF.Max(-hd + MathF.Max(6.3f, D * 0.2f), zF - 25f); Base(Slabs, 0x86827A); MakeLane(zB, 1); var lod = To;
        var foot = PickFront(v switch { 0 => Idiom.Panel, 1 => Idiom.Tenement, 2 => Idiom.Frame, 3 => Idiom.Stucco, 4 => Idiom.Chicago, _ => Idiom.Loft }); float py = Podium(foot, zB, zF, gh, 3.3f, 1); Forecourt(zF, Slabs, 0.7f);
        // wider and flatter than a tower
        float tw = MathF.Min(W - 3.6f, 38f), td = MathF.Min(zF - zB - 3.4f, 18f), z1 = zF - 2f, z0 = z1 - td, x0 = -tw / 2, x1 = tw / 2; int fl = Math.Max(6, floors - 2), step = Math.Max(2, fl / 5); var cut = new Cut { Round = true, NoSills = true, Rear = true, Roof = -1 }; Mat slab = M(Tex.Plain, 0xB9B6AD), glass = M(Tex.Plain, 0x8FA9A8);
        switch (v)
        {
            case 0: // two slabs, the lower one towards the street
                {
                    var f = PickFront(Idiom.Panel); var g = PickFront(Idiom.Frame); float xm = x0 + tw * 0.55f; int n = Math.Max(1, (int)MathF.Round((x1 - xm) / g.Bay)); Slice(f, x0, xm, z0, z1 - 1.5f, py, fh, fl, cut with { Right = true, Extra = Extra.Balconies, Roof = 1 }); LiftHouse((x0 + xm) / 2, py + fl * fh, (z0 + z1) / 2 - 2, 6f, 3.4f, 4f, f.Wall);
                    Slice(g, xm, x1, z0 + 1.5f, z1, py, fh, fl - step, cut with { Left = true, Extra = Extra.Loggia, Notch = n / 2, NotchN = 1, NotchD = 1.6f, Roof = 2 }); break;
                }
            case 1: // brick with one long step back near the top
                {
                    var f = PickFront(Idiom.Deco); f.Wall = M(Tex.Brick, R.Pick(PaleBricks), true); f.Crown = f.Wall; int a = fl - step, n = Math.Max(1, (int)MathF.Round(tw / f.Bay)); Slice(f, x0, x1, z0, z1, py, fh, a, cut with { Extra = Extra.Loggia, Notch = n / 2, NotchN = 1, NotchD = 1.7f }); float y = py + a * fh; Slice(f, x0 + 3f, x1 - 3f, z0 + 1.4f, z1 - 2.6f, y, fh, step, cut with { Rear = false });
                    TowerCrown(x0 + 3f, x1 - 3f, z0 + 1.4f, z1 - 2.6f, y + step * fh, fl > 20 ? 2 : 0, f); RoofGarden(0, y, z1 - 1.3f, MathF.Min(tw - 8, 8f), 1.9f); break;
                }
            case 2: // concrete frame with deep loggias and a stair tower at the side
                {
                    var f = PickFront(Idiom.Frame); float cw = 3.6f; bool left = _lane >= 0; float a = left ? x0 + cw : x0, b = left ? x1 : x1 - cw; int n = Math.Max(2, (int)MathF.Round((b - a) / f.Bay)); Slice(f, a, b, z0, z1, py, fh, fl, cut with { Left = left, Right = !left, Extra = Extra.Loggia, Notch = n / 3, NotchN = Math.Max(1, n / 3), NotchD = 1.7f, Roof = 3 });
                    var spine = M(Tex.Ashlar, 0x8E8678); var p = Rect(left ? x0 : b - 0.02f, z0 + 2f, left ? a + 0.02f : x1, z1 - 3f); float yt = py + fl * fh + 3.8f; Walls(p, py, yt, spine.Facade(Fac.Stairwell, Trim.DarkGrey), cw + 0.5f, fl + 1); FlatRoof(p, yt, 0.4f, Roofing, spine, Conc); break;
                }
            case 3: // stucco with corner balconies
                {
                    var f = PickFront(Idiom.Stucco); var fac = f.Wall.Facade(Fac.TowerPunched, Trim.Stone); var fp = Chamfer(x0, z0, x1, z1, 3f); float y = py + fl * fh; Walls(fp, py, y, fac, 3.2f, fl); FlatRoof(fp, y, 1.1f, RoofGravel, f.Wall, f.Trim); To = lod & Lod.Near; for (int k = 4; k < fl; k += 5) Band(fp, py + k * fh - 0.14f, py + k * fh + 0.12f, 0.1f, f.Trim); To = lod;
                    for (int e = 0; e < 8; e++) { float len = (fp[(e + 1) % 8] - fp[e]).Length(); if (len < 8) continue; int nb = len > 18 ? 2 : 1; Push(OnWall(V3(fp[e]), V3(fp[(e + 1) % 8]))); for (int b = 0; b < nb; b++) BalconyStack((b + 0.5f) * len / nb, MathF.Min(len / nb * 0.7f, 6f), 1.5f, py + 0.05f, fh, fl, slab, f.Trim, false, f.Trim); Pop(); } LiftHouse(0, y, (z0 + z1) / 2, 7f, 3.6f, 4.4f, f.Wall); RoofGarden(-tw * 0.28f, y, (z0 + z1) / 2, 6f, 4f); break;
                }
            case 4: // a tower at one end of a lower wing
                {
                    var f = PickFront(Idiom.Chicago); var g = f; g.Wall = f.Wall.Mul(0.88f); bool left = _lane >= 0; float xm = left ? x0 + tw * 0.46f : x1 - tw * 0.46f; int lo = Math.Max(5, fl * 3 / 5); Slice(f, left ? x0 : xm, left ? xm : x1, z0, z1, py, fh, fl, cut with { Right = left, Left = !left, Extra = Extra.Bays }); Slice(g, left ? xm : x0, left ? x1 : xm, z0 + 1f, z1 - 1f, py, fh, lo, cut with { Left = left, Right = !left, Extra = Extra.Balconies, Roof = 1 });
                    TowerCrown(left ? x0 : xm, left ? xm : x1, z0, z1, py + fl * fh, 2, f); RoofGarden(left ? (xm + x1) / 2 : (x0 + xm) / 2, py + lo * fh, z1 - 4f, 6f, 3.4f); break;
                }
            default: // glass in three steps
                {
                    var f = PickFront(Idiom.Panel); f.Wall = M(Tex.Panel, R.Pick<uint>(0x83898A, 0xA8A193, 0x66716E)); f.Crown = f.Wall; float a = x0 + tw / 3, b = x1 - tw / 3; Slice(f, x0, a, z0 + 1f, z1 - 1.4f, py, fh, fl - step, cut with { Right = true, Extra = Extra.Balconies, Roof = 2 }); Slice(f, a, b, z0, z1, py, fh, fl, cut with { Left = true, Right = true, Extra = Extra.Boxes, Top = Topper.Attic }); Slice(f, b, x1, z0 + 1f, z1 - 1.4f, py, fh, fl - 2 * step, cut with { Left = true, Extra = Extra.Balconies, Roof = 1 }); break;
                }
        }
        if (W > 24) RoofGarden(hw * 0.55f, py, zF - 1.05f, 5.4f, 1.6f); RearCourt(zB, 1);
    }

    // ------------------------------------------------------------ shops with 9 to 26 floors above

    void MixedTall()
    {
        int floors = BuildingFactory.Floors(S.Look, S.Stage) + StepUp[(Var + 1) % 7], v = Var, up = floors - 1, low = Math.Min(up - 2, 4 + v % 3); const float gh = 4.7f, fh = 3.15f; float zF = hd - 0.8f, zB = MathF.Max(-hd + 1.5f, zF - Math.Clamp(D * 0.6f, 14f, 21f)); Base(Slabs, 0x86827A); MakeLane(zB, 1); Forecourt(zF, Slabs, 0.85f);
        var f = PickFront(v switch { 0 => Idiom.Chicago, 1 => Idiom.Panel, 2 => Idiom.Deco, 3 => Idiom.Frame, 4 => Idiom.Loft, _ => Idiom.Stucco }); var g = PickFront(v switch { 0 => Idiom.Panel, 1 => Idiom.Frame, 2 => Idiom.Deco, 3 => Idiom.Panel, 4 => Idiom.Frame, _ => Idiom.Panel }); Storefronts(f, -hw, hw, zB, zF, gh, true, v);
        // the street wall, then a slimmer part standing back on it
        int n = Math.Max(1, (int)MathF.Round(W / f.Bay)); var c = new Cut { Left = true, Right = true, Low = 1, Well = 1.4f, Extra = v is 1 or 3 ? Extra.Loggia : v == 5 ? Extra.Rails : v == 0 ? Extra.Bays : Extra.None, Roof = -1, Rear = true }; if (c.Extra == Extra.Loggia) { c.Notch = n / 2; c.NotchN = 1; c.NotchD = 1.5f; } Slice(f, -hw, hw, zB, zF, gh, fh, low, c); if (c.NotchN > 0) { float b = W / n; Flat(-hw + c.Notch * b, zF - c.NotchD, -hw + (c.Notch + 1) * b, zF, gh + 0.03f, Slabs); } Gateway(f, zB, zF, gh, fh, low);
        float y = gh + low * fh, sx = Math.Clamp(W * 0.1f, 1.8f, 4.5f), x0 = -hw + sx, x1 = hw - sx, w = x1 - x0, z1 = zF - 2.8f, z0 = MathF.Max(zB + 1f, z1 - 16f); int k = up - low, drop = Math.Max(1, k / 3); var t = new Cut { Round = true, NoSills = k > 8, Rear = true, Roof = 1 };
        switch (v % 3)
        {
            case 0: Slice(g, x0, x1, z0, z1, y, fh, k, t with { Extra = Extra.Balconies, Top = Topper.Attic }); break;
            case 1: { float xm = x0 + w * 0.55f; Slice(g, x0, xm, z0, z1, y, fh, k, t with { Right = true, Extra = Extra.Boxes, Roof = 2 }); var h = g; h.Wall = g.Wall.Mul(0.86f); Slice(h, xm, x1, z0 + 1.2f, z1 - 1.2f, y, fh, Math.Max(1, k - drop), t with { Left = true, Extra = Extra.Balconies, Roof = 3 }); break; }
            default: { float i = MathF.Min(2.4f, w * 0.12f); Slice(g, x0, x1, z0, z1, y, fh, Math.Max(1, k - drop), t with { Extra = Extra.Rails, Roof = -1 }); float y2 = y + Math.Max(1, k - drop) * fh; if (k > drop) Slice(g, x0 + i, x1 - i, z0 + i * 0.6f, z1 - i, y2, fh, drop, t with { Roof = -1 }); if (k > 9) TowerCrown(x0 + i, x1 - i, z0 + i * 0.6f, z1 - i, y2 + drop * fh, 2, g); else LiftHouse(0, y2 + (k > drop ? drop : 0) * fh, (z0 + z1) / 2, 5f, 3f, 3.6f, g.Wall); break; }
        }
        RoofGarden(0, y, zF - 1.4f, MathF.Min(W - 6, 9f), 2.1f); RearCourt(zB, 1); if (W > 14) Bollards(-hw + 1, hw - 1, hd - 0.2f, 3.5f);
    }

    // ------------------------------------------------------------ offices of 8 to 14 floors that fill the street front

    void OfficeBlock()
    {
        int floors = BuildingFactory.Floors(S.Look, S.Stage) + StepUp[(Var + 2) % 7], v = Var; const float gh = 5f, fh = 3.75f; float zF = hd - 1.8f, zB = MathF.Max(-hd + 1.5f, zF - Math.Clamp(D * 0.6f, 15f, 24f)); Base(Slabs, 0x86827A); MakeLane(zB, 1);
        var f = OfficeFront(v switch { 0 => 1, 1 => 4, 2 => 7, 3 => 0, 4 => 6, _ => 3 }); int up = floors - 1, back = Math.Clamp(up / 4, 1, 3), body = up - back; float ex = v % 2 == 0 ? -W * 0.2f : W * 0.2f;
        if (v is 0 or 3) { float xm = -hw + W * 0.6f; Storefronts(f, -hw, xm, zB, zF, gh, false, 1); LobbyBase(f, xm, hw, zB, zF, gh, ex = (xm + hw) / 2); } else LobbyBase(f, -hw, hw, zB, zF, gh, ex);
        int n = Math.Max(3, (int)MathF.Round(W / f.Bay)); var c = new Cut { Left = true, Right = true, NoSills = body > 9, Well = f.Id == Idiom.Panel ? 0 : 1.6f, Roof = -1 }; if (v is 1 or 4) { c.Notch = n / 2 - (v == 4 ? n / 4 : 0); c.NotchN = Math.Max(1, n / 6); c.NotchD = 2.2f; }
        Slice(f, -hw, hw, zB, zF, gh, fh, body, c); if (c.NotchN == 0) GlassFins(f, -hw, hw, zB, zF, gh, gh + body * fh, false); else { float b = W / n; Flat(-hw + c.Notch * b, zF - c.NotchD, -hw + (c.Notch + c.NotchN) * b, zF, gh + 0.03f, Slabs); } Gateway(f, zB, zF, gh, fh, body);
        // the top floors stand back behind a terrace
        float y = gh + body * fh, i = Math.Clamp(W * 0.07f, 1.4f, 3f); var g = v % 2 == 0 ? OfficeFront(2) : f; float a0 = -hw + i, a1 = hw - i, z1 = zF - 2.8f, z0 = zB + 1.4f; Slice(g, a0, a1, z0, z1, y, fh, back, new Cut { Round = true, NoSills = true, Roof = 2 }); PlantRoom(-3.4f, z0 + 2, 3.4f, z0 + 5.4f, y + back * fh); RoofGarden(-ex * 0.8f, y, zF - 1.45f, MathF.Min(W * 0.35f, 8f), 2.1f);
        SkySign(new(a0, 0, z1), new(a1, 0, z1), y + back * fh - 0.5f, 6f, 0.5f); Push(0, 0, zF); BrandSign(0, Math.Clamp(ex - 3.7f, -hw + 1.2f, hw - 1.2f), 3.6f, 1.1f, 1.1f, 0.2f, true, Logo.Icon); Pop(); Plaza(zF, ex, v % 2 == 0 ? 0x9C978Cu : 0x8E8A82u); BikeRack(Math.Clamp(ex - 7.5f, -hw + 2, hw - 2), hd - 0.8f, 0, 4); RearCourt(zB, 1);
    }

    // ------------------------------------------------------------ offices of 21 to 42 floors

    void OfficeHigh()
    {
        int floors = BuildingFactory.Floors(S.Look, S.Stage) + StepUp[(Var + 4) % 7] * 2, v = Var; const float gh = 5.6f, fh = 3.8f; float zF = hd - 1.8f, zB = MathF.Max(-hd + 6f, zF - 32f); Base(M(Tex.Ashlar, 0x969186), 0x86827A); MakeLane(zB, 1); var lod = To; Mat steel = M(Tex.Plain, 0x9A9FA2), panel = M(Tex.Panel, 0x8F9498);
        var foot = OfficeFront(v switch { 0 => 7, 1 => 3, 2 => 4, 3 => 1, 4 => 7, _ => 4 }); LobbyBase(foot, -hw, hw, zB, zF, gh, 0); Slice(foot, -hw, hw, zB, zF, gh, fh, 1, new Cut { Left = true, Right = true, Roof = -1 }); Gateway(foot, zB, zF, gh, fh, 1); float py = gh + fh;
        float tw = MathF.Min(W - 4.6f, 34f), td = MathF.Min(zF - zB - 4.4f, 27f), z1 = zF - 3f, z0 = z1 - td, x0 = -tw / 2, x1 = tw / 2, cz = (z0 + z1) / 2; int fl = floors - 2; float H = py + fl * fh;
        switch (v)
        {
            case 0: // clear glass with cut corners
                {
                    var t = R.Pick(Trim.SpandrelBlue, Trim.SpandrelGreen, Trim.SpandrelGrey); var p = Chamfer(x0, z0, x1, z1, 3.4f); Walls(p, py, H, panel.Facade(Fac.OfficeCurtain, t), 3f, fl); Fins(p, py, H + 1.4f, 3f, 0.3f, 0.12f, steel); Belt(p, py + fl / 2 * fh, fh * 0.85f); FlatRoof(p, H, 1.4f, RoofLight, panel, steel); TowerCrown(x0, x1, z0, z1, H, 0, OfficeFront(2)); Crest(x0 + 3, x1 - 3, z0, z1, H - 0.4f, 10f); break;
                }
            case 1: // stone piers, two steps
                {
                    var f = OfficeFront(3); f.Wall = M(Tex.Ashlar, R.Pick<uint>(0xB1A897, 0xA79D8B, 0x9B9180)); f.Crown = f.Wall; int a = (int)(fl * 0.55f), b = (int)(fl * 0.28f); int[] part = { a, b, fl - a - b }; float[] inn = { 0, 2.8f, 5.4f }; float y = py, c = 0;
                    for (int i = 0; i < 3; i++) { c = MathF.Min(inn[i], MathF.Min(tw, td) / 2 - 4.5f); var p = Rect(x0 + c, z0 + c, x1 - c, z1 - c); float y1 = y + part[i] * fh; Walls(p, y, y1, f.Wall.Facade(Fac.OfficePiers, Trim.SpandrelBronze), 3f, part[i]); Fins(p, y, y1 + 1.4f, 3f, 0.38f, 1.05f, f.Wall); FlatRoof(p, y1, 1f, RoofGravel, f.Wall, f.Trim); y = y1; } TowerCrown(x0 + c, x1 - c, z0 + c, z1 - c, y, 2, f); break;
                }
            case 2: // glass and a deep grid side by side
                {
                    float xm = tw * 0.06f; int f2 = (int)(fl * 0.72f); float H2 = py + f2 * fh; var ash = M(Tex.Ashlar, 0xA9A396); var a = Rect(x0, z0 + 1.5f, xm, z1 - 1.8f); var b = Rect(xm - 0.01f, z0, x1, z1); Walls(a, py, H, panel.Facade(Fac.OfficeGlass, Trim.SpandrelGrey), 3f, fl); Walls(b, py, H2, ash.Facade(Fac.OfficeGrid, Trim.DarkGrey), 3f, f2); Fins(a, py, H + 1f, 3f, 0.16f, 0.08f, steel); Fins(b, py, H2 + 1f, 3f, 0.36f, 0.5f, ash); FlatRoof(a, H, 1.4f, RoofLight, panel, steel); FlatRoof(b, H2, 1.1f, RoofLight, ash, Conc); TowerCrown(x0, xm, z0 + 1.5f, z1 - 1.8f, H, 1, OfficeFront(2)); RoofGarden((xm + x1) / 2, H2, z1 - 4f, MathF.Min(x1 - xm - 3, 8), 4f); PlantRoom(xm + 3, z0 + 3, x1 - 3, z0 + 8, H2); break;
                }
            case 3: // rounded bands
                {
                    var white = M(Tex.Panel, R.Pick<uint>(0xB4B6B2, 0xA39C8C)); var p = Rounded(x0, z0, x1, z1, 5f, 4); Walls(p, py, H, white.Facade(Fac.OfficeRibbon, Trim.DarkGrey), 3f, fl); To = lod & Lod.Near; for (int k = 0; k < fl; k++) Band(p, py + k * fh - 0.3f, py + k * fh + 0.7f, 0.22f, white); To = lod; FlatRoof(p, H, 1.5f, RoofLight, white, steel); TowerCrown(x0 + 3, x1 - 3, z0 + 3, z1 - 3, H, 1, OfficeFront(7)); Crest(x0 + 5, x1 - 5, z0, z1, H - 0.5f, 9f); break;
                }
            case 4: // slim upper half on a wider lower one
                {
                    var f = OfficeFront(6); int a = fl / 2; var full = new Cut { Round = true, NoSills = true, Roof = -1 }; Slice(f, x0, x1, z0, z1, py, fh, a, full); GlassFins(f, x0, x1, z0, z1, py, py + a * fh, true); float y = py + a * fh, i = MathF.Min(4f, tw * 0.13f); Belt(Rect(x0 + i, z0 + i * 0.7f, x1 - i, z1 - i), y, fh * 0.9f); Slice(f, x0 + i, x1 - i, z0 + i * 0.7f, z1 - i, y, fh, fl - a, full); GlassFins(f, x0 + i, x1 - i, z0 + i * 0.7f, z1 - i, y, H, true); TowerCrown(x0 + i, x1 - i, z0 + i * 0.7f, z1 - i, H, 3, f); RoofGarden(0, y, z1 - i / 2, 8f, 2.4f); break;
                }
            default: // dark glass against a stone spine
                {
                    float cw = MathF.Min(5.5f, tw * 0.2f); var f = OfficeFront(5); var p = Rect(x0 + cw, z0, x1, z1); Walls(p, py, H, f.Wall.Facade(Fac.OfficeDark, Trim.SpandrelBronze), 3f, fl); Fins(p, py, H + 0.8f, 3f, 0.22f, 0.16f, M(Tex.Plain, 0x54432F)); for (int k = 1; k <= 2; k++) Belt(p, py + fl * k / 3 * fh, fh * 0.85f); FlatRoof(p, H, 1.1f, RoofLight, f.Wall, steel); var core = M(Tex.Ashlar, 0x9A8C78); var q = Rect(x0, z0 + 3, x0 + cw + 0.02f, z1 - 3); Walls(q, py, H + 7f, core.Facade(Fac.Stairwell, Trim.DarkGrey), 5f, fl + 2); FlatRoof(q, H + 7f, 0.5f, Roofing, core, Conc); PlantRoom(x0 + cw + 3, cz - 4, x1 - 3, cz + 3, H); Crest(x0 + cw, x1, z0, z1, H - 0.6f, 10f); Mast(x0 + cw / 2, H + 7f, cz, 9f); break;
                }
        }
        if (W > 28) RoofGarden(-hw + 5, py, zF - 1.5f, 7f, 2.2f); Plaza(zF, 0, 0x9C978C); Bollards(-hw + 1.5f, hw - 1.5f, hd - 0.25f, 2.6f); RearCourt(zB, 1);
    }

    // ------------------------------------------------------------ services on small lots

    /// <summary>Everything a small public lot has in common: paving to the street, trees, a bench, bikes and a flag.</summary>
    void CityFront(float zF, float ex, int flags)
    {
        Pave(-hw, zF, hw, hd, Slabs, 0.078f); float z = (zF + hd) / 2; for (int k = -1; k <= 1; k += 2) { float x = k * (hw - 2.2f); if (MathF.Abs(x - ex) > 4) { PavedTree(x, z, 5, 8); Planter(x - k * 3.4f, z, 2.6f, 0.9f); } } Bench(Math.Clamp(ex + 5f, -hw + 2, hw - 2), hd - 0.9f, 180); BikeRack(Math.Clamp(ex - 5f, -hw + 2, hw - 2), hd - 0.9f, 0, 5); LampPost(Math.Clamp(ex + 3.2f, -hw + 1, hw - 1), hd - 0.6f, 4.2f, false, 0x4B5054); if (flags > 0) Flags(Math.Clamp(ex > 0 ? ex - 12.5f : ex + 9.5f, -hw + 1, hw - 1), hd - 1f, flags);
    }
    /// <summary>A yard or court on a flat roof behind a high fence. y is the roof.</summary>
    void RoofYard(float x0, float z0, float x1, float z1, float y, Action draw)
    {
        Push(0, y, 0); draw(); Pop(); var s = To; To &= Lod.Near; var m = M(Tex.Plain, 0x6E7476); for (int i = 0; i < 4; i++) { Vector3 a = i switch { 0 => new(x0, y, z1), 1 => new(x1, y, z1), 2 => new(x1, y, z0), _ => new(x0, y, z0) }, b = i switch { 0 => new(x1, y, z1), 1 => new(x1, y, z0), 2 => new(x0, y, z0), _ => new(x0, y, z1) }; Railing(a, b, 3f, m, 0.8f); Bar(a + Vector3.Up * 1.5f, b + Vector3.Up * 1.5f, 0.05f, 0.05f, m); } To = s; Top = MathF.Max(Top, y + 3);
    }

    void CitySchool()
    {
        Base(Slabs, 0x86827A); float k = Var == 1 ? -1 : 1, zF = hd - 3.4f; uint[] fun = { 0xC96A3A, 0xD9A82E, 0x4E8A8A, 0x5A7A4A, 0x3E6A9A }; var brick = Var switch { 0 => M(Tex.Brick, 0x9A6A52), 1 => M(Tex.Plaster, 0xCBC2AC), _ => M(Tex.Brick, 0xA8937C) }; var lod = To; Rigid(0, 0); const float fh = 3.9f;
        // classrooms along the street, a lower wing with the hall and the playground on its roof, a small yard beside it
        Block(-hw + 0.4f, zF - 13, hw - 0.4f, zF, 0, fh, 4, brick, Fac.School, Trim.White, OffWhite, 1f); float a = MathF.Min(k * (hw - 0.4f), k * (hw - 23)), b = MathF.Max(k * (hw - 0.4f), k * (hw - 23)), zw = zF - 13; Block(a, -hd + 1, b, zw + 0.02f, 0, fh, 2, brick, Fac.Clerestory, Trim.White, OffWhite, 1f, M(Tex.Asphalt, 0x4E7A8A)); RoofYard(a + 0.4f, -hd + 1.4f, b - 0.4f, zw - 0.4f, fh * 2 + 0.05f, () => { PlaySet((a + b) / 2 - k * 4, (zw - hd) / 2, false); Court((a + b) / 2 + k * 5.5f, (zw - hd) / 2 + 0.5f, 0, 0.42f, true); });
        To = lod & Lod.Near; Push(0, 0, zF); for (int i = 0; i < 4; i++) for (int j = 0; j < 9; j++) { float x = Mathf.Lerp(-hw + 1.6f, hw - 1.6f, j / 8f); Box(x - 0.35f, i * fh + 0.4f, 0, x + 0.35f, (i + 1) * fh - 0.5f, 0.12f, M(Tex.Panel, fun[(i * 2 + j) % 5]), Side.Front | Side.Left | Side.Right); } Pop(); To = lod;
        Entrance(-k * 6, zF, 5f, 3.1f, M(Tex.Plain, fun[Var]), 2.4f); Push(0, 0, zF); Sign("SCHOOL", -k * 6, 4.3f, 5f, 1.15f, 0.2f, fun[Var], Trim.White); Pop(); LiftHouse(-k * 8, fh * 4, zF - 7, 5f, 3f, 4f, brick); AcUnit(k * 6, fh * 4, zF - 6, 2.4f, 1.3f, 1.7f); AcUnit(k * 10, fh * 4, zF - 7, 2.4f, 1.3f, 1.7f); Warped();
        float y0 = MathF.Min(-k * (hw - 0.4f), k * (hw - 23.6f)), y1 = MathF.Max(-k * (hw - 0.4f), k * (hw - 23.6f)); Pave(y0, -hd + 0.6f, y1, zw, M(Tex.Asphalt, 0x6A6B6E), 0.08f); for (int i = 0; i < 6; i++) Frame((y0 + y1) / 2 - 0.5f, zw - 4 - i, (y0 + y1) / 2 + 0.5f, zw - 5 - i, 0.07f, fun[i % 5]); FenceSteel(-k * (hw - 0.4f), -hd + 0.5f, k * (hw - 23.6f), -hd + 0.5f, 1.8f); FenceSteel(-k * (hw - 0.4f), zw, -k * (hw - 0.4f), -hd + 0.5f, 1.8f); PavedTree(-k * (hw - 3), -hd + 4, 6, 9); PavedTree(-k * (hw - 3), -hd + 11, 6, 9); CityFront(zF, -k * 6, 1);
    }

    void CityHighSchool()
    {
        Base(Slabs, 0x86827A); float k = Var == 1 ? -1 : 1, zF = hd - 4f; uint team = Var switch { 0 => 0x2B4F86u, 1 => 0x7E2B24u, _ => 0x2F5A43u }; var wall = Var switch { 0 => M(Tex.Brick, 0x83574A), 1 => M(Tex.Panel, 0xB4B5AF), _ => M(Tex.Ashlar, 0xB1A897) }; var stone = M(Tex.Ashlar, 0xB9AF9A); var lod = To; Rigid(0, 0); const float fh = 4f;
        // seven floors at the street, five in a wing at the back, the gym between them with a court on top
        Block(-hw + 0.6f, zF - 16, hw - 0.6f, zF, 0, fh, 7, wall, Fac.School, Trim.White, stone, 1.2f); Fins(Rect(-hw + 0.6f, zF - 16, hw - 0.6f, zF), 0, fh * 7 + 0.8f, 8.4f, 0.35f, 0.9f, stone); float zw = zF - 16, a = MathF.Min(-k * (hw - 0.6f), -k * (hw - 15.6f)), b = MathF.Max(-k * (hw - 0.6f), -k * (hw - 15.6f)); Block(a, -hd + 1, b, zw + 0.02f, 0, fh, 5, wall, Fac.School, Trim.White, stone, 1f);
        float g0 = MathF.Min(-k * (hw - 15.6f), k * (hw - 0.6f)), g1 = MathF.Max(-k * (hw - 15.6f), k * (hw - 0.6f)); Block(g0, -hd + 1, g1, zw + 0.01f, 0, 9.5f, 1, wall, Fac.Clerestory, Trim.White, M(Tex.Plain, team), 0.8f, M(Tex.Asphalt, 0x55665A)); RoofYard(g0 + 0.5f, -hd + 1.5f, g1 - 0.5f, zw - 0.5f, 9.55f, () => { Court((g0 + g1) / 2, (zw - hd) / 2 + 0.6f, 90, 0.78f, true); });
        Block(-7, zF - 3, 7, zF + 1.6f, 0, 4.4f, 2, stone, Fac.CivicTall, Trim.DarkGrey, stone, 0.9f); Entrance(0, zF + 1.6f, 8f, 3.5f, M(Tex.Plain, team), 2f, 3); Push(0, 0, zF + 1.6f); Sign("HIGH SCHOOL", 0, 7.3f, 11f, 1.7f, 0.14f, team, Trim.White); Pop(); RoofClutter(-hw + 4, zF - 14, hw - 4, zF - 3, fh * 7, 6, wall); Warped(); CityFront(zF, 0, 2);
    }

    void CityCollege()
    {
        Base(Slabs, 0x86827A); float k = Var == 1 ? -1 : 1, zF = hd - 4.6f; var stone = M(Tex.Ashlar, Var == 2 ? 0x9B9180u : 0xB1A897u); var panel = M(Tex.Panel, 0x8F9498); var lod = To; Rigid(0, 0);
        // four floors around a glazed hall, and a teaching tower
        Block(-hw + 0.8f, -hd + 4, hw - 0.8f, zF, 0, 4.2f, 4, stone, Fac.CivicSquare, Trim.DarkGrey, Conc, 1.1f); float tx = k * (hw - 15.5f); Block(tx - 13, -hd + 7, tx + 13, zF - 3.5f, 16.8f, 3.9f, 8, panel, Var == 0 ? Fac.OfficeGlass : Var == 1 ? Fac.OfficeFins : Fac.OfficeGrid, Trim.SpandrelGrey, Conc, 1.2f); var fp = Rect(tx - 13, -hd + 7, tx + 13, zF - 3.5f); Fins(fp, 16.8f, 48.6f, 3.2f, 0.3f, 0.14f, M(Tex.Plain, 0x9DA3A5));
        float hx = -k * (hw - 16); Block(hx - 8, zF - 6, hx + 8, zF + 1.8f, 0, 13f, 1, panel, Fac.OfficeCurtain, Trim.SpandrelGrey, Conc, 0.6f); Entrance(hx, zF + 1.8f, 7f, 3.6f, DarkSteel, 2.4f, 3); Push(0, 0, zF + 1.8f); Sign("COLLEGE", hx, 11.2f, 9f, 1.9f, 0.14f, 0x2B3F56, Trim.White); Pop(); LiftHouse(tx, 48f, (zF - hd) / 2, 9f, 4f, 6f, panel); RoofGarden(-k * (hw - 9), 16.8f, -hd + 14, 10f, 7f); RoofGarden(-k * (hw - 9), 16.8f, zF - 9, 10f, 5f); AcUnit(tx + 8, 48f, -4, 3f, 1.6f, 2f); Warped(); Pave(-hw, -hd, hw, -hd + 4, Lawn, 0.08f); for (float x = -hw + 4; x < hw; x += 8) Tree(x, -hd + 2, 5, 9); CityFront(zF, hx, 2);
    }

    void PolicePost()
    {
        Base(Slabs, 0x86827A); float k = Var == 1 ? -1 : 1, zF = hd - 3f; var wall = Var == 2 ? M(Tex.Brick, 0x8F6B5A) : M(Tex.Panel, 0xBFC1BE); var blue = M(Tex.Plain, 0x234A84); var lod = To; Rigid(0, 0); const float fh = 3.8f;
        // cells and offices over a drive that leads to the patrol cars behind
        float gx = k * (hw - 3f), a = MathF.Min(-k * (hw - 0.3f), k * (hw - 5.6f)), b = MathF.Max(-k * (hw - 0.3f), k * (hw - 5.6f)), zb = zF - 14; Block(a, zb, b, zF, 0, fh, 1, wall, Fac.OfficeRibbon, Trim.DarkGrey, blue, 0f); Block(-hw + 0.3f, zb, hw - 0.3f, zF, fh, fh, 2, wall, Fac.OfficePunched, Trim.DarkGrey, blue, 0.9f); Box(-hw + 0.25f, fh - 0.3f, zb - 0.05f, hw - 0.25f, fh + 0.5f, zF + 0.05f, blue, Side.Ring | Side.Bottom); Box(gx + k * 2.5f - 0.2f, 0, zb, gx + k * 2.5f + 0.2f, fh - 0.3f, zF, wall, Side.Ring);
        Entrance(-k * 3, zF, 4.4f, 3f, blue, 1.8f); Push(0, 0, zF); Sign("POLICE", -k * 2, fh * 2 + 0.05f, 8f, 1.7f, 0.12f, 0x234A84, Trim.White, true); Pop(); To = lod & Lod.Near; BoxC(-k * 6.4f, 2.4f, zF + 0.3f, 0.35f, 0.5f, 0.35f, M(Tex.Plain, 0x3E78D0).As(Kind.Lamp), Side.All); To = lod; RadioMast(-k * 7, zb + 4, fh * 3, 11); AcUnit(k * 5, fh * 3, zb + 5, 2f, 1.1f, 1.4f); Warped();
        Pave(gx - 2.4f, -hd + 0.6f, gx + 2.4f, hd, Tarmac, 0.079f); Pave(-hw + 0.6f, -hd + 0.6f, hw - 0.6f, zb, Tarmac, 0.075f); float bz = -hd + 0.9f; Bays(-hw + 1, bz, hw - 1, bz + 5, false, 1, 2.8f); Route((gx, hd), (gx, bz + 7.6f), (-k * (hw - 2.6f), bz + 7.6f)); FenceSteel(-hw + 0.4f, -hd + 0.4f, hw - 0.4f, -hd + 0.4f, 2.4f); FenceSteel(-hw + 0.4f, zb, -hw + 0.4f, -hd + 0.4f, 2.4f); FenceSteel(hw - 0.4f, -hd + 0.4f, hw - 0.4f, zb, 2.4f); Bench(-k * 8, hd - 0.9f, 180); PavedTree(-k * (hw - 1.6f), hd - 1.5f, 4.5f, 7); Flagpole(0, hd - 1f, 8f, 0x2D5C94);
    }

    void PoliceHQ()
    {
        Base(Slabs, 0x86827A); float k = Var == 1 ? -1 : 1, zF = hd - 5f; var wall = Var switch { 0 => M(Tex.Panel, 0xBFC1BE), 1 => M(Tex.Ashlar, 0xB1A897), _ => M(Tex.Brick, 0x8F6B5A) }; var pale = M(Tex.Panel, 0xC9CECF); var blue = M(Tex.Plain, 0x234A84); var lod = To; Rigid(0, 0); const float fh = 3.9f;
        // two floors from side to side with the drive to the patrol court through them, six more floors of offices on top, a glazed stair tower at the corner
        float zb = zF - 17, gx = k * (hw - 4f), a = MathF.Min(-k * (hw - 0.4f), k * (hw - 7f)), b = MathF.Max(-k * (hw - 0.4f), k * (hw - 7f)); Block(a, zb, b, zF, 0, 4.6f, 1, wall, Fac.CivicSquare, Trim.DarkGrey, blue, 0f); Block(-hw + 0.4f, zb, hw - 0.4f, zF, 4.6f, fh, 2, wall, Fac.OfficeRibbon, Trim.DarkGrey, blue, 1f); Box(gx + k * 3.3f - 0.25f, 0, zb, gx + k * 3.3f + 0.25f, 4.3f, zF, wall, Side.Ring); Box(-hw + 0.35f, 4.3f, zb - 0.05f, hw - 0.35f, 5.1f, zF + 0.05f, blue, Side.Ring | Side.Bottom);
        float y = 4.6f + fh * 2, t0 = MathF.Min(-k * (hw - 2f), k * (hw - 11f)), t1 = MathF.Max(-k * (hw - 2f), k * (hw - 11f)); Block(t0, zb + 1.5f, t1, zF - 2f, y, fh, 5, wall, Fac.OfficePunched, Trim.DarkGrey, blue, 1f); float yt = y + fh * 5, sx = -k * (hw - 6.5f); Block(sx - 5f, zF - 8, sx + 5f, zF + 0.9f, 0, fh, 9, pale, Fac.OfficeGlass, Trim.SpandrelGrey, blue, 0.7f);
        Entrance(-k * 5, zF, 7f, 3.4f, blue, 2.4f, 2); Push(0, 0, zF); Sign("POLICE", k * 3, 10.6f, 13f, 2.7f, 0.14f, 0x234A84, Trim.White, true); Pop(); To = lod & Lod.Near; for (int i = -1; i <= 1; i += 2) BoxC(-k * 5 + i * 4.6f, 2.5f, zF + 0.3f, 0.38f, 0.55f, 0.38f, M(Tex.Plain, 0x3E78D0).As(Kind.Lamp), Side.All); To = lod;
        Helipad(k * 3.5f, yt + 1.2f, (zb + zF) / 2, 6.6f); LiftHouse(-k * 8f, yt, zb + 5.5f, 5f, 3.4f, 4.4f, wall); RadioMast(-k * (hw - 6.5f), zF - 4, fh * 9, 13); AcUnit(k * (hw - 6), y, zb + 6, 2.6f, 1.4f, 1.8f); Warped();
        // the court behind: patrol cars along the back wall, high fences to the neighbors
        Pave(gx - 2.9f, -hd + 0.6f, gx + 2.9f, hd, Tarmac, 0.079f); Pave(-hw + 0.6f, -hd + 0.6f, hw - 0.6f, zb, Tarmac, 0.075f); float bz = -hd + 0.9f; Bays(-hw + 1, bz, hw - 1, bz + 5, false, 1, 2.8f); Route((gx, hd), (gx, bz + 8.4f), (-k * (hw - 2.6f), bz + 8.4f)); FenceSteel(-hw + 0.4f, -hd + 0.4f, hw - 0.4f, -hd + 0.4f, 2.4f); FenceSteel(-hw + 0.4f, zb, -hw + 0.4f, -hd + 0.4f, 2.4f); FenceSteel(hw - 0.4f, -hd + 0.4f, hw - 0.4f, zb, 2.4f);
        for (int i = 0; i < 3; i++) PavedTree(-k * (hw - 3f - i * 6.5f), hd - 2f, 4.8f, 8); Bench(-k * 2, hd - 1f, 180); Bench(-k * 9.5f, hd - 1f, 180); Flags(k > 0 ? 3f : -9f, hd - 1.6f, 3); LampPost(k * 11f, hd - 0.7f, 4.2f, false, 0x4B5054);
    }

    void FireHouse()
    {
        Base(Slabs, 0x86827A); float k = Var == 1 ? -1 : 1, zF = hd - 6.4f, zb = zF - 20; var brick = M(Tex.Brick, Var == 2 ? 0xA8937Cu : 0x83574Au, true); var stone = M(Tex.Ashlar, 0xB9AF9A); const uint red = 0xA5281E; var lod = To; Rigid(0, 0); var fp = Rect(-hw + 0.3f, zb, hw - 0.3f, zF);
        Walls(fp, 0, 5.4f, brick); Walls(fp, 5.4f, 12.4f, brick.Facade(Fac.BrickPair, Trim.Stone), 3.4f, 2); FlatRoof(fp, 12.4f, 1.1f, Roofing, brick, stone); To = lod & Lod.Near; Band(fp, 5.1f, 5.6f, 0.14f, stone); Band(fp, 12.3f, 12.8f, 0.2f, stone); Band(fp, 0, 0.7f, 0.08f, stone); To = lod; Push(0, 0, zF);
        for (int i = 0; i < 2; i++) { float x = k * -6.6f + k * i * 5.6f; To = lod & Lod.Near; for (int q = -1; q <= 1; q += 2) Box(x + q * 2.2f - 0.18f, 0, 0, x + q * 2.2f + 0.18f, 4.6f, 0.15f, stone, Side.Front | Side.Left | Side.Right); Box(x - 2.4f, 4.4f, 0, x + 2.4f, 4.8f, 0.2f, stone, Side.All & ~Side.Back); To = lod; RollDoor(x - 2f, x + 2f, 0.08f, 4.3f, red, 0.05f); To = lod & Lod.Near; Pane(x - 1.7f, 1.9f, x + 1.7f, 2.6f, 0.08f, Fac.WinShop, Trim.DarkGrey, 4); To = lod; } Sign("FIRE STATION", 0, 8.95f, 8f, 0.85f, 0.16f, 0x8E2A20, Trim.Cream, false); Pop(); Entrance(k * 7f, zF, 2.6f, 2.9f, M(Tex.Plain, red), 1.4f, 1);
        float tx = k * (hw - 3f); Box(tx - 2.3f, 12.4f, zb + 1, tx + 2.3f, 16.4f, zb + 5.6f, brick, Side.Ring); PyramidTop(tx - 2.6f, zb + 0.7f, tx + 2.6f, zb + 5.9f, 16.4f, 2.2f, M(Tex.SeamRoof, 0x5B4A45)); RoofGarden(-k * 4, 12.4f, zF - 6, 8f, 5f); AcUnit(-k * 5, 12.4f, zb + 4, 2f, 1.1f, 1.4f); Warped();
        Pave(-hw + 0.3f, zF, hw - 0.3f, hd, M(Tex.Concrete, 0x8A8780), 0.079f); for (int i = 0; i < 2; i++) for (int q = -1; q <= 1; q += 2) { float x = k * -6.6f + k * i * 5.6f + q * 2.2f; Pave(x - 0.06f, zF + 0.4f, x + 0.06f, hd - 0.4f, M(Tex.Plain, 0xD8A93A), 0.09f); } Flagpole(k * (hw - 1f), hd - 1f, 8f, 0x9E2B22); if (zb + hd > 1.5f) { Pave(-hw + 0.3f, -hd + 0.3f, hw - 0.3f, zb, Lawn, 0.08f); for (int i = -1; i <= 1; i++) Tree(i * 7, (zb - hd) / 2, 4.5f, 8); }
    }

    void HealthCenter()
    {
        Base(Slabs, 0x86827A); float k = Var == 1 ? -1 : 1, zF = hd - 3.4f, zb = zF - 19; uint green = Var == 2 ? 0x2D5C94u : 0x3E7A5Eu; var wall = Var switch { 0 => M(Tex.Panel, 0xC6C8C5), 1 => M(Tex.Plaster, 0xCFCBC0), _ => M(Tex.Brick, 0xA8937C) }; var lod = To; Rigid(0, 0); const float fh = 3.9f;
        float cx = k * (hw - 5.6f); Block(-hw + 0.4f, zb, hw - 0.4f, zF, 0, fh, 5, wall, Var == 1 ? Fac.OfficePunched : Fac.OfficeRibbon, Trim.DarkGrey, Conc, 1f); Block(cx - 5, zF - 7, cx + 5, zF + 1f, 0, fh, 6, M(Tex.Panel, 0xC9CECF), Fac.OfficeGlass, Trim.SpandrelWhite, M(Tex.Plain, green), 0.6f); Entrance(cx, zF + 1f, 5.4f, 3.1f, M(Tex.Plain, green), 2.2f); Push(0, 0, zF + 1f); Sign("+", cx, fh * 6 - 1.9f, 2.4f, 2.4f, 0.14f, green, Trim.White, true); Pop(); Push(0, 0, zF); Sign("CLINIC", -k * 5, 3.95f, 5.6f, 1.1f, 0.14f, green, Trim.White, true); Pop();
        PlantRoom(-k * 8 - 3.4f, zb + 3, -k * 8 + 3.4f, zb + 8, fh * 5); AcUnit(k * 3, fh * 5, zb + 5, 2.6f, 1.4f, 1.8f); RoofGarden(-k * 7, fh * 5, zF - 5, 8f, 4f); Warped(); if (zb + hd > 1.5f) { Pave(-hw + 0.3f, -hd + 0.3f, hw - 0.3f, zb, Lawn, 0.08f); for (float x = -hw + 3; x < hw - 1; x += 6.5f) Tree(x, (zb - hd) / 2, 5, 8); for (float x = -hw + 6; x < hw - 3; x += 13) Bench(x, zb - 1.2f, 180); } CityFront(zF, cx, 0);
    }

    void BranchLibrary()
    {
        Base(Slabs, 0x86827A); float k = Var == 1 ? -1 : 1, zF = hd - 3f; var wall = Var switch { 0 => M(Tex.Ashlar, 0xB1A897), 1 => M(Tex.Brick, 0x8F6B5A), _ => M(Tex.Panel, 0x7E6A54) }; var lod = To; Rigid(0, 0); Block(-hw + 0.4f, -hd + 2.6f, hw - 0.4f, zF, 0, 4.6f, 2, wall, Fac.CivicTall, Trim.DarkGrey, Conc, 0.9f); float a = k > 0 ? -hw + 1.6f : hw - 14.6f; Push(0, 0, zF); Pane(a, 0.5f, a + 13f, 8.4f, 0.1f, Fac.WinShop, Trim.DarkGrey, 6, 3); Pop();
        Entrance(k * (hw - 4.4f), zF, 4.6f, 3.1f, M(Tex.Plain, 0x7E5648), 1.8f); Push(0, 0, zF); Sign("LIBRARY", k * (hw - 4.4f), 5.6f, 5.6f, 1.2f, 0.14f, 0x4A3323, Trim.Cream); Pop(); Skylight(-3, 9.2f, 0); Skylight(3, 9.2f, 0); AcUnit(k * 6, 9.2f, -5, 2f, 1.1f, 1.4f); Warped(); Pave(-hw + 0.3f, -hd + 0.2f, hw - 0.3f, -hd + 2.6f, Lawn, 0.08f); for (float x = -hw + 2; x < hw; x += 2.2f) Shrub(x, -hd + 1.3f, 0.5f, 0.9f); CityFront(zF, k * (hw - 4.4f), 0);
    }
}
