using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// Parking lots with a real way in. A car leaves the lane at the driveway, follows it past the building to its row and turns into a
/// place. Leaving, it backs out, drives the same way to the street, stops at the pavement and waits for a gap.
/// </summary>
public partial class Life
{
    /// <summary>The bays and driveways of one building, turned to the world.</summary>
    sealed class LotGround { public BuildingSpec Shape; public Vector2[] Ground; public float Y; public (Vector3 p, Vector3 d, int way, float along)[] Spots; public Vector3[][] Ways; }
    readonly Dictionary<int, LotGround> _lots = new(); readonly Dictionary<int, Car> _lotBusy = new();

    LotGround LotOf(Building b)
    {
        if (_lots.TryGetValue(b.Id, out var g) && g.Shape.Equals(b.Shape) && g.Ground == b.Ground && g.Y == b.Y) return g; var (wf, wb) = b.Warp(); var l = BuildingFactory.Parking(b.Shape, wf, wb); if (l.Spots.Length == 0) return null; var x = b.Xform();
        g = new LotGround { Shape = b.Shape, Ground = b.Ground, Y = b.Y, Spots = l.Spots.Select(s => (x * s.Pos, (x.Basis * s.Dir).Normalized(), s.Drive, s.Along)).ToArray(), Ways = l.Drives.Select(w => w.Select(q => x * q).ToArray()).ToArray() }; if (_lots.Count > 1500) _lots.Clear(); _lots[b.Id] = g; return g;
    }

    /// <summary>A line of points with rounded corners, and how far along each one lies.</summary>
    internal sealed class LotTrack
    {
        public readonly List<Vector3> P = new(); public readonly List<float> At = new(); public float Length => At[^1];
        public LotTrack(List<Vector3> raw, float round)
        {
            var l = new List<Vector3> { raw[0] }; for (int i = 1; i < raw.Count; i++) if (raw[i].DistanceSquaredTo(l[^1]) > 0.04f) l.Add(raw[i]); if (l.Count == 1) l.Add(l[0] + Vector3.Right * 0.05f);
            for (int i = 0; i < l.Count; i++)
            {
                if (i == 0 || i == l.Count - 1) { Add(l[i]); continue; } var a = l[i - 1] - l[i]; var b = l[i + 1] - l[i]; float ra = Math.Min(round, a.Length() * (i == 1 ? 0.95f : 0.48f)), rb = Math.Min(round, b.Length() * (i == l.Count - 2 ? 0.95f : 0.48f)); var p0 = l[i] + a.Normalized() * ra; var p2 = l[i] + b.Normalized() * rb; for (int k = 0; k <= 7; k++) { float t = k / 7f, u = 1 - t; Add(p0 * (u * u) + l[i] * (2 * u * t) + p2 * (t * t)); }
            }
        }
        void Add(Vector3 p) { if (P.Count == 0) { P.Add(p); At.Add(0); return; } float d = p.DistanceTo(P[^1]); if (d < 0.02f) return; P.Add(p); At.Add(At[^1] + d); }
        public Vector3 Spot(float s) { s = Math.Clamp(s, 0, Length); int lo = 0, hi = P.Count - 1; while (lo < hi - 1) { int m = (lo + hi) / 2; if (At[m] <= s) lo = m; else hi = m; } return P[lo].Lerp(P[hi], Math.Clamp((s - At[lo]) / Math.Max(0.001f, At[hi] - At[lo]), 0, 1)); }
        /// <summary>Where a car's length points when its middle is here.</summary>
        public Vector3 Heading(float s) { var d = Spot(s + 1.3f) - Spot(s - 1.3f); return d.LengthSquared() < 1e-5f ? Vector3.Zero : d.Normalized(); }
    }

    static Vector3 PointOn(Vector3[] way, float along, out Vector3 dir) { dir = (way[1] - way[0]).Normalized(); for (int i = 0; i + 1 < way.Length; i++) { float l = way[i].DistanceTo(way[i + 1]); if (l > 0.01f) dir = (way[i + 1] - way[i]) / l; if (along <= l || i + 2 == way.Length) return way[i] + dir * Math.Min(along, l); along -= l; } return way[^1]; }
    static List<Vector3> WayTo(Vector3[] way, float along) { var l = new List<Vector3>(); float at = 0; for (int i = 0; i < way.Length; i++) { if (i > 0) at += way[i].DistanceTo(way[i - 1]); if (at >= along - 0.3f) break; l.Add(way[i]); } l.Add(PointOn(way, along, out _)); return l; }

    /// <summary>Somebody else is on the driveway: one at a time.</summary>
    bool LotInUse(Car v) => _lotBusy.TryGetValue(v.Spot.LotId, out var o) && o != v && !o.Gone && o.Parking != 0;
    /// <summary>The line off the road, down the driveway and into the bay. The car stays in its lane until it is nearly there, so it doesn't cut across the cars parked beside the driveway.</summary>
    static void PlanIn(Car v) { var b = v.Spot; float to = (b.Lane[0] - v.Pos).Dot(v.Dir); var pts = new List<Vector3> { v.Pos, v.Pos + v.Dir * Math.Max(1.2f, to) }; pts.AddRange(WayTo(b.Lane, b.LaneAt)); pts.Add(b.P); v.Track = new LotTrack(pts, 5.5f); v.U = 0; v.L = v.Track.Length; }
    /// <summary>Takes the driveway for itself and turns in.</summary>
    void DriveIn(Car v) { var b = v.Spot; var a = PointOn(b.Lane, b.LaneAt, out _); if ((b.P - a).Dot(b.D) < 0 && b.P.DistanceTo(a) > 1) b.D = -b.D; _lotBusy[b.LotId] = v; }
    static CarLights Side_(Car v, Vector3 to) => (to - v.Pos).Dot(new Vector3(-v.Dir.Z, 0, v.Dir.X)) > 0 ? CarLights.Right : CarLights.Left;

    /// <summary>Backs out of a bay and drives to the street. The car joins the road only once it gets there.</summary>
    bool DriveOut(Car v, Bay from)
    {
        if (from.Lane == null || _lotBusy.TryGetValue(from.LotId, out var o) && !o.Gone && o.Parking != 0) return false; var a = PointOn(from.Lane, from.LaneAt, out var deep); v.Spot = from; v.Pos = from.P; v.Dir = from.D; v.V = 0; v.Off = true; var home = WayTo(from.Lane, from.LaneAt); home.Reverse();
        if ((a - from.P).Dot(from.D) > 0) { home.Insert(0, from.P); v.Track = new LotTrack(home, 4.2f); v.Parking = 5; } // it stands with its nose to the way out
        else { v.Track = new LotTrack(new List<Vector3> { from.P, a, a + deep * 3.2f }, 4); v.Parking = 4; } v.U = 0; v.L = v.Track.Length; from.Taken = false; from.Since = _clock; _lotBusy[from.LotId] = v; Cars.Add(v); _manoeuvre.Add(v); return true;
    }

    /// <summary>For tests: as up to 7.2, when a car that waited at the street made whoever came along brake for it.</summary>
    public static bool OldYield;
    /// <summary>How far before the end of a driveway the middle of a car stops, so that its nose is still off the street.</summary>
    static float Rest(Car v) => v.Len * 0.5f + 0.4f;
    /// <summary>Somebody on the street who is about to turn into the very driveway we stand in: they can't before we are out, so they let us.</summary>
    static bool ForUs(Car o, Car v) => !OldYield && o.Spot is { } b && b.Lane != null && b.LotId == v.Spot.LotId && o.Parking == 0;
    /// <summary>Seconds at the street before somebody who wants to go to the left gives up and turns right.</summary>
    const float Patience = 14;
    /// <summary>One step along a driveway, in or out.</summary>
    void StepLot(Car v, float dt)
    {
        if (!_c.Net.Edges.TryGetValue(v.Edge, out var e)) { v.Gone = true; return; } var t = v.Track; bool back = v.Parking == 4; float left = v.L - v.U - (v.Parking == 5 ? Rest(v) : 0), bend = 1 - Math.Clamp(t.Heading(v.U).Dot(t.Heading(v.U + 3)), -1, 1), top = back ? 1.7f : Mathf.Lerp(4.6f, 1.9f, Math.Clamp(bend * 5, 0, 1)); if (v.Brisk && v.Hold == 0) top = Math.Max(top, 3.4f); /* still in front of somebody */
        // People on the pavement go first.
        bool hold = v.Parking == 2 && v.Hold == 0 && Hold(v, e, dt); if (!back) foreach (var w in Walkers) { var r = w.Pos - v.Pos; float f = r.Dot(v.Dir); if (f > 0 && f < v.Len * 0.5f + 2.6f && r.Dot(new Vector3(-v.Dir.Z, 0, v.Dir.X)) is > -1.5f and < 1.5f and var x) { hold = true; /* somebody who only stands there, waiting to cross, makes room */ if (!OldExit && w.V < 0.1f) w.Room = w.Stepped + new Vector3(-v.Dir.Z, 0, v.Dir.X) * ((x < 0 ? -1.6f : 1.6f) - x); break; } }
        v.V = hold ? Mathf.MoveToward(v.V, 0, dt * 6) : Mathf.MoveToward(v.V, Math.Min(top, 0.35f + Math.Max(0, left) * 0.8f), dt * 2.2f); float ds = Math.Min(v.V * dt, Math.Max(0, left)); v.U += ds; v.Odo += back ? -ds : ds; var was = v.Dir; v.Pos = t.Spot(v.U); var h = t.Heading(v.U); if (h != Vector3.Zero) { if (back) h = -h; v.Dir = v.Dir.Lerp(h, Math.Min(1, dt * 7)).Normalized(); if (v.Dir.LengthSquared() < 0.5f) v.Dir = h; } OffMedian(v, e); SteerFrom(v, was, back ? -ds : ds, dt); v.Lights = back ? CarLights.Brake : v.V < 0.4f ? CarLights.Brake : CarLights.None;
        if (v.Parking == 2)
        {
            // The lane is free again as soon as the back of the car is off it.
            if (v.Hold == 0) { v.Lights |= Side_(v, v.Spot.P); e.C.Closest(Flat(v.Pos), out float d); if (d > e.T.Asphalt + v.Len * 0.5f + 0.3f || v.U > 24) { v.Hold = 1; Quit(v); v.Off = true; } } if (left > 0.12f) return; if (v.Hold == 0) Quit(v); v.Spot.D = v.Dir; v.Spot.P = new Vector3(v.Pos.X, v.Spot.P.Y, v.Pos.Z); v.Spot.Kind = v.Kind; v.Spot.Paint = v.Paint; v.Spot.Taken = true; v.Spot.Since = _clock; v.Gone = true; Free(v); return;
        }
        if (v.Parking == 4) { if (left > 0.1f) return; var home = WayTo(v.Spot.Lane, v.Spot.LaneAt); home.Reverse(); home.Insert(0, v.Pos); v.Track = new LotTrack(home, 3.5f); v.U = 0; v.L = v.Track.Length; v.Parking = 5; v.V = 0; return; }
        // At the pavement: into the lane when there is room, or somebody lets us in.
        if (left > 0.3f || v.Fade > 0) return; v.Wait += dt; float mouth = e.C.Closest(Flat(v.Spot.Lane[0]), out _); if (v.Way != 0) mouth = e.Length - mouth; bool over = Opposite(e, Place(e, v.Way, mouth, 0, out var ahead), ahead, v.Pos);
        if (over && e.T.Divided) { if (_c.Onward(e, (byte)(1 - v.Way), v.Way == 0 ? mouth : e.Length - mouth, v.T) is not { } r) { Vanish(v); return; } var place = v.Spot; Adopt(v, e, r); v.Spot = place; v.Track = t; return; } // the other way is behind a median
        // Too busy to get across: out to the right, and there by another way.
        if (over && !OldExit && v.Wait > Patience && v.Gave < 2 && (_tick + v.P.Seed) % 15 == 0) { v.Gave++; if (_c.Otherwise(v.T, e, v.Way == 0 ? mouth : e.Length - mouth, (byte)(1 - v.Way)) is { } right) { float waited = v.Wait; var place = v.Spot; int gave = v.Gave; Adopt(v, e, right); v.Spot = place; v.Track = t; v.Gave = gave; v.Wait = waited * 0.5f; WentRight++; return; } }
        if (v.Wait > 3) { _asking.Add((e.Id, v.Way, mouth - 2, mouth + 9, _tick, OldYield ? -2 : over && !OldSides ? 0 : Math.Max(0, e.CarLanes(v.Way) - 1))); if (over) _asking.Add((e.Id, 1 - v.Way, e.Length - mouth - 7, e.Length - mouth + 2, _tick, -2)); } if ((_tick + v.P.Seed) % 3 != 0) return; float s = mouth + 6.5f; s = Math.Clamp(s, CutIn(e, v.Way) + v.Len * 0.5f + 0.5f, Math.Max(CutIn(e, v.Way) + v.Len * 0.5f + 0.6f, e.Length - CutOut(e, v.Way) - v.Len * 0.5f - 0.5f)); v.Want = PickLane(v, e); int lane = over && !OldSides ? 0 /* to the left into the inner lane, never across it */ : Math.Max(0, e.CarLanes(v.Way) - 1); bool pushy = v.Wait > 9; var at = Place(e, v.Way, s, Side(e, v.Way, lane, s), out var dd); v.Lights = Side_(v, at) | CarLights.Brake;
        foreach (var o in Queue(e.Id, v.Way, lane)) if (o.S < s && s - o.S < (pushy && o.V < 2 ? 6.8f : 8.5f + o.V * (ForUs(o, v) ? 0.8f : pushy && !OldYield ? 2 /* a smaller gap will do by now */ : 2.6f)) || o.S >= s && o.Tail - s < v.Len * 0.5f + (pushy ? 0.8f : 2)) { if (OldYield && pushy && o.S < s && (OldPullOut || Polite(o) && (!over || (OldExit ? AcrossFree(e, v.Way, s, true) : LeftFree(v, e, mouth, s, CrossSpeed))))) { o.V = Math.Min(o.V, Math.Max(0, (s - o.Nose - 6) * 0.6f)); if (o.V < 1) o.Let += dt * 3; } /* only while the rest of the way is free, and nobody lets others in for ever: with an open road ahead that looked like a car that stops for nothing */ return; }
        if (!OldExit && Through(e, v.Way, s, pushy && !OldYield ? 2 : 2.6f, 8.5f, lane)) return;
        if (over && (OldExit ? !AcrossFree(e, v.Way, s, true) : !LeftFree(v, e, mouth, s, CrossSpeed))) return; float u0 = v.U, l0 = v.L; v.Track = null; v.Parking = 1; if (s - mouth < 3.5f) Bend(v, v.Pos, v.Dir, at, dd); else { v.Track = new LotTrack(new List<Vector3> { v.Pos, Place(e, v.Way, mouth, Side(e, v.Way, lane, mouth), out _), at }, 5.5f); v.U = 0; v.L = v.Track.Length; } SweepOf(v); if (Taken(v, e, 1, 999) || Clash(v) || !Join(v, e, v.Way, lane, s)) { v.Track = t; v.Parking = 5; v.U = u0; v.L = l0; SweepOf(v); return; } v.Off = false; v.Brisk = over && !OldExit; v.Lat = Side(e, v.Way, lane, s); v.Wait = v.Held = 0; Free(v);
        void Free(Car c) { if (c.Spot != null && _lotBusy.TryGetValue(c.Spot.LotId, out var x) && x == c) _lotBusy.Remove(c.Spot.LotId); }
    }
}
