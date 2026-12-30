using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Drawing along a road that is there: every kind over every other, one block and several, parts of a highway, a one-way road turned around, by hand along a bend. The same must come out as with the old "Change a road", at the price that was shown, and undo brings the old road back. New roads beside, across and on from a road stay new roads.</summary>
public partial class DrawOver : Node3D
{
    int _bad; readonly List<string> _says = new(); void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    static Vector2 Q(float x, float y = 0) => new(4000 + x, 4000 + y);
    RoadTool Pen(City c, RoadKind k) { _says.Clear(); var v = new RoadView(); AddChild(v); v.Init(c.Net, c.Hf); return new RoadTool(c, v, this, (s, _) => _says.Add(s)) { Mode = RoadMode.Draw, Kind = k }; }
    static void Tap(RoadTool t, Vector2 p) { t.Hover(p, false); t.Click(p, true); t.Click(p, false); }
    static string Mark(City c) => string.Join(" ", c.Net.Edges.Values.OrderBy(e => MathF.Round(e.C.At(e.Length / 2).X)).ThenBy(e => e.C.At(e.Length / 2).Y).Select(e => $"{e.T.Kind}:{e.C.A.X - 4000:0},{e.C.A.Y - 4000:0}>{e.C.B.X - 4000:0},{e.C.B.Y - 4000:0}"));
    static readonly RoadKind[] Streets = { RoadKind.Street, RoadKind.Road, RoadKind.Road4, RoadKind.Avenue, RoadKind.Boulevard, RoadKind.OneWay, RoadKind.OneWay3, RoadKind.Angled };
    static City Blocks(RoadKind k) { var c = Checks.Flat(20); SimTest.Road(c, k, Q(-360), Q(360)); foreach (float x in new[] { -120f, 120 }) SimTest.Road(c, RoadKind.Street, Q(x, -200), Q(x, 200)); c.Free = false; c.Money = 5e9; return c; }

    public override void _Ready()
    {
        try { Every(); Ways(); Fast(); Beside(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); }
        GD.Print(_bad == 0 ? "OVER GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit();
    }
    void Every()
    {
        int n = 0, bad = 0; string where = ""; foreach (var old in Streets) foreach (var now in Streets) if (old != now) foreach (var (x0, x1, blocks) in new[] { (-120f, 120f, 1), (-360f, 360f, 3), (-60f, 60f, 1) })
        {
            n++; var c = Blocks(old); string was = Mark(c); var t = Pen(c, now); Tap(t, Q(x0)); Tap(t, Q(x1)); double paid = 5e9 - c.Money; string got = Mark(c); int wide = c.Net.Edges.Values.Count(e => e.T.Kind == now && MathF.Abs(e.C.A.Y - e.C.B.Y) < 1); if (now == RoadKind.Street) wide = c.Net.Edges.Values.Count(e => e.T.Kind == now) - 4;
            var d = Blocks(old); var u = Pen(d, now); u.Mode = RoadMode.Upgrade; foreach (float x in new[] { -240f, 0, 240 }) if (x > x0 - 60 && x < x1 + 60 && (blocks == 3 || x == 0)) { Vector2 a = Q(x - 90), b = Q(x + 90); u.Hover(a, false); u.Click(a, true); if (RoadType.Of(now).OneWay) for (int i = 1; i <= 6; i++) u.Hover(a.Lerp(b, i / 6f), false); u.Click(b, false); }
            bool same = wide == blocks && got == Mark(d) && Math.Abs(paid - (5e9 - d.Money)) < 1; c.Undo(); bool back = Mark(c) == was && Math.Abs(c.Money - 5e9) < 1; if (!same || !back) { bad++; if (bad < 5) where += $"\n     {old} to {now} {x0}..{x1}: {wide} of {blocks} blocks, paid {paid:0} or {5e9 - d.Money:0}, back {back} {string.Join(" ", _says)}\n       {got}\n       {Mark(d)}"; }
        }
        Check($"{n} roads drawn over: as with Change a road", bad == 0, $"{bad} not{where}");
    }
    void Ways()
    {
        var c = Blocks(RoadKind.OneWay); int Right() => c.Net.Edges.Values.Count(e => e.T.OneWay && e.C.A.X < e.C.B.X - 1); var t = Pen(c, RoadKind.OneWay); Check("a one-way road runs to the right", Right() == 3); Tap(t, Q(360)); Tap(t, Q(-360)); Check("drawn from the other end it turns around", Right() == 0 && c.Net.Edges.Values.Count(e => e.T.OneWay) == 3, $"paid {5e9 - c.Money:0} {string.Join(" ", _says)}"); c.Undo(); Check("undo in one step", Right() == 3);
        t = Pen(c, RoadKind.OneWay); string was = Mark(c); Tap(t, Q(-360)); Tap(t, Q(360)); Check("the same way: nothing happens, and it says why", Mark(c) == was && _says.Count > 0, string.Join(" ", _says));
        c = Checks.Flat(20); c.Free = false; c.Money = 5e9; var bend = PathMaker.Smooth(Q(0), new Vector2(1, 0), Q(200, 200), new Vector2(0, 1)); c.BuildRoad(c.Planner.Plan(bend, RoadType.Of(RoadKind.Road), 0, 0)); was = Mark(c); t = Pen(c, RoadKind.Avenue); t.Ink = true; var pts = bend.SelectMany(k => Enumerable.Range(0, (int)(k.Length / 5) + 1).Select(i => k.At(i * 5))).ToList(); t.Hover(pts[0], false); t.Click(pts[0], true); foreach (var p in pts) t.Hover(p, false); t.Click(pts[^1], false);
        Check("by hand along a bend", c.Net.Edges.Values.All(e => e.T.Kind == RoadKind.Avenue) && c.Net.Edges.Values.Sum(e => e.Length) < 380, Mark(c) + string.Join(" ", _says)); c.Undo(); Check("undo", Mark(c) == was, Mark(c));
    }
    void Fast()
    {
        var c = Checks.Flat(20); SimTest.Road(c, RoadKind.Highway, Q(-700), Q(700)); c.Free = false; c.Money = 5e10; string was = Mark(c); var t = Pen(c, RoadKind.HighwayWide); t.SnapGrid = t.SnapGuides = false; Tap(t, Q(-300)); t.Hover(Q(200), false); Tap(t, Q(200)); var w = c.Net.Edges.Values.Where(e => e.T.Fwd == 4).ToList(); Check("a part of a highway gets wider", w.Sum(e => e.Length) is > 470 and < 530 && c.Net.Edges.Count == 3, Mark(c) + string.Join(" ", _says)); c.Undo(); Check("undo", Mark(c) == was && Math.Abs(c.Money - 5e10) < 1, Mark(c));
        c.Money = 100; t = Pen(c, RoadKind.HighwayWide); Tap(t, Q(-300)); Tap(t, Q(200)); Check("without money it stays, and says so", Mark(c) == was && _says.Contains("Not enough money"), string.Join(" ", _says));
    }
    void Beside()
    {
        var c = Blocks(RoadKind.Road); int n = c.Net.Edges.Count; var t = Pen(c, RoadKind.Avenue); Tap(t, Q(360)); Tap(t, Q(560)); Check("on from the end is a new road", c.Net.Edges.Values.Count(e => e.T.Kind == RoadKind.Avenue) == 1 && c.Net.Edges.Values.Count(e => e.T.Kind == RoadKind.Road) == 3, Mark(c)); c.Undo();
        t = Pen(c, RoadKind.Avenue); Tap(t, Q(-300, 80)); Tap(t, Q(-160, 80)); Check("beside it is a new road", c.Net.Edges.Count == n + 1, Mark(c)); c.Undo(); t = Pen(c, RoadKind.Avenue); Tap(t, Q(0)); Tap(t, Q(0, 100)); Check("away from it is a new road", c.Net.Edges.Values.Count(e => e.T.Kind == RoadKind.Avenue) == 1 && c.Net.Edges.Values.Count(e => e.T.Kind == RoadKind.Road) == 4, Mark(c));
        c = Checks.Flat(20); c.BuildRoad(c.Planner.Plan(PathMaker.Smooth(Q(0), new Vector2(1, 0), Q(300, 300), new Vector2(0, 1)), RoadType.Of(RoadKind.Road), 0, 0)); t = Pen(c, RoadKind.Avenue); float old = c.Net.Edges.Values.Sum(e => e.Length); Tap(t, Q(0)); Tap(t, Q(300, 300)); Check("a short cut across a bend is a new road", c.Net.Edges.Values.Any(e => e.T.Kind == RoadKind.Avenue) && c.Net.Edges.Values.Where(e => e.T.Kind == RoadKind.Road).Sum(e => e.Length) > old * 0.8f, Mark(c) + string.Join(" ", _says));
    }
}
