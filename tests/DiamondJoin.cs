using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Joins the two one-way halves of a diverging diamond to the end of a local road that lies between them, with the road tool as the player holds it: every mode, several gaps, old rule and new.</summary>
public partial class DiamondJoin : Node3D
{
    int _bad; static Vector2 Q(float x, float z) => new(4000 + x, 4000 + z);
    public override void _Ready()
    {
        try
        {
            BuildingFactory.Init(); foreach (var local in new[] { RoadKind.Boulevard, RoadKind.Avenue, RoadKind.Road4, RoadKind.Road }) foreach (float gap in new[] { 30f, 45, 70 }) foreach (var mode in new[] { RoadMode.Straight, RoadMode.Curve })
            {
                string old = One(local, gap, mode, true), now = One(local, gap, mode, false); const bool must = true; if (now != "both" && must) _bad++; GD.Print($"{(now == "both" ? "ok  " : must ? "BAD " : "note")} {local}, {gap:0} m apart, {mode}: before: {old};  now: {now}");
            }
        }
        catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); }
        try { foreach (var k in new[] { RoadKind.Boulevard, RoadKind.Avenue }) Lasts(k); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); }
        GD.Print(_bad == 0 ? "DIAMOND JOINS" : $"{_bad} PROBLEMS"); GetTree().Quit();
    }
    void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    /// <summary>Drawn, saved, opened again, undone; and a stream of cars both ways.</summary>
    void Lasts(RoadKind local)
    {
        var c = Checks.Flat(); var view = new RoadView(); AddChild(view); view.Init(c.Net, c.Hf); var t = new RoadTool(c, view, this, (_, _) => { }) { Kind = RoadKind.OneWay3, Mode = RoadMode.Curve }; t.Enter(); SimTest.Road(c, local, Q(0, 200), Q(0, 0)); SimTest.Road(c, RoadKind.OneWay3, Q(18, -45), Q(18, -205)); SimTest.Road(c, RoadKind.OneWay3, Q(-18, -205), Q(-18, -45));
        string Look(City q) => string.Join(" ", q.Net.Edges.Values.Select(e => $"{e.T.Kind}:{e.C.A.X:0.0},{e.C.A.Y:0.0}>{e.C.B.X:0.0},{e.C.B.Y:0.0}@{e.A.P.X:0.0},{e.A.P.Y:0.0}>{e.B.P.X:0.0},{e.B.P.Y:0.0}").OrderBy(s => s)); string before = Look(c);
        foreach (var (a, b) in new[] { (Q(0, 0), Q(18, -45)), (Q(-18, -45), Q(0, 0)) }) { t.Hover(a, false); t.Click(a, true); t.Click(a, false); t.Hover(b, false); t.Click(b, true); t.Click(b, false); t.Cancel(); t.Cancel(); } t.Exit(); view.QueueFree();
        var mid = c.Net.NearestNode(Q(0, 0), 2); var beside = mid.Edges.Where(e => e.T.OneWay).Select(e => (e.A == mid ? e.C.A : e.C.B).X - mid.P.X).OrderBy(q => q).ToList(); Check($"{local}: each strand ends in its own half", beside.Count == 2 && beside[0] < -5 && beside[1] > 5, string.Join(" and ", beside.Select(q => $"{q:0.0} m")));
        string drawn = Look(c), name = "Diamond test"; SaveGame.Save(c, name).Wait(); string file = System.IO.Path.Combine(SaveGame.Dir, name + ".city"); var d = SaveGame.Load(file); System.IO.File.Delete(file); d.CivicSize = BuildingFactory.CivicSize; d.Prepare(); Check($"{local}: the same after saving and opening", Look(d) == drawn);
        foreach (bool leave in new[] { true, false })
        {
            var way = new List<(RoadEdge e, byte w)>(); { var at = d.Net.NearestNode(leave ? Q(0, 200) : Q(-18, -205), 5); RoadEdge from = null; while (at.Edges.FirstOrDefault(e => e != from && (!e.T.OneWay || e.A == at)) is { } e) { way.Add((e, (byte)(e.A == at ? 0 : 1))); at = e.A == at ? e.B : e.A; from = e; if (!e.T.OneWay && !leave) break; } }
            var h = d.PlaceFree(CityGame.Look.WalkUp, 3, 2, 5, Q(leave ? -700 : 700, -700), 0, 4, 4, false); h.Homes = 60; h.Capacity = 200; h.Occupancy = 1; h.State = BuildState.Active; d.FinishAll(); d.Speed = 1; d.Paused = false; var pr = new PedRenderer(); AddChild(pr); var vr = new VehicleRenderer(); AddChild(vr); var l = new Life(); AddChild(l); l.Init(d, pr, vr); l.Empty = true; int id = 0; var cars = new List<Car>(); var next = new float[4]; var there = new HashSet<Car>(); var lost = new HashSet<Car>(); float side = 0; var last = new Dictionary<Car, Vector3>(); const float Dt = 0.05f; int end = way.Count - 1;
            for (float s = 0; s < 80; s += Dt)
            {
                for (int k = 0; k < way[0].e.T.Lanes(way[0].w); k++) if (s < 30 && s > next[k]) { var v = l.Put(People.Of(d, h, id++ % 200), new Trip { Edges = way.Select(q => q.e.Id).ToArray(), Dirs = way.Select(q => q.w).ToArray(), Mode = Mode.Car, Purpose = Purpose.Work, Weight = 1 }, VehicleKind.Sedan, 0, 30, k); next[k] = s + (v != null ? 3 : 0.5f); if (v != null) { v.V = 9; cars.Add(v); } }
                l.Step(Dt, new Vector3(4000, 14, 4000), new Vector3(4000, 120, 4100), 900, 0); foreach (var v in cars) { if (v.I == end && !v.Crossing && v.S > 40) there.Add(v); if (v.Gone || v.Fade > 0) { if (!there.Contains(v)) lost.Add(v); continue; } if (last.TryGetValue(v, out var p) && !there.Contains(v)) side = Math.Max(side, (v.Pos - p).Length() - v.V * Dt); last[v] = v.Pos; }
            }
            Check($"{local}: cars {(leave ? "leave the local road into their strand" : "come off their strand into the local road")}", cars.Count > 15 && there.Count >= cars.Count - 1 && lost.Count == 0 && side < 0.6f, $"{there.Count} of {cars.Count} got through, {lost.Count} vanished, biggest jump {side:0.00} m"); l.QueueFree(); pr.QueueFree(); vr.QueueFree();
        }
        c.Undo(); c.Undo(); Check($"{local}: undo takes both strands away again", Look(c) == before);
    }
    /// <summary>Along the one-way pieces from the local road to where the strand begins.</summary>
    static bool Follow(RoadNode n, Vector2 to, bool leave) { for (int i = 0; i < 9; i++) { if (MathF.Abs(n.P.X - to.X) < 1.5f && n.P.Y < to.Y + 1.5f) return true; /* a corner may have been rounded, further along the strand */ var e = n.Edges.FirstOrDefault(q => q.T.OneWay && (leave ? q.A : q.B) == n); if (e == null) return false; n = leave ? e.B : e.A; } return false; }
    string One(RoadKind local, float gap, RoadMode mode, bool old)
    {
        RoadPlanner.OldEnds = old; var c = Checks.Flat(); var view = new RoadView(); AddChild(view); view.Init(c.Net, c.Hf); string said = ""; var t = new RoadTool(c, view, this, (s, _) => said = s); t.Enter();
        SimTest.Road(c, local, Q(0, 200), Q(0, 0)); SimTest.Road(c, RoadKind.OneWay3, Q(18, -gap), Q(18, -gap - 160)); SimTest.Road(c, RoadKind.OneWay3, Q(-18, -gap - 160), Q(-18, -gap)); int n0 = c.Net.Edges.Count;
        t.Kind = RoadKind.OneWay3; t.Mode = mode; int done = 0; string why = "";
        foreach (var (a, b) in new[] { (Q(0, 0), Q(18, -gap)), (Q(-18, -gap), Q(0, 0)) }) { said = ""; t.Hover(a, false); t.Click(a, true); t.Click(a, false); t.Hover(b, false); int e0 = c.Net.Edges.Count; t.Click(b, true); t.Click(b, false); if (c.Net.Edges.Count > e0) done++; else why += (why == "" ? "" : " / ") + said; t.Cancel(); t.Cancel(); t.Cancel(); }
        // Both one-way roads hang on the local road, and a car gets through both ways.
        if (done == 2) { var mid = c.Net.NearestNode(Q(0, 0), 2); int legs = mid?.Legs.Length ?? 0; if (legs != 3) why = $"{legs} roads meet there"; else if (!Follow(mid, Q(18, -gap), true)) why = "no way out"; else if (!Follow(mid, Q(-18, -gap), false)) why = "no way in"; }
        t.Exit(); view.QueueFree(); RoadPlanner.OldEnds = false; return done == 2 && why == "" ? "both" : $"{done} of 2, {why}";
    }
}