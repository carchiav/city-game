using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// A merge lane beside a freeway that crawls: do those in it get in, one each, and does the freeway still move? Eight vehicles wait in the lane, the second is a bus and the fifth a truck; the freeway is full, bumper to bumper, behind
/// leaders who drive at a few metres a second. Every case runs with the rule of 6.1.2 (Life.OldMerge) and with the one of now. --part taper (the lane ends), exit (it ends in an exit they don't take); --pace 2.5 for one speed. From 9 m/s on the freeway flows, one car after the other for as long as the test runs, and those in the lane come one by one, not from a standstill.
/// </summary>
public partial class MergeJam : Node3D
{
    record struct Got(int In, float First, float Last, float Stood, float Ran, int Touch, int Gone, string Bad); const int Many = 8; const float Dt = 0.05f, Secs = 170; int _bad;
    static Vector2 P(float x, float z) => new(4096 + x, 4096 + z); void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }

    public override void _Ready()
    {
        try
        {
            string one = ShotRig.Arg("pace"); foreach (string part in ShotRig.Arg("part", "taper,exit").Split(',')) foreach (float pace in one != "" ? new[] { float.Parse(one, System.Globalization.CultureInfo.InvariantCulture) } : new[] { 1.2f, 2.5f, 5f, 9f, 14f, 20f, 27f })
            {
                var was = Run(part, pace, true); var now = Run(part, pace, false); GD.Print($"-- {part}, freeway at {pace} m/s"); if (now.Bad != null) { Check("the road can be built", false, now.Bad); continue; }
                foreach (var (n, g) in new[] { ("old", was), ("new", now) }) GD.Print($"     {n}: {g.In} of {Many} got in, first after {g.First:0} s, last after {g.Last:0} s, longest anybody stood {g.Stood:0} s; the freeway's own cars {(pace > 6 ? $"passed: {g.Ran:0}" : $"came {g.Ran:0} m")}; touches {g.Touch}, vanished {g.Gone}");
                Check("everybody gets in", now.In == Many, $"{now.In}, old {was.In}"); Check(pace > 6 ? "nobody stands at the end for long" : "nobody stands for ever", now.Stood < (pace > 6 ? 12 : 60), $"{now.Stood:0} s, old {was.Stood:0}"); Check("nobody touches", now.Touch <= was.Touch, $"{now.Touch}, old {was.Touch}"); Check("nobody vanishes", now.Gone == 0, $"{now.Gone}"); Check("the freeway still moves", now.Ran > was.Ran * 0.7f, $"{now.Ran:0}, old {was.Ran:0}");
            }
        }
        catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } finally { Life.OldMerge = false; } GD.Print(_bad == 0 ? "MERGE JAM GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit();
    }

    static string Ramp(City c, float x, bool on)
    {
        var at = P(x, 0); var tie = MergeLane.Tie(at, new Vector2(1, 0), 0, RoadType.Of(RoadKind.Highway), 1, true); var far = P(x + (on ? -260 : 260), 90); var way = on ? PathMaker.Slip(far, null, null, tie.At, tie.Dir, tie) : PathMaker.Slip(tie.At, tie.Dir, tie, far, null, null); if (way == null) return "no way for a ramp";
        var p = c.Planner.Plan(way, RoadType.Of(RoadKind.Ramp), 0, 0, on ? null : at, on ? at : null); if (!p.Ok) return p.Error; if (c.BuildRoad(p) == null) return "not built"; var n = c.Net.NearestNode(at, 3, q => q.Legs.Length > 2); if (n == null) return "no junction"; foreach (var r in City.RampsAt(n).ToArray()) if (c.SetMergeLane(n, r, MergeLane.Auto, false) is { } why) return why; return null;
    }

    Got Run(string part, float pace, bool old)
    {
        var c = Checks.Flat(); c.Free = true; SimTest.Road(c, RoadKind.Highway, P(-900, 0), P(1500, 0)); if ((Ramp(c, 0, true) ?? (part == "exit" ? Ramp(c, 380, false) : null)) is { } bad) return new() { Bad = bad };
        // The freeway piece by piece, from west to east.
        var main = new List<RoadEdge>(); for (var e = c.Net.Nearest(P(-890, 0), 20, out _); e != null && main.Count < 20;) { main.Add(e); var here = e; e = e.B.Legs.Where(l => l.CanLeave && l.E.T.TakesMergeLane && l.E != here).Select(l => l.E).FirstOrDefault(); } int with = main.FindIndex(e => e.Merge(0)); if (with < 0) return new() { Bad = "no merge lane" }; int lastWith = with; while (lastWith + 1 < main.Count && main[lastWith + 1].Merge(0) && !main[lastWith].TaperOut(0)) lastWith++;
        var b = c.PlaceFree(Look.WalkUp, 3, 2, 5, P(-300, -400), MathF.PI / 2, 4, 4, false); b.Homes = 60; b.Capacity = 200; b.Occupancy = 1; b.State = BuildState.Active; c.FinishAll(); c.Speed = 1; c.Paused = false; Life.OldMerge = old; var pr = new PedRenderer(); AddChild(pr); var vr = new VehicleRenderer(); AddChild(vr); var l = new Life(); AddChild(l); l.Init(c, pr, vr); l.Empty = true; int id = 0;
        Car Put(int from, int ln, float s, float v0, VehicleKind kind = VehicleKind.Sedan) { var p = main.Skip(from).ToArray(); var v = l.Put(People.Of(c, b, id++ % 200), new Trip { From = 0, To = 0, Edges = p.Select(x => x.Id).ToArray(), Dirs = new byte[p.Length], Mode = Mode.Car, Purpose = Purpose.Work, Weight = 1 }, kind, 0, s, ln); if (v != null) v.V = v0; return v; }
        float X(Car v) => v.Pos.X - 4096; var end = main[lastWith]; int lanes = end.T.Lanes(0); float stop = end.B.P.X - 4096 - (end.TaperOut(0) ? end.TaperLength : end.CutB); var leaders = new List<Car>(); var own = new List<(Car v, float x)>();
        // The full freeway: the leaders a little past the end of the lane, everybody else behind them.
        bool flow = pace > 6; float apart = flow ? 5 + pace * 1.5f : 8.2f; for (int ln = 0; ln < lanes; ln++) for (float x = stop + 60; x > -860; x -= apart) { int k = main.FindIndex(e => e.A.P.X - 4096 <= x && e.B.P.X - 4096 > x); if (k < 0 || x - (main[k].A.P.X - 4096) < 9 || main[k].B.P.X - 4096 - x < 9 /* not on a joint */) continue; var v = Put(k, ln, x - (main[k].A.P.X - 4096), pace); if (v == null) continue; if (x > stop + 59 && !flow) leaders.Add(v); own.Add((v, x)); }
        var mine = new List<Car>(); float at = stop - 30, more = 0; VehicleKind Kind(int k) => k == 1 ? VehicleKind.Bus : k == 4 ? VehicleKind.BoxTruck : VehicleKind.Sedan; if (!flow) for (int k = 0; k < Many; k++) { var kind = k == 1 ? VehicleKind.Bus : k == 4 ? VehicleKind.BoxTruck : VehicleKind.Sedan; float len = VehicleRenderer.Info(kind).Length; at -= len * 0.5f + 1.5f; int e = main.FindIndex(q => q.A.P.X - 4096 <= at && q.B.P.X - 4096 > at); var v = e < 0 ? null : Put(e, main[e].T.Lanes(0), at - (main[e].A.P.X - 4096), pace, kind); at -= len * 0.5f + 1.5f; if (v == null) return Done(new() { Bad = $"no place for car {k} at {at:0}" }); mine.Add(v); }
        Got Done(Got g) { l.QueueFree(); pr.QueueFree(); vr.QueueFree(); Life.OldMerge = false; return g; }
        var into = new Dictionary<Car, float>(); var passed = new HashSet<Car>(); var still = new Dictionary<Car, float>(); var hit = new HashSet<(Car, Car)>(); float stood = 0; bool tell = ShotRig.Arg("tell") != "" && !old; float said = -9;
        for (float t = 0; t < (flow ? 75 : Secs); t += Dt)
        {
            if (flow)
            {
                foreach (var v in l.Cars) if (!mine.Contains(v)) v.V = Math.Min(v.V, pace); for (int ln = 0; ln < lanes; ln++) { float s0 = 40, free = 1e9f; foreach (var v in l.Cars) if (!v.Gone && v.Lane == ln && X(v) < 0) free = Math.Min(free, X(v)); if (free - (main[0].A.P.X - 4096 + s0) > apart && Put(0, ln, s0, pace) is { } w) own.Add((w, X(w))); }
                if (mine.Count < Many && t >= more && Put(with, main[with].T.Lanes(0), main[with].CutA + 24, pace * 0.8f, Kind(mine.Count)) is { } w2) { mine.Add(w2); more = t + 3.2f; }
            }
            if (flow) foreach (var q in own) if (X(q.v) > stop + 60) passed.Add(q.v); foreach (var v in leaders) v.V = pace; l.Step(Dt, new Vector3(4096 + stop - 60, 14, 4096), new Vector3(4096 + stop, 100, 4196), 1200, 0);
            foreach (var v in mine) { if (into.ContainsKey(v) || v.Gone) continue; if (v.Crossing || v.Edge != 0 && v.Lane < c.Net.Edges[v.Edge].T.Lanes(0) && !v.Between) { into[v] = t; continue; } still[v] = v.V < 0.3f ? still.GetValueOrDefault(v) + Dt : 0; stood = Math.Max(stood, still[v]); }
            if (tell && t - said > 5) { said = t; GD.Print($"      {t:0} s: " + string.Join("  ", mine.Where(v => !into.ContainsKey(v)).Select(v => $"{v.Kind} {X(v):0} lane {v.Lane}>{v.Want} {v.V:0.0}")) + "  | beside: " + string.Join(" ", l.Cars.Where(v => !v.Crossing && !mine.Contains(v) && v.Lane == lanes - 1 && X(v) > stop - 60 && X(v) < stop + 15).OrderByDescending(X).Select(v => $"{X(v):0}({v.V:0.0}{(v.YieldTo != null ? "y" : "")}{(v.Yielded >= 0 ? "d" : "")})"))); }
            if (t < 8) continue; /* some were put down right beside a joint */ var near = l.Cars.Where(v => !v.Gone && X(v) > stop - 260 && X(v) < stop + 60).OrderBy(X).ToList(); for (int i = 0; i < near.Count; i++) for (int j = i + 1; j < near.Count && X(near[j]) - X(near[i]) < 20; j++) { float half = (near[i].Len + near[j].Len) * 0.5f; if (X(near[j]) - X(near[i]) < half - 0.3f && MathF.Abs(near[j].Pos.Z - near[i].Pos.Z) < 1.6f && hit.Add((near[i], near[j])) && tell && hit.Count < 6) GD.Print($"      touch at {t:0.0} s: " + string.Join(" and ", new[] { near[i], near[j] }.Select(v => $"{v.Kind} {X(v):0.0}, side {v.Pos.Z - 4096:0.0}, lane {v.Lane}>{v.Want}, edge {v.Edge}{(v.Crossing ? " joint" : "")}{(v.Between ? " between" : "")}, {v.V:0.0} m/s"))); }
        }
        return Done(new(into.Count, into.Count > 0 ? into.Values.Min() : -1, into.Count > 0 ? into.Values.Max() : -1, stood, flow ? passed.Count : own.Where(q => !q.v.Gone && q.x < stop - 40 && q.x > stop - 300).Select(q => X(q.v) - q.x).DefaultIfEmpty(0).Average(), hit.Count, mine.Count(v => v.Gone && !into.ContainsKey(v)), null));
    }
}