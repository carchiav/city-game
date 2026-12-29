using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>
/// Films a flight through a city, picture by picture at a fixed step, however slow the PC is, and hands each picture straight to ffmpeg.
/// --city file --plan file --out folder [--only name,name] [--still 3: only so many pictures of each shot, as JPEG] [--size 2400x1350, no more than fits the screen] [--fps 30] [--hour 17.6]
/// The plan: "shot name seconds", then lines "seconds place distance pitch yaw [height]". Place is lat,lon or x,z in the whole San Diego. Angles in degrees: yaw 0 looks north, 90 west, 180 south, -90 east.
/// It starts itself a second time with --fixed-fps, which only the command line can set. Makes out\name.mp4 for each shot; what puts them together is film.ps1.
/// </summary>
public partial class Flight : Node3D
{
    sealed class Key { public float T, Dist, Pitch, Yaw, Up; public Vector2 P; } sealed class Shot { public string Name; public float Secs; public List<Key> K = new(); public float[] Y; public float Hour = -1; public string Ride; public Vector2 Near; } (TransitLine l, int unit)? _train; Vector3? _ride;
    Game _g; Process _child; static readonly System.Globalization.CultureInfo Inv = System.Globalization.CultureInfo.InvariantCulture; static float F(string s) => float.Parse(s, Inv);
    async Task Frame() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); async Task Drawn() => await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
    public override async void _Ready()
    {
        if (ShotRig.Arg("child") == "") { Again(); return; }
        try { await Run(); } catch (Exception e) { GD.Print("BAD  stopped: " + e); } GetTree().Quit();
    }
    void Again()
    {
        var i = new ProcessStartInfo(OS.GetExecutablePath()) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true }; var size = ShotRig.Arg("size", "2400x1350"); foreach (string a in new[] { "--path", ProjectSettings.GlobalizePath("res://").TrimEnd('/'), "--windowed", "--resolution", size, "--disable-vsync", "--fixed-fps", ShotRig.Arg("fps", "30"), "res://tests/Flight.tscn", "--" }.Concat(OS.GetCmdlineUserArgs()).Append("--child").Append("1")) i.ArgumentList.Add(a);
        i.Environment["DOTNET_GCConserveMemory"] = "7"; /* the whole of San Diego needs more than 12 GB */ _child = Process.Start(i); _child.OutputDataReceived += (_, e) => { if (e.Data != null) Console.WriteLine(e.Data); }; _child.ErrorDataReceived += (_, e) => { if (e.Data != null) Console.WriteLine(e.Data); }; _child.BeginOutputReadLine(); _child.BeginErrorReadLine(); Engine.MaxFps = 5;
    }
    public override void _Process(double delta) { if (_child is { HasExited: true }) { _child.WaitForExit(); _child = null; GetTree().Quit(); } }

    static List<Shot> Plan(string file)
    {
        var all = new List<Shot>(); foreach (string raw in File.ReadLines(file)) { string l = raw.Split('#')[0].Trim(); if (l == "") continue; var w = l.Split(' ', StringSplitOptions.RemoveEmptyEntries); if (w[0] == "shot") { all.Add(new Shot { Name = w[1], Secs = F(w[2]), Hour = w.Length > 3 ? F(w[3]) : -1 }); continue; } if (w[0] == "ride") { var n = w[2].Split(","); all[^1].Ride = w[1]; all[^1].Near = new Vector2(F(n[0]), F(n[1])) - new Vector2(20480, 53248) - W.Origin; continue; }
            var q = w[1].Split(','); float a = F(q[0]), b = F(q[1]); var p = b < 0 ? RealLandTest.Spot(double.Parse(q[0], Inv), double.Parse(q[1], Inv)) : new Vector2(a, b) - new Vector2(20480, 53248); all[^1].K.Add(new Key { T = F(w[0]), P = p - W.Origin, Dist = MathF.Log(F(w[2])), Pitch = Mathf.DegToRad(F(w[3])), Yaw = Mathf.DegToRad(F(w[4])), Up = w.Length > 5 ? F(w[5]) : 0 }); }
        return all;
    }
    /// <summary>A curve through the keys, at the same pace on both sides of each.</summary>
    static float Curve(Shot s, float t, Func<Key, float> of)
    {
        var k = s.K; if (k.Count == 1) return of(k[0]); int i = 0; while (i < k.Count - 2 && t > k[i + 1].T) i++; float Slope(int j) => j == 0 ? (of(k[1]) - of(k[0])) / (k[1].T - k[0].T) : j == k.Count - 1 ? (of(k[j]) - of(k[j - 1])) / (k[j].T - k[j - 1].T) : (of(k[j + 1]) - of(k[j - 1])) / (k[j + 1].T - k[j - 1].T);
        float h = k[i + 1].T - k[i].T, u = (t - k[i].T) / h, u2 = u * u, u3 = u2 * u; return (2 * u3 - 3 * u2 + 1) * of(k[i]) + (u3 - 2 * u2 + u) * h * Slope(i) + (3 * u2 - 2 * u3) * of(k[i + 1]) + (u3 - u2) * h * Slope(i + 1);
    }
    static Vector2 At(Shot s, float t) => new(Curve(s, t, k => k.P.X), Curve(s, t, k => k.P.Y));
    /// <summary>The height of what the camera looks at: that of the land, evened out over two seconds, so that it does not bob.</summary>
    static void Level(Shot s, City c, int fps) { int n = (int)(s.Secs * fps); float H(int i) { var p = At(s, Math.Clamp(i / (float)fps, 0, s.Secs)); return Math.Max(0, c.Hf.Sample(p.X, p.Y)); } var raw = Enumerable.Range(0, n + 1).Select(H).ToArray(); s.Y = new float[n + 1]; int r = fps * 2; for (int i = 0; i <= n; i++) { float a = 0, b = 0; for (int j = -r; j <= r; j++) { float w = 1 + MathF.Cos(j * MathF.PI / (r + 1)); a += w * raw[Math.Clamp(i + j, 0, n)]; b += w; } s.Y[i] = a / b; } }
    (Vector3 focus, float dist, float pitch, float yaw, Vector3 eye) View(Shot s, int i, int fps) { float t = i / (float)fps; var p = At(s, t); var f = new Vector3(p.X, s.Y[Math.Min(i, s.Y.Length - 1)] + Curve(s, t, k => k.Up), p.Y); if (_ride is { } on) f = on; float d = MathF.Exp(Curve(s, t, k => k.Dist)), a = Curve(s, t, k => k.Pitch), y = Curve(s, t, k => k.Yaw); return (f, d, a, y, f + d * new Vector3(MathF.Sin(y) * MathF.Cos(a), MathF.Sin(a), MathF.Cos(y) * MathF.Cos(a))); }
    void Look(Shot s, int i, int fps) { var (f, d, a, y, _) = View(s, i, fps); var r = _g.Rig; r.Follow = f; r.Focus = f; r.Dist = d; r.Pitch = a; r.Yaw = y; r.Jump(); }

    /// <summary>How much room there is under and around the camera on its way: land, buildings, trees (as if 14 m tall everywhere), roads and bridges.</summary>
    void Room(Shot s, City c, int fps)
    {
        float least = 1e9f; string where = ""; for (int i = 0; i < s.Y.Length; i += 5)
        {
            var e = View(s, i, fps).eye; var at = new Vector2(e.X, e.Z); float top = Math.Max(0, c.Hf.Sample(at.X, at.Y)) + 14; string what = "land"; var box = new Rect2(at, Vector2.Zero).Grow(45);
            foreach (var b in c.BuildingsIn(box)) { float h = b.Y + (BuildingFactory.Shape(b.Shape)?.Height ?? 0); if (h > top) { top = h; what = b.Look.ToString(); } } foreach (var q in c.Net.EdgesIn(box)) { float h = q.HeightAt(q.C.Closest(at, out float d)) + 6; if (d < 45 && h > top) { top = h; what = "road"; } }
            if (e.Y - top < least) { least = e.Y - top; where = $"{what} after {i / (float)fps:0.0} s, eye {e.Y:0} m"; }
        }
        GD.Print($"{(least < 15 ? "BAD " : "ok  ")} {s.Name}: at least {least:0} m of room, {where}");
    }

    async Task Run()
    {
        var clock = Stopwatch.StartNew(); DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.NoFocus, true); string dir = ShotRig.Arg("out"); Directory.CreateDirectory(dir); int fps = int.Parse(ShotRig.Arg("fps", "30")), stills = int.Parse(ShotRig.Arg("still", "0")); float hour = F(ShotRig.Arg("hour", "17.6")); string file = ShotRig.Arg("city");
        Gfx.Set(GfxPreset.Ultra); Game.TestCity = () => { var q = SaveGame.Load(file); q.CivicSize = BuildingFactory.CivicSize; q.NameMaker = Names.Make; return q; }; _g = new Game(); AddChild(_g); _g.HoldHour = hour; while (_g.Life == null || _g.Busy) await Frame(); Gfx.Set(GfxPreset.Ultra); var c = _g.City; _g.Hud.Visible = false; _g.Ov.Visible = false; c.Speed = 1; c.SetHour(hour); GD.Print($"open after {clock.Elapsed.TotalSeconds:0} s, {c.Population} people, {c.Buildings.Count} buildings, memory {Process.GetCurrentProcess().WorkingSet64 / 1e9:0.0} GB, corner {W.TX},{W.TZ}");
        async Task Count() { while (!c.Counted && clock.Elapsed.TotalSeconds < 200) { Calm(c); await Frame(); } GD.Print($"traffic counted: {c.Counted}, after {clock.Elapsed.TotalSeconds:0} s"); c.WarmUp(); } bool counted = false; string only = ShotRig.Arg("only"); var plan = Plan(ShotRig.Arg("plan")).Where(s => only == "" || only.Split(',').Contains(s.Name)).ToList();
        foreach (var s in plan)
        {
            if (stills > 0 ? File.Exists(Path.Combine(dir, $"{s.Name} {stills - 1}.jpg")) : File.Exists(Path.Combine(dir, s.Name + ".mp4"))) continue; if (!counted && (s.Name != "county" || stills > 0)) { counted = true; await Count(); } /* a run that was cut off goes on where it stopped */
            if (!s.K.All(k => W.Inside(k.P.X, k.P.Y, -700))) { GD.Print($"{s.Name}: not in this city"); continue; } Level(s, c, fps); _train = null; _ride = null; Room(s, c, fps); int n = (int)(s.Secs * fps); { float h = s.Hour >= 0 ? s.Hour : hour; _g.HoldHour = h; c.SetHour(h); } c.WarmUp(); for (int q = 0; s.Ride != null && _train == null && q < 1500; q++) { Calm(c); c.Speed = 3; Look(s, 0, fps); await Frame(); Track(s); } c.Speed = 1;
            if (stills > 0) { for (int k = 0; k < stills; k++) { int i = stills == 1 ? n / 2 : n * k / (stills - 1); await Settled(s, i, fps, 2.5); await Drawn(); var im = GetViewport().GetTexture().GetImage(); im.Resize(1280, 720, Image.Interpolation.Lanczos); im.SaveJpg(Path.Combine(dir, $"{s.Name} {k}.jpg"), 0.88f); GD.Print($"  {s.Name} {k}: {_g.Life.Cars.Count} cars, {clock.Elapsed.TotalSeconds:0} s"); } continue; }
            await Settled(s, 0, fps, 6); await Film(s, n, fps, dir, c); GD.Print($"  {s.Name}: {n} pictures, {clock.Elapsed.TotalSeconds:0} s after the start, {_g.Life.Cars.Count} cars");
        }
        GD.Print($"FLIGHT DONE, memory at most {Process.GetCurrentProcess().PeakPagedMemorySize64 / 1e9:0.0} GB");
    }
    static void Calm(City c) { while (c.Current is { } m) c.Answer(m, 0); if (c.Paused) c.Paused = false; }
    /// <summary>Keeps the camera with a train: the one of that line that is nearest to the given place when the shot begins.</summary>
    void Track(Shot s)
    {
        if (s.Ride == null) return; var all = _g.Life.Trains.Where(t => t.l.Name.Contains(s.Ride)).ToList(); if (all.Count == 0) return;
        if (_train is not { } me || !all.Any(t => t.l == me.l && t.unit == me.unit)) { var close = all.Where(t => new Vector2(t.p.X, t.p.Z).DistanceTo(s.Near) < 5000).ToList(); /* the list is still that of the last place for a moment */ if (close.Count == 0) return; var first = close.OrderBy(t => new Vector2(t.p.X, t.p.Z).DistanceTo(s.Near)).First(); _train = me = (first.l, first.unit); _ride = first.p; GD.Print($"  {s.Name}: with {first.l.Name}, train {first.unit}, {new Vector2(first.p.X, first.p.Z).DistanceTo(s.Near):0} m from the place"); }
        var p = all.First(t => t.l == me.l && t.unit == me.unit).p; _ride = _ride is { } was && was.DistanceTo(p) < 150 ? was.Lerp(p, 0.2f) : p;
    }
    /// <summary>Stays at one place until everything around is built and its streets are full, at least three seconds of the city.</summary>
    async Task Settled(Shot s, int i, int fps, double most)
    {
        var w = Stopwatch.StartNew(); int calm = 0; for (int f = 0; w.Elapsed.TotalSeconds < most * 3 && (f < 90 || calm < 10); f++) { Calm(_g.City); Track(s); Look(s, i, fps); await Frame(); calm = _g.Blds.Waiting + _g.Roads.Waiting + _g.Yards.Near < 40 && (_g.Life.AllThere || w.Elapsed.TotalSeconds > most) ? calm + 1 : 0; }
        GD.Print($"  {s.Name}: ready after {w.Elapsed.TotalSeconds:0.0} s; waiting buildings {_g.Blds.Waiting}, roads {_g.Roads.Waiting}, yards {_g.Yards.Near}");
    }
    async Task Film(Shot s, int n, int fps, string dir, City c)
    {
        Process ff = null; Stream to = null; Task last = Task.CompletedTask; int late = 0; var w = Stopwatch.StartNew();
        for (int i = 0; i < n; i++)
        {
            Calm(c); Track(s); Look(s, i, fps); await Frame(); Look(s, i, fps); await Drawn(); var im = GetViewport().GetTexture().GetImage(); if (im.GetFormat() != Image.Format.Rgba8) im.Convert(Image.Format.Rgba8); late = Math.Max(late, _g.Blds.Waiting + _g.Yards.Near);
            if (ff == null)
            {
                var p = new ProcessStartInfo(@"C:\ffmpeg\bin\ffmpeg.exe") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, Arguments = $"-y -v error -f rawvideo -pix_fmt rgba -s {im.GetWidth()}x{im.GetHeight()} -r {fps} -i - -vf \"crop=w=min(iw\\,trunc(ih*8/9)*2):h=ih,scale=1920:1080:flags=lanczos:out_color_matrix=bt709:out_range=tv,format=yuv420p\" -c:v libx264 -preset fast -crf 15 -colorspace bt709 -color_primaries bt709 -color_trc bt709 -color_range tv \"{Path.Combine(dir, s.Name + ".part.mp4")}\"" };
                ff = Process.Start(p); to = ff.StandardInput.BaseStream; GD.Print($"  pictures of {im.GetWidth()} x {im.GetHeight()}");
            }
            await last; var px = im.GetData(); last = to.WriteAsync(px, 0, px.Length);
        }
        await last; to.Close(); ff.WaitForExit(); GD.Print($"  {s.Name}: {w.Elapsed.TotalMilliseconds / n:0} ms a picture, at most {late} things not built yet, ffmpeg {ff.ExitCode}"); if (ff.ExitCode == 0) File.Move(Path.Combine(dir, s.Name + ".part.mp4"), Path.Combine(dir, s.Name + ".mp4"), true);
    }
}