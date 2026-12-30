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
    public bool IsArc => R > 0; /// <summary>Several straights and arcs that run into each other (Chain.cs), or null for a single one. A, B and Length are those of the whole; C, R, A0 and Sweep mean nothing then.</summary>
    public readonly Chain Links; /// <summary>One straight line. Not the opposite of IsArc: a chain is neither.</summary>
    public bool IsLine => R <= 0 && Links == null;

    Curve2(Vector2 a, Vector2 b, Vector2 c, float r, float a0, float sweep, float len) { A = a; B = b; C = c; R = r; A0 = a0; Sweep = sweep; Length = len; Links = null; }
    internal Curve2(Chain l) { this = default; A = l.P[0].A; B = l.P[^1].B; Length = l.S[^1]; Links = l; }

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
        if (!IsArc) return Links != null ? Links.At(s) : Length < 1e-5f ? A : A + (B - A) * (s / Length);
        return C + Unit(A0 + Sweep * (s / Length)) * R;
    }

    public Vector2 Dir(float s)
    {
        if (!IsArc) return Links != null ? Links.Dir(s) : Length < 1e-5f ? Vector2.Right : (B - A) / Length;
        float a = A0 + Sweep * (s / Length);
        return RightOf(Unit(a)) * MathF.Sign(Sweep);
    }

    public Vector2 Right(float s) => RightOf(Dir(s));
    public Vector2 Offset(float s, float right)
    {
        // The same sums as At and Right, with the angle worked out once.
        if (IsArc) { var u = Unit(A0 + Sweep * (s / Length)); return C + u * R + RightOf(RightOf(u) * MathF.Sign(Sweep)) * right; }
        if (Links != null) return Links.Offset(s, right); if (Length < 1e-5f) return A + RightOf(Vector2.Right) * right; var d = B - A; return A + d * (s / Length) + RightOf(d / Length) * right;
    }

    public Curve2 Sub(float s0, float s1)
    {
        if (!IsArc) return Links != null ? Links.Sub(s0, s1) : Line(At(s0), At(s1));
        return Arc(C, R, A0 + Sweep * (s0 / Length), Sweep * ((s1 - s0) / Length));
    }

    public Curve2 Reversed() => IsArc ? Arc(C, R, A0 + Sweep, -Sweep) : Links != null ? Links.Reversed() : Line(B, A);

    /// <summary>Distance along the curve of the closest point, and how far away it is.</summary>
    public float Closest(Vector2 p, out float dist)
    {
        float s;
        if (!IsArc)
        {
            if (Links != null) return Links.Closest(p, out dist);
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
        if (Links != null) return Links.Bounds(pad); var r = new Rect2(A, Vector2.Zero).Expand(B);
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
        if (a.Links != null || b.Links != null) Chain.Intersect(a, b, hits, tol);
        else if (!a.IsArc && !b.IsArc)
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

    // ------------------------------------------------------------ free curves

    /// <summary>The one arc (or line) that leaves p along dir and ends at q. Null when it would have to turn back on itself.</summary>
    public static Curve2? Tangent(Vector2 p, Vector2 dir, Vector2 q)
    {
        var v = q - p; float l = v.Length(); if (l < 0.05f) return null; float x = v.Dot(dir), y = v.Dot(Curve2.RightOf(dir)); if (MathF.Abs(y) < 0.0015f * l * l / 40 + 0.004f && x > 0) return Curve2.Line(p, q);
        float th = 2 * MathF.Atan2(MathF.Abs(y), x); if (th > 5.6f || MathF.Abs(y) < 1e-4f) return null; float r = l * l / (2 * MathF.Abs(y)); return r > 9000 ? Curve2.Line(p, q) : Curve2.ArcFrom(p, dir, r, th * MathF.Sign(y));
    }

    /// <summary>Two arcs that leave p along dp and arrive at q along dq without a kink where they meet.</summary>
    public static List<Curve2> Biarc(Vector2 p, Vector2 dp, Vector2 q, Vector2 dq)
    {
        var v = q - p; var t = dp + dq; float c = 2 * (1 - dp.Dot(dq)), d;
        if (c < 1e-4f) { float vt = v.Dot(dq); if (MathF.Abs(vt) < 1e-3f) return null; if (vt > 0 && MathF.Abs(v.Cross(dp)) < 0.02f) return new() { Curve2.Line(p, q) }; d = v.LengthSquared() / (4 * vt); }
        else { float b = v.Dot(t); d = (-b + MathF.Sqrt(Math.Max(0, b * b + c * v.LengthSquared()))) / c; }
        if (d <= 0.01f) return null; var m = (p + dp * d + (q - dq * d)) * 0.5f; var one = Tangent(p, dp, m); var back = Tangent(q, -dq, m); if (one is not { } a || back is not { } b2) return null; return new() { a, b2.Reversed() };
    }

    /// <summary>A smooth way from p to q that keeps to the directions given at either end.</summary>
    public static List<Curve2> Smooth(Vector2 p, Vector2? dp, Vector2 q, Vector2? dq)
    {
        if (p.DistanceTo(q) < 1) return null; if (dp is { } a && dq is { } b) { var two = Biarc(p, a, q, b); if (two != null && two.TrueForAll(c => !c.IsArc || MathF.Abs(c.Sweep) < 3.3f)) return two; }
        if (dp is { } s && Tangent(p, s, q) is { } one && MathF.Abs(one.Sweep) < 3.5f) return new() { one }; if (dp == null && dq is { } e && Tangent(q, -e, p) is { } last && MathF.Abs(last.Sweep) < 3.5f) return new() { last.Reversed() }; return new() { Curve2.Line(p, q) };
    }

    /// <summary>A highway that a ramp is tied to: the way the ramp runs there, how much the highway itself bends that way (1 / radius, right positive), how far to the side the ramp still has to go before the two are apart, on which side (1 right, -1 left), and the spot where the ramp itself begins: on its outer lane, not in the middle of the highway.</summary>
    public readonly record struct Main(Vector2 Dir, float Bend, float Clear, float Side, Vector2 At);
    /// <summary>
    /// The way of a ramp from p to q. Where it leaves or joins a highway it peels off along one long gentle bend until it is clear of it, and only then turns
    /// towards where it goes. Of all the ways that fit, the one whose tightest bend is the widest wins. Null when there is no room for any.
    /// </summary>
    public static List<Curve2> Slip(Vector2 p, Vector2? dp, Main? from, Vector2 q, Vector2? dq, Main? to, bool wide = false)
    {
        p = from?.At ?? p; q = to?.At ?? q; List<Curve2> won = null; float top = 0; const float least = 30; foreach (float r in wide ? new[] { 1100f, 800f, 600f, 420f, 320f, 240f, 180f, 130f, 95f, 70f } /* whole highways part and join in much longer bends */ : new[] { 420f, 320f, 240f, 180f, 130f, 95f, 70f })
        {
            var a = p; var da = dp; var b = q; var db = dq; Curve2? first = null, last = null;
            if (from is { } f) { if (Peel(p, f.Dir, f, f.Side, q, r) is not { } c) continue; first = c; a = c.B; da = c.Dir(c.Length); }
            if (to is { } t) { if (Peel(q, -t.Dir, t with { Bend = -t.Bend }, -t.Side, p, r) is not { } c) continue; last = c.Reversed(); b = c.B; db = -c.Dir(c.Length); }
            if (da is { } u && u.Dot(b - a) < 0.1f * a.DistanceTo(b) || db is { } w && w.Dot(b - a) < 0.1f * a.DistanceTo(b)) continue;
            var mid = Smooth(a, da, b, db); if (mid == null || mid.Exists(c => c.IsArc && (c.R < least || MathF.Abs(c.Sweep) > 2.4f))) continue; if (da is { } d1 && mid[0].Dir(0).Dot(d1) < 0.999f || db is { } d2 && mid[^1].Dir(mid[^1].Length).Dot(d2) < 0.999f) continue;
            var all = new List<Curve2>(); if (first is { } x) all.Add(x); all.AddRange(mid); if (last is { } y) all.Add(y);
            float worst = Math.Min(wide ? 600 : 200, r); foreach (var c in mid) if (c.IsArc && MathF.Abs(c.Sweep) > 0.03f) worst = Math.Min(worst, c.R); if (worst > top * 1.05f) { top = worst; won = all; }
        }
        return won ?? ((from ?? to) is { } main && (from?.Dir ?? dp) is { } go && (to?.Dir ?? dq) is { } come ? Loop(p, go, q, come, main.Side) : null);
        static Curve2? Peel(Vector2 at, Vector2 dir, Main m, float side, Vector2 goal, float r)
        {
            float k = m.Bend + side / r, l = MathF.Sqrt(2 * r * m.Clear); if ((goal - at).Dot(dir) < l * 0.9f) return null;
            if (MathF.Abs(k) < 1e-4f) return Curve2.Line(at, at + dir * l); return 1 / MathF.Abs(k) < 32 ? null : Curve2.ArcFrom(at, dir, 1 / MathF.Abs(k), l * k);
        }
    }

    /// <summary>The leaf of a cloverleaf: one even circle, turning the same way all along, from p round to q. It is as small as the two ends allow, with a short straight at one of them where they are not equally far out. Null where the ends don't call for a loop.</summary>
    public static List<Curve2> Loop(Vector2 p, Vector2 dp, Vector2 q, Vector2 dq, float side, float least = 32)
    {
        float det = dp.Cross(dq); if (MathF.Abs(det) < 0.25f) return null; float turn = MathF.Atan2(det, dp.Dot(dq)) * side; if (turn <= 0) turn += MathF.Tau; if (turn < MathF.PI * 1.08f || turn > MathF.PI * 1.85f) return null;
        // p + a dp + r k + b dq = q, with k the way round for a radius of 1. The smallest r for which neither straight runs backwards.
        var k = Curve2.ArcFrom(Vector2.Zero, dp, 1, side * turn).B; var w = q - p; float a0 = w.Cross(dq) / det, a1 = k.Cross(dq) / det, b0 = dp.Cross(w) / det, b1 = dp.Cross(k) / det, lo = least, hi = 260; foreach (var (c0, c1) in new[] { (a0, a1), (b0, b1) }) { if (c1 < -1e-4f) lo = Math.Max(lo, c0 / c1); else if (c1 > 1e-4f) hi = Math.Min(hi, c0 / c1); else if (c0 < -0.01f) return null; }
        if (lo > hi) return null; float r = lo, a = a0 - r * a1, b = b0 - r * b1; if (a > r * 2.5f || b > r * 2.5f) return null; var l = new List<Curve2>(); var at = p; if (a > 0.5f) { l.Add(Curve2.Line(p, p + dp * a)); at = p + dp * a; } /* a third each: no piece turns further than the ground plan can follow */ for (int i = 0; i < 3; i++) { l.Add(Curve2.ArcFrom(at, i == 0 ? dp : l[^1].Dir(l[^1].Length), r, side * turn / 3)); at = l[^1].B; } if (b > 0.5f) l.Add(Curve2.Line(at, q));
        // A very short straight at the highway would leave no room to stop or to join. The last third of the circle takes it in: two arcs of nearly the same size.
        if (b is > 0.5f and < 30 && Biarc(l[^2].A, l[^2].Dir(0), q, dq) is { } z && z.TrueForAll(c => c.R > least * 0.75f && c.Length > 8)) { l.RemoveRange(l.Count - 2, 2); l.AddRange(z); } if (a is > 0.5f and < 30 && Biarc(p, dp, l[1].B, l[1].Dir(l[1].Length)) is { } y && y.TrueForAll(c => c.R > least * 0.75f && c.Length > 8)) { l.RemoveRange(0, 2); l.InsertRange(0, y); } return l;
    }

    /// <summary>Turns a line drawn by hand into a few long arcs and straights. Stays within about a metre and a half of the hand, never tighter than the road can bend.</summary>
    public static List<Curve2> Fit(List<Vector2> ink, Vector2? dp, Vector2? dq, float minR)
    {
        // Even steps, then iron out the shake of the hand while both ends stay put.
        const float step = 5; var pts = new List<Vector2> { ink[0] }; float carry = 0; for (int i = 1; i < ink.Count; i++) { float l = ink[i].DistanceTo(ink[i - 1]); while (carry + l >= step && l > 1e-3f) { float f = (step - carry) / l; var x = ink[i - 1].Lerp(ink[i], f); pts.Add(x); ink[i - 1] = x; l = ink[i].DistanceTo(x); carry = 0; } carry += l; }
        if (pts[^1].DistanceTo(ink[^1]) > 1) pts.Add(ink[^1]); int n = pts.Count; if (n < 3) return Smooth(ink[0], dp, ink[^1], dq);
        for (int k = 0; k < 10; k++) { var o = pts.ToArray(); for (int i = 1; i < n - 1; i++) pts[i] = o[i] * 0.4f + (o[i - 1] + o[i + 1]) * 0.3f; }
        Vector2 Dir(int i) => i == 0 ? dp ?? (pts[Math.Min(2, n - 1)] - pts[0]).Normalized() : i == n - 1 ? dq ?? (pts[n - 1] - pts[Math.Max(0, n - 3)]).Normalized() : (pts[Math.Min(n - 1, i + 2)] - pts[Math.Max(0, i - 2)]).Normalized();
        var road = new List<Curve2>(); int at = 0; var dir = Dir(0);
        while (at < n - 1)
        {
            // The longest pair of arcs that still follows the hand; short bits are never left over at the end.
            List<Curve2> best = null, wide = null; int to = at, far = at; float least = 14; foreach (int len in new[] { 60, 48, 38, 30, 24, 19, 15, 12, 9, 7, 5, 4, 3 })
            {
                int j = Math.Min(n - 1, at + len); if (n - 1 - j is > 0 and < 4) j = n - 1; var two = Biarc(pts[at], dir, pts[j], Dir(j)); if (two == null || two.Exists(c => c.IsArc && (c.R < minR || MathF.Abs(c.Sweep) > 3))) continue; float off = 0; for (int i = at + 1; i < j; i++) { float m = 1e9f; foreach (var c in two) { c.Closest(pts[i], out float d); m = Math.Min(m, d); } off = Math.Max(off, m); }
                if (off < 1.6f || len <= 5) { best = two; to = j; break; } if (off < least) { least = off; wide = two; far = j; }
            }
            // A corner sharper than this road can bend: cut it as little as the road allows.
            if (best == null && wide != null) { best = wide; to = far; }
            if (best == null) { to = Math.Min(n - 1, at + 6); best = Smooth(pts[at], dir, pts[to], null); if (best == null) return road.Count > 0 ? road : null; }
            road.AddRange(best); dir = road[^1].Dir(road[^1].Length); at = to;
        }
        // Crumbs join their neighbour: at an open end, which may point anywhere, and wherever one arc does as well as two.
        for (int i = road.Count - 1; i > 0; i--)
        {
            var a = road[i - 1]; var b = road[i]; if (Math.Min(a.Length, b.Length) > 14) continue; bool first = i == 1 && dp == null, last = i == road.Count - 1 && dq == null; var one = first && !last ? Tangent(b.B, -b.Dir(b.Length), a.A)?.Reversed() : Tangent(a.A, a.Dir(0), b.B);
            if (one is { } c && (!c.IsArc || c.R >= minR && MathF.Abs(c.Sweep) < 2) && c.At(c.Length / 2).DistanceTo(b.A) < 3 + MathF.Abs(a.Length - b.Length) / 2 && (first || last || c.Dir(c.Length).Dot(b.Dir(b.Length)) > 0.9997f)) { road[i - 1] = c; road.RemoveAt(i); }
        }
        // Neighbours that lie on one line or one circle become one piece.
        for (int i = road.Count - 1; i > 0; i--) { var a = road[i - 1]; var b = road[i]; if (!a.IsArc && !b.IsArc && a.Dir(0).Dot(b.Dir(0)) > 0.99995f) { road[i - 1] = Curve2.Line(a.A, b.B); road.RemoveAt(i); } }
        return road;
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
