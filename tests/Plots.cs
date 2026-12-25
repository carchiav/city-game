using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>
/// Plots still waiting for a building, in a half built grid with streetcars: is the ground drawn over them, or do bits of the bare land come up through the grass as brown lines?
/// Counts them (also headless), once as the ground looks near by and once as it is drawn from farther away. With a window it takes pictures (--out folder).
/// --raze Stadium builds that beside the town and tears it down again: what does it leave behind?
/// --zone ResMed --tilt 0.04 --waves 1 --turn 0.35 --full 0.5 --map 5 --preset 3 --views "450,0.75;700,0.7;160,0.5"
/// </summary>
public partial class Plots : Node3D
{
    static City _c; static Vector2 _m, _u, _v; static float F(string n, string d) => float.Parse(ShotRig.Arg(n, d), System.Globalization.CultureInfo.InvariantCulture);
    static void Line(Vector2 a, Vector2 b, RoadKind k) { var q = _c.Planner.Plan(new List<Curve2> { Curve2.Line(a, b) }, RoadType.Of(k), 0, 0); if (_c.BuildRoad(q) == null) GD.Print($"   could not build {k}: {q.Error}"); }
    static City Make()
    {
        var c = _c = Game.Fresh("Plots", (MapKind)(int)F("map", "5"), 7, Difficulty.Relaxed, true); c.CivicSize = BuildingFactory.CivicSize; c.NameMaker = Names.Make; c.ChapterDay = 1; c.Boost = true; float turn = F("turn", "0.35"); _u = Curve2.Unit(turn); _v = Curve2.RightOf(_u);
        // The most level spot of the map, then the slope and the waves that were asked for on top of it.
        float best = 1e9f; for (float x = 1400; x < W.Size - 1400; x += 128) for (float z = 1400; z < W.Size - 1400; z += 128) { float lo = 1e9f, hi = -1e9f; for (int i = -5; i <= 5; i++) for (int j = -5; j <= 5; j++) { float h = c.Hf.Sample(x + i * 90, z + j * 90); lo = Math.Min(lo, h); hi = Math.Max(hi, h); } if (lo > 6 && hi - lo < best) { best = hi - lo; _m = new(x, z); } }
        float tilt = F("tilt", "0.03"), waves = F("waves", "1"); for (int z = 0; z < W.HN; z++) for (int x = 0; x < W.HN; x++) { var p = new Vector2(x * 4, z * 4) - _m; float far = p.Length(), k = 1 - Mathf.SmoothStep(700f, 1100f, far); if (k > 0) c.Hf.H[z * W.HN + x] += k * (tilt * (p.X * 0.8f + p.Y * 0.6f) + waves * MathF.Sin(p.X / 41) * MathF.Cos(p.Y / 53)); } if (tilt > 0) for (int i = 0; i < c.Hf.H.Length; i++) c.Hf.H[i] += tilt * 700; c.Trees.RemoveWhere(new Rect2(_m, Vector2.Zero).Grow(560), t => !City.IsStreetTree(t)); c.Prepare();
        const float A = 128, B = 92; const int Nx = 3, Nz = 3; Vector2 P(float i, float j) => _m + _u * i * A + _v * j * B;
        for (int j = -Nz; j <= Nz; j++) Line(P(-Nx, j), P(Nx, j), j % 2 == 0 ? RoadKind.Road : RoadKind.Street); for (int i = -Nx; i <= Nx; i++) Line(P(i, -Nz), P(i, Nz), i % 2 == 0 ? RoadKind.Road : RoadKind.Street); Line(P(-Nx, 0), P(-Nx - 5, 0), RoadKind.Road);
        foreach (var e in c.Net.Edges.Values.ToList()) if (e.T.Kind == RoadKind.Road) c.SetExtra(e, RoadOpt.Tram, true, out _);
        for (int i = 0; i < 6; i++) SimTest.Civic(c, i < 3 ? Look.GasPlant : Look.WaterPump, P(-Nx - 1.4f - i * 0.55f, i % 2 == 0 ? 0.5f : -0.5f)); c.FinishAll(); c.Utilities(); var zone = Enum.Parse<Zone>(ShotRig.Arg("zone", "ResMed"));
        foreach (var ss in c.Zones.Strips.Values) foreach (var s in ss) { var m = s.E.C.At(s.E.Length / 2) - _m; if (MathF.Abs(m.Dot(_u)) < Nx * A + 5) c.PaintZone(s.Cells.Where(q => q != null && q.B == null), zone); }
        for (int i = 0; i < c.LandValue.Length; i++) c.LandValue[i] = 0.5f; float full = F("full", "0.5"); int d = 0; for (; d < 400 && Share() < full; d++) c.StepDay(); c.FinishAll(); c.StepDay(); if (ShotRig.Arg("raze") is { Length: > 0 } big) Raze(Enum.Parse<Look>(big), P(Nx, 0), P(Nx + 4, 0), P(Nx + 2, 0.7f)); GD.Print($"{c.Buildings.Count} buildings after {d} days, {Share():P0} of the plots at the streets are built"); return c;
    }
    static void Raze(Look l, Vector2 a, Vector2 b, Vector2 at)
    {
        Line(a, b, RoadKind.Road); SimTest.Civic(_c, l, at); _c.FinishAll(); var it = _c.Buildings.Values.Last(x => x.Look == l); var was = (float[])_c.Hf.H.Clone(); var box = it.Box.Grow(6); string Step() { int bare = 0; float most = 0; for (int z = (int)(box.Position.Y / 4); z < box.End.Y / 4; z++) for (int x = (int)(box.Position.X / 4); x < box.End.X / 4; x++) { int i = z * W.HN + x; float d = Math.Max(MathF.Abs(_c.Hf.H[i] - _c.Hf.H[i + 1]), MathF.Abs(_c.Hf.H[i] - _c.Hf.H[i + W.HN])); if (d > 1.4f) bare++; most = Math.Max(most, d); } return $"{most:0.00} m, {bare} spots so steep that they stay bare"; }
        string with = Step(); _c.Bulldoze(it); string after = Step(); _c.Undo(); float off = 0; for (int i = 0; i < was.Length; i++) off = Math.Max(off, MathF.Abs(was[i] - _c.Hf.H[i])); GD.Print($"{l} {it.Width:0} m wide at {it.Center - _m}: steepest step on 4 m {with} with it; {after} when it is gone; {(off < 0.001f ? "ok   " : "BAD  ")}undo puts the ground back, {off:0.000} m off"); _c.Bulldoze(_c.Buildings.Values.Last(x => x.Look == l));
    }
    static float Share() { int a = 0, b = 0; foreach (var ss in _c.Zones.Strips.Values) foreach (var s in ss) foreach (var q in s.Cells) if (q != null && q.Row == 0 && q.Zone != Zone.None) { a++; if (q.B != null) b++; } return (float)b / Math.Max(1, a); }

    SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    public override async void _Ready() { try { await All(); } catch (Exception e) { GD.Print("BAD  stopped: " + e); } GetTree().Quit(); }
    async Task All()
    {
        BuildingFactory.Init(); bool blind = DisplayServer.GetName() == "headless"; Game g = null; YardView yards;
        if (ShotRig.Arg("city") != "") { _c = SaveGame.Load(Qa.City); _c.CivicSize = BuildingFactory.CivicSize; _c.NameMaker = Names.Make; var y = new YardView(); AddChild(y); y.Init(_c); var sw = System.Diagnostics.Stopwatch.StartNew(); for (int i = 0; i < 90000 && y.Waiting > 0; i++) y._Process(1); GD.Print($"laid out in {sw.ElapsedMilliseconds} ms"); Measure(y); return; }
        if (blind) { Make(); yards = new YardView(); AddChild(yards); yards.Init(_c); }
        else { DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.NoFocus, true); DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1600, 900)); Game.TestCity = Make; g = new Game(); AddChild(g); while (g.Life == null || g.Busy) await Frame(); while (_c.Current is { } m) _c.Answer(m, 0); g.Hud.Visible = false; g.HoldHour = F("hour", "12"); _c.Paused = true; Gfx.Set((GfxPreset)(int)F("preset", "3")); yards = g.Yards; }
        for (int i = 0; i < 400 && (i < 20 || yards.Waiting > 0 || g?.Blds.Waiting > 0); i++) await Frame(); Measure(yards); if (blind) return;
        string dir = Qa.Out("user://plots"), tag = ShotRig.Arg("tag", "plots"); System.IO.Directory.CreateDirectory(dir); int k = 0; foreach (var w in ShotRig.Arg("views", "430,0.75;700,0.7;170,0.5;1100,0.9").Split(';'))
        {
            var q = w.Split(',').Select(s => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); var f = _m + (q.Length > 3 ? new Vector2(q[2], q[3]) : default); g.Rig.Focus = new Vector3(f.X, _c.Hf.Sample(f.X, f.Y), f.Y); g.Rig.Dist = q[0]; g.Rig.Pitch = q[1]; g.Rig.Yaw = F("yaw", "0.15"); g.Rig.Jump(); for (int i = 0; i < 50; i++) await Frame(); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SaveJpg(System.IO.Path.Combine(dir, $"{tag} {++k}.jpg"), 0.9f);
        }
    }
    /// <summary>How much of the grass and paving lies under the ground, looking straight down: with the ground every 4 m, and every 8 and 16 m as it is drawn farther away.</summary>
    static void Measure(YardView y)
    {
        var part = new double[3]; var worst = new float[3]; double all = 0; int tris = 0; foreach (var n in y.GetChildren()) if (n is MeshInstance3D { Mesh: ArrayMesh me } mi && mi.HasMeta("yard"))
        {
            var a = me.SurfaceGetArrays(0); var v = a[(int)Mesh.ArrayType.Vertex].AsVector3Array(); var ix = a[(int)Mesh.ArrayType.Index].AsInt32Array(); tris += ix.Length / 3; 
            for (int i = 0; i < ix.Length; i += 3) { var (p, q, r) = (v[ix[i]] + mi.Position, v[ix[i + 1]] + mi.Position, v[ix[i + 2]] + mi.Position); float area = MathF.Abs((q.X - p.X) * (r.Z - p.Z) - (r.X - p.X) * (q.Z - p.Z)) / 2; if (area < 0.02f) continue; int m = Math.Clamp((int)MathF.Sqrt(area * 4), 2, 8); double each = area / (m * m); for (int s = 0; s < m; s++) for (int t = 0; t < m; t++) { float b = (s + 0.5f) / m, c = (t + 0.5f) / m; if (b + c > 1) { b = 1 - b; c = 1 - c; } var at = p + (q - p) * b + (r - p) * c; all += each; for (int l = 0; l < 3; l++) { float Off(Vector3 w) => l == 0 ? 0 : Ground(w.X, w.Z, 4 << l) - Ground(w.X, w.Z, 4); /* as the shader lifts it */ float o0 = Off(p), under = Ground(at.X, at.Z, 4 << l) - at.Y - o0 - (Off(q) - o0) * b - (Off(r) - o0) * c; if (under > 0) part[l] += each; worst[l] = Math.Max(worst[l], under); } } }
        }
        GD.Print($"yards: {all:0} m2 in {tris} triangles; under the ground {part[0] / all:P1} near by (worst {worst[0] * 100:0} cm), {part[1] / all:P1} at the second step ({worst[1] * 100:0} cm), {part[2] / all:P1} at the third ({worst[2] * 100:0} cm)");
    }
    static float Ground(float x, float z, float step) { float fx = x / step, fz = z / step; int ix = (int)fx, iz = (int)fz, k = (int)(step / 4); float tx = fx - ix, tz = fz - iz; float H(int i, int j) => _c.Hf.At(i * k, j * k); return tx + tz <= 1 ? H(ix, iz) + (H(ix + 1, iz) - H(ix, iz)) * tx + (H(ix, iz + 1) - H(ix, iz)) * tz : H(ix + 1, iz + 1) + (H(ix, iz + 1) - H(ix + 1, iz + 1)) * (1 - tx) + (H(ix + 1, iz) - H(ix + 1, iz + 1)) * (1 - tz); }
}