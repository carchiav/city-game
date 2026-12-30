using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>
/// Highways of one to six lanes that part and join: which lane leads where, whether both halves begin on their own lanes, whether the asphalt is whole, whether saving and undo keep it, and how cars drive there.
/// --part rules|tool|cars|look (rules and tool when left out; look needs a window, --out folder), --only part of a name, --old 1 as up to 7.3.
/// </summary>
public partial class PartTest : Node3D
{
    int _bad; City _c; void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    static Vector2 P(float x, float z) => new(4096 + x, 4096 + z); SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    static bool Part(string p, bool always = true) => ShotRig.Arg("part") is "" or null ? always : ShotRig.Arg("part") == p; static bool Old => ShotRig.Arg("old") == "1";
    /// <summary>The road with all lanes, the one on the left and the one on the right, and what the lanes ought to do.</summary>
    readonly record struct Spot(string Name, int All, int Left, int Right, bool Joins, float Z, string Want, bool Lane = false);
    static readonly Spot[] Spots =
    {
        new("4 part into 2 and 2", 4, 2, 2, false, -2100, "0>L0 1>L1 2>R0 3>R1"),
        new("3 part into 2 and 1", 3, 2, 1, false, -1500, "0>L0 1>L1 2>R0"),
        new("3 part into 2 and 2", 3, 2, 2, false, -900, "0>L0 1>L1 1>R0 2>R1"),
        new("5 part into 3 and 2", 5, 3, 2, false, -300, "0>L0 1>L1 2>L2 3>R0 4>R1"),
        new("6 part into 2 and 4", 6, 2, 4, false, 300, "0>L0 1>L1 2>R0 3>R1 4>R2 5>R3"),
        new("4 go on, 2 leave from a merge lane", 4, 4, 2, false, 900, "0>L0 1>L1 2>L2 3>L3 3>R0 4>R1", true),
        new("2 and 2 become 4", 4, 2, 2, true, 1500, "L0>0 L1>1 R0>2 R1>3"),
        new("3 and 2 become 5", 5, 3, 2, true, 2100, "L0>0 L1>1 L2>2 R0>3 R1>4"),
        new("2 and 1 become 3", 3, 2, 1, true, 2700, "L0>0 L1>1 R0>2"),
        new("4 become 5 where a ramp comes in", 5, 4, 1, true, -2700, "L0>0 L1>1 L2>2 L3>3 R0>4"),
        new("5 become 4 where a ramp leaves", 5, 4, 1, false, -3300, "0>L0 1>L1 2>L2 3>L3 4>R0"),
        new("4 stay 4 and 2 leave", 4, 4, 2, false, 3300, "0>L0 1>L1 2>L2 2>R0 3>L3 3>R1"),
        new("2 and 2 become 5", 5, 2, 2, true, -3800, "L0>0 L1>1 L1>2 R0>3 R1>4"),
    };
    static IEnumerable<Spot> Some => Spots.Where(s => s.Name.Contains(ShotRig.Arg("only", "").Replace('_', ' ')));
    static RoadKind Kind(int lanes) => lanes switch { 1 => RoadKind.Ramp, 2 => RoadKind.HighwayNarrow, 3 => RoadKind.Highway, 4 => RoadKind.HighwayWide, 5 => RoadKind.Highway5, _ => RoadKind.Highway6 };

    // ---------------------------------------------------------------- built with the tool, as a player would
    RoadTool _tool; string _said; void Draw(int lanes, Vector2 a, Vector2 b)
    {
        _tool.Kind = Kind(lanes); _tool.Cancel(); foreach (var p in new[] { a, b }) { _tool.Hover(p, false); _tool.Click(p, true); _tool.Click(p, false); } _tool.Cancel();
    }
    void Tool() { var v = new RoadView(); AddChild(v); v.Init(_c.Net, _c.Hf); _tool = new RoadTool(_c, v, this, (x, k) => _said = x) { Mode = RoadMode.Straight }; }
    RoadNode Build(Spot s)
    {
        _said = null; int d = s.Joins ? -1 : 1; var at = P(0, s.Z); void Way(int lanes, Vector2 a, Vector2 b) { if (s.Joins) (a, b) = (b, a); Draw(lanes, a, b); }
        _tool.MergeSize = s.Lane ? MergeLane.Normal : 0; if (s.Left == s.All) { Way(s.All, P(-700 * d, s.Z), P(700 * d, s.Z)); } else { Way(s.All, P(-700 * d, s.Z), at); Way(s.Left, at, P(700 * d, s.Z)); }
        _tool.MergeSize = MergeLane.Normal; if (!s.Lane && s.Left == s.All) _tool.MergeSize = 0; Way(s.Right, at, P(560 * d, s.Z + 170)); return At(s);
    }
    RoadNode At(Spot s) => _c.Net.NearestNode(P(0, s.Z), 6, n => n.Legs.Length > 2);
    static string Say(RoadNode n)
    {
        if (Parting.At(n) is not { } p) return "no parting"; string Of(int id) => id == p.Left.Id ? "L" : id == p.Right.Id ? "R" : ""; var l = Enumerable.Range(0, n.Legs.Length).Where(i => n.Legs[i].CanArrive).SelectMany(i => LaneRules.Of(n, i));
        return string.Join(" ", l.OrderBy(k => Of(k.From)).ThenBy(k => k.Lane).ThenBy(k => Of(k.To)).ThenBy(k => k.Into).Select(k => $"{Of(k.From)}{k.Lane}>{Of(k.To)}{k.Into}"));
    }

    public override async void _Ready()
    {
        try { BuildingFactory.Init(); Parting.Old = Old; Parting.Tell = true; if (Part("rules")) await Rules(); if (Part("cars", false)) await Cars(); if (Part("look", false)) await Look(); } catch (Exception e) { Check("ran to the end", false, e.ToString()); }
        GD.Print(_bad == 0 ? "PARTINGS GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit();
    }

    async Task Rules()
    {
        _c = Checks.Flat(); _c.Free = true; Tool(); foreach (var s in Some)
        {
            var n = Build(s); if (n == null) { Check(s.Name, false, "not joined: " + _said); continue; } if (Parting.At(n) is not { } p) { Check(s.Name, false, $"is no parting: {string.Join(", ", n.Legs.Select(l => l.E.T.Name))}"); continue; }
            Check(s.Name, Say(n) == s.Want, $"{Say(n)}{(Say(n) == s.Want ? "" : " instead of " + s.Want)}, {n.Shape} {_said}"); var go = p.Joins ? p.Trunk.C.Dir(0) : p.Trunk.C.Dir(p.Trunk.Length);
            foreach (var (e, side) in new[] { (p.Left, -1), (p.Right, 1) })
            {
                float off = ((p.Joins ? e.C.B : e.C.A) - n.P).Dot(Curve2.RightOf(go)), edge = p.Trunk.T.Asphalt + (side > 0 ? p.Trunk.Extra(p.Joins ? 0 : p.Trunk.Length, 1) : 0), want = e.T == p.Trunk.T ? 0 : side * (edge - e.T.Asphalt); float turn = (p.Joins ? e.C.Dir(e.Length) : e.C.Dir(0)).AngleTo(go), r = 9999, len = 0; var x = e; var m = n;
                while (len < 330) { if (x.C.IsArc) r = Math.Min(r, x.C.R); len += x.Length; m = x.Other(m); if (m.Edges.Count != 2) break; var y = m.Edges.First(q => q != x); if (y.T != e.T) break; x = y; }
                Check($"   the {(side < 0 ? "left" : "right")} one begins on its own lanes", MathF.Abs(off - want) < 0.35f && MathF.Abs(turn) < 0.03f, $"{off:0.0} m from the middle, {want:0.0} wanted, {Mathf.RadToDeg(turn):0.0} degrees"); Check("   and bends gently", r > 170, $"tightest {r:0} m");
            }
            var road = new RoadBuf(); RoadMesher.Node(road, n); Check("   the asphalt is whole", road.I.Count % 3 == 0 && road.P.All(q => q.IsFinite()), $"{road.I.Count / 3} triangles, cut {string.Join(" ", n.Legs.Select(l => $"{l.Cut:0}"))}");
            var c2 = SaveGame.FromBytes(SaveGame.Bytes(_c)); var n2 = c2.Net.Nodes[n.Id]; Check("   the same after saving", Say(n2) == Say(n) && n2.Edges.Select(e => e.T.Kind).OrderBy(k => k).SequenceEqual(n.Edges.Select(e => e.T.Kind).OrderBy(k => k)), Say(n2)); var cap = new float[n.Legs.Length]; Junctions.Capacity(n, n.Legs.Select(l => l.CanArrive ? 900f : 0).ToArray(), cap); float all = cap.Sum(); Check("   and carries what its lanes carry", all > 700 * (s.Joins ? Math.Min(s.All, s.Left + s.Right) : Math.Min(s.All, 2 * Math.Min(s.Left, s.Right)) /* half of them go each way here, and the half with fewer lanes decides */) * 0.8f, $"{all:0} an hour for {s.All} lanes");
        }
        // One branch torn down: the other one and the road have no step between them, and undo brings the place back as it was.
        foreach (var s in Some)
        {
            var n = At(s); if (n == null || Parting.At(n) is not { } p) continue; string was = Say(n); var spot = n.P; _c.Bulldoze(City.RampOf(p.Right)); var left = _c.Net.NearestNode(spot, 6, x => x.Edges.Count == 2); float step = left == null ? 0 : left.Edges.Max(e => (e.A == left ? e.C.A : e.C.B).DistanceTo(left.P)), wide = left == null ? 0 : left.Edges.Max(e => e.T.Fwd) - left.Edges.Min(e => e.T.Fwd);
            Check($"{s.Name}: right half torn down", step < 0.35f, $"step {step:0.0} m where {wide} lanes end"); _c.Undo(); var back = At(s); Check("   and brought back by undo", back != null && Say(back) == was, back == null ? "nothing there" : Say(back)); if (back == null || Parting.At(back) is not { } p2) continue;
            var whole = new List<RoadEdge> { p2.Left }; var end = p2.Left.Other(back); while (end.Edges.Count == 2) { whole.Add(end.Edges.First(e => e != whole[^1])); end = whole[^1].Other(end); } _c.Bulldoze(whole); left = _c.Net.NearestNode(spot, 6, x => x.Edges.Count == 2); step = left == null ? 0 : left.Edges.Max(e => (e.A == left ? e.C.A : e.C.B).DistanceTo(left.P)); Check($"{s.Name}: left half torn down", left != null && step < 0.35f, $"step {step:0.0} m"); _c.Undo();
        }
        int edges = _c.Net.Edges.Count; _c.Undo(); Check("undo takes the last branch and its bends back in one step", _c.Net.Edges.Count < edges && At(Some.Last()) == null, $"{edges} pieces, then {_c.Net.Edges.Count}"); await Frame();
    }

    /// <summary>Cars through every place, on all lanes: they drive where their lane leads, nobody touches, nobody jerks aside.</summary>
    async Task Cars()
    {
        Engine.MaxFps = 60; Game.TestCity = () => Checks.Flat(); var g = new Game(); AddChild(g); while (g.Life == null || g.Busy) await Frame(); _c = g.City; _c.Free = true; while (_c.Current is { } m0) { _c.Answer(m0, 0); await Frame(); } g.HoldHour = 11; Tool();
        foreach (var s in Some)
        {
            var n = Build(s); if (n == null || Parting.At(n) is not { } p) { Check(s.Name, false, "not built " + _said); continue; }
            var house = _c.PlaceFree(CityGame.Look.ApartmentSlab, 5, 2, 7, P(-1500, s.Z + 100), 0, 4, 4, false); house.State = BuildState.Active; house.Occupancy = 1; for (int i = 0; i < 4; i++) await Frame();
            List<int> Line(RoadEdge e, RoadNode from) { var l = new List<int> { e.Id }; var x = e; var m = x.Other(from); while (m.Edges.Count == 2) { x = m.Edges.First(q => q != x); l.Add(x.Id); m = x.Other(m); } return l; }
            var trunk = Line(p.Trunk, n); var ways = new[] { Line(p.Left, n), Line(p.Right, n) }; Trip Way(int side) { var l = p.Joins ? Enumerable.Reverse(ways[side]).Concat(trunk) : Enumerable.Reverse(trunk).Concat(ways[side]); var a = l.ToArray(); return new Trip { Wealth = 2, Mode = Mode.Car, Purpose = Purpose.Work, Weight = 1, Edges = a, Dirs = new byte[a.Length] }; }
            g.Life.Empty = true; g.Life.Clear(); g.Rig.Focus = new Vector3(4096, 14, 4096 + s.Z); g.Rig.Dist = 500; g.Rig.Jump(); _c.Paused = false; _c.Speed = 2; double now = 0, next = 0, secs = double.Parse(ShotRig.Arg("secs", "60")); int turn = 0; var over = new Dictionary<string, int>(); var seen = new HashSet<Car>(); var touch = new HashSet<(Car, Car)>(); var speed = new List<float>(); var was = new Dictionary<Car, (Vector3 p, Vector3 d)>(); var spots = new Dictionary<string, int>(); float jerk = 0; int sharp = 0, frames = 0, wrong = 0, right = 0, put = 0; var before = new Dictionary<Car, (int edge, int lane)>(); int Arm(int edge) => Array.FindIndex(n.Legs, l => l.E.Id == edge);
            while (now < secs)
            {
                await Frame(); while (_c.Current is { } m) _c.Answer(m, 0); float dt = g.Life.Moved; if (dt <= 0) continue; now += dt; if (now > next) { next = now + 3.6 / s.All / 1.4; int side = turn % s.All < s.Left && !(s.Left == s.All && turn % 3 == 0) ? 0 : 1; var w = Way(side); int leg = 0; float from = 260; /* nearer to the camera, or it would be taken away at once */ while (leg + 1 < w.Edges.Length && from > _c.Net.Edges[w.Edges[leg]].Length - 5) from -= _c.Net.Edges[w.Edges[leg++]].Length; int lanes = _c.Net.Edges[w.Edges[leg]].T.Fwd; var v = g.Life.Put(People.Of(_c, house, turn % 60), w, turn % 14 == 0 ? VehicleKind.BoxTruck : VehicleKind.Sedan, leg, Math.Max(8, from), s.Left == s.All && side == 1 ? lanes - 1 - turn / 3 % 2 : turn * 7 % lanes); /* who leaves from a merge lane begins near it: nobody gets over four lanes in 260 m */ put += v != null ? 1 : 0; if (v != null) v.V = 26; turn++; }
                foreach (var v in g.Life.Cars)
                {
                    if (v.Gone) continue; if (MathF.Abs(v.Pos.X - 4096) < 350) { speed.Add(v.V); if (was.TryGetValue(v, out var b) && v.V > 8) { float yaw = MathF.Abs(MathF.Atan2(b.d.X * v.Dir.Z - b.d.Z * v.Dir.X, b.d.X * v.Dir.X + b.d.Z * v.Dir.Z)) / dt * v.V; frames++; if (yaw > 3.5f) { sharp++; string where = $"{(v.Pos.X - 4096) / 40:0} {(n.Edges.FirstOrDefault(e => e.Id == v.Edge) is { } on ? on == p.Trunk ? "T" : on == p.Left ? "L" : "R" : "-")}{v.Lane}{(v.Crossing ? "x" : "")} {v.Kind}"; spots[where] = spots.GetValueOrDefault(where) + 1; } jerk = Math.Max(jerk, yaw); } was[v] = (v.Pos, v.Dir); }
                    if (v.Crossing) continue; bool known = before.TryGetValue(v, out var a); before[v] = (v.Edge, v.Lane); if (!known || a.edge == v.Edge || Arm(a.edge) is not (>= 0 and var i0) || Arm(v.Edge) is not (>= 0 and var i1) || !seen.Add(v)) continue; bool ok = LaneRules.Of(n, i0).Any(k => k.Lane == a.lane && k.To == v.Edge && k.Into == v.Lane); if (ok) right++; else wrong++; string At(int leg, int lane) => $"{(n.Legs[leg].E == p.Left ? "L" : n.Legs[leg].E == p.Right ? "R" : "")}{lane}"; string w = $"{At(i0, a.lane)}>{At(i1, v.Lane)}"; over[w] = over.GetValueOrDefault(w) + 1;
                }
                var l = g.Life.Cars.Where(v => !v.Gone && MathF.Abs(v.Pos.X - 4096) < 350).ToList(); for (int i = 0; i < l.Count; i++) for (int j = i + 1; j < l.Count; j++) { var d = l[j].Pos - l[i].Pos; var go = l[i].Dir; float along = MathF.Abs(d.Dot(go)), side = MathF.Abs(d.X * -go.Z + d.Z * go.X); if (along < (l[i].Len + l[j].Len) * 0.5f - 0.3f && side < 1.5f) touch.Add((l[i], l[j])); }
            }
            GD.Print($"{s.Name}: {seen.Count} of {put} cars, {string.Join("  ", over.OrderBy(k => k.Key).Select(k => $"{k.Key} x{k.Value}"))}"); Check("   where their lane leads", right > 15 && wrong <= right * 0.03f, $"{wrong} of {right + wrong} not"); Check("   nobody touches", touch.Count == 0, $"{touch.Count} pairs"); Check("   smoothly", sharp <= frames * 0.004f, $"{sharp * 1000f / Math.Max(1, frames):0.0} in 1000 moments with a sharp pull aside, the most {jerk:0.0} m/s2{(sharp > frames * 0.004f ? "; 40 m from the middle x " + string.Join(", ", spots.OrderByDescending(k => k.Value).Take(8).Select(k => $"{k.Key}: {k.Value}")) : "")}"); Check("   without slowing", speed.Count > 0 && speed.Average() > 20, $"{(speed.Count > 0 ? speed.Average() : 0):0.0} m/s");
        }
    }

    /// <summary>Pictures of every place from above and from a driver's height.</summary>
    async Task Look()
    {
        string dir = ProjectSettings.GlobalizePath(ShotRig.Arg("out", "user://partings")); System.IO.Directory.CreateDirectory(dir); DisplayServer.WindowSetSize(new Vector2I(1600, 900)); Game.TestCity = () => Checks.Flat(); var g = new Game(); AddChild(g); while (g.Life == null || g.Busy) await Frame(); _c = g.City; _c.Free = true; while (_c.Current is { } m0) { _c.Answer(m0, 0); await Frame(); } _c.Paused = true; g.HoldHour = 12; g.Hud.Visible = false; Tool(); int no = 0;
        foreach (var s in Some)
        {
            no++; var n = Build(s); if (n == null) { Check(s.Name, false, "not joined: " + _said); continue; } int d = s.Joins ? -1 : 1; g.Rig.Focus = new Vector3(4096 + 45 * d, 14, 4096 + s.Z + 6); g.Rig.Dist = 150; g.Rig.Pitch = 1.25f; g.Rig.Yaw = 0; g.Rig.Jump(); await Shot($"{no} {s.Name}"); g.Rig.Focus = new Vector3(4096 + 110 * d, 14, 4096 + s.Z + 8); g.Rig.Dist = 330; g.Rig.Pitch = 0.75f; g.Rig.Jump(); await Shot($"{no} {s.Name}, wide");
        }
        async Task Shot(string name) { for (double t = 0; t < 1.3; t += GetProcessDeltaTime()) await Frame(); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(dir, name + ".png")); }
    }
}
