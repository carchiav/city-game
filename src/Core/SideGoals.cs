using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace CityGame;

/// <summary>A side goal as it is written down once: when it is offered, what it measures, and the words that explain it.</summary>
public sealed class SideGoal
{
    public string Title, From, Ask, Measure, Counts, Why; /* Ask: {0} is the number to reach, {1} the number now */ public string[] Ways; public int People, Months, Hold = 1; public double Grant; public float Base; public bool High = true, Cheap;
    public Func<City, float> Now; public Func<City, float, float> Need; public Func<City, float, bool> Fits; public Func<float, string> Show;
}
/// <summary>A side goal the city has said yes to.</summary>
public sealed class SideRun { public int K, Good; public double Day, Grant, Paid; public float Start, Need, Now; public SideGoal G => City.SideGoals[K]; public bool There => G.High ? Now >= Need : Now <= Need; }

/// <summary>
/// Side goals: offers beside the chapters of the money story, each a grant for something the city could do better. A third is paid
/// at once, the rest when it is reached; whoever misses the date pays that third back. Only the host decides, guests answer the letter.
/// </summary>
public sealed partial class City
{
    public const int SideOpen = 0, SideWon = 1, SideMissed = 2, SideNo = 3; const double SideAgain = 3652; public double NextSide = 150; public readonly List<SideRun> Aims = new(); /// <summary>Everything ever offered: which, on what day, and how it ended.</summary>
    public readonly List<(int K, double Day, int How)> SideLog = new(); double _sideLook = -1; public int SideMost => Population >= 10000 ? 2 : 1;

    static string Pct(float v) => $"{v * 100:0}%"; static string Whole(float v) => $"{v:N0}";
    IEnumerable<Building> Lived => Buildings.Values.Where(b => b.IsHome && b.State == BuildState.Active);
    /// <summary>Homes where a map on the 16 m grid says yes, as a number.</summary>
    public float HomesWhere(Func<int, bool> yes) { double n = 0; foreach (var b in Lived) if (yes(W.SimIndex(b.Center.X, b.Center.Y))) n += b.Homes; return (float)n; }
    public float HomesAll { get { double n = 0; foreach (var b in Lived) n += b.Homes; return (float)n; } }
    float ShareWhere(Func<int, bool> yes) => HomesWhere(yes) / Math.Max(1, HomesAll);
    /// <summary>From here on a spot counts as covered, near a park, in bad air or loud. The first two are where neighborhoods stop asking for the service.</summary>
    public const float SideCover = 0.25f, SidePark = 0.16f, SideAir = 0.35f, SideLoud = 0.35f;
    public float EmptyHomes { get { double n = 0, e = 0; foreach (var b in Lived) { n += b.Homes; e += b.Homes * (1 - Math.Clamp(b.Occupancy, 0, 1)); } return n < 1 ? 0 : (float)(e / n); } }
    /// <summary>Shop floors that are in use, as a share of all there are. Empty and abandoned shops count as closed.</summary>
    public float ShopsOpen(out float all) { double n = 0, o = 0; foreach (var b in Buildings.Values) if (b.Civic == null && b.Dev is Dev.CS1 or Dev.CS2 or Dev.CS3 && b.State is BuildState.Active or BuildState.Abandoned && b.IsJob) { n += b.Capacity; if (b.State == BuildState.Active) o += b.Capacity * Math.Clamp(b.Occupancy, 0, 1); } all = (float)n; return n < 1 ? 1 : (float)(o / n); }
    /// <summary>How full vehicles are in the busiest hour, on average over all stops.</summary>
    public float FullAvg { get { float s = 0; int n = 0; foreach (var l in Lines) if (l.Vehicles > 0) foreach (var x in l.Stops) { s += Math.Min(1, CrowdAt(x)); n++; } return n == 0 ? 0 : s / n; } }
    /// <summary>Hours that all drivers together lose each day in the worst queue of the city, and where it begins.</summary>
    public (float hours, RoadEdge e, int way) WorstQueue()
    {
        var by = new Dictionary<(RoadEdge, int), double>(); foreach (var e in Net.Edges.Values) if (!e.T.IsPath && !e.T.IsRail) for (int w = 0; w < (e.T.OneWay ? 1 : 2); w++) { double v = Lost(e, w); if (v <= 0) continue; var f = QueueFront(e, w); by[f] = by.GetValueOrDefault(f) + v; }
        if (by.Count == 0) return (0, null, 0); var m = by.MaxBy(x => x.Value); return (Junctions.Daily((float)(m.Value / 3600)), m.Key.Item1, m.Key.Item2);
    }

    public static readonly SideGoal[] SideGoals =
    {
        new() { Title = "First riders", From = Marsh, People = 800, Months = 12, Grant = 1.5e6, Base = 800, Now = c => c.RailRiders + c.BusRidersAll, Need = (c, v) => 300, Fits = (c, v) => c.MyLines.Count == 0, Show = Whole, Measure = "Riders a day",
            Ask = "Not everybody here has a car. The state helps towns that start their first line. It wants to see {0} riders a day.", Counts = "Everybody who gets on a bus, streetcar, subway or train on a normal day. It is the number at the top of the list of lines.", Why = "People without a car can take a job at the other end of town. Shops along the line get more customers.",
            Ways = new[] { "Build a bus depot, then draw one line: along the homes, past the shops and the jobs, and back.", "Let a bus come every ten minutes. People don't wait half an hour.", "If few get on, look where people travel and move the line there." } },
        new() { Title = "Half full", From = Ines, People = 6000, Months = 12, Hold = 3, Grant = 2.5e6, Base = 6000, Now = c => c.FullAvg, Need = (c, v) => 0.45f, Fits = (c, v) => v < 0.38f && c.Lines.Any(l => l.Vehicles > 0), Show = Pct, Measure = "How full vehicles are in rush hour",
            Ask = "We pay for a lot of empty seats. Get vehicles to {0} full in rush hour, three months in a row. Now it is {1}.", Counts = "How full vehicles are when they leave a stop in the busiest hour, on average over all stops of all lines.", Why = "A half full bus costs the same as an empty one, but the fares pay for more of it.",
            Ways = new[] { "Take vehicles off lines that are nearly empty, or close those lines.", "Lead lines past more homes and jobs, so that more people live near a stop.", "Zone denser homes around the stops that are there." } },
        new() { Title = "Leave the car at home", From = Marsh, People = 10000, Months = 24, Grant = 8e6, Base = 10000, Now = c => c.Traffic.BusShare + c.Traffic.RailShare, Need = (c, v) => v + 0.05f, Fits = (c, v) => v < 0.5f, Show = v => $"{v * 100:0.0}%", Measure = "Trips by transit",
            Ask = "Of all trips in the city, {1} are by bus or train. Get that to {0} and the state pays for a good part of it.", Counts = "All trips people make in a day, and how many of them are by bus, streetcar, subway or train.", Why = "Every full bus is forty cars less in front of the lights. The streets last longer, too.",
            Ways = new[] { "Draw lines between the neighborhoods with the most trips between them.", "Give buses their own lane where they stand in the jam with everybody else.", "Join the busiest places by subway or train, which are never stuck." } },
        new() { Title = "Home by six", From = Marsh, People = 1500, Months = 18, Grant = 4e6, Base = 3000, High = false, Now = c => c.AvgCommute, Need = (c, v) => v - 2, Fits = (c, v) => v > 16, Show = v => $"{v:0.0} min", Measure = "Average trip to work",
            Ask = "People need {1} to get to work, and as long to get home. Bring that down to {0}.", Counts = "The time from door to door on the way to work, for everybody who works. Waiting in traffic, waiting for the bus and looking for parking are all in it.", Why = "Long trips keep new people away. Two minutes less for everybody is a lot of time.",
            Ways = new[] { "Zone jobs near homes, and homes near jobs, so that nobody has to cross the city.", "Clear the junction where the most time is lost.", "Build a second way to where the jobs are." } },
        new() { Title = "Unjam it", From = Varga, People = 1500, Months = 10, Hold = 2, Grant = 3e6, Base = 3000, High = false, Now = c => c.WorstQueue().hours, Need = (c, v) => v * 0.5f, Fits = (c, v) => v >= 60, Show = v => $"{v:N0} hours a day", Measure = "Time lost in the worst queue",
            Ask = "Our trucks stand in the same queue every day, with everybody else. All drivers together lose {1} there. Cut that in half, to {0}, for two months.", Counts = "The hours all drivers together lose each day in the worst queue of the city. If another queue becomes the worst one, that one counts.", Why = "One full junction holds up the streets behind it as well. Clear it and they all move.",
            Ways = new[] { "Open the traffic map and look for the junction with the highest number.", "Give it a turn lane, lights or a roundabout.", "Build a second road around it." } },
        new() { Title = "Fewer crashes", From = Pike, People = 3000, Months = 12, Grant = 2e6, Base = 3000, High = false, Now = c => c.CrashesYear, Need = (c, v) => MathF.Floor(v * 0.75f), Fits = (c, v) => v >= 6, Show = v => $"{v:0} a year", Measure = "Crashes in a year",
            Ask = "We count crashes in every city we lend to. You had {1}. Bring that down to {0}.", Counts = "Crashes in about the last twelve months. Older ones slowly drop out of the count.", Why = "Each crash shuts a lane for hours. Somebody is hurt in many of them.",
            Ways = new[] { "Mend the streets. Worn roads have far more crashes.", "Take traffic off the busiest junctions. Lights and roundabouts help.", "Fewer cars also means fewer crashes: buses and short trips count." } },
        new() { Title = "Green within reach", From = Marsh, People = 1000, Months = 14, Grant = 1.5e6, Base = 1000, Now = c => c.ShareWhere(i => c.CovPark[i] >= SidePark), Need = (c, v) => 0.8f, Fits = (c, v) => v < 0.7f, Show = Pct, Measure = "Homes near a park",
            Ask = "Only {1} of our homes have a park near by. Children play on the street. Get it to {0}.", Counts = "Homes that a park, a playground or a square reaches. The parks map shows how far each one goes.", Why = "Land beside a park is worth more, people are more content, and better houses are built there.",
            Ways = new[] { "Open the parks map and look for homes without color.", "Several small parks reach more homes than one big one, and cost less each month.", "Put a playground on a corner between blocks." } },
        new() { Title = "Clean air at home", From = Marsh, People = 1500, Months = 24, Grant = 4e6, Base = 3000, High = false, Now = c => c.HomesWhere(i => c.Air[i] >= SideAir), Need = (c, v) => MathF.Floor(v * 0.5f), Fits = (c, v) => v >= 150, Show = v => $"{v:N0} homes", Measure = "Homes in bad air",
            Ask = "{1} stand in bad air. I want that cut in half, to {0}.", Counts = "Homes where the air pollution is 35 of 100 or more. Click a building to read the number there.", Why = "People in bad air are sick more often and die earlier. The land there is worth less.",
            Ways = new[] { "Find out where it comes from: the air map is darkest at the source.", "Replace a coal or gas plant with wind or sun, or build the new one far from homes.", "Don't zone homes next to industry, and keep trucks out of the streets where people live." } },
        new() { Title = "Quiet nights", From = Marsh, People = 1500, Months = 18, Grant = 3e6, Base = 3000, High = false, Now = c => c.HomesWhere(i => c.Noise[i] >= SideLoud), Need = (c, v) => MathF.Floor(v * 2 / 3), Fits = (c, v) => v >= 150, Show = v => $"{v:N0} homes", Measure = "Homes on loud streets",
            Ask = "{1} stand on streets where nobody sleeps with the window open. Make it {0} or fewer.", Counts = "Homes where the noise is 35 of 100 or more. Click a building to read the number there.", Why = "Quiet streets draw people who pay more for their homes, and so more property tax.",
            Ways = new[] { "Lead through traffic around the neighborhoods, on a road of its own.", "Zone shops and offices along the loud roads, and homes behind them.", "Less traffic is less noise: buses and trains take cars off the street." } },
        new() { Title = "Ten minutes to a fire", From = Pike, People = 2000, Months = 12, Grant = 2.5e6, Base = 2000, Now = c => c.ShareWhere(i => c.CovFire[i] >= SideCover && c.CovPolice[i] >= SideCover), Need = (c, v) => 0.9f, Fits = (c, v) => v < 0.8f, Show = Pct, Measure = "Homes covered by fire and police",
            Ask = "Fire crews and police reach {1} of your homes in time. Our insurers want {0}.", Counts = "Homes that lie within reach of a fire station and also of a police station. One of the two is not enough.", Why = "Where a crew comes in time a fire stays in one house. Where police are near there is less crime.",
            Ways = new[] { "Open the fire map, then the crime map, and look for homes without cover.", "Put new stations on a road with room, near the middle of what they serve.", "Give the stations their full money. With less they cover less." } },
        new() { Title = "Roofs first", From = Marsh, People = 600, Months = 14, Grant = 3e6, Base = 3000, Cheap = true, Now = c => c.HomesAll, Need = (c, v) => v + MathF.Ceiling(Math.Max(400, v * 0.08f)), Fits = (c, v) => v >= 200 && c.EmptyHomes < 0.03f, Show = v => $"{v:N0} homes", Measure = "Homes in the city",
            Ask = "There is no empty home left in this city, and people sleep in their cars. We have {1}. Make it {0}.", Counts = "Homes that are finished, with people in them or not. Those under construction don't count yet.", Why = "When every home is taken rents climb and new workers stay away.",
            Ways = new[] { "Zone more homes. Zoning costs little, and the builders pay for the houses.", "Change low density to middle density near shops and stops.", "Make sure there is power, water and work, or nobody builds." } },
        new() { Title = "Beds and nurses", From = Marsh, People = 4000, Months = 14, Grant = 3e6, Base = 4000, Now = c => c.ShareWhere(i => c.CovHealth[i] >= SideCover), Need = (c, v) => 0.85f, Fits = (c, v) => v < 0.75f, Show = Pct, Measure = "Homes with health care near by",
            Ask = "Only {1} of our homes have a doctor within reach. It should be {0}.", Counts = "Homes that a clinic or a hospital reaches. The health map shows how far each one goes.", Why = "People stay healthy, live longer, and their homes get better over time.",
            Ways = new[] { "Open the health map and look for homes without cover.", "A clinic is quick and cheap for one neighborhood.", "A hospital reaches much further, but costs more every month." } },
        new() { Title = "Off to college", From = Ines, People = 8000, Months = 24, Grant = 5e6, Base = 8000, Now = c => c.EnrollmentRate(2), Need = (c, v) => 0.4f, Fits = (c, v) => v < 0.32f, Show = Pct, Measure = "Young people in college",
            Ask = "{1} of the young people here go to college. With {0} the offices would stop looking elsewhere.", Counts = "People of college age who are enrolled, out of all of that age. It is in the table of schools in the window People and work.", Why = "Offices pay the best wages, and they need people with a degree.",
            Ways = new[] { "Build a college, or a second one.", "Only who finished high school can go on: look whether there are places for all.", "Put it where many young people live, or at a stop they can reach." } },
        new() { Title = "Main street", From = Varga, People = 2500, Months = 12, Hold = 3, Grant = 2e6, Base = 2500, Cheap = true, Now = c => c.ShopsOpen(out _), Need = (c, v) => 0.95f, Fits = (c, v) => { c.ShopsOpen(out float all); return v is > 0.7f and < 0.9f && all >= 100; }, Show = Pct, Measure = "Shop space in use",
            Ask = "Too many dark windows. Only {1} of the shop space is in use. Get it to {0} for three months and more shops will follow.", Counts = "The room in all shops, and how much of it is really in use. Empty and closed shops lower it.", Why = "Shops pay property tax and sales tax. Empty ones pay almost nothing.",
            Ways = new[] { "Stop zoning new shops for a while, and take shop zoning off empty plots.", "Zone homes near the shops, so that customers live around the corner.", "Lower the tax for shops a little until they have filled." } },
    };

    public int SideLeft(SideRun r) => Math.Max(0, r.G.Months - (int)((Day - r.Day) / 30.4));
    /// <summary>What the grant is for a city of this size: the root of how much bigger it is than the smallest that gets the offer, at most four times.</summary>
    public double SideGrant(int k) { var g = SideGoals[k]; return Math.Round(g.Grant * Prices * Math.Clamp(Math.Sqrt(Population / (double)g.Base), 1, 4) / 1e5) * 1e5; }
    public static double SideFirst(double grant) => Math.Round(grant / 3 / 1e4) * 1e4;
    internal bool InSlump => Shock < -0.05f || ChapterNo == 4;
    /// <summary>Which side goals could be offered at this moment.</summary>
    public IEnumerable<int> SideFit() { for (int k = 0; k < SideGoals.Length; k++) { var g = SideGoals[k]; if (Population < g.People || InSlump && !g.Cheap || Aims.Any(r => r.K == k) || SideLog.Any(l => l.K == k && Day - l.Day < SideAgain)) continue; if (g.Fits(this, g.Now(this))) yield return k; } }

    /// <summary>Once a month, on the host only: what is reached, what is missed, and whether there is something new to offer.</summary>
    void SideMonth()
    {
        foreach (var r in Aims.ToArray())
        {
            r.Now = r.G.Now(this); r.Good = r.There ? r.Good + 1 : 0; bool won = r.Good >= r.G.Hold; if (!won && SideLeft(r) > 0) continue; Aims.Remove(r); double rest = won ? r.Grant - r.Paid : -r.Paid; Money += rest;
            int at = SideLog.FindLastIndex(l => l.K == r.K); if (at >= 0) SideLog[at] = (r.K, SideLog[at].Day, won ? SideWon : SideMissed); NextSide = Math.Max(NextSide, Day + 75); Send(FormattableString.Invariant($"side {(won ? "win" : "lose")} {r.K} {r.Grant:0} {Math.Abs(rest):0} {r.Start:R} {r.Now:R} {r.Need:R}"));
        }
        if (Day < NextSide || Aims.Count >= SideMost || Desk.Count > 0) return; var can = SideFit().ToList(); if (can.Count == 0) return; OfferSide(can[(int)(Day * 7 + SideLog.Count * 5) % can.Count]);
    }
    public void OfferSide(int k)
    {
        var g = SideGoals[k]; float now = g.Now(this), need = g.Need(this, now); SideLog.Add((k, Day, SideNo)); NextSide = Day + 90; Send(FormattableString.Invariant($"side offer {k} {SideGrant(k):0} 0 {now:R} {now:R} {need:R}"));
    }
    void TakeSide(int k, double grant, float start, float need)
    {
        if (Aims.Any(r => r.K == k)) return; var x = new SideRun { K = k, Day = Day, Grant = grant, Paid = SideFirst(grant), Start = start, Now = start, Need = need }; Aims.Add(x); Money += x.Paid; int at = SideLog.FindLastIndex(l => l.K == k); if (at >= 0) SideLog[at] = (k, SideLog[at].Day, SideOpen);
    }
    /// <summary>Once a day the numbers that are being worked on are read again, for the windows of everybody.</summary>
    void SideLook() { if (Aims.Count == 0 || Guest || Math.Abs(Day - _sideLook) < 1) return; _sideLook = Day; foreach (var r in Aims) r.Now = r.G.Now(this); }

    /// <summary>The letters about side goals. Everything they say is in their name, so that a saved city and a guest read the same one.</summary>
    Letter SideLetter(string id)
    {
        var p = id.Split(' '); if (p.Length < 8 || !int.TryParse(p[2], out int k) || k < 0 || k >= SideGoals.Length) return null; double D(int i) => double.Parse(p[i], CultureInfo.InvariantCulture); var g = SideGoals[k]; double grant = D(3), sum = D(4), first = SideFirst(grant); float start = (float)D(5), now = (float)D(6), need = (float)D(7);
        var l = new Letter { Id = id, From = g.From, Role = RoleOf(g.From) };
        switch (p[1])
        {
            case "offer":
                l.Title = "An offer: " + g.Title; l.Text = string.Format(g.Ask, g.Show(need), g.Show(start)) + $"\n\nThe grant is {Usd(grant)}. {Usd(first)} comes at once, {Usd(grant - first)} when it is done. You have {g.Months} months. If it is not done by then, the {Usd(first)} goes back, and nothing else happens.\n\n{g.Why}";
                l.Choices.Add(("Yes, we will do it", $"{Usd(first)} now. The Goals window says how to get there", () => TakeSide(k, grant, start, need))); l.Choices.Add(("Not now", "Costs nothing. The next offer comes in about three months", null)); return l;
            case "win": l.Title = "Reached: " + g.Title; l.Text = $"{g.Measure}: {g.Show(start)} when we began, {g.Show(now)} now. The goal was {g.Show(need)}.\n\nThe rest of the grant, {Usd(sum)}, is in the account. That makes {Usd(grant)} in all.\n\n{g.Why}"; l.Choices.Add(("Good", null, null)); return l;
            case "lose": l.Bad = true; l.Title = "Out of time: " + g.Title; l.Text = $"{g.Measure}: {g.Show(start)} when we began, {g.Show(now)} now. The goal was {g.Show(need)}{(g.Hold > 1 ? $", for {g.Hold} months in a row" : "")}.\n\nThe {Usd(sum)} we got in advance has gone back. Nothing else happens, and there will be other offers."; l.Choices.Add(("Understood", null, null)); return l;
        }
        return null;
    }

    // ------------------------------------------------------------ saved and shared

    internal void WriteSide(System.IO.BinaryWriter w) { w.Write((byte)1); w.Write(NextSide); w.Write(Aims.Count); foreach (var r in Aims) { w.Write(r.K); w.Write(r.Good); w.Write(r.Day); w.Write(r.Grant); w.Write(r.Paid); w.Write(r.Start); w.Write(r.Need); w.Write(r.Now); } w.Write(SideLog.Count); foreach (var (k, d, how) in SideLog) { w.Write(k); w.Write(d); w.Write(how); } }
    internal void ReadSide(System.IO.BinaryReader r)
    {
        try { r.ReadByte(); } catch (System.IO.EndOfStreamException) { return; } /* format 14 from before there were side goals ends here */ NextSide = r.ReadDouble(); for (int n = r.ReadInt32(); n > 0; n--) { var x = new SideRun { K = r.ReadInt32(), Good = r.ReadInt32(), Day = r.ReadDouble(), Grant = r.ReadDouble(), Paid = r.ReadDouble(), Start = r.ReadSingle(), Need = r.ReadSingle(), Now = r.ReadSingle() }; if (x.K >= 0 && x.K < SideGoals.Length) Aims.Add(x); }
        for (int n = r.ReadInt32(); n > 0; n--) SideLog.Add((r.ReadInt32(), r.ReadDouble(), r.ReadInt32()));
    }
    void SideWire(Wire f)
    {
        f.X(ref NextSide); int n = f.Count(Aims.Count, 100); for (int i = 0; i < n; i++) { if (f.Reads && i >= Aims.Count) Aims.Add(new SideRun()); var r = Aims[i]; f.X(ref r.K); f.X(ref r.Good); f.X(ref r.Day); f.X(ref r.Grant); f.X(ref r.Paid); f.X(ref r.Start); f.X(ref r.Need); f.X(ref r.Now); } if (Aims.Count > n) Aims.RemoveRange(n, Aims.Count - n); if (f.Reads) Aims.RemoveAll(r => r.K < 0 || r.K >= SideGoals.Length);
        int m = f.Count(SideLog.Count, 10000); if (f.Reads) SideLog.Clear(); for (int i = 0; i < m; i++) { var (k, d, how) = f.Reads ? default : SideLog[i]; f.X(ref k); f.X(ref d); f.X(ref how); if (f.Reads) SideLog.Add((k, d, how)); }
    }
}