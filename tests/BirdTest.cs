using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>Birds (--city file --at x,z --out folder --secs 60): do they come, land, take off, keep out of buildings, and go to bed? Pictures of a flock on the ground and in the air.</summary>
public partial class BirdTest : Node3D
{
    Game _g; City _c; string _dir; int _bad; static bool Blind => DisplayServer.GetName() == "headless"; SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); double _hold; float _hour = 11;
    void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    async Task Shot(string n) { if (Blind) return; await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(_dir, n + ".png")); }
    public override async void _Ready() { try { await All(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "BIRDS GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }
    async Task Tick() { await Frame(); if (_c.Paused) _c.Paused = false; while (_c.Current is { } q) _c.Answer(q, 0); if (MathF.Abs(_c.Hour - _hour) > 1) _c.Day = _hold; }
    void At(float h) { double d = Math.Floor(_c.Day); for (int i = 0; i < 60; i++) { _c.Day = d + i * 0.5; if (MathF.Abs(_c.Hour - h) < 0.5f) break; } _hour = h; _hold = _c.Day; }

    async Task All()
    {
        _dir = ProjectSettings.GlobalizePath(ShotRig.Arg("out", "user://birds")); System.IO.Directory.CreateDirectory(_dir); if (!Blind) { DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.NoFocus, true); DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1600, 900)); }
        string file = ShotRig.Arg("city"); Game.TestCity = () => SaveGame.Load(file); _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); _c = _g.City; while (_c.Current is { } m) _c.Answer(m, 0); _c.TrafficNow(); _g.Hud.Visible = false; _c.Paused = false; _c.Speed = 1; At(11);
        string at = ShotRig.Arg("at", ""); if (at == "shore") { var c0 = new Vector2(W.Size / 2, W.Size / 2); for (int r = 200; r < 4000; r += 60) { bool hit = false; for (int i = 0; i < 40 && !hit; i++) { var q = c0 + Vector2.FromAngle(i * MathF.Tau / 40) * r; float y = _c.Hf.Sample(q.X, q.Y); if (y > W.Water + 0.6f && y < W.Water + 2.4f && _c.Net.Nearest(q, 40, out _) == null && _c.Hf.Sample(q.X + 70, q.Y) + _c.Hf.Sample(q.X - 70, q.Y) + _c.Hf.Sample(q.X, q.Y + 70) + _c.Hf.Sample(q.X, q.Y - 70) < W.Water * 4 + 8) { at = $"{q.X},{q.Y}"; hit = true; } } if (hit) break; } GD.Print("  shore at " + at); } var p = at != "" ? new Vector2(float.Parse(at.Split(',')[0]), float.Parse(at.Split(',')[1])) : _c.Centers.Count > 0 ? _c.Centers[0].P : new Vector2(W.Size / 2, W.Size / 2); _g.Rig.Focus = new(p.X, _c.Hf.Sample(p.X, p.Y), p.Y); _g.Rig.Dist = 90; _g.Rig.Pitch = 0.5f; _g.Rig.Jump(); for (int i = 0; i < 40; i++) await Tick();
        var B = _g.Birds; GD.Print($"  {Gfx.Preset}: {B.Count} birds in {B.Flocks.Count()} flocks, {B.OnGround} on the ground: {string.Join(", ", B.Flocks.Select(f => $"{f.n} {f.k}{(f.down ? " down" : "")}"))}"); Check("there are birds", B.Count > 5);
        var where = new System.Collections.Generic.Dictionary<string, int>(); int pics = 0, air = 0, inside = 0, seen = 0, jumps = 0, under = 0; double ms = 0, worst = 0; int frames = 0; Vector3[] was = null; int wasN = 0; double secs = double.Parse(ShotRig.Arg("secs", "60")), next = 0;
        for (double t = 0; t < secs; t += GetProcessDeltaTime())
        {
            await Tick(); frames++; ms += B.Ms; worst = Math.Max(worst, B.Ms); var all = B.All.ToArray(); if (frames % 10 == 0) foreach (var (q, mode) in B.Modes.ToArray()) { seen++; if (_c.Hf.Sample(q.X, q.Z) > q.Y + 0.3f) under++; foreach (var b in _c.BuildingsIn(new Rect2(new Vector2(q.X, q.Z), Vector2.Zero))) if (b.Civic?.Group != "Parks" && Geometry2D.IsPointInPolygon(new Vector2(q.X, q.Z), b.Ground) && q.Y < b.Y + (BuildingFactory.Shape(b.Shape)?.Height ?? 0) * 0.8f && q.Y > b.Y + 1) { inside++; where[mode] = where.GetValueOrDefault(mode) + 1; break; } }
            if (was != null && was.Length == all.Length && B.Flocks.Count() == wasN) for (int i = 0; i < all.Length; i++) if (all[i].DistanceTo(was[i]) > 3.5f) jumps++; was = all; wasN = B.Flocks.Count();
            if (Blind || t < next || t > secs * 0.55) continue; was = null; var down = B.Flocks.Where(f => f.down && f.n > 2).OrderBy(f => new Vector2(f.p.X, f.p.Z).DistanceTo(p)).FirstOrDefault(); var up = B.Flocks.Where(f => !f.down && f.n > 3).OrderBy(f => new Vector2(f.p.X, f.p.Z).DistanceTo(p)).FirstOrDefault();
            if (pics < 3 && down.n > 0) { next = t + 6; _g.Rig.Focus = down.p; _g.Rig.Dist = pics == 0 ? 5 : 9; _g.Rig.Pitch = 0.42f; _g.Rig.Yaw = 0.6f + pics * 2; _g.Rig.Jump(); for (int i = 0; i < 25; i++) await Tick(); await Shot($"ground {pics++}"); } else if (air < 4 && up.n > 0) { next = t + 5; _g.Rig.Focus = up.p; _g.Rig.Dist = 26 + (up.p.Y - _c.Hf.Sample(up.p.X, up.p.Z)) * 1.25f; _g.Rig.Pitch = 0.95f; _g.Rig.Jump(); for (int i = 0; i < 3; i++) { await Tick(); var f = B.Flocks.FirstOrDefault(q => !q.down && q.n == up.n); if (f.n > 0) { _g.Rig.Focus = f.p; _g.Rig.Jump(); } } await Tick(); await Shot($"air {air++}"); }
        }
        GD.Print($"  {secs:0} s: {B.Landed} landings ({B.Tried} looked for a place, {B.Found} found one, {B.Late} did not get there), {B.Scared} times scared off, {ms / Math.Max(1, frames):0.000} ms a frame, worst {worst:0.00}"); Check("they come down now and then", B.Landed > 0); Check("they stay out of buildings", inside < seen * 0.01f, $"{inside} of {seen}: {string.Join(", ", where)}"); Check("they stay above the ground", under < seen * 0.005f, $"{under} of {seen}"); Check("none jumps", jumps < 4, $"{jumps}"); Check("they cost next to nothing", ms / Math.Max(1, frames) < 0.8, $"{ms / Math.Max(1, frames):0.000} ms");
        At(22); for (double t = 0; t < 60 && B.Count > 0; t += GetProcessDeltaTime()) await Tick(); Check("none at night", B.Count == 0, $"{B.Count}");
    }
}