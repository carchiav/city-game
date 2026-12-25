using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>The busiest shallow ramp ends of a saved city (--city file, --spots n, --first n, --hour 17): how many cars get into the street, how long they wait, whether anybody touches a car or somebody on foot. --old 1: with a gap in all lanes at once, as before 4.3.</summary>
public partial class RampReal : Node3D
{
    Game _g; City _c; int _bad; SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    public override async void _Ready() { try { await All(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "REAL RAMPS DONE" : $"{_bad} PROBLEMS"); GetTree().Quit(); }
    async Task All()
    {
        string file = ShotRig.Arg("city"); Life.AllLanes = ShotRig.Arg("old", "0") == "1"; Game.TestCity = () => SaveGame.Load(file); _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); _c = _g.City; while (_c.Current is { } m) _c.Answer(m, 0); _c.Paused = false; _g.HoldHour = float.Parse(ShotRig.Arg("hour", "17")); _c.Speed = 1;
        var ends = _c.Net.Nodes.Values.Where(n => n.Shape == JunctionShape.Merge && n.Control == NodeControl.RightOnly && n.Legs.Any(l => l.E.T.IsRamp && l.CanArrive) && n.Legs.All(l => !l.E.T.Fast || l.E.T.IsRamp)).Select(n => (n, r: n.Legs.First(l => l.E.T.IsRamp && l.CanArrive))).OrderByDescending(x => x.r.E.Cars[x.r.Way]).ToList(); GD.Print($"{ends.Count} shallow ramp ends; {(Life.AllLanes ? "old rule" : "new rule")}"); int all = 0; float most = 0;
        foreach (var (n, r) in ends.Skip(int.Parse(ShotRig.Arg("first", "0"))).Take(int.Parse(ShotRig.Arg("spots", "4"))))
        {
            _g.Rig.Focus = new Vector3(n.P.X, _c.Hf.Sample(n.P.X, n.P.Y), n.P.Y); _g.Rig.Dist = 170; _g.Rig.Pitch = 1; _g.Rig.Yaw = 0.3f; _g.Rig.Jump(); var into = new HashSet<Car>(); var hit = new HashSet<(Car, object)>(); var feet = new HashSet<Walker>(); float wait = 0, hard = 0, secs = 0; double queue = 0; int frames = 0; var speed = new Dictionary<Car, float>();
            for (double t = 0; t < 14; t += GetProcessDeltaTime())
            {
                await Frame(); while (_c.Current is { } m) _c.Answer(m, 0); if (_c.Paused) _c.Paused = false; if (t < 3) continue; float dt = (float)Math.Min(0.1, GetProcessDeltaTime()) * Life.Pace[0]; secs += dt; frames++; int line = 0;
                foreach (var v in _g.Life.Cars) { if (v.Gone || v.Fade > 0) continue; bool near = v.Pos.DistanceSquaredTo(new Vector3(n.P.X, v.Pos.Y, n.P.Y)) < 2500; if (v.Edge == r.E.Id && v.Way == r.Way) { if (v.Crossing) into.Add(v); else if (near) wait = Math.Max(wait, v.Wait); if (!v.Crossing && v.V < 0.5f) line++; } if (!near) { speed.Remove(v); continue; } if (speed.TryGetValue(v, out float was) && v.Edge != r.E.Id && dt > 0.005f) hard = Math.Max(hard, (was - v.V) / dt); speed[v] = v.V; if (v.Crossing && v.Node == n && v.From == Array.IndexOf(n.Legs, r)) { foreach (var o in _g.Life.Cars) if (o != v && !o.Gone && o.Fade <= 0 && Near(v, o.Pos, 4.2f, 1.6f)) hit.Add((v, o)); foreach (var w in _g.Life.Walkers) if (v.V > 0.5f && Near(v, w.Pos, v.Len * 0.5f, 1.1f)) hit.Add((v, w)); } }
                foreach (var w in _g.Life.Walkers) if (Life.Over(w) is { } x && x.node == n.Id) feet.Add(w); queue += line;
            }
            all += into.Count; most = Math.Max(most, wait); GD.Print($"   ({n.P.X:0},{n.P.Y:0}) into {n.Legs.First(l => !l.E.T.IsRamp).E.T.Kind}: {into.Count} cars in {secs:0} s, longest wait {wait:0} s, {queue / Math.Max(1, frames):0.0} standing on the ramp, hardest braking on the street {hard:0.0}, {feet.Count} people crossed, touches {hit.Count}; routes {r.E.Cars[r.Way]:0} a day"); if (hit.Count > 0) _bad++;
        }
        GD.Print($"TOTAL {all} cars, longest wait {most:0} s");
    }
    static bool Near(Car v, Vector3 p, float along, float side) { var d = p - v.Pos; return MathF.Abs(d.Y) < 3 && MathF.Abs(d.X * v.Dir.X + d.Z * v.Dir.Z) < along && MathF.Abs(d.X * v.Dir.Z - d.Z * v.Dir.X) < side; }
}