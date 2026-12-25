using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>A ramp that ends in a street at a narrow angle: does it get on while only the lanes further in are busy, does it wait while its own lane is, and does nobody touch? Each case once as before 4.3 (a gap in all lanes at once) and once as now.</summary>
public partial class RampGap : Node3D
{
    readonly Dictionary<float, float> _sum = new(); int _bad; const float X = 4096, Z = 4096; static Vector2 P(float x, float z) => new(X + x, Z + z);
    void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    public override void _Ready() { try { All(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } foreach (var (each, got) in _sum) GD.Print($"AVERAGE every lane {3600 / each:0} cars an hour: {got:0.0} a minute"); GD.Print(_bad == 0 ? "RAMP GAPS GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }
    void All()
    {
        foreach (var kind in new[] { RoadKind.Boulevard, RoadKind.Avenue, RoadKind.Road4 }) foreach (float angle in new[] { 12f, 22 })
        {
            int lanes = RoadType.Of(kind).Fwd; string name = $"{kind}, ramp at {angle} degrees"; var free = Run(kind, angle, Array.Empty<int>(), false); var inner = Enumerable.Range(0, lanes - 1).ToArray(); var was = Run(kind, angle, inner, true); var now = Run(kind, angle, inner, false); var outer = Run(kind, angle, new[] { lanes - 1 }, false, 4.5f);
            float worst = 0; int touch = 0; if (now.got < 0) { Check(name, false, now.say); continue; }
            GD.Print($"-- {name}: {now.say}"); GD.Print($"     own lane busy: {outer.say}"); GD.Print($"     nobody else {free.got} a minute; inner lanes busy: before {was.got} (longest wait {was.wait:0} s), now {now.got} ({now.wait:0} s); own lane busy {outer.got} ({outer.wait:0} s)");
            foreach (float each in new[] { 9f, 6, 4.5f, 3.6f }) { var all = Run(kind, angle, Enumerable.Range(0, lanes).ToArray(), false, each, true); _sum[each] = _sum.GetValueOrDefault(each) + all.got / 6; GD.Print($"     every lane {3600 / each:0} cars an hour: {all.got:0.0} a minute (longest wait {all.wait:0} s, braking {all.hard:0.0}, touches {all.hits}); {all.say}"); worst = Math.Max(worst, all.hard); touch += all.hits; }
            Check("the same with traffic on every lane: nobody touches or slams the brakes", touch == 0 && worst < 6, $"{touch}, {worst:0.0} m/s2");
            Check("inner lanes don't hold the ramp up", now.got >= free.got * 0.85f, $"{now.got} of {free.got}"); Check("a busy lane of its own does, but not for ever", outer.got < now.got * 0.9f && outer.got > 5, $"{outer.got}, longest wait {outer.wait:0} s"); Check("nobody touches, nobody slams the brakes", now.hits + outer.hits == 0 && outer.hard < 6 && now.hard < 6, $"{now.hits} and {outer.hits}; hardest braking on the street {now.hard:0.0} and {outer.hard:0.0} m/s2 (before {was.hard:0.0})");
        }
    }
    (float got, float wait, int hits, float hard, string say) Run(RoadKind kind, float angle, int[] busy, bool old, float every = 2.2f, bool random = false)
    {
        Life.AllLanes = old; var c = Checks.Flat(); SimTest.Road(c, kind, P(-420, 0), P(420, 0)); float a = Mathf.DegToRad(angle); var far = P(-260 * MathF.Cos(a), 260 * MathF.Sin(a)); var plan = c.Planner.Plan(new() { Curve2.Line(far, P(0, 0)) }, RoadType.Of(RoadKind.Ramp), 0, 0); if (!plan.Ok || c.BuildRoad(plan) is not { Count: > 0 }) return (-1, 0, 0, 0, plan.Error);
        var n = c.Net.NearestNode(P(0, 0), 8); if (n == null || n.Legs.Length != 3) return (-1, 0, 0, 0, "no junction"); var ramp = n.Edges.First(e => e.T.IsRamp); var west = n.Edges.First(e => !e.T.IsRamp && e.Other(n).P.X < X - 100); var east = n.Edges.First(e => !e.T.IsRamp && e != west); byte In(RoadEdge e) => (byte)(e.B == n ? 0 : 1); byte Out = (byte)(east.A == n ? 0 : 1);
        var b = c.PlaceFree(Look.WalkUp, 3, 2, 5, P(-300, -60), MathF.PI / 2, 4, 4, false); b.Homes = 60; b.Capacity = 200; b.Occupancy = 1; b.State = BuildState.Active; c.FinishAll(); c.Speed = 1; var pr = new PedRenderer(); AddChild(pr); var vr = new VehicleRenderer(); AddChild(vr); var l = new Life(); AddChild(l); l.Init(c, pr, vr); l.Empty = true;
        var rnd = new Random(3); var next = busy.Select(k => 0.7f * k).ToArray(); float more = 14, wait = 0, hard = 0; int id = 0, got = 0; var mine = new HashSet<Car>(); var through = new HashSet<Car>(); var hits = new HashSet<(Car, Car)>(); var speeds = new Dictionary<Car, float>(); const float dt = 0.05f, secs = 134;
        Car Put(RoadEdge e, int lane, float s) { var p = People.Of(c, b, id++ % 200); return l.Put(p, new Trip { From = 0, To = 0, Edges = new[] { e.Id, east.Id }, Dirs = new[] { In(e), Out }, Mode = Mode.Car, Purpose = Purpose.Work, Weight = 1 }, VehicleKind.Sedan, 0, s, lane); }
        for (float t = 0; t < secs; t += dt)
        {
            for (int k = 0; k < busy.Length; k++) if (t > next[k]) { if (Put(west, busy[k], 8) is { } v) { v.V = 14; next[k] = t + (random ? 1.6f - (every - 1.6f) * MathF.Log(1 - 0.999f * (float)rnd.NextDouble()) : every * (0.7f + 0.6f * (float)rnd.NextDouble())); } else next[k] = t + 0.3f; } if (t > more) { if (Put(ramp, 0, 12) is { } v) { v.V = 11; mine.Add(v); more = t + 2.6f; } else more = t + 0.4f; }
            l.Step(dt, new Vector3(X, 14, Z), new Vector3(X, 100, Z + 100), 700, 0); foreach (var v in l.Cars) { float before = speeds.GetValueOrDefault(v, v.V); if (!mine.Contains(v) && MathF.Abs(v.Pos.X - X) < 90 && t > 14) hard = Math.Max(hard, (before - v.V) / dt); speeds[v] = v.V; if (mine.Contains(v)) { wait = Math.Max(wait, v.Wait); if (v.Edge == east.Id && !v.Crossing && t > 14 && through.Add(v)) got++; } }
            foreach (var v in mine) if (!v.Gone && v.Pos.X > X - 80) foreach (var o in l.Cars) if (o != v && !mine.Contains(o) && o.Pos.DistanceSquaredTo(v.Pos) < 60) { var d = o.Pos - v.Pos; float along = MathF.Abs(d.X * v.Dir.X + d.Z * v.Dir.Z), side = MathF.Abs(d.X * v.Dir.Z - d.Z * v.Dir.X); if (along < 4.3f && side < 1.7f) hits.Add((v, o)); }
        }
        string say = $"{n.Shape} {n.Control}, room {l.Cars.Count(v => mine.Contains(v))} still on the way, equations {Eq(n, ramp, west, busy.Length, every)}"; l.QueueFree(); pr.QueueFree(); vr.QueueFree(); Life.AllLanes = false; return (got / ((secs - 14) / 60), wait, hits.Count, hard, say);
    }
    static string Eq(RoadNode n, RoadEdge ramp, RoadEdge west, int busy, float every) { var q = new float[n.Legs.Length]; var cap = new float[n.Legs.Length]; for (int i = 0; i < q.Length; i++) q[i] = n.Legs[i].E == west ? busy * 3600 / every * 0.42f : 0; Junctions.Capacity(n, q, cap); return $"{cap[Array.FindIndex(n.Legs, l => l.E == ramp)] / 0.42f / 60:0.0} a minute"; }
}