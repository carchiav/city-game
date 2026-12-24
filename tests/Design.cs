using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>
/// Does the design of a junction count while nobody looks? One busy crossing (--city file, --spot n) is built five ways with the camera three kilometres away and the clock running
/// by itself: stop signs, lights, lights with turn lanes, lanes joined by hand badly, a roundabout. For each: what it can take, how full it is, the queues, and who still drives through. --hour 17, --secs 25 for each way.
/// </summary>
public partial class Design : Node3D
{
    Game _g; City _c; int _bad; float _hour; double _hold = -1; void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    static float Num(string k, string d) => float.Parse(ShotRig.Arg(k, d), System.Globalization.CultureInfo.InvariantCulture);
    SignalAwaiter Frame() { if (_c != null) { while (_c.Current is { } m) _c.Answer(m, 0); if (_c.Paused) _c.Paused = false; if (_hold > 0 && MathF.Abs(_c.Hour - _hour) > 0.9f) _c.Day = _hold; } return ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
    public override async void _Ready() { try { await All(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "DESIGN COUNTS" : $"{_bad} PROBLEMS"); GetTree().Quit(); }

    readonly record struct Look(string Name, float Cap, float Fill, float Queue, float Wait, float Cars, float Out);
    async Task All()
    {
        string file = ShotRig.Arg("city"); Game.TestCity = () => SaveGame.Load(file); _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); _c = _g.City; _hour = Num("hour", "17"); double hold = Math.Floor(_c.Day); for (int i = 0; i < 60; i++) { _c.Day = hold + i * 0.5; if (MathF.Abs(_c.Hour - _hour) < 0.5f) { _hold = _c.Day; break; } } _c.Speed = 1; _c.Money = 1e9;
        var n = _c.Net.Nodes.Values.Where(x => x.Legs.Length == 4 && x.Shape == JunctionShape.Junction && x.Control == NodeControl.Signals && x.Links.Length == 0 && x.Legs.All(l => l.CanArrive && l.CanLeave && !l.E.T.Fast && !l.E.Has(RoadOpt.Tram))).OrderByDescending(x => x.Legs.Sum(l => l.E.TotalCars)).ElementAt((int)Num("spot", "0")); var at = n.P; int id = n.Id;
        float far = 3000; var away = new Vector2(at.X > W.Size / 2 ? at.X - far : at.X + far, at.Y); _g.Rig.Focus = new Vector3(away.X, 0, away.Y); _g.Rig.Dist = 200; _g.Rig.Jump(); GD.Print($"junction {id} at {at.X:0},{at.Y:0}: {string.Join(", ", n.Legs.Select(l => $"{l.E.T.Kind} {l.E.TotalCars:0} a day"))}; camera {away.DistanceTo(at):0} m away"); var seen = new List<Look>();

        async Task<Look> Watch(string name)
        {
            for (double t = 0; t < Num("secs", "25"); t += GetProcessDeltaTime()) await Frame(); n = _c.Net.Nodes.GetValueOrDefault(id) ?? _c.Net.NearestNode(at, 60, x => x.Legs.Length > 2); var all = name == "roundabout" ? _c.Net.Nodes.Values.Where(x => x.P.DistanceTo(at) < 62 && x.Legs.Any(l => Junctions.Ring(l.E))).ToList() : new List<RoadNode> { n };
            float a0 = Driven(); for (int i = 0; i < 6; i++) { _c.TrafficNow(); await Frame(); } GD.Print($"    {name}: routes after the clock ran {a0:0} a day, settled {Driven():0}"); float Driven() => (_c.Net.Nodes.GetValueOrDefault(id) ?? n).Legs.Where(l => l.CanArrive).Sum(l => l.E.Cars[l.Way]);
            float cap = 0, fill = 0, queue = 0, wait = 0, cars = 0, go = 0; int arms = 0; foreach (var x in all) { int k = x.Legs.Length; var q = new float[k]; var c = new float[k]; for (int i = 0; i < k; i++) q[i] = x.Legs[i].CanArrive ? x.Legs[i].E.Inflow[x.Legs[i].Way] : 0; Junctions.Capacity(x, q, c); for (int i = 0; i < k; i++) if (x.Legs[i].CanArrive && !Junctions.Ring(x.Legs[i].E)) { var l = x.Legs[i]; cap += c[i]; fill = Math.Max(fill, l.E.Fill[l.Way]); queue += l.E.Queue[l.Way] * Junctions.Real; wait += Junctions.Wait(q[i] / c[i], c[i], 0); cars += l.E.Cars[l.Way]; go += l.E.Out[l.Way]; arms++; } }
            if (ShotRig.Arg("why") == "1" && n != null) for (int i = 0; i < n.Legs.Length; i++) { var l = n.Legs[i]; var q = new float[16]; var ca = new float[16]; var cp = new float[16]; for (int j = 0; j < n.Legs.Length; j++) q[j] = Junctions.Flow(n.Legs[j].E, n.Legs[j].Way, 8.5f); float am = q[i]; Junctions.Capacity(n, q, ca, true); for (int j = 0; j < n.Legs.Length; j++) q[j] = Junctions.Flow(n.Legs[j].E, n.Legs[j].Way, 17.5f); Junctions.Capacity(n, q, cp, true); GD.Print($"      arm {i} edge {l.E.Id}/{l.Way}: am {am:0} of {ca[i]:0}, pm {q[i]:0} of {cp[i]:0}, {l.E.Time[l.Way]:0} s with the wait, {l.E.FreeTime:0} s free, blocked {l.E.Blocked[l.Way]:0.00}, a day in {l.E.Cars[l.Way]:0} out {(l.E.T.OneWay ? 0 : l.E.Cars[1 - l.Way]):0}"); }
            var r = new Look(name, cap, fill, queue, wait / Math.Max(1, arms), cars, go); seen.Add(r); GD.Print($"  {name,-22} takes {cap,5:0} an hour, {fill:0.00} full, {queue,3:0} cars waiting, {r.Wait,4:0} s lost, {cars,6:0} a day drive in, {go:0} an hour get through; hour {_c.Hour:0.0}, {(n?.Control)}, {_g.Life.Cars.Count(v => new Vector2(v.Pos.X, v.Pos.Z).DistanceTo(at) < 200)} cars drawn there"); return r;
        }

        var lights = await Watch("lights"); _c.SetControl(n, 1 + (byte)NodeControl.AllStop); var stop = await Watch("stop signs"); n = _c.Net.Nodes[id]; _c.SetControl(n, 1 + (byte)NodeControl.Signals); var back = await Watch("lights again");
        n = _c.Net.Nodes[id]; int had = n.Legs.Count(l => Lanes.Pocket(l.E, l.Way)); foreach (var l in n.Legs.ToList()) { var e = l.E; var o = l.Way == 0 ? RoadOpt.TurnB : RoadOpt.TurnA; if (had == 0) _c.SetExtra(e, o, true, out _); else { _c.SetExtra(e, o, false, out _); } } n = _c.Net.Nodes[id]; int now = n.Legs.Count(l => Lanes.Pocket(l.E, l.Way)); var other = await Watch(had == 0 ? "lights and turn lanes" : "lights, no turn lanes"); var (with, none) = had == 0 ? (other, back) : (back, other); GD.Print($"    turn lanes on {had} roads before, {now} now");
        // The worst that hands can do: everybody out of one lane.
        n = _c.Net.Nodes[id]; foreach (int i in Enumerable.Range(0, 4)) foreach (var k in LaneRules.Of(n, i).ToList()) if (k.Lane != 0) _c.SetLink(n, k, false); foreach (int i in Enumerable.Range(0, 4)) for (int j = 0; j < 4; j++) if (j != i && !n.May(i, j)) _c.SetLink(n, new(n.Legs[i].E.Id, 0, n.Legs[j].E.Id, 0), true); var hand = await Watch("one lane for all"); _c.ClearLinks(_c.Net.Nodes[id]);
        float r0 = _c.FitRoundabout(at, 24, out var why); if (why == null && _c.BuildRoundabout(at, r0)) { var ring = await Watch("roundabout"); Check("a roundabout is its own thing", MathF.Abs(ring.Cap - lights.Cap) > 20, $"{lights.Cap:0} with lights, {ring.Cap:0} round the circle"); } else GD.Print($"    no room for a roundabout: {why}");

        Check("stop signs take less than lights", stop.Cap < lights.Cap * 0.9f, $"{stop.Cap:0} and {lights.Cap:0}"); Check("and it shows: fuller, or fewer drive that way", stop.Fill > lights.Fill * 1.15f || stop.Cars < lights.Cars * 0.9f, $"{lights.Fill:0.00} and {stop.Fill:0.00} full, {lights.Cars:0} and {stop.Cars:0} cars a day"); Check("a full junction sends drivers another way", lights.Fill < 0.7f || stop.Cars < lights.Cars * 0.97f, $"{lights.Cars:0} a day with lights, {stop.Cars:0} with stop signs"); Check("lights again: about as before", MathF.Abs(back.Cap / lights.Cap - 1) < 0.2f, $"{lights.Cap:0} and {back.Cap:0}");
        Check("turn lanes let more through", with.Cap > none.Cap * 1.04f, $"{none.Cap:0} without, {with.Cap:0} with"); Check("lanes joined badly by hand let fewer through", hand.Cap < Math.Min(back.Cap, other.Cap) * 0.9f, $"{other.Cap:0} before, {hand.Cap:0} with one lane for all"); Check("nothing was drawn there all the while", !_g.Life.Cars.Any(v => new Vector2(v.Pos.X, v.Pos.Z).DistanceTo(at) < 200));
    }
}
