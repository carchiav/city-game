using System;
using System.Collections.Generic;
using System.Linq;

namespace CityGame;

/// <summary>
/// What things cost and what people earn in one part of the country. The land comes with it: each region has its own maps.
/// San Diego figures and where they come from (gathered December 2026):
///   homes      median single-family $1,050,000 (California Association of Realtors, Sept 2026); flats and attached homes scaled from it
///   rent       $1,972 one bedroom, $2,472 two bedrooms (Apartment List, Nov 2026)
///   wages      US median pay by education 2025 (BLS) x 38.01 / 33.54, San Diego's mean wage over the national one (BLS, May 2025)
///   taxes      property levy 1% plus voter-approved bonds, of which cities get 17.7% and the county 21.0%; sales tax 7.75%; hotel tax 10.5% (City of San Diego FY2027 budget)
///   police     $718.3M and fire $402.3M a year for about 1.4 million people (FY2027 adopted budget): $43 and $24 a month each
///   fees       impact fees about $37,400 for a house and $18,300 for a flat, plus the regional road fee of $3,110 (FY2026-27 schedules)
///   buildings  fire station $22.2M (Torrey Pines), library $28.0M (Pacific Highlands Ranch), hospital $3.5M a bed (Scripps La Jolla), bus yard $38M (El Cajon), water tank $11.4M for 2.1 million gallons (Hauck Mesa)
///   parks      about $2.8M an acre (Salk and Beyer parks), small ones $1.2M to $3.4M whatever their size (Parks Master Plan samples)
///   streets    repaving $1.7M a mile (City of San Diego); new lanes from SANDAG's $48M a mile for managed lanes. New local streets are an estimate.
///   power      wind $1,882 and solar $1,865 a kW installed (EIA, 2024 plants)
/// Running costs, the state's share of schools and business property values are estimates built around those.
/// </summary>
public sealed class Locale
{
    public string Name, Blurb, About; public int Climate; public (int map, string name, string blurb)[] Maps;
    public float Build = 1, Pay = 1, Homes = 1, Fees = 1, Sales = 1;
    public float PropertyTax = 1.10f, Assessed = 0.62f, SalesTax = 7.75f, SalesFloor = 7.25f, SalesKept = 1.25f, HotelTax = 10.5f, StatePerPupil = 1240;
    /// <summary>Of each property tax dollar, what reaches the functions this city runs: city, county health and schools.</summary>
    public const float Kept = 0.80f;
    public float[] Salary = { 45400, 60700, 102500 }; public float RentTwo = 2472; public bool Coal; public int Start = 65, Founding = 45;

    public static readonly Locale SanDiego = new()
    {
        Name = "San Diego", Blurb = "Coast, mesas and dry hills. Homes sell for a fortune, and everything you build costs one.", About = "Prices, wages and taxes as they are in San Diego in 2026.", Climate = 1,
        Maps = new[] { (4, "Coast", "Beaches, bluffs and a sheltered bay"), (5, "Mesas and canyons", "Flat tops, steep canyons and one wide valley"), (6, "Inland valley", "A dry riverbed under boulder hills"), (7, "The real San Diego", "The land as it is, with nothing built on it: you start with downtown, the bay and Coronado, and can buy your way up the coast to Oceanside and inland to Poway") }
    };
    public static readonly Locale Heartland = new()
    {
        Name = "Green country", Blurb = "Rivers, lakes and deep green hills. Cheaper to build in, and people earn less.", About = "Rough national averages: homes about 42% and construction about 72% of San Diego's.", Climate = 0, Coal = true,
        Build = 0.72f, Pay = 0.86f, Homes = 0.42f, Fees = 0.40f, Sales = 0.86f, PropertyTax = 1.30f, Assessed = 0.95f, SalesTax = 7.0f, SalesFloor = 5.0f, SalesKept = 1.35f, HotelTax = 9f, StatePerPupil = 1080, Salary = new float[] { 40000, 53500, 90500 }, RentTwo = 1380, Start = 48, Founding = 33,
        Maps = new[] { (0, "River valley", "A wide river through rolling fields"), (1, "Coast", "Headlands and long green slopes"), (2, "Lakes", "Water on every side"), (3, "Plains", "Flat, open and easy to build on") }
    };
    public static readonly Locale[] All = { SanDiego, Heartland };
    public static Locale Of(int map) => map >= 4 ? SanDiego : Heartland;

    static readonly float[] RoadCost = { 4800, 7200, 7000, 15500, 36000, 22000, 700, 11000, 8800, 23000, 47000, 19000, 95000, 9400, 9600, 7600, 16200, 11600, 23800, 25000, 52000, 29000, 4200, 58000, 69000 }, RoadCare = { 5.5f, 8.2f, 8.2f, 19, 26, 18, 0.6f, 14, 10, 28, 34, 30, 62, 10, 10, 9, 20.5f, 15, 29.5f, 20, 37, 22, 4, 42, 50 }, Repave = { 900, 1250, 1250, 2600, 3800, 2200, 120, 1900, 1500, 3600, 4900, 1500, 1800, 1700, 1700, 1350, 2700, 2000, 3700, 2700, 5400, 3000, 700, 6000, 7100 };
    /// <summary>Prices roads for this region. They are shared by everything that draws or builds them.</summary>
    public void Apply() { for (int i = 0; i < RoadType.All.Length; i++) { var t = RoadType.All[i]; t.CostPerM = RoadCost[i] * Build; t.UpkeepPerM = RoadCare[i] * Pay; t.RepavePerM = Repave[i] * Build; } }

    /// <summary>What one home of this kind sells for on an average street.</summary>
    public float HomePrice(Look l, int wealth) => Homes * (wealth == 1 ? 0.82f : wealth == 3 ? 1.45f : 1) * (l switch { Look.Mansion => 2400000, Look.House => 1050000, Look.CottageLow => 830000, Look.SmallHouse => 700000, Look.RowHouse or Look.LiveWork => 860000, Look.Duplex => 740000, Look.Triplex => 660000, Look.Fourplex => 590000, Look.CottageCourt => 640000, Look.CourtyardApartment => 480000, Look.GardenApartment => 470000, Look.WalkUp => 430000, Look.ApartmentSlab => 440000, Look.ApartmentTower => 590000, Look.ApartmentMid => 520000, _ => 500000 });
    /// <summary>One-time fees a builder pays for each home, towards streets, parks, schools, fire and libraries.</summary>
    public float HomeFee(Look l) => Fees * (l switch { Look.House or Look.Mansion or Look.CottageLow or Look.SmallHouse or Look.RowHouse or Look.LiveWork => 40500, Look.Duplex or Look.Triplex or Look.Fourplex or Look.CottageCourt => 27000, _ => 21400 });
    /// <summary>Property behind each job: floor area per worker times what that floor sells for.</summary>
    public float JobProperty(Dev d) => (0.35f + 0.65f * Homes) * (d switch { Dev.CS1 => 190000, Dev.CS2 => 260000, Dev.CS3 => 420000, Dev.CO2 => 125000, Dev.CO3 => 190000, Dev.IR => 60000, Dev.ID => 300000, Dev.IM => 175000, Dev.IHT => 210000, _ => 0 });
    /// <summary>Taxable sales a year for each shop job.</summary>
    public float SalesPerJob(Dev d) => Sales * (d switch { Dev.CS1 => 150000, Dev.CS2 => 190000, Dev.CS3 => 330000, _ => 0 });
    public float RoomSalesPerJob => 95000 * Sales;

    // The sliders show real tax rates. Inside, 9 is what people are used to and every point away from it changes growth.
    public static bool IsShop(Dev d) => d is Dev.CS1 or Dev.CS2 or Dev.CS3;
    public float RateOf(Dev d, float t) => IsShop(d) ? SalesTax + (t - 9) * 0.27f : PropertyTax + (t - 9) * 0.0778f;
    public float TaxOf(Dev d, float rate) => IsShop(d) ? 9 + (rate - SalesTax) / 0.27f : 9 + (rate - PropertyTax) / 0.0778f;
    public (float lo, float hi, float step) RateRange(Dev d) => IsShop(d) ? (SalesFloor, SalesTax + 3, 0.25f) : (PropertyTax - 0.55f, PropertyTax + 0.80f, 0.05f);
}