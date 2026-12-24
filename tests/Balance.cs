using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Different kinds of mayors play the same land, to see whether the money is hard but fair.</summary>
public partial class Balance : Node
{
    public override void _Ready()
    {
        int years = int.Parse(ShotRig.Arg("years", "10")); var level = Enum.Parse<Difficulty>(ShotRig.Arg("level", "Hard")); foreach (string who in ShotRig.Arg("who", "careful,spender,noschool").Split(',')) Play(who, years, level); GetTree().Quit();
    }

    static double Money_(string s) { var m = System.Text.RegularExpressions.Regex.Match(s, @"\$([\d.,]+)([KMB]?)"); return m.Success ? double.Parse(m.Groups[1].Value.Replace(",", "")) * (m.Groups[2].Value switch { "K" => 1e3, "M" => 1e6, "B" => 1e9, _ => 1 }) : 0; }
    static void Play(string who, int years, Difficulty level)
    {
        var c = City.Founded(level, int.Parse(ShotRig.Arg("map", "4"))); c.CivicSize = BuildingFactory.CivicSize; double M = c.Here.Build * 1e6; for (int i = 0; i < c.Hf.H.Length; i++) c.Hf.H[i] = 12 + 3 * MathF.Sin(i % W.HN * 0.01f) * MathF.Cos(i / W.HN * 0.013f); c.Prepare(); var log = new List<string>(); int year = -1; double low = 1e9; int red = 0, events = 0; bool verbose = ShotRig.Arg("news") != "";
        GD.Print($"=== {who}, {level}"); if (verbose) c.Newsflash += n => GD.Print($"   {c.Date:yyyy-MM} {n.Text}"); c.OpenBooks(); const float ox = 1500, oz = 4096; int cols = 0; int wind = 0, pumps = 0; var have = new HashSet<Look>();
        void Column()
        {
            // Two blocks deep on both sides of the main road, one more cross street further out each time.
            float x = ox + 112 * cols; cols++; SimTest.Road(c, RoadKind.Road, new Vector2(x, oz), new Vector2(x + 112, oz)); SimTest.Road(c, RoadKind.Street, new Vector2(x + 112, oz - 224), new Vector2(x + 112, oz + 224)); foreach (float dz in new[] { -224f, -112, 112, 224 }) if (cols > 1) SimTest.Road(c, RoadKind.Street, new Vector2(x, oz + dz), new Vector2(x + 112, oz + dz));
            SimTest.ZoneRect(c, cols % 3 == 0 ? Zone.ResMed : Zone.ResLow, x, oz - 280, x + 120, oz - 62); SimTest.ZoneRect(c, Zone.ComLow, x, oz - 62, x + 120, oz + 62); SimTest.ZoneRect(c, cols % 2 == 0 ? Zone.IndMed : Zone.ResMed, x, oz + 62, x + 120, oz + 280);
        }
        var refused = new Dictionary<string, int>();
        bool Put(Look l, float x, float z)
        {
            var def = CivicDef.Of(l); if (c.Money < c.PriceOf(def)) return false; City.Placement best = null, dear = null; string why = "no site";
            // Like a player: look along the nearby streets and take the site that costs least, nearer ones first when they cost about the same.
            foreach (float dx in new[] { 0f, 56, -56, 112, -112, 168, -168, 224, -224, 336, -336 }) foreach (float at in Math.Abs(z - oz) < 100 ? new[] { z } : new[] { oz - 245, oz + 245, oz - 130, oz + 130 }) { var pl = c.PlanCivic(def, new Vector2(x + dx, at)); if (pl.Error == "Not enough money" && (dear == null || pl.Cost < dear.Cost)) dear = pl; if (pl.Error != null) { why = pl.Error; continue; } if (best == null || pl.Cost + MathF.Abs(dx) * 4000 < best.Cost + 1) best = pl; }
            // Houses in the way have to be bought out as well: borrow what is missing when the bank agrees.
            if (best == null && dear != null && who == "careful") { double gap = dear.Cost + 2e6 - c.Money; if (gap < c.LoanRoom * 0.9 && c.Borrow(Math.Ceiling(Math.Max(gap, 1e6) / 1e5) * 1e5)) { var pl = c.PlanCivic(def, (dear.Quad[0] + dear.Quad[2]) / 2); if (pl.Error == null) best = pl; } }
            if (best == null) { string k = $"{l}: {why}"; refused[k] = refused.GetValueOrDefault(k) + 1; return false; } c.PlaceCivic(best); have.Add(l); return true;
        }
        SimTest.Road(c, RoadKind.Street, new Vector2(0, oz), new Vector2(ox, oz)); for (int i = 0; i < 3; i++) Column(); Put(Look.WindTurbine, 900, oz + 40); Put(Look.WindTurbine, 860, oz - 40); wind = 2; Put(Look.WaterTower, 1100, oz + 40); c.Utilities();
        if (who == "spender") { for (int i = 0; i < 4; i++) Column(); foreach (var l in new[] { Look.ElementarySchool, Look.PoliceStation, Look.FireStation, Look.Clinic, Look.LargePark, Look.Library, Look.HighSchool }) Put(l, ox + 400, oz + 330); }
        for (int d = 0; d < years * 365 && !c.Over; d++)
        {
            c.StepDay(); if (d % 10 == 0) c.TrafficNow(); if (c.Current is { } l) { events++; int pick = 0; for (int i = 0; i < l.Choices.Count; i++) { double cost = l.Choices[i].label.Contains('$') ? Money_(l.Choices[i].label) : 0; if (l.Id != "freight" && l.Id != "benefactor" && cost > c.Money * 0.5 && l.Choices.Count > 1) pick = 1; } if (verbose) GD.Print($"   {c.Date:yyyy-MM} LETTER {l.Title} -> {l.Choices[pick].label}"); c.Answer(l, pick); }
            low = Math.Min(low, c.Money); if (c.Date.Day != 2) continue; if (c.Money < 0) red++; int p = c.Population; double net = c.Net_ - c.Income.GetValueOrDefault("Start-up grant");
            if (c.PowerUsed > c.PowerMade * 0.85f && c.Money > 4 * M) { Put(Look.WindTurbine, 820 - 60 * (wind++ / 2), oz + (wind % 2 == 0 ? 40 : -40)); } if (c.WaterUsed > c.WaterMade * 0.85f && c.Money > 15 * M) Put(Look.WaterPump, 1000 - 60 * pumps++, oz + 40);
            if (who == "reckless") { foreach (var wish in new[] { Look.CityHall, Look.Stadium, Look.Museum, Look.HighSchool, Look.Hospital, Look.PoliceStation, Look.FireStation }) if (!have.Contains(wish)) { double gap = c.PriceOf(CivicDef.Of(wish)) - c.Money + 1e6; if (gap > 0) { if (c.LoanRoom < gap) continue; c.Borrow(gap); } Put(wish, ox + cols * 112 + 60, oz - 60); break; } continue; }
            if (who == "spender") { if (d > 60) for (int i = 0; i < 12; i++) c.Tax[i] = 7; foreach (var wish in new[] { Look.ElementarySchool, Look.Library, Look.PoliceStation, Look.LargePark, Look.FireStation, Look.Clinic, Look.HighSchool, Look.CityHall }) if (!have.Contains(wish)) { double gap = c.PriceOf(CivicDef.Of(wish)) - c.Money + 1e6; if (gap > 0 && c.LoanRoom > gap) c.Borrow(Math.Max(1e6, gap)); Put(wish, ox + 200 + 60 * have.Count, oz + (have.Count % 2 == 0 ? 330 : -330)); break; } if (c.Money > 8 * M && d % 90 < 31) Column(); if (c.Money < 0 && c.LoanRoom >= 5e6) c.Borrow(5e6); continue; }
            if (c.Money < 3 * M) { if (c.LoanRoom >= 5e6) c.Borrow(5e6); }
            // Losing money: a careful mayor raises taxes a little before anything else.
            if (net < 0 && d > 500 && d % 180 < 31) for (int i = 0; i < 12; i++) c.Tax[i] = Math.Min(12.5f, c.Tax[i] + 0.5f); else if (net > 0.12 * c.Income.Values.Sum() && d % 180 < 31) for (int i = 0; i < 12; i++) c.Tax[i] = Math.Max(9, c.Tax[i] - 0.5f);
            // Buildings wait until there is money to build them, a reserve behind it, and enough people to use them.
            bool Fits(Look l, int need) { if (have.Contains(l) || p < need) return false; double gap = c.PriceOf(CivicDef.Of(l)) + 5 * M - c.Money; if (gap <= 0) return true; if (gap > c.LoanRoom * 0.8 || net < 90000) return false; return c.Borrow(Math.Max(1e6, Math.Ceiling(gap / 1e5) * 1e5)); } float mx = ox + cols * 56;
            if (c.Hauled > 28 && !have.Contains(Look.Landfill) && c.Money > 30 * M) Put(Look.Landfill, 500, oz + 60); else if (who != "noschool" && Fits(Look.ElementarySchool, 1500)) Put(Look.ElementarySchool, mx, oz - 300); else if (Fits(Look.FireStation, 2600)) Put(Look.FireStation, mx, oz + 300); else if (Fits(Look.PoliceStation, 3400)) Put(Look.PoliceStation, mx, oz + 320); else if (who != "noschool" && Fits(Look.HighSchool, 6000)) Put(Look.HighSchool, mx, oz - 330); else if (Fits(Look.Clinic, 5000)) Put(Look.Clinic, mx, oz + 320); else if (who != "noschool" && Fits(Look.College, 9000)) Put(Look.College, mx, oz - 340);
            else if (p > 400 && c.Money > 12 * M && !have.Contains(Look.SmallPark)) { Put(Look.SmallPark, mx, oz - 180); Put(Look.Playground, mx, oz - 260); }
            if (who != "noschool" && c.Seats[0] > 0 && c.SchoolAge[0] > c.Seats[0] * 1.15f && c.Money > 42 * M) Put(Look.ElementarySchool, mx + 200, oz - 300);
            float free = 0; foreach (var s in c.Zones.Strips.Values.SelectMany(x => x)) for (int i = 0; i < s.Cols; i++) if (s.At(i, 0) is { } q && (q.Zone is Zone.ResLow or Zone.ResMed) && q.B == null && s.At(i, 2) is { B: null } q2 && q2.Zone == q.Zone) free++; if (free < 30 && c.Money > 14 * M && cols < 40) Column(); if (c.RoadState < 0.8f && c.Money > 12 * M) c.Resurface(3e6);
            if (d / 365 == year) continue; year = d / 365;
            GD.Print($"y{year} pop {p} ({c.Pop[1]}/{c.Pop[2]}/{c.Pop[3]}) {City.Usd(c.Money)} net {City.Usd(net)} fees {City.Usd(c.LastBuilderFees)} debt {City.Usd(c.Debt)} {c.CreditName} tax {c.Here.RateOf(Dev.R2, c.Tax[1]):0.00}% | out of work {c.Unemployment:P0} ({c.SkillJobless[0]:P0}/{c.SkillJobless[1]:P0}/{c.SkillJobless[2]:P0}) vacant {c.Vacant[0]:P0}/{c.Vacant[1]:P0}/{c.Vacant[2]:P0} wages {c.Wage[0]:0.00}/{c.Wage[1]:0.00}/{c.Wage[2]:0.00} | school {c.EnrollmentRate(0):P0}/{c.EnrollmentRate(1):P0}/{c.EnrollmentRate(2):P0} EQ {c.Education:0} | content {c.Rating:0} roads {c.RoadState:P0} region {c.Region:0.00} commute {c.AvgCommute:0} | ch {c.ChapterNo + 1}, {c.MonthsLeft} mo left"); GD.Print($"      bars " + string.Join(" ", Enumerable.Range(0, 12).Select(k => $"{(Dev)k}:{c.DemandBar[k]:0.0}{(c.Capped[k] ? "!" : "")}")) + $" | garbage {c.GarbageLoad:0.00} ({c.GarbageMade:0}/{c.GarbageCap:0}) crime {c.AvgCrime:0.00} air {c.AvgAir:0.00} land {c.AvgLand:0.00} power {c.PowerUsed:0}/{c.PowerMade:0} water {c.WaterUsed:0}/{c.WaterMade:0} | free {free:0} cols {cols} bld {c.Buildings.Count} abandoned {c.Buildings.Values.Count(b => b.State == BuildState.Abandoned)} | " + string.Join(",", have));
        }
        GD.Print($"--- {who}: {(c.Over ? $"TAKEN OVER {c.Date:MMM yyyy}" : "still in office")}, {c.Population} people, {City.Usd(c.Money)}, lowest {City.Usd(low)}, builders paid {City.Usd(c.BuilderFeesEver)}, months in red {red}, chapter {c.ChapterNo + 1}, letters {events}"); GD.Print("    income " + string.Join(", ", c.Income.Select(x => $"{x.Key} {City.Usd(x.Value)}")) + " | costs " + string.Join(", ", c.Expense.Select(x => $"{x.Key} {City.Usd(x.Value)}"))); GD.Print("    per acre: " + string.Join(", ", c.Buildings.Values.Where(b => b.Civic == null && b.State == BuildState.Active).GroupBy(b => b.Look).OrderByDescending(g => g.Count()).Take(16).Select(g => { double ac = g.Sum(b => Poly.Area(b.Ground)) / 4047; return g.First().IsHome ? $"{g.Key} {g.Sum(b => b.Homes) / ac:0} homes" : $"{g.Key} {g.Sum(b => b.Capacity) / ac:0} jobs"; }))); if (refused.Count > 0) GD.Print("    refused " + string.Join(", ", refused.Select(x => $"{x.Key} x{x.Value}"))); { var hs = c.Buildings.Values.Where(b => b.IsHome && b.State == BuildState.Active && b.Count > 0).ToList(); double n = Math.Max(1, hs.Sum(b => b.Count)); GD.Print($"    contentment: homes score {hs.Sum(b => b.Desirability * b.Count) / n:0.00}, crime {c.AvgCrime:0.00}, air {c.AvgAir:0.00}, trash {c.GarbageLoad:0.00}, pay {c.WageAvg:0.00}, roads {c.RoadState:0.00}, tax {c.Tax.Average():0.0}, EQ {c.Education:0}"); } GD.Print("    " + string.Join(" / ", c.MoneyStory().Select(x => x.text)));
        if (ShotRig.Arg("gaps") != "") c.GapReport();
        var jl = c.Net.Edges.Values.Where(e => c.Buildings.Values.Any(b => b.Edge == e && b.IsHome)).Select(e => e.Jobless).DefaultIfEmpty().ToList(); GD.Print($"    streets: out of work {jl.Min():P0} to {jl.Max():P0}; {c.Hoods.Count} neighborhoods: " + string.Join("; ", c.Hoods.Where(d => d.People + d.Jobs > 20).OrderByDescending(d => d.People).Take(8).Select(d => $"{d.Name} {d.People:0} people {d.Jobs:0} jobs, out of work {d.Unemployed / Math.Max(1, d.Labour):P0}, pay {d.Income[0]:0.00}/{d.Income[1]:0.00}, EQ {d.Education:0}, trips out {c.Hoods.Sum(o => o == d ? 0 : c.Flow(d, o)):0} within {c.Flow(d, d):0}")) + $"; trips by purpose {string.Join(", ", c.Traffic.Trips.GroupBy(t => t.Purpose).Select(g => $"{g.Key} {g.Count()}"))}");
    }
}