using System;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>What a price for lifts does in a saved city: how many walk, ride and drive, riders on each kind of line, traffic. The same city with the old lift (15 minutes, no money) and with the new one. --city file --turns 5</summary>
public partial class LiftFare : Node3D
{
    public override void _Ready()
    {
        int bad = 0; try
        {
            string file = ShotRig.Arg("city"); int turns = int.Parse(ShotRig.Arg("turns", "5")); var got = new (float w, float r, float d, float riders, double cars, float q, float commute)[2]; for (int k = 0; k < 2; k++)
            {
                City.OldLift = k == 0; var c = SaveGame.Load(file); for (int i = 0; i < turns; i++) c.TrafficNow(); c.SetHour(17); c.WarmUp(); var t = c.Traffic; double full = c.Lines.Count > 0 ? c.Lines.Average(l => l.Riders) : 0; got[k] = (t.WalkShare, t.BusShare + t.RailShare, t.CarShare, c.RailRiders, c.Net.Edges.Values.Sum(e => (double)e.TotalCars * e.Length), c.Net.Edges.Values.Sum(e => e.Queue[0] + e.Queue[1]) * Junctions.Real, t.AvgCommuteMin);
                GD.Print($"   {(k == 0 ? "old" : "new")}: walk {t.WalkShare * 100:0.0}%, bus {t.BusShare * 100:0.0}%, rail {t.RailShare * 100:0.0}%, drive {t.CarShare * 100:0.0}%; {c.Lines.Count} lines with {full:0} riders each on average, most {c.Lines.Select(l => l.Riders).DefaultIfEmpty(0).Max():0}; {got[k].cars / 1e6:0.00} million car meters, {got[k].q:0} wait at 5 pm, {t.AvgCommuteMin:0.0} min to work");
            }
            void Check(string n, bool ok) { if (!ok) bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}"); } Check("fewer drive, or as many", got[1].d <= got[0].d + 0.001f); Check("more ride or walk", got[1].r + got[1].w >= got[0].r + got[0].w - 0.001f); Check("no landslide", got[1].d > got[0].d - 0.12f);
        }
        catch (Exception e) { bad++; GD.Print("BAD  stopped: " + e); } finally { City.OldLift = false; } GD.Print(bad == 0 ? "LIFTS GOOD" : $"{bad} PROBLEMS"); GetTree().Quit();
    }
}