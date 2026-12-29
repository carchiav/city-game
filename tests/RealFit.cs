using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

public partial class RealCity
{
    /// <summary>A street of the map as few arcs and straights: close to the map if that leaves no short piece, a little further off if that gets rid of one.</summary>
    static List<Curve2> Pieces(List<Vector2> p, RoadType t)
    {
        float least = Math.Max(t.Half + 5, t.MinRadius), l = Along(p); if (l < 30) return Stub(p, least); int Short(List<Curve2> c) => c == null ? 99 : c.Count(q => q.Length < 25);
        var best = Few(p, t, least, 2.6f); foreach (float give in new[] { 3.6f, 4.8f }) { if (Short(best) == 0) break; if (Few(p, t, least, give) is { } c && Short(c) < Short(best)) best = c; } /* bends sharper than this road can take: off the map there, and only there */ return best ?? Few(p, t, t.Half + 4.5f, 11) ?? Few(p, t, t.Half + 4.5f, 24) ?? Fit(p, null, null, least);
    }
    /// <summary>Under 30 m there is one piece, whatever the map says.</summary>
    static List<Curve2> Stub(List<Vector2> p, float least) { var a = p[0]; var b = p[^1]; if (Off(p, a, b) < 3 || Three(a, At(p, Along(p) / 2).p, b) is not { } c || c.IsArc && (c.R < least || MathF.Abs(c.Sweep) > 2.6f)) return new() { Curve2.Line(a, b) }; return new() { c }; }

    /// <summary>A place on the street where two pieces may meet. Smooth ones have a direction; at a corner the pieces come from anywhere, and the game rounds it off by itself (RoadMesher.BendArc), so a bend there needs no piece of its own. The corner of a round bend lies outside of it.</summary>
    sealed class Spot { public Vector2 P; public Vector2 D; public bool Free, End; public int At; public readonly List<Way> In = new(); }
    /// <summary>The best way so far that arrives at a spot with this last piece.</summary>
    sealed class Way { public float Cost; public Way From; public Spot To; public List<Curve2> C; }

    /// <summary>
    /// A street as few arcs and straights as keep to the line of the map, chosen over its whole length at once: every place on it may be a joint or a corner, what lies between two of them is one curve or two,
    /// and pieces under 25 m, tight bends and distance from the map cost something. Null when nothing fits.
    /// </summary>
    static List<Curve2> Few(List<Vector2> p, RoadType type, float least, float give)
    {
        float l = Along(p); if (l < 30) return null; const int fine = 3; int n = Math.Max(2, (int)MathF.Round(l / 9)), last = n * fine; float step = l / n, tiny = step / fine, reach = type.Half * 2.2f + 6; var at = new Vector2[last + 1]; { int k = 1; float s = 0; for (int i = 0; i <= last; i++) { float want = l * i / last; while (k < p.Count - 1 && s + p[k].DistanceTo(p[k - 1]) < want) { s += p[k].DistanceTo(p[k - 1]); k++; } float d = p[k].DistanceTo(p[k - 1]); at[i] = p[k - 1].Lerp(p[k], d < 1e-4f ? 0 : Math.Clamp((want - s) / d, 0, 1)); } at[^1] = p[^1]; }
        Vector2 Dir(int i, int r) => (at[Math.Min(last, i * fine + r)] - at[Math.Max(0, i * fine - r)]).Normalized();
        var spots = new List<Spot>[n + 1]; for (int i = 0; i <= n; i++)
        {
            var o = spots[i] = new(); var q = at[i * fine]; bool end = i == 0 || i == n; o.Add(new() { P = q, D = Dir(i, 4), At = i, End = end }); if (end) continue; o.Add(new() { P = q, At = i, Free = true });
            foreach (int w in new[] { 3, 5, 8 })
            {   // where the street before the bend and the street behind it would meet
                int a = i * fine - w, b = i * fine + w; if (a < 2 || b > last - 2) break; var da = (at[a] - at[a - 2]).Normalized(); var db = (at[b + 2] - at[b]).Normalized(); float det = da.Cross(db); if (MathF.Abs(det) < 0.12f) continue; var x = at[a] + da * ((at[b] - at[a]).Cross(db) / det); float d = x.DistanceTo(q); if (d < 1 || d > 11 || (x - at[a]).Dot(da) < 0 || (at[b] - x).Dot(db) < 0 || o.Exists(z => z.Free && z.P.DistanceTo(x) < 1)) continue; o.Add(new() { P = x, At = i, Free = true });
            }
        }
        spots[0][0].In.Add(new() { To = spots[0][0] }); int far = Math.Max(5, (int)(700 / step)); for (int j = 1; j <= n; j++) for (int i = Math.Max(0, j - far); i < j; i++) foreach (var u in spots[i]) foreach (var v in spots[j])
        {
            if (u.In.Count == 0) continue; float gap = u.P.DistanceTo(v.P); if (gap < 4 || !(u.End && v.End) && (j - i) * step < 14) continue; bool a = u.End || u.Free, b = v.End || v.Free;
            if (a && b) { One(Curve2.Line(u.P, v.P)); if (gap > 20) One(Three(u.P, at[(i + j) * fine / 2], v.P)); } else if (a) One(PathMaker.Tangent(v.P, -v.D, u.P)?.Reversed()); else if (b) One(PathMaker.Tangent(u.P, u.D, v.P)); else if (PathMaker.Tangent(u.P, u.D, v.P) is { } q && q.Dir(q.Length).Dot(v.D) > 0.9992f) One(q);
            if (u.Free || v.Free || (j - i) * step < 40 && !(u.End && v.End) || (j - i) * step > 420) continue; foreach (var x in u.End ? new[] { u.D, Dir(0, 9), Dir(0, 15) } : new[] { u.D }) foreach (var y in v.End ? new[] { v.D, Dir(n, 9), Dir(n, 15) } : new[] { v.D }) Try(PathMaker.Biarc(u.P, x, v.P, y));
            void One(Curve2? t) { if (t is { } q) Try(new() { q }); }
            void Try(List<Curve2> t)
            {
                if (t == null) return; float c = Price(t, u, v); if (c > 1e8f) return; int most = v.Free ? 12 : 1; float all = v.In.Count == most ? v.In[^1].Cost : 1e8f; Way from = null; foreach (var w in u.In) { if (w.Cost + c >= all) break; /* the cheapest come first */ float x = w.Cost + c + (u.Free ? Corner(w.C[^1], t[0], u) : 0); if (x < all) { all = x; from = w; } } if (from == null) return; int k = v.In.FindIndex(z => z.Cost > all); v.In.Insert(k < 0 ? v.In.Count : k, new() { Cost = all, From = from, To = v, C = t }); if (v.In.Count > most) v.In.RemoveAt(most);
            }
        }
        var won = spots[n][0].In.FirstOrDefault(); if (won == null) return null; var r = new List<Curve2>(); for (; won.C != null; won = won.From) r.InsertRange(0, won.C); return r;

        float Price(List<Curve2> t, Spot u, Spot v)
        {
            float c = 0, len = 0; foreach (var q in t) { if (q.Length < 3 || q.IsArc && (q.R < least || MathF.Abs(q.Sweep) > 3.1f)) return 1e9f; len += q.Length; c += 1 + (q.Length < 27 ? 4 + (27 - q.Length) * 0.05f : 0) + (q.IsArc && q.R < type.Half + 20 ? 0.4f : 0); }
            // next to a corner the game draws something else: Corner() looks at that
            float skip = Math.Min(reach, len * 0.45f); int k0 = u.At * fine + 1 + (u.Free ? (int)(skip / tiny) : 0), k1 = v.At * fine - 1 - (v.Free ? (int)(skip / tiny) : 0); bool Far(int k, out float m) { m = 1e9f; foreach (var q in t) { q.Closest(at[k], out float d); m = Math.Min(m, d); } return m > give; }
            if (k1 > k0 + 4) foreach (int k in new[] { (k0 + k1) / 2, (k0 * 3 + k1) / 4, (k0 + k1 * 3) / 4 }) if (Far(k, out _)) return 1e9f; float worst = 0; for (int k = k0; k <= k1; k++) { if (Far(k, out float m)) return 1e9f; worst = Math.Max(worst, m); } return c + Math.Min(worst, 3.6f) / Math.Min(give, 3.6f) * 0.8f + Math.Max(0, worst - 3.6f) * 1.5f;
        }
        // What the game will make of two pieces that meet here at an angle.
        float Corner(in Curve2 x, in Curve2 y, Spot u)
        {
            float cos = x.Dir(x.Length).Dot(y.Dir(0)); if (cos < -0.25f) return 1e9f; if (cos > 0.9996f) return 0; float cut = Math.Min(reach, Math.Min(x.Length, y.Length) * 0.45f); var a = x.At(x.Length - cut); var b = y.At(cut); var d = x.Dir(x.Length - cut); var e = y.Dir(cut); float th = MathF.Atan2(d.Cross(e), d.Dot(e)), turn = Math.Max(0.02f, MathF.Abs(th)), r = a.DistanceTo(b) / (2 * MathF.Sin(turn / 2)); if (r < least) return 1e9f; var arc = Curve2.ArcFrom(a, d, r, MathF.Sign(th) * turn); if (arc.B.DistanceTo(b) > 0.2f) return 1e9f;
            var one = x.Sub(0, x.Length - cut); var two = y.Sub(cut, y.Length); int w = (int)(cut / tiny) + 2; float worst = 0; for (int k = Math.Max(0, u.At * fine - w); k <= Math.Min(last, u.At * fine + w); k++) { arc.Closest(at[k], out float m); if (m > worst) { one.Closest(at[k], out float m1); two.Closest(at[k], out float m2); worst = Math.Max(worst, Math.Min(m, Math.Min(m1, m2))); } } return worst > give + 1.2f ? 1e9f : 0.25f + Math.Min(worst, 4.8f) / Math.Min(give, 3.6f) * 0.6f + Math.Max(0, worst - 4.8f) * 1.5f;
        }
    }
    /// <summary>A road that is still too steep, mostly on its way up to a bridge or down from one, may leave the ground for longer: it and what follows it hold on to the land less.</summary>
    void Ease()
    {
        bool Steep(Pc p) { for (int i = 1; i < p.Y.Length; i++) if (MathF.Abs(p.Y[i] - p.Y[i - 1]) > p.S.T.MaxGrade * p.Ds) return true; return false; }
        var l = _p.Where(Steep).ToList(); foreach (var p in l) { p.Pull = Math.Min(p.Pull, 0.3f) * 0.3f; foreach (var n in new[] { p.A, p.B }) foreach (var (q, _) in n.L) q.Pull = Math.Min(q.Pull, 0.3f); }
    }

    /// <summary>--only curves: how well the streets follow the map, and in how many pieces, without building anything.</summary>
    void Curves()
    {
        float worst = 0; double sum = 0; int n = 0, off = 0, corners = 0, kink = 0; var say = new List<string>(); foreach (var s in _s)
        {
            if (s.Link || s.Main) continue; var all = new List<Curve2>(s.C); for (int i = all.Count - 1; i > 0; i--) { var x = s.C[i - 1]; var y = s.C[i]; float cos = x.Dir(x.Length).Dot(y.Dir(0)); if (cos > 0.9994f) continue; corners++; float cut = Math.Min(s.T.Half * 2.2f + 6, Math.Min(x.Length, y.Length) * 0.45f); var a = x.At(x.Length - cut); var b = y.At(cut); var d = x.Dir(x.Length - cut); var e = y.Dir(cut); float th = MathF.Atan2(d.Cross(e), d.Dot(e)); var arc = Curve2.ArcFrom(a, d, a.DistanceTo(b) / (2 * MathF.Sin(MathF.Abs(th) / 2)), th); if (arc.B.DistanceTo(b) > 0.3f) kink++; all[i] = all[i].Sub(cut, all[i].Length); all.Insert(i, arc); all[i - 1] = all[i - 1].Sub(0, all[i - 1].Length - cut); }
            float len = Along(s.P), m = 0; var at = Vector2.Zero; for (float q = 0; q < len; q += 5) { var p = At(s.P, q).p; float k = all.Min(c => { c.Closest(p, out float d); return d; }); sum += k; n++; if (k > m) { m = k; at = p; } } worst = Math.Max(worst, m); if (m > 5) { off++; if (say.Count < 400) say.Add($"   {s.T.Kind} {s.Name} ({at.X:0},{at.Y:0}) {m:0.0} m off, {s.C.Count} pieces, {len:0} m"); }
        }
        var own = _s.Where(s => !s.Link && !s.Main).ToList(); var l = own.SelectMany(s => s.C.Select(c => (s, c))).ToList(); var tiny = l.Where(x => x.c.Length < 25).ToList(); Say($"CURVES: {own.Count} streets, {l.Count} pieces, {tiny.Count} under 25 m ({tiny.Count(x => x.s.C.Count == 1)} whole streets, {tiny.Count(x => x.c.Length < 12)} under 12), {corners} corners ({kink} uneven), {sum / n:0.00} m from the map on average, {worst:0.0} at most, {off} streets more than 5 m"); foreach (var t in say.OrderBy(t => t.GetHashCode()).Take(25)) GD.Print(t); foreach (var (s, c) in tiny.Where((_, i) => i % Math.Max(1, tiny.Count / 40) == 0)) GD.Print($"   short: {s.T.Kind} {s.Name} at ({c.At(c.Length / 2).X:0},{c.At(c.Length / 2).Y:0}) {c.Length:0} of {Along(s.P):0} m in {s.C.Count}, radius {c.R:0}, sweep {Mathf.RadToDeg(c.Sweep):0}");
    }
}
