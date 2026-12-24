using System;
using System.Collections.Generic;
using Godot;

namespace CityGame;

// Half office, half warehouse, as in business parks near freeways: glass and planting to the street, truck docks out of the way.
sealed partial class Lot
{
    /// <summary>Floor space of an office warehouse in square metres, and homes drawn on a garden lot: the simulation counts with the same numbers.</summary>
    public float Desks, Store; public int Units;

    /// <summary>How an office front is dressed.</summary>
    struct ParkLook { public Mat Wall, Shed, Accent; public Fac Win; public Trim Frame; public int Kind; }
    ParkLook PickPark(int v)
    {
        var p = new ParkLook { Kind = v % 6 }; switch (p.Kind)
        {
            case 0: p.Wall = M(Tex.Concrete, 0xC2BCAE); p.Shed = M(Tex.Concrete, 0xB6B0A3, true); p.Accent = M(Tex.Plain, 0x2F5F86); p.Win = Fac.OfficeRibbon; p.Frame = Trim.DarkGrey; break;       // pale panels, blue line
            case 1: p.Wall = M(Tex.Panel, 0xC9CBC7); p.Shed = M(Tex.Concrete, 0xBFBCB4, true); p.Accent = M(Tex.Plank, 0x8A6444); p.Win = Fac.TechGlass; p.Frame = Trim.SpandrelGrey; break;          // white and timber
            case 2: p.Wall = M(Tex.Plaster, 0xCDB994); p.Shed = M(Tex.Plaster, 0xC6B697, true); p.Accent = M(Tex.Plain, 0x9A4A2E); p.Win = Fac.OfficePunched; p.Frame = Trim.Bronze; break;            // sand stucco, rust
            case 3: p.Wall = M(Tex.Panel, 0x565E63); p.Shed = M(Tex.Concrete, 0x9CA0A0, true); p.Accent = M(Tex.Plain, 0xC07A2A); p.Win = Fac.OfficeRibbon; p.Frame = Trim.Black; break;                 // graphite and orange
            case 4: p.Wall = M(Tex.Concrete, 0xD0CCC2); p.Shed = M(Tex.Concrete, 0xC4C2BB, true); p.Accent = M(Tex.Plain, 0x3F7A6A); p.Win = Fac.OfficeGrid; p.Frame = Trim.DarkGrey; break;            // light grid, green
            default: p.Wall = M(Tex.Brick, 0x8E6A58); p.Shed = M(Tex.Concrete, 0xB4AA9A, true); p.Accent = M(Tex.Plain, 0x33383B); p.Win = Fac.OfficeRibbon; p.Frame = Trim.DarkGrey; break;          // brick and charcoal
        }
        return p;
    }

    /// <summary>Two-storey office block with a glazed entrance at ex and the name above it. round: which front corner is curved (-1, 0, 1).</summary>
    void OfficeFrontBlock(float x0, float z0, float x1, float z1, float h, float ex, in ParkLook p, int round, float sign)
    {
        var lod = To; Vector2[] fp; if (round == 0) fp = Rect(x0, z0, x1, z1); else { var l = new List<Vector2>(); const float r = 5.5f; if (round < 0) for (int i = 0; i <= 5; i++) { float a = Mathf.DegToRad(-90 + 18 * i); l.Add(new(x0 + r + MathF.Sin(a) * r, z1 - r + MathF.Cos(a) * r)); } else l.Add(new(x0, z1)); if (round > 0) for (int i = 0; i <= 5; i++) { float a = Mathf.DegToRad(18 * i); l.Add(new(x1 - r + MathF.Sin(a) * r, z1 - r + MathF.Cos(a) * r)); } else l.Add(new(x1, z1)); l.Add(new(x1, z0)); l.Add(new(x0, z0)); fp = l.ToArray(); }
        float fh = (h - 0.4f) / 2; Walls(fp, 0, 0.4f, p.Wall.Mul(0.8f)); Walls(fp, 0.4f, h, p.Wall.Facade(p.Win, p.Frame), p.Win == Fac.OfficePunched ? 3.4f : 3f, 2); float par = p.Kind is 0 or 3 ? 1.3f : 0.9f; FlatRoof(fp, h, par, RoofLight, p.Wall, p.Accent.Tex == Tex.Plank ? DarkSteel : p.Accent);
        To = lod & Lod.Near; if (p.Kind is 0 or 3 or 5) Band(fp, h - 0.32f, h - 0.02f, 0.05f, p.Accent, 0, true); if (p.Kind == 1) Fins(fp, 0.4f, h, 3f, 0.55f, 0.07f, p.Accent); if (p.Kind == 2) Band(fp, h + par - 0.25f, h + par + 0.05f, 0.3f, p.Wall.Mul(0.92f), 0.2f); if (p.Kind == 4) SlabEdges(fp, 0.4f, fh, 3, 1, 0.35f, 0.3f, White); To = lod;
        // entrance: a taller glass box with a canopy
        const float ew = 6.4f, ed = 1.3f; Stop(ex - ew / 2 - 0.8f, z1, ex + ew / 2 + 0.8f, z1 + ed + 1.55f); Box(ex - ew / 2 - 0.5f, 0, z1 - 1.5f, ex + ew / 2 + 0.5f, h + par + 0.7f, z1 + ed - 0.35f, p.Accent, Side.Ring | Side.Top); Push(0, 0, z1 + ed - 0.35f); var g = M(Tex.Panel, 0x8F9498).Facade(Fac.OfficeGlass, Trim.SpandrelGrey); g.Bay = ew / 4; g.Floor = fh; Box(ex - ew / 2, 0, 0, ex + ew / 2, h - 0.9f, 0.35f, DarkSteel, Side.Left | Side.Right | Side.Top);
        Quad(new(ex - ew / 2, 0, 0.35f), new(ex + ew / 2, 0, 0.35f), new(ex + ew / 2, h - 0.9f, 0.35f), new(ex - ew / 2, h - 0.9f, 0.35f), g, new(0, 0), new(4, (h - 0.9f) / fh), 0); if (sign > 0) BrandLetters(0, ex, h + par - 0.1f, MathF.Min(sign, ew), 0.02f, p.Accent, Trim.White);
        Box(ex - ew / 2 - 1.2f, 3.05f, 0, ex + ew / 2 + 1.2f, 3.35f, 2.1f, p.Kind == 1 ? White : DarkSteel, Side.All & ~Side.Back); To = lod & Lod.Near; Push(0, 0, 0.36f); Door(ex, 0.09f, 2.8f, 2.6f, 0, DarkSteel, false, true); Pop(); for (int k = -1; k <= 1; k += 2) { BoxC(ex + k * (ew / 2 + 0.7f), 0, 1.8f, 0.18f, 3.05f, 0.18f, Steel, Side.Ring); BoxC(ex + k * 1.8f, 3f, 1.4f, 1.4f, 0.06f, 0.3f, LampCold, Side.Bottom | Side.Front); } Pop(); To = lod; Top = MathF.Max(Top, h + par + 0.7f);
        for (int i = 0; i < Math.Max(2, (int)((x1 - x0) / 11)); i++) AcUnit(Mathf.Lerp(x0 + 3, x1 - 3, (i + 0.5f) / Math.Max(2, (int)((x1 - x0) / 11))), h, (z0 + z1) / 2 + (i % 2 - 0.5f) * 2, 2.4f, 1.2f, 1.6f);
    }

    /// <summary>Tilt-up shed: concrete panels with joints, a band under the parapet, skylights and fans on the roof.</summary>
    void PanelShed(float x0, float z0, float x1, float z1, float h, in ParkLook p)
    {
        var lod = To; var fp = Rect(x0, z0, x1, z1); Walls(fp, 0, h, p.Shed.Facade(Fac.Clerestory, Trim.Grey), 3.9f, 1); FlatRoof(fp, h, 0.9f, RoofLight, p.Shed, p.Accent.Tex == Tex.Plank ? DarkSteel : p.Accent); To = lod & Lod.Near; Fins(fp, 0, h + 0.85f, 7.8f, 0.05f, 0.1f, p.Shed.Mul(0.72f)); Band(fp, h * 0.52f, h * 0.52f + 0.22f, 0.04f, p.Shed.Mul(0.8f), 0, false); To = lod;
        int nx = Math.Max(2, (int)((x1 - x0) / 8f)), nz = Math.Max(1, (int)((z1 - z0) / 9f)); for (int i = 0; i < nx; i++) for (int j = 0; j < nz; j++) { float x = Mathf.Lerp(x0, x1, (i + 0.5f) / nx), z = Mathf.Lerp(z0, z1, (j + 0.5f) / nz); if ((i + j) % 3 == 2) AcUnit(x, h, z, 2.8f, 1.5f, 1.9f); else Skylight(x, h, z); }
    }

    /// <summary>Dock doors along a wall frame from a to b with a drive-in door at the end, bumper posts and a canopy. Returns the middle of each dock.</summary>
    List<float> DockWall(float a, float b, float h, in ParkLook p, bool driveIn)
    {
        var at = new List<float>(); float e = driveIn && b - a > 10 ? b - 5f : b; int n = Math.Max(1, (int)((e - a) / 4.1f)); for (int i = 0; i < n; i++) { float x = a + (i + 0.5f) * (e - a) / n; Dock(x, i + 1, 0xA9B0B2); at.Add(x); } if (e < b) { RollDoor(b - 4.4f, b - 0.6f, 0.08f, MathF.Min(4.4f, h - 1.6f), 0x8A9094); Digits(n + 1, b - 2.5f, MathF.Min(4.4f, h - 1.6f) + 0.75f, 0.7f, 0.04f); }
        var s = To; To &= Lod.Near; Box(a + 0.2f, 5.35f, 0, e - 0.2f, 5.55f, 1.6f, DarkSteel, Side.All & ~Side.Back); for (int i = 0; i <= n; i++) { float x = a + i * (e - a) / n; Bar(new(Math.Clamp(x, a + 0.3f, e - 0.3f), 5.5f, 1.5f), new(Math.Clamp(x, a + 0.3f, e - 0.3f), 6.6f, 0.02f), 0.05f, 0.05f, DarkSteel); } To = s; return at;
    }

    void OfficeWarehouse()
    {
        int v = Var, size = S.Stage < 3 ? 0 : S.Stage < 6 ? 1 : 2; float k = (v + v / 3) % 2 == 0 ? 1 : -1; bool beside = v % 3 == 1; Base(Lawn, 0x7E7A70); var p = PickPark(v); var lod = To; float X_(float x) => k * x; void PaveX(float a, float z0, float b, float z1, Mat m, float y) => Pave(MathF.Min(X_(a), X_(b)), z0, MathF.Max(X_(a), X_(b)), z1, m, y); // x counted towards the truck court
        var yard = M(Tex.Concrete, 0x8A8882); uint[] boxes = { 0xC9CAC6, 0xC9CAC6, 0xBFC0BC, 0x4F6F8A, 0x9A4A3C }; const float oh = 8.2f; float sh = 8.4f + size * 1.3f, z2 = hd - 2.6f; // z2: back edge of the planting along the street

        // walls first: where the office, the shed and the court are
        float cw, bx0, bx1, zf, zs, zb, gate;
        if (!beside)
        {
            // office across the front, shed behind it, docks on the side
            cw = Math.Clamp(W * 0.4f, 21.5f, 27f); bx0 = -hw + 2.4f; bx1 = hw - cw; zf = hd - 15.2f; float od = 9.6f; zs = zf - od; zb = -hd + 2.2f; float a = MathF.Min(X_(bx0), X_(bx1)), b = MathF.Max(X_(bx0), X_(bx1)); Rigid((a + b) / 2, (zf + zb) / 2); PanelShed(a + 0.3f, zb, b - 0.3f, zs + 0.2f, sh, p); OfficeFrontBlock(a, zs, b, zf, oh, X_(Mathf.Lerp(bx0, bx1, v == 0 ? 0.76f : v == 2 ? 0.5f : 0.28f)), p, v == 3 ? (int)k : 0, 5.4f); Desks = 2 * (b - a) * od; Store = (b - a - 0.6f) * (zs - zb);
            float len = zs - zb, wx = X_(bx1 - 0.3f); Push(k > 0 ? OnWall(new(wx, 0, zs), new(wx, 0, zb)) : OnWall(new(wx, 0, zb), new(wx, 0, zs))); var docks = DockWall(1f, len - 0.8f, sh, p, len > 17); Pop(); BrandWall(k, wx, zs, zb, sh);
            Warped(); PaveX(bx1 - 0.2f, -hd + 1.6f, hw - 1f, z2, Tarmac, 0.0745f); PaveX(bx1 - 0.2f, zb + 0.5f, bx1 + 14.2f, zs, yard, 0.0755f); for (int i = 0; i < docks.Count; i++) if ((i * 5 + v) % 4 != 1) { float z = k > 0 ? zs - docks[i] : zb + docks[i]; Trailer(X_(bx1 + 6.6f), z, k * 90, boxes[(i + v) % boxes.Length]); }
            gate = hw - cw / 2 - 1.2f; float fz = zs + 3.2f; FenceSteel(X_(bx1 + 0.4f), fz, X_(gate - 4.6f), fz, 2.2f, 0x5E6669, 0.4f); FenceSteel(X_(gate + 4.6f), fz, X_(hw - 0.8f), fz, 2.2f, 0x5E6669, 0.4f); FenceSteel(X_(hw - 0.8f), fz, X_(hw - 0.8f), -hd + 1.2f, 2.2f, 0x5E6669, 0.4f); FenceSteel(X_(hw - 0.8f), -hd + 1.2f, X_(bx1 + 0.4f), -hd + 1.2f, 2.2f, 0x5E6669, 0.4f);
            float ox = hw - 3f; if (cw > 24.5f) { Trailer(X_(ox - 0.2f), zb + 8f, 180, boxes[(v + 1) % 5]); Container(X_(ox), zs - 1f, 0, 0x3E5F78); } else { Container(X_(ox), zb + 4f, 0, 0x8E4B3D); Pallets(X_(ox) - 1.5f, zb + 9f, 4); }
            for (float z = fz + 2; z < z2 - 1; z += 5) Tree(X_(hw - 0.9f), z, 4.5f, 7); Dumpster(X_(bx1 + 1.6f), zb - 0.4f, 0); YardLamp(X_(hw - 1.6f), (zs + zb) / 2, k > 0 ? 180 : 0, 9, 1); YardLamp(X_(hw - 1.6f), fz + 2.5f, k > 0 ? 180 : 0, 8, 1);
        }
        else
        {
            // office at one front corner, docks beside it behind a deep apron
            float wd = Math.Clamp(D * 0.44f, 17.5f, 21.5f), ow = Math.Clamp(W * 0.42f, 19f, 34f); zb = -hd + 2.2f; zs = zb + wd; zf = zs + 4.6f; bx0 = -hw + 2.4f; bx1 = bx0 + ow; float a = MathF.Min(X_(bx0), X_(bx1)), b = MathF.Max(X_(bx0), X_(bx1)), e = X_(hw - 2.4f), od = 11.5f; cw = hw - bx1;
            float sx0 = MathF.Min(X_(bx0 + 0.4f), e), sx1 = MathF.Max(X_(bx0 + 0.4f), e); Rigid((sx0 + sx1) / 2, (zs + zb) / 2); PanelShed(sx0, zb, sx1, zs, sh, p); OfficeFrontBlock(a, zf - od, b, zf, oh, X_(Mathf.Lerp(bx0, bx1, v == 1 ? 0.62f : 0.4f)), p, v == 4 ? (int)-k : 0, 5.4f); Desks = 2 * ow * od; Store = (sx1 - sx0) * wd - ow * (od - 4.6f);
            float d0 = MathF.Min(X_(bx1 + 1.2f), e), d1 = MathF.Max(X_(bx1 + 1.2f), e); Push(OnWall(new(d0, 0, zs), new(d1, 0, zs))); var docks = DockWall(0.4f, d1 - d0 - 0.6f, sh, p, d1 - d0 > 18); BrandSign(0, (d1 - d0) * 0.5f, sh - 1.05f, 6.4f, 1.6f, 0.08f); Pop();
            Warped(); PaveX(bx1 + 0.2f, zs, hw - 1f, z2, Tarmac, 0.0745f); PaveX(bx1 + 0.4f, zs, hw - 1.4f, zs + 14f, yard, 0.0755f); gate = Math.Clamp((bx1 + hw) / 2 - 2f, bx1 + 6f, hw - 7f); for (int i = 0; i < docks.Count; i++) if ((i * 5 + v) % 4 != 1 && k * (d0 + docks[i]) > gate + 4.4f) Trailer(d0 + docks[i], zs + 6.9f, 0, boxes[(i + v) % boxes.Length]); // staff cars pass the docks next to the office
           
            FenceSteel(X_(hw - 0.8f), z2 - 0.3f, X_(hw - 0.8f), -hd + 0.8f, 2.2f, 0x5E6669, 0.4f); FenceSteel(X_(hw - 0.8f), -hd + 0.8f, X_(-hw + 0.8f), -hd + 0.8f, 2.2f, 0x5E6669, 0.4f); for (float z = zb + 3; z < z2 - 2; z += 6) Tree(X_(-hw + 1.1f), z, 5, 8); YardLamp(X_(hw - 1.4f), zs + 9f, k > 0 ? 180 : 0, 9, 1); YardLamp(X_(bx1 + 1f), z2 - 1f, 90, 8, 1); Container(X_(hw - 2.8f), z2 - 4.4f, 0, 0x3E5F78); Pallets(X_(bx1 + 2.4f) - 1.4f, zf + 1f, 3); Dumpster(X_(hw - 2f), zs + 2f, k > 0 ? -90 : 90);
        }

        // one gate for everybody, staff cars in front of the office, a walk and planting along the glass
        PaveX(gate - 4.4f, z2, gate + 4.4f, hd, Tarmac, 0.0745f); PaveX(-hw + 1.4f, zf + 2.4f, bx1 + 0.2f, z2, Tarmac, 0.074f); float r0 = MathF.Min(X_(-hw + 1.6f), X_(bx1 - 0.7f)), r1 = MathF.Max(X_(-hw + 1.6f), X_(bx1 - 0.7f)); Bays(r0, z2 - 5.2f, r1, z2 - 0.1f, false, 1); float za = MathF.Max(z2 - 7.7f, (zf + 2.5f + z2 - 5.2f) / 2); Route((X_(gate), hd), (X_(gate), za), (X_(-hw + 3f), za));
        PaveX(bx0 - 0.6f, zf + 0.95f, bx1, zf + 2.5f, Slabs, 0.09f); float ent = X_(beside ? Mathf.Lerp(bx0, bx1, v == 1 ? 0.62f : 0.4f) : Mathf.Lerp(bx0, bx1, v == 0 ? 0.76f : v == 2 ? 0.5f : 0.28f)); Pave(ent - 3f, zf + 0.4f, ent + 3f, zf + 2.5f, Slabs, 0.092f); float l0 = MathF.Min(X_(bx0), X_(bx1)), l1 = MathF.Max(X_(bx0), X_(bx1)); PlantBedRow(l0, ent - 4.4f, zf + 0.55f); PlantBedRow(ent + 4.4f, l1, zf + 0.55f);
        void Edge(float a, float b) { float q0 = MathF.Min(X_(a), X_(b)), q1 = MathF.Max(X_(a), X_(b)); if (q1 - q0 < 2) return; Hedge(q0 + 0.4f, z2 + 0.6f, q1 - 0.4f, z2 + 0.6f, 0.8f, 0.8f); for (float x = q0 + 2.4f; x < q1 - 1.6f; x += 7.2f) Tree(x, hd - 1f, 5.5f, 9); } Edge(-hw + 0.6f, gate - 4.8f); Edge(gate + 4.8f, hw - 0.6f); StreetSign(X_(gate - 7.4f), hd - 1.2f, 4, 1.7f);
        // a terrace for lunch on the quiet side, bicycles, chargers
        if (!beside) for (int i = 0; i < 3; i++) Tree(X_(-hw + 1.1f), Mathf.Lerp(zb + 3, zf - 3, i / 2f), 5, 8);
        TableSet(X_(bx0 + 2.4f), zf + 1.9f, true, 0xD8D5CC); if (l1 - l0 > 24) TableSet(X_(bx0 + 5.4f), zf + 1.9f, true, 0xD8D5CC); BikeRack(ent + (ent > (l0 + l1) / 2 ? -5.6f : 5.6f), zf + 1.8f, 0, 6); for (int i = 0; i < 2; i++) EvPost(X_(-hw + 1.6f + 2.6f * (i * 2 + 1)), z2 + 0.15f, 180); LampPost((r0 + r1) / 2, z2 + 0.2f, 5.5f, true, 0x5A5F62); if (r1 - r0 > 30) { LampPost(r0 + 4, z2 + 0.2f, 5.5f, true, 0x5A5F62); LampPost(r1 - 4, z2 + 0.2f, 5.5f, true, 0x5A5F62); }
        void BrandWall(float side, float x, float z0, float z1, float h) { Push(side > 0 ? OnWall(new(x, 0, z0), new(x, 0, z1)) : OnWall(new(x, 0, z1), new(x, 0, z0))); BrandSign(0, (z0 - z1) * 0.5f, h - 1.0f, 5.2f, 1.3f, 0.08f); Pop(); }
    }
}
