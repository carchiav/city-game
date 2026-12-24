using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>What ramps leave behind when they are taken away piece by piece: short pieces, merge lanes without a ramp, junctions that do nothing. --city file</summary>
public partial class Stubs : Node
{
    static bool Fast(RoadEdge e) => e.T.TakesMergeLane;
    /// <summary>Pieces of highway with a merge lane that no ramp leads into or out of.</summary>
    static List<string> Lone(City c) => c.Net.Edges.Values.Where(Fast).SelectMany(e => new[] { 0, 1 }.Where(w => e.Merge(w) && !MergeLane.Used(e, w)).Select(w => $"{e.Id}:{e.Length:0}m at {e.C.At(e.Length / 2).X:0},{e.C.At(e.Length / 2).Y:0}")).ToList();
    static List<string> Short(City c, bool ramp, float under) => c.Net.Edges.Values.Where(e => (ramp ? e.T.Kind == RoadKind.Ramp : Fast(e)) && e.Length < under).Select(e => $"{e.Id}:{e.Length:0}m legs {e.A.Edges.Count}/{e.B.Edges.Count}{(e.Merge(0) || e.Merge(1) ? " lane" : "")}").ToList();
    /// <summary>Junctions of two pieces of the same highway, one of them tiny, that lie in one line.</summary>
    static List<string> Idle(City c) => c.Net.Nodes.Values.Where(n => n.Edges.Count == 2 && n.Edges.All(Fast) && n.Edges[0].T == n.Edges[1].T && n.Edges.Min(e => e.Length) < 60 && Enumerable.Range(0, 2).All(w => n.Edges[0].Opt == n.Edges[1].Opt) && n.Edges[0].C.IsArc == n.Edges[1].C.IsArc).Select(n => $"{n.Id}: {n.Edges[0].Length:0}+{n.Edges[1].Length:0} m").ToList();
    static string Say(List<string> l) => $"{l.Count}" + (l.Count > 0 ? "   " + string.Join(" | ", l.Take(8)) : "");

    public override void _Ready()
    {
        int bad = 0; void Check(string n, bool ok, string more = "") { if (!ok) bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
        string file = ShotRig.Arg("city"); var c = SaveGame.Load(file); c.Free = true;
        GD.Print($"      as saved: ramp pieces under 30 m {Say(Short(c, true, 30))}"); GD.Print($"      highway pieces under 30 m {Say(Short(c, false, 30))}"); GD.Print($"      lanes without a ramp {Say(Lone(c))}"); GD.Print($"      idle joints {Say(Idle(c))}");
        if (ShotRig.Arg("tidy") != "0") { c.RefitAll(); GD.Print($"      after opening: ramp pieces under 30 m {Say(Short(c, true, 30))}"); GD.Print($"      highway pieces under 30 m {Say(Short(c, false, 30))}"); Check("no merge lane without a ramp in the open city", Lone(c).Count == 0, Say(Lone(c))); Check("no idle joints in the open city", Idle(c).Count == 0, Say(Idle(c))); }
        string Print_() => string.Join(";", c.Net.Edges.Values.OrderBy(e => e.Id).Select(e => $"{e.Id},{e.T.Kind},{e.Length:0.0},{(int)e.Opt}")); string start = Print_();
        foreach (int order in new[] { 0, 1, 2 })
        {
            var rnd = new Random(order); int undo = 0, dangling = 0; string worst = ""; int steps = 0;
            while (true)
            {
                // Always a piece a player can point at: at least 45 m long, else whatever is left.
                var l = c.Net.Edges.Values.Where(e => e.T.Kind == RoadKind.Ramp).OrderBy(e => e.Id).ToList(); if (l.Count == 0 || steps > 400) break; var big = l.Where(e => City.RampOf(e).Sum(x => x.Length) >= 45).ToList(); if (big.Count == 0) { dangling = l.Count; worst = string.Join(" | ", l.Take(8).Select(e => $"{e.Length:0}m legs {e.A.Edges.Count}/{e.B.Edges.Count}")); break; }
                var e = order == 0 ? big[0] : order == 1 ? big[^1] : big[rnd.Next(big.Count)]; string was = Print_(); c.Bulldoze(City.RampOf(e)); steps++; if (steps % 7 == 0) { c.Undo(); if (Print_() != was) undo++; if (!c.Net.Edges.TryGetValue(e.Id, out var again)) break; c.Bulldoze(City.RampOf(again)); }
            }
            Check($"order {order}: no short bits of ramp are left", dangling == 0, $"{steps} pieces demolished, {dangling} left {worst}"); Check($"order {order}: no merge lane without a ramp", Lone(c).Count == 0, Say(Lone(c))); Check($"order {order}: the highway is whole again", Idle(c).Count == 0, Say(Idle(c))); Check($"order {order}: undo brings back exactly what was there", undo == 0, $"{undo} wrong");
            c = SaveGame.Load(file); c.Free = true; if (ShotRig.Arg("tidy") != "0") c.RefitAll();
        }
        GD.Print(bad == 0 ? "STUBS GOOD" : $"{bad} PROBLEMS"); GetTree().Quit();
    }
}
