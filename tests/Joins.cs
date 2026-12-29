using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>Joins every kind of road to every other, as a T, a crossing, a continuation and at a slant, and checks that each can be built and that traffic finds a way between all the arms that should be connected. Then draws the interesting ones.</summary>
public partial class Joins : Node3D
{
    int _bad, _n; static readonly RoadKind[] Kinds = Enum.GetValues<RoadKind>().Where(k => k is not (RoadKind.Count or RoadKind.Rail or RoadKind.Subway or RoadKind.Path or RoadKind.Promenade)).ToArray();
    static City Flat() { var c = City.Founded(Difficulty.Relaxed, 4); c.CivicSize = BuildingFactory.CivicSize; c.NameMaker = Names.Make; c.Free = true; c.ChapterDay = 1; for (int i = 0; i < c.Hf.H.Length; i++) c.Hf.H[i] = 14; c.Prepare(); return c; }
    static bool Lay(City c, RoadKind k, Vector2 a, Vector2 b, out string why) { var pl = c.Planner.Plan(new() { Curve2.Line(a, b) }, RoadType.Of(k), 0, 0); why = pl.Error; return pl.Ok && c.BuildRoad(pl) != null; }
    void Bad(string s) { if (_bad++ < 40) GD.Print("BAD  " + s); }

    /// <summary>Every ordered pair of arms: is there a way exactly when the rules say so?</summary>
    void Ways(City c, RoadNode n, string name)
    {
        if (n == null) { Bad($"{name}: no junction"); return; } var L = n.Legs; for (int i = 0; i < L.Length; i++) { if (L[i].Cut < 0 || L[i].Cut > L[i].E.Length || float.IsNaN(L[i].Cut)) Bad($"{name}: arm {i} is cut at {L[i].Cut}"); }
        for (int i = 0; i < L.Length; i++) for (int j = 0; j < L.Length; j++)
        {
            if (i == j || !L[i].CanArrive || !L[j].CanLeave) continue; _n++; var from = Stand(L[i], false); var to = Stand(L[j], true); var t = c.Route(from, to, Mode.Car, Purpose.Work, false); bool direct = t != null && t.Edges.Length == 2, may = n.May(i, j);
            if (may && !direct) Bad($"{name}, {n.Control}: no way from {L[i].E.T.Kind} to {L[j].E.T.Kind}"); if (!may && direct) Bad($"{name}, {n.Control}: {L[i].E.T.Kind} to {L[j].E.T.Kind} should not be allowed");
            // The path a car takes through the middle must not leave the road it turns into.
            if (!may) continue; var a = Life.Place(L[i].E, L[i].Way, L[i].E.Length - (L[i].AtStart ? L[i].E.CutA : L[i].E.CutB), L[i].E.T.LaneOffset(0), out var da); var b = Life.Place(L[j].E, L[j].AtStart ? 0 : 1, L[j].AtStart ? L[j].E.CutA : L[j].E.CutB, L[j].E.T.LaneOffset(0), out var db); if (da.Dot((b - a).Normalized()) < -0.35f) Bad($"{name}: the way from {L[i].E.T.Kind} to {L[j].E.T.Kind} starts backwards");
        }
        static Building Stand(in Leg l, bool leaving) => new() { Spec = new BuildingSpec(Look.House, 2, 3, 1, 1, 1), Edge = l.E, EdgeS = l.AtStart ? Math.Min(l.E.Length * 0.8f, l.E.Length - 2) : l.E.Length * 0.2f };
    }

    public override async void _Ready() { try { await All(); } catch (Exception e) { GD.Print("BAD  stopped: " + e); } GetTree().Quit(); }
    async Task All()
    {
        if (ShotRig.Arg("out") != "") goto pictures; BuildingFactory.Init(); var sw = System.Diagnostics.Stopwatch.StartNew(); int right = 0, built = 0, refused = 0; var why = new Dictionary<string, int>(); void No(string s, string w) { refused++; string k = $"{w}"; why[k] = why.GetValueOrDefault(k) + 1; if (w is not ("Curve is too tight" or "Too short")) return; Bad($"{s}: {w}"); }
        // Every joint has its own patch of one big flat country, so the whole lot is laid out once and not a thousand times.
        var shapes = new[] { ("T", 90f), ("cross", 90f), ("on", 0f), ("T", 62f), ("cross", 60f), ("T", 38f) }; const int Side = 17; var all = (from a in Kinds from b in Kinds from s in shapes select (a, b, s.Item1, s.Item2)).ToArray();
        for (int from = 0; from < all.Length; from += Side * Side)
        {
            var c = Flat(); var made = new List<(string n, Vector2 p)>(); for (int q = from; q < Math.Min(all.Length, from + Side * Side); q++)
            {
                var (a, b, shape, deg) = all[q]; int cell = q - from; var P = new Vector2(560 + cell % Side * 436, 560 + cell / Side * 436); string name = $"{b} {shape} {deg:0} on {a}"; var u = Curve2.Unit(deg * MathF.PI / 180); if (!Lay(c, a, P - new Vector2(200, 0), shape == "on" ? P : P + new Vector2(200, 0), out var w0)) { Bad($"{a}: {w0}"); continue; }
                bool ok = shape == "cross" ? Lay(c, b, P - u * 160, P + u * 160, out var w) : Lay(c, b, P, P + (shape == "on" ? new Vector2(200, 0) : u * 160), out w); if (!ok) { No(name, w); continue; } built++; if (shape != "on" || a != b) made.Add((name, P));
            }
            foreach (var (n, p) in made) Ways(c, c.Net.NearestNode(p, 3), n);
            // The same with right turns only, where that is possible.
            var turned = new List<(string n, RoadNode node)>(); foreach (var (name, p) in made) { var n = c.Net.NearestNode(p, 3); if (n != null && n.Control != NodeControl.RightOnly && RoadNetwork.CanBeRightOnly(n) && !n.Legs.Any(l => l.E.T.Merges)) { c.Net.SetControl(n, 1 + (byte)NodeControl.RightOnly); turned.Add((name, n)); } }
            c.Net.Commit(); foreach (var (name, n) in turned) if (n.Control != NodeControl.RightOnly) Bad($"{name}: could not be made right turns only"); else Ways(c, n, name + " right only"); right += turned.Count;
        }
        GD.Print($"{right} of them also with right turns only, {sw.Elapsed.TotalSeconds:0} s");
        GD.Print($"{built} joints built, {refused} refused ({string.Join(", ", why.OrderByDescending(x => x.Value).Select(x => $"{x.Key} {x.Value}"))}), {_n} ways checked, {_bad} bad");
        GD.Print(_bad == 0 ? "JOINS GOOD" : $"{_bad} PROBLEMS"); return; pictures:
        // A field of the ones worth looking at, with traffic lights running.
        string dir = ShotRig.Arg("out"); System.IO.Directory.CreateDirectory(dir); DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1600, 900)); var spots = new List<(string n, Vector2 p)>();
        Game.TestCity = () =>
        {
            var c = Flat(); c.Name = "Joins"; int i = 0; void Site(string n, Action<Vector2> f) { var p = new Vector2(3000 + i % 4 * 520, 3000 + i / 4 * 460); i++; f(p); spots.Add((n, p)); } bool R(RoadKind k, Vector2 a, Vector2 b) { bool ok = Lay(c, k, a, b, out var w); if (!ok) Bad($"site {i}: {k} {w}"); return ok; } void Right(Vector2 p) { var n = c.Net.NearestNode(p, 3); c.Net.SetControl(n, 1 + (byte)NodeControl.RightOnly); c.Net.Commit(); }
            var X = new Vector2(170, 0); var Y = new Vector2(0, 150); void Flow(RoadKind k, Vector2 a, Vector2 da, Vector2 b, Vector2 db) { var pl = c.Planner.Plan(PathMaker.Smooth(a, da.Normalized(), b, db.Normalized()), RoadType.Of(k), 0, 0); if (!pl.Ok || c.BuildRoad(pl) == null) Bad($"site {i}: {k} {pl.Error}"); }
            Site("street on avenue, right turns only", p => { R(RoadKind.Avenue, p - X, p + X); R(RoadKind.Street, p, p + Y); Right(p); }); Site("streets across an avenue, right turns only", p => { R(RoadKind.Avenue, p - X, p + X); R(RoadKind.Street, p - Y, p + Y); Right(p); }); Site("boulevard and avenue", p => { R(RoadKind.Boulevard, p - X, p + X); R(RoadKind.Avenue, p - Y, p + Y); }); Site("repainted road and avenue", p => { R(RoadKind.AvenueWide, p - X, p + X); R(RoadKind.RoadWide, p - Y, p + Y); });
            Site("four-lane highway with ramps", p => { R(RoadKind.Highway2, p - X * 1.4f, p + X * 1.4f); Flow(RoadKind.Ramp, p + new Vector2(-60, 0), new Vector2(1, 0), p + new Vector2(110, 90), new Vector2(0.6f, 1)); Flow(RoadKind.Ramp, p + new Vector2(-170, -100), new Vector2(0, 1), p + new Vector2(-200, 0), new Vector2(-1, 0.02f)); }); Site("two-lane highway and a road", p => { R(RoadKind.Highway1, p - X, p + X); R(RoadKind.Road, p, p + Y); }); Site("four-lane highway across an avenue", p => { R(RoadKind.Highway2, p - X, p + X); R(RoadKind.Avenue, p - Y, p + Y); }); Site("one-way pair joins a four-lane highway", p => { R(RoadKind.Highway2, p - X, p); Flow(RoadKind.Highway, p, new Vector2(1, 0), p + new Vector2(200, 40), new Vector2(1, 0.05f)); Flow(RoadKind.Highway, p + new Vector2(200, -40), new Vector2(-1, 0.05f), p, new Vector2(-1, 0)); });
            Site("slanted street on a road", p => { R(RoadKind.Road, p - X, p + X); R(RoadKind.Street, p, p + Curve2.Unit(0.66f) * 160); }); Site("avenue into a road", p => { R(RoadKind.Avenue, p - X, p); R(RoadKind.Road, p, p + X); }); Site("grass, paved and shrub verges", p => { R(RoadKind.Avenue, p - X, p + X); R(RoadKind.Street, p - Y, p + Y); R(RoadKind.Road4, p - X + Y * 0.8f, p + X + Y * 0.8f); foreach (var e in c.Net.EdgesIn(new Rect2(p, Vector2.Zero).Grow(165)).ToArray()) if (c.Net.Edges.ContainsKey(e.Id)) c.SetExtra(e, e.T.Kind == RoadKind.Avenue ? RoadOpt.Verge : e.T.Kind == RoadKind.Street ? RoadOpt.Grass : RoadOpt.Paved, true, out _); }); Site("five arms", p => { R(RoadKind.Road4, p - X, p + X); R(RoadKind.Road, p - Y, p + Y); R(RoadKind.Street, p, p + Curve2.Unit(-0.8f) * 170); });
            return c;
        };
        var g = new Game(); AddChild(g); while (g.Life == null || g.Busy) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); g.Hud.Visible = false; g.HoldHour = 10; g.City.Paused = true; string only = ShotRig.Arg("only"); foreach (var (n, p) in spots)
        {
            if (only != "" && !only.Split(',').Any(n.Contains)) continue; g.Rig.Focus = new Vector3(p.X, 14, p.Y); g.Rig.Dist = 120; g.Rig.Yaw = 0.25f; g.Rig.Pitch = 0.95f; g.Rig.Jump(); for (int i = 0; i < 14; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(dir, n + ".png"));
        }
        GD.Print(_bad == 0 ? "JOINS GOOD" : $"{_bad} PROBLEMS");
    }
}
