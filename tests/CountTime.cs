using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using Godot;

namespace CityGame;

/// <summary>How long one count of the traffic takes and what it costs in memory. --city file --runs 3 --save file: writes every number of every count; --with file: compares with such a file, number by number and in sums. --fill 1.1: homes and jobs for that many million people on the streets of a city without buildings; --steps 1: every step of the count.</summary>
public partial class CountTime : Node
{
    public override void _Ready()
    {
        try { Go(); } catch (Exception e) { GD.Print("BAD  " + e); } GetTree().Quit();
    }
    static readonly Stopwatch _since = Stopwatch.StartNew(); static void Say(string s) { s = $"{_since.Elapsed.TotalSeconds,6:0.0} s  {s}"; GD.Print(s); if (ShotRig.Arg("live") is { Length: > 0 } f) File.AppendAllText(f, s + "\n"); }
    void Go()
    {
        City.NoRest = true; City.AllWaves = ShotRig.Arg("all", "0") != "0"; /* every wave in every count, as up to 7.0 */ if (ShotRig.Arg("big") is { Length: > 0 } bf) City.BigFrom = int.Parse(bf); var c = SaveGame.Load(ShotRig.Arg("city")); c.CivicSize = BuildingFactory.CivicSize; Say($"{c.Net.Edges.Count} pieces, {c.Net.Nodes.Count} junctions, {c.Buildings.Count} buildings, {c.Hoods.Count} neighborhoods");
        if (ShotRig.Arg("fill") is { Length: > 0 } f) Fill(c, float.Parse(f, System.Globalization.CultureInfo.InvariantCulture));
        int runs = int.Parse(ShotRig.Arg("runs", "3")); var steps = new Dictionary<string, double>(); if (ShotRig.Arg("steps") != "") City.Timed = (w, ms) => { lock (steps) steps[w] = steps.GetValueOrDefault(w) + ms; };
        BinaryWriter save = ShotRig.Arg("save") is { Length: > 0 } sf ? new(File.Create(sf)) : null; BinaryReader with = ShotRig.Arg("with") is { Length: > 0 } wf ? new(File.OpenRead(wf)) : null; int differ = 0;
        for (int run = 0; run < runs; run++)
        {
            steps.Clear(); GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(); long had = GC.GetTotalMemory(true), most = 0; bool on = true; var watch = new Thread(() => { while (on) { most = Math.Max(most, GC.GetTotalMemory(false)); Thread.Sleep(20); } }) { IsBackground = true }; watch.Start(); long made = GC.GetTotalAllocatedBytes();
            var before = c.Traffic; var sw = Stopwatch.StartNew(); double cpu = Process.GetCurrentProcess().TotalProcessorTime.TotalSeconds; c.StartTraffic(); double snap = sw.Elapsed.TotalMilliseconds; double slow = 0; int n = 0; sw.Restart(); while (c.Traffic == before && sw.Elapsed.TotalSeconds < 1200) { long t = Stopwatch.GetTimestamp(); c.PumpTraffic(); double ms = Stopwatch.GetElapsedTime(t).TotalMilliseconds; slow = Math.Max(slow, ms); n++; Thread.Sleep(2); } for (int k = 0; k < 20; k++) c.PumpTraffic();
            on = false; watch.Join(); cpu = Process.GetCurrentProcess().TotalProcessorTime.TotalSeconds - cpu; var r = c.Traffic; made = GC.GetTotalAllocatedBytes() - made; long kept = GC.GetTotalMemory(true);
            Say($"count {run + 1}: {City.WavesCounted} waves, {r.Millis / 1000:0.00} s ({cpu:0} s of processor time); the game stood still {snap:0} ms before and {slow:0} ms at most after; memory {had >> 20} MB before, {most >> 20} at most, {kept >> 20} kept, {made >> 20} made, process {Process.GetCurrentProcess().PeakWorkingSet64 >> 20} at most");
            long pieces = r.Trips.Sum(t => (long)t.Edges.Length); Say($"   {c.Hoods.Count} neighborhoods, {r.Trips.Count} trips of {(float)pieces / Math.Max(1, r.Trips.Count):0.0} pieces, longest {r.Trips.Max(t => t.Edges.Length)}; commute {r.AvgCommuteMin:0.000}, walk {r.WalkShare:P2}, bus {r.BusShare:P2}, rail {r.RailShare:P2}, car {r.CarShare:P2}; cars {r.Cars0.Sum(x => (double)x) + r.Cars1.Sum(x => (double)x):0}, trucks {r.Trucks0.Sum(x => (double)x) + r.Trucks1.Sum(x => (double)x):0}, walkers {r.Walk0.Sum(x => (double)x) + r.Walk1.Sum(x => (double)x):0}, jobless {r.JoblessAvg:P2}, passing {r.Passing:0}");
            if (steps.Count > 0) Say("   " + string.Join(", ", steps.Where(q => q.Value >= 1).OrderByDescending(q => q.Value).Select(q => $"{q.Key} {q.Value:0}")));
            foreach (var (name, now) in Numbers(r))
            {
                if (save != null) { save.Write(name); save.Write(now.Length); save.Write(MemoryMarshal.AsBytes<float>(now)); }
                if (with == null) continue; string nm = with.ReadString(); int len = with.ReadInt32(); var was = new float[len]; with.BaseStream.ReadExactly(MemoryMarshal.AsBytes(was.AsSpan())); if (nm != name || len != now.Length) { differ++; Say($"   BAD  {name}: {now.Length} numbers, {nm} {len} before"); continue; }
                int d = 0; double gap = 0, all = 0, a = 0, b = 0, ab = 0, aa = 0, bb = 0; for (int i = 0; i < len; i++) { if (BitConverter.SingleToInt32Bits(now[i]) != BitConverter.SingleToInt32Bits(was[i])) d++; double x = now[i], y = was[i]; if (Math.Abs(x) > 1e7 || Math.Abs(y) > 1e7 || double.IsNaN(x) || double.IsNaN(y)) continue; gap += Math.Abs(x - y); all += Math.Abs(y); a += x; b += y; ab += x * y; aa += x * x; bb += y * y; }
                if (d == 0) continue; differ++; Say($"   DIFFERS {name}: {d} of {len}; sums {a:0.##} and {b:0.##} before ({(b == 0 ? 0 : a / b - 1):P2}), off by {(all == 0 ? 0 : gap / all):P1} on average, alike {(len * ab - a * b) / Math.Sqrt(Math.Max(1e-9, (len * aa - a * a) * (len * bb - b * b))):0.0000}");
            }
        }
        save?.Dispose(); if (with != null) Say(differ == 0 ? "ok   every number is the same as before" : $"{differ} lists differ");
    }
    static IEnumerable<(string, float[])> Numbers(City.TrafficResult r)
    {
        static float[] I(int[] a) => a == null ? Array.Empty<float>() : MemoryMarshal.Cast<int, float>(a).ToArray(); static float[] F(float[] a) => a ?? Array.Empty<float>();
        yield return ("roads", I(r.EdgeId)); yield return ("cars", r.Cars0.Concat(r.Cars1).ToArray()); yield return ("trucks", r.Trucks0.Concat(r.Trucks1).ToArray()); yield return ("walkers", r.Walk0.Concat(r.Walk1).ToArray()); yield return ("commute", r.Commute); yield return ("freight", r.Freight); yield return ("riders", r.Riders); yield return ("search", r.Search); yield return ("park", r.ParkDay.Concat(r.ParkNight).ToArray());
        yield return ("rush", r.Rush); yield return ("lets", r.Lets); yield return ("turns", r.Turn); yield return ("rail pairs", r.RailOD); yield return ("lots", r.LotDay.Concat(r.LotNight).ToArray()); yield return ("stops", F(r.StopOn).Concat(F(r.StopOff)).Concat(F(r.StopFull)).ToArray()); yield return ("reasons", r.Why.SelectMany(x => x).ToArray()); yield return ("waves", r.Wave.SelectMany(x => x).SelectMany(x => x).ToArray()); yield return ("passing", r.Pass.SelectMany(x => x).ToArray());
        yield return ("jobless", r.Jobless); yield return ("jobs near", r.JobsNear); yield return ("flow all", r.FlowAll); yield return ("flow work", r.FlowWork); yield return ("flow ride", r.FlowRide); yield return ("flow car", r.FlowCar); yield return ("hood time", r.HoodTime); yield return ("hood late", r.HoodLate); yield return ("hood empty", r.HoodEmpty); yield return ("hood choke", I(r.HoodChoke)); yield return ("hood exit", r.HoodExit); yield return ("hood mode", r.HoodMode);
        yield return ("shares", new[] { r.Passing, r.JoblessAvg, r.AvgCommuteMin, r.WalkShare, r.BusShare, r.CarShare, r.RailShare, r.OnBus });
        yield return ("trip sizes", r.Trips.SelectMany(t => new[] { t.Weight, t.Meters, t.Seconds }).ToArray()); yield return ("trip ends", I(r.Trips.SelectMany(t => new[] { t.From, t.To, t.Station, t.Other, t.Wealth | (int)t.Mode << 4 | (int)t.Purpose << 8 | (t.Back ? 1 << 12 : 0) | (t.Ride ? 1 << 13 : 0) | (t.Ends ? 1 << 14 : 0) | (t.Through ? 1 << 15 : 0) }).ToArray())); yield return ("trip roads", I(r.Trips.SelectMany(t => t.Edges).ToArray())); yield return ("trip ways", r.Trips.SelectMany(t => t.Dirs).Select(x => (float)x).ToArray());
        yield return ("trips by road", I(new[] { r.CarTrips, r.WalkTrips, r.BusTrips }.SelectMany(m => m.OrderBy(q => q.Key).SelectMany(q => q.Value.Select(t => t.From * 31 + t.To).Append(q.Key))).ToArray()));
    }

    /// <summary>Homes on most streets, shops and offices along the big ones and in centers, plants here and there. No plots and no lots, only what the count asks for.</summary>
    static void Fill(City c, float million)
    {
        var r = new Random(7); var streets = c.Net.Edges.Values.Where(e => !e.T.Fast && !e.T.IsPath && e.T.HasWalk && e.Length > 35).OrderBy(e => e.Id).ToList(); var core = new[] { new Vector2(25824, 57742), new Vector2(24500, 45500), new Vector2(23000, 38500), new Vector2(30500, 65000), new Vector2(34000, 27500) }; int id = c.Buildings.Count == 0 ? 1 : c.Buildings.Keys.Max() + 1;
        float Near(Vector2 p) => core.Max(q => MathF.Exp(-p.DistanceTo(q) / 2500)); var plan = new List<(RoadEdge e, Dev d, float size, float at)>(); double homes = 0, jobs = 0;
        foreach (var e in streets) { var p = e.C.At(e.Length / 2); float near = Near(p), u = (float)r.NextDouble(); bool work = u < 0.05f + 0.35f * near + (e.T.Rank >= 2 ? 0.25f : 0); int n = Math.Clamp((int)(e.Length / 24), 1, 8); for (int k = 0; k < n; k++) { float x = (k + 0.5f) * e.Length / n; float v = (float)r.NextDouble(); if (work) { var d = v < 0.4f ? Dev.CS1 : v < 0.6f ? Dev.CS2 : v < 0.75f ? Dev.CO2 : v < 0.85f ? Dev.CO3 : v < 0.93f ? Dev.IM : Dev.ID; float s = (6 + 240 * near * near) * (d >= Dev.CO2 ? 2 : 1) * (0.5f + v); plan.Add((e, d, s, x)); jobs += s; } else { var d = v < 0.35f ? Dev.R1 : v < 0.85f ? Dev.R2 : Dev.R3; float s = 3 + 160 * near * near + (r.Next(12) == 0 ? 30 : 0); plan.Add((e, d, s, x)); homes += s; } } }
        double kh = million * 1e6 / homes, kj = million * 0.5e6 / jobs; foreach (var (e, d, size, x) in plan)
        {
            bool home = d <= Dev.R3; float s = (float)(size * (home ? kh : kj)); int cap = (int)s + (r.NextDouble() < s - (int)s ? 1 : 0); if (cap == 0) continue; int side = r.Next(2) * 2 - 1; var p = e.C.At(x); var o = e.C.Right(x) * side; var b = new Building { Id = id++, Dev = d, Zone = home ? cap > 40 ? Zone.ResHigh : cap > 9 ? Zone.ResMed : Zone.ResLow : d >= Dev.ID ? Zone.IndMed : cap > 60 ? Zone.OffMed : Zone.ComLow, State = BuildState.Active, Capacity = cap, Occupancy = 1, Homes = home ? Math.Max(1, (int)(cap / 2.7f)) : 0, Edge = e, EdgeS = x, EdgeSide = side, Spec = new BuildingSpec(home ? Look.WalkUp : Look.OfficeMid, 2, 2, 1, (byte)(d is Dev.R1 or Dev.CS1 or Dev.ID ? 1 : d is Dev.R3 or Dev.CO3 ? 3 : 2), id) };
            var f = p + o * (e.T.Half + 1); var a = new Vector2(-o.Y, o.X) * 8; b.SetGround(new[] { f - a, f + a, f + a + o * 16, f - a + o * 16 }); b.Schooled[0] = b.Schooled[1] = 0.8f; c.Buildings[b.Id] = b;
        }
        // Schools and parks, one for about 9,000 and 4,000 people.
        int school = (int)(million * 1e6 / 9000), park = (int)(million * 1e6 / 4000); for (int k = 0; k < school + park; k++) { var e = streets[r.Next(streets.Count)]; float x = e.Length / 2; var o = e.C.Right(x); var def = CivicDef.Of(k < school ? Look.ElementarySchool : CivicDef.All.First(d => d.Park > 0).Look); var b = new Building { Id = id++, Dev = Dev.CS2, Zone = Zone.Civic, Civic = def, State = BuildState.Active, Capacity = def.Jobs, Occupancy = 1, Users = def.Students * 0.8f, Edge = e, EdgeS = x, EdgeSide = 1, Spec = new BuildingSpec(def.Look, 3, 3, 1, 2, id) }; var f = e.C.At(x) + o * (e.T.Half + 1); var a = new Vector2(-o.Y, o.X) * 12; b.SetGround(new[] { f - a, f + a, f + a + o * 24, f - a + o * 24 }); c.Buildings[b.Id] = b; }
        Say($"{c.Buildings.Count} buildings for the count, {c.Buildings.Values.Where(b => b.IsHome).Sum(b => (long)b.Count)} people, {c.Buildings.Values.Where(b => b.IsJob).Sum(b => (long)b.Count)} jobs");
    }
}
