using System;
using Godot;

namespace CityGame;

// The university on the mesa: its library, what stands only once, and four kinds of halls that may be built as often as one likes (Core/Special.cs, group "Campus").
// How many floors the halls have goes by the stage of the building, 1 to 5: see CampusFloors.
sealed partial class Lot
{
    // ------------------------------------------------------------ helpers

    static readonly int[] ConcreteFloors = { 2, 3, 4, 6, 10 }, ScienceFloors = { 2, 3, 4, 6, 8 }, HallFloors = { 3, 4, 5, 7, 9 }, TowerFloors = { 9, 11, 13, 15, 18 };
    /// <summary>Floors of a campus hall for each stage from 1 to 5.</summary>
    internal static int CampusFloors(Look l, int stage) { int i = Math.Clamp(stage, 1, 5) - 1; return l switch { Look.UcConcrete => ConcreteFloors[i], Look.UcScience => ScienceFloors[i], Look.UcHall => HallFloors[i], Look.UcTower => TowerFloors[i], _ => 0 }; }
    internal static float CampusHeight(Look l, int stage) => CampusFloors(l, stage) * (l == Look.UcScience ? 4.3f : l == Look.UcConcrete ? 3.9f : 3.1f) + (l == Look.UcScience ? 5 : 3);

    /// <summary>Goes around an outline in steps of about this length: the point on the wall and how far to turn so that +z looks outwards.</summary>
    static void Around(Vector2[] p, float step, Action<Vector2, float, int> at, float corner = 0)
    {
        for (int i = 0; i < p.Length; i++) { var a = p[i]; var b = p[(i + 1) % p.Length]; var d = b - a; float len = d.Length() - corner * 2; if (len < step * 0.5f) continue; d = d.Normalized(); int n = Math.Max(1, (int)MathF.Round(len / step)); float yaw = Mathf.RadToDeg(MathF.Atan2(-d.Y, d.X)); for (int k = 0; k <= n; k++) at(a + d * (corner + len * k / n), yaw, i); }
    }
    /// <summary>Concrete fins and floor edges that stand out from a wall, so that the windows lie deep in the shade.</summary>
    void DeepGrid(Vector2[] p, float y0, float fh, int floors, float bay, float deep, Mat m)
    {
        var s = To; To &= Lod.Near; Around(p, bay, (q, yaw, _) => { Push(q.X, 0, q.Y, yaw); Box(-0.2f, y0, 0, 0.2f, y0 + fh * floors, deep, m, Side.Front | Side.Left | Side.Right); Pop(); }); for (int f = 0; f <= floors; f++) Band(p, y0 + f * fh - 0.22f, y0 + f * fh + 0.22f, deep + 0.06f, m); To = s;
    }
    /// <summary>A ground floor of glass set back behind columns, with the building standing on them.</summary>
    void Pilotis(Vector2[] p, float h, float back, Mat m, float gap = 7.2f)
    {
        Walls(Grow(p, -back), 0, h, m.Mul(0.9f).Facade(Fac.Lobby, Trim.DarkGrey), 3.2f, 1); Cap(p, h, m.Mul(0.75f), true); var inner = Grow(p, -0.5f); Around(inner, gap, (q, yaw, _) => { Push(q.X, 0, q.Y, yaw); Box(-0.32f, 0, -0.45f, 0.32f, h, 0.45f, m, Side.Ring); Pop(); });
    }
    /// <summary>Outline of a large hall: a block where there is no room for a court, else an L, a U or a ring of wings that is open to the front.</summary>
    static Vector2[] HallPlan(float x0, float z0, float x1, float z1, float wing, int kind)
    {
        float w = x1 - x0, d = z1 - z0; if (w < wing * 2.1f || d < wing * 1.7f || kind == 3 && MathF.Min(w, d) < wing * 2.6f) return Rect(x0, z0, x1, z1); if (w < wing * 2.7f || kind == 1) return new Vector2[] { new(x0, z1), new(x0 + wing, z1), new(x0 + wing, z0 + wing), new(x1, z0 + wing), new(x1, z0), new(x0, z0) };
        if (kind == 2) { float a = x0 + (w - wing) / 2; return new Vector2[] { new(a, z1), new(a + wing, z1), new(a + wing, z0 + wing), new(x1, z0 + wing), new(x1, z0), new(x0, z0), new(x0, z0 + wing), new(a, z0 + wing) }; }
        return new Vector2[] { new(x0, z1), new(x0 + wing, z1), new(x0 + wing, z0 + wing), new(x1 - wing, z0 + wing), new(x1 - wing, z1), new(x1, z1), new(x1, z0), new(x0, z0) };
    }
    static bool InPlan(Vector2[] p, float x, float z, float room = 2) { foreach (var (a, b) in new[] { (0f, 0f), (room, 0f), (-room, 0f), (0f, room), (0f, -room) }) if (CityGame.Poly.Contains(p, new Vector2(x + a, z + b))) return true; return false; }
    /// <summary>Lawn, eucalyptus and a paved way to the door around a hall.</summary>
    void HallGrounds(Vector2[] p, float doorX, float doorZ, bool court)
    {
        Warped(); Pave(doorX - 2.2f, doorZ, doorX + 2.2f, hd, Slabs); if (court) { var s = To; float x0 = p[0].X, x1 = p[0].X; foreach (var q in p) { x0 = MathF.Min(x0, q.X); x1 = MathF.Max(x1, q.X); } for (float x = x0 + 6; x < x1 - 4; x += 11) for (float z = doorZ + 7; z < hd - 3; z += 11) if (!InPlan(p, x, z, 3.5f) && MathF.Abs(x - doorX) > 4) { TreeOf(x, z, R.F(8, 13), R.Chance(0.55f) ? 6 : R.I(3)); if (R.Chance(0.4f)) Bench(doorX + (x > doorX ? 3.2f : -3.2f), z, x > doorX ? -90 : 90); } To = s; }
        for (float x = -hw + 3; x < hw - 2; x += 9) foreach (float z in new[] { hd - 1.6f, -hd + 1.6f }) if (!InPlan(p, x, z, 2.2f) && MathF.Abs(x - doorX) > 4 && R.Chance(0.6f)) TreeOf(x, z, R.F(10, 17), 6);
    }

    // ------------------------------------------------------------ only one of each

    /// <summary>Square with notched corners.</summary>
    static Vector2[] Notched(float q, float c) => new Vector2[] { new(-q + c, q), new(q - c, q), new(q - c, q - c), new(q, q - c), new(q, -q + c), new(q - c, -q + c), new(q - c, -q), new(-q + c, -q), new(-q + c, -q + c), new(-q, -q + c), new(-q, q - c), new(-q + c, q - c) };
    void LmGeisel()
    {
        // Two floors lie in the slope under a wide terrace. On it stands an open forum of concrete, and above that five floors of glass: each wider than the one below up to the sixth floor of the house, then narrower again.
        Base(Lawn, 0x86827A); Rigid(0, 0); var conc = M(Tex.Concrete, 0xACA597); var pale = M(Tex.Concrete, 0xBDB6A7); var glass = M(Tex.Panel, 0x6F8C9A); const float T = 4.4f, fh = 4.5f, foot = T + 5.6f; float[] half = { 19.5f, 26.2f, 32.4f, 26.2f, 19.5f };
        Walls(Rect(-35, -37, 35, 24), 0, T, conc.Facade(Fac.OfficeRibbon, Trim.DarkGrey), 3.5f, 1); Cap(Rect(-35, -37, 35, 24), T, Slabs); Box(-35, 0, 24, -13, T, 24.8f, conc); Box(13, 0, 24, 35, T, 24.8f, conc);
        { var s = To; for (int k = 0; k < 4; k++) { var (a, b, z) = k switch { 0 => (-35f, -13f, 24.2f), 1 => (13f, 35f, 24.2f), 2 => (-35f, 35f, -36.6f), _ => (0f, 0f, 0f) }; if (k < 3) Box(a, T, z - 0.25f, b, T + 1, z + 0.35f, conc); } foreach (float x in new[] { -34.7f, 34.7f }) Box(x - 0.3f, T, -36.8f, x + 0.3f, T + 1, 24.4f, conc); To = s; }
        for (int i = 0; i < 12; i++) Box(-13, 0, 24, 13, T - i * T / 12, 24 + (i + 1) * 0.9f, pale, Side.Front | Side.Top | Side.Left | Side.Right); Box(-14, 0, 24, -13, T - 0.2f, 34.8f, conc); Box(13, 0, 24, 14, T - 0.2f, 34.8f, conc);
        // the forum: glass around the lifts, two shafts, steps to sit on
        Walls(Rect(-10, -10, 10, 10), T, foot, glass.Facade(Fac.Lobby, Trim.DarkGrey), 3.3f, 1); Box(-15, T, -4, -10, foot, 4, conc, Side.Ring); Box(10, T, -4, 15, foot, 4, conc, Side.Ring); for (int i = 0; i < 4; i++) { float q = 27 - i * 1.3f; Box(-q, T, -34 + i * 1.3f, q, T + 0.45f * (4 - i), -32.7f + i * 1.3f, pale); }
        float y = foot; for (int i = 0; i < half.Length; i++)
        {
            float q = half[i], c = q * 0.17f; var slab = Notched(q, c); var room = Notched(q - 1.5f, c); Cap(slab, y, conc.Mul(0.86f), true); Walls(slab, y, y + 0.95f, pale); Cap(slab, y + 0.95f, pale); Walls(room, y + 0.95f, y + fh, glass.Facade(Fac.OfficeGlass, Trim.SpandrelBlue), 2.45f, 1); if (i is 2 or 3) { Walls(slab, y + fh - 0.5f, y + fh, pale); Cap(slab, y + fh, conc); Cap(slab, y + fh - 0.5f, conc.Mul(0.8f), true); } if (i == 4) { var top = Notched(q, c); Cap(top, y + fh, conc.Mul(0.86f), true); Walls(top, y + fh, y + fh + 1.5f, pale); Cap(top, y + fh + 1.1f, RoofLight); }
            var s = To; To &= Lod.Near; Around(slab, 4.9f, (p, yaw, _) => { Push(p.X, 0, p.Y, yaw); Box(-0.18f, y + 0.95f, -1.5f, 0.18f, y + fh, -0.25f, pale, Side.Front | Side.Left | Side.Right); Pop(); }, 0.2f); To = s; y += fh;
        }
        Box(-9, y + 1, -9, 9, y + 4.6f, 9, conc, Side.Ring | Side.Top, RoofGravel); RoofClutter(-15, -15, 15, -10, y + 1.1f, 4, conc, false);
        // the arms: out from the terrace to the widest floor, and back over its top
        float mid = foot + 2 * fh, over = foot + 3 * fh; for (int k = 0; k < 4; k++) { Push(0, 0, 0, k * 90); for (int i = 0; i < 4; i++) { float x = -17.4f + i * 11.6f; Bar(new(x, T - 0.6f, 15.6f), new(x, mid + 0.4f, 33.2f), 1.5f, 2.5f, conc, true); Bar(new(x, mid - 0.4f, 33.1f), new(x, over + 0.5f, 33.1f), 1.5f, 1.5f, conc, true); Box(x - 0.75f, over + 0.1f, 25, x + 0.75f, over + 1.1f, 33.8f, conc); Bar(new(x, foot - 0.4f, 13), new(x, foot - 0.4f, 21), 1.3f, 1.1f, conc); } Pop(); }
        Entrance(0, 10, 7, 3.4f, conc, 2.6f, 3); Warped(); Pave(-13, 34, 13, hd, Slabs); Pave(-hw, hd - 4, hw, hd, Slabs); for (int s = -1; s <= 1; s += 2) { for (int i = 0; i < 5; i++) TreeOf(s * 37.4f, -34 + i * 14, R.F(16, 23), 6); for (int i = 0; i < 3; i++) TreeOf(s * (19 + i * 7), 31 + i % 2 * 3, R.F(12, 19), 6); } for (int i = 0; i < 6; i++) TreeOf(-28 + i * 11, -38.5f, R.F(17, 24), 6); for (int i = -1; i <= 1; i += 2) { LampPost(i * 16, 37, 5); Bench(i * 21, 37.5f, 180); } Top = y + 4.6f;
    }

    void UcUnion()
    {
        // The student center: a square with a fountain, open to the great walk in front, terraces to sit on, and food and shops all around on two and three floors.
        Base(Slabs, 0x86827A); Rigid(0, 0); var cream = M(Tex.Plaster, 0xDCD2BC); var tan = M(Tex.Stone, 0xC5B28E); var teal = M(Tex.Plain, 0x2F6F70); var glass = M(Tex.Panel, 0x7E9AA6); const float fh = 4.6f; float w = hw - 3, b = -hd + 4;
        Storeys(Rect(-w, -18, -32, hd - 22), 0, fh, 2, cream, Fac.Shopfront, Trim.DarkGreen, RoofLight, 1.1f); Storeys(Rect(32, -18, w, hd - 34), 0, fh, 3, tan, Fac.OfficeRibbon, Trim.DarkGreen, RoofLight, 1.1f); Storeys(Rect(-w, b, w, -34), 0, fh, 4, cream, Fac.OfficeGrid, Trim.DarkGrey, RoofLight, 1.1f); Storeys(Rect(-w, -34, -16, -18), 0, fh, 3, tan, Fac.OfficePunched, Trim.DarkGrey, RoofLight, 1.1f); Storeys(Rect(16, -34, w, -18), 0, fh, 3, tan, Fac.OfficePunched, Trim.DarkGrey, RoofLight, 1.1f);
        // the glass hall in the middle, under a roof that floats on steel trees
        Walls(Rect(-16, -34, 16, -14), 0, 15, glass.Facade(Fac.TechGlass, Trim.DarkGreen), 3, 3); Box(-22, 16.2f, -40, 22, 17.1f, -5, White, Side.All, RoofLight); foreach (float x in new[] { -12f, 0f, 12f }) for (int k = -1; k <= 1; k += 2) { Bar(new(x, 9, -7), new(x + k * 5, 16.2f, -7), 0.4f, 0.4f, teal); if (k > 0) Cyl(x, -7, 0, 9.2f, 0.45f, 0.38f, 8, teal, false); } Cap(Rect(-16, -34, 16, -14), 15, RoofLight);
        RoofClutter(-w + 4, b + 4, 0, -38, fh * 4, 7, cream); RoofClutter(4, b + 4, w - 4, -38, fh * 4, 7, cream); RoofClutter(36, -12, w - 3, hd - 40, fh * 3, 5, tan); RoofClutter(-w + 3, -12, -36, hd - 28, fh * 2, 4, cream);
        // a gallery on the upper floor along both sides of the square
        for (int s = -1; s <= 1; s += 2) { float x0 = s * 32, x1 = s * 27.5f, zf = s < 0 ? hd - 22 : hd - 34; Box(MathF.Min(x0, x1), fh - 0.35f, -18, MathF.Max(x0, x1), fh, zf, Conc, Side.All, Slabs); Columns(new(x1 + s * 0.5f, -16), new(x1 + s * 0.5f, zf - 1), 9, 0, fh - 0.3f, 0.3f, cream); Railing(new(x1, fh, -18), new(x1, fh, zf), 1.05f, teal); for (int i = 0; i < 7; i++) { float z = -13 + i * 9.5f; if (z < zf - 5) { Push(s * 32, 0, z, s * -90); Awning(-3.4f, 3.4f, 3.6f, 2.2f, AwningCols[(i + (s > 0 ? 3 : 0)) % AwningCols.Length], i % 2 == 0); Pop(); } } }
        // terraces in half circles down to the square, the fountain, tables under parasols
        for (int i = 0; i < 6; i++) { float r = 25 - i * 2.4f, h = 0.42f * (i + 1); var m = i % 2 == 0 ? Conc : M(Tex.Concrete, 0xB9AF9C); Cyl(0, -12, 0, h, r, r, 28, m, false, null, -MathF.PI / 2, MathF.PI); Ring(0, -12, h, i == 5 ? 0 : r - 2.4f, r, 28, i == 5 ? Slabs : m, -MathF.PI / 2, MathF.PI); } Warped();
        Fountain(0, 34, 7); for (int i = 0; i < 22; i++) { float a = i * 2.399f, q = 12.5f + i % 5 * 2.6f, x = MathF.Sin(a) * q, z = 34 + MathF.Cos(a) * q * 1.1f; if (z < hd - 6) TableSet(x, z, i % 3 != 0, AwningCols[i % AwningCols.Length]); }
        for (int s = -1; s <= 1; s += 2) { for (int i = 0; i < 6; i++) TreeOf(s * 24, 12 + i * 12, R.F(8, 12), i % 2 == 0 ? 7 : 1); for (int i = 0; i < 4; i++) Planter(s * 24, 18 + i * 12, 3.4f, 1.6f); for (int i = 0; i < 5; i++) { TreeOf(s * (12 + i * 9), hd - 3.4f, R.F(13, 20), 6); if (i % 2 == 0) Bench(s * (16 + i * 9), hd - 3, 0); } BikeRack(s * 40, hd - 14, 0, 9); LampPost(s * 18, 58, 5); LampPost(s * 18, 14, 5); }
        Entrance(0, -14, 10, 4, teal, 3.4f, 4); Flags(-27, hd - 16, 1); Top = 19.5f;
    }

    void UcPortal()
    {
        // Engineering: seven floors with a gate through them, a court behind it, and a small blue house that came down crooked on the edge of the roof.
        Base(Lawn, 0x86827A); Rigid(0, 0); var stone = M(Tex.Panel, 0xCBBFA6); var conc = M(Tex.Concrete, 0xB9B2A4); var glass = M(Tex.Panel, 0x7E9AA6); const float fh = 4.2f; const int up = 4; float w = hw - 3, z0 = hd - 24, z1 = hd - 4, H = 7 * fh, g = 15, gate = up * fh;
        Vector2[] L = Rect(-w, z0, -g, z1), Q = Rect(g, z0, w, z1), M_ = Rect(-g, z0, g, z1); Walls(L, 0, H, stone.Facade(Fac.OfficeGrid, Trim.DarkGrey), 3.6f, 7); Walls(Q, 0, H, stone.Facade(Fac.OfficeGrid, Trim.DarkGrey), 3.6f, 7); Walls(M_, gate, H, glass.Facade(Fac.OfficeFins, Trim.SpandrelBlue), 2.5f, 3); Cap(M_, gate, conc.Mul(0.85f), true); FlatRoof(Rect(-w, z0, w, z1), H, 1.2f, RoofLight, stone, Conc); DeepGrid(L, 0, fh, 7, 3.6f, 0.7f, conc); DeepGrid(Q, 0, fh, 7, 3.6f, 0.7f, conc);
        // the gate: a frame of concrete whose corners round into an arch
        const int seg = 10; Vector2 A(int i) { float a = MathF.PI * i / seg; return new(-MathF.Cos(a) * g, gate - 9 + MathF.Sin(a) * 9); } for (int side = 0; side < 2; side++) { float z = side == 0 ? z1 + 0.9f : z0 - 0.9f; for (int i = 0; i < seg; i++) { var a = A(i); var b = A(i + 1); Vector3 p = new(a.X, a.Y, z), q = new(b.X, b.Y, z), r = new(b.X, gate + 0.9f, z), s = new(a.X, gate + 0.9f, z); if (side == 0) Quad(p, q, r, s, conc); else Quad(q, p, s, r, conc); } } for (int i = 0; i < seg; i++) { var a = A(i); var b = A(i + 1); Quad(new(a.X, a.Y, z0 - 0.9f), new(b.X, b.Y, z0 - 0.9f), new(b.X, b.Y, z1 + 0.9f), new(a.X, a.Y, z1 + 0.9f), conc); }
        for (int s = -1; s <= 1; s += 2) { Box(s < 0 ? -g - 1.8f : g, 0, z0 - 0.9f, s < 0 ? -g : g + 1.8f, gate + 0.9f, z1 + 0.9f, conc, Side.Ring | Side.Top); for (int i = 0; i < 4; i++) { float z = z0 + 2 + i * 5.3f; Box(s * (g - 0.25f) - 0.5f, 0, z - 0.6f, s * (g - 0.25f) + 0.5f, gate - 9, z + 0.6f, conc); } } Box(-g, gate + 0.88f, z1, g, gate + 0.9f, z1 + 0.9f, conc); Box(-g, gate + 0.88f, z0 - 0.9f, g, gate + 0.9f, z0, conc);
        // wings around the court
        Vector2[] W1 = Rect(-w, -hd + 3, -w + 21, z0); Storeys(W1, 0, fh, 5, stone, Fac.OfficeRibbon, Trim.DarkGrey, RoofLight, 1); Storeys(Rect(w - 25, -hd + 3, w, z0), 0, fh, 4, M(Tex.Panel, 0xA9B4B8), Fac.OfficeRibbon, Trim.DarkGrey, RoofLight, 1); Storeys(Rect(-w + 21, -hd + 3, w - 25, -hd + 17), 0, fh, 2, conc, Fac.OfficeGrid, Trim.DarkGrey, RoofGravel, 1); Box(-w + 4, 5 * fh, -hd + 8, -w + 17, 5 * fh + 4, z0 - 8, Galv); RoofClutter(w - 22, -hd + 6, w - 3, z0 - 5, 4 * fh, 8, conc); RoofClutter(-w + 3, z0 + 3, 20, z1 - 3, H, 7, conc); To &= Lod.Near; for (int i = 0; i < 8; i++) Cyl(-w + 6 + i % 2 * 8, -hd + 12 + i / 2 * 9, 5 * fh + 4, 5 * fh + 7.5f, 0.45f, 0.45f, 8, Galv, true); To = Lod.Both; Top = MathF.Max(Top, 5 * fh + 7.5f);
        // the house on the corner: a bit of lawn, a chimney, a fence, and a list of ten degrees
        var tilt = new Basis(Vector3.Up, Mathf.DegToRad(-24)) * new Basis(Vector3.Forward, Mathf.DegToRad(9)) * new Basis(Vector3.Right, Mathf.DegToRad(4)); Push(new Transform3D(tilt, new Vector3(w - 2.2f, H + 1.9f, z1 - 1.8f))); var blue = M(Tex.Siding, 0x86AEC6); BoxC(0, -0.9f, 0, 9.6f, 0.9f, 8.4f, M(Tex.Concrete, 0x9A958A), Side.All, Lawn); BoxC(-0.4f, 0, 0, 6.4f, 3, 5.2f, blue, Side.Ring); GableRoof(-3.6f, 2.8f, -2.6f, 2.6f, 3, 0.75f, true, M(Tex.Shingle, 0x55504C), White, blue, 0.45f, 0.35f, false); BoxC(1.6f, 3, -1.2f, 0.9f, 3.1f, 0.9f, M(Tex.Brick, 0x9A5A48)); To &= Lod.Near; Push(-0.4f, 0, 2.6f); Door(0, 0.05f, 0.95f, 2.1f, 0x7E2B24, White); Window(-2, 0.9f, 1.1f, 1.3f, Fac.WinSash, Trim.White, White); Window(2, 0.9f, 1.1f, 1.3f, Fac.WinSash, Trim.White, White); Pop(); FencePicket(-4.6f, 4, 4.6f, 4); FencePicket(4.6f, 4, 4.6f, -4); BoxC(3.6f, 0, 2.6f, 0.6f, 0.45f, 0.6f, M(Tex.Leaves, 0x5C7A3A)); BoxC(-3.8f, 0, 3, 0.6f, 0.45f, 0.6f, M(Tex.Leaves, 0x8A5A6A)); To = Lod.Both; Pop(); Top = H + 10;
        Warped(); Pave(-13, -hd + 18, 13, hd, Slabs); for (int s = -1; s <= 1; s += 2) for (int i = 0; i < 3; i++) { TreeOf(s * 17, -hd + 24 + i * 13, R.F(8, 13), 1); Bench(s * 11.5f, -hd + 27 + i * 12, s * -90); } for (int i = 0; i < 4; i++) { Planter(-6, -hd + 23 + i * 10, 2.4f, 2.4f); TreeOf(6, -hd + 23 + i * 10, R.F(7, 10), 2); } for (float x = -w + 5; x < w; x += 12) if (MathF.Abs(x) > g + 2) Shrub(x, hd - 2, 1.1f, 1, 0x5B6B34);
    }

    void UcTheater()
    {
        // A theater among the eucalyptus: a pale hall, a tower for the scenery, a lobby behind a leaning wall of glass.
        Base(Lawn, 0x86827A); Rigid(0, 0); var pale = M(Tex.Plaster, 0xD9D3C6); var wood = M(Tex.Plank, 0x9C7048); var dark = M(Tex.MetalRib, 0x54606A); var glass = M(Tex.Panel, 0x8FA9B4); float z0 = -hd + 5;
        Storeys(Rect(-19, z0 + 12, 19, 12), 0, 13.5f, 1, pale, Fac.Clerestory, Trim.DarkGrey, RoofLight, 0.8f); Walls(Rect(-14, z0, 14, z0 + 15), 0, 23.5f, dark); FlatRoof(Rect(-14, z0, 14, z0 + 15), 23.5f, 1, Roofing, dark, Conc); Storeys(Rect(-31, z0 + 4, -19, 8), 0, 3.8f, 2, wood, Fac.OfficePunched, Trim.DarkGrey, RoofGravel, 0.8f); Storeys(Rect(19, z0 + 8, 30, 4), 0, 3.8f, 2, pale, Fac.OfficeRibbon, Trim.DarkGrey, RoofGravel, 0.8f);
        Vector2[] foot = Rect(-22, 12, 22, 19), head = Rect(-25, 12, 25, 24); Lean(foot, 0, head, 9.5f, glass.Facade(Fac.Lobby, Trim.DarkGrey), 2, 3.2f); Box(-26.5f, 9.5f, 8, 26.5f, 10.5f, 26, White, Side.All, RoofLight); To &= Lod.Near; for (int i = 0; i < 26; i++) BoxC(-24.5f + i * 1.96f, 10.5f, 25.4f, 0.35f, 1.8f, 0.35f, wood); for (int i = 0; i < 24; i++) { BoxC(-18.4f + i * 1.6f, 10.6f, 12.15f, 0.5f, 2.6f, 0.3f, wood); } To = Lod.Both;
        RoofClutter(-15, z0 + 17, 15, 8, 13.5f, 5, pale, false); Entrance(0, 19.2f, 8, 3.6f, dark, 3.6f, 4); for (int s = -1; s <= 1; s += 2) { Push(s * 16, 0, 21.6f); Box(-2.6f, 1.2f, 0, 2.6f, 6.4f, 0.25f, DarkSteel, Side.All); Box(-2.3f, 1.5f, 0.25f, 2.3f, 6.1f, 0.32f, M(Tex.Plain, s < 0 ? 0xB04A3Au : 0xC99A3Au), Side.Front); Pop(); }
        Warped(); Pave(-28, 19, 28, hd, Slabs); for (int s = -1; s <= 1; s += 2) { for (int i = 0; i < 4; i++) TreeOf(s * 33.5f, z0 + 2 + i * 14, R.F(16, 24), 6); Bench(s * 22, 27.5f, 180); LampPost(s * 11, 29, 4.6f); TreeOf(s * 26, 28.5f, R.F(7, 10), 7); } for (int i = 0; i < 5; i++) TreeOf(-24 + i * 12, -hd + 2, R.F(16, 24), 6); Top = 24.5f;
    }

    void UcArena()
    {
        // Five thousand seats under steel trusses that lie on top of the roof, and beside them the gyms.
        Base(Slabs, 0x86827A); Rigid(0, 0); var sand = M(Tex.Concrete, 0xC9BDA4); var band = M(Tex.Panel, 0x2F4E6E); var gold = M(Tex.Panel, 0xC79A3A); var green = M(Tex.Plain, 0x3E6A62); var glass = M(Tex.Panel, 0x7FA09E); float w = hw - 3, b = -hd + 3; const float H = 15.5f, G = 11;
        var hall = Chamfer(-w, b, 8, 30, 7); Walls(hall, 0, H, sand); Band(hall, 3.8f, 4.3f, 0.35f, sand.Mul(1.1f)); Band(hall, H - 3.4f, H - 0.6f, 0.25f, band); FlatRoof(hall, H, 1.1f, RoofLight, sand, Conc); Walls(Rect(-w + 14, b + 12, -4, 20), H, H + 4, sand.Facade(Fac.Clerestory, Trim.DarkGreen), 4, 1); Cap(Rect(-w + 13, b + 11, -3, 21), H + 4.2f, RoofLight); Band(Rect(-w + 14, b + 12, -4, 20), H + 3.8f, H + 4.2f, 1, White);
        for (int i = 0; i < 5; i++) { float x = -w + 20 + i * 13.2f, y = H + 4.2f, a = b + 5, z = 26; Bar(new(x, y + 4, a + 8), new(x, y + 4, z - 8), 0.55f, 0.55f, green); Bar(new(x, H, a), new(x, y + 4, a + 8), 0.55f, 0.55f, green); Bar(new(x, H, z), new(x, y + 4, z - 8), 0.55f, 0.55f, green); int n = 8; for (int k = 0; k < n; k++) { float p = Mathf.Lerp(a + 8, z - 8, k / (float)n), q = Mathf.Lerp(a + 8, z - 8, (k + 1f) / n); var s = To; To &= Lod.Near; Bar(new(x, y + (k % 2 == 0 ? 4 : 0.3f), p), new(x, y + (k % 2 == 0 ? 0.3f : 4), q), 0.3f, 0.3f, green); To = s; } }
        // the gyms with slanted skylights
        Storeys(Rect(16, b, w, 14), 0, G / 2, 2, sand, Fac.OfficePunched, Trim.DarkGreen, RoofLight, 1); for (int i = 0; i < 6; i++) { float x = 21 + i * 9.8f; Box(x, G, b + 5, x + 5.4f, G + 0.4f, 9, sand); Quad(new(x, G + 0.4f, 9), new(x + 5.4f, G + 0.4f, 9), new(x + 5.4f, G + 3, b + 5), new(x, G + 3, b + 5), glass.Facade(Fac.OfficeDark, Trim.DarkGreen)); Tri(new(x + 5.4f, G + 0.4f, 9), new(x + 5.4f, G + 0.4f, b + 5), new(x + 5.4f, G + 3, b + 5), sand); Tri(new(x, G + 0.4f, b + 5), new(x, G + 0.4f, 9), new(x, G + 3, b + 5), sand); Quad(new(x + 5.4f, G + 0.4f, b + 5), new(x, G + 0.4f, b + 5), new(x, G + 3, b + 5), new(x + 5.4f, G + 3, b + 5), sand); }
        // the way in: a glass drum between the two halls and a wide flight of steps
        Cap(Rect(6, b + 6, 18, 16), 9, RoofLight); Walls(Rect(6, b + 6, 18, 16), 0, 9, sand); Drum(13, 20, 11, 0, 5.2f, 3, glass, Fac.TechGlass, Trim.DarkGreen, 20); Band(Ngon(13, 20, 11, 20, 0.5f), 15.6f, 16.6f, 1.4f, White, 3); Cap(Ngon(13, 20, 11, 20, 0.5f), 15.7f, RoofLight); Entrance(13, 31, 9, 4, green, 3.6f, 4); for (int i = 0; i < 6; i++) { Push(-w + 12 + i * 11, 0, 30); Box(-2.2f, 4.8f, 0, 2.2f, 11.4f, 0.2f, i % 2 == 0 ? band : gold, Side.Front | Side.Left | Side.Right | Side.Bottom); Pop(); }
        { var s = To; Box(-w + 10, 0, 30, -4, 3.4f, 34, Conc, Side.All, Slabs); for (int i = 0; i < 8; i++) { float x = -w + 15 + i * 8.2f; if (x < -8) { Push(x, 0, 34); RollDoor(-2.6f, 2.6f, 0.05f, 2.9f, 0x46606A); Pop(); } } To = s; } Warped(); Pave(18, 24, w, hd - 4, Lawn, 0.1f); for (int i = 0; i < 8; i++) { TreeOf(24 + i * 7.4f, hd - 7 - i % 2 * 8, R.F(8, 12), 7); if (i < 7) TreeOf(-w + 6 + i * 11, hd - 5, R.F(13, 20), 6); } Bollards(4, 24, hd - 2.4f, 2.4f); LampPost(2, 42, 6, true); LampPost(24, 42, 6, true); BikeRack(-6, 42, 0, 10); RoofClutter(-w + 6, b + 3, -w + 16, 24, H, 6, sand, false); Top = H + 8.6f;
    }

    void UcHospital()
    {
        // The hospital on the east side: ten floors of blue glass in two long curves that lean against each other, on a white base, with a pad for the helicopter.
        Base(Lawn, 0x86827A); Rigid(0, 0); var blue = M(Tex.Panel, 0x4F86AE); var white = M(Tex.Panel, 0xE4E5E2); const float fh = 4.3f; const int low = 2, high = 10; float w = hw - 4, y0 = low * fh, H = high * fh;
        Vector2[] Leaf(float cx, float cz, float a, float b, float turn) { const int n = 28; var p = new Vector2[n]; float c = MathF.Cos(turn), s = MathF.Sin(turn); for (int i = 0; i < n; i++) { float t = MathF.Tau * (i + 0.5f) / n, x = MathF.Sin(t), z = MathF.Cos(t); x = MathF.Sign(x) * MathF.Pow(MathF.Abs(x), 0.8f) * a; z = MathF.Sign(z) * MathF.Pow(MathF.Abs(z), 0.86f) * b; p[i] = new(cx + x * c + z * s, cz - x * s + z * c); } return p; }
        var stand = Rounded(-w, -hd + 8, w, 20, 9, 4); Walls(stand, 0, y0, white.Facade(Fac.OfficeRibbon, Trim.Aluminium), 3.2f, low); FlatRoof(stand, y0, 1, M(Tex.Leaves, 0x6C7842), white, White);
        var one = Leaf(-7, 3, 37, 11.5f, 0.10f); var two = Leaf(8, -17, 36, 11.5f, 0.10f); foreach (var (p, top) in new[] { (one, high), (two, high - 1) }) { Walls(p, y0, top * fh, blue.Facade(Fac.GlassDeep, Trim.SpandrelBlue), 2.9f, top - low); FlatRoof(p, top * fh, 1.6f, RoofLight, blue.Mul(1.15f), White); for (int f = low; f <= top; f++) Band(p, f * fh - 0.18f, f * fh + 0.22f, f == top ? 1.1f : 0.5f, white, 0, f == top || f == low); }
        Box(-9, y0, -13, 10, H + 4.5f, 0, white, Side.Ring | Side.Top, RoofLight); Box(-3, H + 4.5f, -11, 6, H + 6.5f, -4, Galv); Box(14, (high - 1) * fh + 1.6f, -24, 30, (high - 1) * fh + 3.4f, -10, white, Side.All, RoofLight); Helipad(22, (high - 1) * fh + 3.4f, -17, 9.5f); RoofClutter(-34, -1, -14, 8, H, 6, white, false);
        // the front: a roof over the drive, the drive, a row of palms
        Box(-20, 5, 20, 8, 5.9f, 35, White, Side.All, RoofLight); Columns(new(-17, 33), new(5, 33), 4, 0, 5, 0.4f, White); Entrance(-6, 20.1f, 10, 4, white, 2.6f, 4); Push(26, 0, 20.1f); Box(-9, 5.2f, 0, 9, 7.2f, 0.3f, M(Tex.Plain, 0x2D5C94), Side.All); Sign("HOSPITAL", 0, 6.2f, 12, 1.5f, 0.34f, 0x2D5C94, Trim.White, false, false); Pop();
        Warped(); Pave(-hw + 6, 23, hw - 6, 32, Tarmac); Pave(-hw + 6, 32, -hw + 15, hd, Tarmac); Pave(hw - 15, 32, hw - 6, hd, Tarmac); Pave(-22, 32, 10, hd - 5, Slabs); PalmRow(-hw + 20, hd - 4, hw - 20, hd - 4, 10, 11); for (int i = 0; i < 7; i++) { TreeOf(-hw + 6 + i * 15, -hd + 4, R.F(9, 14), i % 2 == 0 ? 6 : 7); Shrub(12 + i * 3, 36, 1, 0.9f, i % 2 == 0 ? 0xA8506Cu : 0x4C6130u); } Top = H + 6.5f;
    }

    void UcSunBird()
    {
        // A big bird in all the colors there are, with a golden crown, on top of an arch that ivy has grown over.
        Base(Lawn, 0x86827A); Rigid(0, 0); var ivy = M(Tex.Leaves, 0x4F6A34); var red = M(Tex.Plain, 0xC23A2C); var orange = M(Tex.Plain, 0xE0822A); var yellow = M(Tex.Plain, 0xE8C23A); var blue = M(Tex.Plain, 0x2F62A8); var green = M(Tex.Plain, 0x3E8E52); var gold = Glow(0xF0C85A); const float T = 5.4f;
        for (int s = -1; s <= 1; s += 2) { BoxC(s * 1.75f, 0, 0, 1.1f, 3.6f, 1.5f, ivy); Dome(s * 2.2f, 0.1f, 0.5f, 0.9f, 0.9f, 7, 3, ivy); } const int n = 8; for (int i = 0; i < n; i++) { float a = MathF.PI * i / n, b = MathF.PI * (i + 1) / n; Vector3 P(float t, float r, float z) => new(-MathF.Cos(t) * r, 3.1f + MathF.Sin(t) * r, z); foreach (float z in new[] { 0.75f, -0.75f }) if (z > 0) Quad(P(a, 1.2f, z), P(b, 1.2f, z), P(b, 2.3f, z), P(a, 2.3f, z), ivy); else Quad(P(b, 1.2f, z), P(a, 1.2f, z), P(a, 2.3f, z), P(b, 2.3f, z), ivy); Quad(P(a, 2.3f, 0.75f), P(b, 2.3f, 0.75f), P(b, 2.3f, -0.75f), P(a, 2.3f, -0.75f), ivy); Quad(P(b, 1.2f, 0.75f), P(a, 1.2f, 0.75f), P(a, 1.2f, -0.75f), P(b, 1.2f, -0.75f), ivy.Mul(0.8f)); }
        Cyl(-0.45f, 0, T - 0.2f, T + 1, 0.16f, 0.2f, 8, orange, false); Cyl(0.45f, 0, T - 0.2f, T + 1, 0.16f, 0.2f, 8, orange, false); Cyl(0, 0, T + 0.7f, T + 1.9f, 0.45f, 1.25f, 16, blue, false); Cyl(0, 0, T + 1.9f, T + 2.6f, 1.25f, 1.15f, 16, red, false); Cyl(0, 0, T + 2.6f, T + 3.5f, 1.15f, 0.55f, 16, yellow, false); Cyl(0, 0, T + 3.5f, T + 4, 0.55f, 0.48f, 12, green, false); Dome(0, T + 4.25f, 0, 0.62f, 0.95f, 12, 5, red, -0.8f);
        Cyl(0, 0, T + 0.68f, T + 0.72f, 0.02f, 0.45f, 12, blue, false); Tri(new(-0.24f, T + 4.3f, 0.5f), new(0, T + 4.02f, 0.62f), new(0, T + 4.18f, 1.35f), yellow); Tri(new(0, T + 4.02f, 0.62f), new(0.24f, T + 4.3f, 0.5f), new(0, T + 4.18f, 1.35f), yellow); Tri(new(0.24f, T + 4.3f, 0.5f), new(-0.24f, T + 4.3f, 0.5f), new(0, T + 4.18f, 1.35f), orange); for (int s = -1; s <= 1; s += 2) BoxC(s * 0.27f, T + 4.42f, 0.5f, 0.14f, 0.16f, 0.12f, Black, Side.All);
        // wings of long feathers, a color each, seen from both sides
        Mat[] f = { red, orange, yellow, green, blue }; for (int s = -1; s <= 1; s += 2) for (int i = 0; i < 5; i++) { float a = 0.95f - i * 0.36f; Vector3 p = new(s * 1, T + 2.9f - i * 0.24f, 0), q = new(s * 1.05f, T + 2.55f - i * 0.24f, 0), t = new(s * (1.1f + MathF.Cos(a) * 2.2f), T + 2.7f - i * 0.2f + MathF.Sin(a) * 2.1f, -0.25f); foreach (float z in new[] { 0.06f, -0.06f }) { var o = Vector3.Back * z; bool turn = s > 0 == z > 0; if (turn) Tri(q + o, t + o, p + o, f[i]); else Tri(p + o, t + o, q + o, f[i]); } }
        for (int i = 0; i < 9; i++) { float a = Mathf.DegToRad(-72 + i * 18); Bar(new(MathF.Sin(a) * 0.5f, T + 4.5f + MathF.Cos(a) * 0.3f, -0.1f), new(MathF.Sin(a) * 1.15f, T + 4.6f + MathF.Cos(a) * 1.05f, -0.15f), 0.12f, 0.1f, gold, true); }
        Warped(); Pave(-1.4f, 2, 1.4f, hd, Pebbles); for (int s = -1; s <= 1; s += 2) { TreeOf(s * 9.5f, -8, R.F(12, 18), 6); TreeOf(s * 9.8f, 6, R.F(9, 14), 6); } Bench(-4.5f, 6, 160); Bench(4.5f, 6, 200); Top = T + 6;
    }

    // ------------------------------------------------------------ as many as one likes

    void UcConcrete()
    {
        // Concrete of the sixties and seventies: columns below, deep windows above, stair towers without any.
        int floors = CampusFloors(S.Look, S.Stage), kind = R.I(4); const float fh = 3.9f; var conc = M(Tex.Concrete, R.Pick<uint>(0xBFB7A6, 0xB3ADA1, 0xC6BBA4, 0xAFA694)); var dark = M(Tex.Concrete, 0x9B9385); Base(Lawn, 0x86827A); Rigid(0, 0);
        bool tall = floors > 8; float mx = tall && W > 40 ? W * 0.2f : 2.6f, x0 = -hw + mx, x1 = hw - mx, z0 = -hd + 2.6f, z1 = hd - (D > 34 ? 5 : 3.4f); var p = tall ? Rect(x0, MathF.Max(z0, z1 - 27), x1, z1) : HallPlan(x0, z0, x1, z1, 17, kind); Pilotis(p, fh, 2.6f, conc); Walls(p, fh, floors * fh, conc.Facade(Fac.OfficeGrid, Trim.DarkGrey), 3.6f, floors - 1); FlatRoof(p, floors * fh, 1.2f, RoofGravel, conc, conc); DeepGrid(p, fh, fh, floors - 1, 3.6f, tall ? 0.7f : 1.05f, conc);
        bool court = p.Length > 4; float dx = p.Length == 4 ? (p[0].X + p[1].X) / 2 : p.Length == 6 ? p[1].X + 7 : kind == 2 && p.Length == 8 ? (p[0].X + p[1].X) / 2 : 0, dz = p.Length == 4 || kind == 2 && p.Length == 8 ? z1 : z0 + 17; float H = floors * fh;
        // stair towers at the ends, a head of machines on the roof
        { float sx = x1 - 6.5f, sz = z0 + 7; Box(sx, 0, z0 - 1.6f, x1 + 1.6f, H + 3.4f, sz, dark, Side.Ring | Side.Top, RoofGravel); if (x1 - x0 > 45) Box(x0 - 1.6f, 0, z0 - 1.6f, x0 + 5.5f, H + 3.4f, sz, dark, Side.Ring | Side.Top, RoofGravel); if (z1 - z0 > 14) RoofClutter(p[^1].X + 8, z0 + 2, x1 - 9, z0 + 14, H, 5, conc, false); } Entrance(dx, dz - 2.6f, 5.4f, 3.1f, conc, 4, 2); HallGrounds(p, dx, dz, court); Top = H + 3.4f;
    }

    void UcScience()
    {
        // Laboratories of the last twenty years: ribbons of glass, a wall of warm panels, thin shades, and more machines on the roof than anywhere else.
        int floors = CampusFloors(S.Look, S.Stage), kind = R.I(4), tone = R.I(4); const float fh = 4.3f; var wall = M(Tex.Panel, tone switch { 0 => 0xB4714E, 1 => 0xCDB994, 2 => 0xD9D8D2, _ => 0xA7A294 }); var light = M(Tex.Panel, 0xD5D2C8); var glass = M(Tex.Panel, 0x7C9FB0); Base(Lawn, 0x86827A); Rigid(0, 0);
        float x0 = -hw + 3, x1 = hw - 3, z0 = -hd + 3, z1 = hd - (D > 34 ? 6 : 4), H = floors * fh; var p = HallPlan(x0, z0, x1, z1, 22, kind); bool block = p.Length == 4; Walls(p, 0, fh, light.Facade(Fac.Lobby, Trim.DarkGrey), 3.2f, 1); Walls(p, fh, H, wall.Facade(tone % 2 == 0 ? Fac.OfficeRibbon : Fac.OfficePunched, Trim.DarkGrey), 3.1f, floors - 1); FlatRoof(p, H, 1.1f, RoofLight, wall, White);
        // a glass front that stands out from one end, with fins
        float g0 = p.Length == 4 ? x0 + (x1 - x0) * (kind == 1 ? 0.55f : 0.08f) : p[0].X + 2, g1 = p.Length == 4 ? g0 + MathF.Min((x1 - x0) * 0.36f, 30) : p[1].X - 2; var g = Rect(g0, z1 - 1, g1, z1 + 1.4f); Walls(g, 0, H + 1.6f, glass.Facade(Fac.OfficeGlass, Trim.SpandrelBlue), 2.6f, floors); Cap(g, H + 1.6f, White); var s = To; To &= Lod.Near; for (float x = g0; x <= g1 + 0.1f; x += (g1 - g0) / MathF.Max(2, MathF.Round((g1 - g0) / 2.6f))) Box(x - 0.08f, fh, z1 + 1.4f, x + 0.08f, H + 1.6f, z1 + 2, wall, Side.Front | Side.Left | Side.Right); for (int f = 2; f <= floors; f++) Band(p, f * fh - 0.75f, f * fh - 0.6f, 0.95f, White); To = s;
        // machines behind a screen, and a row of flues
        float r0 = block ? x0 + (x1 - x0) * 0.2f : x0 + 3, r1 = block ? x1 - (x1 - x0) * 0.2f : p.Length == 8 && kind != 2 ? x1 - 3 : x1 - 4, q0 = z0 + 3.5f, q1 = block ? z0 + (z1 - z0) * 0.68f : z0 + 18; if (r1 - r0 > 6 && q1 - q0 > 4) { Box(r0, H, q0, r1, H + 4.4f, q1, Galv.Tint(0xB3B6B4), Side.Ring | Side.Top, RoofGravel); int n = Math.Clamp((int)((r1 - r0) / 5.5f), 2, 10); for (int i = 0; i < n; i++) Cyl(r0 + 2.4f + i * (r1 - r0 - 4.8f) / Math.Max(1, n - 1), (q0 + q1) / 2, H + 4.4f, H + 8, 0.55f, 0.5f, 8, Galv, true); }
        float dx = block ? (g0 + g1) / 2 : p.Length == 6 ? p[1].X + 7 : kind == 2 ? (p[0].X + p[1].X) / 2 : 0, dz = block || kind == 2 && p.Length == 8 ? z1 + 1.4f : z0 + 22; Entrance(dx, dz, 5.6f, 3.4f, White, 2.4f, 2); HallGrounds(p, dx, dz + 1, !block); Top = H + 8;
    }

    void UcHall()
    {
        // Where students live: long wings around a lawn, with stripes of color between the windows.
        int floors = CampusFloors(S.Look, S.Stage), kind = R.I(3), tone = R.I(4); const float fh = 3.1f; var wall = M(Tex.Plaster, R.Pick<uint>(0xDDD6C6, 0xD3C7AE, 0xE0DDD5, 0xC9BFAE)); var tint = M(Tex.Panel, tone switch { 0 => 0xC0703A, 1 => 0x3E7F86, 2 => 0xC79A3A, _ => 0x7A3E33 }); Base(Lawn, 0x86827A); Rigid(0, 0);
        float x0 = -hw + 2.6f, x1 = hw - 2.6f, z0 = -hd + 2.6f, z1 = hd - 3.6f, H = floors * fh; var p = HallPlan(x0, z0, x1, z1, 14.5f, kind); Walls(p, 0, fh, tint.Mul(0.8f).Facade(Fac.Lobby, Trim.DarkGrey), 3.2f, 1); Walls(p, fh, H, wall.Facade(tone % 2 == 0 ? Fac.PanelShift : Fac.SlabPunched, Trim.DarkGrey), 3.2f, floors - 1); FlatRoof(p, H, 0.9f, RoofLight, wall, White);
        // colored bays that stand out a little, at every fourth room
        Around(p, 12.8f, (q, yaw, e) => { if (InsideEnds(p, e, q, 5)) { Push(q.X, 0, q.Y, yaw); Walls(Rect(-1.7f, -0.4f, 1.7f, 0.7f), fh, H + 1.1f, tint.Facade(Fac.HotelSuite, Trim.DarkGrey), 3.4f, floors - 1); Cap(Rect(-1.7f, -0.4f, 1.7f, 0.7f), H + 1.1f, White); Cap(Rect(-1.7f, -0.4f, 1.7f, 0.7f), fh, White, true); Pop(); } }); { var s = To; To &= Lod.Near; Band(p, fh - 0.2f, fh + 0.2f, 0.35f, White); To = s; }
        bool court = p.Length > 4; if (x1 - x0 > 16) { LiftHouse(x0 + 9, H, z0 + 7, 5, 3, 6, tint); float a = x0 + 15, b = x1 - 4; if (b - a > 6) for (int i = 0; i < (int)((b - a) / 5.4f); i++) { Push(new Transform3D(new Basis(Vector3.Right, 0.2f), new Vector3(a + 2.4f + i * 5.4f, H + 0.9f, z0 + 7))); BoxC(0, 0, 0, 4.6f, 0.1f, 5.4f, DarkSteel, Side.All, M(Tex.Solar, 0x2A3A55)); Pop(); } }
        float dx = p.Length == 4 ? (p[0].X + p[1].X) / 2 : p.Length == 6 ? p[1].X + 6 : kind == 2 ? (p[0].X + p[1].X) / 2 : 0, dz = p.Length == 4 || kind == 2 && p.Length == 8 ? z1 : z0 + 14.5f; Entrance(dx, dz, 4.6f, 2.9f, tint, 2.6f, 2); HallGrounds(p, dx, dz, court); BikeRack(dx + 6, dz + 2.4f, 0, 7); Top = H + 3;
    }
    /// <summary>Whether a point on this side of an outline keeps this far from both of its ends.</summary>
    static bool InsideEnds(Vector2[] p, int e, Vector2 q, float room) => q.DistanceTo(p[e]) > room && q.DistanceTo(p[(e + 1) % p.Length]) > room;

    void UcTower()
    {
        // A tower of student rooms, or two of them on a large lot, over two floors with a dining hall.
        int floors = CampusFloors(S.Look, S.Stage), tone = R.I(4); const float fh = 3.1f; var wall = M(Tex.Panel, R.Pick<uint>(0xE0DDD5, 0xCBBFA8, 0xB9BCBA, 0xD6CDBB)); var tint = M(Tex.Panel, tone switch { 0 => 0x3E7F86, 1 => 0xC0703A, 2 => 0x54606A, _ => 0xB58A3A }); var glass = M(Tex.Panel, 0x7C9FB0); Base(Lawn, 0x86827A); Rigid(0, 0);
        float x0 = -hw + 2.6f, x1 = hw - 2.6f, z0 = -hd + 2.6f, z1 = hd - 3.6f, w = x1 - x0, d = z1 - z0; bool two = MathF.Max(w, d) > 46 && MathF.Min(w, d) > 20; bool podium = two || w > 40; const float ph = 4.4f; float foot = 0; if (podium) { var q = Rect(x0, z0, x1, z1); Walls(q, 0, ph * 2, glass.Facade(Fac.Lobby, Trim.DarkGrey), 3.4f, 2); FlatRoof(q, ph * 2, 1, M(Tex.Leaves, 0x6C7842), wall, White); foot = ph * 2; Band(q, ph * 2 - 0.5f, ph * 2, 0.8f, White); }
        void One(float a0, float b0, float a1, float b1, int n)
        {
            float y = n * fh + foot; var p = Rect(a0, b0, a1, b1); if (foot < 1) { Walls(p, 0, fh, glass.Facade(Fac.Lobby, Trim.DarkGrey), 3.2f, 1); Walls(p, fh, y, wall.Facade(tone % 2 == 0 ? Fac.TowerPunched : Fac.PanelShift, Trim.DarkGrey), 3.2f, n - 1); } else Walls(p, foot, y, wall.Facade(tone % 2 == 0 ? Fac.TowerPunched : Fac.PanelShift, Trim.DarkGrey), 3.2f, n); FlatRoof(p, y, 1.2f, RoofLight, wall, White);
            // a colored spine on the long sides, corners of glass
            bool wide = a1 - a0 >= b1 - b0; for (int k = 0; k < 2; k++) { Push((a0 + a1) / 2, 0, (b0 + b1) / 2, (wide ? 0 : 90) + k * 180); float hz = (wide ? b1 - b0 : a1 - a0) / 2, hx = (wide ? a1 - a0 : b1 - b0) / 2; var q = Rect(hx * 0.16f - 2.4f, hz - 0.5f, hx * 0.16f + 2.4f, hz + 0.8f); Walls(q, foot, y + 2.4f, tint.Facade(Fac.TowerFull, Trim.DarkGrey), 2.4f, n); Cap(q, y + 2.4f, White); if (foot > 0) Cap(q, foot, White, true); q = Rect(hx - 3.4f, hz - 3, hx + 0.45f, hz + 0.45f); Walls(q, foot, y + 1.3f, glass.Facade(Fac.OfficeGlass, Trim.SpandrelGrey), 3.4f, n); Cap(q, y + 1.3f, White); Pop(); } { var s = To; To &= Lod.Near; for (int f = 3; f < n; f += 3) Band(p, foot + f * fh - 0.15f, foot + f * fh + 0.15f, 0.3f, White); To = s; }
            LiftHouse((a0 + a1) / 2, y, (b0 + b1) / 2, 7, 3.6f, 6, tint); if (a1 - a0 > 12) RoofClutter(a0 + 2, b0 + 2, a1 - 2, b1 - 2, y, 3, wall, false); Top = MathF.Max(Top, y + 3.6f);
        }
        if (two && w >= d) { float t = MathF.Min(d - 3, 19), u = MathF.Min(w * 0.42f, 34); One(x0 + 1.5f, z0 + 1.5f, x0 + 1.5f + u, z0 + 1.5f + t, floors); One(x1 - 1.5f - u, z1 - 1.5f - t, x1 - 1.5f, z1 - 1.5f, Math.Max(4, floors - 4)); } else if (two) { float t = MathF.Min(w - 3, 24), u = MathF.Min(d * 0.36f, 20); One(x0 + 1.5f, z0 + 1.5f, x0 + 1.5f + t, z0 + 1.5f + u, floors); One(x1 - 1.5f - t, z1 - 1.5f - u, x1 - 1.5f, z1 - 1.5f, Math.Max(4, floors - 4)); }
        else if (w >= d) { float t = MathF.Min(d, 20), u = MathF.Min(w - (podium ? 6 : 0), 40); One(-u / 2, z1 - t - (podium ? 0.6f : 0), u / 2, z1 - (podium ? 0.6f : 0), floors); } else { float t = MathF.Min(w, 20); One(-t / 2, z0 + (podium ? 1 : 0), t / 2, z1 - (podium ? 1 : 0), floors); }
        var box = Rect(x0, z0, x1, z1); Entrance(0, z1, 4.8f, 3, tint, 2.8f, 2); HallGrounds(box, 0, z1, false); BikeRack(MathF.Min(6, hw - 4), z1 + 1.6f, 0, 6);
    }
}
