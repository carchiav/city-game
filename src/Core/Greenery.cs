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

    // Streets without a strip of grass have their trees in the pavement: a turn below -35, and an iron grate over the roots.
    const float Hole = 0.75f; static readonly System.Runtime.CompilerServices.ConditionalWeakTable<TreeField, City> _plantedBy = new(); public static bool InPavement(in TreeInst t) => t.Rot < -35;
    static bool HasStrip(RoadEdge e) => e.T.Shape is RoadKind.Street or RoadKind.Avenue or RoadKind.Road4 or RoadKind.Angled or RoadKind.AngledOneWay or RoadKind.Boulevard;
    /// <summary>Where the grate of a tree in the pavement lies: level across, and as steep along the street as the street is.</summary>
    public static bool Grate(TreeField f, in TreeInst t, out Transform3D at)
    {
        at = default; if (!InPavement(t) || !_plantedBy.TryGetValue(f, out var c)) return false; var q = new Vector2(t.X, t.Z); var e = c.Net.Nearest(q, 16, out float s, x => { x.C.Closest(q, out float d); return x.T.HasWalk && MathF.Abs(d - x.T.Asphalt - Hole) < 0.2f; }); if (e == null) return false;
        float s0 = Math.Max(s - 0.6f, 0), s1 = Math.Min(s + 0.6f, e.Length); Vector2 a = e.C.At(s0), b = e.C.At(s1); var along = new Vector3(b.X - a.X, e.HeightAt(s1) - e.HeightAt(s0), b.Y - a.Y).Normalized(); var across = Vector3.Up.Cross(along).Normalized();
        at = new Transform3D(new Basis(across, along.Cross(across), along), new Vector3(t.X, e.HeightAt(s) + 0.152f, t.Z)); return true;
    }

    static float Hash01(float a, float b, int salt) { unchecked { uint h = (uint)(int)(a * 16) * 2654435761u ^ (uint)(int)(b * 16) * 2246822519u ^ (uint)salt * 3266489917u; h ^= h >> 15; h *= 2246822519u; h ^= h >> 13; h *= 3266489917u; h ^= h >> 16; return (h & 0xffffff) / 16777216f; } }

    /// <summary>What a garden tree is here. In dry country oaks and maples give way to palms, live oaks and eucalyptus.</summary>
    public TreeInst Local(TreeInst t)
    {
        if (Here.Climate == 0) { t.Kind = Math.Min(t.Kind, (byte)4); return t; } float r = Hash01(t.X, t.Z, 5), v = 0.85f + 0.3f * Hash01(t.X, t.Z, 6);
        if (t.Kind == 4) { if (r < 0.25f && t.Height < 2.2f) t.Kind = 8; return t; } if (t.Kind > 4) return t;
        if (r < 0.30f) { t.Kind = 5; t.Height = Math.Clamp(t.Height * 1.35f, 7, 16) * v; } else if (r < 0.52f) { t.Kind = 7; t.Height = Math.Clamp(t.Height * 0.85f, 4.5f, 9) * v; } else if (r < 0.62f) { t.Kind = 6; t.Height = Math.Clamp(t.Height * 1.5f, 9, 18) * v; } else t.Height *= 0.85f; return t;
    }

    // Where driveways meet a street: no tree or shrub may stand there. Per street: which lot, how far along, on which side. Every entry keeps 3.3 m to either side clear; a wide way in has several.
    readonly Dictionary<int, List<(int lot, float s, int side)>> _mouths = new(); readonly Dictionary<int, (Vector2[] at, int street)> _mouthOf = new(); readonly Dictionary<int, long> _replant = new(); const float MouthRoom = 3.3f;
    /// <summary>Tells the city where a lot opens onto its street, as places along its front edge. Replaces what was known of this lot; cheap to repeat.</summary>
    public void SetMouths(Building b, Vector2[] at)
    {
        bool known = _mouthOf.TryGetValue(b.Id, out var o); if (known ? o.street == b.Edge.Id && Same(o.at, at) : at.Length == 0) return; if (known && _mouths.TryGetValue(o.street, out var was)) { was.RemoveAll(m => m.lot == b.Id); _replant[o.street] = 0; Marked.Add(o.street); }
        if (at.Length == 0) { _mouthOf.Remove(b.Id); return; } _mouthOf[b.Id] = (at, b.Edge.Id); if (!_mouths.TryGetValue(b.Edge.Id, out var l)) _mouths[b.Edge.Id] = l = new(); Mouths(b, at, l); _replant[b.Edge.Id] = 0; Marked.Add(b.Edge.Id);
        static bool Same(Vector2[] a, Vector2[] b) { if (a.Length != b.Length) return false; for (int i = 0; i < a.Length; i++) if (a[i].DistanceSquaredTo(b[i]) > 0.01f) return false; return true; }
    }
    static void Mouths(Building b, Vector2[] at, List<(int, float, int)> to) { var c = b.Edge.C; foreach (var p in at) { float s = c.Closest(p, out _); to.Add((b.Id, s, (p - c.At(s)).Dot(c.Right(s)) >= 0 ? 1 : -1)); } }
    /// <summary>The lot is gone, so trees may come back. Not at once: a lot that is only being rebuilt says where its driveways are a moment later.</summary>
    public void DropMouths(int lot) { if (!_mouthOf.Remove(lot, out var o)) return; if (_mouths.TryGetValue(o.street, out var l)) { l.RemoveAll(m => m.lot == lot); if (l.Count == 0) _mouths.Remove(o.street); Marked.Add(o.street); } _replant.TryAdd(o.street, System.Environment.TickCount64 + 2500); }
    /// <summary>Streets where trees are still to be taken out or put back.</summary>
    public int MouthsWaiting => _replant.Count; /// <summary>What keeping driveways clear has cost so far, and the worst frame. For tests.</summary>
    public double MouthMs, MouthWorst;
    /// <summary>Takes out the trees that stand in new driveways and puts back those that may stand again, street by street, for at most so many milliseconds.</summary>
    public void ClearMouths(double ms = 1.5)
    {
        if (_replant.Count == 0) return; long now = System.Environment.TickCount64; var sw = System.Diagnostics.Stopwatch.StartNew(); foreach (var (id, when) in _replant) { if (when > now) continue; _replant.Remove(id); if (Net.Edges.TryGetValue(id, out var e)) { Replant(e); if (e.Signs.Length > 0) SignsMoved?.Invoke(e); } if (sw.Elapsed.TotalMilliseconds > ms) break; } double took = sw.Elapsed.TotalMilliseconds; MouthMs += took; MouthWorst = Math.Max(MouthWorst, took);
    }
    /// <summary>Works out what should grow along a street and changes only what differs.</summary>
    void Replant(RoadEdge e)
    {
        var want = Along(e); _lined.TryGetValue(e.Id, out var have); have ??= new(); var on = new HashSet<(int, int)>(have.Select(Spot)); var next = new HashSet<(int, int)>(want.Select(t => Spot(new Vector2(t.X, t.Z)))); var gone = have.Where(q => !next.Contains(Spot(q))).ToArray(); if (gone.Length > 0) Uproot(gone);
        var fresh = want.Where(t => !on.Contains(Spot(new Vector2(t.X, t.Z)))).ToArray(); foreach (var t in fresh) Trees.Add(t, false); foreach (int c in fresh.Select(t => TreeField.ChunkIndex(t.X, t.Z)).Distinct()) Trees.Refresh(c); if (want.Count > 0) _lined[e.Id] = want.Select(t => new Vector2(t.X, t.Z)).ToList(); else _lined.Remove(e.Id);
    }
    static (int, int) Spot(Vector2 q) => ((int)(q.X * 20), (int)(q.Y * 20));
    void Uproot(IReadOnlyList<Vector2> old) { var box = new Rect2(old[0], Vector2.Zero); foreach (var q in old) box = box.Expand(q); var set = new HashSet<(int, int)>(old.Select(Spot)); Trees.RemoveWhere(box.Grow(1), t => IsStreetTree(t) && set.Contains(Spot(new Vector2(t.X, t.Z)))); }
    bool InMouth(RoadEdge e, float s, int side) { if (e.CrossNear(s, 3)) return true; if (_mouths.TryGetValue(e.Id, out var l)) foreach (var (lot, m, k) in l) if (k == side && MathF.Abs(m - s) < MouthRoom && Buildings.ContainsKey(lot)) return true; return false; }

    void LineStreets(IEnumerable<int> gone, IEnumerable<int> now)
    {
        foreach (int id in gone.Concat(now).Distinct().ToArray()) { _mouths.Remove(id); if (_lined.Remove(id, out var old) && old.Count > 0) Uproot(old); }
        foreach (int id in now)
        {
            if (!Net.Edges.TryGetValue(id, out var e) || !e.T.HasWalk || e.T.IsPath) continue; var open = new List<(int, float, int)>(); if (_mouthOf.Count > 0) foreach (var b in BuildingsIn(e.C.Bounds(e.T.Half + 12))) if (b.Edge == e && _mouthOf.TryGetValue(b.Id, out var o)) { _mouthOf[b.Id] = (o.at, id); Mouths(b, o.at, open); } if (open.Count > 0) _mouths[id] = open; // the same driveways on a new road
            var l = Along(e); if (l.Count == 0) continue; foreach (var t in l) Trees.Add(t, false); _lined[id] = l.Select(t => new Vector2(t.X, t.Z)).ToList(); foreach (int c in l.Select(t => TreeField.ChunkIndex(t.X, t.Z)).Distinct()) Trees.Refresh(c);
        }
    }

    /// <summary>A raised road came, went or moved: the streets below it look again at which trees fit under it.</summary>
    void Shade(IEnumerable<RoadEdge> now, HashSet<int> gone, Rect2 rect)
    {
        var fresh = now.ToHashSet(); if (gone.Count == 0 && !fresh.Any(e => e.AnyBridge)) return; foreach (var e in Net.EdgesIn(rect)) if (e.T.HasWalk && !e.T.IsPath && !fresh.Contains(e)) _replant.TryAdd(e.Id, 0);
    }

    /// <summary>Everything that grows along a street and in its median, except in driveways.</summary>
    List<TreeInst> Along(RoadEdge e)
    {
        var l = new List<TreeInst>(); if (!e.T.HasWalk || e.T.IsPath || (e.Opt & RoadOpt.Verge) is RoadOpt.Grass or RoadOpt.Paved || e.C.IsArc && e.C.R < 45) return l; int look = (e.Name ?? "").Aggregate(17, (a, ch) => unchecked(a * 31 + ch)) & 0xffff; bool dry = Here.Climate == 1;
        bool Bare(float s) => e.C.Links is { R: < 45 } && MathF.Abs(e.C.Bend(s)) > 1 / 45f; /* a tight bend in a road that winds */
        // Shrubs only: a low hedge along the kerb, broken now and then.
        if ((e.Opt & RoadOpt.Verge) == RoadOpt.Verge)
        {
            for (float s = Math.Max(12, e.CutA + 6); s < e.Length - e.CutB - 6; s += 2.6f) { if (e.SignNear(s, 1.4f) || e.BridgeAt(s) || (int)(s / 2.6f) % 9 == 0 || Bare(s)) continue; foreach (int side in new[] { -1, 1 }) if (!InMouth(e, s, side)) Shrub(e.C.At(s) + e.C.Right(s) * side * (e.T.Asphalt + (e.T.Divided ? 1.0f : 0.75f))); if (e.T.MedianHalf > 1.5f && !TramTurn.Open(e, s, 0.8f)) Shrub(e.C.At(s)); }
            void Shrub(Vector2 q) => l.Add(new TreeInst { X = q.X, Z = q.Y, Kind = dry && Hash01(q.X, q.Y, 9) < 0.4f ? (byte)8 : (byte)4, Height = 0.8f + 0.5f * Hash01(q.X, q.Y, 3), Rot = -20 - 6.28f * Hash01(q.X, q.Y, 4) }); return l;
        }
        // One kind of tree per street, the way cities plant them.
        byte kind = dry ? (look % 10) switch { < 4 => (byte)5, < 7 => (byte)1, < 9 => (byte)7, _ => (byte)6 } : (byte)(look % 3); float tall = kind switch { 5 => 13, 6 => 12, 7 => 7, 2 => 8, _ => 7.5f };
        bool strip = HasStrip(e); if (!strip) _plantedBy.AddOrUpdate(Trees, this);
        void Put(Vector2 q, float h, byte k, bool paved = false)
        {
            h *= 0.85f + 0.3f * Hash01(q.X, q.Y, 3); float y = e.HeightAt(e.C.Closest(q, out _)), room = k == 5 ? 2.2f : 3; if (Math.Min(Net.DeckOver(q, y, room, e), Rail.DeckOver(q, y, room)) < y + h + 2.5f) return; // no tree grows up through a raised road
            l.Add(new TreeInst { X = q.X, Z = q.Y, Kind = k, Height = h, Rot = (paved ? -40 : -20) - 6.28f * Hash01(q.X, q.Y, 4) });
        }
        // Halfway between the lamps, clear of the corners.
        for (int k = 0; 18f + 18f * k < e.Length - e.CutB - 7; k++) { float s = 18f + 18f * k; if (s < e.CutA + 7 || e.BridgeAt(s) || Bare(s) || e.SignNear(s, 25)) continue; /* nothing hides a sign over the street */ foreach (int side in new[] { -1, 1 }) if (!InMouth(e, s, side)) Put(e.C.At(s) + e.C.Right(s) * side * (e.T.Asphalt + (e.T.Divided ? 0.9f : strip ? 0.55f : Hole)), tall, kind, !strip); if (e.T.MedianHalf > 1 && !TramTurn.Open(e, s, 1.5f)) Put(e.C.At(s), dry ? 15 : 7, dry ? (byte)5 : (byte)1); } return l;
    }
}