using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>The rush-hour lane as drivers find it (Core/RushLane.cs): by the clock it opens at once, in the street only when the last parked car has gone, and nobody parks in it before the last driver has left it.</summary>
public partial class Life
{
    /// <summary>Directions of roads where somebody is parked in the rush-hour lane, whatever the clock says.</summary>
    readonly HashSet<int> _parkedIn = new();
    /// <summary>Lanes that anybody can drive in here now, and those of them open to ordinary cars.</summary>
    int LanesNow(RoadEdge e, int way) { int n = e.Open(way); return n > 1 && e.Flex && n == e.T.Lanes(way) && _parkedIn.Contains(e.Id * 2 + way) ? n - 1 : n; }
    int CarLanes(RoadEdge e, int way) => e.Flex ? LanesNow(e, way) : e.CarLanes(way);
    /// <summary>Whether a driver may park at this kerb now.</summary>
    bool Offers(RoadEdge e, int way) { if (!e.Flex) return true; if (!e.Parks || !RushLane.Takes(_c.Hour)) return false; float last = e.Length - CutOut(e, way) - RushLane.RightRoom(e, way); foreach (var v in Queue(e.Id, way, e.T.Lanes(way) - 1)) if (v.Tail < last && !Pinched(v, e)) return false; return true; }
    /// <summary>Whether the end of the lane is a turn lane to the right now, while cars are parked further back in it.</summary>
    bool RightOpen(RoadEdge e, int way) => e.Flex && LanesNow(e, way) < e.T.Lanes(way) && RushLane.RightRoom(e, way) > 0;
    /// <summary>Whether the lane is open for a few metres behind the junction, while cars are parked further on in it.</summary>
    bool OutOpen(RoadEdge e, int way) => e.Flex && LanesNow(e, way) < e.T.Lanes(way) && RushLane.OutRoom(e, way) > 0 && On(e.Id) is not { Coarse: true };
    float OutEnd(RoadEdge e, int way) => CutIn(e, way) + RushLane.OutRoom(e, way);
    /// <summary>Somebody who has just come over the junction in that lane and has to be out of it before the first parked car.</summary>
    bool Pinched(Car v, RoadEdge e) => v.Lane == e.T.Lanes(v.Way) - 1 && OutOpen(e, v.Way) && v.S < OutEnd(e, v.Way);
    /// <summary>The same for this car, which turns right there and is past the last parked one.</summary>
    bool MayRight(Car v, RoadEdge e) => v.Turn > 0.6f && RightOpen(e, v.Way) && e.Length - CutOut(e, v.Way) - v.S < RushLane.RightRoom(e, v.Way) - 1;
    /// <summary>The lane is about to be for parking: whoever drives in it moves over.</summary>
    void LeaveLane(RoadEdge e, int way) { if (!e.Parks) return; int ln = e.T.Lanes(way) - 1; foreach (var v in Queue(e.Id, way, ln)) if (v.Want >= ln) v.Want = PickLane(v, e); }
    /// <summary>Somebody is parked in the lane. From three quarters of an hour before the lane opens their drivers come one after the other (StepLeaving). Whoever is left when it opens is gone at once where nobody is looking, and is towed a few minutes later where somebody is.</summary>
    void StillIn(Bay b, RoadEdge e, int way, float fill, bool seen)
    {
        if (!e.Parks && b.Since < 1e8) { if (!seen) { b.Taken = false; b.Since = _clock; b.Fade = 0; return; } if (b.Fade <= 0 && _c.Hour - (_c.Hour < 12 ? RushLane.From1 : RushLane.From2) > Tow) b.Fade = 0.01f; }
        if (b.Since < 1e8 && (!e.Parks || RushLane.Until(_c.Hour) < RushLane.Clear && Mix(b.Id) % 1000 / 1000f >= fill - 0.2f /* a few of them always wait for a gap */)) _goes.Add(b); _parkedIn.Add(e.Id * 2 + way);
    }
    /// <summary>Clock hours after the lane has opened until whoever still stands in it is towed.</summary>
    const float Tow = 0.08f; /// <summary>For tests: how many drove off in time and how many were towed.</summary>
    public int DroveOff, Towed; readonly List<Bay> _goes = new();
    /// <summary>Drivers whose time has come get in and drive off, each as soon as there is a gap. Those who are late get let in.</summary>
    void StepLeaving(float dt, float move)
    {
        for (int i = _goes.Count - 1; i >= 0; i--)
        {
            var b = _goes[i]; if (!b.Taken || b.Since > 1e8 || b.E == null || !_c.Net.Edges.ContainsKey(b.E.Id)) { b.Fade = 0; _goes.RemoveAt(i); continue; } if (b.Fade > 0) { if ((b.Fade += dt / 1.1f) < 1) continue; b.Fade = 0; b.Taken = false; b.Since = _clock; Towed++; _goes.RemoveAt(i); continue; }
            if (move <= 0 || Cars.Count > Limits.cars + 20 || Beside(b, 1)) continue; bool pushy = (b.Ask += move) > 12; if (!pushy && (_tick + (int)(b.Id & 7)) % 8 != 0) continue; if (Leaves(b, pushy, move)) { DroveOff++; b.Ask = 0; _goes.RemoveAt(i); }
        }
    }
    bool Leaves(Bay b, bool pushy, float dt)
    {
        // Into the lane beside it, eight metres on. The last one before a corner makes do with less, and the last one before a joint in the street pulls out on the piece behind it.
        var e = b.E; int way = b.Way; float at = way == 0 ? b.S : e.Length - b.S, s = at + 8, half = VehicleRenderer.Info(b.Kind).Length * 0.5f, end = e.Length - CutOut(e, way); if (s > end - half - 1)
        {
            if (City.RunsOn(e, way == 1) && Beside(way == 0 ? e.B : e.A, e) is { } next && next.Length > 30) { way = (way == 0 ? e.B : e.A) == next.A ? 0 : 1; s = Math.Max(s - end, half + 0.5f) + CutIn(next, way); e = next; } else { s = end - half - 1; if (s < at + 4) return false; }
        }
        int lane = Math.Max(0, CarLanes(e, way) - 1); foreach (var o in Queue(e.Id, way, lane)) if (o.S < s && s - o.S < (pushy && o.V < 2 ? 6.8f : 8 + o.V * 2.6f) || o.S >= s && o.Tail - s < half + (pushy ? 0.8f : 2)) { if (pushy && o.S < s && Polite(o)) { o.V = Math.Min(o.V, Math.Max(0, (s - o.Nose - 6) * 0.6f)); if (o.V < 1) o.Let += dt * 3; } return false; }
        return TripFrom(b, e, way, s) is { } go && Rider(go) is { } p && OutOf(b, e, go, p, s);
    }
    /// <summary>
    /// Whose car this is and where they go now: one of the trips the city worked out that begins right here, in the morning of somebody who lives here and in the afternoon of somebody who has been here and drives home.
    /// Until the car moves nobody has decided that, and it does not matter; once it moves it is that person, for whoever clicks on it.
    /// </summary>
    Trip TripFrom(Bay b, RoadEdge e, int way, float s)
    {
        if (!_c.Traffic.CarTrips.TryGetValue(e.Id, out var l) || l.Count == 0) return null; var here = Flat(b.P); bool home = _c.Hour > 12; Trip best = null; int from = 0; float most = -1e9f; bool ours = false; for (int k = 0, i = _r.Next(l.Count); k < l.Count && k < 160; k++, i = (i + 1) % l.Count)
        {
            var t = l[i]; if (t.Mode != Mode.Car || t.Through || t.To == 0 || _heat.Count > 0 && !Safe(t)) continue; int j = Array.IndexOf(t.Edges, e.Id); if (j < 0) continue; bool near = _c.Buildings.TryGetValue(t.From, out var x) && x.Center.DistanceTo(here) < City.ParkWalk, on = t.Dirs[j] == way && j < t.Edges.Length - 1; if (!near && !on) continue;
            float w = (near ? 10 - x.Center.DistanceTo(here) / City.ParkWalk * 3 : 0) + (on ? 2 : 0) + (t.Back == home ? 4 : 0); if (w > most) { most = w; best = t; from = on ? j : -1; ours = near; }
        }
        if (best == null) return null; if (from >= 0) return new Trip { From = best.From, To = best.To, Wealth = best.Wealth, Mode = Mode.Car, Purpose = best.Purpose, Back = best.Back, Weight = best.Weight, Edges = best.Edges[from..], Dirs = best.Dirs[from..], Meters = best.Meters, Seconds = best.Seconds, Sided = true };
        if (_clock - _sought < 0.15) return null; _sought = _clock; return _c.Onward(e, (byte)way, way == 0 ? s : e.Length - s, best, true); // they live here, but set out the other way: around the block. One such search at a time
    }
    double _sought;
}