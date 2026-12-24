using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>The city from high above by day and at night: pictures, how long a frame takes, and what is drawn. --city file, --out folder, --preset 0..3, --only day|night</summary>
public partial class Above : Node3D
{
    Game _g; async Task Frame() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    public override async void _Ready() { try { await Run(); } catch (Exception e) { GD.Print("BAD  stopped: " + e); } GetTree().Quit(); }
    async Task Run()
    {
        DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.NoFocus, true); DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1600, 900)); string dir = ShotRig.Arg("out"); System.IO.Directory.CreateDirectory(dir); string file = ShotRig.Arg("city"); Game.TestCity = () => { var q = SaveGame.Load(file); q.CivicSize = BuildingFactory.CivicSize; q.NameMaker = Names.Make; return q; };
        _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); Gfx.Set((GfxPreset)int.Parse(ShotRig.Arg("preset", "3"))); var c = _g.City; while (c.Current is { } m) { c.Answer(m, 0); await Frame(); } _g.Hud.Visible = false; DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled); Engine.MaxFps = 0; double t0 = Time.GetTicksMsec(); while (_g.Blds.Waiting > 0 && Time.GetTicksMsec() - t0 < 30000) await Frame();
        var mid = c.Buildings.Values.Aggregate(Vector2.Zero, (a, b) => a + b.FrontMid) / Math.Max(1, c.Buildings.Count); c.Paused = false; c.Speed = 1; string only = ShotRig.Arg("only", "");
        foreach (var (name, hour) in new[] { ("day", 17f), ("night", 21f) }) if (only == "" || only == name)
        {
            _g.HoldHour = hour; for (int i = 0; i < 3; i++) await Frame(); c.WarmUp();
            foreach (var (what, dist, pitch) in new[] { ("street", 260f, 0.6f), ("town", 1100f, 0.8f), ("high", 2300f, 0.95f), ("higher", 3400f, 1.1f), ("top", 5000f, 1.2f), ("side", 2300f, 0.35f) })
            {
                _g.Rig.Focus = new Vector3(mid.X, c.Hf.Sample(mid.X, mid.Y), mid.Y); _g.Rig.Dist = dist; _g.Rig.Yaw = 0.6f; _g.Rig.Pitch = pitch; _g.Rig.Jump(); ulong a = Time.GetTicksUsec(); while (Time.GetTicksUsec() - a < 3_000_000) await Frame(); int n = 0; a = Time.GetTicksUsec(); while (Time.GetTicksUsec() - a < 1_000_000) { await Frame(); n++; }
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(dir, $"{name} {what}.png")); GD.Print($"{name} {what}: {1000f / n:0.0} ms a frame, simulation {_g.SimMs:0.0} ms, {_g.Life.Cars.Count} cars near by, {_g.Far.Shown} far away, {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame) / 1e6:0.0}M triangles");
            }
        }
    }
}