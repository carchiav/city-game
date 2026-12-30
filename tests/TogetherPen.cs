using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>--part pen: what the newer ways to build do in a city with guests. A guest moves junctions and bends roads, gives a highway one lane more on a part, takes it all back; host and the other guest have to end up with the same.</summary>
public partial class Together
{
    /// <summary>What goes on all the time while people play: every piece is compared, and sent where it differs.</summary>
    void Repair() { for (int turn = 0; turn < 2; turn++) { for (int i = 0; i < N; i++) for (int p = 0; p < City.Sync.Parts; p++) { var a = _hs.Answer(_gs[i].Question(p), out _, i + 1); if (a != null) _gs[i].FromHost(0, a); } Settle(); } }
    void Pens()
    {
        var c = _g[0]; var town = c.Net.Nodes.Values.Where(n => n.Edges.Count is 3 or 4 && City.WhyNoMove(n) == null).OrderBy(n => n.Id * 7919L % 10007).ToList(); int moved = 0; var back = new List<Vector2>(); int steps = 0; long edges = _h.Net.Edges.Values.Sum(e => (long)e.Id); double cash = _h.Money;
        foreach (var n in town) { if (moved == 6) break; if (!c.Net.Nodes.ContainsKey(n.Id)) continue; var m = c.PlanMove(n, n.P + Curve2.Unit(moved * 1.3f) * 18); if (!m.Ok || c.Purse < m.Cost || c.Move(m) != null) continue; moved++; steps++; back.Add(m.To); Settle(); Check($"junction {moved} has moved everywhere", _g.Append(_h).All(x => x.Net.NearestNode(m.To, 1) != null), $"{m.Arms.Count} roads, {m.Lost.Count} buildings, {City.Usd(m.Cost)}"); } Settle(12); GD.Print($"     {City.Sync.Compare(_hs, _gs[0]).Count(x => x.StartsWith("Zones"))} squares of plots differ before the computers compare"); Repair(); Same($"{moved} junctions moved"); Owned("moved");
        var road = c.Net.Edges.Values.Where(e => !e.T.Fast && e.Length > 120 && City.WhyNoBend(e) == null).OrderBy(e => e.Id * 7919L % 10007).ToList(); bool bent = false; foreach (var e in road) { var m = c.PlanBend(e, e.Length / 2, e.C.At(e.Length / 2) + Curve2.RightOf(e.C.Dir(e.Length / 2)) * 14); if (!m.Ok || c.Move(m) != null) continue; steps++; Settle(12); bent = true; Check("a bend is everywhere", _g.Append(_h).All(x => x.Net.Nearest(m.To, 1.5f, out _) != null)); break; } Check("a road was bent", bent); Repair(); Same("a bend");
        var fast = c.Net.Edges.Values.Where(e => e.T.Kind == RoadKind.Highway && e.Length > 260 && !e.Merge(0) && !e.Merge(1)).OrderByDescending(e => e.Length).ToList(); bool wide = false; var stage = new Node3D(); AddChild(stage); var view = new RoadView(); stage.AddChild(view); view.Init(c.Net, c.Hf); var pen = new RoadTool(c, view, stage, (_, _) => { }) { Mode = RoadMode.Lanes, Kind = RoadKind.Highway };
        foreach (var e in fast.Take(12)) { Vector2 a = e.C.At(e.Length * 0.3f), b = e.C.At(e.Length * 0.7f); int was = c.Net.Edges.Values.Count(x => x.T.Kind == RoadKind.HighwayWide); pen.Aim = e.HeightAt(e.Length / 2); pen.Hover(a, false); pen.Click(a, true); for (float s = 0.3f; s <= 0.7f; s += 0.05f) pen.Hover(e.C.At(e.Length * s), false); pen.Hover(b, false); pen.Click(b, false); if (c.Net.Edges.Values.Count(x => x.T.Kind == RoadKind.HighwayWide) == was) { pen.Exit(); continue; } steps++; wide = true; Settle(12); Check("a lane more on a part of a highway is everywhere", _g.Append(_h).All(x => x.Net.Nearest(e.C.At(e.Length / 2), 3, out _)?.T.Fwd == 4)); break; } pen.Exit(); Check("a highway got its lane", wide, $"{fast.Count} tried"); Repair(); Same("a lane on a part"); Owned("lanes");
        int undone = 0; while (undone < steps && c.CanUndo) { c.Undo(); undone++; Settle(12); } Check("the guest takes all of it back", undone == steps && _h.Net.Edges.Values.Sum(e => (long)e.Id) == edges, $"{undone} of {steps}, {_h.Money - cash:N0} left over"); Repair(); Same("taken back"); Owned("taken back"); stage.QueueFree();
    }
}
