using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// The one tool for drawing roads. Click, click: a straight road, and on from its end. Press, pull and let go: the same in one go. Press at the end and pull before letting go: the road arrives in
/// that direction and bends to get there. With Shift the button draws by hand. Changing the kind of road or the tray never loses the beginning.
/// </summary>
public sealed partial class RoadTool
{
    /// <summary>The ways of drawing that lay a straight line between two clicks, and all that lay one road from here to there.</summary>
    bool Lines => Mode is RoadMode.Straight or RoadMode.Draw; public static bool Lays(RoadMode m) => m is RoadMode.Straight or RoadMode.Curve or RoadMode.Free or RoadMode.Draw;
    /// <summary>For tests: as if Shift were held.</summary>
    public bool Ink; bool ByPen => Ink || Input.IsKeyPressed(Godot.Key.Shift);
    /// <summary>The button went down at the beginning (or at the end) of a road and is still down. Where that was, and how the end is pulled since.</summary>
    bool _held, _tail; Vector2 _press; Anchor _end; Vector2? _bow;
    /// <summary>A hand is never quite still: less than this is a click.</summary>
    static float Still => Math.Clamp(Overlay.MetresPerPixel * 8, 2, 24);

    /// <summary>Where the end of the road is, while the button is held there and pulled.</summary>
    Anchor Pulled(Vector2 p)
    {
        var v = p - _press; _bow = null; var a = _end; a.Dir = null; if (v.Length() < Still || _start is not { } s) return a; var d = v.Normalized();
        // Gently to the direction of the roads around, and square into a road that it ends at.
        if (SnapAngle) foreach (var (r, strong) in Rays()) if (r.Dot(d) > (strong ? 0.985f : 0.993f)) d = r;
        if (a.Tied) { if (T.Fast || T.IsRail || Along(a, a.P - s.P, false) is { } sq && sq.Dot(d) > 0.9f) return a; }
        _bow = a.Dir = d; return a;
    }
    /// <summary>From the start to the end in one or two bends that arrive the way the end was pulled. Where that would be too tight, the closest direction that is not.</summary>
    List<Curve2> Bow(Vector2 a, Vector2 b, Vector2 want, float least)
    {
        var way = (b - a).Normalized(); var d0 = StartDir(b); if (d0 is { } x && !T.Fast && !T.IsRail && x.Dot(way) < 0.17f) d0 = null; float turn = want.AngleTo(way); bool loose = d0 == null; int n = Math.Max(1, (int)MathF.Ceiling(MathF.Abs(turn) / Mathf.DegToRad(5)));
        // From open ground it swings out to the other side first, as an even bow does, and the less so the further round it has to come.
        for (int i = 0; i <= n; i++) if (want.Rotated(turn * i / n) is var to && PathMaker.Smooth(a, loose ? way.Rotated(Swing(to.AngleTo(way))) : d0, b, to) is { Count: > 0 } l && l.TrueForAll(c => !c.IsArc || c.R >= least && MathF.Abs(c.Sweep) < 3)) return l;
        return PathMaker.Smooth(a, d0, b, null) ?? new() { Curve2.Line(a, b) };
    }

    static float Swing(float turn) { float t = MathF.Abs(turn), most = MathF.PI / 3; return MathF.Sign(turn) * (t < most ? t : Math.Max(0, 2 * most - t)); }

    /// <summary>The button goes down. True when that was all for now.</summary>
    bool PressDraw(Vector2 p)
    {
        if (Mode == RoadMode.Grid && _start == null) { _press = p; Begin(); return _held = true; } if (Mode != RoadMode.Draw) return false; _press = p; if (_start == null || ByPen) { if (_start == null) Begin(); if (ByPen) { _inking = true; _ink.Clear(); _ink.Add(_start.Value.P); } else _held = true; return true; }
        _tail = true; _end = _hover; _key = ""; return true;
    }
    /// <summary>The button comes up again: the road is built, unless it was only the first click.</summary>
    bool LiftDraw()
    {
        if (_held)
        {
            _held = false; if (Mode == RoadMode.Grid) { if (_many.Count > 0 && _raw.DistanceTo(_press) >= Still) BuildGrid(); return true; } if (_raw.DistanceTo(_press) < Still || _over == null && (_plan == null || !_plan.Ok && _plan.Length < 16)) return true; if (_over != null) { BuildOver(); return true; }
            bool ok = _plan.Ok; Build(); if (ok) { _start = null; _key = ""; Changed?.Invoke(); } return true;
        }
        if (_tail) { _tail = false; if (_over != null) BuildOver(); else if (_plan != null) Build(); _bow = null; _key = ""; return true; } return false;
    }
    void Begin() { var a = _hover; a.Elev = a.Tied ? null : Elevation; _at0 = _first = Elevation; _start = a; _bend = null; _chain.Clear(); _key = ""; Sfx.Play("click"); Changed?.Invoke(); }

    /// <summary>Another kind of road, or another way to draw: what was begun goes on when it can.</summary>
    public void Switch(RoadMode m, RoadKind k)
    {
        bool same = Lays(Mode) && Lays(m) && RoadType.Of(k).IsRail == T.IsRail && (!T.IsRail || k == Kind); if (m == Mode && k == Kind) return; Mode = m; Kind = k; if (!same) { Reset(); return; }
        _held = _tail = _inking = false; _bow = null; _ink.Clear(); if (m != RoadMode.Free) _bend = null; _key = ""; Changed?.Invoke();
    }

    // ------------------------------------------------------------ the grid

    /// <summary>How deep the blocks are for their width: 1 as deep as wide, 2 half as deep, 3 twice as deep.</summary>
    int _shape = 1; int Rows => Math.Clamp(_shape == 1 ? BlockCols : _shape == 2 ? (BlockCols + 1) / 2 : BlockCols * 2, 5, 40);
    void NextBlocks() { _shape = _shape % 3 + 1; BlockRows = Rows; }
    /// <summary>The whole grid in one go. Streets that don't fit are left out, as the preview showed.</summary>
    void BuildGrid()
    {
        var todo = _many.Where(m => m.Ok).ToList(); if (_many.Count == 0) return; if (todo.Count == 0) { _toast(_many[0].Error, 2); Sfx.Play("deny"); return; } if (_c.Purse < todo.Sum(m => m.Cost)) { _toast("Not enough money", 2); Sfx.Play("deny"); return; }
        using var hop = Bridges(); _c.BeginGroup(); int built = 0; foreach (var m in todo) { var q = _c.Planner.Plan(m.Pieces, T, 0, 0); if (q.Ok && _c.BuildRoad(q) != null) built++; }
        _c.EndGroup(); Reset(); if (built == 0) { _toast("Nothing could be built there", 2); Sfx.Play("deny"); } else Sfx.Play("road");
    }
    void DrawGrid(Overlay o)
    {
        var no = _many.Where(m => !m.Ok).ToList(); double cost = _many.Where(m => m.Ok).Sum(m => m.Cost); foreach (var m in _many) DrawPlan(o, m, m.Ok ? Blue : Red, false); var at = V(_hover.P); bool poor = _c.Purse < cost;
        o.Label(at, $"{City.Usd(cost)}    blocks {Units.Size(BlockCols * 8, BlockRows * 8)}{HousesGo(_many.Where(m => m.Ok).Sum(m => m.Demolished))}", poor ? Red : White, new Vector2(18, -30)); if (poor) o.Label(at, "Not enough money", Red, new Vector2(18, -6), 13); else if (no.Count > 0) o.Label(at, $"{no.Count} of {_many.Count} streets don't fit. {no[0].Error}", Gold, new Vector2(18, -6), 13);
    }
}
