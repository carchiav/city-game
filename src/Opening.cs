using System;
using System.Diagnostics;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>How far a city is that opens behind the loading screen. Nobody sees those frames, so everything that draws the city may take much longer in each, and the whole wait gets shorter.</summary>
public static class Opening
{
    /// <summary>Read: from the file. Build: streets and buildings; trees and ground wait, because every lot still changes them. Yards: all lots stand, now what lies around them.</summary>
    public enum Step { No, Read, Build, Yards }
    public static volatile Step Now; public static bool On => Now != Step.No;
    /// <summary>Milliseconds a view may work in one frame behind the screen.</summary>
    public const double Room = 60;
    /// <summary>For a city that is still on its way from another computer: what to say, null once all of it is there, and how much has come.</summary>
    public static Func<(string say, float share)> Coming;
}

public partial class Game
{
    /// <summary>Seconds after which the screen goes in any case, and seconds in which nothing got further.</summary>
    const double LongestWait = 75, Stuck = 8, /* seconds for the cars at the very end */ MostForCars = 2.5;

    /// <summary>Makes the city on another thread while the bar moves. How long that takes is a guess from what most cities need.</summary>
    async Task<City> Read(Func<City> make, string say)
    {
        Opening.Now = Opening.Step.Read; Crew.Help(); var sw = Stopwatch.StartNew(); SaveGame.Met = Draft; var job = Task.Run(make);
        var coming = Opening.Coming; Opening.Coming = null; _share = 0; while (!job.IsCompleted) { if (coming?.Invoke() is { say: { } far } x) { Hud.Loading(far, _share = Math.Max(_share, 0.45f * x.share)); sw.Restart(); } else if (coming != null) Hud.Loading(say, Math.Max(_share, 0.45f + 0.05f * (1 - MathF.Exp(-(float)sw.Elapsed.TotalSeconds / 2)))); else Hud.Loading(say, _share = 0.5f * (1 - MathF.Exp(-(float)sw.Elapsed.TotalSeconds / 3.5f))); await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
        return await job;
    }
    float _share;
    /// <summary>The shapes of the buildings are made while the rest of the file is still being read. Not when the houses of the city on screen look different: its own would go.</summary>
    static void Draft(City c, System.Collections.Generic.List<Building> all) { if (Opening.Now != Opening.Step.Read) return; if (I.City == null) BuildingFactory.Style = c.Here.Climate; if (c.Here.Climate == BuildingFactory.Style) foreach (var b in all) BuildingFactory.Shape(b.Shape); }

    /// <summary>Keeps the loading screen until streets, buildings and the yards near the camera are there.</summary>
    async Task Settle()
    {
        Opening.Now = Opening.Step.Build; var sw = Stopwatch.StartNew(); double moved = 0; float from = _share, streets = 1, lots = 1, yards = 1, best = 0;
        while (sw.Elapsed.TotalSeconds < LongestWait && sw.Elapsed.TotalSeconds - moved < Stuck)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); int s = Roads.Waiting + Tracks.Waiting, b = Blds.Waiting + Crew.Waiting, y = Yards.Near; streets = Math.Max(streets, s); lots = Math.Max(lots, b); yards = Math.Max(yards, y);
            if (Opening.Now == Opening.Step.Build && s + b == 0) Opening.Now = Opening.Step.Yards; if (!City.Counted) City.PumpTraffic(); /* the routes too, or the first seconds would show streets without cars */ if (s + b + y == 0 && (City.Counted || City.Net.Edges.Count == 0)) break;
            float done = 0.15f * (1 - s / streets) + 0.6f * (1 - b / lots) + 0.25f * (1 - y / yards); if (done > best) { best = done; moved = sw.Elapsed.TotalSeconds; } _share = from + (1 - from) * best; Hud.Loading(s > streets / 2 ? "Laying the streets" : s + b > 0 ? "Putting up the buildings" : "Planting the yards", _share);
        }
        City.ClearMouths(1000); Hud.Loading("Getting traffic moving", 1); var cars = Stopwatch.StartNew(); /* nobody should see roads without cars in the first seconds, or a jam that is still coming together. The city stands still meanwhile */
        for (int i = 0; i < 90 && cars.Elapsed.TotalSeconds < MostForCars; i++) { Rig.Step(0.001f); Life.Step(0.02f, Rig.ShownFocus, Rig.Cam.GlobalPosition, Rig.Shown, Gfx.Night); Far.Step(0.02f, Life.Moved, new Vector2(Rig.ShownFocus.X, Rig.ShownFocus.Z), Life.Real, false); if (i > 2 && Life.AllThere) break; await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
        /* What reading the file left behind goes now, while nobody looks: a third of all the memory the game holds. */ if (City.Net.Edges.Count > 5000) GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, true, true);
        /* A very big city has millions of things in memory. Cleaning up may work beside the game but not stop it: once in a while that took five seconds. */ System.Runtime.GCSettings.LatencyMode = City.Net.Edges.Count >= City.BigFrom ? System.Runtime.GCLatencyMode.SustainedLowLatency : System.Runtime.GCLatencyMode.Interactive;
        Opening.Now = Opening.Step.No; Hud.Loading("Planting the yards", 1); for (int i = 0; i < 2; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); // trees and ground once, with all of it
    }
}