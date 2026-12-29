using System;
using System.Numerics;
using System.Threading.Tasks;

namespace CityGame;

/// <summary>Sums over long rows of numbers, eight or more at a time, and work shared out over the processor. The steps of the city that look at every pair of neighborhoods or at every home use it, so that no frame has to wait for them.</summary>
public static class Fast
{
    /// <summary>Into how many pieces work is cut. Always the same, so sums come out the same on every computer.</summary>
    public const int Parts = 16;
    /// <summary>Calls f(piece, from, to) for 16 pieces of a list, side by side.</summary>
    public static void InParts(int n, Action<int, int, int> f)
    {
        if (n < 400) { for (int p = 0; p < Parts; p++) f(p, (int)((long)n * p / Parts), (int)((long)n * (p + 1) / Parts)); return; }
        Parallel.For(0, Parts, p => f(p, (int)((long)n * p / Parts), (int)((long)n * (p + 1) / Parts)));
    }
    /// <summary>The sum of a x b.</summary>
    public static float Dot(ReadOnlySpan<float> a, ReadOnlySpan<float> b)
    {
        int n = a.Length, i = 0, v = Vector<float>.Count; var s = Vector<float>.Zero; for (; i <= n - v; i += v) s += new Vector<float>(a[i..]) * new Vector<float>(b[i..]); float x = Vector.Sum(s); for (; i < n; i++) x += a[i] * b[i]; return x;
    }
    /// <summary>to += a.</summary>
    public static void Add(Span<float> to, ReadOnlySpan<float> a) { int n = to.Length, i = 0, v = Vector<float>.Count; for (; i <= n - v; i += v) (new Vector<float>(to[i..]) + new Vector<float>(a[i..])).CopyTo(to[i..]); for (; i < n; i++) to[i] += a[i]; }
    /// <summary>to += a x b x k.</summary>
    public static void Add(Span<float> to, ReadOnlySpan<float> a, ReadOnlySpan<float> b, float k)
    {
        int n = to.Length, i = 0, v = Vector<float>.Count; var kk = new Vector<float>(k); for (; i <= n - v; i += v) (new Vector<float>(to[i..]) + new Vector<float>(a[i..]) * new Vector<float>(b[i..]) * kk).CopyTo(to[i..]); for (; i < n; i++) to[i] += a[i] * b[i] * k;
    }
    /// <summary>row = a x b x k, and sum += row.</summary>
    public static void Ask(Span<float> row, Span<float> sum, ReadOnlySpan<float> a, ReadOnlySpan<float> b, float k)
    {
        int n = row.Length, i = 0, v = Vector<float>.Count; var kk = new Vector<float>(k); for (; i <= n - v; i += v) { var x = new Vector<float>(a[i..]) * new Vector<float>(b[i..]) * kk; x.CopyTo(row[i..]); (new Vector<float>(sum[i..]) + x).CopyTo(sum[i..]); } for (; i < n; i++) { float x = a[i] * b[i] * k; row[i] = x; sum[i] += x; }
    }
}