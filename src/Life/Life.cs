using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Someone or something moving that the player can click.</summary>
public abstract class Actor
{
    public Person P; public Trip T; public Vector3 Pos, Dir = Vector3.Forward; public bool Gone;
    /// <summary>What is left of the way, for the line on the ground.</summary>
    public abstract void Ahead(City c, List<Vector3> pts);
}

public sealed class Walker : Actor
{
    public Vector3[] Pts; public float[] Cum; public (int seg, int node, int leg)[] Cross; public float S, V, Pace, Phase, Wait; public int Seg; public bool Phone; /* below the street: the station, its platform (0 right of the track, 1 left), 1 waiting for the train, 2 getting in */ public Building House; public int Side = -1, Stage; public bool Deep;
    /* a step to the side for a car that wants to get past, and how far they have gone */ internal Vector3 Room, Stepped; public float Total => Cum[^1];
    public override void Ahead(City c, List<Vector3> l) { l.Add(Pos); for (int i = Seg + 1; i < Pts.Length; i++) l.Add(Pts[i]); }
}

/// <summary>
/// Everything that moves. The simulation has no individual people; this layer replays trips that its traffic equations
/// produced, so a car or a person is only ever on a road, and with a goal, that the numbers put them on.
/// </summary>
public partial class Life : Node3D
{
    City _c; PedRenderer _pr; VehicleRenderer _vr; readonly Random _r = new(77);
    public readonly List<Walker> Walkers = new(); public readonly List<Car> Cars = new(); readonly List<Car> _urgent = new();
    PedInst[] _pi = new PedInst[256]; VehicleInst[] _vi = new VehicleInst[512];
    readonly Dictionary<(int, int), List<(float x, int go, float y, float k)>> _onCross = new(); float _clock; int _roads = -1; float _warm = 2, _scan, _parkScan; Vector2 _warmAt;
    /// <summary>One direction of one road near the camera: how many cars the equations put on it, and how many of them stand in the queue at its end.</summary>
    struct Need { public RoadEdge E; public int Way; public float Far, Cars, Queue, Walk, Bus, /* on average waiting for a green light, on top of Cars */ Light; } readonly List<Need> _near = new(); readonly Dictionary<int, (int c0, int c1, int w, int b)> _count = new();
    // The person the player picked, also while they are indoors.
    public Actor Selected { get; private set; } public Person Who { get; private set; } public Building Inside { get; private set; } float _indoors; Purpose _lastWhy;
    public bool Following; public event Action SelectionChanged;

    public YardView Yards;
    public void Init(City c, PedRenderer p, VehicleRenderer v, RailRenderer r = null) { _c = c; _pr = p; _vr = v; _rr = r; _c.Shakes += Rumble; }
    public void Clear() { Walkers.Clear(); ClearOutside(); Cars.Clear(); _on.Clear(); _inside.Clear(); _manoeuvre.Clear(); _lots.Clear(); _lotBusy.Clear(); _bays.Clear(); _standing.Clear(); _stood.Clear(); _recall.Clear(); Select(null); _warm = 2; _roads = -1; _calling.Clear(); _coming.Clear(); _filled.Clear(); _fill.Clear(); _ways.Clear(); _fwNew.Clear(); _fwMet.Clear(); ForgetFreeways(Vector2.Zero); ForgetStreets(); }
    static (int cars, int peds, float reach, float feet) Limits => Gfx.Preset switch { GfxPreset.Low => (110, 90, 420, 170), GfxPreset.Medium => (210, 180, 620, 240), GfxPreset.High => (900, 800, 1300, 420), _ => (2800, 4000, 2600, 1100) }; public static double StepMs, StepWorst;

    // ------------------------------------------------------------ frame

    /// <summary>How far around the place the player looks at these cars are drawn. Beyond it, and from high above everywhere, FarCars takes over.</summary>
    public float Real { get; private set; } /// <summary>Seconds that traffic moved on in the last frame.</summary>
    public float Moved { get; private set; }
    /// <summary>The web map covers the streets. Zoomed in to less than PrimeOn metres they are filled behind it, as if it were not there, and the cars drive on: whoever closes the map finds them where they are.
    /// From further up (PrimeOff, so that it does not flip back and forth) nothing is prepared. Nobody sees a car appear there, so it may appear anywhere, and it may take twice as long: less work in each frame.</summary>
    const float PrimeOn = 1400, PrimeOff = 1700; bool _unseen, _prime; double _fillMs = 8;
    /// <summary>For tests: whether the streets are being filled behind the map right now.</summary>
    public bool Priming => _unseen && !_away;

    public void Step(float dt, Vector3 focus, Vector3 cam, float camDist, float night, bool map = false)
    {
        bool back = _unseen && !map; _unseen = map; if (!map) _prime = true; else if (Who == null && !(_prime = camDist < (_prime ? PrimeOff : PrimeOn))) camDist = 1e5f;
        long t0 = System.Diagnostics.Stopwatch.GetTimestamp(); var (maxCars, maxPeds, reach, feet) = Limits; if (FarCars.On) reach = Math.Min(reach, _fits); var at = new Vector2(focus.X, focus.Z); var ahead = LeadOf(at, dt, reach);
        if (_roads != _c.RoadsVersion) using (City.Lapse("life after an edit")) { SeeEdits(); _roads = _c.RoadsVersion; DropLost(); Recount(); _tour.Clear(); _parkScan = 0; }
        if (at.DistanceTo(_warmAt) > reach * 0.45f) { _warm = 1; _warmAt = at; _parkScan = 0; _scan = 0; _fastAt = 0; /* the nearest freeways first */ }
        dt = Math.Min(dt, 0.1f); float move = StepOf(_c, dt); bool near = camDist < Math.Max(2600, reach * 1.8f);
        // On the zoomed-out map and from far up nobody is sent out, and those on their way arrive one by one: whoever looks at the streets again finds them filled at once, with the jams that are there.
        // The same in the first seconds after a city opens, until the routes are counted: before that nobody knows who drives where.
        bool blank = near && !_c.Counted; if (!near || blank) _warm = 1; else { if (_away) { _scan = 0; _parkScan = 0; } _warm -= Math.Min(dt, 0.02f) * (map ? 0.5f : 1); } _away = !near || blank; _clock += dt; Moved = move; Real = !FarCars.On ? 1e9f : camDist < (Gfx.Preset == GfxPreset.Ultra ? 2600 : 1700) ? reach : 0; _drawAt = at; _fillMs = Opening.On ? Opening.Room : map ? 4 : back && Real > 0 ? 24 /* the map was closed before the streets were full: the nearest cars come at once, while its last picture still covers them */ : Flies ? 3.5 /* the camera is on its way and FarCars draws what is not there yet: smooth pictures come first, the streets are filled where it stops */ : 8;
        _lineReach = Real > 0 ? reach : 0; if (_away || Empty) ForgetStreets();
        long t1 = t0, held = City.Weighed == null ? 0 : GC.GetAllocatedBytesForCurrentThread(); void Lap(int k) { long t = System.Diagnostics.Stopwatch.GetTimestamp(); double ms = (t - t1) * 1000.0 / System.Diagnostics.Stopwatch.Frequency; Laps[k] += ms; City.Timed?.Invoke(LapNames[k], ms); if (City.Weighed != null) { long now = GC.GetAllocatedBytesForCurrentThread(); City.Weighed(LapNames[k], now - held); held = now; } t1 = t; } Lap(5);
        if ((_parkScan -= dt) <= 0) { _parkScan = 1.5f; if (camDist < 900 * Math.Max(1, Gfx.Reach * 0.7f)) Park(at, Math.Min(reach, 420 * Math.Max(1, Gfx.Reach * 0.8f)), cam); else _standing.Clear(); } Lap(9);
        if ((_scan -= dt) <= 0) { _scan = 0.4f; Scan(at, ahead, reach, feet); DropOldLines(); if (near) SpawnTrams(at, reach); if (_c.Blazes.Count + _fireLine.Count > 0) StepEngines(at, reach); } else if (!_away && Hurries(ahead, reach, dt)) Scan(at, ahead, reach, feet, true); /* a fast camera covers 400 m between two counts */
        Lap(10); LookOut(cam);
        // Freeways are filled a little before the camera is close enough for the streets, and before the streets when it gets there: whoever zooms in on one finds it moving.
        if (FarCars.On && _c.Counted && (near ? _warm > 0 : camDist < Math.Max(2600, reach * 1.8f) * 1.8f)) SpawnFast(maxCars, Opening.On ? Opening.Room : near && !map && !Flies ? 5 : 1.5);
        if (near) { FillStreets(maxCars); Spawn(at, maxCars, maxPeds, cam); if (move > 0 && _warm <= 0 && !_unseen) FillLots(at, reach, cam, move); StationFolk(at, feet, move, maxPeds); if (!_away && !Empty) Reveal(at, reach, dt, map || back || Opening.On); } Lap(0); StepFreeways(at, dt, reach, camDist, near, cam); Lap(11);
        StepTrouble(dt, move, at); StepGates(move, at, reach); if (_goes.Count > 0) StepLeaving(dt, move); _urgent.Clear(); foreach (var v in Cars) if (v.Urgent) _urgent.Add(v);
        // Small steps however fast the clock runs, so nobody drives through anybody at triple speed on a slow computer.
        if (move > 0) { int n = Math.Max(1, (int)MathF.Ceiling(move / 0.12f)); float h = move / n; Lap(1); for (int k = 0; k < n; k++) { CrossingPeople(); StepButtons(h); foreach (var w in Walkers) StepWalker(w, h); Lap(2); Drive(h); Lap(3); } StepIndoors(move); Lap(4); }
        if (move > 0) foreach (var v in Cars) if (v.Fade > 0 && !v.Gone && (v.Fade += dt / 1.1f) >= 1) { GiveBay(v); Quit(v); v.Gone = true; }
        for (int i = Walkers.Count - 1; i >= 0; i--) { var w = Walkers[i]; if (w.Gone || (w != Selected && Flat(w.Pos).DistanceTo(at) > feet * 1.35f)) { Walkers.RemoveAt(i); if (w == Selected) Arrived(w); } }
        // Cars leave the picture only where nobody can see it.
        bool tight = !OldStreets && FarCars.On && !_away && Cars.Count > (maxCars + _fwBand) * 0.92f; /* those left behind hold places that the streets ahead need */
        var view = GetViewport()?.GetCamera3D(); for (int i = Cars.Count - 1; i >= 0; i--) { var v = Cars[i]; float far = Flat(v.Pos).DistanceTo(at); if (!v.Gone && v != Selected && (far > reach * 1.3f || tight && Spare(v, far, reach)) && !Kept(v) && (map || FarCars.On || far > reach * 2.6f || view == null || !view.IsPositionInFrustum(v.Pos))) { Quit(v); v.Gone = true; if (v.Spot != null && v.Spot.Since > 1e8) v.Spot.Since = _clock; } if (v.Gone) { Cars.RemoveAt(i); if (v == Selected) Arrived(v); } }
        Lap(5); StepRails(move, at, reach, cam); StepPlatforms(move); Lap(6); StepOutside(dt, move, cam, near && !Empty && (!map || Selected is Idler)); if (!map) Draw(cam); /* what draws them is hidden under the map */ Lap(7); Laps[8]++; double ms = System.Diagnostics.Stopwatch.GetElapsedTime(t0).TotalMilliseconds; StepMs += (ms - StepMs) * 0.05; StepWorst = Math.Max(StepWorst, ms);
    }
    /// <summary>For tests: milliseconds spent so far on new cars, gates, people, driving, people indoors, leaving, rails and drawing, the frames, parked cars, and counting what belongs here.</summary>
    public static readonly double[] Laps = new double[12]; public static string LapName(int i) => LapNames[i]; static readonly string[] LapNames = { "life new cars", "life gates", "life people", "life driving", "life indoors", "life leaving", "life rails", "life drawing", "", "life parked", "life count", "life freeways" };
    static Vector2 Flat(Vector3 v) => new(v.X, v.Z);

    Vector2 _drawAt; bool _away;
    /// <summary>What the equations put on one direction of a road at this hour: cars that move, and cars that stand in the queue at its end.</summary>
    public static (float moving, float wait, float light) OnRoad(RoadEdge e, int w, float h)
    {
        // Vehicles an hour over speed gives how many are moving on this stretch at once; the queue at its end stands on top of that.
        float each = (e.Cars[w] + e.Trucks[w] + 0.01f) / (e.Cars[w] + 2 * e.Trucks[w] + 0.01f); /* the equations count a truck as two cars, but it is one truck */ float flow = (e.Inflow[w] > 0 ? e.Inflow[w] : Junctions.Flow(e, w, h)) * Junctions.Real / 3600 * each;
        return (flow * e.Length / (e.T.SpeedKmh / 3.6f * 0.75f), e.Queue[w] * Junctions.Real * each, flow * AtLight(w == 0 ? e.B : e.A, e, w));
    }

    void Draw(Vector3 cam)
    {
        if (_pi.Length < Walkers.Count) _pi = new PedInst[Walkers.Count * 2]; int n = 0; Wells(cam);
        foreach (var w in Walkers)
        {
            byte where = Shown(w); if (where == 3) continue; var anim = w.V < 0.15f ? (w.Phone ? PedAnim.Phone : PedAnim.Idle) : w.V > 1.75f ? PedAnim.WalkFast : PedAnim.Walk;
            _pi[n++] = new PedInst { Pos = w.Pos, Dir = w.Dir, Avatar = w.P.Avatar, Anim = anim, Phase = w.Phase, Tint = w.P.Tint, Scale = w.P.Scale, Highlight = w == Selected && !Following, Where = where };
        }
        foreach (var q in _c.Props) if (q.What == PropKind.Person && q.Pos.DistanceSquaredTo(cam) < 250000) { if (n >= _pi.Length) Array.Resize(ref _pi, n * 2 + 64); _pi[n++] = new PedInst { Pos = q.Pos, Dir = new Vector3(MathF.Cos(q.Turn), 0, MathF.Sin(q.Turn)), Avatar = (byte)(q.Type % PedRenderer.Avatars.Length), Anim = q.Tint % 4 == 0 ? PedAnim.Phone : PedAnim.Idle, Phase = q.Pos.X + _clock, Tint = q.Tint, Scale = 1 }; }
        // People at the stops: more of them on busy lines and at rush hour, fewer right after a vehicle has called.
        if (_waitFor != _c.LinesDrawn) { _waitFor = _c.LinesDrawn; _waiters.Clear(); foreach (var (id, l) in _c.KerbStops) foreach (var (s, way, _) in l) _waiters.Add((s, way)); } float busy = (Junctions.At(Junctions.Out, _c.Hour) + Junctions.At(Junctions.Home, _c.Hour)) * 0.45f + Junctions.At(Junctions.Other, _c.Hour) * 0.2f; foreach (var (s, way) in _waiters)
        {
            if (s.P.DistanceSquaredTo(new Vector2(cam.X, cam.Z)) > 90000 || !_c.Net.Edges.ContainsKey(s.Track.Id) || s.Line >= _c.Lines.Count) continue; var line = _c.Lines[s.Line]; if (line.Vehicles == 0) continue; float full = Math.Clamp(s.On * busy * Junctions.Real * line.Headway / 3600 * 0.5f * (0.4f + _c.CrowdAt(s)), 0, 22); foreach (var v in Cars) if (v.Line == line && v.Doors > 0.3f && Flat(v.Pos).DistanceSquaredTo(s.P) < 1600) full *= 0.25f; int here = (int)(full + (Mix(s.Id) % 100) / 100f); float along = way == 0 ? s.S : s.Track.Length - s.S;
            for (int i = 0; i < here; i++) { int h = Mix(s.Id * 31L + i + way * 977); if (n >= _pi.Length) Array.Resize(ref _pi, n * 2 + 64); var p = Place(s.Track, way, Math.Clamp(along - 5 + h % 97 / 97f * 10, 1, s.Track.Length - 1), s.Track.T.Asphalt + 0.9f + h % 53 / 53f * 1.5f, out var d); var look = d.Rotated(Vector3.Up, 1.2f + h % 11 * 0.07f); _pi[n++] = new PedInst { Pos = p + Vector3.Up * 0.14f, Dir = look, Avatar = (byte)(h % PedRenderer.Avatars.Length), Anim = h % 3 == 0 ? PedAnim.Phone : PedAnim.Idle, Phase = h % 50 + _clock, Tint = (byte)(h % 251), Scale = 0.95f + h % 9 * 0.012f }; }
        }
        n = DrawOutside(n); _pr.SetFrame(_pi.AsSpan(0, n), cam);
        int m = Cars.Count + _standing.Count + _c.Props.Count; if (_vi.Length < m) _vi = new VehicleInst[m * 2]; n = 0; var dark = Gfx.Night > 0.35f ? CarLights.Head : CarLights.None;
        foreach (var v in Cars) if (v.Line is not { Kind: TransitKind.Streetcar } && (v == Selected || InPicture(v))) _vi[n++] = new VehicleInst { Pos = v.Pos, Dir = v.Dir, Kind = v.Kind, Paint = v.Paint, Steer = v.Steer, Odometer = v.Odo, Lights = v.Lights | dark, Highlight = v == Selected && !Following, Fade = v.Fade > 0 ? v.Fade : Arriving(v) };
        foreach (var b in _standing) if (b.Taken && b.Since < 1e8) _vi[n++] = new VehicleInst { Pos = b.P, Dir = b.D, Kind = b.Kind, Paint = b.Paint, Fade = b.Fade };
        foreach (var q in _c.Props) if (q.What == PropKind.Car) _vi[n++] = new VehicleInst { Pos = q.Pos, Dir = new Vector3(MathF.Cos(q.Turn), 0, MathF.Sin(q.Turn)), Kind = (VehicleKind)q.Type, Paint = q.Tint };
        // Where two cars ran into each other: both at the kerb, a patrol car behind them with its lights on.
        foreach (var e in _c.CrashedNow) { var mid = e.Pos(e.Length / 2); if (mid.DistanceSquaredTo(cam) > 1e6f || e.T.IsPath) continue; if (n + 3 > _vi.Length) Array.Resize(ref _vi, n * 2 + 16); int w = e.Id % 2 == 0 || e.T.OneWay ? 0 : 1; float s0 = e.Length / 2, lat = e.T.Asphalt - 1.2f; for (int k = 0; k < 3; k++) { var p = Place(e, w, s0 + (k == 0 ? 3.1f : k == 1 ? -1.9f : -10.5f), lat - (k == 1 ? 0.5f : 0), out var d); if (k < 2) d = d.Rotated(Vector3.Up, k == 0 ? 0.22f : -0.34f); _vi[n++] = new VehicleInst { Pos = p, Dir = d, Kind = k == 2 ? VehicleKind.Police : (e.Id + k) % 3 == 0 ? VehicleKind.Suv : VehicleKind.Sedan, Paint = (byte)((e.Id * 7 + k * 3) % VehicleRenderer.PaintCount), Lights = k == 2 ? CarLights.Beacon : ((int)(_clock * 1.6f) & 1) == 0 ? CarLights.Left | CarLights.Right : CarLights.None }; } }
        _vr.SetFrame(_vi.AsSpan(0, n), cam);
    }

    readonly List<(Stop s, byte way)> _waiters = new(); int _waitFor = -1;

    // ------------------------------------------------------------ how many belong here

    /// <summary>Cars that belong in a block of town and cars that are there, and the roads that are too full of standing cars to send anybody into.</summary>
    readonly Dictionary<(int, int), (float want, int have)> _area = new(); readonly HashSet<int> _packed = new(); const float Block = 200;
    static (int, int) BlockOf(Vector2 p) => ((int)MathF.Floor(p.X / Block), (int)MathF.Floor(p.Y / Block));
    /// <summary>Whether the streets around here already hold all the cars the equations put there. More would only stand behind them.</summary>
    bool Crowded(Vector2 p, float share = 1.1f) { var (x, y) = BlockOf(p); float want = 0; int have = 0; for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) if (_area.TryGetValue((x + i, y + j), out var a)) { want += a.want; have += a.have; } return have >= want * share + 2; }
    /// <summary>Whether this way runs into a road that stands full, a few streets from here.</summary>
    bool IntoJam(Trip t, int i) { for (int k = i; k < t.Edges.Length && k < i + 6; k++) if (_packed.Contains(t.Edges[k] * 2 + t.Dirs[k])) return true; return false; }
    void Survey()
    {
        _area.Clear(); _packed.Clear(); foreach (var q in _near) if (!q.E.T.IsPath)
        {
            var c = BlockOf(Flat(q.E.Pos(q.E.Length / 2))); var a = _area.GetValueOrDefault(c); var n = _count.GetValueOrDefault(q.E.Id); a.want += q.Cars + q.Light; a.have += q.Way == 0 ? n.c0 : n.c1; _area[c] = a;
            float stand = 0; for (int ln = -1; ln < q.E.Lanes(q.Way); ln++) foreach (var v in Queue(q.E.Id, q.Way, ln)) if (v.V < 1) stand += v.Len + Gap; if (stand > Math.Max(q.Queue * Junctions.Room, 0) + 0.45f * Math.Max(10, q.E.Length - q.E.CutA - q.E.CutB) * q.E.CarLanes(q.Way) || (q.Way == 0 ? n.c0 : n.c1) > (q.Cars + q.Light) * 1.4f + 3) _packed.Add(q.E.Id * 2 + q.Way);
        }
    }

    /// <summary>How many cars stood on each side of a road when the camera last saw it, and when: by the clock of the streets and by the real one. A jam is still there when the player looks away and comes back; it only gets shorter as fast as the junction can take more than what arrives.</summary>
    readonly Dictionary<int, (float cars, double street, float clock)> _stood = new(); readonly Dictionary<int, (float cars, float until)> _recall = new(); readonly Dictionary<int, int> _standing1 = new();
    float Stood(RoadEdge e, int w, float each)
    {
        int key = e.Id * 2 + w; float left = 0; if (_stood.TryGetValue(key, out var was) && _clock - was.clock > 1.5f && was.cars > 1) { float fill = Math.Max(0.05f, e.Fill[w]), spare = fill >= 0.97f ? 0 : Math.Max(20, e.Inflow[w]) * (1 / fill - 1) * Junctions.Real * each / 3600; left = was.cars - spare * (float)(_rails - was.street); if (left > 1.5f) _recall[key] = (left, _clock + 2.5f); }
        left = 0; if (_recall.TryGetValue(key, out var r)) { if (r.until > _clock) left = r.cars; else _recall.Remove(key); } int now = _standing1.GetValueOrDefault(key); if (now > 0 || left > 0 || _stood.ContainsKey(key)) { if (now < 1 && left <= 0) _stood.Remove(key); else _stood[key] = (Math.Max(now, left), _rails, _clock); } return left;
    }

    /// <summary>What belongs around the player now. "at" is where they look, "ahead" the middle of the circle that gets cars; "quick" is one more count in between, for a fast camera.</summary>
    void Scan(Vector2 at, Vector2 ahead, float reach, float feet, bool quick = false)
    {
        _near.Clear(); _count.Clear(); _standing1.Clear(); foreach (var v in Cars) if (v.V < 1 && !v.Crossing && !v.Off && v.Line == null && v.Parking == 0 && v.Fade <= 0) { int key = v.Edge * 2 + v.Way; _standing1[key] = _standing1.GetValueOrDefault(key) + 1; } float h = _c.Hour, foot = (Junctions.At(Junctions.Out, h) + Junctions.At(Junctions.Home, h)) * 0.4f + Junctions.At(Junctions.Other, h) * 0.6f;
        foreach (var v in Cars) { if (v.Line != null || v.Off || v.Crossing && v.I + 1 >= v.T.Edges.Length) continue; int id = v.Crossing ? v.T.Edges[v.I + 1] : v.Edge; var q = _count.GetValueOrDefault(id); if (v.Kind == VehicleKind.Bus) q.b++; else if ((v.Crossing ? v.T.Dirs[v.I + 1] : v.Way) == 0) q.c0++; else q.c1++; _count[id] = q; }
        foreach (var w in Walkers) { if (w.Seg < 0) continue; var e = _c.Net.Nearest(Flat(w.Pos), 20, out _); if (e == null) continue; var q = _count.GetValueOrDefault(e.Id); q.w++; _count[e.Id] = q; }
        foreach (var e in _c.Net.EdgesIn(new Rect2(ahead, Vector2.Zero).Grow(reach)))
        {
            e.C.Closest(ahead, out float d); if (d > reach) continue; if (ahead != at) e.C.Closest(at, out d); if (_on.TryGetValue(e.Id, out var road)) road.Coarse = d > 240 * Math.Clamp(Gfx.Reach, 1, 2.2f); float L = e.Length, walk = d < feet && e.T.HasWalk ? Math.Min((e.Walkers[0] + e.Walkers[1]) * foot / 3600 * 3.4f * L / 1.35f, L / 3f) : 0;
            if (e.T.IsPath) { _near.Add(new Need { E = e, Walk = walk, Far = d }); continue; }
            for (int w = 0; w < (e.T.OneWay ? 1 : 2); w++)
            {
                var (moving, wait, light) = OnRoad(e, w, h); wait = Math.Max(wait, Stood(e, w, (e.Cars[w] + e.Trucks[w] + 0.01f) / (e.Cars[w] + 2 * e.Trucks[w] + 0.01f))); float full = Math.Max(0, L - 6) * e.Open(w) / Junctions.Room;
                float red = 0; if (light > 0.3f && (w == 0 ? e.B : e.A) is { Control: NodeControl.Signals } ln && LegOf(ln, e, w == 1) is >= 0 and var leg) red = light * (SignalPhase.State(ln, leg) == 0 ? 0.6f : 1.5f); /* who waits for the light stands at the line already when the player gets here */
                _near.Add(new Need { E = e, Far = d, Way = w, Queue = Math.Min(wait + (_warm > 0 ? red : 0), full * 0.9f), Cars = Math.Min(moving + wait, full * 0.9f), Light = Math.Min(light, full * 0.3f), Walk = w == 0 ? walk : 0, Bus = 0 });
            }
        }
        if (_warm > 0) _near.Sort((a, b) => a.Far.CompareTo(b.Far)); _fast.Clear(); for (int i = 0; i < _near.Count; i++) if (_near[i].E.T.Fast) _fast.Add(i); MeetFreeways();
        // In a big city the cars we may drive fill only a part of the circle. It gets smaller then, and FarCars draws the rest, instead of streets that look empty everywhere.
        if (FarCars.On) { float want = 0; foreach (var q in _near) want += q.Cars + q.Light; float cars = Limits.cars * 0.85f, fits = want < 50 ? 1e9f : want > cars && !OldStreets ? Lasts(reach, cars) : reach * MathF.Sqrt(cars / want); if (!quick || fits < _fits) _fits = Math.Clamp(_fits > 1e8f || !OldStreets && fits < _fits * 0.85f ? fits : Mathf.Lerp(_fits, Math.Min(fits, Limits.reach), 0.35f), 450, Limits.reach); }
        Survey(); ListStreets(at, ahead);
    }
    float _fits = 1e9f;
    /// <summary>Seconds a car waits for the light at the end of its road on average, when there is no jam.</summary>
    static float AtLight(RoadNode n, RoadEdge e, int w) { if (n.Legs.Length < 3) return 0; if (n.Control != NodeControl.Signals) return 3; int leg = LegOf(n, e, w == 1); if (leg < 0) return 0; float red = n.Cycle - SignalPhase.GreenFor(n, leg); return red * red / (2 * n.Cycle) + 3; }

    void Spawn(Vector2 at, int maxCars, int maxPeds, Vector3 cam)
    {
        if (_near.Count == 0 || Empty) return; int tries = Math.Max(1, maxCars / 210) * (_warm > 0 ? 60 : 5); var view = GetViewport().GetCamera3D(); long began = System.Diagnostics.Stopwatch.GetTimestamp(); maxCars += _fwBand; /* freeways further out have cars of their own */
        for (int k = 0; k < tries; k++)
        {
            if (k > 0 && System.Diagnostics.Stopwatch.GetElapsedTime(began).TotalMilliseconds > _fillMs) break; /* filling the streets takes a second either way; no frame waits for it */
            float pick = (float)_r.NextDouble(); var q = _near[Math.Min(_near.Count - 1, (int)(_near.Count * (_warm > 0 ? pick * pick * pick : pick)))]; /* where the player looks first, then further out */ var e = q.E; if (!_c.Net.Edges.ContainsKey(e.Id)) continue; var have = _count.GetValueOrDefault(e.Id); int here = q.Way == 0 ? have.c0 : have.c1;
            bool seen;
            if (e.T.Fast && !OldFreeways)
            {
                // Freeways and ramps ask for the very place (AddCar does), also while the streets are being filled anew after the camera has moved on. Where one comes in at the edge of the map in plain sight, cars come in there and nowhere else.
                seen = (q.Way == 0 ? e.A : e.B).Outside && Notice(e, q.Way, e.Pos(q.Way == 0 ? 0 : e.Length)) == 2; if (!seen && Closed(e, q.Way)) continue;
            }
            else seen = !_unseen && _warm <= 0 && view != null && e.Pos(e.Length / 2).DistanceTo(cam) < 600 && (view.IsPositionInFrustum(e.Pos(e.Length / 2)) || view.IsPositionInFrustum(e.Pos(4)) || view.IsPositionInFrustum(e.Pos(e.Length - 4)));
            if (Cars.Count < maxCars && Chance(q.Cars - here) && !Crowded(Flat(e.Pos(e.Length / 2))) && AddCar(e, q.Way, _c.Traffic.CarTrips, false, seen, q.Queue, Bare(e, here, q.Cars))) { if (q.Way == 0) have.c0++; else have.c1++; _count[e.Id] = have; var b = BlockOf(Flat(e.Pos(e.Length / 2))); var a = _area.GetValueOrDefault(b); a.have++; _area[b] = a; }
            else if (seen && Cars.Count < maxCars && _overfull.Contains(e.Id) && here < q.Cars * 1.5f + 3 && !Crowded(Flat(e.Pos(e.Length / 2))) && AddCar(e, q.Way, _c.Traffic.CarTrips, false, true, 0)) { if (q.Way == 0) have.c0++; else have.c1++; _count[e.Id] = have; } /* more cars stand here than belong here at this hour: one of them leaves, so that the next to come finds a place */
            if (Cars.Count < maxCars && Chance(q.Bus - have.b) && AddCar(e, _r.Next(2), _c.Traffic.BusTrips, true, seen, 0)) { have.b++; _count[e.Id] = have; }
            if (Walkers.Count < maxPeds && Chance(q.Walk - have.w) && !(_heat.Count > 0 && InHeat(Flat(e.Pos(e.Length / 2)))) /* nobody sets out on foot beside a wildfire */ && AddWalker(e, seen)) { have.w++; _count[e.Id] = have; }
        }
    }
    /// <summary>A freeway that lacks some of its cars. It gets them also when there is a jam further on: they do drive up to it, and the road would be empty otherwise.</summary>
    static bool Bare(RoadEdge e, int have, float want) => !OldLines && e.T.Fast && have < want * 0.85f;
    bool Chance(float lack) => lack > 0 && (lack >= 1 || _r.NextDouble() < lack);
    readonly List<int> _fast = new(); int _fastAt;
    /// <summary>Puts the cars of the equations on the freeways near by, and on nothing else: as many as Spawn would, in the same places, only sooner. At most this many milliseconds a frame, and never more than half of all cars, so the streets keep theirs.</summary>
    void SpawnFast(int maxCars, double most)
    {
        if (_fast.Count == 0 || Empty) return; long began = System.Diagnostics.Stopwatch.GetTimestamp(); int cap = maxCars / 2 + _fwBand;
        for (int i = 0; i < _fast.Count && Cars.Count < cap; i++)
        {
            var q = _near[_fast[_fastAt++ % _fast.Count]]; var e = q.E; if (!_c.Net.Edges.ContainsKey(e.Id) || !OldFreeways && Closed(e, q.Way)) continue; var mid = Flat(e.Pos(e.Length / 2));
            for (int k = 0; k < 8 && Cars.Count < cap; k++)
            {
                var have = _count.GetValueOrDefault(e.Id); if (!Chance(q.Cars - (q.Way == 0 ? have.c0 : have.c1))) break; _seeking = false; if (Crowded(mid) || k == 0 && !Gather(e, q.Way) || !AddCar(e, q.Way, _c.Traffic.CarTrips, false, false, q.Queue, Bare(e, q.Way == 0 ? have.c0 : have.c1, q.Cars), Gathered())) { NoPlace(e, q.Way); break; }
                if (q.Way == 0) have.c0++; else have.c1++; _count[e.Id] = have; var b = BlockOf(mid); var a = _area.GetValueOrDefault(b); a.have++; _area[b] = a; if (Flies && System.Diagnostics.Stopwatch.GetElapsedTime(began).TotalMilliseconds > most) return; /* otherwise the queue it has begun is finished first: a few cars alone would drive off, and the jam with them */
            }
            if (System.Diagnostics.Stopwatch.GetElapsedTime(began).TotalMilliseconds > most) break;
        }
        if (_fastAt > 1 << 20) _fastAt = 0;
    }

    /// <summary>A trip by how many it stands for and how likely it is at this hour.</summary>
    Trip PickTrip(List<Trip> l, Func<Trip, bool> ok)
    {
        _picks.Clear(); float h = _c.Hour, a = Junctions.At(Junctions.Out, h), b = Junctions.At(Junctions.Home, h), o = Junctions.At(Junctions.Other, h), f = Junctions.At(Junctions.Lorry, h), sum = 0; float Weigh(Trip t) => Likely(t, a, b, o, f);
        foreach (var t in l) if (ok(t)) { float w = Weigh(t); sum += w; _picks.Add((t, w)); } if (sum <= 0) return null; float u = (float)_r.NextDouble() * sum; foreach (var (t, w) in _picks) { u -= w; if (u <= 0) return t; } return null;
    }
    static float Likely(Trip t, float a, float b, float o, float f) => (t.Weight + 0.1f) * (t.Purpose == Purpose.Work ? t.Back ? b : a : t.Purpose == Purpose.Freight ? f : o) + 1e-5f;
    readonly List<(Trip t, float w)> _picks = new();
    // ------------------------------------------------------------ who is it

    readonly Dictionary<int, int> _crew = new(); object _crewOf; // where somebody lives who works at a place, for all places at once
    Person Rider(Trip t)
    {
        if (t.Through) { var l = _c.Traffic.Trips; for (int i = 0; i < 40 && l.Count > 0; i++) { var x = l[_r.Next(l.Count)]; if (_c.Buildings.TryGetValue(x.Back ? x.To : x.From, out var like) && like.IsHome && like.Count > 0) return People.Stranger(_c, like, _r.Next(like.Count), _r.Next(1 << 20)); } return null; }
        int home = t.Purpose == Purpose.Freight ? 0 : t.Back ? t.To : t.From;
        if (home == 0)
        {
            // Lorry drivers live wherever somebody commutes to that yard from, or anywhere modest.
            int yard = t.From != 0 ? t.From : t.To; if (_crewOf != _c.Traffic) { _crewOf = _c.Traffic; _crew.Clear(); foreach (var x in _c.Traffic.Trips) if (x.Purpose == Purpose.Work) _crew.TryAdd(x.Back ? x.From : x.To, x.Back ? x.To : x.From); } home = _crew.GetValueOrDefault(yard);
            if (home == 0) { var hs = _c.Traffic.Trips; for (int i = 0; i < 40 && hs.Count > 0; i++) { var x = hs[(yard * 31 + i) % hs.Count]; if (x.Purpose != Purpose.Freight) { home = x.Back ? x.To : x.From; break; } } }
        }
        if (!_c.Buildings.TryGetValue(home, out var h) || !h.IsHome || h.Count < 1) return null;
        for (int i = 0; i < 6; i++)
        {
            var p = People.Of(_c, h, _r.Next(h.Count)); int dest = t.Back ? t.From : t.To;
            // Someone the player knows is only ever in one place, and only goes to their own job.
            if (p.Tie != null && (p == Who || Walkers.Any(w => w.P == p) || Cars.Any(v => v.P == p) || OutNow(p) != null || t.Purpose == Purpose.Work && p.Work != dest)) continue;
            if (t.Purpose == Purpose.Work) { if (p.Retired) continue; if (p.Work != dest && dest != 0 && _c.Buildings.TryGetValue(dest, out var job)) { if (i < 4) continue; p.Work = dest; p.Job = People.JobTitle(job, p.Wealth, new Random(p.Seed)); } }
            return p;
        }
        return null;
    }

    // ------------------------------------------------------------ people on foot

    bool AddWalker(RoadEdge e, bool seen)
    {
        if (!_c.Traffic.WalkTrips.TryGetValue(e.Id, out var l)) return false; var t = PickAt(l, e.Id * 2, seen ? 2 : 3, t => !seen || t.Edges[0] == e.Id); if (t == null) return false; var p = Rider(t); if (p == null) return false;
        var w = MakeWalker(p, t); if (w == null) return false;
        if (!seen)
        {
            // Somewhere along the part of the way that lies on this road.
            float a = -1, b = 0; for (int i = 0; i < w.Pts.Length; i++) { e.C.Closest(Flat(w.Pts[i]), out float d); if (d < e.T.Half + 1) { if (a < 0) a = w.Cum[i]; b = w.Cum[i]; } } if (a < 0) return false; w.S = Mathf.Lerp(a, b, (float)_r.NextDouble());
        }
        PlaceWalker(w); if (!seen && CrossAt(w, out _)) return false; /* not out of nowhere in front of a car */ return Enter(w);
    }

    readonly Dictionary<int, List<Trip>> _past = new(); object _pastOf; readonly Dictionary<int, float> _due = new(); public int CameUp, WentDown; readonly Dictionary<int, List<Trip>> _boards = new();
    /// <summary>
    /// The other half of a ride: people who come up at the station near their work or their shop and walk there, and who go back down later. The equations only
    /// keep the walk between home and the first station, so these take the way to the door when they appear.
    /// </summary>
    void StationFolk(Vector2 at, float feet, float dt, int maxPeds)
    {
        if (Empty || dt <= 0) return; if (_pastOf != _c.Traffic) { _pastOf = _c.Traffic; _past.Clear(); _boards.Clear(); foreach (var t in _c.Traffic.Trips) if (t.Ride) { int from = t.Back ? t.Other : t.Station; if (from != 0) { if (!_boards.TryGetValue(from, out var d)) _boards[from] = d = new(); d.Add(t); } } foreach (var t in _c.Traffic.Trips) if (t.Ride && t.Other != 0) { if (!_past.TryGetValue(t.Other, out var l)) _past[t.Other] = l = new(); l.Add(t); } } if (_past.Count == 0) return;
        float busy = (Junctions.At(Junctions.Out, _c.Hour) + Junctions.At(Junctions.Home, _c.Hour)) * 0.4f + Junctions.At(Junctions.Other, _c.Hour) * 0.6f; int made = 0; foreach (var s in _c.Stops) // as many as Scan puts on the pavements
        {
            if (s.B == null) continue; if (s.P.DistanceTo(at) > feet * 0.9f || !_past.TryGetValue(s.B.Id, out var l)) { if (s.P.DistanceTo(at) > feet * 0.9f) { _due.Remove(s.B.Id); _filled.Remove(s.B.Id); } else if (s.Kind == TransitKind.Subway) FillPlatform(s.B, _boards.GetValueOrDefault(s.B.Id), maxPeds); continue; } if (s.Kind == TransitKind.Subway) FillPlatform(s.B, _boards.GetValueOrDefault(s.B.Id), maxPeds); float rate = (s.On + s.Off) * 0.5f * busy * 3.4f / 3600; bool first = !_due.TryGetValue(s.B.Id, out float due); if (first) due = Math.Min(40, rate * 240); /* those who are on their way already when the camera gets here */ due = Math.Min(40, due + rate * dt);
            while (due >= 1 && made < 3 && Walkers.Count < maxPeds) { due--; made++; bool early = due >= 3; if (PickTrip(l, _ => true) is not { } t || Last(t, s.B) is not { } walk || Rider(t) is not { } p) continue; var w = MakeWalker(p, walk); if (w == null) continue; if (early) w.S = w.Total * (0.1f + 0.8f * (float)_r.NextDouble()); PlaceWalker(w); if (early && CrossAt(w, out var _)) continue; if (Enter(w) && !t.Back && (early || w.House == null)) CameUp++; }
            _due[s.B.Id] = due;
        }
    }

    Walker MakeWalker(Person p, Trip t)
    {
        var pts = new List<Vector3>(); var cross = new List<(int, int, int)>(); if (!WalkLine(t, pts, cross, p.Seed, out var house, out int plat) || pts.Count < 2) return null; var cum = new float[pts.Count]; for (int i = 1; i < cum.Length; i++) cum[i] = cum[i - 1] + pts[i].DistanceTo(pts[i - 1]); if (cum[^1] < 2) return null;
        var a = PedRenderer.Avatars[p.Avatar]; return new Walker { House = house, Side = plat, P = p, T = t, Pts = pts.ToArray(), Cum = cum, Cross = cross.ToArray(), Pace = PedRenderer.AnimSpeed(PedAnim.Walk, a.Female) * (0.9f + 0.2f * (p.Seed % 100) / 100f) * (p.Age > 66 ? 0.82f : 1), Phase = (float)_r.NextDouble() * 5, Phone = p.Seed % 5 == 0 };
    }

    /// <summary>The exact line somebody walks: door, pavement, corners and crossings, foot paths, door.</summary>
    bool WalkLine(Trip t, List<Vector3> pts, List<(int, int, int)> cross, int seed, out Building house, out int plat)
    {
        const float K = 0.14f; Building down = null; int onto = -1; house = null; plat = -1; int side = 1; _c.Buildings.TryGetValue(t.Station != 0 && !t.Ends ? t.Station : t.From, out var fb); _c.Buildings.TryGetValue(t.Station != 0 && t.Ends ? t.Station : t.To, out var tb); int last = t.Edges.Length - 1; float from = 0;
        void Add(Vector2 p, float y) { var v = new Vector3(p.X, y, p.Y); if (pts.Count == 0 || pts[^1].DistanceSquaredTo(v) > 0.04f) pts.Add(v); }
        for (int i = 0; i <= last; i++)
        {
            if (!_c.Net.Edges.TryGetValue(t.Edges[i], out var e)) return false; int dir = t.Dirs[i] == 0 ? 1 : -1; float to = dir > 0 ? e.Length : 0;
            if (i == 0)
            {
                from = fb?.Edge == e ? fb.EdgeS : dir > 0 ? 0 : e.Length; if (fb?.Edge == e) { side = fb.EdgeSide; if (fb.Look == Look.SubwayStation) Stairs(fb, false); else Add(fb.FrontMid - fb.Front * 1.5f, fb.Y + 0.05f); Add(fb.FrontMid, fb.Y + 0.08f); }
            }
            float off = e.T.IsPath ? e.T.WalkOffset * dir : e.T.WalkOffset * side; Vector2 inP = default; int corner = -1; RoadNode n = null; RoadEdge e2 = null; int dir2 = 0;
            if (i == last) { if (tb?.Edge == e) to = tb.EdgeS; }
            else
            {
                n = dir > 0 ? e.B : e.A; if (!_c.Net.Edges.TryGetValue(t.Edges[i + 1], out e2)) return false; dir2 = t.Dirs[i + 1] == 0 ? 1 : -1; if ((dir2 > 0 ? e2.A : e2.B) != n) return false;
                corner = Port(n, e, dir < 0, side, out inP); to = e.C.Closest(inP, out _);
                // Passing a crosswalk between two junctions: over there when that saves waiting at the corner, and some do anyway.
                if (e.Cross.Length > 0 && !e.T.IsPath && corner >= 0 && n.Legs.Length > 1)
                {
                    float mark = -1; foreach (float c in e.Cross) if (dir > 0 ? c > from + 1 && c < to - 1 : c < from - 1 && c > to + 1) mark = c;
                    if (mark >= 0) { int far = Port(n, e, dir < 0, -side, out var p2), a = Fewest(n, corner, e2, dir2), b = Fewest(n, far, e2, dir2); if (b < a || b == a && seed % 4 == 0) { int s0 = side; Over_(e, from, mark, side); side = -s0; from = mark; off = e.T.WalkOffset * side; corner = far; inP = p2; to = e.C.Closest(inP, out _); } }
                }
            }
            if (i == last && tb?.Edge == e && !e.T.IsPath && tb.EdgeSide != side)
            {
                // Quiet streets are crossed anywhere. Anything bigger only where there is a crosswalk, even if that means walking to the corner and back.
                if (Quiet(e)) { off = e.T.WalkOffset * side; } else if (Detour(e, ref from, side, to)) { side = tb.EdgeSide; off = e.T.WalkOffset * side; }
            }
            float len = MathF.Abs(to - from); int steps = Math.Max(1, (int)(len / (!e.C.Straight(from, to) ? 2.5f : 9f)));
            for (int q = 0; q <= steps; q++) { float s = Mathf.Lerp(from, to, q / (float)steps); Add(e.C.Offset(s, off), e.HeightAt(s) + K); }
            if (i == last)
            {
                if (tb?.Edge != e) break; if (!e.T.IsPath && tb.EdgeSide != side) { float a = e.T.Asphalt + 0.5f, y = e.HeightAt(to); int at = Math.Max(0, pts.Count - 1); Add(e.C.Offset(to, a * side), y + K); Add(e.C.Offset(to, (a - 0.9f) * side), y + 0.02f); Add(e.C.Offset(to, -(a - 0.9f) * side), y + 0.02f); Add(e.C.Offset(to, e.T.WalkOffset * tb.EdgeSide), y + K); cross.Add((at, -e.Id, (int)(to * 10))); }
                Add(tb.FrontMid, tb.Y + 0.08f); if (tb.Look == Look.SubwayStation) Stairs(tb, true); else Add(tb.FrontMid - tb.Front * 1.5f, tb.Y + 0.05f); break;
            }
            // Around the corners of the junction to the side of the next road that needs the fewest crossings.
            int k = n.Legs.Length; int leg2 = Array.FindIndex(n.Legs, x => x.E == e2 && x.AtStart == (dir2 > 0)); int s2 = side; Vector2 outP;
            if (k < 2 || corner < 0) { s2 = 1; if (!e2.T.IsPath && leg2 >= 0) { Port(n, e2, dir2 > 0, 1, out var pa); Port(n, e2, dir2 > 0, -1, out var pb); s2 = pa.DistanceSquaredTo(inP) <= pb.DistanceSquaredTo(inP) ? 1 : -1; } Port(n, e2, dir2 > 0, s2, out outP); if (k == 0 && n.PathLegs.Length > 2) Add(n.P.Lerp((inP + outP) / 2, 0.5f), n.Y + K); }
            else
            {
                int c1 = Port(n, e2, dir2 > 0, 1, out var pa), c2 = e2.T.IsPath ? c1 : Port(n, e2, dir2 > 0, -1, out _); int Over(int a, int step) { int cost = 0; for (int c = a, left = Math.Abs(step); left > 0; left--) { int leg = step > 0 ? (c + 1) % k : c; var l = n.Legs[leg]; cost += l.Crosswalk || n.Zebra || Quiet(l.E) || !l.E.T.HasWalk ? 1 : 20; c = Mathf.PosMod(c + Math.Sign(step), k); } return cost; } /* bigger roads only where there is a crosswalk */
                int Turns(int a, int b) { int f = Mathf.PosMod(b - a, k), g = f - k; return f == 0 ? 0 : Over(a, f) <= Over(a, g) ? f : g; }
                int t1 = Turns(corner, c1), t2 = Turns(corner, c2); int o1 = Over(corner, t1), o2 = Over(corner, t2); bool one = o1 < o2 || (o1 == o2 && side == 1); if (i + 1 == last && tb?.Edge == e2 && !e2.T.IsPath && (k > 2 || n.Zebra) && !Quiet(e2) && (tb.EdgeSide == 1 ? o1 : o2) < 20 && !(seed % 3 != 0 && OnWay(e2, dir2, tb))) one = tb.EdgeSide == 1; /* many stay on their side when there is a crosswalk further on */ /* be on the right side before the last block */ int go = one ? t1 : t2; s2 = one ? 1 : -1; Port(n, e2, dir2 > 0, s2, out outP); int c = corner;
                for (; go != 0; go -= Math.Sign(go))
                {
                    // Corner c lies between leg c and leg c+1: forward crosses leg c+1, backward leg c.
                    int leg = go > 0 ? (c + 1) % k : c, nc = Mathf.PosMod(c + Math.Sign(go), k); var a = n.Legs[c].WalkCorner; var b = n.Legs[nc].WalkCorner; Add(a, n.Y + K); int at = Math.Max(0, pts.Count - 1); var u = (b - a).Normalized(); float w = a.DistanceTo(b), step = Math.Min(2.1f, w * 0.2f);
                    Add(a + u * step, n.Y + 0.02f); Add(b - u * step, n.Y + 0.02f); Add(b, n.Y + K); cross.Add((at, n.Id, leg)); c = nc;
                }
            }
            side = s2; from = e2.C.Closest(outP, out _);
        }
        house = down; plat = onto; return true;

        // Down the stairs of a subway station, or up out of them (see Lot.SubwayStation for where they are).
        void Stairs(Building b, bool goes)
        {
            if (Below_(b, seed, out onto) is { } way) { down = b; var top = way[0] + new Vector3(b.Front.X, 0, b.Front.Y) * 1.1f; if (goes) { Add(new(top.X, top.Z), top.Y); pts.AddRange(way); } else { way.Reverse(); pts.AddRange(way); Add(new(top.X, top.Z), top.Y); } return; }
            var across = (b.Ground[1] - b.Ground[0]).Normalized(); Vector2 At(float z) => b.Center - across * 3.1f + b.Front * z; if (goes) { Add(At(6.2f), b.Y + 0.08f); Add(At(4.9f), b.Y + 0.08f); Add(At(-1.6f), b.Y - 3.9f); } else { Add(At(-1.6f), b.Y - 3.9f); Add(At(4.9f), b.Y + 0.08f); Add(At(6.2f), b.Y + 0.08f); }
        }

        // Whether a crosswalk between two junctions lies on the way to this door, seen from where one enters its street.
        static bool OnWay(RoadEdge e, int way, Building b) { if (e.Cross.Length == 0) return false; float to = e.C.Closest(b.FrontMid, out _); foreach (float c in e.Cross) if (way > 0 ? c < to : c > to) return true; return false; }

        // How many crossings it takes from this corner to the next road, on whichever side.
        static int Fewest(RoadNode n, int from, RoadEdge to, int way)
        {
            int k = n.Legs.Length, best = 99; if (from < 0) return best; foreach (int sd in new[] { 1, -1 }) { int c1 = Port(n, to, way > 0, sd, out _); if (c1 < 0) continue; foreach (int step in new[] { 1, -1 }) { int cost = 0, c = from; while (c != c1 && cost < 99) { var l = n.Legs[step > 0 ? (c + 1) % k : c]; cost += l.Crosswalk || n.Zebra || Quiet(l.E) || !l.E.T.HasWalk ? 1 : 20; c = Mathf.PosMod(c + step, k); } best = Math.Min(best, cost); } } return best;
        }
        void Strip(RoadEdge e, float f0, float f1, int d) { int steps = Math.Max(1, (int)(MathF.Abs(f1 - f0) / (!e.C.Straight(f0, f1) ? 2.5f : 9f))); for (int q = 0; q <= steps; q++) { float s = Mathf.Lerp(f0, f1, q / (float)steps); Add(e.C.Offset(s, e.T.WalkOffset * d), e.HeightAt(s) + K); } }
        // Along the pavement to a crosswalk between two junctions, and over.
        void Over_(RoadEdge e, float f0, float mark, int sd) { Strip(e, f0, mark, sd); float w0 = e.T.Asphalt + 0.5f, y = e.HeightAt(mark); int i1 = Math.Max(0, pts.Count - 1); Add(e.C.Offset(mark, w0 * sd), y + K); Add(e.C.Offset(mark, (w0 - 0.9f) * sd), y + 0.02f); Add(e.C.Offset(mark, -(w0 - 0.9f) * sd), y + 0.02f); Add(e.C.Offset(mark, -e.T.WalkOffset * sd), y + K); cross.Add((i1, -e.Id, (int)(mark * 10))); }

        // To the nearest corner with a crosswalk, over the road there, and back along the other side.
        bool Detour(RoadEdge e, ref float at, int sd, float goal)
        {
            RoadNode best = null; float bd = 1e9f; foreach (var x in new[] { e.A, e.B }) { if (x.Legs.Length == 2 && !x.Zebra || x.Legs.Length > 2 && LegOf(x, e, x == e.A) is var lx && (lx < 0 || !x.Legs[lx].Crosswalk)) continue; float d = x == e.A ? at + goal : 2 * e.Length - at - goal; if (d < bd) { bd = d; best = x; } }
            // A crosswalk on the way, or a shorter way back to one: straight over there.
            float mark = -1; foreach (float c in e.Cross) { float d = MathF.Abs(at - c) + MathF.Abs(c - goal); if (d < bd) { bd = d; mark = c; } }
            if (mark >= 0) { Over_(e, at, mark, sd); at = mark; return true; }
            if (best == null) return false; bool a = best == e.A; Port(best, e, a, sd, out var p1); Port(best, e, a, -sd, out var p2); float s1 = e.C.Closest(p1, out _), s2 = e.C.Closest(p2, out _);
            Strip(e, at, s1, sd); Add(p1, best.Y + K); int leg = LegOf(best, e, a), i0 = Math.Max(0, pts.Count - 1); var u = (p2 - p1).Normalized(); float w = p1.DistanceTo(p2), step = Math.Min(2.1f, w * 0.2f); Add(p1 + u * step, best.Y + 0.02f); Add(p2 - u * step, best.Y + 0.02f); Add(p2, best.Y + K); if (best.Legs.Length > 2 || best.Zebra) cross.Add((i0, best.Id, leg)); at = s2; return true;
        }
    }
    /// <summary>Where people cross as they please.</summary>
    static bool Quiet(RoadEdge e) => e.T.Kind == RoadKind.Street;
    /// <summary>Who is on a crossing right now, at junctions and between them. Cars look at this before they move.</summary>
    void CrossingPeople() { if (_onCross.Count > 300) _onCross.Clear(); foreach (var l in _onCross.Values) l.Clear(); _crossers.Clear(); foreach (var w in Walkers) if (CrossAt(w, out var x)) { if (x.node > 0) OnCross(w, x.seg, x.node, x.leg); else { if (!_crossers.TryGetValue(-x.node, out var l)) _crossers[-x.node] = l = new(); float s = x.leg / 10f; if (!_c.Net.Edges.TryGetValue(-x.node, out var e)) continue; var r = Curve2.RightOf(e.C.Dir(s)); l.Add((s, (Flat(w.Pos) - e.C.At(s)).Dot(r), Flat(w.Pts[Math.Min(x.seg + 3, w.Pts.Length - 1)] - w.Pts[x.seg]).Dot(r) > 0 ? 1 : -1)); } } }

    /// <summary>Notes how far across this arm somebody is, in metres to the right of the traffic that arrives there, and which way they walk. Whoever has reached the far kerb is done.</summary>
    void OnCross(Walker w, int seg, int node, int leg)
    {
        if (!_c.Net.Nodes.TryGetValue(node, out var n) || leg >= n.Legs.Length) return; var l = n.Legs[leg]; var r = Curve2.RightOf(-l.Dir(l.CrossS)); var o = Flat(w.Pos) - l.At(l.CrossS); float x = o.Dot(r); var way = Flat(w.Pts[Math.Min(seg + 3, w.Pts.Length - 1)] - w.Pts[seg]); float over = way.Dot(r); int go = over > 0 ? 1 : -1; float k = MathF.Abs(over) < 1 ? 0 : Math.Clamp(way.Dot(l.Dir(l.CrossS)) / over, -1, 1); if (x * go > l.E.T.Asphalt + 0.2f) return;
        if (!_onCross.TryGetValue((node, leg), out var on)) _onCross[(node, leg)] = on = new(); on.Add((x, go, o.Dot(l.Dir(l.CrossS)) - k * x, k));
    }
    /// <summary>
    /// Whether a car has to let somebody cross this arm first. A crosswalk has two halves: the car waits for people on the half it drives over, and for those
    /// who would step onto it before the car is past. Once they are over the middle, or while they are still far on the other side, it goes.
    /// </summary>
    bool Walked(RoadNode n, int leg, float lane, Car v) => Walked(n, leg, lane, v, out _);
    /// <summary>The same, and how far beyond the middle of the crosswalk (from the junction outwards) they walk where this lane meets it.</summary>
    bool Walked(RoadNode n, int leg, float lane, Car v, out float beyond)
    {
        beyond = 0; if (!_onCross.TryGetValue((n.Id, leg), out var on) || on.Count == 0) return false;
        bool any = false; foreach (var (x, go, y, k) in on) if (Meets(x, go, lane, v)) { float at = y + k * lane; beyond = any ? Math.Min(beyond, at) : at; any = true; } return any;
    }

    /// <summary>Whether somebody x metres right of the middle of the road, walking to the right (1) or to the left (-1), is on this car's half of it, or will be before the car is past.</summary>
    static bool Meets(float x, int go, float lane, Car v)
    {
        float half = VehicleRenderer.Info(v.Kind).Width * 0.5f, lo = lane - half < -0.3f ? -99 : 0, hi = lane + half > 0.3f ? 99 : 0; // a car in the very middle needs both halves
        float soon = 0.5f + 1.35f * MathF.Sqrt((5 + v.Len) / 1.1f); return x >= lo && x <= hi || (go > 0 ? x < lo && lane - half - x < soon : x > hi && x - lane - half < soon);
    }

    /// <summary>Where a walker on one side of a road meets a junction, and the number of that corner.</summary>
    static int Port(RoadNode n, RoadEdge e, bool atStart, int side, out Vector2 p)
    {
        int k = n.Legs.Length;
        if (e.T.IsPath)
        {
            var l = n.PathLegs.FirstOrDefault(x => x.E == e && x.AtStart == atStart); p = l.E != null ? l.At(l.Cut) : n.P; if (k < 2) return -1;
            for (int i = 0; i < k; i++) { float gap = Mathf.PosMod(n.Legs[(i + 1) % k].Angle - n.Legs[i].Angle, MathF.Tau), a = Mathf.PosMod(l.Angle - n.Legs[i].Angle, MathF.Tau); if (a <= gap) return i; } return 0;
        }
        int me = Array.FindIndex(n.Legs, x => x.E == e && x.AtStart == atStart); int look = atStart ? side : -side;
        if (k < 2 || me < 0) { p = e.C.Offset(atStart ? 0 : e.Length, e.T.WalkOffset * side); return -1; }
        int c = look > 0 ? me : (me + k - 1) % k; p = n.Legs[c].WalkCorner; return c;
    }

    static bool CrossAt(Walker w, out (int seg, int node, int leg) x) { foreach (var c in w.Cross) if (w.Seg >= c.seg && w.Seg < c.seg + 3) { x = c; return w.S > w.Cum[c.seg] + 0.3f; } x = default; return false; }

    /// <summary>How fast people cross at lights, in metres a second.</summary>
    internal const float Brisk = 1.75f;
    void StepWalker(Walker w, float dt)
    {
        if (w.Stage == 1) { StepWaiting(w, dt); return; } if (w.Stage == 2 && w.S < w.Cum[1] && !_calling.ContainsKey((w.House.Id, w.Side))) { w.Stage = 1; return; } /* the train is gone */ float want = w.Pace * (w.Stage == 2 ? 1.25f : 1); foreach (var c in w.Cross) { float d = w.Cum[c.seg] - w.S; if (d < -0.2f || d > 1.0f) continue; if (!MayWalk(c.node, c.leg, w.Wait > 9)) { want = 0; w.Wait += dt; } break; }
        if (Frozen(w.P.Seed) && !CrossAt(w, out var _)) want = 0; else if (want > 0 && _heat.Count > 0 && InHeat(Flat(w.Pos))) want *= 1.5f; if (want > 0 && want < Brisk && w.Stage == 0 && CrossAt(w, out var on) && on.node > 0 && _c.Net.Nodes.TryGetValue(on.node, out var lit) && lit.Control == NodeControl.Signals) want = Brisk; if (want > 0) { w.Wait = 0; w.Room = Vector3.Zero; } w.V = Mathf.MoveToward(w.V, want, dt * 3.5f); w.S += w.V * dt; w.Phase += w.V > 0.15f ? dt * w.V / Math.Max(0.4f, w.Pace) * (w.Pace / PedRenderer.AnimSpeed(PedAnim.Walk, w.P.Female)) : dt;
        if (w.S >= w.Total) { w.S = w.Total; if (w.T.Ends && w.House != null && w.Stage == 0) { w.Stage = 1; w.Wait = 0; PlaceWalker(w, dt); return; } if (!w.Gone && w.T.Ends && w.T.Station != 0) { WentDown++; if (w.Stage == 2) Boarded++; } w.Gone = true; } PlaceWalker(w, dt);
    }
    void PlaceWalker(Walker w, float dt = 10)
    {
        while (w.Seg < w.Pts.Length - 2 && w.S > w.Cum[w.Seg + 1]) w.Seg++; var a = w.Pts[w.Seg]; var b = w.Pts[w.Seg + 1]; float l = Math.Max(0.001f, w.Cum[w.Seg + 1] - w.Cum[w.Seg]); w.Pos = a.Lerp(b, Math.Clamp((w.S - w.Cum[w.Seg]) / l, 0, 1));
        // Two people never share the same line exactly.
        var d = b - a; d.Y = 0; if (w.Room != Vector3.Zero || w.Stepped != Vector3.Zero) { w.Stepped = w.Stepped.MoveToward(w.Room, Math.Min(dt, 1) * 1.1f); w.Pos += w.Stepped; } if (d.LengthSquared() < 1e-6f) return; d = d.Normalized(); w.Pos += new Vector3(-d.Z, 0, d.X) * ((w.P.Seed >> 4) % 100 / 100f - 0.5f) * (w.Stage == 2 ? 0 : w.House != null && !w.T.Ends ? 0.9f * Math.Clamp(w.S / 4, 0, 1) : 0.9f); w.Dir = w.Dir.Lerp(d, Math.Min(1, dt * 7)); w.Dir = w.Dir.LengthSquared() < 0.01f ? d : w.Dir.Normalized();
    }

    bool MayWalk(int node, int leg, bool tired)
    {
        if (node < 0)
        {
            // Across a quiet street between junctions: look both ways first.
            if (!_c.Net.Edges.TryGetValue(-node, out var e)) return true; float s = leg / 10f; if (e.Cross.Length > 0 && e.CrossNear(s, 0.3f)) return Allowed(e, leg); for (int w = 0; w < 2; w++) for (int ln = -1; ln < e.T.Lanes(w); ln++) foreach (var v in Queue(e.Id, w, ln)) { float d = (w == 0 ? s : e.Length - s) - v.Nose; if (d > -v.Len - 1.5f && d < (tired ? 3 : v.V * v.V / 5.5f + 3.5f) && (v.V > 0.4f || d < 1.5f) || !tired && v.V < 0.4f && v.Wait > 4 && d > 0 && d < 5) return false; } return true; // they step out once a driver could still stop, and drivers do
        }
        if (!_c.Net.Nodes.TryGetValue(node, out var n) || leg >= n.Legs.Length) return true; if (n.Control == NodeControl.Signals) { if (!SignalPhase.Stands(n, leg)) return false; float over = n.Legs[leg].E.T.Asphalt * 2 / Brisk, red = SignalPhase.Quiet(n, leg); return SignalPhase.UntilGreen(n, leg) > Math.Max(Math.Min(over, red - 4), 0.55f * red); /* only who can still make it all the way */ /* the first part of the round is theirs; after that nobody steps out any more, and the cars that turn get their share */ } if (tired) return true; var l = n.Legs[leg]; byte way = (byte)(l.AtStart ? 1 : 0); float end = l.E.Length - (l.AtStart ? l.E.CutA : l.E.CutB);
        for (int ln = -1; ln < l.E.T.Lanes(way); ln++) foreach (var v in Queue(l.E.Id, way, ln)) { float d = end - v.S; if (v.V > 2.5f && d > -4 && d < v.V * 1.6f + 4 || v.V < 0.5f && v.Wait > 8 && d > 0 && d < v.Len * 0.5f + 5 && (n.Control == NodeControl.None || v.Stopped)) return false; /* they let somebody who has waited long go first */ }
        foreach (var v in InNode(node)) if (v.To == leg && v.U < v.L * 0.8f || v.From == leg && v.V > 0.5f && v.U < v.Len) return false; return true;
    }

    // ------------------------------------------------------------ vehicles

    /// <summary>For tests: how often each reason kept a car from appearing on this side of a road.</summary>
    public string WhyNot(RoadEdge e, int w) => string.Join(", ", _refused.Where(x => x.Key.Item1 == e.Id * 2 + w).Select(x => $"{x.Key.Item2} x{x.Value}")); public static bool Ask; readonly Dictionary<(int, string), int> _refused = new(); bool No(RoadEdge e, int w, string why) { if (Ask) _refused[(e.Id * 2 + w, why)] = _refused.GetValueOrDefault((e.Id * 2 + w, why)) + 1; return false; }
    /// <summary>"first": the first cars on a road that has none yet, so a jam ahead does not keep them away. "given": the trip, when it has been picked already.</summary>
    bool AddCar(RoadEdge e, int way, Dictionary<int, List<Trip>> from, bool bus, bool seen, float queue, bool first = false, Trip given = null)
    {
        _seeking = false; if (!from.TryGetValue(e.Id, out var l)) return No(e, way, "no trips"); int At(Trip t) { for (int k = 0; k < t.Edges.Length; k++) if (t.Edges[k] == e.Id && t.Dirs[k] == way) return k; return -1; }
        bool gate = seen && !bus && (way == 0 ? e.A : e.B).Outside; /* in at the edge of the map */ var line1 = !seen && !bus ? ForLine(e, way, l) : null; /* the line for an exit gets its cars first, then the lanes beside it */ bool lined = !seen && !bus && InLine(e, way) >= 0.5f; var t = line1 ?? given ?? PickAt(l, e.Id * 2 + way, bus ? seen ? 7 : 6 : seen ? 1 : lined ? 5 : 0, t => seen ? t.Edges[0] == e.Id && t.Dirs[0] == way && (t.From != 0 || gate) : At(t) is >= 0 and var k && !(lined && Exits(t, k)) /* they stand in the line, not beside it */); if (t == null) return No(e, way, "nobody drives this way"); if (!bus && !_c.OnItsSide(t)) return No(e, way, "wrong side"); int i = At(t); if (i < 0 || seen && i != 0) return false; if (line1 == null && !bus && !first && !(_warm > 0 && queue > 0.5f) /* a jam that stands already has its cars in it */ && IntoJam(t, i)) return No(e, way, "jam ahead");
        var p = Rider(t); if (p == null) return No(e, way, "no driver"); var kind = bus ? VehicleKind.Bus : t.Mode == Mode.Truck ? (_r.Next(5) switch { 0 => VehicleKind.SemiTruck, 1 or 2 => VehicleKind.Van, _ => VehicleKind.BoxTruck }) : t.Through ? p.Seed % 7 == 0 ? VehicleKind.SemiTruck : p.Car : p.Seed % 41 == 0 ? VehicleKind.Taxi : p.Car;
        bool enters = gate && t.From == 0; if (seen && !enters) return !bus && t.Mode != Mode.Truck && PullOut(e, t, p, kind); var v = MakeCar(p, t, kind); if (v == null) return false; v.I = i; v.Turn = TurnAhead(v); int lane = PickLane(v, e); if (line1 != null) return StandInLine(v, e, way, (ln, at) => { lane = ln; return Fits(at); }) || No(e, way, "no place in the line"); queue = Math.Max(0, queue - InLine(e, way)); v.Want = lane; if (e.Flex && line1 == null && lane >= LanesNow(e, way)) lane = LanesNow(e, way) - 1; /* cars are parked further back in the turn lane: it gets over by itself */ float line = e.Length - CutOut(e, way), s0 = CutIn(e, way) + v.Len * 0.5f + 1, s1 = line - v.Len * 0.5f - 1;
        if (i == 0 && _c.Buildings.TryGetValue(t.From, out var fb) && fb.Edge == e) s0 = Math.Max(s0, way == 0 ? fb.EdgeS : e.Length - fb.EdgeS); bool last = i == t.Edges.Length - 1; if (last && v.End > 0) s1 = Math.Min(s1, v.End - 6); if (s1 - s0 < 1) return No(e, way, "too short");
        bool hide = e.T.Fast && !enters && !bus && !OldFreeways, soft = false; /* a freeway: nobody appears on it in plain sight */
        if (lane == -1 && s1 < line - Lanes.PocketLength) lane = 0; float s = enters ? s0 : Mathf.Lerp(s0, s1, (float)_r.NextDouble()); if (!enters && _warm > 0 && _c.Creep(e, way) >= 1 && _c.Wavy(e, way) > 0.03f) for (int k = 0; k < 3 && _r.NextDouble() < _c.WaveAt(e, way, s, _rails); k++) s = Mathf.Lerp(s0, s1, (float)_r.NextDouble()); /* more of them stand in a wave than between two */
        // The queue at the end of the road, if there is one, stands bumper to bumper from the stop line back.
        bool slow = _c.Creep(e, way) < 1; /* a slow freeway: nobody stands at the end of this piece, they are all over it */ if (!last && queue > 0.5f && !slow) { int waiting = 0; var q = Queue(e.Id, way, lane); float tail = line - 0.6f; var ahead = way == 0 ? e.B : e.A; int leg = LegOf(ahead, e, way == 1); foreach (var o in InNode(ahead.Id)) if (o.From == leg) tail = Math.Min(tail, line + o.U - o.Len * 0.5f - Gap); /* just gone in, but not clear of the line yet */ for (int k = q.Count - 1; k >= 0 && (q[k].V < 2 || _warm > 0 /* one that rolls keeps nobody from lining up behind it */) && q[k].Nose > tail - 9; k--) { if (q[k].V < 2) waiting++; tail = q[k].Tail - Gap - 0.4f; } int look = hide ? Notice(e, way, Place(e, way, tail - v.Len * 0.5f, 0, out _)) : 0; if (look < 2 && waiting < queue / Lanes.AtLine(e, way)) { s = OffRails(e, way, tail - v.Len * 0.5f, v.Len * 0.5f); v.V = 0; if (s < s0 || lane == -1 && s < line - Lanes.PocketLength || !Fits(s) || !Join(v, e, way, lane, s)) return No(e, way, s < s0 ? "lane full" : "place taken"); v.Lat = Side(e, way, lane, s); v.Pos = Place(e, way, s, v.Lat, out v.Dir); if (look == 1) _fwNew[v] = _clock; Cars.Add(v); Sent(e, way); return true; } }
        if (hide)
        {
            if ((slow || Covered(e, way, Place(e, way, s, 0, out _)) && _c.Wavy(e, way) <= 0.03f) && SameSpot(e, way, lane, s0, s1, v.Len * 0.5f, out float like, out byte paint)) { s = like; if (paint != 255 && p.Tie == null && t.Mode != Mode.Truck) v.Paint = paint; } else if (slow) { float at = s0, wide = 0; foreach (var q in Queue(e.Id, way, lane)) { if (Math.Min(q.Tail, s1) - at > wide) { wide = q.Tail - at; s = Math.Clamp(at + wide * 0.5f, s0, s1); } at = Math.Max(at, q.Nose); } if (s1 - at > wide) s = (at + s1) * 0.5f; } /* the widest gap in the lane, or a full road would refuse nearly everybody */
            if (!Unseen(e, way, s0, s1, ref s)) return No(e, way, "in plain sight"); soft = Notice(e, way, Place(e, way, s, 0, out _)) == 1;
        }
        bool Fits(float s) { if (_crossers.TryGetValue(e.Id, out var feet)) foreach (var q in feet) { float at = (way == 0 ? q.s : e.Length - q.s) - s; if (at > -v.Len * 0.5f - 2 && at < v.Len * 0.5f + 14) return false; } /* not on top of somebody who is crossing */ v.Pos = Place(e, way, s, Side(e, way, lane, s), out v.Dir); foreach (var o in Cars) if (o.Pos.DistanceSquaredTo(v.Pos) < 900 && (o.Edge != e.Id || o.Crossing || o.Parking != 0 || o.Between /* not in its lane yet, or not off ours */) && (o.Pos.DistanceTo(v.Pos) < (o.Len + v.Len) * 0.5f + 0.4f && MathF.Abs((o.Pos - v.Pos).Dot(new Vector3(-v.Dir.Z, 0, v.Dir.X))) < 2.2f)) return false; var c = Flat(v.Pos); var f = Flat(v.Dir).Normalized(); float w = VehicleRenderer.Info(kind).Width * 0.5f + 0.2f; foreach (var m in _manoeuvre) if (m.Pos.DistanceSquaredTo(v.Pos) < 1600) { if (Short(v, m) < 10) return false; float w1 = VehicleRenderer.Info(m.Kind).Width * 0.5f; foreach (var (q, h) in m.Poses) if (Touch(c, f, v.Len * 0.5f + 0.5f, w, q, h, m.Half, w1)) return false; } return true; } // nobody from another road or a driveway is in that spot, or on the way through it
        s = OffRails(e, way, s, v.Len * 0.5f); if (s < s0 || !Fits(s) || !Join(v, e, way, lane, s)) return false; float room = (line - s) * 0.8f; v.V = Math.Min(TopSpeed(v, e) * (enters ? 0.9f : 0.7f) * _c.WaveAt(e, way, s, _rails), MathF.Sqrt(Math.Max(0, 4 * room))); if (!OldTracks) foreach (var x in _c.Crossings) if (x.Road == e) { float to = (way == 0 ? x.S : e.Length - x.S) - x.Before - s - v.Len * 0.5f; if (to > -1) v.V = Math.Min(v.V, MathF.Sqrt(4 * Math.Max(0, to))); } /* it can still stop before the tracks */ var ls = Queue(e.Id, way, lane); int me = ls.IndexOf(v); if (me + 1 < ls.Count) v.V = Math.Min(v.V, MathF.Sqrt(Math.Max(0, 4 * (ls[me + 1].Tail - v.Nose - 1))) + ls[me + 1].V * 0.5f); v.Lat = Side(e, way, lane, s); v.Pos = Place(e, way, s, v.Lat, out v.Dir); if (soft) _fwNew[v] = _clock; Cars.Add(v); Sent(e, way); return true;
    }

    Car MakeCar(Person p, Trip t, VehicleKind kind)
    {
        foreach (int id in t.Edges) if (!_c.Net.Edges.ContainsKey(id)) return null; if (!Allowed(t, 0)) return null; /* planned before a road changed: the next count of the routes knows better */ var v = new Car { P = p, T = t, Kind = kind, Paint = p.Paint, Len = VehicleRenderer.Info(kind).Length, Odo = p.Seed % 50 };
        var last = _c.Net.Edges[t.Edges[^1]]; if (_c.Buildings.TryGetValue(t.To, out var b) && b.Edge == last) { v.End = t.Dirs[^1] == 0 ? b.EdgeS : last.Length - b.EdgeS; v.End = Math.Clamp(v.End, Math.Min(CutIn(last, t.Dirs[^1]) + 6, last.Length - 1), last.Length - 1); /* a very short last street has no room behind its junction */ } return v;
    }

    /// <summary>Two engines for every fire: on their way for as long as the city says the crew is, then in front of the burning building until it is out.</summary>
    void StepEngines(Vector2 at, float reach)
    {
        foreach (var f in _fireLine.Count > 0 ? _c.Blazes.Concat(_fireLine) : _c.Blazes)
        {
            if (f.Station?.Edge == null || f.B.Edge == null || f.Eta < 0 && !f.Crew || !f.Crew && f.Eta > 200) continue; int have = 0; foreach (var v in Cars) { var x = v.Fire; while (x?.Next != null) x = x.Next; if (x == f) have++; } if (have >= 2) continue; var t = _c.Route(f.Station, f.B, Mode.Car, Purpose.Work, false); var crew = Anyone(f.Station.Id * 7 + f.B.Id); if (t == null || crew == null || t.Edges.Any(id => !_c.Net.Edges.ContainsKey(id))) continue;
            // Where they are by now: as far from the fire as the seconds that are left. 11 m/s with bends, junctions and traffic: at 16 they left the station too late and came after the crew had done its work.
            var u = MakeCar(crew, t, have == 0 ? VehicleKind.FireEngine : VehicleKind.Ambulance); if (u == null) continue; float left = f.Crew ? 0 : f.Eta * 11; int i = t.Edges.Length - 1; var e = _c.Net.Edges[t.Edges[i]]; float s = u.End; while (i > 0 && left > s) { left -= s; e = _c.Net.Edges[t.Edges[--i]]; s = e.Length; } s -= left; if (i == 0) { float from = t.Dirs[0] == 0 ? f.Station.EdgeS : e.Length - f.Station.EdgeS; if (s < from - 60) continue; s = Math.Max(s, from); }
            u.I = i; byte way = t.Dirs[i]; s = Math.Clamp(s - have * 13, CutIn(e, way) + u.Len * 0.5f + 1, Math.Max(CutIn(e, way) + u.Len * 0.5f + 1, e.Length - CutOut(e, way) - u.Len * 0.5f - 1)); if (e.C.At(way == 0 ? s : e.Length - s).DistanceTo(at) > reach) continue; u.Urgent = true; u.Fire = f; u.End = Math.Max(4, u.End - have * 13); u.Want = PickLane(u, e); if (!Join(u, e, way, Math.Max(0, u.Want), s)) continue; u.Lat = Side(e, way, u.Lane, s); u.Pos = Place(e, way, s, u.Lat, out u.Dir); Cars.Add(u);
        }
    }
    /// <summary>Whether the junctions on this way, from this leg on, let it through as they are now.</summary>
    public bool Allowed(Trip t, int from)
    {
        for (int i = from; i + 1 < t.Edges.Length; i++)
        {
            if (!_c.Net.Edges.TryGetValue(t.Edges[i], out var e) || !_c.Net.Edges.TryGetValue(t.Edges[i + 1], out var f) || f.ShutFor > 0) return false; var n = t.Dirs[i] == 0 ? e.B : e.A; if (n.Legs.Length < 2 && e != f) return false;
            int a = LegOf(n, e, t.Dirs[i] == 1), b = LegOf(n, f, t.Dirs[i + 1] == 0); if (a < 0 || b < 0 || (a == b ? float.IsInfinity(City.TurnBack(n, a, t.Mode == Mode.Truck)) : !n.May(a, b))) return false;
        }
        return true;
    }
    /// <summary>Finds another way for a car whose own is not allowed any more. False while it is inside a junction or parking: then it is asked again once it is back on a road.</summary>
    bool NewWay(Car v)
    {
        if (v.Crossing || v.Parking != 0) return false; if (!_c.Net.Edges.TryGetValue(v.Edge, out var on) || Allowed(v.T, v.I)) return true; if (Around(on, (byte)v.Way, v.Way == 0 ? v.S : on.Length - v.S, v.T, v.I) is not { } t || !Allowed(t, 0)) return true;
        v.T = t; v.I = 0; v.Turn = TurnAhead(v); v.Want = PickLane(v, on); v.End = -1; v.Ask = 0; if (_c.Buildings.TryGetValue(t.To, out var b) && b.Edge != null && b.Edge.Id == t.Edges[^1]) v.End = Math.Clamp(t.Dirs[^1] == 0 ? b.EdgeS : b.Edge.Length - b.EdgeS, Math.Min(7, b.Edge.Length - 1), b.Edge.Length - 1); return true;
    }
    /// <summary>After roads changed: everyone who can still get there takes another way, the rest are gone with their road.</summary>
    void DropLost()
    {
        // A median, a new sign or joined lanes: the road is still there, but the way over the next junctions may not be allowed any more.
        foreach (var v in Cars) if (v.Line == null && v.Fire == null && !v.Gone && (v.Recheck || Concerned(v.T))) v.Recheck = !NewWay(v);
        bool Bad(Trip t) { if (!Concerned(t)) return false; foreach (int id in t.Edges) if (!_c.Net.Edges.ContainsKey(id)) return true; return false; }
        for (int i = Walkers.Count - 1; i >= 0; i--) if (Bad(Walkers[i].T)) { var w = Walkers[i]; Walkers.RemoveAt(i); if (w == Selected) Reroute(w); }
        foreach (var v in _manoeuvre) if (!_c.Net.Edges.ContainsKey(v.Edge)) GiveBay(v); _manoeuvre.RemoveAll(v => !_c.Net.Edges.ContainsKey(v.Edge));
        for (int i = Cars.Count - 1; i >= 0; i--)
        {
            var v = Cars[i]; if (!Bad(v.T)) continue; var on = _c.Net.Nearest(Flat(v.Pos), 7, out float s, x => !x.T.IsPath); Trip t = null; byte way = 0; if (on != null && v.Line == null && v.Parking == 0) { on.C.Closest(Flat(v.Pos), out _); way = (byte)(new Vector2(v.Dir.X, v.Dir.Z).Dot(on.C.Dir(s)) >= 0 || on.T.OneWay ? 0 : 1); t = Around(on, way, s, v.T, Math.Clamp(v.I, 0, v.T.Edges.Length - 1)); }
            if (t != null) { v.T = t; v.I = 0; v.Crossing = false; v.S = way == 0 ? s : on.Length - s; v.Lane = Math.Clamp(v.Lane, 0, LanesNow(on, way) - 1); v.Want = PickLane(v, on); v.End = -1; GiveBay(v); v.Ask = 0; if (_c.Buildings.TryGetValue(t.To, out var b) && b.Edge != null && b.Edge.Id == t.Edges[^1]) v.End = Math.Clamp(t.Dirs[^1] == 0 ? b.EdgeS : b.Edge.Length - b.EdgeS, Math.Min(7, b.Edge.Length - 1), b.Edge.Length - 1); continue; }
            GiveBay(v); v.Gone = true; _manoeuvre.Remove(v); Cars.RemoveAt(i); if (v == Selected) Reroute(v);
        }
        // Whoever is inside a junction knows its arms by number, and those have just been counted anew. Whose arm is gone fades out where they are.
        foreach (var v in Cars) if (v.Crossing && !v.Gone)
        {
            int next = v.I + 1 < v.T.Edges.Length ? v.I + 1 : 0, w2 = v.T.Dirs[next]; v.From = v.To = -1; if (_c.Net.Nodes.TryGetValue(v.Node.Id, out var n) && _c.Net.Edges.TryGetValue(v.Edge, out var e) && _c.Net.Edges.TryGetValue(v.T.Edges[next], out var f)) { v.Node = n; v.From = LegOf(n, e, v.Way == 1); v.To = LegOf(n, f, w2 == 0); v.NextLane = Math.Min(v.NextLane, f.T.Lanes(w2) - (f.Merge(w2) ? 0 : 1)); }
            if (v.From < 0 || v.To < 0) Vanish(v);
        }
        foreach (var w in Walkers) if (w.Stage == 0 && !w.Deep && Concerned(w.T) && MakeWalker(w.P, w.T) is { } fresh) { w.Pts = fresh.Pts; w.Cum = fresh.Cum; w.Cross = fresh.Cross; w.House = fresh.House; w.Side = fresh.Side; w.Seg = 0; w.S = Math.Min(w.S, w.Total); }
    }

    // ------------------------------------------------------------ picking and following

    public Actor PickAt(Vector3 from, Vector3 dir, float maxDist)
    {
        Actor best = null; float bd = maxDist + 2;
        void Test(Actor a, float r, float up) { var p = a.Pos + Vector3.Up * up - from; float t = p.Dot(dir); if (t < 0 || t > bd) return; float off = (p - dir * t).Length(); if (off < r + t * 0.006f) { bd = t; best = a; } }
        if (Under) { bd = 1e5f; foreach (var w in Walkers) if (w.House != null && w.Pos.Y < w.House.Y - 0.3f) Test(w, 0.75f, 0.95f); if (best != null) return best; bd = maxDist + 2; } foreach (var w in Walkers) if (w.House == null || Shown(w) < 2) Test(w, 0.7f, 0.95f); foreach (var v in Cars) Test(v, Math.Min(2.4f, v.Len * 0.42f), 0.8f); foreach (var i in Idlers) if (i.Show > 0.5f) Test(i, i.Seated ? 0.55f : 0.7f, i.Seated ? 0.75f : 0.95f); return best;
    }

    public void Select(Actor a) { Selected = a; Who = a?.P; _c?.Meet(Who); Inside = null; Following &= a != null; SelectionChanged?.Invoke(); }
    /// <summary>Picks a resident by name from a building's list. They come out of the door on their next errand.</summary>
    public void SelectAt(Person p, Building b) { if (OutNow(p) is { } o) { Select(o); return; } _c.Meet(p); Selected = null; Who = p; Inside = b; _indoors = 2.5f; _lastWhy = b.IsHome ? Purpose.Shop : Purpose.Work; SelectionChanged?.Invoke(); }
    public Vector3? WhereNow => Selected != null ? Selected.Pos : Inside != null ? new Vector3(Inside.FrontMid.X, Inside.Y + 1, Inside.FrontMid.Y) : null;

    void Arrived(Actor a)
    {
        if (a.T.To != 0 && _c.Buildings.TryGetValue(a.T.To, out var b)) { Selected = null; Inside = b; _lastWhy = a.T.Purpose; _indoors = b.IsHome ? 7 : a.T.Purpose is Purpose.Work or Purpose.School ? 12 : 8; }
        else if (_c.Buildings.TryGetValue(a.P.Home, out var h)) { Selected = null; Inside = h; _indoors = 5; _lastWhy = Purpose.Work; } else Select(null);
        SelectionChanged?.Invoke();
    }
    void Reroute(Actor a) { if (_c.Buildings.TryGetValue(a.P.Home, out var h)) { Selected = null; Inside = h; _indoors = 3; SelectionChanged?.Invoke(); } else Select(null); }

    void StepIndoors(float dt)
    {
        if (Inside == null || Who == null) return; if (!_c.Buildings.ContainsKey(Inside.Id)) { if (_c.Buildings.TryGetValue(Who.Home, out var h)) Inside = h; else { Select(null); return; } } if ((_indoors -= dt) > 0) return;
        if (NextTrip(Who, Inside) is { } t && Set(t)) return; _indoors = 6;
    }

    /// <summary>Where they go next: work, a shop or a park that really attracts people from here, or back home.</summary>
    Trip NextTrip(Person p, Building at)
    {
        if (!_c.Buildings.TryGetValue(p.Home, out var home)) return null; Building to; Purpose why; bool back = false;
        if (at != home && !(at.Id == p.Work && _r.Next(4) == 0)) { to = home; why = _lastWhy; back = true; }
        else
        {
            bool work = at == home && p.Work != 0 && _lastWhy != Purpose.Work && _c.Buildings.ContainsKey(p.Work); why = work ? Purpose.Work : _r.Next(3) == 0 ? Purpose.Leisure : Purpose.Shop; to = work ? _c.Buildings[p.Work] : Attraction(at, why) ?? Attraction(at, why == Purpose.Shop ? Purpose.Leisure : Purpose.Shop); if (to == null) { to = p.Work != 0 && at == home ? _c.Buildings.GetValueOrDefault(p.Work) : home; why = Purpose.Work; back = to == home; }
        }
        if (to == null || to == at) return null; var foot = _c.Route(at, to, Mode.Walk, why, back); double chance = foot == null ? 0 : 0.94 * Math.Exp(-Math.Pow(foot.Meters / (p.Wealth == 1 ? 780 : p.Wealth == 2 ? 620 : 460), 1.7)); var t = _r.NextDouble() < chance ? foot : _c.Route(at, to, Mode.Car, why, back) ?? (foot?.Meters < 2600 ? foot : null); if (t != null) t.Wealth = p.Wealth; return t;
    }
    /// <summary>The same pull the traffic equations use: size against distance.</summary>
    Building Attraction(Building at, Purpose why)
    {
        var l = new List<(Building b, float w)>(); float sum = 0; foreach (var b in _c.BuildingsIn(new Rect2(at.Center, Vector2.Zero).Grow(2200))) { if (b.State != BuildState.Active || b.Edge == null || b == at) continue; float m = why == Purpose.Shop ? (b.Civic == null && b.Dev is >= Dev.CS1 and <= Dev.CS3 ? b.Count : 0) : b.Civic != null ? (b.Civic.Park + b.Civic.Culture) * 60 : 0; if (m <= 0) continue; m *= MathF.Exp(-b.Center.DistanceTo(at.Center) / (why == Purpose.Shop ? 620 : 480)); sum += m; l.Add((b, m)); }
        float u = (float)_r.NextDouble() * sum; foreach (var (b, w) in l) { u -= w; if (u <= 0) return b; } return null;
    }

    bool Set(Trip t)
    {
        Actor a;
        if (t.Mode == Mode.Walk) { var w = MakeWalker(Who, t); if (w == null) return false; PlaceWalker(w); Walkers.Add(w); a = w; }
        else { var v = MakeCar(Who, t, Who.Car); if (v == null) return false; var e = _c.Net.Edges[t.Edges[0]]; var b = _c.Buildings[t.From]; if (PullOut(e, t, Who, Who.Car)) { a = Cars[^1]; ((Car)a).Kind = Who.Car; ((Car)a).Paint = Who.Paint; } else
            {
                float s = Math.Clamp(t.Dirs[0] == 0 ? b.EdgeS : e.Length - b.EdgeS, CutIn(e, v.Way) + v.Len * 0.5f, Math.Max(CutIn(e, v.Way) + v.Len * 0.5f, e.Length - CutOut(e, v.Way) - 1)); v.Want = PickLane(v, e); int lane = Math.Max(0, v.Want); if (!Join(v, e, v.Way, lane, s)) return false; v.Lat = Side(e, v.Way, lane, s); v.Pos = Place(e, v.Way, s, v.Lat, out v.Dir); Cars.Add(v); a = v;
            }
        }
        Inside = null; Selected = a; SelectionChanged?.Invoke(); return true;
    }

    /// <summary>One line about what the selected person is doing now.</summary>
    public string Doing()
    {
        if (Who == null) return ""; if (Who.Passing) return Selected is Car { V: < 0.5f } ? "Waiting in traffic on the way through the city" : "Driving through, from one side of the map to the other"; if (Inside != null) return Inside.Id == Who.Home ? "At home" : $"Inside {People.PlaceName(_c, Inside)}"; if (Selected is Idler idle) return Doing(idle); var t = Selected.T; string how = Selected is Walker { Stage: 1 } ? "Waiting for the subway" : Selected is Walker { Stage: 2 } ? "Getting on the subway" : Selected is Walker { Deep: true } ? t.Ends ? "Going down to the subway" : "Coming up from the subway" : Selected is Walker ? "Walking" : t.Mode == Mode.Bus ? "Driving the bus" : t.Mode == Mode.Truck ? "Driving a delivery" : "Driving";
        if (Selected is Car { Node: not null, V: < 0.3f, Crossing: false }) how = "Waiting in traffic"; string to = t.To == Who.Home ? "home" + (t.Purpose == Purpose.Work ? " from work" : t.Purpose == Purpose.Shop ? " from the shops" : t.Purpose == Purpose.School ? " after the school run" : " from a day out") : (t.Purpose == Purpose.Work ? "to work at " : t.Purpose == Purpose.School ? "a child to " : "to ") + People.PlaceName(_c, t.To); return $"{how} {to}";
    }
}
