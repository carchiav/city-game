using System;
using System.Collections.Generic;
using Godot;

namespace CityGame;

/// <summary>How many vehicles of a line are out at this hour, and how long they stand at a stop. Only what one sees: the numbers of a line are those of its rush hour, all day long.</summary>
public partial class Life
{
    readonly Dictionary<(int line, int unit), bool> _onDuty = new(); /// <summary>For tests: every vehicle is out at any hour, as up to 7.3.</summary>
    public static bool AllDay;
    /// <summary>All of them in rush hour, about two thirds at noon, a quarter at night, and always at least one.</summary>
    public static int OutAt(int vehicles, float hour)
    {
        float busy = (Junctions.At(Junctions.Out, hour) + Junctions.At(Junctions.Home, hour)) * 0.45f + Junctions.At(Junctions.Other, hour) * 0.2f; return AllDay || vehicles < 2 ? vehicles : Math.Clamp((int)MathF.Ceiling(vehicles * Math.Clamp(busy / 0.088f, 0.25f, 1) - 0.01f), 1, vehicles);
    }
    /// <summary>Whether this one is out. Those that are stay evenly spread. It only changes where nobody is looking: near the camera everybody drives on until they are out of sight.</summary>
    bool OnDuty(TransitLine l, int unit, bool seen)
    {
        int all = l.Vehicles, n = OutAt(all, _c.Hour); bool want = (unit + 1) * n / all > unit * n / all; var key = (l.Mine?.Id ?? -1 - l.Id, unit); if (_onDuty.TryGetValue(key, out bool now) && seen) return now; if (_onDuty.Count > 4000) _onDuty.Clear(); return _onDuty[key] = want;
    }
    /// <summary>Seconds at a stop with the doors open: longer the more people get on and off there at this hour.</summary>
    float Stay(TransitLine l, Stop s)
    {
        float busy = (Junctions.At(Junctions.Out, _c.Hour) + Junctions.At(Junctions.Home, _c.Hour)) * 0.45f + Junctions.At(Junctions.Other, _c.Hour) * 0.2f, people = (s.On + s.Off) * busy * Junctions.Real * l.Trip / 3600 / Math.Max(1, OutAt(l.Vehicles, _c.Hour)) * 0.5f; return Math.Clamp(6 + people * (l.Kind == TransitKind.Bus ? 1.1f : 0.5f), 7, 24); // a streetcar has more doors
    }
}