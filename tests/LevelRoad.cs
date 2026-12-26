using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>A freeway over hills, level and as before, and the ready-made interchanges on uneven land: how much is dug and filled, whether bridges keep their room and nothing gets too steep. With a window and --out also pictures.</summary>
public partial class LevelRoad : Node3D
{
    int _bad; void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    readonly List<Node> _views = new();
    static Vector2 Q(float x, float z) => new(4000 + x, 4000 + z);
    public override async void _Ready() { try { await All(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "LEVEL ROADS GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }
    static City Hills(float high) { var c = Checks.Flat(40); for (int z = 0; z < W.HN; z++) for (int x = 0; x < W.HN; x++) { float a = x * W.HStep, b = z * W.HStep; c.Hf.H[z * W.HN + x] = 40 + high * MathF.Sin(a / 95) * MathF.Cos(b / 130) + high * 0.5f * MathF.Sin((a + b) / 60); } c.Prepare(); return c; }
    RoadTool Pen(City c, List<string> says) { var v = new RoadView(); AddChild(v); _views.Add(v); v.Init(c.Net, c.Hf); var t = new RoadTool(c, v, this, (s, _) => says.Add(s)) { Mode = RoadMode.Straight, SnapGrid = false, SnapGuides = false, SnapAngle = false }; t.Enter(); return t; }
    static void Draw(RoadTool t, params Vector2[] p) { foreach (var q in p) { t.Hover(q, false); t.Click(q, true); t.Click(q, false); } t.Cancel(); t.Cancel(); t.Cancel(); }
    static City Freeway(LevelRoad me, bool even, List<string> says)
    {
        var c = Hills(7); var t = me.Pen(c, says); t.Kind = RoadKind.Highway; t.Even = even; t.Elevation = 12; t.Gap = 8; Draw(t, Q(-500, 0), Q(-100, 0), Q(300, 0), Q(600, 0)); t.Exit(); return c;
    }
    async Task All()
    {
        float Swing(City c) { var h = c.Net.Edges.Values.SelectMany(e => e.Y).ToList(); return h.Max() - h.Min(); }
        var says = new List<string>(); var was = Freeway(this, false, says); var now = Freeway(this, true, says); float len(City c) => c.Net.Edges.Values.Sum(e => e.Length);
        Check("both freeways were built, in both directions", len(was) > 2100 && len(now) > 2100, $"{len(was):0} m and {len(now):0} m   {string.Join(" / ", says.Distinct())}"); Check("as before it goes up and down with the land", Swing(was) > 3, $"{Swing(was):0.0} m between its lowest and highest point"); Check("level means level, over three pieces drawn one after the other", Swing(now) < 0.05f, $"{Swing(now):0.00} m");
        // Raised on the way: one even slope. Joined to a road that is there: it ends at the height of that road.
        var c2 = Hills(7); var t2 = Pen(c2, says); t2.Kind = RoadKind.Highway; t2.Even = true; t2.Elevation = 12; t2.Hover(Q(-500, 0), false); t2.Click(Q(-500, 0), true); t2.Click(Q(-500, 0), false); t2.Elevation = 21; t2.Hover(Q(-100, 0), false); t2.Click(Q(-100, 0), true); t2.Click(Q(-100, 0), false); t2.Hover(Q(300, 0), false); t2.Click(Q(300, 0), true); t2.Click(Q(300, 0), false); t2.Cancel(); t2.Cancel(); var l = c2.Net.Edges.Values.OrderBy(e => e.A.P.X).ToList(); float up = l[0].B.Y - l[0].A.Y, on = l[^1].B.Y - l[^1].A.Y; Check("PgUp on the way raises it along one even slope, and then it stays there", MathF.Abs(up - 9) < 0.1f && MathF.Abs(on) < 0.05f, $"{up:0.0} m up, then {on:0.0}");
        t2.Kind = RoadKind.Road; Check("only freeways have it", !t2.CanEven); t2.Exit();
        if (ShotRig.Arg("out", "") == "")
        // Ready-made interchanges on uneven land, stiff as before and with some give.
        { double dug0 = 0, dug1 = 0, all0 = 0, all1 = 0; foreach (float high in new[] { 2.5f, 5f }) foreach (var lay in LayoutShelf.Ready.Where(x => !x.Flows)) for (int turn = 0; turn < 2; turn++)
        {
            (float dug, float fill, float steep, int no, string say) Put(bool stiff)
            {
                CityGame.Spot.Stiff = stiff; var c = Hills(high); var old = (float[])c.Hf.H.Clone(); var s = c.PlanLayout(lay, Q(40, 60), turn * 0.8f); int no = c.BuildLayout(lay, s, out _); float dug = 0, fill = 0; for (int i = 0; i < old.Length; i++) { float d = c.Hf.H[i] - old[i]; if (d < 0) dug -= d; else fill += d; }
                float steep = 0; foreach (var e in c.Net.Edges.Values) for (int i = 1; i < e.Y.Length; i++) steep = Math.Max(steep, MathF.Abs(e.Y[i] - e.Y[i - 1]) / (e.Length / (e.Y.Length - 1))); CityGame.Spot.Stiff = false; float k = W.HStep * W.HStep / 1000; return (dug * k, fill * k, steep, no, s.Error);
            }
            var a = Put(true); var b = Put(false); Check($"{lay.Name}, waves of {high * 1.5f:0} m, turned {turn * 46}", b.no <= a.no && b.dug <= a.dug + 3 && b.dug + b.fill <= (a.dug + a.fill) * 1.15f, $"dug {a.dug:0} -> {b.dug:0}, filled {a.fill:0} -> {b.fill:0} thousand m3; steepest {a.steep * 100:0.0}% -> {b.steep * 100:0.0}%; left out {a.no} -> {b.no} {b.say}"); dug0 += a.dug; dug1 += b.dug; all0 += a.dug + a.fill; all1 += b.dug + b.fill;
        }
        if (dug0 > 0) Check("all together much less is dug away, and less earth is moved", dug1 < dug0 * 0.85 && all1 < all0, $"dug {dug0:0} -> {dug1:0}, moved {all0:0} -> {all1:0} thousand m3"); }
        string dir = ShotRig.Arg("out"); if (string.IsNullOrEmpty(dir) || DisplayServer.GetName() == "headless") return; if (ShotRig.Arg("what", "") == "diamond") now = Diamond(); else if (ShotRig.Arg("what", "") == "wavy") now = was; foreach (var v in _views) v.QueueFree(); Game.TestCity = () => now; var g = new Game(); AddChild(g); while (g.Life == null || g.Busy) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); g.City.Paused = true; g.City.SetHour(10); g.Hud.Visible = false;
        string nm = ShotRig.Arg("what", "level"); var at = Q(0, nm == "diamond" ? -10 : 0); g.Rig.Focus = new Vector3(at.X, g.City.Hf.Sample(at.X, at.Y), at.Y); (g.Rig.Dist, g.Rig.Pitch, g.Rig.Yaw) = nm == "diamond" ? (105f, 1.0f, 0.3f) : (430f, 0.28f, 0.35f); g.Rig.Jump(); for (double q = 0; q < 5; q += GetProcessDeltaTime()) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng($"{dir}/{nm}.png");
    }
    City Diamond()
    {
        var c = Checks.Flat(); SimTest.Road(c, RoadKind.Boulevard, Q(0, 200), Q(0, 0)); SimTest.Road(c, RoadKind.OneWay3, Q(18, -45), Q(18, -205)); SimTest.Road(c, RoadKind.OneWay3, Q(-18, -205), Q(-18, -45)); var t = Pen(c, new()); t.Kind = RoadKind.OneWay3; t.Mode = RoadMode.Curve; Draw(t, Q(0, 0), Q(18, -45)); Draw(t, Q(-18, -45), Q(0, 0)); t.Exit(); return c;
    }
}