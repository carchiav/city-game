using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>Opens a saved city (--city file), changes a road now and then as a player does, and looks for cars that stand still for no visible reason: nobody in front of them, no light, no stop sign, nobody on foot. Goes to several places (--spots n).</summary>
public partial class Idle : Node3D
{
    Game _g; City _c; int _bad; SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    public override async void _Ready() { try { await All(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "NOBODY IDLE" : $"{_bad} PROBLEMS"); GetTree().Quit(); }
    async Task All()
    {
        string file = ShotRig.Arg("city"); Game.TestCity = () => SaveGame.Load(file); _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); _c = _g.City; while (_c.Current is { } m) _c.Answer(m, 0); _c.Paused = false; _g.HoldHour = float.Parse(ShotRig.Arg("hour", "8.5")); _c.Speed = 3;
        int spots = int.Parse(ShotRig.Arg("spots", "4")), first = int.Parse(ShotRig.Arg("first", "0")), every = int.Parse(ShotRig.Arg("edits", "4")); double secs = double.Parse(ShotRig.Arg("secs", "12")); var at = new List<Vector2>();
        // The places with the most traffic, some way apart.
        foreach (var e in _c.Net.Edges.Values.Where(e => !e.T.IsPath).OrderByDescending(e => (e.Cars[0] + e.Cars[1]) * Math.Min(1, e.Length / 60))) { var p = e.C.At(e.Length / 2); if (at.All(q => q.DistanceTo(p) > 330)) at.Add(p); }
        var stood = new Dictionary<Car, double>(); var told = new HashSet<Car>(); int seen = 0; double worst = 0; foreach (var p in at.Skip(first).Take(spots))
        {
            _g.Rig.Focus = new Vector3(p.X, _c.Hf.Sample(p.X, p.Y), p.Y); _g.Rig.Dist = 260; _g.Rig.Pitch = 1; _g.Rig.Yaw = 0.3f; _g.Rig.Jump(); stood.Clear(); double edit = 0;
            for (double t = 0; t < secs; t += GetProcessDeltaTime())
            {
                await Frame(); while (_c.Current is { } m) _c.Answer(m, 0); if (_c.Paused) _c.Paused = false; double dt = Math.Min(0.1, GetProcessDeltaTime()) * Life.Pace[2]; if (every > 0 && (edit += GetProcessDeltaTime()) > every) { edit = 0; _c.RoadsVersion++; }
                foreach (var v in _g.Life.Cars.ToArray())
                {
                    if (v.Gone || v.Crossing || v.Parking != 0 || v.Off || v.Line != null || v.V > 0.1f || !_c.Net.Edges.TryGetValue(v.Edge, out var e)) { stood.Remove(v); continue; }
                    var n = v.Way == 0 ? e.B : e.A; float line = e.Length - (v.Way == 0 ? e.CutB : e.CutA) - v.Nose; bool real = n.Legs.Length > 2 && line < 8 || v.I == v.T.Edges.Length - 1 && v.End > 0 && v.End - v.S < 12; // a real junction, or about to park
                    if (!real) foreach (var o in _g.Life.Cars) { if (o == v || o.Gone || o.Pos.DistanceTo(v.Pos) > 16 + o.Len / 2) continue; if ((o.Pos - v.Pos).Dot(v.Dir) > 0) { real = true; break; } } if (!real) foreach (var w in _g.Life.Walkers) if (w.Pos.DistanceTo(v.Pos) < 14 && (w.Pos - v.Pos).Dot(v.Dir) > 0) { real = true; break; }
                    if (real) { stood.Remove(v); continue; } double s = stood[v] = stood.GetValueOrDefault(v) + dt; if (s < 8) continue; worst = Math.Max(worst, s); if (told.Add(v) && seen++ < 8) GD.Print($"   {v.Kind} at {v.Pos.X:0},{v.Pos.Z:0} on {e.T.Kind} {e.Id}/{v.Way} s {v.S:0.0} of {e.Length:0}, {line:0.0} m to node {n.Id} ({n.Shape}, {n.Legs.Length} arms), lane {v.Lane} to {v.Want}, leg {v.I} of {v.T.Edges.Length}, end {v.End:0}, waited {v.Wait:0}: {_g.Life.WhyStands(v)}; next piece {(v.I + 1 < v.T.Edges.Length && _g.City.Net.Edges.TryGetValue(v.T.Edges[v.I + 1], out var nx) ? $"{nx.T.Kind} {nx.Id}, {nx.Length:0.0} m, cut {nx.CutA:0.0} {nx.CutB:0.0}, node at {n.P.X:0.0},{n.P.Y:0.0}, this one ends at {e.C.At(v.Way == 0 ? e.Length : 0)}, cut {e.CutA:0.0} {e.CutB:0.0}" : "none")}; on it: {string.Join(", ", _g.Life.Cars.Where(o => v.I + 1 < v.T.Edges.Length && o.Edge == v.T.Edges[v.I + 1] && o.Way == v.T.Dirs[v.I + 1] && o.S < 40).Select(o => $"{o.Kind} s {o.S:0} lane {o.Lane} parking {o.Parking} hold {o.Hold:0.0} off {o.Off} gone {o.Gone} v {o.V:0.0} wait {o.Wait:0}"))}");
                }
            }
        }
        GD.Print($"{(seen == 0 ? "ok  " : "BAD ")} nobody stands for nothing   {seen} cars stood over 8 s with nothing in front of them at {Math.Min(spots, at.Count)} places, {worst:0} s at most"); if (seen > 0) _bad++;
    }
}
