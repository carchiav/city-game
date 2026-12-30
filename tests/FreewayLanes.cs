using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>
/// Lanes where freeways and ramps part or come together, also between highways of different width: what they do by themselves, joining them by hand, undo, saves, routes and numbers, the lines on the asphalt, the
/// tool, and whether cars drive that way. On a made map. --part rules|lines|tool|cars|look (the first three when left out; look needs a window, --out folder).
/// </summary>
public partial class FreewayLanes : Node3D
{
    int _bad; City _c; void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    static Vector2 P(float x, float z) => new(4096 + x, 4096 + z); SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    static bool Part(string p, bool always = true) => ShotRig.Arg("part") is "" or null ? always : ShotRig.Arg("part") == p;
    /// <summary>One place: a highway that comes, one that goes on, and a ramp beside it. Where it lies, and what its lanes should do by themselves: highway that comes, then the ramp if it joins.</summary>
    readonly record struct Spot(string Name, RoadKind In, RoadKind Out, bool Joins, float Z, bool Lane, string Want);
    static readonly Spot[] Spots =
    {
        new("three lanes part into two and an exit", RoadKind.Highway, RoadKind.HighwayNarrow, false, -1500, false, "0>on.0 1>on.1 2>ramp.0"),
        new("two lanes and an onramp become three", RoadKind.HighwayNarrow, RoadKind.Highway, true, -1100, false, "0>on.0 1>on.1 | 0>on.2"),
        new("four lanes part into two and an exit", RoadKind.HighwayWide, RoadKind.HighwayNarrow, false, -700, false, "0>on.0 1>on.1 2>on.1 3>ramp.0"),
        new("an exit without a lane of its own", RoadKind.Highway, RoadKind.Highway, false, -300, false, "0>on.0 1>on.1 2>on.2 2>ramp.0"),
        new("an exit from a merge lane", RoadKind.Highway, RoadKind.Highway, false, 100, true, "0>on.0 1>on.1 2>on.2 3>ramp.0"),
        new("an onramp into a merge lane", RoadKind.Highway, RoadKind.Highway, true, 500, true, "0>on.0 1>on.1 2>on.2 | 0>on.3"),
        new("an onramp without a lane of its own", RoadKind.HighwayNarrow, RoadKind.HighwayNarrow, true, 900, false, "0>on.0 1>on.1 | 0>on.1"),
    };

    bool Lay(RoadKind k, Vector2 a, Vector2 b) { var p = _c.Planner.Plan(new List<Curve2> { Curve2.Line(a, b) }, RoadType.Of(k), 0, 0); if (p.Ok && _c.BuildRoad(p) != null) return true; Check($"{k} is built", false, p.Error); return false; }
    RoadNode Build(Spot s)
    {
        var at = P(0, s.Z); var d = new Vector2(1, 0); if (s.In == s.Out) { if (!Lay(s.In, P(-600, s.Z), P(600, s.Z))) return null; } else if (!Lay(s.In, P(-600, s.Z), at) || !Lay(s.Out, at, P(600, s.Z))) return null;
        var tie = MergeLane.Tie(at, d, 0, RoadType.Of(s.Joins ? s.Out : s.In), 1, s.Lane); var far = P(s.Joins ? -260 : 260, s.Z + 90); var way = s.Joins ? PathMaker.Slip(far, null, null, tie.At, tie.Dir, tie) : PathMaker.Slip(tie.At, tie.Dir, tie, far, null, null); if (way == null) { Check(s.Name, false, "no way for the ramp"); return null; }
        var p = _c.Planner.Plan(way, RoadType.Of(RoadKind.Ramp), 0, 0, s.Joins ? null : at, s.Joins ? at : null); if (!p.Ok || _c.BuildRoad(p) == null) { Check(s.Name, false, "the ramp: " + p.Error); return null; }
        var n = At(s); if (n == null) { Check(s.Name, false, "the three roads are not joined"); return null; } if (s.Lane) foreach (var r in City.RampsAt(n).ToArray()) if (_c.SetMergeLane(n, r, 200, true) is { } why) Check(s.Name, false, why); return At(s);
    }
    RoadNode At(Spot s) => _c.Net.NearestNode(P(0, s.Z), 4, n => n.Legs.Length > 2);
    static int Come(RoadNode n) => Array.FindIndex(n.Legs, l => l.CanArrive && !l.E.T.IsRamp); static int On(RoadNode n) => Array.FindIndex(n.Legs, l => l.CanLeave && !l.E.T.IsRamp); static int Ramp(RoadNode n) => Array.FindIndex(n.Legs, l => l.E.T.IsRamp);
    static string Say(RoadNode n)
    {
        string Arm(int i) => string.Join(" ", LaneRules.Of(n, i).OrderBy(k => k.Lane).ThenBy(k => k.To == n.Legs[Ramp(n)].E.Id).ThenBy(k => k.Into).Select(k => $"{k.Lane}>{(k.To == n.Legs[Ramp(n)].E.Id ? "ramp" : "on")}.{k.Into}")); return Arm(Come(n)) + (n.Legs[Ramp(n)].CanArrive ? " | " + Arm(Ramp(n)) : "");
    }
    static LaneLink Link(RoadNode n, int from, int lane, int to, int into) => new(n.Legs[from].E.Id, (sbyte)lane, n.Legs[to].E.Id, (sbyte)into);

    public override async void _Ready()
    {
        try
        {
            BuildingFactory.Init(); if (Part("rules")) await Rules(); if (Part("lines")) PaintTest(); if (Part("tool")) Tool(); if (Part("cars", false)) await Cars(); if (Part("look", false)) await Look();
        }
        catch (Exception e) { Check("ran to the end", false, e.ToString()); }
        GD.Print(_bad == 0 ? "FREEWAY LANES GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit();
    }

    async Task Rules()
    {
        _c = Checks.Flat(); _c.Free = true; foreach (var s in Spots)
        {
            var n = Build(s); if (n == null) continue; Check(s.Name, LaneRules.Freeway(n) && Say(n) == s.Want, $"{Say(n)}{(Say(n) == s.Want ? "" : " instead of " + s.Want)}, {n.Shape}, {n.Control}");
            Check("   every way that is open has a lane", Enumerable.Range(0, n.Legs.Length).Where(i => n.Legs[i].CanArrive).All(i => Enumerable.Range(0, n.Legs.Length).Where(j => n.Legs[j].CanLeave && n.May(i, j)).All(j => LaneRules.Usual(n, i).Any(k => k.To == n.Legs[j].E.Id))));
        }
        // The pictured kind: three lanes into two and an exit.
        var a = Spots[0]; var m = At(a); if (m == null) return; int c = Come(m), o = On(m), r = Ramp(m); string by = Say(m); float[] Room() { var q = m.Legs.Select(l => l.CanArrive ? 900f : 0).ToArray(); var cap = new float[q.Length]; Junctions.Capacity(m, q, cap); return cap; } float before = Room()[c];
        Check("the only lane into the ramp can't be taken away", _c.SetLink(m, Link(m, c, 2, r, 0), false) != null && Say(m) == by, Say(m)); Check("a second lane may take the exit", _c.SetLink(m, Link(m, c, 1, r, 0), true) == null && LaneRules.Of(m, c).Count(k => k.To == m.Legs[r].E.Id) == 2, Say(m)); m = At(a);
        Check("the middle lane only leaves", _c.SetLink(m, Link(m, c, 1, o, 1), false) == null && m.Linked(c) && m.May(c, o) && m.May(c, r), Say(m)); string set = Say(m); float after = Room()[c]; Check("fewer lanes that lead on carry less", after > 100 && after < before * 0.95f, $"{before:0} an hour before, {after:0} now"); Check("one lane leads on", LaneRules.Through(m, c) == 1, $"{LaneRules.Through(m, c)}");
        Check("against the arrows is not possible", !m.Legs[o].CanArrive && _c.SetLink(m, Link(m, o, 0, c, 0), true) != null, $"allowed {m.May(o, c)}, arrives {m.Legs[o].CanArrive}, answer {_c.SetLink(m, Link(m, o, 0, c, 0), true) ?? "none"}");
        _c.Undo(); m = At(a); Check("undo takes back the last change", LaneRules.Of(m, c).Contains(Link(m, c, 1, o, 1)) && m.Linked(c), Say(m)); _c.Undo(); m = At(a); Check("and the first", !m.Linked(c) && Say(m) == by, Say(m)); _c.SetLink(m, Link(m, c, 1, r, 0), true); _c.SetLink(At(a), Link(m, c, 1, o, 1), false); m = At(a); Check("set again", Say(m) == set, Say(m));
        // Saved and opened again.
        await SaveGame.Save(_c, "freeway lanes test"); var c2 = SaveGame.Load(System.IO.Path.Combine(SaveGame.Dir, "freeway lanes test.city")); var m2 = c2.Net.Nodes[m.Id]; Check("a saved city remembers it", m2.Links.OrderBy(k => (k.From, k.Lane, k.To, k.Into)).SequenceEqual(m.Links.OrderBy(k => (k.From, k.Lane, k.To, k.Into))) && Say(m2) == set, Say(m2));
        // Edits around it.
        var e = m.Legs[c].E; var mid = e.C.At(e.Length * 0.5f); _c.Net.Split(e, e.Length * 0.5f); _c.Net.Commit(); m = At(a); Check("the highway cut in two behind it keeps them", Say(m) == set, Say(m)); _c.Net.TryMerge(_c.Net.NearestNode(mid, 3)); _c.Net.Commit(); m = At(a); Check("joined up again as well", Say(m) == set, Say(m));
        Check("reset one road", _c.ClearLinks(m, m.Legs[Come(m)].E.Id) && Say(At(a)) == by, Say(At(a))); _c.Undo(); m = At(a); Check("undo brings the lanes back", Say(m) == set, Say(m)); _c.ClearLinks(m); Check("all by themselves again", At(a).Exits.Length == 0 && Say(At(a)) == by);
        // A merge lane that comes later has to lead somewhere.
        var x = Spots[3]; m = At(x); if (m == null) return; c = Come(m); r = Ramp(m); _c.SetLink(m, Link(m, c, 1, r, 0), true); m = At(x); var ramp = City.RampsAt(m).First(); var no = _c.SetMergeLane(m, ramp, 200, true); m = At(x); c = Come(m); Check("a merge lane added to lanes set by hand leads to the exit", no == null && m.Linked(c) && LaneRules.Of(m, c).Any(k => k.Lane == 3 && k.To == m.Legs[Ramp(m)].E.Id) && LaneRules.Of(m, c).Any(k => k.Lane == 1 && k.To == m.Legs[Ramp(m)].E.Id), $"{no} {Say(m)}");
        // An onramp sent past its own merge lane has to wait for gaps, and nobody else comes in its way in the merge lane.
        var y = Spots[5]; m = At(y); if (m == null) return; r = Ramp(m); o = On(m); Check("an onramp has its merge lane to itself", LaneRules.Free(m, r)); _c.SetLink(m, Link(m, r, 0, o, 2), true); m = At(y); _c.SetLink(m, Link(m, r, 0, o, 3), false); m = At(y); Check("sent into the lane beside it, it waits for gaps", !LaneRules.Free(m, r) && Say(m).EndsWith("| 0>on.2"), Say(m));
    }

    /// <summary>The lines on the asphalt, from the lanes: none lies across a lane, those at the edge are whole, and they reach from one road to the next.</summary>
    void PaintTest()
    {
        _c = Checks.Flat(); _c.Free = true; foreach (var s in Spots)
        {
            var n = Build(s); if (n == null) continue; Look("by itself"); int c = Come(n), r = Ramp(n), o = On(n); if (!s.Joins) _c.SetLink(n, Link(n, c, 1, r, 0), true); else _c.SetLink(n, Link(n, r, 0, o, 0), true); n = At(s); Look("by hand"); _c.ClearLinks(n); n = At(s);
            void Look(string how)
            {
                var l = LanePaint.Lines(n); int whole = l.Sum(x => x.S.Count(q => q is LanePaint.Style.White or LanePaint.Style.Yellow)), lane = l.Sum(x => x.S.Count(q => q == LanePaint.Style.Lane)); bool fine = l.All(x => x.P.All(p => p.IsFinite()) && x.Along[^1] > 5); var over = new List<string>();
                foreach (var x in l) for (int q = 0; q < x.S.Length; q++) if (x.S[q] is LanePaint.Style.White or LanePaint.Style.Yellow or LanePaint.Style.Lane) foreach (int i in Enumerable.Range(0, n.Legs.Length).Where(i => n.Legs[i].CanArrive)) foreach (var k in LaneRules.Of(n, i)) { int j = Array.FindIndex(n.Legs, z => z.E.Id == k.To && z.CanLeave); float d = Mid(i, k.Lane, j, k.Into, (x.P[q] + x.P[q + 1]) * 0.5f); if (d < 1.2f) over.Add($"{x.S[q]} {x.I}.{x.B}>{x.J}.{x.C} {d:0.0} m from the middle of {k.Lane}>{k.Into}"); }
                Check($"{s.Name}, {how}: lines", fine && whole > 20 && lane > 5, $"{l.Count} lines, {whole} solid pieces, {lane} of lane lines"); Check("   none across a lane", over.Count == 0, string.Join("; ", over.Distinct().Take(3)));
                var road = new RoadBuf(); RoadMesher.Node(road, n); var far = new RoadBuf { Far = true }; RoadMesher.Node(far, n); bool sound = road.I.Count % 3 == 0 && road.P.All(p => p.IsFinite()) && far.I.Count > 0 && far.I.Count < road.I.Count; Check("   the asphalt is whole", sound, $"{road.I.Count / 3} triangles near, {far.I.Count / 3} far");
            }
            float Mid(int i, int lane, int j, int into, Vector3 p)
            {
                var a = RoadTool.DotOf(n.Legs[i], lane, false, out var da); var d = RoadTool.DotOf(n.Legs[j], into, true, out var dd); Life.Curve(a, da, d, dd, out var b, out var e); float best = 99; for (int q = 0; q <= 60; q++) { var z = Life.Bez(a, b, e, d, q / 60f); best = Math.Min(best, new Vector2(z.X - p.X, z.Z - p.Z).Length()); } return best;
            }
        }
    }

    /// <summary>The tool itself: it finds the place anywhere on the long piece of asphalt, joins and parts lanes by clicks on their dots, and Backspace makes them automatic.</summary>
    void Tool()
    {
        _c = Checks.Flat(); _c.Free = true; var s = Spots[0]; var n = Build(s); if (n == null) return; var view = new RoadView(); AddChild(view); view.Init(_c.Net, _c.Hf); string said = ""; var t = new RoadTool(_c, view, this, (x, k) => said = x) { Mode = RoadMode.Junction, Control = RoadTool.ByHand };
        int c = Come(n), r = Ramp(n), o = On(n); Vector2 Dot(int leg, int lane, bool leaving) { var p = RoadTool.DotOf(n.Legs[leg], lane, leaving, out _); return new(p.X, p.Z); } void Click(Vector2 p) { t.Hover(p, false); t.Click(p, true); t.Click(p, false); }
        Click(Dot(c, 1, false)); Click(Dot(r, 0, true)); n = At(s); Check("two clicks join a lane to the ramp", LaneRules.Of(n, c).Contains(Link(n, c, 1, r, 0)), $"{Say(n)} {said}"); Click(Dot(o, 1, true)); n = At(s); Check("a click on the lane ahead parts them", !LaneRules.Of(n, c).Contains(Link(n, c, 1, o, 1)), $"{Say(n)} {said}"); t.Cancel(); t.Hover(n.Legs[r].At(n.Legs[r].Cut * 0.7f), false); t.Key(Key.Backspace); n = At(s); Check("Backspace makes them automatic, from far out on the asphalt", !n.Linked(Come(n)), $"{Say(n)} {said}"); t.Exit();
    }

    /// <summary>Cars at the place in the picture with the middle lane sent into the exit as well: everybody drives where their lane leads, nobody touches, and both lanes are used.</summary>
    async Task Cars()
    {
        Engine.MaxFps = 60; Game.TestCity = () => Checks.Flat(); var g = new Game(); AddChild(g); while (g.Life == null || g.Busy) await Frame(); _c = g.City; _c.Free = true; while (_c.Current is { } m0) { _c.Answer(m0, 0); await Frame(); } g.HoldHour = 11; var s = Spots[0]; var n = Build(s); if (n == null) return; bool hand = ShotRig.Arg("hand", "1") == "1"; int c = Come(n), r = Ramp(n), o = On(n); if (hand) { _c.SetLink(n, Link(n, c, 1, r, 0), true); n = At(s); }
        var house = _c.PlaceFree(CityGame.Look.ApartmentSlab, 5, 2, 7, P(-1500, 1500), 0, 4, 4, false); house.State = BuildState.Active; house.Occupancy = 1; for (int i = 0; i < 4; i++) await Frame(); GD.Print($"      {Say(n)}");
        Trip Way(int to) { var l = new List<int> { n.Legs[c].E.Id, n.Legs[to].E.Id }; return new Trip { Wealth = 2, Mode = Mode.Car, Purpose = Purpose.Work, Weight = 1, Edges = l.ToArray(), Dirs = l.Select((id, q) => (byte)(q == 0 ? n.Legs[c].Way : 1 - n.Legs[to].Way)).ToArray() }; }
        g.Life.Empty = true; g.Life.Clear(); g.Rig.Focus = new Vector3(4096, 14, 4096 + s.Z); g.Rig.Dist = 400; g.Rig.Jump(); _c.Paused = false; _c.Speed = 2; double now = 0, next = 0, secs = double.Parse(ShotRig.Arg("secs", "150")); int turn = 0, right = 0, wrong = 0; var over = new HashSet<Car>(); var before = new Dictionary<Car, (int edge, int lane)>(); var lanes = new Dictionary<string, int>(); var touch = new HashSet<(Car, Car)>(); var speed = new List<float>();
        while (now < secs)
        {
            await Frame(); while (_c.Current is { } m) _c.Answer(m, 0); float dt = g.Life.Moved; if (dt <= 0) continue; now += dt; if (now > next) { next = now + 1.6; var v = g.Life.Put(People.Of(_c, house, turn++ % 60), Way(turn % 3 == 0 ? r : o), turn % 12 == 0 ? VehicleKind.BoxTruck : VehicleKind.Sedan, 0, Math.Max(14, n.Legs[c].E.Length - 420) /* nearer to the camera, or it would be taken away at once */); if (v != null) v.V = 20; }
            foreach (var v in g.Life.Cars) { if (v.Gone) continue; speed.Add(v.V); if (v.Crossing) continue; bool known = before.TryGetValue(v, out var a); before[v] = (v.Edge, v.Lane); int i0 = known ? Array.FindIndex(n.Legs, l => l.E.Id == a.edge) : -1, i1 = Array.FindIndex(n.Legs, l => l.E.Id == v.Edge); /* where lanes run straight on nobody is ever "crossing", so look at the lane before and after */ if (i0 < 0 || i1 < 0 || i0 == i1 || !over.Add(v)) continue; bool ok = LaneRules.Of(n, i0).Any(k => k.Lane == a.lane && k.To == v.Edge && k.Into == v.Lane); if (ok) right++; else wrong++; string w = $"{a.lane}>{(i1 == r ? "ramp" : "on")}.{v.Lane}"; lanes[w] = lanes.GetValueOrDefault(w) + 1; }
            var l = g.Life.Cars.Where(v => !v.Gone && MathF.Abs(v.Pos.X - 4096) < 220).ToList(); for (int i = 0; i < l.Count; i++) for (int j = i + 1; j < l.Count; j++) { var d = l[j].Pos - l[i].Pos; var go = l[i].Dir; float along = MathF.Abs(d.Dot(go)), side = MathF.Abs(d.X * -go.Z + d.Z * go.X); if (along < (l[i].Len + l[j].Len) * 0.5f - 0.3f && side < 1.5f) touch.Add((l[i], l[j])); }
        }
        Check("cars drive where their lane leads", right > 40 && wrong <= right * 0.02f, $"{right} right, {wrong} not: {string.Join("  ", lanes.OrderBy(k => k.Key).Select(k => $"{k.Key} x{k.Value}"))}"); if (hand) Check("both lanes take the exit", lanes.GetValueOrDefault("1>ramp.0") > 0 && lanes.GetValueOrDefault("2>ramp.0") > 0); Check("cars keep apart", touch.Count == 0, $"{touch.Count} pairs"); Check("and keep moving", speed.Count > 0 && speed.Average() > 12, $"{(speed.Count > 0 ? speed.Average() : 0):0.0} m/s on average");
    }

    /// <summary>Pictures of every place, by itself and with one lane changed.</summary>
    async Task Look()
    {
        string dir = ProjectSettings.GlobalizePath(ShotRig.Arg("out", "user://freeway lanes")); System.IO.Directory.CreateDirectory(dir); DisplayServer.WindowSetSize(new Vector2I(1600, 900)); Game.TestCity = () => Checks.Flat(); var g = new Game(); AddChild(g); while (g.Life == null || g.Busy) await Frame(); _c = g.City; _c.Free = true; while (_c.Current is { } m0) { _c.Answer(m0, 0); await Frame(); } _c.Paused = true; g.HoldHour = 12; g.Hud.Visible = false; int no = 0;
        foreach (var s in Spots)
        {
            no++; var n = Build(s); if (n == null) continue; g.Rig.Focus = new Vector3(4096 + (s.Joins ? -8 : 8), 14, 4096 + s.Z); g.Rig.Dist = 105; g.Rig.Pitch = 1.2f; g.Rig.Yaw = 0; g.Rig.Jump(); await Shot($"{no} by itself"); int c = Come(n), r = Ramp(n), o = On(n); _c.SetLink(n, s.Joins ? Link(n, r, 0, o, 0) : Link(n, c, 1, r, 0), true); await Shot($"{no} by hand"); _c.ClearLinks(At(s));
        }
        Check("pictures", no == Spots.Length, dir);
        async Task Shot(string name) { for (double t = 0; t < 1.2; t += GetProcessDeltaTime()) await Frame(); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(dir, name + ".png")); }
    }
}
