using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>The web map over two cities: a small one with every kind of road, track and park, and the huge one from the Mega test. Pictures at many zooms and tilts, frame times with the map off and on, the fade, flicker while the camera moves, and the picture the map saves.</summary>
public partial class MapTest : Node3D
{
    Game _g; City _c; string _dir; int _bad; const float X = 4096, Z = 4096; SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); async Task Frames(int n) { for (int i = 0; i < n; i++) await Frame(); }
    void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    static Vector2 P(float x, float z) => new(X + x, Z + z);

    /// <summary>The busy little town of the Street test with a lake, hills, winding streets, parks, a highway with ramps, a railway, a subway and streetcars.</summary>
    static City Town()
    {
        var c = Street.Make(); for (int z = 0; z < W.HN; z++) for (int x = 0; x < W.HN; x++)
        {
            float wx = x * 4 - X, wz = z * 4 - Z, lake = new Vector2((wx - 150) / 1.6f, wz - 1130 - 60 * MathF.Sin(wx * 0.011f)).Length(), hill = MathF.Max(0, -wz - 700); float k = Math.Clamp((420 - lake) / 90, 0, 1); ref float h = ref c.Hf.H[z * W.HN + x]; h -= 26 * k * k * (3 - 2 * k); h += MathF.Min(hill * 0.12f, 130) * (0.6f + 0.4f * MathF.Sin(wx * 0.004f) * MathF.Cos(wz * 0.005f));
        }
        var r = new Random(5); for (int i = 0; i < 40000; i++) { float x = r.NextSingle() * 3600 - 1800, z = -900 - r.NextSingle() * 1500; if (MathF.Sin(x * 0.005f) * MathF.Cos(z * 0.006f) < 0.1f) continue; c.Trees.Add(new TreeInst { X = X + x, Z = Z + z, Height = 9 + r.NextSingle() * 6, Rot = r.NextSingle() * 6, Kind = (byte)r.Next(3) }, false); }
        void Lay(RoadKind k, List<Curve2> path, float e0 = 0, float e1 = 0) { var q = c.Planner.Plan(path, RoadType.Of(k), e0, e1); if (c.BuildRoad(q) == null) GD.Print($"BAD  {k}: {q.Error}"); } void Line(RoadKind k, float x0, float z0, float x1, float z1, float e0 = 0, float e1 = 0) => Lay(k, new() { Curve2.Line(P(x0, z0), P(x1, z1)) }, e0, e1); void Bend(RoadKind k, float x0, float z0, float dx0, float dz0, float x1, float z1, float dx1, float dz1) => Lay(k, PathMaker.Smooth(P(x0, z0), new Vector2(dx0, dz0).Normalized(), P(x1, z1), new Vector2(dx1, dz1).Normalized()));
        Bend(RoadKind.Street, 0, 420, 0, 1, -240, 640, -1, 0); Bend(RoadKind.Street, -240, 640, -1, 0, -560, 480, 0, -1); Bend(RoadKind.Street, -560, 480, 0, -1, -444, 336, 1, -1); Bend(RoadKind.Street, -240, 640, 0.3f, -1, -120, 440, 1, -0.4f); Bend(RoadKind.Path, 0, 420, 1, 0.4f, 420, 700, 0.3f, 1); Line(RoadKind.Path, -160, 300, -60, 420);
        Line(RoadKind.Highway, -1500, -760, 1600, -760, 9, 9); Line(RoadKind.HighwayWide, 1600, -796, -1500, -796, 9, 9); Line(RoadKind.Boulevard, 0, -420, 0, -1000);
        foreach (var (l, x, z) in new[] { (Look.LargePark, 520f, 420f), (Look.ElementarySchool, -180f, 560f), (Look.Hospital, 900f, 60f), (Look.SmallPark, -60f, 240f), (Look.Plaza, 60f, 250f), (Look.FireStation, -500f, 420f), (Look.Library, 60f, -240f), (Look.ParkingGarage, 230f, -170f), (Look.Museum, 1200f, 90f), (Look.TramDepot, 820f, -40f), (Look.CommunityGarden, -300f, 660f) }) SimTest.Civic(c, l, P(x, z));
        foreach (var e in c.Net.Edges.Values.ToArray()) if (c.Net.Edges.ContainsKey(e.Id) && MathF.Abs(e.C.A.Y - Z) < 2 && MathF.Abs(e.C.B.Y - Z) < 2 && e.C.A.X > X - 720 && e.C.B.X < X + 1500 && e.C.A.X < X + 1500) c.SetExtra(e, RoadOpt.Tram, true, out _);
        // A railway along the north with two stations, a subway across the middle.
        void Join(Look l, Vector2 a, Vector2 b, RoadKind k) { var pa = c.PlanCivic(CivicDef.Of(l), a); var pb = c.PlanCivic(CivicDef.Of(l), b); if (pa.Error != null || pb.Error != null) { GD.Print($"BAD  {l}: {pa.Error} {pb.Error}"); return; } var ba = c.PlaceCivic(pa); var bb = c.PlaceCivic(pb); var ta = c.Rail.Nearest(City.TrackPoint(ba), 9, out _, e => e.T.Kind == k); var tb = c.Rail.Nearest(City.TrackPoint(bb), 9, out _, e => e.T.Kind == k); float Far(RoadNode n, Building o) => k == RoadKind.Rail ? n.P.Y : n.P.DistanceTo(o.Center); var na = Far(ta.A, bb) < Far(ta.B, bb) ? ta.A : ta.B; var nb = Far(tb.A, ba) < Far(tb.B, ba) ? tb.A : tb.B; var da = (na.P - ta.Other(na).P).Normalized(); var db = (tb.Other(nb).P - nb.P).Normalized(); var east = new Vector2(1, 0); var way = k == RoadKind.Subway ? PathMaker.Smooth(na.P, da, nb.P, db) : PathMaker.Smooth(na.P, da, P(-560, -620), east).Append(Curve2.Line(P(-560, -620), P(560, -620))).Concat(PathMaker.Smooth(P(560, -620), east, nb.P, db)).ToList(); var q = c.RailPlanner.Plan(way, RoadType.Of(k), 0, 0); if (c.BuildTrack(q) == null) GD.Print($"BAD  {k}: {q.Error}"); }
        Join(Look.TrainStation, P(-760, -200), P(760, -200), RoadKind.Rail); Join(Look.SubwayStation, P(-200, -150), P(400, 160), RoadKind.Subway);
        c.FinishAll(); c.StepDay(); c.Utilities(); c.TakeOverAutomatic(); c.TrafficNow(); while (c.Hour is < 7.9f or > 8.7f) { c.StepDay(); c.TrafficDone(); } return c;
    }

    void At(float x, float z, float dist, float yaw, float pitch) { _g.Rig.Focus = new Vector3(X + x, _c.Hf.Sample(X + x, Z + z), Z + z); _g.Rig.Dist = dist; _g.Rig.Yaw = yaw; _g.Rig.Pitch = pitch; _g.Rig.Jump(); }
    async Task Shot(string n, int wait = 22) { await Frames(wait); while (_g.Map.On && _g.Map.Waiting > 0) await Frame(); if (wait > 0) await ToSignal(GetTree().CreateTimer(0.45), SceneTreeTimer.SignalName.Timeout); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); if (n != "") GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(_dir, n + ".png")); }
    /// <summary>Mean frame time and time on the graphics chip over a second and a half.</summary>
    async Task<(double ms, double gpu, double cpu)> Pace()
    {
        await Frames(25); var id = GetViewport().GetViewportRid(); double t = 0, gpu = 0, cpu = 0; int n = 0; ulong a = Time.GetTicksUsec(); while (t < 1500) { await Frame(); ulong b = Time.GetTicksUsec(); t += (b - a) / 1000.0; a = b; gpu += RenderingServer.ViewportGetMeasuredRenderTimeGpu(id); cpu += RenderingServer.ViewportGetMeasuredRenderTimeCpu(id) + RenderingServer.GetFrameSetupTimeCpu(); n++; } return (t / n, gpu / n, cpu / n);
    }
    async Task Compare(string n)
    {
        _g.Map.On = false; await Frames(20); while (_g.Blds.Waiting > 0) await Frame(); var a = await Pace(); double va = Performance.GetMonitor(Performance.Monitor.RenderVideoMemUsed) / 1048576; int da = (int)Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame); _g.Map.On = true; await Frames(30); var b = await Pace(); int db = (int)Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame);
        Check($"{n}: the map costs less", b.gpu < a.gpu && b.ms < a.ms + 0.3, $"frame {a.ms:0.0} to {b.ms:0.0} ms, graphics {a.gpu:0.0} to {b.gpu:0.0} ms, drawing on the processor {a.cpu:0.0} to {b.cpu:0.0} ms, draw calls {da} to {db}, video memory {va:0} to {Performance.GetMonitor(Performance.Monitor.RenderVideoMemUsed) / 1048576:0} MB");
    }
    async Task Open(Func<City> make) { if (_g == null) { Game.TestCity = make; _g = new Game(); AddChild(_g); } else _g.Open(make, true); await Frames(3); while (_g.Life == null || _g.Busy) await Frame(); _c = _g.City; while (_c.Current is { } m) _c.Answer(m, 0); _g.Hud.CloseWindow(); _g.HoldHour = 10; _c.Paused = true; while (_g.Blds.Waiting > 0) await Frame(); }

    public override async void _Ready() { try { await All(); } catch (Exception e) { GD.Print("BAD  stopped: " + e); } GetTree().Quit(); }
    async Task All()
    {
        _dir = ProjectSettings.GlobalizePath(ShotRig.Arg("out", "user://map")); System.IO.Directory.CreateDirectory(_dir); DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1600, 900)); Game.TestMouse = new Vector2(800, 40); string only = ShotRig.Arg("only"); bool Do(string n) => only == "" || only.Split(',').Contains(n); bool hud = ShotRig.Arg("hud") != ""; if (ShotRig.Arg("preset") != "") Gfx.Preset = (GfxPreset)int.Parse(ShotRig.Arg("preset"));
        if (Do("town"))
        {
            await Open(Town); _g.Hud.Visible = hud; if (ShotRig.Arg("preset") != "") Gfx.Set((GfxPreset)int.Parse(ShotRig.Arg("preset"))); DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled); At(0, 60, 1500, 0.35f, 0.95f); await Shot("t0 living", 40); double t0 = Time.GetTicksUsec(); _g.Map.On = true; GD.Print($"     map on in {(Time.GetTicksUsec() - t0) / 1000:0} ms"); await Frames(6); await Shot("t0 half way", 0); await Shot("t1 town");
            if (Do("tools"))
            {
                // Building goes on while the map is up.
                At(300, 480, 500, 0.3f, 0.9f); _g.Hud.OpenGroup("Roads"); _g.RoadT.Kind = RoadKind.Avenue; _g.RoadT.Mode = RoadMode.Straight; _g.RoadT.Aim = 14; _g.Tool.Hover(P(100, 420), false); _g.Tool.Click(P(100, 420), true); _g.Tool.Click(P(100, 420), false); _g.Tool.Hover(P(400, 420), false); Game.TestMouse = _g.Rig.Cam.UnprojectPosition(new Vector3(X + 400, 14, Z + 420)); await Shot("u1 avenue being drawn"); int n = _c.Net.Edges.Count; _g.Tool.Click(P(400, 420), true); _g.Tool.Click(P(400, 420), false); _g.SetTool(null); Game.TestMouse = new Vector2(800, 40); await Shot("u2 avenue built"); Check("a road built on the map shows", _c.Net.Edges.Count > n);
                _g.CivicT.Def = CivicDef.Of(Look.LargePark); _g.SetTool(_g.CivicT); Game.TestMouse = _g.Rig.Cam.UnprojectPosition(new Vector3(X + 260, 14, Z + 520)); await Shot("u3 park being placed"); var pl = _c.PlanCivic(_g.CivicT.Def, P(260, 520)); if (pl.Error == null) _c.PlaceCivic(pl); _c.FinishAll(); _g.SetTool(null); Game.TestMouse = new Vector2(800, 40); await Shot("u4 park placed", 60); _g.Hud.OpenGroup("Zones"); await Shot("u5 zones"); _g.SetTool(null); _g.Hud.OpenGroup(null); _g.SetView(DataView.Land); await Shot("u6 land value", 60); _g.SetView(DataView.None); _g.Hud.Visible = hud;
            }
            {
                // Clicks and the M key go through the same doors as the player's, and the city lives on under the map.
                async Task Click(Vector3 p) { At(p.X - X, p.Z - Z, 300, 0.4f, 0.9f); await Frames(2); var s = _g.Rig.Cam.UnprojectPosition(p); Game.TestMouse = s; GetViewport().PushInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = s, GlobalPosition = s }); await Frames(2); } void M() => GetViewport().PushInput(new InputEventKey { Keycode = Key.M, Pressed = true });
                var b = _c.Buildings.Values.Where(q => !q.IsHome).OrderBy(q => q.Center.DistanceTo(P(60, 40))).First(); await Click(new Vector3(b.Center.X, b.Y + 2, b.Center.Y)); Check("a click picks a building", _g.SelB == b, $"{_g.SelB?.Name}"); var e = _c.Net.Nearest(P(-60, 0), 12, out _); var m = e.C.At(e.Length / 2); await Click(new Vector3(m.X, e.HeightAt(e.Length / 2), m.Y)); Check("a click picks a road", _g.SelE == e, $"{_g.SelE?.Name}"); _g.Select(null, null); Game.TestMouse = new Vector2(800, 40);
                M(); await Frames(3); Check("M closes the map", !_g.Map.On); M(); await Frames(3); Check("and opens it again", _g.Map.On); double d0 = _c.Day, worst = 0; _c.Speed = 3; _c.Paused = false; ulong a = Time.GetTicksUsec(), t1 = a + 5000000; while (a < t1) { await Frame(); ulong z = Time.GetTicksUsec(); worst = Math.Max(worst, (z - a) / 1000.0); a = z; } _c.Paused = true; Check("the city lives on under the map", _c.Day > d0, $"{_c.Day - d0:0.0} days, worst frame {worst:0} ms");
            }
            At(0, 150, 1500, 0, 1.55f); await Shot("t2 from above"); At(80, 0, 620, 0.5f, 0.85f); await Shot("t3 center"); At(160, 60, 260, 0.4f, 0.8f); await Shot("t4 roundabout"); At(-300, 480, 420, 0.2f, 1.0f); await Shot("t5 winding"); At(300, -500, 700, 0.7f, 0.6f); await Shot("t6 highway"); At(100, -100, 900, 0.6f, 0.28f); await Shot("t7 low"); At(300, 300, 3800, 0.2f, 1.1f); await Shot("t8 high");
            _g.Map.Traffic = true; At(0, 0, 620, 0.0f, 1.1f); await Shot("t9 traffic", 40); _g.Map.Traffic = false; _g.Map.Transit = true; At(0, -100, 1300, 0.2f, 1.05f); await Shot("t10 transit", 40); _g.Map.Transit = false; _g.Hud.Visible = true; _g.Select(_c.Buildings.Values.Where(b => !b.IsHome).OrderBy(b => b.Center.DistanceTo(P(0, 40))).First(), null); At(0, 0, 420, 0.4f, 0.8f); await Shot("t11 selected"); _g.Select(null, _c.Net.Nearest(P(-60, 0), 12, out _)); await Shot("t12 road selected"); _g.Select(null, null); _g.Hud.Visible = hud; _g.Map.On = false; await Shot("t13 living again", 40); _g.HoldHour = 22; await Shot("t14 night", 60); _g.Map.On = true; await Shot("t15 map at night"); Check("the map knows no night", Gfx.Night < 0.01f, $"{Gfx.Night}"); _g.Map.On = false; await Shot("t16 night again", 60); Check("and gives it back", Gfx.Night > 0.9f, $"{Gfx.Night}"); _g.HoldHour = 10;
        }
        if (Do("land"))
        {
            // Untouched land: what woods, lakes and hills look like. Opened with the map still on, which has to close by itself.
            if (_g != null) _g.Map.On = true; await Open(() => Game.Fresh("Lakes", (MapKind)2, 11)); Check("opening another city closes the map", !_g.Map.On); _g.Hud.Visible = hud; _g.Map.On = true; At(0, 0, 5000, 0.3f, 1.0f); await Shot("l1 lakes"); At(600, 300, 1500, 0.8f, 0.6f); await Shot("l2 lakes near"); await Open(() => Game.Fresh("Canyons", (MapKind)5, 7)); _g.Hud.Visible = hud; _g.Map.On = true; At(0, 0, 4000, 0.3f, 0.7f); await Shot("l3 canyons");
        }
        if (Do("big"))
        {
            await Open(() => { var q = SaveGame.Load(System.IO.Path.Combine(SaveGame.Dir, "zz mega.city")); q.CivicSize = BuildingFactory.CivicSize; q.NameMaker = Names.Make; return q; }); _g.Hud.Visible = hud; DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled); if (ShotRig.Arg("preset") != "") Gfx.Set((GfxPreset)int.Parse(ShotRig.Arg("preset"))); RenderingServer.ViewportSetMeasureRenderTime(GetViewport().GetViewportRid(), true); GD.Print($"{_c.Population:N0} people, {_c.Buildings.Count:N0} buildings, {_c.Net.Edges.Count:N0} roads, {_c.Hoods.Count} neighborhoods, preset {Gfx.Preset}, {GetViewport().GetVisibleRect().Size}");
            At(100, 0, 900, 0.7f, 0.5f); await Frames(30); while (_g.Blds.Waiting > 0) await Frame(); double t0 = Time.GetTicksUsec(); _g.Map.On = true; GD.Print($"     map on in {(Time.GetTicksUsec() - t0) / 1000:0} ms"); await Shot("b1 downtown", 30);
            At(0, 0, 4200, 0.6f, 0.75f); await Shot("b2 whole city"); At(0, 0, 5000, 0, 1.55f); await Shot("b3 from above"); At(300, 200, 2000, 0, 1.5f); await Shot("b4 districts"); At(300, 200, 1000, 0, 1.5f); await Shot("b5 blocks"); At(80, 6, 330, 1.5f, 0.9f); await Shot("b6 streets"); At(0, 0, 1500, 2.4f, 0.2f); await Shot("b7 skyline");
            _g.Map.Traffic = true; At(0, 0, 1600, 0.3f, 1.2f); await Shot("b8 traffic", 40); _g.Map.Traffic = false;
            if (only.Contains("parts"))
            {
                // What each part of the map costs on the graphics chip.
                foreach (var (name, view) in new (string, Action)[] { ("whole city", () => At(0, 0, 4200, 0.6f, 0.75f)), ("downtown", () => At(100, 0, 900, 0.7f, 0.5f)) })
                {
                    view(); _g.Map.On = true; await Frames(20); async Task Part(string n, Action off, Action on) { off(); var p = await Pace(); GD.Print($"     {name}, {n}: {p.gpu:0.0} ms, {Performance.GetMonitor(Performance.Monitor.RenderTotalPrimitivesInFrame) / 1e6:0.00}M triangles, {Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame)} calls"); on(); } var vp = GetViewport(); var world = _g.GetNode<Node3D>("World"); var sun = _g.Sky.Sun; var roads = _g.Map.GetChildren().OfType<MapRoads>().First(); var land = world.GetChildren().OfType<TerrainView>().First(); var names = _g.Hud.GetParent().GetChildren().OfType<MapLabels>().First();
                    await Part("all", () => { }, () => { }); var bl = _g.Map.GetChildren().OfType<MapBuildings>().First(); await Part("no buildings", () => bl.Visible = false, () => bl.Visible = true); await Part("no roads", () => roads.Visible = false, () => roads.Visible = true); await Part("no land", () => land.Visible = false, () => land.Visible = true); await Part("no names", () => names.Visible = false, () => names.Visible = true); await Part("no smoothing", () => vp.ScreenSpaceAA = Viewport.ScreenSpaceAAEnum.Disabled, () => vp.ScreenSpaceAA = Viewport.ScreenSpaceAAEnum.Smaa); await Part("no sun", () => sun.Visible = false, () => sun.Visible = true); await Part("msaa 2x", () => vp.Msaa3D = Viewport.Msaa.Msaa2X, () => vp.Msaa3D = Viewport.Msaa.Disabled);
                }
            }
            if (Do("motion"))
            {
                // The camera on the move: nothing may blink, and nothing may stutter.
                // Turning sweeps every street name through its neighbours, so there some have to give way.
                async Task Fly(string n, float secs, Action<float> each) { each(0); _g.Rig.Jump(); await Shot("", 20); MapLabels.Flickers = 0; MapLabels.Spent = 0; float t = 0; int f = 0; double worst = 0; ulong a = Time.GetTicksUsec(); while (t < secs) { each(t / secs); await Frame(); ulong b = Time.GetTicksUsec(); double d = (b - a) / 1000.0; a = b; worst = Math.Max(worst, d); t += (float)d / 1000; f++; if (f % 90 == 45 && n == "zoom") GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(_dir, $"m {n} {f / 90}.png")); } Check($"{n}: names do not blink", MapLabels.Flickers <= (n == "turn" ? 30 : 6), $"{MapLabels.Flickers} names changed their mind within a second, {secs * 1000 / f:0.0} ms a frame, worst {worst:0} ms, choosing names {MapLabels.Spent / f:0.00} ms a frame"); }
                void Go(float x, float z, float dist, float yaw, float pitch) { _g.Rig.Focus = new Vector3(X + x, _c.Hf.Sample(X + x, Z + z), Z + z); _g.Rig.Dist = dist; _g.Rig.Yaw = yaw; _g.Rig.Pitch = pitch; }
                await Fly("pan", 5, k => Go(-700 + 1400 * k, 100, 800, 0.3f, 1.0f)); await Fly("turn", 5, k => Go(100, 0, 700, 0.3f + 3 * k, 0.9f)); await Fly("zoom", 6, k => Go(100, 0, 3600 * MathF.Pow(0.055f, k), 0.3f, 1.1f)); await Fly("tilt", 4, k => Go(100, 0, 900, 0.3f, 0.35f + 1.2f * k));
            }
            if (Do("pace")) { At(0, 0, 4200, 0.6f, 0.75f); await Compare("whole city"); At(100, 0, 900, 0.7f, 0.5f); await Compare("downtown"); At(80, 6, 70, 1.5f, 0.3f); await Compare("street"); At(300, 200, 1000, 0, 1.5f); await Compare("blocks from above"); }
            _g.Map.On = true; string pic = await _g.Map.SavePicture(); using var img = pic == null ? null : Image.LoadFromFile(pic); Check("the picture is twice the size", img != null && img.GetSize() == GetWindow().Size * 2, $"{pic} {img?.GetSize()}"); if (img != null) { img.SavePng(System.IO.Path.Combine(_dir, "b9 saved.png")); System.IO.File.Delete(pic); }
        }
        GD.Print(_bad == 0 ? "MAP GOOD" : $"{_bad} PROBLEMS");
    }
}