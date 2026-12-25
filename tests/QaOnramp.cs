using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Onramps seen from the local street (--city file): from every direction somebody can come from on the street, which ways of the freeway can be reached inside the interchange, and whether the left turn or the crossing on the way has a signal.</summary>
public partial class QaOnramp : Node
{
    public override void _Ready() { try { All(); } catch (Exception e) { GD.Print("BAD  stopped: " + e); } GetTree().Quit(); }
    static string At(Vector2 p) => $"({p.X:0}, {p.Y:0})";
    static string Side(Vector2 d) => MathF.Abs(d.X) > MathF.Abs(d.Y) ? d.X > 0 ? "east" : "west" : d.Y > 0 ? "south" : "north";
    void All()
    {
        var c = SaveGame.Load(ShotRig.Arg("city")); var net = c.Net; var links = net.Edges.Values.Where(e => e.T.Kind == RoadKind.Ramp).ToHashSet(); for (bool more = true; more;) { more = false; foreach (var n in net.Nodes.Values) if (n.Edges.Count == 2 && n.Edges.Any(links.Contains) && n.Edges.All(e => e.T.OneWay && (links.Contains(e) || !e.T.Fast))) foreach (var e in n.Edges) more |= links.Add(e); } bool Ramp(RoadEdge e) => links.Contains(e); bool Hw(RoadEdge e) => e.T.Fast && !Ramp(e); bool Street(RoadEdge e) => !e.T.Fast && !Ramp(e) && !e.T.IsRail && !e.T.IsPath; bool Out(RoadEdge e, RoadNode n) => !e.T.OneWay || e.A == n;
        Vector2 Leaves(RoadEdge e, RoadNode n) => e.A == n ? e.C.Dir(0) : -e.C.Dir(e.Length); Vector2 Comes(RoadEdge e, RoadNode n) => e.B == n ? e.C.Dir(e.Length) : -e.C.Dir(0);
        var left = net.Edges.Values.Where(Ramp).ToHashSet(); int no = 0, ways = 0, never = 0, bare = 0, fine = 0;
        while (left.Count > 0)
        {
            var part = new List<RoadEdge>(); var q = new Queue<RoadEdge>(); var f = left.First(); left.Remove(f); q.Enqueue(f); while (q.Count > 0) { var e = q.Dequeue(); part.Add(e); var mid = e.C.At(e.Length / 2); foreach (var o in left.Where(o => o.C.At(o.Length / 2).DistanceTo(mid) < 330).ToList()) { left.Remove(o); q.Enqueue(o); } }
            var on = part.SelectMany(e => new[] { e.A, e.B }).Distinct().Where(n => n.Edges.Any(Street) && n.Edges.Any(e => Ramp(e) && Out(e, n))).ToList(); if (on.Count == 0) continue; no++; var mids = part.Aggregate(Vector2.Zero, (a, e) => a + e.C.At(e.Length / 2)) / part.Count; float r = part.Max(e => Math.Max(e.C.A.DistanceTo(mids), e.C.B.DistanceTo(mids))) + 40; bool In(Vector2 p) => p.DistanceTo(mids) < r;
            var ends = part.SelectMany(e => new[] { e.A, e.B }).Distinct().Where(n => n.Edges.Any(Street)).ToHashSet(); GD.Print($"interchange {no} at {At(mids)}: {part.Count} ramps; where they meet the street: {string.Join(", ", ends.Select(n => $"{At(n.P)} {n.Control}{(n.Edges.Any(e => Ramp(e) && Out(e, n)) ? " on" : "")}{(n.Edges.Any(e => Ramp(e) && (!e.T.OneWay || e.B == n)) ? " off" : "")}"))}");
            // which ways the freeway goes from here
            var all = net.Edges.Values.Where(e => Hw(e) && In(e.A.P) != In(e.B.P) && (!e.T.OneWay || In(e.A.P))).Select(e => Side((In(e.A.P) ? e.B.P : e.A.P) - mids)).Distinct().ToList();
            foreach (var n in ends) for (int i = 0; i < n.Legs.Length; i++)
            {
                var a = n.Legs[i].E; if (!Street(a) || a.T.OneWay && a.B != n) continue; var far = a.Other(n); if (ends.Contains(far)) continue; /* between the two ends of the same interchange */ ways++; float day = a.T.OneWay ? a.TotalCars : a.B == n ? a.Cars[0] + a.Trucks[0] : a.Cars[1] + a.Trucks[1];
                // drive on from here: every state is a junction and the road one came by, with the worst crossing without a signal on the way
                var best = new Dictionary<(int, int), int>(); var go = new Queue<(RoadNode n, RoadEdge by, int bad)>(); go.Enqueue((n, a, 0)); best[(n.Id, a.Id)] = 0; var got = new Dictionary<string, int>(); var where = new Dictionary<string, string>();
                while (go.Count > 0)
                {
                    var (x, by, bad) = go.Dequeue(); if (best[(x.Id, by.Id)] < bad) continue; int from = Array.FindIndex(x.Legs, l => l.E == by && (by.A != by.B)); if (from < 0) continue; var d0 = Comes(by, x);
                    for (int k = 0; k < x.Legs.Length; k++)
                    {
                        var e = x.Legs[k].E; if (e == by || !Out(e, x) || Street(e) && !(ends.Contains(x) && ends.Contains(e.Other(x)))) continue; if (Ramp(by) && Street(e)) continue; if (!x.May(from, k)) continue; var d1 = Leaves(e, x); if (d0.Dot(d1) < -0.5f && x.Legs.Length < 3) continue;
                        bool leftTurn = Street(by) && MathF.Atan2(d0.X * d1.Y - d0.Y * d1.X, d0.Dot(d1)) < -0.45f; /* also the sharp ones that nearly turn back */ int now = bad + (leftTurn && x.Control != NodeControl.Signals ? 1 : 0); var o = e.Other(x);
                        if (Hw(e) && !In(o.P)) { string s = Side(o.P - mids); if (!got.TryGetValue(s, out int g) || g > now) { got[s] = now; where[s] = At(x.P); } continue; } if (!In(o.P)) continue; if (best.TryGetValue((o.Id, e.Id), out int was) && was <= now) continue; best[(o.Id, e.Id)] = now; go.Enqueue((o, e, now));
                    }
                }
                var miss = all.Where(s => !got.ContainsKey(s)).ToList(); var open = got.Where(g => g.Value > 0).Select(g => g.Key).ToList(); if (miss.Count > 0) never++; else if (open.Count > 0) bare++; else fine++;
                GD.Print($"  {(miss.Count > 0 ? "BAD " : open.Count > 0 ? "BAD " : "ok  ")} from the {Side(far.P - n.P)} on {a.Name} ({a.T.Kind}) at {At(n.P)}, {day:N0} cars a day: {(miss.Count > 0 ? "NO way onto the freeway going " + string.Join(" and ", miss) : "gets on both ways")}{(open.Count > 0 ? "; turns left WITHOUT a signal to go " + string.Join(" and ", open) : "")}");
            }
        }
        int offBad = 0, offs = 0; foreach (var n in net.Nodes.Values) for (int i = 0; i < n.Legs.Length; i++) { var a = n.Legs[i].E; if (!Ramp(a) || a.B != n || !n.Edges.Any(Street)) continue; offs++; var no2 = Enumerable.Range(0, n.Legs.Length).Where(k => k != i && Street(n.Legs[k].E) && Out(n.Legs[k].E, n) && !n.May(i, k)).ToList(); bool sig = n.Control == NodeControl.Signals; if (no2.Count > 0 || !sig) { offBad++; GD.Print($"  BAD  exit at {At(n.P)}: {n.Shape} {n.Control}, {no2.Count} ways it cannot turn; angles between its arms {string.Join(" ", n.Legs.Select(l => $"{Mathf.RadToDeg(l.Gap):0}"))}"); } } GD.Print($"{offs} exits that end at a street, {offBad} without a signal or without a way to turn"); GD.Print($"{ways} approaches at {no} interchanges: {fine} fine, {never} that cannot get on in every direction, {bare} that must turn left without a signal");
    }
}
