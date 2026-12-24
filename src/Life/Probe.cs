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
    /// <summary>Starts a trip from a parked car of its building, if one is there and the way is free.</summary>
    public bool Leave(Trip t, Person p) => _c.Net.Edges.TryGetValue(t.Edges[0], out var e) && PullOut(e, t, p, VehicleKind.Sedan);
    readonly Dictionary<int, HashSet<(int, int)>> _solid = new();
    /// <summary>Whether something of the building or its garden stands at this spot between knee and shoulder height. For straight lots.</summary>
    public bool Solid(Building b, Vector2 at)
    {
        if (!_solid.TryGetValue(b.Id, out var s))
        {
            _solid[b.Id] = s = new(); var a = BuildingFactory.GetNow(b.Shape).Near.SurfaceGetArrays(0); var v = a[(int)Mesh.ArrayType.Vertex].AsVector3Array(); var ix = a[(int)Mesh.ArrayType.Index].AsInt32Array(); for (int i = 0; i + 2 < ix.Length; i += 3)
            {
                var p = new[] { v[ix[i]], v[ix[i + 1]], v[ix[i + 2]] }; if (p.Max(q => q.Y) < 0.6f || p.Min(q => q.Y) > 1.4f) continue; int n = Math.Clamp((int)(Math.Max(p[0].DistanceTo(p[1]), Math.Max(p[1].DistanceTo(p[2]), p[2].DistanceTo(p[0]))) / 0.12f), 1, 700); for (int j = 0; j <= n; j++) for (int k = 0; k <= n - j; k++) { var q = p[0] + (p[1] - p[0]) * j / n + (p[2] - p[0]) * k / n; if (q.Y > 0.6f && q.Y < 1.4f) s.Add(((int)MathF.Floor(q.X * 5), (int)MathF.Floor(q.Z * 5))); }
            }
        }
        var l = b.Xform().AffineInverse() * new Vector3(at.X, b.Y, at.Y); return s.Contains(((int)MathF.Floor(l.X * 5), (int)MathF.Floor(l.Z * 5)));
    }
}
