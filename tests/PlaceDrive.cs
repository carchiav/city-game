using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>How well cars get through one place. --city file --at x,z --hour 17 --boost 1.5 --secs 40 --reach 170: how fast they are, how many stand and for how long, by road; with a window and --out folder also pictures (--name word, --dist m, --pitch, --yaw).</summary>
public partial class PlaceDrive : Node3D
{
    SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); static float Num(string k, string d) => float.Parse(ShotRig.Arg(k, d), System.Globalization.CultureInfo.InvariantCulture);
    public override async void _Ready() { try { await Go(); } catch (Exception e) { GD.Print("BAD  stopped: " + e); } GetTree().Quit(); }
    async Task Go()
    {
        string file = ShotRig.Arg("city"), dir = ShotRig.Arg("out", ""); if (dir != "") { System.IO.Directory.CreateDirectory(dir); DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.NoFocus, true); DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1600, 900)); }
        Game.TestCity = () => SaveGame.Load(file); var g = new Game(); AddChild(g); while (g.Life == null || g.Busy) await Frame(); var c = g.City; while (c.Current is { } m) c.Answer(m, 0); c.Free = true; g.Hud.Visible = false; float hour = Num("hour", "17"), boost = Num("boost", "1.5"), reach = Num("reach", "170"); var at = ShotRig.Arg("at").Split(',').Select(q => float.Parse(q, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); var spot = new Vector2(at[0], at[1]);
        object seen = null; void Boost() { if (seen == (object)c.Traffic) return; seen = c.Traffic; foreach (var e in c.Net.Edges.Values) { for (int k = 0; k < e.Why.Length; k++) e.Why[k] *= boost; e.Cars[0] *= boost; e.Cars[1] *= boost; } }
        c.SetHour(hour); g.Rig.Focus = new Vector3(spot.X, c.Hf.Sample(spot.X, spot.Y), spot.Y); g.Rig.Dist = Num("dist", "230"); g.Rig.Pitch = Num("pitch", "0.95"); g.Rig.Yaw = Num("yaw", "0"); g.Rig.Jump(); c.Paused = false; c.Speed = 1; for (int i = 0; i < 4000 && !c.Counted; i++) await Frame(); Boost(); c.WarmUp();
        // --sums 1: only what the equations say, which is the same every time: the lines at the end of each road at the busy hours.
        if (ShotRig.Arg("sums") == "1")
        {
            foreach (float h in new[] { 8f, 12f, 17f })
            {
                c.SetHour(h); c.WarmUp(); float all0 = 0, came = 0; var text = new List<(float q, string s)>(); foreach (var e in c.Net.EdgesIn(new Rect2(spot, Vector2.Zero).Grow(reach))) for (int w = 0; w < 2; w++) { if (e.CarLanes(w) <= 0) continue; float q = e.Queue[w] * Junctions.Real, can = e.Now.Can[w], comes = c.Reaches(e, w) * Junctions.Real, wants = Junctions.Flow(e, w, h) * Junctions.Real; all0 += q; came += comes; text.Add((q, $"      {e.T.Kind} {e.Name} {e.Id} way {w} {e.Length:0} m: {q:0} wait, {comes:0} of {wants:0} vehicles an hour get there, room for {can * Junctions.Real:0}, {c.LoadOf(e).Times:0.0} times as long as when empty")); }
                GD.Print($"SUMS ({spot.X:0}, {spot.Y:0}) at {h:0}:00: {all0:0} vehicles wait in lines"); foreach (var (_, s) in text.OrderByDescending(x => x.q).Take(6)) GD.Print(s);
            }
            return;
        }
        async Task Pass(double secs, Action<float> look) { double t = 0; while (t < secs) { await Frame(); while (c.Current is { } m) c.Answer(m, 0); if (c.Paused) c.Paused = false; if (MathF.Abs(c.Hour - hour) > 0.6f) c.SetHour(hour); Boost(); float d = (float)Math.Min(0.1, GetProcessDeltaTime()); t += d; look?.Invoke(d); } }
        await Pass(Num("warm", "25"), null); async Task Pic(string n) { if (dir == "") return; for (int i = 0; i < 6; i++) await Frame(); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(dir, $"{ShotRig.Arg("name", "place")} {n}.png")); } await Pic("a");
        var all = new HashSet<Car>(); var still = new Dictionary<Car, float>(); var longest = new Dictionary<Car, float>(); var road = new Dictionary<string, (float t, float v, float stand)>(); var why = new Dictionary<string, float>(); var lanes = new Dictionary<(int e, int w, int l), float>(); var inside = new HashSet<Car>(); int through = 0; float time = 0, way = 0, stand = 0; int most = 0, line = 0; await Pass(Num("secs", "40"), d =>
        {
            int now = 0, waits = 0; var here = new HashSet<Car>(); foreach (var a in g.Life.Cars) { if (a.Line != null || a.Off || new Vector2(a.Pos.X, a.Pos.Z).DistanceTo(spot) > reach) continue; now++; all.Add(a); here.Add(a); time += d; way += a.V * d; bool s = a.V < 0.3f; if (s) { var ln = (a.Edge, (int)a.Way, a.Lane); lanes[ln] = lanes.GetValueOrDefault(ln) + d; string y = $"{(c.Net.Edges.TryGetValue(a.Edge, out var on) ? $"{on.T.Kind} {on.Name} way {a.Way}" : "?")}, {a.Why}"; why[y] = why.GetValueOrDefault(y) + d; waits++; stand += d; float w = still[a] = still.GetValueOrDefault(a) + d; if (w > longest.GetValueOrDefault(a)) longest[a] = w; } else still[a] = 0; if (c.Net.Edges.TryGetValue(a.Edge, out var e)) { string k = $"{e.T.Kind} {e.Name}"; var q = road.GetValueOrDefault(k); road[k] = (q.t + d, q.v + a.V * d, q.stand + (s ? d : 0)); } } through += inside.Count(a => !here.Contains(a)); inside = here; most = Math.Max(most, now); line = Math.Max(line, waits);
        });
        GD.Print($"PLACE {spot} at {hour:0}:00 with {boost:0.0} times the traffic: {all.Count} cars, {through} left the place, {most} at once, {way / Math.Max(1, time) * 3.6f:0} km/h on the average, {stand / Math.Max(1, time) * 100:0} % of the time standing, up to {line} at once; {longest.Count(x => x.Value > 20)} waited over 20 s in one go, the longest {longest.Values.DefaultIfEmpty(0).Max():0} s"); foreach (var (k, q) in road.OrderByDescending(x => x.Value.t).Take(9)) GD.Print($"   {k}: {q.v / q.t * 3.6f:0} km/h, {q.stand / q.t * 100:0} % standing, {q.t / Num("secs", "40"):0.0} cars there"); foreach (var n in c.Net.Nodes.Values.Where(n => n.P.DistanceTo(spot) < reach * 0.7f && n.Legs.Length > 2 && n.Control == NodeControl.Signals)) { GD.Print($"   lights at {n.P.Round()}: round {n.Cycle:0} s"); for (int i = 0; i < n.Legs.Length; i++) { var l = n.Legs[i]; if (!l.CanArrive) continue; float len = SignalPhase.GreenFor(n, i), red = SignalPhase.UntilGreen(n, i); string To() => string.Join(", ", Enumerable.Range(0, n.Legs.Length).Where(j => n.Legs[j].CanLeave && n.MayCross(i, j)).Select(j => $"{n.Legs[j].E.T.Kind} {n.Legs[j].E.Name} from lanes {Convert.ToString(LaneRules.LanesTo(n, i, j), 2)}")); GD.Print($"      {l.E.T.Kind} {l.E.Name} {l.E.Id} at {l.Angle * 57.3f:0}: green {len:0} s, next in {red:0}, {(SignalPhase.Split(n, SignalPhase.Group(n, i)) ? "takes turns" : "together")}, {Junctions.Flow(l.E, l.Way, hour):0} vehicles an hour; {To()}; standing by lane {string.Join(" ", lanes.Where(x => x.Key.e == l.E.Id && x.Key.w == l.Way).OrderBy(x => x.Key.l).Select(x => $"{x.Key.l}:{x.Value / Num("secs", "40"):0.0}"))}"); } } foreach (var (k, q) in why.OrderByDescending(x => x.Value).Take(7)) GD.Print($"   waits {q:0} s: {k}"); await Pic("b");
    }
}