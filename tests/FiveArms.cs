using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>--city file --show 25 --near 30: junctions where five or more roads meet, also two or more junctions closer together than --near meters that act as one, the ones that cost drivers most time first.</summary>
public partial class FiveArms : Node
{
    public override void _Ready()
    {
        BuildingFactory.Init(); var c = SaveGame.Load(ShotRig.Arg("city")); float near = float.Parse(ShotRig.Arg("near", "30")); int show = int.Parse(ShotRig.Arg("show", "25"));
        bool Road(RoadEdge e) => !e.T.IsPath && !e.T.IsRail && !e.T.IsSubway; var seen = new HashSet<int>(); var all = new List<(double lost, float busy, int arms, int nodes, RoadNode n, List<RoadEdge> legs)>(); double whole = 0;
        double Lost(RoadEdge e, int w) => e.Cars[w] * System.Math.Max(0, e.Time[w] - e.FreeTime) / 3600; foreach (var e in c.Net.Edges.Values) if (Road(e)) whole += Lost(e, 0) + Lost(e, 1);
        foreach (var n in c.Net.Nodes.Values)
        {
            if (!seen.Add(n.Id) || n.Edges.Count(Road) < 3) continue; var set = new List<RoadNode> { n }; for (int i = 0; i < set.Count; i++) foreach (var e in set[i].Edges) if (Road(e) && !e.T.Fast && e.Length < near && e.Other(set[i]) is var o && o.Edges.Count(Road) >= 3 && seen.Add(o.Id)) set.Add(o);
            var ids = set.Select(x => x.Id).ToHashSet(); var legs = set.SelectMany(x => x.Edges).Where(e => Road(e) && !(ids.Contains(e.A.Id) && ids.Contains(e.B.Id))).Distinct().ToList(); if (legs.Count < 5 || legs.Count(e => e.T.Fast) > 2) continue;
            double lost = 0; float busy = 0; foreach (var e in legs) for (int w = 0; w < 2; w++) if (e.T.Lanes(w) > 0 && ids.Contains((w == 0 ? e.B : e.A).Id)) { lost += Lost(e, w); busy = System.Math.Max(busy, c.Busy(e, w)); } all.Add((lost, busy, legs.Count, set.Count, n, legs));
        }
        var one = all.Where(x => x.nodes == 1).ToList(); GD.Print($"{one.Count} junctions with five and more arms ({string.Join(", ", one.GroupBy(x => x.arms).OrderBy(g => g.Key).Select(g => $"{g.Count()} with {g.Key}"))}), {all.Count - one.Count} groups closer than {near:0} m that act as one; full in the evening: {one.Count(x => x.busy > 0.95f)} and {all.Count(x => x.nodes > 1 && x.busy > 0.95f)}; they cost {one.Sum(x => x.lost):N0} and {all.Where(x => x.nodes > 1).Sum(x => x.lost):N0} of {whole:N0} hours of waiting a day");
        foreach (var x in all.OrderByDescending(x => x.lost).Take(show)) { var p = x.n.P + W.Origin; GD.Print($"  {x.lost,6:0} h, full {x.busy:0.00}, {x.arms} arms{(x.nodes > 1 ? $" on {x.nodes} nodes" : "")}, {x.n.Control} at {p.X:0},{p.Y:0}: {string.Join(", ", x.legs.Select(e => $"{e.Name ?? "?"} ({e.T.Kind}, {e.Length:0} m)"))}"); }
        GetTree().Quit();
    }
}