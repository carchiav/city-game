using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

public enum BuildState : byte { Construction, Active, Abandoned }

/// <summary>A lot with something on it: grown by the simulation or placed by the player.</summary>
public sealed class Building
{
    public int Id; public BuildingSpec Spec; public Zone Zone; public Dev Dev; public BuildState State;
    /// <summary>Ground corners: front-left, front-right, back-right, back-left as seen from the road.</summary>
    public Vector2[] Ground = Array.Empty<Vector2>();
    public Rect2 Box; public Vector2 Center; public float Y;
    /// <summary>Unit vector from the lot towards its road.</summary>
    public Vector2 Front;
    public RoadEdge Edge; public float EdgeS; public int EdgeSide;
    public readonly List<ZoneCell> Cells = new();
    public CivicDef Civic;

    /// <summary>People (homes) or jobs (workplaces) when full, and how full it is.</summary>
    public int Capacity; public float Occupancy;
    /// <summary>Number of homes on a residential lot.</summary>
    public int Homes;
    public int Count => (int)MathF.Round(Capacity * Occupancy);
    public bool IsHome => Dev <= Dev.R3 && Civic == null;
    public bool IsJob => Civic != null || Dev > Dev.R3;
    public int Wealth => Spec.Wealth;

    public float Progress; // construction 0..1
    public bool Powered = true, Watered = true;
    public float Desirability, Commute, Education = 40, Unhappy, Age;
    public string Name;
    public Look Look => Spec.Look;

    /// <summary>Share of its children in school and how well they are taught, by level. For schools: pupils and places.</summary>
    public readonly float[] Schooled = new float[3], Taught = new float[3]; public float Users, Places;
    /// <summary>Placed by hand in dev mode: always supplied, never replaced. Gift: costs the city nothing to run.</summary>
    public bool Fixed, Gift;
    /// <summary>The trees that belong to the lot are in the ground.</summary>
    public bool Planted;
    // Rendering: set by BuildingView.
    public object View;

    public void SetGround(Vector2[] quad)
    {
        Ground = quad; Box = Poly.Bounds(quad, 0.5f); Center = (quad[0] + quad[1] + quad[2] + quad[3]) * 0.25f;
        // Back towards front, kept square to the front edge.
        var f = quad[1] - quad[0]; var n = new Vector2(f.Y, -f.X).Normalized();
        Front = n.Dot((quad[0] + quad[1]) * 0.5f - Center) >= 0 ? n : -n;
    }
    public Vector2 FrontMid => (Ground[0] + Ground[1]) * 0.5f;
    public float Width => Ground[0].DistanceTo(Ground[1]);

    /// <summary>Lot space to world: +Z to the road, +X to the viewer's right when facing the lot.</summary>
    public Transform3D Xform()
    {
        var z = new Vector3(Front.X, 0, Front.Y); var x = Vector3.Up.Cross(z);
        return new Transform3D(new Basis(x, Vector3.Up, z), new Vector3(Center.X, Y, Center.Y));
    }

    /// <summary>Corner offsets from the plain rectangle, for the warping shader.</summary>
    public (Vector4 front, Vector4 back) Warp()
    {
        float w = Spec.WidthCells * W.Cell * 0.5f, d = Spec.DepthCells * W.Cell * 0.5f;
        var x = new Vector2(Front.Y, -Front.X); // matches Up x Z above, flattened to (x, z)
        Vector2 L(Vector2 p, float nx, float nz) { var v = p - Center; return new Vector2(v.Dot(x) - nx, v.Dot(Front) - nz); }
        var fl = L(Ground[0], -w, d); var fr = L(Ground[1], w, d); var br = L(Ground[2], w, -d); var bl = L(Ground[3], -w, -d);
        return (new Vector4(fl.X, fl.Y, fr.X, fr.Y), new Vector4(bl.X, bl.Y, br.X, br.Y));
    }
}

/// <summary>Something the player places: utilities, services, parks and landmarks.</summary>
public sealed class CivicDef
{
    public Look Look; public string Name, Group, Blurb; public int Cost, Monthly, Jobs; public float Each; public bool HalfState;
    public float Power, Water, Garbage;          // supplied per month (MW, thousand m3, tonnes)
    public float Police, Fire, Health, School, High, College, Culture, Park; // strength 0..1 at the door
    public float Radius;                          // metres
    public float Air, Noise, Value;               // pollution, noise and land value effect at the door
    public float CapR, CapC, CapI;                // demand cap relief
    public int Students;

    public static readonly CivicDef[] All =
    {
        new() { Look = Look.WindTurbine, Group = "Power", Name = "Wind turbine", Blurb = "A little clean power anywhere. Pays for itself, slowly.", Cost = 2800000, Monthly = 8000, Each = 0f, Power = 6, Jobs = 1, Noise = 0.15f, Radius = 150 },
        new() { Look = Look.SolarFarm, Group = "Power", Name = "Solar farm", Blurb = "Clean and quiet, but takes room.", Cost = 12500000, Monthly = 22000, Each = 0f, Power = 28, Jobs = 6, Radius = 100 },
        new() { Look = Look.GasPlant, Group = "Power", Name = "Gas power plant", Blurb = "Medium output with some smoke.", Cost = 19000000, Monthly = 365000, Each = 0f, Power = 85, Jobs = 22, Air = 0.45f, Noise = 0.4f, Value = -0.3f, Radius = 420 },
        new() { Look = Look.CoalPlant, Group = "Power", Name = "Coal power plant", Blurb = "Lots of cheap power, lots of smoke. Keep it far from homes.", Cost = 52000000, Monthly = 480000, Each = 0f, Power = 150, Jobs = 70, Air = 1f, Noise = 0.6f, Value = -0.5f, Radius = 750 },
        new() { Look = Look.WaterPump, Group = "Water", Name = "Water pump", Blurb = "Pumps from a shore or the ground. Pollution cuts its output.", Cost = 14000000, Monthly = 45000, Each = 0f, Water = 60, Jobs = 4, Radius = 60 },
        new() { Look = Look.WaterTower, Group = "Water", Name = "Water tower", Blurb = "Small supply for a young town.", Cost = 4200000, Monthly = 9000, Each = 0f, Water = 18, Jobs = 1, Radius = 60 },
        new() { Look = Look.Landfill, Group = "Garbage", Name = "Landfill", Blurb = "Big and smelly, but far cheaper than paying a hauler.", Cost = 26000000, Monthly = 120000, Each = 0f, Garbage = 90, Jobs = 14, Air = 0.35f, Value = -0.6f, Radius = 380 },
        new() { Look = Look.Incinerator, Group = "Garbage", Name = "Waste-to-energy plant", Blurb = "Burns garbage and makes some power.", Cost = 210000000, Monthly = 900000, Each = 0f, Garbage = 220, Power = 22, Jobs = 40, Air = 0.55f, Noise = 0.3f, Value = -0.35f, Radius = 480 },
        new() { Look = Look.PoliceStation, Group = "Safety", Name = "Police station", Blurb = "Keeps crime down nearby.", Cost = 18000000, Monthly = 110000, Each = 28f, Police = 1f, Jobs = 45, Radius = 1100, Value = 0.05f },
        new() { Look = Look.FireStation, Group = "Safety", Name = "Fire station", Blurb = "Stops fires before they spread.", Cost = 22200000, Monthly = 150000, Each = 9f, Fire = 1f, Jobs = 36, Radius = 1150, Value = 0.04f },
        new() { Look = Look.Clinic, Group = "Health", Name = "Clinic", Blurb = "Basic care for a neighbourhood.", Cost = 14000000, Monthly = 45000, Each = 10f, Health = 0.7f, Jobs = 28, Radius = 900, Value = 0.08f },
        new() { Look = Look.Hospital, Group = "Health", Name = "Hospital", Blurb = "Full care for a large district.", Cost = 175000000, Monthly = 500000, Each = 12f, Health = 1f, Jobs = 260, Radius = 2100, Value = 0.10f, Noise = 0.1f },
        new() { Look = Look.ElementarySchool, Group = "Education", Name = "Elementary school", Blurb = "Children near a school grow up better educated.", Cost = 24000000, Monthly = 120000, Each = 1350f, HalfState = true, School = 1f, Students = 700, Jobs = 40, Radius = 850, Value = 0.10f },
        new() { Look = Look.HighSchool, Group = "Education", Name = "High school", Blurb = "Opens the door to better-paid work.", Cost = 80000000, Monthly = 280000, Each = 1500f, HalfState = true, High = 1f, Students = 1400, Jobs = 85, Radius = 1500, Value = 0.10f },
        new() { Look = Look.College, Group = "Education", Name = "College", Blurb = "Draws offices and high tech.", Cost = 120000000, Monthly = 400000, Each = 1000f, HalfState = true, College = 1f, Students = 3000, Jobs = 240, Radius = 3200, Value = 0.15f, CapC = 3000, CapI = 1500 },
        new() { Look = Look.Library, Group = "Education", Name = "Library", Blurb = "Keeps adults learning.", Cost = 28040000, Monthly = 75000, Each = 3f, Culture = 0.7f, Jobs = 14, Radius = 900, Value = 0.10f },
        new() { Look = Look.SmallPark, Group = "Parks", Name = "Pocket park", Blurb = "A patch of green lifts the whole block.", Cost = 1400000, Monthly = 2500, Each = 0f, Park = 0.45f, Jobs = 0, Radius = 260, Value = 0.20f, CapR = 160 },
        new() { Look = Look.Playground, Group = "Parks", Name = "Playground", Blurb = "Families love it.", Cost = 1600000, Monthly = 3000, Each = 0f, Park = 0.5f, Radius = 300, Value = 0.20f, CapR = 220 },
        new() { Look = Look.Plaza, Group = "Parks", Name = "Plaza", Blurb = "Paving, trees and a fountain. Good near shops and offices.", Cost = 3200000, Monthly = 5000, Each = 0f, Park = 0.45f, Radius = 300, Value = 0.28f, CapC = 260, CapR = 60 },
        new() { Look = Look.SportsField, Group = "Parks", Name = "Sports field", Blurb = "Room to run.", Cost = 6200000, Monthly = 9000, Each = 0f, Park = 0.6f, Radius = 480, Value = 0.18f, CapR = 420, Noise = 0.1f },
        new() { Look = Look.LargePark, Group = "Parks", Name = "City park", Blurb = "Ponds, paths and big trees. Raises land value a long way out.", Cost = 6500000, Monthly = 14000, Each = 0f, Park = 1f, Radius = 800, Value = 0.45f, CapR = 1500, CapC = 300, Jobs = 8 },
        new() { Look = Look.DogPark, Group = "Parks", Name = "Dog park", Blurb = "Off the leash. Neighbours meet here twice a day.", Cost = 900000, Monthly = 2500, Each = 0f, Park = 0.45f, Radius = 340, Value = 0.14f, CapR = 240, Noise = 0.05f },
        new() { Look = Look.CommunityGarden, Group = "Parks", Name = "Community garden", Blurb = "Raised beds tended by the block. Cheap, small and well loved.", Cost = 350000, Monthly = 800, Each = 0f, Park = 0.4f, Culture = 0.15f, Radius = 280, Value = 0.18f, CapR = 200 },
        new() { Look = Look.SportsCourts, Group = "Parks", Name = "Tennis and basketball courts", Blurb = "Courts with lights. Busy after work.", Cost = 1800000, Monthly = 3000, Each = 0f, Park = 0.55f, Radius = 420, Value = 0.15f, CapR = 340, Noise = 0.08f },
        new() { Look = Look.SkatePark, Group = "Parks", Name = "Skate park", Blurb = "Bowls and rails. Gives teenagers somewhere to be.", Cost = 2600000, Monthly = 2500, Each = 0f, Park = 0.45f, Police = 0.12f, Radius = 380, Value = 0.08f, CapR = 260, Noise = 0.12f },
        new() { Look = Look.LinearPark, Group = "Parks", Name = "Linear park", Blurb = "A long green strip with a winding path. Fits beside a road or a foot path.", Cost = 900000, Monthly = 2000, Each = 0f, Park = 0.55f, Radius = 420, Value = 0.28f, CapR = 380 },
        new() { Look = Look.WaterfrontPark, Group = "Parks", Name = "Waterfront park", Blurb = "A promenade by the water. Has to be close to the shore.", Cost = 4500000, Monthly = 7000, Each = 0f, Park = 0.85f, Radius = 700, Value = 0.50f, CapR = 900, CapC = 400, Jobs = 4 },
        new() { Look = Look.NatureReserve, Group = "Parks", Name = "Nature reserve", Blurb = "Woods, meadow and a trail. Big, quiet and cheap to run.", Cost = 1200000, Monthly = 3000, Each = 0f, Park = 0.8f, Radius = 900, Value = 0.30f, CapR = 1100, Jobs = 2 },
        new() { Look = Look.CityHall, Group = "Landmarks", Name = "City hall", Blurb = "The heart of town.", Cost = 70000000, Monthly = 220000, Each = 0f, Culture = 0.4f, Radius = 900, Value = 0.40f, CapR = 1200, CapC = 1800, Jobs = 110 },
        new() { Look = Look.Museum, Group = "Landmarks", Name = "Museum", Blurb = "Culture for the whole city.", Cost = 85000000, Monthly = 240000, Each = 0f, Culture = 1f, Radius = 1800, Value = 0.35f, CapR = 1500, CapC = 1500, Jobs = 70 },
        new() { Look = Look.Stadium, Group = "Landmarks", Name = "Stadium", Blurb = "Crowds, noise and civic pride.", Cost = 310000000, Monthly = 450000, Each = 0f, Park = 0.5f, Radius = 1500, Value = 0.15f, Noise = 0.6f, CapR = 5000, CapC = 3500, Jobs = 180 },
        new() { Look = Look.BusDepot, Group = "Transit", Name = "Bus depot", Blurb = "Buses serve roads within 1.6 km and take cars off the street.", Cost = 38000000, Monthly = 420000, Each = 0f, Radius = 1600, Jobs = 60, Noise = 0.25f, Value = -0.05f },
    };
    public static CivicDef Of(Look l) => All.FirstOrDefault(d => d.Look == l);
}

/// <summary>What the simulation builds for a developer type on a zone at a given size.</summary>
public static class Lots
{
    public static readonly string[] DevName = { "Low-income homes", "Middle-income homes", "High-income homes", "Discount shops", "Shops", "Luxury shops", "Offices", "Corporate offices", "Farms", "Warehousing", "Light manufacturing", "High tech" };
    public static readonly string[] DevShort = { "R$", "R$$", "R$$$", "Cs$", "Cs$$", "Cs$$$", "Co$$", "Co$$$", "I-Ag", "I-D", "I-M", "I-HT" };

    public static int WealthOf(Dev d) => d switch { Dev.R1 or Dev.CS1 or Dev.ID or Dev.IR => 1, Dev.R2 or Dev.CS2 or Dev.CO2 or Dev.IM => 2, _ => 3 };

    public static readonly Dev[][] ByZone =
    {
        Array.Empty<Dev>(),
        new[] { Dev.R1, Dev.R2, Dev.R3 }, new[] { Dev.R1, Dev.R2, Dev.R3 }, new[] { Dev.R1, Dev.R2, Dev.R3 },
        new[] { Dev.CS1, Dev.CS2, Dev.CS3, Dev.CO2 }, new[] { Dev.CS1, Dev.CS2, Dev.CS3, Dev.CO2, Dev.CO3 }, new[] { Dev.CS1, Dev.CS2, Dev.CS3, Dev.CO2, Dev.CO3 },
        new[] { Dev.IR }, new[] { Dev.ID, Dev.IM, Dev.IHT }, new[] { Dev.ID, Dev.IM, Dev.IHT }, Array.Empty<Dev>()
    };

    public static (int min, int max) Stages(Zone z) => z switch
    {
        Zone.ResLow or Zone.ComLow => (1, 3), Zone.ResMed or Zone.ComMed => (2, 5), Zone.IndAgri => (1, 2), Zone.IndMed => (1, 4), Zone.IndHigh => (2, 7), _ => (3, 8)
    };

    static Look Pick(Random rng, params Look[] l) => l[rng.Next(l.Length)];

    public static Look PickLook(Zone z, Dev d, int stage, Random rng) => z switch
    {
        Zone.ResLow => d == Dev.R3 ? Look.Mansion : rng.Next(10) switch { 0 or 1 => Look.Duplex, 2 => Look.CottageCourt, _ => d == Dev.R1 ? Look.CottageLow : Look.House },
        Zone.ResMed => stage <= 2 ? Pick(rng, Look.Duplex, Look.RowHouse, Look.RowHouse, Look.Triplex, Look.CottageCourt)
            : stage == 3 ? Pick(rng, Look.Triplex, Look.Fourplex, Look.Fourplex, Look.RowHouse, Look.RowHouse, Look.CottageCourt, Look.LiveWork, Look.WalkUp)
            : stage == 4 ? Pick(rng, Look.CourtyardApartment, Look.CourtyardApartment, Look.WalkUp, Look.WalkUp, Look.Fourplex, Look.LiveWork, Look.RowHouse)
            : Pick(rng, Look.CourtyardApartment, Look.CourtyardApartment, Look.WalkUp, Look.WalkUp, Look.ApartmentSlab),
        Zone.ResHigh => stage <= 3 ? Look.WalkUp : stage <= 6 ? Look.ApartmentSlab : Look.ApartmentTower,
        Zone.ComLow => d == Dev.CO2 ? (stage <= 2 ? Look.OfficeSmall : Pick(rng, Look.OfficeSmall, Look.OfficePark)) : rng.Next(5) switch { 0 => Look.Diner, 1 => Look.StripMall, _ => Look.ShopSmall },
        Zone.ComMed => d >= Dev.CO2 ? (stage <= 2 ? Look.OfficeSmall : stage <= 4 ? Pick(rng, Look.OfficeLow, Look.OfficeLow, Look.OfficePark) : Look.OfficeMid) : stage <= 2 ? (rng.Next(3) == 0 ? Look.StripMall : Look.ShopSmall) : rng.Next(6) == 0 && stage >= 4 ? Look.Hotel : Look.MixedUse,
        Zone.ComHigh => d >= Dev.CO2 ? (stage <= 4 ? Look.OfficeLow : stage <= 6 ? Look.OfficeMid : Look.OfficeTower) : stage >= 5 && rng.Next(3) == 0 ? Look.Hotel : Look.MixedUse,
        Zone.IndAgri => Look.Farm,
        // Light industry only: nothing here has a smokestack.
        Zone.IndMed => d == Dev.IHT ? Pick(rng, Look.TechCampus, Look.OfficePark, Look.TechCampus) : d == Dev.IM ? Pick(rng, Look.FlexIndustrial, Look.Workshop, Look.LightFactory) : Pick(rng, Look.Workshop, Look.Warehouse, Look.FlexIndustrial),
        Zone.IndHigh => d == Dev.IHT ? Look.TechCampus : d == Dev.IM ? Pick(rng, Look.LightFactory, Look.LightFactory, Look.FlexIndustrial) : Pick(rng, Look.Distribution, Look.Distribution, Look.Warehouse),
        _ => Look.House
    };

    /// <summary>Homes on a lot. Detached and attached types have a fixed number; flats follow homes per acre for their height.</summary>
    public static int HomesOf(Look look, int stage, float area, int wealth)
    {
        int PerAcre(float u) => Math.Max(4, (int)MathF.Round(area / 4047f * u * (wealth == 1 ? 1.12f : wealth == 3 ? 0.72f : 1f)));
        return look switch
        {
            Look.CottageLow or Look.House or Look.Mansion or Look.RowHouse or Look.LiveWork => 1, Look.Duplex => 2, Look.Triplex => 3, Look.Fourplex => 4,
            Look.CottageCourt => Math.Clamp((int)MathF.Round(area / 210f), 4, 12), Look.CourtyardApartment => PerAcre(18 + 10 * stage), Look.WalkUp => PerAcre(24 + 12 * stage),
            Look.ApartmentSlab => PerAcre(27 * stage), Look.ApartmentTower => PerAcre(45 * stage), _ => 0
        };
    }

    /// <summary>People in a full home.</summary>
    public static float Household(Look look, int wealth) => look switch
    {
        Look.Mansion => 3.4f, Look.CottageLow or Look.House => 3.1f, Look.RowHouse => 2.8f, Look.Duplex or Look.Triplex => 2.6f, Look.Fourplex => 2.4f, Look.LiveWork => 2.3f, Look.CottageCourt => 1.9f,
        _ => wealth == 1 ? 2.5f : wealth == 2 ? 2.1f : 1.8f
    };

    /// <summary>Floor area ratio of workplaces and floor area per worker in m2.</summary>
    public static (float far, float per) Workspace(Look look, int stage) => look switch
    {
        Look.ShopSmall => (0.75f, 72), Look.Diner => (0.30f, 28), Look.StripMall => (0.30f, 95), Look.MixedUse => (0.7f + 0.40f * stage, 62), Look.Hotel => (0.8f * stage, 85),
        Look.OfficeSmall => (0.55f, 24), Look.OfficePark => (0.15f + 0.15f * stage, 24), Look.OfficeLow => (0.7f + 0.4f * stage, 24), Look.OfficeMid => (1.25f * stage, 23), Look.OfficeTower => (2.2f * stage, 22),
        Look.Workshop => (0.42f, 50), Look.FlexIndustrial => (0.42f, 48), Look.LightFactory => (0.45f, 52), Look.Warehouse => (0.50f, 110), Look.Distribution => (0.48f, 130), Look.TechCampus => (0.30f + 0.12f * stage, 32),
        Look.Farm => (0.05f, 60), _ => (0.5f, 45)
    };

    /// <summary>Residents or jobs on a lot of the given area.</summary>
    public static int CapacityOf(Look look, Dev d, int stage, float area)
    {
        int w = WealthOf(d), homes = HomesOf(look, stage, area, w);
        if (homes > 0) return Math.Max(2, (int)MathF.Round(homes * Household(look, w)));
        var (far, per) = Workspace(look, stage); return Math.Max(2, (int)(area * far / per));
    }

    /// <summary>Preferred lot width and depth in cells.</summary>
    public static (int w0, int w1, int d0, int d1) SizeWish(Look l, int stage) => l switch
    {
        Look.CottageLow => (2, 2, 3, 6), Look.House => (2, 3, 3, 6), Look.Mansion => (4, 5, 4, 6), Look.RowHouse => (1, 1, 3, 6), Look.LiveWork => (1, 1, 2, 6), Look.Duplex => (2, 3, 3, 6), Look.Triplex => (2, 3, 3, 6), Look.Fourplex => (2, 3, 3, 6), Look.CottageCourt => (4, 6, 4, 6), Look.CourtyardApartment => (4, 6, 4, 6), Look.WalkUp => (2, 4, 3, 6),
        Look.ApartmentSlab => (3, 6, 3, 6), Look.ApartmentTower => (4, 6, 4, 6), Look.ShopSmall => (1, 3, 2, 6), Look.Diner => (3, 4, 3, 6), Look.StripMall => (5, 8, 4, 6),
        Look.MixedUse => (2, 4, 2, 6), Look.OfficeSmall => (2, 3, 3, 6), Look.OfficePark => (5, 7, 4, 6), Look.OfficeLow => (3, 5, 3, 6), Look.OfficeMid => (3, 5, 3, 6), Look.OfficeTower => (4, 6, 4, 6), Look.Hotel => (3, 5, 3, 6),
        Look.Farm => (6, 12, 6, 6), Look.Workshop => (3, 5, 3, 6), Look.FlexIndustrial => (3, 6, 3, 6), Look.LightFactory => (4, 7, 4, 6), Look.Warehouse => (5, 8, 5, 6), Look.Distribution => (6, 9, 5, 6), Look.TechCampus => (5, 8, 5, 6), _ => (2, 3, 2, 3)
    };
    public static float PowerUse(Building b) => (b.IsHome ? 0.0045f : b.Dev is Dev.ID or Dev.IM or Dev.IHT ? 0.028f : 0.011f) * b.Count + (b.Civic != null && b.Civic.Power <= 0 ? 0.4f : 0.01f);
    public static float WaterUse(Building b) => (b.IsHome ? 0.0062f : b.Dev is Dev.ID or Dev.IM ? 0.012f : 0.005f) * b.Count;
    public static float GarbageMade(Building b) => (b.IsHome ? 0.0045f : b.Dev is Dev.ID or Dev.IM ? 0.022f : 0.007f) * b.Count;
}
