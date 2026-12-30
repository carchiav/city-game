using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Bridges by themselves: every kind of road drawn over every kind of freeway, over a pair of them and over tracks, at several angles, on flat land and in hills: enough room below, never too steep, no junction in the middle, back down on the ground. And what the tool says when there is no room, Tab for lights, undo.</summary>
public partial class HopTest : Node3D
{
    int _bad; void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    static Vector2 Q(float x, float z) => new(4000 + x, 4000 + z);
    public override void _Ready() { try { All(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "BRIDGES GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }
    static City Hills(float high) { var c = Checks.Flat(40); for (int z = 0; z < W.HN; z++) for (int x = 0; x < W.HN; x++) { float a = x * W.HStep, b = z * W.HStep; c.Hf.H[z * W.HN + x] = 40 + high * MathF.Sin(a / 95) * MathF.Cos(b / 130) + high * 0.5f * MathF.Sin((a + b) / 60); } c.Prepare(); return c; }
    City _last; int _pens; /* lets go of the city before: hundreds of them took 30 GB, more than the computers at GitHub have */ RoadTool Pen(City c, List<string> says) { if (c != _last) { foreach (var old in GetChildren()) old.Free(); _last = c; if (++_pens % 8 == 0) GC.Collect(); } var v = new RoadView(); AddChild(v); v.Init(c.Net, c.Hf); var t = new RoadTool(c, v, this, (s, _) => says.Add(s)) { Mode = RoadMode.Straight, SnapGrid = false, SnapGuides = false, SnapAngle = false }; t.Enter(); return t; }
    static void Put(RoadTool t, Vector2 q) { t.Hover(q, false); t.Click(q, true); t.Click(q, false); }
    static void Rails(City c, Vector2 a, Vector2 b) { var p = c.RailPlanner.Plan(new List<Curve2> { Curve2.Line(a, b) }, RoadType.Of(RoadKind.Rail), 0, 0); if (p.Ok) c.BuildTrack(p); }

    /// <summary>What is wrong with a road that was drawn over others, or null.</summary>
    static string Wrong(City c, HashSet<RoadEdge> old, RoadKind k, int nodes, bool ground)
    {
        var mine = c.Net.Edges.Values.Where(e => e.T.Kind == k && !old.Contains(e)).ToList(); if (mine.Count == 0) return "nothing was built"; float least = 99, steep = 0; int over = 0; var hits = new List<(float sa, float sb)>();
        foreach (var e in mine) { for (int i = 1; i < e.Y.Length; i++) steep = Math.Max(steep, MathF.Abs(e.Y[i] - e.Y[i - 1]) / (e.Length / (e.Y.Length - 1))); foreach (var net in new[] { c.Net, c.Rail }) foreach (var x in net.Edges.Values) if (!mine.Contains(x)) { hits.Clear(); Curve2.Intersect(e.C, x.C, hits); foreach (var (sa, sb) in hits) { over++; for (float d = -x.T.Asphalt; d <= x.T.Asphalt; d += 1) { var p = x.C.Offset(sb, d); float s = e.C.Closest(p, out _); least = Math.Min(least, e.HeightAt(s) - x.HeightAt(sb)); } } } }
        if (over == 0) return "crosses nothing"; if (least < 4.55f) return $"only {least:0.0} m of room"; if (steep > RoadType.Of(k).MaxGrade * 1.035f) return $"{steep * 100:0.0}% steep"; if (c.Net.Nodes.Count != nodes + 2) return $"{c.Net.Nodes.Count - nodes} new ends instead of 2";
        foreach (var n in mine.SelectMany(e => new[] { e.A, e.B }).Where(n => n.Edges.Count == 1)) if (ground && MathF.Abs(n.Y - c.Hf.Sample(n.P.X, n.P.Y)) > 1.2f) return $"ends {n.Y - c.Hf.Sample(n.P.X, n.P.Y):0.0} m off the ground";
        foreach (var x in old) for (float s = 0; s <= x.Length; s += 4) foreach (float d in new[] { -x.T.Asphalt, 0, x.T.Asphalt }) { var p = x.C.Offset(s, d); if (!x.BridgeAt(s) && c.Hf.Sample(p.X, p.Y) > x.HeightAt(s) + 0.05f) return $"ground {c.Hf.Sample(p.X, p.Y) - x.HeightAt(s):0.0} m over the road below"; }
        return null;
    }
    void All()
    {
        var says = new List<string>(); var streets = new[] { RoadKind.Street, RoadKind.Road, RoadKind.RoadWide, RoadKind.OneWay, RoadKind.Road4, RoadKind.Avenue, RoadKind.Boulevard, RoadKind.Path, RoadKind.Ramp, RoadKind.HighwayNarrow, RoadKind.Highway, RoadKind.HighwayWide, RoadKind.Highway2 };
        foreach (bool hills in new[] { false, true }) foreach (bool level in new[] { false, true }) foreach (var below in new[] { "Highway", "Highway6", "Highway2", "pair", "ramp", "tracks" }) foreach (float deg in new[] { 90f, 60, 45 })
        {
            int ok = 0, all = 0; var bad = new List<string>(); foreach (var k in streets)
            {
                var T = RoadType.Of(k); if (below == "tracks" && !T.Fast || below == "ramp" && k == RoadKind.Ramp || level && (k is RoadKind.Path or RoadKind.Ramp)) continue; all++;
                var c = hills ? Hills(4) : Checks.Flat(40); if (below == "pair") { SimTest.Road(c, RoadKind.Highway, Q(0, -500), Q(0, 500)); SimTest.Road(c, RoadKind.Highway, Q(24, 500), Q(24, -500)); } else if (below == "tracks") Rails(c, Q(0, -500), Q(0, 500)); else SimTest.Road(c, below == "ramp" ? RoadKind.Ramp : Enum.Parse<RoadKind>(below), Q(0, -500), Q(0, 500));
                var old = c.Net.Edges.Values.ToHashSet(); int nodes = c.Net.Nodes.Count; var t = Pen(c, says); t.Kind = k; t.Even = level; var d = Curve2.Unit(Mathf.DegToRad(90 - deg)); float far = 260 + (T.Fast ? 100 : 0); says.Clear(); Put(t, Q(0, 0) - d * far); t.Hover(Q(0, 0) + d * far, false); string e = t.Shown?.Error; Put(t, Q(0, 0) + d * far); t.Exit(); string no = e ?? Wrong(c, old, k, nodes, !level); if (no == null) ok++; else bad.Add($"{k}: {no}");
            }
            Check($"over {below}, {deg:0} degrees{(hills ? ", hills" : "")}{(level ? ", level" : "")}", ok == all, $"{ok} of {all}  {string.Join("; ", bad)}");
        }
        // A freeway drawn over streets that are there already goes over them.
        { var c = Checks.Flat(40); foreach (float x in new[] { -200f, 0, 200 }) SimTest.Road(c, RoadKind.Road, Q(x, -200), Q(x, 200)); var old = c.Net.Edges.Values.ToHashSet(); int nodes = c.Net.Nodes.Count; var t = Pen(c, says); t.Kind = RoadKind.Highway; Put(t, Q(-500, 0)); Put(t, Q(500, 0)); t.Exit(); string no = Wrong(c, old, RoadKind.Highway, nodes, true); Check("a freeway goes over three streets", no == null, no ?? ""); }
        // The least room, both ways, and what it says. The start it asks for is enough.
        foreach (var k in new[] { RoadKind.Street, RoadKind.Road, RoadKind.Avenue, RoadKind.Boulevard }) foreach (bool front in new[] { true, false })
        {
            float full = 0; for (float d = 30; d < 200; d += 5) { var c = Checks.Flat(40); SimTest.Road(c, RoadKind.Highway, Q(0, -500), Q(0, 500)); var t = Pen(c, says); t.Kind = k; Put(t, Q(front ? -d : -250, 0)); t.Hover(Q(front ? 250 : d, 0), false); var p = t.Shown; if (p.Ok) { full = d; t.Exit(); break; } float more = front ? p.Back : p.Ahead; if (d is 40 or 60) { t.Exit(); t = Pen(c, says); t.Kind = k; Put(t, Q(front ? -d - more : -250, 0)); t.Hover(Q(front ? 250 : d + more, 0), false); Check($"{k}: {d} m {(front ? "before" : "behind")} the freeway it asks for {more:0} m more, and that is enough", more is > 0 and < 120 && t.Shown.Ok, $"{p.Error} -> {t.Shown.Error ?? "ok"}"); } t.Exit(); }
            Check($"{k}: how much room it needs {(front ? "before" : "behind")} the middle of the freeway", full is > 0 and < 130, $"{full} m");
        }
        {
            // Tab: lights instead, as it was before, with a warning. Then back. And undo brings everything back.
            var c = Checks.Flat(40); SimTest.Road(c, RoadKind.Highway, Q(0, -500), Q(0, 500)); int nodes = c.Net.Nodes.Count; float land = c.Hf.H.Sum(); var t = Pen(c, says); t.Kind = RoadKind.Road; Put(t, Q(-200, 0)); t.Hover(Q(200, 0), false); bool up = t.Shown.Hops.Count == 1; t.Key(Key.Tab); t.Hover(Q(200, 0), false); bool flat = t.Shown.Hops.Count == 0 && t.Shown.Stops().Count() == 1; Put(t, Q(200, 0)); Check("Tab makes a crossing with lights", up && flat && c.Net.NearestNode(Q(0, 0), 2) is { Edges.Count: 4 }); t.TakeBack(); t.Exit(); Check("undo", c.Net.Nodes.Count == nodes && MathF.Abs(c.Hf.H.Sum() - land) < 1);
            t = Pen(c, says); t.Kind = RoadKind.Road; Put(t, Q(-200, 0)); Put(t, Q(200, 0)); Check("the next road is a bridge again", c.Net.NearestNode(Q(0, 0), 2) == null); while (t.TakeBack()) { } t.Exit(); while (c.Net.Nodes.Count > nodes) c.Undo(); Check("undo of a bridge", MathF.Abs(c.Hf.H.Sum() - land) < 1);
            // Joined to streets on both sides, and to a street that ends at the freeway already.
            SimTest.Road(c, RoadKind.Road, Q(-90, -200), Q(-90, 200)); SimTest.Road(c, RoadKind.Road, Q(90, -200), Q(90, 200)); t = Pen(c, says); t.Kind = RoadKind.Road; Put(t, Q(-90, 0)); t.Hover(Q(90, 0), false); string e = t.Shown.Error; Put(t, Q(90, 0)); t.Exit(); var a = c.Net.NearestNode(Q(-90, 0), 2); Check("from street to street over the freeway", e == null && a is { Edges.Count: 3 } && MathF.Abs(a.Y - 40) < 0.3f && c.Net.Nearest(Q(0, 0), 2, out float s, x => x.T.Kind == RoadKind.Road) is { } b && b.HeightAt(s) > 44.5f, e ?? "");
        }
    }
}