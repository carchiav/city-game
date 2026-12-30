using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>What a line would do as it is being drawn: people a day, vehicles, and money a month after fares (minus: it earns).</summary>
public sealed record LineGuess(float Riders, int Vehicles, double Month, float Seconds);

/// <summary>
/// A quick answer to "who would ride this?" without counting the traffic. It takes the trips of the last count and lets each of them choose again between walking, driving and riding, by the same
/// equation as the count itself (Pick in Traffic.cs), with the new line among the lines there are. Where people go stays as it is.
/// </summary>
public sealed partial class City
{
    /// <summary>The trips of the last count, as far as the choice needs them. At most 30,000: more would not change the answer.</summary>
    sealed class Goers { public TrafficResult Of; public int N; public Vector2[] Home, Goal; public float[] W, Own, Time, Dist, Foot, Look; public byte[] Rich; public bool[] Pays, Work; }
    Goers _goers; const int MostGoers = 30000;
    Goers GoersNow()
    {
        if (_goers?.Of == Traffic) return _goers; var l = Traffic.Trips; int step = Math.Max(1, (int)Math.Ceiling(l.Count / (double)MostGoers)), n = 0, most = l.Count / step + 1; var g = new Goers { Of = Traffic, Home = new Vector2[most], Goal = new Vector2[most], W = new float[most], Own = new float[most], Time = new float[most], Dist = new float[most], Foot = new float[most], Look = new float[most], Rich = new byte[most], Pays = new bool[most], Work = new bool[most] };
        double sec = 0, met = 0; for (int i = 0; i < l.Count; i += step) if (l[i] is { Mode: Mode.Car, Meters: > 200, Seconds: < 7200 } t) { sec += t.Seconds; met += t.Meters; } float pace = met > 0 ? (float)(sec / met) : 0.11f; var own = new Dictionary<int, float>();
        for (int i = 0; i < l.Count; i += step)
        {
            var t = l[i]; if (t.Mode == Mode.Truck || t.Purpose == Purpose.Freight || t.Through || !Buildings.TryGetValue(t.Back ? t.To : t.From, out var h) || !Buildings.TryGetValue(t.Back ? t.From : t.To, out var d) || !h.IsHome) continue; bool walks = t.Mode == Mode.Walk && !t.Ride, drives = t.Mode == Mode.Car && t.Seconds < 7200;
            if (!own.TryGetValue(h.Id, out float free)) own[h.Id] = free = CarFree(h.Homes * h.Occupancy * CarsPerHome(h), h.Count * WorkShare); g.Home[n] = h.Center; g.Goal[n] = d.Center; g.W[n] = t.Weight * step; g.Own[n] = t.Purpose == Purpose.School ? 0.4f : free; g.Dist[n] = t.Meters; g.Foot[n] = t.Meters; g.Time[n] = drives ? t.Seconds : Math.Min(t.Meters * pace + 20, 7200); g.Look[n] = d.Edge?.ParkSearch ?? 0; g.Rich[n] = t.Purpose == Purpose.Work ? Math.Max((byte)1, t.Wealth) : t.Purpose == Purpose.School ? (byte)1 : (byte)2; g.Pays[n] = t.Purpose != Purpose.School; g.Work[n] = t.Purpose == Purpose.Work; n++;
        }
        // Where jobs are short the trips still stand for everybody who looks for one. Only those who found one go there.
        double go = 0, real = 0; for (int i = 0; i < n; i++) if (g.Work[i]) go += g.W[i]; if (Traffic.FlowWork is { } fw) foreach (float f in fw) real += f * 0.5; if (go > 0 && real > 0) { float m = (float)Math.Clamp(real / go, 0.1, 1.2); for (int i = 0; i < n; i++) if (g.Work[i]) g.W[i] *= m; } g.N = n; return _goers = g;
    }

    static float Pause(TransitKind k) => k switch { TransitKind.Train => 34, TransitKind.Subway => 28, TransitKind.Streetcar => 16, _ => 14 };
    static float Every(TransitKind k) => k switch { TransitKind.Train => 260, TransitKind.Subway => 150, TransitKind.Streetcar => 150, _ => 300 };
    /// <summary>
    /// What the line would carry with this stop in it, or as it stands when there is none (x null). The answer comes from another thread. Null while there is nothing to say: fewer than two stops, or no traffic counted yet.
    /// </summary>
    public Task<LineGuess> Guess(TransitKind k, MyLine l, LineStep first, int at, bool swap, LineStep x)
    {
        if (!Counted || Traffic.Trips.Count == 0) return null; var stops = l != null ? l.Stops.Where(s => !s.Lost || Buildings.GetValueOrDefault(s.B)?.State == BuildState.Construction).Select(s => s.P).ToList() : first != null ? new List<Vector2> { first.Stop.P } : new(); var legs = new List<(float t, float m)>(); bool loop = l?.Loop == true && stops.Count > 2;
        (float t, float m) Known(int i, int j)
        {
            if (l?.Runs is { } r) { var a = r.Stops.MinBy(s => s.P.DistanceSquaredTo(stops[i])); var b = r.Stops.MinBy(s => s.P.DistanceSquaredTo(stops[j])); foreach (var (to, t, _) in a.Next) if (to == b) for (int c = 0; c < r.Calls.Count; c++) if (r.Calls[c].stop == a && r.Calls[(c + 1) % r.Calls.Count].stop == b) return (t, (c + 1 < r.Calls.Count ? r.Calls[c + 1].at : r.Length) - r.Calls[c].at); }
            float m = stops[i].DistanceTo(stops[j]) * 1.3f; return (m / (OnStreet(k) ? 7 : 16) + Pause(k), m);
        }
        for (int i = 0; i + 1 < stops.Count; i++) legs.Add(Known(i, i + 1)); if (loop) legs.Add(Known(stops.Count - 1, 0));
        if (x != null)
        {
            if (!x.Ok || x.Legs.Count == 0) return null; at = Math.Clamp(at, 0, stops.Count); var before = (x.Legs[0].t + Pause(k), x.Legs[0].m); var after = (x.Legs[^1].t + Pause(k), x.Legs[^1].m); int n = stops.Count;
            if (swap) { if (at >= n) return null; stops[at] = x.Stop.P; int prev = at > 0 ? at - 1 : loop ? n - 1 : -1; if (prev >= 0) legs[prev] = before; if (at < legs.Count) legs[at] = after; } else { stops.Insert(at, x.Stop.P); if (at == 0 && !loop) legs.Insert(0, after); else if (at >= n && !loop) legs.Add(before); else { int prev = at > 0 ? at - 1 : legs.Count - 1; legs[prev] = before; legs.Insert(Math.Min(prev + 1, legs.Count), after); } }
        }
        if (stops.Count < 2) return null; int N = stops.Count; var g = GoersNow(); var run = new TransitLine { Kind = k }; float trip = (loop ? 1 : 2) * legs.Sum(q => run.Dwell + q.m / run.Speed + run.Speed / 0.9f); /* as in Timetable */ int set = l?.Vehicles ?? 0, room = OnStreet(k) ? Math.Max(0, Garage(k) - Lines.Where(z => z.Kind == k && z.Mine != l).Sum(z => z.Vehicles)) : 40; if (room == 0 || x?.Depot != null) room = 40; float want = Every(k) / Math.Max(0.3f, Funding["Transit"]);
        // The lines that can be changed to, and those that already go the same way.
        var near = Lines.Where(z => z.Vehicles > 0 && (l == null || z.Mine != l) && z.Stops.Any(s => stops.Any(p => p.DistanceSquaredTo(s.P) < 420 * 420))).Take(24).ToList(); var pos = new List<Vector2>(stops); var reach = Enumerable.Repeat(ReachOf(k), N).ToList(); var wait = Enumerable.Repeat(0f, N).ToList(); var line = Enumerable.Repeat(-1, N).ToList(); var around = stops.Select(p => 0f).ToList(); if (OnStreet(k)) for (int i = 0; i < N; i++) around[i] = Berth(k, stops[i], 16, true) is { } q ? WayAcross(q.e, q.s) * 0.25f : 0;
        var links = Enumerable.Range(0, N).Select(_ => new List<(int, float)>()).ToList(); for (int i = 0; i < legs.Count; i++) { int j = (i + 1) % N; links[i].Add((j, legs[i].t)); if (!loop) links[j].Add((i, legs[i].t)); }
        var no = new Dictionary<Stop, int>(); foreach (var z in near) foreach (var s in z.Stops) { if (pos.Count >= 420) break; no[s] = pos.Count; pos.Add(s.P); reach.Add(ReachOf(z.Kind)); wait.Add(Math.Min(420, z.Headway * 0.5f) + (z.Kind == TransitKind.Bus ? 80 : 0) + LeftBehind(s)); line.Add(z.Id); around.Add(s.Road == null || s.B != null ? 0 : WayAcross(s.Road, s.Road.C.Closest(s.P, out _)) * 0.25f); links.Add(new()); } foreach (var (s, i) in no) foreach (var (to, t, _) in s.Next) if (no.TryGetValue(to, out int j)) links[i].Add((j, t * Squeezed(s)));
        double each = VehicleCost(k) * Here.Pay * CostScale * Prices * Funding["Transit"], fare = 2.5 * 30 * Here.Pay * Prices * (k == TransitKind.Bus ? 0.75 : 1), more = x == null ? 0 : x.Monthly; if (x != null) more += (x.Tracks.Sum(t => t.Length * t.Type.UpkeepPerM) + x.Rails.Sum(e => e.Length * 9)) * Here.Pay * CostScale * Prices * Funding["Transit"];
        return Task.Run(() =>
        {
            int usual = Math.Max(1, (int)MathF.Ceiling(trip / want)), cars = Math.Min(room, set > 0 ? set : usual); float riders = Would(cars, out float full); if (set == 0 && full > 0.7f) { int need = Math.Min(Math.Min(40, room), (int)MathF.Ceiling(full * cars / 0.7f)); if (need > cars) { cars = need; riders = Would(cars, out _); } } return new LineGuess(riders, cars, cars * each + more - riders * fare, trip);
        });

        float Would(int cars, out float full)
        {
            int S = pos.Count; float every = trip / cars; for (int i = 0; i < N; i++) wait[i] = Math.Min(420, every * 0.5f) + (k == TransitKind.Bus ? 80 : 0);
            var time = new float[S * S]; Parallel.For(0, S, new ParallelOptions { MaxDegreeOfParallelism = 4 }, a =>
            {
                int o = a * S; for (int j = 0; j < S; j++) time[o + j] = 1e9f; time[o + a] = 0; var q = new PriorityQueue<int, float>(); q.Enqueue(a, 0);
                while (q.TryDequeue(out int u, out float t)) { if (t > time[o + u]) continue; foreach (var (v, d) in links[u]) Go(v, t + d); for (int v = 0; v < S; v++) if (line[v] != line[u] && pos[u].DistanceSquaredTo(pos[v]) < 260 * 260) Go(v, t + pos[u].DistanceTo(pos[v]) / 1.2f + wait[v] + 40); void Go(int v, float d) { if (d < time[o + v]) { time[o + v] = d; q.Enqueue(v, d); } } }
            });
            const int Parts = 4; var sums = new double[Parts]; var past = new float[Parts][]; Parallel.For(0, Parts, part =>
            {
                var on = new (int j, float d)[8]; var off = new (int j, float d)[8]; double sum = 0; var over = past[part] = new float[N + 1]; for (int i = part; i < g.N; i += Parts)
                {
                    if (g.Dist[i] <= 300) continue; int a = Close(g.Home[i], on); if (a == 0) continue; int b = Close(g.Goal[i], off); if (b == 0) continue; float ride = 1e9f; int from = -1, to = -1;
                    for (int u = 0; u < a; u++) for (int v = 0; v < b; v++) { if (on[u].j == off[v].j) continue; float t = on[u].d / OnFoot + wait[on[u].j] + time[on[u].j * S + off[v].j] + off[v].d / OnFoot; if (t < ride) { ride = t; from = on[u].j; to = off[v].j; } }
                    if (ride >= 4000 || from >= N && to >= N) continue; float f = Rides(i, ride, g.Own[i], false) + (g.Own[i] < 0.999f ? Rides(i, ride, 1 - g.Own[i], true) : 0); sum += f * ((from < N ? 0.5f : 0) + (to < N ? 0.5f : 0)); int lo = from < N ? from : to, hi = to < N ? to : from; if (lo == hi) hi = N - 1; for (int s = Math.Min(lo, hi); s < Math.Max(lo, hi); s++) over[s] += f;
                }
                sums[part] = sum;
            });
            float most = 0; for (int s = 0; s < N; s++) most = Math.Max(most, past.Sum(p => p[s])); full = most * PeakShare / Math.Max(1, 3600 / Math.Max(20, every) * Holds(k) / Junctions.Real); return (float)sums.Sum();

            // The nearest stop of each line within a walk.
            int Close(Vector2 p, (int j, float d)[] l)
            {
                int n = 0; for (int j = 0; j < S; j++) { var v = pos[j] - p; float r = (reach[j] - around[j]) / Winding; if (v.X > r || v.X < -r || v.Y > r || v.Y < -r) continue; float d = v.Length() * Winding + around[j]; if (d >= reach[j]) continue; int same = -1; for (int q = 0; q < n; q++) if (line[l[q].j] == line[j]) same = q; if (same >= 0) { if (d < l[same].d) l[same] = (j, d); } else if (n < l.Length) l[n++] = (j, d); } return n;
            }
            // Pick in Traffic.cs, for one trip.
            float Rides(int i, float ride, float f, bool none)
            {
                int rich = g.Rich[i]; float foot = g.Foot[i], walk = foot < 2600 ? 0.94f * MathF.Exp(-MathF.Pow(foot / ((rich == 1 ? 780f : rich == 2 ? 620f : 460f) * (none ? 1.6f : 1)), 1.7f)) : 0, drive = g.Time[i] + 45 + (none ? 900 + (g.Pays[i] ? Fare(g.Time[i], rich) : 0) : g.Look[i]), u = MathF.Exp(Math.Min(20, (drive - ride) / 600f) + (rich == 1 ? 0.45f : rich == 2 ? -0.10f : -0.85f)); return g.W[i] * f * (1 - walk) * u / (1 + u);
            }
        }
    }
}
