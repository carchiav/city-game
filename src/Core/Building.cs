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

    public float Progress; double _began = double.NaN; /* construction 0..1, counted in beats a few seconds apart, and when the crane came */ public float PerBeat => Civic != null ? 0.68f : 2f / (5 + Spec.Stage * 4); public bool Rising => State == BuildState.Construction || !double.IsNaN(_began);
    /// <summary>How much of it stands at this moment. It grows evenly, whatever the beats do, and may finish a few seconds after the city counts it as done. now: City.BeatTime.</summary>
    public float Rise(double now)
    {
        if (!Rising) return 1; if (Harm >= 1) return 0; bool busy = State == BuildState.Construction; float r = PerBeat; double up = (now - _began) * r;
        if (!(Math.Abs(up - Progress) <= 2.2 * r)) { if (!busy) { _began = double.NaN; return 1; } _began = now - Progress / r; up = Progress; } // just begun, just loaded, or set by hand
        if (up >= 1 && !busy) _began = double.NaN; return (float)Math.Clamp(up, 0, 1);
    }
    public bool Powered = true, Watered = true;
    public float Desirability, Commute, Education = 40, Unhappy, Age;
    public string Name;
    public Look Look => Spec.Look;

    /// <summary>Share of its children in school and how well they are taught, by level. For schools: pupils and places.</summary>
    public readonly float[] Schooled = new float[3], Taught = new float[3]; public float Users, Places;
    /// <summary>Placed by hand: never replaced. With unlimited money also always full and supplied. Gift: costs the city nothing to run.</summary>
    public bool Fixed, Gift; /// <summary>Stands on closed ground such as an air base: not the city's people, jobs or worries (Bases.cs).</summary>
    public bool Base;
    /// <summary>What to draw: the lot together with where its cars are.</summary>
    public BuildingSpec Shape { get { var s = Civic != null || Zone is not (Zone.ResMed or Zone.ComMed or Zone.OffMed) && !Garage ? Spec : Spec with { Park = Garage ? (byte)1 : (byte)2 }; return Core && Civic == null && !Fixed && BuildingFactory.Glassy(Look) ? s with { Core = 1 } : s; } }
    /// <summary>Inside a city center or the ring around it: middle density puts its cars underground there. Set by the city.</summary>
    public bool Cellar; /// <summary>Stands in the circle of a Main downtown. Only the look of towers depends on it.</summary>
    public bool Core;
    /// <summary>The cars are in a garage under the building, not on the lot.</summary>
    public bool Garage => Civic == null && Lots.DigsDown(Look) && (City.Dense(Zone) || Cellar && Zone is Zone.ResMed or Zone.ComMed or Zone.OffMed);
    /// <summary>1 to 5: how well the building is kept and equipped. Growth runs from -1 to 1 between two levels. Stage0 is the size it was built at.</summary>
    public byte Level = 1, Stage0; public float Growth; /// <summary>Fire damage, 0 to 1, until it is repaired.</summary>
    public float Burnt; /// <summary>Damage from a disaster, 0 to 1, until it is repaired: from 0.3 on part of it is empty, from 0.7 on all of it, at 1 it is down (Disasters.cs). And which Doom it was.</summary>
    public float Harm; public byte Cause; public float Hurt => Math.Max(Burnt, Harm);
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
    /// <summary>For stations: the track that runs through the lot, and how far behind the middle of the lot it lies.</summary>
    public RoadKind? Stop; public float TrackZ; /// <summary>For transfer stations: a second track crosses the first at a right angle, this far to the right of the middle as seen from the road.</summary>
    public float? CrossX;
    /// <summary>Takes the place of this one on a small city lot, and stands on the same card in the menu.</summary>
    public Look? City;
    /// <summary>Parking places open to everyone.</summary>
    public int Bays;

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
        new() { Look = Look.Clinic, Group = "Health", Name = "Clinic", Blurb = "Basic care for a neighborhood.", Cost = 14000000, Monthly = 45000, Each = 10f, Health = 0.7f, Jobs = 28, Radius = 900, Value = 0.08f },
        new() { Look = Look.Hospital, Group = "Health", Name = "Hospital", Blurb = "Full care for a large district.", Cost = 175000000, Monthly = 500000, Each = 12f, Health = 1f, Jobs = 260, Radius = 2100, Value = 0.10f, Noise = 0.1f },
        new() { Look = Look.ElementarySchool, Group = "Education", Name = "Elementary school", Blurb = "Children near a school grow up better educated.", Cost = 24000000, Monthly = 120000, Each = 1350f, HalfState = true, School = 1f, Students = 700, Jobs = 40, Radius = 850, Value = 0.10f },
        new() { Look = Look.HighSchool, Group = "Education", Name = "High school", Blurb = "Opens the door to better-paid work.", Cost = 80000000, Monthly = 280000, Each = 1500f, HalfState = true, High = 1f, Students = 1400, Jobs = 85, Radius = 1500, Value = 0.10f },
        new() { Look = Look.College, Group = "Education", Name = "College", Blurb = "Draws offices and high tech.", Cost = 120000000, Monthly = 400000, Each = 1000f, HalfState = true, College = 1f, Students = 3000, Jobs = 240, Radius = 3200, Value = 0.15f, CapC = 3000, CapI = 1500 },
        new() { Look = Look.Library, Group = "Education", Name = "Library", Blurb = "Keeps adults learning.", Cost = 28040000, Monthly = 75000, Each = 3f, Culture = 0.7f, Jobs = 14, Radius = 900, Value = 0.10f },
        new() { Look = Look.PoliceHQ, Group = "Safety", Name = "Police headquarters", Blurb = "Eight floors with patrol cars, detectives and a helicopter pad. Looks after 32,000 people, as many as six small stations. For dense centers.", Cost = 82000000, Monthly = 340000, Each = 28f, Police = 1f, Jobs = 190, Radius = 1700, Value = 0.05f },
        new() { Look = Look.PolicePost, Group = "Safety", Name = "Small police station", City = Look.PoliceStation, Blurb = "Three floors on a small lot, for about 5,500 people. Covers less ground than a full station, but fits between apartments. Where a center needs more than two or three of these, build a headquarters.", Cost = 11000000, Monthly = 65000, Each = 28f, Police = 0.75f, Jobs = 26, Radius = 750, Value = 0.05f },
        new() { Look = Look.FireHouse, Group = "Safety", Name = "City fire house", City = Look.FireStation, Blurb = "Two engines on a narrow lot, with the crew living above.", Cost = 15000000, Monthly = 100000, Each = 9f, Fire = 0.85f, Jobs = 22, Radius = 850, Value = 0.04f },
        new() { Look = Look.HealthCenter, Group = "Health", Name = "Health center", City = Look.Clinic, Blurb = "Five floors of doctors and labs. Looks after three times as many people as a clinic on the same land.", Cost = 38000000, Monthly = 130000, Each = 10f, Health = 0.9f, Jobs = 85, Radius = 1100, Value = 0.08f },
        new() { Look = Look.CitySchool, Group = "Education", Name = "City elementary school", City = Look.ElementarySchool, Blurb = "Four floors with the playground on the roof. A third of the land, but it costs more to build.", Cost = 32000000, Monthly = 125000, Each = 1350f, HalfState = true, School = 1f, Students = 650, Jobs = 38, Radius = 700, Value = 0.10f },
        new() { Look = Look.CityHighSchool, Group = "Education", Name = "City high school", City = Look.HighSchool, Blurb = "Seven floors, with sports on the roof. A quarter of the land of a campus.", Cost = 98000000, Monthly = 290000, Each = 1500f, HalfState = true, High = 1f, Students = 1300, Jobs = 80, Radius = 1300, Value = 0.10f },
        new() { Look = Look.CityCollege, Group = "Education", Name = "City college", City = Look.College, Blurb = "A teaching tower over a busy lobby. A fifth of the land of a campus.", Cost = 150000000, Monthly = 420000, Each = 1000f, HalfState = true, College = 1f, Students = 2800, Jobs = 230, Radius = 2800, Value = 0.15f, CapC = 3000, CapI = 1200 },
        new() { Look = Look.BranchLibrary, Group = "Education", Name = "Branch library", City = Look.Library, Blurb = "Two bright floors on a corner lot.", Cost = 13000000, Monthly = 38000, Each = 3f, Culture = 0.5f, Jobs = 8, Radius = 600, Value = 0.09f },
        new() { Look = Look.SmallPark, Group = "Parks", Name = "Pocket park", Blurb = "A patch of green lifts the whole block.", Cost = 1400000, Monthly = 2500, Each = 0f, Park = 0.45f, Jobs = 0, Radius = 260, Value = 0.20f, CapR = 160 },
        new() { Look = Look.Playground, Group = "Parks", Name = "Playground", Blurb = "Families love it.", Cost = 1600000, Monthly = 3000, Each = 0f, Park = 0.5f, Radius = 300, Value = 0.20f, CapR = 220 },
        new() { Look = Look.Plaza, Group = "Parks", Name = "Plaza", Blurb = "Paving, trees and a fountain. Good near shops and offices.", Cost = 3200000, Monthly = 5000, Each = 0f, Park = 0.45f, Radius = 300, Value = 0.28f, CapC = 260, CapR = 60 },
        new() { Look = Look.SportsField, Group = "Parks", Name = "Sports field", Blurb = "Room to run.", Cost = 6200000, Monthly = 9000, Each = 0f, Park = 0.6f, Radius = 480, Value = 0.18f, CapR = 420, Noise = 0.1f },
        new() { Look = Look.LargePark, Group = "Parks", Name = "City park", Blurb = "Ponds, paths and big trees. Raises land value a long way out.", Cost = 6500000, Monthly = 14000, Each = 0f, Park = 1f, Radius = 800, Value = 0.45f, CapR = 1500, CapC = 300, Jobs = 8 },
        new() { Look = Look.DogPark, Group = "Parks", Name = "Dog park", Blurb = "Off the leash. Neighbors meet here twice a day.", Cost = 900000, Monthly = 2500, Each = 0f, Park = 0.45f, Radius = 340, Value = 0.14f, CapR = 240, Noise = 0.05f },
        new() { Look = Look.CommunityGarden, Group = "Parks", Name = "Community garden", Blurb = "Raised beds tended by the block. Cheap, small and well loved.", Cost = 350000, Monthly = 800, Each = 0f, Park = 0.4f, Culture = 0.15f, Radius = 280, Value = 0.18f, CapR = 200 },
        new() { Look = Look.SportsCourts, Group = "Parks", Name = "Tennis and basketball courts", Blurb = "Courts with lights. Busy after work.", Cost = 1800000, Monthly = 3000, Each = 0f, Park = 0.55f, Radius = 420, Value = 0.15f, CapR = 340, Noise = 0.08f },
        new() { Look = Look.SkatePark, Group = "Parks", Name = "Skate park", Blurb = "Bowls and rails. Gives teenagers somewhere to be.", Cost = 2600000, Monthly = 2500, Each = 0f, Park = 0.45f, Police = 0.12f, Radius = 380, Value = 0.08f, CapR = 260, Noise = 0.12f },
        new() { Look = Look.LinearPark, Group = "Parks", Name = "Linear park", Blurb = "A long green strip with a winding path. Fits beside a road or a foot path.", Cost = 900000, Monthly = 2000, Each = 0f, Park = 0.55f, Radius = 420, Value = 0.28f, CapR = 380 },
        new() { Look = Look.WaterfrontPark, Group = "Parks", Name = "Waterfront park", Blurb = "A promenade by the water. Has to be close to the shore.", Cost = 4500000, Monthly = 7000, Each = 0f, Park = 0.85f, Radius = 700, Value = 0.50f, CapR = 900, CapC = 400, Jobs = 4 },
        new() { Look = Look.NatureReserve, Group = "Parks", Name = "Nature reserve", Blurb = "Woods, meadow and a trail. Big, quiet and cheap to run.", Cost = 1200000, Monthly = 3000, Each = 0f, Park = 0.8f, Radius = 900, Value = 0.30f, CapR = 1100, Jobs = 2 },
        new() { Look = Look.CityHall, Group = "Landmarks", Name = "City hall", Blurb = "The heart of town.", Cost = 70000000, Monthly = 220000, Each = 0f, Culture = 0.4f, Radius = 900, Value = 0.40f, CapR = 1200, CapC = 1800, Jobs = 110 },
        new() { Look = Look.Museum, Group = "Landmarks", Name = "Museum", Blurb = "Culture for the whole city.", Cost = 85000000, Monthly = 240000, Each = 0f, Culture = 1f, Radius = 1800, Value = 0.35f, CapR = 1500, CapC = 1500, Jobs = 70 },
        new() { Look = Look.Stadium, Group = "Landmarks", Name = "Stadium", Blurb = "Crowds, noise and civic pride.", Cost = 310000000, Monthly = 450000, Each = 0f, Park = 0.5f, Radius = 1500, Value = 0.15f, Noise = 0.6f, CapR = 5000, CapC = 3500, Jobs = 180 },
        new() { Look = Look.ParkingSmall, Group = "Parking", Name = "Pocket parking lot", Blurb = "A dozen places between buildings. Takes cars off the curb around it.", Cost = 520000, Monthly = 1400, Bays = 12, Radius = 260, Value = -0.03f },
        new() { Look = Look.ParkingLot, Group = "Parking", Name = "Parking lot", Blurb = "A surface lot. Cheap for each car, but it takes land.", Cost = 2300000, Monthly = 4500, Bays = 51, Radius = 300, Value = -0.08f },
        new() { Look = Look.ParkingSolar, Group = "Parking", Name = "Solar parking lot", Blurb = "Rows of cars under solar roofs, with chargers. Makes a little power.", Cost = 6800000, Monthly = 9000, Bays = 94, Power = 5, Radius = 320 },
        new() { Look = Look.ParkingGarage, Group = "Parking", Name = "Parking garage", Blurb = "Five decks and a roof. What a dense center needs, because apartments and towers have a garage for only one in four.", Cost = 21000000, Monthly = 38000, Jobs = 3, Bays = 290, Radius = 340, Value = -0.04f },
        new() { Look = Look.TrainStation, Group = "Transit", Name = "Train station", Blurb = "Comes with its own piece of track at the back. A train line joins it to the next one.", Cost = 34000000, Monthly = 85000, Jobs = 24, Stop = RoadKind.Rail, TrackZ = -7.5f, Radius = 1100, Noise = 0.25f, Value = 0.10f, CapC = 600 },
        new() { Look = Look.TrainTransfer, Group = "Transit", Name = "Transfer station", Blurb = "Two tracks that cross at a right angle, one above the other, with stairs between the platforms. Riders change lines here in under a minute. Join each track to other stations.", Cost = 72000000, Monthly = 170000, Jobs = 46, Stop = RoadKind.Rail, TrackZ = Lot.LowTrackZ, CrossX = Lot.HighTrackX, Radius = 1500, Noise = 0.3f, Value = 0.12f, CapC = 1200 },
        new() { Look = Look.SubwayStation, Group = "Transit", Name = "Subway station", Blurb = "Stairs and a lift down to the platform, on a small lot. A subway line joins it to the next one.", Cost = 46000000, Monthly = 78000, Jobs = 14, Stop = RoadKind.Subway, TrackZ = 0, Radius = 900, Value = 0.14f, CapC = 450 },
        new() { Look = Look.TramDepot, Group = "Transit", Name = "Streetcar depot", Blurb = "Room for 30 streetcars. The first one comes with a streetcar line.", Cost = 29000000, Monthly = 95000, Jobs = 38, Radius = 200, Noise = 0.2f, Value = -0.05f },
        new() { Look = Look.BusDepot, Group = "Transit", Name = "Bus depot", Blurb = "Room for 45 buses. The first one comes with a bus line.", Cost = 38000000, Monthly = 120000, Each = 0f, Radius = 200, Jobs = 60, Noise = 0.25f, Value = -0.05f },
    };
    /// <summary>Landmarks that do the work of a service. They stand with the landmarks in the menu, not with the services.</summary>
    static readonly CivicDef[] Also =
    {
        new() { Look = Look.LmCostaCanyon, Group = "Education", Name = "High school", Blurb = "", Cost = 260000000, Monthly = 420000, Each = 1500f, HalfState = true, High = 1f, Students = 2000, Jobs = 140, Radius = 1900, Value = 0.12f },
        new() { Look = Look.LmDieguito, Group = "Education", Name = "High school", Blurb = "", Cost = 210000000, Monthly = 390000, Each = 1500f, HalfState = true, High = 1f, Students = 1900, Jobs = 130, Radius = 1900, Value = 0.12f },
        new() { Look = Look.LmSdsu, Group = "Education", Name = "College", Blurb = "", Cost = 1900000000, Monthly = 4200000, Each = 1000f, HalfState = true, College = 1f, Students = 34000, Jobs = 8000, Radius = 5200, Value = 0.15f, CapC = 6000, CapI = 3000 },
    };
    public static CivicDef Of(Look l) => All.FirstOrDefault(d => d.Look == l) ?? (l >= Look.LmDieguito ? Also.FirstOrDefault(d => d.Look == l) : null);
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
        new[] { Dev.CS1, Dev.CS2, Dev.CS3, Dev.CO2 }, new[] { Dev.CS1, Dev.CS2, Dev.CS3, Dev.CO2, Dev.CO3 }, new[] { Dev.CS1, Dev.CS2, Dev.CS3, Dev.CO2, Dev.CO3, Dev.R1, Dev.R2, Dev.R3 }, // downtown: homes above and between the businesses
        new[] { Dev.IR }, new[] { Dev.ID, Dev.IM, Dev.IHT }, new[] { Dev.ID, Dev.IM, Dev.IHT }, Array.Empty<Dev>(),
        new[] { Dev.R1, Dev.R2, Dev.R3 }, new[] { Dev.CS2, Dev.CS3, Dev.CO2, Dev.CO3 }, new[] { Dev.CO2, Dev.CO3, Dev.IHT }, new[] { Dev.CO2, Dev.CO3 }
    };

    public static (int min, int max) Stages(Zone z) => z switch
    {
        Zone.ResLow or Zone.ComLow or Zone.OffLow => (1, 3), Zone.ResMed => (2, 3), Zone.ComMed or Zone.OffMed => (2, 5), Zone.IndAgri => (1, 2), Zone.IndMed => (1, 4), Zone.IndHigh => (2, 7), Zone.ResTower or Zone.ComTower => (5, 8), _ => (3, 8)
    };
    public static bool IsHomeDev(Dev d) => d <= Dev.R3;
    /// <summary>What a zone can be asked to build and nothing else: for each building type who builds it (a bit for each Dev) and the smallest size it comes in. Worked out from PickLook, so both always agree.</summary>
    static readonly Lazy<Dictionary<(Zone, Look), (int devs, int stage)>> Askable = new(() =>
    {
        var t = new Dictionary<(Zone, Look), (int devs, int stage)>(); var rng = new Random(7); void Add(Zone z, Dev d, int s, Look l) { var (devs, least) = t.GetValueOrDefault((z, l), (0, 99)); t[(z, l)] = (devs | 1 << (int)d, Math.Min(least, s)); }
        for (var z = Zone.ResLow; z < Zone.Count; z++) { var (a, b) = Stages(z); foreach (var d in ByZone[(int)z]) { for (int s = a; s <= b; s++) for (int n = 0; n < 160; n++) Add(z, d, s, PickLook(z, d, s, rng, n % 2 == 0)); if (z == Zone.ResLow) Add(z, d, a, Look.SmallHouse); if (z == Zone.ResMed) { Add(z, d, a, Look.RowHouse); Add(z, d, a, Look.LiveWork); } if (z == Zone.IndHigh && d != Dev.IHT) Add(z, d, a, Look.FlexIndustrial); } } return t;
    });
    /// <summary>The building types a player can choose from for a zone, small ones first.</summary>
    public static Look[] CanAsk(Zone z) => Askable.Value.Where(k => k.Key.Item1 == z).OrderBy(k => k.Value.stage).ThenBy(k => { var (w0, _, d0, _) = SizeWish(k.Key.Item2, k.Value.stage); return w0 * d0; }).ThenBy(k => k.Key.Item2).Select(k => k.Key.Item2).ToArray();
    public static bool CanAsk(Zone z, Look l) => Askable.Value.ContainsKey((z, l));
    /// <summary>Whether builders of a kind put up this type in this zone.</summary>
    public static bool Makes(Zone z, Dev d, Look l) => Askable.Value.TryGetValue((z, l), out var k) && (k.devs & 1 << (int)d) != 0;
    public static int LeastStage(Zone z, Look l) => Askable.Value.TryGetValue((z, l), out var k) ? k.stage : Stages(z).min;
    /// <summary>Whether this look still suits the trade or class that moves in; null when either way is fine.</summary>
    public static bool? LookFits(Zone z, Dev d, Look l) => (d, l) switch { (Dev.R1, Look.CottageLow) => true, (_, Look.CottageLow) => false, (Dev.R3, Look.House) when z == Zone.ResLow => null, (Dev.R1, Look.Mansion) => false, _ => null };
    /// <summary>A look of the new kind that fits the lot as it is.</summary>
    public static Look? Successor(Zone z, Dev d, int stage, int w, int depth, Random rng, bool core = false) { for (int k = 0; k < 14; k++) { var l = PickLook(z, d, stage, rng, core); var (w0, w1, d0, d1) = BuildingFactory.SizeRange(l); if (w >= w0 && w <= w1 && depth >= d0 && depth <= d1) return l; } return null; }

    /// <summary>Big enough for a garage below. Smaller ones find room for a car or two more on the lot.</summary>
    public static bool DigsDown(Look l) => l is Look.WalkUp or Look.ApartmentSlab or Look.CourtyardApartment or Look.MixedUse or Look.OfficeLow or Look.OfficeMid or Look.Hotel or Look.ApartmentMid or Look.MixedTall or Look.OfficeBlock or Look.OfficeHigh or Look.ApartmentTower or Look.OfficeTower;
    static Look Pick(Random rng, params Look[] l) => l[rng.Next(l.Length)];

    /// <summary>core: inside a city center or the ring around it, where Apartments may grow past an ordinary block.</summary>
    public static Look PickLook(Zone z, Dev d, int stage, Random rng, bool core = false) => z switch
    {
        Zone.ResLow => d == Dev.R3 ? rng.Next(12) == 0 ? Look.CottageCourt : Look.Mansion : rng.Next(14) switch { 0 or 1 => Look.Duplex, 2 => Look.CottageCourt, 3 when stage >= 2 => Look.GardenApartment, _ => d == Dev.R1 ? Look.CottageLow : Look.House },
        // Walk-ups along the sidewalk and cottage courts, two or three floors and never more. Now and then something smaller in between.
        Zone.ResMed => stage <= 2 ? Pick(rng, Look.CottageCourt, Look.CottageCourt, Look.CottageCourt, Look.CottageCourt, Look.WalkUp, Look.WalkUp, Look.WalkUp, Look.WalkUp, Look.WalkUp, Look.Triplex, Look.Fourplex, Look.RowHouse)
            : Pick(rng, Look.WalkUp, Look.WalkUp, Look.WalkUp, Look.WalkUp, Look.WalkUp, Look.CottageCourt, Look.CottageCourt, Look.CottageCourt, Look.CottageCourt, Look.CourtyardApartment, Look.Fourplex, Look.Triplex),
        Zone.ResHigh => stage <= 3 ? Look.WalkUp : core && (stage >= 6 || stage == 5 && rng.Next(3) == 0) ? Look.ApartmentMid : Look.ApartmentSlab,
        // What opens here follows who lives around: cheap and quick, everyday, or the finer sort.
        Zone.ComLow => d == Dev.CO2 ? (stage <= 2 ? Pick(rng, Look.OfficeSmall, Look.OfficeSmall, Look.OfficeSmall, Look.BankBranch, Look.MedicalPlaza) : Pick(rng, Look.OfficeSmall, Look.OfficePark, Look.OfficePark, Look.MedicalPlaza, Look.BankBranch))
            : d == Dev.CS1 ? Pick(rng, Look.ShopSmall, Look.ShopSmall, Look.ShopSmall, Look.ShopSmall, Look.ShopSmall, Look.Convenience, Look.Convenience, Look.GasStation, Look.FastFood, Look.FastFood, Look.StripMall, Look.StripMall, Look.Diner, Look.AutoRepair, Look.Motel, Look.BowlingAlley, Look.Pharmacy)
            : d == Dev.CS2 ? Pick(rng, Look.ShopSmall, Look.ShopSmall, Look.ShopSmall, Look.ShopSmall, Look.Grocery, Look.Grocery, Look.Pharmacy, Look.FastFood, Look.CoffeeDrive, Look.GasStation, Look.Gym, Look.StripMall, Look.StripMall, Look.Diner, Look.PatioRestaurant, Look.CarWash, Look.BigBox, Look.AutoRepair, Look.CarDealer, Look.Motel, Look.BowlingAlley)
            : Pick(rng, Look.ShopSmall, Look.ShopSmall, Look.PatioRestaurant, Look.PatioRestaurant, Look.Showroom, Look.Grocery, Look.Gym, Look.CarDealer, Look.CoffeeDrive, Look.Pharmacy, Look.StripMall),
        Zone.ComMed => d >= Dev.CO2 ? (stage <= 2 ? Pick(rng, Look.OfficeSmall, Look.OfficeSmall, Look.BankBranch, Look.MedicalPlaza) : stage <= 4 ? Pick(rng, Look.OfficeLow, Look.OfficeLow, Look.OfficePark, Look.MedicalPlaza) : Look.OfficeMid)
            : stage <= 2 ? d == Dev.CS1 ? Pick(rng, Look.ShopSmall, Look.ShopSmall, Look.ShopSmall, Look.Convenience, Look.StripMall, Look.Taproom, Look.Pharmacy) : d == Dev.CS2 ? Pick(rng, Look.ShopSmall, Look.ShopSmall, Look.ShopSmall, Look.BoutiqueRow, Look.Pharmacy, Look.PatioRestaurant, Look.Taproom, Look.Gym, Look.Grocery, Look.StripMall) : Pick(rng, Look.ShopSmall, Look.BoutiqueRow, Look.BoutiqueRow, Look.PatioRestaurant, Look.PatioRestaurant, Look.Showroom, Look.Gym)
            : rng.Next(6) == 0 && stage >= 4 ? Look.Hotel : rng.Next(7) switch { 0 => Pick(rng, Look.Cinema, Look.FoodHall, Look.Grocery), 1 => d == Dev.CS1 ? Look.Pharmacy : Look.BoutiqueRow, _ => Look.MixedUse },
        Zone.ComHigh when d <= Dev.R3 => stage <= 3 ? Look.WalkUp : stage == 4 ? Look.ApartmentSlab : stage == 5 ? Pick(rng, Look.ApartmentSlab, Look.ApartmentMid, Look.ApartmentMid) : stage == 6 ? Look.ApartmentMid : stage == 7 ? Pick(rng, Look.ApartmentMid, Look.ApartmentMid, Look.ApartmentTower) : Look.ApartmentTower,
        Zone.ResTower => stage <= 5 ? Pick(rng, Look.ApartmentSlab, Look.ApartmentMid, Look.ApartmentMid) : stage == 6 ? Look.ApartmentMid : stage == 7 ? Pick(rng, Look.ApartmentMid, Look.ApartmentTower) : Look.ApartmentTower, Zone.ComTower => d >= Dev.CO2 ? (stage <= 5 ? Pick(rng, Look.OfficeBlock, Look.OfficeMid) : stage == 6 ? Pick(rng, Look.OfficeMid, Look.OfficeHigh) : stage == 7 ? Look.OfficeHigh : Look.OfficeTower) : rng.Next(2) == 0 ? Look.Hotel : stage <= 6 ? Look.OfficeMid : Look.OfficeHigh,
        Zone.ComHigh => d >= Dev.CO2 ? (stage <= 3 ? Look.OfficeLow : stage == 4 ? Pick(rng, Look.OfficeLow, Look.OfficeBlock) : stage == 5 ? Look.OfficeBlock : stage == 6 ? Pick(rng, Look.OfficeMid, Look.OfficeMid, Look.OfficeHigh) : stage == 7 ? Look.OfficeHigh : Look.OfficeTower) : stage >= 6 && rng.Next(5) > 0 ? Pick(rng, Look.Hotel, Look.Hotel, Look.MixedTall, Look.MixedTall, Look.MixedTall, Look.DepartmentStore) : stage >= 5 && rng.Next(3) > 0 ? Pick(rng, Look.Hotel, Look.MixedTall) : rng.Next(6) == 0 ? d == Dev.CS1 ? Pick(rng, Look.Cinema, Look.FoodHall) : Pick(rng, Look.Flagship, Look.Flagship, Look.DepartmentStore, Look.Cinema, Look.FoodHall) : Look.MixedUse,
        Zone.IndAgri => Look.Farm,
        // Light industry only: nothing here has a smokestack.
        Zone.IndMed => d == Dev.IHT ? Pick(rng, Look.TechCampus, Look.OfficePark, Look.TechCampus) : d == Dev.IM ? Pick(rng, Look.FlexIndustrial, Look.FlexIndustrial, Look.Workshop, Look.Workshop, Look.LightFactory, Look.LightFactory, Look.Taproom, Look.AutoRepair) : Pick(rng, Look.Workshop, Look.Workshop, Look.Warehouse, Look.Warehouse, Look.FlexIndustrial, Look.FlexIndustrial, Look.SelfStorage, Look.AutoRepair),
        // Half office, half warehouse, always with trucks at the back.
        Zone.IndHigh => d == Dev.ID ? Pick(rng, Look.Distribution, Look.Distribution, Look.Warehouse, Look.Warehouse, Look.OfficeWarehouse) : Pick(rng, Look.OfficeWarehouse, Look.OfficeWarehouse, Look.OfficeWarehouse, Look.Warehouse),
        Zone.OffLow => d == Dev.IHT ? Pick(rng, Look.TechCampus, Look.OfficePark) : stage <= 1 ? Pick(rng, Look.OfficeSmall, Look.OfficeSmall, Look.MedicalPlaza, Look.OfficePark) : Pick(rng, Look.OfficePark, Look.OfficePark, Look.OfficePark, Look.OfficeSmall, Look.MedicalPlaza),
        Zone.OffMed => Look.OfficeLow, // three to six floors, as the card says; small offices would take every bit of demand before one of these pays
        _ => Look.House
    };

    /// <summary>Cottage courts keep wide lawns among houses however well they do, and stand close together in denser parts.</summary>
    public static int StageFor(Look l, Zone z, int stage) => Low(l, z) ? Math.Min(stage, 2) : l != Look.CottageCourt ? stage : z == Zone.ResLow ? Math.Min(stage, 2) : Math.Max(stage, 3);
    /// <summary>Flats of Middle density: three floors at most (stage 2). Higher stages are for Apartments, and for what older cities already have.</summary>
    public static bool Low(Look l, Zone z) => z == Zone.ResMed && l is Look.WalkUp or Look.CourtyardApartment;
    /// <summary>A taller block that an older city already has in Middle density. It stays as tall as it is.</summary>
    public static bool Stands(Look l, Zone z, int stage0) => z == Zone.ResMed && stage0 > 2 && l is Look.WalkUp or Look.CourtyardApartment or Look.ApartmentSlab;

    /// <summary>Homes on a lot. Detached and attached types have a fixed number; flats follow homes per acre for their height.</summary>
    public static int HomesOf(Look look, int stage, float area, int wealth)
    {
        if (Special.Of(look) is { } odd) return (int)MathF.Round(odd.Homes * odd.Share(stage, area));
        int PerAcre(float u) => Math.Max(4, (int)MathF.Round(area / 4047f * u * (wealth == 1 ? 1.12f : wealth == 3 ? 0.72f : 1f)));
        return look switch
        {
            Look.CottageLow or Look.House or Look.Mansion or Look.RowHouse or Look.LiveWork or Look.SmallHouse => 1, Look.Duplex => 2, Look.Triplex => 3, Look.Fourplex => 4,
            Look.CottageCourt => stage <= 2 ? Math.Clamp((int)MathF.Round(area / 380f), 3, 8) : Math.Clamp((int)MathF.Round(area / 185f), 5, 14), Look.GardenApartment => PerAcre(11), Look.CourtyardApartment => PerAcre(18 + 10 * stage), Look.WalkUp => PerAcre(24 + 12 * stage),
            Look.ApartmentSlab => PerAcre(27 * stage), Look.ApartmentMid => PerAcre(36 * stage), Look.ApartmentTower => PerAcre(45 * stage), _ => 0
        };
    }

    /// <summary>People in a full home.</summary>
    public static float Household(Look look, int wealth) => look switch
    {
        Look.Mansion => 3.4f, Look.CottageLow or Look.House => 3.1f, Look.RowHouse => 2.8f, Look.Duplex or Look.Triplex => 2.6f, Look.Fourplex => 2.4f, Look.LiveWork or Look.SmallHouse => 2.3f, Look.CottageCourt => 1.9f, Look.GardenApartment => 2.3f,
        _ => wealth == 1 ? 2.5f : wealth == 2 ? 2.1f : 1.8f
    };

    /// <summary>Floor area ratio of workplaces and floor area per worker in m2.</summary>
    public static (float far, float per) Workspace(Look look, int stage) => look switch
    {
        Look.ShopSmall => (0.75f, 72), Look.Diner => (0.30f, 28), Look.StripMall => (0.30f, 95), Look.MixedUse => (0.7f + 0.40f * stage, 62), Look.Hotel => (0.8f * stage, 85),
        Look.OfficeSmall => (0.55f, 24), Look.OfficePark => (0.15f + 0.15f * stage, 24), Look.OfficeLow => (0.7f + 0.4f * stage, 24), Look.OfficeMid => (1.25f * stage, 23), Look.OfficeTower => (2.2f * stage, 22), Look.OfficeBlock => (0.85f * stage, 24), Look.OfficeHigh => (1.65f * stage, 22), Look.MixedTall => (0.62f * stage, 58),
        Look.Workshop => (0.42f, 50), Look.FlexIndustrial => (0.42f, 48), Look.LightFactory => (0.45f, 52), Look.Warehouse => (0.50f, 110), Look.OfficeWarehouse => (0.55f, 58), Look.Distribution => (0.48f, 130), Look.TechCampus => (0.30f + 0.12f * stage, 32),
        Look.GasStation => (0.09f, 20), Look.Convenience => (0.25f, 35), Look.FastFood => (0.12f, 10), Look.CoffeeDrive => (0.10f, 10), Look.Grocery => (0.37f, 45), Look.BigBox => (0.38f, 75), Look.Pharmacy => (0.30f, 40), Look.BankBranch => (0.18f, 28), Look.AutoRepair => (0.27f, 55), Look.CarWash => (0.11f, 30), Look.CarDealer => (0.20f, 45), Look.Gym => (0.50f, 85),
        Look.Cinema => (0.42f, 90), Look.BowlingAlley => (0.37f, 90), Look.Taproom => (0.25f, 22), Look.PatioRestaurant => (0.36f, 14), Look.FoodHall => (0.55f, 22), Look.Showroom => (0.65f, 75), Look.BoutiqueRow => (0.50f, 40), Look.Flagship => (stage < 5 ? 1f : 1.5f, 45), Look.DepartmentStore => (stage < 5 ? 2.3f : 3f, 55), Look.Motel => (0.38f, 110), Look.SelfStorage => (0.45f, 350), Look.MedicalPlaza => (0.30f + 0.10f * stage, 30),
        Look.Farm => (0.05f, 60), _ => (0.5f, 45)
    };

    /// <summary>Residents or jobs on a lot of the given area.</summary>
    public static int CapacityOf(Look look, Dev d, int stage, float area)
    {
        int w = WealthOf(d), homes = HomesOf(look, stage, area, w); if (Special.Of(look) is { Homes: 0 } odd) return Math.Max(2, (int)MathF.Round(odd.Jobs * odd.Share(stage, area)));
        if (homes > 0) return Math.Max(2, (int)MathF.Round(homes * Household(look, w)));
        var (far, per) = Workspace(look, stage); return Math.Max(2, (int)(area * far / per));
    }

    /// <summary>Preferred lot width and depth in cells.</summary>
    public static (int w0, int w1, int d0, int d1) SizeWish(Look l, int stage) => Special.Of(l) is { } odd ? (odd.MinW, odd.MaxW, odd.MinD, odd.MaxD) : l switch
    {
        Look.CottageLow => (2, 2, 3, 6), Look.SmallHouse => (1, 3, 2, 6), Look.House => (2, 3, 3, 6), Look.Mansion => (4, 5, 4, 6), Look.RowHouse => (1, 1, 3, 6), Look.LiveWork => (1, 1, 2, 6), Look.Duplex => (2, 3, 3, 6), Look.Triplex => (2, 3, 3, 6), Look.Fourplex => (2, 3, 3, 6), Look.CottageCourt => (4, 6, 4, 6), Look.CourtyardApartment => (4, 6, 4, 6), Look.GardenApartment => (4, 7, 4, 6), Look.OfficeWarehouse => (6, 9, 5, 6), Look.WalkUp => (2, 4, 3, 6),
        Look.ApartmentSlab => (3, 6, 3, 6), Look.ApartmentTower => (4, 6, 4, 6), Look.ApartmentMid or Look.OfficeHigh => (4, 6, 4, 6), Look.MixedTall or Look.OfficeBlock => (3, 5, 3, 6), Look.ShopSmall => (1, 3, 2, 6), Look.Diner => (3, 4, 3, 6), Look.StripMall => (5, 8, 4, 6),
        Look.MixedUse => (2, 4, 2, 6), Look.OfficeSmall => (2, 3, 3, 6), Look.OfficePark => (5, 7, 4, 6), Look.OfficeLow => (3, 5, 3, 6), Look.OfficeMid => (3, 5, 3, 6), Look.OfficeTower => (4, 6, 4, 6), Look.Hotel => (3, 5, 3, 6),
        Look.Farm => (6, 12, 6, 6), Look.Workshop => (3, 5, 3, 6), Look.FlexIndustrial => (3, 6, 3, 6), Look.LightFactory => (4, 7, 4, 6), Look.Warehouse => (5, 8, 5, 6), Look.Distribution => (6, 9, 5, 6), Look.TechCampus => (5, 8, 5, 6),
        Look.GasStation or Look.FastFood or Look.Pharmacy or Look.CarWash => (4, 6, 4, 6), Look.Convenience => (2, 4, 3, 6), Look.CoffeeDrive => (3, 4, 4, 6), Look.Grocery => (6, 9, 5, 6), Look.BigBox => (7, 10, 5, 6), Look.BankBranch => (4, 5, 4, 6), Look.AutoRepair or Look.Gym => (3, 5, 4, 6), Look.CarDealer => (6, 10, 5, 6), Look.Cinema or Look.Motel or Look.SelfStorage or Look.DepartmentStore => (5, 8, 5, 6), Look.BowlingAlley => (5, 7, 5, 6),
        Look.Taproom or Look.PatioRestaurant => (2, 4, 4, 6), Look.FoodHall => (4, 7, 4, 6), Look.Showroom => (3, 6, 4, 6), Look.BoutiqueRow => (2, 6, 3, 6), Look.Flagship => (3, 5, 4, 6), Look.MedicalPlaza => (4, 7, 5, 6), _ => (2, 3, 2, 3)
    };
    public static float PowerUse(Building b) => (b.IsHome ? 0.0045f : b.Dev is Dev.ID or Dev.IM or Dev.IHT ? 0.028f : 0.011f) * b.Count * Thrift(b) + (b.Civic != null && b.Civic.Power <= 0 ? 0.4f : 0.01f); static float Thrift(Building b) => 1.06f - 0.05f * b.Level;
    public static float WaterUse(Building b) => (b.IsHome ? 0.0062f : b.Dev is Dev.ID or Dev.IM ? 0.012f : 0.005f) * b.Count * Thrift(b);
    public static float GarbageMade(Building b) => (b.IsHome ? 0.0045f : b.Dev is Dev.ID or Dev.IM ? 0.022f : 0.007f) * b.Count;
}
