using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>
/// The real land around San Diego. Headless: --part check compares known places with their real heights and looks for steps; --part all buys the whole area (time, memory), saves and opens it.
/// With a window: --out folder takes pictures (--grow 1: of the whole area).
/// </summary>
public partial class RealLandTest : Node3D
{
    int _bad; void Check(string what, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {what}   {more}"); }
    async Task Frame() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); async Task Wait(double s) { ulong t = Time.GetTicksMsec(); while (Time.GetTicksMsec() - t < s * 1000) await Frame(); }
    public override async void _Ready() { try { if (DisplayServer.GetName() == "headless") Quiet(); else await Seen(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "REAL LAND GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }

    /// <summary>Degrees to meters from the corner of the first map: transverse Mercator around 117 west, as the tool that made the file.</summary>
    public static Vector2 Spot(double lat, double lon)
    {
        const double A = 6378137, F = 1 / 298.257222101, E2 = F * (2 - F); double Arc(double q) { double e4 = E2 * E2, e6 = e4 * E2; return A * ((1 - E2 / 4 - 3 * e4 / 64 - 5 * e6 / 256) * q - (3 * E2 / 8 + 3 * e4 / 32 + 45 * e6 / 1024) * Math.Sin(2 * q) + (15 * e4 / 256 + 45 * e6 / 1024) * Math.Sin(4 * q) - 35 * e6 / 3072 * Math.Sin(6 * q)); }
        double p = lat * Math.PI / 180, s = Math.Sin(p), c = Math.Cos(p), t = Math.Tan(p) * Math.Tan(p), k = E2 / (1 - E2) * c * c, n = A / Math.Sqrt(1 - E2 * s * s), a = (lon + 117) * Math.PI / 180 * c, a2 = a * a; return new Vector2((float)(n * (a + (1 - t + k) * a * a2 / 6) + 20372), (float)(-(Arc(p) - Arc(32.9 * Math.PI / 180) + n * Math.Tan(p) * (a2 / 2 + (5 - t + 9 * k) * a2 * a2 / 24)) - 15923));
    }
    static float Top(RealLand l, Vector2 p, float around) { float m = -99; for (float z = -around; z <= around; z += 10) for (float x = -around; x <= around; x += 10) m = Math.Max(m, l.At(p.X + x, p.Y + z)); return m; }
    static (int, int)[] County() { var (x, z, nx, nz) = RealLand.County; return Enumerable.Range(0, nx * nz).Select(i => (x + i % nx, z + i / nx)).Where(t => t.Item1 is < 0 or > 1 || t.Item2 is < 0 or > 1).ToArray(); }

    void Quiet()
    {
        string part = ShotRig.Arg("part", "check"); var clock = System.Diagnostics.Stopwatch.StartNew(); var l = RealLand.SanDiego; GD.Print($"read in {clock.ElapsedMilliseconds} ms");
        if (part.Contains("check"))
        {
            foreach (var (n, la, lo, h, off) in new[] { ("Mount Soledad", 32.8399, -117.2447, 251f, 8f), ("Cowles Mountain", 32.8126, -117.0310, 485f, 12f), ("Cabrillo Monument", 32.6722, -117.2413, 128f, 9f), ("Black Mountain", 32.9817, -117.1165, 474f, 12f) }) { float y = Top(l, Spot(la, lo), 150); Check($"{n} is as tall as it is", MathF.Abs(y - h) < off, $"{y:0} m, really {h:0} m, at {Spot(la, lo)}"); }
            foreach (var (n, la, lo) in new[] { ("San Diego Bay", 32.716, -117.182), ("Mission Bay", 32.7835, -117.2300), ("the ocean off La Jolla", 32.86, -117.30), ("Batiquitos Lagoon", 33.0905, -117.295), ("south bay", 32.64, -117.13) }) { var p = Spot(la, lo); Check($"{n} is water", l.At(p.X, p.Y) < -0.5f, $"{l.At(p.X, p.Y):0.0} m"); }
            foreach (var (n, la, lo) in new[] { ("Broadway and 5th", 32.7158, -117.1603), ("Coronado", 32.6859, -117.1831), ("Silver Strand", 32.6335, -117.1415), ("Mission Beach", 32.7710, -117.2523), ("the airport", 32.7336, -117.1900), ("Oceanside pier, the street", 33.1955, -117.3820), ("Poway", 32.9628, -117.0359) }) { var p = Spot(la, lo); Check($"{n} is land", l.At(p.X, p.Y) >= 1.2f, $"{l.At(p.X, p.Y):0.0} m"); }
        }
        clock.Restart(); var c = Game.Fresh("San Diego", MapKind.SanDiegoReal, 7, free: true); GD.Print($"a new city in {clock.ElapsedMilliseconds} ms, {c.Trees.Chunks.Sum(q => q.Count):0} trees, heights {c.Hf.H.Min():0} to {c.Hf.H.Max():0} m"); var down = Spot(32.7158, -117.1603); Check("downtown lies on the first map", W.Inside(down.X, down.Y, 300), $"{down}"); float apart = 0; for (int k = 0; k < 4000; k++) { float x = k * 37 % 8100 + 40, z = k * 91 % 8100 + 40; apart = Math.Max(apart, MathF.Abs(c.Hf.Sample(x, z) - l.At(x, z))); } Check("the ground is the land in the file", apart < 2.5f, $"at most {apart:0.0} m apart");
        if (!part.Contains("all")) return;
        clock.Restart(); c = SaveGame.Grow(c, County())(); GD.Print($"the whole area in {clock.ElapsedMilliseconds / 1000.0:0.0} s: {W.Tiles} wide, {W.OwnedCount} squares, corner {W.TX},{W.TZ}, {c.Trees.Chunks.Sum(q => q.Count):N0} trees, {GC.GetTotalMemory(true) / 1e9:0.0} GB"); int step = W.TileN, N = W.HN; float bend = 0, lie = 0; for (int b = step; b < N - 1; b += step) for (int i = 3; i < N - 3; i++) foreach (int o in new[] { 0, 41 }) { if (!W.Owned((b - 50) / step, i / step) || !W.Owned((b + 50) / step, i / step) || !W.Owned(i / step, (b - 50) / step) || !W.Owned(i / step, (b + 50) / step)) continue; float a = MathF.Abs(c.Hf.H[i * N + b - o - 1] - 2 * c.Hf.H[i * N + b - o] + c.Hf.H[i * N + b - o + 1]), d = MathF.Abs(c.Hf.H[(b - o - 1) * N + i] - 2 * c.Hf.H[(b - o) * N + i] + c.Hf.H[(b - o + 1) * N + i]); if (o == 0) bend = Math.Max(bend, Math.Max(a, d)); else lie = Math.Max(lie, Math.Max(a, d)); } Check("tiles meet without a step", bend < lie * 1.5f + 0.5f, $"{bend:0.0} m at borders, {lie:0.0} m elsewhere");
        clock.Restart(); var open = SaveGame.Grow(c, Array.Empty<(int, int)>()); GD.Print($"saved in {clock.ElapsedMilliseconds / 1000.0:0.0} s"); clock.Restart(); var e = open(); Check("opens again", W.OwnedCount == RealLand.County.nx * RealLand.County.nz, $"{clock.ElapsedMilliseconds / 1000.0:0.0} s"); if (ShotRig.Arg("save") is { Length: > 0 } f) { SaveGame.Save(e, f); GD.Print($"written: {new System.IO.FileInfo(f).Length / 1e6:0} MB"); }
    }

    async Task Seen()
    {
        DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.NoFocus, true); DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1600, 900)); string dir = ShotRig.Arg("out"); System.IO.Directory.CreateDirectory(dir); Game.TestMouse = new Vector2(800, 450);
        Game.TestCity = () => { var c = Game.Fresh("San Diego", (MapKind)int.Parse(ShotRig.Arg("kind", "7")), 7, free: true); return ShotRig.Arg("grow") == "1" ? SaveGame.Grow(c, County())() : c; }; var g = new Game(); AddChild(g); while (g.Life == null || g.Busy) await Frame(); Gfx.Set((GfxPreset)int.Parse(ShotRig.Arg("preset", "3"))); RenderingServer.ViewportSetMeasureRenderTime(GetViewport().GetViewportRid(), true); var spent = new SortedDictionary<string, double>(); City.Timed = (n, ms) => spent[n] = spent.GetValueOrDefault(n) + ms; while (g.City.Current is { } m) { g.City.Answer(m, 0); await Frame(); } g.HoldHour = 10; g.Hud.Visible = false;
        async Task Shot(string n, double la, double lo, float dist, float pitch, float yaw) { var p = Spot(la, lo) - W.Origin; g.Rig.Focus = new Vector3(p.X, 0, p.Y); g.Rig.Dist = dist; g.Rig.Pitch = pitch; g.Rig.Yaw = yaw; g.Rig.Jump(); await Wait(2.5); spent.Clear(); double cpu = 0, gpu = 0; int f = 0; var sw = System.Diagnostics.Stopwatch.StartNew(); while (sw.ElapsedMilliseconds < 1500) { await Frame(); f++; var v = GetViewport().GetViewportRid(); cpu += RenderingServer.ViewportGetMeasuredRenderTimeCpu(v); gpu += RenderingServer.ViewportGetMeasuredRenderTimeGpu(v); } double t = sw.Elapsed.TotalSeconds; await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(dir, n + ".png")); GD.Print($"{n}: {f / t:0} pictures a second; graphics chip {gpu / f:0.0} ms, drawing calls {cpu / f:0.0} ms, " + string.Join(", ", spent.OrderByDescending(q => q.Value).Take(4).Select(q => $"{q.Key} {q.Value / f:0.0}")) + $" ms; {Performance.GetMonitor(Performance.Monitor.RenderTotalPrimitivesInFrame) / 1e6:0.0} M triangles"); }
        if (ShotRig.Arg("part") == "menu")
        {
            g.Hud.Visible = true; g.HoldHour = null; var hud = g.Hud; hud.GetType().GetMethod("OpenNew", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.Invoke(hud, null); await Wait(0.5); IEnumerable<Button> All(Node n) => n.GetChildren().SelectMany(q => (q is Button b ? new[] { b } : Array.Empty<Button>()).Concat(All(q))); async Task Press(string t) { var b = All(hud).FirstOrDefault(q => q.Text.Trim() == t && q.IsVisibleInTree()); Check($"button {t}", b != null); b?.EmitSignal(BaseButton.SignalName.Pressed); await Wait(0.5); }
            async Task Pic(string n) { await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(dir, n + ".png")); } await Press("The real San Diego"); await Pic("menu"); await Press("All of it"); await Press("Found the city"); while (g.Busy || W.OwnedCount < 5) await Frame(); await Wait(1); Check("all the land is there", W.OwnedCount == RealLand.County.nx * RealLand.County.nz, $"{W.OwnedCount} squares, {g.City.Name}, {(MapKind)g.City.MapKindId}, {City.Usd(g.City.Money)}"); await Pic("founded"); return;
        }
        await Shot("1 bay", 32.700, -117.175, 5200, 0.55f, 0); await Shot("2 point loma", 32.690, -117.235, 2600, 0.35f, 0.6f); await Shot("3 balboa park", 32.731, -117.150, 1900, 0.45f, 0.2f);
        if (ShotRig.Arg("grow") == "1") { await Shot("4 la jolla", 32.850, -117.262, 4200, 0.4f, 0.9f); await Shot("5 mission bay", 32.785, -117.225, 5200, 0.6f, 0); await Shot("6 torrey pines", 32.92, -117.255, 2600, 0.3f, -0.6f); await Shot("7 whole", 32.88, -117.17, 42000, 1.2f, 0); await Shot("8 cowles", 32.812, -117.035, 3500, 0.35f, 0.4f); await Shot("9 batiquitos", 33.09, -117.295, 3600, 0.45f, 0.3f); g.Map.On = true; await Shot("10 map", 32.88, -117.17, 30000, 1.4f, 0); }
    }
}