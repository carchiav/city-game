using System;
using Godot;

namespace CityGame;

/// <summary>One round of the lights: how long it is, the main road's share of the green, and what comes before each of the two greens. The one that runs, or one that is only planned.</summary>
public readonly record struct LightRound(float Cycle, float Green, float Left0, float Left1);

/// <summary>
/// The right arrow at junctions where directions take turns. While one arm has green, the next arm clockwise, seen from above, may turn right into the road the first one comes from: from the north
/// drive those with green, and those from the east turn right to the north. The rest of that arm stays red.
/// The arrow only comes where nobody at all may cross its way: no car that has green at the same time, nobody who turns around, no other lane of the same arm, nobody on foot. The crosswalk of the arm
/// itself stays closed as long as the arrow lasts, and where the other half of the round is too short to cross in, the arrow is shorter, or there is none.
/// The lamps (RoadView), the cars (Drive), people on foot (Life.MayWalk) and the equations (Junctions.Capacity) all read it from here.
/// </summary>
public static partial class SignalPhase
{
    /// <summary>The shortest arrow worth lighting, and the seconds in which people may still step out, on top of what they need to get across.</summary>
    public const float RightLeast = 5, StepOut = 4;
    /// <summary>For tests: no right arrows, as up to 4.5.</summary>
    public static bool OldRights;

    /// <summary>What the arms of a junction allow, whatever the timing: with whose green the arrow of each arm comes (-1: it has none), the arms it leads to as bits, and the arms where nobody turns around because of it.</summary>
    internal sealed class RightTurns { public Leg[] Legs; public LaneLink[] Links; public uint[] Exits; public byte Set; public NodeControl Control; public int[] With; public uint[] To; public uint NoBack; }

    /// <summary>Whether two arms have green at the same time.</summary>
    static bool Together(RoadNode n, int a, int b) { int g = Group(n, a); return Group(n, b) == g && (!Splits(n, g) || First(n, a) == First(n, b)); }

    static RightTurns Rights(RoadNode n)
    {
        var r = n.Rights; if (r != null && ReferenceEquals(r.Legs, n.Legs) && ReferenceEquals(r.Links, n.Links) && ReferenceEquals(r.Exits, n.Exits) && r.Set == n.Set && r.Control == n.Control) return r;
        var L = n.Legs; int k = L.Length; r = new RightTurns { Legs = L, Links = n.Links, Exits = n.Exits, Set = n.Set, Control = n.Control, With = new int[k], To = new uint[k] }; Array.Fill(r.With, -1);
        if (n.Control == NodeControl.Signals && k is > 2 and <= 16 && (Splits(n, 0) || Splits(n, 1)))
        {
            // Arms are sorted by angle, clockwise as seen from above. One that only leads away is no approach and is passed over.
            for (int a = 0; a < k; a++)
            {
                if (!L[a].CanArrive || !Splits(n, Group(n, a))) continue; int from = -1; for (int s = 1; s < k && from < 0; s++) if (L[(a + s) % k].CanArrive) from = (a + s) % k; if (from < 0 || Together(n, a, from)) continue;
                uint to = 0; for (int t = 0; t < k; t++) if (t != from && L[t].CanLeave && n.May(from, t) && LaneRules.Turn(n, from, t) > 0) to |= 1u << t;
                if (to != 0 && Alone(n, a, from, to)) { r.With[from] = a; r.To[from] = to; }
            }
            // Several arms can have green at once where more than four roads meet, each with an arrow beside it: those may not meet either.
            for (int i = 0; i < k; i++) for (int j = i + 1; j < k; j++)
            {
                if (r.With[i] < 0 || r.With[j] < 0 || !Together(n, r.With[i], r.With[j])) continue; bool meet = false; for (int t = 0; t < k; t++) for (int u = 0; u < k; u++) if ((r.To[i] >> t & 1) != 0 && (r.To[j] >> u & 1) != 0 && Crosses(k, i, t, j, u)) meet = true; if (meet) { r.With[i] = r.With[j] = -1; r.To[i] = r.To[j] = 0; }
            }
            for (int i = 0; i < k; i++) if (r.With[i] >= 0) for (int t = 0; t < k; t++) if ((r.To[i] >> t & 1) != 0 && Together(n, r.With[i], t)) r.NoBack |= 1u << t;
        }
        n.Rights = r; return r;
    }

    /// <summary>
    /// Whether two ways through a junction from different arms meet: they end in the same arm, or cross. Every arm has two sides, since everybody keeps right: clockwise from above first the one where
    /// cars arrive, then the one where they leave. So who turns right into a road passes those who come out of it. (Junctions.Meet takes an arm for a single point and calls that a crossing.)
    /// </summary>
    public static bool Crosses(int k, int from, int to, int from2, int to2) { if (to == to2) return true; int all = 2 * k, end = (2 * to + 1 - 2 * from + all) % all; bool Inside(int side) { int a = (side - 2 * from + all) % all; return a > 0 && a < end; } return Inside(2 * from2) != Inside(2 * to2 + 1); }

    /// <summary>Whether somebody who has green may go this way: by the lanes, turning around where lanes were joined for it, and streetcars, which don't ask what the lanes say.</summary>
    static bool Goes(RoadNode n, int from, int to)
    {
        var a = n.Legs[from]; var b = n.Legs[to]; if (from == to) return n.Linked(from) && (n.Exits[from] >> from & 1) != 0; return n.May(from, to) || n.MayCross(from, to) && a.E.Rails(a.Way) && b.E.Rails(b.AtStart ? 0 : 1);
    }

    /// <summary>Whether nobody can be in the way of these right turns while arm a has green.</summary>
    static bool Alone(RoadNode n, int a, int from, uint to)
    {
        var L = n.Legs; int k = L.Length; for (int t = 0; t < k; t++)
        {
            // People cross the roads that stand. The one that has green is safe, any other is not.
            if ((to >> t & 1) == 0) continue; if (L[t].E.T.HasWalk && Group(n, t) != Group(n, a)) return false;
            for (int b = 0; b < k; b++) { if (b == from || !L[b].CanArrive || !Together(n, a, b)) continue; for (int u = 0; u < k; u++) if (L[u].CanLeave && Goes(n, b, u) && Crosses(k, from, t, b, u)) return false; }
        }
        // Lanes joined by hand: two of them that turn right side by side may neither cross nor end in the same lane.
        if (!n.Linked(from)) return true; int id = L[from].E.Id; int Arm(int edge) { for (int j = 0; j < k; j++) if (L[j].E.Id == edge && L[j].CanLeave && (to >> j & 1) != 0) return j; return -1; }
        foreach (var p in n.Links) foreach (var q in n.Links)
        {
            if (p.From != id || q.From != id || p.Lane >= q.Lane) continue; int tp = Arm(p.To), tq = Arm(q.To); if (tp < 0 || tq < 0) continue; if (tp == tq ? p.Into >= q.Into : (from - tq + k) % k > (from - tp + k) % k) return false;
        }
        return true;
    }

    static LightRound Now(RoadNode n) => new(n.Cycle, n.Green, n.Left0, n.Left1);

    /// <summary>When the right arrow of this arm is lit in the round and for how long (0: not at all), and the longest time in the round that is left for people to cross the arm.</summary>
    static (float at, float len, float walk) RightTurn(RoadNode n, int leg, LightRound r)
    {
        if (OldRights || leg < 0) return default; var x = Rights(n); if (leg >= x.With.Length || x.With[leg] < 0) return default; int a = x.With[leg], g = Group(n, leg); if (!Split(n, Group(n, a), r)) return default;
        var (at, len) = Turn(n, a, r); if (Group(n, a) == g) return len < RightLeast ? default : (at, len, 0); // the other direction of the same road: nobody walks across it now
        // The road stands from the end of its yellow until its next green or arrow. The right arrow cuts that in two, and people need one of the parts for themselves.
        const float clear = Yellow + Red; float quiet = r.Cycle - GreenOf(r, g) - LeftOf(r, g) - Yellow, begins = Mathf.PosMod(at - Start(r, g) - GreenOf(r, g) - Yellow, r.Cycle), before = begins, after = quiet - begins - len - clear;
        float need = n.Legs[leg].E.T.HasWalk ? n.Legs[leg].E.T.Asphalt * 2 / Life.Brisk + StepOut : 0; if (Math.Max(before, after) < need) { if (after >= before) { len -= need - after; after = need; } else { len -= need - before; at += need - before; before = need; } }
        return len < RightLeast ? default : (Mathf.PosMod(at, r.Cycle), len, Math.Max(before, after));
    }

    /// <summary>Seconds of right arrow for one arm in this round, and the arms it leads to.</summary>
    public static float RightFor(RoadNode n, int leg, LightRound r, out uint to) { float len = RightTurn(n, leg, r).len; to = len > 0 ? Rights(n).To[leg] : 0; return len; }
    /// <summary>The right arrow of an arm: 0 lit, 1 about to go, 2 none.</summary>
    public static int Right(RoadNode n, int leg) { var (at, len, _) = RightTurn(n, leg, Now(n)); if (len <= 0) return 2; float t = Mathf.PosMod(At(n) - at, n.Cycle); return t < len ? 0 : t < len + Yellow ? 1 : 2; }
    public static float RightRemains(RoadNode n, int leg) { var (at, len, _) = RightTurn(n, leg, Now(n)); return len <= 0 ? 0 : Math.Max(0, len - Mathf.PosMod(At(n) - at, n.Cycle)); }
    /// <summary>The same for somebody who goes to this arm: 2 where the arrow does not lead there.</summary>
    public static int Right(RoadNode n, int leg, int to) { int s = Right(n, leg); return s == 2 || to < 0 || (Rights(n).To[leg] >> to & 1) == 0 ? 2 : s; }
    /// <summary>Whether this arm has a lamp for a right arrow at all. It stays dark while the round has no time for one.</summary>
    public static bool HasRight(RoadNode n, int leg) => !OldRights && leg >= 0 && Rights(n) is var x && leg < x.With.Length && x.With[leg] >= 0;
    /// <summary>No turning around here: others turn right into this arm on their arrow while it has green.</summary>
    public static bool NoTurnBack(RoadNode n, int leg) => !OldRights && leg is >= 0 and < 32 && n.Control == NodeControl.Signals && (Rights(n).NoBack >> leg & 1) != 0;
    /// <summary>What the lamp of the right arrow needs to know, in the same order as Lamp. The -1 says that it goes by its own time; a length far below zero keeps it dark.</summary>
    public static Color RightLamp(RoadNode n, int leg) { if (!HasRight(n, leg)) return new(0, n.Cycle, -9, 0); var (at, len, _) = RightTurn(n, leg, Now(n)); return new(Mathf.PosMod(n.Offset - at, n.Cycle), n.Cycle, len > 0 ? len : -9, -1); }
}
