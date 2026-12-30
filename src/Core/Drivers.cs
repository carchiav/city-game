using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// The way one driver takes. Unlike the equations, which only know which junctions a trip passes, a driver has a direction on every
/// road: a median can't be crossed, so whoever lives beside one leaves and arrives on their own side of it. Turning around is
/// possible at junctions and at the end of a road, but it costs so much time that people only do it when the other ways are far longer.
/// </summary>
public sealed partial class City
{
    /// <summary>The direction of traffic that passes a building's driveway, where a median keeps the other one away; -1 when both can turn in.</summary>
    public static int SideWay(Building b) => b?.Edge is { } e && e.T.Divided && !e.T.OneWay && b.EdgeSide != 0 ? NearWay(b) : -1;
    static int NearWay(Building b) => b.EdgeSide > 0 || b.Edge.T.OneWay ? 0 : 1;
    /// <summary>Seconds a driver would rather spend on another way than turn around.</summary>
    public const float TurnBackCost = 45;
    /// <summary>What turning around at the end of a road costs, or infinity where nobody can: in the middle of a block, on a roundabout, across a main road that runs through.</summary>
    public static float TurnBack(RoadNode n, int leg, bool truck = false)
    {
        if (leg < 0 || n.Outside || n.Linked(leg) && (n.Exits[leg] >> leg & 1) == 0) return float.PositiveInfinity; var e = n.Legs[leg].E; if (e.T.OneWay || e.T.IsPath || e.T.Fast) return float.PositiveInfinity; if (n.Legs.Length == 1) return truck ? 60 : 15;
        if (n.Shape != JunctionShape.Junction || n.Control == NodeControl.RightOnly) return float.PositiveInfinity; foreach (var l in n.Legs) if (Junctions.Ring(l.E)) return float.PositiveInfinity;
        if (SignalPhase.NoTurnBack(n, leg)) return float.PositiveInfinity; // others turn right into this arm on an arrow while it has green
        // Around a wide median it is one easy sweep. A narrow street takes the whole junction, and a truck can hardly do it at all.
        bool wide = e.T.Divided; return TurnBackCost * (wide ? 1 : 1.6f) + (truck ? wide ? 60 : 500 : 0);
    }

    /// <summary>The quickest way from a point on one road to a point on another, by the same times the equations use. "way" and "way2" say in which direction it must begin and end, -1 when that doesn't matter. "leave" keeps it from ending on the first road before it has been driven to its end. "first" adds seconds to each way out of the first junction, infinity to rule it out.</summary>
    Trip Drive(RoadEdge from, float s, int way, RoadEdge to, float s2, int way2, int who, bool truck = false, bool leave = false, Func<RoadEdge, int, float> first = null, int most = int.MaxValue)
    {
        if (from.T.IsPath || to.T.IsPath) return null; using var _lapse = Lapse("a way for one driver"); var paper = SearchPaper.Take(); try { float Cost(RoadEdge e, int d) => (e.Time[d] + 3) * TasteOf(who, e.Id) * (truck && e.Has(RoadOpt.NoTrucks) ? 8 : 1); static float Share(RoadEdge e, int d, float at) => Math.Clamp((d == 0 ? at : e.Length - at) / Math.Max(1, e.Length), 0, 1);
        var best = paper.Best; var prev = paper.Prev; var done = paper.Done; var q = paper.Q; float end = float.MaxValue; int last = -1, lastD = 0; void Reach(int k, float c, int by) { if (done.Contains(k) || best.TryGetValue(k, out float o) && o <= c) return; best[k] = c; prev[k] = by; q.Enqueue(k, c); }
        for (int d = 0; d < 2; d++)
        {
            if (way >= 0 && way != d || d == 1 && from.T.OneWay) continue; float at = Share(from, d, s); if (!leave && from == to && (way2 < 0 || way2 == d) && Share(to, d, s2) >= at && (Share(to, d, s2) - at) * Cost(from, d) < end) { end = (Share(to, d, s2) - at) * Cost(from, d); last = -1; lastD = d; } Reach(from.Id * 2 + d, Cost(from, d) * (1 - at), -1);
        }
        while (q.TryDequeue(out int u, out float cu))
        {
            if (cu >= end || done.Count > most /* only near by */) break; if (!done.Add(u)) continue; if (!Net.Edges.TryGetValue(u >> 1, out var e)) continue; int d = u & 1; var n = d == 0 ? e.B : e.A; int leg = Array.FindIndex(n.Legs, l => l.E == e && l.AtStart == (d == 1)); if (leg < 0) continue; bool start = prev[u] < 0;
            for (int j = 0; j < n.Legs.Length; j++)
            {
                var l = n.Legs[j]; if (!l.CanLeave || l.E.T.IsPath) continue; int od = l.AtStart ? 0 : 1; float c = j == leg ? TurnBack(n, leg, truck) : n.May(leg, j) ? 0 : float.PositiveInfinity; if (start && first != null) c += first(l.E, od); if (float.IsInfinity(c)) continue; c += cu;
                if (l.E == to && (way2 < 0 || way2 == od)) { float all = c + Cost(to, od) * Share(to, od, s2); if (all < end) { end = all; last = u; lastD = od; } } Reach(l.E.Id * 2 + od, c + Cost(l.E, od), u);
            }
        }
        if (end == float.MaxValue) return null; var es = new List<int> { to.Id }; var ds = new List<byte> { (byte)lastD }; float len = to.Length * 0.5f; for (int u = last, guard = 0; u >= 0 && guard < 8000; u = prev[u], guard++) { es.Add(u >> 1); ds.Add((byte)(u & 1)); len += Net.Edges[u >> 1].Length; }
        es.Reverse(); ds.Reverse(); return new Trip { Mode = truck ? Mode.Truck : Mode.Car, Edges = es.ToArray(), Dirs = ds.ToArray(), Meters = last < 0 ? MathF.Abs(s2 - s) : len, Seconds = end, Weight = 1, Sided = true }; } finally { paper.Done_(); }
    }
    /// <summary>What a search for a way writes on, used again by the next one.</summary>
    sealed class SearchPaper
    {
        public readonly Dictionary<int, float> Best = new(); public readonly Dictionary<int, int> Prev = new(); public readonly HashSet<int> Done = new(); public readonly PriorityQueue<int, float> Q = new(); static SearchPaper _spare;
        public static SearchPaper Take() => System.Threading.Interlocked.Exchange(ref _spare, null) ?? new(); public void Done_() { if (Best.Count > 8000) return; /* wiping a big one takes longer than a new one */ Best.Clear(); Prev.Clear(); Done.Clear(); Q.Clear(); _spare = this; }
    }

    /// <summary>Another way to the same place for someone already on the road. "leave" makes them drive on first and come back, "near" to come back on the side where the building is.</summary>
    public Trip Onward(RoadEdge at, byte way, float s, Trip was, bool leave = false, bool near = false, Func<RoadEdge, int, float> first = null, int most = int.MaxValue)
    {
        RoadEdge to; float s2; int w2; if (was.To != 0) { if (!Buildings.TryGetValue(was.To, out var b) || b.Edge == null || !Net.Edges.ContainsKey(b.Edge.Id)) return null; to = b.Edge; s2 = b.EdgeS; w2 = near ? NearWay(b) : SideWay(b); }
        else { if (was.Edges.Length == 0 || !Net.Edges.TryGetValue(was.Edges[^1], out to)) return null; w2 = was.Dirs[^1]; s2 = w2 == 0 ? to.Length : 0; } if (!near && AroundHere(at, way, s, was, leave, first, ref most) is { } here) return here;
        var t = Drive(at, s, way, to, s2, w2, was.From, was.Mode == Mode.Truck, leave, first, most); if (t == null) return null; t.From = was.From; t.To = was.To; t.Wealth = was.Wealth; t.Weight = was.Weight; t.Purpose = was.Purpose; t.Back = was.Back; t.Mode = was.Mode; return t;
    }

    /// <summary>
    /// A long trip that begins or ends on the wrong side of a median: another way through the streets near by, and the rest as it was. A search from one end of a county to the other would take fifty milliseconds for one car.
    /// Null when the trip is short, or when there is no such way near by; then the whole way is looked for.
    /// </summary>
    Trip Mended(Trip t, RoadEdge a, Building f, int w1, RoadEdge b, Building g, int w2)
    {
        const int Near = 14; int n = t.Edges.Length; if (n < Near * 3) return null; bool truck = t.Mode == Mode.Truck; var es = t.Edges; var ds = t.Dirs;
        if (w1 >= 0 && w1 != ds[0]) { if (!Net.Edges.TryGetValue(es[Near], out var j)) return null; var r = Drive(a, f.EdgeS, w1, j, ds[Near] == 0 ? j.Length : 0, ds[Near], t.From, truck, most: 900); if (r == null) return null; es = r.Edges.Concat(es.Skip(Near + 1)).ToArray(); ds = r.Dirs.Concat(ds.Skip(Near + 1)).ToArray(); }
        if (w2 >= 0 && w2 != t.Dirs[^1]) { int k = es.Length - 1 - Near; if (!Net.Edges.TryGetValue(es[k], out var j)) return null; var r = Drive(j, ds[k] == 0 ? 0 : j.Length, ds[k], b, g.EdgeS, w2, t.From, truck, most: 900); if (r == null) return null; es = es.Take(k).Concat(r.Edges).ToArray(); ds = ds.Take(k).Concat(r.Dirs).ToArray(); }
        return new Trip { Edges = es, Dirs = ds };
    }

    /// <summary>The same trip, but out of the driveway in the other direction. A long one gets back to its way a few streets on: a search through a whole county would take too long for one car.</summary>
    public Trip Otherwise(Trip t, RoadEdge a, float s, byte way)
    {
        const int Near = 14; int n = t.Edges.Length; if (n < Near * 3 || t.To == 0) return n < Near * 3 || Net.Edges.Count < BigFrom ? Onward(a, way, s, t) : null; if (!Net.Edges.TryGetValue(t.Edges[Near], out var j)) return null; var r = Drive(a, s, way, j, t.Dirs[Near] == 0 ? j.Length : 0, t.Dirs[Near], t.From, t.Mode == Mode.Truck, most: 900); if (r == null) return null;
        return new Trip { From = t.From, To = t.To, Wealth = t.Wealth, Mode = t.Mode, Purpose = t.Purpose, Back = t.Back, Weight = t.Weight, Meters = t.Meters, Seconds = t.Seconds, Sided = true, Edges = r.Edges.Concat(t.Edges.Skip(Near + 1)).ToArray(), Dirs = r.Dirs.Concat(t.Dirs.Skip(Near + 1)).ToArray() };
    }

    double _sidings, _sidingsAt;
    /// <summary>The equations send trips from junction to junction. Before one is shown, its first and last road get the side of the median that the buildings are on. False when there is no such way, or no time for it now.</summary>
    public bool OnItsSide(Trip t)
    {
        if (t.Sided) return !t.Stranded; if (t.Edges.Length == 0 || !Net.Edges.TryGetValue(t.Edges[0], out var a) || !Net.Edges.TryGetValue(t.Edges[^1], out var b)) return false;
        var f = t.From != 0 && Buildings.TryGetValue(t.From, out var x) && x.Edge == a ? x : null; var g = t.To != 0 && Buildings.TryGetValue(t.To, out var y) && y.Edge == b ? y : null; int w1 = SideWay(f), w2 = SideWay(g);
        bool behind = t.Edges.Length == 1 && a.T.Divided && f != null && g != null && (t.Dirs[0] == 0 ? g.EdgeS < f.EdgeS : g.EdgeS > f.EdgeS); if ((w1 < 0 || w1 == t.Dirs[0]) && (w2 < 0 || w2 == t.Dirs[^1]) && !behind) { t.Sided = true; return true; }
        // A few at a time: in a big city each of these searches takes a moment.
        double now = Godot.Time.GetTicksMsec(); if (now - _sidingsAt > 40) { _sidingsAt = now; _sidings = 0; } if (_sidings > 4) return false; long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
        var r = Mended(t, a, f, w1, b, g, w2) ?? Drive(a, f?.EdgeS ?? (t.Dirs[0] == 0 ? 0 : a.Length), f == null ? t.Dirs[0] : w1, b, g?.EdgeS ?? (t.Dirs[^1] == 0 ? b.Length : 0), g == null ? t.Dirs[^1] : w2, t.From, t.Mode == Mode.Truck, most: Net.Edges.Count >= BigFrom ? 6000 : int.MaxValue); /* in a very big city nobody looks through all of it because one driveway is hard to reach: somebody else drives instead */ _sidings += System.Diagnostics.Stopwatch.GetElapsedTime(t0).TotalMilliseconds; t.Sided = true; if (r == null) { t.Stranded = true; return false; } t.Edges = r.Edges; t.Dirs = r.Dirs; return true;
    }
}
