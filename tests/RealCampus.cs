using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Part of RealCity: the campus of UC San Diego. The footpaths first, then every hall with the plan, size and direction that covers most of the real outline, at last lawns and eucalyptus. The lists come from CampusWalks.cs of the converter: "walk:P:0" (P wide, F narrow, then the number of the point) and "uc:look:floors:shape".</summary>
public partial class RealCity
{
    /// <summary>The grounds of the university in coordinates of the first map, the same lines as CampusLots.On in the converter.</summary>
    static bool OnCampus(Vector2 m) { float x = m.X, z = m.Y; return x is > -2442 and < -1130 && z is > -15080 and < -12640 && !(x > -1492 && z > -13405) && !(x > -1960 && z > -12990) && !(x < -2200 && z < -14740) || x is > -970 and < -360 && z is > -14000 and < -13270 || x is > -1000 and < -450 && z is >= -13270 and < -12900; }
    static Vector2 Corner0 => new Vector2(W.TX, W.TZ) * W.Tile;
    /// <summary>Open lawns and squares where no grove belongs: middle and half sizes. Fields get a playing field.</summary>
    static readonly (string Name, float X, float Z, float W, float D, int Fields)[] Lawns = { ("Warren Field", -1188, -13736, 138, 62, 2), ("Marshall Field", -2222, -13951, 62, 55, 1), ("North Athletic Field", -2054, -14526, 144, 74, 2), ("Muir Field", -2351, -13392, 52, 70, 1), ("", -2103, -13584, 60, 36, 0), ("", -2063, -13562, 44, 40, 0), ("", -1650, -13624, 36, 34, 0), ("", -1800, -13700, 26, 50, 0), ("", -1857, -13600, 24, 230, 0), ("", -2190, -13125, 40, 34, 0) };

    void Campus()
    {
        var walks = _places.Where(p => p.Kind.StartsWith("walk:")).ToList(); _places.RemoveAll(p => p.Kind.StartsWith("walk:")); var halls = _places.Where(p => p.Kind.StartsWith("uc:")).ToList(); _places.RemoveAll(p => p.Kind.StartsWith("uc:")); if (walks.Count + halls.Count == 0) return; var o = Corner0; _places.RemoveAll(p => p.Kind is "college" or "university" or "school1" or "library" && OnCampus(p.P + o)); foreach (var r in _realAt.Values) r.RemoveAll(q => OnCampus(q.P + o)); _real.RemoveAll(q => OnCampus(q.P + o)); for (int j = 0; j < _uh; j++) for (int i = 0; i < _uw; i++) if (_zone[j * _uw + i] is > 0 and < (byte)Zone.Count && OnCampus(_u0 + new Vector2(i, j) * _us + o)) _zone[j * _uw + i] = 0; /* every house of the campus comes one by one */ bool free = _c.Free; _c.Free = true;
        if (ShotRig.Arg("walks", "1") != "0") Walks(walks); foreach (var f in Lawns) { for (int k = 0; k < f.Fields; k++) { var at = new Vector2(f.X + (f.Fields == 1 ? 0 : (k - 0.5f) * f.W), f.Z) - Corner0; if (W.Inside(at.X, at.Y, 60) && PutNear(Look.SportsField, at, k == 0 ? f.Name : "", 70, 0, 0) is null) GD.Print($"   no room for {f.Name}"); } } if (halls.Count > 0) Halls(halls); _c.Free = free;
    }

    // ------------------------------------------------------------ footpaths

    int _paths; readonly Dictionary<string, int> _pathNo = new();
    void Walks(List<Place> pts)
    {
        var lines = new List<(bool wide, string name, List<Vector2> p)>(); foreach (var q in pts) { var t = q.Kind.Split(':'); if (t[2] == "0") lines.Add((t[1] == "P", q.Name, new())); lines[^1].p.Add(q.P); } float want = 0; int cut = 0; var made = new List<RoadEdge>();
        foreach (var (wide, name, p0) in lines)
        {
            float half = wide ? 8 : 2; var p = Ashore(p0, half); float l = Along(p); want += l; int n = Math.Max(2, (int)(l / 3)); var free = new bool[n + 1]; for (int i = 0; i <= n; i++) { var (q, d) = At(p, l * i / n); free[i] = Open(q, d, half); }
            // a few blocked meters in the middle of a line are a street it crosses at an angle; longer ones part it
            for (int i = 0; i <= n;) { int j = i; while (j <= n && free[j] == free[i]) j++; if (!free[i]) cut++; else if ((j - i) * l / n > 18) Lay(Part(p, l * i / n, Math.Min(l, l * (j - 1) / n)), wide, name, 0); i = j; }
        }
        // a street that ends just before a walk, like the little ones along the beaches, gets the last steps to it
        int ends = 0; foreach (var k in _c.Net.Nodes.Values.Where(k => k.Edges.Count == 1 && !k.Outside && k.Edges[0].T is { IsPath: false, Fast: false, IsRamp: false } && !k.Edges[0].AnyBridge).ToList())
        {
            if (k.Edges.Count != 1 || _c.Net.Nearest(k.P, 60, out float s, e => e.T.IsPath) is not { } w) continue; if (s < 12) s = 0; else if (s > w.Length - 12) s = w.Length; var to = w.C.At(s); var d = to - k.P; float l = d.Length(); var e0 = k.Edges[0]; var on = e0.B == k ? e0.C.Dir(e0.Length) : -e0.C.Dir(0); if (l < w.T.Half + 10 || on.Dot(d / l) < 0.3f || !Open(k.P + d * 0.5f, d / l, 2)) continue;
            var plan = _c.Planner.Plan(new() { Curve2.Line(k.P, to) }, RoadType.Of(RoadKind.Path), 0, 0); if (plan.Error == null && plan.Demolished == 0 && _c.BuildRoad(plan) is { Count: > 0 }) ends++;
        }
        var paths = _c.Net.Edges.Values.Where(e => e.T.IsPath).ToList(); int loose = paths.SelectMany(e => new[] { e.A, e.B }).Distinct().Count(k => k.Edges.Count == 1), streets = paths.SelectMany(e => new[] { e.A, e.B }).Distinct().Count(k => k.Edges.Any(e => !e.T.IsPath));
        Say($"footpaths: {_paths} of {lines.Count} lines laid, {want / 1000:0.0} km on the map, {paths.Sum(e => e.Length) / 1000:0.0} km here in {paths.Count} pieces ({paths.Count(e => e.T.Kind == RoadKind.Promenade)} wide), {paths.Count(e => e.Length < 20)} under 20 m, {streets} places where they meet streets ({ends} at the end of one), {loose} loose ends, {cut} blocked stretches"); if (_pathNo.Count > 0) Say("   not: " + string.Join(", ", _pathNo.OrderByDescending(k => k.Value).Select(k => $"{k.Key} {k.Value}")));
    }
    /// <summary>The beaches of the game are a little narrower than the real ones here and there: a walk that would stand in the surf moves inland.</summary>
    List<Vector2> Ashore(List<Vector2> p, float half)
    {
        float l = Along(p); int n = Math.Max(2, (int)(l / 12)); var to = new float[n + 1]; bool any = false; bool Dry(Vector2 q, Vector2 side) => W.Inside(q.X, q.Y, 2) && Math.Min(_c.Hf.Sample(q.X, q.Y), Math.Min(_c.Hf.Sample(q.X + side.X, q.Y + side.Y), _c.Hf.Sample(q.X - side.X, q.Y - side.Y))) > 1.5f;
        for (int i = 0; i <= n; i++) { var (q, _) = At(p, l * i / n); var r = Curve2.RightOf(DirAt(p, l * i / n, 20)); for (int k = 0; k < 24; k++) { float x = (k + 1) / 2 * 5 * (k % 2 == 0 ? 1 : -1); if (!Dry(q + r * x, r * (half + 3))) continue; to[i] = x; break; } any |= to[i] != 0; } if (!any) return p;
        // the same way over in long gentle curves: the widest step of a stretch counts for its neighbors too
        var wide = to.Select((x, i) => { float m = x; for (int k = Math.Max(0, i - 4); k <= Math.Min(n, i + 4); k++) if (MathF.Abs(to[k]) > MathF.Abs(m) && (x == 0 || MathF.Sign(to[k]) == MathF.Sign(x))) m = to[k]; return m; }).ToArray(); var o = new List<Vector2>(); for (int i = 0; i <= n; i++) { float m = 0; int c = 0; for (int k = Math.Max(0, i - 4); k <= Math.Min(n, i + 4); k++) { m += wide[k]; c++; } o.Add(At(p, l * i / n).p + Curve2.RightOf(DirAt(p, l * i / n, 20)) * (m / c)); } return o;
    }
    /// <summary>Whether a walk can lie here: on no lot, and not along a street, which has a sidewalk of its own.</summary>
    bool Open(Vector2 q, Vector2 d, float half)
    {
        var r = Curve2.RightOf(d) * (half + 0.6f); if (!W.Inside(q.X, q.Y, 12) || Math.Min(_c.Hf.Sample(q.X, q.Y), Math.Min(_c.Hf.Sample(q.X + r.X, q.Y + r.Y), _c.Hf.Sample(q.X - r.X, q.Y - r.Y))) < 1) return false; foreach (var b in _c.BuildingsIn(new Rect2(q, Vector2.Zero).Grow(half + 2))) if (Poly.Contains(b.Ground, q) || Poly.Contains(b.Ground, q + r) || Poly.Contains(b.Ground, q - r)) return false;
        foreach (var net in new[] { _c.Net, _c.Rail }) foreach (var e in net.EdgesIn(new Rect2(q, Vector2.Zero).Grow(40))) { if (e.T.IsSubway || e.T.IsPath && _own.Contains(e)) continue; float s = e.C.Closest(q, out float off); if (s < 0.1f || s > e.Length - 0.1f || MathF.Abs(e.HeightAt(s) - _c.Hf.Sample(q.X, q.Y)) > 5) continue; if (e.T.Fast && off < e.T.Half + half + 1 || off < e.T.Half + half * 0.8f && MathF.Abs(e.C.Dir(s).Dot(d)) > 0.8f) return false; } return true;
    }
    readonly HashSet<RoadEdge> _own = new();

    /// <summary>One line as a path: its ends go to the street or path that is near, straight across from it. What does not fit whole is tried narrower, then in halves.</summary>
    void Lay(List<Vector2> p, bool wide, string name, int deep)
    {
        var type = RoadType.Of(wide ? RoadKind.Promenade : RoadKind.Path); var q = Joined(Joined(p, type), type, true); if (Along(q) < 16) return; string why = "no line"; foreach (var c in Shapes(q, type)) { var plan = _c.Planner.Plan(c, type, 0, 0); if (plan.Error != null || plan.Demolished > 0 || plan.Bridge.Count(b => b) > 1) { why = plan.Error ?? (plan.Demolished > 0 ? "Houses in the way" : "Needs a bridge"); continue; } var made = _c.BuildRoad(plan); if (made == null || made.Count == 0) continue; _paths++; foreach (var e in made) { if (!string.IsNullOrEmpty(name)) e.Name = name; } return; }
        if (wide && deep > 1) { Lay(p, false, name, deep); return; } float l = Along(p); if (l > 70 && deep < 4) { Lay(Part(p, 0, l / 2), wide, name, deep + 1); Lay(Part(p, l / 2, l), wide, name, deep + 1); return; }
        _pathNo[why] = _pathNo.GetValueOrDefault(why) + 1; if (ShotRig.Arg("pathwhy") == "1") GD.Print($"   no path at {At(p, l / 2).p.Round()}, {l:0} m, {(wide ? "wide" : "narrow")} {name}: {why}");
    }
    static IEnumerable<List<Curve2>> Shapes(List<Vector2> q, RoadType t) { List<Curve2> c = null; try { c = Pieces(q, t); } catch (Exception) { } if (c != null) yield return c; var l = new List<Curve2>(); for (int i = 1; i < q.Count; i++) l.Add(Curve2.Line(q[i - 1], q[i])); yield return l; yield return new() { Curve2.Line(q[0], q[^1]) }; }
    List<Vector2> Joined(List<Vector2> p, RoadType t, bool back = false)
    {
        p = new(p); if (!back) p.Reverse(); else p.Reverse(); var end = p[^1]; var e = _c.Net.Nearest(end, 44, out float s, x => !x.T.Fast && !x.T.IsRamp && !x.T.IsSubway && !x.BridgeAt(x.C.Closest(end, out _)) && x.C.Closest(end, out float d) >= 0 && d < x.T.Half + 24); if (e == null) return p;
        // back from the edge of the street, then straight over to its middle
        float keep = e.T.Half + t.Half * 0.5f + 5, l = Along(p); for (float a = l; a > l * 0.5f && a > 12; a -= 2) { var (m, _) = At(p, a); float at = e.C.Closest(m, out float d); if (d < keep) continue; float Near(RoadNode n) => n.Edges.Any(x => x.T.IsPath) ? e.T.IsPath ? 14 : 30 : 9; /* two paths that reach a street close together cross it at one place */ if (at < Near(e.A)) at = 0; else if (at > e.Length - Near(e.B)) at = e.Length; var to = at <= 0 ? e.A.P : at >= e.Length ? e.B.P : e.C.At(at); var o = Part(p, 0, a); if (o[^1].DistanceTo(to) < 5) o[^1] = to; else o.Add(to); return o; } return p;
    }

    // ------------------------------------------------------------ halls

    readonly record struct Shape(float Fit, float Front, int W, int D, int Kind);
    void Halls(List<Place> todo)
    {
        int made = 0, homes = 0, jobs = 0, far = 0; float fit = 0, off = 0; var why = new Dictionary<string, int>(); var kinds = new Dictionary<Look, (int all, int made)>(); foreach (var m in todo.OrderByDescending(m => m.W * m.D * (m.Name != "" ? 2 : 1)))
        {
            var part = m.Kind.Split(':'); var look = Enum.Parse<Look>(part[1]); int floors = int.Parse(part[2]); ulong bits = ulong.Parse(part[3], System.Globalization.NumberStyles.HexNumber); string no = null; var b = Hall(m, look, floors, bits, ref no, out float f, out float shift); var k = kinds.GetValueOrDefault(look); kinds[look] = (k.all + 1, k.made + (b == null ? 0 : 1)); if (b == null) { no ??= "no plan fits"; why[no] = why.GetValueOrDefault(no) + 1; if (ShotRig.Arg("sitewhy") == "1") GD.Print($"   no {look} at {m.P.Round()} {m.W:0} x {m.D:0} {m.Name}: {no}, {(InWay(m.P, m.W, m.D))}"); continue; }
            made++; fit += f; off += shift; if (m.Name != "") b.Name = m.Name; b.Age = 400; if (b.IsHome) homes += b.Capacity; else jobs += b.Capacity; if (b.Edge.C.At(b.EdgeS).DistanceTo(b.FrontMid) > 45) far++;
        }
        Say($"campus: {made} of {todo.Count} halls, their outlines cover the real ones by {fit / Math.Max(1, made):P0}, {off / Math.Max(1, made):0.0} m beside the real spot on average, {jobs:N0} jobs, room for {homes:N0} students, {far} reached on foot; " + string.Join(", ", kinds.Select(k => $"{k.Key} {k.Value.made}/{k.Value.all}"))); if (why.Count > 0) Say("   not: " + string.Join(", ", why.OrderByDescending(k => k.Value).Select(k => $"{k.Key} {k.Value}")));
    }
    string InWay(Vector2 p, float w, float d) { float r = Math.Min(w, d) / 2; return string.Join(", ", _c.Net.EdgesIn(new Rect2(p, Vector2.Zero).Grow(r)).Select(e => (e, d: e.C.At(e.C.Closest(p, out float x)).DistanceTo(p))).Where(q => q.d < r).OrderBy(q => q.d).Take(3).Select(q => $"{q.e.T.Kind} {q.e.Name} {q.d:0} m")); }
    readonly Dictionary<(Look, int), int[]> _seeds = new(); int SeedFor(Look l, int kind, int turn) { if (!_seeds.TryGetValue((l, kind), out var s)) _seeds[(l, kind)] = s = Enumerable.Range(0, 4000).Where(q => BuildingFactory.VariantOf(l, q) == kind).Take(40).ToArray(); return s[turn % s.Length]; }

    Building Hall(Place m, Look look, int floors, ulong bits, ref string no, out float fit, out float shift)
    {
        fit = shift = 0; int stage = Enumerable.Range(1, 5).OrderBy(s => Math.Abs(CityGame.Lot.CampusFloors(look, s) - floors)).First(), luck = Math.Abs((int)(m.P.X * 7 + m.P.Y * 13)); float a = m.Angle * MathF.PI / 180; var u = Curve2.Unit(a); var v = Curve2.RightOf(u); if (v.Dot(new Vector2(-u.Y, u.X)) < 0) v = -v; var (w0, w1, d0, d1) = BuildingFactory.SizeRange(look);
        const int N = 22; float bw = m.W + 10, bd = m.D + 10; var pt = new List<(Vector2 p, bool on)>(N * N); for (int i = 0; i < N; i++) for (int j = 0; j < N; j++) { float x = ((i + 0.5f) / N - 0.5f) * bw, y = ((j + 0.5f) / N - 0.5f) * bd; int p = (int)MathF.Floor((x / m.W + 0.5f) * 8), q = (int)MathF.Floor((y / m.D + 0.5f) * 8); pt.Add((u * x + v * y, p is >= 0 and < 8 && q is >= 0 and < 8 && (bits >> (q * 8 + p) & 1) != 0)); } int real = pt.Count(p => p.on);
        var l = new List<Shape>(); for (int turn = 0; turn < 4; turn++)
        {
            float front = a + MathF.PI / 2 + turn * MathF.PI / 2; var f = Curve2.Unit(front); var side = new Vector2(f.Y, -f.X); int w = (int)MathF.Round(((turn % 2 == 0 ? m.W : m.D) + 5) / 8), d = (int)MathF.Round(((turn % 2 == 0 ? m.D : m.W) + 7) / 8); var local = pt.Select(p => (new Vector2(p.p.Dot(side), p.p.Dot(f)), p.on)).ToArray();
            for (int cw = Math.Max(w0, (int)(w * 0.55f)); cw <= Math.Min(w1, Math.Max(w0, w + 1)); cw++) for (int cd = Math.Max(d0, (int)(d * 0.55f)); cd <= Math.Min(d1, Math.Max(d0, d + 1)); cd++) for (int k = 0; k < 8; k++) { int kind = (k + luck) % 8; var plan = CityGame.Lot.CampusPlan(look, stage, kind, cw, cd); var box = Poly.Bounds(plan); int both = 0, mine = 0; foreach (var (p, on) in local) if (box.HasPoint(p) && Poly.Contains(plan, p)) { mine++; if (on) both++; } l.Add(new((float)both / Math.Max(1, real + mine - both), front, cw, cd, kind)); }
        }
        float best = -1; Shape got = default; var spot = Vector2.Zero; int tries = 0; foreach (var s in l.GroupBy(s => (s.Front, s.W, s.D)).Select(g => g.MaxBy(s => s.Fit)).OrderByDescending(s => s.Fit)) for (int k = 0; k < 25; k++)
        {
            float r = k == 0 ? 0 : k < 9 ? 4 : k < 17 ? 8 : 13, score = s.Fit - r * 0.011f; if (s.Fit < 0.22f || score + 0.05f <= best) break; tries++; var p = m.P + (k == 0 ? Vector2.Zero : Curve2.Unit(a + (k - 1) * MathF.PI / 4) * r); var q = City.FreeQuad(p, s.Front, s.W, s.D); if (_c.PlaceError(q, look) is { } e) { no ??= e; continue; } if (OnRoad(q)) { no ??= "On a sidewalk"; continue; }
            float lo = 1e9f, hi = -1e9f; foreach (var c in q) { float h = _c.Hf.Sample(c.X, c.Y); lo = Math.Min(lo, h); hi = Math.Max(hi, h); } if (hi - lo > 12) { no = "Too steep"; continue; } var mid = (q[0] + q[1]) / 2; var road = _c.Net.Nearest(mid, City.SiteReach - 2, out float at, x => x.T.Zonable && !x.BridgeAt(x.C.Closest(mid, out _))); if (road == null) { no = "No street near"; continue; }
            // of two that fit alike the one whose door looks at a path or street
            var walk = _c.Net.Nearest(mid, 70, out float on, x => x.T.IsPath || x.T.Zonable); if (walk != null) score += 0.05f * Curve2.Unit(s.Front).Dot((walk.C.At(on) - mid).Normalized()); if (score > best) { best = score; got = s; spot = p; }
        }
        if (best < 0) return null; var b = _c.PlaceFree(look, stage, 2, SeedFor(look, got.Kind, luck), spot, got.Front, got.W, got.D, true); if (b == null) { no = "Refused"; return null; } if (b.Edge == null) { _c.TearDown(b); no = "No way to a street"; return null; } fit = got.Fit; shift = spot.DistanceTo(m.P); return b;
    }

    // ------------------------------------------------------------ groves

    /// <summary>Eucalyptus: rows along the wide walks, and the groves the campus is known for wherever nothing else stands.</summary>
    void Groves()
    {
        if (!_c.Buildings.Values.Any(b => b.Look is Look.UcScience or Look.UcConcrete)) return; int n = 0, rows = 0; bool Free(Vector2 p, float room) { if (!W.Inside(p.X, p.Y, 8) || _c.Hf.Sample(p.X, p.Y) < 1) return false; foreach (var net in new[] { _c.Net, _c.Rail }) foreach (var e in net.EdgesIn(new Rect2(p, Vector2.Zero).Grow(30))) { e.C.Closest(p, out float d); if (d < e.T.Half + (e.T.IsPath ? 1.5f : room)) return false; } foreach (var b in _c.BuildingsIn(new Rect2(p, Vector2.Zero).Grow(3))) if (Poly.Contains(b.Ground, p) || Poly.Penetration(b.Ground, new[] { p + new Vector2(-2, -2), p + new Vector2(2, -2), p + new Vector2(2, 2), p + new Vector2(-2, 2) }) > 0) return false; return true; }
        foreach (var e in _c.Net.Edges.Values.Where(e => e.T.Kind == RoadKind.Promenade && OnCampus(e.C.At(e.Length / 2) + Corner0)).ToList()) for (float s = 10; s < e.Length - 8; s += 13) foreach (int side in new[] { -1, 1 }) { var p = e.C.At(s) + e.C.Right(s) * side * (e.T.Half + 2.6f + _r.NextSingle() * 1.5f); if (Free(p, 4)) { _c.PlaceTree(6, p, 13 + 8 * _r.NextSingle(), _r.NextSingle() * 6.28f); rows++; } }
        var o = Corner0; for (float z = -15080; z < -12640; z += 7.5f) for (float x = -2442; x < -360; x += 7.5f)
        {
            var m = new Vector2(x + _r.NextSingle() * 6, z + _r.NextSingle() * 6); if (!OnCampus(m)) continue; float thick = EnvNoise.Fbm(m.X / 75, m.Y / 75, 53, 2) + 0.5f; if (_r.NextSingle() > (thick - 0.38f) * 2f || Lawns.Any(l => MathF.Abs(m.X - l.X) < l.W && MathF.Abs(m.Y - l.Z) < l.D)) continue; if (!Free(m - o, 5)) continue; _c.PlaceTree(_r.Next(9) == 0 ? 7 : 6, m - o, 13 + 13 * _r.NextSingle(), _r.NextSingle() * 6.28f); n++;
        }
        var walked = _c.Net.Edges.Values.Where(e => e.T.IsPath).ToList(); Say($"campus: {n} eucalyptus in groves, {rows} along the walks");
    }
    /// <summary>Whether anybody uses the paths.</summary>
    void WalkCheck() { var l = _c.Net.Edges.Values.Where(e => e.T.IsPath).ToList(); if (l.Count == 0) return; Say($"footpaths in use: {l.Count(e => e.Walkers[0] + e.Walkers[1] > 0.5f)} of {l.Count} pieces, " + string.Join(", ", l.Where(e => e.Name != null).GroupBy(e => e.Name).Select(g => (g.Key, Most: g.Max(e => e.Walkers[0] + e.Walkers[1]))).OrderByDescending(g => g.Most).Take(8).Select(g => $"{g.Key} {g.Most:0}"))); }
}