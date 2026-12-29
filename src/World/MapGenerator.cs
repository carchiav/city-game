using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using static CityGame.EnvNoise;

namespace CityGame;

/// <summary>Saves store the number, so only ever add to the end.</summary>
public enum MapKind { RiverValley, Coast, Lakes, Plains, SanDiegoCoast, SanDiegoMesas, SanDiegoValley, /* the real land, see RealLand */ SanDiegoReal }

/// <summary>
/// Makes a natural landscape. The land is grown with a stream-power erosion model (uplift against river incision),
/// which gives real drainage: valleys that lead to the water, branching ridges, gentle plains.
/// </summary>
public static partial class MapGenerator
{
    const int C = 1025;          // working grid: 8 m cells
    const float Mid = W.Home / 2;
    const int TreeTarget = 124000, HomeChunks = 64;
    const float Channel = 14000; // upstream area in square metres at which a stream starts to cut

    struct RiverPoint { public float X, Z, Half; }

    /// <summary>Where water, hills and mountains go, in map coordinates turned by one of 8 symmetries.</summary>
    sealed class Layout
    {
        public MapKind Kind; public int Seed; public int Turn;
        public readonly List<RiverPoint[]> Rivers = new();
        public readonly List<(float x, float z, float r, float stretch, float ang)> Lakes = new();
        public float Peak = 330;

        /// <summary>World to layout coordinates (flip and transpose).</summary>
        public void ToLayout(ref float x, ref float z)
        {
            if ((Turn & 1) != 0) x = W.Home - x;
            if ((Turn & 2) != 0) z = W.Home - z;
            if ((Turn & 4) != 0) (x, z) = (z, x);
        }

        /// <summary>Signed distance to the shoreline: positive on land. "deep" is how deep the bed may get there.</summary>
        public float Water(float x, float z, out float deep)
        {
            float w = 9000; deep = 9;
            foreach (var r in Rivers)
            {
                float best = 9000;
                for (int i = 1; i < r.Length; i++)
                {
                    float ax = r[i - 1].X, az = r[i - 1].Z, dx = r[i].X - ax, dz = r[i].Z - az;
                    float t = Math.Clamp(((x - ax) * dx + (z - az) * dz) / (dx * dx + dz * dz), 0f, 1f);
                    float ex = ax + dx * t - x, ez = az + dz * t - z;
                    float half = r[i - 1].Half + (r[i].Half - r[i - 1].Half) * t;
                    best = MathF.Min(best, MathF.Sqrt(ex * ex + ez * ez) - half);
                }
                w = MathF.Min(w, best);
            }
            foreach (var l in Lakes)
            {
                float dx = x - l.x, dz = z - l.z, c = MathF.Cos(l.ang), s = MathF.Sin(l.ang);
                float a = (dx * c + dz * s) / l.stretch, b = (-dx * s + dz * c) * l.stretch;
                float shape = 1 + 0.75f * Fbm(x / 1000f, z / 1000f, Seed + 31, 3) + 0.14f * Fbm(x / 210f, z / 210f, Seed + 32, 2);
                float d = MathF.Sqrt(a * a + b * b) - l.r * shape;
                if (d < 0) deep = 16;
                w = SmoothMin(w, d, 130);
            }
            if (Kind == MapKind.Coast)
            {
                float shore = 5750 + 620 * Perlin(z / 2900f, 3.3f, Seed + 21) + 330 * Fbm(x / 1500f, z / 1100f, Seed + 22, 4) + 26 * Fbm(x / 150f, z / 150f, Seed + 23, 2);
                float d = shore - x;
                // a few islands off the coast
                float rim = MathF.Min(MathF.Min(z, W.Home - z), W.Home - x);
                float isle = Fbm(x / 1000f, z / 1000f, Seed + 24, 4) - 0.33f - 0.8f * Smooth(900, 250, rim);
                if (d < -550) d = MathF.Max(d, MathF.Min(isle * 900, -d - 1100));
                if (d < 60) deep = Lerp(9, 25, Smooth(60, -500, d));
                w = SmoothMin(w, d, 90);
            }
            // uneven banks
            if (MathF.Abs(w) < 400) w += 9 * Fbm(x / 130f, z / 130f, Seed + 41, 2) + 2.2f * Perlin(x / 27f, z / 27f, Seed + 42);
            return w;
        }

        /// <summary>Relief strength: about 1 for buildable plains, 4 for rolling hills, 14 for mountains.</summary>
        public float Relief(float x, float z, float water, out float mountain)
        {
            float wx = 620 * Fbm(x / 2600f, z / 2600f, Seed + 51, 3), wz = 620 * Fbm(x / 2600f, z / 2600f, Seed + 52, 3);
            float a = x + wx, b = z + wz;
            float m = Kind switch
            {
                MapKind.RiverValley => MathF.Max(Smooth(1900, -100, a), 0.75f * Smooth(6700, 8500, a + 0.35f * (b - Mid))),
                MapKind.Coast => MathF.Max(Smooth(1900, 0, a), 0.55f * Smooth(1500, 0, b) * Smooth(5200, 3500, a)),
                MapKind.Lakes => MathF.Max(Smooth(1700, 0, a), Smooth(6900, 8300, b) * 0.8f),
                _ => 0.8f * Smooth(1300, -300, a),
            };
            // a range is made of massifs and passes, not an even wall
            m *= 0.35f + 0.95f * Smooth(-0.35f, 0.45f, Fbm(x / 2100f, z / 2100f, Seed + 53, 3));
            float centre = MathF.Max(MathF.Abs(x - Mid), MathF.Abs(z - Mid));
            float hillAmount = Kind == MapKind.Plains ? 0.35f : Kind == MapKind.Lakes ? 1.0f : 0.8f;
            float hills = Smooth(-0.08f, 0.5f, Fbm(x / 1900f, z / 1900f, Seed + 61, 3) + Lerp(-0.36f, 0.28f, Smooth(1500, 3300, centre))) * hillAmount;
            float shore = Smooth(0, 480, water);
            mountain = m * Lerp(0.25f, 1, shore);
            return 0.75f + 0.75f * Smooth(-0.3f, 0.5f, Perlin(x / 1300f, z / 1300f, Seed + 62)) * shore + (3.6f * hills + 1.5f * m) * Lerp(0.3f, 1, shore) + 12f * MathF.Pow(mountain, 1.7f);
        }
    }

    /// <summary>Fills the heights and trees. Also tells the renderers which region it is (EnvShared.SetRegion).</summary>
    public static void Generate(int seed, MapKind kind, HeightField hf, TreeField trees)
    {
        EnvShared.SetRegion(kind);
        if (kind == MapKind.SanDiegoReal) { new FarLand(seed, kind, new float[FarLand.Around]).First(hf, trees); return; }
        if (kind >= MapKind.SanDiegoCoast) { SanDiego(seed, kind, hf, trees); return; }
        var lay = MakeLayout(seed, kind);
        int n = C * C;
        var water = new float[n]; var deep = new float[n]; var relief = new float[n]; var mount = new float[n];
        Parallel.For(0, C, iz =>
        {
            for (int ix = 0; ix < C; ix++)
            {
                float x = ix * 8f, z = iz * 8f; lay.ToLayout(ref x, ref z);
                int i = iz * C + ix;
                water[i] = lay.Water(x, z, out deep[i]);
                relief[i] = lay.Relief(x, z, water[i], out mount[i]);
            }
        });

        // coarse to fine erosion
        var area = new float[n];
        var h = Erode(257, null, 0, water, relief, mount, 90, 0.8f, seed, null);
        float top = 0; for (int i = 0; i < h.Length; i++) top = MathF.Max(top, h[i]);
        // bring the highest summit close to the wanted peak
        if (kind != MapKind.Plains || top > lay.Peak)
        {
            float k = Math.Clamp(lay.Peak / MathF.Max(top, 1), 0.5f, 1.8f);
            Parallel.For(0, n, i => relief[i] = Lerp(relief[i], relief[i] * k, Smooth(3f, 8f, relief[i])));
        }
        h = Erode(513, h, 257, water, relief, mount, 40, 0.6f, seed, null);
        h = Erode(C, h, 513, water, relief, mount, 6, 0.3f, seed, area);

        Compose(lay, h, water, deep, mount, hf);
        Plant(lay, hf, water, mount, area, trees);
    }

    // ------------------------------------------------------------ layouts

    static Layout MakeLayout(int seed, MapKind kind)
    {
        var rng = new Random(seed * 7919 + (int)kind);
        var l = new Layout { Kind = kind, Seed = rng.Next(1 << 20), Turn = rng.Next(8) };
        float R(float a, float b) => a + (b - a) * (float)rng.NextDouble();
        switch (kind)
        {
            case MapKind.RiverValley:
                l.Rivers.Add(River(rng, R(3500, 4300), R(3300, 4100), 0, R(88, 112), R(2700, 3500), R(0.75f, 1.0f)));
                break;
            case MapKind.Coast:
                l.Rivers.Add(SideRiver(rng, 900, R(3200, 5000), 7000, R(4300, 5600), R(38, 52)));
                break;
            case MapKind.Lakes:
                l.Lakes.Add((R(4500, 5100), R(3700, 4400), R(640, 760), 1.35f, R(0, 3.1f)));
                l.Lakes.Add((R(2300, 2800), R(1500, 2000), R(420, 520), 1.25f, R(0, 3.1f)));
                l.Lakes.Add((R(6500, 7100), R(1200, 1800), R(380, 520), 1.3f, R(0, 3.1f)));
                l.Lakes.Add((R(2000, 2700), R(5900, 6500), R(300, 420), 1.2f, R(0, 3.1f)));
                l.Rivers.Add(River(rng, R(6100, 6700), l.Lakes[0].x, 0, R(32, 42), R(1700, 2300), R(0.7f, 0.95f)));
                break;
            default:
                l.Peak = 190;
                l.Rivers.Add(River(rng, R(4700, 5600), R(4400, 5200), 0, R(44, 58), R(1900, 2500), R(0.85f, 1.1f)));
                l.Lakes.Add((R(2400, 3000), R(5200, 6000), R(240, 320), 1.2f, R(0, 3.1f)));
                break;
        }
        return l;
    }

    /// <summary>A meandering river from the low-z edge to the high-z edge (sine-generated curve, like real meanders).</summary>
    static RiverPoint[] River(Random rng, float xStart, float xEnd, float zStart, float half, float wave, float swing)
    {
        var pts = new List<RiverPoint>();
        int s = rng.Next(1 << 16);
        float x = xStart, z = zStart - 1500, phase = (float)rng.NextDouble() * 6.28f, len = 0;
        const float ds = 40;
        while (z < W.Home + 1500 && pts.Count < 900)
        {
            float half1 = half * (1 + 0.28f * Perlin(len / 800f, 0.5f, s));
            pts.Add(new RiverPoint { X = x, Z = z, Half = half1 });
            float want = Lerp(xStart, xEnd, Math.Clamp(z / W.Home, 0, 1)) + 420 * Perlin(z / 3600f, 7.7f, s + 3);
            float mean = MathF.Atan((want - x) / 2600f);
            float w = wave * (1 + 0.55f * Perlin(len / 1900f, 1.5f, s + 1));
            float a = swing * (1 + 0.8f * Perlin(len / 1700f, 2.5f, s + 2));
            phase += 6.2832f * ds / w;
            float dir = mean + a * MathF.Sin(phase) + 0.45f * Perlin(len / 520f, 3.5f, s + 4);
            x += MathF.Sin(dir) * ds; z += MathF.Cos(dir) * ds; len += ds;
        }
        return pts.ToArray();
    }

    /// <summary>A smaller river that rises in the hills at low x and widens towards the sea at high x.</summary>
    static RiverPoint[] SideRiver(Random rng, float x0, float z0, float x1, float z1, float half)
    {
        var pts = new List<RiverPoint>();
        int s = rng.Next(1 << 16);
        float x = x0, z = z0, phase = (float)rng.NextDouble() * 6.28f, len = 0;
        const float ds = 40;
        while (x < x1 && pts.Count < 600)
        {
            float t = Math.Clamp((x - x0) / (x1 - x0), 0, 1);
            pts.Add(new RiverPoint { X = x, Z = z, Half = Lerp(9, half, Smooth(0, 0.35f, t)) + 85 * Smooth(0.72f, 1, t) });
            float mean = MathF.Atan((Lerp(z0, z1, t) - z) / 1500f);
            phase += 6.2832f * ds / (1700 * (1 + 0.3f * Perlin(len / 2000f, 0.4f, s)));
            float dir = mean + 0.95f * (1 - 0.4f * t) * (1 + 0.7f * Perlin(len / 1300f, 2.4f, s + 1)) * MathF.Sin(phase) + 0.45f * Perlin(len / 430f, 3.5f, s + 2);
            x += MathF.Cos(dir) * ds; z += MathF.Sin(dir) * ds; len += ds;
        }
        return pts.ToArray();
    }

    static float SmoothMin(float a, float b, float k)
    {
        float t = MathF.Max(k - MathF.Abs(a - b), 0) / k;
        return MathF.Min(a, b) - t * t * k * 0.25f;
    }

    // ------------------------------------------------------------ erosion

    /// <summary>
    /// Implicit stream-power erosion (Braun and Willett). Water cells stay at 0 and everything drains to them.
    /// Valley floors settle at a slope of relief / sqrt(upstream area). Hillsides, where no stream has formed yet,
    /// stand at a limiting slope that also depends on the relief: about 5% in the plains, 40 degrees in the mountains.
    /// </summary>
    static float[] Erode(int n, float[] prev, int pn, float[] water, float[] relief, float[] mount, int steps, float dt, int seed, float[] areaOut, Shape shape = null)
    {
        int step = (C - 1) / (n - 1), count = n * n;
        float dx = W.Home / (n - 1), cell = dx * dx;
        var h = new float[count]; var tmp = new float[count]; var up = new float[count]; var soft = new float[count];
        var wet = new bool[count]; var steep = new float[count]; var start = new float[count]; var cap = new float[count];
        Parallel.For(0, n, iz =>
        {
            for (int ix = 0; ix < n; ix++)
            {
                int i = iz * n + ix, c = iz * step * C + ix * step;
                wet[i] = water[c] <= 0;
                up[i] = relief[c];
                soft[i] = Lerp(0.85f, 0.26f, Smooth(0.05f, 0.5f, mount[c]));
                float vary = 1 + 0.35f * Perlin(ix * dx / 330f, iz * dx / 330f, seed + 5);
                steep[i] = Math.Clamp(0.041f * MathF.Pow(up[i], 1.2f) * vary, 0.022f, 0.92f);
                start[i] = Channel; cap[i] = float.MaxValue;
                if (shape != null) { soft[i] = shape.Soft[c]; steep[i] = shape.Steep[c] * vary; start[i] = shape.Start[c]; cap[i] = shape.Cap[c]; }
                float r = Rand(ix, iz, seed + n);
                if (wet[i]) h[i] = 0;
                else if (prev == null) h[i] = 2 + r * 3 + MathF.Min(water[c] * 0.006f, 20) * (1 + 0.9f * Fbm(ix * dx / 1500f, iz * dx / 1500f, seed + 6, 4));
                else
                {
                    int ax = ix >> 1, az = iz >> 1, bx = Math.Min(ax + (ix & 1), pn - 1), bz = Math.Min(az + (iz & 1), pn - 1);
                    h[i] = 0.25f * (prev[az * pn + ax] + prev[az * pn + bx] + prev[bz * pn + ax] + prev[bz * pn + bx]) + r * 0.12f;
                }
            }
        });

        var rcv = new int[count]; var dist = new float[count]; var first = new int[count]; var next = new int[count];
        var order = new int[count]; var area = areaOut ?? new float[count];
        int[] ox = { 1, -1, 0, 0, 1, 1, -1, -1 }, oz = { 0, 0, 1, -1, 1, -1, 1, -1 };
        float diag = dx * 1.41421f, rest = shape == null ? 400f : 25f;
        for (int s = 0; s < steps; s++)
        {
            if (shape != null && s % 15 == 0) Drain(h, wet, n);
            // steepest way down
            Parallel.For(0, n, iz =>
            {
                for (int ix = 0; ix < n; ix++)
                {
                    int i = iz * n + ix; rcv[i] = i; first[i] = -1; area[i] = cell;
                    if (wet[i]) continue;
                    float best = 0, hi = h[i];
                    for (int k = 0; k < 8; k++)
                    {
                        int jx = ix + ox[k], jz = iz + oz[k];
                        if (jx < 0 || jz < 0 || jx >= n || jz >= n) continue;
                        int j = jz * n + jx; float d = k < 4 ? dx : diag, g = (hi - h[j]) / d * (0.55f + 0.9f * Rand(i, k, seed));
                        if (g > best) { best = g; rcv[i] = j; dist[i] = d; }
                    }
                }
            });
            // order from outlets to ridges
            int tail = 0;
            for (int i = 0; i < count; i++)
            {
                int r = rcv[i];
                if (r == i) order[tail++] = i; else { next[i] = first[r]; first[r] = i; }
            }
            for (int q = 0; q < tail; q++)
                for (int j = first[order[q]]; j >= 0; j = next[j]) order[tail++] = j;
            for (int q = tail - 1; q >= 0; q--) { int i = order[q], r = rcv[i]; if (r != i) area[r] += area[i]; }
            // implicit solve, downstream first, with a limit on how steep rock may stand
            for (int q = 0; q < tail; q++)
            {
                int i = order[q], r = rcv[i];
                if (wet[i]) continue;
                float hn = h[i] + up[i] * dt;
                if (r != i)
                {
                    float f = dt * MathF.Sqrt(MathF.Max(area[i] - start[i], 0) + rest) / dist[i];
                    hn = MathF.Min((hn + f * h[r]) / (1 + f), h[r] + steep[i] * dist[i]);
                }
                h[i] = MathF.Min(hn, cap[i]);
            }
            // soil creep rounds the hills
            Parallel.For(0, n, iz =>
            {
                int z0 = Math.Max(iz - 1, 0) * n, z1 = Math.Min(iz + 1, n - 1) * n, zc = iz * n;
                for (int ix = 0; ix < n; ix++)
                {
                    int i = zc + ix, x0 = Math.Max(ix - 1, 0), x1 = Math.Min(ix + 1, n - 1);
                    if (wet[i]) { tmp[i] = 0; continue; }
                    if (shape != null && area[i] > start[i]) { tmp[i] = h[i]; continue; } // streams carry the soil away
                    float avg = 0.25f * (h[zc + x0] + h[zc + x1] + h[z0 + ix] + h[z1 + ix]);
                    tmp[i] = h[i] + soft[i] * (avg - h[i]);
                }
            });
            (h, tmp) = (tmp, h);
        }
        return h;
    }

    // ------------------------------------------------------------ final surface

    static float Cubic(float a, float b, float c, float d) => (9 * (b + c) - a - d) * 0.0625f;

    /// <summary>Twice the resolution with a smooth (Catmull-Rom) curve through the samples.</summary>
    static float[] Upsample(float[] s)
    {
        int N = W.HomeN; var o = new float[N * N];
        Parallel.For(0, C, iz =>
        {
            int a = iz * C, b = iz * 2 * N;
            for (int ix = 0; ix < C; ix++)
            {
                o[b + ix * 2] = s[a + ix];
                if (ix < C - 1) o[b + ix * 2 + 1] = Cubic(s[a + Math.Max(ix - 1, 0)], s[a + ix], s[a + ix + 1], s[a + Math.Min(ix + 2, C - 1)]);
            }
        });
        Parallel.For(0, C - 1, iz =>
        {
            int r0 = Math.Max(iz - 1, 0) * 2 * N, r1 = iz * 2 * N, r2 = (iz + 1) * 2 * N, r3 = Math.Min(iz + 2, C - 1) * 2 * N, b = (iz * 2 + 1) * N;
            for (int ix = 0; ix < N; ix++) o[b + ix] = Cubic(o[r0 + ix], o[r1 + ix], o[r2 + ix], o[r3 + ix]);
        });
        return o;
    }

    static void Compose(Layout lay, float[] h, float[] water, float[] deep, float[] mount, HeightField hf)
    {
        var hh = Upsample(h); var ww = Upsample(water);
        int N = W.HomeN, seed = lay.Seed;
        Parallel.For(0, N, iz =>
        {
            for (int ix = 0; ix < N; ix++)
            {
                int i = iz * N + ix, c = Math.Min(iz >> 1, C - 1) * C + Math.Min(ix >> 1, C - 1);
                float w = ww[i], x = ix * 4f, z = iz * 4f, y;
                if (w <= 0)
                {
                    float dm = deep[c] * (1 + 0.2f * Perlin(x / 260f, z / 260f, seed + 71));
                    float s0 = 0.125f * (1 + 0.45f * Perlin(x / 420f, z / 420f, seed + 72));
                    y = -dm * (1 - MathF.Exp(w * s0 / dm));
                }
                else
                {
                    float land = MathF.Max(hh[i], 0);
                    float s0 = 32 * (1 + 0.5f * Perlin(x / 420f, z / 420f, seed + 72));
                    y = 1.9f * (1 - MathF.Exp(-w / s0)) + land * Smooth(0, 90, w);
                    // rocky detail only where it is steep, a faint swell elsewhere
                    int xl = Math.Max(ix - 2, 0), xr = Math.Min(ix + 2, N - 1), zl = Math.Max(iz - 2, 0) * N, zr = Math.Min(iz + 2, N - 1) * N;
                    float gx = (hh[iz * N + xr] - hh[iz * N + xl]) / 16f, gz = (hh[zr + ix] - hh[zl + ix]) / 16f;
                    float slope = MathF.Sqrt(gx * gx + gz * gz), rough = Smooth(0.16f, 0.6f, slope);
                    if (rough > 0.01f) y += rough * (7 * (Ridged(x / 75f, z / 75f, seed + 81, 4) - 0.5f) + 1.1f * Perlin(x / 11f, z / 11f, seed + 82));
                    y += 0.22f * Smooth(30, 160, w) * Perlin(x / 85f, z / 85f, seed + 83);
                }
                hf.H[i] = y;
            }
        });
    }

    // ------------------------------------------------------------ trees

    static void Plant(Layout lay, HeightField hf, float[] water, float[] mount, float[] area, TreeField trees)
    {
        const float cell = 8f; const int per = (int)(TreeField.ChunkSize / cell);
        int seed = lay.Seed + 900, n = HomeChunks * per;
        // forest score per cell: noise clumps, more in valleys and on lower mountain slopes, less around the middle
        var score = new float[n * n]; var limit = new float[n * n];
        Parallel.For(0, n, iz =>
        {
            for (int ix = 0; ix < n; ix++)
            {
                float x = (ix + 0.5f) * cell, z = (iz + 0.5f) * cell; int c = (iz * C) + ix;
                float slope = hf.Slope(x, z), y = hf.Sample(x, z), w = water[c];
                limit[iz * n + ix] = y < 1.5f || w < 16 ? 0 : (1 - Smooth(0.6f, 0.9f, slope)) * (1 - Smooth(230, 330, y));
                float wx = 160 * Perlin(x / 420f, z / 420f, seed + 1), wz = 160 * Perlin(x / 420f, z / 420f, seed + 2);
                float f = Fbm((x + wx) / 1150f, (z + wz) / 1150f, seed + 3, 5, 0.55f);
                float centre = MathF.Sqrt((x - Mid) * (x - Mid) + (z - Mid) * (z - Mid));
                f += 0.34f * Smooth(0.05f, 0.4f, mount[c]);
                f += 0.10f * Smooth(0.04f, 0.2f, slope);
                f += 0.16f * Smooth(9.5f, 14f, MathF.Log2(area[c] / 64f + 1)) * Smooth(400, 60, MathF.Min(w, 400));
                f += 0.20f * Smooth(170, 40, w);
                f -= 0.03f * Smooth(2600, 900, centre);
                f += 0.15f * Perlin(x / 260f, z / 260f, seed + 4);
                score[iz * n + ix] = f;
            }
        });

        // pick the threshold that gives the wanted number of trees
        float lo = -1, hi = 1;
        for (int it = 0; it < 14; it++)
        {
            float mid = (lo + hi) / 2; double sum = 0;
            for (int i = 0; i < score.Length; i += 7) sum += Density(score[i], mid) * limit[i];
            if (sum * 7 > TreeTarget) lo = mid; else hi = mid;
        }
        float cut = (lo + hi) / 2;

        Parallel.For(0, HomeChunks * HomeChunks, c =>
        {
            int cx = c % HomeChunks * per, cz = c / HomeChunks * per;
            var list = trees.Chunks[c]; list.Clear();
            for (int j = 0; j < per; j++)
                for (int i = 0; i < per; i++)
                {
                    int gx = cx + i, gz = cz + j, k = gz * n + gx;
                    if (limit[k] <= 0) continue;
                    float r = Rand(gx, gz, seed + 11), d = Density(score[k], cut);
                    if (r >= d * limit[k]) continue;
                    float x = (gx + 0.5f + 0.86f * (Rand(gx, gz, seed + 12) - 0.5f)) * cell, z = (gz + 0.5f + 0.86f * (Rand(gx, gz, seed + 13) - 0.5f)) * cell;
                    float y = hf.Sample(x, z);
                    if (y < 1.4f) continue;
                    list.Add(Pick(gx, gz, x, z, y, d, seed, water[gz * C + gx]));
                }
        });
    }

    static float Density(float score, float cut)
    {
        float edge = score - cut;
        // closed forest inside, thinning edge, then a scatter of single trees in the meadow
        return 0.72f * Smooth(0, 0.12f, edge) + 0.06f * Smooth(-0.15f, 0.02f, edge) + 0.0022f;
    }

    static TreeInst Pick(int gx, int gz, float x, float z, float y, float dense, int seed, float shore)
    {
        float r = Rand(gx, gz, seed + 14), size = Rand(gx, gz, seed + 15);
        float pine = Firs(x, z, y, seed, out float patch);
        float birch = Smooth(0.1f, 0.5f, -patch + 0.35f * Smooth(200, 40, shore)) * 0.55f;
        float bush = Lerp(0.3f, 0.05f, Smooth(0.1f, 0.6f, dense));
        byte kind;
        if (r < bush) kind = 4;
        else
        {
            float q = (r - bush) / (1 - bush);
            if (q < pine) kind = 3;
            else if (q < pine + (1 - pine) * birch) kind = 2;
            else kind = Rand(gx, gz, seed + 17) < 0.6f ? (byte)0 : (byte)1;
        }
        float t = 0.35f * size + 0.65f * MathF.Sqrt(size);
        float height = kind switch { 0 => Lerp(8, 17, t), 1 => Lerp(7, 15, t), 2 => Lerp(7, 16, t), 3 => Lerp(8, 22, t), _ => Lerp(1.1f, 2.8f, size) };
        // trees at the edge of a wood and in the open stay a little smaller
        if (kind != 4) height *= Lerp(0.82f, 1.05f, dense);
        return new TreeInst { X = x, Z = z, Height = height, Rot = Rand(gx, gz, seed + 18) * MathF.Tau, Kind = kind };
    }
}
