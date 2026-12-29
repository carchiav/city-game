using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Headless: the same shapes near the corner of the map and where downtown lies on the whole San Diego map. Every point is a multiple of 1/256 m, so both places hold it exactly and any difference comes from the sums.</summary>
public partial class FarOut : Node
{
    static readonly Vector2 Out = new(25824, 57742); readonly Random _r = new(3); int _bad;
    static Vector2 Q(Vector2 p) => new(MathF.Round(p.X * 256) / 256, MathF.Round(p.Y * 256) / 256); static Vector2[] Far(Vector2[] p) => p.Select(q => q + Out).ToArray();
    Vector2[] Shape(Vector2 mid, float size) { int n = _r.Next(3, 7); float t = _r.NextSingle() * 6.28f; var l = new Vector2[n]; for (int i = 0; i < n; i++) l[i] = Q(mid + Curve2.Unit(t + i * MathF.Tau / n) * size); return _r.Next(2) == 0 ? l : l.Reverse().ToArray(); }
    static float WasArea(Vector2[] p) { float a = 0; for (int i = 0; i < p.Length; i++) { var u = p[i]; var v = p[(i + 1) % p.Length]; a += u.X * v.Y - v.X * u.Y; } return a * 0.5f; }
    static float WasPen(Vector2[] a, Vector2[] b) { float best = 1e9f; for (int pass = 0; pass < 2; pass++) { var p = pass == 0 ? a : b; for (int i = 0; i < p.Length; i++) { var e = p[(i + 1) % p.Length] - p[i]; float l = e.Length(); if (l < 0.02f) continue; var n = new Vector2(-e.Y, e.X) / l; float a0 = 1e9f, a1 = -1e9f, b0 = 1e9f, b1 = -1e9f; foreach (var v in a) { float d = v.Dot(n); a0 = Math.Min(a0, d); a1 = Math.Max(a1, d); } foreach (var v in b) { float d = v.Dot(n); b0 = Math.Min(b0, d); b1 = Math.Max(b1, d); } best = Math.Min(best, Math.Min(a1 - b0, b1 - a0)); if (best <= 0) return best; } } return best; }
    void Row(string what, List<double> off, double most, int wrong = 0, bool now = true) { double worst = off.Count == 0 ? 0 : off.Max(); bool bad = now && (worst > most || wrong > 0); if (bad) _bad++; GD.Print($"{(bad ? "BAD " : "    ")} {what}: worst {worst:0.####}, on average {(off.Count == 0 ? 0 : off.Average()):0.#####}, {wrong} of {off.Count} answers different"); }

    public override void _Ready()
    {
        const int N = 20000; List<double> area = new(), areaWas = new(), pen = new(), penWas = new(), cen = new(), clip = new(), sub = new(), dist = new(), lat = new(); int sign = 0, signWas = 0, over = 0, overWas = 0, inside = 0;
        for (int k = 0; k < N; k++)
        {
            var a = Shape(Q(new(200, 200)), 2 + 30 * _r.NextSingle()); var b = Shape(Q(new(200 + 60 * (_r.NextSingle() - 0.5f), 200 + 60 * (_r.NextSingle() - 0.5f))), 2 + 30 * _r.NextSingle()); var fa = Far(a); var fb = Far(b); var p = Q(a[0].Lerp(b[0], _r.NextSingle()));
            area.Add(Math.Abs(Poly.Area(fa) - Poly.Area(a))); if (Math.Sign(Poly.SignedArea(fa)) != Math.Sign(Poly.SignedArea(a))) sign++; areaWas.Add(Math.Abs(Math.Abs(WasArea(fa)) - Poly.Area(a))); if (Math.Sign(WasArea(fa)) != Math.Sign(Poly.SignedArea(a))) signWas++;
            float x = Poly.Penetration(a, b), y = Poly.Penetration(fa, fb), z = WasPen(fa, fb); pen.Add(Math.Abs(Math.Max(x, 0) - Math.Max(y, 0))); penWas.Add(Math.Abs(Math.Max(x, 0) - Math.Max(z, 0))); if (x > 0.4f != y > 0.4f) over++; if (x > 0.4f != z > 0.4f) overWas++;
            cen.Add((Poly.Centroid(fa) - Out).DistanceTo(Poly.Centroid(a))); if (Poly.Contains(a, p) != Poly.Contains(fa, p + Out)) inside++; var n = Curve2.Unit(_r.NextSingle() * 6.28f); clip.Add(Math.Abs(Poly.Area(Poly.Clip(a, p, n)) - Poly.Area(Poly.Clip(fa, p + Out, n)))); sub.Add(Math.Abs(Poly.Area(Poly.Subtract(a, b)) - Poly.Area(Poly.Subtract(fa, fb))));
        }
        Row("area as it was, m2", areaWas, 0, signWas, false); Row("area", area, 0.01, sign); Row("overlap as it was, m", penWas, 0, overWas, false); Row("overlap", pen, 0.001, over); Row("middle of a shape", cen, 0.01); Row("point in a shape", new(new double[N]), 0, inside); Row("shape cut by a line, m2", clip, 1.5); Row("shape cut out of another, m2", sub, 3);
        // curves: lines, arcs and what is made of them
        var hits = new List<double>(); int lost = 0; var way = new List<double>(); int ways = 0; Curve2 Any(bool far, Vector2 p, float dir, float r, float turn, float len, bool arc) { if (far) p += Out; return arc ? Curve2.ArcFrom(p, Curve2.Unit(dir), r, turn) : Curve2.Line(p, p + Curve2.Unit(dir) * len); }
        for (int k = 0; k < N; k++)
        {
            Vector2 p = Q(new(300 * _r.NextSingle() + 400, 300 * _r.NextSingle() + 400)), q = Q(new(300 * _r.NextSingle() + 400, 300 * _r.NextSingle() + 400)); float d1 = 6.28f * _r.NextSingle(), d2 = 6.28f * _r.NextSingle(), r1 = 20 + 600 * _r.NextSingle(), r2 = 20 + 600 * _r.NextSingle(), t1 = 2 * (_r.NextSingle() - 0.5f), t2 = 2 * (_r.NextSingle() - 0.5f), l1 = 20 + 300 * _r.NextSingle(), l2 = 20 + 300 * _r.NextSingle(); bool a1 = _r.Next(2) == 0, a2 = _r.Next(2) == 0;
            var a = Any(false, p, d1, r1, t1, l1, a1); var b = Any(false, q, d2, r2, t2, l2, a2); var fa = Any(true, p, d1, r1, t1, l1, a1); var fb = Any(true, q, d2, r2, t2, l2, a2); var h = new List<(float sa, float sb)>(); var fh = new List<(float sa, float sb)>(); Curve2.Intersect(a, b, h); Curve2.Intersect(fa, fb, fh); if (h.Count != fh.Count) lost++; else for (int i = 0; i < h.Count; i++) hits.Add((a.At(h[i].sa) + Out).DistanceTo(fa.At(fh[i].sa)));
            a.Closest(q, out float near); fa.Closest(q + Out, out float farOff); dist.Add(Math.Abs(near - farOff)); lat.Add(Math.Abs(Math.Abs(a.Lateral(q, out _)) - Math.Abs(fa.Lateral(q + Out, out _))));
            var s = PathMaker.Smooth(p, Curve2.Unit(d1), q, Curve2.Unit(d2)); var fs = PathMaker.Smooth(p + Out, Curve2.Unit(d1), q + Out, Curve2.Unit(d2)); if ((s?.Count ?? 0) != (fs?.Count ?? 0)) ways++; else if (s != null) way.Add(Math.Abs(s.Sum(c => c.Length) - fs.Sum(c => c.Length)));
        }
        Row($"crossings of roads, m along, {lost} pairs with another number of crossings", hits, 0.5); if (lost > N / 1000) { _bad++; GD.Print("BAD  too many crossings differ"); } Row("distance to a road", dist, 0.03); Row("distance to its side", lat, 0.03); Row($"length of a smooth way, {ways} of another kind", way, 0.5); if (ways > N / 1000) { _bad++; GD.Print("BAD  too many ways differ"); }
        // centers, land and chance
        var stroke = Enumerable.Range(0, 40).Select(i => Q(new Vector2(900, 900) + Curve2.Unit(i * 0.157f) * (300 + 80 * MathF.Sin(i * 0.5f)))).ToArray(); var ca = CenterForm.Draw(stroke, 150, new[] { 1f, 0.8f, 0.6f, 0.4f, 0.2f }).Value; var cb = CenterForm.Draw(Far(stroke), 150, new[] { 1f, 0.8f, 0.6f, 0.4f, 0.2f }).Value; var away = new List<double>(); for (int k = 0; k < 4000; k++) { var p = Q(new(500 + 800 * _r.NextSingle(), 500 + 800 * _r.NextSingle())); away.Add(Math.Abs(ca.Away(p) - cb.Away(p + Out))); } Row("how far out in a drawn center", away, 0.01);
        double Spread(Vector2 at, float k) { var v = new HashSet<float>(); for (int i = 0; i < 4000; i++) v.Add(EnvNoise.Fbm((at.X + _r.NextSingle() * 3000) / k, (at.Y + _r.NextSingle() * 3000) / k, 41, 2)); return v.Count / 4000.0; } GD.Print($"     different values of the land noise: near {Spread(new(100, 100), 95):0.00}, far {Spread(Out, 95):0.00}");
        GD.Print(_bad == 0 ? "OK   nothing depends on where it lies" : $"BAD  {_bad} things depend on where they lie"); GetTree().Quit();
    }
}