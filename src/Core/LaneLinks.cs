using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>One way through a junction that the player painted: from a lane of the road that arrives (-1 is its turn lane, 0 the innermost) to a lane of the road that leaves.</summary>
public readonly record struct LaneLink(int From, sbyte Lane, int To, sbyte Into);

/// <summary>
/// Which lane leads where. A road whose lanes nobody has touched works by itself: right from the outer lane, left from the inner one, straight on from all of them.
/// As soon as one lane of an arriving road is set by hand, that road does exactly what its lanes say and nothing else.
/// The cars (Drive.cs), the route search (Drivers.cs), the equations (Traffic.cs, Junctions.cs) and the arrows on the road all read it from here.
/// </summary>
public static class LaneRules
{
    static int LegOf(RoadNode n, int edge, bool arriving) { for (int i = 0; i < n.Legs.Length; i++) if (n.Legs[i].E.Id == edge && (arriving ? n.Legs[i].CanArrive : n.Legs[i].CanLeave)) return i; return -1; }
    /// <summary>Which way a turn goes: 1 right, -1 left, 0 straight on. The same limits as for the cars.</summary>
    public static int Turn(RoadNode n, int from, int to)
    {
        if (from == to) return -1; var a = -n.Legs[from].Dir(n.Legs[from].Cut); var b = n.Legs[to].Dir(n.Legs[to].Cut); float t = MathF.Atan2(a.Cross(b), a.Dot(b)); return t > 0.6f ? 1 : t < -0.6f ? -1 : 0;
    }
    /// <summary>What the lanes of an arriving road do when nobody sets them.</summary>
    public static IEnumerable<LaneLink> Usual(RoadNode n, int leg)
    {
        var l = n.Legs[leg]; if (!l.CanArrive) yield break; int lanes = l.E.T.Lanes(l.Way); bool pocket = Lanes.Pocket(l.E, l.Way);
        for (int j = 0; j < n.Legs.Length; j++)
        {
            var o = n.Legs[j]; if (!o.CanLeave || (j == leg ? !l.E.T.Divided || !CanTurnBack(n, leg) : !n.MayCross(leg, j))) continue; int way = o.AtStart ? 0 : 1, open = o.E.CarLanes(way), all = o.E.T.Lanes(way), turn = Turn(n, leg, j);
            if (j == leg) yield return new(l.E.Id, (sbyte)(pocket ? -1 : 0), o.E.Id, (sbyte)(open - 1));
            else if (turn > 0) yield return new(l.E.Id, (sbyte)(lanes - 1), o.E.Id, (sbyte)(open - 1));
            else if (turn < 0) yield return new(l.E.Id, (sbyte)(pocket ? -1 : 0), o.E.Id, 0);
            else for (int k = 0; k < lanes; k++) yield return new(l.E.Id, (sbyte)k, o.E.Id, (sbyte)Math.Min(k, k >= l.E.CarLanes(l.Way) ? all - 1 : open - 1));
        }
    }
    /// <summary>Whether the junction has room to turn around, whatever its lanes say.</summary>
    public static bool CanTurnBack(RoadNode n, int leg)
    {
        var e = n.Legs[leg].E; if (n.Outside || e.T.OneWay || e.T.IsPath || e.T.Fast || n.Shape != JunctionShape.Junction || n.Control == NodeControl.RightOnly) return false; foreach (var l in n.Legs) if (Junctions.Ring(l.E)) return false; return true;
    }
    /// <summary>The links that hold for an arriving road: the player's, or the usual ones.</summary>
    public static IEnumerable<LaneLink> Of(RoadNode n, int leg) => n.Linked(leg) ? n.Links.Where(k => k.From == n.Legs[leg].E.Id && Works(n, k)) : Usual(n, leg);

    /// <summary>Whether both ends of a link still exist and traffic may cross that way at all.</summary>
    static bool Works(RoadNode n, LaneLink k)
    {
        int i = LegOf(n, k.From, true), j = LegOf(n, k.To, false); if (!Exists(n, k, i, j)) return false; return i == j ? CanTurnBack(n, i) : n.MayCross(i, j);
    }
    static bool Exists(RoadNode n, LaneLink k, int i, int j)
    {
        if (i < 0 || j < 0) return false; var a = n.Legs[i]; var b = n.Legs[j]; return k.Lane < a.E.T.Lanes(a.Way) && (k.Lane >= 0 || k.Lane == -1 && Lanes.Pocket(a.E, a.Way)) && k.Into >= 0 && k.Into < b.E.T.Lanes(b.AtStart ? 0 : 1);
    }

    /// <summary>After an edit: forgets lanes that are gone, joins roads that are new here to the ones that were set by hand, and works out which arm may go where.</summary>
    public static void Settle(RoadNode n)
    {
        if (n.Links.Length == 0) { n.Exits = Array.Empty<uint>(); n.Known = null; return; }
        var L = n.Legs; if (L.Length < 3 || L.Length > 32 || n.Shape != JunctionShape.Junction) { n.Links = Array.Empty<LaneLink>(); n.Exits = Array.Empty<uint>(); n.Known = null; return; }
        var keep = n.Links.Where(k => Exists(n, k, LegOf(n, k.From, true), LegOf(n, k.To, false))).Distinct().ToList(); n.Exits = Array.Empty<uint>();
        if (n.Known != null)
        {
            var fresh = L.Select(l => l.E.Id).Where(id => !n.Known.Contains(id)).ToHashSet(); if (fresh.Count > 0) for (int i = 0; i < L.Length; i++) if (keep.Any(k => k.From == L[i].E.Id)) keep.AddRange(Usual(n, i).Where(k => fresh.Contains(k.To)));
        }
        n.Links = keep.Distinct().ToArray(); n.Known = L.Select(l => l.E.Id).ToHashSet(); if (n.Links.Length == 0) return;
        var exits = new uint[L.Length]; foreach (var k in n.Links) if (Works(n, k)) exits[LegOf(n, k.From, true)] |= 1u << LegOf(n, k.To, false); n.Exits = exits; if (exits.All(x => x == 0)) n.Exits = Array.Empty<uint>();
    }

    /// <summary>The lanes of an arriving road that lead to another, as a set of bits: bit 0 is the turn lane, bit 1 the innermost. All of them where nothing is set.</summary>
    public static uint LanesTo(RoadNode n, int from, int to)
    {
        if (!n.Linked(from)) return ~0u; uint m = 0; if (to < 0) return m; int a = n.Legs[from].E.Id, b = n.Legs[to].E.Id; foreach (var k in n.Links) if (k.From == a && k.To == b) m |= 1u << (k.Lane + 1); return m;
    }

    /// <summary>
    /// How many lanes' worth of the green an arm that was set by hand can really use: everybody spreads over the lanes that lead where they want to go,
    /// and the fullest lane decides. "left" is how much of a full lane's flow turning left manages here, because it waits for gaps.
    /// </summary>
    public static float Usable(RoadNode n, int i, float left)
    {
        var L = n.Legs; int k = L.Length; var e = L[i].E; int w = L[i].Way, open = e.CarLanes(w); Span<float> load = stackalloc float[12]; load.Clear(); bool known = n.Turn.Length == k * k; float all = 0; for (int j = 0; j < k; j++) if (n.May(i, j)) all += known ? n.Turn[i * k + j] : 1; bool even = all <= 0.01f; if (even) for (int j = 0; j < k; j++) if (n.May(i, j)) all++; if (all <= 0) return 1;
        // Those with the fewest lanes to choose from go first, the rest fill up what is left.
        Span<int> order = stackalloc int[32]; int m = 0; for (int j = 0; j < k; j++) if (n.May(i, j)) order[m++] = j; for (int a = 1; a < m; a++) for (int b = a; b > 0 && Bits(LanesTo(n, i, order[b])) < Bits(LanesTo(n, i, order[b - 1])); b--) (order[b], order[b - 1]) = (order[b - 1], order[b]);
        for (int a = 0; a < m; a++)
        {
            int j = order[a]; float share = (known && !even ? n.Turn[i * k + j] : 1) / all / 12, slow = Turn(n, i, j) < 0 ? 1 / Math.Clamp(left, 0.05f, 1) : 1; uint can = LanesTo(n, i, j), cars = can; for (int b = open; b < e.T.Lanes(w); b++) cars &= ~(1u << (b + 1)); if (cars != 0) can = cars; if (can == 0) continue;
            for (int step = 0; step < 12; step++) { int best = -1; for (int b = 0; b < 12; b++) if ((can >> b & 1) != 0 && (best < 0 || load[b] < load[best])) best = b; load[best] += share * slow; }
        }
        float worst = 0.05f; foreach (float x in load) worst = Math.Max(worst, x); return 1 / worst; static int Bits(uint x) => System.Numerics.BitOperations.PopCount(x);
    }

    /// <summary>The arrows on the road before a junction that was set by hand: three bits a lane (left, straight, right), from the innermost out, and 0 for the usual ones.</summary>
    public static int Arrows(RoadEdge e, int way)
    {
        var n = way == 0 ? e.B : e.A; if (n.Exits.Length == 0) return 0; int leg = Array.FindIndex(n.Legs, l => l.E == e && l.Way == way); if (leg < 0 || !n.Linked(leg)) return 0; int m = 0x8000, first = Lanes.Pocket(e, way) ? -1 : 0;
        foreach (var k in Of(n, leg)) { int at = k.Lane - first; if (at is < 0 or > 4) continue; int t = Turn(n, leg, LegOf(n, k.To, false)); m |= 1 << (at * 3 + t + 1); } return m;
    }
}

public sealed partial class City
{
    /// <summary>Two bytes for each end of each road: the arrows of lanes that were set by hand (LaneRules.Arrows), first for the traffic from A to B.</summary>
    public void LaneMarks(byte[] bits)
    {
        Array.Clear(bits); foreach (var n in Net.Nodes.Values) if (n.Exits.Length > 0) foreach (var l in n.Legs) { if (!l.CanArrive) continue; int a = LaneRules.Arrows(l.E, l.Way), at = l.E.Slot * 4 + l.Way * 2; if (at < 0 || at + 1 >= bits.Length) continue; bits[at] = (byte)a; bits[at + 1] = (byte)(a >> 8); }
    }
    /// <summary>Joins two lanes across a junction, or parts them. Returns why it can't be done, or null.</summary>
    public string SetLink(RoadNode n, LaneLink k, bool on)
    {
        int i = Array.FindIndex(n.Legs, l => l.E.Id == k.From && l.CanArrive), j = Array.FindIndex(n.Legs, l => l.E.Id == k.To && l.CanLeave); if (i < 0 || j < 0) return "That road is gone";
        if (on && i == j && !LaneRules.CanTurnBack(n, i)) return "There is no room to turn around here"; if (on && i != j && !n.MayCross(i, j)) return "Only right turns are allowed at this junction";
        var now = LaneRules.Of(n, i).ToHashSet(); if (on ? !now.Add(k) : !now.Remove(k)) return null; if (now.Count == 0) return "Every road needs a way on. Join it to another lane first";
        if (!on && i != j && !now.Any(x => x.To == k.To) && (n.Legs[j].E.Other(n) is { Legs.Length: 1, Outside: false }) && !Enumerable.Range(0, n.Legs.Length).Any(x => x != i && x != j && n.Legs[x].CanArrive && n.May(x, j))) return $"Nobody could get into {n.Legs[j].E.Name} any more";
        ChangeLinks(n, n.Links.Where(x => x.From != k.From).Concat(now)); return null;
    }
    /// <summary>Lets the lanes of one arriving road, or of all of them, work by themselves again.</summary>
    public bool ClearLinks(RoadNode n, int from = 0) { var left = n.Links.Where(k => from != 0 && k.From != from).ToArray(); if (left.Length == n.Links.Length) return false; ChangeLinks(n, left); return true; }
    void ChangeLinks(RoadNode n, IEnumerable<LaneLink> links) { Begin("upgrade", new Rect2(n.P, Vector2.Zero).Grow(60)); Net.SetLinks(n, links.ToArray()); Net.Commit(); }
}