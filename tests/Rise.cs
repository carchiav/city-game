using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>Watches buildings go up at the game's own speed: how long each takes, whether it grows evenly from picture to picture, and what it looks like on the way.</summary>
public partial class Rise : Node3D
{
    Game _g; City _c; SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    public override async void _Ready() { try { await All(); } catch (Exception e) { GD.Print("BAD  stopped: " + e); } GetTree().Quit(); }
    async Task All()
    {
        string dir = ShotRig.Arg("out"); System.IO.Directory.CreateDirectory(dir); DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.NoFocus, true); DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1600, 900)); DisplayServer.WindowSetPosition(new Vector2I(-4000, 100)); var all = new List<Building>();
        Game.TestCity = () =>
        {
            var c = City.Founded(Difficulty.Relaxed, 4); c.Name = "Rise"; c.CivicSize = BuildingFactory.CivicSize; c.NameMaker = Names.Make; c.Free = true; c.ChapterDay = 1; for (int i = 0; i < c.Hf.H.Length; i++) c.Hf.H[i] = 14; c.Prepare(); SimTest.Road(c, RoadKind.Road, new Vector2(3900, 4000), new Vector2(4200, 4000)); int k = 0;
            foreach (var (look, stage) in new[] { (Look.House, 2), (Look.WalkUp, 3), (Look.Workshop, 3), (Look.OfficeLow, 5) }) { var (w0, w1, d0, d1) = Lots.SizeWish(look, stage); int d = Math.Min(d1, d0 + 1); var b = c.PlaceFree(look, stage, 2, 3 + k, new Vector2(3960 + k * 46, 4000 + 9 + d * 4), -MathF.PI / 2, w0, d, false); k++; if (b == null) { GD.Print("BAD  no " + look); continue; } b.State = BuildState.Construction; b.Progress = 0; b.Occupancy = 1; b.Powered = b.Watered = true; all.Add(b); }
            return c;
        };
        _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); _c = _g.City; while (_c.Current is { } m) _c.Answer(m, 0); _g.Hud.Visible = false; _g.HoldHour = 15; _g.Life.Empty = true; _c.Paused = true; _g.Rig.Focus = new Vector3(4030, 14, 4012); _g.Rig.Dist = 120; _g.Rig.Pitch = 0.55f; _g.Rig.Yaw = 3.3f; _g.Rig.Jump(); for (int i = 0; i < 60 || _g.Blds.Waiting > 0 && i < 1500; i++) await Frame();
        _c.Speed = int.Parse(ShotRig.Arg("speed", "1")); _c.Paused = false; int shotNow = 0; float t = 0, shot = 0; int n = 0; var was = all.ToDictionary(b => b, b => 0f); var done = new Dictionary<Building, float>(); var steps = all.ToDictionary(b => b, b => new List<(float ds, float dt)>()); float every = float.Parse(ShotRig.Arg("every", "4"));
        while (t < float.Parse(ShotRig.Arg("secs", "60")) && done.Count < all.Count)
        {
            await Frame(); float dt = (float)GetProcessDeltaTime(); t += dt; foreach (var b in all) { if (done.ContainsKey(b)) continue; float now = b.Rise(_c.BeatTime); if (!b.Rising) { done[b] = t; continue; } if (shotNow == 0 && now < 1) steps[b].Add((now - was[b], dt)); was[b] = now; } /* a picture takes long, and whoever is up waits for the next beat */ shotNow = Math.Max(0, shotNow - 1);
            if (t >= shot && n < 16) { shotNow = 2; shot += every; await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(dir, $"{n++:00} after {t:0} s.png")); }
        }
        foreach (var b in all) { var s = steps[b].Where(x => x.dt < 0.1f && x.dt > 1e-4f).Skip(5).ToList(); float sum = s.Sum(x => x.ds), time = s.Sum(x => x.dt), mean = sum / time, worst = s.Max(x => x.ds / x.dt) / mean; int back = s.Count(x => x.ds < -1e-4f), still = s.Count(x => x.ds < mean * x.dt * 0.05f); GD.Print($"{(back == 0 && still < s.Count * 0.08 ? "ok  " : "BAD ")} {b.Look} stage {b.Spec.Stage}: {(done.TryGetValue(b, out float d) ? $"done after {d:0} s" : "not done yet")}, {s.Count} pictures, stood still in {still}, went back in {back}, fastest moment {worst:0.0} times the average"); }
    }
}
