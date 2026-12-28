using System;
using Godot;

namespace CityGame;

/// <summary>What the kinds of city center mean for a zone, in words for the zoning tray and for the label at the pointer. The rules themselves are in Levels.cs (FloorsAt, TownAllowed, NearCenter, InnerRing).</summary>
public sealed partial class City
{
    /// <summary>Zones that put their cars into a garage below in the circle and the ring of a center.</summary>
    static bool Digs(Zone z) => z is Zone.ResMed or Zone.ComMed or Zone.OffMed;

    /// <summary>Which kinds of city center change what is built in a zone, and how. Null for no zone.</summary>
    public string CenterRule(Zone z)
    {
        if (z is Zone.None or Zone.Civic) return null; int F(CenterKind k) => Mathf.RoundToInt(Peak * Height(k)); string all = $"Main downtown up to about {F(CenterKind.Downtown)} floors, Satellite hub {F(CenterKind.Hub)}, Suburban center {F(CenterKind.Suburban)}, Custom center as tall as you say";
        if (HighRise(z)) return Centers.Count == 0 ? $"City centers: all four kinds. This city has none yet, so high-rises can go anywhere. Once it has one, they only go inside a circle: {all}." : $"City centers: only inside the circle of one, any kind. {all}, tallest in the middle.";
        if (z == Zone.ResHigh) return "City centers: works anywhere. Inside the circle of any kind it grows taller, most in a Main downtown, less in a Satellite hub, least in a Suburban center. A Custom center follows its own curve. In the inner half of the dashed ring it grows a size taller.";
        if (Digs(z)) return "City centers: works anywhere. Inside the circle or the dashed ring of any kind, bigger buildings park in a garage below."; return "City centers: none of them changes this zone. It is the same everywhere.";
    }
    /// <summary>The same for one spot, in a few words. Null where no center has anything to say about this zone.</summary>
    public string CenterHere(Zone z, Vector2 p)
    {
        if (Centers.Count == 0 || z is Zone.None or Zone.Civic) return null; int near = -1; float best = 99; for (int i = 0; i < Centers.Count; i++) { float d = Centers[i].Away(p); if (d < best) { best = d; near = i; } }
        var c = Centers[near]; string name = Center.Name(c.Kind); if (HighRise(z) || z == Zone.ResHigh) { if (FloorsAt(p, PeakOf(Math.Min(8, StageCap(Population) + 2)), false) is { } f) return c.Form != null && best <= 1 ? $"{name}: up to {Units.Meters(c.Form.Roof(best))} here" : $"{name}: about {Mathf.RoundToInt(z == Zone.ResHigh ? Math.Min(f, 30) : f)} floors here"; if (HighRise(z)) return null; return InnerRing(p) ? $"Ring of a {name}: a little taller here" : null; }
        return Digs(z) && NearCenter(p) ? $"{(best <= 1 ? "" : "Ring of a ")}{name}: garages below" : null;
    }
}