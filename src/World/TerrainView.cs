using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>
/// Draws the ground. A quadtree of patches shares one 32 x 32 grid mesh; the vertex shader reads heights from a tiled
/// texture array, so an edit uploads only the 512 m tiles it touches. Patches near the camera use the 4 m samples and the
/// same triangle split as HeightField.Sample.
/// </summary>
public partial class TerrainView : Node3D
{
    /// <summary>A texture array holds 2048 layers at most, so bigger maps use bigger layers. One texel of border on each side.</summary>
    const int Most = 2048; readonly int Tiles, TileQuads, TileTex, Leaves; const int Levels = 6, Grid = 32;   // leaf patch = 128 m, the largest patch one tile of land
    public TerrainView() { TileQuads = 128; while ((W.Tiles * W.TileN / TileQuads + 2) * (W.Tiles * W.TileN / TileQuads + 2) > Most) TileQuads *= 2; Tiles = W.Tiles * W.TileN / TileQuads; TileTex = TileQuads + 3; Leaves = W.Tiles * 32; _dirty = new byte[(Tiles + 2) * (Tiles + 2)]; _bufH = new byte[TileTex * TileTex * 4]; _bufS = new byte[TileTex * TileTex * 4]; }

    // The strip of land around the square (Apron) is drawn by the same patches, out of a ring of tiles that comes after the others in the textures. Per level: how many patches of it there are on each side.
    Apron _ap; static readonly int[] Rim = { 4, 2, 1, 0, 0, 0 }; int Ix(int level, int x, int z) => (z + Rim[level]) * ((Leaves >> level) + 2 * Rim[level]) + x + Rim[level];
    int Layer(int x, int z) => x >= 0 && z >= 0 && x < Tiles && z < Tiles ? z * Tiles + x : Tiles * Tiles + (z < 0 ? x + 1 : z >= Tiles ? Tiles + 3 + x : 2 * Tiles + 4 + (x < 0 ? z : Tiles + z));
    (int x, int z) Where(int layer) { int n = Tiles, r = layer - n * n; return r < 0 ? (layer % n, layer / n) : r < n + 2 ? (r - 1, -1) : r < 2 * n + 4 ? (r - n - 3, n) : r < 3 * n + 4 ? (-1, r - 2 * n - 4) : (n, r - 3 * n - 4); }

    HeightField _hf;
    ShaderMaterial _mat;
    Rid _mesh, _scenario;
    ArrayMesh _meshRes;
    Texture2DArray _heightTex, _shapeTex;
    byte[] _cavity;
    readonly float[][] _min = new float[Levels][], _max = new float[Levels][];
    readonly float[] _range = new float[Levels];
    readonly byte[] _dirty;                  // 1 = shape texture only, 2 = heights too
    bool _anyDirty, _reselect;
    Vector3 _lastCam = new(1e9f, 0, 0);

    sealed class Patch { public Rid Inst; public bool Used; /* as the renderer knows it */ public float Lo = float.NaN, Hi, Size; }
    readonly Dictionary<int, Patch> _active = new();
    readonly Stack<Patch> _pool = new();
    readonly List<int> _drop = new();
    ShaderMaterial _backMat;

    /// <summary>The bed of the water beyond the map, and the corner and size of that picture in metres.</summary>
    public ImageTexture FarBed { get; private set; } public Vector4 FarBox { get; private set; }
    /// <summary>The height texture array, shared with the water shader.</summary>
    public Texture2DArray HeightTexture => _heightTex;

    FarLand _far;
    public void Init(HeightField hf, FarLand far = null)
    {
        _hf = hf; _far = far ?? new FarLand(1, MapKind.Plains, FarLand.Edge(hf)); EnvShared.Around = _ap = new Apron(hf, _far); RenderingServer.GlobalShaderParameterSet("map_dims", new Vector4(W.Size, TileQuads, Tiles, Apron.Deep));
        ProcessPriority = 1000; // after the camera has moved
        _mat = EnvShared.Material("env_terrain");
        _backMat = EnvShared.Material("env_backdrop");
        foreach (var m in new[] { _mat, _backMat })
        {
            m.SetShaderParameter("ground_albedo", GD.Load<Texture2DArray>("res://assets/env/ground_albedo.res"));
            m.SetShaderParameter("meadow_tex", GD.Load<Texture2D>("res://assets/env/meadow.res"));
            m.SetShaderParameter("ground_normal", GD.Load<Texture2DArray>("res://assets/env/ground_normal.res"));
        }
        RealGround.Hand(_far.Kind, _mat, _backMat);
        BuildGrid();
        _scenario = GetWorld3D().Scenario;
        for (int l = 0; l < Levels; l++) { int n = (Leaves >> l) + 2 * Rim[l]; _min[l] = new float[n * n]; _max[l] = new float[n * n]; }
        _cavity = new byte[W.HN * W.HN];
        Cavity(All.Grow(1));
        Bounds(All);
        CreateTextures();
        BuildBackdrop();
        ApplyPreset();
        hf.Changed += OnHeights;
        EnvShared.CoverChanged += OnCover;
        Gfx.Changed += ApplyPreset;
        VisibilityChanged += OnVisibility;
    }

    public override void _ExitTree()
    {
        if (_hf == null) return;
        _hf.Changed -= OnHeights; EnvShared.CoverChanged -= OnCover; Gfx.Changed -= ApplyPreset;
        foreach (var p in _active.Values) RenderingServer.FreeRid(p.Inst);
        foreach (var p in _pool) RenderingServer.FreeRid(p.Inst); _ap.Paint = null; if (EnvShared.Around == _ap) EnvShared.Around = null;
        _active.Clear(); _pool.Clear(); _hf = null;
        // give the textures back now, not at the next garbage collection: another city may load right away
        foreach (var r in new Resource[] { _mat, _backMat, _meshRes, _heightTex, _shapeTex }) r.Dispose();
    }

    // ---------------------------------------------------------------- public look controls

    /// <summary>Drapes a data map over the whole map. The alpha of the texture sets how much it covers. Null or 0 turns it off.</summary>
    Texture2D _shared;
    public void SetOverlay(Texture2D tex, float strength)
    {
        _mat.SetShaderParameter("overlay_strength", tex == null ? 0f : strength);
        if (tex != null) _mat.SetShaderParameter("overlay_tex", tex); if (tex != null && tex != _shared) { _shared = tex; RenderingServer.GlobalShaderParameterSet("data_map", tex); } RenderingServer.GlobalShaderParameterSet("data_tint", tex == null ? 0f : 1f);
    }

    /// <summary>Swaps the living ground for the flat colours of the web map, or back. Heights, grid and data maps carry on.</summary>
    bool _mapped; public void SetMap(bool on, Texture2D land = null)
    {
        _mat.Shader = GD.Load<Shader>(on ? "res://shaders/map_land.gdshader" : "res://shaders/env_terrain.gdshader"); _backMat.Shader = GD.Load<Shader>(on ? "res://shaders/map_back.gdshader" : "res://shaders/env_backdrop.gdshader");
        if (land != null) _mat.SetShaderParameter("map_land_tex", land); if (_mapped != on) { _mapped = on; _near.Visible = on; ApplyPreset(); }
    }

    /// <summary>Soft 8 m grid around a point, for road and zone tools.</summary>
    public void SetGrid(float strength, Vector2 center, float radius)
    {
        _mat.SetShaderParameter("grid_strength", strength);
        _mat.SetShaderParameter("grid_center", center);
        _mat.SetShaderParameter("grid_radius", MathF.Max(radius, 1));
    }

    /// <summary>For something that lies flat on the ground: from now on it knows how the ground is drawn (shaders/env_heights).</summary>
    public void Carry(ShaderMaterial m) { _lies.Add(m); m.SetShaderParameter("height_tex", _heightTex); m.SetShaderParameter("lod_range", _range); m.SetShaderParameter("shape_tex", _shapeTex); foreach (string of in new[] { "ground_albedo", "meadow_tex", "ground_normal" }) m.SetShaderParameter(of, _mat.GetShaderParameter(of)); /* and what it is made of */ }
    readonly List<ShaderMaterial> _lies = new();

    void ApplyPreset()
    {
        float r0 = Gfx.Preset switch { GfxPreset.Low => 420, GfxPreset.Medium => 560, GfxPreset.High => 900, _ => 2000 }; if (_mapped) r0 = MathF.Min(r0, 900) * 0.75f; // the map has its light painted on, so the shape may be coarser
        for (int i = 0; i < Levels; i++) _range[i] = i == Levels - 1 ? 1e6f : r0 * (1 << i);
        _mat.SetShaderParameter("lod_range", _range); foreach (var m in _lies) m.SetShaderParameter("lod_range", _range);
        _reselect = true;
    }

    // ---------------------------------------------------------------- updates

    /* houses level their lots all day long: their ground goes to the graphics card a few times a second, that of a player at once */ float _calm; readonly HashSet<int> _now = new();
    void OnHeights(Rect2I r)
    {
        if (_ap.Follow(r)) r = r.Grow(16); r = Clip(r.Grow(1));
        Cavity(Clip(r.Grow(6)));
        Bounds(r);
        MarkTiles(r.Grow(7), 2);
        _reselect = true;
    }

    void OnCover(Rect2I r) => MarkTiles(r.Grow(1), 1);

    /// <summary>Every sample that is drawn, with the strip around the square.</summary>
    static Rect2I All => new Rect2I(0, 0, W.HN, W.HN).Grow(Apron.Quads); static Rect2I Clip(Rect2I r) => r.Intersection(All); static int Floor(int a, int b) => a >= 0 ? a / b : -((b - 1 - a) / b);

    void MarkTiles(Rect2I r, byte what)
    {
        r = Clip(r); if (r.Size.X <= 0 || r.Size.Y <= 0) return; bool calm = Game.I?.City is { Growing: true };
        int x0 = Math.Max(Floor(r.Position.X - 1, TileQuads), -1), x1 = Math.Min(Floor(r.End.X, TileQuads), Tiles);
        int z0 = Math.Max(Floor(r.Position.Y - 1, TileQuads), -1), z1 = Math.Min(Floor(r.End.Y, TileQuads), Tiles);
        for (int z = z0; z <= z1; z++) for (int x = x0; x <= x1; x++) { int t = Layer(x, z); _dirty[t] = Math.Max(_dirty[t], what); if (!calm) _now.Add(t); }
        _anyDirty = true;
    }

    /// <summary>Hollows (over 128) and crests (under 128): height against a 24 m ring and, for whole valleys, a 130 m ring.</summary>
    void Cavity(Rect2I r)
    {
        var h = _hf.H; int n = W.HN; var ap = _ap;
        // close to the edge and outside of it, where the ring reaches over it
        void Edge(int x, int z)
        {
            float at = ap[x, z], avg = 0.125f * (ap[x - 6, z] + ap[x + 6, z] + ap[x, z - 6] + ap[x, z + 6] + ap[x - 4, z - 4] + ap[x + 4, z - 4] + ap[x - 4, z + 4] + ap[x + 4, z + 4]);
            float wide = 0.125f * (ap[x - 32, z] + ap[x + 32, z] + ap[x, z - 32] + ap[x, z + 32] + ap[x - 32, z - 32] + ap[x + 32, z - 32] + ap[x - 32, z + 32] + ap[x + 32, z + 32]), d = (avg - at) * 0.24f + (wide - at) * 0.10f;
            byte v = (byte)Math.Clamp(127.5f + 127.5f * d / (1 + MathF.Abs(d)), 0, 255); if (ap.Out(x, z)) ap.Hollow[ap.Index(x, z)] = v; else _cavity[z * n + x] = v;
        }
        void Row(int z)
        {
            if (z < 32 || z >= n - 32) { for (int x = r.Position.X; x < r.End.X; x++) Edge(x, z); return; }
            for (int x = r.Position.X; x < Math.Min(32, r.End.X); x++) Edge(x, z); for (int x = Math.Max(n - 32, r.Position.X); x < r.End.X; x++) Edge(x, z);
            int zu = Math.Max(z - 6, 0) * n, zd = Math.Min(z + 6, n - 1) * n, zu2 = Math.Max(z - 4, 0) * n, zd2 = Math.Min(z + 4, n - 1) * n;
            for (int x = Math.Max(32, r.Position.X); x < Math.Min(n - 32, r.End.X); x++)
            {
                int xl = Math.Max(x - 6, 0), xr = Math.Min(x + 6, n - 1), xl2 = Math.Max(x - 4, 0), xr2 = Math.Min(x + 4, n - 1), i = z * n + x;
                float avg = 0.125f * (h[z * n + xl] + h[z * n + xr] + h[zu + x] + h[zd + x] + h[zu2 + xl2] + h[zu2 + xr2] + h[zd2 + xl2] + h[zd2 + xr2]);
                int fl = Math.Max(x - 32, 0), fr = Math.Min(x + 32, n - 1), f0 = Math.Max(z - 32, 0) * n, f1 = Math.Min(z + 32, n - 1) * n;
                float wide = 0.125f * (h[z * n + fl] + h[z * n + fr] + h[f0 + x] + h[f1 + x]) + 0.125f * (h[f0 + fl] + h[f0 + fr] + h[f1 + fl] + h[f1 + fr]);
                float d = (avg - h[i]) * 0.24f + (wide - h[i]) * 0.10f;
                _cavity[i] = (byte)Math.Clamp(127.5f + 127.5f * d / (1 + MathF.Abs(d)), 0, 255);
            }
        }
        if (r.Size.Y > 200) Parallel.For(r.Position.Y, r.End.Y, Row); else for (int z = r.Position.Y; z < r.End.Y; z++) Row(z);
    }

    /// <summary>Lowest and highest point per patch, all levels.</summary>
    void Bounds(Rect2I r)
    {
        const int q = Grid;
        int x0 = Math.Max(Floor(r.Position.X - 1, q), -Rim[0]), x1 = Math.Min(Floor(r.End.X, q), Leaves - 1 + Rim[0]), z0 = Math.Max(Floor(r.Position.Y - 1, q), -Rim[0]), z1 = Math.Min(Floor(r.End.Y, q), Leaves - 1 + Rim[0]);
        for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
            {
                float lo = 1e9f, hi = -1e9f; if (x < 0 || z < 0 || x >= Leaves || z >= Leaves) for (int j = 0; j <= q; j++) for (int i = 0; i <= q; i++) { float v = _ap[x * q + i, z * q + j]; if (v < lo) lo = v; if (v > hi) hi = v; }
                else for (int j = 0; j <= q; j++)
                {
                    var row = _hf.H.AsSpan((z * q + j) * W.HN + x * q, q + 1);
                    foreach (float v in row) { if (v < lo) lo = v; if (v > hi) hi = v; }
                }
                _min[0][Ix(0, x, z)] = lo; _max[0][Ix(0, x, z)] = hi;
            }
        for (int l = 1; l < Levels; l++)
        {
            int n = Leaves >> l; x0 = Math.Max(x0 >> 1, -Rim[l]); x1 = Math.Min(x1 >> 1, n - 1 + Rim[l]); z0 = Math.Max(z0 >> 1, -Rim[l]); z1 = Math.Min(z1 >> 1, n - 1 + Rim[l]);
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    int a = Ix(l - 1, x * 2, z * 2), b = Ix(l - 1, x * 2, z * 2 + 1); var mn = _min[l - 1]; var mx = _max[l - 1];
                    _min[l][Ix(l, x, z)] = MathF.Min(MathF.Min(mn[a], mn[a + 1]), MathF.Min(mn[b], mn[b + 1]));
                    _max[l][Ix(l, x, z)] = MathF.Max(MathF.Max(mx[a], mx[a + 1]), MathF.Max(mx[b], mx[b + 1]));
                }
        }
    }

    void FillTile(int tile, byte[] height, byte[] shape, int from = 0, int to = int.MaxValue)
    {
        var (px, pz) = Where(tile); int tx = px * TileQuads - 1, tz = pz * TileQuads - 1, n = W.HN; var ap = _ap;
        var h = _hf.H; var hs = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, float>(height.AsSpan()); var cover = EnvShared.Cover; if (cover != null && cover.Length != h.Length) cover = null; // left by a map of another size
        for (int j = from; j < Math.Min(to, TileTex); j++)
        {
            int fz = tz + j; bool whole = fz > 0 && fz < n - 1; int z = Math.Clamp(fz, 0, n - 1), zu = Math.Max(z - 1, 0) * n, zd = Math.Min(z + 1, n - 1) * n, zc = z * n;
            for (int i = 0; i < TileTex; i++)
            {
                int fx = tx + i, x = Math.Clamp(fx, 0, n - 1), xl = Math.Max(x - 1, 0), xr = Math.Min(x + 1, n - 1), k = j * TileTex + i; bool deep = whole && fx > 0 && fx < n - 1, off = ap.Out(fx, fz); int o = off ? ap.Index(Math.Clamp(fx, -Apron.R, n - 1 + Apron.R), Math.Clamp(fz, -Apron.R, n - 1 + Apron.R)) : 0;
                hs[k] = off ? ap[fx, fz] : h[zc + x];
                float nx = deep ? h[zc + xl] - h[zc + xr] : ap[fx - 1, fz] - ap[fx + 1, fz], nz = deep ? h[zu + x] - h[zd + x] : ap[fx, fz - 1] - ap[fx, fz + 1], inv = 1 / MathF.Sqrt(nx * nx + 64 + nz * nz);
                nx *= inv; nz *= inv;
                // square-root coding keeps gentle slopes smooth in 8 bits
                shape[k * 4] = (byte)(127.5f + 127.4f * MathF.CopySign(MathF.Sqrt(MathF.Abs(nx)), nx) + 0.5f);
                shape[k * 4 + 1] = (byte)(127.5f + 127.4f * MathF.CopySign(MathF.Sqrt(MathF.Abs(nz)), nz) + 0.5f);
                shape[k * 4 + 2] = off ? ap.Hollow[o] : _cavity[zc + x];
                shape[k * 4 + 3] = off ? ap.Cover[o] : cover == null ? (byte)0 : cover[zc + x];
            }
        }
    }

    void CreateTextures()
    {
        int all = Tiles * Tiles + 4 * Tiles + 4; if (all > AtOnce) { InBatches(all); return; } var hi = new Image[all]; var si = new Image[all];
        Parallel.For(0, all, t =>
        {
            var a = new byte[TileTex * TileTex * 4]; var b = new byte[TileTex * TileTex * 4];
            FillTile(t, a, b);
            hi[t] = Image.CreateFromData(TileTex, TileTex, false, Image.Format.Rf, a);
            si[t] = Image.CreateFromData(TileTex, TileTex, false, Image.Format.Rgba8, b);
        });
        _heightTex = new Texture2DArray(); _heightTex.CreateFromImages(new Godot.Collections.Array<Image>(hi));
        _shapeTex = new Texture2DArray(); _shapeTex.CreateFromImages(new Godot.Collections.Array<Image>(si));
        foreach (var i in hi) i.Dispose(); foreach (var i in si) i.Dispose();
        _mat.SetShaderParameter("height_tex", _heightTex); _mat.SetShaderParameter("shape_tex", _shapeTex);
    }

    /// <summary>From how many tiles of land on they are sent to the graphics card a batch after another, from paper that is used again: all of a county at once took about 6 GB of memory for a moment. Tests change it.</summary>
    public static int AtOnce = 400;
    void InBatches(int all)
    {
        const int Batch = 32; var a = new byte[Batch][]; var b = new byte[Batch][]; for (int i = 0; i < Batch; i++) { a[i] = new byte[TileTex * TileTex * 4]; b[i] = new byte[TileTex * TileTex * 4]; }
        Texture2DArray Blank(Image.Format f) { using var one = Image.CreateEmpty(TileTex, TileTex, false, f); var l = new Godot.Collections.Array<Image>(); for (int t = 0; t < all; t++) l.Add(one); var x = new Texture2DArray(); x.CreateFromImages(l); return x; }
        _heightTex = Blank(Image.Format.Rf); _shapeTex = Blank(Image.Format.Rgba8); for (int first = 0; first < all; first += Batch)
        {
            int n = Math.Min(Batch, all - first), at = first; Parallel.For(0, n, i => FillTile(at + i, a[i], b[i]));
            for (int i = 0; i < n; i++) { using var h = Image.CreateFromData(TileTex, TileTex, false, Image.Format.Rf, a[i]); _heightTex.UpdateLayer(h, at + i); using var s = Image.CreateFromData(TileTex, TileTex, false, Image.Format.Rgba8, b[i]); _shapeTex.UpdateLayer(s, at + i); }
        }
        _mat.SetShaderParameter("height_tex", _heightTex); _mat.SetShaderParameter("shape_tex", _shapeTex);
    }

    readonly byte[] _bufH, _bufS;

    bool _allAtOnce = true; float _farWait; const float FarTiles = 1300; readonly List<(float d, int t)> _next = new();
    /// <summary>Hands changed ground to the graphics card: the two nearest tiles at once, those far away one every half second. In a big city houses level their lots all over it, and each of them would send a whole tile. After opening a city all of them.</summary>
    void UploadDirty(float dt)
    {
        _next.Clear(); var p = GetViewport().GetCamera3D()?.GlobalPosition ?? Vector3.Zero; float size = W.Size / Tiles; for (int t = 0; t < _dirty.Length; t++) if (_dirty[t] != 0 && (_allAtOnce || _now.Count == 0 || _now.Contains(t))) { var (x, z) = Where(t); float dx = MathF.Max(MathF.Max(x * size - p.X, p.X - (x + 1) * size), 0), dz = MathF.Max(MathF.Max(z * size - p.Z, p.Z - (z + 1) * size), 0); _next.Add((dx * dx + dz * dz, t)); }
        _farWait -= dt; int most = _allAtOnce ? int.MaxValue : 2; _allAtOnce = false; _next.Sort((a, b) => a.d.CompareTo(b.d)); int sent = 0;
        foreach (var (d, t) in _next)
        {
            if (sent >= most) return; if (most < 100 && d > FarTiles * FarTiles) { if (_farWait > 0 || sent > 0) return; _farWait = 0.5f; most = 1; } sent++;
            byte what = _dirty[t];
            _dirty[t] = 0; _now.Remove(t);
            int one = t, rows = TileTex / 8 + 1; if (TileTex < 200) FillTile(t, _bufH, _bufS); else Parallel.For(0, 8, k => FillTile(one, _bufH, _bufS, k * rows, (k + 1) * rows));
            using var b = Image.CreateFromData(TileTex, TileTex, false, Image.Format.Rgba8, _bufS);
            _shapeTex.UpdateLayer(b, t);
            if (what < 2) continue;
            using var a = Image.CreateFromData(TileTex, TileTex, false, Image.Format.Rf, _bufH);
            _heightTex.UpdateLayer(a, t);
        }
        _anyDirty = Array.Exists(_dirty, d => d != 0);
    }

    public override void _Process(double delta)
    { using var _lapse = City.Lapse("frame TerrainView");
        if (_hf == null) return;
        EnvShared.Tick(this, delta);
        if (Opening.On) _allAtOnce = true; else if (_anyDirty && (_allAtOnce || _now.Count > 0)) UploadDirty((float)delta); else if (_anyDirty && (_calm += (float)delta) > 0.25f) { UploadDirty(_calm); _calm = 0; }
        var cam = GetViewport().GetCamera3D(); if (cam == null) return;
        var p = cam.GlobalPosition;
        if (!_reselect && p.DistanceSquaredTo(_lastCam) < 1) return;
        _lastCam = p; _reselect = false;
        foreach (var a in _active.Values) a.Used = false;
        int top = Levels - 1, n = Leaves >> top;
        for (int z = 0; z < n; z++) for (int x = 0; x < n; x++) Select(top, x, z, p);
        if (!_mapped) { const int l = 2; n = Leaves >> l; for (int i = -1; i <= n; i++) { Select(l, i, -1, p); Select(l, i, n, p); if (i < 0 || i == n) continue; Select(l, -1, i, p); Select(l, n, i, p); } }
        foreach (var (key, a) in _active) if (!a.Used) _drop.Add(key);
        foreach (int key in _drop) { var a = _active[key]; _active.Remove(key); RenderingServer.InstanceSetVisible(a.Inst, false); _pool.Push(a); }
        _drop.Clear();
    }

    void Select(int level, int x, int z, Vector3 cam)
    {
        int at = Ix(level, x, z); float size = 128 << level, lo = _min[level][at], hi = _max[level][at];
        if (level > 0)
        {
            float dx = MathF.Max(MathF.Max(x * size - cam.X, cam.X - (x + 1) * size), 0), dz = MathF.Max(MathF.Max(z * size - cam.Z, cam.Z - (z + 1) * size), 0);
            float dy = MathF.Max(MathF.Max(lo - cam.Y, cam.Y - hi), 0), r = _range[level - 1];
            if (dx * dx + dy * dy + dz * dz < r * r)
            {
                for (int i = 0; i < 4; i++) Select(level - 1, x * 2 + (i & 1), z * 2 + (i >> 1), cam);
                return;
            }
        }
        int key = level << 20 | (z + 8) << 10 | (x + 8);
        if (!_active.TryGetValue(key, out var p))
        {
            if (!_pool.TryPop(out p)) { p = new Patch { Inst = RenderingServer.InstanceCreate2(_mesh, _scenario) }; }
            _active[key] = p;
            float s = size / Grid;
            RenderingServer.InstanceSetTransform(p.Inst, new Transform3D(new Vector3(s, 0, 0), Vector3.Up, new Vector3(0, 0, s), new Vector3(x * size, 0, z * size)));
            RenderingServer.InstanceSetVisible(p.Inst, IsVisibleInTree());
        }
        p.Used = true; if (p.Lo == lo && p.Hi == hi && p.Size == size) return; p.Lo = lo; p.Hi = hi; p.Size = size; // told again only what is new: the renderer sorts in anew whatever it hears about, and this runs for every metre the camera moves
        // flat ground has nothing to throw a shadow on
        RenderingServer.InstanceGeometrySetCastShadowsSetting(p.Inst, hi - lo > 0.10f * size ? RenderingServer.ShadowCastingSetting.On : RenderingServer.ShadowCastingSetting.Off);
        float skirt = size / Grid;
        RenderingServer.InstanceSetCustomAabb(p.Inst, new Aabb(new Vector3(0, lo - skirt - 1, 0), new Vector3(Grid, hi - lo + skirt + 2, Grid)));
    }

    void OnVisibility()
    {
        bool v = IsVisibleInTree();
        foreach (var p in _active.Values) RenderingServer.InstanceSetVisible(p.Inst, v);
    }

    // ---------------------------------------------------------------- meshes

    /// <summary>33 x 33 vertices plus a skirt (y = -1) all round. Quads split along the (x+1, z) to (x, z+1) diagonal.</summary>
    void BuildGrid()
    {
        const int n = Grid + 1;
        var v = new List<Vector3>(); var idx = new List<int>();
        for (int z = 0; z < n; z++) for (int x = 0; x < n; x++) v.Add(new Vector3(x, 0, z));
        for (int z = 0; z < Grid; z++)
            for (int x = 0; x < Grid; x++)
            {
                int a = z * n + x, b = a + 1, c = a + n, d = c + 1;
                idx.AddRange(new[] { a, b, c, b, d, c });
            }
        void Edge(Func<int, int> at)
        {
            int start = v.Count;
            for (int i = 0; i < n; i++) { var p = v[at(i)]; v.Add(new Vector3(p.X, -1, p.Z)); }
            for (int i = 0; i < Grid; i++)
            {
                int a = at(i), b = at(i + 1), c = start + i, d = c + 1;
                idx.AddRange(new[] { a, b, c, b, d, c, a, c, b, b, c, d }); // seen from both sides
            }
        }
        Edge(i => i); Edge(i => Grid * n + i); Edge(i => i * n); Edge(i => i * n + Grid);
        var arr = new Godot.Collections.Array(); arr.Resize((int)Mesh.ArrayType.Max);
        arr[(int)Mesh.ArrayType.Vertex] = v.ToArray(); arr[(int)Mesh.ArrayType.Index] = idx.ToArray();
        _meshRes = new ArrayMesh(); _meshRes.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arr);
        _meshRes.SurfaceSetMaterial(0, _mat); _mesh = _meshRes.GetRid();
    }

    MeshInstance3D _near;
    /// <summary>The land out to the horizon, one row of points after the other, wider apart the farther they lie. It has the shape it will have when it is bought (FarLand). The first half kilometre is only for the web map; otherwise the patches draw that.</summary>
    void BuildBackdrop()
    {
        float ox = W.TX * W.Tile, oz = W.TZ * W.Tile; const float from = Apron.Deep;
        var rl = new List<float> { from, from }; for (float d = from, s = 60; d < 26000; s = Math.Min(s * 1.13f, 900)) rl.Add(d += s); var rings = rl.ToArray(); var close = new List<float> { 0 }; for (float d = 0, s = 24; d < from; s *= 1.13f) { d += s; close.Add(d > from - s ? d = from : d); }
        int per = W.Tiles * 128; float step = W.Size / per; var seam = new FarLand.Seam(); for (int side = 0; side < 4; side++) for (int i = 0; i <= per; i++) { var p = Edge(side, i * step, 0); seam.Add(p.X + ox, p.Z + oz, p.Y - _far.At(p.X + ox, p.Z + oz, out _)); }
        float Lie(float x, float z, float d) => d <= from ? _ap.Sample(x, z) : _far.At(x + ox, z + oz, out _) + (d < 1500 ? seam[x + ox, z + oz] : 0); _near = new MeshInstance3D { Name = "Near", Visible = false }; AddChild(_near); var inner = new ArrayMesh();
        ArrayMesh Sheet(ArrayMesh to, int side, float[] rows, bool skirt)
        {
            var v = new Vector3[rows.Length * (per + 1)]; var nr = new Vector3[v.Length]; var hollow = new Color[v.Length]; var idx = new int[(rows.Length - 1) * per * 6];
            Parallel.For(0, rows.Length, r => { float d = rows[r]; for (int i = 0; i <= per; i++) { var p = Edge(side, i * step, d); if (d > 0) p.Y = Lie(p.X, p.Z, d); int k = r * (per + 1) + i; v[k] = p; hollow[k] = new Color(0.5f, 0, 0); if (skirt) hollow[k].R = Hollow(p, d); } });
            int n = 0; for (int r = 0; r < rows.Length - 1; r++) for (int i = 0; i < per; i++) { int a = r * (per + 1) + i, b = a + 1, c = a + per + 1, d = c + 1; idx[n++] = a; idx[n++] = b; idx[n++] = c; idx[n++] = b; idx[n++] = d; idx[n++] = c; }
            for (int i = 0; i < idx.Length; i += 3) { var nn = (v[idx[i + 1]] - v[idx[i]]).Cross(v[idx[i + 2]] - v[idx[i]]); if (nn.Y < 0) nn = -nn; for (int k = 0; k < 3; k++) nr[idx[i + k]] += nn; }
            for (int i = 0; i < nr.Length; i++) nr[i] = nr[i].LengthSquared() > 0 ? nr[i].Normalized() : Vector3.Up; for (int r = 0; r < (skirt ? 2 : 1); r++) for (int i = 0; i <= per; i++) { int k = r * (per + 1) + i; nr[k] = _ap.Normal(v[k].X, v[k].Z); if (skirt && r == 0) hollow[k].G = 1; } // env_backdrop lets the first row hang down behind the patches, so no gap opens between them
            var arr = new Godot.Collections.Array(); arr.Resize((int)Mesh.ArrayType.Max); arr[(int)Mesh.ArrayType.Vertex] = v; arr[(int)Mesh.ArrayType.Normal] = nr; arr[(int)Mesh.ArrayType.Color] = hollow; arr[(int)Mesh.ArrayType.Index] = idx; to.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arr); to.SurfaceSetMaterial(to.GetSurfaceCount() - 1, _backMat); return to;
        }
        // whether a place lies in a hollow or on a crest, for its colour, like Cavity but only as fine as the rows are
        float Hollow(Vector3 p, float d)
        {
            float k = 1 - EnvNoise.Smooth(1500, 5000, d); if (k <= 0) return 0.5f; float wide = 0; for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++) if (i != 0 || j != 0) wide += 0.125f * _far.At(p.X + ox + i * 128, p.Z + oz + j * 128, out _); float o = (wide - _far.At(p.X + ox, p.Z + oz, out _)) * 0.105f * k; return 0.5f + 0.5f * o / (1 + MathF.Abs(o));
        }
        for (int side = 0; side < 4; side++) { AddChild(new MeshInstance3D { Mesh = Sheet(new ArrayMesh(), side, rings, true), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }); Sheet(inner, side, close.ToArray(), false); }
        _near.Mesh = inner; _near.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        // how high the land is out there and how deep the water, for its colour and for the woods
        const int m = Apron.FarN; float reach = W.Size + 24000, at = -12000; var far = _ap.Far = new float[m * m]; Parallel.For(0, m, j => { for (int i = 0; i < m; i++) { float x = at + (i + 0.5f) * reach / m, z = at + (j + 0.5f) * reach / m; far[j * m + i] = W.Inside(x, z) ? _hf.Sample(x, z) : _far.At(x + ox, z + oz, out _); } });
        var bed = new byte[m * m]; for (int i = 0; i < bed.Length; i++) bed[i] = (byte)(255 - (byte)(255 * Math.Clamp((1 - far[i]) / 40, 0, 1))); using var img = Image.CreateFromData(m, m, false, Image.Format.R8, bed); FarBed = ImageTexture.CreateFromImage(img); FarBox = _ap.Box = new Vector4(at, at, reach, reach);
        bool holes = W.OwnedCount < W.Tiles * W.Tiles; _ap.Paint = (woods, last) => { foreach (var q in new[] { _mat, _backMat }) { q.SetShaderParameter("wood_tex", woods); q.SetShaderParameter("wood_box", FarBox); q.SetShaderParameter("wood_from", last); q.SetShaderParameter("wood_holes", holes ? 1f : 0f); } };
    }
    /// <summary>A point "along" metres down one side of the map and "d" metres outside it. Far rows fan out so the four sides meet.</summary>
    Vector3 Edge(int side, float along, float d)
    {
        float fan = along + (along / W.Size * 2 - 1) * d;
        var (x, z) = side switch { 0 => (fan, -d), 1 => (fan, W.Size + d), 2 => (-d, fan), _ => (W.Size + d, fan) };
        float y = d > 0 ? 0 : _hf.Sample(x, z);
        return new Vector3(x, y, z);
    }
}