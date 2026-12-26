using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// #178, on a made map and the same every time: seven cars take a freeway exit behind one car that is already on the ramp. That one rolls slowly, stands until the queue is back at the entrance, or brakes to a stop
/// while they come. Each case once with the rule of 4.3 (Life.OldLanes) and once with the one of now, on ramps of several lengths. Only the entrance is looked at: the ramp ends in nothing, there is no street behind it.
/// Also: a crawling car with a dense queue behind it, one that stands at the far end of a long ramp with room for all of them, one that drives off again, and a short ramp made of many bends of 22 m.
/// --len 70 for one length only (--bends 3 adds bends), --how crawls,far for some of the cases, so parts can run side by side.
/// </summary>
public partial class ExitFollow : Node3D
{
    enum Ahead { Rolls5, Rolls8, Stands, Brakes, Crawls, Far, Starts }
    /// <summary>What came of one run: followers that got in, when the last one did, seconds they were stopped by the junction (For 7) at under 5 m/s, their lowest speed before the ramp, hardest braking, touches, seconds somebody stood inside the junction, followers still before the ramp just before the leader drives on, and the longest wait of the traffic that goes past.</summary>
    record struct Got(int In, float Last, float Held, float Slowest, float Hard, int Touch, float Inside, int Queue, float Past, string Bad, string Worst);

    const int Many = 7; const float X = 4096, Z = 4096, Free = 26; int _bad, _runs; float _oldHeld; static Vector2 P(float x, float z) => new(X + x, Z + z);
    void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }

    public override void _Ready()
    {
        try { All(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } finally { Life.OldLanes = false; }
        GD.Print(_oldHeld > 0.3f ? $"THE OLD RULE HELD CARS UP: {_oldHeld:0.0} s in all behind a car that rolled" : "NOTE  the old rule never held anybody up behind a rolling car: these exits do not show the fault of #178"); GD.Print(_bad == 0 ? "EXITS FOLLOW" : $"{_bad} PROBLEMS"); GetTree().Quit();
    }

    void All()
    {
        string one = ShotRig.Arg("len"), some = ShotRig.Arg("how").ToLowerInvariant(); var ramps = one != "" ? new[] { (len: float.Parse(one, System.Globalization.CultureInfo.InvariantCulture), bends: int.Parse(ShotRig.Arg("bends", "0"))) } : new[] { (len: 50f, bends: 3), (len: 70f, bends: 0), (len: 110f, bends: 0), (len: 170f, bends: 0), (len: 260f, bends: 0) }; foreach (var (len, bends) in ramps) foreach (var how in Enum.GetValues<Ahead>().Where(x => some == "" || some.Split((char)44).Contains(x.ToString().ToLowerInvariant())))
        {
            string name = $"ramp {len:0} m{(bends > 0 ? $" and {bends} bends of 22 m" : "")}, the car ahead {how switch { Ahead.Rolls5 => "rolls at 5 m/s", Ahead.Rolls8 => "rolls at 8 m/s", Ahead.Stands => "stands", Ahead.Crawls => "crawls at 3.5 m/s, a dense queue behind it", Ahead.Far => "stands at the far end, with room for everybody", Ahead.Starts => "stands for 9 s, then drives off at 5 m/s", _ => "brakes to a stop" }}"; var was = Run(len, bends, how, true); var now = Run(len, bends, how, false); if (now.Bad != null || was.Bad != null) { GD.Print($"--   {name}: left out, {now.Bad ?? was.Bad}"); continue; }
            _runs++; GD.Print($"-- {name}"); foreach (var (n, g) in new[] { ("old", was), ("new", now) }) GD.Print($"     {n}: {g.In} of {Many} in, the last after {g.Last:0.0} s; stopped by the junction {g.Held:0.0} s, slowest {g.Slowest:0.0} m/s, hardest braking {g.Hard:0.0}, touches {g.Touch}; {g.Queue} still before the ramp at {Free - 1:0} s, stood inside the junction {g.Inside:0.0} s, longest wait of those driving past {g.Past:0.0} s\n          hardest: {g.Worst}");
            Check("nobody touches", now.Touch == 0, $"{now.Touch}"); Check("everybody gets in", now.In == Many, $"{now.In}"); Check("nobody slams the brakes", now.Hard < Math.Max(6.5f, was.Hard + 0.3f), $"{now.Hard:0.0}, old {was.Hard:0.0} m/s2");
            if (how is Ahead.Rolls5 or Ahead.Rolls8 or Ahead.Crawls) { _oldHeld += was.Held; Check("nobody is stopped before a ramp on which everybody rolls", now.Held < 0.3f, $"{now.Held:0.0} s, old {was.Held:0.0}"); Check("the last one is in no later than before", now.Last <= was.Last + 0.5f, $"{now.Last:0.0}, old {was.Last:0.0} s"); }
            else if (how == Ahead.Far) { Check("nobody is stopped while there is room behind the queue", now.Held < 0.3f, $"{now.Held:0.0} s, old {was.Held:0.0}"); Check("all of them are on the ramp before the queue moves", now.Queue == 0, $"{now.Queue} still outside, old {was.Queue}"); }
            else if (how == Ahead.Starts) { Check("once it drives off the last one is in no later than before", now.Last <= was.Last + 0.5f, $"{now.Last:0.0}, old {was.Last:0.0} s"); Check("nobody is left standing in the junction who was not before", now.Inside <= was.Inside + 1, $"{now.Inside:0.0}, old {was.Inside:0.0} s"); }
            else { Check("the queue waits before a full ramp", now.Queue > 0, $"{now.Queue} cars, old {was.Queue}"); Check("nobody is left standing in the junction who was not before", now.Inside <= was.Inside + 1, $"{now.Inside:0.0}, old {was.Inside:0.0} s"); Check("the freeway beside it keeps moving", now.Past <= Math.Max(3, was.Past + 0.5f), $"{now.Past:0.0}, old {was.Past:0.0} s"); }
        }
        Check("enough of them could be built", _runs >= (some != "" ? 1 : one != "" ? 4 : 14), $"{_runs} cases");
    }

    static float Top(Ahead how, float t) => how switch { Ahead.Rolls5 => 5, Ahead.Rolls8 => 8, Ahead.Stands or Ahead.Far => t < Free ? 0 : 99, Ahead.Crawls => 3.5f, Ahead.Starts => t < 9 ? 0 : 5, _ => t < 1 ? 7 : t < Free ? Math.Max(0, 7 - 3 * (t - 1)) : 99 };

    Got Run(float len, int bends, Ahead how, bool old)
    {
        Got No(string why) => new() { Bad = why };
        // The exit as the road tool builds it: the road first, then its lane.
        var c = Checks.Flat(); SimTest.Road(c, RoadKind.Highway, P(-420, 0), P(420, 0)); var at = P(0, 0); var tie = MergeLane.Tie(at, new Vector2(1, 0), 0, RoadType.Of(RoadKind.Highway), 1, true); var road = PathMaker.Slip(tie.At, tie.Dir, tie, P(len, len * 0.35f), null, null); if (road == null) return No("no way for the ramp");
        var plan = c.Planner.Plan(road, RoadType.Of(RoadKind.Ramp), 0, 0, at, null); if (!plan.Ok) return No(plan.Error); if (c.BuildRoad(plan) == null) return No("not built"); var n = c.Net.NearestNode(at, 3, x => x.Legs.Length > 2); if (n == null) return No("no junction"); foreach (var r in City.RampsAt(n).ToArray()) if (c.SetMergeLane(n, r, MergeLane.Auto, false) is { } why) return No(why);
        // More bends behind it, short ones, each a road of its own.
        for (int k = 0; k < bends; k++) { var tip = c.Net.Edges.Values.Where(e => e.T.IsRamp && e.B.Edges.Count == 1).OrderByDescending(e => e.B.P.X).FirstOrDefault(); if (tip == null) return No("no end to go on from"); SimTest.Road(c, RoadKind.Ramp, tip.B.P, tip.B.P + tip.C.Dir(tip.Length).Rotated(k % 2 == 0 ? 0.12f : -0.12f) * 22); }
        n = c.Net.NearestNode(at, 3, x => x.Legs.Length > 2); var inn = n.Legs.First(l => l.E.T.TakesMergeLane && l.CanArrive); var on = n.Legs.First(l => l.E.T.TakesMergeLane && l.CanLeave); var off = n.Legs.First(l => l.E.T.IsRamp); var west = inn.E; int way = inn.Way, lanes = west.T.Lanes(way), lane = west.Merge(way) ? lanes : lanes - 1; float line = west.Length - inn.Cut;
        var ramp = new List<RoadEdge> { off.E }; while (ramp[^1].B is { Edges.Count: 2 } m && ramp.Count < 12) { var x = m.Edges.First(e => e != ramp[^1]); if (!x.T.IsRamp || x.A != m) break; ramp.Add(x); } if (ramp.Count < 1 + bends) return No($"only {ramp.Count} bends of the ramp hang together"); if (how == Ahead.Far && ramp.Sum(e => e.Length) - off.Cut < 14 + Many * 8 + 10) return No("too short for everybody behind a queue"); float each = Math.Min(how == Ahead.Crawls ? 11.5f : 17, (line - 30 - 45) / (Many - 1)); /* none of them where the lane still widens, beside the traffic that comes in there */ if (each < 11) return No($"only {line:0} m of lane before it");
        var b = c.PlaceFree(Look.WalkUp, 3, 2, 5, P(-300, -400), MathF.PI / 2, 4, 4, false); b.Homes = 60; b.Capacity = 200; b.Occupancy = 1; b.State = BuildState.Active; c.FinishAll(); c.Speed = 1; c.Paused = false;
        Life.OldLanes = old; var pr = new PedRenderer(); AddChild(pr); var vr = new VehicleRenderer(); AddChild(vr); var l = new Life(); AddChild(l); l.Init(c, pr, vr); l.Empty = true; int id = 0;
        Car Put(IEnumerable<(RoadEdge e, byte w)> path, int ln, float s, float v0, VehicleKind kind = VehicleKind.Sedan) { var p = path.ToArray(); var v = l.Put(People.Of(c, b, id++ % 200), new Trip { From = 0, To = 0, Edges = p.Select(x => x.e.Id).ToArray(), Dirs = p.Select(x => x.w).ToArray(), Mode = Mode.Car, Purpose = Purpose.Work, Weight = 1 }, kind, 0, s, ln); if (v != null) v.V = v0; return v; }
        Got End(Got g) { l.QueueFree(); pr.QueueFree(); vr.QueueFree(); Life.OldLanes = false; return g; }

        // Who is ahead: a few metres into the ramp, on whichever of its bends that is.
        float s0 = Math.Min(how == Ahead.Far ? 1e9f : off.Cut + (how is Ahead.Stands or Ahead.Starts ? 28 : 14), ramp.Sum(e => e.Length) - 14); int k0 = 0; while (k0 < ramp.Count - 1 && s0 > ramp[k0].Length) s0 -= ramp[k0++].Length; var first = Put(ramp.Skip(k0).Select(e => (e, (byte)0)), 0, s0, Top(how, 0)); if (first == null) return End(No("no place for the car ahead"));
        var mine = new List<Car>(); for (int k = 0; k < Many; k++) { var v = Put(ramp.Select(e => (e, (byte)0)).Prepend((west, (byte)way)), lane, line - 30 - each * k, Math.Min(12, each * 0.7f), k == 3 ? VehicleKind.BoxTruck : VehicleKind.Sedan); if (v == null) return End(No($"no place for car {k}")); mine.Add(v); }

        // Only to say who braked hardest, where, and for what.
        string RoadName(int edge) => edge == west.Id ? "the freeway" : edge == on.E.Id ? "the freeway past the exit" : ramp.FindIndex(x => x.Id == edge) is >= 0 and var q ? $"ramp piece {q + 1} of {ramp.Count}" : $"road {edge}";
        string Spot(Car a) => a.Crossing ? $"{(a.Node == n ? "in the exit junction" : "in a joint")} {a.U:0.00} of {a.L:0.00} m, coming from {RoadName(a.Edge)}" : $"on {RoadName(a.Edge)} lane {a.Lane} at {a.S:0.00} m" + (c.Net.Edges.TryGetValue(a.Edge, out var r) ? $", {r.Length - (a.Way == 0 ? r.CutB : r.CutA) - a.S:0.00} m before its line" : "");
        string Name(Car a) => a == first ? "the car ahead" : mine.IndexOf(a) is >= 0 and var q ? $"follower {q + 1} ({a.Kind})" : $"a car driving past ({a.Kind})";
        string InFront(Car a) { Car best = null; float gap = 1e9f; foreach (var o in l.Cars) { if (o == a || o.Gone) continue; var d = o.Pos - a.Pos; float along = d.X * a.Dir.X + d.Z * a.Dir.Z, g = along - (a.Len + o.Len) * 0.5f; if (along > 0 && g < gap && MathF.Abs(d.Y) < 3 && MathF.Abs(d.X * a.Dir.Z - d.Z * a.Dir.X) < 2.5f) { gap = g; best = o; } } return best == null ? "nobody" : $"{Name(best)}, bumper to bumper {gap:0.00} m, at {best.V:0.0} m/s, {Spot(best)}"; }
        string Reason(Car a) => a.For switch { 0 => "nothing noted", 1 => "the car in its lane", 2 => "somebody halfway into its lane", 3 => "people or a gate", 4 => "the end of its trip", 5 => "a car in the junction or on the next road", 6 => "freeway rules", 7 => $"the junction, why {a.Why}" + (a.Why is 4 or 5 && a.By != null ? $" for {Name(a.By)}" : ""), _ => $"reason {a.For}" };
        var prior = new Dictionary<Car, string>(); string worst = "nobody braked";

        const float dt = 0.05f; var next = Enumerable.Range(0, lanes).Select(k => 0.8f * k).ToArray(); var into = new HashSet<Car>(); var hit = new HashSet<(Car, Car)>(); var before = new Dictionary<Car, float>(); float last = 0, held = 0, slowest = 99, hard = 0, inside = 0, past = 0, pin = -1; int queue = 0;
        for (float t = 0; t < 70; t += dt)
        {
            for (int k = 0; k < lanes; k++) if (t > next[k]) next[k] = t + (Put(new[] { (west, (byte)way), (on.E, (byte)(on.AtStart ? 0 : 1)) }, k, 14, 20) != null ? 2.6f : 0.3f);
            // The one ahead never drives faster than told, and where it stands it stays.
            if (!first.Gone) { float top = Top(how, t); first.V = Math.Min(first.V, top); if (top > 0 || first.Crossing) pin = -1; else { if (pin < 0) pin = first.S; first.S = pin; } }
            foreach (var v in l.Cars) before[v] = v.V; foreach (var v in mine) if (!v.Gone) prior[v] = Spot(v); l.Step(dt, new Vector3(X, 14, Z), new Vector3(X, 100, Z + 100), 700, 0);
            foreach (var v in mine)
            {
                if (v.Gone) continue; if (v.V < 0.3f && v.Crossing && v.Node == n) inside += dt; if (v.Fade <= 0 && before.TryGetValue(v, out float had) && (had - v.V) / dt > hard) { hard = (had - v.V) / dt; worst = $"{Name(v)} at {t:0.00} s, {had:0.00} to {v.V:0.00} m/s, its pedal asked {v.Push:0.0} m/s2\n            before: {prior.GetValueOrDefault(v)}\n            after:  {Spot(v)}, x {v.Pos.X - X:0.0} z {v.Pos.Z - Z:0.0}\n            braked for: {Reason(v)}, room {v.Room:0.00} m, that one at {v.RoomV:0.0} m/s\n            in front: {InFront(v)}"; } if (into.Contains(v)) continue;
                if (v.Crossing || v.Edge != west.Id) { into.Add(v); last = t; continue; } slowest = Math.Min(slowest, v.V); if (v.For == 7 && v.V < 5) held += dt;
            }
            if (t < Free - 1) queue = Many - into.Count; foreach (var v in l.Cars) if (v != first && !mine.Contains(v) && v.Pos.X < X + 150) past = Math.Max(past, v.Wait);
            for (int i = 0; i < l.Cars.Count; i++) for (int j = i + 1; j < l.Cars.Count; j++) { var (v, o) = (l.Cars[i], l.Cars[j]); if (v.Gone || o.Gone || v.Fade > 0 || o.Fade > 0 || !mine.Contains(v) && !mine.Contains(o)) continue; if (On(v, o) && On(o, v) && hit.Add((v, o)) && hit.Count < 6) GD.Print($"       touch at {t:0.0} s, {(old ? "old" : "new")} rule: x {v.Pos.X - X:0.0} z {v.Pos.Z - Z:0.0} at {v.V:0.0} m/s and x {o.Pos.X - X:0.0} z {o.Pos.Z - Z:0.0} at {o.V:0.0} m/s"); }
            if (into.Count == Many && t > (how is Ahead.Stands or Ahead.Brakes ? Free + 6 : 0) && mine.All(v => v.Gone || !v.Crossing || v.Node != n)) break;
        }
        return End(new Got(into.Count, into.Count == Many ? last : 99, held, slowest, hard, hit.Count, inside, queue, past, null, worst));
    }
    /// <summary>Whether the middle of one car lies where the other one would touch it, seen from the other one.</summary>
    static bool On(Car v, Car o) { var d = o.Pos - v.Pos; return MathF.Abs(d.Y) < 3 && MathF.Abs(d.X * v.Dir.X + d.Z * v.Dir.Z) < (v.Len + o.Len) * 0.5f - 0.3f && MathF.Abs(d.X * v.Dir.Z - d.Z * v.Dir.X) < 1.6f; }
}
