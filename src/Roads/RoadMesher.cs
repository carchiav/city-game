using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Growable vertex buffer for road geometry.</summary>
public sealed class RoadBuf
{
    public readonly List<Vector3> P = new(), N = new();
    public readonly List<Vector2> Uv = new(), Uv2 = new();
    public readonly List<float> C0 = new();
    public readonly List<int> I = new();
    public int Count => P.Count;
    /// <summary>Asks the mesher for the version seen from far away: no kerb faces, fewer steps around corners.</summary>
    public bool Far;

    public int Add(Vector3 p, Vector3 n, float u, float v, float surf, float slot, float type, float d0, float d1, float flags)
    {
        P.Add(p); N.Add(n); Uv.Add(new Vector2(u, v)); Uv2.Add(new Vector2(surf, slot));
        C0.Add(type); C0.Add(d0); C0.Add(d1); C0.Add(flags);
        return P.Count - 1;
    }
    /// <summary>Adds a triangle facing the way its first vertex normal points (Godot front faces are clockwise).</summary>
    public void Tri(int a, int b, int c)
    {
        var g = (P[b] - P[a]).Cross(P[c] - P[a]);
        I.Add(a); if (g.Dot(N[a]) > 0) { I.Add(c); I.Add(b); } else { I.Add(b); I.Add(c); }
    }
    public void Quad(int a, int b, int c, int d) { Tri(a, b, c); Tri(a, c, d); }

    public void Append(RoadBuf o)
    {
        int b = P.Count;
        P.AddRange(o.P); N.AddRange(o.N); Uv.AddRange(o.Uv); Uv2.AddRange(o.Uv2); C0.AddRange(o.C0);
        foreach (int i in o.I) I.Add(b + i);
    }

    /// <summary>With a far version the engine switches to it once a detail of FarSize metres gets smaller than its limit in pixels.</summary>
    public ArrayMesh ToMesh(Material mat, RoadBuf far = null)
    {
        var m = new ArrayMesh();
        if (I.Count == 0) return m; Godot.Collections.Dictionary lods = null; int[] near = I.ToArray();
        // The far corners stand together at the end, not scattered among the near ones: that is much faster to read for the graphics chip.
        if (far != null && far.I.Count > 0 && far.I.Count < near.Length) { int n = P.Count; Append(far); var idx = new int[far.I.Count]; for (int i = 0; i < idx.Length; i++) idx[i] = n + far.I[i]; lods = new() { [FarSize] = idx }; }
        using var a = new Godot.Collections.Array(); using var _ = lods; a.Resize((int)Mesh.ArrayType.Max); // "using" keeps them alive until the engine has read them
        a[(int)Mesh.ArrayType.Vertex] = P.ToArray(); a[(int)Mesh.ArrayType.Normal] = N.ToArray();
        a[(int)Mesh.ArrayType.TexUV] = Uv.ToArray(); a[(int)Mesh.ArrayType.TexUV2] = Uv2.ToArray();
        a[(int)Mesh.ArrayType.Custom0] = C0.ToArray(); a[(int)Mesh.ArrayType.Index] = near;
        var fmt = (Mesh.ArrayFormat)((long)Mesh.ArrayCustomFormat.RgbaFloat << (int)Mesh.ArrayFormat.FormatCustom0Shift);
        m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a, null, lods, fmt);
        m.SurfaceSetMaterial(0, mat);
        return m;
    }
    const float FarSize = 0.9f;
}

/// <summary>Turns road edges and junctions into geometry. Pure functions, safe on any thread.</summary>
public static class RoadMesher
{
    // Surface ids understood by road.gdshaderinc.
    public const float SAsphalt = 0, SPlain = 1, SWalk = 2, SKerb = 3, SGreen = 4, SConcrete = 5, SCross = 7, SPath = 8, SBallast = 9, SRail = 10, STram = 11;
    public const int FStopA = 1, FStopB = 2, FJunction = 4, FBus = 8, FTram = 16, FNoPark = 32, FTurnA = 64, FTurnB = 128, FNoTruck = 256, FRightA = 512, FRightB = 1024, FGrass = 2048, FPaved = 4096, FOnA = 8192, FOnB = 16384, FBend = 32768, FTurns = 65536, FRailA = 1048576, FRailB = 2097152; // FTurns and the three bits above it are RoadEdge.Turns
    const float KerbH = 0.14f;

    readonly record struct Strip(float X0, float H0, float X1, float H1, float Surf, float Sgn = 0);
    static readonly Strip[][] Sections = BuildSections();

    static Strip[][] BuildSections()
    {
        var all = new Strip[(int)RoadKind.Count][];
        foreach (var t in RoadType.All)
        {
            var l = new List<Strip>(); float a = t.Asphalt, h = t.Half;
            if (t.IsPath)
            {
                l.Add(new(-a, KerbH, a, KerbH, SPath));
                for (int sd = -1; sd <= 1; sd += 2) { l.Add(new(sd * a, KerbH, sd * (a + 0.1f), KerbH + 0.01f, SKerb)); l.Add(new(sd * (a + 0.1f), KerbH + 0.01f, sd * h, KerbH - 0.04f, SGreen)); l.Add(new(sd * h, KerbH - 0.04f, sd * (h + 0.9f), -0.45f, SGreen)); }
                all[(int)t.Kind] = l.ToArray(); continue;
            }
            if (t.Kind == RoadKind.Rail)
            {
                l.Add(new(-a, 0.18f, a, 0.18f, SBallast)); for (int sd = -1; sd <= 1; sd += 2) { l.Add(new(sd * a, 0.18f, sd * h, -0.35f, SBallast)); l.Add(new(sd * h, -0.35f, sd * (h + 0.6f), -1.0f, SBallast)); }
                for (int k = 0; k < 4; k++) { float x = (k < 2 ? -1 : 1) * RailSizes.TrainGap / 2 + (k % 2 * 2 - 1) * 0.7175f, w = 0.036f; l.Add(new(x - w, 0.18f, x - w, RailSizes.RailTop, SRail, -1)); l.Add(new(x - w, RailSizes.RailTop, x + w, RailSizes.RailTop, SRail)); l.Add(new(x + w, RailSizes.RailTop, x + w, 0.18f, SRail, 1)); }
                all[(int)t.Kind] = l.ToArray(); continue;
            }
            if (t.IsSubway) { all[(int)t.Kind] = Array.Empty<Strip>(); continue; } // drawn by TunnelView, and only when it matters
            if (t.Kind == RoadKind.Highway2)
            {
                // A concrete barrier down the middle of one wide carriageway.
                l.Add(new(-a, 0, a, 0, SAsphalt)); for (int sd = -1; sd <= 1; sd += 2) { l.Add(new(sd * 0.32f, 0, sd * 0.20f, 0.30f, SConcrete)); l.Add(new(sd * 0.20f, 0.30f, sd * 0.12f, 0.86f, SConcrete)); } l.Add(new(-0.12f, 0.86f, 0.12f, 0.86f, SConcrete));
            }
            else if (t.MedianHalf > 0)
            {
                float m = t.MedianHalf;
                l.Add(new(-a, 0, -m, 0, SAsphalt)); l.Add(new(m, 0, a, 0, SAsphalt));
                l.Add(new(-m, 0, -m, KerbH, SKerb)); l.Add(new(-m, KerbH, -m + 0.2f, KerbH, SKerb));
                l.Add(new(-m + 0.2f, KerbH - 0.01f, m - 0.2f, KerbH - 0.01f, SGreen));
                l.Add(new(m - 0.2f, KerbH, m, KerbH, SKerb)); l.Add(new(m, KerbH, m, 0, SKerb));
            }
            else l.Add(new(-a, 0, a, 0, SAsphalt));
            for (int sd = -1; sd <= 1; sd += 2)
            {
                if (t.HasWalk)
                {
                    float green = t.Shape switch { RoadKind.Street => 1.15f, RoadKind.Avenue => 1.6f, RoadKind.Road4 or RoadKind.Angled or RoadKind.AngledOneWay => 1.0f, RoadKind.Boulevard => 2.0f, _ => 0 };
                    float w0 = a + 0.2f + green;
                    l.Add(new(sd * a, 0, sd * a, KerbH, SKerb)); l.Add(new(sd * a, KerbH, sd * (a + 0.2f), KerbH, SKerb));
                    if (green > 0) l.Add(new(sd * (a + 0.2f), KerbH - 0.01f, sd * w0, KerbH - 0.01f, SGreen));
                    l.Add(new(sd * w0, KerbH, sd * h, KerbH, SWalk));
                    l.Add(new(sd * h, KerbH, sd * h, -1.3f, SKerb));
                }
                else
                {
                    l.Add(new(sd * a, 0, sd * (a + 0.18f), 0.32f, SConcrete)); l.Add(new(sd * (a + 0.18f), 0.32f, sd * (a + 0.26f), 0.82f, SConcrete));
                    l.Add(new(sd * (a + 0.26f), 0.82f, sd * (a + 0.44f), 0.82f, SConcrete)); l.Add(new(sd * (a + 0.44f), 0.82f, sd * h, -0.15f, SConcrete));
                    l.Add(new(sd * h, -0.15f, sd * h, -1.3f, SConcrete));
                }
            }
            all[(int)t.Kind] = l.ToArray();
        }
        return all;
    }

    /// <summary>Goes through the pieces of a road that winds, as far as they lie between two distances: the piece, from where to where on it, and where it begins.</summary>
    static void Pieces(in Curve2 c, float s0, float s1, Action<Curve2, float, float, float> on) { for (int i = 0, n = c.Count(); i < n; i++) { float at = c.Start(i), len = c.Part(i).Length, a = i == 0 ? s0 : Math.Max(0, s0 - at), b = i == n - 1 ? s1 - at : Math.Min(len, s1 - at); if (b - a > 0.02f) on(c.Part(i), a, b, at); } }
    /// <summary>Distances along a stretch where vertices are needed.</summary>
    static List<float> Steps(in Curve2 c, float s0, float s1, bool far)
    {
        if (c.Links != null) { var o = new List<float> { s0 }; Pieces(c, s0, s1, (p, a, b, at) => { var k = Steps(p, a, b, far); for (int i = 1; i < k.Count; i++) o.Add(k[i] + at); }); o[^1] = s1; return o; }
        float len = s1 - s0; float step = !c.IsArc ? 7f : far ? Math.Clamp(c.R * 0.22f, 5f, 25f) : Math.Clamp(c.R * 0.075f, 1.6f, 7f);
        int n = Math.Max(1, (int)MathF.Ceiling(len / step));
        var l = new List<float>(n + 1);
        for (int i = 0; i <= n; i++) l.Add(s0 + len * i / n);
        return l;
    }

    /// <summary>Leaves out the steps that a straight, evenly rising stretch does not need.</summary>
    static List<float> Thin(List<float> st, Func<float, float> height, Func<float, bool> bridge, float slack)
    {
        int n = st.Count; if (n < 3) return st; var y = new float[n]; var br = new bool[n]; for (int i = 0; i < n; i++) { y[i] = height(st[i]); br[i] = bridge != null && bridge(st[i]); }
        var keep = new List<float>(n) { st[0] };
        for (int a = 0; a < n - 1;)
        {
            int b = a + 1; for (; b + 1 < n && br[b + 1] == br[a] && br[b] == br[a]; b++) { bool ok = true; for (int i = a + 1; i <= b && ok; i++) ok = MathF.Abs(y[a] + (y[b + 1] - y[a]) * (st[i] - st[a]) / (st[b + 1] - st[a]) - y[i]) < slack; if (!ok) break; }
            keep.Add(st[b]); a = b;
        }
        return keep;
    }

    public static void Edge(RoadBuf m, RoadEdge e, int flags)
    {
        float s0 = e.CutA, s1 = e.Length - e.CutB;
        if (s1 - s0 < 0.05f) return;
        List<(float a, float b)> gaps = null; if ((e.Turns & 3) != 0 && e.T.Divided) { gaps = new(); if ((e.Turns & 1) != 0) gaps.Add((s0 + TramTurn.OpenFrom, s0 + TramTurn.OpenTo)); if ((e.Turns & 2) != 0) gaps.Add((s1 - TramTurn.OpenTo, s1 - TramTurn.OpenFrom)); }
        if (e.Cross.Length > 0 && e.T.MedianHalf > 0) { gaps ??= new(); foreach (float c in e.Cross) if (!gaps.Any(g => c + 2 > g.a && c - 2 < g.b)) gaps.Add((c - 1.9f, c + 1.9f)); }
        var near = Near(e); var walls = near == null ? null : Flanks(e, near); bool merge = e.Merge(0) || e.Merge(1); if (merge) { walls ??= new Flank(); float t = e.TaperLength + 2; for (float s = s0 + 2; s < s1 - 1; s += s - s0 < t || s1 - s < t ? 3 : 12) walls.At.Add(s); }
        if (Pinch(e) is { } room) { walls ??= new Flank(); walls.Room = room.at; walls.At.AddRange(room.steps); }
        Sweep(m, e.C, e.T, s0, s1, near == null ? e.HeightAt : s => e.HeightAt(s) - Under(e, near, s), e.BridgeAt, e.Slot, flags, 0, false, 0, gaps, walls, merge ? e.Extra : null);
        // Crosswalks between two junctions, in short pieces so that they follow the slope.
        foreach (float c in e.Cross)
        {
            float a = e.T.Asphalt - 0.35f; int last = -1; for (int i = 0; i <= 2; i++) { float d = (i - 1) * 1.5f, s = c + d, y = e.HeightAt(s) + 0.016f; int v = m.Add(V(e.C.Offset(s, -a), y), Vector3.Up, 0, d, SCross, -1, 2 * a, 99, 99, FJunction); m.Add(V(e.C.Offset(s, a), y), Vector3.Up, 2 * a, d, SCross, -1, 2 * a, 99, 99, FJunction); if (last >= 0) m.Quad(last, last + 1, v + 1, v); last = v; }
        }
    }
    /// <summary>The highways and ramps around a place where they part, as far as they can still lie side by side.</summary>
    public static IEnumerable<RoadEdge> Around(params RoadNode[] from)
    {
        var far = new Dictionary<RoadNode, float>(); var open = new Queue<RoadNode>(); foreach (var n in from) { far[n] = 0; open.Enqueue(n); } var seen = new HashSet<RoadEdge>(); bool parts = false;
        while (open.Count > 0) { var n = open.Dequeue(); parts |= n.Shape == JunctionShape.Merge; foreach (var f in n.Edges) { if (f.T.HasWalk || !f.T.Fast) continue; seen.Add(f); var o = f.A == n ? f.B : f.A; float d = far[n] + f.Length; if (d < 160 && (!far.TryGetValue(o, out float was) || d < was - 0.01f)) { far[o] = d; open.Enqueue(o); } } } return parts ? seen : Enumerable.Empty<RoadEdge>();
    }
    /// <summary>Those of them that one touches or nearly touches, or null.</summary>
    static List<RoadEdge> Near(RoadEdge e)
    {
        if (e.T.HasWalk || !e.T.Fast) return null; var box = e.C.Bounds(e.T.Half + 2); var l = Around(e.A, e.B).Where(f => f != e && f.C.Bounds(f.T.Half + 2).Intersects(box)).ToList(); return l.Count > 0 ? l : null;
    }
    /// <summary>Whether a point lies beside a road at about its height, and not beyond its ends.</summary>
    static bool Beside(RoadEdge f, Vector2 p, float y, bool ends, out float q, out float d) { q = f.C.Closest(p, out d); return (q > 0.02f && q < f.Length - 0.02f || ends && MathF.Abs((p - f.C.At(q)).Dot(f.C.Dir(q))) < 0.06f) && d < 30 && MathF.Abs(f.HeightAt(q) - y) < 1.2f; }
    /// <summary>Centre to the edge of the asphalt, on the side of the road where a point lies.</summary>
    static float Wide(RoadEdge f, Vector2 p, float q) => f.T.Asphalt + (f.Merge(0) || f.Merge(1) ? f.Extra(q, f.C.Right(q).Dot(p - f.C.At(q)) >= 0 ? 1 : -1) : 0);
    /// <summary>Where two of them lie on the same ground the bigger one is on top, by a hand's breadth, so nothing flickers.</summary>
    static float Under(RoadEdge e, List<RoadEdge> near, float s)
    {
        float y = e.HeightAt(s), low = 0; var p = e.C.At(s); foreach (var f in near) { if (f.T.Rank < e.T.Rank || f.T.Rank == e.T.Rank && f.Id > e.Id || !Beside(f, p, y, f.T.Rank > e.T.Rank, out float q, out float d)) continue; float k = Math.Clamp((Wide(f, p, q) + e.T.Asphalt + 1.5f - d) / 1.5f, 0, 1), up = y - f.HeightAt(q); low += k * (0.03f + (MathF.Abs(up) < 0.2f ? up : 0) + MathF.Abs(f.Grade(q) * e.C.Dir(s).Cross(f.C.Dir(q))) * e.T.Asphalt /* on a slope the two lean a little differently */); }
        return low;
    }

    /// <summary>What happens to the walls beside a stretch of highway or ramp where another one lies against it: where they are left out, where they start or stop, and how far out their foot may reach before it stands on the other road.</summary>
    public sealed class Flank { public List<(float a, float b, int side)> Open = new(); public List<(float s, int side, int way)> Ends = new(); public List<float> At = new(); public Func<float, int, float> Foot, Room; }
    /// <summary>Where a ramp slips off a street, the verge and the sidewalk between the two only get as wide as there is room, and begin in a point.</summary>
    static (Func<float, int, float> at, List<float> steps)? Pinch(RoadEdge e)
    {
        if (!e.T.HasWalk || e.T.Fast) return null; List<(RoadEdge r, int side, float a, float b)> l = null; List<float> steps = null; float full = e.T.Half - e.T.Asphalt; foreach (var (n, start) in new[] { (e.A, true), (e.B, false) })
        {
            if (n.Shape != JunctionShape.Merge) continue; int k = n.Legs.Length, i = Array.FindIndex(n.Legs, x => x.E == e && x.AtStart == start); if (i < 0) continue; foreach (int right in new[] { 1, -1 })
            {
                var c = n.Legs[right > 0 ? i : (i + k - 1) % k]; var o = n.Legs[right > 0 ? (i + 1) % k : (i + k - 1) % k]; if (c.Gap > 2.85f || c.HasFillet || o.E.T.Kind != RoadKind.Ramp && !RoadNetwork.Nose(n, c, right > 0 ? o : n.Legs[i]) || o.E == e) continue; int side = start ? right : -right; float at = start ? e.CutA : e.Length - e.CutB, way = start ? 1 : -1, s = at;
                for (; s >= 0 && s <= e.Length && Gap(o.E, s, side) < full; s += way * 2) (steps ??= new()).Add(Math.Clamp(s, e.CutA, e.Length - e.CutB)); (l ??= new()).Add((o.E, side, Math.Min(at, s), Math.Max(at, s)));
            }
        }
        if (l == null) return null; return ((s, side) => { float w = full; foreach (var (r, sd, a, b) in l) if (sd == side && s >= a - 0.1f && s <= b + 0.1f) w = Math.Min(w, Math.Max(0, Gap(r, s, side))); return w; }, steps ?? new());
        float Gap(RoadEdge r, float s, int side) { if (r.T.HasWalk) return Share(e, r, s, side) + 0.02f; r.C.Closest(e.C.Offset(s, e.T.Asphalt * side), out float d); return d - r.T.Half; }
    }
    /// <summary>How wide the walkway of a street can be where another street lies beside it: each gets half of the ground between the two kerbs.</summary>
    static float Share(RoadEdge e, RoadEdge o, float s, int side) { o.C.Closest(e.C.Offset(s, e.T.Asphalt * side), out float d); return Math.Max(0, (d - o.T.Asphalt) * 0.5f); }
    static Flank Flanks(RoadEdge e, List<RoadEdge> near)
    {
        var fl = new Flank { Open = Openings(e, near) ?? new() }; float s0 = e.CutA, s1 = e.Length - e.CutB; foreach (var (from, to, side) in fl.Open) { if (from > s0 + 0.05f) fl.Ends.Add((from, side, 1)); if (to < s1 - 0.05f) fl.Ends.Add((to, side, -1)); }
        // Where the two part right at the end of a junction the walls begin there.
        foreach (var (n, start) in new[] { (e.A, true), (e.B, false) }) { if (n.Shape != JunctionShape.Merge) continue; int k = n.Legs.Length, i = Array.FindIndex(n.Legs, l => l.E == e && l.AtStart == start); foreach (int right in new[] { 1, -1 }) { var c = n.Legs[right > 0 ? i : (i + k - 1) % k]; int side = start ? right : -right; float s = start ? s0 : s1; if (c.Gap < 2.85f && !c.HasFillet && !fl.Open.Any(o => o.side == side && s > o.a - 0.05f && s < o.b + 0.05f)) fl.Ends.Add((s, side, start ? -1 : 1)); } }
        float Foot(float s, int side) { float more = e.Extra(s, side), a = e.T.Asphalt + 0.44f + more; var p = e.C.Offset(s, a * side); var o = e.C.Right(s) * side; float y = e.HeightAt(s), room = 99; foreach (var f in near) if (Beside(f, p, y, false, out float q, out float d) && (f.C.At(q) - p).Dot(o) > 0) room = Math.Min(room, d - Wide(f, p, q)); return Math.Clamp(a + room, a + 0.01f, e.T.Half + more); }
        // Short steps where they lie side by side, so that both follow every hill in the same way.
        bool Side(float s) { var p = e.C.At(s); float y = e.HeightAt(s); foreach (var f in near) if (Beside(f, p, y, false, out _, out float d) && d < f.T.Asphalt + e.Side + 1) return true; return false; }
        int n2 = Math.Max(1, (int)((s1 - s0) / 2)); bool was = false; for (int i = 0; i <= n2; i++) { float s = Mathf.Lerp(s0, s1, i / (float)n2); bool now = Side(s); if (now && !was && i > 0) fl.At.Add(Mathf.Lerp(s0, s1, (i - 1) / (float)n2)); if (now || was) fl.At.Add(s); was = now; } if (fl.At.Count > 0) fl.Foot = Foot;
        return fl;
    }
    /// <summary>Where the wall beside a highway or a ramp (side 1 right, -1 left) would stand on another one that joins it, and so has to be open. Null when there is no such place.</summary>
    public static List<(float a, float b, int side)> Openings(RoadEdge e) => Near(e) is { } near ? Openings(e, near) : null;
    static List<(float a, float b, int side)> Openings(RoadEdge e, List<RoadEdge> near)
    {
        List<(float, float, int)> l = null; float s0 = e.CutA, s1 = e.Length - e.CutB, off = e.T.Asphalt + 0.22f; if (s1 - s0 < 0.05f) return null;
        // Between two roads that part, both walls begin once there is room for them side by side.
        bool On(float s, int side) { var p = e.C.Offset(s, (off + e.Extra(s, side)) * side); var o = e.C.Right(s) * side; float y = e.HeightAt(s); foreach (var f in near) if (Beside(f, p, y, false, out float q, out float d) && d < Wide(f, p, q) + ((f.C.At(q) - p).Dot(o) > 0 ? 0.82f : 0.2f)) return true; return false; }
        float Edge(float a, float b, int side, bool to) { for (int i = 0; i < 8; i++) { float m = (a + b) / 2; if (On(m, side) == to) b = m; else a = m; } return (a + b) / 2; }
        for (int side = -1; side <= 1; side += 2)
        {
            float from = -1, last = s0; bool was = false; int n = Math.Max(1, (int)((s1 - s0) / 1.5f)); for (int i = 0; i <= n; i++) { float s = Mathf.Lerp(s0, s1, i / (float)n); bool now = On(s, side); if (now && !was) from = i == 0 ? s0 : Edge(last, s, side, true); if (!now && was) Put(from, Edge(last, s, side, false)); was = now; last = s; } if (was) Put(from, s1);
            void Put(float a, float b) { l ??= new(); if (l.Count > 0 && l[^1].Item3 == side && a - l[^1].Item2 < 4) l[^1] = (l[^1].Item1, b, side); else l.Add((a, b, side)); }
        }
        return l;
    }
    public static void Sweep(RoadBuf m, in Curve2 c, RoadType t, float s0, float s1, Func<float, float> height, Func<float, bool> bridge, int slot, int flags, float sShift, bool core = false, int edge = 0, List<(float a, float b)> gaps = null, Flank walls = null, Func<float, int, float> extra = null)
    {
        bool far = m.Far; List<float> st; if (c.Links != null) { st = new() { s0 }; Pieces(c, s0, s1, (p, a, b, at) => { var k = Steps(p, a, b, far); if (!p.IsArc) k = Thin(k, s => height(s + at), bridge == null ? null : s => bridge(s + at), far ? 0.10f : 0.004f); for (int i = 1; i < k.Count; i++) st.Add(k[i] + at); }); } else st = Steps(c, s0, s1, far); if (c.IsLine) st = Thin(st, height, bridge, m.Far ? 0.10f : 0.004f); if (gaps != null) { foreach (var (a, b) in gaps) { st.RemoveAll(q => MathF.Abs(q - a) < 0.05f || MathF.Abs(q - b) < 0.05f); st.Add(a); st.Add(b); } st.Sort(); } if (walls != null) { foreach (float q in walls.Ends.Select(x => x.s).Concat(walls.At)) if (!st.Any(x => MathF.Abs(x - q) < 0.02f)) st.Add(q); st.Sort(); } int n = st.Count; bool Gap(int i) { float q = (st[i] + st[i - 1]) / 2; foreach (var (a, b) in gaps) if (q > a && q < b) return true; return false; } // where the median is open
        bool Clear(int i, int side) { float q = (st[i] + st[i - 1]) / 2; foreach (var (a, b, sd) in walls.Open) if (sd == side && q > a && q < b) return true; return false; } // where another road joins and no wall stands
        var pos = new Vector2[n]; var right = new Vector2[n]; var y = new float[n]; var br = new bool[n]; var up = new Vector3[n];
        bool anyBridge = false;
        for (int i = 0; i < n; i++) { pos[i] = c.At(st[i]); right[i] = c.Right(st[i]); y[i] = height(st[i]); br[i] = bridge != null && bridge(st[i]); anyBridge |= br[i]; }
        for (int i = 0; i < n; i++)
        {
            int a = Math.Max(0, i - 1), b = Math.Min(n - 1, i + 1);
            float g = (y[b] - y[a]) / Math.Max(0.01f, st[b] - st[a]); var d = c.Dir(st[i]);
            up[i] = new Vector3(-d.X * g, 1, -d.Y * g).Normalized();
        }
        float[] footL = null, footR = null; if (walls?.Foot != null) { footL = new float[n]; footR = new float[n]; for (int i = 0; i < n; i++) { footL[i] = t.Half + (extra?.Invoke(st[i], -1) ?? 0) - walls.Foot(st[i], -1); footR[i] = t.Half + (extra?.Invoke(st[i], 1) ?? 0) - walls.Foot(st[i], 1); } }
        float[] moreL = null, moreR = null; if (extra != null) { moreL = new float[n]; moreR = new float[n]; for (int i = 0; i < n; i++) { moreL[i] = extra(st[i], -1); moreR[i] = extra(st[i], 1); } } float More(float x, int i) => moreR == null || MathF.Abs(x) < t.Asphalt - 0.01f ? 0 : x > 0 ? moreR[i] : -moreL[i]; // a merge lane pushes the edge of the road out
        float[] roomL = null, roomR = null; if (walls?.Room != null) { roomL = new float[n]; roomR = new float[n]; for (int i = 0; i < n; i++) { roomL[i] = t.Asphalt + walls.Room(st[i], -1); roomR[i] = t.Asphalt + walls.Room(st[i], 1); } }
        float Foot(float x, int i) => roomR != null ? (MathF.Abs(x) <= t.Asphalt ? x : x > 0 ? Math.Min(x, roomR[i] + Math.Max(0, x - t.Half)) : Math.Max(x, -roomL[i] - Math.Max(0, -x - t.Half))) : footR == null || MathF.Abs(x) < t.Half - 0.01f ? x : x > 0 ? x - footR[i] : x + footL[i]; // drawn in where another road lies against this one
        void Emit(Strip sp, Func<int, bool> on, int open = 0, int fill = 0)
        {
            float dx = sp.X1 - sp.X0, dh = sp.H1 - sp.H0; if (m.Far && dx == 0 && MathF.Abs(dh) < 0.3f) return; float len = MathF.Sqrt(dx * dx + dh * dh); int wall = fill == 0 && walls != null && MathF.Sign(sp.X0) == MathF.Sign(sp.X1) && Math.Max(MathF.Abs(sp.X0), MathF.Abs(sp.X1)) > t.Asphalt + 0.01f ? MathF.Sign(sp.X0) : 0;
            int b0 = -1; bool prevOn = false;
            for (int i = 0; i < n; i++)
            {
                bool o = on == null || on(i);
                var r = new Vector3(right[i].X, 0, right[i].Y);
                // Normal of the strip: rotate its cross direction a quarter turn so it points up or outwards.
                var nn = (up[i] * (MathF.Abs(dx) / len) + r * (dx == 0 ? 0 : -dh * MathF.Sign(dx) / len));
                if (MathF.Abs(dx) < 1e-4f) nn = r * (sp.Sgn != 0 ? sp.Sgn : OutSign(sp, t));
                if (sp.Sgn == -2) nn = -nn; nn = nn.Normalized();
                float m0 = More(sp.X0, i), m1 = More(sp.X1, i), x0 = Foot(sp.X0, i) + m0, x1 = Foot(sp.X1, i) + m1; var p0 = new Vector3(pos[i].X + right[i].X * x0, y[i] + sp.H0, pos[i].Y + right[i].Y * x0);
                var p1 = new Vector3(pos[i].X + right[i].X * x1, y[i] + sp.H1, pos[i].Y + right[i].Y * x1);
                float d0 = st[i] - s0, d1 = s1 - st[i];
                int a = m.Add(p0, nn, sp.X0 + m0, st[i] + sShift, sp.Surf, slot, (float)t.Kind, d0, d1, flags);
                m.Add(p1, nn, sp.X1 + m1 + (dx == 0 ? dh : 0), st[i] + sShift, sp.Surf, slot, (float)t.Kind, d0, d1, flags);
                if (i > 0 && (o || prevOn) && (open == 0 || Gap(i) == (open == 2)) && (wall == 0 || !Clear(i, wall)) && (fill == 0 || Clear(i, fill))) m.Quad(b0, b0 + 1, a + 1, a);
                b0 = a; prevOn = o;
            }
        }
        // The core is what lies between the kerbs: a main road that runs on through a junction.
        foreach (var sp in Sections[(int)t.Kind]) { if (edge != 0 && (MathF.Sign(sp.X0) != edge || MathF.Max(MathF.Abs(sp.X0), MathF.Abs(sp.X1)) < t.Asphalt + 0.01f)) continue; if (core && (Math.Max(MathF.Abs(sp.X0), MathF.Abs(sp.X1)) > t.Asphalt + 0.01f || sp.X0 == sp.X1 && MathF.Abs(sp.X0) > t.Asphalt - 0.01f)) continue; Emit(sp, null, gaps != null && Math.Max(MathF.Abs(sp.X0), MathF.Abs(sp.X1)) < t.MedianHalf + 0.01f ? 1 : 0); }
        if (gaps != null)
        {
            // Plain asphalt where the median is open, and a kerb across each of its two ends.
            float w = t.MedianHalf; Emit(new Strip(-w, 0, w, 0, SAsphalt), null, 2); if (!m.Far) foreach (var (a, b) in gaps) foreach (var (s, sg) in new[] { (a, 1), (b, -1) })
            {
                var p = c.At(s); var r = c.Right(s); var d = c.Dir(s) * sg; float y0 = height(s); var nn = new Vector3(d.X, 0, d.Y); int First(float x, float up) => m.Add(new Vector3(p.X + r.X * x, y0 + up, p.Y + r.Y * x), nn, x, s + up, SKerb, slot, (float)t.Kind, s - s0, s1 - s, flags); int i0 = First(-w, 0), i1 = First(w, 0), i2 = First(w, KerbH), i3 = First(-w, KerbH); m.Quad(i0, i1, i2, i3);
            }
        }
        // Asphalt between two roads that part, up to where their walls begin, and the ends of those walls.
        if (walls != null) foreach (int sd in new[] { -1, 1 }) if (walls.Open.Any(o => o.side == sd)) Emit(new Strip(sd * (t.Asphalt - 0.3f), -0.06f, sd * (t.Asphalt + 0.64f), -0.06f, SPlain), null, 0, sd);
        if (walls != null && !m.Far) foreach (var (s, sd, sg) in walls.Ends)
        {
            var p = c.At(s); var r = c.Right(s) * sd; var d = c.Dir(s) * sg; float y0 = height(s), a0 = t.Asphalt + (extra?.Invoke(s, sd) ?? 0), w = walls.Foot?.Invoke(s, sd) ?? t.Half + a0 - t.Asphalt; var nn = new Vector3(d.X, 0, d.Y); int First(float x, float up) => m.Add(new Vector3(p.X + r.X * x, y0 + up, p.Y + r.Y * x), nn, x, up, SConcrete, slot, (float)t.Kind, s - s0, s1 - s, flags);
            int i0 = First(a0, 0), i1 = First(a0 + 0.18f, 0.32f), i2 = First(a0 + 0.26f, 0.82f), i3 = First(a0 + 0.44f, 0.82f), i4 = First(w, -0.15f), i5 = First(w, -1.3f), i6 = First(a0, -1.3f); m.Tri(i0, i1, i4); m.Tri(i1, i2, i4); m.Tri(i2, i3, i4); m.Quad(i0, i4, i5, i6);
        }
        if (core || edge != 0) return;
        if (!anyBridge) return;
        float h = t.Half;
        for (int sd = -1; sd <= 1; sd += 2)
        {
            Emit(new Strip(sd * h, KerbH, sd * (h + 0.35f), KerbH, SConcrete), i => br[i]);
            Emit(new Strip(sd * (h + 0.35f), KerbH, sd * (h + 0.35f), -0.55f, SConcrete), i => br[i]);
            Emit(new Strip(sd * (h + 0.35f), -0.55f, sd * (h - 1.6f), -1.5f, SConcrete), i => br[i]);
            if (!t.HasWalk) continue;
            Emit(new Strip(sd * (h + 0.02f), KerbH, sd * (h + 0.02f), 1.05f, SConcrete, -sd), i => br[i]);
            Emit(new Strip(sd * (h + 0.02f), 1.05f, sd * (h + 0.26f), 1.05f, SConcrete), i => br[i]);
            Emit(new Strip(sd * (h + 0.26f), 1.05f, sd * (h + 0.26f), KerbH, SConcrete), i => br[i]);
        }
        Emit(new Strip(-(h - 1.6f), -1.5f, h - 1.6f, -1.5f, SConcrete), i => br[i]);
    }

    static float OutSign(Strip sp, RoadType t)
    {
        // Kerbs face the carriageway, outer walls face away from the road.
        float s = MathF.Sign(sp.X0);
        bool outer = MathF.Abs(sp.X0) >= t.Half - 0.01f;
        bool median = t.MedianHalf > 0 && MathF.Abs(MathF.Abs(sp.X0) - t.MedianHalf) < 0.01f;
        return outer || median ? s : -s;
    }

    static Vector3 V(Vector2 p, float y) => new(p.X, y, p.Y);

    public static int EdgeFlags(RoadEdge e)
    {
        int f = (e.Has(RoadOpt.BusLane) ? FBus : 0) | (e.Has(RoadOpt.Tram) ? FTram : 0) | (e.Has(RoadOpt.TramFwd) ? FRailA : 0) | (e.Has(RoadOpt.TramBack) ? FRailB : 0) | (e.Has(RoadOpt.NoParking) ? FNoPark : 0) | (e.Has(RoadOpt.NoTrucks) ? FNoTruck : 0) | (Lanes.Pocket(e, 0) ? FTurnB : 0) | (Lanes.Pocket(e, 1) ? FTurnA : 0); var verge = e.Opt & RoadOpt.Verge; if (verge == RoadOpt.Paved) f |= FPaved; else if (verge != 0) f |= FGrass; if (City.RunsOn(e, true)) f |= FOnA; if (City.RunsOn(e, false)) f |= FOnB; f |= e.Turns * FTurns;
        if (e.T.Fast)
        {
            // On highways these switches have other meanings, because nobody parks, walks or takes a streetcar there: see merge lanes in the shader.
            f &= FNoTruck; if (e.Merge(0)) f |= FTurnB | (e.TaperIn(0) ? FRightA : 0) | (e.TaperOut(0) ? FRightB : 0); if (e.Merge(1)) f |= FTurnA | (e.TaperIn(1) ? FGrass : 0) | (e.TaperOut(1) ? FPaved : 0); for (int w = 0; w < 2; w++) if (MergeLane.IntoExit(e, w)) f |= FTurns << w;
        }
        else if (e.A.Control == NodeControl.RightOnly) { int i = Array.FindIndex(e.A.Legs, l => l.E == e && l.AtStart); if (i >= 0 && i != e.A.MainA && i != e.A.MainB && e.A.Legs[i].CanArrive && !e.T.Merges) f |= FRightA; }
        if (!e.T.Fast && e.B.Control == NodeControl.RightOnly) { int i = Array.FindIndex(e.B.Legs, l => l.E == e && !l.AtStart); if (i >= 0 && i != e.B.MainA && i != e.B.MainB && e.B.Legs[i].CanArrive && !e.T.Merges) f |= FRightB; }
        if (e.Length - e.CutA - e.CutB < 9) return f;
        foreach (var l in e.A.Legs) if (l.E == e && l.AtStart && l.Stop && l.CanArrive) f |= FStopA;
        foreach (var l in e.B.Legs) if (l.E == e && !l.AtStart && l.Stop && l.CanArrive) f |= FStopB;
        return f;
    }

    /// <summary>The two arms of a one-way highway that runs on past a ramp.</summary>
    static bool RunsPast(RoadNode n, out int a, out int b)
    {
        a = b = -1; if (n.Shape != JunctionShape.Merge) return false; var L = n.Legs; float best = 0.93f; for (int i = 0; i < L.Length; i++) for (int j = 0; j < L.Length; j++) if (i != j && L[i].E.T == L[j].E.T && L[i].E.T.TakesMergeLane && L[i].E.T.OneWay && L[i].CanArrive && L[j].CanLeave && -L[i].Dir(0).Dot(L[j].Dir(0)) is var d && d > best) { best = d; a = i; b = j; } return a >= 0;
    }
    /// <summary>Whether this road comes out of the side of a highway: a ramp, or two lanes and more that leave it like one.</summary>
    static bool Branch(RoadNode n, RoadEdge e) => e.T.Kind == RoadKind.Ramp || Parting.Leaves(n, e);
    /// <summary>What to paint where a highway runs through a junction: its merge lanes as far as they reach it, and a broken line on the sides where a ramp joins or leaves.</summary>
    static int PastFlags(RoadNode n, in Leg l)
    {
        var e = l.E; int f = EdgeFlags(e) & (FBus | FTram | FNoTruck) | FNoPark; if (!e.T.Fast) return f; f &= FNoTruck; float at = l.AtStart ? 0 : e.Length; if (e.Extra(at, 1) > 0.1f) f |= FTurnB; if (e.Extra(at, -1) > 0.1f) f |= FTurnA;
        foreach (var r in n.Legs) if (r.E != e && Branch(n, r.E) && MergeLane.At(n, r.E, out _, out var main, out int way, out bool right)) { bool same = (main == e) || (main.A == n) != (e.A == n); f |= (way == 0) == right == same ? FOnA : FOnB; } return f;
    }

    public static void Node(RoadBuf m, RoadNode n)
    {
        var L = n.Legs; int k = L.Length; if (k > 0 && L[0].E.T.IsRail) return;
        if (k == 0) { PathNode(m, n); return; }
        if (n.Zebra) Zebra(m, n); if (k > 1) TramRails(m, n);
        if (n.Shape == JunctionShape.Through) return;
        if (k == 1) { if (!n.Outside) Cap(m, n); return; }
        if (n.Shape == JunctionShape.Bend) { Bend(m, n); return; }

        const float F = FJunction;
        int Flat(Vector2 p, float y, float surf, Vector3 nn, float type = 0) => m.Add(V(p, y), nn, p.X - n.P.X, p.Y - n.P.Y, surf, -1, type, 99, 99, F);
        float kind = 0; foreach (var l in L) kind = Math.Max(kind, (float)l.E.T.Kind);
        // Right turns only: the main road, its median and its lanes run straight on, and the side road ends at its edge.
        int ma = n.MainA, mb = n.MainB; bool right = n.Control == NodeControl.RightOnly || RunsPast(n, out ma, out mb); if (n.Control == NodeControl.RightOnly) (ma, mb) = (n.MainA, n.MainB); bool painted = LanePaint.Draws(n, right && ma >= 0 && mb >= 0 && L[ma].E.T == L[mb].E.T); /* the lines follow the lanes, see below */ if (right) foreach (int i in new[] { ma, mb }) { var l = L[i]; var e = l.E; float a = l.AtStart ? 0 : e.Length - l.Cut, b = l.AtStart ? l.Cut : e.Length; if (b - a > 0.05f) Sweep(m, e.C, e.T, a, b, e.HeightAt, null, e.Slot, PastFlags(n, l) | (painted ? LanePaint.Bare : 0), 0, true, 0, null, n.Shape == JunctionShape.Merge && e.T.Fast && b - a > 4 ? new Flank { At = Enumerable.Range(1, (int)((b - a) / 2)).Select(i => a + (b - a) * i / ((int)((b - a) / 2) + 1)).ToList() } : null, e.Merge(0) || e.Merge(1) ? e.Extra : null); }
        // A street that turns a corner right where ramps join it: the outside of the bend is round. The median stays out of it, cars curve through from where the lanes end.
        bool bent = !right && Turns(n, out ma, out mb);
        // Two streets that part at a narrow angle share a long piece of asphalt: the lanes of the straighter one run on over it, up to the middle of the junction.
        bool lined = false; if (!right && !bent && n.Shape == JunctionShape.Merge) for (int i = 0; i < k; i++)
        {
            int j = (i + 1) % k; if (L[i].Gap > 0.6f || Math.Min(L[i].Cut, L[j].Cut) < 20 || !Street(L[i]) || !Street(L[j])) continue; float On(int a) { float b = 1; for (int q = 0; q < k; q++) if (q != a) b = Math.Min(b, L[a].Dir(0).Dot(L[q].Dir(0))); return L[a].E.T.Rank * 0.02f - b; } var l = L[On(i) >= On(j) ? i : j]; if (l.E.T.MedianHalf > 0.05f) continue; float from = 12; for (int q = 0; q < k; q++) if (q != i && q != j) from = Math.Max(from, L[q].Cut + 3); if (l.Cut - from < 8) continue;
            var e = l.E; float a0 = l.AtStart ? from : e.Length - l.Cut, b0 = l.AtStart ? l.Cut : e.Length - from; Sweep(m, e.C, e.T, a0, b0, e.HeightAt, null, e.Slot, PastFlags(n, l), 0, true); lined = true;
        }
        static bool Street(in Leg l) => !l.E.T.Merges && !l.E.T.Fast && l.E.T.HasWalk;
        bool Main(int i) => right && (i == ma || i == mb); var blend = RoadBlend.Of(n); blend?.Draw(m, F, FNoPark, KerbH);

        if (n.Shape == JunctionShape.Merge)
        {
            for (int li = 0; li < k; li++)
            {
                if (Main(li)) continue; var l = L[li]; float under = right || bent || lined ? 0.03f : 0; var near = Near(l.E); int prev = -1; int c = Math.Max(1, (int)(l.Cut / (near != null ? 2f : 4f))); if (bent && (li == ma || li == mb)) under = 0; float less = Math.Max(0, RoadNetwork.Narrows(L, li)); /* the wide end of a highway closes in on the two roads that it goes on as */ if (less > 0.05f) c = Math.Max(c, (int)(l.Cut / 2));
                for (int i = 0; i <= c; i++)
                {
                    float s = l.Cut * i / c, a = l.E.T.Asphalt - less * (1 - Mathf.SmoothStep(0, l.Cut, s)), y = l.Y(s) - (near != null ? Under(l.E, near, l.AtStart ? s : l.E.Length - s) : under * (1 - i / (float)c));
                    int v = Flat(l.Off(s, -a), y, SPlain, Vector3.Up, kind); Flat(l.Off(s, a), y, SPlain, Vector3.Up, kind);
                    if (prev >= 0) m.Quad(prev, prev + 1, v + 1, v);
                    prev = v;
                }
                if (l.E.T.Kind != RoadKind.Ramp || !Beside(n, l) || m.Far || painted) continue;
                // The line along its outer edge runs on from that of the highway.
                int past = -1; for (int j = 0; j < k; j++) if (L[j].E.T.TakesMergeLane && L[j].Dir(0).Dot(l.Dir(0)) < -0.9f) past = j; if (past < 0) continue; var h = L[past]; float a0 = l.E.T.Asphalt, off = (l.At(0) - n.P).Dot(l.Right(0)); int sd = off > 0 ? 1 : -1; float line = (h.E.T.OneWay ? 0.5f * h.E.T.Fwd * h.E.T.LaneW + 0.15f : h.E.T.MedianHalf + h.E.T.Fwd * h.E.T.LaneW + 0.12f) + (Extra(h, -sd, 0) > 0.1f ? h.E.T.LaneW : 0), shift = line - MathF.Abs(off) - 2.05f; prev = -1;
                for (int i = 0; i <= c; i++)
                {
                    float s = l.Cut * i / c, y = l.Y(s) + 0.012f - (near != null ? Under(l.E, near, l.AtStart ? s : l.E.Length - s) : under * (1 - i / (float)c)), mid = 2.05f + shift * (1 - Mathf.SmoothStep(0, Math.Min(l.Cut, 36), s)); int way = l.AtStart ? sd : -sd;
                    int v = m.Add(V(l.Off(s, sd * (mid - 0.2f)), y), Vector3.Up, way * 1.85f, l.AtStart ? s : -s, SAsphalt, -1, (float)RoadKind.Ramp, 99, 99, F); m.Add(V(l.Off(s, sd * (mid + 0.2f)), y), Vector3.Up, way * 2.25f, l.AtStart ? s : -s, SAsphalt, -1, (float)RoadKind.Ramp, 99, 99, F); if (prev >= 0) { if (sd > 0) m.Quad(prev, prev + 1, v + 1, v); else m.Quad(prev + 1, prev, v, v + 1); } prev = v;
                }
            }
            if (painted) LanePaint.Draw(m, n);
            // And the last bit of asphalt between two that part, up to where their walls begin.
            for (int li = 0; li < k; li++)
            {
                var l = L[li]; var o = L[(li + 1) % k]; if (l.Gap >= 2.85f || l.HasFillet || l.E.T.HasWalk || o.E.T.HasWalk) continue; float a = l.E.T.Asphalt; int prev = -1; for (float s = Math.Max(0, l.Cut - 24); s < l.Cut + 1.9f; s += 2) { float q = Math.Min(s, l.Cut), y = l.Y(q) - 0.07f; o.E.C.Closest(l.Off(q, a), out float d); if (d < o.E.T.Asphalt - 1) { prev = -1; continue; } int v = Flat(l.Off(q, a - 0.3f), y, SPlain, Vector3.Up, kind); Flat(l.Off(q, a + 0.85f), y, SPlain, Vector3.Up, kind); if (prev >= 0) m.Quad(prev, prev + 1, v + 1, v); prev = v; }
            }
        }

        var carried = k == 2 && blend == null ? RoadBlend.Corner(n) : null; var rim = new List<(Vector2 p, float y)>();
        // On a hilltop or in a dip the roads bend up or down before they reach the junction's edge, and the land with them: a flat fan would lie under the land there, so it gets rings that follow the roads.
        bool bow = false; if (carried == null) foreach (var l in L) for (int q = 1; q < 4; q++) bow |= MathF.Abs(l.Y(l.Cut * q / 4) - Mathf.Lerp(n.Y, l.Y(l.Cut), q / 4f)) > 0.04f;
        for (int i = 0; i < k; i++)
        {
            var li = L[i]; var lj = L[(i + 1) % k];
            var kerb = new List<(Vector2 p, float y)>(); var outer = new List<(Vector2 p, float y)>();
            if (blend != null) { int c = m.Far ? 6 : 16; for (int q = 0; q <= c; q++) { float t = (i == 0 ? q : c - q) / (float)c; int sd = i == 0 ? -1 : 1; kerb.Add(blend.At(t, sd * blend.Edge(t))); outer.Add(blend.At(t, sd * blend.Outer(t))); } } else if (bent && li.Gap >= 2.85f) Around(n, i, ma, mb, kerb, outer, m.Far); else Corner(n, li, lj, kerb, outer, m.Far, out _);
            // Road surface: a fan from the middle of the junction.
            if (blend != null) { }
            else if (n.Shape != JunctionShape.Merge && right)
            {
                // The side road opens onto the edge of the main road.
                bool mi = Main(i), mj = Main((i + 1) % k); if (!(mi && mj)) { var main = mi ? li : mj ? lj : L[ma]; var d = L[mb].Dir(0); var o = Curve2.RightOf(d); var side = mi ? lj : li; if (side.Dir(0).Dot(o) < 0) o = -o; int c = Flat(n.P + o * main.E.T.Asphalt, n.Y, SPlain, Vector3.Up, kind), prev = -1; if (!mi) prev = Flat(li.At(li.Cut), li.Y(li.Cut), SPlain, Vector3.Up, kind); foreach (var (p, y) in kerb) { int v = Flat(p, y, SPlain, Vector3.Up, kind); if (prev >= 0) m.Tri(c, prev, v); prev = v; } if (!mj) { int v = Flat(lj.At(lj.Cut), lj.Y(lj.Cut), SPlain, Vector3.Up, kind); m.Tri(c, prev, v); } }
            }
            else if (n.Shape != JunctionShape.Merge)
            {
                int c = Flat(n.P, n.Y, SPlain, Vector3.Up, kind);
                if (bow)
                {
                    var way = new List<(Vector2 p, float y)> { (li.At(li.Cut), li.Y(li.Cut)) }; way.AddRange(kerb); way.Add((lj.At(lj.Cut), lj.Y(lj.Cut))); int[] was = null;
                    for (int q = 0; q < way.Count; q++)
                    {
                        float w = q / (float)(way.Count - 1), off = way[q].y - Mathf.Lerp(li.Y(li.Cut), lj.Y(lj.Cut), w); var now = new int[4]; for (int u = 0; u < 4; u++) { float t = (u + 1) / 4f; now[u] = Flat(n.P.Lerp(way[q].p, t), Mathf.Lerp(li.Y(li.Cut * t), lj.Y(lj.Cut * t), w) + off * t, SPlain, Vector3.Up, kind); }
                        if (was != null) { m.Tri(c, was[0], now[0]); for (int u = 1; u < 4; u++) { m.Tri(was[u - 1], was[u], now[u]); m.Tri(was[u - 1], now[u], now[u - 1]); } } was = now;
                    }
                }
                else
                {
                    int prev = Flat(li.At(li.Cut), li.Y(li.Cut), SPlain, Vector3.Up, kind);
                    foreach (var (p, y) in kerb) { int v = Flat(p, y, SPlain, Vector3.Up, kind); m.Tri(c, prev, v); prev = v; }
                    int last = Flat(lj.At(lj.Cut), lj.Y(lj.Cut), SPlain, Vector3.Up, kind); m.Tri(c, prev, last);
                }
                if (carried != null) { rim.Add((li.At(li.Cut), li.Y(li.Cut))); rim.AddRange(kerb); if (i == 1) { rim.Add(rim[0]); carried.Draw(m, F, FNoPark, KerbH, p => OnFan(n, rim, p) + 0.016f); } }
            }
            bool walk = li.E.T.HasWalk || lj.E.T.HasWalk;
            if (right && !walk && Main(i) && Main((i + 1) % k))
            {
                // Nothing joins on this side: the barrier of the highway simply goes on.
                foreach (var (l, s) in new[] { (li, li.AtStart ? 1 : -1), (lj, lj.AtStart ? -1 : 1) }) { float a = l.AtStart ? 0 : l.E.Length - l.Cut, b = l.AtStart ? l.Cut : l.E.Length; if (b - a > 0.05f) Sweep(m, l.E.C, l.E.T, a, b, l.E.HeightAt, null, l.E.Slot, 0, 0, false, s, null, null, l.E.Merge(0) || l.E.Merge(1) ? l.E.Extra : null); } continue;
            }
            if (bent && li.Gap >= 2.85f && kerb.Count > 1) { int c = Flat(n.P, n.Y - 0.015f, SPlain, Vector3.Up, kind), prev = -1; foreach (var (p, y) in kerb) { int v = Flat(p, y - 0.015f, SPlain, Vector3.Up, kind); if (prev >= 0) m.Tri(c, prev, v); prev = v; } }
            else if ((RoadNetwork.Nose(n, li, lj) || n.Shape == JunctionShape.Merge && li.HasFillet && li.E.T.HasWalk && lj.E.T.HasWalk) && kerb.Count > 1)
            {
                // Asphalt from the middle up to the tip between two that part, or to the round kerb at another corner here.
                int c = Flat(n.P, n.Y - 0.012f, SPlain, Vector3.Up, kind), prev = -1; void To(Vector2 p, float y) { int v = Flat(p, y - 0.012f, SPlain, Vector3.Up, kind); if (prev >= 0) m.Tri(c, prev, v); prev = v; }
                To(li.At(0), li.Y(0)); int parts = m.Far ? 6 : 24; /* fine enough that the edge of a bend shows no slit */ for (int q = 0; q < parts; q++) { float s = li.Cut * q / parts; To(li.Off(s, li.E.T.Asphalt), li.Y(s)); } foreach (var (p, y) in kerb) To(p, y); for (int q = parts - 1; q >= 0; q--) { float s = lj.Cut * q / parts; To(lj.Off(s, -lj.E.T.Asphalt), lj.Y(s)); } To(lj.At(0), lj.Y(0));
            }
            else if (n.Shape == JunctionShape.Merge && (li.Gap >= 2.85f || li.Blunt) && kerb.Count > 1)
            {
                // Arms that part slowly leave a sliver between themselves and the kerb that curves past both.
                float all = li.Cut + lj.Cut; int prev = -1; for (int q = 0; q < kerb.Count; q++)
                {
                    float at = all * q / (kerb.Count - 1); var (p, y) = kerb[q]; var inner = at <= li.Cut ? li.At(li.Cut - at) : lj.At(at - li.Cut); float low = walk ? 0.012f : 0.05f; int v = Flat(inner, (walk ? y : at <= li.Cut ? li.Y(li.Cut - at) : lj.Y(at - li.Cut)) - low, SPlain, Vector3.Up, kind); Flat(p, y - low, SPlain, Vector3.Up, kind); if (prev >= 0) m.Quad(prev, prev + 1, v + 1, v); prev = v;
                }
            }
            if (!walk && !li.HasFillet)
            {
                // The same concrete barrier as beside the highway itself, bent around.
                bool deck = !m.Far && li.E.BridgeAt(li.AtStart ? li.Cut : li.E.Length - li.Cut) && lj.E.BridgeAt(lj.AtStart ? lj.Cut : lj.E.Length - lj.Cut); int last = -1; var pr = deck ? new (float x, float h)[] { (0, 0), (0.18f, 0.32f), (0.26f, 0.82f), (0.44f, 0.82f), (10, -0.15f), (10, KerbH), (10.35f, KerbH), (10.35f, -0.55f), (8.4f, -1.5f) } /* the ledge and the side of the bridge go around with it; 10 stands for the foot of the wall */ : new (float x, float h)[] { (0, 0), (0.18f, 0.32f), (0.26f, 0.82f), (0.44f, 0.82f), (10, -0.15f), (10, -1.3f) }; for (int q = 0; q < kerb.Count; q++)
                {
                    var (p, y) = kerb[q]; var (o, _) = outer[q]; float w = Math.Max(0.6f, p.DistanceTo(o)); var u = (o - p).Normalized(); int first = -1; for (int z = 0; z + 1 < pr.Length; z++) { var (x0, h0) = pr[z]; var (x1, h1) = pr[z + 1]; if (x0 > 5) x0 += w - 10; if (x1 > 5) x1 += w - 10; var nn = new Vector3(0, x1 - x0, 0) - V(u, 0) * (h1 - h0); nn = nn.LengthSquared() < 1e-6f ? Vector3.Up : nn.Normalized(); int v = m.Add(V(p + u * x0, y + h0), nn, x0, 0, SConcrete, -1, 0, 99, 99, F); m.Add(V(p + u * x1, y + h1), nn, x1, 0, SConcrete, -1, 0, 99, 99, F); if (first < 0) first = v; if (last >= 0) m.Quad(last + z * 2, last + z * 2 + 1, v + 1, v); } last = first;
                }
                continue;
            }
            float top = walk ? KerbH : 0.02f, surf = walk ? SWalk : SPlain;
            // Kerb face and pavement.
            int pk = -1, pt = -1, po = -1;
            for (int q = 0; q < kerb.Count; q++)
            {
                var (p, y) = kerb[q]; var (o, oy) = outer[q];
                var side = V((p - o).Normalized(), 0); if (m.Far && q > 0 && q < kerb.Count - 1 && p.DistanceTo(kerb[q - 1].p) < 0.05f) continue;
                int a = m.Add(V(p, y), side, 0, 0, SKerb, -1, 0, 99, 99, F), b = m.Add(V(p, y + top), side, 0, top, SKerb, -1, 0, 99, 99, F);
                int t0 = Flat(p, y + top, surf, Vector3.Up), t1 = Flat(o, oy + top, surf, Vector3.Up);
                int s0 = m.Add(V(o, oy + top), -side, 0, 0, SKerb, -1, 0, 99, 99, F), s1 = m.Add(V(o, oy - 1.3f), -side, 0, 1.4f, SKerb, -1, 0, 99, 99, F);
                if (pk >= 0) { if (!m.Far) m.Quad(pk, pk + 1, b, a); m.Quad(pt, pt + 1, t1, t0); m.Quad(po, po + 1, s1, s0); }
                pk = a; pt = t0; po = s0;
            }
        }

        for (int i = 0; i < k; i++)
            {
                if (!L[i].Crosswalk) continue;
                float cs = L[i].CrossS, wo = L[i].E.T.WalkOffset;
                var a = L[i].Off(cs, -wo); var b = L[i].Off(cs, wo);
                float len = a.DistanceTo(b); if (len < 6) continue;
                var d = (b - a) / len; var r = Curve2.RightOf(d) * 1.35f;
                float trim = L[i].E.T.WalkOffset - L[i].E.T.Asphalt - 0.4f, y = n.Y + 0.012f;
                var p0 = a + d * trim; var p1 = b - d * trim; float w = p0.DistanceTo(p1);
                int v = m.Add(V(p0 - r, y), Vector3.Up, 0, -1.35f, SCross, -1, w, 99, 99, F); m.Add(V(p0 + r, y), Vector3.Up, 0, 1.35f, SCross, -1, w, 99, 99, F);
                m.Add(V(p1 + r, y), Vector3.Up, w, 1.35f, SCross, -1, w, 99, 99, F); m.Add(V(p1 - r, y), Vector3.Up, w, -1.35f, SCross, -1, w, 99, 99, F);
                m.Quad(v, v + 1, v + 2, v + 3);
            }
    }

    /// <summary>How high the asphalt of a junction lies at a point: it is a fan from its middle to the points along its rim.</summary>
    static float OnFan(RoadNode n, List<(Vector2 p, float y)> rim, Vector2 p)
    {
        var q = p - n.P; for (int i = 0; i + 1 < rim.Count; i++) { Vector2 a = rim[i].p - n.P, b = rim[i + 1].p - n.P; float d = a.Cross(b); if (MathF.Abs(d) < 0.01f) continue; float u = q.Cross(b) / d, v = a.Cross(q) / d; if (u >= -0.01f && v >= -0.01f && u + v <= 1.05f) return n.Y + u * (rim[i].y - n.Y) + v * (rim[i + 1].y - n.Y); } return n.Y;
    }

    /// <summary>Streetcar rails across a junction, a strip just above its surface.</summary>
    static void TramRails(RoadBuf m, RoadNode n)
    {
        foreach (var (a, b, c, d) in City.RailCorners(n))
        {
            int k = m.Far ? 5 : Math.Clamp((int)(a.DistanceTo(d) / 0.8f), 4, 40), prev = -1; float along = 0; var last = a; for (int i = 0; i <= k; i++)
            {
                float t = i / (float)k; var p = Life.Bez(a, b, c, d, t); var f = Life.Bez(a, b, c, d, Math.Min(1, t + 0.03f)) - Life.Bez(a, b, c, d, Math.Max(0, t - 0.03f)); var r = new Vector3(-f.Z, 0, f.X).Normalized() * 1.15f; along += p.DistanceTo(last); last = p; p.Y += 0.022f;
                int V(Vector3 q, float x) => m.Add(q, Vector3.Up, x, along, STram, -1, 0, q.X - n.P.X, q.Z - n.P.Y, FJunction); int v = V(p - r, -1.15f); V(p + r, 1.15f); if (prev >= 0) m.Quad(prev, prev + 1, v + 1, v); prev = v;
            }
        }
    }

    static void Zebra(RoadBuf m, RoadNode n)
    {
        var t = n.Legs[0].E.T; var r = n.Legs[0].Right(0); var d = n.Legs[0].Dir(0) * 1.5f; float y = n.Y + 0.014f, a = t.Asphalt - 0.35f, w = 2 * a; const float F = FJunction;
        var p0 = n.P - r * a; var p1 = n.P + r * a;
        int v = m.Add(V(p0 - d, y), Vector3.Up, 0, -1.5f, SCross, -1, w, 99, 99, F); m.Add(V(p0 + d, y), Vector3.Up, 0, 1.5f, SCross, -1, w, 99, 99, F);
        m.Add(V(p1 + d, y), Vector3.Up, w, 1.5f, SCross, -1, w, 99, 99, F); m.Add(V(p1 - d, y), Vector3.Up, w, -1.5f, SCross, -1, w, 99, 99, F); m.Quad(v, v + 1, v + 2, v + 3);
    }

    /// <summary>Where only foot paths meet: a small paved patch with rounded grass edges.</summary>
    static void PathNode(RoadBuf m, RoadNode n)
    {
        var L = n.PathLegs; int k = L.Length; if (k == 0 || n.Shape == JunctionShape.Through || (k == 1 && n.Outside)) return; const float F = FJunction, P0 = (float)RoadKind.Path; float T = P0; foreach (var q in L) if (q.E.T.Kind == RoadKind.Promenade) T = (float)RoadKind.Promenade; float y = n.Y + KerbH;
        int At(Vector2 p, float h, float surf) => m.Add(V(p, h), Vector3.Up, p.X - n.P.X, p.Y - n.P.Y, surf, -1, T, 99, 99, F);
        var pts = new List<Vector2>(); var outs = new List<Vector2>();
        if (k == 1)
        {
            var od = -L[0].Dir(0); var r = Curve2.RightOf(L[0].Dir(0)); float a = L[0].E.T.Asphalt;
            for (int i = 0; i <= 8; i++) { float q = MathF.PI * i / 8; var u = r * MathF.Cos(q) + od * MathF.Sin(q); pts.Add(n.P + u * a); outs.Add(n.P + u * (a + 0.5f)); }
        }
        else
            for (int i = 0; i < k; i++)
            {
                var li = L[i]; var lj = L[(i + 1) % k]; float ai = li.E.T.Asphalt, hi = li.E.T.Half; var p0 = li.Off(li.Cut, ai); var p3 = lj.Off(lj.Cut, -ai); var q0 = li.Off(li.Cut, hi); var q3 = lj.Off(lj.Cut, -hi);
                pts.Add(li.Off(li.Cut, -ai)); outs.Add(li.Off(li.Cut, -ai)); float hk = p0.DistanceTo(p3) * 0.36f; var d0 = -li.Dir(li.Cut); var d3 = -lj.Dir(lj.Cut);
                for (int q = 0; q <= 6; q++) { pts.Add(Bez(p0, p0 + d0 * hk, p3 + d3 * hk, p3, q / 6f)); outs.Add(Bez(q0, q0 + d0 * hk * 0.8f, q3 + d3 * hk * 0.8f, q3, q / 6f)); }
            }
        int c = At(n.P, y, SPath), cnt = pts.Count, loop = k == 1 ? cnt - 1 : cnt;
        for (int i = 0; i < loop; i++)
        {
            int j = (i + 1) % cnt; int a = At(pts[i], y, SPath), b = At(pts[j], y, SPath); m.Tri(c, a, b);
            if (outs[i] == pts[i] || outs[j] == pts[j]) continue;
            int g0 = At(pts[i], y, SGreen), g1 = At(pts[j], y, SGreen), g2 = At(outs[j], y - 0.04f, SGreen), g3 = At(outs[i], y - 0.04f, SGreen); m.Quad(g0, g1, g2, g3);
            var e0 = outs[i] + (outs[i] - pts[i]).Normalized() * 0.9f; var e1 = outs[j] + (outs[j] - pts[j]).Normalized() * 0.9f;
            int h0 = At(outs[i], y - 0.04f, SGreen), h1 = At(outs[j], y - 0.04f, SGreen), h2 = At(e1, n.Y - 0.45f, SGreen), h3 = At(e0, n.Y - 0.45f, SGreen); m.Quad(h0, h1, h2, h3);
        }
    }

    /// <summary>What a merge lane adds beside a leg, right of it (1) or left (-1) seen from the junction.</summary>
    static float Extra(in Leg l, int side, float s) => l.E.Extra(l.AtStart ? s : l.E.Length - s, l.AtStart ? side : -side);
    /// <summary>
    /// How much of a merge lane runs on beside a leg that has none itself. The lane ends where the middle of the ramp leaves the highway, but the ramp still needs
    /// a while to swing clear of it, and until then the lane has to keep its width. Sides as seen from the junction: right of the leg 1, left -1.
    /// </summary>
    static float RunsOn(RoadNode n, in Leg l, int side)
    {
        if (n.Shape != JunctionShape.Merge || !l.E.T.TakesMergeLane || Extra(l, side, 0) > 0.1f) return 0; var d = l.Dir(0); bool ramp = false; float w = 0; foreach (var o in n.Legs)
        {
            if (o.E == l.E) continue; float dot = o.Dir(0).Dot(d); if (Branch(n, o.E)) { float s = Math.Min(30, o.E.Length * 0.5f); ramp |= dot > 0.6f && (o.At(s) - n.P).Dot(l.Right(0)) * side > 0; } else if (dot < -0.93f && o.E.T == l.E.T) w = Math.Max(w, Extra(o, -side, 0));
        }
        return ramp ? w : 0;
    }
    /// <summary>Whether one street turns a corner here and everything else that meets it is a ramp.</summary>
    static bool Turns(RoadNode n, out int a, out int b)
    {
        a = b = -1; if (n.Shape != JunctionShape.Merge || n.Legs.Length < 3) return false; for (int i = 0; i < n.Legs.Length; i++) { var t = n.Legs[i].E.T; if (t.Merges) continue; if (t.Fast || t.OneWay || !t.HasWalk || b >= 0) return false; if (a < 0) a = i; else b = i; }
        return b >= 0 && n.Legs[a].Dir(0).Dot(n.Legs[b].Dir(0)) > -0.93f;
    }
    /// <summary>The outside of such a bend: along the edge of whatever reaches further out, and in a round turn past the middle.</summary>
    static void Around(RoadNode n, int i, int ma, int mb, List<(Vector2, float)> kerb, List<(Vector2, float)> outer, bool far)
    {
        var L = n.Legs; int k = L.Length, a = i, b = (i + 1) % k; while (a != ma && a != mb) a = (a + k - 1) % k; while (b != ma && b != mb) b = (b + 1) % k; var from = L[a]; var to = L[b];
        void Side(in Leg l, in Leg street, int sd)
        {
            float back = l.Cut, sa = street.E.T.Asphalt, sh = street.E.T.Half, step = far ? 8 : 2.5f; if (l.E != street.E)
            {
                for (float s = l.Cut; s > 0; s -= step) { var p = l.Off(s, sd * l.E.T.Asphalt); float at = street.E.C.Closest(p, out _), lat = street.E.C.Lateral(p, out _) * (street.AtStart ? 1 : -1) * sd; back = Math.Min(street.Cut, street.AtStart ? at : street.E.Length - at); if (lat < sa + 0.05f) break; kerb.Add((p, l.Y(s))); outer.Add((l.Off(s, sd * l.E.T.Half), l.Y(s))); }
            }
            for (float s = back; s > 0.2f; s -= step) { kerb.Add((street.Off(s, sd * sa), street.Y(s))); outer.Add((street.Off(s, sd * sh), street.Y(s))); }
        }
        Side(L[i], from, 1); var r0 = from.Right(0); var r1 = -to.Right(0); float a0 = MathF.Atan2(r0.Y, r0.X), sw = Mathf.PosMod(MathF.Atan2(r1.Y, r1.X) - a0, MathF.Tau); if (sw > MathF.PI) sw = 0; int N = far ? 4 : 12; for (int q = 0; q <= N; q++) { float t = q / (float)N; var u = Curve2.Unit(a0 + sw * t); kerb.Add((n.P + u * Mathf.Lerp(from.E.T.Asphalt, to.E.T.Asphalt, t), n.Y)); outer.Add((n.P + u * Mathf.Lerp(from.E.T.Half, to.E.T.Half, t), n.Y)); }
        int c0 = kerb.Count; Side(L[(i + 1) % k], to, -1); kerb.Reverse(c0, kerb.Count - c0); outer.Reverse(c0, outer.Count - c0);
    }
    /// <summary>Kerb line and property line around the corner from leg i (its right side) to leg j (its left side).</summary>
    static void Corner(RoadNode n, in Leg li, in Leg lj, List<(Vector2, float)> kerb, List<(Vector2, float)> outer, bool far, out bool square)
    {
        float xi = Extra(li, 1, li.Cut), xj = Extra(lj, -1, lj.Cut), ai = li.E.T.Asphalt + xi, aj = lj.E.T.Asphalt + xj, hi = li.E.T.Half + xi, hj = lj.E.T.Half + xj;
        float yi = li.Y(li.Cut), yj = lj.Y(lj.Cut); square = false;
        if (li.HasFillet)
        {
            Follow(li, li.Cut, li.FilletSi, ai, hi, kerb, outer);
            var ti = li.Off(li.FilletSi, ai); var tj = lj.Off(lj.E == li.E && lj.AtStart == li.AtStart ? li.FilletSi : li.FilletSj, -aj);
            float r = li.Radius; var c = li.Fillet;
            float a0 = MathF.Atan2(ti.Y - c.Y, ti.X - c.X), a1 = MathF.Atan2(tj.Y - c.Y, tj.X - c.X), sw = Mathf.Wrap(a1 - a0, -MathF.PI, MathF.PI);
            RoadNetwork.SolveCorner(li, lj, hi, hj, out float osi, out float osj, out var po);
            int N = far ? 4 : 9; float y0 = li.Y(li.FilletSi), y1 = lj.Y(li.FilletSj);
            var oi = li.Off(li.FilletSi, hi); var oj = lj.Off(li.FilletSj, -hj);
            for (int q = 0; q <= N; q++)
            {
                float f = q / (float)N, y = Mathf.Lerp(y0, y1, f);
                kerb.Add((c + Curve2.Unit(a0 + sw * f) * r, y));
                // The property line runs square into the corner so lots meet it exactly.
                outer.Add((f <= 0.5f ? oi.Lerp(po, f * 2) : po.Lerp(oj, f * 2 - 1), y));
            }
            FollowOut(lj, li.FilletSj, lj.Cut, aj, hj, kerb, outer);
            square = true; return;
        }
        if (RoadNetwork.Nose(n, li, lj)) { hi = ai + Math.Min(li.E.T.WalkW, Share(li.E, lj.E, li.AtStart ? li.Cut : li.E.Length - li.Cut, li.AtStart ? 1 : -1)); hj = aj + Math.Min(lj.E.T.WalkW, Share(lj.E, li.E, lj.AtStart ? lj.Cut : lj.E.Length - lj.Cut, lj.AtStart ? -1 : 1)); }
        else if (li.Gap < 2.85f && n.Shape == JunctionShape.Merge && !li.Blunt)
        {
            Follow(li, li.Cut, li.FilletSi > 0 ? li.FilletSi : li.Cut, ai, ai + 0.7f, kerb, outer);
            int c0 = kerb.Count; Follow(lj, lj.Cut, li.FilletSj > 0 ? li.FilletSj : lj.Cut, -aj, -aj - 0.7f, kerb, outer);
            kerb.Reverse(c0, kerb.Count - c0); outer.Reverse(c0, outer.Count - c0);
            return;
        }
        if (n.Shape == JunctionShape.Merge && !li.E.T.HasWalk && !lj.E.T.HasWalk && (Branch(n, li.E) && (xj > 0.1f || Beside(n, li)) || Branch(n, lj.E) && (xi > 0.1f || Beside(n, lj))))
        {
            // A merge lane and the ramp it belongs to: along the edge of whichever reaches further out.
            bool first = Branch(n, li.E); var r = first ? li : lj; var m = first ? lj : li; int sd = first ? 1 : -1; float ra = r.E.T.Asphalt, rh = r.E.T.Half, ma = first ? aj : ai, mh = first ? hj : hi; int c0 = kerb.Count, c = Math.Max(2, (int)(r.Cut / (far ? 6f : 2f))); float edge = 0;
            for (int q = 0; q <= c; q++)
            {
                float s = r.Cut * (1 - q / (float)c); var p = r.Off(s, sd * ra); float y = r.Y(s); var o = r.Off(s, sd * (rh + (mh - ma - rh + ra) * (1 - Mathf.SmoothStep(0, Math.Min(r.Cut, 20), s)))); foreach (var l in n.Legs)
                {
                    if (!l.E.T.TakesMergeLane || l.E == m.E) continue; float at = l.E.C.Closest(p, out _), lat = l.E.C.Lateral(p, out _) * (l.AtStart ? 1 : -1) * sd, w = l.E.T.Asphalt + RunsOn(n, l, sd); if (w < ma - 0.05f || lat >= w) continue; float back = l.AtStart ? at : l.E.Length - at; p = l.Off(back, sd * w); o = l.Off(back, sd * (w + l.E.T.Half - l.E.T.Asphalt)); y = l.Y(back);
                }
                kerb.Add((p, y)); outer.Add((o, y)); edge = y;
            }
            if (m.Cut > 0.05f) { kerb.Add((m.Off(m.Cut, -sd * ma), m.Y(m.Cut))); outer.Add((m.Off(m.Cut, -sd * mh), m.Y(m.Cut))); }
            if (!first) { kerb.Reverse(c0, kerb.Count - c0); outer.Reverse(c0, outer.Count - c0); } return;
        }
        var p0 = li.Off(li.Cut, ai); var p3 = lj.Off(lj.Cut, -aj); var q0 = li.Off(li.Cut, hi); var q3 = lj.Off(lj.Cut, -hj);
        var d0 = -li.Dir(li.Cut); var d3 = -lj.Dir(lj.Cut);
        int M = far ? 4 : 12; float hk = p0.DistanceTo(p3) * 0.38f, hq = q0.DistanceTo(q3) * 0.38f;
        for (int q = 0; q <= M; q++)
        {
            float f = q / (float)M, y = Mathf.Lerp(yi, yj, f);
            kerb.Add((Bez(p0, p0 + d0 * hk, p3 + d3 * hk, p3, f), y)); outer.Add((Bez(q0, q0 + d0 * hq, q3 + d3 * hq, q3, f), y));
        }
        if (n.Shape == JunctionShape.Merge && !li.E.T.HasWalk && !lj.E.T.HasWalk) for (int q = 1; q <= M + 1; q++)
        {
            // Past a ramp the wall follows the rise and fall of the highway, and stands beside it where the ramp is still on top of it.
            var p = Aside(n, kerb[^q].Item1, 0); var o = Aside(n, outer[^q].Item1, 1); float y = kerb[^q].Item2, best = 1e9f; foreach (var l in n.Legs) { float s = l.E.C.Closest(p, out float d); d -= l.E.T.Asphalt; if (d < best - 0.05f) { best = d; y = l.E.HeightAt(s); } } kerb[^q] = (p, y); outer[^q] = (o, y);
        }
    }
    /// <summary>Whether a ramp begins on the outer lane of its highway and not in the middle of it.</summary>
    static bool Beside(RoadNode n, in Leg r) => r.At(0).DistanceTo(n.P) > 1;
    /// <summary>Where a ramp is still on top of the highway it joins, the wall stands beside the highway and not on it.</summary>
    static Vector2 Aside(RoadNode n, Vector2 p, float wall)
    {
        foreach (var l in n.Legs) { if (!l.E.T.Fast) continue; float s = l.E.C.Closest(p, out float d), w = Mathf.Lerp(l.E.T.Asphalt, l.E.T.Half, wall) + Wide(l.E, p, s) - l.E.T.Asphalt; if (d < w - 0.01f && (l.AtStart ? s < l.E.Length - 0.02f : s > 0.02f)) { float to = l.AtStart ? l.Cut : l.E.Length - l.Cut; p = l.E.C.Offset(MathF.Abs(s - to) < 1.5f ? to : s, l.E.C.Lateral(p, out _) < 0 ? -w : w); } }
        return p;
    }

    static Vector2 Bez(Vector2 a, Vector2 b, Vector2 c, Vector2 d, float t) { float u = 1 - t; return a * (u * u * u) + b * (3 * u * u * t) + c * (3 * u * t * t) + d * (t * t * t); }

    static void Follow(in Leg l, float from, float to, float kerbOff, float outOff, List<(Vector2, float)> kerb, List<(Vector2, float)> outer)
    {
        if (from - to < 0.05f) return;
        int c = Math.Max(1, (int)((from - to) / 4f));
        for (int i = 0; i < c; i++) { float s = Mathf.Lerp(from, to, i / (float)c); kerb.Add((l.Off(s, kerbOff), l.Y(s))); outer.Add((l.Off(s, outOff), l.Y(s))); }
    }
    static void FollowOut(in Leg l, float from, float to, float a, float h, List<(Vector2, float)> kerb, List<(Vector2, float)> outer)
    {
        if (to - from < 0.05f) return;
        int c = Math.Max(1, (int)((to - from) / 4f));
        for (int i = 1; i <= c; i++) { float s = Mathf.Lerp(from, to, i / (float)c); kerb.Add((l.Off(s, -a), l.Y(s))); outer.Add((l.Off(s, -h), l.Y(s))); }
    }

    /// <summary>The arc a two-road corner is swept along, going from leg 0 inwards to leg 1 outwards.</summary>
    public static Curve2 BendArc(RoadNode n, out Leg from, out Leg to)
    {
        bool swap = n.Legs[0].E.T.OneWay ? !n.Legs[0].CanArrive : n.Legs[0].AtStart && !n.Legs[1].AtStart;
        from = n.Legs[swap ? 1 : 0]; to = n.Legs[swap ? 0 : 1];
        var p = from.At(from.Cut); var d = -from.Dir(from.Cut); var d2 = to.Dir(to.Cut);
        float th = MathF.Atan2(d.X * d2.Y - d.Y * d2.X, d.Dot(d2)), a = Math.Max(0.02f, MathF.Abs(th));
        var q = to.At(to.Cut);
        // Radius from the chord keeps both ends exact even when the legs differ slightly.
        float r = p.DistanceTo(q) / (2 * MathF.Sin(a / 2));
        return Curve2.ArcFrom(p, d, r, MathF.Sign(th) * a);
    }

    static void Bend(RoadBuf m, RoadNode n)
    {
        var c = BendArc(n, out var from, out var to);
        float y0 = from.Y(from.Cut), y1 = to.Y(to.Cut), len = c.Length;
        Sweep(m, c, from.E.T, 0, len, s => Mathf.Lerp(y0, y1, s / len), null, from.E.Slot, City.RunsOn(from.E, from.AtStart) ? FOnA | FOnB | FBend : from.E.Has(RoadOpt.NoParking) ? FNoPark : 0, 0);
    }

    static void Cap(RoadBuf m, RoadNode n)
    {
        var l = n.Legs[0]; var t = l.E.T; var outD = -l.Dir(0); var r = Curve2.RightOf(l.Dir(0));
        const float F = FJunction; int N = m.Far ? 6 : 14; float bulge = t.HasWalk ? Math.Min(4.2f, t.Asphalt * 0.7f) : 0.4f, y = n.Y;
        int c = m.Add(V(n.P, y), Vector3.Up, 0, 0, SPlain, -1, (float)t.Kind, 99, 99, F); int pa = -1, pk = -1, pt = -1, po = -1;
        for (int i = 0; i <= N; i++)
        {
            float a = MathF.PI * i / N, cs = MathF.Cos(a), sn = MathF.Sin(a);
            var k = r * (t.Asphalt * cs) + outD * (bulge * sn); var o = r * (t.Half * cs) + outD * ((bulge + t.WalkW) * sn);
            var side = V((k - o).Normalized(), 0); float top = t.HasWalk ? KerbH : 0.5f, surf = t.HasWalk ? SWalk : SConcrete;
            int v = m.Add(V(n.P + k, y), Vector3.Up, k.X, k.Y, SPlain, -1, (float)t.Kind, 99, 99, F);
            int k0 = m.Add(V(n.P + k, y), side, 0, 0, SKerb, -1, 0, 99, 99, F); m.Add(V(n.P + k, y + top), side, 0, top, SKerb, -1, 0, 99, 99, F);
            int t0 = m.Add(V(n.P + k, y + top), Vector3.Up, k.X, k.Y, surf, -1, 0, 99, 99, F); m.Add(V(n.P + o, y + top), Vector3.Up, o.X, o.Y, surf, -1, 0, 99, 99, F);
            int s0 = m.Add(V(n.P + o, y + top), -side, 0, 0, SKerb, -1, 0, 99, 99, F); m.Add(V(n.P + o, y - 1.3f), -side, 0, 1.4f, SKerb, -1, 0, 99, 99, F);
            if (i > 0) { m.Tri(c, pa, v); m.Quad(pk, pk + 1, k0 + 1, k0); m.Quad(pt, pt + 1, t0 + 1, t0); m.Quad(po, po + 1, s0 + 1, s0); }
            pa = v; pk = k0; pt = t0; po = s0;
        }
    }
}
