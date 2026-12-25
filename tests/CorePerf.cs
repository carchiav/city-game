using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>What a downtown costs to draw: frame time, triangles, draw calls and video memory at a spot. --city file, --at x,z</summary>
public partial class CorePerf : Node3D
{
    Game _g; async Task Frame() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    public override async void _Ready() { try { await Run(); } catch (Exception e) { GD.Print("BAD  stopped: " + e); } GetTree().Quit(); }
    async Task Run()
    {
        DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.NoFocus, true); DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1600, 900)); Game.TestCity = () => { var q = SaveGame.Load(Qa.City); q.CivicSize = BuildingFactory.CivicSize; q.NameMaker = Names.Make; return q; };
        _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); var c = _g.City; while (c.Current is { } m) { c.Answer(m, 0); await Frame(); } _g.Hud.Visible = false; DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled); Engine.MaxFps = 0; _g.HoldHour = 15; c.Paused = true; var at = c.Centers.First(x => x.Kind == CenterKind.Downtown).P;
        foreach (int preset in new[] { 0, 3 })
        {
            Gfx.Set((GfxPreset)preset); foreach (var (what, dist, pitch, yaw) in new[] { ("close", 330f, 0.45f, 2.4f), ("skyline", 900f, 0.32f, 0.6f) })
            {
                _g.Rig.Focus = new Vector3(at.X, c.Hf.Sample(at.X, at.Y), at.Y); _g.Rig.Dist = dist; _g.Rig.Yaw = yaw; _g.Rig.Pitch = pitch; _g.Rig.Jump(); ulong a = Time.GetTicksUsec(); while (Time.GetTicksUsec() - a < 4_000_000) await Frame(); var l = new System.Collections.Generic.List<double>(); ulong was = Time.GetTicksUsec(); a = was; while (was - a < 3_000_000) { await Frame(); ulong now = Time.GetTicksUsec(); l.Add((now - was) / 1000.0); was = now; } l.Sort();
                GD.Print($"preset {preset} {what}: middle frame {l[l.Count / 2]:0.00} ms, slowest 5% {l[(int)(l.Count * 0.95)]:0.00}, {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame) / 1e6:0.00}M triangles, {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame)} draws, {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.VideoMemUsed) / 1048576:0} MB video");
            }
        }
    }
}