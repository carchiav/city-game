using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>
/// A road with two lanes each way goes over a junction and on as one whose outer lane is for rush hour only. At night cars are parked in it: whoever comes over in the outer lane goes on in it for a few metres and gets into
/// the lane beside it behind the junction, not in the middle of it. --old 1: as up to 7.2. --hour 22, --secs 60, --every 2.4 seconds between cars, --out folder: pictures, with a window.
/// </summary>
public partial class OutLane : Node3D
{
    int _bad; SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    static float Num(string k, string d) => float.Parse(ShotRig.Arg(k, d), System.Globalization.CultureInfo.InvariantCulture);
    public override async void _Ready() { try { await All(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "LANE BEHIND THE JUNCTION GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }
    async Task All()
    {
        bool old = RushLane.OldOut = ShotRig.Arg("old") == "1"; var P = new Vector2(4096, 4096); float hour = Num("hour", "22"), secs = Num("secs", "60"), every = Num("every", "2.4"); string dir = ShotRig.Arg("out", "");
        Game.TestCity = () =>
        {
            var c = City.Founded(Difficulty.Relaxed, 4); c.Name = "Out"; c.CivicSize = BuildingFactory.CivicSize; c.NameMaker = Names.Make; c.Free = true; c.ChapterDay = 1; for (int i = 0; i < c.Hf.H.Length; i++) c.Hf.H[i] = 14; c.Prepare();
            SimTest.Road(c, RoadKind.RoadWide, P + new Vector2(-240, 0), P); SimTest.Road(c, RoadKind.RoadWide, P, P + new Vector2(260, 0)); foreach (float x in new[] { 0f, 260 }) { SimTest.Road(c, RoadKind.Road, P + new Vector2(x, -150), P + new Vector2(x, 0)); SimTest.Road(c, RoadKind.Road, P + new Vector2(x, 0), P + new Vector2(x, 150)); }
            var on = c.Net.Nearest(P + new Vector2(130, 0), 3, out _); if (!c.SetExtra(on, RoadOpt.RushLane, true, out var why)) GD.Print("no lane: " + why); c.SetHour(hour); if (ShotRig.Arg("lights") != "1") c.SetControl(c.Net.Nodes.Values.OrderBy(n => n.P.DistanceTo(P)).First(), 1 + (byte)NodeControl.Stop); c.StepDay(); foreach (var e in c.Net.Edges.Values) e.ParkNight = e.ParkDay = 1.2f; return c;
        };
        if (dir != "") { DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1400, 800)); System.IO.Directory.CreateDirectory(dir); }
        var g = new Game(); AddChild(g); while (g.Life == null || g.Busy) { if (g.City != null) foreach (var e in g.City.Net.Edges.Values) e.ParkNight = e.ParkDay = 1.2f; await Frame(); } var c = g.City; while (c.Current is { } m0) c.Answer(m0, 0); g.Hud.Visible = false; g.HoldHour = dir != "" ? 12.4f : hour; g.Life.Empty = true; c.Speed = 1;
        RoadEdge At(float x) => c.Net.Nearest(P + new Vector2(x, 0), 3, out _); var a = At(-120); var b = At(130); Check("the lane is there", b.Flex && !a.Flex, $"{a.T.Kind}, {b.T.Kind}"); if (!b.Flex) return; int wa = a.C.At(0).X < a.C.At(a.Length).X ? 0 : 1, wb = b.C.At(0).X < b.C.At(b.Length).X ? 0 : 1; float room = RushLane.OutRoom(b, wb);
        g.Rig.Focus = new Vector3(P.X + 25, 14, P.Y); g.Rig.Dist = dir != "" ? 85 : 130; g.Rig.Pitch = 1.2f; g.Rig.Jump(); int sent = 0, seed = 1, inMid = 0, behind = 0, hits = 0, near = 0, most = 0, stood = 0, through = 0, shots = 0; double time = 0, next = 0; float first = 999; var lane = new Dictionary<Car, int>(); var done = new HashSet<Car>(); var held = new HashSet<Car>(); var over = new HashSet<Car>(); var gone = new HashSet<Car>(); int faded = 0;
        Building Spot(RoadEdge x, float s) => new() { Id = -7, Spec = new BuildingSpec(Look.House, 2, 3, 1, 1, 1), Edge = x, EdgeS = s }; float S(RoadEdge x, int w, float s) => w == 0 ? s : x.Length - s;
        var home = Spot(a, 14); double warm = 8; while (time < secs + warm)
        {
            await Frame(); while (c.Current is { } m) c.Answer(m, 0); c.Paused = false; b.ParkNight = b.ParkDay = 1.2f; time += Life.StepOf(c, (float)Math.Min(0.1, GetProcessDeltaTime()));
            if (time > next && time > 4) { next = time + every; var r = c.Route(Spot(a, S(a, wa, 110)), Spot(b, S(b, wb, b.Length - 6)), Mode.Car, Purpose.Work, false); int ln = seed % 2; if (r != null && r.Dirs[0] == wa) { var v = g.Life.Put(People.Of(c, home, seed++), new Trip { From = 0, To = 0, Wealth = 2, Mode = Mode.Car, Purpose = Purpose.Work, Weight = 1, Through = true, Edges = r.Edges, Dirs = r.Dirs }, VehicleKind.Sedan, 0, 110, ln); if (v != null) { if (time < secs + warm - 25) sent++; v.V = 9; v.Want = ln; } } else seed++; }
            var parked = g.Life.Standing.Where(x => x.Taken && x.E == b && x.Way == wb && x.LotId == 0).ToList(); most = Math.Max(most, parked.Count); foreach (var x in parked) { float s = S(b, wb, x.S) - (wb == 0 ? b.CutA : b.CutB); first = Math.Min(first, s); if (s < room - 1) near++; }
            foreach (var v in g.Life.Cars)
            {
                if (v.Gone) continue; if (v.Fade > 0 && !v.Rolls && gone.Add(v)) faded++; if (v.Crossing) { if (v.I == 0 && !lane.ContainsKey(v)) { lane[v] = v.Lane; if (v.Lane == 1 && time > warm) { if (v.NextLane == 0) inMid++; else behind++; } } continue; }
                if (v.Edge != b.Id || v.Way != wb) continue; if (v.V < 0.3f && v.S < b.Length * 0.5f && v.Lane == 1 && held.Add(v)) stood++; if (v.S > b.Length * 0.4f && done.Add(v)) through++; foreach (var x in parked) if (v.Parking == 0 && v.Pos.DistanceTo(x.P) < v.Len * 0.5f + 2 && MathF.Abs((v.Pos - x.P).Dot(new Vector3(-x.D.Z, 0, x.D.X))) < 1.5f && over.Add(v)) hits++;
            }
            if (dir != "" && time > warm && g.Life.Cars.Any(v => old ? v.Crossing && v.Lane == 1 && v.NextLane == 0 && new Vector2(v.Pos.X, v.Pos.Z).DistanceTo(P) < 7 : !v.Crossing && v.Edge == b.Id && v.Way == wb && (v.Lane == 1 || v.Between) && v.S < 50) && shots++ % 12 == 0 && shots < 80) { await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(dir, $"behind the junction {(old ? "before" : "now")} {shots}.png")); }
        }
        GD.Print($"-- {(old ? "7.2" : "now")}: up to {most} parked, the first {first:0} m behind the junction (room {room:0}). From the outer lane {inMid} got over in the junction and {behind} behind it. {through} cars got through, {stood} had to stand in the lane that ends, {faded} vanished");
        Check("cars are parked in the lane", most > 3, $"{most}"); Check("nobody parks right behind the junction", near == 0 && first > 25, $"{first:0} m"); Check("nobody gets over in the middle of the junction", inMid == 0 && behind > 3, $"{inMid}, {behind} behind it"); Check("nobody drives over a parked car", hits == 0, $"{hits}"); bool full = every < 1.9f; /* more than one lane can take: then they stand in line in both, and take turns */ Check("they get through", sent > 6 && through > sent * (full ? 0.5f : 0.8f) && faded == 0, $"{through} of {sent}, {faded} vanished"); Check("few have to stand there", full || stood <= behind / 5, $"{stood}");
    }
}