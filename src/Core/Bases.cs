using System.Collections.Generic;
using System.Linq;

namespace CityGame;

/// <summary>
/// Closed ground such as an air base: real streets and buildings that belong to somebody else. Its homes and jobs are not the city's (people, jobs, demand, averages, needs, taxes, services),
/// it brings its own power and water, and nothing in it grows, burns or is given up. Only its traffic is counted, with the same equations, as long as its streets have no way to the city's.
/// </summary>
public sealed partial class City
{
    /// <summary>Makes a building part of closed ground, for good. It is full and supplied from now on.</summary>
    public void Enclose(Building b)
    {
        if (b == null) return; b.Base = b.Fixed = b.Gift = b.Powered = b.Watered = true; b.State = BuildState.Active; b.Progress = 1; b.Occupancy = b.Civic != null ? 1 : System.Math.Max(b.Occupancy, 0.92f); b.Unhappy = b.Burnt = b.Growth = 0; ServicesDirty = true; _shapedAt = System.Math.Min(_shapedAt, Day - 3); BuildingChanged?.Invoke(b);
    }

    bool _anyClosed;
    /// <summary>Finds the streets of closed ground: pieces of the network with such buildings, no building of the city and no way off the map. Joined to the city's streets they are ordinary ones, and the base keeps its cars to itself.</summary>
    void MarkClosed()
    {
        bool any = Buildings.Values.Any(b => b.Base); if (!any) { if (_anyClosed) foreach (var e in Net.Edges.Values) e.Closed = false; _anyClosed = false; return; }
        _anyClosed = true; var theirs = new HashSet<int>(); foreach (var b in Buildings.Values) if (b.Base && b.Edge != null) theirs.Add(b.Edge.Id); var ours = new HashSet<int>(); foreach (var b in Buildings.Values) if (!b.Base && b.Edge != null) ours.Add(b.Edge.Id);
        var seen = new HashSet<int>(); var q = new Stack<RoadNode>(); var piece = new List<RoadEdge>(); foreach (var n in Net.Nodes.Values)
        {
            if (!seen.Add(n.Id)) continue; q.Push(n); piece.Clear(); bool has = false, open = false; while (q.Count > 0) { var x = q.Pop(); open |= x.Outside; foreach (var e in x.Edges) { if (e.A == x) { piece.Add(e); has |= theirs.Contains(e.Id); open |= ours.Contains(e.Id); } var o = e.Other(x); if (seen.Add(o.Id)) q.Push(o); } }
            foreach (var e in piece) e.Closed = has && !open;
        }
    }
}
