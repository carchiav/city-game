using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>Follows every streetcar on a straight line and on one with corners: no section jumps, no two sections overlap or come apart, they call at their stops and nobody stands around for ever.</summary>
public partial class Trams : Node3D
{
    sealed class Past { public Vector3[] P = new Vector3[3]; public float Odo; public int Leg; public double Still; public bool Open; public int Calls, Turns; }
    int _bad; string _dir; Game _g; City _c; SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    async Task Shot(string n) { await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(_dir, n + ".png")); }
    static Vector2 At(float x, float z) => new(4096 + x, 4096 + z);
    void Look(Vector3 p, float dist, float pitch, float yaw) { _g.Rig.Focus = p; _g.Rig.Dist = dist; _g.Rig.Pitch = pitch; _g.Rig.Yaw = yaw; _g.Rig.Jump(); }
    public override async void _Ready() { try { await All(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "STREETCARS GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }

    async Task All()
    {
        _dir = ProjectSettings.GlobalizePath(ShotRig.Arg("out", "user://trams")); System.IO.Directory.CreateDirectory(_dir); DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1600, 900));
        Game.TestCity = () => { var c = LineTest.Make(1, 14000); foreach (var e in c.Net.Edges.Values.ToList()) { var m = e.C.At(e.Length / 2) - At(0, 0); if (m.X < -1000 || MathF.Abs(m.Y) < 5 && m.X < 1490) c.SetExtra(e, RoadOpt.Tram, true, out _); } SimTest.Civic(c, CityGame.Look.TramDepot, At(-700, 60)); c.FinishAll(); for (int i = 0; i < 6; i++) { c.StepDay(); c.TrafficNow(); }
            MyLine Line(bool loop, params Vector2[] p) { var l = c.NewLine(TransitKind.Streetcar); l.Loop = loop; foreach (var q in p) if (c.StopAt(TransitKind.Streetcar, q, out _) is { } s) l.Stops.Add(s); l.Vehicles = 6; return l; } Line(false, At(-1380, 0), At(-900, 0), At(-300, 0)); Line(false, At(-1440, -240), At(-1260, -180), At(-1200, 120), At(-1080, 240)); Line(true, At(-1440, 120), At(-1380, -60), At(-1080, -120), At(-1140, 60)); c.LineChanged(); for (int i = 0; i < 4; i++) c.TrafficNow(); return c; };
        _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); _c = _g.City; while (_c.Current is { } m) _c.Answer(m, 0); _g.HoldHour = 9.5f; _c.Paused = false; Look(new Vector3(4096 - 1260, 14, 4096), 420, 0.9f, 0.4f);
        foreach (var l in _c.Lines) GD.Print($"  {l.Name}: {l.Stops.Count} stops, {l.Vehicles} vehicles, {l.Length:0} m around, {l.Road.Count} roads{(l.Mine?.Trouble is { } t ? ", " + t : "")}");
        var past = new Dictionary<Car, Past>(); float gap = 0, over = 0, jump = 0, back = 0; long frames = 0, rough = 0; int turns = 0, calls = 0; float turnJump = 0; double still = 0; string who = "", where = ""; var told = new HashSet<Car>();
        foreach (var (speed, secs) in new[] { (1, 14.0), (2, 14.0), (3, 26.0) })
        {
            _c.Speed = speed; for (double t = 0; t < secs; t += GetProcessDeltaTime())
            {
                await Frame(); while (_c.Current is { } m) _c.Answer(m, 0); if (_c.Paused) _c.Paused = false; double dt = Math.Min(0.1, GetProcessDeltaTime()) * Life.Pace[speed - 1];
                foreach (var (v, q) in _g.Life.Trams())
                {
                    if (!past.TryGetValue(v, out var h)) { past[v] = h = new Past { Odo = v.Odo, Leg = v.I }; for (int i = 0; i < 3; i++) h.P[i] = q[i].Pos; continue; }
                    // Joints: the rear end of one section and the front end of the next are the same place.
                    for (int i = 0; i < 2; i++) { var a = q[i].Pos - q[i].Dir * RailSizes.Length[(int)q[i].Kind] / 2; var b = q[i + 1].Pos + q[i + 1].Dir * RailSizes.Length[(int)q[i + 1].Kind] / 2; float g = (b - a).Dot(q[i].Dir); gap = Math.Max(gap, a.DistanceTo(b)); over = Math.Max(over, g); }
                    // Smooth: a section moves as far as the wheels rolled.
                    float roll = v.Odo - h.Odo; bool turned = v.T.Edges.Length > 1 && h.Leg != v.I && v.T.Edges[h.Leg] == v.T.Edges[v.I]; if (turned) { turns++; h.Turns++; turnJump = Math.Max(turnJump, h.P[1].DistanceTo(q[1].Pos)); }
                    else for (int i = 0; i < 3; i++) { var d = q[i].Pos - h.P[i]; float off = MathF.Abs(d.Length() - roll); frames++; if (off > 0.03f + roll * 0.15f) { rough++; if (off > jump) { jump = off; where = $"section {i + 1} moved {d.Length():0.00} m while the wheels rolled {roll:0.00}, {(v.Crossing ? "in a junction" : $"{v.S:0} m along a road of {_c.Net.Edges[v.Edge].Length:0}")}, speed {speed}"; } } if (d.Dot(q[i].Dir) < -0.02f) back = Math.Max(back, -d.Dot(q[i].Dir)); }
                    if (v.Doors > 0.7f && !h.Open) { h.Open = true; h.Calls++; calls++; } if (v.Doors == 0) h.Open = false; if (v.V < 0.3f && v.Doors == 0) h.Still += dt; else h.Still = 0; if (h.Still > still) { still = h.Still; who = $"unit {v.Unit} of {v.Line.Name}"; }
                    if (h.Still > 60 && told.Add(v)) { var e = _c.Net.Edges[v.Edge]; var n = v.Way == 0 ? e.B : e.A; float line = e.Length - (v.Way == 0 ? e.CutB : e.CutA); GD.Print($"   standing: {v.Line.Name}/{v.Unit} road {v.Edge}/{v.Way}, nose {line - v.Nose:0.0} m from the line, crossing {v.Crossing} {v.U:0.0}/{v.L:0.0}, {n.Control} node {n.Id} with {n.Legs.Length} legs, next road {v.T.Edges[(v.I + 1) % v.T.Edges.Length]}, wait {v.Wait:0}, hold {v.Hold:0.0}, because of {v.Why}, {_g.Life.WhyStands(v)}"); }
                    for (int i = 0; i < 3; i++) h.P[i] = q[i].Pos; h.Odo = v.Odo; h.Leg = v.I;
                }
            }
        }
        Check("there are streetcars", past.Count >= 6, $"{past.Count} seen"); Check("sections meet end to end", gap < 0.15f, $"{gap:0.00} m apart at most, {over:0.00} m into each other"); Check("sections move as the wheels roll", rough < frames * 0.002 && jump < 0.3f, $"{rough} of {frames} steps rough, {jump:0.00} m at worst: {where}"); Check("nobody jerks back", back < 0.05f, $"{back:0.00} m"); Check("turning back at the end of the line is smooth", turnJump < 0.5f, $"{turns} turns, {turnJump:0.00} m at most"); Check("they call at their stops", calls >= past.Count, $"{calls} calls by {past.Count} streetcars"); Check("nobody stands around", still < 90, $"{still:0} s, {who}");
        // Pictures: on the straight, in a corner, at the end of the line.
        _c.Speed = 1; int shots = 0; bool straight = false, corner = false, end = false; for (double t = 0; t < 25 && shots < 3; t += GetProcessDeltaTime())
        {
            await Frame(); foreach (var (v, q) in _g.Life.Trams())
            {
                float bend = q[0].Dir.Dot(q[2].Dir); string name = null; if (!straight && bend > 0.999f && v.V > 3) { straight = true; name = "straight"; } else if (!corner && bend < 0.55f) { corner = true; name = "corner"; } else if (!end && v.V < 0.1f && _c.Net.Edges[v.Edge].Length - v.Nose < 20 && v.T.Edges[(v.I + 1) % v.T.Edges.Length] == v.Edge) { end = true; name = "end of the line"; } if (name == null) continue;
                shots++; _c.Paused = true; Look(q[1].Pos, 34, 0.75f, 0.5f); for (int i = 0; i < 12; i++) await Frame(); await Shot(name); Look(q[1].Pos, 40, 1.45f, 0); for (int i = 0; i < 12; i++) await Frame(); await Shot(name + " from above"); _c.Paused = false; Look(new Vector3(4096 - 1260, 14, 4096), 420, 0.9f, 0.4f); break;
            }
        }
    }
}
