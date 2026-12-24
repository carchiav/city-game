using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

public enum TransitKind : byte { Train, Monorail, Streetcar, Bus }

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
    public int Id; public TransitKind Kind; public string Name = ""; public byte Paint; public readonly List<Stop> Stops = new(); public bool Outside; public float Riders;
    /// <summary>The round trip: road by road, with the distance and time at which each begins, and the stops along it.</summary>
    public readonly List<(RoadEdge e, byte d, float s0, float s1)> Way = new(); public readonly List<float> At = new(); public readonly List<(float at, Stop stop)> Calls = new(); public float Length, Trip; public int Vehicles; public float Headway = 200;
    public float Speed => Kind == TransitKind.Train ? 24 : Kind == TransitKind.Monorail ? 17 : 10; public float Dwell => Kind == TransitKind.Train ? 16 : Kind == TransitKind.Monorail ? 12 : 9;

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
    public int Count; public int[] Id = Array.Empty<int>(), Edge = Array.Empty<int>(); public Vector2[] At = Array.Empty<Vector2>(); public float[] Reach = Array.Empty<float>(), Wait = Array.Empty<float>(), Time = Array.Empty<float>(); public int[] Pred = Array.Empty<int>(); public List<(int to, float t)>[] Links = Array.Empty<List<(int, float)>>(); /// <summary>Share of freight that still goes by road.</summary>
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
    public readonly List<Stop> Stops = new(); public readonly List<TransitLine> Lines = new(); (int, int, int) _stopsFor = (-1, -1, -1); public float RailRiders;
    /// <summary>Changes whenever a station or depot opens, closes, loses its power or is taken away.</summary>
    int StationsNow() { int h = 17; foreach (var b in Buildings.Values) if (b.Civic is { } d && (d.Stop != null || d.Look == Look.TramDepot)) h = h * 31 + b.Id * 4 + (b.State == BuildState.Active ? 2 : 0) + (b.Powered ? 1 : 0); return h; }
    public static TransitKind KindOf(RoadKind k) => k == RoadKind.Rail ? TransitKind.Train : k == RoadKind.Monorail ? TransitKind.Monorail : TransitKind.Streetcar;
    /// <summary>The middle of the track at a station.</summary>
    public static Vector2 TrackPoint(Building b) => b.Center + b.Front * b.Civic.TrackZ;

    /// <summary>Finds stations and streetcar stops, and strings lines through every connected set of tracks.</summary>
    public void UpdateLines()
    {
        var key = (RoadsVersion, RailVersion, StationsNow()); if (key == _stopsFor) return; _stopsFor = key; var old = Stops.ToDictionary(s => s.Id); Stops.Clear(); Lines.Clear();
        foreach (var b in Buildings.Values)
        {
            if (b.Civic?.Stop is not { } kind || b.State != BuildState.Active || !b.Powered) continue; var p = TrackPoint(b); var t = Rail.Nearest(p, 7, out float s, e => e.T.Kind == kind); if (t == null) continue;
            Stops.Add(new Stop { Id = b.Id * 4, Kind = KindOf(kind), P = b.Center, Track = t, S = s, Road = b.Edge, B = b, Name = b.Name ?? "Station" });
        }
        // Streetcars stop about every 230 m along their rails, wherever a depot is joined to them.
        var tram = Net.Edges.Values.Where(e => e.Has(RoadOpt.Tram)).OrderBy(e => e.Id).ToList(); if (tram.Count > 0)
        {
            var live = new HashSet<RoadEdge>(); var open = new Stack<RoadEdge>(); foreach (var b in Buildings.Values) if (b.Look == Look.TramDepot && b.State == BuildState.Active && b.Powered && b.Edge != null) { if (b.Edge.Has(RoadOpt.Tram)) open.Push(b.Edge); foreach (var n in new[] { b.Edge.A, b.Edge.B }) foreach (var e in n.Edges) if (e.Has(RoadOpt.Tram)) open.Push(e); }
            while (open.Count > 0) { var e = open.Pop(); if (!live.Add(e)) continue; foreach (var n in new[] { e.A, e.B }) foreach (var x in n.Edges) if (x.Has(RoadOpt.Tram) && !live.Contains(x)) open.Push(x); }
            var at = new List<Vector2>(); foreach (var e in tram) { if (!live.Contains(e) || e.Length < 34) continue; var p = e.C.At(e.Length / 2); if (at.Any(q => q.DistanceSquaredTo(p) < 210 * 210)) continue; at.Add(p); Stops.Add(new Stop { Id = e.Id * 4 + 1, Kind = TransitKind.Streetcar, P = p, Track = e, S = e.Length / 2, Road = e, Name = e.Name }); }
        }
        foreach (var s in Stops) if (old.TryGetValue(s.Id, out var o)) { s.On = o.On; s.Off = o.Off; }
        foreach (var s in Stops) FindNext(s);
        var seen = new HashSet<Stop>(); foreach (var s in Stops.OrderBy(x => x.Next.Count).ThenBy(x => x.Id))
        {
            if (!seen.Add(s)) continue; var l = new TransitLine { Id = Lines.Count, Kind = s.Kind }; var st = new Stack<Stop>(); st.Push(s); while (st.Count > 0) { var x = st.Pop(); x.Line = l.Id; l.Stops.Add(x); foreach (var (to, _, _) in x.Next) if (seen.Add(to)) st.Push(to); }
            l.Paint = (byte)((l.Stops.Min(x => x.Id) / 4 + (int)l.Kind * 3) % 8); l.Name = l.Kind == TransitKind.Streetcar ? $"Streetcar {l.Id + 1}" : l.Stops[0].Track.Name; Lines.Add(l); Tour(l, s);
        }
        foreach (var l in Lines.Where(l => l.Kind == TransitKind.Train)) l.Outside = ReachesOut(l.Stops[0]);
    }

    IEnumerable<RoadEdge> TracksAt(RoadNode n, TransitKind k) => k == TransitKind.Streetcar ? n.Edges.Where(e => e.Has(RoadOpt.Tram)) : n.Edges.Where(e => KindOf(e.T.Kind) == k);
    static float RideTime(RoadEdge e, byte d, float len, TransitKind k) => k == TransitKind.Train ? len / 21 : k == TransitKind.Monorail ? len / 15 : e.Has(RoadOpt.BusLane) ? len / 9.5f : Math.Max(len / 9.5f, e.Time[d] * len / Math.Max(1, e.Length) * 1.1f);

    /// <summary>The nearest stops along the track each way, and the way there.</summary>
    void FindNext(Stop s)
    {
        s.Next.Clear(); var on = new Dictionary<RoadEdge, List<Stop>>(); foreach (var x in Stops) if (x.Kind == s.Kind) { if (!on.TryGetValue(x.Track, out var l)) on[x.Track] = l = new(); l.Add(x); }
        var q = new PriorityQueue<(RoadNode n, RoadEdge via, byte d), float>(); var from = new Dictionary<(RoadNode, RoadEdge), (RoadNode n, RoadEdge via)>(); var done = new HashSet<(RoadNode, RoadEdge)>(); float extra = s.Kind == TransitKind.Train ? 34 : s.Kind == TransitKind.Monorail ? 26 : 16;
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
        UpdateLines(); int S = Stops.Count; var m = new TransitMap { Count = S, Id = Stops.Select(x => x.Id).ToArray(), At = Stops.Select(x => x.P).ToArray(), Edge = Stops.Select(x => x.Road != null && index.TryGetValue(x.Road.Id, out int i) ? i : -1).ToArray(), Lorries = Lines.Any(l => l.Outside) ? 0.72f : 1 }; float fund = Math.Max(0.3f, Funding["Transit"]);
        foreach (var l in Lines) { l.Headway = (l.Kind == TransitKind.Train ? 260 : l.Kind == TransitKind.Monorail ? 150 : 130) / fund; int room = Math.Max(1, (int)(l.Length / (l.Kind == TransitKind.Train ? 320 : l.Kind == TransitKind.Monorail ? 160 : 110))); l.Vehicles = l.Calls.Count == 0 ? 0 : Math.Clamp((int)MathF.Ceiling(l.Trip / l.Headway), 1, Math.Min(40, room)); if (l.Vehicles > 0) l.Headway = l.Trip / l.Vehicles; }
        m.Wait = Stops.Select(x => Math.Min(420, Lines[x.Line].Headway * 0.5f)).ToArray(); m.Reach = Stops.Select(x => x.Kind == TransitKind.Train ? 1100f : x.Kind == TransitKind.Monorail ? 850 : 560).ToArray(); var at = new Dictionary<Stop, int>(); for (int i = 0; i < S; i++) at[Stops[i]] = i;
        m.Links = Stops.Select(x => x.Next.Select(z => (at[z.to], z.time)).ToList()).ToArray(); for (int i = 0; i < S; i++) for (int j = 0; j < S; j++) if (i != j && Stops[i].Line != Stops[j].Line) { float d = Stops[i].P.DistanceTo(Stops[j].P); if (d < 260) m.Links[i].Add((j, d / 1.2f + m.Wait[j] + 40)); } return m;
    }

    /// <summary>Counts who gets on and off where.</summary>
    static void CountRiders(Snap s, TrafficResult r) { int S = s.Stops.Count; r.StopOn = new float[S]; r.StopOff = new float[S]; for (int a = 0; a < S; a++) for (int b = 0; b < S; b++) { float f = r.RailOD[a * S + b]; if (f <= 0) continue; r.StopOn[a] += f * 0.5f; r.StopOff[b] += f * 0.5f; r.StopOn[b] += f * 0.5f; r.StopOff[a] += f * 0.5f; } }
    void LoadStops(TrafficResult r)
    {
        RailRiders = 0; var on = new Dictionary<int, int>(); for (int i = 0; i < r.StopId.Length; i++) on[r.StopId[i]] = i; foreach (var l in Lines) l.Riders = 0; foreach (var x in Stops) { bool k = on.TryGetValue(x.Id, out int i) && r.StopOn != null; x.On = k ? r.StopOn[i] : 0; x.Off = k ? r.StopOff[i] : 0; RailRiders += x.On; if (x.Line >= 0 && x.Line < Lines.Count) Lines[x.Line].Riders += x.On; }
    }

    /// <summary>Neighborhoods joined by rail are closer than the road makes them, for the job market as well.</summary>
    static void RideBetweenHoods(Snap s, TrafficResult r, int nh)
    {
        int S = s.Stops.Count; var near = new List<(int j, float t)>[nh]; for (int i = 0; i < nh; i++) { near[i] = new(); for (int j = 0; j < S; j++) { float d = s.Stops.At[j].DistanceTo(s.HoodPos[i]) * 1.2f; if (d < 900) near[i].Add((j, d / 1.35f)); } near[i].Sort((a, b) => a.t.CompareTo(b.t)); if (near[i].Count > 3) near[i].RemoveRange(3, near[i].Count - 3); }
        for (int i = 0; i < nh; i++) for (int j = 0; j < nh; j++) { if (i == j) continue; float best = r.HoodTime[i * nh + j]; foreach (var (a, ta) in near[i]) foreach (var (b, tb) in near[j]) if (a != b) best = Math.Min(best, (ta + s.Stops.Wait[a] + s.Stops.Time[a * S + b] + tb) * 0.8f + 60); r.HoodTime[i * nh + j] = best; }
    }

    /// <summary>What running it costs a month, vehicles and track, and what fares bring in.</summary>
    public (double cost, double fares) TransitMoney()
    {
        double c = 0; foreach (var l in Lines) c += l.Vehicles * (l.Kind == TransitKind.Train ? 190000 : l.Kind == TransitKind.Monorail ? 105000 : 78000); foreach (var e in Rail.Edges.Values) c += e.Length * e.T.UpkeepPerM; foreach (var e in Net.Edges.Values) if (e.Has(RoadOpt.Tram)) c += e.Length * 9; double riders = RailRiders; return (c * Here.Pay * CostScale * Prices, riders * 2.5 * 30 * Here.Pay * Prices);
    }

    /// <summary>How much of the time the gates of its level crossings leave a road open.</summary>
    float GateShare(RoadEdge e) { if (Rail.Edges.Count == 0) return 1; float open = 1; foreach (var x in Crossings) if (x.Road == e) { var l = Lines.FirstOrDefault(l => l.Way.Any(w => w.e == x.Track)); if (l != null && l.Vehicles > 0) open *= Math.Clamp(1 - 2 * 22f / l.Headway, 0.3f, 1); } return open; }
}
