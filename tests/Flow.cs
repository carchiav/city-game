using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>How smoothly cars drive: opens a saved city (--city file), looks at the busiest ramp or, with --spot n, at the n-th busiest, or at a street (--spot town), and notes how hard everybody brakes, how fast they slide sideways, who overlaps and who stands. --merge 200 gives every ramp a merge lane first. With a window it takes a row of pictures (--out folder).</summary>
public partial class Flow : Node3D
{
    Game _g; City _c; string _dir; int _bad; static bool Blind => DisplayServer.GetName() == "headless"; SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    async Task Shot(string n) { if (Blind) return; await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(_dir, n + ".png")); }
    public override async void _Ready() { try { await All(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "FLOW GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }

    async Task All()
    {
        _dir = ProjectSettings.GlobalizePath(ShotRig.Arg("out", "user://flow")); System.IO.Directory.CreateDirectory(_dir); if (!Blind) { DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.NoFocus, true); DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1600, 900)); }
        string file = ShotRig.Arg("city"), spot = ShotRig.Arg("spot", "0"); float merge = float.Parse(ShotRig.Arg("merge", "0")); Game.TestCity = () => SaveGame.Load(file); _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); _c = _g.City; while (_c.Current is { } m) _c.Answer(m, 0); _c.Free = true; _g.HoldHour = float.Parse(ShotRig.Arg("hour", "8")); _g.Hud.Visible = false;
        if (merge > 0) foreach (var n in _c.Net.Nodes.Values.ToArray()) foreach (var r in City.RampsAt(n).ToArray()) if (_c.Net.Edges.ContainsKey(r.Id)) GD.Print($"   ramp {r.Id} at {n.P.X:0}, {n.P.Y:0} ({(r.B == n ? "on" : "off")}): {_c.SetMergeLane(n, r, merge) ?? $"{MergeLane.Length(n, r):0} m"}");
        _c.TrafficNow(); _c.TrafficNow(); var places = _c.Net.Nodes.Values.Where(n => spot == "town" ? n.Legs.Length > 3 && n.Edges.All(e => !e.T.Fast) : n.Edges.Any(e => MergeLane.At(n, e, out _, out _, out _, out _))).OrderByDescending(n => n.Edges.Sum(e => e.TotalCars)).ToList(); Check("there is such a place", places.Count > 0); if (places.Count == 0) return; var at = places[Math.Min(places.Count - 1, spot == "town" ? 0 : int.Parse(spot))];
        _g.Rig.Focus = at.Pos; _g.Rig.Dist = 150; _g.Rig.Pitch = 0.85f; var dir = at.Edges[0].C.Dir(0); _g.Rig.Yaw = MathF.Atan2(dir.X, dir.Y) + 0.5f; _g.Rig.Jump(); _c.Paused = false; _c.Speed = 1; for (int i = 0; i < 60; i++) await Frame();
        var was = new Dictionary<Car, (float v, float lat, int e, bool x)>(); int all = 0, hard = 0, very = 0, jumps = 0, shifts = 0, standing = 0, pics = 0; float worst = 0, slide = 0; var slowOn = new Dictionary<string, int>(); double secs = double.Parse(ShotRig.Arg("secs", "40")), next = 6; var hits = new HashSet<(int, int)>(); var said = new List<string>(); var told = new HashSet<Car>(); var braked = new HashSet<Car>(); var seen = new HashSet<Car>(); float speeds = 0;
        for (double t = 0; t < secs;)
        {
            await Frame(); while (_c.Current is { } q) _c.Answer(q, 0); if (_c.Paused) _c.Paused = false; float dt = (float)GetProcessDeltaTime(); t += dt; if (dt > 0.06f) { was.Clear(); continue; } if (dt < 0.004f) { was.Clear(); } var here = _g.Life.Cars.Where(c => c.Line == null && !c.Off && new Vector2(c.Pos.X, c.Pos.Z).DistanceTo(at.P) < 170).ToList();
            foreach (var c in here)
            {
                seen.Add(c); all++; speeds += c.V; if (c.V < 0.3f) standing++; if (c.V < 1.5f && c.I < c.T.Edges.Length && _c.Net.Edges.TryGetValue(c.T.Edges[c.I], out var on1) && on1.T.TakesMergeLane) { string key = $"{on1.T.Kind} {on1.Id}, {MathF.Round((on1.Length - c.S) / 20) * 20:0} m before its end, way {c.Way}, lane {c.Lane}, reason {c.Why}, next {(c.I + 1 < c.T.Edges.Length && _c.Net.Edges.TryGetValue(c.T.Edges[c.I + 1], out var nx) ? nx.T.Kind.ToString() : "-")}"; slowOn[key] = slowOn.GetValueOrDefault(key) + 1; } if (was.TryGetValue(c, out var w))
                {
                    float step = _g.Life.Moved; if (step <= 0) continue; /* what the cars really drove since the last look: dt is already the length of the next frame, and after a slow one it made gentle braking look hard */ float a = (c.V - w.v) / step; if (a < -3.5f) { hard++; braked.Add(c); } if (a < -5.5f) { very++; if ((told.Add(c) || a < -12) && said.Count < 25) said.Add($"      {a:0.0} m/s2 at {c.V:0.0} m/s, {c.Kind} on {_c.Net.Edges.GetValueOrDefault(c.Edge)?.T.Kind} lane {c.Lane} crossing {c.Crossing}, {new Vector2(c.Pos.X, c.Pos.Z).DistanceTo(at.P):0} m away, t {t:0.0}; for {c.For} ({c.Why}) in {c.Room:0.0} m at {c.RoomV:0.0} m/s, turn {c.Turn:0.0}, wants {c.Want}, S {c.S:0} of {_c.Net.Edges.GetValueOrDefault(c.Edge)?.Length:0}, dt {step:0.000}"); } worst = Math.Min(worst, a);
                    if (!w.x && !c.Crossing && w.e == c.Edge) { float side = MathF.Abs(c.Lat - w.lat) / step; slide = Math.Max(slide, side); if (MathF.Abs(c.Lat - w.lat) > 0.5f) jumps++; }
                }
                was[c] = (c.V, c.Lat, c.Edge, c.Crossing);
            }
            for (int i = 0; i < here.Count; i++) for (int j = i + 1; j < here.Count; j++) { var (a, b) = (here[i], here[j]); if (MathF.Abs(a.Pos.Y - b.Pos.Y) < 2 && a.Pos.DistanceTo(b.Pos) < 1.7f) hits.Add((Math.Min(a.GetHashCode(), b.GetHashCode()), Math.Max(a.GetHashCode(), b.GetHashCode()))); }
            if (t > next && pics < 5) { next += 6; await Shot($"flow{spot}_{pics++}"); await Frame(); was.Clear(); }
        }
        foreach (var s in said) GD.Print(s); foreach (var (key, n) in slowOn.OrderByDescending(x => x.Value).Take(8)) GD.Print($"   {100f * n / Math.Max(1, all):0.0}% of all: slow on {key}"); GD.Print($"   {seen.Count} cars, {speeds / Math.Max(1, all) * 3.6f:0} km/h on average, {100f * standing / Math.Max(1, all):0}% of the time standing, {braked.Count} braked harder than 3.5 m/s2");
        Check("nobody brakes for no reason", very < Math.Max(3, all / 400) && worst > -14, $"{100f * hard / Math.Max(1, all):0.00}% of the time over 3.5 m/s2, {100f * very / Math.Max(1, all):0.00}% over 5.5, worst {worst:0.0}"); Check("nobody jumps sideways", jumps == 0, $"{jumps} jumps, fastest slide {slide:0.0} m/s"); Check("cars stay apart", hits.Count <= seen.Count / 100, $"{hits.Count} pairs");
    }
}