using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>Streets of every kind with driveways on both sides. Is the kerb clear in front of each one, and do cars that park, leave or use a driveway touch the ones that stand there?</summary>
public partial class Kerb : Node3D
{
    Game _g; City _c; string _dir; int _bad; const float X = 4096, Z = 4096; SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    static readonly RoadKind[] Kinds = { RoadKind.Street, RoadKind.Road, RoadKind.Angled, RoadKind.Road4, RoadKind.OneWay, RoadKind.Avenue };
    static float At(int j) => j * 130 - 325;
    public static City Make()
    {
        var c = City.Founded(Difficulty.Relaxed, 4); c.Name = "Kerb test"; c.CivicSize = BuildingFactory.CivicSize; c.NameMaker = Names.Make; c.Free = true; c.ChapterDay = 1; for (int i = 0; i < c.Hf.H.Length; i++) c.Hf.H[i] = 14; c.Prepare(); void R(RoadKind k, float x0, float z0, float x1, float z1) => SimTest.Road(c, k, new Vector2(X + x0, Z + z0), new Vector2(X + x1, Z + z1));
        for (int j = 0; j < Kinds.Length; j++) R(Kinds[j], -330, At(j), 330, At(j)); foreach (float x in new[] { -330f, 0, 330 }) R(RoadKind.Road, x, At(0), x, At(Kinds.Length - 1)); R(RoadKind.Road, 330, At(1), X, At(1));
        Look[] homes = { Look.House, Look.Duplex, Look.CottageLow, Look.Fourplex, Look.House, Look.GardenApartment }, work = { Look.OfficeSmall, Look.FastFood, Look.ShopSmall, Look.Pharmacy, Look.Workshop, Look.Convenience, Look.BankBranch, Look.OfficeLow, Look.Motel };
        int n = 0; foreach (var e in c.Net.Edges.Values.ToArray()) foreach (float side in new[] { -1f, 1 })
        {
            if (!e.T.Zonable || MathF.Abs(e.C.At(0).X - e.C.At(e.Length).X) < 50 || e.C.At(e.Length / 2).X > X + 340) continue;
            for (float s = 26; ;)
            {
                var look = e.C.At(s).X < X ? homes[n % homes.Length] : work[n % work.Length]; var (w, _, d, _) = Lots.SizeWish(look, 2); d = Math.Clamp(d, 3, 6); if (s + w * 8 > e.Length - 24) break; float m = s + w * 4; var o = e.C.Right(m) * side; var b = c.PlaceFree(look, 2, 2, n++, e.C.At(m) + o * (e.T.Half + d * 4 + 0.05f), MathF.Atan2(-o.Y, -o.X), w, d, false); s += w * 8 + 0.5f; if (b == null) continue;
                b.State = BuildState.Active; b.Occupancy = 0.95f; bool houses = look != Look.GardenApartment; if (b.IsHome) { b.Zone = houses ? Zone.ResLow : Zone.ResMed; b.Homes = houses ? 4 : 16; b.Capacity = houses ? 60 : 90; } else { b.Zone = look is Look.OfficeSmall or Look.OfficeLow ? Zone.OffLow : Zone.ComLow; b.Capacity = 120; }
            }
        }
        SimTest.Civic(c, Look.GasPlant, new Vector2(X + 1000, Z + At(1) + 120)); c.FinishAll(); for (int k = 0; k < 6; k++) c.TrafficNow(); while (c.Hour is < 7.9f or > 8.7f) { c.StepDay(); c.TrafficDone(); } return c;
    }
    static Vector2 F(Vector3 v) => new(v.X, v.Z);
    static Vector2[] Box(Vector3 at, Vector3 dir, VehicleKind k, float slack) { var i = VehicleRenderer.Info(k); var f = F(dir).Normalized(); var r = new Vector2(-f.Y, f.X); float l = i.Length / 2 - slack, w = i.Width / 2 - slack; var p = F(at); return new[] { p + f * l + r * w, p + f * l - r * w, p - f * l - r * w, p - f * l + r * w }; }
    public override async void _Ready() { try { await All(); } catch (Exception e) { GD.Print("BAD  stopped: " + e); } GetTree().Quit(); }
    async Task All()
    {
        _dir = ProjectSettings.GlobalizePath(ShotRig.Arg("out", "user://kerb")); System.IO.Directory.CreateDirectory(_dir); DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1600, 900)); Game.TestCity = Make; Life.OldSides = Life.OldSwing = ShotRig.Arg("as") == "7.1"; Life.OldExit = ShotRig.Arg("as") != ""; _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); _c = _g.City; while (_c.Current is { } m) _c.Answer(m, 0); _g.Hud.Visible = false; _g.HoldHour = 10; _c.WarmUp();
        void Look_(Vector2 p, float dist, float yaw, float pitch) { _g.Rig.Focus = new Vector3(p.X, 14, p.Y); _g.Rig.Dist = dist; _g.Rig.Yaw = yaw; _g.Rig.Pitch = pitch; _g.Rig.Jump(); } async Task Shot(string n) { await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(_dir, n + ".png")); }
        // How many trips use a driveway or the kerb, and what they touch on the way.
        var used = new Dictionary<string, HashSet<Car>>(); var hits = new Dictionary<string, HashSet<Car>>(); var deep = new Dictionary<string, float>(); var pictures = new List<(Vector2, string)>(); int told = 0, most = int.Parse(ShotRig.Arg("pictures", "4")); double secs = double.Parse(ShotRig.Arg("secs", "25")); _c.Speed = int.Parse(ShotRig.Arg("speed", "3")); _c.Paused = false; Look_(new Vector2(X, Z), 420, 0, 1.2f); for (int i = 0; i < 240; i++) await Frame(); double t = 0; int frames = 0;
        while (t < secs)
        {
            await Frame(); t += GetProcessDeltaTime(); if (frames++ % 3 != 0) continue; var stand = _g.Life.Standing; var near = new Dictionary<(int, int), List<Bay>>(); (int, int) G(Vector3 p) => ((int)(p.X / 8), (int)(p.Z / 8)); foreach (var b in stand) if (b.Taken && b.Since < 1e8) { if (!near.TryGetValue(G(b.P), out var l)) near[G(b.P)] = l = new(); l.Add(b); }
            foreach (var v in _g.Life.Cars.ToArray())
            {
                if (v.Parking == 0 && !v.Off) { continue; } var spot = v.Spot; bool lane = v.Track != null; string what = v.Parking switch { 2 => lane ? "in by a driveway" : spot?.Id < 0 ? v.Len > 6.5f ? "truck into an alley" : "into an alley, no place free" : "in at the kerb", 4 => "backing out of a lot", 5 => "down a driveway", 1 => lane ? "from a driveway into the road" : "out from the kerb", _ => "backing out from the kerb" }; if (!used.TryGetValue(what, out var u)) { used[what] = u = new(); hits[what] = new(); } u.Add(v); var box = Box(v.Pos, v.Dir, v.Kind, 0.08f); var g = G(v.Pos);
                for (int x = -1; x <= 1; x++) for (int z = -1; z <= 1; z++) if (near.TryGetValue((g.Item1 + x, g.Item2 + z), out var l)) foreach (var b in l)
                {
                    if (b == spot || b.P.DistanceSquaredTo(v.Pos) > 60) continue; float pen = Poly.Penetration(box, Box(b.P, b.D, b.Kind, 0.08f)); if (pen <= 0) continue; deep[what] = Math.Max(deep.GetValueOrDefault(what), pen); if (!hits[what].Add(v)) continue; if (told++ < 14) GD.Print($"   {what}: {v.Kind} at {v.U:0.0}/{v.L:0.0} touches a {(b.LotId != 0 ? "car on a lot" : b.E != null ? $"car at the kerb of a {b.E.T.Kind}" : "car in a yard")} by {pen:0.00} m, {v.Pos.X - X:0.0},{v.Pos.Z - Z:0.0}{(b.LotId != 0 && _c.Buildings.TryGetValue(b.LotId, out var lb) ? $" {lb.Look} {lb.Shape.WidthCells}x{lb.Shape.DepthCells} seed {lb.Shape.Seed}" : "")}"); if (pictures.Count < most) pictures.Add((F(v.Pos), $"{what} {pictures.Count}"));
                    if (pictures.Count <= most && pictures.Count > 0 && pictures[^1].Item1 == F(v.Pos)) { _c.Paused = true; Look_(F(v.Pos), 26, 0, 1.45f); for (int i = 0; i < 6; i++) await Frame(); await Shot("touch " + pictures[^1].Item2); Look_(new Vector2(X, Z), 420, 0, 1.2f); _c.Paused = false; await Frame(); }
                }
            }
        }
        foreach (var (k, u) in used.OrderBy(q => q.Key)) Check($"{k}: nobody touches a parked car", hits[k].Count <= u.Count * 0.02f, $"{hits[k].Count} of {u.Count} cars, {deep.GetValueOrDefault(k):0.00} m at most");
        // The estimate of places lost, which the equations use, against the driveways that are really there.
        var bits = new byte[RoadView.KerbW * RoadView.KerbH]; _c.KerbMarks(bits); foreach (var kind in Kinds) { float est = 0, real = 0, all = 0; foreach (var e in _c.Net.Edges.Values) if (e.T.Kind == kind && e.C.At(e.Length / 2).X < X + 340) { est += e.Drives / e.T.Stall; all += City.KerbBays(e); for (int i = 0; i < 32; i++) real += System.Numerics.BitOperations.PopCount(bits[e.Slot * 32 + i]); } GD.Print($"  {kind}: driveways take {real:0} places, the equations say {est:0} and count {all:0} left"); }
        int front = 0, kerb = 0; foreach (var b in _g.Life.Standing) if (b.LotId == 0 && b.E != null) { kerb++; int side = (F(b.P) - b.E.C.At(b.S)).Dot(b.E.C.Right(b.S)) > 0 ? 1 : -1; if (_c.AtDriveway(b.E, b.S, side)) front++; } Check("no place in front of a driveway", front == 0, $"{front} of {kerb} places at the kerb");
        _c.Paused = true; for (int j = 0; j < Kinds.Length; j++) { Look_(new Vector2(X - 150, Z + At(j)), 75, 0, 1.1f); for (int i = 0; i < 50; i++) await Frame(); await Shot($"{Kinds[j]} homes"); Look_(new Vector2(X + 130, Z + At(j)), 75, 0, 1.1f); for (int i = 0; i < 50; i++) await Frame(); await Shot($"{Kinds[j]} shops"); }
        GD.Print(_bad == 0 ? "KERBS GOOD" : $"{_bad} PROBLEMS");
    }
}
