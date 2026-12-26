using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>
/// What Middle density builds: mostly walk-ups on the sidewalk and cottage courts, few small houses, and nothing over three floors, also at level 5. A taller block that an older city has keeps its height.
/// Fills a flat test town. With a window and --out folder also a picture.
/// </summary>
public partial class MidDensity : Node3D
{
    int _bad; void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    public override async void _Ready() { try { await All(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "MIDDLE DENSITY GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }
    static int Tall(Building b) => b.Look switch { Look.WalkUp or Look.RowHouse or Look.ApartmentSlab => BuildingFactory.Floors(b.Look, b.Spec.Stage), Look.CourtyardApartment => b.Spec.Stage <= 2 ? 3 : b.Spec.Stage <= 4 ? 4 : 5, Look.Triplex or Look.LiveWork => 3, _ => 2 };
    static City Town()
    {
        BuildingFactory.Init(); const float X = 4096, Z = 4096; var c = Checks.Flat(); c.NameMaker = Names.Make; for (int i = 0; i < 4; i++) SimTest.Road(c, RoadKind.Road, new Vector2(X - 260, Z + i * 104), new Vector2(X + 260, Z + i * 104)); foreach (float x in new[] { -260f, -87f, 87f, 260f }) for (int i = 0; i < 3; i++) SimTest.Road(c, RoadKind.Road, new Vector2(X + x, Z + i * 104), new Vector2(X + x, Z + i * 104 + 104));
        c.Free = true; var cells = c.Zones.CellsIn(new Rect2(X - 400, Z - 150, 800, 620)).ToList(); c.PaintZone(cells, Zone.ResMed); var rng = new Random(5); var front = cells.Where(q => q.St.At(q.Col, 0) == q).OrderBy(_ => rng.Next()).ToList();
        for (int round = 0; round < 3; round++) foreach (var q in front) if (q.B == null) c.QaGrow(q, rng.Next(3) switch { 0 => Dev.R1, 1 => Dev.R2, _ => Dev.R3 }, 2 + rng.Next(2)); foreach (var b in c.Buildings.Values) { b.State = BuildState.Active; b.Progress = 1; b.Occupancy = 0.95f; } return c;
    }
    async Task All()
    {
        var c = Town(); var all = c.Buildings.Values.Where(b => b.Zone == Zone.ResMed).ToList(); foreach (var g in all.GroupBy(b => b.Look).OrderByDescending(g => g.Count())) GD.Print($"   {g.Key,-20} {g.Count(),3}   {g.Sum(b => b.Homes),4} homes   {g.Max(Tall)} floors at most");
        int N(params Look[] l) => all.Count(b => l.Contains(b.Look)); int area(params Look[] l) => all.Where(b => l.Contains(b.Look)).Sum(b => b.Cells.Count); int ground = all.Sum(b => b.Cells.Count);
        Check("enough was built", all.Count > 40, $"{all.Count}"); Check("walk-ups and cottage courts fill most of the land", area(Look.WalkUp, Look.CottageCourt, Look.CourtyardApartment) > ground * 0.7f, $"walk-ups {100 * area(Look.WalkUp) / ground}%, cottage courts {100 * area(Look.CottageCourt) / ground}%, courtyards {100 * area(Look.CourtyardApartment) / ground}%");
        Check("no family houses and few that look like one", N(Look.House, Look.CottageLow, Look.Mansion, Look.SmallHouse, Look.Duplex) == 0 && area(Look.RowHouse, Look.LiveWork) < ground * 0.12f, $"{N(Look.RowHouse, Look.LiveWork)} row houses and shop-houses"); Check("nothing over three floors", all.All(b => Tall(b) <= 3));
        foreach (var b in all) c.QaLevel(b, 5); Check("nor at the highest level", all.All(b => Tall(b) <= 3), string.Join(", ", all.Where(b => Tall(b) > 3).Take(4).Select(b => $"{b.Look} {b.Spec.Stage}")));
        // An older city: a block of five floors goes on as it was.
        var old = all.First(b => b.Look == Look.WalkUp); c.QaOld(old, 5); int homes = old.Homes; c.QaLevel(old, 3); Check("a taller one from an older city stays as tall", old.Spec.Stage == 5 && old.Homes >= homes, $"stage {old.Spec.Stage}, {homes} homes, now {old.Homes}");
        string dir = ShotRig.Arg("out"); if (string.IsNullOrEmpty(dir) || DisplayServer.GetName() == "headless") return; var g2 = new Game(); Game.TestCity = Town; AddChild(g2); while (g2.Life == null || g2.Busy) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        g2.City.Paused = true; g2.City.SetHour(10); g2.Hud.Visible = false; foreach (var (name, x, z, dist, pitch, yaw) in new[] { ("mid_far", 4096f, 4250f, 330f, 0.75f, 0.5f), ("mid_street", 4060f, 4200f, 95f, 0.32f, 0.35f) }) { g2.Rig.Focus = new Vector3(x, g2.City.Hf.Sample(x, z), z); g2.Rig.Dist = dist; g2.Rig.Pitch = pitch; g2.Rig.Yaw = yaw; g2.Rig.Jump(); for (double t = 0; t < 5; t += GetProcessDeltaTime()) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng($"{dir}/{name}.png"); }
    }
}

/// <summary>Test helpers: builds on one plot, sets a level, and makes a lot what an older version had built there.</summary>
public sealed partial class City
{
    internal bool QaGrow(ZoneCell at, Dev d, int stage) => GrowAt(at, d, at.Zone, stage, 0.7f);
    internal void QaLevel(Building b, int level) => SetLevel(b, level);
    internal void QaOld(Building b, int stage) { b.Stage0 = (byte)stage; float area = Poly.Area(b.Ground); b.Homes = Lots.HomesOf(b.Look, stage, area, b.Wealth); Rebuild(b, b.Spec with { Stage = (byte)stage }); }
}