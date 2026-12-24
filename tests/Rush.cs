using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>
/// Rush hour: is the jam there the moment the player looks, and still there when they look away and come back?
/// --city file, --hour 17, --spots 4, --away 45 (street seconds), --preset 0..3.
/// </summary>
public partial class Rush : Node3D
{
    Game _g; City _c; int _bad; SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); static float Num(string k, string d) => float.Parse(ShotRig.Arg(k, d), System.Globalization.CultureInfo.InvariantCulture);
    void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    public override async void _Ready() { try { await All(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "RUSH HOUR GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }
    async Task All()
    {
        string file = ShotRig.Arg("city"), dir = ShotRig.Arg("out", ""); if (dir != "") { System.IO.Directory.CreateDirectory(dir); DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.NoFocus, true); DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1600, 900)); }
        Game.TestCity = () => SaveGame.Load(file); _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); _c = _g.City; while (_c.Current is { } m) _c.Answer(m, 0); Gfx.Set((GfxPreset)(int)Num("preset", "3")); _g.Hud.Visible = false; Life.Ask = true; float hour = Num("hour", "17"); double hold = Math.Floor(_c.Day); for (int i = 0; i < 40 && new DateTime(1, 1, 1).AddDays(0) is var _; i++) { _c.Day = hold + i; if (MathF.Abs(_c.Hour - hour) < 0.6f) { hold += i; break; } } object seen = null; float boost = Num("boost", "1"); void Boost() { if (boost == 1 || seen == (object)_c.Traffic) return; seen = _c.Traffic; foreach (var e in _c.Net.Edges.Values) { for (int k = 0; k < e.Why.Length; k++) e.Why[k] *= boost; e.Cars[0] *= boost; e.Cars[1] *= boost; } } Boost(); _c.Paused = false; _c.Speed = 1; _c.WarmUp(); await Pass(1);
        var l = new List<(RoadEdge e, int w, float cars)>(); foreach (var e in _c.Net.Edges.Values) if (!e.T.IsPath) for (int w = 0; w < (e.T.OneWay ? 1 : 2); w++) l.Add((e, w, e.Queue[w] * Junctions.Real)); GD.Print($"{_c.Name}: {_c.Population:N0} people, hour {_c.Hour:0.0}: {l.Count(x => x.e.Fill[x.w] > 1)} of {l.Count} directions over full, {l.Count(x => x.cars > 4)} with more than 4 cars waiting, {l.Sum(x => x.cars):0} cars in queues");
        var spots = new List<(RoadEdge e, int w, float cars)>(); foreach (var x in l.OrderByDescending(x => x.cars)) if (spots.All(y => y.e.C.At(0).DistanceTo(x.e.C.At(0)) > 500)) { spots.Add(x); if (spots.Count >= Num("spots", "4")) break; }
        int at = 0; foreach (var (e, w, _) in spots)
        {
            var end = (w == 0 ? e.B : e.A); var p = end.P.Lerp(e.C.At(e.Length / 2), 0.4f); Go(p); await Pass(0.7); var (a, av) = Count(p); float want = _g.Life.Wanted(p, 160).Sum(q => q.queue); await Shot($"{at} first look"); foreach (var q in _g.Life.Wanted(p, 160).Where(q => q.queue > 3).OrderByDescending(q => q.queue).Take(5)) GD.Print($"        {q.e.T.Kind} {q.e.Id}/{q.way} ({q.e.Length:0} m): {q.queue:0} should wait, {q.want:0} cars in all, {q.have} there; {_c.Traffic.CarTrips.GetValueOrDefault(q.e.Id)?.Count ?? 0} trips known, {_g.Life.WhyNot(q.e, q.way)}"); await Pass(25); var (b, bv) = Count(p); await Shot($"{at} later"); var before = Roads(p);
            Go(p + new Vector2(p.X > 4000 ? -3200 : 3200, 0)); await Pass(Num("away", "45")); Go(p); await Pass(0.7); var (d, dv) = Count(p); var after = Roads(p); await Shot($"{at} back"); string name = $"{e.T.Kind} {e.Id}/{w} at {end.P.X:0},{end.P.Y:0} (fill {e.Fill[w]:0.00}, queue {e.Queue[w] * Junctions.Real:0} cars)";
            Check(name, a >= Math.Min(want, 40) * 0.6f && (b < 6 || d >= b * 0.5f), $"equations {want:0} waiting; standing at once {a} of {av}, 25 s later {b} of {bv}, back after {Num("away", "45"):0} s {d} of {dv}"); foreach (var (k, n) in before.OrderByDescending(x => x.Value).Take(4)) GD.Print($"        road {k / 2}/{k % 2}: {n} stood, {after.GetValueOrDefault(k)} on return, fill {_c.Net.Edges[k / 2].Fill[k % 2]:0.00}"); at++;
        }
        async Task Pass(double secs) { double t = 0; while (t < secs) { await Frame(); while (_c.Current is { } m) _c.Answer(m, 0); if (_c.Paused) _c.Paused = false; if (MathF.Abs(_c.Hour - hour) > 0.9f) _c.Day = hold; Boost(); t += Math.Min(0.1, GetProcessDeltaTime()); } }
        void Go(Vector2 p) { _g.Rig.Focus = new Vector3(p.X, _c.Hf.Sample(p.X, p.Y), p.Y); _g.Rig.Dist = 260; _g.Rig.Pitch = 0.95f; _g.Rig.Yaw = 0.3f; _g.Rig.Jump(); }
        (int stand, int all) Count(Vector2 p) { int s = 0, n = 0; foreach (var v in _g.Life.Cars) if (v.Line == null && v.Parking == 0 && !v.Off && !v.Gone && new Vector2(v.Pos.X, v.Pos.Z).DistanceTo(p) < 160) { n++; if (v.V < 1.5f) s++; } return (s, n); }
        Dictionary<int, int> Roads(Vector2 p) { var r = new Dictionary<int, int>(); foreach (var v in _g.Life.Cars) if (v.Line == null && v.Parking == 0 && !v.Off && !v.Crossing && v.V < 1 && new Vector2(v.Pos.X, v.Pos.Z).DistanceTo(p) < 160) r[v.Edge * 2 + v.Way] = r.GetValueOrDefault(v.Edge * 2 + v.Way) + 1; return r; }
        async Task Shot(string n) { if (dir == "") return; await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(dir, n + ".png")); }
    }
}
