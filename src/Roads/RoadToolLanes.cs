using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// One lane more or less. Press on a road, drag along the part that is meant, let go: a freeway changes right there, in the middle of nowhere if need be, a street from corner to corner. A click alone
/// means the whole stretch up to the next junction. The same drag gives a freeway another kind when that is chosen under "Change a road". And a ramp can bring a lane of its own.
/// </summary>
public sealed partial class RoadTool
{
    /// <summary>What the Lanes tool does: 1 adds a lane each way, -1 takes one away.</summary>
    public int More = 1;
    /// <summary>A ramp that joins a freeway makes a new lane there that goes on to the next exit, and one that leaves gets a lane that leads up to it. Off: it runs into the outer lane, as it is.</summary>
    public bool NewLane;
    /// <summary>Whether what is in hand works on roads that are there, instead of laying new ones.</summary>
    bool OnRoads => Mode is RoadMode.Upgrade or RoadMode.Extras or RoadMode.Junction or RoadMode.Lanes;
    LaneJob _job; string _jobKey = "";
    /// <summary>The third thing the Lanes tool does: a merge lane where a ramp meets a highway, or one all the way between two ramps. Nobody gets one without asking for it here or with a ramp in hand.</summary>
    bool Easing => Mode == RoadMode.Lanes && More == 0;
    void Merge_(bool on) { MergeSize = on ? MergeLane.Auto : 0; MergePicked = false; }
    /// <summary>Tab: a lane more, a lane less, merge lanes.</summary>
    void NextLanes() { More = More > 0 ? -1 : More < 0 ? 0 : 1; Merge_(More == 0); _jobKey = ""; }
    /// <summary>Tab with a ramp in hand: an extra lane for it on the freeway, or none. Merge lanes stand under Lanes.</summary>
    void NextRamp() { if (MergeSize > 0) Merge_(false); else NewLane = !NewLane; }
    /// <summary>The tool is put away: next time it begins with a lane more.</summary>
    void Calm() { if (More == 1) return; if (More == 0) Merge_(false); More = 1; _jobKey = ""; }

    /// <summary>A leg of a stroke that gives a freeway other lanes and keeps its direction: then only the part that was dragged along is meant.</summary>
    bool InPart(Stretch l) => Mode == RoadMode.Upgrade && l.Moved && l.Way == 0 && T.Merges && T.TakesMergeLane && l.E.T != T && l.E.T.Merges && l.E.T.TakesMergeLane;
    LaneJob PlanJob()
    {
        if (Mode == RoadMode.Upgrade) { var part = _stroking ? Kept().Where(InPart).ToList() : null; return part is { Count: > 0 } ? _c.PlanLanes(part.Select(l => (l.E, l.In, l.At)), _ => Kind) : null; }
        if (Mode != RoadMode.Lanes || Easing) return null; RoadKind? To(RoadType t) => LaneSteps.Of(t.Kind, More);
        if (_stroking && _legs.Any(l => l.Moved)) return _c.PlanLanes(Kept().Select(l => (l.E, l.In, l.At)), To); return _up is { T: { IsPath: false, IsRail: false } } ? _c.PlanLanes(City.LaneBlock(_up), To) : null;
    }
    /// <summary>Works the job out again when the stroke covers something else now.</summary>
    void FreshJob()
    {
        string key = Mode is not (RoadMode.Lanes or RoadMode.Upgrade) ? "" : $"{Mode},{Kind},{More},{Net.Version},{_stroking},{_up?.Id}," + (_stroking ? string.Join(",", Kept().Select(l => $"{l.E.Id}:{l.Way}:{l.Moved}:{(int)(l.In / 3)}:{(int)(l.At / 3)}")) : ""); if (key == _jobKey) return;
        _jobKey = key; bool had = _job != null; _job = PlanJob(); if (had || _job != null) DrawGhosts();
    }
    /// <summary>The button is let go. True when there was such a job, done or not.</summary>
    bool FinishJob(LaneJob job)
    {
        if (job == null) return false; string no = _c.Purse < job.Cost ? "Not enough money" : _c.Relane(job) ?? job.No; if (no != null) _toast(no, 2); Sfx.Play(job.Parts.Count > 0 && no != "Not enough money" ? "road" : "deny"); return true;
    }
    void GhostJob(LaneJob job, Color ok) { foreach (var (e, s0, s1, t) in job.Parts) Ghost(City.Slice(e, t, s0, s1), ok); }
    static string HousesGo(int n) => n == 0 ? "" : n == 1 ? "    1 building goes" : $"    {n} buildings go";
    void DrawJob(Overlay o)
    {
        if (_job is not { } job) return; var at = _up != null ? _up.Pos(_up.C.Closest(_raw, out _)) + Vector3.Up * 2 : V(_raw); if (job.Parts.Count == 0) { o.Label(at, job.No, Red, new Vector2(18, -30)); return; }
        var (e, _, _, t) = job.Parts[0]; bool one = job.Parts.All(p => p.E.T == e.T); o.Label(at, $"{City.Usd(job.Cost)}    {Units.Len(job.Length)}    {e.Name}: {(one ? $"{e.T.Fwd} to {LaneSteps.Say(t)}" : Mode == RoadMode.Upgrade ? LaneSteps.Say(t) : More > 0 ? "one more lane" : "one lane less")}{HousesGo(job.Lost)}", White, new Vector2(18, -30));
        if (job.No != null) o.Label(at, $"A part stays as it is. {job.No}", Gold, new Vector2(18, -6), 13); else if (e.T.Parking > 0 && t.Parking <= 0) o.Label(at, "Takes away the parking", Gold, new Vector2(18, -6), 13);
        // Where a freeway changes its lanes in the middle, both places are marked.
        foreach (var (x, s0, s1, _) in job.Parts) foreach (float s in new[] { s0, s1 }) if (s > 0.5f && s < x.Length - 0.5f) o.Ring(x.Pos(s) + Vector3.Up * 0.6f, 5, Gold, 2.2f);
    }

    // ------------------------------------------------------------ the lane that comes with a ramp

    /// <summary>What a new lane at either end of the ramp in hand would take: from the freeway it leaves, and on the one it joins.</summary>
    readonly List<(LaneJob job, string where, bool joins)> _rampLanes = new();
    /// <summary>Whether Tab chooses between a new lane and the outer one right now.</summary>
    bool CanLane => Mode != RoadMode.Curve && Kind == RoadKind.Ramp && _rampLanes.Count > 0; double LaneCost => NewLane ? _rampLanes.Where(l => l.job.Ok).Sum(l => l.job.Cost) : 0;
    /// <summary>The freeway at an anchor of a ramp, as the piece that would get the lane: the one that goes on, or the one that comes.</summary>
    static (RoadEdge e, float s)? Onto(Anchor a, bool joins)
    {
        if (a.Edge is { } on) return on.T.TakesMergeLane && on.T.Merges ? (on, a.S) : null; return a.Node is { } n ? Onto(n, joins) : null;
    }
    static (RoadEdge e, float s)? Onto(RoadNode n, bool joins)
    {
        var main = n.Edges.Where(e => e.T.Merges && e.T.TakesMergeLane).ToList(); var e0 = main.FirstOrDefault(e => e.B == n); var e1 = main.FirstOrDefault(e => e.A == n); return main.Count == 2 && e0 != null && e1 != null && e0.T == e1.T ? joins ? (e1, 0) : (e0, e0.Length) : null;
    }
    void PlanRampLanes()
    {
        _rampLanes.Clear(); if (Kind != RoadKind.Ramp || _plan is not { Ok: true } || Pair) return;
        foreach (var (a, on, joins) in new[] { (_start.Value, _main0 != null, false), (_hover, _main1 != null, true) }) if (on && Onto(a, joins) is { } m && _c.RampLane(m.e, m.s, joins, out var where) is { } job) _rampLanes.Add((job, where, joins));
    }
    /// <summary>After the ramp is there: its lanes. Returns why one of them could not be built, or null.</summary>
    string LayRampLanes(Vector2 from, Vector2 to)
    {
        string no = null; if (!NewLane || Kind != RoadKind.Ramp) return null;
        foreach (var (p, joins) in new[] { (from, false), (to, true) }) if (_rampLanes.Any(l => l.joins == joins && l.job.Ok) && _c.Net.NearestNode(p, 3, x => City.RampsAt(x).Any()) is { } n && Onto(n, joins) is { } m && _c.RampLane(m.e, m.s, joins, out _) is { } job) no ??= _c.Relane(job); return no;
    }
    /// <summary>One line about the lane: what Tab would bring, or what it brings now.</summary>
    string LaneNote()
    {
        if (Kind != RoadKind.Ramp || Mode == RoadMode.Curve || _main0 == null && _main1 == null) return null; if (MergeSize > 0) return $"{(MergeSize >= MergeLane.Through ? "Merge lane to the next ramp" : $"Merge lane, {Units.Len(MergeSize == MergeLane.Auto ? MergeLane.Normal : MergeSize)}")}.  Tab  without";
        var ok = _rampLanes.Where(l => l.job.Ok).ToList(); if (!NewLane) return ok.Count > 0 ? $"Tab  extra lane, {City.Usd(ok.Sum(l => l.job.Cost))}" : null; if (ok.Count == 0) return _rampLanes.Count > 0 ? $"No room for an extra lane here. {_rampLanes[0].job.No}" : null;
        return $"Extra lane{(ok.Count > 1 ? "s at both ends" : ok[0].where != null ? " " + ok[0].where : "")}, {City.Usd(ok.Sum(l => l.job.Cost))}{HousesGo(ok.Sum(l => l.job.Lost))}.  Tab  without";
    }
}