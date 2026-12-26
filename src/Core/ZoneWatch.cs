using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// Speaks up when the player has zoned an area and nothing at all gets built there: a message with the reason that keeps most of its plots empty (City.WhyEmpty, the same words as the panel of an empty plot),
/// and the place, so a click goes there. Only for what the player painted since the city was opened; nothing here changes the city, and nothing is saved.
/// </summary>
public sealed partial class City
{
    sealed class Painted { public Zone Zone; public string Name, Street; public double Day; public int Tries; public readonly HashSet<Vector2> At = new(); }
    readonly List<Painted> _painted = new(); /// <summary>Days builders get before anybody asks.</summary>
    public const double ZoneWait = 24;

    /// <summary>The player has just given these plots a zone. Strokes of a brush on one day and one street count as one area.</summary>
    public void WatchZone(IEnumerable<ZoneCell> cells, Zone z, string name)
    {
        if (z is Zone.None or Zone.Civic) return;
        foreach (var g in cells.Where(c => c.Zone == z && c.B == null && c.St.At(c.Col, 0) == c).GroupBy(c => c.St.E.Name ?? ""))
        {
            var p = _painted.FirstOrDefault(p => p.Zone == z && p.Street == g.Key && p.Tries == 0 && Day - p.Day < 2); if (p == null) { _painted.Add(p = new() { Zone = z, Name = name, Street = g.Key, Day = Day }); if (_painted.Count > 40) _painted.RemoveAt(0); }
            foreach (var c in g) p.At.Add(c.C);
        }
    }

    /// <summary>Once a day: at most one area is looked at, so it costs nothing worth counting.</summary>
    internal void AskAboutZones()
    {
        int i = _painted.FindIndex(p => Day - p.Day >= ZoneWait); if (i < 0) return; var a = _painted[i]; _painted.RemoveAt(i);
        var now = a.At.Select(q => Zones.CellAt(q)).Where(c => c != null && c.Zone == a.Zone).Distinct().ToList(); if (now.Count == 0 || now.Any(c => c.B != null)) return; // zoned again, or something has begun
        int step = Math.Max(1, now.Count / 5); var said = new List<(ZoneCell c, PlotAnswer a)>(); for (int k = step / 2; k < now.Count && said.Count < 5; k += step) if (WhyEmpty(now[k]) is { } w) said.Add((now[k], w)); if (said.Count == 0) return;
        if (said.Any(x => x.a.Open) && a.Tries < 2) { a.Tries++; a.Day = Day; _painted.Add(a); return; } // it could start any day: give it more time
        var most = said.GroupBy(x => (x.a.Dev, x.a.Bar)).OrderByDescending(g => g.Count()).First().First(); string what = most.a.What; int dot = what.IndexOf(". ", StringComparison.Ordinal); if (dot > 0) what = what[..(dot + 1)];
        string text = $"Nothing has been built on the plots you zoned for {a.Name}{(a.Street == "" ? "" : " on " + a.Street)}. {what} Click an empty plot there to see what helps."; ZoneSaid = text; Say(text, 0, new Vector3(most.c.C.X, Hf.Sample(most.c.C.X, most.c.C.Y), most.c.C.Y));
    }
    /// <summary>The last of these messages, for tests.</summary>
    internal string ZoneSaid;
}