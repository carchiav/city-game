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
    bool Offers(RoadEdge e, int way) => !e.Flex || e.Parks && RushLane.Room(_c.Hour) > 0.4f && Queue(e.Id, way, e.T.Lanes(way) - 1).Count == 0;
    /// <summary>The lane is about to be for parking: whoever drives in it moves over.</summary>
    void LeaveLane(RoadEdge e, int way) { if (!e.Parks) return; int ln = e.T.Lanes(way) - 1; foreach (var v in Queue(e.Id, way, ln)) if (v.Want >= ln) v.Want = PickLane(v, e); }
    /// <summary>Somebody is parked in the lane. Once traffic should have it, those who are far enough away not to be watched are gone at once; near by they drive off one after the other, and the last ones are towed after a while.</summary>
    void StillIn(Bay b, RoadEdge e, int way, Vector3 cam)
    {
        if (!e.Parks && b.Since < 1e8) { float late = _c.Hour - (_c.Hour < 12 ? RushLane.From1 : RushLane.From2); if (b.P.DistanceTo(cam) > (late > 0.5f ? 60 : 150) || late > 1.2f) { b.Taken = false; b.Since = _clock; return; } } _parkedIn.Add(e.Id * 2 + way);
    }
}