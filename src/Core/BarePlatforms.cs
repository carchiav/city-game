using System;
using System.Linq;
using Godot;

namespace CityGame;

public partial class City
{
    /// <summary>Half of a platform beside a track without a station building (as Game draws it), and how far its outer edge is from the middle of the tracks.</summary>
    public const float BareHalf = 29, BareSide = 5.6f;
    /// <summary>Where such platforms can stand near this place on a track: as near as there is room for all of them on one piece of track, with no street, crossing or ramp under them. Without such a place they stay where they were asked for.</summary>
    public (RoadEdge e, float s) BareStop(RoadEdge e, float s)
    {
        if (BareHits(e, s) == 0) return (e, s); /* clear of every street: it stays exactly where it was put */ var best = (e, s); float least = BareBad(e, s) * 30; foreach (int way in new[] { 1, -1 })
        {
            var at = e; float q = s, gone = 0; int go = way; for (int guard = 0; guard < 12 && gone < 90; guard++)
            {
                float room = go > 0 ? at.Length - q : q; for (float d = guard == 0 ? 3 : 1; d < room && gone + d < 90; d += 3) { float x = q + d * go, cost = gone + d; if (cost >= least) break; cost += BareBad(at, x) * 30; if (cost < least) { least = cost; best = (at, x); } }
                gone += room; var n = go > 0 ? at.B : at.A; var t = go > 0 ? at.C.Dir(at.Length) : -at.C.Dir(0); var next = n.Edges.Where(o => o != at && o.T == at.T).Select(o => (o, dot: (o.A == n ? o.C.Dir(0) : -o.C.Dir(o.Length)).Dot(t))).Where(o => o.dot > 0.8f).OrderByDescending(o => o.dot).FirstOrDefault().o; if (next == null) break; go = next.A == n ? 1 : -1; at = next; q = go > 0 ? 0 : at.Length;
            }
        }
        return best;
    }
    /// <summary>How good a place is for them: places in a street, and how much of the platforms the piece of track is too short for; 0 is the best.</summary>
    int BareBad(RoadEdge t, float x) => BareHits(t, x) + (x < BareHalf || x > t.Length - BareHalf ? 1 + (int)(Math.Max(BareHalf - x, x + BareHalf - t.Length) / 4) : 0);
    /// <summary>How many places of such platforms, where Game draws them, have a street under them.</summary>
    public int BareHits(RoadEdge t, float x)
    {
        int bad = 0; x = Math.Clamp(x, Math.Min(30, t.Length / 2), Math.Max(t.Length - 30, t.Length / 2)); for (float q = Math.Max(0, x - BareHalf); q <= Math.Min(t.Length, x + BareHalf); q += 4) for (int side = -1; side <= 1; side += 2)
        {
            var p = t.C.Offset(q, side * BareSide); float y = t.HeightAt(q); foreach (var r in Net.EdgesIn(new Rect2(p, Vector2.Zero).Grow(4))) { if (r.T.IsSubway) continue; float k = r.C.Closest(p, out float d); if (d < r.Side + 1.2f && MathF.Abs(r.HeightAt(k) - y) < 4.5f) { bad++; break; } }
        }
        return bad;
    }
}