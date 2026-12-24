using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>A town on winding streets, tight bends and slanted blocks, grown full. Looks for bare ground: plots that stay empty and slivers between a lot and its street.</summary>
public partial class Curvy : Node3D
{
    Game _g; City _c; const float X = 4096, Z = 4096; SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    internal static City Make()
    {
        var c = City.Founded(Difficulty.Relaxed, 4); c.Name = "Curvy"; c.CivicSize = BuildingFactory.CivicSize; c.NameMaker = Names.Make; c.Free = true; c.Boost = true; c.ChapterDay = 1; for (int z = 0; z < W.HN; z++) for (int x = 0; x < W.HN; x++) c.Hf.H[z * W.HN + x] = 16 + 2.5f * MathF.Sin(x * 0.013f) * MathF.Cos(z * 0.011f); c.Prepare();
        Vector2 P(float x, float z) => new(X + x, Z + z); void Lay(RoadKind k, List<Curve2> path) { var q = c.Planner.Plan(path, RoadType.Of(k), 0, 0); if (c.BuildRoad(q) == null) GD.Print($"BAD  {k}: {q.Error}"); } void Line(RoadKind k, float x0, float z0, float x1, float z1) => Lay(k, new() { Curve2.Line(P(x0, z0), P(x1, z1)) });
        Line(RoadKind.Road, -4096, 0, -300, 0); Line(RoadKind.Road, -300, 0, 300, 0);
        // A big sweep, an S, a small loop with tight corners, and a slanted grid.
        Lay(RoadKind.Street, PathMaker.Smooth(P(-240, 0), new Vector2(0, -1), P(0, -260), new Vector2(1, 0))); Lay(RoadKind.Street, PathMaker.Smooth(P(0, -260), new Vector2(1, 0), P(240, 0), new Vector2(0, 1)));
        Lay(RoadKind.Street, PathMaker.Smooth(P(-120, 0), new Vector2(0, -1), P(40, -130), new Vector2(1, 0))); Lay(RoadKind.Street, PathMaker.Smooth(P(40, -130), new Vector2(1, 0), P(130, 0), new Vector2(0, 1)));
        Line(RoadKind.Street, -260, 0, -260, 120); Line(RoadKind.Street, -260, 120, -140, 120); Line(RoadKind.Street, -140, 120, -140, 0); Line(RoadKind.Street, -60, 0, -20, 130); Line(RoadKind.Street, -20, 130, 100, 95); Line(RoadKind.Street, 100, 95, 72, 0); Line(RoadKind.Street, 100, 95, 200, 66); Line(RoadKind.Street, 200, 66, 180, 0);
        Lay(RoadKind.Road, PathMaker.Smooth(P(300, 0), new Vector2(1, 0), P(620, 220), new Vector2(0, 1))); Lay(RoadKind.Street, PathMaker.Smooth(P(-300, 0), new Vector2(0, -1), P(-560, -300), new Vector2(-1, 0)));
        SimTest.Civic(c, Look.GasPlant, P(-900, 60)); SimTest.Civic(c, Look.WaterPump, P(-1100, 60)); SimTest.Civic(c, Look.WaterPump, P(-1200, 60)); foreach (var (l, x, z) in new[] { (Look.ElementarySchool, 560f, 60f), (Look.FireStation, -470f, -300f) }) { var pl = c.PlanCivic(CivicDef.Of(l), P(x, z)); if (pl.Error != null) GD.Print($"BAD  {l}: {pl.Error}"); else c.PlaceCivic(pl); } c.FinishAll(); c.Utilities();
        foreach (var s in c.Zones.Strips.Values) foreach (var t in s) { var m = t.E.C.At(t.E.Length / 2); if (m.X < X - 640) continue; c.PaintZone(t.Cells.Where(q => q != null && q.B == null), m.Y > Z + 40 ? Zone.ResMed : t.E.T.Kind == RoadKind.Road ? Zone.ComLow : Zone.ResLow); }
        for (int i = 0; i < c.LandValue.Length; i++) c.LandValue[i] = 0.5f; for (int d = 0; d < 420; d++) c.StepDay(); c.FinishAll(); c.StepDay(); return c;
    }
    public override async void _Ready() { try { await All(); } catch (Exception e) { GD.Print("BAD  stopped: " + e); } GetTree().Quit(); }
    async Task All()
    {
        string dir = ProjectSettings.GlobalizePath(ShotRig.Arg("out", "user://curvy")); System.IO.Directory.CreateDirectory(dir); DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1600, 900)); Game.TestCity = Make; _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); _c = _g.City; while (_c.Current is { } m) _c.Answer(m, 0); _g.Hud.Visible = false; _g.HoldHour = 11; _c.Paused = true; while (_g.Blds.Waiting > 0 || _g.Yards.Waiting > 0) await Frame(); GD.Print($"{YardView.Shut} patches of leftover ground planted");
        int zoned = 0, empty = 0; foreach (var ss in _c.Zones.Strips.Values) foreach (var s in ss) for (int i = 0; i < s.Cols; i++) if (s.At(i, 0) is { } q && q.Zone != Zone.None && q.Zone != Zone.Civic) { zoned++; if (q.B == null) empty++; } GD.Print($"{_c.Population:N0} people, {_c.Buildings.Count} buildings, {empty} of {zoned} street plots empty"); _c.GapReport(); var over = _c.OnRoads(); GD.Print($"{(over.Count == 0 ? "ok  " : "BAD ")} no lot lies on a road   {over.Count} of {_c.Buildings.Count}: {string.Join(", ", over.Take(8).Select(x => $"{x.b.Look} {x.deep:0.0} m at {x.b.FrontMid}{(x.e == x.b.Edge ? "" : " (another road)")}"))}");
        async Task Shot(string n, float x, float z, float dist, float yaw, float pitch) { _g.Rig.Focus = new Vector3(X + x, _c.Hf.Sample(X + x, Z + z), Z + z); _g.Rig.Dist = dist; _g.Rig.Yaw = yaw; _g.Rig.Pitch = pitch; _g.Rig.Jump(); for (int i = 0; i < 45; i++) await Frame(); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(dir, n + ".png")); }
        await Shot("1 all", 0, -40, 560, 0, 1.2f); await Shot("2 tight bends", -200, 90, 150, 0.4f, 0.9f); await Shot("3 school on a curve", 560, 90, 170, 1.2f, 0.75f); await Shot("4 sweep", -190, -190, 140, 0.8f, 0.6f); await Shot("5 slanted blocks", 40, 80, 170, 0.2f, 0.9f);
    }
}
