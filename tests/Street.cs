using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>A town with far too much traffic for its roads. Watches the cars up close: does anybody overlap, get stuck for good or vanish in plain sight, and do the queues match the equations?</summary>
public partial class Street : Node3D
{
    Game _g; City _c; string _dir; int _bad; const float X = 4096, Z = 4096; SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    public static City Make()
    {
        var c = City.Founded(Difficulty.Relaxed, 4); c.Name = "Street test"; c.CivicSize = BuildingFactory.CivicSize; c.NameMaker = Names.Make; c.Free = true; c.ChapterDay = 1; for (int i = 0; i < c.Hf.H.Length; i++) c.Hf.H[i] = 14; c.Prepare(); float load = float.Parse(ShotRig.Arg("load", "1")); void R(RoadKind k, float x0, float z0, float x1, float z1) => SimTest.Road(c, k, new Vector2(X + x0, Z + z0), new Vector2(X + x1, Z + z1));
        // Homes in the west, work in the east, joined by one road, one avenue and one street that all cross a busy north-south road.
        for (int i = 0; i <= 3; i++) { R(RoadKind.Street, -700 + i * 128, -336, -700 + i * 128, 336); R(RoadKind.Road, 316 + i * 128, -336, 316 + i * 128, 336); } for (int j = -3; j <= 3; j++) { R(RoadKind.Street, -700, j * 112, -316, j * 112); R(RoadKind.Road, 316, j * 112, 700, j * 112); }
        R(RoadKind.Road, -316, 112, 316, 112); R(RoadKind.Avenue, -316, 0, 316, 0); R(RoadKind.Street, -316, -112, 316, -112); R(RoadKind.Road, 0, -420, 0, 420); R(RoadKind.Road, 160, -300, 160, 300); R(RoadKind.Street, -160, -300, -160, 300); R(RoadKind.Road, 700, 0, X, 0); c.BuildRoundabout(new Vector2(X + 160, Z + 112), 28);
        int n = 0; foreach (var e in c.Net.Edges.Values.ToArray()) foreach (float side in new[] { -1f, 1 }) for (float s = 34; s < e.Length - 30; s += 34)
        {
            var at = e.C.At(s); if (!e.T.Zonable || e.C.IsArc || at.X > X + 760) continue; var o = e.C.Right(s) * side; bool home = at.X < X - 300, mid = MathF.Abs(at.X - X) < 300; var look = home ? Look.WalkUp : mid ? (n % 2 == 0 ? Look.ShopSmall : Look.House) : n % 3 == 0 ? Look.OfficeLow : Look.OfficeMid; int w = home || mid ? 3 : 4, d = 4; var b = c.PlaceFree(look, 3, n % 5 < 2 ? 2 : 1, n++, at + o * (e.T.Half + d * 4 + 0.05f), MathF.Atan2(-o.Y, -o.X), w, d, false); if (b == null) continue; if (home) { b.Capacity = (int)(150 * load); b.Zone = Zone.ResHigh; b.Homes = b.Capacity / 2; } else if (!mid) b.Capacity = (int)(110 * load); b.Occupancy = 0.92f; b.State = BuildState.Active;
        }
        SimTest.Civic(c, Look.GasPlant, new Vector2(X + 1000, Z + 120)); SimTest.Civic(c, Look.GasPlant, new Vector2(X + 1400, Z + 120)); SimTest.Civic(c, Look.GasPlant, new Vector2(X + 1800, Z + 120)); c.FinishAll(); for (int k = 0; k < 8; k++) c.TrafficNow(); while (c.Hour is < 7.9f or > 8.7f) { c.StepDay(); c.TrafficDone(); } return c;
    }
    readonly HashSet<(Car, Car)> _seen = new(), _behind = new(); readonly Dictionary<(Car, Car), List<string>> _past = new(); string Tell(Car v) => $"{v.Kind} {(v.Crossing ? $"in {v.Node.Control} node {v.Node.Id} from {v.From} to {v.To} at {v.U:0.0}/{v.L:0.0}{(v.Creep ? $" creeping to {v.HoldU:0.0}" : "")}" : $"road {v.Edge}/{v.Way} lane {v.Lane} s {v.S:0.0} of {_c.Net.Edges[v.Edge].Length:0} between {v.Between} parking {v.Parking}{(v.Parking > 0 ? $" ({(v.Track != null ? "drive" : v.Spot?.Id < 0 ? "yard" : "kerb")} {v.U:0.0}/{v.L:0.0} held {v.Held:0.0})" : "")}")} v {v.V:0.0} turn {v.Turn:0.0} wait {v.Wait:0} {Fading(v)}";
    // Only with --why 1: who overlaps whom in one scene, how often that was seen, and where both were the first time.
    sealed class Meet { public int Seen, Fading; public double First, Last; public string Kind, Text; }
    readonly bool _why = ShotRig.Arg("why") == "1"; Dictionary<(Car, Car), Meet> _meets; Dictionary<Car, (Vector3 now, Vector3 before)> _was;
    static string Fading(Car v) => $"Fade {v.Fade:0.00} Rolls {v.Rolls} FadeWhy {v.FadeWhy ?? "none"}";
    string Where(Car v)
    {
        string road = _c.Net.Edges.TryGetValue(v.Edge, out var e) ? $"{(Junctions.Ring(e) ? "circle " : "")}{e.T.Kind} {v.Edge}/{v.Way} lane {v.Lane}, s {v.S:0.0} of {e.Length:0.0}" : $"road {v.Edge} (gone)", next = v.I + 1 < v.T.Edges.Length ? $"{v.T.Edges[v.I + 1]}/{v.T.Dirs[v.I + 1]}" : "none, last road"; var moved = _was.TryGetValue(v, out var w) ? w.now - w.before : Vector3.Zero;
        return $"{v.Kind} at {v.Pos.X - X:0.0},{v.Pos.Z - Z:0.0} on {road}{(v.Crossing ? $", crossing node {v.Node?.Id} into lane {v.NextLane} at {v.U:0.0}/{v.L:0.0}" : "")}, next road {next}; v {v.V:0.0} m/s, heading {v.Dir.X:0.00},{v.Dir.Z:0.00}, moved {moved.Length():0.00} m in the last frame ({moved.Dot(v.Dir):0.00} forward), wait {v.Wait:0.0}, parking {v.Parking}; {Fading(v)}";
    }
    string Roads(Car a, Car b)
    {
        if (a.Edge == b.Edge) return a.Way == b.Way ? "same road" : "same road, opposite ways"; if (!_c.Net.Edges.TryGetValue(a.Edge, out var ea) || !_c.Net.Edges.TryGetValue(b.Edge, out var eb)) return "DIFFERENT ROADS, one is gone"; var n = ea.A == eb.A || ea.A == eb.B ? ea.A : ea.B == eb.A || ea.B == eb.B ? ea.B : null; if (n == null) return $"DIFFERENT ROADS {a.Edge} and {b.Edge}, which do not meet";
        float Off(Car v) => new Vector2(v.Pos.X, v.Pos.Z).DistanceTo(n.P); return $"DIFFERENT ROADS {a.Edge} and {b.Edge}, which meet at {n.Control} node {n.Id} ({n.P.X - X:0},{n.P.Y - Z:0}), cars {Off(a):0.0} and {Off(b):0.0} m from it";
    }
    void Note(Car a, Car b, string kind, double t)
    {
        if (!_meets.TryGetValue((a, b), out var m) && !_meets.TryGetValue((b, a), out m)) _meets[(a, b)] = m = new Meet { First = t, Kind = kind, Text = $"{Roads(a, b)}; {a.Pos.DistanceTo(b.Pos):0.0} m apart, facing {a.Dir.Dot(b.Dir):0.00}, speed between them {(a.Dir * a.V - b.Dir * b.V).Length():0.0} m/s\n         A {Where(a)}\n         B {Where(b)}" };
        m.Seen++; m.Last = t; if (a.Fade > 0 || b.Fade > 0) m.Fading++;
    }
    void Report(string name, int speed, int looks)
    {
        GD.Print($"   why, {name} x{speed}: {_meets.Count} different pairs overlapped, seen {_meets.Values.Sum(m => m.Seen)} times in {looks} looks (every third frame); {_meets.Values.Sum(m => m.Fading)} of those with a fading car; {_meets.Values.Count(m => m.Text.StartsWith("DIFFERENT"))} pairs were on different roads at first overlap");
        int k = 0; foreach (var m in _meets.Values.OrderByDescending(m => m.Seen).ThenBy(m => m.First).Take(10)) GD.Print($"      {++k}. seen {m.Seen} times ({m.Fading} fading), first {m.First:0.00} s, last {m.Last:0.00} s, {m.Kind}: {m.Text}");
    }
    static bool Overlap(Car a, Car b, float slack)
    {
        Vector2 F(Vector3 v) => new Vector2(v.X, v.Z); if (MathF.Abs(a.Pos.Y - b.Pos.Y) > 2) return false; Vector2[] Box(Car c) { var f = F(c.Dir).Normalized(); var r = new Vector2(-f.Y, f.X); float l = c.Len / 2 - slack, w = VehicleRenderer.Info(c.Kind).Width / 2 - slack; var p = F(c.Pos); return new[] { p + f * l + r * w, p + f * l - r * w, p - f * l - r * w, p - f * l + r * w }; } return Poly.Penetration(Box(a), Box(b)) > 0;
    }
    public override async void _Ready() { Life.AllLanes = System.Linq.Enumerable.Contains(OS.GetCmdlineUserArgs(), "--alllanes"); /* ramps as before 4.3, to compare */  try { await All(); } catch (Exception e) { GD.Print("BAD  stopped: " + e); } GetTree().Quit(); }
    async Task All()
    {
        _dir = ProjectSettings.GlobalizePath(ShotRig.Arg("out", "user://street")); System.IO.Directory.CreateDirectory(_dir); DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1600, 900)); SlotTest.High(); Game.TestCity = Make; _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); _c = _g.City; while (_c.Current is { } m) _c.Answer(m, 0); _g.Hud.Visible = false; _g.HoldHour = 10; _c.WarmUp();
        GD.Print($"{_c.Population:N0} people, {_c.Jobs:N0} jobs, clock {_c.Hour:0.0}, trip to work {_c.AvgCommute:0} min, {_c.Traffic.CarShare:P0} drive"); foreach (var n in _c.Net.Nodes.Values.Where(n => n.Legs.Length > 2 && MathF.Abs(n.P.X - X) < 310 && MathF.Abs(n.P.Y - Z) < 200).OrderByDescending(n => n.Factor).Take(8)) GD.Print($"  junction {n.P.X - X:0},{n.P.Y - Z:0} {n.Control}: {n.Factor:0.00} full, round {n.Cycle:0} s, green {n.Green:0.00}, arrows {n.Left0:0}/{n.Left1:0} s, arms {string.Join(" ", n.Legs.Where(l => l.CanArrive).Select(l => $"[{l.E.T.Kind} fill {l.E.Fill[l.Way]:0.00} queue {l.E.Queue[l.Way] * Junctions.Real:0} in {l.E.Inflow[l.Way]:0}/h]"))}");
        void At(float x, float z, float dist, float yaw, float pitch) { _g.Rig.Focus = new Vector3(X + x, 14, Z + z); _g.Rig.Dist = dist; _g.Rig.Yaw = yaw; _g.Rig.Pitch = pitch; _g.Rig.Jump(); } async Task Shot(string n) { await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(_dir, n + ".png")); }
        async Task Watch(string name, int speed, float secs, Action look)
        {
            look(); _c.Speed = speed; _c.Paused = false; for (int i = 0; i < 40; i++) await Frame(); var bad = new Dictionary<string, int>(); int frames = 0, pairs = 0; var had = new HashSet<Car>(_g.Life.Cars); int gone = 0, parked = 0; float stuck = 0; var left = new Dictionary<(int, int), (Car v, double t, Vector3 at)>(); var ring = new Dictionary<Car, (int edge, Vector3 pos)>(); var heads = new List<double>(); double held = 0, turning = 0; double t = 0; Life.StepWorst = 0; double ms = 0; if (_why) { _meets = new(); _was = new(); }
            while (t < secs)
            {
                await Frame(); t += GetProcessDeltaTime(); frames++; ms += Life.StepMs; var now = _g.Life.Cars; var set = new HashSet<Car>(now); foreach (var v in had) if (!set.Contains(v)) { if (v.Parking == 2) parked++; else if (_g.Rig.Cam.IsPositionInFrustum(v.Pos) && v.Pos.DistanceTo(_g.Rig.Cam.GlobalPosition) < 260 && v.T.To != 0) gone++; } had = set;
                // Roundabout exits: whoever was close behind has to come out close behind.
                foreach (var v in now)
                {
                    if (v.Line != null || !_c.Net.Edges.TryGetValue(v.Edge, out var re)) continue; bool on = !v.Crossing && Junctions.Ring(re); int nx = v.I + 1 < v.T.Edges.Length ? v.T.Edges[v.I + 1] : 0;
                    if (on && nx != 0 && _c.Net.Edges.TryGetValue(nx, out var ex) && !Junctions.Ring(ex))
                    {
                        ring[v] = (nx, v.Pos); double dt = GetProcessDeltaTime(); turning += dt; if (v.V < 0.6f && re.Length - re.CutB - v.Nose < 3) { byte xd = v.T.Dirs[v.I + 1]; var front = now.Where(o => !o.Crossing && o.Edge == nx && o.Way == xd).OrderBy(o => o.S).FirstOrDefault(); if (front != null && front.V > 2 && front.S < 40) held += dt; }
                    }
                    else if (!on && !v.Crossing && ring.Remove(v, out var was) && was.edge == v.Edge) { var k = (v.Edge, (int)v.Way); if (left.TryGetValue(k, out var f) && t - f.t < 8 && f.at.DistanceTo(v.Pos) < 60 && _behind.Contains((f.v, v))) heads.Add(t - f.t); left[k] = (v, t, v.Pos); foreach (var o in now) if (o != v && ring.TryGetValue(o, out var q) && q.edge == v.Edge && o.Pos.DistanceTo(v.Pos) < 22) _behind.Add((v, o)); }
                }
                if (_why) foreach (var v in now) _was[v] = (v.Pos, _was.TryGetValue(v, out var w) ? w.now : v.Pos);
                if (_why) foreach (var m in now) if (m.Parking > 0) foreach (var v in now) if (v != m && v.Parking == 0 && v.Pos.DistanceSquaredTo(m.Pos) < 900) { if (!_past.TryGetValue((m, v), out var h)) _past[(m, v)] = h = new(); h.Add($"{t:0.00}: in {m.U:0.0} v {m.V:0.0} held {m.Held:0.0}, other s {v.S:0.0} v {v.V:0.0}{(v.Crossing ? " crossing" : "")} room {Math.Min(99, Life.Short(v, m)):0.0} {(Overlap(m, v, 0.12f) ? "TOUCH" : "")}"); if (h.Count > 400) h.RemoveAt(0); }
                if (frames % 3 != 0) continue;
                for (int i = 0; i < now.Count; i++) for (int j = i + 1; j < now.Count; j++) { var a = now[i]; var b = now[j]; if (a.Pos.DistanceSquaredTo(b.Pos) > 400 || !Overlap(a, b, 0.12f)) continue; pairs++; if (_why && _seen.Add((a, b)) && _seen.Count < 26) { if ((_past.GetValueOrDefault((a, b)) ?? _past.GetValueOrDefault((b, a))) is { } h) for (int q = Math.Max(0, h.Count - 260); q < h.Count; q += q < h.Count - 24 ? 24 : 4) GD.Print("      " + h[q]); GD.Print($"   {Tell(a)}   WITH   {Tell(b)}   {a.Pos.DistanceTo(b.Pos):0.0} m, facing {a.Dir.Dot(b.Dir):0.0}{(a.Parking > 0 && b.Parking == 0 ? $", room {Life.Short(b, a):0.0}" : b.Parking > 0 && a.Parking == 0 ? $", room {Life.Short(a, b):0.0}" : "")}"); } string k = $"{(a.Parking > 0 || b.Parking > 0 ? "parking" : a.Crossing && b.Crossing ? "both in junction" : a.Crossing || b.Crossing ? "one in junction" : a.Edge == b.Edge && a.Way == b.Way ? a.Lane == b.Lane ? "same lane" : "next lane" : "other road")}"; bad[k] = bad.GetValueOrDefault(k) + 1; if (_why) Note(a, b, k, t); }
                foreach (var v in now) if (v.Line == null && v.Parking == 0) stuck = Math.Max(stuck, v.Wait);
            }
            double per = pairs / Math.Max(1.0, frames / 3); GD.Print($"-- {name}, speed {speed}: {_g.Life.Cars.Count} cars, {frames / t:0} frames a second, cars cost {ms / frames:0.0} ms (worst {Life.StepWorst:0.0})"); GD.Print("   time: " + _g.Life.Load()); if (_why) Report(name, speed, frames / 3); Check("cars do not run into each other", per < 0.25, $"{per:0.00} pairs at any moment: {string.Join(", ", bad.OrderByDescending(q => q.Value).Select(q => $"{q.Key} {q.Value}"))}"); if (name == "roundabout") { heads.Sort(); double mid = heads.Count > 0 ? heads[heads.Count / 2] : 0; int pace = speed == 1 ? 1 : 7; Check("cars follow each other out of the circle", heads.Count < 2 || mid * pace < 3.2, $"{heads.Count} pairs left {mid * pace:0.0} s apart; {(turning > 0 ? held / turning : 0):P0} of the time held at an exit that was moving"); } Check("nobody vanishes in sight", gone <= 1, $"{gone} vanished, {parked} parked"); Check("nobody is stuck for good", stuck < 150, $"longest wait {stuck:0} s"); await Shot(name + " x" + speed);
        }
        var only = ShotRig.Arg("only"); async Task Do(string n, int sp, float s, Action a) { if (only == "" || only.Split(',').Any(n.StartsWith)) await Watch(n, sp, s, a); }
        await Do("crossing", 1, 14, () => At(0, 0, 95, 0.5f, 0.75f)); await Do("crossing", 3, 8, () => At(0, 0, 95, 0.5f, 0.75f)); await Do("roundabout", 1, 12, () => At(160, 112, 95, 0.4f, 0.85f)); await Do("roundabout", 3, 8, () => At(160, 112, 95, 0.4f, 0.85f)); await Do("jam", 1, 6, () => At(0, 40, 330, 0.0f, 0.8f)); _g.HoldHour = 22.5f; await Do("night", 1, 5, () => At(0, 20, 70, 0.5f, 0.4f)); _g.HoldHour = 10;
        if (only == "" || only.Contains("flicker"))
        {
            // The same still picture at night, eight frames running: nothing in it may blink.
            _g.HoldHour = 22.5f; At(0, 20, 70, 0.5f, 0.4f); _c.Paused = false; for (int i = 0; i < 60; i++) await Frame(); _c.Paused = true; for (int i = 0; i < 12; i++) await Frame(); Image last = null; int worst = 0, white = 0; for (int i = 0; i < 8; i++) { await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); var img = GetViewport().GetTexture().GetImage(); img.Convert(Image.Format.Rgb8); if (last != null) { var x = last.GetData(); var y = img.GetData(); int n = 0, w = 0; for (int k = 0; k < x.Length; k += 3) { if (Math.Abs(x[k] - y[k]) + Math.Abs(x[k + 1] - y[k + 1]) + Math.Abs(x[k + 2] - y[k + 2]) > 150) n++; if (y[k] > 250 && y[k + 1] > 250 && y[k + 2] > 250) w++; } worst = Math.Max(worst, n); white = Math.Max(white, w); } last = img; await Frame(); } last.SavePng(System.IO.Path.Combine(_dir, "night still.png")); Check("headlights do not flicker", worst < 400 && white < 6000, $"{worst} of 1,440,000 pixels jump at worst, {white} pure white"); _g.HoldHour = 10; _c.Paused = false;
        }
        // What the equations say about the queue in front of each arm, against the cars that stand there.
        double want = 0, got = 0, off = 0; int arms = 0; foreach (var n in _c.Net.Nodes.Values.Where(n => n.Legs.Length > 2 && MathF.Abs(n.P.X - X) < 200 && MathF.Abs(n.P.Y - Z) < 130)) foreach (var l in n.Legs) if (l.CanArrive) { float w = l.E.Queue[l.Way] * Junctions.Real; int g = _g.Life.Cars.Count(v => !v.Crossing && v.Edge == l.E.Id && v.Way == l.Way && v.V < 1.5f); want += w; got += g; off += Math.Abs(w - g); arms++; } GD.Print($"queues: the equations say {want:0} cars wait at {arms} arms, on the street {got:0}, off by {off / Math.Max(1, arms):0.0} an arm"); GD.Print(_bad == 0 ? "STREETS GOOD" : $"{_bad} PROBLEMS");
    }
}
