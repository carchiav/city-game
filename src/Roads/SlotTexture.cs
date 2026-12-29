using System;
using Godot;

namespace CityGame;

/// <summary>
/// Numbers for each piece of road that a shader reads by the slot of the road (RoadEdge.Slot): a stack of squares, one for every 16,384 slots.
/// A small city has one square; a bigger one gets more as it grows, and only squares in which something changed go to the graphics chip.
/// In a shader: square = slot >> 14, place in it = slot & 16383.
/// </summary>
public sealed class SlotTexture
{
    /// <summary>Slots in one square.</summary>
    public const int Each = 16384;
    readonly int _w, _h, _size; readonly Image.Format _format; readonly string _name; readonly ShaderMaterial[] _mats; byte[] _sent = Array.Empty<byte>(); Texture2DArray _tex;
    /// <summary>What the next Push sends, all squares one after the other. A new array when squares are added, so never keep it.</summary>
    public byte[] Bits { get; private set; } = Array.Empty<byte>();
    public int Squares => Bits.Length / _size;
    /// <summary>For tests: bytes sent to the graphics chip so far.</summary>
    public long Sent { get; private set; }

    /// <summary>w x h texels make one square; name is the texture in the shaders of these materials.</summary>
    public SlotTexture(int w, int h, Image.Format format, string name, params ShaderMaterial[] mats) { _w = w; _h = h; _format = format; _size = w * h * (format == Image.Format.Rgba8 ? 4 : 1); _name = name; _mats = mats; Hold(1); }

    /// <summary>Makes room for this many slots. It never gets smaller: a city keeps the slots of roads that were torn down for new ones.</summary>
    public void Hold(int slots)
    {
        int n = Math.Max(1, (slots + Each - 1) / Each), had = Squares; if (n <= had) return;
        var bits = new byte[n * _size]; Bits.CopyTo(bits, 0); Bits = bits; _sent = (byte[])bits.Clone();
        var l = new Godot.Collections.Array<Image>(); for (int i = 0; i < n; i++) l.Add(Square(i)); var old = _tex; _tex = new Texture2DArray(); _tex.CreateFromImages(l); Sent += bits.Length;
        foreach (var m in _mats) m.SetShaderParameter(_name, _tex); old?.Dispose(); foreach (var i in l) i.Dispose();
    }
    Image Square(int i) => Image.CreateFromData(_w, _h, false, _format, Bits.AsSpan(i * _size, _size));

    /// <summary>For tests: a square as the graphics chip has it.</summary>
    public Image Seen(int i) => _tex.GetLayerData(i);

    /// <summary>Sends the squares that are not what they were.</summary>
    public void Push()
    {
        for (int i = 0; i < Squares; i++)
        {
            var now = Bits.AsSpan(i * _size, _size); var was = _sent.AsSpan(i * _size, _size); if (now.SequenceEqual(was)) continue;
            now.CopyTo(was); using var img = Square(i); _tex.UpdateLayer(img, i); Sent += _size;
        }
    }
}