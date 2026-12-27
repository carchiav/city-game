using System;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Parking in the neighborhoods next door: how many drivers find no place, with the walk of 6.1.2 and with the one of now, and what the search costs. --city file --turns 4</summary>
public partial class ParkFarTest : Node3D
{
    public override void _Ready()
    {
        int bad = 0; try
        {
            int turns = int.Parse(ShotRig.Arg("turns", "4")); var got = new (double lack, int hoods, float search, float drive)[2]; for (int k = 0; k < 2; k++)
            {
                City.OldParking = k == 0; var c = SaveGame.Load(ShotRig.Arg("city")); for (int i = 0; i < turns; i++) c.TrafficNow(); var l = c.Net.Edges.Values.Where(e => !e.T.IsPath).ToList(); got[k] = (l.Sum(e => (double)City.ParkLack(e) * e.TotalCars) / Math.Max(1, l.Sum(e => (double)e.TotalCars)), c.Hoods.Count(h => c.FactsOf(h).Lack > 0.05f), l.Average(e => e.ParkSearch), c.Traffic.CarShare);
                GD.Print($"   {(k == 0 ? "old" : "new")}: no place for {got[k].lack * 100:0.00}% (by traffic), {got[k].hoods} of {c.Hoods.Count} neighborhoods short of places, search {got[k].search:0.0} s on average, {got[k].drive * 100:0.0}% drive");
            }
            void Check(string n, bool ok) { if (!ok) bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}"); } Check("fewer drivers find nothing", got[1].lack <= got[0].lack); Check("fewer neighborhoods are short", got[1].hoods <= got[0].hoods); Check("driving hardly changes", Math.Abs(got[1].drive - got[0].drive) < 0.02f);
        }
        catch (Exception e) { bad++; GD.Print("BAD  stopped: " + e); } finally { City.OldParking = false; } GD.Print(bad == 0 ? "PARKING GOOD" : $"{bad} PROBLEMS"); GetTree().Quit();
    }
}