using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>Plays the first months of a new city from the title screen, with nothing but mouse and key events.</summary>
public partial class Play : Node3D
{
    Game _g; string _dir; int _fail, _n;
    SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    async Task Wait(double s) { for (double t = 0; t < s; t += GetProcessDeltaTime()) await Frame(); }
    async Task Mouse(Vector2 at, bool? press = null)
    {
        Game.TestMouse = at; var win = GetWindow().GetFinalTransform() * at; if (_n++ < 3) GD.Print($"    mouse {at} -> {win}, screen way {GetViewport().GetScreenTransform() * at}, window {GetWindow().Size}, sees {GetViewport().GetMousePosition()} {GetViewport().GuiGetHoveredControl()?.GetType().Name}"); Input.ParseInputEvent(new InputEventMouseMotion { Position = win, GlobalPosition = win }); await Frame(); await Frame();
        if (press is { } d) { Input.ParseInputEvent(new InputEventMouseButton { Position = win, GlobalPosition = win, ButtonIndex = MouseButton.Left, Pressed = d, ButtonMask = d ? MouseButtonMask.Left : 0 }); await Frame(); await Frame(); }
    }
    async Task Click(Vector2 at) { await Mouse(at); await Mouse(at, true); await Mouse(at, false); }
    static IEnumerable<Node> All(Node n) { foreach (var c in n.GetChildren()) { yield return c; foreach (var d in All(c)) yield return d; } }
    async Task<bool> Press(string text, bool must = true)
    {
        // The last match is the one drawn on top.
        for (int k = 0; k < 40; k++)
        {
            var hit = All(_g).OfType<Control>().LastOrDefault(c => c.IsVisibleInTree() && c.Size.X > 0 && (c is Button b && b.Text.Trim() == text || c is Label l && l.Text == text)); if (hit != null) { GD.Print($"  click {text}"); await Click(hit.GetGlobalTransformWithCanvas() * (hit.Size / 2)); return true; }
            await Frame();
        }
        if (must) { _fail++; GD.Print($"BAD  nothing on screen says \"{text}\""); } return false;
    }
    Vector2 On(Vector2 p) => _g.Rig.Cam.UnprojectPosition(new Vector3(p.X, _g.City.Hf.Sample(p.X, p.Y), p.Y));
    async Task Esc() { if (_g.Tool == null) return; Input.ParseInputEvent(new InputEventKey { Keycode = Key.Escape, Pressed = true }); await Frame(); Input.ParseInputEvent(new InputEventKey { Keycode = Key.Escape, Pressed = false }); await Wait(0.15); }
    async Task Shot(string n) { await Wait(0.4); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(_dir, n + ".png")); }
    void Check(string n, bool ok, string more = "") { if (!ok) _fail++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n} {more}"); }
    async Task Mail() { for (int k = 0; k < 6 && _g.City.Current is { } m; k++) { GD.Print($"  letter: {m.Title}"); var (n, tip, _) = m.Choices[0]; if (!await Press(tip == null ? n : $"{n}\n{tip}")) break; await Wait(0.3); } }

    public override async void _Ready()
    {
        _dir = ProjectSettings.GlobalizePath(ShotRig.Arg("out", "user://play")); System.IO.Directory.CreateDirectory(_dir); DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1600, 900)); Game.TestCity = null; _g = new Game(); AddChild(_g);
        while (_g.City == null || _g.Busy) await Frame(); await Wait(1.5); await Shot("1 title"); await Press("New city"); GD.Print($"    sees {GetViewport().GetMousePosition()} {GetViewport().GuiGetHoveredControl()}"); await Shot("2 new city"); if (ShotRig.Arg("probe") != "") { GetTree().Quit(); return; } await Press("Found the city"); await Wait(0.5); while (_g.Busy) await Frame(); await Wait(1.5); var c = _g.City; double start = c.Money;
        Check("a city was founded", _g.Playing, $"{c.Name}, {(MapKind)c.MapKindId}, {City.Usd(c.Money)}, debt {City.Usd(c.Debt)}"); await Shot("3 first letter"); await Mail(); await Shot("4 first view");
        // Look down on the start, with the nearest map edge in sight.
        var v = Game.Centre(c); var p = new Vector2(v.X, v.Z); float l = p.X, r = W.Size - p.X, t = p.Y, b = W.Size - p.Y, m = Math.Min(Math.Min(l, r), Math.Min(t, b)); var e = m == l ? new Vector2(0, p.Y) : m == r ? new Vector2(W.Size, p.Y) : m == t ? new Vector2(p.X, 0) : new Vector2(p.X, W.Size); var d = (p - e).Normalized(); var s = new Vector2(-d.Y, d.X);
        void Over(Vector2 at, float dist) { _g.Rig.Focus = new Vector3(at.X, 0, at.Y); _g.Rig.Dist = dist; _g.Rig.Pitch = 1.1f; _g.Rig.Yaw = 0; _g.Rig.Jump(); }
        c.Paused = false; Over(e + d * 200, 1700); await Wait(0.5); await Press("Roads"); await Wait(0.2); await Press("Road"); await Click(On(e + d * 4)); Over(p - d * 60, 1300); await Wait(0.3); await Mouse(On(p - d * 150)); await Shot("5 drawing the link"); await Click(On(p)); Check("the link road was built", c.Net.Edges.Count > 0, $"{c.Net.Edges.Count} pieces, {City.Usd(start - c.Money)}");
        await Esc();
        Over(p - d * 170, 900); await Wait(0.4); if (_g.Tool != _g.RoadT) await Press("Roads"); await Press("Street"); int n0 = c.Net.Edges.Count;
        foreach (float k in new[] { 0f, 112, 224 }) { await Click(On(p - d * k - s * 200)); await Click(On(p - d * k + s * 200)); await Esc(); if (_g.Tool != _g.RoadT) { await Press("Roads"); await Press("Street"); } }
        Check("three streets were built", c.Net.Edges.Count >= n0 + 6, $"{c.Net.Edges.Count} pieces"); await Shot("6 streets");
        async Task Zone_(string name, Vector2 a, Vector2 q) { await Press(name); await Mouse(On(a)); await Mouse(On(a), true); await Mouse(On((a + q) / 2)); await Mouse(On(q)); await Mouse(On(q), false); }
        Over(p - d * 112 + new Vector2(0, 80), 1000); await Wait(0.3); await Press("Zones"); await Wait(0.2); /* everything to drag over is above the panel, whichever way the city faces */ string Card(Zone z) => Hud.ZoneInfo.First(q => q.z == z).name; string home = Card(Zone.ResLow), shop = Card(Zone.ComLow), ind = Card(Zone.IndMed);
        await Zone_(home, p + d * 50 - s * 210, p - d * 160 + s * 5 + s * 205); await Zone_(shop, p - d * 175 - s * 10, p - d * 275 - s * 210); await Zone_(ind, p - d * 175 + s * 10, p - d * 275 + s * 210); int zoned = c.Zones.Strips.Values.Sum(x => x.Sum(y => y.Cells.Count(z => z != null && z.Zone != Zone.None))); Check("plots were zoned", zoned > 300, $"{zoned} plots"); await Shot("7 zones");
        await Press("Utilities"); await Wait(0.2); await Press("Wind turbine"); await Click(On(p - d * 330 - s * 30)); await Press("Water tower"); await Click(On(p - d * 330 + s * 30)); Check("power and water were placed", c.Buildings.Values.Count(x => x.Civic != null) >= 2, string.Join(", ", c.Buildings.Values.Where(x => x.Civic != null).Select(x => x.Look))); await Shot("8 utilities");
        while (_g.Tool != null) { Input.ParseInputEvent(new InputEventKey { Keycode = Key.Escape, Pressed = true }); await Wait(0.1); } _g.Hud.CloseWindow(); Input.ParseInputEvent(new InputEventKey { Keycode = Key.Key3, Pressed = true }); double day = c.Day; double q = 0; for (; q < 130 && c.Population < 120; q += GetProcessDeltaTime()) { if (c.Current != null) await Mail(); if (c.Paused) Input.ParseInputEvent(new InputEventKey { Keycode = Key.Key3, Pressed = true }); await Frame(); }
        Check("people moved in", c.Population > 50, $"{c.Population} people, {c.Jobs} jobs, {City.Usd(c.Money)}, {c.Day - day:0} days in {q:0} s"); Over(p - d * 100, 520); _g.Rig.Pitch = 0.6f; _g.Rig.Jump(); await Wait(1.5); await Shot("9 first homes");
        // Click a real person or car, then a house.
        var who = _g.Life.Walkers.FirstOrDefault(); if (who != null) { c.Paused = true; await Wait(0.2); who = _g.Life.Walkers.FirstOrDefault(x => !x.Gone) ?? who; _g.Rig.Focus = who.Pos; _g.Rig.Dist = 26; _g.Rig.Pitch = 1.15f; /* from high up, so no house stands in front of them */ for (int k = 0; k < 8; k++) { _g.Rig.Yaw = k * 0.785f; _g.Rig.Jump(); await Wait(0.1); var from = _g.Rig.Cam.GlobalPosition; if (!c.Trees.Chunks[TreeField.ChunkIndex(who.Pos.X, who.Pos.Z)].Any(q => { var h = new Vector2(q.X, q.Z); var a = new Vector2(from.X, from.Z); var z = new Vector2(who.Pos.X, who.Pos.Z); return Geometry2D.GetClosestPointToSegment(h, a, z).DistanceTo(h) < q.Height * 0.5f; }) && _g.Life.PickAt(from, (who.Pos + Vector3.Up * 0.9f - from).Normalized(), 200) != null) break; } await Click(_g.Rig.Cam.UnprojectPosition(who.Pos + Vector3.Up * 0.9f)); await Wait(0.5); Check("a clicked person tells their story", _g.Life.Who != null || c.Friends.Count > 0, $"tool {_g.Tool?.GetType().Name ?? "none"}, gone {who.Gone}, at {_g.Rig.Cam.UnprojectPosition(who.Pos + Vector3.Up * 0.9f)}, over {GetViewport().GuiGetHoveredControl()?.GetType().Name ?? "nothing"}, letter {c.Current?.Title ?? "none"}, ray finds {(_g.Life.PickAt(_g.Rig.Cam.GlobalPosition, (who.Pos + Vector3.Up * 0.9f - _g.Rig.Cam.GlobalPosition).Normalized(), 200) != null)}"); await Shot("10 a person"); }
        GD.Print(_fail == 0 ? "PLAYTEST GOOD" : $"{_fail} PROBLEMS"); GetTree().Quit();
    }
}