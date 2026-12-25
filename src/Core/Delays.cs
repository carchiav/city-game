using System;
using System.Collections.Generic;
using System.Linq;

namespace CityGame;

/// <summary>Where the city loses its time in traffic, told by the road at the front of each queue and not by the many roads behind it.</summary>
public sealed partial class City
{
    /// <summary>Seconds a day that everybody together waits on this road in one direction, against an empty road.</summary>
    public static double Lost(RoadEdge e, int w) => e.Cars[w] * (double)Math.Max(0, e.Time[w] - e.FreeTime * (1 + 0.35f * e.Wear) - 9);
    /// <summary>Follows a queue forward, from a road that can't get into the next one to the road where the waiting begins.</summary>
    public (RoadEdge e, int way) QueueFront(RoadEdge e, int w)
    {
        var seen = new HashSet<(int, int)>(); while (seen.Add((e.Id, w)) && Math.Max(e.Blocked[w], e.Held[w]) > 0.15f && Net.Edges.TryGetValue(e.Ahead[w], out var o)) { var n = w == 0 ? e.B : e.A; if (o.A == n) w = 0; else if (o.B == n) w = 1; else break; e = o; } return (e, w);
    }
    /// <summary>The front of a queue in words: a road and what it runs into.</summary>
    public static string Spot(RoadEdge e, int w)
    {
        var n = w == 0 ? e.B : e.A; var o = n.Edges.Where(x => x != e && !x.T.IsPath && !x.T.IsRail && !x.T.IsRamp && x.Name != e.Name).OrderByDescending(x => x.T.Rank).FirstOrDefault()?.Name; return e.T.IsRamp ? o == null ? "a highway ramp" : $"the ramp onto {o}" : o == null ? e.Name : $"{e.Name} at {o}";
    }
    /// <summary>The roads where most time is lost, the worst first, each with its share of all the time lost in traffic.</summary>
    public List<(RoadEdge e, int way, float share)> Delays(int most)
    {
        double all = 0; var by = new Dictionary<(RoadEdge, int), double>(); foreach (var e in Net.Edges.Values) if (!e.T.IsPath && !e.T.IsRail) for (int w = 0; w < (e.T.OneWay ? 1 : 2); w++) { double v = Lost(e, w); if (v <= 0) continue; all += v; var f = QueueFront(e, w); by[f] = by.GetValueOrDefault(f) + v; }
        return all <= 0 ? new() : by.OrderByDescending(x => x.Value).Take(most).Select(x => (x.Key.Item1, x.Key.Item2, (float)(x.Value / all))).ToList();
    }
}