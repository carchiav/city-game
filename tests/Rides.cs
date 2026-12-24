using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>Opens a saved city (--city file) and asks who rides: every line with its riders, then whether people are really seen going down into the busiest subway station and coming up out of it (--secs 40, --hour 8).</summary>
public partial class Rides : Node3D
{
    Game _g; City _c; string _dir; int _bad; static bool Blind => DisplayServer.GetName() == "headless"; SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    async Task Shot(string n) { if (Blind) return; await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(_dir, n + ".png")); }
    public override async void _Ready() { try { await All(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "RIDES GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }

    async Task All()
    {
        _dir = ProjectSettings.GlobalizePath(ShotRig.Arg("out", "user://rides")); System.IO.Directory.CreateDirectory(_dir); if (!Blind) { DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.NoFocus, true); DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1600, 900)); }
        string file = ShotRig.Arg("city"); Game.TestCity = () => SaveGame.Load(file); _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); _c = _g.City; while (_c.Current is { } m) _c.Answer(m, 0); _g.HoldHour = float.Parse(ShotRig.Arg("hour", "8")); _c.Paused = false; _g.Hud.Visible = false; _c.TrafficNow(); _c.TrafficNow(); for (int i = 0; i < 30; i++) await Frame();
        var r = _c.Traffic; GD.Print($"{_c.Name}: {_c.Population:N0} people, day {_c.Day:0}; walk {r.WalkShare * 100:0.0}%, bus {r.BusShare * 100:0.0}%, rail {r.RailShare * 100:0.0}%, car {r.CarShare * 100:0.0}%; {_c.MyLines.Count} own lines");
        foreach (var m in _c.MyLines) GD.Print($"  own {m.Kind} {m.Name}: {m.Stops.Count} stops {(m.Trouble ?? "runs")}"); foreach (var l in _c.Lines) GD.Print($"  {l.Kind} {l.Name}: {l.Stops.Count} stops, {l.Vehicles} vehicles every {l.Headway:0} s, {l.Length:0} m, {l.Riders:0} riders a day; {string.Join(", ", l.Stops.Take(8).Select(s => $"{s.Name} {s.On:0}"))}");
        foreach (var b in _c.Buildings.Values.Where(b => b.Civic?.Stop != null)) { int homes = 0, jobs = 0; foreach (var o in _c.BuildingsIn(new Rect2(b.Center, Vector2.Zero).Grow(500))) if (o.State == BuildState.Active && o.Center.DistanceTo(b.Center) < 500) { if (o.IsHome) homes += o.Count; else jobs += o.Count; } GD.Print($"  {b.Look} {b.Name}: {b.State}, power {b.Powered}, on {b.Edge?.Name}, {homes} people and {jobs} jobs within 500 m, {_c.Stops.Count(s => s.B == b)} stops"); }
        var best = _c.Stops.Where(s => s.B?.Look == Look.SubwayStation).OrderByDescending(s => s.On).FirstOrDefault(); if (best == null) { GD.Print("  no subway station runs here"); return; }
        int trips = r.Trips.Count(t => t.Ride), here = r.Trips.Count(t => t.Station == best.B.Id || t.Other == best.B.Id); var at = new Vector3(best.P.X, best.B.Y, best.P.Y); var f = best.B.Front; _g.Rig.Focus = at + new Vector3(f.X, 0, f.Y) * 3; _g.Rig.Dist = 34; _g.Rig.Pitch = 0.6f; _g.Rig.Yaw = MathF.Atan2(f.X, f.Y) + 0.35f; _g.Rig.Jump(); _c.Speed = 1; double secs = double.Parse(ShotRig.Arg("secs", "40")); int most = 0, pics = 0; for (double t = 0; t < secs; t += GetProcessDeltaTime()) { await Frame(); while (_c.Current is { } q) _c.Answer(q, 0); if (_c.Paused) _c.Paused = false; int now = _g.Life.Walkers.Count(w => w.T.Station == best.B.Id); most = Math.Max(most, now); int stairs = _g.Life.Walkers.Count(w => w.T.Station == best.B.Id && new Vector2(w.Pos.X, w.Pos.Z).DistanceTo(best.P) < 7); if (stairs >= 2 && pics < 3 && t > pics * 10 + 5) await Shot($"stairs{pics++}"); }
        await Shot("end"); Check("riders are seen at the busiest station", _g.Life.CameUp > 0 && _g.Life.WentDown > 0, $"{best.Name}: {best.On:0} a day, {here} of {trips} sampled rides, {_g.Life.CameUp} came up, {_g.Life.WentDown} went down in {secs:0} s, up to {most} on the way at once");
    }
}