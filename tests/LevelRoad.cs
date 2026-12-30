using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>A freeway over hills, level and as before, and the ready-made interchanges on uneven land: how much is dug and filled, whether bridges keep their room and nothing gets too steep. With a window and --out also pictures. --part climb: highways and ordinary roads that come over flat land to a hill, low rises, cuts and bridges on purpose, joins, pairs, undo.</summary>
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
    // ------------------------------------------------------------ --part climb

    /// <summary>Flat land that rises over so many metres to a plateau, from x = 0 on.</summary>
    static City Slope(float high, float over) { var c = Checks.Flat(40); for (int z = 0; z < W.HN; z++) for (int x = 0; x < W.HN; x++) c.Hf.H[z * W.HN + x] = 40 + high * Mathf.SmoothStep(0, over, x * W.HStep - 4000); c.Prepare(); return c; }
    static void Put(RoadTool t, Vector2 q) { t.Hover(q, false); t.Click(q, true); t.Click(q, false); }
    static void Press(RoadTool t, Key k, int times) { for (int i = 0; i < times; i++) t.Key(k); }
    static float High(City c, float x, float z) { var e = c.Net.Nearest(Q(x, z), 6, out float s); return e == null ? float.NaN : e.HeightAt(s); }
    /// <summary>Heights every six metres along a road that runs east, away from its ends.</summary>
    static List<(float x, float y)> Line(City c, float from, float to, float z = 0) { var l = new List<(float, float)>(); for (float x = from + 3; x < to - 2; x += 6) l.Add((x, High(c, x, z))); return l; }
    static string Say(List<(float x, float y)> l) => string.Join(" ", l.Where((_, i) => i % 12 == 0).Select(p => $"{p.x:0}:{p.y:0.0}"));

    /// <summary>A flat approach, a hill, and flat land on top of it. Drawn in one go and in pieces.</summary>
    void Climb(RoadKind k, float high, float over, float[] stops)
    {
        var says = new List<string>(); var c = Slope(high, over); var land = (float[])c.Hf.H.Clone(); float Land(float x) { int i = (int)MathF.Round((4000 + x) / W.HStep); return land[(int)MathF.Round(4000 / W.HStep) * W.HN + i]; }
        var t = Pen(c, says); t.Kind = k; t.Even = true; Put(t, Q(stops[0], 0)); float off = 0; string no = null; for (int j = 1; j < stops.Length; j++)
        {
            t.Hover(Q(stops[j], 0), false); var plan = t.Shown; if (plan is not { Ok: true }) { no = $"{stops[j]}: {plan?.Error ?? "no plan"}"; break; } var y = (float[])plan.Y.Clone(); float len = plan.Length; Put(t, Q(stops[j], 0));
            for (float s = 3; s < len - 2; s += 6) { float f = s / len * (y.Length - 1); int i = Math.Min((int)f, y.Length - 2); float up = High(c, stops[j - 1] + s, 0); off = Math.Max(off, float.IsNaN(up) ? 99 : MathF.Abs(up - Mathf.Lerp(y[i], y[i + 1], f - i))); }
        }
        t.Exit(); string name = $"{k}, {(stops.Length == 2 ? "one pull" : $"{stops.Length - 1} pieces")}"; if (no != null) { Check($"{name}: is built", false, no); return; }
        var l = Line(c, stops[0], stops[^1]); var T = RoadType.Of(k); bool whole = l.All(p => !float.IsNaN(p.y)); Check($"{name}: is built all the way, just as it was shown", whole && off < 0.15f, $"{off:0.00} m off"); if (!whole) return;
        float flat = l.Where(p => p.x < stops[0] + 150).Max(p => MathF.Abs(p.y - 40)), dig = l.Max(p => Land(p.x) - p.y), end = l.Where(p => p.x > stops[^1] - 120).Max(p => MathF.Abs(p.y - 40 - high)), steep = 0, kink = 0, drop = 0; for (int i = 1; i < l.Count; i++) { float g = (l[i].y - l[i - 1].y) / 6; steep = Math.Max(steep, MathF.Abs(g)); drop = Math.Max(drop, -g); if (i > 1) kink = Math.Max(kink, MathF.Abs(g - (l[i - 1].y - l[i - 2].y) / 6)); }
        Check("   it stays where it began on the flat", flat < 0.35f, $"{flat:0.00} m"); Check("   it never lies in a trench", dig < 6, $"{dig:0.0} m at most"); Check("   level again on top of the hill", end < 1, $"{end:0.00} m off the land"); Check("   no steeper than it may be, and never down again", steep <= T.MaxGrade * 1.03f && drop < 0.006f, $"{steep * 100:0.0}% up of {T.MaxGrade * 100:0}%, {drop * 100:0.0}% down"); Check("   without a kink, also where pieces meet", kink < (T.Fast ? 0.025f : 0.06f), $"{kink * 100:0.0}% from one point to the next"); GD.Print("      " + Say(l));
    }
    void Climbs()
    {
        foreach (var k in new[] { RoadKind.Highway, RoadKind.Highway2, RoadKind.HighwayWide }) { Climb(k, 30, 250, new[] { -900f, 900 }); Climb(k, 30, 250, new[] { -900f, -500, -150, 300, 900 }); }
        foreach (var k in new[] { RoadKind.Street, RoadKind.Road, RoadKind.OneWay, RoadKind.Avenue, RoadKind.Boulevard }) { Climb(k, 18, 160, new[] { -600f, 600 }); Climb(k, 18, 160, new[] { -600f, -300, -90, 250, 600 }); }
        var says = new List<string>(); foreach (var k in new[] { RoadKind.Highway, RoadKind.Avenue })
        {
            // Low rises and dips: nothing to climb for.
            var c = Checks.Flat(40); for (int z = 0; z < W.HN; z++) for (int x = 0; x < W.HN; x++) c.Hf.H[z * W.HN + x] = 40 + 1.8f * MathF.Sin((x * W.HStep - 4000) / 70); c.Prepare(); var t = Pen(c, says); t.Kind = k; t.Even = true; foreach (float x in new[] { -600f, -200, 200, 600 }) Put(t, Q(x, 0)); t.Exit(); var l = Line(c, -600, 600); Check($"{k}: stays level over low rises and dips", l.Max(p => p.y) - l.Min(p => p.y) < 0.05f, $"{l.Max(p => p.y) - l.Min(p => p.y):0.00} m");
            // PgDn past the ground: a cut because the player wants one. PgUp: a bridge.
            c = Slope(14, 200); t = Pen(c, says); t.Kind = k; t.Even = true; Put(t, Q(-700, 0)); Press(t, Key.Pagedown, 4); t.Hover(Q(700, 0), false); string e = t.Shown?.Error; Put(t, Q(700, 0)); t.Exit(); float y = High(c, 650, 0); Check($"{k}: PgDn past the ground digs in on purpose", 54 - y is > 9 and < 17, $"{54 - y:0.0} m deep {e}");
            c = Slope(14, 200); t = Pen(c, says); t.Kind = k; t.Even = true; t.Elevation = 6; Put(t, Q(-700, 0)); Press(t, Key.Pageup, 2); Put(t, Q(-200, 0)); Put(t, Q(700, 0)); t.Exit(); y = High(c, -205, 0); float far = High(c, 650, 0); Check($"{k}: PgUp still makes a bridge, and that one has no need to climb", MathF.Abs(y - 52) < 0.2f && MathF.Abs(far - 52) < 0.2f && c.Net.Edges.Values.Any(q => q.AnyBridge), $"{y:0.0} and {far:0.0}");
            // Right in front of a wall of a hill: it says why not.
            c = Slope(40, 40); t = Pen(c, says); t.Kind = k; t.Even = true; Put(t, Q(-60, 0)); t.Hover(Q(300, 0), false); e = t.Shown?.Error; Check($"{k}: says so when it can't get over a hill", e != null && e.Contains("hill"), e ?? "nothing"); t.Exit();
            // Up to a street on the plateau, and across it: that one stays as it is.
            foreach (float to in new[] { 400f, 600 }) { c = Slope(20, 250); SimTest.Road(c, RoadKind.Road, Q(400, -200), Q(400, 200)); float was = High(c, 400, 100); var kind = k == RoadKind.Highway ? RoadKind.Highway2 : k; t = Pen(c, says); t.Kind = kind; t.Even = true; Put(t, Q(-600, 0)); t.Hover(Q(to, 0), false); if (kind == RoadKind.Highway2 && to > 500) { t.Key(Key.Tab); t.Hover(Q(to + 0.5f, 0), false); } /* by itself it would go over the street now */ e = t.Shown?.Error; Put(t, Q(to, 0)); t.Exit(); var n = c.Net.NearestNode(Q(400, 0), 2); Check($"{kind}: {(to < 500 ? "joins" : "crosses")} a street on the hill at its height", n != null && n.Edges.Count == (to < 500 ? 3 : 4) && MathF.Abs(n.Y - 60) < 0.3f && MathF.Abs(High(c, 400, 100) - was) < 0.3f, $"{n?.Edges.Count} roads at {n?.Y:0.0} {e}"); }
            // Two at once on land that also leans sideways: both just as high.
            c = Slope(20, 250); for (int z = 0; z < W.HN; z++) for (int x = 0; x < W.HN; x++) c.Hf.H[z * W.HN + x] -= 0.05f * Math.Clamp(z * W.HStep - 4000, -100, 100); c.Prepare(); t = Pen(c, says); t.Kind = k; t.Even = true; t.Gap = 8; foreach (float x in new[] { -600f, -300, 300, 600 }) Put(t, Q(x, 0)); t.Exit(); float side = -(2 * RoadType.Of(k).Half + 8), apart = 0; for (float x = -590; x < 590; x += 10) { float d = High(c, x, 0) - High(c, x, side); apart = Math.Max(apart, float.IsNaN(d) ? 99 : MathF.Abs(d)); } Check($"{k}: two side by side are equally high all the way", apart < 0.2f, $"{apart:0.00} m   {string.Join(" / ", says.Distinct())}");
        }
        // Undo steps back along the line, and the height with it.
        { var c = Checks.Flat(40); var t = Pen(c, says); t.Kind = RoadKind.Road; t.Even = true; Put(t, Q(-400, 0)); Press(t, Key.Pageup, 2); Put(t, Q(0, 0)); t.TakeBack(); Put(t, Q(0, 0)); t.Exit(); Check("after undo the same piece is built again just as high", MathF.Abs(High(c, -3, 0) - 46) < 0.2f, $"{High(c, -3, 0):0.0}"); }
    }
    async Task All()
    {
        if (ShotRig.Arg("part", "") == "climb") { Climbs(); return; }
        float Swing(City c) { var h = c.Net.Edges.Values.SelectMany(e => e.Y).ToList(); return h.Max() - h.Min(); }
        var says = new List<string>(); var was = Freeway(this, false, says); var now = Freeway(this, true, says); float len(City c) => c.Net.Edges.Values.Sum(e => e.Length);
        Check("both freeways were built, in both directions", len(was) > 2100 && len(now) > 2100, $"{len(was):0} m and {len(now):0} m   {string.Join(" / ", says.Distinct())}"); Check("as before it goes up and down with the land", Swing(was) > 3, $"{Swing(was):0.0} m between its lowest and highest point"); Check("level means level, over three pieces drawn one after the other", Swing(now) < 0.05f, $"{Swing(now):0.00} m");
        // Raised on the way: one even slope. Joined to a road that is there: it ends at the height of that road.
        var c2 = Hills(7); var t2 = Pen(c2, says); t2.Kind = RoadKind.Highway; t2.Even = true; t2.Elevation = 12; t2.Hover(Q(-500, 0), false); t2.Click(Q(-500, 0), true); t2.Click(Q(-500, 0), false); t2.Elevation = 21; t2.Hover(Q(-100, 0), false); t2.Click(Q(-100, 0), true); t2.Click(Q(-100, 0), false); t2.Hover(Q(300, 0), false); t2.Click(Q(300, 0), true); t2.Click(Q(300, 0), false); t2.Cancel(); t2.Cancel(); var l = c2.Net.Edges.Values.OrderBy(e => e.A.P.X).ToList(); float up = l[0].B.Y - l[0].A.Y, on = l[^1].B.Y - l[^1].A.Y; Check("PgUp on the way raises it along one even slope, and then it stays there", MathF.Abs(up - 9) < 0.1f && MathF.Abs(on) < 0.05f, $"{up:0.0} m up, then {on:0.0}");
        foreach (var k in new[] { RoadKind.Street, RoadKind.Road, RoadKind.OneWay, RoadKind.OneWay3, RoadKind.Avenue, RoadKind.Boulevard, RoadKind.Highway, RoadKind.Highway2 }) { t2.Kind = k; Check($"{k} has it", t2.CanEven); } foreach (var k in new[] { RoadKind.Ramp, RoadKind.Path, RoadKind.Promenade, RoadKind.Rail }) { t2.Kind = k; Check($"{k} has not", !t2.CanEven); } t2.Kind = RoadKind.Road; t2.Exit();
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