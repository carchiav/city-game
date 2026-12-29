using System;
using Godot;

namespace CityGame;

/// <summary>
/// How much a junction can take. Every arm gets a capacity from its lanes, its share of the green or the gaps it can use, the
/// left turns that hold others up and the turn lanes that don't. Traffic over capacity is the "how full" factor: at 1 the arm
/// is full, at 1.1 a queue grows with every cycle, and once it reaches back to the junction before, that one loses capacity too.
/// Numbers are vehicles an hour in town scale, where one lane passes 755 an hour on a full green.
/// </summary>
public static class Junctions
{
    public const float Sat = 755; /// <summary>Real vehicles for each counted one, and so how many cars the streets show.</summary>
    public const float Real = 2.4f; /// <summary>Metres of lane per waiting car.</summary>
    public const float Room = 7.2f;

    /// <summary>Vehicles in traffic for each trip the routes count: errands, visits and deliveries that nobody lists one by one. The routes, the hourly queues and the cars on screen all use it, so they agree.</summary>
    public static float Bustle = 3;

    // What share of a day's trips is under way in each hour: out to work, home from work, everything else, lorries.
    public static readonly float[] Out = Norm(.4f, .3f, .3f, .5f, 1.4f, 3.6f, 9.5f, 19.5f, 21.5f, 11.5f, 5, 3.6f, 4, 4.4f, 4.2f, 3, 2, 1.6f, 1.1f, .9f, .8f, .8f, .7f, .5f);
    public static readonly float[] Home = Norm(1, .6f, .4f, .3f, .3f, .4f, 1, 1.3f, 1.1f, 1.2f, 1.6f, 2.6f, 5, 4.6f, 5.2f, 9.5f, 17, 20, 12, 6, 3.6f, 3, 2.2f, 1.5f);
    public static readonly float[] Other = Norm(.6f, .4f, .3f, .3f, .4f, .8f, 2, 4.6f, 6, 5, 5.5f, 6.5f, 7.5f, 7, 7, 8, 8.5f, 8.5f, 7.5f, 6, 4, 2.6f, 1.6f, 1);
    public static readonly float[] Lorry = Norm(1.2f, 1, 1, 1.2f, 2, 3.6f, 5.5f, 7, 7.6f, 8, 8, 7.8f, 7.2f, 7, 7, 6.4f, 5, 3.8f, 3, 2.4f, 2, 1.8f, 1.6f, 1.4f);
    static float[] Norm(params float[] a) { float s = 0; foreach (float x in a) s += x; for (int i = 0; i < a.Length; i++) a[i] /= s; return a; }
    /// <summary>Share an hour at any moment, smooth between the hours.</summary>
    public static float At(float[] a, float hour) { hour = Mathf.PosMod(hour - 0.5f, 24); int i = (int)hour; return Mathf.Lerp(a[i % 24], a[(i + 1) % 24], hour - i); }
    public const int Am = 8, Pm = 17; // the hours that decide which way people drive

    /// <summary>Vehicles an hour along a road in one direction at this hour. Lorries count double.</summary>
    public static float Flow(RoadEdge e, int way, float hour) => Bustle * (e.Why[way] * At(Out, hour) + e.Why[2 + way] * At(Home, hour) + e.Why[4 + way] * At(Other, hour) + e.Trucks[way] * 2 * At(Lorry, hour));

    /// <summary>Real vehicles a day for so many counted trips: the numbers a player reads count the same traffic for the day and for the hour.</summary>
    public static float Daily(float counted) => counted * Bustle * Real;
    /// <summary>Real vehicles on a road at this hour, both directions, each truck as one.</summary>
    public static float Hourly(RoadEdge e, float hour) => (Flow(e, 0, hour) + Flow(e, 1, hour) - Bustle * (e.Trucks[0] + e.Trucks[1]) * At(Lorry, hour)) * Real;
    /// <summary>Real vehicles an hour that a road takes in one direction where no junction holds them up.</summary>
    public static float Most(RoadType t) => Sat * Real * Math.Max(1, t.Fwd) * (t.Fast ? 1 : 0.9f);

    /// <summary>For tests only: ramps take in whatever wants to use them, as before 4.5.</summary>
    public static bool OldExits;
    /// <summary>Vehicles an hour that get into a ramp where it leaves a freeway: its own lanes, less what is always lost where several lanes feed fewer.</summary>
    public static float Entry(RoadEdge ramp) => Sat * 0.95f * Math.Max(1, ramp.CarLanes(0));
    /// <summary>Whether a ramp leaves the freeway that arrives on this arm while the freeway goes on: whoever waits for the ramp then stands in a lane of their own, and the rest drive past. Where a freeway parts into nothing but ramps (Forked), or lights and signs hold it up, the arm is one queue as everywhere else.</summary>
    public static bool Exits(RoadNode n, int i)
    {
        var L = n.Legs; if (OldExits || L.Length < 3 || !L[i].CanArrive || !L[i].E.T.TakesMergeLane || L[i].E.CarLanes(L[i].Way) < 2) return false; if (n.Control != NodeControl.None && !(n.Control == NodeControl.RightOnly && (i == n.MainA || i == n.MainB))) return false;
        bool ramp = false, on = false; for (int j = 0; j < L.Length; j++) if (j != i && L[j].CanLeave && n.May(i, j)) { if (L[j].E.T.IsRamp) ramp = true; else on = true; } return ramp && on;
    }
    /// <summary>Whether this piece of a ramp is the one that leaves a freeway.</summary>
    public static bool OffFreeway(RoadEdge ramp)
    {
        if (!ramp.T.IsRamp) return false; var n = ramp.A; int to = Array.FindIndex(n.Legs, l => l.E == ramp && l.AtStart); if (to < 0) return false; for (int i = 0; i < n.Legs.Length; i++) if (i != to && Exits(n, i) && n.May(i, to)) return true; return false;
    }

    /// <summary>Capacity of each arriving arm, given what arrives on every arm (vehicles an hour).</summary>
    public static void Capacity(RoadNode n, float[] q, float[] cap, bool plan = false)
    {
        var L = n.Legs; int k = L.Length; float shut = 0; var (cycle, green, left0, left1) = plan && n.Control == NodeControl.Signals && k > 2 ? SignalPhase.Plan(n, q) : (n.Cycle, n.Green, n.Left0, n.Left1); float greens = cycle - left0 - left1 - 2 * (SignalPhase.Yellow + SignalPhase.Red);
        for (int i = 0; i < k; i++)
        {
            cap[i] = 0; if (!L[i].CanArrive) continue; var e = L[i].E; int w = L[i].Way, lanes = Math.Max(1, e.CarLanes(w)); bool pocket = Lanes.Pocket(e, w); shut = e.Crash > 0 ? 0.45f : 1;
            if (k < 3 || n.Shape != JunctionShape.Junction && n.Shape != JunctionShape.Merge) { if (k == 2 && L[1 - i].CanLeave && L[1 - i].E.CarLanes(1 - L[1 - i].Way) is > 0 and var on && on < lanes) shut *= on * 0.95f / lanes; /* fewer lanes go on than arrive: they take turns, and the rest wait */ cap[i] = Sat * lanes * shut; continue; }
            float left = LeftShare(n, i, out float opp, q); bool hand = n.Linked(i); // lanes joined by hand: what counts is how well the traffic spreads over them (LaneRules.Usable)
            switch (n.Control)
            {
                case NodeControl.Signals:
                {
                    // The right arrow while the arm before this one has green: cars that get through one lane in that time, what one of them in every round makes in an hour, and who turns right at all.
                    float lit = SignalPhase.RightFor(n, i, new(cycle, green, left0, left1), out uint lead), burst = lit > 0 ? (lit + 2) * Sat * Real / 3600 : 0, each = 3600 / cycle / Real, rights = lit > 0 ? RightShare(n, i, lead) : 0;
                    int grp = SignalPhase.Group(n, i); float first = grp == 0 ? left0 : left1; if (first >= 9 && SignalPhase.Splits(n, grp))
                    {
                        // Directions that take turns: nobody comes the other way, so whoever turns left goes with the rest.
                        float own = Sat * ((SignalPhase.First(n, i) ? first - SignalPhase.Yellow - SignalPhase.Red : (grp == 0 ? green : 1 - green) * greens) + 2) / cycle; cap[i] = hand ? own * LaneRules.Usable(n, i, 1, lead, burst, each / own) : pocket ? Math.Min((own * lanes + OnArrow(own, lanes, rights / Math.Max(0.05f, 1 - left), burst, each)) / Math.Max(0.05f, 1 - left), own / Math.Max(0.02f, left)) : Math.Min(own * lanes + OnArrow(own, lanes, rights, burst, each), OldShares ? 1e9f : own / Math.Max(0.02f, left) /* they all turn left from the innermost lane */); break;
                    }
                    float arrow = Sat * Math.Max(0, (grp == 0 ? left0 : left1) - 1.5f) / cycle, sneak = 2 * 3600 / cycle * 0.42f; /* two always slip through on yellow */ float g = ((grp == 0 ? green : 1 - green) * greens + 2) / cycle, gaps = Math.Clamp(1 - 0.85f * opp / (Sat * g * Math.Max(1, lanes)), 0.12f, 1);
                    if (hand) { cap[i] = Sat * g * LaneRules.Usable(n, i, Math.Min(1, gaps + (sneak + arrow) / Math.Max(1, Sat * g)), lead, burst, each / Math.Max(1, Sat * g)); break; }
                    // Turning left means waiting for a gap. Without a lane of its own, everyone behind waits as well.
                    if (pocket) { float through = (Sat * g * lanes + OnArrow(Sat * g, lanes, rights / Math.Max(0.05f, 1 - left), burst, each)) / Math.Max(0.05f, 1 - left), turn = (Sat * g * gaps + sneak + arrow) / Math.Max(0.02f, left); cap[i] = Math.Min(through, turn); }
                    else { float inner = Math.Min(1, left * lanes), slow = Sat * g / (1 + inner * (1 / gaps - 1)); cap[i] = Sat * g * (lanes - 1) + Math.Max(slow, Math.Min(Sat * g, (sneak + arrow) / Math.Max(0.05f, inner))) + arrow * 0.6f * Math.Min(1, left * lanes * 2) + OnArrow(Sat * g, lanes, rights, burst, each); if (opp <= 0 && !OldShares) cap[i] = Math.Min(cap[i], Sat * g / Math.Max(0.02f, left)); }
                    break;
                }
                case NodeControl.RightOnly:
                {
                    // The main road never stops. Everyone else needs a gap in the one stream they turn into.
                    if (e.T.Merges && LaneRules.Free(n, i)) { cap[i] = Sat * 0.95f; break; } /* a lane of its own to merge from */ if (i == n.MainA || i == n.MainB) { cap[i] = Sat * (hand ? LaneRules.Usable(n, i, 1) : lanes); break; } float by = 0; for (int j = 0; j < k; j++) if ((j == n.MainA || j == n.MainB) && L[j].CanArrive && n.Half(j, false) == n.Half(i, false)) by += q[j]; by /= 0.42f * Math.Max(1, L[n.MainA].E.T.Fwd) * 0.8f; float v = by / 3600; bool ramp = e.T.Merges; float gap = ramp ? 5.0f : 5.2f, next = ramp ? 2.0f : 3.0f; /* ramps: what the cars on screen really do with traffic on every lane (RampGap) */
                    cap[i] = 0.42f * (v < 1e-4f ? 3600 / next : 3600 * v * MathF.Exp(-v * gap) / (1 - MathF.Exp(-v * next))); break;
                }
                case NodeControl.AllStop: cap[i] = 0.42f * 520 * MathF.Pow(hand ? LaneRules.Usable(n, i, 1) : lanes, 0.6f) * (1 + 0.2f * (4 - k)); break;
                default:
                {
                    bool gives = n.Control == NodeControl.Stop ? L[i].Stop : Yields(n, i); if (gives && e.T.Merges && LaneRules.Free(n, i)) { cap[i] = Sat * 0.95f; break; } if (!gives) { cap[i] = hand ? Sat * LaneRules.Usable(n, i, 0.65f) : Sat * lanes * (pocket || e.T.Merges && opp <= 0 ? 1 : 1 - 0.35f * left); /* a ramp that bends left into the beginning of a road waits for nobody */ if (!hand && k == 3 && lanes > 1 && e.T.Merges && !e.T.IsRamp && Forked(n, i) is > 0 and var one) cap[i] = Math.Min(cap[i], Sat * Math.Max(1, lanes * 0.5f) / one); break; }
                    float against = 0; for (int j = 0; j < k; j++) if (j != i && L[j].CanArrive && !(n.Control == NodeControl.Stop ? L[j].Stop : Yields(n, j))) against += q[j]; if (e.T.Merges && Array.TrueForAll(L, l => !l.E.T.Fast || l.E.T.Merges)) against = InTheWay(n, i, q); against /= 0.42f;
                    // Entering a stream takes a gap in it: about 6.4 seconds from a stop sign, 4.4 into a roundabout.
                    float gap = n.Control == NodeControl.Stop ? 6.4f : 4.4f, next = n.Control == NodeControl.Stop ? 3.3f : 2.7f, v = against / 3600; cap[i] = 0.42f * MathF.Pow(hand ? LaneRules.Usable(n, i, 1) : lanes, 0.8f) * (v < 1e-4f ? 3600 / next : 3600 * v * MathF.Exp(-v * gap) / (1 - MathF.Exp(-v * next))) * (pocket && !hand ? 1.25f : 1);
                    break;
                }
            }
            cap[i] = Math.Max(30, cap[i] * shut);
        }
        if (k > 2 && n.Control != NodeControl.Signals) TakeTurns(n, q, cap);
    }

    /// <summary>Where only ramps run into one road and fewer lanes go on than arrive, they take turns: together they get no more through than that road takes. A ramp with little traffic leaves its share to the others.</summary>
    static void TakeTurns(RoadNode n, float[] q, float[] cap)
    {
        var L = n.Legs; int k = L.Length, to = -1, ramps = 0, lanes = 0; if (k > 16) return; for (int i = 0; i < k; i++) { if (L[i].CanLeave) { if (to >= 0 || L[i].CanArrive) return; to = i; } else if (!L[i].E.T.IsRamp) return; else { ramps++; lanes += Math.Max(1, L[i].E.CarLanes(L[i].Way)); } }
        if (to < 0 || ramps < 2) return; int on = Math.Max(1, L[to].E.CarLanes(1 - L[to].Way)); if (n.Exits.Length > 0 && LaneRules.Freeway(n)) { uint into = 0; for (int i = 0; i < k; i++) if (i != to) foreach (var q0 in LaneRules.Of(n, i)) into |= 1u << q0.Into; on = Math.Clamp(System.Numerics.BitOperations.PopCount(into), 1, on); } /* only the lanes somebody was sent into */ if (on >= lanes) return;
        Span<float> want = stackalloc float[k]; for (int i = 0; i < k; i++) want[i] = Math.Min(q[i], cap[i]);
        for (int i = 0; i < k; i++)
        {
            if (i == to) continue; float room = Sat * 0.95f * on; int left = ramps; uint done = 0; bool more = true;
            while (more) { more = false; for (int j = 0; j < k; j++) if (j != i && j != to && (done >> j & 1) == 0 && want[j] < room / left) { room -= want[j]; left--; done |= 1u << j; more = true; } }
            cap[i] = Math.Min(cap[i], room / left);
        }
    }

    /// <summary>Whether two ways through a junction meet: they end in the same arm, or one crosses the other.</summary>
    public static bool Meet(int k, int from, int to, int from2, int to2) { if (to == to2) return true; if (from == from2) return false; bool In(int x) { int a = (x - from + k) % k; return a > 0 && a < (to - from + k) % k; } return In(from2) != In(to2) && to2 != from; }
    /// <summary>What a ramp that ends in a street has to let pass: only what crosses its way or goes where it goes, and there it needs a gap in one lane, not in all.</summary>
    static float InTheWay(RoadNode n, int i, float[] q)
    {
        var L = n.Legs; int k = L.Length; bool known = n.Turn.Length == k * k; float T(int a, int b) => a == b || !L[b].CanLeave ? 0 : known ? n.Turn[a * k + b] + 0.01f : 1; float all = 0, sum = 0; for (int t = 0; t < k; t++) all += T(i, t); if (all <= 0) return 0;
        for (int t = 0; t < k; t++) { float share = T(i, t) / all; if (share <= 0) continue; for (int j = 0; j < k; j++) { if (j == i || !L[j].CanArrive || Yields(n, j)) continue; float sj = 0; for (int u = 0; u < k; u++) sj += T(j, u); if (sj <= 0) continue; for (int u = 0; u < k; u++) if (T(j, u) > 0 && Meet(k, i, t, j, u)) sum += share * q[j] * T(j, u) / sj / (u == t ? Math.Max(1, L[t].E.CarLanes(1 - L[t].Way) * 0.8f) : 1); } }
        return sum;
    }

    /// <summary>Where a highway parts into two ramps: the share of its traffic that takes the busier one, or 0 where this is no such place. Each has only its own side of the road.</summary>
    static float Forked(RoadNode n, int i)
    {
        var L = n.Legs; int k = L.Length; float all = 0, most = 0; bool known = n.Turn.Length == k * k; for (int j = 0; j < k; j++) { if (j == i) continue; if (!L[j].CanLeave || MergeLane.Fork(n, L[j].E) == 0) return 0; float t = known ? n.Turn[i * k + j] + 0.01f : 1; all += t; most = Math.Max(most, t); } return all > 0 ? most / all : 0;
    }
    /// <summary>At junctions without signs, whoever joins a ring or a highway gives way to those already on it.</summary>
    public static bool Yields(RoadNode n, int i)
    {
        var l = n.Legs[i]; if (Ring(l.E)) return false; foreach (var o in n.Legs) if (Ring(o.E)) return true;
        if (l.E.T.Kind == RoadKind.Ramp) foreach (var o in n.Legs) if (o.E != l.E && o.CanArrive && o.E.T.Rank > l.E.T.Rank) return true; if (l.E.T.Fast) return false; int top = 0; foreach (var o in n.Legs) if (o.CanArrive) top = Math.Max(top, o.E.T.Rank); return l.E.T.Rank < top;
    }
    public static bool Ring(RoadEdge e) { if (!e.T.OneWay || e.T.Fast || !e.C.IsArc || e.C.R >= 62) return false; foreach (var n in stackalloc[] { 0, 1 }) { bool on = false; foreach (var x in (n == 0 ? e.A : e.B).Edges) on |= x != e && x.T.OneWay && x.C.IsArc && x.C.C.DistanceTo(e.C.C) < 0.6f; if (!on) return false; } return true; } /* a bend in a one-way road is no roundabout: the circle has to go on at both ends */

    /// <summary>Share of an arm's traffic that turns left, and what comes the other way.</summary>
    public static float LeftShare(RoadNode n, int i, out float opposing, float[] q)
    {
        var L = n.Legs; int k = L.Length; opposing = 0; var d = -L[i].Dir(0); float left = 0, all = 0; bool known = n.Turn.Length == k * k;
        for (int j = 0; j < k; j++)
        {
            if (j == i) continue; var o = L[j].Dir(0); float c = d.Cross(o), a = d.Dot(o); if (a > 0.6f && L[j].CanArrive && q != null) opposing += q[j]; if (!L[j].CanLeave) continue; float t = known ? n.Turn[i * k + j] : 1; all += t; if (c < -0.5f) left += t;
        }
        return all > 0 ? left / all : 0;
    }

    /// <summary>For tests: a light shares its green as if whoever turns left were spread over all lanes of the road, as up to 6.1.2.</summary>
    public static bool OldShares;
    /// <summary>
    /// How many lanes of an arm its traffic can really use where nobody comes the other way while it has green. Whoever turns left does so from one lane, the turn lane or the innermost: when that is half of all
    /// the traffic on a road with four lanes, two lanes' worth of green is all it can use, and the light has to stay green long enough for that one lane.
    /// </summary>
    public static float Useful(RoadNode n, int i)
    {
        var l = n.Legs[i]; int lanes = Math.Max(1, l.E.CarLanes(l.Way)), k = n.Legs.Length; float all = lanes + (Lanes.Pocket(l.E, l.Way) ? 1 : 0); if (OldShares) return Lanes.AtLine(l.E, l.Way); if (n.Linked(i)) return Math.Clamp(LaneRules.Usable(n, i, 1), 0.5f, all); if (n.Turn.Length != k * k) return all;
        float left = LeftShare(n, i, out _, null), rest = (1 - left) / lanes; return all > lanes ? 1 / Math.Max(Math.Max(left, rest), 1 / all) : Math.Min(all, 1 / Math.Max(0.01f, left));
    }

    /// <summary>Share of an arm's traffic that goes to these arms.</summary>
    public static float RightShare(RoadNode n, int i, uint to)
    {
        var L = n.Legs; int k = L.Length; float some = 0, all = 0; bool known = n.Turn.Length == k * k; for (int j = 0; j < k; j++) { if (j == i || !L[j].CanLeave || !n.May(i, j)) continue; float t = known ? n.Turn[i * k + j] : 1; all += t; if ((to >> j & 1) != 0) some += t; } return all > 0 ? some / all : 0;
    }
    /// <summary>Cars that leave a lane while only its right arrow is lit, when this share of the lane turns right and at most "most" get through: they go one after the other until somebody stands in front who wants to go elsewhere.</summary>
    public static float Burst(float share, float most) => share <= 0 || most <= 0 ? 0 : share > 0.999f ? most : share * (1 - MathF.Pow(share, most)) / (1 - share);
    /// <summary>
    /// What a right arrow adds to an arm whose lanes each bring "own" vehicles an hour on their green. Who turns right stands in the outer lane, the others in the lanes beside it and, as far as they don't fit
    /// there, in the outer lane as well, where they hold up those behind them. Looks for the most traffic that fits.
    /// </summary>
    static float OnArrow(float own, int lanes, float right, float most, float each)
    {
        if (right <= 0 || most <= 0 || own <= 0) return 0; right = Math.Min(1, right); float low = own * lanes, high = low + most * each, had = low;
        for (int step = 0; step < 12; step++) { float all = (low + high) / 2, turn = all * right, outer = turn + Math.Max(0, all - turn - own * (lanes - 1)); if (outer <= own + Burst(turn / outer, most) * each) low = all; else high = all; } return low - had;
    }

    /// <summary>Seconds lost at the end of a road when its arm is this full through the busiest hour.</summary>
    public static float Wait(float fill, float cap, float basic)
    {
        // When it gets bad, people leave earlier or later: the worst hour stops growing as fast as the traffic does.
        if (fill > 1.05f) fill = 1.05f + (fill - 1.05f) / (1 + 0.8f * (fill - 1.05f)); const float T = 0.3f; float c = Math.Max(60, cap / 0.42f), x = fill - 1; return basic + 900 * T * (x + MathF.Sqrt(x * x + 4 * fill / (c * T))) * (fill < 1 ? fill : 1);
    }
}
