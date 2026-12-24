using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>Opens a saved city (--city file) and looks at its busiest roads with a median (--spots, --secs each) for vehicles that drive over the median, and tells what they were doing.</summary>
public partial class Medians : Node3D
{
    Game _g; City _c; int _bad; SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    static Vector2 F(Vector3 v) => new(v.X, v.Z);
    public override async void _Ready() { try { await All(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "MEDIANS GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }
    /// <summary>Metres that a point lies inside the raised median of this road, or below zero.</summary>
    static float Inside(RoadEdge e, Vector2 p, float half)
    {
        float s = e.C.Closest(p, out _); bool endA = s < e.CutA, endB = s > e.Length - e.CutB; if (endA || endB) { var n = endA ? e.A : e.B; int leg = Array.FindIndex(n.Legs, l => l.E == e && l.AtStart == endA); bool on = n.Control == NodeControl.RightOnly && (leg == n.MainA || leg == n.MainB); if (!on || s <= 0.05f || s >= e.Length - 0.05f) return -9; } if (TramTurn.Open(e, s, 0.5f)) return -9; return e.T.MedianHalf + half - MathF.Abs((p - e.C.At(s)).Dot(e.C.Right(s)));
    }
    async Task All()
    {
        string file = ShotRig.Arg("city"); Game.TestCity = () => SaveGame.Load(file); _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); _c = _g.City; while (_c.Current is { } m) _c.Answer(m, 0); _c.Paused = false; _g.Hud.Visible = false; _g.HoldHour = float.Parse(ShotRig.Arg("hour", "17.5")); _c.Speed = int.Parse(ShotRig.Arg("speed", "2"));
        int spots = int.Parse(ShotRig.Arg("spots", "4")), skip = int.Parse(ShotRig.Arg("skip", "0")); double secs = double.Parse(ShotRig.Arg("secs", "11")); var at = new List<Vector2>(); foreach (var e in _c.Net.Edges.Values.Where(e => e.T.Divided && !e.T.Fast).OrderByDescending(e => e.TotalCars)) { var p = F(e.Pos(e.Length)); if (at.All(q => q.DistanceTo(p) > 260)) at.Add(p); if (at.Count >= spots + skip) break; }
        var seen = new HashSet<Car>(); var over = new Dictionary<Car, (float deep, string what, string line)>(); foreach (var p in at.Skip(skip))
        {
            _g.Rig.Focus = new Vector3(p.X, _c.Hf.Sample(p.X, p.Y), p.Y); _g.Rig.Dist = 170; _g.Rig.Pitch = 0.9f; _g.Rig.Jump(); for (double t = 0; t < secs; t += GetProcessDeltaTime())
            {
                await Frame(); while (_c.Current is { } m) _c.Answer(m, 0); if (_c.Paused) _c.Paused = false; foreach (var v in _g.Life.Cars)
                {
                    if (v.Line is { Kind: TransitKind.Streetcar } || v.Fade > 0) continue; seen.Add(v); if (!_c.Net.Edges.TryGetValue(v.Edge, out var e)) continue; IEnumerable<RoadEdge> near = v.Crossing && v.Node != null ? v.Node.Legs.Select(l => l.E).Append(e) : new[] { e };
                    float half = VehicleRenderer.Info(v.Kind).Width * 0.5f, deep = -9; RoadEdge on = null; foreach (var r in near) if (r.T.Divided) foreach (float k in new[] { -0.45f, -0.2f, 0, 0.2f, 0.45f }) { float d = Inside(r, F(v.Pos + v.Dir * (v.Len * k)), half); if (d > deep) { deep = d; on = r; } }
                    if (deep < 0.35f || over.TryGetValue(v, out var o) && o.deep >= deep) continue; var n = v.Node; string what = v.Parking != 0 ? $"parking {v.Parking}" : v.Crossing ? $"in a {n?.Shape} {n?.Control}, turn {(v.Turn < -3 ? "back" : v.Turn < -0.6f ? "left" : v.Turn > 0.6f ? "right" : "straight")}" : "on the road";
                    float s = on.C.Closest(F(v.Pos), out _); over[v] = (deep, over.TryGetValue(v, out o) ? o.what : what, $"{v.Kind} {deep:0.0} m in, at {v.Pos.X:0},{v.Pos.Z:0} on {on.Name} {on.Id} {on.T.Kind} s {s:0.0} of {on.Length:0} (ends {on.CutA:0.0} {on.CutB:0.0}), from {e.Id} {e.T.Kind} way {v.Way} lane {v.Lane} to lane {v.NextLane} on {(v.I + 1 < v.T.Edges.Length ? v.T.Edges[v.I + 1] : 0)} {_c.Net.Edges.GetValueOrDefault(v.I + 1 < v.T.Edges.Length ? v.T.Edges[v.I + 1] : 0)?.T.Kind}, lat {v.Lat:0.0} turn {v.Turn:0.0} gave {v.Gave} urgent {v.Urgent} now {what}; leg {v.I} of {string.Join(" ", v.T.Edges.Zip(v.T.Dirs, (q, d) => q + "/" + d))} {v.T.Mode} sided {v.T.Sided}");
                }
            }
        }
        foreach (var g in over.Values.GroupBy(x => x.what).OrderByDescending(g => g.Count())) { GD.Print($"   {g.Count(),4}  {g.Key}, deepest {g.Max(x => x.deep):0.0} m"); foreach (var x in g.OrderByDescending(x => x.deep).Take(5)) GD.Print("         " + x.line); } Check("nobody drives over a median", over.Count == 0, $"{over.Count} of {seen.Count} vehicles at {at.Count - skip} places");
    }
}