using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// Traffic lights that think. Every junction works out its own round from what arrives at this hour: how long it lasts, how the
/// green is shared, and whether cars turning left need an arrow of their own. Junctions along one road run in step, so that a
/// group of cars let go at one finds the next ones green. The same few numbers drive the lamps (road_props.gdshader), the cars
/// (Life) and the equations (Junctions).
/// One round: arrow and green for the main road, yellow, all red, then the same for the other road.
/// Where a road has three or four lanes each way, its two directions go one after the other instead (split phasing): whoever has green has all of it, left, straight on
/// and right. Then Left0 (or Left1) is not an arrow but the whole turn of the first direction with its yellow and red, and the green after it belongs to the other one.
/// While one of them has its turn, the next arm clockwise may turn right on an arrow of its own (RightArrows.cs). That arrow lies inside the greens there are; it changes none of them.
/// </summary>
public static partial class SignalPhase
{
    public const float Yellow = 3f, Red = 1f, ArrowEnd = 1.5f;
    /// <summary>Seconds of real time driving the lights; pushed to the shaders as signal_time.</summary>
    public static float Time;
    /// <summary>Seconds of green to share out in each round.</summary>
    public static float Greens(RoadNode n) => n.Cycle - n.Left0 - n.Left1 - 2 * (Yellow + Red);
    public static float GreenOf(RoadNode n, int group) => GreenOf(Now(n), group); static float GreenOf(LightRound r, int group) => (r.Cycle - r.Left0 - r.Left1 - 2 * (Yellow + Red)) * (group == 0 ? r.Green : 1 - r.Green);
    static float Start(RoadNode n, int group) => Start(Now(n), group); static float Start(LightRound r, int group) => group == 0 ? r.Left0 : r.Left0 + GreenOf(r, 0) + Yellow + Red + r.Left1;
    static float LeftOf(RoadNode n, int group) => LeftOf(Now(n), group); static float LeftOf(LightRound r, int group) => group == 0 ? r.Left0 : r.Left1;
    /// <summary>Of two arms that face each other, the one that goes first where they take turns.</summary>
    public static bool First(RoadNode n, int leg) { int main = 0; for (int i = 1; i < n.Legs.Length; i++) if (n.Legs[i].E.T.Rank > n.Legs[main].E.T.Rank) main = i; float a = n.Legs[leg].Angle - n.Legs[main].Angle, c = MathF.Cos(a); return MathF.Abs(c) > 0.7f ? c > 0 : MathF.Sin(a) > 0; }
    /// <summary>Whether the two directions of this road should take turns here: three lanes or more each way, somebody coming from both sides, and the player didn't ask for the other way.</summary>
    public static bool Splits(RoadNode n, int group)
    {
        if (!ReferenceEquals(n.SplitLegs, n.Legs) || n.SplitSet != n.Set)
        {
            byte bits = 0; if (n.Set != RoadNetwork.SharedLights) for (int g = 0; g < 2; g++) { bool wide = false, a = false, b = false; for (int i = 0; i < n.Legs.Length; i++) { if (Group(n, i) != g) continue; var l = n.Legs[i]; wide |= !l.E.T.OneWay && !l.E.T.Fast && l.E.T.Fwd >= 3; if (l.CanArrive) if (First(n, i)) a = true; else b = true; } if (wide && a && b) bits |= (byte)(1 << g); }
            n.SplitBits = bits; n.SplitSet = n.Set; n.SplitLegs = n.Legs;
        }
        return (n.SplitBits >> group & 1) != 0;
    }
    /// <summary>The same for the round that runs now: one from before the lights changed still has its arrows.</summary>
    public static bool Split(RoadNode n, int group) => Split(n, group, Now(n)); static bool Split(RoadNode n, int group, LightRound r) => Splits(n, group) && LeftOf(r, group) >= 9;
    /// <summary>When the green of this arm begins in the round, and how long it is.</summary>
    static (float at, float len) Turn(RoadNode n, int leg) => Turn(n, leg, Now(n)); static (float at, float len) Turn(RoadNode n, int leg, LightRound r) { int g = Group(n, leg); float s = Start(r, g); return Split(n, g, r) && First(n, leg) ? (s - LeftOf(r, g), LeftOf(r, g) - Yellow - Red) : (s, GreenOf(r, g)); }
    /// <summary>Seconds of green for one arm, and how long nobody comes along its road from either side, nor turns right from this arm on an arrow.</summary>
    public static float GreenFor(RoadNode n, int leg) => Turn(n, leg).len;
    public static float Quiet(RoadNode n, int leg) { var (_, len, walk) = RightTurn(n, leg, Now(n)); if (len > 0 && walk > 0) return walk; int g = Group(n, leg); return n.Cycle - GreenOf(n, g) - (Split(n, g) ? LeftOf(n, g) : 0); }
    /// <summary>Whether both directions of this road stand and nobody turns right from this arm on an arrow, so that people can cross it.</summary>
    public static bool Stands(RoadNode n, int leg) { var (at, len, _) = RightTurn(n, leg, Now(n)); if (len > 0 && Mathf.PosMod(At(n) - at, n.Cycle) < len + Yellow + Red) return false; int g = Group(n, leg); float t = At(n) - Start(n, g) + LeftOf(n, g); return t < 0 || t >= LeftOf(n, g) + GreenOf(n, g) + Yellow; }
    /// <summary>What a lamp needs to know, small enough for its four numbers: how far we are past the start of its own green, how long the round is, how long its green, and the seconds of arrow before that (-1: the arrow is lit along with the green, where directions take turns).</summary>
    public static Color Lamp(RoadNode n, int leg) { int g = Group(n, leg); var (at, len) = Turn(n, leg); return new(Mathf.PosMod(n.Offset - at, n.Cycle), n.Cycle, len, Split(n, g) ? -1 : LeftOf(n, g)); }

    public static int Group(RoadNode n, int leg)
    {
        // Arms that face each other share a green. The busiest road type defines group 0.
        int main = 0; for (int i = 1; i < n.Legs.Length; i++) if (n.Legs[i].E.T.Rank > n.Legs[main].E.T.Rank) main = i;
        return MathF.Abs(MathF.Cos(n.Legs[leg].Angle - n.Legs[main].Angle)) > 0.7f ? 0 : 1;
    }
    static float At(RoadNode n) => Mathf.PosMod(Time + n.Offset, n.Cycle);
    /// <summary>What traffic going straight on or right sees: 0 green, 1 yellow, 2 red.</summary>
    public static int State(RoadNode n, int leg) { var (at, len) = Turn(n, leg); float t = At(n) - at; return t < 0 ? 2 : t < len ? 0 : t < len + Yellow ? 1 : 2; }
    /// <summary>Whether cars turning left have the junction to themselves now: 0 arrow, 1 the arrow is about to go, 2 none.</summary>
    public static int Arrow(RoadNode n, int leg) { int g = Group(n, leg); if (Split(n, g)) return State(n, leg); float len = g == 0 ? n.Left0 : n.Left1; if (len <= 0) return 2; float t = At(n) - Start(n, g) + len; return t < 0 || t >= len ? 2 : t < len - ArrowEnd ? 0 : 1; }
    /// <summary>Seconds until this road next gets a green or an arrow, from whichever side, or this arm its right arrow.</summary>
    public static float UntilGreen(RoadNode n, int leg) { int g = Group(n, leg); float s = Start(n, g) - (g == 0 ? n.Left0 : n.Left1), until = Mathf.PosMod(s - At(n), n.Cycle); var (at, len, _) = RightTurn(n, leg, Now(n)); return len > 0 ? Math.Min(until, Mathf.PosMod(at - At(n), n.Cycle)) : until; }

    /// <summary>The best round for this much traffic (vehicles an hour in town scale, arriving at each arm).</summary>
    /// <param name="round">The round to keep to at least, for lights that run in step.</param>
    public static (float cycle, float green, float left0, float left1) Plan(RoadNode n, float[] q, float round = 0)
    {
        if (Splits(n, 0) || Splits(n, 1)) return Turns(n, q, round); float y0 = 0.02f, y1 = 0.02f, a0 = 0, a1 = 0; int k = Math.Min(16, n.Legs.Length); for (int i = 0; i < k; i++)
        {
            var l = n.Legs[i]; if (!l.CanArrive) continue; int g = Group(n, i); float left = Junctions.LeftShare(n, i, out float opp, q), lanes = Math.Max(1, l.E.CarLanes(l.Way)), turn = q[i] * left * Junctions.Real, against = opp * Junctions.Real; int olanes = 1; for (int j = 0; j < k; j++) if (j != i && n.Legs[j].CanArrive && Group(n, j) == g) olanes = Math.Max(olanes, n.Legs[j].E.CarLanes(n.Legs[j].Way));
            // The usual rule: an arrow once enough cars turn left against enough cars coming the other way.
            float need = Arrows(turn, against, olanes); float y = q[i] / (Junctions.Sat * Lanes.AtLine(l.E, l.Way)); if (g == 0) { y0 = Math.Max(y0, y); a0 = Math.Max(a0, need); } else { y1 = Math.Max(y1, y); a1 = Math.Max(a1, need); }
        }
        float lost = 2 * (Yellow + Red) + a0 + a1, sum = Math.Min(0.88f, y0 + y1), cycle = Math.Clamp((1.4f * lost + 5) / (1 - sum), 34, 100); cycle = MathF.Round(Math.Max(cycle, lost + 16) / 2) * 2; float want = y0 + y1 < 0.10f ? 0.5f : Math.Clamp(y0 / (y0 + y1), 0.22f, 0.78f); float green = cycle - lost, low = 6 / green; return (cycle, Math.Clamp(want, low, 1 - low), MathF.Round(a0), MathF.Round(a1));
    }
    /// <summary>An arrow once enough cars turn left against enough cars coming the other way, and how long it lasts.</summary>
    static float Arrows(float turn, float against, int olanes) => turn > 70 && turn * against / olanes > 42000 ? Math.Clamp(turn / 3600 * 60 * 2.1f + 3, 6, 15) : 0;
    /// <summary>The round where one road or both let their two directions go one after the other: each gets green for what comes from its side.</summary>
    static (float cycle, float green, float left0, float left1) Turns(RoadNode n, float[] q, float round)
    {
        Span<float> y = stackalloc float[] { 0.02f, 0.02f, 0.02f, 0.02f }; Span<float> a = stackalloc float[] { 0, 0 }; Span<bool> split = stackalloc bool[] { Splits(n, 0), Splits(n, 1) }; int k = Math.Min(16, n.Legs.Length);
        for (int i = 0; i < k; i++)
        {
            var l = n.Legs[i]; if (!l.CanArrive) continue; int g = Group(n, i), at = g * 2 + (split[g] && !First(n, i) ? 1 : 0); y[at] = Math.Max(y[at], q[i] / (Junctions.Sat * Lanes.AtLine(l.E, l.Way))); if (split[g]) continue;
            float left = Junctions.LeftShare(n, i, out float opp, q); int olanes = 1; for (int j = 0; j < k; j++) if (j != i && n.Legs[j].CanArrive && Group(n, j) == g) olanes = Math.Max(olanes, n.Legs[j].E.CarLanes(n.Legs[j].Way)); a[g] = Math.Max(a[g], Arrows(q[i] * left * Junctions.Real, opp * Junctions.Real, olanes));
        }
        float sum = 0, lost = 2 * (Yellow + Red), min = 0; Span<float> low = stackalloc float[4]; for (int g = 0; g < 2; g++)
        {
            // While one road has green, people walk across the other one: it lasts at least as long as they need.
            float walk = 0; for (int i = 0; i < k; i++) if (Group(n, i) != g) walk = Math.Max(walk, n.Legs[i].E.T.Asphalt * 2 / Life.Brisk - 5); low[g * 2] = split[g] ? Math.Max(7, (walk - Yellow - Red) / 2) : Math.Max(7, Math.Min(walk, 22)); low[g * 2 + 1] = split[g] ? low[g * 2] : 0;
            a[g] = MathF.Round(a[g]); lost += split[g] ? Yellow + Red : a[g]; min += low[g * 2] + low[g * 2 + 1]; sum += y[g * 2] + (split[g] ? y[g * 2 + 1] : 0);
        }
        float cycle = Math.Clamp((1.4f * lost + 5) / (1 - Math.Min(0.88f, sum)), 40, 120); cycle = Math.Max(MathF.Round(Math.Max(cycle, lost + min + 4) / 2) * 2, round); float free = cycle - lost - min; Span<float> len = stackalloc float[4]; for (int i = 0; i < 4; i++) if (i % 2 == 0 || split[i / 2]) len[i] = low[i] + free * y[i] / sum;
        // The part of a split road that goes first is kept where an arrow would be, together with its yellow and red.
        float g0 = split[0] ? len[1] : len[0], g1 = split[1] ? len[3] : len[2]; return (cycle, g0 / (g0 + g1), split[0] ? len[0] + Yellow + Red : a[0], split[1] ? len[2] + Yellow + Red : a[1]);
    }
}

public sealed partial class City
{
    readonly float[] _sq = new float[16]; public event Action<List<RoadNode>> SignalsRetimed;
    /// <summary>New rounds for the traffic of this hour, and the waves that join them up. Only what really changed is touched, so lights near the camera don't jump about.</summary>
    void Retime()
    {
        // Two or three a day at most, the busiest first.
        void Warrants()
        {
            var due = new List<RoadNode>(); foreach (var n in Net.Nodes.Values)
            {
                if (n.Control is not (NodeControl.Stop or NodeControl.AllStop) || n.Set != 0 || n.Legs.Length < 3) continue; float major = 0, minor = 0; bool all = n.Control == NodeControl.AllStop || Array.TrueForAll(n.Legs, l => l.Stop); foreach (var l in n.Legs) if (l.CanArrive) { float f = Math.Max(Junctions.Flow(l.E, l.Way, Junctions.Am + 0.5f), Junctions.Flow(l.E, l.Way, Junctions.Pm + 0.5f)) * Junctions.Real; if (l.Stop && !all) minor = Math.Max(minor, f); else { major += f; minor = Math.Max(minor, f * 0.5f); } }
                // The usual yardstick for new lights: enough traffic on both roads for hours, and the signs can't cope with it. A junction is swamped for
                // a few hours a day at most, so quiet hours say nothing: only a whole day and night without a jam starts the count again.
                bool now = n.PlanFactor > 1.08f && major > 420 && minor > 90 || n.PlanFactor > 1.6f && major + minor > 700 && minor > 50; if (now) { n.Hot++; n.HotAt = Day; } else if (n.HotAt == 0) n.HotAt = Day; else if (Day - n.HotAt > 38) n.Hot = 0; if (n.Hot >= 4) due.Add(n);
            }
            if (due.Count == 0) return; foreach (var n in due.OrderByDescending(n => n.PlanFactor * n.Legs.Sum(l => l.E.TotalCars)).Take(3)) { n.Hot = 0; Net.SetControl(n, RoadNetwork.AutoLights); } Net.Commit();
        }

        var late = new List<RoadNode>(); float h = Hour; var plan = new Dictionary<RoadNode, (float cycle, float green, float left0, float left1)>();
        foreach (var n in Net.Nodes.Values)
        {
            if (n.Control != NodeControl.Signals || n.Legs.Length > 16) continue; Coming(n); plan[n] = SignalPhase.Plan(n, _sq);
        }
        // Along every main road: one common round, each junction starting as much later as the drive from the one before takes, in the direction that carries more.
        var done = new HashSet<RoadNode>(); foreach (var first in plan.Keys.OrderByDescending(n => n.Legs.Max(l => l.E.TotalCars)))
        {
            if (!done.Add(first)) continue; var chain = new LinkedList<(RoadNode n, float at)>(); chain.AddFirst((first, 0f)); float flow = 0; int main = 0; for (int i = 1; i < first.Legs.Length; i++) if (first.Legs[i].E.T.Rank > first.Legs[main].E.T.Rank || first.Legs[i].E.T.Rank == first.Legs[main].E.T.Rank && first.Legs[i].E.TotalCars > first.Legs[main].E.TotalCars) main = i;
            foreach (int way in new[] { 1, -1 })
            {
                var n = first; float at = 0; var dir = first.Legs[main].Dir(0) * way; for (int guard = 0; guard < 40; guard++)
                {
                    // On to the next lights, straight ahead over whatever lies between.
                    int next = -1; float best = 0.85f; for (int i = 0; i < n.Legs.Length; i++) { float d = n.Legs[i].Dir(0).Dot(dir); if (d > best) { best = d; next = i; } } if (next < 0) break; var l = n.Legs[next]; var o = l.E.Other(n); at += way * l.E.Length / (l.E.T.SpeedKmh / 3.6f * 0.82f); flow += (l.AtStart ? 1 : -1) * way * (Junctions.Flow(l.E, 0, h) - Junctions.Flow(l.E, 1, h)); dir = l.AtStart ? l.E.C.Dir(l.E.Length) : -l.E.C.Dir(0); n = o; if (!plan.ContainsKey(n)) { if (n.Legs.Length < 2 || MathF.Abs(at) > 90) break; continue; } if (!done.Add(n)) break; if (way > 0) chain.AddLast((n, at)); else chain.AddFirst((n, at));
                }
            }
            float round = chain.Max(c => plan[c.n].cycle), sign = flow >= 0 ? -1 : 1; foreach (var (n, at) in chain) { var q = plan[n]; if (round > q.cycle && (SignalPhase.Splits(n, 0) || SignalPhase.Splits(n, 1))) { Coming(n); q = SignalPhase.Plan(n, _sq, round); } Apply(n, chain.Count > 1 ? round : q.cycle, q.green, q.left0, q.left1, chain.Count > 1 ? Mathf.PosMod(sign * at + first.Id * 7.31f, round) : n.Id * 7.31f % q.cycle); }
        }
        if (late.Count > 0) SignalsRetimed?.Invoke(late); if (!Guest) Warrants();
        void Coming(RoadNode n) { for (int i = 0; i < n.Legs.Length; i++) { var l = n.Legs[i]; _sq[i] = !l.CanArrive ? 0 : Math.Max(Junctions.Flow(l.E, l.Way, h + 0.3f), l.E.Inflow[l.Way]) + l.E.Queue[l.Way] * 2; } }
        void Apply(RoadNode n, float cycle, float green, float l0, float l1, float offset)
        {
            float off = MathF.Abs(Mathf.PosMod(n.Offset - offset + cycle / 2, cycle) - cycle / 2); if (MathF.Abs(n.Cycle - cycle) < 5 && MathF.Abs(n.Green - green) < 0.06f && MathF.Abs(n.Left0 - l0) < 3 && MathF.Abs(n.Left1 - l1) < 3 && off < 4 && n.GreenWant != 0) return;
            n.Cycle = cycle; n.Green = green; n.Left0 = l0; n.Left1 = l1; n.Offset = offset; n.GreenWant = green; late.Add(n);
        }
    }
}
