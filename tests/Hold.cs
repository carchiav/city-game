using System;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Does a city hold up when nobody touches it (--city file --days 60 --every 10): people, jobs, demand and empty buildings, and the ceilings demand runs into.</summary>
public partial class Hold : Node
{
    public override void _Ready() { try { All(); } catch (Exception e) { GD.Print("BAD  stopped: " + e); } GetTree().Quit(); }
    void All()
    {
        var c = SaveGame.Load(ShotRig.Arg("city")); c.CivicSize = BuildingFactory.CivicSize; c.NameMaker = Names.Make; c.NextEvent = 1e9; int days = int.Parse(ShotRig.Arg("days", "60")), every = int.Parse(ShotRig.Arg("every", "10")); int told = 0; c.Newsflash += n => { told++; }; c.TrafficNow(); int p0 = c.Population; var w = System.Diagnostics.Stopwatch.StartNew(); double max = double.Parse(ShotRig.Arg("secs", "50")); int d = 0;
        void Say() { var l = c.Buildings.Values.Where(b => b.Civic == null).ToList(); GD.Print($"day {d}: {c.Population:N0} people, {c.Jobs:N0} jobs, out of work {c.Unemployment:P1}, open jobs {c.OpenJobs:0}, empty buildings {l.Count(b => b.State == BuildState.Abandoned)}, being built {l.Count(b => b.State == BuildState.Construction)}, homes full {l.Where(b => b.IsHome && b.State == BuildState.Active).Select(b => b.Occupancy).DefaultIfEmpty().Average():P0}, work full {l.Where(b => !b.IsHome && b.State == BuildState.Active).Select(b => b.Occupancy).DefaultIfEmpty().Average():P0}, content {c.Rating:0}, notices {told}, {w.Elapsed.TotalSeconds:0} s"); GD.Print("     " + string.Join("  ", Enumerable.Range(0, (int)Dev.Count).Select(k => $"{Lots.DevShort[k]} {c.Demand[k]:+0;-0}/{c.Supply[k]:0}{(c.Capped[k] ? "!" : "")}"))); told = 0; }
        Say(); for (; d < days && w.Elapsed.TotalSeconds < max;) { c.StepDay(); d++; if (d % 3 == 0) c.TrafficNow(); if (d % every == 0) Say(); } if (d % every != 0) Say(); GD.Print($"{(c.Population > p0 * 0.96f ? "ok  " : "BAD ")} the city holds   {p0:N0} to {c.Population:N0} people in {d} days");
    }
}