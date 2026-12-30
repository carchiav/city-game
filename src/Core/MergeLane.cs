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
    public static readonly float[] Sizes = { 0, Auto, 100, 200, 300, 400, Through }; /// <summary>All the way to the next ramp, or back to the last one, however far that is.</summary>
    public const float Through = 5000; /// <summary>How long a lane is when nobody says anything else.</summary>
    public const float Normal = 200; /// <summary>What the tool starts with: the normal length, longer or shorter where another ramp is near (see Want). Every other number in Sizes that the player picks is meant exactly.</summary>
    public const float Auto = 201; /// <summary>An exit this close behind an onramp gets one lane all the way, two exits this close share one, and a lane ends this far before the next onramp.</summary>
    public const float Between = 600, Exits = 400, Before = 150; /* with no room for that it stays until an exit takes it, if there is one this close */ const float Stays = 900;

    /// <summary>Whether this road meets a highway the way a ramp does: a single lane, or several that leave a highway which goes on (Parting) or join it (TwinLane).</summary>
    public static bool Slip(RoadNode n, RoadEdge r) => r.T.IsRamp || TwinLane.Is(n, r) || Parting.Leaves(n, r);
    /// <summary>Which highway a ramp joins (or leaves) at a junction: the piece on which its merge lane would lie, the direction of travel on it, and whether the ramp is on the right-hand side.</summary>
    public static bool At(RoadNode n, RoadEdge ramp, out bool joins, out RoadEdge main, out int way, out bool right)
    {
        joins = ramp.B == n; main = null; way = 0; right = false; if (!Slip(n, ramp) || ramp.A == ramp.B) return false; var go = joins ? ramp.C.Dir(ramp.Length) : ramp.C.Dir(0);
        if (Next(n, go, joins, ramp, 0.6f) is not { } m || Next(n, go, !joins, ramp, 0.6f) is not { } b) return false; (main, way) = m; float s = Math.Min(30, ramp.Length * 0.5f); var p = ramp.C.At(joins ? ramp.Length - s : s); right = b.e.C.Lateral(p, out _) * (b.way == 0 ? 1 : -1) > 0; return true;
    }
    /// <summary>
    /// Where a ramp begins (or ends) beside a highway: p in the middle of it, dir the way the traffic goes, bend how much the highway bends that way (right positive), side 1 for a
    /// ramp on the right. The outer edge of the ramp lies right on the outer edge of the highway, or on that of its merge lane, so that wall and line run on from one to the other.
    /// </summary>
    public static PathMaker.Main Tie(Vector2 p, Vector2 dir, float bend, RoadType main, float side, bool lane, RoadType link = null)
    {
        float ramp = (link ?? RoadType.Of(RoadKind.Ramp)).Asphalt, off = main.Asphalt + (lane && side > 0 ? main.MergeW : 0) - ramp; return new(dir, bend / (1 - bend * side * off), main.Asphalt + ramp + 1.4f - off, side, p + Curve2.RightOf(dir) * side * off);
    }
    /// <summary>Where this ramp ought to begin or end beside its highway, the way things are now.</summary>
    public static PathMaker.Main? Tie(RoadNode n, RoadEdge ramp) => Parting.Tie(n, ramp) ?? Tied(n, ramp); static PathMaker.Main? Tied(RoadNode n, RoadEdge ramp)
    {
        if (!At(n, ramp, out bool joins, out var m, out int w, out bool right)) return null; var go = Go(m, w, !joins); float bend = m.C.IsArc ? MathF.Sign(m.C.Sweep) * (w == 0 ? 1 : -1) / m.C.R : 0; return Tie(n.P, go, bend, m.T, right ? 1 : -1, right && m.Merge(w), ramp.T);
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
            foreach (var r in n.Edges) runs |= r != e && Slip(n, r) && At(n, r, out bool joins, out var m, out int mw, out bool right) && right && joins != end && m == e && mw == w; if (!runs) f |= 1 << (w * 2 + (end ? 1 : 0));
        }
        return (byte)f;
    }
    /// <summary>Whether the lane beside this piece leads right into an exit at its end.</summary>
    public static bool IntoExit(RoadEdge e, int way) { if (!e.Merge(way)) return false; var n = EndOf(e, way, true); foreach (var r in n.Edges) if (r != e && r.A == n && At(n, r, out bool joins, out var m, out int w, out bool right) && !joins && right && m == e && w == way) { int leg = Array.FindIndex(n.Legs, l => l.E == e && l.Way == way), to = Array.FindIndex(n.Legs, l => l.E == r && l.AtStart); return !n.Linked(leg) || (LaneRules.LanesTo(n, leg, to) >> (e.T.Lanes(way) + 1) & 1) != 0; /* unless the player sent that lane somewhere else */ } return false; }
    /// <summary>Whether a ramp that arrives here has a lane of its own to drive into.</summary>
    public static bool Free(RoadNode n, RoadEdge ramp) => ramp.B == n && (At(n, ramp, out _, out var m, out int w, out bool right) && right && m.Merge(w) && !(Next(n, Go(m, w, false), false, m, 0.97f) is { } x && x.e.Merge(x.way)) || Own(n, ramp));
    /// <summary>Whether the highway has more lanes on the side of the junction that this ramp leads to or comes from: then an outer lane is the ramp's own, and it needs no merge lane.</summary>
    public static bool Own(RoadNode n, RoadEdge ramp) => Fork(n, ramp) != 0 || At(n, ramp, out bool joins, out var m, out int w, out bool right) && right && m.T.OneWay && Next(n, Go(m, w, !joins), !joins, m, 0.9f) is { } x && m.T.Lanes(w) > x.e.T.Lanes(x.way);

    /// <summary>Where a one-way highway parts into two ramps, or two ramps run together into one: each has a lane of its own there. -1 for the ramp on the left, 1 for the one on the right, 0 where this is no such place.</summary>
    public static int Fork(RoadNode n, RoadEdge ramp)
    {
        if (n.Edges.Count != 3 || !ramp.T.IsRamp || ramp.A == ramp.B) return 0; RoadEdge main = null, other = null; foreach (var e in n.Edges) if (!e.T.IsRamp) main = e; else if (e != ramp) other = e;
        bool joins = ramp.B == n; if (main == null || other == null || !main.T.TakesMergeLane || !main.T.OneWay || main.T.Fwd < 2 || other.B == n != joins || main.A == n != joins || other.A == other.B) return 0;
        var go = joins ? main.C.Dir(0) : main.C.Dir(main.Length); foreach (var r in new[] { ramp, other }) if ((joins ? r.C.Dir(r.Length) : r.C.Dir(0)).Dot(go) < 0.8f) return 0;
        float Aside(RoadEdge r) { float s = Math.Min(30, r.Length * 0.5f); return (r.C.At(joins ? r.Length - s : s) - n.P).Dot(Curve2.RightOf(go)); } return Aside(ramp) < Aside(other) ? -1 : 1;
    }
    /// <summary>How far beside the middle of such a highway the ramp on its right begins, the one on its left as far on the other side.</summary>
    public static float ForkAt(RoadType main) => main.LaneW * (main.Fwd - 1) * 0.5f;

    /// <summary>The pieces of highway from a ramp onwards (or back from it), as far as nothing else meets them.</summary>
    public static List<(RoadEdge e, int way)> Run(RoadNode n, RoadEdge main, int way, bool joins, float len, Func<RoadEdge, int, bool> ok, out float got)
    {
        var l = new List<(RoadEdge, int)>(); got = 0; var e = main; while (e != null && ok(e, way) && !l.Any(x => x.Item1 == e))
        {
            l.Add((e, way)); got += e.Length; if (got >= len || On(e, way, joins) is not { } x) break; (e, way) = x;
        }
        return l;
    }
    /// <summary>The next piece of the same highway (or the one before it), if nothing meets this direction in between. Ramps of the other direction have nothing to do with it.</summary>
    static (RoadEdge e, int way)? On(RoadEdge e, int way, bool on)
    {
        var m = EndOf(e, way, on); if (m.Outside || m.Edges.Count < 2 || Next(m, Go(e, way, on), on, e, 0.999f) is not { } x || x.e.T != e.T) return null;
        if (m.Edges.Count > 2) foreach (var r in m.Edges) if (r != e && r != x.e && (e.T.OneWay || !At(m, r, out _, out var o, out int w, out bool right) || !right || o == e && w == way || o == x.e && w == x.way)) return null; return x;
    }
    /// <summary>Whether this piece of merge lane belongs to a ramp: one that joins somewhere behind it, or one that leaves further on, with the lane running all the way.</summary>
    public static bool Used(RoadEdge e0, int w0)
    {
        foreach (bool end in new[] { false, true })
        {
            var (e, w) = (e0, w0); for (int i = 0; i < 40; i++)
            {
                var n = EndOf(e, w, end); foreach (var r in n.Edges) if (r != e && Slip(n, r) && At(n, r, out bool joins, out var m, out int mw, out bool right) && right && joins != end && m == e && mw == w) return true;
                if (n.Outside || Next(n, Go(e, w, end), end, e, 0.97f) is not { } x || x.e.T != e.T || !x.e.Merge(x.way) || x.e == e0) break; (e, w) = x;
            }
        }
        return false;
    }
    /// <summary>Takes away merge lanes that no ramp leads into or out of any more, and joins the pieces of highway they kept apart. Inside a box, where a ramp has just gone, a lane that was long because of that ramp goes back to the length its own ramp asks for.</summary>
    public static void Tidy(RoadNetwork net, Rect2? box = null)
    {
        var odd = (box is { } b ? net.EdgesIn(b) : net.Edges.Values.AsEnumerable()).Where(e => e.T.TakesMergeLane).SelectMany(e => new[] { 0, 1 }.Where(w => e.Merge(w) && !Used(e, w)).Select(w => (e, w))).ToList(); var joints = new HashSet<RoadNode>();
        foreach (var (e, w) in odd) { net.SetOpt(e, e.Opt & ~Bit(w)); joints.Add(e.A); joints.Add(e.B); } foreach (var n in joints) if (net.Nodes.ContainsKey(n.Id)) net.TryMerge(n);
        if (box is { } b1) foreach (var (e, w) in net.EdgesIn(b1).Where(e => e.T.TakesMergeLane).SelectMany(e => new[] { 0, 1 }.Where(w => e.Merge(w)).Select(w => (e, w))).ToList())
        {
            if (!net.Edges.ContainsKey(e.Id) || !e.Merge(w)) continue; var g = GapOf(e, w); if (!g.Noted) continue; var (a, z) = Want(g, Wish); var (a0, z0) = Now(g); if (a0 >= g.Len - 0.5f && a >= g.Len - 0.5f) continue; if (a >= g.Len - 0.5f) (a, z) = (a0, z0); Lay(net, g, Math.Min(a, a0), Math.Min(z, z0), null);
        }
    }
    /// <summary>How long the lane at a ramp is now.</summary>
    public static float Length(RoadNode n, RoadEdge ramp) { if (!At(n, ramp, out bool joins, out var m, out int w, out _) || !m.Merge(w)) return 0; Run(n, m, w, joins, 1e9f, (e, k) => e.Merge(k), out float got); return got; }

    static RoadOpt Bit(int way) => way == 0 ? RoadOpt.TurnB : RoadOpt.TurnA;

    // ------------------------------------------------------------ how long the lanes get when several ramps are near

    static readonly float[] Lengths = { 0, 100, 200, 300, 400, Through };
    /// <summary>Set on a ramp that remembers what lane it asked for. It lies in switches that nothing else uses on ramps: three bits of length for each end, and TurnA or TurnB where the player picked exactly that length by hand. So it is saved, copied and undone with the ramp.</summary>
    public const RoadOpt Notes = (RoadOpt)0xFC00 | RoadOpt.TurnA | RoadOpt.TurnB; static int Code(RoadNode n, RoadEdge ramp) => !ramp.T.IsRamp ? 0 /* a wider road keeps its own merge lanes in those switches: it asks for what it has */ : (int)ramp.Opt >> (ramp.B == n ? 13 : 10) & 7;
    public static bool Asked(RoadNode n, RoadEdge ramp) => Code(n, ramp) > 0;
    /// <summary>The lane this ramp asks for here, and whether the player wants just that. A ramp from before 4.2 asks for what it has.</summary>
    public static (float len, bool hand) Wish(RoadNode n, RoadEdge ramp) => Code(n, ramp) is > 0 and var k ? (Lengths[Math.Min(k, Lengths.Length) - 1], ramp.Has(ramp.B == n ? RoadOpt.TurnB : RoadOpt.TurnA)) : (Math.Min(Length(n, ramp), 400), false);
    /// <summary>Remembers it, on every piece of the ramp, or they could not be joined into one any more.</summary>
    public static void Note(RoadNode n, RoadEdge ramp, float len, bool hand)
    {
        if (!ramp.T.IsRamp) return; bool end = ramp.B == n; int k = len >= Through ? Lengths.Length : Math.Clamp((int)MathF.Round(len / 100), 0, 4) + 1, at = end ? 13 : 10; foreach (var e in Pieces(ramp)) e.Opt = (RoadOpt)((int)e.Opt & ~(7 << at) | k << at); var by = end ? RoadOpt.TurnB : RoadOpt.TurnA; ramp.Opt = hand ? ramp.Opt | by : ramp.Opt & ~by;
    }
    /// <summary>All pieces of a ramp, which is built from a few curves.</summary>
    static List<RoadEdge> Pieces(RoadEdge e) { var l = new List<RoadEdge> { e }; foreach (var from in new[] { e.A, e.B }) { var n = from; var at = e; while (n.Edges.Count == 2 && !n.Outside && l.Count < 60) { var x = n.Edges[0] == at ? n.Edges[1] : n.Edges[0]; if (x.T != e.T || l.Contains(x)) break; l.Add(x); at = x; n = x.Other(n); } } return l; }

    /// <summary>The highway between two places where something meets it, for one direction: its pieces in the order they are driven, and the ramps on the right at either end that have to do with it.</summary>
    public sealed class Gap
    {
        public List<(RoadEdge e, int way)> L; public float Len; public RoadNode P, Q; /// <summary>The onramp and the exit at its start, the onramp and the exit at its end.</summary>
        public RoadEdge On, Past, Join, Exit;
        public bool Noted => On != null && Code(P, On) > 0 || Past != null && Code(P, Past) > 0 || Exit != null && Code(Q, Exit) > 0 || Join != null && Code(Q, Join) > 0;
    }
    public static Gap GapOf(RoadEdge e, int way)
    {
        var (s, w) = (e, way); for (int i = 0; i < 300 && On(s, w, false) is { } x && x.e != e; i++) (s, w) = x;
        var g = new Gap { P = EndOf(s, w, false) }; g.L = Run(g.P, s, w, true, 1e9f, (_, _) => true, out g.Len); var (z, zw) = g.L[^1]; g.Q = EndOf(z, zw, true);
        foreach (var r in g.P.Edges) if (r.T.IsRamp | Parting.Leaves(g.P, r) && At(g.P, r, out bool joins, out var m, out int mw, out bool right) && right) { if (joins) { if (m == s && mw == w) g.On = r; } else if (Next(g.P, Go(m, mw, true), true, m, 0.97f) is { } x && x == (s, w)) g.Past = r; }
        foreach (var r in g.Q.Edges) if (r.T.IsRamp | Parting.Leaves(g.Q, r) && At(g.Q, r, out bool joins, out var m, out int mw, out bool right) && right) { if (!joins) { if (m == z && mw == zw) g.Exit = r; } else if (Next(g.Q, Go(m, mw, false), false, m, 0.97f) is { } x && x == (z, zw)) g.Join = r; }
        if (g.On != null && Own(g.P, g.On)) g.On = null; if (g.Exit != null && Own(g.Q, g.Exit)) g.Exit = null; return g;
    }
    /// <summary>The one before it (or behind it) on the same highway.</summary>
    public static Gap Beside(Gap g, bool on) { var (e, w) = on ? g.L[^1] : g.L[0]; var n = on ? g.Q : g.P; return n.Outside || Next(n, Go(e, w, on), on, e, 0.97f) is not { } x || g.L.Any(y => y.e == x.e) ? null : GapOf(x.e, x.way); }
    /// <summary>How much of it has a lane now: from its start, and up to its end. Both are the whole length when the lane runs all the way.</summary>
    public static (float a, float z) Now(Gap g) { float a = 0, z = 0; foreach (var (e, w) in g.L) { if (!e.Merge(w)) break; a += e.Length; } for (int i = g.L.Count - 1; i >= 0 && g.L[i].e.Merge(g.L[i].way); i--) z += g.L[i].e.Length; return (a, z); }

    /// <summary>
    /// How much of a gap should have a lane. Every ramp gets the length it asks for, but an onramp and an exit close behind it share one lane all the way, and so do two exits. Before
    /// another onramp the lane ends in time; where there is no room for that, it stays, until an exit takes it. A length that the player picked by hand is left alone.
    /// </summary>
    public static (float a, float z) Want(Gap g, Func<RoadNode, RoadEdge, (float len, bool hand)> wish)
    {
        var on = g.On != null ? wish(g.P, g.On) : default; var off = g.Exit != null ? wish(g.Q, g.Exit) : default; float len = g.Len, a = Math.Min(on.len, len), z = Math.Min(off.len, len); bool free = !on.hand && !off.hand;
        bool Tight(Gap x) => x is { On: not null, Join: not null } && x.Len < Before + 100 && wish(x.P, x.On) is { len: > 0, hand: false } && wish(x.Q, x.Join).len > 0;
        if (a > 0 && z > 0) { if (free && len <= Between || a + z > len - (free ? 100 : 60) || free && len <= Stays && Tight(Beside(g, false))) return (len, len); return (a, z); }
        if (z > 0 && !off.hand && g.Past != null && len <= Exits && wish(g.P, g.Past).len > 0) return (len, len);
        if (a > 0 && !on.hand && g.Join != null) { if (Tight(g)) return (len, len); if (len >= Before + 100) a = Math.Min(a, len - Before); }
        return Math.Max(a, z) > Math.Max(0, len - 60) ? (len, len) : (a, z);
    }
    /// <summary>Whether the lanes of a gap are like that already, as far as anybody can see.</summary>
    public static bool Same(Gap g, float a, float z) { var (a0, z0) = Now(g); float off = g.Join != null ? 6 : 61; return a >= g.Len - 0.5f ? a0 >= g.Len - 0.5f : a0 < g.Len - 0.5f && a0 >= a - 1 && a0 <= a + (a > 0 ? off : 1) && z0 >= z - 1 && z0 <= z + (z > 0 ? 61 : 1) && g.L.Where(x => x.e.Merge(x.way)).Sum(x => x.e.Length) < a0 + z0 + 1; }
    /// <summary>Makes them so. Leaves the pieces that carry a lane now in made. The edit still has to be ended with Commit.</summary>
    public static void Lay(RoadNetwork net, Gap g, float a, float z, List<RoadEdge> made)
    {
        if (Same(g, a, z)) return; var (e0, w0) = g.L[0]; var (e1, w1) = g.L[^1]; var go = Go(e0, w0, false); var to = Go(e1, w1, true); var joints = new HashSet<RoadNode>(); foreach (var (e, w) in g.L) { if (e.Merge(w)) net.SetOpt(e, e.Opt & ~Bit(w)); joints.Add(e.A); joints.Add(e.B); } joints.Remove(g.P); joints.Remove(g.Q);
        void Join() { foreach (var j in joints) if (net.Nodes.ContainsKey(j.Id) && j.Edges.Count == 2) net.TryMerge(j); } Join(); bool all = a >= g.Len - 0.5f; if (all) z = 0; foreach (bool first in new[] { true, false })
        {
            float len = first ? all ? 1e9f : a : z; if (len <= 0 || Next(first ? g.P : g.Q, first ? go : to, first, null, 0.97f) is not { } x) continue; var run = Run(first ? g.P : g.Q, x.e, x.way, first, len, (_, _) => true, out float got); for (int i = 0; i < run.Count; i++)
            {
                var (e, w) = run[i]; if (i == run.Count - 1 && got - len > (On(e, w, first) is { } far && !far.e.C.IsArc && !e.C.IsArc && EndOf(e, w, first).Edges.Count == 2 ? 5 : 60) /* a short rest joins the next piece, if it can */) { float use = e.Length - (got - len); bool front = first == (w == 0); if (use < 20 && i > 0) break; var at = net.Split(e, front ? use : e.Length - use); joints.Add(at); e = at.Edges.First(q => front ? q.B == at : q.A == at); }
                net.SetOpt(e, e.Opt | Bit(w)); made?.Add(e);
            }
        }
        Join(); if (made != null) { made.RemoveAll(e => !net.Edges.ContainsKey(e.Id)); foreach (var (e, w) in GapOf(Next(g.P, go, true, null, 0.97f)!.Value.e, Next(g.P, go, true, null, 0.97f)!.Value.way).L) if (e.Merge(w) && !made.Contains(e)) made.Add(e); }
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
        why = null; if (!MergeLane.At(n, ramp, out bool joins, out var main, out int way, out bool right)) { why = "No highway runs through here"; return 0; } if (!right) { why = "Only ramps on the right can have a merge lane"; return 0; } if (TwinLane.Is(n, ramp)) return TwinRoom(n, ramp, out why); if (MergeLane.Own(n, ramp)) { why = "This ramp has a lane of the highway to itself"; return 0; }
        if (want == MergeLane.Auto) { if (MergePlan(n, ramp, MergeLane.Normal, false, hit ?? new(), out why, out float gets) == null) return 0; return gets; }
        var run = MergeLane.Run(n, main, way, joins, want, (_, _) => true, out float got); if (got < 70) { why = "Too short here for a merge lane"; return 0; } want = Math.Min(got, want); why = Blocked(run, joins, want, hit); return why == null ? want : 0;
    }
    /// <summary>What is in the way of a lane on the outside of these pieces, seen from the ramp, or null. Houses that would have to go are added to hit.</summary>
    string Blocked(IEnumerable<(RoadEdge e, int way)> run, bool joins, float left, List<Building> hit)
    {
        foreach (var (e, w) in run)
        {
            if (left <= 0) break;
            float x0 = e.T.Asphalt, x1 = e.T.Half + e.T.MergeW; int side = w == 0 ? 1 : -1; for (float s = 2; s < e.Length && s < left; s += 4)
            {
                float at = joins == (w == 0) ? s : e.Length - s, y = e.HeightAt(at); var p = e.C.Offset(at, x1 * side); var box = new Rect2(p, Vector2.Zero).Grow(1); foreach (var b in BuildingsIn(box)) if (Poly.Contains(b.Ground, p) && MathF.Abs(b.Y - y) < 9 && (b.Y > y - 2 || b.Y + TallOf(b) > y - 1.5f)) { if (b.Civic != null || b.Fixed) return "A building stands in the way"; if (hit != null && !hit.Contains(b)) hit.Add(b); }
                if (s < 24 || left - s < 24) continue; foreach (var net in new[] { Net, Rail }) foreach (var f in net.EdgesIn(box)) if (!f.T.IsSubway && !run.Any(r => r.e == f) && !f.T.IsRamp) { float q = f.C.Closest(p, out float d); if (d < f.T.Asphalt && MathF.Abs(f.HeightAt(q) - y) < RoadPlanner.ClearHeight) return "Another road runs too close"; }
            }
            left -= e.Length;
        }
        return null;
    }
    /// <summary>
    /// The lanes that change when this ramp asks for one of this length: its own, and those of the ramps before and behind it (MergeLane.Want). Null when it can't have one. Where something
    /// is in the way of a lane that would run on to the next ramp, it gets its plain length, and where something is in the way at the neighbors they stay as they are.
    /// </summary>
    List<(MergeLane.Gap g, float a, float z)> MergePlan(RoadNode n, RoadEdge ramp, float len, bool hand, List<Building> hit, out string why, out float gets, bool alone = false)
    {
        why = null; gets = 0; if (!MergeLane.At(n, ramp, out bool joins, out var main, out int way, out bool right)) { why = "No highway runs through here"; return null; } if (!right) { why = "Only ramps on the right can have a merge lane"; return null; } if (MergeLane.Own(n, ramp)) { why = "This ramp has a lane of the highway to itself"; return null; }
        var own = MergeLane.GapOf(main, way); if (len > 0 && own.Len < 70) { why = "Too short here for a merge lane"; return null; } (float len, bool hand) Wish(RoadNode m, RoadEdge r) => r == ramp && m == n ? (len, hand) : MergeLane.Wish(m, r); bool Whole(MergeLane.Gap g, float a) => a >= g.Len - 0.5f;
        bool Clear(MergeLane.Gap g, float a, float z) { var some = new List<Building>(); return (a <= 0 || Blocked(g.L, true, a, some) == null) && (z <= 0 || Whole(g, a) || Blocked(Enumerable.Reverse(g.L), false, z, some) == null) && some.Count == 0; }
        var (a, z) = MergeLane.Want(own, Wish); if (alone || Whole(own, a) && len < own.Len && !Clear(own, a, z)) { a = own.On != null ? Math.Min(Wish(own.P, own.On).len, own.Len) : 0; z = own.Exit != null ? Math.Min(Wish(own.Q, own.Exit).len, own.Len) : 0; if (a + z > own.Len - 60) (a, z) = joins ? (a, 0f) : (0f, z); if (Math.Max(a, z) > own.Len - 60) a = z = own.Len; }
        gets = joins ? a : z; if (len > 0 && gets > 0) { why = Blocked(joins ? own.L : Enumerable.Reverse(own.L), joins, gets, hit); if (why != null) return null; } var l = new List<(MergeLane.Gap, float, float)>(); if (!MergeLane.Same(own, a, z)) l.Add((own, a, z)); if (alone) return l;
        var near = new List<MergeLane.Gap>(); if (!joins && MergeLane.Beside(own, true) is { } after) near.Add(after); var g0 = own; for (int i = joins ? 0 : 1; i < 4 && (i == 0 || g0.On != null) && MergeLane.Beside(g0, false) is { } before; i++) { near.Add(before); g0 = before; }
        foreach (var g in near) { (a, z) = MergeLane.Want(g, Wish); if (!MergeLane.Same(g, a, z) && !l.Any(x => x.Item1.P == g.P && x.Item1.L[0] == g.L[0]) && Clear(g, a, z)) l.Add((g, a, z)); } return l;
    }
    /// <summary>
    /// Gives a ramp a merge lane of this length, or takes it away (0). Null when it worked. The rules for ramps that are near each other have their say, unless the player picked just this length by hand.
    /// </summary>
    public string SetMergeLane(RoadNode n, RoadEdge ramp, float len, bool hand = false)
    {
        if (TwinLane.Is(n, ramp)) return SetTwin(n, ramp, len > 0); if (!MergeLane.Slip(n, ramp)) return "No highway runs through here"; if (len == MergeLane.Auto) (len, hand) = (MergeLane.Normal, false); if (MergeLane.Own(n, ramp)) { var bent = new List<RoadEdge>(); if (len > 0 && Refit(n, ramp, bent)) AfterRoads(bent, null); return null; }
        var hit = new List<Building>(); var todo = MergePlan(n, ramp, len, hand, hit, out string why, out _); if (todo == null) return why; float was = MergeLane.Length(n, ramp); double Price() => MergeCost(todo.Sum(t => Math.Max(0, (t.a >= t.g.Len - 0.5f ? t.g.Len : t.a + t.z) - t.g.L.Where(x => x.e.Merge(x.way)).Sum(x => x.e.Length)))) + (len <= 0 ? MergeCost(was) * 0.1 : 0) + hit.Sum(b => (double)BuyOut(b));
        double cost = Price(); if (Purse < cost && !hand) { hit.Clear(); todo = MergePlan(n, ramp, len, hand, hit, out why, out _, true); if (todo == null) return why; cost = Price(); } if (Purse < cost) return "Not enough money";
        var area = new Rect2(n.P, Vector2.Zero).Grow(Math.Min(Math.Max(len, was), 900) + 140); foreach (var (g, a, z) in todo) if (Math.Max(a, z) > 900) foreach (var (e, _) in g.L) area = area.Merge(e.C.Bounds(140)); foreach (var (g, a, z) in todo) { if (a > 0 || g.On != null) area = area.Merge(new Rect2(g.P.P, Vector2.Zero).Grow(Math.Min(a, 900) + 140)); if (z > 0 || g.Exit != null) area = area.Merge(new Rect2(g.Q.P, Vector2.Zero).Grow(Math.Min(z, 900) + 140)); }
        var u = Begin("upgrade", area); Spend(u, cost); foreach (var b in hit) { u.Removed.Add(b); Unregister(b); } var made = new List<RoadEdge>(); LayLanes(todo, ramp, made); MergeLane.Note(n, ramp, len, hand); Net.Commit(); Refit(n, ramp, made); if (made.Count > 0) AfterRoads(made, u); return null;
    }
    /// <summary>
    /// The stretch of highway between two ramps on this side, for a lane all the way: the ramp that would ask for it, how long it is, whether the lane is there, and whether it was asked for (then it can be
    /// taken away again). why says what is missing.
    /// </summary>
    public (RoadNode n, RoadEdge ramp, float len, bool whole, bool asked) LaneBetween(RoadEdge e, int way, out string why)
    {
        why = null; if (e == null || !e.T.TakesMergeLane) { why = "Only highways have merge lanes"; return default; } var g = MergeLane.GapOf(e, way); bool Asks(RoadNode n, RoadEdge r) => r != null && MergeLane.Asked(n, r) && MergeLane.Wish(n, r).len >= MergeLane.Through; bool on = Asks(g.P, g.On), off = Asks(g.Q, g.Exit), whole = MergeLane.Now(g).a >= g.Len - 0.5f;
        var (n, ramp) = off || !on && g.Exit != null ? (g.Q, g.Exit) : (g.P, g.On); if (ramp == null) { why = g.Past != null || g.Join != null ? "A lane here would lead nowhere: it needs an onramp at its start or an exit at its end" : "No ramp on this side of the highway"; return default; }
        if (g.Len < 70) why = "Too short here for a merge lane"; return (n, ramp, g.Len, whole, on || off);
    }
    /// <summary>Gives this stretch a lane all the way, or the normal lengths again. The ramps at both ends remember it, so it stays whole when another ramp is built in the middle. Null when it worked.</summary>
    public string SetReach(RoadEdge e, int way, bool on)
    {
        LaneBetween(e, way, out string why); if (why != null) return why; var g = MergeLane.GapOf(e, way); var ends = new List<(RoadNode n, bool joins)>(); if (g.Exit != null) ends.Add((g.Q, false)); if (g.On != null) ends.Add((g.P, true)); bool own = _group == null; if (own) BeginGroup("upgrade"); int done = 0;
        foreach (var (n, joins) in ends) foreach (var r in RampsAt(n).Where(r => r.B == n == joins).ToArray()) { var no = SetMergeLane(n, r, on ? MergeLane.Through : MergeLane.Auto, on); if (no == null) done++; else why = no; } if (own) EndGroup(); return done > 0 ? null : why;
    }
    /// <summary>Paints them, and bends the ramps anew whose lane came or went with it.</summary>
    void LayLanes(List<(MergeLane.Gap g, float a, float z)> todo, RoadEdge but, List<RoadEdge> made)
    {
        var ends = new List<(RoadNode n, RoadEdge r, bool had)>(); foreach (var (g, _, _) in todo) foreach (var (m, r) in new[] { (g.P, g.On), (g.P, g.Past), (g.Q, g.Exit), (g.Q, g.Join) }) if (r != null && r != but && !ends.Any(x => x.n == m && x.r == r)) ends.Add((m, r, MergeLane.Length(m, r) > 0));
        foreach (var (m, r, _) in ends) { var (len, hand) = MergeLane.Wish(m, r); MergeLane.Note(m, r, len, hand); } /* what they had before counts as what they asked for */ foreach (var (g, a, z) in todo) MergeLane.Lay(Net, g, a, z, made); Net.Commit();
        foreach (var (m, r, had) in ends) if (Net.Edges.ContainsKey(r.Id) && Net.Nodes.ContainsKey(m.Id) && MergeLane.Length(m, r) > 0 != had) Refit(m, r, made); made.RemoveAll(e => !Net.Edges.ContainsKey(e.Id));
    }
    /// <summary>Where a ramp has just gone, a lane that had to be short because of it gets its full length back. It was paid for when it was built.</summary>
    void Regrow(Rect2 box, UndoStep u)
    {
        foreach (var r in Net.EdgesIn(box).Where(e => e.T.IsRamp).ToList()) foreach (var n in new[] { r.A, r.B })
        {
            if (!Net.Edges.ContainsKey(r.Id) || !MergeLane.Asked(n, r) || !RampsAt(n).Contains(r) || MergeLane.Wish(n, r) is not { len: > 0 } w) continue; var hit = new List<Building>(); if (MergePlan(n, r, w.len, w.hand, hit, out _, out _) is not { Count: > 0 } todo || hit.Count > 0) continue; var made = new List<RoadEdge>(); LayLanes(todo, null, made); if (made.Count > 0) AfterRoads(made, u);
        }
    }
    /// <summary>Gives every ramp in the city the lane it asks for, by the rules for ramps near each other. For cities from before 4.2, when somebody wants that; nobody pays. Returns how many lanes changed.</summary>
    public int RuleLanes()
    {
        bool free = Free, no = NoUndo; Free = NoUndo = true; int k = 0; foreach (var r in Net.Edges.Values.Where(e => e.T.IsRamp).ToList()) foreach (var n in new[] { r.A, r.B }) { if (!Net.Edges.ContainsKey(r.Id) || !RampsAt(n).Contains(r) || MergeLane.Wish(n, r) is not { len: > 0 } w) continue; float was = MergeLane.Length(n, r); if (SetMergeLane(n, r, w.len, w.hand) == null && MathF.Abs(MergeLane.Length(n, r) - was) > 5) k++; } (Free, NoUndo) = (free, no); return k;
    }

    /// <summary>
    /// Bends a ramp anew so that it flows out of (or into) the outer lane of its highway, where that lane is now. Its other end stays where it is. Nothing happens, and the
    /// answer is false, where it does so already or where the new way would not fit. Pieces that were built are added to made.
    /// </summary>
    public bool Refit(RoadNode n, RoadEdge ramp, List<RoadEdge> made, PathMaker.Main? given = null)
    {
        string why0 = ""; if ((given ?? MergeLane.Tie(n, ramp)) is not { } tie) return false; bool joins = ramp.B == n; if ((joins ? ramp.C.B : ramp.C.A).DistanceTo(tie.At) < 0.3f) return false;
        var chain = new List<RoadEdge> { ramp }; var o = ramp.Other(n); float len = ramp.Length; while (o.Edges.Count == 2 && !o.Outside && chain.Count < 40) { var x = o.Edges[0] == chain[^1] ? o.Edges[1] : o.Edges[0]; if (x.T != ramp.T || (joins ? x.B : x.A) != o || chain.Contains(x)) break; chain.Add(x); len += x.Length; o = x.Other(o); }
        // A long ramp keeps its far part, and one between two highways is done a half at a time.
        bool twice = MergeLane.At(o, chain[^1], out _, out _, out _, out _) || !ramp.T.IsRamp && Parting.Tie(o, chain[^1]) != null; float soon = ramp.T.IsRamp ? 0 : Parting.Soon(chain, joins, tie); var both = twice && len < 900 && soon == 0 ? MergeLane.Tie(o, chain[^1]) : null; if (both is { } far && Whole(n, ramp, joins, tie, o, far, chain, made)) return true; float most = twice ? len * 0.5f : len > 280 ? 220 : len; if (soon > 0 && !Gentle(chain, joins, tie, most)) most = Math.Min(most, soon); RoadNode cut = null;
        if (most < len - 1) { float at = 0; for (int i = 0; i < chain.Count; i++) { var e = chain[i]; if (at + e.Length < most) { at += e.Length; continue; } float s = most - at; if (s > 12 && e.Length - s > 12) { cut = Net.Split(e, joins ? e.Length - s : s); e = cut.Edges.First(x => (joins ? x.A : x.B) == cut); chain.RemoveRange(i, chain.Count - i); chain.Add(e); o = cut; } else { chain.RemoveRange(i + 1, chain.Count - i - 1); o = joins ? e.A : e.B; } break; } }
        var last = chain[^1]; var q = joins ? last.C.A : last.C.B; var dq = joins ? last.C.Dir(0) : last.C.Dir(last.Length); var gone = chain.ToHashSet(); bool tied = o.Edges.Any(e => !gone.Contains(e)); float Up(RoadNode x) => Math.Max(0, x.Y - Math.Max(W.Water, Hf.Sample(x.P.X, x.P.Y)));
        bool wide = !ramp.T.IsRamp; var way = Shift(); way ??= joins ? PathMaker.Slip(q, dq, null, tie.At, tie.Dir, tie, wide) : PathMaker.Slip(tie.At, tie.Dir, tie, q, dq, null, wide); /* a highway that nearly runs straight on only moves over by a lane, in one long bend and back */ List<Curve2> Shift() { if (!wide && Parting.At(n) is not { Even: true } || tie.Dir.Dot(dq) < 0.97f) return null; var s = joins ? PathMaker.Smooth(q, dq, tie.At, tie.Dir) : PathMaker.Smooth(tie.At, tie.Dir, q, dq); return s != null && s.TrueForAll(c => !c.IsArc || c.R > (soon > 0 ? 180 : 350) && MathF.Abs(c.Sweep) < 0.6f) ? s : null; } RoadPlan plan = null; if (way != null)
        {
            Planner.Ignore = gone; plan = Planner.Plan(way, ramp.T, joins ? Up(o) : Up(n), joins ? Up(n) : Up(o), joins ? tied ? o.P : null : n.P, joins ? n.P : tied ? o.P : null); Planner.Ignore = null; if (Parting.Tell) why0 = $"{plan.Error} houses {plan.Demolished} meets {string.Join(" ", plan.Cross.Select(c => $"{c.S:0}{(c.Over ? "o" : "")}"))} of {plan.Length:0}, tied {tied}, lies {(wide ? $"{LiesIn(chain, gone, OtherHalf(ramp)):0.0} then {LiesIn(plan, gone, OtherHalf(ramp)):0.0}" : "")}";
            if (!plan.Ok || plan.Demolished > 0 || plan.Cross.Any(c => !c.Over && c.S > 1 && c.S < plan.Length - 1) || plan.Cross.Count(c => !c.Over) != (tied ? 2 : 1) || wide && LiesIn(plan, gone, OtherHalf(ramp)) > LiesIn(chain, gone, OtherHalf(ramp)) + 1) plan = null;
        }
        if (plan == null) { if (Parting.Tell) GD.Print($"   not bent: {ramp.T.Name} {(way == null ? "no way" : why0)}, soon {soon:0}, dot {tie.Dir.Dot(dq):0.000}, {q.DistanceTo(tie.At):0} m"); if (cut != null) Net.TryMerge(cut); Net.Commit(); return false; }
        var ends = new[] { (n, LaneRules.Hand(n), chain[0].Id), (o, LaneRules.Hand(o), last.Id) }; var opt = ramp.Opt | last.Opt & (RoadOpt.TurnA | RoadOpt.TurnB); string name = ramp.Name; float wear = ramp.Wear; Net.Swap(chain); var news = Planner.Build(plan); foreach (var e in news) if (Net.Edges.ContainsKey(e.Id)) { e.Name = name; e.Wear = wear; e.Opt = opt; /* with the lanes it asked for, which SetOpt would drop */ }
        foreach (var (x, links, was) in ends) if (links.Length > 0 && Net.Nodes.ContainsKey(x.Id) && x.Edges.FirstOrDefault(e => news.Contains(e)) is { } now) { x.Links = links; RoadNetwork.Rename(x, was, now.Id); Net.SetLinks(x, x.Links); }
        if (cut != null && Net.Nodes.ContainsKey(cut.Id)) Net.TryMerge(cut); Net.Commit(); made.AddRange(news); return true;
    }
    /// <summary>A ramp from one highway to another, drawn anew from end to end. The only way to put a loop right: half of one leads nowhere.</summary>
    bool Whole(RoadNode n, RoadEdge ramp, bool joins, PathMaker.Main tie, RoadNode o, PathMaker.Main far, List<RoadEdge> chain, List<RoadEdge> made)
    {
        var (from, to, a, b) = joins ? (far, tie, o, n) : (tie, far, n, o); var way = PathMaker.Slip(from.At, from.Dir, from, to.At, to.Dir, to); if (way == null) return false; float was = chain.Sum(e => e.Length), now = way.Sum(c => c.Length); if (now > was * 1.35f + 20 || now < was * 0.6f - 20) return false; /* not the ramp that was meant */
        float Up(RoadNode x) => Math.Max(0, x.Y - Math.Max(W.Water, Hf.Sample(x.P.X, x.P.Y))); Planner.Ignore = chain.ToHashSet(); var plan = Planner.Plan(way, ramp.T, Up(a), Up(b), a.P, b.P); Planner.Ignore = null; if (!plan.Ok || plan.Demolished > 0 || plan.Cross.Any(c => !c.Over && c.S > 1 && c.S < plan.Length - 1) || plan.Cross.Count(c => !c.Over) != 2) return false;
        var last = chain[^1]; var ends = new[] { (n, LaneRules.Hand(n), chain[0].Id), (o, LaneRules.Hand(o), last.Id) }; var opt = ramp.Opt | last.Opt & (RoadOpt.TurnA | RoadOpt.TurnB); string name = ramp.Name; float wear = ramp.Wear; Net.Swap(chain); var news = Planner.Build(plan); foreach (var e in news) if (Net.Edges.ContainsKey(e.Id)) { e.Name = name; e.Wear = wear; e.Opt = opt; }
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
            if (n.Legs.Length < 3 || !n.Edges.Any(e => e.T.IsRamp)) continue; var main = n.Legs.Where(l => !l.E.T.IsRamp).ToArray(); if (main.Length != 2 || main.Any(l => l.E.T.Fast || l.E.T.IsPath || l.E.T.IsRail) || main[0].Dir(0).Dot(main[1].Dir(0)) > -0.97f) continue; bool any = false;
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
                if (!l.E.T.IsRamp) continue; var m = main[0].Dir(0).Dot(l.Dir(0)) > 0 ? main[0] : main[1]; float side = Math.Min(l.Cut + 5, l.E.Length * 0.5f), off = 0; float High(float s) { float q = m.E.C.Closest(l.At(s), out _); return m.E.HeightAt(q); }
                for (float s = 4; s <= side; s += 4) off = Math.Max(off, MathF.Abs(High(s) - l.Y(s))); if (off < 0.25f) continue; float d = High(side) - l.Y(side), fade = Math.Min(l.E.Length - side - 6, Math.Max(60, MathF.Abs(d) * 40)); if (fade < 25) continue;
                int c = l.E.Y.Length; var y = (float[])l.E.Y.Clone(); for (int i = 0; i < c; i++) { float s = l.E.Length * i / (c - 1); if (!l.AtStart) s = l.E.Length - s; y[i] = s <= side ? High(s) : y[i] + d * (1 - Mathf.SmoothStep(side, side + fade, s)); } Net.Reheight(l.E, y); made.Add(l.E); any = true;
            }
            if (any) k++;
        }
        return k;
    }
    /// <summary>Does that for all ramps that meet a highway here.</summary>
    public void RefitAt(RoadNode n, List<RoadEdge> made) { foreach (var e in n.Edges.ToArray()) if (e.T.IsRamp && Net.Edges.ContainsKey(e.Id) && (MergeLane.At(n, e, out _, out _, out _, out _) || Parting.At(n) is not { Even: true }) /* what a player built stays as it is */) Refit(n, e, made); }
    /// <summary>Ramps in cities from before 3.4 set out from the middle of the highway, and came out of it at an angle.</summary>
    internal int RefitAll() { int k = 0; var made = new List<RoadEdge>(); foreach (var n in Net.Nodes.Values.ToArray()) { if (!Net.Nodes.ContainsKey(n.Id) || !n.Edges.Any(e => e.T.IsRamp) || !n.Edges.Any(e => e.T.TakesMergeLane)) continue; int was = made.Count; RefitAt(n, made); if (made.Count > was) k++; } LevelRamps(made); MergeLane.Tidy(Net); foreach (var n in Net.Nodes.Values.ToArray()) if (n.Edges.Count == 2 && !n.Outside && n.Edges.All(e => e.T.TakesMergeLane) && n.Edges.Min(e => e.Length) < 60) Net.TryMerge(n); made.AddRange(_eased); _eased.Clear(); Net.Commit(); foreach (var part in Apart(made)) AfterRoads(part, null); return k; }
    /// <summary>Roads that lie far apart, each group by itself: the ground is shaped anew around them, and not in the whole city between them.</summary>
    static List<List<RoadEdge>> Apart(List<RoadEdge> all)
    {
        var l = new List<(Rect2 box, List<RoadEdge> e)>(); foreach (var e in all) { var box = e.C.Bounds(220); var one = new List<RoadEdge> { e }; for (int i = l.Count - 1; i >= 0; i--) if (l[i].box.Intersects(box)) { box = box.Merge(l[i].box); one.InsertRange(0, l[i].e); l.RemoveAt(i); i = l.Count; } l.Add((box, one)); } return l.ConvertAll(x => x.e);
    }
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