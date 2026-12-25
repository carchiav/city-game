using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Tears down every road of a city in turn: the buildings that face it go with it, the others stay, and undo brings all of them back.</summary>
public partial class Raze : Node
{
    public override void _Ready()
    {
        string file = ShotRig.Arg("city"); var c = file != "" ? SaveGame.Load(file) : Curvy.Make(); int bad = 0; void Check(string n, bool ok, string more = "") { if (!ok) bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
        if (c.Free) GD.Print("  money does not count in this city, so it is switched on for the test"); c.Free = false; c.Money = Math.Max(c.Money, 500e6); int roads = 0, gone = 0, left = 0, lone = 0, wrong = 0, lost = 0, dear = 0, most = 0, back = 0; var near = new List<float>();
        foreach (int id in c.Net.Edges.Keys.OrderBy(i => i).Take(int.Parse(ShotRig.Arg("roads", "120"))).ToList())
        {
            if (!c.Net.Edges.TryGetValue(id, out var e) || e.T.Shape == RoadType.Of(RoadKind.Rail).Shape) continue; roads++; var face = c.Buildings.Values.Where(b => b.Edge?.Id == id).Select(b => b.Id).ToHashSet(); var before = c.Buildings.Keys.ToHashSet(); var where = c.Buildings.Values.ToDictionary(b => b.Id, b => (b.Center, b.Look)); double money = c.Money, price = c.ClearCost(e) + c.Facing(e).Sum(c.BuyOut);
            c.Bulldoze(e); var now = c.Buildings.Keys.ToHashSet(); gone += face.Count; most = Math.Max(most, face.Count); left += face.Count(now.Contains); foreach (int b in before) if (!face.Contains(b) && !now.Contains(b)) { /* where a junction turns into a plain corner a lot may stand back from the curve: the same building, a little smaller */ if (c.BuildingAt(where[b].Center) is { } same && same.Look == where[b].Look) back++; else wrong++; } lone += c.Buildings.Values.Count(b => b.Edge != null && !c.Net.Edges.ContainsKey(b.Edge.Id)); if (Math.Abs(money - c.Money - price) > 1) dear++;
            c.Undo(); now = c.Buildings.Keys.ToHashSet(); lost += before.Count(b => !now.Contains(b)) + now.Count(b => !before.Contains(b)); if (Math.Abs(c.Money - money) > 1) dear++;
        }
        Check("every building that faces a removed road goes", left == 0 && gone > 50, $"{roads} roads, {gone} buildings, at most {most} on one road, {left} left behind"); Check("no building without its road", lone == 0, $"{lone}"); Check("buildings on other roads stay", wrong == 0, $"{wrong} gone by mistake, {back} stood back from a new corner"); Check("undo brings all of them back", lost == 0, $"{lost} wrong"); Check("the price is the one shown, and undo returns it", dear == 0, $"{dear} wrong");
        // Days go by after a road is gone, then undo: nothing may be left standing without a road.
        var big = c.Net.Edges.Values.OrderByDescending(e => c.Facing(e).Count).First(); c.Bulldoze(big); for (int d = 0; d < 3; d++) c.StepDay(); int stray = c.Buildings.Values.Count(b => b.Edge != null && !c.Net.Edges.ContainsKey(b.Edge.Id)); Check("life goes on without it", stray == 0, $"{stray} without a road"); c.Undo(); stray = c.Buildings.Values.Count(b => b.Edge != null && !c.Net.Edges.ContainsKey(b.Edge.Id)); Check("undo three days later", stray == 0, $"{c.Buildings.Count} buildings, {stray} without a road");
        GD.Print(bad == 0 ? "ROADS TAKE THEIR BUILDINGS ALONG" : $"{bad} PROBLEMS"); GetTree().Quit();
    }
}
