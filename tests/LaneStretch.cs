using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>One lane more or less on a part of a road, as a player drags it: freeways of every width in the middle, at both ends, over a joint and by a click, both ways; streets by the block; another kind under "Change a road" along a part; and ramps that bring a lane of their own. After each: whether every lane leads on, whether undo brings all of it back, and whether the price shown was the price paid.</summary>
public partial class LaneStretch : Node3D
{
    int _bad; void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    static Vector2 Q(float x, float z = 0) => new(4000 + x, 4000 + z);
    public override void _Ready() { try { All(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "LANES GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }
    readonly List<string> _says = new();
    RoadTool Pen(City c) { var v = new RoadView(); AddChild(v); v.Init(c.Net, c.Hf); var t = new RoadTool(c, v, this, (s, _) => _says.Add(s)) { Mode = RoadMode.Straight, SnapGrid = false, SnapGuides = false, SnapAngle = false }; t.Enter(); _says.Clear(); return t; }
    static void Put(RoadTool t, Vector2 q) { t.Hover(q, false); t.Click(q, true); t.Click(q, false); }
    static void Pull(RoadTool t, params Vector2[] q) { t.Hover(q[0], false); t.Click(q[0], true); foreach (var p in q.Skip(1)) for (int i = 1; i <= 8; i++) { t.Hover(q[0].Lerp(p, i / 8f), false); } t.Click(q[^1], false); }
    static string Mark(City c) => $"{c.Net.Edges.Count} roads {c.Net.Nodes.Count} ends {c.Net.Edges.Values.Sum(e => e.Length):0.0} m {c.Net.Edges.Values.Sum(e => e.T.Fwd * e.Length):0} lanes ground {c.Hf.H.Sum(h => (double)h):0} {c.Buildings.Count} houses";
    static string Lanes(City c, float z = 0) { var l = new List<string>(); for (float x = -700; x <= 700; x += 10) { var e = c.Net.Nearest(Q(x, z), 1, out _); string k = e == null ? "-" : e.T.Fwd.ToString(); if (l.Count == 0 || !l[^1].EndsWith("x" + k)) l.Add($"{x:0}x{k}"); } return string.Join(" ", l); }
    static RoadKind Way(int n) => n switch { 2 => RoadKind.HighwayNarrow, 3 => RoadKind.Highway, 4 => RoadKind.HighwayWide, 5 => RoadKind.Highway5, _ => RoadKind.Highway6 };
    static float Wide(City c, float x) => c.Net.Nearest(Q(x), 2, out _, e => e.T.TakesMergeLane)?.T.Fwd ?? 0;

    /// <summary>A lane that leads nowhere, or that nobody can reach, at any junction of the freeway.</summary>
    static string Dead(City c)
    {
        foreach (var n in c.Net.Nodes.Values) { if (n.Outside || n.Legs.Length < 2) continue; for (int i = 0; i < n.Legs.Length; i++) { var l = n.Legs[i]; if (l.CanArrive) { var k = LaneRules.Of(n, i).ToList(); if (k.Count == 0 && !n.Linked(i)) continue; for (int a = 0; a < l.E.T.Fwd; a++) if (!k.Any(x => x.Lane == a)) return $"lane {a} of {l.E.T.Fwd} at {n.P - Q(0)} leads nowhere"; } } if (Parting.At(n) is { } p) { var all = Enumerable.Range(0, n.Legs.Length).Where(i => n.Legs[i].CanArrive).SelectMany(i => LaneRules.Of(n, i)).ToList(); foreach (var l in n.Legs) if (l.CanLeave && all.Count > 0) for (int a = 0; a < l.E.T.Fwd; a++) if (!all.Any(x => x.To == l.E.Id && x.Into == a)) return $"nobody gets into lane {a} of {l.E.T.Fwd} at {n.P - Q(0)}"; } }
        return null;
    }
    void All()
    {
        // The middle of a freeway, and near its ends.
        foreach (int by in new[] { 1, -1 }) for (int n = by > 0 ? 2 : 3; n <= (by > 0 ? 5 : 6); n++) foreach (var (a, b, from, to, name) in new[] { (-300f, 200f, -300f, 200f, "in the middle"), (200f, -300f, -300f, 200f, "dragged backwards"), (-680f, 100f, -700f, 100f, "from its end"), (0f, 20f, -50f, 70f, "hardly dragged at all"), (0f, 690f, 0f, 700f, "to its other end") })
        {
            var c = Checks.Flat(20); SimTest.Road(c, Way(n), Q(-700), Q(700)); string was = Mark(c); var t = Pen(c); t.Mode = RoadMode.Lanes; t.More = by; t.Enter(); c.Free = false; c.Money = 5e10; Pull(t, Q(a, 2), Q(b, 2)); string now = Lanes(c); bool ok = Wide(c, (from + to) / 2) == n + by && MathF.Abs(Edge(c, n + by).lo - from) < 25 && MathF.Abs(Edge(c, n + by).hi - to) < 25 && (from <= -700 || Wide(c, -690) == n) && (to >= 700 || Wide(c, 690) == n); string dead = Dead(c); c.Undo(); bool back = Mark(c) == was && Math.Abs(c.Money - 5e10) < 1;
            Check($"{n} to {n + by} lanes, {name}", ok && dead == null && back, $"{now}  {dead} {(back ? "" : "undo: " + Mark(c) + " instead of " + was)} {string.Join("/", _says)}"); t.Exit();
        }
        static (float lo, float hi) Edge(City c, int lanes) { var l = c.Net.Edges.Values.Where(e => e.T.Fwd == lanes).ToList(); return l.Count == 0 ? (9999, 9999) : (l.Min(e => Math.Min(e.A.P.X, e.B.P.X)) - 4000, l.Max(e => Math.Max(e.A.P.X, e.B.P.X)) - 4000); }
        {
            // A click: all of it. Then a part back again, and that part once more: no joint is left behind.
            { var d = Checks.Flat(20); SimTest.Road(d, RoadKind.Highway, Q(-700), Q(700)); var p = Pen(d); p.Mode = RoadMode.Draw; p.Kind = RoadKind.Avenue; p.Aim = 20; foreach (var q in new[] { Q(0, -300), Q(0, 300) }) { p.Hover(q, false); p.Click(q, true); p.Click(q, false); } p.Exit(); p.Mode = RoadMode.Lanes; var over = d.Net.Nearest(Q(0, 60), 3, out _); p.Aim = 28; p.Hover(Q(-200), false); p.Aim = 20; p.Hover(Q(-200), false); p.Click(Q(-200), true); for (int x = -190; x <= 200; x += 10) { p.Aim = Math.Abs(x) < 14 ? 28 : 20; p.Hover(Q(x), false); } p.Click(Q(200), false); Check("dragged along under a bridge: only the highway gets a lane", d.Net.Edges.Values.All(e => (e.T.Kind is RoadKind.Avenue or RoadKind.Highway or RoadKind.HighwayWide)) && Wide(d, -150) == 4 && Wide(d, 150) == 4 && Wide(d, 500) == 3, $"{Lanes(d)}, bridge {over?.T.Name}"); p.Mode = RoadMode.Lanes; p.Aim = 28; p.Hover(Q(0), false); p.Click(Q(0), true); p.Aim = 20; for (int x = 20; x <= 220; x += 10) p.Hover(Q(400 + x), false); p.Click(Q(620), false); Check("begun on the bridge, dragged on below: the highway", Wide(d, 520) == 4 && d.Net.Edges.Values.All(e => e.T.Kind is RoadKind.Avenue or RoadKind.Highway or RoadKind.HighwayWide or RoadKind.Highway5), Lanes(d)); }
            var c = Checks.Flat(20); SimTest.Road(c, RoadKind.HighwayWide, Q(-700), Q(700)); var t = Pen(c); t.Mode = RoadMode.Lanes; Put(t, Q(0)); Check("a click changes the whole stretch", c.Net.Edges.Values.All(e => e.T.Fwd == 5), Lanes(c)); t.Key(Key.Tab); Pull(t, Q(-200), Q(200)); Check("Tab takes one away again, only there", Wide(c, 0) == 4 && Wide(c, 500) == 5 && c.Net.Edges.Count == 3, Lanes(c)); t.Key(Key.Tab); t.Key(Key.Tab); /* past the merge lanes */ Put(t, Q(0)); Check("and back: the same all along", c.Net.Edges.Values.All(e => e.T.Fwd == 5), $"{c.Net.Edges.Count} pieces {Lanes(c)}");
            // Over a joint where nothing changes, and the price that was shown.
            c = Checks.Flat(20); SimTest.Road(c, RoadKind.Highway, Q(-700), Q(0)); SimTest.Road(c, RoadKind.Highway, Q(0), Q(700, 120)); c.Free = false; c.Money = 5e10; t = Pen(c); t.Mode = RoadMode.Lanes; t.More = 1; Pull(t, Q(-300), Q(0), Q(300, 51)); Check("over a bend made of two pieces", Wide(c, -100) == 4 && c.Net.Nearest(Q(200, 34), 3, out _)?.T.Fwd == 4 && Wide(c, -600) == 3 && Dead(c) == null, $"{Lanes(c)} {Dead(c)} paid ${5e10 - c.Money:N0}");
            c.Money = 100; t.More = 1; string was = Mark(c); Pull(t, Q(-650), Q(-450)); Check("without money nothing happens, and it says so", Mark(c) == was && _says.Contains("Not enough money")); t.Exit();
            // Another kind under Change a road, only along the part.
            c = Checks.Flat(20); SimTest.Road(c, RoadKind.Highway, Q(-700), Q(700)); t = Pen(c); t.Kind = RoadKind.Highway6; t.Mode = RoadMode.Upgrade; Pull(t, Q(-300), Q(200)); Check("Change a road with 6 lanes along a part", Wide(c, 0) == 6 && Wide(c, 600) == 3 && Wide(c, -600) == 3 && Dead(c) == null, Lanes(c)); Pull(t, Q(200), Q(-300)); Check("dragged against the traffic it still turns the road around", c.Net.Nearest(Q(0), 2, out _).C.Dir(0).X < 0, Lanes(c)); t.Exit();
        }
        // Streets: block by block, up and down, with the houses in the way.
        foreach (var k in new[] { RoadKind.Street, RoadKind.Road, RoadKind.RoadWide, RoadKind.Road4, RoadKind.Road4Wide, RoadKind.Avenue, RoadKind.AvenueWide, RoadKind.Boulevard, RoadKind.OneWay, RoadKind.Highway2, RoadKind.Highway1 }) foreach (int by in new[] { 1, -1 })
        {
            if (LaneSteps.Of(k, by) is not { } want) continue; var c = Checks.Flat(20); SimTest.Road(c, k, Q(-300), Q(300)); foreach (float x in new[] { -100f, 100 }) SimTest.Road(c, RoadKind.Street, Q(x, -200), Q(x, 200)); string was = Mark(c); var t = Pen(c); t.Mode = RoadMode.Lanes; t.More = by; Put(t, Q(0)); bool one = c.Net.Nearest(Q(0), 2, out _).T.Kind == want && c.Net.Nearest(Q(-200), 2, out _).T.Kind == k; string said = string.Join("/", _says); Pull(t, Q(-200), Q(0)); bool more = c.Net.Nearest(Q(-200), 2, out _).T.Kind == want; while (c.LastStep != null && Mark(c) != was) c.Undo(); t.Exit();
            Check($"{k} to {want}", one && Mark(c) == was && RoadType.Of(want).Fwd == RoadType.Of(k).Fwd + by, $"{more} {said}");
        }
        // Ramps with a lane of their own: one joins, the next leaves, for every width.
        for (int n = 2; n <= 5; n++)
        {
            var c = Checks.Flat(20); SimTest.Road(c, Way(n), Q(-700), Q(700)); var t = Pen(c); t.Kind = RoadKind.Ramp; t.NewLane = false; Put(t, Q(300)); Put(t, Q(560, 150)); t.Cancel(); string was = Mark(c); c.Free = false; c.Money = 5e10; Put(t, Q(-560, 150)); t.Hover(Q(-300), false); t.Key(Key.Tab); t.Hover(Q(-300), false); bool on = t.NewLane; Put(t, Q(-300)); string said = string.Join("/", _says), dead = Dead(c); var at = c.Net.NearestNode(Q(-300), 3); bool tie = at != null && Parting.At(at) is { Even: true } p && new[] { p.Left, p.Right }.First(e => e.T.IsRamp) is var r && MathF.Abs(MathF.Abs(r.C.B.Y - 4000) - (RoadType.Of(Way(n + 1)).Asphalt - RoadType.Of(RoadKind.Ramp).Asphalt)) < 0.5f;
            Check($"a ramp makes {n + 1} lanes out of {n}, up to the next exit, and comes in on the new one", on && Wide(c, 0) == n + 1 && Wide(c, -600) == n && Wide(c, 600) == n && tie && dead == null, $"{Lanes(c)} {dead} {said}   ${5e10 - c.Money:N0}"); t.TakeBack(); c.Undo(); Check("   one undo takes both away", Mark(c) == was && c.Money == 5e10, Mark(c)); t.Exit();
            // An exit that gets a lane up to it: nothing before it but the edge of the land or the end of the road.
            c = Checks.Flat(20); SimTest.Road(c, Way(n), Q(-700), Q(700)); t = Pen(c); t.Kind = RoadKind.Ramp; t.NewLane = true; Put(t, Q(200)); Put(t, Q(460, 150)); Check($"an exit gets a lane that leads up to it, {n} and 1", Wide(c, 0) == n + 1 && Wide(c, 600) == n && Dead(c) == null, $"{Lanes(c)} {Dead(c)} {string.Join("/", _says)}"); t.Exit();
        }
        {
            // Two ramps that join one after the other: the lane of the first ends before the second.
            var c = Checks.Flat(20); SimTest.Road(c, RoadKind.Highway, Q(-700), Q(700)); var t = Pen(c); t.Kind = RoadKind.Ramp; Put(t, Q(40, 150)); Put(t, Q(300)); t.NewLane = true; Put(t, Q(-660, 150)); Put(t, Q(-400)); Check("in front of another onramp the lane ends in time", Wide(c, -300) == 4 && Wide(c, 250) == 3 && Dead(c) == null, $"{Lanes(c)} {Dead(c)}"); t.Exit();
        }
    }
}
