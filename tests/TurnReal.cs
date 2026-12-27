using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>
/// Cars in a saved city (--city file, --hour 17, --spots n, --first n, --secs n). --part exits: at the busiest freeway exits, who slows down or stands before the ramp although it is free, and why.
/// --part turns: at the busiest junctions, who turns from a lane that does not lead there, who still changes lanes in the last metres, and who waits in the wrong lane.
/// </summary>
public partial class TurnReal : Node3D
{
    Game _g; City _c; int _bad; SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    public override async void _Ready() { try { await All(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "TURNS DONE" : $"{_bad} PROBLEMS"); GetTree().Quit(); }
    async Task All()
    {
        string file = ShotRig.Arg("city"); Life.OldLanes = ShotRig.Arg("old", "0") == "1"; Life.OldBends = ShotRig.Arg("back", "") == "old"; Game.TestCity = () => SaveGame.Load(file); _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); _c = _g.City; while (_c.Current is { } m) _c.Answer(m, 0); _c.Paused = false; _g.HoldHour = float.Parse(ShotRig.Arg("hour", "17")); _c.Speed = 1;
        for (int i = 0; i < 2000 && !_c.Counted; i++) await Frame(); if (ShotRig.Arg("part", "exits") == "exits") await Exits(); else await Turns();
    }
    int N(string a, string or) => int.Parse(ShotRig.Arg(a, or));
    async Task Look(RoadNode n, Action<float> each)
    {
        _g.Rig.Focus = new Vector3(n.P.X, _c.Hf.Sample(n.P.X, n.P.Y), n.P.Y); _g.Rig.Dist = 170; _g.Rig.Pitch = 1; _g.Rig.Yaw = 0.3f; _g.Rig.Jump();
        double secs = N("secs", "12"); for (double t = 0; t < secs + 2; t += Math.Min(0.1, GetProcessDeltaTime())) { await Frame(); while (_c.Current is { } m) _c.Answer(m, 0); if (_c.Paused) _c.Paused = false; if (t > 2) each((float)Math.Min(0.1, GetProcessDeltaTime())); }
    }
    async Task Exits()
    {
        var all = _c.Net.Nodes.Values.Where(n => n.Legs.Any(l => l.E.T.IsRamp && l.CanLeave && !l.CanArrive) && n.Legs.Any(l => l.E.T.TakesMergeLane && l.CanArrive)).Select(n => (n, r: n.Legs.First(l => l.E.T.IsRamp && l.CanLeave && !l.CanArrive))).OrderByDescending(x => x.r.E.TotalCars).ToList(); GD.Print($"{all.Count} exits"); float lost = 0; int took = 0;
        foreach (var (n, r) in all.Skip(N("first", "0")).Take(N("spots", "4")))
        {
            var why = new Dictionary<string, float>(); var into = new HashSet<Car>(); float time = 0; string sample = null; await Look(n, dt =>
            {
                time += dt; foreach (var v in _g.Life.Cars)
                {
                    if (v.Gone || v.Fade > 0 || v.I + 1 >= v.T.Edges.Length || v.T.Edges[v.I + 1] != r.E.Id) continue; if (v.Crossing) { if (v.Node == n) into.Add(v); continue; } if (!_c.Net.Edges.TryGetValue(v.Edge, out var e)) continue; float left = e.Length - v.S; if (left > 90 || v.V > 5) continue;
                    var ahead = _g.Life.Cars.Where(o => !o.Gone && !o.Crossing && o.Edge == r.E.Id).ToList(); float free = ahead.Count == 0 ? r.E.Length : ahead.Min(o => o.Tail); int slow = ahead.Count(o => o.V < 1); string k = $"for {v.For} why {v.Why} free>{(free > 20 ? 20 : free > 10 ? 10 : 0)}"; why[k] = why.GetValueOrDefault(k) + dt; if (v.For == 7 && free > 12) { lost += dt; sample ??= $"left {left:0} v {v.V:0.0} lane {v.Lane}->{v.Want}, ramp {r.E.Length:0} m has {ahead.Count} ({slow} stand), nearest {free:0} m in, by {(v.By == null ? "-" : $"{v.By.Edge} crossing {v.By.Crossing}")}"; }
                }
            });
            took += into.Count; GD.Print($"   ({n.P.X:0},{n.P.Y:0}) {n.Shape} {n.Control} {n.Legs.Length} arms, ramp {r.E.Length:0} m: {into.Count} left in {time:0} s; slow before it: {string.Join(", ", why.OrderByDescending(x => x.Value).Take(5).Select(x => $"{x.Key}: {x.Value:0.0} s"))}{(sample != null ? "\n        " + sample : "")}");
        }
        GD.Print($"TOTAL {took} cars took an exit; {lost:0.0} car seconds stopped by the junction with 12 m or more free on the ramp");
    }
    async Task Turns()
    {
        int backs = 0, wideBacks = 0, bad = 0, late = 0, turns = 0, shifts = 0; float waits = 0; var all = _c.Net.Nodes.Values.Where(n => n.Shape == JunctionShape.Junction && n.Legs.Length > 2 && n.Legs.Any(l => l.CanArrive && !l.E.T.Fast && l.E.T.Lanes(l.Way) > 1) && !n.Legs.Any(l => Junctions.Ring(l.E))).OrderByDescending(n => n.Legs.Sum(l => l.E.TotalCars)).ToList(); GD.Print($"{all.Count} junctions with more than one lane");
        foreach (var n in all.Skip(N("first", "0")).Take(N("spots", "4")))
        {
            var was = new Dictionary<Car, (bool crossing, int lane, int edge)>(); int w0 = bad, t0 = turns; var where = new Dictionary<string, int>(); await Look(n, dt =>
            {
                foreach (var v in _g.Life.Cars)
                {
                    if (v.Gone || v.Line != null || v.Fire != null || v.Off || v.Loop != null || !_c.Net.Edges.TryGetValue(v.Edge, out var e) || e.T.Fast || Junctions.Ring(e) || e.T.IsRamp || e.T.Lanes(v.Way) + (Lanes.Pocket(e, v.Way) ? 1 : 0) < 2) { was.Remove(v); continue; } var end = v.Way == 0 ? e.B : e.A; if (end.Legs.Length < 3) { was.Remove(v); continue; }
                    if (was.TryGetValue(v, out var b0) && b0.edge == v.Edge && v.Crossing && !b0.crossing && v.From >= 0 && v.From == v.To) { backs++; if (v.Lane != (Lanes.Pocket(e, v.Way) ? -1 : 0)) wideBacks++; } if (was.TryGetValue(v, out var b) && b.edge == v.Edge)
                    {
                        if (v.Crossing && !b.crossing && MathF.Abs(v.Turn) > 0.6f && v.Turn > -3) { turns++; int first = Lanes.Pocket(e, v.Way) ? -1 : 0, lane = v.Lane; bool wrong = end.Linked(v.From) ? (LaneRules.LanesTo(end, v.From, v.To) >> (lane + 1) & 1) == 0 : v.Turn > 0 ? lane < e.CarLanes(v.Way) - 1 : lane > 0 || lane != first && v.Want == first; if (wrong) { bad++; string k = $"{e.T.Kind} {(v.Turn > 0 ? "right" : "left")} from {lane} of {e.T.Lanes(v.Way)}{(first < 0 ? "+turn lane" : "")}, {(e.Length < 60 ? "short" : "long")} block"; where[k] = where.GetValueOrDefault(k) + 1; } }
                        if (v.Crossing && !b.crossing && v.Lane < 0 && MathF.Abs(v.Turn) <= 0.6f && !end.Linked(v.From)) { bad++; string k = $"{e.T.Kind} straight on from the turn lane"; where[k] = where.GetValueOrDefault(k) + 1; }
                        if (!v.Crossing && v.Lane != b.lane) { shifts++; if (e.Length - end.Legs.First(l => l.E == e && l.Way == v.Way).Cut - v.Nose < 6) late++; }
                    }
                    if (!v.Crossing && v.Lane != v.Want && v.V < 0.3f) waits += dt; was[v] = (v.Crossing, v.Lane, v.Edge);
                }
            });
            GD.Print($"   ({n.P.X:0},{n.P.Y:0}) {turns - t0} turns, {bad - w0} from a wrong lane: {string.Join("; ", where.OrderByDescending(x => x.Value).Take(4).Select(x => $"{x.Value} x {x.Key}"))}");
        }
        GD.Print($"{(wideBacks > 0 ? "BAD " : "ok  ")} {backs} turned back, {wideBacks} of them not from the lane beside the median"); if (wideBacks > 0) _bad++; GD.Print($"TOTAL {turns} turns, {bad} from a wrong lane ({100f * bad /Math.Max(1, turns):0.0}%); {shifts} lane changes, {late} in the last 6 m; {waits:0} car seconds standing in a wrong lane; {_g.Life.Cars.Count} cars, gave up {_g.Life.Rerouted}");
    }
}
