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
/// </summary>
public static class SignalPhase
{
    public const float Yellow = 3f, Red = 1f, ArrowEnd = 1.5f;
    /// <summary>Seconds of real time driving the lights; pushed to the shaders as signal_time.</summary>
    public static float Time;
    /// <summary>Seconds of green to share out in each round.</summary>
    public static float Greens(RoadNode n) => n.Cycle - n.Left0 - n.Left1 - 2 * (Yellow + Red);
    public static float GreenOf(RoadNode n, int group) => Greens(n) * (group == 0 ? n.Green : 1 - n.Green);
    static float Start(RoadNode n, int group) => group == 0 ? n.Left0 : n.Left0 + GreenOf(n, 0) + Yellow + Red + n.Left1;

    public static int Group(RoadNode n, int leg)
    {
        // Arms that face each other share a green. The busiest road type defines group 0.
        int main = 0; for (int i = 1; i < n.Legs.Length; i++) if (n.Legs[i].E.T.Rank > n.Legs[main].E.T.Rank) main = i;
        return MathF.Abs(MathF.Cos(n.Legs[leg].Angle - n.Legs[main].Angle)) > 0.7f ? 0 : 1;
    }
    static float At(RoadNode n) => Mathf.PosMod(Time + n.Offset, n.Cycle);
    /// <summary>What traffic going straight on or right sees: 0 green, 1 yellow, 2 red.</summary>
    public static int State(RoadNode n, int leg) { int g = Group(n, leg); float t = At(n) - Start(n, g), len = GreenOf(n, g); return t < 0 ? 2 : t < len ? 0 : t < len + Yellow ? 1 : 2; }
    /// <summary>Whether cars turning left have the junction to themselves now: 0 arrow, 1 the arrow is about to go, 2 none.</summary>
    public static int Arrow(RoadNode n, int leg) { int g = Group(n, leg); float len = g == 0 ? n.Left0 : n.Left1; if (len <= 0) return 2; float t = At(n) - Start(n, g) + len; return t < 0 || t >= len ? 2 : t < len - ArrowEnd ? 0 : 1; }
    /// <summary>Seconds until this arm next gets a green or an arrow.</summary>
    public static float UntilGreen(RoadNode n, int leg) { int g = Group(n, leg); float s = Start(n, g) - (g == 0 ? n.Left0 : n.Left1); return Mathf.PosMod(s - At(n), n.Cycle); }

    /// <summary>The best round for this much traffic (vehicles an hour in town scale, arriving at each arm).</summary>
    public static (float cycle, float green, float left0, float left1) Plan(RoadNode n, float[] q)
    {
        float y0 = 0.02f, y1 = 0.02f, a0 = 0, a1 = 0; int k = Math.Min(16, n.Legs.Length); for (int i = 0; i < k; i++)
        {
            var l = n.Legs[i]; if (!l.CanArrive) continue; int g = Group(n, i); float left = Junctions.LeftShare(n, i, out float opp, q), lanes = Math.Max(1, l.E.CarLanes(l.Way)), turn = q[i] * left * Junctions.Real, against = opp * Junctions.Real; int olanes = 1; for (int j = 0; j < k; j++) if (j != i && n.Legs[j].CanArrive && Group(n, j) == g) olanes = Math.Max(olanes, n.Legs[j].E.CarLanes(n.Legs[j].Way));
            // The usual rule: an arrow once enough cars turn left against enough cars coming the other way.
            float need = turn > 70 && turn * against / olanes > 42000 ? Math.Clamp(turn / 3600 * 60 * 2.1f + 3, 6, 15) : 0; float y = q[i] / (Junctions.Sat * Lanes.AtLine(l.E, l.Way)); if (g == 0) { y0 = Math.Max(y0, y); a0 = Math.Max(a0, need); } else { y1 = Math.Max(y1, y); a1 = Math.Max(a1, need); }
        }
        float lost = 2 * (Yellow + Red) + a0 + a1, sum = Math.Min(0.88f, y0 + y1), cycle = Math.Clamp((1.4f * lost + 5) / (1 - sum), 34, 100); cycle = MathF.Round(Math.Max(cycle, lost + 16) / 2) * 2; float want = y0 + y1 < 0.10f ? 0.5f : Math.Clamp(y0 / (y0 + y1), 0.22f, 0.78f); float green = cycle - lost, low = 6 / green; return (cycle, Math.Clamp(want, low, 1 - low), MathF.Round(a0), MathF.Round(a1));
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
            if (n.Control != NodeControl.Signals || n.Legs.Length > 16) continue; for (int i = 0; i < n.Legs.Length; i++) { var l = n.Legs[i]; _sq[i] = !l.CanArrive ? 0 : Math.Max(Junctions.Flow(l.E, l.Way, h + 0.3f), l.E.Inflow[l.Way]) + l.E.Queue[l.Way] * 2; } plan[n] = SignalPhase.Plan(n, _sq);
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
            float round = chain.Max(c => plan[c.n].cycle), sign = flow >= 0 ? -1 : 1; foreach (var (n, at) in chain) { var q = plan[n]; Apply(n, chain.Count > 1 ? round : q.cycle, q.green, q.left0, q.left1, chain.Count > 1 ? Mathf.PosMod(sign * at + first.Id * 7.31f, round) : n.Id * 7.31f % q.cycle); }
        }
        if (late.Count > 0) SignalsRetimed?.Invoke(late); Warrants();
        void Apply(RoadNode n, float cycle, float green, float l0, float l1, float offset)
        {
            float off = MathF.Abs(Mathf.PosMod(n.Offset - offset + cycle / 2, cycle) - cycle / 2); if (MathF.Abs(n.Cycle - cycle) < 5 && MathF.Abs(n.Green - green) < 0.06f && MathF.Abs(n.Left0 - l0) < 3 && MathF.Abs(n.Left1 - l1) < 3 && off < 4 && n.GreenWant != 0) return;
            n.Cycle = cycle; n.Green = green; n.Left0 = l0; n.Left1 = l1; n.Offset = offset; n.GreenWant = green; late.Add(n);
        }
    }
}
