using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>How busy are the freeway and its ramps near a spot at rush hour, how far do people drive, and what would change without transit? For a saved city (--city file --at x,z --reach 1300).</summary>
public partial class Exits : Node3D
{
    public override void _Ready()
    {
        var c = SaveGame.Load(ShotRig.Arg("city")); c.CivicSize = BuildingFactory.CivicSize; c.Paused = false; var at = ShotRig.Arg("at", "4400,3440").Split(',').Select(s => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); var p = new Vector2(at[0], at[1]); float reach = float.Parse(ShotRig.Arg("reach", "1300"));
        for (int i = 0; i < 10; i++) c.TrafficNow(); Tell(c, "as it is", p, reach);
        if (ShotRig.Arg("split") == "1") { Ways(c, p, reach); GetTree().Quit(); return; }
        foreach (var l in c.MyLines.ToArray()) c.DropLine(l); for (int i = 0; i < 14; i++) c.TrafficNow(); Tell(c, "without transit", p, reach); GetTree().Quit();
    }
    /// <summary>Exits and on-ramps apart, through the day, with the queues that stand there.</summary>
    static void Ways(City c, Vector2 p, float reach)
    {
        var ramps = c.Net.Edges.Values.Where(e => e.T.Kind == RoadKind.Ramp && e.C.At(e.Length / 2).DistanceTo(p) < reach).ToList(); bool From(RoadEdge e) => e.A.Edges.Any(x => x.T.Fast && x.T.Kind != RoadKind.Ramp); bool To(RoadEdge e) => e.B.Edges.Any(x => x.T.Fast && x.T.Kind != RoadKind.Ramp); var off = ramps.Where(From).ToList(); var on = ramps.Where(To).ToList(); var main = c.Net.Edges.Values.Where(e => e.T.Fast && e.T.Kind != RoadKind.Ramp && e.C.At(e.Length / 2).DistanceTo(p) < reach).ToList();
        int seen = 0; for (int h = 0; h < 60; h++) { c.StepDay(); c.TrafficDone(); float hour = c.Hour; if (h < 24 || !(MathF.Abs(hour - 8) < 0.6f || MathF.Abs(hour - 13) < 0.6f || MathF.Abs(hour - 17.5f) < 0.6f || MathF.Abs(hour - 22) < 0.6f)) continue; if (seen++ > 7) break;
            void Row(string n, List<RoadEdge> l) { if (l.Count == 0) return; double len = l.Sum(e => e.Length); GD.Print($"  {hour,4:0.0}h {n}: {l.Count} pieces, {l.Sum(e => Junctions.Flow(e, 0, hour) * Junctions.Real * e.Length) / len:0} real vehicles an hour, {l.Sum(e => Junctions.Flow(e, 0, hour) / (Junctions.Sat * Math.Max(1, e.CarLanes(0))) * e.Length) / len:P0} of the lanes; waiting {l.Sum(e => e.Queue[0] * Junctions.Real):0}; one by one " + string.Join(" ", l.OrderByDescending(e => Junctions.Flow(e, 0, hour)).Take(9).Select(e => $"{e.C.At(e.Length / 2).Round()}={Junctions.Flow(e, 0, hour) * Junctions.Real:0}/q{e.Queue[0] * Junctions.Real:0}"))); }
            Row("exits", off); Row("on-ramps", on); Row("freeway", main); }
    }
    static void Tell(City c, string what, Vector2 p, float reach)
    {
        var t = c.Traffic; GD.Print($"== {what}: {c.Lines.Count} lines; walk {t.WalkShare:P0}, bus {t.BusShare:P0}, rail {t.RailShare:P0}, car {t.CarShare:P0}; trip to work {c.AvgCommute:0.0} min; commute out of the city {c.OutCommuters:0}, into it {c.InCommuters:0}, workers {c.LabourForce:0}");
        foreach (var (name, kind) in new (string, Func<RoadEdge, bool>)[] { ("freeway", e => e.T.Fast), ("ramps", e => e.T.Kind == RoadKind.Ramp), ("avenues, boulevards", e => !e.T.Fast && e.T.Kind != RoadKind.Ramp && e.T.Rank >= 2 && !e.T.IsPath), ("smaller streets", e => !e.T.Fast && e.T.Kind != RoadKind.Ramp && e.T.Rank < 2 && !e.T.IsPath) })
        {
            var l = c.Net.Edges.Values.Where(e => kind(e) && e.C.At(e.Length / 2).DistanceTo(p) < reach).SelectMany(e => Enumerable.Range(0, e.T.OneWay ? 1 : 2).Select(w => (e, f: Junctions.Flow(e, w, Junctions.Pm + 0.5f), cap: Junctions.Sat * Math.Max(1, e.CarLanes(w))))).ToList(); if (l.Count == 0) continue; double len = l.Sum(x => x.e.Length); var top = l.OrderByDescending(x => x.f / x.cap).First();
            GD.Print($"  {name}: {l.Count} directions, {l.Sum(x => x.f * x.e.Length) / len:0} vehicles an hour at 5 PM on average, {l.Sum(x => x.f / x.cap * x.e.Length) / len:P0} of what the lanes can carry; busiest {top.f:0} an hour, {top.f / top.cap:P0}, at {top.e.C.At(top.e.Length / 2).Round()}");
        }
        var car = t.Trips.Where(x => x.Mode == Mode.Car && x.Edges != null).ToList(); double all = car.Sum(x => (double)x.Weight); bool Fast(Trip x) => x.Edges.Any(id => c.Net.Edges.TryGetValue(id, out var e) && e.T.Fast);
        if (all > 0) { var s = car.OrderBy(x => x.Meters).ToList(); double run = 0; float mid = 0; foreach (var x in s) { run += x.Weight; if (run >= all / 2) { mid = x.Meters; break; } } GD.Print($"  car trips: {all:0} a day in {car.Count} samples, half are shorter than {mid / 1609:0.0} miles; {car.Where(x => x.Meters < 1609).Sum(x => (double)x.Weight) / all:P0} under 1 mile, {car.Where(x => x.Meters > 4828).Sum(x => (double)x.Weight) / all:P0} over 3 miles; {car.Where(Fast).Sum(x => (double)x.Weight) / all:P0} use the freeway; to or from beyond the map {car.Where(x => x.From == 0 || x.To == 0).Sum(x => (double)x.Weight) / all:P1}"); }
    }
}