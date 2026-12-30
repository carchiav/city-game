using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// The lines on the long piece of asphalt where highways and ramps part or come together. They follow the lanes as they are joined there (LaneRules.Of), by hand or by themselves: every line runs from an edge of a
/// lane that arrives to the same edge of the lane it leads to, on the same curve that the cars drive (Life.Curve). Between two lanes that go on side by side it is a lane line, at the outside of the road a solid
/// one. Where other lanes cross over it, it turns into short dashes or stays away, so that no line ever lies across somebody's way.
/// </summary>
public static class LanePaint
{
    /// <summary>On a stretch of asphalt whose lines are drawn here: the shader leaves its own away (F_BARE).</summary>
    public const int Bare = 4194304;
    /// <summary>What a line looks like. The numbers are looked up in Look.</summary>
    public enum Style : byte { None, White, Yellow, Lane, DotWhite, DotYellow }
    const float Half = 0.2f, Cover = 1.45f, Same = 0.4f, Lift = 0.016f;

    /// <summary>A lane's way through: from lane A of arm I to lane C of arm J, and points along its middle.</summary>
    internal sealed class Lead { public int I, A, J, C; public Vector2[] Mid; }
    /// <summary>One line: from edge B of arm I (0 is left of the innermost lane) to edge C of arm J. P are its points, S what it looks like from each point to the next.</summary>
    public sealed class Line { public int I, B, J, C; internal bool Left, Right, Over, Short; internal readonly List<Lead> Of = new(); public Vector3[] P; public Vector2[] Dir; public Style[] S; public float[] Along; }

    /// <summary>Whether the lines at this junction are drawn from its lanes. Where the same highway simply runs on past a ramp and nobody set a lane by hand, its own paint is the same and stays.</summary>
    public static bool Draws(RoadNode n, bool same) => (n.Exits.Length > 0 || !same) && LaneRules.Freeway(n);

    /// <summary>How far to the right of the middle an edge of a lane lies, for traffic going this way. The outermost ones where the shader paints the edge of the road.</summary>
    static float Across(RoadEdge e, int way, int b, int open)
    {
        var t = e.T; float x = t.OneWay ? (b - t.Lanes(way) * 0.5f) * t.LaneW : t.MedianHalf + b * t.LaneW; if (b == 0) return x + (t.OneWay ? -0.15f : t.MedianHalf > 0 ? -0.14f : 0.13f); return b == open ? x + (t.OneWay ? 0.15f : 0.12f) : x;
    }
    static Vector3 Start(in Leg l, float x, out Vector3 dir) => Life.Place(l.E, l.Way, l.E.Length - (l.AtStart ? l.E.CutA : l.E.CutB), x, out dir);
    static Vector3 End(in Leg l, float x, out Vector3 dir) => Life.Place(l.E, 1 - l.Way, l.AtStart ? l.E.CutA : l.E.CutB, x, out dir);
    static Vector2 Flat(Vector3 p) => new(p.X, p.Z);

    /// <summary>The height of the asphalt at a point, or nothing where there is none. Where two roads lie on each other the higher one counts.</summary>
    static float? Ground(RoadNode n, Vector2 p)
    {
        float? y = null; foreach (var l in n.Legs)
        {
            float q = l.E.C.Closest(p, out float d), s = l.AtStart ? q : l.E.Length - q; if (s > l.Cut + 0.5f || d > l.E.T.Asphalt + Math.Max(l.E.Extra(q, 1), l.E.Extra(q, -1)) + 0.6f) continue; float h = l.E.HeightAt(q); if (y == null || h > y) y = h;
        }
        return y;
    }
    static float Away(Vector2 p, Vector2[] l) { float best = 1e9f; for (int i = 0; i + 1 < l.Length; i++) best = Math.Min(best, Off(p, l[i], l[i + 1])); return best; }
    static float Off(Vector2 p, Vector2 a, Vector2 b) { var d = b - a; float q = d.LengthSquared(); return p.DistanceTo(q < 1e-6f ? a : a + d * Math.Clamp((p - a).Dot(d) / q, 0, 1)); }

    /// <summary>All lines at a junction, the more important ones first. Also for tests.</summary>
    public static List<Line> Lines(RoadNode n, bool far = false)
    {
        var L = n.Legs; int k = L.Length; var leads = new List<Lead>(); var open = new int[k]; var room = new int[k]; for (int i = 0; i < k; i++) { open[i] = L[i].CanArrive ? LaneRules.Count(n, L[i], true) : 0; room[i] = L[i].CanLeave ? LaneRules.Count(n, L[i], false) : 0; }
        for (int i = 0; i < k; i++)
        {
            if (!L[i].CanArrive) continue; foreach (var x in LaneRules.Of(n, i))
            {
                int j = Array.FindIndex(L, l => l.E.Id == x.To && l.CanLeave); if (j < 0 || j == i || x.Lane < 0 || L[i].Dir(0).Dot(L[j].Dir(0)) > 0.5f && L[i].E.T.OneWay && L[j].E.T.OneWay /* back out of the other road at a fork: nobody paints lines for that */) continue; var a = Start(L[i], (Edge(L[i], L[i].Way, x.Lane) + Edge(L[i], L[i].Way, x.Lane + 1)) * 0.5f, out var da); var d = End(L[j], (Edge(L[j], 1 - L[j].Way, x.Into) + Edge(L[j], 1 - L[j].Way, x.Into + 1)) * 0.5f, out var dd);
                Life.Curve(a, da, d, dd, out var b, out var c); var mid = new Vector2[21]; for (int q = 0; q <= 20; q++) mid[q] = Flat(Life.Bez(a, b, c, d, q / 20f)); leads.Add(new() { I = i, A = x.Lane, J = j, C = x.Into, Mid = mid });
            }
        }
        static float Edge(in Leg l, int way, int b) => l.E.T.OneWay ? (b - l.E.T.Lanes(way) * 0.5f) * l.E.T.LaneW : l.E.T.MedianHalf + b * l.E.T.LaneW;

        // Both edges of every lane. An edge that two lanes share is the line between them.
        var lines = new List<Line>(); void Add(Lead x, int b, int c, bool left)
        {
            var l = lines.Find(q => q.I == x.I && q.J == x.J && q.B == b && q.C == c); if (l == null) lines.Add(l = new() { I = x.I, B = b, J = x.J, C = c }); if (left) l.Left = true; else l.Right = true; l.Of.Add(x);
        }
        foreach (var x in leads) { Add(x, x.A, x.C, true); Add(x, x.A + 1, x.C + 1, false); }
        // Lanes that lead nowhere close, and lanes nobody was sent into open up: the outside of the road runs over to where it goes on.
        for (int i = 0; i < k; i++)
        {
            var from = leads.Where(x => x.I == i).ToList(); if (from.Count > 0) { var r = from.OrderByDescending(x => x.A).ThenByDescending(x => x.C).First(); if (r.A + 1 < open[i]) Add(r, open[i], r.C + 1, false); var l = from.OrderBy(x => x.A).ThenBy(x => x.C).First(); if (l.A > 0) Add(l, 0, l.C, true); }
            var to = leads.Where(x => x.J == i).ToList(); if (to.Count > 0) { var r = to.OrderByDescending(x => x.C).ThenByDescending(x => x.A).First(); if (r.C + 1 < room[i]) Add(r, r.A + 1, room[i], false); var l = to.OrderBy(x => x.C).ThenBy(x => x.A).First(); if (l.C > 0) Add(l, l.A, 0, true); }
        }
        // Of two edges that begin or end in the same place only the outer one is the edge of the road.
        foreach (var l in lines)
        {
            if (l.Right && !l.Left) l.Over = lines.Any(o => o != l && o.Right && o.I == l.I && o.J == l.J && (o.C == l.C && o.B > l.B || o.B == l.B && o.C > l.C)); else if (l.Left && !l.Right) l.Over = lines.Any(o => o != l && o.Left && o.I == l.I && o.J == l.J && (o.C == l.C && o.B < l.B || o.B == l.B && o.C < l.C));
            l.Short = l.B > 0 && l.B == L[l.I].E.T.Lanes(L[l.I].Way) && l.B < open[l.I] || l.C > 0 && l.C == L[l.J].E.T.Lanes(1 - L[l.J].Way) && l.C < room[l.J];
        }
        bool Whole(Line l) => l.Right != l.Left && !l.Over && (l.Right ? l.B == open[l.I] || l.C == room[l.J] : l.B == 0 || l.C == 0); bool Both(Line l) => l.Right ? l.B == open[l.I] && l.C == room[l.J] : l.B == 0 && l.C == 0;
        int Rank(Line l) => Whole(l) ? l.Right ? 0 : Both(l) ? 2 : 3 : l.Left && l.Right ? 1 : 4; lines = lines.OrderBy(Rank).ToList();

        var done = new List<(Vector2 a, Vector2 b)>(); foreach (var l in lines)
        {
            var a = Start(L[l.I], Across(L[l.I].E, L[l.I].Way, l.B, open[l.I]), out var da); var d = End(L[l.J], Across(L[l.J].E, 1 - L[l.J].Way, l.C, room[l.J]), out var dd); Life.Curve(a, da, d, dd, out var b, out var c); int m = far ? Math.Clamp((int)(a.DistanceTo(d) / 6), 3, 14) : Math.Clamp((int)(a.DistanceTo(d) / 2), 6, 60);
            l.P = new Vector3[m + 1]; l.Dir = new Vector2[m + 1]; l.S = new Style[m]; l.Along = new float[m + 1]; var has = new bool[m + 1]; for (int q = 0; q <= m; q++)
            {
                float t = q / (float)m; var p = Life.Bez(a, b, c, d, t); var y = Ground(n, Flat(p)); has[q] = y != null; if (y is { } h) p.Y = h; p.Y += Lift; l.P[q] = p; l.Dir[q] = Flat(Life.Bez(a, b, c, d, Math.Min(1, t + 0.02f)) - Life.Bez(a, b, c, d, Math.Max(0, t - 0.02f))).Normalized(); if (q > 0) l.Along[q] = l.Along[q - 1] + Flat(l.P[q]).DistanceTo(Flat(l.P[q - 1]));
            }
            bool whole = Whole(l), both = Both(l); int from = done.Count; for (int q = 0; q < m; q++)
            {
                if (!has[q] || !has[q + 1]) continue; Vector2 p0 = Flat(l.P[q]), p1 = Flat(l.P[q + 1]), at = (p0 + p1) * 0.5f; bool hidden = false; for (int o = 0; o < from && !hidden; o++) hidden = Off(at, done[o].a, done[o].b) < Same; if (hidden) continue;
                bool over = leads.Any(x => !l.Of.Contains(x) && Away(at, x.Mid) < Cover); l.S[q] = whole ? !over ? l.Right ? Style.White : Style.Yellow : both ? l.Right ? Style.DotWhite : Style.DotYellow : Style.None : over ? Style.None : l.Short ? Style.DotWhite : Style.Lane; if (l.S[q] != Style.None) done.Add((p0, p1));
            }
        }
        return lines;
    }

    /// <summary>Kind of road, place across it and flags that make the shader paint such a line (road.gdshaderinc, paint): the edges of a ramp, the lane line of a narrow highway, and its edges where a ramp joins it.</summary>
    static (RoadKind kind, float x, int flags) Look(Style s) => s switch
    {
        Style.White => (RoadKind.Ramp, 2.05f, 0), Style.Yellow => (RoadKind.Ramp, -2.05f, 0), Style.DotWhite => (RoadKind.HighwayNarrow, 3.75f, RoadMesher.FOnA), Style.DotYellow => (RoadKind.HighwayNarrow, -3.75f, RoadMesher.FOnB), _ => (RoadKind.HighwayNarrow, 0, 0)
    };

    public static void Draw(RoadBuf m, RoadNode n)
    {
        var lines = Lines(n, m.Far); foreach (var l in lines)
        {
            // The dashes go on where those of the road behind end, and a little longer or shorter each, so that they meet those of the road ahead.
            var (e, f) = (n.Legs[l.I], n.Legs[l.J]); int w = e.Way, w2 = 1 - f.Way; float s0 = e.AtStart ? e.E.CutA : e.E.Length - e.E.CutB, s1 = f.AtStart ? f.E.CutA : f.E.Length - f.E.CutB, len = Math.Max(1, l.Along[^1]), sg = w == 0 ? 1 : -1, fit = w == w2 ? Mathf.Wrap(s1 - s0 - sg * len, -6, 6) : 0, from = 240 + Mathf.PosMod(s0, 12);
            int prev = -1; var was = Style.None; for (int q = 0; q < l.S.Length; q++)
            {
                var s = l.S[q]; if (s == Style.None) { prev = -1; was = s; continue; } if (s != was) prev = Two(q, s); int next = Two(q + 1, s); m.Quad(prev, prev + 1, next + 1, next); prev = next; was = s;
            }
            int Two(int q, Style s)
            {
                var (kind, x, flags) = Look(s); var r = Curve2.RightOf(l.Dir[q]) * Half; var o = new Vector3(r.X, 0, r.Y); float along = from + sg * l.Along[q] + fit * l.Along[q] / len; int v = m.Add(l.P[q] - o, Vector3.Up, x - Half, along, RoadMesher.SAsphalt, -1, (float)kind, 99, 99, RoadMesher.FJunction | flags); m.Add(l.P[q] + o, Vector3.Up, x + Half, along, RoadMesher.SAsphalt, -1, (float)kind, 99, 99, RoadMesher.FJunction | flags); return v;
            }
        }
        if (!m.Far) Gores(m, n, lines);
    }

    /// <summary>Broad slanted stripes on the point of asphalt between two roads that part or come together, where nobody drives: from the white edge of the one on the left to the yellow edge of the one on the right.</summary>
    static void Gores(RoadBuf m, RoadNode n, List<Line> lines)
    {
        foreach (var a in lines) foreach (var b in lines)
        {
            if (!a.Right || a.Left || !b.Left || b.Right) continue; bool parts = a.I == b.I && a.B == b.B && a.J != b.J, joins = a.J == b.J && a.C == b.C && a.I != b.I; if (!parts && !joins) continue; float last = -99;
            for (int q = 0; q < a.S.Length; q++)
            {
                if (a.S[q] != Style.White || a.Along[q] - last < 5) continue; var p = Flat(a.P[q]); int best = -1; float gap = 5; for (int i = 0; i < b.S.Length; i++) if (b.S[i] == Style.Yellow && Flat(b.P[i]).DistanceTo(p) is var g && g < gap) { gap = g; best = i; } if (best < 0 || gap < 1.1f || (Flat(b.P[best]) - p).Dot(Curve2.RightOf(a.Dir[q])) < 0) continue;
                // Slanted away from the traffic on both sides, and only where all of it lies on asphalt.
                var to = Flat(b.P[best]) + b.Dir[best] * gap * (parts ? 0.7f : -0.7f); var u = (to - p).Normalized(); var p0 = p + u * 0.35f; var p1 = to - u * 0.35f; if (Ground(n, p0) is not { } y0 || Ground(n, p1) is not { } y1 || Ground(n, (p0 + p1) * 0.5f) == null) continue; last = a.Along[q];
                var r = Curve2.RightOf(u) * 0.25f; var o = new Vector3(r.X, 0, r.Y); int V(Vector2 at, float y, float side) => m.Add(new Vector3(at.X, y + Lift, at.Y) + o * side, Vector3.Up, 2.05f + 0.1f * side, 240 + at.DistanceTo(p), RoadMesher.SAsphalt, -1, (float)RoadKind.Ramp, 99, 99, RoadMesher.FJunction); int v0 = V(p0, y0, -1), v1 = V(p0, y0, 1), v2 = V(p1, y1, 1), v3 = V(p1, y1, -1); m.Quad(v0, v1, v2, v3);
            }
        }
    }
}
