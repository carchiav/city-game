using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

public sealed partial class City
{
    /// <summary>Test helper: buildings whose ground lies on a road, and how far it reaches in.</summary>
    public List<(Building b, float deep, RoadEdge e)> OnRoads(float slack = 0.4f)
    {
        var l = new List<(Building, float, RoadEdge)>(); foreach (var b in Buildings.Values)
        {
            float deep = 0; RoadEdge on = null; foreach (var e in Net.EdgesIn(b.Box)) if (!e.T.IsPath) for (float s = e.CutA + 0.5f; s < e.Length - e.CutB; s += 1) { if (e.BridgeAt(s)) continue; for (float x = -e.T.Half; x <= e.T.Half; x += 0.4f) if (e.T.Half - MathF.Abs(x) > deep && Poly.Contains(b.Ground, e.C.Offset(s, x))) { deep = e.T.Half - MathF.Abs(x); on = e; } }
            // Two streets that meet at an angle are swept as one curve, which passes inside the corner of the two.
        foreach (var n in Net.Nodes.Values) if (n.Shape == JunctionShape.Bend && n.Legs.Length == 2 && b.Box.Grow(40).HasPoint(n.P)) { var c = RoadMesher.BendArc(n, out var from, out _); float half = from.E.T.Half; for (float s = 0; s < c.Length; s += 1) for (float x = -half; x <= half; x += 0.4f) if (half - MathF.Abs(x) > deep && Poly.Contains(b.Ground, c.Offset(s, x))) { deep = half - MathF.Abs(x); on = from.E; } }
        if (deep > slack) l.Add((b, deep, on));
        }
        return l.OrderByDescending(x => x.Item2).ToList();
    }
    /// <summary>Test helper: which zoned plots stay empty, and what stops them.</summary>
    public void GapReport()
    {
        var why = new Dictionary<string, int>(); int shown = 0;
        foreach (var ss in Zones.Strips.Values) foreach (var s in ss) for (int i = 0; i < s.Cols; i++)
        {
            var c = s.At(i, 0); if (c == null || c.Zone == Zone.None || c.Zone == Zone.Civic || c.B != null) continue; int j = i; while (j + 1 < s.Cols && s.At(j + 1, 0) is { } n && n.Zone == c.Zone && n.B == null) j++;
            int dep = 99; for (int k = i; k <= j; k++) { int d = 0; while (d < Strip.Rows && s.At(k, d) is { } x && x.Zone == c.Zone && x.B == null) d++; dep = Math.Min(dep, d); } var best = Lots.ByZone[(int)c.Zone].Select(d => (d, s: Score(d, c.C, s.E), bar: s.E.Hood?.Bar[(int)d] ?? 0, city: Demand[(int)d])).OrderByDescending(x => x.s).First();
            string key = $"{c.Zone} run {Math.Min(j - i + 1, 6)}{(j - i + 1 >= 6 ? "+" : "")} depth {dep}{(i == 0 || j == s.Cols - 1 ? " end" : "")} score {(best.s < 0.42f ? "LOW" : "ok")} hood {(best.bar < -0.45f ? "FULL" : "wants")}"; why[key] = why.GetValueOrDefault(key) + (j - i + 1);
            if (shown++ < 14) { var r1 = s.At(i, dep); var e0 = s.E; GD.Print($"      gap behind row {dep}: {(r1 == null ? "no plot" : r1.B != null ? $"{r1.B.Look} {r1.B.Spec.WidthCells}x{r1.B.Spec.DepthCells} on {r1.B.Edge?.Name}" : r1.Zone.ToString())}, plot at {c.C}, road {e0.C.At(0)} to {e0.C.At(e0.Length)} side {s.Side}, area {c.Area:0}"); GD.Print($"      gap {s.E.Name} cols {i}-{j} of {s.Cols}, {c.Zone}, depth {dep}, {best.d} score {best.s:0.00} bar {best.bar:0.00} city {best.city:0}, neighbours {s.At(i - 1, 0)?.B?.Look.ToString() ?? "-"} / {s.At(j + 1, 0)?.B?.Look.ToString() ?? "-"}, hood {s.E.Hood?.Name}"); } i = j;
        }
        foreach (var (k, v) in why.OrderByDescending(x => x.Value).Take(18)) GD.Print($"      {v,4} plots: {k}");
    }
}