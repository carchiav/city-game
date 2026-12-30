using System;
using System.Linq;
using System.Reflection;
using System.Diagnostics;
using Godot;

namespace CityGame;

/// <summary>With a window: whether the ground is the same on the graphics card when its tiles are sent in batches (as for a county) as when all go at once. --city file</summary>
public partial class GroundBatches : Node3D
{
    public override async void _Ready()
    {
        try
        {
            string file = ShotRig.Arg("city"); Game.TestCity = () => SaveGame.Load(file); var g = new Game(); AddChild(g); while (g.Life == null || g.Busy) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); g.City.Paused = true; for (int i = 0; i < 60; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            var v = Find(g); if (v == null) { GD.Print("BAD  no ground"); GetTree().Quit(); return; } const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic; var make = typeof(TerrainView).GetMethod("CreateTextures", F); var hf = typeof(TerrainView).GetField("_heightTex", F); var sf = typeof(TerrainView).GetField("_shapeTex", F);
            byte[][] Layers(out double ms, out long mb) { long had = GC.GetTotalAllocatedBytes(); var w = Stopwatch.StartNew(); make.Invoke(v, null); ms = w.Elapsed.TotalMilliseconds; mb = (GC.GetTotalAllocatedBytes() - had) / 1000000; var a = (Texture2DArray)hf.GetValue(v); var b = (Texture2DArray)sf.GetValue(v); return Enumerable.Range(0, a.GetLayers()).Select(i => a.GetLayerData(i).GetData()).Concat(Enumerable.Range(0, b.GetLayers()).Select(i => b.GetLayerData(i).GetData())).ToArray(); }
            TerrainView.AtOnce = 100000; var one = Layers(out double m1, out long g1); TerrainView.AtOnce = 0; var two = Layers(out double m2, out long g2); int off = one.Length == two.Length ? Enumerable.Range(0, one.Length).Count(i => !one[i].AsSpan().SequenceEqual(two[i])) : -1;
            GD.Print($"{one.Length} layers: at once {m1:0} ms and {g1} MB, in batches {m2:0} ms and {g2} MB; {(off == 0 ? "ok   every layer is the same" : $"PROBLEMS  {off} layers differ")}");
        }
        catch (Exception e) { GD.Print("BAD  " + e); } GetTree().Quit();
    }
    static TerrainView Find(Node n) { if (n is TerrainView v) return v; foreach (var c in n.GetChildren()) if (Find(c) is { } x) return x; return null; }
}
