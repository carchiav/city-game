using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>Watches streetcars turn back in a saved city (--city file): on a loop, around a roundabout, or over points. Every section has to follow the rails, no car may be touched, and nobody waits for ever. With a window it takes pictures of each turn (--out folder).</summary>
public partial class Loops : Node3D
{
    int _bad; string _dir; Game _g; City _c; SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    async Task Shot(string n) { if (DisplayServer.GetName() == "headless") return; await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(_dir, n + ".png")); }
    void Look(Vector3 p, float dist, float pitch, float yaw) { _g.Rig.Focus = p; _g.Rig.Dist = dist; _g.Rig.Pitch = pitch; _g.Rig.Yaw = yaw; _g.Rig.Jump(); }
    public override async void _Ready() { Life.LookAcross = int.Parse(ShotRig.Arg("across", "1")); Life.EvenOut = ShotRig.Arg("even", "1") == "1"; try { await All(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "LOOPS GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }

    async Task All()
    {
        _dir = ProjectSettings.GlobalizePath(ShotRig.Arg("out", "user://loops")); System.IO.Directory.CreateDirectory(_dir); bool win = DisplayServer.GetName() != "headless"; if (win) { DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.NoFocus, true); DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1600, 900)); }
        string file = ShotRig.Arg("city", ""), kind = ShotRig.Arg("road", ""); float secs = float.Parse(ShotRig.Arg("secs", "40")); int speed = int.Parse(ShotRig.Arg("speed", win ? "1" : "3")); string only = ShotRig.Arg("only"); Game.TestCity = () =>
        {
            City c; if (file != "") c = SaveGame.Load(file); else
            {
                // One straight road with a street at each end, buildings, a depot and a line of three stops that only goes up and down.
                c = LineTest.Make(1, 14000); foreach (float x in new[] { -700f, -420f }) SimTest.Road(c, RoadKind.Street, new Vector2(4096 + x, 4096 - 120), new Vector2(4096 + x, 4096 + 120)); var t = RoadType.Of(Enum.Parse<RoadKind>(kind == "" ? "Boulevard" : kind)); foreach (var e in c.Net.Edges.Values.Where(e => MathF.Abs(e.C.At(e.Length / 2).Y - 4096) < 5 && e.C.At(e.Length / 2).X < 4096 + 1490).ToList()) if (e.T != t && !c.UpgradeRoad(e, t, false, out string why)) GD.Print($"   can't change road {e.Id}: {why}");
                foreach (var e in c.Net.Edges.Values.ToList()) { var m = e.C.At(e.Length / 2); if (MathF.Abs(m.Y - 4096) < 5 && m.X > 4096 - 1500 && m.X < 4096 - 420 && !c.SetExtra(e, RoadOpt.Tram, true, out string no)) GD.Print($"   no rails: {no}"); } SimTest.Civic(c, CityGame.Look.TramDepot, new Vector2(4096 - 850, 4096 + 60)); c.FinishAll(); for (int i = 0; i < 6; i++) { c.StepDay(); c.TrafficNow(); }
                var l = c.NewLine(TransitKind.Streetcar); foreach (float x in new[] { -1200f, -900f, -560f }) if (c.StopAt(TransitKind.Streetcar, new Vector2(4096 + x, 4096), out string w) is { } s) l.Stops.Add(s); else GD.Print("   no stop: " + w); l.Vehicles = 5; c.LineChanged(); for (int i = 0; i < 3; i++) c.TrafficNow();
            }
            return c;
        };
        _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); _c = _g.City; while (_c.Current is { } m) _c.Answer(m, 0); _g.HoldHour = 9.5f; _c.Paused = false; foreach (var l in _c.MyLines) if (l.Kind == TransitKind.Streetcar) l.Vehicles = 9; _c.LineChanged();
        var ends = new List<(string name, Vector3 p, Vector2 dir, RoadEdge e, byte way)>(); foreach (var l in _c.Lines.Where(l => l.Kind == TransitKind.Streetcar))
        {
            GD.Print($"  {l.Name}: {l.Stops.Count} stops, {l.Vehicles} vehicles, {l.Length:0} m around, {l.Road.Count} roads{(l.Mine?.Trouble is { } bad ? ", " + bad : "")}"); if (l.Road.Any(r => Junctions.Ring(r.e))) { var r = l.Road.First(x => Junctions.Ring(x.e)).e; ends.Add(("circle", r.Pos(r.Length / 2), r.C.Dir(0), r, 9)); GD.Print("   goes around a roundabout"); }
            for (int i = 0; i < l.Road.Count; i++) { var (e, d) = l.Road[i]; if (l.Road[(i + 1) % l.Road.Count].e != e) continue; var t = _c.TurnFor(e, d); GD.Print($"   turns back on road {e.Id}/{d}, {e.T.Name}, {e.Length:0} m long: {(t.Round ? "loop" : "points")}, {t.L:0} m around, from {t.S0:0} to {t.S1:0}"); ends.Add(($"{(t.Round ? "loop" : "points")} {e.Id}", t.Spot(t.L / 2), e.C.Dir(e.Length / 2), e, d)); }
        }
        Check("there are turns", ends.Count > 0); if (ends.Count == 0) return; float gap = 0, jump = 0, hit = 0, off = 0; string where = "", touch = ""; int done = 0, rough = 0, steps = 0; double longest = 0; var past = new Dictionary<Car, (Vector3[] p, float odo, int leg)>(); var since = new Dictionary<Car, double>(); double clock = 0;
        foreach (var (name, p, dir, e, way) in ends)
        {
            if (only != "" && !name.Contains(only)) continue; Look(p, 95, 1.15f, MathF.Atan2(-dir.X, -dir.Y) + 0.5f); past.Clear(); int shots = 0, before = done; _c.Speed = speed; for (int i = 0; i < 20; i++) await Frame(); await Shot(name + " 0");
            for (double t = 0; t < secs; t += GetProcessDeltaTime())
            {
                await Frame(); while (_c.Current is { } m) _c.Answer(m, 0); if (_c.Paused) _c.Paused = false; clock += Math.Min(0.1, GetProcessDeltaTime()) * Life.Pace[speed - 1]; foreach (var (v, q) in _g.Life.Trams())
                {
                    if (q[1].Pos.DistanceTo(p) > 170) { past.Remove(v); since.Remove(v); continue; } bool turning = v.Loop != null; if (turning && !since.ContainsKey(v)) since[v] = clock; if (!turning && since.Remove(v, out double from)) { done++; longest = Math.Max(longest, clock - from); }
                    for (int i = 0; i < 2; i++) { var a = q[i].Pos - q[i].Dir * RailSizes.Length[(int)q[i].Kind] / 2; var b = q[i + 1].Pos + q[i + 1].Dir * RailSizes.Length[(int)q[i + 1].Kind] / 2; gap = Math.Max(gap, a.DistanceTo(b)); }
                    // Joints lie on the drawn rails while it goes around.
                    if (turning) foreach (var s in q) foreach (int sd in new[] { -1, 1 }) { var j = s.Pos + s.Dir * sd * RailSizes.Length[(int)s.Kind] / 2; float best = 1e9f, at = 0; for (float u = 0; u <= v.Loop.L; u += 0.4f) { float far = v.Loop.Spot(u).DistanceTo(j); if (far < best) { best = far; at = u; } } if (at > 1 && at < v.Loop.L - 1) off = Math.Max(off, best); }
                    if (past.TryGetValue(v, out var h) && !(h.leg != v.I && v.T.Edges[h.leg] == v.T.Edges[v.I])) for (int i = 0; i < 3; i++) { float d = q[i].Pos.DistanceTo(h.p[i]), roll = v.Odo - h.odo, x = MathF.Abs(d - roll); steps++; if (x > 0.04f + roll * 0.2f) { rough++; if (x > jump) { jump = x; where = $"section {i + 1} moved {d:0.00} m, wheels {roll:0.00}, turning {turning}, {v.U:0} of {v.L:0}, crossing {v.Crossing}"; } } }
                    past[v] = (q.Select(x => x.Pos).ToArray(), v.Odo, v.I);
                    foreach (var o in _g.Life.Cars) { if (o == v || o.Line is { Kind: TransitKind.Streetcar } || o.Fade > 0 || o.Pos.DistanceTo(q[1].Pos) > 40) continue; var g = VehicleRenderer.Info(o.Kind); foreach (var s in q) { float deep = Deep(s.Pos, s.Dir, RailSizes.Length[(int)s.Kind] / 2, 1.2f, o.Pos, o.Dir, g.Length / 2, g.Width / 2); if (deep > 0.3f && deep > hit) GD.Print($"   touch {clock:0.0} s: node {o.Node?.Id} legs {string.Join(",", o.Node?.Legs.Select(l => l.E.Id) ?? new int[0])} control {o.Node?.Control} car leg {o.From} to {o.To} u {o.U:0.0}/{o.L:0.0} at {o.Pos.X - 4096:0.0} {o.Pos.Z - 4096:0.0} light {(o.Node == null ? -1 : SignalPhase.State(o.Node, Math.Max(0, o.From)))}; tram unit {v.Unit} {v.Edge}/{v.Way} node {v.Node?.Id} hold {v.Hold:0.0} wait {v.Wait:0} why {_g.Life.WhyStands(v)} next {string.Join(",", v.T.Edges.Skip(v.I).Take(3))} sections {string.Join(" ", q.Select(z => $"{z.Pos.X - 4096:0.0},{z.Pos.Z - 4096:0.0}"))} leg {v.I} of {v.T.Edges.Length}, line now {v.Line.Road.Count} roads"); if (deep > hit) { hit = deep; touch = $"a {o.Kind} {deep:0.0} m into section, {(turning ? "turning" : "not turning")}, car crossing {o.Crossing}, parking {o.Parking}, speed {o.V:0.0}, tram speed {v.V:0.0}; car on {o.Edge}/{o.Way} s {o.S:0.0} of {_c.Net.Edges.GetValueOrDefault(o.Edge)?.Length:0} lane {o.Lane} to {o.Want} lat {o.Lat:0.0} loop {o.Loop != null} off {o.Off} leg {o.I} of {o.T.Edges.Length} waited {o.Wait:0} drove {o.Odo:0} m; tram {v.Edge}/{v.Way} s {v.S:0.0} u {v.U:0.0}/{v.L:0.0} lat {v.Lat:0.0} crossing {v.Crossing}, {clock:0} s"; if (deep > 0.3f && win && shots < 6) { shots++; await Shot($"{name} hit {shots}"); } } } }
                    if (win && turning && v.V > 0.5f && shots < 4 && v.U > v.L * (0.3f + shots * 0.18f)) { shots++; await Shot($"{name} {shots}"); }
                    if (win && way == 9 && v.Edge == e.Id && shots < 2) { shots++; await Shot($"{name} {shots}"); }
                }
            }
            if (way != 9) Check($"somebody turned: {name}", done > before, $"{done - before} times"); Look(p, 60, 1.5f, 0); for (int i = 0; i < 12; i++) await Frame(); await Shot(name + " from above");
        }
        Check("sections meet end to end", gap < 0.15f, $"{gap:0.00} m apart at most"); Check("sections move as the wheels roll", rough <= steps * 0.002 && jump < 0.4f, $"{rough} of {steps} rough, {jump:0.00} m at worst: {where}"); Check("joints stay on the drawn rails", off < 0.35f, $"{off:0.00} m"); Check("no car is touched", hit < 0.3f, touch); GD.Print($"     {done} turns, the longest took {longest:0} s, {_g.Life.Forced} began although somebody was in the way");
    }
    /// <summary>How deep two boxes on the ground lie in each other.</summary>
    static float Deep(Vector3 p, Vector3 f, float l, float w, Vector3 q, Vector3 g, float m, float h)
    {
        var d = new Vector2(q.X - p.X, q.Z - p.Z); var a = new Vector2(f.X, f.Z).Normalized(); var b = new Vector2(g.X, g.Z).Normalized(); float best = 1e9f; foreach (var x in new[] { a, new Vector2(-a.Y, a.X), b, new Vector2(-b.Y, b.X) }) { float r = l * MathF.Abs(a.Dot(x)) + w * MathF.Abs(a.Cross(x)) + m * MathF.Abs(b.Dot(x)) + h * MathF.Abs(b.Cross(x)); best = Math.Min(best, r - MathF.Abs(d.Dot(x))); } return best;
    }
}
