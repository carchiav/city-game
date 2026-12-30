using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Godot;

namespace CityGame;

public sealed partial class City // what the builder of the real city needs from inside
{
    internal void CheckLot(Placement p) => CheckSite(p);
    internal void TracksLaid(IEnumerable<RoadEdge> made) { foreach (var g in made.GroupBy(e => ((int)(e.C.At(e.Length / 2).X / 384), (int)(e.C.At(e.Length / 2).Y / 384))).OrderBy(g => g.Key).ToList()) AfterTracks(g.ToList(), null); }
}

/// <summary>The trolley, the coast train and the big bus lines where they really run. --transit file, made by the map tool (geo.exe folder transit name x0 z0 x1 z1).</summary>
public partial class RealCity
{
    sealed class Tk { public string Name, Kind; public List<Vector2> P = new(); public List<int> L = new(); public float Len; public readonly List<(float a, float b, Halt h)> Spans = new(); public readonly List<float> Joins = new(); }
    sealed class Halt { public int No; public string Name; public Vector2 P; public string[] Lines; public Building B; public Tk T; public float S; public float Moved; public string Why; }
    readonly List<Tk> _tk = new(); readonly List<Halt> _halts = new(); readonly List<(string name, string kind, int[] stops, int all)> _tl = new(); readonly List<(string name, bool loop, List<Vector2> at)> _bus = new(); readonly List<RoadEdge> _track = new();
    const float HalfStation = 48;

    void Transit(string file)
    {
        if (_tk.Count == 0) ReadTransit(file); Depot(); Joins1(); Stations(); Tracks(); Lines1(); Buses(); _c.LineChanged(); Fleets(); TransitReport("laid"); ViaductReport(); TransitMap1();
    }
    void ReadTransit(string file)
    {
        var shift = new Vector2(-W.TX, -W.TZ) * W.Tile; float F(string s) => float.Parse(s, CultureInfo.InvariantCulture); foreach (string row in File.ReadLines(file).Skip(1))
        {
            var v = row.Split('|'); if (v[0] == "T") { var t = new Tk { Name = v[1], Kind = v[2] }; foreach (string q in v[3].Split(';')) { var w = q.Split(','); var p = new Vector2(F(w[0]), F(w[1])) + shift; if (t.P.Count > 0 && t.P[^1].DistanceTo(p) < 0.4f) continue; t.P.Add(p); t.L.Add(int.Parse(w[2])); } t.Len = Along(t.P); if (t.P.Count > 3) _tk.Add(t); }
            else if (v[0] == "S" && v[7] == "1") _halts.Add(new Halt { No = int.Parse(v[1]), Name = v[2], P = new Vector2(F(v[3]), F(v[4])) + shift, Lines = v[6].Split(',') }); else if (v[0] == "L") _tl.Add((v[1], v[2], v[3] == "" ? Array.Empty<int>() : v[3].Split(',').Select(int.Parse).ToArray(), int.Parse(v[4]))); else if (v[0] == "B") _bus.Add((v[1], v[2] == "1", v[3].Split(';').Select(q => q.Split(',')).Select(q => new Vector2(F(q[0]), F(q[1])) + shift).ToList()));
        }
        Say($"transit: {_tk.Count} tracks, {_tk.Sum(t => t.Len) / 1000:0.0} km, {_tl.Count} lines on rails, {_bus.Count} bus lines");
    }
    /// <summary>Six tracks lie side by side at the Santa Fe Depot, and only the easternmost pair, close to its wall, is on our list. The one line the game has runs down the middle of them, so that both platforms and the building find room.</summary>
    void Depot()
    {
        var o = new Vector2(W.TX, W.TZ) * W.Tile; float n = 0; foreach (var t in _tk) { for (int i = 0; i < t.P.Count; i++) { var p = t.P[i] + o; if (p.X < 4436 || p.X > 4458 || p.Y < 4150 || p.Y > 4450) continue; float k = Math.Clamp((p.Y - 4150) / 110, 0, 1); k = k * k * (3 - 2 * k); float x = Mathf.Lerp(p.X, 4440.5f, k); if (p.X - x < 0.3f) continue; t.P[i] = new Vector2(x, p.Y) - o; n = MathF.Max(n, p.X - x); }
            // where two lines part south of the hall the curve begins at the new place
            for (int i = 0; i < t.P.Count; i++) { var p = t.P[i] + o; if (p.Y >= 4436 && p.Y < 4470 && p.X > 4440 && p.X < 4467 && t.Name == "Blue Line") { float a = (p.Y - 4432) / 38; t.P[i] = new Vector2(4440.5f + 26 * a * a, p.Y) - o; } } t.Len = Along(t.P); }
        if (n > 0) Say($"tracks at the Santa Fe Depot moved by up to {n:0.0} m to the middle of the real ones");
    }
    /// <summary>A street drawn along a trolley track, but not in its middle, moves aside until track and platforms have their own ground: C Street, Park Boulevard. Where the track really runs in the middle of a street (Commercial Street) nothing is changed.</summary>
    void Beside(string file)
    {
        if (_tk.Count == 0) ReadTransit(file); const float Cell = 40, Own = 7; var near = new Dictionary<(int, int), List<(Vector2 p, Vector2 d)>>();
        foreach (var t in _tk.Where(t => t.Kind != "coaster")) for (float s = 4; s < t.Len - 4; s += 6) { if (t.L[Math.Clamp((int)(s / t.Len * (t.L.Count - 1)), 0, t.L.Count - 1)] != 0) continue; var p = At(t.P, s).p; var k = ((int)MathF.Floor(p.X / Cell), (int)MathF.Floor(p.Y / Cell)); if (!near.TryGetValue(k, out var l)) near[k] = l = new(); l.Add((p, DirAt(t.P, s, 10))); }
        // the nearest track that runs the same way: on which side of the street it lies and how far
        (float off, Vector2 right)? Track(Vector2 p, Vector2 dir) { float best = 24; (float, Vector2)? r = null; int x = (int)MathF.Floor(p.X / Cell), z = (int)MathF.Floor(p.Y / Cell); var right = Curve2.RightOf(dir); for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) if (near.TryGetValue((x + i, z + j), out var l)) foreach (var (q, d) in l) { if (MathF.Abs(d.Dot(dir)) < 0.97f || MathF.Abs((q - p).Dot(dir)) > 5) continue; float o = (q - p).Dot(right); if (MathF.Abs(o) < best) { best = MathF.Abs(o); r = (o, right); } } return r; }
        int n = 0; float most = 0; /* beside the library there is no room to move */ var tight = MarkSites().Where(m => m.Look == Look.LmLibrary).ToList(); bool Tight(St s) => tight.Exists(m => Foot(s.P, m.P).d < m.Def.D * 4 + 24 && MathF.Abs(DirAt(s.P, Foot(s.P, m.P).s, 10).Dot(Curve2.Unit(m.Angle))) < 0.5f); var stay = new HashSet<Kn>(); foreach (var s in _s) if (tight.Count > 0 && Tight(s)) { stay.Add(s.A); stay.Add(s.B); } var push = new Dictionary<Kn, Vector2>(); var mine = new Dictionary<St, float>(); foreach (var s in _s)
        {
            if (s.Main || s.Link || s.Branch || s.A == s.B || s.P.Count < 2 || s.L.Any(l => l != 0)) continue; float len = Along(s.P), need = s.T.Half + Own; if (len < 30 || stay.Contains(s.A) && stay.Contains(s.B)) continue; int all = 0, hit = 0; float sum = 0, least = 1e9f; for (float d = 5; d < len - 3; d += 8) { all++; if (Track(At(s.P, d).p, DirAt(s.P, d, 10)) is { } r && MathF.Abs(r.off) < need) { hit++; sum += r.off; least = MathF.Min(least, MathF.Abs(r.off)); } }
            if (hit < 3 || hit < all * 0.6f) continue; float mean = sum / hit; if (MathF.Abs(mean) < (s.T.OneWay ? 1.8f : 5)) { if (ShotRig.Arg("beside") == "1") GD.Print($"   track in the middle: {s.T.Kind} {s.Name} at {At(s.P, len / 2).p.Round()}"); continue; } mine[s] = MathF.Sign(mean); n++;
            if (ShotRig.Arg("beside") == "1") GD.Print($"   aside: {s.T.Kind} {s.Name} at {At(s.P, len / 2).p.Round()}, {len:0} m, track {mean:0.0} m to one side");
            foreach (var (k, d) in new[] { (s.A, 0f), (s.B, len) }) { if (k.Edge || stay.Contains(k) || k.S.Exists(x => x.Main || x.Link || x.Branch)) continue; var dir = DirAt(s.P, Math.Clamp(d, 3, len - 3), 12); if (Track(k.P, dir) is { } r && MathF.Abs(r.off) < need) { var v = -r.right * MathF.Sign(mean) * (need - MathF.Sign(mean) * r.off); if (v.Length() <= 22 && (!push.TryGetValue(k, out var o) || o.Length() < v.Length())) push[k] = v; } }
        }
        foreach (var s in _s)
        {
            bool own = mine.TryGetValue(s, out float side); bool a = push.TryGetValue(s.A, out var va), b = push.TryGetValue(s.B, out var vb); if (!own && !a && !b) continue; if (s.Main || s.Link || s.Branch) continue; float len = Along(s.P), need = s.T.Half + Own, fade = Math.Min(60, len * 0.8f); var ds = new List<float>(); float at = 0; for (int i = 0; i < s.P.Count; i++) { if (i > 0) at += s.P[i].DistanceTo(s.P[i - 1]); ds.Add(at); } if (own) for (float d = 10; d < len - 8; d += 12) ds.Add(d); ds.Sort(); var p1 = new List<Vector2>(); foreach (float d in ds)
            {
                var p = At(s.P, d).p; Vector2 v = Vector2.Zero; if (own) { if (Track(p, DirAt(s.P, Math.Clamp(d, 3, len - 3), 12)) is { } r && side * r.off < need && MathF.Abs(r.off) < 24) v = -r.right * side * (need - side * r.off); if (!a) v *= Math.Min(1, d / 50); if (!b) v *= Math.Min(1, (len - d) / 50); if (d < 1) v = va; else if (d > len - 1) v = vb; if (v.Length() > 22) v = Vector2.Zero; } else v = va * Math.Max(0, 1 - d / fade) + vb * Math.Max(0, 1 - (len - d) / fade); most = MathF.Max(most, v.Length()); p += v; if (p1.Count == 0 || p1[^1].DistanceTo(p) > 1) p1.Add(p);
            }
            if (p1.Count < 2) continue; if (s.L.Count != p1.Count) s.L = p1.Select(_ => s.L[0]).ToList(); s.P = p1;
        }
        foreach (var (k, v) in push) k.P += v; foreach (var s in _s) if (push.ContainsKey(s.A) || push.ContainsKey(s.B)) { if (s.P.Count > 0) { s.P[0] = s.A.P; s.P[^1] = s.B.P; } }
        Say($"{n} streets and {push.Count} junctions moved aside from a trolley track, by up to {most:0.0} m");
    }
    static (float s, float d) Foot(List<Vector2> p, Vector2 q) { float s = 0, best = 1e9f, at = 0; for (int i = 1; i < p.Count; i++) { float l = p[i].DistanceTo(p[i - 1]); var c = Curve2.Line(p[i - 1], p[i]); if (l < 1e-3f) continue; float k = c.Closest(q, out float d); if (d < best) { best = d; at = s + k; } s += l; } return (at, best); }

    /// <summary>A track that leaves another one begins on it. Remember where, on both.</summary>
    readonly List<(Tk branch, bool start, Tk main, float s)> _joins = new();
    void Joins1() { foreach (var t in _tk) foreach (bool start in new[] { true, false }) { var p = start ? t.P[0] : t.P[^1]; if (_tk.Where(x => x != t).Select(x => (x, f: Foot(x.P, p))).Where(x => x.f.d < 4).OrderBy(x => x.f.d).Select(x => ((Tk, (float s, float d))?)(x.x, x.f)).FirstOrDefault() is { } m) { float k = Math.Min(t.Kind == "loop" ? 14 : 40, t.Len / 3); var go = start ? (At(t.P, k).p - p).Normalized() : (p - At(t.P, t.Len - k).p).Normalized(); float dot = go.Dot(DirAt(m.Item1.P, m.Item2.s, 14)); if (MathF.Abs(dot) < 0.5f) { Say($"   {t.Name} ends beside {m.Item1.Name} at {p.Round()}, it does not join it"); int cut = 0; while (t.P.Count > 8 && Foot(m.Item1.P, start ? t.P[0] : t.P[^1]).d < 13) { int i = start ? 0 : t.P.Count - 1; t.P.RemoveAt(i); t.L.RemoveAt(i); cut++; } t.Len = Along(t.P); continue; } _joins.Add((t, start, m.Item1, m.Item2.s)); _side[(t, start)] = start ? dot > 0 ? -1 : 1 : dot > 0 ? 1 : -1; } } }
    readonly Dictionary<(Tk, bool), int> _side = new(); /* where both use the track: before the junction (-1) or after it */
    bool Allowed(Halt h, Tk t, float s, float real) { foreach (var j in _joins) { if (j.main != t || MathF.Abs(j.s - real) > 260) continue; if (MathF.Abs(s - j.s) < HalfStation + 16) return false; bool shared = MathF.Sign(s - j.s) == _side[(j.branch, j.start)]; if (h.Lines.Contains(j.branch.Name) != shared) return false; } return true; }

    /// <summary>Each station as near to its real place on the track as a lot of its size fits between the streets.</summary>
    void Stations()
    {
        var def = CivicDef.Of(Look.TrainStation); var (cw, cd) = _c.CivicSize(Look.TrainStation); float w = cw * 8, d = cd * 8; int moved = 0; foreach (var h in _halts.Where(h => W.Inside(h.P.X, h.P.Y, 60)))
        {
            var (t, f) = _tk.Select(t => (t, f: Foot(t.P, h.P))).OrderBy(x => x.f.d).FirstOrDefault(); if (t == null || f.d > 80) { h.Why = "no track near"; continue; } City.Placement best = null; float cost = 1e9f, at = 0; var why = new Dictionary<string, int>();
            if (t.L[Math.Clamp((int)(f.s / t.Len * (t.L.Count - 1)), 0, t.L.Count - 1)] > 0) { h.Why = "high up"; h.T = t; h.S = f.s; continue; } for (float off = 0; off <= 200 && off < cost; off += 8) foreach (int way in off == 0 ? new[] { 1 } : new[] { 1, -1 }) foreach (int side in new[] { 1, -1 })
            {
                float s = f.s + off * way; if (!Allowed(h, t, s, f.s)) continue; if (s < HalfStation + 8 || s > t.Len - HalfStation - 8 || t.Spans.Any(x => s + HalfStation + 14 > x.a && s - HalfStation - 14 < x.b)) continue; var a = At(t.P, s - HalfStation).p; var b = At(t.P, s + HalfStation).p; var dir = (b - a).Normalized(); var p = At(t.P, s).p; var mid = (a + b) / 2; float bow = mid.DistanceTo(p); if (bow > 9 || Math.Abs(t.L[Math.Clamp((int)(s / t.Len * (t.L.Count - 1)), 0, t.L.Count - 1)]) > 0 && off < 1) { } if (bow > 9) continue; p = (p + mid) / 2;
                var o = Curve2.RightOf(dir) * side; var right = Curve2.RightOf(o); var c = p + o * def.TrackZ; var front = c - o * d / 2; var pl = new City.Placement { Def = def, Quad = new[] { front - right * w / 2, front + right * w / 2, front + right * w / 2 + o * d, front - right * w / 2 + o * d } }; float y = 0; for (int k = 0; k <= 8; k++) y += _c.Hf.Sample(a.Lerp(b, k / 8f).X, a.Lerp(b, k / 8f).Y) / 9; pl.Y = y + 0.1f; _c.CheckLot(pl); if (pl.Error != null) { why[pl.Error] = why.GetValueOrDefault(pl.Error) + 1; continue; }
                var e = _c.Net.Nearest(front, 34, out float es, x => !x.T.Fast && !x.T.IsRamp && !x.T.IsPath); if (e == null) { why["no street beside it"] = why.GetValueOrDefault("no street beside it") + 1; continue; } float rate = off + bow * 3; if (rate < cost) { cost = rate; best = pl; at = s; }
            }
            if (best == null || _c.PlaceCivic(best) is not { } made) { h.Why = why.Count == 0 ? "no straight piece of track" : why.OrderByDescending(x => x.Value).First().Key; h.T = t; h.S = f.s; continue; } made.State = BuildState.Active; made.Progress = 1; made.Name = h.Name; h.B = made; h.T = t; h.S = at; h.Moved = MathF.Abs(at - f.s); if (h.Moved > 30) moved++; t.Spans.Add((at - HalfStation, at + HalfStation, h));
        }
        Say($"{_halts.Count(h => h.B != null)} stations stand, {moved} of them more than 30 m from their place; not: " + string.Join("; ", _halts.Where(h => h.B == null && h.Why != null).Select(h => $"{h.Name} ({h.Why})")) + "; without a street: " + string.Join(", ", _halts.Where(h => h.B != null && h.B.Edge == null).Select(h => h.Name)));
    }

    void Tracks()
    {
        // a junction never lies in a station
        for (int i = 0; i < _joins.Count; i++) { var (b, start, m, s) = _joins[i]; foreach (var x in m.Spans) if (s > x.a - 14 && s < x.b + 14) { s = s - x.a < x.b - s ? x.a - 16 : x.b + 16; } s = Math.Clamp(s, 5, m.Len - 5); _joins[i] = (b, start, m, s); m.Joins.Add(s); }
        var nodes = new List<(Vector2 p, RoadNode n)>(); RoadNode Node(Vector2 p, float y) { foreach (var n in _c.Rail.Nodes.Values) if (n.P.DistanceTo(p) < 0.6f) return n; return _c.Rail.AddNode(p, y); }
        var hits = new List<(float, float)>(); int levels = 0, over = 0, under = 0, bad = 0, sharp = 0; var steep = 0f; var joinY = new Dictionary<(Tk, float), (Vector2 p, Vector2 d, float y)>();
        foreach (var t in _tk.OrderBy(t => _joins.Count(j => j.branch == t)))
        {
            var cuts = new List<(float a, float b, bool station, Halt h)>(); foreach (var x in t.Spans) cuts.Add((x.a, x.b, true, x.h)); var mine = _joins.Where(j => j.branch == t).ToList(); var stops = new List<(float s, Vector2 p, Vector2 d, float? y, bool gap)>();
            Vector2 p0 = t.P[0], p1 = t.P[^1]; Vector2? d0 = null, d1 = null; float? y0 = null, y1 = null; var pts = t.P; float s0 = 0, s1 = t.Len; foreach (var j in mine) if (joinY.TryGetValue((j.main, j.s), out var q)) { if (j.start) { p0 = q.p; y0 = q.y; float k = Math.Min(70, t.Len / 3); d0 = q.d.Dot(At(t.P, k).p - p0) >= 0 ? q.d : -q.d; s0 = Math.Max(0, Foot(t.P, p0).s); } else { p1 = q.p; y1 = q.y; float k = Math.Min(70, t.Len / 3); d1 = q.d.Dot(p1 - At(t.P, t.Len - k).p) >= 0 ? q.d : -q.d; s1 = Foot(t.P, p1).s; } }
            // fixed places along the way: ends, junctions and both ends of each station
            var fix = new List<(float s, Vector2 p, Vector2? d, float? y, int gap)> { (s0, p0, d0, y0, 0), (s1, p1, d1, y1, 0) }; foreach (var x in t.Spans) { var e = _c.Rail.Nearest(City.TrackPoint(x.h.B), 7, out _, e => e.T.Kind == RoadKind.Rail); if (e == null) { bad++; continue; } var way = (At(t.P, x.b).p - At(t.P, x.a).p).Normalized(); var (na, nb) = e.C.Dir(0).Dot(way) > 0 ? (e.A, e.B) : (e.B, e.A); var dir = (nb.P - na.P).Normalized(); fix.Add((x.a, na.P, dir, na.Y, 1)); fix.Add((x.b, nb.P, dir, nb.Y, 0)); _track.Add(e); } foreach (float j in t.Joins.Distinct()) { var (p, _) = At(t.P, j); fix.Add((j, p, DirAt(t.P, j, 14), null, 0)); } fix.Sort((a, b) => a.s.CompareTo(b.s));
            // the curves of the whole track, then one height line over all of it
            var cs = new List<(Curve2 c, int from)>(); var at = new List<(float s, float? y)>(); float run = 0; at.Add((0, fix[0].y)); var gaps = new List<(float a, float b)>(); var joinAt = new List<(float j, float s)>();
            for (int i = 0; i + 1 < fix.Count; i++)
            {
                var u = fix[i]; var v = fix[i + 1]; if (t.Joins.Contains(u.s) && u.gap == 0 && u.y == null) joinAt.Add((u.s, run)); if (u.gap == 1) { float l = u.p.DistanceTo(v.p); gaps.Add((run, run + l)); cs.Add((Curve2.Line(u.p, v.p), -1)); run += l; at.Add((run, v.y)); continue; }
                var part = Part(t.P, u.s, Math.Max(u.s + 0.1f, v.s)); part[0] = u.p; part[^1] = v.p; for (int k = part.Count - 2; k > 0; k--) if (part[k].DistanceTo(u.p) < 6 || part[k].DistanceTo(v.p) < 6) part.RemoveAt(k); var c = u.p.DistanceTo(v.p) < 1 ? new List<Curve2>() : Fit(part, u.d, v.d, 40) ?? new() { Curve2.Line(u.p, v.p) }; if (u.d is { } du && v.d is { } dv && c.Count > 0) { bool Smooth(List<Curve2> q) { if (q.Exists(x => x.IsArc && x.R < 22) || q[0].Dir(0).Dot(du) < 0.95f || q[^1].Dir(q[^1].Length).Dot(dv) < 0.95f) return false; for (int k = 1; k < q.Count; k++) if (q[k - 1].Dir(q[k - 1].Length).Dot(q[k].Dir(0)) < 0.95f) return false; return true; } if (!Smooth(c)) foreach (var q in new[] { PathMaker.Biarc(u.p, du, v.p, dv), PathMaker.Smooth(u.p, du, v.p, dv) }) if (q != null && q.Count > 0 && Smooth(q) && q.Sum(x => x.Length) < 1.5f * u.p.DistanceTo(v.p)) { c = q; break; } } foreach (var x in c) { if (x.Length < 0.3f) continue; cs.Add((x, i)); run += x.Length; } at.Add((run, v.y));
            }
            int n = Math.Max(2, (int)(run / 6) + 1); float ds = run / (n - 1); (Vector2 p, Vector2 d) On(float s) { foreach (var (c, _) in cs) { if (s <= c.Length) return (c.At(s), c.Dir(s)); s -= c.Length; } return (cs[^1].c.B, cs[^1].c.Dir(cs[^1].c.Length)); }
            var g = new float[n]; var lv = new int[n]; for (int i = 0; i < n; i++) { var p = On(i * ds).p; g[i] = _c.Hf.Sample(p.X, p.Y); lv[i] = t.L[Math.Clamp((int)(Foot(t.P, p).s / t.Len * (t.L.Count - 1)), 0, t.L.Count - 1)]; }
            var lo = new float[n]; var hi = new float[n]; Array.Fill(lo, -1e6f); Array.Fill(hi, 1e6f); float Grade = t.Kind == "coaster" ? 0.035f : 0.058f; var hard = new Dictionary<int, float>(); void Pin(float s, float y) { int i = Math.Clamp((int)MathF.Round(s / ds), 0, n - 1); lo[i] = hi[i] = y; hard[i] = y; } var want = new float[n]; for (int i = 0; i < n; i++) { float sum = 0, wt = 0; for (int k = -10; k <= 10; k++) if (i + k >= 0 && i + k < n) { sum += Math.Max(g[i + k], 1.2f); wt++; } want[i] = sum / wt + 0.25f; }
            foreach (var (s, y) in at) if (y is { } q) Pin(s, q); for (int i = 0; i < n; i++) if (g[i] < 0.3f && lo[i] < -1e5f && hi[i] > 1e5f) lo[i] = 3.6f; float st = 0; var up = new bool[n]; var said = new List<string>(); foreach (var (c, _) in cs) { foreach (var e in _c.Net.EdgesIn(c.Bounds(2))) { hits.Clear(); Curve2.Intersect(c, e.C, hits); foreach (var (sa, sb) in hits) { int i = Math.Clamp((int)MathF.Round((st + sa) / ds), 0, n - 1); float oy = e.HeightAt(sb); int l = lv[i]; bool pinned = lo[i] == hi[i]; if (pinned) continue; if (l > 0 && !(e.BridgeAt(sb) && oy > g[i] + 8)) { lo[i] = Math.Max(lo[i], oy + 6.2f); over++; for (int k = Math.Max(0, i - 3); k <= Math.Min(n - 1, i + 3); k++) up[k] = true; } else if (e.T.Fast && !e.BridgeAt(sb) && oy < g[i] + 4.2f) { lo[i] = Math.Max(lo[i], oy + 6.2f); over++; for (int k = Math.Max(0, i - 3); k <= Math.Min(n - 1, i + 3); k++) up[k] = true; } else if (e.BridgeAt(sb) && oy > g[i] + 4.2f) { hi[i] = Math.Min(hi[i], oy - 5.6f); under++; } else { lo[i] = hi[i] = oy - 0.4f; levels++; } } } st += c.Length; }
            float[] Env(float[] v, bool low) { var o = (float[])v.Clone(); float m = Grade * ds; for (int i = 1; i < n; i++) o[i] = low ? Math.Max(o[i], o[i - 1] - m) : Math.Min(o[i], o[i - 1] + m); for (int i = n - 2; i >= 0; i--) o[i] = low ? Math.Max(o[i], o[i + 1] - m) : Math.Min(o[i], o[i + 1] + m); return o; }
            Viaduct(t, lv, g, want, lo, hi, ds, Grade, s => On(s).p);
            var L = Env(lo, true); var H = Env(hi, false); var wa = Env(want, true); var wb = Env(want, false); var Y = new float[n]; for (int i = 0; i < n; i++) { float y = (wa[i] + wb[i]) / 2; if (L[i] > H[i] + 0.01f) { if (L[i] > H[i] + 1.5f) bad++; y = (L[i] + H[i]) / 2; } else y = Math.Min(H[i], Math.Max(L[i], y)); Y[i] = y; } { var a1 = new float[n]; var a2 = new float[n]; Array.Fill(a1, -1e6f); Array.Fill(a2, 1e6f); foreach (var (i, y) in hard) a1[i] = a2[i] = y; a1 = Env(a1, true); a2 = Env(a2, false); for (int i = 0; i < n; i++) Y[i] = hard.TryGetValue(i, out float y) ? y : a1[i] > a2[i] ? (a1[i] + a2[i]) / 2 : Math.Clamp(Y[i], a1[i], a2[i]); } for (int i = 1; i < n; i++) steep = Math.Max(steep, MathF.Abs(Y[i] - Y[i - 1]) / ds);
            float High(float s) { float q = Math.Clamp(s / ds, 0, n - 1.001f); int i = (int)q; return Mathf.Lerp(Y[i], Y[Math.Min(n - 1, i + 1)], q - i); } foreach (var (j, s) in joinAt) { var (p, d) = On(s); joinY[(t, j)] = (p, d, High(s)); }
            float pos = 0; Vector2? was = null; foreach (var (c, from) in cs)
            {
                if (was is { } w0 && w0.Dot(c.Dir(0)) < 0.93f) { sharp++; Say($"   sharp corner of {t.Name} at {c.A.Round()}"); } was = c.Dir(c.Length); if (from < 0) { pos += c.Length; continue; } int parts = Math.Max(1, (int)MathF.Ceiling(c.Length / 400)); for (int k = 0; k < parts; k++) { var x = parts == 1 ? c : c.Sub(c.Length * k / parts, c.Length * (k + 1) / parts); float a = pos + c.Length * k / parts; int m = RoadNetwork.ProfileCount(x.Length); var ys = new float[m]; var br = new bool[m]; for (int i = 0; i < m; i++) { float s = a + x.Length * i / (m - 1); ys[i] = High(s); int q = Math.Clamp((int)MathF.Round(s / ds), 0, n - 1); br[i] = up[q] || ys[i] > g[q] + 4 || lv[q] > 0 && ys[i] > g[q] + 2.5f || g[q] < 0.3f; } var A = Node(x.A, ys[0]); var B = Node(x.B, ys[^1]); if (A == B) continue; ys[0] = A.Y; ys[^1] = B.Y; _track.Add(_c.Rail.AddEdge(A, B, RoadType.Of(RoadKind.Rail), x, ys, br, t.Kind == "coaster" ? "Coast tracks" : t.Name)); } pos += c.Length;
            }
        }
        _c.Rail.Commit(); _track.RemoveAll(e => !_c.Rail.Edges.ContainsKey(e.Id)); _c.TracksLaid(_track.Distinct()); int along = 0; foreach (var e in _track) for (float s = 6; s < e.Length; s += 12) { var p = e.C.At(s); if (_c.Net.Nearest(p, 14, out float es, x => !x.T.IsPath && MathF.Abs(x.HeightAt(x.C.Closest(p, out _)) - e.HeightAt(s)) < 4) is { } r && r.C.At(es).DistanceTo(p) < e.T.Half + r.T.Half - 1 && MathF.Abs(r.C.Dir(es).Dot(e.C.Dir(s))) > 0.8f) along += 12; }
        Say($"{_track.Count} pieces of track, {_track.Sum(e => e.Length) / 1000:0.0} km, {levels} level crossings wanted ({_c.Crossings.Count} there), {over} bridges over roads, {under} below roads, steepest {steep * 100:0.0} %, {bad} heights that do not fit, {sharp} sharp corners, {along} m along or in a street, ways out {_c.Rail.Nodes.Values.Count(n => n.Outside)}, separate nets {Nets()}");
    }
    int Nets() { var seen = new HashSet<RoadNode>(); int k = 0; foreach (var n in _c.Rail.Nodes.Values) { if (!seen.Add(n)) continue; k++; var q = new Stack<RoadNode>(); q.Push(n); while (q.Count > 0) foreach (var e in q.Pop().Edges) foreach (var m in new[] { e.A, e.B }) if (seen.Add(m)) q.Push(m); } return k; }

    void Lines1()
    {
        foreach (var (name, kind, stops, _) in _tl)
        {
            var bs = stops.Select(i => _halts.FirstOrDefault(h => h.No == i)).Where(h => h != null).Where(h => h.B != null || h.T != null).ToList(); if (bs.Count < 2) { Say($"   {name}: {bs.Count} stations here, no line"); continue; } var l = _c.NewLine(TransitKind.Train); l.Name = name; l.Loop = kind == "loop"; foreach (var h in bs) if (h.B is { } b) l.Stops.Add(new LineStop { P = b.Center, Y = b.Y, B = b.Id }); else if (_c.Rail.Nearest(At(h.T.P, h.S).p, 14, out float s) is { } e) l.Stops.Add(new LineStop { P = e.C.At(s), Y = e.HeightAt(s), At = e.C.At(s), AtY = e.HeightAt(s) }); if (name == "Orange Line" && bs.Count > 0) { }
        }
    }
    void Buses()
    {
        if (_bus.Count(b => b.at.Count > 1) == 0) return; int depots = 0; int need = 2 + (int)(_bus.Sum(b => Along(b.at)) / 1000 * 2 / 20 * 60 / 12 / 40); var spots = _bus.SelectMany(b => b.at).ToList(); var stand = new List<Vector2>(); for (int k = 0; k < need; k++) { var from = spots.OrderByDescending(p => stand.Count == 0 ? -p.DistanceTo(spots[spots.Count / 2]) : stand.Min(q => q.DistanceTo(p))).First(); bool done = false; for (float r = 0; r < 1800 && !done; r += 60) for (int a = 0; a < 12 && !done; a++) { var pl = _c.PlanCivic(CivicDef.Of(Look.BusDepot), from + Curve2.Unit(a * MathF.PI / 6 + r) * r); if (pl.Error != null || pl.Lost > 0 || _c.PlaceCivic(pl) is not { } b) continue; b.State = BuildState.Active; b.Progress = 1; done = true; depots++; } stand.Add(from); }
        int lost = 0, all = 0; foreach (var (name, loop, at) in _bus) { var l = _c.NewLine(TransitKind.Bus); l.Name = name.StartsWith("Rapid") ? name : "Bus " + name; l.Loop = loop; foreach (var p in at) { all++; LineStop s = null; for (float r = 0; r < 70 && s == null; r += 14) for (int a = 0; a < (r == 0 ? 1 : 8) && s == null; a++) s = _c.StopAt(TransitKind.Bus, p + Curve2.Unit(a * MathF.PI / 4) * r, out _); if (s == null) { lost++; continue; } if (!l.Stops.Any(x => x.At.DistanceTo(s.At) < 60)) l.Stops.Add(s); } if (l.Stops.Count < 2 || Along(at) < 1500) _c.DropLine(l); }
        // where a one-way street or a junction keeps the bus from a stop, the line does without it
        _c.LineChanged(); int gone = 0; for (int turn = 0; turn < 40; turn++) { bool any = false; foreach (var l in _c.MyLines.Where(l => l.Kind == TransitKind.Bus && l.Runs == null && l.Stops.Count > 2).ToList()) { int k = l.Stops.FindIndex(s => s.Lost); if (k < 0 || l.Trouble == null || !l.Trouble.StartsWith("No way")) continue; var m = System.Text.RegularExpressions.Regex.Matches(l.Trouble, @"\d+"); int a = int.Parse(m[0].Value) - 1; int drop = turn % 2 == 0 ? k : a < l.Stops.Count ? a : k; l.Stops.RemoveAt(drop); gone++; any = true; } if (!any) break; _c.LineChanged(); } if (gone > 0) Say($"   {gone} bus stops left out because no way leads on from them"); Say($"{depots} bus depots, {all} bus stops wanted, {lost} without a street");
    }
    void TransitReport(string when) { Say($"lines, {when}: {_c.Crossings.Count} level crossings; stations: " + string.Join(", ", _halts.Where(h => h.B != null || h.T != null).Select(h => $"{h.Name} {(h.B == null ? "platform only" : $"{h.Moved:0} m off")}"))); foreach (var l in _c.MyLines) GD.Print($"    {l.Name,-12} {l.Kind,-6} {l.Stops.Count,3} stops, {(l.Runs == null ? "DOES NOT RUN: " + l.Trouble : $"round trip {l.Runs.Length / 1000:0.0} km {l.Runs.Trip / 60:0} min, {l.Runs.Vehicles} vehicles, every {l.Runs.Headway / 60:0.0} min, {l.Runs.Riders:0} riders a day{(l.Runs.Outside ? ", tracks reach the edge" : "")}")}"); }
    /// <summary>As many vehicles as the real timetable needs in the day: minutes between two of them. --fleet auto leaves it to the game.</summary>
    void Fleets()
    {
        if (ShotRig.Arg("fleet") == "auto") return; foreach (var l in _c.MyLines) { if (l.Runs == null) continue; float every = l.Name switch { "Blue Line" => 7.5f, "Green Line" or "Orange Line" or "Copper Line" => 15, "Coaster" => 40, "Silver Line" or "Sprinter" => 30, "Rapid 201" or "Bus 7" => 10, "Rapid 215" or "Rapid 225" or "Rapid 235" or "Bus 10" or "Bus 3" or "Bus 13" => 15, _ => 20 }; l.Vehicles = Math.Max(1, (int)MathF.Round(l.Runs.Trip / 60 / every)); } _c.LineChanged();
    }
    void CheckTracks()
    {
        int odd = 0, inside = 0, steep = 0; var names = new Dictionary<string, float>(); var hits = new List<(float, float)>(); foreach (var e in _c.Rail.Edges.Values)
        {
            foreach (var x in _c.Net.EdgesIn(e.C.Bounds(2))) { hits.Clear(); Curve2.Intersect(e.C, x.C, hits); foreach (var (sa, sb) in hits) { float dy = e.HeightAt(sa) - x.HeightAt(sb); if (MathF.Abs(dy) > 0.9f && MathF.Abs(dy) < 4.4f) { odd++; if (odd < 12) GD.Print($"    height at {e.C.At(sa).Round()} {x.Name}: track {dy:0.0} m over the road"); } } }
            foreach (var h in _c.BuildingsIn(e.C.Bounds(6))) { if (h.Civic?.Stop != null) continue; for (float s = 0; s <= e.Length; s += 4) if (Poly.Contains(h.Ground, e.C.At(s), 2)) { inside++; if (inside < 8) GD.Print($"    {h.Look} {h.Name} on the track at {e.C.At(s).Round()}"); break; } }
            for (int i = 1; i < e.Y.Length; i++) if (MathF.Abs(e.Y[i] - e.Y[i - 1]) / (e.Length / (e.Y.Length - 1)) > 0.062f) { steep++; break; }
            for (float s = 3; s < e.Length; s += 6) { var p = e.C.At(s); if (_c.Net.Nearest(p, 14, out float es, x => !x.T.IsPath && MathF.Abs(x.HeightAt(x.C.Closest(p, out _)) - e.HeightAt(s)) < 4) is { } q && q.C.At(es).DistanceTo(p) < e.T.Half + q.T.Half - 1 && MathF.Abs(q.C.Dir(es).Dot(e.C.Dir(s))) > 0.8f) names[q.Name] = names.GetValueOrDefault(q.Name) + 6; }
        }
        Say($"tracks checked: {odd} crossings neither level nor clear, {inside} buildings on a track, {steep} pieces steeper than 6 %; along or in a street: " + string.Join(", ", names.OrderByDescending(x => x.Value).Take(9).Select(x => $"{x.Key} {x.Value:0} m")) + $"; short pieces under 25 m {_c.Rail.Edges.Values.Count(e => e.Length < 25)}");
    }
    void TransitMap1()
    {
        if (ShotRig.Arg("out") is not { } dir) return; const int px = 3200; float k = px / (float)W.Size; var im = Image.CreateEmpty(px, px, false, Image.Format.Rgb8); im.Fill(new Color(0.94f, 0.94f, 0.91f)); void Dot(Vector2 p, int R, Color c) { p *= k; for (int y = -R; y <= R; y++) for (int x = -R; x <= R; x++) { int a = (int)p.X + x, b = (int)p.Y + y; if (a >= 0 && b >= 0 && a < px && b < px) im.SetPixel(a, b, c); } }
        foreach (var e in _c.Net.Edges.Values) for (float s = 0; s <= e.Length; s += 4) Dot(e.C.At(s), e.T.Fast ? 1 : 0, e.T.Fast ? new Color(0.65f, 0.7f, 0.85f) : new Color(0.78f, 0.78f, 0.78f)); foreach (var l in _c.MyLines.Where(l => l.Kind == TransitKind.Bus && l.Runs != null)) foreach (var (e, d, s0, s1) in l.Runs.Way) for (float s = Math.Min(s0, s1); s <= Math.Max(s0, s1); s += 4) Dot(e.C.At(s), 1, new Color(0.45f, 0.75f, 0.5f)); foreach (var e in _c.Rail.Edges.Values) for (float s = 0; s <= e.Length; s += 2) Dot(e.C.At(s), 2, e.BridgeAt(s) ? new Color(0.85f, 0.2f, 0.15f) : new Color(0.15f, 0.25f, 0.6f)); foreach (var h in _halts) if (h.B != null) Dot(h.B.Center, 7, Colors.Black); else if (h.Why != null) Dot(h.P, 7, new Color(1, 0.55f, 0)); im.SavePng(Path.Combine(dir, "transit.png"));
    }
}