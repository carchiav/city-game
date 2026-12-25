using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Land by the tile: what a tile costs, which ones can be had, and what loses its way off the map when they are bought.</summary>
public sealed partial class City
{
    /// <summary>The country around the first map.</summary>
    public FarLand Land; public FarLand MakeLand() => new(Seed, (MapKind)MapKindId, FarLand.Edge(Hf));
    /// <summary>Trips by car that only cross the city, as a share of the trips people here make by car.</summary>
    public float ThroughShare = 0.05f;

    readonly Dictionary<(int, int), float> _worth = new();
    /// <summary>How useful a tile is, 0.2 for open sea to 1 for level ground. Tiles count from the corner of the square.</summary>
    public float LandWorth(int x, int z)
    {
        var k = (x + W.TX, z + W.TZ); if (_worth.TryGetValue(k, out float v)) return v; Land ??= MakeLand(); float sum = 0; const int n = 8; for (int j = 0; j < n; j++) for (int i = 0; i < n; i++)
        {
            float ax = (k.Item1 + (i + 0.5f) / n) * W.Tile, az = (k.Item2 + (j + 0.5f) / n) * W.Tile, y = Land.At(ax, az, out _); if (y < 1) continue; float s = Math.Max(MathF.Abs(Land.At(ax + 40, az, out _) - y), MathF.Abs(Land.At(ax, az + 40, out _) - y)) / 40; sum += 1 - 0.55f * EnvNoise.Smooth(0.08f, 0.45f, s);
        }
        return _worth[k] = 0.2f + 0.8f * sum / (n * n);
    }
    /// <summary>Raw land, about $700 an acre more for every tile the city already bought: the closer to a big city, the dearer.</summary>
    public double LandPrice(IEnumerable<(int x, int z)> tiles) { int have = Math.Max(0, W.OwnedCount - 4); double sum = 0; foreach (var (x, z) in tiles.OrderByDescending(t => LandWorth(t.x, t.z))) sum += 3e6 * (1 + 0.12 * have++) * LandWorth(x, z) * Here.Build; return Math.Round(sum / 1e5) * 1e5; }

    /// <summary>The tiles out of a wish that can be bought: not owned yet, joined to the city's land by a whole side, and within the longest side the computer can carry.</summary>
    public static List<(int x, int z)> Reachable(IEnumerable<(int x, int z)> wish, out bool tooFar)
    {
        var want = wish.Where(t => !W.Owned(t.x, t.z)).ToHashSet(); tooFar = false; int x0 = 0, z0 = 0, x1 = W.Tiles - 1, z1 = W.Tiles - 1; { x0 = z0 = 999; x1 = z1 = -999; for (int z = 0; z < W.Tiles; z++) for (int x = 0; x < W.Tiles; x++) if (W.Owned(x, z)) { x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); z0 = Math.Min(z0, z); z1 = Math.Max(z1, z); } }
        var got = new List<(int x, int z)>(); var seen = new HashSet<(int, int)>(); var q = new Queue<(int x, int z)>(); void Near(int x, int z) { foreach (var t in new[] { (x + 1, z), (x - 1, z), (x, z + 1), (x, z - 1) }) if (want.Contains(t) && seen.Add(t)) q.Enqueue(t); }
        for (int z = z0; z <= z1; z++) for (int x = x0; x <= x1; x++) if (W.Owned(x, z)) Near(x, z);
        while (q.TryDequeue(out var t)) { int a = Math.Min(x0, t.x), b = Math.Max(x1, t.x), c = Math.Min(z0, t.z), d = Math.Max(z1, t.z); if (Math.Max(b - a, d - c) + 1 > W.Most) { tooFar = true; continue; } (x0, x1, z0, z1) = (a, b, c, d); got.Add(t); Near(t.x, t.z); }
        return got;
    }
    /// <summary>Roads and railroads that leave the map now and would end in the middle of the land once these tiles are the city's.</summary>
    public List<RoadNode> CutOff(IEnumerable<(int x, int z)> tiles)
    {
        var add = tiles.ToHashSet(); var l = new List<RoadNode>(); bool In(float x, float z) { int a = (int)MathF.Floor(x / W.Tile), b = (int)MathF.Floor(z / W.Tile); return W.Owned(a, b) || add.Contains((a, b)); }
        foreach (var net in new[] { Net, Rail }) foreach (var n in net.Nodes.Values) if (n.Edges.Count > 0 && n.Outside && In(n.P.X + 8, n.P.Y) && In(n.P.X - 8, n.P.Y) && In(n.P.X, n.P.Y + 8) && In(n.P.X, n.P.Y - 8)) l.Add(n); return l;
    }
    /// <summary>The same in words, or null when nothing is cut.</summary>
    public static string CutText(List<RoadNode> cut)
    {
        if (cut.Count == 0) return null; int hw = cut.Count(n => n.Edges[0].T.Fast), rail = cut.Count(n => n.Edges[0].T.IsRail), road = cut.Count - hw - rail; var s = new List<string>(); void Say(int k, string one, string many) { if (k > 0) s.Add(k == 1 ? "1 " + one : $"{k} {many}"); }
        Say(hw, "highway", "highways"); Say(road, "road", "roads"); Say(rail, "railroad", "railroads"); return s.Count == 1 ? s[0] : string.Join(", ", s.Take(s.Count - 1)) + " and " + s[^1];
    }
}