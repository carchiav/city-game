using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>
/// Cars that turn around at a light: each waits inside its own lane, those beside it get past, and on the way around nobody leaves the asphalt or drives into anybody. --road Road4,RoadWide,...: which streets (all that have lights),
/// --secs 16 for each, --turnlane 1: with lanes for turning left, --old 1: as up to 7.1, --why 1. With a window and --out folder a picture of each.
/// </summary>
public partial class TurnAround : Node3D
{
    int _bad; SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    static Vector2 Flat(Vector3 p) => new(p.X, p.Z);
    public override async void _Ready() { try { await All(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "TURNING AROUND GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }
    async Task All()
    {
        string dir = ShotRig.Arg("out", ""); bool pocket = ShotRig.Arg("turnlane") == "1", why = ShotRig.Arg("why") == "1"; Life.OldSwing = ShotRig.Arg("old") == "1"; if (dir != "") { System.IO.Directory.CreateDirectory(dir); DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1600, 900)); }
        var kinds = ShotRig.Arg("road", "Street,Road,Road4,RoadWide,Road4Wide,Avenue,Boulevard").Split(',').Select(Enum.Parse<RoadKind>).ToArray(); var at = kinds.Select((_, i) => new Vector2(3000 + i % 3 * 700, 3200 + i / 3 * 700)).ToArray();
        Game.TestCity = () =>
        {
            var c = City.Founded(Difficulty.Relaxed, 4); c.Name = "Around"; c.CivicSize = BuildingFactory.CivicSize; c.NameMaker = Names.Make; c.Free = true; c.ChapterDay = 1; for (int i = 0; i < c.Hf.H.Length; i++) c.Hf.H[i] = 14; c.Prepare();
            for (int i = 0; i < kinds.Length; i++) { var p = at[i]; SimTest.Road(c, kinds[i], p - new Vector2(220, 0), p); SimTest.Road(c, kinds[i], p, p + new Vector2(220, 0)); SimTest.Road(c, RoadKind.Road, p - new Vector2(0, 160), p); SimTest.Road(c, RoadKind.Road, p, p + new Vector2(0, 160)); if (c.Net.NearestNode(p, 6, x => x.Legs.Length == 4) is { } n) { c.Net.SetControl(n, RoadNetwork.AutoLights); c.Net.Commit(); if (pocket && c.SetPockets(n, true) is { } no) GD.Print($"   no turn lane at {kinds[i]}: {no}"); } }
            var o = SimTest.Civic(c, Look.GasPlant, at[0] + new Vector2(0, 260)); c.FinishAll(); c.StepDay(); return c;
        };
        var g = new Game(); AddChild(g); while (g.Life == null || g.Busy) await Frame(); var c = g.City; while (c.Current is { } m0) c.Answer(m0, 0); g.Hud.Visible = false; g.HoldHour = 13; g.Life.Empty = true; c.Speed = 3; float secs = float.Parse(ShotRig.Arg("secs", "16"), System.Globalization.CultureInfo.InvariantCulture); int seed = 5; var home = c.Buildings.Values.First();
        for (int k = 0; k < kinds.Length; k++)
        {
            var p = at[k]; var n = c.Net.NearestNode(p, 6, x => x.Legs.Length == 4); if (n == null || n.Control != NodeControl.Signals) { Check($"{kinds[k]}: a light", false); continue; } g.Rig.Focus = new Vector3(p.X - 12, 14, p.Y); g.Rig.Dist = 62; g.Rig.Pitch = 1.25f; g.Rig.Yaw = 0; g.Rig.Jump(); g.Life.Clear(); for (int i = 0; i < 20; i++) await Frame();
            var west = n.Legs.First(l => l.Dir(0).X < -0.8f).E; var east = n.Legs.First(l => l.Dir(0).X > 0.8f).E; int a = west.B == n ? 0 : 1, b = east.A == n ? 0 : 1, lanes = west.T.Lanes(a), leg = Array.FindIndex(n.Legs, l => l.E == west); bool may = !float.IsInfinity(City.TurnBack(n, leg)), turnlane = Lanes.Pocket(west, a); if (!may) { GD.Print($"     {kinds[k]}: nobody may turn around here"); continue; }
            var turners = new HashSet<Car>(); var waited = new HashSet<Car>(); var over = new Dictionary<Car, float>(); var round = new HashSet<Car>(); var off = new HashSet<Car>(); var hits = new HashSet<(Car, Car)>(); var past = new HashSet<Car>(); var through = new HashSet<Car>(); double time = 0, next = 0, more = 0; bool shot = false; float worst = 0; int gone = 0;
            Trip Go(RoadEdge to, int way) => new() { From = 0, To = 0, Wealth = 2, Mode = Mode.Car, Purpose = Purpose.Work, Weight = 1, Edges = new[] { west.Id, to.Id }, Dirs = new[] { (byte)a, (byte)way }, Sided = true };
            double wall = 0; while (wall < secs)
            {
                await Frame(); while (c.Current is { } m) c.Answer(m, 0); c.Paused = false; float dt = (float)Math.Min(0.1, GetProcessDeltaTime()); wall += dt; time += Life.StepOf(c, dt);
                if (time > next) { next = time + 7; if (g.Life.Put(People.Of(c, home, seed), Go(west, 1 - a), seed % 4 == 0 ? VehicleKind.Pickup : VehicleKind.Sedan, 0, 90, 0) is { } v) { v.V = 8; if (turnlane) v.Want = -1; turners.Add(v); } seed++; }
                if (time > more) { more = time + 2.6; for (int ln = Math.Min(1, lanes - 1); ln < lanes; ln++) if (g.Life.Put(People.Of(c, home, seed), Go(east, b), VehicleKind.Sedan, 0, 60, ln) is { } v) { v.V = 8; through.Add(v); } for (int ln = 0; ln < lanes; ln++) if (g.Life.Put(People.Of(c, home, seed + 900), new Trip { From = 0, To = 0, Wealth = 2, Mode = Mode.Car, Purpose = Purpose.Work, Weight = 1, Edges = new[] { east.Id, west.Id }, Dirs = new[] { (byte)(1 - b), (byte)(1 - a) }, Sided = true }, VehicleKind.Sedan, 0, 60, ln) is { } o) o.V = 8; /* and those who come towards them */ seed++; }
                float line = west.Length - (a == 0 ? west.CutB : west.CutA); foreach (var v in g.Life.Cars)
                {
                    float half = VehicleRenderer.Info(v.Kind).Width * 0.5f; if (turners.Contains(v))
                    {
                        if (v.Fade > 0 && v.I == 0 && !v.Gone) gone++; if (v.I == 1) round.Add(v); if (!v.Crossing && v.I == 0 && !v.Gone && v.Lane == (turnlane ? -1 : 0) && v.S > line - 14)
                        {
                            // How far its side is over the line to the lane beside it, where there is one.
                            float d = Math.Max(0, line - v.S), mid = Lanes.Offset(west, a, v.Lane, d), wide = lanes - 1 > v.Lane ? Lanes.Offset(west, a, v.Lane + 1, d) - mid : 99, x = v.Lat + half - (mid + wide * 0.5f); over[v] = Math.Max(over.GetValueOrDefault(v, -9), x); if (v.V < 0.3f) waited.Add(v);
                            if (dir != "" && !shot && v.V < 0.1f && v.S > line - 5 && wall > 4) { shot = true; await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(dir, $"{kinds[k]}{(Life.OldSwing ? " before" : "")}.png")); }
                        }
                        // On the way around: every corner of the car over some asphalt of this junction.
                        if (v.Crossing) { var f = Flat(v.Dir).Normalized(); var r = new Vector2(-f.Y, f.X); foreach (var (l, s) in new[] { (1, 1), (1, -1), (-1, 1), (-1, -1) }) { var q = Flat(v.Pos) + f * l * (v.Len * 0.5f - 0.25f) + r * s * (half - 0.05f); float best = 99; foreach (var x in n.Legs) { float lat = MathF.Abs(x.E.C.Lateral(q, out _)); best = Math.Min(best, lat - x.E.T.Asphalt); } if (best > 0 && n.Legs.Any(x => x.WalkCorner.DistanceTo(p) > q.DistanceTo(p) + 0.6f && (x.WalkCorner - p).Normalized().Dot((q - p).Normalized()) > 0.8f)) best = 0; /* inside the round of the curb */ if (best > 0.05f) { worst = Math.Max(worst, best); off.Add(v); if (why) GD.Print($"      over by {best:0.00}: corner at {(q - p).X:0.0}, {(q - p).Y:0.0} ({l}, {s}), {v.U:0.0} of {v.L:0.0}; from {Flat(v.A) - p} to {Flat(v.D) - p}, curb corners {string.Join(" ", n.Legs.Select(x => (x.WalkCorner - p).Round()))}, cut {n.Legs[leg].Cut:0.0}"); } } }
                    }
                    else if (through.Contains(v) && v.V > 2) foreach (var u in turners) if (!u.Gone && u.I == 0 && u.V < 0.3f && MathF.Abs(u.Pos.X - v.Pos.X) < 1.5f && MathF.Abs(u.Pos.Z - v.Pos.Z) < 7) past.Add(v);
                    foreach (var o in g.Life.Cars) if (o != v && !v.Gone && !o.Gone && v.Fade <= 0 && o.Fade <= 0 && o.Pos.DistanceTo(v.Pos) < 6 && (turners.Contains(v) || turners.Contains(o)) && v.P.Seed < o.P.Seed && In(v, o)) hits.Add((v, o));
                }
            }
            string name = $"{kinds[k]}{(turnlane ? " with a turn lane" : "")}"; float most = over.Values.DefaultIfEmpty(-9).Max(); if (why) GD.Print($"   {name}: {turners.Count} sent to turn around, {waited.Count} waited, {round.Count} got around, {gone} faded; {through.Count} straight on");
            Check($"{name}: who waits to turn around stays in the lane", waited.Count > 0 && (lanes < 2 && !turnlane || most < 0.05f), lanes < 2 && !turnlane ? $"{waited.Count} waited, no lane beside" : $"{waited.Count} waited, {(most > 0 ? $"up to {most:0.00} m over the line" : $"{-most:0.00} m to spare")}"); if (lanes > 1) Check($"{name}: others get past beside them", past.Count > 0, $"{past.Count}"); Check($"{name}: they get around", round.Count >= Math.Min(3, turners.Count - 3) && round.Count > 0, $"{round.Count} of {turners.Count}"); Check($"{name}: nobody over the curb", worst < 0.3f, off.Count == 0 ? "" : $"{off.Count} with a corner over it, up to {worst:0.00} m"); Check($"{name}: nobody into anybody", hits.Count == 0, $"{hits.Count}");
        }
        static bool In(Car a, Car b) { var f = Flat(a.Dir).Normalized(); var h = Flat(b.Dir).Normalized(); float wa = VehicleRenderer.Info(a.Kind).Width * 0.5f - 0.1f, wb = VehicleRenderer.Info(b.Kind).Width * 0.5f - 0.1f, la = a.Len * 0.5f - 0.2f, lb = b.Len * 0.5f - 0.2f; var d = Flat(b.Pos) - Flat(a.Pos); float cc = MathF.Abs(f.Dot(h)), ss = MathF.Abs(f.X * h.Y - f.Y * h.X); return MathF.Abs(d.Dot(f)) < la + lb * cc + wb * ss && MathF.Abs(d.X * f.Y - d.Y * f.X) < wa + lb * ss + wb * cc && MathF.Abs(d.Dot(h)) < lb + la * cc + wa * ss && MathF.Abs(d.X * h.Y - d.Y * h.X) < wb + la * ss + wa * cc; }
    }
}
