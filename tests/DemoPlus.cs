using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Harbor Mesa Plus: the demo city in the corner of land four times as big, with satellite hubs and suburban centers around it (--plus file of Harbor Mesa --out folder; --stop land only draws the land, --stop roads ends after the streets, --days 600 how long it grows).</summary>
public partial class Demo
{
    const float Old = 8192; readonly List<(Center c, string name)> _cores = new(); readonly List<(Vector2 p, int k)> _exits = new();
    /// <summary>A freeway over hills and canyons: in pieces, each end at a height that never climbs more than four and a half percent and never digs deep.</summary>
    void Rolling(float g, params Curve2[] mid) => Rolling(g, 9, 0.05f, mid);
    void Rolling(float g, float dig, float steep, params Curve2[] mid)
    {
        float all = mid.Sum(c => c.Length); int n = (int)(all / 25) + 1; Vector2 At(float s) { foreach (var c in mid) { if (s <= c.Length) return c.At(s); s -= c.Length; } return mid[^1].B; } var y = new float[n + 1]; for (int i = 0; i <= n; i++) y[i] = Math.Max(Hgt(At(all * i / n)), W.Water + 5) - (i == 0 || i == n ? 0 : dig); float step = all / n * steep; for (int i = 1; i <= n; i++) y[i] = Math.Max(y[i], y[i - 1] - step); for (int i = n - 1; i >= 0; i--) y[i] = Math.Max(y[i], y[i + 1] - step);
        float Over(float s) { float u = Math.Clamp(s / all * n, 0, n - 0.001f); int i = (int)u; float h = Mathf.Lerp(y[i], y[i + 1], u - i), over = h - Hgt(At(s)); return over < 3 ? 0 : over; } var parts = new List<(Curve2 c, float a, float b)>(); float at = 0; foreach (var c in mid) { int k = Math.Max(1, (int)MathF.Round(c.Length / 420)); for (int i = 0; i < k; i++) { var q = c.Sub(c.Length * i / k, c.Length * (i + 1) / k); parts.Add((q, Over(at), Over(at + q.Length))); at += q.Length; } }
        foreach (var (c, a, b) in parts) { Lay(RoadKind.Highway, new List<Curve2> { Beside(c, g) }, a, b); Lay(RoadKind.Highway, new List<Curve2> { Beside(c, -g).Reversed() }, b, a); }
    }
    static bool New(Vector2 p) => p.X > Old - 90 || p.Y > Old - 90;
    void Plus(string file)
    {
        var w = System.Diagnostics.Stopwatch.StartNew(); _c = SaveGame.Load(file); if (ShotRig.Arg("grow") == "1") { _c.CivicSize = BuildingFactory.CivicSize; _c.NameMaker = Names.Make; _c.NextEvent = 1e9; _c.Free = true; string[] name = { "Mesa Junction", "Eastlake", "Sorrel Heights", "Seacliff", "Otay Flats", "Playa Sur", "Ridgeview" }; _cores.AddRange(_c.Centers.Where(q => New(q.P)).Select((q, i) => (q, name[Math.Min(i, 6)]))); _fast = _c.Net.Edges.Values.Where(e => e.T.Fast).ToList(); _big = Corners(); for (int i = 0; i < 40; i++) if (_c.Net.Edges.Values.Where(e => e.T.Fast && New(e.C.At(0))).OrderBy(e => e.Id * 7919 % 1009).ElementAtOrDefault(i * 5) is { } x) _exits.Add((x.C.At(0), 0)); PlusGrow(w); return; } GD.Print($"map {W.Now.tiles} wide at {W.Now.tx}, {W.Now.tz}");
        var more = new List<(int, int)>(); for (int x = 0; x < 4; x++) for (int z = 0; z < 4; z++) if (x > 1 || z > 1) more.Add((W.TX + x, W.TZ + z)); _c = SaveGame.Grow(_c, more)(); _c.CivicSize = BuildingFactory.CivicSize; _c.NameMaker = Names.Make; _c.NextEvent = 1e9; _c.Free = true;
        GD.Print($"now {W.Tiles} wide, {W.Size:0} m, {_c.Population:N0} people, {w.Elapsed.TotalSeconds:0} s"); if (ShotRig.Arg("stop") == "land") { Draw(1024).SavePng(System.IO.Path.Combine(_dir, "land.png")); return; }
        _c.NoUndo = true; PlusRoads(); _c.NoUndo = false; GD.Print($"roads: {_c.Net.Edges.Count} pieces, {_c.Net.Edges.Values.Sum(e => e.Length) / 1000:0} km, {_no} refused, ways out {_c.Net.Nodes.Values.Count(n => n.Outside && n.Legs.Length > 0)}, {w.Elapsed.TotalSeconds:0} s"); Draw(1600).SavePng(System.IO.Path.Combine(_dir, "roads.png")); if (ShotRig.Arg("stop") == "roads") return;
        PlusZones(); GD.Print($"zoned, {w.Elapsed.TotalSeconds:0} s"); if (ShotRig.Arg("stop") == "zones") { _c.Name = "Plus stage"; SaveGame.Save(_c, "Plus stage").Wait(); GD.Print($"stage saved, {w.Elapsed.TotalSeconds:0} s"); return; } PlusGrow(w);
    }

    /// <summary>A diamond with an avenue that runs on for a while on both sides, as long as the land allows.</summary>
    void Exit(Vector2 o, int k, float g, float run = 620)
    {
        Diamond(o, k, g, 190, 240, 150, RoadKind.Avenue); _exits.Add((o, k)); var up = Turn(V(0, 1), k); foreach (int s in new[] { -1, 1 }) { Vector2 a = o + up * 190 * s, b = a; for (float d = 30; d <= run; d += 15) { var q = o + up * (190 + d) * s; if (!Dry(q, 0.16f) || _c.Net.Nearest(q, 30, out _) is { } e && q.DistanceTo(a) > 45) break; b = q; } if (b.DistanceTo(a) > 60) Lay(RoadKind.Avenue, a, b); }
    }
    /// <summary>The first good place for an interchange near a spot on a straight piece of freeway: the land beside it must be level enough for ramps.</summary>
    Vector2? Level(Vector2 at, int k, float search)
    {
        var d = Turn(V(1, 0), k); var n = Turn(V(0, 1), k); float Rough(Vector2 o) { float lo = 1e9f, hi = -1e9f; for (int i = -2; i <= 2; i++) for (int j = -2; j <= 2; j++) { float h = Hgt(o + d * i * 110 + n * j * 95); if (h < W.Water + 2) return 99; lo = Math.Min(lo, h); hi = Math.Max(hi, h); } return hi - lo; }
        for (float s = 0; s <= search; s += 40) foreach (int q in new[] { -1, 1 }) if (Rough(at + d * s * q) < 17) return at + d * s * q; return null;
    }
    void PlusRoads()
    {
        var w = System.Diagnostics.Stopwatch.StartNew(); void Told(string s) => GD.Print($"  {s}: {w.Elapsed.TotalSeconds:0} s"); if (ShotRig.Arg("stop") == "main") w.Restart();
        if (ShotRig.Arg("stop") == "heights") { void Table(int x0, int x1, int dx, int z0, int z1, int dz) { GD.Print("      z " + string.Join(" ", Enumerable.Range(0, (x1 - x0) / dx + 1).Select(i => $"{x0 + i * dx,5}"))); for (int z = z0; z <= z1; z += dz) GD.Print($"  {z,6} " + string.Join(" ", Enumerable.Range(0, (x1 - x0) / dx + 1).Select(i => $"{Hgt(V(x0 + i * dx, z)),5:0}"))); } Table(8200, 16200, 500, 1400, 3000, 100); Table(3000, 5400, 200, 8200, 16200, 200); Table(5200, 16200, 500, 8600, 10800, 100); Table(9700, 11700, 200, 2000, 9000, 200); throw new Exception("only the heights were asked for"); }
        // The two freeways of the old city go on: one south along the coast, one east through the valley. A third links the south, a fourth joins the two in the east.
        var s1 = V(4930, 10700); var s2 = V(3950, 13100); Rolling(12, new[] { Curve2.Line(V(4930, Old), s1) }.Concat(PathMaker.Smooth(s1, V(0, 1), s2, V(0, 1))).Append(Curve2.Line(s2, V(3950, W.Size))).ToArray());
        var e0 = V(Old, 1500); var e1 = V(9300, 2080); var e2 = V(12600, 2080); var e3 = V(13600, 2520); Rolling(9, PathMaker.Smooth(e0, V(1, 0), e1, V(1, 0)).Append(Curve2.Line(e1, e2)).Concat(PathMaker.Smooth(e2, V(1, 0), e3, V(1, 0))).Append(Curve2.Line(e3, V(W.Size, 2520))).ToArray());
        Told("two freeways"); const float Mz = 8900, Lx = 10890; Trumpet(V(4930, 9500), 3); var m0 = V(5260, 9500); var m1 = V(7600, Mz); var m2 = V(11330, Mz); var m3 = V(12700, 10250); Rolling(9, PathMaker.Smooth(m0, V(1, 0), m1, V(1, 0)).Append(Curve2.Line(m1, m2)).Concat(PathMaker.Smooth(m2, V(1, 0), m3, V(1, 0))).Append(Curve2.Line(m3, V(W.Size, 10250))).ToArray());
        Trumpet(V(Lx, 2080), 0, 9); Trumpet(V(Lx, Mz), 2, 9); Rolling(9, 18, 0.06f, Curve2.Line(V(Lx, 2080 + 330), V(Lx, Mz - 330)));
        // One more goes south through the hills to the flats, past the second hub.
        Trumpet(V(14250, 10250), 0, 9); var h0 = V(14250, 10580); var h1 = V(13500, 12300); var h2 = V(12300, 13900); Rolling(9, 14, 0.055f, PathMaker.Smooth(h0, V(0, 1), h1, V(-0.4f, 0.92f).Normalized()).Concat(PathMaker.Smooth(h1, V(-0.4f, 0.92f).Normalized(), h2, V(0, 1))).Append(Curve2.Line(h2, V(12300, W.Size))).ToArray());
        Told("four freeways"); Exit(V(12300, 14400), 1, 9, 900); if (Level(V(12300, 15500), 1, 300) is { } last) Exit(last, 1, 9); Exit(V(9100, Mz), 0, 9, 40); foreach (var (at, k, g, r) in new[] { (V(4930, 10250), 1, 12f, 200f), (V(3950, 13700), 1, 12f, 400f), (V(3950, 15400), 1, 12f, 500f), (V(9200, 2080), 0, 9f, 300f), (V(12100, 2080), 0, 9f, 440f), (V(Lx, 3600), 1, 9f, 420f), (V(Lx, 5600), 1, 9f, 500f), (V(Lx, 7300), 1, 9f, 500f), (V(13300, 10250), 0, 9f, 260f), (V(15100, 10250), 0, 9f, 500f) })
            if (Level(at, k, r) is { } o) Exit(o, k, g); else GD.Print($"  no level place for an exit near {at.Round()}");
        Told("exits"); if (ShotRig.Arg("stop") == "main") { Draw(1600).SavePng(System.IO.Path.Combine(_dir, "roads.png")); GetTree().Quit(); throw new Exception("only the freeways were asked for"); }
        // The hearts of the new districts: a second downtown, three satellite hubs and three suburban centers, each with straight streets around it.
        void Core(string name, CenterKind kind, Vector2 at, float r)
        {
            // Where the land is most level, a little way around.
            float Bad(Vector2 q) { float b = 0; for (int i = -5; i <= 5; i++) for (int j = -5; j <= 5; j++) { var p = q + V(i, j) * r * 0.24f; if (!Dry(p, 0.1f)) b += 1; if (_c.Net.Nearest(p, 40, out _) != null) b += 2; } return b + q.DistanceTo(at) / 260; }
            if (name != "Mesa Junction") { var best = at; float low = Bad(at); for (int i = -5; i <= 5; i++) for (int j = -5; j <= 5; j++) { var q = at + V(i, j) * 130; if (Bad(q) is var b && b < low) { low = b; best = q; } } at = best; } _cores.Add((new Center(at, r, kind), name));
            int nx = Math.Max(2, (int)(r * 1.45f / 126)), nz = Math.Max(2, (int)(r * 1.45f / 112)); var g = new Grid { O = at - V(nx * 126, nz * 112), Dx = 126, Dz = 112, I0 = 0, I1 = nx * 2, J0 = 0, J1 = nz * 2, Row = j => (j - nz) % 4 == 0 ? RoadKind.Avenue : (j - nz) % 2 == 0 ? RoadKind.Road4 : RoadKind.Road, Col = i => (i - nx) % 4 == 0 ? RoadKind.Avenue : (i - nx) % 2 == 0 ? RoadKind.Road4 : RoadKind.Road };
            g.In = (i, j) => _c.Net.Nearest(g.At(i, j), 24, out _) is null || i == nx; g.Gap = (_, _, _) => false; Lay(g); GD.Print($"  {name} at {at.Round()}, {Center.Name(kind)}");
        }
        Core("Mesa Junction", CenterKind.Hub, V(9100, 8090), 400); Core("Eastlake", CenterKind.Downtown, V(13000, 11200), 440); Core("Sorrel Heights", CenterKind.Suburban, V(11900, 3500), 250); Core("Seacliff", CenterKind.Hub, V(3500, 9900), 330); Core("Otay Flats", CenterKind.Hub, V(11200, 14200), 330); Core("Playa Sur", CenterKind.Suburban, V(2900, 14100), 240); Core("Ridgeview", CenterKind.Suburban, V(9200, 4300), 240);
        Told("centers");
        // Suburbs around them and along the freeways. What lies far from both stays open country.
        bool Town(Vector2 p) => New(p) && (_cores.Any(q => q.c.P.DistanceTo(p) < 2500) || _exits.Any(q => q.p.DistanceTo(p) < 1900) || p.X < Old + 900 && p.Y < Old || p.Y < Old + 1100 && p.X < Old); _hearts.Clear(); Quarters(Town); Told("neighborhoods");
    }

    // ------------------------------------------------------------ neighborhoods, each with a pattern of its own
    enum Plan { Old, Grid, Rings, Closes, Fan, Works }
    /// <summary>Main roads every 800 metres or so make the frame. What lies between two of them is one neighborhood: small old blocks, a straight grid turned its own way, rings around a park, quiet closes off a curving street, or a fan of arcs.</summary>
    void Quarters(Func<Vector2, bool> town)
    {
        const int Step = 4; const float D = 205; int n = (int)(W.Size / D / Step) * Step; var mesh = new Grid { O = V(130, 140), Dx = D, Dz = D, I1 = n, J1 = n, Bend = p => p + V(120 * MathF.Sin(p.Y / 2300 + 0.4f), 130 * MathF.Sin(p.X / 2600 + 1.1f)), Row = j => j % Step != 0 ? null : j / Step % 3 == 1 ? RoadKind.Avenue : RoadKind.Road4, Col = i => i % Step != 0 ? null : i / Step % 3 == 2 ? RoadKind.Avenue : RoadKind.Road4 };
        Streets(mesh, 85, 420, town); GD.Print($"  main roads laid, {_c.Net.Edges.Count} pieces"); var mid = new List<(Vector2 p, int a, int b)>(); for (int a = 0; a * Step < n; a++) for (int b = 0; b * Step < n; b++) { var p = mesh.At(a * Step + 2, b * Step + 2); if (town(p) || town(p + V(300, 0)) || town(p + V(0, 300)) || town(p - V(300, 0)) || town(p - V(0, 300))) mid.Add((p, a, b)); }
        float Hub(Vector2 p) => _cores.Min(q => q.c.P.DistanceTo(p) - q.c.R); var count = new int[6]; int last = -1; foreach (var (p, a, b) in mid.OrderBy(q => Hub(q.p)))
        {
            // Level enough for a pattern that needs room, or only for a plain one?
            int dry = 0; for (int i = -3; i <= 3; i++) for (int j = -3; j <= 3; j++) if (Dry(p + V(i, j) * 105, 0.15f)) dry++; if (dry < 6) continue; int k = (int)(Luck(a * 13 + 5, b * 7 + 3) * 100); var plan = p.X > Old && p.Y is > 1600 and < 2850 ? Plan.Works : Hub(p) < 520 ? Plan.Old : dry < 26 ? (k < 45 ? Plan.Closes : Plan.Grid) : k < 26 ? Plan.Grid : k < 48 ? Plan.Rings : k < 74 ? Plan.Closes : k < 90 ? Plan.Fan : Plan.Old; if ((int)plan == last && plan is Plan.Rings or Plan.Fan) plan = Plan.Closes; last = (int)plan; count[(int)plan]++;
            float turn = new[] { 0f, 18, -24, 45, 30, -38, 90, 62 }[(int)(Luck(a + 31, b * 3) * 7.99f)] * MathF.PI / 180; if (plan is Plan.Old or Plan.Works) turn = 0; Vector2 T(Vector2 q) => p + q.Rotated(turn); var near = mid.Where(q => q.p != p && q.p.DistanceTo(p) < 1500).Select(q => q.p).ToList(); bool Mine(Vector2 q) { float d = q.DistanceTo(p); if (d > 760 || !town(q)) return false; foreach (var o in near) if (o.DistanceTo(q) < d) return false; return true; }
            Grid Flat(float dx, float dz) { int i = (int)(620 / dx), j = (int)(620 / dz); return new Grid { O = V(-i * dx, -j * dz), Dx = dx, Dz = dz, I1 = i * 2, J1 = j * 2, Bend = T }; } Grid g; float closes = 0; bool round = false;
            switch (plan)
            {
                case Plan.Old: g = Flat(98, 92); g.Row = j => j % 3 == 0 ? RoadKind.Road : RoadKind.Street; g.Col = i => i % 3 == 0 ? RoadKind.Road : RoadKind.Street; break;
                case Plan.Works: g = Flat(120, 170); g.Row = _ => RoadKind.Road; g.Col = i => i % 2 == 0 ? RoadKind.Road : null; break;
                case Plan.Grid: g = Flat(82, 86); g.Row = j => j % 4 == 0 ? RoadKind.Road : RoadKind.Street; g.Col = i => i % 2 == 0 ? RoadKind.Street : null; break;
                case Plan.Rings: round = true; g = new Grid { I1 = 24, J1 = 6, Bend = q => T(Curve2.Unit(q.X * MathF.Tau / 24) * (88 + q.Y * 86)), Dx = 1, Dz = 1, Row = j => j == 0 || j == 3 ? RoadKind.Road : RoadKind.Street, Col = i => i == 24 ? null : i % 4 == 0 ? RoadKind.Road : i % 4 == 2 ? RoadKind.Street : null }; g.In = (i, j) => i % 4 == 0 || j >= 2 || i % 4 != 2; break;
                case Plan.Fan: g = new Grid { I0 = 0, I1 = 14, J1 = 13, Dx = 1, Dz = 1, Bend = q => T(V(0, -900) + Curve2.Unit(MathF.PI / 2 + (q.X - 7) * 0.092f) * (330 + q.Y * 86)), Row = j => j % 4 == 1 ? RoadKind.Road : RoadKind.Street, Col = i => i % 7 == 0 ? RoadKind.Road : i % 2 == 0 ? RoadKind.Street : null }; break;
                default: closes = 88; g = Flat(86, 222); g.Bend = q => T(q + V(0, 95 * (q.X / 520) * (q.X / 520))); g.Row = _ => RoadKind.Road; g.Col = i => i % 7 == 3 ? RoadKind.Street : null; break;
            }
            Streets(g, 52, 170, Mine, closes, round); _hearts.Add((p, a, b));
        }
        GD.Print("  neighborhoods: " + string.Join(", ", Enum.GetValues<Plan>().Select(k => $"{count[(int)k]} {k}"))); Join();
    }
    void Streets(Grid g, float apart, float tie, Func<Vector2, bool> here, float closes = 0, bool round = false)
    {
        var free = new bool[g.I1 + 1, g.J1 + 1]; for (int i = 0; i <= g.I1; i++) for (int j = 0; j <= g.J1; j++) { var p = g.At(i, j); free[i, j] = p.X > 70 && p.Y > 60 && p.X < W.Size - 67 && p.Y < W.Size - 67 && here(p) && _c.Net.Nearest(p, apart, out _) == null && Dry(p, 0.17f); }
        bool In(int i, int j) => i >= 0 && j >= 0 && i <= g.I1 && j <= g.J1 && free[i, j]; bool Clear(List<Curve2> l, float r = 26) { if (l == null) return false; foreach (var c in l) for (float s = 0; s <= c.Length; s += 10) if (_c.Net.Nearest(c.At(s), r, out _) != null) return false; return true; }
        var plan = new List<(RoadKind k, List<Curve2> l)>(); var ties = new List<(RoadKind k, Vector2 a, Vector2 d)>();
        for (int pass = 0; pass < 2; pass++) for (int m = 0; m <= (pass == 0 ? g.J1 : g.I1); m++)
        {
            bool row = pass == 0; if ((row ? g.Row(m) : g.Col(m)) is not { } k) continue; bool big = Rank(k) >= 3; int n = row ? g.I1 : g.J1, last = -9; bool Free(int t) => row ? In(t, m) : In(m, t); Vector2 P(int t) => row ? g.At(t, m) : g.At(m, t); Vector2 Way(int t) => row ? (g.At(t + 0.02f, m) - g.At(t - 0.02f, m)).Normalized() : g.Dv(m, t);
            for (int t = 0; t <= n; t++)
            {
                if (!Free(t)) continue; bool joined = false; if (last >= 0 && (big ? P(last).DistanceTo(P(t)) < 900 : t == last + 1)) { var l = PathMaker.Smooth(P(last), Way(last), P(t), Way(t)); if (l != null && Clear(l) && (big || Gentle(l))) { plan.Add((k, l)); joined = true; } }
                if (!joined && last != t - 1 && !(round && row)) { if (last >= 0) ties.Add((k, P(last), Way(last))); ties.Add((k, P(t), -Way(t))); } last = t;
            }
            if (last >= 0 && !(round && row)) ties.Add((k, P(last), Way(last)));
        }
        if (closes > 0) for (int j = 0; j <= g.J1; j++) for (int i = 0; i <= g.I1; i++) if (g.Col(i) == null && In(i, j)) foreach (int s in new[] { -1, 1 }) { var a = g.At(i, j); var b = a + g.Dv(i, j) * s * closes; if (!here(b) || !Dry(b, 0.17f)) continue; var l = new List<Curve2> { Curve2.Line(a, b) }; if (Gentle(l) && Clear(l, 40)) plan.Add((RoadKind.Street, l)); }
        foreach (var (k, a, d) in ties) for (float s = 30; s < tie; s += 3)
        {
            var q = a + d * s; if (_c.Net.Nearest(q, 5, out float at) is not { } e) { if (!Dry(q, 0.2f, 14)) break; continue; } if (e.T.Fast || e.T.Kind == RoadKind.Ramp || e.BridgeAt(at)) break; var p = e.C.At(at); if (MathF.Abs(e.C.Dir(at).Dot(d)) > 0.72f) break; var corner = at < 30 ? e.A : at > e.Length - 30 ? e.B : null; if (corner != null) { if (corner.Edges.Count > 3 || corner.Edges.Any(x => x.T.Fast || x.T.Kind == RoadKind.Ramp)) break; p = corner.P; } plan.Add((k, new() { Curve2.Line(a, p) })); break;
        }
        int was = _no; foreach (var (k, l) in plan.OrderByDescending(x => RoadType.Of(x.k).Rank)) Lay(k, l, quiet: true); _no = was;
    }
    /// <summary>Whole neighborhoods that hang on nothing get up to three streets to the rest, over a canyon if need be. What is still loose goes again.</summary>
    void Join()
    {
        for (int turn = 0; turn < 4; turn++)
        {
            var seen = new Dictionary<RoadNode, int>(); int c = 0; foreach (var n in _c.Net.Nodes.Values) { if (seen.ContainsKey(n)) continue; c++; var st = new Stack<RoadNode>(); st.Push(n); seen[n] = c; while (st.Count > 0) { var x = st.Pop(); foreach (var e in x.Edges) { var o = e.A == x ? e.B : e.A; if (seen.TryAdd(o, c)) st.Push(o); } } } int main = seen.Values.GroupBy(x => x).OrderByDescending(x => x.Count()).First().Key;
            if (turn >= 2) { var loose = _c.Net.Edges.Values.Where(e => seen[e.A] != main).ToList(); if (loose.Count == 0) break; GD.Print($"  {loose.Count} loose pieces taken away"); _c.Bulldoze(loose); continue; } int tied = 0, not = 0; var all = _c.Net.Nodes.Values.Where(b => seen[b] == main && b.Edges.Count is > 0 and < 4 && !b.Edges.Any(e => e.T.Fast || e.T.Kind == RoadKind.Ramp)).ToList();
            foreach (var part in seen.Where(x => x.Value != main).GroupBy(x => x.Value).Where(x => x.Count() > 12)) { var far = new List<(float d, RoadNode a, RoadNode b)>(); foreach (var (a, _) in part) if (a.Edges.Count < 4) foreach (var b in all) if (b.P.DistanceTo(a.P) is < 950 and > 40 and var d) far.Add((d, a, b)); int made = 0; var done = new List<Vector2>(); foreach (var (_, a, b) in far.OrderBy(x => x.d).Take(300)) { if (made >= 3) break; if (done.Any(q => q.DistanceTo(a.P) < 350) || !_c.Net.Nodes.ContainsKey(a.Id) || !_c.Net.Nodes.ContainsKey(b.Id)) continue; if (Lay(RoadKind.Road4, new List<Curve2> { Curve2.Line(a.P, b.P) }, quiet: true)) { made++; done.Add(a.P); } } if (made > 0) tied++; else not += part.Count(); } GD.Print($"  {tied} cut off parts tied to the rest, {not} corners not");
        }
    }
    void PlusZones()
    {
        _fast = _c.Net.Edges.Values.Where(e => e.T.Fast).ToList(); var was = _c.Centers.ToList(); foreach (var q in _cores) _c.Centers.Add(q.c); _c.SetCenters(was);
        // Services and works stand before anybody else wants the land.
        foreach (var (c, name) in _cores) { bool hub = c.Kind != CenterKind.Suburban; Vector2 P(float x, float y) => c.P + V(x, y) * c.R; Put(Look.Plaza, P(0.2f, 0.2f)); Put(Look.LinearPark, P(-0.35f, 0.3f)); Put(Look.CitySchool, P(1.15f, 0.3f)); Put(Look.CityHighSchool, P(-1.15f, -0.4f)); Put(Look.HealthCenter, P(0.5f, -1.1f)); Put(Look.FireStation, P(-0.6f, 1.1f)); Put(Look.PoliceStation, P(0.9f, 0.9f)); Put(Look.ParkingGarage, P(0.55f, 0.4f)); Put(Look.ParkingGarage, P(-0.5f, -0.45f)); Put(Look.Library, P(-0.9f, 0.5f)); if (hub) { Put(Look.Hospital, P(1.3f, -1)); Put(Look.CityCollege, P(-1.35f, 1.1f), 20); Put(Look.LargePark, P(1.4f, 0.9f), 18); Put(Look.ParkingGarage, P(0.1f, -0.6f)); Put(Look.BusDepot, P(1.7f, 1.6f), 40); } }
        foreach (var (p, i, j) in _hearts) { Put(Look.ElementarySchool, p, 26); Put((i + j) % 2 == 0 ? Look.LargePark : Look.SmallPark, p + V(210, 60), 24); Put(Look.Playground, p + V(-190, 170), 20); if ((i + j) % 2 == 0) { Put(Look.FireStation, p + V(-120, -90)); Put(Look.Clinic, p + V(150, 220)); } else if (i % 2 == 0) Put(Look.PoliceStation, p + V(-120, -90)); else Put(Look.HighSchool, p + V(-160, -120), 16); if ((i * 3 + j) % 7 == 0) Put(Look.NatureReserve, p + V(300, 300)); }
        PlusSupply(1.35f); _big = Corners();
        foreach (var g in _c.Zones.Strips.Values.SelectMany(q => q).SelectMany(s => s.Cells).Where(c => c != null && c.B == null && c.Zone == Zone.None && New(c.C)).GroupBy(PlusOf).ToList()) { GD.Print($"  {g.Key}: {g.Count()} plots"); if (!City.HighRise(g.Key)) _c.PaintZone(g.ToList(), g.Key); }
    }
    List<Vector2> _big; List<Vector2> Corners() => _c.Net.Nodes.Values.Where(n => New(n.P) && n.Edges.Count(e => e.T.Rank >= 3 && !e.T.Fast) >= 2 && n.Edges.Count >= 3).Select(n => n.P).ToList();
    bool Close(Vector2 p, float r) => _fast.Any(x => { if (!x.C.Bounds(r).HasPoint(p)) return false; x.C.Closest(p, out float far); return far < r; });
    /// <summary>What a plot in the new land is for: by the center it belongs to, its street and its corner.</summary>
    Zone PlusOf(ZoneCell c)
        {
            var p = c.C; var e = c.St.E; int rank = e.T.Rank; var (near, _) = _cores.OrderBy(q => q.c.P.DistanceTo(p) / q.c.R).First(); float d = p.DistanceTo(near.P) / near.R, luck = Luck((int)MathF.Floor((p.X - near.P.X) / 126), (int)MathF.Floor((p.Y - near.P.Y) / 112)), own = Luck(e.Id, c.St.Side); bool hub = near.Kind != CenterKind.Suburban;
            if (p.X > Old && p.Y is > 1650 and < 2850) return rank >= 3 ? Zone.ComLow : own < 0.3f ? Zone.IndHigh : Zone.IndMed;
            if (d < 0.97f) { int mix = (Math.Abs((int)MathF.Floor((p.X - near.P.X) / 126) * 5 + (int)MathF.Floor((p.Y - near.P.Y) / 112) * 3) + 1) % 8; return mix < (hub ? 2 : 1) ? Zone.ComTower : mix < 4 ? Zone.ComHigh : Zone.ResTower; } /* half homes, half offices, block by block */
            if (d < 1.6f) return rank >= 4 ? Zone.ComMed : luck < 0.2f ? Zone.OffMed : Zone.ResHigh; if (d < 2.5f) return rank >= 3 ? own < 0.5f ? Zone.ComMed : Zone.OffLow : Zone.ResMed;
            if (Close(p, 210)) { float b = Luck((int)MathF.Floor(p.Y / 330) * 31 + (int)MathF.Floor(p.X / 330), 9); return rank >= 3 ? Zone.ComLow : b < 0.3f ? Zone.OffLow : b < 0.52f ? Zone.IndMed : b < 0.68f ? Zone.ComLow : Zone.ResMed; }
            float cross = _big.Count == 0 ? 999 : _big.Min(s => s.DistanceTo(p)); if (rank >= 3) return cross < 170 ? Zone.ComLow : own < 0.18f ? Zone.OffLow : own < 0.4f ? Zone.ComLow : own < 0.65f ? Zone.ResMed : Zone.ResLow; return rank == 2 && own < 0.13f ? Zone.ComLow : Zone.ResLow;
        }
    /// <summary>Power, water and trash for a city that grows: the works stand in the valley and beside the freeways, never in front of homes.</summary>
    void PlusSupply(float ahead)
    {
        bool More(Look l) { for (int k = 0; k < 90; k++) { var at = k < 60 ? V(8300 + _r.NextSingle() * 7900, 1700 + _r.NextSingle() * 1100) : _exits[_r.Next(_exits.Count)].p + Curve2.Unit(_r.NextSingle() * 6.28f) * (260 + _r.NextSingle() * 500); if (at.X < Old && at.Y < Old || _cores.Any(q => q.c.P.DistanceTo(at) < q.c.R * 2)) continue; var pl = _c.PlanCivic(CivicDef.Of(l), at); if (pl.Error == null && pl.Lost == 0 && _c.PlaceCivic(pl) != null) { _plants++; return true; } } if (_full.Add(l)) GD.Print("  no room left for " + l); return false; }
        for (float g = _c.PowerMade; g < _c.PowerUsed * ahead + 80; g += 85) if (!More(Look.GasPlant)) break; for (float g = _c.WaterMade; g < _c.WaterUsed * ahead + 60; g += 60) if (!More(Look.WaterPump)) break; for (float g = _c.GarbageCap; g < _c.GarbageMade * ahead + 40; g += 90) if (!More(Look.Incinerator)) break;
    }
    /// <summary>Express buses from every center to downtown over the freeway, and local ones that bring the suburbs to their center.</summary>
    void PlusLines()
    {
        LineStop Near(Vector2 at, float reach = 220) { for (float r = 0; r < reach; r += 16) for (int a = 0; a < 8; a++) if (_c.StopAt(TransitKind.Bus, at + Curve2.Unit(a * MathF.PI / 4 + r) * r, out _) is { } s) return s; return null; }
        void Line(string name, IEnumerable<Vector2> at) { var l = _c.NewLine(TransitKind.Bus); l.Name = name; foreach (var p in at) if (Near(p) is { } s && !l.Stops.Contains(s)) l.Stops.Add(s); if (l.Stops.Count < 2) { GD.Print("  no line " + name); _c.DropLine(l); } }
        int no = 40; foreach (var (c, name) in _cores) Line($"X{no++} {name} Express", new[] { c.P + V(0.6f, 0) * c.R, c.P - V(0.6f, 0) * c.R, Heart + V(60, 260), Heart + V(-120, -160) });
        Line("X50 Hub to Hub", new[] { _cores[0].c.P, _exits.OrderBy(q => q.p.DistanceTo(V(13300, 10250))).First().p + V(0, 230), _cores[1].c.P });
        foreach (var (c, name) in _cores) for (int a = 0; a < (c.Kind != CenterKind.Suburban ? 6 : 4); a++) { var d = Curve2.Unit((a + 0.5f) * MathF.Tau / (c.Kind != CenterKind.Suburban ? 6 : 4)); var l = new List<Vector2> { c.P - d * c.R * 0.35f, c.P + d * c.R * 0.45f }; for (float r = c.R + 160; r < 1900; r += 400) { var q = c.P + d * r; if (_c.Net.Nearest(q, 200, out _, e => e.T.Rank is >= 1 and < 9 && !e.T.Fast && !e.T.IsPath) is { } on) l.Add(on.C.At(on.Length / 2)); } if (l.Count > 2) Line($"{no++} {name} {(a + 1)}", l); }
        _c.LineChanged();
    }
    int _days;
    void PlusGrow(System.Diagnostics.Stopwatch w)
    {
        void Day() { _c.StepDay(); if (++_days % 3 == 0) _c.TrafficDone(); while (_c.Current is { } l) _c.Answer(l, 0); } int from = int.Parse(ShotRig.Arg("from", "0")), until = int.Parse(ShotRig.Arg("until", "99999")); _c.ServicesDirty = true; int days = int.Parse(ShotRig.Arg("days", "480")), calm = int.Parse(ShotRig.Arg("calm", "120")); _c.Boost = true; _c.Push = 2.2f; void Say(int d) { GD.Print($"  day {d}: {_c.Population:N0} people, {_c.Jobs:N0} jobs, {_c.Buildings.Count:N0} buildings, out of work {_c.Unemployment:P0}, a traffic run {_c.Traffic.Millis:0} ms, {w.Elapsed.TotalSeconds:0} s"); }
        if (from > days) { int n = 0; foreach (var b in _c.Buildings.Values.Where(b => City.HighRise(b.Zone)).ToArray()) { var (c, _) = _cores.OrderBy(q => q.c.P.DistanceTo(b.Center) / q.c.R).First(); if (c.Kind == CenterKind.Downtown || c.P.DistanceTo(b.Center) > c.R || _c.FloorsAt(b.Center) is not { } f || BuildingFactory.Floors(b.Look, b.Spec.Stage) <= f * 1.12f + 1) continue; _c.TearDown(b); n++; } GD.Print($"  {n} too tall for a small center, taken down"); }
        for (int d = from; d < Math.Min(until, days + calm); d++)
        {
            if (from > days && d == from + 30) { _c.FinishAll(); _c.Boost = false; _c.Push = 1.4f; foreach (var b in _c.Buildings.Values.Where(b => b.State == BuildState.Abandoned).ToArray()) _c.TearDown(b); }
            if (d == 20) PlusLines(); if (d == 40) foreach (var g in _c.Zones.Strips.Values.SelectMany(q => q).SelectMany(s => s.Cells).Where(q => q != null && q.B == null && q.Zone == Zone.None && New(q.C)).GroupBy(PlusOf).Where(q => City.HighRise(q.Key)).ToList()) _c.PaintZone(g.ToList(), g.Key); if (d == days) { _c.Boost = false; _c.Push = 1.4f; foreach (var b in _c.Buildings.Values.Where(b => b.State == BuildState.Abandoned).ToArray()) _c.TearDown(b); }
            Day(); if (d % 15 == 0) { PlusSupply(1.25f); if (d % 60 == 0 && d < days) _c.FinishAll(); }
            if (d >= 90 && d % 45 == 0 && d < days + calm - 20) { int a = Care(); foreach (var n in _c.Net.Nodes.Values.Where(n => n.Legs.Length > 2 && n.Factor > 0.9f).ToArray()) { _c.SetPockets(n, true); if (n.Control != NodeControl.Signals && n.Legs.Any(l => l.E.T.Rank >= 2)) _c.SetControl(n, 1 + (int)NodeControl.Signals); } int b = Widen(); _c.FinishAll(); GD.Print($"  day {d}: {a} services added, {b} roads widened"); } if (d % 60 == 59) Say(d + 1);
        }
        if (until < days + calm) { _c.TrafficDone(); Say(until); _c.Name = "Plus grow"; SaveGame.Save(_c, "Plus grow").Wait(); GD.Print($"stage {until} saved, {w.Elapsed.TotalSeconds:0} s"); return; }
        Tidy(); Report(); foreach (var (c, name) in _cores) { var l = _c.Buildings.Values.Where(b => City.HighRise(b.Zone) && b.Center.DistanceTo(c.P) < c.R).ToList(); GD.Print($"  {name} ({Center.Name(c.Kind)}): {l.Count} tall buildings, highest {l.Select(b => BuildingFactory.HeightFor(b.Look, b.Spec.Stage)).DefaultIfEmpty().Max():0} m"); }
        GD.Print($"  main downtown highest {_c.Buildings.Values.Where(b => b.Center.DistanceTo(Heart) < Core).Select(b => BuildingFactory.HeightFor(b.Look, b.Spec.Stage)).Max():0} m; {_c.Traffic.Passing:0} pass through a day"); Draw(1600).SavePng(System.IO.Path.Combine(_dir, "city.png")); string save = ShotRig.Arg("save", "Harbor Mesa Plus"); _c.Name = save; _c.Free = false; _c.Boost = false; _c.Push = 1; _c.Money = 400e6; SaveGame.Save(_c, save).Wait(); GD.Print($"saved {save} after {w.Elapsed.TotalSeconds:0} s");
    }
}