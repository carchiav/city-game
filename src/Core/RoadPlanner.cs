using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>A road the player is about to build: shape, heights, junctions, price and any reason it can't be built.</summary>
public sealed partial class RoadPlan
{
    public List<Curve2> Pieces = new();
    public RoadType Type;
    public float Length, Cost, MaxGrade;
    /// <summary>Metres of road times metres of cut or bank beyond ordinary levelling.</summary>
    public float Earth;
    public float[] Y; public bool[] Bridge;
    public string Error;
    public readonly List<Crossing> Cross = new();
    public int Demolished;
    /// <summary>Existing dead-end roads shortened so the corner can be rounded.</summary>
    public readonly List<(RoadEdge e, float s, bool keepStart)> Trims = new();
    /// <summary>Rounded corners that go back to a real junction because this road starts or ends at their tip.</summary>
    public readonly List<(RoadEdge e, Vector2 tip)> Square = new();
    /// <summary>Level crossings with the other network: where, at what height, and what is crossed.</summary>
    public readonly List<(float s, float y, RoadEdge other, float os)> Level = new();
    /// <summary>The middle of the highway a ramp leaves or joins. The ramp itself begins beside it, on the outer lane.</summary>
    public Vector2? From, To;
    public bool Ok => Error == null; /// <summary>Comes with its own heights, from a layout.</summary>
    public bool Exact;
    /// <summary>The two straight stretches that replace a rounded corner.</summary>
    public static RoadPlan Legs(RoadEdge e, Vector2 tip) { float h = e.HeightAt(e.Length / 2); var l = new RoadPlan { Type = e.T, Length = e.A.P.DistanceTo(tip) + e.B.P.DistanceTo(tip), Y = new[] { h, h }, Bridge = new bool[2] }; l.Pieces.Add(Curve2.Line(e.A.P, tip)); l.Pieces.Add(Curve2.Line(tip, e.B.P)); return l; }

    public struct Crossing { public float S; public RoadEdge E; public float ES; public RoadNode Node; public Vector2 P; public bool Over; }

    public Vector2 At(float s, out Vector2 dir)
    {
        foreach (var p in Pieces)
        {
            if (s <= p.Length) { dir = p.Dir(s); return p.At(s); }
            s -= p.Length;
        }
        var l = Pieces[^1]; dir = l.Dir(l.Length); return l.B;
    }
    public float HeightAt(float s)
    {
        if (Y == null || Y.Length < 2) return 0;
        float f = Math.Clamp(s / Math.Max(Length, 0.01f), 0, 1) * (Y.Length - 1);
        int i = Math.Min((int)f, Y.Length - 2); f -= i;
        return Mathf.Lerp(Y[i], Y[i + 1], f);
    }
    public bool BridgeAt(float s) => Bridge != null && Bridge[Math.Clamp((int)MathF.Round(s / Math.Max(Length, 0.01f) * (Bridge.Length - 1)), 0, Bridge.Length - 1)];
}

public sealed partial class RoadPlanner
{
    readonly RoadNetwork _net; readonly HeightField _hf;
    public bool RoundCorners = true; /* a copied road may be as steep as the one it was copied from: levelled junctions leave short steep bits beside them */ public float Steep;
    /// <summary>The network this one meets at level crossings and bridges: tracks for roads, roads for tracks.</summary>
    public RoadNetwork Other;
    /// <summary>How far below the ground, or the bed of a river, the rails of a subway lie. Where the land dips they may come up to Shallow, and never above Roof: the tunnel needs that much earth over it.</summary>
    public const float Deep = 12, Shallow = 9.5f, Roof = 5.5f; /// <summary>How much lower a tunnel runs where it passes below another one.</summary>
    public const float Under = 6.8f;
    /// <summary>Railways and subways share a network and never meet: one runs on the ground, the other far below it.</summary>
    static bool Meets(RoadType a, RoadType b) => a.IsSubway == b.IsSubway;
    /// <summary>Asks the city which buildings a road would hit: (blocked by a placed building, zoned buildings lost).</summary>
    public Func<RoadPlan, (bool blocked, int lost)> BuildingTest = _ => (false, 0);
    public const float ClearHeight = 4.6f;

    public RoadPlanner(RoadNetwork net, HeightField hf) { _net = net; _hf = hf; }

    static float CornerRadius(RoadType t) => t.Kind switch { RoadKind.Avenue => 40, RoadKind.Highway => 72, RoadKind.Ramp => 40, RoadKind.Path => 10, RoadKind.Promenade => 18, RoadKind.Boulevard => 48, RoadKind.Road4 => 32, RoadKind.HighwayWide => 80, RoadKind.Highway5 => 86, RoadKind.Highway6 => 92, RoadKind.HighwayNarrow => 60, RoadKind.Rail => 140, _ => 24 };

    /// <summary>Where the two streets of a rounded corner would meet if they ran on straight, or null when this is no such corner.</summary>
    public static Vector2? Tip(RoadEdge arc)
    {
        if (!arc.C.IsArc || arc.T.IsPath || arc.T.Fast || arc.AnyBridge || arc.A.Edges.Count != 2 || arc.B.Edges.Count != 2 || arc.C.R > CornerRadius(arc.T) + 1) return null;
        float th = arc.Length / arc.C.R; if (th is < 0.6f or > 2.3f) return null; var da = arc.C.Dir(0); var db = arc.C.Dir(arc.Length);
        foreach (var (n, d) in new[] { (arc.A, da), (arc.B, db) }) { var o = n.Edges[0] == arc ? n.Edges[1] : n.Edges[0]; if (o == arc || o.T != arc.T || o.C.Part(o.A == n ? 0 : o.C.Count() - 1) is var oc && (oc.IsArc || MathF.Abs(oc.Dir(0).Dot(d)) < 0.999f)) return null; }
        return arc.A.P + da * (arc.C.R * MathF.Tan(th / 2));
    }

    /// <summary>Roads that are about to go, and so are never in the way.</summary>
    public HashSet<RoadEdge> Ignore; bool Counts(RoadEdge e) => Ignore == null || !Ignore.Contains(e);
    /// <param name="even">A road that holds its height instead of following the land, and climbs only where it would end in a trench (LevelRoads.cs).</param>
    public RoadPlan Plan(List<Curve2> pieces, RoadType type, float elevStart, float elevEnd, Vector2? from = null, Vector2? to = null, float[] exact = null, LevelLine even = null)
    {
        var plan = new RoadPlan { Type = type, From = from, To = to, Pieces = Chain.Single(pieces), Exact = exact != null };
        plan.Pieces.RemoveAll(p => p.Length < 0.05f);
        if (plan.Pieces.Count == 0) { plan.Error = "Too short"; return plan; }
        if (type.IsSubway) elevStart = elevEnd = 0; else if (RoundCorners && elevStart < 1) { Round(plan, true); Round(plan, false); }
        if (!type.IsPath && !type.Fast && !type.IsSubway && elevStart < 1 && elevEnd < 1) foreach (var p in new[] { plan.Pieces[0].A, plan.Pieces[^1].B }) foreach (var e in _net.EdgesIn(new Rect2(p - Vector2.One * 30, Vector2.One * 60))) if (!e.T.IsSubway && Tip(e) is { } tip && tip.DistanceTo(p) < 1.2f && !plan.Square.Any(q => q.e == e)) plan.Square.Add((e, tip));
        plan.Length = plan.Pieces.Sum(p => p.Length);
        if (plan.Length < 7.9f) plan.Error = "Too short";
        foreach (var p in plan.Pieces)
        {
            if (p.IsArc && p.R < Math.Max(type.Half + 3.9f, type.MinRadius)) plan.Error ??= "Curve is too tight";
            for (int i = 0, n = Math.Max(1, (int)(p.Length / 32)); i <= n; i++) { var q = p.At(p.Length * i / n); if (!W.Inside(q.X, q.Y, -1)) { plan.Error ??= "Outside your land"; break; } }
        }
        float[] ground; _level = 1; _need = _flat = null; if (even != null) LevelProfile(plan, even, out ground); else if (exact != null) ExactProfile(plan, exact, out ground); else if (type.IsSubway) TunnelProfile(plan, out ground); else RawProfile(plan, elevStart, elevEnd, out ground);
        using (City.Lapse("plan crossings")) FindCrossings(plan); if (Other != null) MeetOther(plan); if (type.IsRail) Switches(plan);
        if (even != null) { FitLevel(plan, even, ground); if (plan.Error == null && Steepest(plan) > type.MaxGrade * 1.03f) { plan.Earth = 0; _level = 0.5f; FitLevel(plan, even, ground); } }
        else if (exact != null) FitExact(plan, ground);
        else
        {
            // Junctions are level all across. Where the way up between two of them gets too steep for that, half as much has to do.
            var raw = (float[])plan.Y.Clone(); _level = 1; FitProfile(plan, ground); if (plan.Error == null && Steepest(plan) > type.MaxGrade * 1.03f) { plan.Y = raw; plan.Earth = 0; _level = 0.5f; FitProfile(plan, ground); }
            if (!type.IsSubway) foreach (var c in plan.Cross) if (c.Over && MathF.Abs(plan.HeightAt(c.S) - c.E.HeightAt(c.ES)) < ClearHeight - 0.3f) plan.Error ??= $"Too little room between this and {c.E.Name ?? "the other road"}. Begin the climb further away";
        }
        // A level road does not climb by itself where something is in its way.
        if (even != null) { for (int i = 0; i < plan.Y.Length; i++) if (ground[i] < W.Water - 0.4f && plan.Y[i] < W.Water + 4.2f) plan.Error ??= "Too low over water. Raise it with PgUp"; foreach (var c in plan.Cross) if (c.Over && MathF.Abs(plan.HeightAt(c.S) - c.E.HeightAt(c.ES)) < ClearHeight - 0.3f) plan.Error ??= $"Too little room between this and {c.E.Name ?? "the other road"}. Raise or lower it"; }
        if (OnTop(plan)) plan.Error = "There is a road here already"; CheckOverlap(plan);
        (bool blocked, int lost) hit; using (City.Lapse("plan buildings")) hit = BuildingTest(plan); var (blocked, lost) = hit;
        plan.Demolished = lost;
        if (blocked) plan.Error ??= "A placed building is in the way";

        float ds = plan.Length / (plan.Y.Length - 1);
        for (int i = 0; i < plan.Y.Length; i++)
        {
            float w = i == 0 || i == plan.Y.Length - 1 ? 0.5f : 1;
            plan.Cost += w * ds * type.CostPerM * (plan.Bridge[i] ? 9f : 1f);
            if (i > 0) plan.MaxGrade = Math.Max(plan.MaxGrade, MathF.Abs(plan.Y[i] - plan.Y[i - 1]) / ds);
        }
        plan.Cost += plan.Earth * type.CostPerM * 0.07f; // digging and banking
        foreach (var (e, tip) in plan.Square) plan.Cost += (e.A.P.DistanceTo(tip) + e.B.P.DistanceTo(tip)) * e.T.CostPerM * 0.5f;
        if (plan.MaxGrade > Math.Max(type.MaxGrade * 1.03f, exact != null ? Steep : 0)) plan.Error ??= even != null ? "Too steep between these two heights. Make it longer, or change the height with PgUp and PgDn" : "Too steep";
        return plan;
    }

    static float Steepest(RoadPlan plan) { float ds = plan.Length / (plan.Y.Length - 1), most = 0; for (int i = 1; i < plan.Y.Length; i++) most = Math.Max(most, MathF.Abs(plan.Y[i] - plan.Y[i - 1]) / ds); return most; }
    float _level = 1;

    /// <summary>Replaces a sharp corner with an existing dead end by a proper arc.</summary>
    void Round(RoadPlan plan, bool atStart)
    {
        var piece = atStart ? plan.Pieces[0] : plan.Pieces[^1];
        if (piece.IsArc) return;
        var p = atStart ? piece.A : piece.B;
        var n = _net.NearestNode(p, 1f, x => x.Edges.Count == 1);
        if (n == null) return;
        var e = n.Edges[0];
        var last = e.C.Part(e.B == n ? e.C.Count() - 1 : 0); if (e.T != plan.Type || last.IsArc || e.AnyBridge) return;
        if (e.T.OneWay && (atStart ? e.B != n : e.A != n)) return;
        var inDir = e.B == n ? e.C.Dir(e.Length) : -e.C.Dir(0);
        var outDir = atStart ? piece.Dir(0) : -piece.Dir(piece.Length);
        float dot = inDir.Dot(outDir), cross = inDir.X * outDir.Y - inDir.Y * outDir.X;
        float th = MathF.Atan2(MathF.Abs(cross), dot);
        if (th < 0.2f || th > 2.45f) return;
        float k = MathF.Tan(th / 2);
        float t = Math.Min(CornerRadius(plan.Type) * k, Math.Min(last.Length - (e.C.Links == null ? 8f : 0.5f), piece.Length - 0.5f));
        float r = t / k;
        if (r < Math.Max(plan.Type.Half + 4f, plan.Type.MinRadius)) return;
        var start = n.P - inDir * t;
        var arc = Curve2.ArcFrom(start, inDir, r, MathF.Sign(cross) * th);
        var rest = Curve2.Line(n.P + outDir * t, atStart ? piece.B : piece.A);
        plan.Pieces.RemoveAt(atStart ? 0 : plan.Pieces.Count - 1);
        if (atStart)
        {
            if (rest.Length > 0.3f) plan.Pieces.Insert(0, rest);
            plan.Pieces.Insert(0, arc);
        }
        else
        {
            if (rest.Length > 0.3f) plan.Pieces.Add(rest.Reversed());
            plan.Pieces.Add(arc.Reversed());
        }
        bool endsHere = e.B == n;
        plan.Trims.Add((e, endsHere ? e.Length - t : t, endsHere));
    }

    // ------------------------------------------------------------ heights

    float GroundAcross(Vector2 p, Vector2 right, float half)
    {
        float a = _hf.Sample(p.X, p.Y), b = _hf.Sample(p.X + right.X * half, p.Y + right.Y * half), c = _hf.Sample(p.X - right.X * half, p.Y - right.Y * half);
        return (a * 2 + b + c) * 0.25f;
    }

    void RawProfile(RoadPlan plan, float e0, float e1, out float[] ground)
    {
        int n = RoadNetwork.ProfileCount(plan.Length); float ds = plan.Length / (n - 1);
        ground = new float[n]; var y = new float[n]; var lb = new float[n];
        for (int i = 0; i < n; i++)
        {
            float s = ds * i; var p = plan.At(s, out var d);
            float g = GroundAcross(p, Curve2.RightOf(d), plan.Type.Half * 0.7f);
            ground[i] = g; y[i] = Math.Max(g, W.Water) + Mathf.Lerp(e0, e1, plan.Length > 0 ? s / plan.Length : 0);
            lb[i] = g < W.Water - 0.4f ? W.Water + 5.2f : W.Water + 1.1f;
        }
        // Over a river the line aims from the top of one bank to the top of the other. Aiming at the water makes it dive, and swing up over the level ground on both sides.
        for (int i = 0; i < n; i++)
        {
            if (ground[i] >= W.Water - 0.4f) continue; int a = i; while (i + 1 < n && ground[i + 1] < W.Water - 0.4f) i++; if (a == 0 || i == n - 1 || (i - a) * ds > 400) continue; int l = a - 1, r = i + 1; float Top(int j, int from) => y[j] - 0.12f * ds * Math.Abs(j - from);
            for (int k = 1; k * ds <= 60; k++) { if (a - k >= 0 && Top(a - k, a) > Top(l, a)) l = a - k; if (i + k < n && Top(i + k, i) > Top(r, i)) r = i + k; } for (int j = l + 1; j < r; j++) y[j] = Math.Max(y[j], Mathf.Lerp(y[l], y[r], (j - l) / (float)(r - l)));
        }
        y = Grade(y, null, ds, plan.Type);
        // Span narrow valleys at the height of their shoulders instead of diving into them.
        int reach = (int)(150f / ds); var span = (float[])y.Clone();
        for (int i = 0; i < n; i++)
        {
            float hl = -1e9f, hr = -1e9f;
            for (int k = 1; k <= reach; k++) { if (i - k >= 0) hl = Math.Max(hl, y[i - k] - k * ds * 0.012f); if (i + k < n) hr = Math.Max(hr, y[i + k] - k * ds * 0.012f); }
            float fill = Math.Min(hl, hr), deep = fill - y[i];
            if (deep > 0) span[i] = Mathf.Lerp(y[i], fill, Mathf.SmoothStep(2.5f, 6f, deep));
        }
        y = span;
        float g1 = plan.Type.MaxGrade * 0.7f * ds;
        for (int i = 1; i < n; i++) lb[i] = Math.Max(lb[i], lb[i - 1] - g1);
        for (int i = n - 2; i >= 0; i--) lb[i] = Math.Max(lb[i], lb[i + 1] - g1);
        for (int i = 0; i < n; i++) y[i] = Math.Max(y[i], lb[i]);
        plan.Y = y; plan.Bridge = new bool[n]; _lb = lb; FindHops(plan);
    }
    /// <summary>Heights that come with the road, from a layout: kept as they are, up to where it meets what lies there already.</summary>
    void ExactProfile(RoadPlan plan, float[] exact, out float[] ground)
    {
        int n = RoadNetwork.ProfileCount(plan.Length); float ds = plan.Length / (n - 1); ground = new float[n]; var y = new float[n]; _lb = new float[n];
        for (int i = 0; i < n; i++) { var p = plan.At(ds * i, out var d); ground[i] = GroundAcross(p, Curve2.RightOf(d), plan.Type.Half * 0.7f); float f = i / (float)(n - 1) * (exact.Length - 1); int k = Math.Min((int)f, exact.Length - 2); _lb[i] = W.Water + 1.1f; y[i] = Math.Max(_lb[i], Mathf.Lerp(exact[k], exact[k + 1], f - k)); }
        plan.Y = y; plan.Bridge = new bool[n];
    }
    void FitExact(RoadPlan plan, float[] ground)
    {
        int n = plan.Y.Length; float ds = plan.Length / (n - 1); var y = plan.Y; var pin = new List<(float s, float d)>(); foreach (var c in plan.Cross) if (!c.Over) pin.Add((c.S, (c.Node?.Y ?? c.E.HeightAt(c.ES)) - plan.HeightAt(c.S))); foreach (var l in plan.Level) pin.Add((l.s, l.y - plan.HeightAt(l.s))); pin.Sort((a, b) => a.s.CompareTo(b.s));
        if (pin.Count > 0) for (int i = 0; i < n; i++)
        {
            float s = i * ds, d; int k = pin.FindIndex(p => p.s >= s); if (k == 0) d = pin[0].d * (1 - Mathf.SmoothStep(0, 120, pin[0].s - s)); else if (k < 0) d = pin[^1].d * (1 - Mathf.SmoothStep(0, 120, s - pin[^1].s)); else d = Mathf.Lerp(pin[k - 1].d, pin[k].d, Mathf.SmoothStep(0, 1, (s - pin[k - 1].s) / Math.Max(0.1f, pin[k].s - pin[k - 1].s))); y[i] += d;
        }
        // Streets of a town stand on filled ground over a dip, so there can be houses along them. Only over water or another road they are bridges.
        float High(float s) => plan.Type.Zonable && !plan.Cross.Any(c => c.Over && MathF.Abs(c.S - s) < 60) ? 9 : 3.4f;
        for (int i = 0; i < n; i++) plan.Bridge[i] = y[i] - ground[i] > High(i * ds) || ground[i] < W.Water - 0.4f; for (int i = 1; i < n - 1; i++) if (plan.Bridge[i - 1] && plan.Bridge[i + 1]) plan.Bridge[i] = true;
        for (int i = 0; i < n; i++) { float dig = Math.Max(ground[i], W.Water) - y[i]; if (dig > 22) plan.Error ??= plan.Exact ? "The land is too steep here" : "The cut would be too deep. Raise the road or go around the hill"; if (!plan.Bridge[i]) plan.Earth += ds * Math.Max(0, MathF.Abs(dig) - 1.5f); }
    }
    float[] _lb, _ub;

    /// <summary>A tunnel keeps its depth under whatever lies above it: hills, streets, or the bed of a river. Heights here are the lowest ground over the whole width of it.</summary>
    void TunnelProfile(RoadPlan plan, out float[] ground)
    {
        int n = RoadNetwork.ProfileCount(plan.Length); float ds = plan.Length / (n - 1), g = plan.Type.MaxGrade * 0.7f * ds; ground = new float[n]; var y = new float[n]; var ub = new float[n];
        for (int i = 0; i < n; i++) { ground[i] = Lowest(plan.At(ds * i, out var d), d); y[i] = ground[i] - Deep; ub[i] = ground[i] - Shallow; }
        // Another tunnel across the way: this one passes below it, unless it is well above already.
        float s0 = 0; var hits = new List<(float sa, float sb)>(); foreach (var c in plan.Pieces)
        {
            foreach (var e in _net.EdgesIn(c.Bounds(2)))
            {
                if (!e.T.IsSubway) continue; hits.Clear(); Curve2.Intersect(c, e.C, hits); foreach (var (sa, sb) in hits) { float s = s0 + sa, h = e.HeightAt(sb), along = MathF.Abs(c.Dir(sa).Dot(e.C.Dir(sb))); if (s < 30 || s > plan.Length - 30 || along > 0.92f || y[Math.Clamp((int)(s / ds), 0, n - 1)] > h + Under) continue; float reach = (plan.Type.Half + e.T.Half + 1) / MathF.Sqrt(1 - along * along); for (int i = 0; i < n; i++) if (MathF.Abs(ds * i - s) <= reach + ds) ub[i] = Math.Min(ub[i], h - Under); }
            }
            s0 += c.Length;
        }
        for (int i = 1; i < n; i++) ub[i] = Math.Min(ub[i], ub[i - 1] + g);
        for (int i = n - 2; i >= 0; i--) ub[i] = Math.Min(ub[i], ub[i + 1] + g);
        y = Grade(y, null, ds, plan.Type); for (int i = 0; i < n; i++) y[i] = Math.Min(y[i], ub[i]);
        plan.Y = y; plan.Bridge = new bool[n]; _ub = ub;
    }
    /// <summary>The lowest ground above a short stretch of tunnel. Under water it is the bed that counts.</summary>
    public float Lowest(Vector2 p, Vector2 dir) { var r = Curve2.RightOf(dir); float m = 1e9f; for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++) { var q = p + r * (a * 5) + dir * (b * 3); m = Math.Min(m, _hf.Sample(q.X, q.Y)); } return m; }
    /// <summary>How high the rails of a subway platform may lie: level all along, under a street that may well be on a slope.</summary>
    public float PlatformY(Curve2 c, float street) { float y = street - Deep; for (float s = 0; s <= c.Length; s += 6) y = Math.Min(y, Lowest(c.At(s), c.Dir(s)) - Shallow); return y; }

    /// <summary>
    /// Finds the height line an engineer would draw: as close to the ground as it can be without following waves shorter
    /// than about half a kilometre. Minimises (y - ground)^2 + k (change of slope)^2, passing through the pinned points.
    /// Where that would need a deep cut or a high bank, it is allowed to follow the land more closely.
    /// </summary>
    static float[] Grade(float[] want, Dictionary<int, float> pin, float ds, RoadType t, float bend = 0)
    {
        int n = want.Length; if (n < 3) return want; float wave = bend > 0 ? bend : t.IsSubway ? 420 : t.Fast || t.IsRail ? 1100 : t.IsPath ? 160 : t.Kind == RoadKind.Avenue ? 720 : 520, k = MathF.Pow(wave / (MathF.Tau * ds), 4), room = t.IsSubway ? 2.5f : t.Fast || t.IsRail ? 7 : t.IsPath ? 1.2f : 4.5f; var w = new double[n]; Array.Fill(w, 1.0); var y = want;
        for (int pass = 0; pass < 6; pass++)
        {
            // Five diagonals, solved directly.
            var a0 = new double[n]; var a1 = new double[n]; var a2 = new double[n]; var r = new double[n];
            for (int i = 0; i < n; i++) { bool p = pin != null && pin.ContainsKey(i); double wi = p ? 1e7 : w[i]; a0[i] = wi; r[i] = wi * (p ? pin[i] : want[i]); }
            for (int i = 1; i < n - 1; i++) { a0[i - 1] += k; a0[i] += 4 * k; a0[i + 1] += k; a1[i - 1] -= 2 * k; a1[i] -= 2 * k; a2[i - 1] += k; }
            for (int i = 0; i < n; i++)
            {
                if (i + 1 < n) { double m = a1[i] / a0[i]; a0[i + 1] -= m * a1[i]; if (i + 2 < n) a1[i + 1] -= m * a2[i]; r[i + 1] -= m * r[i]; }
                if (i + 2 < n) { double m = a2[i] / a0[i]; a0[i + 2] -= m * a2[i]; r[i + 2] -= m * r[i]; }
            }
            var o = new float[n]; for (int i = n - 1; i >= 0; i--) { double v = r[i]; if (i + 1 < n) v -= a1[i] * o[i + 1]; if (i + 2 < n) v -= a2[i] * o[i + 2]; o[i] = (float)(v / a0[i]); }
            y = o; bool deep = false; for (int i = 0; i < n; i++) { float d = MathF.Abs(y[i] - want[i]); if (d > room) { w[i] *= 1 + 3 * Math.Min(4, d / room); deep = true; } } if (!deep) break;
        }
        return y;
    }

    /// <summary>Whether a road slips on to a highway here (or off it) and has to keep its height: any ramp, and two lanes that end beside a one-way highway that runs on (TwinLane). Two highways that only follow each other do not.</summary>
    bool Slips(RoadPlan plan, in RoadPlan.Crossing c)
    {
        if (plan.Type.Kind == RoadKind.Ramp) return true; bool from = c.S < 1; if (!plan.Type.Merges || c.Over || !from && c.S < plan.Length - 1 || from && Parting.Old) return false; plan.At(from ? 0 : plan.Length, out var go); bool Main(RoadEdge e) => e.T.TakesMergeLane && e.T.OneWay && Counts(e);
        if (c.Node == null) return c.E != null && Main(c.E) && c.E.C.Dir(c.ES).Dot(go) > 0.6f; bool comes = false, goes = false; foreach (var e in c.Node.Edges) { if (!Main(e)) continue; comes |= e.B == c.Node && e.C.Dir(e.Length).Dot(go) > 0.6f; goes |= e.A == c.Node && e.C.Dir(0).Dot(go) > 0.6f; } return comes && goes;
    }
    /// <summary>A ramp stays level with the highway it joins or leaves for as long as the two lie side by side, and so do two lanes that join one. Else their walls and decks would stand in each other.</summary>
    void Beside(RoadPlan plan, Dictionary<int, float> pin, float ds, int n)
    {
        foreach (var c in plan.Cross)
        {
            bool start = c.S < 1; if (c.Over || !start && c.S < plan.Length - 1 || !Slips(plan, c)) continue; float h = c.Node?.Y ?? c.E.HeightAt(c.ES); var near = _net.EdgesIn(new Rect2(c.P - Vector2.One * 170, Vector2.One * 340)).Where(e => e.T.Kind != RoadKind.Ramp && Counts(e) /* not the old way of the road that is drawn anew */ && !e.T.IsPath && !e.T.IsRail && (e.T.Fast || e == c.E || c.Node != null && (e.A == c.Node || e.B == c.Node))).ToList();
            for (int k = 1; k * ds < Math.Min(170, plan.Length * 0.6f); k++)
            {
                int i = start ? k : n - 1 - k; var p = plan.At(i * ds, out _); float best = 1e9f, y = h; foreach (var e in near) { float q = e.C.Closest(p, out float d), at = e.HeightAt(q); d -= e.T.Asphalt + plan.Type.Asphalt; if (d < best && MathF.Abs(at - h) < 1.5f) { best = d; y = at; } }
                if (best > 1.5f) break; pin.TryAdd(i, y); h = y;
            }
        }
    }

    void FitProfile(RoadPlan plan, float[] ground, bool beside = true)
    {
        var raw = (float[])plan.Y.Clone(); int n = plan.Y.Length; float ds = plan.Length / (n - 1), g = plan.Type.MaxGrade;
        var y = plan.Y; var isFixed = new bool[n];
        var fix = new List<(float s, float delta)>();
        foreach (var c in plan.Cross)
        {
            if (c.Over) continue;
            float want = c.Node?.Y ?? c.E.HeightAt(c.ES);
            fix.Add((c.S, want - plan.HeightAt(c.S)));
        }
        foreach (var l in plan.Level) fix.Add((l.s, l.y - plan.HeightAt(l.s)));
        if (fix.Count > 0)
        {
            // One smooth line through every road it meets, instead of a bump at each of them.
            var pin = new Dictionary<int, float>(); foreach (var c in plan.Cross) if (!c.Over) pin[Math.Clamp((int)MathF.Round(c.S / ds), 0, n - 1)] = c.Node?.Y ?? c.E.HeightAt(c.ES); foreach (var l in plan.Level) pin.TryAdd(Math.Clamp((int)MathF.Round(l.s / ds), 0, n - 1), l.y);
            if (!plan.Type.IsPath && !plan.Type.Fast && !plan.Type.IsRail && !plan.Type.IsSubway) foreach (var c in plan.Cross) if (!c.Over && TakenBy(plan, c) is > 0 and var wide) for (int i = 0; i < n; i++) if (MathF.Abs(i * ds - c.S) <= (wide + 1.5f) * _level) pin.TryAdd(i, c.Node?.Y ?? c.E.HeightAt(c.ES));
            if (beside) Beside(plan, pin, ds, n);
            y = plan.Y = Grade(_flat ?? y, pin, ds, plan.Type); foreach (var (i, h) in pin) { y[i] = h; isFixed[i] = true; } Rise(plan, y, isFixed);
            for (int i = 0; i < n; i++) if (!isFixed[i]) y[i] = plan.Type.IsSubway ? Math.Min(y[i], _ub[i]) : Math.Max(y[i], _lb[i]);
        }
        float lim = g * 0.97f * ds;
        // The steepest allowed line that stays closest to the land: halfway between cutting every hill and filling every dip.
        // Exact in one go, however long the road is, and it never moves the points where it meets other roads.
        for (int i = 0; i < n; i++) if (isFixed[i])
        {
            float h = y[i]; for (int j = i + 1; j < n && !isFixed[j]; j++) y[j] = Math.Clamp(y[j], h - lim * (j - i), h + lim * (j - i));
            for (int j = i - 1; j >= 0 && !isFixed[j]; j--) y[j] = Math.Clamp(y[j], h - lim * (i - j), h + lim * (i - j));
        }
        var up = (float[])y.Clone(); var down = (float[])y.Clone();
        for (int i = 1; i < n; i++) { up[i] = Math.Max(up[i], up[i - 1] - lim); down[i] = Math.Min(down[i], down[i - 1] + lim); }
        for (int i = n - 2; i >= 0; i--) { up[i] = Math.Max(up[i], up[i + 1] - lim); down[i] = Math.Min(down[i], down[i + 1] + lim); }
        for (int i = 0; i < n; i++) if (!isFixed[i]) y[i] = plan.Type.IsSubway ? down[i] : (up[i] + down[i]) * 0.5f; // a tunnel never cuts through the surface, so it takes the lower way
        // Round off the points where the slope changes.
        for (int pass = 0; pass < 6; pass++)
            for (int i = 1; i < n - 1; i++) if (!isFixed[i]) { float mid = y[i] * 0.5f + (y[i - 1] + y[i + 1]) * 0.25f; y[i] = plan.Type.IsSubway ? Math.Min(mid, Math.Max(_ub[i], y[i])) : Math.Max(mid, _lb[i]); }
        // Make the exact ends match the nodes they join.
        foreach (var c in plan.Cross)
        {
            if (c.Over) continue; float want = c.Node?.Y ?? c.E.HeightAt(c.ES);
            if (c.S < 0.6f) y[0] = want; else if (c.S > plan.Length - 0.6f) y[n - 1] = want;
        }
        if (beside && plan.Cross.Any(c => Slips(plan, c))) for (int i = 1; i < n; i++) if (MathF.Abs(plan.Y[i] - plan.Y[i - 1]) > g * 1.02f * ds) { plan.Y = raw; FitProfile(plan, ground, false); return; } // no room for that: down or up right away
        if (plan.Type.IsSubway) { for (int i = 1; i < n - 1; i++) if (ground[i] - y[i] < Roof) plan.Error ??= "Too steep"; foreach (var c in plan.Cross) if (c.Over && MathF.Abs(plan.HeightAt(c.S) - c.E.HeightAt(c.ES)) < Under - 0.6f) plan.Error ??= "Too short to get below the other tunnel"; return; } // no bridges, no cuts, one price all the way
        for (int i = 0; i < n; i++) plan.Bridge[i] = y[i] - ground[i] > 3.4f || ground[i] < W.Water - 0.4f;
        for (int i = 1; i < n - 1; i++) if (plan.Bridge[i - 1] && plan.Bridge[i + 1]) plan.Bridge[i] = true;
        for (int i = 0; i < n; i++)
        {
            if (y[i] < _lb[i] - 1.2f && ground[i] < W.Water - 0.4f) plan.Error ??= "Too low over water";
            float dig = Math.Max(ground[i], W.Water) - y[i]; if (dig > 22) plan.Error ??= "The cut would be too deep, go around the hill"; if (!plan.Bridge[i]) plan.Earth += ds * Math.Max(0, MathF.Abs(dig) - 1.5f);
        }
    }

    // ------------------------------------------------------------ junctions with existing roads

    bool Trimmed(RoadPlan plan, RoadEdge e, float s)
    {
        foreach (var q in plan.Square) if (q.e == e) return true;
        foreach (var (te, ts, keepStart) in plan.Trims) if (te == e && (keepStart ? s > ts + 0.4f : s < ts - 0.4f)) return true;
        return false;
    }

    void FindCrossings(RoadPlan plan)
    {
        var found = new List<RoadPlan.Crossing>(); var hits = new List<(float sa, float sb)>();
        float s0 = 0; bool wide = !plan.Exact && !plan.Type.IsPath && !plan.Type.IsRamp && !plan.Type.IsRail && !plan.Type.IsSubway;
        for (int k = 0; k < plan.Pieces.Count; k++)
        {
            var c = plan.Pieces[k];
            foreach (var e in _net.EdgesIn(c.Bounds(2)))
            {
                if (!Meets(e.T, plan.Type) || !Counts(e)) continue; hits.Clear(); Curve2.Intersect(c, e.C, hits);
                foreach (var (sa, sb) in hits)
                {
                    if (Trimmed(plan, e, sb)) continue;
                    float dy = plan.HeightAt(s0 + sa) - e.HeightAt(sb);
                    bool end = s0 + sa < 1f || s0 + sa > plan.Length - 1f;
                    bool over = MathF.Abs(dy) >= ClearHeight && !end;
                    float ang = MathF.Abs(c.Dir(sa).Dot(e.C.Dir(sb)));
                    if (!over && (e.T.IsPath || plan.Type.IsPath) && (e.T.Fast || plan.Type.Fast)) plan.Error ??= "Paths can only cross a highway on a bridge";
                    if (!over && !end && ang <= 0.92f && plan.Type.IsSubway) plan.Error ??= "Another tunnel is in the way"; if (!over && !end && ang > 0.92f && sb > 1f && sb < e.Length - 1f) plan.Error ??= plan.Type.IsSubway ? "Crosses another tunnel at too sharp an angle" : "Crosses another road at too sharp an angle";
                    found.Add(new RoadPlan.Crossing { S = s0 + sa, E = e, ES = sb, P = e.C.At(sb), Over = over });
                }
            }
            s0 += c.Length;
        }
        // Ends that rest on a road or a node without strictly crossing it.
        foreach (float s in new[] { 0f, plan.Length })
        {
            var p = (s == 0 ? plan.From : plan.To) ?? plan.At(s, out _);
            if (plan.Square.Any(q => q.tip.DistanceTo(p) < 1.2f)) { var q = plan.Square.First(q => q.tip.DistanceTo(p) < 1.2f); found.Add(new RoadPlan.Crossing { S = s, E = q.e, ES = q.e.Length / 2, P = q.tip }); continue; }
            var e = _net.Nearest(p, 1.2f, out float es, x => Meets(x.T, plan.Type) && Counts(x) && !Trimmed(plan, x, x.C.Closest(p, out _)));
            if (e != null && !found.Any(f => !f.Over && MathF.Abs(f.S - s) < 2f)) found.Add(new RoadPlan.Crossing { S = s, E = e, ES = es, P = e.C.At(es) });
        }
        // Dead ends the new road runs over.
        var close = new HashSet<RoadNode>(); foreach (var c in plan.Pieces) foreach (var e in _net.EdgesIn(c.Bounds(14))) { close.Add(e.A); close.Add(e.B); } /* a ramp ends up to 9 m from its junction */ foreach (var n in close.OrderBy(n => n.Id))
        {
            if (n.Edges.Count == 0 || !Meets(n.Edges[0].T, plan.Type) || Ignore != null && n.Edges.All(Ignore.Contains)) continue;
            float acc = 0;
            foreach (var c in plan.Pieces)
            {
                float s = c.Closest(n.P, out float d);
                if (d < 1.2f && MathF.Abs(plan.HeightAt(acc + s) - n.Y) < ClearHeight && !Trimmed(plan, n.Edges[0], n.Edges[0].A == n ? 0 : n.Edges[0].Length))
                    found.Add(new RoadPlan.Crossing { S = acc + s, Node = n, P = n.P });
                acc += c.Length;
            }
        }
        // Resolve to nodes and drop duplicates.
        for (int i = 0; i < found.Count; i++)
        {
            var f = found[i];
            if (f.Node == null && !f.Over)
            {
                if (f.ES < 2f) f.Node = f.E.A; else if (f.ES > f.E.Length - 2f) f.Node = f.E.B;
                else if (Math.Min(f.ES, f.E.Length - f.ES) < (plan.Type.IsPath || f.E.T.IsPath ? 3f : 7f)) { if (!plan.Trims.Any(t => t.e == f.E)) plan.Error ??= "Too close to another junction"; }
                else if (wide && Level(plan.Type, f.E.T) && !plan.Trims.Any(t => t.e == f.E))
                {
                    // The wider the roads, the further their junctions reach. Where two would lie in each other no car could stand between them.
                    plan.At(f.S, out var d); float mine = RoadNetwork.Takes(f.E.T, plan.Type, d.Dot(f.E.C.Dir(f.ES))) + RoadNetwork.Apart, a = Needs(f.E.A, f.E), b = Needs(f.E.B, f.E);
                    if (a > 0 && f.ES < a + mine || b > 0 && f.E.Length - f.ES < b + mine) plan.Error ??= "Too close to another junction";
                }
                found[i] = f;
            }
        }
        found.Sort((a, b) => a.S.CompareTo(b.S));
        foreach (var f in found)
        {
            if (f.Over) { plan.Cross.Add(f); continue; }
            int dup = plan.Cross.FindIndex(x => !x.Over && (MathF.Abs(x.S - f.S) < 2.5f || (f.Node != null && x.Node == f.Node && MathF.Abs(x.S - f.S) < 12f)));
            if (dup >= 0) { if (plan.Cross[dup].Node == null && f.Node != null) plan.Cross[dup] = f; continue; }
            plan.Cross.Add(f);
        }
        float prev = -100, took = 0;
        foreach (var c in plan.Cross.Where(c => !c.Over)) { float takes = wide ? TakenBy(plan, c) : 0; if (c.S - prev < (plan.Type.IsPath || (c.E?.T.IsPath ?? c.Node.Legs.Length == 0) ? 4f : takes > 0 && took > 0 ? Math.Max(10, took + takes + RoadNetwork.Apart) : 10f)) plan.Error ??= "Junctions are too close together"; prev = c.S; took = takes; }
        // Streets that part at a very narrow angle lie in each other for a long way, with the sidewalk and the trees of one across the lanes of the other. The same limit as for roads that cross.
        if (wide) foreach (var c in plan.Cross)
        {
            bool start = c.S < 1; if (c.Over || !start && c.S < plan.Length - 1) continue; plan.At(c.S, out var d); if (!start) d = -d; RoadEdge sharp = null;
            bool Sharp(RoadEdge e) => Level(plan.Type, e.T) && !(e.T.Fast && plan.Type.OneWay); /* one-way roads may leave a highway the way a ramp does */
            if (c.Node != null) { foreach (var e in c.Node.Edges) if (Counts(e) && Sharp(e) && !plan.Trims.Any(t => t.e == e) && !Parts(c.Node, e, plan.Type, start) && d.Dot(e.A == c.Node ? e.C.Dir(0) : -e.C.Dir(e.Length)) > 0.92f) sharp = e; }
            else if (Sharp(c.E) && !plan.Trims.Any(t => t.e == c.E) && !plan.Square.Any(q => q.e == c.E) && MathF.Abs(d.Dot(c.E.C.Dir(c.ES))) > 0.92f) sharp = c.E;
            if (sharp != null) plan.Error ??= $"Meets {sharp.Name ?? "another road"} at too sharp an angle";
        }
    }
    /// <summary>A pair of one-way roads, one going where the other comes from: they lie close to each other on purpose where a two-way road parts into them.</summary>
    static bool Parts(RoadNode n, RoadEdge e, RoadType t, bool leaves) => t.OneWay && e.T.OneWay && e.B == n == leaves;
    /// <summary>Whether two roads that meet make a junction where one waits for the other: streets do, also with a highway. Ramps and highways among themselves flow together at narrow angles and have rules of their own.</summary>
    static bool Level(RoadType a, RoadType b) => !a.IsPath && !b.IsPath && !a.IsRamp && !b.IsRamp && !(a.Fast && b.Fast);
    /// <summary>What the junction at this end takes from a road that is there already. Of a highway only where a street crosses it, not where ramps come and go.</summary>
    static float Needs(RoadNode n, RoadEdge e) => e.T.Fast && !n.Legs.Any(l => Level(e.T, l.E.T)) ? 0 : RoadNetwork.Takes(n, e);
    /// <summary>Metres of the planned road that the junction here takes, 0 where it only carries on another road, or where a ramp or two highways are involved.</summary>
    public static bool OldEnds;
    float TakenBy(RoadPlan plan, in RoadPlan.Crossing c)
    {
        plan.At(c.S, out var d); if (c.Node == null) return !Level(plan.Type, c.E.T) ? 0 : RoadNetwork.Takes(plan.Type, c.E.T, d.Dot(c.E.C.Dir(c.ES)));
        var there = c.Node.Edges; if (Ignore != null) there = there.FindAll(Counts); if (!OldEnds && there.Count == 1 && there[0] is { T.IsPath: false } only && (c.S < 1 ? -1 : 1) * d.Dot(only.A == c.Node ? only.C.Dir(0) : -only.C.Dir(only.Length)) > 0.75f) return 0; /* a road that carries on from the end of another bends there, and that is no junction */ float most = 0; foreach (var e in there) { if (e.T.IsRamp || e.T.Fast && plan.Type.Fast) return 0; if (e.T.IsPath) continue; float cos = d.Dot(e.A == c.Node ? e.C.Dir(0) : e.C.Dir(e.Length)); if (MathF.Abs(cos) < 0.94f) most = Math.Max(most, RoadNetwork.Takes(plan.Type, e.T, cos)); } return most;
    }

    /// <summary>Tracks may only join along each other, or cross.</summary>
    void Switches(RoadPlan plan)
    {
        foreach (var c in plan.Cross)
        {
            if (c.Over || c.S > 1 && c.S < plan.Length - 1) continue; plan.At(c.S, out var d); bool ok = false; if (c.Node != null) foreach (var e in c.Node.Edges) ok |= MathF.Abs((e.A == c.Node ? e.C.Dir(0) : e.C.Dir(e.Length)).Dot(d)) > 0.99f; else ok = MathF.Abs(c.E.C.Dir(c.ES).Dot(d)) > 0.99f;
            if (!ok && plan.Trims.Count == 0) plan.Error ??= "Tracks have to join in a smooth curve";
        }
    }

    /// <summary>Roads and tracks: on the level where they are about as high, over or under where they are not.</summary>
    void MeetOther(RoadPlan plan)
    {
        if (plan.Type.IsSubway) return; /* goes under everything */ var hits = new List<(float sa, float sb)>(); float s0 = 0; bool rail = plan.Type.IsRail;
        foreach (var c in plan.Pieces)
        {
            foreach (var e in Other.EdgesIn(c.Bounds(2)))
            {
                if (e.T.IsSubway) continue; hits.Clear(); Curve2.Intersect(c, e.C, hits);
                foreach (var (sa, sb) in hits)
                {
                    float s = s0 + sa, y = plan.HeightAt(s), oy = e.HeightAt(sb), dy = y - oy;
                    if (MathF.Abs(dy) >= ClearHeight) { if (MathF.Abs(dy) < (dy > 0 == rail ? 5.4f : 6.4f)) plan.Error ??= "Needs a little more height to clear"; continue; }
                    var road = rail ? e.T : plan.Type; if (road.Fast) { plan.Error ??= "Highways and tracks can only cross on a bridge (PgUp)"; continue; }
                    if (MathF.Abs(c.Dir(sa).Dot(e.C.Dir(sb))) > 0.78f) plan.Error ??= "Cross the tracks closer to a right angle"; float room = rail ? Math.Min(sb, e.Length - sb) : Math.Min(s, plan.Length - s);
                    if (room < (rail && (sb < e.Length / 2 ? e.A : e.B).Legs.Length <= 2 || road.IsPath ? 2 : 15)) plan.Error ??= rail ? "Too close to a junction. Cross further along, or go over it (PgUp)" : $"Junctions have to keep {Units.Len(15)} from the tracks";
                    plan.Level.Add((s, rail ? oy - 0.40f : oy + 0.40f, e, sb));
                }
            }
            s0 += c.Length;
        }
        if (plan.Error != null) return;
        for (float s = 4; s < plan.Length - 3; s += 5)
        {
            var p = plan.At(s, out _); float y = plan.HeightAt(s); if (plan.Level.Any(l => MathF.Abs(l.s - s) < 32)) continue;
            foreach (var e in Other.EdgesIn(new Rect2(p - Vector2.One * 24, Vector2.One * 48))) { if (e.T.IsSubway) continue; float es = e.C.Closest(p, out float d); if (d < plan.Type.Half + e.T.Half - 0.6f && MathF.Abs(e.HeightAt(es) - y) < ClearHeight) { plan.Error ??= rail ? "Runs along a road" : "Runs along the tracks"; return; } }
        }
    }

    /// <summary>Whether a new piece lies along roads that are there already, all of it. CheckOverlap lets roads run close together near a junction they share, and a short piece is near one everywhere.</summary>
    bool OnTop(RoadPlan plan)
    {
        for (int i = 0; i < 5; i++)
        {
            float s = plan.Length * (0.1f + 0.2f * i); var p = plan.At(s, out var d); float y = plan.HeightAt(s); bool on = false;
            foreach (var e in _net.EdgesIn(new Rect2(p - Vector2.One * 2, Vector2.One * 4))) { if (!Meets(e.T, plan.Type) || !Counts(e)) continue; float es = e.C.Closest(p, out float dist); if (dist < 1.2f && es > 0.1f && es < e.Length - 0.1f && !Trimmed(plan, e, es) && MathF.Abs(d.Dot(e.C.Dir(es))) > 0.96f && MathF.Abs(e.HeightAt(es) - y) < ClearHeight - 0.4f) { on = true; break; } }
            if (!on) return false;
        }
        return true;
    }

    void CheckOverlap(RoadPlan plan)
    {
        if (plan.Error != null) return;
        int bad = 0; bool path = false;
        for (float s = 4; s < plan.Length - 3; s += 5)
        {
            var p = plan.At(s, out var d); float y = plan.HeightAt(s);
            float half = plan.Type.Half;
            foreach (var e in _net.EdgesIn(new Rect2(p - Vector2.One * 34, Vector2.One * 68)))
            {
                if (!Meets(e.T, plan.Type) || !Counts(e)) continue; float es = e.C.Closest(p, out float dist);
                float room = half + e.T.Half;
                if (dist > room - 0.6f || Trimmed(plan, e, es) || MathF.Abs(e.HeightAt(es) - y) >= ClearHeight - 0.4f) continue;
                if (es < 0.2f || es > e.Length - 0.2f) { if (dist > e.T.Asphalt) continue; }
                float nearJoin = 1e9f;
                foreach (var c in plan.Cross) if (!c.Over) nearJoin = Math.Min(nearJoin, MathF.Abs(c.S - s));
                // Near a shared junction roads may run close together as long as they keep fanning out.
                bool gentle = plan.Type.Fast && e.T.Fast || plan.Type.IsRail; // ramps and switches part slowly
                if (nearJoin > (gentle ? 260f : 125f) || dist < nearJoin * nearJoin / (gentle ? 2600f : 800f) - 0.6f) { bad++; path = e.T.IsPath; break; }
            }
        }
        if (bad >= 1) plan.Error = plan.Type.IsSubway ? "Runs into another tunnel" : path ? "Runs along a foot path" : "Overlaps another road";
    }

    // ------------------------------------------------------------ building it

    static readonly string[] First = { "Maple", "Oak", "Cedar", "Willow", "Elm", "Birch", "Juniper", "Laurel", "Magnolia", "Aspen", "Hawthorne", "Sycamore", "Poplar", "Alder", "Chestnut", "Hazel", "Linden", "Spruce", "Harbor", "Lakeview", "Hillcrest", "Riverside", "Meadow", "Orchard", "Sunset", "Prospect", "Highland", "Union", "Liberty", "Franklin", "Lincoln", "Monroe", "Jefferson", "Madison", "Clinton", "Adams", "Jackson", "Park", "Church", "Mill", "Market", "Garden", "Summit", "Valley", "Forest", "Canyon", "Mission", "Pacific", "Grand", "Center", "College", "Foundry", "Station", "Bridge", "Quarry", "Ferry", "Chapel", "Beacon", "Granite", "Clover", "Primrose", "Heron", "Falcon", "Quail", "Larkspur", "Wren", "Sorrel", "Thistle", "Bramble", "Fern" };
    int _nameCounter;
    public int NameSeed = 1;

    string NewName(RoadType t)
    {
        int i = _nameCounter++; var rng = new Random(NameSeed * 7919 + i * 104729);
        if (t.TakesMergeLane) return $"Highway {rng.Next(2, 99)}";
        if (t.Kind == RoadKind.Ramp) return "Ramp"; if (t.IsRail) return $"{First[rng.Next(First.Length)]} {(t.IsSubway ? "Subway" : "Line")}";
        if (t.IsPath) return $"{First[rng.Next(First.Length)]} {new[] { "Path", "Walk", "Trail", "Passage" }[rng.Next(4)]}";
        string suffix = t.Kind switch
        {
            RoadKind.Avenue or RoadKind.Road4 => rng.Next(3) == 0 ? "Boulevard" : "Avenue", RoadKind.Boulevard => "Boulevard",
            RoadKind.Street => new[] { "Street", "Lane", "Place", "Court", "Way" }[rng.Next(5)],
            _ => new[] { "Road", "Street", "Drive" }[rng.Next(3)]
        };
        for (int tries = 0; tries < 30; tries++)
        {
            string name = $"{First[rng.Next(First.Length)]} {suffix}";
            if (!_net.HasName(name)) return name;
        }
        // A big city runs out of plain names: then come the ones with a direction, and numbers last.
        for (int tries = 0; tries < 60; tries++) { string name = $"{new[] { "North", "South", "East", "West", "Old", "Upper", "Lower" }[rng.Next(7)]} {First[rng.Next(First.Length)]} {suffix}"; if (!_net.HasName(name)) return name; }
        int no = rng.Next(1, 120); return $"{no}{(no % 100 is >= 11 and <= 13 ? "th" : (no % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" })} {suffix}";
    }

    /// <summary>Builds the plan into the network. The caller handles money, undo, terrain and buildings.</summary>
    public List<RoadEdge> Build(RoadPlan plan)
    {
        var made = new List<RoadEdge>();
        // Rounded corners this road grows out of become junctions: both streets run on to where they meet.
        foreach (var (e, tip) in plan.Square)
        {
            if (!_net.Edges.ContainsKey(e.Id)) continue; var (a, b, t, nm) = (e.A, e.B, e.T, e.Name); var n = _net.AddNode(tip, e.HeightAt(e.Length / 2)); _net.Remove(e, false);
            foreach (var (from, to) in new[] { (a, n), (n, b) }) { var c = Curve2.Line(from.P, to.P); int cnt = RoadNetwork.ProfileCount(c.Length); var y = new float[cnt]; for (int k = 0; k < cnt; k++) y[k] = Mathf.Lerp(from.Y, to.Y, k / (float)(cnt - 1)); made.Add(_net.AddEdge(from, to, t, c, y, new bool[cnt], nm)); }
            foreach (var q in new[] { a, b }) if (_net.Nodes.ContainsKey(q.Id) && q.Edges.Count == 2) _net.TryMerge(q);
        }
        // Trim dead ends for rounded corners first, remembering where they now end.
        foreach (var (e, s, keepStart) in plan.Trims)
        {
            var dead = keepStart ? e.B : e.A;
            var n = _net.Split(e, s);
            var stub = n.Edges.FirstOrDefault(x => x.Other(n) == dead);
            if (stub != null) _net.Remove(stub, false);
        }
        string name = null;
        var stops = new List<(float s, RoadNode n)>();
        foreach (var c in plan.Cross)
        {
            if (c.Over) continue;
            var node = c.Node != null && _net.Nodes.ContainsKey(c.Node.Id) ? c.Node : NodeAt(c.P, plan.HeightAt(c.S), plan.Type);
            if (node != null) stops.Add((c.S, node));
        }
        float acc = 0;
        for (int i = 0; i <= plan.Pieces.Count; i++)
        {
            if (!stops.Any(x => MathF.Abs(x.s - acc) < 2.5f))
            {
                var p = i < plan.Pieces.Count ? plan.Pieces[i].A : plan.Pieces[^1].B;
                stops.Add((acc, NodeAt(p, plan.HeightAt(acc), plan.Type) ?? _net.AddNode(p, plan.HeightAt(acc))));
            }
            if (i < plan.Pieces.Count) acc += plan.Pieces[i].Length;
        }
        stops.Sort((a, b) => a.s.CompareTo(b.s));
        // Continue the street name when carrying straight on.
        foreach (bool start in new[] { true, false })
        {
            var (_, n) = start ? stops[0] : stops[^1];
            var pl = start ? plan.Pieces[0] : plan.Pieces[^1];
            var d = start ? pl.Dir(0) : -pl.Dir(pl.Length);
            foreach (var e in n.Edges)
            {
                var ed = e.A == n ? e.C.Dir(0) : -e.C.Dir(e.Length);
                if (name == null && e.T.Kind == plan.Type.Kind && ed.Dot(d) < -0.9f) name = e.Name;
            }
        }
        using (City.Lapse("edit name")) name ??= NewName(plan.Type);

        for (int i = 0; i + 1 < stops.Count; i++)
        {
            var (sa, na) = stops[i]; var (sb, nb) = stops[i + 1];
            if (na == nb || sb - sa < 0.5f) continue;
            // The stretch lies inside one piece, because every piece boundary is a stop.
            float off = 0, mid = (sa + sb) * 0.5f; Curve2 piece = default;
            foreach (var p in plan.Pieces) { if (mid <= off + p.Length) { piece = p; break; } off += p.Length; }
            float la = Math.Clamp(sa - off, 0, piece.Length), lb = Math.Clamp(sb - off, 0, piece.Length);
            bool beside = i == 0 && plan.From != null, before = i + 2 == stops.Count && plan.To != null; var c = piece.IsArc ? piece.Sub(la, lb) : Curve2.Line(beside ? piece.At(la) : na.P, before ? piece.At(lb) : nb.P);
            int cnt = RoadNetwork.ProfileCount(c.Length); var y = new float[cnt]; var br = new bool[cnt];
            for (int k = 0; k < cnt; k++) { float s = Mathf.Lerp(sa, sb, k / (float)(cnt - 1)); y[k] = plan.HeightAt(s); br[k] = plan.BridgeAt(s); }
            y[0] = na.Y; y[^1] = nb.Y;
            made.Add(_net.AddEdge(na, nb, plan.Type, c, y, br, name));
        }
        foreach (var (_, n) in stops) if (_net.Nodes.ContainsKey(n.Id) && n.Edges.Count == 2) _net.TryMerge(n);
        _net.Commit();
        return made;
    }

    RoadNode NodeAt(Vector2 p, float y, RoadType t)
    {
        var n = _net.NearestNode(p, 1.3f, x => MathF.Abs(x.Y - y) < ClearHeight && Meets(x.Edges[0].T, t));
        if (n != null) return n;
        var e = _net.Nearest(p, 1.3f, out float s, x => Meets(x.T, t) && MathF.Abs(x.HeightAt(x.C.Closest(p, out _)) - y) < ClearHeight);
        return e != null ? _net.Split(e, s) : null;
    }

    // ------------------------------------------------------------ terrain

    /// <summary>
    /// Shapes the ground to the roads: flat under them, natural-looking cuts and banks beside them.
    /// Records old heights in the undo patch when one is given.
    /// </summary>
    /// <summary>The highest a point of the ground may be this far from the middle of a road or track (d) without coming up through it: from one point to the next the ground is a straight slope.</summary>
    internal static float Most(RoadEdge e, float s, float d) { float beside = d - (e.T.HasWalk ? e.Side : e.T.Asphalt + e.Side - e.T.Half), y = e.HeightAt(s) - 0.2f; if (beside <= 0) return y; if (beside >= W.HStep * 1.4143f + 0.5f) return 1e9f; var dir = e.C.Dir(s); float step = W.HStep * (MathF.Abs(dir.X) + MathF.Abs(dir.Y)); /* points lie further apart across a road that runs at an angle to them */ return beside >= step + 0.5f ? 1e9f : y + 0.1f + 0.2f * beside / (step + 0.6f - beside); }
    public static Rect2I Conform(HeightField hf, RoadNetwork net, IEnumerable<RoadEdge> edges, HeightPatch undo, RoadNetwork other = null)
    {
        const float Reach = 84; Rect2? area = null;
        foreach (var e in edges) { var r = e.C.Bounds(e.T.Half + (e.T.IsPath ? 26 : Reach)); area = area is { } a ? a.Merge(r) : r; }
        if (area is not { } box) return new Rect2I();
        int x0 = Math.Clamp((int)(box.Position.X / W.HStep), 0, W.HN - 1), x1 = Math.Clamp((int)(box.End.X / W.HStep) + 1, 0, W.HN - 1);
        int z0 = Math.Clamp((int)(box.Position.Y / W.HStep), 0, W.HN - 1), z1 = Math.Clamp((int)(box.End.Y / W.HStep) + 1, 0, W.HN - 1);
        undo?.Save(hf, x0, z0, x1, z1);
        var changed = edges.ToHashSet();
        var near = net.EdgesIn(box.Grow(20)).Concat(other != null ? other.EdgesIn(box.Grow(20)) : Enumerable.Empty<RoadEdge>()).Where(e => !e.T.IsSubway).Select(e => (e, box: e.C.Bounds(e.T.Half + Reach), mine: changed.Contains(e))).ToArray();
        System.Threading.Tasks.Parallel.For(z0, z1 + 1, iz =>
        {
            for (int ix = x0; ix <= x1; ix++)
            {
                var p = new Vector2(ix * W.HStep, iz * W.HStep);
                float h0 = hf.H[iz * W.HN + ix], h = h0, bestIn = 0, setY = 0, sum = 0, wsum = 0, closest = 1e9f; bool inside = false, mine = false;
                float lo = -1e9f, hi = 1e9f, under = 1e9f, cap = 1e9f, rails = 1e9f;
                foreach (var (e, bb, my) in near)
                {
                    if (!bb.HasPoint(p)) continue;
                    float pad = e.Side + 4.4f;
                    float s = e.C.Closest(p, out float d);
                    if (d > pad + Reach) continue; if (e.BridgeAt(s)) { if (e.T.IsRail) rails = Math.Min(rails, Most(e, s, d)); else cap = Math.Min(cap, Most(e, s, d)); /* where a bridge begins, the bank of a higher road beside it stays off its lanes too */ if (d < pad + 12) under = Math.Min(under, e.HeightAt(s) - 1.1f + Math.Max(0, d - pad) * 0.42f); continue; } /* the ground never comes up through a low bridge */
                    float y = e.HeightAt(s) - 0.2f, outD = d - pad;
                    // Beside a lower road the bank of a higher one has to wait: from one point to the next the ground is a straight slope, and it would come up through the lanes.
                    if (e.T.IsRail) rails = Math.Min(rails, Most(e, s, d)); else cap = Math.Min(cap, Most(e, s, d));
                    if (outD <= 0)
                    {
                        // Under a road: the closest road wins.
                        if (!inside || outD < bestIn) { bestIn = outD; setY = y; inside = true; }
                    }
                    else if (!inside)
                    {
                        if (!e.T.IsPath && !e.T.Fast) /* a highway gets its own banks and leaves the land beside it as it is */ { float w = 1 / (outD * outD + 9); sum += y * w; wsum += w; closest = Math.Min(closest, outD); mine |= my; }
                        if (my && outD < 30) { float room = outD * 0.42f + outD * outD * 0.02f; lo = Math.Max(lo, y - room); hi = Math.Min(hi, y + room); }
                    }
                }
                if (inside) { /* at a level crossing the tracks lie a little lower than the road */ hf.H[iz * W.HN + ix] = Math.Min(setY, setY > rails + 0.5f ? Math.Min(cap, rails) : cap); continue; } bool low = h0 > under;
                if (mine && h0 > W.Water + 0.5f)
                {
                    // The ground between streets becomes one even surface that ties them together, and eases back into
                    // the natural land beyond the last street. Real hills stay hills.
                    float level = sum / wsum, t = 1 - Mathf.SmoothStep(20f, Reach, closest); t *= 1 - Mathf.SmoothStep(5f, 13f, MathF.Abs(h0 - level)); h = Mathf.Lerp(h0, level, t);
                }
                if (lo > -1e8f || hi < 1e8f) h = lo <= hi ? Math.Clamp(h, lo, hi) : (lo + hi) * 0.5f;
                if (h > under) h = low ? Math.Min(h0, Math.Max(under, h0 - 1.6f)) : Math.Max(h0, under); if (h != h0) hf.H[iz * W.HN + ix] = h;
            }
        });
        UnderJunctions.Clear(hf, near.Where(q => !q.e.T.IsRail).SelectMany(q => new[] { q.e.A, q.e.B }), x0, z0, x1, z1); return new Rect2I(x0, z0, x1 - x0 + 1, z1 - z0 + 1);
    }
}

/// <summary>Saved heights for undo.</summary>
public sealed class HeightPatch
{
    readonly List<(int x0, int z0, int w, int h, float[] data)> _parts = new(); /* how the ground was right after this step, to tell what others did to it later; parts of one batch were noted at the same moment */ readonly List<(float[] now, int batch)> _now = new(); int _batches;
    public void Seal(HeightField hf) { if (_now.Count == _parts.Count) return; _batches++; for (int i = _now.Count; i < _parts.Count; i++) { var (x0, z0, w, h, _) = _parts[i]; var d = new float[w * h]; for (int z = 0; z < h; z++) Array.Copy(hf.H, (z0 + z) * W.HN + x0, d, z * w, w); _now.Add((d, _batches)); } }
    /// <summary>Takes back only the ground that nobody else has changed since.</summary>
    void RestoreOwn(HeightField hf)
    {
        for (int b = _batches; b > 0; b--)
        {
            var same = new Dictionary<int, bool[]>(); for (int i = 0; i < _parts.Count; i++) if (_now[i].batch == b) { var (x0, z0, w, h, _) = _parts[i]; var s = same[i] = new bool[w * h]; for (int z = 0; z < h; z++) for (int x = 0; x < w; x++) s[z * w + x] = MathF.Abs(hf.H[(z0 + z) * W.HN + x0 + x] - _now[i].now[z * w + x]) < 0.012f; }
            for (int i = _parts.Count - 1; i >= 0; i--) if (same.TryGetValue(i, out var s)) { var (x0, z0, w, h, d) = _parts[i]; for (int z = 0; z < h; z++) for (int x = 0; x < w; x++) if (s[z * w + x]) hf.H[(z0 + z) * W.HN + x0 + x] = d[z * w + x]; }
        }
    }
    public void Save(HeightField hf, int x0, int z0, int x1, int z1)
    {
        int w = x1 - x0 + 1, h = z1 - z0 + 1; var d = new float[w * h];
        for (int z = 0; z < h; z++) Array.Copy(hf.H, (z0 + z) * W.HN + x0, d, z * w, w);
        _parts.Add((x0, z0, w, h, d));
    }
    public void Restore(HeightField hf)
    {
        if (_batches > 0) { Seal(hf); RestoreOwn(hf); } else for (int i = _parts.Count - 1; i >= 0; i--)
        {
            var (x0, z0, w, h, d) = _parts[i];
            for (int z = 0; z < h; z++) Array.Copy(d, z * w, hf.H, (z0 + z) * W.HN + x0, w);
        }
        for (int i = 0; i < _parts.Count; i++) hf.NotifyChanged(new Rect2I(_parts[i].x0, _parts[i].z0, _parts[i].w, _parts[i].h));
        _parts.Clear();
    }
}
