using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Godot;

namespace CityGame;

/// <summary>
/// Do traffic lights do what one expects of them? On made roads. share: with the same traffic in all, does a busy main road with quiet cross streets get more green, and more cars an hour, than where all four sides bring the same. wave: six
/// lights along one road, more traffic one way: does somebody who gets green at one also get it at the next. drive: the same with driven cars, how often they stop and how long they take, against lights that all begin at
/// times of their own. --part share,wave,drive --road Avenue,Boulevard
/// </summary>
public partial class Lights : Node3D
{
    int _bad; static Vector2 P(float x, float z) => new(4096 + x, 4096 + z); void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    static void Retime(City c) => typeof(City).GetMethod("Retime", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).Invoke(c, null);

    public override void _Ready()
    {
        try { string parts = ShotRig.Arg("part", "share,wave,drive,count,city"); var kinds = ShotRig.Arg("road", "Avenue,Boulevard").Split(',').Select(x => Enum.Parse<RoadKind>(x)).ToArray(); if (parts.Contains("share")) foreach (var k in kinds) Share(k); if (parts.Contains("wave")) foreach (var k in kinds) Wave(k); if (parts.Contains("drive")) foreach (var k in kinds) Drive(k); if (parts.Contains("count")) foreach (var k in kinds) Count(k); if (parts.Contains("city") && ShotRig.Arg("city", "") != "") Town(); }
        catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "LIGHTS GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit();
    }

    /// <summary>Most go straight on, some turn.</summary>
    static void Turns(RoadNode n, float left = 0.1f, float right = 0.1f) { int k = n.Legs.Length; n.Turn = new float[k * k]; for (int i = 0; i < k; i++) { var d = -n.Legs[i].Dir(0); for (int j = 0; j < k; j++) if (i != j) { float s = d.Cross(n.Legs[j].Dir(0)); n.Turn[i * k + j] = s < -0.5f ? left : s > 0.5f ? right : 1 - left - right; } } }

    void Share(RoadKind kind)
    {
        foreach (var cross in new[] { RoadKind.Road, kind })
        {
            var c = Checks.Flat(); SimTest.Road(c, kind, P(-400, 0), P(400, 0)); SimTest.Road(c, cross, P(0, -400), P(0, 400)); var n = c.Net.NearestNode(P(0, 0), 6, q => q.Legs.Length == 4); if (n == null) { Check($"{kind} across {cross}", false, "no junction"); continue; } c.Net.SetControl(n, RoadNetwork.AutoLights); c.Net.Commit(); n = c.Net.NearestNode(P(0, 0), 6, q => q.Legs.Length == 4); Turns(n);
            bool Main(int i) => MathF.Abs(n.Legs[i].Dir(0).X) > 0.7f; float lane = Junctions.Sat, wide = n.Legs.Max(l => l.E.CarLanes(l.Way)); GD.Print($"-- {kind} across {cross}: {n.Control}, {wide:0} lanes each way, main road split {SignalPhase.Splits(n, 0)}");
            var got = new List<(string n, float main, float side, float green)>(); foreach (var (name, m, s) in new[] { ("the same from all sides", 0.35f, 0.35f), ("busy main road, some cross traffic", 0.5f, 0.2f), ("busy main road, little cross traffic", 0.64f, 0.06f), ("only one way busy", 0.64f, 0.06f) })
            {
                var q = new float[4]; for (int i = 0; i < 4; i++) q[i] = (Main(i) ? m * lane * n.Legs[i].E.CarLanes(n.Legs[i].Way) : s * lane * n.Legs[i].E.CarLanes(n.Legs[i].Way)) * (name == "only one way busy" && Main(i) && n.Legs[i].Dir(0).X > 0 ? 0.25f : 1);
                var cap = new float[16]; Junctions.Capacity(n, q, cap, true); var (cycle, green, l0, l1) = SignalPhase.Plan(n, q); var was = (n.Cycle, n.Green, n.Left0, n.Left1); n.Cycle = cycle; n.Green = green; n.Left0 = l0; n.Left1 = l1; int a = Enumerable.Range(0, 4).First(i => Main(i) && n.Legs[i].Dir(0).X < 0), b = Enumerable.Range(0, 4).First(i => Main(i) && n.Legs[i].Dir(0).X > 0), x = Enumerable.Range(0, 4).First(i => !Main(i));
                GD.Print($"     {name}: round {cycle:0} s; green main {SignalPhase.GreenFor(n, a):0} and {SignalPhase.GreenFor(n, b):0} s, cross {SignalPhase.GreenFor(n, x):0} s, arrows {l0:0} {l1:0}; lets through an hour and direction: main {cap[a] * Junctions.Real:0} and {cap[b] * Junctions.Real:0} (wants {q[a] * Junctions.Real:0}, {q[b] * Junctions.Real:0}), cross {cap[x] * Junctions.Real:0} (wants {q[x] * Junctions.Real:0})"); got.Add((name, cap[a], cap[x], SignalPhase.GreenFor(n, a) / cycle)); (n.Cycle, n.Green, n.Left0, n.Left1) = was;
            }
            Check("less cross traffic: more cars an hour on the main road", got[2].main > got[1].main * 1.03f && got[1].main > got[0].main * 1.05f, string.Join(" < ", got.Take(3).Select(g => $"{g.main * Junctions.Real:0}"))); Check("one busy direction gets no less than with both busy", got[3].main >= got[2].main * 0.98f, $"{got[3].main * Junctions.Real:0} against {got[2].main * Junctions.Real:0}");
        }
    }

    /// <summary>One road from west to east with six lights, some at bigger roads, more traffic to the east.</summary>
    (City c, List<RoadNode> lit, List<RoadEdge> way) Street(RoadKind kind, float east = 0.5f, float west = 0.18f, float gap = 260)
    {
        var c = Checks.Flat(); SimTest.Road(c, kind, P(-1100, 0), P(1100, 0)); var cross = new[] { RoadKind.Road, RoadKind.Avenue, RoadKind.Road, RoadKind.Road, RoadKind.Avenue, RoadKind.Road }; var at = new List<float>(); float x = -700; for (int i = 0; i < 6; i++) { SimTest.Road(c, cross[i], P(x, -160), P(x, 160)); at.Add(x); x += gap + (i % 3 - 1) * 45; }
        foreach (float a in at) { var n = c.Net.NearestNode(P(a, 0), 6, q => q.Legs.Length == 4); if (n != null) c.Net.SetControl(n, RoadNetwork.AutoLights); } c.Net.Commit(); var lit = at.Select(a => c.Net.NearestNode(P(a, 0), 6, q => q.Legs.Length == 4)).ToList(); foreach (var n in lit) Turns(n, 0.04f, 0.04f);
        float all = Junctions.Bustle * Junctions.At(Junctions.Other, 11); foreach (var e in c.Net.Edges.Values) { bool main = MathF.Abs(e.A.P.Y - 4096) < 1 && MathF.Abs(e.B.P.Y - 4096) < 1; for (int w = 0; w < 2; w++) { bool to = main && (e.B.P.X > e.A.P.X) == (w == 0); e.Why[4 + w] = Junctions.Sat * e.CarLanes(w) * (main ? to ? east : west : 0.12f) / all; e.Cars[w] = e.Why[4 + w]; } }
        var way = new List<RoadEdge>(); var here = c.Net.NearestNode(P(-1100, 0), 10, _ => true); while (here != null && way.Count < 20) { var l = here.Legs.Where(q => q.Dir(0).X > 0.8f).ToList(); if (l.Count == 0) break; way.Add(l[0].E); here = l[0].E.Other(here); } c.SetHour(11); Retime(c); return (c, lit, way);
    }

    /// <summary>Seconds somebody waits at the next lights who left the last ones k of the way through their green, driving as people do.</summary>
    static float Waits(List<RoadNode> lit, int dir, float k, float speed, out int stops)
    {
        float sum = 0; stops = 0; int Leg(RoadNode n) => Array.FindIndex(n.Legs, l => l.Dir(0).X * dir < -0.7f); var order = dir > 0 ? lit : Enumerable.Reverse(lit).ToList(); int first = Leg(order[0]); float t0 = 0; SignalPhase.Time = 0; while (SignalPhase.State(order[0], first) == 0 && t0 < 200) SignalPhase.Time = t0 += 0.25f; while (SignalPhase.State(order[0], first) != 0 && t0 < 400) SignalPhase.Time = t0 += 0.25f; float t = t0 + SignalPhase.GreenFor(order[0], first) * k;
        for (int i = 1; i < order.Count; i++) { t += order[i].P.DistanceTo(order[i - 1].P) / speed; SignalPhase.Time = t; float w = 0; while (SignalPhase.State(order[i], Leg(order[i])) != 0 && w < 200) { w += 0.25f; SignalPhase.Time = t + w; } if (w > 1) stops++; sum += w; t += w; } return sum / (order.Count - 1);
    }
    static float Mean(List<RoadNode> lit, int dir, float speed, out float stops) { float s = 0, st = 0; const int N = 12; for (int i = 0; i < N; i++) { s += Waits(lit, dir, (i + 0.5f) / N * 0.92f, speed, out int k); st += k; } stops = st / N; return s / N; }

    void Wave(RoadKind kind)
    {
        foreach (var (e0, w0) in new[] { (0.5f, 0.18f), (0.18f, 0.5f) })
        {
            var (c, lit, way) = Street(kind, e0, w0); float speed = way[0].T.SpeedKmh / 3.6f * 0.96f; int busy = e0 > w0 ? 1 : -1; float mine = Mean(lit, busy, speed, out float s1), other = Mean(lit, -busy, speed, out float s2); var keep = lit.Select(n => n.Offset).ToArray(); float any = 0, sa = 0, any2 = 0; var r = new Random(5); for (int k = 0; k < 20; k++) { foreach (var n in lit) n.Offset = (float)r.NextDouble() * n.Cycle; any += Mean(lit, busy, speed, out float s) / 20; sa += s / 20; any2 += Mean(lit, -busy, speed, out _) / 20; } for (int i = 0; i < lit.Count; i++) lit[i].Offset = keep[i];
            GD.Print($"-- {kind}, busy to the {(busy > 0 ? "east" : "west")}: rounds {string.Join(" ", lit.Select(n => $"{n.Cycle:0}"))}, green {string.Join(" ", lit.Select(n => $"{SignalPhase.GreenFor(n, Array.FindIndex(n.Legs, l => l.Dir(0).X * busy < -0.7f)):0}"))}, first {string.Join(" ", lit.Select(n => SignalPhase.First(n, Array.FindIndex(n.Legs, l => l.Dir(0).X * busy < -0.7f)) ? "yes" : "no"))}, offsets {string.Join(" ", lit.Select(n => $"{n.Offset:0}"))}");
            GD.Print($"     waits at each of the next five lights: busy way {mine:0.0} s with {s1:0.0} stops, other way {other:0.0} s with {s2:0.0} stops; lights at times of their own {any:0.0} s with {sa:0.0} stops, other way {any2:0.0} s"); Check("one round for all", lit.All(n => MathF.Abs(n.Cycle - lit[0].Cycle) < 0.1f)); Check("whoever drives the busy way finds the next lights green", s1 < 1 && mine < any * 0.35f, $"{s1:0.0} stops, {mine:0.0} s, without a wave {any:0.0} s"); float hi = Math.Max(e0, w0), lo = Math.Min(e0, w0), both = (mine * hi + other * lo) / (hi + lo), chance = (any * hi + any2 * lo) / (hi + lo); Check("all drivers together, both ways, wait less than by chance", both < chance * 0.9f, $"{both:0.0} s, without a wave {chance:0.0} s");
        }
    }

    void Drive(RoadKind kind)
    {
        (float time, float stops, int n) Go(bool wave, bool old = false)
        {
            City.OldWaves = old; var (c, lit, way) = Street(kind); City.OldWaves = false; if (!wave) { var r = new Random(5); foreach (var n in lit) n.Offset = (float)r.NextDouble() * n.Cycle; } var b = c.PlaceFree(Look.WalkUp, 3, 2, 5, P(-300, -500), MathF.PI / 2, 4, 4, false); b.Homes = 60; b.Capacity = 200; b.Occupancy = 1; b.State = BuildState.Active; c.FinishAll(); c.Speed = 1; c.Paused = false;
            Gfx.Preset = GfxPreset.Ultra; var pr = new PedRenderer(); AddChild(pr); var vr = new VehicleRenderer(); AddChild(vr); var l = new Life(); AddChild(l); l.Init(c, pr, vr); l.Empty = true; int id = 0, lanes = way[0].CarLanes(0); var rnd = new Random(3); var next = new float[lanes]; var on = new Dictionary<Car, (float from, int stops, bool still)>(); float time = 0, stops = 0; int done = 0; SignalPhase.Time = 0; float x0 = lit[0].P.X + 20, x1 = lit[^1].P.X + 20; var start = new Dictionary<Car, float>(); var trip = new Trip { From = 0, To = 0, Edges = way.Select(e => e.Id).ToArray(), Dirs = way.Select(e => (byte)(e.B.P.X > e.A.P.X ? 0 : 1)).ToArray(), Mode = Mode.Car, Purpose = Purpose.Work, Weight = 1 };
            for (float t = 0; t < 620; t += 0.1f)
            {
                SignalPhase.Time = t; for (int ln = 0; ln < lanes; ln++) if (t > next[ln]) { var v = l.Put(People.Of(c, b, id++ % 200), trip, VehicleKind.Sedan, 0, 200, ln); if (v != null) { v.V = 10; next[ln] = t + 3 + (float)rnd.NextDouble() * 6; on[v] = (t, 0, false); } else next[ln] = t + 0.5f; }
                l.Step(0.1f, new Vector3(3960, 14, 4096), new Vector3(3960, 900, 4296), 900, 0);
                foreach (var (v, q) in on.ToArray()) { if (v.Gone) { on.Remove(v); continue; } if (v.Pos.X < x0) continue; if (!start.ContainsKey(v)) start[v] = t; if (v.Pos.X > x1) { if (t > 150) { time += t - start[v]; stops += q.stops; done++; } on.Remove(v); continue; } bool still = v.V < 0.6f; on[v] = (q.from, q.stops + (still && !q.still ? 1 : 0), still || q.still && v.V < 4); }
            }
            l.QueueFree(); pr.QueueFree(); vr.QueueFree(); return (time / Math.Max(1, done), stops / Math.Max(1, done), done);
        }
        var none = Go(false); var was = Go(true, true); var got = Go(true); GD.Print($"     up to 6.1.2: {was.time:0} s and {was.stops:0.0} stops ({was.n} cars)"); GD.Print($"-- {kind}, driven past five more lights the busy way: with the wave {got.time:0} s and {got.stops:0.0} stops ({got.n} cars), lights at times of their own {none.time:0} s and {none.stops:0.0} stops ({none.n} cars)"); Check("the wave carries the cars", got.stops < 0.5f && got.time < none.time * 0.92f && got.n > 40, $"{got.stops:0.0} stops against {none.stops:0.0}, {got.time:0} s against {none.time:0}");
    }

    /// <summary>One junction, more cars than fit on every arm: how many get through in an hour with much and with little cross traffic, driven and by the equations.</summary>
    void Count(RoadKind kind)
    {
        (float seen, float says, float green) Go(float side)
        {
            var c = Checks.Flat(); SimTest.Road(c, kind, P(-400, 0), P(400, 0)); SimTest.Road(c, RoadKind.Avenue, P(0, -400), P(0, 400)); var n = c.Net.NearestNode(P(0, 0), 6, q => q.Legs.Length == 4); c.Net.SetControl(n, RoadNetwork.AutoLights); c.Net.Commit(); n = c.Net.NearestNode(P(0, 0), 6, q => q.Legs.Length == 4); Turns(n, 0, 0); var q = new float[4]; bool Main(int i) => MathF.Abs(n.Legs[i].Dir(0).X) > 0.7f; for (int i = 0; i < 4; i++) q[i] = Junctions.Sat * n.Legs[i].E.CarLanes(n.Legs[i].Way) * (Main(i) ? 0.35f + (0.35f - side) : side);
            (n.Cycle, n.Green, n.Left0, n.Left1) = SignalPhase.Plan(n, q); n.Offset = 0; var cap = new float[16]; Junctions.Capacity(n, q, cap); int a = Enumerable.Range(0, 4).First(i => n.Legs[i].Dir(0).X < -0.7f), o = Enumerable.Range(0, 4).First(i => n.Legs[i].Dir(0).X > 0.7f); var e1 = n.Legs[a].E; var e2 = n.Legs[o].E;
            var b = c.PlaceFree(Look.WalkUp, 3, 2, 5, P(-300, -300), MathF.PI / 2, 4, 4, false); b.Homes = 60; b.Capacity = 200; b.Occupancy = 1; b.State = BuildState.Active; c.FinishAll(); c.Speed = 1; c.Paused = false; Gfx.Preset = GfxPreset.Ultra; var pr = new PedRenderer(); AddChild(pr); var vr = new VehicleRenderer(); AddChild(vr); var l = new Life(); AddChild(l); l.Init(c, pr, vr); l.Empty = true;
            var trip = new Trip { From = 0, To = 0, Edges = new[] { e1.Id, e2.Id }, Dirs = new[] { (byte)n.Legs[a].Way, (byte)(1 - n.Legs[o].Way) }, Mode = Mode.Car, Purpose = Purpose.Work, Weight = 1 }; int id = 0, through = 0, lanes = e1.CarLanes(n.Legs[a].Way); var on = new HashSet<Car>(); float from = n.Cycle * 2, to = n.Cycle * 6;
            for (float t = 0; t < to; t += 0.1f)
            {
                SignalPhase.Time = t; if ((int)(t * 10) % 8 == 0) for (int ln = 0; ln < lanes; ln++) { var v = l.Put(People.Of(c, b, id++ % 200), trip, VehicleKind.Sedan, 0, 90, ln); if (v != null) { v.V = 9; on.Add(v); } }
                l.Step(0.1f, new Vector3(4096, 14, 4096), new Vector3(4096, 500, 4196), 500, 0); foreach (var v in on.ToArray()) { if (v.Pos.X > n.P.X + 14) { on.Remove(v); if (t > from) through++; } else if (v.Gone) on.Remove(v); }
            }
            l.QueueFree(); pr.QueueFree(); vr.QueueFree(); return (through * 3600 / (to - from), cap[a] * Junctions.Real, SignalPhase.GreenFor(n, a) / n.Cycle);
        }
        var even = Go(0.35f); var quiet = Go(0.06f); GD.Print($"-- {kind} across an avenue, cars an hour in one direction: the same from all sides {even.seen:0} driven, {even.says:0} by the equations (green {even.green * 100:0}%); little cross traffic {quiet.seen:0} driven, {quiet.says:0} by the equations (green {quiet.green * 100:0}%)"); float r1 = quiet.seen / Math.Max(1, even.seen), r2 = quiet.says / even.says; Check("with little cross traffic more cars really get through", r1 > 1.2f && MathF.Abs(r1 / r2 - 1) < 0.2f, $"{r1:0.00} times as many driven, {r2:0.00} times by the equations"); Check("driven cars and equations agree", MathF.Abs(even.seen / even.says - 1) < 0.25f && MathF.Abs(quiet.seen / quiet.says - 1) < 0.25f, $"{even.seen / even.says:0.00} and {quiet.seen / quiet.says:0.00}");
    }

    /// <summary>The lights of a real city: how long people wait in the equations, how much the waves help, and how long it takes to work out.</summary>
    void Town()
    {
        var c = SaveGame.Load(ShotRig.Arg("city")); foreach (float h in new[] { 8.5f, 17.5f })
        {
            c.RedWaits(h); var w0 = System.Diagnostics.Stopwatch.StartNew(); var red = c.RedWaits(h); double ms = w0.Elapsed.TotalMilliseconds; var plan = c.InStep(h, false); double sum = 0, all = 0, alone = 0, big = 0, bigAll = 0, side = 0, sideAll = 0; var worst = new List<(float w, string s)>();
            foreach (var (n, w) in red) for (int i = 0; i < w.Length; i++) { if (!n.Legs[i].CanArrive) continue; float f = Junctions.Flow(n.Legs[i].E, n.Legs[i].Way, h), len = SignalPhase.Window(n, i, plan[n].Round).len, C = plan[n].Round.Cycle, o = MathF.Max(0, C - len - 1); sum += f * w[i]; alone += f * o * o / (2 * C); all += f; if (SignalPhase.Group(n, i) == 0) { big += f * w[i]; bigAll += f; } else { side += f * w[i]; sideAll += f; } worst.Add((w[i], n.Legs[i].E.Name)); }
            GD.Print($"-- {h:0.0}: {red.Count} lights, {ms:0.0} ms; wait for green {sum / all:0.0} s for each car, {alone / all:0.0} s without waves; main roads {big / bigAll:0.0} s, cross roads {side / sideAll:0.0} s; longest {string.Join(", ", worst.OrderByDescending(x => x.w).Take(3).Select(x => $"{x.w:0} s {x.s}"))}; rounds {plan.Values.Min(p => p.Round.Cycle):0} to {plan.Values.Max(p => p.Round.Cycle):0}, {plan.Values.Average(p => p.Round.Cycle):0} on average"); City.OldWaves = true; double was = 0; foreach (var (n, w) in c.RedWaits(h)) for (int i = 0; i < w.Length; i++) if (n.Legs[i].CanArrive) was += Junctions.Flow(n.Legs[i].E, n.Legs[i].Way, h) * w[i]; City.OldWaves = false; GD.Print($"     with the waves up to 6.1.2: {was / all:0.0} s"); foreach (float reach in new[] { 45f, 90 }) { City.WaveReach = reach; var pl = c.InStep(h, false); double s = 0; foreach (var (n, w) in c.RedWaits(h)) for (int i = 0; i < w.Length; i++) if (n.Legs[i].CanArrive) s += Junctions.Flow(n.Legs[i].E, n.Legs[i].Way, h) * w[i]; GD.Print($"     a wave reaches {reach:0} s of drive: cars wait {s / all:0.0} s, rounds {pl.Values.Average(p => p.Round.Cycle):0} s on average"); } City.WaveReach = 90; City.OldWaves = true; GD.Print($"     rounds up to 6.1.2: {c.InStep(h, false).Values.Average(p => p.Round.Cycle):0} s on average"); City.OldWaves = false; Check("waves shorten the wait, more than they did", sum < alone && sum < was * 1.01f); Check("quick enough", ms < 60, $"{ms:0.0} ms");
        }
    }
}
