using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>
/// How fast a very large city draws. "--make file" lays out about 17,600 buildings on a street grid without simulating anything and saves them.
/// "--city file --out folder" opens that city in the real game, measures five cameras and takes pictures.
/// More: --preset 0..3, --hour 21, --only 1,4 (cameras), --still TreeView,near,blocks (left out), --parts 1 or a camera (cost of each group), --edits 1 (buildings
/// come, change and go; --near 1 for close by), --twins 1 (detailed and merged side by side), --again 1 (leaks), --mem 1 (who holds memory), --shaders 1, --why 1.
/// </summary>
public partial class FarTest : Node3D
{
    const float Mid = W.Home / 2;
    Game _g; City _c; string _dir;

    SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

    public override async void _Ready()
    {
        if (ShotRig.Arg("shaders") != "") { BuildingFactory.Init(); foreach (var sh in new[] { ((ShaderMaterial)BuildingFactory.Material).Shader, BuildingFactory.FarShader(true), BuildingFactory.FarShader(false) }) GD.Print($"shader with {sh.GetShaderUniformList().Count} settings"); BuildingFactory.Shutdown(); GetTree().Quit(); return; }
        if (ShotRig.Arg("make") != "") { Make(ShotRig.Arg("make")); GetTree().Quit(); return; }
        DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1600, 900)); DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        _dir = ShotRig.Arg("out"); System.IO.Directory.CreateDirectory(_dir); string file = ShotRig.Arg("city"); double t0 = Time.GetTicksMsec();
        Game.TestCity = () => { var q = SaveGame.Load(file); q.CivicSize = BuildingFactory.CivicSize; q.NameMaker = Names.Make; q.Paused = true; return q; };
        _g = new Game(); AddChild(_g); if (ShotRig.Arg("preset") != "") Gfx.Set((GfxPreset)int.Parse(ShotRig.Arg("preset")));
        while (_g.Life == null || _g.Busy) await Frame();
        _c = _g.City; _c.Paused = true; _g.DayCycle = false; _g.Hour = float.Parse(ShotRig.Arg("hour", "10.5")); _g.Hud.Visible = false; double open = Time.GetTicksMsec() - t0, worst = 0;
        At(Mid, Mid, 4200, 0.6f, 0.75f); ulong last = Time.GetTicksUsec();
        while (_g.Blds.Waiting > 0 && Time.GetTicksMsec() - t0 < 50000) { await Frame(); ulong now = Time.GetTicksUsec(); worst = Math.Max(worst, (now - last) / 1000.0); last = now; }
        GD.Print($"OPEN {open / 1000:0.0} s, every building shown {(Time.GetTicksMsec() - t0 - open) / 1000:0.0} s later (slowest frame {worst:0} ms, still waiting {_g.Blds.Waiting}); {_c.Buildings.Count:N0} buildings, {_c.Net.Edges.Count:N0} road pieces, {_c.Trees.Total:N0} trees, preset {Gfx.Preset}, models {BuildingFactory.Ready}"); while (_g.Yards.Waiting > 0 && Time.GetTicksMsec() - t0 < 50000) await Frame(); GD.Print($"gardens done {(Time.GetTicksMsec() - t0 - open) / 1000:0.0} s after opening");
        RenderingServer.ViewportSetMeasureRenderTime(GetViewport().GetViewportRid(), true); for (int i = 0; i < 60; i++) await Frame(); GC.Collect();
        if (ShotRig.Arg("twins") != "") { await Twins(); GetTree().Quit(); return; }
        if (ShotRig.Arg("edits") != "") { await Edits(); GetTree().Quit(); return; }
        if (ShotRig.Arg("parts") != "") { await Parts(); GetTree().Quit(); return; }
        if (ShotRig.Arg("again") != "") for (int k = 0; k < 3; k++) { GD.Print($"opened {k + 1} times: " + Memory()); if (k == 2) { GetTree().Quit(); return; } _g.Open(() => SaveGame.Load(file), true); for (int i = 0; i < 10 || _g.Busy; i++) await Frame(); _c = _g.City; _c.Paused = true; At(Mid + 80, Mid + 6, 70, 1.5f, 0.22f); while (_g.Blds.Waiting > 0) await Frame(); await Settle(); GC.Collect(); GC.WaitForPendingFinalizers(); for (int i = 0; i < 30; i++) await Frame(); }
        if (ShotRig.Arg("mem") != "") { await Settle(); GD.Print("all: " + Memory()); foreach (var n in Enumerable.Reverse(_g.Blds.GetParent().GetChildren())) { string what = n.GetType().Name; if (n is Life) continue; n.Free(); GC.Collect(); GC.WaitForPendingFinalizers(); for (int i = 0; i < 5; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GD.Print($"without {what}: {Memory()}"); } GetTree().Quit(); return; }
        if (ShotRig.Arg("still") != "") { var world = _g.Blds.GetParent(); foreach (var n in world.GetChildren().OfType<Node3D>()) if (ShotRig.Arg("still").Split(',').Contains(n.GetType().Name)) n.Visible = false; }
        await See("1 whole city", 2, () => At(Mid, Mid, 4200, 0.6f, 0.75f));
        await See("2 downtown", 2, () => At(Mid + 100, Mid, 900, 0.7f, 0.5f));
        await See("3 street", 2, () => At(Mid + 80, Mid + 6, 70, 1.5f, 0.22f));
        await See("4 flight", 5, () => At(Mid - 2600, Mid - 900, 500, 1.2f, 0.45f), k => { float x = Mid - 2600 + 5200 * k, z = Mid - 900 + 1800 * k; _g.Rig.Focus = new Vector3(x, _c.Hf.Sample(x, z), z); });
        await See("5 skyline", 2, () => At(Mid, Mid, 1500, 2.4f, 0.16f));
        GetTree().Quit();
    }

    void At(float x, float z, float dist, float yaw, float pitch) { _g.Rig.Focus = new Vector3(x, _c.Hf.Sample(x, z), z); _g.Rig.Dist = dist; _g.Rig.Yaw = yaw; _g.Rig.Pitch = pitch; _g.Rig.Jump(); }

    readonly record struct Cost(double Ms, double Slow, double Worst, double Cores, double Draw, double Gpu, double Draws, double Tris);

    /// <summary>Average over some seconds: whole frame, slowest 1 %, worst, processor time of all threads, render setup, graphics card, draw calls.</summary>
    async Task<Cost> Measure(float secs, Action<float> each = null)
    {
        var ms = new List<double>(); var gpu = new List<double>(); double cpu = 0, draws = 0, tris = 0, t = 0; using var me = Process.GetCurrentProcess(); var used = me.TotalProcessorTime; var vp = GetViewport().GetViewportRid(); ulong a = Time.GetTicksUsec();
        while (t < secs)
        {
            each?.Invoke((float)(t / secs)); await Frame(); ulong b = Time.GetTicksUsec(); double d = (b - a) / 1000.0; a = b; t += d / 1000; ms.Add(d); if (ShotRig.Arg("why") != "" && d > 55) GD.Print($"    {d:0} ms at {t:0.0} s: BuildingView {_g.Blds.Worst:0.0}, people and cars {Life.StepWorst:0.0}, garbage collections {GC.CollectionCount(0)}/{GC.CollectionCount(1)}/{GC.CollectionCount(2)} paused {GC.GetTotalPauseDuration().TotalMilliseconds:0} ms, render cpu {RenderingServer.ViewportGetMeasuredRenderTimeCpu(vp):0.0} gpu {RenderingServer.ViewportGetMeasuredRenderTimeGpu(vp):0.0}"); Life.StepWorst = 0;
            cpu += RenderingServer.ViewportGetMeasuredRenderTimeCpu(vp) + RenderingServer.GetFrameSetupTimeCpu(); gpu.Add(RenderingServer.ViewportGetMeasuredRenderTimeGpu(vp));
            draws += RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame); tris += RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame);
        }
        int n = ms.Count; me.Refresh(); double logic = (me.TotalProcessorTime - used).TotalMilliseconds; var o = ms.OrderBy(x => x).ToList(); return new Cost(ms.Average(), o[(int)(n * 0.99)], o[^1], logic / n, cpu / n, Middle(gpu), draws / n, tris / n / 1e6);
    }

    /// <summary>Waits until everything that belongs in view is there.</summary>
    async Task Settle() { double t0 = Time.GetTicksMsec(); for (int i = 0; i < 30 || !_g.Blds.Settled && Time.GetTicksMsec() - t0 < 6000; i++) await Frame(); }

    static double Middle(List<double> v) => v.OrderBy(x => x).ElementAt(v.Count / 2);

    async Task See(string name, float secs, Action start, Action<float> each = null)
    {
        string only = ShotRig.Arg("only"); if (only != "" && !only.Split(',').Contains(name[..1])) return;
        start(); await Settle(); string skip = ShotRig.Arg("still"); if (skip.Contains("near")) _g.Blds.ShowNear(false); if (skip.Contains("blocks")) _g.Blds.ShowBlocks(false); _g.Blds.Spent = _g.Blds.Worst = 0; var q = await Measure(secs, each);
        GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(_dir, name + ".png"));
        GD.Print($"{name,-13} {q.Ms,6:0.0} ms (1% {q.Slow:0}, worst {q.Worst:0}) | cpu {q.Cores:0.0}, of it render {q.Draw:0.0} {q.Draw:0.0}, gpu {q.Gpu:0.0} | {q.Draws:0} draws {q.Tris:0.0}M tris | {Memory()} | {_g.Blds.Drawn}, BuildingView at most {_g.Blds.Worst:0.0} ms a frame");
    }

    static string Memory()
    {
        using var p = Process.GetCurrentProcess(); p.Refresh();
        return $"video {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.VideoMemUsed) / 1048576:0} (buffers {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.BufferMemUsed) / 1048576:0}), engine {OS.GetStaticMemoryUsage() / 1048576}, C# {GC.GetTotalMemory(false) / 1048576}, process {p.PrivateMemorySize64 / 1048576} MB, {Performance.GetMonitor(Performance.Monitor.ObjectNodeCount):0} nodes";
    }

    /// <summary>What each group costs, by leaving it out.</summary>
    async Task Parts()
    {
        var world = _g.Blds.GetParent(); T Find<T>() where T : class => world.GetChildren().OfType<T>().First(); var trees = Find<TreeView>(); var land = Find<TerrainView>(); var sea = Find<WaterView>();
        foreach (var (name, start) in new (string, Action)[] { ("whole city", () => At(Mid, Mid, 4200, 0.6f, 0.75f)), ("downtown", () => At(Mid + 100, Mid, 900, 0.7f, 0.5f)), ("skyline", () => At(Mid, Mid, 1500, 2.4f, 0.16f)), ("street", () => At(Mid + 80, Mid + 6, 70, 1.5f, 0.22f)) }.Where(q => ShotRig.Arg("parts") is "1" || q.Item1 == ShotRig.Arg("parts")))
        {
            start(); await Settle(); var all = await Measure(0.8f); GD.Print(_g.Blds.Drawn); GD.Print($"PARTS {name}: {all.Ms:0.0} ms, cpu {all.Cores:0.0}, render {all.Draw:0.0}, gpu {all.Gpu:0.0}, {all.Draws:0} draws, {all.Tris:0.0}M tris. Saved by leaving out:");
            async Task Without(string what, Action off, Action on) { off(); for (int i = 0; i < 6; i++) await Frame(); var q = await Measure(0.5f); on(); for (int i = 0; i < 3; i++) await Frame(); GD.Print($"    {what,-10} {all.Ms - q.Ms,6:0.0} ms, cpu {all.Cores - q.Cores,5:0.0}, gpu {all.Gpu - q.Gpu,5:0.0}, {all.Draws - q.Draws,6:0} draws, {all.Tris - q.Tris:0.0}M tris"); }
            async Task Hide(string what, Node3D n) => await Without(what, () => n.Visible = false, () => n.Visible = true);
            await Hide("buildings", _g.Blds); await Without("detailed", () => _g.Blds.ShowNear(false), () => _g.Blds.ShowNear(true)); await Without("merged", () => _g.Blds.ShowBlocks(false), () => _g.Blds.ShowBlocks(true)); await Hide("yards", _g.Yards); await Hide("trees", trees); await Hide("roads", _g.Roads); await Hide("land", land); await Hide("water", sea);
            foreach (float far in new[] { 500, 1000, 2000 }) await Without($"all > {far}", () => _g.Rig.Cam.Far = far, () => _g.Rig.Cam.Far = 26000);
            await Without("shadows", () => _g.Sky.Sun.ShadowEnabled = false, () => _g.Sky.Sun.ShadowEnabled = true);
        }
    }

    // ------------------------------------------------------------ changes while the city is on screen

    /// <summary>The same places drawn with detailed and with merged buildings, to compare colours, windows and shapes.</summary>
    async Task Twins()
    {
        var spots = new List<(string, Vector2, float, float, float)> { ("houses", new(Mid - 1900, Mid - 700), 230, 0.6f, 0.5f), ("flats", new(Mid + 100, Mid + 900), 230, 2.2f, 0.4f), ("towers", new(Mid + 200, Mid + 200), 330, 0.9f, 0.3f), ("industry", new(Mid + 2200, Mid - 300), 230, 4, 0.5f) };
        foreach (float hour in new[] { 10.5f, 21 }) foreach (var (n, at, d, yaw, pitch) in spots)
        {
            _g.Hour = hour; BuildingView.NearScale = 1; At(at.X, at.Y, d, yaw, pitch); await Settle(); for (int i = 0; i < 25; i++) await Frame(); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(_dir, $"{n} {hour:0} a.png"));
            BuildingView.NearScale = 0; At(at.X + 0.01f, at.Y, d, yaw, pitch); Gfx.Set(Gfx.Preset); await Settle(); for (int i = 0; i < 10; i++) await Frame(); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(_dir, $"{n} {hour:0} b.png")); GD.Print($"{n}: {_g.Blds.Drawn}");
        }
        BuildingView.NearScale = 1;
    }

    /// <summary>Adds, changes and removes buildings in view and watches for stutter: the time BuildingView takes on the main thread, and whole frames.</summary>
    async Task Edits()
    {
        var mid = new Vector2(Mid, Mid + 200); bool close = ShotRig.Arg("near") != ""; At(mid.X, mid.Y, close ? 250 : 700, 0.6f, 0.6f); await Settle(); var rng = new Random(5);
        async Task Run(string what, float secs, int perFrame, Action act)
        {
            _g.Blds.Worst = _g.Blds.Spent = 0; double own = 0; int n = 0; var sw = new Stopwatch(); var q = await Measure(secs, _ => { n++; sw.Restart(); for (int i = 0; i < perFrame; i++) act(); own = Math.Max(own, sw.Elapsed.TotalMilliseconds); }); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(_dir, "edit " + what + ".png"));
            GD.Print($"{what,-24} {q.Ms:0.0} ms a frame, worst {q.Worst:0.0}; BuildingView {_g.Blds.Spent / Math.Max(1, n):0.00} ms a frame, worst {_g.Blds.Worst:0.00}; the change itself at most {own:0.00} ms");
        }
        await Run("calm", 1.5f, 0, () => { }); var near = _c.Buildings.Values.Where(b => b.Center.DistanceTo(mid) < (close ? 260 : 900)).ToList(); Building Any() => near[rng.Next(near.Count)];
        await Run("states change", 2.5f, 6, () => { var b = Any(); if (b.State == BuildState.Construction) b.Progress = (b.Progress + 0.1f) % 1; else b.Powered = !b.Powered; _c.Changed(b); }); foreach (var b in near) if (!b.Powered) { b.Powered = true; _c.Changed(b); }
        await Run("lots replaced", 4, 1, () => { var b = Any(); if (!_c.Buildings.ContainsKey(b.Id)) return; _c.TestDrop(b); b.State = BuildState.Construction; b.Progress = 0.3f; b.Spec = b.Spec with { Seed = rng.Next(100000) }; _c.TestAdd(b); });
        var gone = near.Where(b => b.Center.DistanceTo(mid) < 130 && _c.Buildings.ContainsKey(b.Id)).ToList(); bool done = false; await Run($"block of {gone.Count} goes", 1.5f, 1, () => { if (!done) foreach (var b in gone) _c.TestDrop(b); done = true; });
        done = false; await Run("and comes back", 1.5f, 1, () => { if (!done) foreach (var b in gone) _c.TestAdd(b); done = true; });
        done = false; await Run("blackout everywhere", 2, 1, () => { if (!done) foreach (var b in _c.Buildings.Values) { b.Powered = false; _c.Changed(b); } done = true; }); _g.Hour = 21; await Run("dark city", 1.5f, 0, () => { });
        done = false; await Run("power is back", 2, 1, () => { if (!done) foreach (var b in _c.Buildings.Values) { b.Powered = true; _c.Changed(b); } done = true; }); _g.Hour = 10.5f; var pick = near.First(b => _c.Buildings.ContainsKey(b.Id) && b.Center.DistanceTo(mid) > (close ? 0 : 500)); At(pick.Center.X, pick.Center.Y, 700, 0.6f, 0.6f); _g.Blds.Highlight(pick); await Run("far one picked", 1, 0, () => { });
        _g.Blds.Highlight(null); var hill = new Vector2(Mid - 3420, Mid - 300); At(hill.X, hill.Y, 420, 0.5f, 0.3f); done = false;
        await Run("turbines and a ghost", 3, 1, () => { if (!done) { for (int i = 0; i < 3; i++) _c.PlaceFree(Look.WindTurbine, 4, 2, i, hill + new Vector2(0, i * 60), 0.4f, 3, 3, true); _c.PlaceFree(Look.OfficeTower, 7, 3, 4, hill + new Vector2(-60, -90), 1.1f, 5, 5, true); } done = true; _g.Blds.GhostAny(new BuildingSpec(Look.Hotel, 4, 5, 5, 2, 3), _c.Hf.Sample(hill.X + 60, hill.Y), City.FreeQuad(hill + new Vector2(60, -40), 0.3f, 4, 5), 1); });
        _g.Blds.GhostAny(null, 0, null, 0); _g.SetView(DataView.Land); await Run("land value", 1.5f, 0, () => { }); GD.Print(_g.Blds.Drawn);
    }
    // ------------------------------------------------------------ the city

    static void Make(string file)
    {
        var sw = Stopwatch.StartNew(); BuildingFactory.Init(); var c = City.Founded(Difficulty.Hard, 0); c.Name = "Far test"; c.CivicSize = BuildingFactory.CivicSize; c.NameMaker = Names.Make; c.Free = true; c.ChapterNo = City.Chapters.Length; c.NextEvent = 1e9;
        // Level ground for the town, rising to wooded hills around it.
        for (int i = 0; i < c.Hf.H.Length; i++) { float x = i % W.HN * 4, z = i / W.HN * 4, d = Math.Max(Math.Abs(x - Mid), Math.Abs(z - Mid)); c.Hf.H[i] = 12 + MathF.Max(0, d - 3200) * 0.06f * (1.2f + MathF.Sin(x * 0.004f) * MathF.Cos(z * 0.0051f)); }
        const float dx = 160, dz = 112; int nx = 19, nz = 27; float x0 = Mid - nx * dx, x1 = Mid + nx * dx, z0 = Mid - nz * dz, z1 = Mid + nz * dz; c.BeginGroup();
        for (int i = -nx; i <= nx; i++) SimTest.Road(c, i % 5 == 0 ? RoadKind.Avenue : i % 5 is 2 or -2 ? RoadKind.Road : RoadKind.Street, new Vector2(Mid + i * dx, z0), new Vector2(Mid + i * dx, z1));
        for (int j = -nz; j <= nz; j++) SimTest.Road(c, j % 6 == 0 ? RoadKind.Avenue : RoadKind.Street, new Vector2(x0, Mid + j * dz), new Vector2(x1, Mid + j * dz));
        c.EndGroup(); GD.Print($"{c.Net.Edges.Count} road pieces after {sw.Elapsed.TotalSeconds:0} s");
        var rng = new Random(11); foreach (var at in new[] { new Vector2(400, 700), new(-900, 200), new(1300, -900), new(-1700, -1500), new(2100, 1800) }) SimTest.Civic(c, Look.LargePark, new Vector2(Mid, Mid) + at);
        foreach (var (l, at) in new[] { (Look.CityHall, new Vector2(60, 60)), (Look.Hospital, new Vector2(700, -700)), (Look.HighSchool, new Vector2(-600, 900)), (Look.Stadium, new Vector2(-3500, 300)), (Look.FireStation, new Vector2(500, 300)) }) SimTest.Civic(c, l, new Vector2(Mid, Mid) + at);
        foreach (var st in c.Zones.Strips.Values.SelectMany(s => s).ToArray()) Fill(c, st, rng);
        foreach (var b in c.Buildings.Values) { b.Fixed = true; if (b.State == BuildState.Construction && b.Civic != null) { b.State = BuildState.Active; b.Progress = 1; } }
        // A few blocks without power.
        foreach (var b in c.Buildings.Values) if (b.Civic == null && b.Center.DistanceTo(new Vector2(Mid + 700, Mid + 500)) < 220) b.Fixed = b.Powered = false;
        GD.Print($"{c.Buildings.Count} buildings after {sw.Elapsed.TotalSeconds:0} s"); var specs = c.Buildings.Values.GroupBy(b => BuildingFactory.Reduce(b.Spec)).ToDictionary(g => g.Key, g => g.Count());
        Parallel.ForEach(specs.Keys, s => BuildingFactory.GetNow(s)); double farAll = 0, nearAll = 0, farOnce = 0, nearOnce = 0, triAll = 0;
        foreach (var (s, n) in specs) { var m = BuildingFactory.GetNow(s); int v = m.Near.SurfaceGetArrayLen(0), f = m.Far.SurfaceGetArrayLen(0); nearOnce += v; farOnce += f; nearAll += (double)v * n; farAll += (double)f * n; triAll += (double)m.Far.SurfaceGetArrayIndexLen(0) / 3 * n; }
        GD.Print($"{specs.Count} models after {sw.Elapsed.TotalSeconds:0} s; near {nearOnce / 1e6:0.0}M corners once ({nearAll / c.Buildings.Count:0} a building), far {farOnce / 1e6:0.00}M once, {farAll / 1e6:0.0}M and {triAll / 1e6:0.0}M triangles if every building had its own ({farAll / c.Buildings.Count:0} a building)");
        foreach (var g in specs.GroupBy(p => p.Key.Look).OrderByDescending(g => g.Sum(p => p.Value * BuildingFactory.GetNow(p.Key).Far.SurfaceGetArrayLen(0))).Take(14)) GD.Print($"    {g.Key,-20} {g.Sum(p => p.Value),5} buildings, {g.Count(),4} models, far {g.Average(p => BuildingFactory.GetNow(p.Key).Far.SurfaceGetArrayLen(0)):0} corners, near {g.Average(p => BuildingFactory.GetNow(p.Key).Near.SurfaceGetArrayLen(0)):0}");
        foreach (var b in c.Buildings.Values.ToArray())
        {
            if (b.State == BuildState.Construction) continue; b.Planted = true; var x = b.Xform(); var (wf, wb) = b.Warp(); c.PlantYard(b);
            foreach (var t in BuildingFactory.GetNow(b.Spec).Trees) { var q = x * BuildingFactory.WarpPoint(b.Spec, wf, wb, new Vector3(t.X, 0, t.Z)); c.Trees.Add(c.Local(new TreeInst { X = q.X, Z = q.Z, Height = t.Height, Rot = t.Rot, Kind = t.Kind }), false); }
        }
        for (int i = 0; i < 26000; i++) { float x = 40 + (float)rng.NextDouble() * (W.Size - 80), z = 40 + (float)rng.NextDouble() * (W.Size - 80); if (Math.Abs(x - Mid) < 3230 && Math.Abs(z - Mid) < 3210) continue; c.Trees.Add(new TreeInst { X = x, Z = z, Kind = (byte)rng.Next(5), Height = 6 + 8 * (float)rng.NextDouble(), Rot = 6 * (float)rng.NextDouble() }, false); }
        SaveGame.Save(c, "zz far").Wait(); string made = System.IO.Path.Combine(SaveGame.Dir, "zz far.city"); System.IO.File.Move(made, file, true); GD.Print($"saved {new System.IO.FileInfo(file).Length / 1048576.0:0.0} MB after {sw.Elapsed.TotalSeconds:0} s, {c.Trees.Total:N0} trees"); BuildingFactory.Shutdown();
    }

    /// <summary>Lines one side of a street with lots: towers in the middle, houses outside, light industry in the east.</summary>
    static void Fill(City c, Strip st, Random rng)
    {
        var m = st.E.C.At(st.E.Length / 2); float d = m.DistanceTo(new Vector2(Mid, Mid)) / 3040; bool ave = st.E.T.Kind == RoadKind.Avenue, east = m.X > Mid + 1700 && Math.Abs(m.Y - Mid) < 1700; if (!st.E.T.Zonable) return;
        var z = east ? (ave ? Zone.IndHigh : Zone.IndMed) : ave ? (d < 0.35f ? Zone.ComHigh : d < 0.6f ? Zone.ComMed : Zone.ComLow) : d < 0.22f ? Zone.ResHigh : d < 0.5f ? Zone.ResMed : Zone.ResLow;
        foreach (var q in st.Cells) if (q != null && q.B == null) q.Zone = z; bool Free(ZoneCell q) => q != null && q.B == null;
        for (int a = 0; a < st.Cols;)
        {
            if (!Free(st.At(a, 0))) { a++; continue; } if (rng.Next(100) < 38) { a += rng.Next(2, 7); continue; } int run = 0; while (Free(st.At(a + run, 0))) run++; int got = 0;
            for (int t = 0; t < 8 && got == 0; t++)
            {
                var devs = Lots.ByZone[(int)z]; var dev = devs[rng.Next(devs.Length)]; var (s0, s1) = Lots.Stages(z); int stage = Math.Clamp(s1 - (int)(d * 5) + rng.Next(-1, 2), s0, s1); var look = Lots.PickLook(z, dev, stage, rng); var (w0, w1, d0, d1) = Lots.SizeWish(look, stage);
                if (run < w0) { look = z <= Zone.ResHigh ? Look.LiveWork : Look.ShopSmall; (w0, w1, d0, d1) = Lots.SizeWish(look, stage); }
                int w = Math.Min(run, Math.Max(rng.Next(w0, w1 + 1), rng.Next(w0, w1 + 1))), most = rng.Next(3) == 0 ? rng.Next(d0, d1 + 1) : d1, deep = 0; while (deep < Math.Min(most, Strip.Rows) && Enumerable.Range(a, w).All(k => Free(st.At(k, deep)))) deep++;
                if (deep < d0 || !ZoneGrid.LotQuad(st, a, a + w, deep, out var quad) || c.BuildingsIn(Poly.Bounds(quad)).Any(b => Poly.Penetration(b.Ground, quad) > 0.4f)) continue;
                float area = Poly.Area(quad); int wl = Lots.WealthOf(dev), seed = rng.Next(1, 1 << 20), luck = rng.Next(100); var e = st.E; float sm = e.C.Closest((quad[0] + quad[1]) * 0.5f, out _);
                var nb = new Building { Spec = new BuildingSpec(look, (byte)w, (byte)deep, (byte)stage, (byte)wl, seed), Zone = z, Dev = dev, Capacity = Lots.CapacityOf(look, dev, stage, area), Homes = Lots.HomesOf(look, stage, area, wl), Occupancy = 0.9f, Age = 300, Progress = 1, State = luck < 2 ? BuildState.Construction : luck < 4 ? BuildState.Abandoned : BuildState.Active, Y = e.HeightAt(sm) + 0.08f, Desirability = 0.7f, Edge = e, EdgeS = sm, EdgeSide = st.Side };
                if (nb.State == BuildState.Construction) nb.Progress = 0.1f + 0.8f * (float)rng.NextDouble(); nb.SetGround(quad); nb.Name = dev <= Dev.R3 ? null : c.NameMaker(nb.Spec); c.TestAdd(nb); got = w;
            }
            a += Math.Max(1, got);
        }
    }
}

/// <summary>For tests: what is drawn, and parts of it left out.</summary>
public partial class BuildingView
{
    internal bool Settled => Waiting == 0 && _ask.Count == 0 && _stale.Count == 0 && _jobs == 0 && _fitting == 0 && !_again;
    internal string Drawn => $"{_near.Count} detailed buildings, {_blocks.Count(k => k?.On != null && !k.Off)} blocks ({string.Join("/", Enumerable.Range(0, Levels).Select(l => _blocks.Count(k => k != null && k.Mesh[l] != null)))} meshes)";
    internal void ShowNear(bool on) { foreach (var v in _near) RenderingServer.InstanceSetVisible(v.Near, on); }
    internal void ShowBlocks(bool on) { foreach (var k in _blocks) if (k != null && k.Inst.IsValid) RenderingServer.InstanceSetVisible(k.Inst, on && !k.Off); }
}

public sealed partial class City
{
    /// <summary>For tests: puts a finished lot in the city as it is, and takes one out.</summary>
    public void TestAdd(Building b) => Register(b);
    public void TestDrop(Building b) => Unregister(b);
}
