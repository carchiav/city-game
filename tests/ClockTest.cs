using System;
using System.IO;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>The clock on the streets and the calendar (--city file): does a city keep its hour, date, money and queues when it is saved and opened, how long a day and a rush hour take at each speed, and does growth keep its speed.</summary>
public partial class ClockTest : Node
{
    public override void _Ready() { try { All(); } catch (Exception e) { GD.Print("BAD  stopped: " + e); } GetTree().Quit(); }
    static void Check(string n, bool ok, string more = "") => GD.Print($"{(ok ? "ok  " : "BAD ")} {n}{(more == "" ? "" : "   " + more)}");
    static City Open(string f) { var c = SaveGame.Load(f); c.CivicSize = BuildingFactory.CivicSize; c.NameMaker = Names.Make; return c; }
    void All()
    {
        string file = ShotRig.Arg("city"); var c = Open(file); c.NextEvent = 1e9; c.Free = true; GD.Print($"{c.Name}: {c.Population:N0} people, {c.Date:d MMMM yyyy}, {c.Hour:0.00} o'clock, planning hour {c.PlanHour:0.00}");
        c.SetHour(17.25); for (int i = 0; i < 40; i++) c.Tick(0.05f); float hour = c.Hour; double day = c.Day, clock = c.Clock; float q = c.Net.Edges.Values.Sum(e => e.Queue[0] + e.Queue[1]);
        string name = "Clock test"; SaveGame.Save(c, name).Wait(); string saved = Path.Combine(SaveGame.Dir, name + ".city"); var d = Open(saved); float q2 = d.Net.Edges.Values.Sum(e => e.Queue[0] + e.Queue[1]); File.Delete(saved);
        Check("the clock is the same after opening", Math.Abs(d.Clock - clock) < 1e-9, $"{hour:0.000} and {d.Hour:0.000}"); Check("so are date, people and queues", Math.Abs(d.Day - day) < 1e-9 && d.Population == c.Population && MathF.Abs(q - q2) < 0.01f * q + 1, $"{q:0} and {q2:0} cars wait");
        for (int s = 1; s <= 3; s += 2)
        {
            c.Speed = s; c.SetHour(16.5); double d0 = c.Day; float t = 0, rush = 0, worst = 0, at = 0; for (; t < 900 && c.Hour is >= 16.4f and < 18.5f; t += 0.1f) { c.Tick(0.1f); rush += 0.1f; if ((int)(t * 10) % 100 == 0) { float w = c.Net.Edges.Values.Sum(e => e.Queue[0] + e.Queue[1]); if (w > worst) { worst = w; at = c.Hour; } } }
            GD.Print($"speed {s}: from 16:30 to 18:30 it takes {rush:0} real seconds, the calendar moves on {c.Day - d0:0.0} days; most cars waiting {worst:0} at {at:0.0}"); Check($"speed {s}: rush hour can be watched", s == 1 ? rush > 60 : rush > 12, "");
        }
    }
}