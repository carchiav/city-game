using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// Who wants to leave a freeway gets in line: a made freeway with an exit, once as in 4.4 (Life.OldExits) and once with the rule of now. Cars that take the exit arrive in the outer lane and in the one beside it, others drive through.
/// jam: everybody crawls on the ramp and a queue stands in the exit lane. Nobody may drive past it and move in at its front, nobody stands in a lane where others drive through; whoever comes too late takes the next exit.
/// only: the same without a second exit. free: an empty ramp, everybody gets off and nobody is late. join: an onramp before it, whose lane runs on into the exit; those from the ramp still get onto the freeway.
/// --case jam,only,free,join for some of them.
/// </summary>
public partial class ExitLine : Node3D
{
    /// <summary>Cars that left the freeway, that moved in with two or more of the queue behind them, that drove on, seconds an exiting car stood in a lane that goes through, longest wait of those driving through, touches, share of hard braking, those from the onramp that got over, cars let in altogether.</summary>
    record struct Got(int Off, int Cut, int Missed, float Stood, float Past, int Touch, int Hard, int Over, int All, float First, string Bad, int Gone, int Across);
    const float X = 4096, Z = 4096, Secs = 95; int _bad; static Vector2 P(float x, float z) => new(X + x, Z + z);
    void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }

    public override void _Ready()
    {
        try
        {
            foreach (string what in ShotRig.Arg("case", "jam,only,free,join").Split(','))
            {
                var was = Run(what, true); var now = Run(what, false); GD.Print($"-- {what}"); if (now.Bad != null) { Check("the roads can be built", false, now.Bad); continue; }
                foreach (var (n, g) in new[] { ("old", was), ("new", now) }) GD.Print($"     {n}: {g.All} want the exit, {g.Off} took it, {g.Missed} drove on; {g.Cut} moved in ahead of the queue, {g.Across} turned into the ramp from another lane; stood in a through lane {g.Stood:0.0} s; through traffic waited {g.Past:0.0} s at most; {g.Touch} touch, {g.Hard} times hard braking; moved over {g.First:0} m before the exit on average; from the onramp {g.Over} got over; vanished {g.Gone}");
                Check("nobody touches", now.Touch <= was.Touch, $"{now.Touch}, old {was.Touch}"); Check("no more hard braking than before", now.Hard <= was.Hard + 2, $"{now.Hard}, old {was.Hard}"); Check("nobody vanishes who did not before", now.Gone <= was.Gone, $"{now.Gone}, old {was.Gone}");
                Check("nobody turns into the ramp from another lane", now.Across == 0, $"{now.Across}, old {was.Across}"); if (what == "free" || what == "join") { Check("everybody gets off, at most one in ten finds no gap", now.Missed * 10 <= now.All && now.Off >= was.Off - 1, $"{now.Off} of {now.All}, old {was.Off}; {now.Missed} drove on"); if (what == "join") Check("those from the onramp get onto the freeway", now.Over >= was.Over - 1 && now.Over > 3, $"{now.Over}, old {was.Over}"); }
                else
                {
                    if (what == "jam") { Check("this shows the fault with the old rule", was.Cut + was.Across > 3, $"{was.Cut + was.Across}"); Check("nobody moves in ahead of the queue", now.Cut == 0, $"{now.Cut}, old {was.Cut}"); } else Check("fewer move in ahead of the queue", now.Cut <= was.Cut, $"{now.Cut}, old {was.Cut}");
                    Check("the exit is still used as much as it can take", now.Off >= was.Off - 2, $"{now.Off}, old {was.Off}"); Check("nobody stands in a through lane longer than before", now.Stood <= Math.Max(1, was.Stood), $"{now.Stood:0.0}, old {was.Stood:0.0} s"); Check("the others keep moving", now.Past <= Math.Max(2, was.Past), $"{now.Past:0.0}, old {was.Past:0.0} s"); Check("they get in line earlier", now.First > was.First, $"{now.First:0} m, old {was.First:0}");
                }
            }
        }
        catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } finally { Life.OldExits = false; }
        GD.Print(_bad == 0 ? "EXITS IN LINE" : $"{_bad} PROBLEMS"); GetTree().Quit();
    }

    Got Run(string what, bool old)
    {
        Got No(string why) => new() { Bad = why }; bool jam = what is "jam" or "only"; var c = Checks.Flat(); SimTest.Road(c, RoadKind.Highway, P(-1100, 0), P(1500, 0));
        SimTest.Road(c, RoadKind.Avenue, P(-100, 320), P(1400, 320)); foreach (float x in what == "only" ? new[] { 0f } : new[] { 0f, 650 }) { SimTest.Road(c, RoadKind.Road, P(x + 260, 110), P(x + 260, 320)); if (Ramp(x) is { } why) return No($"exit at {x:0}: {why}"); }
        if (what == "join") { SimTest.Road(c, RoadKind.Ramp, P(-900, 130), P(-760, 80), P(-620, 0)); if (c.Net.NearestNode(P(-620, 0), 60, q => q.Legs.Any(l => l.E.T.IsRamp)) is not { } j) return No("no onramp"); foreach (var r in City.RampsAt(j).ToArray()) if (c.SetMergeLane(j, r, MergeLane.Auto, false) is { } bad) return No("onramp: " + bad); }
        string Ramp(float x)
        {
            var at = P(x, 0); var tie = MergeLane.Tie(at, new Vector2(1, 0), 0, RoadType.Of(RoadKind.Highway), 1, true); var road = PathMaker.Slip(tie.At, tie.Dir, tie, P(x + 260, 110), null, null); if (road == null) return "no way for the ramp"; var plan = c.Planner.Plan(road, RoadType.Of(RoadKind.Ramp), 0, 0, at, null); if (!plan.Ok) return plan.Error; if (c.BuildRoad(plan) == null) return "not built";
            var n = c.Net.NearestNode(at, 3, q => q.Legs.Length > 2); if (n == null) return "no junction"; foreach (var r in City.RampsAt(n).ToArray()) if (c.SetMergeLane(n, r, MergeLane.Auto, false) is { } why) return why; return null;
        }
        // From the start of the freeway to the exit, and on through the first ramp to the street behind.
        RoadEdge Near(float x, float z, Func<RoadEdge, bool> ok) => c.Net.Edges.Values.Where(ok).OrderBy(e => { var q = e.C.At(e.C.Closest(P(x, z), out float d)); return d; }).First();
        var gore = c.Net.NearestNode(P(0, 0), 3, q => q.Legs.Length > 2); var main = new List<(RoadEdge e, byte w)>(); { var e = Near(-1090, 0, q => q.T.TakesMergeLane); while (e != null && main.Count < 12) { main.Add((e, 0)); e = e.B.Edges.FirstOrDefault(q => q.A == e.B && q.T.TakesMergeLane); } }
        int upto = main.FindIndex(q => q.e.B == gore); var ramp = gore.Edges.First(q => q.T.IsRamp && q.A == gore); var goal = Near(1390, 320, q => q.T.Kind == RoadKind.Avenue); if (upto < 0) return No("the freeway does not hang together");
        var b = c.PlaceFree(Look.WalkUp, 3, 2, 5, P(-300, -400), MathF.PI / 2, 4, 4, false); b.Homes = 60; b.Capacity = 200; b.Occupancy = 1; b.State = BuildState.Active; c.FinishAll(); c.Speed = 1; c.Paused = false;
        Life.OldExits = old; var pr = new PedRenderer(); AddChild(pr); var vr = new VehicleRenderer(); AddChild(vr); var l = new Life(); AddChild(l); l.Init(c, pr, vr); l.Empty = true; int id = 0; Got End(Got g) { l.QueueFree(); pr.QueueFree(); vr.QueueFree(); Life.OldExits = false; return g; }
        Trip On(IEnumerable<(RoadEdge e, byte w)> path) { var p = path.ToArray(); return new Trip { From = 0, To = 0, Edges = p.Select(x => x.e.Id).ToArray(), Dirs = p.Select(x => x.w).ToArray(), Mode = Mode.Car, Purpose = Purpose.Work, Weight = 1 }; }
        // The whole way of an exiting car, asked from the game itself, so that it can find another one.
        var probe = On(main.Take(1).Append((goal, (byte)(goal.C.At(0).X < goal.C.At(goal.Length).X ? 0 : 1)))); var full = c.Onward(main[0].e, 0, 20, probe); if (full == null) return End(No("no way from the freeway to the street")); int gate = Array.IndexOf(full.Edges, ramp.Id); if (gate < 0) { full = null; foreach (var via in new[] { ramp }) { var tail = c.Onward(via, 0, 5, probe); if (tail == null) return End(No("no way from the ramp")); full = On(main.Take(upto + 1).Concat(tail.Edges.Select((q, i) => (c.Net.Edges[q], tail.Dirs[i])))); } gate = Array.IndexOf(full.Edges, ramp.Id); }
        Trip Exit(int from = 0) => new() { From = 0, To = 0, Edges = full.Edges.Skip(from).ToArray(), Dirs = full.Dirs.Skip(from).ToArray(), Mode = Mode.Car, Purpose = Purpose.Work, Weight = 1 }; Trip Through(int from = 0) => On(main.Skip(from));
        Car Put(Trip t, int leg, int ln, float s, float v0) { var v = l.Put(People.Of(c, b, id++ % 200), t, id % 11 == 0 ? VehicleKind.BoxTruck : VehicleKind.Sedan, leg, s, ln); if (v != null) v.V = v0; return v; }

        var last = main[upto].e; int lanes = last.T.Lanes(0), lane = last.Merge(0) ? lanes : lanes - 1; float line = last.Length - last.CutB; var wants = new HashSet<Car>(); var off = new HashSet<Car>(); var gone = new HashSet<Car>(); var enter = new Dictionary<Car, float>(); var late = new HashSet<Car>(); var joined = new HashSet<Car>(); var over = new HashSet<Car>();
        if (jam) { for (float s = ramp.Length - ramp.CutB - 6; s > ramp.CutA + 4; s -= 14) Put(Exit(gate), 0, 0, s, 1.7f); for (float s = line - 6; s > last.CutA + 30 && s > line - 150; s -= 10.5f) if (Put(Exit(upto), 0, lane, s, 0) is { } v) { wants.Add(v); enter[v] = -1; } }
        if (old) GD.Print($"     freeway {string.Join(" ", main.Select(q => $"{q.e.Id}:{q.e.Length:0}{(q.e.Merge(0) ? "+" : "")}"))}; exit from road {last.Id}, lane {lane} of {lanes}; way {string.Join(" ", full.Edges.Select(q => $"{q}:{c.Net.Edges[q].T.Kind}"))}");
        const float dt = 0.05f; var next = new float[6]; var hit = new HashSet<(Car, Car)>(); var had = new Dictionary<Car, float>(); var ln0 = new Dictionary<Car, int>(); var trail = new Dictionary<Car, string>(); float stood = 0, past = 0; int cut = 0, hard = 0, begun = 0, across = 0;
        for (float t = 0; t < Secs; t += dt)
        {
            for (int k = 0; k < lanes; k++) if (t > next[k])
            {
                bool leaves = k >= lanes - 2 && t < Secs - 30 && (int)(t / (jam ? 3.2f : 5)) % 2 == (k == lanes - 1 ? 0 : 1); var v = Put(leaves ? Exit() : Through(), 0, k, 16, 24); next[k] = t + (v != null ? 2.8f : 0.4f); if (v != null && leaves) wants.Add(v);
            }
            if (what == "join" && t > next[5] && t < Secs - 25) { var r = c.Net.NearestNode(P(-620, 0), 60, q => q.Legs.Any(z => z.E.T.IsRamp)); var e = r.Edges.First(q => q.T.IsRamp && q.B == r); var v = Put(On(main.SkipWhile(q => q.e.A != r).Prepend((e, (byte)0))), 0, 0, 12, 14); next[5] = t + 5; if (v != null) joined.Add(v); }
            if (ShotRig.Arg("why") == "1" && (int)(t / dt) % 20 == 0) foreach (var v in wants) if (!v.Gone && !v.Crossing && v.Pos.X > X - 560 && v.Pos.X < X) trail[v] = trail.GetValueOrDefault(v, "") + $" {v.Pos.X - X:0}/{v.Lane}>{v.Want}{(v.Between ? "~" : "")}@{v.V:0}:{v.For}";
            foreach (var v in l.Cars) { had[v] = v.V; if (!v.Crossing) ln0[v] = v.Lane; if (jam && !v.Crossing && v.Edge == ramp.Id) v.V = Math.Min(v.V, 1.2f); }
            l.Step(dt, new Vector3(X - 400, 14, Z), new Vector3(X - 400, 200, Z + 200), 1500, 0);
            if (ShotRig.Arg("why") == "1" && (int)(t / dt) % 80 == 0 && wants.FirstOrDefault(q => !off.Contains(q) && !late.Contains(q)) is { } z) GD.Print($"       {t:0} s: {(z.Gone ? "gone" : z.Crossing ? "crossing" : $"road {z.Edge} lane {z.Lane} wants {z.Want} at {z.S:0}")}, {z.V:0.0} m/s, fade {z.Fade:0.0} {z.FadeWhy}, reason {z.For}; {l.Cars.Count} cars");
            foreach (var v in l.Cars)
            {
                if (v.Gone) continue; if (v.Fade > 0 && wants.Contains(v) && !off.Contains(v)) gone.Add(v); if (had.TryGetValue(v, out float h) && (h - v.V) / dt > 6.5f && v.Fade <= 0 && v.Edge != ramp.Id && t > 3) { hard++; if (ShotRig.Arg("why") == "1" && hard % 12 == 1) GD.Print($"       hard {t:0.0} s {(old ? "old" : "new")}: {(wants.Contains(v) ? late.Contains(v) ? "late" : "exiting" : "through")} {v.Kind} x {v.Pos.X - X:0} lane {v.Lane}>{v.Want} {(v.Crossing ? "crossing" : v.Between ? "between" : "")} {h:0.0} to {v.V:0.0}, for {v.For}, room {v.Room:0.0} at {v.RoomV:0.0}"); }
                if (joined.Contains(v) && !v.Crossing && v.Lane < lanes && c.Net.Edges[v.Edge].T.TakesMergeLane) over.Add(v);
                if (!wants.Contains(v)) { if (!v.Crossing && c.Net.Edges[v.Edge].T.TakesMergeLane && v.Pos.X < X + 100) past = Math.Max(past, v.Wait); continue; }
                if (v.Crossing ? v.Node == gore && v.To >= 0 && gore.Legs[v.To].E == ramp : v.Edge == ramp.Id) { if (off.Add(v) && v.Crossing && v.Lane < lane) across++; } if (Array.IndexOf(v.T.Edges, ramp.Id) < 0 && !off.Contains(v) && late.Add(v) && ShotRig.Arg("why") == "1") GD.Print($"       {trail.GetValueOrDefault(v)}\n       drives on at {t:0.0} s, {(old ? "old" : "new")}: x {v.Pos.X - X:0}, lane {v.Lane}, {v.V:0.0} m/s; exit lane: {string.Join(", ", l.Cars.Where(o => !o.Crossing && o.Edge == last.Id && o.Lane == lane).OrderBy(o => o.S).Select(o => $"{o.Pos.X - X:0} at {o.V:0}"))}; beside: {string.Join(", ", l.Cars.Where(o => !o.Crossing && o.Edge == last.Id && o.Lane == lane - 1).OrderBy(o => o.S).Select(o => $"{o.Pos.X - X:0} at {o.V:0} wants {o.Want}"))}");
                if (off.Contains(v) || v.Crossing || v.Edge != last.Id) continue; if (v.Lane < lane && v.V < 1 && !late.Contains(v)) stood += dt;
                if (v.Lane == lane && ln0.TryGetValue(v, out int before) && before < lane && !late.Contains(v)) { enter[v] = line - v.S; if (jam) { int behind = 0; float at = v.Tail; foreach (var o in l.Cars.Where(o => !o.Gone && !o.Crossing && o != v && o.Edge == last.Id && o.Lane == lane && o.S < v.S).OrderByDescending(o => o.S)) { if (at - o.Nose > 40 || o.V > 9) break; behind++; at = o.Tail; } if (behind >= 2) cut++; } }
                else if (v.Lane == lane && !enter.ContainsKey(v)) enter[v] = line - v.S;
            }
            if ((int)(t / dt) % 2 == 0) for (int i = 0; i < l.Cars.Count; i++) for (int j = i + 1; j < l.Cars.Count; j++) { var (v, o) = (l.Cars[i], l.Cars[j]); if (v.Gone || o.Gone || v.Fade > 0 || o.Fade > 0 || v.Pos.DistanceSquaredTo(o.Pos) > 150) continue; if (Over(v, o) && Over(o, v) && hit.Add((v, o)) && (t < 3 ? begun++ : hit.Count - begun) < 4 && t > 3) GD.Print($"       touch at {t:0.0} s, {(old ? "old" : "new")} rule: x {v.Pos.X - X:0} z {v.Pos.Z - Z:0.0} at {v.V:0.0} m/s and x {o.Pos.X - X:0} z {o.Pos.Z - Z:0.0} at {o.V:0.0} m/s"); }
        }
        var moved = enter.Values.Where(q => q >= 0).DefaultIfEmpty(0); return End(new Got(off.Count, cut, late.Count, stood, past, hit.Count - begun, hard, over.Count, wants.Count, moved.Average(), null, gone.Count, across));
    }
    static bool Over(Car v, Car o) { var d = o.Pos - v.Pos; return MathF.Abs(d.Y) < 3 && MathF.Abs(d.X * v.Dir.X + d.Z * v.Dir.Z) < (v.Len + o.Len) * 0.5f - 0.3f && MathF.Abs(d.X * v.Dir.Z - d.Z * v.Dir.X) < 1.6f; }
}