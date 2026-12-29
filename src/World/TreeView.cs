using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>
/// Draws every tree in the TreeField. Close chunks (128 m) get a MultiMesh per species with full or simplified models;
/// everything farther away is one impostor quad per tree, in blocks of 4 x 4 chunks. The shader dissolves one level into the next.
/// </summary>
public partial class TreeView : Node3D
{
    // The chunks here reach one block beyond the TreeField on every side: for the trees that stand outside the city's land (see Beyond).
    const int Pad = 4; static int CN => TreeField.ChunkN + 2 * Pad; const int BlockChunks = 4, Stride = 16; static int BN => CN / BlockChunks;

    HeightField _hf; TreeField _trees; Rid _scenario;
    readonly ArrayMesh[,] _mesh = new ArrayMesh[2, TreeField.Species];
    readonly ShaderMaterial[,] _mat = new ShaderMaterial[2, TreeField.Species];
    ShaderMaterial _farMat, _grateMat; ArrayMesh _quad, _grate;

    struct Batch { public Rid Multi, Inst; }
    sealed class Lod { public readonly List<Batch> Batches = new(); }
    readonly Lod[,] _close = new Lod[2, CN * CN];
    readonly Batch[] _far = new Batch[BN * BN];
    // Hedges and bushes come last in a far block, so the block can leave them out where they are smaller than a pixel.
    const float Tall = 2.6f; readonly int[] _tall = new int[BN * BN]; readonly bool[] _lean = new bool[BN * BN];
    readonly float[] _lo = new float[CN * CN], _hi = new float[CN * CN];
    readonly HashSet<int> _dirty = new();
    readonly HashSet<int> _live0 = new(), _live1 = new();
    readonly List<int> _drop = new();
    /// <summary>Scales how far out the detailed tree models reach. Call Rebuild after changing it.</summary>
    public float DetailDistance = 1;
    float _nearEnd = 70, _midEnd = 240, _bushEnd = 1500;
    Vector3 _lastCam = new(1e9f, 0, 0);
    bool _reselect, _first = true;

    public void Init(HeightField hf, TreeField trees)
    {
        _hf = hf; _trees = trees; ProcessPriority = 1000;
        _scenario = GetWorld3D().Scenario;
        var tex = GD.Load<Texture2DArray>("res://assets/env/tree_near.res");
        for (int l = 0; l < 2; l++)
            for (int k = 0; k < TreeField.Species; k++)
            {
                var m = _mat[l, k] = EnvShared.Material("env_tree");
                m.SetShaderParameter("tree_tex", tex); m.SetShaderParameter("kind", (float)k);
                _mesh[l, k] = TreeMeshes.Build(k, l).ToMesh(m);
            }
        _farMat = EnvShared.Material("env_tree_far");
        _farMat.SetShaderParameter("far_tex", GD.Load<Texture2DArray>("res://assets/env/tree_far.res"));
        _farMat.SetShaderParameter("far_normal", GD.Load<Texture2DArray>("res://assets/env/tree_far_normal.res"));
        _farMat.SetShaderParameter("half_size", TreeMeshes.ImpostorHalf);
        _quad = Quad(_farMat); _grateMat = EnvShared.Material("env_grate"); _grate = Plate(_grateMat, 0.55f);

        Beyond(); if (EnvShared.Cover?.Length != W.HN * W.HN) EnvShared.Cover = new byte[W.HN * W.HN];
        Array.Clear(EnvShared.Cover);
        Parallel.For(0, CN, cz => { for (int cx = 0; cx < CN; cx++) Range(cz * CN + cx); });
        // every other row at a time, so blobs that reach into the next chunk never race
        for (int pass = 0; pass < 2; pass++) Parallel.For(0, CN / 2, r => { for (int cx = 0; cx < CN; cx++) foreach (var t in Of((r * 2 + pass) * CN + cx, true)) Shade(t, Lowest, Lowest, Highest, Highest); });
        EnvShared.NotifyCover(new Rect2I(Lowest, Lowest, Highest - Lowest + 1, Highest - Lowest + 1));
        for (int b = 0; b < _far.Length; b++) BuildFar(b);
        ApplyPreset();
        trees.ChunkChanged += OnChunk; hf.Changed += OnHeights; Gfx.Changed += ApplyPreset; VisibilityChanged += OnVisibility;
    }

    public override void _ExitTree()
    {
        if (_hf == null) return;
        _trees.ChunkChanged -= OnChunk; _hf.Changed -= OnHeights; Gfx.Changed -= ApplyPreset;
        for (int l = 0; l < 2; l++) for (int c = 0; c < CN * CN; c++) Drop(l, c);
        for (int b = 0; b < _far.Length; b++) Free(ref _far[b]);
        _hf = null; _woods?.Dispose(); _woods = null;
    }

    public void Rebuild() => ApplyPreset();

    /// <summary>On real graphics cards the models cast shadows; otherwise the one-quad pictures do, which costs a fraction.</summary>
    static bool MeshShadow => Gfx.Preset >= GfxPreset.High;

    void ApplyPreset()
    {
        (_nearEnd, _midEnd) = Gfx.Preset switch { GfxPreset.Low => (28f, 75f), GfxPreset.Medium => (50f, 130f), GfxPreset.High => (170f, 540f), _ => (440f, 1600f) };
        _bushEnd = Gfx.Preset switch { GfxPreset.Low => 1000, GfxPreset.Medium => 1500, GfxPreset.High => 3400, _ => 7000 };
        _nearEnd *= DetailDistance; _midEnd *= DetailDistance;
        for (int k = 0; k < TreeField.Species; k++)
        {
            _mat[0, k].SetShaderParameter("fade_out", _nearEnd);
            _mat[1, k].SetShaderParameter("fade_in", _nearEnd); _mat[1, k].SetShaderParameter("fade_out", _midEnd);
        }
        _farMat.SetShaderParameter("fade_in", _midEnd); _grateMat.SetShaderParameter("fade_out", MathF.Min(_nearEnd, 110));
        foreach (var m in _mat) m.SetShaderParameter("mesh_shadow", MeshShadow ? 1f : 0f);
        _farMat.SetShaderParameter("mesh_shadow", MeshShadow ? 1f : 0f);
        for (int l = 0; l < 2; l++) for (int c = 0; c < CN * CN; c++) Drop(l, c); // shadow flags may have changed
        Thin(true); _reselect = true; _first = true;
    }

    // ---------------------------------------------------------------- outside the city's land

    /// <summary>The strip of land around the square. Null when nobody draws the ground.</summary>
    Apron _ap; int Lowest => _ap == null ? 0 : -Apron.Quads; int Highest => W.HN - 1 - Lowest; float Lie(float x, float z) => _ap == null ? _hf.Sample(x, z) : _ap.Sample(x, z);
    /// <summary>Trees on land that is not the city's, per chunk, over half a kilometre: those that grow there, and those that are drawn.</summary>
    List<TreeInst>[] _wild, _shown; static readonly List<TreeInst> None = new(); ImageTexture _woods; float _deep;
    /// <summary>How far outside the last real trees stand. They thin out over the second half of that, while painted ones take their place (env_woods).</summary>
    static float Deep => Gfx.Preset switch { GfxPreset.Low => 160, GfxPreset.Medium => 240, _ => 340 };

    /// <summary>The trees of a chunk; all of them, or only those that are drawn.</summary>
    List<TreeInst> Of(int c, bool all = false)
    {
        if (_wild?[c] != null) return all ? _wild[c] : _shown[c]; int x = c % CN - Pad, z = c / CN - Pad, n = TreeField.ChunkN; return x >= 0 && z >= 0 && x < n && z < n ? _trees.Chunks[z * n + x] : None;
    }

    /// <summary>Lets the woods grow on beyond the land of the city, and draws the picture of those farther out.</summary>
    void Beyond()
    {
        _ap = EnvShared.Around; if (_ap?.Hf != _hf) _ap = null; if (_ap == null) return; _wild = new List<TreeInst>[CN * CN]; _shown = new List<TreeInst>[CN * CN]; var own = W.Now.own;
        Parallel.For(0, CN * CN, c =>
        {
            int x = c % CN - Pad, z = c / CN - Pad; if (W.OwnedAt((x + 0.5f) * 128, (z + 0.5f) * 128) || FarLand.Nearest(own, (x + 0.5f) * 128, (z + 0.5f) * 128, out _, out _, out _) > Apron.Deep) return;
            var l = new List<TreeInst>(); _ap.Land.Plant(l, x, z, _trees, own, _ap.Sample, _ap.Normal); _wild[c] = l;
        });
        var near = new List<List<TreeInst>>(); foreach (var l in _wild) if (l != null) near.Add(l); if (_ap.Far != null) using (var img = _ap.Land.Woods(_ap, near)) _woods = ImageTexture.CreateFromImage(img); Thin(false);
    }

    void Thin(bool draw)
    {
        if (_ap == null || _deep == Deep) return; float deep = _deep = Deep; var own = W.Now.own; if (_woods != null) _ap.Paint?.Invoke(_woods, deep);
        Parallel.For(0, CN * CN, c => { if (_wild[c] != null) _shown[c] = _wild[c].FindAll(t => Rnd(t, 7) >= EnvNoise.Smooth(deep * 0.55f, deep, FarLand.Nearest(own, t.X, t.Z, out _, out _, out _))); });
        if (draw) for (int b = 0; b < _far.Length; b++) { bool any = false; for (int j = 0; j < BlockChunks; j++) for (int i = 0; i < BlockChunks; i++) any |= _wild[(b / BN * BlockChunks + j) * CN + b % BN * BlockChunks + i] != null; if (any) BuildFar(b); }
    }

    // ---------------------------------------------------------------- changes

    /* what the city does by itself is shown twice a second, all in one go */ float _calm; bool _hurry; void Soon() { if (Game.I?.City is not { Growing: true }) _hurry = true; }
    void OnChunk(int c) { _dirty.Add((c / TreeField.ChunkN + Pad) * CN + c % TreeField.ChunkN + Pad); Soon(); }

    void OnHeights(Rect2I r)
    {
        int q = (int)(TreeField.ChunkSize / W.HStep); if (_ap != null && (r.Position.X <= 0 || r.Position.Y <= 0 || r.End.X >= W.HN || r.End.Y >= W.HN)) r = r.Grow(16);
        int x0 = Math.Clamp((r.Position.X + Pad * q) / q, 0, CN - 1), x1 = Math.Clamp((r.End.X + Pad * q) / q, 0, CN - 1), z0 = Math.Clamp((r.Position.Y + Pad * q) / q, 0, CN - 1), z1 = Math.Clamp((r.End.Y + Pad * q) / q, 0, CN - 1);
        for (int z = z0; z <= z1; z++) for (int x = x0; x <= x1; x++) if (Of(z * CN + x).Count > 0) { _dirty.Add(z * CN + x); Soon(); }
    }

    void Refresh()
    {
        var blocks = new HashSet<int>();
        foreach (int c in _dirty)
        {
            Range(c); blocks.Add(c / CN / BlockChunks * BN + c % CN / BlockChunks);
            for (int l = 0; l < 2; l++) if (_close[l, c] != null) { Drop(l, c); BuildClose(l, c); }
            Recover(c);
        }
        foreach (int b in blocks) BuildFar(b);
        _dirty.Clear();
    }

    /// <summary>Ground heights under a chunk, for culling boxes.</summary>
    void Range(int c)
    {
        float lo = 1e9f, hi = -1e9f; const int q = 32; int x0 = (c % CN - Pad) * q, z0 = (c / CN - Pad) * q;
        for (int z = 0; z <= q; z += 4) for (int x = 0; x <= q; x += 4) { float h = _ap == null ? _hf.At(x0 + x, z0 + z) : _ap[x0 + x, z0 + z]; lo = MathF.Min(lo, h); hi = MathF.Max(hi, h); }
        _lo[c] = lo - 4; _hi[c] = hi + 4;
    }

    // ---------------------------------------------------------------- shade on the ground

    /// <summary>Adds the soft dark patch under one tree, clipped to a sample rectangle (inclusive).</summary>
    void Shade(in TreeInst t, int cx0, int cz0, int cx1, int cz1)
    {
        float r = TreeMeshes.CrownRadius[t.Kind] * t.Height * 1.25f / W.HStep, x = t.X / W.HStep, z = t.Z / W.HStep;
        if (r < 1.1f) r = 1.1f;
        float power = t.Kind is 4 or 8 ? 120 : t.Kind == 5 ? 90 : 215; var cover = EnvShared.Cover;
        for (int j = Math.Max(cz0, (int)MathF.Ceiling(z - r)); j <= Math.Min(cz1, (int)MathF.Floor(z + r)); j++)
            for (int i = Math.Max(cx0, (int)MathF.Ceiling(x - r)); i <= Math.Min(cx1, (int)MathF.Floor(x + r)); i++)
            {
                float d = ((i - x) * (i - x) + (j - z) * (j - z)) / (r * r); if (d >= 1) continue;
                ref byte to = ref cover[0]; if (_ap != null && _ap.Out(i, j)) to = ref _ap.Cover[_ap.Index(i, j)]; else to = ref cover[j * W.HN + i]; to = (byte)Math.Min(255, to + power * (1 - d));
            }
    }

    void Recover(int c)
    {
        const int q = 32, pad = 6; int cx = c % CN, cz = c / CN, ax = (cx - Pad) * q, az = (cz - Pad) * q;
        int x0 = Math.Max(ax - pad, Lowest), x1 = Math.Min(ax + q + pad, Highest), z0 = Math.Max(az - pad, Lowest), z1 = Math.Min(az + q + pad, Highest);
        for (int z = z0; z <= z1; z++) for (int x = x0; x <= x1; x++) if (_ap != null && _ap.Out(x, z)) _ap.Cover[_ap.Index(x, z)] = 0; else EnvShared.Cover[z * W.HN + x] = 0;
        for (int j = Math.Max(cz - 1, 0); j <= Math.Min(cz + 1, CN - 1); j++)
            for (int i = Math.Max(cx - 1, 0); i <= Math.Min(cx + 1, CN - 1); i++)
                foreach (var t in Of(j * CN + i, true)) Shade(t, x0, z0, x1, z1);
        EnvShared.NotifyCover(new Rect2I(x0, z0, x1 - x0 + 1, z1 - z0 + 1));
    }

    // ---------------------------------------------------------------- batches

    /// <summary>Repeatable random numbers per tree, so a tree keeps its colour and shape in every LOD and after edits.</summary>
    static float Rnd(in TreeInst t, int salt) => EnvNoise.Rand((int)(t.X * 16), (int)(t.Z * 16), salt);

    void Write(float[] b, int i, in TreeInst t, bool turn)
    {
        float wide = t.Height * (0.86f + 0.30f * Rnd(t, 3)), y = Lie(t.X, t.Z) - 0.012f * t.Height; int k = i * Stride;
        float c = turn ? MathF.Cos(t.Rot) : 1, s = turn ? MathF.Sin(t.Rot) : 0;
        b[k] = c * wide; b[k + 1] = 0; b[k + 2] = s * wide; b[k + 3] = t.X;
        b[k + 4] = 0; b[k + 5] = t.Height; b[k + 6] = 0; b[k + 7] = y;
        b[k + 8] = -s * wide; b[k + 9] = 0; b[k + 10] = c * wide; b[k + 11] = t.Z;
        if (turn && t.Kind == 8) // wide low scrub follows the slope it grows on
        {
            float gx = (Lie(t.X + 3, t.Z) - Lie(t.X - 3, t.Z)) / 6, gz = (Lie(t.X, t.Z + 3) - Lie(t.X, t.Z - 3)) / 6;
            b[k + 4] = gx * b[k] + gz * b[k + 8]; b[k + 6] = gx * b[k + 2] + gz * b[k + 10];
        }
        b[k + 12] = Rnd(t, 1); b[k + 13] = t.Kind; b[k + 14] = MathF.Floor(Rnd(t, 2) * 3.999f); b[k + 15] = 0;
    }

    Batch Make(ArrayMesh mesh, float[] data, int count, Aabb box, bool shadow)
    {
        var b = new Batch { Multi = RenderingServer.MultimeshCreate() };
        RenderingServer.MultimeshAllocateData(b.Multi, count, RenderingServer.MultimeshTransformFormat.Transform3D, false, true);
        RenderingServer.MultimeshSetMesh(b.Multi, mesh.GetRid());
        RenderingServer.MultimeshSetBuffer(b.Multi, data.AsSpan(0, count * Stride));
        RenderingServer.MultimeshSetCustomAabb(b.Multi, box);
        b.Inst = RenderingServer.InstanceCreate2(b.Multi, _scenario);
        RenderingServer.InstanceSetVisible(b.Inst, IsVisibleInTree());
        if (!shadow) RenderingServer.InstanceGeometrySetCastShadowsSetting(b.Inst, RenderingServer.ShadowCastingSetting.Off);
        return b;
    }

    static void Free(ref Batch b)
    {
        if (b.Inst.IsValid) RenderingServer.FreeRid(b.Inst);
        if (b.Multi.IsValid) RenderingServer.FreeRid(b.Multi);
        b = default;
    }

    float[] _buf = new float[2048 * Stride];

    void BuildClose(int lod, int c)
    {
        var list = Of(c); var e = _close[lod, c] = new Lod(); (lod == 0 ? _live0 : _live1).Add(c);
        if (list.Count * Stride > _buf.Length) _buf = new float[list.Count * 2 * Stride];
        var box = new Aabb(new Vector3((c % CN - Pad) * 128 - 9, _lo[c] - 1, (c / CN - Pad) * 128 - 9), new Vector3(146, _hi[c] - _lo[c] + 28, 146));
        for (int k = 0; k < TreeField.Species; k++)
        {
            int n = 0;
            foreach (var t in list) if (t.Kind == k) Write(_buf, n++, t, true);
            if (n > 0) e.Batches.Add(Make(_mesh[lod, k], _buf, n, box, lod == 1 && MeshShadow));
        }
        if (lod > 0) return; int g = 0; // trees in the pavement have an iron grate
        foreach (var t in list) if (City.Grate(_trees, t, out var at)) { int k = g++ * Stride; for (int r = 0; r < 3; r++) { for (int q = 0; q < 3; q++) _buf[k + r * 4 + q] = at.Basis[q][r]; _buf[k + r * 4 + 3] = at.Origin[r]; } _buf[k + 12] = Rnd(t, 5); _buf[k + 13] = _buf[k + 14] = _buf[k + 15] = 0; }
        if (g > 0) e.Batches.Add(Make(_grate, _buf, g, box, false));
    }

    void Drop(int lod, int c)
    {
        var e = _close[lod, c]; if (e == null) return;
        foreach (var b in e.Batches) { var x = b; Free(ref x); }
        _close[lod, c] = null; (lod == 0 ? _live0 : _live1).Remove(c);
    }

    void BuildFar(int b)
    {
        Free(ref _far[b]);
        int n = 0, bx = b % BN * BlockChunks, bz = b / BN * BlockChunks; float lo = 1e9f, hi = -1e9f;
        for (int j = 0; j < BlockChunks; j++) for (int i = 0; i < BlockChunks; i++) n += Of((bz + j) * CN + bx + i).Count;
        if (n == 0) return;
        if (n * Stride > _buf.Length) _buf = new float[n * 2 * Stride];
        n = 0;
        for (int j = 0; j < BlockChunks; j++)
            for (int i = 0; i < BlockChunks; i++)
            {
                int c = (bz + j) * CN + bx + i; if (Of(c).Count == 0) continue;
                lo = MathF.Min(lo, _lo[c]); hi = MathF.Max(hi, _hi[c]);
                foreach (var t in Of(c)) if (t.Height >= Tall) Write(_buf, n++, t, false);
            }
        _tall[b] = n; for (int j = 0; j < BlockChunks; j++) for (int i = 0; i < BlockChunks; i++) foreach (var t in Of((bz + j) * CN + bx + i)) if (t.Height < Tall) Write(_buf, n++, t, false);
        const float size = 128 * BlockChunks;
        _far[b] = Make(_quad, _buf, n, new Aabb(new Vector3((bx - Pad) * 128 - 9, lo - 1, (bz - Pad) * 128 - 9), new Vector3(size + 18, hi - lo + 28, size + 18)), true); _lean[b] = false; Lean(b, _lastCam);
    }

    /// <summary>Leaves the bushes of a block out when all of it is far away.</summary>
    void Lean(int b, Vector3 p)
    {
        if (!_far[b].Multi.IsValid) return; const float size = 128 * BlockChunks; float dx = MathF.Max(MathF.Abs(p.X + Pad * 128 - (b % BN + 0.5f) * size) - size / 2, 0), dz = MathF.Max(MathF.Abs(p.Z + Pad * 128 - (b / BN + 0.5f) * size) - size / 2, 0), d = MathF.Sqrt(dx * dx + dz * dz + p.Y * p.Y * 0.8f);
        bool lean = d > (_lean[b] ? _bushEnd * 0.95f : _bushEnd); if (lean == _lean[b]) return; _lean[b] = lean; RenderingServer.MultimeshSetVisibleInstances(_far[b].Multi, lean ? _tall[b] : -1);
    }

    /// <summary>A flat square that looks up, with metres from its middle as UV.</summary>
    static ArrayMesh Plate(Material mat, float r)
    {
        var a = new Godot.Collections.Array(); a.Resize((int)Mesh.ArrayType.Max); a[(int)Mesh.ArrayType.Vertex] = new Vector3[] { new(-r, 0, r), new(r, 0, r), new(-r, 0, -r), new(r, 0, -r) }; a[(int)Mesh.ArrayType.Normal] = new[] { Vector3.Up, Vector3.Up, Vector3.Up, Vector3.Up };
        a[(int)Mesh.ArrayType.TexUV] = new Vector2[] { new(-r, r), new(r, r), new(-r, -r), new(r, -r) }; a[(int)Mesh.ArrayType.Index] = new[] { 0, 2, 1, 1, 2, 3 }; var m = new ArrayMesh(); m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a); m.SurfaceSetMaterial(0, mat); return m;
    }

    static ArrayMesh Quad(Material mat)
    {
        var a = new Godot.Collections.Array(); a.Resize((int)Mesh.ArrayType.Max);
        a[(int)Mesh.ArrayType.Vertex] = new Vector3[] { new(-1, -1, 0), new(1, -1, 0), new(-1, 1, 0), new(1, 1, 0) };
        a[(int)Mesh.ArrayType.Normal] = new Vector3[] { Vector3.Back, Vector3.Back, Vector3.Back, Vector3.Back };
        a[(int)Mesh.ArrayType.TexUV] = new Vector2[] { new(-1, -1), new(1, -1), new(-1, 1), new(1, 1) };
        a[(int)Mesh.ArrayType.Index] = new[] { 0, 2, 1, 1, 2, 3 };
        var m = new ArrayMesh(); m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a); m.SurfaceSetMaterial(0, mat);
        return m;
    }

    // ---------------------------------------------------------------- LOD selection

    public override void _Process(double delta)
    { using var _lapse = City.Lapse("frame TreeView");
        if (_hf == null) return;
        EnvShared.Tick(this, delta);
        if (_dirty.Count > 0 && !Opening.On && (_hurry || (_calm += (float)delta) > 0.5f)) { _calm = 0; _hurry = false; Refresh(); }
        var cam = GetViewport().GetCamera3D(); if (cam == null) return;
        var p = cam.GlobalPosition;
        if (!_reselect && p.DistanceSquaredTo(_lastCam) < 4) return;
        // after a jump everything is built at once, otherwise a few chunks per frame
        int budget = _first || p.DistanceSquaredTo(_lastCam) > 200 * 200 ? int.MaxValue : 6;
        _lastCam = p; _reselect = false; _first = false; for (int b = 0; b < _far.Length; b++) Lean(b, p);
        Pick(0, _live0, p, 0, _nearEnd, ref budget);
        Pick(1, _live1, p, MeshShadow ? 0 : _nearEnd * 0.86f, _midEnd, ref budget); // may also cast the shadows of the near trees
    }

    /// <summary>Keeps the chunks that have trees between two distances from the camera.</summary>
    void Pick(int lod, HashSet<int> live, Vector3 p, float from, float to, ref int budget)
    {
        foreach (int c in live) if (!Wanted(c, p, from - 8, to + 12)) _drop.Add(c);
        foreach (int c in _drop) Drop(lod, c);
        _drop.Clear();
        int x0 = Math.Clamp((int)((p.X - to) / 128 + Pad), 0, CN - 1), x1 = Math.Clamp((int)((p.X + to) / 128 + Pad), 0, CN - 1);
        int z0 = Math.Clamp((int)((p.Z - to) / 128 + Pad), 0, CN - 1), z1 = Math.Clamp((int)((p.Z + to) / 128 + Pad), 0, CN - 1);
        for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
            {
                int c = z * CN + x;
                if (_close[lod, c] != null || Of(c).Count == 0 || !Wanted(c, p, from, to)) continue;
                if (budget-- <= 0) { _reselect = true; return; }
                BuildClose(lod, c);
            }
    }

    bool Wanted(int c, Vector3 p, float from, float to)
    {
        float x0 = (c % CN - Pad) * 128, z0 = (c / CN - Pad) * 128, dx = MathF.Max(MathF.Max(x0 - p.X, p.X - x0 - 128), 0), dz = MathF.Max(MathF.Max(z0 - p.Z, p.Z - z0 - 128), 0);
        float dy = MathF.Max(MathF.Max(_lo[c] - p.Y, p.Y - _hi[c]), 0); if (dx * dx + dy * dy + dz * dz > to * to) return false;
        float fx = MathF.Max(MathF.Abs(p.X - x0), MathF.Abs(p.X - x0 - 128)), fz = MathF.Max(MathF.Abs(p.Z - z0), MathF.Abs(p.Z - z0 - 128)), fy = MathF.Max(MathF.Abs(p.Y - _lo[c]), MathF.Abs(p.Y - _hi[c]));
        return from <= 0 || fx * fx + fy * fy + fz * fz > from * from;
    }

    void OnVisibility()
    {
        bool v = IsVisibleInTree();
        foreach (var b in _far) if (b.Inst.IsValid) RenderingServer.InstanceSetVisible(b.Inst, v);
        foreach (var e in _close) if (e != null) foreach (var b in e.Batches) RenderingServer.InstanceSetVisible(b.Inst, v);
    }
}