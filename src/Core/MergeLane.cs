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
        var u = Begin("upgrade", new Rect2(n.P, Vector2.Zero).Grow(Math.Max(len, was) + 140)); Spend(u, cost); foreach (var b in hit) { u.Removed.Add(b); Unregister(b); } var made = new List<RoadEdge>(); MergeLane.Set(Net, n, ramp, len, made); Net.Commit(); if (made.Count > 0) AfterRoads(made, u); return null;
    }
}