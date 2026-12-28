using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>One resident. Never stored: worked out from the home and a number, so the same person always comes back the same.</summary>
public sealed class Person
{
    public int Home, Index, Seed, Work; public string First, Last; public int Age, Since; public bool Female, Retired; public byte Avatar, Tint, Wealth, Paint; public float Scale; public string Job; public VehicleKind Car; /* set once the player has met them */ public Known Tie;
    /* on the way from somewhere else to somewhere else */ public bool Passing; public string Name => $"{First} {Last}"; public string They => Female ? "She" : "He"; public string Their => Female ? "her" : "his";
}

/// <summary>Makes people and their stories out of what the simulation knows about their home, street and work.</summary>
public static class People
{
    static readonly string[] F = { "Maya", "Elena", "Grace", "Priya", "Naomi", "Rosa", "Hannah", "Leila", "Carmen", "Ingrid", "June", "Amara", "Sofia", "Tess", "Yuki", "Bianca", "Dana", "Fatima", "Helen", "Iris", "Joan", "Kim", "Lucia", "Mei", "Nora", "Olga", "Paula", "Quinn", "Ruth", "Sonia", "Tanya", "Vera", "Wendy", "Zoe", "Alma", "Beth" };
    static readonly string[] M = { "Marcus", "Daniel", "Hiro", "Omar", "Peter", "Rafael", "Samuel", "Theo", "Victor", "Andre", "Ben", "Carlos", "David", "Eli", "Frank", "George", "Hassan", "Ivan", "Jamal", "Kenji", "Luis", "Miguel", "Nikhil", "Oscar", "Paul", "Ravi", "Simon", "Tomas", "Umar", "Walter", "Xavier", "Yusuf", "Adam", "Brian", "Colin", "Diego" };
    static readonly string[] L = { "Alvarez", "Bennett", "Chen", "Diaz", "Ellis", "Foster", "Garcia", "Hughes", "Ibrahim", "Jensen", "Kaur", "Lopez", "Moreno", "Nguyen", "Okafor", "Patel", "Quiroga", "Reyes", "Sato", "Torres", "Ueda", "Vargas", "Walsh", "Xu", "Young", "Zimmer", "Abbott", "Barnes", "Costa", "Doyle", "Evans", "Fischer", "Grant", "Haddad", "Irwin", "Jacobs", "Kovacs", "Larsen", "Mitchell", "Novak", "Osei", "Park", "Rossi", "Singh", "Tanaka", "Villa", "Weber", "Yilmaz" };

    public static int Mix(int a, int b) { unchecked { uint h = (uint)a * 2654435761u ^ (uint)b * 40503u; h ^= h >> 15; h *= 2246822519u; h ^= h >> 13; return (int)(h & 0x7fffffff); } }

    public static Person Of(City c, Building home, int index)
    {
        if (c.KnownAt(home.Id, index) is { } met) return met.P; int seed = Mix(home.Id * 911 + home.Spec.Seed, index); var r = new Random(seed); int homes = Math.Max(1, home.Homes), unit = index % homes; var fam = new Random(Mix(home.Id * 77 + home.Spec.Seed, unit + 5000));
        var p = new Person { Home = home.Id, Index = index, Seed = seed, Wealth = (byte)home.Wealth, Last = L[fam.Next(L.Length)], Tint = (byte)r.Next(256), Scale = 0.95f + (float)r.NextDouble() * 0.1f };
        if (r.Next(6) == 0) p.Last = L[r.Next(L.Length)];
        p.Age = index < homes * 2 ? 24 + r.Next(48) : 19 + r.Next(14); p.Retired = p.Age > 66; p.Since = Math.Max(0, (int)(home.Age / 365f * (0.3f + 0.7f * (float)r.NextDouble())));
        var work = p.Retired || r.NextDouble() < c.Unemployment ? null : Workplace(c, home, p.Wealth, seed); p.Work = work?.Id ?? 0; p.Job = p.Retired ? "Retired" : work == null ? (r.Next(3) == 0 ? "Between jobs" : "Works outside the city") : JobTitle(work, p.Wealth, r);
        PickAvatar(p, work, r); p.First = p.Female ? F[r.Next(F.Length)] : M[r.Next(M.Length)];
        p.Car = p.Wealth == 1 ? Pick(r, VehicleKind.Sedan, VehicleKind.Hatchback, VehicleKind.Hatchback, VehicleKind.Pickup, VehicleKind.Van) : p.Wealth == 2 ? Pick(r, VehicleKind.Sedan, VehicleKind.Suv, VehicleKind.Hatchback, VehicleKind.Sedan, VehicleKind.Pickup) : Pick(r, VehicleKind.Suv, VehicleKind.Sedan, VehicleKind.SportsCar, VehicleKind.Suv);
        p.Paint = (byte)VehicleRenderer.RandomPaint(r); return p;
    }
    /// <summary>Somebody who lives elsewhere and only drives by. Looks like people here do, but has no home, work or story in this city.</summary>
    public static Person Stranger(City c, Building like, int index, int seed) { var p = Of(c, like, index); return new Person { Passing = true, Index = -1, Seed = Mix(seed, p.Seed), Wealth = p.Wealth, First = p.First, Last = p.Last, Age = p.Age, Female = p.Female, Avatar = p.Avatar, Tint = p.Tint, Paint = p.Paint, Scale = p.Scale, Car = p.Car, Job = "Passing through" }; }
    static T Pick<T>(Random r, params T[] a) => a[r.Next(a.Length)];

    /// <summary>A job this person could really have: taken from the sampled commutes that leave the same home or street.</summary>
    public static Building Workplace(City c, Building home, int wealth, int seed)
    {
        var l = new List<int>(); if (home.Edge == null) return null;
        foreach (var t in c.TripsOn(home.Edge.Id)) if (t.Purpose == Purpose.Work && t.Mode != Mode.Truck) { int h = t.Back ? t.To : t.From, w = t.Back ? t.From : t.To; if (h == home.Id) { l.Add(w); l.Add(w); l.Add(w); } else if (t.Wealth == wealth && c.Buildings.TryGetValue(h, out var o) && o.Edge == home.Edge) l.Add(w); }
        if (l.Count == 0) return null; l.Sort(); int id = l[seed % l.Count]; return id != 0 && c.Buildings.TryGetValue(id, out var b) && b.State == BuildState.Active ? b : null;
    }

    static void PickAvatar(Person p, Building work, Random r)
    {
        var want = work == null ? AvatarStyle.Casual : work.Look switch
        {
            Look.Clinic or Look.Hospital or Look.HealthCenter => AvatarStyle.Medical, Look.OfficeBlock or Look.OfficeHigh or Look.OfficeLow or Look.OfficeMid or Look.OfficeTower or Look.OfficePark or Look.OfficeSmall or Look.CityHall => AvatarStyle.Business,
            Look.Warehouse or Look.Distribution or Look.OfficeWarehouse => r.Next(2) == 0 ? AvatarStyle.Delivery : AvatarStyle.Construction, Look.Workshop or Look.LightFactory or Look.FlexIndustrial or Look.CoalPlant or Look.GasPlant or Look.Landfill => AvatarStyle.Construction,
            _ => p.Wealth == 3 ? AvatarStyle.Business : AvatarStyle.Casual
        };
        var a = PedRenderer.Avatars; if (r.Next(4) == 0) want = r.Next(3) == 0 ? AvatarStyle.Sports : AvatarStyle.Casual;
        var fit = Enumerable.Range(0, a.Length).Where(i => a[i].Style == want).ToArray(); if (fit.Length == 0) fit = Enumerable.Range(0, a.Length).ToArray();
        int k = fit[r.Next(fit.Length)]; p.Avatar = (byte)k; p.Female = a[k].Female;
    }

    public static string JobTitle(Building b, int w, Random r) => w == 3 && b.Look is Look.Hotel or Look.ShopSmall or Look.MixedUse or Look.StripMall or Look.Diner && w == 3 ? Pick(r, "General manager", "Owner", "Regional manager", "Buyer") : b.Look switch
    {
        Look.ShopSmall or Look.MixedUse or Look.MixedTall => Pick(r, "Shop assistant", "Barista", "Hairdresser", "Store manager", "Baker"), Look.Diner => Pick(r, "Line cook", "Server", "Shift manager"), Look.StripMall => Pick(r, "Cashier", "Stock clerk", "Pharmacist"),
        Look.Hotel => Pick(r, "Receptionist", "Housekeeper", "Chef", "Night porter"), Look.OfficeSmall => w == 1 ? Pick(r, "Receptionist", "Cleaner") : Pick(r, "Dentist", "Accountant", "Insurance agent", "Lawyer"),
        Look.OfficeLow or Look.OfficeMid or Look.OfficeTower or Look.OfficePark or Look.OfficeBlock or Look.OfficeHigh => w == 1 ? Pick(r, "Security guard", "Mail clerk", "Cleaner") : w == 2 ? Pick(r, "Analyst", "Project coordinator", "Designer", "Bookkeeper") : Pick(r, "Managing partner", "Finance director", "Architect", "Senior engineer"),
        Look.Workshop => Pick(r, "Mechanic", "Cabinet maker", "Welder", "Upholsterer"), Look.FlexIndustrial => Pick(r, "Print technician", "Electrician", "Van driver", "Machinist"), Look.LightFactory or Look.Factory => Pick(r, "Assembler", "Line supervisor", "Quality inspector", "Machine operator"),
        Look.Warehouse or Look.Distribution or Look.OfficeWarehouse => Pick(r, "Forklift driver", "Picker", "Dispatcher", "Dock supervisor"), Look.TechCampus => w == 1 ? Pick(r, "Lab assistant", "Cafeteria cook") : Pick(r, "Software developer", "Lab scientist", "Product designer"), Look.Farm => Pick(r, "Farm hand", "Grower"),
        Look.Clinic or Look.Hospital or Look.HealthCenter => w == 3 ? "Doctor" : Pick(r, "Nurse", "Paramedic", "Radiographer"), Look.ElementarySchool or Look.HighSchool or Look.CitySchool or Look.CityHighSchool => Pick(r, "Teacher", "School counselor", "Librarian"), Look.College or Look.CityCollege => Pick(r, "Lecturer", "Researcher", "Registrar"), Look.PoliceStation or Look.PolicePost or Look.PoliceHQ => Pick(r, "Police officer", "Detective"), Look.FireStation or Look.FireHouse => Pick(r, "Firefighter", "Fire captain"),
        Look.GasStation or Look.Convenience => Pick(r, "Cashier", "Night clerk", "Shift manager"), Look.FastFood or Look.CoffeeDrive => Pick(r, "Fry cook", "Barista", "Drive-through cashier", "Shift manager"), Look.PatioRestaurant or Look.Taproom or Look.FoodHall => w == 3 ? Pick(r, "Head chef", "Restaurant owner") : Pick(r, "Line cook", "Server", "Bartender", "Dishwasher"), Look.Grocery or Look.BigBox => Pick(r, "Cashier", "Stock clerk", "Butcher", "Department manager"), Look.Pharmacy or Look.MedicalPlaza => w == 3 ? Pick(r, "Physician", "Dentist", "Pharmacist") : Pick(r, "Pharmacy technician", "Medical assistant", "Receptionist"), Look.BankBranch => Pick(r, "Teller", "Loan officer", "Branch manager"),
        Look.AutoRepair or Look.CarWash => Pick(r, "Mechanic", "Tire technician", "Detailer", "Service writer"), Look.CarDealer => Pick(r, "Car salesperson", "Mechanic", "Finance manager"), Look.Gym => Pick(r, "Personal trainer", "Front desk clerk", "Yoga teacher"), Look.Cinema or Look.BowlingAlley => Pick(r, "Projectionist", "Usher", "Snack bar attendant"), Look.Showroom or Look.BoutiqueRow or Look.Flagship or Look.DepartmentStore => w == 3 ? Pick(r, "Buyer", "Store director") : Pick(r, "Sales associate", "Window dresser", "Tailor", "Cashier"), Look.Motel => Pick(r, "Night clerk", "Housekeeper"), Look.SelfStorage => Pick(r, "Site manager", "Security guard"),
        Look.TrainStation or Look.SubwayStation => Pick(r, "Train driver", "Ticket agent", "Station manager"), Look.TramDepot => Pick(r, "Streetcar driver", "Rail mechanic"), Look.ParkingGarage => "Parking attendant", Look.CityHall => Pick(r, "City planner", "Clerk", "Building inspector"), Look.Museum or Look.Library or Look.BranchLibrary => Pick(r, "Curator", "Archivist", "Guide"), Look.BusDepot => Pick(r, "Bus driver", "Bus mechanic"), _ => Pick(r, "Technician", "Groundskeeper", "Operator")
    };

    public static string PlaceName(City c, int id) => id == 0 ? "outside the city" : c.Buildings.TryGetValue(id, out var b) ? PlaceName(c, b) : "a place that is gone";
    public static string PlaceName(City c, Building b) => b.IsHome ? $"{HouseNumber(b)} {b.Edge?.Name ?? "the edge of town"}" : b.Name ?? b.Civic?.Name ?? Words(b.Look);
    public static int HouseNumber(Building b) => 100 + (int)(b.EdgeS / 4) * 2 + (b.EdgeSide > 0 ? 1 : 0) + (b.Edge?.Id ?? 0) % 9 * 100;
    public static string Words(Look l) => Special.Of(l) is { } odd ? odd.Name : l switch
    {
        Look.CottageLow => "Cottage", Look.SmallHouse => "Small house", Look.House => "Family house", Look.Mansion => "Large villa", Look.RowHouse => "Town house", Look.WalkUp => "Walk-up apartments", Look.ApartmentSlab => "Apartment block", Look.ApartmentTower => "Apartment tower", Look.ApartmentMid => "Mid-rise apartments", Look.Duplex => "Duplex", Look.Triplex => "Triplex", Look.Fourplex => "Fourplex", Look.CottageCourt => "Cottage court", Look.GardenApartment => "Garden apartments", Look.OfficeWarehouse => "Office and warehouse", Look.CourtyardApartment => "Courtyard apartments", Look.LiveWork => "Live-work house",
        Look.ShopSmall => "Shop", Look.StripMall => "Shopping strip", Look.MixedUse => "Shops and small offices", Look.OfficeSmall => "Professional offices", Look.OfficePark => "Office park", Look.OfficeLow or Look.OfficeMid or Look.OfficeBlock => "Office building", Look.OfficeHigh => "High-rise offices", Look.MixedTall => "Shops with floors above", Look.OfficeTower => "Office tower", Look.LightFactory => "Light manufacturing", Look.FlexIndustrial => "Business units", Look.Distribution => "Distribution center", Look.TechCampus => "Technology campus",
        Look.Convenience => "Corner store", Look.FastFood => "Fast food restaurant", Look.CoffeeDrive => "Drive-through coffee shop", Look.Grocery => "Supermarket", Look.BigBox => "Big-box store", Look.BankBranch => "Bank branch", Look.AutoRepair => "Repair shop", Look.CarDealer => "Car dealership", Look.PatioRestaurant => "Restaurant with a patio", Look.BoutiqueRow => "Row of boutiques", Look.Flagship => "Flagship store", Look.SelfStorage => "Self storage", Look.MedicalPlaza => "Medical offices", _ => string.Concat(l.ToString().Select((ch, i) => i > 0 && char.IsUpper(ch) ? " " + char.ToLower(ch) : ch.ToString()))
    };

    /// <summary>A few sentences about this person. Every fact comes from the city as it is now.</summary>
    public static string Story(City c, Person p)
    {
        if (p.Tie is { Gone: not "" } gone) return gone.Gone == "dead" ? $"{p.First} lived here for years. {p.They} died at {p.Age}." : $"{p.First} doesn\u2019t live here any more. {p.They} may come back one day."; if (!c.Buildings.TryGetValue(p.Home, out var h)) return $"{p.First} has just lost {p.Their} home and is staying with friends."; var r = new Random(p.Seed + 9); var s = new List<string>(); int homes = Math.Max(1, h.Homes), unit = p.Index % homes;
        int family = 0; Person other = null; for (int i = unit; i < h.Count; i += homes) { family++; if (i != p.Index) other ??= Of(c, h, i); } string with = family <= 1 || other == null ? "alone" : family == 2 ? $"with {(MathF.Abs(other.Age - p.Age) > 19 ? other.Age > p.Age ? p.Their + (other.Female ? " mother" : " father") : p.Their + (other.Female ? " grown daughter" : " grown son") : other.Last == p.Last && other.Female != p.Female ? p.Their + (other.Female ? " wife" : " husband") : other.Last == p.Last ? p.Their + (other.Female ? " sister" : " brother") : "a roommate")}, {other.First}" : $"in a household of {family}";
        string kind = Words(h.Look).ToLower(); s.Add($"{p.First} is {p.Age} and lives {with} in {(kind.EndsWith("s") ? "the " : "aeiou".Contains(kind[0]) ? "an " : "a ")}{kind} on {h.Edge?.Name ?? "the edge of town"}{(homes > 1 ? $", number {unit + 1} of {homes}" : "")}." + (p.Since < 1 ? $" {p.They} moved in this year." : p.Since == 1 ? $" {p.They} moved in last year." : $" {p.They} has been there for {p.Since} years."));
        if (p.Tie is { Kids: > 0 } kd) s.Add(kd.Kids == 1 ? $"{p.They} has a young child." : $"{p.They} has {(kd.Kids == 2 ? "two" : "three")} children.");
        if (p.Work != 0 && c.Buildings.TryGetValue(p.Work, out var w)) { float min = h.Edge?.CommuteMin ?? 10; s.Add($"{p.They} works as {("AEIOU".Contains(p.Job[0]) ? "an" : "a")} {p.Job.ToLower()} at {PlaceName(c, w)} on {w.Edge?.Name ?? "the edge of town"}. " + (min < 9 ? "The way there is short enough to go home for lunch." : min < 20 ? $"Getting there takes about {min:0} minutes, which suits {(p.Female ? "her" : "him")}." : $"The trip takes {min:0} minutes, and {(p.Female ? "she" : "he")} says it eats up the evening.")); }
        else if (p.Retired) s.Add($"{p.They} stopped working a few years ago and knows most of the street by name."); else s.Add(p.Job == "Between jobs" ? $"{p.They} is looking for work. {(c.Unemployment > 0.1f ? "So are many others." : "Something should turn up soon.")}" : $"{p.They} commutes to a job beyond the city limits.");
        var parks = c.Buildings.Values.Where(b => b.Civic?.Group == "Parks" && b.State == BuildState.Active && b.Center.DistanceTo(h.Center) < 900).OrderBy(b => b.Center.DistanceSquaredTo(h.Center)).Take(4).ToArray();
        if (parks.Length > 0) { var k = parks[p.Seed % parks.Length]; s.Add($"{p.They} {k.Look switch { Look.DogPark => "takes the dog to", Look.CommunityGarden => "grows tomatoes at", Look.SportsCourts => "plays tennis at", Look.SkatePark => "still skates at", Look.Playground => p.Tie is { Kids: > 0 } ? "meets other parents at" : p.Age > 55 ? "watches the kids play at" : "eats lunch in the shade at", Look.WaterfrontPark => "watches the water from", Look.NatureReserve => "goes looking for birds at", Look.SportsField => "coaches on weekends at", Look.Plaza => "drinks coffee at", _ => "likes to read at" }} {PlaceName(c, k)}."); }
        else s.Add($"{p.They} would love a park within walking distance.");
        return string.Join(" ", s);
    }

    /// <summary>What is on their mind: the strongest pluses and minuses of where they live. Good is +1, bad is -1.</summary>
    public static List<(string text, int mood)> Thoughts(City c, Person p)
    {
        var l = new List<(string t, float w, int m)>(); if (!c.Buildings.TryGetValue(p.Home, out var h)) return new(); int i = W.SimIndex(h.Center.X, h.Center.Y); float min = h.Edge?.CommuteMin ?? 10;
        void A(bool on, string t, float w, int m) { if (on) l.Add((t, w, m)); }
        A(!h.Powered, "The power is out again.", 9, -1); A(!h.Watered, "Nothing comes out of the tap.", 8, -1); A(c.Crime[i] > 0.3f, "I don’t walk home alone after dark.", c.Crime[i] * 6, -1); A(c.Air[i] > 0.25f, "The air smells of exhaust.", c.Air[i] * 7, -1);
        A(c.Noise[i] > 0.45f, "The traffic keeps me awake.", c.Noise[i] * 3, -1); A(c.GarbageLoad > 0.3f, "The bins haven’t been emptied in weeks.", c.GarbageLoad * 5, -1); A(min > 24, "I spend half my life in traffic.", min / 9, -1); A(c.Tax[(int)h.Dev] > 11, "Taxes are getting out of hand.", (c.Tax[(int)h.Dev] - 9) * 0.8f, -1);
        A(c.CovHealth[i] < 0.1f && c.Population > 1500, "The nearest doctor is too far away.", 1.6f, -1); A(c.CovSchool[i] < 0.1f && c.Population > 800, "There is no school near here.", 1.5f, -1); A(c.CovPark[i] < 0.08f, "A bit of green would do this street good.", 1.2f, -1);
        A(c.CovPark[i] > 0.45f, "I love having a park around the corner.", 2 + c.CovPark[i], 1); A(c.LandValue[i] > 0.62f, "This is a beautiful part of town.", c.LandValue[i] * 3, 1); A(min < 10 && p.Work != 0, "I can be at work in minutes.", 1.7f, 1); A(c.CovSchool[i] > 0.5f, "The school here is really good.", 1.4f, 1);
        A(c.Crime[i] < 0.06f && c.Population > 600, "I never lock my door.", 1.1f, 1); A(c.Air[i] < 0.05f && c.Population > 600, "The air is so clean here.", 1.0f, 1); A(c.Tax[(int)h.Dev] < 8, "Taxes are low, I can’t complain.", 1.3f, 1); A(h.Edge?.CommuteMin < 14 && c.Traffic.WalkShare > 0.4f, "I can walk almost everywhere.", 1.2f, 1); A(true, "It’s quiet. Nothing much to report.", 0.2f, 0);
        return l.OrderByDescending(x => x.w).Take(3).Select(x => (x.t, x.m)).ToList();
    }
    /// <summary>Yearly pay: what this kind of work earns in the neighborhood they live in, a little more or less for each person.</summary>
    public static double Pay(City c, Person p) => p.Retired || p.Job == "Between jobs" ? 0 : c.Here.Salary[p.Wealth - 1] * (c.Buildings.TryGetValue(p.Home, out var h) ? c.HoodOf(h)?.Wage[p.Wealth - 1] ?? 1 : 1) * c.Prices * (0.82 + 0.4 * (p.Seed % 997 / 997.0));
    public static float Mood(City c, Person p) => c.Buildings.TryGetValue(p.Home, out var h) ? Math.Clamp(h.Desirability * 0.9f + 0.12f, 0, 1) : 0.1f;
}
