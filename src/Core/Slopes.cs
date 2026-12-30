using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

public sealed partial class City
{
    /// <summary>The steepest the ground may be around anything built: 3 m on 4, about 37 degrees. Dug earth does not stand steeper.</summary>
    const float Steepest = 3f; public static int Evicted, StoodBack;
    /// <summary>
    /// Lays back slopes that are too steep after digging or filling, as far out as it takes. Ground under lots and roads stays as it is,
    /// and so does the water's edge. Only looks further where something is steep, so it costs nothing on flat land.
    /// </summary>
    public int Soften(Rect2I r, UndoStep u, bool builtOnly = false)
    {
        int x0 = Math.Max(1, r.Position.X), z0 = Math.Max(1, r.Position.Y), x1 = Math.Min(W.HN - 2, r.End.X), z1 = Math.Min(W.HN - 2, r.End.Y), N = W.HN; if (x1 <= x0 || z1 <= z0) return 0;
        var H = Hf.H; var open = new Queue<int>(); for (int z = z0; z < z1; z++) for (int x = x0; x < x1; x++) { int i = z * N + x; if (MathF.Abs(H[i] - H[i + 1]) > Steepest + 0.05f || MathF.Abs(H[i] - H[i + N]) > Steepest + 0.05f) open.Enqueue(i); }
        if (open.Count == 0) return 0; u?.Heights.Save(Hf, x0, z0, x1, z1); var firm = new Dictionary<int, bool>(); var caps = new Dictionary<int, float>(); float Cap(int i) => caps.TryGetValue(i, out float t) ? t : caps[i] = RoadTop(new Vector2(i % N, i / N) * W.HStep); var waits = new HashSet<int>(open); var moved = new HashSet<int>(); int left = 60 * open.Count + 20000; int[] way = { 1, -1, N, -N };
        while (open.Count > 0 && left-- > 0)
        {
            int i = open.Dequeue(); waits.Remove(i); foreach (int d in way)
            {
                int j = i + d; float diff = H[i] - H[j], over = MathF.Abs(diff) - Steepest; if (over < 0.05f) continue; bool a = Firm(i) || diff < 0 && H[i] + over > Cap(i), b = Firm(j) || diff > 0 && H[j] + over > Cap(j); /* and nothing is filled up over the edge of a road */ if (a && b) continue; float s = MathF.Sign(diff) * over; if (a) { H[j] += s; moved.Add(j); } else if (b) { H[i] -= s; moved.Add(i); } else { H[i] -= s * 0.5f; H[j] += s * 0.5f; moved.Add(i); moved.Add(j); }
                foreach (int q in new[] { i, j }) { if (waits.Add(q)) open.Enqueue(q); foreach (int e in way) if (In(q + e) && waits.Add(q + e)) open.Enqueue(q + e); }
            }
        }
        if (moved.Count > 0) { int a0 = moved.Min(i => i % N), a1 = moved.Max(i => i % N), b0 = moved.Min(i => i / N), b1 = moved.Max(i => i / N); Hf.NotifyChanged(new Rect2I(a0, b0, a1 - a0 + 1, b1 - b0 + 1)); } return moved.Count;
        bool In(int i) { int x = i % N, z = i / N; return x >= x0 && x <= x1 && z >= z0 && z <= z1; }
        bool Firm(int i)
        {
            if (firm.TryGetValue(i, out bool f)) return f; int x = i % N, z = i / N; var p = new Vector2(x * 4, z * 4); f = x <= x0 || z <= z0 || x >= x1 || z >= z1 || H[i] < W.Water + 0.4f; var box = new Rect2(p, Vector2.Zero);
            if (!f) foreach (var net in new[] { Net, Rail }) { foreach (var e in net.EdgesIn(box.Grow(4))) { if (e.T.IsSubway) continue; float s = e.C.Closest(p, out float d); if (d < e.Side + 2.9f && !e.BridgeAt(s)) { f = true; break; } } if (f) break; }
            if (!f) foreach (var b in BuildingsIn(box.Grow(4))) if (DistOut(b.Ground, p) < 2.9f) { f = true; break; }
            if (!f && builtOnly) f = !Net.EdgesIn(box.Grow(48)).Any() && !BuildingsIn(box.Grow(48)).Any(); return firm[i] = f;
        }
    }
    /// <summary>The highest the ground may be here without coming up through a road or the tracks.</summary>
    float RoadTop(Vector2 p) { float top = 1e9f; var box = new Rect2(p, Vector2.Zero).Grow(6); foreach (var net in new[] { Net, Rail }) foreach (var e in net.EdgesIn(box)) { if (e.T.IsSubway) continue; float s = e.C.Closest(p, out float d); top = Math.Min(top, RoadPlanner.Most(e, s, d)); } return top; }
    /// <summary>The level ground of something big stays when it is gone, with a bare step all around. The step is spread out into a gentle slope that grass can grow on. Roads and other lots keep their ground.</summary>
    void Settle(Building b, UndoStep u)
    {
        if (MathF.Max(b.Width, b.Ground[0].DistanceTo(b.Ground[3])) < 36) return; const float Far = 26; var box = b.Box.Grow(Far + 4); int N = W.HN, x0 = Math.Max(1, (int)(box.Position.X / W.HStep)), z0 = Math.Max(1, (int)(box.Position.Y / W.HStep)), x1 = Math.Min(N - 2, (int)(box.End.X / W.HStep) + 1), z1 = Math.Min(N - 2, (int)(box.End.Y / W.HStep) + 1), w = x1 - x0 + 1, h = z1 - z0 + 1; if (w < 3 || h < 3) return;
        var H = Hf.H; u?.Heights.Save(Hf, x0, z0, x1, z1); var roads = Net.EdgesIn(box).Concat(Rail.EdgesIn(box)).Where(e => !e.T.IsSubway).ToArray(); var lots = BuildingsIn(box).Where(o => o != b).ToArray(); var loose = new float[w * h]; var next = new float[w * h];
        for (int z = 0; z < h; z++) for (int x = 0; x < w; x++)
        {
            var p = new Vector2(x + x0, z + z0) * W.HStep; float d = DistOut(b.Ground, p); if (x == 0 || z == 0 || x == w - 1 || z == h - 1 || d > Far || H[(z + z0) * N + x + x0] < W.Water + 0.4f || lots.Any(o => DistOut(o.Ground, p) < 2.9f)) continue;
            if (!roads.Any(e => { float s = e.C.Closest(p, out float q); return q < e.Side + 4.4f && !e.BridgeAt(s); })) loose[z * w + x] = 0.5f * Math.Min(1, (Far - d) / 12);
        }
        for (int k = 0; k < 40; k++)
        {
            for (int z = 1; z < h - 1; z++) for (int x = 1; x < w - 1; x++) { int i = (z + z0) * N + x + x0; next[z * w + x] = H[i] + ((H[i - 1] + H[i + 1] + H[i - N] + H[i + N]) * 0.25f - H[i]) * loose[z * w + x]; }
            for (int z = 1; z < h - 1; z++) for (int x = 1; x < w - 1; x++) H[(z + z0) * N + x + x0] = next[z * w + x];
        }
        Hf.NotifyChanged(new Rect2I(x0, z0, w, h));
    }
    /// <summary>The curve in which two streets meet at a corner lies where a lot may have held up the ground. It goes down under the asphalt there, as it does under every road.</summary>
    internal void UnderCurve(RoadNode n, UndoStep u)
    {
        if (n.Shape != JunctionShape.Bend || n.Legs.Length != 2) return; var c = RoadMesher.BendArc(n, out var from, out var to); float half = from.E.T.Half, y0 = from.Y(from.Cut), y1 = to.Y(to.Cut), pad = W.HStep + 0.5f; if (from.E.BridgeAt(from.AtStart ? from.Cut : from.E.Length - from.Cut) || to.E.BridgeAt(to.AtStart ? to.Cut : to.E.Length - to.Cut)) return;
        var b = c.Bounds(half + pad); int x0 = Math.Clamp((int)(b.Position.X / W.HStep), 0, W.HN - 1), z0 = Math.Clamp((int)(b.Position.Y / W.HStep), 0, W.HN - 1), x1 = Math.Clamp((int)(b.End.X / W.HStep) + 1, 0, W.HN - 1), z1 = Math.Clamp((int)(b.End.Y / W.HStep) + 1, 0, W.HN - 1); u?.Heights.Save(Hf, x0, z0, x1, z1);
        for (int z = z0; z <= z1; z++) for (int x = x0; x <= x1; x++) { float s = c.Closest(new Vector2(x, z) * W.HStep, out float d), out1 = d - half; if (out1 >= pad) continue; float y = Mathf.Lerp(y0, y1, s / c.Length) - 0.2f; ref float h = ref Hf.H[z * W.HN + x]; h = Math.Min(h, out1 <= 0 ? y : y + 0.1f + 0.2f * out1 / (pad + 0.1f - out1)); }
        if (u != null) Hf.NotifyChanged(new Rect2I(x0, z0, x1 - x0 + 1, z1 - z0 + 1));
    }
    /// <summary>
    /// The ground may lie lower than a lot, whose edge is a wall that reaches down to it, but not higher, or earth and grass come up through the paving. Between neighbors at
    /// different heights it goes by the lower one, and beside a street that climbs past a lot by the lot: the pavement has a wall too. Only ever digs. Gives the number of points moved.
    /// </summary>
    internal int UnderLots(Rect2I r, Building more = null)
    {
        int x0 = Math.Max(0, r.Position.X), z0 = Math.Max(0, r.Position.Y), x1 = Math.Min(W.HN, r.End.X) - 1, z1 = Math.Min(W.HN, r.End.Y) - 1; if (x1 < x0 || z1 < z0) return 0; const float Far = 14;
        var all = BuildingsIn(new Rect2(x0 * W.HStep, z0 * W.HStep, (x1 - x0) * W.HStep, (z1 - z0) * W.HStep).Grow(Far)).Append(more); if (z1 - z0 < 1000) return Dig(all, z0, z1);
        // A whole map: strips of it side by side, each through the same buildings in the same order.
        var list = all.ToList(); var dug = new int[Fast.Parts]; Fast.InParts(z1 - z0 + 1, (k, from, to) => dug[k] = Dig(list, z0 + from, z0 + to - 1)); return dug.Sum();
        int Dig(IEnumerable<Building> blds, int z0, int z1) { int n = 0; foreach (var b in blds)
        {
            if (b == null) continue; var g = b.Box.Grow(Far); float flat = b.Y - 0.1f, low = flat + Terraces.Span(b.Spec).low; bool hill = Terraces.Of(b.Look) != null; for (int z = Math.Max(z0, (int)(g.Position.Y / W.HStep)); z <= Math.Min(z1, (int)(g.End.Y / W.HStep) + 1); z++) for (int x = Math.Max(x0, (int)(g.Position.X / W.HStep)); x <= Math.Min(x1, (int)(g.End.X / W.HStep) + 1); x++)
            {
                ref float h = ref Hf.H[z * W.HN + x]; if (h < low + 0.02f) continue; var p = new Vector2(x, z) * W.HStep; float d = DistOut(b.Ground, p); if (d > Far) continue; float y = hill ? Terraces.Under(b, p) : flat, most = y + Math.Max(0, d - 2.9f) * 0.55f; if (h < most + 0.02f) continue; most = Math.Max(most, Footing(p)); if (h < most + 0.02f) continue; h = most; n++;
            }
        }
        return n; }
        // As deep as the wall of the pavement goes, and a little less.
        float Footing(Vector2 p) { float y = -1e9f; foreach (var net in new[] { Net, Rail }) foreach (var e in net.EdgesIn(new Rect2(p, Vector2.Zero).Grow(5))) { if (e.T.IsSubway) continue; float s = e.C.Closest(p, out float d); if (d < e.T.Half + 4.5f && !e.BridgeAt(s)) y = Math.Max(y, e.HeightAt(s) - (e.T.IsPath ? 0.3f : e.T.IsRail ? 0.7f : 1.1f)); } return y; }
    }
    /// <summary>Whether a road or a ramp runs through this piece of ground. grown: a building that stands already, so roads high above it don't matter.</summary>
    public bool RoadThrough(Vector2[] q, float y = 0, bool grown = false)
    {
        var box = Poly.Bounds(q); foreach (var net in new[] { Net, Rail }) foreach (var e in net.EdgesIn(box)) { if (e.T.IsSubway || e.T.IsPath) continue; float w = Math.Max(0, e.T.Half - 1.4f); for (float s = 0; s <= e.Length; s += 3) { if (e.BridgeAt(s) && grown && e.HeightAt(s) > y + 5) continue; if (Poly.Contains(q, e.C.At(s), -0.3f) || Poly.Contains(q, e.C.Offset(s, w), -0.3f) || Poly.Contains(q, e.C.Offset(s, -w), -0.3f)) return true; } } return false;
    }
    /// <summary>The road this one would lie in if it were made this wide; null when there is room.</summary>
    RoadEdge InTheWay(RoadEdge e, RoadType t, float from = 0, float to = 1e9f)
    {
        var half = OtherHalf(e); for (float s = Math.Max(from, e.CutA + 2); s < Math.Min(to, e.Length - e.CutB - 2); s += 4) { var p = e.C.At(s); foreach (var o in Net.EdgesIn(new Rect2(p, Vector2.Zero).Grow(t.Half))) { if (o == e || o.T.IsPath || half.Contains(o) || o.A == e.A || o.A == e.B || o.B == e.A || o.B == e.B) continue; float q = o.C.Closest(p, out float d); if (d < t.Half + o.T.Half - 1 && d > e.T.Half + o.T.Half - 1 && MathF.Abs(o.HeightAt(q) - e.HeightAt(s)) < 4.5f) return o; } }
        return null;
    }
}