using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// People below the street: down the stairs of a subway station, along the passage, waiting on the platform, in at the doors when the train
/// stands there, and out of the train and up again. The same people as on the pavements, so they can be clicked and followed.
/// </summary>
public partial class Life
{
    /// <summary>The subway shows through the ground just now (see Game.Below).</summary>
    public bool Under;
    /// <summary>The ways down of one station: corner points from the street to the platform on the right of the track (0) and on the left (1), null where no train ever stops.</summary>
    public sealed class Way { public Building B; public RoadEdge E; public float S; public Vector3 F, R; public readonly Vector3[][] Down = new Vector3[2][]; public readonly float[] At = new float[2]; public readonly bool[] Calls = new bool[2]; }
    readonly Dictionary<int, Way> _ways = new(); (int, int) _waysFor = (-1, -1);
    /// <summary>A train that stands at a platform with its doors open: since when, how far, and where the doors are.</summary>
    sealed class Halt { public double Since; public float Doors, Dwell; public bool Seen; public TransitLine Line; public readonly List<(Vector3 on, Vector3 into)> At = new(); }
    readonly Dictionary<(int, int), Halt> _calling = new(); readonly Dictionary<(int, int), List<Walker>> _coming = new(); readonly Dictionary<int, float> _fill = new(); readonly HashSet<int> _filled = new();
    public double Clock => _rails; public int Boarded, GotOff; public const float PlatEdge = 3.25f, PlatWall = 6.35f, PlatHeight = 1.05f;

    static float Hash(int seed, int k) { uint h = (uint)seed * 2654435761u + (uint)k * 40503u; h ^= h >> 15; h *= 2246822519u; h ^= h >> 13; return (h & 0xffff) / 65536f; }

    /// <summary>Where stairs and passages of a station run. TunnelView draws them from the same points.</summary>
    public static Way WayOf(City c, Building b)
    {
        if (b.Civic?.Stop != RoadKind.Subway || c.Rail.Nearest(b.Center, 12, out float s, x => x.T.IsSubway) is not { } e) return null; var f = new Vector3(b.Front.X, 0, b.Front.Y); var r = Vector3.Up.Cross(f); var o = new Vector3(b.Center.X, b.Y, b.Center.Y); Vector3 L(float x, float y, float z) => o + r * x + f * z + Vector3.Up * y;
        var w = new Way { B = b, E = e, S = s, F = f, R = r }; var foot = L(-3.1f, -5.4f, -7.6f); float sf = e.C.Closest(new Vector2(foot.X, foot.Z), out _), sg = MathF.Sign((new Vector2(foot.X, foot.Z) - e.C.At(sf)).Dot(e.C.Right(sf))), along = MathF.Sign(e.C.Dir(sf).Dot(new Vector2(r.X, r.Z))); if (sg == 0) sg = 1; if (along == 0) along = 1;
        Vector3 On(float at, float side) { var q = e.C.Offset(at, side); return new(q.X, e.HeightAt(at) + PlatHeight, q.Y); } float Clip(float x) => Math.Clamp(x, Math.Min(1, e.Length / 2), Math.Max(e.Length - 1, e.Length / 2));
        int near = sg > 0 ? 0 : 1; float a = Clip(sf + along * 13), z = Clip(sf - along * 17); w.At[near] = a; w.Down[near] = new[] { L(-3.1f, 0.08f, 5.1f), L(-3.1f, -5.4f, -4.3f), foot, On(a, sg * 4.9f) };
        // The other platform: along at the foot of the stairs, over the tracks, and down on the far side.
        var turn = L(-7.6f, -5.4f, -7.6f); float st = e.C.Closest(new Vector2(turn.X, turn.Z), out _); var over = e.C.Offset(st, -sg * 4.9f); w.At[1 - near] = z; w.Down[1 - near] = new[] { L(-3.1f, 0.08f, 5.1f), L(-3.1f, -5.4f, -4.3f), foot, turn, new Vector3(over.X, turn.Y, over.Y), On(z, -sg * 4.9f) }; return w;
    }

    Way WayFor(Building b)
    {
        if (b == null) return null; var key = (_c.RailVersion, _c.LinesDrawn); if (key != _waysFor) { _waysFor = key; _ways.Clear(); } if (_ways.TryGetValue(b.Id, out var w)) return w; w = WayOf(_c, b);
        if (w != null) foreach (var l in _c.Lines) if (l.Kind == TransitKind.Subway && l.Vehicles > 0) foreach (var (at, stop) in l.Calls) if (stop.B == b && Spot(l, at, 0, RailSizes.SubwayGap / 2, 0, out _, out var d)) w.Calls[d.X * w.E.C.Dir(w.S).X + d.Z * w.E.C.Dir(w.S).Y > 0 ? 0 : 1] = true;
        return _ways[b.Id] = w;
    }

    /// <summary>The line from the street to somebody's own place on the platform. Null when no train stops here.</summary>
    List<Vector3> Below_(Building b, int seed, out int side)
    {
        side = 0; if (WayFor(b) is not { } w) return null; side = w.Calls[0] && w.Calls[1] ? Hash(seed, 1) < 0.5f ? 0 : 1 : w.Calls[1] ? 1 : 0; var l = new List<Vector3>(w.Down[side]); float k = side == 0 ? 1 : -1, reach = City.Platform - 4, to = Math.Clamp(w.S + (Hash(seed, 2) * 2 - 1) * reach, Math.Min(1, w.E.Length / 2), Math.Max(w.E.Length - 1, w.E.Length / 2)), from = w.At[side], x = PlatEdge + 1.1f + Hash(seed, 3) * 1.3f; int n = Math.Max(1, (int)(MathF.Abs(to - from) / 7));
        for (int i = 1; i <= n; i++) { float s = Mathf.Lerp(from, to, i / (float)n); var q = w.E.C.Offset(s, k * Mathf.Lerp(4.9f, x, i / (float)n)); l.Add(new(q.X, w.E.HeightAt(s) + PlatHeight, q.Y)); } return l;
    }

    /// <summary>Remembers a train that stands at a platform, from the cars it is made of.</summary>
    void AtPlatform(TransitLine l, Stop stop, float doors, Vector3 dir, int first)
    {
        if (stop?.B == null || doors <= 0 || WayFor(stop.B) is not { } w) return; var td = w.E.C.Dir(w.S); int side = dir.X * td.X + dir.Z * td.Y > 0 ? 0 : 1; if (!_calling.TryGetValue((stop.B.Id, side), out var t)) _calling[(stop.B.Id, side)] = t = new() { Since = _rails }; t.Doors = doors; t.Dwell = l.Dwell; t.Line = l; t.Seen = true; t.At.Clear();
        for (int i = first; i < Below.Count; i++) { var c = Below[i]; var z = c.Dir.Normalized(); if (c.Kind == RailKind.SubwayTail) z = -z; var r = new Vector3(-c.Dir.Z, 0, c.Dir.X).Normalized(); var at = RailMesh.Specs[(int)c.Kind].Doors; for (int k = 0; k < 4; k++) if (at[k] < 90) { var p = c.Pos + z * at[k] + Vector3.Up * PlatHeight; t.At.Add((p + r * 2.0f, p + r * 0.4f)); } }
    }

    /// <summary>How many people come to this station, or leave it, between two trains at this hour.</summary>
    float BetweenTrains(Building b, bool on) { float busy = Busy(), n = 0; foreach (var s in _c.Stops) if (s.B == b && s.Line >= 0 && s.Line < _c.Lines.Count && _c.Lines[s.Line].Vehicles > 0) n += (on ? s.On : s.Off) * busy * 3.4f / 3600 * _c.Lines[s.Line].Headway; return n; }
    float Busy() => (Junctions.At(Junctions.Out, _c.Hour) + Junctions.At(Junctions.Home, _c.Hour)) * 0.4f + Junctions.At(Junctions.Other, _c.Hour) * 0.6f;

    /// <summary>Puts somebody on their way. Who comes up out of a subway station sits in the next train first.</summary>
    bool Enter(Walker w)
    {
        if (w.House == null || w.T.Ends || w.S > 0) { Walkers.Add(w); return true; } if (w.Side < 0) return false; var key = (w.House.Id, w.Side); if (!_coming.TryGetValue(key, out var l)) _coming[key] = l = new(); if (l.Count > Math.Min(40, 2 + BetweenTrains(w.House, false) * 0.65f)) return false; l.Add(w); return true;
    }

    void StepPlatforms(float dt)
    {
        foreach (var k in _calling.Where(x => !x.Value.Seen).Select(x => x.Key).ToList()) _calling.Remove(k); foreach (var t in _calling.Values) t.Seen = false; if (dt <= 0) return;
        foreach (var (key, l) in _coming)
        {
            if (l.Count == 0 || !_calling.TryGetValue(key, out var t) || t.Doors < 0.6f || t.At.Count == 0) continue;
            foreach (var w in l)
            {
                if (w.House == null || !_c.Buildings.ContainsKey(w.House.Id)) continue; var door = t.At[0]; float bd = 1e9f; foreach (var d in t.At) if (d.on.DistanceSquaredTo(w.Pts[0]) is var q && q < bd) { bd = q; door = d; } var pts = new List<Vector3> { door.into, door.on }; pts.AddRange(w.Pts); w.Pts = pts.ToArray(); for (int i = 0; i < w.Cross.Length; i++) w.Cross[i].seg += 2; w.Cum = Lengths(w.Pts); w.Seg = 0; w.S = -(float)_r.NextDouble() * 5; w.V = w.Pace; PlaceWalker(w); Walkers.Add(w); CameUp++; GotOff++;
            }
            l.Clear();
        }
    }
    static float[] Lengths(IReadOnlyList<Vector3> pts) { var cum = new float[pts.Count]; for (int i = 1; i < cum.Length; i++) cum[i] = cum[i - 1] + pts[i].DistanceTo(pts[i - 1]); return cum; }

    /// <summary>Somebody on the platform: looks out for the train and gets in when it stands there long enough to reach a door.</summary>
    void StepWaiting(Walker w, float dt)
    {
        w.V = 0; w.Phase += dt; w.Wait += dt; if (w.House == null || !_c.Buildings.ContainsKey(w.House.Id) || WayFor(w.House) is not { } way) { w.Gone = true; return; } var mid = way.E.C.At(way.E.C.Closest(Flat(w.Pos), out _)); var look = new Vector3(mid.X - w.Pos.X, 0, mid.Y - w.Pos.Z); if (look.LengthSquared() > 0.01f) { look = look.Normalized().Rotated(Vector3.Up, (Hash(w.P.Seed, 5) - 0.5f) * 1.5f); w.Dir = w.Dir.Lerp(look, Math.Min(1, dt * 3)); w.Dir = w.Dir.LengthSquared() < 0.01f ? look : w.Dir.Normalized(); }
        if (!way.Calls[0] && !way.Calls[1]) { if (w.Wait > 40) w.Gone = true; return; } if (!_calling.TryGetValue((w.House.Id, w.Side), out var t) || t.Doors < 0.7f || t.At.Count == 0) return;
        var door = t.At[0]; float bd = 1e9f; foreach (var d in t.At) if (d.on.DistanceSquaredTo(w.Pos) is var q && q < bd) { bd = q; door = d; } float left = t.Dwell - (float)(_rails - t.Since) - 1.2f; if (MathF.Sqrt(bd) + 1.6f > left * w.Pace * 1.25f) return;
        // Those who get off go first.
        if (_rails - t.Since < 2 + Hash(w.P.Seed, 6) * 3) return; w.Pts = new[] { w.Pos, door.on, door.into }; w.Cum = Lengths(w.Pts); w.Cross = Array.Empty<(int, int, int)>(); w.Seg = 0; w.S = 0; w.Stage = 2; w.Wait = 0;
    }

    /// <summary>When the camera comes to a station, people stand on its platforms already: as many as came since the last train.</summary>
    void FillPlatform(Building b, List<Trip> down, int maxPeds)
    {
        if (_filled.Add(b.Id)) _fill[b.Id] = Math.Min(60, BetweenTrains(b, true) * (0.25f + 0.5f * (float)_r.NextDouble())); float n = _fill.GetValueOrDefault(b.Id); if (n < 1 || down == null || down.Count == 0) return;
        for (int i = 0; i < 4 && n >= 1 && Walkers.Count < maxPeds; i++) { n--; if (PickTrip(down, _ => true) is not { } t || Rider(t) is not { } p) continue; var walk = t.Ends && t.Station == b.Id ? t : Last(t, b); if (walk == null || MakeWalker(p, walk) is not { House: not null } w) continue; w.S = w.Total; w.Seg = Math.Max(0, w.Pts.Length - 2); w.Stage = 1; PlaceWalker(w); Walkers.Add(w); } _fill[b.Id] = n;
    }
    /// <summary>The walk at the far end of a ride: from the station to the door, or back to it.</summary>
    Trip Last(Trip t, Building b)
    {
        if (!_c.Buildings.TryGetValue(t.Back ? t.From : t.To, out var door) || door.Edge == null) return null; var way = t.Back ? _c.Route(door, b, Mode.Walk, t.Purpose, true) : _c.Route(b, door, Mode.Walk, t.Purpose, false); if (way == null || way.Meters > 1400) return null;
        return new Trip { From = t.From, To = t.To, Wealth = t.Wealth, Mode = Mode.Walk, Purpose = t.Purpose, Back = t.Back, Weight = t.Weight, Edges = way.Edges, Dirs = way.Dirs, Meters = way.Meters, Seconds = way.Seconds, Ride = true, Station = b.Id, Other = t.Station, Ends = t.Back };
    }

    /// <summary>How somebody is drawn: 0 as usual, 1 on the stairs, seen through the opening in the ground, 2 through the ground, 3 not at all.</summary>
    byte Shown(Walker w)
    {
        if (w.House is not { } h) return 0; float deep = h.Y - w.Pos.Y; w.Deep = deep > 5.6f || deep > 5 && Flat(w.Pos).DistanceSquaredTo(h.Center) > 130; if (deep < 0.02f) return 0; if (Under) return 2; var q = Flat(w.Pos) - h.Center; var r = new Vector2(h.Front.Y, -h.Front.X); return q.Dot(h.Front) > -8.4f && MathF.Abs(q.Dot(r) + 3.1f) < 2.2f && deep < 5.6f ? (byte)1 : (byte)3;
    }
    readonly Vector4[] _wellAt = new Vector4[8], _wellDir = new Vector4[8]; int _wells;
    void Wells(Vector3 cam)
    {
        _wells = 0; foreach (var s in _c.Stops) if (_wells < 8 && s.B is { Look: Look.SubwayStation } b && b.Center.DistanceSquaredTo(Flat(cam)) < 160000) { var f = b.Front; var r = new Vector2(f.Y, -f.X); var c = b.Center - r * 3.1f + f * 0.4f; var at = new Vector4(c.X, b.Y + 0.1f, c.Y, 0); if (_wells > 0 && Array.IndexOf(_wellAt, at, 0, _wells) >= 0) continue; _wellAt[_wells] = at; _wellDir[_wells++] = new Vector4(f.X, f.Y, 1.8f, 4.7f); }
        _pr.Wells(_wellAt, _wellDir, _wells);
    }
    /// <summary>People who stand on the platforms of a station now, and those on their way down or up.</summary>
    public (int waiting, int walking) FolkAt(Building b) { int a = 0, m = 0; foreach (var w in Walkers) if (w.House == b) { if (w.Stage == 1) a++; else if (w.Deep) m++; } return (a, m); }
}
