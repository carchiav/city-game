using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>
/// The busiest onramps of a saved city, watched one after the other: who touches somebody, who stands long and what holds them, how many get in, how hard anybody brakes.
/// --city file, --hour 17, --spots 5, --first 0, --secs 10 for each of them, --speed 1.
/// </summary>
public partial class Onramps : Node3D
{
    Game _g; City _c; int _bad; SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); static float Num(string a, string or) => float.Parse(ShotRig.Arg(a, or), System.Globalization.CultureInfo.InvariantCulture);
    public override async void _Ready() { try { await All(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "ONRAMPS GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }
    async Task All()
    {
        string file = ShotRig.Arg("city"); Game.TestCity = () => SaveGame.Load(file); _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); _c = _g.City; while (_c.Current is { } m) _c.Answer(m, 0); _c.Paused = false; _c.Speed = (int)Num("speed", "1"); _g.HoldHour = Num("hour", "17"); for (int i = 0; i < 3000 && !_c.Counted; i++) await Frame();
        var spots = new List<(RoadNode n, RoadEdge ramp, float load)>(); foreach (var n in _c.Net.Nodes.Values) { if (!n.Legs.Any(l => l.CanLeave && l.E.T.TakesMergeLane) || !n.Legs.Any(l => l.CanArrive && l.E.T.TakesMergeLane)) continue; foreach (var l in n.Legs) if (l.E.T.Kind == RoadKind.Ramp && l.CanArrive) spots.Add((n, l.E, Junctions.Flow(l.E, l.Way, _c.Hour))); }
        spots = spots.OrderByDescending(s => s.load).ToList(); GD.Print($"{spots.Count} onramps"); int touches = 0, looks = 0, stuck = 0, hard = 0, got = 0; float secs = Num("secs", "10"), pace = Life.Pace[_c.Speed - 1];
        foreach (var (n, ramp, load) in spots.Skip((int)Num("first", "0")).Take((int)Num("spots", "5")))
        {
            _g.Rig.Focus = new Vector3(n.P.X, _c.Hf.Sample(n.P.X, n.P.Y), n.P.Y); _g.Rig.Dist = 220; _g.Rig.Pitch = 1.1f; _g.Rig.Jump(); for (float w = 0; w < 1.5f; w += (float)GetProcessDeltaTime()) await Frame();
            float t = 0; int here0 = 0, in0 = got, touch0 = touches; var stood = new Dictionary<Car, float>(); var most = new Dictionary<Car, (float s, string why)>(); var was = new Dictionary<Car, (int edge, float v, int lane)>(); var pairs = new HashSet<(Car, Car)>(); var brakes = new Dictionary<Car, string>();
            while (t < secs)
            {
                await Frame(); while (_c.Current is { } m) _c.Answer(m, 0); if (_c.Paused) _c.Paused = false; float dt = (float)Math.Min(0.1, GetProcessDeltaTime()); t += dt; looks++;
                var here = _g.Life.Cars.Where(v => !v.Gone && !v.Off && _c.Net.Edges.TryGetValue(v.Edge, out var e) && (e.T.Fast || e.T.IsRamp) && new Vector2(v.Pos.X, v.Pos.Z).DistanceTo(n.P) < 230).ToList(); here0 = Math.Max(here0, here.Count);
                foreach (var v in here)
                {
                    if (was.TryGetValue(v, out var q)) { if (q.edge == ramp.Id && v.Edge != ramp.Id) got++; float a = (v.V - q.v) / Math.Max(0.001f, dt * pace); if (a < -7 && v.V > 0.5f && !brakes.ContainsKey(v)) { hard++; brakes[v] = $"{v.Kind} on {v.Edge} lane {v.Lane}>{v.Want} from {q.v:0.0} m/s"; } } was[v] = (v.Edge, v.V, v.Lane);
                    if (v.V > 0.3f) { stood.Remove(v); continue; } float r = stood[v] = stood.GetValueOrDefault(v) + dt * pace; if (r > most.GetValueOrDefault(v).s) most[v] = (r, r > 20 && v.Want != v.Lane ? $"{v.Kind} on {v.Edge}/{v.Way} s {v.S:0} of {_c.Net.Edges[v.Edge].Length:0} lane {v.Lane}>{v.Want}: {_g.Life.WhyStands(v)}" : "");
                }
                foreach (var a in here) foreach (var b in here) if (a != b && a.P.Seed < b.P.Seed && a.Pos.DistanceTo(b.Pos) < (a.Len + b.Len) / 2 && Over(a, b)) { touches++; if (pairs.Add((a, b))) { string At(Car v) => $"{v.Kind} {(v.Crossing ? $"in node {v.Node?.Id} at {v.U:0} of {v.L:0}" : $"on {v.Edge} at {v.S:0} of {_c.Net.Edges[v.Edge].Length:0}")} lane {v.Lane}>{v.Want}{(v.Between ? " between" : "")} {v.V:0.0} m/s{(v.Fade > 0 ? " fading" : "")}"; GD.Print($"      touch: {At(a)}  AND  {At(b)}"); } }
            }
            var longest = most.Where(q => q.Value.why != "").OrderByDescending(q => q.Value.s).ToList(); int st = longest.Count(q => q.Value.s > 45); stuck += st; GD.Print($"   ramp {ramp.Id} at ({n.P.X:0},{n.P.Y:0}), {load:0} cars an hour: {here0} cars, {(got - in0) * 3600 / (secs * pace):0} an hour got in, {pairs.Count} pairs touch, {brakes.Count} brake very hard, {st} stand over 45 s for another lane"); foreach (var q in longest.Take(2)) GD.Print($"      stood {q.Value.s:0} s: {q.Value.why}"); foreach (var b in brakes.Values.Take(2)) GD.Print($"      braked: {b}");
        }
        void Check(string what, bool ok, string how) { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {what}   {how}"); } Check("cars at onramps do not run into each other", (float)touches / Math.Max(1, looks) < 0.05f, $"{(float)touches / Math.Max(1, looks):0.00} pairs at any moment"); Check("nobody waits long for another lane", stuck == 0, $"{stuck} over 45 s"); GD.Print($"   {hard} braked very hard, {got} got in");
    }
    static bool Over(Car a, Car b)
    {
        if (MathF.Abs(a.Pos.Y - b.Pos.Y) > 2) return false; Vector2[] Box(Car v) { var f = new Vector2(v.Dir.X, v.Dir.Z).Normalized(); var r = new Vector2(-f.Y, f.X); float l = v.Len / 2 - 0.25f, w = VehicleRenderer.Info(v.Kind).Width / 2 - 0.15f; var p = new Vector2(v.Pos.X, v.Pos.Z); return new[] { p + f * l + r * w, p + f * l - r * w, p - f * l - r * w, p - f * l + r * w }; }
        return Poly.Penetration(Box(a), Box(b)) > 0;
    }
}