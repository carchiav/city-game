using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>Where a ramp joins or leaves a highway: no wall and no lamp on a lane, no hole in the road, whether the ramp is one long piece or many short ones, on the ground or on a bridge. On a made map, or in a saved city (--city file). With a window it takes pictures of each place (--out folder, --only 0,3 for some of them).</summary>
public partial class Ramps : Node3D
{
    int _bad; string _dir; Game _g; City _c; static bool Blind => DisplayServer.GetName() == "headless"; SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    async Task Shot(string n) { await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(_dir, n + ".png")); }
    public override async void _Ready() { try { await All(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "RAMPS GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }

    static City Make()
    {
        int at = 0; var c = Checks.Flat(); for (int z = 0; z < W.HN; z++) for (int x = 0; x < W.HN; x++) if (z * W.HStep - 4096 is > 1380 and var south) c.Hf.H[z * W.HN + x] = 24 + 6 * MathF.Sin(x * W.HStep / 90) + 0.02f * (south - 1380); c.Prepare(); /* the last three rows lie in the hills */ Vector2 P(float x, float z) => new(4096 + x, 4096 + z); void Build(string what, RoadKind k, List<Curve2> l, float e0, float e1) { var plan = c.Planner.Plan(l, RoadType.Of(k), e0, e1); if (c.BuildRoad(plan) == null) GD.Print($"BAD  {what}: {plan.Error}"); }
        // Each row: a highway from west to east and an S of bends that joins it, or leaves it, on its right-hand side.
        foreach (var (kind, on, parts, high) in new (RoadKind, bool, int, float)[] { (RoadKind.Highway1, true, 12, 0), (RoadKind.Highway1, false, 12, 0), (RoadKind.Highway2, true, 12, 0), (RoadKind.Highway2, false, 12, 0), (RoadKind.Highway, true, 12, 0), (RoadKind.Highway, false, 12, 0), (RoadKind.Highway1, false, 2, 0), (RoadKind.Highway2, true, 2, 0), (RoadKind.HighwayWide, false, 2, 0), (RoadKind.Highway1, true, 24, 0), (RoadKind.Highway2, false, 24, 0), (RoadKind.Highway1, false, 12, 9), (RoadKind.Highway2, true, 12, 9), (RoadKind.Highway, false, 12, 9), (RoadKind.Highway1, false, 24, 0), (RoadKind.Highway2, true, 2, 0), (RoadKind.Highway, true, 12, 0) })
        {
            float z = -2400 + 280 * at++; string what = $"{kind} {(on ? "on" : "off")} {parts} {high}"; Build(what, kind, new() { Curve2.Line(P(-700, z), P(700, z)) }, high, high);
            var l = new List<Vector2>(); for (int i = 0; i <= parts; i++) { float u = i / (float)parts; l.Add(P(-200 + 260 * u, z + 110 * (1 - u * u * (3 - 2 * u)))); } if (!on) l = l.Select(q => new Vector2(2 * 4096 - q.X, q.Y)).Reverse().ToList();
            var pieces = new List<Curve2>(); var d = parts == 2 ? new Vector2(1, 0) : (l[1] - l[0]).Normalized(); if (parts == 2) pieces = PathMaker.Biarc(l[0], d, l[2], d); else if (parts == 24) { var r = new Random(4); d = new(1, 0); pieces = PathMaker.Fit(l.Select((q, i) => (on ? i > 18 : i < 6) ? q : q + new Vector2((float)r.NextDouble() - 0.5f, (float)r.NextDouble() - 0.5f)).ToList(), d, d, 40); } /* drawn by hand */ else for (int i = 0; i + 1 < l.Count; i++) { var a = PathMaker.Tangent(l[i], d, l[i + 1]).Value; pieces.Add(a); d = a.Dir(a.Length); }
            Build(what + " ramp", RoadKind.Ramp, pieces, on ? 0 : high, on ? high : 0);
        }
        if (float.Parse(ShotRig.Arg("merge", "0")) is > 0 and var len) foreach (var n in c.Net.Nodes.Values.ToArray()) foreach (var r in City.RampsAt(n).ToArray()) { var why = c.SetMergeLane(n, r, len); GD.Print($"   merge lane at {n.Id}: {why ?? $"{MergeLane.Length(n, r):0} m"}"); }
        else if (ShotRig.Arg("old", "") == "") GD.Print($"   {c.RefitAll()} ramps moved to the outer lane");
        // Every highway becomes another one, and then one of them is taken back.
        if (ShotRig.Arg("wide", "") != "")
        {
            int k = 0; foreach (var id in c.Net.Edges.Values.Where(e => e.T.TakesMergeLane).Select(e => e.Id).ToArray()) if (c.Net.Edges.TryGetValue(id, out var e)) { var to = e.T.Kind switch { RoadKind.Highway1 => RoadKind.Highway2, RoadKind.Highway2 => RoadKind.Highway1, RoadKind.Highway => RoadKind.HighwayWide, _ => RoadKind.Highway }; if (c.UpgradeRoad(e, RoadType.Of(to), false, out var no)) k++; else GD.Print($"BAD  {e.T.Kind} {id}: {no}"); }
            string All() => string.Join(";", c.Net.Edges.Values.Select(e => $"{e.T.Kind} {e.C.A.X:0.0} {e.C.A.Y:0.0} {e.C.B.X:0.0} {e.C.B.Y:0.0} {e.Opt}").OrderBy(x => x)); string was = All(); var one = c.Net.Edges.Values.First(e => e.T.Kind == RoadKind.Highway2 && (e.A.Edges.Any(x => x.T.Kind == RoadKind.Ramp) || e.B.Edges.Any(x => x.T.Kind == RoadKind.Ramp))); bool ok = c.UpgradeRoad(one, RoadType.Of(RoadKind.HighwayWide), false, out _) && All() != was; c.Undo(); GD.Print($"   {k} pieces of highway changed"); GD.Print(ok && All() == was ? "ok   a change that moved a ramp is taken back" : "BAD  taking back a change leaves the roads different");
        }
        c.FinishAll(); return c;
    }

    /// <summary>The triangles that are really drawn around a place, sorted into squares of 4 m.</summary>
    sealed class Drawn
    {
        readonly Dictionary<(int, int), List<(Vector3 a, Vector3 b, Vector3 c, float surf, float kind)>> _at = new(); static int Q(float v) => (int)MathF.Floor(v / 4);
        public Drawn(IEnumerable<RoadEdge> edges)
        {
            var m = new RoadBuf(); var l = edges.ToList(); foreach (var e in l) RoadMesher.Edge(m, e, RoadMesher.EdgeFlags(e)); foreach (var n in l.SelectMany(e => new[] { e.A, e.B }).Distinct()) RoadMesher.Node(m, n);
            for (int i = 0; i < m.I.Count; i += 3) { var (a, b, c) = (m.P[m.I[i]], m.P[m.I[i + 1]], m.P[m.I[i + 2]]); for (int x = Q(MathF.Min(a.X, MathF.Min(b.X, c.X))); x <= Q(MathF.Max(a.X, MathF.Max(b.X, c.X))); x++) for (int z = Q(MathF.Min(a.Z, MathF.Min(b.Z, c.Z))); z <= Q(MathF.Max(a.Z, MathF.Max(b.Z, c.Z))); z++) { if (!_at.TryGetValue((x, z), out var t)) _at[(x, z)] = t = new(); t.Add((a, b, c, m.Uv2[m.I[i]].X, m.C0[m.I[i] * 4])); } }
        }
        /// <summary>What covers a point seen from above: the highest asphalt, and the highest concrete.</summary>
        public (float road, float wall, bool flicker) Over(Vector2 p, float below)
        {
            float road = -999, wall = -999, what = 0; bool flicker = false; if (_at.TryGetValue((Q(p.X), Q(p.Y)), out var l)) foreach (var (a, b, c, surf, kind) in l)
            {
                float den = (b.Z - c.Z) * (a.X - c.X) + (c.X - b.X) * (a.Z - c.Z); if (MathF.Abs(den) < 1e-5f) continue; float u = ((b.Z - c.Z) * (p.X - c.X) + (c.X - b.X) * (p.Y - c.Z)) / den, v = ((c.Z - a.Z) * (p.X - c.X) + (a.X - c.X) * (p.Y - c.Z)) / den; if (u < -1e-4f || v < -1e-4f || u + v > 1.0001f) continue; float y = u * a.Y + v * b.Y + (1 - u - v) * c.Y; if (y > below) continue;
                if (surf is RoadMesher.SAsphalt or RoadMesher.SPlain) { float w = surf == RoadMesher.SPlain ? -1 : kind; if (MathF.Abs(y - road) < 0.008f) flicker |= w != what; else if (y > road) { road = y; flicker = false; what = w; } } else if (surf == RoadMesher.SConcrete) wall = Math.Max(wall, y);
            }
            return (road, wall, flicker);
        }
    }

    async Task All()
    {
        _dir = ProjectSettings.GlobalizePath(ShotRig.Arg("out", "user://ramps")); System.IO.Directory.CreateDirectory(_dir); if (!Blind) { DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.NoFocus, true); DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1600, 900)); }
        string file = ShotRig.Arg("city", ""); Game.TestCity = () => file != "" ? SaveGame.Load(file) : Make(); _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); _c = _g.City; while (_c.Current is { } m) _c.Answer(m, 0); _g.HoldHour = 10; _c.Speed = 1; _c.Paused = true; _g.Hud.Visible = false; _g.Life.Empty = true; if (file != "") { int raised = _c.Net.Edges.Values.Count(e => e.AnyBridge), poke = _c.Buildings.Values.Count(b => b.Civic == null && _c.Pierces(b)); Check("no building sticks through a raised road", poke == 0, $"{poke} of {_c.Buildings.Count}, {raised} raised roads"); if (ShotRig.Arg("under", "") != "" && !Blind) { int k0 = 0; foreach (var e in _c.Net.Edges.Values.Where(e => e.AnyBridge && e.T.Fast).OrderByDescending(e => _c.BuildingsIn(new Rect2(e.C.At(e.Length / 2), Vector2.Zero).Grow(120)).Count()).Take(4)) { { var em = e.C.At(e.Length / 2); _g.Rig.Focus = new Vector3(em.X, e.HeightAt(e.Length / 2), em.Y); } _g.Rig.Dist = 110; _g.Rig.Pitch = 0.5f; var ed = e.C.Dir(e.Length / 2); _g.Rig.Yaw = MathF.Atan2(ed.X, ed.Y) + 0.6f; _g.Rig.Jump(); for (int i = 0; i < 140; i++) await Frame(); await Shot($"under{k0++}"); } return; } } if (int.TryParse(ShotRig.Arg("edge", ""), out int which) && _c.Net.Edges.TryGetValue(which, out var we)) { foreach (var x in new[] { we.A, we.B }) GD.Print($"   road {we.Id} {we.T.Kind} {we.Length:0.0} m, cuts {we.CutA:0.0} {we.CutB:0.0}; end at {x.P.X:0.0}, {x.P.Y:0.0}: {x.Shape} {x.Control} {string.Join(" | ", x.Legs.Select(l => $"{l.E.T.Kind} {l.E.Id} {l.E.Length:0} m gap {l.Gap:0.00} cut {l.Cut:0.0} fillet {l.HasFillet} turn {Mathf.RadToDeg(l.Angle):0}"))}"); if (!Blind) { _g.Rig.Focus = we.B.Pos; _g.Rig.Dist = 70; _g.Rig.Pitch = 1.1f; _g.Rig.Jump(); for (int i = 0; i < 90; i++) await Frame(); await Shot("edge"); } return; } if (file != "" && float.Parse(ShotRig.Arg("merge", "0")) is > 0 and var ml) { _c.Free = true; foreach (var n in _c.Net.Nodes.Values.ToArray()) foreach (var r in City.RampsAt(n).ToArray()) if (_c.Net.Edges.ContainsKey(r.Id)) { var why = _c.SetMergeLane(n, r, ml); if (MergeLane.At(n, r, out bool jn, out var me, out int mw, out _)) GD.Print($"   merge lane at {n.Id}: {why ?? "ok"}, {me.T.Kind} {me.Id} {me.Length:0.0} m way {mw} joins {jn} tapers {me.Tapers} cuts {me.CutA:0.0} {me.CutB:0.0}; {string.Join(" | ", n.Legs.Select(l => $"{l.E.T.Kind} {l.E.Id} gap {l.Gap:0.00} cut {l.Cut:0.0} fillet {l.HasFillet} turn {Mathf.RadToDeg(l.Angle):0}"))}"); } }
        var nodes = _c.Net.Nodes.Values.Where(n => n.Shape == JunctionShape.Merge && n.Legs.Any(l => l.E.T.Kind == RoadKind.Ramp) && n.Legs.Any(l => l.E.T.Fast && l.E.T.Kind != RoadKind.Ramp)).ToList(); Check("there are places where a ramp joins", nodes.Count > 0, $"{nodes.Count}"); int wide = 0, narrow = 0, gaps0 = 0, joined = 0, kinks = 0; string tight = ""; int k = 0, all = 0, walls = 0, holes = 0, lamps = 0, twice = 0, buried = 0; string worst = "", hole = "", both = "", soil = "", only = ShotRig.Arg("only");
        foreach (var n in nodes)
        {
            // Every lane near by, looked at from above: asphalt under it, and no wall over it.
            var near = RoadMesher.Around(n).ToList(); var drawn = new Drawn(near); int stand = 0, open = 0; foreach (var e in near)
            {
                float from = e.T.Divided ? e.T.MedianHalf : 0, to = e.T.OneWay ? e.T.Fwd * e.T.LaneW / 2 : from + e.T.Fwd * e.T.LaneW; for (float s = 0.37f; s < e.Length; s += 0.413f) { var mid = e.C.At(s); if (mid.DistanceTo(n.P) > 170 || s < e.CutA && e.A.Shape != JunctionShape.Merge || s > e.Length - e.CutB && e.B.Shape != JunctionShape.Merge) continue; /* where it meets a street there may be a median */ for (float x = from + 0.02f; x <= to + Math.Max(e.Extra(s, 1), e.Extra(s, -1)); x += 0.35f) foreach (int sd in new[] { -1, 1 }) { if (x > to && x > to + e.Extra(s, sd) - 0.4f) continue; all++; var p = e.C.Offset(s, x * sd); float y = e.HeightAt(s); var (road, wall, flicker) = drawn.Over(p, y + 2); float g = _c.Hf.Sample(p.X, p.Y); if (g > road + 0.02f) { buried++; if (soil.Length < 300) soil += $"place {k}, {e.T.Kind} {e.Id} at {s:0.0} of {e.Length:0}, {x * sd:0.0} m, {g - road:0.00} over {road:0.0} bridge {e.BridgeAt(s)}; "; } if (flicker) { twice++; if (both.Length < 400) both += $"place {k}, {e.T.Kind} {e.Id} at {s:0.0} of {e.Length:0}, {x * sd:0.0} m; "; } if (road < y - 0.5f) { holes++; if (hole == "") hole = $"{e.T.Kind} {e.Id} at {s:0} of {e.Length:0}, {x * sd:0.0} m"; } if (wall > y + 0.06f && wall > road + 0.02f && !near.Any(f => f.T.Divided && MathF.Abs(f.C.Lateral(p, out _)) < 0.45f)) { /* the barrier down the middle of a highway belongs there */ stand++; if (worst == "") worst = $"place {k}, {e.T.Kind} {e.Id} at {s:0.0} of {e.Length:0}, {x * sd:0.0} m, {wall - y:0.00} high"; } } }
                var gaps = RoadMesher.Openings(e); if (gaps != null) foreach (var (a, b, _) in gaps) open += (int)MathF.Round(b - a);
            }
            foreach (var mm in _g.FindChildren("*", "MultiMeshInstance3D", true, false).OfType<MultiMeshInstance3D>()) { if (mm.GetParent() is not RoadView || mm.Multimesh is not { InstanceCount: > 0 } mu || mu.UseCustomData || mu.Mesh.GetAabb().Size.Y is < 7.5f or > 10) continue; for (int i = 0; i < mu.InstanceCount; i++) { var q = mm.Position + mu.GetInstanceTransform(i).Origin; var p = new Vector2(q.X, q.Z); if (p.DistanceTo(n.P) < 170) foreach (var e in near) { float s = e.C.Closest(p, out float d); if (s > 0.1f && s < e.Length - 0.1f && d < e.T.Asphalt && !(e.T.Divided && d < 0.5f)) { lamps++; GD.Print($"   a lamp {d:0.0} m from the middle of {e.T.Kind} {e.Id}"); } } } }
            // A merge lane keeps its full width from one end to where the ramp has taken over.
            foreach (var r in City.RampsAt(n)) if (MergeLane.Length(n, r) > 1 && MergeLane.At(n, r, out bool joins, out var me, out int mw, out _))
            {
                var past = n.Legs.First(l => l.E.T == me.T && l.E != me); float e0 = me.T.LaneOffset(me.T.Lanes(mw)) - me.T.LaneW / 2; int side = (past.AtStart ? 1 : -1) * (joins ? -1 : 1) > 0 == past.AtStart ? 1 : -1; side = past.E.C.Lateral(r.C.At(joins ? Math.Max(0, r.Length - 40) : Math.Min(40, r.Length)), out _) > 0 ? 1 : -1; int mside = mw == 0 ? 1 : -1;
                void Look(RoadEdge e, int sd, float s) { float y = e.HeightAt(s); for (float x = 0.15f; x <= me.T.LaneW + 0.15f; x += 0.3f) { wide++; var (road, wall, _) = drawn.Over(e.C.Offset(s, (e0 + x) * sd), y + 3); if (road < y - 0.4f || wall > road) { narrow++; if (tight == "") tight = $"place {k}, {e.T.Kind} {e.Id} at {s:0.0} of {e.Length:0}, {x:0.0} m into the lane"; } } }
                for (float s = 0.4f; s < past.Cut - 5; s += 1.3f) Look(past.E, side, past.AtStart ? s : past.E.Length - s); for (float s = 0.4f; s < me.Length; s += 1.7f) if (me.MergeOpen(mw, mw == 0 ? s : me.Length - s) > 0.99f) Look(me, mside, s);
            }
            // The ramp flows out of the outer lane: same direction, same outer edge, and one wall that never stops or jumps.
            foreach (var r in n.Legs) if (r.E.T.Kind == RoadKind.Ramp && MergeLane.Tie(n, r.E) is { } tie)
            {
                float turn = Mathf.RadToDeg(MathF.Acos(Math.Clamp(MathF.Abs(r.Dir(0).Dot(tie.Dir)), 0, 1))), step = r.At(0).DistanceTo(tie.At); int sd = (r.At(0) - n.P).Dot(r.Right(0)) > 0 ? 1 : -1; float a = r.E.T.Asphalt; int miss = 0; string where = ""; for (float s = 0.5f; s < Math.Min(r.Cut + 15, r.E.Length - 12); s += 0.5f) { bool wall = false; foreach (float x in new[] { 0.25f, 0.35f, 0.45f }) { var (_, up, _) = drawn.Over(r.Off(s, sd * (a + x)), r.Y(s) + 3); wall |= up > r.Y(s) + 0.4f; } if (!wall) { miss++; if (where == "") where = $" from {s:0.0} m"; } }
                gaps0 += miss; joined++; if (turn > 1.5f || step > 0.4f) kinks++; float tight1 = 999; var x0 = r.E; var at0 = n; float gone = 0; while (gone < 400) { if (x0.C.IsArc && MathF.Abs(x0.C.Sweep) > 0.03f) tight1 = Math.Min(tight1, x0.C.R); gone += x0.Length; at0 = x0.Other(at0); if (at0.Edges.Count != 2) break; var y0 = at0.Edges[0] == x0 ? at0.Edges[1] : at0.Edges[0]; if (y0.T != x0.T) break; x0 = y0; }
                GD.Print($"   {k}: ramp {r.E.Id} leaves at {turn:0.0} degrees, {step:0.0} m beside its lane, tightest bend {tight1:0} m, {gone:0} m long, {miss} spots without a wall{where}");
            }
            walls += stand; var ramp = n.Legs.First(l => l.E.T.Kind == RoadKind.Ramp); GD.Print($"   {k}: {string.Join(", ", n.Legs.Select(l => $"{l.E.T.Kind} {l.E.Length:0} m, cut {l.Cut:0.0}"))}, control {n.Control}, {(near.Any(e => e.AnyBridge) ? "bridge" : "ground")}; {stand} spots with a wall on a lane, {open} m left open");
            if (!Blind && (only == "" || only.Split(',').Contains($"{k}")))
            {
                // The place where the two walls meet: from the driver's side, close, straight down, and from far away.
                var d = ramp.Dir(Math.Min(20, ramp.E.Length)); float side = MathF.Sign(near.Where(e => e.T.Kind == RoadKind.Ramp).Sum(e => d.Cross(e.C.At(e.Length / 2) - n.P))); var tip = n.P + d * 45; float best = 1e9f; foreach (var e in near.Where(e => e.T.Kind != RoadKind.Ramp)) if (RoadMesher.Openings(e) is { } gaps) foreach (var (a, b, _) in gaps) foreach (float s in new[] { a, b }) if ((e.C.At(s) - n.P).Dot(d) is > 3 and var on && on > (best > 1e8f ? 0 : best)) { best = on; tip = e.C.At(s); }
                float yaw = MathF.Atan2(-d.X, -d.Y); foreach (var (name, dist, pitch, turn, back) in new[] { ("a", 75f, 0.7f, 0.5f, 18f), ("b", 24f, 0.42f, 0.55f, 0f), ("c", 24f, 0.5f, -2.3f, 0f), ("d", 60f, 1.5f, 0f, 12f), ("e", 300f, 0.6f, 0.5f, 20f) }) { var f = tip - d * back; _g.Rig.Focus = new Vector3(f.X, n.Y, f.Y); _g.Rig.Dist = dist; _g.Rig.Pitch = pitch; _g.Rig.Yaw = yaw - side * turn; _g.Rig.Jump(); for (int i = 0; i < 14; i++) await Frame(); await Shot($"{k:00}{name}"); }
            }
            k++;
        }
        if (ShotRig.Arg("old", "") == "") Check("ramps flow out of the outer lane", kinks == 0, $"{kinks} of {joined} at an angle or beside it"); if (ShotRig.Arg("old", "") == "") Check("the outer wall runs on into the ramp", gaps0 == 0, $"{gaps0} spots without"); Check("no wall stands on a lane", walls == 0, $"{walls} of {all} spots; {worst}"); Check("merge lanes keep their full width", narrow == 0, $"{narrow} of {wide} spots; {tight}"); Check("no hole in the road", holes == 0, $"{holes}; {hole}"); Check("no lamp stands on a road", lamps == 0, $"{lamps}"); Check("no ground over the road", buried == 0, $"{buried} of {all} spots; {soil}"); Check("no two surfaces at the same height", twice < all / 20000, $"{twice} of {all} spots; {both}");
    }
}
