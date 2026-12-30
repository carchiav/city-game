using System;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Part of RealCity: the signs over the streets where they really hang. Coordinates of the first map, taken from the junction each one stands at; a sign goes over the nearest piece of a street it fits, a little way off the junction itself.</summary>
public partial class RealCity
{
    static readonly (Look Look, float X, float Z, string Street)[] Signs =
    {
        (Look.SgEncinitas, -7081, -32176, "Coast Highway"), (Look.SgCarlsbad, -12392, -44640, "Carlsbad Boulevard"), (Look.SgNorthPark, 8152, 877, "University"), (Look.SgNormalHeights, 8980, -775, "Adams"), (Look.SgHillcrest, 5362, 891, "University"),
        (Look.SgKensington, 10388, -763, "Adams"), (Look.SgUniversity, 6656, 88, "Park Boulevard"), (Look.SgGaslamp, 5352, 5462, "5th"), (Look.SgLittleItaly, 4590, 3672, "India"), (Look.SgBoulevard, 6692, 122, "El Cajon"),
        (Look.SgBarrio, 6646, 6330, "Chicano"), (Look.SgOldTown, 2036, 342, "San Diego Avenue"), (Look.SgConvoy, 5866, -7580, "Convoy"), (Look.SgEscondido, 12315, -40238, "Grand"), (Look.SgThirdAvenue, 12958, 13040, "3rd"),
        (Look.SgElCajon, 23922, -4273, "Main"), (Look.SgLaMesa, 18618, -960, "La Mesa"), (Look.SgVista, -2308, -49366, "Santa Fe"), (Look.SgPointLoma, 440, 1350, "Rosecrans")
    };
    void StreetSigns()
    {
        var o = new Vector2(W.TX, W.TZ) * W.Tile; int n = 0; foreach (var (look, x, z, street) in Signs)
        {
            var p = new Vector2(x, z) - o; if (!W.Inside(p.X, p.Y, 60) || _c.Net.HasSign(look)) continue; (RoadEdge e, float s) best = default; float least = 1e9f; string why = "no street near by";
            foreach (var e in _c.Net.EdgesIn(new Rect2(p, Vector2.Zero).Grow(150))) for (float s = 6; s < e.Length - 6; s += 4) { float d = e.C.At(s).DistanceTo(p) + ((e.Name ?? "").Contains(street, StringComparison.OrdinalIgnoreCase) ? 0 : 90); if (d >= least || d > 240) continue; if (_c.WhyNoSign(e, s, look) is { } no) { if (d < 60) why = no; continue; } least = d; best = (e, s); }
            if (best.e == null || _c.AddSign(best.e, best.s, look) != null) { GD.Print($"BAD  no place for {Special.Of(look).Name} at {p.Round()}: {why}"); continue; } n++; GD.Print($"   {Special.Of(look).Name} over {best.e.Name} ({best.e.T.Kind}) at {best.e.C.At(best.s).Round()}, {best.e.C.At(best.s).DistanceTo(p):0} m from its spot");
        }
        Say($"{n} signs over streets");
    }
}
