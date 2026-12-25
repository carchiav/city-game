using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Two offramps that end together where a one-way road begins, built with the road tool as a player does it: which angles, road types and orders of building work, and that nobody can drive the wrong way. Headless. --v 1 lists every try.</summary>
public partial class TwoRamps : Node3D
{
    City _c; RoadTool _t; RoadView _view; string _said = ""; int _bad; static Vector2 P(float x, float z) => new(4000 + x, 4000 + z); static readonly bool Talk = ShotRig.Arg("v") == "1";
    void Fresh() { _t?.Exit(); _view?.QueueFree(); _c = new City { Money = 5e8 }; _c.Free = true; Array.Fill(_c.Hf.H, 20); _view = new RoadView(); AddChild(_view); _view.Init(_c.Net, _c.Hf); _t = new RoadTool(_c, _view, this, (s, k) => _said += (_said == "" ? "" : " / ") + s); }
    /// <summary>One pull with the tool. Says what the game said when nothing was built.</summary>
    string Pull(RoadKind k, RoadMode m, params Vector2[] p) { int was = _c.Net.Edges.Values.Count(e => e.T.Kind == k); float len = _c.Net.Edges.Values.Where(e => e.T.Kind == k).Sum(e => e.Length); _said = ""; _t.Kind = k; _t.Mode = m; _t.Exit(); foreach (var q in p) { _t.Hover(q, false); _t.Click(q, true); _t.Click(q, false); } _t.Exit(); return _c.Net.Edges.Values.Where(e => e.T.Kind == k).Sum(e => e.Length) > len + 5 ? null : _said == "" ? "nothing built" : _said; }
    static Vector2 Round(float deg, float r) => P(-r * MathF.Cos(Mathf.DegToRad(deg)), r * MathF.Sin(Mathf.DegToRad(deg)));
    /// <summary>What is wrong with the junction: every ramp must lead into the road, and nothing out of it.</summary>
    string Look(RoadKind road)
    {
        var n = _c.Net.NearestNode(P(0, 0), 12, x => x.Edges.Any(e => e.T.Kind == road) && x.Edges.Any(e => e.T.IsRamp)); if (n == null) return "road and ramps are not joined"; int ramps = n.Edges.Count(e => e.T.IsRamp); if (ramps != 2) return $"{ramps} ramps at the junction"; int o = Array.FindIndex(n.Legs, l => l.E.T.Kind == road); if (o < 0 || !n.Legs[o].CanLeave) return "the road does not lead away";
        for (int i = 0; i < n.Legs.Length; i++) for (int j = 0; j < n.Legs.Length; j++) { if (i == j) continue; bool go = n.Legs[i].CanArrive && n.Legs[j].CanLeave && n.May(i, j), want = n.Legs[i].E.T.IsRamp && j == o; if (go != want) return $"{n.Legs[i].E.T.Kind} to {n.Legs[j].E.T.Kind} is {(go ? "open" : "shut")}"; }
        return null;
    }
    public override void _Ready() { try { string part = ShotRig.Arg("part", "angles"); if (part == "highways") Highways(); else if (part == "traffic") Traffic_(); else if (part == "speed") Speed(); else if (part == "lanes") LanesOn(); else if (part == "saved") Saved(); else Run(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "TWO RAMPS GOOD" : $"FOUND {_bad} PROBLEMS"); GetTree().Quit(); }
    void Run()
    {
        var pairs = new (float a, float b)[] { (12, -12), (20, -20), (35, -35), (60, -60), (90, -90), (0, 30), (0, 60), (0, 90), (0, -45), (15, 45), (30, 75) };
        foreach (var road in new[] { RoadKind.OneWay, RoadKind.OneWay3, RoadKind.AngledOneWay }) foreach (var mode in new[] { RoadMode.Straight, RoadMode.Curve }) foreach (int order in new[] { 0, 1, 2 })
        {
            int ok = 0; var no = new List<string>(); foreach (var (a, b) in pairs)
            {
                Fresh(); string why = null; void Do(string what, string w) { why ??= w == null ? null : $"{what}: {w}"; } void Road() => Do("road", Pull(road, RoadMode.Straight, P(0, 0), P(240, 0))); void Ramp(string n, float deg) => Do(n, Pull(RoadKind.Ramp, mode, Round(deg, 220), P(0, 0)));
                if (order == 0) { Road(); Ramp("first ramp", a); Ramp("second ramp", b); } else if (order == 1) { Ramp("first ramp", a); Ramp("second ramp", b); Road(); } else { Ramp("first ramp", a); Road(); Ramp("second ramp", b); }
                why ??= Look(road); if (why == null) ok++; else no.Add($"{a}/{b} {why}"); if (why == null) { string before = Mark(); _c.Undo(); _c.Undo(); _c.Undo(); if (_c.Net.Edges.Count != 0) { no.Add($"{a}/{b} undo leaves {_c.Net.Edges.Count}"); } }
            }
            string say = $"{road}, {mode}, {new[] { "road first", "road last", "road in between" }[order]}: {ok} of {pairs.Length}"; if (ok < pairs.Length) _bad++; GD.Print((ok == pairs.Length ? "GOOD  " : "BAD   ") + say + (no.Count > 0 ? "\n        " + string.Join("\n        ", no.GroupBy(x => x[(x.IndexOf(' ') + 1)..]).Select(g => $"{g.Key}   at {string.Join(" ", g.Select(x => x[..x.IndexOf(' ')]))}")) : ""));
        }
    }
    /// <summary>Ramps that leave real highways. Two highways lie at random around the beginning of the road; where each ramp can be built alone, both have to be possible together, whatever is built first.</summary>
    void Highways()
    {
        var road = Enum.Parse<RoadKind>(ShotRig.Arg("road", "OneWay")); var main = Enum.Parse<RoadKind>(ShotRig.Arg("main", "Highway")); int want = int.Parse(ShotRig.Arg("n", "120")), seed = int.Parse(ShotRig.Arg("seed", "1")); var rnd = new Random(seed); float U(float a, float b) => a + (b - a) * (float)rnd.NextDouble(); var no = new List<string>(); int tried = 0, both = 0, good = 0; var alone = new Dictionary<string, int>();
        for (int t = 0; t < 4000 && both < want; t++)
        {
            (Vector2 from, Vector2 a, Vector2 b) One() { float th = U(95, 265), r = U(130, 320); var p = new Vector2(r * MathF.Cos(Mathf.DegToRad(th)), r * MathF.Sin(Mathf.DegToRad(th))); var dir = (-p).Normalized().Rotated(Mathf.DegToRad(U(12, 75)) * (rnd.Next(2) == 0 ? 1 : -1)); return (P(p.X, p.Y), P(p.X - dir.X * 200, p.Y - dir.Y * 200), P(p.X + dir.X * 420, p.Y + dir.Y * 420)); }
            var A = One(); var B = One(); float slip = float.Parse(ShotRig.Arg("slip", "0"), System.Globalization.CultureInfo.InvariantCulture); var off = Vector2.Right.Rotated(U(0, 6.28f)) * slip; bool Hits(Vector2 a, Vector2 b, Vector2 c, Vector2 e) => Geometry2D.SegmentIntersectsSegment(a, b, c, e).VariantType != Variant.Type.Nil; float Far(Vector2 q, (Vector2 from, Vector2 a, Vector2 b) h) => q.DistanceTo(Geometry2D.GetClosestPointToSegment(q, h.a, h.b)); if (Hits(A.a, A.b, B.a, B.b) || Hits(A.a, A.b, P(-10, 0), P(260, 0)) || Hits(B.a, B.b, P(-10, 0), P(260, 0)) || Far(P(0, 0), A) < 45 || Far(P(0, 0), B) < 45 || Far(B.from, A) < 60 || Far(A.from, B) < 60 || Hits(A.from, P(0, 0), B.a, B.b) || Hits(B.from, P(0, 0), A.a, A.b)) continue; /* a ramp never crosses a highway on the level */ tried++;
            string Build(string order)
            {
                Fresh(); if (Pull(main, RoadMode.Straight, A.a, A.b) is { } w0) return "first highway: " + w0; if (Pull(main, RoadMode.Straight, B.a, B.b) is { } w1) return "second highway: " + w1;
                foreach (char ch in order) { var why = ch == 'r' ? Pull(road, RoadMode.Straight, P(0, 0), P(240, 0)) : Pull(RoadKind.Ramp, RoadMode.Curve, (ch == 'a' ? A : B).from, P(0, 0) + (ch == order.Replace("r", "")[0] ? Vector2.Zero : off)); if (why != null) return $"{(ch == 'r' ? "road" : ch == order.Replace("r", "")[0] ? "first ramp" : "second ramp")}: {why}"; } return order.Length == 3 ? Look(road) : null;
            }
            var wa = Build("ra"); var wb = Build("rb"); if ((wa ?? wb) is { } single) { alone[single] = alone.GetValueOrDefault(single) + 1; continue; }
            both++; var w = new[] { "rab", "rba", "abr", "bar", "arb" }.Select(o => (o, why: Build(o))).ToList(); if (w.All(q => q.why == null)) good++; else foreach (var g in w.Where(q => q.why != null).GroupBy(q => q.why)) no.Add($"{g.Key}|{string.Join(",", g.Select(q => q.o))} #{t} A {A.from.X - 4000:0},{A.from.Y - 4000:0} dir {(A.b - A.a).Normalized()} B {B.from.X - 4000:0},{B.from.Y - 4000:0} dir {(B.b - B.a).Normalized()}");
        }
        if (good < both) _bad++; GD.Print($"{(good == both ? "GOOD " : "BAD  ")} {road} from two {main}: {tried} places tried, {both} where each ramp fits alone, {good} of those with both ramps in every order"); foreach (var g in no.GroupBy(q => q.Split('|')[0]).OrderByDescending(g => g.Count())) { GD.Print($"   at {g.Count()}x {g.Key}"); foreach (var q in g.Take(3)) GD.Print($"   at      {q.Split('|')[1]}"); }
        GD.Print("   at alone it fails with: " + string.Join("; ", alone.OrderByDescending(q => q.Value).Take(8).Select(q => $"{q.Value}x {q.Key}")));
    }
    /// <summary>Homes in two places, each with a ramp of its own into the same one-way road, and all the jobs behind that road. What the statistics send over it, with one ramp and with both, and what happens with everything the wrong way round. --save file keeps the city.</summary>
    static readonly RoadKind Behind = Enum.Parse<RoadKind>(ShotRig.Arg("behind", "OneWay"));
    static readonly float Side = float.Parse(ShotRig.Arg("side", "420"));
    void Traffic_()
    {
        BuildingFactory.Init(); void Check(string n, bool ok, string more) { if (!ok) _bad++; GD.Print($"{(ok ? "GOOD " : "BAD  ")} {n}: {more}"); }
        void Town(string ramps, bool back)
        {
            Fresh(); _c.CivicSize = BuildingFactory.CivicSize; _c.NameMaker = Names.Make; _c.NextEvent = 1e9; _c.ChapterNo = City.Chapters.Length; _c.Prepare(); void R(RoadKind k, float x0, float z0, float x1, float z1) => SimTest.Road(_c, k, P(x0, z0), P(x1, z1));
            foreach (int q in new[] { -1, 1 }) { R(RoadKind.Road4, -1000, q * Side, -360, q * Side); R(RoadKind.Road4, -1000, q * Side, -1000, q * 800); R(RoadKind.Road4, -1000, q * 800, 900, q * 800); R(RoadKind.Road4, 900, q * 800, 900, 0); } R(RoadKind.Road4, 300, 0, 900, 0);
            var no = Pull(Behind, RoadMode.Straight, back ? P(300, 0) : P(0, 0), back ? P(0, 0) : P(300, 0)); if (ShotRig.Arg("bus") == "1") foreach (var e in _c.Net.Edges.Values.Where(e => e.T.Kind == Behind)) e.Opt |= RoadOpt.BusLane; foreach (char r in ramps) { float z = r == 'a' ? -Side : Side; no ??= back ? Pull(RoadKind.Ramp, RoadMode.Curve, P(-360, z), P(0, 0)) : Pull(RoadKind.Ramp, RoadMode.Curve, P(-360, z), P(0, 0)); } if (no != null) { _bad++; GD.Print($"BAD   {ramps} {back}: " + no); }
            int Put(CityGame.Look k, float x0, float x1, float z, int w) { int n = 0; for (float a = x0; a <= x1; a += 45) foreach (int side in new[] { -1, 1 }) { var b = _c.PlaceFree(k, 5, 2, n & 7, P(a, z + side * 26), side > 0 ? -MathF.PI / 2 : MathF.PI / 2, w, 4, false); if (b == null) continue; b.State = BuildState.Active; b.Occupancy = 0.9f; b.Progress = 1; n++; } return n; }
            int h = Put(CityGame.Look.ApartmentTower, -960, -480, -Side, 4) + Put(CityGame.Look.ApartmentTower, -960, -480, Side, 4), j = Put(CityGame.Look.OfficeTower, 350, 850, 0, 4); for (int i = 0; i < 12; i++) { _c.StepDay(); _c.TrafficDone(); while (_c.Current is { } l) _c.Answer(l, 0); if (_c.Money < 5e7) _c.Money = 5e8; } if (Talk) GD.Print($"      {h} towers of homes, {j} of offices, {_c.Population} people");
        }
        (float a, float b, float road, float wrong, string cap) Count()
        {
            var n = _c.Net.NearestNode(P(0, 0), 12); var one = _c.Net.Edges.Values.First(e => e.T.Kind == Behind && MathF.Abs(e.C.At(e.Length / 2).Y - 4000) < 5); var ramps = _c.Net.Edges.Values.Where(e => e.T.IsRamp).ToList(); RoadEdge At(int side) => ramps.FirstOrDefault(e => (e.B == n || e.A == n) && MathF.Sign(e.C.At(e.Length / 2).Y - 4000) == side); float Cars(RoadEdge e) => e == null ? 0 : e.Cars[0]; var q = new float[n.Legs.Length]; var cap = new float[q.Length]; for (int i = 0; i < q.Length; i++) if (n.Legs[i].CanArrive) q[i] = Junctions.Flow(n.Legs[i].E, n.Legs[i].Way, 8); Junctions.Capacity(n, q, cap);
            return (Cars(At(-1)), Cars(At(1)), one.Cars[0], ramps.Append(one).Distinct().Sum(e => e.Cars[1]), string.Join(", ", n.Legs.Select((l, i) => $"{l.E.T.Kind} {(l.CanArrive ? $"in {q[i]:0} of {cap[i]:0}/h, queue {l.E.Queue[l.Way]:0}" : "out")}")) + $"; through the junction {n.Legs.Where(l => l.CanArrive).Sum(l => l.E.Now.Out[l.Way]):0}/h at {_c.Hour:0.0}, most in the plan {n.PlanFactor:0.00}; {n.Shape}, {n.Control}");
        }
        foreach (var (a, b) in new[] { (25f, -25f), (40, -40), (0, 50), (90, -90) }) { Fresh(); Pull(RoadKind.OneWay, RoadMode.Straight, P(0, 0), P(240, 0)); foreach (float g in new[] { a, b }) { var l = new List<Curve2> { Curve2.Line(Round(g, 220), P(0, 0)) }; var pl = _c.Planner.Plan(l, RoadType.Of(RoadKind.Ramp), 0, 0); if (pl.Ok) _c.BuildRoad(pl); else GD.Print("      " + pl.Error); } var n = _c.Net.NearestNode(P(0, 0), 12); var q = n.Legs.Select(z => z.CanArrive ? 400f : 0).ToArray(); var cap = new float[q.Length]; Junctions.Capacity(n, q, cap); GD.Print($"      ramps at {a} and {b} degrees to the road: room for {string.Join(" and ", n.Legs.Select((z, i) => (z, i)).Where(z => z.z.CanArrive).Select(z => $"{cap[z.i]:0}"))} an hour, {n.Shape}"); }
        Town("a", false); var one1 = Behind == RoadKind.Ramp ? (a: _c.Net.Edges.Values.Where(e => e.T.IsRamp).Max(e => e.Cars[0]), b: 0f, road: _c.Net.Edges.Values.Where(e => e.T.IsRamp).Max(e => e.Cars[0]), wrong: 0f, cap: "") : Count(); /* two ramps end to end are one road, without a junction */ GD.Print($"      one ramp: {one1.a:0} cars a day on it, {one1.road:0} on the road. {one1.cap}"); Town("ab", false); var two = Count(); GD.Print($"      two ramps: {two.a:0} and {two.b:0}, {two.road:0} on the road. {two.cap}"); if (ShotRig.Arg("save") is { Length: > 0 } file) { SaveGame.Save(_c, file)?.Wait(); GD.Print("GOOD  saved to " + SaveGame.Dir); }
        { var n = _c.Net.NearestNode(P(0, 0), 12); var line = new List<string>(); foreach (int h in new[] { 6, 7, 8, 9, 10, 12 }) { _c.Clock = Math.Floor(_c.Clock / 24) * 24 + h; _c.WarmUp(); line.Add($"{h}: {n.Legs.Where(l => l.CanArrive).Sum(l => l.E.Now.Out[l.Way]):0}/h, {n.Legs.Where(l => l.CanArrive).Sum(l => l.E.Now.Queue[l.Way]):0} waiting"); } GD.Print("      ramps through the morning, " + string.Join("; ", line)); }
        Check("both ramps are used", two.a > 200 && two.b > 200, $"{two.a:0} and {two.b:0} cars a day"); Check("what comes off the ramps is what the road carries", MathF.Abs(two.a + two.b - two.road) < two.road * 0.02f + 2, $"{two.a + two.b:0} against {two.road:0}"); Check("the second ramp brings its own traffic", two.road > one1.road * 1.3f, $"{one1.road:0} with one, {two.road:0} with both"); Check("nobody drives against the arrows", two.wrong == 0, $"{two.wrong:0} cars"); Check("no jam from the junction itself", !two.cap.Contains("queue") || _c.Net.NearestNode(P(0, 0), 12).Legs.All(l => !l.CanArrive || l.E.Queue[l.Way] < 20), two.cap);
        Town("ab", true); var rev = Count(); Check("a one-way road that comes the other way takes nothing from the ramps", rev.a + rev.b + rev.road + rev.wrong == 0, $"{rev.a:0}, {rev.b:0}, {rev.road:0}, {rev.wrong:0} cars");
    }
    /// <summary>How long the tool thinks about a ramp that ends at a street in a big city. --city file</summary>
    void Speed()
    {
        BuildingFactory.Init(); _c = SaveGame.Load(ShotRig.Arg("city")); _c.Free = true; _c.CivicSize = BuildingFactory.CivicSize; _view = new RoadView(); AddChild(_view); _view.Init(_c.Net, _c.Hf); _t = new RoadTool(_c, _view, this, (s, k) => _said = s) { Kind = RoadKind.Ramp, Mode = RoadMode.Curve }; var rnd = new Random(3); var ends = _c.Net.Nodes.Values.Where(n => n.Legs.Length > 0 && !n.Outside && n.Legs.All(l => !l.E.T.Fast)).OrderBy(n => n.Id).ToList(); var ms = new List<double>(); var w = new System.Diagnostics.Stopwatch();
        for (int i = 0; i < 300; i++) { var n = ends[rnd.Next(ends.Count)]; var from = n.P + Vector2.Right.Rotated((float)rnd.NextDouble() * 6.28f) * 230; _t.Exit(); _t.Hover(from, false); _t.Click(from, true); _t.Click(from, false); w.Restart(); _t.Hover(n.P, false); w.Stop(); ms.Add(w.Elapsed.TotalMilliseconds); } ms.Sort(); GD.Print($"GOOD  one look at a ramp in {_c.Name}: middle {ms[150]:0.0} ms, slowest 5% {ms[285]:0.0} ms, worst {ms[^1]:0.0} ms"); _t.Exit();
    }
    static (float sum, string text) Room(RoadNode n, params float[] want) { var q = new float[n.Legs.Length]; var cap = new float[q.Length]; int a = 0; for (int i = 0; i < q.Length; i++) if (n.Legs[i].CanArrive) q[i] = want[a++ % want.Length]; Junctions.Capacity(n, q, cap); return (q.Zip(cap, MathF.Min).Sum(), string.Join(" + ", Enumerable.Range(0, q.Length).Where(i => n.Legs[i].CanArrive).Select(i => $"{q[i]:0} of {cap[i]:0}"))); }
    /// <summary>Two ramps into a road with one lane, two or three: no more may get through in an hour than the lanes behind the junction take, and nothing is held back that fits.</summary>
    void LanesOn()
    {
        BuildingFactory.Init(); foreach (var (name, kind, bus, lanes) in new[] { ("another ramp, one lane", RoadKind.Ramp, false, 1), ("one-way with a bus lane, one lane left", RoadKind.OneWay, true, 1), ("one-way, two lanes", RoadKind.OneWay, false, 2), ("wide one-way, three lanes", RoadKind.OneWay3, false, 3) }) foreach (float deg in new[] { 25f, 40 })
        {
            Fresh(); foreach (var (from, to, k) in new[] { (P(0, 0), P(240, 0), kind), (Round(deg, 220), P(0, 0), RoadKind.Ramp), (Round(-deg, 220), P(0, 0), RoadKind.Ramp) }) { var pl = _c.Planner.Plan(new List<Curve2> { Curve2.Line(from, to) }, RoadType.Of(k), 0, 0); if (!pl.Ok) { GD.Print($"GOOD? {name}, ramps at {deg:0}: not allowed, {pl.Error}"); continue; } _c.BuildRoad(pl); } if (_c.Net.NearestNode(P(0, 0), 12) is not { } at || at.Legs.Length != 3) continue;
            var n = at; var o = n.Legs.First(l => l.CanLeave).E; if (bus) o.Opt |= RoadOpt.BusLane; float most = Junctions.Sat * lanes; foreach (var want in new[] { new[] { 200f, 200 }, new[] { 100f, 600 }, new[] { 600f, 600 }, new[] { 1200f, 1200 }, new[] { 1200f, 300 } }) { float all = want.Sum(w => MathF.Min(w, Junctions.Sat)); var (sum, text) = Room(n, want); bool ok = o.CarLanes(0) == lanes && sum <= most + 1 && sum >= MathF.Min(all, most * 0.94f) - 1; if (!ok) _bad++; GD.Print($"{(ok ? "GOOD " : "BAD  ")} {name}, ramps at {deg:0}: {text} = {sum:0} an hour, the road takes {most:0} ({n.Shape}, {n.Control})"); }
        }
    }
    /// <summary>Places in a saved city where only ramps run into one road, and what gets through at 8 and at 17. --city file</summary>
    void Saved()
    {
        BuildingFactory.Init(); _c = SaveGame.Load(ShotRig.Arg("city")); _c.TrafficNow(); int all = 0, narrow = 0, over = 0; foreach (var n in _c.Net.Nodes.Values.Where(n => n.Legs.Length > 2 && n.Legs.Count(l => l.CanLeave) == 1 && n.Legs.All(l => l.CanLeave != l.CanArrive && (l.CanLeave || l.E.T.IsRamp)))) { all++; var o = n.Legs.First(l => l.CanLeave); int on = Math.Max(1, o.E.CarLanes(1 - o.Way)); if (on >= n.Legs.Length - 1) continue; narrow++; foreach (int h in new[] { 8, 17 }) { var (sum, text) = Room(n, n.Legs.Where(l => l.CanArrive).Select(l => Junctions.Flow(l.E, l.Way, h)).ToArray()); if (sum > on * Junctions.Sat) over++; GD.Print($"  GOOD? {n.P.X:0},{n.P.Y:0} {n.Control} into {o.E.T.Kind}, {on} lane, at {h}: {text} = {sum:0}"); } }
        GD.Print($"GOOD  {_c.Name}: {all} places where only ramps meet, {narrow} with fewer lanes behind, {over} times more than fits");
    }
    string Mark() => $"{_c.Net.Edges.Count}/{_c.Net.Nodes.Count}/{_c.Net.Edges.Values.Sum(e => e.Length):0.0}";
}