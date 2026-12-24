using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>Builds roads with real mouse clicks in the real game and takes them back with real Ctrl+Z presses. Also carries a tilted grid on from its rounded corners.</summary>
public partial class UndoKeys : Node3D
{
    Game _g; City _c; string _dir; int _fail; Vector2 _o = new(4096, 4096), _ax = new(1, 0);
    SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    async Task Frames(int n) { for (int i = 0; i < n; i++) await Frame(); }
    /// <summary>A spot in the test town: along and across its own tilted axes.</summary>
    Vector2 P(float x, float z) => _o + _ax * x + Curve2.RightOf(_ax) * z;
    Vector2 On(Vector2 p) => _g.Rig.Cam.UnprojectPosition(new Vector3(p.X, _c.Hf.Sample(p.X, p.Y), p.Y));
    async Task Mouse(Vector2 at, bool? press = null)
    {
        Game.TestMouse = at; var win = GetWindow().GetFinalTransform() * at; Input.ParseInputEvent(new InputEventMouseMotion { Position = win, GlobalPosition = win }); await Frames(2);
        if (press is { } d) { Input.ParseInputEvent(new InputEventMouseButton { Position = win, GlobalPosition = win, ButtonIndex = MouseButton.Left, Pressed = d, ButtonMask = d ? MouseButtonMask.Left : 0 }); await Frames(2); }
    }
    async Task ClickAt(Vector2 at) { await Mouse(at); await Mouse(at, true); await Mouse(at, false); }
    async Task Click(Vector2 ground) => await ClickAt(On(ground));
    async Task CtrlZ()
    {
        Input.ParseInputEvent(new InputEventKey { Keycode = Key.Ctrl, Pressed = true, CtrlPressed = true }); Input.ParseInputEvent(new InputEventKey { Keycode = Key.Z, PhysicalKeycode = Key.Z, Pressed = true, CtrlPressed = true }); await Frame();
        Input.ParseInputEvent(new InputEventKey { Keycode = Key.Z, PhysicalKeycode = Key.Z, Pressed = false, CtrlPressed = true }); Input.ParseInputEvent(new InputEventKey { Keycode = Key.Ctrl, Pressed = false }); await Frames(3);
    }
    void Use(RoadKind k, RoadMode m) { if (_g.Tool == _g.RoadT) _g.SetTool(null); _g.RoadT.Kind = k; _g.RoadT.Mode = m; _g.SetTool(_g.RoadT); }
    async Task Shot(string n) { await Frames(30); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(_dir, n + ".png")); }
    void Check(string n, bool ok, string more = "") { if (!ok) _fail++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}{(more == "" ? "" : "   " + more)}"); }
    /// <summary>Everything undo has to bring back: roads, plots, zones, money, houses, trees and the shape of the land.</summary>
    string Mark() => $"{_c.Net.Edges.Count} roads, {_c.Net.Nodes.Count} ends, {_c.Net.Edges.Values.Sum(e => e.Length):0.0} m, kinds {string.Join("", _c.Net.Edges.Values.GroupBy(e => e.T.Kind).OrderBy(g => g.Key).Select(g => $"{g.Key}{g.Count()} "))}, {_c.Zones.Strips.Values.Sum(s => s.Sum(t => t.Cells.Count(x => x != null)))} plots, {_c.Zones.Strips.Values.Sum(s => s.Sum(t => t.Cells.Count(x => x != null && x.Zone != Zone.None)))} zoned, {_c.Buildings.Count} buildings, {_c.Money:0} dollars, land {_c.Hf.H.Sum(h => (double)h):0}";
    void Same(string n, string want) { string now = Mark(); Check(n, now == want, now == want ? "" : $"\n       want {want}\n       have {now}"); }
    RoadNode NodeNear(Vector2 p, float d = 2) => _c.Net.NearestNode(p, d);

    public override async void _Ready() { try { await All(); } catch (Exception e) { GD.Print("BAD  stopped: " + e); } GetTree().Quit(); }
    async Task All()
    {
        _dir = ProjectSettings.GlobalizePath(ShotRig.Arg("out", "user://undo")); System.IO.Directory.CreateDirectory(_dir); DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1600, 900));
        Game.TestCity = () => { var q = City.Founded(Difficulty.Relaxed, 0); q.Name = "Undo"; q.CivicSize = BuildingFactory.CivicSize; q.NameMaker = Names.Make; q.Money = 900e6; q.Desk.Clear(); for (int z = 0; z < W.HN; z++) for (int x = 0; x < W.HN; x++) q.Hf.H[z * W.HN + x] = 20 + 1.2f * MathF.Sin(x * 0.021f) * MathF.Cos(z * 0.017f); return q; };
        _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); _c = _g.City; while (_c.Current is { } letter) _c.Answer(letter, 0); _g.Hud.CloseWindow(); _c.Paused = true; _g.HoldHour = 11;
        void Look(float x, float z, float dist) { var p = P(x, z); _g.Rig.Focus = new Vector3(p.X, _c.Hf.Sample(p.X, p.Y), p.Y); _g.Rig.Dist = dist; _g.Rig.Pitch = 1.15f; _g.Rig.Yaw = 0; _g.Rig.Jump(); }
        Look(0, 0, 620); await Frames(20);

        GD.Print("-- drawing in one go, then stepping back"); Use(RoadKind.Street, RoadMode.Straight); var m0 = Mark();
        await Click(P(-160, 0)); await Click(P(0, 0)); var m1 = Mark(); await Click(P(0, 120)); var m2 = Mark(); await Click(P(128, 120)); var m3 = Mark(); Check("three pieces drawn", m0 != m1 && m1 != m2 && m2 != m3);
        await CtrlZ(); Same("Ctrl+Z takes back the third piece", m2);
        await Click(P(-90, 200)); var far = NodeNear(P(-90, 200), 12); Check("the next piece carries on from the second one's end", far != null && far.Edges.Count == 1 && NodeNear(P(128, 120)) == null && far.Edges[0].Other(far).P.DistanceTo(P(0, 120)) < 40, Mark());
        await CtrlZ(); Same("and Ctrl+Z takes that back too", m2); await CtrlZ(); Same("back to one piece", m1); await CtrlZ(); Same("back to bare ground, money and land as before", m0);
        await CtrlZ(); await Click(P(-200, -100)); Same("the start point is gone too, so the next click starts afresh", m0); await CtrlZ(); await Click(P(100, -100)); Same("Ctrl+Z takes back a start point", m0); _g.SetTool(null);

        GD.Print("-- every kind of road building"); async Task Once(string n, RoadKind k, RoadMode m, params Vector2[] at) { Use(k, m); string a = Mark(); foreach (var p in at) await Click(p); string b = Mark(); _g.RoadT.Cancel(); await CtrlZ(); Check($"{n} is built", a != b); Same($"{n} is undone with one press", a); }
        Use(RoadKind.Road, RoadMode.Straight); await Click(P(-240, 0)); await Click(P(240, 0)); _g.RoadT.Cancel(); Use(RoadKind.Street, RoadMode.Straight); foreach (float x in new[] { -120f, 0, 120 }) { await Click(P(x, 0)); await Click(P(x, 120)); _g.RoadT.Cancel(); }
        await Once("curve", RoadKind.Street, RoadMode.Curve, P(0, 120), P(80, 200)); await Once("grid", RoadKind.Street, RoadMode.Grid, P(-240, -240), P(-16, -16)); await Once("roundabout", RoadKind.Road, RoadMode.Roundabout, P(0, 0)); await Once("foot path", RoadKind.Path, RoadMode.Straight, P(60, 0), P(60, -120));
        // One drag over the whole road changes several pieces.
        Use(RoadKind.Avenue, RoadMode.Upgrade); var u0 = Mark(); await Mouse(On(P(-200, 0))); await Mouse(On(P(-200, 0)), true); for (float x = -190; x <= 200; x += 10) await Mouse(On(P(x, 0))); await Mouse(On(P(200, 0)), false); int wide = _c.Net.Edges.Values.Count(e => e.T.Kind == RoadKind.Avenue); Check("one drag widens the whole road", wide >= 4, $"{wide} pieces"); await CtrlZ(); Same("one press narrows it again", u0);

        GD.Print("-- houses in the way come back"); _g.SetTool(null); SimTest.Civic(_c, CityGame.Look.GasPlant, P(-200, -60)); _c.FinishAll(); _c.Utilities(); SimTest.ZoneRect(_c, Zone.ResLow, _o.X + 4, _o.Y + 4, _o.X + 116, _o.Y + 124); _c.Boost = true; _c.Free = true; for (int d = 0; d < 500 && _c.Buildings.Count < 14; d++) _c.StepDay(); _c.Free = false; _c.Boost = false; _g.Hud.CloseWindow(); await Frames(5);
        var h0 = Mark(); int homes = _c.Buildings.Count; Use(RoadKind.Street, RoadMode.Straight); await Click(P(0, 64)); await Click(P(120, 64)); int left = _c.Buildings.Count; Check("the road clears houses", left < homes, $"{homes} to {left}"); await CtrlZ(); Same("Ctrl+Z brings them back", h0);
        _g.SetTool(null); await Click(P(-60, -60)); Use(RoadKind.Street, RoadMode.Straight); await Click(P(200, 0)); await Click(P(200, -110)); _g.SetTool(null); await CtrlZ(); Same("works after the tool is put away", h0); await Shot("1 town");

        GD.Print("-- a tilted grid carried on from its rounded corners"); _o = new Vector2(2400, 5400); _ax = Curve2.Unit(-0.27f); Look(0, 60, 760); await Frames(20);
        // The picture from the player: a tilted avenue with two blocks hanging off it.
        _g.SetTool(null); var pl = _c.Planner; void Lay(RoadKind k, Vector2 a, Vector2 b) { var q = pl.Plan(new() { Curve2.Line(a, b) }, RoadType.Of(k), 0, 0); if (_c.BuildRoad(q) == null) Check($"lay {k}", false, q.Error); }
        Lay(RoadKind.Avenue, P(-280, 0), P(400, 0)); Lay(RoadKind.Street, P(-112, 0), P(-112, 112)); Lay(RoadKind.Street, P(0, 0), P(0, 112)); Lay(RoadKind.Street, P(112, 0), P(112, 112)); Lay(RoadKind.Street, P(-112, 112), P(112, 112)); await Frames(5);
        int bends = _c.Net.Edges.Values.Count(e => RoadPlanner.Tip(e) != null); Check("the grid has two rounded corners", bends == 2, $"{bends}"); var g0 = Mark(); await Shot("2 the grid in the picture");
        Vector2 Bend(float x) => _c.Net.Edges.Values.Where(e => RoadPlanner.Tip(e) != null).OrderBy(e => e.C.At(e.Length / 2).DistanceTo(P(x, 112))).Select(e => e.C.At(e.Length / 2)).First();
        Vector2 BendAt(float x, float k) { var e = _c.Net.Edges.Values.Where(e => RoadPlanner.Tip(e) != null).OrderBy(e => e.C.At(e.Length / 2).DistanceTo(P(x, 112))).First(); return e.C.At(e.Length * k); }
        bool Cross(float x, float z, int legs) { var n = NodeNear(P(x, z), 3); return n != null && n.Edges.Count == legs; }

        Use(RoadKind.Street, RoadMode.Grid); _g.RoadT.BlockCols = _g.RoadT.BlockRows = 14; await Click(Bend(112)); await Mouse(On(P(336, 336))); await Shot("3 carrying the grid on, preview"); await Click(P(336, 336));
        Check("clicked on the bend, dragged away: the corner is a crossing of four streets", Cross(112, 112, 4), $"{NodeNear(P(112, 112), 6)?.Edges.Count} streets meet"); Check("and the new streets line up with the old ones", Cross(224, 224, 4) && Cross(224, 112, 3) && Cross(112, 224, 3), Mark()); await Shot("4 carried on"); await CtrlZ(); Same("Ctrl+Z brings the rounded corner back", g0);
        foreach (float k in new[] { 0.2f, 0.8f }) { Use(RoadKind.Street, RoadMode.Grid); await Click(BendAt(112, k)); await Click(P(336, 336)); Check($"clicking {k * 100:0}% along the bend works as well", Cross(112, 112, 4) && Cross(224, 224, 4), Mark()); await CtrlZ(); Same("undone", g0); }

        Use(RoadKind.Street, RoadMode.Grid); await Click(Bend(-112)); await Click(P(112, 336)); Check("a new row under both blocks: both corners open up, the street between is kept", Cross(-112, 112, 3) && Cross(0, 112, 4) && Cross(112, 112, 3) && Cross(0, 224, 4), Mark()); await Shot("5 a row below"); await CtrlZ(); Same("undone", g0);
        Use(RoadKind.Street, RoadMode.Grid); await Click(Bend(-112)); await Click(P(224, 336)); Check("a grid wider than the old one: only the missing blocks are added", Cross(-112, 112, 3) && Cross(0, 112, 4) && Cross(112, 112, 4) && Cross(224, 224, 3), Mark()); await Shot("6 wider"); await CtrlZ(); Same("undone", g0);
        Use(RoadKind.Street, RoadMode.Straight); await Click(Bend(112)); await Click(P(240, 112)); Check("a single street carries on from the bend", Cross(112, 112, 3), Mark()); await CtrlZ(); await CtrlZ(); Same("undone", g0);
        Use(RoadKind.Street, RoadMode.Curve); await Click(Bend(112)); await Click(P(192, 192)); Check("a curve leaves the bend in line with the streets", Cross(112, 112, 3) && !_c.Net.Edges.Values.Any(e => e.T.Kind == RoadKind.Street && !e.C.IsArc && e.A.P.DistanceTo(_o) < 700 && MathF.Abs(e.C.Dir(0).Dot(_ax)) is > 0.02f and < 0.98f), Mark()); await Shot("7 curve"); await CtrlZ(); await CtrlZ(); Same("undone", g0);
        GD.Print(_fail == 0 ? "UNDO AND CORNERS GOOD" : $"{_fail} PROBLEMS"); GetTree().Quit();
    }
}
