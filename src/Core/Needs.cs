using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

public enum NeedKind : byte { Fire, Police, Health, School, HighSchool, Parks, Parking, Transit, Traffic, Roads, Power, Water, Garbage, Jobs, Air, Crowded, Count }

/// <summary>
/// What each neighborhood is missing, and what that costs it. Every need is measured where people live and work, shows as an icon
/// over that neighborhood instead of a message about the whole city, and has a price: nobody builds tall where there is nowhere
/// to park and nothing to ride, shops lose the customers who can't stop, and insurers stay away from streets no fire crew reaches.
/// </summary>
public sealed partial class City
{
    public const float ShowNeed = 0.36f, HideNeed = 0.22f;
    public static readonly string[] NeedName = { "No fire cover", "Crime", "No doctor nearby", "No place at school", "No high school", "Few parks", "Nowhere to park", "No transit", "Jammed streets", "Worn-out streets", "Power cuts", "No running water", "Garbage piling up", "Out of work", "Dirty air", "Packed transit" };
    public static readonly string[] NeedIcon = { "fire", "shield", "heart", "school", "school", "tree", "parking", "bus", "signal", "road", "power", "water", "trash", "people", "factory", "train" };

    /// <summary>Everything about a neighborhood that gets measured, weighted by the people and jobs there.</summary>
    public sealed class Facts { public float Weight, Fire, Police, Health, School, High, Parks, Air, Noise, Crime, Land, Commute, Walk, Bus, Lack, LackCars, CarsHere, Bays, Jam, Wear, Dark, Dry, Transit, Hectares, Kids0, Seated0, Kids1, Seated1, Value, Rent, Crowd, Cars, CarHomes, /* time lost in traffic, as a share of the same trips on empty roads */ Late, /* drivers from here who find no place where they go, as a share */ There; public Hood Scarce; /* the bottleneck that lies here, the way it is driven, how many neighborhoods lose most of their time there and how badly the worst of them */ public RoadEdge Held; public int HeldWay, Slows; public float Strength; public Stop WorstStop; public int Homes, Burnt, Empty; public RoadEdge WorstRoad, WorstPark, WorstJam; public float Dense => Hectares > 0.5f ? Weight / Hectares : 0; }
    Dictionary<int, Facts> _facts = new(); double _factsAt = -99; int _factsFor = -1;
    public Facts FactsOf(Hood h) { if (_factsFor != HoodVersion || Math.Abs(Day - _factsAt) > 4) Measure(); return _facts.GetValueOrDefault(h.Id) ?? new Facts(); }

    /// <summary>Cars on this street that find no place at all within a short walk, as a share of those that need one.</summary>
    public static float ParkLack(RoadEdge e) => Math.Clamp(Math.Max(e.ParkDay, e.ParkNight) - 1, 0, 1);

    void Measure() { FactsBegin(); FactsOfHoods(); FactsEnd(); }
    /// <summary>What is being measured, until it is whole: a very big city takes a few frames for it, and the panels read the last one until then. When somebody needs it at once in between, that ends it.</summary>
    Dictionary<int, Facts> _facts1; bool[] _rides = Array.Empty<bool>(); int[] _lives = Array.Empty<int>(); int _facts1Of;
    void FactsBegin()
    {
        _facts1 = new(Hoods.Count); foreach (var h in Hoods) _facts1[h.Id] = new Facts(); var stops = Stops.Select(s => (s.P, r: CircleOf(s.Kind))).ToArray();
        int many = _facts1Of = Everybody(); var all = _all; if (_lives.Length < many) { _rides = new bool[all.Length]; _lives = new int[all.Length]; } var rides = _rides; var lives = _lives; var hoods = Hoods; Fast.InParts(many, (_, from, to) => { for (int k = from; k < to; k++) { var b = all[k]; rides[k] = false; var hood = b.Base ? null : HoodOf(b); lives[k] = hood != null && (uint)hood.Index < (uint)hoods.Count && hoods[hood.Index] == hood ? hood.Index : -1; if (b.Civic != null || b.Edge == null || b.State != BuildState.Active) continue; if (b.Edge.Bus) { rides[k] = true; continue; } var at = b.Center; foreach (var (p, r) in stops) if (p.DistanceSquaredTo(at) < r * r) { rides[k] = true; break; } } });
    }
    void FactsOfHoods()
    {
        if (_facts1 == null) return; if (Buildings.Count != _facts1Of || _facts1.Count != Hoods.Count) FactsBegin(); /* something was built in between */ int many = Everybody(); var all = _all; var rides = _rides; var lives = _lives;
        // Every neighborhood adds up its own buildings, all of them side by side.
        var inHood = new List<int>[Hoods.Count]; for (int i = 0; i < inHood.Length; i++) inHood[i] = new(); for (int k = 0; k < many; k++) if (lives[k] >= 0 && lives[k] < inHood.Length) inHood[lives[k]].Add(k);
        Parallel.For(0, inHood.Length, at => { var h = Hoods[at]; h.Homes = 0; h.Buildings = 0; if (!_facts1.TryGetValue(h.Id, out var f)) return; foreach (int nr in inHood[at])
        {
            var b = all[nr]; if (b.State == BuildState.Abandoned) { f.Empty++; continue; } if (b.State != BuildState.Active) continue; h.Buildings++; if (b.Civic != null) { if (b.Civic.Group != "Parks") f.Hectares += Poly.Area(b.Ground) / 10000; continue; } int i = W.SimIndex(b.Center.X, b.Center.Y); float c = Math.Max(1, b.Count); f.Weight += c; f.Hectares += Poly.Area(b.Ground) / 10000 * 1.35f; if (b.Burnt > 0.02f) f.Burnt++;
            f.Fire += Math.Min(1, CovFire[i]) * c; f.Police += Math.Min(1, CovPolice[i]) * c; f.Health += Math.Min(1, CovHealth[i]) * c; f.Parks += Math.Min(1, CovPark[i]) * c; f.Air += Air[i] * c; f.Noise += Noise[i] * c; f.Crime += Crime[i] * c; f.Land += LandValue[i] * c; if (!b.Powered && !DarkAt(b)) f.Dark += c; if (!b.Watered && b.Spec.Stage > 1) f.Dry += c;
            if (rides[nr]) f.Transit += c; if (b.IsHome) { f.Homes += b.Homes; { float own = CarsPerHome(b); f.Cars += own * b.Homes; f.CarHomes += NoCar(own) * b.Homes; } h.Homes += b.Homes; f.Commute += b.Commute * c; f.Value += (float)(Worth(b) / Math.Max(1, b.Homes)) * b.Homes; f.Rent += (float)RentOf(b) * b.Homes; float k0 = Pupils(b, 0), k1 = Pupils(b, 1); f.Kids0 += k0; f.Kids1 += k1; f.Seated0 += k0 * b.Schooled[0]; f.Seated1 += k1 * b.Schooled[1]; }
        } });
    }
    void FactsEnd()
    {
        if (_facts1 == null) return; if (Hoods.Any(h => !_facts1.ContainsKey(h.Id))) { FactsBegin(); FactsOfHoods(); } _factsAt = Day; _factsFor = HoodVersion; _facts = _facts1; _facts1 = null;
        Parallel.ForEach(Hoods, h =>
        {
            var f = _facts[h.Id]; float len = 0, jam = 0, jw = 0, way = 0; RoadEdge choke = null;
            // The roads people here really take, wherever they lie: time lost in traffic on their trips against the same trips on empty roads.
            if (Traffic.HoodLate != null && Traffic.FlowCar != null && Traffic.HoodAt.TryGetValue(h.Id, out int me))
            {
                int nh = Traffic.HoodAt.Count; float late = 0, empty = 0; var cost = new Dictionary<int, float>(); for (int j = 0; j <= nh; j++) { int q = me * (nh + 1) + j; float n = j == nh ? h.Away * 2 : j == me ? 0 : Traffic.FlowCar[me * nh + j]; if (n <= 0 || Traffic.HoodChoke[q] < 0) continue; late += n * Traffic.HoodLate[q]; empty += n * (Traffic.HoodEmpty[q] + 60); cost[Traffic.HoodChoke[q]] = cost.GetValueOrDefault(Traffic.HoodChoke[q]) + n * Traffic.HoodLate[q]; }
                f.Late = empty > 0 ? late / empty : 0; way = Math.Clamp((f.Late - 1f) / 1.6f, 0, 1); if (cost.Count > 0) choke = Net.Edges.GetValueOrDefault(cost.MaxBy(x => x.Value).Key);
            }
            foreach (var e in h.Edges)
            {
                if (e.T.IsPath) continue; len += e.Length; f.Wear += e.Wear * e.Length; f.Bays += KerbBays(e); float act = _along.GetValueOrDefault(e.Id).Act, lack = ParkLack(e); f.Lack += lack * act; f.LackCars += act; if (lack > 0.05f && (f.WorstPark == null || lack * act > ParkLack(f.WorstPark) * _along.GetValueOrDefault(f.WorstPark.Id).Act)) f.WorstPark = e; if (f.WorstRoad == null || e.Wear * e.TotalCars > f.WorstRoad.Wear * f.WorstRoad.TotalCars) f.WorstRoad = e;
                for (int w = 0; w < (e.T.OneWay ? 1 : 2); w++) { float full = Math.Max(e.Plan.Fill[w], e.Blocked[w] * 1.4f), cars = e.Cars[w] + 1; jam += Math.Clamp((full - 0.75f) / 0.6f, 0, 1) * cars; jw += cars; if (f.WorstJam == null || full * cars > Math.Max(f.WorstJam.Plan.Fill[0], f.WorstJam.Plan.Fill[1]) * (f.WorstJam.TotalCars + 1)) f.WorstJam = e; }
            }
            f.Wear /= Math.Max(1, len); f.Jam = jw > 60 ? jam / jw : 0; if (way * 0.9f > f.Jam && choke != null) { f.Jam = way * 0.9f; f.WorstJam = choke; } f.Lack = f.LackCars > 20 ? f.Lack / f.LackCars : 0; float t = Math.Max(1, f.Weight), p = Math.Max(1, h.People); f.Fire /= t; f.Police /= t; f.Health /= t; f.Parks /= t; f.Air /= t; f.Noise /= t; f.Crime /= t; f.Land /= t; f.Dark /= t; f.Dry /= t; f.Transit /= t; f.Commute /= p; if (f.Homes > 0) { f.Value /= f.Homes; f.Rent /= f.Homes; h.CarsAHome = f.Cars / f.Homes; h.WithoutCar = f.CarHomes / f.Homes; } foreach (var st in Stops) if (st.Road?.Hood == h || st.P.DistanceTo(h.Center) < ReachOf(st.Kind) * 0.7f + h.Span * 0.3f) { float c = CrowdAt(st); if (c > f.Crowd) { f.Crowd = c; f.WorstStop = st; } }
        });
        Parallel.ForEach(Hoods, h => { var f = _facts[h.Id]; float whole = 0, none = 0, most = 0; foreach (var o in Hoods) if (o != h && Flow(h, o) is > 0 and var n) { float x = n * _facts[o.Id].Lack; whole += n; none += x; if (x > most) { most = x; f.Scarce = o; } } f.There = whole > 1 ? none / whole : 0; });
        Bottlenecks();
    }
    /// <summary>
    /// One jam slows trips from many neighborhoods, far away ones too. It is told once, where it is: in the neighborhood the road belongs to, or the nearest one for a highway. What slow trips cost each of the others
    /// stays theirs (Need), only the warning does not repeat itself over half of the city.
    /// </summary>
    void Bottlenecks()
    {
        const int T = (int)NeedKind.Traffic; var real = Hoods.Where(h => h.People + h.Jobs >= 20 && _facts.ContainsKey(h.Id)).ToList(); var by = new Dictionary<(Hood, RoadEdge), (int n, float all, float worst)>();
        foreach (var h in real)
        {
            var e = _facts[h.Id].WorstJam; float s = h.Need[T]; if (e == null || s <= HideNeed) continue; var at = e.Hood != null && real.Contains(e.Hood) ? e.Hood : real.MinBy(o => o.Center.DistanceSquaredTo(e.C.At(e.Length / 2)));
            var x = by.GetValueOrDefault((at, e)); by[(at, e)] = (x.n + 1, x.all + s * (h.People + h.Jobs), Math.Max(x.worst, s));
        }
        foreach (var g in by.GroupBy(x => x.Key.Item1)) { var f = _facts[g.Key.Id]; var most = g.MaxBy(x => x.Value.all); f.Held = most.Key.Item2; f.HeldWay = !f.Held.T.OneWay && Lost(f.Held, 1) > Lost(f.Held, 0) ? 1 : 0; f.Slows = most.Value.n; f.Strength = g.Max(x => x.Value.worst); }
    }
    /// <summary>How far people walk to a stop of each kind: further the more it is worth it.</summary>
    /// <summary>Metres a second people walk, and how far from a stop somebody can live and still walk to it: a straight line, since streets make the walk about a quarter longer.</summary>
    public const float OnFoot = 1.35f, Winding = 1.25f; public static float CircleOf(TransitKind k) => ReachOf(k) / Winding;
    public static float ReachOf(TransitKind k) => k switch { TransitKind.Train => 1500, TransitKind.Subway => 1000, TransitKind.Streetcar => 600, _ => 400 };

    /// <summary>Brings every need up to date. They change over a week or two, so an icon never blinks.</summary>
    void HoodNeeds() { Measure(); FeelNeeds(); }
    void FeelNeeds()
    {
        if (_factsFor != HoodVersion) Measure(); int pop = Population; foreach (var h in Hoods)
        {
            var f = _facts[h.Id]; h.Rides += (f.Transit - h.Rides) * 0.06f; float size = Math.Clamp((f.Weight - 60) / 240, 0, 1), homes = Math.Clamp((h.People - 50) / 200, 0, 1); void Set(NeedKind k, float v) { v = Math.Clamp(v, 0, 1); int i = (int)k; h.Need[i] += (v - h.Need[i]) * 0.35f; h.Seen[i] = h.Seen[i] > 0 ? h.Need[i] > HideNeed ? 1 : 0 : h.Need[i] > ShowNeed ? 1 : 0; }
            Set(NeedKind.Fire, pop < 400 ? 0 : size * (1 - f.Fire / 0.22f)); Set(NeedKind.Police, size * (f.Crime - 0.20f) / 0.35f); Set(NeedKind.Health, pop < 900 ? 0 : homes * (1 - f.Health / 0.25f) * 0.9f); Set(NeedKind.School, pop < 500 || f.Kids0 < 12 ? 0 : (0.72f - f.Seated0 / f.Kids0) / 0.55f); Set(NeedKind.HighSchool, pop < 2500 || f.Kids1 < 12 ? 0 : (0.55f - f.Seated1 / f.Kids1) / 0.55f); Set(NeedKind.Parks, pop < 600 ? 0 : homes * (1 - f.Parks / 0.16f) * 0.7f);
            Set(NeedKind.Parking, size * (f.Lack - 0.04f) / 0.32f * (1 - 0.5f * f.Transit)); /* where a stop is near, some leave the car at home */ Set(NeedKind.Transit, pop < 4000 ? 0 : Math.Clamp((f.Dense - 75) / 90, 0, 1) * (1 - f.Transit / 0.55f) * Math.Clamp((Math.Max(f.Lack, f.There) - 0.05f) / 0.05f, 0, 1)); /* as long as every car finds a place, nobody misses the bus */ Set(NeedKind.Traffic, f.Jam * 1.15f); { ref float seen = ref h.Seen[(int)NeedKind.Traffic]; seen = f.Strength > (h.Jammed ? HideNeed : ShowNeed) ? f.Strength : 0; h.Jammed = seen > 0; } Set(NeedKind.Roads, (f.Wear - 0.38f) / 0.40f); Set(NeedKind.Power, f.Weight < 20 ? 0 : f.Dark * 2.2f); Set(NeedKind.Water, f.Weight < 60 ? 0 : f.Dry * 1.8f); Set(NeedKind.Garbage, GarbageLoad < 0.12f ? 0 : size * GarbageLoad * 2.2f); Set(NeedKind.Jobs, h.Labour < 60 ? 0 : (h.Unemployed / h.Labour - 0.09f) / 0.16f); Set(NeedKind.Air, homes * (f.Air - 0.60f) / 0.3f); Set(NeedKind.Crowded, h.Riding < 0.02f ? 0 : (f.Crowd - 0.85f) / 0.55f);
        }
    }
    public IEnumerable<NeedKind> NeedsShown(Hood h) { for (int i = 0; i < (int)NeedKind.Count; i++) if (h.Seen[i] > 0 && (i != (int)NeedKind.Traffic || FactsOf(h).Held != null)) yield return (NeedKind)i; }
    /// <summary>How bad a need is, 0 to 1, for its color and its place in a list. For a jam it is how badly it slows whoever suffers most from it, wherever they live.</summary>
    public float NeedOf(Hood h, NeedKind k) => k == NeedKind.Traffic && FactsOf(h) is { Held: not null } f ? f.Strength : h.Need[(int)k];

    // ------------------------------------------------------------ what it costs

    /// <summary>The tallest anyone will build here, 1 to 8, and what holds them back.</summary>
    public int Ceiling(Hood h, out string why)
    {
        why = null; if (h == null || Boost) return 8; float cap = 8.99f; string w = null; void Cap(float c, string s) { if (c < cap) { cap = c; w = s; } } if (h.Need[(int)NeedKind.Parking] > 0.2f) Cap(8.4f - 5f * h.Need[(int)NeedKind.Parking], "there is nowhere left to park"); if (h.Need[(int)NeedKind.Transit] > 0.3f) Cap(7.6f - 2.6f * h.Need[(int)NeedKind.Transit], "nothing but cars gets people here"); if (h.Need[(int)NeedKind.Fire] > 0.45f) Cap(7.2f - 3.4f * h.Need[(int)NeedKind.Fire], "no fire crew can reach it"); if (h.Need[(int)NeedKind.Traffic] > 0.45f) Cap(7.4f - 2.8f * h.Need[(int)NeedKind.Traffic], "trips by car from here take too long"); int c = Math.Clamp((int)cap, 3, 8); if (c < 8) why = w; return c;
    }
    /// <summary>A city saved before version 8: a missing school or doctor drives nobody away there.</summary>
    public bool OldCare;
    /// <summary>How much families mind a neighborhood without a school or a doctor: a small town is forgiven until 2,000 people, from 3,500 on it counts in full.</summary>
    public float Minds => OldCare ? 0 : Math.Clamp((Population - 2000) / 1500f, 0, 1);
    /// <summary>What the needs of a neighborhood take off the appeal of a spot in it.</summary>
    static float Drawback(Dev d, float lack, float fire, float dark)
    {
        return d <= Dev.R3 ? 0.10f * lack + 0.05f * fire + 0.04f * dark : d <= Dev.CO3 ? 0.26f * lack + 0.08f * fire + 0.04f * dark : 0.10f * lack + 0.10f * fire;
    }

    /// <summary>What a need means here, in numbers, what it does and what helps.</summary>
    public (string what, string cost, string help) NeedText(Hood h, NeedKind k)
    {
        var f = FactsOf(h); string cap = Ceiling(h, out string why) < 8 && why != null ? $" Nobody builds more than about {Ceiling(h, out _) switch { <= 2 => "two or three", 3 => "three or four", 4 => "five or six", 5 => "eight", 6 => "a dozen", _ => "twenty" }} floors here, because {why}." : ""; string At(RoadEdge e) => e?.Name ?? "its streets"; string P(float x) => $"{Math.Clamp(x, 0, 1) * 100:0}%";
        return k switch
        {
            NeedKind.Fire => ($"Fire crews cover {P(f.Fire)} of it. A fire here burns until the building is gone, and jumps to the next one.", "Insurance is dear, so people and businesses are slower to come." + cap, $"A fire station within about {Units.Len(CivicDef.Of(Look.FireStation).Radius * 0.75f)}, with a road that isn\u2019t jammed."),
            NeedKind.Police => ($"Crime is at {f.Crime * 100:0} of 100. Police cover {P(f.Police)} of it.", "Homes lose value and wealthier people move away first.", $"A police station within about {Units.Len(CivicDef.Of(Look.PoliceStation).Radius * 0.75f)}. Jobs and schools help more slowly, and for longer."),
            NeedKind.Health => ($"Clinics and hospitals cover {P(f.Health)} of it.", "People are sick more often and don\u2019t live as long, and homes stop improving." + (OldCare ? "" : " Past 2,000 people, families start to leave."), "A clinic in the neighborhood, or a hospital near by."),
            NeedKind.School => ($"{f.Kids0 - f.Seated0:N0} of {f.Kids0:N0} younger children have no place at school.", "They grow up without the schooling most jobs ask for. It shows years later, as unemployment." + (OldCare ? "" : " Past 2,000 people, families start to leave."), $"An elementary school within about {Units.Len(CivicDef.Of(Look.ElementarySchool).Radius)}, or more money for the full one."),
            NeedKind.HighSchool => ($"{f.Kids1 - f.Seated1:N0} of {f.Kids1:N0} teenagers have no place at high school.", "Without a diploma most offices and factories won\u2019t take them.", $"A high school within about {Units.Len(CivicDef.Of(Look.HighSchool).Radius)}."),
            NeedKind.Parks => ("There is hardly any green within a walk.", "Land value stays low and families with money look elsewhere.", "Pocket parks and playgrounds are cheap and reach the nearest blocks. A city park reaches much further."),
            NeedKind.Parking => ($"{P(f.Lack)} of the drivers who stop here find no place, mostly around {At(f.WorstPark)}. There are {f.Bays:N0} places in the street here, and drivers also try streets, lots and garages in the neighborhoods around, up to {Units.Len(ParkFar)} away.", "They circle and slow everyone down, then give up: shops lose customers and homes lose appeal." + cap, "A parking lot or garage within a short walk, even across the border in the next neighborhood. Angled parking streets and transit help too."),
            NeedKind.Traffic when f.Held != null => ($"{Spot(f.Held, f.HeldWay)} can\u2019t take all the traffic. {(f.Slows > 1 ? $"Trips by car from {f.Slows} neighborhoods lose most of their time there." : "Trips by car from one neighborhood lose most of their time there.")}", "Trips take longer, so jobs and shops drift out of reach, and fire engines get stuck." + cap, "Turn lanes, an extra lane, another way round, or a line that takes cars off the road."),
            NeedKind.Traffic => (Math.Max(f.WorstJam?.Plan.Fill[0] ?? 0, f.WorstJam?.Plan.Fill[1] ?? 0) is var over && (over < 1.05f || f.Late > 1.5f) ? $"Trips by car take {1 + f.Late:0.0} times as long as on empty roads. Most of that is lost on {At(f.WorstJam)}." : $"The worst spot is {At(f.WorstJam)}, {over:0.0} times as much as it can take.", "Trips take longer, so jobs and shops drift out of reach, and fire engines get stuck." + cap, "Turn lanes, an extra lane, another way round, or a line that takes cars off the road."),
            NeedKind.Transit => ($"{f.Weight:N0} people and jobs on {(Units.Metric ? $"{f.Hectares:0} hectares" : $"{f.Hectares * 2.471f:0} acres")}, and only {P(f.Transit)} can walk to a stop. {(f.Lack >= f.There || f.Scarce == null ? $"{P(f.Lack)} of the drivers who stop here find no place to park." : $"{P(f.There)} of the drivers from here find no place to park where they go, most of them in {f.Scarce.Name}.")}", "Everyone has to bring a car, and there are not enough places for them." + cap, "A bus line, a streetcar or a station. A big station on the edge serves both sides. More places to park help too."),
            NeedKind.Roads => ($"The streets are {P(f.Wear)} worn. {At(f.WorstRoad)} is the worst.", "Driving is slower, there are more crashes, homes along them are less wanted, and putting it off makes the bill grow.", "Money window: repair the worst streets now, and keep the roads budget at 100%."),
            NeedKind.Power => ($"{P(f.Dark)} of it is without power.", "People are unhappy and start to leave.", "Another power plant, or a road that joins this part to one."),
            NeedKind.Water => ($"{P(f.Dry)} of it has no running water.", "Nothing bigger than a house can be built.", "Another pump or water tower."),
            NeedKind.Garbage => ($"{P(GarbageLoad)} of the garbage isn\u2019t picked up.", "It smells, drags land value down and makes everyone less content.", "Another landfill or a waste-to-energy plant."),
            NeedKind.Jobs => ($"{h.Unemployed:N0} of {h.Labour:N0} workers can\u2019t find a job they can reach.", "Crime goes up, rents and shops go down, and people leave.", h.Jobless[0] > h.Jobless[1] ? "Workplaces for people without a diploma close by: shops and light industry. Or a faster way to where the jobs are." : "Offices and high tech close by, or a faster way to where the jobs are."),
            NeedKind.Crowded => ($"{(f.WorstStop != null && f.WorstStop.Line < Lines.Count ? Lines[f.WorstStop.Line].Name : "A line")} leaves {f.WorstStop?.Name ?? "here"} with {f.Crowd * 100:0}% of its places taken in the rush.{(f.Crowd > 1 ? " Some people can\u2019t get on and wait for the next one, or the one after." : "")}", "Waiting longer and standing all the way sends people back to their cars, if they have one. Those who don\u2019t have one lose time every day.", "More vehicles on the line, a second line, a bus lane so the same buses come round faster, or a streetcar or train that holds more."),
            _ => ($"The air is at {f.Air * 100:0} of 100 for pollution.", "People get sick, and homes lose value.", "Move trucks and heavy traffic away from homes, and keep industry and power plants downwind.")
        };
    }

    // ------------------------------------------------------------ crashes

    public event Action<RoadEdge> Crashed; /// <summary>Crashes in the last twelve months.</summary>
    public float CrashesYear;
    /// <summary>Worn, crowded roads have crashes, and each one blocks a lane until it is cleared.</summary>
    void Crashes(float hours)
    {
        if (Guided) return; foreach (var e in _crashed.ToArray()) if ((e.Crash -= hours) <= 0 || !Net.Edges.ContainsKey(e.Id)) { e.Crash = 0; _crashed.Remove(e); } CrashesYear *= MathF.Exp(-hours / (24 * 12)); if ((_crashIn -= hours) > 0) return; _crashIn = 2; float all = 0; foreach (var e in Net.Edges.Values) if (!e.T.IsPath) all += Odds(e); double chance = all * TroubleScale; if (_rng.NextDouble() > Math.Min(0.5, chance)) return; double u = _rng.NextDouble() * all; foreach (var e in Net.Edges.Values) if (!e.T.IsPath && (u -= Odds(e)) <= 0) { if (e.Crash > 0 || e.Length < 40) return; e.Crash = 1.5f + 2.5f * (float)_rng.NextDouble(); _crashed.Add(e); CrashesYear++; Crashed?.Invoke(e); if (e.TotalCars > 6000 && !BigCity) Tell("crash", $"A crash on {e.Name} blocks a lane.{(e.Wear > 0.5f ? " The road surface there is worn out." : "")}", 2, e.Pos(e.Length / 2), 240); return; }
        static float Odds(RoadEdge e) => e.Closed ? 0 : e.TotalCars * e.Length * 1.1e-9f * (1 + 5 * e.Wear * e.Wear) * (1 + 0.8f * Math.Min(1.5f, Math.Max(e.Fill[0], e.Fill[1])));
    }
    readonly List<RoadEdge> _crashed = new(); float _crashIn = 6; public IReadOnlyList<RoadEdge> CrashedNow => _crashed;
}
