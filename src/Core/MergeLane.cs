using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// The extra lane on the outside of a highway after a ramp joins it, or before one leaves it. It is part of the highway itself: one switch for each direction
/// (RoadOpt.TurnB for traffic from A to B, TurnA for the other way), the pavement a little wider on that side, and a taper wherever it does not run on into a
/// ramp or into the next piece. Traffic from the ramp drives into it without stopping and moves over when there is room.
/// </summary>
public static class MergeLane
{
    public const float Taper = 40; /// <summary>The lengths the player can choose from, in metres. 0 is none.</summary>
    public static readonly float[] Sizes = { 0, 100, 200, 300, 400 };

    /// <summary>Which highway a ramp joins (or leaves) at a junction: the piece on which its merge lane would lie, the direction of travel on it, and whether the ramp is on the right-hand side.</summary>
    public static bool At(RoadNode n, RoadEdge ramp, out bool joins, out RoadEdge main, out int way, out bool right)
    {
        joins = ramp.B == n; main = null; way = 0; right = false; if (ramp.T.Kind != RoadKind.Ramp || ramp.A == ramp.B) return false; var go = joins ? ramp.C.Dir(ramp.Length) : ramp.C.Dir(0);
        if (Next(n, go, joins, null, 0.6f) is not { } m || Next(n, go, !joins, null, 0.6f) is not { } b) return false; (main, way) = m; float s = Math.Min(30, ramp.Length * 0.5f); var p = ramp.C.At(joins ? ramp.Length - s : s); right = b.e.C.Lateral(p, out _) * (b.way == 0 ? 1 : -1) > 0; return true;
    }
    /// <summary>
    /// Where a ramp begins (or ends) beside a highway: p in the middle of it, dir the way the traffic goes, bend how much the highway bends that way (right positive), side 1 for a
    /// ramp on the right. The outer edge of the ramp lies right on the outer edge of the highway, or on that of its merge lane, so that wall and line run on from one to the other.
    /// </summary>
    public static PathMaker.Main Tie(Vector2 p, Vector2 dir, float bend, RoadType main, float side, bool lane)
    {
        float ramp = RoadType.Of(RoadKind.Ramp).Asphalt, off = main.Asphalt + (lane && side > 0 ? main.MergeW : 0) - ramp; return new(dir, bend / (1 - bend * side * off), main.Asphalt + ramp + 1.4f - off, side, p + Curve2.RightOf(dir) * side * off);
    }
    /// <summary>Where this ramp ought to begin or end beside its highway, the way things are now.</summary>
    public static PathMaker.Main? Tie(RoadNode n, RoadEdge ramp)
    {
        if (!At(n, ramp, out bool joins, out var m, out int w, out bool right)) return null; var go = Go(m, w, !joins); float bend = m.C.IsArc ? MathF.Sign(m.C.Sweep) * (w == 0 ? 1 : -1) / m.C.R : 0; return Tie(n.P, go, bend, m.T, right ? 1 : -1, right && m.Merge(w));
    }
    /// <summary>The highway that goes on from here in this direction (on), or that comes in along it.</summary>
    static (RoadEdge e, int way)? Next(RoadNode n, Vector2 go, bool on, RoadEdge not, float least)
    {
        (RoadEdge, int)? best = null; foreach (var x in n.Edges)
        {
            if (x == not || !x.T.TakesMergeLane || x.A == x.B) continue; bool a = x.A == n; int w = a == on ? 0 : 1; if (w == 1 && x.T.OneWay) continue; var d = (a ? x.C.Dir(0) : x.C.Dir(x.Length)) * (w == 0 ? 1 : -1); if (d.Dot(go) > least) { least = d.Dot(go); best = (x, w); }
        }
        return best;
    }
    static RoadNode EndOf(RoadEdge e, int way, bool end) => way == 0 == end ? e.B : e.A;
    static Vector2 Go(RoadEdge e, int way, bool end) => (way == 0 == end ? e.C.Dir(e.Length) : e.C.Dir(0)) * (way == 0 ? 1 : -1);
    /// <summary>Where the lanes of this piece begin or end in a taper: two bits for each direction, its start and its end.</summary>
    public static byte Tapers(RoadEdge e)
    {
        int f = 0; for (int w = 0; w < 2; w++) if (e.Merge(w)) foreach (bool end in new[] { false, true })
        {
            var n = EndOf(e, w, end); bool runs = n.Outside || Next(n, Go(e, w, end), end, e, 0.97f) is { } x && x.e.Merge(x.way) && x.e.T == e.T;
            foreach (var r in n.Edges) runs |= r.T.Kind == RoadKind.Ramp && At(n, r, out bool joins, out var m, out int mw, out bool right) && right && joins != end && m == e && mw == w; if (!runs) f |= 1 << (w * 2 + (end ? 1 : 0));
        }
        return (byte)f;
    }
    /// <summary>Whether a ramp that arrives here has a lane of its own to drive into.</summary>
    public static bool Free(RoadNode n, RoadEdge ramp) => ramp.B == n && At(n, ramp, out _, out var m, out int w, out bool right) && right && m.Merge(w) && !(Next(n, Go(m, w, false), false, m, 0.97f) is { } x && x.e.Merge(x.way));

    /// <summary>The pieces of highway from a ramp onwards (or back from it), as far as nothing else meets them.</summary>
    public static List<(RoadEdge e, int way)> Run(RoadNode n, RoadEdge main, int way, bool joins, float len, Func<RoadEdge, int, bool> ok, out float got)
    {
        var l = new List<(RoadEdge, int)>(); got = 0; var e = main; while (e != null && ok(e, way) && !l.Any(x => x.Item1 == e))
        {
            l.Add((e, way)); got += e.Length; if (got >= len) break; var m = EndOf(e, way, joins); if (m.Edges.Count != 2 || m.Outside) break; if (Next(m, Go(e, way, joins), joins, e, 0.999f) is not { } x || x.e.T != e.T) break; (e, way) = x;
        }
        return l;
    }
    /// <summary>Whether this piece of merge lane belongs to a ramp: one that joins somewhere behind it, or one that leaves further on, with the lane running all the way.</summary>
    public static bool Used(RoadEdge e0, int w0)
    {
        foreach (bool end in new[] { false, true })
        {
            var (e, w) = (e0, w0); for (int i = 0; i < 40; i++)
            {
                var n = EndOf(e, w, end); foreach (var r in n.Edges) if (r.T.Kind == RoadKind.Ramp && At(n, r, out bool joins, out var m, out int mw, out bool right) && right && joins != end && m == e && mw == w) return true;
                if (n.Outside || Next(n, Go(e, w, end), end, e, 0.97f) is not { } x || x.e.T != e.T || !x.e.Merge(x.way) || x.e == e0) break; (e, w) = x;
            }
        }
        return false;
    }
    /// <summary>Takes away merge lanes that no ramp leads into or out of any more, and joins the pieces of highway they kept apart.</summary>
    public static void Tidy(RoadNetwork net, Rect2? box = null)
    {
        var odd = (box is { } b ? net.EdgesIn(b) : net.Edges.Values.AsEnumerable()).Where(e => e.T.TakesMergeLane).SelectMany(e => new[] { 0, 1 }.Where(w => e.Merge(w) && !Used(e, w)).Select(w => (e, w))).ToList(); var joints = new HashSet<RoadNode>();
        foreach (var (e, w) in odd) { net.SetOpt(e, e.Opt & ~Bit(w)); joints.Add(e.A); joints.Add(e.B); } foreach (var n in joints) if (net.Nodes.ContainsKey(n.Id)) net.TryMerge(n);
    }
    /// <summary>How long the lane at a ramp is now.</summary>
    public static float Length(RoadNode n, RoadEdge ramp) { if (!At(n, ramp, out bool joins, out var m, out int w, out _) || !m.Merge(w)) return 0; Run(n, m, w, joins, 1e9f, (e, k) => e.Merge(k), out float got); return got; }

    static RoadOpt Bit(int way) => way == 0 ? RoadOpt.TurnB : RoadOpt.TurnA;
    /// <summary>Makes the lane at a ramp this long, or takes it away. Leaves the pieces it lies on in made. Ends the edit with Commit.</summary>
    public static void Set(RoadNetwork net, RoadNode n, RoadEdge ramp, float len, List<RoadEdge> made)
    {
        if (!At(n, ramp, out bool joins, out var m, out int w, out _)) return; var old = Run(n, m, w, joins, 1e9f, (e, k) => e.Merge(k), out _); var joints = new HashSet<RoadNode>();
        foreach (var (e, k) in old) { net.SetOpt(e, e.Opt & ~Bit(k)); joints.Add(e.A); joints.Add(e.B); } joints.Remove(n); foreach (var j in joints) if (net.Nodes.ContainsKey(j.Id) && j.Edges.Count == 2) net.TryMerge(j);
        if (len <= 0 || !At(n, ramp, out joins, out m, out w, out _)) return; var run = Run(n, m, w, joins, len, (_, _) => true, out float got); for (int i = 0; i < run.Count; i++)
        {
            var (e, k) = run[i]; if (i == run.Count - 1 && got - len > 60)
            {
                float use = e.Length - (got - len); bool first = joins == (k == 0); if (use < 20 && i > 0) break; var at = net.Split(e, first ? use : e.Length - use); e = at.Edges.First(x => first ? x.B == at : x.A == at);
            }
            net.SetOpt(e, e.Opt | Bit(k)); made.Add(e);
        }
    }
}

public sealed partial class City
{
    public double MergeCost(float metres) => metres * 9000 * Here.Build * Prices;
    /// <summary>The ramps that meet a highway at this junction, on the side where a merge lane can be.</summary>
    public static IEnumerable<RoadEdge> RampsAt(RoadNode n) => n.Edges.Where(e => MergeLane.At(n, e, out _, out _, out _, out bool right) && right);
    /// <summary>How long a merge lane this ramp could get, up to what is asked for, and why it can't have one.</summary>
    public float MergeRoom(RoadNode n, RoadEdge ramp, float want, out string why, List<Building> hit = null)
    {
        why = null; if (!MergeLane.At(n, ramp, out bool joins, out var main, out int way, out bool right)) { why = "No highway runs through here"; return 0; } if (!right) { why = "Only ramps on the right can have a merge lane"; return 0; }
        var run = MergeLane.Run(n, main, way, joins, want, (_, _) => true, out float got); if (got < 70) { why = "Too short here for a merge lane"; return 0; } float left = Math.Min(got, want); foreach (var (e, w) in run)
        {
            float x0 = e.T.Asphalt, x1 = e.T.Half + e.T.MergeW; int side = w == 0 ? 1 : -1; for (float s = 2; s < e.Length && s < left; s += 4)
            {
                float at = joins == (w == 0) ? s : e.Length - s, y = e.HeightAt(at); var p = e.C.Offset(at, x1 * side); var box = new Rect2(p, Vector2.Zero).Grow(1); foreach (var b in BuildingsIn(box)) if (Poly.Contains(b.Ground, p) && MathF.Abs(b.Y - y) < 9 && (b.Y > y - 2 || b.Y + TallOf(b) > y - 1.5f)) { if (b.Civic != null || b.Fixed) { why = "A building stands in the way"; return 0; } if (hit != null && !hit.Contains(b)) hit.Add(b); }
                if (s < 24 || left - s < 24) continue; foreach (var net in new[] { Net, Rail }) foreach (var f in net.EdgesIn(box)) if (!f.T.IsSubway && !run.Any(r => r.e == f) && f.T.Kind != RoadKind.Ramp) { float q = f.C.Closest(p, out float d); if (d < f.T.Asphalt && MathF.Abs(f.HeightAt(q) - y) < RoadPlanner.ClearHeight) { why = "Another road runs too close"; return 0; } }
            }
            left -= e.Length;
        }
        return Math.Min(got, want);
    }
    /// <summary>Gives a ramp a merge lane of this length, or takes it away (0). Null when it worked.</summary>
    public string SetMergeLane(RoadNode n, RoadEdge ramp, float len)
    {
        var hit = new List<Building>(); float room = len > 0 ? MergeRoom(n, ramp, len, out string why, hit) : 0; if (len > 0 && room <= 0) { MergeRoom(n, ramp, len, out why); return why; } float was = MergeLane.Length(n, ramp); double cost = MergeCost(Math.Max(0, room - was)) + (len <= 0 ? MergeCost(was) * 0.1 : 0) + hit.Sum(b => (double)BuyOut(b)); if (Purse < cost) return "Not enough money";
        var u = Begin("upgrade", new Rect2(n.P, Vector2.Zero).Grow(Math.Max(len, was) + 140)); Spend(u, cost); foreach (var b in hit) { u.Removed.Add(b); Unregister(b); } var made = new List<RoadEdge>(); MergeLane.Set(Net, n, ramp, len, made); Net.Commit(); Refit(n, ramp, made); if (made.Count > 0) AfterRoads(made, u); return null;
    }

    /// <summary>
    /// Bends a ramp anew so that it flows out of (or into) the outer lane of its highway, where that lane is now. Its other end stays where it is. Nothing happens, and the
    /// answer is false, where it does so already or where the new way would not fit. Pieces that were built are added to made.
    /// </summary>
    public bool Refit(RoadNode n, RoadEdge ramp, List<RoadEdge> made)
    {
        if (MergeLane.Tie(n, ramp) is not { } tie) return false; bool joins = ramp.B == n; if ((joins ? ramp.C.B : ramp.C.A).DistanceTo(tie.At) < 0.3f) return false;
        var chain = new List<RoadEdge> { ramp }; var o = ramp.Other(n); float len = ramp.Length; while (o.Edges.Count == 2 && !o.Outside && chain.Count < 40) { var x = o.Edges[0] == chain[^1] ? o.Edges[1] : o.Edges[0]; if (x.T != ramp.T || (joins ? x.B : x.A) != o || chain.Contains(x)) break; chain.Add(x); len += x.Length; o = x.Other(o); }
        // A long ramp keeps its far part, and one between two highways is done a half at a time.
        bool twice = MergeLane.At(o, chain[^1], out _, out _, out _, out _); var both = twice && len < 900 ? MergeLane.Tie(o, chain[^1]) : null; if (both is { } far && Whole(n, ramp, joins, tie, o, far, chain, made)) return true; float most = twice ? len * 0.5f : len > 280 ? 220 : len; RoadNode cut = null;
        if (most < len - 1) { float at = 0; for (int i = 0; i < chain.Count; i++) { var e = chain[i]; if (at + e.Length < most) { at += e.Length; continue; } float s = most - at; if (s > 12 && e.Length - s > 12) { cut = Net.Split(e, joins ? e.Length - s : s); e = cut.Edges.First(x => (joins ? x.A : x.B) == cut); chain.RemoveRange(i, chain.Count - i); chain.Add(e); o = cut; } else { chain.RemoveRange(i + 1, chain.Count - i - 1); o = joins ? e.A : e.B; } break; } }
        var last = chain[^1]; var q = joins ? last.C.A : last.C.B; var dq = joins ? last.C.Dir(0) : last.C.Dir(last.Length); var gone = chain.ToHashSet(); bool tied = o.Edges.Any(e => !gone.Contains(e)); float Up(RoadNode x) => Math.Max(0, x.Y - Math.Max(W.Water, Hf.Sample(x.P.X, x.P.Y)));
        var way = joins ? PathMaker.Slip(q, dq, null, tie.At, tie.Dir, tie) : PathMaker.Slip(tie.At, tie.Dir, tie, q, dq, null); RoadPlan plan = null; if (way != null)
        {
            Planner.Ignore = gone; plan = Planner.Plan(way, ramp.T, joins ? Up(o) : Up(n), joins ? Up(n) : Up(o), joins ? tied ? o.P : null : n.P, joins ? n.P : tied ? o.P : null); Planner.Ignore = null;
            if (!plan.Ok || plan.Demolished > 0 || plan.Cross.Any(c => !c.Over && c.S > 1 && c.S < plan.Length - 1) || plan.Cross.Count(c => !c.Over) != (tied ? 2 : 1)) plan = null;
        }
        if (plan == null) { if (cut != null) Net.TryMerge(cut); Net.Commit(); return false; }
        var ends = new[] { (n, n.Links, ramp.Id), (o, o.Links, last.Id) }; var opt = ramp.Opt; string name = ramp.Name; float wear = ramp.Wear; Net.Swap(chain); var news = Planner.Build(plan); foreach (var e in news) if (Net.Edges.ContainsKey(e.Id)) { e.Name = name; e.Wear = wear; if (e.Opt != opt) Net.SetOpt(e, opt); }
        foreach (var (x, links, was) in ends) if (links.Length > 0 && Net.Nodes.ContainsKey(x.Id) && x.Edges.FirstOrDefault(e => news.Contains(e)) is { } now) { x.Links = links; RoadNetwork.Rename(x, was, now.Id); Net.SetLinks(x, x.Links); }
        if (cut != null && Net.Nodes.ContainsKey(cut.Id)) Net.TryMerge(cut); Net.Commit(); made.AddRange(news); return true;
    }
    /// <summary>A ramp from one highway to another, drawn anew from end to end. The only way to put a loop right: half of one leads nowhere.</summary>
    bool Whole(RoadNode n, RoadEdge ramp, bool joins, PathMaker.Main tie, RoadNode o, PathMaker.Main far, List<RoadEdge> chain, List<RoadEdge> made)
    {
        var (from, to, a, b) = joins ? (far, tie, o, n) : (tie, far, n, o); var way = PathMaker.Slip(from.At, from.Dir, from, to.At, to.Dir, to); if (way == null) return false; float was = chain.Sum(e => e.Length), now = way.Sum(c => c.Length); if (now > was * 1.35f + 20 || now < was * 0.6f - 20) return false; /* not the ramp that was meant */
        float Up(RoadNode x) => Math.Max(0, x.Y - Math.Max(W.Water, Hf.Sample(x.P.X, x.P.Y))); Planner.Ignore = chain.ToHashSet(); var plan = Planner.Plan(way, ramp.T, Up(a), Up(b), a.P, b.P); Planner.Ignore = null; if (!plan.Ok || plan.Demolished > 0 || plan.Cross.Any(c => !c.Over && c.S > 1 && c.S < plan.Length - 1) || plan.Cross.Count(c => !c.Over) != 2) return false;
        var last = chain[^1]; var ends = new[] { (n, n.Links, ramp.Id), (o, o.Links, last.Id) }; var opt = ramp.Opt; string name = ramp.Name; float wear = ramp.Wear; Net.Swap(chain); var news = Planner.Build(plan); foreach (var e in news) if (Net.Edges.ContainsKey(e.Id)) { e.Name = name; e.Wear = wear; if (e.Opt != opt) Net.SetOpt(e, opt); }
        foreach (var (x, links, id) in ends) if (links.Length > 0 && Net.Nodes.ContainsKey(x.Id) && x.Edges.FirstOrDefault(e => news.Contains(e)) is { } e1) { x.Links = links; RoadNetwork.Rename(x, id, e1.Id); Net.SetLinks(x, x.Links); }
        Net.Commit(); made.AddRange(news); return true;
    }
    /// <summary>
    /// Where a ramp slips off a street, both lie side by side for some 60 metres and must be equally high there. Before 4.1 the street was made level around that spot and
    /// then rose steeply, while the ramp stayed low: the ground of the one covered the other. Returns how many places were put right.
    /// </summary>
    public int LevelRamps(List<RoadEdge> made)
    {
        int k = 0; foreach (var n in Net.Nodes.Values.ToArray())
        {
            if (n.Legs.Length < 3 || !n.Edges.Any(e => e.T.Kind == RoadKind.Ramp)) continue; var main = n.Legs.Where(l => l.E.T.Kind != RoadKind.Ramp).ToArray(); if (main.Length != 2 || main.Any(l => l.E.T.Fast || l.E.T.IsPath || l.E.T.IsRail) || main[0].Dir(0).Dot(main[1].Dir(0)) > -0.97f) continue; bool any = false;
            // The street: one even slope through the junction in place of the level spot.
            float wide = n.Edges.Max(e => e.T.Half) + 5; float To(in Leg l) => Math.Min(wide, l.E.Length * 0.35f) + Math.Min(26, l.E.Length * 0.3f) + 3; float a0 = To(main[0]), a1 = To(main[1]); if (main.Any(l => MathF.Abs(l.Y(To(l)) - n.Y) > 0.7f && MathF.Abs(l.Y(Math.Min(wide, l.E.Length * 0.35f) - 2) - n.Y) < 0.06f))
            {
                float up = ((main[0].Y(a0) - n.Y) / a0 - (main[1].Y(a1) - n.Y) / a1) * 0.5f; for (int q = 0; q < 2; q++)
                {
                    var l = main[q]; float to = q == 0 ? a0 : a1, y1 = l.Y(to), m0 = (q == 0 ? up : -up) * to, m1 = (l.Y(Math.Min(l.E.Length, to + 6)) - y1) / 6 * to; int c = l.E.Y.Length; var y = (float[])l.E.Y.Clone();
                    for (int i = 0; i < c; i++) { float s = l.E.Length * i / (c - 1); if (!l.AtStart) s = l.E.Length - s; if (s >= to) continue; float t = s / to, t2 = t * t, t3 = t2 * t; y[i] = (2 * t3 - 3 * t2 + 1) * n.Y + (t3 - 2 * t2 + t) * m0 + (3 * t2 - 2 * t3) * y1 + (t3 - t2) * m1; }
                    Net.Reheight(l.E, y); made.Add(l.E); any = true;
                }
            }
            foreach (var l in n.Legs)
            {
                if (l.E.T.Kind != RoadKind.Ramp) continue; var m = main[0].Dir(0).Dot(l.Dir(0)) > 0 ? main[0] : main[1]; float side = Math.Min(l.Cut + 5, l.E.Length * 0.5f), off = 0; float High(float s) { float q = m.E.C.Closest(l.At(s), out _); return m.E.HeightAt(q); }
                for (float s = 4; s <= side; s += 4) off = Math.Max(off, MathF.Abs(High(s) - l.Y(s))); if (off < 0.25f) continue; float d = High(side) - l.Y(side), fade = Math.Min(l.E.Length - side - 6, Math.Max(60, MathF.Abs(d) * 40)); if (fade < 25) continue;
                int c = l.E.Y.Length; var y = (float[])l.E.Y.Clone(); for (int i = 0; i < c; i++) { float s = l.E.Length * i / (c - 1); if (!l.AtStart) s = l.E.Length - s; y[i] = s <= side ? High(s) : y[i] + d * (1 - Mathf.SmoothStep(side, side + fade, s)); } Net.Reheight(l.E, y); made.Add(l.E); any = true;
            }
            if (any) k++;
        }
        return k;
    }
    /// <summary>Does that for all ramps that meet a highway here.</summary>
    public void RefitAt(RoadNode n, List<RoadEdge> made) { foreach (var e in n.Edges.ToArray()) if (e.T.Kind == RoadKind.Ramp && Net.Edges.ContainsKey(e.Id)) Refit(n, e, made); }
    /// <summary>Ramps in cities from before 3.4 set out from the middle of the highway, and came out of it at an angle.</summary>
    internal int RefitAll() { int k = 0; var made = new List<RoadEdge>(); foreach (var n in Net.Nodes.Values.ToArray()) { if (!Net.Nodes.ContainsKey(n.Id) || !n.Edges.Any(e => e.T.Kind == RoadKind.Ramp) || !n.Edges.Any(e => e.T.TakesMergeLane)) continue; int was = made.Count; RefitAt(n, made); if (made.Count > was) k++; } LevelRamps(made); MergeLane.Tidy(Net); foreach (var n in Net.Nodes.Values.ToArray()) if (n.Edges.Count == 2 && !n.Outside && n.Edges.All(e => e.T.TakesMergeLane) && n.Edges.Min(e => e.Length) < 60) Net.TryMerge(n); made.AddRange(_eased); _eased.Clear(); Net.Commit(); if (made.Count > 0) AfterRoads(made, null); return k; }
    readonly List<RoadEdge> _eased = new();
    /// <summary>For cities from before junctions looked after their slopes: roads that go up a wall beside a junction climb evenly instead, and what stands level with them comes along. Runs before the buildings are put in place.</summary>
    internal void EaseOld(List<Building> blds)
    {
        var was = new Dictionary<RoadEdge, float[]>(); _eased.AddRange(Net.EaseAll((e, y) => { if (!StillClears(e, y)) return false; was[e] = y; return true; })); if (was.Count == 0) return;
        foreach (var b in blds) { if (b.Edge == null || !was.TryGetValue(b.Edge, out var y)) continue; float f = b.EdgeS / b.Edge.Length * (y.Length - 1); int i = Math.Clamp((int)f, 0, y.Length - 2); float old = Mathf.Lerp(y[i], y[i + 1], f - i), now = b.Edge.HeightAt(b.EdgeS); if (MathF.Abs(b.Y - now) > MathF.Abs(b.Y - old) + 0.2f) b.Y += now - old; }
    }
    /// <summary>Whether a road whose heights changed still has the room it had over or under every road it crosses. Roads with tracks across them stay as they are: rails don't give way.</summary>
    bool StillClears(RoadEdge e, float[] was)
    {
        var box = e.C.Bounds(2); var hits = new List<(float sa, float sb)>(); foreach (var r in Rail.EdgesIn(box)) { if (r.T.IsSubway) continue; hits.Clear(); Curve2.Intersect(e.C, r.C, hits); if (hits.Count > 0) return false; }
        foreach (var x in Net.EdgesIn(box)) { if (x == e || x.A == e.A || x.A == e.B || x.B == e.A || x.B == e.B) continue; hits.Clear(); Curve2.Intersect(e.C, x.C, hits); foreach (var (sa, sb) in hits) { float f = sa / e.Length * (was.Length - 1); int i = Math.Clamp((int)f, 0, was.Length - 2); float old = Mathf.Lerp(was[i], was[i + 1], f - i), y = x.HeightAt(sb), before = MathF.Abs(old - y), now = MathF.Abs(e.HeightAt(sa) - y); if (now < before - 0.05f && now < RoadPlanner.ClearHeight) return false; } }
        return true;
    }
}