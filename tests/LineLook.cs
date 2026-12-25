using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>Draws a bus line and a streetcar line with the mouse, looks at the lines window, and follows the vehicles to their stops.</summary>
public partial class LineLook : Node3D
{
    int _bad; string _dir; Game _g; City _c; SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); } async Task Wait(int n) { for (int i = 0; i < n; i++) await Frame(); }
    async Task Shot(string n) { await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(_dir, n + ".png")); }
    public override async void _Ready() { try { await All(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "LINES LOOK GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }
    static Vector2 At(float x, float z) => new(4096 + x, 4096 + z);
    async Task Tap(Vector2 p) { _g.Tool.Hover(p, false); _g.Tool.Click(p, true); _g.Tool.Hover(p, false); _g.Tool.Click(p, false); await Frame(); } void Look(float x, float z, float dist, float pitch, float yaw = 0.4f) { _g.Rig.Focus = new Vector3(4096 + x, 14, 4096 + z); _g.Rig.Dist = dist; _g.Rig.Pitch = pitch; _g.Rig.Yaw = yaw; _g.Rig.Jump(); }
    async Task All()
    {
        _dir = ProjectSettings.GlobalizePath(ShotRig.Arg("out", "user://lines")); System.IO.Directory.CreateDirectory(_dir); DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1600, 900)); Game.TestCity = () => { var c = LineTest.Make(1, 14000); foreach (var e in c.Net.Edges.Values.ToList()) if (MathF.Abs(e.C.At(e.Length / 2).Y - 4096) < 5 && e.C.At(e.Length / 2).X < 4096 + 1490) c.SetExtra(e, RoadOpt.Tram, true, out _); SimTest.Civic(c, CityGame.Look.TramDepot, At(-700, 60)); SimTest.Civic(c, CityGame.Look.BusDepot, At(-1260, 330)); c.FinishAll(); for (int i = 0; i < 8; i++) { c.StepDay(); c.TrafficNow(); } while (c.Hour is < 7.6f or > 8.6f) { c.StepDay(); c.TrafficDone(); } return c; };
        _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); _c = _g.City; while (_c.Current is { } m) _c.Answer(m, 0); _g.HoldHour = 9.5f; _c.Paused = true; Look(-1240, 0, 900, 1.0f); _g.Hud.OpenGroup("Transit"); await Wait(20); await Shot("tray"); _g.Hud.Show("lines"); await Wait(20); await Shot("no lines yet"); Check("nothing runs before a line is drawn", _c.Lines.Count == 0); _g.Hud.CloseWindow();
        _g.LineT.Start(TransitKind.Bus); _g.SetTool(_g.LineT); foreach (var p in new[] { At(-1440, 0), At(-1260, 0), At(-1080, 0), At(1060, 0) }) await Tap(p); _g.Tool.Hover(At(1300, 0), false); await Wait(8); await Shot("drawing"); await Tap(At(1300, 0)); Check("the line has five stops and runs", _c.MyLines.Count == 1 && _c.MyLines[0].Stops.Count == 5 && _c.MyLines[0].Trouble == null, _c.MyLines.FirstOrDefault()?.Trouble ?? ""); _g.Tool.Cancel(); var l = _c.MyLines[0];
        _g.LineT.Edit(l); _g.SetTool(null); _g.SetTool(_g.LineT); _g.LineT.Edit(l); await Tap(At(-1260, 0)); Check("a click takes a stop out", l.Stops.Count == 4); await Tap(At(-1260, 0)); Check("a click puts one in between", l.Stops.Count == 5 && l.Stops[1].P.DistanceTo(At(-1260, 0)) < 20, string.Join(" ", l.Stops.Select(s => $"{s.P.X - 4096:0}"))); _g.Tool.Hover(l.Stops[1].P, false); _g.Tool.Click(l.Stops[1].P, true); _g.Tool.Hover(At(-1200, 0), false); _g.Tool.Click(At(-1200, 0), false); Check("pulling moves one", l.Stops.Count == 5 && l.Stops[1].P.DistanceTo(At(-1200, 0)) < 30, $"{l.Stops[1].P.X - 4096:0}"); _g.Tool.Cancel();
        _g.LineT.Start(TransitKind.Streetcar); _g.SetTool(null); _g.SetTool(_g.LineT); foreach (var p in new[] { At(-1380, 0), At(-900, 0), At(-300, 0), At(400, 0), At(1180, 0) }) await Tap(p); _g.Tool.Cancel(); _g.SetTool(null); for (int i = 0; i < 6; i++) { _c.TrafficNow(); } _g.Hud.Show("lines"); await Wait(30); await Shot("lines of your own"); _g.Hud.CloseWindow();
        // On the street: stops with people, buses and streetcars that call there.
        _c.Paused = false; _c.Speed = 1; foreach (var (kind, name) in new[] { (TransitKind.Bus, "bus"), (TransitKind.Streetcar, "streetcar") })
        {
            var line = _c.Lines.First(x => x.Kind == kind); Car ride = null; double t = 0; foreach (var s in line.Stops.Concat(line.Stops)) { if (ride != null) break; Look(s.P.X - 4096, s.P.Y - 4096, 150, 0.7f); for (int i = 0; i < 25 && ride == null; i++) { await Frame(); ride = _g.Life.Cars.FirstOrDefault(v => v.Line?.Kind == kind && !v.Gone); } } _c.Speed = 2; bool open = false; while (ride != null && t < 40 && !open) { await Frame(); t += GetProcessDeltaTime(); if (ride.Gone) break; _g.Rig.Focus = ride.Pos; _g.Rig.Dist = 40; _g.Rig.Pitch = 0.45f; _g.Rig.Jump(); open = ride.Doors > 0.7f; } _c.Speed = 1; Check($"a {name} calls at its stop", open, ride == null ? "none seen" : $"after {t:0} s, {ride.V:0.0} m/s, next to {line.Stops.OrderBy(s => s.P.DistanceSquaredTo(new Vector2(ride.Pos.X, ride.Pos.Z))).First().Name}"); await Shot(name + " at stop");
        }
        _g.SetView(DataView.Transit); Look(-100, 0, 2600, 1.1f, 0); await Wait(20); await Shot("transit map");
    }
}
