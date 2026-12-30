using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>A stretch of road that is to become another kind: whole roads, and of a freeway also just a part of one. What it costs, whose houses go, and why it can't be done, all before the click.</summary>
public sealed class LaneJob
{
    /// <summary>The roads with the part that is meant, and what it becomes.</summary>
    public readonly List<(RoadEdge E, float S0, float S1, RoadType To)> Parts = new(); public double Cost; public int Lost; public string No;
    public bool Ok => No == null && Parts.Count > 0; public float Length => Parts.Sum(p => p.S1 - p.S0);
}

public static class LaneSteps
{
    /// <summary>The same kind of road with one more lane each way (by 1) or one less (by -1), or null where there is none. Rather with new paint than with a wider road, and never with fewer lanes than asked.</summary>
    public static RoadKind? Of(RoadKind k, int by) => by > 0 ? k switch
    {
        RoadKind.HighwayNarrow => RoadKind.Highway, RoadKind.Highway => RoadKind.HighwayWide, RoadKind.HighwayWide => RoadKind.Highway5, RoadKind.Highway5 => RoadKind.Highway6, RoadKind.Highway1 => RoadKind.Highway2,
        RoadKind.Street or RoadKind.Road => RoadKind.RoadWide, RoadKind.RoadWide or RoadKind.Road4 => RoadKind.Road4Wide, RoadKind.Avenue => RoadKind.AvenueWide, RoadKind.AvenueWide or RoadKind.Road4Wide or RoadKind.Boulevard => RoadKind.BoulevardWide, RoadKind.OneWay => RoadKind.OneWay3, _ => null
    } : k switch
    {
        RoadKind.Highway => RoadKind.HighwayNarrow, RoadKind.HighwayWide => RoadKind.Highway, RoadKind.Highway5 => RoadKind.HighwayWide, RoadKind.Highway6 => RoadKind.Highway5, RoadKind.Highway2 => RoadKind.Highway1,
        RoadKind.BoulevardWide => RoadKind.Boulevard, RoadKind.Boulevard or RoadKind.AvenueWide => RoadKind.Avenue, RoadKind.Road4Wide => RoadKind.Road4, RoadKind.Avenue or RoadKind.Road4 or RoadKind.RoadWide => RoadKind.Road, RoadKind.OneWay3 => RoadKind.OneWay, _ => null
    };
    /// <summary>"3 lanes", or "2 lanes each way".</summary>
    public static string Say(RoadType t) => $"{t.Fwd} lane{(t.Fwd == 1 ? "" : "s")}{(t.OneWay ? "" : " each way")}";
}

public sealed partial class City
{
    /// <summary>No new end of a stretch comes closer than this to a junction of a freeway: there it becomes that junction. And no stretch gets shorter than twice as much.</summary>
    public const float LaneEnd = 60;

    /// <summary>Why this road can't become that kind, or null when it can, and what it would cost, with the houses that go. From and to: only a part of it. Money is not looked at.</summary>
    public string WhyNoUpgrade(RoadEdge e, RoadType t, bool flip, out double cost, out int lost, float from = 0, float to = 1e9f, HashSet<Building> gone = null)
    {
        cost = 0; lost = 0; if (e.T == t && !flip) return "Already that type";
        if (e.T.IsPath || t.IsPath) return e.T.IsPath ? "Foot paths can't be widened into roads" : "Roads can't be turned into foot paths";
        to = Math.Min(to, e.Length); if (e.T != t) cost = UpgradeCost(e, t) * (to - from) / e.Length; if (t.Half <= e.T.Half + 0.1f) return null;
        var hit = HitBy(Slice(e, t, from, to)); if (hit.FirstOrDefault(b => b.Civic != null) is { } stands) return InWay(stands);
        if (InTheWay(e, t, from, to) is { } other) return $"{other.Name ?? "Another road"} is in the way";
        if (from <= 0 && to >= e.Length && Squeezed(e, t) is { } tight) return $"{tight.Name ?? "A road"} is too short for a road this wide";
        foreach (var b in hit) if (gone == null || gone.Add(b)) { lost++; cost += BuyOut(b); }
        return null;
    }
    /// <summary>A part of a road as if it were a plan for another kind there.</summary>
    internal static RoadPlan Slice(RoadEdge e, RoadType t, float from, float to)
    {
        if (from <= 0 && to >= e.Length) return new RoadPlan { Type = t, Length = e.Length, Y = e.Y, Bridge = e.Bridge, Pieces = { e.C } };
        var (y, b) = RoadNetwork.SliceProfile(e, from, to); return new RoadPlan { Type = t, Length = to - from, Y = y, Bridge = b, Pieces = { e.C.Sub(from, to) } };
    }

    /// <summary>Where a stretch of a freeway really begins and ends: at least LaneEnd from every junction, or right at it. Of streets the whole block is meant.</summary>
    static (float s0, float s1) LaneEnds(RoadEdge e, float a, float b)
    {
        if (!e.T.TakesMergeLane || e.Length < 3 * LaneEnd) return (0, e.Length); float s0 = Math.Max(0, Math.Min(a, b)), s1 = Math.Min(e.Length, Math.Max(a, b));
        if (s0 < LaneEnd) s0 = 0; if (s1 > e.Length - LaneEnd) s1 = e.Length; if (s1 - s0 >= 2 * LaneEnd) return (s0, s1);
        if (s0 <= 0) return (0, 2 * LaneEnd); if (s1 >= e.Length) return (e.Length - 2 * LaneEnd, e.Length);
        float mid = (s0 + s1) / 2; s0 = mid - LaneEnd; s1 = mid + LaneEnd; return (s0 < LaneEnd ? 0 : s0, s1 > e.Length - LaneEnd ? e.Length : s1);
    }

    /// <summary>Works out what it takes to make another kind of road out of a stretch, or of each part of it what to says.</summary>
    public LaneJob PlanLanes(IEnumerable<(RoadEdge e, float s0, float s1)> stretch, Func<RoadType, RoadKind?> to)
    {
        var job = new LaneJob(); var gone = new HashSet<Building>(); string same = null;
        foreach (var (e, a, b) in stretch)
        {
            if (to(e.T) is not { } k) { same ??= $"{e.Name ?? "This road"} can't get any {(LaneSteps.Of(e.T.Kind, -1) == null ? "narrower" : "wider")}"; continue; }
            var t = RoadType.Of(k); if (t == e.T) { same ??= "Already that type"; continue; }
            var (s0, s1) = LaneEnds(e, a, b); if (WhyNoUpgrade(e, t, false, out double cost, out int lost, s0, s1, gone) is { } no) { job.No ??= no; continue; }
            job.Parts.Add((e, s0, s1, t)); job.Cost += cost; job.Lost += lost;
        }
        if (job.Parts.Count == 0) job.No ??= same ?? "Point at a road"; return job;
    }

    /// <summary>Gives a stretch of road other lanes, as one step for undo. Null when it worked.</summary>
    public string Relane(LaneJob job)
    {
        if (job.No != null) return job.No; if (Purse < job.Cost) return "Not enough money"; bool own = _group == null; if (own) BeginGroup("upgrade"); string bad = null; var ends = new List<Vector2>(); int done = 0;
        foreach (var (e0, s0, s1, t) in job.Parts)
        {
            Vector2 p0 = e0.C.At(s0), p1 = e0.C.At(s1), mid = e0.C.At((s0 + s1) / 2); bool head = s0 > 0.5f, tail = s1 < e0.Length - 0.5f; ends.Add(p0); ends.Add(p1);
            var e = Net.Edges.GetValueOrDefault(e0.Id) ?? Net.Nearest(mid, 3, out _, x => x.T == e0.T); if (e == null) continue; bool Holds(RoadEdge x) { x.C.Closest(mid, out float d); return d < 3; }
            if (tail) { var n = Net.Split(e, e.C.Closest(p1, out _)); e = n.Edges.First(x => x.B == n && Holds(x)); }
            if (head) { var n = Net.Split(e, e.C.Closest(p0, out _)); e = n.Edges.First(x => x.A == n && Holds(x)); }
            if (head || tail) Net.Commit(); if (UpgradeRoad(e, t, false, out var no)) done++; else bad ??= no;
        }
        // Where the road is the same on both sides now, the joint goes.
        bool joined = false; foreach (var p in ends) if (Net.NearestNode(p, 2, x => x.Edges.Count == 2) is { Outside: false } n) joined |= Net.TryMerge(n);
        if (joined) Net.Commit(); if (own) EndGroup(); return done > 0 ? null : bad ?? "Nothing could be changed";
    }

    /// <summary>From a point of a road on (way 0) or back (1) along it as far as it stays the same: up to the next junction, the next change of lanes or the edge of the map. until: what is there.</summary>
    public static List<(RoadEdge e, float s0, float s1)> LaneRun(RoadEdge e, float s, int way, out RoadNode until)
    {
        var l = new List<(RoadEdge e, float s0, float s1)>(); until = null;
        while (l.Count < 200)
        {
            l.Add((e, way == 0 ? s : 0, way == 0 ? e.Length : s)); until = way == 0 ? e.B : e.A; if (until.Outside || until.Edges.Count != 2) break;
            var x = until.Edges[0] == e ? until.Edges[1] : until.Edges[0]; if (x.T != e.T || l.Any(q => q.e == x)) break; way = x.A == until ? 0 : 1; e = x; s = way == 0 ? 0 : x.Length;
        }
        return l;
    }
    /// <summary>The whole stretch around a road: from one junction, or change of lanes, to the next.</summary>
    public static List<(RoadEdge e, float s0, float s1)> LaneBlock(RoadEdge e)
    {
        var back = LaneRun(e, e.Length, 1, out _); back.RemoveAt(0); back.Reverse(); back.AddRange(LaneRun(e, 0, 0, out _).Where(q => !back.Any(b => b.e == q.e)).ToList()); return back;
    }

    /// <summary>
    /// The new lane that comes with a ramp: from where it joins on to the next exit, where that lane leaves again, or for an exit from the last ramp before it. Where something else is there,
    /// the lane ends in time before it. Null where there is no such lane to be had. where: how far it goes, in words.
    /// </summary>
    public LaneJob RampLane(RoadEdge e, float s, bool joins, out string where)
    {
        where = null; if (!e.T.Merges || !e.T.TakesMergeLane || LaneSteps.Of(e.T.Kind, 1) == null) return null; var run = LaneRun(e, s, joins ? 0 : 1, out var until); float len = run.Sum(q => q.s1 - q.s0);
        bool match = until.Edges.Any(r => r.T.IsRamp && (joins ? r.A : r.B) == until), ends = until.Edges.Count == 1 || until.Outside; float room = match || ends ? 0 : Math.Min(200, len / 3); if (len - room < 2 * LaneEnd) return null;
        for (int i = run.Count - 1; i >= 0 && room > 0.5f; i--) { var (x, a, b) = run[i]; float cut = Math.Min(room, b - a); room -= cut; if (b - a - cut < 1) run.RemoveAt(i); else run[i] = joins ? (x, a, b - cut) : (x, a + cut, b); }
        where = match ? joins ? "to the next exit" : "from the ramp before" : ends ? "all the way" : null; return PlanLanes(run, t => LaneSteps.Of(t.Kind, 1));
    }
}
