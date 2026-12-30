using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>A letter on the mayor's desk. Some want an answer, and every answer has a price.</summary>
public sealed class Letter { public string Id, From, Role, Title, Text; public List<(string label, string tip, Action act)> Choices = new(); public bool Bad; }

/// <summary>One stretch of the city's money story: something to reach, by a date, with something at stake.</summary>
public sealed class Chapter
{
    public string Title, Intro, Stake; public int Months; public (string text, Func<City, (float now, float need)> f)[] Goals; public Action<City> Win, Lose; public string WinText, LoseText;
}

/// <summary>
/// The money story. A loan founds the city; the letters that follow are about paying it back, who gets to decide what is
/// paid for, and what a slump does to people who had only just got by. Events are drawn from the state the city is in.
/// </summary>
public sealed partial class City
{
    const string Ines = "Ines Okoro", Pike = "Harlan Pike", Marsh = "Delia Marsh", Varga = "Tom Varga";
    static string RoleOf(string n) => n switch { Ines => "City treasurer", Pike => "State lending office", Marsh => "Council, workers' side", _ => "Tarrow Freight" };

    public int ChapterNo; public double ChapterDay; public int ChapterTries, GoodMonths, BadStreak; public readonly List<Letter> Desk = new(); public event Action DeskChanged; public double NextEvent = 160; readonly HashSet<string> _used = new();
    public Chapter Now => ChapterNo < Chapters.Length ? Chapters[ChapterNo] : null; public int MonthsLeft => Now == null ? 0 : Math.Max(0, Now.Months * (Level == Difficulty.Relaxed ? 2 : 1) - (int)((Day - ChapterDay) / 30.4)); public bool Finished => ChapterNo >= Chapters.Length;

    public static readonly Chapter[] Chapters =
    {
        new() { Title = "Borrowed ground", Months = 14, Intro = "Welcome, Mayor. None of this is ours yet. The state lent us the money to start, and the first payment falls due in a year and a half. Every dollar we spend before people live here is a dollar we still owe. Start small: one street, power, water, homes, and somewhere to work.",
            Stake = "The state matches our effort with $5 million. If we miss the date, it raises the rate on the founding bond.", Goals = new (string, Func<City, (float, float)>)[] { ("Residents", c => (c.Population, 250)), ("Residents with a job", c => (Math.Min(c.Employed, c.LabourForce), 100)) },
            Win = c => c.Money += 5e6, Lose = c => { foreach (var b in c.Bonds) { b.Rate += 0.025f; b.Payment *= 1.14; } }, WinText = "People came, and most of them found work. The state's matching grant of $5 million is in the account. Mr. Pike sounded almost pleased.", LoseText = "The state expected more people by now. The rate on our debt goes up by two and a half points." },
        new() { Title = "In the black", Months = 20, Intro = "A town that spends more than it earns is only visiting. I want three months in a row where we keep something. Look at what costs us most, not at what annoys us most.",
            Stake = "Lenders start to trust us, and prime falls half a point. If not, the start-up grant ends at once.", Goals = new (string, Func<City, (float, float)>)[] { ("Months in a row with a surplus", c => (c.GoodMonths, 3)), ("Residents", c => (c.Population, 600)), ("Unemployment under 12%", c => (c.Unemployment <= 0.12f && c.LabourForce > 20 ? 1 : 0, 1)) },
            Win = c => { c.Prime = Math.Max(0.015f, c.Prime - 0.005f); c.Money += 2e6; }, Lose = c => { c.Missed++; c.Money -= 1.2e6; }, WinText = "Three good months. That is a habit now. The bank has lowered what it asks of us, and the auditors returned $2 million of our deposit.", LoseText = "The auditors were here for two weeks. They billed us $1.2 million and wrote it in our file." },
        new() { Title = "The empty desks", Months = 30, Intro = "I grew up in a town that built the school last. The clever ones left and the rest stayed poor. A school will not pay for itself this year, or next. It pays when these children fill the jobs that stand empty now.",
            Stake = "An extra $140,000 a month in state school aid, for four years.", Goals = new (string, Func<City, (float, float)>)[] { ("Children in elementary school, %", c => (c.EnrollmentRate(0) * 100, 75)), ("Teenagers in high school, %", c => (c.EnrollmentRate(1) * 100, 55)), ("Residents", c => (c.Population, 1500)) },
            Win = c => { c.Aid = 140000; c.AidMonths = 48; }, Lose = c => { }, WinText = "The classrooms are full. The extra school aid starts this month: $140,000, for four years.", LoseText = "The school aid went to another town. Our children will notice before we do." },
        new() { Title = "Company town", Months = 30, Intro = "Tarrow Freight has been asking about us. They bring jobs, trucks and lawyers. Whatever we decide about them, I want this city to stand on more than one leg.",
            Stake = "The county helps us with $7 million. Otherwise lenders mark us as risky.", Goals = new (string, Func<City, (float, float)>)[] { ("Residents", c => (c.Population, 3000)), ("Jobs filled", c => (c.Filled.Sum(), 1300)), ("Unemployment under 9%", c => (c.Unemployment <= 0.09f ? 1 : 0, 1)) },
            Win = c => c.Money += 7e6, Lose = c => c.Missed += 2, WinText = "Shops, offices, workshops, and no single name on every pay slip. The county's $7 million is in.", LoseText = "One bad year at one company, and we would be finished. The rating agency says so too." },
        new() { Title = "The slump", Months = 18, Intro = "It came faster than I thought. Orders are down across the region, and the first shops have let people go. Families here had only just got by. If we cut everything now, we lose them. If we cut nothing, we lose the city.",
            Stake = "Come through with money in the bank, and the state forgives $8 million of debt.", Goals = new (string, Func<City, (float, float)>)[] { ("Months until it is over", c => (c.Now == null ? 0 : (float)((c.Day - c.ChapterDay) / 30.4), 15)), ("Treasury above zero", c => (c.Money > 0 ? 1 : 0, 1)), ("Unemployment under 16%", c => (c.Unemployment <= 0.16f ? 1 : 0, 1)) },
            Win = c => { double off = 8e6; foreach (var b in c.Bonds.ToArray()) { double x = Math.Min(off, b.Left); b.Payment *= 1 - x / Math.Max(1, b.Left); b.Left -= x; off -= x; if (b.Left < 100) c.Bonds.Remove(b); } c.Money += off; }, Lose = c => c.Missed += 2, WinText = "The region is hiring again, and we are still here. The state has written off $8 million of what we owe.", LoseText = "The slump is easing. It took more from us than it had to." },
        new() { Title = "Old streets, old promises", Months = 36, Intro = "The first streets we laid are breaking up, and the people we hired first want to retire. Neither is a surprise. Both were always going to cost money, and we never set it aside.",
            Stake = "A sound city borrows cheaply: prime falls a full point.", Goals = new (string, Func<City, (float, float)>)[] { ("Streets in good repair, %", c => (c.RoadState * 100, 80)), ("Residents", c => (c.Population, 7000)), ("Six months of costs in reserve", c => (c.Expense.Count == 0 ? 0 : (float)(c.Money / Math.Max(1, c.Expense.Values.Sum())), 6)) },
            Win = c => c.Prime = Math.Max(0.01f, c.Prime - 0.01f), Lose = c => { c.Missed++; }, WinText = "The streets are sound and the pensions are covered. Lenders now come to us.", LoseText = "Another winter on broken streets. It will cost more next year, as it always does." },
        new() { Title = "Who gets to stay", Months = 42, Intro = "Land here is worth something at last. That is good for the books and hard on the people who were here when it was worth nothing. The cleaners and drivers this city runs on are looking at rents two towns over.",
            Stake = "A $20 million housing fund from the state.", Goals = new (string, Func<City, (float, float)>)[] { ("Residents", c => (c.Population, 14000)), ("Low-income share of residents, %", c => (c.Population > 0 ? c.Pop[1] * 100f / c.Population : 0, 28)), ("Residents content, %", c => (c.Rating, 58)) },
            Win = c => c.Money += 2e7, Lose = c => { }, WinText = "They stayed, and so did the ones with money. Not many cities can say that. The housing fund has paid $20 million.", LoseText = "The bus from two towns over is full every morning now." },
        new() { Title = "On our own feet", Months = 60, Intro = "Mr. Pike's office still has our name on a folder. I would like to see him close it.",
            Stake = "Nobody's money but our own.", Goals = new (string, Func<City, (float, float)>)[] { ("Residents", c => (c.Population, 25000)), ("Debt paid off", c => (c.Debt < 1 ? 1 : 0, 1)), ("A year of costs in reserve", c => (c.Expense.Count == 0 ? 0 : (float)(c.Money / Math.Max(1, c.Expense.Values.Sum())), 12)) },
            Win = c => { }, Lose = c => { }, WinText = "The folder is closed. He sent it to me. On the last page, under remarks, someone wrote: paid in full. It has been an honour, Mayor. The city is yours now.", LoseText = "Not yet. But we are close, and we are still paying on time." }
    };

    public Letter Current => Desk.Count > 0 ? Desk[0] : null;
    public void Answer(Letter l, int i) { if (!Desk.Remove(l)) return; if (!Wishes(Wish.Answer, l.Id, i) && i < l.Choices.Count) l.Choices[i].act?.Invoke(); DeskChanged?.Invoke(); }
    public void Send(string id) { if (Guided || Desk.Any(d => d.Id == id)) return; var l = Write(id); if (l == null) return; Desk.Add(l); DeskChanged?.Invoke(); }
    /// <summary>The first letter of a new city.</summary>
    public void OpenBooks() { if (!Free) { ChapterDay = Day; Send("ch0"); } }

    /// <summary>The state's money for the first school: 0 not offered yet, a day by which the school has to stand, -1 settled.</summary>
    public double MatchBy;

    void StoryMonth()
    {
        if (Over || Guided) return; GoodMonths = Net_ > 0 ? GoodMonths + 1 : 0; var ch = Now;
        if (ch != null)
        {
            if (ch.Goals.All(g => { var (n, need) = g.f(this); return n >= need; })) { ch.Win(this); Send("win" + ChapterNo); ChapterNo++; ChapterDay = Day; ChapterTries = 0; if (ChapterNo == 4) { Shock = -0.26f; Prime += 0.01f; } if (ChapterNo < Chapters.Length) Send("ch" + ChapterNo); }
            else if (MonthsLeft <= 0) { ch.Lose(this); Send("lose" + ChapterNo); ChapterTries++; if (ChapterNo is 2 or 4 || ChapterTries >= 2) { ChapterNo++; ChapterTries = 0; if (ChapterNo == 4) { Shock = -0.26f; Prime += 0.01f; } if (ChapterNo < Chapters.Length) Send("ch" + ChapterNo); } ChapterDay = Day; }
        }
        if (MatchBy > 0) { if (Seats[0] > 0) { MatchBy = -1; Money += 5e6; Say("The first elementary school is open. The state pays its $5 million.", 1); } else if (Day > MatchBy) { MatchBy = -1; Say("The year is over without a school. The state keeps its $5 million.", 2); } }
        SideMonth();
        if (Day >= NextEvent && Population > 350 && Desk.Count == 0)
        {
            var can = Events().Where(e => !_used.Contains(e)).ToList(); if (can.Count == 0) { _used.Clear(); can = Events().ToList(); } if (can.Count > 0) { string e = can[_rng.Next(can.Count)]; _used.Add(e); Send(e); } NextEvent = Day + (75 + _rng.Next(75)) / TroubleScale;
        }
        if (Finished && Shock == 0 && _rng.Next(80) == 0) { Shock = -0.12f - 0.12f * (float)_rng.NextDouble(); Say("Orders are falling across the region. A slump is on its way.", 2); }
    }

    /// <summary>What could happen now, given the city as it is.</summary>
    IEnumerable<string> Events()
    {
        if (Population > 500 && JobsBy[(int)Dev.ID] > 25 && TaxHoliday == 0) yield return "freight"; if (WaterMade > 0) yield return "pipe"; if (Seats[0] > 0) yield return "teachers"; if (Seats[0] <= 0 && Population > 500 && MatchBy == 0) yield return "match"; if (BigEmployer() != null) yield return "leaving"; if (Debt > 3e6) yield return "rates"; if (JoblessOf(1) > 0.07f && Population > 700) yield return "relief"; if (Population > 1500 && CovPark.Max() > 0) yield return "benefactor"; if (Population > 900 && !RealStorms) yield return "storm"; if (RoadState < 0.85f) yield return "potholes";
    }
    Building BigEmployer() => _grown.Where(b => b.IsJob && b.State == BuildState.Active && b.Dev >= Dev.CO2 && b.Count > 24).OrderByDescending(b => b.Count).FirstOrDefault();

    Letter Write(string id)
    {
        var l = new Letter { Id = id }; void By(string from, string title, string text, bool bad = false) { l.From = from; l.Role = RoleOf(from); l.Title = title; l.Text = text; l.Bad = bad; } void Do(string label, string tip, Action a) => l.Choices.Add((label, tip, a)); double P(double v) => R(v * 330 * Prices * TroubleScale * Here.Build); double R(double v) => Math.Round(v / 1e4) * 1e4;
        if (id.StartsWith("side ")) return SideLetter(id); if (id == "trouble") return TroubleLetter(id);
        if (id.StartsWith("ch")) { int k = int.Parse(id[2..]); if (k >= Chapters.Length) return null; var c = Chapters[k]; By(Ines, c.Title, c.Intro + "\n\n" + c.Stake); Do("Let's get to it", null, null); return l; }
        if (id.StartsWith("win")) { By(Ines, "We did it: " + Chapters[int.Parse(id[3..])].Title, Chapters[int.Parse(id[3..])].WinText); Do("Good", null, null); return l; }
        if (id.StartsWith("lose")) { By(int.Parse(id[4..]) % 2 == 0 ? Pike : Ines, "Out of time: " + Chapters[int.Parse(id[4..])].Title, Chapters[int.Parse(id[4..])].LoseText, true); Do("Understood", null, null); return l; }
        
        switch (id)
        {
            case "red1": By(Ines, "We are out of money", $"The account went below zero this month. The state gives us {RedLimit} months in the red before it takes the keys. Raise a tax, cut a budget, or borrow while someone still lends to us. Services will hurt before roads do.", true); Do("I'll fix it", null, null); break;
            case "red2": By(Pike, "Notice of default", $"Your balance has been negative for {RedMonths} months. Under the terms of your bond, spending on safety, health, schools and parks is cut to 70% from today. You may raise it again when you can pay for it.", true); Do("Understood", null, null); break;
            case "red3": By(Marsh, "Last month", "They have people here measuring the offices. If the books are not above zero when the month closes, none of us will be here next month. Sell, tax or borrow. Now.", true); Do("One more month", null, null); break;
            case "over": By(Pike, "The state has taken over", $"{Name} has been in the red for {RedMonths} months. An administrator now runs the city, and your office is relieved of its duties. {Population:N0} people live here. Most of them did nothing wrong.", true); Do("Close the folder", null, null); break;
            case "freight": { double cash = P(9000 + Population * 4); By(Varga, "A proposal", $"We like your road links. Give warehousing a tax holiday, two thirds off for three years, and we pay {Usd(cash)} up front and send our business your way. Your people get jobs. You get some trucks. Everybody gets some trucks."); Do($"Take the {Usd(cash)}", "Warehousing pays a third of the property tax for 36 months and grows faster", () => { Money += cash; TaxHoliday = 36; }); Do("Turn it down", "No money, no strings", () => Shock -= 0.02f); break; }
            case "pipe": { double c = P(1800 + Population * 1.6); By(Ines, "A burst main", $"The main under {Net.Edges.Values.Where(e => !e.T.IsPath).OrderByDescending(e => e.Length).Skip(_rng.Next(Math.Min(6, Math.Max(1, Net.Edges.Count)))).FirstOrDefault()?.Name ?? "town"} has split. We can replace it for {Usd(c)}, or clamp it and live with low pressure for half a year.", true); Do($"Replace it, {Usd(c)}", null, () => Money -= c); Do("Clamp it", "Water supply is down 45% for six months", () => PipeMonths = 6); break; }
            case "teachers": { double c = P(500 + Seats.Sum() * 0.7); By(Marsh, "The teachers", $"Rents went up and their pay did not. They want a one-time adjustment of {Usd(c)}. If you say no, they walk out, and I will be walking with them."); Do($"Pay {Usd(c)}", null, () => Money -= c); Do("Refuse", "Schools run at a third for three months", () => { SchoolStaff = 0.35f; StrikeMonths = 3; ServicesDirty = true; }); break; }
            case "match": By(Pike, "Matching funds", "The state will put another $5 million towards your first elementary school, if it is standing within the year. We do not offer twice."); Do("Accept", "The money comes when the school opens", () => MatchBy = Day + 365); Do("We'll manage alone", null, () => MatchBy = -1); break;
            case "leaving": { var b = BigEmployer(); if (b == null) return null; double c = P(b.Count * 55); int bid = b.Id; string nm = b.Name ?? "Our largest employer"; By(Ines, $"{nm} may leave", $"{nm} employs {b.Count} people. Another town has offered them free land. They will stay for {Usd(c)} towards a new building. I can't tell whether they mean it."); Do($"Pay {Usd(c)}", null, () => Money -= c); Do("Call their bluff", "Two in three that they really go", () => { if (_rng.Next(3) < 2 && Buildings.TryGetValue(bid, out var x) && x.State == BuildState.Active) { x.State = BuildState.Abandoned; x.Occupancy = 0; x.Unhappy = 20; BuildingChanged?.Invoke(x); Say($"{nm} has closed its doors.", 3, new Vector3(x.Center.X, x.Y, x.Center.Y)); Print("Work", $"{nm} closes its doors", "The largest employer in town has moved to where the land was free.", 3, 1.6f, 40, new Vector3(x.Center.X, x.Y, x.Center.Y)); } else Say($"{nm} stays after all.", 1); }); break; }
            case "rates": By(Pike, "Change of rate", "Money has become more expensive for everyone. You may fix your present rates by paying one month of interest now, or let them move with the market."); { double c = R(Debt * 0.012 + 60000); Do($"Fix them, {Usd(c)}", null, () => Money -= c); Do("Let them move", "All bonds cost 1.2 points more", () => { foreach (var b in Bonds) { b.Payment *= 1 + 0.012 * 4.4; b.Rate += 0.012f; } Prime += 0.006f; }); } break;
            case "relief": { double c = P(LabourForce * Unemployment * 34 + 400); By(Marsh, "People without work", $"{Unemployment * LabourForce:N0} people here are looking for a job. {Usd(c)} would pay for evening classes and childcare, so they can take the work that stands empty."); Do($"Fund it, {Usd(c)}", "Education rises where people are out of work", () => { Money -= c; foreach (var b in _grown) if (b.IsHome && b.Wealth == 1) b.Education = Math.Min(140, b.Education + 9); }); Do("Not this year", "People lose patience", () => Rating = Math.Max(0, Rating - 7)); break; }
            case "benefactor": { double c = P(3500); By(Marsh, "A gift with a name on it", $"An old resident has left the city {Usd(c)}. The will asks that it goes to the parks. It is not a condition, only a wish."); Do("Spend it on the parks", "Nothing for the budget, but people remember it", () => Rating = Math.Min(100, Rating + 9)); Do("Pay bills with it", null, () => { Money += c; Rating = Math.Max(0, Rating - 3); }); break; }
            case "storm": { double c = P(1500 + Net.Edges.Values.Sum(e => e.Length) * 0.16); By(Ines, "After the storm", $"Trees down, two streets washed out. Clearing up costs {Usd(c)}. If we leave it, the streets take the damage.", true); Do($"Clear up, {Usd(c)}", null, () => Money -= c); Do("Leave it for now", "Street wear jumps by 15 points", () => { foreach (var e in Net.Edges.Values) e.Wear = Math.Min(1, e.Wear + 0.15f); }); break; }
            case "potholes": { double c = R(RoadBacklog * 0.5 + 5000); By(Ines, "The streets", $"We are {Usd(RoadBacklog)} behind on street repairs. For {Usd(c)} the crews can do the worst half this month."); Do($"Do it, {Usd(c)}", null, () => Resurface(c)); Do("Later", null, null); break; }
            default: return null;
        }
        return l;
    }
}
