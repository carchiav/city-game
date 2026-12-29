using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>A place outside the map: who comes in from there to work, how much work it has for people from here, and how far beyond the edge it lies.</summary>
public sealed class Beyond
{
    public string Name = ""; /// <summary>How many people there would work here if there were posts for them, and how many posts there are open to people from here.</summary>
    public float Workers, Jobs; /// <summary>Minutes from the edge of the map to where they live and work.</summary>
    public float Minutes; /// <summary>The spots where its roads cross the edge, counted from the corner of the first map. A new road off the map belongs to the area with the nearest spot.</summary>
    public readonly List<Vector2> Ways = new();
    /// <summary>What came of it, from the last count: people who come in, and people who go there.</summary>
    public float In, Out;
    public const float Most = 400000, Farthest = 90;
}

public sealed partial class City
{
    /// <summary>The places around the city. Empty: one nameless region behind every road off the map, as big as the roads that lead there, as it always was.</summary>
    public readonly List<Beyond> Areas = new(); public int AreasVersion;
    public const int MostAreas = 12;

    /// <summary>Every road off the map, with a name for it.</summary>
    public List<(RoadNode n, string name, Vector2 spot)> WaysOut() { if (_waysOut != null && _waysRoads == RoadsVersion && _waysSize == Net.Nodes.Count) return _waysOut; _waysRoads = RoadsVersion; _waysSize = Net.Nodes.Count; _reached = null; _waysOut = new(); foreach (var n in Net.Nodes.Values) if (n.Outside && n.Legs.Length > 0) _waysOut.Add((n, n.Legs[0].E.Name is { Length: > 0 } s ? s : "Road", n.P + W.Origin)); return _waysOut; }
    List<(RoadNode n, string name, Vector2 spot)> _waysOut; int _waysRoads = -1, _waysSize, _reachedAt = -1; bool[] _reached;
    /// <summary>Which area lies behind this way out; -1 without any areas.</summary>
    public int AreaAt(Vector2 spot) { int best = -1; float least = 1e18f; for (int i = 0; i < Areas.Count; i++) foreach (var w in Areas[i].Ways) { float d = w.DistanceSquaredTo(spot); if (d < least) { least = d; best = i; } } return best; }
    int[] AreaOfWays(IEnumerable<RoadNode> ways) => ways.Select(n => AreaAt(n.P + W.Origin)).ToArray();

    /// <summary>Areas as the city has them now without saying so: a side of the map each, sharing what the automatic numbers give, so nothing jumps.</summary>
    public void NameAreas()
    {
        if (Areas.Count > 0) return; float was = InCommuters, jobs = OutsideJobs(), workers = Math.Max(InCommuters, OutsideWorkers() * 0.15f); var ways = WaysOut().ToList(); if (ways.Count == 0) return; var side = new[] { "North", "East", "South", "West" };
        int SideOf(Vector2 p) { p -= W.Origin; float n = p.Y, w = p.X, s = W.Size - p.Y, e = W.Size - p.X, m = Math.Min(Math.Min(n, s), Math.Min(e, w)); if (m > 40) { var d = p - new Vector2(W.Size, W.Size) / 2; return MathF.Abs(d.X) > MathF.Abs(d.Y) ? d.X > 0 ? 1 : 3 : d.Y > 0 ? 2 : 0; } return m == n ? 0 : m == e ? 1 : m == s ? 2 : 3; }
        float Size(RoadNode n) => n.Legs[0].E.T.Rank >= 4 ? 3 : n.Legs[0].E.T.Rank == 3 ? 2 : 1; float all = ways.Sum(w => Size(w.n));
        foreach (var g in ways.GroupBy(w => SideOf(w.spot)).OrderBy(g => g.Key)) { float f = g.Sum(w => Size(w.n)) / all; var a = new Beyond { Name = side[g.Key], Jobs = MathF.Round(jobs * f), Workers = MathF.Round(workers * f) }; a.Ways.AddRange(g.Select(w => w.spot)); Areas.Add(a); } AreasChanged();
        for (int i = 0; i < 5 && was > 20; i++) { Labour(); if (InCommuters > was * 0.97f) break; float more = Math.Clamp(was / Math.Max(1, InCommuters), 1.02f, 3); foreach (var a in Areas) a.Workers = MathF.Round(a.Workers * more); } // not every trade finds work, so it takes a few more people for as many to come as before
    }
    public void AreasChanged() { AreasVersion++; } /// <summary>Who works where, worked out at once instead of with the next day.</summary>
    public void WorkNow() { Labour(); ShareAreas(); }
    public Beyond AddArea() { if (Areas.Count == 0) NameAreas(); if (Areas.Count >= MostAreas) return null; var a = new Beyond { Name = "New area", Jobs = 1000, Workers = 1000, Minutes = 10 }; Areas.Add(a); AreasChanged(); return a; }
    /// <summary>This way out leads there from now on.</summary>
    public void Leads(Vector2 spot, Beyond to) { foreach (var a in Areas) a.Ways.RemoveAll(w => w.DistanceTo(spot) < 30); to.Ways.Add(spot); AreasChanged(); }

    /// <summary>Whether any road leads there today.</summary>
    public bool Reached(int area) { var ways = WaysOut(); if (_reached == null || _reachedAt != AreasVersion || _reached.Length != Areas.Count) { _reachedAt = AreasVersion; _reached = new bool[Areas.Count]; foreach (var w in ways) if (AreaAt(w.spot) is >= 0 and var a) _reached[a] = true; } return _reached[area]; }
    float AreaJobs() { float s = 0; for (int i = 0; i < Areas.Count; i++) if (Reached(i)) s += Areas[i].Jobs; return s; }
    float AreaWorkers() { float s = 0; for (int i = 0; i < Areas.Count; i++) if (Reached(i)) s += Areas[i].Workers; return s; }

    /// <summary>How near a neighborhood is to the work outside, 0 to 1, over all areas by the posts (or the workers) they have. Seconds to each area come with every traffic result; until then every way out counts as the nearest.</summary>
    float ToAreas(Hood h, bool workers)
    {
        float s = 0, all = 0; int n = Areas.Count; var t = Traffic.HoodOut; int at = t != null && t.Length > 0 && Traffic.HoodAt.TryGetValue(h.Id, out int i) && t.Length == Traffic.HoodAt.Count * n ? i * n : -1;
        for (int a = 0; a < n; a++) { float w = workers ? Areas[a].Workers : Areas[a].Jobs; if (w <= 0) continue; float sec = at >= 0 ? t[at + a] : h.Exit; if (sec > 1e8f) continue; all += w; s += w * MathF.Exp(-sec / 420 - Areas[a].Minutes / Slack); } return all <= 0 ? 0 : s / all;
    }
    /// <summary>Minutes beyond the edge weigh less than minutes in the city: whoever works far away is used to the drive.</summary>
    const float Slack = 60;

    /// <summary>Shares today's commuters out among the areas, by posts and workers, for the panel and for the cars at the edge.</summary>
    public void ShareAreas() { if (Areas.Count == 0) return; float jobs = Math.Max(1, AreaJobs()), work = Math.Max(1, AreaWorkers()); for (int i = 0; i < Areas.Count; i++) { bool on = Reached(i); Areas[i].Out = on ? OutCommuters * Areas[i].Jobs / jobs : 0; Areas[i].In = on ? InCommuters * Areas[i].Workers / work : 0; } }

    // ------------------------------------------------------------ in files and over the wire

    internal static void WriteAreas(BinaryWriter w, City c) { w.Write((byte)c.Areas.Count); foreach (var a in c.Areas) { w.Write(a.Name); w.Write(a.Workers); w.Write(a.Jobs); w.Write(a.Minutes); w.Write((ushort)a.Ways.Count); foreach (var p in a.Ways) { w.Write(p.X); w.Write(p.Y); } } }
    /// <summary>The next byte, or -1 at the end. Not PeekChar: a packed file cannot be looked ahead in, and that always says it ends.</summary>
    static int More(BinaryReader r) { try { return r.ReadByte(); } catch (EndOfStreamException) { return -1; } }
    /// <summary>Files of format 14 from before there were areas end here.</summary>
    internal static void ReadAreas(BinaryReader r, City c)
    {
        c.Areas.Clear(); int n = More(r); if (n < 0) return; if (n > MostAreas) throw new InvalidDataException("Too many areas"); for (; n > 0; n--) { string name = r.ReadString(); var a = new Beyond { Name = name.Length > 40 ? name[..40] : name, Workers = Sane(r.ReadSingle(), Beyond.Most), Jobs = Sane(r.ReadSingle(), Beyond.Most), Minutes = Sane(r.ReadSingle(), Beyond.Farthest) }; int k = r.ReadUInt16(); if (k > 4000) throw new InvalidDataException("Too many ways out"); for (; k > 0; k--) { var p = new Vector2(r.ReadSingle(), r.ReadSingle()); if (p.IsFinite()) a.Ways.Add(p); } c.Areas.Add(a); } c.AreasVersion++;
        static float Sane(float x, float most) => float.IsFinite(x) ? Math.Clamp(x, 0, most) : 0;
    }

    // ------------------------------------------------------------ on the roads

    /// <summary>What the traffic count needs to know about the areas: which one lies behind each way out, and what it holds.</summary>
    sealed class AreaSnap { public int[] Of = Array.Empty<int>(); public float[] Jobs, In, Seconds; public string[] Name; }
    AreaSnap SnapAreas(IEnumerable<RoadNode> ways) { if (Areas.Count == 0) return null; ShareAreas(); return new AreaSnap { Of = AreaOfWays(ways), Jobs = Areas.Select(a => a.Jobs).ToArray(), In = Areas.Select(a => a.In).ToArray(), Seconds = Areas.Select(a => a.Minutes * 60).ToArray(), Name = Areas.Select(a => a.Name).ToArray() }; }
}
