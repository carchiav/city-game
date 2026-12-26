using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Joins the two one-way halves of a diverging diamond to the end of a local road that lies between them, with the road tool as the player holds it: every mode, several gaps, old rule and new. --part angles: strands at an angle, whether they connect and, apart from that, whether asphalt and walkways are whole; joins; cars.</summary>
public partial class DiamondJoin : Node3D
{
    int _bad; static Vector2 Q(float x, float z) => new(4000 + x, 4000 + z);
    public override void _Ready()
    {
        BuildingFactory.Init(); string part = ShotRig.Arg("part", ""); if (part is "" or "angles") try { Angles(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); }
        if (part is "" or "joins") try
        {
            foreach (var local in new[] { RoadKind.Boulevard, RoadKind.Avenue, RoadKind.Road4, RoadKind.Road }) foreach (float gap in new[] { 30f, 45, 70 }) foreach (var mode in new[] { RoadMode.Straight, RoadMode.Curve })
            {
                string old = One(local, gap, mode, true), now = One(local, gap, mode, false); const bool must = true; if (now != "both" && must) _bad++; GD.Print($"{(now == "both" ? "ok  " : must ? "BAD " : "note")} {local}, {gap:0} m apart, {mode}: before: {old};  now: {now}");
            }
        }
        catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); }
        if (part is "" or "cars") try { foreach (var k in new[] { RoadKind.Boulevard, RoadKind.Avenue }) Lasts(k); foreach (bool middle in new[] { false, true }) Through(middle); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); }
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
            Stream(d, way, leave, $"{local}: cars {(leave ? "leave the local road into their strand" : "come off their strand into the local road")}");
        }
        c.Undo(); c.Undo(); Check($"{local}: undo takes both strands away again", Look(c) == before);
    }
    /// <summary>Sends cars along these roads: all of them have to get through, without vanishing or jumping.</summary>
    void Stream(City d, List<(RoadEdge e, byte w)> way, bool leave, string name)
    {
            var h = d.PlaceFree(CityGame.Look.WalkUp, 3, 2, 5, Q(leave ? -700 : 700, -700), 0, 4, 4, false); h.Homes = 60; h.Capacity = 200; h.Occupancy = 1; h.State = BuildState.Active; d.FinishAll(); d.Speed = 1; d.Paused = false; var pr = new PedRenderer(); AddChild(pr); var vr = new VehicleRenderer(); AddChild(vr); var l = new Life(); AddChild(l); l.Init(d, pr, vr); l.Empty = true; int id = 0; var cars = new List<Car>(); var next = new float[4]; var there = new HashSet<Car>(); var lost = new HashSet<Car>(); float side = 0; var last = new Dictionary<Car, Vector3>(); const float Dt = 0.05f; int end = way.Count - 1;
            for (float s = 0; s < 80; s += Dt)
            {
                for (int k = 0; k < way[0].e.T.Lanes(way[0].w); k++) if (s < 30 && s > next[k]) { var v = l.Put(People.Of(d, h, id++ % 200), new Trip { Edges = way.Select(q => q.e.Id).ToArray(), Dirs = way.Select(q => q.w).ToArray(), Mode = Mode.Car, Purpose = Purpose.Work, Weight = 1 }, VehicleKind.Sedan, 0, 30, k); next[k] = s + (v != null ? 3 : 0.5f); if (v != null) { v.V = 9; cars.Add(v); } }
                l.Step(Dt, new Vector3(4000, 14, 4000), new Vector3(4000, 120, 4100), 900, 0); foreach (var v in cars) { if (v.I == end && !v.Crossing && v.S > 40) there.Add(v); if (v.Gone || v.Fade > 0) { if (!there.Contains(v)) lost.Add(v); continue; } if (last.TryGetValue(v, out var p) && !there.Contains(v)) side = Math.Max(side, (v.Pos - p).Length() - v.V * Dt); last[v] = v.Pos; }
            }
            Check(name, cars.Count > 15 && there.Count >= cars.Count - 1 && lost.Count == 0 && side < 0.6f, $"{there.Count} of {cars.Count} got through, {lost.Count} vanished, biggest jump {side:0.00} m"); l.QueueFree(); pr.QueueFree(); vr.QueueFree();
    }

    // ------------------------------------------------------------ strands at an angle, as in the player's picture (4.5): the lower one had no sidewalk around its corner

    static readonly Vector2 Ahead = Curve2.Unit(Mathf.DegToRad(-14)), Beside = Curve2.RightOf(Ahead);
    /// <summary>A local road that ends at Q(0, 0) and one strand each way, out to open ground. leave and arrive: degrees between each strand and the local road. middle: joined at the point where the road ends (OldEnds), like the one in the picture.</summary>
    City Fork(RoadKind local, RoadKind strand, RoadMode mode, float leave, float arrive, bool leaveFirst, bool middle, out RoadNode mid, out string said)
    {
        var c = Checks.Flat(); var view = new RoadView(); AddChild(view); view.Init(c.Net, c.Hf); string word = ""; var t = new RoadTool(c, view, this, (s, _) => word += s + ". ") { Kind = strand, SnapAngle = false, SnapGrid = false, SnapGuides = false }; t.Enter(); RoadPlanner.OldEnds = middle;
        try
        {
            var end = Q(0, 0); SimTest.Road(c, local, end - Ahead * 200, end); var to = end + (Ahead * MathF.Cos(Mathf.DegToRad(leave)) + Beside * MathF.Sin(Mathf.DegToRad(leave))) * 110; var from = end + (Ahead * MathF.Cos(Mathf.DegToRad(arrive)) - Beside * MathF.Sin(Mathf.DegToRad(arrive))) * 110;
            foreach (bool now in new[] { leaveFirst, !leaveFirst }) { t.Mode = now ? mode : RoadMode.Straight; var (a, b) = now ? (end, to) : (from, end); t.Hover(a, false); t.Click(a, true); t.Click(a, false); t.Hover(b, false); t.Click(b, true); t.Click(b, false); t.Cancel(); t.Cancel(); t.Cancel(); }
        }
        finally { RoadPlanner.OldEnds = false; }
        t.Exit(); view.QueueFree(); mid = c.Net.NearestNode(Q(0, 0), 2); said = word; return c;
    }

    void Angles()
    {
        int built = 0; foreach (var local in new[] { RoadKind.Boulevard, RoadKind.Avenue }) foreach (var strand in new[] { RoadKind.OneWay3, RoadKind.OneWay }) foreach (var (leave, arrive) in new[] { (10f, 10f), (22, 8), (8, 22), (38, 12), (12, 38) }) foreach (bool leaveFirst in new[] { true, false }) foreach (var (mode, middle) in new[] { (RoadMode.Straight, false), (RoadMode.Curve, false), (RoadMode.Straight, true) })
        {
            if (local == RoadKind.Boulevard && strand == RoadKind.OneWay) continue; string name = $"{local} into {strand}, {leave:0} and {arrive:0} degrees, {(leaveFirst ? "leaving" : "arriving")} first, {mode}{(middle ? ", from the middle" : "")}"; int bad = _bad; Fork(local, strand, mode, leave, arrive, leaveFirst, middle, out var n, out string said); built++;
            if (Joined(n, middle, name, said)) Seams(n, name); if (_bad == bad) GD.Print("ok   " + name);
        }
        GD.Print($"{built} forks built");
    }
    /// <summary>Whether traffic can use it, whatever it looks like: one road that leaves and one that arrives, both tied to the local road, each in its own half, and no way into a road against its direction.</summary>
    bool Joined(RoadNode n, bool middle, string name, string said)
    {
        void Bad(string s) { _bad++; GD.Print($"BAD  {name}: {s}"); } if (n == null || n.Legs.Length != 3) { Bad($"{n?.Legs.Length ?? 0} roads meet there. {said}"); return false; }
        int main = Array.FindIndex(n.Legs, l => !l.E.T.OneWay), go = Array.FindIndex(n.Legs, l => l.E.T.OneWay && l.E.A == n), come = Array.FindIndex(n.Legs, l => l.E.T.OneWay && l.E.B == n); if (main < 0 || go < 0 || come < 0) { Bad("not one road each way"); return false; }
        if (!n.May(main, go) || !n.Legs[main].CanArrive || !n.Legs[go].CanLeave) Bad("no way out of the local road"); if (!n.May(come, main) || !n.Legs[come].CanArrive || !n.Legs[main].CanLeave) Bad("no way into the local road"); if (n.Legs[go].CanArrive || n.Legs[come].CanLeave) Bad("a one-way road runs both ways");
        if (n.Control == NodeControl.RightOnly) Bad("right turns only"); float a = (n.Legs[go].At(0) - n.P).Dot(Beside), b = (n.Legs[come].At(0) - n.P).Dot(Beside); if (!middle && (a < 5 || b > -5)) Bad($"not in their own halves: {a:0.0} and {b:0.0} m from the middle"); return true;
    }
    /// <summary>Whether it looks whole: asphalt without holes from the local road into both strands, a walkway in one piece around both outer corners and around the tip in between, and none of it on the lanes of the other road.</summary>
    void Seams(RoadNode n, string name)
    {
        void Bad(string s) { _bad++; GD.Print($"BAD  {name}: {s}"); } var L = n.Legs; var m = new RoadBuf(); RoadMesher.Node(m, n); var road = new List<(Vector2 a, Vector2 b, Vector2 c)>(); var walk = new List<(Vector2 a, Vector2 b, Vector2 c)>(); var root = new Dictionary<Vector2I, Vector2I>();
        Vector2I Root(Vector2I k) { while (root.TryGetValue(k, out var up) && up != k) k = up; return k; } static Vector2I Key(Vector2 p) => new((int)MathF.Round(p.X * 100), (int)MathF.Round(p.Y * 100)); static Vector2 At(RoadBuf m, int i) => new(m.P[i].X, m.P[i].Z);
        for (int i = 0; i + 2 < m.I.Count; i += 3)
        {
            int v = m.I[i]; float surf = m.Uv2[v].X; if (m.N[v].Y < 0.9f) continue; var t = (a: At(m, v), b: At(m, m.I[i + 1]), c: At(m, m.I[i + 2])); bool flat = MathF.Abs((t.b - t.a).Cross(t.c - t.a)) < 0.0005f; /* the tip between two strands is small */ if (!flat && surf is RoadMesher.SAsphalt or RoadMesher.SPlain) road.Add(t); if (surf != RoadMesher.SWalk) continue; if (!flat) walk.Add(t);
            foreach (var k in new[] { Key(t.a), Key(t.b), Key(t.c) }) if (!root.ContainsKey(k)) root[k] = k; var r = Root(Key(t.a)); root[Root(Key(t.b))] = r; root[Root(Key(t.c))] = r;
        }
        static bool In((Vector2 a, Vector2 b, Vector2 c) t, Vector2 p) { float x = (t.b - t.a).Cross(p - t.a), y = (t.c - t.b).Cross(p - t.b), z = (t.a - t.c).Cross(p - t.c); const float E = 0.02f; return x >= -E && y >= -E && z >= -E || x <= E && y <= E && z <= E; }
        bool Paved(Vector2 p) => road.Any(t => In(t, p)) || walk.Any(t => In(t, p)); Vector2I? Piece(Vector2 p) { foreach (var t in walk) if (In(t, p)) return Root(Key(t.a)); return null; }
        var main = L.First(l => !l.E.T.OneWay); float ma = main.E.T.Asphalt; int noses = 0; foreach (var l in L.Where(l => l.E.T.OneWay))
        {
            // Every lane from the end of its half of the local road to where the strand begins.
            int side = l.E.A == n ? 1 : -1; float w = l.E.T.Asphalt - 0.3f; int holes = 0; for (int q = 0; q <= 40; q++) for (float x = -w; x <= w; x += 0.4f) { var p0 = n.P - Ahead * (main.Cut - 0.1f) + Beside * (side * (ma + main.E.T.MedianHalf) / 2 + x * (ma - main.E.T.MedianHalf) / 2 / l.E.T.Asphalt); var p1 = l.Off(l.Cut - 0.1f, x); if (!Paved(p0.Lerp(p1, q / 40f))) { holes++; if (ShotRig.Arg("why") != "") { var h = p0.Lerp(p1, q / 40f); float near = 1e9f; foreach (var t in road.Concat(walk)) foreach (var (z0, z1) in new[] { (t.a, t.b), (t.b, t.c), (t.c, t.a) }) { float u = Math.Clamp((h - z0).Dot(z1 - z0) / Math.Max(1e-6f, (z1 - z0).LengthSquared()), 0, 1); near = Math.Min(near, h.DistanceTo(z0 + (z1 - z0) * u)); } GD.Print($"     hole {q} of 40 along, {x:0.0} m aside, {near:0.00} m from pavement"); } } }
            if (holes > 0) Bad($"{holes} holes in the asphalt on the way {(side > 0 ? "out" : "in")}");
        }
        for (int i = 0; i < 3; i++)
        {
            var a = L[i]; var b = L[(i + 1) % 3]; if (!a.E.T.OneWay || !b.E.T.OneWay)
            {
                string which = (a.E.T.OneWay ? a : b).E.A == n ? "leaves" : "arrives"; var from = Piece(a.Off(a.Cut - 0.1f, (a.E.T.Asphalt + a.E.T.Half) * 0.5f)); var to = Piece(b.Off(b.Cut - 0.1f, -(b.E.T.Asphalt + b.E.T.Half) * 0.5f)); if (from == null || to == null) Bad($"the walkway stops at the corner where traffic {which}"); else if (from != to) Bad($"the walkway is in two pieces at the corner where traffic {which}"); bool Own(Leg l) { float s = l.E.C.Closest(a.WalkCorner, out float d), back = l.AtStart ? s : l.E.Length - s; return back >= l.Cut - 0.05f && back < l.E.Length - 1 && d > l.E.T.Asphalt && d < l.E.T.Half; } /* on the walkway of the street itself, just before the junction begins */ if (Piece(a.WalkCorner) == null && !Own(a) && !Own(b)) { float off = 1e9f; foreach (var t in walk) foreach (var (q, z) in new[] { (t.a, t.b), (t.b, t.c), (t.c, t.a) }) { float u = Math.Clamp((a.WalkCorner - q).Dot(z - q) / Math.Max(1e-6f, (z - q).LengthSquared()), 0, 1); off = Math.Min(off, a.WalkCorner.DistanceTo(q + (z - q) * u)); } Bad($"people walk {off:0.00} m beside the walkway at the corner where traffic {which}"); }
                // The corner of the wide road itself has to lie under the walkway or in the strand, not out in the grass.
                var strand = a.E.T.OneWay ? a : b; var tip = main.Off(0, (a.E.T.OneWay ? -1 : 1) * (ma - 0.05f)); // Standing in the junction, the walkway has to come after that corner, never before it.
            bool before = Enumerable.Range(0, 400).Any(q => walk.Any(t => In(t, n.P.Lerp(tip, q / 400f)))), after = Enumerable.Range(0, 1000).Any(q => walk.Any(t => In(t, tip + (tip - n.P).Normalized() * (q * 0.02f)))); strand.E.C.Closest(tip, out float d); if (d > strand.E.T.Asphalt && !walk.Any(t => In(t, tip)) && road.Any(t => In(t, tip)) && (before || !after)) Bad($"asphalt sticks out beyond the walkway at the corner where traffic {which}"); continue;
            }
            if (!RoadNetwork.Nose(n, a, b)) { if (!a.HasFillet) Bad("nothing between the two strands"); continue; } noses++;
            if (Piece(a.WalkCorner) == null) Bad("no tip where the walkways of the two strands meet"); int gaps = 0; for (int q = 0; q <= 60; q++) if (!Paved(n.P.Lerp(a.WalkCorner, q / 60f))) gaps++; if (gaps > 0) Bad($"{gaps} holes between the local road and the tip");
        }
        // The walkways between the two strands stay off each other's lanes, all along.
        if (noses == 0) return; var strands = L.Where(l => l.E.T.OneWay).ToArray(); for (int i = 0; i < 2; i++) { var e = strands[i].E; var o = strands[1 - i].E; var s = new RoadBuf(); RoadMesher.Edge(s, e, RoadMesher.EdgeFlags(e)); int on = 0; for (int v = 0; v < s.Count; v++) { if (s.Uv2[v].X != RoadMesher.SWalk) continue; o.C.Closest(At(s, v), out float d); if (d < o.T.Asphalt - 0.1f) on++; } if (on > 0) Bad($"a walkway lies on the lanes of the other strand at {on} points"); }
    }
    /// <summary>Cars both ways over the shape in the picture: the lower strand at 22 degrees.</summary>
    void Through(bool middle)
    {
        foreach (bool leave in new[] { true, false })
        {
            var c = Fork(RoadKind.Avenue, RoadKind.OneWay3, RoadMode.Straight, 22, 8, true, middle, out var n, out string said); string name = $"Avenue, strand at 22 degrees{(middle ? " from the middle" : "")}: cars {(leave ? "leave" : "arrive")}"; if (!Joined(n, middle, name, said)) continue;
            var main = n.Edges.First(e => !e.T.OneWay); var strand = n.Edges.First(e => e.T.OneWay && (e.A == n) == leave); var way = leave ? new List<(RoadEdge e, byte w)> { (main, (byte)(main.B == n ? 0 : 1)), (strand, 0) } : new List<(RoadEdge e, byte w)> { (strand, 0), (main, (byte)(main.A == n ? 0 : 1)) }; Stream(c, way, leave, name);
        }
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