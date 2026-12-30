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
        var use = new Dictionary<int, (float due, int there)>(); _seenBays.Clear(); _kerb.Clear(); _lotBays.Clear(); _parkedIn.Clear(); _goes.Clear(); _lotUse.Clear(); int most = Limits.cars * 3; float day = _c.Daytime; var view = GetViewport()?.GetCamera3D();
        Bay Put(long id, Vector3 p, Vector3 d, RoadEdge e, float s, int way, float fill, int wealth, Building lot)
        {
            if (_seenBays.Count > most * 3) return null; if (e != null) { var u = use.GetValueOrDefault(e.Id); u.due += fill; if (_bays.TryGetValue(id, out var o) && o.Taken) u.there++; use[e.Id] = u; } int h = Mix(id), paint = Mix(id ^ 0x5bd1e995) % VehicleRenderer.PaintCount; bool want = h % 1000 / 1000f < fill; if (!_bays.TryGetValue(id, out var b)) _bays[id] = b = new Bay { Id = id, Taken = want, Kind = KindOf(h, wealth), Paint = (byte)paint, Since = -99 };
            // Out of sight the bays fill and empty with the hour. In sight only a driver can do that.
            else if (b.Taken != want && _clock - b.Since > 40 && (_unseen || view == null || p.DistanceTo(cam) > 260 || !view.IsPositionInFrustum(p))) { b.Taken = want; b.Kind = KindOf(h, wealth); b.Paint = (byte)paint; }
            b.P = p; b.D = d; b.E = e; b.S = s; b.Way = way; _seenBays.Add(id); if (lot != null) { if (!_lotBays.TryGetValue(lot.Id, out var l)) _lotBays[lot.Id] = l = new(); l.Add(b); } else if (e != null) { if (!_kerb.TryGetValue(e.Id, out var l)) _kerb[e.Id] = l = new(); l.Add(b); } return b;
        }
        foreach (var b in _c.BuildingsIn(new Rect2(at, Vector2.Zero).Grow(reach + 60)))
        {
            if (b.State != BuildState.Active || b.Edge == null || b.Center.DistanceTo(at) > reach) continue; if (LotOf(b) is not { } lot) continue; var spots = lot.Spots;
            // Public lots as full as the equations say, homes full at night, workplaces by day. Apartment blocks have no places of their own.
            float fill = b.Civic?.Bays > 0 ? _c.LotUse.TryGetValue(b.Id, out var u) ? Mathf.Lerp(u.night, u.day, day) : 0.05f : b.IsHome ? City.OwnBays(b) <= 0 ? 0 : Math.Min(0.95f, _c.CarsPerHome(b) * b.Homes / spots.Length) * (1 - 0.55f * day) : (0.10f + 0.75f * day * b.Occupancy); if (InHeat(b.Center)) fill *= 0.2f;
            for (int i = 0; i < spots.Length; i++)
            {
                var (o, d, way, along) = spots[i]; long id = LotBay | (long)b.Id << 16 | (uint)i; int h = b.Id * 7919 + i * 6151; if (_bays.TryGetValue(id, out var same)) { o = same.P; d = same.D; } else if ((h & 7) == 1 && !b.IsHome) d = -d; /* a few back in */ var bay = Put(LotBay | (long)b.Id << 16 | (uint)i, o, d, b.Edge, b.EdgeS, b.EdgeSide > 0 || b.Edge.T.OneWay ? 0 : 1, fill, b.Wealth, b); if (bay == null) break; bay.LotId = b.Id; bay.Lane = way >= 0 && lot.Ways[way].Length > 1 ? lot.Ways[way] : null; bay.LaneAt = along;
            }
            if (_lotBays.TryGetValue(b.Id, out var stood)) CountLot(b, stood, fill);
        }
        if (Yards != null) foreach (var (q, d) in Yards.Spots(new Rect2(at, Vector2.Zero).Grow(reach))) if (Flat(q).DistanceTo(at) < reach) Put(YardBay | (long)(q.X * 4) << 20 | (long)(q.Z * 4), Settle(q, d, out var tilt), tilt, null, 0, 0, 0.15f + 0.4f * day, 2, null);
        foreach (var e in _c.Net.EdgesIn(new Rect2(at, Vector2.Zero).Grow(reach)))
        {
            if (!e.Kerb) continue; e.C.Closest(at, out float dd); if (dd > reach) continue; float fill = _c.KerbUse(e); if (InHeat(Flat(e.Pos(e.Length / 2)))) fill *= 0.2f; int seed = e.Id * 97; _c.KerbStops.TryGetValue(e.Id, out var stops);
            for (int side = e.KerbSides < 2 ? 1 : -1; side <= 1; side += 2)
            {
                // Clear of corners, and of the lane that replaces parking before a junction.
                int way = e.T.OneWay || side > 0 ? 0 : 1; if (e.Flex) LeaveLane(e, way); float a = e.CutA + (City.RunsOn(e, true) ? 0 : 11), z = e.Length - e.CutB - (City.RunsOn(e, false) ? 0 : 11); if (Lanes.Pocket(e, 0)) { if (side > 0 || e.T.OneWay || !e.T.Divided) z -= Lanes.PocketLength + Lanes.Taper - 8; } if (Lanes.Pocket(e, 1)) { if (side < 0 || !e.T.Divided) a += Lanes.PocketLength + Lanes.Taper - 8; }
                if (e.Flex) { if (way == 0) { z = Math.Min(z, e.Length - e.CutB - RushLane.RightRoom(e, 0)); a = Math.Max(a, e.CutA + RushLane.OutRoom(e, 0)); } else { a = Math.Max(a, e.CutA + RushLane.RightRoom(e, 1)); z = Math.Min(z, e.Length - e.CutB - RushLane.OutRoom(e, 1)); } } if ((e.Turns & 1) != 0) a = Math.Max(a, e.CutA + TramTurn.NoParking(e.T)); if ((e.Turns & 2) != 0) z = Math.Min(z, e.Length - e.CutB - TramTurn.NoParking(e.T)); /* clear of a streetcar loop */ var (from, step) = City.Stalls(e); if (step < e.T.Stall * 0.8f) continue; float lean = e.T.Slant ? (way == 0 ? 1.53f : -1.53f) : 0, first = from + step / 2; for (int i = Math.Max(0, (int)MathF.Ceiling((a + step / 2 - first) / step - 0.01f)); ; i++)
                {
                    float s = first + i * step; if (s + step / 2 > z + 0.05f) break; if (e.BridgeAt(s)) continue; float lat = e.T.Slant ? e.T.Asphalt - 2.75f : e.T.Asphalt - 1.05f, along = s + lean; if (_c.Rail.Edges.Count > 0 && _c.Crossings.Any(x => x.Road == e && MathF.Abs(x.S - along) < 12)) continue; if (stops != null) { bool at_ = false; foreach (var (st, sw, half) in stops) at_ |= MathF.Abs(st.S - along) < half + 2.5f && (sw == way || e.T.OneWay); if (at_) continue; } if (e.Crash > 0 && MathF.Abs(along - e.Length / 2) < 16 || _c.AtDriveway(e, along, side)) continue;
                    var p = Place(e, way, way == 0 ? along : e.Length - along, e.T.OneWay ? side * lat : lat, out var d); if (e.T.Slant) { var r = new Vector3(-d.Z, 0, d.X) * (e.T.OneWay ? side : 1); d = (d * 0.5f + r * 0.866f).Normalized(); } if (Put((long)e.Id << 13 | (side > 0 ? 4096L : 0) | (uint)(i & 4095), p, d, e, along, way, fill, 1 + (seed + i) % 3, null) is { Taken: true } there && e.Flex) StillIn(there, e, way, fill, !_unseen && view != null && p.DistanceTo(cam) <= 260 && view.IsPositionInFrustum(p));
                }
            }
        }
        if (_bays.Count > _seenBays.Count) foreach (long id in _bays.Keys.Where(k => !_seenBays.Contains(k)).ToArray()) _bays.Remove(id);
        _overfull.Clear(); foreach (var (id, u) in use) if (u.there > u.due + 1) _overfull.Add(id);
        _standing.Clear(); foreach (long id in _seenBays) if (_bays.TryGetValue(id, out var b)) _standing.Add(b); if (_standing.Count > most) { _standing.Sort((x, y) => Flat(x.P).DistanceSquaredTo(at).CompareTo(Flat(y.P).DistanceSquaredTo(at))); _standing.RemoveRange(most, _standing.Count - most); }
    }
    readonly List<Bay> _standing = new(); /// <summary>Streets where more cars are parked than the equations say.</summary>
    readonly HashSet<int> _overfull = new();

    /// <summary>Stands a car on uneven ground: all four wheels on or above it, nose up or down with the slope.</summary>
    Vector3 Settle(Vector3 p, Vector3 d, out Vector3 dir)
    {
        var f = new Vector2(d.X, d.Z).Normalized(); var r = new Vector2(-f.Y, f.X); var c = Flat(p); float H(Vector2 q) => _c.Hf.Sample(q.X, q.Y); float a = Math.Max(H(c + f * 1.4f + r * 0.8f), H(c + f * 1.4f - r * 0.8f)), b = Math.Max(H(c - f * 1.4f + r * 0.8f), H(c - f * 1.4f - r * 0.8f)); dir = new Vector3(f.X, (a - b) / 2.8f, f.Y).Normalized(); return new Vector3(p.X, (a + b) / 2 + 0.06f, p.Z);
    }

    // ------------------------------------------------------------ arriving

    /// <summary>Finds the place where this car will stand: on the lot it is going to, or else at the kerb nearby.</summary>
    void FindBay(Car v, RoadEdge e)
    {
        // Across a median there is no way in: around it first.
        if (e.T.Divided && _c.Buildings.TryGetValue(v.T.To, out var goal) && goal.Edge == e && City.SideWay(goal) is >= 0 and var near && near != v.Way && Around(v, e, v.T, true)) return;
        Bay best = null; float bs = 1e9f; bool big = v.Len > 6.5f; /* no truck fits in a place for cars */ if (!big && _lotBays.TryGetValue(v.T.To, out var own)) foreach (var b in own) if (!b.Taken) { float d = b.P.DistanceTo(v.Pos); if (d < bs) { bs = d; best = b; } }
        if (best == null && !big && Offers(e, v.Way) && _kerb.TryGetValue(e.Id, out var l)) foreach (var b in l)
        {
            if (b.Taken || b.Way != v.Way || !e.T.Slant && Beside(b, -1)) continue; float s = v.Way == 0 ? b.S : e.Length - b.S, ahead = s - v.S; if (ahead < 9 + v.V * v.V / 5 || s > e.Length - CutOut(e, v.Way) - 6) continue; float off = MathF.Abs(s - v.End); if (off < bs && off < 90) { bs = off; best = b; }
        }
        if (best != null) { v.Spot = best; best.Taken = true; best.Since = 1e9; float mouth = best.Lane != null ? e.C.Closest(Flat(best.Lane[0]), out _) : 0; if (best.Lane != null && (v.Way == 0 ? mouth : e.Length - mouth) < v.S - 4 && v.Rounds < 3) { v.Rounds++; if (Around(v, e, v.T)) return; best.Taken = true; best.Since = 1e9; v.Spot = best; } float s = best.Lane != null ? (v.Way == 0 ? mouth : e.Length - mouth) - 7 : best.Id >= LotBay ? v.End : (v.Way == 0 ? best.S : e.Length - best.S) - (e.T.Slant ? 5.5f : 7.5f); v.End = Math.Clamp(s, Math.Min(v.S + 1, e.Length - 1), e.Length - 1); return; }
        // Nothing free: on to look for a place further away. After that, or with a load for a factory, into the yard or the alley beside the building, out of everyone's way.
        if (!_c.Buildings.TryGetValue(v.T.To, out var to)) return; if (v.Rounds < 1 && v != Selected && !big && !Crowded(Flat(v.Pos), 0.85f) && CarryOn(v, e, to)) return;
        var side = new Vector2(-to.Front.Y, to.Front.X) * (to.Width * 0.5f - 1.2f) * (v.P.Seed % 2 * 2 - 1); bool Shut(Vector2 by) { var kerb = to.FrontMid + to.Front * (e.T.Half - e.T.Asphalt + 1) + by; if (_kerb.TryGetValue(e.Id, out var k)) foreach (var b in k) if (b.Taken && Flat(b.P).DistanceTo(kerb) < 4) return true; if (_lotBays.TryGetValue(to.Id, out k)) foreach (var b in k) if (b.Taken && Flat(b.P).DistanceTo(to.FrontMid + by - to.Front * 3) < 4.5f) return true; return false; }
        // The side that is still ahead of us, and stop where it is: some buildings are longer than a block.
        float On(Vector2 by) { float at = e.C.Closest(to.FrontMid + by, out _); return v.Way == 0 ? at : e.Length - at; } float last = e.Length - CutOut(e, v.Way) - 4, near1 = v.S + 7; bool Ahead(Vector2 by) => On(by) > near1 && On(by) < last; var mid = side.Normalized() * Math.Min(side.Length(), 9); Vector2 pick = mid; bool clear = false; foreach (var by in stackalloc[] { side, -side, mid, -mid }) if (Ahead(by) && !Shut(by)) { pick = by; clear = true; break; } if (!clear && !big && v != Selected && v.Rounds < 3 && !Crowded(Flat(v.Pos), 0.85f)) { v.Rounds++; if (Around(v, e, v.T)) return; } /* parked cars on both sides: not over them, once more around the block */ side = pick; v.End = Math.Clamp(On(side) - 7.5f, Math.Min(v.S + 1, e.Length - 1), e.Length - 1); var q = to.FrontMid + side - to.Front * 3; v.Spot = new Bay { Id = -1, P = new Vector3(q.X, to.Y + 0.08f, q.Y), D = new Vector3(-to.Front.X, 0, -to.Front.Y) };
    }

    /// <summary>Whether somebody stands in the next place at the kerb: 1 the one in front, -1 the one behind.</summary>
    bool Beside(Bay b, int ahead) => _bays.TryGetValue(b.Id + (b.Way == 0 ? ahead : -ahead), out var o) && o.Taken && o.P.DistanceTo(b.P) < 7;
    /// <summary>There is no place here: on to a street nearby where some are free, if there is one.</summary>
    bool CarryOn(Car v, RoadEdge e, Building to)
    {
        v.Rounds++; var free = new List<(float d, Building at)>(); if (_kerb.Count > 1) for (int k = 0, i = Mix((long)v.P.Seed * 31 + v.Rounds * 7 + _tick); k < 60; k++)
        {
            var l = _kerb.ElementAt((i & 0xffffff) % _kerb.Count).Value; i = Mix(i + 1); if (l.Count == 0) continue; var b = l[(i & 0xffff) % l.Count]; float d = Flat(b.P).DistanceTo(to.FrontMid); if (b.E == e || b.Taken || !Offers(b.E, b.Way) || d > City.ParkWalk || !b.E.T.Slant && Beside(b, -1)) continue; var at = _c.BuildingsIn(new Rect2(Flat(b.P), Vector2.Zero).Grow(25)).FirstOrDefault(o => o.Edge == b.E && o.State == BuildState.Active); if (at != null) free.Add((d, at));
        }
        // The nearest of the places it hears of, a few blocks away at most.
        foreach (var (_, at) in free.OrderBy(x => x.d).Take(5))
        {
            if (Around(v, e, new Trip { From = v.T.From, To = at.Id, Wealth = v.T.Wealth, Mode = v.T.Mode, Purpose = v.T.Purpose, Back = v.T.Back, Weight = v.T.Weight, Edges = v.T.Edges, Dirs = v.T.Dirs })) return true;
        }
        return false; // it knows of no free place: once more around the block would only fill the streets
    }

    // ------------------------------------------------------------ room to pull in and out

    static Vector3 Along(Car v, float u) => v.Track != null ? v.Track.Spot(u) : Bez(v.A, v.B, v.C, v.D, Math.Clamp(u / v.L, 0, 1));
    /// <summary>Which way a car that pulls in or out faces when it has come this far.</summary>
    static Vector2 Facing(Car v, float u)
    {
        if (v.Track != null) { var h = Flat(v.Track.Heading(u)); return h.LengthSquared() < 0.1f ? Flat(v.Dir).Normalized() : (v.Parking == 4 ? -h : h).Normalized(); } float t = Math.Clamp(u / v.L, 0, 1);
        if (v.Parking == 3) { var go = (v.D - v.C).Normalized(); return Flat(v.Spot.D.Lerp(go, t * t * (3 - 2 * t))).Normalized(); } var q = Flat(Bez(v.A, v.B, v.C, v.D, Math.Min(1, t + 0.05f)) - Bez(v.A, v.B, v.C, v.D, Math.Max(0, t - 0.05f))); return q.LengthSquared() < 1e-6f ? Flat(v.Dir).Normalized() : q.Normalized();
    }
    /// <summary>Notes the ground a car still covers while it pulls in or out: how it will stand every metre or so, and for each of those its rear bumper, its middle and its front one.</summary>
    static void SweepOf(Car v)
    {
        v.Sweep.Clear(); v.Poses.Clear(); float over = v.Len * 0.5f - 0.9f, end = v.Parking == 5 && !OldYield ? Math.Max(v.U, v.L - Rest(v)) /* it stops at the pavement: its nose is not in the lane yet, and nobody there has to brake for it */ : v.L; int n = Math.Max(1, (int)MathF.Ceiling((end - v.U) / 1.2f)); for (int i = 0; i <= n; i++) { float u = v.U + (end - v.U) * i / n; var p = Flat(Along(v, u)); var f = Facing(v, u); v.Poses.Add((p, f)); v.Sweep.Add(p - f * over); v.Sweep.Add(p); v.Sweep.Add(p + f * over); }
    }
    /// <summary>Whether two boxes touch: middle, direction, half the length and half the width of each.</summary>
    static bool Touch(Vector2 p, Vector2 f, float l, float w, Vector2 q, Vector2 g, float m, float h) { var d = q - p; float c = MathF.Abs(f.Dot(g)), s = MathF.Abs(f.X * g.Y - f.Y * g.X); return MathF.Abs(d.Dot(f)) < l + m * c + h * s && MathF.Abs(d.X * f.Y - d.Y * f.X) < w + m * s + h * c && MathF.Abs(d.Dot(g)) < m + l * c + w * s && MathF.Abs(d.X * g.Y - d.Y * g.X) < h + l * s + w * c; }
    /// <summary>Whether another car stands on this part of the way: from and to count the poses of SweepOf.</summary>
    bool Taken(Car v, RoadEdge e, int from, int to, bool ahead = false)
    {
        bool tight = !OldExit && v.Held > 1.5f; /* stopped halfway: past them without a hand to spare, as long as nobody touches anybody */ float l0 = v.Len * 0.5f + (tight ? -0.1f : 0.1f), w0 = VehicleRenderer.Info(v.Kind).Width * 0.5f + (tight ? 0 : 0.15f); to = Math.Min(to, v.Poses.Count); if (from >= to) return false; float far = v.L - v.U + v.Len + 9;
        bool On_(Car c)
        {
            if (c == v || c.Gone || c.Pos.DistanceTo(v.Pos) > far + c.Len * 0.5f) return false; var p = Flat(c.Pos); if (ahead && (p - Flat(v.Pos)).Dot(Flat(v.Dir)) < -1) return false; var f = Flat(c.Dir).Normalized(); float m = c.Len * 0.5f, h = VehicleRenderer.Info(c.Kind).Width * 0.5f; for (int i = from; i < to; i++) if (Touch(v.Poses[i].p, v.Poses[i].f, l0, w0, p, f, m, h)) return true; return false;
        }
        if (_on.TryGetValue(e.Id, out var r)) foreach (var l in r.Lane) if (l != null) foreach (var c in l) if (On_(c)) return true; foreach (var m in _manoeuvre) if (m.Off && On_(m)) return true; return false;
    }
    /// <summary>Whether somebody else who is pulling in or out will need the same ground.</summary>
    bool Clash(Car v) { foreach (var m in _manoeuvre) if (m != v && !m.Gone && m.Pos.DistanceSquaredTo(v.Pos) < 1600) foreach (var a in v.Sweep) foreach (var b in m.Sweep) if (a.DistanceSquaredTo(b) < 5.3f) return true; return false; }
    /// <summary>Metres to where somebody who pulls in or out will pass in front of this car. Far more when they won't, or when it is too late to stop: then they have to.</summary>
    internal static float Short(Car v, Car m, int poses = 999)
    {
        var p = Flat(v.Pos); var f = Flat(v.Dir).Normalized(); float side = VehicleRenderer.Info(v.Kind).Width * 0.5f + (poses == 1 ? 0.03f : 0.2f), nose = v.Len * 0.5f + 0.25f, l = m.Half, w = VehicleRenderer.Info(m.Kind).Width * 0.5f, stop = v.V * v.V / 12, best = 1e9f;
        for (int i = 0; i < m.Poses.Count && i < poses; i++)
        {
            var (q, h) = m.Poses[i]; var d = q - p; float a = d.Dot(f); if (a < 0 || a > 40) continue; float c = MathF.Abs(f.Dot(h)), s = MathF.Abs(f.X * h.Y - f.Y * h.X); if (MathF.Abs(d.X * f.Y - d.Y * f.X) > side + l * s + w * c) continue; float g = a - nose - l * c - w * s; if (i > 1 && m.Loop == null && (g < -0.8f || v.V > 1.5f && g < stop - 0.3f)) continue; best = Math.Min(best, Math.Max(0, g));
        }
        return best;
    }
    /// <summary>Metres from the beginning of a road to where somebody who pulls in or out stands in this lane, or is about to. For cars that are not on that road yet.</summary>
    float Kept(RoadEdge f, int way, int lane, Car me)
    {
        if (OldExit || _manoeuvre.Count == 0 || !_movers.TryGetValue(f.Id, out var l)) return 1e9f; float best = 1e9f, half = VehicleRenderer.Info(me.Kind).Width * 0.5f + 0.2f; int sg = way == 0 ? 1 : -1;
        foreach (var m in l) if (m != me && !m.Gone && m.Loop == null) for (int i = 0; i < m.Poses.Count && (i < 1 || m.Held < 5 /* else they wait for somebody who waits as well */); i++)
            {
                var (q, h) = m.Poses[i]; float s = f.C.Closest(q, out _); var d = f.C.Dir(s); float x = f.C.Lateral(q, out _) * sg, at = way == 0 ? s : f.Length - s; if (at > 70) break; float c = MathF.Abs(d.Dot(h)), k = MathF.Abs(d.X * h.Y - d.Y * h.X), w = VehicleRenderer.Info(m.Kind).Width * 0.5f;
                if (MathF.Abs(x - Side(f, way, lane, at)) < half + m.Half * k + w * c) best = Math.Min(best, at - m.Half * c - w * k);
            }
        return best;
    }
    /// <summary>Whether somebody who is halfway in or out has been waiting for this very car to get out of their way.</summary>
    static bool InWayOf(Car v, Car m)
    {
        if (m == v || m.Gone || m.Loop != null || m.Held < 2 || m.Pos.DistanceSquaredTo(v.Pos) > 900) return false; var p = Flat(v.Pos); var f = Flat(v.Dir).Normalized(); float l = v.Len * 0.5f, w = VehicleRenderer.Info(v.Kind).Width * 0.5f; for (int i = 1; (i < 3 || m.Aside) && i < m.Poses.Count; i++) if (Touch(m.Poses[i].p, m.Poses[i].f, m.Len * 0.5f + 0.1f, VehicleRenderer.Info(m.Kind).Width * 0.5f + 0.15f, p, f, l, w)) return true; return false;
    }
    bool InTheWay(Car v) { foreach (var m in _manoeuvre) if (InWayOf(v, m)) return true; return false; }
    /// <summary>Halfway in and somebody is in the way: wait for them, but not for ever.</summary>
    bool Hold(Car v, RoadEdge e, float dt) { if (v.Held > 100 || !Taken(v, e, 1, 3, v.Parking == 2 /* driving in: whoever stands behind us waits, not we for them */)) return false; v.Held += dt; return true; }
    /// <summary>Whether that place is on the other side of the oncoming lanes.</summary>
    static bool Opposite(RoadEdge e, Vector3 a, Vector3 dir, Vector3 b) => !e.T.OneWay && (b - a).Dot(new Vector3(-dir.Z, 0, dir.X)) < 0;
    /// <summary>Nobody is about to come through the oncoming lanes where we turn across them. Cars that stand there are looked at in Taken.</summary>
    bool AcrossFree(RoadEdge e, int way, float s, bool leaving)
    {
        int o = 1 - way; float at = e.Length - s; for (int ln = -1; ln < e.T.Lanes(o); ln++) foreach (var c in Queue(e.Id, o, ln)) { float d = at - c.S; if (c.V > 0.8f && d > (leaving ? -9 : -1.5f) - c.Len * 0.5f && d < c.V * 4.2f + (leaving ? 2 : 8) + c.Len * 0.5f || c.V is > 0.02f and <= 0.8f && d > -1.5f - c.Len * 0.5f && d < 7 + c.Len * 0.5f) return false; } return true;
    }
    /// <summary>Seconds to drive this many metres from a standstill.</summary>
    static float TimeFor(float way, float top, float pull = 2.4f) { float d = top * top / (2 * pull); return way < d ? MathF.Sqrt(2 * way / pull) : top / pull + (way - d) / top; }
    /// <summary>How fast somebody crosses a street out of a driveway or into one.</summary>
    const float CrossSpeed = 4;
    /// <summary>
    /// Whether anybody gets to this place on the road in so many seconds: from this piece of it, out of the junction or over the joint behind it, or from the roads before that if nothing makes them stop there. "lane" is the only one that counts, -2 all of them;
    /// "pad" the metres to keep clear on top, "behind" how far past the place somebody may still be in the way.
    /// </summary>
    bool Coming(RoadEdge e, int way, float at, float time, float pad, float behind, int lane = -2)
    {
        for (int ln = -1; ln < e.T.Lanes(way); ln++) { if (lane != -2 && ln != lane) continue; foreach (var c in Queue(e.Id, way, ln)) { float d = at - c.S, half = c.Len * 0.5f; if (c.V > 0.8f && d > -behind - half && d < c.V * time + pad + half || c.V is > 0.02f and <= 0.8f && d > -1.5f - half && d < 7 + half) return true; } }
        return Through(e, way, at, time, pad, lane);
    }
    /// <summary>The part of that beyond the beginning of this road.</summary>
    bool Through(RoadEdge e, int way, float at, float time, float pad, int lane = -2)
    {
        var n = way == 0 ? e.A : e.B; int to = LegOf(n, e, way == 0); float from = at - CutIn(e, way); if (from > 90 || to < 0) return false; foreach (var c in InNode(n.Id)) if (c.To == to && (lane == -2 || c.NextLane == lane) && c.V > 0.8f && from + c.L - c.U < c.V * time + pad + c.Len * 0.5f) return true;
        for (int i = 0; i < n.Legs.Length; i++)
        {
            var l = n.Legs[i]; if (i == to || !l.CanArrive || n.Control == NodeControl.Signals && SignalPhase.State(n, i) == 2 || n.Control == NodeControl.AllStop || l.Stop) continue; float end = l.E.Length - CutOut(l.E, l.Way);
            for (int ln = -1; ln < l.E.Lanes(l.Way); ln++) { var q = Queue(l.E.Id, l.Way, ln); for (int k = q.Count - 1; k >= 0; k--) { var c = q[k]; float d = from + end - c.S; if (d > 70) break; if (c.V > 2 && c.I + 1 < c.T.Edges.Length && c.T.Edges[c.I + 1] == e.Id && d < c.V * time + pad + c.Len * 0.5f) return true; } }
        }
        return false;
    }
    /// <summary>For somebody at a driveway who wants to go to the left: the oncoming lanes are free for as long as it takes to get over them, and nobody comes from behind in the lane beyond them.</summary>
    bool LeftFree(Car v, RoadEdge e, float mouth, float s, float top) { float side = MathF.Abs(e.C.Lateral(Flat(v.Pos), out _)), half = v.Len * 0.5f; return !Coming(e, 1 - v.Way, e.Length - mouth, TimeFor(side + half + 1, top) + 0.4f, 4, 4) && !Coming(e, v.Way, s, Math.Min(3.6f, TimeFor(side + half + 6, top) * 0.7f), 7, 0, 0); }
    /// <summary>Whether the cars we would have to pass in front of stand in line there.</summary>
    bool Stands(Car v, RoadEdge e)
    {
        int o = 1 - v.Way; float at = e.Length - v.S - Math.Max(3, ((v.Spot.Lane != null ? v.Spot.Lane[0] : v.Spot.P) - v.Pos).Dot(v.Dir)); for (int ln = -1; ln < e.T.Lanes(o); ln++) foreach (var c in Queue(e.Id, o, ln)) if (c.V < 0.5f && c.Wait > 3 && c.Tail < at + 5.5f && c.Nose > at - 4) return true; return false;
    }
    /// <summary>The same for somebody in the lane who turns left into a place.</summary>
    bool InFree(Car v, RoadEdge e) { var to = v.Spot.Lane != null ? v.Spot.Lane[0] : v.Spot.P; float mouth = e.C.Closest(Flat(to), out _); return !Coming(e, 1 - v.Way, v.Way == 0 ? e.Length - mouth : mouth, TimeFor(MathF.Max(0, (to - v.Pos).Dot(v.Dir)) * 0.6f + MathF.Abs(v.Lat) + e.T.Asphalt + v.Len * 0.5f, 3.4f, 2.2f) + 0.4f, 4, 4); }
    void PullIn(Car v, RoadEdge e, float dt)
    {
        if (v.Spot == null) { var was = v.T; FindBay(v, e); if (v.T != was) return; } var b = v.Spot; if (b == null) { v.Gone = true; Quit(v); return; } bool over = Opposite(e, v.Pos, v.Dir, b.P), look = v.Ask == 0 || (_tick + v.P.Seed) % 5 == 0;
        if (over && e.T.Divided) { if (!Around(v, e, v.T, true)) Vanish(v); return; } // nobody drives over a median
        // Never got over to the inner lane to turn left, or to the outer one to turn right: on along the street, not across whoever drives beside us.
        if (!OldSides && !e.T.Divided && !e.T.OneWay && (over ? v.Lane > 0 : v.Lane < CarLanes(e, v.Way) - 1)) { if (!DriveOn(v, e)) { NoWayBack++; Vanish(v); } return; }
        if (e.T.Divided && v.Lane < CarLanes(e, v.Way) - 1 && v.Gave < 3 && Around(v, e, v.T)) { v.Gave++; return; }
        if (look) { if (b.Lane == null) Bend(v, v.Pos, v.Dir, b.P, b.D); else if (v.Track == null) PlanIn(v); SweepOf(v); }
        if (!look || b.Lane != null && LotInUse(v) || over && !(OldExit ? AcrossFree(e, v.Way, v.S, false) : InFree(v, e)) || Taken(v, e, 1, 999) || Clash(v))
        {
            v.V = 0; v.Ask += dt; v.Wait += dt; v.Lights |= CarLights.Brake | Side_(v, b.P); 
            // Cars that stand in the oncoming lane may be waiting for somebody who waits for the line behind us. So one of the two drives on, and comes back on the side where the place is.
            bool blocks = look && v.Ask > 3 && InTheWay(v); /* two cars for one driveway: the one that is not in it yet drives on */ bool line = false; if (v.Ask > 6) { var q = Queue(e.Id, v.Way, v.Lane); int me = q.IndexOf(v); line = me > 1 && q[me - 1].Wait > 5 && q[me - 2].Wait > 3; } /* a line is building up behind us */ if (look && (v.Wait > 45 || v.Ask > (blocks ? 3 : over && Stands(v, e) ? 12 : line ? 10 : 30))) { if (v.Gave < 3 && (over && Around(v, e, v.T, true) || Around(v, e, v.T))) { v.Gave++; Calm(v); return; } if (v.Ask > (blocks ? 12 : 45) || v.Wait > 60) { Calm(v); Vanish(v); return; } }
            if (over && v.Ask > 1) { float to = e.Length - v.S - Math.Max(3, (b.P - v.Pos).Dot(v.Dir)); if (b.Lane != null) to = e.Length - v.S - (b.Lane[0] - v.Pos).Dot(v.Dir); _asking.Add((e.Id, 1 - v.Way, to - 3.4f, to + 5.5f, _tick, -2)); } return;
        }
        v.Ask = v.Held = 0; v.Hold = 0; if (b.Lane != null) DriveIn(v); v.Brisk = over && !OldExit; v.Parking = 2; v.V = Math.Max(v.V, 1); _manoeuvre.Add(v);
    }
    /// <summary>Lets go of a place that was kept for this car but never reached.</summary>
    void GiveBay(Car v) { if (v.Spot is { Id: >= 0, Since: > 1e8 } b) { b.Taken = false; b.Since = _clock; } v.Spot = null; v.Track = null; }
    /// <summary>No way in from here: on around the block for another try.</summary>
    bool Around(Car v, RoadEdge e, Trip was, bool near = false) { if (_c.Onward(e, v.Way, v.Way == 0 ? v.S : e.Length - v.S, was, true, near) is not { } t) return false; Adopt(v, e, t); return true; }

    /// <summary>From a place where somebody parked, out into the traffic when there is a gap.</summary>
    bool PullOut(RoadEdge e, Trip t, Person p, VehicleKind kind)
    {
        Bay from = null; if (_lotBays.TryGetValue(t.From, out var own)) { if (TooEmpty(t.From)) return false; from = own.FirstOrDefault(b => b.Taken && b.Since < 1e8); } if (from == null && _c.Buildings.TryGetValue(t.From, out var fb) && _kerb.TryGetValue(e.Id, out var l)) { float bs = 60; foreach (var b in l) if (b.Taken && b.Since < 1e8 && b.Way == t.Dirs[0] && MathF.Abs(b.S - fb.EdgeS) < bs && (e.T.Slant || !Beside(b, 1))) { bs = MathF.Abs(b.S - fb.EdgeS); from = b; } } if (from == null) return false;
        if (e.T.Divided && _c.Buildings.TryGetValue(t.From, out var mine) && City.SideWay(mine) is >= 0 and var side && side != t.Dirs[0]) return false; return OutOf(from, e, t, p);
    }
    /// <summary>This very car sets out on this trip, if there is a gap for it.</summary>
    bool OutOf(Bay from, RoadEdge e, Trip t, Person p, float to = -1)
    {
        var v = MakeCar(p, t, from.Kind); if (v == null) return false; v.Paint = from.Paint; if (from.Lane != null && from.P.DistanceTo(PointOn(from.Lane, from.LaneAt, out _)) > 1) return DriveOut(v, from); float s = t.Dirs[0] == 0 ? from.S : e.Length - from.S; bool back = from.Id >= LotBay || e.T.Slant; s += back ? -2 : 8; if (to >= 0) s = to; else if (s < CutIn(e, v.Way) + 3 || s > e.Length - CutOut(e, v.Way) - 8 || v.T.Edges.Length == 1 && v.End > 0 && v.End - s < 14) return false;
        v.Want = PickLane(v, e); bool left = !OldSides && to < 0 && Opposite(e, Place(e, v.Way, s, 0, out var ahead), ahead, from.P); /* to the left into the inner lane, never across it */ int lane = left ? 0 : Math.Max(0, CarLanes(e, v.Way) - 1); if (to < 0) foreach (var o in Queue(e.Id, v.Way, lane)) if (o.S < s && s - o.S < 8 + o.V * 2.6f || o.S >= s && o.Tail - s < v.Len * 0.5f + 2) return false; if (to < 0 && !OldExit && Through(e, v.Way, s, 2.6f, 8, lane)) return false;
        var d = Place(e, v.Way, s, Side(e, v.Way, lane, s), out var dd); v.Lat = Side(e, v.Way, lane, s); v.Pos = from.P; v.Dir = from.D; v.V = 0; v.Spot = from; v.Parking = back ? 3 : 1; v.A = from.P; v.D = d; if (back) { v.B = from.P - from.D * 3.5f; v.C = d - dd * 1.5f; v.L = from.P.DistanceTo(d) * 1.15f + 0.5f; v.U = 0; } else Bend(v, from.P, from.D, d, dd); SweepOf(v); if (Opposite(e, d, dd, from.P) && (e.T.Divided || (OldExit ? !AcrossFree(e, v.Way, s, true) : !LeftFree(v, e, s, s, 1.6f))) || Taken(v, e, 1, 999) || Clash(v) || !Join(v, e, v.Way, lane, s)) return false; v.Spot = from; from.Taken = false; from.Since = _clock; Cars.Add(v); _manoeuvre.Add(v); return true;
    }

    /// <summary>For tests: whoever leaves a place or a driveway creeps all the way to its spot in the lane, as before 25 December 2026.</summary>
    public static bool OldPullOut; static bool Polite(Car v) => OldPullOut || v.Let < 5;
    /// <summary>
    /// How fast somebody drives who is already in the lane, on the last stretch out of a place or a driveway. Once the car points along the road it picks up speed like any other, as far as the lane ahead is free;
    /// creeping to the end of that path held up the whole curb lane with an open road in front of it.
    /// </summary>
    (float want, float pull) Off(Car v, RoadEdge e, float slow)
    {
        float left = Math.Max(0, v.L - v.U); var h = Facing(v, v.U); var way = v.Way == 0 ? e.C.Dir(Math.Clamp(v.S, 0, e.Length)) : -e.C.Dir(Math.Clamp(e.Length - v.S, 0, e.Length)); float along = h.Dot(way.Normalized()); if (along < 0.9f) return (slow, 1.6f);
        float free = e.Length - CutOut(e, v.Way) - v.S - v.Len * 0.5f; foreach (var o in Queue(e.Id, v.Way, v.Lane)) if (o != v && o.S > v.S) free = Math.Min(free, o.Tail - v.S - v.Len * 0.5f - 2); free = left + Math.Max(0, free);
        return (Math.Max(Math.Min(slow, 0.5f + left * 0.8f), Math.Min(8, MathF.Sqrt(2 * 2.2f * Math.Max(0, free)) * 0.9f)), 2.2f);
    }

    /// <summary>
    /// Somebody who pulls out has a place in the line of their lane from the start, further on than where they still are. With a car standing in their way that place would be in front of it: it waits for them, and they for it.
    /// So they give the place up, everybody who is there already drives past, and they take it again once the whole way is free. True while they wait.
    /// </summary>
    bool LetPast(Car v, RoadEdge e, bool wait, float dt)
    {
        if (!v.Aside) { Quit(v); v.Aside = true; return true; } bool force = v.Held > 100; if (!wait) v.Held += dt; if (v.Held > 4) _asking.Add((e.Id, v.Way, v.S - 9, v.S + 3, _tick, OldYield ? -2 : v.Lane));
        if (!force) { if (wait || Taken(v, e, 1, 999)) return true; foreach (var o in Queue(e.Id, v.Way, v.Lane)) if (o.S < v.S && o.V > 0.5f && v.S - o.S < 5 + o.V * 2) return true; }
        if (!Join(v, e, v.Way, v.Lane, v.S, force)) return true; v.Aside = false; /* and remembers how long it has waited: it still drives past without a hand to spare */ return false;
    }
    void StepParking(Car v, float dt)
    {
        if (v.Gone) return; if (v.Loop != null) { StepTurn(v, dt); return; } if (v.Track != null && v.Parking != 1) { StepLot(v, dt); return; } float top = v.Parking == 3 ? 1.6f : 2.6f; bool wait = _c.Net.Edges.TryGetValue(v.Edge, out var on) && Hold(v, on, dt); if (!OldExit && on != null && v.Parking != 2 /* pulling in it is in its lane, right where it stands */ && (v.Aside || wait && v.Held > 1)) wait = LetPast(v, on, wait, dt); float want = Math.Min(top, 0.5f + (v.L - v.U) * 0.8f), pull = 1.6f; if (v.Brisk && v.Parking == 1) { top = CrossSpeed; want = Math.Min(top, 0.5f + (v.L - v.U) * 0.8f); } if (v.Parking == 1 && on != null && !OldPullOut) (want, pull) = Off(v, on, want); if (v.Brisk) pull = 2.4f; v.V = wait ? Mathf.MoveToward(v.V, 0, dt * 6) : Mathf.MoveToward(v.V, want, dt * (want < v.V ? 3 : pull)); v.U += v.V * dt; v.Odo += v.V * dt * (v.Parking == 3 ? -1 : 1); float t = Math.Min(1, v.U / v.L); v.Pos = Along(v, v.U); v.Lights = v.Parking == 2 ? (!OldSides && (v.B - v.A).Cross(v.D - v.A).Y > 0 ? CarLights.Left : CarLights.Right) | CarLights.Brake : v.Parking == 3 ? CarLights.Brake : CarLights.Left;
        if (!_c.Net.Edges.TryGetValue(v.Edge, out var e)) { v.Gone = true; return; }
        if (v.Parking == 3) { Place(e, v.Way, v.S, 0, out var go); v.Dir = v.Spot.D.Lerp(go, t * t * (3 - 2 * t)).Normalized(); } else if (v.Track != null) { var h = v.Track.Heading(v.U); if (h != Vector3.Zero) v.Dir = h; } else { var q = Bez(v.A, v.B, v.C, v.D, Math.Min(1, t + 0.05f)) - Bez(v.A, v.B, v.C, v.D, Math.Max(0, t - 0.05f)); if (q.LengthSquared() > 1e-6f) v.Dir = q.Normalized(); }
        OffMedian(v, e); if (v.Parking == 2 && t > 0.55f && v.Hold == 0) { v.Hold = 1; Quit(v); } if (t < 1) return;
        if (v.Parking == 2) { if (v.Hold == 0) Quit(v); if (v.Spot.Id >= 0) { v.Spot.Kind = v.Kind; v.Spot.Paint = v.Paint; v.Spot.Taken = true; v.Spot.Since = _clock; } v.Gone = true; } else { v.Parking = 0; v.Brisk = false; v.Held = 0; v.Spot = null; v.Track = null; v.V = Math.Max(v.V, 0.5f); }
    }
}
