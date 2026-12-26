using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>
/// Ramps and freeways around an address: cars on screen, cars and queue of the equations and the color on the map, for the same direction at the same moment.
/// --city file --name Alder --street Lower_Birch (or --x --z), --hours 8,17, --secs 40, --reach 700, --only ramps
/// </summary>
public partial class RampMap : Node3D
{
    Game _g; City _c; static float Num(string a, string or) => float.Parse(ShotRig.Arg(a, or), System.Globalization.CultureInfo.InvariantCulture); SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    public override async void _Ready() { try { await All(); } catch (Exception e) { GD.Print("BAD  stopped: " + e); } GD.Print("RAMP MAP DONE"); GetTree().Quit(); }
    static string Color(float v) => v < 0.56f ? "green" : v < 0.85f ? "yellow" : v < 1.11f ? "red" : "DARK RED";
    async Task All()
    {
        string file = ShotRig.Arg("city"); Game.TestCity = () => SaveGame.Load(file); _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); if (ShotRig.Arg("preset", "3") is { Length: > 0 } ps) Gfx.Set((GfxPreset)int.Parse(ps)); _c = _g.City; while (_c.Current is { } m) _c.Answer(m, 0);
        _c.Paused = false; _c.Speed = 1; for (int i = 0; i < 3000 && !_c.Counted; i++) await Frame(); GD.Print($"{_c.Name}, saved at {_c.Hour:0.0} h"); string name = ShotRig.Arg("name", "Alder").Replace('_', ' '), street = ShotRig.Arg("street", "Lower Birch").Replace('_', ' '); Vector2 at;
        if (ShotRig.Arg("x") != "") at = new(Num("x", "0"), Num("z", "0")); else { var b = _c.Buildings.Values.FirstOrDefault(b => b.Name?.Contains(name) == true && b.Edge?.Name?.Contains(street) == true); if (b == null) { GD.Print($"BAD  no {name} on {street}"); return; } at = b.Center; GD.Print($"{b.Name}, {People.HouseNumber(b)} {b.Edge.Name} at ({at.X:0},{at.Y:0})"); }
        float reach = Num("reach", "700"); var near = _c.Net.Edges.Values.Where(e => e.T.Fast && (ShotRig.Arg("only") != "ramps" || e.T.IsRamp)).Where(e => { e.C.Closest(at, out float d); return d < reach; }).ToList(); var all = new Dictionary<(int, int), (RoadEdge e, List<(float hour, int cars, int stand, float eq, float queue, float look)> l)>();
        Life.OldExitWay = ShotRig.Arg("old", "") == "1"; foreach (string hs in ShotRig.Arg("hours", "8,17").Split(','))
        {
            if (hs != "saved") { _c.SetHour(float.Parse(hs, System.Globalization.CultureInfo.InvariantCulture)); _c.WarmUp(); } _g.Rig.Focus = new Vector3(at.X, _c.Hf.Sample(at.X, at.Y), at.Y); _g.Rig.Dist = 500; _g.Rig.Pitch = 0.9f; _g.Rig.Jump(); float secs = Num("secs", "40"); double t0 = _c.Clock; var stood = new Dictionary<(int, int), float>(); var been = new Dictionary<(int, int), float>(); int looks = 0; ulong a = Time.GetTicksMsec(); float next = secs * 0.5f;
            while (Time.GetTicksMsec() - a < secs * 1000)
            {
                await Frame(); while (_c.Current is { } m) _c.Answer(m, 0); if ((Time.GetTicksMsec() - a) / 1000f < next) continue; next += 1; looks++;
                foreach (var v in _g.Life.Cars) { if (v.Gone || v.Off) continue; var k = (v.Edge, (int)v.Way); been[k] = been.GetValueOrDefault(k) + 1; if (v.V < 1) stood[k] = stood.GetValueOrDefault(k) + 1; }
            }
            GD.Print($"-- {hs} h (now {_c.Hour:0.00}), {_g.Life.Cars.Count} cars, averages over the last {looks} s");
            foreach (var e in near.OrderByDescending(e => stood.GetValueOrDefault((e.Id, 0)) + stood.GetValueOrDefault((e.Id, 1))).ThenBy(e => { e.C.Closest(at, out float d); return d; }).Take((int)Num("top", "14"))) for (int w = 0; w < (e.T.OneWay ? 1 : 2); w++)
            {
                var (mv, q, li) = Life.OnRoad(e, w, _c.Hour); float busy = Math.Max(e.Fill[w], Junctions.Flow(e, w, _c.Hour) / (Junctions.Sat * Math.Max(1, e.CarLanes(w)))), look = City.Looks(e, busy), side = e.Now.Side[w] * Junctions.Real * Junctions.Room, len = Math.Max(0, e.Queue[w] - e.Now.Side[w]) * Junctions.Real * Junctions.Room / Math.Max(1, e.T.Lanes(w)); var end = w == 0 ? e.B : e.A;
                GD.Print($"   {e.T.Kind} {e.Id}/{w} {e.Length:0} m from ({e.A.P.X:0},{e.A.P.Y:0}): {been.GetValueOrDefault((e.Id, w)) / looks:0.0} cars on screen, {stood.GetValueOrDefault((e.Id, w)) / looks:0.0} stand; equations {mv:0.0} drive, {q:0.0} queue, {li:0.0} at the light; map {Color(look)} ({look:0.00}), queue drawn {(len < 26 ? 0 : Math.Min(len, e.Length)):0} m, exit lane {(side < 26 ? 0 : Math.Min(side, e.Length)):0} m; wants {e.Now.Meant[w]:0}, in {e.Now.Inflow[w]:0}, out {e.Now.Out[w]:0} of {e.Now.Can[w]:0}/h, side {e.Now.Side[w]:0.0}; ends at {end.Id} ({end.P.X:0},{end.P.Y:0}) {end.Shape} {end.Control}, {end.Legs.Length} arms{(end.Control == NodeControl.Signals && Array.FindIndex(end.Legs, l => l.E == e && l.Way == w) is >= 0 and var g ? $", green {SignalPhase.GreenFor(end, g):0} s" : "")}");
            }
        }
    }
}