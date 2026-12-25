using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

public sealed partial class City
{
    /// <summary>The steepest the ground may be around anything built: 3 m on 4, about 37 degrees. Dug earth does not stand steeper.</summary>
    const float Steepest = 3f; public static int Evicted;
    /// <summary>
    /// Lays back slopes that are too steep after digging or filling, as far out as it takes. Ground under lots and roads stays as it is,
    /// and so does the water's edge. Only looks further where something is steep, so it costs nothing on flat land.
    /// </summary>
    public int Soften(Rect2I r, UndoStep u, bool builtOnly = false)
    {
        int x0 = Math.Max(1, r.Position.X), z0 = Math.Max(1, r.Position.Y), x1 = Math.Min(W.HN - 2, r.End.X), z1 = Math.Min(W.HN - 2, r.End.Y), N = W.HN; if (x1 <= x0 || z1 <= z0) return 0;
        var H = Hf.H; var open = new Queue<int>(); for (int z = z0; z < z1; z++) for (int x = x0; x < x1; x++) { int i = z * N + x; if (MathF.Abs(H[i] - H[i + 1]) > Steepest + 0.05f || MathF.Abs(H[i] - H[i + N]) > Steepest + 0.05f) open.Enqueue(i); }
        if (open.Count == 0) return 0; u?.Heights.Save(Hf, x0, z0, x1, z1); var firm = new Dictionary<int, bool>(); var waits = new HashSet<int>(open); var moved = new HashSet<int>(); int left = 60 * open.Count + 20000; int[] way = { 1, -1, N, -N };
        while (open.Count > 0 && left-- > 0)
        {
            int i = open.Dequeue(); waits.Remove(i); foreach (int d in way)
            {
                int j = i + d; float diff = H[i] - H[j], over = MathF.Abs(diff) - Steepest; if (over < 0.05f) continue; bool a = Firm(i), b = Firm(j); if (a && b) continue; float s = MathF.Sign(diff) * over; if (a) { H[j] += s; moved.Add(j); } else if (b) { H[i] -= s; moved.Add(i); } else { H[i] -= s * 0.5f; H[j] += s * 0.5f; moved.Add(i); moved.Add(j); }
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
    /// <summary>Whether a road or a ramp runs through this piece of ground. grown: a building that stands already, so roads high above it don't matter.</summary>
    public bool RoadThrough(Vector2[] q, float y = 0, bool grown = false)
    {
        var box = Poly.Bounds(q); foreach (var net in new[] { Net, Rail }) foreach (var e in net.EdgesIn(box)) { if (e.T.IsSubway || e.T.IsPath) continue; float w = Math.Max(0, e.T.Half - 1.4f); for (float s = 0; s <= e.Length; s += 3) { if (e.BridgeAt(s) && grown && e.HeightAt(s) > y + 5) continue; if (Poly.Contains(q, e.C.At(s), -0.3f) || Poly.Contains(q, e.C.Offset(s, w), -0.3f) || Poly.Contains(q, e.C.Offset(s, -w), -0.3f)) return true; } } return false;
    }
    /// <summary>The road this one would lie in if it were made this wide; null when there is room.</summary>
    RoadEdge InTheWay(RoadEdge e, RoadType t)
    {
        for (float s = e.CutA + 2; s < e.Length - e.CutB - 2; s += 4) { var p = e.C.At(s); foreach (var o in Net.EdgesIn(new Rect2(p, Vector2.Zero).Grow(t.Half))) { if (o == e || o.T.IsPath || o.A == e.A || o.A == e.B || o.B == e.A || o.B == e.B) continue; float q = o.C.Closest(p, out float d); if (d < t.Half + o.T.Half - 1 && d > e.T.Half + o.T.Half - 1 && MathF.Abs(o.HeightAt(q) - e.HeightAt(s)) < 4.5f) return o; } }
        return null;
    }
}