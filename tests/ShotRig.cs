using System;
using System.Collections.Generic;
using Godot;

namespace CityGame;

/// <summary>
/// Test helper: takes screenshots from a list of cameras, prints frame times, then quits.
/// Usage from a test scene: AddChild(new ShotRig(camera, shots, outDir));
/// Each shot: name, camera position, look-at point, vertical field of view.
/// </summary>
public partial class ShotRig : Node
{
    public record struct Shot(string Name, Vector3 From, Vector3 To, float Fov = 50f, Action Before = null);

    readonly Camera3D _cam; readonly List<Shot> _shots; readonly string _dir;
    int _i = -1, _wait; double _sum; int _n; ulong _t0;
    public int SettleFrames = 25;

    public ShotRig() { }
    public ShotRig(Camera3D cam, List<Shot> shots, string outDir) { _cam = cam; _shots = shots; _dir = ProjectSettings.GlobalizePath(outDir); }

    public override void _Ready()
    {
        System.IO.Directory.CreateDirectory(_dir);
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        RenderingServer.ViewportSetMeasureRenderTime(GetViewport().GetViewportRid(), true);
    }

    public override void _Process(double delta)
    {
        if (DisplayServer.GetName() == "headless") { GD.Print("no screen, so no pictures"); SetProcess(false); GetTree().Quit(); return; }
        if (_i < 0) { Next(); return; }
        _wait++;
        if (_wait > SettleFrames / 2) { _sum += delta; _n++; }
        if (_wait < SettleFrames) return;
        var s = _shots[_i];
        var img = GetViewport().GetTexture().GetImage();
        string path = System.IO.Path.Combine(_dir, s.Name + ".png");
        img.SavePng(path);
        var vp = GetViewport().GetViewportRid();
        GD.Print($"[shot] {s.Name}: avg {1000 * _sum / Math.Max(1, _n):0.0} ms/frame, gpu {RenderingServer.ViewportGetMeasuredRenderTimeGpu(vp):0.0} ms, " +
                 $"draws {Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame)}, tris {Performance.GetMonitor(Performance.Monitor.RenderTotalPrimitivesInFrame):0}, " +
                 $"vram {Performance.GetMonitor(Performance.Monitor.RenderVideoMemUsed) / 1048576:0} MB -> {path}");
        Next();
    }

    void Next()
    {
        _i++; _wait = 0; _sum = 0; _n = 0;
        if (_i >= _shots.Count) { GetTree().Quit(); return; }
        var s = _shots[_i];
        s.Before?.Invoke();
        _cam.GlobalPosition = s.From; _cam.LookAt(s.To, Vector3.Up); _cam.Fov = s.Fov;
    }

    /// <summary>Value of "--name value" after the "--" separator, or a default.</summary>
    public static string Arg(string name, string def = "")
    {
        var a = OS.GetCmdlineUserArgs();
        for (int i = 0; i < a.Length; i++) if (a[i] == "--" + name) return i + 1 < a.Length && !a[i + 1].StartsWith("--") ? a[i + 1] : "1";
        return def;
    }
}
