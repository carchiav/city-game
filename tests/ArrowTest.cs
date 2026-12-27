using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// Do the arrows on the road say what the lanes do? At made junctions of every kind of road, with and without turn lanes and with every arm missing in turn, and in a saved city: no arrow for a turn that is not there, one for every turn that is,
/// a use for every lane, and the lane a driver picks is among those the arrows show. --city file
/// </summary>
public partial class ArrowTest : Node3D
{
    int _bad; static Vector2 P(float x, float z) => new(4096 + x, 4096 + z); void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    public override void _Ready() { try { Made(); if (ShotRig.Arg("city", "") is { Length: > 0 } f) Town(f); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "ARROWS GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }
    /// <summary>What is wrong with the arrows of one arm, or null.</summary>
    static string Wrong(RoadNode n, int i)
    {
        var l = n.Legs[i]; if (!l.CanArrive || n.Shape != JunctionShape.Junction || n.Legs.Any(x => Junctions.Ring(x.E)) || n.Linked(i) && n.Own?.Contains(l.E.Id) != true) return null; int m = LaneRules.Arrows(l.E, l.Way), first = Lanes.Pocket(l.E, l.Way) ? -1 : 0, all = l.E.T.Lanes(l.Way) - first; if (all < 2 || l.E.T.Fast) return m == 0 ? null : "arrows on a single lane";
        int real = 0, show = 0; for (int j = 0; j < n.Legs.Length; j++) if (j != i && n.Legs[j].CanLeave && n.MayCross(i, j)) real |= 1 << LaneRules.Turn(n, i, j) + 1; if (real == 0) return null; for (int k = 0; k < all && k < 5; k++) { int h = m >> k * 3 & 7; show |= h; if ((h & ~real) != 0 && !(k == 0 && (h & ~real) == 1 && LaneRules.Of(n, i).Any(x => x.To == l.E.Id))) return $"lane {k + 1} of {all} shows {Name(h)}, there is only {Name(real)}"; if (h == 0 && (real & 2) != 0 && !(k == 0 && first < 0)) return $"lane {k + 1} of {all} leads nowhere"; } if ((real & ~show) != 0) return $"no arrow for {Name(real & ~show)}"; return null;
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

    void Town(string file)
    {
        var c = SaveGame.Load(file); int arms = 0, own = 0, before = 0; var bad = new List<string>(); foreach (var n in c.Net.Nodes.Values) for (int i = 0; i < n.Legs.Length; i++)
        {
            var l = n.Legs[i]; if (!l.CanArrive || n.Shape != JunctionShape.Junction || l.E.T.Fast) continue; int all = l.E.T.Lanes(l.Way) + (Lanes.Pocket(l.E, l.Way) ? 1 : 0); if (all < 2) continue; arms++; if (n.Own?.Contains(l.E.Id) == true) own++; bool left = false, right = false; for (int j = 0; j < n.Legs.Length; j++) if (j != i && n.Legs[j].CanLeave && n.MayCross(i, j)) { left |= LaneRules.Turn(n, i, j) < 0; right |= LaneRules.Turn(n, i, j) > 0; } if (!left && n.Control is NodeControl.Signals or NodeControl.Stop or NodeControl.AllStop) before++; if (Wrong(n, i) is { } w) bad.Add($"{l.E.Name} at {n.P}: {w}");
        }
        Check("arrows in the city", bad.Count == 0, $"{arms} arms with two lanes or more, {own} shared out by the city, {bad.Count} wrong: {string.Join("; ", bad.Take(6))}; up to 6.1.2 about {before} showed a left turn that is not there");
        for (int i = 0; i < 4; i++) c.TrafficNow(); c.SetHour(17); c.WarmUp(); GD.Print($"     waiting at 5 pm: {c.Net.Edges.Values.Sum(e => e.Queue[0] + e.Queue[1]) * Junctions.Real:N0} vehicles; roads full: {c.Net.Edges.Values.Count(e => c.Busy(e) > 1)}; minutes to work {c.Net.Edges.Values.Where(e => e.CommuteMin > 0).Average(e => e.CommuteMin):0.00}");
    }
}