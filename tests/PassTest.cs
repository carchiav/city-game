using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Cars that only pass through, and waves of stop and go on the highway (--city file). With a window also how the wave looks on the busiest piece (--out folder).</summary>
public partial class PassTest : Node3D
{
    int _bad; void Check(bool ok, string what, string more = "") { GD.Print((ok ? "  ok  " : "BAD   ") + what + "  " + more); if (!ok) _bad++; }
    async System.Threading.Tasks.Task Look(int id)
    {
        string dir = ShotRig.Arg("out"); System.IO.Directory.CreateDirectory(dir); DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.NoFocus, true); DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1600, 900)); async System.Threading.Tasks.Task Frame() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        string file = ShotRig.Arg("city"); Game.TestCity = () => SaveGame.Load(file); var g = new Game(); AddChild(g); while (g.Life == null || g.Busy) await Frame(); var c = g.City; while (c.Current is { } m) c.Answer(m, 0); c.Free = true; g.HoldHour = 17.5f; c.ThroughShare = 0.14f; for (int i = 0; i < 7; i++) c.TrafficNow(); var e = c.Net.Edges[id]; g.Hud.Visible = false;
        var d = e.C.Dir(e.Length / 2); g.Rig.Focus = e.Pos(e.Length / 2); g.Rig.Dist = 330; g.Rig.Pitch = 0.75f; g.Rig.Yaw = MathF.Atan2(d.X, d.Y) + 1.2f; g.Rig.Jump(); c.Paused = false; c.Speed = 1; for (int i = 0; i < 90; i++) await Frame();
        int slow = 0, quick = 0, inWave = 0, free = 0, strangers = 0; float vIn = 0, vOut = 0; int pics = 0; double next = 1; for (double t = 0; t < 26;) { await Frame(); while (c.Current is { } q) c.Answer(q, 0); c.Paused = false; t += GetProcessDeltaTime(); foreach (var v in g.Life.Cars) if (v.Edge == id && !v.Crossing) { float f = c.WaveAt(e, v.Way, v.S, g.Life.Clock); if (f < 0.45f) { inWave++; vIn += v.V; } else if (f > 0.97f) { free++; vOut += v.V; } if (v.V < 4) slow++; else if (v.V > 15) quick++; if (v.T.Through) strangers++; } if (t > next && pics < 3) { next += 9; await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(dir, $"wave{pics++}.png")); } }
        GD.Print($"on screen: {vIn / Math.Max(1, inWave) * 3.6f:0} km/h in a wave ({inWave}), {vOut / Math.Max(1, free) * 3.6f:0} km/h between ({free}); {100f * strangers / Math.Max(1, inWave + free):0}% only pass through"); Check(inWave == 0 || vIn / inWave < vOut / Math.Max(1, free) * 0.7f, "cars slow down in a wave and speed up behind it"); Check(strangers > 0, "some of them only pass through");
        var who = g.Life.Cars.FirstOrDefault(v => v.T.Through && v.P.Passing); if (who != null) { g.Hud.Visible = true; g.Life.Select(who); for (int i = 0; i < 20; i++) await Frame(); GD.Print("   " + g.Life.Doing()); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(dir, "stranger.png")); }
    }
    public override async void _Ready()
    {
        try
        {
            var c = SaveGame.Load(ShotRig.Arg("city")); c.CivicSize = BuildingFactory.CivicSize; c.Paused = false; float Fast() => c.Net.Edges.Values.Where(e => e.T.Fast && e.T.Kind != RoadKind.Ramp).Sum(e => e.TotalCars * e.Length) / 1000f; float Town() => c.Net.Edges.Values.Where(e => !e.T.Fast && !e.T.IsPath).Sum(e => e.TotalCars * e.Length) / 1000f;
            float before = 0; foreach (float share in new[] { 0f, 0.05f, 0.5f, 0.05f })
            {
                c.ThroughShare = share; var sw = System.Diagnostics.Stopwatch.StartNew(); for (int i = 0; i < 7; i++) c.TrafficNow(); var t = c.Traffic; var main = c.Net.Edges.Values.Where(e => e.T.Fast && e.T.Kind != RoadKind.Ramp).ToList(); float Load(RoadEdge e, int h) => Junctions.Flow(e, 0, h + 0.5f) / (Junctions.Sat * Math.Max(1, e.CarLanes(0)));
                var trips = t.Trips.Where(x => x.Through).ToList(); if (share == 0) before = Fast(); GD.Print($"{share:P0}: {t.Passing:0} a day pass through in {trips.Count} samples, {sw.ElapsedMilliseconds / 9} ms a run; highway {Fast():0} km driven, streets {Town():0}; at 5 PM the busiest highway is {main.Max(e => Load(e, 17)):P0} full, the average {main.Average(e => Load(e, 17)):P0}, waves on {main.Count(e => Mathf.SmoothStep(0.55f, 0.95f, Load(e, 17)) > 0.03f)} of {main.Count}");
                if (share > 0 && trips.Count == 0) { GD.Print("  there is only one way off this map"); break; } if (share == 0) Check(trips.Count == 0 && t.Passing < 1, "nobody passes through at 0%");
                else { Check(trips.Count > 0 && Fast() > before, "they use the highway"); Check(trips.All(x => { var a = c.Net.Edges[x.Edges[0]]; var b = c.Net.Edges[x.Edges[^1]]; return (x.Dirs[0] == 0 ? a.A : a.B).Outside && (x.Dirs[^1] == 0 ? b.B : b.A).Outside; }), "in at one edge and out at another"); Check(trips.All(x => { for (int i = 0; i + 1 < x.Edges.Length; i++) { var a = c.Net.Edges[x.Edges[i]]; var b = c.Net.Edges[x.Edges[i + 1]]; if ((x.Dirs[i] == 0 ? a.B : a.A) != (x.Dirs[i + 1] == 0 ? b.A : b.B)) return false; } return true; }), "without a gap on the way"); }
            }
            Check(!c.Traffic.Cars0.Any(float.IsNaN) && c.Traffic.Cars0.All(x => x >= 0), "no road counts nonsense");
            // The wave itself: it stands somewhere, moves back, and is the same whoever asks.
            c.ThroughShare = 0.6f; for (int i = 0; i < 9; i++) c.TrafficNow(); while (MathF.Abs(c.Hour - 17.5f) > 0.4f) c.StepDay(); var busy = c.Net.Edges.Values.Where(e => e.T.Fast && e.T.Kind != RoadKind.Ramp).OrderByDescending(e => c.Wavy(e, 0) * 10 + Math.Min(e.Length, 600) / 600).First(); float Low(double time, out float at) { float b = 1; at = -1; for (float s = 0; s < busy.Length; s += 5) { float v = c.WaveAt(busy, 0, s, time); if (v < b) { b = v; at = s; } } return b; }
            int waves = 0; bool on = false; float least = 1; for (double time = 0; time < 1800; time += 2) { float v = c.WaveAt(busy, 0, busy.Length / 2, time); least = Math.Min(least, v); if (v < 0.5f && !on) { waves++; on = true; } else if (v > 0.95f) on = false; } GD.Print($"{busy.C.At(busy.Length / 2).Round()}: ready {c.Wavy(busy, 0):0.00}, {waves} waves in half an hour, slowest {least:P0} of the speed"); if (c.Wavy(busy, 0) > 0.3f) Check(waves is > 1 and < 9, "waves come by now and then");
            if (c.Wavy(busy, 0) > 0.3f) { double when = 0; for (; when < 3000; when += 3) if (Low(when, out float at) < 0.3f && at > busy.Length * 0.6f) break; Low(when, out float x0); Low(when + 15, out float x1); Check(x1 < x0 - 40 && x1 > x0 - 100, "a wave runs back against the traffic", $"{x0:0} to {x1:0} m in 15 s"); }
            if (DisplayServer.GetName() != "headless") await Look(busy.Id);
            GD.Print(_bad == 0 ? "THROUGH GOOD" : $"{_bad} PROBLEMS");
        }
        catch (Exception e) { GD.PrintErr(e); GD.Print("PROBLEM " + e.Message); }
        await System.Threading.Tasks.Task.Yield(); GetTree().Quit();
    }
}