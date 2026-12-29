using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Drives the road tool the way a player does and photographs what it shows. Also checks undo.</summary>
public partial class ToolTest : Node3D
{
    City _c; RoadTool _t; ZoneView _zv; Overlay _ov; Camera3D _cam;
    static Vector2 P(float x, float z) => new(4000 + x, 4000 + z);
    void Go(RoadKind k, RoadMode m, params Vector2[] p) { _t.Kind = k; _t.Mode = m; _t.Exit(); foreach (var q in p) { _t.Hover(q, false); _t.Click(q, true); _t.Click(q, false); } _t.Exit(); }

    public override void _Ready()
    {
        _c = new City { Money = 5e6 };
        for (int z = 0; z < W.HN; z++) for (int x = 0; x < W.HN; x++) _c.Hf.H[z * W.HN + x] = 20 + 1.6f * MathF.Sin(x * 0.021f) * MathF.Cos(z * 0.017f);
        var view = new RoadView(); AddChild(view); view.Init(_c.Net, _c.Hf); _zv = new ZoneView(); AddChild(_zv); _zv.Init(_c.Zones, _c.Hf); _zv.Show(true);
        _cam = new Camera3D { Far = 9000, Near = 0.5f }; AddChild(_cam);
        var layer = new CanvasLayer(); AddChild(layer); _ov = new Overlay { Cam = _cam, Paint = o => _t.DrawOverlay(o) }; layer.AddChild(_ov);
        _t = new RoadTool(_c, view, this, (s, k) => GD.Print($"  toast[{k}] {s}"));
        AddChild(new WorldEnvironment { Environment = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Sky, Sky = new Sky { SkyMaterial = new ProceduralSkyMaterial() }, TonemapMode = Godot.Environment.ToneMapper.Aces, SsaoEnabled = true } });
        AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-48, 35, 0), ShadowEnabled = true, LightEnergy = 1.3f, DirectionalShadowMaxDistance = 600 });

        // A small town made only through clicks.
        Go(RoadKind.Road, RoadMode.Straight, P(-300, 0), P(304, 0)); Go(RoadKind.Street, RoadMode.Straight, P(0, 0), P(0, 160)); Go(RoadKind.Street, RoadMode.Curve, P(0, 160), P(96, 256)); Go(RoadKind.Street, RoadMode.Curve, P(0, 160), P(-96, 256));
        Go(RoadKind.Street, RoadMode.Straight, P(160, 0), P(272, 112)); Go(RoadKind.Street, RoadMode.Straight, P(-160, 0), P(-160, 128)); Go(RoadKind.Path, RoadMode.Straight, P(-160, 64), P(0, 64)); Go(RoadKind.Path, RoadMode.Straight, P(80, 0), P(80, -120)); Go(RoadKind.Path, RoadMode.Curve, P(80, -120), P(140, -180));
        Go(RoadKind.Street, RoadMode.Grid, P(-280, -40), P(-56, -264));
        Go(RoadKind.Road, RoadMode.Straight, P(304, -200), P(304, 200)); Go(RoadKind.Road, RoadMode.Straight, P(304, 0), P(440, 0)); _t.RingRadius = 28; Go(RoadKind.Road, RoadMode.Roundabout, P(304, 0));
        void Zone(Zone z, float x0, float y0, float x1, float y1) => SimTest.ZoneRect(_c, z, 4000 + x0, 4000 + y0, 4000 + x1, 4000 + y1);
        Zone(CityGame.Zone.ResLow, -140, 90, 140, 330); Zone(CityGame.Zone.ComLow, -290, 5, 280, 60); Zone(CityGame.Zone.ResMed, 170, 20, 300, 170); Zone(CityGame.Zone.IndMed, -290, -270, -40, -60);
        GD.Print($"edges {_c.Net.Edges.Count} nodes {_c.Net.Nodes.Count}; by type " + string.Join(", ", _c.Net.Edges.Values.GroupBy(e => e.T.Kind).Select(g => $"{g.Key} {g.Count()}")));
        var shapes = _c.Zones.Strips.Values.SelectMany(s => s).SelectMany(s => s.Cells).Where(x => x != null).GroupBy(x => x.P.Length).OrderBy(g => g.Key); GD.Print("plot corners: " + string.Join(", ", shapes.Select(g => $"{g.Key}:{g.Count()}")));
        UndoCheck();

        Vector3 V(float x, float y, float z) { var p = P(x, z); return new Vector3(p.X, 20 + y, p.Y); }
        Action Hold(RoadKind k, RoadMode m, Vector2 a, Vector2 b, int variant = 0, float elev = 0, float mpp = 0.2f) => () => { Overlay.MetresPerPixel = mpp; _t.Exit(); _t.Kind = k; _t.Mode = m; _t.Variant = variant; _t.Elevation = 0; _t.Hover(a, false); _t.Click(a, true); _t.Elevation = elev; _t.Hover(b, false); };
        Action None() => () => { _t.Exit(); _t.Elevation = 0; };
        var shots = new List<ShotRig.Shot>
        {
            new("t1_town", V(20, 330, 330), V(0, 0, 0), 55, None()),
            new("t2_curve_lots", V(0, 120, 330), V(0, 0, 215), 50, None()),
            new("t3_diagonal_lots", V(250, 90, 150), V(205, 0, 45), 50, None()),
            new("t4_roundabout", V(304, 60, 75), V(304, 0, 0), 50, None()),
            new("t5_paths", V(100, 22, -20), V(78, 0, -70), 55, None()),
            new("t6_path_street", V(-30, 14, 92), V(-4, 0, 62), 55, None()),
            new("t7_ghost_straight", V(60, 90, -10), V(40, 0, -110), 55, Hold(RoadKind.Road, RoadMode.Straight, P(0, 0), P(4, -140))),
            new("t8_ghost_curve", V(150, 130, 60), V(160, 0, -90), 55, Hold(RoadKind.Avenue, RoadMode.Curve, P(200, 0), P(290, -120))),
            new("t9_ghost_bridge", V(60, 60, 190), V(120, 0, 60), 55, Hold(RoadKind.Road, RoadMode.Straight, P(40, 130), P(260, -60), 0, 9)),
            new("t10_ghost_bad", V(-60, 100, 160), V(-60, 0, 60), 55, Hold(RoadKind.Avenue, RoadMode.Straight, P(-150, 130), P(-10, 124))),
            new("t11_ghost_grid", V(60, 260, 560), V(60, 0, 400), 55, Hold(RoadKind.Street, RoadMode.Grid, P(-100, 330), P(260, 520), 0, 0, 0.3f)),
        };
        AddChild(new ShotRig(_cam, shots, ShotRig.Arg("out", "user://shots")));
    }

    string Mark() => $"{_c.Net.Edges.Count}/{_c.Net.Nodes.Count}/{_c.Net.Edges.Values.Sum(e => e.Length):0.0}/{_c.Zones.Strips.Values.Sum(s => s.Sum(t => t.Cells.Count(x => x != null)))}/{_c.Zones.Strips.Values.Sum(s => s.Sum(t => t.Cells.Count(x => x != null && x.Zone != Zone.None)))}/{_c.Money:0}/{_c.Hf.H.Sum(h => (double)h):0}";
    void UndoCheck()
    {
        void Try(string what, Action a) { string before = Mark(); a(); string mid = Mark(); _c.Undo(); string after = Mark(); GD.Print($"undo {what}: {(before == after ? "OK" : "DIFFERS")}{(before == mid ? " (nothing happened!)" : "")}{(before == after ? "" : $"\n   {before}\n   {after}")}"); }
        Try("road across town", () => Go(RoadKind.Road, RoadMode.Straight, P(-40, 200), P(-40, -300)));
        Try("roundabout", () => { _t.RingRadius = 24; Go(RoadKind.Road, RoadMode.Roundabout, P(0, 0)); });
        Try("grid", () => Go(RoadKind.Street, RoadMode.Grid, P(-600, 300), P(-376, 524)));
        Try("bulldoze", () => _c.Bulldoze(_c.Net.Nearest(P(0, 100), 5, out _)));
        Try("upgrade", () => _c.UpgradeRoad(_c.Net.Nearest(P(-250, 0), 5, out _), RoadType.Of(RoadKind.Avenue), false, out _));
        Try("path", () => Go(RoadKind.Path, RoadMode.Straight, P(40, 0), P(40, -90))); Try("promenade", () => Go(RoadKind.Promenade, RoadMode.Straight, P(40, 0), P(40, -90)));
        Try("park on path", () => { var pl = _c.PlanCivic(CivicDef.Of(Look.SmallPark), P(95, -60)); GD.Print($"   park on path: {pl.Error ?? "ok"} edge {pl.Edge?.T.Name}"); _c.PlaceCivic(pl); });
    }
}
