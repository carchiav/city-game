using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>Opens the huge city from the Mega test in the real game: pictures, frame times, a fast flight and a year at top speed.</summary>
public partial class Big : Node3D
{
    Game _g;
    async Task Frame() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    public override async void _Ready()
    {
        DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1600, 900)); string dir = ShotRig.Arg("out"); System.IO.Directory.CreateDirectory(dir); double t0 = Time.GetTicksMsec();
        Game.TestCity = () => { var q = SaveGame.Load(System.IO.Path.Combine(SaveGame.Dir, "zz mega.city")); q.CivicSize = BuildingFactory.CivicSize; q.NameMaker = Names.Make; return q; };
        _g = new Game(); AddChild(_g); if (ShotRig.Arg("preset") != "") Gfx.Set((GfxPreset)int.Parse(ShotRig.Arg("preset"))); while (_g.Life == null || _g.Busy) await Frame(); double open = Time.GetTicksMsec() - t0; var c = _g.City; c.Paused = true; int most = _g.Blds.Waiting; while (_g.Blds.Waiting > 0 && Time.GetTicksMsec() - t0 < 60000) await Frame();
        GD.Print($"open {open / 1000:0.0} s, all buildings shown after {(Time.GetTicksMsec() - t0) / 1000:0.0} s; {c.Population:N0} people, {c.Buildings.Count:N0} buildings, preset {Gfx.Preset}");
        _g.DayCycle = false; _g.Hour = 10.5f; float mid = W.Size / 2; void At(float x, float z, float dist, float yaw, float pitch) { _g.Rig.Focus = new Vector3(x, c.Hf.Sample(x, z), z); _g.Rig.Dist = dist; _g.Rig.Yaw = yaw; _g.Rig.Pitch = pitch; _g.Rig.Jump(); }
        async Task Look(string n, float secs, Action start, Action<float> each = null)
        {
            start(); for (int i = 0; i < 30; i++) await Frame(); var ms = new List<double>(); ulong a = Time.GetTicksUsec(); float t = 0; while (t < secs) { each?.Invoke(t / secs); await Frame(); ulong b = Time.GetTicksUsec(); double d = (b - a) / 1000.0; ms.Add(d); t += (float)d / 1000; a = b; }
            GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(dir, n + ".png")); var o = ms.OrderBy(x => x).ToList(); GD.Print($"{n}: {ms.Average():0.0} ms a frame, slowest 1% {o[(int)(o.Count * 0.99)]:0} ms, worst {o[^1]:0} ms, {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame) / 1e6:0.0}M triangles, {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.VideoMemUsed) / 1048576:0} MB video, {OS.GetStaticMemoryUsage() / 1048576 + (ulong)(GC.GetTotalMemory(false) / 1048576):0} MB memory");
        }
        await Look("1 whole city", 3, () => At(mid, mid, 4200, 0.6f, 0.75f));
        await Look("2 downtown", 3, () => At(mid + 100, mid, 900, 0.7f, 0.5f));
        await Look("3 street", 3, () => At(mid + 80, mid + 6, 70, 1.5f, 0.22f));
        await Look("4 fast flight", 6, () => At(mid - 2600, mid - 900, 500, 1.2f, 0.45f), k => { float x = mid - 2600 + 5200 * k; _g.Rig.Focus = new Vector3(x, c.Hf.Sample(x, mid - 900 + 1800 * k), mid - 900 + 1800 * k); });
        double d0 = c.Day; c.Speed = 3; c.Paused = false; await Look("5 top speed", 12, () => At(mid, mid + 300, 600, 0.4f, 0.5f)); GD.Print($"   {c.Day - d0:0} days went by; routes {c.Traffic.Millis:0} ms in the background; {c.Population:N0} people"); c.Paused = true;
        await Look("6 skyline", 2, () => At(mid, mid, 1500, 2.4f, 0.16f)); GetTree().Quit();
    }
}