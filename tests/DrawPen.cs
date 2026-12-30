using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// The Draw tool as a hand uses it: clicks, pulls, a pull at the end, ink with Shift, another kind of road on the way, Tab with a ramp and with lanes. The end has to point where it was pulled, no bend may be tighter
/// than the road allows, and undo has to leave what was there before.
/// </summary>
public partial class DrawPen : Node3D
{
    int _bad; readonly List<string> _says = new(); void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    static Vector2 Q(float x, float y = 0) => new(4000 + x, 4000 + y);
    RoadTool Pen(City c) { _says.Clear(); var v = new RoadView(); AddChild(v); v.Init(c.Net, c.Hf); var t = new RoadTool(c, v, this, (s, _) => _says.Add(s)) { Mode = RoadMode.Draw }; t.SnapGrid = t.SnapGuides = false; return t; }
    static void Down(RoadTool t, Vector2 p) { t.Hover(p, false); t.Click(p, true); } static void Up(RoadTool t, Vector2 p) { t.Hover(p, false); t.Click(p, false); } static void Tap(RoadTool t, Vector2 p) { Down(t, p); t.Click(p, false); }
    static void Pull(RoadTool t, Vector2 a, Vector2 b) { Down(t, a); for (int i = 1; i <= 6; i++) t.Hover(a.Lerp(b, i / 6f), false); Up(t, b); }
    static string Mark(City c) => string.Join(" ", c.Net.Edges.Values.OrderBy(e => e.C.At(e.Length / 2).X).ThenBy(e => e.C.At(e.Length / 2).Y).Select(e => $"{e.T.Kind}:{e.C.A.X:0.0},{e.C.A.Y:0.0}>{e.C.B.X:0.0},{e.C.B.Y:0.0}"));
    static float Off(Vector2 a, Vector2 b) => MathF.Abs(a.AngleTo(b)) * 180 / MathF.PI;
    /// <summary>Which way the road runs where it ends at a point.</summary>
    static Vector2? EndAt(City c, Vector2 p) { var n = c.Net.NearestNode(p, 3, x => x.Edges.Count > 0); return n == null ? null : -n.AnyLegs[0].Dir(0); }

    public override void _Ready()
    {
        try { Clicks(); Alts(); Pulls(); Bends(); Kinds(); Tabs(); Inks(); Offers(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); }
        GD.Print(_bad == 0 ? "DRAW GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit();
    }
    void Clicks()
    {
        var c = Checks.Flat(20); var t = Pen(c); Tap(t, Q(0)); Tap(t, Q(160)); Check("two clicks: a straight road", c.Net.Edges.Count == 1 && c.Net.Edges.Values.First().Length is > 159 and < 161, Mark(c)); Tap(t, Q(320)); Check("and on from its end", c.Net.Edges.Values.Sum(e => e.Length) is > 319 and < 321, Mark(c));
        c.Undo(); Check("undo takes one piece", c.Net.Edges.Values.Sum(e => e.Length) is > 159 and < 161, Mark(c)); c.Undo(); Check("undo, all gone", c.Net.Edges.Count == 0, Mark(c));
        t = Pen(c); Tap(t, Q(0)); Tap(t, Q(160)); t.Cancel(); Tap(t, Q(80)); Tap(t, Q(80, 120)); Check("a side street", c.Net.Edges.Count == 3 && c.Net.Nodes.Values.Any(n => n.Edges.Count == 3), Mark(c));
        t = Pen(c); Tap(t, Q(0, 200)); Tap(t, Q(3, 200)); int n0 = c.Net.Edges.Count; Check("two clicks at one spot build nothing", n0 == 3, string.Join(" ", _says));
    }
    void Pulls()
    {
        var c = Checks.Flat(20); var t = Pen(c); Pull(t, Q(0), Q(160)); Check("one pull: the same road", c.Net.Edges.Count == 1 && c.Net.Edges.Values.First().Length is > 159 and < 161, Mark(c)); string was = Mark(c); Tap(t, Q(300, 300)); Check("after a pull the road is done", Mark(c) == was, Mark(c)); t.Cancel();
        Pull(t, Q(160), Q(160, 200)); Check("a pull from its end", c.Net.Edges.Count >= 2, Mark(c)); c.Undo(); Check("undo", Mark(c) == was, Mark(c)); Down(t, Q(50, 100)); t.Hover(Q(120, 100), false); t.Cancel(); t.Click(Q(120, 100), false); Check("right-click in a pull builds nothing", Mark(c) == was, Mark(c));
        Pull(t, Q(400, 400), Q(401, 400)); Check("a shaking hand is a click", Mark(c) == was && t.Shown == null, Mark(c)); Tap(t, Q(520, 400)); Check("that began a road", c.Net.Edges.Count == 2, Mark(c));
    }
    void Bends()
    {
        int n = 0, bad = 0, tight = 0; float worst = 0; string where = "";
        foreach (var k in new[] { RoadKind.Street, RoadKind.Road, RoadKind.Avenue, RoadKind.Highway, RoadKind.Ramp }) foreach (float turn in new[] { -110f, -60, -25, 25, 45, 90, 120 }) foreach (float len in new[] { 180f, 400 })
        {
            var c = Checks.Flat(20); var t = Pen(c); t.Kind = k; t.SnapAngle = false; Tap(t, Q(0)); var want = Curve2.Unit(turn * MathF.PI / 180); Pull(t, Q(len), Q(len) + want * 60); n++; if (EndAt(c, Q(len)) is not { } end) { if (len > 200) { bad++; where += $" {k} {turn} {len}: {string.Join(" ", _says)}"; } continue; }
            float off = Off(end, want); if (off > 1) { bool far = len > 300; if (far) { bad++; where += $" {k} {turn}°/{len}: {off:0}° off"; } else tight++; } worst = Math.Max(worst, off <= 1 ? off : 0); float least = Math.Max(RoadType.Of(k).Half + 4, RoadType.Of(k).MinRadius); if (c.Net.Edges.Values.Any(e => e.C.IsArc && e.C.R < least - 0.1f)) { bad++; where += $" {k} {turn}: too tight"; } c.Undo(); if (c.Net.Edges.Count > 0) { bad++; where += $" {k} {turn}: undo"; }
        }
        Check($"{n} pulls at the end: it points where it was pulled", bad == 0, $"off by {worst:0.00}° at most, {tight} short ones came as close as the road allows{where}");
        var d = Checks.Flat(20); SimTest.Road(d, RoadKind.Road, Q(300, -300), Q(300, 300)); var p = Pen(d); Tap(p, Q(0)); Down(p, Q(300)); p.Hover(Q(306), false); p.Click(Q(306), false); Check("a click at a road joins it square", d.Net.Nodes.Values.Any(x => x.Edges.Count == 3), Mark(d));
        p = Pen(d); Tap(p, Q(0, 150)); Pull(p, Q(300, 150), Q(320, 190)); Check("pulled into a road it joins it too", d.Net.Nodes.Values.Count(x => x.Edges.Count == 3) == 2, Mark(d));
        d = Checks.Flat(20); p = Pen(d); Tap(p, Q(0)); Tap(p, Q(150)); Pull(p, Q(300, 100), Q(300, 160)); Check("a bend goes on in line with the road before", d.Net.Nodes.Values.All(x => x.Edges.Count != 2 || Off(-x.AnyLegs[0].Dir(0), x.AnyLegs[1].Dir(0)) < 1.5f), Mark(d));
    }
    void Kinds()
    {
        var c = Checks.Flat(20); var t = Pen(c); Tap(t, Q(0)); t.Switch(RoadMode.Draw, RoadKind.Avenue); t.Hover(Q(200), false); Check("another kind keeps the start", t.Shown is { Ok: true, Length: > 199 } s && s.Type.Kind == RoadKind.Avenue); Tap(t, Q(200)); t.Switch(RoadMode.Draw, RoadKind.Road); Tap(t, Q(360)); Check("and goes on from the end", c.Net.Edges.Values.Select(e => e.T.Kind).ToHashSet().SetEquals(new[] { RoadKind.Road, RoadKind.Avenue }), Mark(c));
        t.Switch(RoadMode.Grid, RoadKind.Road); t.Switch(RoadMode.Draw, RoadKind.Road); t.Hover(Q(360, 200), false); Check("the grid begins anew", t.Shown == null);
    }
    /// <summary>With Alt held nothing snaps, and it snaps again when it is let go.</summary>
    void Alts()
    {
        var c = Checks.Flat(20); SimTest.Road(c, RoadKind.Road, Q(-200, 200), Q(200, 200)); var t = Pen(c); t.Kind = RoadKind.Road; Tap(t, Q(0)); void Alt(bool on) { Input.ParseInputEvent(new InputEventKey { Keycode = Key.Alt, PhysicalKeycode = Key.Alt, Pressed = on }); Input.FlushBufferedEvents(); }
        float End(float y) { t.Hover(Q(120, y - 0.01f), false); t.Hover(Q(120, y), false); return t.Shown is { } p ? p.Pieces[^1].B.Y - Q(0).Y : float.NaN; } float with = End(4); Alt(true); float free = End(4); Alt(false); float again = End(4); Check("Alt: nothing snaps while it is held", MathF.Abs(with) < 0.01f && MathF.Abs(free - 4) < 0.01f && MathF.Abs(again) < 0.01f, $"{with:0.00} {free:0.00} {again:0.00}"); t.Exit();
    }
    void Tabs()
    {
        var c = Checks.Flat(20); SimTest.Road(c, RoadKind.Highway, Q(-900), Q(900)); string was = Mark(c); float Merge() => c.Net.Edges.Values.Where(e => e.Merge(0) || e.Merge(1)).Sum(e => e.Length); int Most() => c.Net.Edges.Values.Max(e => e.T.Fwd);
        void Ramp(int tabs) { var t = Pen(c); t.Kind = RoadKind.Ramp; Tap(t, Q(-300, 160)); t.Hover(Q(0), false); for (int i = 0; i < tabs; i++) { t.Key(Key.Tab); t.Hover(Q(0), false); } Tap(t, Q(0)); }
        Ramp(0); Check("a ramp comes without anything", Merge() == 0 && Most() == 3 && c.Net.Edges.Values.Any(e => e.T.IsRamp), string.Join(" ", _says)); c.Undo(); Ramp(1); Check("Tab: with a lane of its own", Merge() == 0 && Most() == 4, string.Join(" ", _says)); c.Undo(); Check("undo in one step", Mark(c) == was, Mark(c));
        Ramp(2); Check("Tab twice: without again", Merge() == 0 && Most() == 3);
        var l = Pen(c); l.Mode = RoadMode.Lanes; l.Key(Key.Tab); l.Key(Key.Tab); Tap(l, Q(6)); Check("the Lanes tool gives an old ramp a merge lane", Merge() > 150, $"{Merge():0} m {string.Join(" ", _says)}"); Tap(l, Q(6)); Check("and takes it away again", Merge() == 0, $"{Merge():0} m {string.Join(" ", _says)}");
        l.Key(Key.Tab); Check("then Tab adds lanes again, and no merge lane stays in hand", l.More == 1 && l.MergeSize == 0); var e2 = Pen(c); e2.Kind = RoadKind.Ramp; Tap(e2, Q(420)); Tap(e2, Q(700, 160)); l.Key(Key.Tab); l.Key(Key.Tab); Tap(l, Q(210)); Check("between two ramps it runs all the way", Merge() > 400, $"{Merge():0} m {string.Join(" ", _says)}"); c.Undo(); Check("undo in one step", Merge() == 0, $"{Merge():0} m");
    }
    void Offers()
    {
        var c = Checks.Flat(20); SimTest.Road(c, RoadKind.Highway, Q(0, -600), Q(0, 600)); var t = Pen(c); Tap(t, Q(-30)); t.Hover(Q(200), false); Check("too close to climb: a green one is offered", t.Shown is { Ok: false } && t.Offered is { Ok: true }, $"{t.Shown?.Error}"); var p = t.Offered; Tap(t, Q(200)); Check("a click builds it", c.Net.Edges.Values.Any(e => !e.T.Fast && e.Bridge.Any(b => b) && MathF.Abs(e.Length - p.Length) < 1), Mark(c)); c.Undo(); Check("undo", c.Net.Edges.Count == 1, Mark(c));
        t = Pen(c); Tap(t, Q(-200)); t.Hover(Q(24), false); Check("too short behind it: the same", t.Shown is { Ok: false } && t.Offered is { Ok: true }, $"{t.Shown?.Error}"); t.Cancel(); t = Pen(c); t.Kind = RoadKind.Ramp; Tap(t, Q(160, 300)); t.Hover(Q(0, -20), false); Check("a ramp against the traffic is turned around", t.Shown is { Ok: false } && t.Offered is { Ok: true }, $"{t.Shown?.Error}"); Tap(t, Q(0, -20)); Check("a click builds it", c.Net.Edges.Values.Any(e => e.T.IsRamp), Mark(c) + string.Join(" ", _says));
    }
    void Inks()
    {
        var c = Checks.Flat(20); var t = Pen(c); t.Ink = true; Down(t, Q(0)); for (int i = 1; i <= 60; i++) t.Hover(Q(i * 5, 40 * MathF.Sin(i / 12f)), false); Up(t, Q(300, 40 * MathF.Sin(5))); Check("with Shift the hand draws", c.Net.Edges.Values.Sum(e => e.Length) > 290 && c.Net.Edges.Values.Any(e => e.C.IsArc), $"{c.Net.Edges.Count} pieces, {c.Net.Edges.Values.Sum(e => e.Length):0} m"); c.Undo(); Check("undo in one step", c.Net.Edges.Count == 0, Mark(c));
    }
}
