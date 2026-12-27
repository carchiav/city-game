using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// Green waves. Lights along one road share a round, and each begins so much later than the one before that cars let go there find it green. Both directions count, each by the traffic it carries: the busier one gets its
/// wave, and within what that leaves open the other one waits as little as possible. How long people wait at a light follows from the same plan and goes into the times of the routes: a long green and a wave draw traffic, a
/// short green at a busy road puts it off.
/// </summary>
public sealed partial class City
{
    /// <summary>For tests only: waves as up to 6.1.2, for the busier direction alone and for cars slower than ours; and every light costs the same nine seconds.</summary>
    public static bool OldWaves;
    /// <summary>What a light does at some hour. For each arm: the light before it that its traffic comes from, which arm that was there, and the seconds between the two.</summary>
    internal sealed class LightPlan { public LightRound Round; public float Offset; public (RoadNode n, int leg, float drive)[] From; }

    // Cars drive at 0.96 of the limit on average; whoever had to stop needs a little longer to get going.
    const float WavePace = 0.94f, GetGoing = 2; /// <summary>Seconds of drive from the busiest light that a wave reaches at most: a long road falls into several, or one big junction would give every small light its long round.</summary>
    internal static float WaveReach = 90;
    /// <summary>Seconds that somebody waits who got through the last light during its green, on average, a stop counting a little more than its seconds. Most cars leave early in the green, when the queue goes.</summary>
    static float AfterLast((float at, float len) dep, float offDep, (float at, float len) arr, float offArr, float round, float drive, float stop)
    {
        float sum = 0, all = 0; for (int i = 0; i < 8; i++) { float k = (i + 0.5f) / 8, w = 1.4f - 0.8f * k, x = Mathf.PosMod(dep.at - offDep + dep.len * k + drive + GetGoing * (1 - k) + offArr - arr.at, round); all += w; if (x > arr.len + 1) sum += w * (round - x + stop); } return sum / all;
    }

    /// <summary>The rounds of all lights for the traffic of an hour, and when each begins. Now: also counts who stands there at the moment and stays close to what the lights do already, so that they don't jump about.</summary>
    internal Dictionary<RoadNode, LightPlan> InStep(float h, bool now)
    {
        var plan = new Dictionary<RoadNode, (float cycle, float green, float left0, float left1)>(); var r = new Dictionary<RoadNode, LightPlan>();
        void Coming(RoadNode n, float[] q) { for (int i = 0; i < n.Legs.Length; i++) { var l = n.Legs[i]; q[i] = !l.CanArrive ? 0 : now ? Math.Max(Junctions.Flow(l.E, l.Way, h + 0.3f), l.E.Inflow[l.Way]) + l.E.Queue[l.Way] * 2 : Junctions.Flow(l.E, l.Way, h); } }
        foreach (var n in Net.Nodes.Values) if (n.Control == NodeControl.Signals && n.Legs.Length <= 16) { var q = new float[16]; Coming(n, q); plan[n] = SignalPhase.Plan(n, q); r[n] = new LightPlan { From = new (RoadNode, int, float)[n.Legs.Length] }; }
        var roads = new List<(List<(RoadNode n, Vector2 dir, int before, float drive, float on, float back)> chain, float flow)>();
        var done = new HashSet<RoadNode>(); foreach (var first in plan.Keys.OrderByDescending(n => n.Legs.Max(l => l.E.TotalCars)).ThenBy(n => n.Id))
        {
            if (!done.Add(first)) continue; int main = 0; for (int i = 1; i < first.Legs.Length; i++) if (first.Legs[i].E.T.Rank > first.Legs[main].E.T.Rank || first.Legs[i].E.T.Rank == first.Legs[main].E.T.Rank && first.Legs[i].E.TotalCars > first.Legs[main].E.TotalCars) main = i;
            // The lights along its main road, both ways from the busiest. dir: the way the road runs there; drive, on and back: from the one before (nearer to the busiest), and the traffic away from it and towards it.
            var chain = new List<(RoadNode n, Vector2 dir, int before, float drive, float on, float back)> { (first, first.Legs[main].Dir(0), -1, 0, 0, 0) }; float flow = 0;
            foreach (int way in new[] { 1, -1 })
            {
                var n = first; float at = 0, since = 0; int before = 0; var dir = first.Legs[main].Dir(0) * way; for (int guard = 0; guard < 40; guard++)
                {
                    // On to the next lights, straight ahead over whatever lies between.
                    int next = -1; float best = 0.85f; for (int i = 0; i < n.Legs.Length; i++) { float d = n.Legs[i].Dir(0).Dot(dir); if (d > best) { best = d; next = i; } } if (next < 0) break;
                    var l = n.Legs[next]; var o = l.E.Other(n); float t = l.E.Length / (l.E.T.SpeedKmh / 3.6f * (OldWaves ? 0.82f : WavePace)), on = Junctions.Flow(l.E, l.AtStart ? 0 : 1, h), back = Junctions.Flow(l.E, l.AtStart ? 1 : 0, h); at += t; since += t; flow += way * (on - back); dir = l.AtStart ? l.E.C.Dir(l.E.Length) : -l.E.C.Dir(0); n = o;
                    if (!plan.ContainsKey(n)) { if (n.Legs.Length < 2 || at > WaveReach || since > 90) break; continue; } if (!done.Add(n)) break; chain.Add((n, dir * way, before, since, on, back)); before = chain.Count - 1; since = 0;
                }
            }
            roads.Add((chain, flow));
        }
        // Every light belongs to one road only, so the roads can be worked out side by side.
        Fast.InParts(roads.Count, (_, from, to) => { for (int k = from; k < to; k++) Along(roads[k].chain, roads[k].flow); }); return r;

        void Along(List<(RoadNode n, Vector2 dir, int before, float drive, float on, float back)> chain, float flow)
        {
            var q = new float[16]; var first = chain[0].n; float round = chain.Max(c => plan[c.n].cycle), has = first.Cycle; bool step = chain.Count > 1; if (now && !OldWaves && has >= round && has < round + 6) round = has; /* a little longer than needed is fine */
            foreach (var (n, _, _, _, _, _) in chain) { var p = plan[n]; if (round > p.cycle && (SignalPhase.Splits(n, 0) || SignalPhase.Splits(n, 1))) { Coming(n, q); p = SignalPhase.Plan(n, q, round); } r[n].Round = new(round, p.green, p.left0, p.left1); }
            r[first].Offset = now && !OldWaves && first.Cycle == round ? first.Offset : Mathf.PosMod(first.Id * 7.31f, round);
            // Which arm people come from who drive along the road, or against it.
            static int Arm(RoadNode n, Vector2 dir) { int a = -1; float best = 0.7f; for (int i = 0; i < n.Legs.Length; i++) if (n.Legs[i].CanArrive && -n.Legs[i].Dir(0).Dot(dir) is var d && d > best) { best = d; a = i; } return a; }
            for (int i = 1; i < chain.Count; i++)
            {
                var (n, dir, before, drive, on, back) = chain[i]; var p = chain[before]; float way = before == 0 && dir.Dot(first.P.DirectionTo(n.P)) < 0 || before > 0 && dir.Dot(p.n.P.DirectionTo(n.P)) < 0 ? -1 : 1; int a0 = Arm(p.n, p.dir * way), a1 = Arm(n, dir * way), b0 = Arm(n, -dir * way), b1 = Arm(p.n, -p.dir * way);
                var me = r[n]; var it = r[p.n]; if (a0 >= 0 && a1 >= 0) me.From[a1] = (p.n, a0, drive); if (b0 >= 0 && b1 >= 0) it.From[b1] = (n, b0, drive);
                if (OldWaves) { float at = 0; for (int k = i; k > 0; k = chain[k].before) at += chain[k].drive; me.Offset = Mathf.PosMod((flow >= 0 ? -1 : 1) * way * at + first.Id * 7.31f, round); continue; }
                (float, float) Win(RoadNode x, int leg) => leg < 0 ? default : SignalPhase.Window(x, leg, r[x].Round); var (wa0, wa1, wb0, wb1) = (Win(p.n, a0), Win(n, a1), Win(n, b0), Win(p.n, b1)); bool A = a0 >= 0 && a1 >= 0, B = b0 >= 0 && b1 >= 0;
                float to = (on + 9) * (on + 9), fro = (back + 9) * (back + 9); to /= to + fro; /* the busier direction counts more than its share: it is the one that gets the wave */ float Cost(float off) => (A ? to * AfterLast(wa0, it.Offset, wa1, off, round, drive, 5) : 0) + (B ? (1 - to) * AfterLast(wb0, off, wb1, it.Offset, round, drive, 5) : 0);
                float best = float.MaxValue; void Try(float off) { float c = Cost(off); if (c < best - 0.01f) { best = c; me.Offset = off; } } for (float off = 0; off < round; off += 4) Try(off); float mid = me.Offset; for (int d = -3; d <= 3; d++) if (d != 0) Try(Mathf.PosMod(mid + d, round)); if (now && n.Cycle == round && Cost(n.Offset) < best * 1.05f + 0.5f) me.Offset = n.Offset;
            }
            if (!step) r[first].Offset = first.Id * 7.31f % round;
        }
    }

    Dictionary<RoadNode, float[]> _redA, _redP; /// <summary>Seconds of red that people wait for at each arm of each light at this hour, with nobody in front of them. Part of the traffic comes in a group from the light before.</summary>
    internal Dictionary<RoadNode, float[]> RedWaits(float h)
    {
        RoadEdge.AtHour = RushLane.Rush(h) ? (sbyte)1 : (sbyte)2; var plan = InStep(h, false); RoadEdge.AtHour = 0; var r = new Dictionary<RoadNode, float[]>(plan.Count); foreach (var (n, p) in plan)
        {
            var w = r[n] = new float[n.Legs.Length]; float round = p.Round.Cycle; for (int i = 0; i < w.Length; i++)
            {
                if (!n.Legs[i].CanArrive) continue; var win = SignalPhase.Window(n, i, p.Round); float red = Math.Max(0, round - win.len - 1); w[i] = red * red / (2 * round); /* whoever comes at any time */
                if (p.From[i].n is { } b) { float group = 0.75f * MathF.Exp(-p.From[i].drive / 80); w[i] = Mathf.Lerp(w[i], AfterLast(SignalPhase.Window(b, p.From[i].leg, plan[b].Round), plan[b].Offset, win, p.Offset, round, p.From[i].drive, 0), group); }
            }
        }
        return r;
    }
}