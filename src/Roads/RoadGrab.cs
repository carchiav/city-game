using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>The road half of the Move tool: take hold of a junction, the end of a road or any spot in between, and drag it. The roads that hang on it come along (Core/Moving.cs).</summary>
public sealed class RoadGrab
{
    readonly City _c; readonly RoadView _view; readonly Node3D _root; readonly Action<string, int> _toast; readonly Func<float?> _aim;
    RoadNode _node; RoadEdge _edge; float _s; Vector2 _p, _press; string _why, _key = ""; bool _on, _held, _down; RoadMove _plan; readonly List<Node3D> _ghosts = new(); readonly List<(Vector2 a, Vector2 b)> _lines = new();
    static readonly Color Blue = new(0.45f, 0.80f, 1f), Red = new(1f, 0.42f, 0.34f), Gold = new(1f, 0.86f, 0.35f), White = new(1, 1, 1, 0.9f);
    public RoadGrab(City c, RoadView v, Node3D root, Action<string, int> toast, Func<float?> aim) { _c = c; _view = v; _root = root; _toast = toast; _aim = aim; }

    /// <summary>Whether a piece of road is in hand, and whether one is under the pointer.</summary>
    public bool Held => _held; public bool Over => _node != null || _edge != null; /// <summary>The road as it would be. For tests.</summary>
    public RoadMove Shown => _plan;
    public string Hint => _held ? "Let go or click to build it there.  Right-click  put it back" : "Hold and drag to move it";
    static float Still => Math.Clamp(Overlay.MetresPerPixel * 8, 2, 24);

    public void Hide() { if (!_held) { _node = null; _edge = null; } _on = false; }
    public void Drop() { _held = _down = false; _plan = null; _node = null; _edge = null; _key = ""; _lines.Clear(); Clear(); }
    void Clear() { foreach (var g in _ghosts) g.QueueFree(); _ghosts.Clear(); }

    public void Hover(Vector2 p)
    {
        _p = p; _on = true; if (_held) { if (_node != null ? !_c.Net.Nodes.ContainsKey(_node.Id) : !_c.Net.Edges.ContainsKey(_edge.Id)) { Drop(); return; } Plan(); return; }
        float reach = Math.Clamp(Overlay.MetresPerPixel * 16, 7, 26); var aim = _aim(); _edge = _c.RoadAt(p, 3, aim, out _s) ?? _c.RoadAt(p, reach, aim, out _s); _node = _edge == null ? null : new[] { _edge.A, _edge.B }.Where(n => n.P.DistanceTo(p) < Math.Max(reach, _edge.T.Half + 2) && (n.Edges.Count != 2 || n.Shape != JunctionShape.Through)).OrderBy(n => n.P.DistanceTo(p)).FirstOrDefault();
        if (_node != null) _edge = null; _why = _node != null ? City.WhyNoMove(_node) : _edge != null ? City.WhyNoBend(_edge) : null;
    }
    void Plan()
    {
        var to = _node != null ? _c.MoveSnap(_node, _p, Math.Clamp(Overlay.MetresPerPixel * 12, 3, 12), _lines) : _p; string key = $"{to.X:0.0},{to.Y:0.0},{_c.Net.Version},{(int)(_c.Money / 100)}"; if (key == _key) return; _key = key; Clear(); if (to.DistanceTo(From) < Still) { _plan = null; return; }
        _plan = _node != null ? _c.PlanMove(_node, to) : _c.PlanBend(_edge, _s, to); if (_plan.No == null && _c.Purse < _plan.Cost) _plan.No = "Not enough money"; var col = _plan.Ok ? new Color(0.30f, 0.68f, 1f, 0.72f) : new Color(1f, 0.25f, 0.18f, 0.72f); foreach (var a in _plan.Arms) if (a.Plan is { Y: not null } pl && RoadTool.GhostOf(pl, col, _view, _root) is { } g) _ghosts.Add(g);
    }
    Vector2 From => _node?.P ?? _edge.C.At(_s);

    public void Click(Vector2 p, bool pressed)
    {
        if (pressed)
        {
            if (_held) { Build(); return; } if (!Over) return; if (_why != null) { _toast(_why, 2); Sfx.Play("deny"); return; } _held = _down = true; _press = p; _key = ""; Sfx.Play("click"); return;
        }
        // Let go where it was taken: it stays in hand until the next click.
        if (_down) { _down = false; if (_held && _p.DistanceTo(_press) >= Still && _plan != null) { bool ok = _plan.Ok; Build(); if (!ok) Drop(); } }
    }
    void Build()
    {
        if (_plan == null) return; if ((_plan.No ?? _c.Move(_plan)) is { } no) { _toast(no, 2); Sfx.Play("deny"); return; } Sfx.Play("road"); Drop();
    }
    public void DrawOverlay(Overlay o)
    {
        if (!_on && !_held) return; Vector3 V(Vector2 q, float up = 0.6f) => new(q.X, Math.Max(_c.Hf.Sample(q.X, q.Y), 0) + up, q.Y); foreach (var (a, b) in _lines) if (_held) o.Line3(V(a), V(b), new Color(Gold, 0.75f), 1.5f, true);
        if (!_held)
        {
            // Every place near the pointer that can be taken hold of.
            foreach (var n in _c.Net.EdgesIn(new Rect2(_p, Vector2.Zero).Grow(180)).SelectMany(e => new[] { e.A, e.B }).Distinct()) if (n != _node && n.Shape != JunctionShape.Through && n.P.DistanceTo(_p) < 200 && City.WhyNoMove(n) == null) o.Dot(n.Pos + Vector3.Up * 0.8f, 4, new Color(White, 0.6f), new Color(0, 0, 0, 0.5f), 1);
            if (!Over) return; var at = _node != null ? _node.Pos + Vector3.Up * 0.6f : _edge.Pos(_s) + Vector3.Up * 0.6f; o.Ring(at, _node != null ? 6 : 4, _why == null ? Gold : Red, 2.5f); if (_why != null) o.Label(at, _why, Red, new Vector2(18, -26)); return;
        }
        if (_plan == null) { o.Ring(V(_p), 5, Blue, 2.2f); return; } var top = V(_plan.To, 3); o.Ring(V(_plan.To), 5, _plan.Ok ? Blue : Red, 2.2f); o.Label(top, _plan.Ok ? $"{City.Usd(_plan.Cost)}{(_plan.Lost.Count == 0 ? "" : _plan.Lost.Count == 1 ? "    1 building goes" : $"    {_plan.Lost.Count} buildings go")}" : _plan.No, _plan.Ok ? White : Red, new Vector2(18, -30));
    }
}
