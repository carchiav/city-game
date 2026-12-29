using System;
using System.Collections.Generic;
using System.IO;
using Godot;

namespace CityGame;

/// <summary>Writes numbers down or reads them back, with the same lines of code for both ways, so that the two can never disagree.</summary>
public sealed class Wire
{
    readonly BinaryWriter _w; readonly BinaryReader _r; readonly MemoryStream _ms; public bool Reads => _r != null; /// <summary>Neither writes nor reads, but leaves every number as if it had been sent and had come back.</summary>
    public bool Rounds;
    public Wire() { _ms = new MemoryStream(); _w = new BinaryWriter(_ms); } public Wire(byte[] from) { _ms = new MemoryStream(from); _r = new BinaryReader(_ms); }
    public byte[] Bytes => _ms.ToArray(); public bool More => _ms.Position < _ms.Length; public BinaryWriter W => _w; public BinaryReader R => _r;
    public void X(ref bool v) { if (Rounds) return; if (Reads) v = _r.ReadBoolean(); else _w.Write(v); }
    public void X(ref byte v) { if (Reads) v = _r.ReadByte(); else _w.Write(v); }
    public void X(ref int v) { if (Reads) v = _r.ReadInt32(); else _w.Write(v); }
    public void X(ref double v) { if (Rounds) { if (!double.IsFinite(v)) v = 0; return; } if (Reads) { v = _r.ReadDouble(); if (!double.IsFinite(v)) v = 0; } else _w.Write(v); }
    public void X(ref float v) { if (Rounds) { v = Real(v); return; } if (Reads) v = Real(_r.ReadSingle()); else _w.Write(v); }
    public void X(ref string v) { if (Reads) v = _r.ReadString(); else _w.Write(v ?? ""); }
    public void X(ref Vector2 v) { float x = v.X, y = v.Y; X(ref x); X(ref y); if (Reads) v = new(x, y); }
    public void X(ref Vector3 v) { float x = v.X, y = v.Y, z = v.Z; X(ref x); X(ref y); X(ref z); if (Reads) v = new(x, y, z); }
    /// <summary>As a whole number of steps, in two bytes. What was read back gives the same steps again.</summary>
    public void Step(ref float v, float step, float least = 0) { if (Reads) v = least + _r.ReadUInt16() * step; else _w.Write((ushort)Math.Clamp(MathF.Round((v - least) / step), 0, 65535)); }
    public void Tiny(ref float v, float step) { if (Reads) v = _r.ReadByte() * step; else _w.Write((byte)Math.Clamp(MathF.Round(v / step), 0, 255)); }
    /// <summary>A list that keeps its length.</summary>
    public void All(float[] a) { for (int i = 0; i < a.Length; i++) X(ref a[i]); } public void All(int[] a) { for (int i = 0; i < a.Length; i++) X(ref a[i]); }
    /// <summary>How many come next, never more than there could be.</summary>
    public int Count(int n, int most = 1 << 20) { if (!Reads) { _w.Write(n); return n; } n = _r.ReadInt32(); if (n < 0 || n > most) throw new InvalidDataException("odd count"); return n; }
    /// <summary>A number the way Many carries it, for whoever has to decide the same at both ends.</summary>
    public static float Rounded(float v) { uint u = BitConverter.SingleToUInt32Bits(v); return BitConverter.UInt32BitsToSingle(((u & 0x7FFFFFFF) < 0x7F000000 ? u + 0x80 >> 8 : u >> 8) << 8); }
    /// <summary>Packs a message. Fast is for what goes out four times a second.</summary>
    public static byte[] Pack(byte[] b, bool fast) { var to = new byte[System.IO.Compression.BrotliEncoder.GetMaxCompressedLength(b.Length)]; return System.IO.Compression.BrotliEncoder.TryCompress(b, to, out int n, fast ? 2 : 5, 22) ? to.AsSpan(0, n).ToArray() : throw new InvalidDataException("cannot pack"); }
    /// <summary>Opens one again, but never more than this many bytes of it.</summary>
    public static byte[] Open(byte[] b, int from, long most) { using var z = new System.IO.Compression.BrotliStream(new MemoryStream(b, from, b.Length - from), System.IO.Compression.CompressionMode.Decompress); var ms = new MemoryStream(); var q = new byte[1 << 16]; for (int n; (n = z.Read(q)) > 0;) { ms.Write(q, 0, n); if (ms.Length > most) throw new InvalidDataException("too much"); } return ms.ToArray(); }
    static float Real(float f) => float.IsFinite(f) ? f : 0;

    /// <summary>Many numbers with 16 bits behind the point, the bytes sorted by weight, which packs best. Exact to one part in 65,000.</summary>
    public void Many(ref float[] a)
    {
        if (Rounds) { if (a == null) return; var x = a; Fast.InParts(a.Length, (_, from, to) => { for (int i = from; i < to; i++) { float f = Rounded(x[i]); x[i] = float.IsNaN(f) ? 0 : f; } }); return; }
        if (!Reads) { if (a == null) { _w.Write(-1); return; } _w.Write(a.Length); var b = new byte[a.Length * 3]; int n = a.Length; for (int i = 0; i < n; i++) { uint u = BitConverter.SingleToUInt32Bits(a[i]); u = (u & 0x7FFFFFFF) < 0x7F000000 ? u + 0x80 >> 8 : u >> 8; b[i] = (byte)(u >> 16); b[n + i] = (byte)(u >> 8); b[2 * n + i] = (byte)u; } _w.Write(b); return; }
        int k = _r.ReadInt32(); if (k < 0) { a = null; return; } if (k > _ms.Length) throw new InvalidDataException("odd count"); var q = _r.ReadBytes(k * 3); if (q.Length < k * 3) throw new EndOfStreamException(); a = new float[k]; for (int i = 0; i < k; i++) { float f = BitConverter.UInt32BitsToSingle((uint)(q[i] << 24 | q[k + i] << 16 | q[2 * k + i] << 8)); a[i] = float.IsNaN(f) ? 0 : f; }
    }
    public void Many(ref int[] a)
    {
        if (Rounds) return;
        if (!Reads) { if (a == null) { _w.Write(-1); return; } _w.Write(a.Length); int last = 0; foreach (int v in a) { _w.Write7BitEncodedInt((v - last) << 1 ^ (v - last) >> 31); last = v; } return; }
        int k = _r.ReadInt32(); if (k < 0) { a = null; return; } if (k > _ms.Length) throw new InvalidDataException("odd count"); a = new int[k]; int at = 0; for (int i = 0; i < k; i++) { int z = _r.Read7BitEncodedInt(); at += (int)((uint)z >> 1) ^ -(z & 1); a[i] = at; }
    }
}