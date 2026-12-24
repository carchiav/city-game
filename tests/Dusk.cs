using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>Looks at roofs and shadows while the sun moves: what flickers from picture to picture, on which building, and how much.</summary>
public partial class Dusk : Node3D
{
    Game _g; City _c; string _dir; SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    public override async void _Ready() { try { await All(); } catch (Exception e) { GD.Print("BAD  stopped: " + e); } GetTree().Quit(); }
    async Task<Image> Grab() { await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); var i = GetViewport().GetTexture().GetImage(); i.Convert(Image.Format.Rgb8); return i; }
    static float[] Lum(Image i) { var d = i.GetData(); var l = new float[d.Length / 3]; for (int k = 0; k < l.Length; k++) l[k] = d[k * 3] * 0.3f + d[k * 3 + 1] * 0.59f + d[k * 3 + 2] * 0.11f; return l; }

    static readonly List<Building> _all = new();
    /// <summary>One of every building there is, in rows.</summary>
    static City Make()
    {
        var c = City.Founded(Difficulty.Relaxed, 4); c.Name = "Dusk"; c.CivicSize = BuildingFactory.CivicSize; c.NameMaker = Names.Make; c.Free = true; c.ChapterDay = 1; for (int i = 0; i < c.Hf.H.Length; i++) c.Hf.H[i] = 14; c.Prepare(); int k = 0; for (int z = 0; z < 9; z++) SimTest.Road(c, RoadKind.Road, new Vector2(3380, 3600 + z * 84), new Vector2(4100, 3600 + z * 84));
        foreach (var look in Enum.GetValues<Look>()) { if (look >= Look.Count || CivicDef.Of(look) != null) continue; int stage = look is Look.ApartmentTower or Look.OfficeTower ? 7 : 4; var (w0, w1, d0, d1) = Lots.SizeWish(look, stage); var b = c.PlaceFree(look, stage, 2, 3 + k, new Vector2(3430 + k % 8 * 84, 3600 + k / 8 * 84 + 9 + Math.Min(d1, d0 + 1) * 4), -MathF.PI / 2, (w0 + w1 + 1) / 2, Math.Min(d1, d0 + 1), false); k++; if (b == null) { GD.Print("  no " + look); continue; } b.State = BuildState.Active; b.Occupancy = 1; b.Powered = b.Watered = true; _all.Add(b); }
        return c;
    }

    async Task All()
    {
        _dir = ShotRig.Arg("out"); System.IO.Directory.CreateDirectory(_dir); DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.NoFocus, true); DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1600, 900)); DisplayServer.WindowSetPosition(new Vector2I(-4000, 100));
        string file = ShotRig.Arg("city"); Game.TestCity = file != "" ? () => SaveGame.Load(file) : Make; _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); _c = _g.City; while (_c.Current is { } m) _c.Answer(m, 0); _g.Hud.Visible = false; _c.Paused = true; _g.Life.Empty = true;
        SkyRig.Hold = ShotRig.Arg("hold", "0") == "1"; var preset = Enum.Parse<GfxPreset>(ShotRig.Arg("preset", "High")); GraphicsSettings.Apply(preset, GetViewport(), _g.Sky); int most = int.Parse(ShotRig.Arg("frames", "7")); float step = float.Parse(ShotRig.Arg("step", "0.004")); var hours = ShotRig.Arg("hours", "6,6.6,19.4,20").Split(',').Select(float.Parse).ToArray();
        var spots = new List<(string n, Vector3 at, float dist, float pitch, float yaw)>(); if (ShotRig.Arg("x") is { Length: > 0 } sx) spots.Add(("spot", new Vector3(float.Parse(sx), 0, float.Parse(ShotRig.Arg("z"))), float.Parse(ShotRig.Arg("dist", "120")), float.Parse(ShotRig.Arg("pitch", "0.6")), float.Parse(ShotRig.Arg("yaw", "0.4"))));
        else if (file == "") for (int z = 0; z * 8 < _all.Count; z += 2) for (int x = 0; x < 8; x += 4) spots.Add(($"block {z} {x}", new Vector3(3430 + (x + 1.5f) * 84, 14, 3600 + (z + 1) * 84), 190, 0.75f, 0.1f));
        else { var seen = new List<Building>(); foreach (var b in _c.Buildings.Values.OrderByDescending(b => BuildingFactory.HeightFor(b.Look, b.Spec.Stage) * b.Spec.WidthCells)) if (seen.All(o => o.Look != b.Look && o.Center.DistanceTo(b.Center) > 90)) seen.Add(b); foreach (var b in seen.Take(int.Parse(ShotRig.Arg("spots", "4")))) spots.Add((b.Look.ToString(), new Vector3(b.Center.X, b.Y, b.Center.Y), 130, 0.7f, 0.5f)); }
        bool pan = ShotRig.Arg("mode", "sun") == "pan", film = ShotRig.Arg("mode") == "film"; int only = int.Parse(ShotRig.Arg("spots", "99")); if (spots.Count > only) spots = spots.Skip(int.Parse(ShotRig.Arg("skip", "0"))).Take(only).ToList(); foreach (string look in ShotRig.Arg("presets", preset.ToString()).Split(",")) foreach (string way in ShotRig.Arg("ways", "glide").Split(",")) { preset = Enum.Parse<GfxPreset>(look); GraphicsSettings.Apply(preset, GetViewport(), _g.Sky); SkyRig.Hold = way == "hold" || ShotRig.Arg("hold", "0") == "1"; SkyRig.Plain = way == "plain"; int k0 = 0; var total = new Dictionary<string, int>(); var flick = new Dictionary<string, double>(); foreach (var (n, at, dist, pitch, yaw) in spots)
        {
            _g.HoldHour = hours[0]; _g.Rig.Focus = new Vector3(at.X, _c.Hf.Sample(at.X, at.Z), at.Z); _g.Rig.Dist = dist; _g.Rig.Pitch = pitch; _g.Rig.Yaw = yaw; _g.Rig.Jump(); for (int i = 0; i < 20 || (_g.Blds.Waiting > 0 || _g.Yards.Waiting > 0) && i < 2000; i++) await Frame(); for (int i = 0; i < 30; i++) await Frame();
            // Which building every fourth pixel belongs to.
            var size = GetViewport().GetVisibleRect().Size; int gw = (int)size.X / 4, gh = (int)size.Y / 4; var who = new string[gw * gh]; for (int y = 0; y < gh; y++) for (int x = 0; x < gw; x++) who[y * gw + x] = Hit(new Vector2(x * 4 + 2, y * 4 + 2)); foreach (var w in who) total[w] = total.GetValueOrDefault(w) + hours.Length;
            if (ShotRig.Arg("mode") == "cost")
            {
                DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled); Engine.MaxFps = 0; foreach (float h in hours) { _g.HoldHour = h; for (int i = 0; i < 30; i++) await Frame(); RenderingServer.ViewportSetMeasureRenderTime(GetViewport().GetViewportRid(), true); double gpu = 0; ulong t0 = Time.GetTicksUsec(); for (int k = 0; k < 150; k++) { _g.HoldHour = h + k * 0.0004f; await Frame(); gpu += RenderingServer.ViewportGetMeasuredRenderTimeGpu(GetViewport().GetViewportRid()); } GD.Print($"  {preset} {way} at {h}: {(Time.GetTicksUsec() - t0) / 150000.0:0.00} ms a picture, of which the graphics card {gpu / 150:0.00}"); }
                continue;
            }
            if (film)
            {
                // A film from the first hour to the last: which roofs and walls jump from one picture to the next, and when.
                float h0 = hours[0], h1 = hours[^1]; int all_ = gw * gh; var mean = new double[most]; int roofs = who.Count(w => w is not ("ground" or "sky")); float[] was = null; var jump = new float[all_]; var at_ = new int[most]; var sumBy = new Dictionary<string, double>(); _g.HoldHour = h0; for (int i = 0; i < 40; i++) await Frame(); Image one = null; for (int k = 0; k < most; k++) { _g.HoldHour = Mathf.Lerp(h0, h1, k / (most - 1f)); await Frame(); var img = await Grab(); if (k == most / 2) one = img; var full = Lum(img); var now = new float[all_]; int w0 = img.GetWidth(); for (int y = 0; y < gh; y++) for (int x = 0; x < gw; x++) now[y * gw + x] = full[(int)((y * 4 + 2) * img.GetHeight() / size.Y) * w0 + (int)((x * 4 + 2) * w0 / size.X)]; if (was != null) for (int p = 0; p < all_; p++) { if (who[p] is "ground" or "sky") continue; float d = MathF.Abs(now[p] - was[p]); mean[k] += (now[p] - was[p]) / roofs; jump[p] = Math.Max(jump[p], d); if (d > 2.5f) at_[k]++; } was = now; }
                if (k0++ == 0) GD.Print($"  picture {one.GetWidth()} x {one.GetHeight()}, view {size}"); var heat = new byte[all_ * 3]; for (int p = 0; p < all_; p++) { heat[p * 3] = (byte)Math.Min(255, jump[p] * 8); heat[p * 3 + 1] = heat[p * 3 + 2] = (byte)(was[p] * 0.4f); if (jump[p] > 2.5f) flick[who[p]] = flick.GetValueOrDefault(who[p]) + hours.Length; } Image.CreateFromData(gw, gh, false, Image.Format.Rgb8, heat).SavePng(System.IO.Path.Combine(_dir, $"{preset} {n} film.png")); one.SavePng(System.IO.Path.Combine(_dir, $"{preset} {n} film still.png"));
                GD.Print($"  {n}: buildings go from {mean.Sum():+0.0;-0.0} in all, but {(mean.Sum(Math.Abs) - Math.Abs(mean.Sum())) / 2:0.00} up and down; largest change in one picture {mean.Max(Math.Abs):0.00}; steps: {string.Join(" ", mean.Select((m, k) => (m, k)).Where(q => Math.Abs(q.m) > 0.25).Take(14).Select(q => $"{q.k}:{q.m:+0.0;-0.0}"))}");
                GD.Print($"  {n}: jumps at {string.Join(", ", Enumerable.Range(0, most).Where(k => at_[k] > 25).OrderByDescending(k => at_[k]).Take(12).OrderBy(k => k).Select(k => $"{Mathf.Lerp(h0, h1, k / (most - 1f)):0.00} ({at_[k]})"))}"); continue;
            }
            foreach (float h in hours)
            {
                _g.HoldHour = h; for (int i = 0; i < 5; i++) await Frame(); var l = new List<float[]>(); Image first = null, last = null; for (int k = 0; k < most; k++) { if (pan) { _g.Rig.Focus += new Vector3(0.013f, 0, 0.009f); _g.Rig.Jump(); } else _g.HoldHour = h + k * step; await Frame(); await Frame(); last = await Grab(); first ??= last; l.Add(Lum(last)); }
                // Light that only grows or fades is fine. What goes up and down again is flicker.
                int wide = last.GetWidth(), high = last.GetHeight(); var heat = new byte[l[0].Length * 3]; for (int p = 0; p < l[0].Length; p++) { float f = 0; for (int k = 1; k + 1 < most; k++) { float a = l[k][p] - l[k - 1][p], b = l[k + 1][p] - l[k][p]; if (a * b < 0) f = Math.Max(f, Math.Min(MathF.Abs(a), MathF.Abs(b))); } heat[p * 3] = (byte)Math.Min(255, f * 8); heat[p * 3 + 1] = heat[p * 3 + 2] = (byte)(l[0][p] * 0.3f); int px = (int)(p % wide * size.X / wide / 4), py = (int)(p / wide * size.Y / high / 4); if (f >= 6 && px < gw && py < gh) flick[who[py * gw + px]] = flick.GetValueOrDefault(who[py * gw + px]) + 1 / 16.0; }
                first.SavePng(System.IO.Path.Combine(_dir, $"{preset} {way} {n} {h:0.0}.png")); Image.CreateFromData(wide, high, false, Image.Format.Rgb8, heat).SavePng(System.IO.Path.Combine(_dir, $"{preset} {way} {n} {h:0.0} flicker.png"));
            }
        }
        foreach (var (k, v) in flick.Where(q => total[q.Key] > 300).OrderByDescending(q => q.Value / total[q.Key]).Take(14)) GD.Print($"  {k}: {1000 * v / total[k]:0.0} of 1,000 pixels flicker"); double all = 1000 * flick.Where(q => q.Key is not ("ground" or "sky")).Sum(q => q.Value) / total.Where(q => q.Key is not ("ground" or "sky")).Sum(q => q.Value); GD.Print($"{preset} {way}, {(pan ? "camera moves" : "sun moves")}, hours {string.Join(" ", hours)}: buildings {all:0.0} of 1,000, ground {1000 * flick.GetValueOrDefault("ground") / Math.Max(1, total.GetValueOrDefault("ground")):0.0}"); }
    }
    /// <summary>What a pixel shows: the roof or a wall of a building, a tree, or the ground.</summary>
    string Hit(Vector2 px)
    {
        var cam = GetViewport().GetCamera3D(); var o = cam.ProjectRayOrigin(px); var d = cam.ProjectRayNormal(px); if (!_c.Hf.Raycast(o, d, out var g)) return "sky"; float far = o.DistanceTo(g); for (float t = Math.Max(0, far - 150); t < far; t += 0.7f) { var p = o + d * t; var b = _c.BuildingAt(new Vector2(p.X, p.Z)); if (b != null && p.Y < b.Y + BuildingFactory.HeightFor(b.Look, b.Spec.Stage) && p.Y > b.Y + 2.5f) return b.Look.ToString(); } return "ground";
    }
}
