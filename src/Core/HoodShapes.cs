using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// Where one neighborhood ends and the next begins. Nothing here is a fixed area or a radius: streets belong together when they
/// are joined, carry the same kind of life and have no avenue, highway or bridge between them. A neighborhood that outgrows its
/// size splits along its weakest seam, one that empties out joins the neighbor it is closest to, and streets on the border change
/// sides when they are tied more strongly to the other. One small step every few days, so the map moves the way a city does.
/// </summary>
public sealed partial class City
{
    /// <summary>Goes up whenever a border moved.</summary>
    public int HoodVersion; double _shapedAt = -99; /// <summary>How far a neighborhood may stretch before it falls apart however little goes on in it.</summary>
    const float HoodSpan = 700;
    /// <summary>People and jobs a neighborhood of this city should have. Bigger cities have bigger ones, but also many more of them.</summary>
    public float HoodWish { get; private set; } = 400;

    struct Life_ { public float Act, Home, Dense; } readonly Dictionary<int, Life_> _along = new();
    static float Span(IEnumerable<RoadEdge> es) { bool any = false; var r = new Rect2(); foreach (var e in es) { var m = e.C.At(e.Length / 2); r = any ? r.Expand(m) : new Rect2(m, Vector2.Zero); any = true; } return any ? Math.Max(r.Size.X, r.Size.Y) : 0; }
    static bool Counts(RoadEdge e) => !e.T.Fast;

    /// <summary>How separate two streets are where they meet: 1 for the same quiet corner, more across an avenue, over a bridge, or between two kinds of place.</summary>
    float Apart(RoadNode n, RoadEdge e, RoadEdge f)
    {
        float b = 1; int top = 0; foreach (var x in n.Edges) if (x != e && x != f && !x.T.IsPath) top = Math.Max(top, x.T.Rank); if (top >= 3 && e.T.Rank < 3 && f.T.Rank < 3) b = top >= 4 ? 5 : 3; else if (e.T.Rank >= 3 != f.T.Rank >= 3) b = 1.5f; if (e.AnyBridge || f.AnyBridge) b *= 3; if (e.T.IsPath || f.T.IsPath) b *= 1.3f; return b * (1 + 1.4f * Unlike(e, f));
    }
    float Unlike(RoadEdge e, RoadEdge f) { var a = _along.GetValueOrDefault(e.Id); var b = _along.GetValueOrDefault(f.Id); if (a.Act < 6 || b.Act < 6) return 0.15f; return 0.55f * MathF.Abs(a.Home - b.Home) + 0.45f * MathF.Abs(a.Dense - b.Dense); }

    void UpdateHoods()
    {
        if (Guest) return; _moreShapes++; bool roads = _hoodRoads != RoadsVersion; if (!roads && Day - _shapedAt < 2.9 && Day >= _shapedAt) return; _hoodRoads = RoadsVersion; bool moved = false; foreach (var h in Hoods) h.Moved = h.Shifted = true;
        _along.Clear(); LineUp(); float total = 0; int many = Everybody(); if (_street.Length < many) { _street = new int[many + many / 8]; _doing = new float[_street.Length]; } var act = new float[_line.Length]; var home = new float[_line.Length];
        Fast.InParts(many, (_, from, to) => { for (int i = from; i < to; i++) { var b = _all[i]; _street[i] = -1; if (b.Edge == null || b.Base || b.State == BuildState.Abandoned) continue; _doing[i] = b.State == BuildState.Construction ? b.Capacity * 0.6f : b.Count; int at = b.Edge.Place; if ((uint)at >= (uint)_line.Length || _line[at] != b.Edge) at = Net.Edges.TryGetValue(b.Edge.Id, out var now) ? now.Place : _line.Length; _street[i] = at * 2 + (b.IsHome ? 1 : 0); } });
        for (int i = 0; i < many; i++) { int at = _street[i]; if (at < 0) continue; float c = _doing[i]; total += c; if (at >= _line.Length * 2) continue; act[at >> 1] += c; if ((at & 1) == 1) home[at >> 1] += c; }
        for (int i = 0; i < _line.Length; i++) if (act[i] > 0) _along[_line[i].Id] = new Life_ { Act = act[i], Home = home[i] / act[i], Dense = Math.Min(1, act[i] / Math.Max(20, _line[i].Length) / 2.2f) }; HoodWish = Math.Clamp(120 + 6 * MathF.Sqrt(total), 200, 3500);
        if (roads)
        {
            foreach (var h in Hoods) h.Edges.Clear(); var open = new List<RoadEdge>(); foreach (var e in Net.Edges.Values.Where(Counts).OrderBy(e => e.Id)) { e.Hood ??= _hoodMemo.TryGetValue(e.Id, out int id) ? HoodById(id) : null; if (e.Hood != null && _hoodById.ContainsKey(e.Hood.Id)) Put(e, e.Hood); else { e.Hood = null; open.Add(e); } }
            // New streets go to whatever they are tied to best. What touches nothing starts a neighborhood of its own.
            while (open.Count > 0)
            {
                bool any = false; for (int i = open.Count - 1; i >= 0; i--) { var best = Best(open[i], out _); if (best == null) continue; Put(open[i], best); open.RemoveAt(i); any = true; } if (!any) { var h = New(); Put(open[^1], h); open.RemoveAt(open.Count - 1); }
            }
            moved = true; foreach (var h in Hoods.ToArray()) Mend(h);
        }
        // One round of the slow shuffle, or as many as it takes when a whole city arrives at once.
        bool settle = _shapedAt < 0 || Hoods.Count(h => h.Edges.Count >= 4 && Span(h.Edges) > HoodSpan * 1.35f) > Hoods.Count / 5; /* a city from before neighborhoods were this small */ _shapedAt = Day; int rounds = settle ? 60 : roads ? 3 : 1, now = _opening || Net.Edges.Count < BigFrom ? rounds : 1, k0 = 0; bool done = false; for (; k0 < now; k0++) if (Reshape()) moved = true; else if (settle || k0 > 0) { done = true; break; }
        Tidy(moved); if (!done && now < rounds) MoreShapes(rounds - now, _moreShapes);
    }
    /// <summary>The rest of a long shuffle in a very big city: one round a frame, after everything else of this beat. A new beat that shuffles by itself ends it.</summary>
    void MoreShapes(int left, int of) => _jobs.Enqueue(() => Clocked("hoods reshaped", () => { if (of != _moreShapes) return; bool any = Reshape(); Tidy(any); if (any && left > 1) MoreShapes(left - 1, of); })); int _moreShapes;
    /// <summary>All roads in the order of Net.Edges, and which of them the shuffle at the borders has to look at: one that stays where it is stays until something changes around it. A county has 77,000 of them, and a few hundred change sides in a round.</summary>
    RoadEdge[] _line = Array.Empty<RoadEdge>(); bool[] _look = Array.Empty<bool>(); int _lineFor = -1; int[] _street = Array.Empty<int>(); float[] _doing = Array.Empty<float>();
    void LineUp() { _lineFor = RoadsVersion; _line = Net.Edges.Values.ToArray(); for (int i = 0; i < _line.Length; i++) _line[i].Place = i; if (_look.Length != _line.Length) _look = new bool[_line.Length]; Array.Fill(_look, true); }
    void LookAgain(RoadEdge e) { Again(e); foreach (var f in e.A.Edges) Again(f); foreach (var f in e.B.Edges) Again(f); void Again(RoadEdge x) { if ((uint)x.Place < (uint)_look.Length) _look[x.Place] = true; } }
    void Tidy(bool moved)
    {
        foreach (var h in Hoods.Where(h => h.Edges.Count == 0).ToArray()) { Hoods.Remove(h); _hoodById.Remove(h.Id); moved = true; }
        for (int i = 0; i < Hoods.Count; i++) { var h = Hoods[i]; h.Index = i; if (!h.Shifted) continue; h.Shifted = false; foreach (var e in h.Edges) LookAgain(e); float w = 0; var c = Vector2.Zero; foreach (var e in h.Edges) { float x = 2 + _along.GetValueOrDefault(e.Id).Act + e.Length * 0.05f; c += e.C.At(e.Length / 2) * x; w += x; } h.Center = c / Math.Max(1, w); h.Span = Span(h.Edges); } if (moved) HoodVersion++;
    }
    Hood New(Hood from = null)
    {
        var h = new Hood { Id = _nextHood++ }; if (from != null) { foreach (var (a, b) in new[] { (from.Wage, h.Wage), (from.Income, h.Income), (from.Jobless, h.Jobless), (from.Vacant, h.Vacant), (from.Bar, h.Bar), (from.Staffed, h.Staffed), (from.Need, h.Need) }) a.CopyTo(b, 0); h.Exit = from.Exit; h.Education = from.Education; h.Land = from.Land; h.Born = Day; } Hoods.Add(h); _hoodById[h.Id] = h; return h;
    }
    void Put(RoadEdge e, Hood h) { if (e.Hood != null && e.Hood != h) { e.Hood.Edges.Remove(e); e.Hood.Moved = e.Hood.Shifted = true; } h.Moved = h.Shifted = true; e.Hood = h; _hoodMemo[e.Id] = h.Id; h.Edges.Add(e); LookAgain(e); }
    float Act(Hood h) { float a = 0; foreach (var e in h.Edges) a += _along.GetValueOrDefault(e.Id).Act; return a; }

    /// <summary>The neighborhood a street is tied to most, and how strongly it hangs on to its own.</summary>
    Hood Best(RoadEdge e, out float own)
    {
        own = 0; Hood best = null; float bt = 0; var tie = new Dictionary<Hood, float>(); foreach (var n in new[] { e.A, e.B }) foreach (var f in n.Edges) if (f != e && f.Hood != null && Counts(f)) tie[f.Hood] = tie.GetValueOrDefault(f.Hood) + 1 / Apart(n, e, f); var m = e.C.At(e.Length / 2);
        foreach (var (h, t0) in tie) { float t = t0 - (h.Span > 0 ? 0.5f * Math.Max(0, m.DistanceTo(h.Center) / (HoodSpan * 0.5f) - 0.6f) : 0); if (h == e.Hood) { own = t; continue; } if (best == null || t > bt) { bt = t; best = h; } } if (e.Hood == null) return best; return best != null && bt > own * 1.25f + 0.25f ? best : null;
    }
    static IEnumerable<List<RoadEdge>> Pieces(Hood h)
    {
        var left = new HashSet<RoadEdge>(h.Edges); while (left.Count > 0) { var l = new List<RoadEdge>(); var q = new Stack<RoadEdge>(); var first = left.First(); left.Remove(first); q.Push(first); while (q.Count > 0) { var e = q.Pop(); l.Add(e); foreach (var n in new[] { e.A, e.B }) foreach (var f in n.Edges) if (left.Remove(f)) q.Push(f); } yield return l; }
    }
    /// <summary>A neighborhood is one connected piece. Bits that came loose go to a neighbor, or stand alone when they are big enough.</summary>
    bool Mend(Hood h)
    {
        var ps = Pieces(h).ToList(); if (ps.Count < 2) return false; ps.Sort((a, b) => Weight(b).CompareTo(Weight(a))); foreach (var l in ps.Skip(1)) { var to = Touching(l, h).OrderByDescending(x => x.tie).Select(x => x.h).FirstOrDefault(); if (to != null && Weight(l) < HoodWish * 0.4f) foreach (var e in l) Put(e, to); else { var n = New(h); foreach (var e in l) Put(e, n); } } return true;
        float Weight(List<RoadEdge> l) => l.Sum(e => _along.GetValueOrDefault(e.Id).Act + e.Length * 0.02f);
    }
    Dictionary<Hood, float> Ties(IEnumerable<RoadEdge> l, Hood not) { var d = new Dictionary<Hood, float>(); foreach (var e in l) foreach (var n in new[] { e.A, e.B }) foreach (var f in n.Edges) if (f.Hood != null && f.Hood != not && Counts(f)) d[f.Hood] = d.GetValueOrDefault(f.Hood) + 1 / Apart(n, e, f); return d; }
    List<(Hood h, float tie)> Touching(IEnumerable<RoadEdge> l, Hood not) => Ties(l, not).Select(x => (x.Key, x.Value)).ToList();

    /// <summary>The most pressing change: one split, one merger, and a few streets that change sides.</summary>
    bool Reshape()
    {
        if (_lineFor != RoadsVersion) LineUp(); bool any = false; Weigh(); void Weigh() { foreach (var h in Hoods) if (h.Moved) { h.Moved = false; h.Going = Act(h); float was = h.Span; h.Span = Span(h.Edges); if (h.Span != was) foreach (var e in h.Edges) LookAgain(e); } }
        // Too much going on for one neighborhood, or it stretches too far.
        Hood big = null; float worst = 1; foreach (var h in Hoods) { if (h.Edges.Count < 4) continue; float x = Math.Max(h.Going / (HoodWish * 1.9f), h.Span / HoodSpan); if (x > worst) { worst = x; big = h; } } if (big != null && Split(big)) { any = true; Weigh(); }
        // Too little: it joins the neighbor it has most in common with.
        Hood small = null; float least = HoodWish * 0.28f; foreach (var h in Hoods) { float a = h.Going + h.Edges.Count * 6; if (h != big && h.Edges.Count > 0 && Day - h.Born > (h.Edges.Count < 4 ? -1 : 25) && a < least) { least = a; small = h; } }
        if (small != null)
        {
            Hood to = null; float bt = 0; foreach (var (o, t) in Touching(small.Edges, small)) { if (o.Going + small.Going > HoodWish * 1.6f || Span(o.Edges.Concat(small.Edges)) > HoodSpan) continue; float x = t / MathF.Sqrt(small.Edges.Count); if (x > bt) { bt = x; to = o; } } if (to != null && bt > 0.25f) { foreach (var e in small.Edges.ToArray()) Put(e, to); any = true; }
        }
        // Streets on the border.
        int left = Math.Max(4, Net.Edges.Count / 150); var touched = new HashSet<Hood>(); for (int i = 0; i < _line.Length; i++) { if (left == 0) break; if (!_look[i]) continue; _look[i] = false; var e = _line[i]; if (e.Hood == null || !Counts(e) || !OnBorder(e)) continue; var to = Best(e, out _); if (to == null) continue; if (e.Hood.Edges.Count < 3) { _look[i] = true; continue; } touched.Add(e.Hood); Put(e, to); left--; any = true; } foreach (var h in touched) Mend(h); return any;
        static bool OnBorder(RoadEdge e) { foreach (var f in e.A.Edges) if (f.Hood != null && f.Hood != e.Hood) return true; foreach (var f in e.B.Edges) if (f.Hood != null && f.Hood != e.Hood) return true; return false; }
    }

    /// <summary>Cuts a neighborhood in two. Both halves grow from the two streets that are furthest apart, and meet where crossing over is hardest.</summary>
    bool Split(Hood h)
    {
        var set = new HashSet<RoadEdge>(h.Edges); RoadEdge a = Furthest(h.Edges[0], set, out _), b = Furthest(a, set, out float far); if (a == b || far >= 1e8f) return false; var side = new Dictionary<RoadEdge, int>(); var q = new[] { new PriorityQueue<RoadEdge, float>(), new PriorityQueue<RoadEdge, float>() }; var cost = new[] { new Dictionary<RoadEdge, float> { [a] = 0 }, new Dictionary<RoadEdge, float> { [b] = 0 } }; q[0].Enqueue(a, 0); q[1].Enqueue(b, 0); var got = new float[2];
        while (q[0].Count + q[1].Count > 0)
        {
            for (int k = 0; k < 2; k++) while (q[k].TryPeek(out var x, out _) && side.ContainsKey(x)) q[k].Dequeue(); int s; bool p0 = q[0].TryPeek(out _, out float c0), p1 = q[1].TryPeek(out _, out float c1); if (!p0 && !p1) break; if (!p0) s = 1; else if (!p1) s = 0; else { s = got[0] <= got[1] ? 0 : 1; float mine = s == 0 ? c0 : c1, other = s == 0 ? c1 : c0; if (mine > other * 1.7f + 60) s = 1 - s; }
            var e = q[s].Dequeue(); side[e] = s; got[s] += _along.GetValueOrDefault(e.Id).Act + e.Length * 0.15f; float at = cost[s][e]; foreach (var n in new[] { e.A, e.B }) foreach (var f in n.Edges) { if (f == e || !set.Contains(f) || side.ContainsKey(f)) continue; float c = at + (e.Length + f.Length) * 0.5f * Apart(n, e, f); if (cost[s].TryGetValue(f, out float old) && old <= c) continue; cost[s][f] = c; q[s].Enqueue(f, c); }
        }
        int part = got[0] <= got[1] ? 0 : 1; var move = h.Edges.Where(e => side.TryGetValue(e, out int s) && s == part).ToList(); if (move.Count == 0 || move.Count == h.Edges.Count) return false; var nh = New(h); foreach (var e in move) Put(e, nh); Mend(h); Mend(nh); return true;
    }
    RoadEdge Furthest(RoadEdge from, HashSet<RoadEdge> set, out float far)
    {
        var d = new Dictionary<RoadEdge, float> { [from] = 0 }; var q = new PriorityQueue<RoadEdge, float>(); q.Enqueue(from, 0); var last = from; far = 0; while (q.TryDequeue(out var e, out float c)) { if (c > d[e]) continue; if (c >= far) { far = c; last = e; } foreach (var n in new[] { e.A, e.B }) foreach (var f in n.Edges) { if (f == e || !set.Contains(f)) continue; float x = c + (e.Length + f.Length) * 0.5f * Apart(n, e, f); if (d.TryGetValue(f, out float old) && old <= x) continue; d[f] = x; q.Enqueue(f, x); } } return last;
    }

    // ------------------------------------------------------------ which neighborhood a spot is in

    /// <summary>The ground in squares of 32 metres, each with the neighborhood of the nearest street, or -1 in open country.</summary>
    public static int HoodGrid => W.Tiles * 128; public const float HoodCell = 32; readonly short[] _hoodMap = new short[HoodGrid * HoodGrid]; readonly float[] _hoodFar = new float[HoodGrid * HoodGrid]; int _hoodMapFor = -1;
    public short[] HoodMap()
    {
        if (_hoodMapFor == HoodVersion) return _hoodMap; _hoodMapFor = HoodVersion; Array.Fill(_hoodMap, (short)-1); Array.Fill(_hoodFar, 1e9f); const float reach = 104; foreach (var h in Hoods) foreach (var e in h.Edges) for (float s = 0; ; s += 20)
        {
            var p = e.C.At(Math.Min(s, e.Length)); int x0 = Math.Max(0, (int)((p.X - reach) / HoodCell)), x1 = Math.Min(HoodGrid - 1, (int)((p.X + reach) / HoodCell)), z0 = Math.Max(0, (int)((p.Y - reach) / HoodCell)), z1 = Math.Min(HoodGrid - 1, (int)((p.Y + reach) / HoodCell));
            for (int z = z0; z <= z1; z++) for (int x = x0; x <= x1; x++) { float d = new Vector2(x * HoodCell + 16 - p.X, z * HoodCell + 16 - p.Y).LengthSquared(); int i = z * HoodGrid + x; if (d < _hoodFar[i] && d < reach * reach) { _hoodFar[i] = d; _hoodMap[i] = (short)h.Index; } } if (s >= e.Length) break;
        }
        // Gaps inside a neighborhood belong to it, and single squares that stick out don't.
        for (int pass = 0; pass < 2; pass++) for (int z = 1; z < HoodGrid - 1; z++) for (int x = 1; x < HoodGrid - 1; x++) { int i = z * HoodGrid + x; short a = _hoodMap[i - 1], b = _hoodMap[i + 1], c = _hoodMap[i - HoodGrid], d = _hoodMap[i + HoodGrid], m = _hoodMap[i]; short w = a == b && (a == c || a == d) ? a : c == d && (c == a || c == b) ? c : m; if (w != m && (m < 0 && w >= 0 || a == b && b == c || b == c && c == d || a == c && c == d || a == b && b == d)) _hoodMap[i] = w; } return _hoodMap;
    }
    public Hood HoodAtSpot(Vector2 p) { int x = (int)(p.X / HoodCell), z = (int)(p.Y / HoodCell); if (x < 0 || z < 0 || x >= HoodGrid || z >= HoodGrid) return null; int i = HoodMap()[z * HoodGrid + x]; return i >= 0 && i < Hoods.Count ? Hoods[i] : null; }

    readonly Dictionary<int, List<Vector2[]>> _hoodLines = new(); int _hoodLinesFor = -1;
    /// <summary>The border of a neighborhood as smooth closed lines.</summary>
    public List<Vector2[]> Border(Hood h)
    {
        if (_hoodLinesFor != HoodVersion) { _hoodLinesFor = HoodVersion; _hoodLines.Clear(); } if (_hoodLines.TryGetValue(h.Id, out var done)) return done; var map = HoodMap(); short me = (short)h.Index; bool In(int x, int z) => x >= 0 && z >= 0 && x < HoodGrid && z < HoodGrid && map[z * HoodGrid + x] == me; var next = new Dictionary<(int, int), List<(int, int)>>(); void Seg(int ax, int az, int bx, int bz) { if (!next.TryGetValue((ax, az), out var l)) next[(ax, az)] = l = new(); l.Add((bx, bz)); }
        foreach (int i in Enumerable.Range(0, map.Length)) { if (map[i] != me) continue; int x = i % HoodGrid, z = i / HoodGrid; if (!In(x, z - 1)) Seg(x, z, x + 1, z); if (!In(x + 1, z)) Seg(x + 1, z, x + 1, z + 1); if (!In(x, z + 1)) Seg(x + 1, z + 1, x, z + 1); if (!In(x - 1, z)) Seg(x, z + 1, x, z); }
        var loops = new List<Vector2[]>(); while (next.Count > 0)
        {
            var start = next.Keys.First(); var at = start; var from = (0, 0); var pts = new List<Vector2>(); do { pts.Add(new Vector2(at.Item1, at.Item2) * HoodCell); var l = next[at]; int k = 0; if (l.Count > 1) { var d = (at.Item1 - from.Item1, at.Item2 - from.Item2); k = Math.Max(0, l.FindIndex(q => (q.Item1 - at.Item1, q.Item2 - at.Item2) == (-d.Item2, d.Item1))); } var to = l[k]; l.RemoveAt(k); if (l.Count == 0) next.Remove(at); from = at; at = to; } while (at != start && next.ContainsKey(at)); if (pts.Count < 8) continue;
            // Corners of squares become curves: average with the neighbours a few times, then keep every other point.
            var a = pts.ToArray(); for (int pass = 0; pass < 5; pass++) { var b = new Vector2[a.Length]; for (int i = 0; i < a.Length; i++) b[i] = a[i] * 0.4f + (a[(i + 1) % a.Length] + a[(i + a.Length - 1) % a.Length]) * 0.3f; a = b; } loops.Add(a.Where((_, i) => i % 2 == 0).ToArray());
        }
        return _hoodLines[h.Id] = loops;
    }
}
