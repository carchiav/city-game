using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using Godot;

namespace CityGame;

/// <summary>
/// Whether a city still grows to the last digit as before, and what each step of a day takes. --city file --days 4: a day at a time with a traffic count after each, and a check sum of everything the equations made:
/// two versions of the game that print the same sums have worked out the same city. --big 2000: treats a smaller city as a very big one. --save 1: goes through a saved game in the middle.
/// </summary>
public partial class DaySum : Node
{
    public override void _Ready() { try { Go(); } catch (Exception e) { GD.Print("BAD  " + e); } GetTree().Quit(); }
    ulong _h; void Mix(ulong x) { _h = (_h ^ x) * 1099511628211UL; _h ^= _h >> 29; } void F(float x) => Mix((uint)BitConverter.SingleToInt32Bits(x)); void All(ReadOnlySpan<float> a) { foreach (float x in a) F(x); } string Sum(Action a) { _h = 14695981039346656037UL; a(); return $"{_h & 0xffffffff:x8}"; }
    void Go()
    {
        City.NoRest = true; if (ShotRig.Arg("big") is { Length: > 0 } bf) City.BigFrom = int.Parse(bf); var c = SaveGame.Load(ShotRig.Arg("city")); c.CivicSize = BuildingFactory.CivicSize; GD.Print($"{c.Net.Edges.Count} pieces, {c.Buildings.Count} buildings, {c.Hoods.Count} neighborhoods, {c.Population:N0} people");
        var all = new Dictionary<string, List<double>>(); City.Timed = (w, ms) => { lock (all) { if (!all.TryGetValue(w, out var l)) all[w] = l = new(); l.Add(ms); } }; c.TrafficNow(); int days = int.Parse(ShotRig.Arg("days", "4"));
        for (int d = 0; d < days; d++)
        {
            var sw = Stopwatch.StartNew(); c.StepDay(); double ms = sw.Elapsed.TotalMilliseconds; if (ShotRig.Arg("count", "1") != "0") c.TrafficNow(); if (ShotRig.Arg("save") != "" && d == days / 2) { c = SaveGame.FromBytes(SaveGame.Bytes(c)); c.CivicSize = BuildingFactory.CivicSize; }
            string b = Sum(() => { foreach (var x in c.Buildings.Values) { Mix((ulong)x.Id); Mix((ulong)x.State); F(x.Occupancy); F(x.Education); F(x.Desirability); F(x.Commute); F(x.Users); F(x.Places); F(x.Age); F(x.Progress); All(x.Schooled); All(x.Taught); Mix(x.Powered ? 1u : 0); Mix(x.Watered ? 1u : 0); } }),
                m = Sum(() => { foreach (var a in new[] { c.LandValue, c.Air, c.Noise, c.Crime, c.CovPolice, c.CovFire, c.CovHealth, c.CovSchool, c.CovHigh, c.CovCollege, c.CovCulture, c.CovPark }) All(a); }),
                h = Sum(() => { foreach (var x in c.Hoods) { Mix((ulong)x.Id); Mix((ulong)x.Edges.Count); F(x.Center.X); F(x.Center.Y); F(x.Span); All(x.Pop); All(x.Workers); All(x.Offered); All(x.Supply); All(x.Want); All(x.Bar); All(x.Room); All(x.Staffed); All(x.Need); F(x.Education); F(x.Land); F(x.Kids); F(x.InSchool); } }),
                r = Sum(() => { foreach (var x in c.Net.Edges.Values) { Mix((ulong)(x.Hood?.Id ?? -1)); All(x.Cars); All(x.Trucks); All(x.Walkers); All(x.Queue); All(x.Blocked); F(x.Jobless); F(x.CommuteMin); F(x.Drives); F(x.Bays); Mix((ulong)x.Comp); } }),
                t = Sum(() => { All(c.Demand); All(c.DemandBar); All(c.Supply); F(c.PowerUsed); F(c.PowerMade); F(c.WaterUsed); F(c.GarbageMade); F(c.GarbageLoad); F(c.Education); F(c.Health); F(c.Rating); F(c.Unemployment); Mix(BitConverter.DoubleToUInt64Bits(c.Money)); foreach (var s in c.Stops) { Mix((ulong)s.Id); F(s.On); F(s.Off); } });
            GD.Print($"day {d + 1}: buildings {b}  maps {m}  neighborhoods {h}  roads {r}  sums {t}   {c.Population:N0} people, {c.Buildings.Count} buildings, {c.Hoods.Count} neighborhoods, {ms:0} ms");
        }
        if (ShotRig.Arg("times") != "") foreach (var (w, l) in all.OrderByDescending(x => x.Value.Max()).Take(46)) { l.Sort(); GD.Print($"   {w,-32} {l[l.Count / 2],8:0.0} ms, worst {l[^1],8:0.0}, {l.Count,5} times"); }
    }
}
