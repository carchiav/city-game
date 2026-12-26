using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>
/// Zooming in with the wheel, on flat land. From above the spot under the pointer stays there, as it always did. At shallow angles, with the pointer near the horizon,
/// one notch or many never throw the view across the map. Then the same through the real game: wheel events over ground, sky and the end of the land, with and without a tool. Runs without a window.
/// </summary>
public partial class ZoomTest : Node3D
{
    /// <summary>How far one notch goes in, and the farthest a zoom may aim, in view distances (CameraRig.Anchor).</summary>
    const float K = 0.16f, Most = 3; int _bad; CameraRig _rig; HeightField _hf;
    SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); async Task Frames(int n) { for (int i = 0; i < n; i++) await Frame(); }
    void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    static Vector2 Flat(Vector3 p) => new(p.X, p.Z);
    static Vector2 CamOf(CameraRig r) => Flat(r.Focus) + new Vector2(MathF.Sin(r.Yaw), MathF.Cos(r.Yaw)) * MathF.Cos(r.Pitch) * r.Dist;
    static void Put(CameraRig r, Vector2 at, float dist, float yaw, float pitch) { r.Follow = null; r.Focus = new Vector3(at.X, 21.4f, at.Y); r.Dist = dist; r.Yaw = yaw; r.Pitch = pitch; r.Jump(); }
    Vector2 Screen(float u, float v) { var s = GetViewport().GetVisibleRect().Size; return new Vector2(s.X * u, s.Y * v); }
    Vector3? Ground(Vector2 m) => _hf.Raycast(_rig.Cam.ProjectRayOrigin(m), _rig.Cam.ProjectRayNormal(m), out var hit) ? hit : null;

    public override async void _Ready() { try { await All(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "ZOOM GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }
    async Task All()
    {
        var c = Checks.Flat(20); _hf = c.Hf; _rig = new CameraRig { Hf = _hf, Locked = true }; AddChild(_rig); await Frames(2);
        Above(); Shallow(); Many(); Edges(); _rig.QueueFree(); await Frames(2); await Real();
    }

    /// <summary>From above nothing may change: the same step as always, and the spot stays under the pointer.</summary>
    void Above()
    {
        int n = 0; float off = 0, px = 0; foreach (float pitch in new[] { 0.85f, 1.15f, 1.5f }) foreach (float dist in new[] { 120f, 900, 3000 }) foreach (float u in new[] { 0.15f, 0.5f, 0.85f }) foreach (float v in new[] { 0.15f, 0.5f, 0.85f })
        {
            Put(_rig, new(4096, 4096), dist, 0.6f, pitch); var m = Screen(u, v); if (Ground(m) is not { } t) continue; n++; var want = Flat(_rig.Focus).Lerp(Flat(t), K); _rig.Zoom(1, t); off = Math.Max(off, Flat(_rig.Focus).DistanceTo(want) / dist); _rig.Jump(); px = Math.Max(px, _rig.Cam.UnprojectPosition(t).DistanceTo(m));
        }
        Check("from above: every view had ground under the pointer", n == 81, $"{n} of 81"); Check("from above: the same step as before", off < 1e-4f, $"{off:0.00000} view distances apart"); Check("from above: the spot stays under the pointer", px < 4 /* the view turns around a point 1.4 m above the ground */, $"{px:0.0} pixels off at most");
        Put(_rig, new(4096, 4096), 900, 0.6f, 0.85f); var f = _rig.Focus; _rig.Zoom(-2, new Vector3(5000, 0, 5000)); Check("zooming out stays over the same place", _rig.Focus == f && _rig.Dist > 900); Put(_rig, new(4096, 4096), 900, 0.6f, 0.2f); f = _rig.Focus; _rig.Zoom(2, null); Check("nothing under the pointer: straight ahead", _rig.Focus == f && _rig.Dist < 900);
    }

    /// <summary>One notch at every height of the pointer up to the horizon.</summary>
    void Shallow()
    {
        int n = 0; float most = 0, old = 0, turn = 1, px = 0, high = GetViewport().GetVisibleRect().Size.Y; foreach (float pitch in new[] { 0.04f, 0.1f, 0.2f, 0.3f, 0.42f }) foreach (float dist in new[] { 120f, 400, 900 }) foreach (float yaw in new[] { 0f, 0.6f, 2.5f }) foreach (float u in new[] { 0.1f, 0.5f, 0.9f }) for (float v = 0.02f; v < 1; v += 0.004f)
        {
            Put(_rig, new(4096, 4096), dist, yaw, pitch); var m = Screen(u, v); if (Ground(m) is not { } t) continue; n++; var was = CamOf(_rig); var to = Flat(t) - was; _rig.Zoom(1, t); var go = CamOf(_rig) - was;
            most = Math.Max(most, go.Length() / dist); old = Math.Max(old, to.Length() * K / dist); turn = Math.Min(turn, go.Normalized().Dot(to.Normalized())); _rig.Jump(); if (to.Length() > 2 * dist) px = Math.Max(px, _rig.Cam.UnprojectPosition(t).DistanceTo(m));
        }
        Check("shallow: pointers near the horizon are covered", n > 500 && old > 3, $"{n} views; the old rule went up to {old:0.0} view distances with one notch"); Check("shallow: one notch is a short step", most <= K * Most + 0.01f, $"{most:0.00} view distances at most");
        Check("shallow: the view moves toward the pointer", turn > 0.999f, $"{turn:0.0000}"); Check("shallow: a far spot stays near the pointer", px < high * 0.015f, $"{px:0.0} pixels off at most, of {high:0}");
    }

    /// <summary>The wheel turned on and on with the pointer in one place, as in the game: 25 notches, three frames apart, aimed anew at whatever is under the pointer by then.</summary>
    void Many()
    {
        foreach (var (dist, pitch) in new[] { (120f, 0.06f), (400f, 0.15f), (900f, 0.3f) }) foreach (float u in new[] { 0.2f, 0.5f, 0.8f })
        {
            // Just under the horizon: the highest place on the screen that still shows ground.
            Put(_rig, new(4096, 4096), dist, 0.6f, pitch); float v = 0; while (v < 1 && Ground(Screen(u, v)) == null) v += 0.002f; var m = Screen(u, v + 0.002f); var from = Flat(_rig.Cam.GlobalPosition); float jump = 0; bool fine = true;
            for (int i = 0; i < 25 * 3 + 60; i++)
            {
                if (i < 75 && i % 3 == 0) _rig.Zoom(1, Ground(m)); var a = Flat(_rig.Cam.GlobalPosition); float shown = _rig.Shown; _rig.Step(1 / 60f); var b = Flat(_rig.Cam.GlobalPosition); jump = Math.Max(jump, a.DistanceTo(b) / shown); fine &= b.IsFinite();
            }
            float all = from.DistanceTo(Flat(_rig.Cam.GlobalPosition)); Check($"25 notches from {dist:0} m, pointer at {u:0.0}", fine && _rig.Dist < Math.Max(8, dist * 0.014f) && jump < 0.4f && all <= dist * Most * 1.02f, $"{all:0} m in all, at most {jump:0.00} view distances in a frame");
        }
    }

    /// <summary>Close to the end of the land, in every direction.</summary>
    void Edges()
    {
        bool inside = true; float most = 0; int n = 0; foreach (var at in new Vector2[] { new(30, 4096), new(W.Size - 30, 4096), new(4096, 30), new(4096, W.Size - 30), new(20, 20), new(W.Size - 20, W.Size - 20) }) for (float yaw = 0; yaw < 6.2f; yaw += 0.4f) for (float v = 0.1f; v < 1; v += 0.1f)
        {
            Put(_rig, at, 500, yaw, 0.12f); var t = Ground(Screen(0.7f, v)); if (t != null) n++; _rig.Zoom(1, t); var f = Flat(_rig.Focus); inside &= f.X >= 0 && f.Y >= 0 && f.X <= W.Size && f.Y <= W.Size; most = Math.Max(most, f.DistanceTo(at) / 500);
        }
        Check("end of the land: the view stays on it", inside && n > 100, $"{n} views with ground"); Check("end of the land: short steps", most <= K * (Most + 1) + 0.01f, $"{most:0.00} view distances at most");
    }

    /// <summary>The same through the game: what the pointer is on comes from there.</summary>
    async Task Real()
    {
        Game.TestCity = () => Checks.Flat(20); var g = new Game(); AddChild(g); while (g.Life == null || g.Busy) await Frame(); while (g.City.Current is { } letter) g.City.Answer(letter, 0); g.Hud.CloseWindow(); g.City.Paused = true; var rig = g.Rig; rig.EdgeScroll = false; _rig = rig; _hf = g.City.Hf;
        async Task<(Vector2 focus, Vector2 cam, float dist)> Wheel(Vector2 at, float dist, float yaw, float pitch, Vector2 mouse)
        {
            Put(rig, at, dist, yaw, pitch); Game.TestMouse = mouse; await Frames(3); var (f, c, d) = (Flat(rig.Focus), CamOf(rig), rig.Dist); g._UnhandledInput(new InputEventMouseButton { ButtonIndex = MouseButton.WheelUp, Pressed = true, Factor = 1, Position = mouse, GlobalPosition = mouse }); return (Flat(rig.Focus) - f, CamOf(rig) - c, rig.Dist / d);
        }
        var mid = new Vector2(4096, 4096); var a = await Wheel(mid, 900, 0, 0.85f, Screen(0.8f, 0.3f)); Check("game, from above: toward the pointer", a.focus.X > 20 && a.focus.Y < -10 && MathF.Abs(a.dist - 0.84f) < 0.001f, $"{a.focus.Round()}");
        Put(rig, mid, 200, 0, 0.1f); float v = 0; while (v < 1 && Ground(Screen(0.8f, v)) == null) v += 0.002f; var low = await Wheel(mid, 200, 0, 0.1f, Screen(0.8f, v + 0.004f)); Check("game, just under the horizon: a short step toward the pointer", low.cam.Length() is > 40 and <= 200 * K * Most + 1 && low.cam.X > 0 && low.cam.Y < 0, $"{low.cam.Length():0} m");
        var sky = await Wheel(mid, 200, 0, 0.1f, Screen(0.8f, 0.02f)); Check("game, pointer in the sky: straight ahead", sky.focus.Length() < 0.01f && MathF.Abs(sky.dist - 0.84f) < 0.001f, $"{sky.focus.Length():0.0} m aside");
        // Looking out over the east end of the land. The ground there ends, a road tool still points beyond it.
        var end = new Vector2(W.Size - 100, 4096); float yaw = -MathF.PI / 2; var pointer = Screen(0.5f, 0.35f); var none = await Wheel(end, 600, yaw, 0.35f, pointer); Check("game, past the end of the land: straight ahead", none.focus.Length() < 0.01f, $"{none.focus.Round()}");
        g.RoadT.Kind = RoadKind.Street; g.SetTool(g.RoadT); var road = await Wheel(end, 600, yaw, 0.35f, pointer); Check("the same with a road in hand: no jump sideways", road.focus.X >= -0.01f && MathF.Abs(road.focus.Y) < 5 && rig.Focus.X <= W.Size, $"{road.focus.Round()}");
        g.SetTool(g.LandT); var land = await Wheel(end, 600, yaw, 0.35f, pointer); Check("the same while buying land: a short step out", land.focus.X > 0 && MathF.Abs(land.focus.Y) < 5 && land.focus.Length() <= 600 * K * (Most + 1), $"{land.focus.Round()}"); g.SetTool(null); Game.TestMouse = null;
    }
}
