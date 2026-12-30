using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// What a road drawn with Level wants: the height it begins at (A) and the one it should have at its end (B), both in the direction it is drawn. Tied: its end meets a road, so B is meant exactly.
/// Cut: how deep the player wants to dig on purpose (PgDn past the ground). Back: the plan runs against the direction it was drawn in. Side: metres to the right (left is negative) where a second road runs
/// beside it, so hills there count too. Follow: the heights of that first road, for the second one.
/// </summary>
public sealed record LevelLine(float A, float B, bool Tied = false, float Cut = 0, bool Back = false, float Side = 0, float[] Follow = null);

/// <summary>
/// Level roads. They hold their height over dips and through low rises. Where the land comes up so far that they would end in a trench, they climb: early enough for a gentle grade, in a soft curve, up to
/// the top, and there they are level again and stay at that height. Roads they join or cross keep their own heights. The next piece carries on from the height and the grade of the one before.
/// </summary>
public sealed partial class RoadPlanner
{
    /// <summary>Land that rises this far over the road is simply cut through; from Clear on the road goes all the way up. In between it goes part of the way, so nothing jumps while you draw.</summary>
    const float Mild = 4, Clear = 9; /// <summary>Deeper than this, on top of what the player asked for, is a trench nobody wanted: the road can't be built like that.</summary>
    const float Trench = 7;
    float[] _high;

    void LevelProfile(RoadPlan plan, LevelLine line, out float[] ground)
    {
        int n = RoadNetwork.ProfileCount(plan.Length); float ds = plan.Length / (n - 1), half = plan.Type.Half * 0.7f; ground = new float[n]; _high = new float[n]; _lb = new float[n]; plan.Bridge = new bool[n];
        for (int i = 0; i < n; i++) { var p = plan.At(ds * i, out var d); var r = Curve2.RightOf(d); ground[i] = _high[i] = GroundAcross(p, r, half); if (line.Side != 0) _high[i] = Math.Max(_high[i], GroundAcross(p + r * line.Side, r, half)); _lb[i] = W.Water + 1.1f; }
        plan.Y = LevelHeights(plan, line); FindHops(plan);
    }

    /// <summary>The heights once it is known what the road meets, with bridges, digging, and what is wrong with it.</summary>
    void FitLevel(RoadPlan plan, LevelLine line, float[] ground)
    {
        var y = plan.Y = LevelHeights(plan, line); int n = y.Length; float ds = plan.Length / (n - 1); if (_need != null) { var held = new bool[n]; foreach (float at in plan.Cross.Where(c => !c.Over).Select(c => c.S).Concat(plan.Level.Select(l => l.s))) held[Math.Clamp((int)MathF.Round(at / ds), 0, n - 1)] = true; Rise(plan, y, held); }
        for (int i = 0; i < n; i++) plan.Bridge[i] = y[i] - ground[i] > 3.4f || ground[i] < W.Water - 0.4f; for (int i = 1; i < n - 1; i++) if (plan.Bridge[i - 1] && plan.Bridge[i + 1]) plan.Bridge[i] = true;
        // Where it begins or ends in a cut that is there already it may be as deep as that.
        bool deep = false; float most = 0, may = line.Cut + Trench; foreach (int i in line.Tied ? new[] { 0, n - 1 } : new[] { line.Back ? n - 1 : 0 }) may = Math.Max(may, _high[i] - y[i] + 1);
        for (int i = 0; i < n; i++) { float dig = Math.Max(ground[i], W.Water) - y[i]; deep |= dig > 22; most = Math.Max(most, _high[i] - y[i]); if (!plan.Bridge[i]) plan.Earth += ds * Math.Max(0, MathF.Abs(dig) - 1.5f); }
        if (line.Follow == null && most > may) plan.Error ??= "The hill rises too steeply to climb from here. Start further back, go around it, or press PgDn to cut through"; if (deep) plan.Error ??= "The cut would be too deep. Raise the road or go around the hill";
    }

    /// <summary>How steeply the road comes in that this one carries on from, or null where it does not carry on from the end of one.</summary>
    static float? Incoming(RoadPlan plan, bool back)
    {
        float at = back ? plan.Length : 0; plan.At(at, out var d); if (back) d = -d;
        foreach (var c in plan.Cross)
        {
            if (c.Over || MathF.Abs(c.S - at) > 1) continue;
            if (c.Node != null) { if (c.Node.Edges.Count != 1 || c.Node.Edges[0] is not { T.IsPath: false } e) return null; bool ends = e.B == c.Node; return (ends ? e.C.Dir(e.Length) : -e.C.Dir(0)).Dot(d) < 0.75f ? null : ends ? e.Grade(e.Length) : -e.Grade(0); }
            foreach (var t in plan.Trims) if (t.e == c.E) { float dot = c.E.C.Dir(c.ES).Dot(d); return MathF.Abs(dot) < 0.75f ? null : c.E.Grade(c.ES) * MathF.Sign(dot); } return null;
        }
        return null;
    }

    float[] LevelHeights(RoadPlan plan, LevelLine line)
    {
        int n = _high.Length; float len = plan.Length, ds = len / (n - 1), most = plan.Type.MaxGrade * 0.85f /* the soft curves are a fifth steeper for a moment */; bool fast = plan.Type.Fast; var g = (float[])_high.Clone(); if (line.Back) Array.Reverse(g);
        // What it meets, in the direction it was drawn: from where to where it has to have which height. A street arrives level at a junction, as wide as that is.
        var at = new List<(float s0, float s1, float h)>(); void Meet(float s, float h, float room) { if (line.Back) s = len - s; at.Add((Math.Max(0, s - room), Math.Min(len, s + room), h)); }
        foreach (var c in plan.Cross) if (!c.Over) { float takes = fast ? 0 : TakenBy(plan, c); Meet(c.S, c.Node?.Y ?? c.E.HeightAt(c.ES), takes > 0 ? (takes + 1.5f) * _level : 0); } foreach (var l in plan.Level) Meet(l.s, l.y, 6);
        at.Sort((p, q) => p.s0.CompareTo(q.s0)); if (at.Count == 0 || at[0].s0 > 1) at.Insert(0, (0, 0, line.A)); if (line.Tied && at[^1].s1 < len - 1) at.Add((len, len, line.B));
        // Two lanes that slip on to a highway are as high as that one for as long as they lie beside it, whatever its slope.
        var side = new Dictionary<int, float>(); if (!line.Back) Beside(plan, side, ds, n); if (side.Count > 0 && side.Keys.Min() is var i2 && i2 * ds > at[0].s1 && at[^1].s1 > len - 1) at[^1] = (i2 * ds, len, side[i2]); else side.Clear();
        int k = at.Count; bool open = at[^1].s1 < len - 1; float a = at[0].h, rise = open ? line.B - line.A : 0;

        // The line it holds: level, or one even slope with soft ends where the height was changed on the way. To a road at its end it goes up or down in time, see below.
        float soft = Math.Clamp(Math.Min(Math.Min(fast ? 60 : 30, len / 2), len - MathF.Abs(rise) / most), 0, len / 2), peak = rise / (len - soft);
        float Base(float s) => a + (soft < 0.1f ? rise * s / len : s < soft ? peak * s * s / (2 * soft) : s <= len - soft ? peak * (s - soft / 2) : rise - peak * (len - s) * (len - s) / (2 * soft));
        float bend = fast ? 260 : 110, reach = bend / MathF.Tau; float? came = Incoming(plan, line.Back); if (came is { } steep) came = MathF.Abs(steep) < 0.004f ? 0 : Math.Clamp(steep, -most, most);
        var zone = new int[n]; Array.Fill(zone, -1); for (int j = 0; j < k; j++) { int i0 = Math.Clamp((int)MathF.Round(at[j].s0 / ds), 0, n - 1), i1 = Math.Clamp((int)MathF.Round(at[j].s1 / ds), i0, n - 1); for (int i = i0; i <= i1; i++) if (zone[i] < 0) zone[i] = j; }
        float Before(int j) => at[j].h - Base(at[j].s0); float After(int j) => at[j].h - Base(at[j].s1) + (j == 0 && open && k == 1 && came is { } m ? m * Math.Min(reach, len * 0.6f) : 0); /* one that comes in climbing flattens out a little higher, instead of coming down again */
        var w = new float[n]; int last = 0; for (int i = 0; i < n; i++)
        {
            float s = i * ds; if (zone[i] >= 0) { last = zone[i]; w[i] = side.Count > 0 && last == k - 1 ? side.TryGetValue(i, out float beside) ? beside : line.B : at[last].h; continue; } float off = After(last); if (last + 1 < k)
            {
                // It leaves the height it holds only as far before the next road as it needs to.
                float to = Before(last + 1), gap = Math.Max(0.1f, at[last + 1].s0 - at[last].s1), turn = Math.Min(gap, Math.Max(fast ? 120 : 60, 1.5f * MathF.Abs(to - off) / (0.8f * most))); off = Mathf.Lerp(off, to, Mathf.SmoothStep(at[last + 1].s0 - turn, at[last + 1].s0, s));
            }
            w[i] = Base(s) + off;
        }
        float[] y; if (line.Follow is { Length: > 1 } first)
        {
            // Beside the road that was drawn: just as high as that one, up to where this one meets something of its own.
            y = new float[n]; for (int i = 0; i < n; i++) { float f = i / (float)(n - 1) * (first.Length - 1); int q = Math.Min((int)f, first.Length - 2); y[i] = Mathf.Lerp(first[q], first[q + 1], f - q); }
            var d = new float[n]; for (int j = 0; j < k; j++) { if (j == 0 && at[0].s1 <= 0 && !plan.Cross.Any(c => !c.Over && MathF.Abs(c.S - (line.Back ? len : 0)) < 1)) continue; float over = 120; for (int i = 0; i < n; i++) { float s = i * ds, away = Math.Max(0, Math.Max(at[j].s0 - s, s - at[j].s1)), by = at[j].h - y[Math.Clamp((int)MathF.Round((at[j].s0 + at[j].s1) / 2 / ds), 0, n - 1)], t = 1 - Mathf.SmoothStep(0, over, away); if (MathF.Abs(by * t) > MathF.Abs(d[i])) d[i] = by * t; } }
            for (int i = 0; i < n; i++) y[i] = zone[i] >= 0 && d[i] != 0 ? at[zone[i]].h : y[i] + d[i]; if (line.Back) Array.Reverse(y); return y;
        }

        // Where the land comes up too far it has to be higher, and begins to climb in time for that. As gently as there is room for.
        int tail = Array.FindLastIndex(zone, z => z >= 0); y = null; foreach (float share in new[] { 0.55f, 0.7f, 0.85f, 1 })
        {
            const float No = -1e9f; y = new float[n]; for (int i = 0; i < n; i++) { float h = g[i] - w[i] - line.Cut; y[i] = zone[i] < 0 && h > Mild ? w[i] + h * Mathf.SmoothStep(Mild, Clear, h) : No; }
            float step = share * most * ds, lacks = 0; for (int i = n - 2; i >= 0; i--) { float need = y[i + 1] > No / 2 ? y[i + 1] - step : No; if (zone[i] >= 0) { lacks = Math.Max(lacks, need - w[i]); y[i] = No; } else y[i] = Math.Max(y[i], need); }
            for (int i = 1; i < n; i++)
            {
                // Once up it stays up. Only on the way to a road that it has to meet does it come down again.
                float need = y[i - 1] <= No / 2 ? No : open && i > tail ? w[i] + Math.Max(0, y[i - 1] - w[i - 1]) : y[i - 1] - step; if (zone[i] >= 0) { lacks = Math.Max(lacks, need - w[i]); y[i] = No; } else y[i] = Math.Max(y[i], need);
            }
            for (int i = 0; i < n; i++) y[i] = Math.Max(y[i], w[i]); if (lacks < 0.05f) break;
        }
        // Never steeper than it may be, even if that leaves a cut: FitLevel says so when it gets too deep.
        float from = -1, top = 0; for (int i = 0; i < n; i++) { float s = i * ds; if (zone[i] >= 0) { from = s; top = w[i]; } else if (from >= 0) y[i] = Math.Min(y[i], Math.Max(w[i], top + most * (s - from))); }
        from = -1; for (int i = n - 1; i >= 0; i--) { float s = i * ds; if (zone[i] >= 0) { from = s; top = w[i]; } else if (from >= 0) y[i] = Math.Min(y[i], Math.Max(w[i], top + most * (from - s))); }

        // Every change of grade becomes a long soft curve. Two points beyond each end hold the grade there, so that one piece runs on into the next.
        var want = new float[n + 4]; var pin = new Dictionary<int, float>(); y.CopyTo(want, 2); for (int i = 0; i < n; i++) if (zone[i] >= 0) pin[i + 2] = w[i]; float m0 = came ?? (y[1] - y[0]) / ds, m1 = open ? (y[n - 1] - y[n - 2]) / ds : 0;
        for (int j = 1; j <= 2; j++) { want[2 - j] = y[0] - m0 * ds * j; pin[2 - j] = want[2 - j]; want[n + 1 + j] = y[n - 1] + m1 * ds * j; if (open) pin[n + 1 + j] = want[n + 1 + j]; } if (open) pin[n + 1] = y[n - 1];
        var o = Grade(want, pin, ds, plan.Type, bend); for (int i = 0; i < n; i++) y[i] = zone[i] >= 0 ? w[i] : Math.Max(o[i + 2], W.Water + 1.1f); if (line.Back) Array.Reverse(y); return y;
    }
}
