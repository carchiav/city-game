using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>All homes on one side, all jobs on the other, joined by a highway, a main road and side streets. Who drives where as the town grows?</summary>
public partial class Spill : Node
{
    public override void _Ready()
    {
        var c = City.Founded(Difficulty.Relaxed); c.Free = true; c.CivicSize = l => (4, 4); c.NameMaker = Names.Make; for (int i = 0; i < c.Hf.H.Length; i++) c.Hf.H[i] = 12; c.Prepare();
        const float z = 4096, w = 2200, e = 5200; bool rd = true; void R(RoadKind k, params Vector2[] p) => rd &= SimTest.Road(c, k, p);
        // Two grids three kilometres apart
        foreach (float x0 in new[] { w - 560, e }) { for (int i = 0; i <= 5; i++) R(RoadKind.Road, new Vector2(x0 + 112 * i, z - 336), new Vector2(x0 + 112 * i, z + 336)); for (int j = -3; j <= 3; j++) R(RoadKind.Road, new Vector2(x0, z + 112 * j), new Vector2(x0 + 560, z + 112 * j)); }
        // Between them: a highway in the middle, a main road beside it and two side streets further out
        R(RoadKind.Highway, new Vector2(w, z), new Vector2(e, z)); R(RoadKind.Highway, new Vector2(e, z - 112), new Vector2(w, z - 112)); R(RoadKind.Road, new Vector2(w, z + 112), new Vector2(e, z + 112)); R(RoadKind.Street, new Vector2(w, z + 224), new Vector2(e, z + 224)); R(RoadKind.Street, new Vector2(w, z - 224), new Vector2(e, z - 224));
        GD.Print($"roads ok {rd}, {c.Net.Edges.Count} segments"); var homes = new List<Building>(); var jobs = new List<Building>();
        foreach (var ed in c.Net.Edges.Values.Where(x => !x.T.Fast && (x.C.At(x.Length / 2).X < w - 10 || x.C.At(x.Length / 2).X > e + 10)).ToArray()) foreach (float side in new[] { -1f, 1 })
        {
            var o = ed.C.Right(ed.Length / 2) * side; bool home = ed.C.At(ed.Length / 2).X < w; int n = homes.Count + jobs.Count; var b = c.PlaceFree(home ? Look.WalkUp : Look.OfficeMid, 3, n % 5 < 2 ? 2 : home ? 1 : 2, n, ed.C.At(ed.Length / 2) + o * (ed.T.Half + 16.05f), MathF.Atan2(-o.Y, -o.X), 4, 4, false); if (b != null) (home ? homes : jobs).Add(b);
        }
        int Side(RoadEdge x) { var m = x.C.At(x.Length / 2); if (m.X < w + 5 || m.X > e - 5) return -1; return x.T.Fast ? 0 : x.T.Kind == RoadKind.Road ? 1 : 2; }
        var name = new[] { "highway", "main road", "side streets" }; int runs = int.Parse(ShotRig.Arg("runs", "10"));
        foreach (int pop in new[] { 5000, 20000, 40000, 60000, 75000, 90000, 110000, 140000, 180000 })
        {
            foreach (var b in homes) { b.Capacity = (int)(pop / (float)homes.Count / 0.92f); b.Occupancy = 0.92f; } foreach (var b in jobs) { b.Capacity = (int)(pop * 0.52f / jobs.Count / 0.92f); b.Occupancy = 0.92f; } c.StepDay(); var hist = new List<float[]>();
            for (int k = 0; k < runs; k++) { c.TrafficNow(); var v = new float[3]; foreach (var x in c.Net.Edges.Values) { int s = Side(x); if (s >= 0) v[s] += x.TotalCars * x.Length / (e - w); } hist.Add(v); }
            var last = hist[^1]; float tot = Math.Max(1, last.Sum()); var line = $"{c.Population,6} people, {tot,6:0} cars a day across | "; for (int s = 0; s < 3; s++) { var es = c.Net.Edges.Values.Where(x => Side(x) == s).ToList(); line += $"{name[s]} {last[s] / tot,4:P0} at {es.Max(x => x.Congestion),4:P0} of capacity, {es.Where(x => x.C.At(1).X != x.C.At(x.Length - 1).X).GroupBy(x => (int)(x.C.At(x.Length / 2).Y)).Average(g => g.Sum(x => x.Time[0])) / 60,4:0.0} min | "; }
            // Do the cars you can see split the same way as the equations say?
            var car = c.Traffic.Trips.Where(t => t.Mode == Mode.Car && t.Edges.Any(i => c.Net.Edges[i].C is var q && Side(c.Net.Edges[i]) >= 0)).ToList(); float all = Math.Max(1, car.Sum(t => t.Weight)); var seen = new float[3]; foreach (var t in car) seen[t.Edges.Select(i => Side(c.Net.Edges[i])).First(q => q >= 0)] += t.Weight;
            float swing = 0; for (int k = Math.Max(1, runs - 4); k < runs; k++) for (int s = 0; s < 3; s++) swing = Math.Max(swing, Math.Abs(hist[k][s] / Math.Max(1, hist[k].Sum()) - hist[k - 1][s] / Math.Max(1, hist[k - 1].Sum())));
            GD.Print(line + $"visible cars {seen[0] / all:P0}/{seen[1] / all:P0}/{seen[2] / all:P0} | swing between runs {swing:P0} | commute {c.AvgCommute:0} min, {c.Traffic.Millis:0} ms | out of work {c.Unemployment:P0}, hoods {c.Hoods.Count}, time across {(c.Traffic.HoodTime?.Where(x => x < 1e8f).DefaultIfEmpty().Max() ?? 0):0} s; by run {string.Join(" ", hist.Select(v => $"{v.Sum():0}"))}; worst arm {c.Net.Edges.Values.Max(x => Math.Max(x.Fill[0], x.Fill[1])):0.00}");
        }
        GetTree().Quit();
    }
}