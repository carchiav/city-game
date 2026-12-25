using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// Where a streetcar turns back at the end of a road: a loop of rails across the whole width of an avenue or a boulevard, or, where a
/// street is too narrow for that, a pair of points that take it over to the other track before the end, so it can leave the other way round.
/// The road shader paints the same lines from the same numbers.
/// </summary>
public sealed class TramTurn
{
    /// <summary>Straight rails before and after the loop that belong to it, metres left between the loop and the end of the road, and the radius of the bends that lead into it.</summary>
    public const float Lead = 16, Set = 4, Ease = 12; /// <summary>From where to where the median is open, in metres from the end of the road.</summary>
    public const float OpenFrom = 1.8f, OpenTo = 7.6f;

    /// <summary>All the way around, or only over to the other track.</summary>
    public readonly bool Round; /// <summary>Where the middle of a streetcar leaves its own track, where it is back on the other one (each seen by the traffic there), and how long the way between them is.</summary>
    public readonly float S0, S1, L; /// <summary>Everybody else stays back from here while a streetcar turns, and up to where the other side has to be clear.</summary>
    public readonly float From, Back;
    readonly Vector3[] _p; readonly float[] _at;

    public static float Radius(RoadType t) => t.Shape switch { RoadKind.Boulevard => 12.4f, RoadKind.Avenue => 9.4f, _ => 0 };
    static float Rise(RoadType t) { float r = Radius(t) + Ease, c = t.LaneOffset(0) + Ease; return MathF.Sqrt(r * r - c * c); }
    /// <summary>Metres of road that a loop takes up, and with a streetcar waiting in front of it.</summary>
    public static float Depth(RoadType t) => Set + Radius(t) + Rise(t);
    public static float Room(RoadType t) => Depth(t) + Lead + 1;
    /// <summary>Metres from the end of the road where nobody can park, because the loop comes too close to the kerb.</summary>
    public static float NoParking(RoadType t) { float r = Radius(t), x = t.Asphalt - t.Parking - 1.7f; return Set + r + MathF.Sqrt(Math.Max(0, r * r - x * x)) + 1.5f; }
    /// <summary>Whether the median is open here for a loop.</summary>
    public static bool Open(RoadEdge e, float s, float more = 0) { bool In(float d) => d > OpenFrom - more && d < OpenTo + more; return (e.Turns & 1) != 0 && In(s - e.CutA) || (e.Turns & 2) != 0 && In(e.Length - e.CutB - s) || e.CrossNear(s, 1.9f + more); }

    public TramTurn(RoadEdge e, byte way)
    {
        float cut = way == 0 ? e.CutA : e.CutB, line = e.Length - (way == 0 ? e.CutB : e.CutA), run = line - cut, c = e.T.LaneOffset(0); int sg = way == 0 ? 1 : -1; var p = new List<Vector3>(); Round = (e.Turns & (way == 0 ? 2 : 1)) != 0;
        void Put(float x, float s) { float at = way == 0 ? s : e.Length - s; var q = e.C.Offset(at, x * sg); p.Add(new Vector3(q.X, e.HeightAt(at), q.Y)); }
        void Straight(float x, float a, float b) { int n = Math.Max(1, (int)MathF.Ceiling(MathF.Abs(b - a) / 2)); for (int i = 0; i <= n; i++) Put(x, Mathf.Lerp(a, b, i / (float)n)); }
        if (Round)
        {
            // Right, a long way round to the left, and right again onto the other track.
            float r = Radius(e.T), up = Rise(e.T), y1 = line - Set - r - up, th = MathF.Atan2(up, c + Ease); S0 = y1 - Lead; S1 = e.Length - S0; From = y1 - 1; Back = e.Length - y1 + 1;
            Straight(c, S0, y1); Arc(c + Ease, y1, Ease, MathF.PI, MathF.PI - th); Arc(0, y1 + up, r, -th, MathF.PI + th); Arc(-c - Ease, y1, Ease, th, 0); Straight(-c, y1, S0);
            void Arc(float x, float y, float q, float a, float b) { int n = Math.Max(3, (int)MathF.Ceiling(MathF.Abs(b - a) * q / 0.5f)); for (int i = 1; i <= n; i++) { float k = Mathf.Lerp(a, b, i / (float)n); Put(x + MathF.Cos(k) * q, y + MathF.Sin(k) * q); } }
        }
        else
        {
            var (ya, wide) = Points(e.T, run, (e.Turns & 12) == 12); S1 = (way == 0 ? e.CutB : e.CutA) + Math.Min(Lead, run / 2); S0 = cut + Math.Max((e.Turns & 12) == 12 ? Math.Min(Lead, run / 2) + 0.1f : 0.1f, ya - Lead); From = 1e9f; Back = e.Length - cut - ya; float end = e.Length - S1;
            if (cut + ya > S0) Straight(c, S0, cut + ya); for (int i = 0, n = (int)(wide / 0.5f); i <= n; i++) { float k = i / (float)n, s = cut + ya + wide * k; if (s > S0 && s <= end) Put(c * (1 - 2 * k * k * (3 - 2 * k)), s); } if (end > cut + ya + wide) Straight(-c, cut + ya + wide, end); if (p.Count < 2) Straight(-c, S0, Math.Max(end, S0 + 0.5f));
        }
        for (int i = p.Count - 1; i > 0; i--) if (p[i].DistanceSquaredTo(p[i - 1]) < 1e-4f) p.RemoveAt(i); _p = p.ToArray(); _at = new float[_p.Length]; for (int i = 1; i < _p.Length; i++) _at[i] = _at[i - 1] + _p[i].DistanceTo(_p[i - 1]); L = _at[^1];
    }
    /// <summary>Where the points lie on a narrow street: metres from where the road begins, and how long the way over is. Far enough from the end that a whole streetcar fits behind them.</summary>
    static (float from, float wide) Points(RoadType t, float run, bool both) { float wide = t.LaneOffset(0) > 2.5f ? 24 : 16, a = Math.Max(both ? Math.Min(31.5f, run * 0.5f) : 0.5f, run - 32.5f - wide); return (a, Math.Min(wide, Math.Max(4, run - a - 2))); }

    public Vector3 At(float u, out Vector3 dir) { var a = Spot(Math.Max(0, u - 0.4f)); var b = Spot(Math.Min(L, u + 0.4f)); dir = (b - a).Normalized(); return Spot(u); }
    public Vector3 Spot(float u)
    {
        int lo = 0, hi = _p.Length - 2; while (lo < hi) { int m = (lo + hi + 1) / 2; if (_at[m] <= u) lo = m; else hi = m - 1; } return _p[lo].Lerp(_p[lo + 1], Math.Clamp((u - _at[lo]) / Math.Max(1e-4f, _at[lo + 1] - _at[lo]), 0, 1));
    }
    /// <summary>Whether something stands this close to the rails of the turn.</summary>
    public bool Near(Vector2 q, float d) { foreach (var p in _p) if (new Vector2(p.X, p.Z).DistanceSquaredTo(q) < d * d) return true; return false; }
}

public sealed partial class City
{
    readonly Dictionary<(int, byte), TramTurn> _turns = new(); int _turnsFor = -1;
    /// <summary>How a streetcar turns back where this road ends.</summary>
    public TramTurn TurnFor(RoadEdge e, byte way) { if (_turnsFor != RoadsVersion) { _turnsFor = RoadsVersion; _turns.Clear(); } if (!_turns.TryGetValue((e.Id, way), out var t)) _turns[(e.Id, way)] = t = new TramTurn(e, way); return t; }

    /// <summary>Lays a loop, or points where there is no room for one, wherever a streetcar line turns back on its own road. Stops move out of the way of a loop.</summary>
    void MarkTurns()
    {
        var now = new Dictionary<RoadEdge, byte>(); foreach (var l in Lines) if (l.Kind == TransitKind.Streetcar && l.Road.Count > 1) for (int i = 0; i < l.Road.Count; i++) { var (e, d) = l.Road[i]; if (l.Road[(i + 1) % l.Road.Count].e == e) now[e] = (byte)(now.GetValueOrDefault(e) | (d == 0 ? 2 : 1)); }
        foreach (var e in now.Keys.ToList()) { byte b = now[e]; float room = TramTurn.Room(e.T) * (b == 3 ? 2 : 1); if (TramTurn.Radius(e.T) <= 0 || e.Length - e.CutA - e.CutB < room || e.BridgeAt(b == 1 ? 0 : e.Length)) now[e] = (byte)(b << 2); }
        var fresh = Net.Edges.Values.Where(e => e.Turns != now.GetValueOrDefault(e)).ToList(); foreach (var e in fresh) e.Turns = now.GetValueOrDefault(e);
        var over = new Dictionary<RoadNode, HashSet<(int, int)>>(); foreach (var l in Lines) if (l.Kind == TransitKind.Streetcar) for (int i = 0; i < l.Road.Count; i++) { var (e, d) = l.Road[i]; var f = l.Road[(i + 1) % l.Road.Count].e; if (f == e) continue; var n = d == 0 ? e.B : e.A; if (!over.TryGetValue(n, out var set)) over[n] = set = new(); set.Add((e.Id, f.Id)); }
        var cross = Net.Nodes.Values.Where(n => over.TryGetValue(n, out var set) ? !set.SetEquals(n.Rails) : n.Rails.Length > 0).ToList(); foreach (var n in cross) n.Rails = over.TryGetValue(n, out var set) ? set.ToArray() : Array.Empty<(int, int)>();
        if (fresh.Count > 0) { _turns.Clear(); LineStreets(Array.Empty<int>(), fresh.Where(e => e.T.Divided).Select(e => e.Id)); } if (fresh.Count + cross.Count > 0) Net.Repaint(fresh, cross);
        foreach (var s in Stops) if (s.Kind == TransitKind.Streetcar && (s.Track.Turns & 3) != 0) { var e = s.Track; float lo = (e.Turns & 1) != 0 ? e.CutA + TramTurn.Depth(e.T) + TramTurn.Lead : 0, hi = e.Length - ((e.Turns & 2) != 0 ? e.CutB + TramTurn.Depth(e.T) + TramTurn.Lead : 0); if (s.S < lo || s.S > hi) { s.S = Math.Clamp(s.S, lo, hi); s.P = e.C.At(s.S); } }
    }

    /// <summary>The rails through a junction, as the curves that streetcars drive there: straight on, wherever there is only one way to go, and wherever a line turns.</summary>
    public static IEnumerable<(Vector3 a, Vector3 b, Vector3 c, Vector3 d)> RailCorners(RoadNode n)
    {
        for (int i = 0; i < n.Legs.Length; i++)
        {
            var l = n.Legs[i]; if (!l.CanArrive || !l.E.Rails(l.Way)) continue; var into = -l.Dir(0); var to = new List<int>(); for (int j = 0; j < n.Legs.Length; j++) if (n.Legs[j].E != l.E && n.Legs[j].CanLeave && n.Legs[j].E.Rails(n.Legs[j].AtStart ? 0 : 1) && n.MayCross(i, j) && into.Dot(n.Legs[j].Dir(0)) >= -0.3f) to.Add(j);
            foreach (int j in to)
            {
                var o = n.Legs[j]; if (to.Count > 1 && into.Dot(o.Dir(0)) < 0.7f && !n.Rails.Contains((l.E.Id, o.E.Id))) continue; int w = l.Way, w2 = o.AtStart ? 0 : 1; float line = l.E.Length - (w == 0 ? l.E.CutB : l.E.CutA), s = w2 == 0 ? o.E.CutA : o.E.CutB;
                var a = Life.Place(l.E, w, line, Lanes.Offset(l.E, w, 0, 0), out var da); var d = Life.Place(o.E, w2, s, Lanes.Offset(o.E, w2, 0, Math.Max(0, o.E.Length - (w2 == 0 ? o.E.CutB : o.E.CutA) - s)), out var dd); if (a.DistanceTo(d) < 0.3f) continue; Life.Curve(a, da, d, dd, out var b, out var c); yield return (a, b, c, d);
            }
        }
    }

    /// <summary>A roundabout has rails all the way around as soon as one road that ends there has them, so streetcars can turn on it.</summary>
    public void RailTheRings(IEnumerable<RoadNode> at)
    {
        var done = new HashSet<RoadEdge>(); foreach (var n in at.ToList()) foreach (var first in n.Edges.Where(Junctions.Ring).ToList())
        {
            if (done.Contains(first)) continue; var ring = new List<RoadEdge>(); var open = new Stack<RoadEdge>(); open.Push(first); while (open.Count > 0) { var e = open.Pop(); if (!done.Add(e)) continue; ring.Add(e); foreach (var m in new[] { e.A, e.B }) foreach (var x in m.Edges) if (Junctions.Ring(x) && !done.Contains(x)) open.Push(x); }
            bool on = ring.Any(e => e.A.Edges.Concat(e.B.Edges).Any(x => x.Has(RoadOpt.Tram) && !Junctions.Ring(x))); if (on) foreach (var e in ring) if (!e.Has(RoadOpt.Tram)) Net.SetOpt(e, e.Opt | RoadOpt.Tram);
        }
        Net.Commit();
    }
}
