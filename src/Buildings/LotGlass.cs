using System;
using System.Collections.Generic;
using Godot;

namespace CityGame;

/// <summary>Modern glass towers with outlines of their own. They stand only in the circle of a Main downtown (Building.Core); height and size are those of the type they are drawn for, so nothing in the equations knows about them.</summary>
sealed partial class Lot
{
    /// <summary>How many different outlines there are.</summary>
    internal const int GlassKinds = 8;

    void GlassTower()
    {
        bool home = S.Look == Look.ApartmentTower; int v = S.Seed % GlassKinds, floors = BuildingFactory.Floors(S.Look, S.Stage) + 2 * StepUp[(v + 3) % 7]; const float gh = 5.6f, pf = 3.8f; float fh = home ? 3.05f : 3.85f;
        float zF = hd - 1.8f, zB = MathF.Max(-hd + 6.3f, zF - 36f); Base(M(Tex.Ashlar, 0x969186), 0x86827A); MakeLane(zB, 1); var lod = To;
        var foot = OfficeFront(v % 2 == 0 ? 7 : 4); LobbyBase(foot, -hw, hw, zB, zF, gh, 0); Slice(foot, -hw, hw, zB, zF, gh, pf, 1, new Cut { Left = true, Right = true, Roof = -1 }); Gateway(foot, zB, zF, gh, pf, 1);
        float py = gh + pf, tw = MathF.Min(W - 4.6f, 36f), td = MathF.Min(zF - zB - 4.4f, 30f), z1 = zF - 2.6f, z0 = z1 - td, x0 = -tw / 2, x1 = tw / 2, cz = (z0 + z1) / 2; int fl = Math.Max(8, floors - 2); float H = py + fl * fh;
        Mat steel = M(Tex.Plain, 0x9A9FA2), white = M(Tex.Plain, 0xD3D6D6), panel = M(Tex.Panel, 0x8F9498);
        Mat clear = panel.Facade(home ? Fac.TowerGlass : Fac.OfficeGlass, Trim.SpandrelGrey), blue = panel.Facade(Fac.GlassDeep, Trim.SpandrelBlue), gold = panel.Facade(Fac.GlassWarm, Trim.SpandrelGrey), green = panel.Facade(home ? Fac.TowerGlass : Fac.OfficeCurtain, Trim.SpandrelGreen), dark = panel.Facade(Fac.OfficeDark, Trim.SpandrelBlack);
        switch (v)
        {
            case 0: // every three floors turn a little further
            {
                float r = MathF.Min(tw, td) * 0.415f; int parts = Math.Max(3, fl / 3); float y = py; int left = fl;
                for (int k = 0; k < parts; k++) { int n = left / (parts - k); left -= n; var p = Turn(Rounded(-r, -r, r, r, r * 0.34f, 2), 62f * k / (parts - 1), 0, cz); float ye = y + n * fh; Walls(p, y, ye, blue, 3f, n); if (k > 0) Cap(p, y, white, true); if (k < parts - 1) Cap(p, ye, white); To = lod & Lod.Near; Band(p, ye - 0.3f, ye, 0.22f, white); To = lod; if (k == parts - 1) { FlatRoof(p, ye, 1.6f, RoofLight, white, steel); PlantRoom(-r * 0.4f, cz - r * 0.35f, r * 0.4f, cz + r * 0.35f, ye); Mast(0, ye + 3.1f, cz, 13f); } y = ye; }
                break;
            }
            case 1: // a crystal: a square that turns into another one by eight long triangles
            {
                float a = tw / 2, b = td / 2, m = MathF.Min(a, b), f = 0.72f; int body = (int)(fl * 0.12f); float yb = py + body * fh, s = H - yb; Walls(Rect(x0, z0, x1, z1), py, yb, clear, 3f, body);
                Vector3[] low = { new(x0, yb, z1), new(x1, yb, z1), new(x1, yb, z0), new(x0, yb, z0) }, up = { new(0, H, cz + m * f), new(m * f, H, cz), new(0, H, cz - m * f), new(-m * f, H, cz) }; var g = clear; g.Bay = 3f; g.Floor = fh; var g2 = blue; g2.Bay = 3f; g2.Floor = fh; float nf = fl - body;
                for (int i = 0; i < 4; i++) { int j = (i + 1) % 4; float w = (low[j] - low[i]).Length() / 3f, t = (up[j] - up[i]).Length() / 3f; Facet(low[i], low[j], up[i], new(0, 0), new(w, 0), new(w / 2, nf), g); Facet(low[j], up[j], up[i], new(t / 2, 0), new(t, nf), new(0, nf), g2); }
                To = lod & Lod.Near; for (int i = 0; i < 4; i++) { Bar(low[i], up[i], 0.3f, 0.3f, steel); Bar(low[(i + 1) % 4], up[i], 0.3f, 0.3f, steel); } To = lod; var top = new Vector2[] { new(0, cz + m * f), new(m * f, cz), new(0, cz - m * f), new(-m * f, cz) }; FlatRoof(top, H, 1.8f, RoofLight, panel, steel); Mast(0, H, cz, 20f); break;
            }
            case 2: // a sail: curved front and back, falling in steps to one side
            {
                const int cols = 6; float bulge = td * 0.5f; float Half(float x) { float t = x / (tw / 2); return MathF.Max(1.6f, bulge * (1 - 0.72f * t * t)); }
                for (int i = 0; i < cols; i++)
                {
                    float a = x0 + tw * i / cols, b = x0 + tw * (i + 1) / cols, t = i / (cols - 1f); int n = Math.Max(3, (int)MathF.Round(fl * (1 - 0.46f * t * t - 0.04f * t))); float ye = py + n * fh; var p = new Vector2[] { new(a, cz + Half(a)), new(b, cz + Half(b)), new(b, cz - Half(b)), new(a, cz - Half(a)) };
                    Walls(p, py, ye, i % 2 == 0 ? green : clear, 3f, n); FlatRoof(p, ye, 1.1f, RoofLight, white, steel); To = lod & Lod.Near; for (int k = 0; k < 2; k++) { float z = k == 0 ? cz + Half(a) : cz - Half(a); BoxC(a, py, z, 0.34f, ye - py + 1.8f, 0.7f, white, Side.Ring | Side.Top); } To = lod;
                }
                float mast = cz; BoxC(x0 + 0.5f, py, mast, 1f, fl * fh + 9f, 2 * Half(x0) + 1.4f, white, Side.Ring | Side.Top); Top = MathF.Max(Top, H + 9f); break;
            }
            case 3: // glass boxes pushed to and fro, with a dark floor between them
            {
                float w = tw * 0.80f, dz = td * 0.86f, y = py; int left = fl; float[] part = { 0.30f, 0.27f, 0.25f, 0 }, off = { -1, 0.75f, -0.35f, 1 }, lean = { 1, -0.7f, 0.8f, -1 };
                for (int k = 0; k < 4; k++)
                {
                    int n = k == 3 ? left : Math.Max(2, (int)(fl * part[k])); left -= n; float cx = off[k] * (tw - w) / 2, c = cz + lean[k] * (td - dz) / 2; var p = Rect(cx - w / 2, c - dz / 2, cx + w / 2, c + dz / 2); int neck = k < 3 && n > 2 ? 1 : 0; float ye = y + (n - neck) * fh; Walls(p, y, ye, k % 2 == 0 ? clear : blue, 3f, n - neck); if (k > 0) Cap(p, y, white, true); FlatRoof(p, ye, 1.1f, k == 3 ? RoofLight : Slabs, white, steel);
                    Fins(p, y, ye, 3f, 0.24f, 0.1f, steel); To = lod & Lod.Near; Band(p, y, y + 0.45f, 0.16f, white); To = lod; if (neck > 0) Walls(Rect(MathF.Max(cx - w / 2, off[k + 1] * (tw - w) / 2 - w / 2) + 1.4f, cz - dz / 2 + 1.8f, MathF.Min(cx + w / 2, off[k + 1] * (tw - w) / 2 + w / 2) - 1.4f, cz + dz / 2 - 1.8f), ye, ye + fh, dark, 3f, 1); y = ye + neck * fh; if (k == 3) { PlantRoom(cx - w * 0.25f, c - dz * 0.2f, cx + w * 0.25f, c + dz * 0.2f, ye); if (!home) Crest(cx - w / 2, cx + w / 2, c - dz / 2, c + dz / 2, ye - 0.6f, 9f); }
                }
                break;
            }
            case 4: // two slim towers holding hands
            {
                float w = tw * 0.38f; int f2 = (int)(fl * 0.84f), at = (int)(fl * 0.56f); float y2 = py + f2 * fh, yb = py + at * fh; var a = Rect(x0, z0 + td * 0.08f, x0 + w, z1); var b = Rect(x1 - w, z0, x1, z1 - td * 0.08f); Walls(a, py, H, clear, 3f, fl); Walls(b, py, y2, green, 3f, f2); Fins(a, py, H + 2.4f, 3f, 0.3f, 0.12f, steel); Fins(b, py, y2 + 2.4f, 3f, 0.3f, 0.12f, steel);
                FlatRoof(a, H, 2.4f, RoofLight, panel, steel); FlatRoof(b, y2, 2.4f, RoofLight, panel, steel); var br = Rect(x0 + w - 0.02f, cz - td * 0.2f, x1 - w + 0.02f, cz + td * 0.2f); Walls(br, yb, yb + 3 * fh, blue, 3f, 3); Cap(br, yb, white, true); FlatRoof(br, yb + 3 * fh, 1.2f, Slabs, white, steel); To = lod & Lod.Near; for (int k = -1; k <= 1; k += 2) { Bar(new(x0 + w, yb - 2 * fh, cz + k * td * 0.16f), new(0, yb, cz + k * td * 0.16f), 0.5f, 0.5f, white); Bar(new(x1 - w, yb - 2 * fh, cz + k * td * 0.16f), new(0, yb, cz + k * td * 0.16f), 0.5f, 0.5f, white); } To = lod;
                Mast(x0 + w / 2, H, cz, 15f); PlantRoom(x1 - w + 1.5f, cz - 3, x1 - 1.5f, cz + 3, y2); break;
            }
            case 5: // deep blue glass inside a net of white steel
            {
                float c = MathF.Min(tw, td) * 0.14f; var p = Chamfer(x0, z0, x1, z1, c); Walls(p, py, H, blue, 3f, fl); FlatRoof(p, H, 3.2f, RoofLight, white, white); InnerScreen(p, H, 3.2f); int rows = Math.Max(2, (int)MathF.Round(fl / 5f)); float step = (H - py) / rows;
                for (int e = 0; e < p.Length; e++) { Vector2 a = p[e], b = p[(e + 1) % p.Length]; float len = (b - a).Length(); if (len < 6) continue; var u = (b - a) / len; var o = new Vector2(-u.Y, u.X); if (o.Dot(a - new Vector2(0, cz)) < 0) o = -o; int n = Math.Max(1, (int)MathF.Round(len / 11f)); float bay = len / n; for (int k = 0; k < rows; k++) for (int i = 0; i < n; i++) { float t = i * bay, y = py + k * step; Strut(a + u * t, y, a + u * (t + bay), y + step); Strut(a + u * (t + bay), y, a + u * t, y + step); } void Strut(Vector2 q, float ya, Vector2 r, float yb) { q += o * 0.28f; r += o * 0.28f; Vector3 s = V3(q, ya), t = V3(r, yb), side = new Vector3(u.X, 0, u.Y) * 0.55f; if (yb < ya) (s, t) = (t, s); Quad(s - side, s + side, t + side, t - side, white); var l = To; To &= Lod.Near; Quad(s + side, s - side, t - side, t + side, white); To = l; } }
                PlantRoom(-tw * 0.22f, cz - td * 0.2f, tw * 0.22f, cz + td * 0.2f, H); Mast(0, H + 3, cz, 14f); break;
            }
            case 6: // a gate in the sky: the body opens near the top and closes again
            {
                int low = (int)(fl * 0.56f), open = (int)(fl * 0.27f), cap = fl - low - open; float ya = py + low * fh, yb = ya + open * fh, w = tw * 0.27f; var p = Rect(x0, z0 + td * 0.1f, x1, z1 - td * 0.04f); float a = z0 + td * 0.1f, b = z1 - td * 0.04f; Walls(p, py, ya, gold, 3f, low); Cap(p, ya, Slabs); Walls(Rect(x0, a, x0 + w, b), ya, yb, gold, 3f, open); Walls(Rect(x1 - w, a, x1, b), ya, yb, gold, 3f, open); Walls(p, yb, H, gold, 3f, cap); Cap(p, yb, white, true); FlatRoof(p, H, 1.6f, RoofLight, panel, steel); Fins(p, py, ya, 3f, 0.26f, 0.14f, M(Tex.Plain, 0x6B5535)); Fins(p, yb, H + 1.6f, 3f, 0.26f, 0.14f, M(Tex.Plain, 0x6B5535));
                for (int k = 0; k < 2; k++) { float z = k == 0 ? b + 0.12f : a - 0.12f; BoxC(x0 + w, ya, z, 0.7f, yb - ya, 0.5f, white, Side.Ring); BoxC(x1 - w, ya, z, 0.7f, yb - ya, 0.5f, white, Side.Ring); BoxC(0, ya - 0.4f, z, tw - 2 * w + 0.7f, 0.7f, 0.5f, white, Side.All); BoxC(0, yb - 0.3f, z, tw - 2 * w + 0.7f, 0.7f, 0.5f, white, Side.All); } RoofGarden(0, ya, (a + b) / 2, MathF.Min(tw - 2 * w - 2, 9f), 4f); PlantRoom(-tw * 0.2f, (a + b) / 2 - 3, tw * 0.2f, (a + b) / 2 + 3, H); if (!home) Crest(x0, x1, a, b, H - 0.8f, 10f); break;
            }
            default: // round, with terraces that climb around the top like stairs
            {
                float r = MathF.Min(tw, td) / 2; const int seg = 20; int body = (int)(fl * 0.62f), rest = fl - body; float y = py + body * fh; var full = new Vector2[seg]; for (int i = 0; i < seg; i++) full[i] = At(i); Walls(full, py, y, green, 3f, body); FlatRoof(full, y, 1.1f, Slabs, white, steel); To = lod & Lod.Near; for (int k = 4; k < body; k += 4) Band(full, py + k * fh - 0.2f, py + k * fh + 0.2f, 0.25f, white); To = lod; const int steps = 4; int gone = 0;
                for (int k = 0; k < steps; k++) { int n = k == steps - 1 ? rest - gone : rest / steps; gone += n; int from = (k + 1) * seg / (steps + 1); var l = new List<Vector2> { new(0, cz) }; for (int i = from; i <= seg; i++) l.Add(At(i)); var p = l.ToArray(); float ye = y + n * fh; Walls(p, y, ye, k % 2 == 0 ? clear : green, 3f, n); FlatRoof(p, ye, 1.1f, k == steps - 1 ? RoofLight : Slabs, white, steel); y = ye; }
                Mast(0, y, cz, 16f); break; Vector2 At(int i) { float t = i * MathF.Tau / seg; return new(MathF.Sin(t) * r, cz + MathF.Cos(t) * r); }
            }
        }
        if (W > 28) RoofGarden(-hw + 5, py, zF - 1.4f, 7f, 2f); Plaza(zF, 0, 0x9C978C); Bollards(-hw + 1.5f, hw - 1.5f, hd - 0.25f, 2.6f); RearCourt(zB, 1);
    }

    /// <summary>A footprint around the origin, turned by some degrees and put at x, z.</summary>
    static Vector2[] Turn(Vector2[] p, float deg, float x, float z) { var (s, c) = MathF.SinCos(Mathf.DegToRad(deg)); var o = new Vector2[p.Length]; for (int i = 0; i < p.Length; i++) o[i] = new(p[i].X * c + p[i].Y * s + x, p[i].Y * c - p[i].X * s + z); return o; }

    /// <summary>A leaning triangle of facade, with the place of each corner in the grid of windows.</summary>
    void Facet(Vector3 a, Vector3 b, Vector3 c, Vector2 ga, Vector2 gb, Vector2 gc, in Mat m)
    {
        a = X * a; b = X * b; c = X * c; var n = (b - a).Cross(c - a).Normalized(); for (int l = 0; l < 2; l++) { if ((To & (Lod)(1 << l)) == 0) continue; var buf = l == 0 ? Near : Far; int i = Vert(buf, a, n, AutoUv(a, n), ga, m, 1, 0); Vert(buf, b, n, AutoUv(b, n), gb, m, 1, 0); Vert(buf, c, n, AutoUv(c, n), gc, m, 1, 0); buf.Tri(i, i + 1, i + 2); }
    }
}