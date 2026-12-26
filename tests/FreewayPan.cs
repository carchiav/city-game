using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>
/// Moves the camera to a busy freeway of a saved city and counts the cars that are there when it arrives: sideways over the city, along the freeway, and at once from far away with nothing prepared (cold).
/// Each way is flown twice over the same places in the same number of frames, first with freeways as far as streets (Life.OldFreeways, as in 4.4.1), then as they are now. Streets are counted as a control.
/// --city file, --hour 17, --preset 3 (2 is High), --speed 1500 (metres a second), --dist 500 (height), --far 2600 (length of the way), --ways side,along,cold
/// #183, run by itself: --ways still,close. Looks at the freeway from near by, once without moving and once gliding along it, and counts the cars that appear in the picture although the freeway has its cars already. --close 220 (height), --glide 90 (metres a second), --secs 8
/// </summary>
public partial class FreewayPan : Node3D
{
    Game _g; City _c; int _bad; float _hour; const float R = 300; SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); static float Num(string k, string d) => float.Parse(ShotRig.Arg(k, d), System.Globalization.CultureInfo.InvariantCulture);
    void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    /// <summary>Share of the cars that belong on the freeway at the moment of arrival, frames until half of them are there (-1 never), share a second later, the lowest share on the way, frames in which neither Life nor FarCars showed the freeway, share on streets, how far streets are drawn, cars and those driving through, and milliseconds.</summary>
    record struct Got(float First, int Half, float Second, float Least, int Bare, float Streets, float Real, int Cars, int Through, float Want, double Mean, double Slow, double Own, double OwnWorst, double Frame);

    public override async void _Ready() { try { await All(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } finally { Life.OldFreeways = false; } GD.Print(_bad == 0 ? "FREEWAY PAN GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }

    async Task All()
    {
        string file = ShotRig.Arg("city"); if (file == "") { Check("a city to fly over", false, "--city file"); return; }
        Engine.MaxFps = 60; Game.TestCity = () => SaveGame.Load(file); _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); _c = _g.City; Calm(); Gfx.Set((GfxPreset)(int)Num("preset", "3"));
        _hour = Num("hour", "17"); _c.SetHour(_hour); _c.Paused = false; _c.Speed = 1; for (int i = 0; i < 4000 && !_c.Counted; i++) await Frame(); _c.WarmUp(); await Wait(60); GD.Print($"{_c.Name}: {_c.Population:N0} people, hour {_c.Hour:0.0}, {Gfx.Preset}"); Check("this preset has a freeway circle", FarCars.On, "only High and Ultra");
        // Busy, but not standing, and with enough freeway behind it to fly along.
        float far = Num("far", "2600"); List<Vector2> road = null; float best = 0; foreach (var e in _c.Net.Edges.Values.Where(e => e.T.TakesMergeLane && e.Length > 60)) { var (go, wait, _) = Life.OnRoad(e, 0, _c.Hour); if (wait > 0.3f * go + 1 || go / e.Length <= best) continue; var l = Along(e, far); if (Long(l) < far * 0.6f) continue; best = go / e.Length; road = l; }
        if (road == null) { Check("a busy freeway that moves and goes on for a while", false, "none at this hour"); return; }
        var end = road[^1]; var dir = (road[^1] - road[^2]).Normalized(); var side = new Vector2(-dir.Y, dir.X); if (!Inside(end + side * far)) side = -side; if (!Inside(end + side * far)) GD.Print("--   the way from the side begins at the edge of the map");
        foreach (string way in ShotRig.Arg("ways", "side,along,cold").Split(','))
        {
            if (way is "still" or "close") { await Pops(road, way); continue; }
            var path = way == "along" ? road : new List<Vector2> { Clamp(end + side * far), end }; var was = await Fly(path, way == "cold", true); var now = await Fly(path, way == "cold", false); GD.Print($"-- {way}, {Long(path):0} m to {end.Round()}");
            foreach (var (n, g) in new[] { ("before", was), ("now", now) }) GD.Print($"     {n,-6}: on arrival {g.First:P0} of {g.Want:0} cars, half of them after {(g.Half < 0 ? "never" : $"{g.Half / 60f:0.00} s")}, a second later {g.Second:P0}; least on the way {g.Least:P0}; bare for {g.Bare} frames; {g.Cars} cars on freeways, {g.Through} only drive through; streets {g.Streets:P0} up to {g.Real:0} m; Life {g.Mean:0.0} ms a frame, 99% {g.Slow:0.0}, freeways {g.Own:0.00} ms, worst {g.OwnWorst:0.0}; worst frame {g.Frame:0} ms");
            if (now.Want < 6) { GD.Print("--   too few cars here to judge"); continue; }
            if (way != "cold") { Check($"{way}: the freeway is full on arrival", now.First >= 0.6f, $"{now.First:P0}, before {was.First:P0}"); Check($"{way}: cars all along the way", now.Least >= Math.Min(0.4f, was.Least), $"{now.Least:P0}, before {was.Least:P0}"); }
            Check($"{way}: half of the cars within {(way == "cold" ? "0.5" : "0.1")} s", now.Half >= 0 && now.Half <= (way == "cold" ? 30 : 6), $"{now.Half} frames, before {was.Half}"); Check($"{way}: never without cars of either kind", now.Bare <= Math.Min(was.Bare, 3), $"{now.Bare} frames, before {was.Bare}");
            Check($"{way}: streets as before", now.Streets >= was.Streets - 0.15f && now.Real >= was.Real * 0.9f, $"{now.Streets:P0} up to {now.Real:0} m, before {was.Streets:P0} up to {was.Real:0} m"); if (was.Through > 2) Check($"{way}: traffic that only drives through is there", now.Through > 0, $"{now.Through} of {now.Cars}, before {was.Through} of {was.Cars}");
            Check($"{way}: time a frame", now.Own < 2.5 && now.OwnWorst < 10 && now.Mean < was.Mean + 4, $"freeways {now.Own:0.00} ms, worst {now.OwnWorst:0.0}; Life {now.Mean:0.0}, before {was.Mean:0.0}");
        }
    }

    async Task<Got> Fly(List<Vector2> path, bool cold, bool old)
    {
        Life.OldFreeways = old; float all = Long(path), speed = Num("speed", "1500"); int frames = Math.Max(1, (int)(all / speed * 60)); var end = path[^1]; var start = cold ? Clamp(end + (path[0] - end).Normalized() * 7000) : path[0]; var g = new Got { Half = -1, Least = 9 };
        Look(start); _g.Life.Clear(); await Wait(cold ? 30 : 180); if (cold) _g.Life.Clear(); var life = new List<double>(); var own = new List<double>(); var clock = Stopwatch.StartNew(); double was = 0;
        async Task Next()
        {
            double before = Total(), mine = Life.Laps[11]; await Frame(); Calm(); life.Add(Total() - before); own.Add(Life.Laps[11] - mine); double t = clock.Elapsed.TotalSeconds; g.Frame = Math.Max(g.Frame, (t - was) * 1000); was = t;
        }
        if (!cold) for (int i = 1; i <= frames; i++) { var at = On(path, all * i / frames); Look(at); await Next(); if (i % 6 == 0 && i < frames) { var (have, want, bare) = Here(at); if (want >= 6) g.Least = Math.Min(g.Least, have / want); if (bare) g.Bare++; } }
        else { Look(end); await Next(); }
        if (g.Least > 8) g.Least = 0;
        for (int i = 0; i <= 60; i++) { var (have, want, bare) = Here(end); float share = have / Math.Max(1, want); if (i == 0) { g.First = share; g.Want = want; } if (g.Half < 0 && share >= 0.5f) g.Half = i; if (bare) g.Bare++; g.Second = share; await Next(); }
        life.Sort(); own.Sort(); g.Mean = life.Average(); g.Slow = life[(int)(life.Count * 0.99f)]; g.Own = own.Average(); g.OwnWorst = own[^1];
        await Wait(120); var streets = _g.Life.Wanted(end, 600).Where(q => !q.e.T.Fast).ToList(); g.Streets = streets.Sum(q => q.have) / Math.Max(1, streets.Sum(q => q.want)); g.Real = _g.Life.Real; foreach (var v in _g.Life.Cars) if (!v.Gone && v.Line == null && _c.Net.Edges.TryGetValue(v.Edge, out var e) && e.T.Fast) { g.Cars++; if (v.T.Through) g.Through++; }
        return g;
    }

    /// <summary>Cars that appeared on a freeway in the picture within 1500 m of the camera: at once, thinning in, and how near the nearest was; cars that came in at the edge of the map there; cars that were there but only now drawn; the nearest that Life left freeways to FarCars; the share of the cars that belong here, on average and at the least; the share on streets; milliseconds of Life a frame, 99%, and those for new cars and freeways.</summary>
    record struct Seen(int Hard, int Soft, float Nearest, int Gates, int Swaps, float Ring, float Share, float Least, float Streets, double Mean, double Slow, double Own);

    async Task Pops(List<Vector2> road, string way)
    {
        var was = await Watch(road, way == "close", true); var now = await Watch(road, way == "close", false); float secs = Num("secs", "8"); GD.Print($"-- {way}, {secs:0} s from {Num("close", "220"):0} m");
        foreach (var (n, g) in new[] { ("before", was), ("now", now) }) GD.Print($"     {n,-6}: {g.Hard} cars appeared at once ({g.Hard / secs:0.0} a second{(g.Hard > 0 ? $", the nearest {g.Nearest:0} m away" : "")}), {g.Soft} thinned in, {g.Gates} came in at the edge of the map, {g.Swaps} taken over from FarCars, which begin {g.Ring:0} m away; {g.Share:P0} of the cars that belong here, least {g.Least:P0}; streets {g.Streets:P0}; Life {g.Mean:0.0} ms a frame, 99% {g.Slow:0.0}, new cars and freeways {g.Own:0.00}");
        Check($"{way}: nobody appears out of nowhere", now.Hard == 0, $"{now.Hard}, before {was.Hard}"); Check($"{way}: hardly anybody thins in", now.Soft <= secs / 2, $"{now.Soft}"); if (now.Ring > 1500) Check($"{way}: no change of cars in plain sight", now.Swaps == 0, $"{now.Swaps}, before {was.Swaps}"); else GD.Print($"--   {way}: so many freeways here that FarCars begin in plain sight, {now.Ring:0} m away: {now.Swaps} cars taken over there, before {was.Swaps}");
        Check($"{way}: as many cars as belong there", now.Share >= Math.Min(0.75f, was.Share - 0.1f) && now.Least >= Math.Min(0.4f, was.Least - 0.1f), $"{now.Share:P0}, least {now.Least:P0}; before {was.Share:P0}, least {was.Least:P0}"); Check($"{way}: streets as before", now.Streets >= was.Streets - 0.15f, $"{now.Streets:P0}, before {was.Streets:P0}"); Check($"{way}: time a frame", now.Mean < was.Mean + 3 && now.Own < was.Own + 2, $"Life {now.Mean:0.0}, before {was.Mean:0.0}; new cars and freeways {now.Own:0.00}, before {was.Own:0.00}");
    }

    async Task<Seen> Watch(List<Vector2> road, bool glide, bool old)
    {
        Life.OldFreeways = old; float all = Long(road), dist = Num("close", "220"), from = glide ? Math.Max(0, all - Num("glide", "90") * Num("secs", "8")) : all; int frames = Math.Max(1, (int)(Num("secs", "8") * 60)); var g = new Seen { Nearest = 1e9f, Ring = 1e9f, Least = 9 }; Look(On(road, from), dist); _g.Life.Clear(); await Wait(240); // four seconds: long enough for every freeway around to have its cars
        var known = new HashSet<Car>(_g.Life.Cars); var drawn = new HashSet<Car>(_g.Life.Cars.Where(_g.Life.InPicture)); var life = new List<double>(); double own = 0; float share = 0; int looks = 0;
        for (int i = 1; i <= frames; i++)
        {
            var at = On(road, Mathf.Lerp(from, all, i / (float)frames)); if (glide) Look(at, dist); double before = Total(), mine = Life.Laps[0] + Life.Laps[11]; await Frame(); Calm(); life.Add(Total() - before); own += Life.Laps[0] + Life.Laps[11] - mine; g.Ring = Math.Min(g.Ring, Life.FreewayReal); var cam = _g.Rig.Cam; var eye = cam.GlobalPosition;
            foreach (var v in _g.Life.Cars)
            {
                bool fresh = known.Add(v), shown = _g.Life.InPicture(v); if (!shown) { drawn.Remove(v); continue; } bool taken = drawn.Add(v) && !fresh; if (!fresh && !taken || v.Gone || v.Line != null || !_c.Net.Edges.TryGetValue(v.Edge, out var e) || !e.T.Fast) continue;
                float d = v.Pos.DistanceTo(eye); if (d > 1500 || !cam.IsPositionInFrustum(v.Pos)) continue; if (taken) { if (v.I == 0 || v.S > 60 || _c.Net.Edges.TryGetValue(v.T.Edges[v.I - 1], out var from1) && from1.T.Fast) g.Swaps++; continue; } // not those who just drove up from a street further out than streets are drawn if (v.I == 0 && v.T.From == 0 && (v.Way == 0 ? e.A : e.B).Outside) { g.Gates++; continue; }
                if (_g.Life.ThinsIn(v)) g.Soft++; else { g.Hard++; g.Nearest = Math.Min(g.Nearest, d); }
            }
            if (i % 10 == 0) { var (have, want, _) = Here(at); if (want >= 6) { share += have / want; looks++; g.Least = Math.Min(g.Least, have / want); } }
        }
        life.Sort(); g.Share = share / Math.Max(1, looks); if (g.Least > 8) g.Least = 0; g.Mean = life.Average(); g.Slow = life[(int)(life.Count * 0.99f)]; g.Own = own / frames; var streets = _g.Life.Wanted(road[^1], 600).Where(q => !q.e.T.Fast).ToList(); g.Streets = streets.Sum(q => q.have) / Math.Max(1, streets.Sum(q => q.want)); return g;
    }

    /// <summary>Cars of Life in the picture on the freeways around a place, how many the equations put there, and whether FarCars has let go of the nearest piece although hardly any car of Life is on it.</summary>
    (int have, float want, bool bare) Here(Vector2 at)
    {
        var near = new Dictionary<int, float>(); float want = 0, close = 1e9f; int first = 0; foreach (var e in _c.Net.EdgesIn(new Rect2(at, Vector2.Zero).Grow(R))) if (e.T.TakesMergeLane && e.C.At(e.Length / 2).DistanceTo(at) < R)
            {
                float w = 0; for (int k = 0; k < (e.T.OneWay ? 1 : 2); k++) { var (go, wait, _) = Life.OnRoad(e, k, _c.Hour); w += Math.Min(go + wait, Math.Max(0, e.Length - 6) * e.T.Lanes(k) / Junctions.Room * 0.9f); } near[e.Id] = w; want += w; e.C.Closest(at, out float d); if (w >= 3 && d < close) { close = d; first = e.Id; }
            }
        int have = 0, there = 0; foreach (var v in _g.Life.Cars) if (!v.Gone && v.Line == null && near.ContainsKey(v.Edge) && _g.Life.InPicture(v)) { have++; if (v.Edge == first) there++; }
        return (have, want, first != 0 && close < Life.FreewayReal && there < near[first] * 0.3f);
    }

    static double Total() { double s = 0; for (int i = 0; i < Life.Laps.Length; i++) if (i != 8) s += Life.Laps[i]; return s; }
    void Look(Vector2 p, float dist = 0) { _g.Rig.Focus = new Vector3(p.X, _c.Hf.Sample(p.X, p.Y), p.Y); _g.Rig.Dist = dist > 0 ? dist : Num("dist", "500"); _g.Rig.Pitch = 0.8f; _g.Rig.Yaw = 0.3f; _g.Rig.Jump(); }
    void Calm() { while (_c.Current is { } m) _c.Answer(m, 0); if (_c.Paused) _c.Paused = false; if (MathF.Abs(_c.Hour - _hour) > 0.9f) _c.SetHour(_hour); }
    async Task Wait(int frames) { for (int i = 0; i < frames; i++) { await Frame(); Calm(); } }
    static bool Inside(Vector2 p) => p.X > 200 && p.Y > 200 && p.X < W.Size - 200 && p.Y < W.Size - 200;
    static Vector2 Clamp(Vector2 p) => new(Math.Clamp(p.X, 200, W.Size - 200), Math.Clamp(p.Y, 200, W.Size - 200));
    static float Long(List<Vector2> l) { float s = 0; for (int i = 1; i < l.Count; i++) s += l[i].DistanceTo(l[i - 1]); return s; }
    static Vector2 On(List<Vector2> l, float s) { for (int i = 1; i < l.Count; i++) { float d = l[i].DistanceTo(l[i - 1]); if (s <= d && d > 0) return l[i - 1].Lerp(l[i], s / d); s -= d; } return l[^1]; }
    /// <summary>The freeway that leads up to this piece, from up to "far" metres back, as points in the direction of the traffic.</summary>
    static List<Vector2> Along(RoadEdge e, float far)
    {
        var l = new List<Vector2> { e.C.At(e.Length / 2), e.C.At(0) }; var seen = new HashSet<int> { e.Id }; float s = e.Length / 2; var at = e.A; var dir = -e.C.Dir(0); while (s < far)
        {
            RoadEdge next = null; float best = 0.7f; foreach (var x in at.Edges) { if (!x.T.TakesMergeLane || seen.Contains(x.Id) || x.T.OneWay && x.B != at) continue; float k = dir.Dot(x.B == at ? -x.C.Dir(x.Length) : x.C.Dir(0)); if (k > best) { best = k; next = x; } }
            if (next == null) break; seen.Add(next.Id); bool back = next.B == at; for (int i = 1; i <= 4; i++) l.Add(next.C.At(back ? next.Length * (1 - i / 4f) : next.Length * i / 4f)); s += next.Length; dir = back ? -next.C.Dir(0) : next.C.Dir(next.Length); at = back ? next.A : next.B;
        }
        l.Reverse(); return l;
    }
}
