using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Godot;

namespace CityGame;

/// <summary>What the traffic of a very big city makes of an edit when the waves are kept (Outlive.cs) and when all are counted anew. --city file, --big 5000 (from how many roads on a city counts as very big), --counts 6, --forget 1 (as up to 7.3), --save file, --with file (compares each count with that run).</summary>
public partial class OutliveTest : Node
{
    public override void _Ready() { try { Go(); } catch (Exception e) { GD.Print("BAD  " + e); } GetTree().Quit(); }
    void Go()
    {
        City.NoRest = true; if (ShotRig.Arg("big") is { Length: > 0 } bf) City.BigFrom = int.Parse(bf); City.ForgetNotes = ShotRig.Arg("forget", "0") == "1"; var c = SaveGame.Load(ShotRig.Arg("city")); c.CivicSize = BuildingFactory.CivicSize; c.Free = true; int counts = int.Parse(ShotRig.Arg("counts", "6"));
        for (int i = 0; i < 4; i++) c.TrafficNow(); float[] Loads() => c.Net.Edges.Values.OrderBy(e => e.Id).SelectMany(e => new[] { e.Cars[0], e.Cars[1] }).ToArray(); var calm = Loads(); c.TrafficNow(); GD.Print($"{c.Net.Edges.Count} pieces of road; without any edit one count differs from the next by {Gap(Loads(), calm):P2}");
        // A road with four lanes from the middle of a busy street to another one, 500 to 900 m away.
        RoadPlan best = null; RoadEdge[] busy = c.Net.Edges.Values.Where(e => e.T.Zonable && e.Length > 60 && !e.AnyBridge).OrderByDescending(e => e.TotalCars).ThenBy(e => e.Id).Take(400).ToArray(); foreach (var a in busy) { foreach (var b in busy) { var p = a.C.At(a.Length / 2); var q = b.C.At(b.Length / 2); if (p.DistanceTo(q) is < 500 or > 900) continue; var plan = c.Planner.Plan(new() { Curve2.Line(p, q) }, RoadType.Of(RoadKind.Road4), 0, 0); if (plan.Ok) { best = plan; break; } } if (best != null) break; }
        if (best == null) { GD.Print("PROBLEMS  no room for a road"); return; } var had = c.Net.Edges.Keys.ToHashSet(); var made = c.BuildRoad(best); int gone = had.Count(id => !c.Net.Edges.ContainsKey(id)); var fresh = c.Net.Edges.Keys.Where(id => !had.Contains(id)).ToHashSet(); GD.Print($"built a road of {best.Length:0} m from {best.Pieces[0].A} to {best.Pieces[^1].B}: {fresh.Count} new pieces, {gone} gone, {c.Net.Edges.Count} now");
        using var save = ShotRig.Arg("save") is { Length: > 0 } sf ? new BinaryWriter(File.Create(sf)) : null; using var with = ShotRig.Arg("with") is { Length: > 0 } wf ? new BinaryReader(File.OpenRead(wf)) : null;
        for (int k = 1; k <= counts; k++)
        {
            c.TrafficNow(); var now = Loads(); float On(Func<RoadEdge, float> f) => made.Where(e => c.Net.Edges.ContainsKey(e.Id)).Sum(e => f(e) * e.Length) / Math.Max(1, made.Sum(e => e.Length)); var r = c.Traffic; var ends = c.Net.Edges.Values.Where(e => fresh.Contains(e.Id)).SelectMany(e => new[] { e.A, e.B }).Distinct().ToArray();
            GD.Print($"count {k}: {City.WavesCounted} waves in {r.Millis / 1000:0.0} s; on the new road {On(e => e.TotalCars):0.0} cars, {On(e => e.Walkers[0] + e.Walkers[1]):0.0} on foot, turns at its junctions {ends.Sum(n => (double)n.Turn.Sum()):0}; all cars {now.Sum(x => (double)x):0}, trips shown {r.Trips.Count}, commute {r.AvgCommuteMin:0.000} min, walk {r.WalkShare:P2}, jobless {r.JoblessAvg:P2}"); if (save != null) { save.Write(now.Length); save.Write(MemoryMarshal.AsBytes<float>(now)); }
            if (r.Trips.Any(t => t.Edges.Any(id => !c.Net.Edges.ContainsKey(id)))) GD.Print("PROBLEMS  trips over roads that are gone"); if (with != null) { var was = new float[with.ReadInt32()]; with.BaseStream.ReadExactly(MemoryMarshal.AsBytes(was.AsSpan())); if (was.Length != now.Length) GD.Print("PROBLEMS  not the same roads"); else { double a = now.Sum(x => (double)x), b = was.Sum(x => (double)x); GD.Print($"   against the other run: off by {Gap(now, was):P2} a road, {a / b - 1:P2} in all"); } }
        }
    }
    static double Gap(float[] a, float[] b) { double g = 0, s = 0; for (int i = 0; i < a.Length; i++) { g += Math.Abs(a[i] - b[i]); s += b[i]; } return g / Math.Max(1, s); }
}
