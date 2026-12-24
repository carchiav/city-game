using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Standing cars. Every bay near the camera is known; how many are taken follows the parking equations, and cars that arrive or leave in view really use them.</summary>
public partial class Life
{
    readonly Dictionary<long, Bay> _bays = new(); readonly Dictionary<int, List<Bay>> _kerb = new(), _lotBays = new(); readonly HashSet<long> _seenBays = new(); const long LotBay = 1L << 52, YardBay = 1L << 53;
    /// <summary>Scrambles an id so that neighbors have nothing in common.</summary>
    static int Mix(long id) { ulong x = (ulong)id * 0x9E3779B97F4A7C15UL; x ^= x >> 31; x *= 0xBF58476D1CE4E5B9UL; x ^= x >> 29; x *= 0x94D049BB133111EBUL; x ^= x >> 32; return (int)(x & 0x7fffffff); }
    static VehicleKind KindOf(int h, int wealth) => (h / 1000 % 10) switch { 0 => VehicleKind.Pickup, 1 => VehicleKind.Van, 2 or 3 => VehicleKind.Suv, 4 or 5 => VehicleKind.Hatchback, 6 when wealth == 3 => VehicleKind.SportsCar, _ => VehicleKind.Sedan };

    void Park(Vector2 at, float reach, Vector3 cam)
    {
        _seenBays.Clear(); _kerb.Clear(); _lotBays.Clear(); int most = Limits.cars * 3; float day = _c.Daytime; var view = GetViewport()?.GetCamera3D();
        Bay Put(long id, Vector3 p, Vector3 d, RoadEdge e, float s, int way, float fill, int wealth, Building lot)
        {
            if (_seenBays.Count > most * 3) return null; int h = Mix(id), paint = Mix(id ^ 0x5bd1e995) % VehicleRenderer.PaintCount; bool want = h % 1000 / 1000f < fill; if (!_bays.TryGetValue(id, out var b)) _bays[id] = b = new Bay { Id = id, Taken = want, Kind = KindOf(h, wealth), Paint = (byte)paint, Since = -99 };
            // Out of sight the bays fill and empty with the hour. In sight only a driver can do that.
            else if (b.Taken != want && _clock - b.Since > 40 && (view == null || p.DistanceTo(cam) > 260 || !view.IsPositionInFrustum(p))) { b.Taken = want; b.Kind = KindOf(h, wealth); b.Paint = (byte)paint; }
            b.P = p; b.D = d; b.E = e; b.S = s; b.Way = way; _seenBays.Add(id); if (lot != null) { if (!_lotBays.TryGetValue(lot.Id, out var l)) _lotBays[lot.Id] = l = new(); l.Add(b); } else if (e != null) { if (!_kerb.TryGetValue(e.Id, out var l)) _kerb[e.Id] = l = new(); l.Add(b); } return b;
        }
        foreach (var b in _c.BuildingsIn(new Rect2(at, Vector2.Zero).Grow(reach + 60)))
        {
            if (b.State != BuildState.Active || b.Edge == null || b.Center.DistanceTo(at) > reach) continue; if (LotOf(b) is not { } lot) continue; var spots = lot.Spots; for (int k = 0; k < lot.Ways.Length; k++) _c.AddMouth(b.Id, k, b.Edge, Flat(lot.Ways[k][0]));
            // Public lots as full as the equations say, homes full at night, workplaces by day. Apartment blocks have no places of their own.
            float fill = b.Civic?.Bays > 0 ? _c.LotUse.TryGetValue(b.Id, out var u) ? Mathf.Lerp(u.night, u.day, day) : 0.05f : b.IsHome ? City.OwnBays(b) <= 0 ? 0 : Math.Min(0.95f, _c.CarsPerHome(b) * b.Homes / spots.Length) * (1 - 0.55f * day) : (0.10f + 0.75f * day * b.Occupancy);
            for (int i = 0; i < spots.Length; i++)
            {
                var (o, d, way, along) = spots[i]; long id = LotBay | (long)b.Id << 16 | (uint)i; int h = b.Id * 7919 + i * 6151; if (_bays.TryGetValue(id, out var same)) { o = same.P; d = same.D; } else if ((h & 7) == 1 && !b.IsHome) d = -d; /* a few back in */ var bay = Put(LotBay | (long)b.Id << 16 | (uint)i, o, d, b.Edge, b.EdgeS, b.EdgeSide > 0 || b.Edge.T.OneWay ? 0 : 1, fill, b.Wealth, b); if (bay == null) break; bay.LotId = b.Id; bay.Lane = way >= 0 && lot.Ways[way].Length > 1 ? lot.Ways[way] : null; bay.LaneAt = along;
            }
        }
        _c.ClearMouths(); if (Yards != null) foreach (var (q, d) in Yards.Spots(new Rect2(at, Vector2.Zero).Grow(reach))) if (Flat(q).DistanceTo(at) < reach) Put(YardBay | (long)(q.X * 4) << 20 | (long)(q.Z * 4), Settle(q, d, out var tilt), tilt, null, 0, 0, 0.15f + 0.4f * day, 2, null);
        foreach (var e in _c.Net.EdgesIn(new Rect2(at, Vector2.Zero).Grow(reach)))
        {
            if (e.T.Parking <= 0 || e.Has(RoadOpt.NoParking)) continue; e.C.Closest(at, out float dd); if (dd > reach) continue; float fill = _c.KerbUse(e); int seed = e.Id * 97; _c.KerbStops.TryGetValue(e.Id, out var stops);
            for (int side = -1; side <= 1; side += 2)
            {
                // Clear of corners, and of the lane that replaces parking before a junction.
                int way = e.T.OneWay || side > 0 ? 0 : 1; float a = e.CutA + 11, z = e.Length - e.CutB - 11; if (Lanes.Pocket(e, 0)) { if (side > 0 || e.T.OneWay || !e.T.Divided) z -= Lanes.PocketLength + Lanes.Taper - 8; } if (Lanes.Pocket(e, 1)) { if (side < 0 || !e.T.Divided) a += Lanes.PocketLength + Lanes.Taper - 8; }
                float step = e.T.Stall, lean = e.T.Slant ? (way == 0 ? 1.53f : -1.53f) : 0, first = e.T.Slant ? 0 : 3.2f; for (int i = (int)MathF.Ceiling((a + step / 2 - first) / step); ; i++)
                {
                    float s = first + i * step; if (s + step / 2 > z) break; if (e.BridgeAt(s)) continue; float lat = e.T.Slant ? e.T.Asphalt - 2.75f : e.T.Asphalt - 1.05f, along = s + lean; if (_c.Rail.Edges.Count > 0 && _c.Crossings.Any(x => x.Road == e && MathF.Abs(x.S - along) < 12)) continue; if (stops != null) { bool at_ = false; foreach (var (st, sw, half) in stops) at_ |= MathF.Abs(st.S - along) < half + 2.5f && (sw == way || e.T.OneWay); if (at_) continue; } if (e.Crash > 0 && MathF.Abs(along - e.Length / 2) < 16) continue;
                    var p = Place(e, way, way == 0 ? along : e.Length - along, e.T.OneWay ? side * lat : lat, out var d); if (e.T.Slant) { var r = new Vector3(-d.Z, 0, d.X) * (e.T.OneWay ? side : 1); d = (d * 0.5f + r * 0.866f).Normalized(); } Put((long)e.Id << 13 | (side > 0 ? 4096L : 0) | (uint)(i & 4095), p, d, e, along, way, fill, 1 + (seed + i) % 3, null);
                }
            }
        }
        if (_bays.Count > _seenBays.Count) foreach (long id in _bays.Keys.Where(k => !_seenBays.Contains(k)).ToArray()) _bays.Remove(id);
        _standing.Clear(); foreach (long id in _seenBays) if (_bays.TryGetValue(id, out var b)) _standing.Add(b); if (_standing.Count > most) { _standing.Sort((x, y) => Flat(x.P).DistanceSquaredTo(at).CompareTo(Flat(y.P).DistanceSquaredTo(at))); _standing.RemoveRange(most, _standing.Count - most); }
    }
    readonly List<Bay> _standing = new();

    /// <summary>Stands a car on uneven ground: all four wheels on or above it, nose up or down with the slope.</summary>
    Vector3 Settle(Vector3 p, Vector3 d, out Vector3 dir)
    {
        var f = new Vector2(d.X, d.Z).Normalized(); var r = new Vector2(-f.Y, f.X); var c = Flat(p); float H(Vector2 q) => _c.Hf.Sample(q.X, q.Y); float a = Math.Max(H(c + f * 1.4f + r * 0.8f), H(c + f * 1.4f - r * 0.8f)), b = Math.Max(H(c - f * 1.4f + r * 0.8f), H(c - f * 1.4f - r * 0.8f)); dir = new Vector3(f.X, (a - b) / 2.8f, f.Y).Normalized(); return new Vector3(p.X, (a + b) / 2 + 0.06f, p.Z);
    }

    // ------------------------------------------------------------ arriving

    /// <summary>Finds the place where this car will stand: on the lot it is going to, or else at the kerb nearby.</summary>
    void FindBay(Car v, RoadEdge e)
    {
        Bay best = null; float bs = 1e9f; if (_lotBays.TryGetValue(v.T.To, out var own)) foreach (var b in own) if (!b.Taken) { float d = b.P.DistanceTo(v.Pos); if (d < bs) { bs = d; best = b; } }
        if (best == null && _kerb.TryGetValue(e.Id, out var l)) foreach (var b in l)
        {
            if (b.Taken || b.Way != v.Way) continue; float s = v.Way == 0 ? b.S : e.Length - b.S, ahead = s - v.S; if (ahead < 9 + v.V * v.V / 5 || s > e.Length - CutOut(e, v.Way) - 6) continue; float off = MathF.Abs(s - v.End); if (off < bs && off < 90) { bs = off; best = b; }
        }
        if (best != null) { v.Spot = best; best.Taken = true; best.Since = 1e9; float mouth = best.Lane != null ? e.C.Closest(Flat(best.Lane[0]), out _) : 0; float s = best.Lane != null ? (v.Way == 0 ? mouth : e.Length - mouth) - 5.5f : best.Id >= LotBay ? v.End : (v.Way == 0 ? best.S : e.Length - best.S) - (e.T.Slant ? 5.5f : 7.5f); v.End = Math.Clamp(s, v.S + 1, e.Length - 1); return; }
        // Nothing free: into the yard or the alley beside the building, out of everyone's way.
        if (!_c.Buildings.TryGetValue(v.T.To, out var to)) return; var side = new Vector2(-to.Front.Y, to.Front.X) * (to.Width * 0.5f - 1.2f) * (v.P.Seed % 2 * 2 - 1); var q = to.FrontMid + side - to.Front * 3; v.Spot = new Bay { Id = -1, P = new Vector3(q.X, to.Y + 0.08f, q.Y), D = new Vector3(-to.Front.X, 0, -to.Front.Y) };
    }

    /// <summary>Whether somebody else is just backing out or pulling in right here.</summary>
    bool Busy(Vector3 a, Vector3 b, Car self) { foreach (var o in _manoeuvre) if (o != self && (o.Pos.DistanceSquaredTo(a) < 42 || o.Pos.DistanceSquaredTo(b) < 42 || o.D.DistanceSquaredTo(b) < 30)) return true; return false; }
    /// <summary>Getting to a place on the other side of the road means crossing the oncoming lanes: only when nobody is there or about to be.</summary>
    bool AcrossFree(RoadEdge e, int way, float s, Vector3 a, Vector3 dir, Vector3 b)
    {
        if (e.T.OneWay || (b - a).Dot(new Vector3(-dir.Z, 0, dir.X)) > 0) return true; int o = 1 - way; float at = e.Length - s; for (int ln = -1; ln < e.T.Lanes(o); ln++) foreach (var c in Queue(e.Id, o, ln)) { float d = at - c.S; if (d > -9 - c.Len * 0.5f && d < c.V * 4.2f + 7 + c.Len * 0.5f) return false; } return true;
    }
    void PullIn(Car v, RoadEdge e)
    {
        if (v.Spot != null && v.Wait < 40 && !AcrossFree(e, v.Way, v.S + 4, v.Pos, v.Dir, v.Spot.P)) { v.V = 0; v.Wait += 0.05f; v.Lights |= CarLights.Brake | CarLights.Left; return; }
        if (v.Wait < 14 && _manoeuvre.Count > 0) { if (v.Spot == null) FindBay(v, e); if (v.Spot != null && Busy(v.Pos, v.Spot.P, v)) { v.V = 0; v.Wait += 0.05f; v.Lights |= CarLights.Brake; return; } }
        if (v.Spot == null) FindBay(v, e); if (v.Spot == null) { v.Gone = true; Quit(v); return; } if (v.Spot.Lane != null && DriveIn(v, e)) return; v.Parking = 2; v.V = Math.Max(v.V, 1); Bend(v, v.Pos, v.Dir, v.Spot.P, v.Spot.D); _manoeuvre.Add(v);
    }

    /// <summary>From a place where somebody parked, out into the traffic when there is a gap.</summary>
    bool PullOut(RoadEdge e, Trip t, Person p, VehicleKind kind)
    {
        Bay from = null; if (_lotBays.TryGetValue(t.From, out var own)) from = own.FirstOrDefault(b => b.Taken && b.Since < 1e8); if (from == null && _c.Buildings.TryGetValue(t.From, out var fb) && _kerb.TryGetValue(e.Id, out var l)) { float bs = 60; foreach (var b in l) if (b.Taken && b.Since < 1e8 && b.Way == t.Dirs[0] && MathF.Abs(b.S - fb.EdgeS) < bs) { bs = MathF.Abs(b.S - fb.EdgeS); from = b; } } if (from == null) return false;
        var v = MakeCar(p, t, from.Kind); if (v == null) return false; v.Paint = from.Paint; if (from.Lane != null && from.P.DistanceTo(PointOn(from.Lane, from.LaneAt, out _)) > 1) return DriveOut(v, from); float s = t.Dirs[0] == 0 ? from.S : e.Length - from.S; bool back = from.Id >= LotBay || e.T.Slant; s += back ? -2 : 8; if (s < CutIn(e, v.Way) + 3 || s > e.Length - CutOut(e, v.Way) - 8 || v.T.Edges.Length == 1 && v.End > 0 && v.End - s < 14) return false;
        if (Busy(from.P, from.P, null)) return false; { var q0 = Place(e, v.Way, s, 0, out var d0); if (!AcrossFree(e, v.Way, s, q0, d0, from.P)) return false; } v.Want = PickLane(v, e); int lane = Math.Max(0, e.CarLanes(v.Way) - 1); foreach (var o in Queue(e.Id, v.Way, lane)) if (o.S < s && s - o.S < 8 + o.V * 2.6f || o.S >= s && o.Tail - s < v.Len * 0.5f + 2) return false; if (!Join(v, e, v.Way, lane, s)) return false;
        var d = Place(e, v.Way, s, Side(e, v.Way, lane, s), out var dd); v.Lat = Side(e, v.Way, lane, s); v.Pos = from.P; v.Dir = from.D; v.V = 0; v.Parking = back ? 3 : 1; v.A = from.P; v.D = d; if (back) { v.B = from.P - from.D * 3.5f; v.C = d - dd * 1.5f; v.L = from.P.DistanceTo(d) * 1.15f + 0.5f; v.U = 0; } else Bend(v, from.P, from.D, d, dd); v.Spot = from; from.Taken = false; from.Since = _clock; Cars.Add(v); _manoeuvre.Add(v); return true;
    }

    void StepParking(Car v, float dt)
    {
        if (v.Gone) return; if (v.Track != null) { StepLot(v, dt); return; } float top = v.Parking == 3 ? 1.6f : 2.6f; v.V = Mathf.MoveToward(v.V, Math.Min(top, 0.5f + (v.L - v.U) * 0.8f), dt * 1.6f); v.U += v.V * dt; v.Odo += v.V * dt * (v.Parking == 3 ? -1 : 1); float t = Math.Min(1, v.U / v.L); v.Pos = Bez(v.A, v.B, v.C, v.D, t); v.Lights = v.Parking == 2 ? CarLights.Right | CarLights.Brake : v.Parking == 3 ? CarLights.Brake : CarLights.Left;
        if (!_c.Net.Edges.TryGetValue(v.Edge, out var e)) { v.Gone = true; return; }
        if (v.Parking == 3) { Place(e, v.Way, v.S, 0, out var go); v.Dir = v.Spot.D.Lerp(go, t * t * (3 - 2 * t)).Normalized(); } else { var q = Bez(v.A, v.B, v.C, v.D, Math.Min(1, t + 0.05f)) - Bez(v.A, v.B, v.C, v.D, Math.Max(0, t - 0.05f)); if (q.LengthSquared() > 1e-6f) v.Dir = q.Normalized(); }
        if (v.Parking == 2 && t > 0.55f && v.Hold == 0) { v.Hold = 1; Quit(v); } if (t < 1) return;
        if (v.Parking == 2) { if (v.Hold == 0) Quit(v); if (v.Spot.Id >= 0) { v.Spot.Kind = v.Kind; v.Spot.Paint = v.Paint; v.Spot.Taken = true; v.Spot.Since = _clock; } v.Gone = true; } else { v.Parking = 0; v.Spot = null; v.V = 0.5f; }
    }
}
