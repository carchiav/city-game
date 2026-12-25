using System;
using Godot;

namespace CityGame;

/// <summary>
/// The strip of land right outside the square the city's ground is kept in, sample by sample like that ground: heights, hollows and the shade under trees.
/// It is drawn by the same patches, so nobody sees where the map ends. Only to look at: nothing can be built on it and it is never saved.
/// </summary>
public sealed class Apron
{
    /// <summary>How far out it is drawn, in samples and in metres; and how far out there are heights, because hollows look 32 samples around.</summary>
    public const int Quads = 128, R = 160; public const float Deep = Quads * W.HStep;
    public readonly HeightField Hf; public readonly FarLand Land; public readonly float[] H; public readonly byte[] Hollow, Cover; readonly int _n = W.HN, _w = W.HN + 2 * R; readonly float[][] _edge = new float[4][];
    /// <summary>Heights of the country around on a coarse square grid, and the corner and size of that square in metres.</summary>
    public float[] Far; public const int FarN = 512; public Vector4 Box;
    /// <summary>Takes the picture of where woods stand out there, and how many metres outside the last real trees stand.</summary>
    public Action<Texture2D, float> Paint;

    public Apron(HeightField hf, FarLand land)
    {
        Hf = hf; Land = land; int n = 2 * R * _w + 2 * R * _n; H = new float[n]; Hollow = new byte[n]; Cover = new byte[n]; Array.Fill(Hollow, (byte)127); land.Skirt(this);
        for (int s = 0; s < 4; s++) { _edge[s] = new float[_n]; for (int i = 0; i < _n; i++) _edge[s][i] = hf.H[EdgeAt(s, i)]; }
    }
    int EdgeAt(int side, int i) => side switch { 0 => i, 1 => (_n - 1) * _n + i, 2 => i * _n, _ => i * _n + _n - 1 };

    public bool Out(int x, int z) => (uint)x >= (uint)_n || (uint)z >= (uint)_n;
    /// <summary>The place of a sample outside the square in the lists here: the rows north, those south, then the ends of the rows west and east.</summary>
    public int Index(int x, int z) => z < 0 ? (z + R) * _w + x + R : z >= _n ? (z - _n + R) * _w + x + R : x < 0 ? 2 * R * _w + z * R + x + R : 2 * R * _w + (_n + z) * R + x - _n;
    /// <summary>Height of a sample, in the square or around it.</summary>
    public float this[int x, int z] { get { if (!Out(x, z)) return Hf.H[z * _n + x]; x = Math.Clamp(x, -R, _n - 1 + R); z = Math.Clamp(z, -R, _n - 1 + R); return Out(x, z) ? H[Index(x, z)] : Hf.H[z * _n + x]; } }
    /// <summary>Height as the triangles have it, like HeightField.Sample.</summary>
    public float Sample(float x, float z)
    {
        if (x >= 0 && z >= 0 && x < W.Size && z < W.Size) return Hf.Sample(x, z); float fx = x / W.HStep, fz = z / W.HStep; int ix = (int)MathF.Floor(fx), iz = (int)MathF.Floor(fz); float tx = fx - ix, tz = fz - iz, b = this[ix + 1, iz], c = this[ix, iz + 1];
        if (tx + tz <= 1) { float a = this[ix, iz]; return a + (b - a) * tx + (c - a) * tz; } float d = this[ix + 1, iz + 1]; return d + (c - d) * (1 - tx) + (b - d) * (1 - tz);
    }
    public Vector3 Normal(float x, float z) { const float d = 4; return new Vector3(Sample(x - d, z) - Sample(x + d, z), 2 * d, Sample(x, z - d) - Sample(x, z + d)).Normalized(); }

    /// <summary>When the ground at the edge is dug or filled, for a road that leaves the map, the strip outside goes along and comes back to its own height over 60 m. Says whether that happened.</summary>
    public bool Follow(Rect2I r)
    {
        bool any = false; const int reach = 15; for (int s = 0; s < 4; s++)
        {
            bool alongX = s < 2; int line = s is 0 or 2 ? 0 : _n - 1; if (alongX ? r.Position.Y > line || r.End.Y <= line : r.Position.X > line || r.End.X <= line) continue;
            for (int i = Math.Max(0, alongX ? r.Position.X : r.Position.Y); i < Math.Min(_n, alongX ? r.End.X : r.End.Y); i++)
            {
                float now = Hf.H[EdgeAt(s, i)], by = now - _edge[s][i]; if (by == 0) continue; _edge[s][i] = now; any = true;
                for (int d = 1; d < reach; d++) { int o = line == 0 ? -d : line + d; H[alongX ? Index(i, o) : Index(o, i)] += by * (1 - EnvNoise.Smooth(0, reach, d)); }
                if (alongX && (i == 0 || i == _n - 1)) for (int a = 1; a < reach; a++) for (int d = 1; d < reach; d++) { float q = MathF.Sqrt(a * a + d * d); if (q < reach) H[Index(i == 0 ? -a : i + a, line == 0 ? -d : line + d)] += by * (1 - EnvNoise.Smooth(0, reach, q)); }
            }
        }
        return any;
    }
}
