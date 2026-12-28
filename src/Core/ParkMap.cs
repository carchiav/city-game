using System;
using Godot;

namespace CityGame;

/// <summary>What the parking map shows: how many places take cars at this hour, and how many of them are free.</summary>
public sealed partial class City
{
    /// <summary>Places at the kerb that can be used at this hour, and those that are free. A rush-hour lane has none while traffic drives in it.</summary>
    public (float places, float free) KerbNow(RoadEdge e) { float n = KerbBays(e) * (e.Flex ? RushLane.Room(Hour) : 1); return n < 0.5f ? (0, 0) : (n, Math.Max(0, n - KerbUse(e) * KerbBays(e))); }
    /// <summary>The same in a public lot or garage.</summary>
    public (float places, float free) LotNow(Building b) { float n = b.Civic?.Bays ?? 0; if (n <= 0 || b.State != BuildState.Active) return (0, 0); float full = LotUse.TryGetValue(b.Id, out var u) ? Math.Clamp(Mathf.Lerp(u.night, u.day, Daytime), 0, 1) : 0; return (n, n * (1 - full)); }
    /// <summary>Share of the drivers who look for a place on this road at this hour and find none.</summary>
    public float ParkMiss(RoadEdge e) => Math.Clamp(Mathf.Lerp(e.ParkNight, e.ParkDay, Daytime) - 1, 0, 1);
    /// <summary>Color of a road on the parking map, on the scale of the traffic map: 0 plenty of free places, 0.6 filling up, 1 full, more where drivers find none. NoParks where nobody can park and nobody wants to.</summary>
    public float ParkLook(RoadEdge e)
    {
        var (n, free) = KerbNow(e); float miss = ParkMiss(e); if (e.T.IsRamp || n <= 0 && e.Length < 60) return NoParks; /* bits of road at a junction: people park around the corner */ if (n <= 0) return Mathf.Lerp(e.ParkNight, e.ParkDay, Daytime) > 0.5f && !e.T.Fast && !e.T.IsPath ? 1 + miss * 0.4f : NoParks; return miss > 0.02f ? 1 + miss * 0.4f : Math.Clamp(1 - free / n, 0, 1);
    }
    public const float NoParks = 1.5f;
}