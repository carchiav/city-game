using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>What a disaster leaves behind, and what it looks like while it happens: the ground shakes, dust rises where walls give way, rubble lies on the plots, and barriers stand where a road is shut. Only near the camera.</summary>
public partial class DisasterView : Node3D
{
    City _c; CameraRig _rig; readonly HashSet<Building> _ruins = new(); MultiMeshInstance3D _dust, _heaps, _bars, _lamps, _cracks; ShaderMaterial _dustLook; float _clock, _left, _long, _force, _sound; int _next, _outs = -1; Vector3 _at = new(1e9f, 0, 0); bool _again; readonly Dictionary<int, float> _was = new();
    const float Near = 2200; static int Puffs => Gfx.Preset switch { GfxPreset.Low => 60, GfxPreset.Medium => 120, GfxPreset.High => 260, _ => 420 };
    /// <summary>Whether the view shakes in an earthquake. A choice in the settings: some people get sick from it.</summary>
    public static bool Shakes = true; /* for tests */ public int Heaps => _heaps.Multimesh.VisibleInstanceCount; public int Bars => _bars.Multimesh.VisibleInstanceCount; public bool Shaking => _left > 0;

    public void Init(City c, CameraRig rig)
    {
        _c = c; _rig = rig; EnvShared.EnsureGlobals(); _dustLook = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/dis_dust.gdshader"), RenderPriority = 3 };
        MultiMeshInstance3D Many(Mesh m, int most, bool custom, bool colors, bool shadow) { var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = custom, UseColors = colors, Mesh = m, InstanceCount = most, VisibleInstanceCount = 0 }; var o = new MultiMeshInstance3D { Multimesh = mm, CastShadow = shadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = new Aabb(new Vector3(-100, -300, -100), new Vector3(W.Size + 200, 3000, W.Size + 200)) }; o.AddToGroup(MapMode.HideGroup); AddChild(o); return o; }
        _dust = Many(new QuadMesh { Size = new Vector2(2, 2), Material = _dustLook }, 420, true, false, false); _heaps = Many(Heap(), 3000, false, true, true); _bars = Many(Barrier(), 1600, false, false, true); _lamps = Many(new SphereMesh { Radius = 0.11f, Height = 0.22f, RadialSegments = 8, Rings = 4, Material = new StandardMaterial3D { AlbedoColor = new Color(1, 0.55f, 0.1f), EmissionEnabled = true, Emission = new Color(1, 0.5f, 0.08f), EmissionEnergyMultiplier = 3 } }, 1600, false, false, false); _cracks = Many(Crack(), 1200, false, false, false); _flameLook = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/dis_flame.gdshader"), RenderPriority = 2 }; _smokeLook = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/dis_smoke.gdshader"), RenderPriority = 3 }; _flames = Many(new QuadMesh { Size = new Vector2(1.5f, 1), CenterOffset = new Vector3(0, 0.45f, 0), Material = _flameLook }, 2400, true, false, false); _smoke = Many(new QuadMesh { Size = new Vector2(2, 2), Material = _smokeLook }, 280, true, false, false); for (int i = 0; i < 2400; i++) _flames.Multimesh.SetInstanceCustomData(i, new Color(-999, 0, 1, 1)); RenderingServer.GlobalShaderParameterSet("scar_box", Vector4.Zero);
        for (int i = 0; i < 420; i++) _dust.Multimesh.SetInstanceCustomData(i, new Color(-999, 0, 1, 1));
        foreach (var b in c.Buildings.Values) if (b.Harm > 0) { _was[b.Id] = b.Harm; if (b.Harm >= 1) _ruins.Add(b); } c.BuildingChanged += Changed; c.BuildingRemoved += b => { if (_ruins.Remove(b)) _again = true; _was.Remove(b.Id); }; c.Shakes += Shake;
    }
    // ------------------------------------------------------------ wildfire

    MultiMeshInstance3D _flames, _smoke; ShaderMaterial _flameLook, _smokeLook; readonly Dictionary<int, (int slot, int n)> _lit = new(), _litHouse = new(); readonly Stack<int> _free = new(); int _scarsFor = -1; ImageTexture _scarTex; Vector2 _scarAt = new(1e9f, 0); readonly List<Vector3> _sources = new(); readonly List<float> _sizes = new(); float _puffs; int _nextPuff;
    static int FlameCards => Gfx.Preset switch { GfxPreset.Low => 300, GfxPreset.Medium => 700, GfxPreset.High => 1500, _ => 2400 }; static int SmokePuffs => Gfx.Preset switch { GfxPreset.Low => 60, GfxPreset.Medium => 110, GfxPreset.High => 190, _ => 280 }; const float PuffLife = 15; public int FlamesUp => _lit.Count + _litHouse.Count;
    void FireStep(float dt)
    {
        if (_c.ScarsVersion == 0 && _scarsFor <= 0) return; var f = _rig.ShownFocus; bool moved = _c.Scars.Count > 0 && new Vector2(f.X, f.Z).DistanceTo(_scarAt) > 3000; if (_scarsFor != _c.ScarsVersion || moved) { _scarsFor = _c.ScarsVersion; using var _lapse = City.Lapse("disaster scars"); Paint(new Vector2(f.X, f.Z)); Front(); }
        if (_c.Trouble is { Kind: Doom.Wildfire } d) { var w = City.WindOf(d.Seed); _flameLook.SetShaderParameter("wind", w); _smokeLook.SetShaderParameter("wind", w); } if (_lit.Count + _litHouse.Count + _nextPuff == 0) return; _clock += _next > 0 ? 0 : dt; _flameLook.SetShaderParameter("clock", _clock); _smokeLook.SetShaderParameter("clock", _clock);
        if (_sources.Count == 0 || _c.Paused) return; int most = SmokePuffs; _puffs += dt * most / PuffLife * Math.Min(1, 0.4f + _sources.Count / 50f); while (_puffs >= 1) { _puffs -= 1; int i = Random.Shared.Next(_sources.Count), k = _nextPuff++ % most; _smoke.Multimesh.SetInstanceTransform(k, new Transform3D(Basis.Identity, _sources[i])); _smoke.Multimesh.SetInstanceCustomData(k, new Color(_clock, Random.Shared.NextSingle(), _sizes[i] * (0.8f + 0.5f * Random.Shared.NextSingle()), PuffLife * (0.8f + 0.4f * Random.Shared.NextSingle()))); _smoke.Multimesh.VisibleInstanceCount = Math.Min(most, _nextPuff); }
    }
    /// <summary>Burned ground for the shaders of land and trees: a square picture, one point for every 16 m, around the fire or around the camera when there is burned land in many places.</summary>
    void Paint(Vector2 cam)
    {
        const int T = City.ScarSide; int tn = W.SimN / T; if (_c.Scars.Count == 0) { RenderingServer.GlobalShaderParameterSet("scar_box", Vector4.Zero); return; } int x0 = 1 << 20, x1 = -1, z0 = x0, z1 = -1; foreach (int k in _c.Scars.Keys) { x0 = Math.Min(x0, k % tn); x1 = Math.Max(x1, k % tn); z0 = Math.Min(z0, k / tn); z1 = Math.Max(z1, k / tn); }
        int side = Math.Max(x1 - x0, z1 - z0) + 1, n = side <= 4 ? 4 : side <= 8 ? 8 : 16; if (side > n) { x0 = Math.Clamp((int)(cam.X / (T * 16)) - n / 2, 0, tn); z0 = Math.Clamp((int)(cam.Y / (T * 16)) - n / 2, 0, tn); } var px = new byte[n * T * n * T * 2]; for (int z = 0; z < n; z++) for (int x = 0; x < n; x++) if (_c.Scars.TryGetValue((z0 + z) * tn + x0 + x, out var t)) for (int j = 0; j < T; j++) for (int i = 0; i < T; i++) { byte v = t[j * T + i]; if (v <= City.Cleared) continue; int at = ((z * T + j) * n * T + x * T + i) * 2; px[at] = v > City.Char ? (byte)200 : (byte)(v * 255 / City.Char); px[at + 1] = v > City.Char ? (byte)(255 - (255 - v) * 40) : (byte)0; }
        var img = Image.CreateFromData(n * T, n * T, false, Image.Format.Rg8, px); if (_scarTex != null && _scarTex.GetWidth() == n * T) _scarTex.Update(img); else { _scarTex = ImageTexture.CreateFromImage(img); RenderingServer.GlobalShaderParameterSet("scar_tex", _scarTex); } _scarAt = cam; RenderingServer.GlobalShaderParameterSet("scar_box", new Vector4(x0 * T * 16, z0 * T * 16, n * T * 16, 1));
    }
    /// <summary>Flames on the squares and houses that burn now. Those that burned before keep theirs, so nothing jumps.</summary>
    void Front()
    {
        const int T = City.ScarSide; int tn = W.SimN / T, most = FlameCards; var cam = _rig.Cam.GlobalPosition; var now = new Dictionary<int, Vector3>(); bool burning = _c.Trouble is { Kind: Doom.Wildfire, Letter: 0 }; if (burning) foreach (var (k, t) in _c.Scars) for (int i = 0; i < t.Length; i++) if (t[i] > City.Char) { float x = (k % tn * T + i % T + 0.5f) * 16, z = (k / tn * T + i / T + 0.5f) * 16; now[(k / tn * T + i / T) * W.SimN + k % tn * T + i % T] = new Vector3(x, _c.Hf.Sample(x, z), z); }
        var fm = _flames.Multimesh; if (_free.Count == 0 && _lit.Count + _litHouse.Count == 0) for (int i = most / 3 - 1; i >= 0; i--) _free.Push(i * 3); void Stop(int slot, int n) { for (int i = 0; i < n; i++) { var c = fm.GetInstanceCustomData(slot + i); c.A = Math.Min(c.A, _clock - c.R + 1.8f); fm.SetInstanceCustomData(slot + i, c); } _free.Push(slot); }
        var houses = burning ? _c.Aflame.ToHashSet() : new HashSet<int>(); foreach (var (c, s) in _lit.ToArray()) if (!now.ContainsKey(c)) { Stop(s.slot, s.n); _lit.Remove(c); } foreach (var (id, s) in _litHouse.ToArray()) if (!houses.Contains(id)) { Stop(s.slot, s.n); _litHouse.Remove(id); }
        void Light(Dictionary<int, (int, int)> to, int key, Func<int, (Vector3 p, float size)> at) { int slot = _free.Pop(); for (int i = 0; i < 3; i++) { var (p, size) = at(i); fm.SetInstanceTransform(slot + i, new Transform3D(Basis.Identity, p)); fm.SetInstanceCustomData(slot + i, new Color(_clock + 0.8f * Random.Shared.NextSingle(), Random.Shared.NextSingle(), size, 1e6f)); } to[key] = (slot, 3); } float R() => Random.Shared.NextSingle() - 0.5f;
        foreach (int id in houses) if (_free.Count > 0 && !_litHouse.ContainsKey(id) && _c.Buildings.TryGetValue(id, out var b)) { float high = Math.Clamp(BuildingFactory.HeightFor(b.Look, b.Spec.Stage), 4, 60); Light(_litHouse, id, i => { var g = b.Ground; var p = g[0].Lerp(g[1], 0.5f + R() * 0.6f).Lerp(g[3].Lerp(g[2], 0.5f), 0.5f + R() * 0.5f); return (new Vector3(p.X, b.Y + high * (0.35f + 0.3f * i), p.Y), 3.5f + 2.5f * Random.Shared.NextSingle()); }); }
        foreach (var (c, p) in now.Where(x => !_lit.ContainsKey(x.Key) && x.Value.DistanceSquaredTo(cam) < 6000f * 6000).OrderBy(x => x.Value.DistanceSquaredTo(cam))) { if (_free.Count == 0) break; Light(_lit, c, _ => { float x = p.X + R() * 15, z = p.Z + R() * 15; return (new Vector3(x, _c.Hf.Sample(x, z) - 0.3f, z), 3.2f + 4.2f * Random.Shared.NextSingle()); }); }
        fm.VisibleInstanceCount = most; _sources.Clear(); _sizes.Clear(); foreach (var p in now.Values) { _sources.Add(p); _sizes.Add(25); } foreach (int id in houses) if (_c.Buildings.TryGetValue(id, out var b)) { _sources.Add(new Vector3(b.Center.X, b.Y + 6, b.Center.Y)); _sizes.Add(13); }
    }

    void Changed(Building b)
    {
        if (b.Harm <= 0 && _was.Count == 0) return; float was = _was.GetValueOrDefault(b.Id); if (b.Harm > was && b.Cause == (byte)Doom.Quake && _left > -20 && !Map && b.Harm >= City.HurtFrom) _bursts.Add((b, new Vector3(b.Center.X, b.Y, b.Center.Y).DistanceTo(_rig.Cam.GlobalPosition))); if (b.Harm > 0) _was[b.Id] = b.Harm; else _was.Remove(b.Id); if (b.Harm >= 1 ? _ruins.Add(b) : _ruins.Remove(b)) _again = true;
    }
    void Shake(float m, float secs, Vector2 at) { var f = _rig.ShownFocus; float g = City.Shaking(m, new Vector2(f.X, f.Z).DistanceTo(at)); _left = _long = secs; _force = Math.Min(1, g * 2.2f); if (g > 0.01f) Sfx.Play("rumble"); }
    /// <summary>Dust where a building gives way: more of it the worse it is hit.</summary>
    readonly List<(Building b, float far)> _bursts = new(); readonly Queue<float> _ends = new(); void Settle()
    {
        if (_bursts.Count == 0) return; while (_ends.Count > 0 && _ends.Peek() < _clock) _ends.Dequeue(); _bursts.Sort((x, y) => x.far.CompareTo(y.far)); foreach (var (b, _) in _bursts) { if (_ends.Count > Puffs - 5) break; Burst(b); } _bursts.Clear();
    }
    void Burst(Building b)
    {
        var p = new Vector3(b.Center.X, b.Y, b.Center.Y); float far = p.DistanceTo(_rig.Cam.GlobalPosition); if (far > 2600) return; int most = Puffs, n = b.Harm >= 1 ? 6 : b.Harm >= City.UnsafeFrom ? 3 : 1; if (far > 900) n = (n + 1) / 2; float high = BuildingFactory.HeightFor(b.Look, b.Spec.Stage), size = Math.Clamp(MathF.Sqrt(Poly.Area(b.Ground)) * (b.Harm >= 1 ? 1.5f : 0.9f), 12, 60);
        for (int i = 0; i < n; i++) { int k = _next++ % most; float s = Random.Shared.NextSingle(); _dust.Multimesh.SetInstanceTransform(k, new Transform3D(Basis.Identity, p + new Vector3((Random.Shared.NextSingle() - 0.5f) * b.Width * 0.5f, b.Harm >= 1 ? high * 0.4f * Random.Shared.NextSingle() : 0, (Random.Shared.NextSingle() - 0.5f) * b.Width * 0.5f))); _dust.Multimesh.SetInstanceCustomData(k, new Color(_clock + s * 1.2f, s, size * (0.7f + 0.5f * s), 6 + 6 * s)); _ends.Enqueue(_clock + 13); } _dust.Multimesh.VisibleInstanceCount = Math.Min(most, Math.Max(_dust.Multimesh.VisibleInstanceCount, _next));
    }
    bool Map => !Visible;

    public override void _Process(double delta)
    {
        if (_c == null) return; float dt = (float)delta; if (_next > 0) { _clock += dt; _dustLook.SetShaderParameter("clock", _clock); }
        if (_left > -20) { _left -= dt; float gone = _long - _left, k = _left <= 0 ? 0 : _force * Math.Min(1, gone / 0.6f) * MathF.Pow(Math.Clamp(_left / _long, 0, 1), 0.7f); _rig.Jolt = !Shakes || k <= 0 ? Vector3.Zero : new Vector3(MathF.Sin(gone * 41) + 0.6f * MathF.Sin(gone * 67 + 1), 0.7f * MathF.Sin(gone * 53 + 2), MathF.Sin(gone * 47 + 4) + 0.6f * MathF.Sin(gone * 71)) * k * 0.0045f * Math.Clamp(_rig.Shown, 30, 1500); }
        FireStep(dt); Settle(); var cam = _rig.ShownFocus; if (_again || _outs != _c.OutsVersion || cam.DistanceSquaredTo(_at) > 350 * 350 && (_ruins.Count > 0 || _c.Outs.Count > 0)) { if ((_sound -= dt) <= 0) { _sound = 0.25f; _again = false; _outs = _c.OutsVersion; _at = cam; Lay(new Vector2(cam.X, cam.Z)); } }
    }

    /// <summary>Puts rubble and barriers where they are needed, around where the player looks.</summary>
    void Lay(Vector2 at)
    {
        using var _lapse = City.Lapse("disaster view"); var mm = _heaps.Multimesh; int n = 0; foreach (var b in _ruins.Where(b => b.Center.DistanceSquaredTo(at) < Near * Near).OrderBy(b => b.Center.DistanceSquaredTo(at)))
        {
            float area = Poly.Area(b.Ground); int k = Math.Clamp((int)(area * 0.8f / 100), 2, 12); var rng = new Random(b.Id); bool burnt = b.Cause == (byte)Doom.Wildfire; for (int i = 0; i < k && n < mm.InstanceCount; i++, n++)
            {
                float u = 0.2f + 0.6f * ((i + rng.NextSingle()) / k), v = 0.22f + 0.56f * rng.NextSingle(); var g = b.Ground; var p = g[0].Lerp(g[1], u).Lerp(g[3].Lerp(g[2], u), v); float s = 0.75f + 0.45f * rng.NextSingle(), tall = b.Spec.Stage >= 5 ? 1.7f : 1;
                mm.SetInstanceTransform(n, new Transform3D(new Basis(Vector3.Up, rng.NextSingle() * 6.28f).Scaled(new Vector3(s, s * tall, s)), new Vector3(p.X, b.Y + 0.02f, p.Y))); float c = burnt ? 0.22f + 0.1f * rng.NextSingle() : 0.62f + 0.28f * rng.NextSingle(); mm.SetInstanceColor(n, new Color(c, c * (burnt ? 0.96f : 0.98f), c * (burnt ? 0.92f : 0.94f)));
            }
        }
        mm.VisibleInstanceCount = n; int bars = 0, cracks = 0; var bm = _bars.Multimesh; var lm = _lamps.Multimesh; var cm = _cracks.Multimesh; foreach (var e in _c.Outs)
        {
            if (!_c.Net.Edges.ContainsKey(e.Id) || e.C.At(e.Length / 2).DistanceSquaredTo(at) > Near * Near) continue; float from = e.CutA + 3, to = e.Length - e.CutB - 3; if (to - from < 2) { from = to = e.Length / 2; }
            foreach (float s in from == to ? new[] { from } : new[] { from, to }) { int w = Math.Max(1, (int)(e.T.Asphalt * 2 / 3)); var d = e.C.Dir(s); var face = new Basis(new Vector3(-d.Y, 0, d.X), Vector3.Up, new Vector3(-d.X, 0, -d.Y)); for (int i = 0; i < w && bars < bm.InstanceCount; i++, bars++) { var p = e.Pos(s, ((i + 0.5f) / w * 2 - 1) * e.T.Asphalt * 0.94f); bm.SetInstanceTransform(bars, new Transform3D(face, p)); lm.SetInstanceTransform(bars, new Transform3D(Basis.Identity, p + Vector3.Up * 1.32f + face.X * 0.85f)); } }
            var luck = new Random(e.Id); for (float s = from + 6; s < to - 4 && cracks < cm.InstanceCount; s += 9 + 14 * luck.NextSingle(), cracks++) { float side = (luck.NextSingle() - 0.5f) * e.T.Asphalt; var d = e.C.Dir(s); float turn = (luck.NextSingle() - 0.5f) * 2.4f; float z = e.Broken && MathF.Abs(s - e.Length / 2) < 14 ? 3 : 1; cm.SetInstanceTransform(cracks, new Transform3D(new Basis(Vector3.Up, MathF.Atan2(-d.Y, d.X) + turn).Scaled(new Vector3(0.8f + 0.5f * luck.NextSingle(), 1, z * (0.8f + luck.NextSingle()))), e.Pos(s, side) + Vector3.Up * 0.05f)); }
        }
        bm.VisibleInstanceCount = lm.VisibleInstanceCount = bars; cm.VisibleInstanceCount = cracks;
    }

    // ------------------------------------------------------------ models, made here

    static ArrayMesh Made(Action<SurfaceTool> draw, Material look) { var t = new SurfaceTool(); t.Begin(Mesh.PrimitiveType.Triangles); draw(t); t.GenerateNormals(); t.SetMaterial(look); return t.Commit(); }
    static void Box(SurfaceTool t, Transform3D x, Vector3 half, Color c) { t.SetSmoothGroup(uint.MaxValue); for (int a = 0; a < 3; a++) for (int s = -1; s <= 1; s += 2) { Vector3 n = Vector3.Zero, u = n, v = n; n[a] = s; u[(a + 1) % 3] = 1; v[(a + 2) % 3] = s; Vector3 P(float i, float j) => x * ((n + u * i + v * j) * half); t.SetColor(c); foreach (var (i, j) in new[] { (-1, -1), (1, 1), (1, -1), (-1, -1), (-1, 1), (1, 1) }) t.AddVertex(P(i, j)); } }
    /// <summary>A heap of broken walls, boards and dust, about 13 m across.</summary>
    static ArrayMesh Heap() => Made(t =>
    {
        var r = new Random(4); float F(float a, float b) => a + (b - a) * r.NextSingle(); t.SetSmoothGroup(uint.MaxValue); const int N = 14; var ring = Enumerable.Range(0, 3).Select(k => Enumerable.Range(0, N).Select(i => { float a = i * MathF.Tau / N, q = (k == 0 ? 6.6f : k == 1 ? 4.2f : 1.8f) * F(0.82f, 1.15f); return new Vector3(MathF.Cos(a) * q, k == 0 ? -0.1f : k == 1 ? F(0.35f, 0.8f) : F(0.8f, 1.5f), MathF.Sin(a) * q); }).ToArray()).ToArray(); var top = new Vector3(0.4f, 1.3f, -0.2f);
        void Tri(Vector3 a, Vector3 b, Vector3 c) { float g = F(0.36f, 0.48f); t.SetColor(new Color(g, g * 0.95f, g * 0.86f)); t.AddVertex(a); t.AddVertex(b); t.AddVertex(c); } for (int i = 0; i < N; i++) { int j = (i + 1) % N; for (int k = 0; k < 2; k++) { Tri(ring[k][i], ring[k + 1][i], ring[k][j]); Tri(ring[k][j], ring[k + 1][i], ring[k + 1][j]); } Tri(ring[2][i], top, ring[2][j]); }
        for (int i = 0; i < 34; i++) { float a = F(0, MathF.Tau), q = MathF.Sqrt(F(0, 1)) * 5.8f, y = 1.35f * MathF.Pow(1 - q / 6.6f, 0.7f); var size = i % 3 == 0 ? new Vector3(F(0.9f, 1.9f), 0.10f, F(0.6f, 1.2f)) : i % 3 == 1 ? new Vector3(F(0.8f, 2.0f), 0.05f, 0.09f) : new Vector3(F(0.2f, 0.55f), F(0.15f, 0.4f), F(0.2f, 0.5f)); var c = i % 3 == 1 ? new Color(0.46f, 0.35f, 0.23f) : r.Next(4) == 0 ? new Color(0.55f, 0.31f, 0.23f) : new Color(1, 0.97f, 0.9f) * F(0.42f, 0.68f); c.A = 1; Box(t, new Transform3D(new Basis(Vector3.Up, F(0, 6.28f)) * new Basis(Vector3.Right, F(-0.55f, 0.55f)) * new Basis(Vector3.Back, F(-0.5f, 0.5f)), new Vector3(MathF.Cos(a) * q, y + 0.12f, MathF.Sin(a) * q)), size, c); }
    }, new StandardMaterial3D { VertexColorUseAsAlbedo = true, Roughness = 0.95f });
    /// <summary>A striped board on two legs, 2.4 m wide.</summary>
    static ArrayMesh Barrier() => Made(t =>
    {
        for (int row = 0; row < 2; row++) for (int i = 0; i < 8; i++) Box(t, new Transform3D(Basis.Identity, new Vector3((i - 3.5f) * 0.3f, 1.0f - row * 0.45f, 0)), new Vector3(0.15f, 0.13f, 0.025f), (i + row) % 2 == 0 ? new Color(0.95f, 0.33f, 0.06f) : new Color(0.93f, 0.93f, 0.9f)); foreach (float x in new[] { -0.85f, 0.85f }) { Box(t, new Transform3D(Basis.Identity, new Vector3(x, 0.6f, 0.04f)), new Vector3(0.035f, 0.6f, 0.035f), new Color(0.5f, 0.5f, 0.5f)); Box(t, new Transform3D(Basis.Identity, new Vector3(x, 0.05f, 0.04f)), new Vector3(0.05f, 0.05f, 0.45f), new Color(0.35f, 0.35f, 0.35f)); }
    }, new StandardMaterial3D { VertexColorUseAsAlbedo = true, Roughness = 0.7f });
    /// <summary>A crack in the asphalt, 8 m long.</summary>
    static ArrayMesh Crack() => Made(t =>
    {
        var r = new Random(9); t.SetColor(new Color(0.02f, 0.018f, 0.016f)); Vector3 l = new(-4, 0, 0), q = l; for (int i = 1; i <= 16; i++) { float x = -4 + i * 0.5f, z = (r.NextSingle() - 0.5f) * 0.9f, w = 0.17f * MathF.Sin(MathF.PI * i / 16f) * (0.5f + r.NextSingle()); Vector3 a = new(x, 0, z - w), b = new(x, 0, z + w); foreach (var p in new[] { l, b, q, l, a, b }) t.AddVertex(p); foreach (var p in new[] { l, q, b, l, b, a }) t.AddVertex(p); l = a; q = b; }
    }, new StandardMaterial3D { VertexColorUseAsAlbedo = true, Roughness = 1, CullMode = BaseMaterial3D.CullModeEnum.Disabled, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded });
}