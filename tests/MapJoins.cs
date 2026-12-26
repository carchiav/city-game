using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>
/// #182: the traffic bands of the web map run on without a break where one stretch of road goes over into the next: straight on, in bends, onto and off a bridge, at another width, beside a ramp.
/// Walks along the middle of every band on the screen and asks whether the color there is that of the traffic or that of the bare road. A real intersection has to stay bare, which also shows that the test can see a gap.
/// Needs a window. --out folder (pictures), --only straight,width,ramp,bend,bridge,corner,crossing
/// </summary>
public partial class MapJoins : Node3D
{
    Game _g; City _c; string _dir; int _bad; bool _first = true; const float X = 4096, Z = 4096; SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    static Vector2 P(float x, float z) => new(X + x, Z + z);

    static City Make()
    {
        var c = Checks.Flat(); c.Name = "Map joins"; void Lay(RoadKind k, List<Curve2> path, float e0 = 0, float e1 = 0) { var q = c.Planner.Plan(path, RoadType.Of(k), e0, e1); if (c.BuildRoad(q) == null) GD.Print($"BAD  {k}: {q.Error}"); }
        void Line(RoadKind k, float x0, float z0, float x1, float z1, float e0 = 0, float e1 = 0) => Lay(k, new() { Curve2.Line(P(x0, z0), P(x1, z1)) }, e0, e1); void Bend(RoadKind k, float x0, float z0, float dx0, float dz0, float x1, float z1, float dx1, float dz1) => Lay(k, PathMaker.Smooth(P(x0, z0), new Vector2(dx0, dz0).Normalized(), P(x1, z1), new Vector2(dx1, dz1).Normalized()));
        // A highway each way: two long pieces, a wider one with a ramp, then a bend.
        Line(RoadKind.Highway, -1500, -600, -800, -600); Line(RoadKind.Highway, -800, -600, -100, -600); Line(RoadKind.HighwayWide, -100, -600, 600, -600); Bend(RoadKind.Highway, 600, -600, 1, 0, 1300, -200, 0.3f, 1);
        Bend(RoadKind.Highway, 1338, -211, -0.3f, -1, 600, -640, -1, 0); Line(RoadKind.HighwayWide, 600, -640, -100, -640); Line(RoadKind.Highway, -100, -640, -800, -640); Line(RoadKind.Highway, -800, -640, -1500, -640); Bend(RoadKind.Ramp, 300, -600, 1, 0, 560, -500, 1, 0.6f);
        // A highway that climbs onto a bridge over a street and comes down again.
        Line(RoadKind.Highway, -1200, -1100, -500, -1100, 0, 9); Line(RoadKind.Highway, -500, -1100, 200, -1100, 9, 9); Line(RoadKind.Highway, 200, -1100, 900, -1100, 9, 0); Line(RoadKind.Road, -150, -1250, -150, -950);
        // A street with a corner in it, and a real intersection.
        SimTest.Road(c, RoadKind.Road, P(-600, 600), P(-450, 600), P(-310, 650)); SimTest.Road(c, RoadKind.Road, P(200, 600), P(600, 600)); SimTest.Road(c, RoadKind.Road, P(400, 450), P(400, 750)); c.FinishAll(); return c;
    }

    /// <summary>How full each road is, for the picture only: green toward the east, dark red toward the west, and streets yellow one way and dark red the other.</summary>
    static float Full(RoadEdge e, int way) => e.T.Fast ? e.C.B.X > e.C.A.X ? 0.3f : 1.3f : way == 0 ? 0.7f : 1.3f;
    void Fill() { foreach (var e in _c.Net.Edges.Values) for (int w = 0; w < 2; w++) { e.Fill[w] = Full(e, w); e.Queue[w] = 0; } }

    // The colors of map_road.gdshader.
    static Color Band(float v) => new(v < 0.56f ? 0x57BD74FFu : v < 0.85f ? 0xF4A02AFFu : v < 1.11f ? 0xE2483DFFu : 0x9A1F26FFu);
    static Color Bare(RoadEdge e) => new(e.T.Fast ? 0xFBD27CFFu : 0xFFFFFFFFu); static Color Rim(RoadEdge e) => new(e.T.Fast ? 0xDDA04AFFu : 0xC9C5BDFFu);
    static float Off(Color a, Color b) => new Vector3(a.R - b.R, a.G - b.G, a.B - b.B).Length();
    static bool Bold(Color c, Color band, RoadEdge e) => Off(c, band) < Math.Min(Off(c, Bare(e)), Off(c, Rim(e)));

    async Task<Image> Shot(string name, Vector2 at, float dist, float yaw, float pitch)
    {
        _g.Rig.Focus = new Vector3(at.X, _c.Hf.Sample(at.X, at.Y), at.Y); _g.Rig.Dist = dist; _g.Rig.Yaw = yaw; _g.Rig.Pitch = pitch; _g.Rig.Jump(); ulong until = Time.GetTicksMsec() + (_first ? 2500u : 300u); _first = false; while (Time.GetTicksMsec() < until) { Fill(); await Frame(); } // the map asks for the traffic once a second, and fades in at first
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); var img = GetViewport().GetTexture().GetImage(); img.SavePng(System.IO.Path.Combine(_dir, name + ".png")); return img;
    }
    /// <summary>The color on the picture of a spot on a road, or nothing when it is not in the picture.</summary>
    Color? At(Image img, RoadEdge e, float s, float side)
    {
        var cam = _g.Rig.Cam; var p = e.Pos(s, side); if (cam.IsPositionBehind(p)) return null; var view = GetViewport().GetVisibleRect().Size; var q = cam.UnprojectPosition(p) / view * new Vector2(img.GetWidth(), img.GetHeight()); int x = (int)q.X, y = (int)q.Y; return x < 8 || y < 8 || x >= img.GetWidth() - 8 || y >= img.GetHeight() - 8 ? null : img.GetPixel(x, y);
    }

    public override async void _Ready() { try { await All(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "MAP JOINS GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }
    async Task All()
    {
        _dir = ProjectSettings.GlobalizePath(ShotRig.Arg("out", "user://mapjoins")); System.IO.Directory.CreateDirectory(_dir); DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1600, 900)); Game.TestMouse = new Vector2(800, 40); string only = ShotRig.Arg("only");
        Game.TestCity = Make; _g = new Game(); AddChild(_g); await Frame(); while (_g.Life == null || _g.Busy) await Frame(); _c = _g.City; while (_c.Current is { } m) _c.Answer(m, 0); _g.Hud.CloseWindow(); _g.HoldHour = 10; _c.Paused = true; _g.Hud.Visible = false; Fill(); _g.Map.On = true; _g.Map.Traffic = true; foreach (var l in _g.Hud.GetParent().GetChildren().OfType<MapLabels>()) l.Visible = false; // signs would hide the road
        var near = new[] { 160f, 400 }; var all = new[] { 160f, 400, 1000, 2500 }; bool Highway(RoadEdge e) => e.T.Fast && !e.T.IsRamp;
        foreach (var (name, at, zooms) in new[] { ("straight", P(-800, -620), all), ("width", P(-100, -620), all), ("ramp", P(300, -600), all), ("bend", P(600, -620), all), ("bend", P(1080, -480), all), ("bridge", P(-500, -1100), all), ("bridge", P(-850, -1100), all), ("bridge", P(550, -1100), all), ("corner", P(-450, 600), near) })
        {
            if (only != "" && !only.Split(',').Contains(name)) continue;
            foreach (float dist in zooms) foreach (float pitch in dist == 400 ? new[] { 1.5f, 0.7f } : new[] { 1.5f })
            {
                using var img = await Shot($"{name} {at.X - X:0} {dist:0} m {(pitch > 1 ? "above" : "tilted")}", at, dist, 0.3f, pitch); int seen = 0, bare = 0; string where = "";
                foreach (var e in _c.Net.Edges.Values.Where(e => name == "corner" ? !e.T.Fast : Highway(e))) for (int w = 0; w < (e.T.OneWay ? 1 : 2); w++) for (float s = 0; s <= e.Length; s += Math.Max(0.5f, dist / 800))
                {
                    float end = 4 + dist / 100; if (e.A.Edges.Count == 1 && s < end || e.B.Edges.Count == 1 && s > e.Length - end) continue; /* the road really ends there */ if (e.C.At(s).DistanceTo(at) > dist * 0.8f) continue; // too far off in a tilted picture
                    if (At(img, e, s, e.T.OneWay ? 0 : (w == 0 ? 0.46f : -0.46f) * (e.T.Asphalt + 0.6f)) is not { } c) continue; seen++; if (Bold(c, Band(City.Looks(e, Full(e, w))), e)) continue; bare++; if (where == "") where = $", the first on {e.T.Name} {e.Id} at {s:0.0} of {e.Length:0.0} m, color {c.ToHtml(false)}";
                }
                Check($"{name} at {at.X - X:0}, {dist:0} m up{(pitch > 1 ? "" : ", tilted")}: no gap in the traffic", seen > 40 && bare == 0, $"{bare} of {seen} spots bare{where}");
            }
        }
        if (only != "" && !only.Split(',').Contains("crossing")) return;
        foreach (float dist in near)
        {
            using var img = await Shot($"crossing {dist:0} m", P(400, 600), dist, 0.3f, 1.5f); var n = _c.Net.NearestNode(P(400, 600), 5); if (n == null || n.Edges.Count != 4) { Check("crossing", false, $"{n?.Edges.Count} roads"); return; }
            int plain = 0, bold = 0; foreach (var e in n.Edges) { bool a = e.A == n; if (At(img, e, a ? 2 : e.Length - 2, 2.85f) is { } mid && Off(mid, Bare(e)) < 0.12f) plain++; if (At(img, e, a ? 20 : e.Length - 20, 2.85f) is { } c && Bold(c, Band(Full(e, 0)), e)) bold++; }
            // The arm drawn last keeps its color up to the middle and its round end covers the others, so one to three are bare. None would be if traffic ran on through the junction.
            Check($"a real intersection stays bare, {dist:0} m up", plain >= 1 && bold == 4, $"{plain} of 4 arms bare in the middle, {bold} of 4 with traffic 20 m away");
        }
    }
}
