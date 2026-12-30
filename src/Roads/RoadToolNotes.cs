using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>What the road tool says about a road besides its price: what it goes over, whom it stops, and whatever others have to say about it.</summary>
public sealed partial class RoadTool
{
    /// <summary>One line about what this road would do to the traffic. Null when nobody has one.</summary>
    public Func<RoadPlan, string> Forecast;
    /// <summary>The road in hand crosses freeways at the same height, with lights, instead of going over them (Tab).</summary>
    bool _meet, _couldMeet;
    /// <summary>Whether Tab chooses between a bridge and lights right now: where a street and a highway cross.</summary>
    bool CanMeet => Mode != RoadMode.Curve && _plan != null && !T.IsRamp && !T.IsPath && !T.IsRail && (_meet || _plan.Hops.Any(h => !h.e.T.IsRail && !(T.Fast && h.e.T.Fast)));
    /// <summary>While this is held, roads that are planned go over freeways by themselves.</summary>
    readonly struct Hopping : IDisposable { readonly RoadPlanner _p; public Hopping(RoadPlanner p, bool on) { _p = p; p.Hop = on; } public void Dispose() => _p.Hop = false; }
    Hopping Bridges() => new(Planner, !_meet && !T.IsSubway && !OnRoads && Mode != RoadMode.Roundabout);

    /// <summary>What it takes to turn a road into the chosen kind, worked out once for each road until something changes.</summary>
    (string no, double cost, int lost) Price(RoadEdge e, bool flip)
    {
        if (_priced != (Kind, _c.Net.Version, _c.Buildings.Count)) { _priced = (Kind, _c.Net.Version, _c.Buildings.Count); _prices.Clear(); } if (!_prices.TryGetValue((e.Id, flip), out var p)) { string no = _c.WhyNoUpgrade(e, T, flip, out double cost, out int lost); _prices[(e.Id, flip)] = p = (e.T == T && !flip ? null : no, cost, lost); }
        return p.no == null && _c.Purse < p.cost ? ("Not enough money", p.cost, p.lost) : p;
    }
    readonly Dictionary<(int, bool), (string no, double cost, int lost)> _prices = new(); (RoadKind, int, int) _priced;

    static string Names(IEnumerable<string> l) { var n = l.Distinct().ToList(); return n.Count == 0 ? "" : n.Count == 1 ? n[0] : n.Count == 2 ? $"{n[0]} and {n[1]}" : $"{n[0]} and {n.Count - 1} more"; }
    static string BridgeOf(RoadPlan p) => p.Hops.Count > 0 ? "    bridge" : p.Bridge.Any(b => b) ? "    bridge" : "";

    /// <summary>Below the price: at most one thing to know or to choose, gold where the player should think twice, and at most one line about the traffic.</summary>
    IEnumerable<(string text, Color col)> Notes()
    {
        if (_plan == null) yield break; if (_fix is { } f) { yield return ($"Click builds the green one, {City.Usd(f.plan.Cost)}", Green); yield break; } var stops = _plan.Stops().ToList(); int mid = stops.Count; if (_plan.Ok && !T.Fast && !T.IsPath && !T.IsRail && _start is { } s0) foreach (var a in new[] { s0, _hover }) if (a.Edge is { T: { Fast: true, IsRamp: false } } fast) stops.Add(fast);
        if (!_plan.Ok && mid > 0) yield return ("Tab  bridge", White); else if (stops.Count > 0) yield return ($"Puts traffic lights on {Names(stops.Select(e => e.Name ?? "the highway"))}{(mid > 0 ? ".  Tab  bridge" : "")}", Gold); else if (_plan.Ok && LaneNote() is { } lane) yield return (lane, White);
        if (_plan.Ok && Forecast?.Invoke(_plan) is { Length: > 0 } says) yield return (says, White);
    }
    void DrawNotes(Overlay o, Vector3 at) { bool up = o.Low(at); float y = up ? -54 : -6; foreach (var (text, col) in Notes()) { o.Label(at, text, col, new Vector2(18, y), 13); y += up ? -22 : 22; } }
}