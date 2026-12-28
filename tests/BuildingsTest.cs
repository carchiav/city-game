using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// Building showcase. Arguments: --out dir, --set name[,name...] (see Sets below), --far (draw far meshes only).
/// Every set is laid out in its own area and photographed.
/// </summary>
public partial class BuildingsTest : Node3D
{
    readonly List<ShotRig.Shot> _shots = new();
    readonly List<(TreeInst t, Vector3 at)> _trees = new();
    readonly List<GeometryInstance3D> _bld = new();
    WorldEnvironment _env; DirectionalLight3D _sun; ProceduralSkyMaterial _sky;
    Vector3 _o; bool _far; readonly Stopwatch _sw = new(); double _genMs; int _genN; long _nearTris, _farTris;

    public override void _Ready()
    {
        if (ShotRig.Arg("full") == "") { DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1600, 900)); }
        BuildingFactory.Init();
        _far = ShotRig.Arg("far") != "";
        _sky = new ProceduralSkyMaterial { SkyTopColor = new Color(0.21f, 0.42f, 0.78f), SkyHorizonColor = new Color(0.68f, 0.78f, 0.88f), GroundBottomColor = new Color(0.22f, 0.21f, 0.19f), GroundHorizonColor = new Color(0.62f, 0.68f, 0.72f), SkyEnergyMultiplier = 1.0f };
        var env = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Sky, Sky = new Sky { SkyMaterial = _sky }, AmbientLightSource = Godot.Environment.AmbientSource.Sky, AmbientLightEnergy = 1.0f, TonemapMode = Godot.Environment.ToneMapper.Aces, TonemapWhite = 6f, TonemapExposure = 0.9f, GlowEnabled = true, GlowIntensity = 0.35f, GlowBloom = 0.0f, FogEnabled = true, FogLightColor = new Color(0.66f, 0.76f, 0.88f), FogDensity = 0.00022f };
        _env = new WorldEnvironment { Environment = env }; AddChild(_env);
        _sun = new DirectionalLight3D { LightEnergy = 1.7f, LightColor = new Color(1f, 0.95f, 0.87f), ShadowEnabled = true, DirectionalShadowMaxDistance = 450, ShadowBias = 0.04f, ShadowNormalBias = 1.2f }; AddChild(_sun); _sun.RotationDegrees = new Vector3(-42, 38, 0);
        var cam = new Camera3D { Far = 6000, Near = 0.3f }; AddChild(cam);

        var ground = new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(9000, 9000) }, Position = new Vector3(0, -0.05f, 0) };
        ground.MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.27f, 0.33f, 0.18f), Roughness = 1 }; AddChild(ground);

        string sets = ShotRig.Arg("set", "houses"); int k = 0;
        foreach (var s in sets.Split(',')) { _o = new Vector3(k++ * 900, 0, 0); RunSet(s); }
        PlantTrees();
        GD.Print($"[gen] {_genN} models, {_genMs / Math.Max(1, _genN):0.0} ms each, near tris avg {_nearTris / Math.Max(1, _genN)}, far tris avg {_farTris / Math.Max(1, _genN)}");
        AddChild(new ShotRig(cam, _shots, ShotRig.Arg("out", "user://shots")));
    }

    // ------------------------------------------------------------ helpers

    static BuildingSpec Sp(Look l, int w, int d, int stage = 4, int wealth = 2, int seed = 0) => new(l, (byte)w, (byte)d, (byte)stage, (byte)wealth, SeedFor(l, seed));
    /// <summary>A seed that lands on the wanted variant.</summary>
    static int SeedFor(Look l, int variant) { int n = BuildingFactory.Variants(l); variant %= n; for (int s = 0; ; s++) if (BuildingFactory.Reduce(new BuildingSpec(l, 1, 1, 1, 1, s)).Seed == variant) return s; }

    static BuildingSpec Civic(Look l, int variant) { var (w, d) = BuildingFactory.CivicSize(l); return Sp(l, w, d, 4, 2, variant); }

    static int Tris(ArrayMesh m) { int n = 0; for (int i = 0; i < m.GetSurfaceCount(); i++) n += m.SurfaceGetArrayIndexLen(i) / 3; return n; }

    /// <summary>Put a lot with its centre at (x, z) relative to the current set, facing +z turned by yaw degrees.</summary>
    MeshInstance3D Place(BuildingSpec s, float x, float z, float yaw = 0, bool far = false, bool trees = true, Vector4 wf = default, Vector4 wb = default, float tint = -1, Vector2 open = default)
    {
        _sw.Restart(); int before = BuildingFactory.Ready; var m = BuildingFactory.GetNow(s); _sw.Stop();
        if (BuildingFactory.Ready > before) { _genMs += _sw.Elapsed.TotalMilliseconds; _genN++; int nt = Tris(m.Near), ft = Tris(m.Far); _nearTris += nt; _farTris += ft; if (ShotRig.Arg("v") != "") GD.Print($"  {s.Look} {s.WidthCells}x{s.DepthCells} st{s.Stage} v{BuildingFactory.Reduce(s).Seed}: near {nt} far {ft} h {m.Height:0.0} {_sw.Elapsed.TotalMilliseconds:0.0} ms, trees {m.Trees.Length}, spots {BuildingFactory.ParkingSpots(s).Length}"); }
        var xf = new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(yaw)), _o + new Vector3(x, 0, z));
        var mi = new MeshInstance3D { Mesh = far || _far ? m.Far : m.Near, Transform = xf }; AddChild(mi); _bld.Add(mi);
        mi.SetInstanceShaderParameter("tint_seed", tint >= 0 ? tint : (x * 0.37f + z * 0.11f) % 10f);
        if (wf != default || wb != default)
        {
            mi.SetInstanceShaderParameter("warp_front", wf); mi.SetInstanceShaderParameter("warp_back", wb); mi.SetInstanceShaderParameter("lot_size", new Vector2(s.WidthCells * 8, s.DepthCells * 8));
            mi.CustomAabb = BuildingFactory.WarpBounds(s, m, wf, wb);
        }
        if (open != default) mi.SetInstanceShaderParameter("open_sides", open);
        if (trees) foreach (var t in m.Trees) _trees.Add((t, xf * BuildingFactory.WarpPoint(s, wf, wb, new Vector3(t.X, 0, t.Z))));
        return mi;
    }

    void Road(float x0, float z0, float x1, float z1, float w = 8f)
    {
        var a = new Vector3(x0, 0, z0); var b = new Vector3(x1, 0, z1); var mid = _o + (a + b) / 2; float len = (b - a).Length(), yaw = MathF.Atan2(-(z1 - z0), x1 - x0);
        void Strip(float width, float y, Color c, float off) { var m = new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(len, 0.1f, width) }, MaterialOverride = new StandardMaterial3D { AlbedoColor = c, Roughness = 0.95f } }; m.Basis = new Basis(Vector3.Up, yaw); m.Position = mid + m.Basis.Z * off + Vector3.Up * y; AddChild(m); }
        Strip(w, -0.04f, new Color(0.17f, 0.17f, 0.18f), 0); Strip(2.4f, 0.02f, new Color(0.46f, 0.45f, 0.43f), w / 2 + 1.2f); Strip(2.4f, 0.02f, new Color(0.46f, 0.45f, 0.43f), -w / 2 - 1.2f);
        for (float t = -len / 2 + 2; t < len / 2; t += 6) { var m = new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(2.5f, 0.1f, 0.12f) }, MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.7f, 0.7f, 0.68f) } }; m.Basis = new Basis(Vector3.Up, yaw); m.Position = mid + m.Basis.X * t + Vector3.Up * -0.03f; AddChild(m); }
    }

    /// <summary>Stand-in trees (the real ones belong to the environment module).</summary>
    void PlantTrees()
    {
        var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); var rnd = new Random(5);
        void Blob(Vector3 c, float r, Color col)
        {
            var s = new SphereMesh { Radius = r, Height = r * 1.7f, RadialSegments = 10, Rings = 5 }; var arr = s.GetMeshArrays(); var v = arr[(int)Mesh.ArrayType.Vertex].AsVector3Array(); var idx = arr[(int)Mesh.ArrayType.Index].AsInt32Array();
            var j = v.Select(q => { float h = MathF.Sin(q.X * 91 + q.Y * 57 + q.Z * 33 + c.X * 9); return q * (1 + 0.16f * h); }).ToArray();
            foreach (int i in idx) { st.SetColor(col * (0.75f + 0.35f * (j[i].Y / r))); st.SetNormal(v[i].Normalized()); st.AddVertex(c + j[i]); }
        }
        var g = new Color(0.16f, 0.24f, 0.09f); Blob(new(0, 0.66f, 0), 0.27f, g); Blob(new(0.16f, 0.52f, 0.05f), 0.2f, g * 0.9f); Blob(new(-0.14f, 0.5f, 0.1f), 0.21f, g * 1.1f); Blob(new(0.02f, 0.5f, -0.16f), 0.2f, g); Blob(new(-0.05f, 0.82f, 0.02f), 0.17f, g * 1.1f);
        var tr = new CylinderMesh { TopRadius = 0.015f, BottomRadius = 0.028f, Height = 0.5f, RadialSegments = 6, Rings = 1 }.GetMeshArrays(); var tv = tr[(int)Mesh.ArrayType.Vertex].AsVector3Array(); var tn = tr[(int)Mesh.ArrayType.Normal].AsVector3Array();
        foreach (int i in tr[(int)Mesh.ArrayType.Index].AsInt32Array()) { st.SetColor(new Color(0.2f, 0.15f, 0.11f)); st.SetNormal(tn[i]); st.AddVertex(tv[i] + new Vector3(0, 0.25f, 0)); }
        st.Index(); var mesh = st.Commit(); mesh.SurfaceSetMaterial(0, new StandardMaterial3D { VertexColorUseAsAlbedo = true, Roughness = 1 });
        if (_trees.Count == 0) return;
        var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh, InstanceCount = _trees.Count };
        for (int i = 0; i < _trees.Count; i++) { var (t, p) = _trees[i]; float w = t.Kind == 3 ? 0.6f : 0.9f; mm.SetInstanceTransform(i, new Transform3D(new Basis(Vector3.Up, t.Rot).Scaled(new Vector3(t.Height * w, t.Height, t.Height * w)), p)); }
        AddChild(new MultiMeshInstance3D { Multimesh = mm });
    }

    void Shot(string name, Vector3 from, Vector3 to, float fov = 45, bool night = false) { var o = _o; _shots.Add(new ShotRig.Shot(name, o + from, o + to, fov, () => Night(night))); }
    void Night(bool on)
    {
        RenderingServer.GlobalShaderParameterSet("night", on ? 1f : 0f); Gfx.Night = on ? 1 : 0;
        _sun.LightEnergy = on ? 0.06f : 1.7f; _sun.LightColor = on ? new Color(0.6f, 0.7f, 1f) : new Color(1f, 0.95f, 0.87f); _sky.SkyEnergyMultiplier = on ? 0.035f : 1f; _sky.GroundEnergyMultiplier = on ? 0.02f : 1f;
        _env.Environment.FogLightEnergy = on ? 0.02f : 1f; _env.Environment.GlowIntensity = on ? 0.9f : 0.35f;
    }

    /// <summary>A row of lots facing the camera, one photo.</summary>
    void Sheet(string name, float z, params BuildingSpec[] specs)
    {
        float total = specs.Sum(s => s.WidthCells * 8f + 5) - 5, x = -total / 2, maxD = specs.Max(s => s.DepthCells * 8f), hTop = 0;
        foreach (var s in specs) { float w = s.WidthCells * 8f; Place(s, x + w / 2, z - s.DepthCells * 4f); hTop = MathF.Max(hTop, BuildingFactory.GetNow(s).Height); x += w + 5; }
        float dist = MathF.Max(total * 0.60f, (hTop + 10) * 1.35f) + 6; Shot(name, new(-dist * 0.28f, dist * 0.42f + hTop * 0.25f, z + dist * 0.70f), new(-total * 0.015f, hTop * 0.36f, z - maxD * 0.45f), 40);
    }

    /// <summary>Two blocks of buildings that touch, seen the way a player sees them.</summary>
    void Street()
    {
        Look[] res = { Look.WalkUp, Look.RowHouse, Look.WalkUp, Look.RowHouse, Look.RowHouse, Look.CourtyardApartment, Look.LiveWork, Look.WalkUp }, com = { Look.MixedUse, Look.OfficeLow, Look.MixedUse, Look.LiveWork, Look.MixedUse, Look.Hotel, Look.MixedUse, Look.OfficeLow };
        var rnd = new Random(7);
        void Row(Look[] set, float z, float yaw, int seed, float length)
        {
            float x = -length / 2; for (int i = 0; x < length / 2 - 8; i++)
            {
                var l = set[(i + seed) % set.Length]; var (a, b, c, d) = BuildingFactory.SizeRange(l); int left = (int)((length / 2 - x) / 8), w = Math.Min(rnd.Next(a, b + 1), left); if (w < a) { l = l is Look.OfficeLow or Look.Hotel ? Look.MixedUse : Look.RowHouse; w = 1; (a, b, c, d) = BuildingFactory.SizeRange(l); }
                int dep = Math.Clamp(4, c, d); Place(new BuildingSpec(l, (byte)w, (byte)dep, (byte)(3 + rnd.Next(4)), (byte)(1 + rnd.Next(3)), rnd.Next(10000)), yaw == 0 ? x + w * 4 : -(x + w * 4), yaw == 0 ? z - dep * 4 : z + dep * 4, yaw); x += w * 8;
            }
        }
        const float half = 6.4f; Road(-130, 0, 130, 0); Row(res, -half, 0, 0, 208); Row(com, half, 180, 0, 208); Road(-130, -78, 130, -78); Row(res, -78 + half, 180, 3, 208); Row(com, -78 - half, 0, 3, 208);
        Shot("st_air", new(-70, 62, 62), new(-5, 4, -22), 45); Shot("st_low", new(62, 26, 34), new(-10, 6, -20), 45); Shot("st_eye1", new(-60, 1.8f, 3.4f), new(20, 7, -9), 62); Shot("st_eye2", new(66, 1.8f, -3.4f), new(-20, 7, 9), 62); Shot("st_top", new(0, 150, 60), new(0, 0, -30), 45); Shot("st_far", new(-150, 170, 210), new(0, 0, -30), 32); Shot("st_night", new(-70, 62, 62), new(-5, 4, -22), 45, true); Shot("st_nighteye", new(66, 1.8f, -3.4f), new(-20, 7, 9), 62, true);
    }

    /// <summary>Asks for many models at once through Get, as the game does, and checks each against the same lot built here.</summary>
    static void Background()
    {
        var specs = new List<BuildingSpec>(); foreach (Look l in Enum.GetValues<Look>()) if (l != Look.Count) for (int v = 0; v < 3; v++) { var (a, _, c, _) = BuildingFactory.SizeRange(l); specs.Add(Sp(l, a, c, 4, 2, v)); }
        var sw = Stopwatch.StartNew(); double call = 0; int nulls = 0; foreach (var s in specs) { double t0 = sw.Elapsed.TotalMilliseconds; if (BuildingFactory.Get(s) == null) nulls++; call = Math.Max(call, sw.Elapsed.TotalMilliseconds - t0); }
        while (specs.Any(s => BuildingFactory.Get(s) == null) && sw.Elapsed.TotalSeconds < 40) System.Threading.Thread.Sleep(5); double done = sw.Elapsed.TotalMilliseconds;
        var near = new MeshBuf(); var far = new MeshBuf(); int wrong = 0, missing = 0; foreach (var s in specs) { var m = BuildingFactory.Get(s); if (m == null) { missing++; continue; } var q = BuildingFactory.Reduce(s); new Lot(q, q.Seed, near, far).Build(); if (Tris(m.Near) != near.Indices / 3 || Tris(m.Far) != far.Indices / 3) wrong++; }
        GD.Print($"[async] {specs.Count} models asked for, {nulls} not ready at first, slowest Get {call:0.00} ms, all ready after {done:0} ms, missing {missing}, different from the direct build {wrong}");
    }

    /// <summary>Builds every growable look in every size up to two cells past its range and reports anything that breaks or leaves the lot.</summary>
    void Sizes()
    {
        var near = new MeshBuf(); var far = new MeshBuf(); var sw = new Stopwatch(); int total = 0;
        foreach (Look l in Enum.GetValues<Look>())
        {
            if (l == Look.Count || l >= Look.CoalPlant && l <= Look.BusDepot || l >= Look.DogPark && l < Look.GardenApartment) continue;
            var (a, b, c, d) = BuildingFactory.SizeRange(l); int n = 0, bad = 0, maxN = 0, maxF = 0, inN = 0, inF = 0, trees = 0, spots = 0; double ms = 0; float front = 0, side = 0, back = 0, q0 = 0.12f; string where = "", worst = "", wn = "", first = "";
            for (int w = a; w <= b + 2; w++) for (int dep = c; dep <= d + 2; dep++) for (int st = 1; st <= 8; st += 3) for (int v = 0; v < BuildingFactory.Variants(l); v++)
                        {
                            var s = BuildingFactory.Reduce(Sp(l, w, dep, st, 1 + v % 3, v)); var lot = new Lot(s, s.Seed, near, far); n++; total++; sw.Restart();
                            try { lot.Build(); } catch (Exception e) { bad++; if (first == "") first = $"{w}x{dep} st{st} v{v}: {e.GetType().Name} {e.StackTrace?.Split((char)10).FirstOrDefault()?.Trim()}"; continue; }
                            ms = Math.Max(ms, sw.Elapsed.TotalMilliseconds); var bb = near.Bounds(); if (!bb.IsFinite()) { bad++; first = $"{w}x{dep} v{v}: not finite"; }
                            float f = bb.End.Z - dep * 4f, r = -bb.Position.Z - dep * 4f, q = MathF.Max(bb.End.X, -bb.Position.X) - w * 4f; if (MathF.Max(f, MathF.Max(r, q)) > MathF.Max(front, MathF.Max(side, back))) worst = $"{w}x{dep} st{st} v{v}"; front = MathF.Max(front, f); side = MathF.Max(side, q); back = MathF.Max(back, r);
                            if (near.Indices / 3 > maxN) { maxN = near.Indices / 3; wn = $"{w}x{dep} st{st} v{v}"; } maxF = Math.Max(maxF, far.Indices / 3); if (w <= b && dep <= d) { inN = Math.Max(inN, near.Indices / 3); inF = Math.Max(inF, far.Indices / 3); }
                            if (q > q0) { q0 = q; for (int i = 0; i < near.Verts; i++) if (MathF.Abs(near.P[i].X) - w * 4f > q - 0.01f) { where = $"{w}x{dep} st{st} v{v} at {near.P[i]} normal {near.N[i]} tex {(Tex)near.C0[i * 4 + 3]}"; break; } } trees += lot.Trees.Count(t => MathF.Abs(t.X) > w * 4f || MathF.Abs(t.Z) > dep * 4f); spots += lot.Spots.Count(p => MathF.Abs(p.Pos.X) > w * 4f || MathF.Abs(p.Pos.Z) > dep * 4f);
                        }
            GD.Print($"  {l}: {n} lots, broken {bad}, past the lot line front {front:0.00} side {side:0.00} back {back:0.00} ({worst}), near max {maxN} ({wn}), far max {maxF}, inside the range near {inN} far {inF}, trees out {trees}, cars out {spots}, slowest {ms:0.0} ms {first} {where}");
        }
        GD.Print($"[sizes] {total} lots");
    }

    /// <summary>Fit a lot to four corners on the ground (x, z), named as seen from the street it faces.</summary>
    MeshInstance3D Fit(BuildingSpec s, Vector2 fl, Vector2 fr, Vector2 bl, Vector2 br, Vector2 open = default)
    {
        var c = (fl + fr + bl + br) / 4; var f = ((fl + fr) - (bl + br)).Normalized(); float yaw = MathF.Atan2(f.X, f.Y), hw = s.WidthCells * 4f, hd = s.DepthCells * 4f; var ax = new Vector2(f.Y, -f.X);
        Vector2 L(Vector2 p, float x, float z) => new((p - c).Dot(ax) - x, (p - c).Dot(f) - z); Vector2 a = L(fl, -hw, hd), b = L(fr, hw, hd), d = L(bl, -hw, -hd), e = L(br, hw, -hd);
        return Place(s, c.X, c.Y, Mathf.RadToDeg(yaw), wf: new(a.X, a.Y, b.X, b.Y), wb: new(d.X, d.Y, e.X, e.Y), open: open);
    }

    /// <summary>A quarter-circle street with lots on both sides. The road centre line has radius r; lot fronts are 6.4 m from it.</summary>
    void Arc(Vector2 c, float r, Look[] outer, Look[] inner, int depth, int wealth)
    {
        Vector2 At(float a, float q) => c + new Vector2(MathF.Cos(a), MathF.Sin(a)) * q; const int seg = 18; for (int i = 0; i < seg; i++) { Vector2 p = At(MathF.PI / 2 * (i - 0.1f) / seg, r), q = At(MathF.PI / 2 * (i + 1.1f) / seg, r); Road(p.X, p.Y, q.X, q.Y); }
        for (int side = 0; side < 2; side++)
        {
            var set = side == 0 ? outer : inner; float rf = side == 0 ? r + 6.4f : r - 6.4f, rb = side == 0 ? rf + depth * 8 : MathF.Max(1.5f, rf - depth * 8); int cells = BuildingFactory.SizeRange(set[0]).minW, n = (int)(MathF.PI / 2 * rf / (cells * 8));
            for (int i = 0; i < n; i++)
            {
                float a = MathF.PI / 2 * i / n, b = MathF.PI / 2 * (i + 1) / n; var s = Sp(set[i % set.Length], cells, depth, 5, wealth, i); if (side == 0) Fit(s, At(a, rf), At(b, rf), At(a, rb), At(b, rb)); else Fit(s, At(b, rf), At(a, rf), At(b, rb), At(a, rb));
            }
        }
    }

    /// <summary>Lots in a row that touch, from x0 to the right (yaw 0) or to the left (yaw 180), fronts on z.</summary>
    void Line(float x0, float z, float yaw, params BuildingSpec[] specs)
    {
        float x = x0, k = yaw == 0 ? 1 : -1; foreach (var s in specs) { Place(s, x + k * s.WidthCells * 4, z - k * s.DepthCells * 4, yaw); x += k * s.WidthCells * 8; }
    }

    // ------------------------------------------------------------ sets

    void RunSet(string set)
    {
        switch (set)
        {
            case "between": // the sizes between a block and a skyscraper, as they stand in a dense zone
                for (int r = 0; r < 2; r++) { Sheet("mid" + r, -r * 420, Enumerable.Range(r * 3, 3).Select(i => Sp(Look.ApartmentMid, 4 + i % 2, 5, 5 + i % 3, 2, i) with { Park = 1 }).ToArray()); Sheet("mixed" + r, -r * 420 - 1500, Enumerable.Range(r * 3, 3).Select(i => Sp(Look.MixedTall, 3 + i % 2, 5, 5 + i % 3, 2, i) with { Park = 1 }).ToArray()); Sheet("block" + r, -r * 420 - 3000, Enumerable.Range(r * 3, 3).Select(i => Sp(Look.OfficeBlock, 4 + i % 2, 5, 4 + i % 3, 2, i) with { Park = 1 }).ToArray()); Sheet("high" + r, -r * 420 - 4500, Enumerable.Range(r * 3, 3).Select(i => Sp(Look.OfficeHigh, 4 + i % 2, 5, 6 + i % 2, 2, i) with { Park = 1 }).ToArray()); } break;
            case "cityserv":
                Sheet("serv1", 0, Civic(Look.CitySchool, 0), Civic(Look.CityHighSchool, 0), Civic(Look.CityCollege, 0)); Sheet("serv2", -420, Civic(Look.PolicePost, 0), Civic(Look.FireHouse, 0), Civic(Look.HealthCenter, 0), Civic(Look.BranchLibrary, 0)); Shot("servback", new(30, 90, -130), new(0, 6, -20), 45); Sheet("serv3", -900, Civic(Look.CitySchool, 1), Civic(Look.CityHighSchool, 2), Civic(Look.PolicePost, 1), Civic(Look.FireHouse, 1), Civic(Look.HealthCenter, 2), Civic(Look.BranchLibrary, 2)); break;
            case "wealth": { int q = 0; foreach (var (l, w, d) in new[] { (Look.SmallHouse, 2, 4), (Look.Duplex, 2, 4), (Look.Triplex, 2, 4), (Look.Fourplex, 2, 4), (Look.CottageCourt, 4, 5), (Look.GardenApartment, 6, 6), (Look.RowHouse, 1, 4), (Look.CourtyardApartment, 4, 5), (Look.WalkUp, 3, 4), (Look.LiveWork, 1, 3), (Look.ShopSmall, 2, 3), (Look.MixedUse, 3, 4) }) { Sheet($"w{q:00}{l}", -q * 400, Enumerable.Range(0, w > 3 ? 3 : 6).Select(i => Sp(l, w, d, 3, w > 3 ? i + 1 : i / 2 + 1, w > 3 ? 1 : i % 2 + 1)).ToArray()); q++; } Sheet("w20House", -6000, Sp(Look.CottageLow, 2, 4, 2, 1, 0), Sp(Look.CottageLow, 2, 4, 2, 1, 3), Sp(Look.House, 2, 4, 5, 2, 0), Sp(Look.House, 2, 4, 5, 2, 3), Sp(Look.House, 3, 4, 5, 3, 0), Sp(Look.House, 3, 4, 5, 3, 3)); break; }
            case "unique": { int q = 0; foreach (var gr in Special.Unique.GroupBy(d => d.Group)) for (int a = 0; a < gr.Count(); a += 3) { Sheet($"u{q}", -q * 700, gr.Skip(a).Take(3).Select(d => Sp(d.Look, d.W, d.D)).ToArray()); q++; } break; }
            case "rare": { int q = 0; foreach (var d in Special.All.Where(d => d.Rare)) { Sheet($"r{q:00}", -q * 300, Enumerable.Range(0, 3).Select(v => Sp(d.Look, v == 0 ? d.W : v == 1 ? d.MaxW : (d.W + d.MaxW) / 2, v == 2 ? d.MaxD - 1 : d.D + 1, 4, 2, v)).ToArray()); q++; } break; }
            case "police": Sheet("hq", 0, Civic(Look.PoliceHQ, 0), Civic(Look.PoliceHQ, 1), Civic(Look.PoliceHQ, 2), Civic(Look.PolicePost, 0)); Shot("hqback", new(20, 70, -120), new(-10, 8, -20), 45); break;
            case "garage":
                { var l = new[] { Look.WalkUp, Look.ApartmentSlab, Look.ApartmentTower, Look.OfficeMid }; Sheet("ga", 0, l.Select((k, i) => Sp(k, 4, 5, 4, 2, i) with { Park = 1 }).ToArray()); Shot("gaback", new(20, 85, -120), new(0, 5, -22), 45); Shot("gaclose", new(-60, 9, 34), new(-52, 3, -10), 42); var m = new[] { Look.WalkUp, Look.CourtyardApartment, Look.MixedUse, Look.OfficeLow }; Sheet("sm", -600, m.Select((k, i) => Sp(k, 4, 6, 3, 2, i) with { Park = 2 }).ToArray()); Shot("smback", new(20, 85, -740), new(0, 2, -628), 45); break; }
            case "houses":
                Sheet("h1", 0, Enumerable.Range(0, 4).Select(i => Sp(Look.House, 2, 4, 5, 2, i)).ToArray());
                Sheet("h2", -120, Enumerable.Range(4, 4).Select(i => Sp(Look.House, 2, 4, 5, 2, i)).ToArray());
                Sheet("h3", -240, Enumerable.Range(0, 4).Select(i => Sp(Look.House, 3, 4, 5, 3, i + 1)).ToArray());
                Sheet("h4", -360, Enumerable.Range(0, 5).Select(i => Sp(Look.CottageLow, 2, 3, 2, 1, i)).ToArray());
                Shot("h1_eye", new(-20, 1.7f, 9), new(-6, 3f, -10), 60); Shot("h1_close", new(-34, 2.2f, 2), new(-28, 2.5f, -8), 55);
                break;
            case "row":
                Sheet("r1", 0, Enumerable.Range(0, 8).Select(i => Sp(Look.RowHouse, 1, 4, 5, 2, i)).ToArray());
                Sheet("r2", -200, Enumerable.Range(0, 8).Select(i => Sp(Look.LiveWork, 1, 3, 3, 2, i)).ToArray());
                Sheet("r3", -400, Sp(Look.WalkUp, 2, 4, 4, 1, 1), Sp(Look.WalkUp, 3, 4, 6, 2, 0), Sp(Look.WalkUp, 4, 4, 8, 2, 2), Sp(Look.WalkUp, 3, 4, 6, 3, 5));
                break;
            case "middle":
                Sheet("d1", 0, Enumerable.Range(0, 4).Select(i => Sp(Look.Duplex, 2, 4, 3, 2, i)).ToArray()); Sheet("d2", -200, Enumerable.Range(4, 4).Select(i => Sp(Look.Duplex, 2, 4, 3, 1 + i % 3, i)).ToArray());
                Sheet("t1", -400, Enumerable.Range(0, 5).Select(i => Sp(Look.Triplex, 2, 4, 3, 1 + i % 3, i)).ToArray()); Sheet("f1", -600, Enumerable.Range(0, 5).Select(i => Sp(Look.Fourplex, i == 1 ? 3 : 2, 4, 3, 1 + i % 3, i)).ToArray());
                Sheet("cc1", -800, Sp(Look.CottageCourt, 4, 4, 3, 1, 0), Sp(Look.CottageCourt, 5, 5, 3, 2, 1), Sp(Look.CottageCourt, 6, 6, 3, 3, 2)); Sheet("ca1", -1000, Sp(Look.CourtyardApartment, 4, 4, 2, 1, 0), Sp(Look.CourtyardApartment, 5, 5, 3, 2, 1), Sp(Look.CourtyardApartment, 6, 5, 5, 3, 2), Sp(Look.CourtyardApartment, 5, 4, 3, 2, 3));
                break;
            case "glass": // the modern towers of a main downtown, every outline as offices and as homes
                { static BuildingSpec G(Look l, int w, int stage, int kind) { for (int s = 0; ; s++) { var q = new BuildingSpec(l, (byte)w, 5, (byte)stage, 2, s, 1, 1); var r = BuildingFactory.Reduce(q); if (r.Core == 1 && r.Seed == kind) return q; } }
                  for (int r = 0; r < 2; r++) Sheet("glass" + r, -r * 700, Enumerable.Range(r * 4, 4).Select(i => G(i % 3 == 2 ? Look.OfficeTower : Look.OfficeHigh, 5, 5 + i % 3, i)).ToArray()); Sheet("glasshome", -1400, Enumerable.Range(0, 4).Select(i => G(Look.ApartmentTower, 4, 4, i * 2 + 1)).ToArray());
                  Shot("glass0_foot", new(-60, 3f, 40), new(-20, 14f, -10), 60); break; }
            case "towers":
                Sheet("at1", 0, Enumerable.Range(0, 3).Select(i => Sp(Look.ApartmentTower, 4 + i % 2, 5, 2 + i, 2, i)).ToArray()); Sheet("at2", -400, Enumerable.Range(3, 3).Select(i => Sp(Look.ApartmentTower, 4 + i % 2, 5, i - 1, 2, i)).ToArray());
                Shot("at1_foot", new(-44, 3f, 30), new(-10, 9f, -6), 60); Shot("at1_top", new(-40, 95, 60), new(4, 66, -20), 40);
                break;
            case "shops":
                Sheet("s1", 0, Enumerable.Range(0, 8).Select(i => Sp(Look.ShopSmall, i % 3 == 0 ? 2 : 1, 3, i % 2 == 0 ? 2 : 6, 1 + i % 3, i)).ToArray()); Sheet("s2", -250, Sp(Look.MixedUse, 1, 3, 2, 2, 0), Sp(Look.MixedUse, 2, 3, 3, 2, 1), Sp(Look.MixedUse, 3, 4, 5, 2, 2), Sp(Look.MixedUse, 2, 3, 7, 3, 3), Sp(Look.MixedUse, 2, 4, 4, 1, 4), Sp(Look.MixedUse, 3, 4, 8, 3, 6), Sp(Look.MixedUse, 2, 3, 4, 2, 7));
                Sheet("s3", -500, Sp(Look.Diner, 4, 4, 2, 2, 0), Sp(Look.Diner, 4, 5, 2, 2, 1), Sp(Look.Diner, 5, 5, 2, 2, 5)); Sheet("s4", -750, Sp(Look.StripMall, 7, 5, 2, 2, 0), Sp(Look.StripMall, 9, 6, 6, 2, 1)); Shot("s1_eye", new(-20, 1.7f, 9), new(-8, 3f, -6), 60);
                break;
            case "offices":
                Sheet("o1", 0, Sp(Look.OfficeSmall, 2, 3, 2, 2, 0), Sp(Look.OfficeSmall, 3, 4, 5, 2, 1), Sp(Look.OfficeSmall, 3, 4, 2, 2, 2), Sp(Look.OfficeSmall, 2, 4, 5, 2, 3)); Sheet("o2", -250, Sp(Look.OfficeLow, 3, 4, 1, 2, 0), Sp(Look.OfficeLow, 4, 4, 4, 2, 1), Sp(Look.OfficeLow, 5, 5, 6, 3, 2), Sp(Look.OfficeLow, 3, 3, 8, 2, 3), Sp(Look.OfficeLow, 5, 5, 5, 3, 4));
                Sheet("o2b", -420, Sp(Look.OfficeLow, 4, 4, 5, 2, 5), Sp(Look.OfficeLow, 3, 4, 3, 2, 6), Sp(Look.OfficeLow, 5, 4, 7, 2, 7)); Sheet("o3", -700, Enumerable.Range(0, 3).Select(i => Sp(Look.OfficeMid, 3 + i % 3, 4, 2 + i, 2, i)).ToArray()); Sheet("o3b", -900, Enumerable.Range(3, 3).Select(i => Sp(Look.OfficeMid, 3 + i % 3, 4, i, 2, i)).ToArray()); Sheet("o4", -1150, Enumerable.Range(0, 3).Select(i => Sp(Look.OfficeTower, 4 + i, 5, 3, 3, i)).ToArray()); Sheet("o4b", -2300, Enumerable.Range(3, 3).Select(i => Sp(Look.OfficeTower, 4 + i % 3, 5, 3, 3, i)).ToArray()); Sheet("o5", -1400, Sp(Look.OfficePark, 5, 5, 2, 2, 0), Sp(Look.OfficePark, 7, 6, 7, 2, 1), Sp(Look.OfficePark, 6, 5, 4, 2, 2)); Sheet("o6", -1700, Sp(Look.Hotel, 3, 4, 2, 2, 0), Sp(Look.Hotel, 4, 4, 4, 2, 1), Sp(Look.Hotel, 4, 5, 5, 3, 2)); Sheet("o6b", -2000, Sp(Look.Hotel, 5, 4, 3, 2, 3), Sp(Look.Hotel, 5, 5, 4, 3, 4), Sp(Look.Hotel, 3, 4, 2, 3, 5));
                break;
            case "industry":
                Sheet("i1", 0, Sp(Look.Workshop, 3, 3, 2, 2, 0), Sp(Look.Workshop, 4, 4, 5, 2, 1), Sp(Look.Workshop, 5, 5, 8, 2, 2)); Sheet("i2", -200, Sp(Look.Warehouse, 5, 6, 2, 2, 0), Sp(Look.Warehouse, 8, 7, 6, 2, 1)); Sheet("i3", -400, Sp(Look.LightFactory, 4, 4, 2, 2, 0), Sp(Look.LightFactory, 6, 5, 4, 2, 1), Sp(Look.LightFactory, 7, 6, 7, 2, 2));
                Sheet("i4", -620, Sp(Look.FlexIndustrial, 3, 3, 2, 2, 0), Sp(Look.FlexIndustrial, 6, 4, 4, 2, 1), Sp(Look.FlexIndustrial, 5, 4, 4, 2, 2)); Sheet("i5", -840, Sp(Look.Distribution, 6, 5, 2, 2, 0), Sp(Look.Distribution, 9, 6, 7, 2, 1)); Sheet("i6", -1060, Sp(Look.TechCampus, 5, 5, 2, 2, 0), Sp(Look.TechCampus, 8, 7, 6, 2, 1));
                break;
            case "services":
                Sheet("c1", 0, Civic(Look.PoliceStation, 0), Civic(Look.FireStation, 0), Civic(Look.Clinic, 0)); Sheet("c2", -300, Civic(Look.Hospital, 0), Civic(Look.ElementarySchool, 0)); Sheet("c3", -700, Civic(Look.HighSchool, 0), Civic(Look.College, 0)); Sheet("c4", -1100, Civic(Look.Library, 0), Civic(Look.Library, 1), Civic(Look.Library, 2));
                break;
            case "culture":
                Sheet("c5", 0, Civic(Look.CityHall, 0), Civic(Look.CityHall, 2)); Sheet("c6", -300, Civic(Look.Museum, 0), Civic(Look.Museum, 1)); Sheet("c7", -700, Civic(Look.Stadium, 0)); Sheet("c8", -1100, Civic(Look.BusDepot, 0));
                break;
            case "utility":
                Sheet("u1", 0, Civic(Look.CoalPlant, 0)); Sheet("u2", -500, Civic(Look.GasPlant, 0), Civic(Look.Incinerator, 0)); Sheet("u3", -900, Civic(Look.WindTurbine, 0), Civic(Look.SolarFarm, 0)); Sheet("u4", -1400, Civic(Look.WaterPump, 0), Civic(Look.WaterTower, 0), Civic(Look.WaterTower, 1), Civic(Look.WaterTower, 2)); Sheet("u5", -1800, Civic(Look.Landfill, 0));
                break;
            case "parks":
                Sheet("p1", 0, Civic(Look.SmallPark, 0), Civic(Look.Playground, 0), Civic(Look.Plaza, 0)); Sheet("p2", -300, Civic(Look.LargePark, 0)); Sheet("p3", -600, Civic(Look.SportsField, 0)); Sheet("p4", -900, Civic(Look.DogPark, 0), Civic(Look.CommunityGarden, 0)); Sheet("p5", -1200, Civic(Look.SportsCourts, 0), Civic(Look.SkatePark, 0)); Sheet("p6", -1500, Civic(Look.LinearPark, 0), Civic(Look.WaterfrontPark, 0)); Sheet("p7", -1800, Civic(Look.NatureReserve, 0));
                break;
            case "walk":
                Sheet("w1", 0, Sp(Look.WalkUp, 2, 4, 3, 2, 0), Sp(Look.WalkUp, 3, 4, 4, 2, 1), Sp(Look.WalkUp, 2, 4, 6, 2, 2), Sp(Look.WalkUp, 4, 4, 5, 2, 3)); Sheet("w2", -200, Sp(Look.WalkUp, 4, 4, 6, 1, 4), Sp(Look.WalkUp, 2, 3, 5, 2, 5), Sp(Look.WalkUp, 3, 5, 8, 2, 6), Sp(Look.WalkUp, 3, 4, 7, 3, 7));
                Sheet("w3", -420, Sp(Look.MixedUse, 1, 3, 3, 2, 0), Sp(Look.MixedUse, 2, 4, 5, 2, 1), Sp(Look.MixedUse, 3, 4, 4, 2, 2), Sp(Look.MixedUse, 2, 4, 6, 3, 3), Sp(Look.MixedUse, 1, 4, 8, 2, 4)); Sheet("w4", -640, Sp(Look.MixedUse, 3, 4, 6, 2, 5), Sp(Look.MixedUse, 4, 4, 5, 2, 6), Sp(Look.MixedUse, 3, 4, 8, 3, 7));
                Shot("w3_eye", new(-20, 1.7f, -411), new(-4, 5f, -424), 62);
                break;
            case "slab":
                Sheet("as1", 0, Sp(Look.ApartmentSlab, 3, 4, 2, 1, 0), Sp(Look.ApartmentSlab, 4, 4, 5, 2, 1), Sp(Look.ApartmentSlab, 6, 4, 8, 3, 2)); Sheet("as2", -250, Sp(Look.ApartmentSlab, 4, 5, 4, 2, 3), Sp(Look.ApartmentSlab, 5, 4, 6, 2, 4), Sp(Look.ApartmentSlab, 4, 4, 3, 2, 5));
                Sheet("ca1", -500, Sp(Look.CourtyardApartment, 4, 4, 2, 1, 0), Sp(Look.CourtyardApartment, 5, 5, 3, 2, 1), Sp(Look.CourtyardApartment, 6, 5, 5, 3, 3)); Sheet("ca2", -750, Sp(Look.CourtyardApartment, 5, 4, 4, 2, 2), Sp(Look.CourtyardApartment, 5, 6, 3, 2, 4), Sp(Look.CourtyardApartment, 4, 5, 5, 2, 7)); Sheet("lw1", -1000, Enumerable.Range(0, 8).Select(i => Sp(Look.LiveWork, 1, 3, i % 2 == 0 ? 3 : 5, 2, i)).ToArray());
                break;
            case "street": Street(); break;
            case "bent":
                Arc(new(0, 0), 46.4f, new[] { Look.RowHouse }, new[] { Look.RowHouse }, 3, 2); Shot("bent_rows", new(95, 48, 95), new(28, 2, 28), 48); Shot("bent_rows_eye", new(46.4f, 1.8f, 4), new(38, 4, 30), 65);
                _o += new Vector3(0, 0, -400); Arc(new(0, 0), 46.4f, new[] { Look.House }, new[] { Look.House }, 3, 2); Shot("bent_houses", new(95, 48, 95), new(28, 2, 28), 48);
                _o += new Vector3(0, 0, -400); Arc(new(0, 0), 60f, new[] { Look.WalkUp, Look.MixedUse }, new[] { Look.MixedUse }, 3, 2); Shot("bent_urban", new(110, 60, 110), new(30, 4, 30), 48); Shot("bent_urban_eye", new(60, 1.8f, 4), new(48, 6, 38), 65);
                _o += new Vector3(0, 0, -400); Road(-20, 0, 90, 0); Road(0, 0, 64, -64); // two streets that meet at 45 degrees, wedge lots between them
                Fit(Sp(Look.MixedUse, 3, 3, 6, 3, 5), new(20, -6.4f), new(44, -6.4f), new(22.5f, -8.9f), new(44, -30), new(1, 0)); Fit(Sp(Look.WalkUp, 3, 4, 6, 2, 0), new(44, -6.4f), new(68, -6.4f), new(44, -30), new(68, -36)); Fit(Sp(Look.OfficeLow, 3, 3, 6, 2, 1), new(90, 6.4f), new(66, 6.4f), new(90, 32), new(66, 32), new(0, 1));
                Shot("bent_corner", new(-14, 12, 14), new(28, 5, -14), 45); Shot("bent_corner_air", new(-10, 55, 40), new(40, 0, -16), 45); break;
            case "scenes":
                Road(-90, 0, 90, 0); Line(-72, -6.4f, 0, Sp(Look.Duplex, 2, 4, 3, 2, 0), Sp(Look.Fourplex, 2, 4, 3, 2, 3), Sp(Look.CottageCourt, 4, 4, 3, 2, 1), Sp(Look.RowHouse, 1, 4, 5, 2, 0), Sp(Look.RowHouse, 1, 4, 5, 2, 3), Sp(Look.RowHouse, 1, 4, 5, 2, 5), Sp(Look.LiveWork, 1, 4, 5, 2, 1), Sp(Look.LiveWork, 1, 4, 5, 2, 0), Sp(Look.Triplex, 2, 4, 3, 2, 2));
                Line(72, 6.4f, 180, Sp(Look.Triplex, 2, 4, 3, 2, 0), Sp(Look.CourtyardApartment, 4, 4, 3, 2, 1), Sp(Look.Duplex, 2, 4, 3, 2, 3), Sp(Look.Fourplex, 2, 4, 3, 2, 1), Sp(Look.House, 2, 4, 3, 2, 2), Sp(Look.House, 2, 4, 3, 2, 5), Sp(Look.WalkUp, 2, 4, 4, 2, 5));
                Shot("mix_eye1", new(-52, 1.8f, 2.6f), new(6, 4, -9), 60); Shot("mix_eye2", new(46, 1.8f, -2.4f), new(-10, 4, 9), 60); Shot("mix_air", new(-60, 42, 58), new(4, 0, -10), 45);
                _o += new Vector3(0, 0, -300); Road(-130, 0, 130, 0); Line(-104, -6.4f, 0, Sp(Look.LightFactory, 6, 5, 4, 2, 0), Sp(Look.FlexIndustrial, 5, 5, 4, 2, 1), Sp(Look.Workshop, 4, 5, 5, 2, 1), Sp(Look.Warehouse, 7, 6, 5, 2, 0), Sp(Look.Workshop, 4, 5, 5, 2, 2)); Line(104, 6.4f, 180, Sp(Look.Distribution, 8, 6, 4, 2, 1), Sp(Look.LightFactory, 6, 5, 4, 2, 1), Sp(Look.FlexIndustrial, 5, 5, 4, 2, 2), Sp(Look.LightFactory, 7, 5, 4, 2, 2));
                Shot("ind_eye", new(-70, 2.2f, 2.6f), new(4, 5, -14), 60); Shot("ind_air", new(-90, 60, 80), new(4, 0, -12), 45);
                _o += new Vector3(0, 0, -300); Road(-110, 0, 110, 0); Line(-84, -6.4f, 0, Sp(Look.OfficePark, 6, 5, 4, 2, 0), Sp(Look.OfficeSmall, 3, 5, 4, 2, 1), Sp(Look.OfficePark, 7, 5, 7, 2, 1), Sp(Look.TechCampus, 5, 5, 5, 2, 1)); Line(80, 6.4f, 180, Sp(Look.OfficeSmall, 3, 4, 4, 2, 0), Sp(Look.TechCampus, 6, 5, 5, 2, 0), Sp(Look.OfficeSmall, 3, 4, 4, 2, 5), Sp(Look.OfficePark, 7, 5, 4, 2, 2)); Shot("park_air", new(-80, 50, 74), new(4, 0, -12), 45); Shot("park_eye", new(-60, 2, 2.6f), new(4, 5, -16), 60);
                _o += new Vector3(0, 0, -300); Road(-110, 0, 110, 0); Line(-88, -6.4f, 0, Sp(Look.OfficeMid, 4, 4, 5, 2, 1), Sp(Look.MixedUse, 2, 4, 7, 2, 1), Sp(Look.Hotel, 3, 4, 4, 2, 1), Sp(Look.OfficeTower, 5, 5, 3, 3, 0), Sp(Look.OfficeLow, 3, 4, 6, 2, 3), Sp(Look.ApartmentTower, 5, 5, 3, 2, 1)); Line(88, 6.4f, 180, Sp(Look.OfficeMid, 4, 4, 3, 2, 2), Sp(Look.MixedUse, 3, 4, 8, 3, 5), Sp(Look.ApartmentTower, 4, 5, 3, 2, 4), Sp(Look.OfficeLow, 4, 4, 8, 2, 2), Sp(Look.Hotel, 3, 4, 6, 3, 4), Sp(Look.OfficeTower, 4, 5, 2, 3, 1));
                Shot("dt_eye", new(-80, 1.8f, 2.6f), new(4, 16, -9), 70); Shot("dt_air", new(-150, 120, 150), new(6, 26, -6), 45); Shot("dt_night", new(-150, 120, 150), new(6, 26, -6), 45, true); Shot("dt_nighteye", new(-80, 1.8f, 2.6f), new(4, 16, -9), 70, true); break;
            case "states":
                for (int r = 0; r < 2; r++) for (int i = 0; i < 6; i++) { var mi = Place(Sp(r == 0 ? Look.WalkUp : Look.House, 2, 4, 5, 2, r == 0 ? 1 : 2), -55 + i * 22, -r * 60 - 16); if (i < 4) mi.SetInstanceShaderParameter("construct", 0.12f + i * 0.26f); else { mi.SetInstanceShaderParameter("decay", i == 4 ? 0.45f : 0.9f); mi.SetInstanceShaderParameter("powered", 0f); } }
                Shot("states", new(-24, 40, 66), new(-2, 3, -34), 48); break;
            case "async": Background(); Sheet("async", 0, Sp(Look.House, 2, 4, 5, 2, 0)); break;
            case "names": foreach (Look l in Enum.GetValues<Look>()) if (l != Look.Count) GD.Print($"  {l}: " + string.Join(", ", Enumerable.Range(1, 5).Select(i => BuildingFactory.MakeName(l, i * 37)))); Sheet("names", 0, Sp(Look.House, 2, 4, 5, 2, 0)); break;
            case "sizes": Sizes(); goto case "deep";
            case "deep": // six cells deep, seen from behind; the last picture is two cells past the range both ways
                Line(-100, 0, 0, Sp(Look.House, 2, 6, 5, 2, 0), Sp(Look.CottageLow, 2, 6, 2, 1, 1), Sp(Look.Duplex, 2, 6, 3, 2, 3), Sp(Look.Fourplex, 2, 6, 3, 2, 1), Sp(Look.RowHouse, 1, 6, 5, 2, 0), Sp(Look.RowHouse, 1, 6, 5, 2, 2), Sp(Look.LiveWork, 1, 6, 3, 2, 1), Sp(Look.ShopSmall, 2, 6, 5, 2, 0), Sp(Look.MixedUse, 3, 6, 5, 2, 2), Sp(Look.WalkUp, 3, 6, 5, 2, 1), Sp(Look.OfficeLow, 3, 6, 4, 2, 2), Sp(Look.OfficeSmall, 3, 6, 4, 2, 1)); Shot("deep_rear", new(70, 62, -118), new(-10, 0, -26), 55);
                _o += new Vector3(0, 0, -400); Line(-110, 0, 0, Sp(Look.House, 5, 8, 5, 2, 0), Sp(Look.Duplex, 4, 8, 3, 2, 3), Sp(Look.RowHouse, 3, 8, 5, 2, 0), Sp(Look.ShopSmall, 5, 8, 5, 2, 0), Sp(Look.MixedUse, 6, 8, 5, 2, 2), Sp(Look.Diner, 7, 8, 5, 2, 0)); Shot("deep_over", new(74, 74, -140), new(-6, 0, -32), 55); break;
            case "mansion":
                Sheet("m1", 0, Sp(Look.Mansion, 4, 5, 3, 3, 0), Sp(Look.Mansion, 6, 6, 6, 3, 1), Sp(Look.Mansion, 5, 6, 6, 3, 2)); Sheet("farm", -160, Sp(Look.Farm, 8, 8, 5, 2, 0), Sp(Look.Farm, 6, 6, 2, 2, 1));
                break;
        }
    }
}
