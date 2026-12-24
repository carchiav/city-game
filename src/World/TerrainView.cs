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
    const int Tiles = 16, TileQuads = 128, TileTex = TileQuads + 3;   // one texel of border on each side
    const int Leaves = 64, Levels = 6, Grid = 32;                      // leaf patch = 128 m

    HeightField _hf;
    ShaderMaterial _mat;
    Rid _mesh, _scenario;
    ArrayMesh _meshRes;
    Texture2DArray _heightTex, _shapeTex;
    byte[] _cavity;
    readonly float[][] _min = new float[Levels + 1][], _max = new float[Levels + 1][];
    readonly float[] _range = new float[Levels];
    readonly byte[] _dirty = new byte[Tiles * Tiles];                  // 1 = shape texture only, 2 = heights too
    bool _anyDirty, _reselect;
    Vector3 _lastCam = new(1e9f, 0, 0);

    sealed class Patch { public Rid Inst; public bool Used; }
    readonly Dictionary<int, Patch> _active = new();
    readonly Stack<Patch> _pool = new();
    readonly List<int> _drop = new();
    ShaderMaterial _backMat;

    /// <summary>The height texture array, shared with the water shader.</summary>
    public Texture2DArray HeightTexture => _heightTex;

    public void Init(HeightField hf)
    {
        _hf = hf;
        ProcessPriority = 1000; // after the camera has moved
        _mat = EnvShared.Material("env_terrain");
        _backMat = EnvShared.Material("env_backdrop");
        foreach (var m in new[] { _mat, _backMat })
        {
            m.SetShaderParameter("ground_albedo", GD.Load<Texture2DArray>("res://assets/env/ground_albedo.res"));
            m.SetShaderParameter("meadow_tex", GD.Load<Texture2D>("res://assets/env/meadow.res"));
            m.SetShaderParameter("ground_normal", GD.Load<Texture2DArray>("res://assets/env/ground_normal.res"));
        }
        BuildGrid();
        _scenario = GetWorld3D().Scenario;
        for (int l = 0; l <= Levels; l++) { int n = Leaves >> l; _min[l] = new float[n * n]; _max[l] = new float[n * n]; }
        _cavity = new byte[W.HN * W.HN];
        Cavity(new Rect2I(0, 0, W.HN, W.HN));
        Bounds(new Rect2I(0, 0, W.HN, W.HN));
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
        foreach (var p in _pool) RenderingServer.FreeRid(p.Inst);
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
        if (land != null) _mat.SetShaderParameter("map_land_tex", land); if (_mapped != on) { _mapped = on; ApplyPreset(); }
    }

    /// <summary>Soft 8 m grid around a point, for road and zone tools.</summary>
    public void SetGrid(float strength, Vector2 center, float radius)
    {
        _mat.SetShaderParameter("grid_strength", strength);
        _mat.SetShaderParameter("grid_center", center);
        _mat.SetShaderParameter("grid_radius", MathF.Max(radius, 1));
    }

    void ApplyPreset()
    {
        float r0 = Gfx.Preset switch { GfxPreset.Low => 420, GfxPreset.Medium => 560, GfxPreset.High => 900, _ => 2000 }; if (_mapped) r0 = MathF.Min(r0, 900) * 0.75f; // the map has its light painted on, so the shape may be coarser
        for (int i = 0; i < Levels; i++) _range[i] = i == Levels - 1 ? 1e6f : r0 * (1 << i);
        _mat.SetShaderParameter("lod_range", _range);
        _reselect = true;
    }

    // ---------------------------------------------------------------- updates

    void OnHeights(Rect2I r)
    {
        r = Clip(r.Grow(1));
        Cavity(Clip(r.Grow(6)));
        Bounds(r);
        MarkTiles(r.Grow(7), 2);
        _reselect = true;
    }

    void OnCover(Rect2I r) => MarkTiles(r.Grow(1), 1);

    static Rect2I Clip(Rect2I r) => r.Intersection(new Rect2I(0, 0, W.HN, W.HN));

    void MarkTiles(Rect2I r, byte what)
    {
        r = Clip(r); if (r.Size.X <= 0 || r.Size.Y <= 0) return;
        int x0 = Math.Max(r.Position.X - 1, 0) / TileQuads, x1 = Math.Min(r.End.X / TileQuads, Tiles - 1);
        int z0 = Math.Max(r.Position.Y - 1, 0) / TileQuads, z1 = Math.Min(r.End.Y / TileQuads, Tiles - 1);
        for (int z = z0; z <= z1; z++) for (int x = x0; x <= x1; x++) _dirty[z * Tiles + x] = Math.Max(_dirty[z * Tiles + x], what);
        _anyDirty = true;
    }

    /// <summary>Hollows (over 128) and crests (under 128): height against a 24 m ring and, for whole valleys, a 130 m ring.</summary>
    void Cavity(Rect2I r)
    {
        var h = _hf.H; int n = W.HN;
        void Row(int z)
        {
            int zu = Math.Max(z - 6, 0) * n, zd = Math.Min(z + 6, n - 1) * n, zu2 = Math.Max(z - 4, 0) * n, zd2 = Math.Min(z + 4, n - 1) * n;
            for (int x = r.Position.X; x < r.End.X; x++)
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
        int x0 = Math.Max(r.Position.X - 1, 0) / q, x1 = Math.Min(r.End.X / q, Leaves - 1), z0 = Math.Max(r.Position.Y - 1, 0) / q, z1 = Math.Min(r.End.Y / q, Leaves - 1);
        for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
            {
                float lo = 1e9f, hi = -1e9f;
                for (int j = 0; j <= q; j++)
                {
                    var row = _hf.H.AsSpan((z * q + j) * W.HN + x * q, q + 1);
                    foreach (float v in row) { if (v < lo) lo = v; if (v > hi) hi = v; }
                }
                _min[0][z * Leaves + x] = lo; _max[0][z * Leaves + x] = hi;
            }
        for (int l = 1; l <= Levels; l++)
        {
            int n = Leaves >> l, c = n * 2; x0 >>= 1; x1 >>= 1; z0 >>= 1; z1 >>= 1;
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    int a = z * 2 * c + x * 2, b = a + c; var mn = _min[l - 1]; var mx = _max[l - 1];
                    _min[l][z * n + x] = MathF.Min(MathF.Min(mn[a], mn[a + 1]), MathF.Min(mn[b], mn[b + 1]));
                    _max[l][z * n + x] = MathF.Max(MathF.Max(mx[a], mx[a + 1]), MathF.Max(mx[b], mx[b + 1]));
                }
        }
    }

    void FillTile(int tile, byte[] height, byte[] shape)
    {
        int tx = tile % Tiles * TileQuads - 1, tz = tile / Tiles * TileQuads - 1, n = W.HN;
        var h = _hf.H; var hs = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, float>(height.AsSpan()); var cover = EnvShared.Cover;
        for (int j = 0; j < TileTex; j++)
        {
            int z = Math.Clamp(tz + j, 0, n - 1), zu = Math.Max(z - 1, 0) * n, zd = Math.Min(z + 1, n - 1) * n, zc = z * n;
            for (int i = 0; i < TileTex; i++)
            {
                int x = Math.Clamp(tx + i, 0, n - 1), xl = Math.Max(x - 1, 0), xr = Math.Min(x + 1, n - 1), k = j * TileTex + i;
                hs[k] = h[zc + x];
                float nx = h[zc + xl] - h[zc + xr], nz = h[zu + x] - h[zd + x], inv = 1 / MathF.Sqrt(nx * nx + 64 + nz * nz);
                nx *= inv; nz *= inv;
                // square-root coding keeps gentle slopes smooth in 8 bits
                shape[k * 4] = (byte)(127.5f + 127.4f * MathF.CopySign(MathF.Sqrt(MathF.Abs(nx)), nx) + 0.5f);
                shape[k * 4 + 1] = (byte)(127.5f + 127.4f * MathF.CopySign(MathF.Sqrt(MathF.Abs(nz)), nz) + 0.5f);
                shape[k * 4 + 2] = _cavity[zc + x];
                shape[k * 4 + 3] = cover == null ? (byte)0 : cover[zc + x];
            }
        }
    }

    void CreateTextures()
    {
        var hi = new Image[Tiles * Tiles]; var si = new Image[Tiles * Tiles];
        Parallel.For(0, Tiles * Tiles, t =>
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

    readonly byte[] _bufH = new byte[TileTex * TileTex * 4], _bufS = new byte[TileTex * TileTex * 4];

    void UploadDirty()
    {
        for (int t = 0; t < _dirty.Length; t++)
        {
            byte what = _dirty[t]; if (what == 0) continue;
            _dirty[t] = 0;
            FillTile(t, _bufH, _bufS);
            using var b = Image.CreateFromData(TileTex, TileTex, false, Image.Format.Rgba8, _bufS);
            _shapeTex.UpdateLayer(b, t);
            if (what < 2) continue;
            using var a = Image.CreateFromData(TileTex, TileTex, false, Image.Format.Rf, _bufH);
            _heightTex.UpdateLayer(a, t);
        }
        _anyDirty = false;
    }

    public override void _Process(double delta)
    {
        if (_hf == null) return;
        EnvShared.Tick(this, delta);
        if (_anyDirty) UploadDirty();
        var cam = GetViewport().GetCamera3D(); if (cam == null) return;
        var p = cam.GlobalPosition;
        if (!_reselect && p.DistanceSquaredTo(_lastCam) < 1) return;
        _lastCam = p; _reselect = false;
        foreach (var a in _active.Values) a.Used = false;
        int top = Levels - 1, n = Leaves >> top;
        for (int z = 0; z < n; z++) for (int x = 0; x < n; x++) Select(top, x, z, p);
        foreach (var (key, a) in _active) if (!a.Used) _drop.Add(key);
        foreach (int key in _drop) { var a = _active[key]; _active.Remove(key); RenderingServer.InstanceSetVisible(a.Inst, false); _pool.Push(a); }
        _drop.Clear();
    }

    void Select(int level, int x, int z, Vector3 cam)
    {
        int n = Leaves >> level; float size = 128 << level, lo = _min[level][z * n + x], hi = _max[level][z * n + x];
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
        int key = level << 16 | z << 8 | x;
        if (!_active.TryGetValue(key, out var p))
        {
            if (!_pool.TryPop(out p)) { p = new Patch { Inst = RenderingServer.InstanceCreate2(_mesh, _scenario) }; }
            _active[key] = p;
            float s = size / Grid;
            RenderingServer.InstanceSetTransform(p.Inst, new Transform3D(new Vector3(s, 0, 0), Vector3.Up, new Vector3(0, 0, s), new Vector3(x * size, 0, z * size)));
            RenderingServer.InstanceSetVisible(p.Inst, IsVisibleInTree());
        }
        p.Used = true;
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

    /// <summary>Hills and sea bed from the map edge out to the horizon, continuing the heights found along the edge.</summary>
    void BuildBackdrop()
    {
        float[] rings = { 0, 24, 70, 140, 230, 340, 470, 620, 800, 1000, 1300, 1800, 2700, 4000, 6000, 9000, 14000, 22000 };
        const int per = 256; const float step = W.Size / per;
        for (int side = 0; side < 4; side++)
        {
            var v = new Vector3[rings.Length * (per + 1)]; var nr = new Vector3[v.Length]; var idx = new List<int>();
            // running sums of the edge height, for wide averages
            var sum = new float[per + 2];
            for (int i = 0; i <= per; i++) sum[i + 1] = sum[i] + Edge(side, i * step, 0).Y;
            for (int r = 0; r < rings.Length; r++)
                for (int i = 0; i <= per; i++)
                {
                    // rivers wander on for a kilometre or so while the average widens and closes them
                    float d = rings[r]; int half = (int)(d * (d < 1300 ? 0.16f : 0.8f) / step), bend = (int)(420 * EnvNoise.Perlin(d / 700 + 0.4f, side * 3.3f, 17) * EnvNoise.Smooth(0, 500, d) / step);
                    int m = Math.Clamp(i + bend, 0, per), a = Math.Clamp(m - half, 0, per), b = Math.Clamp(m + half, 0, per);
                    float avg = (sum[b + 1] - sum[a]) / (b - a + 1);
                    // two sides meet along the diagonal, so there both must follow the corner alone
                    float corner = Edge(side, i * 2 < per ? 0 : W.Size, 0).Y;
                    avg = EnvNoise.Lerp(corner, avg, EnvNoise.Smooth(0, 300 + d * 0.4f, Math.Min(i, per - i) * step));
                    var p = Edge(side, i * step, d);
                    if (d > 0)
                    {
                        float land = EnvNoise.Smooth(-1.5f, 3, avg), far = EnvNoise.Smooth(100, 2600, d);
                        float hills = 70 * MathF.Max(EnvNoise.Fbm(p.X / 2600, p.Z / 2600, 5, 4) + 0.25f, 0) + (60 + avg * 0.8f) * EnvNoise.Ridged(p.X / 5200, p.Z / 5200, 9, 4) * EnvNoise.Smooth(1000, 6000, d);
                        p.Y = EnvNoise.Lerp(avg, avg * 0.55f + 4 + hills, far * land);
                        if (land <= 0) p.Y = MathF.Min(p.Y, -3 - 20 * far);
                        else if (d > 1000) p.Y = MathF.Max(p.Y, 2.2f * land);
                    }
                    v[r * (per + 1) + i] = p;
                }
            for (int r = 0; r < rings.Length - 1; r++)
                for (int i = 0; i < per; i++)
                {
                    int a = r * (per + 1) + i, b = a + 1, c = a + per + 1, d = c + 1;
                    idx.AddRange(new[] { a, b, c, b, d, c });
                }
            for (int i = 0; i < idx.Count; i += 3)
            {
                var nn = (v[idx[i + 1]] - v[idx[i]]).Cross(v[idx[i + 2]] - v[idx[i]]); if (nn.Y < 0) nn = -nn;
                for (int k = 0; k < 3; k++) nr[idx[i + k]] += nn;
            }
            for (int i = 0; i < nr.Length; i++) nr[i] = nr[i].Normalized();
            for (int i = 0; i <= per; i++) nr[i] = _hf.Normal(Math.Clamp(v[i].X, 5, W.Size - 5), Math.Clamp(v[i].Z, 5, W.Size - 5));
            var arr = new Godot.Collections.Array(); arr.Resize((int)Mesh.ArrayType.Max);
            arr[(int)Mesh.ArrayType.Vertex] = v; arr[(int)Mesh.ArrayType.Normal] = nr; arr[(int)Mesh.ArrayType.Index] = idx.ToArray();
            var mesh = new ArrayMesh(); mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arr); mesh.SurfaceSetMaterial(0, _backMat);
            var mi = new MeshInstance3D { Mesh = mesh, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            AddChild(mi);
        }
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