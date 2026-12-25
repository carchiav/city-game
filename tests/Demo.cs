using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// Designs the demo city: natural land by a bay, a freeway with interchanges, a downtown, curving suburbs, a beach town, industry in the valley, and transit. Headless.
/// --out folder; --part maps --kind 4 --seeds 1,2,3 draws the land of several maps instead; --stop roads ends after the streets; --days 900 how long it grows; --save name.
/// </summary>
public partial class Demo : Node
{
    City _c; string _dir; int _no; readonly Random _r = new(11); static Vector2 V(float x, float z) => new(x, z);
    public override void _Ready() { try { Go(); } catch (Exception e) { GD.Print("BAD  stopped: " + e); } GetTree().Quit(); }
    void Go()
    {
        BuildingFactory.Init(); _dir = ShotRig.Arg("out"); System.IO.Directory.CreateDirectory(_dir);
        if (ShotRig.Arg("part") == "maps") { foreach (string s in ShotRig.Arg("seeds").Split(',')) { var k = (MapKind)int.Parse(ShotRig.Arg("kind")); _c = Game.Fresh("x", k, int.Parse(s), Difficulty.Relaxed, true); Draw(512).SavePng(System.IO.Path.Combine(_dir, $"{(int)k} {s}.png")); GD.Print($"{k} {s}"); } return; }
        if (ShotRig.Arg("plus") is { } small) { Plus(small); return; }
        if (ShotRig.Arg("touch") is { } old) { _c = SaveGame.Load(old); _c.CivicSize = BuildingFactory.CivicSize; _c.NameMaker = Names.Make; _c.NextEvent = 1e9; Touch(); return; }
        _c = Game.Fresh("Harbor Mesa", MapKind.SanDiegoCoast, 3, Difficulty.Relaxed, true); _c.CivicSize = BuildingFactory.CivicSize; _c.NameMaker = Names.Make; Level(); _c.Prepare(); _c.ChapterNo = City.Chapters.Length; _c.NextEvent = 1e9;
        Roads(); GD.Print($"roads: {_c.Net.Edges.Count} pieces, {_c.Net.Edges.Values.Sum(e => e.Length) / 1000:0} km, {_c.Net.Edges.Values.Where(e => e.T.Kind == RoadKind.Ramp).Count()} ramp pieces, {_no} refused, {_c.Net.Edges.Values.GroupBy(e => e.Comp).Count()} separate nets, ways out {_c.Connections}"); Draw(1024).SavePng(System.IO.Path.Combine(_dir, "roads.png")); if (ShotRig.Arg("stop") == "roads") return; Tracks(); Services(); Zones(); Grow();
    }

    // ------------------------------------------------------------ laying things
    bool Lay(RoadKind k, List<Curve2> l, float ea = 0, float eb = 0, Vector2? from = null, Vector2? to = null, bool quiet = false)
    {
        if (l == null) { _no++; GD.Print($"  {k}: no way"); return false; } bool r = _c.Planner.RoundCorners; _c.Planner.RoundCorners = false; var p = _c.Planner.Plan(l, RoadType.Of(k), ea, eb, from, to); _c.Planner.RoundCorners = r;
        if (p.Ok && _c.BuildRoad(p) is { Count: > 0 }) return true; _no++; if (!quiet) GD.Print($"  {k} {l[0].A.Round()} to {l[^1].B.Round()}: {p.Error}"); return false;
    }
    bool Lay(RoadKind k, Vector2 a, Vector2 b, float ea = 0, float eb = 0) => Lay(k, new() { Curve2.Line(a, b) }, ea, eb);
    static Curve2 Beside(Curve2 c, float g) => c.IsArc ? Curve2.Arc(c.C, c.R - g * MathF.Sign(c.Sweep), c.A0, c.Sweep) : Curve2.Line(c.Offset(0, g), c.Offset(c.Length, g));
    /// <summary>A freeway: one road each way, this far from the middle.</summary>
    void Freeway(float g, params Curve2[] mid) { Lay(RoadKind.Highway, mid.Select(c => Beside(c, g)).ToList()); Lay(RoadKind.Highway, mid.Reverse().Select(c => Beside(c, -g).Reversed()).ToList()); }
    void Ramp(List<Curve2> l, Vector2? from, Vector2? to, float merge)
    {
        if (!Lay(RoadKind.Ramp, l, 0, 0, from, to)) return; foreach (var q in new[] { from, to }) if (q is { } at) { if (_c.Net.NearestNode(at, 3, x => x.Legs.Length > 2) is not { } n) { GD.Print($"  no junction for a ramp at {at.Round()}"); continue; } foreach (var e in City.RampsAt(n).ToArray()) if (MergeLane.Length(n, e) < 1 && _c.SetMergeLane(n, e, merge) is { } why) GD.Print($"  no merge lane at {at.Round()}: {why}"); }
    }
    static Vector2 Turn(Vector2 v, int k) { for (; k > 0; k--) v = new(-v.Y, v.X); return v; }
    static PathMaker.Main Tied(Vector2 p, Vector2 d) => MergeLane.Tie(p, d, 0, RoadType.Of(RoadKind.Highway), 1, true);
    /// <summary>A street over a freeway with four ramps. The freeway runs along (1,0) turned k quarters. hub: how far from the freeway the ramps meet the street.</summary>
    void Diamond(Vector2 o, int k, float g, float hub, float reach, float merge, RoadKind street)
    {
        Vector2 P(float x, float y) => o + Turn(V(x, y), k); Over(o, k, hub, street);
        for (int s = 0; s < 2; s++) { Vector2 Q(float x, float y) => o + Turn(V(x, y), k + 2 * s); var d = Turn(V(1, 0), k + 2 * s); var h = Q(0, hub); var a = Q(-reach, g); var b = Q(reach, g); Ramp(PathMaker.Slip(a, d, Tied(a, d), h, null, null), a, null, merge); Ramp(PathMaker.Slip(h, null, null, b, d, Tied(b, d)), null, b, merge); }
    }
    void Over(Vector2 o, int k, float hub, RoadKind street) { Vector2 P(float x, float y) => o + Turn(V(x, y), k); const float up = 7.6f, w = 48; Lay(street, P(0, -hub), P(0, -w), 0, up); Lay(street, P(0, -w), P(0, w), up, up); Lay(street, P(0, w), P(0, hub), up, 0); }
    /// <summary>The compact trumpet from the shelf: the freeway along (1,0) goes on, the one from (0,1) ends. Turned k quarters.</summary>
    void Trumpet(Vector2 o, int k, float g = 12)
    {
        const float s = 9, R = 46, Rb = 80, South = 330; Vector2 P(float x, float y) => o + Turn(V(x, y), k); Vector2 D(float x, float y) => Turn(V(x, y), k); float b = MergeLane.Tie(Vector2.Zero, V(1, 0), 0, RoadType.Of(RoadKind.Highway), 1, true).At.Y, t = g + b, y0 = t + R, Rq = R + 2 * s, al = 70 * MathF.PI / 180;
        Lay(RoadKind.Highway, P(s, South), P(s, 40), 0, 7.8f); Lay(RoadKind.Highway, P(s, 40), P(s, -y0), 7.8f, 7.8f); Lay(RoadKind.Highway, P(-s, -y0), P(-s, 40), 7.8f, 7.8f); Lay(RoadKind.Highway, P(-s, 40), P(-s, South), 7.8f, 0);
        Ramp(new() { Curve2.ArcFrom(P(s, -y0), D(0, -1), R, MathF.PI * 1.5f) }, null, P(s + R, -g), 200);
        float L = (R + Rq * MathF.Cos(al) - Rb * (1 - MathF.Cos(al))) / MathF.Sin(al), sx = s + R + (Rq + Rb) * MathF.Sin(al) + L * MathF.Cos(al); var a = Curve2.ArcFrom(P(sx, -t), D(-1, 0), Rb, al); var m = Curve2.Line(a.B, a.B + a.Dir(a.Length) * L); Ramp(new() { a, m, Curve2.ArcFrom(m.B, m.Dir(0), Rq, -(MathF.PI / 2 + al)) }, P(sx, -g), null, 200);
        const float R1 = 100; Ramp(new() { Curve2.ArcFrom(P(-s - b - R1, t), D(1, 0), R1, MathF.PI / 2) }, P(-s - b - R1, g), P(-s, t + R1), 100); Ramp(new() { Curve2.ArcFrom(P(s + b, t + R1), D(0, -1), R1, MathF.PI / 2) }, P(s, t + R1), P(s + b + R1, g), 150);
    }

    // ------------------------------------------------------------ the land
    float Hgt(Vector2 p) => _c.Hf.Sample(Math.Clamp(p.X, 1, W.Size - 1), Math.Clamp(p.Y, 1, W.Size - 1));
    bool Dry(Vector2 p, float steep = 0.11f, float ring = 26) { float h = Hgt(p); if (h < W.Water + 2.2f) return false; for (int i = 0; i < 8; i++) { float q = Hgt(p + Curve2.Unit(i * MathF.PI / 4) * ring); if (MathF.Abs(q - h) > steep * ring || q < W.Water + 1.4f) return false; } return true; }
    bool Gentle(List<Curve2> l) { foreach (var c in l) for (float s = 0; s <= c.Length; s += 12) if (!Dry(c.At(s), 0.13f, 18)) return false; return true; }

    /// <summary>Streets along the lines of a bent grid. Lines run at x0 + i dx and z0 + j dz before bending. row and col say what lies on each line (null: nothing); arterials cross canyons, streets end at them.</summary>
    sealed class Grid
    {
        public Vector2 O; public float Dx, Dz; public int I0, I1, J0, J1; public Func<Vector2, Vector2> Bend = p => p; public Func<int, RoadKind?> Row, Col; public Func<int, int, bool> In = (_, _) => true; public Func<int, int, bool, bool> Gap = (_, _, _) => false, Cut = (_, _, _) => false; /* i, j, along a row */
        public Vector2 At(float i, float j) => Bend(O + new Vector2(i * Dx, j * Dz)); public Vector2 Du(float i, float j) => (At(i + 0.02f, j) - At(i - 0.02f, j)).Normalized() * MathF.Sign(Dx * 1); public Vector2 Dv(float i, float j) => (At(i, j + 0.02f) - At(i, j - 0.02f)).Normalized();
    }
    static int Rank(RoadKind? k) => k == null ? -1 : RoadType.Of(k.Value).Rank;
    void Lay(Grid g)
    {
        // Big roads first: from one junction on firm ground to the next, over whatever lies between.
        bool Firm(int i, int j) => i >= g.I0 && i <= g.I1 && j >= g.J0 && j <= g.J1 && g.In(i, j) && Dry(g.At(i, j), 0.16f);
        for (int pass = 0; pass < 2; pass++) for (int m = pass == 0 ? g.J0 : g.I0; m <= (pass == 0 ? g.J1 : g.I1); m++)
        {
            if (Rank(pass == 0 ? g.Row(m) : g.Col(m)) < 3) continue; var kind = (pass == 0 ? g.Row(m) : g.Col(m)).Value; int last = int.MinValue; for (int t = pass == 0 ? g.I0 : g.J0; t <= (pass == 0 ? g.I1 : g.J1); t++)
            {
                if (!(pass == 0 ? Firm(t, m) : Firm(m, t))) continue; if (last != int.MinValue) { Vector2 a = pass == 0 ? g.At(last, m) : g.At(m, last), b = pass == 0 ? g.At(t, m) : g.At(m, t), da = pass == 0 ? (g.At(last + 0.02f, m) - g.At(last - 0.02f, m)).Normalized() : g.Dv(m, last), db = pass == 0 ? (g.At(t + 0.02f, m) - g.At(t - 0.02f, m)).Normalized() : g.Dv(m, t); if (a.DistanceTo(b) < 620) Lay(kind, PathMaker.Smooth(a, da, b, db)); } last = t;
            }
        }
        var todo = new List<(int i, int j, bool row, RoadKind k)>(); for (int i = g.I0; i <= g.I1; i++) for (int j = g.J0; j <= g.J1; j++) { if (i < g.I1 && g.Row(j) is { } r && g.In(i, j) && g.In(i + 1, j)) todo.Add((i, j, true, r)); if (j < g.J1 && g.Col(i) is { } q && g.In(i, j) && g.In(i, j + 1)) todo.Add((i, j, false, q)); }
        foreach (var (i, j, row, k) in todo.OrderByDescending(t => RoadType.Of(t.k).Rank))
        {
            if (Rank(k) >= 3 || g.Cut(i, j, row) || Rank(k) <= 1 && g.Gap(i, j, row)) continue; var a = g.At(i, j); var b = row ? g.At(i + 1, j) : g.At(i, j + 1); var da = row ? (g.At(i + 0.02f, j) - g.At(i - 0.02f, j)).Normalized() : g.Dv(i, j); var db = row ? (g.At(i + 1.02f, j) - g.At(i + 0.98f, j)).Normalized() : g.Dv(i, j + 1);
            var l = PathMaker.Smooth(a, da, b, db); if (l == null) continue; if (!Dry(a, 0.2f) || !Dry(b, 0.2f) || !Gentle(l)) continue; Lay(k, l, quiet: true);
        }
    }

    // ------------------------------------------------------------ the plan
    const float Fx = 4750; static float Soft(float a, float b, float x) { x = Math.Clamp((x - a) / (b - a), 0, 1); return x * x * (3 - 2 * x); }
    Grid _north, _down, _east, _ne, _valley, _beach, _mesa, _south, _works, _west, _far;
    void Roads()
    {
        // The freeway from north to south, and the one that leaves it for the east.
        var s0 = V(Fx, 4460); Freeway(12, new[] { Curve2.Line(V(Fx, 0), s0) }.Concat(PathMaker.Smooth(s0, V(0, 1), V(4930, 6640), V(0, 1))).Append(Curve2.Line(V(4930, 6640), V(4930, W.Size))).ToArray()); Diamond(V(4930, 7200), 1, 12, 190, 260, 150, RoadKind.Avenue);
        Trumpet(V(Fx, 1500), 3); Freeway(9, Curve2.Line(V(Fx + 330, 1500), V(W.Size, 1500)));
        Diamond(V(Fx, 460), 1, 12, 190, 260, 150, RoadKind.Avenue); Diamond(V(Fx, 3050), 1, 12, 190, 230, 130, RoadKind.Avenue); Diamond(V(Fx, 3950), 1, 12, 190, 230, 130, RoadKind.Avenue); Over(V(Fx, 3500), 1, 190, RoadKind.Avenue);
        Diamond(V(6620, 1500), 0, 9, 190, 260, 150, RoadKind.Avenue); Diamond(V(7640, 1500), 0, 9, 190, 260, 150, RoadKind.Avenue); Over(V(Fx, 1000), 1, 190, RoadKind.Road4); Over(V(4930, 7780), 1, 190, RoadKind.Road4); Over(V(5600, 1500), 0, 190, RoadKind.Road4);
        // Suburbs in the north, between the ocean and the freeway.
        _north = new Grid { O = V(4560, 460), Dx = -115.5f, Dz = 112, I0 = 0, I1 = 19, J0 = -3, J1 = 13, Bend = p => { float f = Soft(4470, 4150, p.X); return p + f * V(92 * MathF.Sin(p.Y / 330 + 0.6f) + 26 * MathF.Sin(p.Y / 150 + p.X / 500), 96 * MathF.Sin(p.X / 310 + 0.4f) + 30 * MathF.Sin((p.X + p.Y) / 210)); },
            Row = j => j switch { 0 => RoadKind.Avenue, 7 => RoadKind.Road4, -3 or 4 or 11 or 13 => RoadKind.Road, _ => RoadKind.Street }, Col = i => i switch { 3 or 11 => RoadKind.Avenue, 1 or 7 or 15 or 18 or 0 => RoadKind.Road, _ when i % 2 == 1 => RoadKind.Street, _ => null }, In = (i, j) => i > 0 || j is 0 or 3 or 4 or 5 or 6 or 12 or 13, Gap = (i, j, row) => _r.NextDouble() < (row ? 0.07 : 0.34) };
        Lay(_north);
        // Downtown on the bay, and what lies across the freeway.
        _down = new Grid { O = V(3800, 2825), Dx = 380 / 3f, Dz = 112.5f, I0 = 0, I1 = 6, J0 = 0, J1 = 15, Row = j => j is 2 or 6 or 10 ? RoadKind.Avenue : j % 2 == 0 ? RoadKind.Road4 : RoadKind.Road, Col = i => i switch { 0 or 3 => RoadKind.Avenue, 5 => RoadKind.Road4,  _ => RoadKind.Road }, In = (i, j) => i < 6 || j is 2 or 10 or >= 4 and <= 8 or >= 12, Cut = (i, j, row) => !row && i == 2 && j == 7 }; Lay(_down);
        _east = new Grid { O = V(4940, 2825), Dx = 120, Dz = 112.5f, I0 = 0, I1 = 5, J0 = -1, J1 = 14, Row = j => j is 2 or 6 or 10 ? RoadKind.Road4 : RoadKind.Road, Col = i => i switch { 0 => RoadKind.Road, 1 => RoadKind.Road4, 2 => RoadKind.Road, _ => i % 2 == 1 ? RoadKind.Road : RoadKind.Street }, In = (i, j) => i > 0 || j is 2 or 10 or >= 4 and <= 8 or >= 12 }; Lay(_east);
        // Suburbs in the northeast, and industry in the valley below them.
        _ne = new Grid { O = V(6620, 1310), Dx = 115.5f, Dz = -112, I0 = -9, I1 = 12, J0 = 0, J1 = 11, Bend = p => { float f = Soft(1290, 1000, p.Y); return p + f * V(84 * MathF.Sin(p.Y / 300 + 1) + 28 * MathF.Sin(p.Y / 150 + p.X / 450), 80 * MathF.Sin(p.X / 320 + 2) + 28 * MathF.Sin((p.X - p.Y) / 210)); },
            Row = j => j switch { 0 => null, 5 => RoadKind.Road4, 1 or 9 => RoadKind.Road, _ => RoadKind.Street }, Col = i => i switch { 0 => RoadKind.Avenue, 4 or 8 or -4 => RoadKind.Road, _ when i % 2 == 0 => RoadKind.Street, _ => null }, In = (i, j) => j > 0 || i == 0, Gap = (i, j, row) => _r.NextDouble() < (row ? 0.07 : 0.34) }; Lay(_ne);
        _valley = new Grid { O = V(6620, 1690), Dx = 150, Dz = 118, I0 = -7, I1 = 6, J0 = 0, J1 = 5, Row = j => j == 0 ? null : RoadKind.Road, Col = i => i == 0 ? RoadKind.Avenue : i % 2 == 0 ? RoadKind.Road : null, In = (i, j) => j > 0 || i == 0 }; Lay(_valley);
        // The beach town between the ocean and the bay.
        _beach = new Grid { O = V(2230, 2960), Dx = 108, Dz = 112, I0 = 0, I1 = 5, J0 = 0, J1 = 10, Bend = p => p + V(14 * MathF.Sin(p.Y / 260), 0), Row = j => j is 0 or 5 or 10 ? RoadKind.Road : RoadKind.Street, Col = i => i == 2 ? RoadKind.Road4 : i == 0 ? RoadKind.Road : RoadKind.Street }; Lay(_beach);
        // The big suburb in the south, and across the freeway from it the works that keep the city running.
        _south = new Grid { O = V(4740, 7200), Dx = -115.5f, Dz = 112, I0 = 0, I1 = 20, J0 = -5, J1 = 6, Bend = p => { float f = Soft(4660, 4330, p.X); return p + f * V(70 * MathF.Sin(p.Y / 300 + 2) + 24 * MathF.Sin(p.Y / 140 + p.X / 480), 88 * MathF.Sin(p.X / 330 + 1.2f) + 28 * MathF.Sin((p.X + p.Y) / 200)); },
            Row = j => j switch { 0 => RoadKind.Avenue, -4 or 4 => RoadKind.Road, _ => RoadKind.Street }, Col = i => i switch { 5 or 13 => RoadKind.Road4, 0 or 1 or 9 or 17 => RoadKind.Road, _ when i % 2 == 1 => RoadKind.Street, _ => null }, In = (i, j) => i > 0 || j == 0 || Math.Abs(j) >= 3, Gap = (i, j, row) => _r.NextDouble() < (row ? 0.07 : 0.34) }; Lay(_south);
        _works = new Grid { O = V(5120, 7200), Dx = 132, Dz = 132, I0 = 0, I1 = 2, J0 = -4, J1 = 7, Row = j => RoadKind.Road, Col = i => RoadKind.Road }; Lay(_works);
        // A mesa across the canyon in the east.
        _mesa = new Grid { O = V(5560, 3050), Dx = 112, Dz = 112, I0 = 0, I1 = 5, J0 = -4, J1 = 4, Bend = p => { float f = Soft(5570, 5700, p.X); return p + f * V(18 * MathF.Sin(p.Y / 120), 26 * MathF.Sin(p.X / 150)); }, Row = j => j == 0 ? RoadKind.Road4 : RoadKind.Street, Col = i => i == 2 ? RoadKind.Road : i % 2 == 0 ? RoadKind.Street : null, In = (i, j) => true, Gap = (i, j, row) => !row && _r.NextDouble() < 0.2 }; Lay(_mesa);
        // What ties the parts together.
        void Link(RoadKind k, params (Vector2 p, Vector2 d)[] q) { for (int i = 1; i < q.Length; i++) Lay(k, PathMaker.Smooth(q[i - 1].p, q[i - 1].d, q[i].p, q[i].d)); }
        Vector2 Near(Vector2 p, float r = 260) => _c.Net.Nodes.Values.Where(n => n.Edges.Count is > 0 and < 4 && n.Edges.All(e => !e.T.Fast) && n.P.DistanceTo(p) < r).OrderBy(n => n.P.DistanceTo(p)).Select(n => n.P).DefaultIfEmpty(p).First();
        Link(RoadKind.Avenue, (Near(_north.At(3, 13)), _north.Dv(3, 13)), (_down.At(3, 0), V(0, 1)));
        Link(RoadKind.Road4, (Near(_north.At(18, 13)), V(0, 1)), (Near(_beach.At(2, 0)), V(0, 1)));
        Link(RoadKind.Road4, (Near(_beach.At(2, 10)), V(0, 1)), (V(3000, 4240), V(1, 0)), (Near(V(3800, 4175)), V(1, 0)));
        // Two more suburbs on the mesas in the south, their streets shaped by the canyons.
        Grid Hills(Vector2 o, float dx, int i0, int i1, int j1, int main, int cross, float ph) => new Grid { O = o, Dx = dx, Dz = 112, I0 = i0, I1 = i1, J0 = 0, J1 = j1, Bend = p => { float f = Soft(o.Y + 60, o.Y + 330, p.Y); return p + f * V(78 * MathF.Sin(p.Y / 310 + ph) + 24 * MathF.Sin(p.Y / 145 + p.X / 470), 80 * MathF.Sin(p.X / 320 + ph) + 26 * MathF.Sin((p.X + p.Y) / 205)); }, Row = j => j == 0 ? null : j == cross ? RoadKind.Road4 : j % 4 == 2 ? RoadKind.Road : RoadKind.Street, Col = i => i == main ? RoadKind.Avenue : (i - main) % 4 == 0 ? RoadKind.Road : (i - main) % 2 == 0 ? RoadKind.Street : null, In = (i, j) => j > 0 || i == main, Gap = (i, j, row) => _r.NextDouble() < (row ? 0.07 : 0.34) };
        _west = Hills(V(3460, 4240), 112, -10, 2, 15, 0, 6, 0.8f); Lay(_west); _far = Hills(V(5420, 4470), 112, -4, 12, 10, 0, 4, 2.1f); Lay(_far);
        Link(RoadKind.Road4, (Near(_east.At(1, 14)), V(0, 1)), (Near(_far.At(0, 1)), V(0, 1))); Link(RoadKind.Road4, (Near(_west.At(0, 13)), V(0, 1)), (Near(_south.At(13, -5)), V(0, 1)));
        Link(RoadKind.Road4, (Near(_east.At(2, 2)), V(1, 0)), (Near(_mesa.At(0, 0)), V(1, 0)));
        Link(RoadKind.Avenue, (V(4940, 460), V(1, 0)), (V(5480, 290), V(1, 0)), (Near(_ne.At(-5, 9)), V(1, 0))); Link(RoadKind.Avenue, (Near(_valley.At(0, 5)), V(0, 1)), (V(6620, 2760), V(0, 1)));
        Link(RoadKind.Road4, (Near(_west.At(2, 6)), V(1, 0)), (V(4200, 5130), V(0.8f, 0.6f).Normalized()), (V(4420, 5760), V(0, 1)));
        Fill(false); Fill(true);
    }

    readonly List<(Vector2 p, int i, int j)> _hearts = new();
    /// <summary>Streets on every piece of good land that is still empty, joined to whatever runs near by. Big roads bridge the canyons between two pieces but never cross what was there before.</summary>
    void Fill(bool fine)
    {
        var g = new Grid { O = V(1190, 96), Dx = 116, Dz = 112, I0 = 0, I1 = 59, J0 = 0, J1 = 71, Bend = p => p + V(62 * MathF.Sin(p.Y / 340 + 1.3f) + 20 * MathF.Sin(p.Y / 150 + p.X / 480), 64 * MathF.Sin(p.X / 330 + 0.7f) + 22 * MathF.Sin((p.X + p.Y) / 210)), Row = j => j % 9 == 4 ? RoadKind.Road4 : j % 3 == 1 ? RoadKind.Road : RoadKind.Street, Col = i => i % 10 == 5 ? RoadKind.Road4 : i % 2 == 1 ? RoadKind.Street : null };
        // The second time round smaller blocks go into the gaps, close to the freeway too.
        if (fine) { g.O = V(1190, 80); g.Dx = 78; g.Dz = 84; g.I1 = 88; g.J1 = 95; g.Row = j => j % 4 == 1 ? RoadKind.Road : RoadKind.Street; g.Col = i => i % 2 == 0 ? RoadKind.Street : null; g.Bend = p => p + V(16 * MathF.Sin(p.Y / 210), 18 * MathF.Sin(p.X / 230)); }
        var free = new bool[g.I1 + 1, g.J1 + 1]; for (int i = 0; i <= g.I1; i++) for (int j = 0; j <= g.J1; j++) { var p = g.At(i, j); free[i, j] = p.X > 70 && p.Y > 60 && p.X < 8125 && p.Y < 8125 && _c.Net.Nearest(p, fine ? 58 : 90, out _) == null && Dry(p, 0.17f); }
        bool In(int i, int j) => i >= 0 && j >= 0 && i <= g.I1 && j <= g.J1 && free[i, j]; bool Clear(List<Curve2> l, float r = 26) { if (l == null) return false; foreach (var c in l) for (float s = 0; s <= c.Length; s += 10) if (_c.Net.Nearest(c.At(s), r, out _) != null) return false; return true; }
        // What is laid where is decided before anything is, so a new street never counts as one that was there.
        var plan = new List<(RoadKind k, List<Curve2> l)>(); var ties = new List<(RoadKind k, Vector2 a, Vector2 d)>(); Vector2 Dir(int i, int j, bool row) => row ? (g.At(i + 0.02f, j) - g.At(i - 0.02f, j)).Normalized() : g.Dv(i, j);
        for (int pass = 0; pass < 2; pass++) for (int m = 0; m <= (pass == 0 ? g.J1 : g.I1); m++)
        {
            bool row = pass == 0; if ((row ? g.Row(m) : g.Col(m)) is not { } k) continue; bool big = Rank(k) >= 3; int n = row ? g.I1 : g.J1, last = -9; bool Free(int t) => row ? In(t, m) : In(m, t); Vector2 P(int t) => row ? g.At(t, m) : g.At(m, t); Vector2 D(int t) => row ? Dir(t, m, true) : Dir(m, t, false);
            for (int t = 0; t <= n; t++)
            {
                if (!Free(t)) continue; bool joined = false; if (last >= 0 && (big ? P(last).DistanceTo(P(t)) < 640 : t == last + 1)) { var l = PathMaker.Smooth(P(last), D(last), P(t), D(t)); if (l != null && Clear(l) && (big || Gentle(l)) && !(Rank(k) <= 1 && _r.NextDouble() < (row ? 0.05 : 0.25))) { plan.Add((k, l)); joined = true; } }
                if (!joined && (last != t - 1)) { if (last >= 0) ties.Add((k, P(last), D(last))); ties.Add((k, P(t), -D(t))); } last = t;
            }
            if (last >= 0) ties.Add((k, P(last), D(last)));
        }
        foreach (var (k, a, d) in ties) for (float s = 34; s < (fine ? 150 : 250); s += 3)
        {
            var q = a + d * s; if (_c.Net.Nearest(q, 5, out float at) is not { } e) { if (!Dry(q, 0.2f, 14)) break; continue; } if (e.T.Fast || e.T.Kind == RoadKind.Ramp || e.BridgeAt(at)) break; var p = e.C.At(at); if (MathF.Abs(e.C.Dir(at).Dot(d)) > 0.72f) break; var corner = at < 30 ? e.A : at > e.Length - 30 ? e.B : null; if (corner != null) { if (corner.Edges.Count > 3 || corner.Edges.Any(x => x.T.Fast || x.T.Kind == RoadKind.Ramp)) break; p = corner.P; } plan.Add((k, new() { Curve2.Line(a, p) })); break;
        }
        int was = _no, laid = 0; foreach (var (k, l) in plan.OrderByDescending(x => RoadType.Of(x.k).Rank)) if (Lay(k, l, quiet: true)) laid++;
        // Bits that hang on nothing go again.
        for (int round = 0; round < 3; round++) { var seen = new Dictionary<RoadNode, int>(); int c = 0; foreach (var n in _c.Net.Nodes.Values) { if (seen.ContainsKey(n)) continue; c++; var st = new Stack<RoadNode>(); st.Push(n); seen[n] = c; while (st.Count > 0) { var x = st.Pop(); foreach (var e in x.Edges) { var o = e.A == x ? e.B : e.A; if (seen.TryAdd(o, c)) st.Push(o); } } } int main = seen.Values.GroupBy(x => x).OrderByDescending(x => x.Count()).First().Key; var loose = _c.Net.Edges.Values.Where(e => seen[e.A] != main).ToList(); if (loose.Count == 0) break; GD.Print($"  {loose.Count} loose pieces taken away"); _c.Bulldoze(loose); }
        if (!fine) for (int i = 3; i < g.I1; i += 8) for (int j = 3; j < g.J1; j += 8) for (int r = 0; r < 9; r++) { int x = i + r % 3, y = j + r / 3; if (In(x, y) && In(x + 1, y + 1)) { _hearts.Add((g.At(x + 0.5f, y + 0.5f), i / 8, j / 8)); break; } }
        GD.Print($"filled: {laid} streets of {plan.Count}, {_hearts.Count} new quarters"); _no = was;
    }

    /// <summary>Downtown stands on ground that was levelled long ago.</summary>
    void Level()
    {
        int n = W.HN; var h = _c.Hf.H; int x0 = 3640 / 4, x1 = 4640 / 4, z0 = 2740 / 4, z1 = 4620 / 4; float Edge(int x, int z) => Soft(3700, 3800, x * 4) * Soft(4640, 4570, x * 4) * Soft(2740, 2810, z * 4) * Soft(4620, 4540, z * 4);
        for (int k = 0; k < 260; k++) { var o = (float[])h.Clone(); for (int z = z0; z <= z1; z++) for (int x = x0; x <= x1; x++) { int i = z * n + x; if (o[i] < W.Water + 0.8f) continue; float s = 0; int c = 0; foreach (int d in new[] { -3, 3, -3 * n, 3 * n }) if (o[i + d] > W.Water + 0.8f) { s += o[i + d]; c++; } if (c > 0) h[i] = Mathf.Lerp(o[i], s / c, 0.8f * Edge(x, z)); } }
    }

    // ------------------------------------------------------------ transit
    readonly Dictionary<string, Building> _st = new();
    Building Put(Look l, Vector2 at, int reach = 12)
    {
        for (int r = 0; r < reach; r++) for (int a = 0; a < 8; a++) { var pl = _c.PlanCivic(CivicDef.Of(l), at + Curve2.Unit(a * MathF.PI / 4 + r * 0.3f) * r * 14); if (pl.Error == null && pl.Lost == 0 && _c.PlaceCivic(pl) is { } b) return b; if (r == 0) break; }
        GD.Print($"  no room for {l} at {at.Round()}"); return null;
    }
    RoadNode End(Building a, Vector2 to) { var t = _c.Rail.Nearest(City.TrackPoint(a), 12, out _, e => e.T.IsSubway); return t.A.P.DistanceTo(to) < t.B.P.DistanceTo(to) ? t.A : t.B; }
    static Vector2 Out(RoadNode n) { var e = n.Edges[0]; return e.A == n ? -e.C.Dir(0) : e.C.Dir(e.Length); }
    void Subway(string name, params (string id, Vector2 at)[] stops)
    {
        Building was = null; var line = new List<Building>(); foreach (var (id, at) in stops)
        {
            if (!_st.TryGetValue(id, out var b)) { b = Put(Look.SubwayStation, at, 16); if (b == null) continue; _st[id] = b; } line.Add(b);
            if (was != null) { var x = End(was, b.Center); var y = End(b, was.Center); if (!(x == y)) { var p = _c.RailPlanner.Plan(PathMaker.Smooth(x.P, Out(x), y.P, -Out(y)), RoadType.Of(RoadKind.Subway), 0, 0); if (_c.BuildTrack(p) == null) GD.Print($"  tunnel to {id}: {p.Error}"); } } was = b;
        }
        _lines.Add((TransitKind.Subway, name, false, line.Select(b => b.Center).ToArray()));
    }
    readonly List<(TransitKind k, string name, bool loop, Vector2[] at)> _lines = new();
    static Vector2 Shift(Vector2 p, float x, float z) => p + V(x, z);
    void Tracks()
    {
        // Two subway lines that meet in the middle of downtown.
        Subway("Red Line", ("n1", Shift(_north.At(3, 0.5f), 26, 0)), ("n2", Shift(_north.At(3, 6.5f), 26, 0)), ("n3", Shift(_north.At(3, 11.5f), 26, 0)), ("d1", Shift(_down.At(3, 1.5f), 24, 0)), ("d2", Shift(_down.At(3, 4.5f), 24, 0)), ("d3", Shift(_down.At(3, 9.5f), 24, 0)), ("d4", Shift(_down.At(3, 12.5f), 24, 0)), ("s1", Shift(_south.At(5, -0.5f), 26, 0)), ("s2", Shift(_south.At(12.5f, 0), 0, 30)));
        Subway("Blue Line", ("b1", Shift(_beach.At(2, 4.6f), 24, 0)), ("w1", Shift(_down.At(0.5f, 6), 0, 26)), ("m1", Shift(_down.At(5.4f, 6), 0, 26)), ("e1", Shift(_east.At(1.5f, 6), 0, 26)));
        // A streetcar around downtown.
        var ring = new[] { _down.At(1, 2), _down.At(5, 2), _down.At(5, 10), _down.At(1, 10) }; int laid = 0; foreach (var e in _c.Net.Edges.Values.ToArray()) { var m = e.C.At(e.Length / 2); bool on = false; for (int i = 0; i < 4; i++) { var l = Curve2.Line(ring[i], ring[(i + 1) % 4]); l.Closest(m, out float d); on |= d < 3 && MathF.Abs(l.Dir(0).Dot(e.C.Dir(e.Length / 2))) > 0.9f; } if (on) { if (_c.SetExtra(e, RoadOpt.Tram, true, out var why)) laid++; else GD.Print("  rails: " + why); } }
        GD.Print($"rails on {laid} streets, tunnels {_c.Rail.Edges.Count}, stations {_st.Count}"); Vector2 D(float i, float j) => _down.At(i, j); _lines.Add((TransitKind.Streetcar, "Harbor Loop", true, new[] { D(1.5f, 2), D(3.5f, 2), D(5, 3.5f), D(5, 6.5f), D(5, 9.5f), D(3.5f, 10), D(1.5f, 10), D(1, 7.5f), D(1, 4.5f) }));
        // Buses bring the suburbs to the subway, and go on into downtown.
        Vector2 N(float i, float j) => _north.At(i, j); Vector2 E(float i, float j) => _ne.At(i, j); Vector2 B(float i, float j) => _beach.At(i, j); void Bus(string n, params Vector2[] at) => _lines.Add((TransitKind.Bus, n, false, at));
        Bus("1 Mesa Avenue", N(11, -2.5f), N(11, 0.5f), N(11, 3.5f), N(10.5f, 7), N(8.5f, 7), N(6.5f, 7), N(4.5f, 7), N(3, 7.5f)); Bus("2 Ocean View", N(17.5f, 0), N(14.5f, 0), N(11.5f, 0), N(8.5f, 0), N(5.5f, 0), N(3, 0.5f)); Bus("3 Northeast", E(8.5f, 5), E(5.5f, 5), E(2.5f, 5), E(0, 6.5f), E(-1.5f, 9), E(-3.5f, 9), N(1.5f, 0), N(3, 0.5f));
        Bus("4 Coast", N(18, 7.5f), N(18, 10.5f), B(2, 1.5f), B(2, 4.5f), B(2, 7.5f), D(0.5f, 12), D(3, 11.5f)); Bus("5 East Side", _east.At(1, 0.5f), _east.At(1, 3.5f), _east.At(1, 6.5f), _east.At(1, 9.5f), D(4.5f, 10), D(3, 9.5f)); Bus("6 West Mesa", N(11, 11.5f), N(11, 8.5f), N(8.5f, 7), N(5.5f, 7), N(3, 6.5f)); Bus("7 Crosstown", N(3, 2.5f), N(3, 4.5f), N(3, 9.5f), D(3, 0.5f), D(3, 3.5f), D(3, 7.5f), D(3, 11.5f)); Vector2 S(float i, float j) => _south.At(i, j); Bus("9 South Mesa", S(17, 0.5f), S(14.5f, 0), S(11.5f, 0), S(8.5f, 0), S(5, 0.5f), S(5, 3.5f)); Bus("10 Rancho", S(13, -3.5f), S(13, -0.5f), S(13, 3.5f), S(10.5f, 4), S(7.5f, 4), S(5, 2.5f), S(5, -0.5f)); Bus("11 Bay Mesa", _west.At(0, 11.5f), _west.At(0, 8.5f), _west.At(0, 5.5f), _west.At(0, 2.5f), D(0.5f, 12), D(3, 11.5f)); Bus("12 Tierra", _far.At(4.5f, 4), _far.At(1.5f, 4), _far.At(0, 1.5f), _east.At(1, 11.5f), _east.At(1, 8.5f), _east.At(1, 5.6f)); Bus("8 Canyon Rim", E(4, 2.5f), E(4, 5.5f), E(2.5f, 5), E(0, 3.5f), E(0, 1.5f), _valley.At(0, 0.6f));
    }
    void Lines()
    {
        foreach (var (k, name, loop, at) in _lines) { var l = _c.NewLine(k); l.Name = name; l.Loop = loop; foreach (var p in at) { var s = _c.StopAt(k, p, out var why); if (s == null) for (float r = 12; r < 90 && s == null; r += 12) for (int a = 0; a < 8 && s == null; a++) s = _c.StopAt(k, p + Curve2.Unit(a * MathF.PI / 4) * r, out why); if (s == null) GD.Print($"  {name}: no stop at {p.Round()}: {why}"); else l.Stops.Add(s); } } _c.LineChanged();
    }

    // ------------------------------------------------------------ what a city needs
    static readonly Vector2 Heart = V(4165, 3440); const float Core = 470;
    void Services()
    {
        // The works stand in the valley, away from homes, before anybody else wants the land.
        for (int i = 0; i < 2; i++) for (int j = -4; j < 7; j++) if (j is not -1 and not 0 || i == 1) Put(j is 5 or 6 or -4 ? Look.Incinerator : Look.GasPlant, _works.At(i + 0.5f, j + 0.5f), 4); for (int k = 0; k < 18; k++) Put(Look.WaterPump, _works.At(2.2f, -3.8f + k * 0.55f), 6); for (int k = 0; k < 6; k++) Put(Look.WaterPump, _valley.At(-6 + k * 1.1f, 3.2f), 26);
        for (int k = 0; k < 11; k++) Put(k % 4 == 3 ? Look.Incinerator : Look.GasPlant, V(5760 + k * 190, 7960), 18); for (int k = 0; k < 14; k++) Put(Look.WaterPump, V(5760 + k * 150, 7800), 12);
        Put(Look.CityHall, _down.At(2.5f, 6.5f)); Put(Look.Museum, _down.At(0.5f, 4.5f)); Put(Look.Plaza, _down.At(3.5f, 4.5f)); Put(Look.LargePark, _down.At(1.55f, 7.5f)); Put(Look.LinearPark, _down.At(2.5f, 7.4f)); Put(Look.CityCollege, _down.At(4.5f, 8.5f)); foreach (var (l, i, j) in new[] { (Look.CitySchool, 1.5f, 1.5f), (Look.CitySchool, 4.5f, 11.5f), (Look.CityHighSchool, 4.5f, 2.5f), (Look.PolicePost, 1.5f, 3.5f), (Look.PolicePost, 3.5f, 10.5f), (Look.FireHouse, 4.5f, 5.5f), (Look.FireHouse, 1.5f, 11.5f), (Look.HealthCenter, 2.5f, 8.5f), (Look.BranchLibrary, 3.5f, 1.5f), (Look.ParkingGarage, 1.5f, 5.5f), (Look.ParkingGarage, 4.5f, 6.5f), (Look.ParkingGarage, 2.5f, 3.5f), (Look.ParkingGarage, 3.5f, 8.5f), (Look.Plaza, 2.5f, 1.5f), (Look.SmallPark, 4.5f, 9.5f), (Look.Playground, 3.5f, 12.5f) }) Put(l, _down.At(i, j));
        string bad = null; for (float s = 2830; s < 4180; s += 12) { var at = V(3772, s); var pl = _c.PlanCivic(CivicDef.Of(Look.WaterfrontPark), at); if (pl.Error == null && pl.Lost == 0) _c.PlaceCivic(pl); else { bad = pl.Error; pl = _c.PlanCivic(CivicDef.Of(Look.LinearPark), at); if (pl.Error == null && pl.Lost == 0) _c.PlaceCivic(pl); } } GD.Print("  promenade: " + bad); /* the promenade */
        Put(Look.Hospital, _east.At(1.5f, 4.5f)); Put(Look.CitySchool, _east.At(1.5f, 8.5f)); Put(Look.FireStation, _east.At(1.5f, 11.5f)); Put(Look.SportsField, _east.At(2.5f, 12.5f)); Put(Look.Stadium, _east.At(3, 14), 22);
        void Quarter(Grid g, float i, float j) { Vector2 P(float a, float b) => g.At(i + a, j + b); Put(Look.ElementarySchool, P(1.5f, 1.5f)); Put(Look.LargePark, P(-1.5f, 1.5f)); Put(Look.Playground, P(2.5f, -1.5f)); Put(Look.SportsCourts, P(-2.5f, -1.5f)); Put(Look.CommunityGarden, P(0.5f, 2.5f)); Put(Look.DogPark, P(-0.5f, -2.5f)); }
        foreach (float i in new[] { 3.5f, 9.5f, 15.5f }) foreach (float j in new[] { 0f, 5f, 10f }) Quarter(_north, i, j); foreach (float i in new[] { -4f, 3f, 9f }) foreach (float j in new[] { 3f, 8f }) Quarter(_ne, i, j); foreach (float i in new[] { 4f, 10f, 16f }) foreach (float j in new[] { -2f, 3f }) Quarter(_south, i, j); Quarter(_mesa, 2.5f, 0); Quarter(_west, -1.5f, 4); Quarter(_west, -1.5f, 10); Quarter(_far, 2.5f, 3); Quarter(_far, 7.5f, 6); Quarter(_beach, 2.5f, 3); Put(Look.ElementarySchool, _beach.At(3.5f, 7.5f));
        foreach (var (l, g, i, j) in new[] { (Look.HighSchool, _north, 7.5f, 4.5f), (Look.HighSchool, _north, 13.5f, 9.5f), (Look.HighSchool, _ne, 6.5f, 6.5f), (Look.HighSchool, _west, 1.5f, 5.5f), (Look.HighSchool, _far, 1.5f, 5.5f), (Look.PoliceStation, _west, 0.5f, 6.5f), (Look.PoliceStation, _far, 1.5f, 3.5f), (Look.FireStation, _west, -0.5f, 5.5f), (Look.FireStation, _far, 2.5f, 4.5f), (Look.Clinic, _west, 0.5f, 3.5f), (Look.Clinic, _far, -0.5f, 3.5f), (Look.Library, _far, 0.5f, 2.5f), (Look.HighSchool, _south, 9.5f, 1.5f), (Look.HighSchool, _north, 11.5f, 4.5f), (Look.CityHighSchool, _east, 2.5f, 6.5f), (Look.CityHighSchool, _beach, 3.5f, 5.5f), (Look.PoliceStation, _south, 6.5f, 0.5f), (Look.FireStation, _south, 5.5f, 1.5f), (Look.FireStation, _south, 13.5f, -0.5f), (Look.Clinic, _south, 8.5f, -0.5f), (Look.Clinic, _south, 14.5f, 0.5f), (Look.Library, _south, 10.5f, 0.5f), (Look.SportsField, _south, 12.5f, -2.5f), (Look.HealthCenter, _down, 1.5f, 12.5f), (Look.Clinic, _north, 13.5f, 10.5f), (Look.Clinic, _north, 6.5f, 11.5f), (Look.PoliceStation, _north, 7.5f, 7.5f), (Look.PoliceStation, _ne, 1.5f, 5.5f), (Look.PoliceStation, _beach, 2.5f, 5.5f), (Look.FireStation, _north, 4.5f, 6.5f), (Look.FireStation, _north, 14.5f, 6.5f), (Look.FireStation, _north, 10.5f, 0.5f), (Look.FireStation, _ne, 4.5f, 5.5f), (Look.FireStation, _ne, -4.5f, 5.5f), (Look.FireStation, _beach, 1.5f, 4.5f), (Look.FireHouse, _mesa, 2.5f, 1.5f), (Look.Clinic, _north, 10.5f, 7.5f), (Look.Clinic, _north, 5.5f, 0.5f), (Look.Clinic, _north, 16.5f, 0.5f), (Look.Clinic, _ne, 1.5f, 8.5f), (Look.Clinic, _ne, 7.5f, 4.5f), (Look.Clinic, _beach, 1.5f, 6.5f), (Look.Library, _north, 8.5f, 0.5f), (Look.Library, _ne, 2.5f, 4.5f), (Look.NatureReserve, _north, 5.5f, 9.5f), (Look.SkatePark, _north, 12.5f, 2.5f), (Look.SportsField, _north, 14.5f, 3.5f), (Look.SportsField, _ne, 5.5f, 2.5f) }) Put(l, g.At(i, j), 16);
        foreach (var (p, i, j) in _hearts)
        {
            Put(Look.ElementarySchool, p); Put((i + j) % 2 == 0 ? Look.LargePark : Look.SmallPark, p + V(210, 60)); Put(Look.Playground, p + V(-190, 170)); Put(i % 2 == 0 ? Look.SportsCourts : Look.CommunityGarden, p + V(60, -230)); if ((i + j) % 2 == 0) { Put(Look.FireStation, p + V(-120, -90)); Put(Look.Clinic, p + V(150, 220)); } else if (i % 2 == 0) Put(Look.PoliceStation, p + V(-120, -90)); else Put(Look.HighSchool, p + V(-160, -120), 16); if ((i * 3 + j) % 7 == 0) Put(Look.NatureReserve, p + V(300, 300)); if ((i + j * 2) % 6 == 0) Put(Look.Library, p + V(-60, 260));
        }
        Put(Look.BusDepot, _valley.At(-1.5f, 1.4f), 20); Put(Look.BusDepot, _east.At(2.5f, 9.5f), 20); Put(Look.TramDepot, _down.At(5, 11.5f), 20); Put(Look.TramDepot, _down.At(1.5f, 9.6f), 20);
    }
    int _plants; readonly HashSet<Look> _full = new(); void Supply()
    {
        bool More(Look l) { for (int k = 0; k < 60; k++) { var at = _valley.At(-6 + _r.NextSingle() * 12, 1 + _r.NextSingle() * 4); var pl = _c.PlanCivic(CivicDef.Of(l), at); if (pl.Error == null && pl.Lost == 0) { _c.PlaceCivic(pl); _plants++; return true; } } if (_full.Add(l)) GD.Print("  no room left for " + l); return false; }
        int p0 = _plants; for (float g = _c.PowerMade; g < _c.PowerUsed * 1.25f + 60; g += 85) if (!More(Look.GasPlant)) break; for (float g = _c.WaterMade; g < _c.WaterUsed * 1.25f + 40; g += 60) if (!More(Look.WaterPump)) break; for (float g = _c.GarbageCap - _c.Hauled; g < _c.GarbageMade * 1.1f + 5; g += 220) if (!More(Look.Incinerator)) break; if (_plants > p0) _c.FinishAll();
    }

    // ------------------------------------------------------------ zones
    static float Luck(int a, int b) => (float)new Random(a * 7919 + b * 104729 + 5).NextDouble();
    Action _late; List<RoadEdge> _fast;
    void Zones()
    {
        _fast = _c.Net.Edges.Values.Where(e => e.T.Fast).ToList();
        var was = _c.Centers.ToList(); _c.Centers.Add((Heart, Core)); _c.SetCenters(was); Supply(); var big = _c.Net.Nodes.Values.Where(n => n.Edges.Count(e => e.T.Rank >= 3 && !e.T.Fast) >= 2 && n.Edges.Count >= 3).Select(n => n.P).ToList(); var stops = _st.Values.Select(b => b.Center).ToList();
        Zone Of(ZoneCell c)
        {
            var p = c.C; var e = c.St.E; int rank = e.T.Rank; float d = p.DistanceTo(Heart) / Core; int bx = (int)MathF.Floor((p.X - 3800) / 126), bz = (int)MathF.Floor((p.Y - 2825) / 112.5f); float luck = Luck(bx, bz), own = Luck(e.Id, c.St.Side);
            if (p.Y > 1720 && p.Y < 2420 && p.X > 5300) return rank >= 4 ? Zone.ComLow : own < 0.25f ? Zone.IndHigh : Zone.IndMed;
            if (d < 0.5f) return luck < 0.45f ? Zone.ComTower : luck < 0.8f ? Zone.ComHigh : Zone.ResTower; if (d < 0.97f) return luck < 0.15f ? Zone.ComTower : luck < 0.6f ? Zone.ComHigh : Zone.ResTower; if (d < 1.6f && p.X < 4600) return rank >= 4 ? Zone.ComMed : luck < 0.18f ? Zone.OffMed : Zone.ResHigh;
            if (p.X is > 3700 and < 5250 && p.Y is > 2700 and < 4700) return rank >= 3 ? own < 0.6f ? Zone.ComMed : Zone.OffMed : p.X > 4900 && own < 0.3f ? Zone.ResHigh : Zone.ResMed;
            if (p.X < 2850 && p.Y is > 2700 and < 4300) return rank >= 3 ? own < 0.55f ? Zone.ComLow : Zone.ResMed : rank == 2 && own < 0.3f ? Zone.ComLow : Zone.ResLow; if (p.X is > 5030 and < 5520 && p.Y > 6600 || p.Y > 7700 && p.X is > 5600 and < 7950) return Zone.IndMed; if (Beside2(p)) { int block = (int)MathF.Floor(p.Y / 330) * 31 + (int)MathF.Floor(p.X / 330); float b = Luck(block, 9); return rank >= 3 ? Zone.ComLow : b < 0.25f ? Zone.OffLow : b < 0.36f ? Zone.IndMed : b < 0.5f ? Zone.ComLow : b < 0.78f ? Zone.ResMed : Zone.ResLow; } float stop = stops.Min(s => s.DistanceTo(p)), cross = big.Count == 0 ? 999 : big.Min(s => s.DistanceTo(p)); if (stop < 170) return rank >= 3 ? Zone.ComMed : Zone.ResMed; if (rank >= 3) return cross < 150 ? Zone.ComLow : own < 0.16f ? Zone.OffLow : own < 0.3f ? Zone.ComLow : own < 0.52f ? Zone.ResMed : Zone.ResLow;
            if (stop < 330) return Zone.ResMed;  if (rank == 2 && own < 0.12f) return Zone.ComLow; return Zone.ResLow;
        }
        bool Beside2(Vector2 p) => !(p.X is > 4400 and < 5030 && p.Y is > 2700 and < 4700) && _fast.Any(x => { if (!x.C.Bounds(215).HasPoint(p)) return false; x.C.Closest(p, out float far); return far < 215; });
        foreach (var g in _c.Zones.Strips.Values.SelectMany(q => q).SelectMany(s => s.Cells).Where(c => c != null && c.B == null).GroupBy(Of)) { GD.Print($"  {g.Key}: {g.Count()} plots"); if (City.HighRise(g.Key)) { var l = g.ToList(); var z = g.Key; _late += () => _c.PaintZone(l, z); } else _c.PaintZone(g.ToList(), g.Key); }
    }

    // ------------------------------------------------------------ what a good mayor does on the way
    /// <summary>A school, a post or a park where a neighborhood lacks one. It may take the place of a few houses.</summary>
    int Care()
    {
        int n = 0; foreach (var h in _c.Hoods.ToArray()) for (int k = 0; k < 7; k++)
        {
            if (h.Need[k] < 0.22f || h.People + h.Jobs < 60) continue; bool town = h.TownHomes + h.TownJobs > 200 || h.Center.DistanceTo(Heart) < Core * 1.7f; if ((NeedKind)k == NeedKind.Parking && !town) continue;
            var look = (NeedKind)k switch { NeedKind.Fire => Look.FireHouse, NeedKind.Police => Look.PolicePost, NeedKind.Health => town ? Look.HealthCenter : Look.Clinic, NeedKind.School => town ? Look.CitySchool : Look.ElementarySchool, NeedKind.HighSchool => Look.CityHighSchool, NeedKind.Parks => town ? Look.Plaza : Look.SmallPark, _ => Look.ParkingGarage };
            City.Placement best = null; int least = 7; for (int r = 0; r < 9 && least > 0; r++) for (int a = 0; a < 8; a++) { var pl = _c.PlanCivic(CivicDef.Of(look), h.Center + Curve2.Unit(a * MathF.PI / 4 + r * 0.4f) * r * 20); if (pl.Error == null && pl.Lost < least) { least = pl.Lost; best = pl; } if (r == 0) break; }
            if (best != null && _c.PlaceCivic(best) != null) n++;
        }
        return n;
    }
    /// <summary>The last touches on a city that has grown: enough power, something useful beside the freeway where nobody wants to live, signals where a junction is full, green on what stays empty.</summary>
    void Touch()
    {
        var w = System.Diagnostics.Stopwatch.StartNew(); _c.Free = true; _c.Boost = true; _c.Push = 2; _fast = _c.Net.Edges.Values.Where(e => e.T.Fast).ToList(); void Day() { _c.StepDay(); _c.TrafficDone(); while (_c.Current is { } l) _c.Answer(l, 0); }
        IEnumerable<ZoneCell> Empty() => _c.Zones.Strips.Values.SelectMany(q => q).SelectMany(s => s.Cells).Where(c => c != null && c.B == null && c.Zone is not Zone.None and not Zone.Civic); float ToFast(Vector2 p) { float best = 999; foreach (var x in _fast) if (x.C.Bounds(330).HasPoint(p)) { x.C.Closest(p, out float far); best = Math.Min(best, far); } return best; }
        if (ShotRig.Arg("quick") == "1")
        {
            // Back roads that run into the foot of a ramp or a bridge spoil it for everybody.
            foreach (var at in new[] { V(5120, 7200), V(4208, 2492) }) if (_c.Net.NearestNode(at, 6, x => x.Legs.Length > 2) is { } n) { var l = n.Edges.Where(e => e.T.Kind is RoadKind.RoadWide or RoadKind.Road or RoadKind.Street).ToList(); GD.Print($"  {l.Count} back roads taken away at {at}"); if (l.Count > 0) _c.Bulldoze(l); }
            _c.Boost = false; for (int d = 0; d < 12; d++) Day(); var dark = _c.Buildings.Values.Where(b => b.State == BuildState.Active && b.Civic == null && !b.Powered).ToArray(); GD.Print($"  {dark.Length} without power: " + string.Join(" ", dark.Take(8).Select(b => $"{b.Center.Round()} net {b.Edge?.Comp}"))); foreach (var b in dark) _c.TearDown(b); foreach (var b in _c.Buildings.Values.Where(b => b.State == BuildState.Abandoned).ToArray()) _c.TearDown(b); double t0 = Math.Floor(_c.Day); for (int i = 0; i < 124; i++) { _c.Day = t0 + i * 0.25; if (MathF.Abs(_c.Hour - 17.2f) < 0.3f) break; } _c.TrafficNow(); _c.TrafficDone(); _c.WarmUp(); Report(); _c.Name = "Harbor Mesa"; _c.Free = false; _c.Push = 1; _c.Money = 250e6; SaveGame.Save(_c, "Harbor Mesa").Wait(); GD.Print($"saved after {w.Elapsed.TotalSeconds:0} s"); return;
        }
        void Power() { int n = 0; for (int k = 0; k < 900 && _c.PowerMade < _c.PowerUsed * 1.16f; k++) { var pl = _c.PlanCivic(CivicDef.Of(Look.GasPlant), V(5650 + _r.NextSingle() * 2400, 7450 + _r.NextSingle() * 680)); if (pl.Error == null && pl.Lost < (k < 500 ? 1 : 9) && _c.PlaceCivic(pl) != null) { n++; _c.FinishAll(); Day(); } } GD.Print($"  {n} more power plants, {_c.PowerMade:0} for {_c.PowerUsed:0}"); } Power();
        // Two more ways across the freeway take load off the avenue in the middle, and buses go where nobody has a stop.
        foreach (float z in new[] { 3275f, 3725f }) if (!_c.Net.Edges.Values.Any(e => !e.T.Fast && e.T.Kind != RoadKind.Ramp && e.C.At(e.Length / 2).DistanceTo(V(Fx, z)) < 40)) Over(V(Fx, z), 1, 190, RoadKind.Road4);
        Put(Look.BusDepot, V(6900, 2300), 40); for (int d = 0; d < 3; d++) Day(); int more = 0; var served = new List<Vector2>(); var goals = _c.Buildings.Values.Where(b => b.Look == Look.SubwayStation).Select(b => b.Center).ToList();
        foreach (var h in _c.Hoods.Where(h => h.Need[(int)NeedKind.Transit] > 0.12f && h.People + h.Jobs > 80).OrderByDescending(h => goals.Min(s => s.DistanceTo(h.Center))).ToList())
        {
            if (more >= 12 || served.Any(s => s.DistanceTo(h.Center) < 380)) continue; var to = goals.OrderBy(s => s.DistanceTo(h.Center)).First(); var l = _c.NewLine(TransitKind.Bus); l.Name = $"{20 + more} {h.Name}"; int parts = Math.Max(2, (int)(to.DistanceTo(h.Center) / 520)); for (int i = 0; i <= parts; i++) { var at = h.Center.Lerp(to, i / (float)parts); LineStop s = null; for (float r = 0; r < 200 && s == null; r += 18) for (int a = 0; a < 8 && s == null; a++) s = _c.StopAt(TransitKind.Bus, at + Curve2.Unit(a * MathF.PI / 4 + r) * r, out _); if (s != null && !l.Stops.Contains(s)) { l.Stops.Add(s); served.Add(at); } } more++;
        }
        _c.LineChanged(); GD.Print($"  {more} more bus lines");
        // Noise keeps homes away from the freeway: offices, shops and workshops stand there.
        foreach (var g in Empty().Where(c => !City.HighRise(c.Zone) && c.Zone is Zone.ResLow or Zone.ResMed or Zone.ResHigh or Zone.IndMed).Select(c => (c, far: ToFast(c.C))).Where(x => x.far < 330).GroupBy(x => { var c = x.c.C; bool town = c.Y is > 2700 and < 4750 && c.X is > 4300 and < 5400; float b = Luck((int)MathF.Floor(c.Y / 170) * 57 + (int)MathF.Floor(c.X / 170), 3); return town ? b < 0.55f ? Zone.OffMed : Zone.ComMed : b < 0.4f ? Zone.OffLow : b < 0.75f ? Zone.ComLow : Zone.IndMed; }).ToList()) { GD.Print($"  beside the freeway {g.Key}: {g.Count()} plots"); _c.PaintZone(g.Select(x => x.c).ToList(), g.Key); }
        void Evening() { double day = Math.Floor(_c.Day); for (int i = 0; i < 124; i++) { _c.Day = day + i * 0.25; if (MathF.Abs(_c.Hour - 17.2f) < 0.3f) break; } _c.TrafficNow(); _c.TrafficDone(); _c.WarmUp(); }
        for (int d = 0; d < 80; d++) { Day(); if (d % 20 == 19) { _c.FinishAll(); Evening(); int b = 0; foreach (var n in _c.Net.Nodes.Values.Where(n => n.Legs.Length > 2 && n.Factor > 0.9f).ToArray()) { _c.SetPockets(n, true); if (n.Control != NodeControl.Signals && n.Legs.Any(l => l.E.T.Rank >= 2) && _c.SetControl(n, 1 + (int)NodeControl.Signals) == null) b++; } _wider.Clear(); GD.Print($"  day {d}: {b} new signals, {Widen()} roads widened, {Care()} services, {w.Elapsed.TotalSeconds:0} s"); } }
        // Small parks on whole empty lots near the freeway and downtown.
        int parks = 0; var kinds = new[] { Look.SmallPark, Look.CommunityGarden, Look.Playground, Look.DogPark, Look.SportsCourts, Look.SkatePark }; foreach (var c in Empty().Where(c => c.Row == 0 && (ToFast(c.C) < 330 || c.C.DistanceTo(Heart) < 1100)).OrderBy(c => Luck(c.St.E.Id, c.Col)).Take(2500).ToList()) { if (parks >= 40 || c.B != null) continue; var pl = _c.PlanCivic(CivicDef.Of(kinds[_r.Next(kinds.Length)]), c.C); if (pl.Error == null && pl.Lost == 0 && _c.PlaceCivic(pl) != null) parks++; }
        _c.FinishAll(); _c.Boost = false; for (int k = 0; k < 3; k++) { for (int d = 0; d < 25; d++) Day(); Power(); foreach (var b in _c.Buildings.Values.Where(b => b.State == BuildState.Abandoned).ToArray()) _c.TearDown(b); } Tidy(); Evening(); int trees = 0;
        foreach (var c in Empty()) if (_r.Next(5) == 0 && _c.BuildingsIn(new Rect2(c.C, Vector2.Zero).Grow(4)).Count() == 0 && EnvNoise.Fbm(c.C.X / 60, c.C.Y / 60, 21, 2) > -0.12f) { _c.PlaceTree(_r.Next(4) switch { 0 => 6, 1 => 5, _ => 7 }, c.C + V(_r.NextSingle() * 6 - 3, _r.NextSingle() * 6 - 3), 6 + 9 * _r.NextSingle(), _r.NextSingle() * 6.28f); trees++; }
        GD.Print($"  {parks} small parks, {trees} trees on empty lots, {w.Elapsed.TotalSeconds:0} s"); Report(); foreach (var n in _c.Net.Nodes.Values.Where(n => n.Factor > 1)) GD.Print($"    {n.Factor:0.00} {n.Control} at {n.P.Round()}, " + string.Join(" ", n.Edges.Select(e => $"{e.T.Kind} {e.TotalCars / e.T.Capacity:0.00}")));
        string name = ShotRig.Arg("save", "Harbor Mesa"); _c.Name = name; _c.Free = false; _c.Boost = false; _c.Push = 1; _c.Money = 250e6; SaveGame.Save(_c, name).Wait(); GD.Print($"saved {name} after {w.Elapsed.TotalSeconds:0} s");
    }
    readonly Dictionary<int, int> _wider = new();
    /// <summary>Turning lanes and then more lanes where a junction or a road is close to full.</summary>
    int Widen()
    {
        static RoadKind? Next(RoadType t) => t.Wider ?? t.Kind switch { RoadKind.Street => RoadKind.Road, RoadKind.RoadWide => RoadKind.Road4Wide, RoadKind.Road4Wide => RoadKind.AvenueWide, RoadKind.AvenueWide => RoadKind.BoulevardWide, _ => null };
        var todo = new HashSet<RoadEdge>(); foreach (var n in _c.Net.Nodes.Values) if (n.Legs.Length > 2 && n.Factor > 0.85f) foreach (var e in n.Edges) todo.Add(e); foreach (var e in _c.Net.Edges.Values) if (e.TotalCars > 0.8f * e.T.Capacity) todo.Add(e);
        int done = 0; foreach (var e in todo) { if (e.T.Fast || e.T.Kind == RoadKind.Ramp || !_c.Net.Edges.ContainsKey(e.Id) || Next(e.T) is not { } k) continue; int key = (int)(e.C.At(e.Length / 2).X / 20) * 1000 + (int)(e.C.At(e.Length / 2).Y / 20); if (_wider.GetValueOrDefault(key) >= 3) continue; _wider[key] = _wider.GetValueOrDefault(key) + 1; if (_c.UpgradeRoad(e, RoadType.Of(k), false, out _)) done++; } return done;
    }

    // ------------------------------------------------------------ years go by
    void Grow()
    {
        var w = System.Diagnostics.Stopwatch.StartNew(); Lines(); _c.ServicesDirty = true; int days = int.Parse(ShotRig.Arg("days", "900")), calm = int.Parse(ShotRig.Arg("calm", "300")); _c.Boost = true; _c.Push = float.Parse(ShotRig.Arg("push", "2.2"), System.Globalization.CultureInfo.InvariantCulture); void Day() { _c.StepDay(); _c.TrafficDone(); while (_c.Current is { } l) _c.Answer(l, 0); }
        for (int d = 0; d < days + calm; d++) { if (d == 40) _late?.Invoke(); if (d == days) { _c.Boost = false; foreach (var b in _c.Buildings.Values.Where(b => b.State == BuildState.Abandoned).ToArray()) _c.TearDown(b); GD.Print($"  now on its own, {w.Elapsed.TotalSeconds:0} s"); } Day(); if (d % 15 == 0) { Supply(); if (d % 60 == 0 && d < days) _c.FinishAll(); } if (d >= 90 && d % 45 == 0 && d < days + calm - 20) { int a = Care(), b = Widen(); _c.FinishAll(); GD.Print($"  day {d}: {a} services added, {b} roads widened"); } if (d % 150 == 149) GD.Print($"  day {d + 1}: {_c.Population:N0} people, {_c.Jobs:N0} jobs, {_c.Buildings.Count:N0} buildings, empty {_c.Buildings.Values.Count(b => b.State == BuildState.Abandoned)}, out of work {_c.Unemployment:P0}, {w.Elapsed.TotalSeconds:0} s"); }
        Tidy(); Plant(); Report(); Draw(1024).SavePng(System.IO.Path.Combine(_dir, "city.png")); string name = ShotRig.Arg("save", "Demo City"); _c.Name = name; _c.Free = false; _c.Money = 250e6; SaveGame.Save(_c, name).Wait(); GD.Print($"saved {name} after {w.Elapsed.TotalSeconds:0} s");
    }
    /// <summary>Nobody leaves ruins and building sites standing in a show piece.</summary>
    void Tidy() { foreach (var b in _c.Buildings.Values.Where(b => b.State == BuildState.Abandoned).ToArray()) _c.TearDown(b); for (int i = 0; i < 6; i++) { _c.FinishAll(); _c.StepDay(); _c.TrafficDone(); } _c.TrafficNow(); _c.TrafficDone(); }
    /// <summary>Groves beside the freeway and the ramps, palms along the shores, and live oaks and brush on land nobody uses. Never on a road, a lot or a zone.</summary>
    void Plant()
    {
        int n = 0; bool Free(Vector2 p) => Hgt(p) > W.Water + 1.2f && _c.Net.Nearest(p, 26, out float s) is var e && (e == null || p.DistanceTo(e.C.At(s)) > e.T.Half + 5.5f) && !_c.BuildingsIn(new Rect2(p, Vector2.Zero).Grow(3)).Any(b => Poly.Contains(b.Ground, p)) && !(_c.Zones.CellAt(p) is { Zone: not Zone.None });
        void Tree(Vector2 p, int kind, float h) { if (p.X < 8 || p.Y < 8 || p.X > W.Size - 8 || p.Y > W.Size - 8 || !Free(p)) return; _c.PlaceTree(kind, p, h, _r.NextSingle() * 6.28f); n++; } float R(float a, float b) => a + (b - a) * _r.NextSingle(); float Clump(Vector2 p, float size) => EnvNoise.Fbm(p.X / size, p.Y / size, 77, 3);
        foreach (var e in _c.Net.Edges.Values.Where(e => e.T.Fast).ToArray()) for (float s = 4; s < e.Length; s += 5) { if (e.BridgeAt(s)) continue; foreach (int side in new[] { -1, 1 }) for (int k = 0; k < 2; k++) { var p = e.C.Offset(s + R(-3, 3), side * (e.T.Half + R(9, 85))); float c = Clump(p, 90); if (c > 0.02f) Tree(p, c > 0.2f ? 6 : _r.Next(3) == 0 ? 6 : 7, c > 0.2f ? R(12, 22) : R(6, 12)); else if (_r.Next(3) == 0) Tree(p, 8, R(1, 2.4f)); } }
        for (int i = 0; i < 90000; i++) { var p = V(R(2100, 8180), R(20, 8180)); if (_c.Net.Nearest(p, 150, out _) == null) continue; float h = Hgt(p), c = Clump(p, 130); bool bay = p.X is > 3480 and < 3800 && p.Y is > 2800 and < 4200; if (bay || h < W.Water + 6 && c > -0.15f) { if (_r.Next(3) > 0) Tree(p, _r.Next(4) == 0 ? 7 : 5, R(8, 17)); } else if (c > 0.1f) Tree(p, _r.Next(3) == 0 ? 6 : 7, R(6, 15)); else if (c > -0.05f && _r.Next(3) == 0) Tree(p, 8, R(1, 2.4f)); }
        GD.Print($"  planted {n:N0} trees and bushes");
    }
    void Report()
    {
        var t = _c.Traffic; GD.Print($"CITY {_c.Population:N0} people, {_c.Jobs:N0} jobs, {_c.Buildings.Count:N0} buildings, {_c.Hoods.Count} neighborhoods, ways out {_c.Connections}; out of work {_c.Unemployment:P1}, trip to work {_c.AvgCommute:0} min, content {_c.Rating:0}, a month {City.Usd(_c.Net_)}");
        GD.Print($"  walk {t.WalkShare:P0}, bus {t.BusShare:P0}, rail {t.RailShare:P0}, car {t.CarShare:P0}; power {_c.PowerUsed:0}/{_c.PowerMade:0}, water {_c.WaterUsed:0}/{_c.WaterMade:0}, trash {_c.GarbageMade:0}/{_c.GarbageCap:0}, {_plants} plants; crime {_c.AvgCrime:0.00}, air {_c.AvgAir:0.00}");
        foreach (var l in _c.Lines) GD.Print($"  {l.Kind} {l.Name}: {l.Stops.Count} stops, {l.Vehicles} vehicles every {l.Headway:0} s, {l.Riders:0} riders a day"); foreach (var l in _c.MyLines.Where(l => l.Trouble != null)) GD.Print($"  {l.Name} does not run: {l.Trouble}");
        var full = _c.Net.Edges.Values.Select(e => (e, f: e.TotalCars / (e.T.Capacity * (e.T.OneWay ? 1 : 1)))).OrderByDescending(x => x.f).ToList(); GD.Print($"  roads over their capacity {full.Count(x => x.f > 1)} of {full.Count}, over 75% {full.Count(x => x.f > 0.75f)}; worst: " + string.Join("; ", full.Take(14).Select(x => $"{x.e.T.Kind} {x.e.Name} {x.f:0.00} at {x.e.C.At(x.e.Length / 2).Round()}")));
        var nodes = _c.Net.Nodes.Values.Where(n => n.Legs.Length > 2).ToList(); GD.Print($"  junctions: {nodes.Count(n => n.Factor > 1)} over 1, {nodes.Count(n => n.Factor is > 0.75f and <= 1)} from 0.75, {nodes.Count(n => n.Factor <= 0.75f)} below; worst: " + string.Join("; ", nodes.OrderByDescending(n => n.Factor).Take(12).Select(n => $"{n.Factor:0.00} at {n.P.Round()} {string.Join("/", n.Edges.Select(e => e.T.Kind))}")));
        GD.Print("  lacking: " + string.Join(", ", Enumerable.Range(0, (int)NeedKind.Count).Select(k => $"{(NeedKind)k} {_c.Hoods.Count(h => h.Need[k] > 0.3f)}")));
        GD.Print("  looks: " + string.Join(", ", _c.Buildings.Values.GroupBy(b => b.Look).OrderByDescending(g => g.Count()).Take(30).Select(g => $"{g.Key} {g.Count()}"))); var empty = _c.Zones.Strips.Values.SelectMany(q => q).SelectMany(s => s.Cells).Where(c => c != null && c.B == null && c.Zone != Zone.None).GroupBy(c => c.Zone).Select(g => $"{g.Key} {g.Count()}"); GD.Print("  zoned but empty: " + string.Join(", ", empty));
        if (_c.Centers.Count > 0) { GD.Print($"  apartments around the circle: {_c.Rim(0):0.0} floors on average"); foreach (var g in _c.Buildings.Values.Where(b => City.HighRise(b.Zone)).Select(b => (d: b.Center.DistanceTo(Heart) / Core, f: BuildingFactory.Floors(b.Look, b.Spec.Stage))).GroupBy(x => (int)(x.d * 8)).OrderBy(g => g.Key)) { var f = g.Select(x => x.f).OrderBy(x => x).ToArray(); GD.Print($"    {g.Key * 12.5f:0}% out: {f.Length} buildings, {f[0]} to {f[^1]} floors, middle {f[f.Length / 2]}, wanted {_c.FloorsAt(Heart + new Vector2((g.Key + 0.5f) / 8 * Core, 0), 60, false):0}"); } }
        foreach (var h in _c.Hoods.OrderByDescending(h => h.People).Take(12)) GD.Print($"  {h.Name}: {h.People:0} people, {h.Jobs:0} jobs; lacks {string.Join(", ", Enumerable.Range(0, h.Need.Length).Where(i => h.Need[i] > 0.3f).Select(i => $"{(NeedKind)i} {h.Need[i]:0.0}"))}");
    }
    /// <summary>Water blue, gentle land green to yellow, steep land red to black, a line every 1000 m. Roads: freeways white, avenues black, streets grey, bridges pink.</summary>
    Image Draw(int n)
    {
        var img = Image.CreateEmpty(n, n, false, Image.Format.Rgb8); float d = W.Size / (float)n;
        for (int i = 0; i < n; i++) for (int j = 0; j < n; j++)
        {
            float x = (i + 0.5f) * d, z = (j + 0.5f) * d, h = Hgt(V(x, z)), sl = 0; foreach (var o in new[] { V(30, 0), V(0, 30), V(-30, 0), V(0, -30) }) sl = Math.Max(sl, MathF.Abs(Hgt(V(x, z) + o) - h) / 30);
            var q = h < W.Water + 0.3f ? new Color(0.15f, 0.35f, 0.75f) : sl < 0.04f ? new Color(0.35f, 0.75f, 0.35f) : sl < 0.08f ? new Color(0.7f, 0.8f, 0.35f) : sl < 0.15f ? new Color(0.9f, 0.6f, 0.25f) : new Color(0.6f, 0.2f, 0.15f); q = q * Mathf.Lerp(0.75f, 1.1f, Math.Clamp(h / 120, 0, 1)); if (x % 1000 < d || z % 1000 < d) q = q.Lerp(Colors.White, 0.5f); q.A = 1; img.SetPixel(i, j, q);
        }
        foreach (var e in _c.Net.Edges.Values.OrderBy(e => e.T.Rank)) for (float s = 0; s <= e.Length; s += 3) { var p = e.C.At(s) / d; var q = e.BridgeAt(s) ? new Color(1, 0.5f, 0.9f) : e.T.Fast ? Colors.White : e.T.Rank >= 3 ? Colors.Black : new Color(0.25f, 0.25f, 0.3f); int w = e.T.Rank >= 3 ? 1 : 0; for (int a = 0; a <= w; a++) for (int b = 0; b <= w; b++) { int px = (int)p.X + a, py = (int)p.Y + b; if (px >= 0 && py >= 0 && px < n && py < n) img.SetPixel(px, py, q); } }
        return img;
    }
}