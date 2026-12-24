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
    public Vector3[] Pts; public float[] Cum; public (int seg, int node, int leg)[] Cross; public float S, V, Pace, Phase, Wait; public int Seg; public bool Phone;
    public float Total => Cum[^1];
    public override void Ahead(City c, List<Vector3> l) { l.Add(Pos); for (int i = Seg + 1; i < Pts.Length; i++) l.Add(Pts[i]); }
}

public sealed class Car : Actor
{
    public VehicleKind Kind; public byte Paint; public int I, Lane; public float S, V, Lat, Odo, Steer, Len, Wait, Hold, End = -1; public bool Crossing, Stopped; public CarLights Lights; public float Turn;
    // Curve through the junction
    public Vector3 A, B, C, D; public float L, U; public RoadNode Node; public int NextLane, From, To;
    public int Edge => T.Edges[I]; public byte Way => T.Dirs[I];
    public override void Ahead(City c, List<Vector3> l)
    {
        l.Add(Pos);
        for (int k = Crossing ? I + 1 : I; k < T.Edges.Length; k++)
        {
            if (!c.Net.Edges.TryGetValue(T.Edges[k], out var e)) return; float s0 = k == I && !Crossing ? S : T.Dirs[k] == 0 ? e.CutA : e.CutB, s1 = k == T.Edges.Length - 1 && End > 0 ? End : e.Length; int n = Math.Max(1, (int)((s1 - s0) / 8)); if (s1 <= s0) continue;
            for (int q = 0; q <= n; q++) l.Add(Life.Place(e, T.Dirs[k], Mathf.Lerp(s0, s1, q / (float)n), e.T.LaneOffset(0), out _));
        }
    }
}

/// <summary>
/// Everything that moves. The simulation has no individual people; this layer replays trips that its traffic equations
/// produced, so a car or a person is only ever on a road, and with a goal, that the numbers put them on.
/// </summary>
public partial class Life : Node3D
{
    City _c; PedRenderer _pr; VehicleRenderer _vr; readonly Random _r = new(77);
    public readonly List<Walker> Walkers = new(); public readonly List<Car> Cars = new(); readonly List<(Vector3 p, Vector3 d, VehicleKind k, byte paint)> _parked = new();
    PedInst[] _pi = new PedInst[256]; VehicleInst[] _vi = new VehicleInst[512];
    readonly Dictionary<long, List<Car>> _lanes = new(); readonly Stack<List<Car>> _pool = new(); readonly HashSet<(int, int)> _onCross = new(); readonly Dictionary<int, List<Car>> _inNode = new();
    float _clock; int _roads = -1; float _warm = 2, _scan, _parkScan; Vector2 _warmAt; readonly List<(RoadEdge e, float cars, float walk, float bus)> _near = new(); readonly Dictionary<int, (int c, int w, int b)> _count = new();

    // The person the player picked, also while they are indoors.
    public Actor Selected { get; private set; } public Person Who { get; private set; } public Building Inside { get; private set; } float _indoors; Purpose _lastWhy;
    public bool Following; public event Action SelectionChanged;

    public YardView Yards;
    public void Init(City c, PedRenderer p, VehicleRenderer v) { _c = c; _pr = p; _vr = v; }
    public void Clear() { Walkers.Clear(); Cars.Clear(); _parked.Clear(); Select(null); _warm = 2; _roads = -1; }

    static (int cars, int peds, float reach, float feet) Limits => Gfx.Preset switch { GfxPreset.Low => (110, 90, 420, 170), GfxPreset.Medium => (210, 180, 620, 240), GfxPreset.High => (420, 420, 950, 340), _ => (2800, 3200, 2600, 900) }; public static double StepMs, StepWorst;

    // ------------------------------------------------------------ frame

    public void Step(float dt, Vector3 focus, Vector3 cam, float camDist, float night)
    {
        long t0 = System.Diagnostics.Stopwatch.GetTimestamp(); var (maxCars, maxPeds, reach, feet) = Limits; var at = new Vector2(focus.X, focus.Z); float busy = 1 - 0.6f * night;
        if (_roads != _c.RoadsVersion) { _roads = _c.RoadsVersion; DropLost(); _parkScan = 0; }
        if (at.DistanceTo(_warmAt) > reach * 0.45f) { _warm = 1; _warmAt = at; } _warm -= dt;
        dt = Math.Min(dt, 0.1f); float move = _c.Paused ? 0 : dt * (_c.Speed == 1 ? 1 : _c.Speed == 2 ? 1.5f : 2.2f);
        bool near = camDist < Math.Max(2600, reach * 1.8f); _clock += dt;
        if ((_scan -= dt) <= 0) { _scan = 0.4f; Scan(at, reach, feet, busy); }
        if ((_parkScan -= dt) <= 0) { _parkScan = 1.5f; if (camDist < 900 * Math.Max(1, Gfx.Reach * 0.7f)) Park(at, Math.Min(reach, 420 * Math.Max(1, Gfx.Reach * 0.8f))); else _parked.Clear(); }
        if (near) { Spawn(at, maxCars, maxPeds, cam); }
        SortLanes(); _onCross.Clear(); foreach (var w in Walkers) if (CrossAt(w, out var x)) _onCross.Add((x.node, x.leg));
        if (move > 0) { foreach (var w in Walkers) StepWalker(w, move); foreach (var v in Cars) StepCar(v, move); StepIndoors(move); }
        for (int i = Walkers.Count - 1; i >= 0; i--) { var w = Walkers[i]; if (w.Gone || (w != Selected && Flat(w.Pos).DistanceTo(at) > feet * 1.35f)) { Walkers.RemoveAt(i); if (w == Selected) Arrived(w); } }
        for (int i = Cars.Count - 1; i >= 0; i--) { var v = Cars[i]; if (v.Gone || (v != Selected && Flat(v.Pos).DistanceTo(at) > reach * 1.3f)) { Cars.RemoveAt(i); if (v == Selected) Arrived(v); } }
        Draw(cam); double ms = System.Diagnostics.Stopwatch.GetElapsedTime(t0).TotalMilliseconds; StepMs += (ms - StepMs) * 0.05; StepWorst = Math.Max(StepWorst, ms);
    }
    static Vector2 Flat(Vector3 v) => new(v.X, v.Z);

    void Draw(Vector3 cam)
    {
        if (_pi.Length < Walkers.Count) _pi = new PedInst[Walkers.Count * 2]; int n = 0;
        foreach (var w in Walkers)
        {
            var anim = w.V < 0.15f ? (w.Phone ? PedAnim.Phone : PedAnim.Idle) : w.V > 1.75f ? PedAnim.WalkFast : PedAnim.Walk;
            _pi[n++] = new PedInst { Pos = w.Pos, Dir = w.Dir, Avatar = w.P.Avatar, Anim = anim, Phase = w.Phase, Tint = w.P.Tint, Scale = w.P.Scale, Highlight = w == Selected && !Following };
        }
        foreach (var q in _c.Props) if (q.What == PropKind.Person && q.Pos.DistanceSquaredTo(cam) < 250000) { if (n >= _pi.Length) Array.Resize(ref _pi, n * 2 + 64); _pi[n++] = new PedInst { Pos = q.Pos, Dir = new Vector3(MathF.Cos(q.Turn), 0, MathF.Sin(q.Turn)), Avatar = (byte)(q.Type % PedRenderer.Avatars.Length), Anim = q.Tint % 4 == 0 ? PedAnim.Phone : PedAnim.Idle, Phase = q.Pos.X + _clock, Tint = q.Tint, Scale = 1 }; }
        _pr.SetFrame(_pi.AsSpan(0, n), cam);
        int m = Cars.Count + _parked.Count + _c.Props.Count; if (_vi.Length < m) _vi = new VehicleInst[m * 2]; n = 0; var dark = Gfx.Night > 0.35f ? CarLights.Head : CarLights.None;
        foreach (var v in Cars) _vi[n++] = new VehicleInst { Pos = v.Pos, Dir = v.Dir, Kind = v.Kind, Paint = v.Paint, Steer = v.Steer, Odometer = v.Odo, Lights = v.Lights | dark, Highlight = v == Selected && !Following };
        foreach (var (p, d, k, c) in _parked) _vi[n++] = new VehicleInst { Pos = p, Dir = d, Kind = k, Paint = c };
        foreach (var q in _c.Props) if (q.What == PropKind.Car) _vi[n++] = new VehicleInst { Pos = q.Pos, Dir = new Vector3(MathF.Cos(q.Turn), 0, MathF.Sin(q.Turn)), Kind = (VehicleKind)q.Type, Paint = q.Tint };
        _vr.SetFrame(_vi.AsSpan(0, n), cam);
    }

    // ------------------------------------------------------------ how many belong here

    void Scan(Vector2 at, float reach, float feet, float busy)
    {
        _near.Clear(); _count.Clear();
        foreach (var v in Cars) { var q = _count.GetValueOrDefault(v.Edge); if (v.Kind == VehicleKind.Bus) q.b++; else q.c++; _count[v.Edge] = q; }
        foreach (var w in Walkers) { if (w.Seg < 0) continue; var e = _c.Net.Nearest(Flat(w.Pos), 20, out _); if (e == null) continue; var q = _count.GetValueOrDefault(e.Id); q.w++; _count[e.Id] = q; }
        foreach (var e in _c.Net.EdgesIn(new Rect2(at, Vector2.Zero).Grow(reach)))
        {
            e.C.Closest(at, out float d); if (d > reach) continue; float L = e.Length;
            // Vehicles a day over a 13 hour day gives the flow; flow over speed gives how many are on this stretch at once. Tripled so streets read as lived in.
            float flow = (Gfx.Preset == GfxPreset.Ultra ? 5f : 3f) / 46800f * busy, cars = e.T.IsPath ? 0 : Math.Min(e.TotalCars * flow * L / (e.T.SpeedKmh / 3.6f * 0.7f), L / 13f * (e.T.OneWay ? e.T.Fwd : 2)), walk = d < feet && e.T.HasWalk ? Math.Min((e.Walkers[0] + e.Walkers[1]) * flow * 1.3f * L / 1.35f, L / 3f) : 0;
            _near.Add((e, cars, walk, e.Bus ? Math.Min(e.BusRiders * flow * L / 9f / 14f, 1) : 0));
        }
    }

    void Spawn(Vector2 at, int maxCars, int maxPeds, Vector3 cam)
    {
        if (_near.Count == 0) return; int tries = Math.Max(1, maxCars / 210) * (_warm > 0 ? 60 : 4); var view = GetViewport().GetCamera3D();
        for (int k = 0; k < tries; k++)
        {
            var (e, cars, walk, bus) = _near[_r.Next(_near.Count)]; if (!_c.Net.Edges.ContainsKey(e.Id)) continue; var have = _count.GetValueOrDefault(e.Id);
            bool seen = _warm <= 0 && view != null && e.Pos(e.Length / 2).DistanceTo(cam) < 420 && view.IsPositionInFrustum(e.Pos(e.Length / 2));
            if (Cars.Count < maxCars && Chance(cars - have.c) && AddCar(e, _c.Traffic.CarTrips, false, seen)) { have.c++; _count[e.Id] = have; }
            if (Cars.Count < maxCars && Chance(bus - have.b) && AddCar(e, _c.Traffic.BusTrips, true, seen)) { have.b++; _count[e.Id] = have; }
            if (Walkers.Count < maxPeds && Chance(walk - have.w) && AddWalker(e, seen)) { have.w++; _count[e.Id] = have; }
        }
    }
    bool Chance(float lack) => lack > 0 && (lack >= 1 || _r.NextDouble() < lack);

    static Trip PickTrip(Random r, List<Trip> l, Func<Trip, bool> ok)
    {
        float sum = 0; foreach (var t in l) if (ok(t)) sum += t.Weight + 0.1f; if (sum <= 0) return null; float u = (float)r.NextDouble() * sum; foreach (var t in l) if (ok(t)) { u -= t.Weight + 0.1f; if (u <= 0) return t; } return null;
    }

    // ------------------------------------------------------------ who is it

    Person Rider(Trip t)
    {
        int home = t.Purpose == Purpose.Freight ? 0 : t.Back ? t.To : t.From;
        if (home == 0)
        {
            // Lorry drivers live wherever somebody commutes to that yard from, or anywhere modest.
            int yard = t.From != 0 ? t.From : t.To; foreach (var x in _c.Traffic.Trips) if (x.Purpose == Purpose.Work && (x.Back ? x.From : x.To) == yard) { home = x.Back ? x.To : x.From; break; }
            if (home == 0) { var hs = _c.Traffic.Trips; for (int i = 0; i < 40 && hs.Count > 0; i++) { var x = hs[(yard * 31 + i) % hs.Count]; if (x.Purpose != Purpose.Freight) { home = x.Back ? x.To : x.From; break; } } }
        }
        if (!_c.Buildings.TryGetValue(home, out var h) || !h.IsHome || h.Count < 1) return null;
        for (int i = 0; i < 6; i++)
        {
            var p = People.Of(_c, h, _r.Next(h.Count)); int dest = t.Back ? t.From : t.To;
            // Someone the player knows is only ever in one place, and only goes to their own job.
            if (p.Tie != null && (p == Who || Walkers.Any(w => w.P == p) || Cars.Any(v => v.P == p) || t.Purpose == Purpose.Work && p.Work != dest)) continue;
            if (t.Purpose == Purpose.Work) { if (p.Retired) continue; if (p.Work != dest && dest != 0 && _c.Buildings.TryGetValue(dest, out var job)) { if (i < 4) continue; p.Work = dest; p.Job = People.JobTitle(job, p.Wealth, new Random(p.Seed)); } }
            return p;
        }
        return null;
    }

    // ------------------------------------------------------------ people on foot

    bool AddWalker(RoadEdge e, bool seen)
    {
        if (!_c.Traffic.WalkTrips.TryGetValue(e.Id, out var l)) return false; var t = PickTrip(_r, l, t => !seen || t.Edges[0] == e.Id); if (t == null) return false; var p = Rider(t); if (p == null) return false;
        var w = MakeWalker(p, t); if (w == null) return false;
        if (!seen)
        {
            // Somewhere along the part of the way that lies on this road.
            float a = -1, b = 0; for (int i = 0; i < w.Pts.Length; i++) { e.C.Closest(Flat(w.Pts[i]), out float d); if (d < e.T.Half + 1) { if (a < 0) a = w.Cum[i]; b = w.Cum[i]; } } if (a < 0) return false; w.S = Mathf.Lerp(a, b, (float)_r.NextDouble());
        }
        PlaceWalker(w); Walkers.Add(w); return true;
    }

    Walker MakeWalker(Person p, Trip t)
    {
        var pts = new List<Vector3>(); var cross = new List<(int, int, int)>(); if (!WalkLine(t, pts, cross) || pts.Count < 2) return null; var cum = new float[pts.Count]; for (int i = 1; i < cum.Length; i++) cum[i] = cum[i - 1] + pts[i].DistanceTo(pts[i - 1]); if (cum[^1] < 2) return null;
        var a = PedRenderer.Avatars[p.Avatar]; return new Walker { P = p, T = t, Pts = pts.ToArray(), Cum = cum, Cross = cross.ToArray(), Pace = PedRenderer.AnimSpeed(PedAnim.Walk, a.Female) * (0.9f + 0.2f * (p.Seed % 100) / 100f) * (p.Age > 66 ? 0.82f : 1), Phase = (float)_r.NextDouble() * 5, Phone = p.Seed % 5 == 0 };
    }

    /// <summary>The exact line somebody walks: door, pavement, corners and crossings, foot paths, door.</summary>
    bool WalkLine(Trip t, List<Vector3> pts, List<(int, int, int)> cross)
    {
        const float K = 0.14f; int side = 1; _c.Buildings.TryGetValue(t.From, out var fb); _c.Buildings.TryGetValue(t.To, out var tb); int last = t.Edges.Length - 1; float from = 0;
        void Add(Vector2 p, float y) { var v = new Vector3(p.X, y, p.Y); if (pts.Count == 0 || pts[^1].DistanceSquaredTo(v) > 0.04f) pts.Add(v); }
        for (int i = 0; i <= last; i++)
        {
            if (!_c.Net.Edges.TryGetValue(t.Edges[i], out var e)) return false; int dir = t.Dirs[i] == 0 ? 1 : -1; float to = dir > 0 ? e.Length : 0;
            if (i == 0)
            {
                from = fb?.Edge == e ? fb.EdgeS : dir > 0 ? 0 : e.Length; if (fb?.Edge == e) { side = fb.EdgeSide; var door = fb.FrontMid - fb.Front * 1.5f; Add(door, fb.Y + 0.05f); Add(fb.FrontMid, fb.Y + 0.08f); }
            }
            float off = e.T.IsPath ? e.T.WalkOffset * dir : e.T.WalkOffset * side; Vector2 inP = default; int corner = -1; RoadNode n = null; RoadEdge e2 = null; int dir2 = 0;
            if (i == last) { if (tb?.Edge == e) to = tb.EdgeS; }
            else
            {
                n = dir > 0 ? e.B : e.A; if (!_c.Net.Edges.TryGetValue(t.Edges[i + 1], out e2)) return false; dir2 = t.Dirs[i + 1] == 0 ? 1 : -1; if ((dir2 > 0 ? e2.A : e2.B) != n) return false;
                corner = Port(n, e, dir < 0, side, out inP); to = e.C.Closest(inP, out _);
            }
            if (i == last && tb?.Edge == e && !e.T.IsPath && tb.EdgeSide != side && last == 0) { side = tb.EdgeSide; }
            float len = MathF.Abs(to - from); int steps = Math.Max(1, (int)(len / (e.C.IsArc ? 2.5f : 9f)));
            for (int q = 0; q <= steps; q++) { float s = Mathf.Lerp(from, to, q / (float)steps); Add(e.C.Offset(s, off), e.HeightAt(s) + K); }
            if (i == last)
            {
                if (tb?.Edge != e) break; if (!e.T.IsPath && tb.EdgeSide != side) Add(e.C.Offset(to, e.T.WalkOffset * tb.EdgeSide), e.HeightAt(to) + K);
                Add(tb.FrontMid, tb.Y + 0.08f); Add(tb.FrontMid - tb.Front * 1.5f, tb.Y + 0.05f); break;
            }
            // Around the corners of the junction to the side of the next road that needs the fewest crossings.
            int k = n.Legs.Length; int leg2 = Array.FindIndex(n.Legs, x => x.E == e2 && x.AtStart == (dir2 > 0)); int s2 = side; Vector2 outP;
            if (k < 2 || corner < 0) { s2 = 1; if (!e2.T.IsPath && leg2 >= 0) { Port(n, e2, dir2 > 0, 1, out var pa); Port(n, e2, dir2 > 0, -1, out var pb); s2 = pa.DistanceSquaredTo(inP) <= pb.DistanceSquaredTo(inP) ? 1 : -1; } Port(n, e2, dir2 > 0, s2, out outP); if (k == 0 && n.PathLegs.Length > 2) Add(n.P.Lerp((inP + outP) / 2, 0.5f), n.Y + K); }
            else
            {
                int c1 = Port(n, e2, dir2 > 0, 1, out var pa), c2 = e2.T.IsPath ? c1 : Port(n, e2, dir2 > 0, -1, out _); int Turns(int a, int b) { int f = Mathf.PosMod(b - a, k); return f <= k - f ? f : f - k; }
                int t1 = Turns(corner, c1), t2 = Turns(corner, c2); bool one = Math.Abs(t1) < Math.Abs(t2) || (Math.Abs(t1) == Math.Abs(t2) && side == 1); int go = one ? t1 : t2; s2 = one ? 1 : -1; Port(n, e2, dir2 > 0, s2, out outP); int c = corner;
                for (; go != 0; go -= Math.Sign(go))
                {
                    // Corner c lies between leg c and leg c+1: forward crosses leg c+1, backward leg c.
                    int leg = go > 0 ? (c + 1) % k : c, nc = Mathf.PosMod(c + Math.Sign(go), k); var a = n.Legs[c].WalkCorner; var b = n.Legs[nc].WalkCorner; Add(a, n.Y + K); int at = Math.Max(0, pts.Count - 1); var u = (b - a).Normalized(); float w = a.DistanceTo(b), step = Math.Min(2.1f, w * 0.2f);
                    Add(a + u * step, n.Y + 0.02f); Add(b - u * step, n.Y + 0.02f); Add(b, n.Y + K); cross.Add((at, n.Id, leg)); c = nc;
                }
            }
            side = s2; from = e2.C.Closest(outP, out _);
        }
        return true;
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

    void StepWalker(Walker w, float dt)
    {
        float want = w.Pace; foreach (var c in w.Cross) { float d = w.Cum[c.seg] - w.S; if (d < -0.2f || d > 1.0f) continue; if (!MayWalk(c.node, c.leg, w.Wait > 9)) { want = 0; w.Wait += dt; } break; }
        if (want > 0) w.Wait = 0; w.V = Mathf.MoveToward(w.V, want, dt * 3.5f); w.S += w.V * dt; w.Phase += w.V > 0.15f ? dt * w.V / Math.Max(0.4f, w.Pace) * (w.Pace / PedRenderer.AnimSpeed(PedAnim.Walk, w.P.Female)) : dt;
        if (w.S >= w.Total) { w.S = w.Total; w.Gone = true; } PlaceWalker(w, dt);
    }
    void PlaceWalker(Walker w, float dt = 10)
    {
        while (w.Seg < w.Pts.Length - 2 && w.S > w.Cum[w.Seg + 1]) w.Seg++; var a = w.Pts[w.Seg]; var b = w.Pts[w.Seg + 1]; float l = Math.Max(0.001f, w.Cum[w.Seg + 1] - w.Cum[w.Seg]); w.Pos = a.Lerp(b, Math.Clamp((w.S - w.Cum[w.Seg]) / l, 0, 1));
        // Two people never share the same line exactly.
        var d = b - a; d.Y = 0; if (d.LengthSquared() < 1e-6f) return; d = d.Normalized(); w.Pos += new Vector3(-d.Z, 0, d.X) * ((w.P.Seed >> 4) % 100 / 100f - 0.5f) * 0.9f; w.Dir = w.Dir.Lerp(d, Math.Min(1, dt * 7)); w.Dir = w.Dir.LengthSquared() < 0.01f ? d : w.Dir.Normalized();
    }

    bool MayWalk(int node, int leg, bool tired)
    {
        if (!_c.Net.Nodes.TryGetValue(node, out var n) || leg >= n.Legs.Length) return true; if (n.Control == NodeControl.Signals) return SignalPhase.State(n, leg) == 2; if (tired) return true; var l = n.Legs[leg]; byte way = (byte)(l.AtStart ? 1 : 0); float end = l.E.Length - (l.AtStart ? l.E.CutA : l.E.CutB);
        for (int ln = 0; ln < Math.Max(l.E.T.Fwd, l.E.T.Back); ln++) if (_lanes.TryGetValue(Key(l.E.Id, way, ln), out var cars)) foreach (var v in cars) { float d = end - v.S; if (v.V > 2.5f && d > -4 && d < v.V * 1.6f + 4) return false; }
        return !_inNode.TryGetValue(node, out var ins) || !ins.Any(v => v.To == leg && v.U < v.L * 0.8f);
    }

    // ------------------------------------------------------------ vehicles

    static long Key(int e, int way, int lane) => (long)e * 16 + way * 8 + lane;

    void SortLanes()
    {
        foreach (var l in _lanes.Values) { l.Clear(); _pool.Push(l); } _lanes.Clear(); foreach (var l in _inNode.Values) { l.Clear(); _pool.Push(l); } _inNode.Clear();
        foreach (var v in Cars)
        {
            if (v.Crossing) { if (!_inNode.TryGetValue(v.Node.Id, out var x)) _inNode[v.Node.Id] = x = _pool.Count > 0 ? _pool.Pop() : new(); x.Add(v); }
            else { long k = Key(v.Edge, v.Way, v.Lane); if (!_lanes.TryGetValue(k, out var l)) _lanes[k] = l = _pool.Count > 0 ? _pool.Pop() : new(); l.Add(v); }
        }
        foreach (var l in _lanes.Values) l.Sort((a, b) => a.S.CompareTo(b.S));
    }

    public static Vector3 Place(RoadEdge e, int way, float s, float lat, out Vector3 dir)
    {
        float cs = way == 0 ? s : e.Length - s, sg = way == 0 ? 1 : -1; var p = e.C.Offset(cs, lat * sg); var d = e.C.Dir(cs) * sg; dir = new Vector3(d.X, e.Grade(cs) * sg, d.Y).Normalized(); return new Vector3(p.X, e.HeightAt(cs), p.Y);
    }
    static float CutIn(RoadEdge e, int way) => way == 0 ? e.CutA : e.CutB;
    static float CutOut(RoadEdge e, int way) => way == 0 ? e.CutB : e.CutA;
    static int LegOf(RoadNode n, RoadEdge e, bool atStart) => Array.FindIndex(n.Legs, l => l.E == e && l.AtStart == atStart);

    bool AddCar(RoadEdge e, Dictionary<int, List<Trip>> from, bool bus, bool seen)
    {
        if (!from.TryGetValue(e.Id, out var l)) return false; var t = PickTrip(_r, l, t => !seen || (t.Edges[0] == e.Id && t.From != 0)); if (t == null) return false;
        var p = Rider(t); if (p == null) return false; int i = Array.IndexOf(t.Edges, e.Id); var kind = bus ? VehicleKind.Bus : t.Mode == Mode.Truck ? (_r.Next(3) == 0 ? VehicleKind.SemiTruck : _r.Next(3) == 0 ? VehicleKind.Van : VehicleKind.BoxTruck) : p.Seed % 41 == 0 ? VehicleKind.Taxi : p.Car;
        var v = MakeCar(p, t, kind); if (v == null) return false; v.I = i; float s0 = CutIn(e, v.Way) + 1, s1 = e.Length - CutOut(e, v.Way) - 1;
        if (i == 0 && _c.Buildings.TryGetValue(t.From, out var fb) && fb.Edge == e) { float d = v.Way == 0 ? fb.EdgeS : e.Length - fb.EdgeS; s0 = Math.Max(s0, d); } if (i == t.Edges.Length - 1 && v.End > 0) s1 = Math.Min(s1, v.End - 5); if (s1 - s0 < 2) return false;
        v.S = seen ? s0 : Mathf.Lerp(s0, s1, (float)_r.NextDouble()); v.Lane = PickLane(v); v.Lat = e.T.LaneOffset(v.Lane);
        if (_lanes.TryGetValue(Key(e.Id, v.Way, v.Lane), out var ln)) foreach (var o in ln) if (MathF.Abs(o.S - v.S) < (o.Len + v.Len) * 0.5f + 5) return false;
        v.V = seen ? 0 : e.T.SpeedKmh / 3.6f * 0.6f; v.Pos = Place(e, v.Way, v.S, v.Lat, out v.Dir); Cars.Add(v); return true;
    }

    Car MakeCar(Person p, Trip t, VehicleKind kind)
    {
        foreach (int id in t.Edges) if (!_c.Net.Edges.ContainsKey(id)) return null; var v = new Car { P = p, T = t, Kind = kind, Paint = p.Paint, Len = VehicleRenderer.Info(kind).Length, Odo = p.Seed % 50 };
        var last = _c.Net.Edges[t.Edges[^1]]; if (_c.Buildings.TryGetValue(t.To, out var b) && b.Edge == last) { v.End = t.Dirs[^1] == 0 ? b.EdgeS : last.Length - b.EdgeS; v.End = Math.Clamp(v.End, CutIn(last, t.Dirs[^1]) + 6, last.Length - 1); } return v;
    }

    /// <summary>Signed turn at the end of the current road: positive right.</summary>
    float TurnAhead(Car v)
    {
        if (v.I + 1 >= v.T.Edges.Length || !_c.Net.Edges.TryGetValue(v.Edge, out var e) || !_c.Net.Edges.TryGetValue(v.T.Edges[v.I + 1], out var f)) return 0;
        Place(e, v.Way, e.Length - CutOut(e, v.Way), 0, out var a); int w2 = v.T.Dirs[v.I + 1]; Place(f, w2, CutIn(f, w2), 0, out var b); return MathF.Atan2(a.X * b.Z - a.Z * b.X, a.X * b.X + a.Z * b.Z);
    }
    int PickLane(Car v)
    {
        var e = _c.Net.Edges[v.Edge]; int n = v.Way == 0 ? e.T.Fwd : e.T.Back; v.Turn = TurnAhead(v); if (n <= 1) return 0; return v.Turn > 0.6f ? n - 1 : v.Turn < -0.6f ? 0 : v.Kind is VehicleKind.Bus or VehicleKind.SemiTruck ? n - 1 : (v.P.Seed + v.I) % n;
    }

    void StepCar(Car v, float dt)
    {
        if (!_c.Net.Edges.TryGetValue(v.Edge, out var e)) { v.Gone = true; return; } v.Lights = CarLights.None;
        if (v.Crossing) { StepCrossing(v, dt); return; }
        bool last = v.I == v.T.Edges.Length - 1; float stop = e.Length - CutOut(e, v.Way), v0 = e.T.SpeedKmh / 3.6f * (0.86f + 0.2f * (v.P.Seed % 97) / 97f), gap = 1e9f, lead = 0; if (e.C.IsArc) v0 = Math.Min(v0, MathF.Sqrt(2.6f * e.C.R)); if (v.Kind is VehicleKind.SemiTruck or VehicleKind.Bus or VehicleKind.BoxTruck or VehicleKind.GarbageTruck) v0 *= 0.85f;
        float nose = v.S + v.Len * 0.5f;
        // The car in front, on this road or just past the junction.
        if (_lanes.TryGetValue(Key(e.Id, v.Way, v.Lane), out var lane)) { int k = lane.IndexOf(v); if (k >= 0 && k + 1 < lane.Count) { var o = lane[k + 1]; gap = o.S - o.Len * 0.5f - nose; lead = o.V; } }
        float brake = v.V * v.V / 5f + 8; bool halt = false;
        if (last)
        {
            if (v.End > 0) { if (v.End - nose < brake + 10) { Take(v.End - v.S + 0.8f, 0); if (v.End - v.S < 12) v.Lights |= CarLights.Right; } }
            else if (v.S >= e.Length - 2) { v.Gone = true; return; }
        }
        else
        {
            var n = v.Way == 0 ? e.B : e.A; float line = stop - nose - (n.Zebra ? 3.2f : 0.9f);
            if (line < brake + 14)
            {
                float turn = v.Turn; if (MathF.Abs(turn) > 0.45f) { float vt = MathF.Abs(turn) > 1.2f ? 4.6f : 7f; v0 = Math.Min(v0, MathF.Sqrt(vt * vt + 4.4f * Math.Max(0, line))); if (line < 32) v.Lights |= turn > 0 ? CarLights.Right : CarLights.Left; }
                if (!MayGo(v, e, n, line, dt)) { halt = true; if (line > -v.Len * 0.5f) Take(Math.Max(line + 1.6f, 0.2f), 0); }
                // Queue behind whoever is still turning ahead of us.
                if (_inNode.TryGetValue(n.Id, out var ins)) foreach (var o in ins) if (o.From == LegOf(n, e, v.Way == 1) && o.NextLane >= 0 && gap > 40) Take(stop - nose + o.U - o.Len * 0.5f, o.V);
            }
            if (!halt && v.S >= stop - 0.01f) { Enter(v, e, n); return; }
        }
        void Take(float g, float vl) { if (g < gap) { gap = g; lead = vl; } }
        float s = 1.8f + v.V * 1.05f + v.V * (v.V - lead) / 5.0f; float a = 2.4f * (1 - MathF.Pow(v.V / Math.Max(0.5f, v0), 4) - (gap < 1e8f ? MathF.Pow(Math.Max(s, 1.8f) / Math.Max(gap, 0.3f), 2) : 0)); a = Math.Clamp(a, -8, 2.4f);
        if (a < -0.7f || v.V < 0.2f) v.Lights |= CarLights.Brake; v.V = Math.Max(0, v.V + a * dt); float ds = v.V * dt; if (halt) ds = Math.Min(ds, Math.Max(0, stop - v.S - 0.02f)); v.S += ds; v.Odo += ds;
        if (last && v.End > 0 && v.End - v.S < 2.2f && v.V < 0.4f) { v.Hold += dt; v.Lights |= CarLights.Left | CarLights.Right; if (v.Hold > 1.6f) v.Gone = true; }
        // Drift into the lane, and over to the kerb at the end.
        float lat = e.T.LaneOffset(v.Lane); if (last && v.End > 0 && v.End - v.S < 26 && e.T.Parking > 0) lat = e.T.Asphalt - 1.25f; float was = v.Lat; v.Lat = Mathf.MoveToward(v.Lat, lat, Math.Min(1.5f, v.V * 0.16f) * dt); var pd = v.Dir; v.Pos = Place(e, v.Way, v.S, v.Lat, out var d); if (ds > 0.001f) { var r = new Vector3(-d.Z, 0, d.X); d = (d + r * ((v.Lat - was) / Math.Max(ds, 0.01f))).Normalized(); }
        v.Dir = pd.Lerp(d, Math.Min(1, dt * 12)).Normalized(); SteerFrom(v, pd, ds, dt);
    }

    static void SteerFrom(Car v, Vector3 before, float ds, float dt)
    {
        if (ds < 0.002f) return; float turn = before.X * v.Dir.Z - before.Z * v.Dir.X; float st = Math.Clamp(-MathF.Atan(VehicleRenderer.Info(v.Kind).Wheelbase * turn / ds), -0.6f, 0.6f); v.Steer = Mathf.Lerp(v.Steer, st, Math.Min(1, dt * 6));
    }

    bool MayGo(Car v, RoadEdge e, RoadNode n, float line, float dt)
    {
        int leg = LegOf(n, e, v.Way == 1); if (leg < 0) return true; var f = _c.Net.Edges.GetValueOrDefault(v.T.Edges[v.I + 1]); if (f == null) return true; int w2 = v.T.Dirs[v.I + 1], outLeg = LegOf(n, f, w2 == 0);
        if (_onCross.Contains((n.Id, leg)) || _onCross.Contains((n.Id, outLeg))) { v.Wait += dt; return v.Wait > 14; }
        if (n.Shape is JunctionShape.Through or JunctionShape.Bend or JunctionShape.Taper) { v.Wait = 0; return true; }
        if (n.Control == NodeControl.Signals) { int st = SignalPhase.State(n, leg); if (st == 2 || (st == 1 && line > v.V * v.V / 7f)) { if (line > -0.5f) return false; } }
        else if (n.Control == NodeControl.Stop && n.Legs[leg].Stop && !v.Stopped) { if (line < 2.2f && v.V < 0.5f) { v.Hold += dt; if (v.Hold > 0.9f) { v.Stopped = true; v.Hold = 0; } } return false; }
        // Room on the far side, and nobody crossing our line.
        int lane = LaneInto(f, w2, v); if (_lanes.TryGetValue(Key(f.Id, w2, lane), out var ls) && ls.Count > 0) { var o = ls[0]; if (o.V < 1.5f && o.S - o.Len * 0.5f - CutIn(f, w2) < v.Len + 1) return false; }
        if (line > 16) return true; bool side = n.Control != NodeControl.Signals && (n.Legs[leg].Stop || (n.Control == NodeControl.None && !(e.T.OneWay && e.C.IsArc) && n.Legs.Any(l => l.E.T.OneWay && l.E.C.IsArc)));
        if (_inNode.TryGetValue(n.Id, out var ins)) foreach (var o in ins) { if (o.From == leg) continue; if (Conflict(v, e, n, f, w2, lane, o)) { v.Wait += dt; return v.Wait > 12 && line < 1; } }
        if (side && v.Wait < 12)
        {
            // Give way to anyone close on the road that has priority.
            for (int i = 0; i < n.Legs.Length; i++)
            {
                if (i == leg || !n.Legs[i].CanArrive || n.Legs[i].Stop) continue; var x = n.Legs[i].E; int w = n.Legs[i].AtStart ? 1 : 0; float end = x.Length - CutOut(x, w);
                for (int q = 0; q < Math.Max(x.T.Fwd, x.T.Back); q++) if (_lanes.TryGetValue(Key(x.Id, w, q), out var xs)) { var o = xs[^1]; if (end - o.S < o.V * 2.6f + 3 && o.V > 1) { v.Wait += dt; return false; } }
            }
        }
        v.Wait = 0; return true;
    }

    static int LaneInto(RoadEdge f, int way, Car v) { int n = way == 0 ? f.T.Fwd : f.T.Back; return n <= 1 ? 0 : v.Turn > 0.6f ? n - 1 : v.Turn < -0.6f ? 0 : Math.Min(v.Lane, n - 1); }

    static void Curve(RoadEdge e, int way, float lat, RoadEdge f, int w2, float lat2, out Vector3 a, out Vector3 b, out Vector3 c, out Vector3 d)
    {
        a = Place(e, way, e.Length - CutOut(e, way), lat, out var da); d = Place(f, w2, CutIn(f, w2), lat2, out var dd); float dist = a.DistanceTo(d), th = MathF.Acos(Math.Clamp(da.Dot(dd), -1, 1)), h = th < 0.05f ? dist / 3 : Math.Min(dist, 4f / 3f * MathF.Tan(th / 4) * dist / (2 * MathF.Sin(th / 2))); b = a + da * h; c = d - dd * h;
    }
    static Vector3 Bez(in Vector3 a, in Vector3 b, in Vector3 c, in Vector3 d, float t) { float u = 1 - t; return a * (u * u * u) + b * (3 * u * u * t) + c * (3 * u * t * t) + d * (t * t * t); }

    static bool Conflict(Car v, RoadEdge e, RoadNode n, RoadEdge f, int w2, int lane, Car o)
    {
        Curve(e, v.Way, v.Lat, f, w2, f.T.LaneOffset(lane), out var a, out var b, out var c, out var d); float t0 = o.U / Math.Max(0.1f, o.L);
        for (int i = 0; i <= 8; i++) { var p = Bez(a, b, c, d, i / 8f); for (int j = 0; j <= 6; j++) if (p.DistanceSquaredTo(Bez(o.A, o.B, o.C, o.D, Mathf.Lerp(t0, 1, j / 6f))) < 6.2f) return true; } return false;
    }

    void Enter(Car v, RoadEdge e, RoadNode n)
    {
        var f = _c.Net.Edges.GetValueOrDefault(v.T.Edges[v.I + 1]); if (f == null) { v.Gone = true; return; } int w2 = v.T.Dirs[v.I + 1]; v.NextLane = LaneInto(f, w2, v); Curve(e, v.Way, v.Lat, f, w2, f.T.LaneOffset(v.NextLane), out v.A, out v.B, out v.C, out v.D);
        float l = 0; var q = v.A; for (int i = 1; i <= 10; i++) { var p = Bez(v.A, v.B, v.C, v.D, i / 10f); l += p.DistanceTo(q); q = p; } v.L = l; v.U = 0; v.Node = n; v.From = LegOf(n, e, v.Way == 1); v.To = LegOf(n, f, w2 == 0); v.Stopped = false; v.Hold = 0; v.Wait = 0;
        if (l < 0.6f) { Leave(v, f, w2, 0); return; } v.Crossing = true;
    }
    void Leave(Car v, RoadEdge f, int w2, float over) { v.Crossing = false; v.I++; v.Lane = v.NextLane; v.S = CutIn(f, w2) + over; v.Lat = f.T.LaneOffset(v.Lane); int want = PickLane(v); v.Lane = want; }

    void StepCrossing(Car v, float dt)
    {
        var f = _c.Net.Edges.GetValueOrDefault(v.T.Edges[v.I + 1]); if (f == null) { v.Gone = true; return; } int w2 = v.T.Dirs[v.I + 1]; float v0 = MathF.Abs(v.Turn) > 1.2f ? 5.2f : MathF.Abs(v.Turn) > 0.45f ? 7.5f : f.T.SpeedKmh / 3.6f * 0.9f, gap = 1e9f;
        if (_lanes.TryGetValue(Key(f.Id, w2, v.NextLane), out var ls) && ls.Count > 0) gap = v.L - v.U + ls[0].S - CutIn(f, w2) - (ls[0].Len + v.Len) * 0.5f;
        if (_inNode.TryGetValue(v.Node.Id, out var ins)) foreach (var o in ins) if (o != v && o.From == v.From && o.To == v.To && o.U > v.U) gap = Math.Min(gap, o.U - v.U - (o.Len + v.Len) * 0.5f);
        float s = 1.6f + v.V; float a = Math.Clamp(2.4f * (1 - MathF.Pow(v.V / v0, 4) - (gap < 60 ? MathF.Pow(s / Math.Max(gap, 0.3f), 2) : 0)), -7, 2.4f); v.V = Math.Max(0, v.V + a * dt); float ds = v.V * dt; v.U += ds; v.Odo += ds; if (MathF.Abs(v.Turn) > 0.45f) v.Lights |= v.Turn > 0 ? CarLights.Right : CarLights.Left;
        if (v.U >= v.L) { Leave(v, f, w2, v.U - v.L); return; } float t = v.U / v.L; var pd = v.Dir; v.Pos = Bez(v.A, v.B, v.C, v.D, t); var q = Bez(v.A, v.B, v.C, v.D, Math.Min(1, t + 0.04f)) - Bez(v.A, v.B, v.C, v.D, Math.Max(0, t - 0.04f)); if (q.LengthSquared() > 1e-6f) v.Dir = q.Normalized(); SteerFrom(v, pd, ds, dt);
    }

    // ------------------------------------------------------------ parked cars

    /// <summary>Kerbside parking fills up with the people who live and work on the street; car parks by how busy the building is.</summary>
    void Park(Vector2 at, float reach)
    {
        // Gather everything around, then keep the nearest: otherwise back lots far away use up the cars this street should have.
        Gather(at, reach, 9000); int most = Limits.cars * 2; if (_parked.Count > most) { _parked.Sort((x, y) => Flat(x.p).DistanceSquaredTo(at).CompareTo(Flat(y.p).DistanceSquaredTo(at))); _parked.RemoveRange(most, _parked.Count - most); }
    }

    void Gather(Vector2 at, float reach, int max)
    {
        _parked.Clear();
        var need = new Dictionary<int, float>();
        foreach (var b in _c.BuildingsIn(new Rect2(at, Vector2.Zero).Grow(reach + 60)))
        {
            if (b.State != BuildState.Active || b.Edge == null) continue; need[b.Edge.Id] = need.GetValueOrDefault(b.Edge.Id) + (b.IsHome ? b.Count * 0.16f : b.Count * 0.10f + (b.Civic?.Park ?? 0) * 3);
            if (b.Center.DistanceTo(at) > reach || _parked.Count > max) continue; var spots = BuildingFactory.ParkingSpots(b.Spec); if (spots.Length == 0) continue; var x = b.Xform(); var (wf, wb) = b.Warp(); float fill = b.IsHome ? 0.55f : 0.25f + 0.6f * b.Occupancy * (1 - 0.7f * Gfx.Night); int i = 0;
            foreach (var s in spots) { int h = (b.Id * 7919 + i++ * 104729) & 0xffff; if (h % 1000 / 1000f > fill) continue; var o = x * BuildingFactory.WarpPoint(b.Spec, wf, wb, s.Pos); var d = (x * BuildingFactory.WarpPoint(b.Spec, wf, wb, s.Pos + s.Dir * 2) - o).Normalized(); if ((h & 1) == 1 && !b.IsHome) d = -d; _parked.Add((o, d, Kind(h, b.Wealth), (byte)(h / 7 % VehicleRenderer.PaintCount))); }
        }
        if (Yards != null) { int i = 0; foreach (var (q, d) in Yards.Spots(new Rect2(at, Vector2.Zero).Grow(reach))) { if (_parked.Count > max) break; int h = ((int)(q.X * 13) * 7919 + (int)(q.Z * 13) * 6151 + i++) & 0xffff; if (h % 100 < 45 && Flat(q).DistanceTo(at) < reach) _parked.Add((q, (h & 1) == 0 ? d : -d, Kind(h, 1 + h % 3), (byte)(h / 7 % VehicleRenderer.PaintCount))); } }
        foreach (var e in _c.Net.EdgesIn(new Rect2(at, Vector2.Zero).Grow(reach)))
        {
            if (e.T.Parking <= 0 || !need.TryGetValue(e.Id, out float cars)) continue; e.C.Closest(at, out float dd); if (dd > reach) continue; float a = e.CutA + 11, z = e.Length - e.CutB - 11; int slots = (int)((z - a) / 6.2f); if (slots < 1) continue; float fill = Math.Min(0.86f, cars / (slots * 2));
            for (int side = -1; side <= 1; side += 2) for (int i = 0; i < slots; i++)
            {
                if (_parked.Count > max) return; int h = (e.Id * 7919 + i * 6151 + side * 389) & 0x7fffffff; h = (h ^ (h >> 7)) * 31 & 0xffff; if (h % 1000 / 1000f > fill) continue; float s = MathF.Round((a + 3.1f) / 6.2f) * 6.2f + i * 6.2f; if (s > z || e.BridgeAt(s)) continue;
                int way = e.T.OneWay || side > 0 ? 0 : 1; var p = Place(e, way, way == 0 ? s : e.Length - s, e.T.OneWay ? side * (e.T.Asphalt - 1.05f) : e.T.Asphalt - 1.05f, out var d); _parked.Add((p, d, Kind(h, 1 + h % 3), (byte)(h / 7 % VehicleRenderer.PaintCount)));
            }
        }
        static VehicleKind Kind(int h, int wealth) => ((h >> 3) % 10) switch { 0 => VehicleKind.Pickup, 1 => VehicleKind.Van, 2 or 3 => VehicleKind.Suv, 4 or 5 => VehicleKind.Hatchback, 6 when wealth == 3 => VehicleKind.SportsCar, _ => VehicleKind.Sedan };
    }

    void DropLost()
    {
        bool Bad(Trip t) { foreach (int id in t.Edges) if (!_c.Net.Edges.ContainsKey(id)) return true; return false; }
        for (int i = Walkers.Count - 1; i >= 0; i--) if (Bad(Walkers[i].T)) { var w = Walkers[i]; Walkers.RemoveAt(i); if (w == Selected) Reroute(w); }
        for (int i = Cars.Count - 1; i >= 0; i--) if (Bad(Cars[i].T)) { var v = Cars[i]; Cars.RemoveAt(i); if (v == Selected) Reroute(v); }
        foreach (var w in Walkers) if (MakeWalker(w.P, w.T) is { } fresh) { w.Pts = fresh.Pts; w.Cum = fresh.Cum; w.Cross = fresh.Cross; w.Seg = 0; w.S = Math.Min(w.S, w.Total); }
    }

    // ------------------------------------------------------------ picking and following

    public Actor PickAt(Vector3 from, Vector3 dir, float maxDist)
    {
        Actor best = null; float bd = maxDist + 2;
        void Test(Actor a, float r, float up) { var p = a.Pos + Vector3.Up * up - from; float t = p.Dot(dir); if (t < 0 || t > bd) return; float off = (p - dir * t).Length(); if (off < r + t * 0.006f) { bd = t; best = a; } }
        foreach (var w in Walkers) Test(w, 0.7f, 0.95f); foreach (var v in Cars) Test(v, Math.Min(2.4f, v.Len * 0.42f), 0.8f); return best;
    }

    public void Select(Actor a) { Selected = a; Who = a?.P; _c?.Meet(Who); Inside = null; Following &= a != null; SelectionChanged?.Invoke(); }
    /// <summary>Picks a resident by name from a building's list. They come out of the door on their next errand.</summary>
    public void SelectAt(Person p, Building b) { _c.Meet(p); Selected = null; Who = p; Inside = b; _indoors = 2.5f; _lastWhy = b.IsHome ? Purpose.Shop : Purpose.Work; SelectionChanged?.Invoke(); }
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
        else { var v = MakeCar(Who, t, Who.Car); if (v == null) return false; var e = _c.Net.Edges[t.Edges[0]]; var b = _c.Buildings[t.From]; v.S = Math.Clamp(t.Dirs[0] == 0 ? b.EdgeS : e.Length - b.EdgeS, CutIn(e, v.Way), Math.Max(CutIn(e, v.Way), e.Length - CutOut(e, v.Way) - 1)); v.Lane = PickLane(v); v.Lat = e.T.Parking > 0 ? e.T.Asphalt - 1.25f : e.T.LaneOffset(v.Lane); v.Pos = Place(e, v.Way, v.S, v.Lat, out v.Dir); Cars.Add(v); a = v; }
        Inside = null; Selected = a; SelectionChanged?.Invoke(); return true;
    }

    /// <summary>One line about what the selected person is doing now.</summary>
    public string Doing()
    {
        if (Who == null) return ""; if (Inside != null) return Inside.Id == Who.Home ? "At home" : $"Inside {People.PlaceName(_c, Inside)}"; var t = Selected.T; string how = Selected is Walker ? "Walking" : t.Mode == Mode.Bus ? "Driving the bus" : t.Mode == Mode.Truck ? "Driving a delivery" : "Driving";
        if (Selected is Car { Node: not null, V: < 0.3f, Crossing: false }) how = "Waiting in traffic"; string to = t.To == Who.Home ? "home" + (t.Purpose == Purpose.Work ? " from work" : t.Purpose == Purpose.Shop ? " from the shops" : t.Purpose == Purpose.School ? " after the school run" : " from a day out") : (t.Purpose == Purpose.Work ? "to work at " : t.Purpose == Purpose.School ? "a child to " : "to ") + People.PlaceName(_c, t.To); return $"{how} {to}";
    }
}
