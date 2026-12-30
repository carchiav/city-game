using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>
/// How long the game stands still for one step of road building, and in the frames after it. --city file, --times 5 (places tried for each kind of step), --at x,z, --within 2500 (metres around it), --run 1 (the city's clock runs), --parts 6 (how many of the named costs), --only street,ghost,... .
/// Works without a window: then only the work of the processor counts. The numbers are middle and worst of all places, in milliseconds.
/// </summary>
public partial class EditTime : Node3D
{
    Game _g; City _c; Random _r = new(5); Vector2 _at; float _within; int _times, _parts; readonly Dictionary<string, List<Shot>> _all = new(); readonly List<(string what, double ms)> _now = new(); double _calm; string[] _only;
    sealed class Shot { public double Ms, Worst, After; public Dictionary<string, double> Parts = new(), Later = new(); public long Made; }
    SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); static float Num(string k, string d) => float.Parse(ShotRig.Arg(k, d), System.Globalization.CultureInfo.InvariantCulture);
    public override async void _Ready() { try { await All(); } catch (Exception e) { GD.Print("BAD  stopped: " + e); } GetTree().Quit(); }

    async Task All()
    {
        string file = ShotRig.Arg("city"); Settings.ForTest = (GfxPreset)(int)Num("preset", "3"); var sw = Stopwatch.StartNew(); Game.TestCity = () => SaveGame.Load(file); _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); _c = _g.City; double opened = sw.Elapsed.TotalSeconds;
        Gauge(); _c.Free = true; _times = (int)Num("times", "5"); _parts = (int)Num("parts", "6"); _within = Num("within", "2500"); _only = ShotRig.Arg("only", "").Split(',', StringSplitOptions.RemoveEmptyEntries);
        _at = _c.Buildings.Values.Where(b => b.IsHome).OrderByDescending(b => b.Homes).Select(b => b.Center).FirstOrDefault(new Vector2(W.Size / 2, W.Size / 2)); if (ShotRig.Arg("at", "") is { Length: > 2 } a) { var q = a.Split(','); _at = new(float.Parse(q[0]), float.Parse(q[1])); } Go(_at);
        for (int i = 0; i < 4000 && (i < 200 || _g.Blds.Waiting + _g.Yards.Waiting + _g.Roads.Waiting > 0); i++) await Calm(); GD.Print($"{_c.Name}: {_c.Population:N0} people, {_c.Buildings.Count:N0} buildings, {_c.Net.Edges.Count:N0} pieces of road, opened in {opened:0} s, still to be drawn {_g.Blds.Waiting} {_g.Yards.Waiting} {_g.Roads.Waiting}");
        _c.Paused = Num("run", "0") == 0; City.Timed = (w, ms) => { lock (_now) _now.Add((w, ms)); }; var calm = new List<double>(); for (int i = 0; i < 120; i++) { double f = Own(); await Calm(); calm.Add(Own() - f); } _calm = calm.OrderBy(x => x).ElementAt(60); GD.Print($"a quiet frame {_calm:0.0} ms, worst of 120 {calm.Max():0.0}");
        int before = _c.Net.Edges.Count; for (int k = 0; k < _times; k++) { await Streets(k); await Freeway(k); await Ring(k); } int left = _c.Net.Edges.Count; GD.Print($"marks compared {_marks} times"); GD.Print(before == left ? "ok   everything was taken back, as many roads as before" : $"PROBLEMS  {left} pieces of road, {before} before");
        GD.Print("step                         middle   worst | frames after: worst one, added in all | MB | what it was"); foreach (var (name, l) in _all) { double Mid(IEnumerable<double> v) { var s = v.OrderBy(x => x).ToArray(); return s[s.Length / 2]; } string Named(Func<Shot, Dictionary<string, double>> f) => string.Join(", ", l.SelectMany(s => f(s)).GroupBy(q => q.Key).Select(g => (g.Key, ms: g.Sum(q => q.Value) / l.Count)).Where(q => q.ms >= 0.3).OrderByDescending(q => q.ms).Take(_parts).Select(q => $"{q.Key} {q.ms:0.0}")); GD.Print($"{name,-26} {Mid(l.Select(s => s.Ms)),8:0.0} {l.Max(s => s.Ms),7:0.0} | {Mid(l.Select(s => s.Worst)),7:0.0} {Mid(l.Select(s => s.After)),7:0.0} | {Mid(l.Select(s => s.Made / 1e6)),5:0.0} | {Named(s => s.Parts)}"); GD.Print($"{"",-52} later: {Named(s => s.Later)}"); }
        GD.Print($"memory in use {GC.GetTotalMemory(true) / 1e6:0} MB, process {Process.GetCurrentProcess().WorkingSet64 / 1e6:0} MB");
    }
    [System.Runtime.InteropServices.DllImport("kernel32")] static extern bool QueryThreadCycleTime(IntPtr h, out ulong cycles); [System.Runtime.InteropServices.DllImport("kernel32")] static extern IntPtr GetCurrentThread();
    /// <summary>Milliseconds the game's main thread has really computed, not waited (without a window a frame waits for the clock).</summary>
    static double Own() { if (!System.OperatingSystem.IsWindows()) return Stopwatch.GetTimestamp() * 1000.0 / Stopwatch.Frequency; QueryThreadCycleTime(GetCurrentThread(), out ulong a); return a / _perMs; } static double _perMs = 1;
    static void Gauge() { if (!System.OperatingSystem.IsWindows()) return; _perMs = 1; var w = Stopwatch.StartNew(); double a = Own(); while (w.ElapsedMilliseconds < 60) { } _perMs = (Own() - a) / w.Elapsed.TotalMilliseconds; }
    async Task Calm() { await Frame(); while (_c.Current is { } m) _c.Answer(m, 0); lock (_now) _now.Clear(); }
    void Go(Vector2 p) { _g.Rig.Focus = new Vector3(p.X, _c.Hf.Sample(p.X, p.Y), p.Y); _g.Rig.Dist = Num("dist", "500"); _g.Rig.Pitch = 0.8f; _g.Rig.Yaw = 0.3f; _g.Rig.Jump(); }

    /// <summary>Does one thing, times it, and then looks at the next forty frames.</summary>
    async Task<bool> Step(string name, Func<bool> act, int after = 40)
    {
        if (_only.Length > 0 && !_only.Any(name.Contains)) return act(); lock (_now) _now.Clear(); long had = GC.GetAllocatedBytesForCurrentThread(); long t = Stopwatch.GetTimestamp(); bool ok = act(); var s = new Shot { Ms = Stopwatch.GetElapsedTime(t).TotalMilliseconds, Made = GC.GetAllocatedBytesForCurrentThread() - had }; Sum(s.Parts);
        for (int i = 0; i < after; i++) { double own = Own(); await Frame(); double ms = Own() - own; s.Worst = Math.Max(s.Worst, ms); s.After += Math.Max(0, ms - _calm); Sum(s.Later); while (_c.Current is { } m) _c.Answer(m, 0); }
        if (ShotRig.Arg("why") != "") GD.Print($"   {name}: {s.Ms:0.0} | {s.Worst:0.0} {s.After:0.0} | {string.Join(", ", s.Later.OrderByDescending(q => q.Value).Take(8).Select(q => $"{q.Key} {q.Value:0.0}"))}"); if (!_all.TryGetValue(name, out var l)) _all[name] = l = new(); l.Add(s); return ok; void Sum(Dictionary<string, double> d) { lock (_now) { foreach (var (w, ms) in _now) d[w] = d.GetValueOrDefault(w) + ms; _now.Clear(); } }
    }

    Vector2 Near() => _at + Curve2.Unit((float)_r.NextDouble() * MathF.Tau) * MathF.Sqrt((float)_r.NextDouble()) * _within;
    /// <summary>A new street from the middle of one that is there.</summary>
    RoadPlan Side(RoadKind kind, float len) { for (int n = 0; n < 4000; n++) { var p = Near(); var e = _c.Net.Nearest(p, 200, out float s, x => x.T.Zonable && x.Length > 60 && !x.AnyBridge); if (e == null) continue; s = e.Length / 2; var o = e.C.Right(s) * (_r.Next(2) * 2 - 1); var plan = _c.Planner.Plan(new() { Curve2.Line(e.C.At(s), e.C.At(s) + o * len) }, RoadType.Of(kind), 0, 0); if (plan.Ok) return plan; } return null; }
    /// <summary>The marks of kerbs and lanes on the roads as they are drawn against the whole sum.</summary>
    void Marks(string when)
    {
        var k = new byte[_g.Roads.Kerbs.Bits.Length]; var a = new byte[_g.Roads.Arrows.Bits.Length]; _c.KerbMarks(k); _c.LaneMarks(a); int off = 0, lanes = 0; foreach (var e in _c.Net.Edges.Values) { if (!_c.Marked.Contains(e.Id) /* those wait for the next round, two seconds at most */ && !k.AsSpan(e.Slot * 32, 32).SequenceEqual(_g.Roads.Kerbs.Bits.AsSpan(e.Slot * 32, 32))) off++; if (!a.AsSpan(e.Slot * 4, 4).SequenceEqual(_g.Roads.Arrows.Bits.AsSpan(e.Slot * 4, 4))) lanes++; } _marks++; if (off + lanes > 0) GD.Print($"PROBLEMS  {when}: parking marks of {off} roads and arrows of {lanes} are not what they should be");
    }
    int _marks;
    static RoadPlan Again(RoadPlanner p, RoadPlan q, float up) => p.Plan(q.Pieces, q.Type, up, up);

    async Task Streets(int k)
    {
        var plan = Side(RoadKind.Street, 90 + 30 * k); if (plan == null) { GD.Print("no room for a street"); return; } var a = plan.Pieces[0].A; var b = plan.Pieces[^1].B; Go(a); for (int i = 0; i < 60; i++) await Calm();
        // The tool as a player holds it: a click where it begins, the pointer moves on, a click where it ends.
        _g.SetTool(null); await Step("take the road tool", () => { _g.SetTool(_g.RoadT); _g.RoadT.Kind = RoadKind.Street; _g.RoadT.Mode = RoadMode.Straight; return true; }, 10); _g.RoadT.Hover(a, false); _g.RoadT.Click(a, true); _g.RoadT.Click(a, false); for (int i = 0; i < 10; i++) await Calm();
        for (int i = 1; i <= 12; i++) { var at = a.Lerp(b, 0.4f + 0.05f * i) + Curve2.Unit(i) * 3; await Step("ghost of a street", () => { _g.RoadT.Hover(at, false); return true; }, 2); }
        _g.SetTool(null); for (int i = 0; i < 20; i++) await Calm(); int steps = 0; plan = Again(_c.Planner, plan, 0); if (!plan.Ok) { GD.Print("the street no longer fits: " + plan.Error); return; }
        List<RoadEdge> made = null; if (await Step("build a street", () => (made = _c.BuildRoad(plan)) is { Count: > 0 })) steps++; if (made == null) return;
        var mid = plan.At(plan.Length * 0.6f, out _); RoadEdge Here() => _c.Net.Nearest(mid, 2, out _); if (Here() is { } e1 && await Step("widen a street", () => _c.UpgradeRoad(e1, RoadType.Of(RoadKind.Road4), false, out _))) steps++;
        if (Here() is { } e2 && await Step("extra on a road", () => _c.SetExtra(e2, RoadOpt.NoParking, true, out _))) steps++;
        if (Here() is { } e3) { await Step("tear down a street", () => { _c.Bulldoze(e3); return true; }); steps++; }
        // An old street of the city as well, with houses along it.
        var old = _c.Net.Nearest(a, 400, out _, x => x.T.Kind is RoadKind.Street or RoadKind.Road && x.Length > 60); if (old != null && await Step("widen an old street", () => _c.UpgradeRoad(old, RoadType.Of(RoadKind.Road4), false, out _))) steps++;
        Marks("after a street"); for (int i = 0; i < steps; i++) { await Step("undo", () => _c.Undo() != null); Marks("after undo"); }
    }

    async Task Freeway(int k)
    {
        // A freeway high over the town, and a ramp down from it to a street.
        RoadPlan plan = null; for (int n = 0; n < 3000 && plan == null; n++) { var p = Near(); var d = Curve2.Unit((float)_r.NextDouble() * MathF.Tau); var q = _c.Planner.Plan(new() { Curve2.Line(p, p + d * 520) }, RoadType.Of(RoadKind.Highway), 14, 14); if (q.Ok && q.Cross.All(c => c.Over)) plan = q; } if (plan == null) { GD.Print("no room for a freeway"); return; }
        var a = plan.Pieces[0].A; var dir = plan.Pieces[0].Dir(0); var right = Curve2.RightOf(dir); Go(plan.At(260, out _)); for (int i = 0; i < 60; i++) await Calm(); int steps = 0;
        _g.SetTool(_g.RoadT); _g.RoadT.Kind = RoadKind.Highway; _g.RoadT.Mode = RoadMode.Straight; _g.RoadT.Elevation = 14; _g.RoadT.Hover(a, false); _g.RoadT.Click(a, true); _g.RoadT.Click(a, false); for (int i = 1; i <= 8; i++) { var at = a + dir * (200 + 40 * i) + right * i; await Step("ghost of a freeway", () => { _g.RoadT.Hover(at, false); return true; }, 2); } _g.RoadT.Elevation = 0; _g.SetTool(null); for (int i = 0; i < 20; i++) await Calm();
        if (await Step("build a freeway", () => _c.BuildRoad(plan) is { Count: > 0 })) steps++; else return;
        RoadPlan ramp = null; float far = 0; for (float off = 24; off <= 80 && ramp == null; off += 8) for (float along = 60; along <= 200 && ramp == null; along += 35) { var from = a + dir * along; var to = from + dir * (190 + off) + right * off; if (PathMaker.Smooth(from, dir, to, dir) is not { } way) continue; var q = _c.Planner.Plan(way, RoadType.Of(RoadKind.Ramp), 14, 8); if (q.Ok) { ramp = q; far = along; } }
        if (ramp == null) GD.Print("no room for a ramp"); else if (await Step("build a ramp", () => { _c.BeginGroup("upgrade"); var made = _c.BuildRoad(ramp); var at = _c.Net.NearestNode(a + dir * far, 12, x => x.Legs.Length > 2); if (at != null && made != null) { foreach (var r in City.RampsAt(at).ToArray()) if (made.Contains(r) && _c.Net.Edges.ContainsKey(r.Id)) _c.SetMergeLane(at, r, MergeLane.Auto); } _c.EndGroup(); return made != null; })) steps++;
        for (int i = 0; i < steps; i++) await Step("undo a freeway", () => _c.Undo() != null);
    }

    async Task Ring(int k)
    {
        for (int n = 0; n < 3000; n++) { var at = _c.Net.NearestNode(Near(), 200, x => x.Legs.Length > 2); if (at == null || _c.TestRoundabout(at.P, 24, out _) != null) continue; Go(at.P); for (int i = 0; i < 60; i++) await Calm(); await Step("ghost of a roundabout", () => { _c.FitRoundabout(at.P, 24, out _); return true; }, 2); if (await Step("build a roundabout", () => _c.BuildRoundabout(at.P, 24))) await Step("undo", () => _c.Undo() != null); return; }
    }
}
