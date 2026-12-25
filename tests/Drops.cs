using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>Slow frames and what was going on in them. --city file, --speed 1|2|3, --secs 40, --at x,z, --dist 300, --move 1 (the camera travels), --preset 3. Without a window it measures the work of the processor only.</summary>
public partial class Drops : Node3D
{
    Game _g; City _c; SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); static float Num(string k, string d) => float.Parse(ShotRig.Arg(k, d), System.Globalization.CultureInfo.InvariantCulture);
    public override async void _Ready() { try { await All(); } catch (Exception e) { GD.Print("BAD  stopped: " + e); } GetTree().Quit(); }
    async Task All()
    {
        string file = ShotRig.Arg("city"); Game.TestCity = () => SaveGame.Load(file); _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); _c = _g.City; while (_c.Current is { } m) _c.Answer(m, 0); Gfx.Set((GfxPreset)(int)Num("preset", "3"));
        var parts = new List<(string what, double ms)>(); var sums = new Dictionary<string, (double ms, double worst, int n)>(); City.Timed = (what, ms) => { parts.Add((what, ms)); var s = sums.GetValueOrDefault(what); sums[what] = (s.ms + ms, Math.Max(s.worst, ms), s.n + 1); };
        Vector2 at = _c.Buildings.Values.Where(b => b.IsHome).OrderByDescending(b => b.Homes).First().Center; if (ShotRig.Arg("at", "") is { Length: > 2 } a) { var q = a.Split(','); at = new(float.Parse(q[0]), float.Parse(q[1])); } Go(at);
        for (double t = 0; t < 25 && (_g.Blds.Waiting > 0 || t < 6); t += GetProcessDeltaTime()) { await Frame(); while (_c.Current is { } m) _c.Answer(m, 0); }
        _c.Paused = false; _c.Speed = (int)Num("speed", "1"); parts.Clear(); sums.Clear(); double secs = Num("secs", "40"); var all = new List<(double ms, double at, string why, int gc)>(); var w = Stopwatch.StartNew(); double last = 0; int gc = GC.CollectionCount(2); bool move = Num("move", "0") > 0; double paused = GC.GetTotalPauseDuration().TotalMilliseconds; int g0 = GC.CollectionCount(0), g1 = GC.CollectionCount(1), gg = gc; long made = GC.GetTotalAllocatedBytes();
        while (w.Elapsed.TotalSeconds < secs)
        {
            await Frame(); while (_c.Current is { } m) _c.Answer(m, 0); if (_c.Paused) _c.Paused = false; double now = w.Elapsed.TotalMilliseconds, ms = now - last; last = now; int g2 = GC.CollectionCount(2); double pause = GC.GetTotalPauseDuration().TotalMilliseconds, stood = pause - paused; paused = pause; if (stood > 0.05) { var s = sums.GetValueOrDefault("(memory)"); sums["(memory)"] = (s.ms + stood, Math.Max(s.worst, stood), s.n + 1); } if (move) { at += new Vector2(120, 40) * (float)Math.Min(0.1, ms / 1000); Go(at, false); }
            all.Add((ms, now / 1000, string.Join(", ", parts.Where(p => p.ms > 2).OrderByDescending(p => p.ms).Take(4).Select(p => $"{p.what} {p.ms:0}")) + (stood > 2 ? $", memory {stood:0}" : "") + $"  (all named {parts.Sum(p => p.ms):0})", g2 - gc)); gc = g2; parts.Clear();
        }
        var o = all.Select(x => x.ms).OrderBy(x => x).ToList(); GD.Print($"{_c.Name}: {_c.Population:N0} people, {_c.Buildings.Count:N0} buildings, speed {_c.Speed}: {all.Count} frames in {secs:0} s, median {o[o.Count / 2]:0.0} ms, 1 in 100 over {o[(int)(o.Count * 0.99)]:0} ms, worst {o[^1]:0} ms; over 33 ms: {o.Count(x => x > 33)}, over 100 ms: {o.Count(x => x > 100)}, over 300 ms: {o.Count(x => x > 300)}; time lost in frames over 33 ms: {o.Where(x => x > 33).Sum() / secs / 10:0} %");
        foreach (var x in all.OrderByDescending(x => x.ms).Take(14)) GD.Print($"   {x.ms,6:0} ms at {x.at,5:0.0} s{(x.gc > 0 ? " big clean-up of memory" : "")}: {x.why}"); GD.Print($"memory: {(GC.GetTotalAllocatedBytes() - made) / 1e6 / secs:0} MB a second, cleaned up {GC.CollectionCount(0) - g0} times, {GC.CollectionCount(1) - g1} of them deeper, {GC.CollectionCount(2) - gg} whole; {GC.GetTotalMemory(false) / 1e6:0} MB in use"); GD.Print("the steps by their worst:"); foreach (var (k, v) in sums.OrderByDescending(x => x.Value.worst).Take(16)) GD.Print($"   {k,-34} worst {v.worst,6:0} ms, {v.n,5} times, {v.ms / secs / 10,5:0.0} % of the time");
    }
    void Go(Vector2 p, bool jump = true) { _g.Rig.Focus = new Vector3(p.X, _c.Hf.Sample(p.X, p.Y), p.Y); if (!jump) return; _g.Rig.Dist = Num("dist", "300"); _g.Rig.Pitch = 0.8f; _g.Rig.Yaw = 0.3f; _g.Rig.Jump(); }
}
