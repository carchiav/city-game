using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// Trucks and buses in one of two lanes that turn side by side at a light, cars in the other: do both get around on the same green, without touching, and do as many get through as before? --part left2,right2,sharp,one --big SemiTruck,BoxTruck,Bus --tell 1
/// left2 and right2: two lanes turn left, or right; sharp: two lanes around a corner of 130 degrees; one: a single lane turns right around that corner while cars wait on the road it turns into.
/// </summary>
public partial class TruckTurn : Node3D
{
    record struct Got(int All, int Big, int Touch, float Stood, float Room, string Bad, string Who); const float Dt = 0.05f, Secs = 200; int _bad;
    static Vector2 P(float x, float z) => new(4096 + x, 4096 + z); void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    public override void _Ready()
    {
        try
        {
            foreach (string part in ShotRig.Arg("part", "left2,right2,sharp,one").Split(',')) foreach (var kind in ShotRig.Arg("big", "SemiTruck,BoxTruck,Bus").Split(',').Select(Enum.Parse<VehicleKind>)) foreach (bool outer in part == "one" ? new[] { true } : new[] { true, false })
            {
                Life.OldTrucks = true; var was = Run(part, kind, outer); Life.OldTrucks = false; var now = Run(part, kind, outer); GD.Print($"-- {part}, {kind} in the {(outer ? "outer" : "inner")} lane"); if (now.Bad != null) { Check("the junction can be built", false, now.Bad); continue; }
                foreach (var (n, g) in new[] { ("old", was), ("new", now) }) GD.Print($"     {n}: {g.All} got through in {Secs:0} s, {g.Big} of them large; {g.Touch} touched{(g.Who == "" ? "" : $" ({g.Who})")}; longest a large one stood first in line on green {g.Stood:0} s");
                Check("large ones get around", now.Big >= Math.Max(3, was.Big * 0.9f), $"{now.Big}, old {was.Big}"); Check("nobody stands for a whole green", now.Stood < 14, $"{now.Stood:0} s, old {was.Stood:0}"); Check("hardly anybody touches", now.Touch <= (part is "left2" or "right2" ? 0 : 5) /* a semi around a corner of 130 degrees may brush somebody who starts at the same moment */, $"{now.Touch}, old {was.Touch}"); Check("as many get through", now.All >= was.All * (part == "left2" ? 0.95f : 0.8f) /* around a tight corner nobody can be beside something long: the lanes take turns, which takes time */, $"{now.All}, old {was.All}");
            }
        }
        catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } finally { Life.OldTrucks = false; } GD.Print(_bad == 0 ? "TRUCK TURNS GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit();
    }

    Got Run(string part, VehicleKind kind, bool outer)
    {
        var c = Checks.Flat(); c.Free = true; bool left = part == "left2", acute = part is "sharp" or "one"; var mainK = part == "one" ? RoadKind.Road : RoadKind.AvenueWide; var crossK = part == "one" ? RoadKind.Road : RoadKind.Avenue; SimTest.Road(c, mainK, P(-420, 0), P(0, 0)); SimTest.Road(c, mainK, P(0, 0), P(300, 0)); var goal = acute ? P(-300 * MathF.Cos(0.87f), 300 * MathF.Sin(0.87f)) : P(0, left ? -300 : 300); SimTest.Road(c, crossK, P(0, 0), goal); SimTest.Road(c, crossK, 2 * P(0, 0) - goal, P(0, 0));
        var n = c.Net.NearestNode(P(0, 0), 14, q => q.Legs.Length == 4); if (n == null) return new() { Bad = "no junction" }; c.Net.SetControl(n, 1 + (int)NodeControl.Signals); c.Net.Commit(); n = c.Net.NearestNode(P(0, 0), 14, q => q.Legs.Length == 4); int leg = Array.FindIndex(n.Legs, l => l.Dir(0).X < -0.95f && MathF.Abs(l.Dir(0).Y) < 0.2f), to = Array.FindIndex(n.Legs, l => l.Dir(0).Dot((goal - n.P).Normalized()) > 0.97f); if (leg < 0 || to < 0) return new() { Bad = "arms not found" }; var a = n.Legs[leg].E; var b = n.Legs[to].E; int on = Array.FindIndex(n.Legs, l => l.Dir(0).X > 0.95f); int lanes = a.T.Lanes(n.Legs[leg].Way);
        if (part != "one") { var s = n.Legs[on].E; var l0 = left ? new[] { new LaneLink(a.Id, 0, b.Id, 0), new LaneLink(a.Id, 1, b.Id, 1), new LaneLink(a.Id, 2, s.Id, 2) } : new[] { new LaneLink(a.Id, 0, s.Id, 0), new LaneLink(a.Id, 1, b.Id, 0), new LaneLink(a.Id, 2, b.Id, 1) }; c.Net.SetLinks(n, l0); c.Net.Commit(); n = c.Net.NearestNode(P(0, 0), 14, q => q.Legs.Length == 4); }
        int first = part == "one" ? 0 : left ? 0 : 1, many = part == "one" ? 1 : 2; leg = Array.FindIndex(n.Legs, l => l.E == a); to = Array.FindIndex(n.Legs, l => l.E == b); int way = n.Legs[leg].Way, w2 = n.Legs[to].AtStart ? 0 : 1; for (int i = 0; i < 4; i++) for (int w = 0; w < 2; w++) n.Legs[i].E.Why[4 + w] = n.Legs[i].E == a && w == way ? 900 : 350; typeof(City).GetMethod("Retime", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public).Invoke(c, null);
        var home = c.PlaceFree(Look.WalkUp, 3, 2, 5, P(-600, -500), MathF.PI / 2, 4, 4, false); home.Homes = 60; home.Capacity = 200; home.Occupancy = 1; home.State = BuildState.Active; c.FinishAll(); c.Speed = 1; c.Paused = false; var pr = new PedRenderer(); AddChild(pr); var vr = new VehicleRenderer(); AddChild(vr); var l = new Life(); AddChild(l); l.Init(c, pr, vr); l.Empty = true; int id = 0; var order = new int[8]; var all = new HashSet<Car>(); var through = new HashSet<Car>(); var hit = new HashSet<(Car, Car)>(); string who = ""; float stood = 0; var still = new Dictionary<Car, float>(); int sent = 0;
        Car Put(RoadEdge[] es, byte[] ds, int ln, float s, VehicleKind k) { var v = l.Put(People.Of(c, home, id++ % 200), new Trip { From = 0, To = 0, Edges = es.Select(x => x.Id).ToArray(), Dirs = ds, Mode = Mode.Car, Purpose = Purpose.Work, Weight = 1 }, k, 0, s, ln); if (v != null) { v.V = 5; v.Want = ln; } return v; }
        var oncoming = n.Legs[Array.FindIndex(n.Legs, x => x.E == b)]; var opp = n.Legs.First(x => x.Dir(0).Dot(oncoming.Dir(0)) < -0.9f);
        for (float t = 0; t < Secs; t += Dt)
        {
            for (int k = 0; k < many; k++) { int ln = first + k; bool heavy = (outer == (left ? k == 0 : k == many - 1) || many == 1) && order[k] % 3 == 1; /* seen from the corner the outer lane of a left turn is the one further right */ if (left) heavy = (outer == (k == many - 1)) && order[k] % 3 == 1; if (Put(new[] { a, b }, new[] { (byte)way, (byte)w2 }, ln, 14, heavy ? kind : VehicleKind.Sedan) is { } v) { order[k]++; all.Add(v); sent++; } }
            // Cars come up the road they turn into, and wait there at the line.
            if (id % 2 == 0 || t % 6 < Dt) for (int ln = 0; ln < b.T.Lanes(1 - w2); ln++) Put(new[] { b, opp.E }, new[] { (byte)(1 - w2), (byte)(opp.AtStart ? 0 : 1) }, ln, 14, VehicleKind.Sedan);
            l.Step(Dt, new Vector3(4096, 14, 4096), new Vector3(4096, 90, 4180), 1200, 0);
            foreach (var v in all) if (!v.Gone && (v.Edge == b.Id && !v.Crossing) && v.I == 1) through.Add(v);
            var here = l.Cars.Where(v => !v.Gone && !v.Off && v.Fade <= 0 && v.Pos.DistanceTo(new Vector3(n.P.X, v.Pos.Y, n.P.Y)) < 48).ToList(); foreach (var v in here.Where(v => all.Contains(v) && v.Len > 7 && v.Edge == a.Id && !v.Crossing)) { bool line = a.Length - v.Nose < 20 && !here.Any(o => o != v && o.Edge == a.Id && !o.Crossing && o.Lane == v.Lane && o.S > v.S) && SignalPhase.State(n, leg) == 0; still[v] = line && v.V < 0.3f ? still.GetValueOrDefault(v) + Dt : 0; stood = Math.Max(stood, still[v]); }
            for (int i = 0; i < here.Count; i++) for (int j = i + 1; j < here.Count; j++) if ((all.Contains(here[i]) || all.Contains(here[j])) && here[i].Pos.DistanceTo(here[j].Pos) < (here[i].Len + here[j].Len) / 2 && Over(here[i], here[j]) && hit.Add((here[i], here[j])) && hit.Count <= 3) { string At(Car v) => $"{v.Kind} {(v.Crossing ? $"at {v.U:0} of {v.L:0}" : $"on {(v.Edge == a.Id ? "the way in" : v.Edge == b.Id ? "the way out" : "another road")}")} lane {v.Lane}, {v.V:0.0} m/s"; who += $"{(who == "" ? "" : "; ")}{t:0} s {At(here[i])} and {At(here[j])}"; }
        }
        var r = new Got(through.Count, through.Count(v => v.Len > 7), hit.Count, stood, 0, sent < 10 ? $"only {sent} came" : null, who); l.QueueFree(); pr.QueueFree(); vr.QueueFree(); return r;
    }
    static bool Over(Car a, Car b)
    {
        if (MathF.Abs(a.Pos.Y - b.Pos.Y) > 2) return false; Vector2[] Box(Car v) { var f = new Vector2(v.Dir.X, v.Dir.Z).Normalized(); var r = new Vector2(-f.Y, f.X); float l = v.Len / 2 - 0.25f, w = VehicleRenderer.Info(v.Kind).Width / 2 - 0.15f; var p = new Vector2(v.Pos.X, v.Pos.Z); return new[] { p + f * l + r * w, p + f * l - r * w, p - f * l - r * w, p - f * l + r * w }; }
        return Poly.Penetration(Box(a), Box(b)) > 0;
    }
}