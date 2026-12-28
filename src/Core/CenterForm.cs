using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// What a custom city center has beyond the others: an outline drawn by hand, how many meters anybody may build in it, and how that falls off towards the outline.
/// Never changes once made; whoever edits a center makes a new one, so an undo step can keep the old one.
/// </summary>
public sealed class CenterForm : IEquatable<CenterForm>
{
    public const int Dots = 5, MostPoints = 96; public const float TopMin = 15, TopMax = 250, Thin = 40, Glass = 100;
    /// <summary>The outline around the heart of the center, in meters from there.</summary>
    public readonly Vector2[] Line; public readonly float Top; /// <summary>The share of Top that is allowed at the heart, a quarter, half, three quarters of the way out, and at the outline.</summary>
    public readonly float[] Curve; readonly float _far, _deep;
    public static readonly (string name, float[] curve, string tip)[] Falls =
    {
        ("Peak", new[] { 1f, 0.76f, 0.54f, 0.34f, 0.16f }, "Tallest at the heart, down in a straight line"), ("Plateau", new[] { 1f, 1f, 0.97f, 0.85f, 0.45f }, "Equally tall nearly everywhere, then a short step down"),
        ("Spire", new[] { 1f, 0.52f, 0.30f, 0.20f, 0.14f }, "A few very tall towers in the middle, low around them"), ("Flat", new[] { 1f, 1f, 1f, 1f, 1f }, "The same limit up to the outline"),
    };
    public CenterForm(Vector2[] line, float top, float[] curve, float deep) { Line = line; Top = Math.Clamp(top, TopMin, TopMax); Curve = Enumerable.Range(0, Dots).Select(i => Math.Clamp(i < curve.Length ? curve[i] : 1, 0.05f, 1)).ToArray(); _deep = Math.Max(deep, 1); foreach (var p in line) _far = Math.Max(_far, p.Length()); }
    public CenterForm With(float? top = null, float[] curve = null) => new(Line, top ?? Top, curve ?? Curve, _deep);
    /// <summary>From the heart to the farthest corner.</summary>
    public float Far => _far;

    /// <summary>0 at the heart, 1 on the outline, more outside: how far a spot is from the outline, measured by the widest circle that fits in. So a long or bent shape has a ridge and not a cone.</summary>
    public float Away(Vector2 q)
    {
        float l = q.Length(); if (l > _far + 3 * _deep) return 1 + (l - _far) / _deep; float d = Edge(Line, q) / _deep; return Within(Line, q) ? Math.Clamp(1 - d, 0, 1) : 1 + d;
    }
    /// <summary>Meters allowed at a spot between 0 (heart) and 1 (outline), smooth between the dots of the curve and never beyond them.</summary>
    public float Roof(float away) => Top * Share(Curve, away);
    public static float Share(float[] c, float away)
    {
        float t = Math.Clamp(away, 0, 1) * (Dots - 1); int i = Math.Min((int)t, Dots - 2); t -= i; float a = c[i], b = c[i + 1]; float Lean(int k) { if (k == 0) return c[1] - c[0]; if (k == Dots - 1) return c[k] - c[k - 1]; float l = c[k] - c[k - 1], r = c[k + 1] - c[k]; return l * r <= 0 ? 0 : 2 * l * r / (l + r); }
        float m0 = Lean(i), m1 = Lean(i + 1), t2 = t * t, t3 = t2 * t; return Math.Clamp((2 * t3 - 3 * t2 + 1) * a + (t3 - 2 * t2 + t) * m0 + (-2 * t3 + 3 * t2) * b + (t3 - t2) * m1, Math.Min(a, b), Math.Max(a, b));
    }
    /// <summary>Also right for outlines with bays, which Poly.Contains is not.</summary>
    static bool Within(Vector2[] l, Vector2 q) { bool inside = false; for (int i = 0, j = l.Length - 1; i < l.Length; j = i++) if (l[i].Y > q.Y != l[j].Y > q.Y && q.X < (l[j].X - l[i].X) * (q.Y - l[i].Y) / (l[j].Y - l[i].Y) + l[i].X) inside = !inside; return inside; }
    static float Edge(Vector2[] line, Vector2 q) { float best = float.MaxValue; for (int i = 0, j = line.Length - 1; i < line.Length; j = i++) { Vector2 a = line[j], d = line[i] - a; float t = Math.Clamp((q - a).Dot(d) / Math.Max(d.LengthSquared(), 1e-6f), 0, 1); best = Math.Min(best, (a + d * t).DistanceSquaredTo(q)); } return MathF.Sqrt(best); }

    /// <summary>A center from a stroke of the mouse. Null when nothing is left that is wide enough for a block.</summary>
    public static Center? Draw(IReadOnlyList<Vector2> stroke, float top, float[] curve, float ring = City.Ring)
    {
        var l = Tidy(stroke); if (l.Length < 3) return null; var (heart, deep) = Heart(l); if (deep < Thin) return null; return new Center(heart, deep, CenterKind.Custom, ring, new CenterForm(l.Select(p => p - heart).ToArray(), top, curve, deep));
    }
    /// <summary>The middle of the widest circle that fits into an outline.</summary>
    static (Vector2 p, float deep) Heart(Vector2[] l)
    {
        Vector2 lo = l[0], hi = l[0]; foreach (var p in l) { lo = lo.Min(p); hi = hi.Max(p); } float step = Math.Max(hi.X - lo.X, hi.Y - lo.Y) / 40, best = -1; var at = l[0];
        for (int z = 0; z <= 40; z++) for (int x = 0; x <= 40; x++) Try(lo + new Vector2(x, z) * step); for (float s = step / 2; s > 1; s /= 2) { var from = at; for (int z = -2; z <= 2; z++) for (int x = -2; x <= 2; x++) Try(from + new Vector2(x, z) * s); } return (at, best);
        void Try(Vector2 q) { if (q.X > hi.X || q.Y > hi.Y || !Within(l, q)) return; float d = Edge(l, q); if (d > best) { best = d; at = q; } }
    }
    /// <summary>What a hand draws, made into one clean outline: loops where the line crossed itself fall away, and no more points stay than the shape needs.</summary>
    static Vector2[] Tidy(IReadOnlyList<Vector2> stroke)
    {
        var l = new List<Vector2>(); foreach (var p in stroke) if (l.Count == 0 || l[^1].DistanceTo(p) > 4) l.Add(p); while (l.Count > 3 && l[^1].DistanceTo(l[0]) < 4) l.RemoveAt(l.Count - 1); l = Thinned(l, 3); for (int round = 0; round < 60 && l.Count > 3; round++) { if (!Cross(l, out int i, out int j, out var x)) break; var loop = l.GetRange(i + 1, j - i); loop.Add(x); var rest = l.GetRange(0, i + 1); rest.Add(x); rest.AddRange(l.Skip(j + 1)); l = Poly.Area(loop) > Poly.Area(rest) ? loop : rest; }
        for (float off = 4; l.Count > MostPoints; off *= 1.4f) l = Thinned(l, off); return l.ToArray();
    }
    static bool Cross(List<Vector2> l, out int i, out int j, out Vector2 at)
    {
        int n = l.Count; for (i = 0; i < n; i++) for (j = i + 2; j < n; j++) { if (i == 0 && j == n - 1) continue; Vector2 a = l[i], r = l[i + 1] - a, b = l[j], s = l[(j + 1) % n] - b; float k = r.Cross(s); if (MathF.Abs(k) < 1e-6f) continue; float t = (b - a).Cross(s) / k, u = (b - a).Cross(r) / k; if (t > 0 && t < 1 && u > 0 && u < 1) { at = a + r * t; return true; } } i = j = 0; at = default; return false;
    }
    /// <summary>Leaves out every point that lies closer than that to the line between its neighbors.</summary>
    static List<Vector2> Thinned(List<Vector2> l, float off)
    {
        if (l.Count < 5) return l; int far = 0; for (int i = 1; i < l.Count; i++) if (l[i].DistanceTo(l[0]) > l[far].DistanceTo(l[0])) far = i; var keep = new bool[l.Count + 1]; keep[0] = keep[far] = true; Split(0, far); Split(far, l.Count); return Enumerable.Range(0, l.Count).Where(i => keep[i]).Select(i => l[i]).ToList();
        void Split(int a, int b) { if (b - a < 2) return; Vector2 p = l[a], q = l[b % l.Count]; int at = -1; float most = off; for (int i = a + 1; i < b; i++) { var d = q - p; float t = Math.Clamp((l[i] - p).Dot(d) / Math.Max(d.LengthSquared(), 1e-6f), 0, 1), w = (p + d * t).DistanceTo(l[i]); if (w > most) { most = w; at = i; } } if (at < 0) return; keep[at] = true; Split(a, at); Split(at, b); }
    }

    public static void Put(BinaryWriter w, CenterForm f) { w.Write((byte)(f?.Line.Length ?? 0)); if (f == null) return; foreach (var p in f.Line) { w.Write(p.X); w.Write(p.Y); } w.Write(f._deep); w.Write(f.Top); foreach (float x in f.Curve) w.Write(x); }
    public static CenterForm Get(BinaryReader r) { int n = r.ReadByte(); if (n == 0) return null; var l = new Vector2[n]; for (int i = 0; i < n; i++) l[i] = new(r.ReadSingle(), r.ReadSingle()); float deep = r.ReadSingle(), top = r.ReadSingle(); var c = new float[Dots]; for (int i = 0; i < Dots; i++) c[i] = r.ReadSingle(); return n < 3 ? null : new(l, top, c, deep); }
    public bool Equals(CenterForm o) => o != null && (ReferenceEquals(this, o) || Top == o.Top && _deep == o._deep && Curve.AsSpan().SequenceEqual(o.Curve) && Line.AsSpan().SequenceEqual(o.Line)); public override bool Equals(object o) => Equals(o as CenterForm); public override int GetHashCode() => HashCode.Combine(Top, _deep, Line.Length);
}