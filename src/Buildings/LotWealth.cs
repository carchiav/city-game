using System;
using System.Collections.Generic;
using Godot;

namespace CityGame;

// What the wealth of an area does to homes and small shops of the low and medium zones, on top of the materials each of them picks: fences, gardens, what stands about, windows and roofs.
sealed partial class Lot
{
    /// <summary>Off for pictures and tests that want the plain buildings.</summary>
    internal static bool NoStanding;
    static bool Lived(Look l) => l is Look.CottageLow or Look.SmallHouse or Look.House or Look.Duplex or Look.Triplex or Look.Fourplex or Look.CottageCourt or Look.GardenApartment or Look.RowHouse or Look.CourtyardApartment or Look.WalkUp or Look.LiveWork or Look.ShopSmall or Look.MixedUse;
    bool Shabby => !NoStanding && S.Wealth == 1 && Lived(S.Look); bool Smart => !NoStanding && S.Wealth == 3 && Lived(S.Look);
    readonly List<(float a, float b)> _mouths = new(); bool _fenced, _stiff; /* a drive here keeps its width when the lot is bent, so what stands beside it has to do the same */ float _face = -999, _faceA = 999, _faceB = -999, _eaves; Rng _q; bool _drawn; /* chances of its own, so the building itself stays the one it was */

    /// <summary>A path or drive that reaches the street: no fence there.</summary>
    void Mouth(float x0, float x1, float z) { if (z < hd - 0.7f || !Lived(S.Look)) return; float a = (X * new Vector3(x0, 0, z)).X, b = (X * new Vector3(x1, 0, z)).X; _mouths.Add((MathF.Min(a, b), MathF.Max(a, b))); if (_snug && MathF.Abs(b - a) > 2.4f) _stiff = true; }
    void Fenced(float az, float bz) { if (MathF.Min((X * new Vector3(0, 0, az)).Z, (X * new Vector3(0, 0, bz)).Z) > hd - 1.8f) _fenced = true; }
    /// <summary>How far the building comes forward, and between which sides.</summary>
    void Faced(float x0, float x1, float z, float top) { if (!Lived(S.Look) || top < 2) return; var p = X * new Vector3(x0, 0, z); var q = X * new Vector3(x1, 0, z); float f = MathF.Max(p.Z, q.Z); if (f > _face + 0.05f) { _face = f; _faceA = MathF.Min(p.X, q.X); _faceB = MathF.Max(p.X, q.X); _eaves = X.Origin.Y + top; } else if (f > _face - 0.05f) { _faceA = MathF.Min(_faceA, MathF.Min(p.X, q.X)); _faceB = MathF.Max(_faceB, MathF.Max(p.X, q.X)); } }

    /// <summary>Bars or a board on a window where people have little; a flower box where they have a lot.</summary>
    void Dressed(float cx, float y, float w, float h, float depth)
    {
        if (!Shabby && !Smart || w > 2.6f || h < 0.8f || X.Basis.Z.Z < 0.9f) return; /* only towards the street: beside the house there may be a drive */ if (!_drawn) { _drawn = true; _q = new Rng(S.Seed * 9176 + (int)S.Look * 271 + S.WidthCells * 57 + S.Wealth); } float up = X.Origin.Y + y;
        if (Smart) { if (_q.Chance(0.3f)) { uint c = _q.Pick<uint>(0xB24A5A, 0xD8A03C, 0xC9C4D8, 0x9A4A8A); Box(cx - w / 2, y - 0.34f, depth, cx + w / 2, y - 0.1f, depth + 0.26f, Timber, Side.All); for (float x = cx - w / 2 + 0.16f; x < cx + w / 2; x += 0.3f) BoxC(x, y - 0.12f, depth + 0.13f, 0.24f, 0.2f, 0.2f, M(Tex.Leaves, _q.Chance(0.6f) ? c : 0x4C6130), Side.NoBottom); } return; }
        if (_q.Chance(0.09f)) { Box(cx - w / 2 - 0.08f, y - 0.02f, depth, cx + w / 2 + 0.08f, y + h + 0.06f, depth + 0.04f, M(Tex.Plank, 0xA98B62), Side.All); return; } // boarded up
        if (up < 2.4f && (S.Seed & 1) == 0) { for (float x = cx - w / 2 + 0.08f; x < cx + w / 2; x += 0.16f) Box(x - 0.012f, y, depth + 0.05f, x + 0.012f, y + h, depth + 0.075f, OffWhite, Side.Front | Side.Left | Side.Right); foreach (float t in new[] { 0.12f, 0.88f }) Box(cx - w / 2 - 0.05f, y + h * t, depth, cx + w / 2 + 0.05f, y + h * t + 0.035f, depth + 0.08f, OffWhite, Side.Front | Side.Top | Side.Bottom); }
        else if (_q.Chance(0.2f)) { BoxC(cx, y + 0.03f, depth + 0.16f, 0.62f, 0.42f, 0.42f, M(Tex.Panel, 0xB9BAB4), Side.All); Box(cx - 0.25f, y + 0.1f, depth + 0.37f, cx + 0.25f, y + 0.38f, depth + 0.39f, M(Tex.Plain, 0x6F7270), Side.Front); } // an air conditioner in the window
    }
    /// <summary>A roof that was mended with what was at hand: a blue tarp, or shingles of another color. The slope looks to +z and rises from z1 at the height of the eaves.</summary>
    void Mended(float x0, float x1, float z0, float z1, float y, float pitch, bool hip)
    {
        if (!Shabby || x1 - x0 < 5 || z1 - z0 < 5) return; var g = new Rng(S.Seed * 5081 + (int)S.Look * 97 + 3); if (!g.Chance(0.42f)) return; bool tarp = g.Chance(0.5f); float half = (z1 - z0) / 2, w = g.F(1.6f, 2.8f), l0 = half * 0.22f, l1 = half * g.F(0.6f, 0.82f), room = (x1 - x0) / 2 - w / 2 - (hip ? half * 0.85f : 0.5f); if (room < 0) return; float cx = (x0 + x1) / 2 + g.F(-room, room); var s = To; To &= Lod.Near;
        Vector3 P(float x, float l) => new(x, y + l * pitch + 0.09f, z1 - l); Quad(P(cx - w / 2, l0), P(cx + w / 2, l0 + 0.15f), P(cx + w / 2 - 0.1f, l1), P(cx - w / 2 + 0.12f, l1 - 0.1f), tarp ? M(Tex.Plain, 0x2F6C9A) : M(Tex.Shingle, g.Pick<uint>(0x7A6A58, 0x4A4644, 0x8A7F72))); if (tarp) for (int k = 0; k < 2; k++) Bar(P(cx - w / 2, l0 + (l1 - l0) * (0.2f + k * 0.55f)), P(cx + w / 2, l0 + (l1 - l0) * (0.25f + k * 0.55f)), 0.12f, 0.06f, Timber); To = s;
    }

    /// <summary>Stretches of the street edge without a path or drive.</summary>
    List<(float a, float b)> Edges(float margin)
    {
        var l = new List<(float a, float b)>(); float at = -hw + 0.35f; _mouths.Sort((p, q) => p.a.CompareTo(q.a)); foreach (var (a, b) in _mouths) { if (a - margin - at > 1) l.Add((at, a - margin)); at = MathF.Max(at, b + margin); } if (hw - 0.35f - at > 1) l.Add((at, hw - 0.35f)); return l;
    }
    /// <summary>After the building stands: the edge to the street, the front yard and the wall towards the street.</summary>
    void Standing()
    {
        if (!Shabby && !Smart || _face < -900) return; while (_sp > 0) Pop(); X = Transform3D.Identity; var s = Save(); To = Lod.Near; Warped(); _snug = _stiff; var g = new Rng(S.Seed * 6151 + (int)S.Look * 431 + S.WidthCells * 17 + S.DepthCells); float yard = hd - _face; var edges = Edges(0.45f); float open = 0; foreach (var (a, b) in edges) open += b - a;
        if (yard > 2.4f && open > 2 && _mouths.Count > 0) { if (Shabby) Poor(ref g, yard, edges); else Rich(ref g, yard, edges); } else if (yard < 2.4f) Wall(ref g, yard);
        Load(s);
    }
    void Poor(ref Rng g, float yard, List<(float a, float b)> edges)
    {
        if (!_fenced && g.Chance(0.65f)) { uint c = g.Pick<uint>(0x9EA3A5, 0x8A9092, 0x8E7E6C); foreach (var (a, b) in edges) FenceSteel(a, hd - 0.45f, b, hd - 0.45f, 1.15f, c, 0.7f); }
        var dirt = M(Tex.Soil, 0x5E5138); var straw = M(Tex.Grass, 0x6E693C); foreach (var (a, b) in edges) for (float x = a + 0.4f; x < b - 1.4f; x += g.F(2.2f, 4.2f)) { float w = MathF.Min(g.F(1.2f, 2.8f), b - x - 0.2f), z = g.F(hd - yard * 0.75f, hd - 1.5f), r = g.F(0.5f, 0.9f); if (w < 0.8f) continue; var m = g.Chance(0.5f) ? dirt : straw; float y = 0.068f + g.F(0, 0.003f); Span<Vector3> blot = stackalloc Vector3[11]; for (int i = 0; i < 11; i++) { float t = MathF.Tau * i / 11, k = 0.72f + 0.28f * MathF.Sin(t * 3 + x * 7) * MathF.Cos(t * 2 + z); blot[i] = new(x + w / 2 + MathF.Sin(t) * w * 0.5f * k, y, z + MathF.Cos(t) * r * k); } Poly(blot, m); } // bald and dry places in the lawn
        foreach (var (a, b) in edges) { if (b - a < 2.6f || !g.Chance(0.75f)) continue; float x = g.F(a + 1.1f, b - 1.1f), z = hd - MathF.Min(yard - 0.9f, g.F(1.5f, 2.2f)); int what = g.I(6); float turn = g.F(-35, 35); uint cloth = g.Pick<uint>(0x7A5B4A, 0x5E6B58, 0x8A7F72, 0x6E4A55); Prop(x, z, turn, () => Junk(what, cloth)); }
    }
    void Junk(int what, uint cloth)
    {
        switch (what)
        {
            case 0: { var m = M(Tex.Plain, cloth); BoxC(0, 0.1f, 0, 1.9f, 0.32f, 0.8f, m); BoxC(0, 0.42f, -0.32f, 1.9f, 0.42f, 0.2f, m); for (int k = -1; k <= 1; k += 2) BoxC(k * 0.88f, 0.42f, 0, 0.18f, 0.2f, 0.8f, m); break; } // a sofa on the lawn
            case 1: for (int i = 0; i < 3; i++) Cyl(i == 2 ? 0.75f : 0, i == 2 ? 0.2f : 0, i == 1 ? 0.27f : 0.05f, i == 1 ? 0.47f : 0.25f, 0.34f, 0.34f, 10, Black, true, M(Tex.Plain, 0x3A3A3A)); break; // tires
            case 2: for (int i = 0; i < 4; i++) Dome(i * 0.5f - 0.7f, 0.02f, i % 2 * 0.4f, 0.32f, 0.95f, 7, 3, M(Tex.Plain, i % 3 == 0 ? 0xD8D8D2u : 0x26282Au)); break; // garbage bags
            case 3: BoxC(0, 0.05f, 0, 0.7f, 0.85f, 0.65f, M(Tex.Plain, 0xD6D5CF), Side.NoBottom); Cyl(0.95f, 0, 0.05f, 0.6f, 0.05f, 0.05f, 5, Steel, false); BoxC(0.95f, 0.5f, 0, 0.5f, 0.12f, 0.35f, M(Tex.Plain, 0x9A958A), Side.All); break; // an old washing machine
            case 4: BoxC(0, 0.25f, 0, 0.5f, 0.42f, 0.8f, Steel, Side.Open); BoxC(0, 0.12f, 0, 0.46f, 0.06f, 0.76f, Steel, Side.All); Bar(new(-0.25f, 0.85f, 0.45f), new(0.25f, 0.85f, 0.45f), 0.05f, 0.05f, M(Tex.Plain, 0xB03A2A)); for (int k = -1; k <= 1; k += 2) Bar(new(k * 0.23f, 0.65f, 0.38f), new(k * 0.23f, 0.86f, 0.46f), 0.03f, 0.03f, Steel); break; // a shopping cart
            default: for (int i = 0; i < 3; i++) { BoxC(0, 0.05f + i * 0.15f, 0, 1.2f, 0.12f, 1, M(Tex.Plank, 0xA58A66).Mul(1 - i * 0.05f), Side.All); } break; // pallets
        }
    }
    void Rich(ref Rng g, float yard, List<(float a, float b)> edges)
    {
        int kind = g.I(3); var stone = Dry ? M(Tex.Plaster, 0xDAD5CA) : M(Tex.Stone, 0xA89F8C); var cap = M(Tex.Ashlar, 0xC2B79E); uint green = g.Pick<uint>(0x3F5530, 0x47592C, 0x4C6130); if (!_fenced) foreach (var (a, b) in edges)
        {
            float z = hd - 0.5f; if (kind == 0) { Hedge(a, z - 0.1f, b, z - 0.1f, 0.7f, 1, green); } else if (kind == 1) { GardenWall(a, z, b, z, 0.6f, stone, cap, 0.3f); Hedge(a + 0.2f, z - 0.65f, b - 0.2f, z - 0.65f, 0.6f, 0.95f, green); } else { GardenWall(a, z, b, z, 0.35f, stone, cap, 0.28f); FenceSteel(a, z, b, z, 1.35f, 0x24282A, 0.2f); }
        }
        int posts = 0; foreach (var (a, b) in _mouths) if (b - a < 2.2f && posts++ < 2) foreach (float x in new[] { a - 0.75f, b + 0.75f }) if (MathF.Abs(x) < hw - 0.5f) Prop(x, hd - 0.55f, 0, () => { BoxC(0, 0, 0, 0.5f, 1.35f, 0.5f, stone); BoxC(0, 1.35f, 0, 0.62f, 0.1f, 0.62f, cap, Side.All); BoxC(0, 1.45f, 0, 0.2f, 0.32f, 0.2f, LampGlow, Side.NoBottom); BoxC(0, 1.77f, 0, 0.28f, 0.06f, 0.28f, Black, Side.All); }); // gate posts with lanterns
        if (yard > 3.4f) foreach (var (a, b) in edges) { uint c = g.Pick<uint>(0xB24A5A, 0xD8A03C, 0xD4CFE0, 0x9A4A8A, 0x6A5AA8); float z = hd - 1.75f; for (float x = a + 0.5f; x < b - 0.3f; x += 0.75f) Shrub(x, z + g.F(-0.1f, 0.1f), 0.32f, 0.42f, g.Chance(0.7f) ? c : 0x5E7036); } // a bed of flowers
        if (yard > 3.4f) foreach (var (a, b) in _mouths) if (b - a < 2.2f) for (int k = 0; k < 2; k++) { float x = k == 0 ? a - 0.6f : b + 0.6f; if (MathF.Abs(x) < hw - 0.6f) Prop(x, hd - yard + 1.1f, 0, () => { Cyl(0, 0, 0, 0.5f, 0.24f, 0.32f, 8, M(Tex.ClayTile, 0xA5654C), false); Cyl(0, 0, 0.5f, 1.9f, 0.36f, 0.04f, 8, M(Tex.Leaves, 0x3F5530), false); }); } // clipped trees in pots
        if (yard > 4.2f && g.Chance(0.5f)) foreach (var (a, b) in edges) if (b - a > 4) { TreeOf((a + b) / 2, hd - 2.6f, g.F(8, 12), Dry ? 5 : 3); break; }
    }
    /// <summary>Buildings right at the sidewalk: what hangs on the wall.</summary>
    void Wall(ref Rng g, float yard)
    {
        float a = _faceA + 0.6f, b = _faceB - 0.6f, z = _face + 0.03f; if (b - a < 2 || yard < 0.45f) return; if (Smart) { uint c = g.Pick<uint>(0xB24A5A, 0xD8A03C, 0xD4CFE0, 0x9A4A8A); float step = (b - a) / Math.Max(1, MathF.Round((b - a) / 3.6f)); for (float x = a; x <= b + 0.1f; x += step) { Rigid(x, z); Bar(new(x, 3.5f, z), new(x, 3.5f, z + 0.36f), 0.03f, 0.03f, Black); Dome(x, 3.12f, z + 0.28f, 0.2f, 1, 7, 3, M(Tex.Leaves, g.Chance(0.6f) ? c : 0x4C6130), -0.7f); } return; } // baskets of flowers
        if (_eaves > 6) for (int i = 0; i < 1 + (int)((b - a) / 7); i++) { float x = g.F(a, b), y = 4.4f + g.I(Math.Max(1, (int)((_eaves - 5) / 3))) * 3; Rigid(x, z); if (g.Chance(0.6f)) { BoxC(x, y, z + 0.18f, 0.62f, 0.42f, 0.42f, M(Tex.Panel, 0xB9BAB4), Side.All); } else { Bar(new(x, y, z), new(x, y + 0.1f, z + 0.25f), 0.04f, 0.04f, Steel); Push(x, y + 0.2f, z + 0.3f, g.F(-30, 30)); Rnd2(0.3f, M(Tex.Plain, 0xC9C9C4)); Pop(); } }
        if (yard > 0.8f) { float x = g.Chance(0.5f) ? a : b; Prop(x, hd - MathF.Min(0.6f, yard / 2), g.F(0, 90), () => { for (int i = 0; i < 3; i++) Dome(i * 0.36f - 0.36f, 0.02f, i % 2 * 0.2f, 0.24f, 0.95f, 6, 2, M(Tex.Plain, i == 1 ? 0xD8D8D2u : 0x26282Au)); }); }
    }
}