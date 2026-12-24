namespace CityGame;

sealed partial class Lot
{
    /// <summary>Variant number of this model (0 .. BuildingFactory.Variants - 1).</summary>
    int Var => S.Seed;

    public void Build()
    {
        switch (S.Look)
        {
            case Look.CottageLow: House(true); break;
            case Look.House: House(false); break;
            case Look.Mansion: Mansion(); break;
            case Look.Farm: Farm(); break;
            case Look.RowHouse: RowHouse(); break;
            case Look.WalkUp: WalkUp(); break;
            case Look.ApartmentSlab: ApartmentSlab(); break;
            case Look.ApartmentTower: ApartmentTower(); break;
            case Look.Duplex: Duplex(); break;
            case Look.Triplex: Triplex(); break;
            case Look.Fourplex: Fourplex(); break;
            case Look.CottageCourt: CottageCourt(); break;
            case Look.CourtyardApartment: CourtyardApartment(); break;
            case Look.LiveWork: LiveWork(); break;
            case Look.ShopSmall: ShopSmall(); break;
            case Look.Diner: Diner(); break;
            case Look.StripMall: StripMall(); break;
            case Look.MixedUse: MixedUse(); break;
            case Look.OfficeLow: OfficeLow(); break;
            case Look.OfficeMid: OfficeMid(); break;
            case Look.OfficeTower: OfficeTower(); break;
            case Look.Hotel: Hotel(); break;
            case Look.Workshop: Workshop(); break;
            case Look.Warehouse: Warehouse(); break;
            case Look.TechCampus: TechCampus(); break;
            case Look.OfficeSmall: OfficeSmall(); break;
            case Look.OfficePark: OfficePark(); break;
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
            default: throw new System.ArgumentOutOfRangeException(nameof(S), S.Look, "no model for this look");
        }
    }
}
