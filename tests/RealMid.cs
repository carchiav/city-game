using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

public partial class RealCity
{
    bool[] _assumed;
    /// <summary>Zones the map tool only assumed, because the map has the street but no buildings (tool/UsesAssumed.cs), have 100 added in the file. From here on they are zones like the others.</summary>
    void Assumed() { _assumed = new bool[_zone.Length]; for (int i = 0; i < _zone.Length; i++) if (_zone[i] is > 100 and < 200) { _zone[i] -= 100; _assumed[i] = true; } }
    void SayAssumed() { int n = _c.Buildings.Values.Count(b => Use(b.Center) is >= 0 and var u && _assumed[u]); Say($"{n} of the {_c.Buildings.Count} buildings are assumed: the map has their street but no outlines there"); }

    /// <summary>A curve must not leave the line of the map, or the fit is a circle of kilometers that only passes by both ends. Such a street keeps its ends and follows the map in between.</summary>
    void Circles()
    {
        int n = 0, left = 0; foreach (var s in _s)
        {
            if (s.Main || s.C == null || s.C.Count == 0) continue; float len = Along(s.P), was = Astray(s.C, s.P, len); if (was < 45) continue; n++; var a = s.C[0].A; var b = s.C[^1].B; var da = s.C[0].Dir(0); var db = s.C[^1].Dir(s.C[^1].Length); var ink = new List<Vector2>(s.P); ink[0] = a; ink[^1] = b; List<Curve2> best = null; float least = was;
            void Try(List<Curve2> t) { if (t == null || t.Count == 0) return; float m = Astray(t, s.P, len); if (m < least - 0.5f) { least = m; best = t; } } if (s.Link) { Try(Fit(ink, da, db, 30)); if (least > 14) Try(Fit(ink, da, null, 30)); if (least > 14) Try(Fit(ink, null, db, 30)); } if (least > 14) Try(Fit(ink, null, null, 20)); if (least > 14) Try(new() { Curve2.Line(a, b) });
            if (best != null) s.C = best; if (least > 45) left++; GD.Print($"   went astray: {s.T.Kind} {s.Name} from {a.Round()} to {b.Round()}, {len:0} m, by {was:0} m, now {least:0.0}");
        }
        Say($"{n} curves that went astray put back on the map, {left} still astray");
    }
    /// <summary>How far the curves get away from the line of the map: looked at from the curve, not only from the map.</summary>
    static float Astray(List<Curve2> l, List<Vector2> p, float len)
    {
        float all = l.Sum(c => c.Length), m = 0, step = Math.Max(5, all / 200); if (all > len * 2 + 200) m = all / 4; foreach (var c in l) for (float s = 0; s <= c.Length; s += step) { var q = c.At(s); float d = 1e9f; for (int i = 1; i < p.Count; i++) { var u = p[i] - p[i - 1]; float t = Math.Clamp((q - p[i - 1]).Dot(u) / Math.Max(1e-6f, u.LengthSquared()), 0, 1); d = Math.Min(d, q.DistanceTo(p[i - 1] + u * t)); } m = Math.Max(m, d); } return m;
    }
}