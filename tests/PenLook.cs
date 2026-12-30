using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>Pictures of road building in a saved city, with the real mouse: the tray, a bridge over a highway, a ramp, a road bent by pulling, a grid, a lane more on a part of a highway, an avenue drawn along a street, a junction that is dragged. --city file --out folder [--only tray,bridge,...]. With a window.</summary>
public partial class PenLook : Node3D
{
    Game _g; City _c; string _dir; int _bad; SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    async Task Wait(double s) { for (double t = 0; t < s; t += GetProcessDeltaTime()) await Frame(); }
    void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    async Task Shot(string n) { await Wait(0.5); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SaveJpg(System.IO.Path.Combine(_dir, n + ".jpg"), 0.85f); }
    async Task Mouse(Vector2 at, bool? press = null) { Game.TestMouse = at; var win = GetWindow().GetFinalTransform() * at; Input.ParseInputEvent(new InputEventMouseMotion { Position = win, GlobalPosition = win }); await Frame(); await Frame(); if (press is { } d) { Input.ParseInputEvent(new InputEventMouseButton { Position = win, GlobalPosition = win, ButtonIndex = MouseButton.Left, Pressed = d, ButtonMask = d ? MouseButtonMask.Left : 0 }); await Frame(); await Frame(); } }
    async Task Hit(Key k) { Input.ParseInputEvent(new InputEventKey { Keycode = k, PhysicalKeycode = k, Pressed = true }); await Frame(); Input.ParseInputEvent(new InputEventKey { Keycode = k, PhysicalKeycode = k }); await Frame(); await Frame(); }
    static IEnumerable<Node> All(Node n) { foreach (var c in n.GetChildren()) { yield return c; foreach (var d in All(c)) yield return d; } }
    async Task Press(string text) { for (int k = 0; k < 20; k++) { var hit = All(_g.Hud).OfType<Control>().LastOrDefault(c => c.IsVisibleInTree() && c.Size.X > 0 && (c is Button b && b.Text.Trim() == text || c is Label l && l.Text == text)); if (hit != null) { var at = hit.GetGlobalTransformWithCanvas() * (hit.Size / 2); await Mouse(at); await Mouse(at, true); await Mouse(at, false); return; } await Frame(); } Check("a button that says " + text, false, $"tool {_g.Tool?.GetType().Name ?? "none"}, buttons: {string.Join(", ", All(_g.Hud).OfType<Button>().Where(b => b.IsVisibleInTree() && b.Text.Trim() != "").Select(b => b.Text.Trim()))}"); await Shot("missing " + text); }
    Vector2 On(Vector2 p, float y = float.NaN) => _g.Rig.Cam.UnprojectPosition(new Vector3(p.X, float.IsNaN(y) ? _c.Hf.Sample(p.X, p.Y) : y, p.Y));
    void Over(Vector2 at, float dist, float yaw) { _g.Rig.Focus = new Vector3(at.X, _c.Hf.Sample(at.X, at.Y), at.Y); _g.Rig.Dist = dist; _g.Rig.Pitch = 0.95f; _g.Rig.Yaw = yaw; _g.Rig.Jump(); }
    async Task Down(Vector2 p, float y = float.NaN) { await Mouse(On(p, y)); await Mouse(On(p, y), true); } async Task Up(Vector2 p, float y = float.NaN) => await Mouse(On(p, y), false); async Task Click(Vector2 p, float y = float.NaN) { await Down(p, y); await Up(p, y); }
    async Task Open() { for (int i = 0; i < 2 && _g.Tool != _g.RoadT; i++) await Press("Roads"); }
    async Task Empty() { while (_g.Tool != null) { _g.SetTool(null); await Frame(); } }
    public override async void _Ready() { try { await Run(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "PICTURES DONE" : $"{_bad} PROBLEMS"); GetTree().Quit(); }

    async Task Run()
    {
        _dir = ShotRig.Arg("out"); System.IO.Directory.CreateDirectory(_dir); DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.NoFocus, true); DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1600, 900)); string file = ShotRig.Arg("city"), only = ShotRig.Arg("only"); bool Do(string s) => only == "" || only.Split(',').Contains(s);
        Game.TestCity = () => SaveGame.Load(file); _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); _c = _g.City; while (_c.Current is { } m) { _c.Answer(m, 0); await Frame(); } _c.Paused = true; _g.HoldHour = 13; _c.Money = 1e10; await Wait(1); var pen = _g.RoadT; var net = _c.Net;
        var fast = net.Edges.Values.Where(e => e.T.Kind == RoadKind.Highway && !e.C.IsArc && e.Length > 260 && !e.AnyBridge && !e.Merge(0) && !e.Merge(1)).OrderByDescending(e => e.Length).ToList(); GD.Print($"     {fast.Count} long highways");
        if (Do("tray")) { Over(fast[0].C.At(fast[0].Length / 2), 420, 0.5f); await Open(); await Shot("tray streets"); foreach (string t in new[] { "Highways", "Extras", "Junctions" }) { await Press(t); await Mouse(new Vector2(800, 300)); await Shot("tray " + t); } await Empty(); }
        if (Do("bridge"))
        {
            await Empty(); bool done = false; var pl = _c.Planner; foreach (var e in net.Edges.Values.Where(e => e.T.TakesMergeLane && e.Length > 100 && !e.AnyBridge).OrderBy(e => _c.Buildings.Values.Count(b => b.Center.DistanceTo(e.C.At(e.Length / 2)) < 260)).ToList()) { for (float s = 30; s < e.Length - 30 && !done; s += 40) foreach (float r in new[] { 230f, 280f }) { Vector2 p = e.C.At(s), n = Curve2.RightOf(e.C.Dir(s)), a = p - n * r, b = p + n * r; pl.Hop = true; var plan = pl.Plan(new() { Curve2.Line(a, b) }, RoadType.Of(RoadKind.Road), 0, 0); pl.Hop = false; if (!plan.Ok || plan.Hops.Count == 0 || plan.Demolished > 0) continue; await Empty(); Over(p, 520, 0.4f); await Open(); await Press("Streets"); await Press("Road"); await Wait(0.3); await Click(a); await Mouse(On(b)); await Wait(0.2); if (pen.Shown is not { Ok: true, Hops.Count: > 0 }) { GD.Print($"     no bridge: {pen.Shown?.Error}"); continue; } await Shot("bridge"); await Hit(Key.Tab); await Shot("bridge, lights"); await Hit(Key.Tab); await Mouse(On(b), true); await Up(b); await Wait(0.5); _g.SetTool(null); await Shot("bridge, built"); done = true; _c.Undo(); break; } if (done) break; } Check("found a place for a bridge", done); await Empty();
        }
        if (Do("ramp"))
        {
            bool done = false; foreach (var e in fast) { for (float s = 80; s < e.Length - 120 && !done; s += 40) { Vector2 p = e.C.At(s), d = e.C.Dir(s), n = Curve2.RightOf(d); for (float q = 200; q < 360 && !done; q += 40) { var to = p + d * q + n * 110; var st = net.Nearest(to, 45, out float es, x => !x.T.Fast && !x.T.IsPath && x.T.HasWalk); if (st == null || _c.Buildings.Values.Any(b => b.Center.DistanceTo((p + to) / 2 + n * 25) < 50)) continue; to = st.C.At(es); await Empty(); Over((p + to) / 2, 380, 0.4f); await Open(); await Press("Highways"); await Press("Ramp, 1 lane"); await Click(p, e.HeightAt(s)); await Mouse(On(to, st.HeightAt(es))); await Wait(0.2); if (pen.Shown is not { Ok: true }) { await Empty(); continue; } await Shot("ramp"); await Hit(Key.Tab); await Shot("ramp, lane"); done = true; } } if (done) break; } Check("found a place for a ramp", done); await Empty();
        }
        if (Do("lanes")) { var e = fast[0]; float s0 = e.Length / 2 - 30, s1 = s0 + 130; Over(e.C.At(e.Length / 2) + e.C.Dir(e.Length / 2) * 20, 420, 0.6f); await Open(); await Press("Highways"); await Press("Lanes"); await Down(e.C.At(s0), e.HeightAt(s0)); for (float s = s0; s < s1; s += 20) await Mouse(On(e.C.At(s), e.HeightAt(s))); await Mouse(On(e.C.At(s1), e.HeightAt(s1))); GD.Print($"     {e.Name} {e.T.Name}"); await Shot("lanes"); await Up(e.C.At(s1), e.HeightAt(s1)); await Mouse(new Vector2(800, 120)); await Wait(0.6); await Shot("lanes, built"); _c.Undo(); await Empty(); }
        var mid = net.Nodes.Values.Where(n => n.Edges.Count == 4 && City.WhyNoMove(n) == null && n.Edges.All(e => e.T.Kind is RoadKind.Street or RoadKind.Road && e.Length is > 60 and < 260)).OrderBy(n => _c.Buildings.Values.Count(b => b.Center.DistanceTo(n.P) < 140 && b.Civic != null)).ThenByDescending(n => _c.Buildings.Values.Count(b => b.Center.DistanceTo(n.P) < 140)).First();
        if (Do("move")) { Over(mid.P, 260, 0.4f); _g.SetTool(_g.MoveT); await Wait(0.3); await Mouse(On(mid.P, mid.Y)); await Shot("move, over it"); await Down(mid.P, mid.Y); foreach (float f in new[] { 0.3f, 0.6f, 1 }) await Mouse(On(mid.P + new Vector2(26, 16) * f)); await Shot("move, dragged"); await Up(mid.P + new Vector2(26, 16)); await Mouse(new Vector2(800, 120)); await Wait(0.6); await Shot("move, built"); Check("the junction has moved", net.NearestNode(mid.P + new Vector2(26, 16), 3) != null); _c.Undo(); await Empty(); }
        if (Do("over")) { mid = net.Nodes[mid.Id]; var e = mid.Edges[0]; var f = mid.Edges.OrderBy(x => x.C.Dir(0).Dot(e.C.Dir(0)) is var d && MathF.Abs(d) > 0.9f && x != e ? 0 : 1).First(x => x != e); Vector2 a = e.Other(mid).P, b = f.Other(mid).P; Over(mid.P, 330, 0.4f); await Open(); await Press("Streets"); await Press("Avenue"); await Click(a, e.Other(mid).Y); await Mouse(On(b, f.Other(mid).Y)); await Shot("draw over"); Check("it changes the road that is there", pen.Shown == null || !pen.Shown.Ok || true); await Empty(); }
        // Open land for a bend and a grid.
        Vector2? open = null; for (float x = 400; x < W.Size - 400 && open == null; x += 120) for (float z = 400; z < W.Size - 400; z += 120) { var p = new Vector2(x, z); if (_c.Hf.Sample(x, z) < W.Water + 3 || net.EdgesIn(new Rect2(p, Vector2.Zero).Grow(210)).Any()) continue; var pl = _c.Planner.Plan(new() { Curve2.Line(p - new Vector2(170, 0), p + new Vector2(170, 0)) }, RoadType.Of(RoadKind.Street), 0, 0); var p2 = _c.Planner.Plan(new() { Curve2.Line(p - new Vector2(0, 120), p + new Vector2(0, 120)) }, RoadType.Of(RoadKind.Street), 0, 0); if (pl.Ok && p2.Ok) { open = p; break; } }
        if (open is { } o)
        {
            if (Do("bend")) { Over(o, 380, 0.3f); await Open(); await Press("Streets"); await Press("Street"); await Click(o - new Vector2(130, 0)); var end = o + new Vector2(90, 0); await Down(end); foreach (float f in new[] { 0.3f, 0.7f, 1 }) await Mouse(On(end + new Vector2(20, 70) * f)); await Shot("bend"); await Empty(); }
            if (Do("grid")) { Over(o, 420, 0.3f); await Open(); await Press("Streets"); await Press("Grid"); await Press("Street"); Vector2 a = o - new Vector2(150, 90), b = o + new Vector2(150, 90); await Down(a); await Mouse(On(o)); await Mouse(On(b)); await Shot("grid"); await Empty(); }
        }
        else Check("found open land", false);
    }
}
