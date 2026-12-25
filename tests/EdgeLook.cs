using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>
/// Where the player's land ends: pictures along the edge, from the street up to 2 km, at any hour, and what a frame costs there. The places are found by themselves: where woods, meadow, a slope or a shore meets the edge.
/// --map 0..6 --seed 7 or --city file, --grow "2,0;2,1" buys squares first, --spots wood,plain,steep,shore, --views street,out,near,air,high,top, --hours 10,20,23, --preset 0..3, --tag name, --sheet 1 (four pictures on one), --time 1 (only numbers), --out folder.
/// </summary>
public partial class EdgeLook : Node3D
{
    Game _g; City _c; async Task Frame() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    public override async void _Ready() { try { await Run(); } catch (Exception e) { GD.Print("BAD  stopped: " + e); } GetTree().Quit(); }
    record struct Place(string Name, Vector2 P, Vector2 Out);

    /// <summary>Points every 32 m along the edge of the land that is the city's, with the way out.</summary>
    static IEnumerable<(Vector2 p, Vector2 o)> Along()
    {
        for (int z = 0; z < W.Tiles; z++) for (int x = 0; x < W.Tiles; x++) if (W.Owned(x, z)) foreach (var (dx, dz) in new[] { (0, -1), (1, 0), (0, 1), (-1, 0) }) if (!W.Owned(x + dx, z + dz)) for (float t = 300; t < W.Tile - 300; t += 32) { var o = new Vector2(dx, dz); yield return (new Vector2(x + 0.5f, z + 0.5f) * W.Tile + o * W.Tile / 2 + new Vector2(-dz, dx) * (t - W.Tile / 2), o); }
    }
    List<Place> Find(string[] want)
    {
        var l = new List<Place>(); var hf = _c.Hf; int Trees(Vector2 q, float r, bool tall) { int n = 0; for (int j = (int)((q.Y - r) / 128); j <= (int)((q.Y + r) / 128); j++) for (int i = (int)((q.X - r) / 128); i <= (int)((q.X + r) / 128); i++) if (i >= 0 && j >= 0 && i < TreeField.ChunkN && j < TreeField.ChunkN) foreach (var t in _c.Trees.Chunks[j * TreeField.ChunkN + i]) if ((!tall || t.Height > 5) && new Vector2(t.X, t.Z).DistanceTo(q) < r) n++; return n; }
        float H(Vector2 q) => hf.Sample(q.X, q.Y); var all = Along().ToList(); void Add(string n, Func<Vector2, Vector2, float> score) { if (want.Contains(n)) { var b = all.MaxBy(a => score(a.p, a.o)); l.Add(new(n, b.p, b.o)); } }
        bool only = ShotRig.Arg("side", "") is { Length: > 0 } sd; if (only) { var o = int.Parse(ShotRig.Arg("side")) switch { 0 => new Vector2(0, -1), 1 => new Vector2(1, 0), 2 => new Vector2(0, 1), _ => new Vector2(-1, 0) }; all = all.Where(a => a.o == o).ToList(); }
        if (ShotRig.Arg("inner") == "1") all = all.Where(a => { var q = a.p + a.o * 50; return q.X > 0 && q.Y > 0 && q.X < W.Size && q.Y < W.Size; }).ToList(); // where land nobody owns lies inside the square
        Add("wood", (p, o) => Math.Min(Trees(p - o * 70, 90, true), 190) + 0.2f * Trees(p - o * 260, 90, true) - 90 * hf.Slope(p.X, p.Y)); Add("plain", (p, o) => H(p) < 4 ? -999 : -Trees(p - o * 90, 110, false) - 200 * hf.Slope(p.X - o.X * 60, p.Y - o.Y * 60) - (H(p - o * 100) < 4 ? 200 : 0));
        Add("steep", (p, o) => H(p) < 12 ? -999 : Math.Min(hf.Slope(p.X - o.X * 30, p.Y - o.Y * 30), 0.8f) + Math.Min(hf.Slope(p.X - o.X * 90, p.Y - o.Y * 90), 0.8f)); Add("shore", (p, o) => { var t = new Vector2(-o.Y, o.X) * 60; return MathF.Abs(H(p)) > 1 ? -999 : MathF.Abs(H(p + t) - H(p - t)) > 1 && H(p + t) * H(p - t) < 0 ? 10 - MathF.Abs(H(p)) : -10; }); return l;
    }
    async Task Run()
    {
        DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.NoFocus, true); DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1600, 900)); string dir = Qa.Out("user://edge"), file = Qa.City, tag = ShotRig.Arg("tag", "edge"); System.IO.Directory.CreateDirectory(dir); int map = int.Parse(ShotRig.Arg("map", "2")), seed = int.Parse(ShotRig.Arg("seed", "7"));
        var more = ShotRig.Arg("grow", "") is { Length: > 1 } gr ? gr.Split(';').Select(s => s.Split(',')).Select(v => (int.Parse(v[0]), int.Parse(v[1]))).ToArray() : null;
        Game.TestCity = () => { City c; if (file != "") c = SaveGame.Load(file); else c = Game.Fresh("Edge", (MapKind)map, seed, free: true); c.CivicSize = BuildingFactory.CivicSize; c.NameMaker = Names.Make; if (more != null) { c = SaveGame.Grow(c, more)(); c.CivicSize = BuildingFactory.CivicSize; c.NameMaker = Names.Make; } if (file == "") c.Prepare(); return c; };
        ulong t0 = Time.GetTicksMsec(); _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); _c = _g.City; GD.Print($"open in {Time.GetTicksMsec() - t0} ms, {W.Tiles} squares wide, {W.OwnedCount} owned, video memory {Performance.GetMonitor(Performance.Monitor.RenderVideoMemUsed) / 1048576:0} MB"); while (_c.Current is { } m) { _c.Answer(m, 0); await Frame(); } _c.Paused = true; _g.Hud.Visible = false;
        if (ShotRig.Arg("share") == "1") { Share(); return; }
        string look = ShotRig.Arg("views", "street,out,near,air,high,top"); bool time = ShotRig.Arg("time") == "1", sheet = ShotRig.Arg("sheet") == "1"; DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled); Engine.MaxFps = 0; RenderingServer.ViewportSetMeasureRenderTime(GetViewport().GetViewportRid(), true);
        var spots = ShotRig.Arg("at", "") is { Length: > 1 } at ? at.Split(';').Select((s, i) => { var v = s.Split(','); return new Place("at" + i, new Vector2(float.Parse(v[0]), float.Parse(v[1])), new Vector2(float.Parse(v[2]), float.Parse(v[3]))); }).ToList() : Find(ShotRig.Arg("spots", "wood,plain,steep").Split(',')); string who = file != "" ? System.IO.Path.GetFileNameWithoutExtension(file) : ((MapKind)map).ToString();
        foreach (int preset in ShotRig.Arg("preset", "3").Split(',').Select(int.Parse))
        {
            Gfx.Set((GfxPreset)preset); foreach (var s in spots) foreach (float hour in ShotRig.Arg("hours", "10").Split(',').Select(float.Parse))
            {
                _g.HoldHour = hour; Image page = null; int k = 0; if (!time) GD.Print($"{who} {s.Name} at ({s.P.X:0},{s.P.Y:0}) out {s.Out.X:0},{s.Out.Y:0}"); foreach (var v in look.Split(','))
                {
                    var (dist, pitch, turn, back) = v switch { "street" => (26f, 0.10f, 0.35f, 4f), "out" => (60f, 0.13f, 1.571f, 10f), "near" => (130f, 0.45f, 0.1f, 0f), "air" => (260f, 0.5f, 0.2f, 0f), "high" => (700f, 0.4f, 0.7f, 0f), "top" => (2000f, 0.7f, 0.3f, 0f), "down" => (1300f, 1.35f, 0f, 0f), _ => (2600f, 0.25f, 1.2f, 0f) };
                    // looking along the edge with the land outside on the right, then turned towards it
                    var tan = new Vector2(s.Out.Y, -s.Out.X); var cam = tan * -MathF.Cos(turn) - s.Out * MathF.Sin(turn); var p = s.P - s.Out * back; var rig = _g.Rig; rig.Focus = new Vector3(p.X, Math.Max(0, _c.Hf.Sample(p.X, p.Y)) + Math.Min(1.4f, dist * 0.05f), p.Y); rig.Dist = dist; rig.Pitch = pitch; rig.Yaw = MathF.Atan2(cam.X, cam.Y); rig.Jump();
                    if (time)
                    {
                        for (int i = 0; i < 60; i++) await Frame(); var gpu = new List<double>(); var cpu = new List<double>(); var all = new List<double>(); ulong a = Time.GetTicksUsec(), b0 = a; while (Time.GetTicksUsec() - b0 < 1_500_000) { await Frame(); ulong b = Time.GetTicksUsec(); all.Add((b - a) / 1000.0); a = b; gpu.Add(RenderingServer.ViewportGetMeasuredRenderTimeGpu(GetViewport().GetViewportRid())); cpu.Add(RenderingServer.ViewportGetMeasuredRenderTimeCpu(GetViewport().GetViewportRid())); }
                        double Mid(List<double> l) { l.Sort(); return l[l.Count / 2]; } GD.Print($"{(GfxPreset)preset,-7}{who} {s.Name,-6}{v,-7}frame {Mid(all):0.00} ms, graphics chip {Mid(gpu):0.00} ms (quietest {gpu[gpu.Count / 20]:0.00}), drawing on the processor {Mid(cpu):0.00} ms, {Performance.GetMonitor(Performance.Monitor.RenderTotalPrimitivesInFrame) / 1e6:0.00}M triangles, {Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame):0} draws"); continue;
                    }
                    for (int i = 0; i < 40; i++) await Frame(); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); var img = GetViewport().GetTexture().GetImage(); if (!sheet) { img.SaveJpg(System.IO.Path.Combine(dir, $"{tag} {who} {s.Name} {v} {hour:0.#}h p{preset}.jpg"), 0.88f); continue; }
                    img.Resize(800, 450, Image.Interpolation.Lanczos); img.Convert(Image.Format.Rgb8); page ??= Image.CreateEmpty(1600, 900, false, Image.Format.Rgb8); page.BlitRect(img, new Rect2I(0, 0, 800, 450), new Vector2I(k % 2 * 800, k / 2 % 2 * 450)); k++; if (k % 4 == 0) { page.SaveJpg(System.IO.Path.Combine(dir, $"{tag} {who} {s.Name} {hour:0.#}h p{preset} {k / 4}.jpg"), 0.88f); page = null; }
                }
                if (page != null) page.SaveJpg(System.IO.Path.Combine(dir, $"{tag} {who} {s.Name} {hour:0.#}h p{preset} {k / 4 + 1}.jpg"), 0.88f);
            }
        }
    }
    /// <summary>--share 1: how wooded the city's land is and the country around it, in trees over 5 m for each 8 m spot of land.</summary>
    void Share()
    {
        int n = 0, land = 0; for (int c = 0; c < _c.Trees.Chunks.Length; c++) { int cx = c % TreeField.ChunkN, cz = c / TreeField.ChunkN; if (!W.OwnedAt(cx * 128 + 64, cz * 128 + 64)) continue; foreach (var t in _c.Trees.Chunks[c]) if (t.Height > 5) n++; for (int j = 0; j < 16; j++) for (int i = 0; i < 16; i++) if (_c.Hf.Sample(cx * 128 + i * 8 + 4, cz * 128 + j * 8 + 4) > 1.7f) land++; }
        var ap = EnvShared.Around; var box = ap.Box; using var im = ap.Land.Woods(ap, Array.Empty<List<TreeInst>>()); string s = $"trees on {100f * n / land:0.0}% of the spots inside"; foreach (var (a, b) in new[] { (500, 1500), (1500, 4000), (4000, 9000) }) { double sum = 0; int m = 0; for (int j = 0; j < 1024; j += 2) for (int i = 0; i < 1024; i += 2) { float x = box.X + (i + 0.5f) * box.Z / 1024, z = box.Y + (j + 0.5f) * box.Z / 1024, d = Math.Max(Math.Max(-x, x - W.Size), Math.Max(-z, z - W.Size)); if (d < a || d > b || ap.Far[j / 2 * 512 + i / 2] <= 1.7f) continue; sum += im.GetPixel(i, j).R; m++; } s += $", {100 * sum / m:0.0}% from {a} to {b} m outside"; } GD.Print(s);
    }
}
