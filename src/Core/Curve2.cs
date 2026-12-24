using System;
using System.Collections.Generic;
using Godot;

namespace CityGame;

/// <summary>
/// A straight line or a circular arc on the ground plane. Vector2 is (x, z).
/// Angles grow from +x to +z, which is a right turn seen from above. Right of a direction d is (-d.Y, d.X).
/// </summary>
public readonly struct Curve2
{
    public readonly Vector2 A, B, C;
    public readonly float R, A0, Sweep, Length;
    public bool IsArc => R > 0;

    Curve2(Vector2 a, Vector2 b, Vector2 c, float r, float a0, float sweep, float len) { A = a; B = b; C = c; R = r; A0 = a0; Sweep = sweep; Length = len; }

    public static Curve2 Line(Vector2 a, Vector2 b) => new(a, b, default, 0, 0, 0, a.DistanceTo(b));

    public static Curve2 Arc(Vector2 c, float r, float a0, float sweep) =>
        new(c + Unit(a0) * r, c + Unit(a0 + sweep) * r, c, r, a0, sweep, MathF.Abs(sweep) * r);

    /// <summary>Arc leaving p along dir, turning right for positive angles and left for negative ones.</summary>
    public static Curve2 ArcFrom(Vector2 p, Vector2 dir, float r, float turn)
    {
        var right = RightOf(dir) * (turn >= 0 ? 1 : -1);
        var c = p + right * r;
        var v = p - c;
        return Arc(c, r, MathF.Atan2(v.Y, v.X), turn);
    }

    public static Vector2 Unit(float a) => new(MathF.Cos(a), MathF.Sin(a));
    public static Vector2 RightOf(Vector2 d) => new(-d.Y, d.X);

    public Vector2 At(float s)
    {
        if (!IsArc) return Length < 1e-5f ? A : A + (B - A) * (s / Length);
        return C + Unit(A0 + Sweep * (s / Length)) * R;
    }

    public Vector2 Dir(float s)
    {
        if (!IsArc) return Length < 1e-5f ? Vector2.Right : (B - A) / Length;
        float a = A0 + Sweep * (s / Length);
        return RightOf(Unit(a)) * MathF.Sign(Sweep);
    }

    public Vector2 Right(float s) => RightOf(Dir(s));
    public Vector2 Offset(float s, float right) => At(s) + Right(s) * right;

    public Curve2 Sub(float s0, float s1)
    {
        if (!IsArc) return Line(At(s0), At(s1));
        return Arc(C, R, A0 + Sweep * (s0 / Length), Sweep * ((s1 - s0) / Length));
    }

    public Curve2 Reversed() => IsArc ? Arc(C, R, A0 + Sweep, -Sweep) : Line(B, A);

    /// <summary>Distance along the curve of the closest point, and how far away it is.</summary>
    public float Closest(Vector2 p, out float dist)
    {
        float s;
        if (!IsArc)
        {
            var d = B - A; float l2 = d.LengthSquared();
            s = l2 < 1e-6f ? 0 : Math.Clamp((p - A).Dot(d) / l2, 0, 1) * Length;
        }
        else
        {
            var v = p - C;
            float t = Along(MathF.Atan2(v.Y, v.X));
            if (t <= 1) s = t * Length;
            else s = p.DistanceSquaredTo(A) < p.DistanceSquaredTo(B) ? 0 : Length;
        }
        dist = At(s).DistanceTo(p);
        return s;
    }

    /// <summary>Fraction along the arc of an absolute angle; more than 1 when off the arc.</summary>
    float Along(float ang)
    {
        float d = (ang - A0) * MathF.Sign(Sweep);
        d = Mathf.PosMod(d, MathF.Tau);
        float w = MathF.Abs(Sweep);
        if (d > w && MathF.Tau - d < 1e-3f) d = 0;
        return d / w;
    }

    /// <summary>Signed distance to the right of the curve (negative is left) at its closest point.</summary>
    public float Lateral(Vector2 p, out float s)
    {
        s = Closest(p, out float d);
        return (p - At(s)).Dot(Right(s)) >= 0 ? d : -d;
    }

    public Rect2 Bounds(float pad)
    {
        var r = new Rect2(A, Vector2.Zero).Expand(B);
        if (IsArc)
        {
            int n = Math.Max(2, (int)(MathF.Abs(Sweep) / 0.4f) + 1);
            for (int i = 1; i < n; i++) r = r.Expand(At(Length * i / n));
            pad += 1f + R * 0.03f;
        }
        return r.Grow(pad);
    }

    /// <summary>All crossings between two curves as distances along each.</summary>
    public static void Intersect(in Curve2 a, in Curve2 b, List<(float sa, float sb)> hits, float tol = 0.05f)
    {
        if (!a.IsArc && !b.IsArc)
        {
            var da = a.Dir(0); var db = b.Dir(0);
            float den = da.X * db.Y - da.Y * db.X;
            if (MathF.Abs(den) < 1e-4f) return;
            var w = b.A - a.A;
            Try(a, b, (w.X * db.Y - w.Y * db.X) / den, (w.X * da.Y - w.Y * da.X) / den, tol, hits);
        }
        else if (a.IsArc && b.IsArc)
        {
            var d = b.C - a.C; float l = d.Length();
            if (l < 1e-3f || l > a.R + b.R + tol || l < MathF.Abs(a.R - b.R) - tol) return;
            float x = (l * l + a.R * a.R - b.R * b.R) / (2 * l);
            float h2 = a.R * a.R - x * x; float h = h2 > 0 ? MathF.Sqrt(h2) : 0;
            var u = d / l; var m = a.C + u * x; var n = RightOf(u) * h;
            AddPoint(a, b, m + n, tol, hits);
            if (h > 0.02f) AddPoint(a, b, m - n, tol, hits);
        }
        else if (a.IsArc) { int c0 = hits.Count; LineArc(b, a, hits, tol); for (int i = c0; i < hits.Count; i++) hits[i] = (hits[i].sb, hits[i].sa); }
        else LineArc(a, b, hits, tol);
    }

    static void LineArc(in Curve2 line, in Curve2 arc, List<(float, float)> hits, float tol)
    {
        var d = line.Dir(0); var f = line.A - arc.C;
        float bq = f.Dot(d), cq = f.LengthSquared() - arc.R * arc.R, disc = bq * bq - cq;
        if (disc < -tol * arc.R * 0.1f) return;
        float q = disc > 0 ? MathF.Sqrt(disc) : 0;
        AddPoint(line, arc, line.A + d * (-bq - q), tol, hits);
        if (q > 0.02f) AddPoint(line, arc, line.A + d * (-bq + q), tol, hits);
    }

    static void AddPoint(in Curve2 a, in Curve2 b, Vector2 p, float tol, List<(float, float)> hits)
    {
        float sa = a.Closest(p, out float da), sb = b.Closest(p, out float db);
        if (da <= tol + 0.02f && db <= tol + 0.02f) hits.Add((sa, sb));
    }

    static void Try(in Curve2 a, in Curve2 b, float sa, float sb, float tol, List<(float, float)> hits)
    {
        if (sa < -tol || sb < -tol || sa > a.Length + tol || sb > b.Length + tol) return;
        hits.Add((Math.Clamp(sa, 0, a.Length), Math.Clamp(sb, 0, b.Length)));
    }
}

/// <summary>Builds tangent-continuous paths out of straights and 45, 90 or 135 degree arcs.</summary>
public static class PathMaker
{
    /// <summary>
    /// From p heading along dir to q using at most: straight, one arc of the given turn (degrees, signed, right positive), straight.
    /// The arc is made as wide as the two legs allow. Returns null when the turn cannot reach q.
    /// </summary>
    public static List<Curve2> Bend(Vector2 p, Vector2 dir, Vector2 q, float turnDeg, float maxRadius = 1e9f)
    {
        var right = Curve2.RightOf(dir);
        var v = q - p;
        float x = v.Dot(dir), y = v.Dot(right) * MathF.Sign(turnDeg == 0 ? 1 : turnDeg);
        float th = MathF.Abs(turnDeg) * MathF.PI / 180f;
        var list = new List<Curve2>();
        if (th < 0.01f) { if (x < 1f) return null; list.Add(Curve2.Line(p, p + dir * x)); return list; }
        // Corner point: leave p by a, then travel b along the turned direction.
        float s = MathF.Sin(th), c = MathF.Cos(th);
        float b = y / s, a = x - b * c;
        if (a < 0.5f || b < 0.5f) return null;
        float t = MathF.Min(a, b), k = MathF.Tan(th / 2), r = t / k;
        if (r > maxRadius) { r = maxRadius; t = r * k; }
        var dir2 = dir * c + right * MathF.Sign(turnDeg) * s;
        var corner = p + dir * a;
        var a0 = corner - dir * t; var a1 = corner + dir2 * t;
        if (a - t > 0.25f) list.Add(Curve2.Line(p, a0)); else a0 = p;
        list.Add(Curve2.ArcFrom(a0, dir, r, MathF.Sign(turnDeg) * th));
        if (b - t > 0.25f) list.Add(Curve2.Line(a1, q));
        return list;
    }

    /// <summary>Snap a direction to a multiple of 45 degrees.</summary>
    public static Vector2 Snap45(Vector2 d)
    {
        float a = MathF.Atan2(d.Y, d.X), q = MathF.PI / 4;
        a = MathF.Round(a / q) * q;
        var u = Curve2.Unit(a);
        return new Vector2(MathF.Abs(u.X) < 1e-4f ? 0 : u.X, MathF.Abs(u.Y) < 1e-4f ? 0 : u.Y).Normalized();
    }
}
