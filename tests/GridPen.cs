using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>The grid: two clicks or one pull, blocks of every shape, streets that don't fit left out and counted, over a highway and on from an old grid. The price shown is the price paid, and undo takes all of it back.</summary>
public partial class GridPen : Node3D
{
    int _bad; readonly List<string> _says = new(); void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    static Vector2 Q(float x, float y = 0) => new(4000 + x, 4000 + y);
    RoadTool Pen(City c) { _says.Clear(); var v = new RoadView(); AddChild(v); v.Init(c.Net, c.Hf); return new RoadTool(c, v, this, (s, _) => _says.Add(s)) { Mode = RoadMode.Grid, Kind = RoadKind.Street }; }
    static void Tap(RoadTool t, Vector2 p) { t.Hover(p, false); t.Click(p, true); t.Click(p, false); }
    static string Sum(City c) => $"{c.Net.Edges.Count} roads, {c.Net.Nodes.Values.Count(n => n.Edges.Count == 4)} crossings, {c.Net.Edges.Values.Sum(e => e.Length):0} m, ground {c.Hf.H.Sum(h => (double)h):0}";
    public override void _Ready()
    {
        try
        {
            var c = Checks.Flat(20); c.Free = false; c.Money = 5e8; string was = Sum(c); var t = Pen(c); Tap(t, Q(0)); Tap(t, Q(336, 336)); string two = Sum(c); Check("two clicks: 3 by 3 blocks", c.Net.Nodes.Values.Count(n => n.Edges.Count == 4) == 4, two); double paid = 5e8 - c.Money; c.Undo(); Check("undo in one step, money too", Sum(c) == was && Math.Abs(c.Money - 5e8) < 1, Sum(c));
            t = Pen(c); t.Hover(Q(0), false); t.Click(Q(0), true); for (int i = 1; i <= 6; i++) t.Hover(Q(56 * i, 56 * i), false); t.Click(Q(336, 336), false); Check("one pull: the same", Sum(c) == two && Math.Abs(5e8 - c.Money - paid) < 1, Sum(c)); c.Undo();
            foreach (var (tabs, w, h) in new[] { (0, 112, 112), (1, 112, 56), (2, 112, 224), (3, 112, 112) }) { t = Pen(c); for (int i = 0; i < tabs; i++) t.Key(Key.Tab); Tap(t, Q(0)); Tap(t, Q(448, 448)); int want = (448 / w - 1) * (448 / h - 1), has = c.Net.Nodes.Values.Count(n => n.Edges.Count == 4); Check($"Tab {tabs} times: blocks {w} by {h} m", has == want, $"{has} crossings of {want}"); c.Undo(); }
            c = Checks.Flat(20); SimTest.Road(c, RoadKind.Highway, Q(170, -600), Q(170, 900)); c.Free = false; c.Money = 5e8; was = Sum(c); t = Pen(c); Tap(t, Q(0)); Tap(t, Q(336, 336)); var hw = c.Net.Edges.Values.Where(e => e.T.Fast).ToList(); Check("over a highway: no street stops it", hw.Count == 1, $"{hw.Count} pieces of highway, {c.Net.Edges.Values.Count(e => e.Bridge.Any(b => b))} bridges, {Sum(c)} {string.Join(" ", _says)}"); c.Undo(); Check("undo in one step", Sum(c) == was, Sum(c));
            c = Checks.Flat(20); t = Pen(c); Tap(t, Q(0)); Tap(t, Q(224, 224)); int n0 = c.Net.Nodes.Values.Count(n => n.Edges.Count == 4); t = Pen(c); Tap(t, Q(224)); Tap(t, Q(448, 224)); Check("on from an old grid", c.Net.Nodes.Values.Count(n => n.Edges.Count == 4) > n0, Sum(c));
            c = Checks.Flat(20); c.Free = false; c.Money = 1000; t = Pen(c); Tap(t, Q(0)); Tap(t, Q(336, 336)); Check("without money nothing is built, and it says so", c.Net.Edges.Count == 0 && _says.Contains("Not enough money"), string.Join(" ", _says));
        }
        catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); }
        GD.Print(_bad == 0 ? "GRID GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit();
    }
}
