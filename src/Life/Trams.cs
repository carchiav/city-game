using System;
using System.Collections.Generic;
using Godot;

namespace CityGame;

/// <summary>Streetcars drive among the cars, but keep to their rails, call at every stop, and turn back on a loop or over points at the end of the line.</summary>
public partial class Life
{
    /// <summary>Where on this road a streetcar or bus stands when it calls, seen by its own traffic, or null when it doesn't call on this side.</summary>
    float? CallAt(Car v, RoadEdge e, Stop stop)
    {
        if (stop.Track != e || v.Call == stop.Id) return null; float at = v.Way == 0 ? stop.S : e.Length - stop.S, line = e.Length - CutOut(e, v.Way), from = CutIn(e, v.Way); line -= v.Len * 0.5f + ((v.Way == 0 ? e.B : e.A).Zebra && line - from > v.Len + 4.5f ? 3.3f : 0.9f); if (v.Line.Kind == TransitKind.Bus) return v.Line.CallsAt(stop, v.Way) ? Math.Max(Math.Min(at, line), from + 1) : null;
        if (Turning(v, e, 1) is { } t) { if (!t.Round && at > t.S0) return null; /* on the other track, when it leaves again */ at = Math.Min(at, t.S0 - 0.05f); } if (Turning(v, e, -1) is { } b) at = Math.Max(at, b.S1); return Math.Max(Math.Min(at, line), from + 1); // all of it on this side of the junction, and in front of the crosswalk where there is room
    }
    /// <summary>Whether nobody is where a new bus or streetcar would appear, not even somebody between two lanes or in the junction behind it.</summary>
    bool Vacant(Car v, RoadEdge e, int way, int lane, float s)
    {
        var at = Flat(Place(e, way, s, Side(e, way, lane, s), out var go)); var d = Flat(go).Normalized(); float wide = VehicleRenderer.Info(v.Kind).Width; foreach (var c in Cars) { if (c.Gone || c.Off) continue; var q = Flat(c.Pos) - at; if (MathF.Abs(q.Dot(d)) < (c.Len + v.Len) * 0.5f + 2 && MathF.Abs(q.Cross(d)) < (wide + VehicleRenderer.Info(c.Kind).Width) * 0.5f + 0.4f) return false; } return true;
    }
    void Tram(Car v, RoadEdge e, float dt, ref float room, ref float lv)
    {
        v.Doors = 0; foreach (var stop in v.Line.Stops) { if (CallAt(v, e, stop) is not { } at) continue; float g = at - v.S; if (g < -1.2f || g > 40) continue; if (g + 0.9f < room) { room = Math.Max(0.1f, g + 0.9f); lv = 0; } if (g < 1.3f && v.V < 0.3f) { float stay = Stay(v.Line, stop) + (v.Hold > 6 ? HoldBack(v) : 0); v.Hold += dt; v.Doors = Math.Clamp(Math.Min(v.Hold, stay - v.Hold) / 1.8f, 0, 1); if (v.Hold > stay) { v.Hold = 0; v.Call = stop.Id; v.Wait = 0; } } return; }
    }

    public static bool EvenOut = true; /// <summary>Metres from the beginning of the round trip to each of its roads.</summary>
    readonly Dictionary<Trip, float[]> _miles = new(); float MileOf(Car v) { if (!_miles.TryGetValue(v.T, out var m)) { if (_miles.Count > 200) _miles.Clear(); m = new float[v.T.Edges.Length + 1]; for (int i = 0; i < v.T.Edges.Length; i++) m[i + 1] = m[i] + (_c.Net.Edges.GetValueOrDefault(v.T.Edges[i])?.Length ?? 0); _miles[v.T] = m; } return m[Math.Min(v.I, m.Length - 1)] + v.S; }
    /// <summary>Seconds more at a stop for whoever has caught up with the vehicle in front of them, so that buses of one line don't come in packs.</summary>
    float HoldBack(Car v)
    {
        if (!EvenOut || v.Line.Vehicles < 2 || v.Line.Length < 1) return 0; float me = MileOf(v), all = _miles[v.T][^1], gap = 1e9f; foreach (var o in Cars) if (o != v && o.Line == v.Line && o.T == v.T && !o.Gone) gap = Math.Min(gap, Mathf.PosMod(MileOf(o) - me, Math.Max(1, all))); float want = 0.5f * all / OutAt(v.Line.Vehicles, _c.Hour); return gap >= want ? 0 : Math.Min(14, (want - gap) / 9);
    }

    // ------------------------------------------------------------ turning back

    /// <summary>The turn at the end of this leg of the round trip (1) or the one it began with (-1), or null when the line just goes on.</summary>
    TramTurn Turning(Car v, RoadEdge e, int sg) { int n = v.T.Edges.Length; if (n < 2 || v.Line is not { Kind: TransitKind.Streetcar }) return null; int j = (v.I + sg + n) % n; return v.T.Edges[j] != e.Id ? null : _c.TurnFor(e, sg > 0 ? v.Way : v.T.Dirs[j]); }

    sealed class Shutting { public int Edge, Way, Tick; public float From; public Car Who; } /// <summary>Stretches of road that everybody else keeps out of, because a streetcar is about to turn across them.</summary>
    readonly List<Shutting> _closed = new();
    void Close(Car v, RoadEdge e, TramTurn t)
    {
        void Put(int way, float from) { foreach (var q in _closed) if (q.Who == v && q.Way == way) { q.Edge = e.Id; q.From = from; q.Tick = _tick; return; } _closed.Add(new Shutting { Edge = e.Id, Way = way, From = from, Who = v, Tick = _tick }); }
        if (t.From < 1e8f) Put(v.Way, t.From); Put(1 - v.Way, CutIn(e, 1 - v.Way));
    }
    /// <summary>Whether nobody may drive into this road from the junction where it begins.</summary>
    bool Shut(RoadEdge f, int way) { foreach (var q in _closed) if (q.Edge == f.Id && q.Way == way && q.From < CutIn(f, way) + 8) return true; return false; }
    /// <summary>Whether the way around is clear of everybody.</summary>
    bool PathFree(Car v, RoadEdge e, TramTurn t)
    {
        int w = v.Way, o = 1 - w; float past = t.Round ? t.From + 0.5f : e.Length - t.Back - 1; for (int ln = -1; ln < e.T.Lanes(w); ln++) { if (!t.Round && ln != 0) continue; foreach (var c in Queue(e.Id, w, ln)) if (c != v && c.Nose > past && (ln != 0 || c.S > v.S)) return false; }
        for (int ln = -1; ln < e.T.Lanes(o); ln++) foreach (var c in Queue(e.Id, o, ln)) if (c.Tail < t.Back) return false;
        foreach (var m in _manoeuvre) if (m != v && !m.Gone && m.Edge == e.Id && (m.Loop == null ? t.Near(Flat(m.Pos), 5) : m.Loop == t)) return false;
        var n = w == 0 ? e.B : e.A; foreach (var c in InNode(n.Id)) if (!c.Creep && c.To >= 0 && c.To < n.Legs.Length && n.Legs[c.To].E == e) return false; return true;
    }
    void StartTurn(Car v, TramTurn t) { Quit(v); v.Loop = t; v.L = t.L; v.U = Math.Clamp(v.S - t.S0, 0, TramTurn.Lead); v.Parking = 6; v.Hold = v.Ask = v.Wait = 0; v.Doors = 0; _manoeuvre.Add(v); }
    void StepTurn(Car v, float dt)
    {
        var t = v.Loop; if (!_c.Net.Edges.TryGetValue(v.Edge, out var e)) { v.Gone = true; return; } int next = (v.I + 1) % v.T.Edges.Length, w2 = v.T.Dirs[next]; Close(v, e, t); float left = v.L - v.U, room = 1e9f, v0 = 5;
        if (t.Round) { foreach (var o in Queue(e.Id, w2, 0)) if (o.S > t.S1 - 6) { room = left + o.Tail - t.S1 - v.Len * 0.5f - Gap; break; } v0 = Math.Min(v0, MathF.Sqrt(Math.Max(0, 1.8f * room))); } else v0 = Math.Min(v0, MathF.Sqrt(Math.Max(0, 1.6f * (left - 0.02f))) + 0.12f);
        v.V = Mathf.MoveToward(v.V, v0, dt * (v0 > v.V ? 0.9f : 3)); float ds = Math.Min(v.V * dt, Math.Max(0, Math.Min(t.Round ? left + 1 : left, room))); if (ds < v.V * dt) v.V = ds / Math.Max(dt, 1e-3f); v.U += ds; v.Odo += ds; v.Lights = CarLights.None; v.Pos = t.At(Math.Min(v.U, v.L), out v.Dir);
        if (v.U < v.L - 0.03f) return;
        // Around the loop it is simply back on its rails. Behind the points the driver walks to the other end first.
        if (!t.Round && (v.Hold += dt) < 4) { v.V = 0; return; } float s = t.S1 + (t.Round ? v.U - v.L : 0); v.I = next; v.Loop = null; v.Parking = 0; v.Hold = v.Ask = v.Wait = 0; v.Want = 0; if (!t.Round) v.V = 0; Join(v, e, w2, 0, s, true); v.Lat = Side(e, w2, 0, s); v.Pos = Place(e, w2, s, v.Lat, out v.Dir); v.Turn = TurnAhead(v);
    }
    /// <summary>What a turning streetcar covers: its three sections now, and the rails still in front of it.</summary>
    void CoverOf(Car v)
    {
        v.Poses.Clear(); v.Sweep.Clear(); Sections(v); foreach (var (p, d) in _parts) v.Poses.Add((Flat(p), Flat(d).Normalized())); for (float u = Math.Max(0, v.U - 16); u < v.L; u += 1.5f) v.Sweep.Add(Flat(v.Loop.Spot(u)));
    }

    // ------------------------------------------------------------ on the rails

    readonly List<Vector3> _fore = new(), _aft = new(), _rail = new(); readonly (Vector3 p, Vector3 d)[] _parts = new (Vector3, Vector3)[3];
    /// <summary>The rails from the middle of a streetcar forward (1) or backward (-1) for so many metres: along its lane, around corners and loops and onto the next road.</summary>
    void RailsOf(Car v, int sg, float need, List<Vector3> l)
    {
        l.Clear(); l.Add(v.Pos); float have = 0; int n = v.T.Edges.Length, i = v.I; RoadEdge E(int k) => _c.Net.Edges.GetValueOrDefault(v.T.Edges[k]);
        bool Add(Vector3 p) { float d = p.DistanceTo(l[^1]); if (d > 0.02f) { l.Add(p); have += d; } return have >= need; }
        bool Lane(RoadEdge e, int way, float a, float b) { int k = Math.Max(1, (int)MathF.Ceiling(MathF.Abs(b - a))); for (int q = 1; q <= k; q++) { float s = Mathf.Lerp(a, b, q / (float)k); if (Add(Place(e, way, s, Side(e, way, 0, s), out _))) return true; } return false; }
        bool Corner(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t0, float t1) { int k = Math.Max(2, (int)(a.DistanceTo(d) * MathF.Abs(t1 - t0) * 1.2f)); for (int q = 1; q <= k; q++) if (Add(Bez(a, b, c, d, Mathf.Lerp(t0, t1, q / (float)k)))) return true; return false; }
        bool Around(TramTurn t, float a, float b) { int k = Math.Max(1, (int)MathF.Ceiling(MathF.Abs(b - a) / 0.8f)); for (int q = 1; q <= k; q++) if (Add(t.Spot(Mathf.Lerp(a, b, q / (float)k)))) return true; return false; }
        float s0 = v.S; if (v.Loop is { } on) { if (Around(on, v.U, sg > 0 ? on.L : 0)) return; if (sg < 0) s0 = on.S0; else if (on.Round) { i = (i + 1) % n; s0 = on.S1; } else { Straight(); return; } }
        else if (v.Crossing) { if (Corner(v.A, v.B, v.C, v.D, v.U / v.L, sg > 0 ? 1 : 0)) return; if (sg > 0) i = (i + 1) % n; if (E(i) is { } to) s0 = sg > 0 ? CutIn(to, v.T.Dirs[i]) : to.Length - CutOut(to, v.T.Dirs[i]); }
        for (int guard = 0; guard < 8; guard++)
        {
            if (E(i) is not { } e) break; byte way = v.T.Dirs[i]; int j = (i + sg + n) % n; var f = E(j); var t = f == e && n > 1 ? _c.TurnFor(e, sg > 0 ? way : v.T.Dirs[j]) : null; if (t is { Round: false } && sg < 0) t = null; // behind the points it stands with its back to the end of the rails
            float end = t != null ? sg > 0 ? t.S0 : t.S1 : sg > 0 ? e.Length - CutOut(e, way) : CutIn(e, way); if ((end - s0) * sg > 0 && Lane(e, way, s0, end)) return;
            if (t != null) { if (Around(t, sg > 0 ? Math.Clamp(s0 - t.S0, 0, TramTurn.Lead) /* rolled a little into the turn before it had to wait: from there on, not back to its beginning first, or all of it would be drawn metres too far back */ : t.L, sg > 0 ? t.L : 0) || !t.Round) break; i = j; s0 = sg > 0 ? t.S1 : t.S0; continue; } if (f == null || f == e) break;
            var (x, wx, y, wy) = sg > 0 ? (e, (int)way, f, (int)v.T.Dirs[j]) : (f, (int)v.T.Dirs[j], e, (int)way); float line = x.Length - CutOut(x, wx), into = CutIn(y, wy);
            var a = Place(x, wx, line, Side(x, wx, 0, line), out var da); var d = Place(y, wy, into, Side(y, wy, 0, into), out var dd); Curve(a, da, d, dd, out var b, out var c); if (Corner(a, b, c, d, sg > 0 ? 0 : 1, sg > 0 ? 1 : 0)) return; i = j; s0 = sg > 0 ? into : line;
        }
        Straight(); // past the end of the rails: straight on
        void Straight() { if (have >= need) return; var way = l.Count > 1 ? (l[^1] - l[^2]).Normalized() : v.Dir * sg; l.Add(l[^1] + way * (need - have + 1)); }
    }
    /// <summary>Where the three sections of a streetcar are. Each one lies between two joints on the rails, so in a corner they still meet end to end.</summary>
    void Sections(Car v)
    {
        float left = v.Len * 0.5f; RailsOf(v, 1, left, _fore); RailsOf(v, -1, left + 3, _aft); int i = 1; while (i < _fore.Count - 1 && left > _fore[i].DistanceTo(_fore[i - 1])) { left -= _fore[i].DistanceTo(_fore[i - 1]); i++; }
        _rail.Clear(); _rail.Add(_fore[i - 1].MoveToward(_fore[i], left)); for (int k = i - 1; k >= 0; k--) _rail.Add(_fore[k]); for (int k = 1; k < _aft.Count; k++) _rail.Add(_aft[k]);
        var a = _rail[0]; int at = 1; for (int s = 0; s < 3; s++)
        {
            float L = RailSizes.Length[(int)RailKind.TramHead + s]; while (at < _rail.Count && _rail[at].DistanceTo(a) < L) at++; Vector3 b;
            if (at >= _rail.Count) b = a + (_rail[^1] - _rail[^2]).Normalized() * L; else { var p = _rail[at - 1]; var r = _rail[at]; float lo = 0, hi = 1; for (int k = 0; k < 14; k++) { float m = (lo + hi) / 2; if (p.Lerp(r, m).DistanceTo(a) < L) lo = m; else hi = m; } b = p.Lerp(r, hi); }
            _parts[s] = ((a + b) * 0.5f, (a - b).Normalized()); a = b;
        }
    }
}
