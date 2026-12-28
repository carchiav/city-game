using System;
using Godot;

namespace CityGame;

/// <summary>Made-up names for businesses and public places. The same seed always gives the same name.</summary>
public static class Names
{
    static readonly string[] A = { "Alder", "Birch", "Copper", "Dover", "Elm", "Fairway", "Granite", "Harbor", "Iris", "Juniper", "Kestrel", "Laurel", "Maple", "North Star", "Orchard", "Prairie", "Quarry", "Redwood", "Summit", "Tidewater", "Union", "Valley", "Willow", "Yarrow", "Blue Door", "Corner", "Lantern", "Marigold", "Old Mill", "Pepper", "Riverside", "Silver", "Sunrise", "Three Oaks", "Walnut", "Westgate" };
    public static string Make(BuildingSpec s)
    {
        var l = s.Look; int seed = s.Seed; if (Special.Of(l) is { } odd) return odd.Name; if (Brands.Has(l) && l is not Look.ApartmentTower) return BuildingFactory.MakeName(l, seed, s.Wealth); /* the name on the sign */ var r = new Random(seed * 31 + (int)l); string a = A[r.Next(A.Length)];
        return a + " " + l switch
        {
            Look.Farm => "Farm",
            Look.ElementarySchool or Look.CitySchool => "Elementary", Look.HighSchool or Look.CityHighSchool => "High School", Look.College or Look.CityCollege => "College", Look.SmallPark or Look.LargePark or Look.LinearPark or Look.WaterfrontPark => "Park", Look.Playground => "Playground", Look.CommunityGarden => "Community Garden", Look.DogPark => "Dog Park", Look.NatureReserve => "Nature Reserve", Look.Plaza => "Plaza",
            _ => CivicDef.Of(l)?.Name.ToLower() ?? People.Words(l).ToLower()
        };
    }
}
public sealed partial class City
{
    /// <summary>Whether a business of this name stands within a few streets. Two branches of a chain are fine, but not side by side.</summary>
    bool SameNameNear(Building b) { foreach (var x in BuildingsIn(new Rect2(b.Center, Vector2.Zero).Grow(350))) if (x != b && x.Name == b.Name) return true; return false; }
}