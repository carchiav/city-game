using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

public partial class RealCity
{
    /// <summary>Where a ramp parts from a road (or joins it) at a very narrow angle, the map has the junction long before the two are really beside each other. They stay one road until then.</summary>
    void Gores()
    {
        int n = 0; float sum = 0; var been = new HashSet<(Kn, bool)>(); for (int turn = 0; turn < 3; turn++) foreach (var k in _k) foreach (bool start in new[] { true, false })
        {
            if (k.Edge || k.S.Count != 3 || been.Contains((k, start)) || k.S.Any(s => !s.T.OneWay || !s.Main && !s.Link || s.A == s.B)) continue; var two = k.S.Where(s => (start ? s.A : s.B) == k).ToList(); if (two.Count != 2) continue; var trunk = k.S.First(s => !two.Contains(s)); var way = start ? DirAt(trunk.P, Along(trunk.P), 20) : DirAt(trunk.P, 0, 20);
            var main = two.OrderByDescending(s => s.Main).ThenByDescending(s => s.T.Asphalt).ThenByDescending(s => (start ? DirAt(s.P, 0, 30) : DirAt(s.P, Along(s.P), 30)).Dot(way)).First(); var link = two.First(s => s != main); if (!link.Link || trunk.Main != main.Main) continue;
            float lm = Along(main.P), ll = Along(link.P), most = Math.Min(180, Math.Min(lm - 45, ll - 60)), apart = main.Main ? main.T.Asphalt - link.T.Asphalt + 1.5f : 4, s = 0, at = 0; if (most < 10) continue;
            while (s < most) { var q = At(link.P, start ? s + 3 : ll - s - 3).p; var (t, d) = Closest(main.P, q); t = start ? t : lm - t; if (d > apart || t > lm - 45 || t > at + 12 || DirAt(main.P, start ? t : lm - t).Dot(DirAt(link.P, start ? s + 3 : ll - s - 3)) < 0.8f) break; s += 3; at = t; } if (s < 9 || at < 9) continue;
            var (p1, l1) = Bit(main, start ? 0 : lm - at, start ? at : lm); var (p2, l2) = Bit(main, start ? at : 0, start ? lm : lm - at); var (p3, l3) = Bit(link, start ? Math.Min(s + 26, ll - 20) : 0, start ? ll : Math.Max(ll - s - 26, 20));
            main.P = p2; main.L = l2; if (start) { trunk.P.AddRange(p1.Skip(1)); trunk.L[^1] = l1[0]; trunk.L.AddRange(l1.Skip(1)); k.P = p2[0]; p3.Insert(0, k.P); l3.Insert(0, l3[0]); } else { var p = p1.ToList(); p.AddRange(trunk.P.Skip(1)); var l = l1.Take(l1.Count - 1).ToList(); l.AddRange(trunk.L); trunk.P = p; trunk.L = l; k.P = p2[^1]; p3.Add(k.P); l3.Add(l3[^1]); }
            link.P = p3; link.L = l3; n++; sum += s; been.Add((k, start));
        }
        int n2 = 0; foreach (var k in _k.ToArray()) foreach (var link in k.S.Where(s => s.Link).ToList())
        {
            // the same where a ramp leaves a street: a junction of its own where the two are beside each other
            bool start = link.A == k; if (k.Edge || k.S.Count < 3 || link.A == link.B) continue; float ll = Along(link.P); var go = start ? DirAt(link.P, 15, 15) : -DirAt(link.P, ll - 15, 15); St main = null; foreach (var o in k.S) if (o != link && !o.Link && !o.Main && !o.T.Fast && o.A != o.B && (!o.T.OneWay || (o.A == k) == start)) { var d = o.A == k ? DirAt(o.P, 15, 15) : -DirAt(o.P, Along(o.P) - 15, 15); if (d.Dot(go) > 0.93f && (main == null || o.T.Asphalt > main.T.Asphalt)) main = o; } if (main == null) continue;
            bool ms = main.A == k; float lm = Along(main.P), most = Math.Min(150, Math.Min(lm - 30, ll - 50)), apart = main.T.Asphalt + link.T.Asphalt * 0.5f, s = 0, at = 0; while (s < most) { var q = At(link.P, start ? s + 3 : ll - s - 3).p; var (t, d) = Closest(main.P, q); t = ms ? t : lm - t; if (d > apart || t > lm - 30) break; s += 3; at = t; } if (s < 24 || at < 24) continue;
            var (p1, l1) = Bit(main, 0, ms ? at : lm - at); var (p2, l2) = Bit(main, ms ? at : lm - at, lm); var (p3, l3) = Bit(link, start ? Math.Min(s + 20, ll - 20) : 0, start ? ll : Math.Max(ll - s - 20, 20)); var m = new Kn { P = p2[0] }; _k.Add(m); var rest = new St { A = m, B = main.B, T = main.T, Rank = main.Rank, Name = main.Name, P = p2, L = l2 }; _s.Add(rest); main.B.S.Remove(main); main.B.S.Add(rest); main.B = m; main.P = p1; main.L = l1; m.S.Add(main); m.S.Add(rest); m.S.Add(link); k.S.Remove(link);
            if (start) { link.A = m; p3.Insert(0, m.P); l3.Insert(0, l3[0]); } else { link.B = m; p3.Add(m.P); l3.Add(l3[^1]); } link.P = p3; link.L = l3; n2++;
        }
        Say($"{n2} ramps leave their street further on"); Say($"{n} ramps part from their road later than on the map, {sum / Math.Max(1, n):0} m on the average");
        static (float s, float d) Closest(List<Vector2> p, Vector2 q) { float b = 1e9f, at = 0, l = 0; for (int i = 1; i < p.Count; i++) { var v = p[i] - p[i - 1]; float m = v.Length(), t = m < 1e-4f ? 0 : Math.Clamp((q - p[i - 1]).Dot(v) / (m * m), 0, 1), d = q.DistanceTo(p[i - 1] + v * t); if (d < b) { b = d; at = l + t * m; } l += m; } return (at, b); }
        static (List<Vector2>, List<sbyte>) Bit(St s, float a, float b) { var p = Part(s.P, a, b); var l = new List<sbyte>(); float at = a; for (int i = 0; i < p.Count; i++) { float m = i + 1 < p.Count ? p[i].DistanceTo(p[i + 1]) : 0; l.Add((sbyte)Level(s, at + m / 2)); at += m; } return (p, l); }
    }
    /// <summary>A ramp can only join a street with right turns. Where a real one ends at traffic lights or square to the street, its last piece is a one-way street, as at the interchanges a player builds: then there are signals, and one can turn left.</summary>
    void Ends()
    {
        int n = 0, tight = 0; foreach (var k in _k.ToArray())
        {
            if (k.Edge || k.Go != null || k.S.Any(s => s.Main || s.T.Fast && !s.Link) || !k.S.Any(s => !s.Link)) continue; foreach (var link in k.S.Where(s => s.Link).ToList())
            {
                if (link.A == link.B || link.Branch || link.T.Kind is not (RoadKind.Ramp or RoadKind.HighwayNarrow)) continue; bool start = link.A == k; float ll = Along(link.P); var go = start ? DirAt(link.P, 10, 10) : -DirAt(link.P, ll - 10, 10); float near = k.S.Where(s => !s.Link).Min(s => MathF.Abs((s.A == k ? DirAt(s.P, 10, 10) : -DirAt(s.P, Along(s.P) - 10, 10)).AngleTo(go)));
                if (!k.Lights && near < 0.65f) continue; if (ll < 48) { tight++; continue; } float cut = Math.Clamp(ll * 0.45f, 21, 90), at = start ? cut : ll - cut; var m = new Kn { P = At(link.P, at).p }; (List<Vector2>, List<sbyte>) Bit(float a, float b) { var p = Part(link.P, a, b); var l = new List<sbyte>(); float d = a; for (int i = 0; i < p.Count; i++) { float w = i + 1 < p.Count ? p[i].DistanceTo(p[i + 1]) : 0; l.Add((sbyte)Level(link, d + w / 2)); d += w; } return (p, l); }
                var (p1, l1) = Bit(0, at); var (p2, l2) = Bit(at, ll); var end = new St { A = start ? k : m, B = start ? m : k, T = RoadType.Of(RoadKind.OneWay), Rank = 3, Exit = true, Name = link.Name, P = start ? p1 : p2, L = start ? l1 : l2 }; _k.Add(m); _s.Add(end); m.S.Add(end); m.S.Add(link); k.S.Remove(link); k.S.Add(end); link.P = start ? p2 : p1; link.L = start ? l2 : l1; if (start) link.A = m; else link.B = m; n++;
            }
        }
        Say($"{n} ramps end as a one-way street at their junction, {tight} are too short for that");
    }
    /// <summary>A bridge goes on until the road below is behind it, also when the crossing lies at the seam of two pieces: a bank there would bury the lower road. The bank is level for 4.4 m beside the road before it falls (RoadPlanner.Conform), so what counts is where that strip ends and where the lanes and sidewalks below begin. --over old: only until the two roads themselves are apart, as in 7.2.</summary>
    void Over()
    {
        var cell = new Dictionary<(int, int), List<Pc>>(); foreach (var p in _p) { var b = p.C.Bounds(p.S.T.Half); for (int x = (int)MathF.Floor(b.Position.X / 64); x <= (int)MathF.Floor(b.End.X / 64); x++) for (int z = (int)MathF.Floor(b.Position.Y / 64); z <= (int)MathF.Floor(b.End.Y / 64); z++) { if (!cell.TryGetValue((x, z), out var l)) cell[(x, z)] = l = new(); l.Add(p); } }
        bool old = ShotRig.Arg("over") == "old"; var why = ShotRig.Arg("under") is { Length: > 3 } spots ? spots.Split(';').Select(t => t.Split(',')).Select(t => new Vector2(float.Parse(t[0]), float.Parse(t[1]))).ToList() : null; /* --under x,z;...: what lies side by side there */ int n = 0; var more = new System.Collections.Concurrent.ConcurrentBag<(Pc p, Pc o, float d, float up, Vector2 q, bool dug)>(); System.Threading.Tasks.Parallel.ForEach(_p, p =>
        {
            float half = p.S.T.Half, pad = half + 4.4f; for (int i = 0; i < p.Y.Length; i++)
            {
                if (p.Br[i]) continue; var q = p.C.At(Math.Min(p.C.Length, i * p.Ds)); bool under = false; for (int a = 0; a < 4 && !under; a++) if (cell.TryGetValue(((int)MathF.Floor((q.X + (a & 1) * 48 - 24) / 64), (int)MathF.Floor((q.Y + (a >> 1) * 48 - 24) / 64)), out var l)) foreach (var o in l) { if (o == p) continue; float s = o.C.Closest(q, out float d); float up = p.Y[i] - o.Y[o.I(s)], wide = o.S.T.HasWalk ? o.S.T.Half : o.S.T.Asphalt; bool air = p.Y[i] - p.G[i] > 1.2f; if (d < half + o.S.T.Half - 0.5f && up > 2.2f && air) { under = true; break; } if (old || o.S.T.IsPath) continue; /* right above the lower road it is a bridge even where that one lies in a cut */ bool on = d < p.S.T.Asphalt + wide && up > 4.5f; /* one step of the ground further: between two of its points it is a straight slope */ if (why != null && why.Any(w => w.DistanceTo(q) < 40) && up > 2 && d < pad + wide + 8) lock (more) GD.Print($"   OVER {p.S.T.Kind} {p.S.Name} ({q.X:0},{q.Y:0}) {up:0.0} m over {o.S.T.Kind} {o.S.Name}, {d:0.0} m beside (strip {pad + wide:0.0}), {p.Y[i] - p.G[i]:0.0} m over the land, the lower one {o.Y[o.I(s)] - o.G[o.I(s)]:0.0}"); if (on || d < pad + wide + W.HStep && up > 2.8f && air) { under = true; more.Add((p, o, d, up, q, !air)); break; } }
                if (under) { p.Br[i] = true; System.Threading.Interlocked.Increment(ref n); }
            }
        });
        Say($"{n} points of road became a bridge because another road lies under them, {more.Count} of them because only its bank would reach it ({more.Count(q => q.dug)} over a cut); " + string.Join(", ", more.GroupBy(q => $"{q.p.S.T.Kind} over {q.o.S.T.Kind}").OrderByDescending(g => g.Count()).Take(12).Select(g => $"{g.Key} {g.Count()}")));
    }
    /// <summary>Roads that have ground over their lanes once everything lies there: the ground is shaped to them once more, now that every road beside them is where it stays.</summary>
    void Bare(string when)
    {
        List<(float up, RoadEdge e, Vector2 p)> Look() { var l = new System.Collections.Concurrent.ConcurrentBag<(float up, RoadEdge e, Vector2 p)>(); System.Threading.Tasks.Parallel.ForEach(_c.Net.Edges.Values.Where(e => !e.T.IsPath).ToArray(), e => { float worst = 0; Vector2 at = default; for (float s = e.CutA + 0.1f; s < e.Length - e.CutB; s += 2) { if (e.BridgeAt(s)) continue; float y = e.HeightAt(s); for (float x = -e.T.Asphalt; x <= e.T.Asphalt; x += 1.8f) { var p = e.C.Offset(s, x); float up = _c.Hf.Sample(p.X, p.Y) - y; if (up > worst) { worst = up; at = p; } } } if (worst > 0) l.Add((worst, e, at)); }); return l.OrderByDescending(q => q.up).ThenBy(q => q.e.Id).ToList(); }
        string Tell(List<(float up, RoadEdge e, Vector2 p)> l) => $"{l.Count} roads have ground over them, {l.Count(q => q.up > 0.1f)} by more than 0.1 m, {l.Count(q => q.up > 0.5f)} by more than 0.5 m; " + string.Join(", ", l.Take(4).Select(q => $"{q.up:0.00} m {q.e.T.Kind} {q.e.Name} ({q.p.X:0},{q.p.Y:0})")); var bad = Look(); Say($"{when}: {Tell(bad)}"); foreach (var g in bad.Select(q => q.e).GroupBy(e => ((int)(e.C.At(e.Length / 2).X / 384), (int)(e.C.At(e.Length / 2).Y / 384))).OrderBy(g => g.Key).ToList()) _c.ShapeAgain(g.ToList(), false); Say($"shaped again: {Tell(Look())}");
    }
    /// <summary>The game takes two streets that meet at less than 32 degrees for a merge, without signals and crosswalks. The lesser one turns a little in its last meters.</summary>
    void Sharp()
    {
        int n = 0, left = 0; bool old = ShotRig.Arg("flat") == "1"; foreach (var k in _k)
        {
            if (k.S.Count < 3 || k.Fork || k.S.Any(s => s.Main || s.Link || s.A == s.B || s.C == null)) continue; /* wide roads need a wider angle before the game can round the corner between them, and without that there are no signals */ float wide = k.S.Select(s => s.T.Asphalt).OrderByDescending(a => a).Take(2).Sum(), more = k.Lights && !old ? Math.Clamp((wide - 11) / 14, 0.3f, 1) : 0, least = 0.62f + 0.26f * more, goal = 0.78f + 0.24f * more; float Way(St s) => (s.A == k ? s.C[0].Dir(0) : -s.C[^1].Dir(s.C[^1].Length)).Angle(); bool open = false; /* the biggest road that runs straight through keeps its line, whatever joins it */ var main = k.S.SelectMany(a => k.S.Where(b => b != a && !b.Exit && !a.Exit && MathF.Abs(Mathf.AngleDifference(Way(a), Way(b))) > 2.75f).Select(b => (a, b))).OrderByDescending(q => Math.Min(q.a.T.Rank, q.b.T.Rank) * 100 + Math.Min(q.a.T.Asphalt, q.b.T.Asphalt)).FirstOrDefault(); foreach (var s in k.S.OrderBy(s => s.T.Rank).ThenBy(s => s.T.Asphalt).ToArray())
            {
                if (!old && (s == main.a || s == main.b)) continue;
                for (int turn = 0; turn < 4; turn++)
                {
                    float me = Way(s), len = Along(s.P); var o = k.S.Where(q => q != s).Select(q => Mathf.AngleDifference(me, Way(q))).OrderBy(MathF.Abs).ToArray(); if (MathF.Abs(o[0]) >= least) break; float side = o[0] > 0 ? -1 : 1, room = o.Where(q => MathF.Sign(q) == (int)side).Select(MathF.Abs).DefaultIfEmpty(9).Min() - least, by = Math.Min(goal - MathF.Abs(o[0]), room); if (len < 34 || turn == 3 || MathF.Abs(o[0]) + by < least + 0.01f) { open = true; break; }
                    var dir = Vector2.FromAngle(me + side * by); bool start = s.A == k; float reach = Math.Min(24 + 12 * more, len * 0.3f), rest = Math.Min(60 + 25 * more, len * 0.7f); var p = new List<Vector2> { k.P, k.P + dir * reach * 0.5f, k.P + dir * reach }; var l = new List<sbyte> { (sbyte)Level(s, start ? 1 : len - 1), (sbyte)Level(s, start ? reach : len - reach), (sbyte)Level(s, start ? rest : len - rest) }; var far = start ? Part(s.P, rest, len) : Part(s.P, 0, len - rest); if (!start) far.Reverse(); float d = rest; for (int i = 0; i < far.Count; i++) { if (i > 0) d += far[i].DistanceTo(far[i - 1]); p.Add(far[i]); l.Add((sbyte)Level(s, start ? Math.Min(len - 0.5f, d + 1) : Math.Max(0.5f, len - d - 1))); }
                    if (!start) { p.Reverse(); l.Reverse(); } s.P = p; s.L = l; s.C = Pieces(s.P, s.T) ?? new() { Curve2.Line(s.A.P, s.B.P) }; s.C.RemoveAll(c => c.Length < 0.05f); if (s.C.Count == 0) s.C.Add(Curve2.Line(s.A.P, s.B.P)); if (turn == 0) n++;
                }
            }
            if (open) left++;
        }
        Say($"{n} streets turn towards the one they meet at a sharp angle, {left} junctions keep one");
    }
    /// <summary>The line of a ramp beside the freeway it leaves (or joins), moved outwards until there is room for both.</summary>
    static List<Vector2> Beside(St ramp, List<Vector2> way, bool start, float side)
    {
        var chain = new List<St>(); var k = start ? ramp.A : ramp.B; float l = 0; while (l < 420 && (start ? k.Out : k.In) is { } m && !chain.Contains(m)) { chain.Add(m); l += m.Len; k = start ? m.B : m.A; } if (chain.Count == 0) return way;
        float all = Along(way), top = Math.Min(400, all - 40); int n = (int)(all / 8) + 1; var p = new List<Vector2>(); var push = new float[n + 1]; var dir = new Vector2[n + 1]; var full = 0f; bool on = true; for (int i = 0; i <= n; i++)
        {
            float s = all * i / n, x = start ? s : all - s; p.Add(At(way, s).p);
        }
        for (int j = 0; j <= n; j++)
        {
            int i = start ? j : n - j; float x = all * j / n; if (!on || x > top) break; float best = 1e9f; Vector2 q = default, d = default; St by = null; foreach (var m in chain) foreach (var c in m.C) { float t = c.Closest(p[i], out float w); if (w < best) { best = w; q = c.At(t); d = c.Dir(t); by = m; } }
            var go = DirAt(way, all * i / n); if (go.Dot(d) < 0.85f || x > 40 && Level(ramp, all * i / n) != 0 && best > by.T.Half) { on = false; break; } float off = (p[i] - q).Dot(Curve2.RightOf(d)) * side, from = by.T.Asphalt - ramp.T.Asphalt, need = by.T.Half + ramp.T.Half + 0.4f, want = from + (need - from) * Math.Clamp(x / (ramp.Branch ? 140 : 60), 0, 1); if (off < -8) { on = false; break; } dir[i] = Curve2.RightOf(d) * side; push[i] = Math.Max(0, want - off); full = Math.Max(full, push[i]);
        }
        if (full < 0.4f) return way; for (int i = 0; i <= n; i++) if (dir[i] == default) { int j = start ? Array.FindLastIndex(dir, i, v => v != default) : Array.FindIndex(dir, i, v => v != default); if (j >= 0) { dir[i] = dir[j]; push[i] = push[j] * Math.Max(0, 1 - Math.Abs(i - j) * 8 / (ramp.Branch ? 160f : 60f)); } }
        for (int turn = 0; turn < 3; turn++) { var o = (float[])push.Clone(); for (int i = 1; i < n; i++) push[i] = Math.Max(o[i], (o[i - 1] + o[i] + o[i + 1]) / 3); } for (int i = 1; i < n; i++) p[i] += dir[i] * push[i] * Math.Clamp(Math.Min(i, n - i) * 8 / 24f, 0, 1); return p;
    }

    /// <summary>As PathMaker.Slip, but clear of the freeway as soon as a ramp for 60 km/h can be, not along the widest bend there is room for.</summary>
    static List<Curve2> Slip(Vector2 p, Vector2? dp, PathMaker.Main? from, Vector2 q, Vector2? dq, PathMaker.Main? to, bool wide = false, float share = 1)
    {
        List<Curve2> won = null; float top = 0; foreach (float r in wide ? new[] { 900f, 600, 400, 280, 190, 160, 130, 100 } : new[] { 190f, 160, 130, 100 })
        {
            var a = from?.At ?? p; var b = to?.At ?? q; var da = dp; var db = dq; Curve2? first = null, last = null; if (from is { } f) { if (Peel(a, f.Dir, f.Bend, f.Side, f.Clear * share, b, r) is not { } c) continue; first = c; a = c.B; da = c.Dir(c.Length); } if (to is { } t) { if (Peel(b, -t.Dir, -t.Bend, -t.Side, t.Clear * share, from?.At ?? p, r) is not { } c) continue; last = c.Reversed(); b = c.B; db = -c.Dir(c.Length); }
            if (da is { } u && u.Dot(b - a) < 0.1f * a.DistanceTo(b) || db is { } w && w.Dot(b - a) < 0.1f * a.DistanceTo(b)) continue; var mid = PathMaker.Smooth(a, da, b, db); if (mid == null || mid.Exists(c => c.IsArc && (c.R < 30 || MathF.Abs(c.Sweep) > 2.4f)) || da is { } d1 && mid[0].Dir(0).Dot(d1) < 0.999f || db is { } d2 && mid[^1].Dir(mid[^1].Length).Dot(d2) < 0.999f) continue;
            var all = new List<Curve2>(); if (first is { } x) all.Add(x); all.AddRange(mid); if (last is { } y) all.Add(y); float worst = Math.Min(120, r); foreach (var c in mid) if (c.IsArc && MathF.Abs(c.Sweep) > 0.03f) worst = Math.Min(worst, c.R); if (worst > top * 1.05f) { top = worst; won = all; }
        }
        return won ?? PathMaker.Slip(p, dp, from, q, dq, to);
        static Curve2? Peel(Vector2 at, Vector2 dir, float bend, float side, float clear, Vector2 goal, float r) { float k = bend + side / r, l = MathF.Sqrt(2 * r * clear); if ((goal - at).Dot(dir) < l * 0.9f) return null; if (MathF.Abs(k) < 1e-4f) return Curve2.Line(at, at + dir * l); return 1 / MathF.Abs(k) < 32 ? null : Curve2.ArcFrom(at, dir, 1 / MathF.Abs(k), l * k); }
    }

    List<List<Vector2>> _map = new(), _pushed = new();
    /// <summary>Where a freeway swerves although the real one does not: how far it lies beside the line of the map, every 20 m, wherever that changes by more than 4 m within 60 m; "pushed" is the line before it was made of long curves.</summary>
    void Bends()
    {
        static Dictionary<(int, int), List<(Vector2 a, Vector2 b)>> Net(List<List<Vector2>> l) { var d = new Dictionary<(int, int), List<(Vector2, Vector2)>>(); foreach (var p in l) for (int i = 1; i < p.Count; i++) { int n = (int)(p[i].DistanceTo(p[i - 1]) / 40) + 1; for (int k = 0; k < n; k++) { var a = p[i - 1].Lerp(p[i], k / (float)n); var b = p[i - 1].Lerp(p[i], (k + 1) / (float)n); var c = ((int)MathF.Floor((a.X + b.X) / 128), (int)MathF.Floor((a.Y + b.Y) / 128)); if (!d.TryGetValue(c, out var x)) d[c] = x = new(); x.Add((a, b)); } } return d; }
        static float Side(Dictionary<(int, int), List<(Vector2 a, Vector2 b)>> net, Vector2 p, Vector2 dir) { float best = 1e9f, side = 0; int u = (int)MathF.Floor(p.X / 64), v = (int)MathF.Floor(p.Y / 64); for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) if (net.TryGetValue((u + i, v + j), out var l)) foreach (var (a, b) in l) { var w = b - a; float m = w.Length(); if (m < 0.01f || (w / m).Dot(dir) < 0.8f) continue; var q = a + w * Math.Clamp((p - a).Dot(w) / (m * m), 0, 1); float d = p.DistanceTo(q); if (d < best) { best = d; side = (p - q).Dot(Curve2.RightOf(dir)); } } return best > 60 ? 0 : side; }
        var map = Net(_map); var pushed = Net(_pushed); var all = new List<(float by, Vector2 p, string text)>(); foreach (var s in _s.Where(s => (s.Main || s.Branch) && s.C != null)) { float l = s.Len; var at = new List<(Vector2 p, float off, float was)>(); for (float t = 0; t <= l; t += 20) { float d = t; Vector2 p = s.C[^1].B, dir = s.C[^1].Dir(s.C[^1].Length); foreach (var c in s.C) { if (d <= c.Length) { p = c.At(d); dir = c.Dir(d); break; } d -= c.Length; } at.Add((p, Side(map, p, dir), Side(pushed, p, dir))); } for (int i = 3; i < at.Count; i++) { float by = MathF.Abs(at[i].off - at[i - 3].off); if (by < 4) continue; int a = Math.Max(0, i - 8), b = Math.Min(at.Count, i + 6); all.Add((by, at[i].p, $"{s.Name} {s.T.Kind}{(s.Branch ? " branch" : "")} {l:0} m, tied {(s.Tied ? 1 : 0)}, beside the map {string.Join(" ", at.Skip(a).Take(b - a).Select(x => $"{x.off:0}"))}; beside the pushed line {string.Join(" ", at.Skip(a).Take(b - a).Select(x => $"{x.was:0}"))}")); } }
        var shown = new List<Vector2>(); foreach (var (by, p, text) in all.OrderByDescending(x => x.by)) { if (shown.Any(q => q.DistanceTo(p) < 250)) continue; shown.Add(p); if (shown.Count <= 25) GD.Print($"BEND {by:0.0} m within 60 at {p.Round()}: {text}"); } Say($"{shown.Count} places where a freeway swerves and the real one does not"); double kink = 0; int tight = 0; foreach (var s in _s.Where(s => s.Main && s.C != null)) foreach (var c in s.C) if (c.IsArc && c.R < 150) { tight++; kink += c.Length; } Say($"{tight} bends of freeways with less than 150 m radius, {kink:0} m");
    }

    /// <summary>--pairs 1: which roads lie in each other, and why.</summary>
    void Pairs()
    {
        if (ShotRig.Arg("pairs") != "1") return; foreach (var r in _s.Where(s => s.Link && s.Tied)) foreach (bool start in new[] { true, false }) { var k = start ? r.A : r.B; var m = start ? k.Out : k.In; if (m == null || m == r) continue; string Row(Func<float, Vector2> at) => string.Join(" ", Enumerable.Range(0, 16).Select(i => { var q = at(i * 10); float b = 1e9f; foreach (var c in m.C) { c.Closest(q, out float d); b = Math.Min(b, d); } return $"{b:0}"; })); float ll = Along(r.P); Vector2 On(float d) { foreach (var c in r.C) { if (d <= c.Length) return c.At(d); d -= c.Length; } return r.C[^1].B; } GD.Print($"TIE {m.T.Kind} at {k.P.Round()} {(start ? "leaves" : "joins")} need {m.T.Half + r.T.Half:0.0}, main {m.Len:0} m; curve {Row(d => On(start ? d : r.Len - d))}; map {Row(d => At(r.P, start ? d : ll - d).p)}; {string.Join(" ", (start ? r.C : Enumerable.Reverse(r.C)).Take(4).Select(c => $"{c.Length:0}{(c.IsArc ? $"r{c.R:0}" : "")}"))}"); } var cell = new Dictionary<(int, int), List<Pc>>(); foreach (var p in _p) { var b = p.C.Bounds(12); for (int x = (int)(b.Position.X / 64); x <= (int)(b.End.X / 64); x++) for (int z = (int)(b.Position.Y / 64); z <= (int)(b.End.Y / 64); z++) { if (!cell.TryGetValue((x, z), out var l)) cell[(x, z)] = l = new(); l.Add(p); } }
        var all = new Dictionary<(St, St), (float d, int n, Vector2 p, float dot, float dy, int la, int lb)>(); foreach (var p in _p) for (float s = 1; s < p.C.Length; s += 3) { var q = p.C.At(s); if (!cell.TryGetValue(((int)(q.X / 64), (int)(q.Y / 64)), out var l)) continue; foreach (var o in l) { if (o.S == p.S || _s.IndexOf(o.S) < _s.IndexOf(p.S)) continue; float t = o.C.Closest(q, out float d), over = p.S.T.Half + o.S.T.Half - d; if (over < 0.6f || t < 0.5f || t > o.C.Length - 0.5f) continue; float dy = MathF.Abs(o.Y[o.I(t)] - p.Y[p.I(s)]); if (dy > 3.5f) continue; var near = new[] { p.S.A, p.S.B }.Where(k => k == o.S.A || k == o.S.B).Select(k => k.P.DistanceTo(q)).DefaultIfEmpty(1e9f).Min(); if (near < 45) continue; var w = all.GetValueOrDefault((p.S, o.S)); all[(p.S, o.S)] = over > w.d ? (over, w.n + 1, q, o.C.Dir(t).Dot(p.C.Dir(s)), dy, Near(p, s), Near(o, t)) : (w.d, w.n + 1, w.p, w.dot, w.dy, w.la, w.lb); } }
        foreach (var ((a, b), w) in all.OrderByDescending(x => x.Value.d * x.Value.n)) { float near = new[] { a.A, a.B }.Where(k => k == b.A || k == b.B).Select(k => k.P.DistanceTo(w.p)).DefaultIfEmpty(-1).Min(); GD.Print($"PAIR {a.T.Kind}+{b.T.Kind} ({w.p.X:0},{w.p.Y:0}) {w.d:0.0}x{w.n * 3} dot {w.dot:0.00} dy {w.dy:0.0} levels {w.la} {w.lb} {(near < 0 ? "strangers" : $"joined {near:0} m off")} tied {(a.Tied ? 1 : 0)}{(b.Tied ? 1 : 0)}, ends {MathF.Min(a.A.P.DistanceTo(w.p), a.B.P.DistanceTo(w.p)):0} {MathF.Min(b.A.P.DistanceTo(w.p), b.B.P.DistanceTo(w.p)):0}"); }
    }
    /// <summary>Short bits between long ones: one bend or two that do the same, as long as nobody sees the difference.</summary>
    static void Tidy(List<Curve2> c)
    {
        for (int turn = 0; turn < 30; turn++)
        {
            bool done = false; foreach (int i in Enumerable.Range(0, c.Count).Where(i => c[i].Length < 30).OrderBy(i => c[i].Length).ToList())
            {
                foreach (var (from, n) in new[] { (i, 2), (i - 1, 2), (i - 1, 3), (i, 3), (i - 2, 3), (i - 1, 4), (i - 2, 4), (i - 2, 5) })
                {
                    if (from < 0 || from + n > c.Count) continue; var old = c.GetRange(from, n); var a = old[0]; var b = old[^1]; float least = Math.Min(60, old.Min(x => x.IsArc ? x.R : 1e9f)) * 0.95f, small = old.Min(x => x.Length); var ways = new List<List<Curve2>>(); if (PathMaker.Tangent(a.A, a.Dir(0), b.B) is { } one && one.Dir(one.Length).Dot(b.Dir(b.Length)) > 0.9996f) ways.Add(new() { one }); if (n > 2 && PathMaker.Biarc(a.A, a.Dir(0), b.B, b.Dir(b.Length)) is { } two) ways.Add(two);
                    foreach (var w in ways) { if (w.Exists(x => x.IsArc && (x.R < least || MathF.Abs(x.Sweep) > 2.2f)) || w.Min(x => x.Length) < Math.Min(26, small + 4)) continue; bool ok = true; foreach (var x in old) for (int j = 0; j <= 4 && ok; j++) { var q = x.At(x.Length * j / 4); if (w.Min(y => { y.Closest(q, out float d); return d; }) > 2) ok = false; } if (!ok) continue; c.RemoveRange(from, n); c.InsertRange(from, w); done = true; break; }
                    if (done) break;
                }
                if (done) break;
            }
            if (!done) return;
        }
    }
}
