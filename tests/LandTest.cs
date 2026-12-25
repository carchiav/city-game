using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>
/// Land by the tile. Headless: --city file grows it to the east, the west and the north and checks that everything stayed where it was, that the land meets without a step,
/// and that saving keeps it. With a window: buys land with the mouse and takes pictures (--out folder). --kinds 1: every kind of map, a fresh one each.
/// </summary>
public partial class LandTest : Node3D
{
    int _bad; void Check(string what, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "  ok " : "BAD  ")} {what}  {more}"); }
    async Task Frame() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); async Task Wait(double s) { ulong t = Time.GetTicksMsec(); while (Time.GetTicksMsec() - t < s * 1000) await Frame(); }
    public override async void _Ready() { try { if (DisplayServer.GetName() == "headless") Quiet(); else await Seen(); } catch (Exception e) { GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "LAND GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }
    static int Woods(City c) => c.Trees.Chunks.Sum(l => l.Count); static City Load() { var q = SaveGame.Load(ShotRig.Arg("city")); q.CivicSize = BuildingFactory.CivicSize; q.NameMaker = Names.Make; return q; }

    /// <summary>The largest step between neighbouring samples across the borders of tiles, against the largest one inside.</summary>
    static (int x, int z, float by) At; static (float edge, float lie) Steps(City c)
    {
        int q = W.TileN, N = W.HN; float edge = 0, lie = 0; var H = c.Hf.H; for (int b = q; b < N - 1; b += q) for (int i = 3; i < N - 3; i++) { if (i % q < 3) continue;
            for (int s = -1; s <= 0; s++) { float a = MathF.Abs(H[i * N + b + s] - 2 * H[i * N + b + s + 1 > i * N + N - 1 ? i * N + b : i * N + b + s + 1] + H[Math.Min(i * N + b + s + 2, i * N + N - 1)]); if (a > edge) { edge = a; At = (b, i, a); } }
            float z = MathF.Abs(H[(b - 1) * N + i] - 2 * H[b * N + i] + H[(b + 1) * N + i]); if (z > edge) { edge = z; At = (i, b, z); } float o = MathF.Abs(H[(b - 41) * N + i] - 2 * H[(b - 40) * N + i] + H[(b - 39) * N + i]); lie = Math.Max(lie, o); }
        return (edge, lie);
    }
    static string Sum(City c) { var o = W.Origin; double x = 0; foreach (var b in c.Buildings.Values) x += b.Center.X + o.X + (b.Center.Y + o.Y) * 1.7 + b.Y * 3; double r = 0; foreach (var n in c.Net.Nodes.Values) r += n.P.X + o.X + n.P.Y + o.Y + n.Y; return $"{c.Buildings.Count} buildings, {c.Net.Edges.Count} roads, {c.Rail.Edges.Count} tracks, {c.Population} people, {c.MyLines.Count} lines, places {x:0} {r:0}, stops {c.MyLines.Sum(l => l.Stops.Sum(s => s.P.X + o.X + s.P.Y + o.Y)):0}"; }
    void Quiet()
    {
        if (ShotRig.Arg("kinds") == "1") { foreach (var kind in Enum.GetValues<MapKind>()) { var f = Game.Fresh("x", kind, 7, free: true); var t = System.Diagnostics.Stopwatch.StartNew(); f = SaveGame.Grow(f, new[] { (2, 0), (2, 1), (-1, 0), (0, -1) })(); var (e, l) = Steps(f); float lo = f.Hf.H.Min(), hi = f.Hf.H.Max(); int sea = f.Hf.H.Count(h => h < 0); GD.Print($"       worst at {At.x / 1024f:0.000},{At.z / 1024f:0.000}: " + string.Join(" ", Enumerable.Range(-4, 9).Select(k => $"{f.Hf.H[At.z * W.HN + At.x + k]:0.0}")) + " | " + string.Join(" ", Enumerable.Range(-4, 9).Select(k => $"{f.Hf.H[(At.z + k) * W.HN + At.x]:0.0}"))); Check($"{kind}", e < Math.Max(3, l * 1.6f), $"{W.Tiles} squares wide, bend at borders {e:0.0} m, elsewhere {l:0.0} m, {lo:0} to {hi:0} m high, {sea * 100f / f.Hf.H.Length:0}% water, {Woods(f):N0} trees, {t.ElapsedMilliseconds} ms"); } return; }
        W.Reset(); var c = Load(); string was = Sum(c); GD.Print(was); int exits = c.Net.Nodes.Values.Count(n => n.Outside && n.Edges.Count > 0);
        var some = c.Buildings.Values.OrderBy(b => b.Id).First(); var tree = Woods(c); float under = c.Hf.Sample(some.Center.X, some.Center.Y);
        foreach (var (name, add) in new (string, (int, int)[])[] { ("east", new[] { (2, 0), (2, 1) }), ("west and north", new[] { (-1, 0), (0, -1) }), ("far south", new[] { (1, 3), (1, 4) }) })
        {
            var cut = c.CutOff(add); double price = c.LandPrice(add); var t = System.Diagnostics.Stopwatch.StartNew(); c = SaveGame.Grow(c, add)(); c.CivicSize = BuildingFactory.CivicSize; c.NameMaker = Names.Make; long ms = t.ElapsedMilliseconds; string now = Sum(c); var (e, l) = Steps(c); int left = c.Net.Nodes.Values.Count(n => n.Outside && n.Edges.Count > 0) + c.Rail.Nodes.Values.Count(n => n.Outside && n.Edges.Count > 0);
            Check(name + ": all in place", now == was, now); Check(name + ": land meets", e < Math.Max(3, l * 1.6f), $"bend at borders {e:0.0} m, elsewhere {l:0.0} m"); var b = c.Buildings[some.Id]; Check(name + ": ground under a house", MathF.Abs(c.Hf.Sample(b.Center.X, b.Center.Y) - under) < 0.02f);
            GD.Print($"       {ms} ms, {W.Tiles} squares wide, {W.OwnedCount} owned, corner {W.TX},{W.TZ}, cut {City.CutText(cut) ?? "nothing"} ({left} ways out left), price {price / 1e6:0.0} M, {Woods(c):N0} trees (was {tree:N0}), memory {GC.GetTotalMemory(false) / 1e6:0} MB"); tree = Woods(c);
        }
        var t2 = System.Diagnostics.Stopwatch.StartNew(); SaveGame.Save(c, "land test").Wait(); long save = t2.ElapsedMilliseconds; string path = System.IO.Path.Combine(SaveGame.Dir, "land test.city"); W.Reset(); t2.Restart(); var d = SaveGame.Load(path); Check("saved and opened", Sum(d) == was, $"{new System.IO.FileInfo(path).Length / 1e6:0.0} MB, saved in {save} ms, opened in {t2.ElapsedMilliseconds} ms"); float off = 0; for (int i = 0; i < d.Hf.H.Length; i++) off = Math.Max(off, MathF.Abs(d.Hf.H[i] - c.Hf.H[i])); Check("the same land", off < 2.5f, $"at most {off:0.00} m apart"); System.IO.File.Delete(path);
        for (int i = 0; i < 4; i++) d.TrafficNow(); t2.Restart(); double days = d.Day; while (d.Day < days + 10) d.Tick(0.1f); Check("ten days go by", d.Population > 0, $"{d.Population} people, {t2.ElapsedMilliseconds} ms, share by car {d.Traffic.CarShare:P0}");
    }

    async Task Seen()
    {
        DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.NoFocus, true); DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1600, 900)); string dir = ShotRig.Arg("out"); System.IO.Directory.CreateDirectory(dir); Game.TestCity = Load; Game.TestMouse = new Vector2(800, 450);
        var g = new Game(); AddChild(g); while (g.Life == null || g.Busy) await Frame(); Gfx.Set(GfxPreset.High); while (g.City.Current is { } m) { g.City.Answer(m, 0); await Frame(); } g.City.Free = true; g.HoldHour = 10;
        async Task Shot(string n) { await Wait(1.5); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(dir, n + ".png")); }
        void At(float x, float z, float dist, float pitch, float yaw) { g.Rig.Focus = new Vector3(x, 0, z); g.Rig.Dist = dist; g.Rig.Pitch = pitch; g.Rig.Yaw = yaw; g.Rig.Jump(); }
        At(4096, 4096, 5000, 0.5f, 0.6f); await Shot("1 before"); g.Hud.OpenGroup("Land"); Check("the land tool is in hand", g.Tool == g.LandT); At(5000, 4096, 11000, 1.1f, 0); await Wait(0.5);
        async Task Drag(Vector2 a, Vector2 b) { Vector2 S(Vector2 p) => g.Rig.Cam.UnprojectPosition(new Vector3(p.X, 10, p.Y)); void To(Vector2 p) { Game.TestMouse = S(p); var win = GetWindow().GetFinalTransform() * Game.TestMouse.Value; Input.ParseInputEvent(new InputEventMouseMotion { Position = win, GlobalPosition = win }); } To(a); await Wait(0.2); Press(true); await Wait(0.2); To(a.Lerp(b, 0.5f)); await Wait(0.2); To(b); await Wait(0.3); await Shot("2 dragging"); Press(false); await Wait(0.3); void Press(bool on) { var win = GetWindow().GetFinalTransform() * Game.TestMouse.Value; Input.ParseInputEvent(new InputEventMouseButton { Position = win, GlobalPosition = win, ButtonIndex = MouseButton.Left, Pressed = on, ButtonMask = on ? MouseButtonMask.Left : 0 }); } }
        float T = W.Tile; await Drag(new Vector2(2.5f, 0.5f) * T, new Vector2(3.5f, 1.5f) * T); Check("four squares chosen", g.LandT.Picked.Count == 4, $"{g.LandT.Picked.Count}, {g.LandT.Price / 1e6:0.0} M, cuts {g.LandT.CutText}"); Game.TestMouse = new Vector2(800, 100); await Shot("3 chosen");
        int people = g.City.Population; g.BuyLand(); await Wait(0.3); while (g.Busy) await Frame(); await Wait(1); Check("bought", W.OwnedCount == 8 && g.City.Population == people, $"{W.OwnedCount} squares, {W.Tiles} wide"); await Shot("4 bought"); g.SetTool(null); g.Hud.RefreshTool();
        At(9500, 4096, 5200, 0.55f, 0.6f); await Shot("5 new land"); At(8300, 4096, 700, 0.3f, 1.2f); await Shot("6 the old border"); At(12000, 5000, 900, 0.25f, -0.8f); await Shot("7 on the new land"); At(4096, 4096, 7000, 0.35f, 3.6f); await Shot("8 to the west"); g.Map.On = true; await Shot("9 map"); g.Map.On = false;
        g.SetView(DataView.Land); At(8192, 4096, 9000, 1.0f, 0); await Shot("10 land value");
    }
}