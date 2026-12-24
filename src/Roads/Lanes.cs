using System;
using Godot;

namespace CityGame;

/// <summary>Where the lanes of a road run, including the turn pockets that open up before a junction. The road shader paints by the same numbers.</summary>
public static class Lanes
{
    public const float PocketLength = 40, Taper = 12;

    /// <summary>Whether traffic going this way has its own left-turn lane where the road ends.</summary>
    public static bool Pocket(RoadEdge e, int way)
    {
        if (!e.Has(way == 0 ? RoadOpt.TurnB : RoadOpt.TurnA) || !e.T.CanPocket || way == 1 && e.T.OneWay) return false; var n = way == 0 ? e.B : e.A;
        return n.Legs.Length > 2 && n.Shape == JunctionShape.Junction && e.Length - e.CutA - e.CutB > PocketLength + Taper + 6;
    }
    /// <summary>Lanes at the stop line, the pocket included.</summary>
    public static int AtLine(RoadEdge e, int way) => e.T.Lanes(way) + (Pocket(e, way) ? 1 : 0);

    /// <summary>How far to the right of the centre line a lane is, seen by its own traffic, d metres before the stop line. Lane 0 is the innermost; with a pocket open, -1 is the pocket.</summary>
    public static float Offset(RoadEdge e, int way, int lane, float d)
    {
        var t = e.T; int n = t.Lanes(way); float a = t.OneWay ? (lane - (n - 1) * 0.5f) * t.LaneW : t.MedianHalf + (lane + 0.5f) * t.LaneW;
        // Coming the other way, the pocket of the far side pushes this side's lanes out as well.
        if (!t.OneWay && !t.Divided && Pocket(e, 1 - way)) { float back = Math.Max(0, e.Length - e.CutA - e.CutB - d), k0 = Open(back); if (k0 > 0) { float w = 2 * t.Asphalt / (2 * n + 1), b = t.Asphalt - (n - lane - 0.5f) * w; a = Mathf.Lerp(a, b, k0); } }
        if (!Pocket(e, way)) return a; float k = Open(d); if (k <= 0) return lane < 0 ? (t.OneWay ? (0 - (n - 1) * 0.5f) * t.LaneW : t.MedianHalf + 0.5f * t.LaneW) : a;
        float w1 = t.OneWay ? 2 * t.Asphalt / (n + 1) : t.Divided ? (t.Asphalt - t.MedianHalf) / (n + 1) : 2 * t.Asphalt / (2 * n + 1), l = t.OneWay ? -t.Asphalt : t.Divided ? t.MedianHalf : -t.Asphalt + n * w1, at = l + (lane + 1.5f) * w1;
        if (lane < 0) a = t.OneWay ? (0 - (n - 1) * 0.5f) * t.LaneW : t.MedianHalf + 0.5f * t.LaneW; return Mathf.Lerp(a, at, k);
    }
    static float Open(float d) => 1 - Mathf.SmoothStep(PocketLength, PocketLength + Taper, d);
}
