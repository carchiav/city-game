using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// A part of a city whose streets have no way to the rest. --city file --days 60, and --case
/// none (nothing is cut), cut (as an ordinary district), base (as closed ground, City.Enclose), gone (cut, and its buildings taken away: what the city must look like with a base in it),
/// put (nothing cut: a small base is put down on open land and the city has to stay exactly the same), save (a base saved and opened again, and joined to the city by a road).
/// </summary>
public partial class IslandTest : Node3D
{
    int _bad; void Check(string n, bool ok) { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}"); }
    public override void _Ready()
    {
        try
        {
            var c = SaveGame.Load(ShotRig.Arg("city")); string what = ShotRig.Arg("case", "cut"); int days = int.Parse(ShotRig.Arg("days", "60")), size = int.Parse(ShotRig.Arg("size", "3000")); c.TrafficNow(); c.StepDay(); c.TrafficDone(); GD.Print($"{c.Name}: {c.Population:N0} people, {c.Buildings.Count:N0} buildings, {c.Net.Edges.Count:N0} roads, unlimited money {c.Free}");
            if (what is "put" or "save") Put(c, what == "save"); else Cut(c, what, days, size);
        }
        catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "ISLAND GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit();
    }

    void Cut(City c, string what, int days, int size)
    {
        // The district: neighborhoods beside each other, begun where the fewest streets have to go for it.
        List<RoadEdge> Edge(HashSet<Hood> s) { var l = new HashSet<RoadEdge>(); foreach (var h in s) foreach (var e in h.Edges) foreach (var n in new[] { e.A, e.B }) if (n.Outside || n.Edges.Any(x => x.Hood == null || !s.Contains(x.Hood))) l.Add(e); return l.ToList(); }
        HashSet<Hood> best = null; float bv = 1e9f; foreach (var h in c.Hoods.Where(h => h.People > 300).OrderByDescending(h => h.People).Take(40).ToList())
        {
            var s = new HashSet<Hood> { h }; while (s.Sum(x => x.People + x.Jobs) < size) { var next = s.SelectMany(x => x.Edges).SelectMany(e => e.A.Edges.Concat(e.B.Edges)).Select(e => e.Hood).Where(x => x != null && !s.Contains(x)).GroupBy(x => x).OrderByDescending(g => g.Count()).FirstOrDefault(); if (next == null) break; s.Add(next.Key); }
            float v = Edge(s).Count / (float)s.Sum(x => x.Edges.Count); if (s.Sum(x => x.People) > size * 0.3f && s.Sum(x => x.Jobs) > size * 0.15f && v < bv) (bv, best) = (v, s);
        }
        best ??= new HashSet<Hood> { c.Hoods.MaxBy(h => h.People + h.Jobs) }; var streets = best.SelectMany(h => h.Edges).ToHashSet(); var ids = c.Buildings.Values.Where(b => b.Edge != null && streets.Contains(b.Edge)).Select(b => b.Id).ToHashSet();
        GD.Print($"district: {string.Join(", ", best.Select(h => h.Name))}, {ids.Count} buildings, {streets.Count} streets"); var news = new Dictionary<string, int>(); Print(c, ids, "before");
        if (what != "none")
        {
            var cut = Edge(best); bool free = c.Free; c.Free = true; c.Bulldoze(cut); c.Free = free; ids.RemoveWhere(i => !c.Buildings.ContainsKey(i)); var mine = new HashSet<RoadNode>(); var from = streets.Where(e => c.Net.Edges.ContainsKey(e.Id) && !cut.Contains(e)).ToList();
            // Whatever hangs together with the biggest piece inside is the island.
            foreach (var e in from) { if (mine.Contains(e.A)) continue; var set = new HashSet<RoadNode> { e.A }; var q = new Stack<RoadNode>(); q.Push(e.A); while (q.Count > 0) { var n = q.Pop(); foreach (var x in n.Edges) if (set.Add(x.Other(n))) q.Push(x.Other(n)); } if (set.Count > mine.Count && !set.Any(n => n.Outside)) mine = set; }
            ids = c.Buildings.Values.Where(b => b.Edge != null && mine.Contains(b.Edge.A)).Select(b => b.Id).ToHashSet(); GD.Print($"cut {cut.Count} pieces of road; the island has {mine.Count} junctions and {ids.Count} buildings"); Check("there is an island", ids.Count > 40);
            if (what == "base") foreach (int i in ids) c.Enclose(c.Buildings[i]); if (what == "gone") { c.Free = true; foreach (int i in ids.ToList()) c.Bulldoze(c.Buildings[i]); c.Free = free; }
            Print(c, ids, "just cut");
        }
        int start = ids.Count; var stood = ids.ToHashSet(); c.Newsflash += n => { bool here = n.Where is { } p && c.HoodAtSpot(new Vector2(p.X, p.Z)) is { } h && h.Edges.Any(e => c.Buildings.Values.Any(b => b.Edge == e && stood.Contains(b.Id))); string k = (here ? "[island] " : "") + n.Text; news[k] = news.GetValueOrDefault(k) + 1; };
        for (int d = 1; d <= days; d++) { c.StepDay(); c.TrafficDone(); if (d == days / 4 || d == days / 2 || d == days) Print(c, ids, $"day {d}"); }
        foreach (var (k, n) in news.OrderByDescending(x => x.Value).Take(14)) GD.Print($"   news {n}x: {k}");
        if (what != "base") return; var left = ids.Where(c.Buildings.ContainsKey).Select(i => c.Buildings[i]).ToList(); Check($"nothing lost or given up ({left.Count} of {start}, {left.Count(b => b.State != BuildState.Active)} not in use)", left.Count == start && left.All(b => b.State == BuildState.Active && b.Powered && b.Watered && b.Burnt == 0)); Check("no news from the base", !news.Keys.Any(k => k.StartsWith("[island]")));
        var hoods = left.Select(c.HoodOf).Where(h => h != null).Distinct().ToList(); Check("no need or warning there", !hoods.Any(h => c.NeedsShown(h).Any())); Check("nobody counted there", hoods.All(h => h.People + h.Jobs == 0)); Drives(c, ids);
    }

    void Drives(City c, HashSet<int> ids)
    {
        var closed = c.Net.Edges.Values.Where(e => e.Closed).Select(e => e.Id).ToHashSet(); int cars = c.Traffic.Trips.Count(t => t.Mode == Mode.Car && ids.Contains(t.From) && ids.Contains(t.To)), over = c.Traffic.Trips.Count(t => t.Edges.Any(closed.Contains) && !t.Edges.All(closed.Contains)), strange = c.Traffic.Trips.Count(t => ids.Contains(t.From) != ids.Contains(t.To));
        Check($"cars drive inside ({cars} drawn trips, {closed.Count} closed streets, up to {c.Net.Edges.Values.Where(e => e.Closed).Select(e => e.TotalCars).DefaultIfEmpty().Max():N0} a day)", closed.Count > 0 && c.Net.Edges.Values.Any(e => e.Closed && e.TotalCars > 0)); Check($"none across ({over} by street, {strange} by building)", over == 0 && strange == 0);
    }

    void Print(City c, HashSet<int> ids, string when)
    {
        var l = ids.Where(c.Buildings.ContainsKey).Select(i => c.Buildings[i]).ToList(); var homes = l.Where(b => b.IsHome && b.State == BuildState.Active).ToList(); var jobs = l.Where(b => !b.IsHome && b.State == BuildState.Active).ToList(); var hoods = l.Select(c.HoodOf).Where(h => h != null).Distinct().ToList(); float lab = hoods.Sum(h => h.Labour); var es = l.Where(b => b.Edge != null).Select(b => b.Edge).Distinct().ToList();
        GD.Print($"{when,-9} city: {c.Population:N0} people, {c.Jobs:N0} jobs, out of work {c.Unemployment * 100:0.0}%, open jobs {c.OpenJobs:N0}, commute {c.AvgCommute:0.00}, content {c.Rating:0.0}, land {c.AvgLand:0.000}, education {c.Education:0.0}, drive {c.Traffic.CarShare * 100:0.0}%, power {c.PowerUsed:0}/{c.PowerMade:0}, water {c.WaterUsed:0}/{c.WaterMade:0}, demand {string.Join(" ", c.Demand.Select(d => $"{d:0}"))}, given up {c.Buildings.Values.Count(b => b.State == BuildState.Abandoned)}");
        if (l.Count > 0) GD.Print($"          part: {l.Count} buildings, {homes.Sum(b => b.Count):N0} people, {jobs.Sum(b => b.Count):N0} jobs, out of work {(lab > 0 ? hoods.Sum(h => h.Unemployed) / lab * 100 : 0):0.0}%, staffed {(jobs.Count > 0 ? jobs.Average(b => c.HoodOf(b)?.Staffed[(int)b.Dev] ?? 1) * 100 : 0):0}%, commute {(homes.Count > 0 ? homes.Average(b => b.Edge?.CommuteMin ?? 0) : 0):0.0}, given up {l.Count(b => b.State == BuildState.Abandoned)}, no power {l.Count(b => !b.Powered)}, no water {l.Count(b => !b.Watered)}, wanted {(l.Count > 0 ? l.Average(b => b.Desirability) : 0):0.00}, cars a street {(es.Count > 0 ? es.Average(e => e.TotalCars) : 0):0}, icons {string.Join(" ", hoods.SelectMany(c.NeedsShown).GroupBy(k => k).Select(g => $"{g.Key}x{g.Count()}"))}");
    }

    /// <summary>A few streets on open land in two copies of the city, in one of them with homes, workshops and an office of a base. After the same days both have to be the same city, number by number.</summary>
    void Put(City c, bool save)
    {
        var plain = SaveGame.Load(ShotRig.Arg("city")); plain.TrafficNow(); plain.StepDay(); plain.TrafficDone(); var none = Lay(plain, false); var made = Lay(c, true); if (none == null || made == null) return; var ids = made.Select(b => b.Id).ToHashSet(); GD.Print($"put down {made.Count} buildings, {made.Count(b => b.Edge != null)} on a street"); Check("buildings stand on their streets", made.Count > 6 && made.All(b => b.Edge != null));
        foreach (var x in new[] { plain, c }) for (int d = 0; d < 3; d++) { x.StepDay(); x.TrafficDone(); } var a = Row(plain); var b2 = Row(c); for (int i = 0; i < a.Count; i++) Check($"{a[i].Item1}: {a[i].Item2:0.####} without, {b2[i].Item2:0.####} with", Math.Abs(a[i].Item2 - b2[i].Item2) <= Math.Abs(a[i].Item2) * 0.003f + 0.002f); Drives(c, ids);
        if (!save) return; SaveGame.Save(c, "Island").Wait(); string file = System.IO.Path.Combine(SaveGame.Dir, "Island.city"); var o = SaveGame.Load(file); o.TrafficNow(); Check($"saved and opened: {o.Buildings.Values.Count(b => b.Base)} of {ids.Count}", o.Buildings.Values.Count(b => b.Base) == ids.Count && o.Buildings.Values.Where(b => b.Base).All(b => ids.Contains(b.Id) && b.Edge?.Closed == true)); Drives(o, ids);
        // One building of the city on its streets, as after a player joined them: they are ordinary streets then, and nobody from the base may drive out.
        var guest = o.Buildings[made[^1].Id]; guest.Base = false; o.TrafficNow(); Check("with a way in the streets are ordinary ones and the base keeps its cars to itself", o.Net.Edges.Values.All(e => !e.Closed) && !o.Traffic.Trips.Any(t => t.From != guest.Id && ids.Contains(t.From) || t.To != guest.Id && ids.Contains(t.To)));
    }
    List<Building> Lay(City c, bool lots)
    {
        float bx = 0, bz = 0; bool found = false; for (int z = 400; z < W.Size - 700 && !found; z += 60) for (int x = 400; x < W.Size - 700 && !found; x += 60)
        {
            var r = new Rect2(x, z, 330, 260); bool ok = true; for (int i = 0; i <= 330 && ok; i += 30) for (int k = 0; k <= 260 && ok; k += 26) ok = W.Inside(x + i, z + k, 20) && c.Hf.Sample(x + i, z + k) > 2 && c.Hf.Slope(x + i, z + k) < 0.12f; if (!ok || c.Net.EdgesIn(r.Grow(60)).Any() || c.BuildingsIn(r.Grow(40)).Any() || c.Rail.EdgesIn(r.Grow(40)).Any()) continue; (bx, bz, found) = (x, z, true);
        }
        Check("found open land", found); if (!found) return null; bool free = c.Free; c.Free = true; var n = new[] { new Vector2(bx + 15, bz + 40), new Vector2(bx + 315, bz + 40), new Vector2(bx + 315, bz + 200), new Vector2(bx + 15, bz + 200) }; var made = new List<Building>();
        for (int i = 0; i < 4; i++) { var plan = c.Planner.Plan(new List<Curve2> { Curve2.Line(n[i], n[(i + 1) % 4]) }, RoadType.Of(RoadKind.Street), 0, 0); if (!plan.Ok || c.BuildRoad(plan) == null) GD.Print("   road: " + plan.Error); }
        if (lots) for (int side = 0; side < 2; side++) for (int k = 0; k < 5; k++)
        {
            var look = side == 0 ? Look.SmallHouse : k == 4 ? Look.OfficeSmall : Look.Workshop; const int w = 3, d = 3; float half = d * W.Cell / 2 + 9, turn = side == 0 ? -MathF.PI / 2 : MathF.PI / 2; var at = new Vector2(bx + 60 + k * 50, side == 0 ? bz + 40 + half : bz + 200 - half); if (c.PlaceError(City.FreeQuad(at, turn, w, d), look) is { } why) { GD.Print("   building: " + why); continue; }
            if (c.PlaceFree(look, 1, 1, 77 + k * 31, at, turn, w, d, false) is { } b) { c.Enclose(b); made.Add(b); }
        }
        c.Free = free; return made;
    }
    static List<(string, float)> Row(City c)
    {
        var l = new List<(string, float)> { ("people", c.Population), ("jobs", c.Jobs), ("out of work", c.Unemployment), ("open jobs", c.OpenJobs), ("commute", c.AvgCommute), ("land", c.AvgLand), ("air", c.AvgAir), ("crime", c.AvgCrime), ("education", c.Education), ("health", c.Health), ("power", c.PowerUsed), ("water", c.WaterUsed), ("garbage", c.GarbageMade), ("streets in repair", c.RoadState), ("drive", c.Traffic.CarShare), ("walk", c.Traffic.WalkShare), ("money", (float)c.Money) }; for (int d = 0; d < c.Supply.Length; d++) { l.Add(($"supply {d}", c.Supply[d])); l.Add(($"demand {d}", c.Demand[d])); } return l;
    }
}