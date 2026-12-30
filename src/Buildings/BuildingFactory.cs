using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using Godot;

namespace CityGame;

/// <summary>
/// Turns a BuildingSpec into finished meshes. Models are cached and shared: Seed is reduced to a few variants per look,
/// and stage and wealth are rounded to the steps a look can show (see Reduce), which bounds memory.
/// </summary>
public static partial class BuildingFactory
{
    /// <summary>What is known about one look. The simple shape stays; detailed meshes are made when a building comes near and dropped when memory runs short.</summary>
    sealed class Entry { public volatile FarShape Shape; public volatile ArrayMesh Near; public volatile BuildingModel Model; public ParkingSpot[] Spots = Array.Empty<ParkingSpot>(); public LotPlan Plan = LotPlan.None; public volatile OutPlan People; public LotParking Straight; public int Asked, Users, Bytes; public ulong Used; /* faces whose back shows, see OpenSides */ public int[] Open; }

    static readonly ConcurrentDictionary<BuildingSpec, Entry> Cache = new();
    static volatile int _style;
    /// <summary>What local builders like: 0 = brick, siding and slate, 1 = San Diego stucco and clay tile. Changing it throws away finished models.</summary>
    public static int Style { get => _style; set { if (_style == value) return; _style = value; Cache.Clear(); Interlocked.Exchange(ref _nearBytes, 0); } }
    static ShaderMaterial _mat, _fitMat; static Shader _farShader, _stillShader; static long _nearBytes;
    [ThreadStatic] static MeshBuf _near, _far;

    /// <summary>The one opaque material for single buildings.</summary>
    public static Material Material => _mat;
    /// <summary>Its twin for a merged block of far ones, with a table of buildings of its own.</summary>
    internal static ShaderMaterial NewFarMaterial() => Dress(new ShaderMaterial { Shader = _stillShader });
    internal static Shader FarShader(bool still) => still ? _stillShader : _farShader;
    static readonly List<(StringName name, Variant v)> _looks = new();
    static ShaderMaterial Dress(ShaderMaterial m) { foreach (var (n, v) in _looks) m.SetShaderParameter(n, v); return m; }

    /// <summary>Number of finished models, and jobs waiting for a builder.</summary>
    public static int Ready { get { int n = 0; foreach (var e in Cache.Values) if (e.Shape != null) n++; return n; } }
    public static int Pending => Crew.Waiting;

    /// <summary>Main thread: load textures, set up the materials, start the builder threads.</summary>
    public static void Init()
    {
        if (_mat != null) return;
        void Set(string name, Variant v) => _looks.Add((name, v));
        Set("tex_albedo", GD.Load<Texture2DArray>("res://assets/buildings/bld_albedo.res"));
        Set("tex_normal", GD.Load<Texture2DArray>("res://assets/buildings/bld_normal.res"));
        Set("tex_signs", GD.Load<Texture2D>("res://assets/buildings/bld_signs.res"));
        Set("tex_brands", GD.Load<Texture2D>("res://assets/buildings/bld_brands.res")); Set("brand_colors", Brands.Colors()); Set("brand_pools", Brands.PoolTable()); Set("brand_tiers", Brands.Tiers);
        Set("styles", FacadeStyles.Table()); Set("players", Session.Lights);
        Set("trims", FacadeStyles.Trims());
        Set("layers", FacadeStyles.Layers());
        var shader = GD.Load<Shader>("res://shaders/bld_uber.gdshader"); _mat = Dress(new ShaderMaterial { Shader = shader });
        Shader With(string defines) => new() { Code = shader.Code.Replace("shader_type spatial;", "shader_type spatial;" + defines) };
        _farShader = With("\n#define FAR"); _stillShader = With("\n#define FAR\n#define STILL"); _fitMat = Dress(new ShaderMaterial { Shader = With("\n#define FIT") });
        Crew.Start();
    }

    /// <summary>Stop the builder threads before the game quits.</summary>
    public static void Shutdown() => Crew.Stop();

    static Entry Find(BuildingSpec spec) => Cache.GetOrAdd(spec, _ => new Entry());

    /// <summary>The finished model with both meshes, or null while it is being built in the background.</summary>
    public static BuildingModel Get(BuildingSpec spec)
    {
        spec = Reduce(spec); var e = Find(spec); if (e.Model != null) return e.Model;
        if ((Interlocked.Or(ref e.Asked, 4) & 4) == 0) Crew.Do(() => Whole(spec, e), true); return null;
    }

    /// <summary>The finished model; builds it on the calling thread if needed.</summary>
    public static BuildingModel GetNow(BuildingSpec spec) { spec = Reduce(spec); return Whole(spec, Find(spec)); }

    /// <summary>The simple shape for far away, or null while it is being built in the background.</summary>
    internal static FarShape Shape(BuildingSpec spec)
    {
        spec = Reduce(spec); var e = Find(spec); if (e.Shape != null) return e.Shape;
        if ((Interlocked.Or(ref e.Asked, 1) & 1) == 0) Crew.Do(() => { lock (e) if (e.Shape == null) Build(spec, e, false, true); }); return null;
    }

    /// <summary>Has the detailed mesh made in the background.</summary>
    internal static void Order(BuildingSpec spec) { spec = Reduce(spec); var e = Find(spec); if ((Interlocked.Or(ref e.Asked, 2) & 2) == 0) Crew.Do(() => { lock (e) if (e.Near == null) Build(spec, e, true, false); }, true); }
    /// <summary>The detailed mesh for one more building on screen, or null when there is none yet. Say Release when the building goes.</summary>
    internal static ArrayMesh Take(BuildingSpec spec) { if (!Cache.TryGetValue(Reduce(spec), out var e) || e.Near == null) return null; e.Users++; e.Used = Engine.GetProcessFrames(); return e.Near; }
    internal static void Release(BuildingSpec spec) { if (Cache.TryGetValue(Reduce(spec), out var e) && e.Users > 0) { e.Users--; e.Used = Engine.GetProcessFrames(); } }

    /// <summary>A detailed mesh of its own for one building, already bent to its lot. Worth the memory on integrated graphics, which draw it a third faster. Any thread.</summary>
    internal static ArrayMesh Fitted(BuildingSpec spec, in FarLot lot)
    {
        spec = Reduce(spec); var near = _near ??= new MeshBuf(); var far = _far ??= new MeshBuf(); near.Mute = false; far.Mute = true; var l = new Lot(spec, spec.Seed, near, far);
        try { l.Build(); } catch (Exception ex) { GD.PushError($"building {spec}: {ex}"); }
        var e = Find(spec); if (e.People == null) e.People = l.Outdoors(); OpenSides.Close(near, e.Open ??= OpenSides.Find(near), l.Pieces, true); near.Tall(lot.Shape.Height); var lods = FarShape.Lods(near); FarBaker.Fit(near, lot, l.Pieces); return near.ToMesh(_fitMat, lods);
    }

    /// <summary>Megabytes of detailed meshes that may stay in memory after their buildings went out of sight.</summary>
    static long Keep => (Gfx.Preset switch { GfxPreset.Low => 70L, GfxPreset.Medium => 130, GfxPreset.High => 600, _ => 2500 }) << 20;

    /// <summary>Drops the detailed meshes that nobody has looked at for longest, a few at a time. Main thread.</summary>
    internal static void Trim()
    {
        if (Interlocked.Read(ref _nearBytes) < Keep) return; var idle = new List<Entry>(); foreach (var e in Cache.Values) if (e.Near != null && e.Users == 0 && e.Model == null) idle.Add(e); idle.Sort((a, b) => a.Used.CompareTo(b.Used));
        for (int i = 0; i < Math.Min(idle.Count, 8) && Interlocked.Read(ref _nearBytes) > Keep; i++) { var e = idle[i]; var m = e.Near; e.Near = null; Interlocked.And(ref e.Asked, ~2); Interlocked.Add(ref _nearBytes, -e.Bytes); m.Dispose(); }
    }

    /// <summary>
    /// Parked-car places on a lot with this shape and the drives that lead to them, for a model that is ready. Both are already bent: only
    /// Building.Xform is left to do. A bent lot has more or fewer places than a straight one, because bays keep their size.
    /// </summary>
    public static LotParking Parking(BuildingSpec spec, Vector4 front, Vector4 back)
    {
        spec = Reduce(spec); if (!Cache.TryGetValue(spec, out var e) || e.Spots.Length == 0) return LotParking.None; var o = new Outline(new Vector2(spec.WidthCells, spec.DepthCells) * 8, front, back); if (o.Plain && e.Straight != null) return e.Straight;
        var p = e.Plan.Lay(o); if (o.Plain) e.Straight = p; return p;
    }
    /// <summary>Only the places of Parking.</summary>
    public static ParkingSpot[] ParkingSpots(BuildingSpec spec, Vector4 front, Vector4 back) => Parking(spec, front, back).Spots;

    /// <summary>The same for a straight lot. On a bent one use the version above.</summary>
    public static ParkingSpot[] ParkingSpots(BuildingSpec spec) => Cache.TryGetValue(Reduce(spec), out var e) ? e.Spots : Array.Empty<ParkingSpot>();

    static BuildingModel Whole(BuildingSpec spec, Entry e)
    {
        lock (e)
        {
            if (e.Model != null) return e.Model; var far = Build(spec, e, e.Near == null, true);
            return e.Model = new BuildingModel { Near = e.Near, Far = far.ToMesh(_mat), Height = e.Shape.Height, Bounds = e.Shape.Bounds, Trees = e.Shape.Trees };
        }
    }

    /// <summary>Works out a lot and keeps what was asked for. The caller holds the lock on e.</summary>
    static MeshBuf Build(BuildingSpec spec, Entry e, bool wantNear, bool wantFar)
    {
        var near = _near ??= new MeshBuf(); var far = _far ??= new MeshBuf(); near.Mute = !wantNear; far.Mute = !wantFar;
        var lot = new Lot(spec, spec.Seed, near, far);
        try { lot.Build(); }
        catch (Exception ex) { GD.PushError($"building {spec}: {ex}"); }
        var bounds = near.Bounds(); float floor = -4 + Terraces.Span(spec).low; if (bounds.Position.Y < floor) bounds = new Aabb(new Vector3(bounds.Position.X, floor, bounds.Position.Z), new Vector3(bounds.Size.X, bounds.End.Y - floor, bounds.Size.Z)); /* the wall under a lot goes deeper, but does not count for how big a building looks */ float height = MathF.Max(lot.Top, bounds.End.Y); e.Spots = lot.Spots.ToArray(); e.Plan = LotPlan.Of(lot); if (wantNear && e.People == null) e.People = lot.Outdoors();
        bool sign = spec.Look >= Look.SgEncinitas && spec.Look <= Look.SgOwn /* letters of light have no backs on purpose */; if (wantNear && !sign) OpenSides.Close(near, e.Open ??= OpenSides.Find(near), lot.Pieces, true); if (wantFar) { if (!sign) OpenSides.Close(far, OpenSides.Find(far), lot.Pieces, false); far.Tall(height); if (e.Shape == null) { var s = FarShape.From(far, height, bounds, lot.Trees.ToArray()); s.Front = FrontOf(spec, far); s.Pieces = lot.Pieces.FindAll(p => p.Far >= 0).ToArray(); s.Snug = lot.Hugs.ToArray(); s.Plan = e.Plan; e.Shape = s; } }
        if (wantNear) { var lods = FarShape.Lods(near); int idx = near.Indices; if (lods != null) foreach (var v in lods.Values) idx += v.AsInt32Array().Length; e.Bytes = near.Verts * 36 + idx * (near.Verts < 65536 ? 2 : 4); near.Tall(height); e.Near = near.ToMesh(_mat, lods); Interlocked.Add(ref _nearBytes, e.Bytes); }
        return far;
    }

    /// <summary>Reads off the finished mesh what meets the pavement, so the ground between a straight lot and a curved street can carry on the same way.</summary>
    static byte[] FrontOf(BuildingSpec spec, MeshBuf m)
    {
        const int fine = 4; int n = spec.WidthCells * 8 * fine; var kind = new byte[n]; var top = new float[n]; Array.Fill(top, -1); var hill = Terraces.Of(spec.Look); float fall = Terraces.Fall(spec.Seed), z = spec.DepthCells * 4f - 0.35f, hw = spec.WidthCells * 4f; // four points on every metre
        for (int i = 0; i + 2 < m.Indices; i += 3)
        {
            var a = m.P[m.I[i]]; var b = m.P[m.I[i + 1]]; var c = m.P[m.I[i + 2]]; if (hill != null) { a.Y -= hill.Lot(a.X, a.Z) * fall; b.Y -= hill.Lot(b.X, b.Z) * fall; c.Y -= hill.Lot(c.X, c.Z) * fall; } float y = Math.Max(a.Y, Math.Max(b.Y, c.Y)); if (y > 0.3f || m.N[m.I[i]].Y < 0.8f || Math.Max(a.Z, Math.Max(b.Z, c.Z)) < z || Math.Min(a.Z, Math.Min(b.Z, c.Z)) > z) continue; var tex = (Tex)m.C0[m.I[i] * 4 + 3]; byte k = tex == Tex.Asphalt ? (byte)1 : tex is Tex.Grass or Tex.Leaves or Tex.Soil or Tex.Gravel ? (byte)0 : (byte)2;
            float den = (b.Z - c.Z) * (a.X - c.X) + (c.X - b.X) * (a.Z - c.Z); if (MathF.Abs(den) < 1e-6f) continue; int x0 = Math.Max(0, (int)((Math.Min(a.X, Math.Min(b.X, c.X)) + hw) * fine)), x1 = Math.Min(n - 1, (int)((Math.Max(a.X, Math.Max(b.X, c.X)) + hw) * fine));
            for (int x = x0; x <= x1; x++) { float px = (x + 0.5f) / fine - hw, u = ((b.Z - c.Z) * (px - c.X) + (c.X - b.X) * (z - c.Z)) / den, v = ((c.Z - a.Z) * (px - c.X) + (a.X - c.X) * (z - c.Z)) / den; if (u < -0.001f || v < -0.001f || u + v > 1.001f) continue; float h = u * a.Y + v * b.Y + (1 - u - v) * c.Y; if (h > top[x]) { top[x] = h; kind[x] = k; } }
        }
        return kind;
    }
    /// <summary>What a lot has along its front edge, or null while its shape is still being worked out.</summary>
    public static byte[] Front(BuildingSpec spec) => Shape(spec)?.Front;

    // ------------------------------------------------------------ variants

    /// <summary>How many different models one look has per size, stage and wealth.</summary>
    public static int Variants(Look look) => Terraces.Of(look) != null ? Terraces.Steps * 2 + 1 : look >= Look.UqStacked ? Special.Of(look) is { Many: true } ? 8 : Special.Of(look)?.Rare == true ? 3 : 1 : look switch
    {
        Look.CottageLow or Look.House or Look.SmallHouse or Look.RowHouse or Look.ShopSmall or Look.MixedUse or Look.WalkUp or Look.ApartmentSlab or Look.OfficeLow => 8,
        >= Look.Duplex and <= Look.LiveWork or Look.GardenApartment => 8,
        >= Look.GasStation and <= Look.MedicalPlaza => 4, Look.OfficeWarehouse or >= Look.ApartmentMid and <= Look.OfficeHigh => 6,
        >= Look.CoalPlant and <= Look.BusDepot => 3,
        >= Look.DogPark => 3,
        _ => 6
    };

    /// <summary>Towers that may be modern glass in a Main downtown: about two in three of them, the others stay as they are everywhere.</summary>
    public static bool Glassy(Look look) => look is Look.OfficeMid or Look.OfficeHigh or Look.OfficeTower or Look.ApartmentTower;
    /// <summary>Which of the variants a seed gives.</summary>
    public static int VariantOf(Look look, int seed) { if (Terraces.Of(look) != null) return (int)((uint)seed % (uint)Variants(look)); /* the seed says how steep it is */ uint h = (uint)seed * 2654435761u; h ^= h >> 15; return (int)(h % (uint)Variants(look)); }

    /// <summary>Round a spec to one that is really built, so equal-looking lots share one model.</summary>
    public static BuildingSpec Reduce(BuildingSpec s)
    {
        int variant = VariantOf(s.Look, s.Seed), core = 0; if (s.Core == 1 && Glassy(s.Look)) { uint h = (uint)s.Seed * 2246822519u; h ^= h >> 13; h *= 3266489917u; h ^= h >> 16; if (h % 100 < 65) { core = 1; variant = (int)(h / 100 % Lot.GlassKinds); } }
        int stage = Math.Clamp((int)s.Stage, 1, 8), wealth = Math.Clamp((int)s.Wealth, 1, 3);
        switch (s.Look)
        {
            case Look.SmallHouse: stage = 2; break;
            case Look.CottageLow: stage = stage < 5 ? 2 : 5; wealth = 1; break;
            case Look.House: stage = stage < 4 ? 2 : 5; wealth = Math.Max(2, wealth); break;
            case Look.Mansion: stage = stage < 4 ? 2 : 5; wealth = 3; break;
            case >= Look.ApartmentMid and <= Look.OfficeHigh: stage = Math.Max(stage, 4); break;
            case Look.CottageCourt: stage = stage <= 2 ? 2 : 3; break; // loose or tight
            case Look.GardenApartment: stage = Math.Min(stage, 3); break;
            case Look.OfficeWarehouse: stage = stage < 3 ? 2 : stage < 6 ? 4 : 7; wealth = 2; break;
            case >= Look.Duplex and <= Look.LiveWork: stage = stage <= 2 ? 2 : stage <= 4 ? 3 : 5; break;
            case >= Look.OfficeSmall and <= Look.Distribution: stage = stage < 3 ? 2 : stage < 6 ? 4 : 7; wealth = 2; break;
            case Look.Flagship or Look.DepartmentStore or Look.MedicalPlaza: stage = stage < 5 ? 3 : 6; break;
            case >= Look.GasStation and <= Look.MedicalPlaza: stage = 4; break; // one size of building, three levels of wealth
            case >= Look.UcConcrete and <= Look.UcTower: stage = Math.Min(stage, 5); wealth = 2; break; // more or fewer floors
            case >= Look.CoalPlant: stage = 4; wealth = 2; break;
            case >= Look.Farm: stage = stage < 3 ? 2 : stage < 6 ? 5 : 8; wealth = 2; break;
            case Look.ShopSmall or Look.Diner or Look.StripMall: stage = stage < 5 ? 2 : 6; break;
        }
        return new BuildingSpec(s.Look, s.WidthCells, s.DepthCells, (byte)stage, (byte)wealth, variant, s.Park, (byte)core);
    }

    // ------------------------------------------------------------ sizes

    /// <summary>
    /// Lot sizes that look right, in 8 m cells. Buildings keep a sensible depth; what is left becomes a yard, garden or parking court.
    /// Sizes up to two cells beyond these limits are also built without errors (see the "sizes" test).
    /// </summary>
    public static (int minW, int maxW, int minD, int maxD) SizeRange(Look look) => Special.Of(look) is { } odd ? (odd.MinW, odd.MaxW, odd.MinD, odd.MaxD) : look switch
    {
        Look.CottageLow => (2, 3, 3, 6), Look.SmallHouse => (1, 3, 2, 6),
        Look.House => (2, 3, 3, 6),
        Look.Mansion => (4, 6, 4, 6),
        Look.RowHouse => (1, 1, 3, 6),
        Look.WalkUp => (2, 4, 3, 6),
        Look.ApartmentSlab => (3, 6, 3, 6),
        Look.ApartmentTower or Look.ApartmentMid => (3, 6, 4, 6), Look.OfficeHigh => (4, 6, 4, 6), Look.MixedTall or Look.OfficeBlock => (3, 6, 3, 6),
        Look.ShopSmall => (1, 3, 2, 6),
        Look.Diner => (3, 5, 3, 6),
        Look.StripMall => (5, 9, 4, 6),
        Look.MixedUse => (1, 4, 2, 6),
        Look.OfficeLow => (3, 5, 3, 6),
        Look.OfficeMid => (3, 5, 3, 6),
        Look.OfficeTower => (4, 6, 4, 6),
        Look.Hotel => (3, 5, 3, 6),
        Look.Farm => (6, 12, 6, 12),
        Look.Workshop => (3, 5, 3, 6),
        Look.Factory => (5, 10, 5, 9),
        Look.Warehouse => (5, 9, 5, 8),
        Look.Refinery => (7, 12, 7, 12),
        Look.TechCampus => (5, 9, 5, 8),
        Look.Duplex => (2, 2, 3, 6), Look.Triplex => (2, 2, 3, 6), Look.Fourplex => (2, 3, 3, 6), Look.CottageCourt => (4, 8, 4, 6), Look.GardenApartment => (4, 7, 4, 6), Look.CourtyardApartment => (4, 6, 4, 6), Look.LiveWork => (1, 1, 2, 6),
        Look.OfficeSmall => (2, 3, 3, 6), Look.OfficePark => (5, 7, 4, 6), Look.LightFactory => (4, 7, 4, 6), Look.FlexIndustrial => (3, 6, 3, 6), Look.Distribution => (6, 9, 5, 6), Look.OfficeWarehouse => (6, 10, 5, 6),
        Look.GasStation => (4, 6, 4, 6), Look.Convenience => (2, 4, 3, 6), Look.FastFood => (4, 6, 4, 6), Look.CoffeeDrive => (3, 4, 4, 6), Look.Grocery => (6, 9, 5, 6), Look.BigBox => (7, 10, 5, 6), Look.Pharmacy => (4, 6, 4, 6), Look.BankBranch => (4, 5, 4, 6),
        Look.AutoRepair => (3, 5, 4, 6), Look.CarWash => (4, 6, 4, 6), Look.CarDealer => (6, 10, 5, 6), Look.Gym => (3, 5, 4, 6), Look.Cinema => (5, 8, 5, 6), Look.BowlingAlley => (5, 7, 5, 6), Look.Taproom => (2, 4, 4, 6), Look.PatioRestaurant => (2, 4, 4, 6),
        Look.FoodHall => (4, 7, 4, 6), Look.Showroom => (3, 6, 4, 6), Look.BoutiqueRow => (2, 6, 3, 6), Look.Flagship => (3, 5, 4, 6), Look.DepartmentStore => (5, 8, 5, 6), Look.Motel => (5, 8, 5, 6), Look.SelfStorage => (5, 8, 5, 6), Look.MedicalPlaza => (4, 7, 5, 6),
        _ => (CivicSize(look).w, CivicSize(look).w, CivicSize(look).d, CivicSize(look).d)
    };

    /// <summary>Lot size of player-placed buildings, in 8 m cells.</summary>
    public static (int w, int d) CivicSize(Look look) => look switch
    {
        Look.CoalPlant => (24, 20), Look.GasPlant => (14, 12), Look.WindTurbine => (3, 3), Look.SolarFarm => (14, 14),
        Look.WaterPump => (4, 4), Look.WaterTower => (3, 3), Look.Landfill => (16, 16), Look.Incinerator => (12, 10),
        Look.PoliceStation => (5, 5), Look.FireStation => (5, 5), Look.Clinic => (4, 4), Look.Hospital => (12, 10),
        Look.ElementarySchool => (9, 8), Look.HighSchool => (13, 12), Look.College => (16, 14), Look.Library => (6, 5),
        Look.SmallPark => (3, 3), Look.Playground => (3, 3), Look.LargePark => (12, 12), Look.Plaza => (5, 5), Look.SportsField => (10, 14),
        Look.CityHall => (9, 8), Look.Museum => (9, 7), Look.Stadium => (24, 24), Look.BusDepot => (10, 9),
        Look.DogPark => (4, 3), Look.CommunityGarden => (3, 3), Look.SportsCourts => (4, 4), Look.SkatePark => (4, 3), Look.LinearPark => (8, 2), Look.WaterfrontPark => (8, 4), Look.NatureReserve => (10, 8),
        Look.ParkingSmall => (3, 3), Look.ParkingLot => (6, 5), Look.ParkingSolar => (8, 6), Look.ParkingGarage => (6, 5), Look.TrainStation => (12, 4), Look.SubwayStation => (3, 2), Look.TramDepot => (7, 6), Look.TrainTransfer => (12, 10), Look.CitySchool => (5, 5), Look.CityHighSchool => (7, 6), Look.CityCollege => (8, 6), Look.PolicePost => (3, 4), Look.PoliceHQ => (6, 5), Look.FireHouse => (3, 4), Look.HealthCenter => (4, 4), Look.BranchLibrary => (3, 3),
        _ => Special.Of(look) is { } own ? (own.W, own.D) : (4, 4)
    };

    /// <summary>Storeys above ground for multi-storey looks (1..8 stage).</summary>
    public static int Floors(Look look, int stage)
    {
        float t = Math.Clamp((stage - 1) / 7f, 0, 1); int L(float a, float b) => (int)MathF.Round(a + (b - a) * t);
        return look switch
        {
            Look.RowHouse => stage < 3 ? 2 : stage < 7 ? 3 : 4,
            Look.WalkUp => L(3, 5), Look.ApartmentSlab => L(6, 14), Look.ApartmentTower => L(15, 45),
            Look.ShopSmall => stage < 5 ? 1 : 2, Look.MixedUse => L(3, 7),
            Look.OfficeLow => L(3, 8), Look.OfficeMid => L(9, 20), Look.OfficeTower => L(20, 60), Look.Hotel => L(6, 25),
            Look.ApartmentMid => stage switch { <= 4 => 13, 5 => 17, 6 => 22, 7 => 28, _ => 33 }, Look.MixedTall => stage switch { <= 4 => 9, 5 => 12, 6 => 17, 7 => 22, _ => 26 }, Look.OfficeBlock => stage switch { <= 4 => 8, 5 => 10, 6 => 12, _ => 14 }, Look.OfficeHigh => stage switch { <= 5 => 21, 6 => 26, 7 => 35, _ => 42 },
            _ => 1
        };
    }

    /// <summary>Typical height in metres, for planning views and shadows.</summary>
    public static float HeightFor(Look look, int stage) => Special.Of(look) is { } odd ? odd.Many && !odd.Street ? Lot.CampusHeight(look, stage) : odd.Height : look switch
    {
        Look.CottageLow => 6.5f, Look.SmallHouse => 7f, Look.House => stage < 4 ? 7f : 9.5f, Look.Mansion => 13f,
        Look.RowHouse => Floors(look, stage) * 3.1f + 3f,
        Look.WalkUp => Floors(look, stage) * 3.1f + 2f, Look.ApartmentSlab => Floors(look, stage) * 3f + 5f, Look.ApartmentTower => Floors(look, stage) * 3.1f + 8f,
        Look.ShopSmall => Floors(look, stage) * 3.6f + 1.5f, Look.MixedUse => 4.2f + (Floors(look, stage) - 1) * 3.2f + 2f,
        Look.OfficeLow or Look.OfficeMid or Look.OfficeBlock or Look.OfficeHigh => Floors(look, stage) * 3.8f + 5f, Look.ApartmentMid or Look.MixedTall => Floors(look, stage) * 3.1f + 6f, Look.OfficeTower => Floors(look, stage) * 3.9f + 14f, Look.Hotel => Floors(look, stage) * 3.2f + 7f,
        Look.Diner => 7f, Look.StripMall => 7f, Look.Farm => 12f, Look.Workshop => 8f, Look.Factory => 24f, Look.Warehouse => 12f, Look.Refinery => 45f, Look.TechCampus => 14f,
        Look.CoalPlant => 120f, Look.GasPlant => 45f, Look.WindTurbine => 135f, Look.SolarFarm => 4f, Look.WaterPump => 8f, Look.WaterTower => 38f, Look.Landfill => 14f, Look.Incinerator => 70f,
        Look.PoliceStation => 32f, Look.FireStation => 17f, Look.Clinic => 8f, Look.Hospital => 42f, Look.ElementarySchool => 11f, Look.HighSchool => 16f, Look.College => 30f, Look.Library => 16f,
        Look.CitySchool => 20f, Look.CityHighSchool => 32f, Look.CityCollege => 52f, Look.PolicePost => 17f, Look.PoliceHQ => 44f, Look.FireHouse => 16f, Look.HealthCenter => 26f, Look.BranchLibrary => 12f, Look.CityHall => 45f, Look.Museum => 22f, Look.Stadium => 38f, Look.BusDepot => 10f,
        Look.Duplex => stage < 3 ? 7f : 9.5f, Look.Triplex => 11f, Look.Fourplex => 9.5f, Look.CottageCourt => stage < 3 ? 6.5f : 9f, Look.GardenApartment => 9f, Look.CourtyardApartment => (stage <= 2 ? 3 : stage <= 4 ? 4 : 5) * 3.05f + 2.5f, Look.LiveWork => 14f,
        Look.OfficeSmall => 8f, Look.OfficePark => 15f, Look.LightFactory => 10f, Look.FlexIndustrial => 7f, Look.Distribution => 15f, Look.OfficeWarehouse => 11.5f,
        Look.ParkingSmall => 6f, Look.ParkingLot or Look.ParkingSolar => 8f, Look.ParkingGarage => 20f, Look.TrainStation => 19f, Look.SubwayStation => 6f, Look.TramDepot => 12f, Look.TrainTransfer => 19f,
        Look.GasStation => 7f, Look.Convenience => 6f, Look.FastFood => 7f, Look.CoffeeDrive => 7f, Look.Grocery => 10f, Look.BigBox => 12f, Look.Pharmacy => 8f, Look.BankBranch => 8f, Look.AutoRepair => 7f, Look.CarWash => 8f, Look.CarDealer => 9f, Look.Gym => 9f, Look.Cinema => 13f, Look.BowlingAlley => 10f, Look.Taproom => 8f, Look.PatioRestaurant => 8f,
        Look.FoodHall => 11f, Look.Showroom => 9f, Look.BoutiqueRow => 7f, Look.Flagship => stage < 5 ? 11.5f : 16f, Look.DepartmentStore => stage < 5 ? 17f : 21f, Look.Motel => 8f, Look.SelfStorage => 10f, Look.MedicalPlaza => stage < 5 ? 9f : 13f, _ => 5f
    };

    // ------------------------------------------------------------ bent lots

    /// <summary>
    /// Where a point of the rectangular lot ends up when its corners are moved. Same map as the WARP vertices in the shader: looks that
    /// stand on their own keep to the snug outline (see Outline).
    /// front = (FL.x, FL.z, FR.x, FR.z), back = (BL.x, BL.z, BR.x, BR.z), offsets in metres.
    /// </summary>
    public static Vector3 WarpPoint(BuildingSpec spec, Vector4 front, Vector4 back, Vector3 local)
    {
        var p = new Outline(new Vector2(spec.WidthCells, spec.DepthCells) * 8, front, back).Map(local.X, local.Z, Lot.Loose(spec.Look)); return new Vector3(p.X, local.Y, p.Y);
    }

    /// <summary>Bounds of a model on a bent lot. Give this to the instance as its custom AABB, or it may be culled too early.</summary>
    public static Aabb WarpBounds(BuildingSpec spec, BuildingModel model, Vector4 front, Vector4 back) => WarpBounds(spec, model.Bounds, front, back);
    public static Aabb WarpBounds(BuildingSpec spec, Aabb b, Vector4 front, Vector4 back)
    {
        var o = new Outline(new Vector2(spec.WidthCells, spec.DepthCells) * 8, front, back); Vector3 At(Vector3 q) { var p = o.Map(q.X, q.Z, false); return new Vector3(p.X, q.Y, p.Y); } var r = new Aabb(At(b.Position), Vector3.Zero);
        for (int i = 1; i < 8; i++) r = r.Expand(At(b.GetEndpoint(i)));
        return r.Grow(1f);
    }
}
