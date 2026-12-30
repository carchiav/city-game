using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>One more stop of a line, and everything that has to be built so that vehicles can call there: a depot, rails, a station and its track.</summary>
public sealed class LineStep
{
    public TransitKind Kind; public LineStop Stop; /* why it can't be, in words that say what would do */ public string Error;
    public City.Placement Depot, Station; public List<RoadEdge> Rails = new(); public readonly List<RoadPlan> Tracks = new();
    /// <summary>To build it, and what the new buildings cost a month. Buildings that have to go.</summary>
    public double Cost, Monthly; public int Lost;
    /// <summary>The streets or tracks between it and its neighbors on the line, as far as they are there.</summary>
    public readonly List<List<(RoadEdge e, byte d)>> Ways = new(); public readonly List<float> From = new(), To = new(); /* seconds with today's traffic, and meters, for each neighbor */ public readonly List<(float t, float m)> Legs = new();
    public bool Ok => Error == null; public bool Builds => Depot != null || Station != null || Rails.Count > 0 || Tracks.Count > 0;
    /// <summary>What is built, in a few words: "a station and track".</summary>
    public string What(bool two = false /* the first station of the line is built with the second */) { var l = new List<string>(); if (Depot != null) l.Add("a depot"); if (Station != null && two) l.Add("two stations"); else if (Station != null || two) l.Add("a station"); if (Tracks.Count > 0) l.Add(Kind == TransitKind.Train ? "track" : "a tunnel"); if (Rails.Count > 0) l.Add("rails"); return l.Count < 2 ? string.Concat(l) : string.Join(", ", l.Take(l.Count - 1)) + " and " + l[^1]; }
}

public sealed partial class City
{
    // ------------------------------------------------------------ taking back what was done to a line

    /// <summary>How a line was, so that a step can be taken back. No stops: it was not there.</summary>
    public sealed record LineMemo(int Id, TransitKind Kind, string Name, byte Paint, bool Loop, bool Paused, int Vehicles, (Vector2 p, float y, int b)[] Stops);
    static LineMemo Memo(MyLine l) => new(l.Id, l.Kind, l.Name, l.Paint, l.Loop, l.Paused, l.Vehicles, l.Stops.Select(s => (s.P, s.Y, s.B)).ToArray());
    static bool SameStops(LineMemo m, MyLine l) => l == null ? m.Stops.Length == 0 : m.Stops.Length == l.Stops.Count && m.Loop == l.Loop && m.Stops.Zip(l.Stops).All(x => x.First.p.DistanceSquaredTo(x.Second.P) < 4 || x.First.b != 0 && x.First.b == x.Second.B);
    /// <summary>Changes a line, or makes or deletes one, so that Ctrl+Z brings it back as it was.</summary>
    public void ChangeLine(MyLine l, Action change)
    {
        bool there = MyLines.Contains(l); var was = Memo(l); if (!there) was = was with { Stops = Array.Empty<(Vector2, float, int)>() }; change(); LineChanged();
        var now = Memo(l); if (!MyLines.Contains(l)) now = now with { Stops = Array.Empty<(Vector2, float, int)>() }; if (_group != null) { _group.LineWas.Add((was, now)); _group.Any = true; } else if (!NoUndo) { SealUndo(); var u = new UndoStep { What = "line" }; u.LineWas.Add((was, now)); Keep(u); }
    }
    public void DeleteLine(MyLine l) => ChangeLine(l, () => { MyLines.Remove(l); l.Runs = null; });
    /// <summary>Whether another player has changed one of these lines since.</summary>
    bool LinesMoved(UndoStep u) { var last = new Dictionary<int, LineMemo>(); foreach (var (_, now) in u.LineWas) last[now.Id] = now; return last.Values.Any(m => !SameStops(m, MyLines.Find(l => l.Id == m.Id))); }
    void LinesBack(UndoStep u)
    {
        if (u.LineWas.Count == 0) return; foreach (var (was, _) in Enumerable.Reverse(u.LineWas))
        {
            var l = MyLines.Find(x => x.Id == was.Id); if (was.Stops.Length == 0) { if (l != null) { MyLines.Remove(l); l.Runs = null; } continue; }
            if (l == null) { l = new MyLine { Id = was.Id }; int at = MyLines.FindIndex(x => x.Id > was.Id); MyLines.Insert(at < 0 ? MyLines.Count : at, l); }
            l.Kind = was.Kind; l.Name = was.Name; l.Paint = was.Paint; l.Loop = was.Loop; l.Paused = was.Paused; l.Vehicles = was.Vehicles; l.Load = 0; l.Stops.Clear(); foreach (var (p, y, b) in was.Stops) l.Stops.Add(new LineStop { P = p, Y = y, B = b, At = p, AtY = y });
        }
        LineChanged();
    }

    // ------------------------------------------------------------ what a stop needs

    static Look DepotOf(TransitKind k) => k == TransitKind.Bus ? Look.BusDepot : Look.TramDepot; static bool OnStreet(TransitKind k) => k is TransitKind.Bus or TransitKind.Streetcar;
    static CivicDef StationOf(TransitKind k) => CivicDef.Of(k == TransitKind.Train ? Look.TrainStation : Look.SubwayStation);
    bool HasDepot(TransitKind k) => Buildings.Values.Any(b => b.Look == DepotOf(k) && b.State is BuildState.Active or BuildState.Construction);
    /// <summary>Why no vehicle of this kind can go out, in words that say what helps.</summary>
    string NoDepot(TransitKind k)
    {
        string n = k == TransitKind.Bus ? "bus" : "streetcar"; var l = Buildings.Values.Where(b => b.Look == DepotOf(k)).ToList(); return l.Any(b => b.State == BuildState.Construction) ? Soon + "depot is finished" : l.Any(b => b.State == BuildState.Active) ? $"The {n} depot has no power" : $"Needs a {n} depot with power";
    }
    const string Soon = "Starts when the "; /// <summary>The line only waits for builders.</summary>
    public static bool OnlyWaits(MyLine l) => l.Trouble?.StartsWith(Soon) == true;
    readonly Dictionary<TransitKind, (int roads, int builds, Vector2 near, Placement at)> _depotFor = new();
    /// <summary>The nearest free place for a depot. It takes houses only where nothing else is near.</summary>
    Placement DepotNear(TransitKind k, Vector2 near)
    {
        if (_depotFor.TryGetValue(k, out var had) && had.roads == RoadsVersion && had.builds == Buildings.Count && had.near.DistanceTo(near) < 60) return had.at;
        var def = CivicDef.Of(DepotOf(k)); Placement best = null; for (int r = 2; r < 34 && best is not { Lost: 0 }; r += r < 12 ? 1 : 2) for (int a = 0; a < 12; a++) { var p = PlanCivic(def, near + Curve2.Unit(a * MathF.PI / 6 + r) * r * 16); if (p.Error is not (null or "Not enough money") || best != null && p.Lost >= best.Lost) continue; best = p; if (p.Lost == 0) break; }
        _depotFor[k] = (RoadsVersion, Buildings.Count, near, best); return best;
    }
    /// <summary>A place for a new station by this spot: right there, or a few steps on where that saves houses or something stands in the way.</summary>
    Placement StationNear(TransitKind k, Vector2 p, out string why, bool again = false)
    {
        var def = StationOf(k); why = null; Placement best = null; float bs = 1e9f; for (int i = 0; i < 25; i++)
        {
            float off = i == 0 ? 0 : i < 9 ? 24 : i < 17 ? 48 : 72; var pl = PlanCivic(def, p + Curve2.Unit(i * MathF.PI / 4) * off); if (pl.Error is not (null or "Not enough money")) { why ??= pl.Error; continue; } float s = off + pl.Lost * 25; if (s < bs) { bs = s; best = pl; } if (bs < 1) break;
        }
        if (best == null && !again && Net.Nearest(p, 160, out float at, e => BusRoad(e)) is { } road) { best = StationNear(k, road.C.At(at), out string more, true); why = more ?? why; } if (best != null) why = null; return best; // clicked between streets: by the nearest one
    }

    /// <summary>The ends of the tracks through a station, or through one that is only planned: where a track can go on, and which way.</summary>
    List<(Vector2 p, Vector2 dir, RoadNode n, RoadEdge e)> EndsOf(LineStop s, Placement pl)
    {
        var l = new List<(Vector2, Vector2, RoadNode, RoadEdge)>(); void Both(RoadEdge e) { l.Add((e.A.P, -e.C.Dir(0), e.A, e)); l.Add((e.B.P, e.C.Dir(e.Length), e.B, e)); }
        if (pl == null) { if (Buildings.TryGetValue(s.B, out var b)) foreach (var (e, _) in TracksOf(b)) Both(e); else if (Rail.Nearest(s.P, 14, out float at, x => x.T.Kind == RoadKind.Rail) is { } t) Both(t); return l; }
        var dir = (pl.Quad[1] - pl.Quad[0]).Normalized(); var mid = (pl.Quad[0] + pl.Quad[2]) / 2; float half = pl.Quad[0].DistanceTo(pl.Quad[1]) / 2; if (pl.Def.Stop == RoadKind.Subway) { if (TunnelAt(mid, dir) is { } on) { Both(on); return l; } half = Platform; } else mid += (pl.Quad[0] - pl.Quad[3]).Normalized() * pl.Def.TrackZ;
        l.Add((mid - dir * half, -dir, null, null)); l.Add((mid + dir * half, dir, null, null)); return l;
    }
    static Vector2 MidOf(LineStop s, Placement pl) => pl == null ? s.P : (pl.Quad[0] + pl.Quad[2]) / 2;
    /// <summary>Which end of its station a train comes in by, so that the track goes on at the other one.</summary>
    RoadNode CameBy(TransitKind k, LineStop s, LineStop from)
    {
        if (!Spots(k, s, out var a) || !Spots(k, from, out var b)) return null; List<(RoadEdge e, byte d)> best = null; float bt = 1e9f; foreach (var x in b) foreach (var y in a) if (WayFor(k, x.e, x.s, y.e, y.s, 2, 2, out float t) is { } w && t < bt) { bt = t; best = w; } return best == null ? null : best[^1].d == 0 ? best[^1].e.A : best[^1].e.B;
    }
    bool Spots(TransitKind k, LineStop s, out List<(RoadEdge e, float s)> l) { l = new(); if (OnStreet(k)) { if (Berth(k, s.P, 14, true) is { } q) l.Add(q); } else if (Buildings.TryGetValue(s.B, out var b)) l.AddRange(TracksOf(b)); else if (Rail.Nearest(s.P, 14, out float at, x => x.T.Kind == RoadKind.Rail) is { } t) l.Add((t, at)); return l.Count > 0; }

    /// <summary>More houses than this in the way of a railway: the player should say where it goes.</summary>
    const int MostHouses = 8;
    /// <summary>A track or tunnel in one sweep between two stations. It leaves by the end the train does not come in by.</summary>
    RoadPlan TrackBetween(TransitKind k, LineStop a, Placement pa, RoadNode notA, LineStop b, Placement pb, RoadNode notB, out string why)
    {
        why = null; var type = RoadType.Of(k == TransitKind.Train ? RoadKind.Rail : RoadKind.Subway); float far = MidOf(a, pa).DistanceTo(MidOf(b, pb)), least = type.MinRadius + 2; var all = new List<(float s, List<Curve2> c)>();
        foreach (var x in EndsOf(a, pa)) foreach (var y in EndsOf(b, pb))
        {
            if (x.n != null && (x.n == notA || x.n == y.n) || y.n != null && y.n == notB) continue; var c = PathMaker.Smooth(x.p, x.dir, y.p, -y.dir); if (c == null || c[0].Dir(0).Dot(x.dir) < 0.99f || c[^1].Dir(c[^1].Length).Dot(-y.dir) < 0.99f || c.Exists(q => q.IsArc && q.R < least)) continue;
            float len = c.Sum(q => q.Length), turn = c.Sum(q => q.IsArc ? MathF.Abs(q.Sweep) : 0); if (len > far * 2 + 200 || turn > 4.2f) continue; all.Add((len + turn * 120 + (x.n?.Edges.Count > 1 ? 300 : 0) + (y.n?.Edges.Count > 1 ? 300 : 0), c));
        }
        string way = k == TransitKind.Train ? "track" : "tunnel"; if (all.Count == 0) { why = $"No room for the {way} to bend. Click a spot further away, or more in line with the last station"; return null; }
        foreach (var (_, c) in all.OrderBy(q => q.s).Take(4)) { var plan = RailPlanner.Plan(c, type, 0, 0); if (plan.Ok && plan.Demolished <= MostHouses) return plan; why ??= plan.Ok ? $"The track would go through {plan.Demolished} buildings. Lay it around them with Railway, then click here again" : $"The {way} can't go this way: {char.ToLower(plan.Error[0])}{plan.Error[1..]}"; } return null;
    }

    /// <summary>
    /// What it takes to put a stop here into a line. "first": the stop that was clicked before, while there is no line yet. "at": which place it gets, "swap": instead of the stop that has it now.
    /// Nothing is built and nothing changes.
    /// </summary>
    public LineStep PlanStop(TransitKind k, MyLine l, LineStep first, int at, Vector2 p, bool swap = false)
    {
        var x = new LineStep { Kind = k }; if (l == null && first == null) at = 0; var on = l?.Stops ?? (first != null ? new List<LineStop> { first.Stop } : new()); at = Math.Clamp(at, 0, on.Count);
        if (OnStreet(k)) { if ((Berth(k, p, 16, true) ?? Berth(k, p, 45, true)) is not { } q) { x.Error = "Click a street"; return x; } if (q.e.BridgeAt(q.s)) { x.Error = "No stops on a bridge"; return x; } var c = q.e.C.At(q.s); float y = q.e.HeightAt(q.s); x.Stop = new LineStop { P = c, Y = y, At = c, AtY = y }; }
        else
        {
            x.Stop = StopAt(k, p, out _); if (x.Stop == null && swap) { x.Error = $"Pull it to another {(k == TransitKind.Train ? "train" : "subway")} station"; return x; }
            if (x.Stop == null) { x.Station = StationNear(k, p, out x.Error); if (x.Station == null) { x.Error ??= "No room for a station here"; return x; } var c = (x.Station.Quad[0] + x.Station.Quad[2]) / 2; x.Stop = new LineStop { P = c, Y = x.Station.Y, At = c, AtY = x.Station.Y }; x.Cost += x.Station.Cost; x.Lost += x.Station.Lost; x.Monthly += RunningCost(x.Station.Def); }
        }
        if (first?.Station is { } wait && on.Count == 1) { x.Cost += wait.Cost; x.Lost += wait.Lost; x.Monthly += RunningCost(wait.Def); }
        if (on.Count == 0) return x; int n = on.Count; bool loop = l?.Loop == true && n > 2; int before = at > 0 ? at - 1 : loop ? n - 1 : -1, after = swap ? at + 1 : at; if (after >= n) after = loop ? 0 : -1;
        if (n > 1 || !swap) foreach (int i in new[] { before, after }) if (i >= 0 && on[i].P.DistanceTo(x.Stop.P) < (OnStreet(k) ? 25 : 130) && (x.Stop.B == 0 || on[i].B != x.Stop.B)) { x.Error = "Too close to the next stop"; return x; } else if (i >= 0 && x.Stop.B != 0 && on[i].B == x.Stop.B) { x.Error = "It stops here already"; return x; }
        void Went(List<(RoadEdge e, byte d)> w, float s0, float s1) { x.Ways.Add(w); x.From.Add(s0); x.To.Add(s1); float m = 0; for (int i = 0; i < w.Count; i++) { var (e, d) = w[i]; m += MathF.Abs((i == w.Count - 1 ? s1 : d == 0 ? e.Length : 0) - (i == 0 ? s0 : d == 0 ? 0 : e.Length)); } x.Legs.Add((TimeOf(w, s0, s1, w[0].d, k), m)); }
        void Leg(int i, bool toward)
        {
            if (i < 0 || !x.Ok) return; var pend = on.Count == 1 ? first?.Station : null; var a = toward ? on[i] : x.Stop; var b = toward ? x.Stop : on[i];
            if (OnStreet(k))
            {
                if (!Spots(k, a, out var sa) || !Spots(k, b, out var sb)) { x.Error = "The street under the stop beside it is gone"; return; } var lay = k == TransitKind.Streetcar ? new HashSet<RoadEdge>(x.Rails) : null; var way = FindWay(k, sa[0].e, sa[0].s, sb[0].e, sb[0].s, 2, 150, out float t, 2, lay); void Rails(List<(RoadEdge e, byte d)> w) { if (lay != null) foreach (var (e, d) in w) if (!e.Rails(d)) lay.Add(e); }
                if (way != null) { Rails(way); if (!loop && lay != null) { var home = FindWay(k, sb[0].e, sb[0].s, sa[0].e, sa[0].s, way[^1].d, 70, out _, 2, lay); if (home == null) way = null; else Rails(home); } } if (way == null) { x.Error = k == TransitKind.Bus ? "No street leads here from the stop before" : "No street for rails leads here from the stop before"; return; }
                Went(way, sa[0].s, sb[0].s); if (lay != null) x.Rails = lay.ToList(); return;
            }
            if (pend == null && x.Station == null) { if (Spots(k, a, out var sa) && Spots(k, b, out var sb)) { List<(RoadEdge e, byte d)> best = null; float bt = 1e9f, s0 = 0, s1 = 0; foreach (var u in sa) foreach (var v in sb) if (WayFor(k, u.e, u.s, v.e, v.s, 2, 2, out float t) is { } w && t < bt) { bt = t; best = w; s0 = u.s; s1 = v.s; } if (best != null) { Went(best, s0, s1); return; } } }
            else if (Opens(k, x.Station) is { } tun && pend == null && Spots(k, on[i], out var so)) { var mid = MidOf(x.Stop, x.Station); float s1 = tun.C.Closest(mid, out _); foreach (var u in so) if (WayFor(k, u.e, u.s, tun, s1, 2, 2, out float t) is { } w) { Went(w, u.s, s1); return; } }
            if (before >= 0 && after >= 0) { x.Error = x.Station != null ? "A new station in the middle needs a straight tunnel under it. Put it at one end of the line" : "No track leads there from both neighbors"; return; }
            int past = toward ? i - 1 : i + 1; RoadNode came = past >= 0 && past < n ? CameBy(k, on[i], on[past]) : null; var plan = TrackBetween(k, on[i], pend, came, x.Stop, x.Station, null, out string why); if (plan == null) { x.Error = why; return; } x.Tracks.Add(plan); x.Cost += plan.Cost; x.Lost += plan.Demolished; x.Legs.Add((plan.Length / (k == TransitKind.Train ? 21 : 17), plan.Length));
        }
        Leg(before, true); Leg(after, false); if (!x.Ok) return x; foreach (var e in x.Rails) x.Cost += ExtraCost(e, RoadOpt.Tram);
        if (x.Tracks.Count > 0) { var gone = new HashSet<Building>(); foreach (var pl in new[] { x.Station, on.Count == 1 ? first?.Station : null }) if (pl != null) foreach (var b in BuildingsIn(Poly.Bounds(pl.Quad))) if (Poly.Penetration(b.Ground, pl.Quad) > 0.4f) gone.Add(b); foreach (var b in x.Tracks.SelectMany(HitBy)) if (b.Civic == null && gone.Contains(b)) { x.Cost -= BuyOut(b); x.Lost--; } } // a house goes only once
        if (OnStreet(k) && !HasDepot(k)) { x.Depot = DepotNear(k, on[0].P); if (x.Depot == null) { x.Error = $"No room near here for a {(k == TransitKind.Bus ? "bus" : "streetcar")} depot. Place one first"; return x; } x.Cost += x.Depot.Cost; x.Lost += x.Depot.Lost; x.Monthly += RunningCost(x.Depot.Def); }
        if (Purse < x.Cost) x.Error = $"This takes {Usd(x.Cost)}, and the city has {Usd(Money)}"; return x;
    }
    RoadEdge Opens(TransitKind k, Placement pl) => k == TransitKind.Subway && pl != null ? TunnelAt((pl.Quad[0] + pl.Quad[2]) / 2, (pl.Quad[1] - pl.Quad[0]).Normalized()) : null;

    /// <summary>Builds what the stop needs and puts it into the line, all in one step that can be taken back. Makes the line with its second stop. Null when something was in the way after all: then nothing has changed.</summary>
    public MyLine AddStop(LineStep x, MyLine l, LineStep first, int at, bool swap, out string why)
    {
        why = x.Error; if (!x.Ok) return null; bool fresh = l == null, builds = x.Builds || fresh && first.Station != null; if (builds) BeginGroup("line"); string bad = null;
        LineStop Stand(LineStep s) { if (s.Station == null) return s.Stop; var pl = PlanCivic(s.Station.Def, MidOf(s.Stop, s.Station)); var b = pl.Error == null ? PlaceCivic(pl) : null; if (b == null) { bad ??= pl.Error ?? "The station can't stand here"; return s.Stop; } return new LineStop { P = b.Center, Y = b.Y, B = b.Id, At = b.Center, AtY = b.Y }; }
        if (x.Depot != null) { var pl = PlanCivic(x.Depot.Def, (x.Depot.Quad[0] + x.Depot.Quad[2]) / 2); if (PlaceCivic(pl) == null) bad ??= pl.Error ?? "The depot can't stand there"; }
        var one = fresh ? Stand(first) : null; var stop = Stand(x); if (bad == null && x.Rails.Count > 0) LayRails(x.Rails); if (bad == null && x.Tracks.Count > 0)
        {
            var on = fresh ? new List<LineStop> { one } : l.Stops; int i = at > 0 ? at - 1 : swap ? 1 : 0, past = at > 0 ? i - 1 : i + 1; var plan = TrackBetween(x.Kind, on[i], null, past >= 0 && past < on.Count ? CameBy(x.Kind, on[i], on[past]) : null, stop, null, null, out bad); if (plan != null && BuildTrack(plan) == null) bad = "Not enough money";
        }
        if (bad != null) { EndGroup(); if (_undo.Count > 0 && _undo[^1].What == "line" && _undo[^1].LineWas.Count == 0) Undo(); why = bad; return null; }
        l ??= Unborn(x.Kind); ChangeLine(l, () => { if (fresh) { MyLines.Add(l); l.Stops.Add(one); } if (swap) l.Stops[at] = stop; else l.Stops.Insert(Math.Clamp(at, 0, l.Stops.Count), stop); }); if (builds) EndGroup(); return l;
    }
    /// <summary>A line with a name and a color that is not in the city yet.</summary>
    MyLine Unborn(TransitKind k) { var l = NewLine(k); MyLines.Remove(l); return l; }
    public byte NextPaint => (byte)Enumerable.Range(0, 8).OrderBy(c => MyLines.Count(x => x.Paint == c)).First();
    /// <summary>Rails both ways in all these streets, as one change.</summary>
    void LayRails(List<RoadEdge> l)
    {
        var area = l[0].C.Bounds(60); foreach (var e in l) area = area.Merge(e.C.Bounds(60)); var u = Begin("upgrade", area); foreach (var e in l) { Spend(u, ExtraCost(e, RoadOpt.Tram)); Net.SetOpt(e, e.Opt & ~RoadOpt.OneRail | RoadOpt.Tram); } RailTheRings(l.SelectMany(e => new[] { e.A, e.B }).Distinct().ToArray()); Net.Commit();
    }
    /// <summary>Closes a line into a ring. Rails and tunnels for the way home come with it.</summary>
    public bool CloseLoop(MyLine l, out string why)
    {
        why = null; if (l.Loop || l.Stops.Count < 3) return false; var a = l.Stops[^1]; var b = l.Stops[0]; if (l.Kind != TransitKind.Streetcar) { ChangeLine(l, () => l.Loop = true); return true; }
        if (!Spots(l.Kind, a, out var sa) || !Spots(l.Kind, b, out var sb)) return false; var lay = new HashSet<RoadEdge>(); var way = FindWay(l.Kind, sa[0].e, sa[0].s, sb[0].e, sb[0].s, 2, 150, out _, 2, lay); if (way == null) { why = "No street for rails leads back to the first stop"; return false; } foreach (var (e, d) in way) if (!e.Rails(d)) lay.Add(e);
        double cost = lay.Sum(e => ExtraCost(e, RoadOpt.Tram)); if (Purse < cost) { why = $"The rails back to the first stop take {Usd(cost)}, and the city has {Usd(Money)}"; return false; } if (lay.Count > 0) BeginGroup("line"); if (lay.Count > 0) LayRails(lay.ToList()); ChangeLine(l, () => l.Loop = true); if (lay.Count > 0) EndGroup(); return true;
    }

    // ------------------------------------------------------------ pointing at a line

    /// <summary>The line of this kind whose route passes here, how far along its round trip, and which place a stop there would get.</summary>
    public MyLine RouteAt(TransitKind k, Vector2 p, float reach, out int at, MyLine only = null)
    {
        at = 0; MyLine best = null; float bd = reach; foreach (var l in Lines)
        {
            if (l.Kind != k || l.Mine is not { } m || only != null && m != only) continue; for (int i = 0; i < l.Way.Count; i++)
            {
                var (e, _, s0, s1) = l.Way[i]; float s = Math.Clamp(e.C.Closest(p, out float d), Math.Min(s0, s1), Math.Max(s0, s1)); d = e.C.At(s).DistanceTo(p); if (d > bd - 0.01f) continue; float mile = l.At[i] + MathF.Abs(s - s0); int c = l.Calls.FindLastIndex(q => q.at <= mile + 0.01f); if (c < 0) continue; int a = IndexOf(m, l.Calls[c].stop), b = IndexOf(m, l.Calls[(c + 1) % l.Calls.Count].stop); if (a < 0 || b < 0) continue; bd = d; best = m; at = Math.Abs(a - b) == 1 || !l.Ring ? Math.Max(a, b) : m.Stops.Count;
            }
        }
        return best; static int IndexOf(MyLine m, Stop s) => s.B != null ? m.Stops.FindIndex(x => x.B == s.B.Id) : (s.Id & 1023) is var i && i < m.Stops.Count ? Nth(m, i) : -1;
        // Stops are numbered without those that are lost.
        static int Nth(MyLine m, int i) { for (int j = 0; j < m.Stops.Count; j++) if (!m.Stops[j].Lost && i-- == 0) return j; return -1; }
    }
}
