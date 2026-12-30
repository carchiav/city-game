using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// Drawing along a road that is there turns it into the kind in hand: streets block by block, a highway just where the line lies. A one-way road runs the way it is drawn, so drawing it once more from the other end
/// turns it around. The same work as RoadMode.Upgrade, without a mode of its own.
/// </summary>
public sealed partial class RoadTool
{
    /// <summary>The roads under the line in hand, with the way it runs along each, and what it takes.</summary>
    sealed class OverJob { public List<(RoadEdge E, bool Flip)> Whole = new(); public LaneJob Part; public double Cost; public int Lost; public string No, Left; public float Length; public RoadEdge First; }
    OverJob _over;

    /// <summary>Whether the line in hand lies on roads that are there. Then it is about them, and no new road is planned.</summary>
    bool PlanOver(List<Curve2> way)
    {
        _over = null; if (T.IsRail || T.IsPath || Kind == RoadKind.Ramp || Pair || Elevation != 0 || _bow != null || Mode == RoadMode.Curve || way == null) return false;
        var a = _start.Value; var b = _hover; if (!_inking && a.P.DistanceTo(b.P) < 8) return false; if (!_inking && !(a.Tied && b.Tied)) return false;
        var legs = Under(_inking ? way : new() { Curve2.Line(a.P, b.P) }); if (legs == null && T.Fast && a.Edge is { } e0 && b.Edge is { } e1) { var d = b.P - a.P; Vector2 Go(RoadEdge e, float s) => e.C.Dir(s) * (e.C.Dir(s).Dot(d) >= 0 ? 1 : -1); if (PathMaker.Smooth(a.P, Go(e0, a.S), b.P, Go(e1, b.S)) is { } bent) legs = Under(bent); }
        if (legs == null) return false; var job = new OverJob { First = legs[0].E }; var part = new List<(RoadEdge, float, float)>();
        foreach (var l in legs)
        {
            bool flip = T.OneWay && l.Way == 1; if (l.E.T == T && !flip) continue; if (!flip && T.Merges && T.TakesMergeLane && l.E.T.Merges && l.E.T.TakesMergeLane) { part.Add((l.E, l.In, l.At)); continue; }
            var (no, cost, lost) = Price(l.E, flip); if (no != null && no != "Not enough money") { job.Left ??= no; continue; } job.Whole.Add((l.E, flip)); job.Cost += cost; job.Lost += lost; job.Length += l.E.Length;
        }
        if (part.Count > 0) { job.Part = _c.PlanLanes(part, _ => Kind); job.Cost += job.Part.Cost; job.Lost += job.Part.Lost; job.Length += job.Part.Length; job.Left ??= job.Part.No; }
        if (job.Whole.Count == 0 && job.Part is not { Parts.Count: > 0 }) { if (job.Left == null) return false; job.No = job.Left; job.Left = null; } else if (_c.Purse < job.Cost) job.No = "Not enough money";
        _over = job; return true;
    }

    /// <summary>The roads a line lies on from end to end, or null when it leaves them somewhere.</summary>
    List<Stretch> Under(List<Curve2> way)
    {
        var legs = new List<Stretch>(); float len = way.Sum(c => c.Length), step = Math.Max(6, len / 160); int miss = 0, all = 0; bool last = false;
        foreach (var c in way) for (float s = Math.Min(3, c.Length / 2); s < c.Length; s += step)
        {
            var p = c.At(s); var d = c.Dir(s); all++; float at = 0; var e = _c.Net.Nearest(p, 14, out at, x => !x.T.IsPath && !x.T.IsRail && x.C.At(x.C.Closest(p, out float off)) is var _ && off < x.T.Half * 0.7f && MathF.Abs(x.C.Dir(x.C.Closest(p, out _)).Dot(d)) > 0.93f);
            last = e != null; if (e == null) { if (++miss > 2 + all * 0.1f || all == 1) return null; continue; } if (legs.Count == 0 || legs[^1].E != e) { if (legs.Any(l => l.E == e)) return null; legs.Add(new Stretch { E = e, In = at, At = at, Moved = true }); } var g = legs[^1]; g.At = at; g.Way = e.C.Dir(at).Dot(d) >= 0 ? 0 : 1; g.Deep = MathF.Abs(g.At - g.In);
        }
        if (!last || miss > all * 0.1f) return null; for (int i = 0; i < legs.Count; i++) { var l = legs[i]; if (i > 0) l.In = l.Way == 0 ? 0 : l.E.Length; if (i < legs.Count - 1) l.At = l.Way == 0 ? l.E.Length : 0; l.Deep = MathF.Abs(l.At - l.In); }
        // A block that was only touched at either end does not count.
        if (legs.Count > 1 && legs[0].Deep < Enough(legs[0].E)) legs.RemoveAt(0); if (legs.Count > 1 && legs[^1].Deep < Enough(legs[^1].E)) legs.RemoveAt(legs.Count - 1); return legs.Count == 0 ? null : legs;
    }

    /// <summary>Does it, as one step for undo.</summary>
    void BuildOver()
    {
        var job = _over; if (job.No != null) { _toast(job.No, 2); Sfx.Play("deny"); return; } int done = 0; string bad = job.Left; _c.BeginGroup("upgrade"); if (job.Part is { Parts.Count: > 0 } part) { if (_c.Relane(part) is { } no) bad = no; else done++; }
        foreach (var (e0, flip) in job.Whole) { var mid = e0.C.At(e0.Length / 2); var e = _c.Net.Edges.GetValueOrDefault(e0.Id) ?? _c.Net.Nearest(mid, 2, out _); if (e == null) continue; if (_c.UpgradeRoad(e, T, flip, out var why)) done++; else bad = why; }
        _c.EndGroup(); if (bad != null) _toast(bad, 2); Sfx.Play(done > 0 ? "road" : "deny"); if (done == 0) return; _over = null; _start = null; _chain.Clear(); _held = false; _key = ""; ClearGhosts(); Changed?.Invoke();
    }
    void GhostOver(Color ok, Color bad)
    {
        if (_over is not { } job) return; if (job.Part != null) GhostJob(job.Part, job.No == null ? ok : bad); foreach (var (e, _) in job.Whole) Ghost(City.Slice(e, T, 0, e.Length), job.No == null ? ok : bad); if (job.Whole.Count == 0 && job.Part is not { Parts.Count: > 0 }) Ghost(City.Slice(job.First, T, 0, job.First.Length), bad);
    }
    void DrawOver(Overlay o)
    {
        if (_over is not { } job) return; var e = job.First; float s = e.C.Closest(_hover.P, out _); var at = new Vector3(_hover.P.X, Y(_hover) + 2, _hover.P.Y); bool turn = job.Whole.Count > 0 && job.Whole.All(x => x.E.T == T);
        string what = turn ? "runs the other way" : $"{e.T.Name} to {(T.Name.StartsWith("Highway") && e.T.Name.StartsWith("Highway") ? T.Name.Substring(9) : T.Name.ToLower())}"; o.Label(at, job.No is { } no && no != "Not enough money" ? $"{e.Name}: {no}" : $"{City.Usd(job.Cost)}    {Units.Len(job.Length)}    {e.Name}: {what}{HousesGo(job.Lost)}", job.No == null ? White : Red, new Vector2(18, -30));
        if (job.No == null && job.Left != null) o.Label(at, $"A part stays as it is. {job.Left}", Gold, new Vector2(18, -6), 13); else if (job.No == "Not enough money") o.Label(at, job.No, Red, new Vector2(18, -6), 13); if (T.OneWay) { float k = Math.Clamp(Overlay.MetresPerPixel * 11, 2.6f, 14); foreach (var (x, flip) in job.Whole) Arrows(o, x, flip ? 1 : 0, 0, White, k, Math.Max(24, k * 6)); }
    }
}
