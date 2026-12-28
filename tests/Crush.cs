using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Does congestion build up, and does it cost something? More and more apartments on one street, and a town whose people all leave the map over one road; then the same with a wider one (--part street|out). And power that runs short, little by little (--part short).</summary>
public partial class Crush : Node
{
    static readonly Vector2 P = new(4096, 4096); int _bad; void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    public override void _Ready() { try { string part = ShotRig.Arg("part", "all"); if (part == "city") Healthy(); else if (part is "all" or "street") Street(); if (part is "all" or "out") Out(); if (part is "all" or "short") Short(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "CRUSH GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }
    /// <summary>How many neighborhoods of a saved city show the traffic icon (--part city --city file).</summary>
    void Healthy()
    {
        var c = SaveGame.Load(ShotRig.Arg("city")); while (c.Current is { } l) c.Answer(l, 0); c.TrafficNow(); Days(c, 3); var hs = c.Hoods.Where(h => h.People + h.Jobs > 300).ToList(); var warn = hs.Where(h => c.NeedsShown(h).Contains(NeedKind.Traffic)).ToList();
        GD.Print($"  {c.Name}: {warn.Count} of {hs.Count} neighborhoods ask for better roads; time lost, from the least: {string.Join(" ", hs.Select(h => c.FactsOf(h).Late).OrderBy(x => x).Where((x, i) => i % Math.Max(1, hs.Count / 12) == 0).Select(x => x.ToString("0.00")))}"); foreach (var h in warn.Take(8)) { var f = c.FactsOf(h); GD.Print($"    {h.Name}: jam {f.Jam:0.00}, late {f.Late:0.00} at {f.WorstJam?.Name} ({f.WorstJam?.T.Kind}, {Math.Max(f.WorstJam?.Fill[0] ?? 0, f.WorstJam?.Fill[1] ?? 0):0.00} full)"); } GD.Print($"  {hs.Count(h => c.NeedsShown(h).Contains(NeedKind.Transit))} ask for transit; within a walk of a stop on average {hs.Average(h => c.FactsOf(h).Transit) * 100:0}%"); Check("most neighborhoods are content with their roads", warn.Count <= hs.Count * 0.25f, $"{warn.Count} of {hs.Count}");
    }
    static City Flat() { var c = City.Founded(Difficulty.Relaxed, 4); c.Name = "Crush"; c.CivicSize = BuildingFactory.CivicSize; c.NameMaker = Names.Make; c.Free = true; c.NextEvent = 1e9; c.ChapterNo = City.Chapters.Length; for (int i = 0; i < c.Hf.H.Length; i++) c.Hf.H[i] = 14; c.Prepare(); return c; }
    static void R(City c, RoadKind k, float x0, float z0, float x1, float z1) => SimTest.Road(c, k, P + new Vector2(x0, z0), P + new Vector2(x1, z1));
    static int Put(City c, Look k, float x0, float z0, float x1, float z1, int most, int w, int d) { int n = 0; for (float z = z0; z <= z1 && n < most; z += 100) for (float x = x0; x <= x1 && n < most; x += 45) foreach (int s in new[] { -1, 1 }) { if (n >= most) break; var b = c.PlaceFree(k, 5, 2, n & 7, P + new Vector2(x, z + s * 26), s > 0 ? -MathF.PI / 2 : MathF.PI / 2, w, d, false); if (b == null) continue; b.State = BuildState.Active; b.Occupancy = 0.9f; b.Progress = 1; n++; } return n; }
    /// <summary>Power, water and a trash works on a road of their own.</summary>
    static void Works(City c) { R(c, RoadKind.Road, 1000, c.Net.Nearest(P + new Vector2(1000, 280), 5, out _) == null ? 200 : 300, 1000, 900); R(c, RoadKind.Road, 700, 900, 2200, 900); foreach (var k in new[] { Look.GasPlant, Look.WaterPump, Look.GasPlant, Look.WaterPump, Look.WaterPump, Look.Incinerator }) for (int i = 0; i < 60; i++) { var pl = c.PlanCivic(CivicDef.Of(k), P + new Vector2(760 + i * 24, 900 + (i % 2 == 0 ? 60 : -60))); if (pl.Error == null && pl.Lost == 0 && c.PlaceCivic(pl) is { } b) { b.State = BuildState.Active; b.Progress = 1; break; } if (i == 59) GD.Print("  no room for " + k + ": " + pl.Error); } }
    const Look Home = Look.ApartmentTower; static void Days(City c, int n) { for (int i = 0; i < n; i++) { c.StepDay(); c.TrafficDone(); while (c.Current is { } l) c.Answer(l, 0); if (c.Money < 5e7) c.Money = 5e8; } }
    sealed record Seen(float Full, float Blocked, float Trip, float Exit, float NoWork, float Like, float Filled, float Out, float Cars, string Need);
    Seen Look_(City c, string name, RoadEdge e)
    {
        var homes = c.Buildings.Values.Where(b => b.IsHome && b.State != BuildState.Abandoned && b.Edge != null).ToList(); var h = c.Hoods.OrderByDescending(q => q.People).First(); var s = new Seen(Math.Max(e.Fill[0], e.Fill[1]), Math.Max(e.Blocked[0], e.Blocked[1]), homes.Average(b => b.Edge.CommuteMin), h.Exit, h.Unemployed / Math.Max(1, h.Labour), homes.Average(b => b.Desirability), homes.Average(b => b.Occupancy), c.OutCommuters, e.Cars[0] + e.Cars[1], string.Join(", ", c.NeedsShown(h)) + $" (jam shown {(c.Hoods.FirstOrDefault(q => c.NeedsShown(q).Contains(NeedKind.Traffic)) is { } q0 ? (q0 == h ? "here" : "where it is, next door") + " for " + c.FactsOf(q0).Held?.Name : "nowhere")}, traffic {h.Need[(int)NeedKind.Traffic]:0.00}, jam {c.FactsOf(h).Jam:0.00}, late {c.FactsOf(h).Late:0.00} at {c.FactsOf(h).WorstJam?.Name}, {c.FactsOf(h).WorstJam?.Fill[0]:0.00})");
        GD.Print($"  {name,-34} {homes.Sum(b => (float)b.Homes),6:0} homes, {c.Population,6:N0} people | road {s.Cars,6:0} cars a day, {s.Full * 100,4:0}% full, blocked {s.Blocked * 100,3:0}% | trip to work {s.Trip,4:0} min, way out {s.Exit,4:0} s | out of work {s.NoWork * 100,3:0}%, {s.Out,5:0} work outside | homes liked {s.Like:0.00}, {s.Filled * 100:0}% lived in, given up {c.Buildings.Values.Count(b => b.State == BuildState.Abandoned)} | {s.Need}"); return s;
    }
    /// <summary>One small plant and more and more homes: a warning before it is too late, and a loss that grows with what is missing.</summary>
    void Short()
    {
        GD.Print("More and more homes on one power plant"); var c = Flat(); var news = new List<(string t, float full)>(); c.Newsflash += x => { if (x.Text.Contains("ower")) news.Add((x.Text, c.PowerUsed / c.PowerMade)); }; foreach (float z in new[] { -200f, -100, 0, 100, 200 }) R(c, RoadKind.Road4, -1600, z, 1000, z); foreach (float x in new[] { -1600f, -1000, -400, 200, 1000 }) R(c, RoadKind.Road4, x, -200, x, 200); Works(c); foreach (var b in c.Buildings.Values.Where(b => b.Look == Look.GasPlant).ToList()) c.TearDown(b); /* the trash works makes a little */ Days(c, 3); float before = 0, first = 0, worst = 0;
        for (int k = 0; k < 60 && worst == 0; k++) { Put(c, Home, -1570 + k % 10 * 250, -200 + k / 10 * 100, -1570 + k % 10 * 250 + 200, -200 + k / 10 * 100, c.PowerUsed > c.PowerMade * 0.8f ? 1 : 3, 4, 4); Days(c, 2); float full = c.PowerUsed / c.PowerMade; if (ShotRig.Arg("trace") == "1") GD.Print($"    {k}: {c.PowerUsed:0.0} of {c.PowerMade:0.0}, {c.Population} people"); if (full < 1) before = c.PowerLoss; else if (first == 0) { first = c.PowerLoss; GD.Print($"  {full * 100:0}% used: contentment loses {first:0.0}"); } else if (full > 1.4f) { worst = c.PowerLoss; GD.Print($"  {full * 100:0}% used: contentment loses {worst:0.0}"); } }
        foreach (var (t, full) in news) GD.Print($"  at {full * 100:0}%: {t}"); Check("nothing is lost while there is enough", before == 0); Check("the loss begins small and grows", first < 7 && worst > first && worst > 12, $"{first:0.0} to {worst:0.0}"); Check("one warning before the first home goes dark", news.Count(n => n.full < 1) == 1 && news.Any(n => n.full > 1), $"{news.Count} messages");
    }
    static RoadEdge At(City c, float x, float z) => c.Net.Nearest(P + new Vector2(x, z), 20, out _); static void Wider(City c, RoadKind k, Func<RoadEdge, bool> which) { foreach (var e in c.Net.Edges.Values.Where(which).ToList()) if (!c.UpgradeRoad(e, RoadType.Of(k), false, out string why)) GD.Print("  not wider: " + why); c.TrafficDone(); }

    void Street()
    {
        GD.Print("Apartments at the end of one street, jobs at the other"); Seen first = null, last = null, wide = null; foreach (int n in new[] { 6, 24, 80 })
        {
            var c = Flat(); foreach (float z in new[] { -200f, -100, 0, 100, 200 }) { R(c, RoadKind.Road4, -700, z, -200, z); R(c, RoadKind.Road, 500, z, 1000, z); } foreach (float x in new[] { -700f, -450, -200 }) R(c, RoadKind.Road4, x, -200, x, 200); foreach (float x in new[] { 500f, 750, 1000 }) R(c, RoadKind.Road, x, -200, x, 200); R(c, RoadKind.Street, -200, 0, 500, 0);
            int homes = Put(c, Home, 530, -200, 720, 200, n / 2, 4, 4) + Put(c, Home, 780, -200, 970, 200, n - n / 2, 4, 4), jobs = Put(c, Look.OfficeTower, -670, -200, -480, 200, n, 4, 4) + Put(c, Look.OfficeTower, -420, -200, -230, 200, n, 4, 4); Works(c); Days(c, 40); var s = Look_(c, $"{homes} buildings, two-lane street", At(c, 150, 0)); first ??= s; last = s;
            if (n == 80) { c.Money = 5e8; Wider(c, RoadKind.Avenue, e => MathF.Abs(e.C.At(e.Length / 2).Y - P.Y) < 5 && e.C.At(e.Length / 2).X - P.X is > -200 and < 500); Days(c, 40); wide = Look_(c, "the same, street made an avenue", At(c, 150, 0)); }
        }
        Check("more homes fill the street", last.Full > first.Full * 2.5f && last.Full > 1, $"{first.Full * 100:0}% to {last.Full * 100:0}%"); Check("the trip to work gets much longer", last.Trip > first.Trip * 1.4f, $"{first.Trip:0} to {last.Trip:0} min"); Check("the homes are liked less", last.Like < first.Like - 0.06f, $"{first.Like:0.00} to {last.Like:0.00}"); Check("the neighborhood asks for a better road", last.Need.Contains("(jam shown ") && !last.Need.Contains("(jam shown nowhere"), last.Need); Check("a wider road helps", wide.Trip < last.Trip * 0.8f && wide.Full < last.Full * 0.7f && last.Trip - wide.Trip > 10, $"{last.Trip:0} to {wide.Trip:0} min, {last.Full * 100:0}% to {wide.Full * 100:0}% full, liked {last.Like:0.00} to {wide.Like:0.00}");
    }
    void Out()
    {
        GD.Print("A town without jobs of its own, one road off the map"); Seen first = null, last = null, wide = null; foreach (int n in new[] { 6, 24, 80 })
        {
            var c = Flat(); foreach (float z in new[] { -300f, -200, -100, 0, 100, 200, 300 }) R(c, RoadKind.Road, 500, z, 1000, z); foreach (float x in new[] { 500f, 750, 1000 }) R(c, RoadKind.Road, x, -300, x, 300); R(c, RoadKind.Street, -4096, 0, 500, 0); int homes = Put(c, Home, 530, -300, 720, 300, n / 2, 4, 4) + Put(c, Home, 780, -300, 970, 300, n - n / 2, 4, 4); Works(c); Days(c, 40); GD.Print($"  ways out {c.Connections}"); var s = Look_(c, $"{homes} buildings, two-lane way out", At(c, 150, 0)); first ??= s; last = s;
            if (n == 80) { c.Money = 5e8; Wider(c, RoadKind.Avenue, e => MathF.Abs(e.C.At(e.Length / 2).Y - P.Y) < 5 && e.C.At(e.Length / 2).X - P.X < 500); Days(c, 40); wide = Look_(c, "the same, way out made an avenue", At(c, 150, 0)); }
        }
        Check("more people fill the way out", last.Full > first.Full * 2 && last.Full > 0.8f, $"{first.Full * 100:0}% to {last.Full * 100:0}%"); Check("the way out gets slower", last.Exit > first.Exit * 1.3f, $"{first.Exit:0} to {last.Exit:0} s"); Check("more people find no work", last.NoWork > first.NoWork + 0.05f, $"{first.NoWork * 100:0}% to {last.NoWork * 100:0}%"); Check("the neighborhood asks for a better road", last.Need.Contains("(jam shown ") && !last.Need.Contains("(jam shown nowhere"), last.Need); Check("a wider way out helps", wide.Exit < last.Exit * 0.85f && wide.NoWork < last.NoWork - 0.03f && wide.Out > last.Out, $"{last.Exit:0} to {wide.Exit:0} s, out of work {last.NoWork * 100:0}% to {wide.NoWork * 100:0}%, {last.Out:0} to {wide.Out:0} work outside");
    }
}