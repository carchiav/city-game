using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// Knitting: a road that was laid in many pieces becomes one between two real junctions, with a line that winds (Chain.cs). For nets that a computer made and for the
/// demo cities. Nothing in the game calls this for a player's own city.
/// </summary>
public sealed class Knitting
{
    /// <summary>How far the new line may lie from the old one in meters, the biggest corner that is rounded off, how long a road may get, and how far heights may differ.</summary>
    public float Aside = 0.35f, Corner = 12 * MathF.PI / 180, Longest = 420, Rise = 0.04f; /// <summary>Freeways and ramps as well. Their merge lanes look at the bend right at a node (MergeLane.cs), so not yet.</summary>
    public bool Fast; /// <summary>Joints that have to stay, whatever the rules say.</summary>
    public Func<RoadNode, bool> Keep; /// <summary>Whether a new road would lie in the ground somewhere. Set by the city.</summary>
    internal Func<RoadEdge, bool> Sunk;
    // What became of it
    public int Joints, Gone, Rounded, Roads; public float Moved, Lifted; public readonly SortedDictionary<string, int> Stay = new(); public readonly Dictionary<int, int> Now = new(); /* old number of a road to the new one */
    /// <summary>With what only the city around the net can tell.</summary>
    internal Knitting For(City c) { Sunk = c.Sunk; return this; }
    internal void Left(string why, int n = 1) => Stay[why] = Stay.GetValueOrDefault(why) + n;
    public override string ToString() => $"{Joints:N0} joints, {Gone:N0} taken out, {Rounded:N0} of them rounded, {Roads:N0} roads that wind; at most {Moved:0.00} m aside and {Lifted * 100:0} cm up or down; the others stay: {string.Join(", ", Stay.OrderByDescending(x => x.Value).Select(x => $"{x.Value:N0} {x.Key}"))}";
}

public sealed partial class RoadNetwork
{
    readonly record struct Bit(RoadEdge E, bool Flip) { public Curve2 C => Flip ? E.C.Reversed() : E.C; public float Y(float s) => E.HeightAt(Flip ? E.Length - s : s); public RoadNode From => Flip ? E.B : E.A; public RoadNode To => Flip ? E.A : E.B; }

    /// <summary>Why a joint has to stay, or null when the road simply goes on there.</summary>
    static string Needed(RoadNode n, Knitting k)
    {
        var (e, f) = (n.Edges[0], n.Edges[1]); if (e == f) return "a loop"; if (e.T != f.T || e.Name != f.Name) return "another road"; if (e.T.Fast && !k.Fast || e.T.IsRail || e.T.IsSubway) return "freeways and ramps"; bool turned = e.B == n == (f.B == n);
        if (turned && (e.T.OneWay || e.T.Fwd != e.T.Back)) return "against each other"; const RoadOpt ends = RoadOpt.TurnA | RoadOpt.TurnB; if ((e.Opt & ~ends) != ((turned ? Turned(f.Opt) : f.Opt) & ~ends)) return "other lanes or trees"; if (e.Has(e.A == n ? RoadOpt.TurnA : RoadOpt.TurnB) || f.Has(f.A == n ? RoadOpt.TurnA : RoadOpt.TurnB)) return "other lanes or trees";
        if (e.T.TakesMergeLane && (e.Opt & ends) != (turned ? 0 : f.Opt & ends)) return "merge lanes"; if (n.Set != 0 || n.Links.Length > 0 || n.Zebra || n.Rails.Length > 0 && n.Rails.Any(r => r.from == r.to)) return "set by hand"; if (n.Outside) return "the edge of the map"; if (e.Crash > 0 || f.Crash > 0) return "a crash";
        bool over = e.Bridge[0]; if (Array.Exists(e.Bridge, b => b != over) || Array.Exists(f.Bridge, b => b != over)) return "a bridge begins"; if (k.Keep?.Invoke(n) == true) return "asked to stay";
        // A corner further on that is only as wide as this short piece lets it be: it would get wider and take ground from the lots inside it.
        foreach (var x in n.Edges) if (x.Other(n) is { Shape: JunctionShape.Bend } o && o.Legs.Any(l => l.E == x && (l.Want >= x.Length * 0.45f - 0.01f || l.Cut < l.Want - 0.01f))) return "beside a corner";
        foreach (var x in n.Edges) { var p = x.C.Piece(x.A == n ? 0 : x.Length); if (!p.IsArc) continue; if (e.T.OneWay && p.R < 62) return "circles"; if (e.T.Zonable && (p.R - e.T.Half) * 0.55f < 2 * W.Cell) return "tight bends"; }
        return null;
    }

    /// <summary>Takes the joints out where one road simply goes on, and rounds small corners within the distance allowed. Heights and ground stay as they are.</summary>
    public void Knit(Knitting k)
    {
        var free = new HashSet<RoadNode>(); foreach (var n in Nodes.Values) if (n.Edges.Count == 2) { k.Joints++; if (Needed(n, k) is { } why) k.Left(why); else free.Add(n); }
        var done = new HashSet<RoadEdge>(); foreach (var n in free.OrderBy(n => n.Id).ToList())
        {
            if (!free.Contains(n)) continue; /* been through it */
            // Back to where the road begins, then along it.
            var at = n; var e = n.Edges[0]; if (e.T.OneWay ? e.B != n : false) e = n.Edges[1]; var first = e; while (true) { var o = e.Other(at); if (!free.Contains(o)) { at = o; break; } var x = o.Edges[0] == e ? o.Edges[1] : o.Edges[0]; at = o; if (x == first) break; e = x; }
            var way = new List<Bit>(); while (done.Add(e)) { way.Add(new(e, e.A != at)); at = e.Other(at); if (!free.Contains(at)) break; e = at.Edges[0] == e ? at.Edges[1] : at.Edges[0]; } foreach (var w in way) free.Remove(w.From);
            for (int i = 0; i < way.Count;)
            {
                float len = way[i].E.Length; int to = i + 1; while (to < way.Count && len + way[to].E.Length <= k.Longest && way[to].To != way[i].From) len += way[to++].E.Length;
                if (to < way.Count) k.Left(way[to].To == way[i].From ? "a loop" : "long enough"); while (to > i + 1) { int bad = Weave(way.GetRange(i, to - i), k, out string why); if (bad == 0) break; k.Left(why); to = i + bad; } i = to;
            }
        }
        _reshaped.Clear(); /* nothing is levelled again */ foreach (var n in Nodes.Values) n.Flat = Meets(n); _quiet = true; try { Commit(); } finally { _quiet = false; }
    }
    /// <summary>Nobody is told: the city around this net is written down and opened again.</summary>
    bool _quiet;

    /// <summary>Makes one road of several. Returns 0, or how many of them may still go together when a joint is in the way.</summary>
    int Weave(List<Bit> way, Knitting k, out string why)
    {
        why = null; var t = way[0].E.T; var line = new List<Curve2>(); int rounded = 0; float most = 0;
        for (int i = 0; i < way.Count; i++)
        {
            var c = way[i].C; var parts = Enumerable.Range(0, c.Count()).Select(q => c.Part(q)).ToList(); if (i > 0)
            {
                var a = line[^1]; var b = parts[0]; float turn = MathF.Abs(a.Dir(a.Length).AngleTo(b.Dir(0))); if (a.B.DistanceTo(b.A) > 0.25f) { why = "a gap"; return i; }
                if (turn > 0.005f || a.B.DistanceTo(b.A) > 0.02f)
                {
                    if (turn > k.Corner) { why = "corners"; return i; } float room = Math.Min(Math.Min(a.Length, b.Length) * 0.45f, 3.6f * k.Aside / Math.Max(turn, 0.01f)); room = Math.Min(room, 30); var one = a.Sub(0, a.Length - room); var two = b.Sub(room, b.Length); var bow = room < 0.3f ? null : PathMaker.Biarc(one.B, one.Dir(one.Length), two.A, two.Dir(0));
                    float least = Math.Max(t.MinRadius, t.Zonable ? 2 * W.Cell / 0.55f + t.Half + 0.5f : t.Half + 4); if (bow == null || bow.Count == 0 || bow.Exists(x => x.IsArc && (x.R < least || MathF.Abs(x.Sweep) > k.Corner * 1.6f))) { why = "corners without room"; return i; }
                    float off = 0; foreach (var x in bow) for (int q = 0; q <= 4; q++) { var p = x.At(x.Length * q / 4); a.Closest(p, out float da); b.Closest(p, out float db); off = Math.Max(off, Math.Min(da, db)); } foreach (var x in new[] { a.B, b.A }) off = Math.Max(off, bow.Min(q => { q.Closest(x, out float d); return d; })); if (off > k.Aside + 0.05f) { why = "corners without room"; return i; }
                    most = Math.Max(most, off); rounded++; line[^1] = one; line.AddRange(bow); parts[0] = two;
                }
            }
            line.AddRange(parts);
        }
        var c2 = Chain.Of(line); float len = c2.Length, was = way.Sum(w => w.E.Length); float Old(float s) { s *= was / len; for (int i = 0; ; i++) { if (i == way.Count - 1 || s <= way[i].E.Length) return way[i].Y(Math.Clamp(s, 0, way[i].E.Length)); s -= way[i].E.Length; } }
        // As many heights as it takes to come as close to the old ones as asked.
        var m = new RoadEdge { T = t, C = c2, Bridge = new[] { way[0].E.Bridge[0], way[0].E.Bridge[0] } }; float up = 0; for (int n = ProfileCount(len), last = n * 3; ; n = Math.Min(last, n + Math.Max(1, n / 4)))
        {
            m.Y = new float[n]; for (int i = 0; i < n; i++) m.Y[i] = Old(len * i / (n - 1)); up = 0; for (float s = 0; s <= len; s += 1.5f) up = Math.Max(up, MathF.Abs(m.HeightAt(s) - Old(s))); bool deep = up <= k.Rise && k.Sunk?.Invoke(m) == true; if (up <= k.Rise && !deep) break; if (n < last) continue; if (deep) { why = "the ground is too high"; return Math.Max(1, way.Count - 1); }
            float worst = 0, sum = 0; int cut = way.Count - 1; for (int i = 0; i < way.Count - 1; i++) { sum += way[i].E.Length * len / was; float d = 0; for (float s = -6; s <= 6; s += 1.5f) d = Math.Max(d, MathF.Abs(m.HeightAt(sum + s) - Old(sum + s))); if (d > worst) { worst = d; cut = i + 1; } } why = "a crest or a dip"; return cut;
        }
        // A road as steep as a wall somewhere is eased when a city opens, all along: then better in pieces, as it was.
        (m.A, m.B) = (way[0].From, way[^1].To); var kept = (float[])m.Y.Clone(); bool eased = Ease(m); m.Y = kept; if (eased) { why = "too steep"; return Math.Max(1, way.Count - 1); }
        var bridge = new bool[m.Y.Length]; Array.Fill(bridge, way[0].E.Bridge[0]); var main = way.OrderByDescending(w => w.E.Length).ThenBy(w => w.E.Id).First(); var (from, to) = (way[0].From, way[^1].To); var f = way[0]; var l = way[^1];
        const RoadOpt ends = RoadOpt.TurnA | RoadOpt.TurnB; var opt = (f.Flip ? Turned(f.E.Opt) : f.E.Opt) & ~ends; if (f.E.Has(f.Flip ? RoadOpt.TurnB : RoadOpt.TurnA)) opt |= RoadOpt.TurnA; if (l.E.Has(l.Flip ? RoadOpt.TurnA : RoadOpt.TurnB)) opt |= RoadOpt.TurnB; if (t.TakesMergeLane) opt = f.Flip ? Turned(f.E.Opt) : f.E.Opt;
        var cross = new List<float>(); var signs = new List<RoadSign>(); float at = 0; foreach (var w in way) { cross.AddRange(w.E.Cross.Select(q => (at + (w.Flip ? w.E.Length - q : q)) * len / was)); signs.AddRange(w.E.Signs.Select(q => q with { S = (at + (w.Flip ? w.E.Length - q.S : q.S)) * len / was })); at += w.E.Length; }
        foreach (var w in way) { Drop(w.E); k.Now[w.E.Id] = main.E.Id; } for (int i = 1; i < way.Count; i++) DropNode(way[i].From); var e = AddEdge(from, to, t, c2, m.Y, bridge, f.E.Name, main.E.Id, opt); e.Cross = cross.OrderBy(q => q).ToArray(); if (signs.Count > 0) e.Signs = signs.ToArray(); foreach (var w in way) { Rename(from, w.E.Id, e.Id); Rename(to, w.E.Id, e.Id); }
        // What is known about the pieces: the average by length, what stands in line at the ends, and fees added up.
        float Mean(Func<RoadEdge, float> v) => way.Sum(w => v(w.E) * w.E.Length) / was; for (int d = 0; d < 2; d++)
        {
            int dd = d; float Along(Func<RoadEdge, float[]> v) => way.Sum(w => v(w.E)[w.Flip ? 1 - dd : dd] * w.E.Length) / was; e.Cars[d] = Along(x => x.Cars); e.Trucks[d] = Along(x => x.Trucks); e.Walkers[d] = Along(x => x.Walkers); e.Time[d] = way.Sum(w => w.E.Time[w.Flip ? 1 - dd : dd]); for (int q = 0; q < 3; q++) e.Why[q * 2 + d] = way.Sum(w => w.E.Why[q * 2 + (w.Flip ? 1 - dd : dd)] * w.E.Length) / was;
            var end = d == 0 ? l : f; int o = end.Flip ? 1 - d : d; e.Queue[d] = end.E.Queue[o]; e.Fill[d] = end.E.Fill[o]; e.Inflow[d] = end.E.Inflow[o]; e.Blocked[d] = end.E.Blocked[o];
        }
        e.BusRiders = way.Max(w => w.E.BusRiders); e.CommuteMin = Mean(x => x.CommuteMin); e.Customers = Mean(x => x.Customers); e.FreightMin = Mean(x => x.FreightMin); e.Jobless = Mean(x => x.Jobless); e.JobsNear = Mean(x => x.JobsNear); e.Wear = Mean(x => x.Wear); e.Hood = main.E.Hood; e.Closed = main.E.Closed; e.Bus = way.Any(w => w.E.Bus); e.Parks = main.E.Parks; e.Comp = main.E.Comp;
        e.PaidHomes = way.Sum(w => w.E.PaidHomes); e.PaidJobs = way.Sum(w => w.E.PaidJobs); e.PaidFront = way.Sum(w => w.E.PaidFront); e.Bays = way.Sum(w => w.E.Bays); e.Drives = way.Sum(w => w.E.Drives); e.ParkDay = way.Sum(w => w.E.ParkDay); e.ParkNight = way.Sum(w => w.E.ParkNight); e.ParkSearch = Mean(x => x.ParkSearch);
        k.Gone += way.Count - 1; k.Rounded += rounded; if (c2.Links != null) k.Roads++; k.Moved = Math.Max(k.Moved, most); k.Lifted = Math.Max(k.Lifted, up); return 0;
    }
}

public sealed partial class City
{
    /// <summary>
    /// This city with its roads knitted (Knitting). Only for the demo cities and for nets that were made by a computer. It comes back as if it had been saved and opened, so that
    /// plots are cut and buildings find their street the way they always do; the one it was made from must not be used any more. Count the traffic anew before anybody looks at it.
    /// </summary>
    public City Knit(Knitting k = null) { Net.Knit((k ?? new()).For(this)); return SaveGame.FromBytes(SaveGame.Bytes(this)); }
}