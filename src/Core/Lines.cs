using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>A line somebody drew: which stops in which order. Everything else follows from the streets and tracks between them.</summary>
public sealed class MyLine
{
    public int Id; public TransitKind Kind; public string Name = ""; public byte Paint; /// <summary>Goes round and round instead of there and back.</summary>
    public float Load; /* full vehicles it takes to carry everybody past the fullest stop in the busiest hour */ public bool Loop; public bool Paused; /// <summary>Started by a depot on its own, until the player makes lines of this kind.</summary>
    public bool Auto; /// <summary>Vehicles the player wants on it, or 0 to let the line decide.</summary>
    public int Vehicles; public readonly List<LineStop> Stops = new(); /// <summary>What keeps it from running, or null.</summary>
    public string Trouble; public TransitLine Runs;
}
/// <summary>Where a line calls: a place on a street, or a station.</summary>
public sealed class LineStop { public Vector2 P; public float Y; /* id of the station building, 0 for a stop in the street */ public int B; public bool Lost; /// <summary>Where vehicles really stand: P, unless a junction or a street too short is in the way there now. Worked out with the line, never saved.</summary>
    public Vector2 At; public float AtY; }

public sealed partial class City
{
    public readonly List<MyLine> MyLines = new(); public int LinesVersion; int _nextLine = 1; readonly List<MyLine> _autoBus = new(); (int depots, int roads) _autoFor = (-1, -1); double _autoAt = -999;
    /// <summary>Lines of this kind that are in force: the player's own.</summary>
    public bool OwnLines(TransitKind k) => MyLines.Any(l => l.Kind == k); /// <summary>Only while a city from before version 7 opens: back then lines ran by themselves where the player had drawn none.</summary>
    bool _autos; bool RunsItself(TransitKind k) => _autos && !OwnLines(k);
    /// <summary>Nothing runs by itself any more. Lines that did, in a city from an older version, become the player's own, so nobody is left waiting at a stop.</summary>
    public int TakeOverAutomatic() { int n = MyLines.Count; _autos = true; try { LinesNow2(); foreach (var k in new[] { TransitKind.Train, TransitKind.Subway, TransitKind.Streetcar, TransitKind.Bus }) if (!OwnLines(k) && Lines.FirstOrDefault(l => l.Kind == k) is { } x) Adopt(x); } finally { _autos = false; LinesNow2(); } foreach (var l in MyLines.Skip(n).Where(l => l.Stops.Count < 2).ToArray()) MyLines.Remove(l); return MyLines.Count - n; void LinesNow2() { LinesVersion++; LinesNow(); } }
    public MyLine NewLine(TransitKind k) { var l = new MyLine { Id = _nextLine = Fresh(_nextLine), Kind = k, Paint = (byte)Enumerable.Range(0, 8).OrderBy(c => MyLines.Count(x => x.Paint == c)).First() }; int n = 1; string w = KindName(k); while (MyLines.Any(x => x.Name == $"{w} {n}")) n++; l.Name = $"{w} {n}"; MyLines.Add(l); _nextLine++; LinesVersion++; return l; }
    public void DropLine(MyLine l) { MyLines.Remove(l); LinesVersion++; LinesNow(); } public void LineChanged() { LinesVersion++; LinesNow(); }
    /// <summary>Works the lines out again right away, so the player sees what a change does.</summary>
    public void LinesNow() { UpdateLines(); RunLines(); }
    public static string KindName(TransitKind k) => k switch { TransitKind.Train => "Train", TransitKind.Subway => "Subway", TransitKind.Streetcar => "Streetcar", _ => "Bus" };
    /// <summary>Takes over a line that runs by itself, so it can be changed. All others of its kind come along.</summary>
    public MyLine Adopt(TransitLine l) { MyLine first = null; foreach (var x in Lines.Where(x => x.Kind == l.Kind && x.Mine is not { Auto: false }).ToList()) { var m = new MyLine { Id = _nextLine++, Kind = x.Kind, Name = x.Name, Paint = x.Paint, Loop = x.Mine?.Loop ?? false }; if (x.Mine != null) foreach (var s in x.Mine.Stops) m.Stops.Add(new LineStop { P = s.P, Y = s.Y, B = s.B }); else { var seen = new HashSet<Stop>(); foreach (var (_, s) in x.Calls) if (seen.Add(s)) m.Stops.Add(new LineStop { P = s.B != null ? s.B.Center : s.P, Y = s.Track.HeightAt(s.S), B = s.B?.Id ?? 0 }); } MyLines.Add(m); if (x == l) first = m; } LineChanged(); return first; }

    /// <summary>The nearest place a line of this kind could call at, or what stands in the way.</summary>
    public LineStop StopAt(TransitKind k, Vector2 p, out string why)
    {
        why = null; if (k is TransitKind.Train or TransitKind.Subway) { var b = Buildings.Values.Where(b => Serves(b, k) && b.Center.DistanceTo(p) < 70).OrderBy(b => b.Center.DistanceSquaredTo(p)).FirstOrDefault(); if (b == null) { why = $"Click a {(k == TransitKind.Train ? "train" : "subway")} station"; return null; } return new LineStop { P = b.Center, Y = b.Y, B = b.Id }; }
        if (Berth(k, p, 16) is not { } at) { why = k == TransitKind.Bus ? "Click a street" : "Click a street with streetcar rails"; return null; } var (e, s) = at; if (e.BridgeAt(s)) { why = "No stops on a bridge"; return null; } return new LineStop { P = e.C.At(s), Y = e.HeightAt(s), At = e.C.At(s), AtY = e.HeightAt(s) };
    }
    /// <summary>
    /// Where a bus or a streetcar stands when it calls at this place in a street: as close to it as a whole one fits between the junctions, counted from where they begin, with
    /// the crosswalk in front of it free. Where the street is shorter than that, in the middle between them, or on the next piece of the same street if it has more room.
    /// </summary>
    (RoadEdge e, float s)? Berth(TransitKind k, Vector2 p, float reach, bool lays = false)
    {
        bool bus = k == TransitKind.Bus; float len = bus ? 12 : 30; bool Ok(RoadEdge x) => bus || lays ? BusRoad(x) : x.Has(RoadOpt.Tram); /* lays: rails come with the stop */ static float Free(RoadEdge x) => x.Length - x.CutA - x.CutB; static Vector2 Out(RoadEdge x, RoadNode n) => x.A == n ? x.C.Dir(0) : -x.C.Dir(x.Length);
        float On(RoadEdge x, float s) { float lo = Math.Max(x.CutA + len * 0.5f + 3.5f, bus ? 14 : 20), hi = x.Length - Math.Max(x.CutB + len * 0.5f + 3.5f, bus ? 14 : 20); return lo > hi ? (x.CutA + x.Length - x.CutB) * 0.5f : Math.Clamp(s, lo, hi); }
        if (Net.Nearest(p, reach, out float at, Ok) is not { } e) return null; if (Free(e) >= len) return (e, On(e, at)); (RoadEdge e, float s) best = (e, On(e, at)); float far = 70;
        foreach (var n in new[] { e.A, e.B }) foreach (var x in n.Edges) { if (x == e || !Ok(x) || x.T.OneWay != e.T.OneWay || !bus && x.Has(RoadOpt.OneRail) != e.Has(RoadOpt.OneRail) || Free(x) < len || Out(x, n).Dot(Out(e, n)) > -0.8f) continue; float s = On(x, x.C.Closest(p, out _)), d = x.C.At(s).DistanceTo(p); if (d < far && !x.BridgeAt(s)) { far = d; best = (x, s); } } return best;
    }
    /// <summary>What a piece of a way takes when nobody is in the way. Lines choose their streets by this and not by today's traffic: the same stops on the same streets always give the same round, also after opening or undo.</summary>
    static float FreeTime(RoadEdge e, float len, TransitKind k) => len / (k == TransitKind.Train ? 21 : k == TransitKind.Subway ? 17 : k == TransitKind.Streetcar ? 9.5f : e.Has(RoadOpt.BusLane) ? 11 : Math.Min(11, e.T.SpeedKmh / 3.6f * 0.85f)); /// <summary>What a way really takes, with the traffic there is.</summary>
    static float TimeOf(List<(RoadEdge e, byte d)> way, float sa, float sb, byte came, TransitKind k)
    {
        static Vector2 Dir((RoadEdge e, byte d) x, bool end) => x.d == 0 ? x.e.C.Dir(end ? x.e.Length : 0) : -x.e.C.Dir(end ? 0 : x.e.Length); float t = way[0].d != came ? Turning : 0; for (int i = 0; i < way.Count; i++) { var (e, d) = way[i]; float s0 = i == 0 ? sa : d == 0 ? 0 : e.Length, s1 = i == way.Count - 1 ? sb : d == 0 ? e.Length : 0; t += RideTime(e, d, MathF.Abs(s1 - s0), k); if (i > 0) t += (Dir(way[i - 1], true).Dot(Dir(way[i], false)) < 0.6f ? 5 : 1) + (way[i - 1].e == e ? 25 : 0); } return t;
    }
    /// <summary>Seconds it really takes to turn back.</summary>
    const float Turning = 40; /// <summary>
    /// Seconds of driving round that are still better than turning back in the street, where the line goes on: a roundabout or a block replaces the turn, a way round through half the city does not.
    /// </summary>
    static float TurnCost(TransitKind k, bool end) => k switch { TransitKind.Streetcar => 200, TransitKind.Bus => end ? 70 : 150, _ => end ? 2 : 900 };
    static bool BusRoad(RoadEdge e) => !e.T.IsPath && !e.T.Fast; static bool Serves(Building b, TransitKind k) => b.Civic?.Stop is { } r && KindOf(r) == k;
    int Garage(TransitKind k) { Look l = k == TransitKind.Bus ? Look.BusDepot : Look.TramDepot; float n = 0; foreach (var b in Civics) if (b.Look == l && b.State == BuildState.Active && b.Powered) n += (k == TransitKind.Bus ? 45 : 30) * Math.Min(1.2f, Fund(b.Civic)); return (int)n; }

    // ------------------------------------------------------------ from stops to a round trip

    /// <summary>The quickest way for a vehicle from one place on a road or track to another. "came" is the direction it arrived in, "arriving" the one it has to get there in; 2 when it is free to choose.</summary>
    List<(RoadEdge e, byte d)> WayFor(TransitKind k, RoadEdge a, float sa, RoadEdge b, float sb, byte came, float turnCost, out float time, byte arriving = 2)
    {
        // The way only depends on roads and tracks, not on the traffic. Lines are worked out again every few weeks, and in a big city looking for the same ways once more took a fifth of a second.
        if (FreshWays) return FindWay(k, a, sa, b, sb, came, turnCost, out time, arriving);
        lock (_ways)
        {
            var now = (RoadsVersion, RailVersion); if (_waysFor != now || _ways.Count > 20000) { if (_ways.Count > 20000 || _waysFor.Item2 != RailVersion || !StillBest(_waysFor.Item1)) _ways.Clear(); _waysFor = now; }
            var key = (k, a, sa, b, sb, came, turnCost, arriving); if (_ways.TryGetValue(key, out var had) && had.a == Marks(had.way, a, b)) { time = had.time; WaysKept++; return had.way == null ? null : new(had.way); }
            var way = FindWay(k, a, sa, b, sb, came, turnCost, out time, arriving); _ways[key] = (way == null ? null : new(way), time, Marks(way, a, b)); return way;
        }
    }
    readonly Dictionary<(TransitKind, RoadEdge, float, RoadEdge, float, byte, float, byte), (List<(RoadEdge e, byte d)> way, float time, int a)> _ways = new(); (int, int) _waysFor = (-1, -1); /// <summary>For tests: look for every way anew.</summary>
    public static bool FreshWays; public int WaysKept;
    static int Marks(List<(RoadEdge e, byte d)> way, RoadEdge a, RoadEdge b) { int h = (int)a.Opt * 31 + (int)b.Opt; if (way != null) foreach (var (e, d) in way) h = h * 31 + (int)e.Opt; return h; }
    List<(RoadEdge e, byte d)> FindWay(TransitKind k, RoadEdge a, float sa, RoadEdge b, float sb, byte came, float turnCost, out float time, byte arriving = 2, HashSet<RoadEdge> lay = null /* streets that get rails anyway; any other may have them too */)
    {
        bool NoRails(RoadEdge e, byte d) => !e.Rails(d) && (lay == null || !BusRoad(e)); float RideTime(RoadEdge e, byte d, float len, TransitKind kind) => FreeTime(e, len, kind) * (lay == null || e.Rails(d) || lay.Contains(e) ? 1 : 2.5f) + e.Id * 0.618034f % 1 * 0.2f; /* a little more or less for every street, or two ways of the same length would take turns */ time = 1e9f; var best = new Dictionary<(RoadEdge, byte), float>(); var from = new Dictionary<(RoadEdge, byte), (RoadEdge, byte)>(); var q = new PriorityQueue<(RoadEdge e, byte d), float>(); (RoadEdge, byte)? end = null; bool direct = false;
        for (byte d = 0; d < 2; d++)
        {
            if (d == 1 && a.T.OneWay || k == TransitKind.Streetcar && NoRails(a, d)) continue; float c = came < 2 && d != came ? turnCost : 0; if (a == b && (d == 0 ? sb > sa + 1 : sb < sa - 1) && (arriving > 1 || d == arriving)) { float t = c + RideTime(a, d, MathF.Abs(sb - sa), k); if (t < time) { time = t; end = (a, d); direct = true; } continue; }
            c += RideTime(a, d, d == 0 ? a.Length - sa : sa, k); best[(a, d)] = c; q.Enqueue((a, d), c);
        }
        while (q.TryDequeue(out var x, out float c))
        {
            if (c > best[x] + 0.01f) continue; if (c >= time || c > 5400) break; var n = x.d == 0 ? x.e.B : x.e.A; var arrive = x.d == 0 ? x.e.C.Dir(x.e.Length) : -x.e.C.Dir(0); int leg = k == TransitKind.Bus && (n.Control == NodeControl.RightOnly || n.Exits.Length > 0) ? Array.FindIndex(n.Legs, l => l.E == x.e && l.AtStart == (x.d == 1)) : -1;
            foreach (var e in n.Edges)
            {
                if (k == TransitKind.Bus ? e.T.IsPath : k == TransitKind.Streetcar ? lay == null && !e.Has(RoadOpt.Tram) : KindOf(e.T.Kind) != k) continue; byte d = (byte)(e.A == n ? 0 : 1); if (d == 1 && e.T.OneWay || k == TransitKind.Streetcar && NoRails(e, d)) continue; if (e == x.e && (k != TransitKind.Bus || n.Edges.Count > 1)) continue; var leave = d == 0 ? e.C.Dir(0) : -e.C.Dir(e.Length); float dot = arrive.Dot(leave); if (e != x.e && dot < (k is TransitKind.Train or TransitKind.Subway ? 0.9f : k == TransitKind.Streetcar ? -0.3f : -0.8f)) continue; if (leg >= 0) { int to = Array.FindIndex(n.Legs, l => l.E == e && l.AtStart == (d == 0)); if (to >= 0 && !n.May(leg, to)) continue; }
                float at = c + (dot < 0.6f ? 5 : 1) + (e == x.e ? 25 : 0); if (e == b && (arriving > 1 || d == arriving)) { float t = at + RideTime(e, d, d == 0 ? sb : e.Length - sb, k); if (t < time) { time = t; end = (e, d); from[(b, (byte)(d + 2))] = x; direct = false; } } float full = at + RideTime(e, d, e.Length, k); if (!best.TryGetValue((e, d), out float old) || full < old) { best[(e, d)] = full; from[(e, d)] = x; q.Enqueue((e, d), full); }
            }
        }
        if (end is not { } z) return null; var way = new List<(RoadEdge, byte)> { z }; if (direct) return way; var at2 = from[(z.Item1, (byte)(z.Item2 + 2))]; for (int g = 0; g < 4000; g++) { way.Add(at2); if (at2.Item1 == a && !from.ContainsKey(at2) || !from.TryGetValue(at2, out var p)) break; at2 = p; } way.Reverse(); return way;
    }

    /// <summary>Platforms on a railway without a station building, each once, with the color of a line that calls there.</summary>
    public IEnumerable<(Stop s, byte paint)> TrackStops() { var seen = new HashSet<(int, int)>(); foreach (var l in Lines) if (l.Kind == TransitKind.Train) foreach (var s in l.Stops) if (s.B == null && seen.Add((s.Track.Id, (int)(s.S / 12)))) yield return (s, l.Paint); }
    /// <summary>The street people come from to a stop: its own, or for a platform on a track the nearest one with a sidewalk.</summary>
    RoadEdge StreetBy(TransitKind k, RoadEdge e, float s) => k != TransitKind.Train ? e : Net.Nearest(e.C.At(s), 90, out _, x => x.T.HasWalk && !x.T.Fast) ?? e;
    /// <summary>Turns the player's stops into a line that runs: the way between them, the round trip, and who can ride where.</summary>
    void BuildLine(MyLine m)
    {
        m.Runs = null; m.Trouble = null; foreach (var s in m.Stops) { s.Lost = false; s.At = s.P; s.AtY = s.Y; } if (m.Paused) { m.Trouble = "Paused"; return; } if (m.Kind is TransitKind.Bus or TransitKind.Streetcar && Garage(m.Kind) < 1) { m.Trouble = NoDepot(m.Kind); return; }
        var at = new List<(LineStop s, List<(RoadEdge e, float s)> spots, Building b)>(); foreach (var s in m.Stops)
        {
            if (m.Kind == TransitKind.Train && s.B == 0) { /* a platform beside the track, without a building */ if (Rail.Nearest(s.P, 14, out float ps, x => x.T.Kind == RoadKind.Rail) is not { } pt) { s.Lost = true; continue; } if (!RaisedStops.High(this, pt, ps)) (pt, ps) = BareStop(pt, ps); s.At = pt.C.At(ps); s.AtY = pt.HeightAt(ps); at.Add((s, new() { (pt, ps) }, null)); } else if (m.Kind is TransitKind.Train or TransitKind.Subway) { if (!Buildings.TryGetValue(s.B, out var b) || !Serves(b, m.Kind)) { b = Civics.Where(x => Serves(x, m.Kind) && x.Center.DistanceTo(s.P) < 30).FirstOrDefault(); if (b != null) s.B = b.Id; } if (b == null || b.State != BuildState.Active || !b.Powered) { s.Lost = true; continue; } s.P = b.Center; var spots = TracksOf(b); if (spots.Count == 0) { s.Lost = true; continue; } at.Add((s, spots, b)); }
            else { if (Berth(m.Kind, s.P, 14) is not { } q) { s.Lost = true; continue; } s.At = q.e.C.At(q.s); s.AtY = q.e.HeightAt(q.s); at.Add((s, new() { q }, null)); }
        }
        if (at.Count < 2) { m.Trouble = m.Stops.Count < 2 ? "Needs two stops" : m.Kind is TransitKind.Train or TransitKind.Subway ? m.Stops.Any(s => Buildings.GetValueOrDefault(s.B)?.State == BuildState.Construction) ? Soon + "stations are finished" : "Its stations are closed, without power or gone" : "The streets under its stops are gone"; return; }
        bool loop = m.Loop && at.Count > 2; var order = Enumerable.Range(0, at.Count).ToList(); if (!loop) for (int i = at.Count - 2; i > 0; i--) order.Add(i); var use = new (RoadEdge e, float s)[at.Count]; var legs = new List<(int a, int b, List<(RoadEdge e, byte d)> way, float t)>(); byte came = 2; bool rail = m.Kind != TransitKind.Bus;
        static float Real(List<(RoadEdge e, byte d)> way, byte came, float cost, float t) => came < 2 && way[0].d != came ? t - Math.Max(0, cost - Turning) : t; // turning back is made expensive so that it is rare
        // A ring: all the way round at once, so that it closes in the direction it began with and only turns back where any other way is much longer.
        List<(int a, int b, List<(RoadEdge e, byte d)> way, float t)> Ring(out float least)
        {
            least = 1e8f; int n = at.Count; float turn = TurnCost(m.Kind, false); var ways = new (List<(RoadEdge e, byte d)> way, float t)[n, 2, 2]; for (int i = 0; i < n; i++) { var (a, sa) = at[i].spots[0]; var (b, sb) = at[(i + 1) % n].spots[0]; for (byte p = 0; p < 2; p++) for (byte q = 0; q < 2; q++) { var w = WayFor(m.Kind, a, sa, b, sb, p, turn, out float t, q); ways[i, p, q] = (w, w == null ? 1e9f : t); } }
            int[] dirs = null; for (int s = 0; s < 2; s++) { var c = new[] { s == 0 ? 0f : 1e9f, s == 1 ? 0f : 1e9f }; var back = new int[n, 2]; for (int i = 0; i < n; i++) { var next = new float[2]; for (int q = 0; q < 2; q++) { float x0 = c[0] + ways[i, 0, q].t, x1 = c[1] + ways[i, 1, q].t; back[i, q] = x1 < x0 ? 1 : 0; next[q] = Math.Min(x0, x1); } c = next; } if (c[s] < least) { least = c[s]; dirs = new int[n + 1]; dirs[n] = s; for (int i = n - 1; i >= 0; i--) dirs[i] = back[i, dirs[i + 1]]; } }
            if (dirs == null) return null; var l = new List<(int, int, List<(RoadEdge, byte)>, float)>(); for (int i = 0; i < n; i++) { var (w, t) = ways[i, dirs[i], dirs[i + 1]]; l.Add((i, (i + 1) % n, w, Real(w, (byte)dirs[i], turn, t))); } return l;
        }
        bool one = at.All(x => x.spots.Count == 1), round = false; if (loop && one && Ring(out _) is { } closed) { round = true; legs = closed; for (int i = 0; i < at.Count; i++) use[i] = at[i].spots[0]; }
        for (int pass = 0; pass < 2 && !round; pass++)
        {
            legs.Clear(); for (int i = 0; i < order.Count; i++)
            {
                int a = order[i], b = order[(i + 1) % order.Count]; bool end = !loop && (a == 0 || a == at.Count - 1); float turn = TurnCost(m.Kind, end); /* a streetcar only turns back in the street where no roundabout and no rails around a block lead back near by */ List<(RoadEdge, byte)> way = null; float bt = 1e9f; if (i == 0 && pass == 0) foreach (var sp in at[a].spots) foreach (var tp in at[b].spots) { var w = WayFor(m.Kind, sp.e, sp.s, tp.e, tp.s, came, turn, out float t); if (w != null && t < bt) { bt = t; way = w; use[a] = sp; use[b] = tp; } }
                if (way == null && use[a].e != null) { bool known = use[b].e != null; foreach (var tp in known ? new List<(RoadEdge e, float s)> { use[b] } : at[b].spots) { var w = WayFor(m.Kind, use[a].e, use[a].s, tp.e, tp.s, came, turn, out float t); if (w != null && t < bt) { bt = t; way = w; use[b] = tp; } } }
                if (way == null) { m.Trouble = $"No way from stop {a + 1} to stop {b + 1}{(rail ? " on the tracks" : "")}"; at[b].s.Lost = true; m.Runs = null; return; } legs.Add((a, b, way, Real(way, came, turn, bt))); came = way[^1].Item2;
            }
        }
        // Rails around a block: with stops on all sides of it a streetcar just goes round and round, whether or not the line was closed by hand.
        if (!loop && m.Kind == TransitKind.Streetcar && at.Count > 2 && one && Ring(out float once) is { } circle && once < 900 && once + 16 * at.Count < 0.7f * (legs.Sum(l => l.t) + 16 * legs.Count)) { loop = true; legs = circle; }
        var line = new TransitLine { Id = Lines.Count, Kind = m.Kind, Name = m.Name, Paint = m.Paint, Mine = m, Ring = loop }; float extra = m.Kind switch { TransitKind.Train => 34, TransitKind.Subway => 28, TransitKind.Streetcar => 16, _ => 14 }; var stops = new Stop[at.Count]; for (int i = 0; i < at.Count; i++) { stops[i] = new Stop { Id = 1 << 30 | m.Id << 10 | i, Kind = m.Kind, Line = line.Id, P = at[i].b?.Center ?? use[i].e.C.At(use[i].s), Track = use[i].e, S = use[i].s, Road = at[i].b?.Edge ?? StreetBy(m.Kind, use[i].e, use[i].s), B = at[i].b, Name = at[i].b?.Name ?? StopName(StreetBy(m.Kind, use[i].e, use[i].s), use[i].s) }; line.Stops.Add(stops[i]); Stops.Add(stops[i]); }
        float go = 0; byte was = legs[^1].way[^1].d; foreach (var (a, b, way, _) in legs) { line.Calls.Add((go, stops[a])); if (!stops[a].Next.Any(x => x.to == stops[b])) stops[a].Next.Add((stops[b], TimeOf(way, stops[a].S, stops[b].S, was, m.Kind) + extra, way)); line.Real += stops[a].Next.Find(x => x.to == stops[b]).time; line.Slow += Slower(way, stops[a].S, stops[b].S, m.Kind); was = way[^1].d; for (int i = 0; i < way.Count; i++) { var (e, d) = way[i]; float s0 = i == 0 ? stops[a].S : d == 0 ? 0 : e.Length, s1 = i == way.Count - 1 ? stops[b].S : d == 0 ? e.Length : 0; line.At.Add(go); line.Way.Add((e, d, s0, s1)); go += MathF.Abs(s1 - s0); } } line.Length = go; line.Timetable(); line.Fold(); if (m.Kind == TransitKind.Train) line.Outside = ReachesOut(stops[0]); m.Runs = line; Lines.Add(line);
    }
    /// <summary>The tracks through a station: one, or two that cross at a transfer station.</summary>
    List<(RoadEdge e, float s)> TracksOf(Building b) { var l = new List<(RoadEdge, float)>(); foreach (var p in TrackPoints(b)) if (Rail.Nearest(p, b.Civic.Stop == RoadKind.Subway ? 12 : 7, out float s, e => e.T.Kind == b.Civic.Stop) is { } t && !l.Any(x => x.Item1 == t)) l.Add((t, s)); return l; }
    /// <summary>"Maple Street at 5th" for a stop near a corner.</summary>
    static string StopName(RoadEdge e, float s) { var n = s > e.Length / 2 ? e.B : e.A; var o = n.Edges.FirstOrDefault(x => x.Name != e.Name && !x.T.IsPath); return o == null ? e.Name : $"{e.Name} at {o.Name}"; }

    // ------------------------------------------------------------ buses that ran by themselves before version 7

    /// <summary>
    /// A new depot used to start a few lines on its own, between the neighborhoods that send each other the most people, with a stop about
    /// every 330 metres. Only for opening old cities (TakeOverAutomatic).
    /// </summary>
    void PlanBuses()
    {
        var depots = Civics.Where(b => b.Look == Look.BusDepot && b.State == BuildState.Active && b.Powered && b.Edge != null).OrderBy(b => b.Id).ToList(); int key = 17; foreach (var d in depots) key = key * 31 + d.Id; bool gone = _autoBus.Any(l => l.Stops.Any(s => Net.Nearest(s.P, 14, out _, BusRoad) == null)); if (key == _autoFor.depots && !gone && (RoadsVersion == _autoFor.roads && Day - _autoAt < 180 || Day - _autoAt < 60)) return; _autoFor = (key, RoadsVersion); _autoAt = Day; _autoBus.Clear(); int id = 0; var left = Hoods.ToDictionary(h => h, h => h.People + h.Jobs);
        foreach (var dep in depots)
        {
            float reach = 1700 + 900 * Math.Min(1.2f, Fund(dep.Civic)); var near = Hoods.Where(h => h.Center.DistanceTo(dep.Center) < reach && h.Edges.Any(BusRoad)).ToList(); int most = Math.Clamp((int)MathF.Ceiling(near.Sum(h => left[h]) / 5000), 1, 7); if (near.Count == 0) continue;
            for (int k = 0; k < most; k++)
            {
                var a = near.OrderByDescending(h => left[h]).First(); if (left[a] < 60 && k > 0) break; Hood b = null; float bs = 0; foreach (var h in near) { float far = h.Center.DistanceTo(a.Center); if (h == a || far < 500 || far > 3800) continue; float s = (left[h] + 0.25f * (h.People + h.Jobs) + 2 * (Flow(a, h) + Flow(h, a))) * MathF.Exp(-MathF.Abs(far - 1700) / 1600); if (s > bs) { bs = s; b = h; } } var ea = Middle(a); var eb = b != null ? Middle(b) : a.Edges.Where(BusRoad).OrderByDescending(e => e.C.At(e.Length / 2).DistanceSquaredTo(ea.C.At(ea.Length / 2))).First(); if (ea == eb) { left[a] = 0; continue; }
                var way = WayFor(TransitKind.Bus, ea, ea.Length / 2, eb, eb.Length / 2, 2, 0, out _); if (way == null) { left[a] *= 0.2f; continue; } var l = new MyLine { Id = 900 + id, Kind = TransitKind.Bus, Auto = true, Name = $"Bus {++id}", Paint = (byte)((id * 3 + 1) % 8) }; float since = 1e9f; foreach (var (e, d) in way) { if (BusRoad(e) && e.Length > 45 && since + e.Length / 2 > 310 && !e.BridgeAt(e.Length / 2)) { var p = e.C.At(e.Length / 2); l.Stops.Add(new LineStop { P = p, Y = e.HeightAt(e.Length / 2) }); since = e.Length / 2; } else since += e.Length; if (e.Hood != null && left.ContainsKey(e.Hood)) left[e.Hood] *= 0.86f; }
                left[a] *= 0.35f; if (b != null) left[b] *= 0.45f; if (l.Stops.Count > 1) _autoBus.Add(l);
            }
        }
        static RoadEdge Middle(Hood h) => h.Edges.Where(BusRoad).OrderBy(e => e.C.At(e.Length / 2).DistanceSquaredTo(h.Center) / (1 + e.T.Rank)).First();
    }

    // ------------------------------------------------------------ vehicles and timetables

    /// <summary>
    /// How many vehicles every line gets and how often they come: enough for its timetable, and enough that nobody is left behind at the fullest stop (about 70% of all
    /// places taken there in the busiest hour). A depot can only send out so many: when it runs out, the emptiest lines give some up first.
    /// </summary>
    void RunLines()
    {
        float fund = Math.Max(0.3f, Funding["Transit"]); foreach (var l in Lines)
        {
            float want = (l.Kind switch { TransitKind.Train => 260, TransitKind.Subway => 150, TransitKind.Streetcar => 150, _ => 300 }) / fund; int room = Math.Max(1, (int)(l.Length / (l.Kind == TransitKind.Train ? 320 : l.Kind == TransitKind.Subway ? 160 : 110))), usual = (int)MathF.Ceiling(l.Trip / want); float load = l.Mine?.Load ?? 0; if (load <= 0) load = CrowdOn(l).full * usual;
            l.Vehicles = l.Calls.Count == 0 ? 0 : Math.Clamp(l.Mine is { Vehicles: > 0 } m ? m.Vehicles : Math.Max(usual, (int)MathF.Ceiling(load / 0.7f)), 1, Math.Min(40, room));
        }
        foreach (var k in new[] { TransitKind.Bus, TransitKind.Streetcar })
        {
            var ls = Lines.Where(l => l.Kind == k && l.Vehicles > 0).ToList(); int over = ls.Sum(l => l.Vehicles) - Garage(k); for (; over > 0; over--) { var l = ls.Where(l => l.Vehicles > 1).OrderBy(l => ((l.Mine?.Load ?? 0) + 0.05f) / (l.Vehicles - 1)).FirstOrDefault(); if (l == null) break; l.Vehicles--; }
        }
        foreach (var l in Lines) l.Headway = l.Vehicles > 0 ? l.Trip / l.Vehicles : 9999;
    }
    /// <summary>Vehicles that are out, and how many the depots could send.</summary>
    public (int now, int most) FleetOf(TransitKind k) => (Lines.Where(l => l.Kind == k).Sum(l => l.Vehicles), Garage(k));
    /// <summary>Every stop in a street with its place on the kerb, for drawing: on both sides when vehicles call both ways.</summary>
    public IEnumerable<(Stop s, byte way)> StreetStops() { var seen = new HashSet<(int, int, byte)>(); foreach (var l in Lines) if (l.Kind is TransitKind.Bus or TransitKind.Streetcar && l.Calls.Count > 0) for (int i = 0; i < l.Calls.Count; i++) { var s = l.Calls[i].stop; int j = l.At.FindIndex(a => a >= l.Calls[i].at - 0.01f); foreach (byte d in new[] { j >= 0 && j < l.Way.Count && l.Way[j].e == s.Track ? l.Way[j].d : (byte)0, l.Way[(j - 1 + l.Way.Count) % l.Way.Count] is var w && w.e == s.Track ? w.d : (byte)9 }) if (d < 2 && seen.Add((s.Track.Id, (int)(s.S / 12), d))) yield return (s, d); } }

    internal void WriteLines(System.IO.BinaryWriter w) { w.Write(_nextLine); w.Write(MyLines.Count); foreach (var l in MyLines) { w.Write(l.Id); w.Write((byte)l.Kind); w.Write(l.Name); w.Write(l.Paint); w.Write((byte)((l.Loop ? 1 : 0) | (l.Paused ? 2 : 0))); w.Write((byte)l.Vehicles); w.Write(l.Stops.Count); foreach (var s in l.Stops) { w.Write(s.P.X); w.Write(s.P.Y); w.Write(s.Y); w.Write(s.B); } } }
    internal void ReadLines(System.IO.BinaryReader r) { _nextLine = r.ReadInt32(); MyLines.Clear(); for (int n = r.ReadInt32(); n > 0; n--) { var l = new MyLine { Id = r.ReadInt32(), Kind = (TransitKind)r.ReadByte(), Name = r.ReadString(), Paint = r.ReadByte() }; byte f = r.ReadByte(); l.Loop = (f & 1) > 0; l.Paused = (f & 2) > 0; l.Vehicles = r.ReadByte(); for (int k = r.ReadInt32(); k > 0; k--) l.Stops.Add(new LineStop { P = new Vector2(r.ReadSingle(), r.ReadSingle()) + SaveGame.Move, Y = r.ReadSingle(), B = r.ReadInt32() }); MyLines.Add(l); } LinesVersion++; }
}
