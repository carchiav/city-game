using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Long runs without a picture. "centers": what the skyline looks like with none, one and three centers. "ages": whether deaths come in waves over fifty years.</summary>
public partial class Long : Node
{
    int _bad; void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    public override void _Ready() { try { foreach (string w in ShotRig.Arg("what", "centers,ages").Split(',')) if (w == "centers") Centers(); else Ages(); } catch (Exception e) { GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "LONG GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }
    static City Flat() { var c = City.Founded(Difficulty.Relaxed, 4); c.CivicSize = BuildingFactory.CivicSize; c.Free = true; c.Boost = true; for (int i = 0; i < c.Hf.H.Length; i++) c.Hf.H[i] = 14; c.Prepare(); return c; }

    void Centers()
    {
        const float O = 3400, S = 104; const int N = 13; float mid = O + S * N / 2; var m = new Vector2(mid, mid); var tall = new Dictionary<int, float>();
        foreach (int n in new[] { 0, 1, 3 })
        {
            var c = Flat(); var at = n == 1 ? new[] { m } : n == 3 ? new[] { m + new Vector2(-400, -400), m + new Vector2(420, -300), m + new Vector2(0, 430) } : Array.Empty<Vector2>(); float r = n == 1 ? 640 : 330; foreach (var q in at) c.Centers.Add((q, r));
            for (int i = 0; i <= N; i++) { SimTest.Road(c, i % 3 == 0 ? RoadKind.Avenue : RoadKind.Road, new Vector2(O + i * S, O), new Vector2(O + i * S, O + N * S)); SimTest.Road(c, i % 3 == 0 ? RoadKind.Avenue : RoadKind.Road, new Vector2(O, O + i * S), new Vector2(O + N * S, O + i * S)); } SimTest.Road(c, RoadKind.Avenue, new Vector2(0, O), new Vector2(O, O)); SimTest.Road(c, RoadKind.Road, new Vector2(O + N * S, O), new Vector2(O + N * S + 900, O)); for (int k = 0; k < 5; k++) { SimTest.Civic(c, Look.GasPlant, new Vector2(O + N * S + 100 + k * 160, O + 60)); SimTest.Civic(c, Look.GasPlant, new Vector2(O + N * S + 100 + k * 160, O - 60)); SimTest.Civic(c, Look.WaterPump, new Vector2(O - 200 - k * 90, O + 50)); SimTest.Civic(c, Look.WaterPump, new Vector2(O - 200 - k * 90, O - 50)); }
            c.FinishAll(); int half = c.PaintZone(c.Zones.CellsIn(new Rect2(O - 60, O - 60, N * S + 120, N * S + 120)), Zone.ComHigh); if (n > 0) c.PaintZone(c.Zones.CellsIn(new Rect2(O - 60, O - 60, N * S + 120, N * S + 120)).Where(q => q.Zone == Zone.None).ToList(), Zone.ResHigh);
            for (int i = 0; i < c.LandValue.Length; i++) c.LandValue[i] = 0.6f; for (int d = 0; d < 2 * 365; d++) c.StepDay();
            var b = c.Buildings.Values.Where(x => x.Civic == null && x.State == BuildState.Active).ToList(); float H(Building x) => BuildingFactory.HeightFor(x.Look, x.Spec.Stage); var town = b.Where(x => x.Zone == Zone.ComHigh).ToList(); float Mean(IEnumerable<Building> l) { var q = l.ToList(); return q.Count == 0 ? 0 : q.Average(H); }
            GD.Print($"=== {n} centers: {half} Downtown plots, {c.Population:N0} people, {c.Jobs:N0} jobs, {town.Count} Downtown buildings, homes {town.Where(x => x.IsHome).Sum(x => x.Count):N0} people and {town.Where(x => !x.IsHome).Sum(x => x.Count):N0} jobs in them");
            if (n == 0) { tall[0] = Mean(town); GD.Print($"     {Mean(town):0} m on average, tallest {town.Max(H):0}"); continue; }
            var rings = new List<string>(); float last = 0, first = 0; for (int k = 0; k < 5; k++) { var l = town.Where(x => { float d = at.Min(q => q.DistanceTo(x.Center)) / r; return d >= k * 0.2f && d < k * 0.2f + 0.2f; }).ToList(); rings.Add($"{k * 20}-{k * 20 + 20}%: {Mean(l):0} m ({l.Count})"); last = Mean(l); } first = Mean(town.Where(x => at.Min(q => q.DistanceTo(x.Center)) < r * 0.4f)); /* the inner 40 %: the innermost ring alone has only a handful of buildings */ float flats = Mean(b.Where(x => x.Zone == Zone.ResHigh)), peak = at.Average(q => town.Where(x => x.Center.DistanceTo(q) < r * 0.3f).Select(H).DefaultIfEmpty().Max()); tall[n] = peak;
            GD.Print("     by distance: " + string.Join(", ", rings)); GD.Print($"     Apartments {flats:0} m, highest at the centers {peak:0} m"); Check("heights fall from the center", first > last * 1.8f, $"{first:0} to {last:0} m"); Check("the edge is about as high as Apartments", MathF.Abs(last - flats) < 16, $"{last:0} and {flats:0} m"); Check("no Downtown outside the circles", town.All(x => at.Min(q => q.DistanceTo(x.Center)) < r + 26));
            float hm = town.Where(x => x.IsHome).Sum(x => x.Count), jb = town.Where(x => !x.IsHome).Sum(x => x.Count); Check("Downtown mixes homes and work", hm > 0.12f * (hm + jb) && jb > 0.2f * (hm + jb), $"{hm:N0} people, {jb:N0} jobs");
        }
        Check("several centers have lower peaks than one", tall[3] < tall[1], $"{tall[1]:0} and {tall[3]:0} m");
    }

    void Ages()
    {
        var c = City.Founded(Difficulty.Relaxed, 4); c.CivicSize = BuildingFactory.CivicSize; c.Free = true; for (int i = 0; i < c.Hf.H.Length; i++) c.Hf.H[i] = 14; c.Prepare(); const float ox = 3000, oz = 4096; SimTest.StarterTown(c, ox, oz); SimTest.ZoneRect(c, Zone.ResLow, ox + 64, oz - 448, ox + 960, oz - 120); SimTest.ZoneRect(c, Zone.ResMed, ox + 64, oz - 120, ox + 960, oz - 20); SimTest.ZoneRect(c, Zone.ComLow, ox + 64, oz - 60, ox + 960, oz + 60); SimTest.ZoneRect(c, Zone.IndMed, ox + 64, oz + 230, ox + 960, oz + 460); SimTest.ZoneRect(c, Zone.ResMed, ox + 64, oz + 64, ox + 960, oz + 228); foreach (var (l, x, y) in new[] { (Look.CoalPlant, 2000f, 120f), (Look.WaterTower, 2400f, 60f), (Look.WaterPump, 2600f, -60f), (Look.ElementarySchool, 4000f, -300f), (Look.Landfill, 1500f, 120f), (Look.PoliceStation, 4000f, 60f), (Look.FireStation, 4000f, 160f), (Look.Clinic, 3040f, -250f), (Look.LargePark, 4060f, -420f), (Look.HighSchool, 3040f, -420f) }) SimTest.Civic(c, l, new Vector2(x, oz + y)); c.FinishAll(); c.Utilities(); var dead = new List<(float dead, float born, int pop, float old)>(); int month = -1; int years = int.Parse(ShotRig.Arg("years", "40")); for (int d = 0; d < years * 365; d++) { c.StepDay(); if (c.Current is { } l) c.Answer(l, 0); if (c.Date.Month == month) continue; month = c.Date.Month; dead.Add((c.Died, c.Born, c.Population, c.Cohort.Skip(13).Sum())); }
        c.GapReport(); GD.Print("     lots: " + string.Join(", ", c.Buildings.Values.Where(b => !b.IsHome && b.Civic == null).GroupBy(b => b.Look).OrderByDescending(g => g.Count()).Select(g => $"{g.Key} {g.Count()}"))); GD.Print($"     levels: {string.Join(" ", Enumerable.Range(1, 5).Select(k => $"{k}:{c.Buildings.Values.Count(b => b.Civic == null && b.Level == k)}"))}");
        // Each month against the average of the year around it, once the town has filled up.
        float worst = 0; for (int i = 18; i < dead.Count - 6; i++) { float mean = dead.Skip(i - 6).Take(13).Average(x => x.dead / Math.Max(1, x.pop)), now = dead[i].dead / Math.Max(1, dead[i].pop); if (mean > 0) worst = Math.Max(worst, MathF.Abs(now / mean - 1)); } for (int i = 0; i < dead.Count; i += 60) GD.Print($"     year {i / 12}: {dead[i].pop:N0} people, {dead[i].born:0.0} born and {dead[i].dead:0.0} died that month, {dead[i].old * 100:0}% over 65"); Check("no wave of deaths", worst < 0.25f, $"the worst month is {worst * 100:0}% off the year around it, over {years} years"); float lo = dead.Skip(120).Min(x => x.old), hi = dead.Skip(120).Max(x => x.old); Check("the share of old people stays believable", lo > 0.04f && hi < 0.30f, $"{lo * 100:0}% to {hi * 100:0}%");
    }
}
