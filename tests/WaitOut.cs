using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>
/// Somebody waits at a driveway to get out. flow: traffic goes by without a gap, and nobody slows down for them. line: the lane stands, somebody leaves a gap and lets them out. turn: somebody wants to turn into the
/// same driveway, and they go first. --road Road|Road4, --part flow,line,turn, --old 1: as up to 7.2, --secs 40.
/// </summary>
public partial class WaitOut : Node3D
{
    int _bad; SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    static float Num(string k, string d) => float.Parse(ShotRig.Arg(k, d), System.Globalization.CultureInfo.InvariantCulture);
    public override async void _Ready() { try { await All(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "DRIVEWAYS GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }
    async Task All()
    {
        Life.OldYield = ShotRig.Arg("old") == "1"; var kind = Enum.Parse<RoadKind>(ShotRig.Arg("road", "Road")); string part = ShotRig.Arg("part", "flow"); float secs = Num("secs", part == "flow" ? "40" : "80"); var P = new Vector2(4096, 4096); Building lot = null, far = null;
        Game.TestCity = () =>
        {
            var c = City.Founded(Difficulty.Relaxed, 4); c.Name = "Wait"; c.CivicSize = BuildingFactory.CivicSize; c.NameMaker = Names.Make; c.Free = true; c.ChapterDay = 1; for (int i = 0; i < c.Hf.H.Length; i++) c.Hf.H[i] = 14; c.Prepare();
            SimTest.Road(c, kind, P + new Vector2(-300, 0), P + new Vector2(300, 0)); foreach (float x in new[] { -300f, 300f }) { SimTest.Road(c, RoadKind.Road, P + new Vector2(x, -170), P + new Vector2(x, 0)); SimTest.Road(c, RoadKind.Road, P + new Vector2(x, 0), P + new Vector2(x, 170)); }
            Building Put(float x) { var e = c.Net.Nearest(P + new Vector2(x, 0), 20, out _); var b = c.PlaceFree(Look.OfficePark, 3, 2, 5, P + new Vector2(x, e.T.Half + 24.05f), -MathF.PI / 2, 7, 6, false); if (b != null) { b.State = BuildState.Active; b.Occupancy = 0.5f; } return b; }
            lot = Put(0); far = Put(200); c.FinishAll(); c.StepDay(); return c;
        };
        var g = new Game(); AddChild(g); while (g.Life == null || g.Busy) await Frame(); var c = g.City; while (c.Current is { } m0) c.Answer(m0, 0); g.Hud.Visible = false; g.HoldHour = 13; g.Life.Empty = true; c.Speed = 2; if (lot?.Edge == null || far?.Edge == null) { Check("the lots stand", false); return; }
        g.Rig.Focus = new Vector3(P.X, 14, P.Y); g.Rig.Dist = 150; g.Rig.Pitch = 1.05f; g.Rig.Jump(); for (int i = 0; i < 60; i++) await Frame();
        var e = lot.Edge; float Along(float s, int way) => way == 0 ? s : e.Length - s; Building At(RoadEdge x, float s) => new() { Id = -7, Spec = new BuildingSpec(Look.House, 2, 3, 1, 1, 1), Edge = x, EdgeS = s };
        // the side of the street the lot is on: whoever turns right out of it drives this way
        float lat = e.C.Lateral(lot.Center, out float mouth0); int way = lat > 0 ? 0 : 1, outer = Math.Max(0, e.CarLanes(way) - 1); int seed = 1; double time = 0, next = 0, asked = -1, at = -1, left = -1, inAt = -1; Car wait = null, block = null, turn = null; float mouth = Along(mouth0, way);
        Car Go(float s, int lane, Building goal, float v0) { var t = c.Route(At(e, Along(s, way)), goal, Mode.Car, Purpose.Work, false); if (t == null || t.Dirs[0] != way) return null; var v = g.Life.Put(People.Of(c, far, seed++), new Trip { From = 0, To = goal.Id, Wealth = 2, Mode = Mode.Car, Purpose = Purpose.Work, Weight = 1, Edges = t.Edges, Dirs = t.Dirs }, VehicleKind.Sedan, 0, Along(s, way), lane); if (v != null) v.V = v0; return v; }
        var end = At(e, Along(e.Length - 8, way)); var low = new Dictionary<Car, float>(); var free = new Dictionary<Car, float>(); int stops = 0, passed = 0; double said = 0, all = Num("warm", "14") + secs; float headway = Num("every", "1.9");
        while (time < all && !(part != "flow" && left > 0 && time > left + (part == "turn" ? 14 : 5)))
        {
            await Frame(); while (c.Current is { } m) c.Answer(m, 0); c.Paused = false; float dt = Life.StepOf(c, (float)Math.Min(0.1, GetProcessDeltaTime())); time += dt; var cars = g.Life.Cars.Where(v => !v.Gone).ToList();
            if (time > next) { next = time + headway; if (!cars.Any(v => v.Edge == e.Id && v.Way == way && v.Parking == 0 && v.Lane == outer && v.S < 26)) { if (part == "turn" && turn == null && at > 0 && time > at + 3) turn = Go(14, outer, lot, 8); else Go(14, outer, end, 9); } }
            // like a light a little past the driveway: the line stands, goes and stands again
            if (part == "line") { bool red = time % 26 < 17; if (!red) block = null; else block ??= cars.Where(v => v.Edge == e.Id && v.Way == way && v.Parking == 0 && v.S < mouth + 34).OrderByDescending(v => v.S).FirstOrDefault(v => v.S > mouth + 20); if (block != null) block.V = 0; }
            if (asked < 0 && time > (8)) { var t = c.Route(lot, far, Mode.Car, Purpose.Work, true); if (t != null && t.Dirs[0] == way) { asked = time; g.Life.Leave(new Trip { From = lot.Id, To = far.Id, Wealth = 2, Mode = Mode.Car, Purpose = Purpose.Work, Weight = 1, Edges = t.Edges, Dirs = t.Dirs }, People.Of(c, far, 77)); } else { Check("a way out to the right", false, $"way {t?.Dirs[0]}, lane side {way}"); return; } }
            wait ??= cars.FirstOrDefault(v => v.Parking is 4 or 5); if (wait != null && at < 0 && wait.Parking == 5 && wait.Wait > 0) at = time; if (wait != null && at > 0 && left < 0 && wait.Parking != 5) left = time; if (turn != null && inAt < 0 && turn.Parking == 2) inAt = time;
            if (ShotRig.Arg("why") == "1" && at > 0 && left < 0 && time > said) { said = time + 1.5; GD.Print($"   {time:0.0}: waiter at {wait.U:0.0}/{wait.L:0.0}, waited {wait.Wait:0}, mouth {mouth:0}: " + string.Join("  ", cars.Where(v => v != wait && v.Edge == e.Id && v.Way == way && MathF.Abs(v.S - mouth) < 32).OrderByDescending(v => v.S).Select(v => $"[{v.Tail - mouth:0.0} to {v.Nose - mouth:0.0} lane {v.Lane} V{v.V:0.0} let {v.Let:0.0}]"))); } bool there = at > 0 && left < 0; if (part == "flow") foreach (var v in cars) if (v != wait && v.Edge == e.Id && v.Way == way && v.Parking == 0 && !v.Crossing) { float d = mouth - v.S; var to = there ? low : free; if (d is > -6 and < 45) to[v] = Math.Min(to.GetValueOrDefault(v, 99), v.V); }
        }
        string W(double t) => t < 0 ? "never" : $"{t:0.0} s";
        if (part == "flow")
        {
            var f = free.Where(q => !low.ContainsKey(q.Key)).Select(q => q.Value).ToList(); float plain = f.Count > 0 ? f.Average() : 0, now = low.Count > 0 ? low.Values.Average() : 0; stops = low.Values.Count(v => v < 2.5f);
            GD.Print($"-- {kind}, {(Life.OldYield ? "7.2" : "now")}: slowest beside the driveway with nobody there {plain:0.0} m/s ({f.Count} cars), with somebody waiting {now:0.0} m/s ({low.Count} cars, {stops} nearly stood, lowest {(low.Count > 0 ? low.Values.Min() : 0):0.0}); waited since {W(at)}, out at {W(left)}");
            Check("somebody waits there while others drive by", low.Count >= 3, $"{low.Count}"); Check("nobody stops or creeps for them", stops == 0 && now > plain * 0.8f, $"{stops}");
        }
        else if (part == "line") Check("the line leaves a gap and lets them out", at > 0 && left > 0 && left - at < 40, $"{kind}, {(Life.OldYield ? "7.2" : "now")}: waits from {W(at)}, out at {W(left)}, the first one stands {(block != null ? block.Tail - mouth : 0):0} m further on");
        else { Check("they get out before the one who turns in", at > 0 && left > 0 && turn != null && inAt > left - 0.1, $"{kind}, {(Life.OldYield ? "7.2" : "now")}: waits from {W(at)}, out at {W(left)}"); Check("and the other one gets in", inAt > 0 && inAt - left < 12, $"in at {W(inAt)}, {(turn == null ? "nobody came" : turn.FadeWhy ?? "")}"); }
    }
}