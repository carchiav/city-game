using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>Streetcar lines that close into a loop: does every streetcar go round and round, one way, past every stop, without turning back, getting stuck or vanishing? On a made-up block (--road Road|Avenue|Boulevard), or the loops of a saved city (--city file).</summary>
public partial class Rounds : Node3D
{
    int _bad; void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); } SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    public override async void _Ready() { Life.LookAcross = int.Parse(ShotRig.Arg("across", "1")); Life.EvenOut = ShotRig.Arg("even", "1") == "1"; try { await All(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "ROUNDS GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }
    static Vector2 At(float x, float z) => new(4096 + x, 4096 + z);
    async Task All()
    {
        string file = ShotRig.Arg("city", ""), road = ShotRig.Arg("road", "Road"); float secs = float.Parse(ShotRig.Arg("secs", "70")); Game.TestCity = () =>
        {
            if (file != "") return SaveGame.Load(file); var c = LineTest.Make(1, 14000); var t = RoadType.Of(Enum.Parse<RoadKind>(road)); bool Block(RoadEdge e) { var m = e.C.At(e.Length / 2) - At(0, 0); return m.X > -1510 && m.X < -1010; }
            foreach (int id in c.Net.Edges.Values.Where(Block).Select(e => e.Id).ToList()) if (c.Net.Edges.TryGetValue(id, out var e) && e.T != t && !c.UpgradeRoad(e, t, false, out string why)) GD.Print($"   can't change road {id}: {why}"); foreach (var e in c.Net.Edges.Values.Where(Block).ToList()) if (!c.SetExtra(e, RoadOpt.Tram, true, out string no)) GD.Print("   no rails: " + no);
            foreach (var p in new[] { At(-950, 60), At(-900, -60), At(-820, 60) }) { foreach (var e in c.Net.Edges.Values.ToList()) if (MathF.Abs(e.C.At(e.Length / 2).Y - 4096) < 5 && e.C.At(e.Length / 2).X < 4096 - 700) c.SetExtra(e, RoadOpt.Tram, true, out _); if (!c.Buildings.Values.Any(b => b.Look == Look.TramDepot)) SimTest.Civic(c, Look.TramDepot, p); } c.FinishAll(); for (int i = 0; i < 6; i++) { c.StepDay(); c.TrafficNow(); }
            void Line(string n, params Vector2[] p) { var l = c.NewLine(TransitKind.Streetcar); l.Name = n; l.Loop = ShotRig.Arg("closed", "1") == "1"; foreach (var q in p) if (c.StopAt(TransitKind.Streetcar, q, out string why) is { } s) l.Stops.Add(s); else GD.Print("   no stop: " + why); l.Vehicles = 4; }
            Line("outer, clockwise", At(-1260, -240), At(-1020, 60), At(-1260, 240), At(-1500, -60)); Line("inner, the other way", At(-1380, 60), At(-1260, 120), At(-1140, -60), At(-1260, -120)); c.LineChanged(); for (int i = 0; i < 3; i++) c.TrafficNow(); return c;
        };
        var g = new Game(); AddChild(g); while (g.Life == null || g.Busy) await Frame(); var c = g.City; while (c.Current is { } m) c.Answer(m, 0); g.HoldHour = float.Parse(ShotRig.Arg("hour", "9.5")); c.Paused = false; int speed = int.Parse(ShotRig.Arg("speed", "3")); c.Speed = speed; var loops = c.Lines.Where(l => l.Kind == TransitKind.Streetcar && (l.Ring || file == "")).ToList(); Check("there are loops", loops.Count > 0, string.Join(" ", c.MyLines.Select(l => l.Trouble))); if (loops.Count == 0) return;
        var mid = new Vector2(loops.SelectMany(l => l.Stops).Average(s => s.P.X), loops.SelectMany(l => l.Stops).Average(s => s.P.Y)); g.Rig.Focus = new Vector3(mid.X, 14, mid.Y); g.Rig.Dist = float.Parse(ShotRig.Arg("dist", "520")); g.Rig.Pitch = 1.2f; g.Rig.Jump();
        foreach (var l in loops)
        {
            int back = Enumerable.Range(0, l.Road.Count).Count(i => l.Road[i].e == l.Road[(i + 1) % l.Road.Count].e); int twice = l.Road.GroupBy(r => r).Count(q => q.Count() > 1); bool whole = Enumerable.Range(0, l.Road.Count).All(i => { var (a, d) = l.Road[i]; var (b, f) = l.Road[(i + 1) % l.Road.Count]; return (d == 0 ? a.B : a.A) == (f == 0 ? b.A : b.B); });
            Check($"{l.Name}: one closed ring", back == 0 && twice == 0 && whole && l.Ring && l.Calls.Count == l.Stops.Count, $"{l.Length:0} m, {l.Road.Count} roads, {l.Calls.Count} calls at {l.Stops.Count} stops, {back} turns back, {twice} roads twice, whole {whole}, {l.Vehicles} streetcars, {l.Trip:0} s a round by the timetable");
        }
        var leg = new Dictionary<Car, (float o, double t, HashSet<int> calls)>(); var told = new HashSet<Car>(); var rounds = new List<(string l, double t, int calls, int want)>(); double clock = 0, wait = 0; int turns = 0, lost = 0, jumps = 0; var gone = new HashSet<Car>(); string who = ""; var seen = new HashSet<Car>(); var odo = new Dictionary<Car, (float o, Vector3 p)>();
        var stood = new Dictionary<string, double>(); for (double t = 0; t < secs; t += GetProcessDeltaTime())
        {
            await Frame(); while (c.Current is { } m) c.Answer(m, 0); if (c.Paused) c.Paused = false; clock += Math.Min(0.1, GetProcessDeltaTime()) * Life.Pace[speed - 1]; foreach (var v in g.Life.Cars) if (v.Line != null && v.Line.Kind == TransitKind.Streetcar && loops.Any(l => l.Mine == v.Line.Mine))
            {
                if (v.V < 0.1f) { string w = g.Life.WhyStands(v).Split((char)40)[0]; w = $"{v.Line.Name}, road {v.Edge}: {w[..Math.Min(70, w.Length)]}"; stood[w] = (stood.TryGetValue(w, out var s0) ? s0 : 0) + Math.Min(0.1, GetProcessDeltaTime()) * Life.Pace[speed - 1]; } if (v.Loop != null) turns++; if (v.Wait > wait) { wait = v.Wait; who = $"{v.Line.Name} on road {v.Edge}/{v.Way} at {v.S:0} m, {v.Pos.X:0} {v.Pos.Z:0}, crossing {v.Crossing}, {g.Life.WhyStands(v)}"; }
                if (odo.TryGetValue(v, out var o) && v.Pos.DistanceTo(o.p) > (v.Odo - o.o) + 1.2f && ++jumps < 5) GD.Print($"   {clock:0} s: {v.Line.Name}/{v.Unit} jumps {v.Pos.DistanceTo(o.p):0.0} m while driving {v.Odo - o.o:0.0} m, from {o.p.X:0} {o.p.Z:0} to {v.Pos.X:0} {v.Pos.Z:0}, road {v.Edge}/{v.Way} at {v.S:0}, crossing {v.Crossing} {v.U:0.0}/{v.L:0.0}"); odo[v] = (v.Odo, v.Pos); if (!seen.Contains(v)) { seen.Add(v); leg[v] = (v.Odo, clock, new()); continue; }
                var (i, from, calls) = leg[v]; if (v.Call != 0) calls.Add(v.Call); if (v.Odo - i > v.Line.Length + 20) { rounds.Add((v.Line.Name, clock - from, calls.Count, v.Line.Stops.Count)); i = v.Odo; from = clock; calls = new(); } leg[v] = (i, from, calls); if (v.Wait > 45 && told.Add(v)) GD.Print($"   {clock:0} s: {v.Line.Name}/{v.Unit} stands on road {v.Edge}/{v.Way} at {v.Pos.X:0} {v.Pos.Z:0}: {g.Life.WhyStands(v)}");
            }
            foreach (var v in seen) if (!gone.Contains(v) && !g.Life.Cars.Contains(v)) { gone.Add(v); lost++; if (lost < 5) GD.Print($"   {clock:0} s: {v.Line?.Name}/{v.Unit} vanished on road {v.Edge}/{v.Way} at {v.S:0} m, waited {v.Wait:0}, line still runs {c.Lines.Contains(v.Line)}"); }
        }
        foreach (var l in loops) GD.Print($"   {l.Name}: driven {string.Join(", ", leg.Keys.Where(v => v.Line.Name == l.Name).Select(v => $"{v.Odo:0} m"))} of {l.Length:0} m a round"); if (ShotRig.Arg("why", "") != "") foreach (var (w, z) in stood.OrderByDescending(x => x.Value).Take(16)) GD.Print($"   stood {z:0} s: {w}");
        foreach (var l in loops) { var r = rounds.Where(x => x.l == l.Name).ToList(); Check($"{l.Name}: they go round", r.Count > 0 || clock < l.Trip * 2.2, $"{r.Count} rounds in {clock:0} s, {(r.Count > 0 ? r.Average(x => x.t) : 0):0} s each against {l.Trip:0}"); if (r.Count > 0) Check($"{l.Name}: they call at every stop", r.All(x => x.calls >= x.want), $"{r.Average(x => x.calls):0.0} of {l.Stops.Count}"); }
        Check("nobody turns back", turns == 0, $"{turns}"); Check("nobody vanishes", lost == 0, $"{lost} of {seen.Count}"); Check("nobody jumps", jumps == 0, $"{jumps}"); Check("nobody stands for ever", wait < 150, $"{wait:0} s: {who}");
    }
}