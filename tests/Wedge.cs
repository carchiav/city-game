using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// Lots that are far from square: the same look on lots that open out or run together towards the back, with cars in every bay.
/// Arguments: --out dir, --set name[,name...] or a look (Look:width:depth:stage:wealth:variant), --mode own (default), shared (bent by the graphics card) or far, --stats (no pictures: how bent the lots of a town on winding streets are), --numbers (homes, floor space and places of the new looks).
/// </summary>
public partial class Wedge : Node3D
{
    readonly List<ShotRig.Shot> _shots = new(); readonly List<VehicleInst> _cars = new(); readonly List<(TreeInst t, Vector3 at)> _trees = new(); VehicleRenderer _vr; Camera3D _cam; DirectionalLight3D _sun; ProceduralSkyMaterial _sky; WorldEnvironment _env; VehicleInst[] _c; Vector3 _o; string _mode; int _id;

    /// <summary>Shapes to try: how far the back corners move, as shares of the width: left, right. Negative goes outwards on the left.</summary>
    static readonly (string name, float l, float r)[] Shapes = { ("straight", 0, 0), ("wider 1.4", -0.2f, 0.2f), ("wider 2", -0.5f, 0.5f), ("wider 2.6", -0.8f, 0.8f), ("one side 2.2", 0, 1.2f), ("narrower 0.7", 0.15f, -0.15f), ("narrower 0.45", 0.27f, -0.28f), ("slanted", 0.35f, 0.35f) };

    public override void _Ready()
    {
        if (ShotRig.Arg("stats") != "") { Stats(); GetTree().Quit(); return; } if (ShotRig.Arg("numbers") != "") { Numbers(); GetTree().Quit(); return; }
        DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1600, 900)); BuildingFactory.Init(); BuildingFactory.Style = ShotRig.Arg("style", "1") == "0" ? 0 : 1; _mode = ShotRig.Arg("mode", "own");
        _sky = new ProceduralSkyMaterial { SkyTopColor = new Color(0.21f, 0.42f, 0.78f), SkyHorizonColor = new Color(0.68f, 0.78f, 0.88f), GroundBottomColor = new Color(0.22f, 0.21f, 0.19f), GroundHorizonColor = new Color(0.62f, 0.68f, 0.72f) };
        _env = new WorldEnvironment { Environment = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Sky, Sky = new Sky { SkyMaterial = _sky }, AmbientLightSource = Godot.Environment.AmbientSource.Sky, TonemapMode = Godot.Environment.ToneMapper.Aces, TonemapWhite = 6f, TonemapExposure = 0.9f, GlowEnabled = true, GlowIntensity = 0.35f, GlowBloom = 0 } }; AddChild(_env);
        _sun = new DirectionalLight3D { LightEnergy = 1.7f, LightColor = new Color(1f, 0.95f, 0.87f), ShadowEnabled = true, DirectionalShadowMaxDistance = 400, ShadowBias = 0.04f, ShadowNormalBias = 1.2f, RotationDegrees = new Vector3(-52, 38, 0) }; AddChild(_sun); _cam = new Camera3D { Far = 6000, Near = 0.2f }; AddChild(_cam); _cam.MakeCurrent();
        AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(16000, 9000) }, Position = new Vector3(0, -0.06f, 0), MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.40f, 0.36f, 0.27f), Roughness = 1 } }); _vr = new VehicleRenderer(); AddChild(_vr);
        int k = 0; foreach (var s in ShotRig.Arg("set", "homes").Split(',')) { _o = new Vector3(0, 0, k++ * -900); Set(s); } PlantTrees(); _c = _cars.ToArray(); AddChild(new ShotRig(_cam, _shots, ShotRig.Arg("out", "user://wedge")) { SettleFrames = 14 });
    }
    public override void _Process(double delta) { if (_c != null) _vr.SetFrame(_c, _cam.GlobalPosition); }

    static BuildingSpec Sp(Look l, int w, int d, int stage, int wealth, int variant) { variant %= BuildingFactory.Variants(l); for (int s = 0; ; s++) if (BuildingFactory.VariantOf(l, s) == variant) return new BuildingSpec(l, (byte)w, (byte)d, (byte)stage, (byte)wealth, s); }

    /// <summary>One lot with its front on z, from x to the right, bent like the shape. Returns the room it takes to the right.</summary>
    void Place(BuildingSpec s, float x, float z, (string name, float l, float r) shape)
    {
        float w = s.WidthCells * 8, d = s.DepthCells * 8; var b = new Building { Id = ++_id, Spec = s, Y = 0 }; b.SetGround(new Vector2[] { new(_o.X + x, _o.Z + z), new(_o.X + x + w, _o.Z + z), new(_o.X + x + w + shape.r * w, _o.Z + z - d), new(_o.X + x + shape.l * w, _o.Z + z - d) });
        var m = BuildingFactory.GetNow(s); var (wf, wb) = b.Warp(); var xf = b.Xform(); float tint = _id * 0.618f % 1f; int brand = Brands.For(s.Look, s.Wealth, s.Seed).Id; var o = new Outline(new Vector2(w, d), wf, wb); var shp = BuildingFactory.Shape(s);
        if (_mode == "far")
        {
            var rows = new FarRows(); int row = rows.Take(); rows.Place(row, xf.Basis.X, 0); rows.State(row, 1, true, false, false, 0, brand); rows.Send(); var at = new Vector3(b.Center.X, 0, b.Center.Y); AddChild(new MeshInstance3D { Mesh = FarBaker.Bake(at, new[] { new FarLot(shp, xf, wf, wb, new Vector2(w, d), Vector2.One, tint, row) }, 0), Position = at, MaterialOverride = rows.Mat });
        }
        else
        {
            var mi = new MeshInstance3D { Transform = xf, CustomAabb = BuildingFactory.WarpBounds(s, m, wf, wb) }; AddChild(mi); mi.Mesh = _mode == "own" ? BuildingFactory.Fitted(s, new FarLot(shp, xf, wf, wb, new Vector2(w, d), Vector2.One, tint, 0)) : m.Near;
            mi.SetInstanceShaderParameter("lot_size", new Vector2(w, d)); mi.SetInstanceShaderParameter("warp_front", wf); mi.SetInstanceShaderParameter("warp_back", wb); mi.SetInstanceShaderParameter("tint_seed", tint); mi.SetInstanceShaderParameter("brand", brand); mi.SetInstanceShaderParameter("open_sides", Vector2.One);
        }
        for (int i = 0; i < shp.Trees.Length; i++) { var t = shp.Trees[i]; var q = o.Map(t.X, t.Z, shp.Snug[i]); _trees.Add((t, xf * new Vector3(q.X, 0, q.Y))); } foreach (var t in o.SpareTrees(_id)) _trees.Add((t, xf * new Vector3(t.X, 0, t.Z)));
        var spots = BuildingFactory.ParkingSpots(s, wf, wb); int out_ = spots.Count(p => !Poly.Contains(b.Ground, new Vector2((xf * p.Pos).X, (xf * p.Pos).Z), 0.6f)); GD.Print($"  {s.Look} v{BuildingFactory.Reduce(s).Seed} {shape.name}: {spots.Length} places{(out_ > 0 ? $", {out_} OUTSIDE" : "")}");
        int n = 0; foreach (var p in spots) { int h = (n++ * 7919 + _id * 389) & 0xffff; h = (h ^ (h >> 5)) * 31 & 0xffff; if (h % 100 < 22) continue; _cars.Add(new VehicleInst { Pos = xf * p.Pos, Dir = (xf.Basis * p.Dir).Normalized(), Kind = (h / 100 % 6) switch { 0 or 1 => VehicleKind.Sedan, 2 => VehicleKind.Suv, 3 => VehicleKind.Pickup, _ => VehicleKind.Hatchback }, Paint = (byte)(h / 7 % VehicleRenderer.PaintCount) }); }
    }

    /// <summary>One look in every shape, photographed from the air and from the side.</summary>
    void Row(string name, BuildingSpec s, params int[] shapes)
    {
        if (shapes.Length == 0) shapes = Enumerable.Range(0, Shapes.Length).ToArray(); float w = s.WidthCells * 8, d = s.DepthCells * 8, x = 0; var at = new List<float>(); foreach (int i in shapes) { var sh = Shapes[i]; x += MathF.Max(0, -sh.l) * w; Place(s, x, 0, sh); at.Add(x + w / 2); x += w + MathF.Max(0, sh.r) * w + 9; }
        for (float q = 0; q < x; q += 40) AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(40, 0.1f, 10) }, Position = _o + new Vector3(q + 20 - 9, -0.03f, 7.4f), MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.17f, 0.17f, 0.18f), Roughness = 0.95f } }); AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(x + 10, 0.1f, 2.4f) }, Position = _o + new Vector3(x / 2, 0.02f, 1.2f), MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.46f, 0.45f, 0.43f), Roughness = 0.95f } });
        for (int k = 0; k * 4 < shapes.Length; k++) { int e = Math.Min(k * 4 + 3, shapes.Length - 1); float a = at[k * 4] - w, c = at[e] + w, mid = (a + c) / 2, wide = MathF.Max(c - a, 60); Shot($"{name}_{k}", new(mid, wide * 0.72f, -d / 2 - wide * 0.34f), new(mid, 0, -d / 2 - 1), 38); }
        if (ShotRig.Arg("close") is { Length: > 0 } cl) foreach (var q in cl.Split('+')) { int i = int.Parse(q); Shot($"{name}_c{i}", new(at[i] + 6, 24, -d - 26), new(at[i], 0, -d * 0.62f), 50); Shot($"{name}_f{i}", new(at[i] - 14, 12, 22), new(at[i], 1, -d * 0.35f), 55); }
    }

    /// <summary>Straight lots next to each other: from the front, from behind, at eye level and at night. --eyes 1 adds a close look at each.</summary>
    void Line(string name, params BuildingSpec[] l)
    {
        float x = 0, d = l.Max(s => s.DepthCells * 8f), z0 = 0; var at = new List<float>(); foreach (var s in l) { Place(s, x, 0, Shapes[0]); at.Add(x + s.WidthCells * 4); x += s.WidthCells * 8 + 3; } x -= 3;
        AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(x + 60, 0.1f, 10) }, Position = _o + new Vector3(x / 2, -0.03f, 7.4f), MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.17f, 0.17f, 0.18f), Roughness = 0.95f } }); AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(x + 60, 0.1f, 2.4f) }, Position = _o + new Vector3(x / 2, 0.02f, 1.2f), MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.46f, 0.45f, 0.43f), Roughness = 0.95f } });
        float w = MathF.Max(x, 60); Shot(name + "_air", new(x * 0.36f, w * 0.44f, z0 + w * 0.40f), new(x / 2, 0, -d * 0.46f), 48); Shot(name + "_back", new(x * 0.62f, w * 0.44f, -d - w * 0.36f), new(x / 2, 0, -d * 0.5f), 48); Shot(name + "_night", new(x * 0.36f, w * 0.44f, z0 + w * 0.40f), new(x / 2, 0, -d * 0.46f), 48, true);
        if (ShotRig.Arg("eyes") != "") for (int i = 0; i < l.Length; i++) { float hw = l[i].WidthCells * 4; Shot($"{name}_eye{i}", new(at[i] - hw * 0.7f, 2.2f, 9), new(at[i] + hw * 0.2f, 3, -d * 0.3f), 62); Shot($"{name}_low{i}", new(at[i] - hw * 0.9f, 13, 15), new(at[i], 1, -d * 0.4f), 58); Shot($"{name}_rear{i}", new(at[i] + hw * 0.8f, 11, -d - 9), new(at[i], 1, -d * 0.45f), 58); }
    }

    void Set(string set)
    {
        if (set.Contains(':')) { var p = set.Split(':'); int N(int i, int def) => p.Length > i ? int.Parse(p[i]) : def; Row(p[0] + N(5, 0), Sp(Enum.Parse<Look>(p[0]), N(1, 4), N(2, 5), N(3, 3), N(4, 2), N(5, 0))); return; }
        void All(params BuildingSpec[] l) { foreach (var s in l) { Row($"{s.Look}{BuildingFactory.Reduce(s).Seed}", s); _o += new Vector3(0, 0, -160); } }
        switch (set)
        {
            case "garden": Line("ga1", Sp(Look.GardenApartment, 4, 5, 2, 2, 0), Sp(Look.GardenApartment, 5, 5, 2, 2, 1), Sp(Look.GardenApartment, 5, 6, 2, 2, 2), Sp(Look.GardenApartment, 6, 5, 2, 3, 3)); _o += new Vector3(0, 0, -300); Line("ga2", Sp(Look.GardenApartment, 7, 6, 3, 2, 4), Sp(Look.GardenApartment, 7, 6, 3, 3, 5), Sp(Look.GardenApartment, 7, 6, 3, 2, 6), Sp(Look.GardenApartment, 6, 6, 1, 1, 7)); break;
            case "park": Line("ow1", Sp(Look.OfficeWarehouse, 6, 5, 2, 2, 0), Sp(Look.OfficeWarehouse, 8, 5, 4, 2, 1), Sp(Look.OfficeWarehouse, 10, 6, 7, 2, 2)); _o += new Vector3(0, 0, -300); Line("ow2", Sp(Look.OfficeWarehouse, 8, 6, 4, 2, 3), Sp(Look.OfficeWarehouse, 9, 6, 4, 2, 4), Sp(Look.OfficeWarehouse, 7, 5, 2, 2, 5)); break;
            case "court": Line("ccl", Sp(Look.CottageCourt, 6, 5, 2, 2, 0), Sp(Look.CottageCourt, 7, 6, 2, 3, 1), Sp(Look.CottageCourt, 8, 6, 2, 1, 2), Sp(Look.CottageCourt, 5, 5, 2, 2, 3)); _o += new Vector3(0, 0, -300); Line("cct", Sp(Look.CottageCourt, 4, 5, 3, 2, 0), Sp(Look.CottageCourt, 5, 5, 3, 3, 1), Sp(Look.CottageCourt, 6, 6, 3, 2, 2), Sp(Look.CottageCourt, 5, 6, 3, 1, 3), Sp(Look.CottageCourt, 4, 6, 3, 2, 5)); break;
            case "homes": All(Sp(Look.Duplex, 2, 5, 3, 2, 0), Sp(Look.Fourplex, 3, 6, 3, 2, 1), Sp(Look.Triplex, 2, 5, 3, 2, 2), Sp(Look.House, 3, 5, 4, 2, 1), Sp(Look.WalkUp, 3, 6, 4, 2, 3)); break;
            case "shops": All(Sp(Look.StripMall, 5, 5, 2, 2, 0), Sp(Look.Grocery, 6, 6, 2, 2, 1), Sp(Look.FastFood, 4, 5, 2, 2, 0), Sp(Look.MedicalPlaza, 5, 5, 2, 2, 0), Sp(Look.CarDealer, 6, 6, 2, 2, 1), Sp(Look.Motel, 6, 6, 2, 1, 0)); break;
            case "town": All(Sp(Look.MixedUse, 3, 5, 4, 2, 1), Sp(Look.ShopSmall, 2, 5, 2, 2, 0), Sp(Look.OfficeLow, 4, 6, 3, 2, 1), Sp(Look.OfficeSmall, 3, 5, 2, 2, 0), Sp(Look.OfficePark, 5, 6, 3, 2, 0)); break;
            case "work": All(Sp(Look.Workshop, 4, 5, 3, 2, 0), Sp(Look.LightFactory, 5, 5, 3, 2, 0), Sp(Look.FlexIndustrial, 5, 6, 3, 2, 1), Sp(Look.Warehouse, 6, 6, 4, 2, 0), Sp(Look.Distribution, 7, 6, 4, 2, 0)); break;
        }
    }

    void Shot(string name, Vector3 from, Vector3 to, float fov = 45, bool night = false) { var o = _o; _shots.Add(new ShotRig.Shot(name + (_mode == "own" ? "" : "_" + _mode), o + from, o + to, fov, () => Night(night))); }
    void Night(bool on)
    {
        RenderingServer.GlobalShaderParameterSet("night", on ? 1f : 0f); Gfx.Night = on ? 1 : 0; _sun.LightEnergy = on ? 0.06f : 1.7f; _sun.LightColor = on ? new Color(0.6f, 0.7f, 1f) : new Color(1f, 0.95f, 0.87f); _sky.SkyEnergyMultiplier = on ? 0.035f : 1f; _sky.GroundEnergyMultiplier = on ? 0.02f : 1f; _env.Environment.GlowIntensity = on ? 0.9f : 0.35f;
    }

    void PlantTrees()
    {
        if (_trees.Count == 0) return; var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); foreach (var (c, r) in new[] { (new Vector3(0, 0.66f, 0), 0.27f), (new(0.16f, 0.52f, 0.05f), 0.2f), (new(-0.14f, 0.5f, 0.1f), 0.21f), (new(0.02f, 0.5f, -0.16f), 0.2f), (new(-0.05f, 0.82f, 0.02f), 0.17f) }) { var a = new SphereMesh { Radius = r, Height = r * 1.7f, RadialSegments = 8, Rings = 4 }.GetMeshArrays(); var v = a[0].AsVector3Array(); foreach (int i in a[(int)Mesh.ArrayType.Index].AsInt32Array()) { st.SetColor(new Color(0.16f, 0.24f, 0.09f) * (0.8f + 0.4f * v[i].Y / r)); st.SetNormal(v[i].Normalized()); st.AddVertex(c + v[i]); } }
        st.Index(); var mesh = st.Commit(); mesh.SurfaceSetMaterial(0, new StandardMaterial3D { VertexColorUseAsAlbedo = true, Roughness = 1 }); var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh, InstanceCount = _trees.Count }; for (int i = 0; i < _trees.Count; i++) { var (q, p) = _trees[i]; float y = q.Kind == 4 ? -0.3f * q.Height : 0; mm.SetInstanceTransform(i, new Transform3D(new Basis(Vector3.Up, q.Rot).Scaled(new Vector3(q.Height * 0.8f, q.Height, q.Height * 0.8f)), p + Vector3.Up * y)); } AddChild(new MultiMeshInstance3D { Multimesh = mm });
    }

    /// <summary>What the models of the new looks hold, for the simulation.</summary>
    static void Numbers()
    {
        var near = new MeshBuf(); var far = new MeshBuf();
        foreach (var l in new[] { Look.GardenApartment, Look.CottageCourt, Look.OfficeWarehouse })
        {
            var (a, b, c, d) = BuildingFactory.SizeRange(l); foreach (int st in l == Look.OfficeWarehouse ? new[] { 2, 4, 7 } : l == Look.CottageCourt ? new[] { 2, 3 } : new[] { 1, 2, 3 }) for (int w = a; w <= b; w++) for (int e = c; e <= d; e++)
                    {
                        float m2 = w * e * 64, acre = m2 / 4047, desks = 0, store = 0, cars = 0; int n = BuildingFactory.Variants(l), homes = l == Look.GardenApartment ? Lot.GardenFlats(w * 8, e * 8, st) : l == Look.CottageCourt ? Lot.CourtCottages(w * 8, e * 8, st) : 0; for (int v = 0; v < n; v++) { var lot = new Lot(BuildingFactory.Reduce(Sp(l, w, e, st, 2, v)), v, near, far); lot.Build(); desks += lot.Desks / n; store += lot.Store / n; cars += lot.Spots.Count / (float)n; if (homes > 0 && lot.Units != homes) GD.Print($"  {l} {w}x{e} st{st} v{v}: {lot.Units} homes drawn, {homes} counted"); }
                        GD.Print(homes > 0 ? $"{l} st{st} {w}x{e}: {homes} homes, {homes / acre:0.0} an acre, {cars:0.0} places" : $"{l} st{st} {w}x{e}: offices {desks:0} m2, warehouse {store:0} m2, floor area ratio {(desks + store) / m2:0.00}, {cars:0.0} places, jobs {desks / 26 + store / 95:0}, m2 per job {(desks + store) / (desks / 26 + store / 95):0}");
                    }
        }
    }

    static void Stats()
    {
        var c = Curvy.Make(); int n = 0, a = 0, b2 = 0, d2 = 0; var l = new List<(float, string)>();
        foreach (var b in c.Buildings.Values)
        {
            if (b.Civic != null) continue; n++; float w = b.Spec.WidthCells * 8f, d = b.Spec.DepthCells * 8f; var g = b.Ground; float sf = g[0].DistanceTo(g[1]) / w, sb = g[2].DistanceTo(g[3]) / w, sl = g[0].DistanceTo(g[3]) / d, sr = g[1].DistanceTo(g[2]) / d, worst = new[] { sf, sb, sl, sr }.Max(q => MathF.Abs(MathF.Log(q))); if (worst > 0.1f) a++; if (worst > 0.22f) b2++; if (worst > 0.4f) d2++;
            l.Add((worst, $"{b.Look} {b.Spec.WidthCells}x{b.Spec.DepthCells} front {sf:0.00} back {sb:0.00} left {sl:0.00} right {sr:0.00}"));
        }
        GD.Print($"{n} lots, over 10% {a}, over 25% {b2}, over 50% {d2}"); foreach (var (w, s) in l.OrderByDescending(q => q.Item1).Take(40)) GD.Print($"{MathF.Exp(w):0.00} {s}");
    }
}
