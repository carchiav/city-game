using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

public sealed class Car : Actor
{
    public VehicleKind Kind; public byte Paint; public int I, Lane, Want; public float Room, RoomV; public int For; public float S, V, Lat, Slide, Push, Odo, Steer, Len, Wait, Hold, End = -1; public bool Crossing, Stopped, Urgent, /* roads changed while it was inside a junction: ask again whether its way is still allowed */ Recheck; public CarLights Lights; public float Turn; public City.Blaze Fire; /// <summary>Waiting in the middle of a junction for a gap to turn left, and how far in.</summary>
    public bool Creep; public float HoldU; /// <summary>Still between two lanes, so it stands in the way of both.</summary>
    public bool Between; /// <summary>On a lot or its driveway, not on the road.</summary>
    public bool Off; internal Life.LotTrack Track;
    // Curve through the junction, or into a parking place
    public Vector3 A, B, C, D; public float L, U; /// <summary>Seconds spent waiting to pull in or out, and stopped halfway through it. The ground still to be covered, and how many of its points the car stands on now.</summary>
    internal float Ask, Held, Let; internal int LetOn; /* seconds it has stood to let somebody in from a driveway on this road */ internal int Rounds; /* times it went on because there was no place to park */ internal readonly List<Vector2> Sweep = new(); internal readonly List<(Vector2 p, Vector2 f)> Poses = new(); public RoadNode Node; public int NextLane, From, To; /// <summary>1 pulling out, 2 pulling in, 0 driving.</summary>
    public int Parking, Moved; /* on its way across the oncoming lanes: briskly */ internal bool Brisk; /* pulls out, but somebody stands in the way: not in the line of its lane until they are past */ internal bool Aside; /* seconds it has stood with nothing in front of it */ internal float Idle; public Bay Spot; public TransitLine Line; public int Unit, Call; public float Doors; /// <summary>The turn a streetcar is on (Parking is 6 then, U and L count along it), and half the length of the stiff piece the others have to keep clear of.</summary>
    internal TramTurn Loop; internal float Half => Loop != null ? 5.25f : Len * 0.5f;
    /// <summary>Seconds it has been first in line without getting anywhere, how often it gave up a turn, and how far it has faded away: 1 is gone.</summary>
    internal float Stuck, Fade; internal int Gave, Lost, /* the road on which it already looked for another way, because it did not get into its lane */ Tried; internal string FadeWhy; internal bool Rolls; /// <summary>What MayGo said the last time it kept this car at the line.</summary>
    internal int Why; /* who it stays back for in a merge lane, since when there has been room for them, and the road it has done that on */ internal int Yielded = -1; internal Car YieldTo; internal float YieldAt; internal Car By; /// <summary>Seconds since the way became free, for somebody who stood: nobody reacts at once.</summary>
    internal float Wake; /* the last step in which this truck was kept back before a tight bend by somebody beside it */ internal int Broad; /// <summary>How this driver differs from the others, 0 to 1 for each habit: 0 speed, 1 foot on the gas, 2 distance kept, 3 how late they brake, 4 how slowly they react, 5 how straight they steer, 6 how bold they are at a gap.</summary>
    internal float Habit(int k) => ((uint)(P.Seed * 7919 + k * 104729) * 2654435761u >> 12 & 1023) / 1023f;
    public int Edge => T.Edges[I]; public byte Way => T.Dirs[I];
    /// <summary>The road it turned into last: its rear axle may still be on the way around (Life.OnAxles).</summary>
    public int Swung; /* in the lane on the inside of the corner */ public bool Inner; public float Nose => S + Len * 0.5f; public float Tail => S - Len * 0.5f;
    public override void Ahead(City c, List<Vector3> l)
    {
        l.Add(Pos);
        for (int k = Crossing ? I + 1 : I; k < T.Edges.Length && l.Count < 4000; k++)
        {
            if (!c.Net.Edges.TryGetValue(T.Edges[k], out var e)) return; float s0 = k == I && !Crossing ? S : T.Dirs[k] == 0 ? e.CutA : e.CutB, s1 = k == T.Edges.Length - 1 && End > 0 ? End : e.Length; int n = Math.Max(1, (int)((s1 - s0) / 8)); if (s1 <= s0) continue;
            for (int q = 0; q <= n; q++) l.Add(Life.Place(e, T.Dirs[k], Mathf.Lerp(s0, s1, q / (float)n), e.T.LaneOffset(0), out _));
        }
    }
}

/// <summary>One marked place where a car can stand: at a kerb, on a driveway or in a car park.</summary>
public sealed class Bay { public long Id; public Vector3 P, D; public RoadEdge E; public float S; public int Way; public bool Taken; public VehicleKind Kind; public byte Paint; public double Since; /// <summary>Seconds its driver has waited for a gap, and how far it has faded when it is towed out of a rush-hour lane.</summary>
    public float Ask, Fade; /// <summary>For a place on a lot: the driveway from the street, how far along it the place is, and whose lot it is.</summary>
    public Vector3[] Lane; public float LaneAt; public int LotId; }

/// <summary>
/// The cars close to the camera. Each lane is a line of cars in the order they drive; the first one moves first, and nobody ever
/// gets closer than a metre to the one in front, so they queue up nose to tail and never run into each other. How many there are,
/// where they queue and which way they turn comes from the traffic equations; signals, gaps and right of way decide the rest.
/// </summary>
public partial class Life
{
    const float Gap = 1.3f; /// <summary>How much faster the streets move than real life at each speed.</summary>
    public static readonly float[] Pace = { 1, 3, 7, 14 };
    /// <summary>How far the streets move on in one picture, in seconds. On a computer that draws slowly the fastest speed gives a little, instead of working through more and more small steps and getting slower still.</summary>
    public static float StepOf(City c, float dt) => c.Paused ? 0 : Math.Min(Math.Min(dt, 0.1f) * Pace[Math.Clamp(c.Speed, 1, City.Fastest) - 1], 0.84f);

    sealed class Road { public readonly List<Car>[] Lane = new List<Car>[16]; public List<Car> At(int way, int lane) => Lane[way * 8 + lane + 1] ??= new(); public int Count; /* too far from the camera to be worth every detail */ public bool Coarse; }
    readonly Dictionary<int, Road> _on = new(); readonly Dictionary<int, List<Car>> _inside = new(); readonly List<Car> _none = new(); readonly List<(float s, float at)> _jay = new(); readonly Dictionary<int, List<(float s, float x, int go)>> _crossers = new();

    Road On(int edge) { if (!_on.TryGetValue(edge, out var r)) _on[edge] = r = new Road(); return r; }
    List<Car> Queue(int edge, int way, int lane) => _on.TryGetValue(edge, out var r) ? r.Lane[way * 8 + lane + 1] ?? _none : _none;
    List<Car> InNode(int node) => _inside.TryGetValue(node, out var l) ? l : _none;
    /// <summary>Puts a car in line where it belongs, or refuses when somebody is already there.</summary>
    bool Join(Car v, RoadEdge e, int way, int lane, float s, bool force = false)
    {
        var l = On(e.Id).At(way, lane); int i = 0; while (i < l.Count && l[i].S < s) i++; float half = v.Len * 0.5f + Gap; if (!force && (i < l.Count && l[i].Tail < s + half || i > 0 && l[i - 1].Nose > s - half)) return false; l.Insert(i, v); On(e.Id).Count++; v.S = s; v.Lane = lane; return true;
    }
    void Quit(Car v)
    {
        if (v.Crossing && v.Node != null) { if (_inside.TryGetValue(v.Node.Id, out var x)) x.Remove(v); return; } if (!_on.TryGetValue(v.Edge, out var r)) return; if (r.Lane[v.Way * 8 + v.Lane + 1] is { } l && l.Remove(v)) { r.Count--; return; } foreach (var q in r.Lane) if (q != null && q.Remove(v)) { r.Count--; return; }
    }
    void Recount() { _on.Clear(); _inside.Clear(); foreach (var v in Cars) { if (v.Gone || v.Off || v.Aside || v.Loop != null || v.Parking == 2 && v.Hold == 1 /* already out of the lane, nearly parked */ || !_c.Net.Edges.TryGetValue(v.Edge, out var e)) continue; if (v.Crossing) { if (v.From < 0 || v.To < 0) continue; if (!_inside.TryGetValue(v.Node.Id, out var l)) _inside[v.Node.Id] = l = new(); l.Add(v); } else Join(v, e, v.Way, v.Lane, v.S, true); } }

    // ------------------------------------------------------------ geometry

    public static Vector3 Place(RoadEdge e, int way, float s, float lat, out Vector3 dir)
    {
        float cs = way == 0 ? s : e.Length - s, sg = way == 0 ? 1 : -1; var p = e.C.Offset(cs, lat * sg); var d = e.C.Dir(cs) * sg; dir = new Vector3(d.X, e.Grade(cs) * sg, d.Y).Normalized(); return new Vector3(p.X, e.HeightAt(cs), p.Y);
    }
    static float CutIn(RoadEdge e, int way) => way == 0 ? e.CutA : e.CutB;
    static float CutOut(RoadEdge e, int way) => way == 0 ? e.CutB : e.CutA;
    static int LegOf(RoadNode n, RoadEdge e, bool atStart) { var l = n.Legs; for (int i = 0; i < l.Length; i++) if (l[i].E == e && l[i].AtStart == atStart) return i; return -1; }
    static float Side(RoadEdge e, int way, int lane, float s) => Lanes.Offset(e, way, lane, Math.Max(0, e.Length - CutOut(e, way) - s));
    internal static void Curve(Vector3 a, Vector3 da, Vector3 d, Vector3 dd, out Vector3 b, out Vector3 c)
    {
        float dist = a.DistanceTo(d), th = MathF.Acos(Math.Clamp(da.Dot(dd), -1, 1)), h = th < 0.05f ? dist / 3 : Math.Min(dist, 4f / 3f * MathF.Tan(th / 4) * dist / (2 * MathF.Sin(Math.Max(0.05f, th / 2)))); b = a + da * h; c = d - dd * h;
    }
    internal static Vector3 Bez(in Vector3 a, in Vector3 b, in Vector3 c, in Vector3 d, float t) { float u = 1 - t; return a * (u * u * u) + b * (3 * u * u * t) + c * (3 * u * t * t) + d * (t * t * t); }
    void Bend(Car v, Vector3 a, Vector3 da, Vector3 d, Vector3 dd) { Curve(a, da, d, dd, out var b, out var c); Bend4(v, a, b, c, d); }
    static void Bend4(Car v, Vector3 a, Vector3 b, Vector3 c, Vector3 d) { v.A = a; v.B = b; v.C = c; v.D = d; float l = 0; var q = a; for (int i = 1; i <= 10; i++) { var p = Bez(v.A, v.B, v.C, v.D, i / 10f); l += p.DistanceTo(q); q = p; } v.L = Math.Max(l, 0.1f); v.U = 0; }

    /// <summary>The line a car takes through the junction at the end of its road. Turning back needs all the width there is, and at a dead end it stays on the asphalt.</summary>
    static void WayOver(Car v, RoadEdge e, RoadEdge f, int w2, int lane, out Vector3 a, out Vector3 da, out Vector3 b, out Vector3 c, out Vector3 d, out Vector3 dd)
    {
        float into = CutIn(f, w2), side = Side(f, w2, lane, into); bool back = f == e && v.Line is not { Kind: TransitKind.Streetcar }; if (back) side = Math.Max(side, Math.Min(f.T.Asphalt - (OldSwing ? 1.25f : 1.6f), Math.Min(side + (OldSwing || f.T.Lanes(w2) < 2 ? 1.7f : 1.1f), 9.5f - v.Lat)));
        a = Place(e, v.Way, e.Length - CutOut(e, v.Way), v.Lat, out da); d = Place(f, w2, into, side, out dd); Curve(a, da, d, dd, out b, out c); if (back && (v.Way == 0 ? e.B : e.A).Legs.Length == 1) { float h = Math.Min(a.DistanceTo(d) * 0.66f, (Math.Min(4.2f, e.T.Asphalt * 0.7f) - 1) / 0.75f); b = a + da * h; c = d - dd * h; }
        else if (back && !OldSwing) { /* a little further into the junction before it comes around, or its nose would still be over the curb on the far side */ float h = Math.Min(a.DistanceTo(d) * 0.95f, CutOut(e, v.Way) * 0.8f); if (h > a.DistanceTo(d) * 0.667f) { b = a + da * h; c = d - dd * h; } }
    }

    // ------------------------------------------------------------ one step for everybody

    /// <summary>Whether a car is anywhere at all. One impossible number in it would stop the step of every other car, in every picture.</summary>
    static bool Sound(Car v) => float.IsFinite(v.S) && float.IsFinite(v.V) && float.IsFinite(v.Lat) && float.IsFinite(v.Slide); /// <summary>How many were taken off the road for that: tests want none.</summary>
    public static int Unsound;
    void Lose(Car v, RoadEdge e) { if (Unsound++ < 5) GD.PushWarning($"A car without a place on road {e.Id} ({e.Name}, {e.Length:0.0} m): S {v.S}, V {v.V}, Lat {v.Lat}, Slide {v.Slide}, lane {v.Lane}, way {v.Way}"); v.Gone = true; }
    void Drive(float dt)
    {
        foreach (var l in _movers.Values) l.Clear(); foreach (var m in _manoeuvre) { if (m.Loop != null) CoverOf(m); else SweepOf(m); if (!_movers.TryGetValue(m.Edge, out var l)) _movers[m.Edge] = l = new(); l.Add(m); }
        _asking.RemoveAll(q => q.tick < _tick - 3); _closed.RemoveAll(q => q.Tick < _tick - 3 || q.Who.Gone);
        // Whoever is in a junction goes first, the furthest along before the rest; then every road from its far end back.
        foreach (var l in _inside.Values) { if (l.Count == 0) continue; if (l.Count > 1) l.Sort((a, b) => (b.L - b.U < a.L - a.U) ? 1 : (b.L - b.U > a.L - a.U) ? -1 : 0); for (int i = 0; i < l.Count; i++) { var v = l[i]; StepCrossing(v, dt); if (v.Crossing && !v.Gone && !(float.IsFinite(v.U) && Sound(v)) && _c.Net.Edges.TryGetValue(v.Edge, out var from)) Lose(v, from); if (!v.Crossing || v.Gone) { l.RemoveAt(i); i--; } } }
        _lanesNow.Clear(); foreach (var (id, r) in _on) if (r.Count > 0) _lanesNow.Add((id, r)); foreach (var (id, r) in _lanesNow) { if (!_c.Net.Edges.TryGetValue(id, out var e) || r.Coarse && (_tick + id) % 2 == 0) continue; /* away from where the player looks, every second step does */ foreach (var l in r.Lane) if (l != null) for (int i = l.Count - 1; i >= 0; i--) { if (i >= l.Count) continue; var v = l[i]; if (v.Moved == _tick || v.Parking != 0) continue; v.Moved = _tick; if (!Sound(v)) { l.RemoveAt(i); r.Count--; Lose(v, e); continue; } StepCar(v, e, i + 1 < l.Count ? l[i + 1] : null, r.Coarse ? dt * 2 : dt); } } _tick++;
        for (int i = _manoeuvre.Count - 1; i >= 0; i--) { StepParking(_manoeuvre[i], dt); if (_manoeuvre[i].Parking == 0 || _manoeuvre[i].Gone) _manoeuvre.RemoveAt(i); }
    }
    readonly List<(int id, Road r)> _lanesNow = new(); int _tick = 1; readonly List<Car> _manoeuvre = new(); readonly Dictionary<int, List<Car>> _movers = new(); /// <summary>Stretches of a lane where somebody is waiting to turn in or out.</summary>
    readonly List<(int edge, int way, float from, float to, int tick, int lane /* the only one they need, -2 all of them */)> _asking = new();

    /// <summary>On a road that winds: as fast as the bend it is in allows, and slowing down in time for the next ones.</summary>
    static float Bends(Car v, RoadEdge e)
    {
        var l = e.C.Links; if (l.R > 400) return 99; if (v.Edge != e.Id) return MathF.Sqrt(2.6f * l.R); bool on = v.Way == 0; float at = Math.Clamp(on ? v.S : e.Length - v.S, 0, e.Length), top = 99;
        for (int i = l.Of(at); i >= 0 && i < l.P.Length; i += on ? 1 : -1) { float far = Math.Max(0, on ? l.S[i] - at : at - l.S[i + 1]); if (far > 90) break; if (l.P[i].IsArc && MathF.Abs(l.P[i].Sweep) > 0.02f) top = Math.Min(top, MathF.Sqrt(2.6f * l.P[i].R + 3 * far)); }
        return top;
    }
    static float TopSpeed(Car v, RoadEdge e) { float s = e.T.SpeedKmh / 3.6f * (0.82f + 0.28f * v.Habit(0)) * (1 + 0.035f * MathF.Sin(v.Odo * 0.013f + v.P.Seed % 63)); /* nobody holds exactly one speed */ if (v.Line != null) s = Math.Min(s, 11); if (e.C.IsArc) s = Math.Min(s, MathF.Sqrt(2.6f * e.C.R)); else if (e.C.Links != null) s = Math.Min(s, Bends(v, e)); if (e.Crash > 0) s *= 0.45f; else if (e.Wear > 0.5f) s *= 1.25f - 0.5f * e.Wear; /* past a crash, and over potholes, everybody slows down */ if (v.Kind is VehicleKind.SemiTruck or VehicleKind.Bus or VehicleKind.BoxTruck or VehicleKind.GarbageTruck) s *= 0.85f; return v.Urgent ? s * 1.35f : s; }

    /// <summary>An engine whose fire is over: on to the one next door that the city gave its crew, or, still on the way with nothing left to put out, back to the station without the siren.</summary>
    void NextFire(Car v, RoadEdge e)
    {
        var f = v.Fire; bool more = f.Next != null; while (f.Next != null) f = f.Next; bool last = v.I == v.T.Edges.Length - 1, burns = Burns(f); float back = v.Kind == VehicleKind.FireEngine ? 0 : 13, s = v.Way == 0 ? v.S : e.Length - v.S; if (!more && burns) return; v.Fire = f;
        if (burns)
        {
            // Next door is close enough for the hoses: they keep the way they are on, also when the other building faces a street around the corner. Up to it when it lies on the last street, or right from here.
            if (f.B.Edge == null || !_c.Net.Edges.TryGetValue(v.T.Edges[^1], out var stop)) return; int w = v.T.Dirs[^1]; float Along(float x) => w == 0 ? x : stop.Length - x;
            bool there = v.End > 0 && Flat(stop.Pos(Along(v.End))).DistanceTo(f.B.Center) < 80, here = last && Flat(v.Pos).DistanceTo(f.B.Center) < 80; if (!there && !here) { Go(f.B); return; }
            if (f.B.Edge == stop) v.End = Math.Clamp(Along(f.B.EdgeS) - back, Math.Min(last ? v.S : CutIn(stop, w) + 6, stop.Length - 1), stop.Length - 1); else if (!there) v.End = v.S;
            v.T = new Trip { From = v.T.From, To = f.B.Id, Wealth = v.T.Wealth, Mode = v.T.Mode, Purpose = v.T.Purpose, Weight = v.T.Weight, Edges = v.T.Edges, Dirs = v.T.Dirs, Meters = v.T.Meters, Seconds = v.T.Seconds, Sided = v.T.Sided }; return;
        }
        if (f.Station == null || !_c.Buildings.ContainsKey(f.Station.Id)) return; if (Go(f.Station)) { v.Fire = null; v.Urgent = false; }
        bool Go(Building to)
        {
            if (_c.Onward(e, v.Way, s, new Trip { From = v.T.From, To = to.Id, Wealth = v.T.Wealth, Mode = v.T.Mode, Purpose = v.T.Purpose, Weight = v.T.Weight, Edges = v.T.Edges, Dirs = v.T.Dirs }) is not { } t || !Allowed(t, 0) || !_c.Net.Edges.TryGetValue(t.Edges[^1], out var end)) return false;
            v.T = t; v.I = 0; float at = (t.Dirs[^1] == 0 ? to.EdgeS : end.Length - to.EdgeS) - (to == f.B ? back : 0), least = t.Edges.Length == 1 ? v.S : CutIn(end, t.Dirs[^1]) + 6; v.End = Math.Clamp(at, Math.Min(least, end.Length - 1), end.Length - 1); v.Want = PickLane(v, e); return true;
        }
    }
    void StepCar(Car v, RoadEdge e, Car lead, float dt)
    {
        if (v.Fire is { } job && (job.Next != null || (_tick + v.P.Seed) % 20 == 0 && !Burns(job))) NextFire(v, e);
        v.Lights = v.Urgent ? CarLights.Beacon : CarLights.None; bool last = v.I == v.T.Edges.Length - 1 && v.Line == null; if (v.Fade > 0 && !(last && v.Rolls)) { v.V = 0; return; } float line = e.Length - CutOut(e, v.Way), v0 = TopSpeed(v, e) * (v.Urgent ? 1 : _c.WaveAt(e, v.Way, v.S + 12, _rails)), room = 1e9f, lv = 0;
        int why = 1; v.For = 0; void Take(float g, float s) { if (g < room) { room = g; lv = s; v.For = why; } }
        if (lead != null) Take(lead.Tail - v.Nose - Gap + 0.6f, lead.V);
        why = 2; // Whoever is halfway into or out of the lane beside us is in our way as well.
        float beside = 1e9f; if (On(e.Id) is { Coarse: false } mine) for (int o = -2; o <= 2; o++) { int ln = v.Lane + o; if (o == 0 || ln < -1 || ln > 6 || mine.Lane[v.Way * 8 + ln + 1] is not { } there) continue; foreach (var c in there) { if (!c.Between && !v.Between || c.Tail > v.Nose + 24 || c.S <= v.S || MathF.Abs(c.Lat - v.Lat) > (VehicleRenderer.Info(c.Kind).Width + VehicleRenderer.Info(v.Kind).Width) * 0.5f + 0.35f) continue; beside = Math.Min(beside, c.Tail - v.Nose); Take(c.Tail - v.Nose - Gap + 0.6f, c.V); break; } }
        /* The lane ends here at this hour: over into the next one before the first parked car. */ if (e.Flex && Pinched(v, e)) { int open = LanesNow(e, v.Way) - 1; v.Want = Math.Min(v.Want, open); float g = OutEnd(e, v.Way) - v.Nose - 0.5f; Take(Math.Max(0.1f, g), 0); beside = Math.Min(beside, Math.Max(0, g) + 0.7f); Shift(v, e, open); if (v.Lane <= open) v.Want = PickLane(v, e); }
        // Somebody beside us still has to get into our lane before the junction: the first one behind them leaves the gap.
        if (!OldLanes && !e.T.Fast && !last && !v.Urgent && v.Wait < 20 && v.Line is not { Kind: TransitKind.Streetcar } && LetIn(v, e, lead) is { } gapFor) Take(gapFor.room, gapFor.speed);
        why = 3; // People crossing the street on foot, trains at a level crossing, and engines with their sirens on.
        if (_crossers.Count > 0 && _crossers.TryGetValue(e.Id, out var feet)) foreach (var (s, x, go) in feet)
            {
                int sg = v.Way == 0 ? 1 : -1; float at = v.Way == 0 ? s : e.Length - s, g = at - v.Nose - (e.CrossNear(s, 0.3f) ? 3.2f : 2.2f); if (g < (v.V < 1.5f ? -1.9f : -1) || g > 26 || !Meets(x * sg, go * sg, v.Lat, v)) continue;
                // Still on the other half, too late to stop gently, and we are past long before they get here: then nobody has to stop.
                float off = MathF.Abs(x * sg - v.Lat) - VehicleRenderer.Info(v.Kind).Width * 0.5f; if (!OldPullOut && !e.CrossNear(s, 0.3f) && e.T.Lanes(0) + e.T.Lanes(1) > 2) { float dist = Math.Max(0, g) + 2.4f + v.Len, time = v.V > 4 ? dist / v.V : (MathF.Sqrt(v.V * v.V + 2 * 1.8f * dist) - v.V) / 1.8f; if (time + 1.2f < off / 1.5f) continue; } /* no crosswalk, and they are still lanes away on a wide street: nobody stands there and waits for them to come over */ if (v.V > 2 && off > 1 && v.V * v.V / 7 > g && (g + 2.2f + v.Len) / v.V + 0.8f < off / 1.5f) continue; Take(Math.Max(0.1f, g), 0);
            }
        // The light at a crosswalk between two junctions.
        if (e.Cross.Length > 0 && RedAhead(v, e) is < 90 and var red) Take(red, 0);
        // Nobody stops on a crosswalk: wait in front of it until there is room behind it.
        if (e.Cross.Length > 0 && lead != null && lead.V < 2 && !v.Urgent) foreach (float c in e.Cross) { float at = v.Way == 0 ? c : e.Length - c, g = at - 2.6f - v.Nose; if (g > -0.3f && g < 30 && lead.Tail > at + 1.4f && lead.Tail - Gap - v.Len < at + 1.6f) Take(Math.Max(0.1f, g + 0.4f), 0); }
        // Somebody parking or backing out into our lane.
        if (_manoeuvre.Count > 0 && _movers.TryGetValue(e.Id, out var moving)) foreach (var m in moving) if (m != v && !m.Gone) { bool blocked = m.Held > 2 && InWayOf(v, m); if (blocked && v.Wait > 12 && v.Line == null && v.Fire == null) { Calm(v); Vanish(v); return; } float g = Short(v, m, blocked ? 1 : 999); /* they wait for us: go, as long as they don't stand in front of us */ if (g < 30) { beside = Math.Min(beside, g); Take(g - Gap + 0.6f, 0); } }
        // Somebody would like to turn here: whoever has to stop anyway leaves a gap for them.
        if (v.V > 4 || v.LetOn != e.Id) { v.Let = 0; v.LetOn = e.Id; } if (_asking.Count > 0 && lead != null && (!OldYield || lead.V < 2.5f && v.Wait < 20) && Polite(v)) foreach (var q in _asking) if (q.edge == e.Id && q.way == v.Way && (q.lane == -2 || q.lane == v.Lane)) { float d = q.from - v.Nose - 0.4f; if (d > -0.3f && d < 30 && lead.Tail > q.from && lead.Tail - Gap - v.Len < q.to && (OldYield || v.V < 0.5f && d < 2 /* whoever has left a gap waits until it is used, but not for ever */ || ComesToStand(v, e) < q.to /* they would come to stand right there. While the lane moves nobody stops for this */)) { beside = Math.Min(beside, d + 0.7f); Take(d + 1, 0); if (d < 2 && v.V < 1 && (OldYield || lead.V > 1.2f /* behind a line that stands it costs nothing */)) v.Let += dt; } }
        // A streetcar is about to turn across all lanes: whoever can still stop does.
        if (_closed.Count > 0 && !v.Urgent) foreach (var q in _closed) if (q.Edge == e.Id && q.Way == v.Way && q.Who != v) { float g = q.From - v.Nose; if (g > -0.3f && (v.V < 1 || g > v.V * v.V / 9)) { beside = Math.Min(beside, g + 0.7f); Take(Math.Max(0.1f, g + 1), 0); } }
        if (_gates.Count > 0) foreach (var x in _gates) if (x.Road == e) { float at = v.Way == 0 ? x.S : e.Length - x.S, g = at - (OldTracks ? 7.5f : x.Before) - v.Nose; if (g < -2 || g > 60 || !OldTracks && g > line - v.Nose - 1 /* inside the intersection: MayGo looks at that */) continue; if (x.Gate > 0.05f) Take(Math.Max(0.1f, g), 0); else if (g > (v.V < 1 ? -1.5f : v.V * v.V / 9) && g < v.V * v.V / 4 + 10 && OffTracks(v, e, x, at, line, last, dt)) Take(Math.Max(0.1f, g), 0); }
        why = 4; float brake = v.V * v.V / 5f + 8; bool halt = false;
        if (last)
        {
            if (v.Fire != null)
            {
                float g = v.End - v.S; if (Burns(v.Fire)) { if (g < brake + 10) Take(Math.Max(g, 0) + 0.9f, 0); }
                else if (_c.Buildings.ContainsKey(v.Fire.B.Id) || v.Fire.Station == null || v.S >= line - 1 - v.V * 2) /* where the building is gone NextFire finds the way back, before the road ends */ { var f = v.Fire; v.Fire = null; v.Urgent = false; var home = f.Station != null && _c.Buildings.ContainsKey(f.Station.Id) && _c.Buildings.ContainsKey(f.B.Id) ? _c.Route(f.B, f.Station, Mode.Car, Purpose.Work, true) : null; if (home != null && home.Edges[0] == v.Edge && home.Dirs[0] == v.Way) { v.T = home; v.I = 0; v.End = home.Dirs[^1] == 0 ? f.Station.EdgeS : _c.Net.Edges[home.Edges[^1]].Length - f.Station.EdgeS; v.Want = PickLane(v, e); } else v.End = -1; }
            }
            else if (v.End > 0) { if (v.Want != v.Lane && Berth(v, e) >= 0)
                {
                    // The lane we need is taken beside or just ahead of us: drop in behind them, instead of standing next to each other, both waiting to turn in.
                    if (v.V > 2.5f && v.End - v.S > 9) Shift(v, e, v.Want); if (!OldSides && v.Want != v.Lane && !v.Between && v.End - v.S < 40 + 50 * Math.Abs(v.Want - v.Lane)) foreach (var c in Queue(e.Id, v.Way, v.Lane + Math.Sign(v.Want - v.Lane))) if (c.Nose > v.Tail - 2 - c.V * 0.5f && c.Tail < v.Nose + 2 + v.V * 0.35f) { if (c.V >= 2 && !(c.Want == v.Lane && c.S < v.S)) v0 = Math.Min(v0, Math.Max(Math.Max(3, c.V - 2.5f), v.V * 0.85f)); break; } if (v.Want != v.Lane && v.End - v.S < 60) foreach (var c in Queue(e.Id, v.Way, v.Lane + Math.Sign(v.Want - v.Lane))) if (c.Tail - v.Nose is > -0.5f and < 30) { float to = c.Tail - v.Nose; if (v.V < 3) beside = Math.Min(beside, Math.Max(0, to - 0.6f) + 0.7f); /* they are in the lane beside ours: a reason to brake, not to stop dead */ Take(Math.Max(0.1f, to - Gap + 0.6f), c.V); break; }
                } if (v.Spot == null && v.End - v.Nose < 80) { var trip = v.T; FindBay(v, e); if (v.T != trip) return; if (!OldSides && Berth(v, e) is >= 0 and var berth) v.Want = berth; /* now it knows where */ } float g = v.End - v.S; if (!OldSides && !e.T.Divided && v.Want != v.Lane && g < 9 && Berth(v, e) >= 0 && DriveOn(v, e)) return; if (g < brake + 10) { Take(Math.Max(g, 0) + 0.9f, 0); if (g < 14) v.Lights |= !OldSides && v.Spot != null ? Side_(v, v.Spot.P) : CarLights.Right; } if (g < 1.6f && v.V < 2.5f) { PullIn(v, e, dt); return; } }
            else
            {
                // Nobody drops out of the picture in the middle of town: they fade as they drive, and are gone by the end of the road.
                if (v.Fade <= 0 && v.Fire == null && !(v.Way == 0 ? e.B : e.A).Outside && v.S >= line - 1 - v.V * 1.2f) { v.Fade = 0.01f; v.Rolls = true; v.FadeWhy = "the trip ends here"; } if (v.S >= e.Length - 2) { GiveBay(v); v.Gone = true; Quit(v); return; }
            }
        }
        else if (v.Line is { Kind: TransitKind.Streetcar } && v.T.Edges[(v.I + 1) % v.T.Edges.Length] == v.Edge)
        {
            // The end of the line: around the loop, or over the points, as soon as everybody is out of the way. Not before the last stop.
            var t = _c.TurnFor(e, v.Way); float g = t.S0 - v.S; bool calls = false, ok = false; foreach (var stop in v.Line.Stops) calls |= CallAt(v, e, stop) is { } at && at > v.S - 1.2f;
            if (g < brake + 12 && !calls) { Close(v, e, t); v.Ask += dt; ok = v.Ask > 90 || PathFree(v, e, t); } if (ok && g <= 0) { if (!PathFree(v, e, t)) Forced++; StartTurn(v, t); return; } v0 = Math.Min(v0, MathF.Sqrt(25 + 2.4f * Math.Max(0, g))); if (!ok) { Take(Math.Max(0.1f, g + 0.9f), 0); beside = Math.Min(beside, Math.Max(0, g) + 0.9f); }
        }
        else
        {
            var n = v.Way == 0 ? e.B : e.A;
            why = 5; // Just gone in, but still in front of us.
            if (lead == null && _inside.TryGetValue(n.Id, out var mid) && mid.Count > 0) { int me = LegOf(n, e, v.Way == 1); foreach (var o in mid) if (o.From == me && o.Lane == v.Lane) { float g = line + o.U - o.Len * 0.5f - v.Nose; if (g < 25 + v.V * v.V / 6) { Take(g - Gap + 0.6f, o.V); beside = Math.Min(beside, g); } } }
            // And whoever has already left it on the road we are taking: follow them out, nose to tail, instead of waiting at the line until they are gone.
            if (lead == null && line - v.Nose < brake + 16 && _c.Net.Edges.GetValueOrDefault(v.T.Edges[v.I + 1 < v.T.Edges.Length ? v.I + 1 : 0]) is { } fw)
            {
                int wf = v.T.Dirs[v.I + 1 < v.T.Edges.Length ? v.I + 1 : 0], lf = LaneInto(fw, wf, v); var lq = Queue(fw.Id, wf, lf); if (lq.Count > 0 && lq[0].Tail - CutIn(fw, wf) < (e.T.Fast ? brake : 30)) { var p1 = Place(e, v.Way, line, v.Lat, out _); var p2 = Place(fw, wf, CutIn(fw, wf), Side(fw, wf, lf, CutIn(fw, wf)), out _); float off = line - v.Nose + p1.DistanceTo(p2) * (MathF.Abs(v.Turn) > 1.2f ? 1.11f : 1.02f) + lq[0].Tail - CutIn(fw, wf); Take(off - Gap + 0.6f, lq[0].V); if (!OldExit && n.Legs.Length == 2 && n.Control == NodeControl.None) beside = Math.Min(beside, off); /* no line to stop at between two pieces of one street */ }
                // The first bend of a ramp may be empty and only a few metres long: then the last car on the bends behind it is the one to brake for.
                if (lq.Count == 0 && fw.T.IsRamp) { var p1 = Place(e, v.Way, line, v.Lat, out _); var p2 = Place(fw, wf, CutIn(fw, wf), Side(fw, wf, lf, CutIn(fw, wf)), out _); if (PastJoint(v, fw, wf, lf, v.I + 1 < v.T.Edges.Length ? v.I + 1 : 0, line - v.Nose + p1.DistanceTo(p2) * 1.02f, out float jr, out float jv)) Take(jr - Gap + 0.6f, jv); }
                // Somebody rolls off a ramp into our lane: we see them coming and follow them, before we are in the junction ourselves.
                if (!AllLanes && n.Shape == JunctionShape.Merge && !fw.T.Fast && !e.T.IsRamp && _inside.TryGetValue(n.Id, out var joins) && joins.Count > 0) { int arm = LegOf(n, e, v.Way == 1), to = LegOf(n, fw, wf == 0); foreach (var o in joins) if (o.From != arm && o.To == to && o.NextLane == lf) { var p1 = Place(e, v.Way, line, v.Lat, out _); var p2 = Place(fw, wf, CutIn(fw, wf), Side(fw, wf, lf, CutIn(fw, wf)), out _); float g = line - v.Nose + p1.DistanceTo(p2) - (o.L - o.U) - o.Len * 0.5f; if (g > -v.Len) Take(Math.Max(0.1f, g - Gap + 0.6f), o.V); } }
            }
            why = 6; float d = line - v.Nose - (n.Zebra ? 3.2f : 0.9f); if (e.T.Fast) { _wants.Clear(); Highway(v, e, n, line, d, brake, lead, ref v0, _wants); foreach (var (far, fast) in _wants) Take(far, fast); if (e.T.TakesMergeLane && v.Line == null) LineUp(v, e, n, ref v0); }
            // In the wrong lane for the turn: slow down for a gap in the right one as soon as it matters, and where none came in time go where this lane leads and find another way from there.
            if (!OldLanes && v.Want != v.Lane && !e.T.Fast && v.Line == null && !v.Urgent && n.Legs.Length > 2 && !Junctions.Ring(e) && WrongLane(v, e, n))
            {
                if (DropIn(v, e, d, ref v0) is { } into) Take(into.room, into.speed);
                if (d < 5 + v.V * 0.9f && v.Gave < 4 && (v.Tried != v.Edge || v.V < 0.3f && (_tick + v.P.Seed) % 40 == 0)) { v.Tried = v.Edge; _why = 6; if (OtherWay(v, e, n, LegOf(n, e, v.Way == 1), true) is { Edges.Length: > 1 } detour) { v.Gave++; Adopt(v, e, detour); v.Want = v.Lane; Rerouted++; } }
            }
            if (d < (e.T.Fast ? 160 : 70) && v.Want != v.Lane) Shift(v, e, v.Want); // move over in time for the turn
            if (d < brake + 16)
            {
                float t = MathF.Abs(v.Turn); if (t > 0.45f) { float vt = TurnSpeed(Math.Max(5, CutOut(e, v.Way) * 1.3f) / t, n.Control == NodeControl.None && n.Legs.Any(x => Junctions.Ring(x.E))); v0 = Math.Min(v0, MathF.Sqrt(vt * vt + 4.4f * Math.Max(0, d))); if (d < 32 && !JustBends(v, e)) v.Lights |= v.Turn > 0 ? CarLights.Right : CarLights.Left; }
                if (lead == null || lead.Tail > line - 1) { if (!MayGo(v, e, n, d, dt) && !(_why == 2 && v.V > 3 && d < v.V * v.V / 12) /* the road behind filled up when it was too late to stop: goes in and closes up */) { halt = true; v.Why = _why; why = 7; Take(Math.Max(d + 1.0f, 0.15f), 0); if (d < 2.5f && v.V < 0.3f && GiveUp(v, e, n, dt)) return; } } else halt = true; // only the first in line decides
            }
            else if (v.Want != v.Lane && (v.P.Seed + _tick) % 7 == 0) Shift(v, e, v.Want);
            if (!halt && v.S >= line - 0.05f) { float past = v.S - line; if (Enter(v, e, n)) { /* what it rolled past the line counts on the other side, or it would hop back */ if (v.Gone) return; if (!v.Crossing) v.S += Math.Clamp(past, 0, 1); else { v.U = Math.Clamp(past, 0, Math.Min(1, v.L * 0.5f)); if (v.L > 3) StepCrossing(v, dt); } return; } halt = true; }
        }
        if (v.Line != null) Tram(v, e, dt, ref room, ref lv); (v.Room, v.RoomV) = (room, lv);
        float a = Pedal(v, v0, 1.6f + v.V * (v.Line != null ? 1.05f : 0.78f + 0.6f * v.Habit(2)), room + 0.6f, lv, e.T.Fast, dt); if (_shake < 40 && !v.Urgent && Frozen(v.P.Seed)) a = Math.Min(a, v.V > 0.1f ? -2.4f - 1.4f * v.Habit(3) : 0); if (v.Line != null) a = Math.Min(a, 1.1f);
        // Whoever stands takes a moment to notice that it goes on, some longer than others.
        else if (v.V > 0.5f || a <= 0) v.Wake = 0; else if (v.V < 0.05f && !v.Urgent && (v.Wake += dt) < 0.2f + 0.9f * v.Habit(4)) a = 0;
        if (a < -0.7f || v.V < 0.2f) v.Lights |= CarLights.Brake; float had = v.V; v.V = Math.Max(0, v.V + a * dt); float ds = v.V * dt;
        // Whatever the formula says, the bumper in front and the stop line are where it ends. When they come up all of a sudden the car still has to slow down as cars do, and eats a little into the gap.
        float max = 1e9f; if (lead != null) max = Math.Min(max, lead.Tail - v.Nose - 1f); max = Math.Min(max, beside - 0.7f); if (halt) max = Math.Min(max, line - v.S + (v.V > 0.6f && v.Line == null ? 0.5f : -0.06f)); /* the light or somebody in the way came at the last moment: rolls a hand over the line, rather than stopping dead */ if (last && v.End > 0) max = Math.Min(max, v.End - v.S + 0.2f); if (ds > max) { ds = Math.Clamp(Math.Max(0, had - Hardest * dt) * dt, Math.Max(0, max), Math.Max(0, max + (v.Line is { Kind: TransitKind.Streetcar } ? 0 : 0.8f))); v.V = Math.Min(v.V, ds / Math.Max(dt, 1e-3f)); } if (!last && v.Line is { Kind: TransitKind.Streetcar }) ds = Math.Min(ds, Math.Max(0, line - v.S + 0.01f)); /* a streetcar never waits past the line: its sections would leave the rails */ v.S += ds; v.Odo += ds;
        if (ds < 0.01f) v.Wait += dt; else if (v.V > 2) v.Wait = v.Stuck = 0;
        // Nothing should ever hold a car in the middle of a free road. If something does after all, it doesn't stay there.
        if (v.Wait > 120 && ds < 0.001f && !halt && v.Line == null && v.Fire == null && (lead == null || lead.Tail - v.Nose > 9) && !GateDown(e)) { if (OldExit || (v.Idle += dt) > 8 /* the first of a line has just gone: the next ones need a moment to set off, and did not wait for nothing */) { Calm(v); Vanish(v); return; } } else v.Idle = 0;
        float lat = Side(e, v.Way, v.Lane, v.S), was = v.Lat; if (v.Turn < -3 && !last && !e.T.Divided && line - v.S < 11 && (OldSwing || v.Lane >= e.T.Lanes(v.Way) - 1)) lat = Math.Max(lat, Math.Min(e.T.Asphalt - 1.25f, lat + 1.3f)); /* swings out before it turns back, but never into a lane beside its own */ if (v.Urgent && !e.T.Divided && !e.T.OneWay) lat *= 0.35f; else if (v.Line == null && v.Lane >= 0 && !(last && v.End > 0 && v.End - v.S < 40)) lat += Drift(v, e); if (_urgent.Count > 0 && !v.Urgent) foreach (var u in _urgent) if (!u.Crossing && u.Edge == v.Edge && u.Way == v.Way && u.S < v.S + 4 && v.S - u.S < 45) { lat += Math.Min(0.9f, e.T.Parking * 0.4f); }
        if (v.Line is { Kind: TransitKind.Streetcar }) lat = v.Lat = was = Side(e, v.Way, 0, v.S); /* rails don't give way to anybody */ else Glide(v, lat, ds, dt); v.Between = MathF.Abs(v.Lat - lat) > 0.5f; var pd = v.Dir; v.Pos = Place(e, v.Way, v.S, v.Lat, out var dir); if (ds > 0.001f) { var r = new Vector3(-dir.Z, 0, dir.X); dir = (dir + r * Math.Clamp((v.Lat - was) / Math.Max(ds, 0.01f), -0.35f, 0.35f)).Normalized(); }
        v.Dir = pd.Lerp(dir, Math.Min(1, dt * 12)).Normalized(); if (e.T.Divided && v.Line is not { Kind: TransitKind.Streetcar })
        {
            // Beside a median a long vehicle straightens out as it gets there, or its nose or its tail would hang over the kerb.
            Place(e, v.Way, v.S, 0, out var go); var r = new Vector3(-go.Z, 0, go.X); float most = Math.Max(0.004f, (v.Lat - e.T.MedianHalf - VehicleRenderer.Info(v.Kind).Width * 0.5f - 0.05f) / (v.Len * 0.5f)), x = v.Dir.Dot(r); if (MathF.Abs(x) > most) v.Dir = (go * MathF.Sqrt(1 - Math.Min(1, most * most)) + r * most * MathF.Sign(x)).Normalized();
        }
        if (Swings(v)) OnAxles(v, e, line); SteerFrom(v, pd, ds, dt);
    }
    /// <summary>
    /// How hard a driver speeds up or brakes, in m/s2. Far from anybody they ease towards the speed they like. Behind somebody they keep their distance, but when that
    /// distance is suddenly shorter, because a car moved in, they only brake as hard as it takes not to hit it and let the gap grow again by itself.
    /// </summary>
    /// <summary>Nobody keeps exactly to the middle of a lane: a hand or two to either side, slowly, less where the lane is narrow.</summary>
    static float Drift(Car v, RoadEdge e) => Math.Min(0.04f + 0.17f * v.Habit(5), Math.Max(0, (e.T.LaneW - VehicleRenderer.Info(v.Kind).Width) * 0.5f - 0.2f)) * (0.65f * MathF.Sin(v.Odo * 0.041f + v.P.Seed % 71) + 0.35f * MathF.Sin(v.Odo * 0.017f + v.P.Seed % 37));
    /// <summary>As hard as tires can brake, m/s2.</summary>
    const float Hardest = 8.5f;
    static float Pedal(Car v, float v0, float want, float room, float lv, bool fast, float dt)
    {
        float up = v.Line != null ? 2.4f : 1.9f + v.Habit(1); float x = v.V / Math.Max(0.5f, v0), free = Math.Max(up * (1 - x * x * x * x), fast ? -2f : -4f), a = free; if (room < 1e8f)
        {
            float gap = Math.Max(want + v.V * (v.V - lv) / 4.9f, 1.6f), close = Math.Max(room, 0.3f), need = v.V > lv ? (v.V * v.V - lv * lv) / (2 * Math.Max(room - 1.2f, 0.3f)) : 0; float q = gap / close; a = Math.Max(free - up * q * q, Math.Min(free, -(need * (1.05f + 0.1f * v.Habit(3)) + 0.4f)));
        }
        a = Math.Clamp(a, -8, up); if (a < v.Push) a = Math.Max(a, v.Push - (a > -4.5f ? 9 : 28) * dt); /* a foot goes down fast in an emergency, but never from one picture to the next */ else if (a > v.Push) a = Math.Min(a, Math.Max(v.Push, -2) + 7 * dt); if (v.V < 1.5f && a > 0) a = Math.Max(a, 0.8f); v.Push = a; return a;
    }
    /// <summary>Sideways into the middle of its lane: it starts to slide gently and stops gently, like a hand on the wheel and not like a tram on a switch.</summary>
    static void Glide(Car v, float lat, float ds, float dt)
    {
        if (!float.IsFinite(lat) || !Sound(v)) return; /* the next step takes it off the road, see Drive */ float off = lat - v.Lat, most = Math.Min(1.7f, v.V * 0.28f) + v.V * 0.02f, hard = v.V > 12 ? 1.5f : 4, want = Math.Min(most, MathF.Sqrt(2 * hard * 0.8f * MathF.Abs(off)) + 0.04f) * MathF.Sign(off); v.Slide = Mathf.MoveToward(v.Slide, want, hard * dt); if (MathF.Abs(v.Slide) > most) v.Slide = most * MathF.Sign(v.Slide); float step = v.Slide * dt;
        if (MathF.Abs(off) <= Math.Max(MathF.Abs(step), 0.004f) && (off == 0 || step * off >= 0)) { v.Lat = lat; v.Slide = 0; } else v.Lat += step;
    }
    /// <summary>What drivers do on highways and ramps: speed up before they join, slow down in time for an exit, get out of a lane that ends, and let others in from it.</summary>
    void Highway(Car v, RoadEdge e, RoadNode n, float line, float d, float brake, Car lead, ref float v0, List<(float, float)> take)
    {
        var f = v.I + 1 < v.T.Edges.Length ? _c.Net.Edges.GetValueOrDefault(v.T.Edges[v.I + 1]) : null; int lanes = e.T.Lanes(v.Way); if (f != null && f.T.TakesMergeLane && e.T.Kind == RoadKind.Ramp) { float top = Math.Min(f.T.SpeedKmh / 3.6f * 0.85f, e.C.IsArc ? MathF.Sqrt(4f * e.C.R) : Math.Min(99, MathF.Sqrt(4f * e.C.Tightest()))); v0 = Math.Max(v0, Math.Min(top, MathF.Sqrt(v0 * v0 + 2.4f * Math.Max(0, 110 - d)))); }
        if (e.T.TakesMergeLane)
        {
            // The exit may be a few pieces of highway further on, and a short one leads right up to a junction: slow down in time for that, not at the last moment.
            float far = Math.Max(0, d); for (int k = v.I + 1; k < v.T.Edges.Length && far < 260; k++)
            {
                if (!_c.Net.Edges.TryGetValue(v.T.Edges[k], out var x)) break; int w = v.T.Dirs[k]; if (x.T.TakesMergeLane) { if (k > v.I + 1 || lead == null) { var l = Queue(x.Id, w, Math.Min(v.Lane, x.Lanes(w) - 1)); if (l.Count > 0 && l[0].V < v.V - 3 && far < 160) { v0 = Math.Min(v0, MathF.Sqrt(l[0].V * l[0].V + 3f * Math.Max(0, far + l[0].Tail - 12))); break; } } far += x.Length; continue; }
                float vr = TopSpeed(v, x); if (x.T.Kind != RoadKind.Ramp || k + 1 < v.T.Edges.Length && _c.Net.Edges.TryGetValue(v.T.Edges[k + 1], out var y) && !y.T.Fast) vr = Math.Min(vr, MathF.Sqrt(16 + 3.6f * (x.T.Kind == RoadKind.Ramp ? x.Length : 0))); v0 = Math.Min(v0, MathF.Sqrt(vr * vr + 3f * far)); break;
            }
        }
        uint hand = e.T.TakesMergeLane ? LanesOn(v) : ~0u; /* the lanes that lead where they go, if the player joined them by hand at the end of this piece */
        // Behind somebody slower than they would like to go, people move over, unless they leave the highway soon.
        if (lanes > 1 && v.Lane < lanes && lead != null && v.Line == null && v.Kind != VehicleKind.SemiTruck && !v.Between && v.Want == v.Lane && (_tick + v.P.Seed) % 11 == 0 && d > 60 && lead.V < v0 - 1.5f && lead.Tail - v.Nose < v.V * 2.4f + 8 && !LeavesSoon(v))
            foreach (int o in stackalloc[] { -1, 1 }) { int ln = v.Lane + o; if (ln < 0 || ln >= lanes || (hand >> (ln + 1) & 1) == 0) continue; Car next = null; foreach (var c in Queue(e.Id, v.Way, ln)) if (c.S > v.S) { next = c; break; } if (next != null && next.V < lead.V + 1.5f && next.Tail - v.Nose < 60) continue; if (o > 0 && ln >= GoOn(v, e)) break; /* that lane ends soon */ v.Want = ln; break; }
        if (hand != ~0u && !(v.Lane >= lanes && e.TaperOut(v.Way)) /* a lane that closes first: see below */) { ByHand(v, e, n, d, hand, ref v0); return; }
        if (!e.Merge(v.Way) || v.Lane < lanes - 1) return;
        // How far the lane beside the highway still goes, over all its pieces, and whether it ends in the exit this driver takes.
        float left = e.Length - v.S; bool mine = false, runs = f != null && f.T.TakesMergeLane && f.Merge(v.T.Dirs[v.I + 1]); if (!e.TaperOut(v.Way)) for (int k = v.I + 1; k < v.T.Edges.Length && left < 900; k++) { if (!_c.Net.Edges.TryGetValue(v.T.Edges[k], out var x)) break; if (x.T.IsRamp) { mine = OnRight(v.T.Dirs[k] == 0 ? x.A : x.B, x); break; } if (!x.T.TakesMergeLane || !x.Merge(v.T.Dirs[k])) break; left += x.Length; if (x.TaperOut(v.T.Dirs[k])) break; }
        if (v.Lane >= lanes)
        {
            // Who takes that exit stays in the lane from the onramp on. The others have its whole length to move over: some do so soon, others drive on for a while, and nobody stays behind a slower car.
            if (mine) { v.Want = lanes; if (!runs) return; }
            else
            {
                float done = v.S - CutIn(e, v.Way); for (int k = v.I - 1; k >= 0 && done < 900; k--) { if (!_c.Net.Edges.TryGetValue(v.T.Edges[k], out var x) || !x.T.TakesMergeLane || !x.Merge(v.T.Dirs[k])) break; done += x.Length; }
                bool over = (done > 14 + 0.55f * v.Habit(7) * Math.Max(0, done + left - 110) || lead != null && lead.V < v.V - 2 && lead.Tail - v.Nose < 40) && !(runs && d < 25) /* not right at a joint: whoever comes behind would see them too late */; v.Want = over ? lanes - 1 : lanes; if (over && (_tick + v.P.Seed) % 3 == 0) Shift(v, e, lanes - 1); if (v.Lane < lanes) return;
            }
            if (e.TaperOut(v.Way) || !mine && !runs && n.Legs.Length > 2) { bool closes = e.TaperOut(v.Way); float g = line - (closes ? e.TaperLength * 0.7f : 14) - v.Nose; /* where there is still room to move over from a standstill */ if (!closes && v.Wait > 8 && v.Gave < 3 && v.Line == null && v.Fire == null && line - v.Nose < 30 && (_tick + v.P.Seed) % 9 == 0 && LegOf(n, e, v.Way == 1) is >= 0 and var at && OtherWay(v, e, n, at) is { } way) { v.Gave++; Adopt(v, e, way); Calm(v); return; } /* nobody lets them in: they take the exit like everybody behind them */ if (g < brake + 20) { take.Add((Math.Max(0.15f, g + 1), 0)); v0 = Math.Min(v0, MathF.Sqrt(9 + 3.2f * Math.Max(0, g))); } }
        }
        else
        {
            if (mine && left < 320) v.Want = lanes; // the lane leads to our exit, over whatever joints there are
            if (!OldMerge && !runs && LetMerge(v, e, n, line, lead) is { } gap) { take.Add((gap.room, gap.speed)); return; }
            // Somebody in the merge lane beside or ahead of us runs out of road: half of the drivers ease off and let them in.
            if (v.V > 4 && v.P.Seed % 2 == 0 && !runs && (e.TaperOut(v.Way) || n.Legs.Length > 2)) foreach (var c in Queue(e.Id, v.Way, lanes)) { float g = c.Tail - v.Nose; if (g < 3) continue; if (g > 45) break; if (!e.TaperOut(v.Way) && c.I + 1 < c.T.Edges.Length && _c.Net.Edges.TryGetValue(c.T.Edges[c.I + 1], out var to) && to.T.IsRamp) continue; if (line - (e.TaperOut(v.Way) ? e.TaperLength : 0) - c.S < 90) { take.Add((g + 6, Math.Max(c.V, 5))); break; } }
        }
    }
    /// <summary>For tests: at a crawl nobody lets anybody in from a merge lane, as up to 6.1.2.</summary>
    public static bool OldMerge;
    /// <summary>For tests: only a freeway that crawls lets anybody in, as first built for this version.</summary>
    public static bool OnlyCrawls;
    /// <summary>
    /// Zipper merging: the first one behind a car that is running out of merge lane stays back until that car is in, and then it goes on: one each, taking turns. Nobody does it twice on the same piece, nobody brakes
    /// hard for it, and whoever does not come over although there is room is not waited for. On a freeway that flows it is a matter of easing off a little in the last seconds before the lane ends, for each car in it; and for
    /// somebody who has come to a stop at its end those behind slow down from far away, or that one would stand there until the traffic is over.
    /// </summary>
    (float room, float speed)? LetMerge(Car v, RoadEdge e, RoadNode n, float line, Car lead)
    {
        if (v.V > 9 && (OnlyCrawls || v.Line != null) || v.Urgent || v.Between || v.Yielded == v.Edge * 2 + v.Way || !e.TaperOut(v.Way) && n.Legs.Length < 3) return null; var q = Queue(e.Id, v.Way, e.T.Lanes(v.Way)); float stop = line - (e.TaperOut(v.Way) ? e.TaperLength * 0.7f : 0);
        for (int i = q.Count - 1; i >= 0; i--)
        {
            var c = q[i]; if (c.Want >= c.Lane) continue; if ((v.V > 9 || c.V > 9) && !OnlyCrawls) { if (Eases(v, e, c, stop, lead) is { } gap) return gap; continue; }
            if (c.V > 9 || stop - c.Nose > 70) return null;
            float g = c.Tail - v.Nose; if (g < (v.YieldTo == c ? -0.5f : 1) || g > 30 || lead != null && lead.Nose < c.Tail - 1 && lead.Yielded != v.Edge * 2 + v.Way /* somebody else is the first behind them */) return null;
            if (v.V > c.V && (v.V * v.V - c.V * c.V) / (2 * Math.Max(g - 1, 0.5f)) > 3) return null; bool open = lead == null || lead.Tail - c.Nose > 11; if (v.YieldTo != c) { v.YieldTo = c; v.YieldAt = 0; } if (!open) v.YieldAt = 0; else if (v.YieldAt <= 0) v.YieldAt = _clock; else if (_clock - v.YieldAt > 6) { v.Yielded = v.Edge * 2 + v.Way; return null; }
            return (Math.Max(0.05f, g - Gap - 1), c.V); /* a little more than between two in a queue, or they would not dare to come over (see Shift) */
        }
        return null;
    }
    /// <summary>The same at speed: how far and how fast to follow somebody in the merge lane, for the one driver behind them who can do so gently.</summary>
    (float room, float speed)? Eases(Car v, RoadEdge e, Car c, float stop, Car lead)
    {
        bool stands = c.V < 2; if (stop - c.Nose > 25 + c.V * 5) return null; float g = c.Tail - v.Nose, slower = Math.Max(0, v.V - c.V), hard = v.V * v.V > c.V * c.V ? (v.V * v.V - c.V * c.V) / (2 * Math.Max(g - Gap - 1, 0.5f)) : 0;
        if (g < (v.YieldTo == c ? -1 : 0.5f) || g > 12 + v.V * 0.8f + (stands ? v.V * v.V / 3.6f : slower * slower / 3) || hard > 2.6f && !(v.YieldTo == c && hard < 4)) return null;
        // The first behind them, unless that one is past the point where it could still do it, or has let somebody in already.
        if (lead != null && lead.Nose < c.Tail - 0.5f && lead.Yielded != v.Edge * 2 + v.Way && (lead.V * lead.V - c.V * c.V) / (2 * Math.Max(c.Tail - lead.Nose - Gap - 1, 0.5f)) < 2.6f) return null;
        if (v.YieldTo != c) { v.YieldTo = c; v.YieldAt = 0; } if (g > 6 + v.V || lead != null && lead.Tail - c.Nose < Gap + c.V * 0.4f) v.YieldAt = 0; else if (v.YieldAt <= 0) v.YieldAt = _clock; else if (_clock - v.YieldAt > 6) { v.Yielded = v.Edge * 2 + v.Way; return null; }
        return (Math.Max(0.05f, g - Gap - 1 + (stands ? 0 : 1.4f)), c.V);
    }
    /// <summary>On a freeway whose lanes the player joined by hand: into a lane that leads where they go, slower the closer it gets. Whoever does not make it takes the way their lane leads and goes on from there, instead of standing on the freeway.</summary>
    void ByHand(Car v, RoadEdge e, RoadNode n, float d, uint hand, ref float v0)
    {
        if ((hand >> (v.Lane + 1) & 1) != 0) { if ((hand >> (v.Want + 1) & 1) == 0) v.Want = v.Lane; return; } if (hand == 0) return; if (v.Want == v.Lane || (hand >> (v.Want + 1) & 1) == 0) v.Want = Best(v, e, hand);
        if (d < 100 + v.V * 6 * Math.Abs(v.Want - v.Lane)) v0 = Math.Min(v0, MathF.Sqrt(64 + 3 * Math.Max(0, d - 30)));
        if (d > 12 + v.V * 1.5f || v.Between || v.Urgent || v.Line != null || v.Fire != null || v.Gave > 4 || v.Tried == v.Edge) return; v.Tried = v.Edge; _why = 6; if (OtherWay(v, e, n, LegOf(n, e, v.Way == 1), true) is { Edges.Length: > 1 } way) { v.Gave++; Adopt(v, e, way); v.Want = v.Lane; Missed++; }
    }
    /// <summary>For tests: exits as in 4.4, where whoever came past the queue moved in at the front of it. And how many drove on because the queue began behind them.</summary>
    public static bool OldExits; public int Missed; readonly List<(RoadEdge x, int w, float from)> _exit = new();
    /// <summary>
    /// The exit this driver takes, if it lies on the right with a lane of its own to queue in: metres until it leaves the highway, the lane that leads there on this road, how long that lane is, and the last car of
    /// the queue standing or crawling in it, over all the joints on the way. Not where the highway itself parts, nor where the player joined the lanes by hand: there several lanes may lead out.
    /// </summary>
    bool ExitAhead(Car v, RoadEdge e, out float far, out int lane, out float lead, out int queue, out float tail, out float speed)
    {
        far = lead = tail = speed = 0; lane = -1; queue = 0; _exit.Clear(); _exit.Add((e, v.Way, 0)); float at = e.Length; var m = v.Way == 0 ? e.B : e.A; bool found = false;
        for (int k = v.I + 1; k < v.T.Edges.Length && at - v.S < 1500; k++)
        {
            if (!_c.Net.Edges.TryGetValue(v.T.Edges[k], out var f)) return false; int w = v.T.Dirs[k];
            if (f.T.IsRamp) { var (x, wx, _) = _exit[^1]; int leg = LegOf(m, x, wx == 1); if (m.Legs.Length < 3 || leg < 0 || m.Linked(leg) || MergeLane.Fork(m, f) != 0 || !OnRight(m, f)) return false; found = true; break; }
            if (!f.T.TakesMergeLane) return false; _exit.Add((f, w, at)); at += f.Length; m = w == 0 ? f.B : f.A;
        }
        if (!found) return false; { var (x, w, _) = _exit[^1]; far = at - CutOut(x, w) - v.S; }
        // From the exit back. A queue is everybody slow, close behind each other; it may go on in the outer lane of the highway where the exit lane is full.
        float front = at - CutOut(_exit[^1].x, _exit[^1].w), slack = 60; bool own = true, more = true; int cap = 99;
        for (int i = _exit.Count - 1; i >= 0; i--)
        {
            var (x, w, from) = _exit[i]; int n = x.T.Lanes(w); own &= x.Merge(w) && !x.TaperOut(w); cap = Math.Min(cap, n); lane = own ? n : cap - 1; if (own) lead += x.Length; if (!more) continue; var q = Queue(x.Id, w, lane);
            for (int j = q.Count - 1; j >= 0; j--) { var c = q[j]; if (c == v || front - from - c.Nose > slack) { more = false; break; } if (c.V > 9) continue; front = from + c.Tail; speed = c.V; slack = 40; queue++; }
        }
        tail = front - v.Nose; if (lead == 0) lead = 1e9f; return true;
    }
    /// <summary>
    /// Leaving the highway: into the lane of the exit in time for the speed, the lanes to cross and the end of the queue in it, and behind the last car of that queue. Whoever is already beside it does not
    /// drive on to the front and squeeze in there, nor stand in a lane where others drive through: they miss the exit and find another way, if there is one.
    /// </summary>
    void LineUp(Car v, RoadEdge e, RoadNode n, ref float v0)
    {
        if (OldExits || v.Urgent || v.Between || v.Want == v.Lane && v.Lane < e.T.Lanes(v.Way) && (_tick + v.P.Seed) % 6 != 0 || !ExitAhead(v, e, out float far, out int lane, out float lead, out int queue, out float tail, out float speed) || v.Lane > lane) return;
        int over = lane - v.Lane; bool jam = queue > 2, here = _exit.Count == 1; float room = far - v.Len * 0.5f; int cross = over + (lane < e.T.Lanes(v.Way) && lead < 1e8f ? 1 : 0); /* the lane that leads off may only begin further on */ if (over == 0)
        {
            // In the lane that only leads off: whoever is a little ahead of us beside it and has to come over is let in. Not where a queue stands, they have to go behind that.
            if (jam || far < 300) v.Want = lane; if (!jam && v.Lane >= e.T.Lanes(v.Way)) foreach (var c in Queue(e.Id, v.Way, v.Lane - 1)) if (c.S > v.S) { if (c.Want > c.Lane && !c.Between && c.Tail < v.Nose + 2 + v.V * 0.65f) v0 = Math.Min(v0, Math.Max(8, c.V - 4)); break; }
            return;
        }
        // Side by side with somebody in the lane they need, at the same speed, the gap never comes: ease off a little and move in behind them.
        if (v.Want > v.Lane && room < 700 && (tail > 0 || !jam)) foreach (var c in Queue(e.Id, v.Way, v.Lane + 1)) if (c.Nose > v.Tail - 3 - c.V * 0.6f - Math.Max(0, c.V - v.V) * Math.Max(0, c.V - v.V) / 2.4f && (c.S >= v.S || c.Lane < e.T.Lanes(v.Way))) { if (c.Tail < v.Nose + 2 + v.V * 0.4f) v0 = Math.Min(v0, Math.Max(8, c.V - 3.5f)); break; }
        if (!jam) { if (room < 150 + v.V * 9 * cross) v.Want = lane; if (!here || room > Math.Min(v.V * v.V / 8 + 8, lead * 0.2f)) return; }
        else
        {
            // Down to the speed of the queue by the time they get there, gently and never so slow that the lane they are still in comes to a stop.
            float least = Math.Max(speed, 8); if (tail > 0) { if (tail < Math.Max(0, v.V * v.V - speed * speed) / 2 + 60 + v.V * 7 * cross) { v.Want = lane; v0 = Math.Min(v0, MathF.Sqrt(least * least + 2 * Math.Max(0, tail - 15))); } return; }
            if (tail > -12 && v.V < speed + 6) { v.Want = lane; v0 = Math.Min(v0, least); return; } /* beside the last one: they may still drop in behind */ if (!here) { v.Want = v.Lane; return; }
        }
        // Too late for this one.
        if (v.Tried == v.Edge) { v.Want = lane; return; } v.Tried = v.Edge; if (v.Line == null && v.Fire == null && v.Gave < 5 && (OtherWay(v, e, n, LegOf(n, e, v.Way == 1), true) ?? StraightOn(v, e)) is { Edges.Length: > 1 } way) { v.Gave++; Adopt(v, e, way); v.Want = v.Lane; Missed++; } else v.Want = lane;
    }
    /// <summary>For whoever missed the last exit there is: along the highway, out of the city or as far as it goes.</summary>
    Trip StraightOn(Car v, RoadEdge e)
    {
        var es = new List<int> { e.Id }; var ds = new List<byte> { v.Way }; var x = e; int w = v.Way; float len = 0; while (es.Count < 16 && len < 2500)
        {
            var m = w == 0 ? x.B : x.A; if (m.Outside) break; var go = x.C.Dir(w == 0 ? x.Length : 0) * (w == 0 ? 1 : -1); RoadEdge best = null; float most = 0.7f; foreach (var l in m.Legs) if (l.E != x && l.CanLeave && l.E.T.TakesMergeLane && l.Dir(0).Dot(go) is var d && d > most) { most = d; best = l.E; }
            if (best == null) break; x = best; w = x.A == m ? 0 : 1; es.Add(x.Id); ds.Add((byte)w); len += x.Length;
        }
        return es.Count < 2 ? null : new Trip { From = v.T.From, To = v.T.To, Wealth = v.T.Wealth, Mode = v.T.Mode, Purpose = v.T.Purpose, Weight = v.T.Weight, Edges = es.ToArray(), Dirs = ds.ToArray() };
    }
    bool LeavesSoon(Car v) { for (int k = v.I + 1; k < v.T.Edges.Length && k < v.I + 5; k++) if (!_c.Net.Edges.TryGetValue(v.T.Edges[k], out var f) || !f.T.TakesMergeLane) return true; return false; }
    /// <summary>How many lanes of this highway go on, the way this driver goes, as far as they think ahead: the outer ones end where it gets narrower, or where they leave as a ramp of their own.</summary>
    int GoOn(Car v, RoadEdge e)
    {
        int most = e.T.Lanes(v.Way); float far = e.Length; var at = v.Way == 0 ? e.B : e.A; for (int k = v.I + 1; k < v.T.Edges.Length && far < 700; k++)
        {
            if (!_c.Net.Edges.TryGetValue(v.T.Edges[k], out var f)) break; int w = v.T.Dirs[k]; if (f.T.IsRamp && at.Legs.Length == 2) most = 1; if (!f.T.TakesMergeLane) break; most = Math.Min(most, f.T.Lanes(w)); far += f.Length; at = w == 0 ? f.B : f.A;
        }
        return Math.Max(1, most);
    }
    /// <summary>Whether a ramp lies on the right of the highway it joins or leaves here.</summary>
    static bool OnRight(RoadNode n, RoadEdge ramp) => !MergeLane.At(n, ramp, out _, out _, out _, out bool right) || right;
    /// <summary>Where the highway parts a few pieces further on and the city or the player joined its lanes there: the lanes that lead where this car goes, bit 0 the innermost. 0 where nothing of the kind is near.</summary>
    uint LanesAhead(Car v, RoadEdge e)
    {
        if (!_c.Net.ByHand) return 0; float far = e.Length - v.S; var x = e; int w = v.Way; for (int k = v.I + 1; k < v.T.Edges.Length && far < 700; k++)
        {
            var n = w == 0 ? x.B : x.A; if (!_c.Net.Edges.TryGetValue(v.T.Edges[k], out var f)) return 0; int wf = v.T.Dirs[k]; if (n.Legs.Length > 2 && n.Exits.Length > 0 && LegOf(n, x, w == 1) is >= 0 and var leg && n.Linked(leg) && LegOf(n, f, wf == 0) is >= 0 and var to) { uint all = (1u << e.T.Lanes(v.Way)) - 1, m = LaneRules.LanesTo(n, leg, to) >> 1; if ((m & all) != all && m != 0) return (m & all) != 0 ? m & all : 1u << e.T.Lanes(v.Way) - 1; }
            if (!f.T.TakesMergeLane || f.T.Lanes(wf) != e.T.Lanes(v.Way)) return 0; far += f.Length; x = f; w = wf;
        }
        return 0;
    }
    /// <summary>The lane a car has to be in on a highway: the outer one or the one before the exit when it leaves soon, any but the merge lane otherwise. Nobody changes lanes without a reason.</summary>
    int HighwayLane(Car v, RoadEdge e)
    {
        if (LanesAhead(v, e) is > 0 and var lead) { if (v.Lane >= 0 && (lead >> v.Lane & 1) != 0) return v.Lane; int near = -1, few = int.MaxValue; for (int i = 0; i < e.T.Lanes(v.Way); i++) if ((lead >> i & 1) != 0 && Queue(e.Id, v.Way, i).Count * 2 + Math.Abs(i - v.Lane) is var c0 && c0 < few) { few = c0; near = i; } if (near >= 0) return near; } int n = e.T.Lanes(v.Way), on = GoOn(v, e); var at = v.Way == 0 ? e.B : e.A; for (int k = v.I + 1; k < v.T.Edges.Length && k < v.I + 4; k++)
        {
            if (!_c.Net.Edges.TryGetValue(v.T.Edges[k], out var f)) break; if (f.T.Kind == RoadKind.Ramp) { if (!OnRight(at, f) || at.Legs.Length == 2 || MergeLane.Fork(at, f) < 0) return 0; return k == v.I + 1 && e.Merge(v.Way) && !e.TaperOut(v.Way) ? n : on - 1; } if (!f.T.TakesMergeLane) return -2; at = v.T.Dirs[k] == 0 ? f.B : f.A;
        }
        n = on; while (n > 1 && Free(e, v.Way, n - 1) < 0.7f) n--; /* that lane stands, for an exit */ if (v.Lane >= n) return n - 1; if (n < 2) return 0; if (v.Kind == VehicleKind.SemiTruck) return n - 1; int home = v.Odo > 1 ? v.Lane : v.P.Seed % n, best = home, load = Queue(e.Id, v.Way, home).Count - 3; for (int i = 0; i < n; i++) if (i != home && Queue(e.Id, v.Way, i).Count is var c && c < load) { load = c; best = i; } return best;
    }
    /// <summary>Turning in or out, a car swings its tail the other way. Beside a median it keeps that much further out.</summary>
    static void OffMedian(Car v, RoadEdge e, float share = 1)
    {
        if (!e.T.Divided) return; var p = Flat(v.Pos); float s = e.C.Closest(p, out _); if (s < 0.1f || s > e.Length - 0.1f) return; int sg = v.Way == 0 ? 1 : -1; var r = e.C.Right(s) * sg; var f = Flat(v.Dir).Normalized(); float lat = (p - e.C.At(s)).Dot(r), sin = MathF.Abs(f.Dot(r)), w = VehicleRenderer.Info(v.Kind).Width * 0.5f, over = e.T.MedianHalf + 0.05f - (lat - sin * v.Len * 0.5f - w * MathF.Sqrt(Math.Max(0, 1 - sin * sin))); if (lat > 0 && over > 0 && over < 3) v.Pos += new Vector3(r.X, 0, r.Y) * over * share;
    }
    /// <summary>How fast people take a curve of this radius without holding on to anything.</summary>
    static float TurnSpeed(float r, bool circle = false) => Math.Clamp(MathF.Sqrt(2.6f * Math.Max(3, r)), circle ? 6.2f : 3.6f, 14); // a circle is built to be driven through, not around a corner
    static void SteerFrom(Car v, Vector3 before, float ds, float dt)
    {
        if (ds < 0.002f) return; float turn = before.X * v.Dir.Z - before.Z * v.Dir.X; float st = Math.Clamp(-MathF.Atan(VehicleRenderer.Info(v.Kind).Wheelbase * turn / ds), -0.6f, 0.6f); v.Steer = Mathf.Lerp(v.Steer, st, Math.Min(1, dt * 6));
    }

    // ------------------------------------------------------------ lanes

    /// <summary>Signed turn at the end of the current road: positive right.</summary>
    float TurnAhead(Car v)
    {
        if (v.I + 1 >= v.T.Edges.Length || !_c.Net.Edges.TryGetValue(v.Edge, out var e) || !_c.Net.Edges.TryGetValue(v.T.Edges[v.I + 1], out var f)) return 0; if (f == e) return -MathF.PI; /* turning back is a very sharp left */
        Place(e, v.Way, e.Length - CutOut(e, v.Way), 0, out var a); int w2 = v.T.Dirs[v.I + 1]; Place(f, w2, CutIn(f, w2), 0, out var b); return MathF.Atan2(a.X * b.Z - a.Z * b.X, a.X * b.X + a.Z * b.Z);
    }
    /// <summary>A road that bends, with nothing else meeting it there, is no turn: everybody keeps their lane around it and looks for the right one at the next real junction. As a turn it sent all of them through one lane, with a few metres behind the bend to spread out again.</summary>
    static bool JustBends(Car v, RoadEdge e, RoadEdge f, RoadNode n) => !OldBends && e != f && !e.T.IsRamp && !f.T.IsRamp && Plain(v, n, e, f);
    bool JustBends(Car v, RoadEdge e) => v.I + 1 < v.T.Edges.Length && _c.Net.Edges.TryGetValue(v.T.Edges[v.I + 1], out var f) && JustBends(v, e, f, v.Way == 0 ? e.B : e.A);
    /// <summary>A long truck cuts the corner of a tight bend and needs some of the lane beside it: nobody goes around side by side with one, whoever is in the bend first goes first.</summary>
    bool TruckBeside(Car v, RoadEdge e, RoadEdge f, int w2, RoadNode n, int leg)
    {
        bool big = v.Len > 9; foreach (var o in InNode(n.Id)) if (o != v && o.From == leg && o.Lane != v.Lane && (o.Len > 9 || big) && o.U - o.Len * 0.5f < Math.Max(v.Len * 0.5f, 4) + 3) { v.By = o; v.Broad = big ? _tick : v.Broad; return true; }
        // Somebody who stands just behind the bend is in the way of a truck, and a truck there still has its tail in it.
        float s = CutIn(f, w2); int mine = LaneInto(f, w2, v); for (int i = 0; i < CarLanes(f, w2); i++) if (i != mine) { var q = Queue(f.Id, w2, i); if (q.Count > 0 && (big || q[0].Len > 9) && q[0].Tail < s + (big ? v.Len * 0.5f : 1)) { v.By = q[0]; v.Broad = big ? _tick : v.Broad; return true; } }
        // A truck that has waited a while for that gets its turn: the others stay behind the line until it is around.
        if (!big) for (int i = 0; i < CarLanes(e, v.Way); i++) if (i != v.Lane) { var q = Queue(e.Id, v.Way, i); if (q.Count > 0 && q[^1] is { Wait: > 3 } o && o.Broad >= _tick - 3 && o.Broad > 0) { v.By = o; return true; } }
        return false;
    }
    /// <summary>
    /// Something long goes around a corner with its two axles on the line, not with its middle on it and its nose and tail hanging out on the far side: its middle cuts the corner a little and its ends swing out a little,
    /// half as far as they did. The front axle steers as soon as it is over the stop line, while the middle is still on the road before it, and the rear one comes around last, when the middle is on the road behind it.
    /// </summary>
    /// <summary>From the middle to either axle. A semi in the lane on the inside of the corner cuts it with its middle rather than swinging its nose over the lane beside it.</summary>
    static float Axle(Car v) => v.Len * (v.Kind == VehicleKind.SemiTruck && v.Inner ? 0.42f : 0.35f);
    static void OnAxles(Car v, Vector3 front, Vector3 rear) { var go = front - rear; if (go.LengthSquared() < 0.1f) return; v.Dir = go.Normalized(); v.Pos = rear + go * 0.5f; }
    /// <summary>Whether that goes for this one: streetcars follow their rails.</summary>
    static bool Swings(Car v) => !OldTrucks && v.Len > 7 && v.Line is not { Kind: TransitKind.Streetcar };
    /// <summary>A place on the way through a junction; before its start and behind its end straight on.</summary>
    static Vector3 Along(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float l, float u) => u < 0 ? a + (b - a).Normalized() * u : u > l ? d + (d - c).Normalized() * (u - l) : Bez(a, b, c, d, u / l);
    static void OnAxles(Car v) => OnAxles(v, Along(v.A, v.B, v.C, v.D, v.L, v.U + Axle(v)), Along(v.A, v.B, v.C, v.D, v.L, v.U - Axle(v)));
    /// <summary>The same on the road before and behind the junction, while one of the axles is in it.</summary>
    void OnAxles(Car v, RoadEdge e, float line)
    {
        float fore = Axle(v), aft = Axle(v), over = v.S + fore - line, back = CutIn(e, v.Way) - (v.S - aft); bool from = back > 0 && v.Swung == v.Edge && v.L > 3, to = over > 0 && MathF.Abs(v.Turn) > 0.3f && MathF.Abs(v.Turn) < 3; if (to) v.Inner = v.Turn > 0 ? v.Lane >= (RightOpen(e, v.Way) ? e.T.Lanes(v.Way) : LanesNow(e, v.Way)) - 1 : v.Lane <= 0; if (!from && !to) return;
        Vector3 front = v.Pos + v.Dir * fore, rear = v.Pos - v.Dir * aft; if (from) rear = Along(v.A, v.B, v.C, v.D, v.L, v.L - back);
        if (to && v.I + 1 < v.T.Edges.Length && _c.Net.Edges.TryGetValue(v.T.Edges[v.I + 1], out var f)) { int w2 = v.T.Dirs[v.I + 1]; WayOver(v, e, f, w2, LaneInto(f, w2, v), out var a, out _, out var b, out var c, out var d, out _); float l = 0; var q = a; for (int i = 1; i <= 10; i++) { var p = Bez(a, b, c, d, i / 10f); l += p.DistanceTo(q); q = p; } if (l > 3) front = Along(a, b, c, d, l, over); }
        OnAxles(v, front, rear);
    }
    /// <summary>For tests: trucks turn beside cars as up to 6.1.2.</summary>
    public static bool OldTrucks;
    /// <summary>The same where two lanes turn at a real junction: cars go around side by side, but beside something long nobody does. Whoever is in first goes first and the other follows as soon as its tail has passed; the lanes take turns, so neither waits for the whole green.</summary>
    bool TruckTurns(Car v, RoadEdge e, RoadEdge f, int w2, RoadNode n, int leg, int outLeg)
    {
        WayOver(v, e, f, w2, LaneInto(f, w2, v), out var a, out _, out var b, out var c, out var d, out _); float round = (a.DistanceTo(b) + b.DistanceTo(c) + c.DistanceTo(d) + a.DistanceTo(d)) * 0.5f / MathF.Abs(v.Turn); bool Tight(Car x) => x.Len > 9 && x.Len * x.Len * 0.061f / round > (v.Turn > 0 ? 0.65f : 0.85f); /* how far its middle or its ends leave the lane: up to that much there is room beside it, less around the short corner to the right */
        bool big = Tight(v); foreach (var o in InNode(n.Id)) if (o != v && o.From == leg && o.To == outLeg && o.Lane != v.Lane && (big || Tight(o)) && !o.Creep && o.U - o.Len * 0.5f < 1) { v.By = o; v.Broad = big ? _tick : v.Broad; return true; }
        // Its nose is over the line already: it goes first.
        float line = e.Length - CutOut(e, v.Way); if (v.Nose < line + 0.3f) for (int i = -1; i < (e.Flex ? e.T.Lanes(v.Way) : CarLanes(e, v.Way)); i++) if (i != v.Lane) { var q = Queue(e.Id, v.Way, i); if (q.Count > 0 && q[^1] is var o && o.Nose > line + 0.5f && (big || Tight(o)) && o.I + 1 < o.T.Edges.Length && o.T.Edges[o.I + 1] == f.Id) { v.By = o; v.Broad = big ? _tick : v.Broad; return true; } }
        // Its turn comes after one car from the lane beside it, not after all of them.
        if (!big) for (int i = -1; i < (e.Flex ? e.T.Lanes(v.Way) : CarLanes(e, v.Way)); i++) if (i != v.Lane) { var q = Queue(e.Id, v.Way, i); if (q.Count > 0 && q[^1] is { Wait: > 3 } o && o.Broad >= _tick - 3 && o.Broad > 0 && o.I + 1 < o.T.Edges.Length && o.T.Edges[o.I + 1] == f.Id) { v.By = o; return true; } }
        return false;
    }
    /// <summary>Turning back goes from the lane beside the median only, or from the turn lane where there is one. Everybody else has to go on another way: see GiveUp.</summary>
    static bool WideTurnBack(Car v, RoadEdge e, RoadEdge f, int w2, RoadNode n) => !OldBends && f == e && w2 != v.Way && n.Legs.Length > 1 && v.Line == null && !v.Urgent && v.Lane != (Lanes.Pocket(e, v.Way) ? -1 : 0);
    /// <summary>For tests: whoever turns around swings out over the lane beside, as up to 7.1.</summary>
    public static bool OldSwing;
    /// <summary>For tests: a bend in a road counts as a turn, as up to 6.1.2.</summary>
    public static bool OldBends;
    /// <summary>The lane this car needs at the next junction. Turn pockets count as lane -1; the outer lane is closed where only buses may use it.</summary>
    int PickLane(Car v, RoadEdge e)
    {
        int n = LanesNow(e, v.Way), open = CarLanes(e, v.Way); v.Turn = TurnAhead(v); float turn = JustBends(v, e) ? 0 : v.Turn; if (v.Line is { Kind: TransitKind.Streetcar }) return 0; if (LanesOn(v) is var mine && mine != ~0u) return Best(v, e, mine); if (e.T.TakesMergeLane && MathF.Abs(turn) < 0.6f && HighwayLane(v, e) is >= 0 and var hw) return hw; if (v.Line != null && MathF.Abs(turn) < 0.6f) return n - 1; /* buses keep to the kerb */ if (turn < -0.6f && Lanes.Pocket(e, v.Way)) return -1; if (turn > 0.6f && RightOpen(e, v.Way)) return e.T.Lanes(v.Way) - 1; /* the end of the rush-hour lane */ if (n <= 1) return 0; bool bus = v.Kind == VehicleKind.Bus || v.Urgent; if (bus && open < n) return n - 1;
        if (turn > 0.6f) return n - 1; if (turn < -0.6f) return 0; if (Berth(v, e) is >= 0 and var berth) return berth;
        if (!e.T.Fast && v.I + 1 < v.T.Edges.Length && _c.Net.Edges.TryGetValue(v.T.Edges[v.I + 1], out var on) && on.T.Kind == RoadKind.Ramp && (v.Way == 0 ? e.B : e.A) is { Legs.Length: > 2 } at) return RampRight(at, on, e) ? open - 1 : 0; // on to a ramp from the lane beside it
 if (Junctions.Ring(e)) return v.I + 2 < v.T.Edges.Length && _c.Net.Edges.TryGetValue(v.T.Edges[v.I + 1], out var f) && Junctions.Ring(f) ? 0 : n - 1;
        if (!OldLanes && NextSide(v, e) is var side && side != 0) return side > 0 ? open - 1 : 0; // the turn after this junction comes too soon to change lanes behind it
        if (v.Kind == VehicleKind.SemiTruck) return open - 1; int best = v.P.Seed % open, load = 99; for (int i = 0; i < open; i++) { int c = Queue(e.Id, v.Way, i).Count * 2 + (i == best ? 0 : 1); if (c < load) { load = c; best = i; } } return best;
    }
    /// <summary>The lanes that lead where this car goes next, where the player joined them by hand: bit 0 is the turn lane, bit 1 the innermost. All bits where nobody did, or nobody asks.</summary>
    uint LanesOn(Car v)
    {
        if (!_c.Net.ByHand || v.I + 1 >= v.T.Edges.Length || v.Line is { Kind: TransitKind.Streetcar } || !_c.Net.Edges.TryGetValue(v.Edge, out var e)) return ~0u; var n = v.Way == 0 ? e.B : e.A; if (n.Exits.Length == 0) return ~0u;
        int leg = LegOf(n, e, v.Way == 1); if (!n.Linked(leg) || !_c.Net.Edges.TryGetValue(v.T.Edges[v.I + 1], out var f)) return ~0u; return LaneRules.LanesTo(n, leg, LegOf(n, f, v.T.Dirs[v.I + 1] == 0));
    }
    /// <summary>The emptiest of these lanes, the one it is in if that is as good. A bus lane only for buses, unless it is the only way.</summary>
    int Best(Car v, RoadEdge e, uint can)
    {
        int all = LanesNow(e, v.Way), open = CarLanes(e, v.Way); if (e.Flex && all < e.T.Lanes(v.Way) && !(v.Turn > 0.6f && RightOpen(e, v.Way)) && (can & ~(1u << e.T.Lanes(v.Way))) != 0) can &= ~(1u << e.T.Lanes(v.Way)); /* cars are parked there */ if (can == 0) return Math.Clamp(v.Lane, 0, all - 1); bool bus = v.Kind == VehicleKind.Bus || v.Urgent; if (!bus && open < all && (can & ~(1u << all)) != 0) can &= ~(1u << all); if (v.Line != null) return 30 - System.Numerics.BitOperations.LeadingZeroCount(can);
        int best = 0, load = int.MaxValue, side = OldLanes ? 0 : NextSide(v, e); for (int b = 0; b <= e.Lanes(v.Way) /* the merge lane too */; b++) { if ((can >> b & 1) == 0) continue; int ln = b - 1, c = Queue(e.Id, v.Way, ln).Count * 3 + Math.Abs(ln - v.Lane) + ((v.P.Seed + b) % 3 == 0 ? 0 : 1) + (side > 0 ? (all - 1 - ln) * 5 : side < 0 ? Math.Max(0, ln) * 5 : 0); if (c < load) { load = c; best = ln; } } return best;
    }
    /// <summary>Metres of standing cars at the end of a lane.</summary>
    float StoppedLength(RoadEdge e, int way, int lane) { float l = 0; foreach (var o in Queue(e.Id, way, lane)) if (o.V < 2) l += o.Len + Gap; return l; }
    /// <summary>How far before a junction a driver begins to work on getting into the right lane: further when they are fast, when there are more lanes to cross, and when cars stand in it.</summary>
    float LaneRoom(Car v, RoadEdge e) => Math.Clamp(50 + v.V * 5 * Math.Abs(v.Want - v.Lane) + StoppedLength(e, v.Way, v.Want), 90, 300);
    /// <summary>On which side of the next road this driver has to be soon after getting there: 1 the outer, -1 the inner, 0 when there is time enough to change lanes on that road.</summary>
    int NextSide(Car v, RoadEdge e)
    {
        float far = 0; for (int k = v.I + 1; k < v.T.Edges.Length && far < 300; k++)
        {
            if (k == v.T.Edges.Length - 1)
            {
                // The street where it stops: straight on into the lane it turns in from.
                if (OldSides || !_c.Net.Edges.TryGetValue(v.T.Edges[k], out var z) || CarLanes(z, v.T.Dirs[k]) < 2 || Berth(v, z, v.T.Dirs[k]) is not (>= 0 and var stop)) return 0; if (far + v.End > 80 + z.T.SpeedKmh / 3.6f * 5 * (CarLanes(z, v.T.Dirs[k]) - 1)) return 0;
                // Not into a much longer line for it: there is still a street to get over on.
                int open = CarLanes(e, v.Way), mine = Queue(e.Id, v.Way, stop > 0 ? open - 1 : 0).Count; for (int i = 0; i < open; i++) if (Queue(e.Id, v.Way, i).Count + 2 < mine) return 0; return stop > 0 ? 1 : -1;
            }
            if (!_c.Net.Edges.TryGetValue(v.T.Edges[k], out var a) || !_c.Net.Edges.TryGetValue(v.T.Edges[k + 1], out var b) || a.T.Fast || Junctions.Ring(a)) return 0; int w = v.T.Dirs[k], w2 = v.T.Dirs[k + 1], lanes = CarLanes(a, w); if (lanes < 2) return 0; /* a single lane: whichever one we come from, it is the same there */ far += a.Length;
            Place(a, w, a.Length - CutOut(a, w), 0, out var p); Place(b, w2, CutIn(b, w2), 0, out var q); float t = a == b ? -MathF.PI : MathF.Atan2(p.X * q.Z - p.Z * q.X, p.X * q.X + p.Z * q.Z);
            int side = a != b && JustBends(v, a, b, w == 0 ? a.B : a.A) ? 0 : t > 0.6f ? 1 : t < -0.6f ? -1 : 0; if (side == 0 && b.T.Kind == RoadKind.Ramp && (w == 0 ? a.B : a.A) is { Legs.Length: > 2 } at) side = RampRight(at, b, a) ? 1 : -1; if (side == 0) continue;
            return far < 60 + a.T.SpeedKmh / 3.6f * 5 * Math.Max(1, lanes - 1) + StoppedLength(a, w, side > 0 ? lanes - 1 : 0) ? side : 0;
        }
        return 0;
    }
    /// <summary>Whether the lane this car is in does not lead where it goes next.</summary>
    bool WrongLane(Car v, RoadEdge e, RoadNode n)
    {
        if (v.I + 1 >= v.T.Edges.Length || !_c.Net.Edges.TryGetValue(v.T.Edges[v.I + 1], out var f)) return false; int leg = LegOf(n, e, v.Way == 1); if (leg < 0) return false; if (n.Linked(leg)) return (LaneRules.LanesTo(n, leg, LegOf(n, f, v.T.Dirs[v.I + 1] == 0)) >> (v.Lane + 1) & 1) == 0;
        if (v.Turn > 0.6f) return v.Lane < (RightOpen(e, v.Way) ? e.T.Lanes(v.Way) : CarLanes(e, v.Way)) - 1; if (v.Turn < -0.6f) return v.Lane != (Lanes.Pocket(e, v.Way) ? -1 : 0); return f.T.Kind == RoadKind.Ramp && v.Lane != v.Want;
    }
    /// <summary>In the wrong lane, close enough to the junction that it matters: falls in behind whoever is ahead in the lane it needs. Nothing to do when nobody is there, or after a few seconds of waiting.</summary>
    (float room, float speed)? DropIn(Car v, RoadEdge e, float d, ref float v0)
    {
        int to = v.Lane + Math.Sign(v.Want - v.Lane); if (v.Between || v.Wait > 6 || TooLate(v, d) || On(e.Id).Coarse || to == -1 && d > Lanes.PocketLength + Lanes.Taper + 10 || d > LaneRoom(v, e)) return null;
        Car c = null; foreach (var o in Queue(e.Id, v.Way, to)) if (o.Nose > v.S) { c = o; break; } if (c == null) return null;
        // Behind somebody who stands it takes ten metres to move over without standing across both lanes (see Shift).
        float g = c.Tail - v.Nose - (c.V < 2 ? 10 : 0); if (g > 0.5f) return g < 12 + v.V * v.V / 5 && (v.V <= c.V || (v.V * v.V - c.V * c.V) / (2 * Math.Max(g - 1, 0.5f)) < 3 /* never a reason to brake hard */) ? (Math.Max(0.1f, g - Gap + 0.6f), c.V) : null;
        // Side by side: fall back a little. When the two want to change places only the one behind does, or both would slow down next to each other all the way to the junction.
        bool first = (v.S > c.S || v.S == c.S && v.P.Seed > c.P.Seed) && Math.Sign(c.Want - to) == Math.Sign(v.Lane - to) && WrongLane(c, e, v.Way == 0 ? e.B : e.A); if (c.V >= 2 && !first) v0 = Math.Min(v0, Math.Max(Math.Max(3, c.V - 2), v.V * 0.9f)); return null;
    }
    /// <summary>Whether this many metres before the line are too few to begin a lane change on a street, the way Shift sees it: nobody slows down or leaves a gap for one that can't happen any more.</summary>
    static bool TooLate(Car v, float room) => room < (v.V < 2 ? 9 : 3 + v.V * 1.2f);
    /// <summary>Somebody just ahead in the lane beside us has to get into ours before the junction, and we are the first behind them: leaves them the gap, as long as nobody has to brake hard for it.</summary>
    (float room, float speed)? LetIn(Car v, RoadEdge e, Car lead)
    {
        int lanes = e.T.Lanes(v.Way); if (lanes < 2 && !Lanes.Pocket(e, v.Way) || On(e.Id).Coarse) return null; var n = v.Way == 0 ? e.B : e.A; if (n.Legs.Length < 3 || Junctions.Ring(e)) return null;
        for (int o = -1; o <= 1; o += 2)
        {
            int ln = v.Lane + o; if (ln < -1 || ln >= lanes) continue; foreach (var c in Queue(e.Id, v.Way, ln))
            {
                float g = c.Tail - v.Nose; if (g < 0.5f) continue; if (g > 25 || lead != null && c.S > lead.S) break; if (Math.Sign(c.Want - c.Lane) != -o || c.Between || !(e.Flex && Pinched(c, e)) && (c.Line != null || c.Wait > 20 || e.Length - CutOut(e, v.Way) - c.Nose is var room && (TooLate(c, room) || room > LaneRoom(c, e)))) continue;
                if (v.V > c.V && (v.V * v.V - c.V * c.V) / (2 * Math.Max(g - 1, 0.5f)) > 2.5f || !(e.Flex && Pinched(c, e)) && !WrongLane(c, e, n)) continue; return (Math.Max(0.6f, g - Gap + 0.6f), c.V);
            }
        }
        return null;
    }
    /// <summary>On the road where it will stop, with the kerb on its right to turn to: then the outer lane is the one to be in.</summary>
    bool Arrives(Car v, RoadEdge e) => v.I == v.T.Edges.Length - 1 && v.Line == null && v.Fire == null && v.End > 0 && !e.T.OneWay && (e.T.Divided || _c.Buildings.TryGetValue(v.T.To, out var b) && b.Edge == e && b.EdgeSide > 0 == (v.Way == 0));
    /// <summary>For tests: into and out of a lot across a wide street from whatever lane, as up to 7.1.</summary>
    public static bool OldSides; /// <summary>For tests: how many drove on because they did not get into the lane they turn in from, and how many of those there was no way back for.</summary>
    public int DroveOn, NoWayBack, WentRight; /// <summary>For tests: out of lots to the left as up to 7.1, whenever nobody is moving there.</summary>
    public static bool OldExit;
    /// <summary>
    /// The lane to be in on the street where this car stops, or -1 when it does not matter. A place on its own side is reached from the outer lane, one across the oncoming lanes from the inner one: nobody turns in
    /// front of the lane beside them. Where the lot over there is full it will be the kerb on this side.
    /// </summary>
    int Berth(Car v, RoadEdge e)
    {
        if (OldSides) return Arrives(v, e) ? Math.Max(0, CarLanes(e, v.Way) - 1) : -1; return v.I == v.T.Edges.Length - 1 ? Berth(v, e, v.Way) : -1;
    }
    /// <summary>The same for the last street of its way, also before it gets there.</summary>
    int Berth(Car v, RoadEdge e, int way)
    {
        if (v.Line != null || v.Fire != null || v.End <= 0 || e.T.OneWay) return -1; int outer = Math.Max(0, CarLanes(e, way) - 1); if (e.T.Divided) return outer;
        if (!_c.Buildings.TryGetValue(v.T.To, out var b) || b.Edge != e) return -1; if (b.EdgeSide > 0 == (way == 0)) return outer; if (v.Spot != null) return v.Spot.Id is >= 0 and < LotBay ? outer : 0; if (v.Len > 6.5f) return 0;
        if (_lotBays.TryGetValue(b.Id, out var own)) foreach (var x in own) if (!x.Taken) return 0; if (Offers(e, way) && _kerb.TryGetValue(e.Id, out var kerb)) foreach (var x in kerb) if (!x.Taken && x.Way == way) return outer; return 0;
    }
    /// <summary>Not in the lane it has to turn in from, and no room to get over: on along the street, and back on the side where the building is.</summary>
    bool DriveOn(Car v, RoadEdge e) { if (v.Gave > (OldExit ? 2 : 5) || !Around(v, e, v.T, true) && !Around(v, e, v.T)) return false; v.Gave++; DroveOn++; return true; }
    /// <summary>The road that simply goes on behind a joint, or nothing where there is a junction.</summary>
    static RoadEdge Beside(RoadNode n, RoadEdge e) => n.Shape == JunctionShape.Through && n.Edges.Count == 2 ? n.Edges[0] == e ? n.Edges[1] : n.Edges[0] : null;
    /// <summary>Moves over one lane when there is room beside us. Nobody squeezes in.</summary>
    void Shift(Car v, RoadEdge e, int want)
    {
        float left = e.Length - CutOut(e, v.Way) - v.S; int to = v.Lane + Math.Sign(want - v.Lane); if (to == -1 && left > Lanes.PocketLength + Lanes.Taper - v.Len * 0.5f) return; if (to == -1 && v.Lane == 0 && left < 4) return; if (to >= e.T.Lanes(v.Way) && (!e.Merge(v.Way) || e.MergeOpen(v.Way, v.S - v.Len * 0.5f) < 0.9f) || e.Flex && to > v.Lane && to >= LanesNow(e, v.Way) && !MayRight(v, e)) return; /* not open yet */ if (v.Between) return; // one lane at a time
        // Nobody moves in front of somebody who would have to brake hard for it, or behind somebody they would have to brake hard for themselves. The closer they are to where they have to be over there, the less picky.
        // And nobody cuts across in the last metres before a junction: what a car can't finish before the line it does not begin.
        bool street = !OldLanes && !e.T.Fast && v.Line == null && v.I + 1 < v.T.Edges.Length && (v.Way == 0 ? e.B : e.A).Legs.Length > 2; if (street && left - v.Len * 0.5f < 3 + v.V * 1.2f) return; float reach = street ? LaneRoom(v, e) : 120, due = !OldSides && !e.T.Fast && v.End > 0 && v.I == v.T.Edges.Length - 1 ? Math.Min(left, v.End - v.S) : left; /* where it stops is as good as a junction */
        float hurry = v.Lane >= e.T.Lanes(v.Way) || due < reach ? Math.Clamp(1 - due / reach, v.Lane >= e.T.Lanes(v.Way) ? 0.5f : 0, 1) : 0; if (e.Flex && Pinched(v, e)) hurry = Math.Clamp(1 - (OutEnd(e, v.Way) - v.S) / 40, 0.5f, 1); float soft = Mathf.Lerp(1.2f, 3f, hurry); float Fall(float a, float b) { float x = Math.Max(0, a - b); return x * x / (2 * soft); }
        var l = On(e.Id).At(v.Way, to); int i = 0; while (i < l.Count && l[i].S < v.S) i++; if (i < l.Count && l[i].Tail - v.Nose < Gap + v.V * 0.35f + Fall(v.V, l[i].V)) return; if (i > 0 && v.Tail - l[i - 1].Nose < Gap + l[i - 1].V * (hurry > 0.7f ? 0.4f : 0.6f) + Fall(l[i - 1].V, v.V)) return; if (v.V < 2 && left - v.Len * 0.5f < 9 || i < l.Count && l[i].V < 2 && l[i].Tail - v.Nose < 9) return; /* who stands across two lanes blocks both */
        if (i == 0 && _inside.TryGetValue((v.Way == 0 ? e.A : e.B).Id, out var mid)) foreach (var o in mid) if (o.To >= 0 && o.NextLane == to && o.To < o.Node.Legs.Length && o.Node.Legs[o.To].E == e && v.Tail - (CutIn(e, v.Way) + o.U - o.L + o.Len * 0.5f) < Gap + o.V * 0.6f + Fall(o.V, v.V)) return;
        if (i == l.Count && left < 40) { var end = v.Way == 0 ? e.B : e.A; if (_inside.TryGetValue(end.Id, out var gone) && gone.Count > 0) { int leg = LegOf(end, e, v.Way == 1); foreach (var o in gone) if (o.From == leg && o.Lane == to && left + o.U - o.Len * 0.5f - v.Len * 0.5f < Gap + v.V * 0.35f + Fall(v.V, o.V)) return; } } /* just gone in from that lane */
        // The same over a joint in the road: whoever comes up behind it, or has just passed it, is as close as anybody on this piece.
        if (i == 0 && Beside(v.Way == 0 ? e.A : e.B, e) is { } back) { int wb = back.B == (v.Way == 0 ? e.A : e.B) ? 0 : 1; var q = Queue(back.Id, wb, to); if (q.Count > 0 && v.Tail - CutIn(e, v.Way) + back.Length - CutOut(back, wb) - q[^1].Nose < Gap + q[^1].V * (hurry > 0.7f ? 0.4f : 0.6f) + Fall(q[^1].V, v.V)) return; }
        if (i == l.Count && Beside(v.Way == 0 ? e.B : e.A, e) is { } on) { int wo = on.A == (v.Way == 0 ? e.B : e.A) ? 0 : 1; var q = Queue(on.Id, wo, to); if (q.Count > 0 && left - v.Len * 0.5f + q[0].Tail - CutIn(on, wo) < Gap + v.V * 0.35f + Fall(v.V, q[0].V)) return; }
        var own = On(e.Id).At(v.Way, v.Lane); own.Remove(v); if (i > 0 && l[i - 1].YieldTo == v) { l[i - 1].YieldTo = null; l[i - 1].Yielded = l[i - 1].Edge * 2 + l[i - 1].Way; } l.Insert(i, v); v.Lane = to; v.Lights |= want > v.Lane ? CarLights.Right : CarLights.Left;
    }

    // ------------------------------------------------------------ junctions

    /// <summary>Somebody on this road is crawling or standing.</summary>
    bool Slow(RoadEdge e, int way) { for (int ln = 0; ln < e.Lanes(way); ln++) foreach (var c in Queue(e.Id, way, ln)) if (c.V < 2.5f) return true; return false; }
    /// <summary>Metres that are empty right now at the start of a lane.</summary>
    float EmptyIn(RoadEdge f, int way, int lane) { if (Shut(f, way)) return 0; var l = Queue(f.Id, way, lane); return (l.Count > 0 ? l[0].Tail : f.Length) - CutIn(f, way); }
    /// <summary>Metres that will be left in a lane once everybody moving in it has closed up behind whoever stands still. A car that is driving away is no reason to wait: we follow it out.</summary>
    float RoomIn(RoadEdge f, int way, int lane, RoadNode n, Car me, int on = 0)
    {
        if (Shut(f, way)) return 0; bool stands = false; var l = Queue(f.Id, way, lane); float free = f.Length - CutOut(f, way) - CutIn(f, way); foreach (var c in l) { if (c.V < 1) { stands = true; free = c.Tail - CutIn(f, way) - (f.Length - CutOut(f, way) - CutIn(f, way) - free); break; } if (!Junctions.Ring(f) || c.V < 2.5f) free -= c.Len + Gap + 1; } foreach (var o in InNode(n.Id)) if (o != me && o.To >= 0 && n.Legs[o.To].E == f && o.NextLane == lane && (!Junctions.Ring(f) || o.V < 2.5f)) free -= o.Len + Gap + 1;
        // Where a ramp leaves, the highway itself just runs on: its last metres before the exit count too.
        if (!stands && f.T.Fast && f.T.Kind != RoadKind.Ramp && (way == 0 ? f.B : f.A).Shape == JunctionShape.Merge) free += CutOut(f, way); if (on == 0) free = Math.Min(free, Kept(f, way, lane, me) - CutIn(f, way)); if (f.Flex && lane == f.T.Lanes(way) - 1 && OutOpen(f, way)) free = Math.Min(free, RushLane.OutRoom(f, way)); if (on == 0 && _gates.Count > 0 && !OldTracks) free = UpToTracks(f, way, lane, n, me, free, stands);
        // A ramp is made of several bends. Where the first of them ends soon after it has left the highway, what counts is the room on the next ones.
        if (!stands && on < 4 && free < (f.T.Fast ? 40 : 24) && !Junctions.Ring(f) && (way == 0 ? f.B : f.A) is { Edges.Count: 2, Outside: false } m && m.Control == NodeControl.None && (m.Edges[0] == f ? m.Edges[1] : m.Edges[0]) is var x && x != f && x.T == f.T && (x.A == m || !x.T.OneWay)) free += RoomIn(x, x.A == m ? 0 : 1, Math.Min(lane, x.T.Lanes(x.A == m ? 0 : 1) - 1), m, me, on + 1);
        return free;
    }
    /// <summary>
    /// Metres left on an exit ramp once everybody driving on it has closed up behind whoever stands, along all its bends and the joints between them, down to the street at its end. RoomIn leaves the joints
    /// out, and on a ramp of short bends they are a big part of it. The way out of the freeway itself doesn't count here: see ExitRoom.
    /// </summary>
    float RampRoom(Car me, RoadEdge f, int way, int lane, RoadNode n)
    {
        float at = 0, taken = 0; static float Place_(Car c) => c.Len + Gap + 1; foreach (var o in InNode(n.Id)) if (o != me && o.To >= 0 && n.Legs[o.To].E == f && o.NextLane == lane) taken += Place_(o);
        for (int k = 0; ; k++)
        {
            if (Shut(f, way)) return at - taken; float from = CutIn(f, way), end = f.Length - CutOut(f, way); foreach (var c in Queue(f.Id, way, lane)) { if (c.V < 1) return at + c.Tail - from - taken; taken += Place_(c); }
            at += Math.Max(0, end - from); var m = way == 0 ? f.B : f.A; if (k >= 12 || at - taken > 60 || m.Outside || m.Control != NodeControl.None || m.Edges.Count != 2) return at - taken;
            var x = m.Edges[0] == f ? m.Edges[1] : m.Edges[0]; if (x == f || !x.T.IsRamp || x.T.OneWay && x.A != m) return at - taken; int w = x.A == m ? 0 : 1, ln = Math.Min(lane, x.T.Lanes(w) - 1), to = LegOf(m, x, w == 0); float stands = 1e9f;
            foreach (var o in InNode(m.Id)) if (o != me && o.To == to && o.NextLane == ln && o.V < 1) stands = Math.Min(stands, o.U - o.Len * 0.5f); foreach (var o in InNode(m.Id)) if (o != me && o.To == to && o.NextLane == ln && o.V >= 1 && o.U < stands) taken += Place_(o);
            if (stands < 1e8f) return at + stands - taken; float s = CutIn(x, w); at += Place(f, way, end, Side(f, way, lane, end), out _).DistanceTo(Place(x, w, s, Side(x, w, ln, s), out _)); f = x; way = w; lane = ln;
        }
    }
    /// <summary>For tests: the way from the exit lane to the ramp stays empty while a queue stands on the ramp, as up to 4.5.</summary>
    public static bool OldExitWay; readonly Dictionary<(int node, int leg, int lane, int to, int into, bool big), int> _shared = new(); int _sharedFor = -1; /* LastShared for every way through a split that somebody waited at */
    /// <summary>
    /// Whether a freeway or a ramp parts here, and nobody else drives into the branch this car takes: an exit, two highways that part, a ramp with two ends. Not where a light decides. A queue on that branch
    /// may then go on through the split, as far as it is in nobody's way (LastShared).
    /// </summary>
    static bool OwnExit(Car v, RoadEdge e, RoadNode n, RoadEdge f)
    {
        if (OldExitWay || OldLanes || n.Shape != JunctionShape.Merge || n.Control is not (NodeControl.None or NodeControl.RightOnly) || n.Zebra || n.Legs.Length < 3 || !e.T.Fast || !f.T.Fast || e == f) return false;
        int leg = LegOf(n, e, v.Way == 1), to = LegOf(n, f, f.A == n); if (leg < 0 || to < 0 || n.Legs[leg].Stop) return false; bool parts = false;
        for (int i = 0; i < n.Legs.Length; i++) { var l = n.Legs[i]; if (l.E == e || i == to) continue; if (l.CanArrive && n.May(i, to)) return false; /* others come in there: they need the room */ parts |= l.CanLeave && l.E.T.Fast && n.May(leg, i); } return parts;
    }
    /// <summary>
    /// Room for one more car behind the queue on an exit. A long exit parts from the highway over fifty metres or more, and all of that belongs to the junction: with the queue back at the start of the ramp
    /// the next car waited at the end of its lane, with the whole split empty before it. Who comes out of a lane of their own may wait there too, behind the last car as it stands now (those ahead only ever
    /// make more room), but only on the part where nobody drives who stays on the highway. At any other exit the ramp alone counts.
    /// </summary>
    float ExitRoom(Car v, RoadEdge e, RoadNode n, RoadEdge f, int w2, int lane, int leg, int outLeg)
    {
        float ramp = f.T.IsRamp ? RampRoom(v, f, w2, lane, n) : RoomIn(f, w2, lane, n, v); if (ramp >= v.Len + Gap + 0.4f || !OwnExit(v, e, n, f)) return ramp;
        WayOver(v, e, f, w2, lane, out var a, out _, out var b, out var c, out var d, out _); Span<Vector2> way = stackalloc Vector2[13]; float len = 0; for (int i = 0; i < way.Length; i++) { way[i] = Flat(Bez(a, b, c, d, i / 12f)); if (i > 0) len += way[i].DistanceTo(way[i - 1]); }
        bool big = VehicleRenderer.Info(v.Kind).Width > 2.2f; if (_sharedFor != _c.RoadsVersion || _shared.Count > 4000) { _sharedFor = _c.RoadsVersion; _shared.Clear(); } var key = (n.Id, leg, v.Lane, outLeg, lane, big); if (!_shared.TryGetValue(key, out int shared)) _shared[key] = shared = LastShared(n, leg, outLeg, way, ((big ? 2.55f : 2.1f) + 2.55f) * 0.5f + 0.35f); if (shared >= way.Length - 1) return ramp;
        float back = -1; foreach (var o in InNode(n.Id)) if (o != v && o.To == outLeg && o.NextLane == lane) back = Math.Max(back, o.L - o.U + o.Len * 0.5f);
        float room = back >= 0 ? len - back : len + (Queue(f.Id, w2, lane).Count > 0 ? EmptyIn(f, w2, lane) : Math.Max(0, ramp));
        // Where the whole way is clear the rear half may stay behind the line: that is still its own lane. One metre less, so that it really gets past the line.
        return Math.Max(ramp, shared < 0 ? room + v.Len * 0.5f - 1 : room - len * (shared + 1) / 12f);
    }
    /// <summary>The last point of a way out of the highway that is too close to a way others take through this junction, -1 when there is none.</summary>
    static int LastShared(RoadNode n, int leg, int outLeg, ReadOnlySpan<Vector2> way, float near)
    {
        Span<Vector2> other = stackalloc Vector2[13]; int last = -1; near *= near; for (int i = 0; i < n.Legs.Length; i++) for (int j = 0; j < n.Legs.Length; j++)
        {
            var from = n.Legs[i]; var to = n.Legs[j]; if (j == outLeg || from.E == to.E || !from.CanArrive || !to.CanLeave || !n.May(i, j)) continue; var x = from.E; var y = to.E; int wx = from.Way, wy = 1 - to.Way; foreach (var link in LaneRules.Of(n, i)) /* only the lanes that really lead there */
            {
                if (link.To != y.Id) continue; int ln = link.Lane, into = link.Into; float end = x.Length - CutOut(x, wx), s = CutIn(y, wy); var a = Place(x, wx, end, Side(x, wx, ln, end), out var da); var d = Place(y, wy, s, Side(y, wy, into, s), out var dd); Curve(a, da, d, dd, out var b, out var c); for (int k = 0; k < other.Length; k++) other[k] = Flat(Bez(a, b, c, d, k / 12f));
                for (int q = way.Length - 1; q > last; q--) for (int k = 1; k < other.Length; k++) { var g = other[k] - other[k - 1]; float t = Math.Clamp((way[q] - other[k - 1]).Dot(g) / Math.Max(g.LengthSquared(), 1e-4f), 0, 1); if (way[q].DistanceSquaredTo(other[k - 1] + g * t) < near) { last = q; break; } }
            }
        }
        return last;
    }
    /// <summary>
    /// Whether everybody on an exit ramp drives, over all the bends it is made of, and everybody on the way into it. RoomIn keeps a place for each of them as if they were about to stop, so on a short
    /// ramp the next car waited until those before it had left. When somebody crawls or stands, the queue counts again, and nobody is left standing on the freeway behind a full ramp.
    /// </summary>
    bool Rolling(RoadEdge f, int way, int lane, RoadNode n, Car me)
    {
        const float Slowly = 3; foreach (var o in InNode(n.Id)) if (o != me && o.To >= 0 && n.Legs[o.To].E == f && o.NextLane == lane && o.V < Slowly) return false;
        for (int k = 0; k < 6; k++)
        {
            foreach (var c in Queue(f.Id, way, lane)) if (c.V < Slowly) return false; var m = way == 0 ? f.B : f.A; if (m.Edges.Count != 2) break; var x = m.Edges[0] == f ? m.Edges[1] : m.Edges[0];
            if (x == f || !x.T.IsRamp || x.T.OneWay && x.A != m) break; f = x; way = x.A == m ? 0 : 1; lane = Math.Min(lane, x.T.Lanes(way) - 1);
        }
        return true;
    }
    /// <summary>
    /// The last car on the bends of a ramp behind f, when f itself is empty: how far its tail is from our nose, and how fast it goes. far is the way from our nose to where f begins. Only somebody close enough
    /// to matter counts: whoever rolls along as fast as we do is left alone until we are near, whoever stands is seen in time to brake gently.
    /// </summary>
    bool PastJoint(Car v, RoadEdge f, int way, int lane, int next, float far, out float room, out float speed)
    {
        room = 1e9f; speed = 0; if (OldLanes || !f.T.IsRamp) return false; float near = 8 + v.V, reach = near + v.V * v.V / 5;
        for (int k = next + 1; k < v.T.Edges.Length; k++)
        {
            float end = f.Length - CutOut(f, way); far += end - CutIn(f, way); if (far > reach) return false; var m = way == 0 ? f.B : f.A; if (m.Edges.Count != 2 || !_c.Net.Edges.TryGetValue(v.T.Edges[k], out var x) || !x.T.IsRamp) return false;
            int w = v.T.Dirs[k], ln = Math.Min(lane, x.T.Lanes(w) - 1), to = LegOf(m, x, w == 0); foreach (var o in InNode(m.Id)) if (o != v && o.To == to && o.NextLane == ln && far + o.U - o.Len * 0.5f < room) { room = far + o.U - o.Len * 0.5f; speed = o.V; }
            float s = CutIn(x, w); far += Place(f, way, end, Side(f, way, lane, end), out _).DistanceTo(Place(x, w, s, Side(x, w, ln, s), out _)); var q = Queue(x.Id, w, ln); if (q.Count > 0 && far + q[0].Tail - s < room) { room = far + q[0].Tail - s; speed = q[0].V; }
            if (room < 1e8f) return room < near + Math.Max(0, v.V * v.V - speed * speed) / 5; f = x; way = w; lane = ln;
        }
        return false;
    }
    /// <summary>Where the nose of this car will be once everybody ahead in its lane has closed up behind whoever stands. Far away when nobody stands.</summary>
    float ComesToStand(Car v, RoadEdge e) { float between = 0; foreach (var o in Queue(e.Id, v.Way, v.Lane)) { if (o.S <= v.S || o == v) continue; if (o.V < 0.8f) return o.Tail - Gap - between; between += o.Len + Gap; } return 1e9f; }
    int LaneInto(RoadEdge f, int way, Car v)
    {
        int n = LanesNow(f, way), open = v.Kind == VehicleKind.Bus || v.Urgent ? n : CarLanes(f, way); if (f.T.Fast && _c.Net.ByHand && v.Line is not { Kind: TransitKind.Streetcar } && Joined(f, way, v, v.Lane, f.Lanes(way)) is >= 0 and var led) return led; /* what the player says goes on freeways too */ if (f.T.TakesMergeLane && _c.Net.Edges.GetValueOrDefault(v.Edge) is { } on)
        {
            // From a ramp into the merge lane, or the lane beside it; never straight across to the far side of the highway. Along the highway everybody stays where they are.
            if (on.T.Kind == RoadKind.Ramp) { var at0 = v.Way == 0 ? on.B : on.A; if (at0.Legs.Length == 2) return v.P.Seed % n; /* the ramp opens into several lanes */ return !OnRight(at0, on) || MergeLane.Fork(at0, on) < 0 ? 0 : f.Merge(way) ? n : n - 1; } if (v.Lane >= n && f.Merge(way) && on.Merge(v.Way)) return n; if (on.T.TakesMergeLane && MathF.Abs(v.Turn) < 0.6f) return Math.Clamp(v.Lane, 0, n - 1);
        }
        if (v.Lane >= n && f.Id != v.Edge && v.Line is not { Kind: TransitKind.Streetcar } && MathF.Abs(v.Turn) < 0.6f && OutOpen(f, way)) return f.T.Lanes(way) - 1; /* straight on, and out of that lane behind the junction */ if (v.Line is { Kind: TransitKind.Streetcar } || n <= 1) return 0; if (_c.Net.ByHand && Joined(f, way, v, v.Lane, open) is >= 0 and var to) return f.Flex ? Math.Min(to, n - 1) : to; /* a lane joined by hand to one where cars are parked now: the one beside it */ if (_c.Net.Edges.TryGetValue(v.Edge, out var was) && JustBends(v, was, f, v.Way == 0 ? was.B : was.A)) return Math.Clamp(v.Lane, 0, open - 1); if (v.Turn > 0.6f || f.Id == v.Edge) return open - 1; if (v.Turn < -0.6f) return 0;
        // Off a ramp that flows into a street: into the lane it lies beside, never across all of them to the median.
        if (!f.T.Fast && _c.Net.Edges.GetValueOrDefault(v.Edge) is { } off && off.T.Kind == RoadKind.Ramp && (v.Way == 0 ? off.B : off.A) is { Legs.Length: > 2 } at) return RampRight(at, off, f) ? open - 1 : 0; return Math.Clamp(v.Lane, 0, open - 1);
    }
    /// <summary>On which side of a street a ramp lies that parts from it or joins it at a narrow angle. Beside a two-way street that is always the right.</summary>
    static bool RampRight(RoadNode n, RoadEdge ramp, RoadEdge street) { if (!street.T.OneWay) return true; float s = Math.Min(30, ramp.Length * 0.5f); return street.C.Lateral(ramp.C.At(ramp.B == n ? ramp.Length - s : s), out _) > 0; }

    /// <summary>The lane that the player joined this one to, on the road ahead. With several to choose from the one with room; -1 when there is none, or nothing was set.</summary>
    int Joined(RoadEdge f, int way, Car v, int lane, int open)
    {
        if (!_c.Net.Edges.TryGetValue(v.Edge, out var e)) return -1; var n = v.Way == 0 ? e.B : e.A; if (n.Exits.Length == 0 || !n.Linked(LegOf(n, e, v.Way == 1))) return -1; int best = -1; float most = -1e9f;
        foreach (var k in n.Links) { if (k.From != e.Id || k.To != f.Id || k.Lane != lane || k.Into >= f.Lanes(way)) continue; float free = Math.Min(30, EmptyIn(f, way, k.Into)) - (k.Into >= open ? 200 : 0) + ((v.P.Seed + k.Into) % 3) * 2; if (free > most) { most = free; best = k.Into; } } return best;
    }

    /// <summary>A streetcar, a bus or a truck that waits just before or just behind the junction, with its nose or its tail still inside it and across our way.</summary>
    public static int LookAcross = 1; /* 0 nobody looks, 1 at streetcars, 2 at everything long */ Car StandsAcross(Car v, RoadEdge e, RoadNode n, RoadEdge f, int w2, int lane)
    {
        Span<Vector3> way = stackalloc Vector3[15]; bool drawn = false; foreach (var leg in n.Legs)
        {
            if (leg.E == e || !_on.TryGetValue(leg.E.Id, out var r)) continue; int into = leg.E.A == n ? 0 : 1; for (int w = 0; w < 2; w++) for (int ln = -1; ln <= 6; ln++)
            {
                if (r.Lane[w * 8 + ln + 1] is not { Count: > 0 } q || leg.E == f && w == w2 && ln == lane) continue; var o = w == into ? q[0] : q[^1]; if (o == v || (o.Len < 9 || LookAcross < 2 && o.Line is not { Kind: TransitKind.Streetcar }) && !Tiny(leg.E, o.Len) || o.V > 2.5f || (w == into ? o.Tail > CutIn(leg.E, w) - 1 : o.Nose < leg.E.Length - CutOut(leg.E, w) + 1.5f)) continue;
                if (!drawn) { drawn = true; WayOver(v, e, f, w2, lane, out var a, out _, out var b, out var c, out var d, out _); for (int i = 0; i < 15; i++) way[i] = Bez(a, b, c, d, i / 14f); }
                float near = (VehicleRenderer.Info(v.Kind).Width + 2.4f) * 0.5f + 0.3f; bool Hit(Vector2 p, Vector2 dir, float half, Span<Vector3> l) { foreach (var x in l) { var g = Flat(x) - p; float t = Math.Clamp(g.Dot(dir), -half, half); if ((g - dir * t).LengthSquared() < near * near) return true; } return false; }
                if (o.Line is { Kind: TransitKind.Streetcar }) { Sections(o); foreach (var (p, dir) in _parts) if (Hit(Flat(p), Flat(dir).Normalized(), o.Len / 6, way)) return o; } else if (Hit(Flat(o.Pos), Flat(o.Dir).Normalized(), o.Len * 0.5f, way)) return o;
            }
        }
        return null;
    }

    /// <summary>
    /// Something long whose nose is over the stop line while its middle still counts as on the road: it is on its way through, but nobody finds it in the junction yet. Nobody
    /// cuts in front of it, from the other side as little as from the lane beside it, unless it waits for us.
    /// </summary>
    Car GoingIn(Car v, RoadEdge e, RoadNode n, RoadEdge f, int w2, int lane)
    {
        foreach (var l in n.Legs)
        {
            if (!l.CanArrive || !_on.TryGetValue(l.E.Id, out var r)) continue; float line = l.E.Length - CutOut(l.E, l.Way); for (int ln = -1; ln <= 6; ln++)
            {
                if (r.Lane[l.Way * 8 + ln + 1] is not { Count: > 0 } q) continue; var o = q[^1]; if (o == v || o.Len < 9 || o.Nose < line + 0.5f || o.Why == 4 && o.By == v && o.V < 0.3f || l.E == e && l.Way == v.Way && (o.Lane == v.Lane || v.Lane == v.Want && o.Lane == o.Want)) continue;
                int k = o.I + 1 < o.T.Edges.Length ? o.I + 1 : o.Line != null ? 0 : -1; if (k < 0 || !_c.Net.Edges.TryGetValue(o.T.Edges[k], out var g) || g == l.E) continue; int w3 = o.T.Dirs[k]; WayOver(o, l.E, g, w3, LaneInto(g, w3, o), out var a, out _, out var b, out var c, out var d, out _);
                Vector3 p0 = v.A, p1 = v.B, p2 = v.C, p3 = v.D; float from = v.Crossing ? Math.Clamp(v.U / v.L, 0, 1) : 0; if (!v.Crossing) WayOver(v, e, f, w2, lane, out p0, out _, out p1, out p2, out p3, out _); float near = v.Len > 7 ? 3.6f : 3; for (int i = 0; i <= 16; i++) { var p = Bez(p0, p1, p2, p3, Mathf.Lerp(from, 1, i / 16f)); for (int j = 0; j <= 16; j++) if (p.DistanceSquaredTo(Bez(a, b, c, d, j / 16f)) < near * near) return o; }
            }
        }
        return null;
    }
    /// <summary>
    /// A streetcar is on its way into the same lane, or has been waiting at this junction for room there. It needs as much as five cars: if each of them took the few metres that
    /// come free, its turn would never come, or it would have to stop with its nose in the junction. So the others only go in where enough is left for it.
    /// </summary>
    bool KeptFor(Car v, RoadNode n, RoadEdge f, int w2, int lane, float room)
    {
        if (lane != 0) return false; foreach (var l in n.Legs)
        {
            if (!l.CanArrive || !l.E.Rails(l.Way) || Queue(l.E.Id, l.Way, 0) is not { Count: > 0 } q) continue; var o = q[^1]; if (o == v || o.Line is not { Kind: TransitKind.Streetcar } || o.Nose < l.E.Length - CutOut(l.E, l.Way) + 0.5f && (o.V > 0.3f || o.Wait < (o.Why == 2 ? 10 : 30))) continue; int k = (o.I + 1) % o.T.Edges.Length;
            if (o.T.Edges[k] == f.Id && o.T.Dirs[k] == w2 && room - v.Len - Gap - 1 < Math.Min(o.Len + Gap + 0.4f, f.Length - f.CutA - f.CutB - 0.05f)) return true;
        }
        return false;
    }

    /// <summary>For tests: cars wait before a joint of two streets as they did up to 4.4.</summary>
    public static bool OldJoints;
    /// <summary>A joint of two streets without a light, a sign or a crosswalk. Cars may stand in it like anywhere else in the street.</summary>
    static bool Plain(Car v, RoadNode n, RoadEdge e, RoadEdge f) => n.Legs.Length == 2 && !n.Zebra && n.Control == NodeControl.None && n.Shape is JunctionShape.Through or JunctionShape.Bend or JunctionShape.Taper && !e.T.Fast && !f.T.Fast && !e.T.IsPath && !f.T.IsPath && !Junctions.Ring(e) && !Junctions.Ring(f) && v.Line is not { Kind: TransitKind.Streetcar };
    /// <summary>What kept the last car asked by MayGo from going: 1 people, 2 no room behind the junction, 3 a red light or a stop sign, 4 somebody in the junction, 5 others go first, 6 this lane does not lead there.</summary>
    int _why;
    bool MayGo(Car v, RoadEdge e, RoadNode n, float line, float dt)
    {
        _why = 1; int leg = LegOf(n, e, v.Way == 1); if (leg < 0) return true; int next = v.I + 1 < v.T.Edges.Length ? v.I + 1 : 0; var f = _c.Net.Edges.GetValueOrDefault(v.T.Edges[next]); if (f == null) return true; int w2 = v.T.Dirs[next], outLeg = LegOf(n, f, w2 == 0);
        // Lanes joined by hand: nobody goes where theirs does not lead. GiveUp finds another way for them.
        bool hand = n.Linked(leg) && next > 0 && v.Line is not { Kind: TransitKind.Streetcar }; if (hand && !v.Urgent && v.Lost < 3 && (LaneRules.LanesTo(n, leg, outLeg) >> (v.Lane + 1) & 1) == 0) { _why = 6; return false; }
        if (!hand && next > 0 && WideTurnBack(v, e, f, w2, n)) { _why = 6; return false; }
        // Whoever has waited long for people behind the junction drives in and waits in front of them; but never through a red light or into somebody.
        bool feet = Walked(n, leg, Side(e, v.Way, v.Lane, v.S), v); if (feet || Walked(n, outLeg, -Side(f, w2, LaneInto(f, w2, v), CutIn(f, w2)), v)) { if (v.V < 0.3f && line < 3) ForPeople += dt; if (!v.Urgent && (feet ? n.Control == NodeControl.Signals || v.Wait < 40 : v.Wait < 16)) return false; } _why = 2;
        if (n.Shape == JunctionShape.Taper && (e.T.Merges || CarLanes(e, v.Way) > CarLanes(f, w2)) && !Zip(v, e, n, LaneInto(f, w2, v), outLeg)) return false;
        // Where a street gets wider or narrower or only bends, nobody crosses either: cars close up through the joint behind whoever is ahead. Waiting before it until there was room on the piece behind it left
        // twenty empty meters in every queue, and cars before a light never reached their lanes.
        if (!OldBends && MathF.Abs(v.Turn) > 0.5f && Plain(v, n, e, f) && TruckBeside(v, e, f, w2, n, leg)) { _why = 4; return false; }
        if (!OldJoints && Plain(v, n, e, f) && !Shut(f, w2)) return true;
        // From one bend of a ramp to the next there is only one way, and nobody crosses it: cars close up through the joint, behind whoever is in it or beyond it. Waiting before it until there was room on the
        // next bend alone left most of a short ramp empty, with the queue back on the freeway.
        if (!OldLanes && n.Shape is JunctionShape.Through or JunctionShape.Bend && n.Legs.Length == 2 && n.Control == NodeControl.None && e.T.IsRamp && f.T.IsRamp && !Shut(f, w2)) return true;
        // Nobody on the next piece: always go. A long truck may be longer than the piece; it stands across the joint then, which is in nobody's way.
        if ((n.Shape is JunctionShape.Through or JunctionShape.Bend or JunctionShape.Taper) && Queue(f.Id, w2, LaneInto(f, w2, v)).Count == 0 && !Shut(f, w2) && !IntoLane(n, v, outLeg, LaneInto(f, w2, v))) return true;
        if (n.Shape == JunctionShape.Through && e.T.Fast && !Shut(f, w2)) { int lt = LaneInto(f, w2, v); var ql = Queue(f.Id, w2, lt); if (ql.Count > 0 && ql[0].V > 6 && ql[0].Tail - CutIn(f, w2) > 0.3f && !IntoLane(n, v, outLeg, lt)) return true; } // a joint in the middle of a highway: whoever moves along ahead of us is followed, the joint itself holds nobody
        if (n.Shape is JunctionShape.Through or JunctionShape.Bend or JunctionShape.Taper) return RoomIn(f, w2, LaneInto(f, w2, v), n, v) > v.Len * 0.5f + 0.5f && EmptyIn(f, w2, LaneInto(f, w2, v)) > v.Len * 0.5f + 0.5f - Math.Max(0, line - 1);
        bool ring = Junctions.Ring(e), toRing = Junctions.Ring(f); int lane = LaneInto(f, w2, v);
        if (hand && !v.Urgent && line < v.V * v.V / 7 + 6 && LaneRules.Freeway(n) && !InTurn(v, e, n, f, w2, lane, leg, outLeg)) { _why = 4; return false; }
        // Off a freeway: nobody brakes for what the ramp looks like while there is still time to stop, and as long as everybody on it is rolling the last of them is simply followed.
        bool exit = !OldLanes && n.Shape == JunctionShape.Merge && n.Control != NodeControl.Signals /* never past a red light */ && e.T.TakesMergeLane && f.T.IsRamp && !Shut(f, w2); if (exit && (line > v.V * v.V / 7 + 6 || Rolling(f, w2, lane, n, v))) return true;
        float room = exit || e.T.Fast && f.T.Fast && n.Shape == JunctionShape.Merge ? ExitRoom(v, e, n, f, w2, lane, leg, outLeg) : RoomIn(f, w2, lane, n, v);
        // Never enter without room to leave. A roundabout keeps one more car's length free, so it can always turn.
        float need = v.Len + Gap + (toRing && !ring && Slow(f, w2) ? v.Len + 5 : 0.4f); if (!toRing && v.Line is { Kind: TransitKind.Streetcar }) need = Math.Min(need, f.Length - CutOut(f, w2) - CutIn(f, w2) - 0.05f); /* a streetcar longer than the block: an empty one has to do, or it would wait for ever */ else if (!exit && !toRing && !ring && Tiny(f, need)) { if (!Beyond(v, f, w2, next)) return false; need = Math.Min(need, f.Length - f.CutA - f.CutB - 0.05f); } if (room < need || room <= 0) { if (ring && !toRing && v.Wait > 14) RoundAgain(v, n); return false; } if (!toRing && !v.Urgent && KeptFor(v, n, f, w2, lane, room)) { _why = 5; return false; }
        if (_gates.Count > 0 && !v.Urgent && TracksInside(e, v.Way, e.Length - CutOut(e, v.Way))) return false;
        _why = 4; if (v.Urgent) return !InConflict(v, e, n, f, w2, lane, leg); _why = 3;
        bool signals = n.Control == NodeControl.Signals, left = v.Turn < -0.6f, onRed = false, arrow = false; bool coarse = _on.TryGetValue(e.Id, out var here) && here.Coarse;
        if (signals)
        {
            int st = SignalPhase.State(n, leg), ar = left ? SignalPhase.Arrow(n, leg) : 2, ra = v.Turn > 0.6f && v.Line is not { Kind: TransitKind.Streetcar } ? SignalPhase.Right(n, leg, outLeg) : 2; bool late = line > v.V * v.V / 6f && !(coarse && left && line < 2.4f && v.Wait > 22) /* near the camera whoever turns left waits in the middle and goes at the end of the green; from far away they go from the line, or in dense traffic it would never be their turn */; arrow = ar == 0 || ar == 1 && !late; bool go = arrow || ra == 0 || ra == 1 && !late /* a right arrow: nobody crosses that way, so no stop and no looking for a gap */ || st == 0 || st == 1 && !late || line <= -0.5f;
            if (!go)
            {
                // Right on red: a full stop first, then whenever nothing is coming.
                if (v.Turn < 0.6f || v.Line != null || v.Len > 9) return false; if (!v.Stopped) { if (line < 2.4f && v.V < 0.5f) { v.Hold += dt; if (v.Hold > 0.8f) { v.Stopped = true; v.Hold = 0; } } return false; } onRed = true;
            }
        }
        else if ((n.Control is NodeControl.Stop or NodeControl.RightOnly && n.Legs[leg].Stop || n.Control == NodeControl.AllStop) && !v.Stopped) { if (line < 2.4f && v.V < 0.5f) { v.Hold += dt; if (v.Hold > 0.5f) { v.Stopped = true; v.Hold = 0; } } return false; }
        if (n.Shape == JunctionShape.Merge && !signals && v.Turn is > -0.6f and < 0.6f && (f.T.TakesMergeLane || e.T.TakesMergeLane)) return Slips(v, e, n, f, w2, lane, leg, outLeg, line);
        // The same where a ramp flows into a street at a narrow angle: a gap in its own lane is enough, and it rolls into it. Only somebody who really cuts across stops it.
        if (!AllLanes && n.Shape == JunctionShape.Merge && !signals && (e.T.IsRamp || leg == n.MainA || leg == n.MainB) && !f.T.Fast && !f.T.OneWay && v.Turn is > -0.6f and < 0.6f && n.Control == NodeControl.RightOnly && !n.Legs[leg].Stop && v.Line is not { Kind: TransitKind.Streetcar }) { _why = 4; foreach (var o in InNode(n.Id)) if (o != v && o.From != leg && o.To != outLeg && Conflict(v, e, n, f, w2, lane, o)) { v.By = o; return false; } return !e.T.IsRamp /* who drives along the street follows whoever is already on the way in */ || Slips(v, e, n, f, w2, lane, leg, outLeg, line, true); }
        if (line > 16) return true; _why = 4; if (LookAcross > 0 && (line > -1 || v.Len < 9) /* a streetcar that is half inside gets out of the way */ && ((v.Wait < 25 ? StandsAcross(v, e, n, f, w2, lane) : null) ?? (v.Wait < (v.Line != null ? 25 : 90) ? GoingIn(v, e, n, f, w2, lane) : null)) is { } across) { v.By = across; return false; }
        if (!OldTrucks && !v.Urgent && MathF.Abs(v.Turn) > 0.5f && TruckTurns(v, e, f, w2, n, leg, outLeg)) return false; bool Beside_(Car o) => !OldTrucks && o.From == leg && o.To == outLeg && o.NextLane != lane && o.Lane < v.Lane == o.NextLane < lane; /* side by side around the same corner, each into a lane of their own */
        if (coarse) { foreach (var o in InNode(n.Id)) if (!Beside_(o) && (o.From != leg || hand && o.Lane != v.Lane && Conflict(v, e, n, f, w2, lane, o)) && !(o.From != leg && o.To != outLeg && (MathF.Abs(v.Turn) < 0.6f && MathF.Abs(o.Turn) < 0.6f && n.Legs[leg].Dir(0).Dot(n.Legs[o.From].Dir(0)) < -0.6f || v.Turn > 0.6f || o.Turn > 0.6f)) /* who turns right keeps to the corner: only those who leave by the same road meet them */ && !(o.From != leg && o.To == outLeg && v.Len <= 7 && o.Len <= 7 && (o.Turn > 0.6f && o.NextLane > lane || v.Turn > 0.6f && lane > o.NextLane)) /* each into a lane of their own */) return false; return true; } // from far away it is enough that nobody drives through anybody
        foreach (var o in InNode(n.Id)) if (!Beside_(o) && (o.From != leg || o.Lane != v.Lane && (hand || v.Lane != v.Want || o.Lane != o.Want) /* somebody beside us turns from the wrong lane */) && Conflict(v, e, n, f, w2, lane, o)) { v.By = o; return false; } if (left && Creeping(n, leg)) return false;
        _why = 5; if (signals && outLeg == leg && v.Wait <= 22 && Cornering(n, leg)) return false; bool gives = signals ? left && !arrow || onRed : n.Control == NodeControl.RightOnly ? leg != n.MainA && leg != n.MainB : n.Control == NodeControl.Stop ? n.Legs[leg].Stop : n.Control == NodeControl.None && Junctions.Yields(n, leg); if (n.Control == NodeControl.Stop && !gives && v.Turn < -0.6f) gives = true; if (!gives || v.Wait > 22 && !onRed) return true; if (!Clear(n, leg, signals, onRed, 0.85f + 0.4f * v.Habit(6), v)) { if (!signals || !left || onRed || v.Line != null || line > 1.2f || v.Len > 9) return false; v.Creep = true; } return true;
    }

    /// <summary>Somebody turns right into this arm on their arrow, or is about to. Whoever turns around there lets them go first. Drivers plan no such turn (City.TurnBack), but a bus line may have one, or a way from before.</summary>
    bool Cornering(RoadNode n, int into)
    {
        for (int i = 0; i < n.Legs.Length; i++)
        {
            if (i == into || SignalPhase.Right(n, i, into) == 2) continue; var l = n.Legs[i]; float end = l.E.Length - CutOut(l.E, l.Way); for (int ln = -1; ln < l.E.T.Lanes(l.Way); ln++) { var q = Queue(l.E.Id, l.Way, ln); if (q.Count > 0 && q[^1].Turn > 0.6f && end - q[^1].Nose < q[^1].V * 3.2f + 6) return true; }
        }
        return false;
    }

    /// <summary>Two junctions so close that a vehicle does not fit between them.</summary>
    static bool Tiny(RoadEdge f, float need) => f.Length - f.CutA - f.CutB < need;
    /// <summary>
    /// A piece too short to stand on belongs to the junction: whoever goes in goes through both. So there has to be room behind the second one, and its light has to let us through.
    /// Who has waited long goes as soon as the piece itself is empty: the lights of the two may never be green together.
    /// </summary>
    bool Beyond(Car v, RoadEdge f, int w2, int next)
    {
        if (v.Wait > 25 || v.Urgent || next + 1 >= v.T.Edges.Length || !_c.Net.Edges.TryGetValue(v.T.Edges[next + 1], out var g) || g == f) return true;
        var m = w2 == 0 ? f.B : f.A; int leg = LegOf(m, f, w2 == 1), w3 = v.T.Dirs[next + 1]; if (leg >= 0 && m.Control == NodeControl.Signals && SignalPhase.State(m, leg) != 0 && SignalPhase.Arrow(m, leg) != 0 && SignalPhase.Right(m, leg, LegOf(m, g, w3 == 0)) != 0) return false;
        float need = Math.Min(v.Len + Gap + 0.4f, g.Length - g.CutA - g.CutB - 0.05f); for (int ln = 0; ln < CarLanes(g, w3); ln++) if (RoomIn(g, w3, ln, m, v) is > 0 and var room && room >= need) return true; return false;
    }

    /// <summary>Where a freeway gets narrower. Whoever is still in a lane that ends lets pass who drives beside them, unless all of it stands; and nobody drives in beside somebody who is on the way over.</summary>
    bool Zip(Car v, RoadEdge e, RoadNode n, int into, int outLeg)
    {
        foreach (var o in InNode(n.Id)) if (o != v && o.To == outLeg && o.NextLane == into && o.Lane != v.Lane && o.U - o.Len * 0.5f < v.Len * 0.5f + Gap + Math.Max(0, v.V - o.V) * 1.5f) { v.By = o; return false; }
        if (v.Lane == into || v.Wait > 4) return true; foreach (var o in Queue(e.Id, v.Way, into)) { float a = o.S - v.S, room = (o.Len + v.Len) * 0.5f + Gap; if (a > -room - Math.Max(0, o.V - v.V) * 2 - o.V * 0.3f && a < room) { v.By = o; return false; } } return true;
    }
    /// <summary>
    /// Where the player joined the lanes of a freeway by hand: two lanes of the same road may run into one, or cross each other. Whoever comes from further out lets the other pass, and nobody drives into
    /// somebody who is already on the way. After a few seconds of standing they go in turn.
    /// </summary>
    bool InTurn(Car v, RoadEdge e, RoadNode n, RoadEdge f, int w2, int lane, int leg, int outLeg)
    {
        foreach (var o in InNode(n.Id)) if (o != v && o.From == leg && o.Lane != v.Lane && (o.To == outLeg && o.NextLane == lane ? o.U - o.Len * 0.5f < v.Len * 0.5f + Gap + Math.Max(0, v.V - o.V) * 1.5f : v.Wait < 4 && !(o.To == outLeg && o.Lane < v.Lane == o.NextLane < lane) /* side by side into lanes side by side: their ways never cross, however close they lie */ && Conflict(v, e, n, f, w2, lane, o))) { v.By = o; return false; }
        if (v.Wait > 4) return true; foreach (int from in LaneRules.Feeding(n, leg, outLeg, lane)) if (from < v.Lane) foreach (var o in Queue(e.Id, v.Way, from)) { if (o.I + 1 >= o.T.Edges.Length || o.T.Edges[o.I + 1] != f.Id) continue; float a = o.S - v.S, room = (o.Len + v.Len) * 0.5f + Gap; if (a > -room - Math.Max(0, o.V - v.V) * 2 - o.V * 0.3f && a < room) { v.By = o; return false; } } return true;
    }
    /// <summary>
    /// Where ramps and highways part or come together everybody keeps moving. Only whoever comes from a ramp has to look, and only at the one lane they move into: with a
    /// merge lane at nobody at all. A car ahead of us is followed, a car behind us has to be far enough back not to have to brake hard.
    /// </summary>
    bool Slips(Car v, RoadEdge e, RoadNode n, RoadEdge f, int w2, int lane, int leg, int outLeg, float line, bool street = false)
    {
        bool set = !street && n.Exits.Length > 0 && LaneRules.Freeway(n); /* lanes joined by hand say who comes into whose way */ _why = 5; if (!street && (e.T.Kind != RoadKind.Ramp && !TwinLane.Is(n, e) || !f.T.TakesMergeLane || !set && MergeLane.Own(n, e))) return true; if (set ? LaneRules.Alone(n, leg, outLeg, lane) : lane >= f.T.Lanes(w2) && MergeLane.Free(n, e)) return true; if (line > 40) return true; float mine = Math.Max(0, line) + n.Legs[leg].Cut + n.Legs[outLeg].Cut + v.Len * 0.5f, slow = v.Wait > 8 ? 3f : 1.8f;
        bool Fits(float rest, float len, float speed) { float ahead = mine - rest; /* how far it is in front of us */ if (street && v.Wait > 6 && speed < 4) return MathF.Abs(ahead) > (len + v.Len) * 0.5f + 0.8f + (ahead < 0 ? speed * 0.6f : 0); /* where the street crawls they take turns */ if (ahead > (len + v.Len) * 0.5f + 1.5f) return ahead > (len + v.Len) * 0.5f + 2 + Math.Max(0, v.V - speed) * Math.Max(0, v.V - speed) / 6; if (street) { /* from a standstill it takes a while to be as fast as they are */ float d = Math.Max(0, speed - v.V); return -ahead > (len + v.Len) * 0.5f + 2 + speed * 0.4f + d * d / (2 * (slow + 1.5f)); } float x = Math.Max(0, speed - Math.Max(v.V, 6)); return -ahead > (len + v.Len) * 0.5f + 2 + speed * 0.5f + x * x / (2 * slow); }
        foreach (var o in InNode(n.Id)) if (o != v && o.To == outLeg && o.NextLane == lane && o.From != leg && !Fits(o.L - o.U, o.Len, o.V)) { v.By = o; return false; }
        for (int i = 0; i < n.Legs.Length; i++) { var l = n.Legs[i]; if (i == leg || !l.CanArrive || !street && !l.E.T.TakesMergeLane || -l.Dir(0).Dot(n.Legs[outLeg].Dir(0)) > -0.6f && -l.Dir(0).Dot(n.Legs[outLeg].Dir(0)) < 0.6f) continue; if (-l.Dir(0).Dot(n.Legs[outLeg].Dir(0)) < 0) continue; var x = l.E; float end = x.Length - CutOut(x, l.Way); foreach (var o in set ? LaneRules.Feeding(n, i, outLeg, lane).SelectMany(q => Queue(x.Id, l.Way, q)) : Queue(x.Id, l.Way, Math.Min(lane, x.T.Lanes(l.Way) - 1))) if (street || o.I + 1 >= o.T.Edges.Length || o.T.Edges[o.I + 1] == f.Id) if (!Fits(end - o.S + l.Cut + n.Legs[outLeg].Cut, o.Len, o.V)) { v.By = o; return false; } }
        return true;
    }

    /// <summary>Nobody close who has priority: the other road, or whoever comes the other way when turning left.</summary>
    /// <summary>For tests: off a ramp everybody waits for a gap in all lanes at once, as before 4.3.</summary>
    public static bool AllLanes;
    /// <summary>For tests: lanes before a junction and room on an exit as in 4.3. And how many cars took another way because they did not get into their lane.</summary>
    public static bool OldLanes; public int Rerouted;
    bool Clear(RoadNode n, int leg, bool signals, bool onRed, float care = 1, Car me = null)
    {
        // Off a ramp into a street: only those who cross its way, or go where it goes.
        int Goes(Car c) => c.I + 1 >= c.T.Edges.Length ? -1 : LegTo(n, c.T.Edges[c.I + 1], c.T.Dirs[c.I + 1] == 0); int out_ = me != null && n.Control == NodeControl.None && n.Legs[leg].E.T.Merges && Array.TrueForAll(n.Legs, l => !l.E.T.Fast || l.E.T.Merges) ? Goes(me) : -1;
        // A ramp that flows into a street at a narrow angle ends in the lane it lies beside: whoever stays in a lane further in is in nobody's way. The equations count it the same way (Junctions, "by" and InTheWay).
        var mine = -n.Legs[leg].Dir(0); int into = me != null && !signals && !AllLanes && me.Line == null && n.Legs[leg].E.T.IsRamp ? Goes(me) : -1, end_ = 0, wayIn = 0; if (into >= 0 && mine.Dot(n.Legs[into].Dir(0)) < 0.6f) into = -1; if (into >= 0) { wayIn = n.Legs[into].AtStart ? 0 : 1; end_ = LaneInto(n.Legs[into].E, wayIn, me); }
        bool Beside(Car c, Leg from) { if (into < 0 || Goes(c) != into) return false; bool right = n.Legs[leg].Dir(0).Dot(Curve2.RightOf(-from.Dir(0))) > 0; int to = LaneInto(n.Legs[into].E, wayIn, c); return right ? Math.Max(to, Math.Max(c.Lane, c.Want)) < end_ : Math.Min(to, Math.Min(c.Lane, c.Want)) > end_; }
        for (int i = 0; i < n.Legs.Length; i++)
        {
            var o = n.Legs[i]; if (i == leg || !o.CanArrive) continue; bool facing = mine.Dot(o.Dir(0)) > 0.6f, corner = onRed && SignalPhase.State(n, i) == 2 && SignalPhase.Arrow(n, i) == 2 /* if anybody comes from there, then on a right arrow */; if (signals ? onRed ? corner && SignalPhase.Right(n, i) == 2 : !facing || SignalPhase.State(n, i) != 0 : n.Control == NodeControl.RightOnly ? i != n.MainA && i != n.MainB || n.Half(i, false) != n.Half(leg, false) : n.Control == NodeControl.Stop ? o.Stop || !n.Legs[leg].Stop && !facing : Junctions.Yields(n, i)) continue; var x = o.E; int w = o.Way; float end = x.Length - CutOut(x, w);
            for (int q = -1; q < x.Lanes(w); q++) { var xs = Queue(x.Id, w, q); if (xs.Count == 0) continue; var c = xs[^1]; if (signals && !onRed && c.Turn < -0.6f) continue; if (corner && (c.Turn <= 0.6f || me != null && Goes(me) is >= 0 and var mt && Goes(c) is >= 0 and var ct && !SignalPhase.Crosses(n.Legs.Length, leg, mt, i, ct))) continue; if (out_ >= 0 && Goes(c) is >= 0 and var to && !Junctions.Meet(n.Legs.Length, leg, out_, i, to)) continue; if (Beside(c, o)) continue; float far = end - c.Nose; if (c.V > 1 && far < c.V * (signals ? 3.2f : 2.6f) * care + 3 || far < 3 && c.V > 0.3f) return false; }
        }
        return true;
    }

    bool Conflict(Car v, RoadEdge e, RoadNode n, RoadEdge f, int w2, int lane, Car o)
    {
        WayOver(v, e, f, w2, lane, out var a, out _, out var b, out var c, out var d, out _); return Cuts(v, a, b, c, d, o);
    }
    /// <summary>For tests: left turns end as they did up to 4.4.</summary>
    public static bool OldLefts;
    /// <summary>Waited in the middle to turn left until the light changed, and goes now: the others count its whole way and wait at their line. When its own way out stays full they stop caring after a while.</summary>
    static bool Finishing(Car o) => !OldLefts && o.Creep && o.Stuck < 12 && o.Node is { Control: NodeControl.Signals } n && SignalPhase.State(n, o.From) == 2;
    /// <summary>
    /// Somebody who stands in the junction and only goes on once v has left: behind it on the way into the same lane, or held up themselves, and not in its way where they stand. Without this the two waited
    /// for each other until one of them gave up.
    /// </summary>
    static bool LetsGo(Car o, Car v) => !OldLefts && o.V < 0.5f && (o.To == v.To && o.NextLane == v.NextLane && o.L - o.U > v.L - v.U || o.Stuck > 1.5f) && !Cuts(v, v.A, v.B, v.C, v.D, o, true);
    /// <summary>Whether this line through a junction meets what another car in it still has to drive.</summary>
    static bool Cuts(Car v, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Car o, bool body = false)
    {
        float t0 = Math.Max(0, (o.U - o.Len * 0.5f) / Math.Max(0.1f, o.L)), t1 = body ? Math.Clamp((o.U + o.Len * 0.5f) / Math.Max(0.1f, o.L), t0, 1) : o.Creep && !Finishing(o) ? Math.Clamp((o.HoldU + o.Len * 0.5f) / Math.Max(0.1f, o.L), t0, 1) : 1, near = 2.4f + (Wide(v) + Wide(o)) * 0.5f; near *= near;
        // Points close enough together that two ways can't cross between them, however big the junction.
        int m = Math.Clamp((int)(a.DistanceTo(d) * 0.45f), 8, 20), k = Math.Clamp((int)(o.L * (t1 - t0) * 0.45f), 2, 16); Span<Vector3> way = stackalloc Vector3[17]; for (int j = 0; j <= k; j++) way[j] = Bez(o.A, o.B, o.C, o.D, Mathf.Lerp(t0, t1, j / (float)k)); for (int i = 0; i <= m; i++) { var p = Bez(a, b, c, d, i / (float)m); for (int j = 0; j <= k; j++) if (p.DistanceSquaredTo(way[j]) < near) return true; } return false; static float Wide(Car q) => q.Len > 7 ? 1.2f : 0;
    }

    /// <summary>The exit is full: go around once more instead of blocking the circle.</summary>
    void RoundAgain(Car v, RoadNode n)
    {
        var es = new List<int>(v.T.Edges.Take(v.I + 1)); var ds = new List<byte>(v.T.Dirs.Take(v.I + 1)); var at = n; for (int k = 0; k < 12; k++) { var o = at.Edges.FirstOrDefault(x => Junctions.Ring(x) && x.A == at); if (o == null) return; es.Add(o.Id); ds.Add(0); at = o.B; if (at == n) break; } if (at != n) return;
        es.AddRange(v.T.Edges.Skip(v.I + 1)); ds.AddRange(v.T.Dirs.Skip(v.I + 1)); var t = v.T; v.T = new Trip { From = t.From, To = t.To, Wealth = t.Wealth, Mode = t.Mode, Purpose = t.Purpose, Back = t.Back, Weight = t.Weight, Meters = t.Meters, Seconds = t.Seconds, Edges = es.ToArray(), Dirs = ds.ToArray() }; v.Wait = 0; v.Turn = TurnAhead(v); v.Want = v.Lane;
    }

    // ------------------------------------------------------------ jams that would never end

    /// <summary>Gives a car another way to go on from where it is.</summary>
    void Adopt(Car v, RoadEdge e, Trip t)
    {
        v.T = t; v.I = 0; GiveBay(v); v.Ask = v.Wait = v.Stuck = 0; v.End = -1; if (_c.Net.Edges.TryGetValue(t.Edges[^1], out var last) && _c.Buildings.TryGetValue(t.To, out var to) && to.Edge == last) v.End = Math.Clamp(t.Dirs[^1] == 0 ? to.EdgeS : last.Length - to.EdgeS, Math.Min(CutIn(last, t.Dirs[^1]) + 6, last.Length - 1), last.Length - 1); v.Want = PickLane(v, e);
    }
    /// <summary>Somebody near here just cleared the way: the others wait and see whether that was enough. So of two cars that block each other only one gives up.</summary>
    void Calm(Car v) { foreach (var c in Cars) if (c != v && c.Pos.DistanceSquaredTo(v.Pos) < 6400) { c.Stuck = Math.Min(c.Stuck, 6); c.Ask = Math.Min(c.Ask, 4); } }
    /// <summary>The last way out of a jam: the car fades away where it stands, as if it had arrived.</summary>
    static void Vanish(Car v, [System.Runtime.CompilerServices.CallerMemberName] string by = "", [System.Runtime.CompilerServices.CallerLineNumber] int line = 0) { v.V = 0; if (v.Fade <= 0) { v.Fade = 0.01f; v.FadeWhy = $"{by} {line}"; } }

    /// <summary>First in line and nothing moves: takes another way out of the junction, straight on if possible. Where there is none the car leaves the picture, so that the line behind it doesn't have to. True when it did something.</summary>
    bool GiveUp(Car v, RoadEdge e, RoadNode n, float dt)
    {
        // In a lane that does not lead there: another way from this one, and only if there is none the turn it wanted after all.
        if (_why == 6) { if ((v.Stuck += dt) < 1.5f) return false; v.Stuck = 0; int at = LegOf(n, e, v.Way == 1); if (at >= 0 && v.Line == null && v.Fire == null && (OtherWay(v, e, n, at) ?? (v.Lost > 3 && !n.Linked(at) ? AnyWay(v, e, n, at) : null)) is { } way) { Adopt(v, e, way); v.Want = v.Lane; return true; } v.Lost++; return false; }
        if (_why is not (2 or 4 or 5) || v.Line != null || v.Fire != null) return false; if (_why == 2 && v.I + 1 < v.T.Edges.Length && _c.Net.Edges.TryGetValue(v.T.Edges[v.I + 1], out var off) && OwnExit(v, e, n, off) && StandsAhead(n, v)) return false; /* the queue goes on ahead of it, through the split: it is not the first in line */ v.Stuck += dt; if (v.Stuck < (_why == 2 ? 18 : 40) || (_tick + v.P.Seed) % 9 != 0) return false; int leg = LegOf(n, e, v.Way == 1); if (leg < 0) return false;
        if (v.Gave < 3 && OtherWay(v, e, n, leg) is { } t) { v.Gave++; Adopt(v, e, t); Calm(v); return true; }
        // A queue that moves with every green light is only a queue. One where nobody has moved for a minute is a knot.
        int next = v.I + 1; if (v.Stuck < (_why == 2 ? 70 : 110) || next >= v.T.Edges.Length || !_c.Net.Edges.TryGetValue(v.T.Edges[next], out var f)) return false; if (_why == 2) { var q = Queue(f.Id, v.T.Dirs[next], LaneInto(f, v.T.Dirs[next], v)); if (q.Count > 0 && q[0].Wait < 60) return false; }
        Calm(v); Vanish(v); return true;
    }
    /// <summary>For somebody who wanted to turn back from the wrong lane and finds no arm their lane leads to: any other one.</summary>
    Trip AnyWay(Car v, RoadEdge e, RoadNode n, int leg) => _c.Onward(e, v.Way, v.S, v.T, true, false, (x, d) => LegOf(n, x, d == 0) is >= 0 and var j && j != leg ? -n.Legs[leg].Dir(0).Dot(n.Legs[j].Dir(0)) : float.PositiveInfinity);
    /// <summary>A way on by any other arm that this lane can reach and that has room. "strict" is for a car that missed its lane: only where its lane really leads, or it would swap one wrong turn for another, and if need be where it has to wait for room.</summary>
    Trip OtherWay(Car v, RoadEdge e, RoadNode n, int leg, bool strict = false)
    {
        if (leg < 0) return null; int now = v.I + 1 < v.T.Edges.Length ? v.T.Edges[v.I + 1] : -1, inner = strict && Lanes.Pocket(e, v.Way) ? -1 : 0; var into = -n.Legs[leg].Dir(0); int open = LanesNow(e, v.Way), lanes = RightOpen(e, v.Way) ? e.T.Lanes(v.Way) : open; return _c.Onward(e, v.Way, v.S, v.T, true, false, (x, d) =>
        {
            int j = LegOf(n, x, d == 0); if (j < 0 || x.Id == now) return float.PositiveInfinity; bool hand = n.Linked(leg); if (hand && (LaneRules.LanesTo(n, leg, j) >> (v.Lane + 1) & 1) == 0) return float.PositiveInfinity; if (j == leg) return v.Lane > inner && !hand || v.Len > 6.5f || RoomIn(x, d, CarLanes(x, d) - 1, n, v) < v.Len + Gap + 0.4f ? float.PositiveInfinity : 30;
            var o = n.Legs[j].Dir(0); float ahead = into.Dot(o); bool right = into.X * o.Y - into.Y * o.X > 0; if (hand) return RoomIn(x, d, Math.Max(0, Joined(x, d, v, v.Lane, CarLanes(x, d))), n, v) < v.Len + Gap + 0.4f && _why != 6 ? float.PositiveInfinity : ahead >= 0.82f ? 0 : 4; if (ahead < 0.82f && (right ? v.Lane < lanes - 1 : v.Lane > inner)) return float.PositiveInfinity; int ln = ahead >= 0.82f ? Math.Clamp(v.Lane, 0, CarLanes(x, d) - 1) : right ? CarLanes(x, d) - 1 : 0;
            if (strict && ahead >= 0.82f && (v.Lane < 0 || v.Lane >= open && !e.Merge(v.Way) || x.T.Kind == RoadKind.Ramp && v.Lane != (RampRight(n, x, e) ? CarLanes(e, v.Way) - 1 : 0))) return float.PositiveInfinity; // straight on from a turn lane, or on to a ramp from the far side
            bool full = RoomIn(x, d, ln, n, v) < v.Len + Gap + 0.4f; return full && !strict ? float.PositiveInfinity : (ahead >= 0.82f ? 0 : right ? 4 : 15) + (full ? 20 : 0);
        });
    }
    /// <summary>Stuck in the middle of a junction, waiting to turn into a road that is full: straight on instead, out of everybody's way.</summary>
    bool Swerve(Car v)
    {
        var n = v.Node; if (!_c.Net.Edges.TryGetValue(v.Edge, out var e)) return false; var at = v.Pos; var dir = v.Dir; var go = Flat(dir).Normalized();
        (Vector3 p, Vector3 q, int lane) To(RoadEdge x, int d) { int ln = Math.Clamp(v.Lane, 0, CarLanes(x, d) - 1); float s = CutIn(x, d); var p = Place(x, d, s, Side(x, d, ln, s), out var q); return (p, q, ln); }
        var t = _c.Onward(e, v.Way, e.Length, v.T, true, false, (x, d) =>
        {
            int j = LegOf(n, x, d == 0); if (j < 0 || j == v.To || j == v.From || go.Dot(n.Legs[j].Dir(0)) < 0.35f) return float.PositiveInfinity; var (p, q, ln) = To(x, d); if ((p - at).Dot(dir) < v.Len * 0.5f + 1 || RoomIn(x, d, ln, n, v) < v.Len + 1 || EmptyIn(x, d, ln) < v.Len + 1) return float.PositiveInfinity;
            Curve(at, dir, p, q, out var b, out var c); foreach (var u in InNode(n.Id)) if (u != v && Cuts(v, at, b, c, p, u)) return float.PositiveInfinity; return 0;
        });
        if (t == null || !_c.Net.Edges.TryGetValue(t.Edges[1], out var f)) return false; Adopt(v, e, t); var (p2, q2, l2) = To(f, t.Dirs[1]); v.NextLane = l2; v.To = LegOf(n, f, t.Dirs[1] == 0); v.Creep = false; v.HoldU = 0; Bend(v, at, dir, p2, q2); return true;
    }

    bool Enter(Car v, RoadEdge e, RoadNode n)
    {
        int next = v.I + 1 < v.T.Edges.Length ? v.I + 1 : 0; var f = _c.Net.Edges.GetValueOrDefault(v.T.Edges[next]); if (f == null) { v.Gone = true; Quit(v); return true; } int w2 = v.T.Dirs[next];
        // A streetcar at the end of its line never gets here: see StartTurn.
        v.NextLane = LaneInto(f, w2, v); WayOver(v, e, f, w2, v.NextLane, out var a, out var da, out var b, out var c, out var d, out _); float keep = v.Lat; bool on = n.Shape == JunctionShape.Through && MathF.Abs(v.Turn) < 0.3f && e.T.MedianHalf == f.T.MedianHalf && v.Line is not { Kind: TransitKind.Streetcar }; if (on) { /* halfway from one lane to the next: that goes on behind the joint, nobody hops sideways */ var same = Place(f, w2, CutIn(f, w2), keep, out _); if (on = a.DistanceTo(same) < 0.7f) { d = same; b = a.Lerp(d, 0.33f); c = a.Lerp(d, 0.67f); } } if (a.DistanceTo(d) < 0.7f && EmptyIn(f, w2, v.NextLane) < v.Len * 0.5f + 1) return false;
        Quit(v); Bend4(v, a, b, c, d); v.Stuck = 0; if (v.Creep) v.HoldU = MiddleOf(v, da); v.Node = n; v.From = LegOf(n, e, v.Way == 1); v.To = LegOf(n, f, w2 == 0); v.Stopped = false; v.Hold = 0; v.Wait = 0; v.Crossing = true; if (v.L < v.Len) v.Creep = false; if (!_inside.TryGetValue(n.Id, out var l)) _inside[n.Id] = l = new(); l.Add(v); if (v.L < 0.7f) { l.Remove(v); if (Leave(v, f, w2, next) && on) v.Lat = keep; } return true;
    }
    /// <summary>How far a car turning left may roll before its nose is in the way of the oncoming lanes.</summary>
    static float MiddleOf(Car v, Vector3 da) { var r = new Vector3(-da.Z, 0, da.X); var o = v.A - r * v.Lat; for (int i = 1; i <= 16; i++) { float t = i / 16f; if ((Bez(v.A, v.B, v.C, v.D, t) - o).Dot(r) < 0.9f) return Math.Max(0.1f, (i - 1) / 16f * v.L - v.Len * 0.5f); } return v.L * 0.3f; }
    /// <summary>Out of the junction and into line. Waits at the edge of it as long as there is no space.</summary>
    bool Leave(Car v, RoadEdge f, int w2, int next)
    {
        float s = CutIn(f, w2) + 0.02f; var l = On(f.Id).At(w2, v.NextLane); if (l.Count > 0 && l[0].Tail < s + v.Len * 0.5f + 0.6f) return false; l.Insert(0, v); On(f.Id).Count++; v.Crossing = false; v.I = next; v.S = s; v.Swung = MathF.Abs(v.Turn) > 0.3f ? f.Id : 0; v.Lane = v.NextLane; { var r = Place(f, w2, s, 0, out var go); v.Lat = v.L < 0.7f ? Side(f, w2, v.Lane, s) : (v.D - r).Dot(new Vector3(-go.Z, 0, go.X)); } v.Lost = 0; v.Want = PickLane(v, f); v.Moved = _tick; if (v.Recheck) v.Recheck = !NewWay(v); return true;
    }

    void StepCrossing(Car v, float dt)
    {
        int next = v.I + 1 < v.T.Edges.Length ? v.I + 1 : 0; var f = _c.Net.Edges.GetValueOrDefault(v.T.Edges[next]); if (f == null) { v.Gone = true; return; } if (v.Fade > 0) { v.V = 0; return; } v.Lights = v.Urgent ? CarLights.Beacon : CarLights.None; int w2 = v.T.Dirs[next]; float v0 = MathF.Abs(v.Turn) > 0.45f ? Math.Min(TurnSpeed(v.L / MathF.Abs(v.Turn), Junctions.Ring(f) || Junctions.Ring(_c.Net.Edges.GetValueOrDefault(v.Edge) ?? f)), f.T.SpeedKmh / 3.6f) : f.T.SpeedKmh / 3.6f * 0.9f, gap = 1e9f, lv = 0, people = 1e9f; if (f.T.Kind == RoadKind.Ramp && v.L > 20) v0 = Math.Max(v0, MathF.Sqrt(v0 * v0 + 3f * Math.Max(0, (v.L - v.U) * 0.7f))); // off the highway the brakes come on bit by bit
        if (v.Creep)
        {
            // In the middle, wheels straight, until there is a gap or the light changes and the others stop.
            bool gone = SignalPhase.State(v.Node, v.From) != 0; if ((gone || Clear(v.Node, v.From, true, false)) && RoomIn(f, w2, v.NextLane, v.Node, v) > v.Len + 1 && !StillInWay(v, f, w2, gone) && GoingIn(v, _c.Net.Edges[v.Edge], v.Node, f, w2, v.NextLane) == null) v.Creep = false; else { gap = Math.Max(0.05f, v.HoldU - v.U + 0.7f); v.Lights |= CarLights.Left; }
        }
        // People on the crosswalk ahead come first.
        if (_onCross.Count > 0 && v.To >= 0 && v.To < v.Node.Legs.Length && Walked(v.Node, v.To, -Side(f, w2, v.NextLane, CutIn(f, w2)), v, out float beyond)) { var x = v.Node.Legs[v.To]; float at = v.L - (x.Cut - x.CrossS) + beyond - 2.0f - v.Len * 0.5f - v.U; if (at > (v.V < 0.8f ? -2.1f : -0.8f)) { /* whoever stands in the middle and has not reached their line yet looks again */ people = Math.Max(0.05f, at) + 0.7f; if (v.V < 1.5f) gap = Math.Min(gap, people); /* anyone faster brakes hard for them, but never from full speed to nothing */ if (v.V < 0.3f) ForPeople += dt; } } if (v.Line is { Kind: TransitKind.Streetcar }) v0 = Math.Min(v0, 6);
        float wall = v.Creep ? gap : 1e9f; /* what really stands in front, not beside */ var ls = Queue(f.Id, w2, v.NextLane); if (ls.Count > 0) { float g1 = v.L - v.U + ls[0].Tail - CutIn(f, w2) - v.Len * 0.5f; wall = Math.Min(wall, g1); if (g1 < gap) { gap = g1; lv = ls[0].V; } } else if (PastJoint(v, f, w2, v.NextLane, next, v.L - v.U - v.Len * 0.5f, out float jr, out float jv)) { wall = Math.Min(wall, jr); if (jr < gap) { gap = jr; lv = jv; } }
        for (int o = -1; o <= 1; o += 2) { int ln = v.NextLane + o; if (ln < -1 || ln > 6) continue; var q0 = Queue(f.Id, w2, ln); if (q0.Count == 0 || !q0[0].Between || MathF.Abs(q0[0].Lat - Side(f, w2, v.NextLane, q0[0].S)) > 2.2f) continue; float g1 = v.L - v.U + q0[0].Tail - CutIn(f, w2) - v.Len * 0.5f; if (g1 < gap) { gap = Math.Max(0.05f, g1); lv = q0[0].V; } }
        // Somebody turns in or out just behind the junction, and there is still time to stop for them.
        if (Kept(f, w2, v.NextLane, v) is < 1e8f and var kept) { float g1 = v.L - v.U + kept - CutIn(f, w2) - v.Len * 0.5f; if (g1 > v.V * v.V / 12 - 0.3f && g1 < gap) { gap = Math.Max(0.05f, g1); lv = 0; } }
        // Behind anyone who leaves by the same lane and is nearer to it, wherever they came from.
        foreach (var o in InNode(v.Node.Id)) if (o != v && o.To == v.To && o.NextLane == v.NextLane && (o.L - o.U < v.L - v.U || o.L - o.U == v.L - v.U && o.P.Seed < v.P.Seed)) { float g = v.L - v.U - (o.L - o.U) - (o.Len + v.Len) * 0.5f; if (o.From == v.From && o.Lane == v.Lane) wall = Math.Min(wall, g); if (g < gap) { gap = g; lv = o.V; } }
        // Behind whoever came in from the same road just before, for as long as they stand in our way.
        foreach (var o in InNode(v.Node.Id)) if (o != v && o.From == v.From && o.U > v.U && !(o.To == v.To && o.NextLane == v.NextLane) && o.Pos.DistanceSquaredTo(v.Pos) < 400) { float near = (VehicleRenderer.Info(o.Kind).Width + VehicleRenderer.Info(v.Kind).Width) * 0.5f + 0.35f, back = o.Len * 0.5f - 0.8f; near *= near; var tail = o.Pos - o.Dir * back; for (int i = 1; i <= 8; i++) { float u = v.U + v.Len * 0.5f + i * 1.3f; if (u > v.L) break; var p = Bez(v.A, v.B, v.C, v.D, u / v.L); if (p.DistanceSquaredTo(tail) > near && p.DistanceSquaredTo(o.Pos) > near) continue; float g = i * 1.3f - 0.9f; if (g < gap) { gap = Math.Max(0.05f, g); lv = o.V; } break; } }
        float a = Pedal(v, v0, 1.4f + v.V, gap < 60 || f.T.Fast && gap < 160 ? gap : 1e9f, lv, f.T.Fast, dt); if (people < gap) a = Math.Min(a, Pedal(v, v0, 1.4f + v.V, people, 0, false, dt)); (v.For, v.Room, v.RoomV) = (people < gap ? 3 : 0, Math.Min(gap, people), lv); float had = v.V; v.V = Math.Max(0, v.V + a * dt); float ds = Math.Min(v.V * dt, Math.Max(0, gap - 0.7f)); /* somebody beside us goes first: slow down for them as cars do, and only stop dead for what is right in front */ if (v.Line is not { Kind: TransitKind.Streetcar }) ds = Math.Max(ds, Math.Min(Math.Min(v.V, Math.Max(0, had - Hardest * dt)) * dt, Math.Max(0, wall - 0.2f))); if (ds < v.V * dt) v.V = ds / Math.Max(dt, 1e-3f); v.U += ds; v.Odo += ds; if (MathF.Abs(v.Turn) > 0.45f && (OldBends || !_c.Net.Edges.TryGetValue(v.Edge, out var came) || !JustBends(v, came, f, v.Node))) v.Lights |= v.Turn > 0 ? CarLights.Right : CarLights.Left; if (ds < 0.005f) v.Lights |= CarLights.Brake;
        // Whoever can't get out of the middle blocks everybody: first another way out, then out of the picture.
        if (ds >= 0.005f) { if (v.V > 1) v.Stuck = 0; } else if (v.Line == null && v.Fire == null && (OldLanes || v.Node.Legs.Length != 2 || !f.T.IsRamp) && (OldJoints || !_c.Net.Edges.TryGetValue(v.Edge, out var from) || !Plain(v, v.Node, from, f) && !OwnExit(v, from, v.Node, f)) /* a queue on a ramp also stands in the joints between its bends and on its own way out of the freeway, in nobody's way */) { v.Stuck += dt; if (v.Stuck > (v.Creep ? SignalPhase.State(v.Node, v.From) != 0 ? 8 : 45 : 20) && (_tick + v.P.Seed) % 9 == 0) { if (v.Gave < 3 && Swerve(v)) { v.Gave++; Calm(v); return; } if (v.Stuck > 50) { Calm(v); Vanish(v); return; } } }
        if (v.U >= v.L) { float past = Math.Min(v.U - v.L, 0.6f); v.U = v.L; if (Leave(v, f, w2, next)) { v.S += past; v.Pos = Place(f, w2, v.S, v.Lat, out v.Dir); return; } v.V = 0; } float t = v.U / v.L; var pd = v.Dir; v.Pos = Bez(v.A, v.B, v.C, v.D, t); var q = Bez(v.A, v.B, v.C, v.D, Math.Min(1, t + 0.04f)) - Bez(v.A, v.B, v.C, v.D, Math.Max(0, t - 0.04f)); if (q.LengthSquared() > 1e-6f) v.Dir = q.Normalized(); if (MathF.Abs(v.Turn) > 0.3f && Swings(v)) OnAxles(v); if (v.Turn > 0.6f && v.U < v.Len * 0.6f && v.Line is not { Kind: TransitKind.Streetcar } /* rails go where they go */ && _c.Net.Edges.TryGetValue(v.Edge, out var off)) OffMedian(v, off, Math.Min(1, 2 - v.U / (v.Len * 0.3f))); /* a right turn swings the tail to the left */ SteerFrom(v, pd, ds, dt);
    }
}
