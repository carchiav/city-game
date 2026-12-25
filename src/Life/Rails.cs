using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Trains and subways run to their timetable, so wherever you look they are where they should be. Streetcars keep to it out of sight and drive in traffic when you are near.</summary>
public partial class Life
{
    RailRenderer _rr; RailCar[] _ri = new RailCar[64]; int _rn; double _rails; readonly List<City.LevelCrossing> _gates = new(); readonly Dictionary<TransitLine, Trip> _tour = new(); readonly List<Node3D> _arms = new(); int _armsFor = -1; Mesh _armMesh;
    public readonly List<(TransitLine l, int unit, Vector3 p)> Trains = new();
    static readonly RailKind[] Consist = { RailKind.TrainEngine, RailKind.TrainCoach, RailKind.TrainCoach, RailKind.TrainTail }, Subway = { RailKind.SubwayHead, RailKind.SubwayMid, RailKind.SubwayMid, RailKind.SubwayTail };
    /// <summary>Subway cars this frame. They run in tunnels, so only TunnelView draws them, and only when it matters.</summary>
    public readonly List<RailCar> Below = new();

    void StepRails(float move, Vector2 at, float reach, Vector3 cam)
    {
        _rails += move; int n = 0; Trains.Clear(); Below.Clear(); foreach (var x in _gates) x.Train = false;
        foreach (var l in _c.Lines)
        {
            if (l.Kind is TransitKind.Streetcar or TransitKind.Bus || l.Vehicles == 0 || l.Way.Count == 0) continue; bool deep = l.Kind == TransitKind.Subway; var set = deep ? Subway : Consist; float gap = (deep ? RailSizes.SubwayGap : RailSizes.TrainGap) / 2, up = deep ? 0 : RailSizes.RailTop, len = set.Sum(k => RailSizes.Length[(int)k]);
            for (int u = 0; u < l.Vehicles; u++)
            {
                var (where, v, doors, stop) = l.Place((float)((_rails + u * (double)l.Headway) % l.Trip)); if (!Spot(l, where, 0, gap, up, out var mid, out _)) continue; if (Flat(mid).DistanceTo(at) > reach * 4 + 900) continue; Trains.Add((l, u, mid)); int first = Below.Count; float off = len / 2, load = Math.Clamp(l.Riders / Math.Max(1, l.Vehicles * 900f), 0.06f, 0.95f);
                if (!deep) foreach (var x in _gates) if (Flat(mid).DistanceTo(x.P) < len / 2 + 30 + v * 5) x.Train = true;
                for (int i = 0; i < set.Length; i++) { float L = RailSizes.Length[(int)set[i]]; off -= L / 2; if (Spot(l, where, off, gap, up, out var p, out var d)) { var car = new RailCar { Pos = p, Dir = d, Kind = set[i], Paint = l.Paint, Doors = doors, DoorSide = 1, Full = load }; if (deep) Below.Add(car); else { if (n >= _ri.Length) Array.Resize(ref _ri, n * 2); _ri[n++] = car; } } off -= L / 2; }
                if (deep && Below.Count > first) AtPlatform(l, stop, doors, Below[first].Dir, first);
            }
        }
        foreach (var v in Cars) if (v.Line is { Kind: TransitKind.Streetcar }) { Sections(v); for (int i = 0; i < 3; i++) { var k = (RailKind)((int)RailKind.TramHead + i); var (p, d) = _parts[i]; if (n >= _ri.Length) Array.Resize(ref _ri, n * 2); _ri[n++] = new RailCar { Pos = p + Vector3.Up * 0.02f, Dir = d, Kind = k, Paint = v.Line.Paint, Doors = v.Doors, DoorSide = 1, Full = Math.Clamp(v.Line.Riders / Math.Max(1, v.Line.Vehicles * 700f), 0.08f, 0.95f) }; } }
        _rn = n; _rr?.SetFrame(_ri.AsSpan(0, n), cam);
    }

    /// <summary>A point on the track some metres ahead of (or behind) the middle of the train. At the end of the line the track goes on; the train doesn't fold back over itself.</summary>
    bool Spot(TransitLine l, float at, float ahead, float gap, float up, out Vector3 p, out Vector3 dir)
    {
        p = dir = default; if (!City.Along(l, at, out var e, out byte d, out float s)) return false; int i = 0; { int lo = 0, hi = l.At.Count - 1; float q = Mathf.PosMod(at, l.Length); while (lo < hi) { int m = (lo + hi + 1) / 2; if (l.At[m] <= q) lo = m; else hi = m - 1; } i = lo; } float left = MathF.Abs(ahead); bool fwd = ahead >= 0; float extra = 0;
        for (int guard = 0; guard < 40; guard++)
        {
            float room = (d == 0) == fwd ? e.Length - s : s; if (left <= room) { s += ((d == 0) == fwd ? 1 : -1) * left; break; } left -= room; var n = (d == 0) == fwd ? e.B : e.A; int j = i + (fwd ? 1 : -1); RoadEdge nx = null; byte nd = 0; if (j >= 0 && j < l.Way.Count && l.Way[j].e != e && (l.Way[j].e.A == n || l.Way[j].e.B == n)) { nx = l.Way[j].e; nd = l.Way[j].d; i = j; }
            else { var t = (d == 0) == fwd ? e.C.Dir(e.Length) : -e.C.Dir(0); float best = 0.9f; foreach (var o in n.Edges) { if (o == e || o.T != e.T) continue; var od = o.A == n ? o.C.Dir(0) : -o.C.Dir(o.Length); if (od.Dot(t) > best) { best = od.Dot(t); nx = o; nd = (byte)((o.A == n) == fwd ? 0 : 1); } } i = -9; }
            if (nx == null) { s = (d == 0) == fwd ? e.Length : 0; extra = left; break; } e = nx; d = nd; s = (d == 0) == fwd ? 0 : e.Length;
        }
        p = Place(e, d, d == 0 ? s : e.Length - s, gap, out dir) + Vector3.Up * up + dir * (fwd ? extra : -extra); return true;
    }

    // ------------------------------------------------------------ level crossings

    void StepGates(float dt, Vector2 at, float reach)
    {
        if (_c.Rail.Edges.Count == 0) { _gates.Clear(); if (_arms.Count > 0) ClearArms(); return; } _gates.Clear(); foreach (var x in _c.Crossings) if (x.P.DistanceTo(at) < reach * 1.3f) _gates.Add(x); int key = _c.RailVersion * 7919 + _c.RoadsVersion; if (key != _armsFor) { _armsFor = key; ClearArms(); foreach (var x in _c.Crossings) Arms(x); }
        foreach (var x in _c.Crossings) x.Gate = Mathf.MoveToward(x.Gate, x.Train ? 1 : 0, dt * (x.Train ? 0.45f : 0.3f)); for (int i = 0; i < _arms.Count; i++) { var x = _c.Crossings[i / 2]; _arms[i].Rotation = new Vector3(0, _arms[i].Rotation.Y, (1 - x.Gate) * 1.45f); }
    }
    void ClearArms() { foreach (var a in _arms) a.GetParent()?.QueueFree(); _arms.Clear(); }
    /// <summary>A post with a striped arm on each side of the tracks, on the right-hand side of arriving traffic.</summary>
    void Arms(City.LevelCrossing x)
    {
        for (int k = 0; k < 2; k++)
        {
            int way = k; float s = way == 0 ? x.S : x.Road.Length - x.S, half = 6.5f / Math.Max(0.6f, MathF.Abs(x.Track.C.Dir(x.TrackS).Cross(x.Road.C.Dir(x.S)))); var p = Place(x.Road, way, s - half, x.Road.T.Asphalt + 0.7f, out var d); var post = new Node3D { Position = p }; AddChild(post); float reach = x.Road.T.OneWay ? x.Road.T.Asphalt * 2 : x.Road.T.Asphalt + (x.Road.T.Divided ? -1.8f : 0.4f); var mat = new StandardMaterial3D { AlbedoColor = new Color(0.86f, 0.86f, 0.84f), Roughness = 0.6f }; var red = new StandardMaterial3D { AlbedoColor = new Color(0.68f, 0.05f, 0.05f), Roughness = 0.6f };
            void Part(Node3D to, Vector3 c, Vector3 size, Material m) => to.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size }, Position = c, MaterialOverride = m, VisibilityRangeEnd = 500 }); Part(post, new(0, 1.3f, 0), new(0.14f, 2.6f, 0.14f), mat); Part(post, new(0, 0.55f, 0), new(0.42f, 1.1f, 0.42f), new StandardMaterial3D { AlbedoColor = new Color(0.5f, 0.52f, 0.54f) }); Part(post, new(0, 2.4f, 0), new(0.9f, 0.16f, 0.05f), mat);
            // The arm lies along the post's own x axis, pointing to the middle of the road, and swings up around the post.
            var left = new Vector3(d.Z, 0, -d.X); var arm = new Node3D { Position = new(0, 1.05f, 0), Rotation = new Vector3(0, MathF.Atan2(-left.Z, left.X), 1.45f) }; post.AddChild(arm); for (int i = 0; i * 0.8f < reach; i++) Part(arm, new(0.4f + i * 0.8f, 0, 0), new(0.8f, 0.11f, 0.05f), i % 2 == 0 ? red : mat); _arms.Add(arm);
        }
    }

    // ------------------------------------------------------------ streetcars near the camera

    /// <summary>Lines changed: whoever is on a street the line still uses goes on from there. Whoever is on another one drives on the old way until the two meet.</summary>
    void DropOldLines()
    {
        foreach (var v in Cars) if (v.Line != null)
        {
            var now = _c.Lines.Contains(v.Line) ? v.Line : _c.Lines.FirstOrDefault(l => l.Kind == v.Line.Kind && l.Mine != null && l.Mine == v.Line.Mine); int n = now?.Road.Count ?? 0, m = v.T.Edges.Length, at = -1; if (n == 0 || v.I >= m) { Quit(v); v.Gone = true; continue; }
            var tour = TourOf(now); v.Line = now; if (v.T == tour) continue; int next = (v.I + 1) % m; bool busy = v.Crossing || v.Loop != null, meet = false; int from = Math.Min(v.I, n - 1);
            for (int k = 0; k < n && at < 0; k++) { int i = (from + k) % n; if (tour.Edges[i] == v.T.Edges[v.I] && tour.Dirs[i] == v.T.Dirs[v.I] && (!busy || tour.Edges[(i + 1) % n] == v.T.Edges[next] && tour.Dirs[(i + 1) % n] == v.T.Dirs[next])) at = i; }
            if (at >= 0) { v.T = tour; v.I = at; if (!busy) v.Turn = TurnAhead(v); continue; }
            for (int k = 1; k <= m && !meet; k++) { int i = (v.I + k) % m; if (!_c.Net.Edges.ContainsKey(v.T.Edges[i])) break; for (int q = 0; q < n && !meet; q++) meet = tour.Edges[q] == v.T.Edges[i] && tour.Dirs[q] == v.T.Dirs[i]; } if (!meet) { Quit(v); v.Gone = true; }
        }
        foreach (var l in _tour.Keys.Where(l => !_c.Lines.Contains(l)).ToList()) _tour.Remove(l);
    }
    Trip TourOf(TransitLine l) { if (!_tour.TryGetValue(l, out var t)) _tour[l] = t = new Trip { Mode = Mode.Bus, Purpose = Purpose.Work, Edges = l.Road.Select(w => w.e.Id).ToArray(), Dirs = l.Road.Select(w => w.d).ToArray(), Weight = 1 }; return t; }
    void SpawnTrams(Vector2 at, float reach)
    {
        foreach (var l in _c.Lines)
        {
            if (l.Kind is not (TransitKind.Streetcar or TransitKind.Bus) || l.Vehicles == 0 || l.Way.Count == 0 || l.Road.Count == 0) continue; bool bus = l.Kind == TransitKind.Bus; for (int u = 0; u < l.Vehicles; u++)
            {
                if (Cars.Any(v => v.Line == l && v.Unit == u)) continue; float where = l.Place((float)((_rails + u * (double)l.Headway) % l.Trip)).at; if (!City.Along(l, where, out var e, out byte d, out float s) || !_c.Net.Edges.ContainsKey(e.Id)) continue; if (e.C.At(s).DistanceTo(at) > reach) continue;
                var t = TourOf(l); int i = l.At.FindLastIndex(a => a <= Mathf.PosMod(where, l.Length)); if (i < 0) continue; i = l.RoadOf[i]; var driver = Anyone(l.Id * 31 + u); if (driver == null) return;
                float ts = d == 0 ? s : e.Length - s; var v = new Car { P = driver, T = t, Kind = VehicleKind.Bus, Len = bus ? VehicleRenderer.Info(VehicleKind.Bus).Length : 30, Paint = l.Paint, Line = l, Unit = u, I = i, Odo = 100 }; ts = Math.Clamp(ts, CutIn(e, d) + 2, Math.Max(CutIn(e, d) + 2, e.Length - CutOut(e, d) - 16)); if (Turning(v, e, 1) is { } to) ts = Math.Min(ts, to.S0 - 0.5f); if (Turning(v, e, -1) is { } back) ts = Math.Max(ts, back.S1); v.Turn = TurnAhead(v); int ln = bus ? Math.Max(0, PickLane(v, e)) : 0; v.Want = ln; if (!Vacant(v, e, d, ln, ts) || !Join(v, e, d, ln, ts)) continue; v.Lat = Side(e, d, ln, ts); v.Pos = Place(e, d, ts, v.Lat, out v.Dir); Cars.Add(v);
            }
        }
    }
    Person Anyone(int seed) { var hs = _c.Traffic.Trips; for (int i = 0; i < 60 && hs.Count > 0; i++) { var x = hs[(seed * 31 + i * 17) % hs.Count]; if (x.Purpose == Purpose.Freight) continue; if (_c.Buildings.TryGetValue(x.Back ? x.To : x.From, out var h) && h.IsHome && h.Count > 0) return People.Of(_c, h, seed % h.Count); } return null; }
}
