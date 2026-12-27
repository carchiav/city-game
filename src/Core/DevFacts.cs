using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>The numbers the simulation runs on, as they are, for dev mode.</summary>
public sealed partial class City
{
    /// <summary>Everything the equations know about one neighborhood.</summary>
    public IEnumerable<(string k, string v)> DevOf(Hood h)
    {
        var f = FactsOf(h); yield return ("Id, streets, span", $"{h.Id}, {h.Edges.Count}, {Units.Len(h.Span)}"); yield return ("Wished size, has", $"{HoodWish:N0}, {h.People + h.Jobs:N0}"); yield return ("Minutes to the map edge", $"{h.Exit / 60:0.0}"); yield return ("Tallest built, stage", $"{Ceiling(h, out string why)}{(why != null ? ": " + why : "")}");
        for (int k = 0; k < 3; k++) yield return (SkillName[k], $"{h.Workers[k]:0} people, {h.Offered[k]:0} jobs, {h.Filled[k]:0} filled, {h.Jobless[k] * 100:0}% idle, wage {h.Wage[k]:0.00}, earns {h.Income[k]:0.00}");
        for (int d = 0; d < (int)Dev.Count; d++) if (h.Want[d] > 0.5f || h.Supply[d] > 0.5f || h.Room[d] > 0) yield return (Lots.DevShort[d], $"wants {h.Want[d]:0}, has {h.Supply[d]:0}, {h.Room[d]:0} plots free, bar {h.Bar[d]:+0.00;-0.00}, staff {h.Staffed[d] * 100:0}%");
        for (int i = 0; i < (int)NeedKind.Count; i++) if (h.Need[i] > 0.02f) yield return (NeedName[i], $"{h.Need[i]:0.00}{(h.Seen[i] > 0 ? "  shown" : "")}");
        yield return ("Walk, ride, drive", $"{h.OnFoot:0.000}  {h.Riding:0.000}  {h.Driving:0.000}"); yield return ("Cars a home, without", $"{h.CarsAHome:0.00}, {h.WithoutCar:0.00}, near a stop {h.Rides:0.00}"); yield return ("Ride, drive, crowding", $"{h.RideMin:0.0} min, {h.DriveMin:0.0} min, {f.Crowd:0.00}"); yield return ("Parking lack, places", $"{f.Lack:0.000}, {f.Bays:0}"); yield return ("Jam, wear", $"{f.Jam:0.000}, {f.Wear:0.000}"); yield return ("Fire, police, health, parks", $"{f.Fire:0.00}  {f.Police:0.00}  {f.Health:0.00}  {f.Parks:0.00}");
    }
    public IEnumerable<(string k, string v)> DevOf(RoadEdge e)
    {
        yield return ("Id, junctions, slot", $"{e.Id}, {e.A.Id} to {e.B.Id}, {e.Slot}"); yield return ("Neighborhood", e.Hood?.Name ?? "none"); yield return ("Lanes, room for", $"{e.T.Fwd}+{e.T.Back}, {Storage(e, 0) * Junctions.Real:0} cars each way"); for (int w = 0; w < (e.T.OneWay ? 1 : 2); w++) { int q = w; yield return (w == 0 ? "Forward" : "Back", $"{Junctions.Flow(e, q, Hour):0}/h, in {e.Inflow[q]:0}/h, queue {e.Queue[q]:0.0}, full {e.Fill[q]:0.00}, blocked {e.Blocked[q]:0.00}, {e.Time[q]:0} s"); yield return ("   to work, home, other", $"{e.Why[q]:0}, {e.Why[2 + q]:0}, {e.Why[4 + q]:0} a day"); }
        yield return ("Parking day, night", $"{e.ParkDay:0.00}, {e.ParkNight:0.00} of {KerbBays(e):0}, search {e.ParkSearch:0} s"); yield return ("Wear, crash", $"{e.Wear:0.000}, {(e.Crash > 0 ? $"{e.Crash:0.0} h left" : "none")}"); yield return ("Trip to work, freight", $"{e.CommuteMin:0.0} min, {e.FreightMin:0.0} min"); yield return ("Customers, jobs near", $"{e.Customers:0.000}, {e.JobsNear:0}"); yield return ("Out of work", $"{e.Jobless * 100:0.0}%"); yield return ("Supply network", $"{e.Comp}"); yield return ("Extras", e.Opt.ToString());
    }
    public IEnumerable<(string k, string v)> DevOf(Building b)
    {
        int i = W.SimIndex(b.Center.X, b.Center.Y); yield return ("Id, look, seed", $"{b.Id}, {b.Look}, {b.Spec.Seed}"); yield return ("Lot, size, zone", $"{b.Spec.WidthCells} x {b.Spec.DepthCells}, stage {b.Spec.Stage} (built {b.Stage0}), {b.Zone}"); yield return ("Kind", Lots.DevShort[(int)b.Dev]); yield return ("Full, capacity", $"{b.Occupancy * 100:0}%, {b.Capacity}"); yield return ("Desirability, growth", $"{b.Desirability:0.000}, {b.Growth:+0.00;-0.00}"); if (b.Civic == null && b.Edge != null) { yield return ("Quality for next level", $"{Quality(b):0.000}, needs {(b.Level < 5 ? LevelNeeds[b.Level - 1] : 0):0.00}"); foreach (var d in Lots.ByZone[(int)b.Zone].DefaultIfEmpty(b.Dev)) yield return ($"Score for {Lots.DevShort[(int)d]}", $"{Score(d, b.Center, b.Edge):0.000}, city bar {DemandBar[(int)d]:+0.00;-0.00}"); }
        yield return ("Days unhappy, age", $"{b.Unhappy:0}, {b.Age:0}"); yield return ("Land, air, noise, crime", $"{LandValue[i]:0.00}  {Air[i]:0.00}  {Noise[i]:0.00}  {Crime[i]:0.00}"); yield return ("Police, fire, health, school", $"{CovPolice[i]:0.00}  {CovFire[i]:0.00}  {CovHealth[i]:0.00}  {CovSchool[i]:0.00}"); yield return ("Uses power, water", $"{Lots.PowerUse(b) * MW * 1000:0} kW, {Lots.WaterUse(b):0.00}"); yield return ("Neighborhood", HoodOf(b)?.Name ?? "none"); yield return ("Fire risk a week", $"{Risk(b) * 7 * 100:0.0000}%");
    }
    public IEnumerable<(string k, string v)> DevCity()
    {
        var t = Traffic; yield return ("Date, clock, beat", $"{Date:d MMM yyyy}, {Hour:0.00}, {_beat}"); yield return ("Buildings, roads, junctions", $"{Buildings.Count:N0}, {Net.Edges.Count:N0}, {Net.Nodes.Count:N0}"); yield return ("Neighborhoods, wished size", $"{Hoods.Count}, {HoodWish:N0}"); yield return ("Traffic run", $"{t.Millis:0} ms, {t.Trips.Count:N0} trips drawn"); yield return ("Walk, bus, rail, drive", $"{t.WalkShare * 100:0}  {t.BusShare * 100:0}  {t.RailShare * 100:0}  {t.CarShare * 100:0} %"); yield return ("Region, wages", $"{Region:0.000}, {WageAvg:0.000}"); yield return ("Jobs outside, prices", $"{OutsideJobs():N0}, {Prices:0.000}"); yield return ("Fullest junction", $"{(Net.Nodes.Count == 0 ? 0 : Net.Nodes.Values.Max(n => n.Factor)):0.00}"); yield return ("Crashes, fires now", $"{_crashed.Count}, {Blazes.Count}"); yield return ("Streets worn", $"{(1 - RoadState) * 100:0.0}%");
        for (int d = 0; d < (int)Dev.Count; d++) yield return (Lots.DevShort[d], $"wants {Demand[d]:+0;-0} more, has {Supply[d]:0}, bar {DemandBar[d]:+0.00;-0.00}{(Capped[d] ? ", capped" : "")}");
    }

    // ------------------------------------------------------------ tools

    public void DevCrash(RoadEdge e) { if (e == null || e.T.IsPath || Wishes(Wish.Crash, "", e.Id)) return; e.Crash = 3; if (!_crashed.Contains(e)) _crashed.Add(e); Crashed?.Invoke(e); }
    public void DevLevel(Building b, int by) { if (b == null || b.Civic != null || b.State != BuildState.Active || Wishes(Wish.Level, by < 0 ? "-" : "+", b.Id)) return; if (b.Stage0 == 0) b.Stage0 = b.Spec.Stage; int to = Math.Clamp(b.Level + by, 1, 5); if (to != b.Level) SetLevel(b, to); }
    public void DevTraffic() { if (!Wishes(Wish.Count) || GuestsCount) StartTraffic(); }
    public void DevWear(float to) { if (Wishes(Wish.Wear, "", to)) return; foreach (var e in Net.Edges.Values) e.Wear = to; WearRoads(); }
    /// <summary>A month in one go.</summary>
    public void DevMonth() { if (Wishes(Wish.Month)) return; int m = Date.Month; for (int i = 0; i < 40 && Date.Month == m; i++) { StepDay(); TrafficDone(); } }
    public void DevReshape() { if (Wishes(Wish.Reshape)) return; _shapedAt = -99; UpdateHoods(); Measure(); }
}
