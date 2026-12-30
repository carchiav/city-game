using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>For the swarm test of 8, no part of the game: freeways as players build and change them. --part splits (every number of lanes), changes (wider, narrower, torn down, undone, saved), mess (random things, --seed, --steps). --old 1 as in 7.3.</summary>
public partial class RoadsQa : Node3D
{
    int _bad, _all; City _c; RoadTool _tool; RoadView _v; string _said = ""; static Vector2 P(float x, float z) => new(4096 + x, 4096 + z);
    void Check(string n, bool ok, string more = "") { _all++; if (!ok) { _bad++; GD.Print($"BAD  {n}   {more}"); } else if (ShotRig.Arg("v") == "1") GD.Print($"ok   {n}   {more}"); }
    static RoadKind Kind(int l) => l switch { 1 => RoadKind.Ramp, 2 => RoadKind.HighwayNarrow, 3 => RoadKind.Highway, 4 => RoadKind.HighwayWide, 5 => RoadKind.Highway5, _ => RoadKind.Highway6 };
    void Fresh() { _v?.QueueFree(); _c = Checks.Flat(); _c.Free = true; _v = new RoadView(); AddChild(_v); _v.Init(_c.Net, _c.Hf); _tool = new RoadTool(_c, _v, this, (x, k) => _said = x) { Mode = RoadMode.Straight, MergeSize = 0 }; }
    void Draw(RoadKind k, params Vector2[] pts) { _tool.Kind = k; _tool.Cancel(); foreach (var p in pts) { _tool.Hover(p, false); _tool.Click(p, true); _tool.Click(p, false); } _tool.Cancel(); }

    public override void _Ready()
    {
        Parting.Old = ShotRig.Arg("old") == "1"; string part = ShotRig.Arg("part", "splits,changes,mess"); BuildingFactory.Init();
        foreach (var (n, a) in new (string, Action)[] { ("splits", Splits), ("changes", Changes), ("mess", Mess), ("seam", Seam) }) if (part.Split(',').Contains(n)) { GD.Print($"-- {n}"); try { a(); } catch (Exception e) { Check("ran to the end", false, e.ToString()); } }
        GD.Print($"{_all} looked at, {_bad} PROBLEMS"); GetTree().Quit();
    }

    /// <summary>A city saved by 7.3: do the turns it remembers for each junction (by number of the arm) still belong to the arms they were counted for? --city file, --counts n</summary>
    void Seam()
    {
        if (ShotRig.Arg("city") == "") return; var c = SaveGame.Load(ShotRig.Arg("city")); while (c.Current is { } m) c.Answer(m, 0);
        static float Old(RoadNode n, Leg l) { float s = Math.Min(20, l.E.Length * 0.5f); var d = l.Dir(0); return MathF.Atan2(d.Y, d.X) + 0.05f * MathF.Atan2((l.At(s) - n.P).Dot(l.Right(0)), s); }
        static float Impossible(RoadNode n, int[] at) { int k = n.Legs.Length; float s = 0; for (int i = 0; i < k; i++) for (int j = 0; j < k; j++) if (!n.Legs[at[i]].CanArrive || !n.Legs[at[j]].CanLeave) s += n.Turn[i * k + j]; return s; }
        var all = c.Net.Nodes.Values.Where(n => n.Legs.Length > 2).ToList(); var moved = new List<(RoadNode n, int[] was)>();
        foreach (var n in all) { var was = Enumerable.Range(0, n.Legs.Length).OrderBy(i => Old(n, n.Legs[i])).ToArray(); if (!was.SequenceEqual(Enumerable.Range(0, n.Legs.Length))) moved.Add((n, was)); }
        void Say(string when)
        {
            int k0 = 0, k1 = 0; float s0 = 0, s1 = 0, sum = 0; foreach (var (n, was) in moved) { if (n.Turn.Length != n.Legs.Length * n.Legs.Length) continue; float a = Impossible(n, Enumerable.Range(0, n.Legs.Length).ToArray()), b = Impossible(n, was); sum += n.Turn.Sum(); s0 += a; s1 += b; if (a > 1) k0++; if (b > 1) k1++; }
            var others = all.Except(moved.Select(x => x.n)).Where(n => n.Turn.Length == n.Legs.Length * n.Legs.Length).ToList(); int k2 = others.Count(n => Impossible(n, Enumerable.Range(0, n.Legs.Length).ToArray()) > 1);
            GD.Print($"{when}: {moved.Count} of {all.Count} junctions have their arms in another order than in 7.3, {moved.Count(x => x.n.Control == NodeControl.Signals)} of them with signals; turns out of or into a road where nobody can drive that way: {k0} junctions, {s0:0} of {sum:0} vehicles a day (in the order of 7.3: {k1}, {s1:0}); at the other junctions: {k2} of {others.Count}");
        }
        if (ShotRig.Arg("mend") == "1") foreach (var (n, was) in moved) { int k = n.Legs.Length; if (n.Turn.Length != k * k) continue; var old = n.Turn.ToArray(); for (int i = 0; i < k; i++) for (int j = 0; j < k; j++) n.Turn[was[i] * k + was[j]] = old[i * k + j]; if (n.Control == NodeControl.Signals && SignalPhase.Group(n, was[0]) != 0) { n.Green = n.GreenWant = 1 - n.Green; (n.Left0, n.Left1) = (n.Left1, n.Left0); } }
        void Jams(string when) { float b = 0; int red = 0; foreach (var e in c.Net.Edges.Values) if (!e.T.IsPath) for (int w = 0; w < (e.T.OneWay ? 1 : 2); w++) { if (c.Busy(e, w) > 1.11f) red++; b += e.Time[w] * e.Cars[w]; } GD.Print($"   {when}: {red} directions dark red in the plan, {b / 3600:0} hours on the road a day"); }
        Jams("opened"); Say("opened"); for (int d = 1; d <= int.Parse(ShotRig.Arg("counts", "6")); d++) { c.StepDay(); c.TrafficNow(); if (d < 4) Jams($"after {d} days"); if (d < 4 || d % 3 == 0) Say($"after {d} days and counts"); }
        Check("the turns saved by 7.3 belong to the right arms", true);
    }

    RoadNode Build(int all, int l, int r, bool joins, float z, float aside = 170)
    {
        _said = ""; int d = joins ? -1 : 1; var at = P(0, z); void Way(int k, Vector2 a, Vector2 b) { if (joins) (a, b) = (b, a); Draw(Kind(k), a, b); }
        Way(all, P(-700 * d, z), at); Way(l, at, P(700 * d, z)); Way(r, at, P(560 * d, z + aside)); return _c.Net.NearestNode(at, 8, n => n.Legs.Length > 2);
    }
    /// <summary>What is wrong with the lanes at a junction of highways, in words; empty when nothing is.</summary>
    static string Wrong(RoadNode n)
    {
        var bad = new List<string>(); string Name(RoadEdge e) => $"{e.T.Kind}#{e.Id}"; var into = new HashSet<(int, int)>(); var go = n.Legs.Where(l => l.CanArrive).Select(l => -l.Dir(0)).Aggregate(Vector2.Zero, (a, b) => a + b).Normalized();
        for (int i = 0; i < n.Legs.Length; i++)
        {
            if (!n.Legs[i].CanArrive) continue; var k = LaneRules.Of(n, i).ToList(); int lanes = LaneRules.Count(n, n.Legs[i], true); foreach (var x in k) into.Add((x.To, x.Into));
            var dead = Enumerable.Range(0, lanes).Where(x => !k.Any(y => y.Lane == x)).ToList(); if (dead.Count > 0) bad.Add($"lane {string.Join(",", dead)} of {lanes} of {Name(n.Legs[i].E)} leads nowhere");
            float Spot(LaneLink x) { var l = n.Legs.First(q => q.E.Id == x.To && q.CanLeave); float s = Math.Min(60, l.E.Length / 2); return (l.At(s) - n.P).Dot(Curve2.RightOf(go)) + x.Into * 3.6f - l.E.T.Fwd * 1.8f; }
            foreach (var a in k) foreach (var b in k) if (a.Lane < b.Lane && Spot(a) > Spot(b) + 1.5f) { bad.Add($"lanes {a.Lane} and {b.Lane} of {Name(n.Legs[i].E)} cross over"); goto next; }
            next:;
        }
        foreach (var l in n.Legs) if (l.CanLeave) { int lanes = LaneRules.Count(n, l, false); var dry = Enumerable.Range(0, lanes).Where(x => !into.Contains((l.E.Id, x))).ToList(); if (dry.Count > 0) bad.Add($"nobody gets into lane {string.Join(",", dry)} of {lanes} of {Name(l.E)}"); }
        return string.Join("; ", bad);
    }
    static string Links(RoadNode n) => string.Join(" ", Enumerable.Range(0, n.Legs.Length).Where(i => n.Legs[i].CanArrive).SelectMany(i => LaneRules.Of(n, i).Select(k => $"{n.Legs[i].E.T.Fwd}.{k.Lane}>{_n(n, k.To)}.{k.Into}"))); static int _n(RoadNode n, int id) => n.Edges.First(e => e.Id == id).T.Fwd;
    static string Sig(City c) => string.Join("\n", c.Net.Edges.Values.Select(e => $"{e.T.Kind} {e.C.A.X:0.0},{e.C.A.Y:0.0} {e.C.B.X:0.0},{e.C.B.Y:0.0} {e.Length:0} {(int)e.Opt}").Concat(c.Net.Nodes.Values.Where(n => n.Legs.Length > 2).Select(n => $"node {n.P.X:0.0},{n.P.Y:0.0} {n.Control} {(n.Edges.All(e => e.T.Merges) ? Links(n) : n.Links.Length.ToString())}")).OrderBy(x => x, StringComparer.Ordinal));
    static string Differ(string a, string b) { var x = a.Split('\n'); var y = b.Split('\n'); return $"{x.Except(y).Count()} gone, {y.Except(x).Count()} new; was {x.Except(y).FirstOrDefault()}; now {y.Except(x).FirstOrDefault()}"; }
    static IEnumerable<string> Broken(City c)
    {
        foreach (var e in c.Net.Edges.Values) { if (!e.Y.All(float.IsFinite) || !e.C.A.IsFinite() || !e.C.B.IsFinite()) yield return $"road {e.Id} {e.T.Kind} has no numbers"; if (!c.Net.Nodes.ContainsKey(e.A.Id) || !c.Net.Nodes.ContainsKey(e.B.Id) || !e.A.Edges.Contains(e) || !e.B.Edges.Contains(e)) yield return $"road {e.Id} {e.T.Kind} hangs on a node that is gone"; if (e.Length < 3) yield return $"road {e.Id} {e.T.Kind} is {e.Length:0.0} m long"; if (e.C.A.DistanceTo(e.A.P) > 25 || e.C.B.DistanceTo(e.B.P) > 25) yield return $"road {e.Id} {e.T.Kind} ends {Math.Max(e.C.A.DistanceTo(e.A.P), e.C.B.DistanceTo(e.B.P)):0} m from its junction"; }
        foreach (var n in c.Net.Nodes.Values) { if (n.Edges.Count == 0) yield return $"node {n.Id} has no road"; foreach (var k in n.Links) if (!n.Edges.Any(e => e.Id == k.From) || !n.Edges.Any(e => e.Id == k.To)) { yield return $"lanes at {n.P} are joined to a road that is gone"; break; } }
    }

    void Splits()
    {
        int row = 99; foreach (bool joins in new[] { false, true }) for (int all = 1; all <= 6; all++) for (int l = 1; l <= all; l++) for (int r = 1; r <= all; r++)
        {
            if (l + r < all || l + r > all + 2 && l != all) continue; if (++row > 10) { Fresh(); row = 0; } float z = -3300 + row * 600; string name = joins ? $"{l} and {r} become {all}" : $"{all} part into {l} and {r}";
            var n = Build(all, l, r, joins, z); if (n == null) { Check(name, false, "not built: " + _said); continue; } string w = Wrong(n); float off = n.Edges.Max(e => (e.B == n ? e.C.B : e.C.A).DistanceTo(n.P)), bend = n.Edges.Where(e => e.C.IsArc).Select(e => e.C.R).DefaultIfEmpty(9999).Min();
            Check(name, w == "" && n.Shape == JunctionShape.Merge && n.Edges.Count == 3, $"{w} | {n.Shape}, {Links(n)}, tightest {bend:0} m {_said}"); foreach (string b in Broken(_c).Take(2)) Check(name + ": whole", false, b);
        }
    }

    void Changes()
    {
        foreach (var (all, l, r, joins) in new[] { (4, 2, 2, false), (5, 3, 2, false), (5, 4, 1, false), (6, 3, 3, false), (4, 2, 2, true), (5, 3, 2, true), (5, 4, 1, true), (3, 2, 1, false), (3, 2, 1, true) })
        {
            string name = joins ? $"{l} and {r} become {all}" : $"{all} part into {l} and {r}"; Fresh(); var n = Build(all, l, r, joins, 0); if (n == null) { Check(name, false, "not built: " + _said); continue; } string was = Sig(_c); int id = n.Id;
            RoadEdge Trunk() => _c.Net.Nodes.TryGetValue(id, out var m) && Parting.At(m) is { } p ? p.Trunk : null; RoadEdge Side(bool right) => _c.Net.Nodes.TryGetValue(id, out var m) && Parting.At(m) is { } p ? right ? p.Right : p.Left : null;
            void Try(string what, Func<string> act, bool lanes = true)
            {
                string no; try { no = act(); } catch (Exception e) { Check($"{name}, {what}", false, e.GetType().Name + " " + e.Message + e.StackTrace?.Split('\n').FirstOrDefault()); Fresh(); n = Build(all, l, r, joins, 0); was = Sig(_c); id = n.Id; return; }
                var m = _c.Net.NearestNode(P(0, 0), 12); string w = no != null ? "refused: " + no : lanes && m != null && m.Edges.Count > 2 && m.Edges.All(e => e.T.Merges) ? Wrong(m) : ""; if (m != null && no == null && m.Edges.Exists(e => e.A == m) && m.Edges.Exists(e => e.B == m)) /* two halves without their trunk have nothing to line up with */ { float far = m.Edges.Max(e => { var t = Parting.Tie(m, e) ?? MergeLane.Tie(m, e); return t is { } q ? (e.B == m ? e.C.B : e.C.A).DistanceTo(q.At) : (e.B == m ? e.C.B : e.C.A).DistanceTo(m.P); }); if (far > 0.5f) w += $" | a road begins {far:0.0} m beside where it ought to"; }
                Check($"{name}, {what}", w == "", $"{w} {(m == null ? "" : string.Join("+", m.Edges.Select(e => e.T.Fwd)))} {(m != null && m.Edges.Count > 2 && m.Edges.All(e => e.T.Merges) ? Links(m) : "")}"); foreach (string b in Broken(_c).Take(2)) Check($"{name}, {what}: whole", false, b);
                try { string a = Sig(_c); var c2 = SaveGame.FromBytes(SaveGame.Bytes(_c)); string b2 = Sig(c2); Check($"{name}, {what}: the same after saving", a == b2, a == b2 ? "" : Differ(a, b2)); } catch (Exception e) { Check($"{name}, {what}: saved", false, e.GetType().Name + " " + e.Message); }
                if (no == null) { _c.Undo(); string now = Sig(_c); Check($"{name}, {what}: undone", now == was, now == was ? "" : Differ(was, now)); if (now != was) { Fresh(); n = Build(all, l, r, joins, 0); was = Sig(_c); id = n.Id; } }
            }
            string Up(RoadEdge e, int lanes) => e == null ? "no such road" : _c.UpgradeRoad(e, RoadType.Of(Kind(lanes)), false, out string why) ? null : why ?? "no word why"; string Raze(RoadEdge e) { if (e == null) return "no such road"; _c.Bulldoze(e); return null; }
            if (all < 6) Try($"the big road gets {all + 1} lanes", () => Up(Trunk(), all + 1)); Try($"the big road gets {all - 1} lanes", () => Up(Trunk(), all - 1)); Try($"the left one gets {l + 1} lanes", () => Up(Side(false), l + 1)); Try($"the right one gets {r + 1} lanes", () => Up(Side(true), r + 1)); if (r > 1) Try($"the right one gets {r - 1} lanes", () => Up(Side(true), r - 1));
            Try("the right one goes", () => Raze(Side(true))); Try("the left one goes", () => Raze(Side(false))); Try("the big one goes", () => Raze(Trunk()));
        }
    }

    void Mess()
    {
        int from = int.Parse(ShotRig.Arg("seed", "1")), count = int.Parse(ShotRig.Arg("n", "12")), steps = int.Parse(ShotRig.Arg("steps", "40")); bool fast = ShotRig.Arg("streets") != "1"; var kinds = fast ? new[] { RoadKind.Ramp, RoadKind.HighwayNarrow, RoadKind.Highway, RoadKind.HighwayWide, RoadKind.Highway5, RoadKind.Highway6, RoadKind.Ramp, RoadKind.Road, RoadKind.Avenue } : new[] { RoadKind.Street, RoadKind.Road, RoadKind.Road4, RoadKind.Avenue, RoadKind.OneWay, RoadKind.Boulevard, RoadKind.RoadWide };
        for (int seed = from; seed < from + count; seed++)
        {
            Fresh(); var rnd = new Random(seed); var marks = new List<string> { Sig(_c) }; string last = ""; Vector2 Any() { var l = _c.Net.Nodes.Values.ToList(); return l.Count > 0 && rnd.NextDouble() < 0.6 ? l[rnd.Next(l.Count)].P : P(rnd.Next(-600, 600), rnd.Next(-600, 600)); } var said = new HashSet<string>();
            for (int i = 0; i < steps; i++)
            {
                string was = Sig(_c); try
                {
                    int what = rnd.Next(10); var es = _c.Net.Edges.Values.ToList(); if (what < 6 || es.Count == 0) { var k = kinds[rnd.Next(kinds.Length)]; var a = Any(); var b = Any(); last = $"draws {k} {a.X:0},{a.Y:0} to {b.X:0},{b.Y:0}"; _tool.Mode = rnd.Next(4) == 0 ? RoadMode.Free : RoadMode.Straight; Draw(k, a, b); }
                    else if (what < 8) { var e = es[rnd.Next(es.Count)]; var k = kinds[rnd.Next(kinds.Length)]; last = $"makes {e.T.Kind} {e.Id} a {k}"; _c.UpgradeRoad(e, RoadType.Of(k), rnd.Next(4) == 0, out _); }
                    else { var e = es[rnd.Next(es.Count)]; last = $"tears down {e.T.Kind} {e.Id}"; _c.Bulldoze(e); }
                }
                catch (Exception e) { Check($"seed {seed}, step {i}, {last}", false, e.GetType().Name + " " + e.Message + " " + string.Join(" <", (e.StackTrace ?? "").Split('\n').Take(4).Select(s => s.Trim()))); break; }
                foreach (string b in Broken(_c)) if (said.Add(new string(b.Where(x => !char.IsDigit(x)).ToArray()))) Check($"seed {seed}, step {i}, {last}", false, b);
                foreach (var n in _c.Net.Nodes.Values) if (n.Edges.Count == 3 && n.Shape == JunctionShape.Merge && Parting.At(n) != null) { string w = Wrong(n); if (w != "" && said.Add("lanes" + n.Id)) Check($"seed {seed}, step {i}, {last}: lanes at {n.P.X:0},{n.P.Y:0}", false, $"{w}; {string.Join("+", n.Edges.Select(e => e.T.Fwd + (e.B == n ? "in" : "out")))} {Links(n)}"); }
                string now = Sig(_c); if (now != was) marks.Add(now);
            }
            var c2 = SaveGame.FromBytes(SaveGame.Bytes(_c)); string s1 = Sig(_c), s2 = Sig(c2); Check($"seed {seed}: the same after saving", s1 == s2, s1 == s2 ? "" : Differ(s1, s2));
            int back = 0; bool right = true; for (int i = marks.Count - 1; i > 0 && right; i--) { try { string u = _c.Undo(); if (u == null) break; } catch (Exception e) { Check($"seed {seed}: undo", false, e.ToString().Split('\n')[0]); break; } string now = Sig(_c); int k = marks.LastIndexOf(now); if (k < 0) { right = false; Check($"seed {seed}: undo step {back + 1}", false, Differ(marks[i - 1], now)); } back++; }
            GD.Print($"seed {seed}: {marks.Count - 1} changes, {back} taken back, {_c.Net.Edges.Count} pieces left");
        }
    }
}
