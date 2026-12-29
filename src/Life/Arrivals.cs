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
    void CountLot(Building b, List<Bay> l, float fill)
    {
        int n = 0; foreach (var x in l) if (x.Taken) n++; if (!OldLots && !b.IsHome && b.Civic == null) fill += 0.75f * b.Occupancy * (City.DayAt(_c.Hour + UnderWay) - _c.Daytime); /* whoever sets out now is there when the clock has gone on */ _lotUse[b.Id] = (fill * l.Count, n, l.Count);
    }
    /// <summary>How far the clock goes on, in hours, while somebody drives the last streets to a lot and parks: about 80 seconds behind the wheel.</summary>
    float UnderWay { get { int k = Math.Clamp(_c.Speed, 1, City.Fastest) - 1; return 80 / Pace[k] / (City.MonthSeconds[k] * City.LongDay / 24); } }
    /// <summary>Whether this lot has too few cars for the hour, so that nobody should leave it.</summary>
    bool TooEmpty(int lot) => !OldLots && _lotUse.TryGetValue(lot, out var u) && u.all >= 4 && u.there < u.due - 0.5f;
    /// <summary>How many cars may be under way for the lots alone, on top of all others: the streets are always as full as the settings allow, and then nobody would ever come.</summary>
    static int ForLots => Gfx.Preset switch { GfxPreset.Low => 24, GfxPreset.Medium => 50, GfxPreset.High => 110, _ => 180 };
    readonly HashSet<Car> _lotCars = new(); /// <summary>For tests: how many were sent to lots and out of them, and what kept others from it.</summary>
    public static readonly SortedDictionary<string, int> LotWhy = new(); static void Lot(string s) => LotWhy[s] = LotWhy.GetValueOrDefault(s) + 1;
    void FillLots(Vector2 at, float reach, Vector3 cam, float move)
    {
        if (OldLots || (_lotsNext -= move) > 0) return; _lotsNext = 1.5; _lotCars.RemoveWhere(v => { bool end = v.Gone || v.T.To == 0; if (end && _c.Buildings.TryGetValue(v.T.To, out var g) && _lotUse.ContainsKey(g.Id)) Lot(v.Spot == null ? $"end: no place, {(v.Gave > 0 ? "gave up" : "gone")}" : v.Spot.LotId == g.Id ? "end: in the lot" : v.Spot.LotId != 0 ? "end: another lot" : "end: kerb"); return end; }); if (_lotUse.Count == 0 || GetViewport()?.GetCamera3D() is not { } view) return;
        int room = ForLots - _lotCars.Count; if (room <= 0) { Lot("enough under way"); return; } bool Shown(Vector3 p) => p.DistanceTo(cam) < 600 && view.IsPositionInFrustum(p);
        _bound.Clear(); foreach (var v in Cars) if (!v.Gone && v.Spot == null && v.T.To != 0 && _lotUse.ContainsKey(v.T.To) && _c.Buildings.TryGetValue(v.T.To, out var goal) && Flat(v.Pos).DistanceTo(goal.Center) < 500 /* the others are minutes away */) _bound[v.T.To] = _bound.GetValueOrDefault(v.T.To) + 1; /* who has a place already is counted as standing there */
        _empty.Clear(); _full.Clear(); foreach (var (id, u) in _lotUse)
        {
            if (u.all < 4) continue; int come = _bound.GetValueOrDefault(id); float lack = u.due - u.there - come; bool fill = lack >= 1 && come < 4 + u.all / 5, clear = u.there - u.due >= 1; if (!fill && !clear || !_c.Buildings.TryGetValue(id, out var b) || b.Edge == null || !Shown(new Vector3(b.Center.X, b.Y, b.Center.Y))) continue; if (fill) _empty.Add((id, lack / u.all)); else _full.Add((id, (u.there - u.due) / u.all));
        }
        _empty.Sort((a, b) => b.lack.CompareTo(a.lack)); _full.Sort((a, b) => b.lack.CompareTo(a.lack)); room = Math.Min(room, 6);
        for (int k = 0; k < _full.Count && k < 16 && room > 0; k++) if (SendHome(_c.Buildings[_full[k].id])) { room--; Lot("sent home"); } else Lot("no gap to leave");
        for (int k = 0; k < _empty.Count && k < 16 && room > 0; k++)
        {
            var b = _c.Buildings[_empty[k].id]; string why = "no trip there"; for (int go = 0; go < 4 && why != "sent there"; go++) { if (TripTo(b) is not { } t) break; why = "every street in sight";
            // The last street before the lot that is out of the picture.
            for (int i = t.Edges.Length - 1; i >= 0; i--)
            {
                if (!_c.Net.Edges.TryGetValue(t.Edges[i], out var e) || e.T.Fast) { why = "freeway first"; break; } if (Flat(e.Pos(e.Length / 2)).DistanceTo(at) > reach) { why = "too far"; break; } if (e.Length < 25 || Shown(e.Pos(0)) || Shown(e.Pos(e.Length / 4)) || Shown(e.Pos(e.Length / 2)) || Shown(e.Pos(e.Length * 3 / 4)) || Shown(e.Pos(e.Length))) continue;
                int had = Cars.Count; if (AddCar(e, t.Dirs[i], _c.Traffic.CarTrips, false, false, 0, false, t)) { room--; if (Cars.Count > had) _lotCars.Add(Cars[^1]); why = "sent there"; break; } why = "street full"; i = Math.Min(i, t.Edges.Length); /* AddCar may have given it a shorter way round (OnItsSide) */
            } }
            Lot(why);
        }
    }
    readonly List<(int id, float lack)> _full = new();
    /// <summary>One of those who have been at this building gets into the car and drives off, as soon as there is a gap: work is over, or the shopping done.</summary>
    bool SendHome(Building b)
    {
        if (!_lotBays.TryGetValue(b.Id, out var l)) return false; int start = _r.Next(l.Count), side = City.SideWay(b); for (int k = 0; k < l.Count; k++)
        {
            var bay = l[(start + k) % l.Count]; if (!bay.Taken || bay.Since > 1e8 || bay.E == null || _clock - bay.Since < 30) continue; int way = side >= 0 ? side : bay.E.T.OneWay ? 0 : _r.Next(2);
            if (TripFrom(bay, bay.E, way, way == 0 ? bay.S : bay.E.Length - bay.S) is not { } t || Rider(t) is not { } p || !OutOf(bay, bay.E, t, p)) return false; _lotCars.Add(Cars[^1]); return true;
        }
        return false;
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