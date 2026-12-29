using System;
using System.Linq;
using Godot;

namespace CityGame;

public sealed partial class City
{
    /// <summary>Puts one building of a given type and size on given plots at once: columns c0 to c0 + w - 1 of a strip, depth rows deep. Asks for no demand and tears nothing down; null when the ground is not free or too crooked. For cities laid out from a map (tests/RealLots.cs).</summary>
    internal Building BuildLot(Strip st, int c0, int w, int depth, Look look, int stage, Dev dev, int seed)
    {
        if (st.At(c0, 0) is not { } first) return null; for (int c = c0; c < c0 + w; c++) for (int r = 0; r < depth; r++) if (st.At(c, r) is not { B: null } x || x.Zone != first.Zone) return null;
        if (!ZoneGrid.LotQuad(st, c0, c0 + w, depth, out var quad) || RoadThrough(quad) || Treads(quad) || BuildingsIn(Poly.Bounds(quad)).Any(b => Poly.Penetration(b.Ground, quad) > 0.4f)) return null;
        float area = Poly.Area(quad); int rich = Lots.WealthOf(dev); var e = st.E; float sm = e.C.Closest((quad[0] + quad[1]) * 0.5f, out _);
        var nb = new Building { Spec = new BuildingSpec(look, (byte)w, (byte)depth, (byte)stage, (byte)rich, seed), Zone = first.Zone, Dev = dev, Capacity = Lots.CapacityOf(look, dev, stage, area), Homes = Lots.HomesOf(look, stage, area, rich), State = BuildState.Construction, Y = e.HeightAt(sm) + 0.08f, Desirability = 0.6f, Education = 30 + (Education - 30) * 0.7f, Commute = e.CommuteMin, Edge = e, EdgeS = sm, EdgeSide = st.Side };
        nb.SetGround(quad); foreach (var c in Zones.CellsIn(nb.Box)) if (c.B == null && Poly.Contains(quad, c.C)) { c.B = nb; nb.Cells.Add(c); }
        nb.Stage0 = (byte)stage; nb.Name = dev <= Dev.R3 ? null : NameMaker(nb.Spec); if (nb.Name != null) for (int i = 0; i < 6 && SameNameNear(nb); i++) { nb.Spec = nb.Spec with { Seed = (int)(((uint)seed * 7919u + (uint)i * 104729u) % (1 << 20)) + 1 }; nb.Name = NameMaker(nb.Spec); }
        LevelLot(nb, null); Register(nb); ChargeBuilder(nb); Supply[(int)dev] += nb.Capacity * 0.9f; return nb;
    }
    /// <summary>Gardens beside sharp corners take in the ground that is left over, as in GrowAt. Only once all lots of a stretch stand, or the first would take the place of the next.</summary>
    internal void SpreadLot(Building b)
    {
        if (!Garden(b.Look) || Spread(b) is not { } more) return; Unregister(b); b.SetGround(more); b.EdgeS = b.Edge.C.Closest(b.FrontMid, out _); LevelLot(b, null); Register(b);
    }
}
