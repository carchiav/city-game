using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// Two lanes that join a highway: a "Narrow highway" that comes in from the right. Both lanes run on beside the highway as lanes of their own, and then they end one after the other over a long
/// stretch, so that nobody has to push in at the nose. It is made of what is there already: behind the junction the highway is one lane wider for the whole stretch, and its first part has a merge
/// lane on top. The two lanes are joined to those by the lanes of the junction (LaneRules), so the junction editor shows and changes them like any others.
/// </summary>
public static partial class TwinLane
{
    public const float Each = 350, Least = 120; /// <summary>How far from the junction each of the two lanes runs before it ends, and the least that makes sense.</summary>
    /// <summary>Whether this road is such a pair of lanes: it ends at a junction of three where one one-way highway runs on, and comes in at a narrow angle.</summary>
    public static bool Is(RoadNode n, RoadEdge link)
    {
        if (!link.T.Merges || link.T.IsRamp || link.B != n || link.A == n || n.Edges.Count != 3) return false; RoadEdge a = null, b = null; foreach (var e in n.Edges) if (e != link) { if (!e.T.TakesMergeLane || !e.T.OneWay || e.A == e.B) return false; if (e.B == n) a = e; else b = e; }
        if (a == null || b == null || link.T.Fwd > a.T.Fwd) return false; var go = b.C.Dir(0); if (a.C.Dir(a.Length).Dot(go) < 0.97f || link.C.Dir(link.Length).Dot(go) < 0.6f) return false;
        float Aside(RoadEdge e) => (e.C.At(e.Length - Math.Min(60, e.Length * 0.5f)) - n.P).Dot(Curve2.RightOf(go)); return Aside(link) > Aside(a) + 0.5f; /* where both have two lanes, the one from the right is the one that joins */
    }
    public static RoadKind? Wider(RoadKind k) => k switch { RoadKind.HighwayNarrow => RoadKind.Highway, RoadKind.Highway => RoadKind.HighwayWide, RoadKind.HighwayWide => RoadKind.Highway5, RoadKind.Highway5 => RoadKind.Highway6, _ => null };
}

public sealed partial class City
{
    /// <summary>The highway behind such a junction, as far as nothing else meets it and no other ramp has its lane there, and what it was before it was made wider.</summary>
    List<(RoadEdge e, int way)> TwinRun(RoadNode n, RoadEdge link, out RoadEdge main, out RoadType was, out float len)
    {
        MergeLane.At(n, link, out _, out main, out _, out _); var m = main; was = n.Edges.First(e => e != link && e != m).T; var to = was; var l = new List<(RoadEdge, int)>(); len = 0; var e = main; bool done = MergeLane.Length(n, link) > 1;
        while (e != null && l.Count < 60 && (e.T == to || TwinLane.Wider(to.Kind) == e.T.Kind && done) && (done && l.Count == 0 || done && e.T != to || !e.Merge(0))) { l.Add((e, 0)); len += e.Length; var x = e.B; if (x.Outside || x.Edges.Count != 2) break; var f = x.Edges[0] == e ? x.Edges[1] : x.Edges[0]; e = f.A == x && f.T.OneWay && f.T.TakesMergeLane ? f : null; }
        return l;
    }
    /// <summary>How far both lanes could run on together here, and why they can't.</summary>
    float TwinRoom(RoadNode n, RoadEdge link, out string why)
    {
        why = null; if (link.T.Fwd != 2) { why = "Only one or two lanes get lanes to run on in. Build a wider highway behind the junction"; return 0; } var run = TwinRun(n, link, out _, out var was, out float len); if (MergeLane.Length(n, link) is > 1 and var now) return now; float each = Math.Min(TwinLane.Each, (len - 60) / 2);
        if (TwinLane.Wider(was.Kind) is not { } wide) each = Math.Min(TwinLane.Each, len - 60); if (each < TwinLane.Least) { why = $"Two lanes need {Units.Len(TwinLane.Least * 2 + 60)} of highway behind them before the next junction"; return 0; }
        if (TwinLane.Wider(was.Kind) is { } k) { float left = each * 2; foreach (var (e, _) in run) { if (left <= 0) break; if (e.T.Kind == k) break; if (HitBy(new RoadPlan { Type = RoadType.Of(k), Length = e.Length, Y = e.Y, Bridge = e.Bridge, Pieces = { e.C } }).FirstOrDefault(b => b.Civic != null || b.Fixed) is { } b) { why = b.Civic != null ? InWay(b) : "A building stands in the way"; return 0; } if (InTheWay(e, RoadType.Of(k)) is { } other) { why = $"{other.Name ?? "Another road"} is in the way"; return 0; } left -= e.Length; } }
        return (why = Blocked(run, true, each, null)) == null ? each : 0;
    }
    /// <summary>Gives a pair of lanes that joins a highway two lanes to run on in, or takes them away. Null when it worked.</summary>
    string SetTwin(RoadNode n, RoadEdge link, bool on)
    {
        bool has = MergeLane.Length(n, link) > 1; if (on == has || on && Parting.At(n) is { Even: true } /* the highway is wide enough for all of them */) return null; float each = on ? TwinRoom(n, link, out var no) : 0; if (on && each <= 0) { TwinRoom(n, link, out no); return no; }
        var run = TwinRun(n, link, out var main, out var was, out float len); var wide = TwinLane.Wider(was.Kind) is { } k ? RoadType.Of(k) : null; float all = wide != null ? each * 2 : each; var hit = new List<Building>(); double cost = MergeCost(on ? each : MergeLane.Length(n, link) * 0.1f); float far = 0;
        if (on) foreach (var (e, _) in run) { if (far >= all) break; if (wide != null) { cost += UpgradeCost(e, wide) * Math.Min(1, (all - far) / e.Length); hit.AddRange(HitBy(new RoadPlan { Type = wide, Length = e.Length, Y = e.Y, Bridge = e.Bridge, Pieces = { e.C } }).Where(b => !hit.Contains(b))); } far += e.Length; }
        Blocked(run, true, each, hit); cost += hit.Sum(b => BuyOut(b)); if (Purse < cost) return "Not enough money"; var area = new Rect2(n.P, Vector2.Zero).Grow(140); foreach (var (e, _) in run) area = area.Merge(e.C.Bounds(120)); area = area.Merge(link.C.Bounds(120)); var u = Begin("upgrade", area); Spend(u, cost); foreach (var b in hit) { u.Removed.Add(b); Unregister(b); }
        var made = new List<RoadEdge>(); var joints = new List<RoadNode>(); RoadEdge After(RoadNode at) => at.Edges.First(e => e.A == at && e.T.TakesMergeLane);
        if (on)
        {
            float at = 0; int part = 0; var e = main; while (e != null && part < (wide != null ? 2 : 1))
            {
                float end = each * (part + 1); bool cut = at + e.Length > end + (part == 0 && wide == null || part == 1 ? 50 : 1); RoadNode next; if (at + e.Length < end + 1 && at + e.Length > end - 25) { next = e.B; part++; if (part == 1) { Net.SetOpt(e, e.Opt | RoadOpt.TurnB); } }
                else if (cut || at + e.Length > end) { next = cut ? Net.Split(e, e.Length - (at + e.Length - end)) : e.B; e = next.Edges.First(x => x.B == next); if (part == 0) Net.SetOpt(e, e.Opt | RoadOpt.TurnB); part++; }
                else { next = e.B; if (part == 0) Net.SetOpt(e, e.Opt | RoadOpt.TurnB); }
                at += e.Length; if (wide != null) { var start = e.A; Net.ChangeType(e, wide, false); e = After(start); } made.Add(e); if (next.Outside || next.Edges.Count != 2) break; e = After(next);
            }
        }
        else { foreach (var (e, _) in run) { joints.Add(e.B); if (e.Merge(0)) Net.SetOpt(e, e.Opt & ~RoadOpt.TurnB); if (e.T != was) { var start = e.A; Net.ChangeType(e, was, false); } } }
        Net.Commit(); if (!on) { foreach (var j in joints) if (Net.Nodes.ContainsKey(j.Id) && j.Edges.Count == 2) Net.TryMerge(j); if (Net.Nodes.ContainsKey(n.Id)) made.Add(After(n)); Net.Commit(); }
        var links = LaneRules.Hand(n).Where(l => l.From != link.Id && Net.Edges.ContainsKey(l.From) && Net.Edges.ContainsKey(l.To)).ToArray(); if (links.Length != LaneRules.Hand(n).Length) Net.SetLinks(n, links); Refit(n, link, made); if (on && n.Edges.FirstOrDefault(e => TwinLane.Is(n, e)) is { } now)
        {
            var onto = After(n); int top = onto.T.Fwd; Net.SetLinks(n, links.Append(new LaneLink(now.Id, 0, onto.Id, (sbyte)(top - 1))).Append(new LaneLink(now.Id, 1, onto.Id, (sbyte)top)).ToArray());
        }
        Net.Commit(); made.RemoveAll(e => !Net.Edges.ContainsKey(e.Id)); if (made.Count > 0) AfterRoads(made, u); return null;
    }
}