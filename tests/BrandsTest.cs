using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// Photographs of the branded buildings. Arguments: --out dir, --set name[,name...], --v variants (0,1,2,3), --night, --far.
/// Sets: check (logic only), logos, street1, street2, street3, old (looks that got new signs), all (every new look), or the name of a look.
/// </summary>
public partial class BrandsTest : Node3D
{
    readonly List<ShotRig.Shot> _shots = new(); readonly List<(TreeInst t, Vector3 at)> _trees = new(); WorldEnvironment _env; DirectionalLight3D _sun; ProceduralSkyMaterial _sky; Vector3 _o; TextureRect _sheet; bool _far;
    static readonly Look[] New = Enumerable.Range((int)Look.GasStation, (int)Look.MedicalPlaza - (int)Look.GasStation + 1).Select(i => (Look)i).ToArray();

    public override void _Ready()
    {
        string sets = ShotRig.Arg("set", "check"); if (sets == "check") { Check(); Sizes(); GetTree().Quit(); return; }
        DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(sets.StartsWith("street") || sets == "logos" ? new Vector2I(1600, 900) : new Vector2I(1840, 760)); BuildingFactory.Init(); _far = ShotRig.Arg("far") != "";
        _sky = new ProceduralSkyMaterial { SkyTopColor = new Color(0.21f, 0.42f, 0.78f), SkyHorizonColor = new Color(0.68f, 0.78f, 0.88f), GroundBottomColor = new Color(0.22f, 0.21f, 0.19f), GroundHorizonColor = new Color(0.62f, 0.68f, 0.72f) };
        _env = new WorldEnvironment { Environment = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Sky, Sky = new Sky { SkyMaterial = _sky }, AmbientLightSource = Godot.Environment.AmbientSource.Sky, TonemapMode = Godot.Environment.ToneMapper.Aces, TonemapWhite = 6f, TonemapExposure = 0.9f, GlowEnabled = true, GlowIntensity = 0.35f, GlowBloom = 0, FogEnabled = true, FogLightColor = new Color(0.66f, 0.76f, 0.88f), FogDensity = 0.00022f } }; AddChild(_env);
        _sun = new DirectionalLight3D { LightEnergy = 1.7f, LightColor = new Color(1f, 0.95f, 0.87f), ShadowEnabled = true, DirectionalShadowMaxDistance = 350, ShadowBias = 0.04f, ShadowNormalBias = 1.2f }; AddChild(_sun); _sun.RotationDegrees = new Vector3(-44, 34, 0); var cam = new Camera3D { Far = 6000, Near = 0.3f }; AddChild(cam);
        AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(40000, 6000) }, Position = new Vector3(0, -0.05f, 0), MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.27f, 0.33f, 0.18f), Roughness = 1 } });
        int k = 0; foreach (var s in sets.Split(',')) { _o = new Vector3(k++ * 1400 - 8000, 0, 0); if (s == "all") { foreach (var l in New) { LookSet(l); _o.X += 600; } } else RunSet(s); }
        PlantTrees(); AddChild(new ShotRig(cam, _shots, ShotRig.Arg("out", "user://shots")));
    }

    void RunSet(string s)
    {
        switch (s)
        {
            case "logos":
                var layer = new CanvasLayer(); AddChild(layer); _sheet = new TextureRect { Size = new Vector2(1600, 900), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered }; layer.AddChild(_sheet); var tex = GD.Load<Texture2D>("res://assets/buildings/bld_brands.res");
                for (int i = 0; i < 4; i++) { int q = i; _shots.Add(new ShotRig.Shot($"logos{i}", Vector3.Up, Vector3.One, 45, () => _sheet.Texture = new AtlasTexture { Atlas = tex, Region = new Rect2(0, q * 1024, 2048, 1024) })); } break;
            case "street1" or "street2" or "street3": Street(s[6] - '0'); break;
            case "old": Old(); break;
            case "bent": Bent(); break;
            default: if (Enum.TryParse<Look>(s, out var l)) LookSet(l); else GD.PrintErr("no set " + s); break;
        }
    }

    /// <summary>One look: the three tiers side by side, one picture per variant.</summary>
    void LookSet(Look l)
    {
        var (a, b, c, d) = BuildingFactory.SizeRange(l); bool night = ShotRig.Arg("night") != ""; float z = 0; foreach (var vs in ShotRig.Arg("v", "0,1,2,3").Split(','))
        {
            int v = int.Parse(vs), w = v % 2 == 0 ? (a + b) / 2 : Math.Min(b, a + 1), dep = Math.Min(d, v % 2 == 0 ? Math.Max(c, 5) : 6); float total = w * 24 + 10, x = -total / 2; Road(-total * 0.7f, z + 4, total * 0.7f, z + 4); float top = 0;
            for (int t = 1; t <= 3; t++) { var s = Sp(l, w, dep, 5, t, v, t * 7 + v); Place(s, x + w * 4, z - dep * 4); top = Math.Max(top, BuildingFactory.GetNow(s).Height); x += w * 8 + 5; }
            float dist = MathF.Max(total * 0.56f, 30) + top * 0.4f; Shot($"{l}_v{v}{(night ? "_night" : "")}", new(-dist * 0.1f, dist * 0.42f, z + dist * 0.62f), new(0, top * 0.1f, z - dep * 3.7f), 40, night); z -= 260;
        }
    }

    /// <summary>A street with shops of one tier on both sides, touching where they touch in the game.</summary>
    void Street(int tier)
    {
        Look[] north = { Look.FastFood, Look.BoutiqueRow, Look.PatioRestaurant, Look.MixedUse, Look.Convenience, Look.Gym, Look.Taproom, Look.BankBranch }, south = { Look.GasStation, Look.ShopSmall, Look.Cinema, Look.Flagship, Look.CoffeeDrive, Look.Pharmacy, Look.ShopSmall, Look.AutoRepair };
        void Row(Look[] set, float z, float yaw, int seed) { float x = -108; for (int i = 0; i < set.Length; i++) { var (a, b, c, d) = BuildingFactory.SizeRange(set[i]); int w = Math.Min(b, a + (i + seed) % 2), dep = Math.Clamp(5, c, d); Place(Sp(set[i], w, dep, 5, tier, i + seed, i * 13 + seed + tier), yaw == 0 ? x + w * 4 : -(x + w * 4), yaw == 0 ? z - dep * 4 : z + dep * 4, yaw); x += w * 8 + (i % 3 == 0 ? 1 : 0); } }
        const float half = 6.4f; Road(-130, 0, 150, 0); Row(north, -half, 0, 1); Row(south, half, 180, 2); string n = $"street{tier}";
        Shot(n + "_air", new(-62, 52, 58), new(-8, 2, -14), 48); Shot(n + "_low", new(84, 24, 6), new(-10, 2, -6), 50); Shot(n + "_night2", new(84, 24, 6), new(-10, 2, -6), 50, true); Shot(n + "_eye1", new(-70, 1.8f, 3.2f), new(-10, 5, -14), 64); Shot(n + "_eye2", new(40, 1.8f, -3.2f), new(-30, 6, 14), 64); Shot(n + "_night", new(-62, 52, 58), new(-8, 2, -14), 48, true); Shot(n + "_nighteye", new(-70, 1.8f, 3.2f), new(-10, 5, -14), 64, true);
    }

    /// <summary>Lots around a bend: fronts on the outside of a curve get squeezed, on the inside stretched.</summary>
    void Bent()
    {
        Look[] outer = { Look.GasStation, Look.FastFood, Look.Pharmacy, Look.MedicalPlaza }, inner = { Look.PatioRestaurant, Look.BoutiqueRow, Look.Taproom }; const float r = 62; Vector2 At(float a, float q) => new(MathF.Cos(a) * q, MathF.Sin(a) * q);
        for (int side = 0; side < 2; side++)
        {
            var set = side == 0 ? outer : inner; float rf = side == 0 ? r + 6.4f : r - 6.4f, rb = side == 0 ? rf + 40 : rf - 32; int n = set.Length;
            for (int i = 0; i < n; i++)
            {
                float a = MathF.PI / 2 * i / n, b = MathF.PI / 2 * (i + 1) / n; int w = side == 0 ? Math.Max(4, (int)(rf * (b - a) / 8)) : 3; var s = Sp(set[i], w, side == 0 ? 5 : 4, 5, 1 + i % 3, i, i); Vector2 fl = side == 0 ? At(a, rf) : At(b, rf), fr = side == 0 ? At(b, rf) : At(a, rf), bl = side == 0 ? At(a, rb) : At(b, rb), br = side == 0 ? At(b, rb) : At(a, rb);
                var c = (fl + fr + bl + br) / 4; var f = ((fl + fr) - (bl + br)).Normalized(); float hw = w * 4f, hd = s.DepthCells * 4f; var ax = new Vector2(f.Y, -f.X); Vector2 L(Vector2 p, float x, float z) => new((p - c).Dot(ax) - x, (p - c).Dot(f) - z); Vector2 q0 = L(fl, -hw, hd), q1 = L(fr, hw, hd), q2 = L(bl, -hw, -hd), q3 = L(br, hw, -hd);
                var m = BuildingFactory.GetNow(s); var mi = new MeshInstance3D { Mesh = _far ? m.Far : m.Near, Transform = new Transform3D(new Basis(Vector3.Up, MathF.Atan2(f.X, f.Y)), _o + new Vector3(c.X, 0, c.Y)) }; AddChild(mi); mi.SetInstanceShaderParameter("brand", Brands.For(s.Look, s.Wealth, s.Seed).Id); mi.SetInstanceShaderParameter("lot_size", new Vector2(hw * 2, hd * 2)); mi.SetInstanceShaderParameter("warp_front", new Vector4(q0.X, q0.Y, q1.X, q1.Y)); mi.SetInstanceShaderParameter("warp_back", new Vector4(q2.X, q2.Y, q3.X, q3.Y)); mi.CustomAabb = new Aabb(new Vector3(-60, -5, -60), new Vector3(120, 40, 120));
            }
        }
        Shot("bent", new(-2, 74, -14), new(48, 0, 46), 52);
    }

    /// <summary>Older looks that now carry brands.</summary>
    void Old()
    {
        Look[][] rows = { new[] { Look.ShopSmall, Look.ShopSmall, Look.Diner, Look.Diner, Look.Diner, Look.LiveWork, Look.MixedUse, Look.MixedUse }, new[] { Look.StripMall, Look.StripMall, Look.OfficeSmall, Look.OfficeSmall, Look.OfficePark }, new[] { Look.OfficeLow, Look.OfficeLow, Look.OfficeMid, Look.OfficeMid, Look.Hotel, Look.Hotel }, new[] { Look.OfficeTower, Look.OfficeTower, Look.OfficeTower, Look.OfficeTower, Look.OfficeTower, Look.OfficeTower }, new[] { Look.Workshop, Look.FlexIndustrial, Look.LightFactory, Look.Warehouse, Look.TechCampus } };
        float z = 0; for (int r = 0; r < rows.Length; r++) { var spec = rows[r].Select((l, i) => { var (a, b, c, d) = BuildingFactory.SizeRange(l); return Sp(l, (a + b) / 2, Math.Clamp(5, c, d), r == 3 ? 4 : 5, 1 + i % 3, i, i * 5 + r); }).ToArray(); float total = spec.Sum(s => s.WidthCells * 8f + 4), x = -total / 2, top = 0; Road(-total * 0.6f, z + 4, total * 0.6f, z + 4); foreach (var s in spec) { Place(s, x + s.WidthCells * 4, z - s.DepthCells * 4); x += s.WidthCells * 8 + 4; top = Math.Max(top, BuildingFactory.GetNow(s).Height); } float dist = MathF.Max(total * 0.46f, top * (r == 3 ? 1.5f : 1.1f)) + 8; if (r == 3) top *= 1.5f; Shot($"old{r}", new(-dist * 0.2f, dist * 0.34f + top * 0.2f, z + dist * 0.76f), new(0, top * 0.35f, z - 14), 42); if (r != 1) Shot($"old{r}_night", new(-dist * 0.2f, dist * 0.34f + top * 0.2f, z + dist * 0.76f), new(0, top * 0.35f, z - 14), 42, true); z -= 420; }
    }

    // ------------------------------------------------------------ checks without pictures

    static void Check()
    {
        var all = Brands.All; GD.Print($"{all.Length} brands, {all.Count(b => b.Chain)} chains, tiers {all.Count(b => b.Tier == 1)}/{all.Count(b => b.Tier == 2)}/{all.Count(b => b.Tier == 3)}, {all.Select(b => b.Symbol).Distinct().Count()} symbols, {all.Select(b => b.Font).Distinct().Count()} fonts, doubles: {string.Join(", ", all.GroupBy(b => b.Name.ToLower()).Where(g => g.Count() > 1).Select(g => g.Key))}");
        foreach (var k in Enum.GetValues<BrandKind>()) if (k != BrandKind.Count) { string n = string.Join("/", Enumerable.Range(1, 3).Select(t => $"{all.Count(b => b.Kind == k && b.Tier == t)}")); if (n.Contains("0")) GD.Print($"  {k}: {n}"); }
        foreach (Brands.Pool p in Enum.GetValues<Brands.Pool>()) { int bad = 0, total = 0; for (int id = 0; id < all.Length; id++) { var seen = new HashSet<int> { id }; for (int s = 1; s <= 9; s++) { total++; if (!seen.Add(Brands.Slot(id, s, p))) bad++; } } GD.Print($"  row of ten in {p}: {100f * bad / total:0.0} % repeats"); }
        foreach (var l in new[] { Look.ShopSmall, Look.FastFood, Look.OfficeTower, Look.GasStation, Look.PatioRestaurant }) for (int w = 1; w <= 3; w++) { var b = Enumerable.Range(1, 4000).Select(s => Brands.For(l, w, s * 37)).ToArray(); GD.Print($"  {l} wealth {w}: tiers {string.Join("/", Enumerable.Range(1, 3).Select(t => $"{100 * b.Count(q => q.Tier == t) / b.Length}%"))}, chains {100 * b.Count(q => q.Chain) / b.Length}%, {b.Select(q => q.Id).Distinct().Count()} different, e.g. {string.Join(", ", b.Take(4).Select(q => q.Name))}"); }
        foreach (Look l in Enum.GetValues<Look>()) if (l != Look.Count && Brands.Has(l)) GD.Print($"  name {l}: {BuildingFactory.MakeName(l, 77, 1)} | {BuildingFactory.MakeName(l, 78, 2)} | {BuildingFactory.MakeName(l, 79, 3)}");
    }

    static void Sizes()
    {
        var near = new MeshBuf(); var far = new MeshBuf(); int total = 0; foreach (var l in New)
        {
            var (a, b, c, d) = BuildingFactory.SizeRange(l); int bad = 0, n = 0, mn = 0, mf = 0; long sn = 0, sf = 0; float over = 0; string where = "", first = ""; int spots = 0, out_ = 0, s0 = 999, s1 = 0; double ms = 0; var sw = new Stopwatch();
            for (int w = a; w <= b; w++) for (int dep = c; dep <= d; dep++) for (int t = 1; t <= 3; t++) for (int v = 0; v < 4; v++) for (int st = 3; st <= 6; st += 3)
                            {
                                if (st == 6 && l is not (Look.Flagship or Look.DepartmentStore or Look.MedicalPlaza)) continue; var s = BuildingFactory.Reduce(Sp(l, w, dep, st, t, v, 0)); var lot = new Lot(s, s.Seed, near, far); n++; total++; sw.Restart(); try { lot.Build(); } catch (Exception e) { bad++; if (first == "") first = $"{w}x{dep} t{t} v{v}: {e.GetType().Name} {e.StackTrace?.Split((char)10).FirstOrDefault()?.Trim()}"; continue; }
                                ms = Math.Max(ms, sw.Elapsed.TotalMilliseconds); var bb = near.Bounds(); if (!bb.IsFinite()) { bad++; first = $"{w}x{dep} t{t} v{v} not finite"; } for (int i = 0; i < near.Verts; i++) if (!near.N[i].IsFinite() || near.N[i].LengthSquared() < 0.5f) { bad++; if (first == "") first = $"{w}x{dep} t{t} v{v} bad normal at {near.P[i]}"; break; }
                                float q = MathF.Max(MathF.Max(bb.End.X, -bb.Position.X) - w * 4f, MathF.Max(bb.End.Z, -bb.Position.Z) - dep * 4f); if (q > over) { over = q; for (int i = 0; i < near.Verts; i++) if (MathF.Max(MathF.Abs(near.P[i].X) - w * 4f, MathF.Abs(near.P[i].Z) - dep * 4f) > q - 0.01f) { where = $"{w}x{dep} t{t} v{v} at {near.P[i]} {(Tex)near.C0[i * 4 + 3]}"; break; } }
                                mn = Math.Max(mn, near.Indices / 3); mf = Math.Max(mf, far.Indices / 3); sn += near.Indices / 3; sf += far.Indices / 3; spots += lot.Spots.Count; s0 = Math.Min(s0, lot.Spots.Count); s1 = Math.Max(s1, lot.Spots.Count); out_ += lot.Spots.Count(p => MathF.Abs(p.Pos.X) > w * 4f || MathF.Abs(p.Pos.Z) > dep * 4f);
                            }
            GD.Print($"  {l}: {n} lots, broken {bad}, near avg {sn / n} max {mn}, far avg {sf / n} max {mf}, cars {s0}..{s1} (out {out_}), slowest {ms:0.0} ms, past the lot {over:0.00} {(over > 0.2f ? where : "")} {first}");
        }
        GD.Print($"[sizes] {total} lots");
    }

    // ------------------------------------------------------------ helpers

    static BuildingSpec Sp(Look l, int w, int d, int stage, int wealth, int variant, int luck) { int n = BuildingFactory.Variants(l); variant %= n; for (int s = 1 + luck * 1000; ; s++) if (BuildingFactory.VariantOf(l, s) == variant) return new BuildingSpec(l, (byte)w, (byte)d, (byte)stage, (byte)wealth, s); }

    void Place(BuildingSpec s, float x, float z, float yaw = 0)
    {
        var m = BuildingFactory.GetNow(s); var xf = new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(yaw)), _o + new Vector3(x, 0, z)); var mi = new MeshInstance3D { Mesh = _far ? m.Far : m.Near, Transform = xf }; AddChild(mi); mi.SetInstanceShaderParameter("tint_seed", (x * 0.37f + z * 0.11f) % 10f); mi.SetInstanceShaderParameter("brand", Brands.For(s.Look, s.Wealth, s.Seed).Id); foreach (var t in m.Trees) _trees.Add((t, xf * new Vector3(t.X, 0, t.Z))); Cars(s, xf);
    }
    /// <summary>Plain boxes for parked cars, so the bays can be judged.</summary>
    void Cars(BuildingSpec s, Transform3D xf)
    {
        var rnd = new Random(s.Seed); foreach (var p in BuildingFactory.ParkingSpots(s)) { if (rnd.NextDouble() > 0.6) continue; var c = Color.FromHsv((float)rnd.NextDouble(), 0.35f, 0.25f + 0.6f * (float)rnd.NextDouble()); var basis = xf.Basis * new Basis(Vector3.Up, MathF.Atan2(p.Dir.X, p.Dir.Z)); foreach (var (size, y, o) in new[] { (new Vector3(1.8f, 0.62f, 4.4f), 0.6f, 0f), (new Vector3(1.55f, 0.55f, 2.2f), 1.18f, -0.3f) }) AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size }, MaterialOverride = new StandardMaterial3D { AlbedoColor = y > 1 ? c * 0.4f : c, Roughness = 0.4f }, Transform = new Transform3D(basis, xf * p.Pos + Vector3.Up * y + basis.Z * o) }); }
    }

    void Road(float x0, float z0, float x1, float z1)
    {
        float len = x1 - x0, mid = (x0 + x1) / 2; void Strip(float w, float y, Color c, float off) => AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(len, 0.1f, w) }, MaterialOverride = new StandardMaterial3D { AlbedoColor = c, Roughness = 0.95f }, Position = _o + new Vector3(mid, y, z0 + off) }); bool one = z0 == 4; float c0 = one || z0 != 0 ? 2.4f : 0;
        Strip(8, -0.04f, new Color(0.17f, 0.17f, 0.18f), c0); Strip(2.4f, 0.02f, new Color(0.46f, 0.45f, 0.43f), c0 - 5.2f); Strip(2.4f, 0.02f, new Color(0.46f, 0.45f, 0.43f), c0 + 5.2f);
    }

    void PlantTrees()
    {
        if (_trees.Count == 0) return; var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); void Blob(Vector3 c, float r, Color col) { var arr = new SphereMesh { Radius = r, Height = r * 1.7f, RadialSegments = 10, Rings = 5 }.GetMeshArrays(); var v = arr[(int)Mesh.ArrayType.Vertex].AsVector3Array(); foreach (int i in arr[(int)Mesh.ArrayType.Index].AsInt32Array()) { var j = v[i] * (1 + 0.16f * MathF.Sin(v[i].X * 91 + v[i].Y * 57 + v[i].Z * 33 + c.X * 9)); st.SetColor(col * (0.75f + 0.35f * (j.Y / r))); st.SetNormal(v[i].Normalized()); st.AddVertex(c + j); } }
        var g = new Color(0.16f, 0.24f, 0.09f); Blob(new(0, 0.66f, 0), 0.27f, g); Blob(new(0.16f, 0.52f, 0.05f), 0.2f, g * 0.9f); Blob(new(-0.14f, 0.5f, 0.1f), 0.21f, g * 1.1f); Blob(new(0.02f, 0.5f, -0.16f), 0.2f, g); Blob(new(-0.05f, 0.82f, 0.02f), 0.17f, g * 1.1f); Blob(new(0, 0.2f, 0), 0.03f, new Color(0.2f, 0.15f, 0.11f)); st.Index(); var mesh = st.Commit(); mesh.SurfaceSetMaterial(0, new StandardMaterial3D { VertexColorUseAsAlbedo = true, Roughness = 1 });
        var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh, InstanceCount = _trees.Count }; for (int i = 0; i < _trees.Count; i++) { var (t, p) = _trees[i]; mm.SetInstanceTransform(i, new Transform3D(new Basis(Vector3.Up, t.Rot).Scaled(new Vector3(t.Height * 0.8f, t.Height, t.Height * 0.8f)), p)); } AddChild(new MultiMeshInstance3D { Multimesh = mm });
    }

    void Shot(string name, Vector3 from, Vector3 to, float fov = 45, bool night = false) { var o = _o; _shots.Add(new ShotRig.Shot(name, o + from, o + to, fov, () => Night(night))); }
    void Night(bool on)
    {
        RenderingServer.GlobalShaderParameterSet("night", on ? 1f : 0f); Gfx.Night = on ? 1 : 0; _sun.LightEnergy = on ? 0.06f : 1.7f; _sun.LightColor = on ? new Color(0.6f, 0.7f, 1f) : new Color(1f, 0.95f, 0.87f); _sky.SkyEnergyMultiplier = on ? 0.035f : 1f; _sky.GroundEnergyMultiplier = on ? 0.02f : 1f; _env.Environment.FogLightEnergy = on ? 0.02f : 1f; _env.Environment.GlowIntensity = on ? 0.9f : 0.35f;
    }
}