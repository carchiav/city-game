using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>
/// Cars that disappear in sight: how many, for which reason, and how many of them because of somebody at a driveway. --city file --spot n (busy streets with many lots, the busiest first) or --at x,z, --hour 17,
/// --secs 300 seconds of driving, --as 7.1|291|now (how cars get into and out of lots), --why 1 describes each, --list 1 only names the places.
/// </summary>
public partial class Despawns : Node3D
{
    SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); static float Num(string k, string d) => float.Parse(ShotRig.Arg(k, d), System.Globalization.CultureInfo.InvariantCulture); static Vector2 Flat(Vector3 p) => new(p.X, p.Z);
    public override async void _Ready() { if (ShotRig.Arg("was") == "7.2") { RushLane.OldOut = Life.OldYield = true; } /* --was 7.2: cars at driveways and behind junctions as they were then */  try { await All(); } catch (Exception e) { GD.Print("BAD  stopped: " + e); } GetTree().Quit(); }
    async Task All()
    {
        string file = ShotRig.Arg("city"), how = ShotRig.Arg("as", "now"); bool why = ShotRig.Arg("why") == "1"; Life.OldSides = Life.OldSwing = how == "7.1"; Life.OldExit = how != "now"; float hour = Num("hour", "17"); Game.TestCity = () => { var c = SaveGame.Load(file); c.SetHour(hour); return c; }; var g = new Game(); AddChild(g); while (g.Life == null || g.Busy) await Frame(); var c = g.City; while (c.Current is { } m0) c.Answer(m0, 0); g.Hud.Visible = false; Engine.TimeScale = 3; c.Speed = 1;
        Vector2 at; if (ShotRig.Arg("at") is var given && given != "") { var q = given.Split(','); at = new(float.Parse(q[0], System.Globalization.CultureInfo.InvariantCulture), float.Parse(q[1], System.Globalization.CultureInfo.InvariantCulture)); }
        else
        {
            var cells = new Dictionary<(int, int), (float w, Vector2 p, RoadEdge e)>(); foreach (var b in c.Buildings.Values) if (b.State == BuildState.Active && b.Edge is { } e && !e.T.OneWay && !e.T.Divided && City.OwnBays(b) > 2) { var k = ((int)(b.Center.X / 150), (int)(b.Center.Y / 150)); var o = cells.GetValueOrDefault(k); float w = City.OwnBays(b) * MathF.Sqrt(e.TotalCars + 1); cells[k] = (o.w + w, o.e == null || e.TotalCars > o.e.TotalCars ? b.Center : o.p, o.e == null || e.TotalCars > o.e.TotalCars ? e : o.e); }
            var best = new List<(Vector2 p, RoadEdge e)>(); foreach (var q in cells.Values.OrderByDescending(q => q.w)) if (best.All(o => o.p.DistanceTo(q.p) > 700)) { best.Add((q.p, q.e)); if (best.Count >= 12) break; }
            if (ShotRig.Arg("list") == "1") { for (int i = 0; i < best.Count; i++) GD.Print($"  {i}: {best[i].e.T.Kind} {best[i].e.Name} at {best[i].p.Round()}, {Junctions.Daily(best[i].e.TotalCars):N0} vehicles a day"); return; } at = best[Math.Min(best.Count - 1, (int)Num("spot", "0"))].p;
        }
        g.Rig.Focus = new Vector3(at.X, c.Hf.Sample(at.X, at.Y), at.Y); g.Rig.Dist = Num("dist", "260"); g.Rig.Pitch = 1; g.Rig.Jump(); for (int i = 0; i < 6000 && !c.Counted; i++) { c.Paused = false; await Frame(); } var cam = GetViewport().GetCamera3D();
        double t = 0, warm = Num("warm", "60"), secs = warm + Num("secs", "300"), across = 0, longest = 0; var seen = new HashSet<Car>(); var reasons = new Dictionary<string, (int n, int drive)>(); var stood = new Dictionary<Car, double>(); var was = new Dictionary<Car, int>(); var told = new Dictionary<Car, string>(); var began = new Dictionary<Car, (double t, List<(Car c, Vector2 d, float v)> l)>(); static Vector2 Rel(Car a, Car b) { var d = Flat(b.Pos) - Flat(a.Pos); var f = Flat(a.Dir).Normalized(); return new(d.Dot(f), d.Dot(new Vector2(-f.Y, f.X))); } int outLeft = 0, outRight = 0, into = 0, all = 0, drive = 0, frames = 0; double cars = 0, still = 0; int jam = 0;
        while (t < secs)
        {
            await Frame(); while (c.Current is { } m) c.Answer(m, 0); c.Paused = false; if (MathF.Abs(c.Hour - hour) > 0.7f) c.SetHour(hour); double dt = Life.StepOf(c, (float)GetProcessDeltaTime()); t += dt; if (t < warm) { foreach (var v in g.Life.Cars) { if (v.Fade > 0) seen.Add(v); was[v] = v.Parking; } continue; } frames++;
            foreach (var v in g.Life.Cars)
            {
                if (v.Line != null || !c.Net.Edges.TryGetValue(v.Edge, out var e) || v.Pos.DistanceTo(cam.GlobalPosition) > 600 || !cam.IsPositionInFrustum(v.Pos)) continue; if (v.Parking == 0 && !v.Off) { cars++; if (v.V < 0.3f) still++; }
                bool Beyond(Vector3 p) { float lat = e.C.Lateral(Flat(p), out _); return !e.T.OneWay && (v.Way == 0 ? lat < 0 : lat > 0); }
                int before = was.GetValueOrDefault(v, 0); was[v] = v.Parking; if (why && v.Parking is 1 or 2 && before != v.Parking) began[v] = (t, g.Life.Cars.Where(o => o != v && o.Pos.DistanceTo(v.Pos) < 30 && !o.Off).Select(o => (o, Rel(v, o), o.V)).ToList()); if (why && v.Parking == 0 && v.Wait is > 3 and < 3.3f or > 10 && v.V < 0.3f) foreach (var o in g.Life.Cars) if (o.Parking is 1 or 2 or 3 && !o.Off && o.Pos.DistanceTo(v.Pos) < 9 && o.V < 0.2f) told[v] = $"stands for {v.For}: {g.Life.WhyStands(v)}; the other is {Rel(v, o).X:0.0} ahead {Rel(v, o).Y:0.0} right, heading {Mathf.RadToDeg(Flat(v.Dir).AngleTo(Flat(o.Dir))):0} deg, {o.U:0.0} of {o.L:0.0} m, stage {o.Parking}, brisk {o.Brisk}, my side {v.Lat:0.0} (real {e.C.Lateral(Flat(v.Pos), out _):0.0}), its lane at {o.Lat:0.0}, path at {string.Join(" ", o.Poses.Select(q => e.C.Lateral(q.p, out _).ToString("0.0")))}, began {(began.TryGetValue(o, out var bg) ? $"{t - bg.t:0.0} s ago, then we were {string.Join(" ", bg.l.Where(q => q.c == v).Select(q => $"{q.d.X:0.0}/{q.d.Y:0.0} at {q.v:0.0} m/s"))}" : "?")}; {g.Life.WhyStands(o)}"; if (before != v.Parking && v.Parking is 1 or 3 && v.Spot != null && (before == 5 || v.Spot.LotId != 0)) { if (Beyond(v.Spot.P)) outLeft++; else outRight++; } if (before != 2 && v.Parking == 2) into++;
                // Out of a lot or into one, standing, with some of it on the road.
                if (v.Parking is 1 or 2 or 3 && v.V < 0.1f && v.Fade <= 0 && MathF.Abs(e.C.Lateral(Flat(v.Pos), out _)) < e.T.Asphalt) { across += dt; stood[v] = stood.GetValueOrDefault(v) + dt; longest = Math.Max(longest, stood[v]); if (why && stood[v] >= 30 && stood[v] - dt < 30) GD.Print($"      {t:0} s: stands for 30 s at {Flat(v.Pos).Round()} on {e.T.Kind} {e.Name}, stage {v.Parking}, brisk {v.Brisk}, aside {v.Aside}, held {v.Held:0}, {v.U:0.0} of {v.L:0.0} m, heading {Mathf.RadToDeg(e.C.Dir(e.C.Closest(Flat(v.Pos), out _)).AngleTo(Flat(v.Dir))):0} deg, side {e.C.Lateral(Flat(v.Pos), out _):0.0} of {e.T.Asphalt:0.0}, lane at {v.Lat:0.0}, people near {g.Life.Walkers.Count(w => w.Pos.DistanceTo(v.Pos) < 5)}: {g.Life.WhyStands(v)}"); }
                if (why && v.Parking == 0 && v.Fade <= 0 && v.Wait > 100 && (int)(t * 2) != (int)((t - dt) * 2)) told[v] = $"stands for {v.For} (junction {v.Why}): {g.Life.WhyStands(v)}"; if (v.Fade <= 0 || v.Rolls || v.Gone || !seen.Add(v)) continue; Car by = null; float near = 25; foreach (var o in g.Life.Cars) if (o != v && (o.Parking != 0 || o.Off) && (o.Spot?.LotId ?? 0) != 0 && MathF.Abs(o.C_(c)) < 1 && o.Pos.DistanceTo(v.Pos) < near && (o.V < 0.3f || o.Held > 1)) { near = o.Pos.DistanceTo(v.Pos); by = o; }
                bool lot = v.Parking != 0 || v.Off || v.Spot != null || by != null; string y = v.FadeWhy ?? "?"; var r = reasons.GetValueOrDefault(y); reasons[y] = (r.n + 1, r.drive + (lot ? 1 : 0)); all++; if (lot) drive++;
                if (why) GD.Print($"   {t:0} s: {y}, {v.Kind} at {Flat(v.Pos).Round()} {e.T.Kind} {e.Name}, parking {v.Parking}{(v.Off ? " on the lot" : "")}{(v.Crossing ? $" in a junction, {v.U:0} of {v.L:0} m, turn {v.Turn:0.0}" : $" lane {v.Lane} of {e.T.Lanes(v.Way)}, wants {v.Want}")}{(v.Spot != null ? $", for {(v.Spot.LotId != 0 ? "a lot" : v.Spot.Id < 0 ? "a yard" : "the kerb")} {(Beyond(v.Spot.P) ? "across" : "beside")}" : "")}, waited {v.Wait:0}, ask {v.Ask:0}, held {v.Held:0}, stuck {v.Stuck:0}, gave {v.Gave}; {(by == null ? "nobody at a driveway" : $"{near:0} m from one at stage {by.Parking}, held {by.Held:0}, waits {by.Wait:0}")}{(told.TryGetValue(v, out var tale) ? "\n         " + tale : "")}");
            }
        }
        GD.Print($"DESPAWNS {how} at {at.Round()}, {hour:0}:00, {secs - warm:0} s: {all} in sight, {drive} of them at a driveway | {string.Join(", ", reasons.OrderByDescending(q => q.Value.n).Select(q => $"{q.Key} x{q.Value.n} ({q.Value.drive})"))} | out {outLeft} left {outRight} right, in {into} | on the road and standing {across:0} s, longest {longest:0} s | {cars / Math.Max(1, frames):0} cars in sight, {still / Math.Max(1, cars) * 100:0}% standing | drove on {g.Life.DroveOn}, no way back {g.Life.NoWayBack}, went right instead {g.Life.WentRight}");
    }
}
static class DespawnsMore { /// <summary>1 when it is further than its road from the middle of it, so on the lot for good.</summary>
    public static float C_(this Car v, City c) => c.Net.Edges.TryGetValue(v.Edge, out var e) ? MathF.Abs(e.C.Lateral(new Vector2(v.Pos.X, v.Pos.Z), out _)) > e.T.Half + 4 ? 1 : 0 : 1; }
