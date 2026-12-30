using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>One story on the front page. Kind as in News: 0 info, 1 good, 2 warning, 3 bad. Where or Hood says where it happens.</summary>
public sealed class Story { public string Desk, Head, Text, Help; public int Kind; public float Weight; public Vector3? Where; public Hood Hood; public NeedKind? Need; }

/// <summary>
/// The newspaper. Nothing is collected: the page is written from how the city is at this moment, so a problem that is solved is gone
/// from it, and one that lasts is there once. Only a few things that happened (a fire, a closing) are remembered, for some weeks.
/// </summary>
public sealed partial class City
{
    public const int PageStories = 5;
    readonly List<(double Until, Story S)> _press = new();
    /// <summary>Something that happened. It stays news for this many days, and counts less every day.</summary>
    void Print(string desk, string head, string text, int kind, float weight, double days, Vector3? at = null) { if (_hush) return; _press.Insert(0, (Day + days, new Story { Desk = desk, Head = head, Text = text, Kind = kind, Weight = weight, Where = at })); if (_press.Count > 12) _press.RemoveAt(12); }

    static string Names(List<string> n) => n.Count == 0 ? "" : n.Count == 1 ? n[0] : n.Count == 2 ? $"{n[0]} and {n[1]}" : $"{n[0]}, {n[1]} and {n.Count - 2} more";

    /// <summary>The few things worth knowing right now, the weightiest first. Never more than five.</summary>
    public List<Story> FrontPage()
    {
        var all = new List<Story>(); int pop = Population; void Add(string desk, string head, string text, int kind, float weight, Vector3? at = null, string help = null) => all.Add(new Story { Desk = desk, Head = head, Text = text, Kind = kind, Weight = weight, Where = at, Help = help });
        if (pop < 20) return all;

        foreach (var f in Blazes.OrderByDescending(f => f.Fire).Take(1))
        {
            string where = f.B.IsHome ? $"a home on {f.B.Edge?.Name ?? "the edge of town"}" : f.B.Name ?? f.B.Civic?.Name ?? $"a building on {f.B.Edge?.Name}"; int more = Blazes.Count - 1;
            Add("Fire", $"Fire at {where}", (f.Crew ? "Firefighters are on the scene." : f.Station != null ? "Engines are on their way." : "No fire station can get there. It will burn until the building is gone.") + (more > 0 ? $" {more} other building{(more == 1 ? " is" : "s are")} burning too." : ""), f.Station != null ? 2 : 3, 3, new Vector3(f.B.Center.X, f.B.Y, f.B.Center.Y));
        }
        bool dark = PowerMade > 0 && PowerUsed > PowerMade, dry = pop > 300 && WaterUsed > WaterMade; if (dark) Add("Power", "The lights are going out", $"The city wants {PowerUsed * MW:0.0} megawatts and its plants make {PowerMade * MW:0.0}. People without power are unhappy and start to leave.", 3, 2.6f, null, "Another power plant beside a connected road."); else if (PowerMade > 0 && PowerUsed > PowerMade * 0.95f) Add("Power", "Power is nearly used up", $"The city wants {PowerUsed * MW:0.0} megawatts and its plants make {PowerMade * MW:0.0}. When that is gone, homes go dark.", 2, 1.4f, null, "Another power plant beside a connected road.");
        if (dry) Add("Water", WaterMade <= 0 ? "A city without running water" : "Taps run dry", WaterMade <= 0 ? "Nothing bigger than a house can be built until there is water." : $"The city uses {Units.Water(WaterUsed, WaterMade)} a day.", WaterMade <= 0 ? 2 : 3, 2.2f, null, "A water tower or a pump."); else if (WaterMade > 0 && pop > 300 && WaterUsed > WaterMade * 0.95f) Add("Water", "Water is nearly used up", $"The city uses {Units.Water(WaterUsed, WaterMade)} a day.", 2, 1.3f, null, "A water tower or a pump.");
        if (GarbageLoad > 0.2f) Add("Streets", "Garbage piles up on the curbs", $"{GarbageLoad * 100:0}% of it isn\u2019t picked up. It smells, and land loses value.", 2, 1.3f + GarbageLoad, null, "A landfill or a waste-to-energy plant.");
        if (!Free)
        {
            double net = Net_; if (Money < 0) Add("Money", "The city is out of money", RedMonths > 0 ? $"The account has been below zero for {RedMonths} of the {RedLimit} months the state allows." : "The account is below zero.", 3, 3.4f, null, "Raise a tax, cut a budget, or borrow while somebody still lends.");
            else if (net < 0 && Money / -net < 18) Add("Money", $"City Hall has {Math.Max(1, Money / -net):0} month{(Money / -net < 1.5 ? "" : "s")} of money left", $"It spends {Usd(-net)} a month more than it takes in.", Money / -net < 6 ? 3 : 2, Money / -net < 6 ? 2.8f : 1.4f, null, "The Money window shows where it goes.");
        }
        if (LabourForce > 150 && Unemployment > 0.10f) Add("Work", $"{Unemployment * 100:0}% are out of work", $"{Unemployment * LabourForce:N0} people are looking for a job. {(SkillJobless[0] > SkillJobless[1] * 1.3f ? "It is worst for people without a diploma." : "It hits people with and without a diploma.")}", Unemployment > 0.16f ? 3 : 2, 0.7f + Unemployment * 7, null, SkillJobless[0] > SkillJobless[1] * 1.3f ? "Shops and light industry close to where they live." : "Offices, shops or industry, whatever the city has room for.");
        else { int gap = 0; for (int k = 1; k < 3; k++) if (Offered[k] > 100 && Vacant[k] > 0.22f) gap = k; if (gap > 0) Add("Work", "Help wanted", $"Employers can\u2019t fill {Vacant[gap] * 100:0}% of the jobs that ask for a {(gap == 2 ? "college degree" : "high school diploma")}.", 2, 0.6f + Vacant[gap], null, gap == 2 ? "Room at college, and homes that people with a degree want." : "Room at high school, and more homes."); }
        if (Shock < -0.05f) Add("Economy", "Slump across the region", "Businesses sell less, build less and hire fewer people until it passes.", 2, 1.2f);

        // One story for each kind of trouble in the neighborhoods, told from where it is worst.
        foreach (var g in Hoods.Where(h => h.Name != null && h.People + h.Jobs > 80).SelectMany(h => NeedsShown(h).Select(k => (h, k))).GroupBy(x => x.k))
        {
            if (g.Key is NeedKind.Power or NeedKind.Water && (dark || dry) || g.Key == NeedKind.Garbage || g.Key == NeedKind.Jobs && all.Any(s => s.Desk == "Work")) continue;
            var worst = g.OrderByDescending(x => NeedOf(x.h, x.k) * MathF.Sqrt(x.h.People + x.h.Jobs)).First().h; float need = NeedOf(worst, g.Key); if (need < 0.5f) continue; float share = g.Sum(x => (float)(x.h.People + x.h.Jobs)) / Math.Max(1, Hoods.Sum(h => (float)(h.People + h.Jobs)));
            var (what, _, help) = NeedText(worst, g.Key); string n = worst.Name; if (g.Key == NeedKind.Traffic) what = $"{FactsOf(worst).Held?.Name ?? "The main street"} carries more cars than it can take. Trips take longer, and fire engines get stuck too."; if (g.Key == NeedKind.Transit) what = $"{worst.People + worst.Jobs:N0} people live and work there, and hardly anybody can walk to a stop."; var others = g.Where(x => x.h != worst).OrderByDescending(x => NeedOf(x.h, x.k)).Select(x => x.h.Name).ToList();
            var (desk, head, w) = g.Key switch
            {
                NeedKind.Fire => ("Fire", $"No fire engine reaches {n}", 1.1f), NeedKind.Police => ("Crime", $"Crime is up in {n}", 1.1f), NeedKind.Health => ("Health", $"No doctor near {n}", 0.9f), NeedKind.School => ("Schools", $"{n} runs out of school desks", 1f), NeedKind.HighSchool => ("Schools", $"Teenagers in {n} without a high school", 0.9f),
                NeedKind.Parks => ("Parks", $"{n} asks for a park", 0.5f), NeedKind.Parking => ("Parking", $"Nowhere to park in {n}", 0.8f), NeedKind.Transit => ("Transit", $"{n} waits for a bus", 0.7f), NeedKind.Traffic => ("Traffic", $"Traffic is stuck in {n}", 1.2f), NeedKind.Roads => ("Streets", $"Potholes in {n}", 0.7f),
                NeedKind.Power => ("Power", $"{n} sits in the dark", 1.8f), NeedKind.Water => ("Water", $"No running water in {n}", 1.3f), NeedKind.Jobs => ("Work", $"No work within reach of {n}", 0.9f), NeedKind.Crowded => ("Transit", "Standing room only", 0.9f), _ => ("Health", $"Dirty air over {n}", 0.8f)
            };
            all.Add(new Story { Desk = desk, Head = head, Text = what + (others.Count > 0 ? $" It is the same in {Names(others)}." : ""), Help = help, Kind = need > 0.8f && w >= 1 ? 3 : 2, Weight = w * need * (0.6f + share), Hood = worst, Need = g.Key });
        }
        // The one junction that holds up the most people.
        if (all.All(s => s.Desk != "Traffic"))
        {
            RoadNode jam = null; float most = 0; foreach (var n in Net.Nodes.Values) if (n.PlanFactor > 1.1f) { float cars = 0; foreach (var l in n.Legs) cars += l.E.TotalCars; if (cars * n.PlanFactor > most) { most = cars * n.PlanFactor; jam = n; } }
            if (jam != null) { var st = jam.Legs.Select(l => l.E.Name).Where(x => x != null).Distinct().Take(2).ToList(); Add("Traffic", st.Count > 1 ? $"Long lines at {st[0]} and {st[1]}" : $"Long lines on {(st.Count > 0 ? st[0] : "the way into town")}", $"In the rush, {jam.PlanFactor * 100 - 100:0}% more cars arrive than get through.", 2, 0.55f + Math.Min(0.6f, jam.PlanFactor - 1), new Vector3(jam.P.X, Hf.Sample(jam.P.X, jam.P.Y), jam.P.Y), "Turn lanes, another lane, or another way round."); }
        }
        _press.RemoveAll(x => x.Until < Day); foreach (var (until, s) in _press) all.Add(s);

        // Good news, when there is some, and never as an excuse for a longer page.
        var past = History.LastOrDefault(x => x.day < Day - 25); if (past.pop > 100 && pop > past.pop * 1.03f) Add("City", $"{pop - past.pop:N0} new neighbors in {(Day - past.day > 45 ? "the last months" : "a month")}", $"{Name} now has {pop:N0} people.", 1, 0.45f);
        var page = all.OrderByDescending(s => s.Weight).GroupBy(s => s.Desk).SelectMany(g => g.Take(1)).OrderByDescending(s => s.Weight).Take(PageStories).ToList(); return page;
    }
}
