using System;
using System.IO;
using System.IO.Compression;
using Godot;

namespace CityGame;

/// <summary>Lawns and beaches of the real San Diego (assets/land/san-diego-ground.land, made by tool/Ground.cs from OpenStreetMap): golf courses, playing fields and cemeteries are green, beaches are sand up to where they really end. Only colors for the shaders; nothing in the simulation asks for it, and saves do not hold it.</summary>
public sealed class RealGround
{
    static RealGround _one; static readonly object _lock = new(); readonly byte[] _b; readonly int _w, _h, _step, _x0, _z0;
    public static RealGround SanDiego { get { lock (_lock) return _one ??= new RealGround("res://assets/land/san-diego-ground.land"); } }
    RealGround(string path)
    {
        var all = Godot.FileAccess.GetFileAsBytes(path); if (all.Length < 32) { _b = Array.Empty<byte>(); GD.PushWarning("The file with lawns and beaches is missing: " + path); return; } using var r = new BinaryReader(new MemoryStream(all)); if (r.ReadString() != "GRND1") throw new InvalidDataException("Not a ground file: " + path); _w = r.ReadInt32(); _h = r.ReadInt32(); _step = r.ReadInt32(); _x0 = r.ReadInt32(); _z0 = r.ReadInt32(); using var z = new BrotliStream(r.BaseStream, CompressionMode.Decompress); _b = new byte[_w * _h]; z.ReadExactly(_b);
    }
    /// <summary>From -1 (all sand) to 1 (all lawn) at a place in coordinates of the first map.</summary>
    public float At(float x, float z) { int i = (int)MathF.Floor((x - _x0) / _step), j = (int)MathF.Floor((z - _z0) / _step); return i < 0 || j < 0 || i >= _w || j >= _h || _b.Length == 0 ? 0 : (_b[j * _w + i] - 128) / 127f; }
    /// <summary>Gives a ground material the part around the city on screen: a picture with one point every 16 m and where it lies on the map.</summary>
    public static void Hand(MapKind kind, params ShaderMaterial[] to)
    {
        var g = kind == MapKind.SanDiegoReal ? SanDiego : null; ImageTexture tex = null; var box = Vector4.Zero; if (g is { _b.Length: > 0 })
        {
            const int more = 128; int n = W.Size is var s ? (int)(s / g._step) + 2 * more : 0, i0 = (int)((W.TX * W.Tile - g._x0) / g._step) - more, j0 = (int)((W.TZ * W.Tile - g._z0) / g._step) - more; var part = new byte[n * n]; Array.Fill(part, (byte)128);
            for (int j = 0; j < n; j++) { int y = j + j0; if (y < 0 || y >= g._h) continue; int a = Math.Max(0, -i0), b = Math.Min(n, g._w - i0); if (b > a) Array.Copy(g._b, y * g._w + a + i0, part, j * n + a, b - a); }
            using var im = Image.CreateFromData(n, n, false, Image.Format.R8, part); tex = ImageTexture.CreateFromImage(im); box = new Vector4(-more * g._step, -more * g._step, n * g._step, 1);
        }
        foreach (var m in to) { m.SetShaderParameter("real_box", box); if (tex != null) m.SetShaderParameter("real_tex", tex); }
    }
}
