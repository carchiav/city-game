using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>A junction, the end of a road or a spot in the middle of one that is taken somewhere else, with all roads that hang on it.</summary>
public sealed class RoadMove
{
    /// <summary>What is moved: a node, or a spot on a road where there is none yet.</summary>
    public RoadNode Node; public RoadEdge Edge; public float S;
    public Vector2 From, To; public float Y; public double Cost; public string No; public readonly HashSet<Building> Lost = new(); public readonly List<Arm> Arms = new(); public bool Ok => No == null && Arms.Count > 0;
    /// <summary>A road as far as it comes along: its pieces from the spot outwards, where that ends, and the new way, seen in the direction in which the pieces run.</summary>
    public sealed class Arm
    {
        public readonly List<RoadEdge> Chain = new(); public bool Out, Soft; public RoadNode Far; /* cut in the middle of the last piece, here */ public bool Cut; public float CutS; public Vector2 Near, Q, Into, D0; public float Length; public RoadPlan Plan; public RoadType T => Chain[0].T;
    }
}

public sealed partial class RoadNetwork
{
    /// <summary>Lays a road anew between two nodes in place of a chain of pieces, one after the other along the way. The heights come from the plan, brought to those of the two nodes.</summary>
    internal List<RoadEdge> Relay(List<RoadEdge> chain, RoadPlan plan, RoadNode a, RoadNode b)
    {
        var first = chain[0]; var last = chain[^1]; var made = new List<RoadEdge>(); const RoadOpt ends = RoadOpt.TurnA | RoadOpt.TurnB; bool lanes = first.T.TakesMergeLane; var cross = new List<float>(); float len = chain.Sum(e => e.Length), at = 0; foreach (var e in chain) { cross.AddRange(e.Cross.Select(c => (at + c) / len * plan.Length)); at += e.Length; }
        float da = a.Y - plan.HeightAt(0), db = b.Y - plan.HeightAt(plan.Length), fade = Math.Min(80, plan.Length * 0.5f); float High(float s) => plan.HeightAt(s) + da * Math.Max(0, 1 - s / fade) + db * Math.Max(0, 1 - (plan.Length - s) / fade);
        foreach (var e in chain) Drop(e); foreach (var n in chain.SelectMany(e => new[] { e.A, e.B }).Distinct()) if (n != a && n != b && n.Edges.Count == 0) DropNode(n); float from = 0; var x = a;
        for (int i = 0; i < plan.Pieces.Count; i++)
        {
            var c = plan.Pieces[i]; bool end = i == plan.Pieces.Count - 1; var y = end ? b : AddNode(c.B, High(from + c.Length)); int k = ProfileCount(c.Length); var h = new float[k]; var br = new bool[k]; for (int j = 0; j < k; j++) { float s = from + c.Length * j / (k - 1); h[j] = High(s); br[j] = plan.BridgeAt(s); }
            var opt = first.Opt & ~ends; if (lanes) opt = first.Opt; else { if (i == 0) opt |= first.Opt & RoadOpt.TurnA; if (end) opt |= last.Opt & RoadOpt.TurnB; } var e = AddEdge(x, y, first.T, c, h, br, first.Name, 0, opt); e.Wear = first.Wear; float s0 = from; e.Cross = cross.Where(q => q > s0 + RoadEdge.CrossAway && q < s0 + c.Length - RoadEdge.CrossAway).Select(q => q - s0).ToArray();
            for (int d = 0; d < 2; d++) { e.Cars[d] = first.Cars[d]; e.Trucks[d] = first.Trucks[d]; e.Walkers[d] = first.Walkers[d]; e.Time[d] = first.Time[d] * c.Length / Math.Max(1, first.Length); } e.CommuteMin = first.CommuteMin; e.Customers = first.Customers; e.FreightMin = first.FreightMin; e.Jobless = first.Jobless; e.JobsNear = first.JobsNear; e.Hood = first.Hood; e.Comp = first.Comp; e.Bus = first.Bus; float share = Math.Clamp(c.Length / Math.Max(1, len), 0, 1); e.PaidHomes = chain.Sum(q => q.PaidHomes) * share; e.PaidJobs = chain.Sum(q => q.PaidJobs) * share; e.PaidFront = chain.Sum(q => q.PaidFront) * share;
            made.Add(e); from += c.Length; x = y;
        }
        Rename(a, first.Id, made[0].Id); Rename(b, last.Id, made[^1].Id); return made;
    }
}

public sealed partial class City
{
    /// <summary>A longer road comes along only this far; the rest stays where it is.</summary>
    const float MoveReach = 260;
    /// <summary>Why nobody can take hold of this junction or end, or null.</summary>
    public static string WhyNoMove(RoadNode n)
    {
        if (n.Outside) return "The road leaves the map here"; if (n.Edges.Any(e => e.T.IsRail)) return "Tracks can't be moved"; if (n.Edges.Any(InRing)) return "This belongs to a roundabout"; int fast = n.Edges.Count(e => e.T.TakesMergeLane); if (fast > 0 && n.Edges.Count > fast) return "Something joins the highway here. Move its other end";
        if (fast > 2 || fast == 2 && n.Edges[0].T != n.Edges[1].T) return "The highway parts or changes its lanes here"; if (n.Edges.Any(e => e.Merge(0) || e.Merge(1))) return "There is a merge lane here"; return n.Edges.Count == 0 ? "Nothing to move here" : null;
    }
    static bool InRing(RoadEdge e) => e.T.OneWay && !e.T.Fast && e.C.IsArc && e.C.R <= 56.5f && new[] { e.A, e.B }.All(n => n.Edges.Any(x => x != e && x.T.OneWay && x.C.IsArc && x.C.C.DistanceTo(e.C.C) < 0.6f));
    /// <summary>The same for a spot in the middle of a road.</summary>
    public static string WhyNoBend(RoadEdge e) => e.T.IsRail ? "Tracks can't be moved" : InRing(e) ? "This belongs to a roundabout" : e.Merge(0) || e.Merge(1) ? "There is a merge lane here" : e.Length < 40 ? "Too short to bend" : null;

    public RoadMove PlanMove(RoadNode n, Vector2 to) => PlanMove(new RoadMove { Node = n, From = n.P, To = to, No = WhyNoMove(n) });
    public RoadMove PlanBend(RoadEdge e, float s, Vector2 to) => PlanMove(new RoadMove { Edge = e, S = Math.Clamp(s, 16, Math.Max(16, e.Length - 16)), From = e.C.At(s), To = to, No = WhyNoBend(e) });
    RoadMove PlanMove(RoadMove m)
    {
        if (m.No != null) return m; if (m.Edge != null) m.From = m.Edge.C.At(m.S); var by = m.To - m.From; float far = by.Length(); if (far < 1) { m.No = "Drag it somewhere else"; return m; } if (far > 200) { m.No = "Too far in one go"; return m; }
        if (m.Node != null) foreach (var e in m.Node.Edges) { if (e.A == e.B) { m.No = "This road leads back to where it begins"; return m; } m.Arms.Add(Walk(e, e.A == m.Node, 0, m.Node, far)); } else { m.Arms.Add(Walk(m.Edge, true, m.S, null, far)); m.Arms.Add(Walk(m.Edge, false, m.Edge.Length - m.S, null, far)); }
        if (m.Arms.SelectMany(a => a.Chain.Skip(m.Edge != null ? 1 : 0)).GroupBy(e => e).Any(g => g.Count() > 1)) { m.No = "These roads lead back into each other"; return m; }
        // Every road is turned and stretched as a whole, so straight ones stay straight. Where it was cut, or goes on in line behind, it swings in gently instead.
        var gone = m.Arms.SelectMany(a => a.Chain).ToHashSet(); bool pair = m.Arms.Count == 2 && (m.Edge != null || m.Arms[0].D0.Dot(m.Arms[1].D0) < -0.95f); Vector2 Spin(RoadMove.Arm a, Vector2 d) => d.Rotated((a.Q - a.Near).AngleTo(a.Q - (a.Near + by))); Vector2 through = default; if (pair) through = (Spin(m.Arms[0], m.Arms[0].D0) - Spin(m.Arms[1], m.Arms[1].D0)).Normalized();
        double cost = 0; bool round = Planner.RoundCorners; var hit = new HashSet<Building>(); float y = 0; int count = 0; float Up(Vector2 p, float h) => Math.Max(0, h - Math.Max(W.Water, Hf.Sample(p.X, p.Y))); float up = m.Node != null ? m.Node.Edges.Any(e => e.BridgeAt(e.A == m.Node ? 0 : e.Length)) ? Up(m.Node.P, m.Node.Y) : 0 : m.Edge.BridgeAt(m.S) ? Up(m.From, m.Edge.HeightAt(m.S)) : 0;
        try
        {
            Planner.RoundCorners = false; Planner.Ignore = gone;
            for (int i = 0; i < m.Arms.Count; i++)
            {
                var a = m.Arms[i]; var p = a.Near + by; if (p.DistanceTo(a.Q) < 12) { m.No ??= "No room for the road between these two"; break; } List<Curve2> way; Vector2? d0 = pair ? i == 0 ? through : -through : m.Arms.Count == 1 ? null : Spin(a, a.D0);
                if (a.Soft || pair) way = PathMaker.Smooth(p, d0, a.Q, a.Soft ? a.Into : Spin(a, a.Into)); else way = Turned(a, p); if (way == null) { m.No ??= "No gentle bend fits here"; break; }
                if (!a.Out) way = way.AsEnumerable().Reverse().Select(c => c.Reversed()).ToList(); var end = a.Cut ? 0 : a.Chain[^1].BridgeAt(a.Out ? a.Chain[^1].Length : 0) ? Up(a.Far.P, a.Far.Y) : 0; if (a.Cut && a.Chain[^1].BridgeAt(a.CutS)) end = Up(a.Q, a.Chain[^1].HeightAt(a.CutS)); bool raised = a.Chain.Any(e => e.AnyBridge); Vector2? mid = !a.Cut && a.Far.P.DistanceTo(a.Q) > 0.3f ? a.Far.P : null;
                Planner.Hop = raised; var plan = a.Plan = Planner.Plan(way, a.T, a.Out ? up : end, a.Out ? end : up, a.Out ? null : mid, a.Out ? mid : null); Planner.Hop = false; if (!plan.Ok) { m.No ??= plan.Error; continue; } if (plan.Square.Count > 0 || plan.Trims.Count > 0) { m.No ??= "Another road bends here"; continue; }
                foreach (var x in plan.Cross) { float s = a.Out ? x.S : plan.Length - x.S; if (!x.Over && s < plan.Length - 3) { m.No ??= $"{x.E?.Name ?? x.Node?.Edges.FirstOrDefault(q => !gone.Contains(q))?.Name ?? "Another road"} is in the way"; break; } } y += plan.HeightAt(a.Out ? 0 : plan.Length); count++;
                var mine = HitBy(plan); hit.UnionWith(mine); cost += Math.Max(0, plan.Cost - mine.Where(b => b.Civic == null).Sum(b => (double)BuyOut(b))) * 0.6;
            }
        }
        finally { Planner.RoundCorners = round; Planner.Ignore = null; Planner.Hop = false; }
        if (m.No != null) return m; for (int i = 0; i < m.Arms.Count; i++) for (int j = 0; j < i; j++) { Vector2 Go(RoadMove.Arm a) => a.Out ? a.Plan.Pieces[0].Dir(0) : -a.Plan.Pieces[^1].Dir(a.Plan.Pieces[^1].Length); if (Go(m.Arms[i]).Dot(Go(m.Arms[j])) > 0.9f && !m.Arms[i].T.Fast && !m.Arms[j].T.Fast) { m.No = "The roads would meet at too sharp an angle"; return m; } }
        // Who loses the street in front of the door goes as well.
        foreach (var e in gone) foreach (var b in Facing(e)) if (!hit.Contains(b) && !Keeps(b, m, gone)) hit.Add(b); m.Y = y / Math.Max(1, count); foreach (var b in hit) { if (b.Civic != null || b.Fixed) { m.No = b.Civic != null ? InWay(b) : "A building you placed is in the way"; return m; } m.Lost.Add(b); cost += BuyOut(b); } m.Cost = Math.Max(1, cost); return m;
    }
    /// <summary>Whether a building still stands at a street when these roads have moved.</summary>
    bool Keeps(Building b, RoadMove m, HashSet<RoadEdge> gone)
    {
        var f = b.FrontMid; bool At(Curve2 c, float half) { float s = c.Closest(f, out float d); return d < half + 6.5f && (d < 0.5f || (c.At(s) - f).Normalized().Dot(b.Front) > 0.55f); }
        foreach (var a in m.Arms) { if (a.T.Zonable) foreach (var c in a.Plan.Pieces) if (At(c, a.T.Half)) return true; if (a.Cut) { var e = a.Chain[^1]; var rest = a.Out ? e.C.Sub(a.CutS, e.Length) : e.C.Sub(0, a.CutS); if (e.T.Zonable && At(rest, e.T.Half)) return true; } } return Net.EdgesIn(new Rect2(f, Vector2.Zero).Grow(34)).Any(e => !gone.Contains(e) && Fronts(b.Civic, e) && !e.BridgeAt(e.C.Closest(f, out _)) && At(e.C, e.T.Half));
    }
    /// <summary>One road from the spot on, through joints that do nothing, to the next junction or as far as it comes along.</summary>
    static RoadMove.Arm Walk(RoadEdge e, bool along, float s, RoadNode n, float shift)
    {
        var a = new RoadMove.Arm { Out = along, Near = along ? e.C.At(s) : e.C.At(e.Length - s), D0 = along ? e.C.Dir(s) : -e.C.Dir(e.Length - s) }; float most = Math.Clamp(shift * 6, 130, MoveReach), room = e.Length - s; a.Chain.Add(e); float len = room;
        while (true)
        {
            var last = a.Chain[^1]; var o = along ? last.B : last.A; float whole = a.Chain.Count == 1 ? last.Length - s : last.Length;
            if (len > MoveReach + 40 && whole - (len - most) > 14) { a.Cut = a.Soft = true; float into = whole - (len - most); a.CutS = along ? last.Length - whole + into : whole - into; a.Q = last.C.At(a.CutS); a.Into = along ? last.C.Dir(a.CutS) : -last.C.Dir(a.CutS); a.Length = most; return a; }
            var x = o.Edges.Count == 2 && !o.Outside && o != n ? o.Edges[0] == last ? o.Edges[1] : o.Edges[0] : null; const RoadOpt ends = RoadOpt.TurnA | RoadOpt.TurnB; bool goes = x != null && x.T == last.T && (along ? x.A : x.B) == o && !a.Chain.Contains(x) && (x.Opt & ~ends) == (last.Opt & ~ends) && !x.Merge(0) && !x.Merge(1) && x.Name == last.Name;
            if (goes) { var d1 = along ? last.C.Dir(last.Length) : -last.C.Dir(0); var d2 = along ? x.C.Dir(0) : -x.C.Dir(x.Length); goes = d1.Dot(d2) > 0.98f; } if (goes && len < MoveReach) { a.Chain.Add(x); len += x.Length; continue; }
            a.Far = o; a.Q = along ? last.C.B : last.C.A; a.Into = along ? last.C.Dir(last.Length) : -last.C.Dir(0); a.Length = len; a.Soft = last.T.Fast || o.Edges.Count == 2 && o.Edges.All(q => q == last || (q.A == o ? q.C.Dir(0) : -q.C.Dir(q.Length)).Dot(a.Into) > 0.9f); return a;
        }
    }
    /// <summary>The old shape turned and stretched so that it begins at the new spot and still ends where it did.</summary>
    static List<Curve2> Turned(RoadMove.Arm a, Vector2 p)
    {
        Vector2 u = a.Near - a.Q, v = p - a.Q; float k = v.Length() / Math.Max(1, u.Length()), turn = u.AngleTo(v); Vector2 Go(Vector2 q) => a.Q + (q - a.Q).Rotated(turn) * k; var l = new List<Curve2>(); bool cut = a.Chain[0].Length > 0 && a.Near.DistanceTo(a.Out ? a.Chain[0].C.A : a.Chain[0].C.B) > 0.3f;
        for (int i = 0; i < a.Chain.Count; i++) { var c = a.Chain[i].C; if (!a.Out) c = c.Reversed(); if (i == 0 && cut) c = c.Sub(c.Closest(a.Near, out _), c.Length); for (int j = 0, n = c.Count(); j < n; j++) { var q = c.Part(j); l.Add(q.IsArc ? Curve2.Arc(Go(q.C), q.R * k, q.A0 + turn, q.Sweep) : Curve2.Line(Go(q.A), Go(q.B))); } }
        for (int i = 1; i < l.Count; i++) if (!l[i].IsArc && !l[i - 1].IsArc && l[i].Dir(0).Dot(l[i - 1].Dir(0)) > 0.99999f) { l[i - 1] = Curve2.Line(l[i - 1].A, l[i].B); l.RemoveAt(i--); } return l;
    }

    /// <summary>Does it, as one step for undo. Null when it worked.</summary>
    public string Move(RoadMove m)
    {
        if (m.No != null) return m.No; if (Purse < m.Cost) return "Not enough money"; var area = new Rect2(m.From, Vector2.Zero).Expand(m.To).Grow(140); foreach (var a in m.Arms) { foreach (var e in a.Chain) area = area.Merge(e.C.Bounds(120)); foreach (var c in a.Plan.Pieces) area = area.Merge(c.Bounds(120)); }
        var facing = m.Arms.SelectMany(a => a.Chain).Distinct().SelectMany(Facing).Distinct().ToList(); var u = Begin("upgrade", area); Spend(u, m.Cost); foreach (var b in m.Lost) if (Buildings.ContainsKey(b.Id)) { u.Removed.Add(b); Unregister(b); }
        var n = m.Node; if (n == null) { var e0 = m.Edge; n = Net.Split(e0, m.S); foreach (var a in m.Arms) a.Chain[0] = n.Edges.First(e => a.Out ? e.A == n : e.B == n); foreach (var a in m.Arms) if (a.Cut && a.Chain.Count == 1 && a.Out) a.CutS -= m.S; }
        var made = new List<RoadEdge>(); var cuts = new List<RoadNode>(); foreach (var a in m.Arms) if (a.Cut) { var e = a.Chain[^1]; a.Far = Net.Split(e, a.CutS); cuts.Add(a.Far); a.Chain[^1] = a.Far.Edges.First(x => a.Out ? x.B == a.Far : x.A == a.Far); }
        /* A junction with a number never changes its place: undo and other players go by that. So it becomes a new one with the signs and lanes of the old. */ var old = n; n = Net.AddNode(m.To, m.Y); n.Set = old.Set; n.Links = old.Links.ToArray(); n.Control = old.Control; (n.Green, n.GreenWant) = (old.Green, old.GreenWant); foreach (var a in m.Arms) { var chain = a.Out ? a.Chain : a.Chain.AsEnumerable().Reverse().ToList(); made.AddRange(Net.Relay(chain, a.Plan, a.Out ? n : a.Far, a.Out ? a.Far : n)); a.Far.Flat = null; }
        foreach (var x in cuts.Concat(made.SelectMany(e => new[] { e.A, e.B })).Append(n).Distinct().ToList()) if (Net.Nodes.ContainsKey(x.Id) && x.Edges.Count == 2) Net.TryMerge(x); Net.Commit(); /* once: plots are cut in the same order for everybody who plays along */ AfterRoads(made, u);
        foreach (var b in facing) if (Buildings.ContainsKey(b.Id)) { if (b.Edge == null || Net.Edges.GetValueOrDefault(b.Edge.Id) != b.Edge) Attach(b); if (b.Edge == null && b.Civic == null && !b.Fixed) { u.Removed.Add(b); Unregister(b); } } return null;
    }

    /// <summary>Where a moved junction would lie well: on the straight line between two of its neighbors, or at the crossing of two such lines. Lines: what it is lined up with.</summary>
    public Vector2 MoveSnap(RoadNode n, Vector2 p, float reach, List<(Vector2 a, Vector2 b)> lines)
    {
        lines.Clear(); if (n == null) return p; var q = n.Edges.Where(e => e.A != e.B).Select(e => e.Other(n).P).ToList(); var on = new List<(Vector2 a, Vector2 b, Vector2 at, float d)>(); for (int i = 0; i < q.Count; i++) for (int j = 0; j < i; j++) { var ab = q[j] - q[i]; float l = ab.Length(); if (l < 30) continue; float t = (p - q[i]).Dot(ab) / (l * l); if (t < 0.08f || t > 0.92f) continue; var at = q[i] + ab * t; float d = at.DistanceTo(p); if (d < reach) on.Add((q[i], q[j], at, d)); }
        if (on.Count == 0) return p; on.Sort((x, y) => x.d.CompareTo(y.d)); var one = on[0]; foreach (var two in on.Skip(1)) { var d1 = (one.b - one.a).Normalized(); var d2 = (two.b - two.a).Normalized(); float den = d1.Cross(d2); if (MathF.Abs(den) < 0.3f) continue; var x = one.a + d1 * ((two.a - one.a).Cross(d2) / den); if (x.DistanceTo(p) > reach * 1.3f) continue; lines.Add((one.a, one.b)); lines.Add((two.a, two.b)); return x; }
        lines.Add((one.a, one.b)); return one.at;
    }
}
