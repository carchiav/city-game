using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

public sealed partial class City
{
    /// <summary>For RampDemand: the queues of the streets go on for a while without the hour moving, so what goes in can be counted against what comes out.</summary>
    internal void StillHour(float hour, int looks) { Flowing(0, 0); for (int i = 0; i < looks; i++) foreach (var n in _flowNodes) Pass(n, hour, FlowStep, false); }
    /// <summary>Whether a junction is looked at before another one in each round: then it still works with what the other let through in the round before.</summary>
    internal bool LooksFirst(RoadNode a, RoadNode b) => Array.IndexOf(_flowNodes, a) < Array.IndexOf(_flowNodes, b);
    internal const float StillStep = FlowStep;
}

/// <summary>
/// More cars want to take an exit than its one lane lets in (#181): the rest have to wait on the freeway, in the exit lane, while the ramp itself keeps moving and the others drive past. Headless.
/// Without --city: a freeway with one exit, with fixed numbers of cars, and controls (an exit with room, a crash further down the ramp, an ordinary road that gets narrower).
/// --city file --hour 17 [--from 97 --to 63 | --at x,z]: the same exit in a saved city by the old rule and the new one. The file is only read.
/// </summary>
public partial class RampDemand : Node
{
    int _bad; City _c; static Vector2 P(float x, float z) => new(4096 + x, 4096 + z); const float Hour = 8; static float Dt => City.StillStep;
    void Check(string what, bool ok, string more) { if (!ok) _bad++; GD.Print($"{(ok ? "GOOD " : "BAD  ")} {what}: {more}"); }
    /// <summary>The number the map paints, the same sum as MapRoads.PushTraffic: red from 0.85, dark red from 1.11.</summary>
    static float Paint(RoadEdge e, int w, float h) => City.Looks(e, Math.Max(e.Fill[w], Junctions.Flow(e, w, h) / (Junctions.Sat * Math.Max(1, e.CarLanes(w)) * (e.T.Fast ? 1 : 0.9f))));
    static string Color(float v) => v < 0.56f ? "green" : v < 0.85f ? "yellow" : v < 1.11f ? "red" : "dark red";
    static float Metres(RoadEdge e, int w) => e.Queue[w] * Junctions.Real * Junctions.Room / Math.Max(1, e.T.Lanes(w));

    public override void _Ready()
    {
        try { BuildingFactory.Init(); if (ShotRig.Arg("city") is { Length: > 0 } file) Saved(file); else { Fixed(); Narrow(); } } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } finally { Junctions.OldExits = false; }
        GD.Print(_bad == 0 ? "RAMP DEMAND GOOD" : $"FOUND {_bad} PROBLEMS"); GetTree().Quit();
    }

    // ------------------------------------------------------------ fixed numbers of cars

    /// <summary>Puts this many vehicles an hour on a road, and nothing else.</summary>
    static void Put(RoadEdge e, int w, float perHour) { e.Why[w] = perHour / (Junctions.Bustle * Junctions.At(Junctions.Out, Hour)); e.Why[2 + w] = e.Why[4 + w] = 0; e.Trucks[w] = 0; }

    RoadNode _n; RoadEdge _in, _on, _wide; List<RoadEdge> _ramp;
    /// <summary>A freeway of three lanes, an exit of one lane in a few pieces, and a road of two lanes behind it.</summary>
    bool Build()
    {
        _c = Checks.Flat(); SimTest.Road(_c, RoadKind.Highway, P(-1200, 0), P(900, 0)); var at = P(0, 0); var tie = MergeLane.Tie(at, new Vector2(1, 0), 0, RoadType.Of(RoadKind.Highway), 1, true); var way = PathMaker.Slip(tie.At, tie.Dir, tie, P(170, 60), null, null); if (way == null) return false;
        var plan = _c.Planner.Plan(way, RoadType.Of(RoadKind.Ramp), 0, 0, at, null); if (!plan.Ok || _c.BuildRoad(plan) == null) { GD.Print("  exit: " + plan.Error); return false; }
        RoadEdge Tip() => _c.Net.Edges.Values.Where(e => e.T.IsRamp && e.B.Edges.Count == 1).OrderByDescending(e => e.B.P.X).FirstOrDefault(); for (int k = 0; k < 2; k++) { if (Tip() is not { } t) return false; SimTest.Road(_c, RoadKind.Ramp, t.B.P, t.B.P + t.C.Dir(t.Length).Rotated(0.08f) * 70); }
        if (Tip() is not { } last) return false; SimTest.Road(_c, RoadKind.HighwayNarrow, last.B.P, last.B.P + last.C.Dir(last.Length) * 220);
        _n = _c.Net.NearestNode(at, 5, x => x.Legs.Length > 2); if (_n == null) return false; var i = _n.Legs.FirstOrDefault(l => l.E.T.TakesMergeLane && l.CanArrive); var o = _n.Legs.FirstOrDefault(l => l.E.T.TakesMergeLane && l.CanLeave); var r = _n.Legs.FirstOrDefault(l => l.E.T.IsRamp && l.CanLeave); if (i.E == null || o.E == null || r.E == null) return false;
        _in = i.E; _on = o.E; _ramp = Chain(r.E); _wide = _ramp[^1].B.Legs.Where(l => l.CanLeave && !l.E.T.IsRamp).Select(l => l.E).FirstOrDefault(); return _wide != null;
    }
    /// <summary>The pieces of a ramp from the freeway on, to the first junction or change of road.</summary>
    static List<RoadEdge> Chain(RoadEdge first) { var l = new List<RoadEdge> { first }; while (l[^1].B is { Outside: false } n && n.Legs.Length == 2 && l.Count < 60) { var x = n.Legs[0].E == l[^1] ? n.Legs[1].E : n.Legs[0].E; if (!x.T.IsRamp || x.A != n || l.Contains(x)) break; l.Add(x); } return l; }

    void Demand(float exit, float past)
    {
        foreach (var e in _c.Net.Edges.Values) for (int w = 0; w < 2; w++) Put(e, w, 0);
        // The freeway may be in several pieces before the exit and after it.
        for (var e = _in; e != null; e = e.A.Legs.FirstOrDefault(l => l.CanArrive && l.E.T.TakesMergeLane && l.E != e).E) Put(e, 0, exit + past); for (var e = _on; e != null; e = e.B.Legs.FirstOrDefault(l => l.CanLeave && l.E.T.TakesMergeLane && l.E != e).E) Put(e, 0, past); foreach (var e in _ramp) Put(e, 0, exit); Put(_wide, 0, exit);
        var L = _n.Legs; int k = L.Length; _n.Turn = new float[k * k]; int i = Array.FindIndex(L, l => l.E == _in); _n.Turn[i * k + Array.FindIndex(L, l => l.E == _on)] = past; _n.Turn[i * k + Array.FindIndex(L, l => l.E == _ramp[0])] = exit;
    }
    /// <summary>Goes on for so many looks and adds up what came to the junction and what left it, in vehicles.</summary>
    (float ramp, float past, float line, float other) Run(int looks)
    {
        float ramp = 0, past = 0, line = _in.Now.Waiting(0), other = _in.Queue[0] - _in.Now.Side[0]; for (int i = 0; i < looks; i++) { _c.StillHour(Hour, 1); ramp += _ramp[0].Inflow[0] * Dt; past += _on.Inflow[0] * Dt; } return (ramp, past, _in.Now.Waiting(0) - line, _in.Queue[0] - _in.Now.Side[0] - other);
    }
    string Say() => $"freeway {_in.Fill[0]:0.00} full, {_in.Now.Waiting(0):0} waiting for the exit; ramp " + string.Join(", ", _ramp.Select(e => $"{e.Inflow[0]:0}/h {e.Queue[0]:0.0} waiting {Paint(e, 0, Hour):0.00}")) + $"; past the exit {_on.Inflow[0]:0}/h, behind the ramp {_wide.Inflow[0]:0}/h";

    void Fixed()
    {
        if (!Build()) { Check("the exit could be built", false, "see above"); return; } int legs = _ramp[^1].B.Legs.Length; Check("the scene is what it should be", _ramp.Count >= 2 && legs == 2 && _wide.CarLanes(0) == 2 && _in.CarLanes(0) == 3, $"{_ramp.Count} pieces of ramp, {legs} roads where it gets wider, {_wide.CarLanes(0)} lanes behind it, freeway {_in.CarLanes(0)}{(_in.Merge(0) ? " and an exit lane" : "")}"); float lets = Junctions.Entry(_ramp[0]);

        Junctions.OldExits = true; Demand(1000, 900); foreach (var e in _c.Net.Edges.Values) e.Now.Empty(); _c.StillHour(Hour, 30); GD.Print("  old, 1000 an hour want the exit: " + Say()); Check("the old rule shows the fault", _ramp.All(e => Paint(e, 0, Hour) >= 0.85f), string.Join(" ", _ramp.Select(e => Color(Paint(e, 0, Hour))))); Junctions.OldExits = false;

        // 1. More than the lane takes.
        foreach (var e in _c.Net.Edges.Values) e.Now.Empty(); _c.StillHour(Hour, 15); var g = Run(20); float came = 1000 * 20 * Dt; GD.Print("  new, 1000 an hour want the exit: " + Say());
        Check("the ramp takes what its lane carries", MathF.Abs(_ramp[0].Inflow[0] - lets) < 2, $"{_ramp[0].Inflow[0]:0} of {lets:0} an hour"); Check("nobody stands on the ramp", _ramp.All(e => e.Queue[0] < 0.5f), string.Join(" ", _ramp.Select(e => $"{e.Queue[0]:0.00}"))); Check("the ramp is not red", _ramp.All(e => Paint(e, 0, Hour) < 0.85f), string.Join(" ", _ramp.Select(e => Color(Paint(e, 0, Hour)))));
        Check("everybody else waits on the freeway", MathF.Abs(g.ramp + g.line - came) < came * 0.01f, $"{came:0} came, {g.ramp:0} got in, {g.line:0} more wait"); Check("their line is seen on the freeway", _in.Now.Side[0] > 1 && Metres(_in, 0) >= 26, $"{_in.Now.Side[0]:0.0} in the exit lane, {Metres(_in, 0):0} m on the map"); Check("the others drive past", MathF.Abs(g.past - 900 * 20 * Dt) < 900 * 20 * Dt * 0.01f && g.other < 0.5f, $"{g.past:0} of {900 * 20 * Dt:0}, {g.other:0.0} held up"); Check("what gets in comes out behind the ramp", MathF.Abs(_wide.Inflow[0] - lets) < 2, $"{_wide.Inflow[0]:0} an hour");

        // 2. The rush ends: the line goes down at the pace of the ramp, and is gone.
        Demand(300, 900); float before = _in.Now.Waiting(0); g = Run(5); Check("the line drains at the pace of the ramp", MathF.Abs(g.ramp - lets * 5 * Dt) < lets * 5 * Dt * 0.02f && MathF.Abs(g.ramp + g.line - 300 * 5 * Dt) < 5, $"{before:0} waited, {g.ramp:0} got in within an hour, {_in.Now.Waiting(0):0} left"); _c.StillHour(Hour, (int)(before / (lets - 300) / Dt) + 15); Check("nothing stays behind", _in.Now.Waiting(0) < 0.05f && _c.Net.Edges.Values.All(e => e.Now.Side[0] < 0.05f && e.Now.Over[0] < 0.05f), $"{_in.Now.Waiting(0):0.00} waiting, {_c.Net.Edges.Values.Sum(e => e.Now.Side[0]):0.00} in exit lanes"); Check("then the ramp carries what wants to use it", MathF.Abs(_ramp[^1].Inflow[0] - 300) < 3, $"{_ramp[^1].Inflow[0]:0} an hour");

        // 3. Control: an exit with room works as it always did.
        Demand(500, 900); foreach (var e in _c.Net.Edges.Values) e.Now.Empty(); _c.StillHour(Hour, 20); float fill = _in.Fill[0], out1 = _on.Inflow[0], ramp1 = _ramp[^1].Inflow[0]; Check("an exit with room has no line", _in.Now.Waiting(0) < 0.05f && _in.Queue[0] < 0.5f, Say()); Junctions.OldExits = true; foreach (var e in _c.Net.Edges.Values) e.Now.Empty(); _c.StillHour(Hour, 20); Check("and the same numbers as before", MathF.Abs(fill - _in.Fill[0]) < 0.01f && MathF.Abs(out1 - _on.Inflow[0]) < 2 && MathF.Abs(ramp1 - _ramp[^1].Inflow[0]) < 2, $"freeway {fill:0.00} and {_in.Fill[0]:0.00} full, past {out1:0} and {_on.Inflow[0]:0}, ramp {ramp1:0} and {_ramp[^1].Inflow[0]:0}"); Junctions.OldExits = false;

        // 4. Control: a real jam at the far end of the ramp stays on the ramp, is red there, and reaches back to those who want the exit only.
        Demand(600, 900); _ramp[^1].Crash = 5; foreach (var e in _c.Net.Edges.Values) e.Now.Empty(); _c.StillHour(Hour, 40); g = Run(20); GD.Print("  a crash on the last piece of the ramp: " + Say()); Check("a jam further down stands on the ramp", _ramp[^1].Queue[0] > 1 && Paint(_ramp[^1], 0, Hour) >= 0.85f, $"{_ramp[^1].Queue[0]:0.0} waiting there, {Color(Paint(_ramp[^1], 0, Hour))}"); Check("it reaches back to the freeway", _in.Now.Waiting(0) > 1 && _ramp[0].Inflow[0] < 590, $"{_in.Now.Waiting(0):0} waiting, {_ramp[0].Inflow[0]:0} an hour get in"); Check("and the others still drive past", MathF.Abs(g.past - 900 * 20 * Dt) < 900 * 20 * Dt * 0.02f, $"{g.past:0} of {900 * 20 * Dt:0}"); Check("nobody is lost at the exit", MathF.Abs(g.ramp + g.line - 600 * 20 * Dt) < 600 * 20 * Dt * 0.01f, $"{600 * 20 * Dt:0} came, {g.ramp:0} got in, {g.line:0} more wait"); Check("nor on the ramp", MathF.Abs(_wide.Inflow[0] - _ramp[0].Inflow[0]) < 5, $"{_ramp[0].Inflow[0]:0} an hour get in, {_wide.Inflow[0]:0} come out"); _ramp[^1].Crash = 0;
    }

    /// <summary>Control: an ordinary road that goes from three lanes to two has its queue where it always was, and is red.</summary>
    void Narrow()
    {
        _c = Checks.Flat(); SimTest.Road(_c, RoadKind.OneWay3, P(-400, 300), P(0, 300)); SimTest.Road(_c, RoadKind.OneWay, P(0, 300), P(400, 300)); var a = _c.Net.Edges.Values.Where(e => e.T.Kind == RoadKind.OneWay3).OrderByDescending(e => e.B.P.X).FirstOrDefault(); var b = a?.B.Legs.Where(l => l.CanLeave).Select(l => l.E).FirstOrDefault(e => e.T.Kind == RoadKind.OneWay); if (b == null) { Check("the ordinary road could be built", false, $"{_c.Net.Edges.Count} roads"); return; }
        foreach (var e in _c.Net.Edges.Values) for (int w = 0; w < 2; w++) Put(e, w, 0); foreach (var e in _c.Net.Edges.Values) if (e.T.Kind is RoadKind.OneWay3 or RoadKind.OneWay) Put(e, 0, 1800); (float, float, float, float) Now(bool old) { Junctions.OldExits = old; foreach (var e in _c.Net.Edges.Values) e.Now.Empty(); _c.StillHour(Hour, 30); Junctions.OldExits = false; return (a.Queue[0], a.Out[0], a.Fill[0], b.Inflow[0]); }
        var was = Now(true); var now = Now(false); Check("an ordinary road works as before", MathF.Abs(was.Item1 - now.Item1) < 0.1f && MathF.Abs(was.Item2 - now.Item2) < 1 && MathF.Abs(was.Item3 - now.Item3) < 0.01f && MathF.Abs(was.Item4 - now.Item4) < 1,$"queue {now.Item1:0.0} and {was.Item1:0.0}, {now.Item2:0} and {was.Item2:0} an hour, {now.Item3:0.00} and {was.Item3:0.00} full"); Check("and its queue is still red", now.Item1 > 5 && a.Now.Side[0] == 0 && Paint(a, 0, Hour) >= 0.85f, $"{now.Item1:0.0} waiting, {Color(Paint(a, 0, Hour))}");
    }

    // ------------------------------------------------------------ a saved city

    void Saved(string file)
    {
        var inv = System.Globalization.CultureInfo.InvariantCulture; float hour = float.Parse(ShotRig.Arg("hour", "17"), inv); string from = ShotRig.Arg("from", "97"), to = ShotRig.Arg("to", "63"), at = ShotRig.Arg("at"); _c = SaveGame.Load(file); _c.CivicSize = BuildingFactory.CivicSize; _c.Paused = false;
        var all = _c.Net.Nodes.Values.SelectMany(n => Enumerable.Range(0, n.Legs.Length).Where(i => Junctions.Exits(n, i)).SelectMany(i => n.Legs.Where((l, j) => j != i && l.CanLeave && l.E.T.IsRamp && n.May(i, j)).Select(l => (n, arm: n.Legs[i], ramp: Chain(l.E))))).ToList();
        static string Ends(List<RoadEdge> ramp) => string.Join(" / ", ramp[^1].B.Legs.Where(l => l.CanLeave && l.E != ramp[^1] && !string.IsNullOrEmpty(l.E.Name)).Select(l => l.E.Name).Distinct());
        var mine = at != "" ? all.OrderBy(x => x.n.P.DistanceTo(new Vector2(float.Parse(at.Split(',')[0], inv), float.Parse(at.Split(',')[1], inv)))).Take(1).ToList() : all.Where(x => x.arm.E.Name == "Highway " + from && Ends(x.ramp).Split(" / ").Contains("Highway " + to)).OrderByDescending(x => -x.arm.Dir(0).Y).ToList(); // the one that drives south first
        GD.Print($"{_c.Name}: {_c.Population:N0} people, {all.Count} exits from freeways, {mine.Count} from {from} toward {to}"); if (mine.Count == 0) { foreach (var x in all.Where(x => x.arm.E.Name == "Highway " + from)) GD.Print($"  exit of {from} at {x.n.P.Round()}, {x.ramp.Count} pieces, to {Ends(x.ramp)}"); Check("the exit was found", false, "choose one of these with --at x,z"); return; }

        void Show(string when)
        {
            _c.SetHour(hour); _c.WarmUp(); GD.Print($"-- {when}, at {_c.Hour:0.0}");
            foreach (var x in mine)
            {
                var e = x.arm.E; int w = x.arm.Way; float want = Junctions.Flow(x.ramp[0], 0, _c.Hour); GD.Print($"  {e.Name} at {x.n.P.Round()}, driving {(-x.arm.Dir(0)).Round()}: {want:0} an hour want the exit, its lane lets in {Junctions.Entry(x.ramp[0]):0}; {e.Now.Waiting(w):0.0} wait for it");
                var up = e; int uw = w; for (int k = 0; k < 4 && up != null; k++) { Line($"freeway -{k}", up, uw); var n = uw == 0 ? up.A : up.B; var next = n.Legs.Where(l => l.CanArrive && l.E.T.TakesMergeLane && l.E != up).OrderByDescending(l => Junctions.Flow(l.E, l.Way, _c.Hour)).FirstOrDefault(); up = next.E; uw = up == null ? 0 : next.Way; }
                foreach (var l in x.n.Legs.Where(l => l.CanLeave && !l.E.T.IsRamp)) Line("past the exit", l.E, 1 - l.Way); for (int k = 0; k < x.ramp.Count; k++) Line($"ramp {k + 1} of {x.ramp.Count}", x.ramp[k], 0); foreach (var l in x.ramp[^1].B.Legs.Where(l => l.CanLeave && l.E != x.ramp[^1])) Line("behind the ramp", l.E, 1 - l.Way);
            }
            int over = all.Count(x => Junctions.Flow(x.ramp[0], 0, _c.Hour) > Junctions.Entry(x.ramp[0])), red = all.SelectMany(x => x.ramp).Distinct().Count(r => Paint(r, 0, _c.Hour) >= 0.85f), idle = all.SelectMany(x => x.ramp).Distinct().Count(Idle); GD.Print($"  whole city: {over} of {all.Count} exits are wanted by more than they take; {red} pieces of exit ramp are red, {idle} of those without a queue or anything that holds them up; {_c.Net.Edges.Values.Sum(e => e.Queue[0] + e.Queue[1]) * Junctions.Real:0} cars wait on all roads");
        }
        bool Idle(RoadEdge r) => Paint(r, 0, _c.Hour) >= 0.85f && r.Queue[0] * Junctions.Real * Junctions.Room / Math.Max(1, r.CarLanes(0)) < 26 && r.Now.Runs(0, r.CarLanes(0));
        void Line(string what, RoadEdge e, int w) { float v = Paint(e, w, _c.Hour); GD.Print($"    {what,-16} {e.T.Kind,-13} #{e.Id,-6} {e.Length,5:0} m  wanted {Junctions.Flow(e, w, _c.Hour),5:0}/h  in {e.Inflow[w],5:0}/h  out {e.Out[w],5:0}/h  waiting {e.Queue[w],5:0.0} ({e.Now.Side[w]:0.0} for an exit)  full {e.Fill[w]:0.00}  map {v:0.00} {Color(v)}"); }

        Junctions.OldExits = true; for (int i = 0; i < 4; i++) _c.TrafficNow(); Show("old rule"); var red0 = mine[0].ramp.Select(r => Paint(r, 0, _c.Hour)).ToList(); if (red0.All(v => v < 0.85f)) GD.Print("NOTE  the ramp is not red at this hour even by the old rule: try --hour 8 or 16, or --at for another exit");
        Junctions.OldExits = false; Show("new rule, the same trips"); Judge(); for (int i = 0; i < 6; i++) _c.TrafficNow(); Show("new rule, after drivers have chosen again"); Judge();

        void Judge()
        {
            foreach (var x in mine)
            {
                var e = x.arm.E; int w = x.arm.Way; Check("no piece of the ramp is red without a reason on the ramp", !x.ramp.Any(Idle), string.Join(" ", x.ramp.Select(r => Color(Paint(r, 0, _c.Hour))))); Check("no more get in than the lane takes", x.ramp[0].Inflow[0] <= Junctions.Entry(x.ramp[0]) + 1, $"{x.ramp[0].Inflow[0]:0} an hour");
                var jam = x.ramp.FirstOrDefault(r => r.Queue[0] * Junctions.Real * Junctions.Room >= 26); if (jam != null) GD.Print($"NOTE  cars do stand on the ramp, on piece {x.ramp.IndexOf(jam) + 1}: its end lets out {jam.Out[0]:0} an hour, before {jam.B.Control} with {jam.B.Legs.Length} roads");
                // The hour stands still: whoever comes to the exit gets in or waits. The first looks let the upstream junctions settle.
                float h = _c.Hour; _c.StillHour(h, 25); float line = e.Now.Waiting(w), got = 0, came = 0; int i = Array.FindIndex(x.n.Legs, l => l.E == e && l.Way == w), j = Array.FindIndex(x.n.Legs, l => l.E == x.ramp[0]), k = x.n.Legs.Length; float row = 0; for (int q = 0; q < k; q++) if (q != i && x.n.Legs[q].CanLeave && x.n.May(i, q)) row += x.n.Turn[i * k + q]; float share = row > 0.01f ? x.n.Turn[i * k + j] / row : 0;
                bool early = _c.LooksFirst(x.n, w == 0 ? e.A : e.B); /* count the same arrivals the exit worked with, not those of a round later */ for (int s = 0; s < 20; s++) { float had = e.Inflow[w]; _c.StillHour(h, 1); got += x.ramp[0].Inflow[0] * Dt; came += (early ? had : e.Inflow[w]) * share * Dt; } float more = e.Now.Waiting(w) - line; Check("nobody is lost at the exit", MathF.Abs(got + more - came) < Math.Max(3, came * 0.03f), $"{came:0} came in {20 * Dt:0} hours, {got:0} got in, {more:0} more wait"); _c.WarmUp();
            }
            int idle = all.SelectMany(x => x.ramp).Distinct().Count(Idle); Check("no exit ramp in the city is red without a reason", idle == 0, $"{idle} pieces");
        }
    }
}
