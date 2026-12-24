using System;
using System.Runtime.CompilerServices;

namespace CityGame;

/// <summary>Small, thread-safe noise helpers used by map generation and the asset baker.</summary>
public static class EnvNoise
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static uint Hash(int x, int y, int seed)
    {
        uint h = (uint)seed * 0x9E3779B1u ^ (uint)x * 0x85EBCA77u ^ (uint)y * 0xC2B2AE3Du;
        h ^= h >> 15; h *= 0x2C1B3C6Du; h ^= h >> 12; h *= 0x297A2D39u; h ^= h >> 15;
        return h;
    }

    /// <summary>Random number in [0, 1) for a lattice point.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float Rand(int x, int y, int seed) => (Hash(x, y, seed) & 0xFFFFFF) / 16777216f;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    static float Grad(uint h, float x, float y)
    {
        // 16 evenly spread directions
        float a = (h & 15) * (MathF.PI / 8f) + 0.19f;
        return MathF.Cos(a) * x + MathF.Sin(a) * y;
    }

    /// <summary>Gradient noise, about -1..1, optionally tiling every "period" lattice cells (0 = no tiling).</summary>
    public static float Perlin(float x, float y, int seed, int period = 0)
    {
        int xi = (int)MathF.Floor(x), yi = (int)MathF.Floor(y);
        float fx = x - xi, fy = y - yi;
        int x1 = xi + 1, y1 = yi + 1;
        if (period > 0) { xi = Mod(xi, period); x1 = Mod(x1, period); yi = Mod(yi, period); y1 = Mod(y1, period); }
        float u = fx * fx * fx * (fx * (fx * 6 - 15) + 10), v = fy * fy * fy * (fy * (fy * 6 - 15) + 10);
        float a = Grad(Hash(xi, yi, seed), fx, fy), b = Grad(Hash(x1, yi, seed), fx - 1, fy);
        float c = Grad(Hash(xi, y1, seed), fx, fy - 1), d = Grad(Hash(x1, y1, seed), fx - 1, fy - 1);
        return (a + (b - a) * u + (c - a) * v + (a - b - c + d) * u * v) * 1.5f;
    }

    public static float Fbm(float x, float y, int seed, int octaves, float gain = 0.5f)
    {
        float s = 0, amp = 1, norm = 0;
        for (int i = 0; i < octaves; i++)
        {
            s += amp * Perlin(x, y, seed + i * 101); norm += amp; amp *= gain;
            // rotate between octaves so the lattice never lines up
            float nx = 1.6f * x - 1.2f * y + 3.7f; y = 1.2f * x + 1.6f * y - 1.3f; x = nx;
        }
        return s / norm;
    }

    /// <summary>Ridged fractal noise, 0..1, sharp crests.</summary>
    public static float Ridged(float x, float y, int seed, int octaves)
    {
        float s = 0, amp = 0.5f, prev = 1, norm = 0;
        for (int i = 0; i < octaves; i++)
        {
            float n = 1 - MathF.Abs(Perlin(x, y, seed + i * 57)); n *= n;
            s += n * amp * prev; norm += amp; prev = n; amp *= 0.5f;
            float nx = 1.6f * x - 1.2f * y; y = 1.2f * x + 1.6f * y; x = nx;
        }
        return s / norm;
    }

    /// <summary>Tiling cellular noise: distance to the nearest feature point, 0..about 1.</summary>
    public static float Worley(float x, float y, int seed, int period)
    {
        int xi = (int)MathF.Floor(x), yi = (int)MathF.Floor(y);
        float best = 9;
        for (int j = -1; j <= 1; j++)
            for (int i = -1; i <= 1; i++)
            {
                int cx = Mod(xi + i, period), cy = Mod(yi + j, period);
                float px = xi + i + Rand(cx, cy, seed) - x, py = yi + j + Rand(cx, cy, seed + 7) - y;
                best = MathF.Min(best, px * px + py * py);
            }
        return MathF.Sqrt(best);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    static int Mod(int a, int m) { int r = a % m; return r < 0 ? r + m : r; }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float Smooth(float a, float b, float x)
    {
        float t = Math.Clamp((x - a) / (b - a), 0f, 1f);
        return t * t * (3 - 2 * t);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float Lerp(float a, float b, float t) => a + (b - a) * t;
}
