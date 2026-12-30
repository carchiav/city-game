using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Godot;

namespace CityGame;

/// <summary>A piece of city to put down again elsewhere: roads with their heights and ramps, zones, and what was placed by hand. Everything is measured from its middle, and heights from the lie of the land there.</summary>
public sealed class Layout
{
    public sealed class Road { public RoadKind Kind; public ushort Opt; public Curve2 C; /// <summary>The junctions at both ends. A ramp's curve begins beside them, not on them.</summary>
        public Vector2 A, B; public float[] H; public float MergeA, MergeB; }
    public sealed class Lot { public Look Look; public byte Stage, Wealth, W, D; public int Seed; public Vector2 P, Front; public bool Service; }
    public string Name = "Layout"; public Vector2 Half; public bool Ready;
    public readonly List<Road> Roads = new(); public readonly List<(Vector2 p, Zone z, byte only)> Zones = new(); public readonly List<Lot> Lots = new(); public readonly List<(Vector2 p, byte set)> Signs = new();
    public string About => $"{Roads.Count} {(Roads.Count == 1 ? "road" : "roads")}" + (Zones.Count > 0 ? $", {Zones.Count} zoned plots" : "") + (Lots.Count > 0 ? $", {Lots.Count} {(Lots.Count == 1 ? "building" : "buildings")}" : "");

    /// <summary>A piece of town follows the land. Anything with a highway in it keeps to one even slope.</summary>
    public bool Flows => !Roads.Any(r => RoadType.Of(r.Kind).Fast || r.Kind == RoadKind.Ramp);

    /// <summary>Loose ends: where the layout wants to be joined to the city, and which way the road leaves it there.</summary>
    public IEnumerable<(Vector2 p, Vector2 dir)> Ends()
    {
        foreach (var r in Roads) foreach (bool a in new[] { true, false })
        {
            var p = a ? r.A : r.B; int n = 0; foreach (var o in Roads) { if (o.A.DistanceTo(p) < 1.5f) n++; if (o.B.DistanceTo(p) < 1.5f) n++; } if (n == 1) yield return (p, a ? -r.C.Dir(0) : r.C.Dir(r.C.Length));
        }
    }

    // ------------------------------------------------------------ as text, for the player's own shelf

    static string F(float x) => x.ToString("0.###", CultureInfo.InvariantCulture); static float P(string s) => float.Parse(s, CultureInfo.InvariantCulture);
    public string Write()
    {
        var o = new StringBuilder(); o.Append("layout ").Append(F(Half.X)).Append(' ').Append(F(Half.Y)).Append(' ').Append(Name.Replace('\n', ' ').Replace('\r', ' ')).Append('\n');
        foreach (var r in Roads) { o.Append($"r {(int)r.Kind} {r.Opt} {F(r.A.X)} {F(r.A.Y)} {F(r.B.X)} {F(r.B.Y)} {F(r.MergeA)} {F(r.MergeB)} "); if (r.C.Links is { } many) { o.Append($"k {many.P.Length}"); foreach (var c in many.P) o.Append(' ').Append(Line(c)); } else o.Append(Line(r.C)); static string Line(Curve2 c) => c.IsArc ? $"a {F(c.C.X)} {F(c.C.Y)} {F(c.R)} {c.A0.ToString("0.######", CultureInfo.InvariantCulture)} {c.Sweep.ToString("0.######", CultureInfo.InvariantCulture)}" : $"l {F(c.A.X)} {F(c.A.Y)} {F(c.B.X)} {F(c.B.Y)} 0"; foreach (float h in r.H) o.Append(' ').Append(h.ToString("0.##", CultureInfo.InvariantCulture)); o.Append('\n'); }
        foreach (var (p, z, only) in Zones) o.Append($"z {(int)z} {F(p.X)} {F(p.Y)}{(only != 0 ? $" {only}" : "")}\n");
        foreach (var l in Lots) o.Append($"b {(int)l.Look} {l.Stage} {l.Wealth} {l.W} {l.D} {l.Seed} {F(l.P.X)} {F(l.P.Y)} {F(l.Front.X)} {F(l.Front.Y)} {(l.Service ? 1 : 0)}\n");
        foreach (var (p, s) in Signs) o.Append($"c {s} {F(p.X)} {F(p.Y)}\n"); return o.ToString();
    }
    /// <summary>Reads any number of layouts. One that can't be read is left out, the others still count.</summary>
    public static List<Layout> Read(string text)
    {
        var all = new List<Layout>(); Layout at = null; foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim(); if (line == "") continue; var w = line.Split(' '); try
            {
                switch (w[0])
                {
                    case "layout": at = new Layout { Half = new(P(w[1]), P(w[2])), Name = string.Join(" ", w.Skip(3)) }; all.Add(at); break;
                    case "r": { var r = new Road { Kind = (RoadKind)int.Parse(w[1]), Opt = ushort.Parse(w[2]), A = new(P(w[3]), P(w[4])), B = new(P(w[5]), P(w[6])), MergeA = P(w[7]), MergeB = P(w[8]) }; if (r.Kind >= RoadKind.Count) throw new FormatException(); Curve2 Line(int i) => w[i] == "a" ? Curve2.Arc(new(P(w[i + 1]), P(w[i + 2])), P(w[i + 3]), P(w[i + 4]), P(w[i + 5])) : Curve2.Line(new(P(w[i + 1]), P(w[i + 2])), new(P(w[i + 3]), P(w[i + 4]))); int many = w[9] == "k" ? int.Parse(w[10]) : 0; if (w[9] == "k" && many is < 2 or > 4000) throw new FormatException(); r.C = many > 0 ? Chain.Exact(Enumerable.Range(0, many).Select(i => Line(11 + 6 * i)).ToArray()) : Line(9); r.H = w.Skip(many > 0 ? 11 + 6 * many : 15).Select(P).ToArray(); if (r.H.Length < 2) throw new FormatException(); at?.Roads.Add(r); break; }
                    case "z": at?.Zones.Add((new(P(w[2]), P(w[3])), (Zone)int.Parse(w[1]), w.Length > 4 ? byte.Parse(w[4]) : (byte)0)); break;
                    case "b": at?.Lots.Add(new Lot { Look = (Look)int.Parse(w[1]), Stage = byte.Parse(w[2]), Wealth = byte.Parse(w[3]), W = byte.Parse(w[4]), D = byte.Parse(w[5]), Seed = int.Parse(w[6]), P = new(P(w[7]), P(w[8])), Front = new(P(w[9]), P(w[10])), Service = w[11] == "1" }); break;
                    case "c": at?.Signs.Add((new(P(w[2]), P(w[3])), byte.Parse(w[1]))); break;
                }
            }
            catch (Exception e) when (e is FormatException or IndexOutOfRangeException or OverflowException) { GD.PushWarning("A layout has a line that can't be read"); if (w[0] == "layout") at = null; }
        }
        all.RemoveAll(l => l.Roads.Count == 0); return all;
    }
}

/// <summary>Where a layout is held: its middle, how it is turned, and the slope of the land under it.</summary>
public readonly struct Spot
{
    public readonly Vector2 At; public readonly float Turn; public readonly float H, Sx, Sy; /// <summary>How far the land strays from an even slope.</summary>
    public readonly float Rough; readonly float _c, _s; readonly float[,] _land; readonly Vector2 _half; const int Fine = 32;
    /// <param name="flow">Streets of a town go up and down with the land, ironed smooth enough to drive on. Highways and their ramps lie on one even slope.</param>
    public Spot(HeightField hf, Vector2 at, float turn, Vector2 half, bool flow = false, bool bend = false)
    {
        _land = null; _half = half + new Vector2(24, 24);
        At = at; Turn = turn; _c = MathF.Cos(turn); _s = MathF.Sin(turn); H = Sx = Sy = Rough = 0; const int N = 5; float sum = 0, sx = 0, sy = 0, xx = 0, yy = 0; var h = new float[2 * N + 1, 2 * N + 1];
        for (int i = -N; i <= N; i++) for (int j = -N; j <= N; j++) { var l = new Vector2(half.X * i / N, half.Y * j / N); var p = Out(l); float y = Math.Max(hf.Sample(p.X, p.Y), W.Water + 1.2f); h[i + N, j + N] = y; sum += y; sx += y * l.X; sy += y * l.Y; xx += l.X * l.X; yy += l.Y * l.Y; }
        H = sum / ((2 * N + 1) * (2 * N + 1)); Sx = sx / Math.Max(xx, 1); Sy = sy / Math.Max(yy, 1); float g = MathF.Sqrt(Sx * Sx + Sy * Sy); if (g > 0.035f) { Sx *= 0.035f / g; Sy *= 0.035f / g; }
        if (flow) _land = Iron(hf); else if (bend) _land = Bend(hf);
        for (int i = -N; i <= N; i++) for (int j = -N; j <= N; j++) Rough = Math.Max(Rough, MathF.Abs(h[i + N, j + N] - Height(new Vector2(half.X * i / N, half.Y * j / N))));
    }
    public Vector2 Dir(Vector2 l) => new(l.X * _c - l.Y * _s, l.X * _s + l.Y * _c); public Vector2 Out(Vector2 l) => At + Dir(l);
    public Vector2 In(Vector2 p) { var q = p - At; return new(q.X * _c + q.Y * _s, -q.X * _s + q.Y * _c); }
    public float Height(Vector2 l)
    {
        if (_land == null) return H + Sx * l.X + Sy * l.Y; float x = Math.Clamp((l.X / _half.X + 1) / 2 * Fine, 0, Fine - 0.001f), y = Math.Clamp((l.Y / _half.Y + 1) / 2 * Fine, 0, Fine - 0.001f); int i = (int)x, j = (int)y; return Mathf.Lerp(Mathf.Lerp(_land[i, j], _land[i + 1, j], x - i), Mathf.Lerp(_land[i, j + 1], _land[i + 1, j + 1], x - i), y - j);
    }
    /// <summary>How much steeper an interchange may get to follow the land. Everything at one place moves up or down together, so bridges keep their room.</summary>
    public const float Give = 0.022f; public static bool Stiff;
    /// <summary>The even slope of an interchange, plus the wide waves of the land around it: then less has to be dug away or filled up.</summary>
    float[,] Bend(HeightField hf)
    {
        var me = this; const int M = Fine + 1; var h = new float[M, M]; float dx = _half.X * 2 / Fine, dy = _half.Y * 2 / Fine; Vector2 L(int i, int j) => new(-me._half.X + i * dx, -me._half.Y + j * dy); float Flat(Vector2 l) => me.H + me.Sx * l.X + me.Sy * l.Y;
        for (int i = 0; i < M; i++) for (int j = 0; j < M; j++) { var l = L(i, j); var p = Out(l); h[i, j] = Math.Max(hf.Sample(p.X, p.Y), W.Water + 1.2f) - Flat(l); }
        float steep = 0; for (int k = 0; k < 70; k++)
        {
            steep = 0; for (int i = 0; i < M; i++) for (int j = 0; j < M; j++) { float a = i > 0 ? (h[i, j] - h[i - 1, j]) / dx : 0, b = j > 0 ? (h[i, j] - h[i, j - 1]) / dy : 0; steep = Math.Max(steep, MathF.Sqrt(a * a + b * b)); } if (k > 24 && steep < Give) break;
            var o = new float[M, M]; for (int i = 0; i < M; i++) for (int j = 0; j < M; j++) { float A(int a, int b) => h[Math.Clamp(a, 0, M - 1), Math.Clamp(b, 0, M - 1)]; o[i, j] = (A(i, j) * 2 + A(i - 1, j) + A(i + 1, j) + A(i, j - 1) + A(i, j + 1)) / 6; } h = o;
        }
        float much = steep > Give ? Give / steep : 1; for (int i = 0; i < M; i++) for (int j = 0; j < M; j++) { float d = h[i, j] * much; h[i, j] = (d < 0 ? d * 0.35f : d) + Flat(L(i, j)); } /* rather a little higher than dug into the land */ return h;
    }

    /// <summary>The land under the layout, evened out until nothing on it is steeper than a comfortable street.</summary>
    float[,] Iron(HeightField hf)
    {
        const int M = Fine + 1; var h = new float[M, M]; float dx = _half.X * 2 / Fine, dy = _half.Y * 2 / Fine; for (int i = 0; i < M; i++) for (int j = 0; j < M; j++) { var p = Out(new Vector2(-_half.X + i * dx, -_half.Y + j * dy)); h[i, j] = Math.Max(hf.Sample(p.X, p.Y), W.Water + 1.2f); }
        for (int k = 0; k < 90; k++)
        {
            float steep = 0; for (int i = 0; i < M; i++) for (int j = 0; j < M; j++) { if (i > 0) steep = Math.Max(steep, MathF.Abs(h[i, j] - h[i - 1, j]) / dx); if (j > 0) steep = Math.Max(steep, MathF.Abs(h[i, j] - h[i, j - 1]) / dy); } if (k > 2 && steep < 0.085f) break;
            var o = new float[M, M]; for (int i = 0; i < M; i++) for (int j = 0; j < M; j++) { float A(int a, int b) => h[Math.Clamp(a, 0, M - 1), Math.Clamp(b, 0, M - 1)]; o[i, j] = (A(i, j) * 2 + A(i - 1, j) + A(i + 1, j) + A(i, j - 1) + A(i, j + 1)) / 6; } h = o;
        }
        return h;
    }
    public Curve2 OutC(Curve2 c) => c.Links is { } l ? Chain.Exact(l.P.Select(OutC).ToArray()) : c.IsArc ? Curve2.Arc(Out(c.C), c.R, c.A0 + Turn, c.Sweep) : Curve2.Line(Out(c.A), Out(c.B));
    public Curve2 InC(Curve2 c) => c.Links is { } l ? Chain.Exact(l.P.Select(InC).ToArray()) : c.IsArc ? Curve2.Arc(In(c.C), c.R, c.A0 - Turn, c.Sweep) : Curve2.Line(In(c.A), In(c.B));
}

public sealed partial class City
{
    /// <summary>Picks up everything inside a box: whole roads, and roads that cross its edge up to the edge.</summary>
    public Layout CopyLayout(Vector2 at, float turn, Vector2 half, bool zones = true, bool lots = true)
    {
        var s = new Spot(Hf, at, turn, half); var l = new Layout { Half = half }; bool Inside(Vector2 p) { var q = s.In(p); return MathF.Abs(q.X) <= half.X && MathF.Abs(q.Y) <= half.Y; }
        var box = Poly.Bounds(new[] { s.Out(half), s.Out(new Vector2(half.X, -half.Y)), s.Out(-half), s.Out(new Vector2(-half.X, half.Y)) }, 2); var whole = new HashSet<int>();
        foreach (var e in Net.EdgesIn(box))
        {
            // The longest stretch that lies inside.
            int n = Math.Max(2, (int)(e.Length / 2)); float b0 = 0, b1 = -1, a0 = -1; for (int i = 0; i <= n; i++) { float t = e.Length * i / n; bool on = Inside(e.C.At(t)); if (on && a0 < 0) a0 = t; if (a0 >= 0 && (!on || i == n)) { float to = on ? t : e.Length * (i - 1) / n; if (to - a0 > b1 - b0) (b0, b1) = (a0, to); a0 = -1; } }
            bool all = b1 - b0 > e.Length - 0.5f && Inside(e.A.P) && Inside(e.B.P); if (!all && (e.T.Kind == RoadKind.Ramp || b1 - b0 < 16)) continue; if (all) { b0 = 0; b1 = e.Length; whole.Add(e.Id); }
            if (!all) { if (b0 < 16) b0 = b0 < 2 ? 0 : b0; if (b1 > e.Length - 2) b1 = e.Length; } var c = b0 == 0 && b1 == e.Length ? e.C : e.C.Sub(b0, b1); int cnt = RoadNetwork.ProfileCount(c.Length); var h = new float[cnt]; for (int i = 0; i < cnt; i++) { float t = Mathf.Lerp(b0, b1, i / (float)(cnt - 1)); h[i] = e.HeightAt(t) - s.Height(s.In(e.C.At(t))); }
            var opt = e.T.TakesMergeLane ? e.Opt & ~(RoadOpt.TurnA | RoadOpt.TurnB) : e.Opt; var r = new Layout.Road { Kind = e.T.Kind, Opt = (ushort)opt, C = s.InC(c), H = h, A = s.In(b0 == 0 ? e.A.P : c.A), B = s.In(b1 == e.Length ? e.B.P : c.B) };
            if (e.T.Kind == RoadKind.Ramp) { r.MergeA = MergeLane.Length(e.A, e); r.MergeB = MergeLane.Length(e.B, e); } l.Roads.Add(r);
        }
        if (l.Flows) { var f = new Spot(Hf, at, turn, half, true); foreach (var r in l.Roads) for (int i = 0; i < r.H.Length; i++) { var q = r.C.At(r.C.Length * i / (r.H.Length - 1)); r.H[i] += s.Height(q) - f.Height(q); } }
        foreach (var n in Net.Edges.Values.Where(e => whole.Contains(e.Id)).SelectMany(e => new[] { e.A, e.B }).Distinct()) if (n.Set != 0) l.Signs.Add((s.In(n.P), n.Set));
        if (zones) foreach (var c in Zones.CellsIn(box)) if (c.Zone != Zone.None && c.Zone != Zone.Civic && Inside(c.C)) l.Zones.Add((s.In(c.C), c.Zone, c.Only));
        if (lots) foreach (var b in BuildingsIn(box)) if ((b.Civic != null || b.Fixed) && b.Civic?.Stop == null && Special.Of(b.Look) is not { Rare: false, Many: false } /* there is only one of those */ && Inside(b.Center)) l.Lots.Add(new Layout.Lot { Look = b.Spec.Look, Stage = b.Spec.Stage, Wealth = b.Spec.Wealth, W = b.Spec.WidthCells, D = b.Spec.DepthCells, Seed = b.Spec.Seed, P = s.In(b.Center), Front = s.In(s.At + b.Front), Service = b.Civic != null && !b.Fixed });
        return l;
    }

    public sealed class Stamping { public Spot At; public readonly List<(Layout.Road r, RoadPlan p)> Plans = new(); public string Error; public double Cost; public int Lost; }

    RoadPlan PlanRoad(Layout.Road r, in Spot s)
    {
        var c = s.OutC(r.C); var h = new float[Math.Max(r.H.Length, (int)(r.C.Length / 12) + 2)]; for (int i = 0; i < h.Length; i++) { float u = i / (float)(h.Length - 1), f = u * (r.H.Length - 1); int k = Math.Min((int)f, r.H.Length - 2); h[i] = Mathf.Lerp(r.H[k], r.H[k + 1], f - k) + s.Height(r.C.At(r.C.Length * u)); }
        float own = 0; for (int i = 1; i < r.H.Length; i++) own = Math.Max(own, MathF.Abs(r.H[i] - r.H[i - 1]) * (r.H.Length - 1) / r.C.Length); Planner.Steep = Math.Min(own * 1.15f + 0.02f + (CityGame.Spot.Stiff ? 0 : CityGame.Spot.Give), 0.26f); var a = s.Out(r.A); var b = s.Out(r.B); return Planner.Plan(new() { c }, RoadType.Of(r.Kind), 0, 0, a.DistanceTo(c.A) > 0.3f ? a : null, b.DistanceTo(c.B) > 0.3f ? b : null, h);
    }
    /// <summary>Highways first, then the bigger roads, and ramps when what they join is there.</summary>
    static IEnumerable<Layout.Road> InOrder(Layout l) => l.Roads.OrderBy(r => { var t = RoadType.Of(r.Kind); return t.Kind == RoadKind.Ramp ? 3 : t.Fast ? 0 : t.IsPath ? 2 : 1; }).ThenByDescending(r => RoadType.Of(r.Kind).Rank).ThenByDescending(r => r.C.Length);
    /// <summary>A road that lies there already, so a layout can be laid against its neighbor.</summary>
    bool Lies(in Spot s, Layout.Road r) { var p = s.Out(r.C.At(r.C.Length / 2)); var d = s.Dir(r.C.Dir(r.C.Length / 2)); var e = Net.Nearest(p, 3, out float t); return e != null && MathF.Abs(e.C.Dir(t).Dot(d)) > 0.96f; }

    public Stamping PlanLayout(Layout l, Vector2 at, float turn)
    {
        var o = new Stamping { At = new Spot(Hf, at, turn, l.Half, l.Flows, !l.Flows && !CityGame.Spot.Stiff) }; bool round = Planner.RoundCorners; Planner.RoundCorners = false;
        try { foreach (var r in InOrder(l)) { if (Lies(o.At, r)) continue; var p = PlanRoad(r, o.At); o.Plans.Add((r, p)); if (!p.Ok) o.Error ??= p.Error; o.Cost += p.Cost + (MergeCost(r.MergeA + r.MergeB)); o.Lost += p.Demolished; } } finally { Planner.RoundCorners = round; }
        foreach (var (_, z, _) in l.Zones) o.Cost += ZoneCost[(int)z]; foreach (var b in l.Lots) o.Cost += b.Service ? CivicDef.Of(b.Look) is { } d ? PriceOf(d) : 0 : PlaceCost(b.Look, b.Stage, b.Wealth, b.Seed, o.At.Out(b.P), b.W, b.D);
        if (o.Plans.Count == 0) o.Error ??= "These roads lie there already"; if (Purse < o.Cost) o.Error ??= "Not enough money"; return o;
    }

    /// <summary>Builds a layout, everything in one step for undo. Returns how many of its roads found no place.</summary>
    public int BuildLayout(Layout l, Stamping s, out int built)
    {
        BeginGroup("layout"); int no = 0; built = 0; bool round = Planner.RoundCorners; Planner.RoundCorners = false; var at = s.At;
        try
        {
            var ramps = new List<Layout.Road>(); foreach (var (r, _) in s.Plans)
            {
                var p = PlanRoad(r, at); var made = p.Ok ? BuildRoad(p) : null; if (made == null || made.Count == 0) { no++; continue; } built++; if (r.MergeA + r.MergeB > 0) ramps.Add(r);
                var opt = (RoadOpt)r.Opt; for (int k = 0; opt != 0 && k < r.C.Count(); k++) if (r.C.Start(k) + r.C.Part(k).Length / 2 is var m && Net.Nearest(at.Out(r.C.At(m)), 1.5f, out _) is { } e && e.T.Kind == r.Kind) { var go = at.Out(r.C.At(m + 0.5f)) - at.Out(r.C.At(m - 0.5f)); Net.Nearest(at.Out(r.C.At(m)), 1.5f, out float es); Net.SetOpt(e, e.Opt | (go.Dot(e.C.Dir(es)) < 0 ? RoadNetwork.Turned(opt) : opt)); }
            }
            foreach (var r in ramps) foreach (var (p, len, hand) in new[] { (r.A, r.MergeA, ((RoadOpt)r.Opt & RoadOpt.TurnA) != 0), (r.B, r.MergeB, ((RoadOpt)r.Opt & RoadOpt.TurnB) != 0) }) if (len > 1 && Net.NearestNode(at.Out(p), 2, x => x.Legs.Length > 2) is { } n) foreach (var e in RampsAt(n).ToArray()) if (e.T.IsRamp && Net.Edges.ContainsKey(e.Id) && MergeLane.Length(n, e) < 1) SetMergeLane(n, e, len, hand);
            foreach (var (p, set) in l.Signs) if (Net.NearestNode(at.Out(p), 2, x => x.Legs.Length > 2) is { } n && !n.Legs.Any(q => q.E.T.Merges) && n.Set != set) Net.SetControl(n, set); Net.Commit();
            foreach (var g in l.Zones.GroupBy(z => (z.z, z.only))) PaintZone(g.Select(z => Zones.CellAt(at.Out(z.p))).Where(c => c != null && c.B?.Civic == null).Distinct().ToList(), g.Key.z, g.Key.only);
            foreach (var b in l.Lots)
            {
                if (b.Service) { if (CivicDef.Of(b.Look) is { } d) { var pl = PlanCivic(d, at.Out(b.P)); if (pl.Error == null) PlaceCivic(pl); } }
                else { var f = at.Dir(b.Front); PlaceFree(b.Look, b.Stage, b.Wealth, b.Seed, at.Out(b.P), MathF.Atan2(f.Y, f.X), b.W, b.D, true); }
            }
        }
        finally { Planner.RoundCorners = round; EndGroup(); }
        return no;
    }
}

/// <summary>The layouts the player can put down: a few that come with the game, and their own, which every city shares.</summary>
public static class LayoutShelf
{
    static List<Layout> _ready, _mine; static string Path => ProjectSettings.GlobalizePath("user://layouts.txt");
    public static List<Layout> Ready { get { if (_ready == null) { _ready = Layout.Read(FileAccess.FileExists("res://src/Core/layouts.txt") ? FileAccess.GetFileAsString("res://src/Core/layouts.txt") : ""); foreach (var l in _ready) l.Ready = true; } return _ready; } }
    public static List<Layout> Mine => _mine ??= System.IO.File.Exists(Path) ? Layout.Read(System.IO.File.ReadAllText(Path)) : new();
    /// <summary>Written beside the old file first, so a crash never leaves half a shelf.</summary>
    static void Store() { try { System.IO.File.WriteAllText(Path + ".new", string.Concat(Mine.Select(l => l.Write()))); System.IO.File.Move(Path + ".new", Path, true); } catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException) { GD.PushWarning("Layouts not saved: " + e.Message); } }
    public static void Keep(Layout l) { int n = 1; while (Mine.Any(x => x.Name == $"My layout {n}")) n++; if (l.Name == "Layout") l.Name = $"My layout {n}"; Mine.Add(l); Store(); }
    public static void Drop(Layout l) { Mine.Remove(l); Store(); }
    public static void Reload() => _mine = null;
}