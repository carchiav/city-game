using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Trees people plant: along streets, in avenue medians and in gardens, chosen for the climate.</summary>
public sealed partial class City
{
    // Street trees belong to their road: they come and go with it, are not saved, and are told apart by a turn below -10.
    readonly Dictionary<int, List<Vector2>> _lined = new();
    public static bool IsStreetTree(in TreeInst t) => t.Rot < -10;

    static float Hash01(float a, float b, int salt) { unchecked { uint h = (uint)(int)(a * 16) * 2654435761u ^ (uint)(int)(b * 16) * 2246822519u ^ (uint)salt * 3266489917u; h ^= h >> 15; h *= 2246822519u; h ^= h >> 13; h *= 3266489917u; h ^= h >> 16; return (h & 0xffffff) / 16777216f; } }

    /// <summary>What a garden tree is here. In dry country oaks and maples give way to palms, live oaks and eucalyptus.</summary>
    public TreeInst Local(TreeInst t)
    {
        if (Here.Climate == 0) { t.Kind = Math.Min(t.Kind, (byte)4); return t; } float r = Hash01(t.X, t.Z, 5), v = 0.85f + 0.3f * Hash01(t.X, t.Z, 6);
        if (t.Kind == 4) { if (r < 0.25f && t.Height < 2.2f) t.Kind = 8; return t; } if (t.Kind > 4) return t;
        if (r < 0.30f) { t.Kind = 5; t.Height = Math.Clamp(t.Height * 1.35f, 7, 16) * v; } else if (r < 0.52f) { t.Kind = 7; t.Height = Math.Clamp(t.Height * 0.85f, 4.5f, 9) * v; } else if (r < 0.62f) { t.Kind = 6; t.Height = Math.Clamp(t.Height * 1.5f, 9, 18) * v; } else t.Height *= 0.85f; return t;
    }

    // Where driveways meet a street: no tree may stand there.
    readonly Dictionary<int, List<(int lot, float s, int side)>> _mouths = new(); readonly HashSet<int> _mouthsNew = new(); readonly HashSet<(int, int)> _mouthLots = new();
    /// <summary>Tells the city where a lot opens onto its street. Cheap to repeat.</summary>
    public void AddMouth(int lot, int which, RoadEdge e, Vector2 at)
    {
        if (e == null || !_mouthLots.Add((lot, e.Id * 8 + which))) return; float s = e.C.Closest(at, out _); int side = (at - e.C.At(s)).Dot(e.C.Right(s)) >= 0 ? 1 : -1; if (!_mouths.TryGetValue(e.Id, out var l)) _mouths[e.Id] = l = new(); l.Add((lot, s, side)); if (_lined.TryGetValue(e.Id, out var trees)) foreach (var t in trees) if (t.DistanceSquaredTo(e.C.At(s) + e.C.Right(s) * side * (e.T.Asphalt + 0.7f)) < 3.4f * 3.4f) { _mouthsNew.Add(e.Id); break; }
    }
    /// <summary>Takes out the trees that stand in new driveways.</summary>
    public void ClearMouths() { if (_mouthsNew.Count == 0) return; var l = _mouthsNew.ToArray(); _mouthsNew.Clear(); LineStreets(l, l); }
    bool InMouth(RoadEdge e, float s, int side) { if (_mouths.TryGetValue(e.Id, out var l)) foreach (var (lot, m, k) in l) if (k == side && MathF.Abs(m - s) < 3.3f && Buildings.ContainsKey(lot)) return true; return false; }

    void LineStreets(IEnumerable<int> gone, IEnumerable<int> now)
    {
        foreach (int id in gone.Concat(now).Distinct().ToArray())
        {
            if (!_lined.Remove(id, out var old) || old.Count == 0) continue; var box = new Rect2(old[0], Vector2.Zero); foreach (var q in old) box = box.Expand(q); var set = new HashSet<(int, int)>(old.Select(q => ((int)(q.X * 20), (int)(q.Y * 20)))); Trees.RemoveWhere(box.Grow(1), t => IsStreetTree(t) && set.Contains(((int)(t.X * 20), (int)(t.Z * 20))));
        }
        foreach (int id in now)
        {
            if (!Net.Edges.TryGetValue(id, out var e) || !e.T.HasWalk || e.T.IsPath || (e.Opt & RoadOpt.Verge) is RoadOpt.Grass or RoadOpt.Paved || e.C.IsArc && e.C.R < 45) continue; var l = new List<Vector2>(); int look = (e.Name ?? "").Aggregate(17, (a, ch) => unchecked(a * 31 + ch)) & 0xffff; bool dry = Here.Climate == 1;
            // Shrubs only: a low hedge along the kerb, broken now and then.
            if ((e.Opt & RoadOpt.Verge) == RoadOpt.Verge)
            {
                for (float s = Math.Max(12, e.CutA + 6); s < e.Length - e.CutB - 6; s += 2.6f) { if (e.BridgeAt(s) || (int)(s / 2.6f) % 9 == 0) continue; foreach (int side in new[] { -1, 1 }) if (!InMouth(e, s, side)) Shrub(e.C.At(s) + e.C.Right(s) * side * (e.T.Asphalt + (e.T.Divided ? 1.0f : 0.75f))); if (e.T.MedianHalf > 1.5f) Shrub(e.C.At(s)); }
                void Shrub(Vector2 q) { l.Add(q); Trees.Add(new TreeInst { X = q.X, Z = q.Y, Kind = dry && Hash01(q.X, q.Y, 9) < 0.4f ? (byte)8 : (byte)4, Height = 0.8f + 0.5f * Hash01(q.X, q.Y, 3), Rot = -20 - 6.28f * Hash01(q.X, q.Y, 4) }, false); }
                if (l.Count > 0) { _lined[id] = l; foreach (int c in l.Select(q => TreeField.ChunkIndex(q.X, q.Y)).Distinct()) Trees.Refresh(c); } continue;
            }
            // One kind of tree per street, the way cities plant them.
            byte kind = dry ? (look % 10) switch { < 4 => (byte)5, < 7 => (byte)1, < 9 => (byte)7, _ => (byte)6 } : (byte)(look % 3); float tall = kind switch { 5 => 13, 6 => 12, 7 => 7, 2 => 8, _ => 7.5f };
            void Put(Vector2 q, float h, byte k) { l.Add(q); Trees.Add(new TreeInst { X = q.X, Z = q.Y, Kind = k, Height = h * (0.85f + 0.3f * Hash01(q.X, q.Y, 3)), Rot = -20 - 6.28f * Hash01(q.X, q.Y, 4) }, false); }
            // Halfway between the lamps, clear of the corners.
            for (int k = 0; 18f + 18f * k < e.Length - e.CutB - 7; k++) { float s = 18f + 18f * k; if (s < e.CutA + 7 || e.BridgeAt(s)) continue; foreach (int side in new[] { -1, 1 }) if (!InMouth(e, s, side)) Put(e.C.At(s) + e.C.Right(s) * side * (e.T.Asphalt + (e.T.Divided ? 0.9f : 0.55f)), tall, kind); if (e.T.MedianHalf > 1) Put(e.C.At(s), dry ? 15 : 7, dry ? (byte)5 : (byte)1); }
            if (l.Count > 0) { _lined[id] = l; foreach (int c in l.Select(q => TreeField.ChunkIndex(q.X, q.Y)).Distinct()) Trees.Refresh(c); }
        }
    }
}