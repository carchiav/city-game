using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// Where one one-way highway parts into two, or two run together into one. What kind they are doesn't matter, only their lanes: the one on the left goes on from the lanes on the left, the one on the right from those
/// on the right, and nobody has to cross over. Where both together have more lanes than the road they come from, the lane in the middle leads into both. A branch with fewer lanes than the road begins on its own
/// lanes and not in the middle of the road, so that the lines run straight on into it.
/// </summary>
public static class Parting
{
    /// <summary>Trunk is the road with all the lanes, Left and Right are seen the way the traffic goes. Joins: the two run together.</summary>
    public readonly record struct Place(RoadEdge Trunk, RoadEdge Left, RoadEdge Right, bool Joins)
    {
        /// <summary>The one that leaves the other: the one with fewer lanes, or the one on the right.</summary>
        public RoadEdge Minor => Right.T.Fwd <= Left.T.Fwd ? Right : Left;
        public RoadEdge Main => Minor == Right ? Left : Right;
        /// <summary>Whether neither is as wide as the road: then it really parts, and none of the two simply goes on.</summary>
        public bool Even => Left.T.Fwd < Trunk.T.Fwd && Right.T.Fwd < Trunk.T.Fwd;
        /// <summary>Whether the city has to join the lanes here itself, because cars left to themselves only know one lane that leaves or joins on the outside.</summary>
        public bool Tells => Trunk.T.Fwd > 1 && (Minor.T.Fwd > 1 || Even && Right.T.Fwd > 1);
    }

    /// <summary>For tests: as up to 7.3, where only ramps begin beside the road and lanes are joined by hand or not at all.</summary>
    public static bool Old;
    /// <summary>For tests: say why a road was not bent onto its lanes.</summary>
    public static bool Tell;

    public static Place? At(RoadNode n)
    {
        if (n.Edges.Count != 3) return null; RoadEdge a = null, b = null, c = null; int into = 0; foreach (var e in n.Edges) { if (!e.T.Merges || e.A == e.B) return null; if (e.B == n) into++; }
        if (into is not (1 or 2)) return null; bool joins = into == 2; foreach (var e in n.Edges) if (e.B == n != joins) a = e; else if (b == null) b = e; else c = e;
        var go = joins ? a.C.Dir(0) : a.C.Dir(a.Length); foreach (var e in new[] { b, c }) if ((joins ? e.C.Dir(e.Length) : e.C.Dir(0)).Dot(go) < 0.6f) return null;
        float Aside(RoadEdge e) { float s = Math.Min(60, e.Length * 0.5f); return (e.C.At(joins ? e.Length - s : s) - n.P).Dot(Curve2.RightOf(go)); }
        return Aside(b) <= Aside(c) ? new(a, b, c, joins) : new(a, c, b, joins);
    }

    /// <summary>Two lanes or more that leave a highway which goes on: the same as a ramp, only wider. What joins that way is TwinLane.</summary>
    public static bool Leaves(RoadNode n, RoadEdge e) => !Old && !e.T.IsRamp && e.A == n && e.T.Merges && At(n) is { Joins: false } p && p.Minor == e && !p.Trunk.T.IsRamp && !p.Main.T.IsRamp;
    /// <summary>Whether this road begins (or ends) on some of the lanes of another one, on one side of it.</summary>
    public static bool Aside(RoadNode n, RoadEdge e) => Leaves(n, e) || !Old && e.T.Merges && At(n) is { Even: true } p && p.Trunk != e && !p.Trunk.T.IsRamp;

    /// <summary>Which lane leads into which, for all arms at once. Lanes count from the left, an open merge lane is one more on the right.</summary>
    public static List<LaneLink> Links(RoadNode n, Place p)
    {
        var res = new List<LaneLink>(); int Lanes(RoadEdge e) { bool comes = e.B == n; int i = Array.FindIndex(n.Legs, l => l.E == e && l.AtStart != comes); return i < 0 ? e.T.Fwd : LaneRules.Count(n, n.Legs[i], comes); }
        int all = Lanes(p.Trunk), l = Lanes(p.Left), r = Lanes(p.Right); bool minorRight = p.Minor == p.Right, share = !p.Joins && l + r > all + 1; /* an exit with several lanes off a highway that goes on: the lanes on that side lead both ways, one by one */ var used = new bool[all];
        void Add(RoadEdge side, int lane, int trunk) { used[trunk] = true; res.Add(p.Joins ? new(side.Id, (sbyte)lane, p.Trunk.Id, (sbyte)trunk) : new(p.Trunk.Id, (sbyte)trunk, side.Id, (sbyte)lane)); }
        for (int k = 0; k < l; k++) { int at = minorRight || share ? k : Math.Min(k, Math.Max(0, all - r)); if (at < all) Add(p.Left, k, at); else if (p.Joins) Add(p.Left, k, all - 1); }
        for (int k = 0; k < r; k++) { int at = all - r + k; if (minorRight && !share) at = Math.Max(at, Math.Min(l, all) - 1); if (at >= 0) Add(p.Right, k, Math.Min(at, all - 1)); else if (p.Joins) Add(p.Right, k, 0); }
        // More lanes than the two take on: those in the middle move over into the one that goes on, or half of them into each where both are equally wide.
        if (!p.Joins) { int rest = used.Count(u => !u), seen = 0; for (int k = 0; k < all; k++) if (!used[k]) if (l == r ? seen++ < (rest + 1) / 2 : minorRight) Add(p.Left, l - 1, k); else Add(p.Right, 0, k); }
        // More lanes behind than the two bring: the new ones open between them, and both sides may use them.
        else for (int k = l, gap = all - l - r, i = 0; i < gap; i++, k++) if (i < (gap + 1) / 2) Add(p.Left, l - 1, k); else Add(p.Right, 0, k);
        return res;
    }

    /// <summary>Where a highway goes on as wide as it came, but still begins on the lanes it had when it was narrower: back to the middle.</summary>
    public static PathMaker.Main? Back(RoadNode n, RoadEdge e, bool ramps = false)
    {
        if (!e.T.Merges || e.T.IsRamp && !ramps || e.A == e.B) return null; bool ends = e.B == n; if ((ends ? e.C.B : e.C.A).DistanceTo(n.P) < 0.3f) return null; var o = n.Edges.FirstOrDefault(x => x != e && (x.T == e.T || n.Edges.Count == 2 && x.T.Merges && !x.T.IsRamp) && x.B == n != ends); if (o == null || n.Edges.Count > 2 && (At(n) is not { } p || p.Trunk != o || p.Main != e)) return null;
        var go = ends ? o.C.Dir(0) : o.C.Dir(o.Length); return new(go, o.C.IsArc ? MathF.Sign(o.C.Sweep) / o.C.R : 0, 1, 1, n.P);
    }

    /// <summary>How far from the junction a half that simply goes on is back on its own way, after moving over by a lane or two. 0 where it turns away instead, like a ramp.</summary>
    public static float Soon(List<RoadEdge> chain, bool joins, PathMaker.Main tie)
    {
        float off = (joins ? chain[0].C.B : chain[0].C.A).DistanceTo(tie.At), most = Math.Clamp(70 + 9 * off, 90, 170), at = 0; if (off > 16) return 0; foreach (var e in chain) { if (at + e.Length >= most || e == chain[^1]) { float s = Math.Min(e.Length, most - at); return e.C.Dir(joins ? e.Length - s : s).Dot(tie.Dir) > 0.97f ? most : 0; } at += e.Length; } return 0;
    }

    /// <summary>
    /// Where a branch begins (or ends) at such a place: its outer edge lies on the outer edge of the road, so its lanes go on from theirs. Null where neither is narrower than the road; there MergeLane.Tie knows.
    /// </summary>
    public static PathMaker.Main? Tie(RoadNode n, RoadEdge e)
    {
        if (Old) return null; if (At(n) is not { Even: true } p) return Back(n, e); if (p.Trunk == e || p.Trunk.T.IsRamp) return null; var t = p.Trunk; var go = p.Joins ? t.C.Dir(0) : t.C.Dir(t.Length); int side = e == p.Right ? 1 : -1; float bend = t.C.IsArc ? MathF.Sign(t.C.Sweep) / t.C.R : 0;
        float edge = t.T.Asphalt + (side > 0 ? t.Extra(p.Joins ? 0 : t.Length, 1) : 0), off = edge - e.T.Asphalt; var o = side > 0 ? p.Left : p.Right; float inner = 2 * o.T.Asphalt - t.T.Asphalt; /* how far the other one reaches over to this side */
        return new(go, bend / (1 - bend * side * off), Math.Max(1, inner + e.T.Asphalt + 1.4f - off), side, n.P + Curve2.RightOf(go) * side * off);
    }
}

public sealed partial class City
{
    /// <summary>Where a highway parts into two narrower ones, or is made of two: bends both so that each begins on its own lanes. Pieces that were built are added to made.</summary>
    public bool Spread(RoadNode n, List<RoadEdge> made)
    {
        if (Parting.Old || !Net.Nodes.ContainsKey(n.Id)) return false; bool any = false; foreach (int id in Astray(n).Select(e => e.Id).ToArray()) if (Net.Edges.TryGetValue(id, out var e) && Net.Nodes.ContainsKey(n.Id)) any |= Refit(n, e, made); return any;
    }
    /// <summary>The other half, where this road (or the piece before or after it) parts from one or joins it: the two lie close beside each other there, and are meant to.</summary>
    static HashSet<RoadEdge> OtherHalf(RoadEdge e, float far = 320)
    {
        var res = new HashSet<RoadEdge>(); if (Parting.Old || !e.T.Merges) return res; foreach (var start in new[] { e.A, e.B })
        {
            var x = e; var n = start; float went = 0; while (n.Edges.Count == 2 && went < far) { x = n.Edges[0] == x ? n.Edges[1] : n.Edges[0]; went += x.Length; n = x.Other(n); } if (Parting.At(n) is not { } p || p.Trunk == x) continue;
            x = p.Left == x ? p.Right : p.Left; went = 0; while (res.Add(x) && (went += x.Length) < far) { n = x.Other(n); if (n.Edges.Count != 2) break; x = n.Edges[0] == x ? n.Edges[1] : n.Edges[0]; }
        }
        return res;
    }
    /// <summary>Whether a half can move over in one long bend as far as this: the bend stays near the way the road had, and lies in nobody else.</summary>
    bool Gentle(List<RoadEdge> chain, bool joins, PathMaker.Main tie, float far)
    {
        (Vector2 p, Vector2 d, float y) On(float at) { foreach (var e in chain) { if (at <= e.Length || e == chain[^1]) { float s = Math.Clamp(joins ? e.Length - at : at, 0, e.Length); return (e.C.At(s), e.C.Dir(s), e.HeightAt(s)); } at -= e.Length; } return default; }
        var (q, dq, _) = On(far); if (dq.Dot(tie.Dir) < 0.97f) return false; var way = joins ? PathMaker.Smooth(q, dq, tie.At, tie.Dir) : PathMaker.Smooth(tie.At, tie.Dir, q, dq); if (way == null || way.Exists(c => c.IsArc && (c.R < 350 || MathF.Abs(c.Sweep) > 0.6f))) return false;
        float off = On(0).p.DistanceTo(tie.At) + 2, len = way.Sum(c => c.Length), at = 0; var pts = new List<(Vector2, float)>(); foreach (var c in way) { for (float s = 0; s <= c.Length; s += 5) { var p = c.At(s); var was = On((joins ? len - at - s : at + s) * far / len); if (was.p.DistanceTo(p) > off) return false; pts.Add((p, was.y)); } at += c.Length; }
        var gone = chain.ToHashSet(); var half = OtherHalf(chain[0]); return LiesIn(pts, chain[0].T, gone, half) <= LiesIn(chain, gone, half) + 1;
    }
    /// <summary>How deep a road lies in another one at the same height, in metres; roads it meets and those in near don't count.</summary>
    float LiesIn(IEnumerable<(Vector2 p, float y)> way, RoadType t, HashSet<RoadEdge> gone, HashSet<RoadEdge> near)
    {
        var meets = gone.SelectMany(e => new[] { e.A, e.B }).ToHashSet(); float worst = 0; foreach (var (p, y) in way) foreach (var o in Net.EdgesIn(new Rect2(p, Vector2.Zero).Grow(t.Half + 1))) { if (gone.Contains(o) || near.Contains(o) || o.T.IsPath || meets.Contains(o.A) || meets.Contains(o.B)) continue; float q = o.C.Closest(p, out float d); if (MathF.Abs(o.HeightAt(q) - y) < 4) worst = Math.Max(worst, t.Half + o.T.Half - d); }
        return worst;
    }
    float LiesIn(List<RoadEdge> chain, HashSet<RoadEdge> gone, HashSet<RoadEdge> near) => LiesIn(chain.SelectMany(e => Enumerable.Range(0, (int)(e.Length / 5) + 1).Select(i => (e.C.At(i * 5), e.HeightAt(i * 5)))), chain[0].T, gone, near);
    float LiesIn(RoadPlan plan, HashSet<RoadEdge> gone, HashSet<RoadEdge> near)
    {
        var l = new List<(Vector2, float)>(); float at = 0; foreach (var c in plan.Pieces) { for (float s = 0; s <= c.Length; s += 5) l.Add((c.At(s), plan.Y[Math.Clamp((int)MathF.Round((at + s) / Math.Max(1, plan.Length) * (plan.Y.Length - 1)), 0, plan.Y.Length - 1)])); at += c.Length; } return LiesIn(l, plan.Type, gone, near);
    }
    /// <summary>After one branch is gone: where only one highway is left to go on, it no longer has to begin on some of the lanes, so it runs straight on again.</summary>
    void Rejoin(IEnumerable<RoadNode> at, UndoStep u)
    {
        var made = new List<RoadEdge>(); foreach (var n in at.ToArray()) if (n.Edges.Count == 2) { Spread(n, made); if (!Parting.Old) foreach (var e in n.Edges.ToArray()) if (e.T.IsRamp && Net.Edges.ContainsKey(e.Id) && Parting.Back(n, e, true) is { } mid) Refit(n, e, made, mid); } made.RemoveAll(e => !Net.Edges.ContainsKey(e.Id)); if (made.Count > 0) AfterRoads(made, u);
    }
    /// <summary>The highways at a junction that ought to begin somewhere else than they do.</summary>
    static IEnumerable<RoadEdge> Astray(RoadNode n) => Parting.Old ? Array.Empty<RoadEdge>() : n.Edges.Where(e => e.T.Merges && e.A != e.B && (Parting.Tie(n, e) ?? (Parting.Leaves(n, e) ? MergeLane.Tie(n, e) : null)) is { } t && (e.B == n ? e.C.B : e.C.A).DistanceTo(t.At) >= 0.3f);
    /// <summary>The same as a step of its own that can be undone. True when something changed.</summary>
    public bool SpreadAt(RoadNode n)
    {
        if (!Astray(n).Any()) return false;
        var u = Begin("upgrade", new Rect2(n.P, Vector2.Zero).Grow(420)); var made = new List<RoadEdge>(); Spread(n, made); made.RemoveAll(e => !Net.Edges.ContainsKey(e.Id)); if (made.Count > 0) AfterRoads(made, u); return made.Count > 0;
    }
}
