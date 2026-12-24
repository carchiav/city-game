using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>Pictures of what Checks measures: the new zones, a filled side of a street, the transfer station with its trains, a crash, worn roads, people waiting and crossing, a parking garage, ramps and roads drawn by hand.</summary>
public partial class ChecksLook : Node3D
{
    Game _g; City _c; int _bad; string _dir; const float X = 4096, Z = 4096; static Vector2 P(float x, float z) => new(X + x, Z + z);
    SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); async Task Wait(int n) { for (int i = 0; i < n; i++) await Frame(); }
    void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    async Task Shot(string n) { await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(_dir, n + ".png")); }
    void Look(Vector2 at, float dist, float pitch, float yaw = 0.4f) { _g.Rig.Follow = null; _g.Rig.Focus = new Vector3(at.X, Math.Max(_c.Hf.Sample(at.X, at.Y), 0), at.Y); _g.Rig.Dist = dist; _g.Rig.Pitch = pitch; _g.Rig.Yaw = yaw; _g.Rig.Jump(); }
    /// <summary>Until every building near by is drawn in full.</summary>
    async Task Built(int most = 500) { await Wait(12); for (int i = 0; i < most && _g.Blds.Waiting > 0; i++) await Frame(); await Wait(25); }
    async Task Open(Func<City> make, float hour = 11)
    {
        if (_g != null) { _g.QueueFree(); await Wait(3); } Game.TestCity = make; Game.TestMouse = new Vector2(800, 60); _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); _c = _g.City; while (_c.Current is { } m) _c.Answer(m, 0); _g.Hud.ShowDesk(); _g.HoldHour = hour; _g.Hud.Visible = false; _c.Paused = false; _c.Speed = 1;
    }
    public override async void _Ready()
    {
        _dir = ProjectSettings.GlobalizePath(ShotRig.Arg("out", "user://checks")); System.IO.Directory.CreateDirectory(_dir); DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1600, 900)); var only = ShotRig.Arg("only", "zones").Split(',');
        foreach (var (name, part) in new (string, Func<Task>)[] { ("zones", Zones), ("transfer", Transfer), ("crash", Crash), ("stops", Stops), ("walk", Walk), ("parking", Parking), ("tools", Tools) }) if (only.Contains(name)) { GD.Print("-- " + name); try { await part(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } }
        GD.Print(_bad == 0 ? "ALL GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit();
    }

    async Task Zones()
    {
        await Open(() => Checks.ZoneTown(false, 8)); _c.Paused = true;
        foreach (var z in new[] { Zone.ResLow, Zone.ResMed, Zone.OffLow, Zone.OffMed, Zone.IndHigh })
        {
            // The middle of the densest stretch of that zone.
            var l = _c.Buildings.Values.Where(b => b.Zone == z && b.Civic == null).ToList(); if (l.Count == 0) { Check($"{z} has buildings", false); continue; } var at = l.OrderByDescending(b => l.Count(o => o.Center.DistanceTo(b.Center) < 130) * 10 + l.Where(o => o.Center.DistanceTo(b.Center) < 90).Select(o => o.Look).Distinct().Count() * 6).First().Center;
            Look(at, z == Zone.IndHigh ? 330 : 210, 0.62f, 0.5f); await Built(); await Shot("zone " + z); var near = l.Where(o => o.Center.DistanceTo(at) < 170).GroupBy(b => b.Look).OrderByDescending(k => k.Count()); GD.Print($"   {z}: {string.Join(", ", near.Select(k => $"{k.Key} {k.Count()}"))}");
        }
        foreach (var (look, zone) in new[] { (CityGame.Look.GardenApartment, Zone.ResLow), (CityGame.Look.CottageCourt, Zone.ResLow), (CityGame.Look.CottageCourt, Zone.ResMed), (CityGame.Look.OfficeWarehouse, Zone.IndHigh), (CityGame.Look.FlexIndustrial, Zone.IndHigh), (CityGame.Look.OfficePark, Zone.OffLow), (CityGame.Look.OfficeLow, Zone.OffMed) }) { var b = _c.Buildings.Values.Where(b => b.Look == look && b.Zone == zone && b.State == BuildState.Active).OrderByDescending(b => Poly.Area(b.Ground)).FirstOrDefault(); if (b == null) { Check($"{look} in {zone}", false, "none"); continue; } var f = b.Front - b.Center; Look(b.Center, 105, 0.5f, MathF.Atan2(f.X, f.Y) + 0.45f); await Built(); await Shot($"{look} in {zone}"); }
    }

    async Task Transfer()
    {
        Building mid = null; string why = null; await Open(() => { var t = Checks.CrossTown(); mid = t.mid; why = t.why; for (int i = 0; i < 8; i++) { t.c.StepDay(); t.c.TrafficNow(); } return t.c; }, 8.5f); Check("both railways are joined", why == null && mid != null, why ?? $"{_c.Lines.Count(l => l.Kind == TransitKind.Train)} train lines, {Checks.Changing(_c):0} people change a day"); if (mid == null) return;
        Look(mid.Center, 190, 0.5f, 0.6f); await Built(); _c.Speed = 1; int both = 0, one = 0; double t0 = 0; float near = 999; while (t0 < 45 && both == 0)
        {
            await Frame(); t0 += GetProcessDeltaTime(); _c.Speed = t0 < 40 ? 2 : 1; var here = _g.Life.Trains.Where(x => new Vector2(x.p.X, x.p.Z).DistanceTo(mid.Center) < 75).ToList(); foreach (var x in _g.Life.Trains) near = Math.Min(near, new Vector2(x.p.X, x.p.Z).DistanceTo(mid.Center)); if (here.Count > 0 && one == 0) { one++; _c.Paused = true; await Wait(3); await Shot("transfer one train"); _c.Paused = false; }
            if (here.Select(x => x.l).Distinct().Count() > 1) { both++; _c.Paused = true; await Wait(3); await Shot("transfer two trains"); Look(mid.Center, 95, 0.28f, 1.1f); await Built(60); await Shot("transfer two trains close"); Look(mid.Center, 240, 1.1f, 0.2f); await Built(60); await Shot("transfer from above"); }
        }
        Check("trains call at both levels", one > 0, $"{(both > 0 ? "both at once" : "one at a time")} after {t0:0} s, nearest {near:0} m"); if (both == 0) { Look(mid.Center, 95, 0.28f, 1.1f); await Built(60); await Shot("transfer close"); } _c.Paused = false;
    }
    /// <summary>Low over the road, looking along it at something beside it: side 1 is right of the road, turn is how far the camera leans out over the other lane.</summary>
    void Down(RoadEdge e, float s, int side, float lat, float dist, float pitch, int from, float turn = 0.45f) { var d = e.C.Dir(s) * from - e.C.Right(s) * side * turn; _g.Rig.Follow = null; Look(e.C.At(s) + e.C.Right(s) * side * lat, dist, pitch, MathF.Atan2(d.X, d.Y)); }
    /// <summary>Takes the trees away around a spot, for a clear view.</summary>
    void Fell(Vector2 at, float r = 60) => _c.Trees.RemoveWhere(new Rect2(at, Vector2.Zero).Grow(r), t => true);
    async Task Crash()
    {
        await Open(() => { var c = Checks.SignTown(5000); foreach (var e in c.Net.Edges.Values) e.Wear = 0.02f; return c; }, 10); var l = _c.Net.Edges.Values.Where(e => e.T.Kind == RoadKind.Street && e.Length > 100).OrderBy(e => e.C.At(e.Length / 2).DistanceTo(P(-780, 60))).ToList(); var road = _c.Net.Edges.Values.Where(e => e.T.Kind == RoadKind.Road && e.Length > 100).OrderBy(e => e.C.At(e.Length / 2).DistanceTo(P(-300, 0))).First();
        // The same street new and worn out.
        var s = l[0]; Fell(s.C.At(s.Length / 2)); Down(s, s.Length / 2, 1, 0, 24, 0.3f, 1, 0.1f); await Built(); await Shot("road new"); foreach (var e in _c.Net.Edges.Values) e.Wear = 1; await Wait(60); await Shot("road worn out"); foreach (var e in _c.Net.Edges.Values) e.Wear = 0.6f; await Wait(60); await Shot("road half worn");
        foreach (var (e, name) in new[] { (s, "crash on a street"), (road, "crash on a road") }) { _c.DevCrash(e); var at = e.C.At(e.Length / 2); int w = e.Id % 2 == 0 ? 0 : 1; Fell(at); Down(e, e.Length / 2 + (w == 0 ? -4 : 4), w == 0 ? 1 : -1, e.T.Asphalt - 1.5f, 19, 0.3f, w == 0 ? -1 : 1, 0.7f); for (int i = 0; i < 420; i++) await Frame(); Check($"{name}: three cars stand there", _c.CrashedNow.Contains(e), $"{e.Crash:0.0} h left, {_g.Life.Cars.Count(v => new Vector2(v.Pos.X, v.Pos.Z).DistanceTo(at) < 60)} cars near by"); float bump = 99; int through = 0; for (int i = 0; i < 300; i++) { await Frame(); foreach (var v in _g.Life.Cars) { float d = new Vector2(v.Pos.X, v.Pos.Z).DistanceTo(at); if (v.Edge == e.Id && !v.Crossing && v.Parking == 0 && v.V > 1 && v.Way == (e.Id % 2 == 0 ? 0 : 1)) { float lat = MathF.Abs(e.C.Lateral(new Vector2(v.Pos.X, v.Pos.Z), out float along)); if (MathF.Abs(along - e.Length / 2) < 5) { through++; bump = Math.Min(bump, e.T.Asphalt - 1.2f - lat); } } } } GD.Print($"     cars that passed the crash kept {(through > 0 ? $"{bump:0.0} m between middle and middle" : "away: none passed")}"); await Shot(name); }
    }
    async Task Stops()
    {
        await Open(() => { var c = LineTest.Make(1, 14000); SimTest.Civic(c, CityGame.Look.BusDepot, P(-1260, 330)); c.FinishAll(); var line = c.NewLine(TransitKind.Bus); foreach (float x in new[] { -1440f, -1260, -1080, 1060, 1300 }) line.Stops.Add(c.StopAt(TransitKind.Bus, P(x, 0), out _)); line.Vehicles = 1; c.LineChanged(); for (int i = 0; i < 14; i++) { c.StepDay(); c.TrafficNow(); } while (c.Hour is < 7.6f or > 8.8f) { c.StepDay(); c.TrafficDone(); } return c; }, 8.3f); _c.Paused = true; var (best, bw, _) = _c.KerbStops.Values.SelectMany(k => k).OrderByDescending(k => k.Item1.On).First(); var be = best.Track; void See(int from) => Down(be, best.S, bw == 0 ? 1 : -1, be.T.Asphalt, 15, 0.24f, from, 0.6f); Fell(best.P); See(1); await Built(); await Wait(60); int n = _g.Life.Waiting(_g.Rig.Cam.GlobalPosition).Count(p => new Vector2(p.X, p.Z).DistanceTo(best.P) < 20); Check("people wait here", n > 2, $"{n} at a stop with {best.On:0} riders a day"); await Shot("waiting for the bus"); See(-1); await Wait(40); await Shot("waiting for the bus, other side"); _c.Paused = false;
    }
    async Task Walk()
    {
        await Open(() => { var c = Checks.Flat(); SimTest.Road(c, RoadKind.Street, P(-300, 0), P(300, 0)); var e = c.Net.Edges.Values.First(); foreach (int s in new[] { -1, 1 }) for (int i = 0; i < 9; i++) { float at = 140 + i * 40; var o = e.C.Right(at) * s; var b = c.PlaceFree(CityGame.Look.WalkUp, 3, 2, i * 7 + s, e.C.At(at) + o * (e.T.Half + 16.05f), MathF.Atan2(-o.Y, -o.X), 4, 4, false); b.Zone = Zone.ResHigh; b.Homes = 20; b.Capacity = 40; b.Occupancy = 1; } c.FinishAll(); c.StepDay(); return c; }); var l = _g.Life; l.Clear(); l.Empty = true; var road = _c.Net.Edges.Values.First(); var homes = _c.Buildings.Values.Where(b => b.IsHome).OrderBy(b => b.Center.X).ToList(); Look(P(0, 0), 60, 0.5f, 0.5f); await Built(); var r = new Random(5); double t = 0, c0 = 0, c1 = 1, w0 = 0; int shots = 0;
        while (t < 60 && shots < 2)
        {
            await Frame(); t += GetProcessDeltaTime(); for (int w = 0; w < 2; w++) if (t > (w == 0 ? c0 : c1)) { var h = homes[r.Next(homes.Count)]; var p = People.Of(_c, h, r.Next(h.Count)); var v = l.Put(p, new Trip { From = 0, To = 0, Edges = new[] { road.Id }, Dirs = new[] { (byte)w }, Mode = Mode.Car, Purpose = Purpose.Work, Weight = 1 }, p.Car, 0, 6); if (v != null) v.V = 9; if (w == 0) c0 = t + 4; else c1 = t + 4.7; }
            if (t > w0) { w0 = t + 2; var a = homes[r.Next(homes.Count)]; var b = homes.Where(q => q.EdgeSide != a.EdgeSide).OrderBy(q => q.Center.DistanceTo(P(0, 0)) + r.Next(80)).First(); l.PutWalker(People.Of(_c, a, r.Next(a.Count)), new Trip { From = a.Id, To = b.Id, Edges = new[] { road.Id }, Dirs = new[] { (byte)(b.EdgeS > a.EdgeS ? 0 : 1) }, Mode = Mode.Walk, Purpose = Purpose.Shop, Weight = 1 }); }
            var over = l.Walkers.FirstOrDefault(w => Life.Over(w) is { node: < 0 } && MathF.Abs(w.Pos.X - X) < 120 && l.Cars.Any(v => v.V < 0.3f && v.Pos.DistanceTo(w.Pos) < 8.5f)); if (over == null) continue; _c.Paused = true; Down(road, over.Pos.X - (X - 300), 1, 0, 17, 0.3f, shots == 0 ? 1 : -1, 0.15f); await Wait(12); await Shot($"crossing {++shots}"); GD.Print($"   {over.P.Name} on the street, cars at {string.Join(", ", l.Cars.Where(v => v.Pos.DistanceTo(over.Pos) < 25).Select(v => $"{v.Pos.DistanceTo(over.Pos) - v.Len / 2:0.0} m going {v.V:0.0}"))}"); _c.Paused = false; for (int i = 0; i < 200; i++) await Frame();
        }
        Check("a car stands and somebody crosses in front of it", shots > 0, $"{shots} times in {t:0} s");
    }
    async Task Parking()
    {
        Building lot = null, garage = null; await Open(() => { var c = Street.Make(); lot = c.PlaceCivic(c.PlanCivic(CivicDef.Of(CityGame.Look.ParkingLot), P(-160, 210))); garage = c.PlaceCivic(c.PlanCivic(CivicDef.Of(CityGame.Look.ParkingGarage), P(60, 200))); c.FinishAll(); for (int i = 0; i < 8; i++) { c.StepDay(); c.TrafficNow(); } while (c.Hour is < 10f or > 12f) { c.StepDay(); c.TrafficDone(); } return c; }, 11); foreach (var (b, name) in new[] { (lot, "parking lot"), (garage, "parking garage") }) { if (b == null) { Check(name, false, "no place"); continue; } var f = b.Front - b.Center; Look(b.Center, 90, 0.6f, MathF.Atan2(f.X, f.Y) + 0.5f); await Built(); await Wait(200); var u = _c.LotUse.GetValueOrDefault(b.Id); Check($"{name} is used", u.day > 0, $"{u.day * 100:0}% full by day, {u.night * 100:0}% at night"); await Shot(name); }
    }
    async Task Tools()
    {
        await Open(() => { var c = Checks.Flat(); return c; }); _c.Money = 9e8; Overlay.MetresPerPixel = 0.3f; Game.TestMouse = null; var t = _g.RoadT; _g.SetTool(t); void Press(Vector2 p) { t.Hover(p, false); t.Click(p, true); t.Click(p, false); } void Way(RoadKind k, params Vector2[] p) { t.Kind = k; t.Mode = RoadMode.Straight; t.Exit(); foreach (var q in p) Press(q); t.Exit(); }
        Way(RoadKind.Highway, P(-700, 0), P(700, 0)); Way(RoadKind.Highway, P(700, -40), P(-700, -40)); Way(RoadKind.Road, P(-600, 220), P(600, 220)); Way(RoadKind.Road, P(-600, -260), P(600, -260)); Way(RoadKind.Ramp, P(-420, 3), P(-180, 218)); Way(RoadKind.Ramp, P(140, 218), P(420, 3)); Way(RoadKind.Ramp, P(420, -43), P(180, -258)); Way(RoadKind.Ramp, P(-140, -258), P(-420, -43)); _g.SetTool(null); Look(P(0, -10), 620, 0.95f, 0.15f); await Built(); await Shot("ramps"); Look(P(-300, 90), 190, 0.55f, 2.4f); await Built(60); await Shot("ramp close");
        // Drawn with the button held: the line in hand, then what was built.
        _g.SetTool(t); t.Kind = RoadKind.Street; t.Mode = RoadMode.Free; t.Exit(); var rnd = new Random(2); Vector2 F(float u) => P(-450 + 900 * u, 220 + 330 * MathF.Sin(u * MathF.PI) + 45 * MathF.Sin(u * 12) * MathF.Sin(u * MathF.PI)) + new Vector2((float)rnd.NextDouble() - 0.5f, (float)rnd.NextDouble() - 0.5f) * 3; Look(P(0, 380), 620, 0.95f, 0.1f); t.Hover(F(0), false); t.Click(F(0), true); for (int i = 1; i <= 300; i++) t.Hover(F(i / 300f), false); t.Click(F(1), false); t.Exit(); _g.SetTool(null); await Built(); await Shot("drawn by hand");
        // A tilted grid and the zone box over it.
        var g = Curve2.Unit(0.47f); var w = Curve2.RightOf(g); var o = P(-300, 900); for (int i = 0; i <= 3; i++) { SimTest.Road(_c, RoadKind.Street, o + g * (i * 120), o + g * (i * 120) + w * 240); if (i < 3) SimTest.Road(_c, RoadKind.Street, o + w * (i * 120), o + w * (i * 120) + g * 360); }
        Look(o + g * 180 + w * 120, 420, 1.2f, 0); var z = _g.ZoneT; z.Zone = Zone.ResMed; z.Brush = ZoneBrush.Box; _g.SetTool(z); await Wait(20); var a = o + g * 20 + w * 14; var b2 = o + g * 300 + w * 200; Game.TestMouse = _g.Rig.Cam.UnprojectPosition(new Vector3(b2.X, _c.Hf.Sample(b2.X, b2.Y), b2.Y)); z.Hover(a, false); z.Click(a, true); z.Hover(b2, false); await Wait(8); await Shot("zone box on a tilted grid"); z.Click(b2, false); await Wait(10); Game.TestMouse = new Vector2(800, 60); z.Brush = ZoneBrush.Fill; z.Zone = Zone.ComLow; var side = o + g * 60 + w * -12; z.Hover(side, false); z.Click(side, true); z.Click(side, false); await Wait(20); z.Hover(side, false); await Shot("one side filled"); _g.SetTool(null);
    }
}
