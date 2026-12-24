using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>No street tree and no shrub may stand where cars drive off the street: after building, replacing, widening the road, undo and loading. When a lot goes, they come back. With --big 1 on the huge city, to see what it costs.</summary>
public partial class Mouths : Node3D
{
    int _bad; Game _g; SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    public override async void _Ready() { try { if (ShotRig.Arg("big") != "") await Big(); else await All(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "MOUTHS GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }

    /// <summary>Everything that grows on the pavement within a car's width of the way in, measured from the middle of the drive: half a car, and a car beside it.</summary>
    static List<string> Blocked(City c, out int mouths)
    {
        const float car = 1.9f; var l = new List<string>(); mouths = 0; foreach (var (b, e, s, side, _) in Crossings.Mouths(c))
        {
            if (!e.T.HasWalk || e.BridgeAt(s)) continue; mouths++; var p = e.C.Offset(s, side * (e.T.Asphalt + e.T.Half) / 2); int c0 = TreeField.ChunkIndex(p.X - 9, p.Y - 9), c1 = TreeField.ChunkIndex(p.X + 9, p.Y - 9), c2 = TreeField.ChunkIndex(p.X - 9, p.Y + 9), c3 = TreeField.ChunkIndex(p.X + 9, p.Y + 9);
            foreach (int k in new HashSet<int> { c0, c1, c2, c3 }) foreach (var t in c.Trees.Chunks[k]) { var q = new Vector2(t.X, t.Z); if (q.DistanceSquaredTo(p) > 80) continue; float at = e.C.Closest(q, out _), lat = (q - e.C.At(at)).Dot(e.C.Right(at)) * side; if (lat < e.T.Asphalt - 0.2f || lat > e.T.Half + 0.1f) continue; if (MathF.Abs(at - s) < car * 1.5f) l.Add($"{b.Look} on {e.T.Kind}, {(t.Kind is 4 or 8 ? "shrub" : "tree")} {at - s:0.0} m beside"); }
        }
        return l;
    }
    static int Lined(City c, RoadEdge e) { int n = 0; var seen = new HashSet<(int, int)>(); foreach (var ch in c.Trees.Chunks) foreach (var t in ch) if (City.IsStreetTree(t)) { e.C.Closest(new Vector2(t.X, t.Z), out float d); if (d < e.T.Half + 0.5f) n += seen.Add(((int)(t.X * 20), (int)(t.Z * 20))) ? 1 : 10000; } return n; } // the same place twice shows as ten thousand
    async Task Settle(double least = 0.5) { double t = Time.GetTicksMsec(); while (_g.Yards.Waiting > 0 || _g.City.MouthsWaiting > 0 || Time.GetTicksMsec() - t < least * 1000) { await Frame(); if (Time.GetTicksMsec() - t > 40000) { GD.Print("     still not settled after 40 s"); return; } } }

    async Task All()
    {
        const float X = 3960; var looks = new (Look l, int w, int d, int st)[] { (Look.House, 2, 4, 1), (Look.Fourplex, 3, 5, 3), (Look.WalkUp, 4, 6, 3), (Look.OfficeSmall, 3, 5, 2), (Look.StripMall, 7, 5, 3), (Look.House, 2, 4, 1), (Look.GardenApartment, 5, 6, 2), (Look.Fourplex, 3, 5, 3) }; var rows = new (string name, RoadKind kind, RoadOpt opt)[] { ("trees", RoadKind.Road, 0), ("shrubs", RoadKind.Street, RoadOpt.Verge), ("avenue", RoadKind.Avenue, 0), ("curve", RoadKind.Street, 0) }; var road = new RoadEdge[rows.Length]; var free = new int[rows.Length]; var put = new List<Building>[rows.Length];
        Game.TestCity = () =>
        {
            var c = Crossings.Flat("Mouths"); c.Prepare(); for (int i = 0; i < rows.Length; i++) { var a = new Vector2(X, 3500 + i * 200); if (rows[i].name == "curve") c.BuildRoad(c.Planner.Plan(new List<Curve2> { Curve2.ArcFrom(a + new Vector2(0, 80), Curve2.Unit(-0.7f), 220, 1.4f) }, RoadType.Of(rows[i].kind), 0, 0)); else SimTest.Road(c, rows[i].kind, a, a + new Vector2(330, 0)); var e = c.Net.EdgesIn(new Rect2(a - Vector2.One * 60, new Vector2(420, 160))).OrderByDescending(q => q.Length).First(); if (rows[i].opt != 0) { c.Net.SetOpt(e, rows[i].opt); c.Net.Commit(); } road[i] = e; free[i] = Lined(c, e); put[i] = Crossings.Line(c, e, looks, 14, 5 + i * 20); }
            c.FinishAll(); c.StepDay(); return c;
        };
        _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); var c = _g.City; while (c.Current is { } m) c.Answer(m, 0); _g.Hud.Visible = false; c.Speed = 0; await Settle(2.5); int all; var bad = Blocked(c, out all); Check("no tree or shrub in a driveway", bad.Count == 0 && all > 40, $"{bad.Count} in {all} driveways of {c.Buildings.Count} lots; {string.Join("; ", bad.Take(4))}");
        GD.Print("     " + string.Join(", ", rows.Select((r, i) => $"{r.name}: {free[i]} plants without lots, {Lined(c, road[i])} with"))); Check("the rest still stands", rows.Select((r, i) => Lined(c, road[i])).All(n => n > 5 && n < 10000));

        // Another building with its driveway somewhere else, once by hand and once the way a lot gets a new building in the game: under the same number.
        for (int i = 0; i < rows.Length; i++) { var b = put[i][2]; var at = b.Center; float turn = MathF.Atan2(b.Front.Y, b.Front.X); c.Bulldoze(b); put[i][2] = c.PlaceFree(Look.Fourplex, 3, 2, 77 + i, at, turn, 4, 6, false); } await Settle(3.2); bad = Blocked(c, out all); Check("after replacing buildings", bad.Count == 0, $"{bad.Count} in {all}; {string.Join("; ", bad.Take(4))}");
        var redo = typeof(City).GetMethod("Rebuild", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance, new[] { typeof(Building), typeof(BuildingSpec) }); foreach (var l in put) { var b = l[1]; redo.Invoke(c, new object[] { b, b.Spec with { Seed = b.Spec.Seed + 1 } }); } int worst = 0; double t = Time.GetTicksMsec(); while (Time.GetTicksMsec() - t < 3500) { await Frame(); worst = Math.Max(worst, Blocked(c, out all).Count); } bad = Blocked(c, out all); Check("after new buildings on the same lots", bad.Count == 0, $"{bad.Count} in {all}, at most {worst} on the way there; {string.Join("; ", bad.Take(4))}");

        // A wider road, at once and later; and back.
        bool did = c.UpgradeRoad(road[0], RoadType.Of(RoadKind.OneWay), false, out var why); int now = Blocked(c, out _).Count; await Settle(1.5); bad = Blocked(c, out all); Check("after changing the road", did && now == 0 && bad.Count == 0, $"{now} at once, {bad.Count} later, {all} driveways {why}"); GD.Print("     " + c.Undo()); now = Blocked(c, out _).Count; await Settle(1.5); bad = Blocked(c, out all); Check("after undo of that", now == 0 && bad.Count == 0, $"{now} at once, {bad.Count} later, {all} driveways");
        road[0] = c.Net.Nearest(new Vector2(X + 160, 3500), 10, out _); int stands = Lined(c, road[0]); c.Bulldoze(put[0][4]); await Settle(3); int more = Lined(c, road[0]); GD.Print("     " + c.Undo()); await Settle(1.5); bad = Blocked(c, out all); Check("after undo of a demolished shop", bad.Count == 0 && more >= stands && Lined(c, road[0]) == stands, $"{bad.Count} in {all}; {stands} trees, {more} without it, {Lined(c, road[0])} again");

        // Saved and loaded.
        await SaveGame.Save(c, "mouths test"); string file = System.IO.Path.Combine(SaveGame.Dir, "mouths test.city"); int lots = c.Buildings.Count; _g.Open(() => SaveGame.Load(file), true); while (_g.Busy || _g.City == c) await Frame(); c = _g.City; while (c.Current is { } m2) c.Answer(m2, 0); c.Speed = 0; now = Blocked(c, out _).Count; t = Time.GetTicksMsec(); while (Blocked(c, out _).Count > 0 && Time.GetTicksMsec() - t < 20000) await Frame(); double clear = Time.GetTicksMsec() - t; await Settle(2); bad = Blocked(c, out all); Check("after loading", bad.Count == 0 && c.Buildings.Count == lots, $"{now} at first, clear after {clear / 1000:0.0} s, {bad.Count} in {all} driveways");

        // Nobody left: every tree is back.
        foreach (var b in c.Buildings.Values.ToArray()) c.Bulldoze(b); await Settle(3.5); for (int i = 0; i < rows.Length; i++) { var e = c.Net.Nearest(i == 3 ? road[3].C.At(road[3].Length / 2) : new Vector2(X + 160, 3500 + i * 200), 12, out _); int n = Lined(c, e); Check($"{rows[i].name}: all back once the lots are gone", n == free[i], $"{n} of {free[i]}"); }
        GD.Print($"     cost: {c.MouthMs:0.0} ms in all, worst frame {c.MouthWorst:0.0} ms");
    }

    async Task Big()
    {
        double t0 = Time.GetTicksMsec(); Game.TestCity = () => { var q = SaveGame.Load(System.IO.Path.Combine(SaveGame.Dir, "zz mega.city")); q.CivicSize = BuildingFactory.CivicSize; q.NameMaker = Names.Make; return q; };
        _g = new Game(); AddChild(_g); if (ShotRig.Arg("preset") != "") Gfx.Set((GfxPreset)int.Parse(ShotRig.Arg("preset"))); while (_g.Life == null || _g.Busy) await Frame(); DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled); var c = _g.City; while (c.Current is { } m) c.Answer(m, 0); c.Paused = true; double open = Time.GetTicksMsec(); GD.Print($"     {c.Buildings.Count:N0} buildings, {c.Net.Edges.Count:N0} streets, open after {(open - t0) / 1000:0.0} s"); int first = Blocked(c, out int none).Count; double done = 0; int most = 0; var ms = new List<double>(); ulong a = Time.GetTicksUsec();
        while (Time.GetTicksMsec() - open < 60000) { await Frame(); ulong b = Time.GetTicksUsec(); ms.Add((b - a) / 1000.0); a = b; most = Math.Max(most, c.MouthsWaiting); if (_g.Yards.Waiting == 0 && c.MouthsWaiting == 0 && _g.Blds.Waiting == 0) { if (done == 0) done = Time.GetTicksMsec(); if (Time.GetTicksMsec() - done > 4000) break; } else done = 0; }
        var bad = Blocked(c, out int all); Check("no tree or shrub in a driveway of the big city", bad.Count == 0, $"{bad.Count} in {all:N0} driveways ({first} in the {none:N0} known at first); {string.Join("; ", bad.Take(6))}"); var o = ms.OrderBy(x => x).ToList();
        GD.Print($"     settled {(done - open) / 1000:0.0} s after opening, at most {most} streets waiting; trees {c.MouthMs:0} ms in all, worst frame {c.MouthWorst:0.0} ms; crossings {YardView.CrossMs:0} of {YardView.TileMs:0} ms for all yards; frames: middle {o[o.Count / 2]:0.0} ms, slowest 1% {o[(int)(o.Count * 0.99)]:0.0} ms, worst {o[^1]:0}");
        // And while the city lives.
        double m0 = c.MouthMs, c0 = YardView.CrossMs, d0 = c.Day; c.MouthWorst = 0; c.Paused = false; c.Speed = 3; double s0 = Time.GetTicksMsec(); while (Time.GetTicksMsec() - s0 < 12000) await Frame(); GD.Print($"     {c.Day - d0:0} days at top speed: trees {c.MouthMs - m0:0.0} ms, worst frame {c.MouthWorst:0.0} ms, crossings {YardView.CrossMs - c0:0.0} ms, in 12 s"); c.Paused = true; await Settle(3); bad = Blocked(c, out all); Check("and after those days", bad.Count == 0, $"{bad.Count} in {all:N0}; {string.Join("; ", bad.Take(6))}");
    }
}