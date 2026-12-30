using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// Whether what is said before building comes true. --city file --part roads|same|time --n 30 --batch 10 --seed 1: makes a forecast, builds, counts the traffic eight times and compares.
/// roads: vehicles on new roads and how full the streets around them get; same: a city that is looked at stays the same to the bit; time: how long it takes.
/// </summary>
public partial class ForecastTest : Node
{
    static float Num(string k, string d) => float.Parse(ShotRig.Arg(k, d), System.Globalization.CultureInfo.InvariantCulture);
    readonly float few = 300 / Junctions.Daily(1); static bool Near(float a, float b, float room) => MathF.Abs(a - b) <= 0.35f * MathF.Max(a, b) || MathF.Abs(a - b) < room; readonly Stopwatch _sw = Stopwatch.StartNew(); void Say(string s) => GD.Print($"{_sw.Elapsed.TotalSeconds,6:0.0} s  {s}"); City c; Random r;
    public override void _Ready() { try { Go(); } catch (Exception e) { GD.Print("BAD  stopped: " + e); } GetTree().Quit(); }
    void Go()
    {
        City.NoRest = true; c = SaveGame.Load(ShotRig.Arg("city")); c.CivicSize = BuildingFactory.CivicSize; c.Free = true; while (c.Current is { } m) c.Answer(m, 0); r = new Random((int)Num("seed", "1")); Say($"{c.Net.Edges.Count} pieces of road, {c.Net.Nodes.Count} junctions"); Count((int)Num("settle", "6")); Say("settled");
        string part = ShotRig.Arg("part", "roads"); if (part == "roads") Roads(); else if (part == "same") Same(); else if (part == "time") Times();
    }
    void Count(int n) { for (int i = 0; i < n; i++) c.TrafficNow(); }

    RoadPlan Any(RoadEdge[] pool)
    {
        var a = pool[r.Next(pool.Length)]; float sa = r.Next(3) == 0 ? a.Length / 2 : r.Next(2) * a.Length; var p = a.C.At(sa); float far = 120 + 600 * (float)r.NextDouble(), ang = (float)r.NextDouble() * MathF.Tau; if (r.Next(3) > 0) { var d = a.C.Dir(Math.Clamp(sa, 0, a.Length)); ang = MathF.Atan2(d.Y, d.X) + MathF.PI / 2 * r.Next(4); }
        var q = p + Curve2.Unit(ang) * far; var b = c.Net.Nearest(q, 60, out float sb, e => !e.T.IsPath && !e.T.Fast && e != a); if (b == null) return null; if (sb < 24) sb = 0; else if (sb > b.Length - 24) sb = b.Length; q = b.C.At(sb); if (q.DistanceTo(p) < 90) return null; var kind = r.Next(5) switch { 0 => RoadKind.Street, 1 or 2 => RoadKind.Road, 3 => RoadKind.Road4, _ => RoadKind.Avenue };
        var plan = c.Planner.Plan(new List<Curve2> { Curve2.Line(p, q) }, RoadType.Of(kind), 0, 0); return plan.Ok && plan.Demolished <= (int)Num("clears", "8") && plan.Cross.Count(x => !x.Over) >= 2 ? plan : null;
    }
    /// <summary>What drives along a plan now that it is built, averaged over its length.</summary>
    float Drives(RoadPlan p) { float sum = 0; int n = 0; for (float s = 5; s < p.Length - 3; s += 8) { var e = c.Net.Nearest(p.At(s, out _), 2, out _, x => x.T == p.Type); if (e == null) continue; sum += e.TotalCars; n++; } return n == 0 ? -1 : sum / n; }
    void Roads()
    {
        int want = (int)Num("n", "30"), batch = (int)Num("batch", "10"), counts = (int)Num("counts", "8"); var pool = c.Net.Edges.Values.Where(e => !e.T.IsPath && !e.T.Fast && !e.T.IsRail && e.TotalCars > 150 && e.Length > 30).OrderBy(e => e.Id).ToArray(); var all = new List<(float said, float real)>(); var less = new List<(float was, float said, float real)>(); var ms = new List<double>(); var snap = new List<double>(); bool build = Num("build", "1") > 0;
        while (all.Count < want && _sw.Elapsed.TotalSeconds < Num("most", "500"))
        {
            var l = new List<(RoadPlan p, Outlook o, Vector2 mid, float had)>(); for (int k = 0; k < 6000 && l.Count < batch && all.Count + l.Count < want; k++)
            {
                if (Any(pool) is not { } p) continue; var mid = p.At(p.Length / 2, out _); if (l.Any(x => x.mid.DistanceTo(mid) < 1500)) continue; var o = c.ForeseeNow(p); ms.Add(o.Millis); snap.Add(o.Snap); if (Junctions.Daily(o.Cars) < 500 && r.Next(12) > 0) continue; l.Add((p, o, mid, c.Net.Edges.TryGetValue(o.ReliefId, out var z) ? z.TotalCars : 0));
            }
            if (l.Count == 0) break; c.BeginGroup(); var built = new List<(RoadPlan p, Outlook o, float had)>(); foreach (var (p, o, _, had) in l) { /* the ones before may have cut the streets this one meets */ if (!build) { built.Add((p, o, had)); continue; } var again = c.Planner.Plan(p.Pieces, p.Type, 0, 0); if (again.Ok && c.BuildRoad(again) is { Count: > 0 }) built.Add((p, o, had)); } c.EndGroup(); Count(counts); Say($"{built.Count} of {l.Count} built, counted {counts} times");
            foreach (var (p, o, had) in built)
            {
                float real = build ? Drives(p) : 0; if (real < 0) continue; all.Add((o.Cars, real));
                string s = $"about {Outlook.Rough(Junctions.Daily(real)):N0}"; if (o.Relief != null && c.Net.Edges.TryGetValue(o.ReliefId, out var z)) { less.Add((0, o.Fewer, had - z.TotalCars)); s += $", {Junctions.Daily(had - z.TotalCars):N0} fewer of {Junctions.Daily(had):N0} on {o.Relief}"; }
                GD.Print($"      {p.Type.Kind,-7} {p.Length,4:0} m   \"{o.Line}\"   came: {s}");
            }
            if (build) c.Undo(); Count(counts);
        }
        // Strict: within 35% of what came, no allowance for small numbers. The line below it measures against the larger of the two and forgives 300 cars, which is kinder.
        static bool Strict(float said, float real) => MathF.Abs(said - real) <= 0.35f * real; Say($"STRICT as shown on screen: cars {all.Count(x => Strict(Outlook.Rough(Junctions.Daily(x.said)), Junctions.Daily(x.real)))} of {all.Count}, fewer cars {less.Count(x => Strict(Outlook.Rough(Junctions.Daily(x.said)), Junctions.Daily(x.real)))} of {less.Count}; said more than twice what came {all.Count(x => Outlook.Rough(Junctions.Daily(x.said)) > 2 * Junctions.Daily(x.real))}, less than half {all.Count(x => Outlook.Rough(Junctions.Daily(x.said)) < 0.5f * Junctions.Daily(x.real))}");
        Say($"ROADS {all.Count}: cars within 35% {Pct(all.Count(x => Near(x.said, x.real, few)), all.Count)}, as rounded {Pct(all.Count(x => Near(Outlook.Rough(Junctions.Daily(x.said)), Junctions.Daily(x.real), 300)), all.Count)}, within a factor of 2 {Pct(all.Count(x => x.said + few < 2 * (x.real + few) && x.real + few < 2 * (x.said + few)), all.Count)}; all together {all.Sum(x => x.said) / Math.Max(1, all.Sum(x => x.real)):0.00} of what came");
        Say($"RELIEF {less.Count}: fewer cars there at all {Pct(less.Count(x => x.real > 0), less.Count)}, within 35% {Pct(less.Count(x => Near(x.said, x.real, few)), less.Count)}, within a factor of 2 {Pct(less.Count(x => x.said < 2 * x.real + few && x.real < 2 * x.said + few), less.Count)}; all together {less.Sum(x => x.said) / Math.Max(1, less.Sum(x => x.real)):0.00} of what came");
        snap.Sort(); ms.Sort(); Say($"worked {ms[ms.Count / 2]:0} ms in the middle, {ms[ms.Count * 95 / 100]:0} for 19 of 20, {ms[^1]:0} at most; the game waited {snap[snap.Count / 2]:0.00} ms, {snap[snap.Count * 95 / 100]:0.00}, {snap[^1]:0.0}");
    }    /// <summary>Two cities from the same file: one is looked at, the other is not. After every count all numbers have to be the same.</summary>
    void Same()
    {
        var a = c; var b = SaveGame.Load(ShotRig.Arg("city")); b.CivicSize = BuildingFactory.CivicSize; b.Free = true; while (b.Current is { } m) b.Answer(m, 0); for (int i = 0; i < (int)Num("settle", "6"); i++) b.TrafficNow(); int bad = 0, looks = 0; var pool = a.Net.Edges.Values.Where(e => !e.T.IsPath && !e.T.Fast && e.TotalCars > 150 && e.Length > 30).OrderBy(e => e.Id).ToArray();
        for (int round = 0; round < 4; round++)
        {
            for (int k = 0; k < 2000 && looks < (round + 1) * 15; k++) if (Any(pool) is { } p && a.ForeseeNow(p) != null) looks++; a.TrafficNow(); b.TrafficNow(); if (round == 1) { a.StepDay(); b.StepDay(); }
            int diff = 0, all = 0; void Eq(float[] x, float[] y) { all += x.Length; if (x.Length != y.Length) { diff++; return; } for (int i = 0; i < x.Length; i++) if (BitConverter.SingleToInt32Bits(x[i]) != BitConverter.SingleToInt32Bits(y[i])) diff++; } var (s, t) = (a.Traffic, b.Traffic); Eq(s.Rush, t.Rush); Eq(s.Lets, t.Lets); Eq(s.Waits, t.Waits); foreach (var (q, w) in s.Why.Zip(t.Why)) Eq(q, w);
            foreach (var (id, e) in a.Net.Edges) { if (!b.Net.Edges.TryGetValue(id, out var o)) { diff++; continue; } Eq(e.Cars, o.Cars); Eq(e.Trucks, o.Trucks); Eq(e.Time, o.Time); Eq(e.Fill, o.Fill); Eq(e.Queue, o.Queue); if (e.Opt != o.Opt) diff++; } foreach (var (id, n) in a.Net.Nodes) { if (!b.Net.Nodes.TryGetValue(id, out var o)) { diff++; continue; } Eq(new[] { n.Cycle, n.Green, n.Left0, n.Left1, n.Offset, n.Factor, n.PlanFactor }, new[] { o.Cycle, o.Green, o.Left0, o.Left1, o.Offset, o.Factor, o.PlanFactor }); Eq(n.Turn, o.Turn); if (n.Set != o.Set || n.Control != o.Control || n.Hot != o.Hot) diff++; }
            if (diff > 0) bad++; Say($"{(diff == 0 ? "ok  " : "BAD ")} count {round + 1}: {diff} of {all:N0} numbers differ after {looks} roads looked at");
        }
        GD.Print(bad == 0 ? "SAME" : $"{bad} PROBLEMS");
    }

    /// <summary>How long the game waits, and how long the worker takes, one after the other as when somebody draws.</summary>
    void Times()
    {
        var pool = c.Net.Edges.Values.Where(e => !e.T.IsPath && !e.T.Fast && !e.T.IsRail && e.TotalCars > 150 && e.Length > 30).OrderBy(e => e.Id).ToArray(); var ms = new List<double>(); var snap = new List<double>(); c.WarmForesee(); for (int k = 0; k < 40000 && ms.Count < 200 && _sw.Elapsed.TotalSeconds < Num("most", "400"); k++) if (Any(pool) is { } p && c.ForeseeNow(p) is { } o) { ms.Add(o.Millis); snap.Add(o.Snap); }
        void Tell(string n, List<double> l) { var first = l.Take(3).Select(x => $"{x:0.0}").ToArray(); l.Sort(); Say($"{n}: {l[l.Count / 2]:0.00} ms in the middle, {l[l.Count * 95 / 100]:0.00} for 19 of 20, {l[l.Count * 99 / 100]:0.00} for 99 of 100, {l[^1]:0.00} at most; the first ones {string.Join(", ", first)}"); } Tell("the game waits", snap); Tell("the worker takes", ms);
    }
    static string Pct(int a, int b) => b == 0 ? "-" : $"{100f * a / b:0}%"; static float Mid(IEnumerable<float> l) { var a = l.OrderBy(x => x).ToArray(); return a.Length == 0 ? 0 : a[a.Length / 2]; }
}
