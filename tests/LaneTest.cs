using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>
/// Lanes joined by hand at a busy junction of a saved city (--city file, --spot n): the rules, undo, saves and edits around it, the equations, and whether every car on screen drives where its lane leads.
/// --part rules|cars|click (all when left out; click needs a window and uses the real mouse path), --secs of driving to watch, --out for pictures.
/// </summary>
public partial class LaneTest : Node3D
{
    Game _g; City _c; string _dir; int _bad; SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    static bool Blind => DisplayServer.GetName() == "headless"; async Task Wait(double s) { for (double t = 0; t < s; t += GetProcessDeltaTime()) await Frame(); }
    async Task Shot(string n) { if (Blind) return; await Wait(0.4); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(_dir, n + ".png")); }
    static float Num(string k, string d) => float.Parse(ShotRig.Arg(k, d), System.Globalization.CultureInfo.InvariantCulture);
    void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n} {more}"); }
    static bool Part(string p) => ShotRig.Arg("part") is "" or null || ShotRig.Arg("part") == p;
    public override async void _Ready() { try { await All(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "LANES GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }
    static string Say(RoadNode n) => string.Join("  ", n.Legs.Select((l, i) => $"[{i} {l.E.T.Kind} {l.E.Id}{(l.CanArrive ? "" : " out")}{(n.Linked(i) ? " by hand" : "")}: {(l.CanArrive ? string.Join(" ", LaneRules.Of(n, i).Select(k => $"{k.Lane}>{Array.FindIndex(n.Legs, x => x.E.Id == k.To)}.{k.Into}")) : "")}]"));
    async Task Solve() { for (int i = 0; i < 8; i++) { _c.TrafficNow(); await Frame(); } }

    async Task All()
    {
        _dir = ProjectSettings.GlobalizePath(ShotRig.Arg("out", "user://lanes")); System.IO.Directory.CreateDirectory(_dir); if (!Blind) { DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.NoFocus, true); DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1600, 900)); }
        string file = ShotRig.Arg("city"); Game.TestCity = () => SaveGame.Load(file); _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); _c = _g.City; while (_c.Current is { } m) _c.Answer(m, 0); _c.Paused = true; Gfx.Set((GfxPreset)3); if (Blind) Engine.TimeScale = 3;
        var places = _c.Net.Nodes.Values.Where(n => n.Legs.Length == 4 && n.Shape == JunctionShape.Junction && n.Control == NodeControl.Signals && n.Legs.All(l => l.CanArrive && l.CanLeave) && n.Legs.Any(l => l.E.T.Lanes(l.Way) > 1)).OrderByDescending(n => n.Legs.Sum(l => l.E.TotalCars)).ToList(); var n = places[(int)Num("spot", "0")]; int arm = Enumerable.Range(0, 4).OrderByDescending(i => n.Legs[i].E.T.Lanes(n.Legs[i].Way) * 1e6f + n.Legs[i].E.Cars[n.Legs[i].Way]).First();
        int left = Enumerable.Range(0, 4).First(j => j != arm && LaneRules.Turn(n, arm, j) < 0), ahead = Enumerable.Range(0, 4).First(j => LaneRules.Turn(n, arm, j) == 0), right = Enumerable.Range(0, 4).First(j => LaneRules.Turn(n, arm, j) > 0); GD.Print($"junction {n.Id} at {n.P.X:0},{n.P.Y:0}, arm {arm}: {Say(n)}");
        _g.Rig.Focus = new Vector3(n.P.X, n.Y, n.P.Y); _g.Rig.Dist = 75; _g.Rig.Pitch = 1.15f; _g.Rig.Yaw = 0.3f; _g.Rig.Jump(); _g.Hud.Visible = !Blind;
        if (Part("rules")) await Rules(); if (Part("cars")) await Cars(); if (Part("click") && !Blind) await Clicks(); if (Part("look") && !Blind) await Look();

        // Only looks: the junction before, after a change of its signs, and after lanes were set, to see that nothing on the road goes missing.
        async Task Look()
        {
            _g.Hud.Visible = false; _g.Rig.Dist = 110; _g.Rig.Jump(); await Wait(1); await Shot("look 1 before"); foreach (var x in _c.Net.Nodes.Values.Where(x => x.P.DistanceTo(n.P) < 90)) GD.Print($"    node {x.Id} {x.P.X:0.0},{x.P.Y:0.0} {x.Shape} {string.Join(", ", x.AnyLegs.Select(l => $"{l.E.T.Kind} {l.E.Id} {l.E.Length:0} m cut {l.Cut:0.0}"))}");
            _c.SetControl(n, 1 + (byte)NodeControl.AllStop); await Wait(1.5); await Shot("look 2 signs changed"); _c.Undo(); n = _c.Net.Nodes[n.Id]; await Wait(1.5); await Shot("look 3 undone"); _c.SetLink(n, new(n.Legs[arm].E.Id, 0, n.Legs[right].E.Id, 0), true); await Wait(1.5); await Shot("look 4 lanes"); 
        }

        async Task Rules()
        {
            int id = n.Id, from = n.Legs[arm].E.Id, to = n.Legs[left].E.Id; var usual = LaneRules.Of(n, arm).ToList(); Check("an untouched road uses every lane", usual.Select(k => k.Lane).Distinct().Count() == Lanes.AtLine(n.Legs[arm].E, n.Legs[arm].Way), Say(n));
            await Solve(); float before = n.Turn[arm * 4 + left], cars = _c.Net.Edges.Values.Sum(e => e.TotalCars * e.Length); foreach (var k in usual.Where(k => k.To == to)) Check("part a lane", _c.SetLink(n, k, false) == null, $"{k}"); Check("no left turn any more", !n.May(arm, left) && n.May(arm, ahead) && n.May(arm, right), Say(n)); Check("the other roads work as before", Enumerable.Range(0, 4).Where(i => i != arm).All(i => !n.Linked(i)));
            await Solve(); float after = n.Turn[arm * 4 + left], cars2 = _c.Net.Edges.Values.Sum(e => e.TotalCars * e.Length); Check("the equations turn left nowhere here", before > 0 && after == 0, $"{before:0} a day before, {after:0} now"); Check("they still get everybody there", MathF.Abs(cars2 / cars - 1) < 0.15f, $"{cars / 1000:0} and {cars2 / 1000:0} vehicle km"); Check("no traffic number is broken", _c.Net.Edges.Values.All(e => float.IsFinite(e.TotalCars) && float.IsFinite(e.Time[0]) && e.Fill[0] < 50 && e.Fill[1] < 50));
            int bad = 0, seen = 0; foreach (var t in _c.Traffic.Trips) { if (t.Mode is not (Mode.Car or Mode.Truck)) continue; seen++; for (int i = 0; i + 1 < t.Edges.Length; i++) if (t.Edges[i] == from && t.Dirs[i] == n.Legs[arm].Way && t.Edges[i + 1] == to) bad++; } Check("no trip turns left here", bad == 0 && seen > 50, $"{bad} of {seen} trips");
            var all = _c.Buildings.Values.Where(b => b.Edge != null && b.State == BuildState.Active).ToList(); var rnd = new Random(5); int none = 0, wrong = 0; for (int q = 0; q < 300; q++) { var r = _c.Route(all[rnd.Next(all.Count)], all[rnd.Next(all.Count)], Mode.Car, Purpose.Work, false); if (r == null) { none++; continue; } for (int i = 0; i + 1 < r.Edges.Length; i++) if (r.Edges[i] == from && r.Dirs[i] == n.Legs[arm].Way && r.Edges[i + 1] == to) wrong++; } Check("single drivers find another way", wrong == 0 && none < 15, $"{none} of 300 found none, {wrong} turned left");
            // Saved and opened again.
            var mine = n.Links; await SaveGame.Save(_c, "lane test"); var c2 = SaveGame.Load(System.IO.Path.Combine(SaveGame.Dir, "lane test.city")); Check("a saved city remembers it", c2.Net.Nodes[id].Links.SequenceEqual(mine) && !c2.Net.Nodes[id].May(arm, left)); var c3 = SaveGame.Load(file); Check("cities from before still open", c3.Net.Nodes.Values.All(x => x.Links.Length == 0) && c3.Population == SaveGame.Load(file).Population, $"{c3.Population} people");
            // Edits around it.
            var l = n.Legs[arm]; var e = l.E; var mid = e.C.At(e.Length * 0.5f); _c.Net.Split(e, e.Length * 0.5f); _c.Net.Commit(); Check("cut in two, the near half keeps its lanes", n.Links.Length == mine.Length && !n.May(arm, left) && n.Linked(arm), Say(n)); _c.Net.TryMerge(_c.Net.NearestNode(mid, 3)); _c.Net.Commit(); Check("joined up again as well", n.Links.Length == mine.Length && !n.May(arm, left) && n.Linked(arm), Say(n));
            var u = n.Legs[left].E; var other = RoadType.Of(u.T.Kind == RoadKind.Street ? RoadKind.Road : RoadKind.Street); _c.Money = 1e9; _c.UpgradeRoad(u, other, false, out var why); await Frame(); GD.Print($"    left road is a {n.Legs[left].E.T.Kind} now ({why ?? "done"}): {Say(n)}"); Check("a road that was changed can be reached again or keeps what was set", n.Links.All(k => n.Legs.Any(x => x.E.Id == k.From) && n.Legs.Any(x => x.E.Id == k.To))); if (why == null) _c.Undo();
            n = _c.Net.Nodes[id]; Check("undone, the left turn is still closed", !n.May(arm, left) && n.May(arm, ahead), Say(n)); int links = usual.Count(k => k.To == to); // the cuts above are not steps of their own
            Check("back to automatic", _c.ClearLinks(n) && n.May(arm, left) && !n.Linked(arm)); _c.Undo(); n = _c.Net.Nodes[id]; Check("undo brings the lanes back", !n.May(arm, left)); Check("the last way out can't be taken", LaneRules.Of(n, arm).ToList().Select(k => _c.SetLink(n, k, false)).ToList().Last() != null && n.Linked(arm)); _c.ClearLinks(n);
            var road = n.Legs[arm].E; var high = (float[])road.Y.Clone(); for (int k = 0; k < 12; k++) { _c.SetControl(n, (byte)(k % 2 == 0 ? 1 + (int)NodeControl.AllStop : 0)); _c.SetLink(n, new(road.Id, 0, n.Legs[right].E.Id, 0), k % 2 == 0); } for (int k = 0; k < 6; k++) _c.Undo(); n = _c.Net.Nodes[id]; Check("the road keeps its height through all of it", _c.Net.Edges[road.Id].Y.Zip(high, (a, b) => MathF.Abs(a - b)).Max() < 0.001f, $"{_c.Net.Edges[road.Id].Y.Zip(high, (a, b) => MathF.Abs(a - b)).Max():0.000} m off"); _c.ClearLinks(n);
            // A lane for each way: right from the inner lane is odd, but what the player says goes.
            var o = n.Legs[arm]; var big = _c.Net.Nodes.Values.Where(x => x.Legs.Length > 2 && x.Shape == JunctionShape.Junction).ToList(); int ok = 0; foreach (var x in big) for (int i = 0; i < x.Legs.Length; i++) if (x.Legs[i].CanArrive) { bool same = Enumerable.Range(0, x.Legs.Length).Where(j => x.Legs[j].CanLeave && x.MayCross(i, j)).All(j => LaneRules.Usual(x, i).Any(k => k.To == x.Legs[j].E.Id)); if (same) ok++; else GD.Print($"    {x.Id} arm {i}: {Say(x)}"); } Check("the usual lanes reach every road at every junction", ok == big.Sum(x => x.Legs.Count(q => q.CanArrive)), $"{ok} arms at {big.Count} junctions");
        }

        async Task Cars()
        {
            // The inner lane goes left, the outer one everywhere else, on every arm that has two; and one odd one: right from the inner lane as well.
            var set = new List<LaneLink>(); for (int i = 0; i < 4; i++) { var l = n.Legs[i]; int lanes = l.E.T.Lanes(l.Way); if (lanes < 2) continue; int first = Lanes.Pocket(l.E, l.Way) ? -1 : 0; for (int j = 0; j < 4; j++) if (j != i) { int t = LaneRules.Turn(n, i, j), into = n.Legs[j].E.T.Lanes(n.Legs[j].AtStart ? 0 : 1) - 1; if (t < 0) for (int k = first; k < 1; k++) set.Add(new(l.E.Id, (sbyte)k, n.Legs[j].E.Id, (sbyte)Math.Min(into, k - first))); else set.Add(new(l.E.Id, (sbyte)(lanes - 1), n.Legs[j].E.Id, (sbyte)into)); if (t > 0 && i == arm) set.Add(new(l.E.Id, 0, n.Legs[j].E.Id, 0)); } }
            _c.Net.SetLinks(n, set.ToArray()); _c.Net.Commit(); GD.Print($"    {Say(n)}; how full {string.Join(" ", n.Legs.Where(l => l.CanArrive).Select(l => $"{l.E.Fill[l.Way]:0.00}"))}"); await Solve(); _c.Paused = false; _c.Speed = 1; _g.Rig.Dist = 220; _g.Rig.Jump(); var over = new Dictionary<Car, bool>(); var ways = new Dictionary<string, int>(); int right = 0, wrong = 0, lost = 0; double secs = Num("secs", "150"), wait = 0; var speed = new List<float>(); var said = 0;
            for (double t = 0; t < secs; t += Math.Min(0.1, GetProcessDeltaTime())) { await Frame(); while (_c.Current is { } m) _c.Answer(m, 0); _c.Paused = false; if (t < 20) continue; foreach (var v in _g.Life.Cars) { bool now = v.Crossing && v.Node == n; if (now && !over.GetValueOrDefault(v) && v.Line == null && !v.Urgent && v.From >= 0 && n.Linked(v.From)) { bool good = n.Links.Any(k => k.From == n.Legs[v.From].E.Id && k.Lane == v.Lane && k.To == n.Legs[v.To].E.Id); if (good) right++; else { wrong++; if (said++ < 8) GD.Print($"    {v.Kind} from arm {v.From} lane {v.Lane} to arm {v.To} lane {v.NextLane}, gave up {v.Lost}"); } string w = $"{v.From}.{v.Lane}>{v.To}.{v.NextLane}"; ways[w] = ways.GetValueOrDefault(w) + 1; } over[v] = now; } foreach (var v in _g.Life.Cars) if (v.Line == null && v.Parking == 0 && new Vector2(v.Pos.X, v.Pos.Z).DistanceTo(n.P) < 200) { speed.Add(v.V); wait = Math.Max(wait, v.Wait); } }
            lost = _g.Life.Cars.Count(v => v.Lost > 0); GD.Print($"    {string.Join("  ", ways.OrderBy(k => k.Key).Select(k => $"{k.Key} x{k.Value}"))}"); Check("cars drive where their lane leads", right > (secs > 100 ? 10 : 6) && wrong <= right * 0.01, $"{right} right, {wrong} wrong"); Check("and the traffic keeps moving", speed.Average() > 1.8, $"{speed.Average():0.0} m/s on average, {lost} looked for another way, longest wait {wait:0} s"); await Shot("cars");
            _g.Rig.Dist = 60; _g.Rig.Pitch = 1.25f; _g.Rig.Jump(); await Shot("arrows"); _c.ClearLinks(n);
        }

        async Task Clicks()
        {
            _c.Paused = true; await Press("Roads"); if (_g.Tool != _g.RoadT) _g.SetTool(_g.RoadT); _g.RoadT.Mode = RoadMode.Junction; _g.RoadT.Control = 0; _g.Hud.RefreshTool(); await Wait(0.5); await Press("Lane connections"); Check("the card picks the tool", _g.RoadT.Control == RoadTool.ByHand); await Mouse(On(new Vector3(n.P.X, n.Y, n.P.Y))); await Shot("tool 1 hover");
            var usual = LaneRules.Of(n, arm).ToList(); int lane = 0; var l = n.Legs[arm]; Vector3 In(int k) => Life.Place(l.E, l.Way, l.E.Length - (l.Way == 0 ? l.E.CutB : l.E.CutA), Lanes.Offset(l.E, l.Way, k, 0), out _); Vector3 Out(int j, int k) { var o = n.Legs[j]; int w = o.AtStart ? 0 : 1; return Life.Place(o.E, w, w == 0 ? o.E.CutA : o.E.CutB, Lanes.Offset(o.E, w, k, 999), out _); }
            await Click(On(In(lane))); await Shot("tool 2 lane picked"); int was = n.Links.Length; await Click(On(Out(right, 0))); Check("a click joins the lane to another road", n.Links.Length > was && LaneRules.Of(n, arm).Any(k => k.Lane == lane && k.To == n.Legs[right].E.Id && k.Into == 0), Say(n)); await Shot("tool 3 joined");
            var gone = LaneRules.Of(n, arm).First(k => k.Lane == lane && k.To == n.Legs[ahead].E.Id); await Click(On(Out(ahead, gone.Into))); Check("a second click parts them", !LaneRules.Of(n, arm).Contains(gone), Say(n)); await Mouse(new Vector2(200, 300)); await Shot("tool 4 parted"); await Key_(Key.Escape); Check("Escape puts the lane down but keeps the tool", _g.Tool == _g.RoadT); await Mouse(On(new Vector3(n.P.X, n.Y, n.P.Y))); await Shot("tool 5 all lanes"); _g.SetTool(null); await Shot("tool 6 arrows"); _g.SetTool(_g.RoadT); await Mouse(On(new Vector3(n.P.X, n.Y, n.P.Y))); await Key_(Key.Backspace); Check("Backspace makes it automatic again", n.Links.Length == 0, Say(n));
        }
    }
    Vector2 On(Vector3 p) => _g.Rig.Cam.UnprojectPosition(p);
    async Task Mouse(Vector2 at, bool? press = null) { Game.TestMouse = at; var win = GetWindow().GetFinalTransform() * at; Input.ParseInputEvent(new InputEventMouseMotion { Position = win, GlobalPosition = win }); await Frame(); await Frame(); if (press is { } d) { Input.ParseInputEvent(new InputEventMouseButton { Position = win, GlobalPosition = win, ButtonIndex = MouseButton.Left, Pressed = d, ButtonMask = d ? MouseButtonMask.Left : 0 }); await Frame(); await Frame(); } }
    async Task Click(Vector2 at) { await Mouse(at); await Mouse(at, true); await Mouse(at, false); }
    async Task Key_(Key k) { Input.ParseInputEvent(new InputEventKey { Keycode = k, Pressed = true }); await Frame(); Input.ParseInputEvent(new InputEventKey { Keycode = k, Pressed = false }); await Wait(0.2); }
    static IEnumerable<Node> Every(Node n) { foreach (var c in n.GetChildren()) { yield return c; foreach (var d in Every(c)) yield return d; } }
    async Task Press(string text) { for (int k = 0; k < 40; k++) { var hit = Every(_g).OfType<Control>().LastOrDefault(c => c.IsVisibleInTree() && c.Size.X > 0 && (c is Button b && b.Text.Trim() == text || c is Label l && l.Text == text)); if (hit != null) { await Click(hit.GetGlobalTransformWithCanvas() * (hit.Size / 2)); return; } await Frame(); } Check($"\"{text}\" is on screen", false); }
}