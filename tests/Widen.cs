using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>
/// Cars that wait where a street gets wider or narrower or bends although the queue ahead is still far away. Without --city: made streets with a queue behind such a place, old rule and new. --city file, --hour 17, --spots 3, --first 0, --secs 14, --at x,z (joints near there), --street name (joints and bends of that street), --old 1 (the rule up to 4.4), --out folder (with a window: a picture of each).
/// </summary>
public partial class Widen : Node3D
{
    Game _g; City _c; int _bad; SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); static Vector2 P(Car v) => new(v.Pos.X, v.Pos.Z); static float Num(string a, string or) => float.Parse(ShotRig.Arg(a, or), System.Globalization.CultureInfo.InvariantCulture);
    public override async void _Ready() { try { await All(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "JOINTS FLOW" : $"{_bad} PROBLEMS"); GetTree().Quit(); }
    async Task All()
    {
        if (ShotRig.Arg("city", "") == "") { Made(); return; } string file = ShotRig.Arg("city"), dir = ShotRig.Arg("out", ""), street = ShotRig.Arg("street", "").Replace('_', ' '); bool old = ShotRig.Arg("old", "0") == "1"; Life.OldJoints = old; Game.TestCity = () => SaveGame.Load(file); _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); _c = _g.City; while (_c.Current is { } m) _c.Answer(m, 0); _c.Paused = false; _g.HoldHour = Num("hour", "17"); _c.Speed = 1;
        for (int i = 0; i < 2000 && !_c.Counted; i++) await Frame();
        var joints = _c.Net.Nodes.Values.Where(n => n.Legs.Length == 2 && (n.Shape == JunctionShape.Taper || street != "" && n.Shape is JunctionShape.Bend or JunctionShape.Through && n.Legs.Any(l => l.E.Name?.Contains(street, StringComparison.OrdinalIgnoreCase) == true)) && n.Control == NodeControl.None && !n.Zebra && n.Legs.All(l => !l.E.T.Fast && !l.E.T.IsRamp && !l.E.T.IsPath)); string at = ShotRig.Arg("at", ""); if (street != "") joints = joints.Where(n => n.Legs.Any(l => l.E.Name?.Contains(street, StringComparison.OrdinalIgnoreCase) == true) && n.Legs.Any(l => l.Cut > 3)); if (at != "") { var q = at.Split(','); var p = new Vector2(float.Parse(q[0]), float.Parse(q[1])); joints = joints.OrderBy(n => n.P.DistanceSquaredTo(p)); } else joints = joints.OrderByDescending(n => n.Legs.Max(l => l.E.Queue[0] + l.E.Queue[1])).ThenByDescending(n => n.Legs.Max(l => l.E.Fill.Max()));
        float lostAll = 0; int through = 0, touches = 0, gone = 0, inside = 0;
        foreach (var n in joints.Skip((int)Num("first", "0")).Take((int)Num("spots", "3")).ToList())
        {
            _g.Rig.Focus = new Vector3(n.P.X, _c.Hf.Sample(n.P.X, n.P.Y), n.P.Y); _g.Rig.Dist = 120; _g.Rig.Pitch = 1.1f; _g.Rig.Yaw = 0.3f; _g.Rig.Jump(); var left = new HashSet<Car>(); var hit = new HashSet<(Car, Car)>(); var was = new HashSet<Car>(); var stood = new HashSet<Car>(); float lost = 0, walkers = 0, secs = Num("secs", "14"); string sample = null; double t = 0;
            while (t < secs + 6)
            {
                await Frame(); float dt = (float)Math.Min(0.1, GetProcessDeltaTime()); t += dt; while (_c.Current is { } m) _c.Answer(m, 0); if (_c.Paused) _c.Paused = false; if (t < 6) continue; var near = _g.Life.Cars.Where(v => !v.Gone && v.Fade <= 0 && !v.Off && P(v).DistanceTo(n.P) < 70).ToList();
                foreach (var v in was) if (v.Gone) { gone++; GD.Print($"       vanished in the joint: {v.Kind}, stuck {v.Stuck:0} s"); } was.Clear();
                foreach (var v in near)
                {
                    if (v.Crossing) { if (v.Node == n) { left.Add(v); was.Add(v); if (v.V < 0.3f) stood.Add(v); } continue; } if (v.V > 0.3f || v.Line != null || !_c.Net.Edges.TryGetValue(v.Edge, out var e) || (v.Way == 0 ? e.B : e.A) != n) continue; if (e.Length - n.Legs.First(l => l.E == e).Cut - v.Nose > 4) continue;
                    // how far it really is to whoever is in front, straight on
                    float free = 60; foreach (var o in near) if (o != v) { var d = P(o) - P(v); var on = new Vector2(v.Dir.X, v.Dir.Z).Normalized(); float a = d.Dot(on), b = MathF.Abs(d.Dot(new Vector2(-on.Y, on.X))); if (a > 0 && b < 1.7f + a * 0.05f) free = Math.Min(free, a - (o.Len + v.Len) * 0.5f); }
                    if (free > v.Len + 3 && v.For == 3) walkers += dt; /* people on foot are crossing: rightly so */ else if (free > v.Len + 3) { lost += dt; sample ??= $"{v.Kind} on {e.Name}, {free:0} m free ahead, held by {v.For}/{v.Why}"; }
                }
                for (int i = 0; i < near.Count; i++) for (int j = i + 1; j < near.Count; j++) { var a = near[i]; var b = near[j]; if (!(a.Crossing && a.Node == n) && !(b.Crossing && b.Node == n) || a.Pos.DistanceTo(b.Pos) > (a.Len + b.Len) * 0.5f || hit.Contains((a, b))) continue; bool meet = false; for (float x = -a.Len / 2 + 0.7f; x < a.Len / 2 - 0.5f && !meet; x += 0.6f) for (float y = -b.Len / 2 + 0.7f; y < b.Len / 2 - 0.5f && !meet; y += 0.6f) meet = (a.Pos + a.Dir * x).DistanceTo(b.Pos + b.Dir * y) < 1.35f; if (meet) { hit.Add((a, b)); GD.Print($"       touch: {a.Kind} at {a.V:0.0} and {b.Kind} at {b.V:0.0} m/s"); } }
            }
            GD.Print($"   ({n.P.X:0},{n.P.Y:0}) {string.Join(" to ", n.Legs.Select(l => $"{l.E.Name} {l.E.T.Kind} {l.E.Length:0} m"))}: {left.Count} cars through in {secs:0} s, {lost:0.0} car seconds waiting with room ahead (and {walkers:0.0} for people on foot), {stood.Count} closed up inside the joint, {hit.Count} touch{(sample == null ? "" : "\n        " + sample)}"); lostAll += lost; through += left.Count; touches += hit.Count; inside += stood.Count;
            if (dir != "") { await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng($"{dir}/joint_{n.P.X:0}_{n.P.Y:0}{(old ? "_old" : "")}.png"); }
        }
        GD.Print($"TOTAL {(old ? "old" : "new")}: {through} cars through, {lostAll:0.0} car seconds waiting with room ahead, {inside} closed up inside a joint, {touches} touch, {gone} vanished"); if (!old && lostAll > 6) { _bad++; GD.Print("BAD  cars still wait before a joint with room ahead"); } if (!old && gone > 0) { _bad++; GD.Print("BAD  cars vanish in a joint"); }
    }

    void Made()
    {
        foreach (var (name, a, b, turn) in new[] { ("a bend", RoadKind.Road, RoadKind.Road, true), ("a bend that gets wider", RoadKind.Road, RoadKind.RoadWide, true), ("two lanes to four", RoadKind.Road, RoadKind.RoadWide, false), ("four lanes to six", RoadKind.Avenue, RoadKind.AvenueWide, false), ("four lanes to two", RoadKind.Road4, RoadKind.Road, false) })
        {
            var was = Queue(a, b, turn, true); var now = Queue(a, b, turn, false); void Check(string s, bool ok) { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {name}: {s}"); }
            foreach (var (n, g) in new[] { ("old", was), ("new", now) }) GD.Print($"   {name} {n} ({g.shape}, joint {g.joint:0} m): {g.free:0.0} m of free road left in the queue, {g.past} of {g.all} cars past the joint; afterwards {g.left} of them got away, {g.gone} vanished, {g.touch} touch");
            Check("the queue closes up", now.free < 9); Check("nobody vanishes or touches", now.gone == 0 && now.touch == 0); Check("everybody gets away", now.left >= was.left);
        }
    }

    /// <summary>Somebody stands 45 m behind the joint for 50 seconds and then drives off. How much road stays empty in the queue behind them, bumper to bumper, along the longest gap?</summary>
    (string shape, float joint, float free, int past, int all, int left, int gone, int touch) Queue(RoadKind a, RoadKind b, bool turn, bool old)
    {
        const float X = 4096, Z = 4096, Dt = 0.05f; Vector2 Q(float x, float z) => new(X + x, Z + z); var c = Checks.Flat(); SimTest.Road(c, a, Q(-300, 0), Q(0, 0)); SimTest.Road(c, b, Q(0, 0), turn ? Q(0, 200) : Q(200, 0)); var way = new List<(RoadEdge e, byte w)>(); { var at = c.Net.NearestNode(Q(-300, 0), 5); RoadEdge from = null; while (at.Edges.FirstOrDefault(e => e != from) is { } e) { way.Add((e, (byte)(e.A == at ? 0 : 1))); at = e.A == at ? e.B : e.A; from = e; } } if (way.Count < 2) throw new Exception("no joint"); var (e1, d1) = way[0]; var n = d1 == 0 ? e1.B : e1.A; var (e2, d2) = way[1]; int end = way.Count - 1;
        var h = c.PlaceFree(Look.WalkUp, 3, 2, 5, Q(-700, -700), 0, 4, 4, false); h.Homes = 60; h.Capacity = 200; h.Occupancy = 1; h.State = BuildState.Active; c.FinishAll(); c.Speed = 1; c.Paused = false; Life.OldJoints = old; var pr = new PedRenderer(); AddChild(pr); var vr = new VehicleRenderer(); AddChild(vr); var l = new Life(); AddChild(l); l.Init(c, pr, vr); l.Empty = true; int id = 0;
        Car Put(int leg, float s, int lane, float v0) { var v = l.Put(People.Of(c, h, id++ % 200), new Trip { Edges = way.Select(q => q.e.Id).ToArray(), Dirs = way.Select(q => q.w).ToArray(), Mode = Mode.Car, Purpose = Purpose.Work, Weight = 1 }, id % 7 == 3 ? VehicleKind.BoxTruck : VehicleKind.Sedan, leg, s, lane); if (v != null) v.V = v0; return v; }
        var cars = new List<Car>(); var stop = new List<Car>(); for (int k = 0; k < way[end].e.T.Lanes(way[end].w); k++) if (Put(end, end > 1 ? 24 : 45, k, 0) is { } v) stop.Add(v); var next = new float[4]; var hit = new HashSet<(Car, Car)>(); var gone = new HashSet<Car>(); var left = new HashSet<Car>(); float free = 0; int past = 0;
        for (float t = 0; t < 110; t += Dt)
        {
            for (int k = 0; k < e1.T.Lanes(d1); k++) if (t < 30 && t > next[k]) { var v = Put(0, 30, k, 9); next[k] = t + (v != null ? 3 : 0.5f); if (v != null) cars.Add(v); }
            if (t < 50) foreach (var v in stop) v.V = 0; l.Step(Dt, new Vector3(X, 14, Z), new Vector3(X, 120, Z + 100), 900, 0); if (t < 50) foreach (var v in stop) v.V = 0;
            if (t >= 49.9f && past == 0) { past = cars.Count(v => v.I >= 1 || v.Crossing); var all = cars.Concat(stop).Where(v => !v.Gone).ToList(); foreach (var v in cars.Where(v => !v.Gone && v.V < 0.3f)) { float near = 99; foreach (var o in all) if (o != v) { var d = P(o) - P(v); var on = new Vector2(v.Dir.X, v.Dir.Z).Normalized(); bool ahead = o.I > v.I || o.Crossing && !v.Crossing && o.I >= v.I || o.I == v.I && o.Crossing == v.Crossing && (v.Crossing ? o.U > v.U : o.S > v.S); if (ahead) near = Math.Min(near, d.Length() - (o.Len + v.Len) * 0.5f); } if (near < 99) free = Math.Max(free, near); } }
            foreach (var v in cars) { if (v.I == end && !v.Crossing && v.S > 80) left.Add(v); if (v.Fade > 0 && !left.Contains(v)) gone.Add(v); }
            var near2 = l.Cars.Where(v => !v.Gone && P(v).DistanceTo(n.P) < 60).ToList(); if ((int)(t / Dt) % 4 == 0) for (int i = 0; i < near2.Count; i++) for (int j = i + 1; j < near2.Count; j++) { var p = near2[i]; var q = near2[j]; if (P(p).DistanceTo(P(q)) > (p.Len + q.Len) * 0.5f || hit.Contains((p, q))) continue; bool meet = false; for (float x = -p.Len / 2 + 0.7f; x < p.Len / 2 - 0.5f && !meet; x += 0.6f) for (float y = -q.Len / 2 + 0.7f; y < q.Len / 2 - 0.5f && !meet; y += 0.6f) meet = (p.Pos + p.Dir * x).DistanceTo(q.Pos + q.Dir * y) < 1.3f; if (meet) hit.Add((p, q)); }
        }
        var shape = n.Shape + ""; float joint = Place2(e1, d1, true).DistanceTo(Place2(e2, d2, false)); l.QueueFree(); pr.QueueFree(); vr.QueueFree(); Life.OldJoints = false; return (shape, joint, free, past, cars.Count, left.Count, gone.Count, hit.Count);
        Vector2 Place2(RoadEdge e, byte w, bool end) => e.C.At(end ? w == 0 ? e.Length - e.CutB : e.CutA : w == 0 ? e.CutA : e.Length - e.CutB);
    }
}