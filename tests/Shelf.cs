using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>Draws the ready-made layouts on flat land with the game's own tools and writes them to src/Core/layouts.txt (--write 1). Then copies and builds each again, turned and on real land, and checks that nothing is lost.</summary>
public partial class Shelf : Node3D
{
    Game _g; City _c; int _bad; string _dir; void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); async Task Wait(double s) { for (double t = 0; t < s; t += GetProcessDeltaTime()) await Frame(); }
    static City Flat() { var c = City.Founded(Difficulty.Relaxed, 4); c.Free = true; c.ChapterDay = 1; for (int i = 0; i < c.Hf.H.Length; i++) c.Hf.H[i] = 14; return c; }
    void Lay(RoadKind k, Vector2 a, Vector2 b, float ea = 0, float eb = 0) => Lay(k, new() { Curve2.Line(a, b) }, ea, eb);
    void Lay(RoadKind k, List<Curve2> l, float ea = 0, float eb = 0) { bool r = _c.Planner.RoundCorners; _c.Planner.RoundCorners = false; var p = _c.Planner.Plan(l, RoadType.Of(k), ea, eb); _c.Planner.RoundCorners = r; if (!p.Ok || _c.BuildRoad(p) == null) Check($"{k} from {l[0].A} to {l[^1].B}", false, p.Error); }
    void Slip(Vector2 a, Vector2 b, float merge) { var t = _g.RoadT; t.Exit(); t.Kind = RoadKind.Ramp; t.Mode = RoadMode.Straight; t.Elevation = 0; t.MergeSize = merge; int n = _c.Net.Edges.Values.Count(e => e.T.Kind == RoadKind.Ramp); t.Hover(a, false); t.Click(a, true); t.Click(a, false); t.Hover(b, false); GD.Print($"      ramp {a - new Vector2(W.Size / 2, W.Size / 2)} to {b - new Vector2(W.Size / 2, W.Size / 2)}: starts at {(_c.Net.NearestNode(a, 8) is { } na ? "a junction of " + string.Join(",", na.Legs.Select(l => l.E.T.Kind)) : "a road")}, " + string.Join(" | ", t.Preview?.Select(c => $"{(c.IsArc ? $"R{c.R:0} {c.Sweep * 57.3f:0}" : "line")} {c.Length:0}m from dir {c.Dir(0).X:0.00},{c.Dir(0).Y:0.00}") ?? Array.Empty<string>())); t.Click(b, true); t.Click(b, false); if (_c.Net.Edges.Values.Count(e => e.T.Kind == RoadKind.Ramp) <= n) Check($"ramp from {a} to {b}", false, t.Hint); t.Exit(); }
    void Zoned(Vector2 mid, float r, Func<Vector2, Zone> z) { foreach (var g in _c.Zones.CellsIn(new Rect2(mid, Vector2.Zero).Grow(r)).ToList().GroupBy(c => z(c.C - mid))) if (g.Key != Zone.None) _c.PaintZone(g.ToList(), g.Key); }
    void Park(Look l, Vector2 p) { var pl = _c.PlanCivic(CivicDef.Of(l), p); if (pl.Error != null) Check("a " + l, false, pl.Error); else _c.PlaceCivic(pl); }

    void Diamond(Vector2 o, bool rings)
    {
        float g = RoadType.Of(RoadKind.Highway).Half + 4; var e = new Vector2(0, g); Lay(RoadKind.Highway, o + new Vector2(-520, g), o + new Vector2(520, g)); Lay(RoadKind.Highway, o + new Vector2(520, -g), o + new Vector2(-520, -g)); Lay(RoadKind.Road4, o + new Vector2(0, -300), o + new Vector2(0, -60), 0, 7.5f); Lay(RoadKind.Road4, o + new Vector2(0, -60), o + new Vector2(0, 60), 7.5f, 7.5f); Lay(RoadKind.Road4, o + new Vector2(0, 60), o + new Vector2(0, 300), 7.5f, 0);
        float y = 190; if (rings) { foreach (float s in new[] { -1f, 1f }) { float r = _c.FitRoundabout(o + new Vector2(0, y * s), 28, out var why); if (why != null) Check("roundabout", false, why); else _c.BuildRoundabout(o + new Vector2(0, y * s), r); } }
        var hub = new Vector2(0, y); var side = rings ? new Vector2(28, 0) : Vector2.Zero; Slip(o + new Vector2(-290, 0) + e, o + hub - side, 200); Slip(o + hub + side, o + new Vector2(290, 0) + e, 200); Slip(o + new Vector2(290, 0) - e, o - hub + side, 200); Slip(o - hub - side, o + new Vector2(-290, 0) - e, 200);
    }
    // ------------------------------------------------------------ interchanges between highways
    /// <summary>How far beside the middle of a highway a ramp with a merge lane runs.</summary>
    static float Beside => MergeLane.Tie(Vector2.Zero, new Vector2(1, 0), 0, RoadType.Of(RoadKind.Highway), 1, true).At.Y;
    /// <summary>A ramp along these curves. At from and to (points in the middle of a highway) it gets a merge lane.</summary>
    void Bow(List<Curve2> l, Vector2? from, Vector2? to, float merge, float ea = 0, float eb = 0)
    {
        _c.BeginGroup("upgrade"); bool r = _c.Planner.RoundCorners; _c.Planner.RoundCorners = false; var p = _c.Planner.Plan(l, RoadType.Of(RoadKind.Ramp), ea, eb, from, to); _c.Planner.RoundCorners = r; var made = p.Ok ? _c.BuildRoad(p) : null; if (made == null) Check($"ramp from {l[0].A} to {l[^1].B}", false, p.Error);
        else foreach (var q in new[] { from, to }) if (q is { } at) { if (merge <= 0) continue; if (_c.Net.NearestNode(at, 2, x => x.Legs.Length > 2) is not { } n) { Check($"a ramp joins at {at}", false); continue; } foreach (var e in City.RampsAt(n).ToArray()) if (made.Contains(e) && MergeLane.Length(n, e) < 1) { var why = _c.SetMergeLane(n, e, merge); if (why != null) GD.Print($"      no merge lane at {at}: {why}"); } }
        _c.EndGroup();
    }
    static Vector2 Quarter(Vector2 v, int k) { for (; k > 0; k--) v = new(-v.Y, v.X); return v; }
    void Clover(Vector2 o)
    {
        // Two highways, the one from north to south on top. Everything repeats four times, a quarter turn further.
        const float g = 12, R = 56, Gap = 20, Ra = 120, End = 430; float b = Beside, t = g + b, k = t + R;
        for (int i = 0; i < 4; i++) { Vector2 P(float x, float y) => o + Quarter(new(x, y), i); if (i % 2 == 0) Lay(RoadKind.Highway, P(-End, g), P(End, g)); else { Lay(RoadKind.Highway, P(-End, g), P(-k, g), 0, 7.8f); Lay(RoadKind.Highway, P(-k, g), P(k, g), 7.8f, 7.8f); Lay(RoadKind.Highway, P(k, g), P(End, g), 7.8f, 0); } }
        float C = 2 * k + 1.4142f * (R + Gap), X = C - t + 0.4142f * Ra; for (int i = 0; i < 4; i++)
        {
            Vector2 P(float x, float y) => o + Quarter(new(x, y), i); Vector2 D(float x, float y) => Quarter(new(x, y), i);
            var loop = Curve2.ArcFrom(P(k, t), D(1, 0), R, MathF.PI * 1.5f); Bow(new() { loop }, P(k, g), P(g, k), 200);
            var a = Curve2.ArcFrom(P(-X, t), D(1, 0), Ra, MathF.PI / 4); var z = Curve2.ArcFrom(P(-t, X), D(0, -1), Ra, -MathF.PI / 4).Reversed(); Bow(new() { a, Curve2.Line(a.B, z.A), z }, P(-X, g), P(-g, X), 100);
        }
    }
    void Trumpet(Vector2 o)
    {
        // The highway from west to east goes on. The one from the south ends here: over the bridge, one ramp turns in a loop, the other sweeps around it.
        // It arrives with three lanes. One ends early, and the two that are left become a ramp each, so nobody has to merge on the bridge; on the way back the same the other way round.
        const float g = 12, s = 9, R = 52, Rb = 80, R1 = 100, End = 410, South = 380; float b = Beside, t = g + b, y0 = t + R, f = MergeLane.ForkAt(RoadType.Of(RoadKind.HighwayNarrow)), w = s - f, Rq = R + 2 * w, al = 70 * MathF.PI / 180, yf = t + R1, yt = yf + 148, top = 7.8f; float Up(float y) => top * (South - y) / (South - 40); Lay(RoadKind.Highway, o + new Vector2(-End, g), o + new Vector2(End, g)); Lay(RoadKind.Highway, o + new Vector2(End, -g), o + new Vector2(-End, -g));
        Lay(RoadKind.Highway, o + new Vector2(s, South), o + new Vector2(s, yt), 0, Up(yt)); Lay(RoadKind.HighwayNarrow, o + new Vector2(s, yt), o + new Vector2(s, yf), Up(yt), Up(yf)); Lay(RoadKind.HighwayNarrow, o + new Vector2(-s, yf), o + new Vector2(-s, yt), Up(yf), Up(yt)); Lay(RoadKind.Highway, o + new Vector2(-s, yt), o + new Vector2(-s, South), Up(yt), 0);
        Bow(new() { Curve2.Line(o + new Vector2(w, yf), o + new Vector2(w, 40)) }, o + new Vector2(s, yf), null, 0, top, top); Bow(new() { Curve2.Line(o + new Vector2(w, 40), o + new Vector2(w, -y0)) }, null, null, 0, top, top); Bow(new() { Curve2.ArcFrom(o + new Vector2(w, -y0), new(0, -1), R, MathF.PI * 1.5f) }, null, o + new Vector2(w + R, -g), 200);
        float L = (R + Rq * MathF.Cos(al) - Rb * (1 - MathF.Cos(al))) / MathF.Sin(al), sx = w + R + (Rq + Rb) * MathF.Sin(al) + L * MathF.Cos(al); var a = Curve2.ArcFrom(o + new Vector2(sx, -t), new(-1, 0), Rb, al); var m = Curve2.Line(a.B, a.B + a.Dir(a.Length) * L); Bow(new() { a, m, Curve2.ArcFrom(m.B, m.Dir(0), Rq, -(MathF.PI / 2 + al)) }, o + new Vector2(sx, -g), null, 200, 0, top); Bow(new() { Curve2.Line(o + new Vector2(-w, -y0), o + new Vector2(-w, 40)) }, null, null, 0, top, top); Bow(new() { Curve2.Line(o + new Vector2(-w, 40), o + new Vector2(-w, yf)) }, null, o + new Vector2(-s, yf), 0, top, Up(yf));
        Bow(new() { Curve2.ArcFrom(o + new Vector2(-s - f - R1, t), new(1, 0), R1, MathF.PI / 2) }, o + new Vector2(-s - f - R1, g), o + new Vector2(-s, yf), 200); Bow(new() { Curve2.ArcFrom(o + new Vector2(s + f, yf), new(0, -1), R1, MathF.PI / 2) }, o + new Vector2(s, yf), o + new Vector2(s + f + R1, g), 200);
    }
    void Diverging(Vector2 o)
    {
        // Each direction of the road is a one-way road of its own. They cross before the bridge and cross back behind it, so nobody has to turn left across the others.
        const float g = 12, s = 18, Rr = 36, th = 40 * MathF.PI / 180, Yc = 165, Yj = 72, Yk = 238, Yv = 300, End = 520; var K = RoadKind.OneWay3;
        for (int i = 0; i < 4; i += 2) { Vector2 P(float x, float y) => o + Quarter(new(x, y), i); Lay(RoadKind.Highway, P(-End, g), P(End, g)); }
        float L = (2 * s - 2 * Rr * (1 - MathF.Cos(th))) / MathF.Sin(th), half = Rr * MathF.Sin(th) + L * MathF.Cos(th) / 2;
        for (int i = 0; i < 4; i += 2)
        {
            Vector2 P(float x, float y) => o + Quarter(new(x, y), i); Vector2 D(float x, float y) => Quarter(new(x, y), i);
            // Northbound: out of the avenue on the right, across to the left, over the bridge, and back.
            List<Curve2> Swap(Vector2 from, Vector2 d, float way) { var a = Curve2.ArcFrom(from, d, Rr, way * th); var m = Curve2.Line(a.B, a.B + a.Dir(a.Length) * L); return new() { a, m, Curve2.ArcFrom(m.B, m.Dir(0), Rr, -way * th) }; }
            float fl = 2 * Rr * MathF.Sin(th); // from the middle of the avenue out to its own side
            float al = MathF.Acos(1 - s / (2 * Rr)); var u = Curve2.ArcFrom(P(0, Yv + 2 * Rr * MathF.Sin(al)), D(0, -1), Rr, al); var v = Curve2.ArcFrom(u.B, u.Dir(u.Length), Rr, -al); Lay(K, new() { u, v, Curve2.Line(v.B, P(s, Yc + half)) });
            var x1 = Swap(P(s, Yc + half), D(0, -1), -1); Lay(K, new(x1) { }, 0, 0); Lay(K, new() { Curve2.Line(x1[^1].B, P(-s, 30)) }, 0, 7.8f); Lay(K, P(-s, 30), P(-s, -30), 7.8f, 7.8f); Lay(K, new() { Curve2.Line(P(-s, -30), P(-s, -Yc + half)) }, 7.8f, 0); Lay(K, Swap(P(-s, -Yc + half), D(0, -1), 1), 0, 0);
            var w = Curve2.ArcFrom(P(s, -Yv), D(0, -1), Rr, -al); Lay(K, new() { Curve2.Line(P(s, -Yc - half), P(s, -Yv)), w, Curve2.ArcFrom(w.B, w.Dir(w.Length), Rr, al) });
        }
        float far = Yv + 2 * Rr * MathF.Sin(MathF.Acos(1 - s / (2 * Rr))); foreach (float q in new[] { 1f, -1f }) Lay(RoadKind.Boulevard, o + new Vector2(0, far * q), o + new Vector2(0, (far + 50) * q));
        for (int i = 0; i < 4; i += 2) { Vector2 P(float x, float y) => o + Quarter(new(x, y), i); Slip(P(-330, g), P(-s, Yk), 200); Slip(P(-215, g), P(-s, Yj), 100); Slip(P(s, Yj), P(215, g), 100); Slip(P(s, Yk), P(330, g), 200); }
    }
    void Blocks(Vector2 o)
    {
        for (int i = -2; i <= 2; i++) Lay(i == 0 ? RoadKind.Avenue : RoadKind.Road, o + new Vector2(i * 112, -168), o + new Vector2(i * 112, 168)); for (int j = -1; j <= 1; j++) Lay(j == 0 ? RoadKind.Avenue : RoadKind.Road, o + new Vector2(-224, j * 112), o + new Vector2(224, j * 112));
        Park(Look.Plaza, o + new Vector2(28, 56)); Zoned(o, 260, p => MathF.Abs(p.X) < 56 || MathF.Abs(p.Y) < 40 ? Zone.ComMed : Zone.ResMed);
    }
    void Quiet(Vector2 o)
    {
        // A wide road all around, narrow bending streets inside, foot paths through the middle.
        var k = new[] { new Vector2(-200, -160), new(200, -160), new(200, 160), new(-200, 160) }; for (int i = 0; i < 4; i++) Lay(RoadKind.Road, o + k[i], o + k[(i + 1) % 4]);
        void Loop(float s) { var a = o + new Vector2(-88 * s, -160 * s); var d = new Vector2(0, s); var l = new List<Curve2> { Curve2.Line(a, a + d * 64) }; l.Add(Curve2.ArcFrom(l[^1].B, d, 40, -MathF.PI / 2)); l.Add(Curve2.Line(l[^1].B, l[^1].B + new Vector2(96 * s, 0))); l.Add(Curve2.ArcFrom(l[^1].B, new Vector2(s, 0), 40, -MathF.PI / 2)); l.Add(Curve2.Line(l[^1].B, l[^1].B - d * 64)); Lay(RoadKind.Street, l); }
        Loop(1); Loop(-1); Lay(RoadKind.Path, o + new Vector2(0, -56), o + new Vector2(0, 56)); Lay(RoadKind.Path, o + new Vector2(-200, 0), o + new Vector2(200, 0)); Zoned(o, 300, p => MathF.Abs(p.X) > 196 || MathF.Abs(p.Y) > 156 ? Zone.None : MathF.Abs(p.Y) > 128 && MathF.Abs(p.X) > 130 ? Zone.ComLow : Zone.ResLow);
    }
    void Star(Vector2 o)
    {
        for (int i = 0; i < 4; i++) { var d = Curve2.Unit(i * MathF.PI / 2); Lay(RoadKind.Boulevard, o + d * 0, o + d * 260); } float r = _c.FitRoundabout(o, 52, out var why); if (why != null) Check("the big circle", false, why); else _c.BuildRoundabout(o, r);
        var ring = new List<Curve2>(); for (int i = 0; i < 4; i++) ring.Add(Curve2.Arc(o, 176, i * MathF.PI / 2, MathF.PI / 2)); Lay(RoadKind.Road, ring); Zoned(o, 300, p => p.Length() < 168 ? Zone.ComMed : p.Length() < 250 ? Zone.ResMed : Zone.None);
    }

    public override async void _Ready() { try { await Run(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "SHELF GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }
    async Task Open(Func<City> c) { Game.TestCity = c; if (_g != null) { _g.QueueFree(); await Frame(); await Frame(); } _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); _c = _g.City; _c.Paused = true; while (_c.Current is { } m) { _c.Answer(m, 0); await Frame(); } _g.HoldHour = 11; }
    async Task Shot(string n, Vector2 at, float dist, float pitch = 0.95f, float yaw = 0.3f) { if (_dir == "" || DisplayServer.GetName() == "headless") return; _g.Rig.Focus = new Vector3(at.X, _c.Hf.Sample(at.X, at.Y), at.Y); _g.Rig.Dist = dist; _g.Rig.Pitch = pitch; _g.Rig.Yaw = yaw; _g.Rig.Jump(); await Wait(0.5); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(_dir, n + ".png")); }
    /// <summary>Sends cars from every way in to every way out of an interchange, and times them.</summary>
    async Task Drive(string kind, Action<Vector2> draw)
    {
        var o = new Vector2(W.Size / 2, W.Size / 2); draw(o); foreach (var e in _c.Net.Edges.Values) if (e.T.Kind == RoadKind.Avenue) { } _c.Net.Commit(); var house = _c.PlaceFree(Look.ApartmentSlab, 5, 2, 7, o + new Vector2(-700, 700), 0, 4, 4, false); house.State = BuildState.Active; house.Occupancy = 1; for (int i = 0; i < 4; i++) await Frame();
        var ins = new List<(RoadEdge e, float s)>(); var outs = new List<(RoadEdge e, float s)>(); foreach (var e in _c.Net.Edges.Values) { if (e.T.Kind == RoadKind.Ramp) continue; if (e.A.Edges.Count == 1) { ins.Add((e, 12)); if (!e.T.OneWay) outs.Add((e, 12)); } else if (e.B.Edges.Count == 1) { outs.Add((e, e.Length - 12)); if (!e.T.OneWay) ins.Add((e, e.Length - 12)); } }
        Building At((RoadEdge e, float s) x) => new() { Id = -7, Spec = new BuildingSpec(Look.House, 2, 3, 1, 1, 1), Edge = x.e, EdgeS = x.s }; var ways = new List<(string n, Trip t, RoadEdge last)>(); string Side(RoadEdge e, float s) { var d = e.C.At(s) - o; return MathF.Abs(d.X) > MathF.Abs(d.Y) ? d.X > 0 ? "east" : "west" : d.Y > 0 ? "south" : "north"; }
        foreach (var a in ins) foreach (var b in outs) { string from = Side(a.e, a.s), to = Side(b.e, b.s); if (from == to) continue; var r = _c.Route(At(a), At(b), Mode.Car, Purpose.Work, false); Check($"{kind}: a way from {from} to {to}", r != null && r.Meters < 1500, r == null ? "none" : $"{r.Meters:0} m, {r.Seconds:0} s, {r.Edges.Count(q => _c.Net.Edges[q].T.Kind == RoadKind.Ramp)} pieces of ramp"); if (r != null) ways.Add(($"{from} to {to}", new Trip { Wealth = 2, Mode = Mode.Car, Purpose = Purpose.Work, Weight = 1, Edges = r.Edges, Dirs = r.Dirs, Meters = r.Meters, Seconds = r.Seconds }, b.e)); }
        foreach (var n in _c.Net.Nodes.Values) if (n.Legs.Length >= 3 && !n.Legs.Any(l => l.E.T.Fast && l.E.T.Kind != RoadKind.Ramp)) GD.Print($"      node {n.P.X - o.X:0},{n.P.Y - o.Y:0}: {n.Control} {n.Shape} set {n.Set}, legs " + string.Join(" | ", n.Legs.Select((l, i) => $"{l.E.T.Kind} {(l.AtStart ? "out" : "in")} {l.Angle * 57.3f:0} cut {l.Cut:0} R{(l.E.C.IsArc ? l.E.C.R : 0):0} phase {SignalPhase.Group(n, i)}")));
        _g.Life.Empty = true; _g.Life.Clear(); _g.Rig.Focus = new Vector3(o.X, 14, o.Y); _g.Rig.Dist = 520; _g.Rig.Pitch = 0.95f; _g.Rig.Yaw = 0.4f; _g.Rig.Jump(); _c.Paused = false; _c.Speed = 2; var cars = new List<(Car v, int way, double t0)>(); var still = new Dictionary<Car, double>(); var done = new int[ways.Count]; var sent = new int[ways.Count]; double now = 0, next = 0, longest = 0; var spots = new Dictionary<string, int>(); int turn = 0, touch = 0; string where = ""; var took = new List<double>(); bool shot = false; double secs = double.Parse(ShotRig.Arg("secs", "150"));
        while (now < secs)
        {
            await Frame(); double dt = Math.Min(0.1, GetProcessDeltaTime()) * Life.Pace[1]; now += dt; if (now > next && now < secs - 100) { next = now + 0.55; int k = turn++ % ways.Count; var e = _c.Net.Edges[ways[k].t.Edges[0]]; var at = e.C.At(ways[k].t.Dirs[0] == 0 ? 14 : e.Length - 14); if (!cars.Any(x => !x.v.Gone && new Vector2(x.v.Pos.X, x.v.Pos.Z).DistanceTo(at) < 14)) { var p = People.Of(_c, house, turn % 60); var v = _g.Life.Put(p, ways[k].t, turn % 9 == 0 ? VehicleKind.BoxTruck : VehicleKind.Sedan, 0, 14); if (v != null) { cars.Add((v, k, now)); sent[k]++; } } }
            for (int i = cars.Count - 1; i >= 0; i--) { var (v, k, t0) = cars[i]; if (v.Gone || !v.Crossing && v.Edge == ways[k].last.Id) { done[k]++; took.Add(now - t0); still.Remove(v); cars.RemoveAt(i); continue; } if (v.V < 0.3f) { double s = still[v] = still.GetValueOrDefault(v) + dt; if (s > longest) { longest = s; where = $"{ways[k].n} at {v.Pos.X - o.X:0},{v.Pos.Z - o.Y:0}, why {v.For}/{v.Why}{(v.Crossing ? " in the crossing" : "")} lane {v.Lane} wants {v.Want} behind {v.By?.Pos.X - o.X:0},{v.By?.Pos.Z - o.Y:0}"; } } else still[v] = 0; for (int j = 0; j < i; j++) { var w = cars[j].v; if (MathF.Abs(v.Pos.Y - w.Pos.Y) < 2 && v.Pos.DistanceTo(w.Pos) < 1.9f) { touch++; string z = $"{MathF.Round((v.Pos.X - o.X) / 6) * 6:0},{MathF.Round((v.Pos.Z - o.Y) / 6) * 6:0} {ways[k].n}{(v.Crossing ? " X" : "")} lane {v.Lane} V{v.V:0} with {ways[cars[j].way].n}{(w.Crossing ? " X" : "")} lane {w.Lane} V{w.V:0}"; spots[z] = spots.GetValueOrDefault(z) + 1; } } }
            if (!shot && now > secs * 0.45) { shot = true; await Shot(kind + " traffic", o, 520, 0.95f, 0.4f); await Shot(kind + " close", o + (kind == "ddi" ? new Vector2(0, 165) : Vector2.Zero), 170, 0.8f, 0.4f); }
        }
        for (int k = 0; k < ways.Count; k++) if (sent[k] > 0 && done[k] < sent[k]) GD.Print($"      {ways[k].n}: {done[k]} of {sent[k]} are through"); Check($"{kind}: everybody gets through", done.Sum() >= sent.Sum() - 1, $"{done.Sum()} of {sent.Sum()} cars, {(took.Count > 0 ? took.Average() : 0):0} s on average, longest stop {longest:0} s ({where})"); Check($"{kind}: nobody stands for long", longest < 75, $"{longest:0} s"); Check($"{kind}: cars keep apart", touch < 20, $"{touch}"); foreach (var (z, q) in spots.OrderByDescending(x => x.Value).Take(12)) GD.Print($"      {q}x {z}");
    }
    async Task Run()
    {
        _dir = ShotRig.Arg("out", ""); if (_dir != "") { System.IO.Directory.CreateDirectory(_dir); DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.NoFocus, true); DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1600, 900)); }
        await Open(Flat); if (ShotRig.Arg("probe") != "") { var c0 = new Vector2(W.Size / 2, W.Size / 2); string k = ShotRig.Arg("probe"); var f = k == "clover" ? (Action<Vector2>)Clover : k == "trumpet" ? Trumpet : k == "ddi" ? Diverging : p => Diamond(p, false); if (ShotRig.Arg("drive") == "1") { await Drive(k, f); return; } f(c0); foreach (var e in _c.Net.Edges.Values) { int n = 0; string s0 = ""; for (float s = e.CutA; s < e.Length - e.CutB; s += 1) { float y = e.HeightAt(s), up = -9; for (float x = -e.T.Asphalt; x <= e.T.Asphalt; x += 1.5f) { var p = e.C.Offset(s, x); up = Math.Max(up, _c.Hf.Sample(p.X, p.Y) - y); } if (up > -0.02f) { n++; if (n % 6 == 1) s0 += $" {s:0}:{up:0.0}{(e.BridgeAt(s) ? "b" : "")}(y{y:0.0})"; } } if (n > 0) Check($"no ground over {e.T.Kind} {e.Id}", false, $"{n} m of {e.Length:0}:{s0}"); } int step = 0; var h = _c.Hf; for (int z = 1; z < W.HN - 1; z++) for (int x = 1; x < W.HN - 1; x++) { float a = h.H[z * W.HN + x], d = Math.Max(MathF.Abs(h.H[z * W.HN + x + 1] - a), MathF.Abs(h.H[(z + 1) * W.HN + x] - a)); if (d > 0.35f) { var p = new Vector2(x, z) * (W.Size / (W.HN - 1)); if (_c.Net.Nearest(p, 26, out _) == null && step++ < 24) GD.Print($"      step of {d:0.0} m at {p.X - c0.X:0},{p.Y - c0.Y:0}, height {a:0.0}"); } } Check("the ground beside it stays as it was, apart from the banks", step < 60, $"{step} steps"); await Shot(k + " above", c0, 1150, 1.45f, 0); await Shot(k + " south", c0 + new Vector2(20, 240), 260, 0.8f, 0.5f); await Shot(k + " lanes", c0 + new Vector2(10, 190), 190, 0.9f, 0); await Shot(k + " loop", c0 + new Vector2(60, -60), 230, 0.75f, 0.4f); await Shot(k, c0, 620, 0.75f, 0.5f); return; } var made = new List<Layout>(); var mid = new Vector2(W.Size / 2, W.Size / 2);
        void Make(string name, Vector2 o, Vector2 half, Action<Vector2> draw) { draw(o); var l = _c.CopyLayout(o, 0, half); l.Name = name; made.Add(l); }
        Make("Diamond interchange", mid + new Vector2(-900, -900), new(500, 290), o => Diamond(o, false)); Make("Roundabout interchange", mid + new Vector2(900, -900), new(500, 290), o => Diamond(o, true)); Make("Compact trumpet", mid + new Vector2(-300, -2000), new(420, 395), Trumpet); Make("Four-way cloverleaf", mid + new Vector2(-1400, -2000), new(442, 442), Clover); Make("Diverging diamond", mid + new Vector2(900, -2000), new(530, 345), Diverging); Make("City blocks", mid + new Vector2(-900, 500), new(232, 176), Blocks); Make("Quiet streets", mid + new Vector2(0, 500), new(216, 176), Quiet); Make("Grand circle", mid + new Vector2(900, 500), new(268, 268), Star);
        foreach (var l in made) GD.Print($"      {l.Name}: {l.About}, {l.Ends().Count()} loose ends, {l.Roads.Count(r => r.Kind == RoadKind.Ramp)} ramps with {l.Roads.Sum(r => r.MergeA + r.MergeB):0} m of merge lanes");
        int at = 0; foreach (var o in new[] { new Vector2(-900, -900), new(900, -900), new(-300, -2000), new(-1400, -2000), new(900, -2000), new(-900, 500), new(0, 500), new(900, 500) }) { await Shot($"made{at}", mid + o, at < 5 ? 900 : 620); at++; }
        if (ShotRig.Arg("write") == "1" && _bad == 0) System.IO.File.WriteAllText(ProjectSettings.GlobalizePath("res://src/Core/layouts.txt"), string.Concat(made.Select(l => l.Write())));
        var back = Layout.Read(string.Concat(made.Select(l => l.Write()))); Check("written and read back", back.Count == made.Count && back.Zip(made).All(x => x.First.Write() == x.Second.Write()));
        // On new land, turned a little each.
        foreach (string land in new[] { "flat", "real" })
        {
            if (land == "flat") await Open(Flat); else await Open(() => { var c = Game.Fresh("Shelf", MapKind.Plains, 5, Difficulty.Relaxed, true); c.ChapterDay = 1; return c; });
            for (int i = 0; i < back.Count; i++)
            {
                var l = back[i]; float turn = 0.35f + i * 0.7f; int tries = 0, no = 0, built = 0; City.Stamping s = null; Vector2 p = default; foreach (var q in Enumerable.Range(0, 60).Select(k => mid + new Vector2(-1300 + (i * 650 + k * 260) % 2700, -1200 + (i * 830 + k * 410) % 2500))) { tries++; p = q; s = _c.PlanLayout(l, q, turn); if (_c.Net.EdgesIn(new Rect2(q, Vector2.Zero).Grow(l.Half.Length())).Any()) { s = null; continue; } if (s.Error == null && s.At.Rough < (land == "flat" ? 9 : 14)) break; s = s.Error == null ? s : null; }
                if (s == null) { foreach (var (r, pl) in _c.PlanLayout(l, mid + new Vector2(700, 100), 0).Plans) if (!pl.Ok) GD.Print($"BAD  {r.Kind} {r.C.Length:0} m from {r.A} to {r.B}: {pl.Error}, grade {pl.MaxGrade:0.000} of {RoadType.Of(r.Kind).MaxGrade:0.000}, heights {string.Join(" ", r.H.Select(x => x.ToString("0.0")))}"); Check($"{land}: a place for {l.Name}", false, string.Join("; ", Enumerable.Range(0, 12).Select(k => _c.PlanLayout(l, mid + new Vector2(-1300 + k * 220, 100), k % 2 == 0 ? 0 : turn).Error ?? "fits").GroupBy(x => x).Select(x => $"{x.Count()}x {x.Key}"))); continue; } int e0 = _c.Net.Edges.Count, h0 = _c.Buildings.Count; ulong t0 = Time.GetTicksMsec(); no = _c.BuildLayout(l, s, out built); float took = Time.GetTicksMsec() - t0; var again = _c.CopyLayout(p, turn, l.Half + new Vector2(1, 1)); float len(Layout x) => x.Roads.Sum(r => r.C.Length); float merge(Layout x) => x.Roads.Sum(r => r.MergeA + r.MergeB);
                Check($"{land}: {l.Name}", no == 0 && MathF.Abs(len(again) - len(l)) < len(l) * 0.03f && MathF.Abs(merge(again) - merge(l)) <= merge(l) * 0.12f && again.Roads.Count(r => r.Kind == RoadKind.Ramp) == l.Roads.Count(r => r.Kind == RoadKind.Ramp) && again.Lots.Count == l.Lots.Count && again.Zones.Count >= l.Zones.Count * 0.8f, $"{tries} tries, {no} left out, {len(again):0} of {len(l):0} m, merge lanes {merge(again):0} of {merge(l):0}, plots {again.Zones.Count} of {l.Zones.Count}, {took:0} ms");
                await Shot($"{land}{i}", p, l.Half.X * 2.3f + 150); if (i % 2 == 0) { _c.Undo(); Check("   undo takes all of it away", _c.Net.Edges.Count == e0 && _c.Buildings.Count == h0, $"{e0} roads before, {_c.Net.Edges.Count} now"); s = _c.PlanLayout(l, p, turn); if (s.Error == null) _c.BuildLayout(l, s, out _); }
            }
        }
    }
}