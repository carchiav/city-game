using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>Lists every highway junction and ramp of a saved city, says what looks wrong about it, and takes pictures. --city file --out folder [--at x,z --dist m]</summary>
public partial class Knots : Node3D
{
    Game _g; City _c; string _dir; SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    async Task Shot(string n, Vector2 at, float dist, float pitch = 1.1f, float yaw = 0) { if (_dir == "" || DisplayServer.GetName() == "headless") return; _g.Rig.Focus = new Vector3(at.X, _c.Hf.Sample(at.X, at.Y), at.Y); _g.Rig.Dist = dist; _g.Rig.Pitch = pitch; _g.Rig.Yaw = yaw; _g.Rig.Jump(); for (int i = 0; i < 45; i++) await Frame(); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(_dir, n + ".png")); }
    public override async void _Ready() { try { await All(); } catch (Exception e) { GD.Print("BAD  stopped: " + e); } GetTree().Quit(); }
    async Task All()
    {
        _dir = ShotRig.Arg("out", ""); if (_dir != "") System.IO.Directory.CreateDirectory(_dir); if (DisplayServer.GetName() != "headless") { DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.NoFocus, true); DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1600, 900)); }
        string file = ShotRig.Arg("city"); Game.TestCity = () => SaveGame.Load(file); _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); _c = _g.City; while (_c.Current is { } m) _c.Answer(m, 0); _g.HoldHour = 13; _c.Paused = true; _g.Hud.Visible = false;
        GD.Print($"{_c.Name}: {_c.Population:N0} people, {_c.Net.Edges.Count} roads");
        if (ShotRig.Arg("at") is { Length: > 0 } spot) { var q = spot.Split(',').Select(float.Parse).ToArray(); float d = float.Parse(ShotRig.Arg("dist", "120")); await Shot("spot above", new(q[0], q[1]), d, 1.45f); await Shot("spot", new(q[0], q[1]), d, 0.7f, float.Parse(ShotRig.Arg("yaw", "0.5"))); return; }
        var fast = _c.Net.Edges.Values.Where(e => e.T.Fast).OrderByDescending(e => e.Id).ToList();
        foreach (var e in fast) GD.Print($"{e.T.Kind} {e.Id}: {(e.C.IsArc ? $"R{e.C.R:0} {e.C.Sweep * 57.3f:0}" : "line")} {e.Length:0} m, {e.A.Id}({e.A.P.X:0},{e.A.P.Y:0},{e.A.Y:0.0} legs {e.A.Edges.Count}) to {e.B.Id}({e.B.P.X:0},{e.B.P.Y:0},{e.B.Y:0.0} legs {e.B.Edges.Count}){(e.Merge(0) ? " lane>" : "")}{(e.Merge(1) ? " lane<" : "")}, steepest {Enumerable.Range(1, (int)(e.Length / 4)).Select(i => MathF.Abs(e.HeightAt(i * 4) - e.HeightAt(i * 4 - 4)) / 4).DefaultIfEmpty(0).Max():0.00}");
        // What is wrong with each junction.
        foreach (var n in _c.Net.Nodes.Values.Where(n => n.Edges.Any(e => e.T.Fast)).OrderByDescending(n => n.Id))
        {
            var bad = new List<string>(); foreach (var r in n.Edges.Where(e => e.T.Kind == RoadKind.Ramp)) { bool at = MergeLane.At(n, r, out bool joins, out _, out _, out bool right); if (n.Edges.Any(e => e.T.TakesMergeLane) && n.Edges.Count > 2 && !at) bad.Add($"ramp {r.Id} does not run along the highway"); if (at && MergeLane.Tie(n, r) is { } tie) { var end = joins ? r.C.B : r.C.A; var d = joins ? r.C.Dir(r.Length) : r.C.Dir(0); if (end.DistanceTo(tie.At) > 0.4f) bad.Add($"ramp {r.Id} starts {end.DistanceTo(tie.At):0.0} m off the outer lane"); if (d.Dot(tie.Dir) < 0.998f) bad.Add($"ramp {r.Id} at {MathF.Acos(Math.Clamp(d.Dot(tie.Dir), -1, 1)) * 57.3f:0} degrees"); if (!right) bad.Add($"ramp {r.Id} on the left"); if (right && MergeLane.Length(n, r) < 1) bad.Add($"ramp {r.Id} without a merge lane"); } }
            if (n.Edges.Count == 2) { var (a, b) = (n.Edges[0], n.Edges[1]); var da = a.A == n ? a.C.Dir(0) : -a.C.Dir(a.Length); var db = b.A == n ? b.C.Dir(0) : -b.C.Dir(b.Length); float kink = MathF.Acos(Math.Clamp(-da.Dot(db), -1, 1)) * 57.3f; if (kink > 1.5f) bad.Add($"a kink of {kink:0} degrees between {a.T.Kind} and {b.T.Kind}"); if (a.T != b.T) bad.Add($"{a.T.Kind} turns into {b.T.Kind}"); } if (n.Edges.Count == 1 && !n.Outside) bad.Add($"{n.Edges[0].T.Kind} ends in nothing");
            if (bad.Count > 0) GD.Print($"   node {n.Id} at {n.P.X:0},{n.P.Y:0} y {n.Y:0.0} ({string.Join(" ", n.Edges.Select(e => e.T.Kind))}): {string.Join("; ", bad)}");
        }
        var newest = fast.Where(e => e.T.Kind == RoadKind.Ramp).Take(12).ToList(); if (newest.Count == 0) return; var mid = newest.Select(e => e.C.At(e.Length / 2)).Aggregate(Vector2.Zero, (a, b) => a + b) / newest.Count; await Shot("knot above", mid, 700, 1.45f); await Shot("knot near", mid, 380, 1.45f); await Shot("knot", mid, 420, 0.75f, 0.6f);
    }
}
