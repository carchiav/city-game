using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>How a line does, in a word, and what keeps it from doing better. Bad: 0 fine, 1 could do better, 2 wrong.</summary>
public sealed record LineState(string Word, string Why, int Bad, Stop Where);

public sealed partial class City
{
    /// <summary>Seconds that traffic adds to this way. Nothing on rails of their own and on bus lanes.</summary>
    static float Slower(List<(RoadEdge e, byte d)> way, float sa, float sb, TransitKind k) { if (!OnStreet(k)) return 0; float t = 0; for (int i = 0; i < way.Count; i++) t += SlowOn(way, i, sa, sb, k); return t; }
    static float SlowOn(List<(RoadEdge e, byte d)> way, int i, float sa, float sb, TransitKind k) { var (e, d) = way[i]; float len = MathF.Abs((i == way.Count - 1 ? sb : d == 0 ? e.Length : 0) - (i == 0 ? sa : d == 0 ? 0 : e.Length)); var end = d == 0 ? e.B : e.A; bool stops = i < way.Count - 1 && end.Legs.Length > 2 && end.Control != NodeControl.None; /* an empty street still has its light or its stop at the end */ return Math.Max(0, RideTime(e, d, len, k) - Math.Max(FreeTime(e, len, k), len / (e.T.SpeedKmh / 3.6f * 0.75f)) - (stops ? 9 : 0)); }

    /// <summary>How late a line may run before anybody is told: twice as long as on empty streets. Half as long again is ordinary in a busy city, and a word that stands beside every second line tells nobody anything.</summary>
    const float LateFrom = 1f;
    /// <summary>One look at a line: full, late, nearly empty or fine, and the one thing that would help.</summary>
    public LineState StateOf(TransitLine l) { if (_states.TryGetValue(l, out var had) && had.of == Traffic && had.n == l.Vehicles) return had.s; if (_states.Count > 500) _states.Clear(); var s = Judge(l); _states[l] = (s, Traffic, l.Vehicles); return s; }
    readonly Dictionary<TransitLine, (LineState s, TrafficResult of, int n)> _states = new();
    LineState Judge(TransitLine l)
    {
        var none = new LineState("New", null, 0, null); if (l.Vehicles == 0 || l.Stops.Count < 2) return none; var (full, where) = CrowdOn(l); string kind = KindName(l.Kind).ToLower(); if (l.Riders < 1 && full <= 0) return none;
        if (full > 1)
        {
            var (now, most) = FleetOf(l.Kind); bool set = l.Mine is { Vehicles: > 0 }, out_ = OnStreet(l.Kind) && now >= most; return new("Full", $"People are left behind at {where.Name}. {(out_ ? $"All {(l.Kind == TransitKind.Bus ? "buses" : "streetcars")} are out, so build another depot" : set ? "Let more vehicles run" : l.Kind == TransitKind.Bus ? "A streetcar or a second line would carry more" : "A second line beside it would help")}", 2, where);
        }
        if (l.Slow > (l.Real - l.Slow) * LateFrom && WorstOf(l) is { } w)
        {
            bool lane = !w.e.Has(RoadOpt.BusLane) && WhyNoExtra(w.e, RoadOpt.BusLane) == null; return new("Late", $"Stuck in traffic on {w.e.Name}. {(lane ? "A bus lane there would help" : "Another street may be quicker")}", 1, w.by);
        }
        if (full < 0.08f)
        {
            float near = 0; foreach (var s in l.Stops) near += AroundStop(s); near /= l.Stops.Count; bool set = l.Mine is { Vehicles: > 0 }; string why = set && l.Headway > 900 ? $"One comes only every {l.Headway / 60:0} minutes. Let more vehicles run" : near < 250 ? "Few people live or work near its stops. Move them, or wait until more is built" : l.Headway < 240 && l.Vehicles > 1 && set ? "Fewer vehicles would do" : "It doesn't go where people here want to go. Take it to more jobs and shops"; return new("Nearly empty", why, 1, l.Stops[0]);
        }
        return new("Runs well", null, 0, null);
    }
    /// <summary>People and jobs around a stop, counted anew every few weeks.</summary>
    float AroundStop(Stop s) { if (_around.TryGetValue(s.Id, out var had) && had.p == s.P && Day - had.day < 20 && Day >= had.day) return had.n; float r = CircleOf(s.Kind), n = 0; foreach (var b in BuildingsIn(new Rect2(s.P, Vector2.Zero).Grow(r))) if (b.Center.DistanceSquaredTo(s.P) < r * r) n += b.Count; if (_around.Count > 4000) _around.Clear(); _around[s.Id] = (s.P, Day, n); return n; }
    readonly Dictionary<int, (Vector2 p, double day, float n)> _around = new();
    /// <summary>The street that costs a line the most time, and the stop before it.</summary>
    (RoadEdge e, Stop by)? WorstOf(TransitLine l)
    {
        var by = new Dictionary<string, float>(); var where = new Dictionary<string, (RoadEdge e, Stop s, float t)>(); foreach (var s in l.Stops) foreach (var (to, _, way) in s.Next) for (int i = 0; i < way.Count; i++) { float t = SlowOn(way, i, s.S, to.S, l.Kind); if (t <= 0) continue; string n = way[i].e.Name ?? ""; by[n] = by.GetValueOrDefault(n) + t; if (!where.TryGetValue(n, out var had) || t > had.t) where[n] = (way[i].e, s, t); }
        if (by.Count == 0) return null; var worst = where[by.MaxBy(x => x.Value).Key]; return (worst.e, worst.s);
    }
}