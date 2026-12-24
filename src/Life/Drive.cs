using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

public sealed class Car : Actor
{
    public VehicleKind Kind; public byte Paint; public int I, Lane, Want; public float S, V, Lat, Odo, Steer, Len, Wait, Hold, End = -1; public bool Crossing, Stopped, Urgent; public CarLights Lights; public float Turn; public City.Blaze Fire; /// <summary>Waiting in the middle of a junction for a gap to turn left, and how far in.</summary>
    public bool Creep; public float HoldU; /// <summary>Still between two lanes, so it stands in the way of both.</summary>
    public bool Between; /// <summary>On a lot or its driveway, not on the road.</summary>
    public bool Off; internal Life.LotTrack Track;
    // Curve through the junction, or into a parking place
    public Vector3 A, B, C, D; public float L, U; public RoadNode Node; public int NextLane, From, To; /// <summary>1 pulling out, 2 pulling in, 0 driving.</summary>
    public int Parking, Moved; public Bay Spot; public TransitLine Line; public int Unit, Call; public float Doors; public readonly List<(Vector3 p, Vector3 d, float at)> Trail = new();
    public int Edge => T.Edges[I]; public byte Way => T.Dirs[I];
    public float Nose => S + Len * 0.5f; public float Tail => S - Len * 0.5f;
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
public sealed class Bay { public long Id; public Vector3 P, D; public RoadEdge E; public float S; public int Way; public bool Taken; public VehicleKind Kind; public byte Paint; public double Since; /// <summary>For a place on a lot: the driveway from the street, how far along it the place is, and whose lot it is.</summary>
    public Vector3[] Lane; public float LaneAt; public int LotId; }

/// <summary>
/// The cars close to the camera. Each lane is a line of cars in the order they drive; the first one moves first, and nobody ever
/// gets closer than a metre to the one in front, so they queue up nose to tail and never run into each other. How many there are,
/// where they queue and which way they turn comes from the traffic equations; signals, gaps and right of way decide the rest.
/// </summary>
public partial class Life
{
    const float Gap = 1.3f; /// <summary>How much faster the streets move than real life at each speed.</summary>
    public static readonly float[] Pace = { 1, 3, 7 };

    sealed class Road { public readonly List<Car>[] Lane = new List<Car>[16]; public List<Car> At(int way, int lane) => Lane[way * 8 + lane + 1] ??= new(); public int Count; /* too far from the camera to be worth every detail */ public bool Coarse; }
    readonly Dictionary<int, Road> _on = new(); readonly Dictionary<int, List<Car>> _inside = new(); readonly List<Car> _none = new(); readonly List<(float s, float at)> _jay = new(); readonly Dictionary<int, List<(float s, float until)>> _crossers = new();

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
    void Recount() { _on.Clear(); _inside.Clear(); foreach (var v in Cars) { if (v.Gone || v.Off || !_c.Net.Edges.TryGetValue(v.Edge, out var e)) continue; if (v.Crossing) { if (!_inside.TryGetValue(v.Node.Id, out var l)) _inside[v.Node.Id] = l = new(); l.Add(v); } else Join(v, e, v.Way, v.Lane, v.S, true); } }

    // ------------------------------------------------------------ geometry

    public static Vector3 Place(RoadEdge e, int way, float s, float lat, out Vector3 dir)
    {
        float cs = way == 0 ? s : e.Length - s, sg = way == 0 ? 1 : -1; var p = e.C.Offset(cs, lat * sg); var d = e.C.Dir(cs) * sg; dir = new Vector3(d.X, e.Grade(cs) * sg, d.Y).Normalized(); return new Vector3(p.X, e.HeightAt(cs), p.Y);
    }
    static float CutIn(RoadEdge e, int way) => way == 0 ? e.CutA : e.CutB;
    static float CutOut(RoadEdge e, int way) => way == 0 ? e.CutB : e.CutA;
    static int LegOf(RoadNode n, RoadEdge e, bool atStart) => Array.FindIndex(n.Legs, l => l.E == e && l.AtStart == atStart);
    static float Side(RoadEdge e, int way, int lane, float s) => Lanes.Offset(e, way, lane, Math.Max(0, e.Length - CutOut(e, way) - s));
    static void Curve(Vector3 a, Vector3 da, Vector3 d, Vector3 dd, out Vector3 b, out Vector3 c)
    {
        float dist = a.DistanceTo(d), th = MathF.Acos(Math.Clamp(da.Dot(dd), -1, 1)), h = th < 0.05f ? dist / 3 : Math.Min(dist, 4f / 3f * MathF.Tan(th / 4) * dist / (2 * MathF.Sin(Math.Max(0.05f, th / 2)))); b = a + da * h; c = d - dd * h;
    }
    static Vector3 Bez(in Vector3 a, in Vector3 b, in Vector3 c, in Vector3 d, float t) { float u = 1 - t; return a * (u * u * u) + b * (3 * u * u * t) + c * (3 * u * t * t) + d * (t * t * t); }
    void Bend(Car v, Vector3 a, Vector3 da, Vector3 d, Vector3 dd) { v.A = a; v.D = d; Curve(a, da, d, dd, out v.B, out v.C); float l = 0; var q = a; for (int i = 1; i <= 10; i++) { var p = Bez(v.A, v.B, v.C, v.D, i / 10f); l += p.DistanceTo(q); q = p; } v.L = Math.Max(l, 0.1f); v.U = 0; }

    // ------------------------------------------------------------ one step for everybody

    void Drive(float dt)
    {
        // Whoever is in a junction goes first, the furthest along before the rest; then every road from its far end back.
        foreach (var l in _inside.Values) { if (l.Count == 0) continue; if (l.Count > 1) l.Sort((a, b) => (b.L - b.U < a.L - a.U) ? 1 : (b.L - b.U > a.L - a.U) ? -1 : 0); for (int i = 0; i < l.Count; i++) { var v = l[i]; StepCrossing(v, dt); if (!v.Crossing || v.Gone) { l.RemoveAt(i); i--; } } }
        _lanesNow.Clear(); foreach (var (id, r) in _on) if (r.Count > 0) _lanesNow.Add((id, r)); foreach (var (id, r) in _lanesNow) { if (!_c.Net.Edges.TryGetValue(id, out var e) || r.Coarse && (_tick + id) % 2 == 0) continue; /* away from where the player looks, every second step does */ foreach (var l in r.Lane) if (l != null) for (int i = l.Count - 1; i >= 0; i--) { if (i >= l.Count) continue; var v = l[i]; if (v.Moved == _tick || v.Parking != 0) continue; v.Moved = _tick; StepCar(v, e, i + 1 < l.Count ? l[i + 1] : null, r.Coarse ? dt * 2 : dt); } } _tick++;
        for (int i = _manoeuvre.Count - 1; i >= 0; i--) { StepParking(_manoeuvre[i], dt); if (_manoeuvre[i].Parking == 0 || _manoeuvre[i].Gone) _manoeuvre.RemoveAt(i); }
    }
    readonly List<(int id, Road r)> _lanesNow = new(); int _tick = 1; readonly List<Car> _manoeuvre = new();

    static float TopSpeed(Car v, RoadEdge e) { float s = e.T.SpeedKmh / 3.6f * (0.86f + 0.2f * (v.P.Seed % 97) / 97f); if (v.Line != null) s = Math.Min(s, 11); if (e.C.IsArc) s = Math.Min(s, MathF.Sqrt(2.6f * e.C.R)); if (e.Crash > 0) s *= 0.45f; else if (e.Wear > 0.5f) s *= 1.25f - 0.5f * e.Wear; /* past a crash, and over potholes, everybody slows down */ if (v.Kind is VehicleKind.SemiTruck or VehicleKind.Bus or VehicleKind.BoxTruck or VehicleKind.GarbageTruck) s *= 0.85f; return v.Urgent ? s * 1.35f : s; }

    void StepCar(Car v, RoadEdge e, Car lead, float dt)
    {
        v.Lights = v.Urgent ? CarLights.Beacon : CarLights.None; bool last = v.I == v.T.Edges.Length - 1 && v.Line == null; float line = e.Length - CutOut(e, v.Way), v0 = TopSpeed(v, e), room = 1e9f, lv = 0;
        void Take(float g, float s) { if (g < room) { room = g; lv = s; } }
        if (lead != null) Take(lead.Tail - v.Nose - Gap + 0.6f, lead.V);
        // Whoever is halfway into or out of the lane beside us is in our way as well.
        float beside = 1e9f; if (On(e.Id) is { Coarse: false } mine) for (int o = -1; o <= 1; o += 2) { int ln = v.Lane + o; if (ln < -1 || ln > 6 || mine.Lane[v.Way * 8 + ln + 1] is not { } there) continue; foreach (var c in there) { if (!c.Between && !v.Between || c.Tail > v.Nose + 24 || c.S <= v.S || MathF.Abs(c.Lat - v.Lat) > (VehicleRenderer.Info(c.Kind).Width + VehicleRenderer.Info(v.Kind).Width) * 0.5f + 0.35f) continue; beside = Math.Min(beside, c.Tail - v.Nose); Take(c.Tail - v.Nose - Gap + 0.6f, c.V); break; } }
        // People crossing the street on foot, trains at a level crossing, and engines with their sirens on.
        if (_crossers.Count > 0 && _crossers.TryGetValue(e.Id, out var feet)) foreach (var (s, _) in feet) { float at = v.Way == 0 ? s : e.Length - s, g = at - v.Nose - 2.2f; if (g > -1 && g < 26) Take(Math.Max(0.1f, g), 0); }
        // Somebody parking or backing out into our lane.
        if (_manoeuvre.Count > 0) foreach (var m in _manoeuvre) if (m != v && !m.Gone && m.Edge == e.Id) { var rel = m.Pos - v.Pos; float ahead = rel.Dot(v.Dir); if (ahead < 1 || ahead > 28) continue; var side = new Vector3(-v.Dir.Z, 0, v.Dir.X); float ac = MathF.Abs(m.Dir.Dot(side)), al = MathF.Abs(m.Dir.Dot(v.Dir)); if (MathF.Abs(rel.Dot(side)) > ac * m.Len * 0.5f + al * 0.95f + 1.1f) continue; float g = ahead - al * m.Len * 0.5f - ac * 0.95f - v.Len * 0.5f; beside = Math.Min(beside, g); Take(g - Gap + 0.6f, 0); }
        if (_gates.Count > 0) foreach (var x in _gates) if (x.Road == e && x.Gate > 0.05f) { float at = v.Way == 0 ? x.S : e.Length - x.S, g = at - 7.5f - v.Nose; if (g > -2) Take(Math.Max(0.1f, g), 0); }
        float brake = v.V * v.V / 5f + 8; bool halt = false;
        if (last)
        {
            if (v.Fire != null)
            {
                float g = v.End - v.S; if (_c.Blazes.Contains(v.Fire)) { if (g < brake + 10) Take(Math.Max(g, 0) + 0.9f, 0); }
                else { var f = v.Fire; v.Fire = null; v.Urgent = false; var home = f.Station != null && _c.Buildings.ContainsKey(f.Station.Id) && _c.Buildings.ContainsKey(f.B.Id) ? _c.Route(f.B, f.Station, Mode.Car, Purpose.Work, true) : null; if (home != null && home.Edges[0] == v.Edge && home.Dirs[0] == v.Way) { v.T = home; v.I = 0; v.End = home.Dirs[^1] == 0 ? f.Station.EdgeS : _c.Net.Edges[home.Edges[^1]].Length - f.Station.EdgeS; v.Want = PickLane(v, e); } else v.End = -1; }
            }
            else if (v.End > 0) { if (v.Spot == null && v.End - v.Nose < 60) FindBay(v, e); float g = v.End - v.S; if (g < brake + 10) { Take(Math.Max(g, 0) + 0.9f, 0); if (g < 14) v.Lights |= CarLights.Right; } if (g < 1.6f && v.V < 2.5f) { PullIn(v, e); return; } }
            else if (v.S >= e.Length - 2) { v.Gone = true; Quit(v); return; }
        }
        else
        {
            var n = v.Way == 0 ? e.B : e.A;
            // Just gone in, but still in front of us.
            if (lead == null && _inside.TryGetValue(n.Id, out var mid) && mid.Count > 0) { int me = LegOf(n, e, v.Way == 1); foreach (var o in mid) if (o.From == me && o.Lane == v.Lane) { float g = line + o.U - o.Len * 0.5f - v.Nose; if (g < 25) { Take(g - Gap + 0.6f, o.V); beside = Math.Min(beside, g); } } }
            // And whoever has already left it on the road we are taking: follow them out, nose to tail, instead of waiting at the line until they are gone.
            if (lead == null && line - v.Nose < brake + 16 && _c.Net.Edges.GetValueOrDefault(v.T.Edges[v.I + 1 < v.T.Edges.Length ? v.I + 1 : 0]) is { } fw)
            {
                int wf = v.T.Dirs[v.I + 1 < v.T.Edges.Length ? v.I + 1 : 0], lf = LaneInto(fw, wf, v); var lq = Queue(fw.Id, wf, lf); if (lq.Count > 0 && lq[0].Tail - CutIn(fw, wf) < 30) { var p1 = Place(e, v.Way, line, v.Lat, out _); var p2 = Place(fw, wf, CutIn(fw, wf), Side(fw, wf, lf, CutIn(fw, wf)), out _); Take(line - v.Nose + p1.DistanceTo(p2) * (MathF.Abs(v.Turn) > 1.2f ? 1.11f : 1.02f) + lq[0].Tail - CutIn(fw, wf) - Gap + 0.6f, lq[0].V); }
            }
            float d = line - v.Nose - (n.Zebra ? 3.2f : 0.9f);
            if (d < 70 && v.Want != v.Lane) Shift(v, e, v.Want); // move over in time for the turn
            if (d < brake + 16)
            {
                float t = MathF.Abs(v.Turn); if (t > 0.45f) { float vt = TurnSpeed(Math.Max(5, CutOut(e, v.Way) * 1.3f) / t, n.Control == NodeControl.None && n.Legs.Any(x => Junctions.Ring(x.E))); v0 = Math.Min(v0, MathF.Sqrt(vt * vt + 4.4f * Math.Max(0, d))); if (d < 32) v.Lights |= v.Turn > 0 ? CarLights.Right : CarLights.Left; }
                if (lead == null || lead.Tail > line - 1) { if (!MayGo(v, e, n, d, dt)) { halt = true; Take(Math.Max(d + 1.0f, 0.15f), 0); } } else halt = true; // only the first in line decides
            }
            else if (v.Want != v.Lane && (v.P.Seed + _tick) % 7 == 0) Shift(v, e, v.Want);
            if (!halt && v.S >= line - 0.05f) { if (Enter(v, e, n)) return; halt = true; }
        }
        if (v.Line != null) Tram(v, e, dt, ref room, ref lv);
        float gap = 1.6f + v.V * 1.05f + v.V * (v.V - lv) / 4.9f, a = 2.4f * (1 - MathF.Pow(v.V / Math.Max(0.5f, v0), 4) - (room < 1e8f ? MathF.Pow(Math.Max(gap, 1.6f) / Math.Max(room + 0.6f, 0.3f), 2) : 0)); a = Math.Clamp(a, -8, v.Line != null ? 1.1f : 2.4f);
        if (a < -0.7f || v.V < 0.2f) v.Lights |= CarLights.Brake; v.V = Math.Max(0, v.V + a * dt); float ds = v.V * dt;
        // Whatever the formula says, the bumper in front and the stop line are where it ends.
        float max = 1e9f; if (lead != null) max = Math.Min(max, lead.Tail - v.Nose - 1f); max = Math.Min(max, beside - 0.7f); if (halt) max = Math.Min(max, line - v.S - 0.06f); if (last && v.End > 0) max = Math.Min(max, v.End - v.S + 0.2f); if (ds > max) { ds = Math.Max(0, max); v.V = Math.Min(v.V, ds / Math.Max(dt, 1e-3f)); } v.S += ds; v.Odo += ds;
        if (ds < 0.01f) v.Wait += dt; else if (v.V > 2) v.Wait = 0;
        float lat = Side(e, v.Way, v.Lane, v.S), was = v.Lat; if (v.Urgent && !e.T.Divided && !e.T.OneWay) lat *= 0.35f; else if (_urgent.Count > 0 && !v.Urgent) foreach (var u in _urgent) if (!u.Crossing && u.Edge == v.Edge && u.Way == v.Way && u.S < v.S + 4 && v.S - u.S < 45) { lat += Math.Min(0.9f, e.T.Parking * 0.4f); }
        v.Lat = Mathf.MoveToward(v.Lat, lat, Math.Min(1.7f, v.V * 0.2f) * dt + ds * 0.02f); v.Between = MathF.Abs(v.Lat - lat) > 0.5f; var pd = v.Dir; v.Pos = Place(e, v.Way, v.S, v.Lat, out var dir); if (ds > 0.001f) { var r = new Vector3(-dir.Z, 0, dir.X); dir = (dir + r * Math.Clamp((v.Lat - was) / Math.Max(ds, 0.01f), -0.35f, 0.35f)).Normalized(); }
        v.Dir = pd.Lerp(dir, Math.Min(1, dt * 12)).Normalized(); SteerFrom(v, pd, ds, dt); if (v.Line != null) Track(v);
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
        if (v.I + 1 >= v.T.Edges.Length || !_c.Net.Edges.TryGetValue(v.Edge, out var e) || !_c.Net.Edges.TryGetValue(v.T.Edges[v.I + 1], out var f)) return 0;
        Place(e, v.Way, e.Length - CutOut(e, v.Way), 0, out var a); int w2 = v.T.Dirs[v.I + 1]; Place(f, w2, CutIn(f, w2), 0, out var b); return MathF.Atan2(a.X * b.Z - a.Z * b.X, a.X * b.X + a.Z * b.Z);
    }
    /// <summary>The lane this car needs at the next junction. Turn pockets count as lane -1; the outer lane is closed where only buses may use it.</summary>
    int PickLane(Car v, RoadEdge e)
    {
        int n = e.T.Lanes(v.Way), open = e.CarLanes(v.Way); v.Turn = TurnAhead(v); if (v.Line is { Kind: TransitKind.Streetcar }) return 0; if (v.Line != null && MathF.Abs(v.Turn) < 0.6f) return n - 1; /* buses keep to the kerb */ if (v.Turn < -0.6f && Lanes.Pocket(e, v.Way)) return -1; if (n <= 1) return 0; bool bus = v.Kind == VehicleKind.Bus || v.Urgent; if (bus && open < n) return n - 1;
        if (v.Turn > 0.6f) return n - 1; if (v.Turn < -0.6f) return 0; if (Junctions.Ring(e)) return v.I + 2 < v.T.Edges.Length && _c.Net.Edges.TryGetValue(v.T.Edges[v.I + 1], out var f) && Junctions.Ring(f) ? 0 : n - 1;
        if (v.Kind == VehicleKind.SemiTruck) return open - 1; int best = v.P.Seed % open, load = 99; for (int i = 0; i < open; i++) { int c = Queue(e.Id, v.Way, i).Count * 2 + (i == best ? 0 : 1); if (c < load) { load = c; best = i; } } return best;
    }
    /// <summary>Moves over one lane when there is room beside us. Nobody squeezes in.</summary>
    void Shift(Car v, RoadEdge e, int want)
    {
        float left = e.Length - CutOut(e, v.Way) - v.S; int to = v.Lane + Math.Sign(want - v.Lane); if (to == -1 && left > Lanes.PocketLength + Lanes.Taper - v.Len * 0.5f) return; if (to == -1 && v.Lane == 0 && left < 4) return;
        var l = On(e.Id).At(v.Way, to); int i = 0; while (i < l.Count && l[i].S < v.S) i++; if (i < l.Count && l[i].Tail - v.Nose < Gap + v.V * 0.3f) return; if (i > 0 && v.Tail - l[i - 1].Nose < Gap + l[i - 1].V * 0.6f) return;
        var own = On(e.Id).At(v.Way, v.Lane); own.Remove(v); l.Insert(i, v); v.Lane = to; v.Lights |= want > v.Lane ? CarLights.Right : CarLights.Left;
    }

    // ------------------------------------------------------------ junctions

    /// <summary>Somebody on this road is crawling or standing.</summary>
    bool Slow(RoadEdge e, int way) { for (int ln = 0; ln < e.T.Lanes(way); ln++) foreach (var c in Queue(e.Id, way, ln)) if (c.V < 2.5f) return true; return false; }
    /// <summary>Metres that are empty right now at the start of a lane.</summary>
    float EmptyIn(RoadEdge f, int way, int lane) { var l = Queue(f.Id, way, lane); return (l.Count > 0 ? l[0].Tail : f.Length) - CutIn(f, way); }
    /// <summary>Metres that will be left in a lane once everybody moving in it has closed up behind whoever stands still. A car that is driving away is no reason to wait: we follow it out.</summary>
    float RoomIn(RoadEdge f, int way, int lane, RoadNode n, Car me)
    {
        var l = Queue(f.Id, way, lane); float free = f.Length - CutOut(f, way) - CutIn(f, way); foreach (var c in l) { if (c.V < 1) { free = c.Tail - CutIn(f, way) - (f.Length - CutOut(f, way) - CutIn(f, way) - free); break; } if (!Junctions.Ring(f) || c.V < 2.5f) free -= c.Len + Gap + 1; } foreach (var o in InNode(n.Id)) if (o != me && o.To >= 0 && n.Legs[o.To].E == f && o.NextLane == lane && (!Junctions.Ring(f) || o.V < 2.5f)) free -= o.Len + Gap + 1; return free;
    }
    int LaneInto(RoadEdge f, int way, Car v)
    {
        int n = f.T.Lanes(way), open = v.Kind == VehicleKind.Bus || v.Urgent ? n : f.CarLanes(way); if (v.Line is { Kind: TransitKind.Streetcar } || n <= 1) return 0; if (v.Turn > 0.6f) return open - 1; if (v.Turn < -0.6f) return 0; return Math.Clamp(v.Lane, 0, open - 1);
    }

    bool MayGo(Car v, RoadEdge e, RoadNode n, float line, float dt)
    {
        int leg = LegOf(n, e, v.Way == 1); if (leg < 0) return true; int next = v.I + 1 < v.T.Edges.Length ? v.I + 1 : 0; var f = _c.Net.Edges.GetValueOrDefault(v.T.Edges[next]); if (f == null) return true; int w2 = v.T.Dirs[next], outLeg = LegOf(n, f, w2 == 0);
        if (_onCross.Contains((n.Id, leg)) || _onCross.Contains((n.Id, outLeg))) return v.Urgent || v.Wait > 16;
        if (n.Shape is JunctionShape.Through or JunctionShape.Bend or JunctionShape.Taper) return RoomIn(f, w2, LaneInto(f, w2, v), n, v) > v.Len * 0.5f + 0.5f && EmptyIn(f, w2, LaneInto(f, w2, v)) > v.Len * 0.5f + 0.5f - Math.Max(0, line - 1);
        bool ring = Junctions.Ring(e), toRing = Junctions.Ring(f); int lane = LaneInto(f, w2, v); float room = RoomIn(f, w2, lane, n, v);
        // Never enter without room to leave. A roundabout keeps one more car's length free, so it can always turn.
        if (room < v.Len + Gap + (toRing && !ring && Slow(f, w2) ? v.Len + 5 : 0.4f)) { if (ring && !toRing && v.Wait > 14) RoundAgain(v, n); return false; }
        if (v.Urgent) return !InNode(n.Id).Any(o => o.From != leg && Conflict(v, e, n, f, w2, lane, o));
        bool signals = n.Control == NodeControl.Signals, left = v.Turn < -0.6f, onRed = false, arrow = false; bool coarse = _on.TryGetValue(e.Id, out var here) && here.Coarse;
        if (signals)
        {
            int st = SignalPhase.State(n, leg), ar = left ? SignalPhase.Arrow(n, leg) : 2; bool late = line > v.V * v.V / 7f; arrow = ar == 0 || ar == 1 && !late; bool go = arrow || st == 0 || st == 1 && !late || line <= -0.5f;
            if (!go)
            {
                // Right on red: a full stop first, then whenever nothing is coming.
                if (v.Turn < 0.6f || v.Line != null || v.Len > 9) return false; if (!v.Stopped) { if (line < 2.4f && v.V < 0.5f) { v.Hold += dt; if (v.Hold > 0.8f) { v.Stopped = true; v.Hold = 0; } } return false; } onRed = true;
            }
        }
        else if ((n.Control is NodeControl.Stop or NodeControl.RightOnly && n.Legs[leg].Stop || n.Control == NodeControl.AllStop) && !v.Stopped) { if (line < 2.4f && v.V < 0.5f) { v.Hold += dt; if (v.Hold > 0.5f) { v.Stopped = true; v.Hold = 0; } } return false; }
        if (line > 16) return true;
        if (coarse) { foreach (var o in InNode(n.Id)) if (o.From != leg && !(o.To != outLeg && (MathF.Abs(v.Turn) < 0.6f && MathF.Abs(o.Turn) < 0.6f && n.Legs[leg].Dir(0).Dot(n.Legs[o.From].Dir(0)) < -0.6f || v.Turn > 0.6f && o.Turn > 0.6f))) return false; return true; } // from far away it is enough that nobody drives through anybody
        foreach (var o in InNode(n.Id)) if (o.From != leg && Conflict(v, e, n, f, w2, lane, o)) return false; if (left && InNode(n.Id).Any(o => o.From == leg && o.Creep)) return false;
        bool gives = signals ? left && !arrow || onRed : n.Control == NodeControl.RightOnly ? leg != n.MainA && leg != n.MainB : n.Control == NodeControl.Stop ? n.Legs[leg].Stop : n.Control == NodeControl.None && Junctions.Yields(n, leg); if (n.Control == NodeControl.Stop && !gives && v.Turn < -0.6f) gives = true; if (!gives || v.Wait > 22 && !onRed) return true; if (!Clear(n, leg, signals, onRed)) { if (!signals || !left || onRed || v.Line != null || line > 1.2f || v.Len > 9) return false; v.Creep = true; } return true;
    }

    /// <summary>Nobody close who has priority: the other road, or whoever comes the other way when turning left.</summary>
    bool Clear(RoadNode n, int leg, bool signals, bool onRed)
    {
        var mine = -n.Legs[leg].Dir(0); for (int i = 0; i < n.Legs.Length; i++)
        {
            var o = n.Legs[i]; if (i == leg || !o.CanArrive) continue; bool facing = mine.Dot(o.Dir(0)) > 0.6f; if (signals ? onRed ? SignalPhase.State(n, i) == 2 && SignalPhase.Arrow(n, i) == 2 : !facing || SignalPhase.State(n, i) != 0 : n.Control == NodeControl.RightOnly ? i != n.MainA && i != n.MainB || n.Half(i, false) != n.Half(leg, false) : n.Control == NodeControl.Stop ? o.Stop || !n.Legs[leg].Stop && !facing : Junctions.Yields(n, i)) continue; var x = o.E; int w = o.Way; float end = x.Length - CutOut(x, w);
            for (int q = -1; q < x.T.Lanes(w); q++) { var xs = Queue(x.Id, w, q); if (xs.Count == 0) continue; var c = xs[^1]; if (signals && !onRed && c.Turn < -0.6f) continue; float far = end - c.Nose; if (c.V > 1 && far < c.V * (signals ? 3.2f : 2.6f) + 3 || far < 3 && c.V > 0.3f) return false; }
        }
        return true;
    }

    bool Conflict(Car v, RoadEdge e, RoadNode n, RoadEdge f, int w2, int lane, Car o)
    {
        var a = Place(e, v.Way, e.Length - CutOut(e, v.Way), v.Lat, out var da); var d = Place(f, w2, CutIn(f, w2), Side(f, w2, lane, CutIn(f, w2)), out var dd); Curve(a, da, d, dd, out var b, out var c); float t0 = Math.Max(0, (o.U - o.Len * 0.5f) / Math.Max(0.1f, o.L)), t1 = o.Creep ? Math.Clamp((o.HoldU + o.Len * 0.5f) / Math.Max(0.1f, o.L), t0, 1) : 1, near = 2.4f + (Wide(v) + Wide(o)) * 0.5f; near *= near;
        for (int i = 0; i <= 8; i++) { var p = Bez(a, b, c, d, i / 8f); for (int j = 0; j <= 6; j++) if (p.DistanceSquaredTo(Bez(o.A, o.B, o.C, o.D, Mathf.Lerp(t0, t1, j / 6f))) < near) return true; } return false; static float Wide(Car q) => q.Len > 7 ? 1.2f : 0;
    }

    /// <summary>The exit is full: go around once more instead of blocking the circle.</summary>
    void RoundAgain(Car v, RoadNode n)
    {
        var es = new List<int>(v.T.Edges.Take(v.I + 1)); var ds = new List<byte>(v.T.Dirs.Take(v.I + 1)); var at = n; for (int k = 0; k < 12; k++) { var o = at.Edges.FirstOrDefault(x => Junctions.Ring(x) && x.A == at); if (o == null) return; es.Add(o.Id); ds.Add(0); at = o.B; if (at == n) break; } if (at != n) return;
        es.AddRange(v.T.Edges.Skip(v.I + 1)); ds.AddRange(v.T.Dirs.Skip(v.I + 1)); var t = v.T; v.T = new Trip { From = t.From, To = t.To, Wealth = t.Wealth, Mode = t.Mode, Purpose = t.Purpose, Back = t.Back, Weight = t.Weight, Meters = t.Meters, Seconds = t.Seconds, Edges = es.ToArray(), Dirs = ds.ToArray() }; v.Wait = 0; v.Turn = TurnAhead(v); v.Want = v.Lane;
    }

    bool Enter(Car v, RoadEdge e, RoadNode n)
    {
        int next = v.I + 1 < v.T.Edges.Length ? v.I + 1 : 0; var f = _c.Net.Edges.GetValueOrDefault(v.T.Edges[next]); if (f == null) { v.Gone = true; Quit(v); return true; } int w2 = v.T.Dirs[next];
        if (v.Line is { Kind: TransitKind.Streetcar } && f == e) { Quit(v); v.I = next; float s = Math.Max(CutIn(f, w2) + v.Len * 0.5f, f.Length - v.S); v.Lat = Side(f, w2, 0, s); Join(v, f, w2, 0, s, true); v.Want = 0; v.Turn = TurnAhead(v); v.Trail.Clear(); return true; } // end of the line: the same car, the other way round
        v.NextLane = LaneInto(f, w2, v); float in2 = CutIn(f, w2); var a = Place(e, v.Way, e.Length - CutOut(e, v.Way), v.Lat, out var da); var d = Place(f, w2, in2, Side(f, w2, v.NextLane, in2), out var dd); if (a.DistanceTo(d) < 0.7f && EmptyIn(f, w2, v.NextLane) < v.Len * 0.5f + 1) return false;
        Quit(v); Bend(v, a, da, d, dd); if (v.Creep) v.HoldU = MiddleOf(v, da); v.Node = n; v.From = LegOf(n, e, v.Way == 1); v.To = LegOf(n, f, w2 == 0); v.Stopped = false; v.Hold = 0; v.Wait = 0; v.Crossing = true; if (v.L < v.Len) v.Creep = false; if (!_inside.TryGetValue(n.Id, out var l)) _inside[n.Id] = l = new(); l.Add(v); if (v.L < 0.7f) { l.Remove(v); Leave(v, f, w2, next); } return true;
    }
    /// <summary>How far a car turning left may roll before its nose is in the way of the oncoming lanes.</summary>
    static float MiddleOf(Car v, Vector3 da) { var r = new Vector3(-da.Z, 0, da.X); var o = v.A - r * v.Lat; for (int i = 1; i <= 16; i++) { float t = i / 16f; if ((Bez(v.A, v.B, v.C, v.D, t) - o).Dot(r) < 0.9f) return Math.Max(0.1f, (i - 1) / 16f * v.L - v.Len * 0.5f); } return v.L * 0.3f; }
    /// <summary>Out of the junction and into line. Waits at the edge of it as long as there is no space.</summary>
    bool Leave(Car v, RoadEdge f, int w2, int next)
    {
        float s = CutIn(f, w2) + 0.02f; var l = On(f.Id).At(w2, v.NextLane); if (l.Count > 0 && l[0].Tail < s + v.Len * 0.5f + 0.6f) return false; l.Insert(0, v); On(f.Id).Count++; v.Crossing = false; v.I = next; v.S = s; v.Lane = v.NextLane; v.Lat = Side(f, w2, v.Lane, s); v.Want = PickLane(v, f); v.Moved = _tick; return true;
    }

    void StepCrossing(Car v, float dt)
    {
        int next = v.I + 1 < v.T.Edges.Length ? v.I + 1 : 0; var f = _c.Net.Edges.GetValueOrDefault(v.T.Edges[next]); if (f == null) { v.Gone = true; return; } v.Lights = v.Urgent ? CarLights.Beacon : CarLights.None; int w2 = v.T.Dirs[next]; float v0 = MathF.Abs(v.Turn) > 0.45f ? Math.Min(TurnSpeed(v.L / MathF.Abs(v.Turn), Junctions.Ring(f) || Junctions.Ring(_c.Net.Edges.GetValueOrDefault(v.Edge) ?? f)), f.T.SpeedKmh / 3.6f) : f.T.SpeedKmh / 3.6f * 0.9f, gap = 1e9f, lv = 0;
        if (v.Creep)
        {
            // In the middle, wheels straight, until there is a gap or the light changes and the others stop.
            bool gone = SignalPhase.State(v.Node, v.From) != 0; if ((gone || Clear(v.Node, v.From, true, false)) && RoomIn(f, w2, v.NextLane, v.Node, v) > v.Len + 1 && !InNode(v.Node.Id).Any(o => o != v && !o.Creep && o.From != v.From && Conflict(v, _c.Net.Edges[v.Edge], v.Node, f, w2, v.NextLane, o))) v.Creep = false; else { gap = Math.Max(0.05f, v.HoldU - v.U + 0.7f); v.Lights |= CarLights.Left; }
        }
        // People on the crosswalk ahead come first.
        if (_onCross.Count > 0 && v.To >= 0 && v.To < v.Node.Legs.Length && _onCross.Contains((v.Node.Id, v.To))) { var x = v.Node.Legs[v.To]; float at = v.L - (x.Cut - x.CrossS) - 2.0f - v.Len * 0.5f - v.U; if (at > -0.8f) gap = Math.Min(gap, Math.Max(0.05f, at) + 0.7f); } if (v.Line is { Kind: TransitKind.Streetcar }) v0 = Math.Min(v0, 6);
        var ls = Queue(f.Id, w2, v.NextLane); if (ls.Count > 0) { float g1 = v.L - v.U + ls[0].Tail - CutIn(f, w2) - v.Len * 0.5f; if (g1 < gap) { gap = g1; lv = ls[0].V; } }
        for (int o = -1; o <= 1; o += 2) { int ln = v.NextLane + o; if (ln < -1 || ln > 6) continue; var q0 = Queue(f.Id, w2, ln); if (q0.Count == 0 || !q0[0].Between || MathF.Abs(q0[0].Lat - Side(f, w2, v.NextLane, q0[0].S)) > 2.2f) continue; float g1 = v.L - v.U + q0[0].Tail - CutIn(f, w2) - v.Len * 0.5f; if (g1 < gap) { gap = Math.Max(0.05f, g1); lv = q0[0].V; } }
        // Behind anyone who leaves by the same lane and is nearer to it, wherever they came from.
        foreach (var o in InNode(v.Node.Id)) if (o != v && o.To == v.To && o.NextLane == v.NextLane && (o.L - o.U < v.L - v.U || o.L - o.U == v.L - v.U && o.P.Seed < v.P.Seed)) { float g = v.L - v.U - (o.L - o.U) - (o.Len + v.Len) * 0.5f; if (g < gap) { gap = g; lv = o.V; } }
        // Behind whoever came in from the same road just before, for as long as they stand in our way.
        foreach (var o in InNode(v.Node.Id)) if (o != v && o.From == v.From && o.U > v.U && !(o.To == v.To && o.NextLane == v.NextLane) && o.Pos.DistanceSquaredTo(v.Pos) < 400) { float near = (VehicleRenderer.Info(o.Kind).Width + VehicleRenderer.Info(v.Kind).Width) * 0.5f + 0.35f, back = o.Len * 0.5f - 0.8f; near *= near; var tail = o.Pos - o.Dir * back; for (int i = 1; i <= 8; i++) { float u = v.U + v.Len * 0.5f + i * 1.3f; if (u > v.L) break; var p = Bez(v.A, v.B, v.C, v.D, u / v.L); if (p.DistanceSquaredTo(tail) > near && p.DistanceSquaredTo(o.Pos) > near) continue; float g = i * 1.3f - 0.9f; if (g < gap) { gap = Math.Max(0.05f, g); lv = o.V; } break; } }
        float s = 1.4f + v.V + v.V * (v.V - lv) / 4.9f, a = Math.Clamp(2.4f * (1 - MathF.Pow(v.V / v0, 4) - (gap < 60 ? MathF.Pow(s / Math.Max(gap, 0.3f), 2) : 0)), -7, 2.4f); v.V = Math.Max(0, v.V + a * dt); float ds = Math.Min(v.V * dt, Math.Max(0, gap - 0.7f)); if (ds < v.V * dt) v.V = ds / Math.Max(dt, 1e-3f); v.U += ds; v.Odo += ds; if (MathF.Abs(v.Turn) > 0.45f) v.Lights |= v.Turn > 0 ? CarLights.Right : CarLights.Left; if (ds < 0.005f) v.Lights |= CarLights.Brake;
        if (v.U >= v.L) { v.U = v.L; if (Leave(v, f, w2, next)) return; v.V = 0; } float t = v.U / v.L; var pd = v.Dir; v.Pos = Bez(v.A, v.B, v.C, v.D, t); var q = Bez(v.A, v.B, v.C, v.D, Math.Min(1, t + 0.04f)) - Bez(v.A, v.B, v.C, v.D, Math.Max(0, t - 0.04f)); if (q.LengthSquared() > 1e-6f) v.Dir = q.Normalized(); SteerFrom(v, pd, ds, dt); if (v.Line != null) Track(v);
    }

    // ------------------------------------------------------------ streetcars

    /// <summary>Streetcars drive among the cars, but keep to their rails and call at every stop.</summary>
    void Tram(Car v, RoadEdge e, float dt, ref float room, ref float lv)
    {
        v.Doors = 0; foreach (var stop in v.Line.Stops) { if (stop.Track != e) continue; float at = v.Way == 0 ? stop.S : e.Length - stop.S, g = at - v.S; if (v.Line.Kind == TransitKind.Bus && !v.Line.CallsAt(stop, v.Way)) continue; if (g < -1.2f || g > 40 || v.Call == stop.Id) continue; if (g + 0.9f < room) { room = Math.Max(0.1f, g + 0.9f); lv = 0; } if (g < 1.3f && v.V < 0.3f) { v.Hold += dt; v.Doors = Math.Clamp(Math.Min(v.Hold, 9 - v.Hold) / 1.8f, 0, 1); if (v.Hold > 9) { v.Hold = 0; v.Call = stop.Id; v.Wait = 0; } } return; }
    }
    static void Track(Car v) { if (v.Trail.Count == 0 || v.Odo - v.Trail[^1].at > 0.6f) { v.Trail.Add((v.Pos, v.Dir, v.Odo)); if (v.Trail.Count > 70) v.Trail.RemoveAt(0); } }
    /// <summary>Where the part of a long vehicle is that runs this far behind its front section.</summary>
    static (Vector3 p, Vector3 d) Behind(Car v, float back)
    {
        float at = v.Odo - back; for (int i = v.Trail.Count - 1; i > 0; i--) if (v.Trail[i - 1].at <= at) { var a = v.Trail[i - 1]; var b = v.Trail[i]; float t = Math.Clamp((at - a.at) / Math.Max(0.01f, b.at - a.at), 0, 1); return (a.p.Lerp(b.p, t), a.d.Lerp(b.d, t).Normalized()); }
        var q = v.Trail.Count > 0 ? v.Trail[0] : (v.Pos, v.Dir, v.Odo); return (q.Item1 - q.Item2 * (q.Item3 - at), q.Item2);
    }
}
