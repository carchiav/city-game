using System; using System.Collections.Generic; using System.IO; using System.IO.Compression; using System.Linq; using System.Threading; using System.Threading.Tasks;

namespace CityGame;

/// <summary>
/// A city on its way to a player who joins. The host packs it in pieces of a megabyte, several at once, each the way that makes it smallest: a city is mostly long rows of numbers, and those pack far better when like bytes
/// stand beside each other. The other side unpacks each piece as it comes and reads the city from the front while the rest is still on the way. Nothing is rounded: what comes out is what went in.
/// A piece: turn, where it starts, how long it is, bytes of all pieces together, how it is arranged, a number for that, packed bytes.
/// </summary>
public sealed class Parcel : Stream
{
    const int Part = 1 << 20, Head = 16; public const long Most = 1L << 30;

    // ------------------------------------------------------------ packing

    public static byte[][] Pack(byte turn, byte[] a, byte[] b, int row)
    {
        long all = (long)a.Length + b.Length; int k = (int)((all + Part - 1) / Part); var z = new byte[k][];
        Parallel.For(0, k, new ParallelOptions { MaxDegreeOfParallelism = Math.Clamp(System.Environment.ProcessorCount / 2, 1, 8) }, i =>
        {
            long from = (long)i * Part; var raw = new byte[Math.Min(Part, all - from)]; for (int n = 0; n < raw.Length;) { long at = from + n; var s = at < a.Length ? a.AsSpan((int)at) : b.AsSpan((int)(at - a.Length)); s = s[..Math.Min(s.Length, raw.Length - n)]; s.CopyTo(raw.AsSpan(n)); n += s.Length; }
            var (kind, arg) = Best(raw, row); var p = Zip(Arrange(raw, kind, arg), 5); var o = new byte[Head + p.Length]; o[0] = turn; BitConverter.TryWriteBytes(o.AsSpan(1), (int)from); BitConverter.TryWriteBytes(o.AsSpan(5), raw.Length); o[13] = kind; BitConverter.TryWriteBytes(o.AsSpan(14), (ushort)arg); p.CopyTo(o, Head); z[i] = o;
        });
        int sum = z.Sum(x => x.Length); foreach (var o in z) BitConverter.TryWriteBytes(o.AsSpan(9), sum); return z;
    }
    static byte[] Zip(byte[] b, int q) { var to = new byte[BrotliEncoder.GetMaxCompressedLength(b.Length)]; return BrotliEncoder.TryCompress(b, to, out int n, q, 22) ? to[..n] : throw new InvalidDataException("cannot pack"); }
    /// <summary>Which arrangement suits a piece, tried on a bit from its middle.</summary>
    static (byte kind, int arg) Best(byte[] b, int row)
    {
        if (b.Length < 4096) return (0, 0); int n = Math.Min(b.Length, 96 << 10), at = (b.Length - n) / 2 & ~1; var s = b.AsSpan(at, n).ToArray(); (byte, int) best = (0, 0); int least = Zip(s, 4).Length; void Try(byte kind, int arg) { int l = Zip(Arrange(s, kind, arg), 4).Length; if (l < least) { least = l; best = (kind, arg); } }
        Try(1, 2); Try(1, 4); foreach (int p in Enumerable.Range(3, 297).Where(p => p != 4).Select(p => { int hit = 0; for (int i = 0, m = Math.Min(n - p, 30000); i < m; i++) if (s[i] == s[i + p]) hit++; return (p, hit); }).OrderByDescending(x => x.hit).Take(3).Select(x => x.p)) Try(1, p); if (row > 0 && row < n / 2) { Try(2, row); Try(3, row); } return best;
    }
    /// <summary>1: every arg-th byte together. 2 and 3: pairs of bytes as numbers, each less the one arg bytes earlier (the height one row further north), small ones first; 3 starts one byte later.</summary>
    static byte[] Arrange(byte[] b, int kind, int arg)
    {
        if (kind == 0) return b; if (kind == 1) { var o = new byte[b.Length]; int k = 0; for (int p = 0; p < arg; p++) for (int i = p; i < b.Length; i += arg) o[k++] = b[i]; return o; }
        var d = (byte[])b.Clone(); int f = kind - 2; for (int i = f; i + 1 < b.Length; i += 2) { int v = b[i] | b[i + 1] << 8; if (i - arg >= f) v -= b[i - arg] | b[i - arg + 1] << 8; short w = (short)v; int z = w << 1 ^ w >> 15; d[i] = (byte)z; d[i + 1] = (byte)(z >> 8); } return Arrange(d, 1, 2);
    }
    static void Restore(byte[] b, int kind, int arg, Span<byte> to)
    {
        if (kind == 0) { b.CopyTo(to); return; } if (arg < 1 || kind > 3 || kind > 1 && arg % 2 != 0) throw new InvalidDataException("a piece that makes no sense"); int s = kind == 1 ? arg : 2, k = 0; for (int p = 0; p < s; p++) for (int i = p; i < to.Length; i += s) to[i] = b[k++]; if (kind == 1) return;
        int f = kind - 2; for (int i = f; i + 1 < to.Length; i += 2) { int z = to[i] | to[i + 1] << 8, v = z >> 1 ^ -(z & 1); if (i - arg >= f) v += to[i - arg] | to[i - arg + 1] << 8; to[i] = (byte)v; to[i + 1] = (byte)(v >> 8); }
    }

    // ------------------------------------------------------------ arriving

    readonly byte[] _all; readonly int _city; volatile int _have; int _at; volatile string _why; long _got, _size; readonly object _lock = new();
    /// <summary>City and traffic, as long as the host says they are.</summary>
    public Parcel(int city, int traffic) { if (city < 0 || traffic < 0 || (long)city + traffic > Most) throw new InvalidDataException("a city that is too large"); _city = city; _all = new byte[city + traffic]; }
    /// <summary>Bytes that have come over the line, and how many there will be: 0 while the host is still packing.</summary>
    public (long got, long size) Come => (Interlocked.Read(ref _got), Interlocked.Read(ref _size)); public bool Whole => _have == _all.Length; public bool Lost => _why != null;
    /// <summary>The next piece, from the thread of the connection.</summary>
    public void Take(byte[] p)
    {
        if (p.Length < Head) throw new InvalidDataException("a piece that is too short"); int from = BitConverter.ToInt32(p, 1), n = BitConverter.ToInt32(p, 5); if (from != _have || n < 1 || n > Part || n > _all.Length - from) throw new InvalidDataException("a piece that does not fit"); var b = Wire.Open(p, Head, n); if (b.Length != n) throw new InvalidDataException("a piece that is not whole");
        Restore(b, p[13], BitConverter.ToUInt16(p, 14), _all.AsSpan(from, n)); Interlocked.Exchange(ref _size, BitConverter.ToInt32(p, 9)); Interlocked.Add(ref _got, p.Length); lock (_lock) { _have = from + n; Monitor.PulseAll(_lock); }
    }
    /// <summary>The rest will not come.</summary>
    public void Fail(string why) { if (Whole) return; lock (_lock) { _why ??= why; Monitor.PulseAll(_lock); } }
    void Wait(int until) { if (_have >= until) return; lock (_lock) while (_have < until) { if (_why != null) throw new IOException(_why); Monitor.Wait(_lock); } }
    /// <summary>The traffic behind the city, once all of it is there.</summary>
    public byte[] Traffic() { Wait(_all.Length); return _all[_city..]; }
    public override int Read(Span<byte> to) { int n = Math.Min(to.Length, _city - _at); if (n <= 0) return 0; if (_have <= _at) Wait(_at + 1); n = Math.Min(n, _have - _at); _all.AsSpan(_at, n).CopyTo(to); _at += n; return n; }
    public override int Read(byte[] b, int at, int n) => Read(b.AsSpan(at, n)); public override int ReadByte() { if (_at >= _city) return -1; if (_have <= _at) Wait(_at + 1); return _all[_at++]; }
    public override bool CanRead => true; public override bool CanSeek => false; public override bool CanWrite => false; public override long Length => _city; public override long Position { get => _at; set => throw new NotSupportedException(); } public override void Flush() { } public override long Seek(long a, SeekOrigin o) => throw new NotSupportedException(); public override void SetLength(long n) => throw new NotSupportedException(); public override void Write(byte[] b, int at, int n) => throw new NotSupportedException();
}