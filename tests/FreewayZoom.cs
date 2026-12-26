using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>
/// #177: zooms in quickly on the busiest freeways of a saved city, again and again, and counts the moving cars there from the moment cars are drawn: at once, after 0.5 s, 1 s, 2 s and 4 s. And #176: where freeways turn yellow, and that streets and ramps do not change.
/// --city file, --hour 17, --spots 2, --times 3, --from 5200 (height it starts at), --dist 350, --zoom 0.8 (seconds of turning the wheel), --rest 2 (seconds up there before), --preset 3. Without --city: only the colors, on a made map.
/// Compiles in a copy of 4.3 too, for the numbers before the change: there the colors are skipped.
/// </summary>
public partial class FreewayZoom : Node3D
{
    Game _g; City _c; int _bad; float _hour; const float R = 260; SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); static float Num(string k, string d) => float.Parse(ShotRig.Arg(k, d), System.Globalization.CultureInfo.InvariantCulture);
    void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    static readonly System.Reflection.MethodInfo _looks = typeof(City).GetMethod("Looks", new[] { typeof(RoadEdge), typeof(float) }); static float Looks(RoadEdge e, float busy) => (float)_looks.Invoke(null, new object[] { e, busy });

    public override async void _Ready() { try { await All(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "FREEWAY ZOOM GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }

    async Task All()
    {
        string file = ShotRig.Arg("city"); if (file == "") { _c = Checks.Flat(); float z = -1000; foreach (var k in new[] { RoadKind.Highway, RoadKind.Highway2, RoadKind.HighwayNarrow, RoadKind.Ramp, RoadKind.Road, RoadKind.Avenue, RoadKind.Boulevard }) { SimTest.Road(_c, k, new Vector2(3900, 4096 + z), new Vector2(4300, 4096 + z)); z += 250; } Colors(); return; }
        Engine.MaxFps = 60; /* cars are sent out by the frame: without a window there would be far more frames than in the game */ Game.TestCity = () => SaveGame.Load(file); _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); _c = _g.City; while (_c.Current is { } m) _c.Answer(m, 0); Gfx.Set((GfxPreset)(int)Num("preset", "3"));
        _hour = Num("hour", "17"); _c.SetHour(_hour); _c.Paused = false; _c.Speed = 1; for (int i = 0; i < 4000 && !_c.Counted; i++) await Frame(); _c.WarmUp(); await Pass(1); GD.Print($"{_c.Name}: {_c.Population:N0} people, hour {_c.Hour:0.0}, {Gfx.Preset}"); Colors(); Shares();
        // Busy, but not standing: whoever waits in a jam does not move, however early they are there.
        var spots = new List<Vector2>(); foreach (var (at, _) in _c.Net.Edges.Values.Where(e => e.T.TakesMergeLane && e.Length > 60).Select(e => { var a = Life.OnRoad(e, 0, _c.Hour); var b = e.T.OneWay ? default : Life.OnRoad(e, 1, _c.Hour); return (at: e.C.At(e.Length / 2), go: a.moving + b.moving, wait: a.wait + b.wait, e.Length); }).Where(x => x.wait < 0.3f * x.go + 1).Select(x => (x.at, much: x.go / x.Length)).OrderByDescending(x => x.much)) if (spots.All(p => p.DistanceTo(at) > 1200)) { spots.Add(at); if (spots.Count >= Num("spots", "2")) break; }
        if (spots.Count == 0) { Check("a busy freeway that moves", false, "none at this hour"); return; } foreach (var p in spots) { GD.Print($"-- freeway at {p.Round()}"); for (int i = 0; i < (int)Num("times", "3"); i++) await Zoom(p, true); await Zoom(p, false); }
    }

    /// <summary>Down from high above by the mouse wheel, or at once from another part of the city: then nothing could be prepared, which is the hardest case and only told, not judged.</summary>
    async Task Zoom(Vector2 p, bool wheel)
    {
        float from = Num("from", "5200"), to = Num("dist", "350"), secs = Num("zoom", "0.8"); var ground = new Vector3(p.X, _c.Hf.Sample(p.X, p.Y), p.Y); var off = new Vector2(p.X < W.Size / 2 ? 700 : -700, 300); if (!wheel) off *= 6;
        _g.Rig.Focus = ground + new Vector3(off.X, 0, off.Y); _g.Rig.Dist = from; _g.Rig.Pitch = 1; _g.Rig.Yaw = 0.3f; _g.Rig.Jump(); _g.Life.Clear(); await Pass(wheel ? Num("rest", "2") : 0.3);
        var clock = Stopwatch.StartNew(); float steps = MathF.Log(to / from) / MathF.Log(0.84f), done = 0; if (!wheel) { _g.Rig.Focus = ground; _g.Rig.Dist = to; _g.Rig.Jump(); }
        double drawn = -1, first = -1, was = 0, worst = 0; var marks = new[] { 0, 0.5, 1, 2, 4 }; var got = new List<(int go, int all, int street)>(); while (got.Count < marks.Length && clock.Elapsed.TotalSeconds < 15)
        {
            if (wheel && done < steps) { float now = Math.Min(steps, steps * (float)clock.Elapsed.TotalSeconds / secs); _g.Rig.Zoom(now - done, ground); done = now; if (done >= steps) _g.Rig.Focus = ground; }
            await Frame(); while (_c.Current is { } m) _c.Answer(m, 0); if (_c.Paused) _c.Paused = false; double t = clock.Elapsed.TotalSeconds; worst = Math.Max(worst, t - was); was = t; if (drawn < 0) { if (_g.Life.Real <= 0 || _g.Rig.Shown > 2600) continue; drawn = t; }
            var x = Here(p); if (first < 0 && x.go > 0) first = t - drawn; while (got.Count < marks.Length && t - drawn >= marks[got.Count]) got.Add(x);
        }
        if (got.Count < marks.Length) { Check("cars are drawn", false, "the camera never got close enough"); return; } float want = _g.Life.Wanted(p, R).Where(q => q.e.T.TakesMergeLane).Sum(q => q.want);
        string say = $"first moving car {(first < 0 ? "never" : $"after {first:0.00} s")}; moving on the freeway {string.Join(", ", marks.Select((s, i) => $"{got[i].go} at {s} s"))} (equations {want:0}); streets {string.Join("/", got.Select(g => g.street))}; worst frame {worst * 1000:0} ms"; int end = got[^1].go;
        if (!wheel) GD.Print($"     at once from elsewhere: {say}"); else if (end < 4) GD.Print($"--   too few cars here to judge: {say}"); else Check("zoom", first >= 0 && first <= 0.25 && got[1].go >= end * 0.5f, say);
    }
    /// <summary>Cars on the freeway around a place that drive, all of them there, and cars on streets and ramps.</summary>
    (int go, int all, int street) Here(Vector2 p) { int go = 0, all = 0, street = 0; foreach (var v in _g.Life.Cars) if (!v.Gone && !v.Off && v.Parking == 0 && new Vector2(v.Pos.X, v.Pos.Z).DistanceTo(p) < R && _c.Net.Edges.TryGetValue(v.Edge, out var e)) { if (!e.T.TakesMergeLane) street++; else { all++; if (v.V > 3) go++; } } return (go, all, street); }
    async Task Pass(double secs) { var w = Stopwatch.StartNew(); while (w.Elapsed.TotalSeconds < secs) { await Frame(); while (_c.Current is { } m) _c.Answer(m, 0); if (_c.Paused) _c.Paused = false; if (MathF.Abs(_c.Hour - _hour) > 0.9f) _c.SetHour(_hour); } }

    // The map draws green up to 0.55, yellow from 0.57 (map_road.gdshader), red from 0.85.
    void Colors()
    {
        if (_looks == null) { GD.Print("--   no City.Looks here: a version before the change, colors skipped"); return; }
        foreach (var e in _c.Net.Edges.Values.Where(e => !e.T.IsPath).GroupBy(e => e.T.Kind).Select(g => g.First()).OrderBy(e => e.T.Kind))
        {
            float At(float x) => Looks(e, x); var all = Enumerable.Range(0, 151).Select(i => i / 100f).ToArray(); if (!e.T.TakesMergeLane) { Check($"{e.T.Kind} keeps its colors", all.All(x => At(x) == x)); continue; }
            float yellow = all.First(x => At(x) >= 0.57f); Check($"{e.T.Kind}: green up to 0.67 of what it can take, yellow from about 0.7, red from 0.85 as before", all.Where(x => x <= 0.67f).All(x => At(x) < 0.55f) && yellow is > 0.68f and < 0.72f && all.Where(x => x >= 0.85f).All(x => At(x) == x) && all.Zip(all.Skip(1)).All(q => At(q.First) <= At(q.Second) + 1e-5f), $"yellow from {yellow:0.00}");
        }
    }
    /// <summary>How far apart cars are on freeways of each color, by the equations. No judgment: whether 0.68 is where they bunch up is for the reader.</summary>
    void Shares()
    {
        if (_looks == null) return; foreach (float h in new[] { 11, _hour })
        {
            _c.SetHour(h); _c.WarmUp(); var l = _c.Net.Edges.Values.Where(e => e.T.TakesMergeLane && e.Length > 40).Select(e => { float busy = _c.Busy(e), cars = 0, room = 0; for (int w = 0; w < (e.T.OneWay ? 1 : 2); w++) { var (go, wait, _) = Life.OnRoad(e, w, _c.Hour); cars += go + wait; room += e.Length * e.CarLanes(w); } return (busy, shown: Looks(e, busy), cars, room); }).ToList(); static int Color(float v) => v < 0.56f ? 0 : v < 0.85f ? 1 : 2;
            string Of(IEnumerable<(float busy, float shown, float cars, float room)> q) { var a = q.ToList(); return a.Count == 0 ? "none" : $"{a.Count} pieces, a car every {a.Sum(x => x.room) / Math.Max(0.1f, a.Sum(x => x.cars)):0} m of lane"; }
            GD.Print($"     freeways at {h:0} h: green before and now {Of(l.Where(x => Color(x.busy) == 0))}; yellow before, green now {Of(l.Where(x => Color(x.busy) == 1 && Color(x.shown) == 0))}; yellow {Of(l.Where(x => Color(x.shown) == 1))}; red {Of(l.Where(x => Color(x.shown) == 2))}");
            var streets = _c.Net.Edges.Values.Where(e => !e.T.IsPath && !e.T.TakesMergeLane).ToList(); int other = streets.Count(e => { float b = _c.Busy(e); return Looks(e, b) != b; }); Check($"streets and ramps at {h:0} h look as before", other == 0, $"{other} of {streets.Count} differ");
        }
    }
}
