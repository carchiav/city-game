using System;
using System.Collections.Generic;

namespace CityGame;

/// <summary>
/// The line for an exit, in the streets. The equations stand it in the exit lane alone, from the ramp back over as many pieces of freeway as it needs (City.LineUp), and the map draws it there. Here the same
/// cars get their places: bumper to bumper in that lane, while the others drive past.
/// </summary>
public partial class Life
{
    /// <summary>For tests: the line for an exit is spread over all lanes of a slow freeway, as up to 6.1.2.</summary>
    public static bool OldLines;
    /// <summary>Cars of OnRoad's "wait" that stand in the lane of an exit, here or further on.</summary>
    public static float InLine(RoadEdge e, int w) => OldLines || !e.T.TakesMergeLane || e.Now.Side[w] <= 0 ? 0 : e.Now.Side[w] * Junctions.Real * (e.Cars[w] + e.Trucks[w] + 0.01f) / (e.Cars[w] + 2 * e.Trucks[w] + 0.01f);
    /// <summary>The lane an exit's line stands in: the one beside the freeway where there is one, else the outer one.</summary>
    public static int ExitLane(RoadEdge e, int w) => e.Merge(w) && !e.TaperOut(w) ? e.T.Lanes(w) : e.T.Lanes(w) - 1;
    /// <summary>Cars that find room in one lane of the line, nose to tail.</summary>
    static float LineRoom(RoadEdge e, int w, int ln) => Math.Max(0, e.Length - e.CutA - e.CutB - (ln >= e.T.Lanes(w) && e.TaperIn(w) ? e.TaperLength : 0) - 4) / Junctions.Room;
    /// <summary>How many cars of the line stand in this lane: the exit lane fills first, then the one beside it. The innermost stays free.</summary>
    public static float LineIn(RoadEdge e, int w, int ln)
    {
        float left = InLine(e, w); int at = ExitLane(e, w); if (left < 0.5f || ln > at || ln < 1 && at > 0) return 0; for (; at > ln; at--) left -= LineRoom(e, w, at); return Math.Clamp(left, 0, LineRoom(e, w, ln));
    }
    /// <summary>The share of this lane that is free of the line, for those who drive past it.</summary>
    public static float Free(RoadEdge e, int w, int ln) => 1 - LineIn(e, w, ln) / Math.Max(1, LineRoom(e, w, ln));

    readonly Dictionary<int, (float at, object of, List<(Trip t, float upTo)> l)> _leavers = new();
    readonly Dictionary<int, int> _lineFull = new(); /// <summary>Whether this trip, on its k-th road, belongs in the line that stands there: it takes a ramp the line reaches back from.</summary>
    bool Exits(Trip t, int k)
    {
        for (int j = k + 1; j < t.Edges.Length; j++) { if (!_c.Net.Edges.TryGetValue(t.Edges[j], out var x)) return false; if (x.T.IsRamp) return true; if (!x.T.TakesMergeLane || x.Now.Side[t.Dirs[j]] <= 0) return false; } return false;
    }
    /// <summary>Somebody for the line of an exit on this road, or nobody when it has all its cars already. Who takes an exit is looked up every few seconds and not for each car.</summary>
    Trip ForLine(RoadEdge e, int way, List<Trip> all)
    {
        float want = InLine(e, way); if (want < 0.5f) return null; int have = 0; for (int ln = Math.Max(1, ExitLane(e, way) - 1); ln <= ExitLane(e, way); ln++) if (LineIn(e, way, ln) > 0) foreach (var v in Queue(e.Id, way, ln)) if (v.V < 4 && Exits(v.T, v.I)) have++; if (have + 0.5f > want * 0.92f /* trucks take more room than the equations think */) return null;
        int key = e.Id * 2 + way; if (_lineFull.TryGetValue(key, out int skip) && skip > 0) { _lineFull[key] = skip - 1; return null; } /* no room a moment ago: a few for the lanes beside it first, then another try */ if (!_leavers.TryGetValue(key, out var got) || got.of != all || _clock - got.at > 5 || _clock < got.at)
        {
            if (_leavers.Count > 600) _leavers.Clear(); var l = new List<(Trip, float)>(); float h = _c.Hour, a = Junctions.At(Junctions.Out, h), b = Junctions.At(Junctions.Home, h), o = Junctions.At(Junctions.Other, h), f = Junctions.At(Junctions.Lorry, h), sum = 0;
            foreach (var t in all) for (int k = 0; k < t.Edges.Length; k++) if (t.Edges[k] == e.Id && t.Dirs[k] == way) { if (Exits(t, k)) { sum += Likely(t, a, b, o, f); l.Add((t, sum)); } break; } _leavers[key] = got = (_clock, all, l);
        }
        if (got.l.Count == 0) return null; float u = (float)_r.NextDouble() * got.l[^1].upTo; int lo = 0, hi = got.l.Count - 1; while (lo < hi) { int m = (lo + hi) / 2; if (got.l[m].upTo < u) lo = m + 1; else hi = m; } return got.l[lo].t;
    }
    /// <summary>Puts a car at the end of the line of its exit on this road. False when there is no room, or when the player would see it appear.</summary>
    bool StandInLine(Car v, RoadEdge e, int way, Func<int, float, bool> fits)
    {
        float s0 = CutIn(e, way) + v.Len * 0.5f + 1; for (int ln = ExitLane(e, way); ln >= Math.Max(0, ExitLane(e, way) - 1); ln--)
        {
            if (LineIn(e, way, ln) < 0.5f) continue; float tail = e.Length - CutOut(e, way) - 0.6f; var q = Queue(e.Id, way, ln); for (int k = q.Count - 1; k >= 0 && q[k].Nose > tail - 9; k--) tail = Math.Min(tail, q[k].Tail - Gap - 0.4f);
            float s = tail - v.Len * 0.5f; if (s < s0 || ln >= e.T.Lanes(way) && e.MergeOpen(way, s - v.Len * 0.5f) < 0.9f) continue; int look = Notice(e, way, Place(e, way, s, 0, out _)); if (look == 2 || !fits(ln, s) || !Join(v, e, way, ln, s)) break;
            v.Want = ln; v.V = 0; v.Lat = Side(e, way, ln, s); v.Pos = Place(e, way, s, v.Lat, out v.Dir); if (look == 1) _fwNew[v] = _clock; Cars.Add(v); Sent(e, way); return true;
        }
        if (_lineFull.Count > 600) _lineFull.Clear(); _lineFull[e.Id * 2 + way] = 3; return false;
    }
}