using System.Collections.Generic;

namespace CityGame;

/// <summary>
/// Questions the driving asks for every car in every frame, as plain loops. Written as a lambda each of them left a small object behind, whether it was asked or not: 35 MB a second in a county, a third of all the garbage of the game.
/// </summary>
public sealed partial class Life
{
    static int LegTo(RoadNode n, int id, bool atStart) { var l = n.Legs; for (int i = 0; i < l.Length; i++) if (l[i].E.Id == id && l[i].AtStart == atStart) return i; return -1; }
    bool GateDown(RoadEdge e) { foreach (var x in _gates) if (x.Road == e && x.Gate > 0.05f) return true; return false; }
    /// <summary>Whether somebody else in the junction is on their way into this lane.</summary>
    bool IntoLane(RoadNode n, Car v, int outLeg, int lane) { foreach (var o in InNode(n.Id)) if (o != v && o.To == outLeg && o.NextLane == lane) return true; return false; }
    bool InConflict(Car v, RoadEdge e, RoadNode n, RoadEdge f, int w2, int lane, int leg) { foreach (var o in InNode(n.Id)) if (o.From != leg && Conflict(v, e, n, f, w2, lane, o)) return true; return false; }
    bool Creeping(RoadNode n, int leg) { foreach (var o in InNode(n.Id)) if (o.From == leg && o.Creep) return true; return false; }
    bool StandsAhead(RoadNode n, Car v) { foreach (var o in InNode(n.Id)) if (o != v && o.Edge == v.Edge && o.Lane == v.Lane && o.V < 1) return true; return false; }
    bool StillInWay(Car v, RoadEdge f, int w2, bool gone) { foreach (var o in InNode(v.Node.Id)) if (o != v && !o.Creep && o.From != v.From && Conflict(v, _c.Net.Edges[v.Edge], v.Node, f, w2, v.NextLane, o) && !(gone && LetsGo(o, v))) return true; return false; }
    /// <summary>What a freeway lane asks of a car (metres of room, speed of whoever is there), for StepCar to take into account.</summary>
    readonly List<(float room, float speed)> _wants = new();
}
