using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Buildings the player pays for and puts down (no dev mode): do they fill up, keep their people and pay taxes over two years, in a city that needs them and with services? --city file</summary>
public partial class Placed : Node3D
{
    public override void _Ready()
    {
        int bad = 0; void Check(string n, bool ok, string more) { if (!ok) bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
        try
        {
            var c = SaveGame.Load(ShotRig.Arg("city")); c.Free = false; c.Money = 5e8; c.Prepare(); c.Utilities(); c.TrafficNow(); int p0 = c.Population; var mine = new List<Building>();
            foreach (var (look, stage, want) in new[] { (Look.House, 2, 6), (Look.RowHouse, 2, 6), (Look.ApartmentMid, 5, 3), (Look.ShopSmall, 1, 4), (Look.OfficeLow, 3, 3), (Look.Workshop, 2, 3) })
            {
                int n = 0; double spent = c.Money; var (w0, _, d0, _) = Lots.SizeWish(look, stage); foreach (var e in c.Net.Edges.Values.Where(e => e.T.Zonable && !e.AnyBridge && e.Length > 60).OrderBy(e => e.Id * 7919 % 997).ToArray()) { if (n >= want) break; foreach (float sd in new[] { 1f, -1f }) { if (n >= want) break; float s = e.Length / 2; var r = e.C.Right(s) * sd; var at = e.C.At(s) + r * (e.T.Half + d0 * W.Cell * 0.5f + 0.05f); float a = MathF.Atan2(-r.Y, -r.X); if (c.PlaceError(City.FreeQuad(at, a, w0, d0)) != null) continue; if (c.PlaceFree(look, stage, 2, 100 + n, at, a, w0, d0, true) is { } b) { mine.Add(b); n++; } } }
                Check($"{want} x {People.Words(look)}", n > 0 && c.Money < spent, $"{n} placed for {City.Usd(spent - c.Money)}");
            }
            Check("each has its street", mine.All(b => b.Edge != null), ""); double m0 = c.Money; float first = mine.Average(b => b.Occupancy);
            for (int d = 0; d < 730; d++) { c.StepDay(); if (d % 8 == 0) c.TrafficNow(); if (d is 60 or 365) GD.Print($"      day {d}: {mine.Where(b => c.Buildings.ContainsKey(b.Id)).Average(b => b.Occupancy) * 100:0}% full, city {c.Population:N0}, {City.Usd(c.Money)}"); }
            var left = mine.Where(b => c.Buildings.ContainsKey(b.Id)).ToList(); Check("they are all still there", left.Count == mine.Count, $"{left.Count} of {mine.Count}"); foreach (var g in left.GroupBy(b => b.Look)) GD.Print($"      {People.Words(g.Key)}: {g.Average(b => b.Occupancy) * 100:0}% full, {g.Count(b => !b.Powered)} dark, {string.Join(", ", g.Select(b => b.State).Distinct())}");
            GD.Print($"      homes that grew by themselves: {c.Buildings.Values.Where(b => b.IsHome && !b.Fixed && b.State == BuildState.Active).Average(b => b.Occupancy) * 100:0}% full"); Check("they fill up", left.Average(b => b.Occupancy) > first + 0.1f, $"{first * 100:0}% at first, {left.Average(b => b.Occupancy) * 100:0}% after two years; city {p0:N0} to {c.Population:N0}, demand homes {string.Join("/", Enumerable.Range(0, 3).Select(i => $"{c.Demand[i]:0}"))}");
        }
        catch (Exception e) { bad++; GD.Print("BAD  stopped: " + e); }
        GD.Print(bad == 0 ? "PLACED GOOD" : $"{bad} PROBLEMS"); GetTree().Quit();
    }
}
