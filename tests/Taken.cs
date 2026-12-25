using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Opens every city in a folder (--dir) and lists its transit lines: cities from before version 7 bring the lines that ran by themselves as lines of the player.</summary>
public partial class Taken : Node3D
{
    public override void _Ready()
    {
        foreach (string f in System.IO.Directory.GetFiles(ShotRig.Arg("dir"), "*.city"))
        {
            var c = SaveGame.Load(f); c.CivicSize = BuildingFactory.CivicSize; float was = c.Traffic.BusShare + c.Traffic.RailShare; for (int i = 0; i < 6; i++) c.TrafficNow();
            GD.Print($"{System.IO.Path.GetFileName(f)}: {c.Population:N0} people, {c.MyLines.Count} lines, {c.Lines.Count} run; by transit {c.Traffic.BusShare + c.Traffic.RailShare:P0}"); foreach (var l in c.MyLines) GD.Print($"   {l.Kind} {l.Name}: {l.Stops.Count} stops{(l.Loop ? ", loop" : "")}, {l.Runs?.Vehicles ?? 0} vehicles, {l.Runs?.Riders ?? 0:0} riders a day {l.Trouble}");
        }
        GetTree().Quit();
    }
}