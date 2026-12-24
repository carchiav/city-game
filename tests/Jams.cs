using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>Knots that can't come undone by waiting: two cars turning left across each other's line, a full exit, a trip to the far side of a median. Who gives way, does the line behind them get through, and does anybody cross a median?</summary>
public partial class Jams : Node3D
{
    static readonly Vector2 P = new(4096, 4096); Game _g; City _c; string _dir; int _bad; SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    static bool Blind => DisplayServer.GetName() == "headless"; async Task Shot(string n) { if (Blind) return; await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(_dir, n + ".png")); }
    void Look_(Vector2 p, float dist, float pitch = 1.1f, float yaw = 0) { _g.Rig.Focus = new Vector3(p.X, 14, p.Y); _g.Rig.Dist = dist; _g.Rig.Pitch = pitch; _g.Rig.Yaw = yaw; _g.Rig.Jump(); }
    static Vector2 F(Vector3 v) => new(v.X, v.Z);
    Building _home, _north, _south, _far, _near, _east;
    public override async void _Ready() { try { await All(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "NO JAM LASTS" : $"{_bad} PROBLEMS"); GetTree().Quit(); }

    City Make()
    {
        var c = City.Founded(Difficulty.Relaxed, 4); c.Name = "Jams"; c.CivicSize = BuildingFactory.CivicSize; c.NameMaker = Names.Make; c.Free = true; c.ChapterDay = 1; for (int i = 0; i < c.Hf.H.Length; i++) c.Hf.H[i] = 14; c.Prepare(); void R(RoadKind k, float x0, float z0, float x1, float z1) => SimTest.Road(c, k, P + new Vector2(x0, z0), P + new Vector2(x1, z1));
        // A long street with a block around it, and an avenue that ends in the open on one side.
        R(RoadKind.Road, -300, 0, 300, 0); R(RoadKind.Road, -300, 200, 300, 200); R(RoadKind.Road, -300, -200, 300, -200); R(RoadKind.Road, -300, -200, -300, 200); R(RoadKind.Road, 300, -200, 300, 200);
        R(RoadKind.Avenue, 300, 600, 900, 600); R(RoadKind.Avenue, 600, 400, 600, 800); R(RoadKind.Road, 300, 200, 300, 600);
        Building B(Look k, float x, float z, float face, int w = 4, int d = 4) { var b = c.PlaceFree(k, 2, 2, (int)(x + z) & 7, P + new Vector2(x, z), face, w, d, false); if (b == null) throw new Exception($"no {k} at {x},{z}"); b.State = BuildState.Active; b.Occupancy = 1; return b; }
        float down = MathF.PI / 2, up = -MathF.PI / 2; _home = B(Look.ApartmentSlab, -240, 224.5f, up); _south = B(Look.Workshop, 20, 24.5f, up); _north = B(Look.Workshop, -20, -24.5f, down); _east = B(Look.OfficeLow, 200, 224.5f, up); _far = B(Look.Workshop, 760, 600 - 32.5f, down); _near = B(Look.Workshop, 760, 600 + 32.5f, up); return c;
    }

    async Task All()
    {
        _dir = ProjectSettings.GlobalizePath(ShotRig.Arg("out", "user://jams")); System.IO.Directory.CreateDirectory(_dir); if (!Blind) { DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.NoFocus, true); DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1600, 900)); DisplayServer.WindowSetPosition(new Vector2I(-4000, 100)); }
        Game.TestCity = Make; _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); _c = _g.City; while (_c.Current is { } m) _c.Answer(m, 0); _g.Hud.Visible = false; _g.HoldHour = 10; _g.Life.Empty = true; _c.Speed = 2;
        foreach (var (n, b) in new[] { ("home", _home), ("south", _south), ("north", _north), ("far", _far), ("near", _near) }) GD.Print($"  {n}: {b.Look} on {b.Edge?.T.Kind} at {b.EdgeS:0} of {b.Edge?.Length:0}, side {b.EdgeSide}, passes way {City.SideWay(b)}");

        // 1. The way to a building beside a median goes around it, from either side and in both directions.
        foreach (var (to, name) in new[] { (_far, "north"), (_near, "south") })
        {
            var there = _c.Route(_home, to, Mode.Car, Purpose.Work, false); var back = _c.Route(to, _home, Mode.Car, Purpose.Work, true); Check($"a trip to the {name} side arrives on that side", there != null && there.Dirs[^1] == City.SideWay(to), there == null ? "no way" : $"{there.Edges.Length} roads, {there.Seconds:0} s"); Check($"a trip from the {name} side leaves on that side", back != null && back.Dirs[0] == City.SideWay(to), back == null ? "no way" : $"{back.Edges.Length} roads, {back.Seconds:0} s");
        }
        int turns = 0, trips = 0; foreach (var a in new[] { _home, _south, _north, _east }) foreach (var b in new[] { _home, _south, _north, _east }) if (a != b && _c.Route(a, b, Mode.Car, Purpose.Work, false) is { } t) { trips++; for (int i = 1; i < t.Edges.Length; i++) if (t.Edges[i] == t.Edges[i - 1]) turns++; } Check("where a block goes around, nobody turns back", turns == 0, $"{turns} in {trips} trips");
        var e = _south.Edge; var on = _c.Onward(e, 0, e.Length - 60, new Trip { From = _home.Id, To = _south.Id, Mode = Mode.Car, Edges = new[] { e.Id }, Dirs = new byte[] { 0 } }, true); GD.Print($"  past it already: {string.Join(" ", on.Edges.Select((id, i) => $"{id}/{on.Dirs[i]}"))}, {on.Seconds:0} s");

        // 2. Turning back at a junction with lights and at a dead end.
        foreach (var (name, to, at) in new[] { ("at a junction", _far, new Vector2(600, 600)), ("at a dead end", _far, new Vector2(900, 600)) })
        {
            var av = _c.Net.Nearest(P + new Vector2(at.X - 100, 600), 20, out _); byte way = (byte)(av.C.At(0).X < av.C.At(av.Length).X ? 0 : 1); var t = new Trip { From = 0, To = 0, Wealth = 2, Mode = Mode.Car, Purpose = Purpose.Work, Weight = 1, Edges = new[] { av.Id, av.Id }, Dirs = new[] { way, (byte)(1 - way) }, Sided = true }; await Clear_(); Look_(P + at, 70); var v = _g.Life.Put(People.Of(_c, _home, 3), t, VehicleKind.Sedan, 0, av.Length - 70); if (v == null) { Check(name, false, "no car"); continue; }
            double now = 0, before = 0.1 * Life.Pace[1]; float wide = 0, off = 0; bool shot = false; Vector3 last = v.Pos, dir = v.Dir; float jump = 0, spin = 0; await Shot(name + " before"); while (now < 70 && !v.Gone && !(v.I == 1 && !v.Crossing && v.S > 40)) { await Frame(); double dt = Math.Min(0.1, GetProcessDeltaTime()) * Life.Pace[1]; now += dt; jump = Math.Max(jump, F(v.Pos).DistanceTo(F(last)) - (float)before * 16); before = dt; /* what we see now was driven in the frame before */ spin = Math.Max(spin, (Mathf.RadToDeg(F(v.Dir).AngleTo(F(dir))) is var g ? MathF.Abs(g) : 0) / Math.Max(0.02f, F(v.Pos).DistanceTo(F(last)))); last = v.Pos; dir = v.Dir; if (v.Crossing && !shot && v.U > v.L * 0.5f) { shot = true; await Shot(name); } if (!v.Crossing) { float s = av.C.Closest(F(v.Pos), out float d); if (s > av.CutA + 3 && s < av.Length - av.CutB - 3) { if (d < av.T.MedianHalf + 0.5f) off++; wide = Math.Max(wide, d); } } }
            Check($"turns back {name}", v.I == 1 && !v.Crossing && off == 0 && jump < 0.5f, $"after {now:0} s, {off} steps on the median, {jump:0.0} m jumped, {v.L:0.0} m of curve");
        }

        // 3. Two cars turn left across each other in the middle of a block, each with a line behind it that stands in the other's way.
        foreach (int behind in new[] { 6, 10 })
        {
            await Clear_(); Look_(P, 120); var st = _south.Edge; var cars = new List<(Car v, string who)>(); Car[] heads = new Car[2]; for (int k = 0; k < 2; k++)
            {
                var goal = k == 0 ? _north : _south; int way = (k == 0) == (st.C.At(0).X < st.C.At(st.Length).X) ? 0 : 1; float end = way == 0 ? goal.EdgeS : st.Length - goal.EdgeS; for (int i = 0; i <= behind; i++) { var t = i == 0 ? new Trip { From = _home.Id, To = goal.Id, Wealth = 2, Mode = Mode.Car, Purpose = Purpose.Work, Weight = 1, Edges = new[] { st.Id }, Dirs = new[] { (byte)way }, Sided = true } : new Trip { From = 0, To = 0, Wealth = 2, Mode = Mode.Car, Purpose = Purpose.Work, Weight = 1, Edges = new[] { st.Id }, Dirs = new[] { (byte)way }, Sided = true }; var v = _g.Life.Put(People.Of(_c, _home, k * 20 + i), t, VehicleKind.Sedan, 0, end - 9 - i * 6.6f); if (v == null) continue; if (i == 0) { v.End = end; v.Rounds = 9; heads[k] = v; } cars.Add((v, i == 0 ? "head" : "line")); }
            }
            double now = 0, free = 0; int stuckLine = 0; await Shot($"left turns {behind} start"); bool shot = false; while (now < 150 && cars.Any(q => !q.v.Gone)) { await Frame(); now += Math.Min(0.1, GetProcessDeltaTime()) * Life.Pace[1]; foreach (var (v, who) in cars) if (who == "line" && v.Fade > 0 && v.I < v.T.Edges.Length - 1 /* not whoever has simply arrived */) stuckLine++; if (free == 0 && cars.Where(q => q.who == "line").All(q => q.v.Gone || q.v.S > q.v.T.Edges.Length)) { } if (!shot && now > 9) { shot = true; await Shot($"left turns {behind} waiting"); } if (free == 0 && cars.Where(q => q.who == "line").All(q => q.v.Gone)) { free = now; } }
            Check($"two left turns with {behind} cars behind each", free > 0 && stuckLine == 0, $"both lines through after {free:0} s; the first {(heads[0].Gave > 0 ? "drove on" : "turned")}, the second {(heads[1].Gave > 0 ? "drove on" : "turned")}, {stuckLine} faded in line, arrived {heads.Count(h => h.Gone)}");
        }

        // 4. A car that wants into a road that is full for good: it takes another arm.
        {
            await Clear_(); var n = _c.Net.Nodes.Values.OrderBy(x => x.P.DistanceTo(P + new Vector2(300, 200))).First(); Look_(n.P, 110); var from = n.Legs.First(l => l.Dir(0).X < -0.9f); var up = n.Legs.First(l => l.Dir(0).Y < -0.9f); int dIn = from.AtStart ? 1 : 0, dOut = up.AtStart ? 0 : 1; var full = new List<Car>(); for (float s = up.E.Length - 6; s > 5.5f; s -= 6.4f) { var v = _g.Life.Put(People.Of(_c, _home, full.Count % 30), new Trip { Mode = Mode.Car, Weight = 1, Edges = new[] { up.E.Id }, Dirs = new[] { (byte)dOut }, Sided = true }, VehicleKind.Sedan, 0, s); if (v != null) full.Add(v); }
            var t = new Trip { From = 0, To = _north.Id, Wealth = 2, Mode = Mode.Car, Purpose = Purpose.Work, Weight = 1, Edges = new[] { from.E.Id, up.E.Id, _north.Edge.Id }, Dirs = new[] { (byte)dIn, (byte)dOut, (byte)1 }, Sided = true }; var me = _g.Life.Put(People.Of(_c, _home, 40), t, VehicleKind.Sedan, 0, from.E.Length - 40); double now = 0; while (now < 120 && me != null && !me.Gone && me.Gave == 0) { await Frame(); foreach (var v in full) { v.V = 0; v.Wait = 100; v.S = MathF.Min(v.S, up.E.Length - 6); } foreach (var v in full) if (v.Gone) break; now += Math.Min(0.1, GetProcessDeltaTime()) * Life.Pace[1]; }
            Check("in front of a full road it takes another way", me is { Gave: > 0 } or { Gone: true }, me == null ? "no car" : $"after {now:0} s; now {string.Join(" ", me.T.Edges)} at {me.I}, crossing {me.Crossing}, stuck {me.Stuck:0} s, faded {me.Fade:0.0}, {full.Count} cars in the way"); await Shot("full road");
        }
        async Task Clear_() { _c.Paused = true; for (int i = 0; i < 4; i++) await Frame(); _g.Life.Clear(); _c.Paused = false; await Frame(); }
    }
}
