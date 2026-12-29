using System;
using System.IO;
using System.IO.Compression;
using Godot;

namespace CityGame;

/// <summary>
/// Real land, read from a file in the game: a height every 16 m, water with its bed. Heights come from the U.S. Geological Survey, the shoreline from OpenStreetMap (assets/land/README.txt).
/// Coordinates count from the corner of the first map, as in FarLand. That map holds downtown San Diego, the bay and Coronado; the file reaches from Oceanside to the border.
/// How such a file is made: _engine/work/san diego/tool, LandFile.cs. North is up, which is towards smaller Z, and nothing is scaled.
/// </summary>
public sealed class RealLand
{
    static RealLand _one; static readonly object _lock = new(); readonly short[] _y; readonly int _n; readonly float _step, _x0, _z0;
    /// <summary>The land around San Diego; read once, when it is first needed.</summary>
    public static RealLand SanDiego { get { lock (_lock) return _one ??= new RealLand("res://assets/land/san-diego.land"); } }
    /// <summary>The tiles the city of San Diego and its neighbors lie on, counted from the first map: from x and z on, so many each way.</summary>
    public static readonly (int x, int z, int nx, int nz) County = (-5, -13, 12, 18);

    RealLand(string path)
    {
        var all = Godot.FileAccess.GetFileAsBytes(path); if (all.Length < 32) throw new FileNotFoundException("The file with the real land is missing: " + path); using var r = new BinaryReader(new MemoryStream(all)); if (new string(r.ReadChars(5)) != "LAND1") throw new InvalidDataException("Not a land file: " + path); _n = r.ReadInt32(); _step = r.ReadInt32(); _x0 = r.ReadInt32() * W.Tile; _z0 = r.ReadInt32() * W.Tile;
        using var z = new BrotliStream(r.BaseStream, CompressionMode.Decompress); var hi = new byte[_n * _n]; var lo = new byte[_n * _n]; z.ReadExactly(hi); z.ReadExactly(lo); _y = new short[_n * _n];
        // every height is kept as the difference to what its three neighbors suggest
        for (int j = 0; j < _n; j++) for (int i = 0; i < _n; i++) { int k = j * _n + i, v = hi[k] << 8 | lo[k], e = v >> 1 ^ -(v & 1); _y[k] = (short)(e + (i == 0 ? j == 0 ? 0 : _y[k - _n] : j == 0 ? _y[k - 1] : _y[k - 1] + _y[k - _n] - _y[k - _n - 1])); }
    }

    /// <summary>The same city with all the land from Oceanside to the border of Imperial Beach.</summary>
    public static City Whole(City c) { var (x, z, nx, nz) = County; var more = new System.Collections.Generic.List<(int, int)>(); for (int j = 0; j < nz; j++) for (int i = 0; i < nx; i++) if (!W.Owned(x + i - W.TX, z + j - W.TZ)) more.Add((x + i - W.TX, z + j - W.TZ)); return SaveGame.Grow(c, more)(); }

    float Y(int i, int j) => _y[Math.Clamp(j, 0, _n - 1) * _n + Math.Clamp(i, 0, _n - 1)] * 0.1f;
    static float Curve(float a, float b, float c, float d, float t) => b + 0.5f * t * (c - a + t * (2 * a - 5 * b + 4 * c - d + t * (3 * (b - c) + d - a)));

    /// <summary>Height in metres, on a smooth curve through the heights in the file. Beyond the file its edge goes on.</summary>
    public float At(float x, float z)
    {
        float u = (x - _x0) / _step, v = (z - _z0) / _step; int i = (int)MathF.Floor(u), j = (int)MathF.Floor(v); u -= i; v -= j; Span<float> r = stackalloc float[4]; float least = 1e9f, most = -1e9f;
        for (int k = 0; k < 4; k++) { float a = Y(i - 1, j + k - 1), b = Y(i, j + k - 1), c = Y(i + 1, j + k - 1), d = Y(i + 2, j + k - 1); r[k] = Curve(a, b, c, d, u); if (k is 1 or 2) { least = Math.Min(least, Math.Min(b, c)); most = Math.Max(most, Math.Max(b, c)); } }
        return Math.Clamp(Curve(r[0], r[1], r[2], r[3], v), least - 0.4f, most + 0.4f); // no dips beside a quay
    }
}