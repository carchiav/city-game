using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text.RegularExpressions;
using Godot;

namespace CityGame;

/// <summary>
/// Empty industry beside a street of a saved city (--city file, --road "Grand Road", --cross "Old Sunset", --feet 385): what is zoned there, what each kind of industry thinks of it, what the panel of an
/// empty plot says, and what gets built in --days 20 (stops early after --secs 40 of growing). --old 1: builders give up after one plot that nothing fits on, as up to 4.4. Only in memory: nothing is saved.
/// </summary>
public partial class GrandIndustry : Node
{
    static readonly Dev[] Kinds = { Dev.ID, Dev.IM, Dev.IHT }; int _bad; void Must(bool ok, string what) { if (!ok) _bad++; GD.Print((ok ? "GOOD  " : "BAD  ") + what); }
    static string N(float x) => x.ToString("0.00");
    public override void _Ready() { try { Run(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } finally { City.PlotTried = null; City.NextPlot = true; } GD.Print(_bad == 0 ? "GRAND INDUSTRY GOOD" : $"FOUND {_bad} PROBLEMS"); GetTree().Quit(); }

    void Run()
    {
        var watch = Stopwatch.StartNew(); BuildingFactory.Init(); var c = SaveGame.Load(Qa.City); c.CivicSize = BuildingFactory.CivicSize; c.NameMaker = Names.Make; City.NextPlot = ShotRig.Arg("old", "0") != "1";
        GD.Print($"{c.Name}: {c.Population:N0} people, {c.Date:d MMM yyyy}, opened in {watch.Elapsed.TotalSeconds:0.0} s; builders {(City.NextPlot ? "look at the next plot when nothing fits" : "give up after one plot, as before")}");
        // The street.
        string road = ShotRig.Arg("road", "Grand Road"), cross = ShotRig.Arg("cross", "Old Sunset"); float want = float.Parse(ShotRig.Arg("feet", "385"), System.Globalization.CultureInfo.InvariantCulture) / 3.28084f; bool Is(RoadEdge x, string s) => x.Name?.Contains(s, StringComparison.OrdinalIgnoreCase) == true;
        var found = c.Net.Edges.Values.Where(x => Is(x, road) && (x.A.Edges.Any(y => Is(y, cross)) || x.B.Edges.Any(y => Is(y, cross)))).OrderBy(x => MathF.Abs(x.Length - want)).ToList(); foreach (var x in found) GD.Print($"   {x.Name} {x.Id}: {x.Length * 3.28084f:0} ft at ({x.Pos(x.Length / 2).X:0}, {x.Pos(x.Length / 2).Z:0}), {x.Cars[0] + x.Cars[1]:N0} cars, {x.Trucks[0] + x.Trucks[1]:N0} trucks a day");
        if (found.Count == 0) { Must(false, $"no {road} at {cross} in this city"); return; } var e = found[0]; var h = e.Hood; Must(MathF.Abs(e.Length - want) < 4, $"{e.Name} {e.Id}, {e.Length * 3.28084f:0} ft"); if (!c.Zones.Strips.TryGetValue(e.Id, out var strips)) { Must(false, "it has no plots"); return; }
        List<ZoneCell> Front() => strips.SelectMany(s => Enumerable.Range(0, s.Cols).Select(q => s.At(q, 0))).Where(x => x != null).ToList(); List<ZoneCell> Empty() => Front().Where(x => x.B == null && x.Zone != Zone.None && x.Zone != Zone.Civic).ToList();
        foreach (var s in strips) GD.Print($"   side {s.Side}: {s.Cols} plots wide; all rows: {string.Join(", ", s.Cells.Where(x => x != null).GroupBy(x => x.Zone).Select(g => $"{g.Key} {g.Count()} ({g.Count(x => x.B == null)} empty)"))}; free depth by column {string.Join(" ", Enumerable.Range(0, s.Cols).Select(q => Enumerable.Range(0, Strip.Rows).TakeWhile(r => s.At(q, r) is { B: null } x && x.Zone == s.At(q, 0).Zone).Count()))}");

        // Citywide: what the bars say, and what builders go by.
        var vacant = c.Zones.Strips.Values.SelectMany(x => x).SelectMany(s => Enumerable.Range(0, s.Cols).Select(q => s.At(q, 0))).Where(x => x is { B: null, Zone: Zone.IndMed or Zone.IndHigh or Zone.OffLow }).ToList();
        GD.Print($"Citywide, {vacant.Count:N0} empty plots at a street that industry may use:");
        foreach (var d in Kinds)
        {
            int i = (int)d; var mine = vacant.Where(x => Lots.ByZone[(int)x.Zone].Contains(d)).ToList(); int gaps = mine.Count(x => !c.Fitting(x, d)), lure = mine.Count(x => c.QaCompany(x) >= 0.17f && !c.Fitting(x, d)), row = mine.Count(x => c.QaCompany(x) >= 0.17f);
            GD.Print($"   {Lots.DevName[i]}: bar {c.DemandBar[i]:+0.00;-0.00}, wants {c.Demand[i]:N0} more, {c.Spare[i]:N0} empty rooms fill first, so builders are asked for {c.Demand[i] - c.Spare[i]:N0}{(c.Capped[i] ? ", capped by the roads out" : "")}; staffed {c.Staffed[i] * 100:0}%. Of {mine.Count:N0} empty plots nothing fits on {gaps:N0}; {row:N0} have a neighbor and rate best, {lure:N0} of those are gaps where nothing fits");
            GD.Print($"      {string.Join(", ", mine.GroupBy(x => c.QaAsk(d, x).Bar).OrderBy(g => g.Key).Select(g => $"{g.Key} {g.Count():N0}"))}");
        }
        if (h != null) foreach (var d in Kinds) { int i = (int)d; GD.Print($"   in {h.Name}: {Lots.DevName[i]} wants {h.Want[i]:N0}, has {h.Supply[i]:N0}, {h.Room[i]:N0} plots free, bar {h.Bar[i]:+0.00;-0.00} (below -0.45 nobody comes), staffed {h.Staffed[i] * 100:0}%"); }

        // Each empty plot here, and what its panel says.
        var before = Empty(); GD.Print($"{before.Count} of {Front().Count} plots at the street are empty. Power {(c.HasPower(e.Comp) ? "yes" : "NO")}, truck time {e.FreightMin:0} min, trip to work {e.CommuteMin:0} min, parking lack {N(City.ParkLack(e))}"); var says = new Dictionary<string, int>(); bool full = true;
        foreach (var x in before)
        {
            int at = W.SimIndex(x.C.X, x.C.Y); var a = c.WhyEmpty(x); full &= a is { What.Length: > 10, Help.Length: > 10 }; string t = $"{a?.What}  ->  {a?.Help}"; says[t] = says.GetValueOrDefault(t) + 1; if (x.Col % 3 != 0 && x.Col != x.St.Cols - 1) continue;
            var views = new List<string>(); foreach (var d in Lots.ByZone[(int)x.Zone]) { var k = c.QaAsk(d, x); views.Add($"{Lots.DevShort[(int)d]} score {N(k.Score)} (needs 0.34), at most {N(k.Top)} (needs 0.42), {k.Bar}"); }
            GD.Print($"   side {x.St.Side} col {x.Col,2} {x.Zone}: land {N(c.LandValue[at])} air {N(c.Air[at])} crime {N(c.Crime[at])} neighbors {c.QaCompany(x):+0.00;-0.00}; {string.Join("; ", views)}");
        }
        foreach (var (t, n) in says.OrderByDescending(x => x.Value).Take(6)) GD.Print($"   SAYS on {n}: {t}"); Must(full, "every empty plot here gets a reason and something to do");
        // Several kinds may come to one zone. The answer must speak of all of them, and may not begin with one the neighborhood has enough of while it still wants another.
        int mixed = 0, silent = 0, aside = 0; foreach (var x in before)
        {
            var a = c.WhyEmpty(x); if (a?.Dev is not { } lead || a.Kinds.Length < 2 || a.Bar is PlotBar.NoDemand or PlotBar.Low or PlotBar.Rebuild or PlotBar.Open) continue; if (mixed++ == 0) for (int q = 0; q < a.Kinds.Length; q++) GD.Print($"   FACTS {Lots.DevName[(int)a.Kinds[q].Dev]}, {a.Kinds[q].Short}: {(q < a.Facts.Length ? a.Facts[q] : "MISSING")}");
            if (a.Facts.Length != a.Kinds.Length || a.Kinds.Any(k => !a.What.Contains(Lots.DevName[(int)k.Dev], StringComparison.OrdinalIgnoreCase))) silent++; if (h != null && a.Bar == PlotBar.HoodFull && a.Kinds.Any(k => k.Dev != lead && k.Bar is PlotBar.Spot or PlotBar.Weak or PlotBar.NoFit && h.Bar[(int)k.Dev] > 0.1f)) aside++;
        }
        Must(silent == 0 && aside == 0, $"of {mixed} plots here where several kinds stay away, {silent} leave one out, and {aside} begin with a kind the neighborhood has enough of while it wants another");

        // Is the reason right? Land value: at the value the panel names it must work, and three points above it not. Asked of the kind the panel begins with.
        int asked = 0, wrong = 0; var spots = vacant.Where(x => x.Zone is Zone.IndMed or Zone.IndHigh).OrderBy(x => x.St.E == e ? 0 : 1).ThenBy(x => x.C.X * 31 % 17).Take(400).ToList();
        foreach (var x in spots)
        {
            var bars = Lots.ByZone[(int)x.Zone].Select(q => c.QaAsk(q, x).Bar).ToArray(); if (bars.Any(b => b >= PlotBar.Low) || !bars.Any(b => b is PlotBar.Spot or PlotBar.Weak)) continue; var a = c.WhyEmpty(x); if (a?.Dev is not { } d) continue; var m = Regex.Match(a.What, @"too dear.*?at about (\d+) or less"); if (!m.Success || a.What.Contains("several things")) continue;
            int at = W.SimIndex(x.C.X, x.C.Y); float was = c.LandValue[at], limit = int.Parse(m.Groups[1].Value) / 100f; c.LandValue[at] = limit; bool works = c.QaAsk(d, x).Bar > PlotBar.Weak; c.LandValue[at] = limit + 0.03f; bool still = c.QaAsk(d, x).Bar > PlotBar.Weak; c.LandValue[at] = was; asked++; if (!works || still) wrong++;
        }
        Must(wrong == 0, $"land value is named as the one reason on {asked} of {spots.Count} plots looked at, and is wrong on {wrong}"); if (asked == 0) GD.Print("   NOTE  so the land value it names was not tested at all this time");

        // Growth, day by day.
        int days = int.Parse(ShotRig.Arg("days", "20")), done = 0, odd = 0, known = 0; double secs = double.Parse(ShotRig.Arg("secs", "40"), System.Globalization.CultureInfo.InvariantCulture); var tries = new int[(int)Dev.Count]; var none = new int[(int)Dev.Count]; var stuck = new int[(int)Dev.Count]; var grew = new int[(int)Dev.Count]; var here = new List<string>(); Dictionary<(ZoneCell, Dev), PlotKind> said = null;
        // An empty plot can go three ways: a building of its own, one that also takes the place of an older lot beside it, or into the lot next door (Absorb), where nothing new starts.
        var joined = new int[(int)Dev.Count]; var cleared = new int[(int)Dev.Count]; var stood = new HashSet<ZoneCell>(); var rows = vacant.Select(x => x.St).Distinct().ToList(); var tale = new SortedDictionary<PlotBar, int[]>(); var surprises = new List<string>(); double looking = 0;
        City.PlotTried = (d, x, ok) =>
        {
            int i = (int)d; tries[i]++; if (x == null) { none[i]++; return; } bool own = ok && x.B.State == BuildState.Construction && x.B.Dev == d, over = own && x.B.Cells.Any(stood.Contains); if (ok) { grew[i]++; if (!own) joined[i]++; else if (over) cleared[i]++; } else if (x.B == null) stuck[i]++;
            string came = !ok ? "nothing came of it" : own ? $"starts {x.B.Look} for {x.B.Capacity}, {x.B.Spec.WidthCells} x {x.B.Spec.DepthCells} plots{(over ? ", an older lot made way" : "")}" : $"goes to the {x.B.Look} next door"; if (x.St.E == e) here.Add($"day {done + 1}: {Lots.DevName[i]} on side {x.St.Side} col {x.Col}, {came}");
            if (said == null || !said.TryGetValue((x, d), out var b)) return; if (!tale.TryGetValue(b.Bar, out var t)) tale[b.Bar] = t = new int[4]; t[!ok ? 0 : !own ? 3 : over ? 2 : 1]++;
            if (ok) { known++; bool miss = b.Bar is PlotBar.Spot or PlotBar.NoFit; if (miss) odd++; if (b.Bar != PlotBar.Open) surprises.Add($"{(miss ? "MISSED" : "expected less")}, day {done + 1}: {Lots.DevName[i]} on {x.St.E.Name} {x.St.E.Id} side {x.St.Side} col {x.Col} at ({x.C.X:0}, {x.C.Y:0}), {x.Zone}: said {b.Bar}, {came}; score {b.Score:0.000} in the morning, {c.Score(d, x.C, x.St.E):0.000} then"); }
        };
        var start = vacant.Where(x => x.Zone is Zone.IndMed or Zone.IndHigh).ToList(); watch.Restart(); while (done < days && watch.Elapsed.TotalSeconds < secs)
        {
            stood.Clear(); foreach (var s in rows) foreach (var x in s.Cells) if (x?.B != null) stood.Add(x);
            double t0 = watch.Elapsed.TotalSeconds; if (done < 3) { said = new(); foreach (var x in vacant) if (x.B == null) foreach (var d in Kinds) if (Lots.ByZone[(int)x.Zone].Contains(d)) said[(x, d)] = c.QaAsk(d, x); } else said = null; looking += watch.Elapsed.TotalSeconds - t0; c.StepDay(); done++;
        }
        City.PlotTried = null; GD.Print($"{done} days in {watch.Elapsed.TotalSeconds:0} s, {looking:0} of them for asking about every plot on three mornings{(done < days ? $" (asked for {days}, stopped at {secs:0} s)" : "")}");
        foreach (var d in Kinds) { int i = (int)d; GD.Print($"   {Lots.DevName[i]}: builders went for a plot {tries[i]:N0} times: {none[i]:N0} found nothing good enough, {stuck[i]:N0} chose an empty plot where nothing could be built, {grew[i] - joined[i]:N0} started on empty ground ({cleared[i]:N0} of them where an older lot also made way), {joined[i]:N0} went to the lot next door; now asked for {c.Demand[i] - c.Spare[i]:N0}"); }
        GD.Print($"   empty plots for industry in the city: {start.Count:N0} before, {start.Count(x => x.B == null):N0} of them now"); foreach (string s in here.Take(12)) GD.Print("   here, " + s);
        var after = before.Where(x => x.B == null).ToList(); GD.Print($"   here: {before.Count} empty plots before, {after.Count} after"); foreach (var g in after.Select(x => c.WhyEmpty(x)).Where(a => a != null).GroupBy(a => $"{a.What}  ->  {a.Help}").OrderByDescending(g => g.Count()).Take(3)) GD.Print($"   SAYS now on {g.Count()}: {g.Key}");
        // What became of the plots builders went for on those three days, by what the panel had said: a bar that promises too much shows here as well as one that promises too little.
        foreach (var (b, t) in tale) GD.Print($"   said {b}: {t.Sum():N0} tries, {t[1]:N0} started on free ground, {t[2]:N0} where an older lot made way, {t[3]:N0} went to the lot next door, {t[0]:N0} came to nothing"); foreach (string s in surprises.OrderByDescending(s => s.StartsWith("MISSED")).Take(20)) GD.Print("   " + s);
        Must(odd * 10 <= known,$"what the panel said fits what was built: {known} started on plots it had looked at that morning, {odd} of them where it had said the spot or the shape rules them out");
    }
}

public sealed partial class City
{
    /// <summary>Test helpers: how one kind of builder sees a plot, and what its neighbors are worth.</summary>
    public PlotKind QaAsk(Dev d, ZoneCell c) => AskBuilders(d, c); public float QaCompany(ZoneCell c) => Company(c);
}
