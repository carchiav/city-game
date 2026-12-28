using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// Lots that fill up while somebody watches them. The clock runs several times faster than the cars drive, so those who come by chance are far too few to fill an office lot in one morning.
/// Whoever is missing by the parking equations is sent out for it, on a trip that ends there, from the nearest street that is not in the picture. The other way around, nobody leaves a lot that should be fuller.
/// </summary>
public partial class Life
{
    /// <summary>For tests: lots fill only by chance, as up to 7.0.</summary>
    public static bool OldLots; /// <summary>How many places of a lot should be taken now, how many are, and how many there are.</summary>
    readonly Dictionary<int, (float due, int there, int all)> _lotUse = new(); readonly Dictionary<int, int> _bound = new(); readonly List<(int id, float lack)> _empty = new(); double _lotsNext;
    void CountLot(Building b, List<Bay> l, float fill) { int n = 0; foreach (var x in l) if (x.Taken) n++; _lotUse[b.Id] = (fill * l.Count, n, l.Count); }
    /// <summary>Whether this lot has too few cars for the hour, so that nobody should leave it.</summary>
    bool TooEmpty(int lot) => !OldLots && _lotUse.TryGetValue(lot, out var u) && u.all >= 4 && u.there < u.due - 0.5f;
    void FillLots(int maxCars, Vector2 at, float reach, Vector3 cam, float move)
    {
        if (OldLots || (_lotsNext -= move) > 0) return; _lotsNext = 2; if (_lotUse.Count == 0 || Cars.Count >= maxCars || GetViewport()?.GetCamera3D() is not { } view) return;
        bool Shown(Vector3 p) => p.DistanceTo(cam) < 600 && view.IsPositionInFrustum(p);
        _bound.Clear(); foreach (var v in Cars) if (!v.Gone && v.Spot == null && v.T.To != 0) _bound[v.T.To] = _bound.GetValueOrDefault(v.T.To) + 1; /* who has a place already is counted as standing there */
        _empty.Clear(); foreach (var (id, u) in _lotUse) { if (u.all < 4) continue; int come = _bound.GetValueOrDefault(id); float lack = u.due - u.there - come; if (lack >= 1 && come < 3 + u.all / 12) _empty.Add((id, lack / u.all)); } if (_empty.Count == 0) return; _empty.Sort((a, b) => b.lack.CompareTo(a.lack));
        int sent = 0; for (int k = 0; k < _empty.Count && k < 12 && sent < 3; k++)
        {
            if (!_c.Buildings.TryGetValue(_empty[k].id, out var b) || b.Edge == null || !Shown(new Vector3(b.Center.X, b.Y, b.Center.Y))) continue; if (TripTo(b) is not { } t) continue;
            // The last street before the lot that is out of the picture.
            for (int i = t.Edges.Length - 1; i >= 0; i--)
            {
                if (!_c.Net.Edges.TryGetValue(t.Edges[i], out var e) || e.T.Fast) break; if (Flat(e.Pos(e.Length / 2)).DistanceTo(at) > reach) break; if (e.Length < 25 || Shown(e.Pos(0)) || Shown(e.Pos(e.Length / 4)) || Shown(e.Pos(e.Length / 2)) || Shown(e.Pos(e.Length * 3 / 4)) || Shown(e.Pos(e.Length))) continue;
                if (AddCar(e, t.Dirs[i], _c.Traffic.CarTrips, false, false, 0, false, t)) { sent++; break; }
            }
        }
    }
    /// <summary>Somebody whose way ends at this building, or else somebody who drives past it: then this is where they work, or live.</summary>
    Trip TripTo(Building b)
    {
        if (!_c.Traffic.CarTrips.TryGetValue(b.Edge.Id, out var l) || l.Count == 0) return null; int side = City.SideWay(b), start = _r.Next(l.Count); Trip past = null; int at = 0; for (int k = 0; k < l.Count && k < 400; k++)
        {
            var t = l[(start + k) % l.Count]; if (t.Mode != Mode.Car || t.Through) continue; if (t.To == b.Id && t.Edges.Length > 1) return t; if (past != null || t.From == 0) continue; int j = Array.LastIndexOf(t.Edges, b.Edge.Id); if (j < 1 || side >= 0 && side != t.Dirs[j] || t.Back != b.IsHome) continue; past = t; at = j;
        }
        return past == null ? null : new Trip { From = past.From, To = b.Id, Wealth = past.Wealth, Mode = Mode.Car, Purpose = past.Purpose, Back = past.Back, Weight = past.Weight, Edges = past.Edges[..(at + 1)], Dirs = past.Dirs[..(at + 1)], Meters = past.Meters, Seconds = past.Seconds, Sided = true };
    }
}