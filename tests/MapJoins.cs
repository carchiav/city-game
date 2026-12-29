using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>
/// #182: the traffic bands of the web map run on without a break where one stretch of road goes over into the next: straight on, in bends, onto and off a bridge, at another width, beside a ramp.
/// Walks along the middle of every band on the screen and asks whether the color there is that of the traffic or that of the bare road.
/// The same across local intersections: each road that runs on keeps both its colors up to the middle, one of the two lies whole on top, and the other shows wherever the first leaves room. The stem of a T and a side street that may only turn right stop at the edge of the road they meet.
/// Needs a window. --out folder (pictures), --only straight,width,ramp,bend,bridge,corner,crossing,angled,avenue,flipped,tee,turns; --slots 90000: roads with the numbers of a huge city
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
        // A street with a corner in it, and a plain intersection.
        void Road(RoadKind k, params Vector2[] p) { if (!SimTest.Road(c, k, p)) GD.Print($"BAD  {k} from {p[0]}"); }
        Road(RoadKind.Road, P(-600, 600), P(-450, 600), P(-310, 650)); Road(RoadKind.Road, P(200, 600), P(600, 600)); Road(RoadKind.Road, P(400, 450), P(400, 750));
        // Two streets that cross at 55 degrees; a street that bends a little where it crosses an avenue; a street whose two halves were drawn toward each other.
        Road(RoadKind.Road, P(-700, 1100), P(-300, 1100)); Road(RoadKind.Road, P(-603, 953), P(-397, 1247)); Road(RoadKind.Avenue, P(0, 1000), P(0, 1400)); Road(RoadKind.Road, P(-200, 1180), P(0, 1200)); Road(RoadKind.Road, P(0, 1200), P(200, 1250));
        Road(RoadKind.Road, P(-1100, 1050), P(-1100, 1350)); Road(RoadKind.Road, P(-1300, 1200), P(-1100, 1200)); Road(RoadKind.Road, P(-900, 1200), P(-1100, 1200));
        // A street that ends at another, and one that may only turn right into the avenue it meets on both sides.
        Road(RoadKind.Road, P(700, 1200), P(1100, 1200)); Road(RoadKind.Road, P(900, 1200), P(900, 1400)); Road(RoadKind.Avenue, P(1400, 1000), P(1400, 1400)); Road(RoadKind.Road, P(1250, 1200), P(1550, 1200));
        if (c.Net.NearestNode(P(1400, 1200), 5) is { } n) { c.Net.SetControl(n, 1 + (int)NodeControl.RightOnly); c.Net.Commit(); } c.FinishAll(); return c;
    }

    /// <summary>How full each road is, for the picture only. The color says which way traffic goes, whichever way the road was drawn: green toward the east, dark red toward the west, yellow toward the south, red toward the north. Highways only know the first two.</summary>
    static float Full(RoadEdge e, int way)
    {
        if (e.T.Fast) return e.C.B.X > e.C.A.X ? 0.3f : 1.3f; var d = e.C.Dir(e.Length / 2) * (way == 0 ? 1 : -1); return MathF.Abs(d.X) >= MathF.Abs(d.Y) ? d.X > 0 ? 0.3f : 1.3f : d.Y > 0 ? 0.7f : 1.0f;
    }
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
        return At(img, e.Pos(s, side));
    }
    Color? At(Image img, Vector3 p)
    {
        var cam = _g.Rig.Cam; if (cam.IsPositionBehind(p)) return null; var view = GetViewport().GetVisibleRect().Size; var q = cam.UnprojectPosition(p) / view * new Vector2(img.GetWidth(), img.GetHeight()); int x = (int)q.X, y = (int)q.Y; return x < 8 || y < 8 || x >= img.GetWidth() - 8 || y >= img.GetHeight() - 8 ? null : img.GetPixel(x, y);
    }

    // Half the width of a street on the map, the middle of its bands and half the width of one, as in MapRoads.Style and map_road.gdshader.
    static bool Big(RoadType t) => t.Divided || t.Fwd + t.Back > 3; static float Wide(RoadType t) => t.Asphalt + (Big(t) ? 0.8f : 0.6f); static float Mid(RoadType t) => Wide(t) * 0.46f; static float Half(RoadType t) => Wide(t) * 0.27f;
    /// <summary>From high up a side street hides its green: only busy ones are colored there.</summary>
    bool Quiet(RoadEdge e, int way, float dist) => !Big(e.T) && Full(e, way) < 0.58f && GetViewport().GetVisibleRect().Size.Y / (2 * MathF.Tan(Mathf.DegToRad(_g.Rig.Cam.Fov) / 2) * dist) < 1.45f;
    static bool Is(Color c, Color want) => Off(c, want) < 0.16f;

    /// <summary>Follows both bands of a road through a junction, from 60 m before it to 60 m behind it, and counts the spots with a wrong color. Where a band of the road on top crosses, that one's color has to show.</summary>
    (int seen, int wrong, string where) Follow(Image img, RoadNode n, List<RoadEdge> road, List<RoadEdge> top, float dist)
    {
        int seen = 0, wrong = 0; string where = ""; float edge = 0.4f + dist / 600; foreach (var e in road) for (int w = 0; w < 2; w++) for (float s = 0; s <= Math.Min(60, e.Length); s += Math.Max(0.5f, dist / 800))
        {
            float at = e.A == n ? s : e.Length - s; var p = e.Pos(at, w == 0 ? Mid(e.T) : -Mid(e.T)); var own = e; int way = w;
            if (top != null)
            {
                var q = new Vector2(p.X, p.Z); var m = top.OrderBy(x => { x.C.Closest(q, out float d); return d; }).First(); float side = m.C.Lateral(q, out _), into = MathF.Abs(MathF.Abs(side) - Mid(m.T)) - Half(m.T);
                if (MathF.Abs(into) <= edge) continue; /* the edge of a band: a bit of both */ if (into < 0) { own = m; way = side > 0 ? 0 : 1; }
            }
            if (Quiet(own, way, dist) || At(img, p) is not { } c) continue; seen++; if (Is(c, Band(Full(own, way)))) continue; wrong++; if (where == "") where = $", the first on {e.T.Name} {e.Id}, way {w}, {s:0.0} m from the middle: color {c.ToHtml(false)}, not {Band(Full(own, way)).ToHtml(false)}";
        }
        return (seen, wrong, where);
    }
    /// <summary>Counts spots on a road, up to 14 m from a junction, that have a color of the other roads there.</summary>
    (int seen, int wrong) Strangers(Image img, RoadNode n, List<RoadEdge> road, List<RoadEdge> others)
    {
        int seen = 0, wrong = 0; var not = others.SelectMany(e => new[] { Band(Full(e, 0)), Band(Full(e, 1)) }).ToArray(); foreach (var e in road) for (float s = 0; s < 14; s += 0.5f) for (float x = 1 - Wide(e.T); x <= Wide(e.T) - 1; x += 0.5f) if (At(img, e, e.A == n ? s : e.Length - s, x) is { } c) { seen++; if (not.Any(q => Is(c, q))) wrong++; }
        return (seen, wrong);
    }
    /// <summary>Two roads that cross, or one that others only end at.</summary>
    async Task Local(string name, Vector2 at, bool cross, int arms)
    {
        var n = _c.Net.NearestNode(at, 5); if (n == null || n.Edges.Count != arms) { Check(name, false, $"{n?.Edges.Count ?? 0} roads"); return; }
        bool Along(RoadEdge e) { var d = e.C.Dir(e.Length / 2); return MathF.Abs(d.X) >= MathF.Abs(d.Y); } var we = n.Edges.Where(Along).ToList(); var ns = n.Edges.Where(e => !Along(e)).ToList(); if (we.Count != 2 || cross && ns.Count != 2) { Check(name, false, $"{we.Count} arms east and west, {ns.Count} north and south"); return; }
        foreach (var (dist, pitch) in new[] { (160f, 1.5f), (400f, 1.5f), (400f, 0.7f), (1000f, 1.5f) })
        {
            string how = $"{name}, {dist:0} m up{(pitch > 1 ? "" : ", tilted")}"; using var img = await Shot($"{name} {dist:0} m {(pitch > 1 ? "above" : "tilted")}", at, dist, 0.3f, pitch);
            if (cross)
            {
                // The bigger road has to be the one on top. Of two equal ones either may be, but it has to be the same for the whole junction.
                var best = (seen: 0, wrong: int.MaxValue, where: ""); foreach (var (top, low) in new[] { (ns, we), (we, ns) })
                {
                    if (Big(low[0].T) && !Big(top[0].T)) continue; var a = Follow(img, n, top, null, dist); var b = Follow(img, n, low, top, dist); if (a.wrong + b.wrong < best.wrong) best = (Math.Min(a.seen, b.seen), a.wrong + b.wrong, a.where + b.where);
                }
                Check($"{how}: both roads run on", best.seen > 40 && best.wrong == 0, $"{best.wrong} spots wrong, at least {best.seen} on each road{best.where}"); continue;
            }
            var (main, side) = Big(ns[0].T) ? (ns, we) : (we, ns); var x = Follow(img, n, main, null, dist); Check($"{how}: the main road runs on", x.seen > 40 && x.wrong == 0, $"{x.wrong} of {x.seen} spots wrong{x.where}");
            if (dist > 400) continue; var y = Strangers(img, n, main, side); Check($"{how}: the side street stops at its edge", y.seen > 200 && y.wrong == 0, $"{y.wrong} of {y.seen} spots in the color of the side street");
            // The side street has its own colors right up to there, so there was something to stop.
            int bold = 0; foreach (var e in side) for (int w = 0; w < 2; w++) if (At(img, e, e.A == n ? 22 : e.Length - 22, w == 0 ? Mid(e.T) : -Mid(e.T)) is { } c && Is(c, Band(Full(e, w)))) bold++; Check($"{how}: the side street has its colors", bold == side.Count * 2, $"{bold} of {side.Count * 2} bands");
        }
    }

    public override async void _Ready() { try { await All(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "MAP JOINS GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }
    async Task All()
    {
        _dir = ProjectSettings.GlobalizePath(ShotRig.Arg("out", "user://mapjoins")); System.IO.Directory.CreateDirectory(_dir); DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1600, 900)); Game.TestMouse = new Vector2(800, 40); string only = ShotRig.Arg("only");
        SlotTest.High(); Game.TestCity = Make; _g = new Game(); AddChild(_g); await Frame(); while (_g.Life == null || _g.Busy) await Frame(); _c = _g.City; while (_c.Current is { } m) _c.Answer(m, 0); _g.Hud.CloseWindow(); _g.HoldHour = 10; _c.Paused = true; _g.Hud.Visible = false; Fill(); _g.Map.On = true; _g.Map.Traffic = true; foreach (var l in _g.Hud.GetParent().GetChildren().OfType<MapLabels>()) l.Visible = false; // signs would hide the road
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
        foreach (var (name, at, cross, arms) in new[] { ("crossing", P(400, 600), true, 4), ("angled", P(-500, 1100), true, 4), ("avenue", P(0, 1200), true, 4), ("flipped", P(-1100, 1200), true, 4), ("tee", P(900, 1200), false, 3), ("turns", P(1400, 1200), false, 4) }) if (only == "" || only.Split(',').Contains(name)) await Local(name, at, cross, arms);
    }
}
