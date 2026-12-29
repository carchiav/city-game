using System;
using System.Collections.Generic;
using Godot;

namespace CityGame;

/// <summary>
/// The size of the world. Units are metres, Y is up. The land is bought in tiles of 4096 m; the city lies in the smallest square of tiles
/// that holds all it owns, x and z in [0, Size). The corner of that square is always at 0: when land is added to the west or the north,
/// everything in the city moves over (SaveGame.Grow). TX and TZ say where the corner lies, counted in tiles from the corner of the first map.
/// </summary>
public static class W
{
    /// <summary>One piece of land for sale, a quarter of the first map; and that first map, two by two pieces.</summary>
    public const float Tile = 4096f, Home = 8192f; public const int TileN = 1024, HomeN = 2049;
    /// <summary>Tiles along one side of the square.</summary>
    public static int Tiles { get; private set; } = 2;
    public static int TX { get; private set; } public static int TZ { get; private set; }
    static bool[] _own = { true, true, true, true }; static bool _all = true;
    public static float Size { get; private set; } = 8192f;
    /// <summary>Terrain height samples: one every 4 m, 2049 x 2049 on the first map.</summary>
    public const float HStep = 4f;
    public static int HN { get; private set; } = 2049;
    /// <summary>Zone cell size (lots are whole multiples of this).</summary>
    public const float Cell = 8f;
    /// <summary>Simulation raster: cells of 16 m (the SimCity 4 tile size), 512 x 512 on the first map.</summary>
    public const float SimCell = 16f;
    public static int SimN { get; private set; } = 512;
    public const float Water = 0f;

    /// <summary>Sets the square and which of its tiles belong to the city. Only before a city is made or read: every map in it takes its size from here.</summary>
    public static void Set(int tiles, int tx, int tz, bool[] own)
    {
        Tiles = tiles; TX = tx; TZ = tz; _own = own; _all = Array.TrueForAll(own, x => x); Size = tiles * Tile; HN = tiles * TileN + 1; SimN = tiles * 256;
    }
    public static void Reset() => Set(2, 0, 0, new[] { true, true, true, true });
    /// <summary>The square as it stands, to go back to when a city cannot be opened.</summary>
    public static (int tiles, int tx, int tz, bool[] own) Now => (Tiles, TX, TZ, _own);
    public static bool Owned(int x, int z) => x >= 0 && z >= 0 && x < Tiles && z < Tiles && _own[z * Tiles + x];
    public static bool OwnedAt(float x, float z) => Owned((int)MathF.Floor(x / Tile), (int)MathF.Floor(z / Tile));
    public static int OwnedCount { get { int n = 0; foreach (bool b in _own) if (b) n++; return n; } }

    /// <summary>The metres from the corner of the first map to the corner of the square. Noise that belongs to a place counts from there, so nothing changes when the city moves over.</summary>
    public static Vector2 Origin => new(TX * Tile, TZ * Tile);

    /// <summary>The longest side the land may have. Every tile costs about 60 MB of memory, owned or not, once it lies inside the square.</summary>
    public static int Most { get; } = (int)(GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / (1L << 30)) switch { >= 44 => 18, >= 22 => 10, >= 11 => 6, _ => 4 };
    /// <summary>The smallest square around land that is owned and land that is added. Everything counts in tiles; "more" from the corner of the square as it is.</summary>
    public static (int tiles, int tx, int tz, bool[] own) Frame(int n, int tx, int tz, bool[] own, IEnumerable<(int x, int z)> more)
    {
        if (more == null) return (n, tx, tz, own); var all = new HashSet<(int x, int z)>(more); for (int i = 0; i < own.Length; i++) if (own[i]) all.Add((i % n, i / n));
        int x0 = int.MaxValue, z0 = int.MaxValue, x1 = int.MinValue, z1 = int.MinValue; foreach (var (x, z) in all) { x0 = Math.Min(x0, x); z0 = Math.Min(z0, z); x1 = Math.Max(x1, x); z1 = Math.Max(z1, z); }
        int m = Math.Max(x1 - x0, z1 - z0) + 1; var o = new bool[m * m]; foreach (var (x, z) in all) o[(z - z0) * m + x - x0] = true; return (m, tx + x0, tz + z0, o);
    }

    /// <summary>Whether a spot is on land of the city, and at least so many metres from where it ends. A negative margin allows that much beyond.</summary>
    public static bool Inside(float x, float z, float margin = 0)
    {
        if (!(x >= margin && z >= margin && x < Size - margin && z < Size - margin)) return false; if (_all) return true; if (margin == 0) return OwnedAt(x, z);
        bool a = OwnedAt(x - margin, z - margin), b = OwnedAt(x + margin, z - margin), c = OwnedAt(x - margin, z + margin), d = OwnedAt(x + margin, z + margin); return margin > 0 ? a && b && c && d : a || b || c || d;
    }
    /// <summary>Pulls a point onto the end of the land when it is closer than that.</summary>
    public static Vector2 ToBorder(Vector2 q, float reach)
    {
        if (q.X < reach) q.X = 0; if (q.Y < reach) q.Y = 0; if (q.X > Size - reach) q.X = Size; if (q.Y > Size - reach) q.Y = Size; if (_all) return q;
        float lx = MathF.Round(q.X / Tile) * Tile, lz = MathF.Round(q.Y / Tile) * Tile; int cx = (int)MathF.Floor(q.X / Tile), cz = (int)MathF.Floor(q.Y / Tile), ix = (int)MathF.Round(q.X / Tile), iz = (int)MathF.Round(q.Y / Tile);
        if (MathF.Abs(q.X - lx) < reach && Owned(ix - 1, cz) != Owned(ix, cz)) q.X = lx; if (MathF.Abs(q.Y - lz) < reach && Owned(cx, iz - 1) != Owned(cx, iz)) q.Y = lz; return q;
    }
    public static int SimIndex(float x, float z)
    {
        int n = SimN, cx = Math.Clamp((int)(x / SimCell), 0, n - 1), cz = Math.Clamp((int)(z / SimCell), 0, n - 1);
        return cz * n + cx;
    }
}
/// <summary>The ground. H[z * HN + x] is the height in metres at (x * 4, z * 4). Water surface is y = 0.</summary>
public sealed class HeightField
{
    public readonly int N = W.HN; public readonly float[] H = new float[W.HN * W.HN];

    /// <summary>Raised on the main thread after heights change. Rect is in sample indices.</summary>
    public event Action<Rect2I> Changed;

    public float At(int ix, int iz)
    {
        ix = Math.Clamp(ix, 0, N - 1); iz = Math.Clamp(iz, 0, N - 1);
        return H[iz * N + ix];
    }

    /// <summary>Height exactly as the rendered triangles have it (quad split along the x+z diagonal).</summary>
    public float Sample(float x, float z)
    {
        float fx = Math.Clamp(x / W.HStep, 0, N - 1.001f), fz = Math.Clamp(z / W.HStep, 0, N - 1.001f);
        int ix = (int)fx, iz = (int)fz;
        float tx = fx - ix, tz = fz - iz;
        int i = iz * N + ix;
        float h00 = H[i], h10 = H[i + 1], h01 = H[i + N], h11 = H[i + N + 1];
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

    public bool Raycast(Vector3 from, Vector3 dir, out Vector3 hit, float maxDist = 60000f)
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

/// <summary>Every natural or planted tree, bucketed in 128 m chunks (64 x 64 on the first map).</summary>
public sealed class TreeField
{
    public const int Species = 9; // 0 oak, 1 maple, 2 birch, 3 pine, 4 bush, 5 fan palm, 6 eucalyptus, 7 live oak, 8 chaparral
    public const float ChunkSize = 128f;
    public static int ChunkN => W.Tiles * 32;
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
