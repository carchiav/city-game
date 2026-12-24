using System;

namespace CityGame;

public static partial class BuildingFactory
{
    // Invented surnames, streets and house names. Trades follow the shop signs on the model.
    static readonly string[] Surnames = { "Aldane", "Bellwick", "Corrow", "Dunmarsh", "Ellery", "Farrowby", "Gantley", "Hollin", "Ivers", "Jessop", "Kestrow", "Larkham", "Merriden", "Norcott", "Oakhurst", "Pellam", "Quillan", "Rosterne", "Sallow", "Tarrant", "Umberley", "Vantry", "Wexcombe", "Yarrow", "Zeller", "Okafor", "Moreau", "Lindqvist", "Santoro", "Nakahara", "Petrov", "Varga" };
    static readonly string[] Streets = { "Alder", "Birch", "Canal", "Chapel", "Copper", "Elm", "Fern", "Garnet", "Harbor", "Hazel", "Juniper", "Lantern", "Linden", "Maple", "Mill", "Orchard", "Quarry", "Rowan", "Sable", "Station", "Tanner", "Thistle", "Willow", "Wren" };
    static readonly string[] Words = { "Ashgrove", "Bright Harbor", "Cedar Point", "Clearwater", "Copperline", "Eastmoor", "Fairhaven", "Foxglove", "Greystone", "Highfield", "Kingfisher", "Larkspur", "Meridian", "Northgate", "Old Mill", "Pinecrest", "Red Oak", "Riverbend", "Silverleaf", "Southbank", "Stonebridge", "Summit", "Tidewater", "Westbrook" };
    static readonly string[] Firms = { "Analytics", "Architects", "Consulting", "Design", "Engineering", "Insurance", "Law", "Logistics", "Media", "Partners", "Research", "Software", "Surveying", "Travel" };
    static readonly string[] Trades = { "Cabinets", "Castings", "Ceramics", "Electrics", "Fabrication", "Glassworks", "Instruments", "Joinery", "Packaging", "Plastics", "Printing", "Textiles", "Tooling", "Valves" };

    /// <summary>A believable invented name for a building. The same look and seed always give the same name, and shop names match the first sign.</summary>
    public static string MakeName(Look look, int seed)
    {
        uint h = (uint)seed * 2246822519u + (uint)look * 3266489917u; h ^= h >> 13; h *= 1274126177u; h ^= h >> 16; uint step = 0;
        int I(int n) { h = h * 1664525u + 1013904223u + step++; return (int)((h >> 8) % (uint)n); }
        string P(string[] a) => a[I(a.Length)];
        int v = Reduce(new BuildingSpec(look, 1, 1, 1, 1, seed)).Seed; string name = P(Surnames), street = P(Streets), word = P(Words); int number = 2 + I(180), k = I(4);
        string Shop(string sign) { string t = sign[0] + sign.Substring(1).ToLowerInvariant(); return k switch { 0 => $"{name}'s {t}", 1 => $"{street} Street {t}", 2 => $"{word} {t}", _ => $"{name} & {P(Surnames)} {t}" }; }
        switch (look)
        {
            case Look.CottageLow or Look.House or Look.Duplex or Look.Triplex or Look.RowHouse: return $"{number} {street} {(k == 0 ? "Lane" : k == 1 ? "Avenue" : "Street")}";
            case Look.Mansion: return k == 0 ? $"{name} House" : $"{word} {(k == 1 ? "Manor" : k == 2 ? "Hall" : "Lodge")}";
            case Look.Fourplex: return $"{number} {street} Street";
            case Look.CottageCourt: return $"{street} {(k < 2 ? "Cottages" : "Court")}";
            case Look.WalkUp: return k < 2 ? $"{number} {street} Street" : $"{word} {(k == 2 ? "Flats" : "House")}";
            case Look.CourtyardApartment: return $"{word} {(k < 2 ? "Court" : k == 2 ? "Gardens" : "Close")}";
            case Look.ApartmentSlab: return $"{word} {(k < 2 ? "Apartments" : k == 2 ? "House" : "Terrace")}";
            case Look.ApartmentTower: return k < 2 ? $"{word} Tower" : k == 2 ? $"{number} {street}" : $"The {word}";
            case Look.ShopSmall or Look.MixedUse or Look.LiveWork: return Shop(Lot.ShopWord(look, v));
            case Look.StripMall: return $"{word} {(k < 2 ? "Plaza" : k == 2 ? "Shopping Center" : "Corner")}";
            case Look.Diner: return v % 6 == 1 ? $"{street} Road Fuel" : v % 6 == 5 ? $"{name}'s Pizza" : v % 6 == 0 ? $"{name}'s Diner" : $"{word} Burgers";
            case Look.OfficeSmall: return $"{name} {P(Firms)}";
            case Look.OfficeLow or Look.OfficeMid: return k == 0 ? $"{name} & {P(Surnames)} {P(Firms)}" : k == 1 ? $"{word} House" : $"{word} {P(Firms)}";
            case Look.OfficeTower: return k < 2 ? $"{word} Tower" : k == 2 ? $"One {street} Place" : $"{name} Center";
            case Look.OfficePark: return $"{word} Business Park";
            case Look.TechCampus: return $"{word} {(k < 2 ? "Labs" : "Campus")}";
            case Look.Hotel: return k == 0 ? $"Hotel {word}" : k == 1 ? $"The {name} Hotel" : $"{word} {(k == 2 ? "Inn" : "Hotel")}";
            case Look.Farm: return $"{(k < 2 ? word : name)} Farm";
            case Look.Workshop: return $"{name} {P(Trades)}";
            case Look.Factory or Look.LightFactory: return $"{word} {P(Trades)}";
            case Look.FlexIndustrial: return $"{street} Street Trade Park";
            case Look.Warehouse: return $"{word} Storage";
            case Look.Refinery or Look.Distribution: return $"{word} Distribution";
            case Look.CoalPlant or Look.GasPlant: return $"{word} Power Station";
            case Look.WindTurbine: return $"{word} Wind Turbine";
            case Look.SolarFarm: return $"{word} Solar Farm";
            case Look.WaterPump: return $"{street} Street Pumping Station";
            case Look.WaterTower: return $"{word} Water Tower";
            case Look.Landfill: return $"{word} Landfill";
            case Look.Incinerator: return $"{word} Waste-to-Energy Plant";
            case Look.PoliceStation: return $"{street} Street Police Station";
            case Look.FireStation: return $"Fire Station {1 + number % 40}";
            case Look.Clinic: return $"{street} Street Clinic";
            case Look.Hospital: return $"{word} General Hospital";
            case Look.ElementarySchool: return $"{street} Street Elementary School";
            case Look.HighSchool: return $"{word} High School";
            case Look.College: return $"{word} College";
            case Look.Library: return $"{name} Library";
            case Look.SmallPark: return $"{street} Green";
            case Look.Playground: return $"{street} Street Playground";
            case Look.LargePark: return $"{word} Park";
            case Look.Plaza: return $"{name} Square";
            case Look.SportsField: return $"{word} Playing Fields";
            case Look.CityHall: return "City Hall";
            case Look.Museum: return $"{name} Museum";
            case Look.Stadium: return $"{word} Stadium";
            case Look.BusDepot: return $"{street} Street Bus Depot";
            case Look.DogPark: return $"{street} Dog Park";
            case Look.CommunityGarden: return $"{street} Community Garden";
            case Look.SportsCourts: return $"{street} Street Courts";
            case Look.SkatePark: return $"{word} Skate Park";
            case Look.LinearPark: return $"{street} Walk";
            case Look.WaterfrontPark: return $"{word} Promenade";
            case Look.NatureReserve: return $"{word} Nature Reserve";
            default: return $"{word} Building";
        }
    }
}