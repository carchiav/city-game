using System;

namespace CityGame;

/// <summary>Made-up names for businesses and public places. The same seed always gives the same name.</summary>
public static class Names
{
    static readonly string[] A = { "Alder", "Birch", "Copper", "Dover", "Elm", "Fairway", "Granite", "Harbor", "Iris", "Juniper", "Kestrel", "Laurel", "Maple", "North Star", "Orchard", "Prairie", "Quarry", "Redwood", "Summit", "Tidewater", "Union", "Valley", "Willow", "Yarrow", "Blue Door", "Corner", "Lantern", "Marigold", "Old Mill", "Pepper", "Riverside", "Silver", "Sunrise", "Three Oaks", "Walnut", "Westgate" };
    static T P<T>(Random r, params T[] x) => x[r.Next(x.Length)];
    public static string Make(Look l, int seed)
    {
        var r = new Random(seed * 31 + (int)l); string a = A[r.Next(A.Length)];
        return a + " " + l switch
        {
            Look.ShopSmall => P(r, "Bakery", "Books", "Hardware", "Grocer", "Cafe", "Florist", "Pharmacy", "Barbers", "Deli"), Look.Diner => P(r, "Diner", "Grill", "Kitchen"), Look.StripMall => P(r, "Plaza", "Market Center", "Shopping Center"), Look.MixedUse => P(r, "Building", "House", "Block", "Corner"), Look.Hotel => P(r, "Hotel", "Inn"),
            Look.OfficeSmall => P(r, "Dental", "Law Office", "Accounting", "Insurance", "Clinic Rooms"), Look.OfficePark => P(r, "Office Park", "Business Park"), Look.OfficeLow or Look.OfficeMid => P(r, "Partners", "Center", "Offices", "Mutual"), Look.OfficeTower => P(r, "Tower", "Plaza Tower", "Financial"),
            Look.Workshop => P(r, "Auto Repair", "Joinery", "Metalwork", "Upholstery"), Look.FlexIndustrial => P(r, "Business Units", "Trade Center", "Works"), Look.LightFactory => P(r, "Instruments", "Packaging", "Furniture", "Textiles", "Components"), Look.Warehouse => P(r, "Storage", "Supply"), Look.Distribution => P(r, "Logistics", "Freight"), Look.TechCampus => P(r, "Labs", "Systems", "Robotics", "Biotech"), Look.Farm => "Farm",
            Look.ElementarySchool => "Elementary", Look.HighSchool => "High School", Look.College => "College", Look.SmallPark or Look.LargePark or Look.LinearPark or Look.WaterfrontPark => "Park", Look.Playground => "Playground", Look.CommunityGarden => "Community Garden", Look.DogPark => "Dog Park", Look.NatureReserve => "Nature Reserve", Look.Plaza => "Plaza",
            _ => CivicDef.Of(l)?.Name.ToLower() ?? People.Words(l).ToLower()
        };
    }
}