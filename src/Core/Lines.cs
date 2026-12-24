using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>A line somebody drew: which stops in which order. Everything else follows from the streets and tracks between them.</summary>
public sealed class MyLine
{
    public int Id; public TransitKind Kind; public string Name = ""; public byte Paint; /// <summary>Goes round and round instead of there and back.</summary>
    public bool Loop; public bool Paused; /// <summary>Started by a depot on its own, until the player makes lines of this kind.</summary>
    public bool Auto; /// <summary>Vehicles the player wants on it, or 0 to let the line decide.</summary>
    public int Vehicles; public readonly List<LineStop> Stops = new(); /// <summary>What keeps it from running, or null.</summary>
    public string Trouble; public TransitLine Runs;
}
/// <summary>Where a line calls: a place on a street, or a station.</summary>
public sealed class LineStop { public Vector2 P; public float Y; /* id of the station building, 0 for a stop in the street */ public int B; public bool Lost; }

public sealed partial class City
{
    public readonly List<MyLine> MyLines = new(); public int LinesVersion; int _nextLine = 1; readonly List<MyLine> _autoBus = new(); (int depots, int roads) _autoFor = (-1, -1); double _autoAt = -999;
    /// <summary>Lines of this kind that are in force: the player's own, or what runs by itself.</summary>
    public bool OwnLines(TransitKind k) => MyLines.Any(l => l.Kind == k);
    public MyLine NewLine(TransitKind k) { var l = new MyLine { Id = _nextLine++, Kind = k, Paint = (byte)Enumerable.Range(0, 8).OrderBy(c => MyLines.Count(x => x.Paint == c)).First() }; int n = 1; string w = KindName(k); while (MyLines.Any(x => x.Name == $"{w} {n}")) n++; l.Name = $"{w} {n}"; MyLines.Add(l); LinesVersion++; return l; }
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
        var e = Net.Nearest(p, 16, out float s, x => k == TransitKind.Bus ? BusRoad(x) : x.Has(RoadOpt.Tram)); if (e == null) { why = k == TransitKind.Bus ? "Click a street" : "Click a street with streetcar rails"; return null; } float room = Math.Min(e.Length / 2, k == TransitKind.Bus ? 14 : 20); s = Math.Clamp(s, room, e.Length - room); if (e.BridgeAt(s)) { why = "No stops on a bridge"; return null; } return new LineStop { P = e.C.At(s), Y = e.HeightAt(s) };
    }
    static bool BusRoad(RoadEdge e) => !e.T.IsPath && !e.T.Fast; static bool Serves(Building b, TransitKind k) => b.Civic?.Stop is { } r && KindOf(r) == k;
    int Garage(TransitKind k) { Look l = k == TransitKind.Bus ? Look.BusDepot : Look.TramDepot; float n = 0; foreach (var b in Buildings.Values) if (b.Look == l && b.State == BuildState.Active && b.Powered) n += (k == TransitKind.Bus ? 45 : 30) * Math.Min(1.2f, Fund(b.Civic)); return (int)n; }

    // ------------------------------------------------------------ from stops to a round trip

    /// <summary>The quickest way for a vehicle from one place on a road or track to another. "came" is the direction it arrived in, 2 when it is free to choose.</summary>
    List<(RoadEdge e, byte d)> WayFor(TransitKind k, RoadEdge a, float sa, RoadEdge b, float sb, byte came, float turnCost, out float time)
    {
        time = 1e9f; var best = new Dictionary<(RoadEdge, byte), float>(); var from = new Dictionary<(RoadEdge, byte), (RoadEdge, byte)>(); var q = new PriorityQueue<(RoadEdge e, byte d), float>(); (RoadEdge, byte)? end = null; bool direct = false;
        for (byte d = 0; d < 2; d++)
        {
            if (d == 1 && a.T.OneWay) continue; float c = came < 2 && d != came ? turnCost : 0; if (a == b && (d == 0 ? sb > sa + 1 : sb < sa - 1)) { float t = c + RideTime(a, d, MathF.Abs(sb - sa), k); if (t < time) { time = t; end = (a, d); direct = true; } continue; }
            c += RideTime(a, d, d == 0 ? a.Length - sa : sa, k); best[(a, d)] = c; q.Enqueue((a, d), c);
        }
        while (q.TryDequeue(out var x, out float c))
        {
            if (c > best[x] + 0.01f) continue; if (c >= time || c > 5400) break; var n = x.d == 0 ? x.e.B : x.e.A; var arrive = x.d == 0 ? x.e.C.Dir(x.e.Length) : -x.e.C.Dir(0); int leg = k == TransitKind.Bus && (n.Control == NodeControl.RightOnly || n.Exits.Length > 0) ? Array.FindIndex(n.Legs, l => l.E == x.e && l.AtStart == (x.d == 1)) : -1;
            foreach (var e in n.Edges)
            {
                if (k == TransitKind.Bus ? e.T.IsPath : k == TransitKind.Streetcar ? !e.Has(RoadOpt.Tram) : KindOf(e.T.Kind) != k) continue; byte d = (byte)(e.A == n ? 0 : 1); if (d == 1 && e.T.OneWay) continue; if (e == x.e && (k != TransitKind.Bus || n.Edges.Count > 1)) continue; var leave = d == 0 ? e.C.Dir(0) : -e.C.Dir(e.Length); float dot = arrive.Dot(leave); if (e != x.e && dot < (k is TransitKind.Train or TransitKind.Subway ? 0.9f : k == TransitKind.Streetcar ? -0.3f : -0.8f)) continue; if (leg >= 0) { int to = Array.FindIndex(n.Legs, l => l.E == e && l.AtStart == (d == 0)); if (to >= 0 && !n.May(leg, to)) continue; }
                float at = c + (dot < 0.6f ? 5 : 1) + (e == x.e ? 25 : 0); if (e == b) { float t = at + RideTime(e, d, d == 0 ? sb : e.Length - sb, k); if (t < time) { time = t; end = (e, d); from[(b, (byte)(d + 2))] = x; direct = false; } } float full = at + RideTime(e, d, e.Length, k); if (!best.TryGetValue((e, d), out float old) || full < old - 0.01f) { best[(e, d)] = full; from[(e, d)] = x; q.Enqueue((e, d), full); }
            }
        }
        if (end is not { } z) return null; var way = new List<(RoadEdge, byte)> { z }; if (direct) return way; var at2 = from[(z.Item1, (byte)(z.Item2 + 2))]; for (int g = 0; g < 4000; g++) { way.Add(at2); if (at2.Item1 == a && !from.ContainsKey(at2) || !from.TryGetValue(at2, out var p)) break; at2 = p; } way.Reverse(); return way;
    }

    /// <summary>Turns the player's stops into a line that runs: the way between them, the round trip, and who can ride where.</summary>
    void BuildLine(MyLine m)
    {
        m.Runs = null; m.Trouble = null; foreach (var s in m.Stops) s.Lost = false; if (m.Paused) { m.Trouble = "Paused"; return; } if (m.Kind is TransitKind.Bus or TransitKind.Streetcar && Garage(m.Kind) < 1) { m.Trouble = m.Kind == TransitKind.Bus ? "Needs a bus depot with power" : "Needs a streetcar depot with power"; return; }
        var at = new List<(LineStop s, List<(RoadEdge e, float s)> spots, Building b)>(); foreach (var s in m.Stops)
        {
            if (m.Kind is TransitKind.Train or TransitKind.Subway) { if (!Buildings.TryGetValue(s.B, out var b) || !Serves(b, m.Kind)) { b = Buildings.Values.Where(x => Serves(x, m.Kind) && x.Center.DistanceTo(s.P) < 30).FirstOrDefault(); if (b != null) s.B = b.Id; } if (b == null || b.State != BuildState.Active || !b.Powered) { s.Lost = true; continue; } s.P = b.Center; var spots = TracksOf(b); if (spots.Count == 0) { s.Lost = true; continue; } at.Add((s, spots, b)); }
            else { var e = Net.Nearest(s.P, 14, out float z, x => m.Kind == TransitKind.Bus ? BusRoad(x) : x.Has(RoadOpt.Tram)); if (e == null) { s.Lost = true; continue; } at.Add((s, new() { (e, z) }, null)); }
        }
        if (at.Count < 2) { m.Trouble = m.Stops.Count < 2 ? "Needs two stops" : m.Kind is TransitKind.Train or TransitKind.Subway ? "Its stations are closed, without power or gone" : "The streets under its stops are gone"; return; }
        bool loop = m.Loop && at.Count > 2; var order = Enumerable.Range(0, at.Count).ToList(); if (!loop) for (int i = at.Count - 2; i > 0; i--) order.Add(i); var use = new (RoadEdge e, float s)[at.Count]; var legs = new List<(int a, int b, List<(RoadEdge e, byte d)> way, float t)>(); byte came = 2; bool rail = m.Kind != TransitKind.Bus;
        for (int pass = 0; pass < 2; pass++)
        {
            legs.Clear(); for (int i = 0; i < order.Count; i++)
            {
                int a = order[i], b = order[(i + 1) % order.Count]; bool end = !loop && (a == 0 || a == at.Count - 1); float turn = rail ? m.Kind == TransitKind.Streetcar ? end ? 40 : 70 : end ? 2 : 900 : end ? 70 : 420; /* a streetcar goes on to a roundabout nearby rather than turning back in the street */ List<(RoadEdge, byte)> way = null; float bt = 1e9f; if (i == 0 && pass == 0) foreach (var sp in at[a].spots) foreach (var tp in at[b].spots) { var w = WayFor(m.Kind, sp.e, sp.s, tp.e, tp.s, came, turn, out float t); if (w != null && t < bt) { bt = t; way = w; use[a] = sp; use[b] = tp; } }
                if (way == null && use[a].e != null) { bool known = use[b].e != null; foreach (var tp in known ? new List<(RoadEdge e, float s)> { use[b] } : at[b].spots) { var w = WayFor(m.Kind, use[a].e, use[a].s, tp.e, tp.s, came, turn, out float t); if (w != null && t < bt) { bt = t; way = w; use[b] = tp; } } }
                if (way == null) { m.Trouble = $"No way from stop {a + 1} to stop {b + 1}{(rail ? " on the tracks" : "")}"; at[b].s.Lost = true; m.Runs = null; return; } legs.Add((a, b, way, bt)); came = way[^1].Item2;
            }
        }
        var line = new TransitLine { Id = Lines.Count, Kind = m.Kind, Name = m.Name, Paint = m.Paint, Mine = m }; float extra = m.Kind switch { TransitKind.Train => 34, TransitKind.Subway => 28, TransitKind.Streetcar => 16, _ => 14 }; var stops = new Stop[at.Count]; for (int i = 0; i < at.Count; i++) { stops[i] = new Stop { Id = 1 << 30 | m.Id << 10 | i, Kind = m.Kind, Line = line.Id, P = at[i].b?.Center ?? use[i].e.C.At(use[i].s), Track = use[i].e, S = use[i].s, Road = at[i].b?.Edge ?? use[i].e, B = at[i].b, Name = at[i].b?.Name ?? StopName(use[i].e, use[i].s) }; line.Stops.Add(stops[i]); Stops.Add(stops[i]); }
        float go = 0; foreach (var (a, b, way, t) in legs) { line.Calls.Add((go, stops[a])); if (!stops[a].Next.Any(x => x.to == stops[b])) stops[a].Next.Add((stops[b], t + extra, way)); for (int i = 0; i < way.Count; i++) { var (e, d) = way[i]; float s0 = i == 0 ? stops[a].S : d == 0 ? 0 : e.Length, s1 = i == way.Count - 1 ? stops[b].S : d == 0 ? e.Length : 0; line.At.Add(go); line.Way.Add((e, d, s0, s1)); go += MathF.Abs(s1 - s0); } } line.Length = go; line.Timetable(); line.Fold(); if (m.Kind == TransitKind.Train) line.Outside = ReachesOut(stops[0]); m.Runs = line; Lines.Add(line);
    }
    /// <summary>The tracks through a station: one, or two that cross at a transfer station.</summary>
    List<(RoadEdge e, float s)> TracksOf(Building b) { var l = new List<(RoadEdge, float)>(); foreach (var p in TrackPoints(b)) if (Rail.Nearest(p, b.Civic.Stop == RoadKind.Subway ? 12 : 7, out float s, e => e.T.Kind == b.Civic.Stop) is { } t && !l.Any(x => x.Item1 == t)) l.Add((t, s)); return l; }
    /// <summary>"Maple Street at 5th" for a stop near a corner.</summary>
    static string StopName(RoadEdge e, float s) { var n = s > e.Length / 2 ? e.B : e.A; var o = n.Edges.FirstOrDefault(x => x.Name != e.Name && !x.T.IsPath); return o == null ? e.Name : $"{e.Name} at {o.Name}"; }

    // ------------------------------------------------------------ buses that run by themselves

    /// <summary>
    /// A new depot starts a few lines on its own, between the neighborhoods that send each other the most people, with a stop about
    /// every 330 metres. As soon as the player makes a bus line of their own, only those run.
    /// </summary>
    void PlanBuses()
    {
        var depots = Buildings.Values.Where(b => b.Look == Look.BusDepot && b.State == BuildState.Active && b.Powered && b.Edge != null).OrderBy(b => b.Id).ToList(); int key = 17; foreach (var d in depots) key = key * 31 + d.Id; bool gone = _autoBus.Any(l => l.Stops.Any(s => Net.Nearest(s.P, 14, out _, BusRoad) == null)); if (key == _autoFor.depots && !gone && (RoadsVersion == _autoFor.roads && Day - _autoAt < 180 || Day - _autoAt < 60)) return; _autoFor = (key, RoadsVersion); _autoAt = Day; _autoBus.Clear(); int id = 0; var left = Hoods.ToDictionary(h => h, h => h.People + h.Jobs);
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

    /// <summary>How many vehicles every line gets and how often they come. A depot can only send out so many.</summary>
    void RunLines()
    {
        float fund = Math.Max(0.3f, Funding["Transit"]); foreach (var l in Lines)
        {
            float want = (l.Kind switch { TransitKind.Train => 260, TransitKind.Subway => 150, TransitKind.Streetcar => 150, _ => 300 }) / fund; int room = Math.Max(1, (int)(l.Length / (l.Kind == TransitKind.Train ? 320 : l.Kind == TransitKind.Subway ? 160 : 110))); l.Vehicles = l.Calls.Count == 0 ? 0 : Math.Clamp(l.Mine is { Vehicles: > 0 } m ? m.Vehicles : (int)MathF.Ceiling(l.Trip / want * Math.Clamp(CrowdOn(l).full * 1.15f, 1, 2.5f)) /* more of them where people are left behind */, 1, Math.Min(40, room));
        }
        foreach (var k in new[] { TransitKind.Bus, TransitKind.Streetcar }) { var ls = Lines.Where(l => l.Kind == k).ToList(); int all = ls.Sum(l => l.Vehicles), max = Garage(k); if (all > max && all > 0) foreach (var l in ls) l.Vehicles = Math.Max(1, (int)(l.Vehicles * (float)max / all)); }
        foreach (var l in Lines) l.Headway = l.Vehicles > 0 ? l.Trip / l.Vehicles : 9999;
    }
    /// <summary>Every stop in a street with its place on the kerb, for drawing: on both sides when vehicles call both ways.</summary>
    public IEnumerable<(Stop s, byte way)> StreetStops() { var seen = new HashSet<(int, int, byte)>(); foreach (var l in Lines) if (l.Kind is TransitKind.Bus or TransitKind.Streetcar && l.Calls.Count > 0) for (int i = 0; i < l.Calls.Count; i++) { var s = l.Calls[i].stop; int j = l.At.FindIndex(a => a >= l.Calls[i].at - 0.01f); foreach (byte d in new[] { j >= 0 && j < l.Way.Count && l.Way[j].e == s.Track ? l.Way[j].d : (byte)0, l.Way[(j - 1 + l.Way.Count) % l.Way.Count] is var w && w.e == s.Track ? w.d : (byte)9 }) if (d < 2 && seen.Add((s.Track.Id, (int)(s.S / 12), d))) yield return (s, d); } }

    internal void WriteLines(System.IO.BinaryWriter w) { w.Write(_nextLine); w.Write(MyLines.Count); foreach (var l in MyLines) { w.Write(l.Id); w.Write((byte)l.Kind); w.Write(l.Name); w.Write(l.Paint); w.Write((byte)((l.Loop ? 1 : 0) | (l.Paused ? 2 : 0))); w.Write((byte)l.Vehicles); w.Write(l.Stops.Count); foreach (var s in l.Stops) { w.Write(s.P.X); w.Write(s.P.Y); w.Write(s.Y); w.Write(s.B); } } }
    internal void ReadLines(System.IO.BinaryReader r) { _nextLine = r.ReadInt32(); MyLines.Clear(); for (int n = r.ReadInt32(); n > 0; n--) { var l = new MyLine { Id = r.ReadInt32(), Kind = (TransitKind)r.ReadByte(), Name = r.ReadString(), Paint = r.ReadByte() }; byte f = r.ReadByte(); l.Loop = (f & 1) > 0; l.Paused = (f & 2) > 0; l.Vehicles = r.ReadByte(); for (int k = r.ReadInt32(); k > 0; k--) l.Stops.Add(new LineStop { P = new Vector2(r.ReadSingle(), r.ReadSingle()), Y = r.ReadSingle(), B = r.ReadInt32() }); MyLines.Add(l); } LinesVersion++; }
}
