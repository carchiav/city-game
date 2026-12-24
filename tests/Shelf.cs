using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>Draws the ready-made layouts on flat land with the game's own tools and writes them to src/Core/layouts.txt (--write 1). Then copies and builds each again, turned and on real land, and checks that nothing is lost.</summary>
public partial class Shelf : Node3D
{
    Game _g; City _c; int _bad; string _dir; void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); async Task Wait(double s) { for (double t = 0; t < s; t += GetProcessDeltaTime()) await Frame(); }
    static City Flat() { var c = City.Founded(Difficulty.Relaxed, 4); c.Free = true; c.ChapterDay = 1; for (int i = 0; i < c.Hf.H.Length; i++) c.Hf.H[i] = 14; return c; }
    void Lay(RoadKind k, Vector2 a, Vector2 b, float ea = 0, float eb = 0) => Lay(k, new() { Curve2.Line(a, b) }, ea, eb);
    void Lay(RoadKind k, List<Curve2> l, float ea = 0, float eb = 0) { bool r = _c.Planner.RoundCorners; _c.Planner.RoundCorners = false; var p = _c.Planner.Plan(l, RoadType.Of(k), ea, eb); _c.Planner.RoundCorners = r; if (!p.Ok || _c.BuildRoad(p) == null) Check($"{k} from {l[0].A} to {l[^1].B}", false, p.Error); }
    void Slip(Vector2 a, Vector2 b, float merge) { var t = _g.RoadT; t.Exit(); t.Kind = RoadKind.Ramp; t.Mode = RoadMode.Straight; t.Elevation = 0; t.MergeSize = merge; int n = _c.Net.Edges.Values.Count(e => e.T.Kind == RoadKind.Ramp); t.Hover(a, false); t.Click(a, true); t.Click(a, false); t.Hover(b, false); GD.Print($"      ramp {a - new Vector2(W.Size / 2, W.Size / 2)} to {b - new Vector2(W.Size / 2, W.Size / 2)}: starts at {(_c.Net.NearestNode(a, 8) is { } na ? "a junction of " + string.Join(",", na.Legs.Select(l => l.E.T.Kind)) : "a road")}, " + string.Join(" | ", t.Preview?.Select(c => $"{(c.IsArc ? $"R{c.R:0} {c.Sweep * 57.3f:0}" : "line")} {c.Length:0}m from dir {c.Dir(0).X:0.00},{c.Dir(0).Y:0.00}") ?? Array.Empty<string>())); t.Click(b, true); t.Click(b, false); if (_c.Net.Edges.Values.Count(e => e.T.Kind == RoadKind.Ramp) <= n) Check($"ramp from {a} to {b}", false, t.Hint); t.Exit(); }
    void Zoned(Vector2 mid, float r, Func<Vector2, Zone> z) { foreach (var g in _c.Zones.CellsIn(new Rect2(mid, Vector2.Zero).Grow(r)).ToList().GroupBy(c => z(c.C - mid))) if (g.Key != Zone.None) _c.PaintZone(g.ToList(), g.Key); }
    void Park(Look l, Vector2 p) { var pl = _c.PlanCivic(CivicDef.Of(l), p); if (pl.Error != null) Check("a " + l, false, pl.Error); else _c.PlaceCivic(pl); }

    void Diamond(Vector2 o, bool rings)
    {
        float g = RoadType.Of(RoadKind.Highway).Half + 4; var e = new Vector2(0, g); Lay(RoadKind.Highway, o + new Vector2(-520, g), o + new Vector2(520, g)); Lay(RoadKind.Highway, o + new Vector2(520, -g), o + new Vector2(-520, -g)); Lay(RoadKind.Road4, o + new Vector2(0, -300), o + new Vector2(0, -60), 0, 7.5f); Lay(RoadKind.Road4, o + new Vector2(0, -60), o + new Vector2(0, 60), 7.5f, 7.5f); Lay(RoadKind.Road4, o + new Vector2(0, 60), o + new Vector2(0, 300), 7.5f, 0);
        float y = 190; if (rings) { foreach (float s in new[] { -1f, 1f }) { float r = _c.FitRoundabout(o + new Vector2(0, y * s), 28, out var why); if (why != null) Check("roundabout", false, why); else _c.BuildRoundabout(o + new Vector2(0, y * s), r); } }
        var hub = new Vector2(0, y); var side = rings ? new Vector2(28, 0) : Vector2.Zero; Slip(o + new Vector2(-290, 0) + e, o + hub - side, 200); Slip(o + hub + side, o + new Vector2(290, 0) + e, 200); Slip(o + new Vector2(290, 0) - e, o - hub + side, 200); Slip(o - hub - side, o + new Vector2(-290, 0) - e, 200);
    }
    void Blocks(Vector2 o)
    {
        for (int i = -2; i <= 2; i++) Lay(i == 0 ? RoadKind.Avenue : RoadKind.Road, o + new Vector2(i * 112, -168), o + new Vector2(i * 112, 168)); for (int j = -1; j <= 1; j++) Lay(j == 0 ? RoadKind.Avenue : RoadKind.Road, o + new Vector2(-224, j * 112), o + new Vector2(224, j * 112));
        Park(Look.Plaza, o + new Vector2(28, 56)); Zoned(o, 260, p => MathF.Abs(p.X) < 56 || MathF.Abs(p.Y) < 40 ? Zone.ComMed : Zone.ResMed);
    }
    void Quiet(Vector2 o)
    {
        // A wide road all around, narrow bending streets inside, foot paths through the middle.
        var k = new[] { new Vector2(-200, -160), new(200, -160), new(200, 160), new(-200, 160) }; for (int i = 0; i < 4; i++) Lay(RoadKind.Road, o + k[i], o + k[(i + 1) % 4]);
        void Loop(float s) { var a = o + new Vector2(-88 * s, -160 * s); var d = new Vector2(0, s); var l = new List<Curve2> { Curve2.Line(a, a + d * 64) }; l.Add(Curve2.ArcFrom(l[^1].B, d, 40, -MathF.PI / 2)); l.Add(Curve2.Line(l[^1].B, l[^1].B + new Vector2(96 * s, 0))); l.Add(Curve2.ArcFrom(l[^1].B, new Vector2(s, 0), 40, -MathF.PI / 2)); l.Add(Curve2.Line(l[^1].B, l[^1].B - d * 64)); Lay(RoadKind.Street, l); }
        Loop(1); Loop(-1); Lay(RoadKind.Path, o + new Vector2(0, -56), o + new Vector2(0, 56)); Lay(RoadKind.Path, o + new Vector2(-200, 0), o + new Vector2(200, 0)); Zoned(o, 300, p => MathF.Abs(p.X) > 196 || MathF.Abs(p.Y) > 156 ? Zone.None : MathF.Abs(p.Y) > 128 && MathF.Abs(p.X) > 130 ? Zone.ComLow : Zone.ResLow);
    }
    void Star(Vector2 o)
    {
        for (int i = 0; i < 4; i++) { var d = Curve2.Unit(i * MathF.PI / 2); Lay(RoadKind.Boulevard, o + d * 0, o + d * 260); } float r = _c.FitRoundabout(o, 52, out var why); if (why != null) Check("the big circle", false, why); else _c.BuildRoundabout(o, r);
        var ring = new List<Curve2>(); for (int i = 0; i < 4; i++) ring.Add(Curve2.Arc(o, 176, i * MathF.PI / 2, MathF.PI / 2)); Lay(RoadKind.Road, ring); Zoned(o, 300, p => p.Length() < 168 ? Zone.ComMed : p.Length() < 250 ? Zone.ResMed : Zone.None);
    }

    public override async void _Ready() { try { await Run(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "SHELF GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }
    async Task Open(Func<City> c) { Game.TestCity = c; if (_g != null) { _g.QueueFree(); await Frame(); await Frame(); } _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); _c = _g.City; _c.Paused = true; while (_c.Current is { } m) { _c.Answer(m, 0); await Frame(); } _g.HoldHour = 11; }
    async Task Shot(string n, Vector2 at, float dist, float pitch = 0.95f, float yaw = 0.3f) { if (_dir == "" || DisplayServer.GetName() == "headless") return; _g.Rig.Focus = new Vector3(at.X, _c.Hf.Sample(at.X, at.Y), at.Y); _g.Rig.Dist = dist; _g.Rig.Pitch = pitch; _g.Rig.Yaw = yaw; _g.Rig.Jump(); await Wait(0.5); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(_dir, n + ".png")); }
    async Task Run()
    {
        _dir = ShotRig.Arg("out", ""); if (_dir != "") { System.IO.Directory.CreateDirectory(_dir); DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.NoFocus, true); DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1600, 900)); }
        await Open(Flat); if (ShotRig.Arg("probe") == "1") { Diamond(new Vector2(W.Size / 2, W.Size / 2), false); return; } var made = new List<Layout>(); var mid = new Vector2(W.Size / 2, W.Size / 2);
        void Make(string name, Vector2 o, Vector2 half, Action<Vector2> draw) { draw(o); var l = _c.CopyLayout(o, 0, half); l.Name = name; made.Add(l); }
        Make("Diamond interchange", mid + new Vector2(-900, -900), new(500, 290), o => Diamond(o, false)); Make("Roundabout interchange", mid + new Vector2(900, -900), new(500, 290), o => Diamond(o, true)); Make("City blocks", mid + new Vector2(-900, 500), new(232, 176), Blocks); Make("Quiet streets", mid + new Vector2(0, 500), new(216, 176), Quiet); Make("Grand circle", mid + new Vector2(900, 500), new(268, 268), Star);
        foreach (var l in made) GD.Print($"      {l.Name}: {l.About}, {l.Ends().Count()} loose ends, {l.Roads.Count(r => r.Kind == RoadKind.Ramp)} ramps with {l.Roads.Sum(r => r.MergeA + r.MergeB):0} m of merge lanes");
        int at = 0; foreach (var o in new[] { new Vector2(-900, -900), new(900, -900), new(-900, 500), new(0, 500), new(900, 500) }) { await Shot($"made{at}", mid + o, at < 2 ? 900 : 620); at++; }
        if (ShotRig.Arg("write") == "1" && _bad == 0) System.IO.File.WriteAllText(ProjectSettings.GlobalizePath("res://src/Core/layouts.txt"), string.Concat(made.Select(l => l.Write())));
        var back = Layout.Read(string.Concat(made.Select(l => l.Write()))); Check("written and read back", back.Count == made.Count && back.Zip(made).All(x => x.First.Write() == x.Second.Write()));
        // On new land, turned a little each.
        foreach (string land in new[] { "flat", "real" })
        {
            if (land == "flat") await Open(Flat); else await Open(() => { var c = Game.Fresh("Shelf", MapKind.Plains, 5, Difficulty.Relaxed, true); c.ChapterDay = 1; return c; });
            for (int i = 0; i < back.Count; i++)
            {
                var l = back[i]; float turn = 0.35f + i * 0.7f; int tries = 0, no = 0, built = 0; City.Stamping s = null; Vector2 p = default; foreach (var q in Enumerable.Range(0, 60).Select(k => mid + new Vector2(-1300 + (i * 650 + k * 260) % 2700, -1200 + (i * 830 + k * 410) % 2500))) { tries++; p = q; s = _c.PlanLayout(l, q, turn); if (s.Error == null && s.At.Rough < (land == "flat" ? 9 : 14)) break; s = s.Error == null ? s : null; }
                if (s == null) { Check($"{land}: a place for {l.Name}", false); continue; } int e0 = _c.Net.Edges.Count, h0 = _c.Buildings.Count; ulong t0 = Time.GetTicksMsec(); no = _c.BuildLayout(l, s, out built); float took = Time.GetTicksMsec() - t0; var again = _c.CopyLayout(p, turn, l.Half + new Vector2(1, 1)); float len(Layout x) => x.Roads.Sum(r => r.C.Length); float merge(Layout x) => x.Roads.Sum(r => r.MergeA + r.MergeB);
                Check($"{land}: {l.Name}", no == 0 && MathF.Abs(len(again) - len(l)) < len(l) * 0.03f && MathF.Abs(merge(again) - merge(l)) <= merge(l) * 0.12f && again.Roads.Count(r => r.Kind == RoadKind.Ramp) == l.Roads.Count(r => r.Kind == RoadKind.Ramp) && again.Lots.Count == l.Lots.Count && again.Zones.Count >= l.Zones.Count * 0.8f, $"{tries} tries, {no} left out, {len(again):0} of {len(l):0} m, merge lanes {merge(again):0} of {merge(l):0}, plots {again.Zones.Count} of {l.Zones.Count}, {took:0} ms");
                await Shot($"{land}{i}", p, l.Half.X * 2.3f + 150); if (i % 2 == 0) { _c.Undo(); Check("   undo takes all of it away", _c.Net.Edges.Count == e0 && _c.Buildings.Count == h0, $"{e0} roads before, {_c.Net.Edges.Count} now"); s = _c.PlanLayout(l, p, turn); if (s.Error == null) _c.BuildLayout(l, s, out _); }
            }
        }
    }
}