using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>
/// Level crossings close to an intersection. --list 1: all of them in a city, the shortest way to the next intersection first. --at x,z --secs 70 --warm 30 --hour 17 --reach 130: does anybody stand on the tracks or in the
/// intersection, does a train drive through a car, how long are the gates down, how many cars get through. --near name: at the station of that name. --old 1: as up to 7.2, both: one after the other; several places: x,z+x,z. --out folder: pictures, with a window.
/// </summary>
public partial class TrackGap : Node3D
{
    int _bad; SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    static float Num(string k, string d) => float.Parse(ShotRig.Arg(k, d), System.Globalization.CultureInfo.InvariantCulture);
    public override async void _Ready() { try { if (ShotRig.Arg("list") == "1") List(SaveGame.Load(ShotRig.Arg("city"))); else await Go(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "TRACKS GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }
    static (float d, RoadNode n) Next(City.LevelCrossing x) { var e = x.Road; float a = x.S - e.CutA, b = e.Length - e.CutB - x.S; bool A = e.A.Legs.Length > 2, B = e.B.Legs.Length > 2; if (!A && !B) return (999, null); return A && (!B || a < b) ? (a, e.A) : (b, e.B); }
    static void List(City c)
    {
        var l = c.Crossings.Select(x => (x, n: Next(x))).OrderBy(q => q.n.d).ToList(); GD.Print($"{l.Count} level crossings, {l.Count(q => q.n.d < 15)} within 15 m of an intersection, {l.Count(q => q.n.d < 30)} within 30 m"); foreach (var (x, n) in l.Take((int)Num("show", "25"))) GD.Print($"   {x.Road.Name} ({x.Road.T.Kind}) at {x.P.X:0},{x.P.Y:0}: {n.d:0} m to {n.n?.Control}, angle half {x.Half:0.0}, {Junctions.Daily(x.Road.TotalCars):N0} vehicles a day");
        string near = ShotRig.Arg("near", ""); foreach (var b in c.Buildings.Values.Where(b => near != "" && (b.Name ?? "").Contains(near, StringComparison.OrdinalIgnoreCase))) { GD.Print($"-- {b.Name} at {b.Center.X:0},{b.Center.Y:0} ({b.Spec.Look})"); foreach (var x in l.Where(q => q.x.P.DistanceTo(b.Center) < 260)) GD.Print($"     {x.x.Road.Name} at {x.x.P.X:0},{x.x.P.Y:0}, {x.x.P.DistanceTo(b.Center):0} m away: {x.n.d:0} m to the intersection ({x.n.n?.Control})"); }
        foreach (var t in c.Lines.SelectMany(q => q.Stops).Distinct().Where(s => near != "" && (s.Name ?? "").Contains(near, StringComparison.OrdinalIgnoreCase))) GD.Print($"-- stop {t.Name} at {t.P.X:0},{t.P.Y:0}");
    }
    /// <summary>A street with two lanes each way over a railway, --gap metres before the lights of an intersection (--in 1: that far from its middle, right through it), with trains that stop just beside it (--stop metres from the street).</summary>
    static City Made()
    {
        var c = City.Founded(Difficulty.Relaxed, 4); c.Name = "Tracks"; c.CivicSize = BuildingFactory.CivicSize; c.NameMaker = Names.Make; c.Free = true; c.ChapterDay = 1; for (int i = 0; i < c.Hf.H.Length; i++) c.Hf.H[i] = 14; c.Prepare(); var P = new Vector2(4096, 4096);
        SimTest.Road(c, RoadKind.Road4, P + new Vector2(0, -260), P); SimTest.Road(c, RoadKind.Road4, P, P + new Vector2(0, 260)); SimTest.Road(c, RoadKind.Road4, P + new Vector2(-240, 0), P); SimTest.Road(c, RoadKind.Road4, P, P + new Vector2(240, 0));
        var n = c.Net.NearestNode(P, 3); float z = -(n.Legs.Max(l => l.Cut) + Num("gap", "7")); if (ShotRig.Arg("in") == "1") z = -Num("gap", "7"); var a = P + new Vector2(-900, z); var b = P + new Vector2(900, z); var pl = c.RailPlanner.Plan(new List<Curve2> { Curve2.Line(a, b) }, RoadType.Of(RoadKind.Rail), 0, 0); if (ShotRig.Arg("in") == "1") { int m = RoadNetwork.ProfileCount(pl.Length); var ys = new float[m]; Array.Fill(ys, 14.1f); c.Rail.AddEdge(c.Rail.AddNode(a, 14.1f), c.Rail.AddNode(b, 14.1f), RoadType.Of(RoadKind.Rail), Curve2.Line(a, b), ys, new bool[m], "Tracks"); c.Rail.Commit(); } else { GD.Print("rail: " + (pl.Error ?? "ok")); c.BuildTrack(pl); }
        var line = c.NewLine(TransitKind.Train); foreach (float x in new[] { -820f, -Num("stop", "60"), 820 }) { var q = P + new Vector2(x, z); if (c.Rail.Nearest(q, 6, out float s) is { } e) line.Stops.Add(new LineStop { P = e.C.At(s), Y = e.HeightAt(s), At = e.C.At(s), AtY = e.HeightAt(s) }); } c.LineChanged(); c.SetHour(17); c.StepDay(); GD.Print($"line: {line.Trouble ?? "ok"}; " + string.Join(", ", c.Lines.Select(l => $"{l.Vehicles} trains every {l.Headway:0} s, round {l.Trip:0} s"))); return c;
    }
    /// <summary>One more car: along the street both ways, now and then around the corner.</summary>
    static void Send(City c, Game g, int seed)
    {
        var P = new Vector2(4096, 4096); var ways = new[] { (0f, -230f), (0, 230), (0, -230), (0, 230), (-210, 0), (210, 0) }; var from = ways[seed % 6]; var to = (seed / 6 % 3) switch { 0 => (-from.Item1, -from.Item2), 1 => (from.Item2, from.Item1), _ => (-from.Item1, -from.Item2) }; RoadEdge At((float x, float z) q, out float s) => c.Net.Nearest(P + new Vector2(q.x, q.z), 6, out s);
        var a = At(from, out float sa); var b = At(to, out float sb); if (a == null || b == null) return; Building Spot(RoadEdge e, float s) => new() { Id = -7, Spec = new BuildingSpec(Look.House, 2, 3, 1, 1, 1), Edge = e, EdgeS = s }; var r = c.Route(Spot(a, sa), Spot(b, sb), Mode.Car, Purpose.Work, false); if (r == null) return; var v = g.Life.Put(People.Of(c, Spot(a, sa), seed), new Trip { From = 0, To = 0, Wealth = 2, Mode = Mode.Car, Purpose = Purpose.Work, Weight = 1, Through = true, Edges = r.Edges, Dirs = r.Dirs }, seed % 9 == 4 ? VehicleKind.BoxTruck : VehicleKind.Sedan, 0, r.Dirs[0] == 0 ? sa : a.Length - sa, seed % 2); if (v != null) v.V = 9;
    }
    async Task Go()
    {
        string file = ShotRig.Arg("city"), dir = ShotRig.Arg("out", ""); string mode = ShotRig.Arg("old", "0"); if (dir != "") { System.IO.Directory.CreateDirectory(dir); DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1600, 900)); }
        bool made = file == ""; Game.TestCity = () => made ? Made() : SaveGame.Load(file); var g = new Game(); AddChild(g); while (g.Life == null || g.Busy) await Frame(); var c = g.City; while (c.Current is { } m) c.Answer(m, 0); c.Free = true; g.Hud.Visible = false; float hour = Num("hour", "17"), reach = Num("reach", "130"); c.SetHour(hour); foreach (string place in ShotRig.Arg("at", "4096,4096").Split('+')) foreach (bool old in mode == "both" ? new[] { true, false } : new[] { mode == "1" }) await See(g, c, place, old, made, dir, hour, reach);
    }
    async Task See(Game g, City c, string place, bool old, bool made, string dir, float hour, float reach)
    {
        Life.OldTracks = old; var shutFor = new Dictionary<City.LevelCrossing, float>(); var at = place.Split(',').Select(q => float.Parse(q, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); var spot = new Vector2(at[0], at[1]);
        c.SetHour(hour); g.Rig.Focus = new Vector3(spot.X, c.Hf.Sample(spot.X, spot.Y), spot.Y); g.Rig.Dist = Num("dist", "190"); g.Rig.Pitch = Num("pitch", "1.1"); g.Rig.Yaw = Num("yaw", "0"); g.Rig.Jump(); c.Paused = false; c.Speed = 1; for (int i = 0; i < 4000 && !c.Counted; i++) await Frame(); c.WarmUp(); if (made) g.Life.Empty = true; double next = 0; int seed = 1;
        var all = c.Crossings.Where(x => x.P.DistanceTo(spot) < reach).ToList(); GD.Print($"-- {(old ? "7.2" : "now")}: {all.Count} crossings here: " + string.Join("; ", all.Select(x => $"{x.Road.Name} {x.P.X:0},{x.P.Y:0} {Next(x).d:0} m"))); var rails = c.Rail.Edges.Values.Where(k => k.T.Kind == RoadKind.Rail && !k.AnyBridge && new[] { 0f, k.Length / 2, k.Length }.Any(s => k.C.At(s).DistanceTo(spot) < reach + 60)).ToList(); double t = 0, warm = Num("warm", "30"), secs = Num("secs", "70"); float on = 0, box = 0, stand = 0, time = 0, shut = 0; int through = 0, shots = 0; var trapped = new HashSet<Car>(); var hit = new HashSet<Car>(); var who = new HashSet<Car>(); var still = new Dictionary<Car, float>(); var inside = new HashSet<Car>(); var seen = new HashSet<Car>(); int most = 0;
        while (t < warm + secs)
        {
            await Frame(); while (c.Current is { } m) c.Answer(m, 0); c.Paused = false; if (MathF.Abs(c.Hour - hour) > 0.6f) c.SetHour(hour); float d = (float)Math.Min(0.1, GetProcessDeltaTime()); t += d; if (made && t > next) { next = t + Num("every", "1.4"); Send(c, g, seed++); } if (t < warm) continue; bool pic = false; foreach (var x in all) { if (x.Gate > 0.05f) { shut += d / all.Count; shutFor[x] = shutFor.GetValueOrDefault(x) + d; } else shutFor[x] = 0; } var here = new HashSet<Car>();
            foreach (var v in g.Life.Cars)
            {
                if (v.Off || v.Gone || v.Line != null || new Vector2(v.Pos.X, v.Pos.Z).DistanceTo(spot) > reach) continue; here.Add(v); seen.Add(v); time += d; var vp = new Vector2(v.Pos.X, v.Pos.Z); foreach (var k in rails) { k.C.Closest(vp, out float off); if (off > 2.4f) continue; foreach (var (l, _, mid) in g.Life.Trains) if (l.Way.Any(w => w.e == k) && new Vector2(mid.X, mid.Z).DistanceTo(vp) < Life.TrainHalf - 1 && hit.Add(v)) { pic = true; if (hit.Count <= 8 && all.OrderBy(q => q.P.DistanceTo(vp)).FirstOrDefault() is { } q) GD.Print($"     HIT {v.Kind} at {t:0} s at {vp.X:0},{vp.Y:0} on {c.Net.Edges.GetValueOrDefault(v.Edge)?.Name}, inside {v.Crossing}, from {v.From} to {v.To}, {v.L:0}/{v.Len:0.0} m, speed {v.V:0.0}, waits {v.Wait:0}, turn {v.Turn:0.0}, parking {v.Parking}; {off:0.0} m off the track, train {new Vector2(mid.X, mid.Z).DistanceTo(vp):0} m, half {Life.TrainHalf:0}; nearest crossing {q.Road.Name} {q.P.DistanceTo(vp):0} m, gate {q.Gate:0.0} for {shutFor.GetValueOrDefault(q):0.0} s"); } } if (v.V < 0.3f) stand += d; if (v.Crossing) { if (v.V < 0.3f) { box += d; if ((still[v] = still.GetValueOrDefault(v) + d) > 4 && old) pic = true; } continue; } still[v] = 0; if (v.Parking != 0) continue;
                foreach (var x in all) if (x.Road.Id == v.Edge) { float s = v.Way == 0 ? x.S : x.Road.Length - x.S; if (v.Nose < s - x.Half + 0.6f || v.Tail > s + x.Half - 0.6f) continue; if (v.V < 0.3f) { on += d; pic = true; if (who.Add(v) && who.Count <= 8) GD.Print($"     {v.Kind} {v.Len:0.0} m at {t:0} s on {x.Road.Name}, lane {v.Lane}, way {v.Way}: nose {v.Nose - s:0.0} past the tracks, line {x.Road.Length - (v.Way == 0 ? x.Road.CutB : x.Road.CutA) - s:0.0} behind them, waits {v.Wait:0} s, turn {v.Turn:0.0}, why {v.Why}/{v.For}, last {v.I == v.T.Edges.Length - 1}, gate {x.Gate:0.0}, between {v.Between}"); } if (x.Gate > 0.95f && trapped.Add(v)) { } }
            }
            through += inside.Count(v => !here.Contains(v)); inside = here; most = Math.Max(most, here.Count); if (dir != "" && (pic && shots < 3 || shots == 0 && t > warm + secs * 0.6)) { shots++; await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(dir, $"tracks {(old ? "before" : "now")} {shots}.png")); }
        }
        GD.Print($"TRACKS {spot}: {seen.Count} cars, {through} left, {most} at once, {stand / Math.Max(1, time) * 100:0}% of the time standing; standing on the tracks {on:0.0} s in all, {trapped.Count} between closed gates, {hit.Count} run through by a train; standing in an intersection {box:0} s; gates down {shut / secs * 100:0}% of the time"); Check("nobody stands on the tracks", on < 1, $"{on:0.0} s"); Check("nobody is there when a train comes", hit.Count == 0, $"{hit.Count}");
    }
}