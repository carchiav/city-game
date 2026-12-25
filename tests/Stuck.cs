using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>Opens a saved city (--city file) or the street of the Kerb test and looks for cars that wait to park for ever, and for cars on a median. Tells who or what each of them waits for.</summary>
public partial class Stuck : Node3D
{
    Game _g; City _c; string _dir; int _bad; SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    static bool Blind => DisplayServer.GetName() == "headless"; async Task Shot(string n) { if (Blind) return; await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(_dir, n + ".png")); }
    void Look(Vector3 p, float dist, float pitch, float yaw) { _g.Rig.Focus = p; _g.Rig.Dist = dist; _g.Rig.Pitch = pitch; _g.Rig.Yaw = yaw; _g.Rig.Jump(); }
    static Vector2 F(Vector3 v) => new(v.X, v.Z);
    public override async void _Ready() { Life.EvenOut = ShotRig.Arg("even", "1") == "1"; Life.LookAcross = int.Parse(ShotRig.Arg("across", "1")); try { await All(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "NOBODY STUCK" : $"{_bad} PROBLEMS"); GetTree().Quit(); }

    async Task All()
    {
        _dir = ProjectSettings.GlobalizePath(ShotRig.Arg("out", "user://stuck")); System.IO.Directory.CreateDirectory(_dir); if (!Blind) { DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.NoFocus, true); DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1600, 900)); DisplayServer.WindowSetPosition(new Vector2I(-4000, 100)); } string file = ShotRig.Arg("city");
        Game.TestCity = file != "" ? () => SaveGame.Load(file) : Kerb.Make; _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); _c = _g.City; while (_c.Current is { } m) _c.Answer(m, 0); _c.Paused = false; _g.Hud.Visible = false; if (ShotRig.Arg("hour") is { Length: > 0 } hr) _g.HoldHour = float.Parse(hr); for (int i = 0; i < 90; i++) await Frame();
        GD.Print($"{_c.Name}: {_c.Population:N0} people, {_c.Net.Edges.Count} roads, day {_c.Day:0}, hour {_c.Hour:0.0}");
        var lie = _c.OnRoads(); GD.Print($"{(lie.Count == 0 ? "ok  " : "BAD ")} no lot lies on a road   {lie.Count} of {_c.Buildings.Count}: {string.Join(", ", lie.Take(8).Select(x => $"{x.b.Name ?? x.b.Look.ToString()} {x.b.Spec.WidthCells}x{x.b.Spec.DepthCells} {x.deep:0.0} m at {x.b.FrontMid}{(x.e == x.b.Edge ? "" : " (another road)")}"))}"); foreach (var b in _c.Buildings.Values.Where(b => b.Name != null && b.Name.Contains("Tidewheel"))) GD.Print($"  {b.Name}: {b.Look} {b.Spec.WidthCells}x{b.Spec.DepthCells} at {b.Center}, front {b.Ground[0]} {b.Ground[1]}, {(b.Edge?.C.IsArc == true ? $"bend of {b.Edge.C.R:0} m" : "straight")}");
        foreach (var k in _c.Net.Edges.Values.GroupBy(e => e.T.Kind)) GD.Print($"  {k.Key}: {k.Count()} roads, {k.Sum(e => e.Length):0} m");
        foreach (var l in _c.Lines) { GD.Print($"  {l.Kind} {l.Name}{(l.Mine != null ? l.Mine.Loop ? " (loop)" : " (there and back)" : " (by itself)")}: {l.Stops.Count} stops, {l.Vehicles} vehicles, {l.Length:0} m"); if (l.Kind != TransitKind.Streetcar) continue; for (int i = 0; i < l.Road.Count; i++) { var a = l.Road[i]; var b = l.Road[(i + 1) % l.Road.Count]; if (a.e != b.e) continue; var n = a.d == 0 ? a.e.B : a.e.A; GD.Print($"     turns back at {n.P} (node {n.Id}, {n.Legs.Length} arms, {n.Shape}, {n.Control}) of {a.e.T.Kind} {a.e.Name}, road {a.e.Length:0} m; arms {string.Join(", ", n.Legs.Select(x => $"{x.E.T.Kind}{(x.E.Has(RoadOpt.Tram) ? " with rails" : "")} {x.E.Length:0}"))}; next building {_c.BuildingsIn(new Rect2(n.P, Vector2.Zero).Grow(40)).Select(q => q.Center.DistanceTo(n.P)).DefaultIfEmpty(999).Min():0} m"); } }
        foreach (var b in _c.Buildings.Values.Where(b => b.Name != null && (b.Name.Contains("Copper Park") || b.Name.Contains("Elm Elementary")))) GD.Print($"  {b.Name}: {b.Center}, on {b.Edge?.Name} ({b.Edge?.T.Kind})");
        var at = new Vector3(4096, 14, 4096); if (file != "") at = Game.Centre(_c); if (ShotRig.Arg("x") is { Length: > 0 } sx) at = new Vector3(float.Parse(sx), 0, float.Parse(ShotRig.Arg("z"))); at.Y = _c.Hf.Sample(at.X, at.Z);
        int speed = int.Parse(ShotRig.Arg("speed", "3")), edits = int.Parse(ShotRig.Arg("edits", "0")); float dist = float.Parse(ShotRig.Arg("dist", "300")); double secs = double.Parse(ShotRig.Arg("secs", "30")); Look(at, dist, 1.0f, 0.3f); _c.Speed = speed; for (int i = 0; i < 60; i++) await Frame(); await Shot("start");
        var still = new Dictionary<Car, double>(); var told = new HashSet<Car>(); var over = new Dictionary<string, HashSet<Car>>(); double worst = 0, tEdit = 0; int seen = 0, pics = 0; var all = new HashSet<Car>(); string who = ""; HashSet<Car> gave = new(), faded = new(), back = new();
        for (double t = 0; t < secs; t += GetProcessDeltaTime())
        {
            await Frame(); while (_c.Current is { } m) _c.Answer(m, 0); if (_c.Paused) _c.Paused = false; double dt = Math.Min(0.1, GetProcessDeltaTime()) * Life.Pace[speed - 1];
            // Somebody builds elsewhere: every road change makes the streets count their cars again.
            if (edits > 0 && (tEdit += GetProcessDeltaTime()) > 1.0) { tEdit = 0; _c.RoadsVersion++; }
            foreach (var v in _g.Life.Cars.ToArray())
            {
                all.Add(v); if (v.Gone) continue; still[v] = v.V < 0.05f && v.Doors == 0 ? still.GetValueOrDefault(v) + dt : 0; if (!_c.Net.Edges.TryGetValue(v.Edge, out var e)) continue;
                // On the median: the middle of the car or one of its ends over the strip, away from the junctions.
                if (v.Gave > 0) gave.Add(v); if (v.Fade > 0) faded.Add(v); for (int i = v.I + 1; i < Math.Min(v.I + 2, v.T.Edges.Length); i++) if (v.Line == null && v.T.Edges[i] == v.T.Edges[i - 1]) back.Add(v); if (e.T.Divided && !v.Crossing && v.Line?.Kind != TransitKind.Streetcar) { var f = F(v.Dir).Normalized(); float half = VehicleRenderer.Info(v.Kind).Width * 0.5f; foreach (float u in new[] { -0.45f, -0.2f, 0, 0.2f, 0.45f }) { var p = F(v.Pos) + f * u * v.Len; float s = e.C.Closest(p, out float d); if (s < e.CutA + 1 || s > e.Length - e.CutB - 1 || d > e.T.MedianHalf + half * 0.4f) continue; string how = v.Parking switch { 0 => v.Off ? "on a lot" : "driving", 1 => "out into the road", 2 => v.Track != null ? "in by a driveway" : v.Spot?.Id < 0 ? "into an alley" : "in at the kerb", 3 => "backing out", 4 => "backing out of a lot", 5 => "down a driveway", _ => "?" }; if (!over.TryGetValue(how, out var set)) over[how] = set = new(); if (set.Add(v) && set.Count == 1 && pics++ < 4) { _c.Paused = true; Look(v.Pos, 40, 1.0f, 0.3f); for (int i = 0; i < 10; i++) await Frame(); await Shot("median " + how); _c.Paused = false; Look(at, dist, 1.0f, 0.3f); } break; } }
                if (still[v] < 25 || v.Line != null) continue; string why = _g.Life.WhyStands(v); bool light = why.StartsWith("red") || why.StartsWith("behind") || why.StartsWith("junction") || why.StartsWith("may enter"); if (light) continue; if (still[v] > worst) { worst = still[v]; who = why; } if (!told.Add(v)) continue; seen++; if (seen > 14) continue; GD.Print($"   stands {still[v]:0} s at {v.Pos.X:0.0},{v.Pos.Z:0.0}: {v.Kind} on {e.T.Kind} {v.Edge}/{v.Way} s {v.S:0.0} of {e.Length:0}, end {v.End:0.0}, parking {v.Parking}, asked {v.Ask:0}, rounds {v.Rounds}{(v == _g.Life.Selected ? ", picked" : "")}: {why}");
                if (pics++ < 5) { _c.Paused = true; Look(v.Pos, 34, 0.9f, 0.3f); for (int i = 0; i < 10; i++) await Frame(); await Shot($"stands {seen}"); _c.Paused = false; Look(at, dist, 1.0f, 0.3f); }
            }
        }
        Check("nobody waits long to park", worst < 45, $"{seen} of {all.Count} cars stood over 25 s without a light or a queue, {worst:0} s at most: {who}"); GD.Print($"      of {all.Count} cars {gave.Count} gave up a turn, {faded.Count} faded out, {back.Count} turned back at a junction"); int ghosts = _g.Life.Ghosts(); Check("no car that has left still blocks a lane", ghosts == 0, $"{ghosts} ghosts"); Check("nobody drives over a median", over.Count == 0, string.Join(", ", over.Select(q => $"{q.Key}: {q.Value.Count}"))); await Shot("end");
    }
}
