using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Modern glass towers stand only in the circle of a Main downtown. --city file. Headless: counts them by the center that rules each lot, then changes the kind of centers, lays circles over each other, undoes, saves and opens again.</summary>
public partial class CoreTest : Node
{
    int _bad; void Must(bool ok, string what) { if (!ok) _bad++; GD.Print((ok ? "GOOD  " : "BAD  ") + what); }
    static bool Glass(Building b) => BuildingFactory.Reduce(b.Shape).Core == 1;
    static string Where(City c, Building b) { float best = 99; string k = "outside"; foreach (var m in c.Centers) { float d = m.P.DistanceTo(b.Center) / m.R; if (d < best) { best = d; k = m.Kind.ToString(); } } return best > City.Ring ? "outside" : best > 1 ? "ring of " + k : k; }
    static string Facts(City c) => $"{c.Population}/{c.Jobs}/{c.Money:0}/{c.Buildings.Values.Sum(b => (long)b.Capacity)}/{c.Buildings.Values.Sum(b => (long)b.Count)}/{c.Buildings.Values.Sum(b => (long)b.Spec.GetHashCode())}";
    static HashSet<int> Set(City c) => c.Buildings.Values.Where(Glass).Select(b => b.Id).ToHashSet();
    void Table(City c, string say)
    {
        GD.Print($"{say}: centers {string.Join(", ", c.Centers.Select(m => $"{m.Kind} at {m.P.X:0},{m.P.Y:0} reach {m.R:0}"))}"); var towers = c.Buildings.Values.Where(b => b.Civic == null && BuildingFactory.Glassy(b.Look)).ToList();
        foreach (var g in towers.GroupBy(b => Where(c, b)).OrderBy(g => g.Key)) GD.Print($"   {g.Key}: {g.Count()} towers, {g.Count(Glass)} of them modern glass; outlines {string.Join(" ", Enumerable.Range(0, Lot.GlassKinds).Select(i => g.Count(b => Glass(b) && BuildingFactory.Reduce(b.Shape).Seed == i)))}");
        int wrong = c.Buildings.Values.Count(b => Glass(b) && (Where(c, b) != "Downtown" || b.Fixed || b.Civic != null || !BuildingFactory.Glassy(b.Look))); Must(wrong == 0, $"{say}: {wrong} modern glass towers where none belong");
    }
    public override void _Ready() { try { Run(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "ALL GOOD" : $"FOUND {_bad} PROBLEMS"); GetTree().Quit(); }
    void Run()
    {
        BuildingFactory.Init(); var c = SaveGame.Load(Qa.City); c.CivicSize = BuildingFactory.CivicSize; c.NameMaker = Names.Make; string facts = Facts(c); Table(c, "as saved"); var first = Set(c); var was = c.Centers.ToList(); int main = was.FindIndex(m => m.Kind == CenterKind.Downtown);
        var towers = c.Buildings.Values.Where(b => b.Civic == null && BuildingFactory.Glassy(b.Look)).ToList(); Must(towers.All(b => Glass(b) || BuildingFactory.Reduce(b.Shape) == BuildingFactory.Reduce(b.Shape with { Core = 0 })), "every other tower is drawn exactly as before");
        if (main < 0) { GD.Print("no main downtown here"); return; } Must(first.Count > 0, $"{first.Count} modern glass towers in the main downtown");
        void Put(string say, Action<List<Center>> change) { var old = c.Centers.ToList(); change(c.Centers); c.SetCenters(old); Table(c, say); }
        Put("main downtown turned into a hub", l => l[main] = l[main] with { Kind = CenterKind.Hub }); Must(was.Count(m => m.Kind == CenterKind.Downtown) > 1 || Set(c).Count == 0, "none left"); c.Undo(); Must(Set(c).SetEquals(first), "undo brings the same ones back");
        Put("turned into a suburban center", l => l[main] = l[main] with { Kind = CenterKind.Suburban }); c.Undo();
        var over = c.Buildings[first.OrderBy(i => c.Buildings[i].Center.DistanceTo(was[main].P)).ElementAt(first.Count / 2)].Center; Put("a hub laid over part of it", l => l.Add(new Center(over, 260, CenterKind.Hub))); int left = Set(c).Count; Must(left < first.Count, $"{left} of {first.Count} stay, those nearer to the main downtown"); 
        var saved = Set(c); var again = Qa.Again(c); again.CivicSize = BuildingFactory.CivicSize; again.NameMaker = Names.Make; Must(Set(again).SetEquals(saved), $"saved and opened again: the same {Set(again).Count}"); c.Undo(); Must(Set(c).SetEquals(first), "undo again: the same as at first");
        Must(Facts(c) == facts, $"people, jobs, money, room and every building's own record unchanged ({facts})"); var one = c.Buildings[first.First()]; one.Fixed = true; Must(!Glass(one), "a tower placed by hand keeps the look it was chosen for"); one.Fixed = false;
    }
}