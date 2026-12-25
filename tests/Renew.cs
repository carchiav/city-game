using System;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Brings the demo city up to a new version of the game (--city file --name "Harbor Mesa" --days 12): opens it, lets it live with the new rules for some days, tidies its transit and saves it. Run this for every version that is installed.</summary>
public partial class Renew : Node3D
{
    public override void _Ready() { try { All(); } catch (Exception e) { GD.Print("BAD  stopped: " + e); } GetTree().Quit(); }
    void All()
    {
        string file = ShotRig.Arg("city"), name = ShotRig.Arg("name", "Harbor Mesa"); var c = SaveGame.Load(file); c.CivicSize = BuildingFactory.CivicSize; c.NameMaker = Names.Make; float hour = c.Hour; double money = c.Money, ev = c.NextEvent; c.NextEvent = 1e9; int was = c.Population; var said = c.MyLines.ToDictionary(l => l, l => l.Name); for (int i = 0; i < 5; i++) c.TrafficNow();
        string Transit() { var l = c.Lines; return $"{l.Count} lines, {l.Sum(x => x.Vehicles)} vehicles, {l.Sum(x => x.Riders):0} riders, {c.Traffic.BusShare + c.Traffic.RailShare:P1} of trips, fullest {(l.Count > 0 ? l.Max(x => c.CrowdOn(x).full) : 0):P0}, trouble: {string.Join(", ", c.MyLines.Where(x => x.Trouble != null).Select(x => x.Name + " " + x.Trouble))}"; }
        GD.Print($"before: {was:N0} people, {Transit()}");
        // Bus lines that hardly anybody takes only cost money.
        foreach (var l in c.MyLines.Where(l => l.Kind == TransitKind.Bus && l.Runs is { Riders: < 110 }).ToList()) { GD.Print($"   gone: {l.Name}, {l.Runs.Riders:0} riders a day"); c.DropLine(l); } foreach (var l in c.MyLines.Where(l => l.Trouble != null && !l.Paused && ShotRig.Arg("clean") == "1").ToList()) { GD.Print($"   gone: {l.Name}, {l.Trouble}"); c.DropLine(l); } c.LineChanged(); int days = int.Parse(ShotRig.Arg("days", "12")); var sw = System.Diagnostics.Stopwatch.StartNew(); for (int d = 0; d < days && sw.Elapsed.TotalSeconds < 50; d++) { c.StepDay(); if (d % 2 == 1) c.TrafficNow(); }
        for (int g = 0; g < 400 && MathF.Abs(c.Hour - hour) > 0.6f; g++) c.StepDay(); c.TrafficNow(); c.Money = Math.Max(c.Money, money); c.NextEvent = Math.Max(c.Day + 30, ev); GD.Print($"after: {c.Population:N0} people, {Transit()}; {c.Hour:0.0} o'clock, ${c.Money / 1e6:0} million"); foreach (var l in c.MyLines) GD.Print($"   {l.Kind} {l.Name}: {l.Runs?.Vehicles} vehicles, {l.Runs?.Riders:0} riders, {(l.Runs == null ? 0 : c.CrowdOn(l.Runs).full):P0} full");
        SaveGame.Save(c, name).Wait(); var q = SaveGame.Load(System.IO.Path.Combine(SaveGame.Dir, name + ".city")); q.UpdateLines(); GD.Print($"{(Math.Abs(q.Population - c.Population) <= c.Population / 1000 && q.MyLines.Count == c.MyLines.Count && q.MyLines.All(l => l.Trouble == null) ? "ok   saved and opens again" : "BAD  not the same after opening")}: {q.Population:N0} people, {q.MyLines.Count} lines, {System.IO.Path.Combine(SaveGame.Dir, name + ".city")}");
    }
}