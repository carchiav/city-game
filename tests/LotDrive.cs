using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>Sends cars into and out of lots behind and beside buildings and checks that they keep to the driveway, never touch a building, and reach the street and their place.</summary>
public partial class LotDrive : Node3D
{
    int _bad; SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    public override async void _Ready() { try { await All(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "DRIVEWAYS GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }
    async Task All()
    {
        string dir = ProjectSettings.GlobalizePath(ShotRig.Arg("out", "user://lots")); System.IO.Directory.CreateDirectory(dir); DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1600, 900)); var P = new Vector2(4096, 4096); var looks = new (Look l, int w, int d, int st)[] { (Look.WalkUp, 4, 6, 3), (Look.StripMall, 7, 5, 3), (Look.OfficePark, 7, 6, 3), (Look.OfficeSmall, 3, 5, 2), (Look.GardenApartment, 5, 6, 2), (Look.OfficeWarehouse, 8, 6, 4), (Look.CourtyardApartment, 5, 6, 3), (Look.MedicalPlaza, 5, 6, 3), (Look.CottageCourt, 5, 6, 2), (Look.Fourplex, 3, 5, 3), (Look.Pharmacy, 5, 5, 3), (Look.LightFactory, 5, 6, 3) }; var put = new List<Building>(); Building work = null;
        Game.TestCity = () =>
        {
            var c = City.Founded(Difficulty.Relaxed, 4); c.Name = "Lots"; c.CivicSize = BuildingFactory.CivicSize; c.NameMaker = Names.Make; c.Free = true; c.ChapterDay = 1; for (int i = 0; i < c.Hf.H.Length; i++) c.Hf.H[i] = 14; c.Prepare(); SimTest.Road(c, RoadKind.Road, P - new Vector2(520, 0), P + new Vector2(520, 0)); SimTest.Road(c, RoadKind.Road, P + new Vector2(520, 0), P + new Vector2(520, 400)); var e = c.Net.Nearest(P, 20, out _); float[] at = { -460, -460 }; for (int i = 0; i < looks.Length; i++) { var (l, w, d, st) = looks[i]; int s = i % 2; float x = at[s] + w * 4; at[s] += w * 8 + 14; float z = (s == 0 ? 1 : -1) * (e.T.Half + d * 4 + 0.05f); var b = c.PlaceFree(l, st, 2, 5 + i, P + new Vector2(x, z), s == 0 ? -MathF.PI / 2 : MathF.PI / 2, w, d, false); if (b == null) continue; b.State = BuildState.Active; b.Occupancy = 0.45f; put.Add(b); } work = c.PlaceFree(Look.OfficeTower, 6, 2, 9, P + new Vector2(520 + e.T.Half + 20, 330), MathF.PI, 5, 5, false); work.State = BuildState.Active; work.Occupancy = 1; SimTest.Civic(c, Look.GasPlant, P + new Vector2(300, -160)); c.FinishAll(); c.StepDay(); return c;
        };
        var g = new Game(); AddChild(g); while (g.Life == null || g.Busy) await Frame(); var c = g.City; while (c.Current is { } m) c.Answer(m, 0); g.Hud.Visible = false; g.HoldHour = 13; g.Life.Empty = true; c.Speed = 2; for (int i = 0; i < 60; i++) await Frame(); int inOk = 0, outOk = 0, tried = 0; string look = ShotRig.Arg("look"); foreach (var b in put)
        {
            if (look != "" && !look.Split(",").Contains(b.Look.ToString())) continue;
            g.Rig.Focus = new Vector3(b.Center.X, 14, b.Center.Y); g.Rig.Dist = 85; g.Rig.Pitch = 1.05f; g.Rig.Yaw = b.Center.Y > P.Y ? 0 : MathF.PI; g.Rig.Jump(); g.Life.Clear(); for (int i = 0; i < 20; i++) await Frame(); var (wf, wb) = b.Warp(); var lot = BuildingFactory.Parking(b.Shape, wf, wb); if (lot.Spots.Length == 0) { GD.Print($"     {b.Look}: no places of its own"); continue; } tried++;
            // In: from the far end of the road to this door. Out: from here to the tower.
            var from = new Building { Id = -7, Spec = new BuildingSpec(Look.House, 2, 3, 1, 1, 1), Edge = b.Edge, EdgeS = 20 }; var t = c.Route(from, b, Mode.Car, Purpose.Work, false); if (t == null) { Check($"{b.Look}: a way there", false); continue; } t = new Trip { From = 0, To = b.Id, Wealth = 2, Mode = Mode.Car, Purpose = Purpose.Work, Weight = 1, Edges = t.Edges, Dirs = t.Dirs }; float along = t.Dirs[0] == 0 ? b.EdgeS : b.Edge.Length - b.EdgeS; var v = g.Life.Put(People.Of(c, work, 1), t, VehicleKind.Sedan, 0, Math.Max(30, along - 48)); if (v != null) v.End = along; int hit = 0, off = 0, n = 0; double time = 0; string first = null; bool shot = false; Vector3 last = v?.Pos ?? default;
            while (v != null && !v.Gone && time < 10) { await Frame(); time += GetProcessDeltaTime(); if (v.Gone) break; Watch(v); if (!shot && v.Off) { shot = true; await Shot($"in {b.Look}"); } } bool parked = v != null && v.Gone && v.Spot?.Lane != null; if (parked && hit == 0) inOk++; else GD.Print("     " + $"{b.Look} in: {(v == null ? "no car" : v.Gone ? "parked elsewhere" : $"still at {v.Parking}, {v.V:0.0} m/s, waits {v.Wait:0}")}{(hit > 0 ? $", touches the building {hit} times, first at {first}" : "")}");
            // And away again.
            hit = 0; first = null; time = 0; var back = c.Route(b, work, Mode.Car, Purpose.Work, true); Car w = null; if (back != null) { back = new Trip { From = b.Id, To = work.Id, Wealth = 2, Mode = Mode.Car, Purpose = Purpose.Work, Weight = 1, Edges = back.Edges, Dirs = back.Dirs }; for (int i = 0; i < 90 && w == null; i++) { await Frame(); if (g.Life.Leave(back, People.Of(c, work, 2))) w = g.Life.Cars[^1]; } } shot = false; while (w != null && (w.Parking != 0 || w.Off) && !w.Gone && time < 10) { await Frame(); time += GetProcessDeltaTime(); Watch(w); if (!shot && w.Parking == 5) { shot = true; await Shot($"out {b.Look}"); } } if (w != null && w.Parking == 0 && !w.Off && hit == 0) outOk++; else GD.Print("     " + $"{b.Look} out: {(w == null ? "never left" : $"at stage {w.Parking}, waits {w.Wait:0}")}{(hit > 0 ? $", touches the building {hit} times, first at {first}" : "")}");
            void Watch(Car q)
            {
                if (!q.Off) return; n++; var f = new Vector2(q.Dir.X, q.Dir.Z).Normalized(); var r = new Vector2(-f.Y, f.X); var o = new Vector2(q.Pos.X, q.Pos.Z); foreach (var (a, s) in new[] { (2.0f, 0.8f), (2.0f, -0.8f), (-2.0f, 0.8f), (-2.0f, -0.8f) }) { var at = o + f * a + r * s; if (g.Life.Solid(b, at)) { hit++; first ??= $"{(at - b.Center).Dot(new Vector2(b.Front.Y, -b.Front.X)):0.0}, {(at - b.Center).Dot(b.Front):0.0}"; break; } }
            }
        }
        async Task Shot(string n) { await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(dir, n + ".png")); }
        Check("cars drive in, along the driveway, to a place", inOk == tried, $"{inOk} of {tried}"); Check("cars back out and drive to the street", outOk == tried, $"{outOk} of {tried}");
    }
}
