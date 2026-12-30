namespace CityGame;

sealed partial class Lot
{
    /// <summary>Variant number of this model (0 .. BuildingFactory.Variants - 1).</summary>
    int Var => S.Seed;

    /// <summary>For the test only: leaves surfaces that lie on each other as they are.</summary>
    internal static bool NoParting;
    public void Build() { Draw(); Standing(); if (NoParting) return; Stacks.Part(Near); Stacks.Part(Far); }

    void Draw()
    {
        switch (S.Look)
        {
            case Look.CottageLow: House(true); break;
            case Look.SmallHouse: SmallHouse(); break;
            case Look.House: House(false); break;
            case Look.Mansion: Mansion(); break;
            case Look.Farm: Farm(); break;
            case Look.RowHouse: RowHouse(); break;
            case Look.WalkUp: WalkUp(); break;
            case Look.ApartmentSlab: ApartmentSlab(); break;
            case Look.ApartmentTower: if (S.Core == 1) GlassTower(); else ApartmentTower(); break;
            case Look.Duplex: Duplex(); break;
            case Look.Triplex: Triplex(); break;
            case Look.Fourplex: Fourplex(); break;
            case Look.CottageCourt: CottageCourt(); break;
            case Look.CourtyardApartment: CourtyardApartment(); break;
            case Look.LiveWork: LiveWork(); break;
            case Look.GardenApartment: GardenApartment(); break;
            case Look.ShopSmall: ShopSmall(); break;
            case Look.Diner: Diner(); break;
            case Look.StripMall: StripMall(); break;
            case Look.MixedUse: MixedUse(); break;
            case Look.OfficeLow: OfficeLow(); break;
            case Look.OfficeMid: if (S.Core == 1) GlassTower(); else OfficeMid(); break;
            case Look.OfficeTower: if (S.Core == 1) GlassTower(); else OfficeTower(); break;
            case Look.Hotel: Hotel(); break;
            case Look.Workshop: Workshop(); break;
            case Look.Warehouse: Warehouse(); break;
            case Look.TechCampus: TechCampus(); break;
            case Look.OfficeSmall: OfficeSmall(); break;
            case Look.OfficePark: OfficePark(); break;
            case Look.OfficeWarehouse: OfficeWarehouse(); break;
            case Look.LightFactory or Look.Factory: LightFactory(); break;
            case Look.FlexIndustrial: FlexIndustrial(); break;
            case Look.Distribution or Look.Refinery: Distribution(); break;
            case Look.CoalPlant: CoalPlant(); break;
            case Look.GasPlant: GasPlant(); break;
            case Look.WindTurbine: WindTurbine(); break;
            case Look.SolarFarm: SolarFarm(); break;
            case Look.WaterPump: WaterPump(); break;
            case Look.WaterTower: WaterTower(); break;
            case Look.Landfill: Landfill(); break;
            case Look.Incinerator: Incinerator(); break;
            case Look.PoliceStation: PoliceStation(); break;
            case Look.FireStation: FireStation(); break;
            case Look.Clinic: Clinic(); break;
            case Look.Hospital: Hospital(); break;
            case Look.ElementarySchool: ElementarySchool(); break;
            case Look.HighSchool: HighSchool(); break;
            case Look.College: College(); break;
            case Look.Library: Library(); break;
            case Look.CityHall: CityHall(); break;
            case Look.Museum: Museum(); break;
            case Look.Stadium: Stadium(); break;
            case Look.BusDepot: BusDepot(); break;
            case Look.SmallPark: SmallPark(); break;
            case Look.Playground: Playground(); break;
            case Look.LargePark: LargePark(); break;
            case Look.Plaza: Plaza(); break;
            case Look.SportsField: SportsField(); break;
            case Look.DogPark: DogPark(); break;
            case Look.CommunityGarden: CommunityGarden(); break;
            case Look.SportsCourts: SportsCourts(); break;
            case Look.SkatePark: SkatePark(); break;
            case Look.LinearPark: LinearPark(); break;
            case Look.WaterfrontPark: WaterfrontPark(); break;
            case Look.NatureReserve: NatureReserve(); break;
            case Look.ParkingSmall: ParkingSmall(); break;
            case Look.ParkingLot: SurfaceLot(); break;
            case Look.ParkingSolar: ParkingSolar(); break;
            case Look.ParkingGarage: ParkingGarage(); break;
            case Look.TrainStation: TrainStation(); break;
            case Look.TrainTransfer: TrainTransfer(); break;
            case Look.SubwayStation: SubwayStation(); break;
            case Look.TramDepot: TramDepot(); break;
            case Look.GasStation: GasStation(); break;
            case Look.Convenience: Convenience(); break;
            case Look.FastFood: FastFood(); break;
            case Look.CoffeeDrive: CoffeeDrive(); break;
            case Look.Grocery: Grocery(); break;
            case Look.BigBox: BigBox(); break;
            case Look.Pharmacy: Pharmacy(); break;
            case Look.BankBranch: BankBranch(); break;
            case Look.AutoRepair: AutoRepair(); break;
            case Look.CarWash: CarWash(); break;
            case Look.CarDealer: CarDealer(); break;
            case Look.Gym: Gym(); break;
            case Look.Cinema: Cinema(); break;
            case Look.BowlingAlley: BowlingAlley(); break;
            case Look.Taproom: Taproom(); break;
            case Look.PatioRestaurant: PatioRestaurant(); break;
            case Look.FoodHall: FoodHall(); break;
            case Look.Showroom: Showroom(); break;
            case Look.BoutiqueRow: BoutiqueRow(); break;
            case Look.Flagship: Flagship(); break;
            case Look.DepartmentStore: DepartmentStore(); break;
            case Look.Motel: Motel(); break;
            case Look.SelfStorage: SelfStorage(); break;
            case Look.MedicalPlaza: MedicalPlaza(); break;
            case Look.ApartmentMid: ApartmentMid(); break;
            case Look.MixedTall: MixedTall(); break;
            case Look.OfficeBlock: OfficeBlock(); break;
            case Look.OfficeHigh: if (S.Core == 1) GlassTower(); else OfficeHigh(); break;
            case Look.CitySchool: CitySchool(); break;
            case Look.CityHighSchool: CityHighSchool(); break;
            case Look.CityCollege: CityCollege(); break;
            case Look.PolicePost: PolicePost(); break; case Look.PoliceHQ: PoliceHQ(); break;
            case Look.FireHouse: FireHouse(); break;
            case Look.HealthCenter: HealthCenter(); break;
            case Look.BranchLibrary: BranchLibrary(); break;
            case Look.UqStacked: UqStacked(); break; case Look.UqTwist: UqTwist(); break; case Look.UqTerraces: UqTerraces(); break; case Look.UqSilos: UqSilos(); break; case Look.UqGate: UqGate(); break; case Look.UqPainted: UqPainted(); break; case Look.UqContainers: UqContainers(); break; case Look.UqMission: UqMission(); break; case Look.UqCapsules: UqCapsules(); break; case Look.UqForest: UqForest(); break; case Look.UqMarket: UqMarket(); break; case Look.UqCarousel: UqCarousel(); break; case Look.UqRocket: UqRocket(); break; case Look.UqPagoda: UqPagoda(); break; case Look.UqPalace: UqPalace(); break; case Look.UqDonut: UqDonut(); break; case Look.UqWindmill: UqWindmill(); break; case Look.UqShip: UqShip(); break; case Look.UqCubes: UqCubes(); break; case Look.UqClock: UqClock(); break; case Look.UqPyramid: UqPyramid(); break; case Look.UqRing: UqRing(); break; case Look.UqWedge: UqWedge(); break; case Look.UqEgg: UqEgg(); break; case Look.UqBrewery: UqBrewery(); break; case Look.UqBiodomes: UqBiodomes(); break; case Look.UqInverted: UqInverted(); break; case Look.UqDeco: UqDeco(); break; case Look.RareRuin: RareRuin(); break; case Look.RareTrailer: RareTrailer(); break; case Look.RareBoat: RareBoat(); break; case Look.RareTiny: RareTiny(); break; case Look.RareDome: RareDome(); break; case Look.RareContainer: RareContainer(); break; case Look.RareVictorian: RareVictorian(); break; case Look.RareSkinny: RareSkinny(); break; case Look.RareInfill: RareInfill(); break; case Look.RareChapel: RareChapel(); break; case Look.RareBoarded: RareBoarded(); break;
            case >= Look.SgEncinitas and <= Look.SgOwn: OverStreet(); break;
            case Look.LmHotelDel: LmHotelDel(); break; case Look.LmMidway: LmMidway(); break; case Look.LmStarOfIndia: LmStarOfIndia(); break; case Look.LmCrystalPier: LmCrystalPier(); break; case Look.LmCalifornia: LmCalifornia(); break; case Look.LmBotanical: LmBotanical(); break; case Look.LmOrgan: LmOrgan(); break; case Look.LmMission: LmMission(); break; case Look.LmLighthouse: LmLighthouse(); break; case Look.LmPalomar: LmPalomar(); break; case Look.LmCabrillo: LmCabrillo(); break; case Look.LmSalk: LmSalk(); break; case Look.LmGeisel: LmGeisel(); break; case Look.LmTemple: LmTemple(); break; case Look.LmCoaster: LmCoaster(); break; case Look.LmDepot: LmDepot(); break; case Look.LmBallpark: LmBallpark(); break; case Look.LmConvention: LmConvention(); break; case Look.LmCounty: LmCounty(); break; case Look.LmElCortez: LmElCortez(); break; case Look.LmObelisk: LmObelisk(); break; case Look.LmEmerald: LmEmerald(); break; case Look.LmHarborHotels: LmHarborHotels(); break; case Look.LmMcParlane: LmMcParlane(); break; case Look.LmLibrary: LmLibrary(); break; case Look.LmShell: LmShell(); break; case Look.LmAirSpace: LmAirSpace(); break; case Look.LmSerra: LmSerra(); break; case Look.LmImmaculata: LmImmaculata(); break; case Look.LmBalboa: LmBalboa(); break; case Look.LmLouisBank: LmLouisBank(); break; case Look.LmLeucadian: LmLeucadian(); break; case Look.LmDieguito: LmDieguito(); break; case Look.LmCostaCanyon: LmCostaCanyon(); break; case Look.LmPaloma: LmPaloma(); break; case Look.LmKeno: LmKeno(); break; case Look.LmAlila: LmAlila(); break; case Look.LmKraken: LmKraken(); break; case Look.LmChartHouse: LmChartHouse(); break; case Look.LmKook: LmKook(); break; case Look.LmDelMar: LmDelMar(); break; case Look.LmTermOne: LmTermOne(); break; case Look.LmTermTwo: LmTermTwo(); break; case Look.LmRunwayW: LmRunwayW(); break; case Look.LmRunwayE: LmRunwayE(); break; case Look.LmOrchid: LmOrchid(); break; case Look.LmLestatA: LmLestatA(); break; case Look.LmLestatB: LmLestatB(); break; case Look.LmLestatC: LmLestatC(); break; case Look.LmFashion: LmFashion(); break; case Look.LmMissionMall: LmMissionMall(); break; case Look.LmUtcMall: LmUtcMall(); break; case Look.LmLafayette: LmLafayette(); break; case Look.LmNorthPark: LmNorthPark(); break; case Look.LmSeaport: LmSeaport(); break; case Look.LmSdsu: LmSdsu(); break; case Look.LmElCamino: LmElCamino(); break;
            case Look.UcUnion: UcUnion(); break; case Look.UcPortal: UcPortal(); break; case Look.UcTheater: UcTheater(); break; case Look.UcArena: UcArena(); break; case Look.UcHospital: UcHospital(); break; case Look.UcSunBird: UcSunBird(); break; case Look.UcConcrete: UcConcrete(); break; case Look.UcScience: UcScience(); break; case Look.UcHall: UcHall(); break; case Look.UcTower: UcTower(); break;
            default: throw new System.ArgumentOutOfRangeException(nameof(S), S.Look, "no model for this look");
        }
    }
}
