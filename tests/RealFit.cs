using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

public partial class RealCity
{
    /// <summary>
    /// A street as few arcs and straights as keep to the line of the map, chosen over its whole length at once: every place on it may be a joint, what lies between two joints is one curve or two,
    /// and pieces under 25 m, tight bends and distance from the map cost something. Null when nothing fits.
    /// </summary>
    static List<Curve2> Few(List<Vector2> p, float least, float give)
    {
        float l = Along(p); if (l < 30) return null; int n = Math.Max(2, (int)MathF.Round(l / 9)), fine = 3; float step = l / n; var at = new Vector2[n * fine + 1]; { int k = 1; float s = 0; for (int i = 0; i <= n * fine; i++) { float want = l * i / (n * fine); while (k < p.Count - 1 && s + p[k].DistanceTo(p[k - 1]) < want) { s += p[k].DistanceTo(p[k - 1]); k++; } float d = p[k].DistanceTo(p[k - 1]); at[i] = p[k - 1].Lerp(p[k], d < 1e-4f ? 0 : Math.Clamp((want - s) / d, 0, 1)); } at[^1] = p[^1]; }
        Vector2 Way(int i, int r) => (at[Math.Min(at.Length - 1, i * fine + r)] - at[Math.Max(0, i * fine - r)]).Normalized();
        var dir = new Vector2[n + 1]; for (int i = 0; i <= n; i++) dir[i] = Way(i, 4); var cost = new float[n + 1]; Array.Fill(cost, 1e9f); cost[0] = 0; var from = new int[n + 1]; var how = new List<Curve2>[n + 1]; int far = Math.Max(5, (int)(420 / step));
        for (int j = 1; j <= n; j++) for (int i = Math.Max(0, j - far); i < j; i++)
        {
            if (cost[i] > 1e8f) continue; bool a = i == 0, b = j == n; if (!a && (j - i) * step < 17) continue; var u = at[i * fine]; var v = at[j * fine]; if (u.DistanceTo(v) < 4) continue;
            void Try(List<Curve2> t) { if (t == null) return; float c = Price(t, i, j); if (cost[i] + c < cost[j]) { cost[j] = cost[i] + c; from[j] = i; how[j] = t; } }
            void One(Curve2? t) { if (t is { } q) Try(new() { q }); }
            if (a && b) { One(Curve2.Line(u, v)); One(Three(u, at[(i + j) * fine / 2], v)); } else if (a) One(PathMaker.Tangent(v, -dir[j], u)?.Reversed()); else if (b) One(PathMaker.Tangent(u, dir[i], v)); else if (PathMaker.Tangent(u, dir[i], v) is { } q && q.Dir(q.Length).Dot(dir[j]) > 0.9992f) One(q);
            if ((j - i) * step < 34 && !(a && b)) continue; foreach (var x in a ? new[] { dir[0], Way(0, 9), Way(0, 15) } : new[] { dir[i] }) foreach (var y in b ? new[] { dir[n], Way(n, 9), Way(n, 15) } : new[] { dir[j] }) Try(PathMaker.Biarc(u, x, v, y));
        }
        if (cost[n] > 1e8f) return null; var o = new List<Curve2>(); for (int j = n; j > 0; j = from[j]) o.InsertRange(0, how[j]); return o;
        float Price(List<Curve2> t, int i, int j)
        {
            float c = 0; foreach (var q in t) { if (q.Length < 3 || q.IsArc && (q.R < least || MathF.Abs(q.Sweep) > 2.8f)) return 1e9f; c += 1 + (q.Length < 27 ? 2.5f + (27 - q.Length) * 0.05f : 0); } float worst = 0; for (int k = i * fine + 1; k < j * fine; k++) { float m = 1e9f; foreach (var q in t) { q.Closest(at[k], out float d); m = Math.Min(m, d); } if (m > give) return 1e9f; worst = Math.Max(worst, m); } return c + worst / give * 0.8f;
        }
    }
}