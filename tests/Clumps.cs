using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>
/// Do cars on a freeway drive in clumps right after the camera has zoomed in? Zooms in with the wheel on busy freeways that do not jam (--city file, --hour 17, --spots 3, --skip 0, --dist 450) and counts cars in each 50 m at 0.1, 1, 3 and 8 s.
/// "uneven" is 1 when they are spread by pure chance, and grows when they bunch up. --out folder: pictures (with a window).
/// </summary>
public partial class Clumps : Node3D
{
    Game _g; City _c; int _bad; float _hour; SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); static float Num(string k, string d) => float.Parse(ShotRig.Arg(k, d), System.Globalization.CultureInfo.InvariantCulture);
    public override async void _Ready() { try { await All(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "NO CLUMPS" : $"{_bad} PROBLEMS"); GetTree().Quit(); }
    async Task Pass(double secs) { var w = Stopwatch.StartNew(); while (w.Elapsed.TotalSeconds < secs) { await Frame(); while (_c.Current is { } m) _c.Answer(m, 0); if (_c.Paused) _c.Paused = false; if (MathF.Abs(_c.Hour - _hour) > 0.9f) _c.SetHour(_hour); } }
    async Task All()
    {
        City.OldKnots = Num("old", "0") > 0; string file = ShotRig.Arg("city"), dir = ShotRig.Arg("out", ""); Engine.MaxFps = 60; Game.TestCity = () => SaveGame.Load(file); _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); _c = _g.City; if (Num("open", "0") > 0) { await Opened(dir); return; } Gfx.Set((GfxPreset)(int)Num("preset", "3")); _hour = Num("hour", "17"); while (_c.Current is { } m) _c.Answer(m, 0);
        _c.SetHour(_hour); _c.Paused = false; _c.Speed = 1; for (int i = 0; i < 4000 && !_c.Counted; i++) await Frame(); _c.WarmUp(); await Pass(1);
        if (Num("first", "0") > 0) { await First(_c.Net.Edges[(int)Num("first", "0")], dir); return; } if (Num("edge", "0") > 0) { await Look(_c.Net.Edges[(int)Num("edge", "0")], dir); return; } if (Num("list", "0") > 0)
        {
            var l = _c.Net.Edges.Values.Where(e => e.T.TakesMergeLane && e.T.OneWay && e.Length > 60).Select(e => { var (go, wait, _) = Life.OnRoad(e, 0, _c.Hour); float full = Math.Max(1, (e.Length - 6) * e.T.Lanes(0) / Junctions.Room * 0.9f); var nx = e.B.Edges.Where(x => x != e && x.A == e.B && x.T.TakesMergeLane).ToList(); float ahead = nx.Count == 0 ? -1 : nx.Max(x => { var a = Life.OnRoad(x, 0, _c.Hour); return Math.Min(1, a.wait / Math.Max(1, (x.Length - 6) * x.T.Lanes(0) / Junctions.Room * 0.9f)); }); return (e, go, wait, fill: Math.Min(1, wait / full), ahead, more: nx.Count == 0 ? 0 : nx.Max(x => x.T.Lanes(0)) - e.T.Lanes(0)); }).Where(x => x.wait >= 4).ToList();
            GD.Print($"-- {l.Count} freeway pieces with 4 or more waiting"); foreach (var g in l.GroupBy(x => (x.e.B.Shape, x.e.B.Control, part: x.fill < 0.7f, open: x.ahead < 0.6f, x.more)).OrderByDescending(g => g.Count())) GD.Print($"--   {g.Count()} x end {g.Key.Shape} {g.Key.Control}, {(g.Key.part ? "partly full" : "full")}, road ahead {(g.Key.open ? "OPEN" : "full")}, lanes {g.Key.more:+0;-0;0}; e.g. {string.Join(" ", g.Take(3).Select(x => $"{x.e.Id} ({x.fill:P0} full, {x.go:0} drive, {x.wait:0} wait, ahead {x.ahead:P0})"))}"); return;
        }
        var spots = new List<RoadEdge>(); foreach (var e in _c.Net.Edges.Values.Where(e => e.T.TakesMergeLane && e.T.OneWay && e.Length > 350).Select(e => (e, a: Life.OnRoad(e, 0, _c.Hour))).Where(x => x.a.wait < 0.3f * x.a.moving + 1).OrderByDescending(x => x.a.moving / x.e.Length).Select(x => x.e)) if (spots.All(p => p.C.At(0).DistanceTo(e.C.At(0)) > 1200)) { spots.Add(e); if (spots.Count >= Num("skip", "0") + Num("spots", "3")) break; }
        foreach (var e in spots.Skip((int)Num("skip", "0")))
        {
            var p = e.C.At(e.Length / 2); var ground = new Vector3(p.X, _c.Hf.Sample(p.X, p.Y), p.Y); _g.Rig.Focus = ground + new Vector3(p.X < W.Size / 2 ? 700 : -700, 0, 300); _g.Rig.Dist = 5200; _g.Rig.Pitch = 1; _g.Rig.Yaw = 0.3f; _g.Rig.Jump(); _g.Life.Clear(); await Pass(2);
            GD.Print($"-- {e.Name} {e.T.Kind} {e.Id} at {p.Round()}, {e.Length:0} m, {Junctions.Flow(e, 0, _c.Hour):0} an hour, waves {_c.Wavy(e, 0):0.00}, equations {Life.OnRoad(e, 0, _c.Hour)}"); var clock = Stopwatch.StartNew(); float steps = MathF.Log(Num("dist", "450") / 5200) / MathF.Log(0.84f), done = 0; double drawn = -1; int shot = 0; var marks = new[] { 0.1, 1, 3, 8 };
            while (shot < marks.Length && clock.Elapsed.TotalSeconds < 20)
            {
                if (done < steps) { float now = Math.Min(steps, steps * (float)clock.Elapsed.TotalSeconds / 0.8f); _g.Rig.Zoom(now - done, ground); done = now; if (done >= steps) _g.Rig.Focus = ground; }
                await Frame(); while (_c.Current is { } m) _c.Answer(m, 0); if (_c.Paused) _c.Paused = false; double t = clock.Elapsed.TotalSeconds; if (drawn < 0) { if (_g.Life.Real <= 0 || done < steps) continue; drawn = t; } if (t - drawn < marks[shot]) continue;
                var cars = _g.Life.Cars.Where(v => v.Edge == e.Id && !v.Crossing && !v.Gone && !v.Off).ToList(); var bins = new int[Math.Max(1, (int)(e.Length / 50))]; foreach (var v in cars) bins[Math.Clamp((int)(v.S / e.Length * bins.Length), 0, bins.Length - 1)]++;
                double mean = bins.Average(), sd = Math.Sqrt(bins.Average(b => (b - mean) * (b - mean))), lump = sd / Math.Sqrt(Math.Max(0.5, mean)); bool ok = lump < 1.6; if (!ok) _bad++;
                GD.Print($"{(ok ? "ok  " : "BAD ")} after {marks[shot],3} s: {cars.Count} cars, {cars.Count(v => v.V < 5)} slower than 5 m/s; uneven {lump:0.0}; in each 50 m {string.Join(" ", bins)}");
                if (dir != "") { System.IO.Directory.CreateDirectory(dir); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng($"{dir}/{e.Id}-{shot}.png"); }
                shot++;
            }
        }
    }
    /// <summary>--edge id: one slow stretch from --dist metres, with the freeway pieces before and after it: how uneven the cars are, driving and distant ones, at 1 and 8 s.</summary>
    async Task Look(RoadEdge e, string dir)
    {
        var p = e.C.At(e.Length / 2); _g.Rig.Focus = new Vector3(p.X, _c.Hf.Sample(p.X, p.Y), p.Y); _g.Rig.Dist = Num("dist", "700"); _g.Rig.Pitch = 0.9f; _g.Rig.Yaw = 0.3f; _g.Rig.Jump(); double last = 0; foreach (double at in new[] { 1.0, 8.0, 20.0 })
        {
            await Pass(at - last); last = at; double much = 0; int n = 0, cars = 0, slow = 0; string worst = ""; double top = 0; foreach (var x in _c.Net.Edges.Values.Where(x => x.T.TakesMergeLane && x.T.OneWay && x.Length > 200 && x.C.At(x.Length / 2).DistanceTo(p) < 1500 && Life.OnRoad(x, 0, _c.Hour).wait > 6))
            {
                var here = _g.Life.Cars.Where(v => v.Edge == x.Id && !v.Crossing && !v.Gone && !v.Off).ToList(); if (here.Count < 8) continue; var bins = new int[(int)(x.Length / 50)]; foreach (var v in here) bins[Math.Clamp((int)(v.S / x.Length * bins.Length), 0, bins.Length - 1)]++; double mean = bins.Average(), sd = Math.Sqrt(bins.Average(b => (b - mean) * (b - mean))) / Math.Sqrt(mean); much += sd; n++; cars += here.Count; slow += here.Count(v => v.V < 1.5f); if (sd > top) { top = sd; worst = $"{x.Id} {x.B.Shape}, creeps {_c.Creep(x, 0):0.00}: {string.Join(" ", bins)}"; }
            }
            Check($"after {at} s: spread out", n > 0 && much / n < 1.3, $"{n} slow pieces with {cars} cars, {slow} stand; uneven {much / Math.Max(1, n):0.0} on average; worst {top:0.0}: {worst}"); if (dir != "") { System.IO.Directory.CreateDirectory(dir); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng($"{dir}/look{(City.OldKnots ? "old" : "new")}{at}.png"); }
        }
    }
    /// <summary>--first id: the first moments at a jam, right after the city opened, and again after having been elsewhere: whether everybody who is there is drawn.</summary>
    async Task First(RoadEdge e, string dir)
    {
        var p = e.C.At(e.Length / 2); foreach (string when in new[] { "opened", "back" })
        {
            if (when == "back") { _g.Rig.Focus += new Vector3(p.X < W.Size / 2 ? 4000 : -4000, 0, 0); _g.Rig.Jump(); await Pass(3); }
            _g.Rig.Focus = new Vector3(p.X, _c.Hf.Sample(p.X, p.Y), p.Y); _g.Rig.Dist = Num("dist", "700"); _g.Rig.Pitch = 0.9f; _g.Rig.Yaw = 0.3f; _g.Rig.Jump(); var w = Stopwatch.StartNew(); int k = 0; foreach (double at in new[] { 0.3, 0.8, 1.3, 2.0, 3.0 })
            {
                while (w.Elapsed.TotalSeconds < at) await Pass(0.01); var all = _g.Life.Cars.Where(v => !v.Gone && !v.Off && _c.Net.Edges.TryGetValue(v.Edge, out var x) && x.T.Fast && new Vector2(v.Pos.X, v.Pos.Z).DistanceTo(p) < 400).ToList(); GD.Print($"--   {when}, {w.Elapsed.TotalSeconds:0.0} s: {all.Count} cars within 400 m on freeways, {all.Count(v => _g.Life.InPicture(v))} of them for Life to draw, {all.Count(_g.Life.ThinsIn)} thinning in; freeways to {Life.FreewayReal:0} m, distant cars {_g.Far.Shown}, {Engine.GetFramesPerSecond():0} fps");
                if (dir != "") { System.IO.Directory.CreateDirectory(dir); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng($"{dir}/{when}{k++}.png"); }
            }
        }
    }
    /// <summary>--open 1: the city as it opens, nothing touched: from when the loading screen goes until every car is there.</summary>
    async Task Opened(string dir)
    {
        _hour = _c.Hour; var w = Stopwatch.StartNew(); int k = 0, f = 0; double full = -1; foreach (double at in new[] { 0.0, 0.5, 1.0, 2.0, 4.0 })
        {
            while (w.Elapsed.TotalSeconds < at) { await Frame(); f++; while (_c.Current is { } m) _c.Answer(m, 0); if (full < 0 && Whole()) full = w.Elapsed.TotalSeconds; }
            GD.Print($"--   {w.Elapsed.TotalSeconds:0.0} s, frame {f}: hour {_c.Hour:0.0}, counted {_c.Counted}, streets with cars to {_g.Life.Real:0} m, freeways to {Life.FreewayReal:0} m, {_g.Life.Cars.Count} cars, distant cars {_g.Far.Shown}, waiting {_g.Life.StreetState.waiting} streets and {_g.Life.FreewayState.waiting} freeways, {_g.Blds.Waiting} buildings");
            if (dir != "") { System.IO.Directory.CreateDirectory(dir); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng($"{dir}/open{k++}.png"); }
        }
        float drive = _c.Net.Edges.Values.Sum(e => e.TotalCars * e.Length) / 1000; GD.Print($"--   {_c.Population:N0} people, {_c.Buildings.Count} buildings, {_c.Net.Edges.Count} roads, {drive:0} km driven a day"); if (drive < 1) { Check("nobody drives in this city", _g.Life.Cars.Count == 0, "and no car is on the road"); return; } Check("the city opens with its cars", full is >= 0 and < 0.5, full < 0 ? "not after 4 s" : $"all there after {full:0.0} s"); bool Whole() => _g.Life.Cars.Count > 0 && (_g.Far.Shown > 0 || !FarCars.On) && _g.Life.StreetState.waiting == 0;
    }
    void Check(string n, bool ok, string more) { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
}