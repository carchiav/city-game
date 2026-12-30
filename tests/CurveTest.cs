using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Curves of roads. Headless. A single straight or arc has to answer to the last bit as in 7.3 and as quickly (--part same, speed); a chain is measured against the same line cut into steps of 5 cm (--part chain).</summary>
public partial class CurveTest : Node3D
{
	readonly Random _r = new(8); int _bad; float F(float a, float b) => a + (b - a) * (float)_r.NextDouble();
	public override void _Ready() { try { string part = ShotRig.Arg("part"); if (string.IsNullOrEmpty(part)) part = "all"; if (part is "all" or "same") Same(); if (part is "all" or "chain") Chains(); if (part is "all" or "speed") Speed(); } catch (Exception e) { GD.Print("BAD  stopped: " + e); _bad++; } GD.Print(_bad == 0 ? "all fine" : $"PROBLEMS: {_bad}"); GetTree().Quit(); }
	void Bad(string s) { if (_bad++ < 25) GD.Print("BAD  " + s); }

	(Curve2, OldCurve2) Pair(float far)
	{
		var a = new Vector2(F(0, far), F(0, far)); if (_r.Next(2) == 0) { var b = a + new Vector2(F(-300, 300), F(-300, 300)); return (Curve2.Line(a, b), OldCurve2.Line(a, b)); }
		float r = F(12, 900), a0 = F(-3.2f, 3.2f), sw = F(-2.4f, 2.4f); return (Curve2.Arc(a, r, a0, sw), OldCurve2.Arc(a, r, a0, sw));
	}
	void Same()
	{
		int n = 0; for (int k = 0; k < 40000; k++)
		{
			var (c, o) = Pair(k % 2 == 0 ? 8000 : 70000); var (d, q) = Pair(k % 2 == 0 ? 8000 : 70000); float s = F(-5, c.Length + 5), s1 = F(s, c.Length); var p = c.At(F(0, c.Length)) + new Vector2(F(-90, 90), F(-90, 90));
			bool ok = c.Length == o.Length && c.A == o.A && c.B == o.B && c.At(s) == o.At(s) && c.Dir(s) == o.Dir(s) && c.Offset(s, 5) == o.Offset(s, 5) && c.Closest(p, out float e) == o.Closest(p, out float f) && e == f && c.Lateral(p, out float g) == o.Lateral(p, out float h) && g == h && c.Bounds(3) == o.Bounds(3);
			var u = c.Sub(s, s1); var v = o.Sub(s, s1); ok &= u.A == v.A && u.B == v.B && u.Length == v.Length && u.Sweep == v.Sweep; u = c.Reversed(); v = o.Reversed(); ok &= u.A == v.A && u.At(s) == v.At(s); if (!ok) Bad($"a single {(c.IsArc ? "arc" : "line")} differs from 7.3");
			var by = c.At(c.Length / 2) - d.At(d.Length / 2) + new Vector2(F(-60, 60), F(-60, 60)); d = d.IsArc ? Curve2.Arc(d.C + by, d.R, d.A0, d.Sweep) : Curve2.Line(d.A + by, d.B + by); q = q.IsArc ? OldCurve2.Arc(q.C + by, q.R, q.A0, q.Sweep) : OldCurve2.Line(q.A + by, q.B + by); var l0 = new List<(float, float)>(); var l1 = new List<(float, float)>(); Curve2.Intersect(c, d, l0); OldCurve2.Intersect(o, q, l1); n += l0.Count; if (!l0.SequenceEqual(l1)) Bad("crossings differ from 7.3");
		}
		GD.Print($"40,000 single curves and {n:N0} crossings compared with 7.3");
	}

	/// <summary>A road that winds: arcs of 15 to 800 m radius and straights, a few with a kink of up to 12 degrees.</summary>
	Curve2 Road(Vector2 at, bool kinks)
	{
		var l = new List<Curve2>(); var d = Curve2.Unit(F(-3, 3)); int n = _r.Next(2, 18); for (int i = 0; i < n; i++)
		{
			if (kinks && _r.Next(3) == 0) d = d.Rotated(F(-0.2f, 0.2f)); var c = _r.Next(3) == 0 ? Curve2.Line(at, at + d * F(4, 120)) : F(15, 800) is var r ? Curve2.ArcFrom(at, d, r, F(-1, 1) * Math.Min(1.6f, 120 / r)) : default; if (c.Length < 1) continue; l.Add(c); at = c.B; d = c.Dir(c.Length);
		}
		return l.Count < 2 ? Road(at, kinks) : Chain.Of(l);
	}
	void Chains()
	{
		const float step = 0.05f; int cross = 0; double worst = 0; for (int k = 0; k < 600; k++)
		{
			var c = Road(new Vector2(F(500, 7500), F(500, 7500)), k % 2 == 1); int n = (int)(c.Length / step); var dot = new Vector2[n + 1]; for (int i = 0; i <= n; i++) dot[i] = c.At(c.Length * i / n); bool kinks = k % 2 == 1; float walked = 0;
			for (int i = 1; i <= n; i++) { float gap = dot[i].DistanceTo(dot[i - 1]); walked += gap; if (gap > step * 1.1f + 0.004f) { Bad($"a gap of {gap:0.000} m"); break; } } if (MathF.Abs(walked - c.Length) > 0.01f * c.Length + 0.1f) Bad($"length {c.Length:0.00}, walked {walked:0.00}");
			for (int i = 0; i < 12; i++)
			{
				float s = F(0.3f, c.Length - 0.3f); var dir = (c.At(s + 0.25f) - c.At(s - 0.25f)).Normalized(); bool joint = Enumerable.Range(0, c.Count()).Any(q => MathF.Abs(c.Start(q) - s) < 0.4f); if (!joint && dir.Dot(c.Dir(s)) < 0.9996f) Bad("Dir is off"); if (!joint) { float turn = c.Dir(s - 0.2f).AngleTo(c.Dir(s + 0.2f)) / 0.4f; if (MathF.Abs(turn - c.Bend(s)) > 0.004f) Bad($"Bend says {c.Bend(s):0.0000}, measured {turn:0.0000}"); }
				var p = c.At(s) + new Vector2(F(-60, 60), F(-60, 60)); float near = 1e9f; foreach (var q in dot) near = Math.Min(near, q.DistanceTo(p)); float t = c.Closest(p, out float d); worst = Math.Max(worst, d - near); if (d > near + 0.003f || d < near - 0.06f || MathF.Abs(c.At(t).DistanceTo(p) - d) > 0.003f) Bad($"Closest {d:0.000}, by steps {near:0.000}");
				float side = F(-6, 6); var o = c.Offset(s, side); if (!joint && c.Piece(s) is var pc && (!pc.IsArc || pc.R > 20) && c.Closest(o, out float od) is var ot && MathF.Abs(ot - s) < 0.1f && MathF.Abs(c.Lateral(o, out _) - side) > 0.02f) Bad($"Lateral {c.Lateral(o, out _):0.00}, laid at {side:0.00}");
			}
			float a = F(0, c.Length * 0.6f), b = F(a + 1, c.Length); var sub = c.Sub(a, b); if (MathF.Abs(sub.Length - (b - a)) > 0.06f) Bad($"a part of {b - a:0.00} m came out {sub.Length:0.00}"); var back = c.Reversed(); var two = Chain.Of(new[] { c.Sub(0, a), c.Sub(a, c.Length) }); if (MathF.Abs(two.Length - c.Length) > 0.06f || two.Count() != c.Count() && a > 0.1f) Bad($"cut and joined again: {two.Count()} pieces of {c.Count()}, {two.Length:0.00} m of {c.Length:0.00}");
			for (int i = 0; i <= 20; i++) { float f = i / 20f; if (sub.At(sub.Length * f).DistanceTo(c.At(a + (b - a) * f)) > 0.05f) Bad("a part lies elsewhere"); if (back.At(c.Length * (1 - f)).DistanceTo(c.At(c.Length * f)) > 0.03f) Bad("turned round it lies elsewhere"); if (two.At(two.Length * f).DistanceTo(c.At(c.Length * f)) > 0.06f) Bad("joined again it lies elsewhere"); }
			var box = c.Bounds(0.05f); foreach (var q in dot) if (!box.HasPoint(q)) { Bad("Bounds is too small"); break; }
			var mid = c.At(c.Length * F(0.2f, 0.8f)); var dd = Curve2.Unit(F(-3, 3)) * 200; var line = k % 3 == 0 ? Road(mid - dd * 0.3f, false) : Curve2.Line(mid - dd, mid + dd); var hits = new List<(float sa, float sb)>(); Curve2.Intersect(c, line, hits);
			foreach (var (sa, sb) in hits) if (c.At(sa).DistanceTo(line.At(sb)) > 0.25f) Bad($"a crossing that is none: {c.At(sa).DistanceTo(line.At(sb)):0.00} m apart"); for (int i = 0; i < hits.Count; i++) for (int j = 0; j < i; j++) if (MathF.Abs(hits[i].sa - hits[j].sa) < 0.2f && MathF.Abs(hits[i].sb - hits[j].sb) < 0.2f) Bad("a crossing twice"); cross += hits.Count;
			if (!line.IsLine) continue; int found = 0; var nrm = Curve2.RightOf(line.Dir(0)); float was = (dot[0] - line.A).Dot(nrm); for (int i = 1; i <= n; i++) { float now = (dot[i] - line.A).Dot(nrm); if (was < 0 != now < 0 && (dot[i] - line.A).Dot(line.Dir(0)) is > 0.3f and < 399.7f) { found++; float s = c.Length * i / n; if (!hits.Any(h => MathF.Abs(h.sa - s) < 1.5f)) Bad($"a crossing missed at {s:0.0}"); } was = now; }
		}
		GD.Print($"600 chains measured, {cross} crossings, Closest at most {worst * 1000:0.0} mm off");
	}

	void Speed()
	{
		GD.Print($"bytes: single {System.Runtime.CompilerServices.Unsafe.SizeOf<OldCurve2>()} before, {System.Runtime.CompilerServices.Unsafe.SizeOf<Curve2>()} now"); const int n = 4096; var c = new Curve2[n]; var o = new OldCurve2[n]; var p = new Vector2[n]; for (int i = 0; i < n; i++) { (c[i], o[i]) = Pair(8000); p[i] = c[i].At(c[i].Length * 0.4f) + new Vector2(20, 9); }
		var chain = Enumerable.Range(0, 256).Select(_ => Road(new Vector2(4000, 4000), false)).ToArray(); double sum = 0;
		double Time(Action a) { a(); double best = 1e9; for (int k = 0; k < 25; k++) { var w = Stopwatch.StartNew(); a(); best = Math.Min(best, w.Elapsed.TotalMilliseconds); } return best * 1e6 / (n * 16); }
		for (int turn = 0; turn < 3; turn++)
		{
			double a0 = Time(() => { for (int k = 0; k < 16; k++) for (int i = 0; i < n; i++) sum += o[i].At(k).X; }), a1 = Time(() => { for (int k = 0; k < 16; k++) for (int i = 0; i < n; i++) sum += c[i].At(k).X; }), b0 = Time(() => { for (int k = 0; k < 16; k++) for (int i = 0; i < n; i++) sum += o[i].Closest(p[i], out _); }), b1 = Time(() => { for (int k = 0; k < 16; k++) for (int i = 0; i < n; i++) sum += c[i].Closest(p[i], out _); });
			double d0 = Time(() => { for (int k = 0; k < 16; k++) for (int i = 0; i < n; i++) sum += o[i].Offset(k, 4).X; }), d1 = Time(() => { for (int k = 0; k < 16; k++) for (int i = 0; i < n; i++) sum += c[i].Offset(k, 4).X; }), e1 = Time(() => { for (int k = 0; k < 16; k++) for (int i = 0; i < n; i++) sum += chain[i & 255].At(k * 20).X; }), f1 = Time(() => { for (int k = 0; k < 16; k++) for (int i = 0; i < n; i++) sum += chain[i & 255].Closest(p[i], out _); });
			GD.Print($"ns each, 7.3 and now: At {a0:0.0} {a1:0.0}   Offset {d0:0.0} {d1:0.0}   Closest {b0:0.0} {b1:0.0}   chains of {chain.Average(x => x.Count()):0.0} pieces: At {e1:0.0}, Closest {f1:0.0}");
		}
		if (sum == 0.5) GD.Print("");
	}
}