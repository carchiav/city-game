using System;
using System.Collections.Generic;
using Godot;

namespace CityGame;

// Offices, hotels and apartment towers: a base that closes the street wall, a shaft set back on top of it, and a crown.
sealed partial class Lot
{
    /// <summary>Office version of the street fronts. k: 0 loft, 1 stone and brick, 2 blue glass, 3 deco, 4 deep grid, 5 dark glass, 6 fins, 7 ribbons.</summary>
    Front OfficeFront(int k)
    {
        Front f;
        switch (k)
        {
            case 0: f = PickFront(Idiom.Loft); f.Low = f.Mid = f.High = Fac.LoftGrid; break;
            case 1: f = PickFront(Idiom.Chicago); f.Low = f.Mid = f.High = Fac.OfficePunched; f.Bay = 3.4f; f.Frame = Trim.DarkGrey; break;
            case 2: f = PickFront(Idiom.Panel); f.Wall = M(Tex.Panel, 0x8F9498); f.Low = f.Mid = f.High = Fac.OfficeCurtain; f.Frame = R.Pick(Trim.SpandrelBlue, Trim.SpandrelGreen, Trim.SpandrelGrey); f.Bay = 3f; f.Trim = M(Tex.Plain, 0x9DA3A5); f.Crown = f.Wall; break;
            case 3: f = PickFront(Idiom.Deco); f.Low = f.Mid = f.High = Fac.OfficePunched; f.Bay = 3f; f.Frame = Trim.Bronze; break;
            case 4: f = PickFront(Idiom.Frame); f.Wall = R.Chance(0.5f) ? M(Tex.Concrete, 0xA9A498) : f.Wall; f.Low = f.Mid = f.High = Fac.OfficeGrid; f.Bay = 3.6f; break;
            case 5: f = PickFront(Idiom.Panel); f.Wall = M(Tex.Panel, 0x4A4F52); f.Low = f.Mid = f.High = Fac.OfficeDark; f.Frame = Trim.SpandrelBlack; f.Bay = 3f; f.Trim = M(Tex.Plain, 0x34383B); f.Crown = f.Wall; break;
            case 6: f = PickFront(Idiom.Panel); f.Wall = M(Tex.Panel, 0x7E8588); f.Low = f.Mid = f.High = Fac.OfficeFins; f.Frame = Trim.SpandrelGrey; f.Bay = 1.8f; f.Trim = M(Tex.Plain, 0x6E7476); f.Crown = f.Wall; break;
            default: f = PickFront(Idiom.Panel); f.Wall = M(Tex.Panel, R.Pick<uint>(0xB4B5AF, 0xA39C8C, 0x8B9294)); f.Low = f.Mid = f.High = Fac.OfficeRibbon; f.Frame = Trim.DarkGrey; f.Bay = 3f; f.Crown = f.Wall; break;
        }
        return f;
    }

    /// <summary>Extra depth on a glass front: slim fins on the bay lines, in both directions of the street.</summary>
    void GlassFins(in Front f, float x0, float x1, float z0, float z1, float y0, float y1, bool round)
    {
        if (f.Id != Idiom.Panel || f.Mid is Fac.OfficeRibbon or Fac.PanelShift) return; float d = f.Mid == Fac.OfficeFins ? 0.42f : 0.16f; var m = f.Mid == Fac.OfficeFins ? M(Tex.Plank, 0x7E6148) : f.Trim; var s = To; To &= Lod.Near; var p = Rect(x0, z0, x1, z1);
        for (int e = 0; e < (round ? 4 : 1); e++) { Vector3 a = V3(p[e]), b = V3(p[(e + 1) % 4]); float len = (b - a).Length(); int n = Math.Max(1, (int)MathF.Round(len / f.Bay)); Push(OnWall(a, b)); for (int i = 0; i <= n; i++) { float x = Math.Clamp(len * i / n, 0.05f, len - 0.05f); Box(x - 0.05f, y0, 0, x + 0.05f, y1, d, m, Side.Front | Side.Left | Side.Right); } Pop(); } To = s;
    }

    /// <summary>Glazed ground floor behind piers from lot line to lot line, with an entrance at ex. Fills 0 to h.</summary>
    void LobbyBase(in Front f, float x0, float x1, float zB, float zF, float h, float ex, bool party = true)
    {
        var lod = To; var side = party ? f.Party : f.Base; var glass = f.Base.Facade(Fac.Lobby, Trim.DarkGrey); const float rec = 0.8f;
        if (party) { Blind(new(x1, 0, zF), new(x1, 0, zB), h, side, Fac.Lobby, Trim.DarkGrey, 3.4f, 1); Blind(new(x0, 0, zB), new(x0, 0, zF), h, side, Fac.Lobby, Trim.DarkGrey, 3.4f, 1); } else { Wall(new(x1, 0, zF), new(x1, 0, zB), h, glass, 3.2f); Wall(new(x0, 0, zB), new(x0, 0, zF), h, glass, 3.2f); }
        Quad(new(x1, 0, zB), new(x0, 0, zB), new(x0, h, zB), new(x1, h, zB), f.Party); BackWall(x0, x1, zB, h, Steel, 11f, true, x1 - x0 > 12f); To = lod & Lod.Far; Wall(new(x0, 0, zF), new(x1, 0, zF), h, glass, 3.4f);
        To = lod & Lod.Near; float w = x1 - x0; Wall(new(x0, 0.08f, zF - rec), new(x1, 0.08f, zF - rec), h - 0.6f, glass, 3.4f); Quad(new(x0, h - 0.6f, zF), new(x0, h - 0.6f, zF - rec), new(x1, h - 0.6f, zF - rec), new(x1, h - 0.6f, zF), OffWhite, 0.75f, 0.75f); Quad(new(x0, 0.086f, zF), new(x1, 0.086f, zF), new(x1, 0.086f, zF - rec), new(x0, 0.086f, zF - rec), Slabs); Glow(0.9f, 1f);
        Push(OnWall(new(x0, 0, zF), new(x1, 0, zF))); Box(0, h - 0.6f, 0, w, h + 0.06f, 0.14f, f.Base, Side.Front | Side.Bottom | Side.Top); int n = Math.Max(1, (int)MathF.Round(w / 6.8f)); for (int i = 0; i <= n; i++) { float x = Math.Clamp(i * w / n, 0.4f, w - 0.4f); if (MathF.Abs(x0 + x - ex) < 2.4f) continue; Box(x - 0.36f, 0, -rec, x + 0.36f, h - 0.6f, 0.08f, f.Base, Side.Front | Side.Left | Side.Right); if (i < n) BoxC(x + w / n / 2, h - 0.65f, -0.4f, 1.6f, 0.05f, 0.12f, LampGlow, Side.Bottom | Side.Front); }
        Pop(); Push(ex, 0, zF); Box(-2.9f, 3.45f, -rec, 2.9f, 3.72f, 1.3f, f.Metal, Side.All); BoxC(0, 3.4f, 0.4f, 4.2f, 0.06f, 0.3f, LampCold, Side.Bottom | Side.Front); Push(0, 0, -rec); Box(-2.1f, 0.08f, 0, 2.1f, 3.45f, 0.12f, DarkSteel, Side.Front); Push(0, 0, 0.12f); Door(0, 0.09f, 3f, 2.7f, 0, Steel, false, true); Pop(); Pop(); Pop(); To = lod;
    }

    /// <summary>What finishes a tower. kind: 0 louvred plant screen, 1 lit glass lantern, 2 stepped blocks with a metal roof, 3 open frame.</summary>
    void TowerCrown(float x0, float x1, float z0, float z1, float y, int kind, in Front f)
    {
        float cx = (x0 + x1) / 2, cz = (z0 + z1) / 2, w = x1 - x0, d = z1 - z0; var lod = To; var steel = M(Tex.Plain, 0x9A9FA2);
        switch (kind % 4)
        {
            case 0:
                {
                    var p = Rect(x0 + w * 0.16f, z0 + d * 0.16f, x1 - w * 0.16f, z1 - d * 0.16f); Walls(p, y, y + 4.6f, M(Tex.Siding, 0x7F8587)); Cap(p, y + 4.3f, Roofing); InnerScreen(p, y + 4.3f, 0.3f); Fins(p, y, y + 5.2f, 1.6f, 0.2f, 0.12f, steel); AcUnit(cx - w * 0.12f, y + 4.3f, cz, 2.8f, 1.5f, 2f); AcUnit(cx + w * 0.12f, y + 4.3f, cz, 2.8f, 1.5f, 2f); Mast(x0 + w * 0.24f, y + 4.3f, cz, 8f); break;
                }
            case 1:
                {
                    var p = Rect(x0 + w * 0.18f, z0 + d * 0.18f, x1 - w * 0.18f, z1 - d * 0.18f); Walls(p, y, y + 5.4f, M(Tex.Panel, 0x8F9498).Facade(Fac.Lobby, Trim.DarkGrey), 2.6f, 1); Cap(Grow(p, 0.7f), y + 5.75f, RoofLight); Band(p, y + 5.4f, y + 5.75f, 0.7f, f.Trim); AcUnit(cx, y + 5.75f, cz, 2.6f, 1.3f, 1.8f); Mast(cx + w * 0.2f, y + 5.7f, cz, 11f); break;
                }
            case 2:
                {
                    float a = MathF.Min(w, d) * 0.5f; var p = Rect(cx - w * 0.31f, cz - d * 0.31f, cx + w * 0.31f, cz + d * 0.31f); Walls(p, y, y + 3.6f, f.Wall.Facade(f.Mid, f.Frame), f.Bay, 1); FlatRoof(p, y + 3.6f, 0.7f, RoofGravel, f.Wall, f.Trim); To = lod & Lod.Near; Fins(p, y, y + 4.8f, f.Bay, 0.3f, 0.5f, f.Wall); To = lod;
                    float b = a * 0.42f; Box(cx - b, y + 3.6f, cz - b, cx + b, y + 7.4f, cz + b, f.Trim, Side.Ring); To = lod & Lod.Near; for (int e = 0; e < 4; e++) { Push(cx, y + 3.6f, cz, e * 90); Push(0, 0, b); Pane(-b * 0.5f, 0.6f, b * 0.5f, 3.1f, 0.05f, Fac.WinArch, f.Frame, 2); Pop(); Pop(); } To = lod; PyramidTop(cx - b - 0.4f, cz - b - 0.4f, cx + b + 0.4f, cz + b + 0.4f, y + 7.4f, b * 1.5f, M(Tex.SeamRoof, R.Pick<uint>(0x5E7A70, 0x565C60, 0x6A5A4A))); Mast(cx, y + 7.4f + b * 1.5f, cz, 5f); break;
                }
            default:
                {
                    var p = Rect(x0 + 0.5f, z0 + 0.5f, x1 - 0.5f, z1 - 0.5f); int n = Math.Max(2, (int)(w / 4.5f)), m = Math.Max(2, (int)(d / 4.5f)); for (int i = 0; i <= n; i++) for (int k = 0; k < 2; k++) BoxC(Mathf.Lerp(x0 + 0.6f, x1 - 0.6f, (float)i / n), y, k == 0 ? z1 - 0.6f : z0 + 0.6f, 0.45f, 4.4f, 0.45f, f.Trim, Side.Ring); for (int i = 1; i < m; i++) for (int k = 0; k < 2; k++) BoxC(k == 0 ? x0 + 0.6f : x1 - 0.6f, y, Mathf.Lerp(z0 + 0.6f, z1 - 0.6f, (float)i / m), 0.45f, 4.4f, 0.45f, f.Trim, Side.Ring);
                    var q = Grow(p, -1.1f); for (int i = 0; i < 4; i++) { int j = (i + 1) % 4; Quad(V3(p[i], y + 4.4f), V3(p[j], y + 4.4f), V3(p[j], y + 5.1f), V3(p[i], y + 5.1f), f.Trim); Quad(V3(q[j], y + 4.4f), V3(q[i], y + 4.4f), V3(q[i], y + 5.1f), V3(q[j], y + 5.1f), f.Trim); Quad(V3(p[i], y + 5.1f), V3(p[j], y + 5.1f), V3(q[j], y + 5.1f), V3(q[i], y + 5.1f), f.Trim); } Top = MathF.Max(Top, y + 5.1f);
                    var c = Rect(cx - w * 0.2f, cz - d * 0.22f, cx + w * 0.2f, cz + d * 0.16f); Walls(c, y, y + 3.6f, M(Tex.Panel, 0x6A6F71)); FlatRoof(c, y + 3.6f, 0.3f, Roofing, M(Tex.Panel, 0x6A6F71), DarkSteel); if (d > 11) RoofGarden(cx, y, z1 - 3.4f, MathF.Min(w - 4, 9f), 3.4f); break;
                }
        }
    }

    /// <summary>Name of the main tenant on the front and back of the top floor.</summary>
    void Crest(float x0, float x1, float z0, float z1, float y, float w) { SkySign(new(x0, 0, z1), new(x1, 0, z1), y, w, 0.55f); SkySign(new(x1, 0, z0), new(x0, 0, z0), y, w, 0.55f); }

    /// <summary>Dark louvred floors around a shaft; they break up very tall fronts.</summary>
    void Belt(Vector2[] p, float y, float h) => Band(p, y, y + h, 0.05f, M(Tex.Siding, 0x4A5053));

    /// <summary>A tree that stands in paving, with an iron grate over its roots.</summary>
    void PavedTree(float x, float z, float hMin, float hMax)
    {
        Tree(x, z, hMin, hMax); if (MathF.Abs(x + _shift) > _lotW / 2 - 0.7f || MathF.Abs(z) > hd - 0.7f) return;
        Prop(x, z, 0, () =>
        {
            void Flat(float x0, float z0, float x1, float z1, float y, Mat m) => Quad(new(x0, y, z1), new(x1, y, z1), new(x1, y, z0), new(x0, y, z0), m); var iron = M(Tex.Plain, 0x3E3B38); const float r = 0.6f, y = 0.05f;
            Flat(-r, -r, r, r, 0.042f, M(Tex.Soil, 0x2C2219)); for (int s = -1; s <= 1; s += 2) { Flat(-r, s * 0.57f - 0.03f, r, s * 0.57f + 0.03f, y, iron); Flat(s * 0.57f - 0.03f, -0.54f, s * 0.57f + 0.03f, 0.54f, y, iron); }
            for (int i = -4; i <= 4; i++) { float q = i * 0.12f; if (Math.Abs(i) > 2) Flat(q - 0.037f, -0.54f, q + 0.037f, 0.54f, y, iron); else for (int s = -1; s <= 1; s += 2) Flat(q - 0.037f, MathF.Min(s * 0.27f, s * 0.54f), q + 0.037f, MathF.Max(s * 0.27f, s * 0.54f), y, iron); }
        });
    }

    /// <summary>Pavement, planters and trees in front of an office or hotel.</summary>
    void Plaza(float zF, float ex, uint stone)
    {
        Quad(new(-hw, 0.078f, hd), new(hw, 0.078f, hd), new(hw, 0.078f, zF), new(-hw, 0.078f, zF), M(Tex.Ashlar, stone)); Glow(0.2f, 0.7f); float d = hd - zF; if (d < 1.6f) return;
        for (int k = -1; k <= 1; k += 2) { Planter(Math.Clamp(ex + k * 5.4f, -hw + 2, hw - 2), hd - d * 0.42f, 3f, 0.9f); if (d > 2.2f) PavedTree(Math.Clamp(ex + k * 9.5f, -hw + 1.2f, hw - 1.2f), hd - d * 0.5f, 5, 8); } if (d > 2.2f) Bench(Math.Clamp(ex + 8f, -hw + 1.5f, hw - 1.5f), hd - 0.9f, 180);
    }

    // ------------------------------------------------------------ low offices

    void OfficeLow()
    {
        int floors = BuildingFactory.Floors(S.Look, S.Stage), v = Var; const float gh = 4.7f, fh = 3.75f; float zF = hd - 2.2f, zB = MathF.Max(-hd + 1.5f, zF - Math.Clamp(D * 0.56f, 13f, 20f)); Base(Slabs, 0x86827A); MakeLane(zB, 1);
        // a main body and a slimmer part of another material that holds the entrance or steps down
        float s = (v % 3) switch { 0 => 0.64f, 1 => 0.36f, _ => 0.72f }; bool flip = v % 2 == 1; if (W >= 38) s = 0.56f; float xm = -hw + W * (flip ? 1 - s : s), w0 = W * s; var main = OfficeFront(v); var other = OfficeFront((v * 3 + 4) % 8 == v ? (v + 3) % 8 : (v * 3 + 4) % 8);
        float ax = flip ? xm : -hw, bx = flip ? hw : xm, cx = flip ? -hw : xm, dx = flip ? xm : hw; int up = floors - 1, up2 = Math.Max(1, up + (v % 4) switch { 0 => 1, 1 => -1, 2 => -2, _ => 1 });
        bool shops = v is 0 or 1 or 3; float ex = shops ? (cx + dx) / 2 : (ax + bx) / 2; if (shops) { Storefronts(main, ax, bx, zB, zF, gh, false, 1); LobbyBase(other, cx, dx, zB, zF, gh, ex); } else { LobbyBase(main, ax, bx, zB, zF, gh, ex); LobbyBase(other, cx, dx, zB, zF - 0.02f, gh, ex); }
        var a = new Cut { Left = true, Right = true, Low = 0, Well = main.Id == Idiom.Panel ? 0 : 1.6f, Top = up > 3 && v % 3 == 2 ? Topper.Attic : Topper.Flat, Roof = v % 5 }; if (v is 2 or 4 or 7) { int n = Math.Max(1, (int)MathF.Round((bx - ax) / main.Bay)); a.NotchN = Math.Max(1, (int)MathF.Round(3.2f / main.Bay)); a.Notch = flip ? n - a.NotchN : n / 2; a.NotchD = 1.8f; if (v == 4) a.Extra = Extra.Loggia; }
        Slice(main, ax, bx, zB, zF, gh, fh, up, a); if (a.NotchN == 0) GlassFins(main, ax, bx, zB, zF, gh, gh + (up - (a.Top == Topper.Attic ? 1 : 0)) * fh, false);
        if (a.NotchN > 0) { float b = (bx - ax) / Math.Max(1, (int)MathF.Round((bx - ax) / main.Bay)); Flat(ax + a.Notch * b, zF - a.NotchD, ax + (a.Notch + a.NotchN) * b, zF, gh + 0.03f, Slabs); }
        Slice(other, cx, dx, zB, zF, gh, fh, up2, new Cut { Left = true, Right = true, Top = Topper.Flat, Roof = (v + 2) % 4 }); bool end = _lane > 0 ? dx > bx : cx < ax; Gateway(end ? other : main, zB, zF, gh, fh, Math.Max(1, (end ? up2 : up) - 1)); GlassFins(other, cx, dx, zB, zF, gh, gh + up2 * fh, false);
        if (w0 > 14) { float y = gh + (up - (a.Top == Topper.Attic ? 0 : 0)) * fh; if (a.Top == Topper.Flat) PlantRoom((ax + bx) / 2 - 2.6f, zB + 6.6f, (ax + bx) / 2 + 2.6f, zB + 9.4f, y); }
        Push(0, 0, zF); BrandSign(0, Math.Clamp(ex - 3.7f, -hw + 1.2f, hw - 1.2f), 3.4f, 1.1f, 1.1f, 0.2f, true, Logo.Icon); Pop(); SkySign(new(ax, 0, zF), new(bx, 0, zF), gh + up * fh + 0.35f, 5.4f, 0.45f); Plaza(zF, ex, v % 2 == 0 ? 0x9C978Cu : 0x8E8A82u); BikeRack(Math.Clamp(ex - 7.5f, -hw + 2, hw - 2), hd - 0.8f, 0, 4); RearCourt(zB, 1);
    }

    // ------------------------------------------------------------ mid-rise offices

    void OfficeMid()
    {
        int floors = BuildingFactory.Floors(S.Look, S.Stage) + StepUp[Var % 7], v = Var, pf = 1 + v % 3; const float gh = 5.2f, fh = 3.75f; float zF = hd - 1.6f, zB = MathF.Max(-hd + 1.5f, zF - 27f); if (D > 38) zB = MathF.Max(-hd + 11.8f, zF - 30f); Base(Slabs, 0x86827A); MakeLane(zB, 1);
        var foot = OfficeFront(v % 3 switch { 0 => 1, 1 => 3, _ => 4 }); var f = OfficeFront(v switch { 0 => 7, 1 => 1, 2 => 2, 3 => 3, 4 => 6, _ => 5 }); float ex = v % 2 == 0 ? -W * 0.18f : W * 0.16f;
        if (v % 3 == 1) { Storefronts(foot, -hw, -hw + W * 0.55f, zB, zF, gh, false, 1); LobbyBase(foot, -hw + W * 0.55f, hw, zB, zF, gh, ex = -hw + W * 0.78f); } else LobbyBase(foot, -hw, hw, zB, zF, gh, ex);
        Slice(foot, -hw, hw, zB, zF, gh, fh, pf, new Cut { Left = true, Right = true, Roof = -1 }); Gateway(foot, zB, zF, gh, fh, pf); float py = gh + pf * fh;
        // shaft: parts of different height, set back from the street and the neighbours
        float sx = Math.Clamp(W * 0.1f, 2f, 5f), x0 = -hw + sx, x1 = hw - sx, z1 = zF - 3f, z0 = MathF.Max(zB + 1.2f, z1 - 24f), w = x1 - x0; int fl = Math.Max(5, floors - 1 - pf), top = Math.Max(2, fl / 4); bool tall = fl > 12;
        var full = new Cut { Round = true, NoSills = tall, Roof = -1 };
        switch (v)
        {
            case 0: // two slabs side by side, the front one lower
            case 4:
                {
                    float xm = x0 + w * (v == 0 ? 0.6f : 0.42f); var g = v == 0 ? OfficeFront(4) : OfficeFront(2); int lo = fl - top; if (v == 0) { Part(f, x0, xm, z0, z1, fl, full); Part(g, xm, x1, z0 + 1.6f, z1 + 1.4f, lo, full with { Roof = 1 }); TowerCrown(x0, xm, z0, z1, py + fl * fh, 0, f); Crest(x0, xm, z0, z1, py + fl * fh - 0.6f, 9f); } else { Part(g, x0, xm, z0 + 1.5f, z1 + 1.2f, lo, full with { Roof = 2 }); Part(f, xm, x1, z0, z1, fl, full); TowerCrown(xm, x1, z0, z1, py + fl * fh, 3, f); Crest(xm, x1, z0, z1, py + fl * fh - 0.6f, 9f); } break;
                }
            case 1: // steps back twice, like the old downtown blocks
            case 3:
                {
                    int m = Math.Max(1, top / 2 + 1), a = fl - top - m; Part(f, x0, x1, z0, z1, a, full); float y = py + a * fh, i1 = 2.6f, i2 = 5f; Slice(f, x0 + i1, x1 - i1, z0 + i1 * 0.6f, z1 - i1, y, fh, m, full); y += m * fh; if (w - 2 * i2 > 7) { Slice(f, x0 + i2, x1 - i2, z0 + i2 * 0.6f, z1 - i2, y, fh, top, full); y += top * fh; TowerCrown(x0 + i2, x1 - i2, z0 + i2 * 0.6f, z1 - i2, y, v == 1 ? 1 : 2, f); Crest(x0 + i2, x1 - i2, z0 + i2 * 0.6f, z1 - i2, y - 0.6f, 9f); } else { TowerCrown(x0 + i1, x1 - i1, z0 + i1 * 0.6f, z1 - i1, y, 0, f); Crest(x0 + i1, x1 - i1, z0 + i1 * 0.6f, z1 - i1, y - 0.6f, 9f); } break;
                }
            default: // one glass body with a slot in the front, a solid service core at the side and a lantern
                {
                    float cw = MathF.Min(5f, w * 0.24f); bool left = v == 2; float a = left ? x0 + cw : x0, b = left ? x1 : x1 - cw; int n = Math.Max(1, (int)MathF.Round((b - a) / f.Bay)); var c = full with { Notch = n / 2, NotchN = Math.Max(1, n / 5), NotchD = 2.2f }; Part(f, a, b, z0, z1, fl, c, false); var core = M(Tex.Ashlar, v == 2 ? 0x8E8A82u : 0x9A8C78u); var p = Rect(left ? x0 : b - 0.02f, z0 + 3, left ? a + 0.02f : x1, z1 - 4); float yt = py + fl * fh + 5f; Walls(p, py, yt, core.Facade(Fac.Stairwell, Trim.DarkGrey), 5f, fl + 1); FlatRoof(p, yt, 0.5f, Roofing, core, Conc); TowerCrown(a, b, z0, z1, py + fl * fh, 1, f); SkySign(V3(p[0]), V3(p[1]), yt - 2.4f, 3.4f, 0.3f, true); SkySign(V3(p[2]), V3(p[3]), yt - 2.4f, 3.4f, 0.3f, true); break;
                }
        }
        void Part(Front q, float a, float b, float zb, float zf, int n, Cut c, bool fins = true) { Slice(q, a, b, zb, zf, py, fh, n, c); if (fins) GlassFins(q, a, b, zb, zf, py, py + n * fh, true); if (n > 11) { var lod = To; Belt(Rect(a, zb, b, zf), py + n / 2 * fh - 0.2f, fh * 0.8f); To = lod; } }
        if (W > 28) RoofGarden(x0 + 5, py, zF - 1.6f, 7f, 2.2f); Plaza(zF, ex, 0x9C978C); RearCourt(zB, 1);
    }

    // ------------------------------------------------------------ hotel

    void Hotel()
    {
        int floors = BuildingFactory.Floors(S.Look, S.Stage) + StepUp[(Var + 2) % 7], v = Var, fl = Math.Max(3, floors - 2); const float gh = 5f, g2 = 4f, fh = 3.1f, py = gh + g2; Base(Slabs, 0x86827A); var lod = To; float zF = hd - 5.4f, zB = MathF.Max(-hd + (D > 27 ? 6.3f : 1.5f), zF - 21f); MakeLane(zB, 1);
        var f = PickFront(v switch { 0 => Idiom.Stucco, 1 => Idiom.Deco, 2 => Idiom.Frame, 3 => Idiom.Chicago, 4 => Idiom.Panel, _ => Idiom.Tenement }); f.Low = f.Mid = f.High = v is 2 or 4 ? Fac.HotelSuite : Fac.Hotel; f.Bay = v is 2 or 4 ? 3.8f : 3.5f; if (v is not (2 or 4)) f.Frame = Trim.Stone; var stone = M(Tex.Ashlar, R.Pick(Stones)); f.Base = stone; if (v == 2) f.Wall = M(Tex.Panel, 0xA9ABA6);
        LobbyBase(f, -hw, hw, zB, zF, gh, 0); var foot = f; foot.Id = Idiom.Chicago; foot.Wall = stone; foot.Crown = stone; foot.Mid = foot.Low = foot.High = Fac.BrickTriple; foot.Bay = 4.1f; Slice(foot, -hw, hw, zB, zF, gh, g2, 1, new Cut { Left = true, Right = true, Roof = -1 }); Gateway(foot, zB, zF, gh, g2, 1);
        // bedrooms: a centre block with lower wings, or two slabs that slide past each other
        float x0 = -hw + 1.6f, x1 = hw - 1.6f, w = x1 - x0, z1 = zF - 1.4f, z0 = MathF.Max(zB + 0.8f, z1 - 15f); int drop = Math.Max(1, fl / 5); var c = new Cut { Round = true, NoSills = fl > 8, Extra = v switch { 0 => Extra.Rails, 2 => Extra.Loggia, 4 => Extra.Boxes, _ => Extra.None }, Top = v == 5 ? Topper.Mansard : Topper.Flat, Roof = v == 0 ? 1 : -1 }; if (c.Extra == Extra.Rails && fl > 9) c.Extra = Extra.Balconies; if (c.Extra == Extra.Boxes && fl > 12) c.Extra = Extra.Balconies; float sy, a, b;
        if (v % 2 == 1 && w > 20)
        {
            a = x0 + w * 0.27f; b = x1 - w * 0.27f; Slice(f, x0, a, z0, z1, py, fh, fl - drop, c with { Right = true, Extra = Extra.None, Roof = 1 }); Slice(f, b, x1, z0, z1, py, fh, fl - drop, c with { Left = true, Extra = Extra.None, Roof = 2 }); sy = Slice(f, a, b, z0, z1 + 1.1f, py, fh, fl, c); if (v != 5) TowerCrown(a, b, z0, z1 + 1.1f, py + fl * fh, v == 1 ? 2 : 0, f);
        }
        else
        {
            a = x0; b = x0 + w * 0.58f; int n = Math.Max(1, (int)MathF.Round((b - a) / f.Bay)); if (c.Extra == Extra.Loggia) { c.Notch = n / 2; c.NotchN = 1; c.NotchD = 1.5f; } sy = Slice(f, a, b, z0, z1, py, fh, fl, c with { Right = true }); if (v is 2 or 4) TowerCrown(a, b, z0, z1, py + fl * fh, v == 4 ? 1 : 3, f);
            var g = f; if (f.Id == Idiom.Panel) (g.Wall, g.Crown) = (f.Crown, f.Wall); else { g.Wall = f.Wall.Mul(0.88f); g.Crown = g.Wall; } int n2 = Math.Max(1, (int)MathF.Round((x1 - b) / f.Bay)); if (c.NotchN > 0) c.Notch = Math.Min(c.Notch, n2 - 1); Slice(g, b, x1, z0 + 1.5f, z1 + 1.2f, py, fh, fl - drop, c with { Left = true, Roof = 1 });
        }
        // name on a vertical sign at the corner and over the entrance
        float bs = MathF.Min(fl * fh * 0.5f, 13f); Push(OnWall(new(a, 0, v % 2 == 1 && w > 20 ? z1 + 1.1f : z1), new(b, 0, v % 2 == 1 && w > 20 ? z1 + 1.1f : z1))); float bxs = b - a - 0.4f; BrandTall(0, bxs, py + (fl - 1) * fh - bs, bs, MathF.Min(bs / 4, 2.2f)); Pop();
        Push(0, 0, zF); float cw = MathF.Min(W * 0.4f, 9.5f); Box(-cw / 2, 4.1f, 0, cw / 2, 4.6f, 4.6f, f.Metal, Side.All & ~Side.Back, Roofing); Push(0, 0, 4.6f); BrandSign(0, 0, 5.2f, 4.6f, 1.15f, 0.05f); Pop(); To = lod & Lod.Near; Box(-cw / 2 - 0.05f, 4.2f, 0, cw / 2 + 0.05f, 4.32f, 4.66f, LampGlow, Side.Front | Side.Left | Side.Right);
        for (int k = -1; k <= 1; k += 2) { BoxC(k * (cw / 2 - 0.4f), 0, 4.1f, 0.6f, 4.1f, 0.6f, stone, Side.Ring); Prop(k * (cw / 2 + 1f), 0.8f, 0, () => { Cyl(0, 0, 0, 0.6f, 0.4f, 0.5f, 8, Black); Dome(0, 0.6f, 0, 0.55f, 1.6f, 7, 3, Hedging); }); } for (int i = 0; i < 6; i++) BoxC(-cw * 0.35f + i % 3 * cw * 0.35f, 4.05f, 1.3f + i / 3 * 1.8f, 0.35f, 0.05f, 0.35f, LampGlow, Side.All); To = lod; Pop();
        Quad(new(-hw, 0.08f, hd - 0.6f), new(hw, 0.08f, hd - 0.6f), new(hw, 0.08f, zF + 1.4f), new(-hw, 0.08f, zF + 1.4f), Setts); Glow(0.4f, 0.7f); for (int k = -1; k <= 1; k += 2) { Planter(k * hw * 0.62f, zF + 0.8f, 4f, 0.9f); PavedTree(k * hw * 0.86f, hd - 1.2f, 5, 8); }
        if (S.Wealth == 3 && z0 > zB + 5) { Rigid(hw * 0.5f, zB + 3f, Fit.RigidTop); Flat(hw * 0.5f - 4, zB + 1.2f, hw * 0.5f + 4, zB + 4.6f, py + 0.25f, PoolWater); Band(Rect(hw * 0.5f - 4, zB + 1.2f, hw * 0.5f + 4, zB + 4.6f), py, py + 0.3f, 0.5f, stone); Warped(); } RearCourt(zB, 1);
    }

    // ------------------------------------------------------------ apartment tower

    void ApartmentTower()
    {
        int floors = BuildingFactory.Floors(S.Look, S.Stage) + 2 * StepUp[Var % 7], v = Var, pf = S.Stage > 3 ? 2 : 1; const float fh = 3.05f, gh = 4.8f; float zF = hd - 1.2f, zB = -hd + (D > 46 ? 12f : MathF.Max(6.3f, D * 0.17f)); Base(Slabs, 0x86827A); MakeLane(zB, 1); var lod = To;
        // base with shops and a lobby from lot line to lot line
        var foot = PickFront(v switch { 0 => Idiom.Loft, 1 => Idiom.Deco, 2 => Idiom.Frame, 3 => Idiom.Chicago, 4 => Idiom.Panel, _ => Idiom.Tenement }); float xl = -hw + W * 0.36f, xr = -hw + W * 0.64f; int k0 = Storefronts(foot, -hw, xl, zB, zF, gh, false, 0); LobbyBase(foot, xl, xr, zB, zF, gh, 0); Storefronts(foot, xr, hw, zB, zF, gh, false, k0);
        Slice(foot, -hw, hw, zB, zF, gh, 3.3f, pf, new Cut { Left = true, Right = true, Roof = -1 }); Gateway(foot, zB, zF, gh, 3.3f, pf); float py = gh + pf * 3.3f; Forecourt(zF, Slabs, 0.7f);
        float tw = MathF.Min(W - 4.4f, 30f), td = MathF.Min(zF - zB - 4.4f, 24f), cz = (zF + zB) / 2, x0 = -tw / 2, x1 = tw / 2, z0 = cz - td / 2, z1 = cz + td / 2; int fl = Math.Max(8, floors - 1 - pf), top = Math.Max(2, fl / 7); float ye = py + fl * fh; Mat glass = M(Tex.Plain, 0x8FA9A8), slab = M(Tex.Plain, 0xB9B6AD); var cut = new Cut { Round = true, NoSills = true, Roof = -1, Rear = true };
        switch (v)
        {
            case 0: // two slabs sliding past each other
                {
                    var f = PickFront(Idiom.Panel); f.Wall = M(Tex.Panel, 0xBEBDB7); f.Crown = f.Wall; var g = PickFront(Idiom.Frame); float xm = x0 + tw * 0.52f; int n = Math.Max(1, (int)MathF.Round((xm - x0) / f.Bay)); Slice(f, x0, xm, z0, z1 - 1.6f, py, fh, fl, cut with { Right = true, Extra = Extra.Balconies }); Belt(Rect(x0, z0, xm, z1 - 1.6f), py + fl / 2 * fh, 0.7f); TowerCrown(x0, xm, z0, z1 - 1.6f, ye, 3, f);
                    n = Math.Max(1, (int)MathF.Round((x1 - xm) / g.Bay)); Slice(g, xm, x1, z0 + 1.6f, z1, py, fh, fl - top - 2, cut with { Left = true, Extra = Extra.Loggia, Notch = n / 2, NotchN = 1, NotchD = 1.6f, Roof = 1 }); break;
                }
            case 1: // brick, stepping back twice under a metal roof
                {
                    var f = PickFront(Idiom.Deco); f.Wall = M(Tex.Brick, R.Pick(PaleBricks), true); f.Crown = f.Wall; int a = fl - 2 * top; int n = Math.Max(1, (int)MathF.Round(tw / f.Bay)); Slice(f, x0, x1, z0, z1, py, fh, a, cut with { Extra = Extra.Loggia, Notch = n / 2 - (n % 2 == 0 ? 1 : 0), NotchN = n % 2 == 0 ? 2 : 1, NotchD = 1.8f }); float y = py + a * fh; Slice(f, x0 + 2.6f, x1 - 2.6f, z0 + 1.6f, z1 - 2.4f, y, fh, top, cut with { Rear = false }); y += top * fh; Slice(f, x0 + 4.8f, x1 - 4.8f, z0 + 3.2f, z1 - 4.4f, y, fh, top, cut with { Rear = false }); TowerCrown(x0 + 4.8f, x1 - 4.8f, z0 + 3.2f, z1 - 4.4f, y + top * fh, 2, f); break;
                }
            case 2: // glass with staggered balcony boxes and a lantern
                {
                    var wall = M(Tex.Panel, 0xB0B1AC); var fp = Chamfer2(x0, z0, x1, z1, 3.4f); var fac = wall.Facade(Fac.TowerGlass, Trim.SpandrelGrey); Walls(fp, py, ye, fac, 2.9f, fl); FlatRoof(fp, ye, 1.2f, RoofLight, wall, slab); Fins(fp, py, ye + 1.2f, 2.9f, 0.14f, 0.1f, M(Tex.Plain, 0x9DA3A5)); Belt(fp, py + (fl * 2 / 3) * fh, 0.8f); Belt(fp, py + fl / 3 * fh, 0.8f);
                    for (int k = 0; k < 2; k++) { Push(k == 0 ? OnWall(new(x0, 0, z1), new(x1 - 3.4f, 0, z1)) : OnWall(new(x1, 0, z0), new(x0, 0, z0))); float len = k == 0 ? tw - 3.4f : tw; int nb = Math.Max(2, (int)(len / 5.8f)); for (int f = 0; f < fl - 1; f++) for (int b = 0; b < nb; b++) if ((f / 3 + b) % 2 == 0) Balcony((b + 0.5f) * len / nb, py + f * fh + 0.05f, 3.6f, 1.5f, slab, glass, true); Pop(); }
                    var fr = PickFront(Idiom.Panel); TowerCrown(x0, x1, z0, z1, ye, 1, fr); break;
                }
            case 3: // chamfered stucco with corner balconies, a slimmer top and a pointed roof
                {
                    var f = PickFront(Idiom.Stucco); var fac = f.Wall.Facade(Fac.TowerPunched, Trim.Stone); var fp = Chamfer(x0, z0, x1, z1, 3.6f); int a = fl - top - 1; float y = py + a * fh; Walls(fp, py, y, fac, 3.2f, a); FlatRoof(fp, y, 1.1f, RoofGravel, f.Wall, f.Trim); To = lod & Lod.Near; for (int k = 3; k < a; k += 6) Band(fp, py + k * fh - 0.15f, py + k * fh + 0.12f, 0.12f, f.Trim); To = lod;
                    for (int e = 0; e < 8; e += 2) { float len = (fp[e + 1] - fp[e]).Length(); Push(OnWall(V3(fp[e]), V3(fp[e + 1]))); BalconyStack(len / 2, len * 0.86f, 1.5f, py + 0.05f, fh, a, slab, f.Trim, false, f.Trim); Pop(); }
                    fp = Chamfer(x0 + 2.4f, z0 + 2.4f, x1 - 2.4f, z1 - 2.4f, 3f); Walls(fp, y, y + (top + 1) * fh, f.Wall.Mul(0.94f).Facade(Fac.TowerFull, Trim.DarkGrey), 3.6f, top + 1); FlatRoof(fp, y + (top + 1) * fh, 0.8f, RoofGravel, f.Wall, f.Trim); TowerCrown(x0 + 2.4f, x1 - 2.4f, z0 + 2.4f, z1 - 2.4f, y + (top + 1) * fh, 2, f); break;
                }
            case 4: // rounded floors with glass rails all round, thinner at the top
                {
                    var wall = M(Tex.Panel, 0x85888B); Round(x0, z0, x1, z1, 4.5f, py, fl - top); float y = py + (fl - top) * fh; Round(x0 + 3, z0 + 2.4f, x1 - 3, z1 - 3f, 3.6f, y, top); var fr = PickFront(Idiom.Frame); TowerCrown(x0 + 3, x1 - 3, z0 + 2.4f, z1 - 3f, y + top * fh, 0, fr); break;
                    void Round(float a, float c, float b, float d, float r, float y0, int n)
                    {
                        var fp = Rounded(a, c, b, d, r, 3); float y1 = y0 + n * fh; Walls(fp, y0, y1, wall.Facade(Fac.TowerFull, Trim.DarkGrey), 3.6f, n); FlatRoof(fp, y1, 1.1f, RoofLight, wall, Conc); To = lod & Lod.Near; var rf = Grow(fp, 1.28f);
                        for (int f = 0; f < n; f++) { float y = y0 + f * fh; Band(fp, y - 0.16f, y + 0.04f, 1.35f, slab); for (int e = 0; e < fp.Length; e++) { var p = rf[e]; var q = rf[(e + 1) % fp.Length]; Quad(V3(p, y + 0.08f), V3(q, y + 0.08f), V3(q, y + 1.05f), V3(p, y + 1.05f), glass); } }
                        To = lod & Lod.Far; Walls(Chamfer(a - 1.35f, c - 1.35f, b + 1.35f, d + 1.35f, 2.6f), y0, y1 - fh + 1.05f, glass.Facade(Fac.BalconyFar, Trim.DarkGrey), 3.6f, n); To = lod;
                    }
                }
            default: // a solid spine between two wings of balconies
                {
                    var f = PickFront(Idiom.Panel); f.Wall = M(Tex.Panel, R.Pick<uint>(0x83898A, 0xA8A193, 0x66716E)); f.Crown = f.Wall; float cw = tw * 0.2f; var spine = R.Pick(M(Tex.Brick, 0x6F4740), M(Tex.Ashlar, 0x8E8678), M(Tex.Panel, 0x4A5560)); int lo = fl - top; Slice(f, x0, -cw / 2, z0, z1, py, fh, lo, cut with { Right = true, Extra = Extra.Balconies, Roof = 2 }); Slice(f, cw / 2, x1, z0 + 1.4f, z1 - 1.4f, py, fh, fl - 1, cut with { Left = true, Extra = Extra.Balconies, Top = Topper.Attic, Rear = false }); var p = Rect(-cw / 2 - 0.02f, z0 - 0.6f, cw / 2 + 0.02f, z1 + 0.9f); Walls(p, py, ye + 4.4f, spine.Facade(Fac.Stairwell, Trim.DarkGrey), cw + 1, fl + 1); FlatRoof(p, ye + 4.4f, 0.5f, Roofing, spine, Conc); Mast(0, ye + 4.4f, cz, 9f); break;
                }
        }
        RoofGarden(-hw + 4.4f, py, zF - 1.8f, 6.4f, 2.4f); if (W > 28) RoofGarden(hw - 4.4f, py, zF - 1.8f, 6.4f, 2.4f); RearCourt(zB, 1);
    }

    // ------------------------------------------------------------ office tower

    void OfficeTower()
    {
        int floors = BuildingFactory.Floors(S.Look, S.Stage) + 2 * StepUp[(Var + 3) % 7], v = Var; const float gh = 7.5f, fh = 3.85f; bool plaza = v is 2 or 4; Base(M(Tex.Ashlar, 0x969186), 0x86827A); var lod = To; Mat steel = M(Tex.Plain, 0x9A9FA2), stone = M(Tex.Ashlar, v == 1 ? 0xA79D8Bu : 0x8C8882u);
        // base: two office floors and tall lobbies from lot line to lot line, unless the tower stands on an open plaza
        float zF = hd - 2f, zB = MathF.Max(-hd + 6.3f, zF - 40f), py = 0; if (!plaza) { MakeLane(zB, 1); var foot = OfficeFront(v switch { 0 => 4, 1 => 3, 3 => 7, _ => 1 }); LobbyBase(foot, -hw, hw, zB, zF, gh - 1.5f, 0); Slice(foot, -hw, hw, zB, zF, gh - 1.5f, fh, 2, new Cut { Left = true, Right = true, Roof = -1 }); Gateway(foot, zB, zF, gh - 1.5f, fh, 2); py = gh - 1.5f + 2 * fh; }
        float tw = MathF.Min(W - (v == 2 ? 10f : plaza ? 5f : 6f), 40f), td = MathF.Min(plaza ? D - (v == 2 ? 14f : 9f) : zF - zB - 5f, 38f), cz = plaza ? hd - 3f - td / 2 - (v == 2 ? 6 : 0) : zF - 3.6f - td / 2, x0 = -tw / 2, x1 = tw / 2, z0 = cz - td / 2, z1 = cz + td / 2; int fl = floors - (plaza ? 1 : 3); float y0 = plaza ? gh : py, H = y0 + fl * fh; var panel = M(Tex.Panel, 0x8F9498);
        switch (v)
        {
            case 0: // chamfered glass, louvred belts, a slimmer top and a tall screen
                {
                    int top = Math.Max(3, fl / 6); float y1 = H - top * fh; var fp = Chamfer(x0, z0, x1, z1, 5f); var t = R.Pick(Trim.SpandrelBlue, Trim.SpandrelGreen, Trim.SpandrelGrey); Walls(fp, y0, y1, panel.Facade(Fac.OfficeCurtain, t), 3f, fl - top); Fins(fp, y0, y1 + 1.2f, 3f, 0.35f, 0.12f, steel); for (int k = 1; k <= 2; k++) Belt(fp, y0 + (fl - top) * k / 3 * fh, fh * 0.9f); FlatRoof(fp, y1, 1.2f, RoofLight, panel, steel);
                    fp = Chamfer(x0 + 2.6f, z0 + 2.6f, x1 - 2.6f, z1 - 2.6f, 4.4f); Walls(fp, y1, H, panel.Facade(Fac.OfficeGlass, t), 3f, top); Walls(fp, H, H + 6f, panel.Facade(Fac.OfficeGlass, Trim.SpandrelGrey), 3f, 1); Fins(fp, y1, H + 6.6f, 3f, 0.35f, 0.12f, steel); Cap(fp, H + 0.3f, RoofLight); InnerScreen(fp, H, 6f); PlantRoom(-6, cz - 5, 6, cz + 5, H + 0.3f); Mast(0, H + 3, cz, 18f); Crest(x0 + 2.6f, x1 - 2.6f, z0 + 2.6f, z1 - 2.6f, H + 3.2f, MathF.Min(tw - 16f, 15f)); break;
                }
            case 1: // stone piers stepping up to a metal pyramid
                {
                    var f = OfficeFront(3); f.Wall = M(Tex.Ashlar, R.Pick<uint>(0xB1A897, 0xA79D8B, 0x9B9180)); f.Crown = f.Wall; float[] cut = { 0, 3.2f, 6.2f, 9f }; int[] part = { (int)(fl * 0.36f), (int)(fl * 0.28f), (int)(fl * 0.2f), 0 }; part[3] = fl - part[0] - part[1] - part[2]; float y = y0, c = 0;
                    for (int i = 0; i < 4; i++) { c = MathF.Min(cut[i], MathF.Min(tw, td) / 2 - 5f); var p = i % 2 == 0 ? Notched(x0 + c, z0 + c, x1 - c, z1 - c, 1.8f) : Rect(x0 + c, z0 + c, x1 - c, z1 - c); float y1 = y + part[i] * fh; Walls(p, y, y1, f.Wall.Facade(Fac.OfficePiers, Trim.SpandrelBronze), 3f, part[i]); Fins(p, y, y1 + 1.6f, 3f, 0.42f, 1.15f, f.Wall); FlatRoof(p, y1, 1.0f, RoofGravel, f.Wall, stone); To = lod & Lod.Near; Band(p, y1 - 1.1f, y1 + 0.1f, 0.3f, f.Wall); To = lod; y = y1; }
                    TowerCrown(x0 + c, x1 - c, z0 + c, z1 - c, y, 2, f); Crest(x0 + c, x1 - c, z0 + c, z1 - c, y - 1.6f, 11f); break;
                }
            case 2: // dark slab on columns over a plaza with a pool of its own
                {
                    var fp = Rect(x0, z0, x1, z1); Walls(Grow(fp, -2.5f), 0, gh, stone.Facade(Fac.Lobby, Trim.Bronze), 3.2f, 1); Cap(fp, gh, ConcDark, true); To = lod & Lod.Near; for (int i = 0; i <= 5; i++) for (int k = 0; k < 2; k++) BoxC(Mathf.Lerp(x0 + 0.6f, x1 - 0.6f, i / 5f), 0, k == 0 ? z1 - 0.6f : z0 + 0.6f, 0.9f, gh, 0.9f, M(Tex.Plain, 0x3A3128), Side.Ring); To = lod;
                    Walls(fp, gh, H, M(Tex.Panel, 0x3A3128).Facade(Fac.OfficeDark, Trim.SpandrelBronze), 3f, fl); Fins(fp, gh, H + 0.6f, 3f, 0.25f, 0.18f, M(Tex.Plain, 0x54432F)); for (int k = 1; k <= 2; k++) Belt(fp, gh + fl * k / 3 * fh, fh * 0.9f); Walls(fp, H, H + 6f, M(Tex.Siding, 0x3E352B)); Cap(fp, H + 6f, Roofing); Top = H + 6; Crest(x0, x1, z0, z1, H + 3f, 15f); Helipad(0, H + 6f, cz, 7f); Prop(-hw * 0.5f, hd - 7f, 0, () => Fountain(3f));
                    var low = Rect(x0 - 3f, z0 - 1.5f, x0 + tw * 0.3f, z0 + 6f); Walls(low, 0, 5f, stone.Facade(Fac.Shopfront, Trim.Bronze), 3.6f, 1); FlatRoof(low, 5f, 0.6f, RoofGravel, stone, DarkSteel); break;
                }
            case 3: // slanted glass crown
                {
                    float rise = td * 0.8f; int fb = fl - (int)(rise * 0.5f / fh); float H1 = y0 + fb * fh; var fp = Rect(x0, z0, x1, z1); Walls(fp, y0, H1, panel.Facade(Fac.OfficeGlass, Trim.SpandrelBlue), 3f, fb); var gm = panel.Facade(Fac.OfficeGlass, Trim.SpandrelBlue); gm.Bay = 3f; gm.Floor = fh; int nb = (int)MathF.Round(tw / 3f), nd = (int)MathF.Round(td / 3f), nf = (int)(rise / fh);
                    Quad(new(x0, H1, z1), new(x1, H1, z1), new(x1, H1 + rise, z0), new(x0, H1 + rise, z0), gm, new(0, 0), new(nb, nf * 1.4f), nb); Quad(new(x1, H1, z0), new(x0, H1, z0), new(x0, H1 + rise, z0), new(x1, H1 + rise, z0), gm, new(0, 0), new(nb, nf), nb); TriFac(new(x1, H1, z1), new(x1, H1, z0), new(x1, H1 + rise, z0), gm, nd, nf, true); TriFac(new(x0, H1, z0), new(x0, H1, z1), new(x0, H1 + rise, z0), gm, nd, nf, false);
                    Fins(fp, y0, H1, 6f, 0.4f, 0.3f, steel); SlabEdges(fp, y0, fh, fb + 1, 1, 0.1f, 0.12f, steel); for (int k = 1; k <= 3; k++) Belt(fp, y0 + fb * k / 4 * fh, fh * 0.8f); Top = H1 + rise; Crest(x0, x1, z0, z1, H1 - 2.6f, 14f); Mast(x0 + 2, H1 + rise, z0 + 0.5f, 12f); break;
                }
            case 4: // rounded and banded on its own plaza, two storeys of lantern on top
                {
                    var fp = Rounded(x0, z0, x1, z1, MathF.Min(tw, td) * 0.3f, 5); var white = M(Tex.Panel, 0xB4B6B2); Walls(fp, 0, gh, stone.Facade(Fac.Lobby, Trim.DarkGrey), 3f, 1); Walls(fp, gh, H, white.Facade(Fac.OfficeRibbon, Trim.DarkGrey), 3f, fl); To = lod & Lod.Near; Band(fp, gh - 0.5f, gh + 0.1f, 0.5f, steel); for (int f = 0; f < fl; f++) { float y = gh + f * fh; Band(fp, y - 0.35f, y + 0.75f, 0.3f, white); } To = lod;
                    Belt(fp, gh + fl / 2 * fh + 0.8f, fh * 0.55f); FlatRoof(fp, H, 1.6f, RoofLight, white, steel); var top = Grow(fp, -4f); Walls(top, H, H + 7.5f, panel.Facade(Fac.OfficeCurtain, Trim.SpandrelGrey), 3f, 2); Cap(top, H + 7.5f, Roofing); Top = H + 7.5f; Crest(x0 + 4, x1 - 4, z0 + 4, z1 - 4, H + 4f, 12f); Mast(0, H + 7.5f, cz, 14f); break;
                }
            default: // two interlocking shafts of different height
                {
                    float xm = tw * 0.12f; int f2 = (int)(fl * 0.7f); float H2 = y0 + f2 * fh; var a = Rect(x0, z0, xm, z1 - 2.5f); var b = Rect(xm - 0.01f, z0 + 2.5f, x1, z1); var ash = M(Tex.Ashlar, 0xA9A396); Walls(a, y0, H, panel.Facade(Fac.OfficeGlass, Trim.SpandrelGreen), 3f, fl); Walls(b, y0, H2, ash.Facade(Fac.OfficeGrid, Trim.DarkGrey), 3f, f2); Fins(a, y0, H + 1.2f, 3f, 0.18f, 0.08f, steel); Fins(b, y0, H2 + 1.2f, 3f, 0.38f, 0.5f, ash); SlabEdges(b, y0, fh, f2 + 1, 1, 0.38f, 0.42f, ash); Belt(a, H2 - fh, fh * 0.9f);
                    FlatRoof(a, H, 1.8f, RoofLight, panel, steel); FlatRoof(b, H2, 1.2f, RoofLight, ash, stone); var fr = OfficeFront(2); TowerCrown(x0, xm, z0, z1 - 2.5f, H, 0, fr); Crest(x0, xm, z0, z1 - 2.5f, H - 1.6f, 13f); RoofGarden((xm + x1) / 2, H2, z1 - 4f, MathF.Min(x1 - xm - 3, 9), 4f); PlantRoom(xm + 3, z0 + 5, x1 - 3, cz, H2); Mast(x0 + 4, H + 4.3f, cz, 18f); break;
                }
        }
        // pavement, trees, what is behind
        float ze = plaza ? v == 2 ? z1 - 2.5f : z1 : zF; if (plaza) { Push(0, 0, ze); To &= Lod.Near; Box(-5f, 4.2f, 0, 5f, 4.55f, 2.6f, DarkSteel, Side.All); BoxC(0, 4.14f, 1.4f, 7.5f, 0.06f, 0.5f, LampCold, Side.All); Box(-3.4f, 0, 0, 3.4f, 4.2f, 0.12f, DarkSteel, Side.Front); Push(0, 0, 0.12f); for (int k = -1; k <= 1; k++) Door(k * 2.1f, 0.08f, 1.7f, 2.8f, 0, Steel, false, true); Pop(); To = lod; Pop(); }
        Quad(new(-hw, 0.078f, hd), new(hw, 0.078f, hd), new(hw, 0.078f, ze), new(-hw, 0.078f, ze), M(Tex.Ashlar, 0x9C978C)); Glow(0.25f, 0.8f); float sx = (hw + x1) / 2; for (int k = -1; k <= 1; k += 2) { if (plaza && hw - x1 > 1.8f) for (float z = -hd + 4; z < hd - 2; z += 7) { PavedTree(k * sx, z, 6, 10); if (z + 5 < hd) Planter(k * sx, z + 3.4f, 1.2f, 2.6f); } Planter(k * hw * 0.62f, hd - 0.9f, 5f, 1.0f); PavedTree(k * hw * 0.62f, hd - 1f, 5, 7); Bench(k * hw * 0.3f, hd - 0.8f, 180); } Bollards(-hw + 1.5f, hw - 1.5f, hd - 0.25f, 2.6f);
        if (plaza) Pave(-hw, -hd, hw, MathF.Max(z0, -hd + 3.4f), Slabs, 0.077f); else RearCourt(zB, 1);
    }
}
