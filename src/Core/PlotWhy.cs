using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// How far a kind of building gets on an empty plot, in the order builders ask (City.TryGrow): the later, the closer it is to being built. Joins: too small for a building of its own, but the lot next door
/// can take it in. Rebuild: too small as well, but an older building next door may make way for one that uses both.
/// </summary>
public enum PlotBar : byte { NoDemand, EmptyRooms, Spot, Mix, HoodFull, Weak, NoFit, Joins, Low, Rebuild, Open }

/// <summary>One kind of building on one plot: what stops it, its score here, and the most it can reach with neighbors, the wishes of the neighborhood and luck.</summary>
public readonly record struct PlotKind(Dev Dev, PlotBar Bar, float Score, float Top)
{
    public string Short => Bar switch { PlotBar.NoDemand => "not wanted now", PlotBar.EmptyRooms => "empty rooms fill first", PlotBar.Spot => "not on this spot", PlotBar.Mix => "too much of it here", PlotBar.HoodFull => "enough in this neighborhood", PlotBar.Weak => "spot not good enough yet", PlotBar.NoFit => "does not fit here", PlotBar.Joins => "too small on its own", PlotBar.Low => "nobody builds tall here", PlotBar.Rebuild => "only with the lot next door", _ => "can start any time" };
}

/// <summary>Why nothing stands on a zoned plot, and what the player can do. Bar and Dev belong to the kind the answer begins with; Dev is null when the plot itself is what stops everything. Facts has the numbers behind each of the Kinds, in the same order.</summary>
public sealed class PlotAnswer { public string What, Help; public Dev? Dev; public PlotBar Bar; public bool Open => Dev != null && Bar == PlotBar.Open; public PlotKind[] Kinds = Array.Empty<PlotKind>(); public string[] Facts = Array.Empty<string>(); /* with nothing in the way: how many empty plots there are for this kind, and how many of them builders like better */ public int Free, Better; }

/// <summary>
/// Explains an empty plot with the same numbers and limits that growth uses, so it never names a reason that isn't one.
/// Something about the spot (land value, trucks, air) is only named when putting it right would really let a building start.
/// Most zones allow several kinds, and each may stay away for a reason of its own. The answer begins with a kind that this neighborhood itself still wants, not with the one that gets furthest: high tech that
/// likes the land but has all it wants here says nothing about the warehouses that are wanted and find the land too dear.
/// </summary>
public sealed partial class City
{
    /// <summary>What stops builders here. Null when the plot is gone, has no zone, or something stands on it.</summary>
    public PlotAnswer WhyEmpty(ZoneCell c)
    {
        if (c == null || c.Zone is Zone.None or Zone.Civic || c.B != null || Zones.CellAt(c.C) != c) return null; var st = c.St; var e = st.E; string street = e.Name ?? "the street"; PlotAnswer Plot(string what, string help) => new() { What = what, Help = help };
        // The plot itself: its way to the street, its zone, power, and room for the smallest building.
        if (!e.T.Zonable) return Plot("Nothing can be built along this kind of road.", "Zone along an ordinary street instead."); var f = st.At(c.Col, 0);
        if (f == null) return Plot("There is no plot between this one and the street, and every lot starts at the street.", "It can only become part of the lot beside it. A street that runs past it would give it a front of its own.");
        if (f.B != null) return Plot($"A building has the whole front towards {street} here, and every lot starts at the street.", "If the zone is the same, that lot may take this plot in later. A street on this side would give it a front of its own.");
        if (f.Zone == c.Zone && f.Only != c.Only) return Plot($"The plot in front of it, on {street}, is zoned for another building type. A lot takes only plots that ask for the same.", "Give the plots from the street to here the same type."); if (f.Zone != c.Zone) return Plot($"The plot in front of it, on {street}, {(f.Zone == Zone.None ? "has no zone" : "is zoned for something else")}. Every lot starts at the street.", "Give the plots from the street to here the same zone.");
        if (Asleep(f.Zone, f.C)) return Plot("This high-rise plot lies outside the circle of every city center, so it waits.", "Draw a city center over it, under Zones, or zone it for something lower.");
        if (!HasPower(e.Comp)) return Plot("The streets here have no power, or less than half of what they need.", "Build a power plant, or a road that joins this part to one.");
        var devs = f.Asked is { } ask ? Lots.ByZone[(int)f.Zone].Where(d => Lots.Makes(f.Zone, d, ask)).ToArray() : Lots.ByZone[(int)f.Zone]; var kinds = devs.Select(d => AskBuilders(d, f)).ToArray(); var fits = devs.Select(d => Fitting(f, d)).ToArray(); var h = e.Hood;
        // Something that can start leads. After that a kind the neighborhood itself still wants, and only then one it has enough of: what stops the first is what keeps the plot empty.
        int Rank(PlotKind x) => x.Bar switch { PlotBar.Open => 5, PlotBar.Rebuild or PlotBar.Low => 4, PlotBar.EmptyRooms => 1, PlotBar.NoDemand => 0, _ => h == null || Boost || h.Bar[(int)x.Dev] > 0.1f ? 3 : 2 };
        var k = kinds.OrderByDescending(Rank).ThenByDescending(x => x.Bar).ThenByDescending(x => x.Top).First(); var a = new PlotAnswer { Dev = k.Dev, Bar = k.Bar, Kinds = kinds, Facts = kinds.Select((x, q) => PlotFacts(x, f, fits[q])).ToArray() };
        if (!fits.Contains(true) && !devs.Any(d => OldLotNear(f, d)))
        {
            bool joins = LotTakes(f); a.Dev = null; a.Bar = joins ? PlotBar.Joins : PlotBar.NoFit; int run = 1; while (FreeFor(f, f.Col - run)) run++; int right = 1; while (FreeFor(f, f.Col + right)) right++; run += right - 1; var sizes = devs.SelectMany(d => Sizes(f, d)).OrderBy(x => x.w0 * x.d0).ToArray(); var least = sizes[0]; int deep = 0; while (deep < Strip.Rows && st.At(f.Col, deep) is { B: null } x && x.Like(f)) deep++;
            bool small = !sizes.Any(x => x.w0 <= run && x.d0 <= deep); a.What = (small ? $"There are only {run} free plot{(run == 1 ? "" : "s")} side by side here, {deep} deep. The smallest building for this zone needs {least.w0} side by side, {least.d0} deep." : "The free ground here is too crooked for any building of this zone, or a road or a building next door cuts into it.") + (joins ? " The lot next door may take it in." : "");
            a.Help = joins ? "You can leave it as it is. To get a building of its own here, give the plots beside and behind it the same zone, if they are free." : small ? "Give the plots beside and behind it the same zone. If there is no room, zone it for something that needs less room, like local shops or houses." : "Zone more of the row the same way, or put a small park here."; return a;
        }
        var (what, help, brief) = TellPlot(a, k, f); int i = (int)k.Dev; if (k.Bar is PlotBar.Spot or PlotBar.Weak && h != null && !Boost && h.Bar[i] > 0.1f) what += $" The neighborhood itself wants about {h.Want[i]:N0} {PlotUnit(k.Dev)} of it and has {h.Supply[i]:N0}.";
        // The other kinds of this zone, each with its own reason.
        if (k.Bar is not (PlotBar.Open or PlotBar.Rebuild or PlotBar.Low or PlotBar.NoDemand))
        {
            foreach (var g in kinds.Where(x => x.Dev != k.Dev).OrderByDescending(Rank).ThenByDescending(x => x.Bar).Select(x => (x.Dev, TellPlot(a, x, f).brief)).GroupBy(x => x.brief).Take(3)) { var l = g.Select(x => Lots.DevName[(int)x.Dev].ToLower()).ToArray(); string names = l.Length == 1 ? l[0] : string.Join(", ", l[..^1]) + " and " + l[^1]; what += g.Key == brief ? $" For {names} it is the same: {brief}." : $" {char.ToUpper(names[0])}{names[1..]}: {g.Key}."; }
            if (f.Zone is Zone.IndAgri or Zone.IndMed or Zone.IndHigh && k.Bar is PlotBar.Spot or PlotBar.Weak or PlotBar.HoodFull) help += OtherUse(f);
            // A kind that likes the spot and only waits for its neighborhood is the other way to fill the plot.
            for (int q = 0; q < kinds.Length && k.Bar != PlotBar.HoodFull; q++) if (kinds[q] is { Bar: PlotBar.HoodFull } x && fits[q] && !Lots.IsHomeDev(x.Dev) && x.Score + StartLuck + Company(f) > StartScore) { help += $" {Lots.DevName[(int)x.Dev]} may come once this neighborhood wants more of it: more people who live near by, or a quicker way here, help."; break; }
        }
        if (f.Asked is { } type) { what += $" Only one building type may come here: {People.Words(type)}."; if (k.Bar != PlotBar.Open) help += " Zoning it without a type, under Exact type, lets others build here too."; } a.What = what; a.Help = help; return a;
    }

    static string PlotUnit(Dev d) => Lots.IsHomeDev(d) ? "people" : "jobs";

    /// <summary>What keeps one kind away and what helps, in full, and the reason once more in a few words for a list.</summary>
    (string what, string help, string brief) TellPlot(PlotAnswer a, PlotKind k, ZoneCell f)
    {
        int i = (int)k.Dev; var h = f.St.E.Hood; string low = Lots.DevName[i].ToLower(), unit = PlotUnit(k.Dev), what, help;
        switch (k.Bar)
        {
            case PlotBar.NoDemand:
                bool work = !Lots.IsHomeDev(k.Dev); return (a.Kinds.Length > 1 ? "The city needs nothing of what may be built in this zone right now." : $"The city needs no more {low} right now.",
                    work && k.Dev >= Dev.ID && Capped[i] ? "The roads out of the city carry no more goods. One more road or highway to the edge of the map makes room for more industry." : "The bars at the bottom show what is wanted. The plot keeps its zone and can wait.", "the city needs no more right now");
            case PlotBar.EmptyRooms:
                return ($"The city wants about {Demand[i]:N0} more {unit} in {low}, but buildings that already stand have room for {Spare[i]:N0}. Those fill up before anybody builds new ones.", unit == "jobs" && Staffed[i] < 0.88f ? $"Only {Staffed[i] * 100:0}% of these jobs find workers. More homes, schools and quicker ways to work fill them." : "Nothing is wrong with the plot. It is needed once those rooms are taken.", "empty rooms elsewhere in the city fill first");
            case PlotBar.Mix:
                bool homes = Lots.IsHomeDev(k.Dev); return ($"This neighborhood has too many {(homes ? "homes for its businesses" : "businesses for its homes")}, and high-rise mix keeps the two in balance.", homes ? "It waits for offices or shops. Zone more of it for high-rise homes if homes are all you want." : "It waits for homes. Zone more of it for high-rise offices if offices are all you want.", homes ? "this neighborhood has too many homes for its businesses" : "this neighborhood has too many businesses for its homes");
            case PlotBar.HoodFull:
                bool begun = h.Want[i] > h.Supply[i]; what = $"The city wants more {low}, but not in this neighborhood: it wants about {h.Want[i]:N0} {unit} of that kind and has {h.Supply[i]:N0}." + (begun ? " It has only just begun to want more, and builders notice within a few days." : ""); float staff = h.Staffed[i];
                help = unit == "jobs" && staff < 0.88f ? $"Only {staff * 100:0}% of these jobs find workers here. More homes near by, schools, or a quicker way here for workers raises what it wants." : unit == "jobs" ? "More people who live near by, or a quicker way here, raise what it wants. Or zone this kind in another part of the city." : "More jobs near by, or a quicker way to them, raise what it wants. Or zone homes in another part of the city.";
                if (k.Dev >= Dev.ID && Capped[i]) help += " The roads out of the city also limit how much industry it wants as a whole: another one to the edge of the map helps every neighborhood."; return (what, help, begun ? "this neighborhood has only just begun to want more" : $"this neighborhood has enough, {h.Supply[i]:N0} {unit} where it wants about {h.Want[i]:N0}");
            case PlotBar.Spot: case PlotBar.Weak: return Lacking(k, f, Lots.DevName[i], low);
            case PlotBar.Low: Ceiling(h, out string why); return ($"There is demand, but nobody builds towers in this neighborhood{(why != null ? $", because {why}" : "")}.", "Put that right first. The icon over the neighborhood says how.", "nobody builds towers in this neighborhood");
            case PlotBar.NoFit:
                var room = Sizes(f, k.Dev).OrderBy(x => x.w0 * x.d0).First(); return ($"The city wants more {low}, but its buildings do not fit on the free ground here. The smallest needs {room.w0} plots side by side, {room.d0} deep, on straight ground.", "Give the plots beside and behind it the same zone, if they are free.", $"it does not fit, the smallest building needs {room.w0} plots side by side, {room.d0} deep");
            case PlotBar.Joins: return ($"The free ground here is too small for {low}, but the lot next door may take it in.", "You can leave it as it is. To get a building of its own here, give the plots beside and behind it the same zone, if they are free.", "too little free ground for a building of its own");
            case PlotBar.Rebuild: return ($"There is not enough free ground here for {low}, but an older building next door may make way for one that uses both lots.", "That is up to the builders. It may take long or not happen at all. With more free plots of the same zone beside and behind it, something can start without waiting for that.", "only if an older building next door makes way");
            default:
                RefreshFree(); RefreshVacant(); foreach (var z in ZonesFor[i]) foreach (var o in _vacant[(int)z]) if (o.B == null) { a.Free++; if (o != f && AskBuilders(k.Dev, o, false) is { Bar: PlotBar.Open or PlotBar.Low } other && other.Top > k.Top) a.Better++; }
                return ($"Nothing is in the way: {low} can start here any time." + (k.Top - StartLuck <= StartScore ? " The spot is only just good enough, so it may take a while." : a.Better * 3 > a.Free ? $" Of {a.Free:N0} empty plots for it, {a.Better:N0} suit builders better, and those mostly go first." : ""), "Rows fill from what already stands. You can also put up the first building yourself, under Buildings.", "nothing is in the way");
        }
    }

    /// <summary>The numbers behind one kind on this plot: what its neighborhood wants, how the spot rates, and the room it needs.</summary>
    string PlotFacts(PlotKind k, ZoneCell f, bool fits)
    {
        int i = (int)k.Dev; var h = f.St.E.Hood; float rates = Math.Max(0, k.Score) * 100; var least = Sizes(f, k.Dev).OrderBy(x => x.w0 * x.d0).First();
        string spot = k.Score < Viable ? $"The spot rates {rates:0} of 100, it takes {MathF.Ceiling(Viable * 100):0}." : k.Top <= StartScore ? $"The spot rates {rates:0} of 100. With neighbors and demand counted it gets to {Math.Max(0, k.Top) * 100:0} at best, and it takes more than {StartScore * 100:0}." : $"The spot rates {rates:0} of 100, good enough.";
        return (h == null ? "" : $"This neighborhood wants about {h.Want[i]:N0} {PlotUnit(k.Dev)}, has {h.Supply[i]:N0}. ") + spot + $" Smallest lot {least.w0} plots wide, {least.d0} deep{(fits ? "" : ": no free room for it here")}.";
    }

    /// <summary>Whether shops, offices or homes would do on land that industry turns down, asked with the same questions. The neighborhood may still see it differently once it is zoned, so this is a hint and no promise.</summary>
    string OtherUse(ZoneCell f)
    {
        var e = f.St.E; var h = e.Hood; float near = Company(f); var l = new List<string>();
        foreach (var (name, zone) in new[] { ("offices (Office park)", Zone.OffLow), ("shops (Local shops)", Zone.ComLow), ("homes (Houses)", Zone.ResLow) }) if (Lots.ByZone[(int)zone].Any(d => (zone == Zone.OffLow ? d is Dev.CO2 or Dev.CO3 : zone != Zone.ComLow || d <= Dev.CS3) && Would(d, zone))) l.Add(name);
        if (l.Count == 0) return " By the same measures, offices, shops and houses are not likely to start here right now either."; string all = l.Count == 1 ? l[0] : string.Join(", ", l.Take(l.Count - 1)) + " and " + l[^1];
        return $" {char.ToUpper(all[0])}{all[1..]} rate well enough here and the city wants more of them, so {(l.Count == 1 ? "that zone" : "one of those zones")} is worth a try.";
        bool Would(Dev d, Zone zone) { int i = (int)d; if (AskedFor(i) <= LeastAsked) return false; float raw = Score(d, f.C, e), bar = h == null || Boost ? 0 : h.Bar[i]; return raw >= Viable && bar >= HoodFull && raw + HoodPull * bar + near > StartScore && Fitting(f, d, zone); }
    }

    /// <summary>Takes one kind through the same questions as TryGrow, in the same order. Without shape it leaves out whether a building fits, which takes longest.</summary>
    PlotKind AskBuilders(Dev d, ZoneCell f, bool shape = true)
    {
        int i = (int)d; var h = f.St.E.Hood; float raw = Score(d, f.C, f.St.E), top = raw + StartLuck + (h != null && !Boost ? HoodPull * h.Bar[i] : 0) + Company(f); int s0 = Lots.Stages(f.Zone).min; bool fits = true;
        var bar = AskedFor(i) <= LeastAsked ? Demand[i] > LeastAsked ? PlotBar.EmptyRooms : PlotBar.NoDemand : raw < Viable ? PlotBar.Spot : Lopsided(f.Zone, h, d) ? PlotBar.Mix : h != null && !Boost && h.Bar[i] < HoodFull ? PlotBar.HoodFull : top <= StartScore ? PlotBar.Weak
            : shape && !(fits = Fitting(f, d)) && !OldLotNear(f, d) ? LotTakes(f) ? PlotBar.Joins : PlotBar.NoFit : f.Zone is Zone.ResTower or Zone.ComTower && Ceiling(h, out _) < s0 ? PlotBar.Low : fits ? PlotBar.Open : PlotBar.Rebuild; return new(d, bar, raw, top);
    }

    /// <summary>What about the spot keeps this kind away. One thing alone when putting it right would be enough, otherwise the few that are enough together.</summary>
    (string what, string help, string brief) Lacking(PlotKind k, ZoneCell f, string name, string low)
    {
        var d = k.Dev; int i = (int)d; var e = f.St.E; var h = e.Hood; var s = SpotFor(d, f.C, e); float raw = k.Score, near = Company(f), need = Math.Max(Viable - raw, StartScore - k.Top) + 0.001f; var l = new List<(float gain, string brief, string what, string help)>(); void Add(PlotSpot better, string brief, string what, string help) { float g = Appeal(d, better) - raw; if (g > 0.01f) l.Add((g, brief, what, help)); }
        // Land value: the score is a straight line in it, so the value at which building would start is known.
        float slope = Appeal(d, s with { Land = 1 }) - Appeal(d, s with { Land = 0 }), at = MathF.Abs(slope) < 0.01f ? -1 : s.Land + need / slope; bool dear = slope < 0;
        bool also = k.Bar == PlotBar.Spot && (Lopsided(f.Zone, h, d) || h != null && !Boost && h.Bar[i] < HoodFull); /* then a better spot alone would not do */ string more = also ? $" This neighborhood also has all the {low} it wants for now." : "", too = also ? ", and this neighborhood has enough of it" : "";
        string turn = also || at is < 0.05f or > 0.95f ? "" : dear ? $". {name} would come at about {MathF.Floor(at * 100):0} or less" : $". {name} would come at about {MathF.Ceiling(at * 100):0} or more";
        Add(s with { Land = dear ? 0.05f : 0.95f }, dear ? "the land is too dear" : "the land is not good enough", dear ? $"the land is too dear, with a value of {s.Land * 100:0} of 100{turn}" : $"the land is not good enough, with a value of {s.Land * 100:0} of 100{turn}", dear ? "Zone it where land is cheaper: further from parks, landmarks, water and wealthy homes. The Land value map shows where." : "Parks and landmarks near by raise land value. Pollution, crime, noise and industry lower it.");
        Add(s with { Freight = 0 }, "trucks need too long to the edge of the map", $"trucks need {e.FreightMin:0} minutes from here to the edge of the map", "A shorter or less crowded way to a highway helps, or another road out of the city.");
        Add(s with { Air = 0 }, "the air is too dirty", $"the air is dirty, {s.Air * 100:0} of 100", "Keep heavy traffic, power plants and dirty industry further away.");
        Add(s with { Crime = 0 }, "there is too much crime", $"crime is at {s.Crime * 100:0} of 100", "A police station in reach helps.");
        Add(s with { Noise = 0 }, "it is too loud", $"it is loud here, {s.Noise * 100:0} of 100", "Keep big roads and loading docks away.");
        Add(s with { Customers = 1 }, "too few customers can get here", "too few customers can get here", "More homes near by, or a street that more people use.");
        Add(s with { Trip = Math.Min(0, s.Trip) }, "work is too far away", d <= Dev.R3 && e.Jobless > 0.07f ? $"it is {e.CommuteMin:0} minutes to work, and {e.Jobless * 100:0}% on this street find none" : $"it is {e.CommuteMin:0} minutes to work", "More jobs near by, or a quicker way to them.");
        Add(s with { Park = 1 }, "there is too little green", "there is little green near by", "Put a park within a walk."); Add(s with { School = 1, NoSchool = 0 }, "schools are far or full", "schools are far or full", "A school in reach with free places."); Add(s with { Health = 1, NoDoctor = 0 }, "there is no good care near by", "there is no good care near by", "A clinic or a hospital in reach.");
        Add(s with { Learned = 100 }, "too few people here are well educated", $"education in the city is at {s.Learned:0} of 100", "Schools and libraries raise it, over years."); Add(s with { College = 1 }, "there is no college near by", "there is no college near by", "A college in reach.");
        Add(s with { NoParking = 0 }, "there is too little parking", $"{s.NoParking * 100:0}% of the drivers on this street find no place to park", "A parking lot or garage within a short walk."); Add(s with { NoFire = 0 }, "fire crews hardly reach it", "fire crews hardly reach this neighborhood", "A fire station in reach."); Add(s with { Garbage = 0, Litter = 0 }, "garbage is piling up", "garbage is piling up", "Another landfill or a waste-to-energy plant.");
        // These two count for starting, but no neighbor makes up for a spot that is no good by itself.
        if (k.Bar == PlotBar.Weak)
        {
            if (near < 0.17f) l.Add((0.17f - near, "few builders like to be first here", near < 0 ? "nothing stands along this side of the street yet, and few builders like to be first" : "nothing stands right beside it yet, and builders like to join a row", "Put up one building yourself, under Buildings. The plots beside it are worth more to builders at once."));
            if (h != null && !Boost && h.Bar[i] < 0.5f) l.Add((HoodPull * (1 - h.Bar[i]), "this neighborhood wants little of it", $"this neighborhood wants only about {h.Want[i]:N0} {PlotUnit(d)} of this kind and has {h.Supply[i]:N0}", Lots.IsHomeDev(d) ? "More jobs near by, or a quicker way to them." : "More people who live near by, or a quicker way here for workers."));
        }
        l.Sort((x, y) => y.gain.CompareTo(x.gain)); var one = l.Where(x => x.gain >= need).ToList(); string Full(string t) => t.TrimEnd('.') + ".";
        if (one.Count > 0) return (Full($"The city wants more {low}, but not on this spot: {one[0].what}") + more, one[0].help + (one.Count > 1 && !also ? $" Or this alone would be enough: {char.ToLower(one[1].help[0])}{one[1].help[1..]}" : ""), one[0].brief + too);
        float sum = 0; var some = new List<(float gain, string brief, string what, string help)>(); foreach (var x in l) { if (sum >= need || some.Count == 3) break; some.Add(x); sum += x.gain; }
        return (some.Count == 0 ? $"The city wants more {low}, but this spot does not suit it." : Full($"The city wants more {low}, but several things together keep it from this spot: " + string.Join("; ", some.Select(x => x.what))) + more, some.Count == 0 ? "Zone it for something else." : sum < need ? "Even with all of that put right it would hardly do. Zone it for something else." : string.Join(" ", some.Select(x => x.help)), (some.Count == 0 ? "the spot does not suit it" : string.Join(", ", some.Select(x => x.brief))) + too);
    }

    static readonly Dictionary<(Zone, Dev), CityGame.Look[]> _plotLooks = new(); static readonly Dictionary<(Zone, Dev), (int w0, int w1, int d0, int d1)[]> _plotSizes = new();
    /// <summary>What may be built for a kind in a zone, also the small ones builders fall back to (GrowAt).</summary>
    static CityGame.Look[] PlotLooks(Zone z, Dev d)
    {
        if (_plotLooks.TryGetValue((z, d), out var known)) return known; var rng = new Random(7); var (a, b) = Lots.Stages(z); var l = new HashSet<CityGame.Look>(); for (int s = a; s <= b; s++) for (int n = 0; n < 60; n++) l.Add(Lots.PickLook(z, d, s, rng));
        if (z == Zone.IndHigh) l.Add(CityGame.Look.FlexIndustrial); if (z == Zone.ResLow) l.Add(CityGame.Look.SmallHouse); if (z is Zone.ResMed or Zone.ResHigh) { l.Add(CityGame.Look.RowHouse); l.Add(CityGame.Look.LiveWork); } if (z is Zone.ComLow or Zone.ComMed && d <= Dev.CS3) l.Add(CityGame.Look.ShopSmall); return _plotLooks[(z, d)] = l.ToArray();
    }
    /// <summary>The lots those buildings ask for.</summary>
    static (int w0, int w1, int d0, int d1)[] Sizes(Zone z, Dev d) { if (_plotSizes.TryGetValue((z, d), out var known)) return known; int s = Lots.Stages(z).min; return _plotSizes[(z, d)] = PlotLooks(z, d).Select(x => Lots.SizeWish(x, s)).Distinct().ToArray(); }
    static (int w0, int w1, int d0, int d1)[] Sizes(ZoneCell f, Dev d) => f.Asked is { } ask ? new[] { Lots.SizeWish(ask, Lots.LeastStage(f.Zone, ask)) } : Sizes(f.Zone, d);
    static bool FreeFor(ZoneCell f, int col) => f.St.At(col, 0) is { B: null } x && x.Like(f);
    /// <summary>Whether some building of a kind has room on free plots around this one, by the rules of GrowAt. With a zone: if these plots were zoned for that.</summary>
    public bool Fitting(ZoneCell f, Dev d, Zone zone = Zone.None)
    {
        var st = f.St; foreach (var (w0, w1, d0, d1) in zone == Zone.None ? Sizes(f, d) : Sizes(zone, d)) for (int w = w0; w <= w1; w++) for (int x = f.Col - w + 1; x <= f.Col; x++)
        {
            bool ok = true; for (int c = x; c < x + w && ok; c++) for (int r = 0; r < d0 && ok; r++) ok = st.At(c, r) is { B: null } y && y.Like(f); if (!ok) continue;
            if (ZoneGrid.LotQuad(st, x, x + w, d0, out var q) && !RoadThrough(q) && !Treads(q) && !BuildingsIn(Poly.Bounds(q)).Any(b => Poly.Penetration(b.Ground, q) > 0.4f)) return true;
        }
        return false;
    }
    /// <summary>
    /// Whether a building of this kind would fit if older ones beside the plot made way: GrowAt also counts lots that are abandoned, or old enough and smaller or poorer than what would come. Asked with the
    /// tallest building the spot could bring, so yes means it may happen and not that it will.
    /// </summary>
    bool OldLotNear(ZoneCell f, Dev d)
    {
        var st = f.St; var z = f.Zone; int wealth = Lots.WealthOf(d); var (s0, s1) = Lots.Stages(z); int top = HighRise(z) || z == Zone.ResHigh ? s1 : Math.Clamp(1 + (int)((Score(d, f.C, st.E) + StartLuck - 0.38f) * 15f), s0, Math.Max(s0, Math.Min(s1, StageCap(Population)))); // as in BuildOn
        bool Goes(Building b) => b.Civic == null && !b.Fixed && b.State != BuildState.Construction && (b.State == BuildState.Abandoned || b.Age >= Settled && (b.Spec.Stage < top || b.Spec.Stage == top && b.Wealth < wealth));
        bool Row(int x, int w, int r) { for (int c = x; c < x + w; c++) if (st.At(c, r) is not { } y || !y.Like(f) || y.B != null && !Goes(y.B)) return false; return true; }
        (float area, int had, bool poor)? Ground(int x, int w, int n)
        {
            if (!ZoneGrid.LotQuad(st, x, x + w, n, out var q)) return null; var old = BuildingsIn(Poly.Bounds(q)).Where(b => Poly.Penetration(b.Ground, q) > 0.4f).ToList(); if (old.Any(b => !Goes(b)) || RoadThrough(q) || Treads(q)) return null;
            return (Poly.Area(q), old.Where(b => b.State == BuildState.Active).Sum(b => b.Capacity), old.All(b => b.State == BuildState.Abandoned || b.Wealth < wealth));
        }
        var seen = new Dictionary<(int, int, int), (float area, int had, bool poor)?>(); foreach (var look in f.Asked is { } ask ? new[] { ask } : PlotLooks(z, d))
        {
            var (w0, w1, d0, d1) = Lots.SizeWish(look, top); for (int w = w0; w <= w1; w++) for (int x = f.Col - w + 1; x <= f.Col; x++)
            {
                int deep = 0; while (deep < Math.Min(d1, Strip.Rows) && Row(x, w, deep)) deep++; for (int n = deep; n >= d0; n--)
                {
                    if (!seen.TryGetValue((x, w, n), out var lot)) seen[(x, w, n)] = lot = Ground(x, w, n); if (lot is not { } g) continue;
                    // Only something clearly bigger, or for a wealthier crowd, takes the place of what stands.
                    int people = Lots.CapacityOf(look, d, top, g.area); if (g.had == 0 || people >= g.had * 1.7f || g.poor && people >= g.had * 0.45f) return true;
                }
            }
        }
        return false;
    }
    /// <summary>Whether the lot next door can take in the free plots here, by the rules of Absorb, but without doing it.</summary>
    bool LotTakes(ZoneCell f)
    {
        var st = f.St; int l = f.Col, r = f.Col; while (r - l < 4 && FreeFor(f, l - 1)) l--; while (r - l < 4 && FreeFor(f, r + 1)) r++; if (r - l > 2) return false;
        foreach (var b in new[] { st.At(l - 1, 0)?.B, st.At(r + 1, 0)?.B })
        {
            if (b == null || b.Civic != null || b.Zone != f.Zone || b.State != BuildState.Active || b.Edge != st.E || f.Asked is { } ask && ask != b.Look) continue; int c0 = 99, c1 = -1; foreach (var c in b.Cells) if (c.St == st && c.Row == 0) { c0 = Math.Min(c0, c.Col); c1 = Math.Max(c1, c.Col); } if (c1 < 0) continue;
            c0 = Math.Min(c0, l); c1 = Math.Max(c1, r); int w = c1 - c0 + 1; if (w > Math.Max(5, b.Spec.WidthCells + 2) || w > b.Spec.WidthCells * 2) continue; bool free = true; for (int c = l; c <= r && free; c++) for (int n = 0; n < b.Spec.DepthCells && free; n++) free = st.At(c, n) is { B: null } x && x.Like(f);
            if (free && ZoneGrid.LotQuad(st, c0, c1 + 1, b.Spec.DepthCells, out var q) && !BuildingsIn(Poly.Bounds(q)).Any(o => o != b && Poly.Penetration(o.Ground, q) > 0.4f) && !RoadThrough(q)) return true;
        }
        return false;
    }
}
