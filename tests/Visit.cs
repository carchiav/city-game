using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>Plays on in a saved city (--city file) with mouse and keys, a part at a time: --part ramps (draws ramps to and from highways and adds merge lanes), build (a city center, zones, city services, undo), time (lets it run fast), walk (street-level pictures around the middle).</summary>
public partial class Visit : Node3D
{
    Game _g; City _c; string _dir; int _bad; SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    async Task Wait(double s) { for (double t = 0; t < s; t += GetProcessDeltaTime()) await Frame(); }
    void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    async Task Shot(string n, double wait = 0.4) { await Wait(wait); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(_dir, n + ".png")); }
    async Task Mouse(Vector2 at, bool? press = null)
    {
        Game.TestMouse = at; var win = GetWindow().GetFinalTransform() * at; Input.ParseInputEvent(new InputEventMouseMotion { Position = win, GlobalPosition = win }); await Frame(); await Frame();
        if (press is { } d) { Input.ParseInputEvent(new InputEventMouseButton { Position = win, GlobalPosition = win, ButtonIndex = MouseButton.Left, Pressed = d, ButtonMask = d ? MouseButtonMask.Left : 0 }); await Frame(); await Frame(); }
    }
    async Task Click(Vector2 at) { await Mouse(at); await Mouse(at, true); await Mouse(at, false); }
    async Task Hit(Key k, bool ctrl = false) { Input.ParseInputEvent(new InputEventKey { Keycode = k, PhysicalKeycode = k, CtrlPressed = ctrl, Pressed = true }); await Frame(); Input.ParseInputEvent(new InputEventKey { Keycode = k, PhysicalKeycode = k, CtrlPressed = ctrl, Pressed = false }); await Frame(); }
    static IEnumerable<Node> All(Node n) { foreach (var c in n.GetChildren()) { yield return c; foreach (var d in All(c)) yield return d; } }
    async Task Press(string text)
    {
        for (int k = 0; k < 20; k++) { var hit = All(_g.Hud).OfType<Control>().LastOrDefault(c => c.IsVisibleInTree() && c.Size.X > 0 && (c is Button b && b.Text.Trim() == text || c is Label l && l.Text == text)); if (hit != null) { await Click(hit.GetGlobalTransformWithCanvas() * (hit.Size / 2)); return; } await Frame(); }
        Check("a button that says " + text, false);
    }
    Vector2 On(Vector2 p, float y = float.NaN) => _g.Rig.Cam.UnprojectPosition(new Vector3(p.X, float.IsNaN(y) ? _c.Hf.Sample(p.X, p.Y) : y, p.Y));
    void Over(Vector2 at, float dist, float pitch = 1.15f, float yaw = 0) { _g.Rig.Focus = new Vector3(at.X, _c.Hf.Sample(at.X, at.Y), at.Y); _g.Rig.Dist = dist; _g.Rig.Pitch = pitch; _g.Rig.Yaw = yaw; _g.Rig.Jump(); }
    async Task Mail() { while (_c.Current is { } m) { _c.Answer(m, 0); await Frame(); } }
    public override async void _Ready() { try { await Run(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "VISIT GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }

    async Task Run()
    {
        _dir = ProjectSettings.GlobalizePath(ShotRig.Arg("out", "user://visit")); System.IO.Directory.CreateDirectory(_dir); DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.NoFocus, true); DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1600, 900));
        string file = ShotRig.Arg("city"); Game.TestCity = () => SaveGame.Load(file); _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); _c = _g.City; await Mail(); await Wait(1);
        switch (ShotRig.Arg("part", "ramps")) { case "ramps": await Ramps(); break; case "build": await Build(); break; case "time": await Time(); break; case "walk": await Walk(); break; case "panels": await Panels(); break; }
    }

    async Task Ramps()
    {
        _c.Paused = true; _g.HoldHour = 11; int done = 0, tried = 0, lanes = 0; var used = new List<Vector2>();
        foreach (var e in _c.Net.Edges.Values.Where(e => e.T.Fast && e.T.Kind != RoadKind.Ramp && e.Length > 90).OrderByDescending(e => e.Length).Take(80).ToArray())
        {
            if (tried >= 8 || !_c.Net.Edges.ContainsKey(e.Id)) continue; var mid = e.C.At(e.Length / 2); if (used.Any(u => u.DistanceTo(mid) < 170)) continue; var d = e.C.Dir(e.Length / 2); bool on = tried % 2 == 0; if (!e.T.OneWay && tried % 4 > 1) d = -d; var r = new Vector2(-d.Y, d.X); float side = 50 + 25 * (tried % 3), back = 150 + 30 * (tried % 2);
            var far = mid + r * side + (on ? -d : d) * back; if (far.X < 60 || far.Y < 60 || far.X > W.Size - 60 || far.Y > W.Size - 60 || _c.Hf.Sample(far.X, far.Y) < 1 || _c.BuildingsIn(new Rect2(far, Vector2.Zero).Expand(mid).Grow(10)).Any()) continue; used.Add(mid); tried++;
            float hy = e.HeightAt(e.Length / 2); Over((mid + far) / 2, 420); await Wait(0.2); if (_g.Tool != _g.RoadT) await Press("Roads"); await Press("Highways"); await Press("Highway ramp"); int n0 = _c.Net.Edges.Count; var a = on ? far : mid + r * 6; var b = on ? mid + r * 6 : far; float ay = on ? float.NaN : hy, by = on ? hy : float.NaN;
            // Every third one is drawn by hand. The first is taken back and built again.
            bool hand = tried % 3 == 2; string say = ""; float off = 0; var shown = new List<Curve2>(); await Press(hand ? "Freehand" : "Straight"); for (int again0 = 0; again0 < (tried == 1 ? 2 : 1); again0++)
            {
                if (hand)
                {
                    await Mouse(On(a, ay)); await Mouse(On(a, ay), true); var v0 = on ? (b - a).Normalized() : d; for (int i = 1; i <= 24; i++) { float u = i / 24f; var p = on ? a.Lerp(b - d * 60, u).Lerp((b - d * 60).Lerp(b, u), u) : a.Lerp(a + d * 60, u).Lerp((a + d * 60).Lerp(b, u), u); await Mouse(On(p, Mathf.Lerp(float.IsNaN(ay) ? _c.Hf.Sample(a.X, a.Y) : ay, float.IsNaN(by) ? _c.Hf.Sample(b.X, b.Y) : by, u))); }
                    await Mouse(On(b, by)); say = _g.RoadT.Hint; shown = _g.RoadT.Preview?.ToList() ?? new(); await Shot($"ramp{tried}a", 0.15); await Mouse(On(b, by), false);
                }
                else { await Click(On(a, ay)); await Mouse(On(b, by)); say = _g.RoadT.Hint; shown = _g.RoadT.Preview?.ToList() ?? new(); await Shot($"ramp{tried}a", 0.15); await Click(On(b, by)); }
                off = 0; foreach (var x in _c.Net.Edges.Values.Where(x => x.T.Kind == RoadKind.Ramp && shown.Count > 0 && x.C.At(x.Length / 2).DistanceTo((a + b) / 2) < 140 && shown.Min(q => { q.Closest(x.C.At(x.Length / 2), out float dd); return dd; }) < 12)) for (float s = 0; s <= x.Length; s += 3) off = Math.Max(off, shown.Min(q => { q.Closest(x.C.At(s), out float dd); return dd; }));
                if (tried == 1 && again0 == 0) { while (_g.Tool != null) await Hit(Key.Escape); int with = _c.Net.Edges.Count; await Hit(Key.Z, true); await Wait(0.3); Check("undo takes the ramp and its lane away", with > n0 && _c.Net.Edges.Count == n0 && !_c.Net.Edges.Values.Any(x => x.T.TakesMergeLane && x.C.At(x.Length / 2).DistanceTo(mid) < 40 && (x.Merge(0) || x.Merge(1))), $"{n0} roads, {with} with it, {_c.Net.Edges.Count} after"); await Press("Roads"); if (_g.Tool != _g.RoadT) await Press("Roads"); await Press("Highways"); await Press("Highway ramp"); }
            }
            Check($"the {(hand ? "hand-drawn " : "")}ramp lies where the preview was", shown.Count > 0 && off < 0.4f, $"{off:0.00} m off"); while (_g.Tool != null) await Hit(Key.Escape); bool built = _c.Net.Edges.Count > n0; var node = _c.Net.Nodes.Values.Where(n => n.Legs.Any(l => l.E.T.Kind == RoadKind.Ramp) && n.P.DistanceTo(mid) < 60).OrderBy(n => n.P.DistanceTo(mid)).FirstOrDefault(); bool ok = built && node?.Shape == JunctionShape.Merge; if (ok) done++;
            string lane = "none"; float first = ok ? MergeLane.Length(node, node.Legs.First(l => l.E.T.Kind == RoadKind.Ramp).E) : 0; if (ok) { await Press("Roads"); if (_g.Tool != _g.RoadT) await Press("Roads"); await Press("Junctions"); await Press("Merge lane"); await Click(On(node.P, node.Y)); var leg = node.Legs.First(l => l.E.T.Kind == RoadKind.Ramp).E; float m = MergeLane.Length(node, leg); await Click(On(node.P, node.Y)); leg = node.Legs.First(l => l.E.T.Kind == RoadKind.Ramp).E; float again = MergeLane.Length(node, leg); lane = $"{first:0} m as drawn, {m:0} after a click, {again:0} after another"; if (Math.Max(first, Math.Max(m, again)) > 0) lanes++; }
            while (_g.Tool != null) await Hit(Key.Escape); Over(mid + d * 40, 190, 0.8f, MathF.Atan2(r.X, r.Y)); _g.Hud.Visible = false; await Shot($"ramp{tried}b"); _g.Hud.Visible = true; Check($"{(on ? "on" : "off")}-ramp at {e.T.Kind} {e.Name}, {side:0} m aside", ok, $"{(built ? node?.Shape.ToString() ?? "no junction" : "not built")}, merge lane {lane}; hint: {say}");
        }
        Check("ramps were drawn", done > 0, $"{done} of {tried}, {lanes} merge lanes"); await Cars(used);
    }
    async Task Cars(List<Vector2> at) { _c.Paused = false; _c.Speed = 1; if (at.Count > 0) { Over(at[0], 260, 0.8f); await Shot("traffic", 6); } }

    async Task Build()
    {
        _c.Paused = true; var v = Game.Centre(_c); var p = new Vector2(v.X, v.Z); var homes = _c.Buildings.Values.Where(b => b.IsHome).ToList(); if (homes.Count > 0) p = homes.OrderByDescending(b => b.Count).Take(10).Aggregate(Vector2.Zero, (s, b) => s + b.Center) / 10;
        Over(p, 1500); await Wait(0.3); int was = _c.Centers.Count; await Press("Zones"); await Press("City center"); await Mouse(On(p)); await Mouse(On(p), true); await Mouse(On(p + new Vector2(200, 0))); await Mouse(On(p + new Vector2(380, 0))); await Shot("center"); await Mouse(On(p + new Vector2(380, 0)), false); Check("a center was set or resized", _c.Centers.Count > 0, $"{was} before, {_c.Centers.Count} now, radius {_c.Centers.LastOrDefault().R:0}"); await Shot("center set");
        await Hit(Key.Escape); await Press("Services"); await Press("City lots"); int set = 0; foreach (string s in new[] { "City elementary school", "City fire house", "Police post", "Branch library", "Health center" })
        {
            await Press(s); bool ok = false; foreach (var e in _c.Net.Edges.Values.Where(e => e.T.Zonable && e.Length > 70 && !e.AnyBridge).OrderBy(e => e.C.At(e.Length / 2).DistanceTo(p + new Vector2(500, 300))).Take(24).ToArray())
            {
                var m = e.C.At(e.Length / 2); var t = e.C.Dir(e.Length / 2); var q = m + new Vector2(-t.Y, t.X) * (e.T.Half + 14); if (_c.BuildingsIn(new Rect2(q, Vector2.Zero).Grow(26)).Any()) continue; Over(q, 300); await Wait(0.1); int n = _c.Buildings.Count; await Click(On(q)); if (_c.Buildings.Count > n) { ok = true; set++; await Shot("civic " + s); break; }
            }
            Check(s + " was placed", ok);
        }
        while (_g.Tool != null) await Hit(Key.Escape); int b0 = _c.Buildings.Count; await Hit(Key.Z, true); await Wait(0.3); Check("Ctrl+Z takes the last one back", set == 0 || _c.Buildings.Count == b0 - 1, $"{b0} to {_c.Buildings.Count}");
        _c.Paused = false; await Hit(Key.Key3); for (double t = 0; t < 14; t += GetProcessDeltaTime()) { await Mail(); await Frame(); } _c.Paused = true;
        var civ = _c.Buildings.Values.Where(b => b.Civic?.City != null).ToList(); foreach (var b in civ) GD.Print($"  {b.Look}: {b.State}, on {b.Edge?.Name}, y {b.Y:0.0}"); _g.Hud.Visible = false; int i = 0; foreach (var b in civ.Take(4)) { Over(b.Center, 95, 0.55f, MathF.Atan2(b.Front.X, b.Front.Y) + 0.5f); await Shot($"done {i++} {b.Look}", 1.2); }
    }

    async Task Time()
    {
        var c = _c; float pop = c.Population; double day = c.Day, money = c.Money; int frames = 0; double worst = 0, sum = 0; c.Paused = false; await Hit(Key.Key3); var v = Game.Centre(c); var p = new Vector2(v.X, v.Z); double secs = double.Parse(ShotRig.Arg("secs", "60")); int pic = 0;
        for (double t = 0; t < secs; t += GetProcessDeltaTime()) { await Mail(); if (c.Paused) await Hit(Key.Key3); double k = t / secs * MathF.Tau; Over(p + new Vector2(MathF.Cos((float)k), MathF.Sin((float)k)) * 350, 420, 0.7f, (float)k); await Frame(); double dt = GetProcessDeltaTime(); if (t > 3) { frames++; sum += dt; worst = Math.Max(worst, dt); } if (t > (pic + 1) * secs / 5) await Shot($"time{pic++}", 0); }
        int off = c.Buildings.Values.Count(b => b.State == BuildState.Abandoned), dark = c.Buildings.Values.Count(b => !b.Powered); GD.Print($"  {c.Day - day:0} days, people {pop:0} to {c.Population}, money {City.Usd(c.Money - money)}, {sum / Math.Max(1, frames) * 1000:0.0} ms a frame, slowest {worst * 1000:0} ms, abandoned {off}, without power {dark}");
        foreach (var g in c.Buildings.Values.Where(b => b.State == BuildState.Active && b.Count > 0).GroupBy(b => b.Look).OrderByDescending(g => g.Count()).Take(30)) GD.Print($"  {g.Key}: {g.Count()}, {g.Average(b => b.Count):0} each, garage {g.Count(b => b.Garage)}, own places {g.Average(b => City.OwnBays(b)):0.0}");
        c.Paused = true; _g.Hud.Visible = false; _g.HoldHour = 12; int i = 0; foreach (var g in c.Buildings.Values.Where(b => b.State == BuildState.Active && (b.Garage || b.Look is Look.ApartmentMid or Look.MixedTall or Look.OfficeBlock or Look.OfficeHigh)).GroupBy(b => b.Look).OrderByDescending(g => (int)g.Key).Take(6)) { var b = g.OrderByDescending(x => x.Id).First(); float h = BuildingFactory.HeightFor(b.Look, b.Spec.Stage); Over(b.Center, 90 + h * 1.2f, 0.7f, MathF.Atan2(b.Front.X, b.Front.Y) + 0.5f); await Shot($"new {i} {b.Look}", 1); Over(b.Center, 80 + h, 0.85f, MathF.Atan2(-b.Front.X, -b.Front.Y) + 0.4f); await Shot($"new {i++} {b.Look} back", 0.8); }
        Over(p, 900, 0.35f, 0.6f); await Shot("skyline", 1.5); Check("the city keeps its people", c.Population > pop * 0.8f);
    }

    /// <summary>Opens everything in the bar at the top right and every map, and clicks on houses, roads, junctions, cars and people.</summary>
    async Task Panels()
    {
        _c.Paused = false; _c.Speed = 1; _g.HoldHour = 17; var v = Game.Centre(_c); var p = new Vector2(v.X, v.Z); Over(p, 420, 0.8f); await Wait(1); int i = 0;
        var bar = All(_g.Hud).OfType<Button>().Where(b => b.IsVisibleInTree() && b.GetGlobalRect().Position.Y < 60 && b.GetGlobalRect().Position.X > 900).ToList(); foreach (var b in bar) { string tip = b.TooltipText.Split((char)10)[0]; if (!IsInstanceValid(b) || !b.IsVisibleInTree()) { GD.Print("  gone: " + tip); continue; } await Click(b.GetGlobalTransformWithCanvas() * (b.Size / 2)); await Shot($"p{i++:00} bar", 0.5); GD.Print($"  p{i - 1:00}: {tip}"); if (IsInstanceValid(b) && b.IsVisibleInTree()) { bool open = _g.Hud.WindowOpen; await Hit(Key.Escape); await Wait(0.15); if (open) Check("Esc closes " + tip, !_g.Hud.WindowOpen, $"focus {GetViewport().GuiGetFocusOwner()}, paused {_c.Paused}, tool {_g.Tool}"); } while (_g.Tool != null) await Hit(Key.Escape); }
        var busy = _c.Net.Edges.Values.Where(e => !e.T.IsPath && !e.T.Fast).OrderByDescending(e => e.TotalCars).First(); var spots = new List<(string, Vector2, float)> { ("road", busy.C.At(busy.Length / 2), busy.HeightAt(busy.Length / 2)), ("junction", busy.B.P, busy.B.Y) }; foreach (var g in _c.Buildings.Values.Where(b => b.State == BuildState.Active).GroupBy(b => b.Look).OrderByDescending(g => g.Count()).Take(9)) { var b = g.OrderByDescending(x => x.Id).First(); spots.Add((b.Look.ToString(), b.Center, b.Y + 3)); }
        foreach (var (what, at, y) in spots) { Over(at, 150, 0.9f); await Wait(0.4); await Click(On(at, y)); await Shot($"q{i++:00} {what}", 0.5); await Hit(Key.Escape); }
        if (_g.Life.Cars.FirstOrDefault(c => !c.Off && c.Line == null) is { } car) { Over(new Vector2(car.Pos.X, car.Pos.Z), 60, 0.7f); await Frame(); _c.Paused = true; await Frame(); await Click(On(new Vector2(car.Pos.X, car.Pos.Z), car.Pos.Y + 0.7f)); _c.Paused = false; await Shot($"q{i++:00} car", 1); }
    }

    async Task Walk()
    {
        _c.Paused = false; _c.Speed = 1; _g.HoldHour = 9; _g.Hud.Visible = false; var v = Game.Centre(_c); var p = new Vector2(v.X, v.Z); int i = 0; var seen = new List<Vector2>(); int n = int.Parse(ShotRig.Arg("spots", "14"));
        foreach (var b in _c.Buildings.Values.Where(b => b.State == BuildState.Active && b.Edge != null).OrderBy(b => Rnd(b.Id)).ToArray()) { if (i >= n) break; if (seen.Any(s => s.DistanceTo(b.Center) < 130)) continue; seen.Add(b.Center); Over(b.Center + b.Front * 14, i % 3 == 0 ? 130 : 60, i % 3 == 0 ? 0.75f : 0.38f, MathF.Atan2(b.Front.X, b.Front.Y) + 0.6f - 1.2f * (i % 2)); GD.Print($"  {i}: {b.Look} {b.Name} y {b.Y:0.0}; next to it: {string.Join(", ", _c.BuildingsIn(new Rect2(b.Center, Vector2.Zero).Grow(45)).Where(x => x != b).Select(x => $"{x.Look} {x.State} {x.Age:0} days {x.Spec.Stage} y {x.Y:0.0} ground {_c.Hf.Sample(x.Center.X, x.Center.Y):0.0}"))}"); await Shot($"walk{i++:00}", 2); }
    }
    static uint Rnd(int id) => (uint)id * 2654435761u;
}