using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

public enum Difficulty { Relaxed, Hard, Brutal }

/// <summary>Money the city owes: fixed payments over a fixed number of months.</summary>
public sealed class Bond { public string Name; public double Left, Payment; public float Rate; public int Wait; }

/// <summary>
/// The treasury. Money is meant to be tight: services cost more as wages rise, streets wear out, debts fall due, the
/// economy outside swings, and a city that stays in the red is taken over by the state.
/// </summary>
public sealed partial class City
{
    public Difficulty Level = Difficulty.Hard;
    /// <summary>Dev mode: nothing costs anything, nothing fails, and anything can be placed.</summary>
    public bool Free;
    public double Purse => Free ? 1e15 : Money;
    /// <summary>The state has taken over. The player lost, but may look around.</summary>
    public bool Over; public int RedMonths; public event Action GameOver;
    public int RedLimit => Level switch { Difficulty.Relaxed => 14, Difficulty.Hard => 6, _ => 4 };
    public float CostScale => Level switch { Difficulty.Relaxed => 0.80f, Difficulty.Hard => 1f, _ => 1.14f }; float TroubleScale => Level switch { Difficulty.Relaxed => 0.5f, Difficulty.Hard => 1f, _ => 1.5f };

    public static City Founded(Difficulty d, int map = 4)
    {
        // The state lends the start-up money. It wants it back.
        var h = Locale.Of(map); var c = new City { Level = d, MapKindId = map, Money = h.Start * 1e6 * (d switch { Difficulty.Relaxed => 1.6, Difficulty.Hard => 1, _ => 0.85 }), Day = 10.25, NextEvent = 170 }; /* a weekday morning, just before eight */ c.Bonds.Add(NewBond("Founding bond", h.Founding * 1e6, d == Difficulty.Brutal ? 0.055f : 0.04f, 360, 18)); h.Apply(); return c;
    }

    // ------------------------------------------------------------ debt

    public readonly List<Bond> Bonds = new(); public double Debt => Bonds.Sum(b => b.Left); public float Prime = 0.03f; public int Missed;
    static Bond NewBond(string name, double sum, float rate, int months, int wait) { double r = rate / 12; return new Bond { Name = name, Left = sum, Rate = rate, Wait = wait, Payment = sum * r / (1 - Math.Pow(1 + r, -months)) }; }
    /// <summary>0 to 100: reserves and a balanced budget lift it, debt and missed payments sink it.</summary>
    public float Credit
    {
        get { double inc = Math.Max(130000, Income.Values.Sum()), exp = Math.Max(130000, Expense.Values.Sum()); return (float)Math.Clamp(52 + 24 * Math.Clamp(Net_ / inc * 3, -1, 1) + 20 * Math.Clamp(Money / (exp * 8), -1, 1) - 34 * Math.Clamp((Debt / (inc * 60)), 0, 1.4) - 9 * Missed - RedMonths * 7, 0, 100); }
    }
    public string CreditName => Credit switch { >= 82 => "AAA", >= 70 => "AA", >= 58 => "A", >= 46 => "BBB", >= 34 => "BB", >= 20 => "B", _ => "Junk" };
    public float LoanRate => Prime + (100 - Credit) / 100f * 0.085f + (Level == Difficulty.Brutal ? 0.01f : 0);
    /// <summary>What lenders would still give: a multiple of yearly income that shrinks with the rating.</summary>
    public double LoanRoom => Over || Credit < 20 ? 0 : Math.Max(0, Math.Floor(Math.Max(Income.Values.Sum() * 12 * (0.8 + Credit / 100 * 2.4) + 8e6 - Debt, 5e6 + Math.Min(20e6, Population * 7000.0) - Bonds.Where(b => b.Name != "Founding bond").Sum(b => b.Left)) / 1e5) * 1e5); // beside the founding bond a town can always borrow a little, and more with more people: enough for a bridge, and for the first school at about 2,000
    public bool Borrow(double sum) { if (Free || sum > LoanRoom || sum < 1e5) return false; Bonds.Add(NewBond($"{Date.Year} bond", sum, LoanRate, 240, 1)); Money += sum; return true; }
    public bool Repay(Bond b) { if (Money < b.Left) return false; Money -= b.Left; Bonds.Remove(b); return true; }

    // ------------------------------------------------------------ streets wear out

    /// <summary>What it would cost today to put every street right.</summary>
    public double RoadBacklog; public float RoadState = 1;
    void WearRoads()
    {
        double back = 0, value = 0; float care = Funding["Roads"];
        foreach (var e in Net.Edges.Values)
        {
            if (e.T.IsPath || e.Closed) continue; float traffic = (e.TotalCars + 9 * (e.Trucks[0] + e.Trucks[1])) / Math.Max(1500, e.T.Capacity * (e.T.OneWay ? 1 : 2)); // full funding just keeps up with normal use
            e.Wear = Math.Clamp(e.Wear + (0.0032f + 0.009f * Math.Min(2.5f, traffic)) * TroubleScale - 0.0075f * care, 0, 1); double worth = e.Length * e.T.RepavePerM * (e.AnyBridge ? 3 : 1); value += worth; back += worth * e.Wear;
        }
        RoadBacklog = back; RoadState = value > 0 ? (float)(1 - back / value) : 1;
    }
    /// <summary>Repairs the worst streets first with the money given.</summary>
    public double Resurface(double budget)
    {
        double spent = 0; bool there = Wishes(Wish.Repave, "", budget); foreach (var e in Net.Edges.Values.Where(e => e.Wear > 0.05f && !e.T.IsPath).OrderByDescending(e => e.Wear)) { double c = e.Length * e.T.RepavePerM * (e.AnyBridge ? 3 : 1) * e.Wear; if (spent + c > budget) continue; spent += c; e.Wear = 0; }
        if (!Free && !there) Money -= spent; RoadBacklog = Math.Max(0, RoadBacklog - spent); return spent;
    }

    // ------------------------------------------------------------ the month

    public Locale Here => Locale.Of(MapKindId);
    /// <summary>What a building would sell for today, land included.</summary>
    public double Worth(Building b) { int at = W.SimIndex(b.Center.X, b.Center.Y); float lv = (0.72f + 0.85f * LandValue[at]) * (b.IsHome ? 1 + 0.16f * Math.Min(1, CovSchool[at]) + 0.06f * Math.Min(1, CovHigh[at]) : 1) * (0.92f + 0.055f * b.Level) * (1 - 0.6f * b.Hurt); /* buyers pay for a good school */ return (b.IsHome ? Math.Max(1, b.Homes) * (double)Here.HomePrice(b.Look, b.Wealth) : b.Civic != null ? 0 : b.Capacity * (double)Here.JobProperty(b.Dev)) * lv * keepValue(b); static double keepValue(Building b) => b.State == BuildState.Abandoned ? 0.45 : 1; }
    /// <summary>Monthly rent for a two-bedroom home in this building.</summary>
    public double RentOf(Building b) => Here.RentTwo * (b.Wealth == 1 ? 0.74 : b.Wealth == 3 ? 1.55 : 1) * (0.78 + 0.6 * LandValue[W.SimIndex(b.Center.X, b.Center.Y)]) * Math.Pow(Prices, 1.2);
    /// <summary>One-time money from builders: impact fees and the street in front of their lot. It stops the day building stops.</summary>
    public double BuilderFees, LastBuilderFees, BuilderFeesEver;
    void ChargeBuilder(Building b)
    {
        // Rebuilding what stood here before is free: only homes, jobs and frontage the street never had count.
        var e = b.Edge; if (e == null) return; float homes = 0, jobs = 0, front = 0; foreach (var o in BuildingsIn(e.C.Bounds(60))) if (o.Edge == e && o.Civic == null && !o.Fixed) { homes += o.Homes; if (!o.IsHome) jobs += o.Capacity; front += o.Width; }
        double fee = 0; if (homes > e.PaidHomes) { fee += Math.Min(homes - e.PaidHomes, b.Homes) * (double)Here.HomeFee(b.Look); e.PaidHomes = homes; } if (jobs > e.PaidJobs) { fee += Math.Min(jobs - e.PaidJobs, b.Capacity) * (b.Dev >= Dev.IR ? 2000.0 : 3500) * Here.Fees; e.PaidJobs = jobs; } if (front > e.PaidFront) { fee += Math.Min(front - e.PaidFront, b.Width) * e.T.CostPerM * 0.40; e.PaidFront = front; } if (fee <= 0) return; fee *= Prices / CostScale; BuilderFees += fee; BuilderFeesEver += fee; if (!Free) Money += fee;
    }
    /// <summary>Buying people out costs what their building is worth. Placed buildings are the city's own and only need clearing.</summary>
    public double BuyOut(Building b) => b.Civic != null ? 150000 * Here.Build : b.State == BuildState.Construction ? Worth(b) * 0.6 : Worth(b) * 1.05;
    /// <summary>Prices since the founding. Costs follow them in full, taxes only in part.</summary>
    public float Prices => MathF.Pow(1.021f, (float)(Day / 365)); public float Yields = 1;
    public readonly SortedDictionary<string, double> LastIncome = new(), LastExpense = new();
    public double Aid; public int AidMonths, TaxHoliday, StrikeMonths, PipeMonths; public double Forecast => Net_;
    /// <summary>What an added service would really cost a month at today's wages and prices.</summary>
    public double RunningCost(CivicDef d, float users = 0) => (d.Monthly + d.Each * users) * Here.Pay * CostScale * (0.35 + 0.65 * WageAvg) * Prices;
    public double RunningCost(Building b) => RunningCost(b.Civic, b.Users) * Fund(b.Civic);
    public double PriceOf(CivicDef d) => d.Cost * (double)Here.Build * Prices;

    void Month()
    {
        LastIncome.Clear(); LastExpense.Clear(); foreach (var (k, v) in Income) LastIncome[k] = v; foreach (var (k, v) in Expense) LastExpense[k] = v; Income.Clear(); Expense.Clear();
        AgeMonth(); WageMonth(); RegionMonth(); FriendsMonth(); WearRoads(); double r = 0, c = 0, ind = 0, sales = 0, hotel = 0, homes = 0; LastBuilderFees = BuilderFees; BuilderFees = 0; var at = Here;
        foreach (var b in _grown)
        {
            if (b.State != BuildState.Active) continue; var hd = HoodOf(b); float t = Tax[(int)b.Dev]; if (TaxHoliday > 0 && b.Dev == Dev.ID) t = Math.Min(t, 3);
            // Assessed values creep up 2% a year and lag what homes sell for. Empty and struggling streets are worth less.
            double prop = Worth(b) * at.Assessed * Math.Pow(1.02, Day / 365) * Math.Max(0, at.RateOf(Dev.R1, t)) / 100 / 12 * Locale.Kept;
            if (b.IsHome) { r += prop * (0.55 + 0.45 * Math.Min(1, b.Occupancy * 1.1)) * (0.75 + 0.25 * (hd?.IncomeOf(b.Wealth) ?? 1)) * (1 - 0.35 * Math.Min(0.9f, hd?.JoblessOf(b.Wealth) ?? Unemployment)); homes += b.Homes * b.Occupancy; continue; }
            if (Locale.IsShop(b.Dev)) { prop = Worth(b) * at.Assessed * at.PropertyTax / 100 / 12 * Locale.Kept; if (b.Look == Look.Hotel) hotel += b.Count * at.RoomSalesPerJob * at.HotelTax / 100 / 12 * Region * Prices; else sales += b.Count * at.SalesPerJob(b.Dev) / 12 * Math.Max(0, at.SalesKept + at.RateOf(b.Dev, t) - at.SalesTax) / 100 * (0.4 + 0.6 * (hd?.Staffed[(int)b.Dev] ?? 1)) * Region * Prices; }
            prop *= 0.5 + 0.5 * Math.Min(1, b.Occupancy * 1.1); if (b.Dev <= Dev.CO3) c += prop; else ind += prop;
        }
        if (r > 0) Income["Property tax, homes"] = r; if (c + ind > 0) Income["Property tax, business"] = c + ind; if (sales > 0) Income["Sales tax"] = sales; if (hotel > 0) Income["Hotel tax"] = hotel;
        // Bills and state money that come with the services themselves.
        double pw = Math.Min(PowerUsed, PowerMade), wt = Math.Min(WaterUsed, WaterMade); if (pw > 0.1) { Income["Power bills"] = pw * 7000 * at.Pay * Prices; Expense["Power"] = pw * 2800 * CostScale * at.Pay * Prices; } if (wt > 0.1) { Income["Water bills"] = wt * 5600 * at.Pay * Prices; Expense["Water"] = wt * 3500 * CostScale * at.Pay * Prices; }
        if (GarbageMade > CountyHaul && homes > 0) { double own = Math.Clamp(1 - (Hauled + CountyHaul) / GarbageMade, 0, 1); Income["Trash fees"] = homes * 43.6 * at.Pay * Prices; if (own > 0.01) Expense["Garbage"] = homes * own * 25 * CostScale * at.Pay * Prices; if (Hauled > 0.1f) Expense["Private trash hauler"] = homes * Hauled / GarbageMade * 78 * CostScale * at.Pay * Prices; } double pupils = (Enrolled[0] + Enrolled[1]) * at.StatePerPupil + Enrolled[2] * at.StatePerPupil * 0.7; if (pupils > 1) Income["State school funding"] = pupils * Prices; if (Population > 0) Income["Fees, fines and leases"] = Population * 25.0 * at.Pay * Prices;
        double start = Math.Max(0, 150000 * at.Pay * (1 - Day / 1100)); if (start > 1 && Level != Difficulty.Brutal) Income["Start-up grant"] = start; if (AidMonths > 0) { Income["State aid"] = Aid; AidMonths--; }
        foreach (var b in Civics) if (b.Civic != null && !b.Base && b.State != BuildState.Construction && !b.Gift) Expense[b.Civic.Group] = Expense.GetValueOrDefault(b.Civic.Group) + RunningCost(b);
        double road = 0; foreach (var e in Net.Edges.Values) if (!e.Closed) road += e.Length * e.T.UpkeepPerM * (e.AnyBridge ? 2 : 1); if (road > 0) Expense["Roads"] = road * Funding["Roads"] * CostScale * Prices;
        var (rail, fares) = TransitMoney(); if (rail > 1) Expense["Trains and streetcars"] = rail * Funding["Transit"]; if (fares > 1) Income["Fares"] = fares;
        // A town hall costs something from the first resident, and support for people without work adds up in a slump.
        if (Population > 0) Expense["Administration"] = (40000 + Population * 14.0) * at.Pay * CostScale * Prices; double relief = Unemployment * LabourForce * 160 * Prices * CostScale; if (relief > 500) Expense["Unemployment support"] = relief;
        double pay = 0; foreach (var b in Bonds.ToArray()) { if (b.Wait > 0) { b.Wait--; continue; } double i = b.Left * b.Rate / 12, p = Math.Min(b.Payment, b.Left + i); pay += p; b.Left -= p - i; if (b.Left < 100) Bonds.Remove(b); } if (pay > 0) Expense["Debt payments"] = pay;
        if (_billMonths > 0) TroubleMonth(); if (TaxHoliday > 0) TaxHoliday--; if (StrikeMonths > 0 && --StrikeMonths == 0) { SchoolStaff = 1; ServicesDirty = true; } if (PipeMonths > 0) PipeMonths--;
        if (Free) { RedMonths = 0; } else Money += Net_;
        History.Add((Day, Population, Jobs, Money)); if (History.Count > 1200) History.RemoveAt(0); if (!Free) { Solvency(); StoryMonth(); } Advise();
    }

    void Solvency()
    {
        if (Money >= 0) { if (RedMonths > 1) Say("The treasury is back above zero. Creditors stop calling.", 1); RedMonths = 0; if (Missed > 0 && Date.Month == 1) Missed--; return; }
        if (Spared()) return; RedMonths++; if (Expense.ContainsKey("Debt payments")) Missed++; int left = RedLimit - RedMonths;
        if (RedMonths == 1) Send("red1"); else if (RedMonths == RedLimit / 2) { foreach (string k in new[] { "Safety", "Health", "Education", "Parks" }) Funding[k] = Math.Min(Funding[k], 0.7f); ServicesDirty = true; Send("red2"); } else if (left == 1) Send("red3");
        if (left <= 0) { Over = true; Paused = true; Send("over"); GameOver?.Invoke(); }
    }

    // ------------------------------------------------------------ where the money went, in words

    /// <summary>Dollars the way a newspaper prints them: $41.5M, $728K, $2,480.</summary>
    public static string Usd(double v) { double a = Math.Abs(v); string s = a >= 9.995e8 ? $"{a / 1e9:0.00}B" : a >= 9.995e7 ? $"{a / 1e6:0}M" : a >= 9.995e6 ? $"{a / 1e6:0.#}M" : a >= 9.995e5 ? $"{a / 1e6:0.0#}M" : a >= 9999.5 ? $"{a / 1e3:0}K" : a.ToString("N0"); return (v < 0 ? "-$" : "$") + s; }
    static string Lower(string s) => char.ToLower(s[0]) + s[1..];

    /// <summary>The treasurer's account of this month: what changed, why, and where it leads.</summary>
    public List<(string text, int mood)> MoneyStory()
    {
        var l = new List<(string, int)>(); if (Free) { l.Add(("Dev mode is on. Nothing costs anything.", 0)); return l; } if (Income.Count + Expense.Count == 0) { l.Add(("The first month's books close on the 1st.", 0)); return l; }
        double net = Net_, was = LastIncome.Values.Sum() - LastExpense.Values.Sum(), d = net - was; l.Add((net >= 0 ? $"The city kept {Usd(net)} last month." : $"The city spent {Usd(-net)} more than it took in.", net >= 0 ? 1 : -1));
        if (LastIncome.Count > 0 && Math.Abs(d) > 8000)
        {
            var ch = Income.Keys.Union(LastIncome.Keys).Select(k => (k, v: Income.GetValueOrDefault(k) - LastIncome.GetValueOrDefault(k))).Concat(Expense.Keys.Union(LastExpense.Keys).Select(k => (k, v: LastExpense.GetValueOrDefault(k) - Expense.GetValueOrDefault(k)))).OrderByDescending(x => x.v * Math.Sign(d)).First();
            string why = ch.k switch { "Property tax, homes" => ch.v > 0 ? "more people in work and paying" : JoblessOf(1) > 0.1f ? "more people out of work" : "fewer or poorer residents", "Sales tax" => ch.v > 0 ? "busier shops and offices" : Region < 0.95f ? "a weak economy" : "shops with fewer customers or staff", "Property tax, business" => ch.v > 0 ? "new shops, offices and workshops" : "business property worth less", "State school funding" => ch.v > 0 ? "more children in school" : "fewer children in school", "Unemployment support" => ch.v > 0 ? "fewer people on support" : "more people needing support", "Debt payments" => ch.v > 0 ? "less debt to pay" : "a loan coming due", _ => ch.v > 0 ? "" : "" };
            l.Add(($"That is {Usd(Math.Abs(d))} {(d > 0 ? "better" : "worse")} than last month, mostly {Lower(ch.k)} ({(ch.v > 0 ? "+" : "")}{Usd(ch.v)}){(why == "" ? "" : ": " + why)}.", d > 0 ? 1 : -1));
        }
        if (Expense.Count > 0) { var big = Expense.OrderByDescending(x => x.Value).First(); double share = big.Value / Math.Max(1, Expense.Values.Sum()); if (share > 0.3) l.Add(($"{big.Key} takes {share * 100:0}% of all spending.", 0)); }
        float open = Offered.Sum() - Filled.Sum(); if (open > 25) { int k = Enumerable.Range(0, 3).OrderByDescending(i => Offered[i] - Filled[i]).First(); l.Add(($"{open:N0} jobs stand empty, most of them asking for {(k == 0 ? "no diploma" : k == 1 ? "a high school diploma" : "a college degree")}. Empty jobs pay no tax.", -1)); }
        if (LastBuilderFees > 50000) l.Add(($"Builders paid {Usd(LastBuilderFees)} in one-time fees. That money builds streets and schools. It won't pay the teachers next year.".Replace("''", "\u2019").Replace("'", "\u2019"), 1)); if (RoadBacklog > 300000) l.Add(($"Street repairs put off so far would cost {Usd(RoadBacklog)}.", RoadState < 0.7f ? -1 : 0)); if (Region < 0.93f) l.Add(("The region is in a slump. Businesses hire and pay less.", -1)); else if (Region > 1.08f) l.Add(("The region is booming. Put something aside while it lasts.", 1));
        if (net < 0 && Money > 0) { double m = Money / -net; l.Add((m > 60 ? "Reserves will last for years." : $"At this pace the treasury is empty in {Math.Max(1, m):0} month{(m < 1.5 ? "" : "s")}.", m < 12 ? -1 : 0)); } else if (Money < 0) l.Add(($"The state steps in if the balance stays below zero for {Math.Max(1, RedLimit - RedMonths)} more month{(RedLimit - RedMonths == 1 ? "" : "s")}.", -1));
        return l;
    }
}
