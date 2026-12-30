using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

public sealed partial class RoadPlan
{
    /// <summary>What this road goes over by itself (Hop.cs): where along it, the road or track below, and from where to where it is up there.</summary>
    public readonly List<(float s, RoadEdge e, float from, float to)> Hops = new();
    /// <summary>How many metres are missing for the way up (Back) or down (Ahead), so the tool can offer a start or an end that has them. 0 where nothing is.</summary>
    public float Back, Ahead;
    /// <summary>Freeways that this street crosses at the same height: their traffic will have to stop at lights.</summary>
    public IEnumerable<RoadEdge> Stops() => Type.Fast || Type.IsPath || Type.IsRail ? Enumerable.Empty<RoadEdge>() : Cross.Where(c => !c.Over && c.S > 1 && c.S < Length - 1).SelectMany(c => c.Node != null ? c.Node.Edges : new List<RoadEdge> { c.E }).Where(e => e.T.TakesMergeLane).GroupBy(e => e.Name).Select(g => g.First());
}

/// <summary>
/// Bridges by themselves. Where a street and a freeway cross (or two freeways, a foot path and a freeway, a freeway and tracks) the road in hand climbs in time, passes over and comes down again.
/// Only the road tool asks for that; roads from layouts, maps and tests come with heights of their own or cross on the level, as they always did.
/// </summary>
public sealed partial class RoadPlanner
{
    /// <summary>Whether roads go over freeways by themselves.</summary>
    public bool Hop;
    /// <summary>The free height under such a bridge: a little more than the least there has to be.</summary>
    const float HopRoom = ClearHeight + 0.6f;
    /// <summary>The height the road needs at each point to pass over what is below, -1e9 where nothing is, and the line it would have without that.</summary>
    float[] _need, _flat;

    /// <summary>Whether this pair of roads never meets at the same height in the middle of both.</summary>
    static bool Apart(RoadType a, RoadType b, bool tracks) => tracks ? a.Fast || b.Fast : !a.IsRail && !b.IsRail && (a.Fast || b.Fast) && !(a.IsRamp && b.IsRamp);
    /// <summary>A junction with streets is there already, or the bare end of a ramp that waits for one: a street that comes through is meant to join it.</summary>
    static bool Joint(RoadEdge e, float s, RoadType t) { if (t.Fast || t.IsPath) return false; foreach (var (n, d) in new[] { (e.A, s), (e.B, e.Length - s) }) if (d < 8 && (n.Edges.Count == 1 || n.Edges.Any(x => !x.T.Fast && !x.T.IsPath))) return true; return false; }

    /// <summary>Finds what has to be passed over, and lifts the line there. held: points whose height is given.</summary>
    void FindHops(RoadPlan plan)
    {
        _need = null; _flat = null; plan.Hops.Clear(); if (!Hop || plan.Exact || plan.Type.IsSubway) return; int n = plan.Y.Length; float ds = plan.Length / (n - 1), s0 = 0; var t = plan.Type; var hits = new List<(float sa, float sb)>(); var need = new float[n]; Array.Fill(need, -1e9f);
        foreach (var c in plan.Pieces)
        {
            foreach (bool tracks in new[] { false, true }) if ((tracks ? Other : _net) is { } net) foreach (var e in net.EdgesIn(c.Bounds(2)))
            {
                if (e.T.IsSubway || !tracks && !Counts(e) || !Apart(t, e.T, tracks)) continue; hits.Clear(); Curve2.Intersect(c, e.C, hits); foreach (var (sa, sb) in hits)
                {
                    float s = s0 + sa, cos = MathF.Abs(c.Dir(sa).Dot(e.C.Dir(sb))); if (s < 1 || s > plan.Length - 1 || cos > 0.92f || !tracks && (Trimmed(plan, e, sb) || Joint(e, sb, t))) continue;
                    // Far enough above or below by itself: a valley, a freeway on a bridge, or a height that the player chose.
                    float room = !tracks ? HopRoom : (t.IsRail ? 5.4f : 6.4f) + 0.4f, dy = plan.HeightAt(s) - e.HeightAt(sb); if (dy > room - 0.3f || dy < -(tracks ? 6.4f : ClearHeight)) continue;
                    float wide = t.Half + e.T.Half + 0.5f, reach = wide / MathF.Sqrt(1 - cos * cos) + ds; int i0 = Math.Max(1, (int)((s - reach) / ds)), i1 = Math.Min(n - 2, (int)((s + reach) / ds) + 1); if (i0 > i1) continue; var below = new[] { e }.Concat(e.A.Edges).Concat(e.B.Edges).Where(x => x == e || Apart(t, x.T, tracks)).Distinct().ToList();
                    for (int i = i0; i <= i1; i++) { var p = plan.At(i * ds, out _); foreach (var x in below) { float q = x.C.Closest(p, out float d); if (d <= t.Half + x.T.Half + 0.5f || MathF.Abs(i * ds - s) < ds) need[i] = Math.Max(need[i], x.HeightAt(q) + room); } }
                    plan.Hops.Add((s, e, i0 * ds, i1 * ds));
                }
            }
            s0 += c.Length;
        }
        if (plan.Hops.Count == 0) return; plan.Hops.Sort((a, b) => a.s.CompareTo(b.s)); _need = need; _flat = (float[])plan.Y.Clone(); Rise(plan, plan.Y, null);
    }

    /// <summary>Lifts a line over what is below: up in a soft curve, level above it, and down again. As gently as there is room for between the points whose height is given (both ends are).</summary>
    void Rise(RoadPlan plan, float[] y, bool[] held)
    {
        if (_need == null) return; int n = y.Length; float ds = plan.Length / (n - 1), g = plan.Type.MaxGrade; var flat = (float[])y.Clone(); bool Held(int i) => i <= 0 || i >= n - 1 || held != null && held[i]; plan.Back = plan.Ahead = 0; string who = null;
        // Two carriageways close together are passed in one go.
        var top = (float[])_need.Clone(); int last = -1; for (int i = 0; i < n; i++) { if (top[i] < -1e8f) continue; if (last >= 0 && i - last > 1 && (i - last) * ds < 100 && !Enumerable.Range(last, i - last).Any(Held)) for (int k = last + 1; k < i; k++) top[k] = Mathf.Lerp(top[last], top[i], (k - last) / (float)(i - last)); last = i; }
        for (int a = 0; a < n; a++)
        {
            if (top[a] < -1e8f) continue; int b = a; while (b + 1 < n && top[b + 1] > -1e8f) b++; for (int i = a; i <= b; i++) if (!Held(i)) y[i] = Math.Max(y[i], top[i]);
            foreach (int way in new[] { -1, 1 })
            {
                int from = way < 0 ? a : b, stop = from; while (!Held(stop)) stop += way; float room = Math.Abs(stop - from) * ds, up = top[from]; if (up <= flat[from] + 0.05f) continue; float[] best = null; int k1 = Math.Abs(stop - from);
                float steepest = g * 0.93f; float High(int i, float len, float f) => Mathf.Lerp(up, flat[i], Ease(Math.Abs(i - from) * ds / len, f));
                foreach (var (len, f) in Ways(up - flat[Math.Clamp(from + way * (int)(80 / ds), 0, n - 1)], room))
                {
                    var l = new float[k1 + 1]; float most = 0; for (int k = 0; k <= k1; k++) { l[k] = High(from + way * k, len, f); if (k > 0) most = Math.Max(most, MathF.Abs(l[k] - l[k - 1]) / ds); } if (best == null || most < steepest) best = l; if (most < steepest) break; if (len >= room) { best = l; break; }
                }
                for (int k = 1; best != null && k <= k1; k++) if (!Held(from + way * k)) y[from + way * k] = Math.Max(y[from + way * k], best[k]);
                float rise = up - flat[stop], lacks = MathF.Abs(rise) / (g * 0.93f * 0.88f) - room; if (rise > 0 && lacks > 0.5f) { who ??= plan.Hops.OrderBy(h => MathF.Abs(h.s - from * ds)).First().e is var e && e.T.IsRail ? "the tracks" : e.Name ?? "the highway"; lacks = MathF.Ceiling((lacks + 1) / 2) * 2; if (stop == 0) plan.Back = Math.Max(plan.Back, lacks); else if (stop == n - 1) plan.Ahead = Math.Max(plan.Ahead, lacks); else plan.Error ??= $"No room for a bridge over {who}: the next junction is too close"; }
            }
            a = b;
        }
        if (plan.Back > 0) plan.Error ??= $"No room to climb over {who}. Start {Units.Len(plan.Back)} further back"; else if (plan.Ahead > 0) plan.Error ??= $"No room to come down after {who}. Draw {Units.Len(plan.Ahead)} further";
        for (int i = 0; i < n; i++) if (_need[i] > -1e8f && _lb != null) _lb[i] = Math.Max(_lb[i], _need[i]);

        IEnumerable<(float len, float f)> Ways(float rise, float room)
        {
            rise = Math.Max(1, rise); foreach (float share in new[] { 0.62f, 0.75f, 0.9f }) foreach (float f in new[] { 0.4f, 0.25f }) { float len = rise / (g * share * (1 - f)); if (len < room) yield return (len, f); } for (float len = rise / (g * 0.6f); len < room; len *= 1.25f) yield return (len, 0.3f); yield return (Math.Max(ds, room), 0.12f);
        }
    }
    /// <summary>From 0 to 1 in a line with rounded ends: f is the share of the way that each of the two curves takes.</summary>
    static float Ease(float x, float f) { if (x <= 0) return 0; if (x >= 1) return 1; float v = 1 / (1 - f); return x < f ? v * x * x / (2 * f) : x > 1 - f ? 1 - v * (1 - x) * (1 - x) / (2 * f) : v * (x - f / 2); }
}
