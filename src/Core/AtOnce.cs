using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Buildings of a real place: put up where the map says and as tall as they are there, instead of grown.</summary>
public sealed partial class City
{
    /// <summary>The types a tower of so many floors can be, the closest first. Never over a height in meters.</summary>
    static IEnumerable<(Look look, int stage)> TowerLooks(bool home, bool hotel, int floors, float roof, Random r)
    {
        var kinds = hotel ? new[] { (Look.Hotel, 1, 8), (Look.ApartmentMid, 6, 8), (Look.ApartmentTower, 5, 8) } : home ? new[] { (Look.ApartmentSlab, 1, 5), (Look.ApartmentMid, 4, 8), (Look.ApartmentTower, 1, 8) } : new[] { (Look.OfficeBlock, 4, 7), (Look.OfficeMid, 1, 8), (Look.OfficeHigh, 5, 8), (Look.OfficeTower, 4, 8) };
        return kinds.SelectMany(k => Enumerable.Range(k.Item2, k.Item3 - k.Item2 + 1).Select(s => (look: k.Item1, stage: s))).Where(k => BuildingFactory.HeightFor(k.look, k.stage) <= roof).OrderBy(k => MathF.Abs(MathF.Log(BuildingFactory.Floors(k.look, k.stage) / (float)floors)) + 0.08f * r.NextSingle());
    }
    /// <summary>Which seed gives a plain tower. The bold glass shapes of the game are the exception in a real downtown: one in so many keeps them.</summary>
    static int PlainSeed(Look look, int w, int d, int stage, Random r) { bool bold = r.Next(9) == 0; for (int k = 0; ; k++) { int seed = r.Next(1, 1 << 20); if (bold || k > 60 || BuildingFactory.Reduce(new BuildingSpec(look, (byte)w, (byte)d, (byte)stage, 2, seed, 0, 1)).Core == 0) return seed; } }

    /// <summary>
    /// One real tower: on the plots of the street that bring it closest to its real spot, or free at that spot where no plots reach. wide and deep are its size in meters, angle the direction of the wide side.
    /// It counts as placed by hand, so it stays as tall as it is. Null when there is no room within so many meters.
    /// </summary>
    internal Building TowerAt(Vector2 at, float angle, float wide, float deep, int floors, bool home, bool hotel, float roof, float reach, Zone zone, Random r)
    {
        var looks = TowerLooks(home, hotel, floors, roof, r).Take(3).ToList(); if (looks.Count == 0) return null; var (look, stage) = looks[0]; var (minW, maxW, minD, maxD) = BuildingFactory.SizeRange(look); var u = Curve2.Unit(angle); int wealth = r.Next(3) == 0 ? 2 : 3; var dev = DevOf(look, wealth);
        int Cells(float m, int lo, int hi) => Math.Clamp((int)MathF.Round(m / W.Cell), lo, hi); float best = reach; Strip on = null; int c0 = 0, w0 = 0, d0 = 0; Vector2[] quad = null;
        foreach (var st in Zones.CellsIn(new Rect2(at, Vector2.Zero).Grow(reach + 30)).Select(c => c.St).Distinct().ToList())
        {
            if (!st.E.T.Zonable) continue; var dir = st.E.C.Dir(st.E.C.Closest(at, out _)); bool along = MathF.Abs(dir.Dot(u)) > 0.7f; int want = Cells(along ? wide : deep, minW, maxW), back = Cells(along ? deep : wide, minD, maxD);
            for (int w = want; w >= minW; w--) for (int c = 0; c + w <= st.Cols; c++) if (st.At(c, 0) is { } f && f.C.DistanceSquaredTo(at) < 10000) for (int d = Math.Min(maxD, Strip.Rows); d >= minD; d--)
            {
                bool free = true; for (int x = c; x < c + w && free; x++) for (int y = 0; y < d; y++) if (st.At(x, y) is not { B: null }) { free = false; break; } if (!free || !ZoneGrid.LotQuad(st, c, c + w, d, out var q)) continue;
                float cost = ((q[0] + q[1] + q[2] + q[3]) / 4).DistanceTo(at) + 5 * (want - w) + 2 * Math.Abs(back - d); if (cost >= best || RoadThrough(q) || Treads(q) || BuildingsIn(Poly.Bounds(q)).Any(b => Poly.Penetration(b.Ground, q) > 0.4f)) continue; best = cost; on = st; c0 = c; w0 = w; d0 = d; quad = q;
            }
        }
        if (on == null)
        {
            // Behind the plots or beside no street at all: free on its spot, its front to the nearest street.
            var e = Net.Nearest(at, 300, out float s, x => x.T.Zonable); var to = e == null ? u : (e.C.At(s) - at).Normalized(); var v = new Vector2(-u.Y, u.X); float turn = MathF.Abs(to.Dot(u)) > MathF.Abs(to.Dot(v)) ? (to.Dot(u) > 0 ? angle : angle + MathF.PI) : to.Dot(v) > 0 ? angle + MathF.PI / 2 : angle - MathF.PI / 2; bool side = MathF.Abs(to.Dot(u)) > MathF.Abs(to.Dot(v));
            int fw = Cells(side ? deep : wide, minW, maxW), fd = Cells(side ? wide : deep, minD, maxD); for (int small = 0; small < 3; small++, fw = Math.Max(minW, fw - 1), fd = Math.Max(minD, fd - 1)) for (float far = 0; far <= reach; far += 6) for (int k = 0; k < (far == 0 ? 1 : 12); k++) { var p = at + Curve2.Unit(k * MathF.PI / 6) * far; var q = FreeQuad(p, turn, fw, fd); if (!OnStreet(q) || PlaceError(q, look) != null || RoadThrough(q)) continue; var placed = PlaceFree(look, stage, wealth, PlainSeed(look, fw, fd, stage, r), p, turn, fw, fd, true); if (placed != null) { placed.Stage0 = (byte)stage; placed.Age = 400; } return placed; }
            return reach < 100 ? TowerAt(at, angle, wide, deep, floors, home, hotel, roof, 110, zone, r) : null; // rather a block further than without a street, power and water
        }
        float area = Poly.Area(quad), sm = on.E.C.Closest((quad[0] + quad[1]) * 0.5f, out _); int seed = PlainSeed(look, w0, d0, stage, r);
        var nb = new Building { Spec = new BuildingSpec(look, (byte)w0, (byte)d0, (byte)stage, (byte)Lots.WealthOf(dev), seed), Zone = zone, Dev = dev, Capacity = Lots.CapacityOf(look, dev, stage, area), Homes = Lots.HomesOf(look, stage, area, Lots.WealthOf(dev)), State = BuildState.Active, Progress = 1, Occupancy = 0.92f, Age = 400, Fixed = true, Y = on.E.HeightAt(sm) + 0.08f, Desirability = 0.8f, Education = Math.Max(45, Education), Commute = on.E.CommuteMin, Edge = on.E, EdgeS = sm, EdgeSide = on.Side, Stage0 = (byte)stage };
        nb.SetGround(quad); nb.Name = IsHomeLook(look) ? null : NameMaker(nb.Spec); foreach (var c in Zones.CellsIn(nb.Box)) if (c.B == null && Poly.Contains(quad, c.C)) { c.Zone = zone; c.B = nb; nb.Cells.Add(c); }
        LevelLot(nb, null); Register(nb); return nb;
    }

    /// <summary>Whether a free lot has a street at its front: without one there is no power and no way in.</summary>
    internal bool OnStreet(Vector2[] q) => Net.Nearest((q[0] + q[1]) / 2, 14, out _, x => x.T.Zonable) != null;

    /// <summary>A building of so many floors (one to eight) between the towers of a downtown: what stands wall to wall along its streets, as tall as the real one.</summary>
    internal bool BlockAt(ZoneCell at, Dev dev, int floors)
    {
        var z = at.Zone; Demand[(int)dev] = 1e6f; floors = Math.Clamp(floors, 1, 9); if (z is Zone.ResMed or Zone.ResHigh) return BuiltAtOnce(at, dev, Math.Max(floors, z == Zone.ResMed ? 2 : 3)); if (z is not (Zone.ComMed or Zone.OffMed or Zone.ComHigh)) return BuiltAtOnce(at, dev, floors);
        bool desks = dev >= Dev.CO2; int Mixed(int f) => Math.Clamp(1 + (int)MathF.Round((f - 3) * 1.75f), 1, 8); int Low(int f) => Math.Clamp(1 + (int)MathF.Round((f - 3) * 1.4f), 1, 8);
        if (floors >= 3) for (int f = floors; f >= 3; f -= 2) { if (GrowAt(at, dev, z, desks ? Low(f) : Mixed(f), 0.6f, desks ? Look.OfficeLow : Look.MixedUse)) return true; Demand[(int)dev] = 1e6f; } if (floors >= 3 && desks) { dev = Dev.CS2; Demand[(int)dev] = 1e6f; if (GrowAt(at, dev, z, Mixed(floors), 0.6f, Look.MixedUse)) return true; }
        return GrowAt(at, dev <= Dev.CS3 ? dev : z == Zone.OffMed ? dev : Dev.CS2, z, z == Zone.OffMed ? 2 : floors == 2 ? 6 : 2, 0.6f, z == Zone.OffMed || floors >= 3 ? null : Look.ShopSmall);
    }
}