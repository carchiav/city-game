using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>--city file: drives every freeway approach through the interchanges and tells what cannot be reached, where freeways end or meet a street, and ramps that hang loose.</summary>
public partial class Ways : Node
{
    public override void _Ready() { try { All(); } catch (Exception e) { GD.Print("BAD  stopped: " + e); } GetTree().Quit(); }
    static string At(Vector2 p) => $"({p.X:0}, {p.Y:0})";
    void All()
    {
        var c = SaveGame.Load(ShotRig.Arg("city")); var net = c.Net; bool Ramp(RoadEdge e) => e.T.Kind == RoadKind.Ramp || e.T.Kind == RoadKind.HighwayNarrow && (e.Name ?? "").StartsWith("Ramp "); /* a ramp with two lanes */ bool Hw(RoadEdge e) => e.T.Fast && !Ramp(e); bool Street(RoadEdge e) => !e.T.Fast && !Ramp(e) && !e.T.IsRail && !e.T.IsPath; int bad = 0; void Bad(string s) { bad++; GD.Print("BAD  " + s); }
        GD.Print($"{net.Edges.Count} roads, {net.Edges.Values.Count(Hw)} pieces of freeway, {net.Edges.Values.Count(Ramp)} ramps, by kind: " + string.Join(", ", net.Edges.Values.GroupBy(e => e.T.Kind).Select(g => $"{g.Key} {g.Count()}")));
        foreach (var n in net.Nodes.Values)
        {
            var l = n.Edges; if (l.Count == 0) continue; int hw = l.Count(Hw), ra = l.Count(Ramp), st = l.Count(Street); if (hw + ra == 0) continue; string has = string.Join(", ", l.Select(e => $"{e.T.Kind}{(e.T.OneWay ? e.A == n ? " out" : " in" : "")}")); string what = $"{At(n.P)} {n.Shape} {n.Control}: {has}";
            if (l.Count == 1 && !n.Outside) { Bad("ends in nothing " + what); continue; }
            if (hw > 0 && st > 0) { Bad((l.Count == 2 ? "freeway turns into a street " : "freeway meets a street ") + what); continue; }
            if (n.Outside) continue; int ins = l.Count(e => !e.T.OneWay || e.B == n), outs = l.Count(e => !e.T.OneWay || e.A == n); if (ins == 0 || outs == 0) Bad((ins == 0 ? "nothing arrives " : "nothing leaves ") + what);
            if (hw > 2 && ra == 0 && Parting.At(n) == null) Bad("freeways cross on the level " + what); if (ra > 0 && hw + st == 0 && l.Count == 1) Bad("loose ramp " + what);
        }
        // From every one-way freeway piece that comes into an interchange: which other freeways and which streets can be reached before the next interchange?
        var ramps = net.Edges.Values.Where(Ramp).ToList(); var left = new HashSet<RoadEdge>(ramps); int no = 0; while (left.Count > 0)
        {
            var part = new List<RoadEdge>(); var q = new Queue<RoadEdge>(); var f = left.First(); left.Remove(f); q.Enqueue(f); while (q.Count > 0) { var e = q.Dequeue(); part.Add(e); var mid = e.C.At(e.Length / 2); foreach (var o in left.Where(o => o.C.At(o.Length / 2).DistanceTo(mid) < 330).ToList()) { left.Remove(o); q.Enqueue(o); } }
            var mids = part.Aggregate(Vector2.Zero, (a, e) => a + e.C.At(e.Length / 2)) / part.Count; float r = part.Max(e => Math.Max(e.C.A.DistanceTo(mids), e.C.B.DistanceTo(mids))) + 60; bool In(Vector2 p) => p.DistanceTo(mids) < r;
            var arms = net.Edges.Values.Where(e => Hw(e) && In(e.A.P) != In(e.B.P)).Select(e => (e, inn: In(e.B.P), dir: Mathf.PosMod(Mathf.RoundToInt(Mathf.RadToDeg(((In(e.B.P) ? e.A.P : e.B.P) - mids).Angle())), 360))).ToList(); int streets = part.SelectMany(e => new[] { e.A, e.B }).Distinct().Count(n => n.Edges.Any(Street));
            /* the two sides of one freeway are one direction, also where it runs right between two of the four names */ string Name(int d) => d is < 45 or >= 315 ? "east" : d < 135 ? "south" : d < 225 ? "west" : "north"; var ring = arms.Select(a => a.dir).Distinct().OrderBy(d => d).ToList(); int cut = ring.Count == 0 ? 0 : Enumerable.Range(0, ring.Count).MaxBy(i => ring.Count == 1 ? 360 : Mathf.PosMod(ring[i] - ring[(i + ring.Count - 1) % ring.Count], 360)); var called = new Dictionary<int, string>(); for (int i = 0, first = 0, was = 0; i < ring.Count; i++) { int d = ring[(cut + i) % ring.Count]; if (i == 0 || Mathf.PosMod(d - was, 360) > 25 || Mathf.PosMod(d - first, 360) > 60) first = d; was = d; called[d] = Name(first); } string Side(int d) => called[d]; var sides = arms.Select(a => Side(a.dir)).Distinct().ToList(); var miss = new List<string>(); var ends = part.SelectMany(e => new[] { e.A, e.B }).Distinct().Where(n => n.Edges.Any(Street)).ToHashSet();
            foreach (var a in arms.Where(a => a.inn || !a.e.T.OneWay)) { var (got, town) = Drive(a.inn ? a.e.B : a.e.A, a.e); var to = arms.Where(b => (!b.inn || !b.e.T.OneWay) && b.e != a.e && got.Contains(b.e)).Select(b => Side(b.dir)).ToHashSet(); foreach (var s in sides) if (s != Side(a.dir) && !to.Contains(s)) miss.Add($"{Side(a.dir)} to {s}"); if (ends.Count > 0 && !town) miss.Add($"{Side(a.dir)} to the streets"); }
            foreach (var s in sides) if (ends.Count > 0 && !ends.Any(n => Drive(n, null).got.Any(e => arms.Any(b => b.e == e && Side(b.dir) == s && (!b.inn || !e.T.OneWay))))) miss.Add($"the streets to {s}");
            string line = $"interchange {++no} at {At(mids)}, reach {r:0} m: {part.Count} ramps, freeway to {string.Join(", ", sides)}, {ends.Count} ends on streets"; if (miss.Count > 0) Bad(line + "; MISSING " + string.Join("; ", miss.Distinct())); else GD.Print("ok   " + line); (HashSet<RoadEdge> got, bool town) Drive(RoadNode from, RoadEdge came)
            {
                var got = new HashSet<RoadEdge>(); var go = new Queue<(RoadNode, RoadEdge)>(); go.Enqueue((from, came)); bool town = false; while (go.Count > 0) { var (n, by) = go.Dequeue(); if (by != null && n.Edges.Any(Street)) { town = true; continue; } foreach (var e in n.Edges) { if (e == by || Street(e) || e.T.IsRail || e.T.IsPath || e.T.OneWay && e.A != n || got.Contains(e)) continue; if (by != null) { var d0 = by.A == n ? -by.C.Dir(0) : by.C.Dir(by.Length); var d1 = e.A == n ? e.C.Dir(0) : -e.C.Dir(e.Length); if (d0.Dot(d1) < -0.3f) continue; } got.Add(e); var o = e.Other(n); if (In(o.P)) go.Enqueue((o, e)); } } return (got, town);
            }
        }
        // Streets that hang together with nothing else.
        var seen = new HashSet<RoadNode>(); var nets = new List<List<RoadNode>>(); foreach (var n in net.Nodes.Values) { if (!n.Edges.Any(e => !e.T.IsRail && !e.T.IsPath) || !seen.Add(n)) continue; var own = new List<RoadNode> { n }; var q = new Stack<RoadNode>(); q.Push(n); while (q.Count > 0) { var x = q.Pop(); foreach (var e in x.Edges) if (!e.T.IsRail && !e.T.IsPath && seen.Add(e.Other(x))) { own.Add(e.Other(x)); q.Push(e.Other(x)); } } nets.Add(own); }
        foreach (var l in nets.OrderByDescending(l => l.Count).Skip(1)) { var es = l.SelectMany(n => n.Edges).Distinct().ToHashSet(); Bad($"cut off from the city: {l.Count} junctions around {At(l[0].P)}, {es.Sum(e => e.Length):0} m, {c.Buildings.Values.Count(b => es.Contains(b.Edge))} buildings"); }
        GD.Print(bad == 0 ? "WAYS GOOD" : $"{bad} PROBLEMS");
    }
}