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
                var (where, v, doors, stop) = l.Place((float)((_rails + u * (double)l.Headway) % l.Trip)); if (!Spot(l, where, 0, gap, up, out var mid, out _)) continue; float away = Flat(mid).DistanceTo(at); if (!OnDuty(l, u, away < Math.Max(reach * 1.5f, 900)) || away > reach * 4 + 900) continue; Trains.Add((l, u, mid)); int first = Below.Count; float off = len / 2, load = Math.Clamp(l.Riders / Math.Max(1, l.Vehicles * 900f), 0.06f, 0.95f);
                if (!deep && _gates.Count > 0) { if (OldTracks) { foreach (var x in _gates) if (Flat(mid).DistanceTo(x.P) < len / 2 + 30 + v * 5) x.Train = true; } else Warn(l, (float)((_rails + u * (double)l.Headway) % l.Trip), Flat(mid), len / 2, gap); }
                for (int i = 0; i < set.Length; i++) { float L = RailSizes.Length[(int)set[i]]; off -= L / 2; if (Spot(l, where, off, gap, up, out var p, out var d)) { var car = new RailCar { Pos = p, Dir = d, Kind = set[i], Paint = l.Paint, Doors = doors, DoorSide = 1, Full = load }; if (deep) Below.Add(car); else { if (n >= _ri.Length) Array.Resize(ref _ri, n * 2); _ri[n++] = car; } } off -= L / 2; }
                if (deep && Below.Count > first) AtPlatform(l, stop, doors, Below[first].Dir, first);
            }
        }
        foreach (var v in Cars) if (v.Line is { Kind: TransitKind.Streetcar }) { Sections(v); for (int i = 0; i < 3; i++) { var k = (RailKind)((int)RailKind.TramHead + i); var (p, d) = _parts[i]; if (n >= _ri.Length) Array.Resize(ref _ri, n * 2); _ri[n++] = new RailCar { Pos = p + Vector3.Up * 0.02f, Dir = d, Kind = k, Paint = v.Line.Paint, Doors = v.Doors, DoorSide = 1, Full = Math.Clamp(v.Line.Riders / Math.Max(1, v.Line.Vehicles * 700f), 0.08f, 0.95f) }; } }
        _rn = n; _rr?.SetFrame(_ri.AsSpan(0, n), cam);
    }

    /// <summary>For tests: gates and cars at the tracks as up to 7.2.</summary>
    public static bool OldTracks;
    /// <summary>Closes the gates that this train reaches within the next seconds, or stands on. Not those it has left behind, and not those in front of a platform where it still stands.</summary>
    void Warn(TransitLine l, float t, Vector2 now, float half, float gap)
    {
        Vector2 a = now, b = now; bool far = true; for (int k = 0; k < 3; k++)
        {
            if (k > 0) { a = b; if (!Spot(l, l.Place(t + k * 3.5f).at, 0, gap, 0, out var next, out _)) return; b = Flat(next); if (a.DistanceSquaredTo(b) < 0.01f) continue; }
            foreach (var x in _gates) { if (x.Train) continue; var d = b - a; float q = d.LengthSquared(); if (x.P.DistanceTo(q < 0.01f ? a : a + d * Math.Clamp((x.P - a).Dot(d) / q, 0, 1)) < half + 6 && l.Way.Any(w => x.Has(w.e))) x.Train = true; }
        }
    }
    /// <summary>Cars don't stop on the tracks: before them, until there is room behind them, and until the light just behind them stays green for long enough. at: where the tracks cross.</summary>
    bool OffTracks(Car v, RoadEdge e, City.LevelCrossing x, float at, float line, bool last, float dt)
    {
        if (OldTracks || v.Urgent || v.Wait > 90) return false; float clear = at + x.Behind + v.Len, stand = ComesToStand(v, e); if (stand < clear && stand > at - x.Before) return true; if (last) return false;
        var n = v.Way == 0 ? e.B : e.A; if (n.Legs.Length <= 2 && n.Control == NodeControl.None) return false; float stop = line - (n.Zebra ? 3.2f : 0.9f); int ahead = 0; bool slow = false; foreach (var o in Queue(e.Id, v.Way, v.Lane)) if (o != v && o.S > v.S) { stop -= o.Len + Gap; ahead++; slow |= o.V < 2; } if (stop >= clear) return false;
        // No room to wait between the tracks and the intersection: only whoever can go all the way through it sets out. Everything that would hold them at the line holds them here.
		int leg = LegOf(n, e, v.Way == 1); if (leg < 0) return false; if (slow) return true; bool signals = n.Control == NodeControl.Signals, left = v.Turn < -0.6f, arrow = false;
		if (signals)
		{
			int next = v.I + 1; var f = _c.Net.Edges.GetValueOrDefault(v.T.Edges[next]); int into = f == null ? -1 : LegOf(n, f, v.T.Dirs[next] == 0); float need = Math.Max((line - v.Nose) / 11, (MathF.Sqrt(v.V * v.V + 3.6f * Math.Max(0, line - v.Nose)) - v.V) / 1.8f) + 1.2f + 1.5f * ahead; /* an arrow has to last as long as a green light, or the car stands on the tracks when it goes out */ arrow = left && SignalPhase.Arrow(n, leg) == 0 && SignalPhase.ArrowRemains(n, leg) >= need || v.Turn > 0.6f && into >= 0 && SignalPhase.Right(n, leg, into) == 0 && SignalPhase.RightRemains(n, leg) >= need;
			if (!arrow && (SignalPhase.State(n, leg) != 0 || SignalPhase.Remains(n, leg) < need)) return true;
		}
		if (ahead > 0) return false; if (!signals && !v.Stopped && (n.Control is NodeControl.Stop or NodeControl.RightOnly && n.Legs[leg].Stop || n.Control == NodeControl.AllStop)) { if (v.V < 0.5f && (v.Hold += dt) > 0.5f) { v.Stopped = true; v.Hold = 0; } return true; } /* the stop is made before the tracks */
		float far = line - v.Nose; int was = _why; bool go = MayGo(v, e, n, left || !signals || v.V < 3 || v.Turn > 0.6f ? Math.Min(far, 15.9f) : far, 0); int why = _why; _why = was; if (!go) return why != 6 || v.Wait < 12; return signals && left && !arrow && v.Wait <= 22 && !Clear(n, leg, true, false, 1.7f, v);
    }
    /// <summary>Where a car is put when a street gets its cars: not on the tracks but before them, or it would stand there for a whole red light.</summary>
    float OffRails(RoadEdge e, int way, float s, float half) { if (!OldTracks) foreach (var x in _c.Crossings) if (x.Road == e) { float at = way == 0 ? x.S : e.Length - x.S; if (s + half > at - x.Before && s - half < at + x.Behind) s = at - x.Before - half - 0.1f; } return s; }
    /// <summary>The tracks run through the intersection itself, across the way out of this road, and a train is coming: nobody goes in.</summary>
    bool TracksInside(RoadEdge e, int way, float line) { if (OldTracks) return false; foreach (var x in _gates) if (x.Road == e && (x.Gate > 0.05f || x.Train) && (way == 0 ? x.S : e.Length - x.S) - x.Before > line - 1) return true; return false; }
    /// <summary>For tests: from the middle of a train to its end.</summary>
    public static float TrainHalf => Consist.Sum(k => RailSizes.Length[(int)k]) / 2;
    /// <summary>How much of the room at the start of a road is left when somebody has to stop before the tracks that cross it: while the gate is down, or where there is no room behind them.</summary>
    float UpToTracks(RoadEdge f, int way, int lane, RoadNode n, Car me, float free, bool stands)
    {
        foreach (var x in _gates) if (x.Road == f)
        {
            float at = way == 0 ? x.S : f.Length - x.S, start = CutIn(f, way); bool shut = x.Gate > 0.05f || x.Train; if (!shut && (at < start || !(stands && start + free - Gap - me.Len < at + x.Behind))) continue; float to = at - x.Before - start + Gap;
            foreach (var c in Queue(f.Id, way, lane)) if (c.Tail < at) to -= c.Len + Gap; foreach (var o in InNode(n.Id)) if (o != me && o.To >= 0 && n.Legs[o.To].E == f && o.NextLane == lane) to -= o.Len + Gap; free = Math.Min(free, to);
        }
        return free;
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
        if (_c.Rail.Edges.Count == 0) { _gates.Clear(); if (_arms.Count > 0) ClearArms(); return; } _gates.Clear(); foreach (var x in _c.Crossings) if (x.P.DistanceTo(at) < reach * 1.3f) _gates.Add(x); int key = _c.CrossingsVersion; if (key != _armsFor) { _armsFor = key; ClearArms(); foreach (var x in _c.Crossings) Arms(x); }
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
                if (Cars.Any(v => v.Line == l && v.Unit == u)) continue; float where = l.Place((float)((_rails + u * (double)l.Headway) % l.Trip)).at; if (!City.Along(l, where, out var e, out byte d, out float s) || !_c.Net.Edges.ContainsKey(e.Id)) continue; float away = e.C.At(s).DistanceTo(at); if (!OnDuty(l, u, away < reach * 0.8f) || away > reach) continue;
                var t = TourOf(l); int i = l.At.FindLastIndex(a => a <= Mathf.PosMod(where, l.Length)); if (i < 0) continue; i = l.RoadOf[i]; var driver = Anyone(l.Id * 31 + u); if (driver == null) return;
                float ts = d == 0 ? s : e.Length - s; var v = new Car { P = driver, T = t, Kind = VehicleKind.Bus, Len = bus ? VehicleRenderer.Info(VehicleKind.Bus).Length : 30, Paint = l.Paint, Line = l, Unit = u, I = i, Odo = 100 }; ts = Math.Clamp(ts, CutIn(e, d) + 2, Math.Max(CutIn(e, d) + 2, e.Length - CutOut(e, d) - 16)); if (Turning(v, e, 1) is { } to) ts = Math.Min(ts, to.S0 - 0.5f); if (Turning(v, e, -1) is { } back) ts = Math.Max(ts, back.S1); v.Turn = TurnAhead(v); int ln = bus ? Math.Max(0, PickLane(v, e)) : 0; v.Want = ln; if (!Vacant(v, e, d, ln, ts) || !Join(v, e, d, ln, ts)) continue; v.Lat = Side(e, d, ln, ts); v.Pos = Place(e, d, ts, v.Lat, out v.Dir); Cars.Add(v);
            }
        }
    }
    Person Anyone(int seed) { var hs = _c.Traffic.Trips; for (int i = 0; i < 60 && hs.Count > 0; i++) { var x = hs[(seed * 31 + i * 17) % hs.Count]; if (x.Purpose == Purpose.Freight) continue; if (_c.Buildings.TryGetValue(x.Back ? x.To : x.From, out var h) && h.IsHome && h.Count > 0) return People.Of(_c, h, seed % h.Count); } return null; }
}
