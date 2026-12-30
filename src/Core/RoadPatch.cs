using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>A junction and a road written down on their own, for changes that travel between players and for undoing one step without the rest.</summary>
public sealed class NodeRec
{
    public int Id; public Vector2 P; public float Y; public byte Set; public LaneLink[] Links = Array.Empty<LaneLink>();
    public bool Same(NodeRec o) => o != null && P == o.P && Y == o.Y && Set == o.Set && Links.AsSpan().SequenceEqual(o.Links);
}
public sealed class EdgeRec
{
    public int Id, A, B; public byte Kind; public Curve2 C; public float[] Y; public bool[] Bridge; public string Name = ""; public ushort Opt; public float[] Cross = Array.Empty<float>(); public RoadSign[] Signs = Array.Empty<RoadSign>();
    /// <summary>The same piece of road: where it runs and what it is, whatever its heights and markings.</summary>
    public bool Fits(EdgeRec o) => A == o.A && B == o.B && Kind == o.Kind && Alike(C, o.C);
    public bool Same(EdgeRec o) => o != null && Fits(o) && Opt == o.Opt && Name == o.Name && Y.AsSpan().SequenceEqual(o.Y) && Bridge.AsSpan().SequenceEqual(o.Bridge) && Cross.AsSpan().SequenceEqual(o.Cross) && Signs.AsSpan().SequenceEqual(o.Signs);
    public static bool Alike(in Curve2 a, in Curve2 b) => Curves.Same(a, b);
}
/// <summary>What differs between two states of a network. Null means it was not there.</summary>
public sealed class RoadDelta
{
    public readonly List<(int id, NodeRec was, NodeRec now)> Nodes = new(); public readonly List<(int id, EdgeRec was, EdgeRec now)> Edges = new(); public bool Empty => Nodes.Count + Edges.Count == 0;
}

public sealed partial class RoadNetwork
{
    /// <summary>With several players each gives out numbers of its own, so that two roads built at the same moment never share one: player Seat of Seats takes every Seats-th number.</summary>
    public int Seat, Seats = 1;
    int Fresh(int next) => Seats < 2 ? next : next + ((Seat - next) % Seats + Seats) % Seats;

    public static NodeRec Rec(RoadNode n) => new() { Id = n.Id, P = n.P, Y = n.Y, Set = n.Set, Links = n.Links };
    public static EdgeRec Rec(RoadEdge e) => new() { Id = e.Id, A = e.A.Id, B = e.B.Id, Kind = (byte)e.T.Kind, C = e.C, Y = (float[])e.Y.Clone(), Bridge = (bool[])e.Bridge.Clone(), Name = e.Name ?? "", Opt = (ushort)e.Opt, Cross = e.Cross, Signs = e.Signs };

    /// <summary>What changed since a snapshot was taken.</summary>
    public RoadDelta Since(Snapshot s)
    {
        var d = new RoadDelta(); var seen = new HashSet<int>(); foreach (var (id, p, y, set, links) in s.Nodes) { seen.Add(id); var was = new NodeRec { Id = id, P = p, Y = y, Set = set, Links = links }; var now = Nodes.TryGetValue(id, out var n) ? Rec(n) : null; if (!was.Same(now)) d.Nodes.Add((id, was, now)); }
        foreach (var n in Nodes.Values) if (!seen.Contains(n.Id)) d.Nodes.Add((n.Id, null, Rec(n))); seen.Clear();
        foreach (var (id, a, b, kind, c, y, br, name, opt, cross, signs) in s.Edges) { seen.Add(id); var was = new EdgeRec { Id = id, A = a, B = b, Kind = kind, C = c, Y = y, Bridge = br, Name = name ?? "", Opt = opt, Cross = cross, Signs = signs }; var now = Edges.TryGetValue(id, out var e) ? Rec(e) : null; if (!was.Same(now)) d.Edges.Add((id, was, now)); }
        foreach (var e in Edges.Values) if (!seen.Contains(e.Id)) d.Edges.Add((e.Id, null, Rec(e))); return d;
    }
    /// <summary>Whether everything a step changed is still as the step left it. Lights the city put up since then don't count.</summary>
    public bool Untouched(RoadDelta d)
    {
        foreach (var (id, _, now) in d.Edges) { var e = Edges.GetValueOrDefault(id); if (e == null != (now == null) || e != null && !Rec(e).Fits(now)) return false; }
        foreach (var (id, was, now) in d.Nodes) if (was == null && Nodes.TryGetValue(id, out var n) && n.Edges.Any(e => !d.Edges.Any(x => x.id == e.Id))) return false; /* somebody has built on from a junction this step made */
        foreach (var (_, was, now) in d.Edges) if (was != null && now == null && (!Has(was.A) || !Has(was.B))) return false; return true;
        bool Has(int node) => Nodes.ContainsKey(node) || d.Nodes.Any(x => x.id == node && x.was != null);
    }
    public void Undo(RoadDelta d) => Patch(d.Edges.Where(x => x.was == null).Select(x => x.id), d.Nodes.Where(x => x.was == null).Select(x => x.id), d.Nodes.Where(x => x.was != null).Select(x => x.was), d.Edges.Where(x => x.was != null).Select(x => x.was));

    /// <summary>Takes over single junctions and roads as they are written down, heights and all, and touches nothing else. Gives back the roads that could not be built because a junction is missing.</summary>
    public List<int> Patch(IEnumerable<int> goneEdges, IEnumerable<int> goneNodes, IEnumerable<NodeRec> nodes, IEnumerable<EdgeRec> edges)
    {
        var missed = new List<int>(); var links = new List<(RoadNode n, LaneLink[] l)>(); foreach (int id in goneEdges) if (Edges.TryGetValue(id, out var e)) Drop(e);
        foreach (var n in nodes)
        {
            if (Nodes.TryGetValue(n.Id, out var old)) { if (old.P != n.P) { old.P = n.P; foreach (var e in old.Edges) Touch(e); _dirtyN.Add(old); } if (old.Set != n.Set) SetControl(old, n.Set); if (old.Y != n.Y) { old.Y = n.Y; _dirtyN.Add(old); } if (!old.Links.AsSpan().SequenceEqual(n.Links)) links.Add((old, n.Links)); }
            else { var made = AddNode(n.P, n.Y, n.Id); made.Set = n.Set; made.Links = n.Links; }
        }
        foreach (var w in edges)
        {
            if (!Nodes.TryGetValue(w.A, out var a) || !Nodes.TryGetValue(w.B, out var b) || w.Kind >= RoadType.All.Length) { missed.Add(w.Id); if (Edges.TryGetValue(w.Id, out var odd)) Drop(odd); continue; }
            if (Edges.TryGetValue(w.Id, out var e) && Rec(e).Fits(w))
            {
                if ((ushort)e.Opt != w.Opt) { e.Opt = (RoadOpt)w.Opt; Touch(e); } if (!e.Cross.AsSpan().SequenceEqual(w.Cross)) SetCross(e, w.Cross); if (!e.Signs.AsSpan().SequenceEqual(w.Signs)) SetSigns(e, w.Signs); e.Name = w.Name; if (!e.Y.AsSpan().SequenceEqual(w.Y) || !e.Bridge.AsSpan().SequenceEqual(w.Bridge)) { e.Y = (float[])w.Y.Clone(); e.Bridge = (bool[])w.Bridge.Clone(); Touch(e); }
            }
            else { if (e != null) Drop(e); var made = AddEdge(a, b, RoadType.All[w.Kind], w.C, (float[])w.Y.Clone(), (bool[])w.Bridge.Clone(), w.Name, w.Id, (RoadOpt)w.Opt); made.Cross = w.Cross; made.Signs = w.Signs; if (e != null) Carry(e, made); }
        }
        foreach (int id in goneNodes) if (Nodes.TryGetValue(id, out var n) && n.Edges.Count == 0) DropNode(n);
        foreach (var (n, l) in links) if (Nodes.ContainsKey(n.Id)) { SetLinks(n, l); n.Known = null; }
        foreach (var n in _reshaped) n.Flat = Meets(n); foreach (var n in _dirtyN) n.Flat = Meets(n); _reshaped.Clear(); /* the heights are final */ Commit(); return missed;
    }
    /// <summary>A road that was laid anew under its old number keeps its traffic, its wear and its neighborhood.</summary>
    static void Carry(RoadEdge e, RoadEdge to)
    {
        foreach (var (a, b) in new[] { (e.Cars, to.Cars), (e.Trucks, to.Trucks), (e.Walkers, to.Walkers), (e.Why, to.Why), (e.Blocked, to.Blocked), (e.Queue, to.Queue), (e.Fill, to.Fill), (e.Inflow, to.Inflow) }) a.CopyTo(b, 0);
        to.Wear = e.Wear; to.Hood = e.Hood; to.CommuteMin = e.CommuteMin; to.Customers = e.Customers; to.Jobless = e.Jobless; to.JobsNear = e.JobsNear; to.PaidHomes = e.PaidHomes; to.PaidJobs = e.PaidJobs; to.PaidFront = e.PaidFront; to.ParkDay = e.ParkDay; to.ParkNight = e.ParkNight;
    }
}