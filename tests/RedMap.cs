using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>
/// Red on the map, cars in the street: looks at the worst roads on the map for a while, closes the map and counts the cars there.
/// --city file, --hour 17, --spots 5, --map 12 (seconds with the map open), --high 1 (looks from far up instead of on the map).
/// </summary>
public partial class RedMap : Node3D
{
    Game _g; City _c; int _bad; float _hour; SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); static float Num(string k, string d) => float.Parse(ShotRig.Arg(k, d), System.Globalization.CultureInfo.InvariantCulture);
    public override async void _Ready() { try { await All(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad > 0 ? $"{_bad} OF {_seen} RED ROADS WITHOUT ENOUGH CARS" : Inconclusive ? "BAD  INCONCLUSIVE: no red road with a queue was looked at" : $"RED ROADS HAVE CARS ({_seen} looked at, {_thin} left out)"); GetTree().Quit(); }
    /// <summary>The same sum as MapRoads.PushTraffic and the shader: from 0.85 a road is red, from 1.11 dark red.</summary>
    float Red(RoadEdge e, int w) => Math.Max(e.Fill[w], Junctions.Flow(e, w, _c.Hour) / (Junctions.Sat * Math.Max(1, e.CarLanes(w)) * (e.T.Fast ? 1 : 0.9f)));
    async Task All()
    {
        string file = ShotRig.Arg("city"); Game.TestCity = () => SaveGame.Load(file); _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); _c = _g.City; while (_c.Current is { } m) _c.Answer(m, 0); Gfx.Set((GfxPreset)(int)Num("preset", "3")); Life.Ask = true;
        _hour = Num("hour", "17"); _c.SetHour(_hour); _c.Paused = false; _c.Speed = 1; for (int i = 0; i < 4000 && !_c.Counted; i++) await Frame(); _c.WarmUp(); await Pass(1);
        var l = new List<(RoadEdge e, int w, float red, float wait, float all)>(); foreach (var e in _c.Net.Edges.Values) if (!e.T.IsPath) for (int w = 0; w < (e.T.OneWay ? 1 : 2); w++) { var (go, wait, light) = Life.OnRoad(e, w, _c.Hour); l.Add((e, w, Red(e, w), wait, go + wait)); }
        var dark = l.Where(x => x.red > 1.11f && x.e.Length > 40).ToList(); float Per(RoadEdge e, int w, float n) => n / (e.Length * Math.Max(1, e.CarLanes(w)) / 100);
        GD.Print($"{_c.Name}: {_c.Population:N0} people, hour {_c.Hour:0.0}: {l.Count(x => x.red > 0.85f)} of {l.Count} directions red, {dark.Count} of them dark red and longer than 40 m; of those {dark.Count(x => x.wait < 3)} with fewer than 3 cars waiting, {dark.Count(x => Per(x.e, x.w, x.all) < 2)} with fewer than 2 cars for each 100 m of lane");
        foreach (var g in dark.Where(x => x.wait < 3).GroupBy(x => (x.e.T.Kind, (x.w == 0 ? x.e.B : x.e.A).Control)).OrderByDescending(g => g.Count()).Take(6)) GD.Print($"      dark red without a queue: {g.Count()} x {g.Key.Kind} before {g.Key.Control}, e.g. {g.First().e.C.At(g.First().e.Length / 2).Round()} fill {g.First().e.Fill[g.First().w]:0.00} flow {Junctions.Flow(g.First().e, g.First().w, _c.Hour):0}/h queue {g.First().e.Queue[g.First().w]:0.0}");
        var spots = new List<(RoadEdge e, int w)>(); foreach (var x in dark.OrderByDescending(x => x.wait)) if (spots.All(y => y.e.C.At(0).DistanceTo(x.e.C.At(0)) > 700)) { spots.Add((x.e, x.w)); if (spots.Count >= Num("spots", "5")) break; }
        if (Num("edge", "0") > 0) { spots.Clear(); spots.Add((_c.Net.Edges[(int)Num("edge", "0")], (int)Num("way", "0"))); } if (Num("then", "0") > 0) spots.Add((_c.Net.Edges[(int)Num("then", "0")], 0)); if (Num("queue", "0") > 0) foreach (var (e, w) in spots) e.Queue[w] = Num("queue", "0"); if (spots.Count == 0) { Inconclusive = true; GD.Print("--   no dark red road with a queue at this hour: nothing was tested"); return; }
        foreach (var (e, w) in spots)
        {
            // Only cars on this side of this road count, against what the equations want there at the same moment.
            var end = w == 0 ? e.B : e.A; var p = end.P.Lerp(e.C.At(e.Length / 2), 0.4f); Go(p, 260); await Pass(1.5); var first = Here(e, w); e.C.Closest(p, out float off); if (e.T.Fast) GD.Print($"--   first look: driving cars are drawn up to {Life.FreewayReal:0} m, this road begins {off:0} m away{(first.have < first.all * 0.6f ? $" and is still filling: {(Life.FreewayReal <= off ? "distant cars stand in for it" : "ITS GAP SHOWS")}" : "")}; creeps {_c.Creep(e, w):0.00}");
            if (Num("away", "1") > 0) { var q = p + new Vector2(p.X < W.Size / 2 ? 2600 : -2600, 0); Go(q, 260); await Pass(3); } /* as a player does it: look somewhere else, open the map, find the red road there, close the map over it */ if (Num("high", "0") > 0) Go(p, 6000); else { _g.Map.On = true; await Pass(1); Go(p, 900); } await Pass(Num("map", "12")); _g.Map.On = false; Go(p, 260); await Pass(1.5); var back = Here(e, w); await Pass(12); var later = Here(e, w);
            string Say((float want, float all, int stand, int have) x) => $"{x.have} of {x.all:0} cars, {x.stand} of {x.want:0} standing"; bool Fine((float want, float all, int stand, int have) x) => x.have >= x.all * 0.6f - 2 && x.stand >= x.want * 0.5f - 2;
            if (back.want < 5 && _c.Creep(e, w) >= 1) { _thin++; GD.Print($"--   {e.Name} ({e.T.Kind}) at {end.P.Round()}: the queue is gone from the equations by now, {Say(back)}; not counted"); continue; }
            _seen++; bool ok = Fine(first) && Fine(back); if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {e.Name} ({e.T.Kind} {e.Id}/{w}, {e.Length:0} m) at {end.P.Round()}: first look {Say(first)}; map closed {Say(back)}; 12 s later {Say(later)}{(Fine(later) ? "" : " (thins out)")}"); { var here = _g.Life.Cars.Where(v => !v.Crossing && v.Edge == e.Id && v.Way == w && !v.Gone).ToList(); GD.Print($"        lanes: {string.Join("  ", here.GroupBy(v => v.Lane).OrderBy(g => g.Key).Select(g => $"{g.Key}: {g.Count()}"))}; then onto {string.Join("  ", here.GroupBy(v => v.I + 1 < v.T.Edges.Length ? v.T.Edges[v.I + 1] : -1).Select(g => $"{g.Key} ({(_c.Net.Edges.TryGetValue(g.Key, out var x) ? x.T.Kind.ToString() : "end")}) x{g.Count()}"))}; queue {e.Queue[w]:0}, lanes {e.CarLanes(w)}, ends at {end.Shape} {end.Control} with {string.Join(", ", end.Legs.Select(l => $"{l.E.T.Kind} {l.E.Id}"))}"); } if (!ok) GD.Print($"        {_c.Traffic.CarTrips.GetValueOrDefault(e.Id)?.Count ?? 0} trips known, {_g.Life.WhyNot(e, w)}");
        }
        Inconclusive = _seen == 0;
    }
    bool Inconclusive; int _seen, _thin;
    /// <summary>What the equations put on this side of the road now, and the cars that are there.</summary>
    (float want, float all, int stand, int have) Here(RoadEdge e, int w) { var (go, wait, _) = Life.OnRoad(e, w, _c.Hour); float full = Math.Max(0, e.Length - 6) * e.T.Lanes(w) / Junctions.Room * 0.9f; if (_c.Creep(e, w) < 1) { go += wait; wait = 0; } /* a slow freeway: they are there, but nobody stands */ int s = 0, n = 0; foreach (var v in _g.Life.Cars) if (v.Line == null && v.Parking == 0 && !v.Off && !v.Gone && !v.Crossing && v.Edge == e.Id && v.Way == w) { n++; if (v.V < 1.5f) s++; } return (Math.Min(wait, full), Math.Min(go + wait, full), s, n); }
    async Task Pass(double secs) { double t = 0; while (t < secs) { await Frame(); while (_c.Current is { } m) _c.Answer(m, 0); if (_c.Paused) _c.Paused = false; if (MathF.Abs(_c.Hour - _hour) > 0.9f) _c.SetHour(_hour); t += Math.Min(0.1, GetProcessDeltaTime()); } }
    void Go(Vector2 p, float dist) { _g.Rig.Focus = new Vector3(p.X, _c.Hf.Sample(p.X, p.Y), p.Y); _g.Rig.Dist = dist; _g.Rig.Pitch = 0.95f; _g.Rig.Yaw = 0.3f; _g.Rig.Jump(); }
}
