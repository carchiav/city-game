using System;
using System.Collections.Generic;
using Godot;

namespace CityGame;

/// <summary>
/// Freeways further out than the streets, on High and Ultra. Their cars are sent out in a wider circle that runs ahead of a moving camera, so whoever gets there finds them driving already.
/// They have a number of cars of their own on top of what the streets may use, and FarCars draws a freeway until its cars are there: a place is never empty in between and never has both.
/// How many cars belong on a road comes from the same equations as everywhere (OnRoad); nothing here changes them.
/// Once a freeway has its cars, new ones only join it where the player cannot see that (Notice): behind the camera, beside the picture or far away, and drive into the picture from there.
/// </summary>
public partial class Life
{
    /// <summary>For tests: freeways reach as far as streets do, as in 4.4.1.</summary>
    public static bool OldFreeways;
    /// <summary>How far around the place the player looks at the cars of Life are drawn on freeways and ramps. Beyond it FarCars draws them. Negative: nobody has said yet.</summary>
    public static float FreewayReal { get; private set; } = -1;
    /// <summary>How far cars are sent out, how many of them beyond the streets, and how far from the camera VehicleRenderer still draws one.</summary>
    static (float reach, int cars, float drawn) FreewayLimits => Gfx.Preset switch { GfxPreset.High => (2300, 450, 3000), GfxPreset.Ultra => (4200, MoreFreeway > 0 ? MoreFreeway : 1400, 5500), _ => (0, 0, 0) };
    /// <summary>For tests: another number of cars beyond the streets on Ultra.</summary>
    public static int MoreFreeway;

    /// <summary>One direction of a freeway in the circle: whether its cars are there. Once they are it stays so until the road is out of the circle again.</summary>
    sealed class Filled { public int Tries, Seen; public float Since, /* since when a busy freeway has hardly any cars although it is open */ Thin; public bool Open; }
    struct Stretch { public RoadEdge E; public int Way, Goal; public float Far, Ahead, Cars, Queue; public Filled State; }
    readonly List<Stretch> _fw = new(); readonly Dictionary<int, Filled> _fwState = new(); readonly Dictionary<int, int> _fwCars = new(); List<(Trip t, float upTo)> _fwPicks = new(); readonly List<RoadEdge> _fwRoads = new(); readonly float[] _fwRings = new float[42];
    Vector2 _fwAt, _fwScanAt, _fwFrom, _fwPace; float _fwR, _fwWait, _fwAge; int _fwFor = -1, _fwNext, _fwBand, _fwTick; bool _fwCold = true, _fwOpening;

    /// <summary>For tests: how far freeways are loaded, the cars beyond the streets, and how many directions are loaded and how many of those still wait for their cars.</summary>
    public (float radius, int beyond, int roads, int waiting) FreewayState { get { int n = 0; foreach (var q in _fw) if (!q.State.Open) n++; return (_fwR, _fwBand, _fw.Count, n); } }

    /// <summary>Whether everything near the player has its cars: all streets in the circle and the freeways within 1,200 metres. Beyond that FarCars draws them.</summary>
    public bool AllThere { get { if (_lacking.Count > 0) return false; foreach (var q in _fw) if (q.Far < 1200 && !q.State.Open) return false; return true; } }

    void ForgetFreeways(Vector2 at) { _fw.Clear(); _fwState.Clear(); _fwCars.Clear(); _fwBand = 0; _fwR = _fwWait = _fwAge = 0; _fwPace = Vector2.Zero; _fwAt = _fwFrom = _fwScanAt = at; _fwCold = true; _fwOpening = false; _fwFor = -1; }

    void StepFreeways(Vector2 at, float dt, float reach, float camDist, bool near, Vector3 cam)
    {
        var (most, cap, drawn) = FreewayLimits; if (OldFreeways || most <= 0 || Empty || !_c.Counted) { ForgetFreeways(at); FreewayReal = Real; return; }
        if (camDist >= Math.Max(2600, reach * 1.8f) * 1.8f) { ForgetFreeways(at); FreewayReal = 0; return; } /* the map, or very far up */ most = Math.Max(most, reach);
        // Where the camera will be in a moment. A jump to another place has no direction.
        var step = at - _fwAt; _fwAt = at; if (step.Length() > Math.Max(300, _fwR * 0.35f)) { _fwPace = Vector2.Zero; _fwCold = true; } else _fwPace = _fwPace.Lerp(step / Math.Max(dt, 0.004f), 1 - MathF.Exp(-dt * 8));
        var lead = _fwPace * 1.2f; float far = Math.Clamp(_fwR - reach, 0, _fwR * 0.3f); if (lead.Length() > far) lead = lead.Normalized() * far; var ahead = at + lead; _fwAge += dt; _fwWait -= dt;
        if (_fwCold || _fwWait <= 0 || _fwFor != _c.RoadsVersion || _fwAge > 0.08f && ahead.DistanceTo(_fwFrom) > Math.Max(100, _fwR * 0.06f)) ScanFreeways(at, ahead, reach, most, cap);
        FillFreeways(reach, cap, cam, Opening.On ? Opening.Room : !near ? 1.5 : !_fwOpening ? 0.4 : _warm > 0 || Flies ? 1 : 2);
        // Up to the nearest freeway that still waits for its cars, and never further than cars are loaded or drawn.
        float moved = at.DistanceTo(_fwScanAt), ready = Math.Min(_fwR - at.DistanceTo(_fwFrom), drawn - camDist); _fwOpening = false;
        foreach (var q in _fw)
        {
            var s = q.State; int have = _fwCars.GetValueOrDefault(q.E.Id * 2 + q.Way); if (s.Open) { if (q.Goal < 4 || have * 3 >= q.Goal || !q.E.T.TakesMergeLane) s.Thin = 0; else if (s.Thin <= 0) s.Thin = _clock; continue; }
            // All of its cars, or nearly all when the last ones find no place: afterwards nobody may be added in plain sight.
            if (have >= q.Goal || have >= q.Goal * 0.85f && _clock - s.Since > 0.2f || s.Tries >= 8 || _clock - s.Since > 4 && (s.Tries > 0 || q.Far <= reach) /* nobody can be sent there: no reason to wait for ever. Where it was never tried, because all cars are in use, FarCars goes on drawing */) s.Open = true; else { _fwOpening = true; ready = Math.Min(ready, q.Far - moved); }
        }
        FreewayReal = Real <= 0 ? 0 : Math.Max(0, ready);
    }

    /// <summary>Which freeways and ramps lie in the circle, how many cars belong on each and how many are there. Only looks at freeways, so it can run often while the camera moves.</summary>
    void ScanFreeways(Vector2 at, Vector2 ahead, float reach, float most, int cap)
    {
        if (_fwFor != _c.RoadsVersion && _fwFor >= 0 && !_c.Touched(_fwFor, e => e.T.Fast)) _fwFor = _c.RoadsVersion; if (_fwFor != _c.RoadsVersion) { _fwFor = _c.RoadsVersion; _fwRoads.Clear(); foreach (var e in _c.Net.Edges.Values) if (e.T.Fast) _fwRoads.Add(e); }
        if (_fwCold) _fwNext = 0; _fwWait = 0.4f; _fwAge = 0; _fwFrom = ahead; _fwScanAt = at; _fwTick++; _fw.Clear(); _fwCars.Clear(); _fwBand = 0; Array.Clear(_fwRings); float hour = _c.Hour;
        foreach (var v in Cars)
        {
            if (v.Gone || v.Line != null || v.Off) continue; int i = v.Crossing && v.I + 1 < v.T.Edges.Length ? v.I + 1 : v.I; if (!_c.Net.Edges.TryGetValue(v.T.Edges[i], out var e) || !e.T.Fast) continue;
            int key = e.Id * 2 + v.T.Dirs[i]; _fwCars[key] = _fwCars.GetValueOrDefault(key) + 1; if (Flat(v.Pos).DistanceTo(at) > reach) _fwBand++;
        }
        // What lies behind a moving camera keeps its cars as long as there are enough for the way ahead: whoever turns round or stops finds them still there.
        float hold = _fwBand < cap * 0.85f ? Math.Max(reach, _fwR) : reach;
        foreach (var e in _fwRoads)
        {
            var mid = e.C.At(e.Length / 2); float half = e.Length / 2; if (mid.DistanceTo(ahead) - half > most * 1.12f && mid.DistanceTo(at) - half > hold) continue; e.C.Closest(ahead, out float l); e.C.Closest(at, out float d); if (l > most * 1.12f && d > hold) continue;
            for (int w = 0; w < (e.T.OneWay ? 1 : 2); w++)
            {
                var (moving, wait, _) = OnRoad(e, w, hour); float full = Math.Max(0, e.Length - 6) * e.T.Lanes(w) / Junctions.Room * 0.9f, cars = Math.Min(moving + wait, full); if (d > reach) _fwRings[Math.Clamp((int)(l / most * 32), 0, _fwRings.Length - 1)] += cars;
                // Rounded the same way every time, or many short ramps with a tenth of a car each would all get a whole one.
                _fw.Add(new Stretch { E = e, Way = w, Far = d, Ahead = l, Cars = cars, Queue = Math.Min(wait, full), Goal = (int)(cars + (uint)Mix(e.Id * 2 + w) % 1000 / 1000f) });
            }
        }
        // As wide as the cars last. In a city full of freeways the circle gets smaller, not emptier.
        float sum = 0; int ring = 0; while (ring < 32 && sum + _fwRings[ring] <= cap * 0.9f) sum += _fwRings[ring++]; float fits = Math.Clamp(ring / 32f * most, Math.Min(most, reach * 1.15f), most); _fwR = _fwR <= 0 || _fwCold ? fits : Mathf.Lerp(_fwR, fits, 0.35f); _fwCold = false;
        int n = 0; for (int i = 0; i < _fw.Count; i++)
        {
            var q = _fw[i]; int key = q.E.Id * 2 + q.Way; bool known = _fwState.TryGetValue(key, out var s); if (q.Far > reach && (known ? q.Ahead > _fwR * 1.12f && q.Far > hold : q.Ahead > _fwR)) continue; if (!known) _fwState[key] = s = new Filled { Since = _clock }; s.Seen = _fwTick; q.State = s; _fw[n++] = q;
            if (q.Far > reach) On(q.E.Id).Coarse = q.Far > 240 * Math.Clamp(Gfx.Reach, 1, 2.2f); // the same rule as for streets, which Scan sets
        }
        _fw.RemoveRange(n, _fw.Count - n); foreach (var (key, s) in _fwState) if (s.Seen != _fwTick) _fwState.Remove(key); _fw.Sort((a, b) => a.Far.CompareTo(b.Far));
    }

    /// <summary>Sends cars to the freeways beyond the streets, the nearest first, for at most this many milliseconds. Where the player could see one appear, only as long as FarCars still draws that road.</summary>
    void FillFreeways(float reach, int cap, Vector3 cam, double most)
    {
        if (_fw.Count == 0) return; long began = System.Diagnostics.Stopwatch.GetTimestamp(); if (_fwNext > 1 << 20) _fwNext = 0;
        for (int i = 0; i < _fw.Count && _fwBand < cap; i++)
        {
            var q = _fw[_fwNext++ % _fw.Count]; if (q.Far <= reach || q.Ahead > _fwR * 1.12f) continue; /* Spawn and SpawnFast look after the near ones, and those behind only keep what they have */ var e = q.E; int key = e.Id * 2 + q.Way; if (_fwCars.GetValueOrDefault(key) >= q.Goal || !_c.Net.Edges.ContainsKey(e.Id) || Closed(e, q.Way)) continue;
            if (!Gather(e, q.Way)) { if (!_seeking) q.State.Tries = 99; continue; }
            for (int k = 0; k < 8 && _fwBand < cap && _fwCars.GetValueOrDefault(key) < q.Goal && (k == 0 || System.Diagnostics.Stopwatch.GetElapsedTime(began).TotalMilliseconds < most) /* the way of one car through a county has hundreds of streets */; k++) { if (!AddCar(e, q.Way, _c.Traffic.CarTrips, false, false, q.Queue, !q.State.Open, Gathered())) { if (!_seeking) q.State.Tries++; break; } _fwBand++; }
            if (System.Diagnostics.Stopwatch.GetElapsedTime(began).TotalMilliseconds > most) break;
        }
    }

    // ------------------------------------------------------------ who may see a car appear

    /// <summary>Nearer than this nobody appears in the picture; a car is about five pixels long there. While a freeway has hardly any cars: nearer than ThinSight. Seconds in which a car thins in where one may be seen appearing.</summary>
    const float PlainSight = 1500, ThinSight = 250, FadeIn = 0.6f;
    ViewCull _eye; Vector3 _eyeAt; bool _eyeOn; readonly Dictionary<Car, float> _fwNew = new(); readonly Dictionary<int, float> _fwMet = new(); readonly List<(float s, byte paint)> _spots = new();
    /// <summary>Once a frame, before anybody is sent out. Under the web map nobody sees anything.</summary>
    void LookOut(Vector3 cam) { _eyeOn = !_unseen && !Opening.On /* nor behind the loading screen */ && GetViewport()?.GetCamera3D() != null; if (_eyeOn) _eye = ViewCull.From(this); _eyeAt = cam; if (_fwNew.Count > 0) foreach (var (v, born) in _fwNew) if (v.Gone || _clock - born >= FadeIn) _fwNew.Remove(v); }
    /// <summary>How much of a car that has just been sent out is still missing: 1 all of it, 0 nothing.</summary>
    float Arriving(Car v) => _fwNew.Count > 0 && _fwNew.TryGetValue(v, out float born) ? Math.Clamp(1 - (_clock - born) / FadeIn, 0, 1) : 0;
    /// <summary>For tests: whether this car thins in at the moment instead of being there at once.</summary>
    public bool ThinsIn(Car v) => _fwNew.ContainsKey(v);
    /// <summary>Whether FarCars draws this place of a freeway, so that a car of Life there stays unseen until its road is ready.</summary>
    bool Covered(RoadEdge e, int way, Vector3 p) => FarCars.On && (!_fwState.TryGetValue(e.Id * 2 + way, out var s) || !s.Open || Flat(p).DistanceTo(_drawAt) > FreewayReal);
    /// <summary>What the player would see if a car appeared at this place of a freeway: 0 nothing, 1 something small far away, or on a road that is only being filled: then it thins in, 2 a car out of nowhere. The camera may be anywhere, so this asks for the place itself and not for the road, which can be a kilometre long.</summary>
    int Notice(RoadEdge e, int way, Vector3 p)
    {
        if (!_eyeOn || !_eye.Sees(p, 30) /* p is in the middle of the road: the outer lane and a long truck reach further */ || Covered(e, way, p)) return 0; float d = p.DistanceTo(_eyeAt); int key = e.Id * 2 + way;
        if (FarCars.On) return d < (_fwState[key].Thin > 0 && _clock - _fwState[key].Thin > 4 ? ThinSight : PlainSight) ? 2 : 1;
        return d < PlainSight && _fwMet.TryGetValue(key, out float met) && _clock - met > 3 ? 2 : 1; // Low and Medium: nothing else draws a road that has just come near, so it gets a moment to fill
    }
    /// <summary>Whether all of this road lies in plain sight and has its cars: nobody may be put on it.</summary>
    bool Closed(RoadEdge e, int way) { if (!_eyeOn) return false; int n = Math.Clamp((int)(e.Length / 50) + 1, 2, 16); for (int i = 0; i <= n; i++) if (Notice(e, way, e.Pos(e.Length * i / n)) < 2) return false; return true; }
    /// <summary>A place on this stretch where nobody sees a car appear: the one given, or another one, at last the very beginning. False if there is none.</summary>
    bool Unseen(RoadEdge e, int way, float s0, float s1, ref float s) { for (int i = 0; ; i++) { if (Notice(e, way, Place(e, way, s, 0, out _)) < 2) return true; if (i >= 4) return false; s = i == 3 ? s0 : Mathf.Lerp(s0, s1, (float)_r.NextDouble()); } }
    /// <summary>A free place on this lane where FarCars draws a car right now: when Life takes the road over, a car stands where one was, in the same paint, instead of everybody jumping.</summary>
    bool SameSpot(RoadEdge e, int way, int lane, float s0, float s1, float half, out float s, out byte paint)
    {
        s = 0; paint = 255; if (lane < 0) return false; FarCars.Spots(e, way, lane, _c.Hour, _spots); var l = Queue(e.Id, way, lane); foreach (var (at, p) in _spots) { if (at < s0 || at > s1) continue; bool free = true; foreach (var o in l) if (o.Tail - Gap < at + half && o.Nose + Gap > at - half) { free = false; break; } if (free) { s = at; paint = p; return true; } } return false;
    }
    /// <summary>Which freeways have come near, for the presets without FarCars.</summary>
    void MeetFreeways() { if (FarCars.On) { _fwMet.Clear(); return; } var seen = new HashSet<int>(); foreach (int i in _fast) { int key = _near[i].E.Id * 2 + _near[i].Way; seen.Add(key); _fwMet.TryAdd(key, _clock); } foreach (int key in _fwMet.Keys) if (!seen.Contains(key)) _fwMet.Remove(key); }

    /// <summary>Everybody who drives along this side of a road at this hour, weighed as PickTrip does. A freeway has thousands of them: looked through once for several cars instead of once for each.</summary>
    bool Gather(RoadEdge e, int way) { _seeking = false; if (!_c.Traffic.CarTrips.TryGetValue(e.Id, out var l)) return false; _fwPicks = Choice(l, e.Id * 2 + way, 0, t => { for (int k = 0; k < t.Edges.Length; k++) if (t.Edges[k] == e.Id && t.Dirs[k] == way) return true; return false; }); return _fwPicks.Count > 0; }
    /// <summary>A few hundred of the trips over a road, weighed for this hour: looked through every few seconds and not for each car. In a very big city tens of thousands drive on one piece of freeway. "kind" says what they were asked for.</summary>
    List<(Trip t, float upTo)> Choice(List<Trip> all, int key, int kind, Func<Trip, bool> ok)
    {
        if (!_choices.TryGetValue((key, kind), out var c) || c.Of != all || c.Done && (_clock < c.At || _clock - c.At >= (c.Whole ? 30 : 6)))
        {
            if (c == null) { if (_choices.Count > 4000) _choices.Clear(); _choices[(key, kind)] = c = new(); }
            c.Of = all; c.L.Clear(); c.Sum = 0; c.Done = c.Whole = false; c.Step = Math.Max(1, all.Count / (Some * 2)); c.Round = 0; c.First = c.Step > 1 ? _r.Next(c.Step) : 0; c.Next = c.First; c.Hop = 1; if (c.Step > 2) for (c.Hop = Math.Max(1, (int)(c.Step * 0.618f)); Common(c.Hop, c.Step) > 1; c.Hop++) { }
        }
        if (!c.Done)
        {
            // From a long list every n-th first, beginning anywhere. That does for whoever asks for something common. Who asks for something rare gets eight times as many looked through, and the whole list only if that finds hardly anybody.
            // A long search goes on in the next frame where it stopped in this one, and nobody waits for it.
            ulong frame = Engine.GetProcessFrames(); if (frame != _choosingIn) { _choosingIn = frame; _choosing = 0; } double most = Opening.On ? Opening.Room : _c.Net.Edges.Count < City.BigFrom ? 1000 /* short searches there, and a flight over the city needs its cars at once */ : _warm > 0 ? Math.Max(3, _fillMs * 0.6) : 2.5; long began = System.Diagnostics.Stopwatch.GetTimestamp(); double Spent() => System.Diagnostics.Stopwatch.GetElapsedTime(began).TotalMilliseconds;
            float h = _c.Hour, a = Junctions.At(Junctions.Out, h), b = Junctions.At(Junctions.Home, h), o = Junctions.At(Junctions.Other, h), f = Junctions.At(Junctions.Lorry, h);
            for (int n = 1; !c.Done; n++)
            {
                if (n % 32 == 0 && _choosing + Spent() > most || n == 1 && _choosing > most) break;
                if (c.Next < all.Count) { var t = all[c.Next]; if (ok(t)) { c.Sum += Likely(t, a, b, o, f); c.L.Add((t, c.Sum)); } c.Next += c.Step; if (c.Next < all.Count) continue; }
                c.Round++; if (c.Round >= c.Step) { c.Done = true; c.Whole = c.Step > 1; } else if (c.Round == 1 && c.L.Count >= 40) c.Done = true; else if (c.Round == 8 && c.L.Count >= 5) c.Done = c.Whole = true; /* that takes long, so it is kept for longer */ else c.Next = (int)((c.First + (long)c.Round * c.Hop) % c.Step);
                if (c.Done) c.At = _clock;
            }
            _choosing += Spent();
        }
        _seeking = !c.Done && c.L.Count == 0; return c.L;
    }
    static int Common(int a, int b) { while (b != 0) (a, b) = (b, a % b); return a; }
    const int Some = 300; ulong _choosingIn; double _choosing; /* true: nobody found so far, but the search goes on in the next frame */ bool _seeking;
    sealed class Sought { public object Of; public readonly List<(Trip t, float upTo)> L = new(); public float At, Sum; public int Step, Round, First, Hop, Next; public bool Done, Whole; }
    readonly Dictionary<(int, int), Sought> _choices = new();
    Trip PickAt(List<Trip> all, int key, int kind, Func<Trip, bool> ok) { var l = Choice(all, key, kind, ok); return l.Count == 0 ? null : OneOf(l); }
    Trip Gathered() => OneOf(_fwPicks); Trip OneOf(List<(Trip t, float upTo)> l) { float u = (float)_r.NextDouble() * l[^1].upTo; int lo = 0, hi = l.Count - 1; while (lo < hi) { int m = (lo + hi) / 2; if (l[m].upTo < u) lo = m + 1; else hi = m; } return l[lo].t; }

    /// <summary>A car has just been sent out on this road.</summary>
    void Sent(RoadEdge e, int way) { if (e.T.Fast) { int key = e.Id * 2 + way; _fwCars[key] = _fwCars.GetValueOrDefault(key) + 1; } }
    /// <summary>A freeway near by could not take another car just now.</summary>
    void NoPlace(RoadEdge e, int way) { if (!_seeking && _fwState.TryGetValue(e.Id * 2 + way, out var s)) s.Tries++; }
    /// <summary>Whether a car is on a freeway that is loaded, or on its way over a junction into or out of one: then it stays, however far the streets reach.</summary>
    bool Kept(Car v) => _fwR > 0 && v.Line == null && !v.Off && (_fwState.ContainsKey(v.Edge * 2 + v.Way) || v.Crossing && v.I + 1 < v.T.Edges.Length && _fwState.ContainsKey(v.T.Edges[v.I + 1] * 2 + v.T.Dirs[v.I + 1]));
    /// <summary>Whether this car is drawn by Life or its road by FarCars: streets as far as Real, freeways and ramps as far as FreewayReal.</summary>
    public bool InPicture(Car v)
    {
        float d = Flat(v.Pos).DistanceTo(_drawAt); if (d <= Math.Min(Real, FreewayReal)) return true; if (d <= _lineReach && (v.Line != null || v.Fire != null || v.Urgent)) return true; /* nobody else draws a bus or an engine while the streets around it still wait for their cars */ if (d > Math.Max(Real, FreewayReal)) return false; return d <= (_c.Net.Edges.TryGetValue(v.Edge, out var e) && e.T.Fast ? FreewayReal : Real);
    }
}
