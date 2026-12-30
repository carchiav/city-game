using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

public partial class RealCity
{
    /// <summary>
    /// Where an exit ends and an onramp begins on the same side of a street, the map has two one-way roads a few meters apart, and the game two junctions with no room between them.
    /// They become one avenue with a junction of its own, and part into exit and onramp a little way out, as at the interchanges a player builds.
    /// </summary>
    void Twins()
    {
        const float half = 8; /* where the two halves of the avenue are: RoadTool.OwnHalf */ int n = 0; var why = new Dictionary<string, List<string>>(); void No(string s, Kn k) { if (!why.TryGetValue(s, out var l)) why[s] = l = new(); l.Add($"{k.P.X:0},{k.P.Y:0}"); }
        static bool Ground(Kn k) => !k.Edge && k.S.Any(s => !s.Link) && !k.S.Any(s => s.T.Fast && !s.Link); static bool Ramp(St s) => s.Link && !s.Branch && s.T.Kind is RoadKind.Ramp or RoadKind.HighwayNarrow && s.A != s.B; static Vector2 Out(St s, Kn k) { float l = Along(s.P), d = Math.Min(40, l); return ((s.A == k ? At(s.P, d).p : At(s.P, l - d).p) - k.P).Normalized(); }
        foreach (var off in _s.Where(s => Ramp(s) && Ground(s.B)).ToList())
        {
            var k1 = off.B; if (!Ground(k1)) continue; var pairs = k1.S.Where(s => Ramp(s) && s.A == k1).Select(on => (on, by: (St)null)).ToList(); foreach (var s in k1.S.Where(s => !s.Link && s.A != s.B && Along(s.P) <= 95)) { var k2 = s.A == k1 ? s.B : s.A; if (Ground(k2)) pairs.AddRange(k2.S.Where(q => Ramp(q) && q.A == k2).Select(q => (q, s))); }
            float lo = Along(off.P); Vector2 Po(float d) => At(off.P, lo - d).p; foreach (var (on, by) in pairs.OrderBy(q => Po(50).DistanceTo(At(q.on.P, 50).p)))
            {
                var k2 = on.A; float ln = Along(on.P); Vector2 Pn(float d) => At(on.P, d).p; var uo = Out(off, k1); var un = Out(on, k2); if (uo.Dot(un) < 0.2f) continue; if (by != null) { var t = (k2.P - k1.P).Normalized(); float a = t.Cross(uo), b = t.Cross(un); if (a * b < 0 || Math.Min(MathF.Abs(a), MathF.Abs(b)) < 0.3f) continue; }
                if (Math.Min(lo, ln) < 130) { No("too short", k1); GD.Print($"   no avenue at {k1.P.Round()}: too short, {off.Name} {lo:0} m / {on.Name} {ln:0} m"); continue; } var u = (uo + un).Normalized(); if ((Pn(60) - Po(60)).Dot(Curve2.RightOf(u)) < 2) { No("the wrong way around", k1); continue; }
                (float cost, Kn k, float d, Vector2 e, List<Curve2> go, float dg, List<Curve2> come, float dc) best = (1e9f, null, 0, default, null, 0, null, 0); string no = "too far apart", what = ""; foreach (var k in by == null ? new[] { k1 } : new[] { k1, k2 }) for (float d = 45; d <= Math.Min(125, Math.Min(lo, ln) - 85); d += 5)
                {
                    var e = (Po(d) + Pn(d)) / 2; float gap = Po(d).DistanceTo(Pn(d)), len = e.DistanceTo(k.P); if (gap > 80 || len < 45 || len > 130) continue; var v = (e - k.P) / len; float cost = gap * 0.6f + MathF.Abs(len - 75) * 0.3f + (k.S.Count(s => s != off && s != on) > 2 || by == null ? 0 : 12) + (k.Lights ? 0 : 6); if (cost >= best.cost) continue;
                    if (k.S.Any(s => s != off && s != on && Out(s, k).Dot(v) > 0.6f)) { no = "another street in between"; continue; } float lv = 0; for (float q = 0; q < d + 60; q += 6) lv = Math.Max(lv, Math.Max(Math.Abs(Level(off, Math.Max(0, lo - q - 1))), Math.Abs(Level(on, Math.Min(ln - 0.5f, q + 1))))); if (lv > 0) { no = "on a bridge"; continue; }
                    if (Strand(e + Curve2.RightOf(v) * half, v, Pn, ln, d, out float dg) is not { } go || Strand(e - Curve2.RightOf(v) * half, v, Po, lo, d, out float dc) is not { } come) { if (no == "too far apart") no = "too sharp a bend"; continue; } if (go[^1].B.DistanceTo(come[^1].B) < 9) { no = "the two stay side by side"; continue; }
                    bool free = true; string block = ""; foreach (var s in _s) { if (!free) break; if (s == off || s == on || s.A == k1 || s.B == k1 || s.A == k2 || s.B == k2 || s.P[0].DistanceTo(e) > 900 && s.P[^1].DistanceTo(e) > 900) continue; float ls = Along(s.P); for (float q = 0; q <= ls && free; q += 6) { var p = At(s.P, q).p; if (p.DistanceTo(e) > 160) { q += 60; continue; } float t = Math.Clamp((p - k.P).Dot(v), 20, len); if (p.DistanceTo(k.P + v * t) < 16 + s.T.Half + 1) { free = false; block = $"{s.T.Kind} {s.Name}"; } } } if (!free) { no = "another road in the way"; what = " " + block; continue; }
                    best = (cost, k, d, e, go, dg, come, dc);
                }
                if (best.k == null) { No(no, k1); GD.Print($"   no avenue at {k1.P.Round()}: {no}{what}, {off.Name} {lo:0} m / {on.Name} {ln:0} m, at 50, 80, 110 m {Po(50).DistanceTo(Pn(50)):0} {Po(80).DistanceTo(Pn(80)):0} {Po(110).DistanceTo(Pn(110)):0} m apart{(by == null ? "" : $", {k1.P.DistanceTo(k2.P):0} m between them")}"); continue; } n++; Join(off, on, best.k, best.e, best.go, best.dg, best.come, best.dc); foreach (var k in new[] { k1, k2 }) if (k != best.k) { best.k.Lights |= k.Lights; Fuse(k); } best.k.Set = 0; if (n <= 400) GD.Print($"   twin ramps at {best.k.P.Round()}: {off.Name} / {on.Name}, avenue {best.k.P.DistanceTo(best.e):0} m{(by == null ? "" : $", were {k1.P.DistanceTo(k2.P):0} m apart")}"); break;
            }
        }
        Say($"{n} pairs of exit and onramp leave their street as one avenue; not: " + string.Join("; ", why.OrderByDescending(w => w.Value.Count).Select(w => $"{w.Value.Count} {w.Key} ({string.Join(" ", w.Value.Take(8))})")));

        // One bend from the end of the avenue to the line of the ramp, which it meets in the ramp's own direction; two where the ramp lies too close to the other one.
        static List<Curve2> Strand(Vector2 a, Vector2 v, Func<float, Vector2> at, float all, float d, out float far)
        {
            Curve2? won = null; float top = 0.955f; far = 0; for (float q = d + 26; q <= Math.Min(d + 95, all - 60); q += 3)
            {
                var b = at(q); if ((b - a).Dot(v) < 20 || PathMaker.Tangent(a, v, b) is not { } c || c.Length > 115 || c.IsArc && (c.R < 32 || MathF.Abs(c.Sweep) > 1.7f)) continue; float dot = c.Dir(c.Length).Dot((at(q + 6) - at(q - 6)).Normalized()); if (dot < top + (won == null ? 0 : 0.004f)) continue; won = c; top = dot; far = q; if (dot > 0.998f) break;
            }
            if (won is { } one) return new() { one };
            for (float q = d + 48; q <= Math.Min(d + 110, all - 60); q += 6) { var b = at(q); var go = (at(q + 6) - at(q - 6)).Normalized(); if (go.Dot(v) < 0.5f || PathMaker.Biarc(a, v, b, go) is not { } two || two.Exists(c => c.Length < 20 || c.IsArc && (c.R < 45 || MathF.Abs(c.Sweep) > 1.2f))) continue; far = q; return two; }
            return null;
        }
        void Join(St off, St on, Kn k, Vector2 e, List<Curve2> go, float dg, List<Curve2> come, float dc)
        {
            string road = on.Name.StartsWith("Ramp to ") ? on.Name[8..] : ""; foreach (string w in new[] { " north", " south", " east", " west" }) if (road.EndsWith(w)) road = road[..^w.Length]; if (road == "") road = k.S.Where(s => !s.Link).OrderByDescending(s => s.T.Rank).First().Name;
            var end = new Kn { P = e, Fork = true }; var m1 = new Kn { P = go[^1].B, Go = go[^1].Dir(go[^1].Length) }; var m2 = new Kn { P = come[^1].B, Go = -come[^1].Dir(come[^1].Length) }; _k.AddRange(new[] { end, m1, m2 }); void Add(St s) { _s.Add(s); s.A.S.Add(s); s.B.S.Add(s); }
            on.A.S.Remove(on); off.B.S.Remove(off); float lo = Along(off.P), ln = Along(on.P); (on.P, on.L) = Piece(on, dg, ln); on.P[0] = m1.P; on.A = m1; m1.S.Add(on); (off.P, off.L) = Piece(off, 0, lo - dc); off.P[^1] = m2.P; off.B = m2; m2.S.Add(off);
            Add(new St { A = k, B = end, T = RoadType.Of(RoadKind.Avenue), Rank = 5, Exit = true, Name = road + " ramps", P = new() { k.P, e }, L = new() { 0, 0 }, C = new() { Curve2.Line(k.P, e) } });
            foreach (var (c, a, b, name) in new[] { (go, end, m1, on.Name), (come.Select(c => c.Reversed()).Reverse().ToList(), m2, end, off.Name) }) Add(new St { A = a, B = b, T = RoadType.Of(RoadKind.OneWay), Rank = 3, Exit = true, Name = name, P = c.SelectMany((q, n) => Enumerable.Range(n == 0 ? 0 : 1, n == 0 ? 7 : 6).Select(i => q.At(q.Length * i / 6))).ToList(), L = Enumerable.Repeat((sbyte)0, c.Count * 6 + 1).ToList(), C = c });
        }
        static (List<Vector2>, List<sbyte>) Piece(St s, float a, float b) { var p = Part(s.P, a, b); var l = new List<sbyte>(); float at = a; for (int i = 0; i < p.Count; i++) { float m = i + 1 < p.Count ? p[i].DistanceTo(p[i + 1]) : 0; l.Add((sbyte)Level(s, at + m / 2)); at += m; } return (p, l); }
        // Where the ramp has gone two pieces of the same street are left: they become one.
        void Fuse(Kn k)
        {
            if (k.S.Count != 2) return; var a = k.S[0]; var b = k.S[1]; if (a == b || a.Link || b.Link || a.T != b.T || a.C != null || b.C != null || a.T.OneWay || a.Name != b.Name || a.A == a.B || b.A == b.B) return; void Turn(St s) { s.P.Reverse(); s.L.Reverse(); if (s.L.Count > 1) { s.L.RemoveAt(0); s.L.Add(s.L[^1]); } (s.A, s.B) = (s.B, s.A); } if (a.B != k) Turn(a); if (b.A != k) Turn(b); if (a.A == b.B) return;
            a.P.RemoveAt(a.P.Count - 1); a.L.RemoveAt(a.L.Count - 1); a.P.AddRange(b.P); a.L.AddRange(b.L); a.B = b.B; b.B.S.Remove(b); b.B.S.Add(a); k.S.Clear(); _s.Remove(b); _k.Remove(k);
        }
    }
}