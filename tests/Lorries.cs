using System;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>--city file: trucks at the ramps and streets of a city, by the equations and by the trips the cars on screen are picked from.</summary>
public partial class Lorries : Node
{
    public override void _Ready()
    {
        var c = SaveGame.Load(ShotRig.Arg("city")); float hour = float.Parse(ShotRig.Arg("hour", "10.4"), System.Globalization.CultureInfo.InvariantCulture); c.TrafficNow(); float bad = 0; int n = 0;
        float a = Junctions.At(Junctions.Out, hour), b = Junctions.At(Junctions.Home, hour), o = Junctions.At(Junctions.Other, hour), f = Junctions.At(Junctions.Lorry, hour); float W(Trip t) => (t.Weight + 0.1f) * (t.Purpose == Purpose.Work ? t.Back ? b : a : t.Purpose == Purpose.Freight ? f : o);
        GD.Print($"  at {hour:0.0}: to work {a:0.000}, home {b:0.000}, other {o:0.000}, freight {f:0.000}; {c.Traffic.Trips.Count(t => t.Mode == Mode.Truck)} truck samples of {c.Traffic.Trips.Count}");
        foreach (var kind in new[] { true, false }) foreach (var (e, w) in c.Net.Edges.Values.Where(e => (e.T.Kind == RoadKind.Ramp) == kind && !e.T.IsPath).SelectMany(e => new[] { (e, w: 0), (e, w: 1) }).Where(x => x.e.Trucks[x.w] + x.e.Cars[x.w] > 0 && c.Traffic.CarTrips.ContainsKey(x.e.Id)).OrderByDescending(x => x.e.Trucks[x.w]).Take(kind ? 14 : 10))
        {
            var l = c.Traffic.CarTrips[e.Id].Where(t => { for (int k = 0; k < t.Edges.Length; k++) if (t.Edges[k] == e.Id && t.Dirs[k] == w) return true; return false; }).ToList(); float tr = l.Where(t => t.Mode == Mode.Truck).Sum(W), all = l.Sum(W); float day = e.Trucks[w] / (e.Trucks[w] + e.Cars[w]), now = e.Trucks[w] * f / (e.Trucks[w] * f + e.Cars[w] * (a + b + 2 * o) / 4), shown = all > 0 ? tr / all : 0; var end = w == 0 ? e.B : e.A; n++; bad += Math.Abs(shown - now);
            GD.Print($"  {e.T.Kind} {e.Name} to {end.P.X:0},{end.P.Y:0} ({end.Control}, {end.Legs.Length} arms, {end.Factor:0.00}): a day {e.Cars[w]:0} cars, {e.Trucks[w]:0} trucks = {day * 100:0}%; at this hour about {now * 100:0}%; picked for the screen {shown * 100:0}% ({l.Count(t => t.Mode == Mode.Truck)} of {l.Count} samples, a truck sample stands for {l.Where(t => t.Mode == Mode.Truck).Select(t => t.Weight).DefaultIfEmpty().Average():0.0}, a car one for {l.Where(t => t.Mode != Mode.Truck).Select(t => t.Weight).DefaultIfEmpty().Average():0.0})");
        }
        GD.Print($"  off by {bad / Math.Max(1, n) * 100:0}% on average"); GetTree().Quit();
    }
}