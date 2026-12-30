using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

public enum TransitKind : byte { Train, Subway, Streetcar, Bus }

/// <summary>A place to get on and off.</summary>
public sealed class Stop
{
    public int Id, Line = -1; public TransitKind Kind; public Vector2 P; /// <summary>The track it stands on, the road people reach it by, and the station building if it has one.</summary>
    public RoadEdge Track, Road; public float S; public Building B; /// <summary>People getting on and off here each day.</summary>
    public float On, Off; public string Name = "";
    public readonly List<(Stop to, float time, List<(RoadEdge e, byte d)> way)> Next = new();
}

/// <summary>Everything one connected set of tracks runs: its stops, the round trip through all of them, and the vehicles on it.</summary>
public sealed class TransitLine
{
    public int Id; public TransitKind Kind; public string Name = ""; public byte Paint; public readonly List<Stop> Stops = new(); public bool Outside; public float Riders; /// <summary>The player's line behind it, if somebody drew it.</summary>
    public MyLine Mine; /// <summary>The roads of the round trip, each stretch once, and which of them every piece of Way lies on.</summary>
    readonly HashSet<(Stop, byte)> _calls = new(); bool _callsDone;
    /// <summary>Whether vehicles driving this way along the street stop there. On a loop only one side has a stop.</summary>
    public bool CallsAt(Stop s, byte way) { if (!_callsDone) { _callsDone = true; for (int i = 0; i < Calls.Count; i++) { int j = At.FindIndex(a => a >= Calls[i].at - 0.01f); if (j >= 0 && Way[j].e == Calls[i].stop.Track) _calls.Add((Calls[i].stop, Way[j].d)); var w = Way[(j - 1 + Way.Count) % Way.Count]; if (w.e == Calls[i].stop.Track) _calls.Add((Calls[i].stop, w.d)); } } return _calls.Contains((s, way)); }
    public readonly List<(RoadEdge e, byte d)> Road = new(); public readonly List<int> RoadOf = new();
    public bool Ring; /* goes round and round, never back the same way */ public void Fold() { Road.Clear(); RoadOf.Clear(); foreach (var w in Way) { if (Road.Count == 0 || Road[^1] != (w.e, w.d)) Road.Add((w.e, w.d)); RoadOf.Add(Road.Count - 1); } if (Road.Count > 1 && Road[^1] == Road[0]) { int last = Road.Count - 1; Road.RemoveAt(last); for (int i = 0; i < RoadOf.Count; i++) if (RoadOf[i] == last) RoadOf[i] = 0; } }
    /// <summary>The round trip: road by road, with the distance and time at which each begins, and the stops along it.</summary>
    public readonly List<(RoadEdge e, byte d, float s0, float s1)> Way = new(); public readonly List<float> At = new(); public readonly List<(float at, Stop stop)> Calls = new(); public float Length, Trip, /* seconds a round really takes, and how many of them are lost to traffic */ Real, Slow; public int Vehicles; public float Headway = 200;
    public float Speed => Kind == TransitKind.Train ? 24 : Kind == TransitKind.Subway ? 19 : Kind == TransitKind.Streetcar ? 10 : 11; public float Dwell => Kind == TransitKind.Train ? 16 : Kind == TransitKind.Subway ? 13 : Kind == TransitKind.Streetcar ? 9 : 8;

    /// <summary>Where a vehicle is after some seconds: metres along the round trip, how fast it goes, and how far its doors are open.</summary>
    public (float at, float v, float doors, Stop stop) Place(float t)
    {
        if (Calls.Count == 0) return (0, 0, 0, null); t = Mathf.PosMod(t, Trip); float a = 0.9f, vmax = Speed;
        for (int i = 0; i < Calls.Count; i++)
        {
            float from = Calls[i].at, to = i + 1 < Calls.Count ? Calls[i + 1].at : Length + Calls[0].at, d = to - from, run = Run(d); if (t < Dwell) { float o = Math.Min(1, Math.Min(t, Dwell - t) / 2.2f); return (from, 0, Math.Clamp(o, 0, 1), Calls[i].stop); } t -= Dwell; if (t >= run) { t -= run; continue; }
            // Speed up evenly, hold, slow down evenly.
            float ta = Math.Min(vmax / a, MathF.Sqrt(d / a)), vm = ta * a, hold = run - 2 * ta; if (t < ta) return (from + 0.5f * a * t * t, a * t, 0, null); if (t < ta + hold) return (from + 0.5f * a * ta * ta + vm * (t - ta), vm, 0, null); float q = run - t; return (to - 0.5f * a * q * q, a * q, 0, null);
        }
        return (Calls[0].at, 0, 0, Calls[0].stop);
    }
    float Run(float d) { const float a = 0.9f; float ta = Math.Min(Speed / a, MathF.Sqrt(d / a)); return 2 * ta + Math.Max(0, d - a * ta * ta) / Speed; }
    public void Timetable() { Trip = 0; for (int i = 0; i < Calls.Count; i++) Trip += Dwell + Run((i + 1 < Calls.Count ? Calls[i + 1].at : Length + Calls[0].at) - Calls[i].at); Trip = Math.Max(Trip, 1); }
}

/// <summary>What the traffic equations need to know about rail: where people can board and how long it takes from each stop to every other.</summary>
public sealed class TransitMap
{
    public int Count; public bool[] IsBus = Array.Empty<bool>(); public int[] LineOf = Array.Empty<int>(), /* its station building, or 0 */ House = Array.Empty<int>(); /// <summary>People an hour that vehicles of the line can carry away from this stop, one way.</summary>
    public float[] Room = Array.Empty<float>(); public int[] Id = Array.Empty<int>(), Edge = Array.Empty<int>(); public Vector2[] At = Array.Empty<Vector2>(); /* metres people walk around to get across the road at a stop */ public float[] Around = Array.Empty<float>(); public float[] Reach = Array.Empty<float>(), Wait = Array.Empty<float>(), Time = Array.Empty<float>(); public int[] Pred = Array.Empty<int>(); public List<(int to, float t)>[] Links = Array.Empty<List<(int, float)>>(); /// <summary>Share of freight that still goes by road.</summary>
    public float Lorries = 1;
    /// <summary>Quickest ride between all stops, changes included.</summary>
    public void Solve()
    {
        int S = Count; Time = new float[S * S]; Pred = new int[S * S]; if (S == 0) return; System.Threading.Tasks.Parallel.For(0, S, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = 4 }, a =>
        {
            var q = new PriorityQueue<int, float>(); int o = a * S; for (int j = 0; j < S; j++) { Time[o + j] = 1e9f; Pred[o + j] = -1; } Time[o + a] = 0; q.Enqueue(a, 0);
            while (q.TryDequeue(out int u, out float t)) { if (t > Time[o + u]) continue; foreach (var (v, d) in Links[u]) if (t + d < Time[o + v]) { Time[o + v] = t + d; Pred[o + v] = u; q.Enqueue(v, t + d); } }
        });
    }
}

public sealed partial class City
{
    public readonly List<Stop> Stops = new(); public readonly List<TransitLine> Lines = new(); (int, int, int, int, int) _stopsFor = (-1, -1, -1, -1, -1); public float RailRiders, BusRidersAll;
    /// <summary>Changes whenever a station or depot opens, closes, loses its power or is taken away.</summary>
    int StationsNow() { int h = 17; foreach (var b in Civics) if (b.Civic is { } d && (d.Stop != null || d.Look is Look.TramDepot or Look.BusDepot)) h = h * 31 + b.Id * 4 + (b.State == BuildState.Active ? 2 : 0) + (b.Powered ? 1 : 0); return h; }
    public static TransitKind KindOf(RoadKind k) => k == RoadKind.Rail ? TransitKind.Train : k == RoadKind.Subway ? TransitKind.Subway : TransitKind.Streetcar;
    /// <summary>The middle of the track at a station.</summary>
    public static Vector2 TrackPoint(Building b) => b.Center + b.Front * b.Civic.TrackZ;
    /// <summary>The same for every track of the station: a transfer station has a second one that crosses the first at a right angle.</summary>
    public static IEnumerable<Vector2> TrackPoints(Building b) { yield return TrackPoint(b); if (b.Civic.CrossX is { } x) yield return CrossPoint(b, x); }
    public static Vector2 CrossPoint(Building b, float x) => b.Center + new Vector2(-b.Front.Y, b.Front.X) * -x;

    /// <summary>Finds stations and streetcar stops, and strings lines through every connected set of tracks.</summary>
    public void UpdateLines()
    {
        if (RunsItself(TransitKind.Bus)) PlanBuses(); var key = (RoadsVersion, RailVersion, StationsNow(), LinesVersion, !RunsItself(TransitKind.Bus) ? (int)(Day / 20) : (int)_autoAt); if (key == _stopsFor) return; var ran = _stopsFor.Item4 == LinesVersion ? MyLines.Where(m => m.Runs != null).ToList() : null; _stopsFor = key; var old = Stops.ToDictionary(s => s.Id); Stops.Clear(); Lines.Clear();
        foreach (var b in Civics)
        {
            if (b.Civic?.Stop is not { } kind || b.State != BuildState.Active || !b.Powered || !RunsItself(KindOf(kind))) continue; int side = 0; foreach (var (t, s) in TracksOf(b))
            Stops.Add(new Stop { Id = b.Id * 4 + 2 * side++, Kind = KindOf(kind), P = b.Center, Track = t, S = s, Road = b.Edge, B = b, Name = b.Name ?? "Station" });
        }
        // Streetcars stop about every 230 m along their rails, wherever a depot is joined to them.
        var tram = Net.Edges.Values.Where(e => e.Has(RoadOpt.Tram)).OrderBy(e => e.Id).ToList(); if (tram.Count > 0 && RunsItself(TransitKind.Streetcar))
        {
            var live = new HashSet<RoadEdge>(); var open = new Stack<RoadEdge>(); foreach (var b in Civics) if (b.Look == Look.TramDepot && b.State == BuildState.Active && b.Powered && b.Edge != null) { if (b.Edge.Has(RoadOpt.Tram)) open.Push(b.Edge); foreach (var n in new[] { b.Edge.A, b.Edge.B }) foreach (var e in n.Edges) if (e.Has(RoadOpt.Tram)) open.Push(e); }
            while (open.Count > 0) { var e = open.Pop(); if (!live.Add(e)) continue; foreach (var n in new[] { e.A, e.B }) foreach (var x in n.Edges) if (x.Has(RoadOpt.Tram) && !live.Contains(x)) open.Push(x); }
            var at = new List<Vector2>(); foreach (var e in tram) { if (!live.Contains(e) || e.Length < 34) continue; var p = e.C.At(e.Length / 2); if (at.Any(q => q.DistanceSquaredTo(p) < 210 * 210)) continue; at.Add(p); Stops.Add(new Stop { Id = e.Id * 4 + 1, Kind = TransitKind.Streetcar, P = p, Track = e, S = e.Length / 2, Road = e, Name = e.Name }); }
        }
        foreach (var s in Stops) if (old.TryGetValue(s.Id, out var o)) { s.On = o.On; s.Off = o.Off; }
        foreach (var s in Stops) FindNext(s);
        var seen = new HashSet<Stop>(); foreach (var s in Stops.OrderBy(x => x.Next.Count).ThenBy(x => x.Id))
        {
            if (!seen.Add(s)) continue; var l = new TransitLine { Id = Lines.Count, Kind = s.Kind }; var st = new Stack<Stop>(); st.Push(s); while (st.Count > 0) { var x = st.Pop(); x.Line = l.Id; l.Stops.Add(x); foreach (var (to, _, _) in x.Next) if (seen.Add(to)) st.Push(to); }
            l.Paint = (byte)((l.Stops.Min(x => x.Id) / 4 + (int)l.Kind * 3) % 8); l.Name = l.Kind == TransitKind.Streetcar ? $"Streetcar {l.Id + 1}" : l.Stops[0].Track.Name; Lines.Add(l); Tour(l, s); l.Fold();
        }
        foreach (var m in MyLines) BuildLine(m); if (ran != null && _dark.Count == 0) foreach (var g in ran.Where(m => m.Runs == null && m.Trouble != null && m.Stops.Count > 0).GroupBy(m => m.Trouble)) { var m = g.First(); int more = g.Count() - 1; Tell("line" + g.Key, $"{m.Name}{(more == 0 ? "" : $" and {more} more {(more == 1 ? "line" : "lines")}")} no longer {(more == 0 ? "runs" : "run")}. {g.Key}. See the Lines window.", 2, new Godot.Vector3(m.Stops[0].P.X, m.Stops[0].Y, m.Stops[0].P.Y), 1); } if (RunsItself(TransitKind.Bus)) foreach (var m in _autoBus) BuildLine(m); foreach (var s in Stops) if (old.TryGetValue(s.Id, out var o)) { s.On = o.On; s.Off = o.Off; } RunLines(); MarkTurns(); KerbStops.Clear(); foreach (var (s, way) in StreetStops()) { if (!KerbStops.TryGetValue(s.Track.Id, out var ks)) KerbStops[s.Track.Id] = ks = new(); ks.Add((s, way, s.Kind == TransitKind.Bus ? 8.5f : 16)); } LinesDrawn++;
        foreach (var l in Lines.Where(l => l.Kind == TransitKind.Train && l.Mine == null)) l.Outside = ReachesOut(l.Stops[0]); foreach (var s in Stops) if (s.Line >= 0 && s.Line < Lines.Count) Lines[s.Line].Riders += s.On; // as many as before, until the next count
    }

    /// <summary>Stops in the street by road: which side, and how much of the kerb they keep clear. LinesDrawn goes up whenever they changed.</summary>
    public readonly Dictionary<int, List<(Stop s, byte way, float half)>> KerbStops = new(); public int LinesDrawn;
    IEnumerable<RoadEdge> TracksAt(RoadNode n, TransitKind k) => k == TransitKind.Streetcar ? n.Edges.Where(e => e.Has(RoadOpt.Tram)) : n.Edges.Where(e => KindOf(e.T.Kind) == k);
    static float RideTime(RoadEdge e, byte d, float len, TransitKind k) => k == TransitKind.Train ? len / 21 : k == TransitKind.Subway ? len / 17 : k == TransitKind.Bus ? e.Has(RoadOpt.BusLane) ? len / 11 : Math.Max(len / Math.Min(11, e.T.SpeedKmh / 3.6f * 0.85f), e.Time[d] * len / Math.Max(1, e.Length) * 1.05f) : e.Has(RoadOpt.BusLane) ? len / 9.5f : Math.Max(len / 9.5f, e.Time[d] * len / Math.Max(1, e.Length) * 1.1f);

    /// <summary>The nearest stops along the track each way, and the way there.</summary>
    void FindNext(Stop s)
    {
        s.Next.Clear(); var on = new Dictionary<RoadEdge, List<Stop>>(); foreach (var x in Stops) if (x.Kind == s.Kind) { if (!on.TryGetValue(x.Track, out var l)) on[x.Track] = l = new(); l.Add(x); }
        var q = new PriorityQueue<(RoadNode n, RoadEdge via, byte d), float>(); var from = new Dictionary<(RoadNode, RoadEdge), (RoadNode n, RoadEdge via)>(); var done = new HashSet<(RoadNode, RoadEdge)>(); float extra = s.Kind == TransitKind.Train ? 34 : s.Kind == TransitKind.Subway ? 28 : 16;
        // Along the first piece of track, both ways.
        foreach (byte d in new byte[] { 0, 1 })
        {
            if (d == 1 && s.Track.T.OneWay) continue; Stop near = null; foreach (var x in on[s.Track]) if (x != s && (d == 0 ? x.S > s.S : x.S < s.S) && (near == null || MathF.Abs(x.S - s.S) < MathF.Abs(near.S - s.S))) near = x;
            if (near != null) { s.Next.Add((near, RideTime(s.Track, d, MathF.Abs(near.S - s.S), s.Kind) + extra, new() { (s.Track, d) })); continue; } var n = d == 0 ? s.Track.B : s.Track.A; q.Enqueue((n, s.Track, d), RideTime(s.Track, d, d == 0 ? s.Track.Length - s.S : s.S, s.Kind)); from[(n, s.Track)] = (null, null);
        }
        while (q.TryDequeue(out var c, out float t))
        {
            if (!done.Add((c.n, c.via)) || t > 900) continue; var arrive = c.d == 0 ? c.via.C.Dir(c.via.Length) : -c.via.C.Dir(0);
            foreach (var e in TracksAt(c.n, s.Kind))
            {
                if (e == c.via) continue; byte d = (byte)(e.A == c.n ? 0 : 1); if (d == 1 && e.T.OneWay) continue; var leave = d == 0 ? e.C.Dir(0) : -e.C.Dir(e.Length); if (arrive.Dot(leave) < (s.Kind == TransitKind.Streetcar ? -0.3f : 0.9f)) continue; // trains can't turn on the spot
                Stop hit = null; if (on.TryGetValue(e, out var l)) foreach (var x in l) if (x != s && (hit == null || (d == 0 ? x.S < hit.S : x.S > hit.S))) hit = x;
                if (hit != null)
                {
                    if (s.Next.Any(z => z.to == hit)) continue; var way = new List<(RoadEdge, byte)> { (e, d) }; var (n, via) = (c.n, c.via); while (via != null) { way.Add((via, (byte)(via.B == n ? 0 : 1))); (n, via) = from[(n, via)]; } way.Reverse(); s.Next.Add((hit, t + RideTime(e, d, d == 0 ? hit.S : e.Length - hit.S, s.Kind) + extra, way)); continue;
                }
                var o = e.Other(c.n); if (!done.Contains((o, e)) && !from.ContainsKey((o, e))) { from[(o, e)] = (c.n, c.via); q.Enqueue((o, e, d), t + RideTime(e, d, e.Length, s.Kind)); }
            }
        }
    }

    bool ReachesOut(Stop s) { var seen = new HashSet<RoadNode>(); var st = new Stack<RoadNode>(); st.Push(s.Track.A); while (st.Count > 0) { var n = st.Pop(); if (!seen.Add(n)) continue; if (n.Outside) return true; foreach (var e in TracksAt(n, s.Kind)) st.Push(e.Other(n)); } return false; }

    /// <summary>One round trip that calls at every stop of the line and comes back to where it began.</summary>
    static void Tour(TransitLine l, Stop first)
    {
        var order = new List<(Stop a, Stop b, List<(RoadEdge e, byte d)> way)>(); var seen = new HashSet<Stop> { first };
        void Visit(Stop a) { foreach (var (b, _, way) in a.Next.OrderBy(x => x.time)) { if (!seen.Add(b)) continue; var home = b.Next.FirstOrDefault(x => x.to == a); order.Add((a, b, way)); Visit(b); if (home.to != null) order.Add((b, a, home.way)); else { seen.Remove(b); return; } } }
        Visit(first); if (order.Count == 0) return; float at = 0; foreach (var (a, b, way) in order)
        {
            l.Calls.Add((at, a)); for (int i = 0; i < way.Count; i++) { var (e, d) = way[i]; float s0 = i == 0 ? a.S : d == 0 ? 0 : e.Length, s1 = i == way.Count - 1 ? b.S : d == 0 ? e.Length : 0; l.At.Add(at); l.Way.Add((e, d, s0, s1)); at += MathF.Abs(s1 - s0); }
        }
        l.Length = at; l.Timetable();
    }

    /// <summary>Where the round trip is after some metres: which road, which way, how far along it.</summary>
    public static bool Along(TransitLine l, float at, out RoadEdge e, out byte d, out float s)
    {
        e = null; d = 0; s = 0; if (l.Way.Count == 0) return false; at = Mathf.PosMod(at, l.Length); int lo = 0, hi = l.At.Count - 1; while (lo < hi) { int m = (lo + hi + 1) / 2; if (l.At[m] <= at) lo = m; else hi = m - 1; } var w = l.Way[lo]; e = w.e; d = w.d; s = w.s0 + (w.s1 >= w.s0 ? 1 : -1) * (at - l.At[lo]); return true;
    }

    TransitMap BuildStops(Dictionary<int, int> index)
    {
        UpdateLines(); int S = Stops.Count; var m = new TransitMap { Count = S, Id = Stops.Select(x => x.Id).ToArray(), At = Stops.Select(x => x.P).ToArray(), Edge = Stops.Select(x => x.Road != null && index.TryGetValue(x.Road.Id, out int i) ? i : -1).ToArray(), Lorries = Lines.Any(l => l.Outside) ? 0.72f : 1, IsBus = Stops.Select(x => x.Kind == TransitKind.Bus).ToArray(), Room = Stops.Select(x => 3600 / Math.Max(20, Lines[x.Line].Headway) * Holds(x.Kind) / Junctions.Real).ToArray(), LineOf = Stops.Select(x => x.Line).ToArray(), House = Stops.Select(x => x.B?.Id ?? 0).ToArray() }; RunLines();
        m.Wait = Stops.Select(x => Math.Min(420, Lines[x.Line].Headway * 0.5f) + (x.Kind == TransitKind.Bus ? 80 : 0) + LeftBehind(x)).ToArray(); /* people count a bus ride as a little longer than it is */ m.Reach = Stops.Select(x => ReachOf(x.Kind)).ToArray(); m.Around = Stops.Select(x => x.Road == null || x.B != null ? 0 : WayAcross(x.Road, x.Road.C.Closest(x.P, out _)) * 0.25f).ToArray(); /* there or back, not both: one side of the road is the wrong one */ var at = new Dictionary<Stop, int>(); for (int i = 0; i < S; i++) at[Stops[i]] = i;
        m.Links = Stops.Select(x => x.Next.Select(z => (at[z.to], z.time * Squeezed(x))).ToList()).ToArray(); var line = m.LineOf; var place = m.At; Parallel.For(0, S, i => { for (int j = 0; j < S; j++) if (line[i] != line[j] && place[i].DistanceSquaredTo(place[j]) < 260 * 260) m.Links[i].Add((j, place[i].DistanceTo(place[j]) / 1.2f + m.Wait[j] + 40)); }); return m;
    }

    /// <summary>Seconds more at the stop because full vehicles leave without you, and how much longer a ride feels when it is packed.</summary>
    float LeftBehind(Stop s) { float c = CrowdAt(s); return c < 0.85f ? 0 : Lines[s.Line].Headway * Math.Min(4, (c - 0.85f) * 1.6f); } float Squeezed(Stop s) => 1 + 0.45f * Math.Clamp((CrowdAt(s) - 0.6f) / 0.6f, 0, 1);
    /// <summary>Counts who gets on and off where.</summary>
    static void CountRiders(Snap s, TrafficResult r) { int S = s.Stops.Count; r.StopOn = new float[S]; r.StopOff = new float[S]; for (int a = 0; a < S; a++) for (int b = 0; b < S; b++) { float f = r.RailOD[a * S + b]; if (f <= 0) continue; r.StopOn[a] += f * 0.5f; r.StopOff[b] += f * 0.5f; r.StopOn[b] += f * 0.5f; r.StopOff[a] += f * 0.5f; } Crowds(s, r); }

    /// <summary>People one vehicle holds, sitting and standing.</summary>
    public static float Holds(TransitKind k) => k switch { TransitKind.Train => 640, TransitKind.Subway => 440, TransitKind.Streetcar => 170, _ => 65 };
    const float PeakShare = 0.17f; readonly Dictionary<int, float> _crowd = new();
    /// <summary>How full vehicles are when they leave this stop in the busiest hour: 1 is every place taken, above that people are left behind.</summary>
    public float CrowdAt(Stop s) => _crowd.GetValueOrDefault(s.Id);
    public (float full, Stop where) CrowdOn(TransitLine l) { float m = 0; Stop at = null; foreach (var s in l.Stops) { float c = CrowdAt(s); if (c > m) { m = c; at = s; } } return (m, at); }
    /// <summary>Follows every rider from stop to stop and adds up how many are on board between each two, against what the vehicles hold.</summary>
    static void Crowds(Snap s, TrafficResult r)
    {
        int S = s.Stops.Count; r.StopFull = new float[S]; var on = new Dictionary<int, float>(); for (int a = 0; a < S; a++) for (int b = 0; b < S; b++) { float f = r.RailOD[a * S + b]; if (f <= 0) continue; int v = b; for (int g = 0; g < 400 && v != a; g++) { int u = s.Stops.Pred[a * S + v]; if (u < 0) break; on[u * S + v] = on.GetValueOrDefault(u * S + v) + f; v = u; } }
        foreach (var (k, f) in on) { int u = k / S, v = k % S; if (s.Stops.LineOf[u] != s.Stops.LineOf[v]) continue; float x = f * PeakShare / Math.Max(1, s.Stops.Room[u]); r.StopFull[u] = Math.Max(r.StopFull[u], x); r.StopFull[v] = Math.Max(r.StopFull[v], x); } // out in the morning, back in the evening
    }
    void LoadStops(TrafficResult r)
    {
        RailRiders = BusRidersAll = 0; var on = new Dictionary<int, int>(); for (int i = 0; i < r.StopId.Length; i++) on[r.StopId[i]] = i; foreach (var l in Lines) l.Riders = 0; foreach (var x in Stops) { bool k = on.TryGetValue(x.Id, out int i) && r.StopOn != null; x.On = k ? r.StopOn[i] : 0; x.Off = k ? r.StopOff[i] : 0; if (r.StopFull != null) { float now = k ? r.StopFull[i] : 0; _crowd[x.Id] = _crowd.TryGetValue(x.Id, out float c) ? c + (now - c) * 0.35f : now; } if (x.Kind == TransitKind.Bus) BusRidersAll += x.On; else RailRiders += x.On; if (x.Line >= 0 && x.Line < Lines.Count) Lines[x.Line].Riders += x.On; }
        if (r.StopFull != null) foreach (var l in Lines) if (l.Mine != null && l.Vehicles > 0) { float most = 0; bool any = false; foreach (var x in l.Stops) if (on.TryGetValue(x.Id, out int i)) { any = true; most = Math.Max(most, r.StopFull[i]); } if (any) l.Mine.Load = l.Mine.Load <= 0 ? most * l.Vehicles : Mathf.Lerp(l.Mine.Load, most * l.Vehicles, 0.35f); }
        // How many people sit in the buses that pass on each street.
        foreach (var e in Net.Edges.Values) { e.Bus = false; e.BusRiders = 0; } foreach (var l in Lines) if (l.Kind == TransitKind.Bus && l.Vehicles > 0) { var seen = new HashSet<RoadEdge>(); foreach (var (e, _) in l.Road) if (seen.Add(e)) { e.Bus = true; e.BusRiders += l.Riders * 0.5f; } }
    }

    /// <summary>
    /// Neighborhoods joined by a line are closer than the road makes them, for the job market as well. What counts is how many
    /// people in each can walk to a stop, wherever it stands: a station just across the border serves this side too.
    /// </summary>
    static void RideBetweenHoods(Snap s, TrafficResult r, int nh)
    {
        int S = s.Stops.Count; var w = new float[nh * S]; var feet = new float[nh * S]; var all = new float[nh]; for (int i = 0; i < s.Edges; i++) { int h = s.Dist[i]; if (h < 0 || h >= nh) continue; float x = s.Res[i] + s.JobsW[1][i] + s.JobsW[2][i] + s.JobsW[3][i]; if (x <= 0) continue; all[h] += x; if (s.Near[i] == null) continue; for (int q = 0; q < s.Near[i].Length; q++) { int j = s.Near[i][q]; w[h * S + j] += x; feet[h * S + j] += x * s.NearFeet[i][q]; } }
        var near = new List<(int j, float t, float share)>[nh]; for (int h = 0; h < nh; h++) { near[h] = new(); for (int j = 0; j < S; j++) { float x = w[h * S + j]; if (x > 0.04f * all[h] && x > 0) near[h].Add((j, feet[h * S + j] / x / 1.35f, x / all[h])); } near[h].Sort((a, b) => b.share.CompareTo(a.share)); if (near[h].Count > 5) near[h].RemoveRange(5, near[h].Count - 5); }
        for (int i = 0; i < nh; i++) for (int j = 0; j < nh; j++) { if (i == j) continue; float road = r.HoodTime[i * nh + j], best = road; foreach (var (a, ta, sa) in near[i]) foreach (var (b, tb, sb) in near[j]) if (a != b) { float ride = (ta + s.Stops.Wait[a] + s.Stops.Time[a * S + b] + tb) * 0.8f + 60; if (ride >= road) continue; best = Math.Min(best, road < 1e8f ? Mathf.Lerp(road, ride, MathF.Sqrt(sa * sb)) : ride + 300 * (1 - sa * sb)); } r.HoodTime[i * nh + j] = best; }
    }
    /// <summary>What running it costs a month, vehicles and track, and what fares bring in.</summary>
    public static double VehicleCost(TransitKind k) => k switch { TransitKind.Train => 190000, TransitKind.Subway => 135000, TransitKind.Streetcar => 78000, _ => 42000 };
    public (double cost, double fares) TransitMoney()
    {
        double c = 0; foreach (var l in Lines) c += l.Vehicles * VehicleCost(l.Kind); foreach (var e in Rail.Edges.Values) c += e.Length * e.T.UpkeepPerM; foreach (var e in Net.Edges.Values) if (e.Has(RoadOpt.Tram)) c += e.Length * (e.Has(RoadOpt.OneRail) ? 5 : 9); double riders = RailRiders + BusRidersAll * 0.75; return (c * Here.Pay * CostScale * Prices, riders * 2.5 * 30 * Here.Pay * Prices);
    }

    readonly HashSet<RoadEdge> _gated = new(); (int, int) _gatedFor = (-2, -2); // roads with a level crossing: asked for every arm of every junction
    /// <summary>How much of the time the gates of its level crossings leave a road open.</summary>
    float GateShare(RoadEdge e) { if (Rail.Edges.Count == 0) return 1; var all = Crossings; if (_gatedFor != _levelFor) { _gatedFor = _levelFor; _gated.Clear(); foreach (var x in all) _gated.Add(x.Road); } if (!_gated.Contains(e)) return 1; float open = 1; foreach (var x in all) if (x.Road == e) { var l = Lines.FirstOrDefault(l => l.Way.Any(w => x.Has(w.e))); if (l != null && l.Vehicles > 0) open *= Math.Clamp(1 - 2 * 22f / l.Headway, 0.3f, 1); } return open; }
}
