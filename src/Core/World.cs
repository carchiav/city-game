using System;
using System.Collections.Generic;
using Godot;

namespace CityGame;

/// <summary>World constants. Units are metres, Y is up, the map spans x,z in [0, Size).</summary>
public static class W
{
    public const float Size = 8192f;
    /// <summary>Terrain height samples: one every 4 m, 2049 x 2049.</summary>
    public const float HStep = 4f;
    public const int HN = 2049;
    /// <summary>Zone cell size (lots are whole multiples of this).</summary>
    public const float Cell = 8f;
    /// <summary>Simulation raster: 512 x 512 cells of 16 m (the SimCity 4 tile size).</summary>
    public const float SimCell = 16f;
    public const int SimN = 512;
    public const float Water = 0f;

    public static bool Inside(float x, float z, float margin = 0) => x >= margin && z >= margin && x < Size - margin && z < Size - margin;
    public static int SimIndex(float x, float z)
    {
        int cx = Math.Clamp((int)(x / SimCell), 0, SimN - 1), cz = Math.Clamp((int)(z / SimCell), 0, SimN - 1);
        return cz * SimN + cx;
    }
}

/// <summary>The ground. H[z * HN + x] is the height in metres at (x * 4, z * 4). Water surface is y = 0.</summary>
public sealed class HeightField
{
    public readonly float[] H = new float[W.HN * W.HN];

    /// <summary>Raised on the main thread after heights change. Rect is in sample indices.</summary>
    public event Action<Rect2I> Changed;

    public float At(int ix, int iz)
    {
        ix = Math.Clamp(ix, 0, W.HN - 1); iz = Math.Clamp(iz, 0, W.HN - 1);
        return H[iz * W.HN + ix];
    }

    /// <summary>Height exactly as the rendered triangles have it (quad split along the x+z diagonal).</summary>
    public float Sample(float x, float z)
    {
        float fx = Math.Clamp(x / W.HStep, 0, W.HN - 1.001f), fz = Math.Clamp(z / W.HStep, 0, W.HN - 1.001f);
        int ix = (int)fx, iz = (int)fz;
        float tx = fx - ix, tz = fz - iz;
        int i = iz * W.HN + ix;
        float h00 = H[i], h10 = H[i + 1], h01 = H[i + W.HN], h11 = H[i + W.HN + 1];
        if (tx + tz <= 1f) return h00 + (h10 - h00) * tx + (h01 - h00) * tz;
        return h11 + (h01 - h11) * (1 - tx) + (h10 - h11) * (1 - tz);
    }

    public Vector3 Normal(float x, float z)
    {
        const float d = 4f;
        return new Vector3(Sample(x - d, z) - Sample(x + d, z), 2 * d, Sample(x, z - d) - Sample(x, z + d)).Normalized();
    }

    public float Slope(float x, float z)
    {
        const float d = 4f;
        float gx = (Sample(x + d, z) - Sample(x - d, z)) / (2 * d), gz = (Sample(x, z + d) - Sample(x, z - d)) / (2 * d);
        return MathF.Sqrt(gx * gx + gz * gz);
    }

    public bool Raycast(Vector3 from, Vector3 dir, out Vector3 hit, float maxDist = 20000f)
    {
        hit = default;
        dir = dir.Normalized();
        float t = 0, step = 8f;
        if (from.Y > 600f && dir.Y < 0) t = (from.Y - 600f) / -dir.Y;
        float prevT = t;
        for (int i = 0; i < 4000 && t < maxDist; i++)
        {
            var p = from + dir * t;
            float d = p.Y - Math.Max(Sample(p.X, p.Z), W.Water);
            if (d <= 0)
            {
                float a = prevT, b = t;
                for (int k = 0; k < 18; k++)
                {
                    float m = (a + b) * 0.5f; var q = from + dir * m;
                    if (q.Y - Math.Max(Sample(q.X, q.Z), W.Water) <= 0) b = m; else a = m;
                }
                hit = from + dir * b;
                return W.Inside(hit.X, hit.Z);
            }
            prevT = t;
            step = Math.Clamp(d * 0.6f, 1.5f, 200f);
            t += step;
        }
        return false;
    }

    public void NotifyChanged(Rect2I rect) => Changed?.Invoke(rect);
}

public struct TreeInst
{
    public float X, Z;
    /// <summary>Overall height in metres.</summary>
    public float Height;
    public float Rot;
    /// <summary>Species index, 0..TreeField.Species-1.</summary>
    public byte Kind;
}

/// <summary>Every natural or planted tree, bucketed in 128 m chunks (64 x 64).</summary>
public sealed class TreeField
{
    public const int Species = 9; // 0 oak, 1 maple, 2 birch, 3 pine, 4 bush, 5 fan palm, 6 eucalyptus, 7 live oak, 8 chaparral
    public const float ChunkSize = 128f;
    public const int ChunkN = 64;
    public readonly List<TreeInst>[] Chunks = new List<TreeInst>[ChunkN * ChunkN];
    public event Action<int> ChunkChanged;

    public TreeField() { for (int i = 0; i < Chunks.Length; i++) Chunks[i] = new List<TreeInst>(); }

    public static int ChunkIndex(float x, float z) =>
        Math.Clamp((int)(z / ChunkSize), 0, ChunkN - 1) * ChunkN + Math.Clamp((int)(x / ChunkSize), 0, ChunkN - 1);

    public void Add(TreeInst t, bool notify = true)
    {
        int c = ChunkIndex(t.X, t.Z); if (t.Kind >= Species) t.Kind = 0; // never let one odd tree stop the forest from drawing
        Chunks[c].Add(t);
        if (notify) ChunkChanged?.Invoke(c);
    }

    /// <summary>Remove trees inside the bounds for which the test returns true. Returns the removed trees.</summary>
    public List<TreeInst> RemoveWhere(Rect2 bounds, Func<TreeInst, bool> test)
    {
        var removed = new List<TreeInst>();
        int x0 = Math.Clamp((int)(bounds.Position.X / ChunkSize), 0, ChunkN - 1), x1 = Math.Clamp((int)(bounds.End.X / ChunkSize), 0, ChunkN - 1);
        int z0 = Math.Clamp((int)(bounds.Position.Y / ChunkSize), 0, ChunkN - 1), z1 = Math.Clamp((int)(bounds.End.Y / ChunkSize), 0, ChunkN - 1);
        for (int cz = z0; cz <= z1; cz++)
            for (int cx = x0; cx <= x1; cx++)
            {
                int c = cz * ChunkN + cx; int before = removed.Count;
                Chunks[c].RemoveAll(t => { if (test(t)) { removed.Add(t); return true; } return false; });
                if (removed.Count != before) ChunkChanged?.Invoke(c);
            }
        return removed;
    }

    /// <summary>Whether a tree inside the bounds passes the test.</summary>
    public bool Any(Rect2 bounds, Func<TreeInst, bool> test)
    {
        int x0 = Math.Clamp((int)(bounds.Position.X / ChunkSize), 0, ChunkN - 1), x1 = Math.Clamp((int)(bounds.End.X / ChunkSize), 0, ChunkN - 1), z0 = Math.Clamp((int)(bounds.Position.Y / ChunkSize), 0, ChunkN - 1), z1 = Math.Clamp((int)(bounds.End.Y / ChunkSize), 0, ChunkN - 1);
        for (int z = z0; z <= z1; z++) for (int x = x0; x <= x1; x++) foreach (var t in Chunks[z * ChunkN + x]) if (test(t)) return true; return false;
    }

    public void Refresh(int chunk) => ChunkChanged?.Invoke(chunk);
    public int Total { get { int n = 0; foreach (var c in Chunks) n += c.Count; return n; } }
}
