using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>The part of Mend for freeways: streets that crossed one on the level go over it on a bridge or end before it, and a trumpet gets the loop it was missing (--trumpet x,z,quarters,gap).</summary>
public partial class Mend
{
    static bool Free(RoadEdge e) => e.T.Fast && e.T.Kind != RoadKind.Ramp;
    int Level()
    {
        var spots = new List<Vector2>(); int over = 0; for (int guard = 0; guard < 60; guard++)
        {
            var at = _c.Net.Nodes.Values.FirstOrDefault(n => n.Edges.Any(Free) && n.Edges.Any(Plain) && !n.Outside); if (at == null) break; var way = at.Edges.First(Free); var d = way.A == at ? way.C.Dir(0) : way.C.Dir(way.Length); var side = Curve2.RightOf(d); var here = _c.Net.Nodes.Values.Where(n => n.P.DistanceTo(at.P) < 90 && n.Edges.Any(Free) && n.Edges.Any(Plain)).ToList(); var mid = at.P; if (here.Where(n => MathF.Abs((n.P - at.P).Dot(side)) > 8).OrderBy(n => n.P.DistanceTo(at.P)).FirstOrDefault() is { } twin) mid = (at.P + twin.P) / 2;
            // The street with its two arms beyond both carriageways, before anything goes.
            var arms = here.SelectMany(n => n.Edges.Where(Plain).Select(e => (n, e))).Where(q => !here.Contains(q.e.Other(q.n))).ToList(); var ends = arms.Select(q => (q.e.T, n: q.e.Other(q.n))).Distinct().ToList(); var kind = arms.Count == 0 ? RoadType.Of(RoadKind.Road4) : arms.Select(q => q.e.T).OrderByDescending(t => t.Rank).First(); foreach (var e in here.SelectMany(n => n.Edges.Where(Plain)).Distinct().ToList()) if (_c.Net.Edges.ContainsKey(e.Id)) _c.Bulldoze(e);
            string told = "ends before it"; if (!spots.Any(p => p.DistanceTo(mid) < 240) && !_c.Net.Nodes.Values.Any(n => n.P.DistanceTo(mid) < 330 && n.Edges.Any(e => e.T.Kind == RoadKind.Ramp)) && Bridge(mid, d, side, kind) is { } why) { told = why; if (why.StartsWith("goes")) over++; } spots.Add(mid); GD.Print($"  {kind.Kind} at {At(mid)} {told}");
        }
        return over;
    }
    /// <summary>A bridge over a freeway from street to street, as near as the climb allows.</summary>
    string Bridge(Vector2 mid, Vector2 along, Vector2 side, RoadType kind)
    {
        string why = "ends before it: no street on both sides"; var both = new[] { 1, -1 }.Select(s => _c.Net.Nodes.Values.Where(n => { var v = n.P - mid; float a = v.Dot(side * s); return a is > 105 and < 330 && MathF.Abs(v.Dot(along)) < a * 0.35f && n.Edges.Count(Plain) is > 0 and < 4 && n.Edges.All(Plain); }).OrderBy(n => (n.P - mid).Dot(side * s) + 2 * MathF.Abs((n.P - mid).Dot(along))).Take(7).ToList()).ToArray(); float deck = 0; foreach (var e in _c.Net.EdgesIn(new Rect2(mid, Vector2.Zero).Grow(40))) if (Free(e)) deck = Math.Max(deck, e.HeightAt(e.C.Closest(mid, out _))); deck += 7.6f; float Up(Vector2 p) => Math.Max(0, deck - Math.Max(W.Water, _c.Hf.Sample(p.X, p.Y)));
        foreach (var (a, b) in both[0].SelectMany(a => both[1].Select(b => (a, b))).OrderBy(q => q.a.P.DistanceTo(q.b.P)).Take(30)) foreach (var k in new[] { kind.Kind, RoadKind.Road4, RoadKind.Road })
        {
            var u = (b.P - a.P).Normalized(); if (MathF.Abs(u.Dot(side)) < 0.9f) continue; var cross = a.P + u * ((mid - a.P).Dot(side) / u.Dot(side)); float w = 34; var p = cross - u * w; var q = cross + u * w; if (p.DistanceTo(a.P) < 60 || q.DistanceTo(b.P) < 60) continue; var t = RoadType.Of(k); var parts = new[] { (a.P, p, 0f, Up(p)), (p, q, Up(p), Up(q)), (q, b.P, Up(q), 0f) }; bool ok = true; foreach (var (x, y, i, j) in parts) { var plan = _c.Planner.Plan(new List<Curve2> { Curve2.Line(x, y) }, t, i, j); if (!plan.Ok || plan.Cross.Any(c => !c.Over && c.S > 1 && c.S < plan.Length - 1)) { ok = false; why = "ends before it: " + (plan.Error ?? "other streets in the way"); break; } } if (!ok) continue;
            var made = new List<RoadEdge>(); foreach (var (x, y, i, j) in new[] { parts[1], parts[0], parts[2] }) { var plan = _c.Planner.Plan(new List<Curve2> { Curve2.Line(x, y) }, t, i, j); if (!plan.Ok || _c.BuildRoad(plan) is not { Count: > 0 } l) { why = "ends before it: " + plan.Error; ok = false; break; } made.AddRange(l); }
            if (ok) return $"goes over on a bridge of {a.P.DistanceTo(b.P):0} m"; foreach (var e in made) if (_c.Net.Edges.ContainsKey(e.Id)) _c.Bulldoze(e);
        }
        return why;
    }
    /// <summary>What is left of streets near a freeway: ends in the air or without a house, and bits that hang together with nothing.</summary>
    int Stumps()
    {
        int k = 0; bool Near(RoadEdge e) => e.AnyBridge || _c.Net.EdgesIn(new Rect2(e.C.At(e.Length / 2), Vector2.Zero).Grow(e.Length / 2 + 150)).Any(Free); for (int guard = 0; guard < 300; guard++)
        {
            var e = _c.Net.Edges.Values.FirstOrDefault(e => Plain(e) && (e.A.Edges.Count == 1 && !e.A.Outside || e.B.Edges.Count == 1 && !e.B.Outside) && (Near(e) || e.Length < 130 && e.T.Rank >= RoadType.Of(RoadKind.Road).Rank) && _c.Facing(e).Count == 0); if (e == null) break; _c.Bulldoze(e); k++;
        }
        foreach (var b in _c.Buildings.Values.Where(b => _c.RoadThrough(b.Ground, b.Y, true)).ToArray()) { GD.Print($"  {b.Look} at {At(b.Center)} stood on a road"); _c.TearDown(b); }
        var seen = new HashSet<RoadNode>(); foreach (var n in _c.Net.Nodes.Values.ToList())
        {
            if (!_c.Net.Nodes.ContainsKey(n.Id) || !n.Edges.Any(e => !e.T.IsRail && !e.T.IsPath) || !seen.Add(n)) continue; var own = new HashSet<RoadEdge>(); var q = new Stack<RoadNode>(); q.Push(n); while (q.Count > 0) { var x = q.Pop(); foreach (var e in x.Edges) if (!e.T.IsRail && !e.T.IsPath) { own.Add(e); if (seen.Add(e.Other(x))) q.Push(e.Other(x)); } } if (own.Count > 8 || own.Any(e => e.T.Fast || e.A.Outside || e.B.Outside)) continue; foreach (var e in own) if (_c.Net.Edges.ContainsKey(e.Id)) { _c.Bulldoze(e); k++; }
        }
        return k;
    }
    static Vector2 Quarter(Vector2 v, int k) { for (; k > 0; k--) v = new(-v.Y, v.X); return v; }
    /// <summary>The loop of a trumpet, from the freeway that ends to the far side of the one that goes on.</summary>
    void Loop(string arg)
    {
        var a = arg.Split(',').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); var o = new Vector2(a[0], a[1]); int k = (int)a[2]; float g = a[3], s = 9; Vector2 D(float x, float y) => Quarter(new Vector2(x, y), k); Vector2 P(float x, float y) => o + D(x, y);
        var tip = _c.Net.Nodes.Values.Where(n => n.Edges.Count == 1 && Free(n.Edges[0]) && !n.Outside).OrderBy(n => n.P.DistanceTo(P(s, -61))).First(); var d = -Out(tip.Edges[0], tip); GD.Print($"  the freeway ends at {At(tip.P)}, heading {d}, height {tip.Y:0.0}"); foreach (float r in new[] { 46f, 50, 54, 58, 64, 70 }) foreach (float far in new[] { 0f, 20, 40, 70, 100 })
        {
            var on = P(s + r - far, -g); var tie = MergeLane.Tie(on, D(-1, 0), 0, RoadType.Of(RoadKind.Highway), 1, true); var ways = new List<List<Curve2>>(); float gap = MathF.Abs((tip.P - tie.At).Dot(D(0, 1))); if (far == 0) ways.Add(new() { Curve2.ArcFrom(tip.P, d, gap / 1f, MathF.PI * 1.5f) }); var c1 = Curve2.ArcFrom(tip.P, d, r, MathF.PI); if (PathMaker.Slip(c1.B, c1.Dir(c1.Length), null, tie.At, tie.Dir, tie) is { } rest) ways.Add(rest.Prepend(c1).ToList());
            foreach (var l in ways) { bool was = _c.Planner.RoundCorners; _c.Planner.RoundCorners = false; var plan = _c.Planner.Plan(l, RoadType.Of(RoadKind.Ramp), Math.Max(0, tip.Y - _c.Hf.Sample(tip.P.X, tip.P.Y)), 0, null, on); _c.Planner.RoundCorners = was; string why = plan.Error; if (plan.Ok && _c.BuildRoad(plan) is { Count: > 0 }) { GD.Print($"  loop of {r:0} m built, {plan.Length:0} m long"); if (_c.Net.NearestNode(on, 3, x => x.Legs.Length > 2) is { } n) foreach (var e in City.RampsAt(n).ToArray()) if (MergeLane.Length(n, e) < 1 && _c.SetMergeLane(n, e, 200) is { } w) GD.Print("  no merge lane: " + w); return; } GD.Print($"    loop {r:0}, {far:0} on: {why}"); }
        }
        GD.Print("BAD  no loop fits");
    }
}