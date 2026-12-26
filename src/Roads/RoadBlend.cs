using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// Where one kind of road turns into another, such as an avenue into a highway: every lane runs on into its counterpart, lanes that end grow narrow and close,
/// and a raised median shrinks to the barrier or comes to a point. Seen along the way from the first arm to the second: t runs from 0 to 1, x is metres to the right.
/// </summary>
public sealed class RoadBlend
{
    readonly RoadNode _n; readonly Leg _a, _b; readonly Vector2 _p0, _p1, _d0, _d1; readonly bool _on; readonly List<(float own, float other, int ends)> _fa, _fb; readonly int _flow;
    public float Length => _a.Cut + _b.Cut;

    RoadBlend(RoadNode n) { _n = n; _a = n.Legs[0]; _b = n.Legs[1]; _p0 = _a.At(_a.Cut); _p1 = _b.At(_b.Cut); _d0 = -_a.Dir(_a.Cut); _d1 = _b.Dir(_b.Cut); _on = _a.Dir(0).Dot(_b.Dir(0)) < -0.9995f; _flow = _a.E.T.OneWay && _a.AtStart ? -1 : 1; _fa = Marks(_a.E.T, _b.E.T); _fb = Marks(_b.E.T, _a.E.T); }

    /// <summary>Null where the two don't go together: a sharp bend, or a one-way road meeting a two-way one. Where no round corner fits (RoadNode.Soft) it goes around wider bends too, kerbs and walkways included.</summary>
    public static RoadBlend Of(RoadNode n) => Of(n, n.Soft ? 0.01f : -0.955f);
    /// <summary>Two streets of different width that meet at a corner. The curbs there are laid like at any corner; this only carries the lanes around it.</summary>
    public static RoadBlend Corner(RoadNode n) => n.Shape == JunctionShape.Taper && n.Legs.Length == 2 && Array.TrueForAll(n.Legs, l => !l.E.T.Fast && l.E.T.HasWalk) && n.Legs[0].Dir(0).Dot(n.Legs[1].Dir(0)) is > -0.955f and < 0.35f ? Of(n, 0.35f) : null;
    static RoadBlend Of(RoadNode n, float least)
    {
        if (n.Shape != JunctionShape.Taper || n.Legs.Length != 2) return null; var (a, b) = (n.Legs[0], n.Legs[1]); var (s, t) = (a.E.T, b.E.T); if (s.IsPath || t.IsPath || s.IsRail || t.IsRail || s.OneWay != t.OneWay || s.OneWay && a.AtStart == b.AtStart || a.Dir(0).Dot(b.Dir(0)) > least) return null;
        foreach (var l in new[] { a, b }) for (int k = -1; k <= 1; k += 2) if (l.E.Extra(l.AtStart ? 0 : l.E.Length, k) > 0.1f) return null; return new(n);
    }

    static float Yellow(RoadType t) => t.MedianHalf <= 0 ? 0.13f : t.Fast ? t.MedianHalf - 0.14f : t.MedianHalf + 0.28f;
    /// <summary>The lines of one road from left to right, and where each of them lies on the other road. Where a freeway lane ends (1), its lines have closed on the edge of the narrower road (2) by the middle, and that edge runs on straight from there.</summary>
    static List<(float, float, int)> Marks(RoadType t, RoadType o)
    {
        var l = new List<(float, float, int)>(); if (t.OneWay) { bool m = t.Merges && o.Merges; float X(RoadType r, int i) => (i - r.Fwd * 0.5f) * r.LaneW; l.Add((-t.Asphalt, -o.Asphalt, 0)); for (int i = 0; i <= t.Fwd; i++) l.Add((X(t, i), X(o, Math.Min(i, o.Fwd)), m && t.Fwd > o.Fwd && i >= o.Fwd ? 1 : m && t.Fwd < o.Fwd && i == t.Fwd ? 2 : 0)); l.Add((t.Asphalt, o.Asphalt, 0)); return l; }
        float Y(RoadType r, int i) => Math.Min(r.Asphalt, r.MedianHalf + i * r.LaneW); var half = new List<(float, float)> { (Yellow(t), Yellow(o)) }; for (int i = 1; i <= t.Fwd; i++) half.Add((Y(t, i), Y(o, Math.Min(i, o.Fwd)))); if (half[^1].Item1 < t.Asphalt - 0.05f) half.Add((t.Asphalt, o.Asphalt)); else half[^1] = (t.Asphalt, o.Asphalt);
        for (int i = half.Count - 1; i >= 0; i--) l.Add((-half[i].Item1, -half[i].Item2, 0)); l.AddRange(half.Select(h => (h.Item1, h.Item2, 0))); return l;
    }

    public (Vector2 p, float y) At(float t, float x)
    {
        // Along the two roads themselves where one carries on from the other, else one soft bend that begins and ends in their directions.
        float s = t < 0.5f ? _a.Cut * (1 - 2 * t) : _b.Cut * (2 * t - 1); Vector2 m, d; if (_on) (m, d) = t < 0.5f ? (_a.At(s), -_a.Dir(s)) : (_b.At(s), _b.Dir(s));
        else { float far = _d0.Dot(_d1) > 0.955f ? Length / 3 : _p0.DistanceTo(_p1) * 0.38f; var c0 = _p0 + _d0 * far; var c1 = _p1 - _d1 * far; float u = 1 - t; m = _p0 * (u * u * u) + c0 * (3 * u * u * t) + c1 * (3 * u * t * t) + _p1 * (t * t * t); d = ((c0 - _p0) * (u * u) + (c1 - c0) * (2 * u * t) + (_p1 - c1) * (t * t)).Normalized(); } return (m + Curve2.RightOf(d) * x, (t < 0.5f ? _a : _b).Y(s));
    }
    static float Ease(float t) => t * t * (3 - 2 * t);
    /// <summary>Half the width of the asphalt, or of the whole road.</summary>
    public float Edge(float t) => Mathf.Lerp(_a.E.T.Asphalt, _b.E.T.Asphalt, Ease(t));
    public float Outer(float t) => Mathf.Lerp(_a.E.T.Half, _b.E.T.Half, Ease(t));

    /// <summary>"lies" gives the height where it is painted onto asphalt that is there already.</summary>
    public void Draw(RoadBuf m, float junction, float noPark, float kerbH, Func<Vector2, float> lies = null)
    {
        static Vector3 V(Vector2 p, float y) => new(p.X, y, p.Y); int k = m.Far ? 3 : Math.Max(6, (int)(Length / (lies != null ? 1.6f : 3)));
        foreach (bool first in new[] { true, false })
        {
            // Each half wears the paint of its own road, squeezed or stretched to fit.
            var leg = first ? _a : _b; var marks = first ? _fa : _fb; int side = (first ? !leg.AtStart : leg.AtStart) ? 1 : -1; if (leg.E.T.OneWay && _flow < 0 != side < 0) return;
            for (int j = 0; j + 1 < marks.Count; j++)
            {
                int prev = -1; for (int q = 0; q <= k; q++)
                {
                    float t = (first ? 0 : 0.5f) + 0.5f * q / k, e = Ease(t), s = first ? leg.Cut * (1 - 2 * t) : leg.Cut * (2 * t - 1), along = leg.AtStart ? s : leg.E.Length - s; float X((float own, float other, int ends) f) => f.ends == 2 ? f.own : Mathf.Lerp(f.own, f.other, f.ends == 1 ? Ease(Math.Min(1, 2 * (first ? t : 1 - t))) : first ? e : 1 - e);
                    var (f0, f1) = side > 0 ? (marks[j], marks[j + 1]) : (marks[j + 1], marks[j]); int v = -1; foreach (var f in new[] { f0, f1 }) { var (p, y) = At(t, X(f) * side); if (lies != null) y = lies(p); int i = m.Add(V(p, y), Vector3.Up, f.own, along, RoadMesher.SAsphalt, -1, (float)leg.E.T.Kind, 99, 99, junction + noPark); if (v < 0) v = i; }
                    if (prev >= 0) m.Quad(prev, prev + 1, v + 1, v); prev = v;
                }
            }
        }
        // The median: from kerb to kerb, down to the foot of the barrier, or to a point.
        float ma = Wide(_a.E.T), mb = Wide(_b.E.T); if (ma + mb <= 0) return; int last = -1; int steps = m.Far ? 5 : 16; static float Wide(RoadType t) => t.MedianHalf <= 0 ? 0 : t.Fast ? 0.32f : t.MedianHalf;
        for (int q = 0; q <= steps; q++)
        {
            float t = q / (float)steps, w = ma > 0 && mb > 0 ? Mathf.Lerp(ma, mb, Ease(t)) : ma > 0 ? ma * MathF.Sqrt(Math.Max(0, 1 - t / 0.6f)) : mb * MathF.Sqrt(Math.Max(0, 1 - (1 - t) / 0.6f)); var (l, y) = At(t, -w); if (lies != null) y = lies(l); var (r, _) = At(t, w); var o = r - l; var n = o.LengthSquared() > 1e-6f ? V(o.Normalized(), 0) : Vector3.Right; float h = w < 0.02f ? 0 : kerbH;
            int v = m.Add(V(l, y), -n, 0, 0, RoadMesher.SKerb, -1, 0, 99, 99, junction); m.Add(V(l, y + h), -n, 0, h, RoadMesher.SKerb, -1, 0, 99, 99, junction); m.Add(V(l, y + h), Vector3.Up, -w, t * Length, RoadMesher.SConcrete, -1, 0, 99, 99, junction); m.Add(V(r, y + h), Vector3.Up, w, t * Length, RoadMesher.SConcrete, -1, 0, 99, 99, junction); m.Add(V(r, y + h), n, 0, h, RoadMesher.SKerb, -1, 0, 99, 99, junction); m.Add(V(r, y), n, 0, 0, RoadMesher.SKerb, -1, 0, 99, 99, junction);
            if (last >= 0) for (int z = 0; z < 6; z += 2) m.Quad(last + z, last + z + 1, v + z + 1, v + z); last = v;
        }
    }
}
