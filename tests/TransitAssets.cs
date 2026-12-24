using System;
using System.Collections.Generic;
using Godot;

namespace CityGame;

/// <summary>
/// Pictures of the car parks, the stations and the rail vehicles, by day and night, near and far.
/// Arguments: --out dir, --set name[,name...] (small, lot, solar, garage, train, mono, tram, cars, street, crowd), --only text (shots whose name contains it), --far 1 (far lot meshes).
/// </summary>
public partial class TransitAssets : Node3D
{
    readonly List<ShotRig.Shot> _shots = new(); readonly List<VehicleInst> _cars = new(); readonly List<RailCar> _rail = new(); readonly List<(TreeInst t, Vector3 at)> _trees = new();
    WorldEnvironment _env; DirectionalLight3D _sun; ProceduralSkyMaterial _sky; VehicleRenderer _vr; RailRenderer _rr; Camera3D _cam; Vector3 _o; string _only; bool _far;
    VehicleInst[] _c; RailCar[] _r; int _frames; long _ticks, _bytes;

    public override void _Ready()
    {
        DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(ShotRig.Arg("big") != "" ? new Vector2I(2560, 1440) : new Vector2I(1600, 900)); BuildingFactory.Init(); _only = ShotRig.Arg("only"); _far = ShotRig.Arg("far") != "";
        if (Enum.TryParse<GfxPreset>(ShotRig.Arg("preset", "Medium"), out var g)) Gfx.Set(g);
        _sky = new ProceduralSkyMaterial { SkyTopColor = new Color(0.21f, 0.42f, 0.78f), SkyHorizonColor = new Color(0.68f, 0.78f, 0.88f), GroundBottomColor = new Color(0.22f, 0.21f, 0.19f), GroundHorizonColor = new Color(0.62f, 0.68f, 0.72f) };
        _env = new WorldEnvironment { Environment = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Sky, Sky = new Sky { SkyMaterial = _sky }, AmbientLightSource = Godot.Environment.AmbientSource.Sky, TonemapMode = Godot.Environment.ToneMapper.Aces, TonemapWhite = 6f, TonemapExposure = 0.9f, GlowEnabled = true, GlowIntensity = 0.35f, GlowBloom = 0, FogEnabled = true, FogLightColor = new Color(0.66f, 0.76f, 0.88f), FogDensity = 0.00022f } }; AddChild(_env);
        _sun = new DirectionalLight3D { ShadowEnabled = true, DirectionalShadowMaxDistance = 350, ShadowBias = 0.04f, ShadowNormalBias = 1.2f, RotationDegrees = new Vector3(-42, 38, 0) }; AddChild(_sun); _cam = new Camera3D { Far = 6000, Near = 0.2f }; AddChild(_cam); _cam.MakeCurrent();
        AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(16000, 9000) }, Position = new Vector3(0, -0.06f, 0), MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.27f, 0.33f, 0.18f), Roughness = 1 } }); _vr = new VehicleRenderer(); AddChild(_vr); _rr = new RailRenderer(); var sw = System.Diagnostics.Stopwatch.StartNew(); AddChild(_rr); GD.Print($"rail meshes ready in {sw.ElapsedMilliseconds} ms"); foreach (var rk in Enum.GetValues<RailKind>()) if (rk != RailKind.Count) GD.Print($"  {rk}: {_rr.TriangleCount(rk, 0)} / {_rr.TriangleCount(rk, 1)} / {_rr.TriangleCount(rk, 2)} triangles");
        int k = 0; foreach (var s in ShotRig.Arg("set", "small").Split(',')) { _o = new Vector3(k++ * 700, 0, 0); Set(s); }
        PlantTrees(); _c = _cars.ToArray(); _r = _rail.ToArray(); if (ShotRig.Arg("nocars") != "") _c = Array.Empty<VehicleInst>(); if (ShotRig.Arg("norail") != "") _r = Array.Empty<RailCar>(); AddChild(new ShotRig(_cam, _shots, ShotRig.Arg("out", "user://shots")) { SettleFrames = 14 });
    }

    public override void _Process(double delta)
    {
        var eye = _cam.GlobalPosition; _vr.SetFrame(_c, eye); long a = GC.GetAllocatedBytesForCurrentThread(), t = System.Diagnostics.Stopwatch.GetTimestamp(); _rr.SetFrame(_r, eye); _ticks += System.Diagnostics.Stopwatch.GetTimestamp() - t; _bytes += GC.GetAllocatedBytesForCurrentThread() - a;
        if (++_frames == 4) _ticks = _bytes = 0; if (_frames == 13 && _r.Length > 0) GD.Print($"[cpu] SetFrame, {_r.Length} rail cars: {_ticks * 1000.0 / System.Diagnostics.Stopwatch.Frequency / 9:0.000} ms, {_bytes / 9} bytes per frame");
    }

    // ------------------------------------------------------------ helpers

    static int SeedFor(Look l, int variant) { for (int s = 0; ; s++) if (BuildingFactory.Reduce(new BuildingSpec(l, 1, 1, 1, 1, s)).Seed == variant) return s; }
    static int Tris(ArrayMesh m) => m.SurfaceGetArrayIndexLen(0) / 3;

    /// <summary>A lot with its front edge on z and its middle on x; most bays get a car.</summary>
    void Place(Look l, int variant, float x, float z, bool far = false, Vector4 wf = default, Vector4 wb = default)
    {
        var (w, d) = BuildingFactory.CivicSize(l); var s = new BuildingSpec(l, (byte)w, (byte)d, 4, 2, SeedFor(l, variant)); var m = BuildingFactory.GetNow(s); var spots = BuildingFactory.ParkingSpots(s); far |= _far;
        if (!far) GD.Print($"  {l} v{variant}: near {Tris(m.Near)} far {Tris(m.Far)} height {m.Height:0.0} bounds {m.Bounds.Position} .. {m.Bounds.End}, trees {m.Trees.Length}, spots {spots.Length}, \"{BuildingFactory.MakeName(l, s.Seed)}\"");
        var o = _o + new Vector3(x, 0, z - d * 4); var mi = new MeshInstance3D { Mesh = far ? m.Far : m.Near, Position = o }; AddChild(mi); mi.SetInstanceShaderParameter("tint_seed", (x * 0.37f + 0.3f) % 1f); foreach (var t in m.Trees) _trees.Add((t, o + BuildingFactory.WarpPoint(s, wf, wb, new Vector3(t.X, 0, t.Z)))); mi.SetInstanceShaderParameter("lot_size", new Vector2(w * 8, d * 8)); mi.SetInstanceShaderParameter("warp_front", wf); mi.SetInstanceShaderParameter("warp_back", wb); mi.CustomAabb = BuildingFactory.WarpBounds(s, m, wf, wb);
        int i = 0; foreach (var p in spots) { int h = (i++ * 7919 + variant * 389 + 17) & 0xffff; h = (h ^ (h >> 5)) * 31 & 0xffff; if (h % 100 > 72) continue; var kind = (h / 100 % 8) switch { 0 or 1 or 2 => VehicleKind.Sedan, 3 or 4 => VehicleKind.Suv, 5 => VehicleKind.Hatchback, 6 => VehicleKind.Pickup, _ => VehicleKind.Hatchback }; _cars.Add(new VehicleInst { Pos = o + BuildingFactory.WarpPoint(s, wf, wb, p.Pos), Dir = (BuildingFactory.WarpPoint(s, wf, wb, p.Pos + p.Dir * 2) - BuildingFactory.WarpPoint(s, wf, wb, p.Pos)).Normalized() * ((h & 4) == 0 ? 1 : -1), Kind = kind, Paint = (byte)(h / 7 % VehicleRenderer.PaintCount) }); }
    }

    MeshInstance3D Slab(float x0, float y0, float z0, float x1, float y1, float z1, Color c, float rough = 0.9f, float metal = 0) { var m = new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(x1 - x0, y1 - y0, z1 - z0) }, Position = _o + new Vector3(x0 + x1, y0 + y1, z0 + z1) / 2, MaterialOverride = new StandardMaterial3D { AlbedoColor = c, Roughness = rough, Metallic = metal } }; AddChild(m); return m; }
    void Road(float x0, float x1, float z, float w = 8)
    {
        Slab(x0, -0.1f, z - w / 2, x1, 0.01f, z + w / 2, new Color(0.17f, 0.17f, 0.18f)); Slab(x0, -0.1f, z + w / 2, x1, 0.09f, z + w / 2 + 2.4f, new Color(0.46f, 0.45f, 0.43f)); Slab(x0, -0.1f, z - w / 2 - 2.4f, x1, 0.09f, z - w / 2, new Color(0.46f, 0.45f, 0.43f)); for (float x = x0 + 2; x < x1; x += 6) Slab(x, 0, z - 0.06f, x + 2.5f, 0.02f, z + 0.06f, new Color(0.7f, 0.7f, 0.68f));
    }
    /// <summary>Stand-in for the track the game draws: ballast, sleepers, rails. Rail head at RailSizes.RailTop above y.</summary>
    void Track(float x0, float x1, float z)
    {
        Slab(x0, 0, z - 1.7f, x1, 0.2f, z + 1.7f, new Color(0.30f, 0.28f, 0.26f), 1); for (float x = x0 + 0.4f; x < x1; x += 0.7f) Slab(x, 0.1f, z - 1.25f, x + 0.24f, 0.24f, z + 1.25f, new Color(0.42f, 0.41f, 0.39f)); foreach (float r in new[] { -0.755f, 0.755f }) Slab(x0, 0.2f, z + r - 0.035f, x1, RailSizes.RailTop, z + r + 0.035f, new Color(0.42f, 0.38f, 0.35f), 0.35f, 0.8f);
    }
    /// <summary>The same along z at a height.</summary>
    void TrackZ(float z0, float z1, float x, float y) { Slab(x - 1.7f, y, z0, x + 1.7f, y + 0.2f, z1, new Color(0.30f, 0.28f, 0.26f), 1); for (float z = z0 + 0.4f; z < z1; z += 0.7f) Slab(x - 1.25f, y + 0.1f, z, x + 1.25f, y + 0.24f, z + 0.24f, new Color(0.42f, 0.41f, 0.39f)); foreach (float r in new[] { -0.755f, 0.755f }) Slab(x + r - 0.035f, y + 0.2f, z0, x + r + 0.035f, y + RailSizes.RailTop, z1, new Color(0.42f, 0.38f, 0.35f), 0.35f, 0.8f); }
    void Beam(float x0, float x1, float z) { Slab(x0, 6.2f, z - 0.4f, x1, 7.5f, z + 0.4f, new Color(0.60f, 0.59f, 0.56f)); for (float x = x0 + 8; x < x1; x += 22) Slab(x - 0.45f, 0, z - 0.45f, x + 0.45f, 6.2f, z + 0.45f, new Color(0.56f, 0.55f, 0.52f)); }

    /// <summary>Cars coupled in a row with the front of the first one at x, running along dir (+1 or -1 on x).</summary>
    void Consist(float x, float y, float z, int dir, int paint, float doors, int side, float full, params RailKind[] kinds)
    {
        foreach (var k in kinds) { float l = RailSizes.Length[(int)k]; _rail.Add(new RailCar { Pos = _o + new Vector3(x - dir * l / 2, y, z), Dir = new Vector3(dir, 0, 0), Kind = k, Paint = (byte)paint, Doors = doors, DoorSide = (sbyte)side, Full = full }); x -= dir * l; }
    }
    void Train(float x, float z, int dir, int paint, float doors = 0, int side = 0, int coaches = 1, float full = 0.6f, float y = RailSizes.RailTop) { var k = new RailKind[coaches + 2]; Array.Fill(k, RailKind.TrainCoach); k[0] = RailKind.TrainEngine; k[^1] = RailKind.TrainTail; Consist(x, y, z, dir, paint, doors, side, full, k); }
    void Mono(float x, float z, int dir, int paint, float doors = 0, int side = 0, float full = 0.6f, float y = 7.5f) => Consist(x, y, z, dir, paint, doors, side, full, RailKind.MonoHead, RailKind.MonoMid, RailKind.MonoMid, RailKind.MonoTail);
    void Tram(float x, float z, int dir, int paint, float doors = 0, int side = 0, float full = 0.6f, float y = 0.01f) => Consist(x, y, z, dir, paint, doors, side, full, RailKind.TramHead, RailKind.TramMid, RailKind.TramTail);

    void Shot(string name, Vector3 from, Vector3 to, float fov = 45, bool night = false) { if (_only != "" && !name.Contains(_only)) return; var o = _o; _shots.Add(new ShotRig.Shot(name, o + from, o + to, fov, () => Night(night))); }
    void Both(string name, Vector3 from, Vector3 to, float fov = 45) { Shot(name, from, to, fov); Shot(name + "_n", from, to, fov, true); }
    void Night(bool on)
    {
        RenderingServer.GlobalShaderParameterSet("night", on ? 1f : 0f); Gfx.Night = on ? 1 : 0; _sun.LightEnergy = on ? 0.06f : 1.7f; _sun.LightColor = on ? new Color(0.6f, 0.7f, 1f) : new Color(1f, 0.95f, 0.87f); _sky.SkyEnergyMultiplier = on ? 0.035f : 1f; _sky.GroundEnergyMultiplier = on ? 0.02f : 1f; _env.Environment.FogLightEnergy = on ? 0.02f : 1f; _env.Environment.GlowIntensity = on ? 0.9f : 0.35f;
    }

    /// <summary>Stand-in trees; the real ones belong to the environment.</summary>
    void PlantTrees()
    {
        if (_trees.Count == 0) return; var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles);
        foreach (var (c, r) in new[] { (new Vector3(0, 0.66f, 0), 0.27f), (new(0.16f, 0.52f, 0.05f), 0.2f), (new(-0.14f, 0.5f, 0.1f), 0.21f), (new(0.02f, 0.5f, -0.16f), 0.2f), (new(-0.05f, 0.82f, 0.02f), 0.17f) }) { var a = new SphereMesh { Radius = r, Height = r * 1.7f, RadialSegments = 9, Rings = 4 }.GetMeshArrays(); var v = a[0].AsVector3Array(); foreach (int i in a[(int)Mesh.ArrayType.Index].AsInt32Array()) { st.SetColor(new Color(0.16f, 0.24f, 0.09f) * (0.8f + 0.4f * v[i].Y / r)); st.SetNormal(v[i].Normalized()); st.AddVertex(c + v[i]); } }
        var t = new CylinderMesh { TopRadius = 0.015f, BottomRadius = 0.028f, Height = 0.5f, RadialSegments = 6, Rings = 1 }.GetMeshArrays(); var tv = t[0].AsVector3Array(); var tn = t[1].AsVector3Array(); foreach (int i in t[(int)Mesh.ArrayType.Index].AsInt32Array()) { st.SetColor(new Color(0.2f, 0.15f, 0.11f)); st.SetNormal(tn[i]); st.AddVertex(tv[i] + new Vector3(0, 0.25f, 0)); }
        st.Index(); var mesh = st.Commit(); mesh.SurfaceSetMaterial(0, new StandardMaterial3D { VertexColorUseAsAlbedo = true, Roughness = 1 }); var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh, InstanceCount = _trees.Count };
        for (int i = 0; i < _trees.Count; i++) { var (q, p) = _trees[i]; mm.SetInstanceTransform(i, new Transform3D(new Basis(Vector3.Up, q.Rot).Scaled(new Vector3(q.Height * 0.8f, q.Height, q.Height * 0.8f)), p)); } AddChild(new MultiMeshInstance3D { Multimesh = mm });
    }

    // ------------------------------------------------------------ sets

    void Set(string set)
    {
        switch (set)
        {
            case "small":
                Road(-60, 60, 6.4f); for (int i = 0; i < 3; i++) Place(Look.ParkingSmall, i, -28 + i * 28, 0); Both("small_all", new(-14, 26, 32), new(-1, 0, -11), 48); Both("small_v0", new(-34, 5.5f, 9), new(-27, 0.8f, -9), 60); Shot("small_v1", new(8, 6, 10), new(-1, 0.5f, -9), 60); Shot("small_v2", new(35, 5.5f, 9), new(27, 0.8f, -9), 60); Shot("small_eye", new(-24.5f, 1.7f, 4), new(-29, 1.1f, -8), 62); break;
            case "lot":
                Road(-100, 100, 6.4f); for (int i = 0; i < 3; i++) Place(Look.ParkingLot, i, -56 + i * 56, 0); Both("lot_all", new(-30, 52, 62), new(-4, 0, -16), 48); Both("lot_v0", new(-74, 12, 14), new(-54, 0, -18), 55); Shot("lot_v1", new(-30, 14, 16), new(0, 0, -18), 55); Shot("lot_v2", new(28, 14, 16), new(56, 0, -18), 55); Both("lot_eye", new(-31, 2.2f, 3.5f), new(-40, 1.2f, -9), 62); Shot("lot_top", new(-56, 60, -19.9f), new(-56, 0, -20), 45); break;
            case "solar":
                Road(-120, 120, 6.4f); for (int i = 0; i < 3; i++) Place(Look.ParkingSolar, i, -74 + i * 74, 0); Both("solar_all", new(-40, 66, 80), new(-4, 0, -20), 48); Both("solar_v0", new(-104, 16, 16), new(-72, 1, -24), 52); Shot("solar_v1", new(30, 14, 16), new(-2, 1, -24), 52); Both("solar_eye", new(-73, 1.8f, -18), new(-86, 1.9f, -36), 66); Shot("solar_v1eye", new(-9, 1.8f, -18), new(6, 2.2f, -36), 66); break;
            case "garage":
                Road(-100, 100, 6.4f); for (int i = 0; i < 3; i++) Place(Look.ParkingGarage, i, -56 + i * 56, 0); Both("garage_all", new(-34, 44, 78), new(-3, 6, -16), 46); Both("garage_v0", new(-84, 13, 26), new(-54, 7, -16), 50); Shot("garage_v0r", new(-18, 14, 24), new(-50, 7, -18), 50); Shot("garage_v1", new(-24, 12, 24), new(2, 7, -16), 50); Both("garage_v2", new(30, 12, 24), new(58, 7, -16), 50); Shot("garage_roof", new(-70, 32, -2), new(-54, 15, -20), 55); Both("garage_eye", new(-52, 1.7f, 9), new(-45, 3.4f, -8), 65); Shot("garage_in", new(-66, 5.0f, 3), new(-54, 4.4f, -9), 50); break;
            case "train":
                for (int i = 0; i < 3; i++) { float z = -i * 90; Road(-90, 90, z + 6.4f); Place(Look.TrainStation, i, 0, z); Track(-90, 90, z - 16 - 7.5f - 2.2f); Track(-90, 90, z - 16 - 7.5f + 2.2f); if (i < 2) { Train(35, z - 16 - 7.5f + 2.2f, 1, i, 1, 1, 1); if (i == 0) Train(-32, z - 16 - 7.5f - 2.2f, -1, 1, 0, 0, 1, 0.3f); } }
                Both("train_all", new(-46, 34, 46), new(-2, 2, -14), 48); Both("train_front", new(16, 5, 14), new(-6, 4, -10), 58); Both("train_plat", new(39, 3.0f, -14.3f), new(14, 2.0f, -19), 58); Both("train_door", new(12.5f, 2.7f, -14.4f), new(6.5f, 1.7f, -21), 60); Both("train_tail", new(-39, 3.4f, -16), new(-24, 2.4f, -21.5f), 50); Shot("train_back", new(-54, 16, -52), new(-10, 3, -18), 50); Both("train_bridge", new(-6, 8, -40), new(-24, 5, -20), 55); Both("train_right", new(52, 11, 12), new(24, 1, -12), 52); Shot("train_v1", new(-28, 12, -58), new(2, 3, -108), 52); Shot("train_v2", new(-30, 14, -146), new(2, 3, -196), 50); Shot("train_v2eye", new(-14, 2, -172), new(4, 5, -190), 62); break;
            case "transfer":
                for (int i = 0; i < 3; i++)
                {
                    float z = -i * 170, mid = z - 40, low = mid + Lot.LowTrackZ, y = Lot.HighBed; Road(-120, 120, z + 6.4f); Place(Look.TrainTransfer, i, 0, z); Track(-120, 120, low - 2.2f); Track(-120, 120, low + 2.2f); foreach (float x in new[] { -2.2f, 2.2f }) TrackZ(mid - 40, mid + 40 + 24, Lot.HighTrackX + x, y); Slab(Lot.HighTrackX - 6.35f, y - 1.5f, mid + 40, Lot.HighTrackX + 6.35f, y - 0.1f, mid + 64, new Color(0.60f, 0.59f, 0.56f)); if (i == 2) continue;
                    Train(35, low + 2.2f, 1, i, 1, 1, 1); if (i == 0) Train(-32, low - 2.2f, -1, 1, 0, 0, 1, 0.3f); float zt = mid + 34; foreach (var k in new[] { RailKind.TrainEngine, RailKind.TrainCoach, RailKind.TrainTail }) { float l = RailSizes.Length[(int)k]; _rail.Add(new RailCar { Pos = _o + new Vector3(Lot.HighTrackX + 2.2f, y + RailSizes.RailTop, zt - l / 2), Dir = new Vector3(0, 0, 1), Kind = k, Paint = 3, Doors = 1, DoorSide = -1, Full = 0.6f }); zt -= l; }
                }
                Both("tt_all", new(-62, 48, 62), new(0, 3, -34), 48); Both("tt_front", new(-34, 9, 17), new(6, 5, -30), 60); Shot("tt_right", new(66, 22, 20), new(14, 6, -46), 52); Both("tt_upper", new(8.6f, 11, -16), new(13, 10.2f, -52), 64); Both("tt_lower", new(-30, 3.0f, -46.4f), new(4, 4f, -54), 62); Shot("tt_flights", new(-22, 7, -34), new(6, 4.6f, -50), 58); Shot("tt_back", new(-52, 24, -112), new(4, 5, -50), 52); Shot("tt_plaza", new(-24, 1.7f, -6), new(12, 5, -28), 64); Shot("tt_under", new(6, 1.7f, 4), new(15, 4, -30), 66); Shot("tt_top", new(0, 120, -39.9f), new(0, 0, -40), 45); Shot("tt_v1", new(-62, 48, -108), new(0, 3, -204), 48); Shot("tt_v2", new(-62, 48, -278), new(0, 3, -374), 48); Shot("tt_v1e", new(-34, 9, -153), new(6, 5, -200), 60); Shot("tt_v2e", new(-34, 9, -323), new(6, 5, -370), 60); break;
            case "stops": Stops(); break;
            case "mono":
                for (int i = 0; i < 3; i++) { float z = -i * 90; Road(-90, 90, z + 6.4f); Place(Look.MonorailStation, i, 0, z); Beam(-90, 90, z - 12 - 5.3f); Beam(-90, 90, z - 12 - 0.7f); if (i == 0) { Mono(25, z - 12 - 0.7f, 1, 0, 1, 1); Mono(-40, z - 12 - 5.3f, -1, 2); } }
                Both("mono_all", new(-36, 24, 34), new(-2, 6, -10), 50); Both("mono_front", new(-18, 3, 13), new(6, 7, -10), 62); Both("mono_plat", new(21, 9.4f, -8.4f), new(-4, 8.7f, -12.5f), 62); Shot("mono_back", new(38, 14, -48), new(2, 6, -14), 50); Both("mono_side", new(44, 10, 10), new(14, 8, -12), 52); Shot("mono_v1", new(-32, 18, -58), new(0, 6, -102), 50); Shot("mono_v2", new(-32, 18, -148), new(0, 6, -192), 50); break;
            case "tram":
                for (int i = 0; i < 3; i++) { float x = -64 + i * 64; Place(Look.TramDepot, i, x, 0); } Road(-110, 110, 6.4f); Both("tram_all", new(-40, 48, 66), new(-4, 0, -18), 48); Both("tram_v0", new(-84, 11, 12), new(-58, 3, -22), 55); Shot("tram_v1", new(18, 11, 12), new(-6, 3, -22), 55); Shot("tram_v2", new(42, 11, 12), new(68, 3, -22), 55); Both("tram_eye", new(-54, 2.2f, 4), new(-52, 4.4f, -20), 65); Shot("tram_back", new(-20, 24, -76), new(-52, 3, -30), 50); break;
            case "bent": // lots on a curved street
                Place(Look.ParkingLot, 0, -56, 0, false, new(2, 3, -3, -2), new(-2, 0, 5, 3)); Place(Look.ParkingGarage, 0, 4, 0, false, new(3, 2, -2, -2), new(-1, 0, 3, 2)); Place(Look.TrainStation, 0, 90, 0, false, new(0, 2, 0, -2), new(0, 2, 0, -2)); Shot("bent_lots", new(-40, 60, 60), new(-20, 0, -18), 50); Shot("bent_rail", new(70, 34, 40), new(90, 0, -18), 50); break;
            case "far":
                Look[] ls = { Look.ParkingSmall, Look.ParkingLot, Look.ParkingSolar, Look.ParkingGarage, Look.TrainStation, Look.MonorailStation, Look.TramDepot }; float cx = -240; Road(-280, 280, 6.4f); for (int i = 0; i < ls.Length; i++) { float w = BuildingFactory.CivicSize(ls[i]).w * 8; Place(ls[i], 0, cx + w / 2, 0); Place(ls[i], 0, cx + w / 2, -110, true); cx += w + 12; } Both("far_a", new(-300, 170, 190), new(-110, 0, -60), 38); Both("far_b", new(60, 170, 190), new(110, 0, -60), 42); Shot("far_c", new(-90, 40, -40), new(-60, 4, -130), 60); break;
            case "cars": Models(); break;
            case "street": StreetScene(); break;
            case "crowd": Crowd(); break;
        }
    }

    /// <summary>Bus and streetcar stops on straight, sloping and curved streets, with and without shelter. --many 1 puts 600 of them on a grid for timing.</summary>
    void Stops()
    {
        var l = new List<StopInst>(); var r = new StopRenderer(); AddChild(r); var asphalt = new Color(0.17f, 0.17f, 0.18f); var walk = new Color(0.46f, 0.45f, 0.43f);
        void Street(float z, float x0, float x1, float w, float pave) { Slab(x0, -0.2f, z - w / 2, x1, 0, z + w / 2, asphalt); foreach (int s in new[] { -1, 1 }) Slab(x0, -0.2f, s > 0 ? z + w / 2 : z - w / 2 - pave, x1, 0.14f, s > 0 ? z + w / 2 + pave : z - w / 2, walk); }
        Street(0, -90, 90, 13, 4.6f); l.Add(new(_o + new Vector3(-20, 0, 6.5f), Vector3.Right, StreetStop.Bus, 1, true)); l.Add(new(_o + new Vector3(-20, 0, -6.5f), Vector3.Left, StreetStop.Bus, 3, true)); l.Add(new(_o + new Vector3(24, 0, 6.5f), Vector3.Right, StreetStop.Streetcar, 2, true)); l.Add(new(_o + new Vector3(24, 0, -6.5f), Vector3.Left, StreetStop.Streetcar, 0, true));
        Street(-50, -90, 90, 9, 2.4f); l.Add(new(_o + new Vector3(-20, 0, -45.5f), Vector3.Right, StreetStop.Bus, 6, false)); l.Add(new(_o + new Vector3(24, 0, -45.5f), Vector3.Right, StreetStop.Streetcar, 5, false));
        // a curve of 60 m radius around (0, -160), stops on the outside and the inside
        for (int i = 0; i < 40; i++) { float a = i * 0.04f, b = a + 0.045f; foreach (var (r0, r1, y, c) in new[] { (55.5f, 64.5f, 0f, asphalt), (64.5f, 69, 0.14f, walk), (51, 55.5f, 0.14f, walk) }) { var m = Slab(0, y - 0.2f, 0, (b - a) * r1, y, r1 - r0, c); m.Transform = new Transform3D(new Basis(Vector3.Up, -(a + b) / 2 + MathF.PI / 2), _o + new Vector3(MathF.Cos((a + b) / 2) * (r0 + r1) / 2, y - 0.1f, -160 + MathF.Sin((a + b) / 2) * (r0 + r1) / 2)); } }
        void OnArc(float a, float q, bool outer, StreetStop k, int p) { var at = new Vector3(MathF.Cos(a) * q, 0, -160 + MathF.Sin(a) * q); var d = new Vector3(-MathF.Sin(a), 0, MathF.Cos(a)) * (outer ? -1 : 1); l.Add(new(_o + at, d, k, (byte)p, true, (outer ? -1 : 1) / q)); } OnArc(0.45f, 64.5f, true, StreetStop.Streetcar, 4); OnArc(1.0f, 64.5f, true, StreetStop.Bus, 7); OnArc(0.7f, 55.5f, false, StreetStop.Streetcar, 1);
        // a street that climbs 8 %
        var up = new Vector3(1, 0.08f, 0).Normalized(); foreach (var (z, w, y, c) in new[] { (-260f, 13f, 0f, asphalt), (-251.2f, 4.6f, 0.14f, walk) }) { var m = Slab(0, y - 0.2f, 0, 120, y, w, c); m.Transform = new Transform3D(new Basis(Vector3.Back, MathF.Atan(0.08f)), _o + new Vector3(0, y + 4.9f, z)); } l.Add(new(_o + new Vector3(-20, 3.4f, -253.5f), up, StreetStop.Bus, 2, true)); l.Add(new(_o + new Vector3(16, 6.28f, -253.5f), up, StreetStop.Streetcar, 3, true));
        if (ShotRig.Arg("many") != "") for (int i = 0; i < 600; i++) l.Add(new(_o + new Vector3(i % 30 * 40 - 600, 0, 60 + i / 30 * 40), Vector3.Right, i % 3 == 0 ? StreetStop.Streetcar : StreetStop.Bus, (byte)i, true)); r.SetStops(l.ToArray()); GD.Print($"triangles: bus {r.Triangles(StreetStop.Bus)}, streetcar {r.Triangles(StreetStop.Streetcar)}");
        Tram(33, -1.8f, 1, 2, 1, 1); Both("s_all", new(-14, 17, 30), new(4, 0, 2), 50); Both("s_bus", new(-29, 2.4f, 1.5f), new(-18.5f, 1.5f, 8), 58); Shot("s_busback", new(-26, 2.6f, 12), new(-17, 1.2f, 6), 58); Both("s_tram", new(5, 3.2f, 1), new(24, 1, 8.4f), 58); Shot("s_trambk", new(12, 3.4f, 13), new(26, 1, 7), 58); Shot("s_sign", new(-19, 2.2f, 4.6f), new(-15.5f, 2.2f, 7), 40); Shot("s_sign2", new(9, 3.2f, 5.6f), new(13.6f, 2.8f, 7.9f), 40); Shot("s_narrow", new(-34, 4, -36), new(4, 0, -47), 58); Shot("s_curve", new(52, 24, -128), new(46, 0, -122), 60); Shot("s_curve2", new(78, 9, -112), new(56, 0, -130), 58); Shot("s_slope", new(-34, 10, -240), new(0, 4, -254), 58); Both("s_far", new(-60, 110, 150), new(0, 0, 0), 40); if (ShotRig.Arg("many") != "") Both("s_many", new(0, 160, -60), new(0, 0, 260), 50);
    }

    void Models()
    {
        // every kind on its own, on a plain floor
        Slab(-200, -0.6f, -60, 200, -0.02f, 60, new Color(0.34f, 0.34f, 0.34f)); Train(60, 0, 1, 0, 0, 0, 1, 0.6f, 0); Both("m_train_nose", new(68, 2.6f, 9), new(56, 1.9f, 0), 40); Both("m_train_side", new(50, 3, 17), new(50, 2, 0), 42); Shot("m_train_front", new(71, 2.0f, 0.8f), new(60, 1.9f, 0), 34); Shot("m_train_tail", new(-13, 3.4f, 8), new(1, 1.8f, 0), 42); Shot("m_train_all", new(74, 14, 38), new(30, 1, 0), 42); Both("m_train_close", new(46, 1.9f, 4.6f), new(43, 1.8f, 0), 55);
        Both("m_train_door", new(50.5f, 2.0f, 6), new(48, 1.7f, 0), 50); var save = _o; _o += new Vector3(0, 0, -200); Slab(-200, -0.6f, -60, 200, -0.02f, 60, new Color(0.34f, 0.34f, 0.34f)); Slab(-60, 0.4f, -0.4f, 60, 1.6f, 0.4f, new Color(0.6f, 0.59f, 0.56f)); Mono(25, 0, 1, 4, 0.0f, 0, 0.6f, 1.6f); Both("m_mono_nose", new(32, 3.6f, 8), new(21, 3.0f, 0), 40); Both("m_mono_side", new(8, 4, 16), new(8, 3, 0), 42); Shot("m_mono_front", new(36, 3.2f, 0.7f), new(25, 3.0f, 0), 32); Shot("m_mono_all", new(38, 12, 30), new(3, 2, 0), 42); Both("m_mono_close", new(10, 3.4f, 4.4f), new(7, 3.2f, 0), 55);
        _o += new Vector3(0, 0, -200); Slab(-200, -0.6f, -60, 200, -0.01f, 60, new Color(0.34f, 0.34f, 0.34f)); Tram(15, 0, 1, 2); Both("m_tram_nose", new(21, 2.4f, 7), new(12, 1.8f, 0), 42); Both("m_tram_side", new(0, 3.4f, 18), new(0, 2, 0), 46); Shot("m_tram_front", new(24, 2.2f, 0.7f), new(15, 1.8f, 0), 32); Shot("m_tram_all", new(20, 9, 20), new(1, 1.5f, 0), 44); Both("m_tram_close", new(8.5f, 1.8f, 4.2f), new(6, 1.7f, 0), 58);
        _o += new Vector3(0, 0, -200); Slab(-200, -0.6f, -60, 200, -0.02f, 60, new Color(0.34f, 0.34f, 0.34f)); for (int i = 0; i < 8; i++) { Tram(0, -26 + i * 6, 1, i); Consist(24, 0, -26 + i * 6, 1, i, 0, 0, 0.5f, RailKind.TrainEngine); Consist(42, 0.9f, -26 + i * 6, 1, i, 0, 0, 0.5f, RailKind.MonoHead); } Shot("m_paints", new(34, 22, 38), new(8, 0, -8), 50);
        _o += new Vector3(0, 0, -200); Slab(-200, -0.6f, -60, 200, -0.02f, 60, new Color(0.34f, 0.34f, 0.34f)); for (int i = 0; i < 4; i++) Consist(-18 + i * 13, 0, 0, 1, 1, i / 3f, 1, 0.9f, RailKind.TramHead); Both("m_doors", new(0, 3, 15), new(0, 1.7f, 0), 60); _o = save;
    }

    void StreetScene()
    {
        Road(-160, 160, 0, 13); foreach (float z in new[] { -1.8f, 1.8f }) foreach (float r in new[] { -0.7175f, 0.7175f }) Slab(-160, 0, z + r - 0.03f, 160, 0.018f, z + r + 0.03f, new Color(0.55f, 0.55f, 0.55f), 0.3f, 0.8f); Look[] set = { Look.WalkUp, Look.MixedUse, Look.RowHouse, Look.MixedUse, Look.OfficeLow, Look.WalkUp, Look.MixedUse };
        for (int side = 0; side < 2; side++) { float x = -110; for (int i = 0; x < 100; i++) { var l = set[(i + side * 3) % set.Length]; int w = l == Look.RowHouse ? 1 : 3; var s = new BuildingSpec(l, (byte)w, 4, (byte)(3 + i % 4), 2, i * 7 + side); var m = BuildingFactory.GetNow(s); var mi = new MeshInstance3D { Mesh = m.Near, Transform = new Transform3D(new Basis(Vector3.Up, side == 0 ? 0 : MathF.PI), _o + new Vector3(x + w * 4, 0, (side == 0 ? -1 : 1) * (8.9f + 16))) }; AddChild(mi); x += w * 8; } }
        Tram(14, 1.8f, 1, 0, 1, 1, 0.7f); Tram(-32, -1.8f, -1, 3); Tram(84, -1.8f, -1, 6); for (int i = 0; i < 12; i++) _cars.Add(new VehicleInst { Pos = _o + new Vector3(-90 + i * 16, 0.01f, i % 2 == 0 ? 4.9f : -4.9f), Dir = new Vector3(i % 2 == 0 ? 1 : -1, 0, 0), Kind = (VehicleKind)(i % 5), Paint = (byte)(i * 5 % 18), Lights = CarLights.Head });
        Both("street_eye", new(26, 1.75f, 8), new(6, 1.7f, 0.6f), 58); Both("street_high", new(62, 24, 3), new(0, 0, 0), 46); Both("street_far", new(230, 95, 10), new(0, 0, 0), 30); Shot("street_low", new(-50, 4, 6), new(-20, 1.6f, -1), 50);
    }

    /// <summary>Many vehicles at once, to measure the cost.</summary>
    void Crowd()
    {
        Slab(-300, -0.6f, -200, 300, -0.02f, 200, new Color(0.34f, 0.34f, 0.34f)); for (int i = 0; i < 12; i++) { Train(170 - i * 9 % 50, -90 + i * 16, i % 2 == 0 ? 1 : -1, i % 8, 0, 0, 2, 0.6f, 0); Tram(-40 - i * 7 % 30, -90 + i * 16, 1, (i + 3) % 8); Mono(-110, -90 + i * 16, 1, (i + 5) % 8, 0, 0, 0.6f, 1.2f); }
        foreach (var p in Enum.GetValues<GfxPreset>()) { var q = p; Shot($"crowd_{p}", new(130, 16, 120), new(40, 0, 0), 50); var s = _shots[^1]; var b = s.Before; _shots[^1] = s with { Before = () => { b(); Gfx.Set(q); } }; } Shot("crowd_n", new(130, 16, 120), new(40, 0, 0), 50, true); Shot("crowd_far", new(330, 200, 420), new(0, 0, 0), 40);
    }
}
