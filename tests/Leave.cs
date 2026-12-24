using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>Opens a saved city (--city file) at a crossing of two streets (--a, --b names) and tells how every car leaves the picture: parked, faded away, or simply gone. Also counts trucks, neighborhoods and how far people park from where they are going.</summary>
public partial class Leave : Node3D
{
    sealed class Last { public Vector3 P; public float S, L, End, V, Fade; public int I, N, Lane, Want, Park, Edge, Way; public bool Cross; public VehicleKind K; public string Why; public int To; }
    Game _g; City _c; int _bad; SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    static Vector2 F(Vector3 v) => new(v.X, v.Z);
    public override async void _Ready() { try { await All(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "NOBODY VANISHES" : $"{_bad} PROBLEMS"); GetTree().Quit(); }
    async Task All()
    {
        string file = ShotRig.Arg("city"), an = ShotRig.Arg("a", "Grand Avenue"), bn = ShotRig.Arg("b", "Forest Boulevard"); Game.TestCity = () => SaveGame.Load(file); _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); _c = _g.City; while (_c.Current is { } m) _c.Answer(m, 0); _c.Paused = false; _g.Hud.Visible = false; if (ShotRig.Arg("hour") is { Length: > 0 } hr) _g.HoldHour = float.Parse(hr);
        for (int i = 0; i < int.Parse(ShotRig.Arg("days", "0")); i++) { _c.StepDay(); _c.TrafficNow(); }
        GD.Print($"{_c.Name}: {_c.Population:N0} people, {_c.Net.Edges.Count} roads, hour {_c.Hour:0.0}; {_c.Hoods.Count} neighborhoods, wish {_c.HoodWish:0}"); foreach (var h in _c.Hoods) GD.Print($"   {h.Name}: {h.People} people, {h.Jobs} jobs, {h.Edges.Count} roads, {h.Span:0} m across");
        var es = _c.Net.Edges.Values; float cars = es.Sum(e => e.Cars.Sum() * e.Length), trucks = es.Sum(e => e.Trucks.Sum() * e.Length); GD.Print($"   equations: trucks are {trucks / Math.Max(1, cars + trucks) * 100:0.0}% of the traffic; {_c.Traffic.Trips.Where(t => t.Mode == Mode.Truck).Sum(t => t.Weight):0} truck and {_c.Traffic.Trips.Where(t => t.Mode == Mode.Car).Sum(t => t.Weight):0} car trips a day; jobs by kind {string.Join(" ", Enum.GetValues<Dev>().Select(d => (d, n: _c.Buildings.Values.Where(b => b.Dev == d && !b.IsHome).Sum(b => b.Count))).Where(x => x.n > 0).Select(x => $"{x.d} {x.n:0}"))}");
        foreach (var e in es.Where(e => e.Name == an || e.Name == bn)) GD.Print($"   {e.Name} {e.Id}: {e.T.Kind} {e.Length:0} m, lanes {e.T.Lanes(0)}/{e.T.Lanes(1)}, extras {e.Opt}, nodes {e.A.Id}-{e.B.Id}, trucks {e.Trucks.Sum():0} of {e.TotalCars:0}, pockets {Lanes.Pocket(e, 0)} {Lanes.Pocket(e, 1)}");
        var n = _c.Net.Nodes.Values.FirstOrDefault(q => q.Legs.Any(l => l.E.Name == an) && q.Legs.Any(l => l.E.Name == bn)); if (n == null) { Check("found the crossing", false); return; } GD.Print($"   node {n.Id} at {n.P}, {n.Shape}, {n.Control}: {string.Join("; ", n.Legs.Select(l => $"{l.E.Name} {l.E.Id} {l.E.T.Kind} {l.E.T.Lanes(0)}+{l.E.T.Lanes(1)} {l.E.Opt} {l.E.Length:0} m"))}");
        var at = new Vector3(n.P.X, _c.Hf.Sample(n.P.X, n.P.Y), n.P.Y); _g.Rig.Focus = at; _g.Rig.Dist = 160; _g.Rig.Pitch = 0.9f; _g.Rig.Yaw = 0.3f; _g.Rig.Jump(); int speed = int.Parse(ShotRig.Arg("speed", "2")); _c.Speed = speed; double secs = double.Parse(ShotRig.Arg("secs", "35")); for (int i = 0; i < 60; i++) await Frame();
        var was = new Dictionary<Car, Last>(); var goal = new Dictionary<Car, int>(); var how = new Dictionary<string, int>(); var told = new Dictionary<string, int>(); var far = new List<float>(); long sum = 0, big = 0; int all = 0, bad = 0; var kinds = new Dictionary<VehicleKind, int>();
        for (double t = 0; t < secs; t += GetProcessDeltaTime())
        {
            await Frame(); while (_c.Current is { } m) _c.Answer(m, 0); if (_c.Paused) _c.Paused = false; var now = _g.Life.Cars.ToHashSet();
            foreach (var v in now) { if (v.Line != null) continue; if (!was.ContainsKey(v)) { all++; goal[v] = v.T.To; kinds[v.Kind] = kinds.GetValueOrDefault(v.Kind) + 1; } sum++; if (v.Kind is VehicleKind.SemiTruck or VehicleKind.BoxTruck) big++; was[v] = new Last { P = v.Pos, S = v.S, L = _c.Net.Edges.GetValueOrDefault(v.Edge)?.Length ?? 0, End = v.End, V = v.V, Fade = v.Fade, I = v.I, N = v.T.Edges.Length, Lane = v.Lane, Want = v.Want, Park = v.Parking, Edge = v.Edge, Way = v.Way, Cross = v.Crossing, K = v.Kind, Why = v.FadeWhy, To = v.T.To }; }
            foreach (var (v, q) in was.ToArray()) if (!now.Contains(v))
            {
                was.Remove(v); if (q.P.DistanceTo(at) > 330) continue; string k = q.Fade > 0 ? "faded: " + q.Why : q.Park == 2 ? "parked" : $"gone: {(q.Cross ? "in a junction" : q.I == q.N - 1 ? "at the end of its trip" : "on the way")}, end {(q.End > 0 ? "known" : "none")}"; how[k] = how.GetValueOrDefault(k) + 1; if (q.Park == 2 && goal.TryGetValue(v, out int to) && _c.Buildings.TryGetValue(to, out var b)) far.Add(F(q.P).DistanceTo(b.Center)); if (q.Park == 2) continue; bad++;
                if ((told[k] = told.GetValueOrDefault(k) + 1) <= 6) { var e = _c.Net.Edges.GetValueOrDefault(q.Edge); GD.Print($"   {k}: {q.K} at {q.P.DistanceTo(at):0} m from the crossing, on {e?.Name} {q.Edge}/{q.Way} s {q.S:0} of {q.L:0}, end {q.End:0}, road {q.I + 1} of {q.N}, lane {q.Lane} wants {q.Want}, v {q.V:0.0}, parking {q.Park}, to {q.To} on {_c.Buildings.GetValueOrDefault(q.To)?.Edge?.Id}"); }
            }
        }
        foreach (var (k, x) in how.OrderByDescending(x => x.Value)) GD.Print($"   {x,4}  {k}"); far.Sort(); if (far.Count > 0) GD.Print($"   parked {far.Count}: half within {far[far.Count / 2]:0} m, nine of ten within {far[far.Count * 9 / 10]:0} m, furthest {far[^1]:0} m from where they were going"); GD.Print($"   {all} cars, big trucks {big * 100.0 / Math.Max(1, sum):0}% of what is seen; {string.Join(" ", kinds.OrderByDescending(x => x.Value).Select(x => $"{x.Key} {x.Value}"))}");
        Check("nearly nobody disappears", bad <= all * 0.01, $"{bad} of {all}");
    }
}