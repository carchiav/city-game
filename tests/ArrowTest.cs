using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// Do the arrows on the road say what the lanes do? At made junctions of every kind of road, with and without turn lanes and with every arm missing in turn, and in a saved city: no arrow for a turn that is not there, one for every turn that is,
/// a use for every lane, and the lane a driver picks is among those the arrows show. --city file (--part city only that; --rounds 14: who waits where on the average, --narrow 0 with the lanes of 7.1), --part left: one lane or two for turning left
/// </summary>
public partial class ArrowTest : Node3D
{
    int _bad; static Vector2 P(float x, float z) => new(4096 + x, 4096 + z); void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    public override void _Ready() { LaneRules.Narrow = int.Parse(ShotRig.Arg("narrow", "1")); try { if (ShotRig.Arg("part", "") == "left") Left(); else if (ShotRig.Arg("part", "") != "city") { Tiny(); Made(); } if (ShotRig.Arg("city", "") is { Length: > 0 } f) Town(f); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "ARROWS GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }
    /// <summary>What is wrong with the arrows of one arm, or null.</summary>
    static string Wrong(RoadNode n, int i)
    {
        var l = n.Legs[i]; if (!l.CanArrive || n.Shape != JunctionShape.Junction || n.Legs.Any(x => Junctions.Ring(x.E)) || n.Linked(i) && n.Own?.Contains(l.E.Id) != true) return null; int m = LaneRules.Arrows(l.E, l.Way), first = Lanes.Pocket(l.E, l.Way) ? -1 : 0, all = l.E.T.Lanes(l.Way) - first; if (all < 2 || l.E.T.Fast) return m == 0 ? null : "arrows on a single lane";
        int real = 0, show = 0; for (int j = 0; j < n.Legs.Length; j++) if (j != i && n.Legs[j].CanLeave && n.MayCross(i, j)) real |= 1 << LaneRules.Turn(n, i, j) + 1; if (real == 0) return null; for (int k = 0; k < all && k < 5; k++) { int h = m >> k * 3 & 7; show |= h; if ((h & ~real) != 0 && !(k == 0 && h == 1 && LaneRules.Of(n, i).Any(x => x.To == l.E.Id))) return $"lane {k + 1} of {all} shows {Name(h)}, there is only {Name(real)}"; if (h == 0 && (real & 2) != 0 && !(k == 0 && first < 0)) return $"lane {k + 1} of {all} leads nowhere"; } if ((real & ~show) != 0) return $"no arrow for {Name(real & ~show)}"; return null;
    }
    /// <summary>A wide road that goes on as a narrow one: how many lanes lead straight on, left and right, and whether every lane has a use.</summary>
    void Tiny()
    {
        foreach (var (wide, cross, on) in new[] { (RoadKind.BoulevardWide, RoadKind.Road4, RoadKind.Street), (RoadKind.BoulevardWide, RoadKind.Road4, RoadKind.Road4), (RoadKind.Boulevard, RoadKind.Road4, RoadKind.Street), (RoadKind.Avenue, RoadKind.Road4, RoadKind.Street), (RoadKind.Road4, RoadKind.Road4, RoadKind.Street), (RoadKind.Road4, RoadKind.Street, RoadKind.Street), (RoadKind.BoulevardWide, RoadKind.Road4, RoadKind.BoulevardWide) }) foreach (bool turn in new[] { false, true }) foreach (int miss in new[] { -1, 2, 3 })
        {
            var c = Checks.Flat(); SimTest.Road(c, wide, P(-200, 0), P(0, 0)); SimTest.Road(c, on, P(0, 0), P(200, 0)); if (miss != 2) SimTest.Road(c, cross, P(0, -200), P(0, 0)); if (miss != 3) SimTest.Road(c, cross, P(0, 0), P(0, 200)); RoadNode N() => c.Net.NearestNode(P(0, 0), 12, q => q.Legs.Length > 2); var n = N(); if (n == null) { Check($"{wide} onto {on}", false, "no junction"); continue; } c.Net.SetControl(n, 1 + (int)NodeControl.Signals); c.Net.Commit(); c.SetPockets(N(), turn); n = N();
            int i = Array.FindIndex(n.Legs, l => l.CanArrive && l.E.T.Kind == wide && l.Dir(0).X < -0.7f); if (i < 0) { Check($"{wide} onto {on}", false, "no arm"); continue; } int fit = -1, lanes = n.Legs[i].E.T.Lanes(n.Legs[i].Way), all = lanes + (Lanes.Pocket(n.Legs[i].E, n.Legs[i].Way) ? 1 : 0); var ways = LaneRules.Of(n, i).ToList(); int Count(int turnTo) => ways.Where(k => k.To != n.Legs[i].E.Id && LaneRules.Turn(n, i, Array.FindIndex(n.Legs, l => l.E.Id == k.To)) == turnTo).Select(k => k.Lane).Distinct().Count(); for (int j = 0; j < n.Legs.Length; j++) if (j != i && LaneRules.Turn(n, i, j) == 0) fit = n.Legs[j].E.T.Lanes(1 - n.Legs[j].Way);
            bool alone = SignalPhase.Splits(n, SignalPhase.Group(n, i)); int turns = (miss == 2 ? 0 : !alone ? 1 : n.Legs.Where((l, j) => j != i && LaneRules.Turn(n, i, j) < 0).Select(l => l.E.T.Lanes(1 - l.Way)).DefaultIfEmpty(0).Max()) + n.Legs.Where((l, j) => j != i && LaneRules.Turn(n, i, j) > 0).Select(l => l.E.T.Lanes(1 - l.Way)).DefaultIfEmpty(0).Max(); bool told = fit < lanes - 1; bool ok = Wrong(n, i) == null && (fit >= lanes || !told || Count(0) <= Math.Max(fit, all - turns)); foreach (var g in ways.Where(k => k.To != n.Legs[i].E.Id).GroupBy(k => (k.Lane, k.To))) ok &= g.Count() == 1;
            Check($"{wide} onto {on}, across {cross}{(turn ? ", turn lane" : "")}{(miss < 0 ? "" : miss == 2 ? ", one side missing" : ", other side missing")}", ok, $"{Row(n, i)}   left {Count(-1)}, straight {Count(0)} (room for {fit}), right {Count(1)}{(Wrong(n, i) is { } w ? "; " + w : "")}");
        }
    }
    static string Name(int h) => h == 0 ? "nothing" : string.Join("+", new[] { "left", "straight", "right" }.Where((_, i) => (h >> i & 1) != 0));
    static string Row(RoadNode n, int i) { var l = n.Legs[i]; int m = LaneRules.Arrows(l.E, l.Way), all = l.E.T.Lanes(l.Way) + (Lanes.Pocket(l.E, l.Way) ? 1 : 0); return string.Join(" | ", Enumerable.Range(0, Math.Min(5, all)).Select(k => Name(m >> k * 3 & 7))); }

    void Made()
    {
        var kinds = new[] { RoadKind.Street, RoadKind.Road, RoadKind.RoadWide, RoadKind.Road4, RoadKind.Avenue, RoadKind.AvenueWide, RoadKind.Boulevard, RoadKind.BoulevardWide, RoadKind.OneWay, RoadKind.OneWay3 }; int arms = 0, own = 0; var bad = new List<string>(); var seen = new HashSet<string>();
        foreach (var a in kinds) foreach (var b in kinds) foreach (bool turn in new[] { false, true }) for (int miss = -1; miss < 4; miss++)
        {
            var c = Checks.Flat(); if (miss != 0) SimTest.Road(c, a, P(-150, 0), P(0, 0)); if (miss != 1) SimTest.Road(c, a, P(0, 0), P(150, 0)); if (miss != 2) SimTest.Road(c, b, P(0, -150), P(0, 0)); if (miss != 3) SimTest.Road(c, b, P(0, 0), P(0, 150)); var n = c.Net.NearestNode(P(0, 0), 8, q => q.Legs.Length > 2); if (n == null) continue; c.Net.SetControl(n, 1 + (int)NodeControl.Signals); c.Net.Commit(); if (turn) { c.SetPockets(n, true); n = c.Net.NearestNode(P(0, 0), 8, q => q.Legs.Length > 2); }
            for (int i = 0; i < n.Legs.Length; i++) { if (!n.Legs[i].CanArrive) continue; arms++; if (n.Own?.Contains(n.Legs[i].E.Id) == true) { own++; var l = n.Legs[i]; string row = $"{l.E.T.Name}{(Lanes.Pocket(l.E, l.Way) ? " with turn lane" : "")}: {Row(n, i)}"; if (seen.Add(row)) GD.Print("     " + row); } if (Wrong(n, i) is { } w) bad.Add($"{n.Legs[i].E.T.Name} at {a} x {b}, arm {miss} missing{(turn ? ", turn lanes" : "")}: {w}"); }
        }
        Check("arrows at made junctions", bad.Count == 0, $"{arms} arms, {own} shared out by the city, {bad.Count} wrong: {string.Join("; ", bad.Take(8))}");
        // The city changes: a road on the left comes and goes, and what the player joins stays.
        { var c = Checks.Flat(); SimTest.Road(c, RoadKind.Road, P(-150, 0), P(150, 0)); SimTest.Road(c, RoadKind.Road, P(0, 0), P(0, 150)); RoadNode N() => c.Net.NearestNode(P(0, 0), 8, q => q.Legs.Length > 2); c.SetPockets(N(), true); int Arm() => Array.FindIndex(N().Legs, l => l.CanArrive && l.Dir(0).X < -0.9f && Lanes.Pocket(l.E, l.Way)); string a = Row(N(), Arm()); SimTest.Road(c, RoadKind.Road, P(0, -150), P(0, 0)); string b = Row(N(), Arm()); c.Undo(); string d = Row(N(), Arm()); Check("a road on the left comes and goes", a == "straight | right" && b == "left | straight+right" && d == a, $"{a}, then {b}, then {d}");
          var n = N(); int i = Arm(); var e = n.Legs[i].E; var k = LaneRules.Of(n, i).First(x => x.Lane == 0); int on = LaneRules.Of(n, i).First(x => x.Lane == -1).To; string no = c.SetLink(n, new LaneLink(e.Id, 0, on, 0), true); string p = Row(N(), Arm()); SimTest.Road(c, RoadKind.Street, P(-150, 0), P(-150, 100)); Check("what the player joins stays", no == null && p == "straight | straight+right" && Row(N(), Arm()) == p, $"{no} {p}, then {Row(N(), Arm())}"); c.ClearLinks(N()); Check("and given back it is as before", Row(N(), Arm()) == a, Row(N(), Arm()));
          var s0 = "arrow-test"; SaveGame.Save(c, s0).Wait(); var back = SaveGame.Load(System.IO.Path.Combine(SaveGame.Dir, s0 + ".city")); var m = back.Net.NearestNode(P(0, 0), 8, q => q.Legs.Length > 2); Check("known again after loading", m.Own?.Count == N().Own?.Count && m.Own?.Count > 0, $"{m.Own?.Count}"); }
    }

    /// <summary>Who waits where, on the average over the last counts, at the busy hours: at the arms where fewer lanes go straight on than arrive, and everywhere else.</summary>
    void Waits(City c, int rounds)
    {
        var arms = new Dictionary<(int e, int w), (string s, float q)>(); float at = 0, all = 0; int n0 = 0; var each = new List<string>(); foreach (var n in c.Net.Nodes.Values) for (int i = 0; i < n.Legs.Length; i++) if (n.Legs[i].CanArrive && LaneRules.Shared(n, i, 1) is { } q && (LaneRules.Shared(n, i, 0) is not { } o || !o.SequenceEqual(q))) arms[(n.Legs[i].E.Id, n.Legs[i].Way)] = ("", 0);
        for (int r = 0; r < rounds; r++) { c.TrafficNow(); if (r < rounds / 2) continue; float was = all; foreach (float h in new[] { 8f, 17f }) { c.SetHour(h); c.WarmUp(); n0++; foreach (var e in c.Net.Edges.Values) for (int w = 0; w < 2; w++) { float q = e.Queue[w] * Junctions.Real; all += q; if (arms.TryGetValue((e.Id, w), out var a)) { at += q; arms[(e.Id, w)] = (a.s, a.q + q); } } } each.Add($"{(all - was) / 2:0}"); }
        GD.Print($"     WAIT {all / n0:0} vehicles, {at / n0:0} of them at the {arms.Count} arms where the road gets narrower; count by count {string.Join(" ", each)}");
        foreach (var ((id, w), (_, q)) in arms.OrderByDescending(a => a.Value.q).Take(14)) { var e = c.Net.Edges[id]; var n = w == 0 ? e.B : e.A; int i = Array.FindIndex(n.Legs, l => l.E == e && l.Way == w), k = n.Legs.Length; float sum = Enumerable.Range(0, k).Where(j => n.May(i, j)).Sum(j => n.Turn.Length == k * k ? n.Turn[i * k + j] : 0); string To(int t) => n.Turn.Length == k * k && sum > 0 ? $"{Enumerable.Range(0, k).Where(j => n.May(i, j) && LaneRules.Turn(n, i, j) == t).Sum(j => n.Turn[i * k + j]) / sum * 100:0}" : "?"; GD.Print($"       {id}/{w} {e.T.Kind} {e.Name} {n.Control}: {q / n0:0} wait; left {To(-1)} %, straight {To(0)} %, right {To(1)} %; {Row(n, i)}"); }
    }
    /// <summary>5,000 vehicles an hour that nearly all want to turn left: how many get through with one lane for it, and with two.</summary>
    void Left()
    {
        var c = Checks.Flat(); SimTest.Road(c, RoadKind.BoulevardWide, P(-300, 0), P(0, 0)); SimTest.Road(c, RoadKind.Street, P(0, 0), P(200, 0)); SimTest.Road(c, RoadKind.Road4, P(0, -200), P(0, 0)); SimTest.Road(c, RoadKind.Road4, P(0, 0), P(0, 200)); var n = c.Net.NearestNode(P(0, 0), 12, q => q.Legs.Length > 2); c.Net.SetControl(n, 1 + (int)NodeControl.Signals); c.Net.Commit(); n = c.Net.NearestNode(P(0, 0), 12, q => q.Legs.Length > 2); int k = n.Legs.Length, i = Array.FindIndex(n.Legs, l => l.E.T.Kind == RoadKind.BoulevardWide), left = Enumerable.Range(0, k).First(j => j != i && LaneRules.Turn(n, i, j) < 0); float last = 0;
        foreach (int two in new[] { 1, 2 })
        {
            if (two == 1) c.SetLink(n, LaneRules.Of(n, i).Last(x => x.To == n.Legs[left].E.Id), false); else c.ClearLinks(n); n = c.Net.NearestNode(P(0, 0), 12, q => q.Legs.Length > 2); if (two == 1 && LaneRules.Of(n, i).Count(x => x.Lane == 1) == 0) { int on = Enumerable.Range(0, k).First(j => j != i && LaneRules.Turn(n, i, j) == 0); c.SetLink(n, new LaneLink(n.Legs[i].E.Id, 1, n.Legs[on].E.Id, 0), true); }
            var turn = new float[k * k]; var q0 = new float[k]; var cap = new float[k]; for (int a = 0; a < k; a++) { q0[a] = (a == i ? 5000 : n.Legs[a].E.T.Kind == RoadKind.Street ? 200 : 600) / Junctions.Real; for (int b = 0; b < k; b++) if (a != b) turn[a * k + b] = a == i ? q0[a] * (b == left ? 0.8f : 0.1f) : q0[a] / (k - 1); } n.Turn = turn; Junctions.Capacity(n, q0, cap, true); float through = cap[i] * Junctions.Real; GD.Print($"     {Row(n, i)}: of 5,000 vehicles an hour, 4,000 of them to the left, {Math.Min(5000, through):0} get through, {Math.Min(4000, through * 0.8f):0} of them left; the line grows by {Math.Max(0, 5000 - through):0} an hour"); if (two == 2) Check("two lanes to the left take more than one", through > last * 1.3f, $"{last:0} then {through:0}"); last = through;
        }
    }
    void Town(string file)
    {
        var c = SaveGame.Load(file); int arms = 0, own = 0, before = 0; var bad = new List<string>(); foreach (var n in c.Net.Nodes.Values) for (int i = 0; i < n.Legs.Length; i++)
        {
            var l = n.Legs[i]; if (!l.CanArrive || n.Shape != JunctionShape.Junction || l.E.T.Fast) continue; int all = l.E.T.Lanes(l.Way) + (Lanes.Pocket(l.E, l.Way) ? 1 : 0); if (all < 2) continue; arms++; if (n.Own?.Contains(l.E.Id) == true) own++; bool left = false, right = false; for (int j = 0; j < n.Legs.Length; j++) if (j != i && n.Legs[j].CanLeave && n.MayCross(i, j)) { left |= LaneRules.Turn(n, i, j) < 0; right |= LaneRules.Turn(n, i, j) > 0; } if (!left && n.Control is NodeControl.Signals or NodeControl.Stop or NodeControl.AllStop) before++; if (Wrong(n, i) is { } w) bad.Add($"{l.E.Name} at {n.P}: {w}");
        }
        Check("arrows in the city", bad.Count == 0, $"{arms} arms with two lanes or more, {own} shared out by the city, {bad.Count} wrong: {string.Join("; ", bad.Take(6))}; up to 6.1.2 about {before} showed a left turn that is not there");
        if (ShotRig.Arg("rounds", "") is { Length: > 0 } rs) { Waits(c, int.Parse(rs)); return; } for (int i = 0; i < 4; i++) c.TrafficNow(); c.SetHour(17); c.WarmUp(); GD.Print($"     waiting at 5 pm: {c.Net.Edges.Values.Sum(e => e.Queue[0] + e.Queue[1]) * Junctions.Real:N0} vehicles; roads full: {c.Net.Edges.Values.Count(e => c.Busy(e) > 1)}; minutes to work {c.Net.Edges.Values.Where(e => e.CommuteMin > 0).Average(e => e.CommuteMin):0.00}");
    }
}