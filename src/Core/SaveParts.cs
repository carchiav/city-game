using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace CityGame;

/// <summary>
/// A saved city is written in parts, side by side, each on paper of its own; behind each other they are the file as it always was. The game stands still for as long as the longest of them takes, not for all of them together.
/// The ground is the largest: 226 million heights in the county, two thirds of the file. So what was written for each tile of land is kept, packed small, together with a check sum of its heights. A tile whose heights are still the same is not written again.
/// </summary>
public static partial class SaveGame
{
    /// <summary>One part of a file: written just now, or a tile of land from the time before.</summary>
    sealed class Sheet
    {
        public MemoryStream Plain; public LandNote Kept; public int Length => Kept?.Length ?? (int)Plain.Length;
        public void To(Stream s) { if (Kept == null) s.Write(Plain.GetBuffer(), 0, (int)Plain.Length); else Kept.To(s); }
    }
    internal sealed class LandNote
    {
        public ulong A, B; public byte[] Packed; public int Length;
        public static LandNote Of(ReadOnlySpan<byte> raw, (ulong a, ulong b) sum) { var ms = new MemoryStream(); using (var z = new BrotliStream(ms, CompressionLevel.Fastest, true)) z.Write(raw); return new LandNote { A = sum.a, B = sum.b, Packed = ms.ToArray(), Length = raw.Length }; }
        public void To(Stream s) { using var z = new BrotliStream(new MemoryStream(Packed), CompressionMode.Decompress); z.CopyTo(s, 1 << 16); }
    }
    /// <summary>From how many tiles of land on they are kept: a city with a few writes them in a moment.</summary>
    const int KeepLand = 40;

    /// <summary>Two check sums of 64 bits over the heights of one tile.</summary>
    static (ulong, ulong) SumOf(float[] h, int t)
    {
        int q = W.TileN; const ulong P = 0x9E3779B97F4A7C15, Q = 0xC2B2AE3D27D4EB4F; ulong a = 1, b = 2, c = 3, d = 4; for (int z = 0; z <= q; z++)
        {
            var row = h.AsSpan((t / W.Tiles * q + z) * W.HN + t % W.Tiles * q, q + 1); var x = MemoryMarshal.Cast<float, ulong>(row); int i = 0; for (; i + 4 <= x.Length; i += 4) { a = BitOperations.RotateLeft((a ^ x[i]) * P, 29); b = BitOperations.RotateLeft((b ^ x[i + 1]) * P, 31); c = BitOperations.RotateLeft((c ^ x[i + 2]) * P, 27); d = BitOperations.RotateLeft((d ^ x[i + 3]) * P, 33); }
            for (; i < x.Length; i++) a = BitOperations.RotateLeft((a ^ x[i]) * Q, 29); b = BitOperations.RotateLeft((b ^ BitConverter.SingleToUInt32Bits(row[^1])) * Q, 31);
        }
        return (BitOperations.RotateLeft(a * Q, 23) ^ b * P ^ c, BitOperations.RotateLeft(c * Q, 19) ^ d * P ^ a * 31);
    }

    /// <summary>All parts of the file in their order.</summary>
    static Sheet[] Sheets(City c)
    {
        var parts = new List<(int tile, Action<BinaryWriter> write)> { (-1, w => Top(c, w)) }; int own = 0; for (int t = 0; t < W.Tiles * W.Tiles; t++) if (W.Owned(t % W.Tiles, t / W.Tiles)) { int one = t; own++; parts.Add((t, w => Land(c, one, w))); }
        parts.Add((-1, w => Woods(c, w))); parts.Add((-1, w => WriteNet(w, c.Net))); var rest = new List<Action<BinaryWriter>>(); RestParts(c, rest); foreach (var r in rest) parts.Add((-1, r)); bool keep = own >= KeepLand; if (!keep) c.LandNotes.Clear();
        var sheets = new Sheet[parts.Count]; var sizes = c.SheetSizes?.Length == parts.Count ? c.SheetSizes : new int[parts.Count];
        // The long ones at the end begin first.
        Parallel.For(0, parts.Count, new ParallelOptions { TaskScheduler = TaskScheduler.Default }, k =>
        {
            int i = parts.Count - 1 - k; var (t, write) = parts[i]; (ulong a, ulong b) sum = default; (int, int) key = default; if (t >= 0 && keep) { key = (W.TX + t % W.Tiles, W.TZ + t / W.Tiles); sum = SumOf(c.Hf.H, t); if (c.LandNotes.TryGetValue(key, out var had) && had.A == sum.a && had.B == sum.b) { sheets[i] = new Sheet { Kept = had }; return; } }
            var ms = new MemoryStream(t >= 0 ? (W.TileN + 1) * (W.TileN + 1) * 2 : Math.Max(1 << 12, sizes[i] + sizes[i] / 32)); City.Clocked(t >= 0 ? "save land" : $"save part {i - own}", () => { using var w = new BinaryWriter(ms, System.Text.Encoding.UTF8, true); write(w); }); sizes[i] = (int)ms.Length; sheets[i] = t >= 0 && keep ? new Sheet { Kept = c.LandNotes[key] = LandNote.Of(ms.GetBuffer().AsSpan(0, (int)ms.Length), sum) } : new Sheet { Plain = ms };
        });
        c.SheetSizes = sizes; return sheets;
    }
    static byte[] Whole(Sheet[] l) { var all = GC.AllocateUninitializedArray<byte>(l.Sum(x => x.Length)); int at = 0; var from = l.Select(x => { int a = at; at += x.Length; return a; }).ToArray(); Parallel.For(0, l.Length, i => { using var ms = new MemoryStream(all, from[i], l[i].Length); l[i].To(ms); }); return all; }

    /// <summary>While a very large city is read: what the file says about each tile, so that the first save need not work all of them out.</summary>
    sealed class LandReader
    {
        readonly List<(int t, (int, int) key, Task<LandNote> note)> _l = new(); byte[] _raw; int _n;
        public void Begin() { _raw = new byte[(W.TileN + 1) * (W.TileN + 1) * 2]; _n = 0; } public void Row(byte[] b) { b.CopyTo(_raw, _n); _n += b.Length; }
        public void End(int t, (int, int) key) { var raw = _raw; _l.Add((t, key, Task.Run(() => LandNote.Of(raw, default)))); if (_l.Count > 24) _l[^24].note.Wait(); }
        public void Done(City c) => Parallel.ForEach(_l, x => { var n = x.note.Result; (n.A, n.B) = SumOf(c.Hf.H, x.t); c.LandNotes[x.key] = n; });
    }
}

public sealed partial class City
{
    /// <summary>What was last written for each tile of land, counted from the first map, and how long each part of the file was.</summary>
    internal readonly ConcurrentDictionary<(int x, int z), SaveGame.LandNote> LandNotes = new(); internal int[] SheetSizes;
}
