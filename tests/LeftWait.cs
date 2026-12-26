using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>
/// Cars that went into a junction to turn left and stay there after their light has changed. Without --city: a made corner, an avenue across a one-way street and across a street, old rule and new. --city file, --a street --b street (that corner) or the busiest signals, --hour 17, --spots 2, --first 0, --secs 40, --old 1 (the rule up to 4.4), --why 1.
/// </summary>
public partial class LeftWait : Node3D
{
    Game _g; City _c; int _bad; SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); static float Num(string a, string or) => float.Parse(ShotRig.Arg(a, or), System.Globalization.CultureInfo.InvariantCulture); static Vector2 P(Car v) => new(v.Pos.X, v.Pos.Z);
    public override async void _Ready() { try { await All(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "LEFTS GO" : $"{_bad} PROBLEMS"); GetTree().Quit(); }
    async Task All()
    {
        if (ShotRig.Arg("city", "") == "") { Made(); return; } string file = ShotRig.Arg("city"), a = ShotRig.Arg("a", ""), b = ShotRig.Arg("b", ""); bool old = ShotRig.Arg("old", "0") == "1", why = ShotRig.Arg("why", "0") == "1"; Life.OldLefts = old; Game.TestCity = () => SaveGame.Load(file); _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); _c = _g.City; while (_c.Current is { } m) _c.Answer(m, 0); _c.Paused = false; _g.HoldHour = Num("hour", "17"); _c.Speed = 1;
        for (int i = 0; i < 2000 && !_c.Counted; i++) await Frame(); bool Is(RoadEdge e, string s) => e.Name?.Contains(s, StringComparison.OrdinalIgnoreCase) == true;
        var all = _c.Net.Nodes.Values.Where(n => n.Control == NodeControl.Signals && n.Legs.Length > 3 && !n.Legs.Any(l => l.E.T.Fast || l.E.T.IsRamp)); all = a != "" ? all.Where(n => n.Edges.Any(e => Is(e, a)) && n.Edges.Any(e => Is(e, b))) : all.OrderByDescending(n => n.Legs.Sum(l => l.E.TotalCars)); int lefts = 0, late = 0, gone = 0, touch = 0; float worst = 0, sum = 0;
        foreach (var n in all.Skip((int)Num("first", "0")).Take((int)Num("spots", "2")).ToList())
        {
            _g.Rig.Focus = new Vector3(n.P.X, _c.Hf.Sample(n.P.X, n.P.Y), n.P.Y); _g.Rig.Dist = 130; _g.Rig.Pitch = 1; _g.Rig.Yaw = 0.3f; _g.Rig.Jump(); var since = new Dictionary<Car, float>(); var told = new HashSet<Car>(); var seen = new HashSet<Car>(); var hit = new HashSet<(Car, Car)>(); double t = 0; float secs = Num("secs", "40"), most = 0; int l0 = lefts, late0 = late;
            while (t < secs + 5)
            {
                await Frame(); float dt = (float)Math.Min(0.1, GetProcessDeltaTime()); t += dt; while (_c.Current is { } m) _c.Answer(m, 0); if (_c.Paused) _c.Paused = false; if (t < 5) continue; var inside = _g.Life.Cars.Where(v => v.Crossing && v.Node == n && !v.Gone).ToList();
                foreach (var v in inside)
                {
                    if (v.Turn > -0.6f || SignalPhase.State(n, v.From) != 2) continue; if (seen.Add(v)) lefts++; since[v] = since.GetValueOrDefault(v) + dt; if (since[v] < 8) continue;
                    if (told.Add(v)) { late++; if (why) GD.Print($"       {v.Kind} in {v.U:0.0} of {v.L:0.0} m, creeps {v.Creep}, holds at {v.HoldU:0.0}, lane {v.NextLane} of road {v.T.Edges[Math.Min(v.I + 1, v.T.Edges.Length - 1)]}; others inside: {string.Join("; ", inside.Where(o => o != v).Select(o => $"{o.Kind} from {o.From} to {o.To}.{o.NextLane} {(o.To == v.To ? "same way out" : "")} {o.U:0.0}/{o.L:0.0} v {o.V:0.0} stuck {o.Stuck:0}"))}"); }
                }
                foreach (var v in since.Keys.ToList()) if (!inside.Contains(v)) { most = Math.Max(most, since[v]); sum += since[v]; if (v.Gone) gone++; since.Remove(v); }
                for (int i = 0; i < inside.Count; i++) for (int j = i + 1; j < inside.Count; j++) { var p = inside[i]; var q = inside[j]; if (p.From == q.From || P(p).DistanceTo(P(q)) > (p.Len + q.Len) * 0.5f || hit.Contains((p, q))) continue; bool meet = false; for (float x = -p.Len / 2 + 0.7f; x < p.Len / 2 - 0.5f && !meet; x += 0.6f) for (float y = -q.Len / 2 + 0.7f; y < q.Len / 2 - 0.5f && !meet; y += 0.6f) meet = (p.Pos + p.Dir * x).DistanceTo(q.Pos + q.Dir * y) < 1.3f; if (meet) { hit.Add((p, q)); if (why) GD.Print($"       touch: {p.Kind} at {p.V:0.0} from {p.From} and {q.Kind} at {q.V:0.0} from {q.From}, creeps {p.Creep} {q.Creep}"); } }
            }
            foreach (var x in since.Values) { most = Math.Max(most, x); sum += x; } worst = Math.Max(worst, most); touch += hit.Count; GD.Print($"   ({n.P.X:0},{n.P.Y:0}) {string.Join(" / ", n.Legs.Select(l => l.E.Name).Distinct())}: {lefts - l0} still turning left when the light had changed, {late - late0} of them over 8 s, longest {most:0} s, {hit.Count} touch");
        }
        GD.Print($"TOTAL {(old ? "old" : "new")}: {lefts} finished a left turn after the light, {late} took over 8 s, longest {worst:0} s, {sum / Math.Max(1, lefts):0.0} s on average, {gone} vanished, {touch} touch"); if (lefts == 0) GD.Print("NOT COVERED: nobody"); if (!old && worst > 15) { _bad++; GD.Print("BAD  somebody just sits there"); }
    }

    void Made()
    {
        if (ShotRig.Arg("part", "caught") == "caught") // Somebody drives in to turn left on yellow: how long do they stand inside the junction while the others have green?
        foreach (var (kind, full) in new[] { (RoadKind.OneWay, false), (RoadKind.OneWay, true), (RoadKind.Road, false), (RoadKind.Road, true) })
        {
            var was = Corner(kind, true, full, true); var now = Corner(kind, false, full, true); foreach (var (n, g) in new[] { ("old", was), ("new", now) }) GD.Print($"   in on yellow, {kind}{(full ? " full" : "")} {n}: {g.kept} cars, stood inside for {g.sum / Math.Max(1, g.kept):0.0} s on average, {g.worst:0} s at most, {g.late} over 8 s; {g.all} cars through, {g.gone} vanished, {g.touch} touch");
            if (now.kept < 5) { _bad++; GD.Print("BAD  nobody was caught"); } bool ok = now.sum / Math.Max(1, now.kept) < 4 && now.worst < 20 /* one green of those coming the other way */ && now.gone == 0 && now.touch <= was.touch; if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} in on yellow, {kind}{(full ? " full" : "")}: they get out soon");
        }
        if (ShotRig.Arg("part", "") == "caught") return;
        foreach (var (kind, slow) in new[] { (RoadKind.OneWay, false), (RoadKind.OneWay, true), (RoadKind.Road, false), (RoadKind.Road, true) })
        {
            var was = Corner(kind, true, slow); var now = Corner(kind, false, slow); foreach (var (n, g) in new[] { ("old", was), ("new", now) }) GD.Print($"   {kind}{(slow ? " full" : "")} {n}: {g.lefts} turned left, {g.kept} of them after the light had changed; stood there for {g.worst:0} s at most, {g.sum / Math.Max(1, g.kept):0.0} s on average, {g.late} times over 8 s; {g.all} cars through, {g.gone} vanished, {g.touch} touch");
            void Check(string s, bool ok) { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {kind}: {s}"); }
            if (was.late == 0 && was.worst < 8) GD.Print($"NOTE {kind}: the old rule kept nobody waiting here"); Check("somebody turns left after the light", now.kept > 3); Check("nobody just sits there", now.late <= was.late && now.worst <= Math.Max(8, was.worst * 0.7f)); Check("nobody touches", now.touch <= was.touch); /* this left lane gets more cars than it can take, so some always give up after two minutes; how many is chance (9 to 90, with either rule) */ Check("as many cars get through", now.all >= was.all * 0.95f);
        }
    }

    /// <summary>An avenue from north to south, a street from west to east, everybody comes all the time. Half of the inner lane from the north turns left, to the east, where those from the west also go.</summary>
    (int lefts, int kept, float worst, float sum, int late, int all, int gone, int touch) Corner(RoadKind kind, bool old, bool slow, bool caught = false)
    {
        const float X = 4096, Z = 4096, Dt = 0.05f; Vector2 Q(float x, float z) => new(X + x, Z + z); var c = Checks.Flat(); Vector2 N0 = slow ? Q(-130, -270) : Q(0, -300), S0 = slow ? Q(130, 270) : Q(0, 300), W0 = Q(-300, 0), E0 = Q(300, 0); /* and the avenue comes in at an angle: whoever turns left waits right behind the crosswalk */ SimTest.Road(c, RoadKind.Avenue, N0, S0); SimTest.Road(c, kind, W0, E0); var n = c.Net.NearestNode(Q(0, 0), 5, q => q.Legs.Length == 4) ?? throw new Exception("no corner"); if (n.Control != NodeControl.Signals) throw new Exception("no signals: " + n.Control);
        RoadEdge Arm(float x, float z) => n.Edges.OrderBy(e => (e.A == n ? e.B : e.A).P.DistanceTo(Q(x, z))).First(); var (no, so, we, ea) = (Arm(0, -300), Arm(0, 300), Arm(-300, 0), Arm(300, 0));
        var b = c.PlaceFree(Look.WalkUp, 3, 2, 5, Q(-700, -700), 0, 4, 4, false); b.Homes = 60; b.Capacity = 200; b.Occupancy = 1; b.State = BuildState.Active; c.FinishAll(); c.Speed = 1; c.Paused = false; Life.OldLefts = old; var pr = new PedRenderer(); AddChild(pr); var vr = new VehicleRenderer(); AddChild(vr); var l = new Life(); AddChild(l); l.Init(c, pr, vr); l.Empty = true; int id = 0;
        int south = Array.FindIndex(n.Legs, q => q.E == so), north = Array.FindIndex(n.Legs, q => q.E == no), east = Array.FindIndex(n.Legs, q => q.E == ea); byte In(RoadEdge e) => (byte)(e.B == n ? 0 : 1); byte Out(RoadEdge e) => (byte)(e.A == n ? 0 : 1); Car Put(RoadEdge from, RoadEdge to, int lane, float v0) { var v = l.Put(People.Of(c, b, id++ % 200), new Trip { Edges = new[] { from.Id, to.Id }, Dirs = new[] { In(from), Out(to) }, Mode = Mode.Car, Purpose = Purpose.Work, Weight = 1 }, VehicleKind.Sedan, 0, 12, lane); if (v != null) v.V = v0; return v; }
        var whys = new Dictionary<string, int>(); var face = new Dictionary<Car, float>(); var holds = new List<float>(); int was_ = 0; var stuck = new Dictionary<Car, float>(); var next = new float[8]; var since = new Dictionary<Car, float>(); var lefts = new HashSet<Car>(); var through = new HashSet<Car>(); var gone = new HashSet<Car>(); var hit = new HashSet<(Car, Car)>(); var told = new HashSet<Car>(); float worst = 0, sum = 0; int late = 0, kept = 0;
        for (float t = 0; t < 1500; t += Dt)
        {
            void Come(int k, RoadEdge from, RoadEdge to, int lane, float every) { if (t < next[k]) return; next[k] = t + (Put(from, to, lane, 9) != null ? every : 0.5f); }
            if (!caught) Come(0, no, ea, 0, 6); else { int now = SignalPhase.State(n, north); if (now == 1 && was_ == 0 && !l.Cars.Any(v => v.I == 0 && v.Edge == no.Id && v.Lane == 0)) { float cut = n.Legs[north].Cut; if (l.Put(People.Of(c, b, id++ % 200), new Trip { Edges = new[] { no.Id, ea.Id }, Dirs = new[] { In(no), Out(ea) }, Mode = Mode.Car, Purpose = Purpose.Work, Weight = 1 }, VehicleKind.Sedan, 0, no.Length - cut - 2.6f, 0) is { } v) { stuck[v] = 0; } } was_ = now; } Come(1, no, so, 1, 6); Come(2, so, no, 0, 4); Come(3, so, no, 1, 4); Come(4, we, ea, 0, 4); if (we.T.Lanes(In(we)) > 1) Come(5, we, ea, 1, 4);
            if (slow) foreach (var v in l.Cars) if (v.Crossing && v.Node == n && v.From == south) v.V = Math.Min(v.V, 6); /* a full junction: those from the other side roll through it slowly */ SignalPhase.Time += Dt; l.Step(Dt, new Vector3(X, 14, Z), new Vector3(X, 120, Z + 100), 900, 0); var inside = l.Cars.Where(v => v.Crossing && v.Node == n && !v.Gone).ToList();
            foreach (var v in l.Cars) if (v.Fade > 0 && (v.Crossing || v.I == 0) && gone.Add(v)) { string y = $"{v.FadeWhy} {(v.Crossing ? "inside" : v.Edge == no.Id ? "north" : v.Edge == so.Id ? "south" : v.Edge == we.Id ? "west" : "east")} lane {v.Lane} wants {v.Want} for {v.For} why {v.Why} {(v.Edge == no.Id || v.Edge == so.Id ? $"{(int)(v.S / 40) * 40} m" : "")}"; whys[y] = whys.GetValueOrDefault(y) + 1; }
            if (caught) { foreach (var v in stuck.Keys.ToList()) if (v.I == 0 && !v.Gone && v.Crossing && v.V < 0.3f) { float s = stuck[v] += Dt; if (s > 8 && told.Add(v)) late++; if (ShotRig.Arg("why", "0") == "1" && s > 6 && (int)(s / Dt) % 80 == 0) GD.Print($"       {t:0} s, waits {s:0} s, {(v.Crossing ? $"inside {v.U:0.0}/{v.L:0.0}, creeps {v.Creep}, holds {v.HoldU:0.0}, stuck {v.Stuck:0.0}" : "at the line")} lane {v.Lane}>{v.NextLane} for {v.For} why {v.Why} room {v.Room:0.0} by {(v.By == null ? "-" : $"{v.By.From}>{v.By.To} {v.By.Crossing} v {v.By.V:0.0}")}; light own {SignalPhase.State(n, north)} other {SignalPhase.State(n, south)}; inside {string.Join("; ", l.Cars.Where(o => o != v && o.Crossing && !o.Gone).Select(o => $"{o.From}>{o.To}.{o.NextLane} {o.U:0}/{o.L:0} v {o.V:0.0}"))}"); worst = Math.Max(worst, s); } kept = stuck.Count; sum = stuck.Values.Sum(); } foreach (var v in inside) { through.Add(v); if (caught) continue; if (v.From != north || v.To != east) continue; if (lefts.Add(v)) holds.Add(v.HoldU); if (SignalPhase.State(n, v.From) != 2) continue; if (!since.ContainsKey(v)) kept++; float s = since[v] = since.GetValueOrDefault(v) + Dt; if (v.V < 0.3f) face[v] = face.GetValueOrDefault(v) + Dt; s = face.GetValueOrDefault(v); worst = Math.Max(worst, s); sum += v.V < 0.3f ? Dt : 0; if (s > 8 && told.Add(v)) { late++; if (ShotRig.Arg("why", "0") == "1") GD.Print($"       {(old ? "old" : "new")} {t:0} s: {v.U:0.0} of {v.L:0.0} m, creeps {v.Creep}, holds at {v.HoldU:0.0}; {string.Join("; ", inside.Where(o => o != v).Select(o => $"from {o.From} to {o.To}.{o.NextLane}{(o.To == v.To ? " same way" : "")} {o.U:0.0}/{o.L:0.0} at {o.V:0.0}, stuck {o.Stuck:0}"))}"); } }
            for (int i = 0; i < inside.Count; i++) for (int j = i + 1; j < inside.Count; j++) { var p = inside[i]; var q = inside[j]; if (p.From == q.From || P(p).DistanceTo(P(q)) > 5 || hit.Contains((p, q))) continue; bool meet = false; for (float x = -p.Len / 2 + 0.7f; x < p.Len / 2 - 0.5f && !meet; x += 0.6f) for (float y = -q.Len / 2 + 0.7f; y < q.Len / 2 - 0.5f && !meet; y += 0.6f) meet = (p.Pos + p.Dir * x).DistanceTo(q.Pos + q.Dir * y) < 1.3f; if (meet) hit.Add((p, q)); }
        }
        if (ShotRig.Arg("why", "0") == "1") GD.Print($"       holds at {string.Join(" ", holds.Select(q => $"{q:0.0}"))}; gone: {string.Join("; ", whys.Select(q => $"{q.Value} x {q.Key}"))}"); l.QueueFree(); pr.QueueFree(); vr.QueueFree(); Life.OldLefts = false; return (lefts.Count, kept, worst, sum, late, through.Count, gone.Count, hit.Count);
    }
}