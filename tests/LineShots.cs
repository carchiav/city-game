using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>Pictures of a line being drawn in a saved city, with the real mouse. --city file --out folder --kind Bus,Subway</summary>
public partial class LineShots : Node
{
    Game _g; City _c; string _dir; int _bad; public override async void _Ready() { try { await All(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "SHOTS GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }
    async Task Frame() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); async Task Wait(double s) { for (double t = 0; t < s; t += GetProcessDeltaTime()) await Frame(); }
    async Task Shot(string n) { await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(_dir, n + ".png")); }
    async Task Mouse(Vector2 at, bool? press = null)
    {
        Game.TestMouse = at; var win = GetWindow().GetFinalTransform() * at; Input.ParseInputEvent(new InputEventMouseMotion { Position = win, GlobalPosition = win }); await Frame(); await Frame();
        if (press is { } d) { Input.ParseInputEvent(new InputEventMouseButton { Position = win, GlobalPosition = win, ButtonIndex = MouseButton.Left, Pressed = d, ButtonMask = d ? MouseButtonMask.Left : 0 }); await Frame(); await Frame(); }
    }
    Vector2 On(Vector2 p) => _g.Rig.Cam.UnprojectPosition(new Vector3(p.X, _c.Hf.Sample(p.X, p.Y), p.Y));
    async Task All()
    {
        _dir = ShotRig.Arg("out"); foreach (var f in System.IO.Directory.GetFiles(_dir, "*.png")) System.IO.File.Delete(f); DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1600, 900)); Game.TestCity = () => { var c = SaveGame.Load(ShotRig.Arg("city")); for (int i = 0; i < 3; i++) c.TrafficNow(); return c; }; _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); _c = _g.City; while (_c.Current is { } m) _c.Answer(m, 0); _c.Paused = true; _c.Money = 2e9;
        foreach (var name in ShotRig.Arg("kind", "Bus,Subway").Split(','))
        {
            var k = Enum.Parse<TransitKind>(name); var hoods = _c.Hoods.OrderByDescending(h => h.People + h.Jobs).ToList(); List<Vector2> at = null; foreach (var a in hoods.Take(12)) { var l = new List<Vector2> { a.Center }; foreach (var b in hoods.OrderBy(h => h.Center.DistanceTo(a.Center))) if (l.Count < 3 && b.Center.DistanceTo(l[^1]) is > 650 and < 1500 && l.All(q => q.DistanceTo(b.Center) > 600)) l.Add(b.Center); if (l.Count < 3) continue; at = l; if (_c.PlanStop(k, null, null, 0, l[0]) is { Ok: true } f && _c.PlanStop(k, null, f, 1, l[1]) is { Ok: true }) break; } if (at == null) { _bad++; GD.Print("BAD  no place for " + k); continue; }
            var mid = (at[0] + at[1] + at[2]) / 3; _g.Rig.Focus = new Vector3(mid.X, _c.Hf.Sample(mid.X, mid.Y), mid.Y + 200); _g.Rig.Dist = 3000; _g.Rig.Pitch = 1.3f; _g.Rig.Yaw = 0; _g.Rig.Jump(); _g.LineT.Start(k); _g.SetTool(_g.LineT); await Wait(1);
            for (int i = 0; i < 3; i++) { await Mouse(On(at[i])); double most = 0, sum = 0; for (int f = 0; f < 60; f++) { await Mouse(On(at[i]) + new Vector2(f % 20, 0)); most = Math.Max(most, GetProcessDeltaTime()); sum += GetProcessDeltaTime() / 60; } await Mouse(On(at[i])); await Wait(1); GD.Print($"  {k} {i + 1}: {_g.LineT.Next?.Error ?? "ok"}, frames of {sum * 1000:0} ms, slowest {most * 1000:0} ms, at {On(at[i])}"); await Shot($"{name} {i + 1}"); await Mouse(On(at[i]), true); await Mouse(On(at[i]), false); await Wait(0.3); }
            _g.Tool.Cancel(); await Wait(0.5); await Shot($"{name} done");
        }
        _g.SetTool(null); _g.Hud.Show("lines"); await Wait(0.5); await Shot("lines"); _g.Hud.CloseWindow(); _g.SetView(DataView.Transit); await Wait(1); await Shot("map");
    }
}