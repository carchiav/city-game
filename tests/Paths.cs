using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Whether traffic from one neighborhood to another uses several roads as they fill up. --part town: homes and jobs with three roads of different length between them, more and more people; the shortest fills first, the others follow, and in the end no used way is much slower than another. --part city --city file: the pairs of neighborhoods with the most cars, how many share the busiest road on the way, how much longer the way around it takes, and how much time drivers would save on the quickest way at the traffic of the moment.</summary>
public partial class Paths : Node3D
{
    int _bad; void Check(bool ok, string what, string more = "") { GD.Print((ok ? "ok   " : "BAD  ") + what + "   " + more); if (!ok) _bad++; }
    static Vector2 P(float x, float y) => new(W.Size / 2 + x, W.Size / 2 + y);
    /// <summary>The quickest way from road to road with the traffic of the moment, without the roads in "not".</summary>
    static (float t, List<int> way) Quick(City c, RoadEdge a, int da, RoadEdge b, HashSet<int> not, int rush = -1)
    {
        var best = new Dictionary<int, float>(); var prev = new Dictionary<int, int>(); var q = new PriorityQueue<(RoadEdge e, int d), float>(); int k0 = a.Id * 2 + da; best[k0] = 0; q.Enqueue((a, da), 0); var done = new HashSet<int>();
        while (q.TryDequeue(out var u, out float t))
        {
            int k = u.e.Id * 2 + u.d; if (!done.Add(k)) continue; if (u.e == b) { var l = new List<int>(); for (int z = k; ; z = prev[z]) { l.Add(z / 2); if (z == k0) break; } l.Reverse(); return (t, l); }
            var n = u.d == 0 ? u.e.B : u.e.A; int i = Array.FindIndex(n.Legs, l => l.E == u.e && l.AtStart == (u.d == 1)); if (i < 0) continue;
            for (int j = 0; j < n.Legs.Length; j++) { var l = n.Legs[j]; if (l.E == u.e || l.E.T.IsPath || !l.CanLeave || !n.May(i, j) || not != null && not.Contains(l.E.Id)) continue; int d = l.AtStart ? 0 : 1, kk = l.E.Id * 2 + d; float s = t + At(l.E, d, rush) * (l.E == b ? 0.5f : 1); if (best.TryGetValue(kk, out float o) && o <= s) continue; best[kk] = s; prev[kk] = k; q.Enqueue((l.E, d), s); }
        }
        return (1e9f, null);
    }
    /// <summary>Seconds along a road: 0 in the morning rush, 1 in the evening rush, -1 the average of both, which the panels show. Whoever sets out goes by the morning, whoever drives home by the evening.</summary>
    static float At(RoadEdge e, int d, int rush) => rush < 0 || !_at.TryGetValue(e.Id, out int i) ? e.Time[d] : _rush[i * 4 + rush * 2 + d]; static float[] _rush; static readonly Dictionary<int, int> _at = new(); static void Clocks(City c) { _at.Clear(); for (int i = 0; i < c.Traffic.EdgeId.Length; i++) _at[c.Traffic.EdgeId[i]] = i; _rush = c.Traffic.Rush; }
    /// <summary>--part times: a thousand drivers all over the city, each against the quickest way in the morning, in the evening and on average, by what they drive for.</summary>
    void Times()
    {
        var c = SaveGame.Load(ShotRig.Arg("city")); c.CivicSize = BuildingFactory.CivicSize; for (int i = 0; i < 7; i++) c.TrafficNow(); Clocks(c); var r = new Random(5); var l = c.Traffic.Trips.Where(t => t.Mode == Mode.Car && t.From != 0 && t.To != 0 && t.Edges.Length > 5).OrderBy(_ => r.Next()).Take(int.Parse(ShotRig.Arg("n", "1000"))).ToList();
        foreach (var g in l.GroupBy(t => (work: t.Purpose == Purpose.Work, t.Back)).OrderBy(g => g.Key.work ? 0 : 1))
        {
            var took = new float[3]; var best = new float[3]; foreach (var t in g) for (int h = -1; h < 2; h++) { var (z, way) = Quick(c, c.Net.Edges[t.Edges[0]], t.Dirs[0], c.Net.Edges[t.Edges[^1]], null, h); if (way == null) continue; took[h + 1] += Took(c, t, h) * t.Weight; best[h + 1] += z * t.Weight; }
            float Late(int h) => took[h + 1] / Math.Max(1, best[h + 1]) - 1; GD.Print($"--   {(g.Key.work ? "work" : "shops, school and parks")}, {(g.Key.Back ? "driving home" : "setting out")}: {g.Count()} drivers; slower than the quickest way in the morning {Late(0):P1}, in the evening {Late(1):P1}, by the average {Late(-1):P1}"); float own = Late(g.Key.Back ? 1 : 0); Check(own < 0.06f, $"{(g.Key.work ? "work" : "other")}, {(g.Key.Back ? "home by the evening" : "out by the morning")}: hardly slower than the quickest", $"{own:P1}");
        }
    }
    /// <summary>--part swing --edge id: one road over 14 counts of the routes: cars, what its junction lets through and how long it takes in the morning; and how many roads all over the city jump to and fro.</summary>
    void Swing()
    {
        var c = SaveGame.Load(ShotRig.Arg("city")); c.CivicSize = BuildingFactory.CivicSize; int id = int.Parse(ShotRig.Arg("edge", "0")); float[] was = null, was2 = null; int[] ids = null; int runs = int.Parse(ShotRig.Arg("runs", "14"));
        for (int run = 0; run < runs; run++)
        {
            c.TrafficNow(); Clocks(c); var now = (float[])_rush.Clone(); if (id > 0 && c.Net.Edges.TryGetValue(id, out var e)) { string Way(int d) { var n = d == 0 ? e.B : e.A; int leg = Array.FindIndex(n.Legs, l => l.E == e && l.AtStart == (d == 1)); int k = n.Legs.Length; var turns = Enumerable.Range(0, k).Select(j => n.Turn.Length == k * k ? n.Turn[leg * k + j] : 0); return $"way {d}: {e.Cars[d]:0} cars, morning {now[_at[id] * 4 + d]:0} s for {Junctions.Flow(e, d, 8.5f):0} an hour of {c.Traffic.Lets[_at[id] * 2 + d]:0} let through, turning {string.Join("/", turns.Select(t => $"{t:0}"))}"; } GD.Print($"--   {run}: {Way(0)}; {Way(1)}"); }
            if (was2 != null && ids.Length == c.Traffic.EdgeId.Length) { int swing = 0, far = 0; for (int i = 0; i < now.Length; i++) { float a = now[i] - was[i], b = was[i] - was2[i]; if (MathF.Abs(a) > 30) far++; if (a * b < 0 && MathF.Abs(a) > 30 && MathF.Abs(b) > 30) swing++; } GD.Print($"--      {far} of {now.Length} times changed by more than 30 s, {swing} of them back to where they came from"); } was2 = was; was = now; ids = c.Traffic.EdgeId;
        }
    }
    static float Took(City c, Trip t, int rush = -1) { float s = 0; for (int i = 1; i < t.Edges.Length; i++) s += At(c.Net.Edges[t.Edges[i]], t.Dirs[i], rush) * (i == t.Edges.Length - 1 ? 0.5f : 1); return s; }

    void Town()
    {
        float first = 0; foreach (int many in new[] { 6, 30, 60, 110, -110 })
        {
            int homes = Math.Abs(many); bool late = many < 0; // late: the middle way comes when the traffic has settled on the other two
            var c = Checks.Flat(); var road = RoadKind.Road; var A = P(-750, 0); var B = P(750, 0);
            SimTest.Road(c, RoadKind.Avenue, P(-1500, 0), A); SimTest.Road(c, RoadKind.Avenue, B, P(1500, 0)); var via = new[] { new[] { A, B }, new[] { A, P(-600, 250), P(600, 250), B }, new[] { A, P(-600, -450), P(600, -450), B } }; foreach (var v in via) if (!late || v != via[1]) for (int i = 0; i + 1 < v.Length; i++) SimTest.Road(c, road, v[i], v[i + 1]);
            foreach (int s in new[] { -1, 1 }) foreach (float x in new[] { 900f, 1050, 1200, 1350 }) SimTest.Road(c, RoadKind.Street, P(s * x, -260), P(s * x, 260));
            int n = 0; foreach (var e in c.Net.Edges.Values.Where(e => e.T.Kind == RoadKind.Street && e.Length > 150).ToList()) foreach (int side in new[] { -1, 1 }) foreach (float at in new[] { 0.35f, 0.7f })
            {
                float q = e.Length * at; var o = e.C.Right(q) * side; bool home = e.C.At(q).X < W.Size / 2; var b = c.PlaceFree(home ? Look.WalkUp : Look.OfficeMid, 3, 2, n++ * 7, e.C.At(q) + o * (e.T.Half + 16.05f), MathF.Atan2(-o.Y, -o.X), 4, 4, false); if (b == null) { GD.Print("no room for a building"); continue; }
                b.Zone = home ? Zone.ResHigh : Zone.ComHigh; b.Capacity = homes * 3; if (home) b.Homes = homes; b.Occupancy = 1; b.State = BuildState.Active;
            }
            c.FinishAll(); c.ThroughShare = 0; for (int i = 0; i < 16; i++) c.TrafficNow();
            RoadEdge Mid(int v) { var p = v == 0 ? P(0, 0) : v == 1 ? P(0, 250) : P(0, -450); return c.Net.Edges.Values.OrderBy(e => { e.C.Closest(p, out float d); return d; }).First(); }
            if (late)
            {
                float Third() => Mid(1).TotalCars; for (int i = 0; i + 1 < via[1].Length; i++) SimTest.Road(c, road, via[1][i], via[1][i + 1]); var l = new List<float>(); for (int i = 0; i < 18; i++) { c.TrafficNow(); l.Add(Third()); } float end = l.Skip(14).Average(); GD.Print($"     cars on a new way, count by count: {string.Join(" ", l.Select(v => $"{v:0}"))}"); Check(end > 300 && l[3] > end * 0.6f, "a new way fills up within a few counts", $"{l[0] / end:P0}, {l[1] / end:P0}, {l[3] / end:P0} of what it carries in the end"); continue;
            }
            var cars = Enumerable.Range(0, 3).Select(v => Mid(v).TotalCars).ToArray(); float all = Math.Max(0.01f, cars.Sum()); float[] Time(int d) => via.Select(v => { float t = 0; for (int i = 0; i + 1 < v.Length; i++) { var m = (v[i] + v[i + 1]) / 2; var e = c.Net.Edges.Values.OrderBy(x => { x.C.Closest(m, out float dd); return dd; }).First(); bool on = e.C.At(0).X < e.C.At(e.Length).X; t += e.Time[(d == 0) == on ? 0 : 1]; } return t; }).ToArray(); var go = Time(0); var back = Time(1);
            var used = Enumerable.Range(0, 3).Where(v => cars[v] > all * 0.05f).ToList(); float Gap(float[] t) => used.Max(v => t[v]) / Math.Max(1, t.Min()); GD.Print($"     {n} buildings with {homes} homes: {all:0} cars a day; short {cars[0] / all:P0}, middle {cars[1] / all:P0}, long {cars[2] / all:P0}; seconds out {go[0]:0} {go[1]:0} {go[2]:0}, back {back[0]:0} {back[1]:0} {back[2]:0}");
            if (homes == 6) { first = cars[0] / all; Check(all > 100 && first > 0.6f, "with little traffic most take the short way", $"{first:P0}"); } if (homes == 110) { Check(cars[0] / all < first - 0.15f && used.Count > 1, "with much traffic they spread out", $"{cars[0] / all:P0} on the short way, {used.Count} ways used"); Check(Gap(go) < 1.3f && Gap(back) < 1.3f, "no way that is used is much slower than the quickest", $"{Gap(go):0.00} and {Gap(back):0.00} times"); }
            c.TrafficNow(); float now = Mid(0).TotalCars; Check(MathF.Abs(now - cars[0]) < all * 0.06f + 3, "they settle, nobody jumps to and fro", $"{cars[0]:0} then {now:0}");

        }
    }

    void Whole()
    {
        var c = SaveGame.Load(ShotRig.Arg("city")); c.CivicSize = BuildingFactory.CivicSize; for (int i = 0; i < 6; i++) c.TrafficNow(); Clocks(c); int show = int.Parse(ShotRig.Arg("show", "14")); var by = new Dictionary<(int, int), List<Trip>>();
        foreach (var t in c.Traffic.Trips) { if (t.Mode != Mode.Car || t.From == 0 || t.To == 0 || t.Edges.Length < 3 || !c.Net.Edges.TryGetValue(t.Edges[0], out var a) || !c.Net.Edges.TryGetValue(t.Edges[^1], out var b) || a.Hood == null || b.Hood == null || a.Hood == b.Hood) continue; var k = (a.Hood.Id, b.Hood.Id); if (!by.TryGetValue(k, out var l)) by[k] = l = new(); l.Add(t); }
        float lateAll = 0, timeAll = 0; int pairs = 0, piled = 0; var topShares = new List<float>(); foreach (var (k, l) in by.Where(q => q.Value.Count >= 12).OrderByDescending(q => q.Value.Sum(t => t.Weight)).Take(show))
        {
            var ha = c.HoodById(k.Item1); var hb = c.HoodById(k.Item2); float all = l.Sum(t => t.Weight); var on = new Dictionary<int, float>(); foreach (var t in l) foreach (int id in t.Edges.Distinct()) { var h = c.Net.Edges[id].Hood; if (h != ha && h != hb || c.Net.Edges[id].T.Fast) on[id] = on.GetValueOrDefault(id) + t.Weight; }
            var ways = l.GroupBy(t => string.Join(",", t.Edges.Where(on.ContainsKey))).Count(); int top = on.Count > 0 ? on.OrderByDescending(q => q.Value).First().Key : 0; float share = top > 0 ? on[top] / all : 0, took = 0, quick = 0, around = 0, straight = 0; int m = 0;
            foreach (var t in l.Take(30)) { var a = c.Net.Edges[t.Edges[0]]; var b = c.Net.Edges[t.Edges[^1]]; int h = t.Back ? 1 : 0; /* by the rush hour they drive in, as they do themselves */ float u = Took(c, t, h); var (z, way) = Quick(c, a, t.Dirs[0], b, null, h); if (way == null || z < 1) continue; took += u; quick += z; m++; if (top > 0 && t.Edges.Contains(top)) { var (r, w2) = Quick(c, a, t.Dirs[0], b, new() { top }, h); if (w2 != null) { around += r; straight += u; } } }
            float late = quick > 0 ? took / quick - 1 : 0, more = straight > 0 ? around / straight : 9; lateAll += took - quick; timeAll += quick; pairs++; topShares.Add(share); bool pile = share > 0.8f && more < 0.97f; if (pile) piled++; var te = top > 0 ? c.Net.Edges[top] : null;
            GD.Print($"     {ha.Name} to {hb.Name}: {all:0} cars a day in {l.Count} samples, {ways} ways; busiest road between them {(te == null ? "none, they touch" : $"{te.Name} ({te.T.Kind}) with {share:P0}, {te.Time[0] / te.FreeTime:0.0} and {te.Time[1] / te.FreeTime:0.0} times its empty time; around it {(more > 8 ? "no other way" : $"{more:0.00} times as long")}")}; {late:P0} slower than the quickest way{(pile ? "  PILES UP" : "")}");
        }
        Check(pairs > 3, "there were enough pairs to look at", $"{pairs}"); Check(piled == 0, "nobody piles onto one road while the way around it is quicker", $"{piled} pairs"); Check(lateAll / Math.Max(1, timeAll) < 0.12f, "drivers hardly lose time against the quickest way", $"{lateAll / Math.Max(1, timeAll):P0}"); if (topShares.Count > 0) GD.Print($"     busiest road between two neighborhoods: {topShares.Average():P0} of their cars on average");
    }

    /// <summary>--part pair --from name --to name: the way each sampled driver takes between two neighborhoods, road by road where it differs from the quickest one, with the time of each road in the morning, in the evening and on average.</summary>
    void Pair()
    {
        var c = SaveGame.Load(ShotRig.Arg("city")); c.CivicSize = BuildingFactory.CivicSize; string from = ShotRig.Arg("from").Replace('_', ' '), to = ShotRig.Arg("to").Replace('_', ' ');
        for (int run = 0; run < 9; run++)
        {
            c.TrafficNow(); if (run < 5) continue; Clocks(c); var l = c.Traffic.Trips.Where(t => t.Mode == Mode.Car && t.From != 0 && t.To != 0 && t.Edges.Length > 2 && c.Net.Edges.TryGetValue(t.Edges[0], out var a) && c.Net.Edges.TryGetValue(t.Edges[^1], out var b) && a.Hood?.Name == from && b.Hood?.Name == to).ToList();
            float took = 0, quick = 0; var lines = new List<string>(); foreach (var t in l)
            {
                var a = c.Net.Edges[t.Edges[0]]; var b = c.Net.Edges[t.Edges[^1]]; int h = t.Back ? 1 : 0; float u = Took(c, t, h); var (z, way) = Quick(c, a, t.Dirs[0], b, null, h); if (way == null) continue; took += u; quick += z; string Say(IEnumerable<int> ids, HashSet<int> other) => string.Join("; ", ids.Where(i => !other.Contains(i)).Select(i => { var e = c.Net.Edges[i]; return $"{i} {e.Name} {e.T.Kind} {e.Length:0} m morning {At(e, 0, 0):0}/{At(e, 1, 0):0}, evening {At(e, 0, 1):0}/{At(e, 1, 1):0} s (empty {e.FreeTime:0}) ends {e.A.Control}/{e.B.Control}"; }));
                lines.Add($"     {(t.Back ? "home" : "out ")} {t.Purpose}, stands for {t.Weight:0}: {u:0} s, quickest {z:0} s, first road {a.Id} way {t.Dirs[0]}{(u > z * 1.15f ? $"\n        TAKES {Say(t.Edges, way.ToHashSet())}\n        COULD {Say(way, t.Edges.ToHashSet())}" : "")}");
            }
            GD.Print($"--   run {run}: {l.Count} samples, {l.Sum(t => t.Weight):0} cars, {took / Math.Max(1, quick) - 1:P0} slower than the quickest; out {l.Count(t => !t.Back)}, home {l.Count(t => t.Back)}"); if (run == 5 || run == 8) foreach (var s in lines) GD.Print(s);
        }
    }

    public override void _Ready()
    {
        City.Steady = float.Parse(ShotRig.Arg("mix", "0"), System.Globalization.CultureInfo.InvariantCulture); try { string part = ShotRig.Arg("part"); if (part is "" or null or "town") Town(); if (part is "city") Whole(); if (part is "pair") Pair(); if (part is "times") Times(); if (part is "swing") Swing(); GD.Print(_bad == 0 ? "PATHS GOOD" : $"{_bad} PROBLEMS"); }
        catch (Exception e) { GD.PrintErr(e); GD.Print("PROBLEM " + e.Message); }
        GetTree().Quit();
    }
}
