using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>Opens a saved city (--city file) and looks at every road in it: does the ground come up through the asphalt anywhere, and is any of the asphalt missing, close by or in the simpler version for far away? With a window it takes pictures of the worst places (--out folder).</summary>
public partial class Ground : Node3D
{
    Game _g; City _c; string _dir; int _bad; static bool Blind => DisplayServer.GetName() == "headless"; SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    async Task Shot(string n) { if (Blind) return; await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(_dir, n + ".png")); }
    public override async void _Ready() { try { await All(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "GROUND GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }

    async Task All()
    {
        _dir = ProjectSettings.GlobalizePath(ShotRig.Arg("out", "user://ground")); System.IO.Directory.CreateDirectory(_dir); if (!Blind) { DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.NoFocus, true); DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1600, 900)); }
        string file = ShotRig.Arg("city"); Game.TestCity = () => SaveGame.Load(file); _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); _c = _g.City; while (_c.Current is { } m) _c.Answer(m, 0); _g.HoldHour = 13; _c.Paused = true; _g.Hud.Visible = false;
        // Cutting a road in two and joining it up again, many times, must leave every height as it was.
        {
            var was = _c.Net.Edges.Values.ToDictionary(e => e.Id, e => e.C.At(e.Length * 0.15f)); var tall = was.ToDictionary(q => q.Key, q => { var n = _c.Net.Edges[q.Key]; return n.HeightAt(n.Length * 0.15f); }); float most = 0; for (int round = 0; round < 6; round++) { var cut = new List<RoadNode>(); foreach (var e in _c.Net.Edges.Values.Where(e => e.Length > 100 && !e.T.IsPath).Take(20).ToArray()) cut.Add(_c.Net.Split(e, e.Length / 2)); _c.Net.Commit(); foreach (var n in cut) _c.Net.TryMerge(n); _c.Net.Commit(); }
            foreach (var (id, p) in was) { var e = _c.Net.Nearest(p, 2, out float s, x => !x.T.IsSubway); if (e != null) most = Math.Max(most, MathF.Abs(e.HeightAt(s) - tall[id])); } Check("roads keep their height when others are cut and joined", most < 0.12f, $"moved up to {most:0.000} m"); for (int i = 0; i < 10; i++) await Frame();
        }
        var over = new List<(float up, RoadEdge e, float s)>(); int spots = 0, holes = 0; string hole = "";
        foreach (var e in _c.Net.Edges.Values)
        {
            if (e.T.IsSubway || e.T.IsRail) continue; float worst = -9, at = 0; for (float s = e.CutA + 0.1f; s < e.Length - e.CutB; s += 1) { if (e.BridgeAt(s)) continue; float y = e.HeightAt(s); for (float x = -e.T.Asphalt; x <= e.T.Asphalt; x += 1.5f) { var p = e.C.Offset(s, x); float up = _c.Hf.Sample(p.X, p.Y) - y; spots++; if (up > worst) { worst = up; at = s; } } }
            if (worst > -0.02f) over.Add((worst, e, at));
            foreach (bool far in new[] { false, true }) { var b = new RoadBuf { Far = far }; RoadMesher.Edge(b, e, 0); float area = 0; for (int i = 0; i < b.I.Count; i += 3) { if (b.Uv2[b.I[i]].X != RoadMesher.SAsphalt) continue; var q = (b.P[b.I[i + 1]] - b.P[b.I[i]]).Cross(b.P[b.I[i + 2]] - b.P[b.I[i]]); area += MathF.Abs(q.Y) / 2; } float want = (e.Length - e.CutA - e.CutB) * 2 * (e.T.Asphalt - (e.T.Kind == RoadKind.Highway2 ? 0 : e.T.MedianHalf)); if (!e.T.IsPath && want > 5 && area < want * 0.97f) { holes++; hole += $" {e.T.Kind} {e.Id} {area:0}/{want:0}"; } }
        }
        // The same for the junctions: every triangle of their asphalt, looked at from its middle and half way to its corners.
        var bad = new List<(float up, RoadNode n, Vector2 at, float area)>(); int fans = 0; foreach (var n in _c.Net.Nodes.Values)
        {
            if (n.Legs.Length < 2 || n.Legs.All(l => l.E.T.IsSubway || l.E.T.IsRail)) continue; fans++; var b = new RoadBuf(); RoadMesher.Node(b, n); float worst = -9, area = 0; var at = n.P;
            for (int i = 0; i < b.I.Count; i += 3) { if (b.Uv2[b.I[i]].X != RoadMesher.SPlain) continue; Vector3 p = b.P[b.I[i]], q = b.P[b.I[i + 1]], w = b.P[b.I[i + 2]]; float size = MathF.Abs((q - p).Cross(w - p).Y) / 2; int parts = Math.Clamp((int)(MathF.Sqrt(size) / 1.2f), 1, 12); for (int s = 0; s < parts; s++) for (int t = 0; t < parts - s; t++) { float g = (s + 0.33f) / parts, h = (t + 0.33f) / parts; var v = p + (q - p) * g + (w - p) * h; if (n.Legs.Any(l => l.E.BridgeAt(l.AtStart ? 1 : l.E.Length - 1))) continue; float up = _c.Hf.Sample(v.X, v.Z) - v.Y; if (up > 0) area += size * 2 / (parts * (parts + 1)); if (up > worst) { worst = up; at = new(v.X, v.Z); } } }
            if (worst > 0) bad.Add((worst, n, at, area));
        }
        Check("no ground over the asphalt of a junction", bad.Count == 0, $"{bad.Count} junctions of {fans}, {bad.Sum(q => q.area):0} m2"); foreach (var (up, n, at, area) in bad.OrderByDescending(q => q.area).Take(int.Parse(ShotRig.Arg("show", "12")))) GD.Print($"   {up:0.00} m over the junction at ({n.P.X:0}, {n.P.Y:0}), worst at ({at.X:0}, {at.Y:0}), {area:0.0} m2, {n.Shape}, height {n.Y:0.00}: {string.Join(", ", n.Legs.Select(l => $"{l.E.T.Kind} {l.E.Name} cut {l.Cut:0} at {l.Y(l.Cut) - n.Y:+0.00;-0.00}"))}");
        over = over.OrderByDescending(o => o.up).ToList(); Check("no ground over the asphalt", over.Count == 0, $"{over.Count} roads of {_c.Net.Edges.Count}, {spots:N0} spots"); foreach (var (up, e, s) in over.Take(25)) { var p = e.C.At(s); GD.Print($"   {up:0.00} m over {e.T.Kind} {e.Id} {e.Name} at {s:0} of {e.Length:0} m ({p.X:0}, {p.Y:0}), cuts {e.CutA:0.0} {e.CutB:0.0}; near: {string.Join(", ", _c.Net.EdgesIn(new Rect2(p, Vector2.Zero).Grow(25)).Concat(_c.Rail.EdgesIn(new Rect2(p, Vector2.Zero).Grow(25))).Where(f => f != e).Select(f => { float q = f.C.Closest(p, out float d); return $"{f.T.Kind} {f.Id} {d:0} m off, {f.HeightAt(q) - e.HeightAt(s):0.0} up"; }))}; lots {string.Join(", ", _c.BuildingsIn(new Rect2(p, Vector2.Zero).Grow(20)).Select(b => $"{b.Look} {b.Y - e.HeightAt(s):0.0}"))}"); }
        foreach (var (_, e, _) in over.Take(5)) GD.Print($"   {e.T.Kind} {e.Id}: " + string.Join(" ", Enumerable.Range(0, (int)(e.Length / 4) + 1).Where(i => i < 32).Select(i => { var q = e.C.At(i * 4); return $"{i * 4}:{e.HeightAt(i * 4):0.00}/{_c.Hf.Sample(q.X, q.Y) - e.HeightAt(i * 4):0.00}"; })));
        Check("no asphalt is missing", holes == 0, holes + hole[..Math.Min(hole.Length, 600)]);
        if (Blind) return; int k = 0; foreach (var (up, e, s) in over.Take(5)) { var p = e.C.At(s); _g.Rig.Focus = new Vector3(p.X, e.HeightAt(s), p.Y); _g.Rig.Dist = 60; _g.Rig.Pitch = 0.8f; var d = e.C.Dir(s); _g.Rig.Yaw = MathF.Atan2(d.X, d.Y); _g.Rig.Jump(); for (int i = 0; i < 40; i++) await Frame(); await Shot($"ground{k++}"); }
    }
}