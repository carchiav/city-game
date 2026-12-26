using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>A click counts where it happened, also when the pointer is somewhere else by the time the game gets to it, and in a window of any size.</summary>
public partial class ClickSpot : Node3D
{
    Game _g; int _bad;
    async Task Frames(int n) { for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
    public override async void _Ready() { try { await Run(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "CLICK SPOT GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }
    async Task Run()
    {
        Game.TestCity = () => { var c = Game.Fresh("Click spot", MapKind.Plains, 5, Difficulty.Relaxed); c.ChapterDay = 1; return c; };
        _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frames(1); var city = _g.City; while (city.Current is { } m) city.Answer(m, 0); city.Paused = true;
        foreach (var size in new[] { new Vector2I(1600, 900), new Vector2I(1280, 720), new Vector2I(1100, 900) })
        {
            GetWindow().Size = size; await Frames(20); _g.SetTool(_g.RoadT); await Frames(3);
            var see = GetViewport().GetVisibleRect().Size;
            foreach (var part in new[] { new Vector2(0.4f, 0.3f), new Vector2(0.6f, 0.45f) })
            {
                var at = see * part; var win = GetWindow().GetFinalTransform() * at; var o = _g.Rig.Cam.ProjectRayOrigin(at); var d = _g.Rig.Cam.ProjectRayNormal(at); if (!city.Hf.Raycast(o, d, out var hit)) { _bad++; GD.Print("BAD  no ground there"); continue; }
                Input.ParseInputEvent(new InputEventMouseButton { Position = win, GlobalPosition = win, ButtonIndex = MouseButton.Left, Pressed = true, ButtonMask = MouseButtonMask.Left }); Input.FlushBufferedEvents();
                var got = (Vector2)typeof(Game).GetField("_hover", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(_g)!; float off = got.DistanceTo(new Vector2(hit.X, hit.Z)); bool ok = off < 1; if (!ok) _bad++;
                GD.Print($"{(ok ? "ok  " : "BAD ")} window {size}, clicked {at.Round()} with the pointer at {GetViewport().GetMousePosition().Round()}: {off:0.0} m off");
                Input.ParseInputEvent(new InputEventMouseButton { Position = win, GlobalPosition = win, ButtonIndex = MouseButton.Left, Pressed = false }); Input.FlushBufferedEvents(); _g.SetTool(null); _g.SetTool(_g.RoadT); await Frames(2);
            }
        }
    }
}