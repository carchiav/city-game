using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>Grows a town and takes pictures of the real running game.</summary>
public partial class Show : Node3D
{
    static float _ox, _oz; Game _g;

    public static Vector2 At => new(_ox, _oz);
    public static City Make()
    {
        var c = Game.Fresh("Cedar Falls", (MapKind)int.Parse(ShotRig.Arg("map", "0")), int.Parse(ShotRig.Arg("seed", "12"))); c.CivicSize = BuildingFactory.CivicSize; c.NameMaker = Names.Make; c.Free = true; c.Prepare();
        // The flattest dry kilometre.
        float best = 1e9f; for (float z = 1400; z < 6600; z += 160) for (float x = 1200; x < 5800; x += 160) { float lo = 1e9f, hi = -1e9f, sum = 0; for (int j = -4; j <= 4; j++) for (int i = 0; i <= 10; i++) { float h = c.Hf.Sample(x + i * 120, z + j * 118); lo = Math.Min(lo, h); hi = Math.Max(hi, h); sum += h; } float s = hi - lo + (lo < 2.5f ? 300 : 0) + new Vector2(x + 500, z).DistanceTo(new Vector2(4096, 4096)) * 0.004f; if (s < best) { best = s; _ox = x; _oz = z; } }
        GD.Print($"town at {_ox:0},{_oz:0}, relief {best:0.0}"); float ox = _ox, oz = _oz; SimTest.StarterTown(c, ox, oz);
        bool Way(RoadKind k, params Curve2[] l) { var pl = c.Planner.Plan(l.ToList(), RoadType.Of(k), 0, 0); if (!pl.Ok) { GD.Print("  curve: " + pl.Error); return false; } c.BuildRoad(pl); return true; }
        // A curved suburb south-east and a crescent north-east.
        float ex = ox + 960; Way(RoadKind.Road, Curve2.Line(new(ex, oz + 224), new(ex + 160, oz + 224)), Curve2.Arc(new(ex + 160, oz + 344), 120, -MathF.PI / 2, MathF.PI / 2), Curve2.Line(new(ex + 280, oz + 344), new(ex + 280, oz + 448))); Way(RoadKind.Street, Curve2.Line(new(ex, oz - 336), new(ex + 120, oz - 336)), Curve2.Arc(new(ex + 120, oz - 216), 120, -MathF.PI / 2, MathF.PI / 2), Curve2.Line(new(ex + 240, oz - 216), new(ex + 240, oz - 40)));
        Way(RoadKind.Street, Curve2.Line(new(ex, oz + 448), new(ex + 280, oz + 448))); if (c.BuildRoundabout(new Vector2(ox + 1120, oz), 26)) { } else GD.Print("  roundabout: " + c.TestRoundabout(new Vector2(ox + 1120, oz), 26, out _));
        SimTest.ZoneRect(c, Zone.ResLow, ox + 520, oz - 470, ox + 1240, oz - 20); SimTest.ZoneRect(c, Zone.ResMed, ox + 60, oz - 470, ox + 520, oz - 120); SimTest.ZoneRect(c, Zone.ComMed, ox + 60, oz - 60, ox + 700, oz + 60); SimTest.ZoneRect(c, Zone.ResMed, ox + 60, oz + 62, ox + 520, oz + 230); SimTest.ZoneRect(c, Zone.ComHigh, ox + 520, oz + 62, ox + 740, oz + 230); SimTest.ZoneRect(c, Zone.ResLow, ox + 740, oz + 62, ox + 1300, oz + 500); SimTest.ZoneRect(c, Zone.IndMed, ox + 60, oz + 232, ox + 520, oz + 470);
        var o = new Vector2(ox, oz); foreach (var (l, at) in new[] { (Look.GasPlant, new Vector2(-600, 100)), (Look.GasPlant, new Vector2(-600, -110)), (Look.GasPlant, new Vector2(-470, 110)), (Look.WaterTower, new(-300, 60)), (Look.WaterPump, new(-380, -60)), (Look.LargePark, new(400, -170)), (Look.ElementarySchool, new(620, -280)), (Look.Playground, new(840, -160)), (Look.CommunityGarden, new(230, -280)), (Look.Plaza, new(330, 60)), (Look.SportsCourts, new(850, 280)), (Look.PoliceStation, new(180, 60)), (Look.Clinic, new(180, -60)), (Look.HighSchool, new(850, 390)), (Look.FireStation, new(60, 340)), (Look.Landfill, new(-900, 120)), (Look.WaterTower, new(-420, 60)), (Look.GasPlant, new(-740, -100)), (Look.WaterPump, new(-460, -60)), (Look.DogPark, new(1180, 330)) }) SimTest.Civic(c, l, o + at);
        c.Utilities(); int days = int.Parse(ShotRig.Arg("days", "2200")); for (int d = 0; d < days; d++) { c.StepDay(); if (d % 12 == 0) c.TrafficNow(); if (d % 365 == 364) GD.Print($"  year {d / 365 + 1}: {c.Population} people, {c.Jobs} jobs, {c.Buildings.Count} buildings"); } c.TrafficNow(); c.Free = false; c.Money = 41.3e6; c.ClearUndo(); return c;
    }

    public override async void _Ready()
    {
        DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1600, 900)); string dir = ProjectSettings.GlobalizePath(ShotRig.Arg("out", "user://show")); System.IO.Directory.CreateDirectory(dir); Game.TestCity = Make;
        _g = new Game(); AddChild(_g); if (ShotRig.Arg("preset") != "") Gfx.Set((GfxPreset)int.Parse(ShotRig.Arg("preset"))); while (_g.Life == null || _g.Busy) await Frame(); while (_g.Blds.Waiting > 0 && Time.GetTicksMsec() < 200000) await Frame(); GD.Print("looks: " + string.Join(", ", _g.City.Buildings.Values.GroupBy(b => b.Look).OrderByDescending(q => q.Count()).Select(q => $"{q.Key} {q.Count()}"))); GD.Print($"buildings ready at {Time.GetTicksMsec() / 1000.0:0.0} s, waiting {_g.Blds.Waiting}"); var only = ShotRig.Arg("only").Split(',', StringSplitOptions.RemoveEmptyEntries);
        var c = _g.City; Vector3 V(float x, float z) => new(_ox + x, Math.Max(c.Hf.Sample(_ox + x, _oz + z), 0), _oz + z); Building Of(params Look[] l) => c.Buildings.Values.Where(b => l.Contains(b.Look) && b.State == BuildState.Active).OrderBy(b => b.Center.DistanceTo(new Vector2(_ox + 500, _oz))).FirstOrDefault();
        void At(Vector3 p, float dist, float yaw, float pitch) { _g.Rig.Follow = null; _g.Life.Following = false; _g.Rig.Focus = p; _g.Rig.Dist = dist; _g.Rig.Yaw = yaw; _g.Rig.Pitch = pitch; _g.Rig.Jump(); }
        void Face(Building b, float dist, float pitch, float turn = 0.5f) { if (b != null) At(new Vector3(b.Center.X, b.Y + 3, b.Center.Y), dist, MathF.Atan2(b.Front.X, b.Front.Y) + turn, pitch); }
        async Task Shot(string n, float secs, Action a) { if (only.Length > 0 && !only.Any(n.StartsWith)) return; RenderingServer.ViewportSetMeasureRenderTime(GetViewport().GetViewportRid(), true); Life.StepWorst = 0; _g.SetView(DataView.None); a(); double t = 0; int k = 0; double sum = 0; while (t < secs) { await Frame(); if (n != "ui letter" && _g.City.Current is { } mail) { _g.City.Answer(mail, 0); if (!n.StartsWith("ui")) _g.Hud.CloseWindow(); _g.City.Paused = false; } t += GetProcessDeltaTime(); if (t > secs / 2) { sum += GetProcessDeltaTime(); k++; } } await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(dir, n + ".png")); GD.Print($"[shot] {n}: {sum / Math.Max(1, k) * 1000:0} ms a frame, cars {_g.Life.Cars.Count}, walkers {_g.Life.Walkers.Count}, draws {Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame)}, {Performance.GetMonitor(Performance.Monitor.RenderTotalPrimitivesInFrame) / 1e6:0.0}M triangles, graphics {RenderingServer.ViewportGetMeasuredRenderTimeGpu(GetViewport().GetViewportRid()):0} ms, life {Life.StepMs:0.0} ms worst {Life.StepWorst:0.0}, video memory {Performance.GetMonitor(Performance.Monitor.RenderVideoMemUsed) / 1048576:0} MB"); }
        _g.HoldHour = 10.5f; _g.Hud.Visible = true;
        await Shot("01 town", 4, () => At(V(560, 0), 1150, 0.6f, 0.62f));
        await Shot("02 neighbourhood", 5, () => At(V(860, -230), 250, 0.9f, 0.52f));
        await Shot("03 main street", 6, () => At(V(420, 0), 62, 1.52f, 0.2f));
        await Shot("04 missing middle", 4, () => Face(Of(Look.CottageCourt) ?? Of(Look.Fourplex, Look.Triplex), 62, 0.45f));
        await Shot("05 shops", 4, () => Face(Of(Look.MixedUse, Look.ShopSmall, Look.StripMall), 70, 0.35f));
        if (ShotRig.Arg("scalers") != "")
        {
            var vp = GetViewport(); foreach (var (n, mode, scale, sharp, aa) in new[] { ("a now", Viewport.Scaling3DModeEnum.Fsr, 0.72f, 0.5f, Viewport.ScreenSpaceAAEnum.Fxaa), ("b soft", Viewport.Scaling3DModeEnum.Fsr, 0.72f, 1.6f, Viewport.ScreenSpaceAAEnum.Fxaa), ("c bilinear", Viewport.Scaling3DModeEnum.Bilinear, 0.75f, 0.5f, Viewport.ScreenSpaceAAEnum.Fxaa), ("d fsr2", Viewport.Scaling3DModeEnum.Fsr2, 0.67f, 0.4f, Viewport.ScreenSpaceAAEnum.Disabled), ("e smaa soft", Viewport.Scaling3DModeEnum.Fsr, 0.75f, 1.2f, Viewport.ScreenSpaceAAEnum.Smaa), ("f native", Viewport.Scaling3DModeEnum.Bilinear, 1f, 0.5f, Viewport.ScreenSpaceAAEnum.Fxaa) })
                await Shot("scaler " + n, 4, () => { Face(Of(Look.MixedUse, Look.ShopSmall, Look.StripMall), 70, 0.35f); vp.Scaling3DMode = mode; vp.Scaling3DScale = scale; vp.FsrSharpness = sharp; vp.ScreenSpaceAA = aa; });
            GraphicsSettings.Apply(Gfx.Preset, vp, _g.Sky);
        }
        await Shot("06 offices", 4, () => Face(Of(Look.OfficeTower, Look.OfficeMid) ?? Of(Look.OfficeLow, Look.OfficePark, Look.OfficeSmall), 110, 0.38f));
        await Shot("07 light industry", 4, () => Face(Of(Look.LightFactory, Look.FlexIndustrial, Look.Warehouse), 120, 0.45f));
        await Shot("08 curves and roundabout", 4, () => At(V(1130, 0), 230, 0.4f, 0.8f));
        await Shot("09 person", 7, () => { At(V(420, 0), 60, 1.15f, 0.3f); });
        var w = _g.Life.Walkers.Where(x => x.Total - x.S > 30).OrderBy(x => new Vector2(x.Pos.X - _ox - 420, x.Pos.Z - _oz).Length()).FirstOrDefault(); if (w != null) await Shot("10 following a person", 4, () => { _g.Life.Select(w); _g.ToggleFollow(); _g.Rig.Dist = 7; _g.Rig.Pitch = 0.16f; _g.Rig.Yaw = MathF.Atan2(w.Dir.X, w.Dir.Z) + 0.5f; });
        var v = _g.Life.Cars.Where(x => x.Kind != VehicleKind.Bus && x.V > 3).OrderBy(x => new Vector2(x.Pos.X - _ox - 420, x.Pos.Z - _oz).Length()).FirstOrDefault(); if (v != null) await Shot("11 following a car", 4, () => { _g.Life.Select(v); _g.Life.Following = false; _g.ToggleFollow(); _g.Rig.Dist = 14; _g.Rig.Pitch = 0.22f; _g.Rig.Yaw = MathF.Atan2(-v.Dir.X, -v.Dir.Z) + 0.6f; });
        _g.Life.Select(null);
        if (ShotRig.Arg("ui") != "")
        {
            // Every window once, with a town and people behind it.
            var hs = c.Buildings.Values.Where(b => b.IsHome && b.Count > 1).Take(24).ToList(); foreach (var h in hs) c.Meet(People.Of(c, h, 0)); for (int d = 0; d < 400; d++) { c.StepDay(); if (d % 40 == 0) await Frame(); while (c.Current is { } l0) c.Answer(l0, 0); }
            foreach (string n in new[] { "money", "people", "friends", "charts", "news", "menu", "new", "load", "settings", "help", "maps" }) await Shot("ui " + n, 0.7f, () => _g.Hud.Show(n)); _g.Hud.Show("");
            await Shot("ui title", 1.5f, () => { _g.Rig.Pitch = 0.35f; _g.Hud.ShowTitle(true); }); _g.Hud.ShowTitle(false); c.Send("teachers"); await Shot("ui letter", 0.7f, () => _g.Hud.Show("letter")); while (c.Current is { } l1) c.Answer(l1, 0); _g.Hud.Show("");
            var who = c.Friends.OrderByDescending(k => k.Life.Count).First(k => k.Gone == ""); await Shot("ui person", 1.5f, () => { var h = c.Buildings[who.P.Home]; At(new Vector3(h.Center.X, h.Y, h.Center.Y), 90, 0.6f, 0.4f); _g.Life.SelectAt(who.P, h); }); _g.Life.Select(null);
            await Shot("ui home", 1, () => { var h = Of(Look.House, Look.Duplex); Face(h, 90, 0.4f); _g.Select(h, null); }); await Shot("ui school", 1, () => { var h = Of(Look.ElementarySchool); Face(h, 160, 0.45f); _g.Select(h, null); }); await Shot("ui office", 1, () => { var h = Of(Look.OfficeLow, Look.OfficePark); Face(h, 120, 0.4f); _g.Select(h, null); }); await Shot("ui road", 1, () => { var e = c.Net.Edges.Values.OrderByDescending(x => x.TotalCars).First(); At(e.Pos(e.Length / 2), 160, 0.6f, 0.6f); _g.Select(null, e); }); _g.Select(null, null);
            foreach (string gname in new[] { "Utilities", "Services", "Parks", "Landmarks", "Transit" }) await Shot("ui tray " + gname, 0.6f, () => _g.Hud.OpenGroup(gname)); _g.SetTool(null); _g.ToggleDev(); await Shot("ui tray Buildings", 1, () => _g.Hud.OpenGroup("Buildings")); _g.SetTool(null); _g.ToggleDev();
        }
        if (ShotRig.Arg("dev") != "")
        {
            // Dev mode: put a skyline and some props in a field, save through the game, load it again and look at the same place.
            _g.ToggleDev(); var spot = new Vector2(_ox + 1500, _oz + 700); int i = 0; foreach (var (lk, st, wc, dc) in new[] { (Look.OfficeTower, 8, 5, 5), (Look.ApartmentTower, 8, 5, 5), (Look.Hotel, 5, 4, 5), (Look.Museum, 4, 9, 7), (Look.CourtyardApartment, 4, 5, 5), (Look.Mansion, 3, 5, 5) }) { c.PlaceFree(lk, st, 3, 100 + i, spot + new Vector2(i % 3 * 80, i / 3 * 90), i * 0.35f, wc, dc, true); i++; }
            for (int k = 0; k < 30; k++) c.PlaceTree(k % 5, spot + new Vector2(-40 + k * 9, 48), 9, k); for (int k = 0; k < 8; k++) { c.PlaceProp(PropKind.Car, k % 6, k, new Vector3(spot.X + k * 8, c.Hf.Sample(spot.X + k * 8, spot.Y + 40), spot.Y + 40), 0); c.PlaceProp(PropKind.Person, k, k * 9, new Vector3(spot.X + k * 3, c.Hf.Sample(spot.X + k * 3, spot.Y + 34), spot.Y + 34), k); }
            c.FinishAll(); void Look_() => At(new Vector3(spot.X + 80, _g.City.Hf.Sample(spot.X + 80, spot.Y + 40), spot.Y + 40), 260, 0.5f, 0.4f); await Shot("dev placed", 3, Look_); int pop = c.Population, blds = c.Buildings.Count, props = c.Props.Count; _g.SaveNow("zz show"); for (int k = 0; k < 90; k++) await Frame();
            string f = System.IO.Path.Combine(SaveGame.Dir, "zz show.city"); GD.Print($"in-game save: {(System.IO.File.Exists(f) ? new System.IO.FileInfo(f).Length / 1024 + " KB" : "MISSING")}"); await Shot("dev load window", 0.7f, () => _g.Hud.Show("load")); _g.Hud.Show(""); _g.Open(() => SaveGame.Load(f), true); for (int k = 0; k < 20 || _g.Busy; k++) await Frame(); while (_g.Blds.Waiting > 0) await Frame(); c = _g.City; GD.Print($"after loading: people {pop}/{c.Population}, buildings {blds}/{c.Buildings.Count}, props {props}/{c.Props.Count}, dev mode {c.Free}"); await Shot("dev loaded", 3, Look_); System.IO.File.Delete(f); foreach (var a in System.IO.Directory.GetFiles(SaveGame.Dir, "zz*")) GD.Print("left over: " + a);
        }
        if (ShotRig.Arg("hills") != "")
        {
            // The roads that move the most earth and are still allowed.
            var picks = new List<RoadPlan>(); foreach (var kd in new[] { RoadKind.Street, RoadKind.Avenue }) { RoadPlan top = null; for (int i = 0; i < 900; i++) { var a = new Vector2(900 + i * 337 % 6400, 900 + i * 911 % 6400); var dr = Curve2.Unit(i * 0.7f); var q = a + dr * 420; if (!W.Inside(q.X, q.Y, 200) || c.Hf.Sample(a.X, a.Y) < 6 || a.DistanceTo(new Vector2(_ox + 500, _oz)) < 1300) continue; var pl = c.Planner.Plan(new List<Curve2> { Curve2.Line(a, q) }, RoadType.Of(kd), 0, 0); if (pl.Ok && (top == null || pl.Earth > top.Earth)) top = pl; } if (top != null) picks.Add(top); }
            c.Free = true; int hn = 0; foreach (var pl in picks) { GD.Print($"hill road {pl.Type.Name}: earth {pl.Earth:0}, grade {pl.MaxGrade:P0}, bridge {pl.Bridge.Count(x => x)} of {pl.Bridge.Length}, {City.Usd(pl.Cost)} for {pl.Length:0} m"); c.BuildRoad(pl); var mid = pl.At(pl.Length / 2, out var md); await Shot("hills " + ++hn, 3, () => At(new Vector3(mid.X, c.Hf.Sample(mid.X, mid.Y), mid.Y), 260, MathF.Atan2(md.X, md.Y) + 0.9f, 0.5f)); await Shot("hills " + hn + " along", 3, () => At(new Vector3(mid.X, c.Hf.Sample(mid.X, mid.Y), mid.Y), 90, MathF.Atan2(md.X, md.Y), 0.25f)); }
        }
        await Shot("12 zoning tool", 2, () => { At(V(420, -200), 420, 0.6f, 0.85f); _g.Hud.OpenGroup("Zones"); }); await Shot("13 road tool", 2, () => { _g.Hud.OpenGroup("Roads"); }); _g.SetTool(null);
        await Shot("14 land value", 3, () => { At(V(560, 0), 1000, 0.6f, 0.9f); _g.SetView(DataView.Land); }); await Shot("15 night", 5, () => { _g.HoldHour = 21.3f; At(V(420, 0), 260, 1.0f, 0.42f); });
        GetTree().Quit();
    }
    SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
}