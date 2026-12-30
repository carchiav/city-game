using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// What the last edits of the roads changed. RoadsVersion only says that something did, and whoever kept notes about roads started over with the whole city: forty thousand junctions for one new street.
/// With this they look at the places that changed. Whoever has not looked for a long time, or after an edit of half the city, is told so (null) and does it all again.
/// </summary>
public sealed partial class City
{
    /// <summary>One edit: roads that are new, were built anew or meet others now, junctions that did, and the roads that are gone.</summary>
    public sealed record RoadEdit(int Version, HashSet<RoadEdge> Edges, HashSet<RoadNode> Nodes, HashSet<int> Removed, RoadEdge[] Gone);
    const int EditsKept = 64, EditMost = 3000; readonly List<RoadEdit> _edits = new(); static readonly List<RoadEdit> NoEdits = new();
    /// <summary>For tests: everybody starts over after every edit, as up to 7.3.</summary>
    public static bool StartOver;
    void NoteEdit(HashSet<RoadEdge> edges, HashSet<RoadNode> nodes, HashSet<int> removed) { if (edges.Count + removed.Count > EditMost) { _edits.Clear(); return; } _edits.Add(new(RoadsVersion, edges, nodes, removed, Net.LastGone)); if (_edits.Count > EditsKept) _edits.RemoveAt(0); }
    /// <summary>The edits after this version, oldest first; null when they are not known any more.</summary>
    public List<RoadEdit> EditsSince(int version) { if (version == RoadsVersion) return NoEdits; int n = RoadsVersion - version; return StartOver || version < 0 || n < 0 || n > _edits.Count || _edits[^n].Version != version + 1 ? null : _edits.GetRange(_edits.Count - n, n); }
    /// <summary>Whether any road that came, went or changed since then is one of these. Also true when nobody knows.</summary>
    public bool Touched(int version, Func<RoadEdge, bool> these) { if (EditsSince(version) is not { } l) return true; foreach (var x in l) { foreach (var e in x.Edges) if (these(e)) return true; foreach (var e in x.Gone) if (these(e)) return true; } return false; }
    /// <summary>Every road that is there now and was touched since then.</summary>
    public static HashSet<RoadEdge> Alive(List<RoadEdit> l, RoadNetwork net) { var set = new HashSet<RoadEdge>(); foreach (var x in l) foreach (var e in x.Edges) if (net.Edges.TryGetValue(e.Id, out var now) && now == e) set.Add(e); return set; }

    /// <summary>Streets whose driveways changed since their marks were last painted (Game.PushEdits).</summary>
    public readonly HashSet<int> Marked = new();
    /// <summary>The roads whose marks may be others after these edits: also those that meet a changed road at its far end, where the lanes are shared out anew, and those with new driveways.</summary>
    public HashSet<RoadEdge> Remark(HashSet<RoadEdge> some) { var l = new HashSet<RoadEdge>(some); for (int k = 0; k < 2; k++) foreach (var e in l.ToArray()) { l.UnionWith(e.A.Edges); l.UnionWith(e.B.Edges); } foreach (int id in Marked) if (Net.Edges.TryGetValue(id, out var e)) l.Add(e); Marked.Clear(); return l; }
    /// <summary>The marks of KerbMarks and LaneMarks for some roads only.</summary>
    public void MarksOf(IEnumerable<RoadEdge> roads, byte[] kerbs, byte[] arrows)
    {
        foreach (var e in roads)
        {
            if (e.Slot < 0) continue; int at = e.Slot * 32; if (at + 32 <= kerbs.Length)
            {
                Array.Clear(kerbs, at, 32); if (e.T.Parking > 0 && _mouths.TryGetValue(e.Id, out var l)) foreach (var (lot, m, side) in l) if (Buildings.TryGetValue(lot, out var b)) { float room = DriveRoom(e, b), q = m - BayAt(e, 0, side), step = Stalls(e).step; for (int i = Math.Max(0, (int)MathF.Floor((q - room) / step) + 1); i < 128 && i * step < q + room; i++) kerbs[at + (side > 0 ? 16 : 0) + i / 8] |= (byte)(1 << i % 8); }
                if (e.T.Parking > 0 && e.Cross.Length > 0) for (int side = -1; side <= 1; side += 2) for (int i = 0; i < 128; i++) { float q = BayAt(e, i, side); if (q > e.Length) break; if (e.CrossNear(q, RoadEdge.CrossClear)) kerbs[at + (side > 0 ? 16 : 0) + i / 8] |= (byte)(1 << i % 8); }
            }
            at = e.Slot * 4; if (at + 4 > arrows.Length) continue; Array.Clear(arrows, at, 4); foreach (var n in e.A == e.B ? new[] { e.A } : new[] { e.A, e.B }) foreach (var l in n.Legs) if (l.E == e && l.CanArrive) { int a = LaneRules.Arrows(e, l.Way); arrows[at + l.Way * 2] = (byte)a; arrows[at + l.Way * 2 + 1] = (byte)(a >> 8); }
        }
    }

    /// <summary>Of the ways of lines found before (_ways) only those go that an edit since can have touched: a way that goes by the changed place, or a better one that does, takes at least as long as the straight line there and on at the speed of the fastest train.</summary>
    bool StillBest(int version)
    {
        if (Net.Edges.Count < BigFrom || EditsSince(version) is not { } l) return false; const float Fastest = 21; var near = new List<Rect2>(); foreach (var x in l) { bool any = false; Rect2 r = default; foreach (var e in x.Edges.Concat(x.Gone)) { var b = e.C.Bounds(1); r = any ? r.Merge(b) : b; any = true; } if (any) near.Add(r); }
        static float Far(Rect2 r, Vector2 p) => p.DistanceTo(p.Clamp(r.Position, r.End)); var drop = new List<(TransitKind, RoadEdge, float, RoadEdge, float, byte, float, byte)>();
        foreach (var (k, had) in _ways) { Vector2 a = k.Item2.C.At(k.Item3), b = k.Item4.C.At(k.Item5); foreach (var r in near) if (had.way == null || Far(r, a) + Far(r, b) <= had.time * Fastest) { drop.Add(k); break; } } foreach (var k in drop) _ways.Remove(k); return true;
    }

    /// <summary>In a very big city somebody with a long way still to go only looks for a way around what is in front of them, and then goes on as before: one search from end to end of a county took 100 ms, for a single car that wanted to turn from the wrong lane. "most" is how far to look when that finds nothing.</summary>
    Trip AroundHere(RoadEdge at, byte way, float s, Trip was, bool leave, Func<RoadEdge, int, float> first, ref int most)
    {
        if (most != int.MaxValue || StartOver || Net.Edges.Count < BigFrom) return null; int n = was.Edges.Length, i = n == 0 ? -1 : Array.LastIndexOf(was.Edges, at.Id); most = n == 0 ? 20000 : 6000; if (i < 0) return null;
        if (n - i > 24 && Rejoin(at, way, s, was, i + 10, 900, leave, first) is { } near) return near; return n - i > 60 ? Rejoin(at, way, s, was, i + 35, 2500, leave, first) : null;
    }
    /// <summary>The same trip for somebody who is on the road already and gets back to it at its j-th piece. Null when there is no such way near by.</summary>
    public Trip Rejoin(RoadEdge at, byte way, float s, Trip was, int j, int most = 900, bool leave = false, Func<RoadEdge, int, float> first = null)
    {
        if (!Net.Edges.TryGetValue(was.Edges[j], out var to)) return null; var r = Drive(at, s, way, to, was.Dirs[j] == 0 ? to.Length : 0, was.Dirs[j], was.From, was.Mode == Mode.Truck, leave, first, most); if (r == null) return null;
        return new Trip { From = was.From, To = was.To, Wealth = was.Wealth, Mode = was.Mode, Purpose = was.Purpose, Back = was.Back, Weight = was.Weight, Meters = was.Meters, Seconds = was.Seconds, Sided = true, Edges = r.Edges.Concat(was.Edges.Skip(j + 1)).ToArray(), Dirs = r.Dirs.Concat(was.Dirs.Skip(j + 1)).ToArray() };
    }
}
