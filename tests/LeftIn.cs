using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>
/// Into and out of lots on a street with several lanes each way and no median: whoever turns left does so from the inner lane, whoever turns right from the outer one, and nobody across the lane beside them.
/// --road Road4|RoadWide|Road4Wide|Road: a small town with lots on both sides; --city file [--spot n] [--hour 8]: the busiest such place of a saved city. --secs 45, --old 1: as up to 7.1, --why 1 names every turn from the wrong lane.
/// </summary>
public partial class LeftIn : Node3D
{
    int _bad; SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    static float Num(string k, string d) => float.Parse(ShotRig.Arg(k, d), System.Globalization.CultureInfo.InvariantCulture); static Vector2 Flat(Vector3 p) => new(p.X, p.Z);
    public override async void _Ready() { try { await All(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "LEFT TURNS GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }
    static bool Wide(RoadEdge e) => !e.T.OneWay && !e.T.Divided && !e.T.Fast && e.T.Lanes(0) > 1 && e.T.Lanes(1) > 1;
    async Task All()
    {
        string file = ShotRig.Arg("city"); bool old = ShotRig.Arg("old") == "1", why = ShotRig.Arg("why") == "1"; Life.OldSides = old; var P = new Vector2(4096, 4096); var kind = Enum.Parse<RoadKind>(ShotRig.Arg("road", "Road4")); var put = new List<Building>(); float hour = Num("hour", file == "" ? "13" : "8");
        Game.TestCity = file != "" ? () => { var c = SaveGame.Load(file); c.SetHour(hour); return c; } : () =>
        {
            var c = City.Founded(Difficulty.Relaxed, 4); c.Name = "Left"; c.CivicSize = BuildingFactory.CivicSize; c.NameMaker = Names.Make; c.Free = true; c.ChapterDay = 1; for (int i = 0; i < c.Hf.H.Length; i++) c.Hf.H[i] = 14; c.Prepare(); float[] xs = { -390, -130, 130, 390 };
            SimTest.Road(c, kind, P + new Vector2(xs[0], 0), P + new Vector2(xs[3], 0)); foreach (float z in new[] { -170f, 170f }) SimTest.Road(c, RoadKind.Road, P + new Vector2(xs[0], z), P + new Vector2(xs[3], z)); foreach (float x in xs) { SimTest.Road(c, RoadKind.Road, P + new Vector2(x, -170), P + new Vector2(x, 0)); SimTest.Road(c, RoadKind.Road, P + new Vector2(x, 0), P + new Vector2(x, 170)); }
            var looks = new (Look l, int w, int d, int st)[] { (Look.StripMall, 7, 5, 3), (Look.OfficePark, 7, 6, 3), (Look.MedicalPlaza, 5, 6, 3), (Look.Pharmacy, 5, 5, 3), (Look.WalkUp, 4, 6, 3), (Look.OfficeWarehouse, 8, 6, 4), (Look.LightFactory, 5, 6, 3), (Look.OfficeSmall, 3, 5, 2) }; int n = 0;
            for (int k = 0; k < 3; k++) for (int s = 0; s < 2; s++)
                {
                    float x = xs[k] + 34, end = xs[k + 1] - 34; for (int miss = 0; miss < looks.Length;) { var (l, w, d, st) = looks[n++ % looks.Length]; if (x + w * 8 > end) { miss++; continue; } var e = c.Net.Nearest(P + new Vector2(x + w * 4, 0), 20, out _); float z = (s == 0 ? 1 : -1) * (e.T.Half + d * 4 + 0.05f); var b = c.PlaceFree(l, st, 2, 5 + n, P + new Vector2(x + w * 4, z), s == 0 ? -MathF.PI / 2 : MathF.PI / 2, w, d, false); x += w * 8 + 8; if (b == null) continue; b.State = BuildState.Active; b.Occupancy = 0.5f; put.Add(b); }
                }
            c.FinishAll(); c.StepDay(); return c;
        };
        var g = new Game(); AddChild(g); while (g.Life == null || g.Busy) await Frame(); var c = g.City; while (c.Current is { } m0) c.Answer(m0, 0); g.Hud.Visible = false; float secs = Num("secs", "45"); var r = new Random((int)Num("seed", "3")); Vector2 spot = P;
        if (file == "") { g.HoldHour = hour; g.Life.Empty = true; c.Speed = (int)Num("speed", "2"); }
        else
        {
            c.Paused = false; c.Speed = 1; for (int i = 0; i < 4000 && !c.Counted; i++) { c.Paused = false; await Frame(); } var lots = c.Buildings.Values.Where(b => b.State == BuildState.Active && b.Edge != null && Wide(b.Edge) && City.OwnBays(b) > 1).ToList(); Check("there are lots at such streets", lots.Count > 0, $"{lots.Count}, {lots.Sum(City.OwnBays)} places"); if (lots.Count == 0) return;
            float Worth(Building b) => lots.Where(o => o.Center.DistanceTo(b.Center) < 160).Sum(o => City.OwnBays(o) * MathF.Sqrt(o.Edge.TotalCars + 1)); var best = new List<Building>(); foreach (var b in lots.OrderByDescending(Worth)) if (best.All(o => o.Center.DistanceTo(b.Center) > 400)) { best.Add(b); if (best.Count > 8) break; } var mid = best[Math.Min(best.Count - 1, (int)Num("spot", "0"))]; spot = mid.Center; GD.Print($"-- {mid.Edge.T.Kind} {mid.Edge.Name}, {Junctions.Daily(mid.Edge.TotalCars):N0} vehicles a day, at {spot.Round()}"); c.Speed = (int)Num("speed", "1");
        }
        g.Rig.Focus = new Vector3(spot.X, c.Hf.Sample(spot.X, spot.Y), spot.Y); g.Rig.Dist = 170; g.Rig.Pitch = 1.05f; g.Rig.Jump(); for (int i = 0; i < 60; i++) await Frame();
        // Who begins to turn in or comes out, from or into which lane, and to which side.
        var was = new Dictionary<Car, int>(); var born = new Dictionary<Car, double>(); int[] left = new int[8], right = new int[8]; int wrongIn = 0, wrongOut = 0, outLeft = 0, outRight = 0, faded = 0, hits = 0, sent = 0, there = 0; double time = 0, next = 0, thru = 0, leave = 0, took = 0; var fades = new SortedDictionary<string, int>(); var gone = new HashSet<Car>(); var bumps = new HashSet<(Car, Car)>();
        bool Over(Car v, RoadEdge e, Vector3 at) { float lat = e.C.Lateral(Flat(at), out _); return v.Way == 0 ? lat < 0 : lat > 0; }
        Building At(RoadEdge e, float s) => new() { Id = -7, Spec = new BuildingSpec(Look.House, 2, 3, 1, 1, 1), Edge = e, EdgeS = s }; Trip To(RoadEdge e, float s, Building b, int id) { var t = c.Route(At(e, s), b, Mode.Car, Purpose.Work, false); return t == null ? null : new Trip { From = 0, To = id, Wealth = 2, Mode = Mode.Car, Purpose = Purpose.Work, Weight = 1, Edges = t.Edges, Dirs = t.Dirs }; }
        var ring = c.Net.Edges.Values.Where(e => file == "" && !Wide(e) && e.T.Kind == RoadKind.Road && e.Length > 60).ToList(); var main = c.Net.Edges.Values.Where(e => file == "" && MathF.Abs(e.Pos(e.Length / 2).Z - P.Y) < 3).OrderBy(e => e.Pos(e.Length / 2).X).ToList(); int seed = 1;
        double all = Num("warm", file == "" ? "0" : "12") + secs, warm = all - secs, wall = 0; while (wall < all)
        {
            await Frame(); while (c.Current is { } m) c.Answer(m, 0); c.Paused = false; double dt = Math.Min(0.1, GetProcessDeltaTime()); wall += dt; float step = Life.StepOf(c, (float)dt); if (file != "" && MathF.Abs(c.Hour - hour) > 0.7f) c.SetHour(hour); time += step;
            if (file == "")
            {
                if (time > next) { next = time + Num("every", "2"); var b = put[r.Next(put.Count)]; var e = r.Next(3) == 0 ? main[r.Next(2) * (main.Count - 1)] : ring[r.Next(ring.Count)]; float s = e.Length / 2; if (e != b.Edge && To(e, s, b, b.Id) is { } t && g.Life.Put(People.Of(c, put[seed++ % put.Count], seed), t, VehicleKind.Sedan, 0, s) is { } v) { v.V = 6; sent++; born[v] = time; } }
                if (time > thru) { thru = time + Num("through", "2.2"); int d = r.Next(2); var a = d == 0 ? main[0] : main[^1]; var z = d == 0 ? main[^1] : main[0]; bool fwd = a.Pos(0).X < a.Pos(a.Length).X == (d == 0); if (To(a, fwd ? 25 : a.Length - 25, At(z, (z.Pos(0).X < z.Pos(z.Length).X) == (d == 0) ? z.Length - 5 : 5), 0) is { } t && g.Life.Put(People.Of(c, put[seed++ % put.Count], seed), t, VehicleKind.Sedan, 0, 25, r.Next(2) % a.T.Lanes(0)) is { } v) v.V = 10; }
                if (time > leave) { leave = time + Num("out", "3"); var b = put[r.Next(put.Count)]; var goal = put[r.Next(put.Count)]; if (goal.Edge != b.Edge && c.Route(b, goal, Mode.Car, Purpose.Work, true) is { } t) g.Life.Leave(new Trip { From = b.Id, To = goal.Id, Wealth = 2, Mode = Mode.Car, Purpose = Purpose.Work, Weight = 1, Edges = t.Edges, Dirs = t.Dirs }, People.Of(c, goal, seed++)); }
            }
            foreach (var v in g.Life.Cars.Concat(was.Keys.Where(k => k.Gone)).Distinct().ToArray())
            {
                if (v.Line != null || !c.Net.Edges.TryGetValue(v.Edge, out var e)) continue; if (v.Fade > 0 && gone.Add(v) && !v.Rolls && wall > warm && Wide(e)) { faded++; fades[v.FadeWhy ?? "?"] = fades.GetValueOrDefault(v.FadeWhy ?? "?") + 1; } int before = was.GetValueOrDefault(v, -1); was[v] = v.Parking; if (v.Gone) { was.Remove(v); if (born.Remove(v, out double b0) && v.Spot != null) { there++; took += time - b0; } continue; } if (before < 0 && v.Parking is not (1 or 3) || before == v.Parking || !Wide(e) || wall < warm) continue; int outer = Math.Min(e.T.Lanes(v.Way), e.CarLanes(v.Way)) - 1;
                if (v.Parking == 2 && before == 0 && v.Spot != null) { bool over = Over(v, e, v.Spot.P); (over ? left : right)[Math.Clamp(v.Lane + 1, 0, 7)]++; if (over ? v.Lane > 0 : v.Lane < outer && !e.Flex) { wrongIn++; if (why) GD.Print($"   {(over ? "left" : "right")} from lane {v.Lane} into {(v.Spot.Id < 0 ? "a yard" : v.Spot.LotId != 0 ? "a lot" : "the kerb")} at {v.Pos.Round()}, {e.Name}"); } }
                else if (v.Parking is 1 or 3 && v.Spot != null && (before == 5 || v.Spot.LotId != 0)) { bool over = Over(v, e, v.Spot.P); if (over) outLeft++; else outRight++; if (over ? v.Lane > 0 : v.Lane < outer && !e.Flex) { wrongOut++; if (why) GD.Print($"   out to the {(over ? "left" : "right")} into lane {v.Lane} at {v.Pos.Round()}, {e.Name}"); } }
            }
            // Cars in each other, one of them turning in or out.
            var near = g.Life.Cars.Where(v => !v.Gone && v.Fade <= 0 && v.Parking != 0).ToArray(); foreach (var v in near) foreach (var o in g.Life.Cars) if (o != v && !o.Gone && o.Fade <= 0 && o.Pos.DistanceTo(v.Pos) < 7 && In(v, o) && bumps.Add((v, o)) && !bumps.Contains((o, v)) && wall > warm) hits++;
        }
        static bool In(Car a, Car b) { var f = Flat(a.Dir).Normalized(); var h = Flat(b.Dir).Normalized(); float wa = VehicleRenderer.Info(a.Kind).Width * 0.5f - 0.15f, wb = VehicleRenderer.Info(b.Kind).Width * 0.5f - 0.15f, la = a.Len * 0.5f - 0.2f, lb = b.Len * 0.5f - 0.2f; var d = Flat(b.Pos) - Flat(a.Pos); float cc = MathF.Abs(f.Dot(h)), ss = MathF.Abs(f.X * h.Y - f.Y * h.X); return MathF.Abs(d.Dot(f)) < la + lb * cc + wb * ss && MathF.Abs(d.X * f.Y - d.Y * f.X) < wa + lb * ss + wb * cc && MathF.Abs(d.Dot(h)) < lb + la * cc + wa * ss && MathF.Abs(d.X * h.Y - d.Y * h.X) < wb + la * ss + wa * cc; }
        string Lanes_(int[] n) => string.Join(", ", n.Select((x, i) => (x, i)).Where(q => q.x > 0).Select(q => $"lane {q.i - 1}: {q.x}")); GD.Print($"-- {(old ? "as in 7.1" : "now")}, {time:0} s of driving. In to the left: {Lanes_(left)}. In to the right: {Lanes_(right)}. Out: {outLeft} left, {outRight} right. {(sent > 0 ? $"{there} of {sent} sent are parked, after {took / Math.Max(1, there):0} s. " : "")}Drove on {g.Life.DroveOn}, no way back {g.Life.NoWayBack}. Faded {faded}: {string.Join(", ", fades.Select(q => $"{q.Key} x{q.Value}"))}");
        Check("nobody turns in across the lane beside", wrongIn == 0, $"{wrongIn} of {left.Sum() + right.Sum()}"); Check("nobody comes out across the lane beside", wrongOut == 0, $"{wrongOut} of {outLeft + outRight}"); Check("somebody turned left at all", left.Sum() > 0 && (file != "" || outLeft > 0)); Check("nobody drives into anybody", hits == 0, $"{hits}");
    }
}
