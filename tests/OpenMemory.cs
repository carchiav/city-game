using System;
using System.Diagnostics;
using Godot;

namespace CityGame;

/// <summary>What an open city keeps in memory: things of the game, what .NET holds on to, the whole program as Windows counts it, and the graphics card. --city file; --only read: just the file, no pictures; --clean 1: once more after a thorough clean-up, with how long that takes; --save 1: once more while and after it was written.</summary>
public partial class OpenMemory : Node3D
{
    public override async void _Ready()
    {
        try
        {
            if (ShotRig.Arg("big") is { Length: > 0 } big) City.BigFrom = int.Parse(big); string file = ShotRig.Arg("city"); City c; Say("nothing open"); if (ShotRig.Arg("only") == "read") c = SaveGame.Load(file); else { Game.TestCity = () => SaveGame.Load(file); var g = new Game(); AddChild(g); while (g.Life == null || g.Busy) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); c = g.City; c.Paused = true; for (int i = 0; i < 120; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
            Say("open"); if (ShotRig.Arg("clean") == "1") { var w = Stopwatch.StartNew(); GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, true, true); double ms = w.Elapsed.TotalMilliseconds; Say($"cleaned in {ms:0} ms"); }
            if (ShotRig.Arg("save") == "1") { for (int i = 0; i < 2; i++) { var b = SaveGame.Bytes(c); Say($"written, {b.Length / 1e6:0} MB"); } }
            GC.KeepAlive(c);
        }
        catch (Exception e) { GD.Print("BAD  " + e); } GetTree().Quit();
    }
    static void Say(string what)
    {
        using var p = Process.GetCurrentProcess(); var i = GC.GetGCMemoryInfo(); double M(double x) => x / 1e6; double Card(RenderingServer.RenderingInfo x) => M(RenderingServer.GetRenderingInfo(x));
        GD.Print($"{what,-24} things {M(GC.GetTotalMemory(false)):0} MB, held by .NET {M(i.TotalCommittedBytes):0}, program {M(p.PrivateMemorySize64):0} (in memory {M(p.WorkingSet64):0}), card {Card(RenderingServer.RenderingInfo.VideoMemUsed):0} (pictures {Card(RenderingServer.RenderingInfo.TextureMemUsed):0}, shapes {Card(RenderingServer.RenderingInfo.BufferMemUsed):0})");
    }
}
