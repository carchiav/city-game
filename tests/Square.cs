using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// Ramps that run into their street nearly sideways are laid again between the same two points, so that they meet it squarely and get signals: everybody can then turn on and off the freeway both ways.
/// --city file --name x: only this, and saves the city. Renew does it as well.
/// </summary>
public partial class Square : Node
{
    public override void _Ready() { try { var c = SaveGame.Load(ShotRig.Arg("city")); c.CivicSize = BuildingFactory.CivicSize; c.NameMaker = Names.Make; int was = c.Population; Ramps(c); for (int i = 0; i < 3; i++) c.TrafficNow(); SaveGame.Save(c, ShotRig.Arg("name", "Square")).Wait(); GD.Print($"{was:N0} people before, {c.Population:N0} now; saved {System.IO.Path.Combine(SaveGame.Dir, ShotRig.Arg("name", "Square") + ".city")}"); } catch (Exception e) { GD.Print("BAD  stopped: " + e); } GetTree().Quit(); }
    static bool Street(RoadEdge e) => !e.T.Fast && !e.T.IsRamp && !e.T.Merges && !e.T.IsRail && !e.T.IsPath;
    static string At(Vector2 p) => $"({p.X:0}, {p.Y:0})";
    /// <summary>Whether a ramp ends at this street directly, and so has to run alongside it.</summary>
    static bool Beside(RoadNode n) => n.Edges.Any(Street) && n.Edges.Any(e => e.T.IsRamp) && n.Legs.Length > 2;
    /// <summary>How many places where ramps met a street sideways were rebuilt, and how many could not be.</summary>
    public static (int done, int left) Ramps(City c)
    {
        bool free = c.Free; double money = c.Money; c.Free = true; bool round = c.Planner.RoundCorners; c.Planner.RoundCorners = false; int done = 0, left = 0, b0 = c.Buildings.Count, p0 = c.Population;
        foreach (var p in c.Net.Nodes.Values.Where(Beside).Select(n => n.P).ToList())
        {
            // At the same spot if there is room, else nearer to the freeway, where the land between the ramps lies empty.
            string why = null; bool ok = false; foreach (float back in new[] { 0f, 35, 50, 65, 80, 95, 110 })
            {
                c.BeginGroup("roads"); ok = c.Net.NearestNode(p, 2) is { } n && One(c, n, back, ref why); c.EndGroup(); if (ok) { GD.Print($"  {At(p)}: right angle{(back > 0 ? $", {back:0} m nearer to the freeway" : "")}"); break; } if (c.LastStep?.What == "roads") c.Undo();
            }
            if (ok) done++; else { left++; GD.Print($"  ramps at {At(p)} stay as they are: {why}"); }
        }
        c.Planner.RoundCorners = round; c.Free = free; c.Money = money; c.ClearUndo(); GD.Print($"  {done} places where ramps meet a street have a right angle now, {left} do not; {b0 - c.Buildings.Count} buildings and {p0 - c.Population:N0} people had to go"); return (done, left);
    }
    static bool One(City c, RoadNode n, float back, ref string why)
    {
        var hub = n.P; var work = new List<(bool on, Vector2 far, Vector2 go, RoadType main, List<RoadEdge> way, List<Curve2> old)>();
        foreach (var r in n.Edges.Where(e => e.T.IsRamp).ToList())
        {
            bool on = r.A == n; var old = new List<Curve2> { on ? r.C : r.C.Reversed() }; var way = new List<RoadEdge> { r }; var at = r.Other(n); while (at.Edges.Count == 2 && at.Edges.All(e => e.T.IsRamp)) { var x = at.Edges.First(e => e != way[^1]); way.Add(x); old.Add(x.A == at ? x.C : x.C.Reversed()); at = x.Other(at); if (way.Count > 9) break; }
            var last = way[^1]; var dir = last.B == at ? last.C.Dir(last.Length) : last.C.Dir(0); var fast = at.Edges.Where(e => e.T.Fast && !e.T.IsRamp).OrderByDescending(e => (e.A == at ? e.C.Dir(0) : e.C.Dir(e.Length)).Dot(dir)).FirstOrDefault(); if (fast == null) { why = $"a ramp ends at {At(at.P)}, not at a freeway"; return false; }
            work.Add((on, at.P, fast.A == at ? fast.C.Dir(0) : fast.C.Dir(fast.Length), fast.T, way, old));
        }
        var f0 = work[0]; var off = f0.far - hub; off = (off - f0.go * off.Dot(f0.go)).Normalized(); /* from the street towards the freeway */
        c.Bulldoze(work.SelectMany(x => x.way).Distinct().ToList());
        // Where they meet the street: the arm that leads over the freeway, this far along it.
        var now = c.Net.NearestNode(hub, 2); float s0; RoadEdge arm; if (now != null) { arm = now.Edges.Where(Street).OrderByDescending(e => Leaves(e, now).Dot(off)).First(); s0 = arm.A == now ? 0 : arm.Length; } else { arm = c.Net.EdgesIn(new Rect2(hub, Vector2.Zero).Grow(6)).Where(Street).OrderBy(e => { e.C.Closest(hub, out float d); return d; }).FirstOrDefault(); if (arm == null) { why = "the street is gone"; return false; } s0 = arm.C.Closest(hub, out _); } /* its two halves have become one road again */
        float at0 = s0 + (arm.C.Dir(s0).Dot(off) > 0 ? back : -back); if (at0 < 0 || at0 > arm.Length || back > 0 && Math.Min(at0, arm.Length - at0) < 10) { why = "the street is too short"; return false; } var meet = arm.C.At(at0); var street = arm.C.Dir(at0);
        foreach (var (on, far, go, main, _, old) in work)
        {
            var side = Curve2.RightOf(street); if (side.Dot(go) < 0) side = -side; float rank = 1e9f; (RoadPlan ramp, List<Curve2> road)? best = null;
            void Try(List<Curve2> l, float worse, ref string say)
            {
                // Half of it stays a ramp, the half at the street is a one-way road.
                if (l == null || l.Exists(k => k.IsArc && k.R < 26)) return; float all = l.Sum(k => k.Length), want = Math.Max(all * 0.5f, 70), s0 = 0; if (all < 150) return; var ramp = new List<Curve2>(); var road = new List<Curve2>(); float cut = on ? all - want : want;
                foreach (var k in l) { float s1 = s0 + k.Length; var one = on ? road : ramp; var two = on ? ramp : road; if (s1 <= cut + 8) one.Add(k); else if (s0 >= cut - 8) two.Add(k); else { one.Add(k.Sub(0, cut - s0)); two.Add(k.Sub(cut - s0, k.Length)); } s0 = s1; } if (ramp.Count == 0 || road.Count == 0) return;
                var a = c.Planner.Plan(ramp, RoadType.Of(RoadKind.Ramp), 0, 0, on ? null : far, on ? far : null); var b = c.Planner.Plan(road, RoadType.Of(RoadKind.OneWay), 0, 0); foreach (var p in new[] { a, b }) { if (!p.Ok) { say = p.Error; return; } if (p.Cross.Any(q => !q.Over && q.S > 3 && q.S < p.Length - 3)) { say = "a street is in the way"; return; } }
                float score = (a.Demolished + b.Demolished) * 100 + worse; if (score < rank) { rank = score; best = (a, road); }
            }
            foreach (float a in new[] { 0f, 10, 20, 30 })
            {
                var o = ((on ? side : -side) * MathF.Cos(Mathf.DegToRad(a)) + off * MathF.Sin(Mathf.DegToRad(a))).Normalized(); var tie = MergeLane.Tie(far, go, 0, main, 1, true); var first = meet + o * 34;
                var l = on ? PathMaker.Slip(first, o, null, far, go, tie) : PathMaker.Slip(far, go, tie, first, -o, null); if (l != null) { if (on) l.Insert(0, Curve2.Line(meet, first)); else l.Add(Curve2.Line(first, meet)); } Try(l, a, ref why);
                foreach (float cut in new[] { 90f, 120, 150, 180 })
                {
                    float m0 = cut; int i = 0; while (i < old.Count && m0 >= old[i].Length - 1) m0 -= old[i++].Length; if (i >= old.Count) break; var turn = PathMaker.Biarc(first, o, old[i].At(m0), old[i].Dir(m0)); if (turn == null || turn.Exists(k => MathF.Abs(k.Sweep) > 2.4f)) continue;
                    var all = new List<Curve2> { Curve2.Line(meet, first) }; all.AddRange(turn); all.Add(old[i].Sub(m0, old[i].Length)); all.AddRange(old.Skip(i + 1)); if (!on) { all.Reverse(); all = all.Select(k => k.Reversed()).ToList(); } Try(all, a + 50 + cut * 0.1f, ref why);
                }
            }
            if (best is not { } win) return false; if (c.BuildRoad(win.ramp) is not { Count: > 0 }) { why = "the ramp could not be built"; return false; } var plan = c.Planner.Plan(win.road, RoadType.Of(RoadKind.OneWay), 0, 0); if (!plan.Ok || c.BuildRoad(plan) is not { Count: > 0 }) { why = "the one-way road could not be built: " + plan.Error; return false; }
            if (c.Net.NearestNode(far, 3, x => x.Legs.Length > 2) is { } m) foreach (var e in City.RampsAt(m).ToArray()) if (MergeLane.Length(m, e) < 1) c.SetMergeLane(m, e, MergeLane.Auto);
        }
        if (c.Net.NearestNode(meet, 2) is not { } end || end.Shape != JunctionShape.Junction) { why = "no ordinary intersection: " + (c.Net.NearestNode(meet, 2) is { } q ? $"{q.Shape}, {string.Join(", ", q.Legs.Select(l => $"{l.E.T.Kind} then {Mathf.RadToDeg(l.Gap):0} degrees cut {l.Cut:0} of {l.E.Length:0}"))}" : "nothing there"); return false; }
        if (end.Control != NodeControl.Signals) c.SetControl(end, 1 + (int)NodeControl.Signals); return true;
    }
    static Vector2 Leaves(RoadEdge e, RoadNode n) => e.A == n ? e.C.Dir(0) : -e.C.Dir(e.Length);
}