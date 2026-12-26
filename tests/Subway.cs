using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>
/// The subway from the first station to the last train: stations joined under streets, houses, a railway, a hill and a lake, with the tools a player has.
/// Nothing on the surface may change. Opens a city from before the subway too, and takes pictures of all of it.
/// Arguments: --out folder, --only old,rules,build,look,doze.
/// </summary>
public partial class Subway : Node3D
{
    Game _g; City _c; string _dir; int _bad; const float X = 4096, Z = 4096; static Vector2 P(float x, float z) => new(X + x, Z + z);
    SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); async Task Frames(int n) { for (int i = 0; i < n; i++) await Frame(); }
    void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    static bool Do(string n) { string only = ShotRig.Arg("only"); return only == "" || only.Split(',').Contains(n); }
    public override async void _Ready() { try { await All(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "SUBWAY GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }

    /// <summary>The town of the Street test, and south of it a railway, a wooded hill and a lake with a street and homes on the far side.</summary>
    static City Town()
    {
        var c = Street.Make(); static float Soft(float k) { k = Math.Clamp(k, 0, 1); return k * k * (3 - 2 * k); }
        for (int z = 0; z < W.HN; z++) for (int x = 0; x < W.HN; x++) { float wx = x * 4 - X, wz = z * 4 - Z; float lake = new Vector2((wx - 650) / 210, (wz - 690) / 160).Length(), hill = new Vector2(wx - 530, wz - 935).Length() / 105; ref float h = ref c.Hf.H[z * W.HN + x]; h -= 27 * Soft((1 - lake) * 2.4f); h += 26 * Soft(1 - hill); }
        SimTest.Road(c, RoadKind.Road, P(-572, 336), P(-572, 1060)); SimTest.Road(c, RoadKind.Road, P(-572, 1060), P(620, 1060)); int n = 0; for (float x = -480; x < 600; x += 40) foreach (int side in new[] { -1, 1 }) { if (x is > 0 and < 200) continue; var b = c.PlaceFree(Look.WalkUp, 3, 2, n++, P(x, 1060 + side * (RoadType.Of(RoadKind.Road).Half + 16.05f)), side > 0 ? -MathF.PI / 2 : MathF.PI / 2, 4, 4, false); if (b == null) continue; b.Zone = Zone.ResHigh; b.Capacity = 170; b.Homes = 85; b.Occupancy = 0.95f; b.State = BuildState.Active; }
        var r = new Random(3); for (int i = 0; i < 2600; i++) { float x = r.NextSingle() * 1100 - 250, z = 470 + r.NextSingle() * 540; if (c.Hf.Sample(X + x, Z + z) < 1.5f || r.NextSingle() > 0.35f + 0.65f * MathF.Sin(x * 0.03f)) continue; c.Trees.Add(new TreeInst { X = X + x, Z = Z + z, Height = 8 + r.NextSingle() * 6, Rot = r.NextSingle() * 6, Kind = (byte)r.Next(3) }, false); }
        var q = c.RailPlanner.Plan(new List<Curve2> { Curve2.Line(P(-320, 446), P(900, 446)) }, RoadType.Of(RoadKind.Rail), 0, 0); if (c.BuildTrack(q) == null) GD.Print($"BAD  railway: {q.Error}"); for (int i = 0; i < 5; i++) SimTest.Civic(c, Look.WaterPump, P(-600 + i * 60, 900)); c.FinishAll(); for (int i = 0; i < 3; i++) { c.StepDay(); c.TrafficNow(); } return c;
    }
    static Building Station(City c, Vector2 at) { for (int k = 0; k < 80; k++) { var pl = c.PlanCivic(CivicDef.Of(Look.SubwayStation), at + new Vector2(k % 8 * 12 - 42, k / 8 * 12 - 42)); if (pl.Error == null) return c.PlaceCivic(pl); } GD.Print($"BAD  no room for a station at {at - P(0, 0)}"); return null; }
    static RoadEdge Tunnel(City c, Building b) => c.Rail.Nearest(City.TrackPoint(b), 12, out _, e => e.T.IsSubway);
    static RoadNode End(City c, Building a, Vector2 to) { var t = Tunnel(c, a); return t.A.P.DistanceTo(to) < t.B.P.DistanceTo(to) ? t.A : t.B; }
    static Vector2 Out(RoadNode n) { var e = n.Edges[0]; return e.A == n ? -e.C.Dir(0) : e.C.Dir(e.Length); }
    static RoadPlan Way(City c, RoadNode a, RoadNode b) => c.RailPlanner.Plan(PathMaker.Smooth(a.P, Out(a), b.P, -Out(b)), RoadType.Of(RoadKind.Subway), 0, 0);
    static bool Joined(RoadNode a, RoadNode b) { var seen = new HashSet<RoadNode> { a }; var go = new Queue<RoadNode>(seen); while (go.TryDequeue(out var n)) { if (n == b) return true; foreach (var e in n.Edges) if (seen.Add(e.Other(n))) go.Enqueue(e.Other(n)); } return false; }

    // ------------------------------------------------------------ what lies on the surface

    sealed class Snap { public float[] H; public Dictionary<int, (Vector2, float, Look)> B; public int Trees, Props, Roads, Rails; public double Len, RailLen; public float[] Deck; }
    static Snap Take(City c) => new() { H = (float[])c.Hf.H.Clone(), B = c.Buildings.Values.ToDictionary(b => b.Id, b => (b.Center, b.Y, b.Look)), Trees = c.Trees.Chunks.Sum(t => t.Count), Props = c.Props.Count, Roads = c.Net.Edges.Count, Len = c.Net.Edges.Values.Sum(e => (double)e.Length), Deck = c.Net.Edges.Values.OrderBy(e => e.Id).Concat(c.Rail.Edges.Values.Where(e => !e.T.IsSubway).OrderBy(e => e.Id)).SelectMany(e => e.Y).ToArray(), Rails = c.Rail.Edges.Values.Count(e => !e.T.IsSubway), RailLen = c.Rail.Edges.Values.Where(e => !e.T.IsSubway).Sum(e => (double)e.Length) };
    void Same(string what, Snap a, Snap b)
    {
        int moved = 0; for (int i = 0; i < a.H.Length; i++) if (a.H[i] != b.H[i]) moved++; float deck = a.Deck.Length != b.Deck.Length ? 99 : a.Deck.Zip(b.Deck).Max(x => MathF.Abs(x.First - x.Second)); bool blds = a.B.Count == b.B.Count && a.B.All(x => b.B.TryGetValue(x.Key, out var y) && y == x.Value);
        Check(what, moved == 0 && blds && a.Trees == b.Trees && a.Props == b.Props && a.Roads == b.Roads && a.Rails == b.Rails && Math.Abs(a.Len - b.Len) < 0.01 && Math.Abs(a.RailLen - b.RailLen) < 0.01 && deck < 0.02f, $"{moved} heights moved, buildings {a.B.Count}/{b.B.Count}, trees {a.Trees}/{b.Trees}, roads {a.Roads}/{b.Roads}, railway pieces {a.Rails}/{b.Rails}" + (a.Props == b.Props ? "" : $", things put down {a.Props}/{b.Props}") + (deck == 0 ? "" : $", a road or railway {deck * 100:0.00} cm off") + (blds ? "" : ", a building moved: " + string.Join(" ", a.B.Where(x => !b.B.TryGetValue(x.Key, out var y) || y != x.Value).Take(3).Select(x => $"{x.Value} to {(b.B.TryGetValue(x.Key, out var y) ? y : default)}"))) + (Math.Abs(a.Len - b.Len) + Math.Abs(a.RailLen - b.RailLen) < 0.01 ? "" : $", lengths {a.Len:0.00}/{b.Len:0.00} {a.RailLen:0.00}/{b.RailLen:0.00}"));
    }
    /// <summary>How far tunnels lie below the ground or the bed of the lake at the least and at the most, and the steepest grade.</summary>
    static (float min, float max, float grade) Depth(City c)
    {
        float lo = 1e9f, hi = -1e9f, g = 0; foreach (var e in c.Rail.Edges.Values) if (e.T.IsSubway) for (float s = 0; s <= e.Length; s += 2) { var p = e.C.At(s); float d = c.Hf.Sample(p.X, p.Y) - e.HeightAt(s); lo = Math.Min(lo, d); hi = Math.Max(hi, d); if (s + 2 <= e.Length) g = Math.Max(g, MathF.Abs(e.HeightAt(s + 2) - e.HeightAt(s)) / 2); } return (lo, hi, g);
    }
    static bool Whole(RoadNetwork n) => n.Edges.Values.All(e => e.A.Edges.Contains(e) && e.B.Edges.Contains(e) && e.C.A.DistanceTo(e.A.P) < 0.1f && e.C.B.DistanceTo(e.B.P) < 0.1f && MathF.Abs(e.Y[0] - e.A.Y) < 0.05f && MathF.Abs(e.Y[^1] - e.B.Y) < 0.05f);

    // ------------------------------------------------------------ a city from before

    void Old()
    {
        // A real one, saved by the game when its trains still ran on beams: two stations and a line of the player's.
        if (!System.IO.File.Exists(ProjectSettings.GlobalizePath("res://tests/old_monorail.city"))) { GD.Print("--   the old city is not in the finished game, so opening it is left out"); return; }
        string file = System.IO.Path.Combine(SaveGame.Dir, "zz before.city"); System.IO.Directory.CreateDirectory(SaveGame.Dir); System.IO.File.Copy(ProjectSettings.GlobalizePath("res://tests/old_monorail.city"), file, true); var c = SaveGame.Load(file); System.IO.File.Delete(file); Opened("old city", c, 2);
        // And one made by hand, with a lake and a hill on the way.
        c = Town(); var st = new[] { Station(c, P(-200, -150)), Station(c, P(400, 160)), Station(c, P(100, 1060)) }; for (int i = 0; i < 2; i++) { var q = Way(c, End(c, st[i], st[i + 1].Center), End(c, st[i + 1], st[i].Center)); if (c.BuildTrack(q) == null) GD.Print($"BAD  {q.Error}"); }
        var l = c.NewLine(TransitKind.Subway); foreach (var b in st) l.Stops.Add(c.StopAt(TransitKind.Subway, b.Center, out _)); c.LineChanged(); l.Name = "Monorail 1"; foreach (var b in st) b.Name = b.Name.Replace("subway station", "monorail station");
        foreach (var e in c.Rail.Edges.Values) if (e.T.IsSubway) for (int i = 0; i < e.Y.Length; i++) { var p = e.C.At(e.Length * i / (e.Y.Length - 1)); e.Y[i] = Math.Max(c.Hf.Sample(p.X, p.Y), 0) + 7.5f; e.Bridge[i] = true; } foreach (var n in c.Rail.Nodes.Values) if (n.Edges.Count > 0 && n.Edges[0].T.IsSubway) n.Y = n.Edges[0].A == n ? n.Edges[0].Y[0] : n.Edges[0].Y[^1];
        SaveGame.Save(c, "zz by hand").Wait(); file = System.IO.Path.Combine(SaveGame.Dir, "zz by hand.city"); var back = SaveGame.Load(file); Opened("city by hand", back, 3);
        var ys = back.Rail.Edges.Values.OrderBy(e => e.Id).SelectMany(e => e.Y).ToArray(); SaveGame.Save(back, "zz by hand").Wait(); back = SaveGame.Load(file); System.IO.File.Delete(file); Check("saved and opened again it stays as it is", back.Rail.Edges.Values.OrderBy(e => e.Id).SelectMany(e => e.Y).Zip(ys).All(v => MathF.Abs(v.First - v.Second) < 0.02f), $"{back.Rail.Edges.Values.OrderBy(e => e.Id).SelectMany(e => e.Y).Zip(ys).Max(v => MathF.Abs(v.First - v.Second)):0.0000} m apart, {ys.Length} heights");
    }
    void Opened(string what, City c, int stations)
    {
        c.CivicSize = BuildingFactory.CivicSize; c.NameMaker = Names.Make; var st = c.Buildings.Values.Where(b => b.Look == Look.SubwayStation).ToList(); var (lo, hi, g) = Depth(c); int up = c.Rail.Edges.Values.Count(e => e.T.IsSubway && e.Bridge.Any(b => b));
        Check($"{what}: its beams are tunnels", lo > 8.9f && hi < 70 && up == 0 && Whole(c.Rail), $"{lo:0.0} to {hi:0.0} m down, {g * 100:0.0}% at the steepest"); Check($"{what}: no steeper than a tunnel may be", g <= RoadType.Of(RoadKind.Subway).MaxGrade + 0.002f);
        var (w, d) = BuildingFactory.CivicSize(Look.SubwayStation); Check($"{what}: its stations are entrances", st.Count == stations && st.All(b => b.Spec.WidthCells == w && b.Spec.DepthCells == d && MathF.Abs(b.Width - w * W.Cell) < 0.1f && Tunnel(c, b) != null && b.Name.EndsWith("subway station")), string.Join(", ", st.Select(b => $"{b.Name} {b.Spec.WidthCells}x{b.Spec.DepthCells}")));
        Check($"{what}: platforms are level", st.All(b => { var t = c.Rail.Nearest(City.TrackPoint(b), 12, out float s, e => e.T.IsSubway); return t != null && MathF.Abs(t.HeightAt(Math.Max(0, s - 28)) - t.HeightAt(Math.Min(t.Length, s + 28))) < 0.05f; }));
        for (int i = 0; i < 5; i++) { c.StepDay(); c.TrafficNow(); } var l = c.MyLines[0]; Check($"{what}: its line runs under a new name", l.Trouble == null && l.Runs?.Vehicles > 0 && l.Runs.Riders > 20 && l.Name == "Subway 1" && l.Runs.Stops.Count == stations, $"{l.Name} {l.Trouble}, {l.Runs?.Stops.Count} stops, {l.Runs?.Vehicles} trains, {l.Runs?.Riders:0} riders"); Check($"{what}: nothing keeps the old name", !c.Rail.Edges.Values.Any(e => e.Name.Contains("onorail")) && !c.Buildings.Values.Any(b => b.Name?.Contains("onorail") == true), string.Join(", ", c.Rail.Edges.Values.Where(e => e.T.IsSubway).Select(e => e.Name).Distinct()));
    }

    // ------------------------------------------------------------ rules

    void Rules()
    {
        var c = Town(); var s0 = Take(c); var a = Station(c, P(-200, -150)); var b = Station(c, P(400, 160)); var s1 = Take(c); int far = 0; for (int i = 0; i < s0.H.Length; i++) if (s0.H[i] != s1.H[i]) { var p = new Vector2(i % W.HN * 4, i / W.HN * 4); if (p.DistanceTo(a.Center) > 26 && p.DistanceTo(b.Center) > 26) far++; } Check("a station changes the ground on its own lot only", far == 0, $"{far} places further off"); Check("it digs its own platform", Tunnel(c, a) is { } ta && MathF.Abs(ta.Length - 2 * City.Platform) < 0.1f && c.Hf.Sample(a.Center.X, a.Center.Y) - ta.HeightAt(ta.Length / 2) is > 9 and < 16, $"{Tunnel(c, a).Length:0} m long, {c.Hf.Sample(a.Center.X, a.Center.Y) - Tunnel(c, a).HeightAt(30):0.0} m down");
        double money = c.Money; var q = Way(c, End(c, a, b.Center), End(c, b, a.Center)); Check("a plan under the whole town has nothing against it", q.Ok, $"{q.Error} {City.Usd(q.Cost)} for {q.Pieces.Sum(p => p.Length):0} m"); c.Free = false; c.Money = 1e9; money = c.Money; c.BuildTrack(q); Check("it costs what it said", Math.Abs(money - c.Money - q.Cost) < 1, City.Usd(money - c.Money)); c.Free = true; Same("the town above is as it was", s1, Take(c));
        // Undo and redo by hand: it goes and nothing else does.
        int n = c.Rail.Edges.Count; c.Undo(); Check("undo takes the tunnel back", c.Rail.Edges.Count(e => e.Value.T.IsSubway) == 2, $"{n} to {c.Rail.Edges.Count} pieces"); Same("and leaves the rest", s1, Take(c)); q = Way(c, End(c, a, b.Center), End(c, b, a.Center)); c.BuildTrack(q);
        // Two tunnels in one place: across at the same depth is an error, onto the middle in a curve joins.
        var mid = c.Rail.Edges.Values.Where(e => e.T.IsSubway).OrderByDescending(e => e.Length).First(); var m = mid.C.At(mid.Length / 2); var r = mid.C.Right(mid.Length / 2); var x = c.RailPlanner.Plan(new List<Curve2> { Curve2.Line(m - r * 120, m + r * 120) }, RoadType.Of(RoadKind.Subway), 0, 0); Check("a tunnel across another one passes below it", x.Ok && x.Cross.Count == 1 && x.Cross[0].Over && x.HeightAt(120) < mid.HeightAt(mid.Length / 2) - 6, $"{x.Error} {mid.HeightAt(mid.Length / 2) - x.HeightAt(120):0.0} m lower"); int nodes = c.Rail.Nodes.Count; c.BuildTrack(x); Check("and joins nothing", c.Rail.Nodes.Count == nodes + 2 && Whole(c.Rail)); c.Undo(); var z = c.RailPlanner.Plan(new List<Curve2> { Curve2.Line(m - r * 14, m + r * 60) }, RoadType.Of(RoadKind.Subway), 0, 0); Check("without room for that it is refused", !z.Ok, z.Error ?? "allowed"); mid = c.Rail.Edges.Values.Where(e => e.T.IsSubway).OrderByDescending(e => e.Length).First(); var side = c.RailPlanner.Plan(new List<Curve2> { mid.C.IsArc ? Curve2.Line(m + r * 3, m + r * 3 + mid.C.Dir(mid.Length / 2) * 120) : Curve2.Line(m, m) }, RoadType.Of(RoadKind.Subway), 0, 0); Check("along another one it is refused", !side.Ok, side.Error ?? "allowed"); var tight = c.RailPlanner.Plan(PathMaker.Smooth(P(-600, 700), new Vector2(1, 0), P(-580, 720), new Vector2(-1, 0)), RoadType.Of(RoadKind.Subway), 0, 0); Check("a bend that is too tight is refused", !tight.Ok, tight.Error ?? "allowed");
        // Roads, houses and railways come and go above it.
        int tunnels = c.Rail.Edges.Values.Count(e => e.T.IsSubway); bool road = SimTest.Road(c, RoadKind.Street, P(60, 0), P(60, 112)); Check("a street can be built over it", road && c.Rail.Edges.Values.Count(e => e.T.IsSubway) == tunnels); var over = c.Rail.Edges.Values.Where(e => e.T.IsSubway).SelectMany(e => Enumerable.Range(0, (int)(e.Length / 10)).Select(i => c.BuildingAt(e.C.At(i * 10)))).FirstOrDefault(h => h != null && h.Civic == null); if (over != null) { c.Bulldoze(over); Check("taking down a house above leaves the tunnel", c.Rail.Edges.Values.Count(e => e.T.IsSubway) == tunnels, over.Name); }
        // The station goes with the platform that is its own, not with one that others use.
        c.Bulldoze(a); Check("a station that goes leaves a joined tunnel", c.Rail.Edges.Values.Count(e => e.T.IsSubway) == tunnels); var lone = Station(c, P(-572, 760)); int k = c.Rail.Edges.Count; c.Bulldoze(lone); Check("one that stands alone takes its platform along", c.Rail.Edges.Count == k - 1); c.Undo(); Check("undo brings both back", c.Rail.Edges.Count == k && c.Buildings.Values.Count(z => z.Look == Look.SubwayStation) == 2);
        var t = c.Rail.Edges.Values.First(e => e.T.IsSubway && e.Length > 100); int k2 = c.Rail.Edges.Count; var s2 = Take(c); c.BulldozeTrack(t); Check("a tunnel can be taken away", c.Rail.Edges.Count == k2 - 1); Same("with nothing above it touched", s2, Take(c));
    }

    // ------------------------------------------------------------ with the player's tools

    void At(float x, float z, float dist, float yaw, float pitch) { _g.Rig.Focus = new Vector3(X + x, Math.Max(0, _c.Hf.Sample(X + x, Z + z)), Z + z); _g.Rig.Dist = dist; _g.Rig.Yaw = yaw; _g.Rig.Pitch = pitch; _g.Rig.Jump(); }
    void At(Building b, float dist, float yaw, float pitch) { At(b.Center.X - X, b.Center.Y - Z, dist, MathF.Atan2(b.Front.X, b.Front.Y) + yaw, pitch); }
    async Task Shot(string n, int wait = 25) { if (_dir == null) return; await Frames(wait); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(_dir, n + ".png")); }
    /// <summary>Moves the pointer to where a point in the world shows on the screen, and lets the game work out what lies there.</summary>
    async Task Point(Vector3 at) { Game.TestMouse = _g.Rig.Cam.UnprojectPosition(at); await Frames(3); }
    Vector3 Deep(Vector2 p) => new(p.X, _c.Hf.Sample(p.X, p.Y) - RoadPlanner.Deep, p.Y); void Tap(Vector2 p) { _g.Tool.Hover(p, false); _g.Tool.Click(p, true); _g.Tool.Click(p, false); }

    async Task All()
    {
        string o = ShotRig.Arg("out"); if (Do("old")) Old(); if (Do("rules")) Rules(); if (!Do("build") || DisplayServer.GetName() == "headless") return;
        _dir = o != "" ? o : ProjectSettings.GlobalizePath("user://subway"); System.IO.Directory.CreateDirectory(_dir); DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1600, 900)); Game.TestCity = Town; var idle = new Vector2(800, 60); Game.TestMouse = idle; _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); _c = _g.City; while (_c.Current is { } m) _c.Answer(m, 0); _g.HoldHour = 10; _c.Speed = 1; _c.Paused = false;
        // Three stations, one of them with the picture of its platform while it is being placed.
        At(-200, -150, 230, 0.5f, 0.8f); _g.CivicT.Def = CivicDef.Of(Look.SubwayStation); _g.SetTool(_g.CivicT); await Point(new Vector3(X - 212, 14, Z - 128)); await Shot("p1 station being placed"); Check("the platform shows while a station is placed", _g.Tunnels.Visible); Game.TestMouse = idle; _g.SetTool(null); var a = Station(_c, P(-200, -150)); var b = Station(_c, P(400, 160)); var d = Station(_c, P(100, 1060)); await Frames(4); if (a == null || b == null || d == null) { Check("stations stand", false); return; } _c.FinishAll(); _c.StepDay(); _c.TrafficNow(); await Frames(20);
        _c.Paused = true; var s0 = Take(_c); _g.RoadT.Kind = RoadKind.Subway; _g.RoadT.Mode = RoadMode.Free; _g.SetTool(null); _g.SetTool(_g.RoadT); var na = End(_c, a, b.Center); var nb = End(_c, b, a.Center); At(100, 0, 620, 0.2f, 0.85f); await Frames(6); Check("tunnels show with the tool in hand", _g.Tunnels.Visible); await Point(new Vector3(na.P.X, na.Y, na.P.Y)); Tap(na.P); await Point(new Vector3(nb.P.X, nb.Y, nb.P.Y)); await Shot("p2 tunnel being drawn", 12); Tap(nb.P); _g.RoadT.Cancel(); Check("the first two are joined", Joined(na, nb));
        var nc = End(_c, b, d.Center); if (nc.Edges.Count > 1) nc = Tunnel(_c, b).Other(nc); var nd = End(_c, d, b.Center); At(420, 640, 860, 0.35f, 0.8f); Game.TestMouse = null; await Frames(4); Tap(nc.P); _g.Tool.Hover(nd.P, false); await Point(new Vector3(nd.P.X, nd.Y, nd.P.Y)); await Shot("p3 under hill and lake", 12); Tap(nd.P); _g.RoadT.Cancel(); Check("and the third, under the hill and the lake", Joined(nc, nd), _c.Rail.Edges.Values.Where(e => e.T.IsSubway).Sum(e => e.Length).ToString("0") + " m of tunnel"); Game.TestMouse = idle; await Shot("p4 tunnels with the tool in hand"); _g.SetTool(null); await Frames(3);
        var (lo, hi, g) = Depth(_c); int wet = _c.Rail.Edges.Values.Where(e => e.T.IsSubway).Sum(e => Enumerable.Range(0, (int)(e.Length / 5)).Count(i => { var q = e.C.At(i * 5); return _c.Hf.Sample(q.X, q.Y) < -2; })) * 5; Check("deep enough everywhere, below the bed of the lake too", wet > 100 && lo > 8.9f && g <= RoadType.Of(RoadKind.Subway).MaxGrade + 0.002f, $"{lo:0.0} to {hi:0.0} m down, {wet} m of it below water, {g * 100:0.0}% at the steepest"); Same("nothing on the surface has changed", s0, Take(_c)); Check("without the tool nothing shows", !_g.Tunnels.Visible); await Shot("p5 the same without the tool", 6); _c.Paused = false;
        // A line, drawn with the line tool.
        _g.LineT.Start(TransitKind.Subway); _g.SetTool(_g.LineT); foreach (var s in new[] { a, b }) { _g.Tool.Hover(s.Center, false); _g.Tool.Click(s.Center, true); _g.Tool.Click(s.Center, false); await Frame(); } At(200, 420, 1000, 0.3f, 0.9f); _g.Tool.Hover(d.Center, false); await Shot("p6 line being drawn"); Tap(d.Center); _g.Tool.Cancel(); _g.SetTool(null); for (int i = 0; i < 8; i++) { _c.StepDay(); _c.TrafficNow(); } var l = _c.MyLines.FirstOrDefault(); Check("the line runs and people ride it", l is { Trouble: null } && l.Stops.Select(s => s.P).Distinct().Count() == 3 && l.Runs?.Vehicles > 0 && l.Runs.Riders > 20, $"{l?.Trouble} {l?.Runs?.Stops.Count} stops, {l?.Runs?.Vehicles} trains every {l?.Runs?.Headway:0} s, {l?.Runs?.Length:0} m round in {l?.Runs?.Trip:0} s, {l?.Runs?.Riders:0} riders, {(l?.Runs == null ? 0 : _c.CrowdOn(l.Runs).full) * 100:0}% full");
        if (Do("look")) await Look_(a, b, d);
        if (Do("doze")) await Doze(a, b);
    }

    async Task Look_(Building a, Building b, Building d)
    {
        _g.SetTool(null); _g.Select(null, null); At(a, 46, 0.55f, 0.42f); await Shot("s1 station by day", 60); At(a, 24, -0.35f, 0.25f); await Shot("s2 stairs", 20); At(a, 150, 0.6f, 0.6f); await Shot("s3 station and street"); At(a, 420, 0.5f, 0.7f); await Shot("s4 from far"); _g.HoldHour = 22; At(a, 46, 0.55f, 0.42f); await Shot("s5 station by night", 60); At(a, 150, 0.6f, 0.6f); await Shot("s6 street by night"); _g.HoldHour = 10;
        _g.Select(a, null); At(a, 90, 0.4f, 0.6f); await Shot("s7 station panel", 30); _g.Select(null, null);
        _g.SetView(DataView.Transit); At(200, 420, 1700, 0.3f, 1.0f); await Shot("t1 transit view", 40); Check("tunnels show in the Transit view", _g.Tunnels.Visible); At(100, 0, 520, 0.2f, 0.7f); await Shot("t2 transit view closer", 30); double t = 0; bool there = false; _c.Speed = 3; while (t < 45 && !there) { await Frame(); t += GetProcessDeltaTime(); there = _g.Life.Trains.Any(x => x.l.Kind == TransitKind.Subway && new Vector2(x.p.X, x.p.Z).DistanceTo(b.Center) < 60); } _c.Speed = 1; Check("a train comes into the station", there, $"after {t:0} s"); At(b, 120, -0.5f, 0.75f); await Shot("t3 train below the station", 3); if (_g.Life.Trains.Where(x => x.l.Kind == TransitKind.Subway).ToList() is { Count: > 0 } tr) { At(tr[0].p.X - X, tr[0].p.Z - Z, 70, 1.0f, 0.35f); await Shot("t4 train", 2); } _g.Select(null, null, Tunnel(_c, b)); At(b, 150, -0.5f, 0.75f); await Shot("t5 tunnel panel", 20); _g.Select(null, null); Check("trains below never reach the surface picture", _g.Life.Below.Count > 0 && _g.Life.Below.All(x => _c.Hf.Sample(x.Pos.X, x.Pos.Z) - x.Pos.Y > 8), $"{_g.Life.Below.Count} cars"); _g.HoldHour = null; _g.SetView(DataView.None); _g.HoldHour = 10;
        _g.Hud.OpenGroup("Transit"); await Shot("m1 transit menu"); _g.Hud.Show("lines"); await Shot("m2 lines"); _g.Hud.CloseWindow(); _g.RoadT.Kind = RoadKind.Subway; _g.SetTool(_g.RoadT); await Shot("m3 track tool"); _g.SetTool(null); _g.Map.On = true; At(100, 300, 1900, 0, 1.2f); await Shot("m4 map", 60); while (_g.Map.Waiting > 0) await Frame(); At(200, 0, 700, 0, 1.2f); await Shot("m5 map closer", 60); _g.Map.On = false; await Frames(5);
    }

    async Task Doze(Building a, Building b)
    {
        // With the Transit view a click takes the tunnel, and the street or house above stays.
        var s0 = Take(_c); int n = _c.Rail.Edges.Count; var t = _c.Rail.Edges.Values.Where(e => e.T.IsSubway).OrderBy(e => e.C.At(e.Length / 2).DistanceTo((a.Center + b.Center) / 2)).First(); var p = t.Pos(t.Length * 0.4f); _g.SetView(DataView.None); _g.SetTool(_g.DozeT); At(p.X - X, p.Z - Z, 260, 0.3f, 0.8f); await Point(p + Vector3.Up * 2); bool hidden = !_g.Tunnels.Visible || _c.BuildingAt(new Vector2(p.X, p.Z)) == null; GD.Print("     " + _g.Tool.Hint);
        _g.SetView(DataView.Transit); await Point(p + Vector3.Up * 2); GD.Print("     " + _g.Tool.Hint); await Shot("d1 demolish in the Transit view", 8); Check("demolish shows the tunnel in the Transit view", _g.Tunnels.Visible && _g.DozeT.Digs); var at = new Vector2(p.X, p.Z); _g.DozeT.Click(at, true); _g.DozeT.Click(at, false); Check("a click takes the tunnel away", _c.Rail.Edges.Count == n - 1 && !_c.Rail.Edges.ContainsKey(t.Id)); Same("and nothing above it", s0, Take(_c)); Game.TestMouse = new Vector2(800, 60); await Shot("d2 tunnel gone", 30); _g.SetTool(null); _c.Undo(); Check("undo brings it back", _c.Rail.Edges.Count == n); Same("with the surface as it was", s0, Take(_c)); await Shot("d3 and back", 40);
        // Without that view only open ground counts.
        _g.SetView(DataView.None); _g.SetTool(_g.DozeT); Vector3? open = null; foreach (var e in _c.Rail.Edges.Values.Where(e => e.T.IsSubway)) for (float s = 10; s < e.Length - 10 && open == null; s += 5) { var q = e.Pos(s); var f = new Vector2(q.X, q.Z); if (_c.BuildingAt(f) == null && _c.Hf.Sample(f.X, f.Y) < -4 && !_c.TreesAt(f, 20)) open = q; } if (open is { } w) { At(w.X - X, w.Z - Z, 200, 0.3f, 1.2f); await Point(w); await Shot("d4 demolish over the lake", 8); Check("without the view a tunnel under open water can still be hit", _g.DozeT.Digs || _g.DozeT.Under != null, _g.DozeT.Hint); } _g.SetTool(null);
    }
}
