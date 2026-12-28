using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>Pictures of what is new in 7, in a saved city: arrows at junctions without a left road, a merge lane before and after it runs to the next ramp, the panel of a busy road, station numbers and jam icons. --city file --out folder --part arrows,merge,road,map,icons (with a window)</summary>
public partial class SevenLook : Node3D
{
    Game _g; City _c; string _dir; SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    async Task Shot(string n, Vector2 at, float dist, float pitch, float yaw, float secs = 2.5f) { _g.Rig.Focus = new Vector3(at.X, _c.Hf.Sample(at.X, at.Y), at.Y); _g.Rig.Dist = dist; _g.Rig.Pitch = pitch; _g.Rig.Yaw = yaw; _g.Rig.Jump(); ulong t0 = Time.GetTicksMsec(); while (Time.GetTicksMsec() - t0 < secs * 1000 || _g.Blds.Waiting > 0 && Time.GetTicksMsec() - t0 < 9000) { while (_c.Current is { } m) _c.Answer(m, 0); await Frame(); } await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(_dir, n + ".png")); GD.Print($"picture {n} at {at.X:0},{at.Y:0}"); }
    public override async void _Ready() { try { await Run(); } catch (Exception e) { GD.Print("BAD  stopped: " + e); } GetTree().Quit(); }
    async Task Run()
    {
        _dir = ShotRig.Arg("out"); System.IO.Directory.CreateDirectory(_dir); string file = ShotRig.Arg("city"), part = ShotRig.Arg("part", "arrows,merge,road,map,icons"); Game.TestCity = () => SaveGame.Load(file); _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); _c = _g.City; _c.SetHour(17); _g.HoldHour = 17; _c.TrafficNow(); for (int i = 0; i < 20; i++) await Frame(); _c.Speed = 1;
        if (part.Contains("arrows"))
        {
            _g.Hud.Visible = false; int k = 0; foreach (var n in _c.Net.Nodes.Values.Where(n => n.Legs.Length == 3 && n.Shape == JunctionShape.Junction).OrderBy(n => n.Id)) { int i = Array.FindIndex(n.Legs, l => l.CanArrive && !l.E.T.Fast && !l.E.AnyBridge && l.E.T.Lanes(l.Way) >= 2 && l.E.Length > 60 && !Junctions.Ring(l.E)); if (i < 0) continue; bool left = false, right = false; for (int j = 0; j < 3; j++) if (j != i && n.Legs[j].CanLeave && n.MayCross(i, j)) { int t = LaneRules.Turn(n, i, j); left |= t < 0; right |= t > 0; } if (left || !right) continue; var e = n.Legs[i].E; GD.Print($"arrows {k}: node {n.Id} control {n.Control}, own {n.Own != null}, linked {n.Linked(i)}, mask {Convert.ToString(LaneRules.Arrows(e, n.Legs[i].Way), 8)} " + string.Join("; ", LaneRules.Of(n, i).Select(x => x.ToString())) + " turns " + string.Join(",", Enumerable.Range(0, 3).Select(j => j == i ? "self" : $"{n.Legs[j].E.Id}:{LaneRules.Turn(n, i, j)} {n.Legs[j].CanLeave} {n.MayCross(i, j)} {n.May(i, j)}"))); var far = e.C.At(e.A == n ? 30 : e.Length - 30); var d = (n.P - far).Normalized(); await Shot($"arrows {k}", (n.P + far) / 2, 42, 0.95f, MathF.Atan2(-d.X, -d.Y)); if (++k == 3) break; }
        }
        if (part.Contains("merge"))
        {
            _g.Hud.Visible = false; foreach (var e in _c.Net.Edges.Values.Where(e => e.T.Fast && e.T.Kind != RoadKind.Ramp && !e.AnyBridge && e.Length is > 250 and < 700).OrderBy(e => e.Id).ToList()) { int way = 0; var g = MergeLane.GapOf(e, way); if (g.On == null || g.Exit == null || g.Len is < 250 or > 800) continue; var q = _c.LaneBetween(e, way, out string no); if (no != null || q.whole) continue; GD.Print($"stretch of {g.Len:0} m, edge {e.Id}"); var at = (g.P.P + g.Q.P) / 2; var d = e.C.At(e.Length / 2 + 5) - e.C.At(e.Length / 2 - 5); float yaw = MathF.Atan2(-d.X, -d.Y) + 0.5f; await Shot("merge before", at, e.Length * 0.6f, 0.8f, yaw, 3); no = _c.SetReach(e, way, true); GD.Print("lane to next ramp: " + (no ?? "done")); await Shot("merge after", at, e.Length * 0.6f, 0.8f, yaw, 3); break; }
        }
        if (part.Contains("rush"))
        {
            _g.Hud.Visible = false; bool Fits(RoadEdge e) => e.T.Wider != null && e.T.Parking > 0 && !e.T.OneWay && !e.AnyBridge && !e.Flex; var road = _c.Net.Edges.Values.Where(e => Fits(e) && e.Length is > 110 and < 260).OrderByDescending(e => _c.KerbUse(e) * City.KerbBays(e) / e.Length + Math.Min(1, e.TotalCars / 9000) * 0.1f).First(); var mid = road.C.At(road.Length / 2); var d = (road.C.At(road.Length / 2 + 5) - road.C.At(road.Length / 2 - 5)).Normalized(); GD.Print($"rush lane on {road.Name}, {road.T.Name}");
            foreach (var m in _c.Net.Edges.Values.Where(e => Fits(e) && e.Name == road.Name && e.C.At(e.Length / 2).DistanceTo(mid) < 700).Select(e => e.C.At(e.Length / 2)).ToList()) if (_c.Net.Nearest(m, 1.5f, out _) is { } e) _c.SetExtra(e, RoadOpt.RushLane, true, out _); _c.TrafficNow();
            foreach (var (hour, name) in new[] { (12.5f, "noon"), (17.2f, "rush"), (22f, "night") }) { _c.SetHour(hour); _g.HoldHour = hour; await Shot("rush lane " + name, mid, 75, 0.95f, MathF.Atan2(-d.X, -d.Y) + 0.25f, 14); } _c.SetHour(17); _g.HoldHour = 17;
        }
        if (part.Contains("homes"))
        {
            _g.Hud.Visible = false; _c.SetHour(15); _g.HoldHour = 15; var low = _c.Buildings.Values.Where(b => b.IsHome && b.Zone == Zone.ResLow && b.Center.Y > 900).ToList(); var spots = low.GroupBy(b => ((int)(b.Center.X / 120), (int)(b.Center.Y / 120))).Where(g => g.Count() >= 9).Select(g => (at: g.Aggregate(Vector2.Zero, (a, b) => a + b.Center) / g.Count(), wealth: g.Average(b => b.Wealth))).OrderBy(g => g.wealth).ToList();
            GD.Print($"poorest {spots[0].wealth:0.00}, richest {spots[^1].wealth:0.00}, {spots.Count} spots"); await Shot("street poor", spots[0].at, 62, 0.62f, 0.5f, 6); await Shot("street rich", spots[^1].at, 62, 0.62f, 0.5f, 6);
        }
        if (part.Contains("unique"))
        {
            _g.Hud.Visible = false; _c.Free = true; _c.SetHour(15); _g.HoldHour = 15; int n = 0; foreach (var look in new[] { Look.UqDonut, Look.UqPainted, Look.UqTwist, Look.UqTerraces }) { var d = Special.Of(look); Building b = null; string no = ""; foreach (var e in _c.Net.Edges.Values.Where(e => e.T.HasWalk && !e.AnyBridge && e.Length > d.W * 8 + 20 && !e.T.Fast).OrderBy(e => (e.Id * 7919) % 10007)) { var at = e.C.At(e.Length / 2); var t = (e.C.At(e.Length / 2 + 2) - e.C.At(e.Length / 2 - 2)).Normalized(); foreach (int s in new[] { 1, -1 }) { var o = new Vector2(-t.Y, t.X) * s; var mid = at + o * (e.T.Half + d.D * 4 + 0.1f); if (_c.Buildings.Values.Any(q => q.Center.DistanceTo(mid) < (d.W + d.D) * 4 + 14)) continue; b = _c.PlaceFree(look, 4, 2, 7, mid, MathF.Atan2(-o.Y, -o.X), d.W, d.D, true); if (b != null) { await Shot($"unique {n++}", b.Center, 40 + d.Height * 1.3f + d.W * 6, 0.45f, MathF.Atan2(-o.X, -o.Y) + MathF.PI + 0.5f, 5); break; } } if (b != null) break; } GD.Print($"{d.Name}: {b != null}"); }
        }
        _g.Hud.Visible = true;
        if (part.Contains("road")) { var e = _c.Net.Edges.Values.Where(e => !e.T.Fast && e.Length > 70 && e.T.Kind != RoadKind.Ramp).OrderByDescending(e => e.Queue[0] + e.Queue[1]).First(); GD.Print($"busiest {e.Name}: {_c.LoadOf(e)}"); _g.Select(null, e); await Shot("road panel", e.C.At(e.Length / 2), 170, 0.8f, 0.6f, 4); _g.Select(null, null); }
        if (part.Contains("icons")) await Shot("jam icons", _c.Buildings.Values.Aggregate(Vector2.Zero, (a, b) => a + b.FrontMid) / _c.Buildings.Count, 2600, 0.9f, 0, 4);
        if (part.Contains("map")) { var s = _c.Buildings.Values.Where(b => b.Civic?.Stop == RoadKind.Subway).OrderBy(b => b.Id).FirstOrDefault(); var at = s?.Center ?? _c.Buildings.Values.First().Center; _g.Map.On = true; _g.Map.Traffic = false; _g.Map.Transit = true; await Shot("metro", at, 900, 1.4f, 0, 4); }
    }
}