using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

public sealed partial class City
{
    /// <summary>For tests: gives a building up at once.</summary>
    public void GiveUp(Building b) { b.State = BuildState.Abandoned; b.Occupancy = 0; BuildingChanged?.Invoke(b); }
    /// <summary>For tests (Hold --who 1): which homes are being left or given up, and what pulls the appeal of such a spot down, in points of the score.</summary>
    public IEnumerable<string> WhoLeaves()
    {
        yield return $"demand {string.Join(" ", Demand.Select(d => d.ToString("0.00")))}; garbage {GarbageLoad:0.00}; fine trip {TripFine:0.0} min";
        foreach (var g in _grown.Where(b => b.IsHome && b.Edge != null).GroupBy(b => (b.Dev, bad: b.State == BuildState.Abandoned || b.Unhappy > 0)).OrderBy(g => g.Key.Dev).ThenBy(g => g.Key.bad))
        {
            var l = g.ToList(); if (l.Count > 4000) l = l.Where((_, i) => i % (l.Count / 4000 + 1) == 0).ToList(); var s = l.Select(b => SpotFor(b.Dev, b.Center, b.Edge)).ToList(); float M(System.Func<PlotSpot, float> f) => s.Average(f);
            yield return $"{g.Key.Dev} {(g.Key.bad ? "LEFT" : "fine")} {g.Count(),7}: appeal {l.Average(b => b.Desirability):0.00}, full {l.Average(b => b.Occupancy):P0}, commute {l.Average(b => b.Edge.CommuteMin):0} min, jobless {l.Average(b => b.Edge.Jobless):0.00}; land {M(x => x.Land):0.00} air {M(x => x.Air):0.00} crime {M(x => x.Crime):0.00} noise {M(x => x.Noise):0.00} park {M(x => x.Park):0.00} school {M(x => x.School):0.00} health {M(x => x.Health):0.00} police {M(x => x.Police):0.00} trip {M(x => x.Trip):0.00} drawback {s.Average(x => Drawback(g.Key.Dev, x.NoParking, x.NoFire, x.Litter)):0.00}";
        }
        var smoke = Buildings.Values.Where(b => b.Civic?.Air > 0).Select(b => b.Center).ToList(); var gone = _grown.Where(b => b.IsHome && b.State == BuildState.Abandoned).ToList(); if (gone.Count == 0) yield break; var some = gone.Where((_, i) => i % (gone.Count / 2000 + 1) == 0).ToList(); float n = some.Count;
        bool Fast(Building b, float r) => Net.EdgesIn(new Rect2(b.Center, Vector2.Zero).Grow(r)).Any(e => e.T.Fast); bool Busy_(Building b) => Net.EdgesIn(new Rect2(b.Center, Vector2.Zero).Grow(120)).Any(e => !e.T.Fast && e.TotalCars > 6000);
        yield return $"given up {gone.Count}: {some.Count(b => smoke.Any(p => p.DistanceTo(b.Center) < 350)) / n:P0} within 350 m of a plant with smoke ({smoke.Count} of them), {some.Count(b => Fast(b, 150)) / n:P0} within 150 m of a freeway, {some.Count(b => Busy_(b)) / n:P0} within 120 m of a busy street, {some.Count(b => some.Count(o => o.Center.DistanceTo(b.Center) < 200) > 6) / n:P0} beside many others; appeal of the spot now: {string.Join(", ", new[] { 0f, 0.15f, 0.26f, 0.35f, 0.44f, 9 }.Select(t => $"{some.Count(b => Score(b.Dev, b.Center, b.Edge) < t) / n:P0} under {t}"))}";
        yield return "most of them in: " + string.Join(", ", _grown.Where(b => b.IsHome && (b.State == BuildState.Abandoned || b.Unhappy > 0)).GroupBy(b => HoodOf(b)?.Name ?? "nowhere").OrderByDescending(g => g.Count()).Take(14).Select(g => $"{g.Key} {g.Count()}"));
    }
}