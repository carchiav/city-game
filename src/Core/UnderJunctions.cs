using System;
using System.Collections.Generic;
using Godot;

namespace CityGame;

/// <summary>
/// The ground under a junction. Conform works from the middle lines of the roads, and between two of them, in the wide corners of a junction on a slope, nothing told the land how high the asphalt lies there: it came up through it.
/// </summary>
public static class UnderJunctions
{
    const float Below = 0.06f;
    /// <summary>For the test: as it was before 7.1.</summary>
    public static bool Off;
    /// <summary>Lowers the ground wherever it lies over the asphalt of one of these junctions. It never raises anything.</summary>
    public static int Clear(HeightField hf, IEnumerable<RoadNode> nodes, int x0, int z0, int x1, int z1)
    {
        if (Off) return 0; int spots = 0; var seen = new HashSet<int>();
        foreach (var n in nodes)
        {
            if (n.Legs.Length < 2 || n.Shape == JunctionShape.Through || !seen.Add(n.Id) || OnBridge(n)) continue;
            var b = new RoadBuf { Far = true }; RoadMesher.Node(b, n);
            // Lowering one spot can uncover the next one, so a few rounds.
            for (int round = 0; round < 4; round++)
            {
                int before = spots; for (int i = 0; i < b.I.Count; i += 3)
                {
                    if (b.Uv2[b.I[i]].X != RoadMesher.SPlain) continue; Vector3 p = b.P[b.I[i]], q = b.P[b.I[i + 1]] - p, w = b.P[b.I[i + 2]] - p; float size = MathF.Abs(q.Cross(w).Y) / 2; if (size < 0.05f) continue;
                    int parts = Math.Clamp((int)(MathF.Sqrt(size) / 1.2f), 1, 16); for (int s = 0; s <= parts; s++) for (int t = 0; t <= parts - s; t++) if (Press(hf, p + q * (s / (float)parts) + w * (t / (float)parts), x0, z0, x1, z1)) spots++;
                }
                if (spots == before) break;
            }
        }
        return spots;
    }
    static bool OnBridge(RoadNode n) { foreach (var l in n.Legs) if (l.E.BridgeAt(l.AtStart ? 0.5f : l.E.Length - 0.5f)) return true; return false; }
    static bool Press(HeightField hf, Vector3 v, int x0, int z0, int x1, int z1)
    {
        float up = hf.Sample(v.X, v.Z) - (v.Y - Below); if (up <= 0.005f) return false; int ix = (int)(v.X / W.HStep), iz = (int)(v.Z / W.HStep); if (ix < x0 || iz < z0 || ix + 1 > x1 || iz + 1 > z1) return false;
        float tx = v.X / W.HStep - ix, tz = v.Z / W.HStep - iz; void Low(int x, int z, float part) { if (part > 0.02f) hf.H[z * W.HN + x] -= up; } Low(ix, iz, (1 - tx) * (1 - tz)); Low(ix + 1, iz, tx * (1 - tz)); Low(ix, iz + 1, (1 - tx) * tz); Low(ix + 1, iz + 1, tx * tz); return true;
    }
}