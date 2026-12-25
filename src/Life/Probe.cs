using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>For tests: an empty street scene with exactly the cars somebody puts there.</summary>
public partial class Life
{
    /// <summary>The places near the camera, taken or free.</summary>
    public IReadOnlyList<Bay> Standing => _standing;
    /// <summary>Seconds that cars at a junction stood still for people on foot, and how often one began to wait.</summary>
    public double ForPeople; /// <summary>Streetcars that began to turn although the way was not clear.</summary>
    public int Forced;
    /// <summary>No traffic of its own.</summary>
    public bool Empty;
    /// <summary>Puts one car on a road of its trip, as far along as told.</summary>
    public Car Put(Person p, Trip t, VehicleKind kind, int leg, float s, int only = -1) { if (!_c.Net.Edges.TryGetValue(t.Edges[leg], out var e)) return null; var v = MakeCar(p, t, kind); if (v == null) return null; v.I = leg; v.Turn = TurnAhead(v); int lane = only >= 0 ? only : PickLane(v, e); v.Want = lane; if (!Join(v, e, v.Way, lane, s)) return null; v.V = 0; v.Lat = Side(e, v.Way, lane, s); v.Pos = Place(e, v.Way, s, v.Lat, out v.Dir); Cars.Add(v); return v; }
    /// <summary>Sends one person on foot along a trip, from the door they start at.</summary>
    public Walker PutWalker(Person p, Trip t) { var w = MakeWalker(p, t); if (w == null) return null; PlaceWalker(w); Walkers.Add(w); return w; }
    /// <summary>The crossing somebody is on right now: a junction and its arm, or minus the road and how far along it, in tenths of a metre.</summary>
    public static (int node, int leg)? Over(Walker w) => CrossAt(w, out var x) ? (x.node, x.leg) : null;
    /// <summary>What a car in a junction believes about the crosswalk it is heading for.</summary>
    public string Sees(Car v) { if (!v.Crossing || v.To < 0) return "-"; var f = _c.Net.Edges.GetValueOrDefault(v.T.Edges[v.I + 1 < v.T.Edges.Length ? v.I + 1 : 0]); if (f == null) return "no road"; int w2 = v.T.Dirs[v.I + 1 < v.T.Edges.Length ? v.I + 1 : 0]; float ln = -Side(f, w2, v.NextLane, CutIn(f, w2)); bool any = Walked(v.Node, v.To, ln, v, out float b); var x = v.Node.Legs[v.To]; return $"lane {ln:0.0}, sees {any}, beyond {b:0.0}, crosswalk {x.Cut - x.CrossS:0.0} before the road, stop in {v.L - (x.Cut - x.CrossS) + b - 2 - v.Len * 0.5f - v.U:0.0} m, there: {(_onCross.TryGetValue((v.Node.Id, v.To), out var on) ? string.Join(" ", on.Select(q => $"x {q.x:0.0} go {q.go} y {q.y:0.0} k {q.k:0.00}")) : "nobody")}, fade {v.Fade:0.0} urgent {v.Urgent}"; }
    /// <summary>How far across a crosswalk somebody is, as the cars see it.</summary>
    public string Across(Walker w) { if (!CrossAt(w, out var x) || x.node < 0) return "not on a crosswalk"; var l = _c.Net.Nodes[x.node].Legs[x.leg]; var r = Curve2.RightOf(-l.Dir(l.CrossS)); return $"{(Flat(w.Pos) - l.At(l.CrossS)).Dot(r):0.0} m right of the middle of {l.E.T.Kind} (half {l.E.T.Asphalt}), {(Flat(w.Pos) - l.At(l.CrossS)).Dot(l.Dir(l.CrossS)):0.0} m beyond the line, heading {r.Dot(Flat(w.Pts[Math.Min(x.seg + 3, w.Pts.Length - 1)] - w.Pts[x.seg])):0.0}, wait {w.Wait:0.0}, starts {string.Join("/", w.Cross.Select(c => (w.Cum[c.seg] - w.S).ToString("0.0")))}"; }
    /// <summary>Everybody drawn who is not on their way somewhere: people waiting at stops near the camera.</summary>
    public List<Vector3> Waiting(Vector3 cam) { Array.Clear(_pi); Draw(cam); return _pi.Take(_outFrom).Skip(Walkers.Count).Where(q => q.Scale > 0).Select(q => q.Pos).ToList(); }
    /// <summary>Starts a trip from a parked car of its building, if one is there and the way is free.</summary>
    public bool Leave(Trip t, Person p) => _c.Net.Edges.TryGetValue(t.Edges[0], out var e) && PullOut(e, t, p, VehicleKind.Sedan);
    /// <summary>Where the time went since the last call, and how much there is to do.</summary>
    public string Load()
    {
        double f = Math.Max(1, Laps[8]); var names = new[] { "new cars", "gates", "people", "driving", "indoors", "leaving", "rails", "drawing" }; string s = string.Join(", ", names.Select((n, i) => $"{n} {Laps[i] / f:0.0}")); Array.Clear(Laps); var m = _manoeuvre.OrderByDescending(v => v.Poses.Count).FirstOrDefault();
        return $"{s} ms; {_manoeuvre.Count} parking with {_manoeuvre.Sum(v => v.Poses.Count)} poses{(m == null ? "" : $" (most {m.Poses.Count}: {m.Kind}, parking {m.Parking}, {m.U:0}/{m.L:0} m, lot {m.Spot?.LotId})")}, {_inside.Sum(x => x.Value.Count)} in junctions ({_inside.Sum(x => x.Value.Distinct().Count())} different), {_on.Sum(x => x.Value.Count)} on roads, {_asking.Count} asking, {_bays.Count} bays, {Walkers.Count} people, {Cars.Count(v => v.Line != null)} on lines";
    }
    /// <summary>The streetcars as they were drawn last: the car, and its three sections from front to rear.</summary>
    public List<(Car v, RailCar[] parts)> Trams() { var l = Cars.Where(v => v.Line is { Kind: TransitKind.Streetcar }).ToList(); int at = _rn - l.Count * 3; return at < 0 ? new() : l.Select((v, i) => (v, new[] { _ri[at + i * 3], _ri[at + i * 3 + 1], _ri[at + i * 3 + 2] })).ToList(); }
    readonly Dictionary<int, HashSet<(int, int)>> _solid = new();
    /// <summary>Whether something of the building or its garden stands at this spot between knee and shoulder height. For straight lots.</summary>
    public bool Solid(Building b, Vector2 at)
    {
        if (!_solid.TryGetValue(b.Id, out var s))
        {
            _solid[b.Id] = s = new(); var a = BuildingFactory.GetNow(b.Shape).Near.SurfaceGetArrays(0); var v = a[(int)Mesh.ArrayType.Vertex].AsVector3Array(); var ix = a[(int)Mesh.ArrayType.Index].AsInt32Array(); for (int i = 0; i + 2 < ix.Length; i += 3)
            {
                var p = new[] { v[ix[i]], v[ix[i + 1]], v[ix[i + 2]] }; if (p.Max(q => q.Y) < 0.6f || p.Min(q => q.Y) > 1.4f) continue; int n = Math.Clamp((int)(Math.Max(p[0].DistanceTo(p[1]), Math.Max(p[1].DistanceTo(p[2]), p[2].DistanceTo(p[0]))) / 0.12f), 1, 700); for (int j = 0; j <= n; j++) for (int k = 0; k <= n - j; k++) { var q = p[0] + (p[1] - p[0]) * j / n + (p[2] - p[0]) * k / n; if (q.Y > 0.6f && q.Y < 1.4f) s.Add(((int)MathF.Floor(q.X * 5), (int)MathF.Floor(q.Z * 5))); }
            }
        }
        var l = b.Xform().AffineInverse() * new Vector3(at.X, b.Y, at.Y); return s.Contains(((int)MathF.Floor(l.X * 5), (int)MathF.Floor(l.Z * 5)));
    }
    /// <summary>What the equations want on the roads around a place, one entry for each direction: vehicles on it, how many of them in the queue, and how many are there.</summary>
    public List<(RoadEdge e, int way, float want, float queue, int have)> Wanted(Vector2 at, float r) => _near.Where(q => !q.E.T.IsPath && q.E.C.At(q.E.Length / 2).DistanceTo(at) < r).Select(q => (q.E, q.Way, q.Cars + q.Light, q.Queue, Cars.Count(v => !v.Off && v.Line == null && (v.Crossing && v.I + 1 < v.T.Edges.Length ? v.T.Edges[v.I + 1] == q.E.Id && v.T.Dirs[v.I + 1] == q.Way : v.Edge == q.E.Id && v.Way == q.Way)))).ToList();
    /// <summary>Cars that are gone but still stand in line on some road.</summary>
    public int Ghosts() => _on.Values.Sum(r => r.Lane.Sum(l => l == null ? 0 : l.Count(v => v.Gone || !Cars.Contains(v)))) + _inside.Values.Sum(l => l.Count(v => v.Gone || !Cars.Contains(v)));
    /// <summary>What a car that stands still is waiting for, in words.</summary>
    public string WhyStands(Car v)
    {
        if (!_c.Net.Edges.TryGetValue(v.Edge, out var e)) return "its road is gone"; string Who(Car c) => $"{c.Kind}{(c.Gone ? " GONE" : "")}{(Cars.Contains(c) ? "" : " NOT LISTED")} s {c.S:0.0} way {c.Way} lane {c.Lane} parking {c.Parking} {c.U:0.0}/{c.L:0.0} off {c.Off} v {c.V:0.0} wait {c.Wait:0} held {c.Held:0} asked {c.Ask:0}, {Flat(c.Pos).DistanceTo(Flat(v.Pos)):0.0} m away"; var q = Queue(e.Id, v.Way, v.Lane); int i = q.IndexOf(v); var lead = i >= 0 && i + 1 < q.Count ? q[i + 1] : null;
        if (v.Parking != 0) { var l = new List<string>(); if (Taken(v, e, 1, 3)) l.Add("held by " + string.Join("; ", Cars.Where(c => c != v && c.Pos.DistanceTo(v.Pos) < 9).Select(Who))); return $"pulling {(v.Parking == 2 ? "in" : "out")} {v.U:0.0}/{v.L:0.0}, off {v.Off}, lot {v.Spot?.LotId}: {string.Join(", ", l)}"; }
        if (v.Crossing) return $"junction {v.Node.Id}"; bool last = v.I == v.T.Edges.Length - 1; float line = e.Length - CutOut(e, v.Way);
        if (last && v.End > 0 && v.End - v.S < 1.6f)
        {
            var b = v.Spot; if (b == null) return "to park, without a place"; var l = new List<string> { $"to park {(b.Id < 0 ? "in an alley" : b.Lane != null ? $"on lot {b.LotId}" : $"at the kerb, taken {b.Taken}, since {b.Since:0}")}, {(b.P - v.Pos).Dot(v.Dir):0.0} m ahead" }; if (b.Lane != null && LotInUse(v)) l.Add("driveway in use by " + Who(_lotBusy[b.LotId])); bool over = Opposite(e, v.Pos, v.Dir, b.P); if (over) l.Add(AcrossFree(e, v.Way, v.S, false) ? "other side" : "oncoming cars");
            float far = 1e9f; Car hit = null; float l0 = v.Len * 0.5f + 0.1f, w0 = VehicleRenderer.Info(v.Kind).Width * 0.5f + 0.15f; int at = 0; foreach (var c in Cars) { if (c == v || c.Gone) continue; for (int k = 1; k < v.Poses.Count; k++) if (Touch(v.Poses[k].p, v.Poses[k].f, l0, w0, Flat(c.Pos), Flat(c.Dir).Normalized(), c.Len * 0.5f, VehicleRenderer.Info(c.Kind).Width * 0.5f)) { float d = c.Pos.DistanceTo(v.Pos); if (d < far) { far = d; hit = c; at = k; } break; } } if (hit != null) l.Add($"in the way at step {at} of {v.Poses.Count}: {Who(hit)}"); foreach (var m in _manoeuvre) if (m != v && !m.Gone && m.Pos.DistanceSquaredTo(v.Pos) < 1600 && m.Sweep.Any(p => v.Sweep.Any(r => r.DistanceSquaredTo(p) < 5.3f))) l.Add("same ground as " + Who(m)); return string.Join(", ", l);
        }
        if (lead != null && lead.Tail - v.Nose < 6) return lead.Gone || !Cars.Contains(lead) ? "GHOST ahead: " + Who(lead) : $"behind {Who(lead)}"; if (_movers.TryGetValue(e.Id, out var mv)) foreach (var m in mv) if (m != v && !m.Gone && Short(v, m) < 8) { int k = 0; while (k < m.Poses.Count && Short(v, m, k + 1) >= 8) k++; return $"lets out {Who(m)}; its step {k} of {m.Poses.Count} at {m.Poses[Math.Min(k, m.Poses.Count - 1)].p}, {(m.Poses[Math.Min(k, m.Poses.Count - 1)].p - Flat(v.Pos)).Dot(new Vector2(-v.Dir.Z, v.Dir.X)):0.0} m right of me, lot {m.Spot?.LotId}"; } if (_crossers.TryGetValue(e.Id, out var feet)) foreach (var (s, x, go) in feet) { int sg = v.Way == 0 ? 1 : -1; float g = (v.Way == 0 ? s : e.Length - s) - v.Nose; if (g > -1 && g < 10 && Meets(x * sg, go * sg, v.Lat, v)) return $"people crossing {g:0.0} m ahead"; }
        foreach (var x in _gates) if (x.Road == e && x.Gate > 0.05f && (v.Way == 0 ? x.S : e.Length - x.S) - 7.5f - v.Nose is > -2 and < 12) return $"level crossing, gate {x.Gate:0.0} down"; foreach (var c in _closed) if (c.Edge == e.Id && c.Way == v.Way && c.Who != v && c.From - v.Nose is > -0.4f and < 12) return $"a streetcar is about to turn {c.Who.Pos.DistanceTo(v.Pos):0} m away";
        foreach (var a in _asking) if (a.edge == e.Id && a.way == v.Way && a.from - v.Nose is > -0.5f and < 8) return "leaves a gap for somebody"; if (!last && line - v.Nose < 6) { var n = v.Way == 0 ? e.B : e.A; int leg = LegOf(n, e, v.Way == 1); return n.Control == NodeControl.Signals && SignalPhase.State(n, leg) != 0 ? "red light" : MayGo(v, e, n, line - v.Nose, 0) ? $"may enter junction {n.Id}" : $"junction {n.Id} {n.Control}, {_why switch { 1 => "people crossing", 2 => "no room behind it", 3 => "a red light or stop sign", 4 => "somebody in it", 5 => "others go first", _ => "a lane that leads elsewhere" }}{(_c.Net.Edges.GetValueOrDefault(v.T.Edges[(v.I + 1) % v.T.Edges.Length]) is { } nx && v.T.Dirs[(v.I + 1) % v.T.Dirs.Length] is var nw ? $" (turn {v.Turn:0.0}, next road {nx.Id}, {nx.Length:0} m, room {RoomIn(nx, nw, LaneInto(nx, nw, v), n, v):0.0} for {v.Len:0} m, on it {string.Join("; ", Queue(nx.Id, nw, LaneInto(nx, nw, v)).Take(2).Select(Who))})" : "")}"; } for (int o = -1; o <= 1; o += 2) { int ln = v.Lane + o; if (ln < -1 || ln > 6) continue; foreach (var c in Queue(e.Id, v.Way, ln)) if ((c.Between || v.Between) && c.S > v.S && c.Tail - v.Nose < 3 && MathF.Abs(c.Lat - v.Lat) <= (VehicleRenderer.Info(c.Kind).Width + VehicleRenderer.Info(v.Kind).Width) * 0.5f + 0.35f) return $"BESIDE (I am between {v.Between}, it is {c.Between}; my side {v.Lat:0.0} wants {Side(e, v.Way, v.Lane, v.S):0.0}, its {c.Lat:0.0} wants {Side(e, c.Way, c.Lane, c.S):0.0}, wants lane {v.Want}/{c.Want}, {c.Tail - v.Nose:0.0} m) {Who(c)}, which waits for: {(c.V < 0.1f ? line - c.Nose < 6 ? "the light" : "its line" : "nothing")}"; }
        if (!last) { var n = v.Way == 0 ? e.B : e.A; foreach (var o in InNode(n.Id)) if (o.From == LegOf(n, e, v.Way == 1) && o.Lane == v.Lane) return $"JUST GONE IN: {Who(o)} fade {o.Fade:0.0}"; if (line - v.Nose < 30 && _c.Net.Edges.GetValueOrDefault(v.T.Edges[v.I + 1]) is { } fw) { int wf = v.T.Dirs[v.I + 1], lf = LaneInto(fw, wf, v); var lq = Queue(fw.Id, wf, lf); if (lq.Count > 0 && lq[0].Tail - CutIn(fw, wf) < 30) return $"FOLLOWS INTO NEXT ROAD {Who(lq[0])}, turn {v.Turn:0.0}"; } }
        return $"nothing I can see: fade {v.Fade:0.0}, end {v.End - v.S:0.0} m ahead, line {line - v.Nose:0.0} m ahead, last {last}, spot {v.Spot?.Id}";
    }
}
