using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>Small convex polygon helpers on the ground plane.</summary>
public static class Poly
{
    public static float SignedArea(IReadOnlyList<Vector2> p)
    {
        float a = 0; var o = p.Count > 0 ? p[0] : default; /* from a corner of its own: far out on a big map the products are too large for a float, and areas came out wrong by a hundred square meters or with the wrong sign */ for (int i = 0; i < p.Count; i++) { var u = p[i] - o; var v = p[(i + 1) % p.Count] - o; a += u.X * v.Y - v.X * u.Y; }
        return a * 0.5f;
    }
    public static float Area(IReadOnlyList<Vector2> p) => MathF.Abs(SignedArea(p));

    public static Vector2 Centroid(IReadOnlyList<Vector2> p)
    {
        float a = 0; var c = Vector2.Zero; var o = p[0];
        for (int i = 0; i < p.Count; i++)
        {
            var u = p[i] - o; var v = p[(i + 1) % p.Count] - o; float w = u.X * v.Y - v.X * u.Y;
            a += w; c += (u + v) * w;
        }
        return MathF.Abs(a) < 1e-4f ? o : o + c / (3 * a);
    }

    /// <summary>Keeps the part where (p - point) . normal >= 0.</summary>
    public static Vector2[] Clip(Vector2[] p, Vector2 point, Vector2 normal)
    {
        var r = new List<Vector2>(p.Length + 1);
        for (int i = 0; i < p.Length; i++)
        {
            var a = p[i]; var b = p[(i + 1) % p.Length];
            float da = (a - point).Dot(normal), db = (b - point).Dot(normal);
            if (da >= 0) r.Add(a);
            if (da >= 0 != db >= 0) r.Add(a + (b - a) * (da / (da - db)));
        }
        return r.ToArray();
    }

    /// <summary>How far two convex polygons overlap along the best separating axis; 0 or less when apart.</summary>
    public static float Penetration(Vector2[] a, Vector2[] b)
    {
        float best = 1e9f; var o = a.Length > 0 ? a[0] : default; /* measured from here, see SignedArea */
        for (int pass = 0; pass < 2; pass++)
        {
            var p = pass == 0 ? a : b;
            for (int i = 0; i < p.Length; i++)
            {
                var e = p[(i + 1) % p.Length] - p[i]; float l = e.Length(); if (l < 0.02f) continue;
                var n = new Vector2(-e.Y, e.X) / l;
                float a0 = 1e9f, a1 = -1e9f, b0 = 1e9f, b1 = -1e9f;
                foreach (var v in a) { float d = (v - o).Dot(n); a0 = Math.Min(a0, d); a1 = Math.Max(a1, d); }
                foreach (var v in b) { float d = (v - o).Dot(n); b0 = Math.Min(b0, d); b1 = Math.Max(b1, d); }
                best = Math.Min(best, Math.Min(a1 - b0, b1 - a0));
                if (best <= 0) return best;
            }
        }
        return best;
    }

    public static bool Contains(Vector2[] p, Vector2 q, float slack = 0)
    {
        float s = MathF.Sign(SignedArea(p));
        for (int i = 0; i < p.Length; i++)
        {
            var e = p[(i + 1) % p.Length] - p[i]; float l = e.Length(); if (l < 0.02f) continue;
            if ((e.X * (q.Y - p[i].Y) - e.Y * (q.X - p[i].X)) / l * s < -slack) return false;
        }
        return true;
    }

    /// <summary>Cuts obstacle b out of a, keeping the largest convex piece on one side of one of b's edges.</summary>
    public static Vector2[] Subtract(Vector2[] a, Vector2[] b)
    {
        Vector2[] best = Array.Empty<Vector2>(); float area = 0; float s = MathF.Sign(SignedArea(b));
        for (int i = 0; i < b.Length; i++)
        {
            var e = b[(i + 1) % b.Length] - b[i]; if (e.LengthSquared() < 0.01f) continue;
            var r = Clip(a, b[i], new Vector2(e.Y, -e.X) * s);
            if (r.Length < 3) continue;
            float ar = Area(r); if (ar > area) { area = ar; best = r; }
        }
        return best;
    }

    public static Rect2 Bounds(IReadOnlyList<Vector2> p, float pad = 0)
    {
        var r = new Rect2(p[0], Vector2.Zero); for (int i = 1; i < p.Count; i++) r = r.Expand(p[i]);
        return r.Grow(pad);
    }
}

/// <summary>One plot of zonable land. Square on straight roads, a wedge on curves, a triangle or trapezoid at angled corners.</summary>
public sealed class ZoneCell
{
    public Strip St; public int Col, Row; public Vector2[] P; public Vector2 C; public float Area;
    public Zone Zone; public Building B; /// <summary>The one building type the player asked for here (Look + 1), or 0 for whatever suits the zone.</summary>
    public byte Only; public Look? Asked => Only == 0 ? null : (Look)(Only - 1); /// <summary>Whether two plots can go into one lot.</summary>
    public bool Like(ZoneCell o) => Zone == o.Zone && Only == o.Only;
    /// <summary>1 when the cell kept its full shape.</summary>
    public float Fullness;
    /// <summary>How far its corners lie from its middle at most.</summary>
    public float Far; public static float FarOf(Vector2[] p, Vector2 c) { float d = 0; foreach (var q in p) d = Math.Max(d, q.DistanceSquaredTo(c)); return MathF.Sqrt(d); }
}

/// <summary>The zonable band along one side of a road edge.</summary>
public sealed class Strip
{
    public RoadEdge E; public int Side; public int Cols; public const int Rows = 6;
    public ZoneCell[] Cells;
    /// <summary>Column boundaries as distances along the road centre line.</summary>
    public float[] S;
    public ZoneCell At(int c, int r) => c < 0 || r < 0 || c >= Cols || r >= Rows ? null : Cells[c * Rows + r];
}

public sealed class ZoneGrid
{
    readonly RoadNetwork _net; readonly HeightField _hf;
    public readonly Dictionary<int, Strip[]> Strips = new();
    const float BS = 64f; static int BN => W.Tiles * 64;
    readonly List<ZoneCell>[] _hash = new List<ZoneCell>[BN * BN];
    /// <summary>Buildings standing inside a rectangle. Set by the city.</summary>
    public Func<Rect2, IEnumerable<Building>> BuildingsIn = _ => Array.Empty<Building>();
    /// <summary>Tracks take land too.</summary>
    public RoadNetwork Rail;
    public event Action<Rect2> Changed;
    public int Version { get; private set; }

    public ZoneGrid(RoadNetwork net, HeightField hf)
    {
        _net = net; _hf = hf;
        for (int i = 0; i < _hash.Length; i++) _hash[i] = new();
    }

    static void Range(Rect2 r, Action<int> f)
    {
        int x0 = Math.Clamp((int)(r.Position.X / BS), 0, BN - 1), x1 = Math.Clamp((int)(r.End.X / BS), 0, BN - 1);
        int z0 = Math.Clamp((int)(r.Position.Y / BS), 0, BN - 1), z1 = Math.Clamp((int)(r.End.Y / BS), 0, BN - 1);
        for (int z = z0; z <= z1; z++) for (int x = x0; x <= x1; x++) f(z * BN + x);
    }

    public IEnumerable<ZoneCell> CellsIn(Rect2 r)
    {
        var l = new List<ZoneCell>();
        Range(r.Grow(12), i => { foreach (var c in _hash[i]) if (r.Grow(8).HasPoint(c.C)) l.Add(c); });
        return l;
    }

    public ZoneCell CellAt(Vector2 p)
    {
        ZoneCell hit = null;
        Range(new Rect2(p, Vector2.Zero).Grow(14), i => { if (hit != null) return; foreach (var c in _hash[i]) if (Poly.Contains(c.P, p, 0.05f)) { hit = c; return; } });
        return hit;
    }

    void Add(ZoneCell c) => _hash[HashOf(c.C)].Add(c);
    static int HashOf(Vector2 p) => Math.Clamp((int)(p.Y / BS), 0, BN - 1) * BN + Math.Clamp((int)(p.X / BS), 0, BN - 1);
    /// <summary>High-rise plots outside every city center: they wait, and are drawn faint.</summary>
    public Func<Zone, Vector2, bool> Asleep;
    public void Touch(Rect2 r) { Version++; Changed?.Invoke(r); }

    /// <summary>
    /// Zones from a saved city. Corners and bends may be divided differently than when it was saved: a zone whose plot is gone, or shares its new plot with another,
    /// goes to the free one right beside it. In a city saved with the same plots every zone finds its own again.
    /// </summary>
    public void Zoned(List<(Vector2 c, Zone z, byte only)> saved)
    {
        var left = new List<(Vector2 c, Zone z, byte only)>(); var got = new HashSet<ZoneCell>(); var at = new ZoneCell[saved.Count]; Each(at.Length, i => at[i] = CellAt(saved[i].c)); for (int i = 0; i < at.Length; i++) if (at[i] is { } cell && got.Add(cell)) (cell.Zone, cell.Only) = (saved[i].z, saved[i].only); else left.Add(saved[i]);
        foreach (var (p, z, only) in left) { ZoneCell best = null; float most = 6; foreach (var c in CellsIn(new Rect2(p, Vector2.Zero).Grow(6))) if (c.Zone == Zone.None && c.B == null && c.C.DistanceTo(p) is var d && d < most) (best, most) = (c, d); if (best != null) (best.Zone, best.Only) = (z, only); }
    }
    /// <summary>The same work for each number, on all cores when there is a lot of it: a whole city that is being opened.</summary>
    static void Each(int n, Action<int> f) { if (n > 1500) Parallel.For(0, n, f); else for (int i = 0; i < n; i++) f(i); }
    /// <summary>Rebuilds the plots around an edit, keeping zones and buildings where they were.</summary>
    public void Rebuild(HashSet<int> removedEdges, Rect2 rect)
    {
        var area = rect.Grow(56);
        var edges = _net.EdgesIn(area);
        var old = new List<ZoneCell>(); var gone = new List<RoadEdge>();
        void Drop(int id)
        {
            if (!Strips.Remove(id, out var ss)) return; if (removedEdges.Contains(id)) gone.Add(ss[0].E);
            foreach (var s in ss) foreach (var c in s.Cells)
                if (c != null) { _hash[HashOf(c.C)].Remove(c); if (c.B != null) c.B.Cells.Remove(c); if (c.Zone != Zone.None || c.B != null) old.Add(c); }
        }
        foreach (int id in removedEdges) Drop(id);
        foreach (var e in edges) Drop(e.Id);

        var cand = new List<ZoneCell>();
        var zoned = edges.Where(e => e.T.Zonable).OrderBy(e => e.Id).ToArray(); var pairs = new Strip[zoned.Length][]; Each(zoned.Length, i => pairs[i] = new[] { MakeStrip(zoned[i], 1), MakeStrip(zoned[i], -1) });
        for (int i = 0; i < pairs.Length; i++) { foreach (var st in pairs[i]) foreach (var c in st.Cells) if (c != null) cand.Add(c); Strips[zoned[i].Id] = pairs[i]; }
        cand.Sort((a, b) => a.Row != b.Row ? a.Row.CompareTo(b.Row) : a.St.E.Id != b.St.E.Id ? a.St.E.Id.CompareTo(b.St.E.Id) : a.Col.CompareTo(b.Col));
        // Every plot along these streets is cut anew, so the buildings along their whole length count, not only those near the edit: the others would lose their ground.
        var stand = new HashSet<Building>(BuildingsIn(area.Grow(60))); if (stand.Count > 0 || Strips.Count > zoned.Length) foreach (var e in zoned) stand.UnionWith(BuildingsIn(e.C.Bounds(e.T.Half + Strip.Rows * W.Cell + 16))); var blds = stand.OrderBy(b => b.Id).ToList();

        // Only the buildings around each plot, so a road across a big city takes no longer per plot than one in a village.
        const float G = 32; var around = new Dictionary<(int, int), List<int>>(); for (int i = 0; i < blds.Count; i++) { var r = blds[i].Box; for (int x = (int)MathF.Floor(r.Position.X / G); x <= (int)MathF.Floor(r.End.X / G); x++) for (int y = (int)MathF.Floor(r.Position.Y / G); y <= (int)MathF.Floor(r.End.Y / G); y++) { if (!around.TryGetValue((x, y), out var l)) around[(x, y)] = l = new(); l.Add(i); } }
        // First what each plot loses to buildings and roads, which has nothing to do with the other plots. Then, one after the other, what they leave each other.
        var own = new Building[cand.Count]; var fits = new bool[cand.Count]; var parts = new bool[cand.Count]; Each(cand.Count, Alone);
        void Alone(int at)
        {
            var c = cand[at]; float full = c.Area; bool ok = true; var pb = Poly.Bounds(c.P); var pick = new List<int>(); var mine = new List<Building>();
            for (int x = (int)MathF.Floor(pb.Position.X / G); x <= (int)MathF.Floor(pb.End.X / G); x++) for (int y = (int)MathF.Floor(pb.Position.Y / G); y <= (int)MathF.Floor(pb.End.Y / G); y++) if (around.TryGetValue((x, y), out var l)) foreach (int i in l) if (!pick.Contains(i)) pick.Add(i);
            pick.Sort(); foreach (int i in pick) mine.Add(blds[i]);
            Building owner = null;
            foreach (var b in mine)
            {
                if (b.Ground.Length < 3 || !b.Box.Intersects(Poly.Bounds(c.P))) continue;
                if (Poly.Contains(b.Ground, c.C)) { owner = b; break; }
            }
            if (owner == null)
            {
                foreach (var b in mine)
                {
                    if (!b.Box.Intersects(Poly.Bounds(c.P)) || Poly.Penetration(c.P, b.Ground) < 0.25f) continue;
                    c.P = Poly.Subtract(c.P, b.Ground); if (!Good(c, full)) { ok = false; break; }
                }
                if (ok) ok = ClipRoads(c, full, out parts[at]);
            }
            own[at] = owner; fits[at] = ok;
        }
        var near = new List<ZoneCell>(); for (int at = 0; at < cand.Count; at++)
        {
            var c = cand[at]; float full = c.Area; bool ok = fits[at]; var owner = own[at]; var mid = c.C; float far = ok ? ZoneCell.FarOf(c.P, mid) : 0; if (parts[at]) _parted.Add((c.St, c.Col));
            if (owner == null)
            {
                if (ok)
                {
                    near.Clear();
                    Range(Poly.Bounds(c.P, 14), i => { foreach (var o in _hash[i]) if ((o.St != c.St || Elsewhere(o, c)) && o.C.DistanceSquaredTo(mid) < (far + o.Far) * (far + o.Far)) near.Add(o); });
                    foreach (var o in near)
                    {
                        if (o.B != null || Poly.Penetration(c.P, o.P) < 0.25f) continue;
                        c.P = Poly.Subtract(c.P, o.P); if (!Good(c, full)) { ok = false; break; }
                    }
                }
                if (ok) ok = GoodGround(c);
            }
            // Under a building two streets must not both claim the same ground: it would come free twice when the building goes.
            else Range(Poly.Bounds(c.P, 14), i => { if (ok) foreach (var o in _hash[i]) if ((o.St != c.St || Elsewhere(o, c)) && o.C.DistanceSquaredTo(mid) < (far + o.Far) * (far + o.Far) && Poly.Penetration(c.P, o.P) > 1.5f) { ok = false; break; } });
            if (!ok) { c.St.Cells[c.Col * Strip.Rows + c.Row] = null; continue; }
            c.Area = Poly.Area(c.P); c.C = Poly.Centroid(c.P); c.Fullness = Math.Clamp(c.Area / full, 0, 1); c.Far = ZoneCell.FarOf(c.P, c.C);
            c.B = owner; if (owner != null) { owner.Cells.Add(c); c.Zone = owner.Zone == Zone.Civic ? Zone.None : owner.Zone; }
            Add(c);
        }
        // A road or a ramp that runs between two plots of the same row of lots parts them: what lies behind it can't be reached from this street.
        foreach (var (st, i) in _parted) { float sm = (st.S[i] + st.S[i + 1]) * 0.5f; var from = st.E.C.At(sm) + st.E.C.Right(sm) * st.Side * (st.E.T.Half + 0.5f); for (int r = 0; r < Strip.Rows; r++) { if (st.At(i, r) is not { } c) break; if (c.B == null && Between(st.E, sm, from, c.C)) { for (int q = r; q < Strip.Rows; q++) if (st.At(i, q) is { B: null } far) { _hash[HashOf(far.C)].Remove(far); st.Cells[i * Strip.Rows + q] = null; } break; } from = c.C; } } _parted.Clear();
        // A strip one plot deep is a verge, not a building site.
        foreach (var st in cand.Select(c => c.St).Distinct()) for (int i = 0; i < st.Cols; i++) if (st.At(i, 0) is { B: null } lone && st.At(i, 1) == null) { _hash[HashOf(lone.C)].Remove(lone); st.Cells[i * Strip.Rows] = null; }
        // Carry zones over to whichever new plot now covers the old one.
        if (old.Count > 0)
        {
            var byHash = old.GroupBy(o => HashOf(o.C)).ToDictionary(g => g.Key, g => g.ToList());
            foreach (var c in cand)
            {
                if (c.St.At(c.Col, c.Row) != c || c.B != null && c.B.Zone == Zone.Civic) continue;
                ZoneCell best = null; float bd = 6f;
                Range(new Rect2(c.C, Vector2.Zero).Grow(6), i => { if (byHash.TryGetValue(i, out var l)) foreach (var o in l) { float d = o.C.DistanceTo(c.C); if (d < bd) { bd = d; best = o; } } });
                if (best == null || best.Zone == Zone.Civic) continue; if (c.B == null) (c.Zone, c.Only) = (best.Zone, best.Only); else if (best.Zone == c.Zone) c.Only = best.Only;
            }
        }
        Inherit(gone, edges, cand); Touch(area);
    }

    /// <summary>A street that got narrower leaves a strip of ground that was road until now, so nobody ever zoned it. It goes to whatever lies behind it, or beside it where a side street reaches further than before.</summary>
    static void Inherit(List<RoadEdge> gone, HashSet<RoadEdge> now, List<ZoneCell> cand)
    {
        gone.RemoveAll(o => !now.Any(e => e.T.Half < o.T.Half - 0.1f && e.C.Closest(o.C.At(o.Length / 2), out float d) >= 0 && d < 0.6f)); if (gone.Count == 0) return;
        var free = cand.Where(c => c.St.At(c.Col, c.Row) == c && c.B == null && c.Zone == Zone.None && gone.Any(o => { o.C.Closest(c.C, out float d); return d < o.T.Half - 0.3f; })).ToHashSet();
        for (int pass = 0; pass < 2; pass++) foreach (var c in free.OrderByDescending(c => c.Row).ToList()) foreach (var (dc, dr) in new[] { (0, 1), (0, 2), (1, 0), (-1, 0), (2, 0), (-2, 0) })
        {
            if (c.St.At(c.Col + dc, c.Row + dr) is not { } x || free.Contains(x)) continue; if (x.Zone != Zone.None || x.B == null) { (c.Zone, c.Only) = (x.Zone, x.Only); free.Remove(c); break; }
        }
    }

    /// <summary>The plots along a street exactly as they are cut here, for another player whose own cut came out differently: it depends on the order in which the streets around were built.</summary>
    public void Write(System.IO.BinaryWriter w, int edge)
    {
        var ss = Strips.GetValueOrDefault(edge) ?? Array.Empty<Strip>(); w.Write((byte)ss.Length); foreach (var st in ss)
        {
            w.Write((sbyte)st.Side); w.Write((ushort)st.Cols); foreach (float s in st.S) w.Write(s); var l = st.Cells.Where(c => c != null).ToList(); w.Write((ushort)l.Count); foreach (var c in l) { w.Write((ushort)c.Col); w.Write((byte)c.Row); w.Write((byte)c.Zone); w.Write(c.Only); w.Write(c.Fullness); w.Write((byte)c.P.Length); foreach (var p in c.P) { w.Write(p.X); w.Write(p.Y); } }
        }
    }
    /// <summary>Takes over such plots. Buildings stay where they are and get the plots under them.</summary>
    public void Take(System.IO.BinaryReader r, RoadEdge e)
    {
        static float Num(float f) => float.IsFinite(f) ? f : throw new System.IO.InvalidDataException("odd plot"); int n = r.ReadByte(); if (n > 2) throw new System.IO.InvalidDataException("odd plots"); var now = new List<Strip>(); for (int i = 0; i < n; i++)
        {
            var st = new Strip { E = e, Side = r.ReadSByte() < 0 ? -1 : 1, Cols = r.ReadUInt16() }; st.Cells = new ZoneCell[st.Cols * Strip.Rows]; st.S = new float[st.Cols == 0 ? 1 : st.Cols + 1]; for (int k = 0; k < st.S.Length; k++) st.S[k] = Num(r.ReadSingle());
            for (int m = r.ReadUInt16(); m > 0; m--) { var c = new ZoneCell { St = st, Col = r.ReadUInt16(), Row = r.ReadByte(), Zone = (Zone)r.ReadByte(), Only = r.ReadByte(), Fullness = Num(r.ReadSingle()) }; var p = new Vector2[r.ReadByte()]; for (int k = 0; k < p.Length; k++) p[k] = new(Num(r.ReadSingle()), Num(r.ReadSingle())); if (p.Length < 3 || c.Col >= st.Cols || c.Row >= Strip.Rows || c.Zone >= Zone.Count || c.Only > (int)Look.Count) throw new System.IO.InvalidDataException("odd plot"); c.P = p; c.C = Poly.Centroid(p); c.Area = Poly.Area(p); c.Far = ZoneCell.FarOf(p, c.C); st.Cells[c.Col * Strip.Rows + c.Row] = c; }
            now.Add(st);
        }
        if (Strips.Remove(e.Id, out var old)) foreach (var s in old) foreach (var c in s.Cells) if (c != null) { _hash[HashOf(c.C)].Remove(c); c.B?.Cells.Remove(c); }
        if (now.Count > 0) Strips[e.Id] = now.ToArray(); foreach (var s in now) foreach (var c in s.Cells) if (c != null) { var box = Poly.Bounds(c.P); foreach (var b in BuildingsIn(box)) if (b.Ground.Length > 2 && Poly.Contains(b.Ground, c.C)) { c.B = b; b.Cells.Add(c); break; } Add(c); }
        Touch(e.C.Bounds(e.T.Half + 64));
    }

    readonly HashSet<(Strip st, int col)> _parted = new();
    /// <summary>On a road that winds: two plots that belong to different pieces of it. It may come back to where it has been.</summary>
    static bool Elsewhere(ZoneCell a, ZoneCell b) => a.St.E.C.Links != null && Piece(a) != Piece(b); static int Piece(ZoneCell c) => c.St.E.C.Links?.Of((c.St.S[c.Col] + c.St.S[c.Col + 1]) * 0.5f) ?? 0;
    bool Between(RoadEdge own, float at, Vector2 a, Vector2 b) { var box = new Rect2(a, Vector2.Zero).Expand(b).Grow(1); foreach (var e in Rail == null || Rail.Edges.Count == 0 ? _net.EdgesIn(box) : _net.EdgesIn(box).Concat(Rail.EdgesIn(box))) { if (e == own && e.C.Links == null || e.T.IsSubway || e.T.IsPath) continue; for (int i = 0, m = e.C.Count(), mine = e == own ? e.C.PartOf(at) : -1; i < m; i++) { if (i == mine) continue; var ec = e.C.Part(i); for (int k = 0; k <= 8; k++) { float s = ec.Closest(a.Lerp(b, k / 8f), out float d); if (d < e.Side - 0.8f && s > 0.01f && s < ec.Length - 0.01f) return true; } } } return false; }

    static bool Good(ZoneCell c, float full)
    {
        if (c.P.Length < 3) return false;
        float a = Poly.Area(c.P); if (a < 20f || a < full * 0.28f) return false;
        c.C = Poly.Centroid(c.P); return true;
    }

    bool GoodGround(ZoneCell c)
    {
        float road = c.St.E.HeightAt(c.St.E.C.Closest(c.C, out _)), depth = (c.Row + 1) * W.Cell;
        foreach (var p in c.P)
        {
            if (!W.Inside(p.X, p.Y, 4)) return false;
            float h = _hf.Sample(p.X, p.Y);
            if (h < W.Water + 0.35f || MathF.Abs(h - road) > 2.2f + depth * 0.20f) return false;
        }
        return true;
    }

    bool ClipRoads(ZoneCell c, float full, out bool parts)
    {
        parts = false; var box = Poly.Bounds(c.P, 1); foreach (var e in Rail == null || Rail.Edges.Count == 0 ? _net.EdgesIn(box) : _net.EdgesIn(box).Concat(Rail.EdgesIn(box)))
        {
            if (e == c.St.E && e.C.Links == null || e.T.IsSubway) continue;
            // A road that winds is as many roads here as it has pieces, and only the one the plot lies at is its own.
            for (int part = 0, count = e.C.Count(), own = e == c.St.E ? Piece(c) : -1; part < count; part++)
            {
            if (part == own) continue; var ec = e.C.Part(part); if (count > 1 && !ec.Bounds(e.Side + 1).Intersects(box)) continue;
            float s = ec.Closest(c.C, out float d);
            // Nothing is built under a raised road either: whatever grew there would sooner or later stick out through the deck.
            var on = ec.At(s); bool end = s < 0.01f || s > ec.Length - 0.01f;
            float lim = end && (s < 1 ? part == 0 && e.A.Edges.Count == 1 : part == count - 1 && e.B.Edges.Count == 1) ? (e.T.IsPath ? 2f : 7.6f) : e.Side;
            var n = end ? (c.C - on).Normalized() : ec.Right(s) * MathF.Sign((c.C - on).Dot(ec.Right(s)));
            bool hit = false;
            foreach (var p in c.P) { ec.Closest(p, out float dp); if (dp < lim - 0.15f) { hit = true; break; } }
            if (!hit && d >= lim - 0.15f) continue;
            if (d < 0.5f) return false; parts = true;
            c.P = Poly.Clip(c.P, on + n * lim, n);
            if (!Good(c, full)) return false;
            // A plot on the inside of a bend is trimmed once more at every corner that still sticks out into the road.
            if (ec.IsArc && !end && (c.C - ec.C).Length() < ec.R) for (int cut = 0; cut < 4; cut++)
            {
                float worst = lim - 0.12f; Vector2? at = null; foreach (var p in c.P) { float ps = ec.Closest(p, out float dp); if (dp < worst && ps > 0.01f && ps < ec.Length - 0.01f) { worst = dp; at = p; } } if (at is not { } q) break;
                float qs = ec.Closest(q, out _); var m = (ec.C - ec.At(qs)).Normalized(); c.P = Poly.Clip(c.P, ec.At(qs) + m * lim, m); if (!Good(c, full)) return false;
            }
            }
        }
        return true;
    }

    // ------------------------------------------------------------ laying out one side of a road

    /// <summary>At a square corner one street owns the whole corner and the other starts behind its lots. Bigger roads win, then the one running closer to north-south.</summary>
    static bool Yields(RoadNode n, Leg me, Leg other)
    {
        var there = Near(other); if (!other.E.T.Zonable || there.IsArc && there.R < 40) return false; if (me.E.T.Capacity != other.E.T.Capacity) return me.E.T.Capacity < other.E.T.Capacity; float a = MathF.Abs(me.Dir(2).X), b = MathF.Abs(other.Dir(2).X); return MathF.Abs(a - b) > 0.05f ? a > b : me.E.Id > other.E.Id;
    }
    /// <summary>The straight or arc with which a road comes to a node.</summary>
    static Curve2 Near(Leg l) => l.E.C.Links == null ? l.E.C : l.E.C.Piece(l.AtStart ? 0 : l.E.Length);
    const float CornerDepth = 4 * W.Cell; /// <summary>Too tight for two rows of plots along the inside.</summary>
    static bool Tight(float ro) => ro * 0.55f < 2 * W.Cell;

    /// <summary>Whether a straight street runs on into this bend and lays its own plots into the corner on the inside.</summary>
    static bool Reached(RoadEdge e, int side) { foreach (var n in new[] { e.A, e.B }) if (n.Legs.Length == 2 && n.Shape == JunctionShape.Through) foreach (var l in n.Legs) if (l.E != e && !Near(l).IsArc && l.E.T.Zonable) return true; return false; }

    /// <summary>
    /// How one end of a strip is shaped: where it begins along the road, how far the first plots fan out per metre of depth (0 or less), the line that cuts off what belongs to the
    /// other street (it leaves the property line at Tip and leans by Lean), and up to where from the beginning the strip goes on to the other street itself instead (that line leans by Far).
    /// </summary>
    readonly record struct End(float S, float Fan = 0, float Lean = 0, float Tip = 0, float Whole = 0, float Far = 0);

    static End EndOf(RoadNode n, RoadEdge e, bool atStart, int side)
    {
        var L = n.Legs; int k = L.Length;
        int me = Array.FindIndex(L, l => l.E == e && l.AtStart == atStart);
        if (k == 2 && me >= 0 && n.Shape == JunctionShape.Through && !Near(L[me]).IsArc)
        {
            // Inside a tight bend the curve has no plots of its own. The streets on both sides reach into the corner instead, right up to the curve.
            var o = L[1 - me].E; var oc = Near(L[1 - me]); if (oc.IsArc && Tight(oc.R - o.T.Half) && (oc.C - n.P).Dot(e.C.Right(atStart ? 0 : e.Length) * side) > 0) { float reach = (oc.R - o.T.Half) * MathF.Tan(Math.Min(MathF.Abs(oc.Sweep), 2.2f) / 2); return new(-Math.Min(MathF.Round(reach / W.Cell) * W.Cell, 32)); }
        }
        if (k <= 1 || me < 0 || n.Shape == JunctionShape.Through) return default;
        // Side as seen looking out from the node.
        int look = atStart ? side : -side;
        int corner = look > 0 ? me : (me + k - 1) % k; int other = look > 0 ? (me + 1) % k : corner;
        float gap = L[corner].Gap, hm = e.T.Half, ho = L[other].E.T.Half; bool merge = n.Shape == JunctionShape.Merge || n.Soft, slip = merge && (e.T.Fast || L[other].E.T.Fast || !L[other].E.T.Zonable); float cut = n.Soft ? n.Parted : L[me].Cut; /* a soft joint reaches further along the road, the plots stay where they were */
        if (slip) return new(Math.Max(cut, 8f));
        if (MathF.Abs(gap - MathF.PI) < 0.3f) return default;
        float so;
        if (gap < 2.85f)
        {
            float si, sj; bool ok = look > 0 ? RoadNetwork.SolveCorner(L[me], L[other], hm, ho, out si, out sj, out _) : RoadNetwork.SolveCorner(L[other], L[me], ho, hm, out sj, out si, out _);
            if (!ok && merge) return new(Math.Max(cut, 8f)); so = ok ? si : cut;
        }
        else so = hm / MathF.Tan(gap / 2);
        bool mine = !Yields(n, L[me], L[other]); float tan = MathF.Tan(gap);
        // Corners that are not too sharp: the lots of one street go right up to the other, whose own begin behind them.
        if (gap > Sharp && gap < 2.1f) { float at = mine ? so : so + CornerDepth / MathF.Sin(gap); return gap > MathF.PI / 2 ? new(at, 1 / tan) : new(at, 0, 1 / tan, at); }
        float lean = 1f / MathF.Tan(Math.Clamp(gap / 2, 0.2f, 2.6f));
        // A sharp corner is too shallow for lots on both sides. As long as that is so its lots reach from one street to the other, and only from there on they share the ground.
        if (gap <= Sharp) { float both = 2 * W.Cell * lean; return mine ? new(so, 0, lean, so, L[other].E.T.Zonable ? both : 1e6f, 1 / tan) : new(so + both / MathF.Cos(gap), Math.Max(-tan, -0.8f), lean, so); }
        return lean < 0 ? new(so, lean) : new(so, 0, lean, so);
    }
    const float Sharp = 0.95f;

    Strip MakeStrip(RoadEdge e, int side)
    {
        var ea = EndOf(e.A, e, true, side); var eb = EndOf(e.B, e, false, side); if (e.C.Links is not { } l) return Lay(e, side, e.C, e.C, 0, ea, eb);
        // Along a road that winds every piece lays its own row, as if it were a road by itself, and the rows are strung together. Where a piece has no room for plots one column stays empty.
        // A short bend that only takes the edge off a corner has no row: the rows on both sides meet in its middle.
        var cut = new List<float> { 0 }; bool Eases(int i) => i > 0 && i < l.P.Length - 1 && l.P[i].IsArc && l.P[i].Length < 18 && MathF.Abs(l.P[i].Sweep) < 0.22f;
        for (int i = 0; i < l.P.Length; i++) { if (Eases(i)) cut.Add((l.S[i] + l.S[i + 1]) * 0.5f); else if (i < l.P.Length - 1 && !Eases(i + 1)) cut.Add(l.S[i + 1]); } cut.Add(e.Length);
        var s = new List<float>(); var cells = new List<ZoneCell>(); var st = new Strip { E = e, Side = side }; for (int i = 0; i < cut.Count - 1; i++)
        {
            float from = cut[i], to = cut[i + 1]; int a = l.Of(from + 0.001f), b = Math.Max(a, l.Of(to - 0.001f)), main = a; for (int q = a + 1; q <= b; q++) if (l.P[q].Length > l.P[main].Length) main = q;
            var one = Lay(e, side, a == b && from == l.S[a] && to == l.S[a + 1] ? l.P[a] : l.Sub(from, to), l.P[main], from, i == 0 ? ea : default, i == cut.Count - 2 ? eb : default); if (one.Cols == 0) { if (s.Count > 0) { s.Add(to); for (int r = 0; r < Strip.Rows; r++) cells.Add(null); } continue; }
            int first = Math.Max(0, s.Count - 1); if (s.Count > 0) s.RemoveAt(s.Count - 1); foreach (float x in one.S) s.Add(from + x); foreach (var x in one.Cells) { if (x != null) { x.St = st; x.Col += first; } cells.Add(x); }
        }
        if (s.Count == 0) s.Add(0); st.S = s.ToArray(); st.Cells = cells.ToArray(); st.Cols = s.Count - 1; return st;
    }

    /// <summary>The plots along one stretch of a road, which begins at a distance along it and is one straight or arc, but for the easing at its ends.</summary>
    static Strip Lay(RoadEdge e, int side, Curve2 c, Curve2 main, float at, End ea, End eb)
    {
        var st = new Strip { E = e, Side = side, Cells = Array.Empty<ZoneCell>(), S = new[] { 0f } };
        float half = e.T.Half, len = c.Length;
        float sa = ea.S, sb = len - eb.S;
        // Metres along the property line per metre along the centre line.
        float inner = main.IsArc ? side * MathF.Sign(main.Sweep) : 0, ro = main.R - inner * half, k = main.IsArc ? ro / main.R : 1;
        bool tight = inner > 0 && Tight(ro); if (main.IsArc && ro < 6f || tight && (ro < 20f || Reached(e, side))) return st;
        // Nobody builds on the island of a roundabout.
        if (inner > 0 && e.T.OneWay && ro < 50f) return st;
        float front = (sb - sa) * k;
        if (front < 6f) return st;
        int n = Math.Max(1, (int)(front / W.Cell)); if (front - n * W.Cell >= 4.2f) n++;
        st.Cols = n; st.S = new float[n + 1]; st.Cells = new ZoneCell[n * Strip.Rows];
        for (int i = 0; i <= n; i++) st.S[i] = sa + (sb - sa) * i / n;

        Vector2 P(float s, float o)
        {
            // Beyond the ends the strip carries on straight, which only matters for leaning corners.
            float cs = Math.Clamp(s, 0, len); var p = c.At(cs) + c.Right(cs) * side * (half + o);
            return cs == s ? p : p + c.Dir(cs) * (s - cs);
        }
        for (int i = 0; i < n; i++)
            for (int r = 0; r < Strip.Rows; r++)
            {
                float o0 = r * W.Cell, o1 = o0 + W.Cell;
                if (inner > 0 && (tight ? r > 1 : ro - o1 < ro * 0.45f)) break;
                float mid = (st.S[i] + st.S[i + 1]) * 0.5f;
                if (e.BridgeAt(at + mid) || e.BridgeAt(at + st.S[i]) || e.BridgeAt(at + st.S[i + 1])) break;
                float l0 = st.S[i], l1 = l0, r0 = st.S[i + 1], r1 = r0;
                // Outside corners: the end plots fan out to meet the neighbour's.
                if (i == 0) { l0 += ea.Fan * o0; l1 += ea.Fan * o1; }
                if (i == n - 1) { r0 -= eb.Fan * o0; r1 -= eb.Fan * o1; }
                var poly = new[] { P(l0, o0), P(r0, o0), P(r1, o1), P(l1, o1) };
                float full = Poly.Area(poly);
                // Inside corners: cut along the line that splits the angle between the two roads.
                float la = mid - sa < ea.Whole ? ea.Far : ea.Lean, lb = sb - mid < eb.Whole ? eb.Far : eb.Lean;
                if (la > 0) { var p0 = P(ea.Tip, 0); var d = (P(ea.Tip + la * 10, 10) - p0).Normalized(); poly = Poly.Clip(poly, p0, Toward(d, P(ea.Tip + 30 + la * 10, 10) - p0)); }
                if (lb > 0 && poly.Length > 2) { float tip = len - eb.Tip; var p0 = P(tip, 0); var d = (P(tip - lb * 10, 10) - p0).Normalized(); poly = Poly.Clip(poly, p0, Toward(d, P(tip - 30 - lb * 10, 10) - p0)); }
                if (poly.Length < 3) continue;
                var cell = new ZoneCell { St = st, Col = i, Row = r, P = poly, Area = full };
                if (!Good(cell, full)) continue;
                st.Cells[i * Strip.Rows + r] = cell;
            }
        return st;
    }

    /// <summary>The most a lot may stand back from a bend. Anything wider needs a straighter street.</summary>
    public const float MostBack = 6;
    /// <summary>
    /// The front of a lot is straight, and on the outside of a bend a straight line cuts across the road. Both front corners move
    /// back along the sides of the lot until the front only touches the pavement. Returns how far they went.
    /// </summary>
    public static float StandBack(Vector2[] q, RoadEdge e)
    {
        float moved = 0; if (e.C.IsLine || e.C.Links != null && e.C.Straight(e.C.Closest(q[0], out _), e.C.Closest(q[1], out _))) return 0; var l = q[3] - q[0]; var r = q[2] - q[1]; float ll = l.Length(), rl = r.Length(); if (ll < 1 || rl < 1) return 0; l /= ll; r /= rl;
        for (int turn = 0; turn < 6; turn++)
        {
            float worst = 0.02f; var away = Vector2.Zero; for (int i = 0; i <= 16; i++) { var p = q[0].Lerp(q[1], i / 16f); float s = e.C.Closest(p, out float d); if (s <= 0 || s >= e.Length || e.BridgeAt(s) || e.T.Half - d <= worst) continue; worst = e.T.Half - d; away = (p - e.C.At(s)) / Math.Max(d, 0.01f); if (away.Dot(l + r) < 0) { worst = e.T.Half + d; away = -away; } }
            if (away == Vector2.Zero) break; float by = Math.Min(worst / Math.Max(0.5f, away.Dot((l + r) * 0.5f)), Math.Min(ll, rl) * 0.6f - moved); if (by <= 0) break; q[0] += l * by; q[1] += r * by; moved += by;
        }
        return moved;
    }

    /// <summary>
    /// Two streets that meet at an angle are joined by one wide curve, which passes well inside the corner of the two. A lot in that corner stands back from it: its front moves
    /// back a little and its side moves in a little, whatever costs the least ground. Returns how far each went, or null when that would leave too little.
    /// </summary>
    public static Vector2? OffCorner(Vector2[] q, RoadEdge e, float most)
    {
        var moved = Vector2.Zero; foreach (var n in new[] { e.A, e.B })
        {
            if (n.Shape != JunctionShape.Bend || n.Legs.Length != 2) continue; var c = RoadMesher.BendArc(n, out var leg, out _); float half = leg.E.T.Half, free = c.R - half; if (!c.IsArc || free < 1) continue;
            for (int i = 0; i < 2; i++)
            {
                float d = q[i].DistanceTo(c.C), s = c.Closest(q[i], out _); if (d < free + 0.1f || d > c.R + half || s < 0.01f || s > c.Length - 0.01f) continue;
                int o = 1 - i, b = 3 - i, x = 2 + i; float wide = q[i].DistanceTo(q[o]), deep = q[i].DistanceTo(q[b]), least = 1e9f; if (wide < 1 || deep < 1) return null; var along = (q[o] - q[i]) / wide; var back = (q[b] - q[i]) / deep; var best = Vector2.Zero;
                for (float a = 0; a <= wide - 5.5f; a += 0.25f) { var w = q[i] + along * a - c.C; float h = w.Dot(back), rest = w.LengthSquared() - free * free, root = h * h - rest, y = rest <= 0 ? 0 : root < 0 ? 1e9f : -h - MathF.Sqrt(root); if (y < 0 || y > Math.Min(most, deep * 0.5f)) continue; float lost = a * deep + y * (wide - a); if (lost < least) { least = lost; best = new(a, y); } }
                if (least > 1e8f) return null; var f = q[i] + along * best.X + back * best.Y; q[b] += (q[x] - q[b]).Normalized() * Math.Min(best.X, q[x].DistanceTo(q[b]) * 0.5f); q[o] += (q[x] - q[o]).Normalized() * best.Y; q[i] = f; moved = new(Math.Max(moved.X, best.X), Math.Max(moved.Y, best.Y));
            }
        }
        return moved;
    }

    static Vector2 Toward(Vector2 along, Vector2 inside) { var n = new Vector2(-along.Y, along.X); return n.Dot(inside) >= 0 ? n : -n; }

    // ------------------------------------------------------------ lots

    /// <summary>
    /// The four ground corners (front-left, front-right, back-right, back-left as seen from the road) of a lot made of
    /// whole columns c0..c1-1 and rows 0..depth-1. They always stay inside the plots, so neighbours never overlap.
    /// Left and right are those of someone standing on the road facing the lot.
    /// </summary>
    public static bool LotQuad(Strip st, int c0, int c1, int depth, out Vector2[] quad)
    {
        quad = null; var pts = new List<Vector2>();
        for (int c = c0; c < c1; c++) for (int r = 0; r < depth; r++) { var x = st.At(c, r); if (x == null) return false; pts.AddRange(x.P); }
        float sm = (st.S[c0] + st.S[c1]) * 0.5f; var o = st.E.C.At(sm); var dir = st.E.C.Dir(sm); var outw = st.E.C.Right(sm) * st.Side;
        // Someone on the road facing a lot on its right-hand side has the travel direction on their left.
        var left = dir * st.Side; var right = -dir * st.Side;
        Vector2 Pick(Vector2 w1, Vector2 w2)
        {
            Vector2 best = pts[0]; float b = -1e9f;
            foreach (var p in pts) { var v = p - o; float t = v.Dot(w1) + v.Dot(w2) * 1.6f; if (t > b) { b = t; best = p; } }
            return best;
        }
        var fl = Pick(left, -outw); var fr = Pick(right, -outw); var br = Pick(right, outw); var bl = Pick(left, outw);
        quad = new[] { fl, fr, br, bl }; if (StandBack(quad, st.E) > MostBack || OffCorner(quad, st.E, MostBack) == null) return false;        if (fl.DistanceTo(fr) < 5.5f) return false;
        if (bl.DistanceTo(br) < 3.5f)
        {
            var m = (bl + br) * 0.5f; var h = (fr - fl).Normalized() * 1.8f; quad[2] = m + h; quad[3] = m - h;
        }
        return Poly.Area(quad) > 45f;
    }
}
