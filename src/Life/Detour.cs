using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Cars and people on the streets after an edit of the roads: only those whose way leads over the changed place are asked, and they look for a way around it near by, not for a new one across the whole city.</summary>
public partial class Life
{
    /// <summary>Roads touched by the edits since the streets were last looked at, by number. Null: nobody knows, everybody is asked.</summary>
    HashSet<int> _edited;
    void SeeEdits() { _edited = null; if (_c.EditsSince(_roads) is not { } l) return; _edited = new(); foreach (var x in l) { foreach (var e in x.Edges) _edited.Add(e.Id); _edited.UnionWith(x.Removed); } }
    bool Concerned(Trip t) { if (_edited == null) return true; foreach (int id in t.Edges) if (_edited.Contains(id)) return true; return false; }

    /// <summary>Whether this way goes on from its i-th piece to the next as the roads are now.</summary>
    bool GoesOn(Trip t, int i)
    {
        if (!_c.Net.Edges.TryGetValue(t.Edges[i], out var e) || !_c.Net.Edges.TryGetValue(t.Edges[i + 1], out var f)) return false; var n = t.Dirs[i] == 0 ? e.B : e.A; if (n.Legs.Length < 2 && e != f) return false;
        int a = LegOf(n, e, t.Dirs[i] == 1), b = LegOf(n, f, t.Dirs[i + 1] == 0); return a >= 0 && b >= 0 && (a == b ? !float.IsInfinity(City.TurnBack(n, a, t.Mode == Mode.Truck)) : n.May(a, b));
    }
    /// <summary>Another way to where this trip goes: around the place where it is broken and then on as before. Only where that is close to its end, or there is no such way, one is looked for from scratch.</summary>
    Trip Around(RoadEdge on, byte way, float s, Trip t, int from)
    {
        int n = t.Edges.Length, bad = from; for (int i = n - 2; i >= from; i--) if (!GoesOn(t, i)) { bad = i; break; }
        if (!City.StartOver && n - bad > 10) { if (_c.Rejoin(on, way, s, t, bad + 3) is { } near && Allowed(near, 0)) return near; if (n - bad > 40 && _c.Rejoin(on, way, s, t, bad + 20, 2500) is { } far && Allowed(far, 0)) return far; }
        return _c.Onward(on, way, s, t, most: _c.Net.Edges.Count >= City.BigFrom && !City.StartOver ? 6000 : int.MaxValue);
    }
}
