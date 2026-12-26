using System;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>What the polish of 25 December must keep true. --city file: lines worked out from remembered ways are the same as fresh ones, also after a road is gone, and how long it takes. Also what the zoning label says.</summary>
public partial class PolishTest : Node3D
{
    int _bad; void Check(string what, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {what}   {more}"); }
    public override void _Ready() { try { Run(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "POLISH GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }
    static string Print_(City c) => string.Join("\n", c.MyLines.Select(m => $"{m.Id} {m.Trouble} " + (m.Runs is { } l ? $"{l.Length:0.0} {l.Trip:0.0} {string.Join(",", l.Way.Select(w => $"{w.e.Id}.{w.d}"))}" : "none")));
    static double Lines(City c, bool fresh) { City.FreshWays = fresh; c.LinesVersion++; var w = Stopwatch.StartNew(); c.UpdateLines(); City.FreshWays = false; return w.Elapsed.TotalMilliseconds; }
    void Run()
    {
        var c = SaveGame.Load(ShotRig.Arg("city")); c.LinesNow(); GD.Print($"{c.Name}: {c.Population:N0} people, {c.MyLines.Count} lines, {c.MyLines.Count(m => m.Runs != null)} run");
        Lines(c, true); double a = Enumerable.Range(0, 5).Select(_ => Lines(c, true)).OrderBy(v => v).ElementAt(2); string fresh = Print_(c); Lines(c, false); int kept = c.WaysKept; double b = Enumerable.Range(0, 5).Select(_ => Lines(c, false)).OrderBy(v => v).ElementAt(2);
        Check("remembered ways give the same lines", Print_(c) == fresh); Check("and they are really used", c.WaysKept > kept, $"{c.WaysKept - kept} times"); Check("working the lines out is faster", b < a * 0.7, $"{a:0.0} ms before, {b:0.0} ms now");
        // take a street away that a bus uses, and put it back
        var use = c.MyLines.Where(m => m.Kind == TransitKind.Bus && m.Runs != null).SelectMany(m => m.Runs.Way).Select(w => w.e).FirstOrDefault(e => e.T.Kind == RoadKind.Street && e.Length > 60 && !c.MyLines.Any(m => m.Runs != null && m.Runs.Stops.Any(s => s.Track == e)));
        if (use == null) GD.Print("NOT COVERED: no street with a bus and without a stop"); else { c.Net.Remove(use); c.Net.Commit(); Lines(c, false); string now = Print_(c); Lines(c, true); Check("the same after a street under a bus is gone", now == Print_(c)); Check("and no line drives over it", !c.MyLines.Any(m => m.Runs != null && m.Runs.Way.Any(w => w.e == use))); }
        // the maps of the services: a regular round leaves the same maps as drawing them all anew
        for (int i = 0; i < 4; i++) c.StepDay(); c.Paused = true; void Now() { c.ServicesDirty = true; c.Tick(0); } Now(); float[][] All() => new[] { c.CovPolice, c.CovFire, c.CovHealth, c.CovSchool, c.CovHigh, c.CovCollege, c.CovCulture, c.CovPark }.Select(m => (float[])m.Clone()).ToArray(); int kept0 = c.MapsKept, drawn0 = c.MapsDrawn; Now(); Check("nothing changed: no map is drawn again", c.MapsDrawn == drawn0 && c.MapsKept == kept0 + 9); var one = All();
        var fund = c.Funding.ToDictionary(k => k.Key, k => k.Value); foreach (string k in fund.Keys) c.Funding[k] = fund[k] * 0.5f; Now(); var half = All(); foreach (string k in fund.Keys) c.Funding[k] = fund[k]; Now(); var two = All(); Check("less money shows on the map at once", Enumerable.Range(0, 8).Count(k => !half[k].SequenceEqual(one[k])) >= 4); Check("drawn anew they are the same to the last digit", Enumerable.Range(0, 8).All(k => two[k].SequenceEqual(one[k])));
        // the zoning label
        var free = c.Zones.CellsIn(new Rect2(0, 0, W.Size, W.Size)).Where(x => x.B == null).ToList(); var home = free.Where(x => x.Zone == Zone.ResLow).Take(3).ToList(); var shop = free.Where(x => x.Zone == Zone.ComLow).Take(2).ToList(); var far = free.Where(x => !c.TownAllowed(x.C)).Take(4).ToList(); double money = c.Money; bool was = c.Free; c.Free = false; c.Money = 1e9;
        string Say(System.Collections.Generic.List<ZoneCell> l, Zone z) => string.Join(" / ", ZoneTool.Tell(c, l, z).Select(q => q.text)); GD.Print($"free plots: {home.Count} houses, {shop.Count} shops, {far.Count} outside every center");
        if (home.Count == 3) { Check("same zone says so", Say(home, Zone.ResLow).StartsWith("Already Houses"), Say(home, Zone.ResLow)); Check("clearing counts", Say(home, Zone.None).StartsWith("Clear 3 plots"), Say(home, Zone.None)); Check("another zone is named", Say(home, Zone.ComLow).Contains("3 plots change from another zone"), Say(home, Zone.ComLow)); c.Money = 100; Check("too little money is said before", Say(home, Zone.ComLow).Contains("more than you have"), Say(home, Zone.ComLow)); c.Money = 1e9; }
        var tall = Enum.GetValues<Zone>().First(City.HighRise); if (far.Count > 0 && c.Centers.Count > 0) Check("high-rises outside a center", Say(far, tall) == "Only inside the circle of a city center", Say(far, tall));
        var built = c.Zones.CellsIn(new Rect2(0, 0, W.Size, W.Size)).Where(x => x.B != null && x.B.Civic == null && x.Zone == Zone.ResLow).Take(1).ToList(); if (built.Count > 0) Check("a building in the way is mentioned", Say(built, Zone.ComLow).Contains("1 building stays"), Say(built, Zone.ComLow)); c.Money = money; c.Free = was;
    }
}