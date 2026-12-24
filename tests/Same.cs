using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>Every building in many sizes: surfaces that lie in exactly the same place and would flicker, before and after they are parted.</summary>
public partial class Same : Node
{
    public override void _Ready()
    {
        var looks = Enum.GetValues<Look>().Where(l => l < Look.Count).ToArray(); var rows = new System.Collections.Concurrent.ConcurrentBag<(Look look, string where, float before, float after, int verts, double ms, string worst)>();
        foreach (int style in new[] { 0, 1 })
        {
            BuildingFactory.Style = style; Parallel.ForEach(looks, new ParallelOptions { MaxDegreeOfParallelism = 6 }, look =>
            {
                var near = new MeshBuf(); var far = new MeshBuf(); var (w0, w1, d0, d1) = BuildingFactory.SizeRange(look); var seen = new HashSet<BuildingSpec>();
                foreach (int stage in new[] { 2, 5, 8 }) foreach (int size in new[] { 0, 1, 2 }) for (int v = 0; v < BuildingFactory.Variants(look); v++)
                {
                    int w = w0 + (w1 - w0) * size / 2, d = Math.Min(d1, d0 + 1 + size / 2); var r = BuildingFactory.Reduce(new BuildingSpec(look, (byte)w, (byte)d, (byte)stage, 2, 0)); var spec = new BuildingSpec(look, r.WidthCells, r.DepthCells, r.Stage, r.Wealth, v); if (!seen.Add(spec)) continue;
                    near.Mute = far.Mute = false; Lot.NoParting = true; var lot = new Lot(spec, v, near, far); try { lot.Build(); } catch (Exception e) { GD.Print($"BAD  {spec}: {e.Message}"); continue; }
                    foreach (var (name, m) in new[] { ("near", near), ("far", far) }) { string worst = ""; float big = 0; long t0 = System.Diagnostics.Stopwatch.GetTimestamp(); float b = Stacks.Part(m, (p, n, a) => { if (a > big) { big = a; worst = $"{a:0.0} m2 at ({p.X:0.0} {p.Y:0.0} {p.Z:0.0}) facing ({n.X:0.#} {n.Y:0.#} {n.Z:0.#})"; } }); double ms = System.Diagnostics.Stopwatch.GetElapsedTime(t0).TotalMilliseconds; rows.Add((look, name, b, Stacks.Part(m), m.Verts, ms, $"{spec.WidthCells}x{spec.DepthCells} stage {spec.Stage} variant {v}: {worst}")); }
                }
            });
        }
        foreach (string part in new[] { "near", "far" })
        {
            var all = rows.Where(r => r.where == part).ToList(); GD.Print($"{part}: {all.Count} models, {all.Count(r => r.before > 0.05f)} with stacked surfaces ({all.Sum(r => r.before):0} m2), after parting {all.Count(r => r.after > 0.05f)} ({all.Sum(r => r.after):0.0} m2); {all.Average(r => r.ms):0.0} ms each, at most {all.Max(r => r.ms):0} ms for {all.MaxBy(r => r.ms).verts} corners");
            foreach (var g in all.GroupBy(r => r.look).Select(g => (g.Key, n: g.Count(r => r.before > 0.05f), of: g.Count(), sum: g.Sum(r => r.before), worst: g.MaxBy(r => r.before).worst)).Where(g => g.n > 0).OrderByDescending(g => g.sum).Take(16)) GD.Print($"   {g.Key}: {g.n} of {g.of}, {g.sum:0} m2; {g.worst}");
        }
        double left = rows.Sum(r => r.after); GD.Print(left < rows.Sum(r => r.before) * 0.01 + 1 ? "ok   nothing left that flickers" : $"BAD  {left:0.0} m2 still flicker: " + string.Join("; ", rows.OrderByDescending(r => r.after).Take(5).Select(r => $"{r.look} {r.where} {r.after:0.0} {r.worst}"))); GetTree().Quit();
    }
}
