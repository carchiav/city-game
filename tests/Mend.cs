using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>--city file --name x: repairs the streets of a demo city. Interchanges that lead nowhere get streets, side streets that leave only a few metres between two intersections of a bigger road end before it, roads that lie in others go, steep dug slopes are laid back.</summary>
public partial class Mend : Node3D
{
    City _c;
    public override void _Ready() { try { Run(); } catch (Exception e) { GD.Print("BAD  stopped: " + e); } GetTree().Quit(); }
    static bool Plain(RoadEdge e) => !e.T.Merges && !e.T.Fast && !e.T.IsRail && !e.T.IsPath;
    static string At(Vector2 p) => $"({p.X:0},{p.Y:0})";
    void Run()
    {
        _c = SaveGame.Load(ShotRig.Arg("city")); _c.CivicSize = BuildingFactory.CivicSize; _c.NameMaker = Names.Make; bool free = _c.Free; double money = _c.Money, ev = _c.NextEvent; _c.Free = true; _c.NextEvent = 1e9; GD.Print($"  {City.Evicted} buildings stood on a road or a ramp"); int was = _c.Population, b0 = _c.Buildings.Count, parts = Parts();
        if (ShotRig.Arg("trumpet") is { Length: > 0 } horn) Loop(horn); GD.Print($"  {Level()} bridges over a freeway"); GD.Print($"  {Stumps()} pieces of street that led nowhere are gone"); Links(); int cut = 0; for (int turn = 0; turn < 4; turn++) { _must = turn > 1; int n = Short(turn > 0) + Narrow(turn > 0) + Inside(); cut += n; GD.Print($"  turn {turn + 1}: {n} cut back"); if (n == 0 && turn > 1) break; }
        int soft = _c.Soften(new Rect2I(1, 1, W.HN - 2, W.HN - 2), null, true); GD.Print($"  {soft} points of ground laid back; {b0} buildings, now {_c.Buildings.Count}; {parts} separate street nets, now {Parts()}");
        _c.Free = free; _c.Money = money; for (int i = 0; i < 2; i++) _c.TrafficNow(); _c.NextEvent = ev; foreach (var l in _c.MyLines.Where(l => l.Trouble != null)) GD.Print($"  line {l.Name}: {l.Trouble}"); string name = ShotRig.Arg("name", _c.Name); SaveGame.Save(_c, name).Wait(); GD.Print($"saved {System.IO.Path.Combine(SaveGame.Dir, name + ".city")}, {was:N0} people before, {_c.Population:N0} now");
    }
    int Parts() { var seen = new HashSet<RoadNode>(); int c = 0; foreach (var n in _c.Net.Nodes.Values) { if (!n.Edges.Any(Plain) || !seen.Add(n)) continue; c++; var q = new Stack<RoadNode>(); q.Push(n); while (q.Count > 0) { var x = q.Pop(); foreach (var e in x.Edges) if (Plain(e) && seen.Add(e.Other(x))) q.Push(e.Other(x)); } } return c; }

    /// <summary>Whether one still gets from here to there on streets when this one is gone.</summary>
    static bool Around(RoadEdge gone, RoadNode from, RoadNode to) { var seen = new HashSet<RoadNode> { from }; var q = new Queue<RoadNode>(); q.Enqueue(from); while (q.Count > 0 && seen.Count < 500) { var x = q.Dequeue(); if (x == to) return true; foreach (var e in x.Edges) if (e != gone && Plain(e) && seen.Add(e.Other(x))) q.Enqueue(e.Other(x)); } return false; }
    /// <summary>Lets a street end before the junction; a short one goes altogether.</summary>
    bool Back(RoadEdge e, RoadNode n)
    {
        var far = e.Other(n); if (!Around(e, far, n)) return false; float cut = (e.A == n ? e.CutA : e.CutB) + 16; if (e.Length < cut + 60) { _c.Bulldoze(e); return true; }
        if (_c.Facing(e).Count == 0 && far.Edges.Count(Plain) > 1) { _c.Bulldoze(e); return true; }
        var mid = e.C.At(e.A == n ? cut / 2 : e.Length - cut / 2); _c.Net.Split(e, e.A == n ? cut : e.Length - cut); _c.Net.Commit(); var stub = n.Edges.Where(Plain).OrderBy(x => { x.C.Closest(mid, out float d); return d; }).First(); _c.Bulldoze(stub); return true;
    }
    /// <summary>Not a main road, nor the only way over something.</summary>
    static bool _must; static bool Minor(RoadEdge e, bool far) => _must ? !e.AnyBridge && e.Cars[0] + e.Cars[1] < 16000 && Detour(e) < 900 : !far ? Minor(e) : !e.AnyBridge && e.Cars[0] + e.Cars[1] < 6500 && Detour(e) < 520;
    static float Detour(RoadEdge gone) { var d = new Dictionary<RoadNode, float> { [gone.A] = 0 }; var q = new PriorityQueue<RoadNode, float>(); q.Enqueue(gone.A, 0); while (q.TryDequeue(out var u, out float s) && s < 900) { if (u == gone.B) return s; foreach (var x in u.Edges) if (x != gone && Plain(x)) { var o = x.Other(u); float t = s + x.Length; if (!d.TryGetValue(o, out float w) || t < w) { d[o] = t; q.Enqueue(o, t); } } } return 9999; }
    static bool Minor(RoadEdge e) => !e.AnyBridge && e.T.Rank <= RoadType.Of(RoadKind.Road).Rank && e.Cars[0] + e.Cars[1] < 5000;
    static float Weight(RoadEdge e) => e.T.Rank * 4000 + e.Cars[0] + e.Cars[1];
    static bool Real(RoadNode n) => n.Edges.Count(Plain) > 2 && !n.Edges.Any(x => x.T.Merges || x.T.Fast);
    int Short(bool far)
    {
        int done = 0; for (int guard = 0; guard < 400; guard++)
        {
            bool any = false; foreach (var e in _c.Net.Edges.Values.Where(e => Plain(e) && !e.T.OneWay && e.T.Rank > RoadType.Of(RoadKind.Street).Rank && Real(e.A) && Real(e.B) && e.Length - e.CutA - e.CutB < 30).OrderBy(e => e.Length).ToList())
            {
                // The arm that matters least, on whichever side; never the road itself going on.
                var arms = new[] { e.A, e.B }.SelectMany(n => n.Edges.Where(x => x != e && Plain(x) && Out(x, n).Dot(Out(e, n)) > -0.94f).Select(x => (x, n))).Where(q => Minor(q.x, far)).OrderBy(q => Weight(q.x)); foreach (var (x, n) in arms) if (Back(x, n)) { any = true; done++; break; } if (any) break;
            }
            if (!any) break;
        }
        GD.Print($"  {done} side streets end before a road that had two intersections in one place"); return done;
    }
    static Vector2 Out(RoadEdge e, RoadNode n) => e.A == n ? e.C.Dir(0) : -e.C.Dir(e.Length);
    int Narrow(bool far)
    {
        int done = 0; for (int guard = 0; guard < 100; guard++)
        {
            bool any = false; foreach (var n in _c.Net.Nodes.Values.ToList()) { var L = n.Legs; for (int i = 0; i < L.Length && !any; i++) { var a = L[i]; var b = L[(i + 1) % L.Length]; if (a.Gap > 0.42f || !Plain(a.E) || !Plain(b.E) || a.E == b.E || Math.Min(a.Cut, b.Cut) < 26) continue; foreach (var x in new[] { a.E, b.E }.OrderBy(Weight)) if (Minor(x, far) && Back(x, n)) { any = true; done++; break; } } if (any) break; }
            if (!any) break;
        }
        GD.Print($"  {done} streets no longer join at a very narrow angle"); return done;
    }
    int Inside()
    {
        int done = 0; for (int guard = 0; guard < 40; guard++)
        {
            RoadEdge bad = null; foreach (var e in _c.Net.Edges.Values) { if (!Plain(e)) continue; for (float s = e.CutA + 1; s < e.Length - e.CutB - 1 && bad == null; s += 4) { var p = e.C.At(s); foreach (var o in _c.Net.EdgesIn(new Rect2(p, Vector2.Zero).Grow(e.T.Half))) { if (o == e || !Plain(o) || o.A == e.A || o.A == e.B || o.B == e.A || o.B == e.B) continue; float t = o.C.Closest(p, out float d); if (t < o.CutA + 1 || t > o.Length - o.CutB - 1 || e.T.Half + o.T.Half - d < 1.5f || MathF.Abs(o.HeightAt(t) - e.HeightAt(s)) > 3.5f) continue; var less = Weight(e) < Weight(o) ? e : o; var more = less == e ? o : e; if (_must || Around(less, less.A, less.B)) bad = less; else if (Around(more, more.A, more.B)) bad = more; } } if (bad != null) break; }
            if (bad == null) break; GD.Print($"  {bad.T.Kind} {bad.Name} at {At(bad.C.At(bad.Length / 2))} lay in another road"); _c.Bulldoze(bad); done++;
        }
        return done;
    }
    /// <summary>Streets from the ends of an interchange that hangs on nothing.</summary>
    void Links()
    {
        for (int turn = 0; turn < 12; turn++)
        {
            var seen = new HashSet<RoadNode>(); (RoadNode n, RoadEdge e, HashSet<RoadNode> own)? work = null; foreach (var n in _c.Net.Nodes.Values) { if (!n.Edges.Any(Plain) || seen.Contains(n)) continue; var own = new HashSet<RoadNode> { n }; var q = new Stack<RoadNode>(); q.Push(n); while (q.Count > 0) { var x = q.Pop(); foreach (var e in x.Edges) if (Plain(e) && own.Add(e.Other(x))) q.Push(e.Other(x)); } seen.UnionWith(own); if (own.Count > 25 || !own.Any(x => x.Edges.Any(e => e.T.Kind == RoadKind.Ramp))) continue; if (own.FirstOrDefault(x => x.Edges.Count(Plain) == 1 && !x.Outside && !_tried.Contains(At(x.P))) is { } end) { work = (end, end.Edges.First(Plain), own); break; } }
            // The other end as well, once the first is joined.
            if (work == null) { var ends = _ends.Select(p => _c.Net.Nodes.Values.OrderBy(n => n.P.DistanceTo(p)).First()).FirstOrDefault(n => n.Edges.Count(Plain) == 1 && !_tried.Contains(At(n.P))); if (ends == null) return; work = (ends, ends.Edges.First(Plain), new HashSet<RoadNode> { ends }); } else foreach (var x in work.Value.own) if (x.Edges.Count(Plain) == 1) _ends.Add(x.P);
            var (at, from, mine) = work.Value; _tried.Add(At(at.P)); var d = -Out(from, at); var go = new List<(float s, Vector2 p, Vector2 d)>(); foreach (var e in _c.Net.EdgesIn(new Rect2(at.P, Vector2.Zero).Grow(620))) { if (!Plain(e) || mine.Contains(e.A) || mine.Contains(e.B)) continue; for (float s = 0; s <= e.Length; s += 15) { float t = s; RoadNode corner = t < 25 ? e.A : t > e.Length - 25 ? e.B : null; if (corner != null) { if (corner.Edges.Count > 3 || corner.Edges.Any(x => !Plain(x))) continue; t = corner == e.A ? 0 : e.Length; } if (e.BridgeAt(t)) continue; var p = e.C.At(t); var v = p - at.P; float far = v.Length(), ahead = v.Normalized().Dot(d); if (far < 50 || ahead < 0.25f) continue; var side = e.C.Right(t); if (side.Dot(v) < 0) side = -side; go.Add((far * (1.6f - 0.6f * ahead) + (corner == null ? 0 : -15), p, side)); if (corner != null && corner.Edges.Count == 1) go.Add((far * (1.6f - 0.6f * ahead) - 40, p, -Out(corner.Edges[0], corner) * -1)); } }
            bool ok = false; string why = "nothing near"; foreach (var kind in new[] { from.T.Kind, RoadKind.Road4, RoadKind.Road }) { foreach (var (_, p, dir) in go.OrderBy(g => g.s).Take(160)) { foreach (var l in new[] { PathMaker.Smooth(at.P, d, p, dir), new List<Curve2> { Curve2.Line(at.P, p) } }) { if (l == null) continue; var plan = _c.Planner.Plan(l, RoadType.Of(kind), 0, 0); if (!plan.Ok) { why = plan.Error; continue; } if (_c.BuildRoad(plan) is { Count: > 0 }) { ok = true; GD.Print($"  {kind} from the interchange at {At(at.P)} to {At(p)}, {plan.Length:0} m"); break; } } if (ok) break; } if (ok) break; } if (!ok) GD.Print($"BAD  no way from {At(at.P)}: {why}");
        }
    }
    readonly HashSet<string> _tried = new(); readonly List<Vector2> _ends = new();
}