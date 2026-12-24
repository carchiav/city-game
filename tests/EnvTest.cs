using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>
/// Generates a map and photographs it. Options: --out dir --preset Medium --kind RiverValley --seed 1 --shots a,b (default all)
/// --from Coast builds that map first and then switches, as loading another city does.
/// --notrees, --nowater, --noterrain, --noshadow to see what each part costs.
/// </summary>
public partial class EnvTest : Node3D
{
    HeightField _hf; TreeField _trees; SkyRig _sky; TerrainView _terrain; TreeView _treeView; WaterView _water; Camera3D _cam; ShotRig _rig;

    static bool Has(string name) => ShotRig.Arg(name) != "";

    public override async void _Ready()
    {
        // the project opens maximised; measure at the size the budget is written for
        DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed);
        var res = ShotRig.Arg("res", "1600x900").Split('x'); DisplayServer.WindowSetSize(new Vector2I(int.Parse(res[0]), int.Parse(res[1])));
        var preset = Enum.Parse<GfxPreset>(ShotRig.Arg("preset", "Medium"));
        var kind = Enum.Parse<MapKind>(ShotRig.Arg("kind", "RiverValley")); int seed = int.Parse(ShotRig.Arg("seed", "1"));
        _cam = new Camera3D { Near = 0.5f, Far = 26000 }; AddChild(_cam); _cam.MakeCurrent();
        _sky = new SkyRig(); AddChild(_sky);
        GraphicsSettings.Apply(preset, GetViewport(), _sky);
        if (Has("from"))
        {
            await Build(seed, Enum.Parse<MapKind>(ShotRig.Arg("from")));
            await Task.Delay(1500);
            _treeView.Free(); _water.Free(); _terrain.Free();   // at once: WaterView looks for a TerrainView in the tree
        }
        await Build(seed, kind);
        if (Has("tone")) _sky.Env.TonemapMode = Enum.Parse<Godot.Environment.ToneMapper>(ShotRig.Arg("tone"));
        if (Has("expo")) _sky.ExposureScale = float.Parse(ShotRig.Arg("expo"));
        if (Has("treedist") && _treeView != null) { _treeView.DetailDistance = float.Parse(ShotRig.Arg("treedist")); _treeView.Rebuild(); }
        if (Has("noglow")) _sky.Env.GlowEnabled = false;
        if (Has("noshadow")) _sky.Sun.ShadowEnabled = false;
        if (Has("nosky")) _sky.Env.BackgroundMode = Godot.Environment.BGMode.Color;
        await Task.Delay(200);

        if (Has("edit")) TimeEdits();
        var want = ShotRig.Arg("shots", ""); var all = Shots(); var list = new List<ShotRig.Shot>();
        foreach (var s in all) if (want == "" || Array.IndexOf(want.Split(','), s.Name) >= 0) list.Add(s with { Name = $"{ShotRig.Arg("tag", "env")}_{s.Name}" });
        _rig = new ShotRig(_cam, list, ShotRig.Arg("out", ".")) { SettleFrames = int.Parse(ShotRig.Arg("settle", "40")) };
        AddChild(_rig);
    }

    async Task Build(int seed, MapKind kind)
    {
        var sw = Stopwatch.StartNew();
        _hf = new HeightField(); _trees = new TreeField();
        await Task.Run(() => MapGenerator.Generate(seed, kind, _hf, _trees));
        GD.Print($"map {kind} {sw.ElapsedMilliseconds} ms, {_trees.Total} trees");
        if (!Has("noterrain")) { _terrain = new TerrainView(); AddChild(_terrain); Time("terrain", () => _terrain.Init(_hf)); }
        if (!Has("nowater") && _terrain != null) { _water = new WaterView(); AddChild(_water); Time("water", () => _water.Init(_hf)); }
        if (!Has("notrees")) { _treeView = new TreeView(); AddChild(_treeView); Time("trees", () => _treeView.Init(_hf, _trees)); }
    }

    static void Time(string what, Action a) { var sw = Stopwatch.StartNew(); a(); GD.Print($"{what} init {sw.Elapsed.TotalMilliseconds:0} ms"); }

    /// <summary>Cost of a 200 x 200 m height edit on the main thread.</summary>
    void TimeEdits()
    {
        for (int k = 0; k < 6; k++)
        {
            var r = new Rect2I(900 + k * 25, 1000, 50, 50);
            for (int z = r.Position.Y; z < r.End.Y; z++) for (int x = r.Position.X; x < r.End.X; x++) _hf.H[z * W.HN + x] += 0.01f;
            var sw = Stopwatch.StartNew();
            _hf.NotifyChanged(r); double a = sw.Elapsed.TotalMilliseconds;
            _terrain?._Process(0); double b = sw.Elapsed.TotalMilliseconds;
            _treeView?._Process(0); double c = sw.Elapsed.TotalMilliseconds;
            GD.Print($"edit {k}: notify {a:0.00} ms, terrain upload {b - a:0.00} ms, trees {c - b:0.00} ms");
        }
    }

    void Sheet(Vector2 at)
    {
        const int n = 96; var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles);
        Vector3 P(int i, int j) { float x = MathF.Floor(at.X / 4) * 4 - 32 + i, z = MathF.Floor(at.Y / 4) * 4 - 32 + j; return new Vector3(x, _hf.Sample(x, z) + 0.04f, z); }
        for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
                foreach (var p in new[] { P(i, j), P(i + 1, j), P(i, j + 1), P(i + 1, j), P(i + 1, j + 1), P(i, j + 1) }) st.AddVertex(p);
        AddChild(new MeshInstance3D { Mesh = st.Commit(), MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.8f, 0.1f, 0.6f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded } });
    }

    // ---------------------------------------------------------------- finding good places

    Vector3 G(float x, float z, float up) => new(x, Math.Max(_hf.Sample(x, z), 0) + up, z);

    int TreesNear(float x, float z, float r)
    {
        int n = 0; int c0x = (int)((x - r) / 128), c1x = (int)((x + r) / 128), c0z = (int)((z - r) / 128), c1z = (int)((z + r) / 128);
        for (int j = Math.Max(c0z, 0); j <= Math.Min(c1z, 63); j++)
            for (int i = Math.Max(c0x, 0); i <= Math.Min(c1x, 63); i++)
                foreach (var t in _trees.Chunks[j * 64 + i]) if (t.Kind != 4 && (t.X - x) * (t.X - x) + (t.Z - z) * (t.Z - z) < r * r) n++;
        return n;
    }

    Vector2 Find(Func<float, float, float> score)
    {
        var best = new Vector2(4096, 4096); float bs = float.MinValue;
        for (float z = 1000; z < 7200; z += 60) for (float x = 1000; x < 7200; x += 60) { float s = score(x, z); if (s > bs) { bs = s; best = new Vector2(x, z); } }
        return best;
    }

    /// <summary>Views that suit the San Diego maps: canyons, mesa tops, bluffs, beach, bay and wash.</summary>
    void DryShots(Action<string, Vector3, Vector3, float, float, float, Action> add)
    {
        float H(float x, float z) => _hf.Sample(x, z);
        float Walls(float x, float z, float r) { float lo = 999; for (int k = 0; k < 4; k++) { float a = k * MathF.PI / 4; lo = MathF.Min(lo, MathF.Max(H(x + r * MathF.Cos(a), z + r * MathF.Sin(a)), H(x - r * MathF.Cos(a), z - r * MathF.Sin(a)))); } return lo - H(x, z); }
        Vector2 Open(Vector2 p, float r) { var best = Vector2.Right; float bs = 1e9f; for (int k = 0; k < 24; k++) { var d = Vector2.Right.Rotated(k * MathF.Tau / 24); float s = 0; for (float t = 0.2f; t <= 1; t += 0.2f) s += H(p.X + d.X * r * t, p.Y + d.Y * r * t); if (s < bs) { bs = s; best = d; } } return best; }
        var can = Find((x, z) => H(x, z) < 3 || _hf.Slope(x, z) > 0.07f ? -999 : MathF.Min(Walls(x, z, 190), 75) + 0.1f * Math.Min(TreesNear(x, z, 80), 60) - 0.003f * (MathF.Abs(x - Mid) + MathF.Abs(z - Mid)));
        var dir = Open(can, 420); var across = new Vector2(-dir.Y, dir.X);
        void Add(string name, Vector3 from, Vector3 to, float fov, float hour, float dist) => add(name, from, to, fov, hour, dist, null);
        Vector3 P(Vector2 p, float up) => G(p.X, p.Y, up);
        Add("canyon", P(can - dir * 420 + across * 60, 150), P(can + dir * 260, 0), 52, 10, 420);
        Add("floor", P(can, 1.8f), P(can + dir * 120, 6), 62, 15, 40);
        Add("rim", P(can + across * 330 - dir * 90, 3), P(can + dir * 330, 25), 60, 16.5f, 200);
        Add("high", new Vector3(can.X - dir.X * 1900, 1250, can.Y - dir.Y * 1900), P(can + dir * 500, 0), 50, 10.5f, 2100);
        Add("golden", new Vector3(can.X - dir.X * 700, 330, can.Y - dir.Y * 700), P(can + dir * 700, 0), 55, 18.6f, 800);
        var top = Find((x, z) => _hf.Slope(x, z) > 0.03f || H(x, z) < 20 ? -999 : H(x + 70, z) > 20 && _hf.Slope(x + 70, z) > 0.3f ? 60 - TreesNear(x, z, 25) * 9 : 0);
        Add("mesa", P(top, 1.8f), P(top + new Vector2(60, 14), 2), 62, 9.5f, 40);
        var scrub = Find((x, z) => { int n = 0; foreach (var t in _trees.Chunks[TreeField.ChunkIndex(x, z)]) if (t.Kind == 8) n++; return n - 80 * MathF.Abs(_hf.Slope(x, z) - 0.35f); });
        var g = _hf.Normal(scrub.X, scrub.Y); var down = new Vector2(g.X, g.Z).Normalized();
        Add("scrub", P(scrub + down * 22, 4), P(scrub, 1), 55, 11, 40);
        Add("slope", P(scrub + down * 170, 45), P(scrub, 0), 50, 14, 200);
        // the shore side: where the ground behind the beach is highest, and where it is lowest
        Vector2 Shore(float z) { float x = 200; while (x < 6000 && H(x, z) < 0.6f) x += 6; return new Vector2(x, z); }
        var bluff = Shore(4096); var flat = bluff; float hi = -9, lo = 999;
        for (float z = 900; z < 7300; z += 50) { var s = Shore(z); float h = H(s.X + 190, z); if (h > hi) { hi = h; bluff = s; } if (h < lo) { lo = h; flat = s; } }
        Add("bluff", P(bluff + new Vector2(-190, -260), 34), P(bluff + new Vector2(110, 60), 30), 55, 15.5f, 300);
        Add("beach", P(bluff + new Vector2(22, -60), 1.8f), P(bluff + new Vector2(38, 90), 9), 65, 16.5f, 60);
        Add("coast", new Vector3(bluff.X - 900, 520, bluff.Y - 1100), P(bluff + new Vector2(350, 500), 0), 52, 15, 1300);
        Add("bay", new Vector3(flat.X - 1100, 620, flat.Y + 900), P(flat + new Vector2(1100, -100), 0), 55, 11, 1500);
        TreeInst palm = default; foreach (var c in _trees.Chunks) foreach (var t in c) if (t.Kind == 5) palm = t;
        if (palm.Height > 0) Add("palms", G(palm.X - 48, palm.Z - 30, 3), G(palm.X, palm.Z, 7), 55, 17, 60);
        // the wash in the valley map, or the river on the others
        var wash = Find((x, z) => { float h = H(x, z); return h > 0.2f && h < 1.3f && H(x + 300, z) < 60 && x > 2500 ? 10 - 0.002f * (MathF.Abs(x - Mid) + MathF.Abs(z - Mid)) + 0.05f * Math.Min(TreesNear(x, z, 90), 40) : -999; });
        var wd = Open(wash, 260);
        Add("wash", P(wash - wd * 170, 46), P(wash + wd * 130, 0), 52, 9.5f, 200);
        Add("bed", P(wash, 1.8f), P(wash + wd * 60, 1.5f), 65, 9.5f, 40);
    }

    const float Mid = W.Size / 2;

    List<ShotRig.Shot> Shots()
    {
        // a meadow at the edge of a wood: open here, trees 40 to 90 m ahead
        var mead = Find((x, z) =>
        {
            if (_hf.Sample(x, z) < 2 || _hf.Slope(x, z) > 0.06f) return -999;
            int close = TreesNear(x, z, 16), mid = TreesNear(x + 45, z + 30, 45); return -close * 20 + Math.Min(mid, 40) - Math.Max(0, mid - 60);
        });
        var river = Find((x, z) => _hf.Sample(x, z) > -3 ? -999 : Math.Min(TreesNear(x + 180, z, 170), 160) - Math.Abs(x - 4096) * 0.004f - Math.Abs(z - 4096) * 0.004f);
        var wood = Find((x, z) => TreesNear(x, z, 90) - 500 * _hf.Slope(x, z));
        void Look(float hour, float dist) { _sky.TimeOfDay = hour; _sky.SetFocus(Vector3.Zero, dist); _terrain?.SetGrid(0, default, 1); _terrain?.SetOverlay(null, 0); }
        var list = new List<ShotRig.Shot>();
        void Add(string name, Vector3 from, Vector3 to, float fov, float hour, float dist, Action more = null) => list.Add(new(name, from, to, fov, () => { Look(hour, dist); more?.Invoke(); }));

        Add("street", G(mead.X, mead.Y, 1.8f), G(mead.X + 45, mead.Y + 30, 5), 60, 15.5f, 40);
        Add("tree", G(mead.X + 20, mead.Y + 12, 4), G(mead.X + 45, mead.Y + 30, 6), 45, 15.5f, 40);
        Add("river150", G(river.X - 210, river.Y - 110, 150), G(river.X + 120, river.Y + 40, 0), 50, 10.5f, 280);
        Add("shore", G(river.X - 40, river.Y - 20, 14), G(river.X + 120, river.Y + 60, 0), 55, 16.5f, 90);
        Add("wood", G(wood.X - 160, wood.Y - 120, 110), G(wood.X, wood.Y, 8), 50, 14, 220);
        Add("oblique800", G(river.X - 900, river.Y - 500, 800), G(river.X + 150, river.Y + 60, 0), 50, 11, 1400);
        Add("over2500", new Vector3(4096, 2500, 6900), new Vector3(4096, 0, 3700), 50, 14, 3400);
        Add("sunset", G(river.X + 330, river.Y + 60, 70), G(river.X - 400, river.Y + 20, 18), 55, 19.6f, 300);
        Add("night", G(river.X - 210, river.Y - 110, 150), G(river.X + 120, river.Y + 40, 0), 50, 0.5f, 280);
        var c = new Vector2(river.X - 300, river.Y - 150);
        Add("grid", G(c.X - 150, c.Y - 110, 130), G(c.X, c.Y, 0), 50, 13, 220, () =>
        {
            _terrain?.SetGrid(1, c, 170);
            var img = Image.CreateEmpty(512, 512, false, Image.Format.Rgba8);
            for (int y = 0; y < 512; y++) for (int x = 0; x < 512; x++) { float v = 0.5f + 0.5f * EnvNoise.Fbm(x / 12f, y / 12f, 4, 3); img.SetPixel(x, y, new Color(v, 1 - v, 0.1f, x * 16 > c.X ? 0.75f : 0)); }
            _terrain?.SetOverlay(ImageTexture.CreateFromImage(img), 1);
        });
        // a wall of the wood from 120 m, and birches or firs close by
        Add("treeline", G(mead.X - 70, mead.Y - 45, 6), G(mead.X + 45, mead.Y + 30, 6), 35, 11, 120);
        var fir = Find((x, z) => { int n = 0; foreach (var t in _trees.Chunks[TreeField.ChunkIndex(x, z)]) if (t.Kind == 3) n++; return n - 300 * _hf.Slope(x, z); });
        Add("firs", G(fir.X - 60, fir.Y - 60, 16), G(fir.X + 60, fir.Y + 60, 8), 50, 11, 120);
        Add("mount", G(fir.X - 700, fir.Y - 700, 260), G(fir.X + 300, fir.Y + 300, 40), 50, 16, 900);
        Add("dusk", G(river.X - 210, river.Y - 110, 150), G(river.X + 120, river.Y + 40, 0), 50, 20.9f, 280);
        Add("dawn", G(river.X - 300, river.Y - 60, 60), G(river.X + 300, river.Y + 40, 20), 55, 6.4f, 280);
        Add("data", G(river.X - 210, river.Y - 110, 150), G(river.X + 120, river.Y + 40, 0), 50, 11, 280, () => _sky.DataView = 1);
        Add("sea", new Vector3(4096, 420, 4096), new Vector3(4096 + 3000, 0, 4096 + 600), 55, 11, 900, () => _sky.DataView = 0);
        // a sheet laid 4 cm above HeightField.Sample on rough ground: any ground showing through it is a mismatch
        var steep = Find((x, z) => -MathF.Abs(_hf.Slope(x, z) - 0.55f) + (_hf.Sample(x, z) > 20 ? 0.2f : 0));
        Add("match", G(steep.X - 45, steep.Y - 40, 38), G(steep.X + 8, steep.Y + 8, 0), 50, 11, 60, () => Sheet(steep));
        // the map edge from inside and the horizon
        Add("edge", G(4096, 700, 220), G(4096, -1500, 0), 55, 12, 600);
        Add("edge2", new Vector3(900, 520, 2200), new Vector3(-400, 100, 1500), 55, 12, 900);
        if (EnvShared.Climate == 1) DryShots(Add);
        return list;
    }
}