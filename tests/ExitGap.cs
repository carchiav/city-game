using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// #178, reopened in 4.5: a car stands on an exit ramp just behind a long, shallow split, twelve cars come up behind it, and after a while it drives off again. Measured are the empty metres in that queue and
/// the seconds somebody waits before them, not only how many get through. Every case runs once with the rule of 4.5 (Life.OldExitWay) and once with the one of now, on a made map, the same every time.
/// own: the exit has a lane of its own, the queue may close up through the split. shared: no such lane, those who leave come out of a lane that goes through, so the split stays empty. runson: the lane beside
/// the highway goes on to a second exit, so it isn't only for this one, and the split stays empty as well.
/// --part own,shared,runson for some of them, --len 170 for one length of ramp.
/// </summary>
public partial class ExitGap : Node3D
{
    /// <summary>
    /// Gap: the widest empty space between two cars of the standing queue. Idle: seconds the first one before the line stood with more empty road ahead than it needs. Inside and Before: cars standing in the split and before the line
    /// when the queue is about to move. First and Last: seconds after that until the first and the last follower are on the ramp. Near: the smallest distance bumper to bumper. Aside: how close to the middle of a
    /// through lane anybody stood in the split. Past and Slow: longest wait and lowest speed of those driving through.
    /// </summary>
    record struct Got(float Gap, float Idle, int Inside, int Before, float First, float Last, float Near, float Aside, float Past, float Slow, int Touch, int Gone, float Split, string Bad);

    const int Many = 12; const float X = 4096, Z = 4096, Hold = 36, Dt = 0.05f; int _bad, _runs;
    static Vector2 P(float x, float z) => new(X + x, Z + z);
    void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }

    public override void _Ready()
    {
        try { All(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } finally { Life.OldExitWay = false; }
        GD.Print(_bad == 0 ? "EXIT GAPS GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit();
    }

    void All()
    {
        string one = ShotRig.Arg("len"); var lens = one != "" ? new[] { float.Parse(one, System.Globalization.CultureInfo.InvariantCulture) } : new[] { 110f, 170f, 260f };
        foreach (string part in ShotRig.Arg("part", "own,shared,runson,split").Split(',')) foreach (float len in lens)
        {
            var was = Run(part, len, true); var now = Run(part, len, false); GD.Print($"-- {part}, ramp {len:0} m"); if ((was.Bad ?? now.Bad) is { } why) { Check("this exit can be built", false, why); continue; }
            _runs++; foreach (var (n, g) in new[] { ("old", was), ("new", now) }) GD.Print($"     {n}: split {g.Split:0} m; widest empty space {g.Gap:0.0} m, waited before it {g.Idle:0.0} s; {g.Inside} stand in the split, {g.Before} before the line; on the ramp {g.First:0.0} s (first) and {g.Last:0.0} s (last) after it moves; closest {g.Near:0.00} m, {g.Aside:0.0} m from a through lane; those driving past: waited {g.Past:0.0} s, slowest {g.Slow:0.0} m/s; touches {g.Touch}, vanished {g.Gone}");
            Check("nobody touches", now.Touch == 0, $"{now.Touch}"); Check("nobody vanishes", now.Gone == 0, $"{now.Gone}, old {was.Gone}"); Check("everybody gets onto the ramp in the end", now.Last < 90, $"{now.Last:0.0} s");
            Check("nobody crowds the one ahead", now.Near >= Math.Min(0.6f, was.Near), $"{now.Near:0.00} m, old {was.Near:0.00}"); Check("the queue still reaches back before the line", now.Before > 0 || part == "split", $"{now.Before}, old {was.Before}");
            if (part is "own" or "split")
            {
                Check("the old rule shows the fault", was.Gap > 20 && was.Idle > 5, $"{was.Gap:0.0} m, {was.Idle:0.0} s"); Check("the queue closes up through the split", now.Gap < 12.5f && now.Inside >= 2, $"{now.Gap:0.0} m, old {was.Gap:0.0}; {now.Inside} stand in it");
                Check("nobody waits before empty road", now.Idle < 1.5f, $"{now.Idle:0.0} s, old {was.Idle:0.0}"); Check("the first one follows onto the ramp sooner", now.First < was.First - 1 || was.First < 0 /* there was room for some on the ramp itself */, $"{now.First:0.0} s, old {was.First:0.0}"); Check("the last one is no later", now.Last <= was.Last + 0.5f, $"{now.Last:0.0} s, old {was.Last:0.0}");
                if (part == "own") Check("nobody stands where others drive through", now.Aside > 2.9f, $"{now.Aside:0.0} m"); /* where the highway parts nothing runs straight on: the lanes beside it, below, say it */ Check("the lanes beside it keep moving", now.Past <= was.Past + 0.5f && now.Slow >= was.Slow - 2, $"waited {now.Past:0.0} s, old {was.Past:0.0}; slowest {now.Slow:0.0} m/s, old {was.Slow:0.0}");
            }
            else { Check("whoever waits in the split is out of the way of those driving on", now.Inside == 0 || now.Aside > 2.4f, $"{now.Inside} stand there, {now.Aside:0.0} m aside"); Check("the lanes that drive on wait no longer", now.Past <= was.Past + 0.5f, $"{now.Past:0.0} s, old {was.Past:0.0}"); Check("the last one is no later", now.Last <= was.Last + 0.5f, $"{now.Last:0.0} s, old {was.Last:0.0}"); }
        }
        Check("something was tested", _runs > 0, $"{_runs} cases");
    }

    /// <summary>An exit as the road tool builds it, null when it worked.</summary>
    static string Exit(City c, float x, float len, bool lane)
    {
        var at = P(x, 0); var tie = MergeLane.Tie(at, new Vector2(1, 0), 0, RoadType.Of(RoadKind.Highway), 1, lane); var road = PathMaker.Slip(tie.At, tie.Dir, tie, P(x + len, len * 0.35f), null, null); if (road == null) return "no way for the ramp";
        var plan = c.Planner.Plan(road, RoadType.Of(RoadKind.Ramp), 0, 0, at, null); if (!plan.Ok) return plan.Error; if (c.BuildRoad(plan) == null) return "not built"; if (!lane) return null;
        var n = c.Net.NearestNode(at, 3, q => q.Legs.Length > 2); if (n == null) return "no junction"; foreach (var r in City.RampsAt(n).ToArray()) if (c.SetMergeLane(n, r, 300, true) is { } why) return why; return null;
    }

    Got Run(string part, float len, bool old)
    {
        Got No(string why) => new() { Bad = why };
        bool split = part == "split"; /* three lanes part into two and an exit, as in the player's picture: here the two are full and the exit moves */ var c = Checks.Flat(); if (split) { SimTest.Road(c, RoadKind.Highway, P(-480, 0), P(0, 0)); SimTest.Road(c, RoadKind.HighwayNarrow, P(0, 0), P(900, 0)); } else SimTest.Road(c, RoadKind.Highway, P(-480, 0), P(900, 0)); if (Exit(c, 0, len, part is "own" or "runson") is { } bad) return No(bad); if (part == "runson" && Exit(c, 330, 110, true) is { } bad2) return No("second exit: " + bad2);
        var n = c.Net.NearestNode(P(0, 0), 3, x => x.Legs.Length > 2); if (n == null) return No("no junction"); var inn = n.Legs.First(l => l.E.T.TakesMergeLane && l.CanArrive); var on = n.Legs.First(l => l.E.T.TakesMergeLane && l.CanLeave); var off = n.Legs.First(l => l.E.T.IsRamp); var west = inn.E; byte way = (byte)inn.Way, away = (byte)(on.AtStart ? 0 : 1);
        int lanes = west.T.Lanes(way), lane = split ? 1 : west.Merge(way) ? lanes : lanes - 1; float line = west.Length - inn.Cut; if (part is "own" or "runson" && lane != lanes) return No("no lane of its own"); var target = split ? on : off; if (part == "runson" && !on.E.Merge(away)) return No("the lane does not go on behind the exit"); if (line < 260) return No($"only {line:0} m of highway before it");
        var ramp = new List<RoadEdge> { target.E }; while (!split && ramp[^1].B is { Edges.Count: 2 } m && ramp.Count < 12) { var x = m.Edges.First(e => e != ramp[^1]); if (!x.T.IsRamp || x.A != m) break; ramp.Add(x); }
        var b = c.PlaceFree(Look.WalkUp, 3, 2, 5, P(-300, -400), MathF.PI / 2, 4, 4, false); b.Homes = 60; b.Capacity = 200; b.Occupancy = 1; b.State = BuildState.Active; c.FinishAll(); c.Speed = 1; c.Paused = false;
        Life.OldExitWay = old; var pr = new PedRenderer(); AddChild(pr); var vr = new VehicleRenderer(); AddChild(vr); var l = new Life(); AddChild(l); l.Init(c, pr, vr); l.Empty = true; int id = 0;
        Got End(Got g) { l.QueueFree(); pr.QueueFree(); vr.QueueFree(); Life.OldExitWay = false; return g; }
        Car Put(IEnumerable<(RoadEdge e, byte w)> path, int ln, float s, float v0, VehicleKind kind = VehicleKind.Sedan) { var p = path.ToArray(); var v = l.Put(People.Of(c, b, id++ % 200), new Trip { From = 0, To = 0, Edges = p.Select(x => x.e.Id).ToArray(), Dirs = p.Select(x => x.w).ToArray(), Mode = Mode.Car, Purpose = Purpose.Work, Weight = 1 }, kind, 0, s, ln); if (v != null) v.V = v0; return v; }

        // The one ahead stands with its rear bumper half a metre behind the split. Among the others are a box truck and a semi.
        var first = Put(ramp.Select(e => (e, (byte)0)), split ? 1 : 0, target.Cut + VehicleRenderer.Info(VehicleKind.Sedan).Length * 0.5f + 0.5f, 0); if (first == null) return End(No("no place for the car ahead")); float pin = first.S; Car second = split ? Put(ramp.Select(e => (e, (byte)0)), 0, first.S, 0) : null; /* its other lane is just as full */
        var mine = new List<Car>(); for (int k = 0; k < Many; k++) { var v = Put(ramp.Select(e => (e, (byte)0)).Prepend((west, way)), lane, line - 40 - 17 * k, 10, k == 3 ? VehicleKind.BoxTruck : k == 8 ? VehicleKind.SemiTruck : VehicleKind.Sedan); if (v == null) return End(No($"no place for car {k}")); mine.Add(v); }
        // Middle of the outermost lane that goes through. The freeway runs along x, and right of its traffic is +z.
        float through = Z + west.T.LaneOffset(split ? 2 : lane == lanes ? lanes - 1 : lanes - 2); float Bumper(Car a, Car o) => a.Pos.DistanceTo(o.Pos) - (a.Len + o.Len) * 0.5f; bool Out(Car v) => v.Crossing || v.Edge != west.Id;

        var next = Enumerable.Range(0, lanes).Select(k => 0.8f * k).ToArray(); var onRamp = new Dictionary<Car, float>(); var hit = new HashSet<(Car, Car)>(); var gone = new HashSet<Car>(); float gap = 0, idle = 0, near = 99, aside = 99, past = 0, slow = 99; int inside = 0, before = 0; bool looked = false;
        for (float t = 0; t < Hold + 90 && onRamp.Count < Many; t += Dt)
        {
            for (int k = split ? 2 : 0; k < (split ? 3 : lane == lanes ? lanes : lanes - 1); k++) if (t > next[k]) next[k] = t + (Put(split ? new[] { (west, way), (off.E, (byte)0) } : new[] { (west, way), (on.E, away) }, k, 14, 22) != null ? split ? 5 : 2.6f : 0.3f);
            if (second is { Gone: false } && t < Hold) { second.V = 0; second.S = pin; } if (!first.Gone && t < Hold) { first.V = 0; first.S = pin; } else if (!first.Gone && t < Hold + 4) first.V = Math.Min(first.V, 5);
            l.Step(Dt, new Vector3(X, 14, Z), new Vector3(X, 100, Z + 100), 800, 0); if (!first.Gone && t < Hold) { first.V = 0; first.S = pin; } if (second is { Gone: false } && t < Hold) { second.V = 0; second.S = pin; }
            // From the one ahead back, in the order they came.
            var line_ = new List<Car> { first }; line_.AddRange(mine.Where(v => !v.Gone)); if (split) line_.RemoveAll(v => (v.Crossing ? v.NextLane : v.Lane) != 1); Car ahead = null; bool head = true; float wide = 0; int stand = 0, wait = 0;
            foreach (var v in line_)
            {
                if (v != first && v.Fade > 0 && !onRamp.ContainsKey(v)) gone.Add(v); if (v != first && !v.Crossing && v.Edge != west.Id) onRamp.TryAdd(v, t - Hold);
                if (ahead != null && !ahead.Gone && ahead.Fade <= 0 && v.Fade <= 0)
                {
                    float g = Bumper(v, ahead); near = Math.Min(near, g); if (v.V < 0.3f && ahead.V < 0.3f) wide = Math.Max(wide, g);
                    // The first one before the line: with half its length and three metres free behind the line it could have gone on.
                    if (!Out(v) && head) { head = false; if (t < Hold && v.V < 0.3f && ahead.V < 0.3f && line - v.Nose < 3 && g > v.Len * 0.5f + 4.6f) idle += Dt; }
                }
                if (v != first && v.V < 0.3f) { if (v.Crossing && v.Node == n) { stand++; aside = Math.Min(aside, MathF.Abs(v.Pos.Z - through)); } else if (!Out(v)) wait++; } ahead = v;
            }
            if (!looked && t >= Hold - 1) { looked = true; gap = wide; inside = stand; before = wait; }
            if (split) foreach (var v in mine) if (!v.Crossing && v.Edge != west.Id) onRamp.TryAdd(v, t - Hold); foreach (var v in l.Cars) if (v != first && v != second && !mine.Contains(v) && !v.Gone && v.Fade <= 0 && v.Pos.X > X - 200 && v.Pos.X < X + 150) { past = Math.Max(past, v.Wait); slow = Math.Min(slow, v.V); }
            foreach (var v in mine) foreach (var o in l.Cars) if (o != v && !v.Gone && !o.Gone && v.Fade <= 0 && o.Fade <= 0 && v.Pos.DistanceSquaredTo(o.Pos) < 400 && On(v, o) && On(o, v) && !hit.Contains((o, v)) && hit.Add((v, o)) && hit.Count < 6) GD.Print($"       touch at {t:0.0} s, {(old ? "old" : "new")} rule: x {v.Pos.X - X:0.0} z {v.Pos.Z - Z:0.0} at {v.V:0.0} m/s and x {o.Pos.X - X:0.0} z {o.Pos.Z - Z:0.0} at {o.V:0.0} m/s");
        }
        return End(new Got(gap, idle, inside, before, onRamp.Count > 0 ? onRamp.Values.Min() : 99, onRamp.Count == Many ? onRamp.Values.Max() : 99, near, aside, past, slow, hit.Count, gone.Count, inn.Cut + target.Cut, null));
    }
    /// <summary>Whether the middle of one car lies where the other one would touch it, seen from the other one.</summary>
    static bool On(Car v, Car o) { var d = o.Pos - v.Pos; return MathF.Abs(d.Y) < 3 && MathF.Abs(d.X * v.Dir.X + d.Z * v.Dir.Z) < (v.Len + o.Len) * 0.5f - 0.3f && MathF.Abs(d.X * v.Dir.Z - d.Z * v.Dir.X) < 1.6f; }
}
