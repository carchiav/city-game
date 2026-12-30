using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Junctions, ends and bends that are dragged somewhere else. On flat land one by one, then many at random in a saved city (--city file --count 300 --seed 1): after each the roads have to hang together, no home may stand without a street, and undo has to bring back exactly what was there.</summary>
public partial class MoveJoint : Node3D
{
    int _bad; void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    static Vector2 Q(float x, float y = 0) => new(4000 + x, 4000 + y);
    static string Mark(City c) => string.Join(" ", c.Net.Edges.Values.OrderBy(e => MathF.Round(e.C.At(e.Length / 2).X)).ThenBy(e => e.C.At(e.Length / 2).Y).Select(e => $"{e.T.Kind}:{e.C.A.X - 4000:0},{e.C.A.Y - 4000:0}>{e.C.B.X - 4000:0},{e.C.B.Y - 4000:0}{(e.C.IsArc ? "~" : "")}"));
    /// <summary>The whole network, its ground and its houses in one number.</summary>
    static ulong Sum(City c) { ulong h = 17; void Add(double v) => h = h * 31 + (ulong)BitConverter.DoubleToInt64Bits(Math.Round(v, 2)); foreach (var e in c.Net.Edges.Values.OrderBy(e => e.Id)) { Add(e.Id); Add(e.A.Id); Add(e.B.Id); Add((int)e.T.Kind); Add((int)e.Opt); Add(e.C.A.X); Add(e.C.A.Y); Add(e.C.B.X); Add(e.C.B.Y); Add(e.Length); foreach (float y in e.Y) Add(y); foreach (float x in e.Cross) Add(x); foreach (char k in e.Name ?? "") Add(k); } foreach (var n in c.Net.Nodes.Values.OrderBy(n => n.Id)) { Add(n.Id); Add(n.P.X); Add(n.P.Y); Add(n.Y); Add(n.Set); foreach (var l in n.Links) { Add(l.From); Add(l.Lane); Add(l.To); Add(l.Into); } } Add(c.Buildings.Count); foreach (var b in c.Buildings.Values.OrderBy(b => b.Id)) { Add(b.Id); Add(b.Center.X); Add(b.Center.Y); Add(b.Edge == null ? 0 : 1); } Add(c.Money); return h; }
    /// <summary>The same in words, one line for each thing, to see what differs.</summary>
    static HashSet<string> Words(City c) { var l = new HashSet<string>(); foreach (var e in c.Net.Edges.Values) l.Add($"road {e.Id} {e.T.Kind} {e.A.Id}-{e.B.Id} {(int)e.Opt} {e.Length:0.0} cross {string.Join("/", e.Cross.Select(x => $"{x:0}"))} y {e.Y.Sum():0.0} {e.Name}"); foreach (var n in c.Net.Nodes.Values) l.Add($"node {n.Id} {n.P} {n.Y:0.00} set {n.Set} links {string.Join("/", n.Links.Select(k => $"{k.From}:{k.Lane}>{k.To}:{k.Into}"))}"); foreach (var b in c.Buildings.Values) l.Add($"house {b.Id} {b.Look} {b.Center} at {b.Edge?.Id ?? 0}"); return l; }
    /// <summary>What is wrong with the network, in words, or null.</summary>
    static string Sick(City c, IEnumerable<RoadEdge> at)
    {
        foreach (var e in at) { if (!c.Net.Nodes.ContainsKey(e.A.Id) || !c.Net.Nodes.ContainsKey(e.B.Id)) return $"road {e.Id} hangs on nothing"; if (!e.A.Edges.Contains(e) || !e.B.Edges.Contains(e)) return $"road {e.Id} is unknown to its end"; if (!e.T.Fast && !e.A.Edges.Concat(e.B.Edges).Any(x => x.T.OneWay)) if (e.C.A.DistanceTo(e.A.P) > 0.6f || e.C.B.DistanceTo(e.B.P) > 0.6f) return $"road {e.Id} ends {e.C.A.DistanceTo(e.A.P):0.0} and {e.C.B.DistanceTo(e.B.P):0.0} m beside its junctions"; if (MathF.Abs(e.Y[0] - e.A.Y) > 0.6f || MathF.Abs(e.Y[^1] - e.B.Y) > 0.6f) return $"road {e.Id} is {MathF.Abs(e.Y[0] - e.A.Y):0.0} / {MathF.Abs(e.Y[^1] - e.B.Y):0.0} m off in height"; if (e.Y.Length != RoadNetwork.ProfileCount(e.Length)) return $"road {e.Id} has {e.Y.Length} heights"; if (e.Y.Any(y => !float.IsFinite(y))) return "no number"; }
        return null;
    }
    public override void _Ready() { try { if (ShotRig.Arg("city") is { Length: > 0 } f) Many(f); else Few(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "MOVE GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }

    void Few()
    {
        City Cross() { var c = Checks.Flat(20); SimTest.Road(c, RoadKind.Road, Q(-200), Q(200)); SimTest.Road(c, RoadKind.Street, Q(0, -200), Q(0, 200)); c.Free = false; c.Money = 5e8; return c; }
        void One(string name, City c, Func<City, RoadMove> plan, Func<City, bool> ok)
        {
            ulong was = Sum(c); var m = plan(c); ulong same = Sum(c); string no = c.Move(m); string sick = Sick(c, c.Net.Edges.Values); bool fine = no == null && ok(c) && sick == null, paid = Math.Abs(5e8 - c.Money - m.Cost) < 1; string now = Mark(c); c.Undo(); Check(name, fine && paid && same == was && Sum(c) == was, $"{no}{sick} {City.Usd(m.Cost)}{(paid ? "" : " but paid otherwise")}{(same != was ? " LOOKING CHANGED IT" : "")}{(Sum(c) != was ? " UNDO DIFFERS" : "")}  {now}");
        }
        RoadNode Mid(City c) => c.Net.NearestNode(Q(0), 3, n => n.Edges.Count > 2);
        One("a crossing by 30 m", Cross(), c => c.PlanMove(Mid(c), Q(30, 20)), c => c.Net.NearestNode(Q(30, 20), 1) is { Edges.Count: 4 } && c.Net.Edges.Count == 4 && c.Net.Edges.Values.All(e => !e.C.IsArc));
        One("the end of a road, longer", Cross(), c => c.PlanMove(c.Net.NearestNode(Q(200), 2), Q(290)), c => c.Net.NearestNode(Q(290), 1) != null && c.Net.Edges.Count == 4);
        One("the end of a road, around", Cross(), c => c.PlanMove(c.Net.NearestNode(Q(200), 2), Q(170, 90)), c => c.Net.NearestNode(Q(170, 90), 1) != null);
        var road = Cross(); One("a bend pulled out of a straight road", road, c => c.PlanBend(c.Net.Nearest(Q(100), 2, out float s), s, Q(100, 30)), c => c.Net.Nearest(Q(100, 30), 1.5f, out _) != null && c.Net.Edges.Values.Any(e => e.C.IsArc));
        var lng = Checks.Flat(20); SimTest.Road(lng, RoadKind.Road, Q(-900), Q(900)); lng.Free = false; lng.Money = 5e8; One("only a part of a long road comes along", lng, c => c.PlanBend(c.Net.Nearest(Q(0), 2, out float s), s, Q(0, 40)), c => c.Net.Nearest(Q(-500), 0.1f, out _) != null && c.Net.Nearest(Q(500), 0.1f, out _) != null && c.Net.Nearest(Q(0, 40), 1.5f, out _) != null);
        var hw = Checks.Flat(20); SimTest.Road(hw, RoadKind.Highway, Q(-900), Q(900)); hw.Free = false; hw.Money = 5e9; hw.Money = 5e8; One("a highway bends in one wide sweep", hw, c => c.PlanBend(c.Net.Nearest(Q(0), 2, out float s), s, Q(0, 14)), c => c.Net.Nearest(Q(0, 14), 1.5f, out _) != null && c.Net.Edges.Values.All(e => !e.C.IsArc || e.C.R >= RoadType.Of(RoadKind.Highway).MinRadius));
        var set = Cross(); var n0 = Mid(set); set.SetControl(n0, 1 + (byte)NodeControl.AllStop); var e0 = set.Net.Nearest(Q(-100), 2, out _); set.SetExtra(e0, RoadOpt.NoParking, true, out _); set.Money = 5e8; string name0 = set.Net.Nearest(Q(-100), 2, out _).Name; One("signs, names and extras stay", set, c => c.PlanMove(Mid(c), Q(-24, 24)), c => c.Net.NearestNode(Q(-24, 24), 1) is { } n && n.Control == NodeControl.AllStop && c.Net.Nearest(Q(-120, 12), 14, out _, e => e.Name == name0) is { } e && e.Has(RoadOpt.NoParking));
        var c1 = Cross(); foreach (var (what, m) in new[] { ("onto the next road", c1.PlanMove(c1.Net.NearestNode(Q(200), 2), Q(4, 150))), ("too far", c1.PlanMove(Mid(c1), Q(400))), ("nowhere", c1.PlanMove(Mid(c1), Q(0))) }) Check($"{what}: refused in words", m.No != null, m.No); SimTest.Road(c1, RoadKind.Highway, Q(100, -600), Q(100, -300));
        var r = Checks.Flat(20); SimTest.Road(r, RoadKind.Highway, Q(-600), Q(600)); var v = new RoadView(); AddChild(v); v.Init(r.Net, r.Hf); var pen = new RoadTool(r, v, this, (_, _) => { }) { Mode = RoadMode.Draw, Kind = RoadKind.Ramp }; foreach (var q in new[] { Q(0), Q(260, 150) }) { pen.Hover(q, false); pen.Click(q, true); pen.Click(q, false); } var at = r.Net.NearestNode(Q(0), 10, n => n.Edges.Count > 2); Check("a ramp's start on the highway stays put, and it says what to do", at != null && r.PlanMove(at, Q(20, 10)).No is { } why && why.Contains("other end"), at == null ? "no ramp" : r.PlanMove(at, Q(20, 10)).No); r.Free = false; r.Money = 5e8; One("the other end of a ramp", r, c => c.PlanMove(c.Net.NearestNode(Q(260, 150), 3), Q(290, 170)), c => c.Net.NearestNode(Q(290, 170), 1) != null && c.Net.Edges.Values.Count(e => e.T.IsRamp) > 0);
        var ls = new List<(Vector2, Vector2)>(); var bent = Cross(); bent.Move(bent.PlanMove(Mid(bent), Q(30, 20))); var snap = bent.MoveSnap(bent.Net.NearestNode(Q(30, 20), 1), Q(3, 2), 8, ls); Check("near the straight lines it snaps back into them", snap.DistanceTo(Q(0)) < 0.5f && ls.Count == 2, $"{snap - Q(0)}");
    }

    void Many(string file)
    {
        var c = SaveGame.Load(file); c.Free = false; c.Money = 1e12; var rnd = new Random(int.Parse(ShotRig.Arg("seed", "1"))); int want = int.Parse(ShotRig.Arg("count", "300")), done = 0, tries = 0, sick = 0, undone = 0, homeless = 0, dead = 0, lost = 0; var why = new Dictionary<string, int>(); double slow = 0, all = 0; string first = ""; var clock = new System.Diagnostics.Stopwatch();
        foreach (var b in c.Buildings.Values.Where(b => b.Edge == null).ToList()) homeless--; ulong was = Sum(c); float secs = float.Parse(ShotRig.Arg("secs", "55")); var t0 = System.Diagnostics.Stopwatch.StartNew(); var nodes = c.Net.Nodes.Values.ToList(); var ids = nodes.Select(n => n.Id).ToArray(); var eids = c.Net.Edges.Keys.ToArray(); int none = -homeless; var old = c.Net.Edges.Keys.ToHashSet(); var words = Words(c);
        while (done < want && tries < want * 12 && t0.Elapsed.TotalSeconds < secs)
        {
            tries++; float far = 6 + (float)rnd.NextDouble() * 40; var by = Curve2.Unit((float)rnd.NextDouble() * MathF.Tau) * far; RoadMove m; clock.Restart();
            if (rnd.Next(3) > 0) { if (!c.Net.Nodes.TryGetValue(ids[rnd.Next(ids.Length)], out var n)) continue; m = c.PlanMove(n, n.P + by); } else { if (!c.Net.Edges.TryGetValue(eids[rnd.Next(eids.Length)], out var e)) continue; float s = e.Length * (0.3f + 0.4f * (float)rnd.NextDouble()); m = c.PlanBend(e, s, e.C.At(s) + by); }
            double ms = clock.Elapsed.TotalMilliseconds; slow = Math.Max(slow, ms); all += ms; if (m.No != null) { string k = System.Text.RegularExpressions.Regex.Replace(m.No, @"[\d,.]+ ft", "N ft"); if (k.EndsWith("is in the way")) k = "X is in the way"; if (k.Contains("Move it or demolish")) k = "A service is in the way"; why[k] = why.GetValueOrDefault(k) + 1; continue; }
            var ends = m.Arms.Where(a => a.Far != null).Select(a => a.Far).ToList(); string no = c.Move(m); if (no != null) { sick++; first += "\n  refused after all: " + no; continue; } done++; lost += m.Lost.Count; var near = c.Net.EdgesIn(new Rect2(m.To, Vector2.Zero).Grow(420)).Where(e => !old.Contains(e.Id)); if (Sick(c, near) is { } bad) { sick++; if (sick < 6) first += $"\n  at {m.To}: {bad}"; }
            if (c.Net.NearestNode(m.To, 2) == null && c.Net.Nearest(m.To, 2, out _) == null) { dead++; first += $"\n  nothing at {m.To}"; } int now = c.Buildings.Values.Count(b => b.Edge == null && b.Civic == null && !b.Fixed); if (now > none) { homeless++; first += $"\n  {now - none} without a street at {m.To}"; } c.Undo(); if (Sum(c) != was) { undone++; if (undone < 4) first += $"\n  undo differs at {m.To}, {(m.Node != null ? $"junction with {m.Arms.Count}" : "bend")}"; var w2 = Words(c); if (undone < 4) foreach (string s in words.Except(w2).Take(3).Concat(w2.Except(words).Take(3).Select(x => "now " + x))) first += "\n      " + s; words = w2; was = Sum(c); }
        }
        Check($"{done} moves of {tries} tried, {lost} buildings gone", done > want / 4, string.Join(", ", why.OrderByDescending(x => x.Value).Take(12).Select(x => $"{x.Value}x {x.Key}"))); Check("the roads hang together", sick == 0, $"{sick}"); Check("each road reaches the new spot", dead == 0); Check("nobody without a street", homeless <= 0 || first.Contains("without") == false, $"{none} before"); Check("undo brings all of it back", undone == 0, $"{undone} differ{first}"); GD.Print($"     looking at a move takes {all / Math.Max(1, tries):0.0} ms, {slow:0} at most");
    }
}
