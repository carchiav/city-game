using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>Crosswalks the player puts in the middle of a long block, in a saved city (--city file): where they may go, that the road stays one piece, saving and undo, what they change, and with a window how people and cars use one (--out folder, --kind Avenue, --secs 60).</summary>
public partial class Cross : Node3D
{
    Game _g; City _c; string _dir; int _bad; static bool Blind => DisplayServer.GetName() == "headless"; SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    async Task Shot(string n) { if (Blind) return; for (int i = 0; i < 6; i++) await Frame(); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(_dir, n + ".png")); }
    public override async void _Ready() { try { await All(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "CROSS GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }

    async Task All()
    {
        _dir = ProjectSettings.GlobalizePath(ShotRig.Arg("out", "user://cross")); System.IO.Directory.CreateDirectory(_dir); if (!Blind) { DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.NoFocus, true); DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1600, 900)); }
        string file = ShotRig.Arg("city"); Game.TestCity = () => SaveGame.Load(file); _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); _c = _g.City; while (_c.Current is { } m) _c.Answer(m, 0); _c.Paused = true; _c.Money = Math.Max(_c.Money, 5e8); _c.TrafficNow(); for (int i = 0; i < 10; i++) await Frame();
        // The longest busy blocks with people on both sides.
        string kind = ShotRig.Arg("kind", ""); int Side(RoadEdge e, int s) => _c.Buildings.Values.Where(b => b.Edge == e && b.EdgeSide == s && b.State == BuildState.Active).Sum(b => b.Count);
        var spots = _c.Net.Edges.Values.Where(e => e.T.HasWalk && !e.T.IsPath && !e.T.Fast && e.T.Kind != RoadKind.Street && !e.AnyBridge && e.A.Legs.Length > 2 && e.B.Legs.Length > 2 && e.Length > 125 && (kind == "" || e.T.Kind.ToString() == kind)).Select(e => (e, n: Math.Min(Side(e, 1), Side(e, -1)))).OrderByDescending(x => x.n * Math.Min(x.e.Length, 260)).Take(12).ToList();
        GD.Print($"{spots.Count} long blocks; " + string.Join(", ", spots.Take(5).Select(x => $"{x.e.T.Kind} {x.e.Name} {x.e.Length:0} m, {x.n} people on the emptier side"))); if (spots.Count == 0) { Check("there is a long block to try", false); return; }
        var e = spots[0].e; int id = e.Id, edges = _c.Net.Edges.Count, nodes = _c.Net.Nodes.Count; float mid = e.Length / 2; var opt = e.Opt; bool p0 = Lanes.Pocket(e, 0), p1 = Lanes.Pocket(e, 1); float way0 = City.WayAcross(e, mid); (float t0, float t1, float f0, float f1) Was() => (e.Time[0], e.Time[1], e.Fill[0], e.Fill[1]); var was = Was(); float bays = City.KerbBays(e);
        // Where it may not go: close to an intersection. By the tool itself.
        var tool = _g.RoadT; _g.SetTool(tool); tool.Mode = RoadMode.Junction; tool.Control = RoadTool.Crosswalk; void Click(float s) { var p = e.C.At(s); tool.Aim = e.HeightAt(s); tool.Hover(p, false); tool.Click(p, true); tool.Click(p, false); }
        foreach (float d in new[] { 4f, 15, 30, 38 }) { Click(e.CutA + d); Click(e.Length - e.CutB - d); } Check("none close to an intersection", e.Cross.Length == 0, $"{e.Cross.Length} built; {_c.WhyNoCrosswalk(e, e.CutA + 30)}");
        Click(mid); e = _c.Net.Edges.GetValueOrDefault(id); Check("one in the middle of the block", e != null && e.Cross.Length == 1, $"{e?.Cross.Length} on {e?.Name}, cost {City.Usd(_c.CrosswalkCost(e))}"); if (e == null || e.Cross.Length != 1) return;
        Check("the road stays in one piece", _c.Net.Edges.Count == edges && _c.Net.Nodes.Count == nodes && e.Opt == opt && Lanes.Pocket(e, 0) == p0 && Lanes.Pocket(e, 1) == p1, $"{edges} roads and {nodes} junctions before, {_c.Net.Edges.Count} and {_c.Net.Nodes.Count} after"); Check("a shorter way to the door across the road", City.WayAcross(e, mid) < way0 - 40, $"{way0:0} to {City.WayAcross(e, mid):0} m"); Check("no second one right beside it", _c.WhyNoCrosswalk(e, mid + 15) != null, _c.WhyNoCrosswalk(e, mid + 15)); GD.Print($"  parking {bays:0} to {City.KerbBays(e):0} places");
        // Saved and opened again, undone and done again.
        string to = System.IO.Path.Combine(_dir, "cross.city"); var back = Again(); Check("saved with the city", back.Net.Edges.GetValueOrDefault(id)?.Cross is { Length: 1 } bc && MathF.Abs(bc[0] - e.Cross[0]) < 0.01f); W.Set(_w.tiles, _w.tx, _w.tz, _w.own); City Again() { _w = W.Now; var ms = new System.IO.MemoryStream(); return SaveGame.Grow(_c, Array.Empty<(int, int)>())(); }
        _c.Undo(); Check("undo takes it away", _c.Net.Edges[id].Cross.Length == 0); e = _c.Net.Edges[id]; Click(mid); Click(mid); Check("a second click takes it away", e.Cross.Length == 0); Click(mid);
        // Traffic by the equations: nothing jumps because of it.
        for (int i = 0; i < 3; i++) _c.TrafficNow(); var now = Was(); Check("traffic on the road hardly changes", MathF.Abs(now.t0 - was.t0) < 6 && MathF.Abs(now.t1 - was.t1) < 6 && now.f0 < was.f0 + 0.12f && now.f1 < was.f1 + 0.12f, $"{was.t0:0.0}/{was.t1:0.0} s, {was.f0:0.00}/{was.f1:0.00} full to {now.t0:0.0}/{now.t1:0.0} s, {now.f0:0.00}/{now.f1:0.00}");
        // An intersection built right beside one takes its place.
        var keep = e.Cross; var cut = _c.Net.Take(); _c.Net.Split(e, mid + 25); Check("an intersection beside it takes its place", _c.Net.Edges.Values.Where(x => x.Name == e.Name).All(x => x.Cross.Length == 0)); _c.Net.Restore(cut); _c.Net.Commit(); e = _c.Net.Edges[id]; Check("and it comes back with undo", e.Cross.Length == 1);
        foreach (var x in spots.Skip(1)) if (_c.WhyNoCrosswalk(x.e, x.e.Length / 2) == null) _c.AddCrosswalk(x.e, x.e.Length / 2); if (Blind) return;

        // On screen, in the afternoon.
        var look = spots.Select(x => _c.Net.Edges.GetValueOrDefault(x.e.Id)).Where(x => x?.Cross.Length == 1).OrderByDescending(x => x.Walkers[0] + x.Walkers[1]).First(); float at = look.Cross[0]; var c3 = look.Pos(at); var dir = look.C.Dir(at); _g.Hud.Visible = true; _g.Rig.Focus = c3; _g.Rig.Dist = 62; _g.Rig.Pitch = 0.72f; _g.Rig.Yaw = MathF.Atan2(dir.X, dir.Y) + 0.25f; _g.Rig.Jump(); _c.Paused = false; _c.Speed = 1; double hold = Math.Floor(_c.Day); for (int i = 0; i < 60; i++) { _c.Day = hold + i * 0.5; if (MathF.Abs(_c.Hour - 13) < 0.5f) break; } hold = _c.Day; for (int i = 0; i < 90; i++) await Frame();
        e = look; _g.Hud.OpenGroup("Roads"); for (int i = 0; i < 5; i++) await Frame(); tool.Mode = RoadMode.Junction; tool.Control = RoadTool.Crosswalk; _g.Hud.OpenGroup("Roads"); for (int i = 0; i < 3; i++) await Frame(); if (_g.Tool != tool || tool.Mode != RoadMode.Junction) { _g.SetTool(tool); tool.Mode = RoadMode.Junction; tool.Control = RoadTool.Crosswalk; _g.Hud.OpenGroup("Roads"); } GD.Print($"  tool {_g.Tool == tool}, {tool.Mode}, {tool.Control}"); tool.Hover(look.C.At(at + 35), false); await Shot("tool"); tool.Hover(look.C.At(at), false); await Shot("tool on it"); _g.SetTool(null); _g.Hud.Visible = false; await Shot("from above"); _g.Rig.Dist = 26; _g.Rig.Pitch = 0.42f; _g.Rig.Yaw = MathF.Atan2(dir.X, dir.Y) + 0.35f; _g.Rig.Jump(); _g.Hud.Visible = false;
        int over = 0, stopped = 0, onIt = 0, frames = 0, else_ = 0, hit = 0, pics = 0; var seen = new HashSet<Walker>(); var other = new HashSet<Walker>(); var stood = new HashSet<Car>(); double secs = double.Parse(ShotRig.Arg("secs", "60"));
        for (double t = 0; t < secs; t += GetProcessDeltaTime())
        {
            await Frame(); if (_c.Paused) _c.Paused = false; while (_c.Current is { } q) _c.Answer(q, 0); if (MathF.Abs(_c.Hour - 13) > 1) _c.Day = hold; frames++; bool busy = false;
            foreach (var w in _g.Life.Walkers) if (Life.Over(w) is { } o && o.node == -look.Id) { if (MathF.Abs(o.leg / 10f - at) < 0.3f) { seen.Add(w); busy = true; } else other.Add(w); }
            foreach (var v in _g.Life.Cars) if (v.Edge == look.Id && !v.Crossing) { float s = v.Way == 0 ? at : look.Length - at, nose = s - v.Nose; if (busy && nose > 0 && nose < 6 && v.V < 0.5f) stood.Add(v); if (v.V < 0.1f && nose < 1.2f && nose > -v.Len - 1.2f && v.Parking == 0) onIt++; if (v.V > 1) foreach (var w in seen) if (!w.Gone && new Vector2(w.Pos.X - v.Pos.X, w.Pos.Z - v.Pos.Z).Length() < 1.1f) hit++; }
            if (busy && stood.Count > pics && pics < 4) await Shot($"crossing {pics++}");
        }
        over = seen.Count; stopped = stood.Count; else_ = other.Count; Check("people use it", over > 0, $"{over} people crossed there in {secs:0} s, {else_} crossed elsewhere between the corners"); GD.Print($"  {stopped} cars stopped for them; a car stood on it in {onIt * 100f / Math.Max(1, frames):0.0}% of all pictures"); Check("nobody is driven over", hit == 0, $"{hit}"); Check("cars don't wait on it", onIt < frames * 0.06f); await Shot("later");
    }
    (int tiles, int tx, int tz, bool[] own) _w;
}