using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>
/// #187: zooming in on the web map fills the streets behind it, so the first picture after closing it shows the traffic that belongs there. Looks at that first frame at the busiest junction and the busiest
/// freeway of a saved city, after panning to another place, after opening and closing the map again and again, and with the city paused. Runs without a window.
/// --city file, --part all|first|pan|toggle|pause, --hour 17, --dist 350, --map 2.5 (seconds zoomed in before the map is closed), --preset 3.
/// </summary>
public partial class MapReady : Node3D
{
    Game _g; City _c; int _bad; float _hour; bool _hold; const float R = 220; SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); static float Num(string k, string d) => float.Parse(ShotRig.Arg(k, d), System.Globalization.CultureInfo.InvariantCulture);
    void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    static Vector2 Flat(Vector3 v) => new(v.X, v.Z); static int Few(int n, float share) => 2 + (int)(n * share);

    public override async void _Ready() { try { await All(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "MAP READY GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }

    async Task All()
    {
        string file = ShotRig.Arg("city"), part = ShotRig.Arg("part", "all"); if (file == "") { Check("a saved city to look at", false, "--city file is missing"); return; } bool Part(string p) => part == "all" || part == p;
        Engine.MaxFps = 60; /* cars are sent out by the frame: without a window there would be far more frames than in the game */ Game.TestCity = () => SaveGame.Load(file); _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); _c = _g.City; Tend(); Gfx.Set((GfxPreset)(int)Num("preset", "3"));
        _hour = Num("hour", "17"); _c.SetHour(_hour); _c.Paused = false; _c.Speed = 1; for (int i = 0; i < 4000 && !_c.Counted; i++) await Frame(); _c.WarmUp(); await Pass(1); GD.Print($"{_c.Name}: {_c.Population:N0} people, hour {_c.Hour:0.0}, {Gfx.Preset}");
        // The junctions with signals that have the most cars on their roads by the equations, away from freeways. The second one is the busy one that lies farthest from the first.
        float Cars(RoadEdge e) { float n = 0; for (int w = 0; w < (e.T.OneWay ? 1 : 2); w++) { var (go, wait, light) = Life.OnRoad(e, w, _c.Hour); n += Math.Min(go + wait + light, e.Length * e.T.Lanes(w) / Junctions.Room); } return n; }
        var busy = _c.Net.Nodes.Values.Where(n => n.Control == NodeControl.Signals && n.Legs.Length > 2 && n.Legs.All(l => !l.E.T.Fast)).OrderByDescending(n => n.Legs.Sum(l => Cars(l.E))).Take(30).Select(n => n.P).ToList(); if (busy.Count < 2) { Check("two busy junctions with signals", false, $"{busy.Count} found"); return; }
        var town = busy[0]; var other = busy.OrderByDescending(p => p.DistanceTo(town)).First(); var ways = _c.Net.Edges.Values.Where(e => e.T.TakesMergeLane && e.Length > 60).OrderByDescending(e => Cars(e) / e.Length).ToList();
        if (Part("first")) { await First("junction", town); if (ways.Count > 0) await First("freeway", ways[0].C.At(ways[0].Length / 2)); else GD.Print("--   no freeway in this city"); }
        if (Part("pan")) await Pan(town, other); if (Part("toggle")) await Toggle(town); if (Part("pause")) await Paused(town);
    }

    /// <summary>The map from far up, where nothing is prepared, then in by the wheel, a moment there, and closed.</summary>
    async Task First(string name, Vector2 p)
    {
        GD.Print($"-- {name} at {p.Round()}"); await FarMap(p); double far = Life.StepMs; await Wheel(p); await Pass(Num("map", "2.5")); Check($"{name}: the zoomed-in map fills the streets", _g.Life.Priming); double near = Life.StepMs; await Close(name, p); GD.Print($"     Life takes {far:0.00} ms a frame on the zoomed-out map, {near:0.00} zoomed in, {Life.StepMs:0.00} in the city");
        // Closed at once, before anything could be ready: told, not judged.
        await FarMap(p); Go(p, Num("dist", "350")); await Frame(); await Frame(); _g.Map.On = false; await Frame(); int now = Near(p).Count; await Pass(1); GD.Print($"     closed right after a jump there: {now} cars in the first frame, {Near(p).Count} a second later");
    }

    /// <summary>The map moves on to another place while it stays zoomed in: the streets there count, not the ones it was opened over.</summary>
    async Task Pan(Vector2 a, Vector2 b)
    {
        GD.Print($"-- pan from {a.Round()} to {b.Round()}, {a.DistanceTo(b):0} m"); await FarMap(a); await Wheel(a); await Pass(1); var from = _g.Rig.Focus; var to = Ground(b); double t = 0; while (t < 1.5) { await Frame(); Tend(); t += GetProcessDeltaTime(); _g.Rig.Focus = from.Lerp(to, (float)Math.Min(1, t / 1.5)); }
        await Pass(Num("map", "2.5")); Check("pan: the view got there", Flat(_g.Rig.ShownFocus).DistanceTo(b) < 5, $"{Flat(_g.Rig.ShownFocus).DistanceTo(b):0.0} m off"); await Close("pan", b);
    }

    /// <summary>Open, closed, open, closed: the same cars all the time, none twice, and no more of them each time.</summary>
    async Task Toggle(Vector2 p)
    {
        GD.Print($"-- opening and closing the map over {p.Round()}"); _g.Map.On = false; Go(p, Num("dist", "350")); await Pass(5); int start = Near(p).Count, all = _g.Life.Cars.Count, least = start, most = all, twice = 0, popped = 0; var known = new HashSet<Car>(_g.Life.Cars); var stay = Near(p).ToHashSet();
        for (int i = 0; i < 12; i++) { _g.Map.On = !_g.Map.On; double t = 0; do { await Frame(); Tend(); t += GetProcessDeltaTime(); popped += New(known, p, !_g.Map.On); least = Math.Min(least, Near(p).Count); most = Math.Max(most, _g.Life.Cars.Count); } while (t < 0.12); twice = Math.Max(twice, Twice(p)); }
        int kept = _g.Life.Cars.Count(v => stay.Contains(v)); Check("toggles: the city is on screen again", !_g.Map.On); Check("toggles: enough cars to judge", start >= 6, $"{start}"); Check("toggles: the streets never empty", least >= start * 0.7f - 2, $"{start} cars before, {least} at least"); Check("toggles: the same cars", kept >= start * 0.6f - 2, $"{kept} of {start} still there"); Check("toggles: they do not pile up", most <= all * 1.25f + 20, $"{all} in all before, {most} at most"); Check("toggles: nobody appears in plain sight", popped <= Few(start, 0.1f), $"{popped}"); Check("toggles: nobody stands in somebody else", twice <= 1, $"{twice} pairs");
    }

    /// <summary>With the city paused the streets fill all the same, and then nothing moves: not the clock, not one car.</summary>
    async Task Paused(Vector2 p)
    {
        GD.Print("-- paused"); await FarMap(p); _hold = true; Tend(); await Frame(); double clock = _c.Clock; await Wheel(p); await Pass(Num("map", "2.5")); Check("paused: the clock stands still on the map", _c.Clock == clock); await Close("paused", p); Check("paused: still paused at the same hour", _c.Paused && _c.Clock == clock); _hold = false; Tend();
    }

    /// <summary>Closes the map and judges the very first frame of the city, then what happens in the seconds after it.</summary>
    async Task Close(string name, Vector2 p)
    {
        await Frame(); Tend(); bool paused = _c.Paused; int speed = _c.Speed; double clock = _c.Clock; var was = Near(p).ToDictionary(v => v, v => v.Pos); var known = new HashSet<Car>(_g.Life.Cars);
        _g.Map.On = false; await Frame(); // a whole frame has passed here: the first one that shows the city
        var life = _g.Life; var first = Near(p); var have = life.Cars.ToHashSet(); float reach = 1.5f + 90 * life.Moved, jump = 0; int lost = 0, fresh = first.Count(v => !was.ContainsKey(v) && !known.Contains(v)), twice = Twice(p); foreach (var (v, at) in was) if (have.Contains(v)) jump = Math.Max(jump, v.Pos.DistanceTo(at)); else lost++;
        bool drawn = !_g.Map.On && _g.GetNode("World").GetChildren().OfType<VehicleRenderer>().First().Visible; bool same = _c.Paused == paused && _c.Speed == speed && _c.Clock - clock is >= 0 and < 0.002; var roads = life.Wanted(p, R); float want = roads.Sum(q => q.want); int on = roads.Sum(q => q.have);
        int popped = 0; double t = 0; while (t < 0.6) { await Frame(); Tend(); t += GetProcessDeltaTime(); popped += New(known, p, true); } await Pass(3.4); int later = Near(p).Count;
        Check($"{name}: enough cars to judge", later >= 6, $"{later}"); Check($"{name}: cars are shown", drawn); Check($"{name}: the first frame has its cars", first.Count >= later * 0.6f && on >= want * 0.5f - 2, $"{first.Count} cars, {later} four seconds later; on the roads here {on}, the equations want {want:0}");
        Check($"{name}: the cars of the map stay", lost <= Few(was.Count, 0.03f) && fresh <= Few(was.Count, 0.05f), $"{was.Count} before, {lost} gone, {fresh} new"); Check($"{name}: they stay where they were", paused ? jump < 0.001f : jump < reach, $"{jump:0.000} m at most"); Check($"{name}: pause, speed and clock as before", same, $"{(_c.Clock - clock) * 3600:0} s on the clock since");
        Check($"{name}: nobody appears in plain sight afterwards", popped <= Few(later, 0.05f), $"{popped} in 0.6 s"); Check($"{name}: nobody stands in somebody else", twice <= 1, $"{twice} pairs");
    }

    async Task FarMap(Vector2 p)
    {
        _g.Map.On = true; Go(p, 5200); _g.Life.Clear(); await Pass(1.5); int n = _g.Life.Cars.Count(v => v.Line == null && v.Fire == null); Check("the zoomed-out map sends nobody out", _g.Map.On && !_g.Life.Priming && n == 0, $"{n} cars");
    }
    /// <summary>Down by the mouse wheel in under a second.</summary>
    async Task Wheel(Vector2 p) { float steps = MathF.Log(Num("dist", "350") / _g.Rig.Dist) / MathF.Log(0.84f), done = 0; double t = 0; while (done < steps) { await Frame(); Tend(); t += GetProcessDeltaTime(); float now = Math.Min(steps, steps * (float)t / 0.8f); _g.Rig.Zoom(now - done, Ground(p)); done = now; } _g.Rig.Focus = Ground(p); }

    List<Car> Near(Vector2 p) => _g.Life.Cars.Where(v => Drives(v) && Flat(v.Pos).DistanceTo(p) < R).ToList(); static bool Drives(Car v) => !v.Gone && !v.Off && v.Parking == 0 && v.Line == null && v.Fire == null;
    /// <summary>Cars that were not there a frame ago. They count when they appear in the picture, near the place, without coming from a parking place.</summary>
    int New(HashSet<Car> known, Vector2 p, bool city) { int n = 0; var cam = _g.Rig.Cam; foreach (var v in _g.Life.Cars) if (known.Add(v) && city && Drives(v) && Flat(v.Pos).DistanceTo(p) < R && cam.IsPositionInFrustum(v.Pos)) n++; return n; }
    /// <summary>Pairs of cars in the same spot.</summary>
    int Twice(Vector2 p) { var l = Near(p); int n = 0; for (int i = 0; i < l.Count; i++) for (int k = i + 1; k < l.Count; k++) if (l[i].Pos.DistanceTo(l[k].Pos) < 1.5f) n++; return n; }
    Vector3 Ground(Vector2 p) => new(p.X, _c.Hf.Sample(p.X, p.Y), p.Y); void Go(Vector2 p, float dist) { _g.Rig.Focus = Ground(p); _g.Rig.Dist = dist; _g.Rig.Pitch = 0.95f; _g.Rig.Yaw = 0.3f; _g.Rig.Jump(); }
    /// <summary>Letters are answered, and the city runs or stands as this part of the test wants it.</summary>
    void Tend() { while (_c.Current is { } m) _c.Answer(m, 0); if (_c.Paused != _hold) _c.Paused = _hold; }
    async Task Pass(double secs) { double t = 0; while (t < secs) { await Frame(); Tend(); if (!_hold && MathF.Abs(_c.Hour - _hour) > 0.9f) _c.SetHour(_hour); t += Math.Min(0.1, GetProcessDeltaTime()); } }
}
