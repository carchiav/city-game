using System;
using Godot;

namespace CityGame;

// Shared types between the simulation, the road tools, the renderers and the UI.
// Keep this file small: every module compiles against it.

public enum GfxPreset { Low, Medium, High, Ultra }

/// <summary>Current graphics choices. Renderers read this and react to Changed.</summary>
public static class Gfx
{
    public static GfxPreset Preset = GfxPreset.Medium;
    public static event Action Changed;
    public static void Set(GfxPreset p) { Preset = p; Changed?.Invoke(); }
    /// <summary>How far small things (lamps, benches, garden plants, parked cars) stay visible, compared with Medium.</summary>
    public static float Reach => Preset switch { GfxPreset.Low => 0.7f, GfxPreset.Medium => 1, GfxPreset.High => 2.2f, _ => 4.5f };
    /// <summary>Picture sharpness: 0 follows the preset, 1 is one rendered pixel per screen pixel, 1.5 renders larger and shrinks it.</summary>
    public static float Scale;
    /// <summary>0 in full daylight, 1 at night. Set by the sky each frame; also the global shader uniform "night".</summary>
    public static float Night;
}

// ---------------------------------------------------------------- zoning and buildings

public enum Zone : byte { None, ResLow, ResMed, ResHigh, ComLow, ComMed, ComHigh, IndAgri, IndMed, IndHigh, Civic, ResTower, ComTower, OffLow, OffMed, Count }

/// <summary>SimCity 4 developer types.</summary>
public enum Dev : byte { R1, R2, R3, CS1, CS2, CS3, CO2, CO3, IR, ID, IM, IHT, Count }

/// <summary>What a building looks like. The simulation picks this; the building factory draws it.</summary>
public enum Look : byte
{
    // residential
    CottageLow,     // small worn detached house, low wealth
    House,          // detached suburban house, medium wealth
    Mansion,        // large detached house, high wealth
    RowHouse,       // attached town houses
    WalkUp,         // 3 to 5 storey brick or plaster apartments
    ApartmentSlab,  // 6 to 14 storey apartments with balconies
    ApartmentTower, // 15 to 45 storey residential tower with balconies
    // commercial
    ShopSmall,      // 1 to 2 storey shops: awnings, signs, big windows
    Diner,          // stand-alone restaurant or petrol-station style lot with parking
    StripMall,      // long single storey retail with parking in front
    MixedUse,       // shops on the ground floor, 2 to 6 floors above
    OfficeLow,      // 3 to 8 storey office, ribbon windows
    OfficeMid,      // 9 to 20 storey office
    OfficeTower,    // 20 to 60 storey glass skyscraper
    Hotel,          // 6 to 25 storey hotel with sign
    // industrial
    Farm,           // barn, silo, field rows
    Workshop,       // small sheds, yard
    Factory,        // sawtooth roof, chimneys, tanks
    Warehouse,      // long metal shed with loading docks
    Refinery,       // tanks, pipes, stacks
    TechCampus,     // clean white and glass low-rise with lawn
    // civic (placed by the player)
    CoalPlant, GasPlant, WindTurbine, SolarFarm,
    WaterPump, WaterTower,
    Landfill, Incinerator,
    PoliceStation, FireStation, Clinic, Hospital,
    ElementarySchool, HighSchool, College, Library,
    SmallPark, Playground, LargePark, Plaza, SportsField,
    CityHall, Museum, Stadium,
    BusDepot,
    // missing middle housing
    Duplex,             // two homes side by side or stacked, reads as one large house
    Triplex,            // three stacked flats with front porches (triple-decker)
    Fourplex,           // four flats around a shared entry, two storeys
    CottageCourt,       // 5 to 12 small cottages around a shared green
    CourtyardApartment, // 2 to 4 storey U-shaped apartments around a planted court
    LiveWork,           // town house with a workshop or small shop on the ground floor
    // offices and light industry
    OfficeSmall,        // 1 to 2 storey professional or medical office
    OfficePark,         // 2 to 4 storey suburban offices on a landscaped lot
    LightFactory,       // small clean manufacturing, no stacks
    FlexIndustrial,     // row of small units with roll-up doors
    Distribution,       // big dock-door shed with a trailer court
    // more parks
    DogPark, CommunityGarden, SportsCourts, SkatePark, LinearPark, WaterfrontPark, NatureReserve,
    // public parking and transit (placed by the player)
    ParkingSmall, ParkingLot, ParkingSolar, ParkingGarage, TrainStation, SubwayStation, TramDepot,
    // more businesses
    GasStation, Convenience, FastFood, CoffeeDrive, Grocery, BigBox, Pharmacy, BankBranch, AutoRepair, CarWash, CarDealer, Gym, Cinema, BowlingAlley, Taproom, PatioRestaurant,
    FoodHall, Showroom, BoutiqueRow, Flagship, DepartmentStore, Motel, SelfStorage, MedicalPlaza,
    // added later; always at the end, because saves store the number
    GardenApartment,    // two-storey flats in a big lawn with their own parking: the lightest kind of apartment
    OfficeWarehouse,    // half office, half warehouse: glass office front, truck docks at the side or back
    TrainTransfer,      // station where two railways cross at different heights
    ApartmentMid,       // 13 to 33 storey apartments: between the block and the tower
    MixedTall,          // shops at the street, 9 to 26 floors of flats and small firms above
    OfficeBlock,        // 8 to 14 storey office that fills its street front
    OfficeHigh,         // 21 to 42 storey office: between the mid-rise and the skyscraper
    CitySchool, CityHighSchool, CityCollege, PolicePost, FireHouse, HealthCenter, BranchLibrary, // public services on small lots, several floors high
    SmallHouse, // on lots two plots deep or one wide, as they are left over at corners and in bends
    PoliceHQ, // one large police building for a dense center
    UqStacked, UqTwist, UqTerraces, UqSilos, UqGate, UqPainted, UqContainers, UqMission, UqCapsules, UqForest, UqMarket, UqCarousel, UqRocket, UqPagoda, UqPalace, UqDonut, UqWindmill, UqShip, UqCubes, UqClock, UqPyramid, UqRing, UqWedge, UqEgg, UqBrewery, UqBiodomes, UqInverted, UqDeco, // unique buildings, one of each in a city (Core/Special.cs)
    RareRuin, RareTrailer, RareBoat, RareTiny, RareDome, RareContainer, RareVictorian, RareSkinny, RareInfill, RareChapel, RareBoarded, // odd ones that turn up now and then in low and medium zones
    LmHotelDel, LmMidway, LmStarOfIndia, LmCrystalPier, LmCalifornia, LmBotanical, LmOrgan, LmMission, LmLighthouse, LmPalomar, LmCabrillo, LmSalk, LmGeisel, LmTemple, LmCoaster, LmDepot, LmBallpark, LmConvention, LmCounty, LmElCortez, LmObelisk, LmEmerald, LmHarborHotels, // landmarks of San Diego, one of each (Core/Special.cs, Buildings/LotLandmark.cs)
    UcUnion, UcPortal, UcTheater, UcArena, UcHospital, UcSunBird, UcConcrete, UcScience, UcHall, UcTower, // the university: six of a kind, then four that may be built again and again (Core/Special.cs, Buildings/LotCampus.cs)
    LmMcParlane, // one more landmark; new ones go at the end, saved cities know them by number
    LmLibrary, LmShell, LmAirSpace, LmSerra, LmImmaculata, LmBalboa, LmLouisBank, // since 7.3 (Buildings/LotLandmarkF.cs and G)
    SgEncinitas, SgCarlsbad, SgNorthPark, SgNormalHeights, SgHillcrest, SgKensington, SgUniversity, SgGaslamp, SgLittleItaly, SgBoulevard, SgBarrio, SgOldTown, SgConvoy, SgEscondido, SgThirdAvenue, SgElCajon, SgLaMesa, SgVista, SgPointLoma, SgOwn, // signs over streets (Core/StreetSigns.cs, Buildings/LotStreetSigns.cs): no buildings, they belong to a road
    LmLeucadian, LmDieguito, LmCostaCanyon, // Buildings/LotLandmarkH.cs, LotSchoolA.cs, LotSchoolB.cs
    LmPaloma, LmKeno, LmAlila, LmKraken, LmChartHouse, LmKook, LmDelMar, LmTermOne, LmTermTwo, LmRunwayW, LmRunwayE, LmOrchid, LmLestatA, LmLestatB, LmLestatC, LmFashion, LmMissionMall, LmUtcMall, LmLafayette, LmNorthPark, LmSeaport, LmSdsu, LmElCamino, // Buildings/LotLandmarkI.cs and LotLandmarkJ.cs
    Count
}

/// <summary>
/// Everything needed to draw one lot. Lot space: origin at the middle of the lot at ground level,
/// +Z faces the road, +X is on the right of someone standing on the road and looking at the lot (Y up).
/// The lot covers x in [-WidthCells*4, +WidthCells*4], z in [-DepthCells*4, +DepthCells*4] metres.
/// The road kerb line/sidewalk edge touches z = +DepthCells*4.
/// </summary>
public readonly record struct BuildingSpec(Look Look, byte WidthCells, byte DepthCells, byte Stage, byte Wealth, int Seed, byte Park = 0, byte Core = 0)
{
    // Park: where the cars go. 0 on the lot, 1 in a garage under the building, 2 on the lot but only a few. Set by Building.Shape, never saved. Core: 1 in the circle of a Main downtown, where some towers are modern glass; only for drawing, set and forgotten the same way.
    // Stage 1..8 (size and height), Wealth 1..3 ($, $$, $$$). Seed picks the variation.
}

/// <summary>Finished meshes for a lot. Meshes are shared between instances with an equal spec.</summary>
public sealed class BuildingModel
{
    /// <summary>Full detail, used close to the camera.</summary>
    public ArrayMesh Near;
    /// <summary>A few boxes with the same facade shader, used far away.</summary>
    public ArrayMesh Far;
    /// <summary>Top of the tallest part, metres above lot ground.</summary>
    public float Height;
    public Aabb Bounds; /// <summary>What the lot has along its front edge, metre by metre: 0 green, 1 asphalt, 2 paving.</summary>
    public byte[] Front = Array.Empty<byte>();
    /// <summary>Trees that belong to the lot, in lot space (X, Z offsets from the lot centre). The game plants them in the TreeField.</summary>
    public TreeInst[] Trees = Array.Empty<TreeInst>();
}

// ---------------------------------------------------------------- moving things

public enum VehicleKind : byte { Sedan, Hatchback, Suv, Pickup, Van, Taxi, Police, BoxTruck, SemiTruck, Bus, GarbageTruck, Ambulance, FireEngine, SportsCar, Count }

[Flags]
public enum CarLights : byte { None = 0, Head = 1, Brake = 2, Left = 4, Right = 8, Beacon = 16 }

/// <summary>One visible vehicle this frame. Position is on the road surface under the middle of the vehicle.</summary>
public struct VehicleInst
{
    public Vector3 Pos;
    /// <summary>Unit vector the vehicle points along (includes road slope).</summary>
    public Vector3 Dir;
    public VehicleKind Kind;
    /// <summary>Paint index; the renderer maps it to a colour. Service vehicles ignore it.</summary>
    public byte Paint;
    /// <summary>Front wheel angle in radians, positive to the left.</summary>
    public float Steer;
    /// <summary>Metres travelled, for wheel rotation.</summary>
    public float Odometer;
    public CarLights Lights;
    public bool Highlight; /// <summary>0 solid, 1 gone: a car that leaves the picture on the spot.</summary>
    public float Fade;
}

public enum PedAnim : byte { Walk, WalkFast, Idle, Phone, /* made from Idle and Phone, see PedPoses */ Sit, SitPhone, Rail, RailLow, Talk }

/// <summary>One visible person this frame. Position is on the ground between the feet.</summary>
public struct PedInst
{
    /// <summary>0 on the street, 1 on the stairs of a subway station, 2 below the ground and seen through it.</summary>
    public byte Where;
    public Vector3 Pos;
    /// <summary>Unit vector (horizontal) the person faces.</summary>
    public Vector3 Dir;
    /// <summary>Avatar index, 0..AvatarCount-1.</summary>
    public byte Avatar;
    public PedAnim Anim;
    /// <summary>Animation time in seconds, advanced by the caller at a rate that matches walking speed.</summary>
    public float Phase;
    /// <summary>0..255 clothing tint variation.</summary>
    public byte Tint;
    /// <summary>Height scale, about 0.92 to 1.08.</summary>
    public float Scale;
    public bool Highlight; /// <summary>0 solid, 1 gone: somebody who goes inside where you can see it.</summary>
    public float Fade;
}

/// <summary>Facts about an avatar so stories match what the person looks like.</summary>
public enum AvatarStyle : byte { Casual, Business, Construction, Medical, Sports, Delivery }
public readonly record struct AvatarInfo(string File, bool Female, AvatarStyle Style);
