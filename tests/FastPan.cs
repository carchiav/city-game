using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>
/// Fast use of a big city: flies over busy streets, zooms out and in, and jumps, at any speed of the game. Every few frames it looks at the busy roads near the middle of the picture and asks: does anybody draw the cars that belong there?
/// Also how long the distant cars stand in for the driving ones after the camera has stopped, cars that appear in plain sight, and the time Life takes. --city file, --hour 17, --speed 3000 (metres a second), --game 3, --old 1 (streets and distant cars as in 4.5), --preset 3
/// </summary>
public partial class FastPan : Node3D
{
    Game _g; City _c; float _hour; int _bad; static float Num(string k, string d) => float.Parse(ShotRig.Arg(k, d), System.Globalization.CultureInfo.InvariantCulture); SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    void Check(string n, bool ok, string more) { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    public override async void _Ready() { if (ShotRig.Arg("knots") == "1") City.OldKnots = true; try { await All(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "FAST PAN GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }
    static double Total() { double s = 0; for (int i = 0; i < Life.Laps.Length; i++) if (i != 8) s += Life.Laps[i]; return s; }
    void Calm() { while (_c.Current is { } m) _c.Answer(m, 0); if (_c.Paused) _c.Paused = false; if (MathF.Abs(_c.Hour - _hour) > 0.9f) _c.SetHour(_hour); }
    void Look(Vector2 p, float dist) { _g.Rig.Focus = new Vector3(p.X, _c.Hf.Sample(p.X, p.Y), p.Y); _g.Rig.Dist = dist; _g.Rig.Pitch = 0.75f; _g.Rig.Yaw = 0.3f; _g.Rig.Jump(); }

    async Task All()
    {
        bool old = ShotRig.Arg("old", "") == "1"; Life.OldStreets = FarCars.OldOrder = old; FarCars.Note = true; Engine.MaxFps = 60; string file = ShotRig.Arg("city"); Game.TestCity = () => SaveGame.Load(file); _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); _c = _g.City; Gfx.Set((GfxPreset)(int)Num("preset", "3"));
        _hour = Num("hour", "17"); Calm(); _c.SetHour(_hour); _c.Speed = (int)Num("game", "3"); for (int i = 0; i < 4000 && !_c.Counted; i++) await Frame(); _c.WarmUp(); for (int i = 0; i < 60; i++) { await Frame(); Calm(); }
        // The busiest places of the city, far from each other.
        var spots = new List<Vector2>(); foreach (var e in _c.Net.Edges.Values.Where(e => !e.T.IsPath && !e.T.Fast).OrderByDescending(e => e.Queue[0] + e.Queue[1])) { var p = e.C.At(e.Length / 2); if (spots.All(s => s.DistanceTo(p) > 1800)) spots.Add(p); if (spots.Count == 6) break; }
        GD.Print($"{_c.Name}, hour {_hour}, {Gfx.Preset}, speed {_c.Speed}, {(old ? "as in 4.5" : "now")}: {string.Join(" ", spots.Select(s => $"({s.X:0},{s.Y:0})"))}");
        Look(spots[0], 500); for (int i = 0; i < 200; i++) { await Frame(); Calm(); } float v = Num("speed", "3000");
        await Run("flying", spots.Skip(1).SelectMany((to, i) => Way(spots[i], to, v)).ToList());
        await Run("there and back", Way(spots[^1], spots[^2], v).Concat(Way(spots[^2], spots[^1], v)).Concat(Way(spots[^1], spots[^2], v)).ToList());
        var zoom = new List<(Vector2, float)>(); for (int k = 0; k < 3; k++) { for (int i = 0; i < 25; i++) zoom.Add((spots[k], 500 * MathF.Pow(12, i / 24f))); for (int i = 0; i < 25; i++) zoom.Add((spots[(k + 1) % 3], 6000 * MathF.Pow(1 / 12f, i / 24f))); } await Run("zooming out and in elsewhere", zoom);
        await Run("jumping", spots.SelectMany(s => Enumerable.Repeat((s, 500f), 25)).ToList());
    }
    static List<(Vector2, float)> Way(Vector2 a, Vector2 b, float v) { int n = Math.Max(2, (int)(a.DistanceTo(b) / v * 60)); return Enumerable.Range(1, n).Select(i => (a.Lerp(b, i / (float)n), 500f)).ToList(); }

    async Task Run(string name, List<(Vector2 p, float dist)> way)
    {
        if (ShotRig.Arg("only", "") is { Length: > 0 } only && !only.Split(',').Contains(name.Split(' ')[0])) return; var laps0 = (double[])Life.Laps.Clone();
        float want = 0, bare = 0, redWant = 0, redBare = 0; int looks = 0, standIn = 0; var ms = new List<double>(); var frame = new List<double>(); var clock = System.Diagnostics.Stopwatch.StartNew(); double last = 0; int gc0 = GC.CollectionCount(2); string worst = "", peakAt = ""; float worstBare = 0; double peak = 0;
        async Task Step(Vector2 p, float dist) { Look(p, dist); double t0 = Total(); var l0 = (double[])Life.Laps.Clone(); await Frame(); Calm(); double took = Total() - t0; if (took > peak) { peak = took; int k = Enumerable.Range(0, l0.Length).Where(x => x != 8).MaxBy(x => Life.Laps[x] - l0[x]); peakAt = $"{Life.LapName(k)} {Life.Laps[k] - l0[k]:0}"; } ms.Add(took); double t = clock.Elapsed.TotalMilliseconds; frame.Add(t - last); last = t; }
        HashSet<int> far = null; int age = 99;
        for (int i = 0; i < way.Count; i++)
        {
            await Step(way[i].p, way[i].dist); if (i % 4 != 0 || way[i].dist > 1500) continue; if (age++ > 2) { far = _g.Far.Roads(); age = 0; } var at = way[i].p; float w0 = 0, b0 = 0; looks++;
            foreach (var (e, w, need, have) in Near(at, 600)) { e.C.Closest(at, out float d); float real = e.T.Fast ? Life.FreewayReal : _g.Life.Real; bool stand = d >= real - 5 || e.C.At(e.Length / 2).DistanceTo(at) > real; bool drawn = stand && FarCars.On && far.Contains(e.Id) || !stand && have >= need * 0.35f || stand && have >= need * 0.35f && d < real; w0 += need; if (!drawn) b0 += need; bool red = e.Queue[w] * Junctions.Real >= 4; if (red) { redWant += need; if (!drawn) redBare += need; } }
            want += w0; bare += b0; if (w0 > 20 && b0 / w0 > worstBare) { worstBare = b0 / w0; worst = $"at ({at.X:0},{at.Y:0}) {b0:0} of {w0:0}, streets to {_g.Life.Real:0} m"; }
        }
        var end = way[^1].p; int until = -1; for (int i = 0; i < 90; i++) { await Step(end, 500); if (i % 15 == 14 && _g.Life.Real < 500) GD.Print($"     {name}, {i / 60f:0.0} s: streets to {_g.Life.Real:0} m, {_g.Life.Cars.Count} cars on the way, streets that wait {_g.Life.StreetState.waiting} of {_g.Life.StreetState.all}, freeways {_g.Life.FreewayState}: {_g.Life.Waits()}"); if (_g.Life.Real < 500) standIn++; if (until < 0 && (_g.Life.Real >= 500 || _g.Life.Real >= 440 && _g.Life.StreetState.waiting == 0)) until = i; /* where there are more cars than the circle may hold it ends at 450 m, with everybody in it */ }
        ms.Sort(); frame.Sort(); double P(List<double> l, double q) => l[Math.Min(l.Count - 1, (int)(l.Count * q))];
        Check($"{name}: the cars that belong there are drawn, by somebody", bare <= want * 0.05f, $"{bare / Math.Max(1, want):P0} of {want / Math.Max(1, looks):0} cars missing, on roads with a queue {redBare / Math.Max(1, redWant):P0} of {redWant / Math.Max(1, looks):0}; worst {worst}");
        Check($"{name}: the driving cars are there soon after the camera stops", until is >= 0 and < 45, $"500 m around after {(until < 0 ? "more than 1.5" : $"{until / 60f:0.0}")} s");
        GD.Print($"     {name}: Life {ms.Average():0.0} ms a frame, 99% {P(ms, 0.99):0.0}, worst {ms[^1]:0.0} ({peakAt}, {GC.CollectionCount(2) - gc0} big clean-ups); whole frame {P(frame, 0.5):0.0}, 99% {P(frame, 0.99):0}, worst {frame[^1]:0} ms; {_g.Life.Cars.Count} cars; {string.Join(", ", Life.Laps.Select((x, i) => (i, x: (x - laps0[i]) / ms.Count)).Where(q => q.x > 0.3).OrderByDescending(q => q.x).Select(q => $"{Life.LapName(q.i)} {q.x:0.0}"))}");
    }
    /// <summary>Roads near a place with at least three cars by the equations, each direction with the cars it has.</summary>
    List<(RoadEdge e, int w, float need, int have)> Near(Vector2 at, float r)
    {
        var l = new List<(RoadEdge, int, float, int)>(); var n = new Dictionary<int, int>(); foreach (var v in _g.Life.Cars) if (!v.Gone && !v.Off) { int k = v.Edge * 2 + v.Way; n[k] = n.GetValueOrDefault(k) + 1; }
        foreach (var e in _c.Net.EdgesIn(new Rect2(at, Vector2.Zero).Grow(r))) { if (e.T.IsPath || e.C.At(e.Length / 2).DistanceTo(at) > r) continue; for (int w = 0; w < (e.T.OneWay ? 1 : 2); w++) { var (a, b, _) = Life.OnRoad(e, w, _c.Hour); float need = Math.Min(a + b, Math.Max(0, e.Length - 6) * e.T.Lanes(w) / Junctions.Room * 0.9f); if (need >= 3) l.Add((e, w, need, n.GetValueOrDefault(e.Id * 2 + w))); } } return l;
    }
}