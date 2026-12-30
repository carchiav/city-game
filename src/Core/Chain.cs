using System;
using System.Collections.Generic;
using Godot;

namespace CityGame;

/// <summary>
/// The line of a road that winds: any number of straights and arcs that run into each other, as one curve with one distance from end to end.
/// Never changed once it is made, so it can be read from any thread. Whatever asks a curve only by distance needs to know nothing about it;
/// whatever looks inside a curve goes through its pieces (Curves.Count, Part, Start), each of them one straight or one arc.
/// </summary>
public sealed class Chain
{
    public readonly Curve2[] P; /// <summary>Where each piece begins, and at the end how long all of it is.</summary>
    public readonly float[] S; /// <summary>The radius of the tightest arc in it (a very big number without any), and how far it turns altogether.</summary>
    public readonly float R = 1e9f, Turns; /// <summary>Even steps that follow it closely enough to draw a line over it.</summary>
    public readonly int Dots; /// <summary>The box around each piece, and around all of it: most questions are answered by these.</summary>
    public readonly Rect2[] Boxes; public readonly Rect2 Box;

    Chain(Curve2[] p)
    {
        P = p; S = new float[p.Length + 1]; for (int i = 0; i < p.Length; i++) { S[i + 1] = S[i] + p[i].Length; if (!p[i].IsArc) continue; Turns += MathF.Abs(p[i].Sweep); if (MathF.Abs(p[i].Sweep) > 0.02f) R = Math.Min(R, p[i].R); }
        Boxes = new Rect2[p.Length]; for (int i = 0; i < p.Length; i++) { Boxes[i] = p[i].Bounds(0); Box = i == 0 ? Boxes[0] : Box.Merge(Boxes[i]); }
        Dots = Math.Clamp((int)MathF.Ceiling(S[^1] / Math.Clamp(R * 0.25f, 3f, 30f)), 2, 160);
    }

    /// <summary>The number of the piece at a distance. At a joint the one that begins there.</summary>
    public int Of(float s) { int lo = 0, hi = P.Length - 1; while (lo < hi) { int m = (lo + hi + 1) >> 1; if (S[m] <= s) lo = m; else hi = m - 1; } return lo; }
    public Vector2 At(float s) { int i = Of(s); return P[i].At(s - S[i]); }
    public Vector2 Dir(float s) { int i = Of(s); return P[i].Dir(s - S[i]); }
    public Vector2 Offset(float s, float right) { int i = Of(s); return P[i].Offset(s - S[i], right); }

    /// <summary>The same line in as few single arcs as stay within a meter of it, for whatever is only seen from afar, and where each begins. Worked out when it is first asked for.</summary>
    public (float s, float len, Curve2 c)[] Loose => _loose ??= Loosen(); (float, float, Curve2)[] _loose;
    (float, float, Curve2)[] Loosen()
    {
        var l = new List<(float, float, Curve2)>(); for (int i = 0; i < P.Length;) { int to = i + 1; var best = P[i]; for (int j = i + 2; j <= P.Length; j++) { if (Through(S[i], S[j]) is not { } c) break; best = c; to = j; } l.Add((S[i], S[to] - S[i], best)); i = to; } return l.ToArray();
        Curve2? Through(float a, float b)
        {
            Vector2 p = At(a), m = At((a + b) / 2), q = At(b); float turn = 2 * (m - p).AngleTo(q - m); if (MathF.Abs(turn) > 3) return null; var d = q - p; float w = d.Length(); if (w < 1) return null; var c = MathF.Abs(turn) < 0.002f ? Curve2.Line(p, q) : Curve2.ArcFrom(p, (d / w).Rotated(-turn / 2), w / (2 * MathF.Sin(MathF.Abs(turn) / 2)), turn);
            for (int k = 1; k < 12; k++) if (c.At(c.Length * k / 12).DistanceTo(At(a + (b - a) * k / 12)) > 1) return null; return c;
        }
    }

    public float Closest(Vector2 p, out float dist)
    {
        float best = float.MaxValue, at = 0; for (int i = 0; i < P.Length; i++)
        {
            ref readonly var c = ref P[i]; if (i > 0) { ref readonly var b = ref Boxes[i]; float x = Math.Max(0, Math.Max(b.Position.X - p.X, p.X - b.End.X)), y = Math.Max(0, Math.Max(b.Position.Y - p.Y, p.Y - b.End.Y)); if (x * x + y * y > best * best) continue; /* no spot of it can be nearer */ } float s = c.Closest(p, out float d); if (d < best) { best = d; at = S[i] + s; }
        }
        dist = best; return at;
    }

    public Curve2 Sub(float s0, float s1)
    {
        if (s1 < s0) return Sub(s1, s0).Reversed(); var l = new List<Curve2>(); for (int i = 0; i < P.Length; i++)
        {
            float a = i == 0 ? s0 : Math.Max(s0, S[i]), b = i == P.Length - 1 ? s1 : Math.Min(s1, S[i + 1]); if (b - a < Crumb) continue; l.Add(a == S[i] && b == S[i + 1] ? P[i] : P[i].Sub(a - S[i], b - S[i]));
        }
        return l.Count == 0 ? Curve2.Line(At(s0), At(s1)) : Of(l);
    }
    public Curve2 Reversed() { var q = new Curve2[P.Length]; for (int i = 0; i < q.Length; i++) q[i] = P[^(i + 1)].Reversed(); return new(new Chain(q)); }
    public Rect2 Bounds(float pad) => Box.Grow(pad);
    /// <summary>Whether any piece of it, this much wider on all sides, can lie in a rectangle.</summary>
    public bool Meets(in Rect2 r, float pad) { if (!Box.Grow(pad).Intersects(r)) return false; foreach (var b in Boxes) if (b.Grow(pad).Intersects(r)) return true; return false; }

    /// <summary>All crossings of two curves of which one at least is a chain. One right at a joint counts once.</summary>
    internal static void Intersect(in Curve2 a, in Curve2 b, List<(float sa, float sb)> hits, float tol)
    {
        int from = hits.Count, na = a.Count(), nb = b.Count(); for (int i = 0; i < na; i++) for (int j = 0; j < nb; j++)
        {
            var p = a.Part(i); var q = b.Part(j); if (na * nb > 4 && !p.Bounds(tol + 0.1f).Intersects(q.Bounds(tol + 0.1f))) continue; int k = hits.Count; float sa = a.Start(i), sb = b.Start(j); Curve2.Intersect(p, q, hits, tol);
            for (; k < hits.Count; k++) { var (x, y) = hits[k]; x += sa; y += sb; bool twice = false; for (int m = from; m < k && !twice; m++) twice = MathF.Abs(hits[m].sa - x) < 0.3f && MathF.Abs(hits[m].sb - y) < 0.3f; if (twice) hits.RemoveAt(k--); else hits[k] = (x, y); }
        }
    }

    /// <summary>Shorter pieces than this say nothing about a line: they fall away when it is put together.</summary>
    const float Crumb = 0.02f;
    /// <summary>One curve from several that follow each other, chains among them or not. Pieces that lie on one straight or one circle become one piece, and a single piece is a plain curve again.</summary>
    public static Curve2 Of(IReadOnlyList<Curve2> l)
    {
        var p = new List<Curve2>(); foreach (var c in l) for (int i = 0, n = c.Count(); i < n; i++) { var q = c.Part(i); if (q.Length < Crumb && (p.Count > 0 || i < n - 1)) continue; if (p.Count > 0 && One(p[^1], q) is { } one) p[^1] = one; else p.Add(q); }
        return p.Count switch { 0 => l[0], 1 => p[0], _ => new(new Chain(p.ToArray())) };
    }
    /// <summary>A copy of a list with every chain in it taken apart: a plan is made of single pieces.</summary>
    public static List<Curve2> Single(List<Curve2> l) { var o = new List<Curve2>(l.Count); foreach (var c in l) for (int i = 0, n = c.Count(); i < n; i++) o.Add(c.Part(i)); return o; }
    /// <summary>A chain of exactly these pieces, as a saved city or another player has it.</summary>
    public static Curve2 Exact(Curve2[] p) => p.Length == 1 ? p[0] : new(new Chain(p));
    /// <summary>Two neighbours as one piece, where they lie on the same straight or the same circle.</summary>
    static Curve2? One(in Curve2 a, in Curve2 b)
    {
        if (a.IsArc != b.IsArc) return null; if (!a.IsArc) { var c = Curve2.Line(a.A, b.B); c.Closest(a.B, out float d); return d < 0.01f && a.Dir(0).Dot(b.Dir(0)) > 0.99999f ? c : null; }
        return MathF.Abs(a.R - b.R) < 0.005f && a.C.DistanceTo(b.C) < 0.02f && a.Sweep > 0 == b.Sweep > 0 && MathF.Abs(a.Sweep + b.Sweep) < 3 ? Curve2.Arc(a.C, a.R, a.A0, a.Sweep + b.Sweep) : null;
    }
}

/// <summary>A curve seen as its pieces. A single straight or arc is one piece of itself, so a loop from 0 to Count works for every road.</summary>
public static class Curves
{
    public static int Count(this in Curve2 c) => c.Links == null ? 1 : c.Links.P.Length;
    public static Curve2 Part(this in Curve2 c, int i) => c.Links == null ? c : c.Links.P[i];
    /// <summary>Distance along the whole curve where a piece begins.</summary>
    public static float Start(this in Curve2 c, int i) => c.Links == null ? 0 : c.Links.S[i];
    public static int PartOf(this in Curve2 c, float s) => c.Links == null ? 0 : c.Links.Of(s);
    /// <summary>The straight or arc at a distance. At a joint the one that begins there.</summary>
    public static Curve2 Piece(this in Curve2 c, float s) => c.Links == null ? c : c.Links.P[c.Links.Of(s)];
    /// <summary>How much it bends at a distance: 1 / radius, to the right positive, 0 on a straight.</summary>
    public static float Bend(this in Curve2 c, float s) { var p = c.Piece(s); return p.IsArc ? MathF.Sign(p.Sweep) / p.R : 0; }
    /// <summary>The radius of its tightest arc, or a very big number.</summary>
    public static float Tightest(this in Curve2 c) => c.IsArc ? c.R : c.Links == null ? 1e9f : c.Links.R;
    /// <summary>How far it turns altogether, left and right added up.</summary>
    public static float Turns(this in Curve2 c) => c.IsArc ? MathF.Abs(c.Sweep) : c.Links == null ? 0 : c.Links.Turns;
    /// <summary>Whether it runs dead straight between two distances, whichever comes first.</summary>
    public static bool Straight(this in Curve2 c, float s0, float s1) { if (c.Links == null) return !c.IsArc; if (s1 < s0) (s0, s1) = (s1, s0); int i = c.Links.Of(s0 + 0.01f); return !c.Links.P[i].IsArc && s1 <= c.Links.S[i + 1] + 0.01f; }
    /// <summary>Even steps for a line drawn over it: one number for a straight, one for an arc; a chain knows its own.</summary>
    public static int Dots(this in Curve2 c, int straight, int arc) => c.IsArc ? arc : c.Links == null ? straight : Math.Max(arc, c.Links.Dots);
    /// <summary>Whether two curves are the same to the last bit.</summary>
    public static bool Same(in Curve2 a, in Curve2 b)
    {
        int n = a.Count(); if (n != b.Count()) return false; for (int i = 0; i < n; i++) { var p = a.Part(i); var q = b.Part(i); if (p.IsArc != q.IsArc || (p.IsArc ? p.C != q.C || p.R != q.R || p.A0 != q.A0 || p.Sweep != q.Sweep : p.A != q.A || p.B != q.B)) return false; } return true;
    }
}
