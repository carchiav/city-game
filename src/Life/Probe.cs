using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>For tests: an empty street scene with exactly the cars somebody puts there.</summary>
public partial class Life
{
    /// <summary>No traffic of its own.</summary>
    public bool Empty;
    /// <summary>Puts one car on a road of its trip, as far along as told.</summary>
    public Car Put(Person p, Trip t, VehicleKind kind, int leg, float s) { if (!_c.Net.Edges.TryGetValue(t.Edges[leg], out var e)) return null; var v = MakeCar(p, t, kind); if (v == null) return null; v.I = leg; v.Turn = TurnAhead(v); int lane = PickLane(v, e); v.Want = lane; if (!Join(v, e, v.Way, lane, s)) return null; v.V = 0; v.Lat = Side(e, v.Way, lane, s); v.Pos = Place(e, v.Way, s, v.Lat, out v.Dir); Cars.Add(v); return v; }
}
