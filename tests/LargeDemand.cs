using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// Whether demand adds up in a big saved city (--city file): sums of the neighborhoods against the city, workers against jobs, what counts as a free plot, and land value beside smoke. The same city is looked at with the
/// rules of 4.4 and with the present ones, then it grows for --days 8 (at most --secs 30). --old 1 grows it with the old rules, to compare. Only in memory: nothing is saved.
/// </summary>
public partial class LargeDemand : Node
{
    int _bad; void Must(bool ok, string what) { if (!ok) _bad++; GD.Print((ok ? "GOOD  " : "BAD  ") + what); }
    static readonly Dev[] Works = { Dev.ID, Dev.IM, Dev.IHT };
    public override void _Ready() { try { Run(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } finally { City.PlotTried = null; City.RealRoom = true; } GD.Print(_bad == 0 ? "LARGE DEMAND GOOD" : $"FOUND {_bad} PROBLEMS"); GetTree().Quit(); }

    static bool Blank(ZoneCell x, Zone z) => x != null && x.Zone == z && (x.B == null || x.B.State == BuildState.Abandoned);
    /// <summary>Counted plot by plot, apart from the way the game does it: whether w plots side by side, d deep, are free around this one.</summary>
    static bool Fits(ZoneCell c, int w, int d)
    {
        for (int x = c.Col - w + 1; x <= c.Col; x++) { bool ok = true; for (int i = x; i < x + w && ok; i++) for (int r = 0; r < d && ok; r++) ok = Blank(c.St.At(i, r), c.Zone); if (ok) return true; } return false;
    }
    /// <summary>The smallest lots of each kind of industry, written down here by hand (Lots.SizeWish).</summary>
    static bool RoomFor(ZoneCell c, Dev d) => d switch
    {
        Dev.ID => Fits(c, 3, 3), Dev.IM => Fits(c, 3, 3) || c.Zone == Zone.IndMed && Fits(c, 2, 4), _ => c.Zone == Zone.IndHigh ? Fits(c, 3, 3) : Fits(c, 5, 4)
    };

    readonly record struct Look_(float[] Room, int[] Suits, int[] Full, int Weak, double Worth, float Land);
    Look_ See(City c, List<ZoneCell> plots, bool now)
    {
        City.RealRoom = now; c.QaLand(20); c.QaDemand(); int n = (int)Dev.Count; var room = new float[n]; var suits = new int[n]; var full = new int[n];
        foreach (var h in c.Hoods) for (int d = 0; d < n; d++) { room[d] += h.Room[d]; if (h.Supply[d] > 20 && h.Room[d] > 0 && (h.Want[d] - h.Supply[d]) / (h.Want[d] * 0.14f + 14) < -0.45f) full[d]++; }
        foreach (var x in plots) foreach (var d in Works) if (Lots.ByZone[(int)x.Zone].Contains(d) && RoomFor(x, d) && c.Score(d, x.C, x.St.E) >= 0.335f) suits[(int)d]++;
        int weak = 0; double worth = 0, land = 0; int blds = 0; foreach (var b in c.Buildings.Values) { if (b.Civic != null || b.Edge == null || b.State != BuildState.Active) continue; blds++; worth += c.Worth(b); land += c.LandValue[W.SimIndex(b.Center.X, b.Center.Y)]; if (c.Score(b.Dev, b.Center, b.Edge) < 0.26f) weak++; }
        return new(room, suits, full, weak, worth, (float)(land / Math.Max(1, blds)));
    }

    void Run()
    {
        var watch = Stopwatch.StartNew(); bool old = ShotRig.Arg("old", "0") == "1"; BuildingFactory.Init(); var c = SaveGame.Load(Qa.City); c.CivicSize = BuildingFactory.CivicSize; c.NameMaker = Names.Make; int n = (int)Dev.Count;
        GD.Print($"{c.Name}: {c.Population:N0} people, {c.Jobs:N0} jobs, {c.Hoods.Count} neighborhoods, {c.Date:d MMM yyyy}, opened in {watch.Elapsed.TotalSeconds:0.0} s");
        var plots = c.Zones.Strips.Values.SelectMany(x => x).SelectMany(s => Enumerable.Range(0, s.Cols).Select(q => s.At(q, 0))).Where(x => x != null && x.Zone is Zone.IndMed or Zone.IndHigh or Zone.OffLow && Blank(x, x.Zone) && x.St.E.Hood != null).ToList();

        // The same city by the old rules and by the present ones.
        var a = See(c, plots, false); var b = See(c, plots, true);
        GD.Print($"Old rules, then new, on {plots.Count:N0} empty plots at a street where industry may go:");
        foreach (var d in Works) { int i = (int)d; GD.Print($"   {Lots.DevName[i]}: counted as free {a.Room[i]:N0} -> {b.Room[i]:N0}; plots with room and a good enough spot {a.Suits[i]:N0} -> {b.Suits[i]:N0}; neighborhoods with free plots that count as full {a.Full[i]} -> {b.Full[i]}"); }
        GD.Print($"   average land value under buildings {a.Land * 100:0.0} -> {b.Land * 100:0.0}, value of all property {(b.Worth / Math.Max(1, a.Worth) - 1) * 100:+0.0;-0.0}%, buildings on a spot too bad to last {a.Weak:N0} -> {b.Weak:N0}");
        Must(Works.All(d => b.Suits[(int)d] >= a.Suits[(int)d] || d == Dev.IHT), "warehouses and workshops find no fewer good spots than before"); Must(b.Weak - a.Weak <= Math.Max(20, c.Buildings.Count / 200), "the new land value does not make buildings fail that did well"); Must(b.Worth > a.Worth * 0.9, "the value of all property falls by less than a tenth");
        // Land value is that of 4.4 (a limit on what parks add cost 11% of all property), so many parks may outweigh smoke; but smoke and crime must never make land dearer than the same land without them.
        var real_ = (float[])c.LandValue.Clone(); var air = (float[])c.Air.Clone(); var crime = (float[])c.Crime.Clone(); Array.Clear(c.Air); Array.Clear(c.Crime); c.QaLand(20); int over = 0, less = 0; for (int i = 0; i < real_.Length; i++) { if (real_[i] > c.LandValue[i] + 0.02f) over++; if (real_[i] < c.LandValue[i] - 0.02f) less++; }
        air.CopyTo(c.Air, 0); crime.CopyTo(c.Crime, 0); real_.CopyTo(c.LandValue, 0); Must(over == 0 && less > 0, $"smoke and crime only ever lower land value: {less:N0} squares lower, {over:N0} higher");
        foreach (var d in Works) { int real = plots.Count(x => Lots.ByZone[(int)x.Zone].Contains(d) && !c.Asleep(x.Zone, x.C) && RoomFor(x, d)); Must(MathF.Abs(real - b.Room[(int)d]) < 0.5f, $"{Lots.DevName[(int)d]}: {b.Room[(int)d]:N0} plots count as free, {real:N0} counted by hand"); }
        if (old) { See(c, plots, false); GD.Print("Growing with the OLD rules from here"); }

        // Do the sums agree?
        Table(c); bool sane = true; for (int d = 0; d < n; d++) sane &= float.IsFinite(c.Demand[d]) && float.IsFinite(c.Supply[d]) && float.IsFinite(c.DemandBar[d]) && MathF.Abs(c.DemandBar[d]) <= 1.001f; foreach (var h in c.Hoods) for (int d = 0; d < n; d++) sane &= float.IsFinite(h.Want[d]) && h.Want[d] >= 0 && float.IsFinite(h.Bar[d]) && float.IsFinite(h.Staffed[d]); Must(sane, "every demand is a real number, and no neighborhood wants less than nothing");
        var off = new List<string>(); for (int d = 0; d < n; d++) { float have = c.Hoods.Sum(h => h.Supply[d]); if (MathF.Abs(have - c.Supply[d]) > c.Supply[d] * 0.01f + 50) off.Add($"{Lots.DevShort[d]} {have:N0} against {c.Supply[d]:N0}"); } Must(off.Count == 0, $"what neighborhoods have adds up to what the city has {string.Join(", ", off)}");
        off.Clear(); for (int d = 0; d < n; d++) { float sum = c.Hoods.Sum(h => h.Want[d]), all = c.QaWanted(d); if (sum > all * 1.005f + 5) off.Add($"{Lots.DevShort[d]} wanted {sum:N0} in neighborhoods, {all:N0} in the city"); if (d > (int)Dev.R3 && MathF.Abs(all - c.Supply[d] - c.Demand[d]) > all * 0.005f + 5) off.Add($"{Lots.DevShort[d]} asks for {c.Demand[d]:N0}, not {all - c.Supply[d]:N0}"); }
        float homes = Enumerable.Range(0, 3).Sum(d => c.QaWanted(d) - c.Supply[d]), asks = c.Demand[0] + c.Demand[1] + c.Demand[2]; if (MathF.Abs(homes - asks) > c.QaWanted(0) * 0.01f + 50) off.Add($"homes ask for {asks:N0}, not {homes:N0}"); Must(off.Count == 0, $"demand is what is wanted less what there is {string.Join(", ", off)}");

        // Workers and jobs: nobody works twice, no job is taken twice.
        float idle = c.Hoods.Sum(h => h.Unemployed), hired = c.Hoods.Sum(h => h.Employed), local = hired - c.OutCommuters, filled = c.Filled.Sum(); GD.Print($"{c.LabourForce:N0} workers: {local:N0} work here, {c.OutCommuters:N0} beyond the map (room for {c.OutsideJobs():N0}), {idle:N0} without work ({c.Unemployment * 100:0.0}%). {c.Offered.Sum():N0} jobs, {c.OpenJobs:N0} open, {c.InCommuters:N0} taken by people from outside");
        Must(MathF.Abs(hired + idle - c.LabourForce) < c.LabourForce * 0.005f + 5, $"working and looking for work make up all workers ({hired + idle:N0} of {c.LabourForce:N0})"); Must(MathF.Abs(local + c.InCommuters - filled) < filled * 0.005f + 5, $"every filled job has one worker ({local + c.InCommuters:N0} for {filled:N0})"); Must(c.OutCommuters <= c.OutsideJobs() * 1.005f + 1 && Enumerable.Range(0, 3).All(k => c.Filled[k] <= c.Offered[k] * 1.005f + 1), "no more jobs are taken than there are, here and outside");

        // Growth.
        int days = int.Parse(ShotRig.Arg("days", "8")), done = 0; double secs = double.Parse(ShotRig.Arg("secs", "30"), CultureInfo.InvariantCulture); var tries = new int[n]; var grew = new int[n]; var room = new int[n]; var stuck = new int[n]; int people = c.Population, left = Gone(c); float jobs = c.Jobs; var asked = Enumerable.Range(0, n).Select(c.QaAsked).ToArray();
        City.PlotTried = (d, x, ok) => { int i = (int)d; tries[i]++; if (ok) { grew[i]++; room[i] += x.B.Capacity; } else if (x != null && x.B == null) stuck[i]++; };
        watch.Restart(); while (done < days && watch.Elapsed.TotalSeconds < secs) { c.StepDay(); done++; } City.PlotTried = null;
        GD.Print($"{done} days in {watch.Elapsed.TotalSeconds:0} s{(done < days ? $" (asked for {days}, stopped at {secs:0} s)" : "")}, {(old ? "old" : "new")} rules: people {people:N0} -> {c.Population:N0}, jobs {jobs:N0} -> {c.Jobs:N0}, abandoned buildings {left:N0} -> {Gone(c):N0}");
        for (int d = 0; d < n; d++) if (tries[d] > 0) GD.Print($"   {Lots.DevShort[d]}: tried {tries[d]:N0} times, started {grew[d]:N0} on empty ground with room for {room[d]:N0}, {stuck[d]:N0} times nothing fitted; asked for {asked[d]:N0} -> {c.QaAsked(d):N0}"); Table(c);
        Must(c.Population > people * 0.98f, "no part of the city empties out");
        if (!old) foreach (var d in new[] { Dev.ID, Dev.IM }) { int i = (int)d; if (asked[i] > 500 && b.Suits[i] >= 60) Must(grew[i] > 0, $"{Lots.DevName[i]}: wanted, {b.Suits[i]:N0} good plots, and {grew[i]:N0} started"); else GD.Print($"   {Lots.DevName[i]}: asked for {asked[i]:N0} with {b.Suits[i]:N0} good plots, so growth proves nothing here"); }
    }
    static int Gone(City c) => c.Buildings.Values.Count(b => b.State == BuildState.Abandoned);
    static void Table(City c)
    {
        GD.Print($"   roads out count {c.Connections} at {c.Exits} exits, trip to work {c.AvgCommute:0.0} min, region {c.Region:0.00}, rules for big cities {c.QaGrown * 100:0}%");
        for (int d = 0; d < (int)Dev.Count; d++) GD.Print($"   {Lots.DevShort[d],-5} wants {c.QaWanted(d),9:N0}, has {c.Supply[d],9:N0}, demand {c.Demand[d],8:N0}, empty rooms {c.Spare[d],7:N0}, builders asked for {c.QaAsked(d),8:N0}, bar {c.DemandBar[d]:+0.00;-0.00}, staffed {c.Staffed[d] * 100:0}%, free plots {c.Hoods.Sum(h => h.Room[d]):N0}{(c.Capped[d] ? ", CAPPED" : "")}");
    }
}

public sealed partial class City
{
    /// <summary>Test helpers: land value settled, one round of demand, and what the equations keep to themselves.</summary>
    public void QaLand(int rounds) { for (int i = 0; i < rounds; i++) UpdateLand(); }
    public void QaDemand() { Census(); HoodCensus(); Labour(); ComputeDemand(); } public float QaWanted(int d) => Wanted[d]; public float QaAsked(int d) => AskedFor(d); public float QaGrown => Grown;
}
