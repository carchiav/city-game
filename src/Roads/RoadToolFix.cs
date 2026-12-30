using System;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>When a road can't be built, the nearest one that can is shown in green, and a click builds that one. Only the Draw tool does this.</summary>
public sealed partial class RoadTool
{
    static readonly Color Green = new(0.55f, 0.95f, 0.6f);
    /// <summary>The road that would work instead of the one in hand: where it begins and ends, and its plan.</summary>
    (Anchor from, Anchor to, RoadPlan plan)? _fix;
    /// <summary>The road offered instead. For tests.</summary>
    public RoadPlan Offered => _fix?.plan;

    /// <summary>Called when the plan in hand is refused. Ramps have looked for another place along the highway by then (Elsewhere); a bridge that is too short gets the room it asks for.</summary>
    void FindFix()
    {
        if (Mode != RoadMode.Draw || _inking || Pair) { _fix = null; return; } if (_fix != null) { if (_c.Purse < _fix.Value.plan.Cost) _fix = null; return; }
        if (_plan is not { Ok: false } || _plan.Back <= 0 && _plan.Ahead <= 0 || _plan.Pieces.Count == 0) return; var s = _start.Value; var h = _hover; var d0 = _plan.Pieces[0].Dir(0); var d1 = _plan.Pieces[^1].Dir(_plan.Pieces[^1].Length);
        if (_plan.Back > 0) { if (s.Tied || s.Dir != null) return; s.P -= d0 * (_plan.Back + 2); } if (_plan.Ahead > 0) { if (h.Tied) return; h.P += d1 * (_plan.Ahead + 2); }
        var keep = (_start, _hover, _from, _to, _main0, _main1, _no, _up0, _up1, _even); _start = s; _hover = h; _no = null;
        for (int i = 0; i < 3; i++) { if (Path() is not { } way || _no != null) break; (_up0, _up1) = Heights(way); var p = Planner.Plan(way, T, _up0, _up1, _from, _to, null, _even); if (p.Ok) { if (_c.Purse >= p.Cost) _fix = (_start.Value, _hover, p); break; } if (p.Back > 0 && _plan.Back > 0) { s.P -= d0 * (p.Back + 4); _start = s; } else if (p.Ahead > 0 && _plan.Ahead > 0) { h.P += d1 * (p.Ahead + 4); _hover = h; } else break; }
        (_start, _hover, _from, _to, _main0, _main1, _no, _up0, _up1, _even) = keep;
    }
    /// <summary>The click takes the offer. False when there is none.</summary>
    bool TakeFix()
    {
        if (_fix is not { } f || _plan is not { Ok: false }) return false; var was = _start; _start = f.from; _hover = f.to; Replan(); if (_plan is not { Ok: true }) { _start = was; _key = ""; return false; } Build(); return true;
    }
}
