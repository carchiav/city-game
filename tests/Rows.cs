using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>Lets a row of cars drive through a roundabout, past a stop sign and over a crossing with lights, all taking the same way out, and times how closely they follow each other.</summary>
public partial class Rows : Node3D
{
    int _bad; SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); void Check(string n, bool ok, string more) { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    public override async void _Ready() { try { await All(); } catch (Exception e) { GD.Print("BAD  stopped: " + e); } GetTree().Quit(); }
    async Task All()
    {
        var P = new Vector2(4096, 4096); string dir = ShotRig.Arg("out"); if (dir != "") System.IO.Directory.CreateDirectory(dir); DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1280, 720)); Building house = null;
        Game.TestCity = () =>
        {
            var c = City.Founded(Difficulty.Relaxed, 4); c.Name = "Rows"; c.CivicSize = BuildingFactory.CivicSize; c.NameMaker = Names.Make; c.Free = true; c.ChapterDay = 1; for (int i = 0; i < c.Hf.H.Length; i++) c.Hf.H[i] = 14; c.Prepare(); void R(RoadKind k, Vector2 a, Vector2 b) => SimTest.Road(c, k, a, b);
            R(RoadKind.Road, P - new Vector2(260, 0), P + new Vector2(260, 0)); R(RoadKind.Road, P - new Vector2(0, 260), P + new Vector2(0, 260)); c.BuildRoundabout(P, 24); var Q = P + new Vector2(900, 0); R(RoadKind.Avenue, Q - new Vector2(260, 0), Q + new Vector2(260, 0)); R(RoadKind.Avenue, Q - new Vector2(0, 260), Q + new Vector2(0, 260)); var S = P + new Vector2(0, 900); R(RoadKind.Road, S - new Vector2(260, 0), S + new Vector2(260, 0)); R(RoadKind.Street, S - new Vector2(0, 260), S + new Vector2(0, 260));
            var U = P + new Vector2(900, 900); R(RoadKind.Road, U - new Vector2(260, 0), U + new Vector2(260, 0)); R(RoadKind.Road, U - new Vector2(0, 260), U + new Vector2(0, 260)); c.BuildRoundabout(U, 40);
            house = c.PlaceFree(Look.ApartmentSlab, 5, 2, 7, P + new Vector2(-200, 40), -MathF.PI / 2, 4, 4, false); house.State = BuildState.Active; house.Occupancy = 1; return c;
        };
        var g = new Game(); AddChild(g); while (g.Life == null || g.Busy) await Frame(); var c = g.City; while (c.Current is { } m) c.Answer(m, 0); g.Hud.Visible = false; g.HoldHour = 10; g.Life.Empty = true; c.Speed = 2;
        Building At(Vector2 q) { var e = c.Net.Nearest(q, 30, out float s, x => !x.T.IsPath); return new Building { Id = -7, Spec = new BuildingSpec(Look.House, 2, 3, 1, 1, 1), Edge = e, EdgeS = s }; }
        async Task Run(string name, Vector2 centre, Vector2 from, Vector2 to, int n, double most, bool onRing = false)
        {
            if (ShotRig.Arg("only") != "" && !name.Contains(ShotRig.Arg("only"))) return;
            g.Life.Clear(); g.Rig.Focus = new Vector3(centre.X, 14, centre.Y); g.Rig.Dist = 90; g.Rig.Pitch = 0.95f; g.Rig.Yaw = 0; g.Rig.Jump(); c.Paused = true; for (int i = 0; i < 6; i++) await Frame(); g.Life.Clear(); var t = c.Route(At(centre + from), At(centre + to), Mode.Car, Purpose.Work, false); if (t == null) { Check(name, false, "no way"); return; }
            // Standing in line in front of the junction, bumper to bumper.
            var e = c.Net.Edges[t.Edges[0]]; int way = t.Dirs[0], leg = 0; if (onRing) { leg = Array.FindLastIndex(t.Edges, q => Junctions.Ring(c.Net.Edges[q])); e = c.Net.Edges[t.Edges[leg]]; way = t.Dirs[leg]; } float line = e.Length - (way == 0 ? e.CutB : e.CutA); var cars = new List<Car>(); float at = line - 1; for (int i = 0; i < n; i++) { var p = People.Of(c, house, i); float len = VehicleRenderer.Info(VehicleKind.Sedan).Length; if (onRing && at - len < (way == 0 ? e.CutA : e.CutB)) { if (--leg < 0 || !Junctions.Ring(c.Net.Edges[t.Edges[leg]])) break; e = c.Net.Edges[t.Edges[leg]]; way = t.Dirs[leg]; at = e.Length - (way == 0 ? e.CutB : e.CutA) - 0.5f; } var trip = new Trip { From = 0, To = 0, Wealth = 2, Mode = Mode.Car, Purpose = Purpose.Work, Weight = 1, Edges = t.Edges, Dirs = t.Dirs, Meters = t.Meters, Seconds = t.Seconds }; var v = g.Life.Put(p, trip, VehicleKind.Sedan, leg, at - len / 2); if (v != null) cars.Add(v); at -= len + 1.6f; }
            int lastEdge = t.Edges[^1]; var gone = new double[cars.Count]; var into = new double[cars.Count]; var stops = new int[cars.Count]; var was = new float[cars.Count]; if (onRing) for (int i = 0; i < cars.Count; i++) into[i] = 0.001; double now = 0, tight = 1e9, wide = 0; c.Paused = false; bool shot = false; float shotAt = cars.Count / 2;
            while (now < 60 && gone.Any(x => x == 0))
            {
                await Frame(); now += Math.Min(0.1, GetProcessDeltaTime()) * Life.Pace[1]; for (int i = 0; i < cars.Count; i++)
                {
                    var v = cars[i]; if (into[i] == 0 && (v.Crossing || v.Edge != t.Edges[0])) into[i] = now; if (into[i] > 0 && gone[i] == 0) { if (was[i] > 1.5f && v.V < 0.3f) { stops[i]++; was[i] = 0; } else was[i] = Math.Max(was[i], v.V); }
                    if (gone[i] == 0 && (v.Gone || !v.Crossing && v.Edge == lastEdge)) { gone[i] = now; if (i > 0 && !v.Gone && !cars[i - 1].Gone) { double gap = v.Pos.DistanceTo(cars[i - 1].Pos) - v.Len; tight = Math.Min(tight, gap); wide = Math.Max(wide, gap); } }
                }
                if (!shot && dir != "" && gone.Count(x => x > 0) >= shotAt) { shot = true; await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(dir, name + ".png")); }
            }
            var h = new List<double>(); for (int i = 1; i < cars.Count; i++) if (gone[i] > 0) h.Add(gone[i] - gone[i - 1]); h.Sort(); double mid = h.Count == 0 ? 99 : h[h.Count / 2]; Check(name, gone.All(x => x > 0) && mid <= most && stops.Sum() == 0, $"{cars.Count} cars, {mid:0.0} s apart on the way out (longest {(h.Count == 0 ? 0 : h[^1]):0.0}), {tight:0.0} to {wide:0.0} m between them, {stops.Sum()} stops inside, all through in {gone.Max():0.0} s");
        }
        await Run("leaving the circle in a row", P, new(-200, 0), new(-14, 200), 6, 2.6, true); await Run("leaving a wide circle in a row", P + new Vector2(900, 900), new(-200, 0), new(-14, 200), 6, 2.6, true); await Run("roundabout, straight on", P, new(-200, 0), new(200, 0), 7, 3.4); await Run("roundabout, third exit", P, new(-200, 0), new(0, -200), 7, 3.4); await Run("roundabout, first exit", P, new(-200, 0), new(0, 200), 7, 3.4);
        await Run("lights, straight on", P + new Vector2(900, 0), new(-200, 0), new(200, 0), 7, 2.9); await Run("priority road, right turn", P + new Vector2(0, 900), new(-200, 0), new(0, 200), 7, 3.2); await Run("stop sign, straight on", P + new Vector2(0, 900), new(0, 200), new(0, -200), 5, 5.8 /* people take a moment to start; the equations count 7 s */);
        GD.Print(_bad == 0 ? "ROWS GOOD" : $"{_bad} PROBLEMS");
    }
}
