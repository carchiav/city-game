using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// Knits the roads of a city (City.Knit) and looks whether everything else is where it was. --city file; --aside 0.35, --longest 420; --file name saves it under another name;
/// --only sum: just a fingerprint of the city as it is saved, to compare two versions of the game; --count 1 counts the traffic before and after; --days 20 lets both live on.
/// </summary>
public partial class KnitTest : Node3D
{
    public override void _Ready() { try { Go(); } catch (Exception e) { GD.Print("BAD  stopped: " + e); } GetTree().Quit(); }
    static readonly Stopwatch T0 = Stopwatch.StartNew(); static void Say(string s) => GD.Print($"{T0.Elapsed.TotalSeconds,6:0.0} s  {s}"); static float Num(string n, float d) => ShotRig.Arg(n) is { Length: > 0 } a ? float.Parse(a, System.Globalization.CultureInfo.InvariantCulture) : d;
    static string Sum(byte[] b) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(b))[..16];
    static Knitting Rules => new() { Aside = Num("aside", 0.35f), Longest = Num("longest", 420), Fast = ShotRig.Arg("fast") == "1" };
    /// <summary>For other tests: the city asked for, knitted first with --knit 1.</summary>
    public static City Open() { var c = SaveGame.Load(ShotRig.Arg("city")); if (ShotRig.Arg("knit") == "1") { var k = Rules; c = c.Knit(k); GD.Print("   knitted: " + k); } return c; }

    void Go()
    {
        if (ShotRig.Arg("only") == "sum") { var x = SaveGame.Load(ShotRig.Arg("city")); var b = SaveGame.Bytes(x); Say($"{b.Length} bytes, {Sum(b)}"); return; }
        if (ShotRig.Arg("big") == "1") { Big(); return; } var sw = Stopwatch.StartNew(); var was = SaveGame.Load(ShotRig.Arg("city")); double t0 = sw.Elapsed.TotalSeconds; long m0 = Mem(); var first = SaveGame.Bytes(was); long at = Mem(); sw.Restart(); var c = SaveGame.FromBytes(first); double open0 = sw.Elapsed.TotalSeconds; long one = Mem() - at;
        var seen = new Seen(was); Compare("saved and opened again without knitting", seen, c); var land = (float[])c.Hf.H.Clone(); sw.Restart(); var k = Rules; c = c.Knit(k); Say($"knitted in {sw.Elapsed.TotalSeconds:0.0} s: {k}"); int beside = 0; var moved = was.Buildings.Values.Where(b => c.Buildings.GetValueOrDefault(b.Id) is not { } o || o.Center != b.Center).Select(b => b.Box).ToList(); int low = 0; float most = 0; var spot = Vector2.Zero; for (int i = 0; i < land.Length; i++) if (c.Hf.H[i] != land[i]) { if (moved.Any(b => b.Grow(24).HasPoint(new Vector2(i % W.HN, i / W.HN) * W.HStep))) { beside++; continue; } low++; float by = MathF.Abs(c.Hf.H[i] - land[i]); if (by > most) { most = by; spot = new Vector2(i % W.HN, i / W.HN) * W.HStep; } } Say($"{(low < land.Length / 1000 && most < 1.2f ? "ok  " : "BAD ")} the ground: {low:N0} of {land.Length:N0} spots differ, {most:0.00} m at most at {spot}, and {beside:N0} beside the {moved.Count} lots that moved"); GD.Print($"   spot was {land[(int)(spot.Y / W.HStep) * W.HN + (int)(spot.X / W.HStep)]}, now {c.Hf.H[(int)(spot.Y / W.HStep) * W.HN + (int)(spot.X / W.HStep)]}; lots near: " + string.Join("; ", was.Buildings.Values.Where(b => b.Box.Grow(14).HasPoint(spot)).Select(b => $"{b.Id} {b.Look} y {b.Y} now {c.Buildings[b.Id].Y}")) + $"; lots with another height {was.Buildings.Values.Count(b => c.Buildings[b.Id].Y != b.Y)}"); foreach (var e in was.Net.EdgesIn(new Rect2(spot, Vector2.Zero).Grow(6)).Concat(c.Net.EdgesIn(new Rect2(spot, Vector2.Zero).Grow(6)))) { float s = e.C.Closest(spot, out float dd); GD.Print($"   road {e.Id} {dd:0.00} m off, {e.HeightAt(s)}, bridge {e.BridgeAt(s)}"); } land = null; foreach (var n in was.Net.Nodes.Values.OrderBy(n => n.P.DistanceTo(spot)).Take(3)) GD.Print($"   near there: node {n.Id} {n.P} {n.Shape}, " + string.Join(", ", n.Legs.Select(l => $"{l.E.T.Kind} {l.E.Name} {l.E.Length:0} m cut {l.Cut:0.0} of {l.Want:0.0}")) + "; now " + (c.Net.Nodes.TryGetValue(n.Id, out var o) ? string.Join(", ", o.Legs.Select(l => $"{l.E.Length:0} m cut {l.Cut:0.0}")) : "gone")); int hm = 0; foreach (var e in was.Net.Edges.Values) { float dy = 0; for (float s = 0; s <= e.Length; s += 4) { var p = e.C.At(s); if (c.Net.Nearest(p, 3, out float t, x => x.Name == e.Name && x.T == e.T) is { } f) dy = Math.Max(dy, MathF.Abs(f.HeightAt(t) - e.HeightAt(s))); } if (dy > 0.06f && hm++ < 8) GD.Print($"   road {e.Id} {e.T.Kind} {e.Name} at {e.C.At(e.Length / 2)}: {dy:0.00} m up or down"); } if (hm > 0) Say($"BAD  {hm} roads have other heights");
        GD.Print("before:"); Whole(was.Net); GD.Print("knitted:"); Whole(c.Net); Compare("knitted", seen, c); var bytes = SaveGame.Bytes(c); var net = c.Net; c = null; at = Mem(); sw.Restart(); var d = SaveGame.FromBytes(bytes); double open1 = sw.Elapsed.TotalSeconds; long two = Mem() - at; Same(net, d.Net); net = null; Whole(d.Net); Compare("knitted, saved and opened", seen, d);
        bool Again(byte[] b) => Sum(SaveGame.Bytes(SaveGame.FromBytes(b))) == Sum(b); Say($"     opened and saved once more, the same to the last bit: {Again(first)} before, {Again(bytes)} knitted");
        Say($"pieces {was.Net.Edges.Count:N0} to {d.Net.Edges.Count:N0}, nodes {was.Net.Nodes.Count:N0} to {d.Net.Nodes.Count:N0}; opening from memory {open0:0.0} s to {open1:0.0} s; saved without packing {first.Length / 1e6:0.0} MB to {bytes.Length / 1e6:0.0} MB; memory of the city {one / 1e6:0} MB to {two / 1e6:0} MB; first opening from the file {t0:0.0} s");
        if (ShotRig.Arg("file") is { Length: > 0 } file) { d.Name = System.IO.Path.GetFileNameWithoutExtension(file); Say($"ground lowered under junctions: {UnderJunctions.Clear(d.Hf, d.Net.Nodes.Values, 0, 0, W.HN - 1, W.HN - 1)} spots"); d.TrafficNow(); d.UpdateLines(); d.TrafficNow(); SaveGame.Save(d, d.Name).Wait(); string at1 = System.IO.Path.Combine(SaveGame.Dir, d.Name + ".city"); if (file.Contains('/')) { System.IO.File.Move(at1, file, true); at1 = file; } Say("saved: " + at1); }
        if (Num("open", 0) is var times and > 0) for (int i = 0; i < times; i++) foreach (var (n, b) in new[] { ("before ", first), ("knitted", bytes) }) { var parts = new Dictionary<string, double>(); City.Timed = (w, ms) => { lock (parts) parts[w] = parts.GetValueOrDefault(w) + ms; }; sw.Restart(); var x = SaveGame.FromBytes(b); double all = sw.Elapsed.TotalSeconds; sw.Restart(); var net2 = new RoadNetwork(); net2.Restore(x.Net.Take()); double bare = sw.Elapsed.TotalMilliseconds; var z = new ZoneGrid(net2, x.Hf); sw.Restart(); z.Rebuild(new(), new Rect2(0, 0, W.Size, W.Size)); Say($"{n}: {all:0.00} s; net alone {bare:0} ms, plots alone {sw.Elapsed.TotalMilliseconds:0} ms; {string.Join(", ", parts.OrderByDescending(q => q.Value).Take(8).Select(q => $"{q.Key} {q.Value:0}"))}"); }
        var both = new[] { ("before ", was), ("knitted", d) };
        if (ShotRig.Arg("count") == "1") { for (int i = 0; i < 3; i++) foreach (var (n, x) in both) Count($"{n}, count {i + 1}", x); }
        int days = (int)Num("days", 0); if (days > 0) foreach (var (n, x) in both) { int p = x.Population, b = x.Buildings.Count; x.CivicSize = BuildingFactory.CivicSize; x.NameMaker = Names.Make; for (int i = 0; i < days; i++) x.StepDay(); x.TrafficNow(); Say($"{n}, {days} days on: people {p:N0} to {x.Population:N0}, buildings {b:N0} to {x.Buildings.Count:N0}, commute {x.Traffic.AvgCommuteMin:0.00}, lines in trouble {x.MyLines.Count(l => l.Trouble != null)}"); }
    }
    static long Mem() { GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(); return GC.GetTotalMemory(true); }

    /// <summary>Whether the net is sound: every road begins and ends at its nodes, its pieces hang together, its heights are numbers.</summary>
    static void Whole(RoadNetwork net)
    {
        int bad = 0; float kink = 0, gap = 0; foreach (var e in net.Edges.Values)
        {
            if (e.T.Kind != RoadKind.Ramp && !e.T.Fast && (e.C.A.DistanceTo(e.A.P) > 0.3f || e.C.B.DistanceTo(e.B.P) > 0.3f) || !e.A.Edges.Contains(e) || !e.B.Edges.Contains(e) || !e.Y.All(float.IsFinite) || e.Y.Length != e.Bridge.Length || !float.IsFinite(e.Length)) { if (bad++ < 5) GD.Print($"   odd: road {e.Id} {e.T.Kind} {e.Name} at {e.C.A}, ends {e.C.A.DistanceTo(e.A.P):0.00} and {e.C.B.DistanceTo(e.B.P):0.00} m from its nodes"); }
            if (e.C.Links is { } l) for (int i = 1; i < l.P.Length; i++) { gap = Math.Max(gap, l.P[i].A.DistanceTo(l.P[i - 1].B)); kink = Math.Max(kink, MathF.Abs(l.P[i - 1].Dir(l.P[i - 1].Length).AngleTo(l.P[i].Dir(0)))); }
        }
        Say($"{(bad == 0 && kink < 0.012f && gap < 0.05f ? "ok  " : "BAD ")} the net: {bad} odd roads; {net.Edges.Values.Count(e => e.C.Links != null):N0} wind, with up to {net.Edges.Values.Max(e => e.C.Count())} pieces; inside them gaps up to {gap * 1000:0} mm, corners up to {Mathf.RadToDeg(kink):0.00} degrees");
    }
    static void Same(RoadNetwork a, RoadNetwork b)
    {
        int bad = a.Edges.Count == b.Edges.Count && a.Nodes.Count == b.Nodes.Count ? 0 : 1; foreach (var e in a.Edges.Values) if (!b.Edges.TryGetValue(e.Id, out var f) || !Curves.Same(e.C, f.C) || !e.Y.AsSpan().SequenceEqual(f.Y) || e.Opt != f.Opt || e.Name != f.Name || !e.Cross.AsSpan().SequenceEqual(f.Cross) || MathF.Abs(e.CutA - f.CutA) + MathF.Abs(e.CutB - f.CutB) > 0.01f) bad++; Say($"{(bad == 0 ? "ok  " : "BAD ")} saved and opened: {bad} roads differ");
    }

    /// <summary>What there is to compare of a city, so that a very big one need not stay in memory beside the other.</summary>
    sealed class Seen
    {
        public (Vector2 c, Zone z, float area)[] Plots; public readonly Dictionary<int, (Look look, BuildingSpec spec, Vector2 at, Vector2 front, string street, bool edge, Vector2 spot, bool cells, float[] off)> Lots = new(); public (TransitKind k, Vector2 p)[] Stops; public int All, Lines, Trouble; public double Way;
        public Seen(City c)
        {
            Plots = c.Zones.Strips.Values.SelectMany(s => s).SelectMany(s => s.Cells).Where(x => x != null && x.Zone != Zone.None).Select(x => (x.C, x.Zone, x.Area)).ToArray();
            foreach (var x in c.Buildings.Values) Lots[x.Id] = (x.Look, x.Spec, x.Center, x.FrontMid, x.Edge?.Name, x.Edge != null, x.Edge?.C.At(x.EdgeS) ?? x.Center, x.Cells.Count > 0, x.Edge?.T.Zonable == true ? Enumerable.Range(0, 5).Select(i => { x.Edge.C.Closest(x.Ground[0].Lerp(x.Ground[1], i / 4f), out float d); return d; }).ToArray() : null);
            c.UpdateLines(); Stops = c.Stops.Where(s => s.B == null).Select(s => (s.Kind, s.P)).ToArray(); All = c.Stops.Count; Lines = c.Lines.Count; Trouble = c.MyLines.Count(l => l.Trouble != null); Way = c.Lines.Sum(l => (double)l.Length) / 1000;
        }
    }
    static void Compare(string what, Seen a, City b)
    {
        string At(Vector2 p) => $"({p.X:0},{p.Y:0})"; int lost = 0, other = 0, n = 0; double area0 = 0, area1 = 0; var show = new List<string>(); foreach (var (c, z, area) in a.Plots) { n++; area0 += area; var y = b.Zones.CellAt(c); if (y == null) { lost++; if (show.Count < 6 && n % 7 == 0) show.Add(At(c)); } else if (y.Zone != z) other++; }
        foreach (var ss in b.Zones.Strips.Values) foreach (var s in ss) foreach (var x in s.Cells) if (x != null && x.Zone != Zone.None) area1 += x.Area;
        int gone = 0, loose0 = a.Lots.Values.Count(x => !x.edge), loose1 = b.Buildings.Values.Count(x => x.Edge == null), street = 0, bare = 0, under = 0; float moved = 0; double shift = 0; int worst = 0; foreach (var (id, x) in a.Lots)
        {
            var y = b.Buildings.GetValueOrDefault(id); if (y == null || y.Center != x.at || y.Spec != x.spec) { if (gone++ < 8) GD.Print($"   changed: {x.look} {id} at {At(x.at)}, {(y == null ? "gone" : $"moved {y.Center.DistanceTo(x.at):0.00} m, front {y.FrontMid.DistanceTo(x.front):0.00} m, {x.spec.DepthCells} to {y.Spec.DepthCells} deep")}, street {x.street}"); continue; }
            if (x.cells && y.Cells.Count == 0) bare++; if (!x.edge || y.Edge == null) continue; if (x.street != y.Edge.Name) street++; float d = x.spot.DistanceTo(y.Edge.C.At(y.EdgeS)); shift += d; if (d > moved) { moved = d; worst = id; }
            if (x.off != null) for (int i = 0; i <= 4; i++) { y.Edge.C.Closest(y.Ground[0].Lerp(y.Ground[1], i / 4f), out float d1); if (d1 < y.Edge.T.Half - 0.4f && d1 < x.off[i] - 0.2f) { under++; break; } }
        }
        Say($"--- {what}: {n:N0} zoned plots, {lost:N0} without a plot there now, {other:N0} of another zone; zoned ground {area1 / Math.Max(1, area0) - 1:P2}{(show.Count > 0 ? "; lost at " + string.Join(" ", show) : "")}");
        Say($"    {a.Lots.Count:N0} buildings, {gone} gone or changed, {b.Buildings.Count - a.Lots.Count + 0} more or less; without a street {loose0} before, {loose1} now; on another street {street}, without plots {bare}, further in the road {under}; the spot on the street moved {shift / Math.Max(1, a.Lots.Count):0.000} m on average, {moved:0.0} m at most (building {worst})");
        b.UpdateLines(); var s1 = b.Stops.Where(s => s.B == null).ToList(); float far = 0; int off = 0; foreach (var (k, p) in a.Stops) { float d = 1e6f; foreach (var t in s1) if (t.Kind == k) d = Math.Min(d, t.P.DistanceTo(p)); far = Math.Max(far, d); if (d > 3) off++; }
        Say($"    stops {a.All} and {b.Stops.Count}, in the street {off} of {a.Stops.Length} moved more than 3 m, {far:0.0} m at most; lines {a.Lines} and {b.Lines.Count}, in trouble {a.Trouble} and {b.MyLines.Count(l => l.Trouble != null)}, length {a.Way:0.00} and {b.Lines.Sum(l => (double)l.Length) / 1000:0.00} km");
    }

    static void Count(string n, City x) { City.NoRest = true; x.CivicSize = BuildingFactory.CivicSize; var sw = Stopwatch.StartNew(); x.TrafficNow(); var r = x.Traffic; Say($"{n}: {sw.Elapsed.TotalSeconds:0.00} s; {r.Trips.Count} trips of {r.Trips.Average(t => t.Edges.Length):0.0} pieces; commute {r.AvgCommuteMin:0.00} min, walk {r.WalkShare:P1}, transit {r.BusShare + r.RailShare:P1}, car {r.CarShare:P1}; {x.Net.Edges.Values.Sum(e => (double)(e.Cars[0] + e.Cars[1]) * e.Length) / 1e6:N0} thousand car km"); }
    /// <summary>For a city as big as San Diego (--big 1): never two of them at once.</summary>
    void Big()
    {
        int counts = (int)Num("count", 0); var sw = Stopwatch.StartNew(); long at = Mem(); var c = SaveGame.Load(ShotRig.Arg("city")); Say($"opened from the file in {sw.Elapsed.TotalSeconds:0.0} s"); long m0 = Mem() - at; var seen = new Seen(c); int e0 = c.Net.Edges.Count, n0 = c.Net.Nodes.Count; Whole(c.Net);
        var plain = SaveGame.Bytes(c); for (int i = 0; i < counts; i++) Count($"before, count {i + 1}", c); long busy0 = Mem() - at; c = null; Mem(); sw.Restart(); c = SaveGame.FromBytes(plain); double open0 = sw.Elapsed.TotalSeconds; Compare("saved and opened again without knitting", seen, c); int size0 = plain.Length; plain = null;
        var k = Rules; sw.Restart(); c.Net.Knit(k.For(c)); Say($"knitted in {sw.Elapsed.TotalSeconds:0.0} s: {k}"); var bytes = SaveGame.Bytes(c); c = null; at = Mem(); sw.Restart(); c = SaveGame.FromBytes(bytes); double open1 = sw.Elapsed.TotalSeconds; long m1 = Mem() - at; Whole(c.Net); Compare("knitted", seen, c);
        Say($"pieces {e0:N0} to {c.Net.Edges.Count:N0}, nodes {n0:N0} to {c.Net.Nodes.Count:N0}; opening from memory {open0:0.0} s to {open1:0.0} s; saved without packing {size0 / 1e6:0.0} MB to {bytes.Length / 1e6:0.0} MB; memory of the city {m0 / 1e6:0} MB to {m1 / 1e6:0} MB"); bytes = null;
        for (int i = 0; i < counts; i++) Count($"knitted, count {i + 1}", c); Say($"memory after counting {busy0 / 1e6:0} MB to {(Mem() - at) / 1e6:0} MB");
    }
}