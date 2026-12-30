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
    /// <summary>Where only highways and ramps part or come together at a narrow angle: the lanes there can be joined by hand like at any junction, the merge lane included.</summary>
    public static bool Freeway(RoadNode n) { if (n.Shape != JunctionShape.Merge || n.Legs.Length < 3) return false; foreach (var l in n.Legs) if (!l.E.T.Fast) return false; return true; }
    /// <summary>Whether single lanes can be joined here.</summary>
    public static bool Editable(RoadNode n) => n.Legs.Length is > 2 and <= 32 && (n.Shape == JunctionShape.Junction || Freeway(n));
    /// <summary>The lanes of an arm for traffic that arrives (or leaves) here. On a freeway a merge lane that is open at this end is one more, the outermost.</summary>
    public static int Count(RoadNode n, in Leg l, bool arriving)
    {
        int w = arriving ? l.Way : 1 - l.Way, lanes = l.E.T.Lanes(w); return l.E.Merge(w) && !(arriving ? l.E.TaperOut(w) : l.E.TaperIn(w)) && Freeway(n) ? lanes + 1 : lanes;
    }
    /// <summary>Whether a ramp lies on the left of the highway it joins or leaves here. The same rule as for the cars.</summary>
    static bool OnLeft(RoadNode n, RoadEdge ramp) => MergeLane.Fork(n, ramp) < 0 || MergeLane.At(n, ramp, out _, out _, out _, out bool right) && !right;
    /// <summary>
    /// What the lanes do by themselves where highways and ramps meet, just as the cars drive there: a ramp comes in on its own side, into the merge lane if there is one; an exit is reached from its merge lane or
    /// from the lane beside it; everybody else stays in their lane, and lanes that end run into the last one that goes on.
    /// </summary>
    static List<LaneLink> OnFreeway(RoadNode n, int leg)
    {
        var res = new List<LaneLink>(); var l = n.Legs[leg]; if (!l.CanArrive) return res; if (!Parting.Old && Parting.At(n) is { } parts) { int id = l.E.Id; return Parting.Links(n, parts).Where(k => k.From == id).ToList(); } int lanes = l.E.T.Lanes(l.Way), open = Count(n, l, true), exit = -1; bool ramp = l.E.T.IsRamp; void Add(int k, in Leg o, int into) => res.Add(new(l.E.Id, (sbyte)k, o.E.Id, (sbyte)into));
        if (!ramp) for (int j = 0; j < n.Legs.Length; j++) { var o = n.Legs[j]; if (j != leg && o.CanLeave && o.E.T.IsRamp && n.MayCross(leg, j) && Turn(n, leg, j) == 0 && !OnLeft(n, o.E)) exit = open - 1; }
        for (int j = 0; j < n.Legs.Length; j++)
        {
            var o = n.Legs[j]; if (j == leg || !o.CanLeave || !n.MayCross(leg, j)) continue; int all = o.E.T.Lanes(1 - o.Way), room = Count(n, o, false), turn = Turn(n, leg, j);
            if (ramp) { int into = OnLeft(n, l.E) ? 0 : room - 1; for (int k = 0; k < lanes; k++) Add(k, o, o.E.T.TakesMergeLane ? into : Math.Min(k, all - 1)); }
            else if (turn != 0) Add(turn > 0 ? lanes - 1 : 0, o, turn > 0 ? all - 1 : 0);
            else if (o.E.T.IsRamp) { int side = MergeLane.Fork(n, o.E); if (side == 0) Add(OnLeft(n, o.E) ? 0 : exit, o, 0); else for (int k = side < 0 ? 0 : lanes / 2; k < (side < 0 ? Math.Max(1, lanes / 2) : open); k++) Add(k, o, 0); }
            else
            {
                for (int k = 0; k < lanes; k++) if (k < all || k != exit) Add(k, o, Math.Min(k, all - 1));
                if (open > lanes && (room > all || exit < lanes)) Add(lanes, o, room - 1);
            }
        }
        return res;
    }
    /// <summary>The lanes of an arriving road that lead into one lane of another, whether by hand or by themselves.</summary>
    public static IEnumerable<int> Feeding(RoadNode n, int from, int to, int into) { if (!n.Legs[from].CanArrive) yield break; int b = n.Legs[to].E.Id; foreach (var k in Of(n, from)) if (k.To == b && k.Into == into) yield return k.Lane; }
    /// <summary>Whether nobody but this arm drives into that lane.</summary>
    public static bool Alone(RoadNode n, int from, int to, int into) { for (int i = 0; i < n.Legs.Length; i++) if (i != from && i != to && n.Legs[i].CanArrive && Feeding(n, i, to, into).Any()) return false; return true; }
    /// <summary>Whether a ramp that arrives here has a lane to itself, so that it waits for nobody. Where lanes were joined by hand they say so.</summary>
    public static bool Free(RoadNode n, int leg)
    {
        if (n.Exits.Length == 0 || !Freeway(n)) return MergeLane.Free(n, n.Legs[leg].E); foreach (var k in Of(n, leg)) { int j = LegOf(n, k.To, false); if (j >= 0 && Alone(n, leg, j, k.Into)) return true; } return false;
    }
    /// <summary>How many lanes of an arriving highway lead on along a highway, not only off it.</summary>
    public static int Through(RoadNode n, int leg) { uint m = 0; foreach (var k in Of(n, leg)) if (LegOf(n, k.To, false) is >= 0 and var j && !n.Legs[j].E.T.IsRamp) m |= 1u << (k.Lane + 1); return System.Numerics.BitOperations.PopCount(m); }

    /// <summary>What the lanes of an arriving road do when nobody sets them.</summary>
    public static IEnumerable<LaneLink> Usual(RoadNode n, int leg)
    {
        if (Freeway(n)) { foreach (var k in OnFreeway(n, leg)) yield return k; yield break; }
        var l = n.Legs[leg]; if (!l.CanArrive) yield break; int lanes = l.E.T.Lanes(l.Way); bool pocket = Lanes.Pocket(l.E, l.Way);
        for (int j = 0; j < n.Legs.Length; j++)
        {
            var o = n.Legs[j]; if (!o.CanLeave || (j == leg ? !l.E.T.Divided || !CanTurnBack(n, leg) || SignalPhase.NoTurnBack(n, leg) : !n.MayCross(leg, j))) continue; int way = o.AtStart ? 0 : 1, open = o.E.MostLanes(way), all = o.E.T.Lanes(way), turn = Turn(n, leg, j);
            if (j == leg) yield return new(l.E.Id, (sbyte)(pocket ? -1 : 0), o.E.Id, (sbyte)(open - 1));
            else if (turn > 0) yield return new(l.E.Id, (sbyte)(lanes - 1), o.E.Id, (sbyte)(open - 1));
            else if (turn < 0) yield return new(l.E.Id, (sbyte)(pocket ? -1 : 0), o.E.Id, 0);
            else for (int k = 0; k < lanes; k++) yield return new(l.E.Id, (sbyte)k, o.E.Id, (sbyte)Math.Min(k, k >= l.E.MostLanes(l.Way) ? all - 1 : open - 1));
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
        if (i < 0 || j < 0) return false; var a = n.Legs[i]; var b = n.Legs[j]; return k.Lane < Count(n, a, true) && (k.Lane >= 0 || k.Lane == -1 && Lanes.Pocket(a.E, a.Way)) && k.Into >= 0 && k.Into < Count(n, b, false);
    }

    /// <summary>
    /// Where a turn lane has no road on its left, or a wide road ends at another, the usual rules would leave a lane without a use: nobody turns left from it and everybody else stays out of it. The city then joins the lanes itself:
    /// the turn lane goes straight on, every lane beside it moves over by one, and the outer lane is for turning right; at the end of a road the lanes share out between left and right. Null where the usual rules use every lane.
    /// </summary>
    internal static LaneLink[] Shared(RoadNode n, int leg, int narrow)
    {
        if (n.Shape != JunctionShape.Junction || n.Legs.Length < 3 || n.Control == NodeControl.RightOnly) return null; var l = n.Legs[leg]; if (!l.CanArrive || l.E.T.Fast || l.E.T.IsPath || l.E.Has(RoadOpt.BusLane)) return null; int first = Lanes.Pocket(l.E, l.Way) ? -1 : 0, lanes = l.E.T.Lanes(l.Way), all = lanes - first; if (first == 0 && all < 3) return null;
        int left = -1, on = -1, right = -1; for (int j = 0; j < n.Legs.Length; j++) { var o = n.Legs[j]; if (Junctions.Ring(o.E)) return null; if (j == leg || !o.CanLeave || !n.MayCross(leg, j)) continue; if (o.E.T.IsRamp) return null; int t = Turn(n, leg, j); if (t < 0) { if (left >= 0) return null; left = j; } else if (t > 0) { if (right >= 0) return null; right = j; } else { if (on >= 0) return null; on = j; } }
        int Open(int j) => n.Legs[j].E.MostLanes(n.Legs[j].AtStart ? 0 : 1); var r = new List<LaneLink>(); void Add(int lane, int j, int into) => r.Add(new(l.E.Id, (sbyte)lane, n.Legs[j].E.Id, (sbyte)Math.Clamp(into, 0, Open(j) - 1)));
        // At least two lanes fewer go on than arrive: only as many go straight as fit there, the others are for turning, and at most one is for both. Two lanes turn left only where nobody comes the other way meanwhile.
        if (narrow > 0 && on >= 0 && (left >= 0 || right >= 0) && !l.E.Flex && Open(on) is var fit && fit < lanes - 1)
        {
            bool alone = !n.Legs[on].CanArrive || n.Control == NodeControl.Signals && SignalPhase.Splits(n, SignalPhase.Group(n, leg)); int a = left < 0 ? 0 : alone ? Open(left) : 1, b = right < 0 ? 0 : Open(right); while (a + b + fit > all + 1) if (a >= b && a > 1 || b <= 1 && a > 0) a--; else b--;
            int mid = all - a - b, from = mid >= fit || b > 0 ? a : a - (fit - mid), to = Math.Max(all - b, from + fit); for (int k = 0; k < a; k++) Add(first + k, left, k); for (int k = from; k < to; k++) Add(first + k, on, k - from); for (int k = all - b; k < all; k++) Add(first + k, right, Open(right) - (all - k));
            if (l.E.T.Divided && CanTurnBack(n, leg) && !SignalPhase.NoTurnBack(n, leg)) Add(first, leg, Open(leg) - 1); return r.ToArray();
        }
        if (first < 0 && left < 0 && on >= 0 && right >= 0) { for (int k = -1; k < lanes - 1; k++) Add(k, on, k + 1); Add(lanes - 1, right, Open(right) - 1); if (l.E.T.Divided && CanTurnBack(n, leg) && !SignalPhase.NoTurnBack(n, leg)) Add(-1, leg, Open(leg) - 1); return r.ToArray(); }
        if (on < 0 && left >= 0 && all > (right >= 0 ? 2 : 1)) { int a = right < 0 ? all : Math.Min(all - 1, Math.Min(Open(left), (all + 1) / 2)); for (int k = 0; k < a; k++) Add(first + k, left, k); for (int k = a; k < all; k++) Add(first + k, right, Open(right) - (all - k)); if (l.E.T.Divided && CanTurnBack(n, leg) && !SignalPhase.NoTurnBack(n, leg)) Add(first, leg, Open(leg) - 1); return r.ToArray(); }
        return null;
    }
    /// <summary>For tests: 0 as up to 7.1. Where only one lane is lost all go straight on as before: taking a lane away there too, or wherever a wider street crosses, made the lines in Harbor Mesa longer (29 December).</summary>
    public static int Narrow = 1;
    /// <summary>Whether the city may have to join lanes here itself.</summary>
    internal static bool Spare(RoadNode n) { if (n.Shape == JunctionShape.Junction && n.Legs.Length > 2) for (int i = 0; i < n.Legs.Length; i++) if (n.Legs[i].CanArrive && (n.Legs[i].E.T.Lanes(n.Legs[i].Way) > 2 || Lanes.Pocket(n.Legs[i].E, n.Legs[i].Way))) return true; return false; }
    /// <summary>Only the links that the player set, without those the city looks after itself.</summary>
    public static LaneLink[] Hand(RoadNode n) => n.Own == null ? n.Links : n.Links.Where(k => !n.Own.Contains(k.From)).ToArray();
    /// <summary>Joins the lanes the city looks after (Shared) anew for the roads there are now, and leaves alone whatever the player joined. A city that was saved knows its own by what they look like.</summary>
    static void Fill(RoadNode n)
    {
        HashSet<int> own = null; var links = n.Links; var split = !Parting.Old && Freeway(n) && Parting.At(n) is { Tells: true } p ? p : (Parting.Place?)null; for (int i = 0; i < n.Legs.Length; i++)
        {
            if (!n.Legs[i].CanArrive) continue; int id = n.Legs[i].E.Id; var now = split != null ? OnFreeway(n, i).ToArray() : Shared(n, i, Narrow); int had = 0; foreach (var k in links) if (k.From == id) had++; bool Same(LaneLink[] q) => q != null && had == q.Length && q.All(k => links.Contains(k)); if (had == 0 && now == null) continue; if (had > 0) { if (n.Own?.Contains(id) != true && !Same(now) && !Same(Shared(n, i, 0)) /* as a city from before 7.2 has it */) continue; links = links.Where(k => k.From != id).ToArray(); } if (now != null) { links = links.Concat(now).ToArray(); (own ??= new()).Add(id); }
        }
        n.Links = links; n.Own = own;
    }

    /// <summary>After an edit: forgets lanes that are gone, joins roads that are new here to the ones that were set by hand, and works out which arm may go where.</summary>
    public static void Settle(RoadNode n)
    {
        Fill(n); if (n.Links.Length == 0) { n.Exits = Array.Empty<uint>(); n.Known = null; return; }
        var L = n.Legs; if (!Editable(n)) { n.Links = Array.Empty<LaneLink>(); n.Exits = Array.Empty<uint>(); n.Known = null; return; }
        var keep = n.Links.Where(k => Exists(n, k, LegOf(n, k.From, true), LegOf(n, k.To, false))).Distinct().ToList(); n.Exits = Array.Empty<uint>();
        if (n.Known != null)
        {
            var fresh = L.Select(l => l.E.Id).Where(id => !n.Known.Contains(id)).ToHashSet(); if (fresh.Count > 0) for (int i = 0; i < L.Length; i++) if (keep.Any(k => k.From == L[i].E.Id)) keep.AddRange(Usual(n, i).Where(k => fresh.Contains(k.To)));
            // A merge lane that has come since then leads where it would by itself, or whoever is in it could not go on.
            if (n.Wide != null) for (int i = 0; i < L.Length; i++) if (L[i].CanArrive && n.Wide.TryGetValue(L[i].E.Id, out int had) && Count(n, L[i], true) > had && keep.Any(k => k.From == L[i].E.Id)) keep.AddRange(Usual(n, i).Where(k => k.Lane >= had));
        }
        n.Wide = new(); foreach (var l in L) if (l.CanArrive) n.Wide[l.E.Id] = Count(n, l, true);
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
    /// "arrowTo" are the arms a right arrow leads to, "burst" the cars that get through one lane while it lasts, and "each" what one of them in every round adds, in lanes' worth of the green (Junctions.Burst).
    /// </summary>
    public static float Usable(RoadNode n, int i, float left, uint arrowTo = 0, float burst = 0, float each = 0)
    {
        var L = n.Legs; int k = L.Length; var e = L[i].E; int w = L[i].Way, open = e.CarLanes(w); Span<float> load = stackalloc float[12], right = stackalloc float[12]; load.Clear(); right.Clear(); bool known = n.Turn.Length == k * k; float all = 0; for (int j = 0; j < k; j++) if (n.May(i, j)) all += known ? n.Turn[i * k + j] : 1; bool even = all <= 0.01f; if (even) for (int j = 0; j < k; j++) if (n.May(i, j)) all++; if (all <= 0) return 1;
        // Those with the fewest lanes to choose from go first, the rest fill up what is left.
        Span<int> order = stackalloc int[32]; int m = 0; for (int j = 0; j < k; j++) if (n.May(i, j)) order[m++] = j; for (int a = 1; a < m; a++) for (int b = a; b > 0 && Bits(LanesTo(n, i, order[b])) < Bits(LanesTo(n, i, order[b - 1])); b--) (order[b], order[b - 1]) = (order[b - 1], order[b]);
        for (int a = 0; a < m; a++)
        {
            int j = order[a]; float share = (known && !even ? n.Turn[i * k + j] : 1) / all / 12, slow = Turn(n, i, j) < 0 ? 1 / Math.Clamp(left, 0.05f, 1) : 1; uint can = LanesTo(n, i, j), cars = can; for (int b = open; b < e.T.Lanes(w); b++) cars &= ~(1u << (b + 1)); if (cars != 0) can = cars; if (can == 0) continue;
            for (int step = 0; step < 12; step++) { int best = -1; for (int b = 0; b < 12; b++) if ((can >> b & 1) != 0 && (best < 0 || load[b] < load[best])) best = b; load[best] += share * slow; if ((arrowTo >> j & 1) != 0) right[best] += share * slow; }
        }
        for (int b = 0; b < 12; b++) if (right[b] > 0) load[b] /= 1 + each * Junctions.Burst(right[b] / load[b], burst); /* the arrow lets some of this lane through on top of its green */ float worst = 0.05f; foreach (float x in load) worst = Math.Max(worst, x); float most = 1 / worst; if (!e.T.Fast || n.Shape != JunctionShape.Merge) return most;
        // On a freeway: never more than its own lanes, and where several lanes run into fewer they take turns.
        most = Math.Min(most, Math.Max(1, open)); for (int j = 0; j < k; j++) { if (!n.May(i, j)) continue; float share = (known && !even ? n.Turn[i * k + j] : 1) / all; if (share < 0.001f) continue; uint into = 0; foreach (var q in n.Links) if (q.From == e.Id && q.To == L[j].E.Id) into |= 1u << q.Into; if (into != 0) most = Math.Min(most, Bits(into) / share); } return most; static int Bits(uint x) => System.Numerics.BitOperations.PopCount(x);
    }

    /// <summary>The arrows on the road before a junction, by where its lanes really lead: three bits a lane (left, straight, right), from the innermost out, 0x8000 on top where the player joined them: those show everywhere, the others only where there is a stop line. 0 where there is just one lane.</summary>
    public static int Arrows(RoadEdge e, int way)
    {
        var n = way == 0 ? e.B : e.A; int leg = Array.FindIndex(n.Legs, l => l.E == e && l.Way == way); if (leg < 0) return 0; int m = n.Linked(leg) && n.Own?.Contains(e.Id) != true ? 0x8000 : 0, first = Lanes.Pocket(e, way) ? -1 : 0; if (m == 0 && (n.Shape != JunctionShape.Junction || e.T.Lanes(way) - first < 2 || e.T.Fast)) return 0;
        foreach (var k in Of(n, leg)) { int at = k.Lane - first; if (at is < 0 or > 4 || k.To == e.Id) continue; int t = Turn(n, leg, LegOf(n, k.To, false)); m |= 1 << (at * 3 + t + 1); }
        foreach (var k in Of(n, leg)) { int at = k.Lane - first; if (at is >= 0 and <= 4 && k.To == e.Id && (m >> (at * 3) & 7) == 0) m |= 1 << (at * 3); } /* turning around looks like a left turn, so it only gets an arrow where the lane is for nothing else */ return m;
    }
}

public sealed partial class City
{
    /// <summary>Two bytes for each end of each road: its lane arrows (LaneRules.Arrows), first for the traffic from A to B.</summary>
    public void LaneMarks(byte[] bits)
    {
        Array.Clear(bits); foreach (var n in Net.Nodes.Values) foreach (var l in n.Legs) { if (!l.CanArrive) continue; int a = LaneRules.Arrows(l.E, l.Way), at = l.E.Slot * 4 + l.Way * 2; if (at < 0 || at + 1 >= bits.Length) continue; bits[at] = (byte)a; bits[at + 1] = (byte)(a >> 8); }
    }
    /// <summary>Joins two lanes across a junction, or parts them. Returns why it can't be done, or null.</summary>
    public string SetLink(RoadNode n, LaneLink k, bool on)
    {
        int i = Array.FindIndex(n.Legs, l => l.E.Id == k.From && l.CanArrive), j = Array.FindIndex(n.Legs, l => l.E.Id == k.To && l.CanLeave); if (i < 0 || j < 0) return "That road is gone";
        if (on && i == j && !LaneRules.CanTurnBack(n, i)) return "There is no room to turn around here"; if (on && i != j && !n.MayCross(i, j)) return "Only right turns are allowed at this junction";
        var now = LaneRules.Of(n, i).ToHashSet(); if (on ? !now.Add(k) : !now.Remove(k)) return null; if (now.Count == 0) return "Every road needs a way on. Join it to another lane first";
        if (!on && i != j && !now.Any(x => x.To == k.To) && (LaneRules.Freeway(n) || n.Legs[j].E.Other(n) is { Legs.Length: 1, Outside: false }) && !Enumerable.Range(0, n.Legs.Length).Any(x => x != i && x != j && n.Legs[x].CanArrive && n.May(x, j))) return $"Nobody could get into {n.Legs[j].E.Name} any more";
        ChangeLinks(n, n.Links.Where(x => x.From != k.From).Concat(now)); return null;
    }
    /// <summary>Lets the lanes of one arriving road, or of all of them, work by themselves again.</summary>
    public bool ClearLinks(RoadNode n, int from = 0) { var left = n.Links.Where(k => from != 0 && k.From != from).ToArray(); if (left.Length == n.Links.Length) return false; ChangeLinks(n, left); return true; }
    void ChangeLinks(RoadNode n, IEnumerable<LaneLink> links) { Begin("upgrade", new Rect2(n.P, Vector2.Zero).Grow(60)); Net.SetLinks(n, links.ToArray()); Net.Commit(); }
}