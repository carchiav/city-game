using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using static CityGame.EnvNoise;

namespace CityGame;

/// <summary>
/// San Diego landscapes. The same erosion as the other maps grows a full network of ridges and streams, then
/// only its larger streams are cut as canyons into an old, nearly level surface (marine terrace or mesa top).
/// The ocean of the coast map always lies to the west, so the sun sets over it.
/// </summary>
public static partial class MapGenerator
{
    const float NoLid = 1e6f, Beach = 1.9f;
    const int DryTrees = 24000, DryShrubs = 98000;

    /// <summary>Per-cell controls for Erode that the temperate maps leave at their defaults (8 m grid).</summary>
    sealed class Shape
    {
        /// <summary>Highest ground allowed while eroding, steepest hillside, soil creep, and the upstream area where a stream starts.</summary>
        public readonly float[] Cap = new float[C * C], Steep = new float[C * C], Soft = new float[C * C], Start = new float[C * C];
    }

    /// <summary>What the layout says about one spot. Water: signed distance to the shoreline, positive on land. Sea: metres from the ocean.
    /// Shelf: how steeply the bed drops away from the shore.</summary>
    struct Spot { public float Water, Deep, Shelf, Sea, Cap, Lid, Up, Steep, Soft, Start, Canyon; }

    // ------------------------------------------------------------ layouts

    sealed class DryLayout
    {
        public MapKind Kind; public int Seed, Turn;
        public RiverPoint[] Stream, Axis, Inlet;                    // the water line, the middle of its valley, the bay mouth
        public float BayX, BayZ, HeadZ, PeakX, PeakZ, LakeX, LakeZ, LakeAng;
        public readonly List<(float x, float z, float r, float h)> Knobs = new();

        public void ToLayout(ref float x, ref float z)
        {
            if ((Turn & 1) != 0) x = W.Size - x;
            if ((Turn & 2) != 0) z = W.Size - z;
            if ((Turn & 4) != 0) (x, z) = (z, x);
        }

        static float Bank(float d, float x, float z, int seed) => MathF.Abs(d) < 400 ? d + 7 * Fbm(x / 120f, z / 120f, seed + 41, 2) + 2 * Perlin(x / 27f, z / 27f, seed + 42) : d;

        public Spot At(float x, float z) => Kind switch { MapKind.SanDiegoCoast => CoastAt(x, z), MapKind.SanDiegoMesas => MesaAt(x, z), _ => ValleyAt(x, z) };

        /// <summary>Canyon walls are steep in some places and slumped in others.</summary>
        float Wall(float x, float z) => 1 + 0.42f * Fbm(x / 210f, z / 210f, Seed + 61, 3);

        // ---- mesas cut by canyons, one wide river valley

        Spot MesaAt(float x, float z)
        {
            float river = Bank(Distance(Stream, x, z), x, z, Seed);
            float d = Distance(Axis, x, z) + 260 * Fbm(x / 1150f, z / 1150f, Seed + 51, 4);
            float floor = 2.3f + 0.0065f * MathF.Min(MathF.Max(river, 0), 700) + 0.5f * Perlin(x / 300f, z / 300f, Seed + 52);
            float back = MathF.Max(d, 0);
            float mesa = 94 + 34 * (1 - MathF.Exp(-back * 0.010f / 34)) + 8f * Fbm(x / 1500f, z / 1500f, Seed + 53, 2);
            // a worn-down peak near one corner
            float pd = MathF.Sqrt((x - PeakX) * (x - PeakX) + (z - PeakZ) * (z - PeakZ)) * (1 + 0.35f * Fbm(x / 900f, z / 900f, Seed + 54, 3)), peak = Smooth(1250, 60, pd);
            var s = new Spot { Water = river, Deep = 4, Shelf = 0.30f, Sea = 9000, Up = 7 };
            s.Cap = d < 0 ? floor : floor + d * 0.62f; s.Lid = mesa + 170 * MathF.Pow(peak, 1.4f);
            s.Steep = Lerp(0.60f, 0.42f, peak) * Wall(x, z); s.Soft = Lerp(0.26f, 0.75f, peak);
            // some mesas are fringed with small finger canyons, others stay whole
            s.Start = 9000; s.Canyon = 40000 + 760000 * MathF.Pow(Smooth(-0.35f, 0.40f, Fbm(x / 1500f, z / 1500f, Seed + 55, 2)), 1.4f);
            return s;
        }

        // ---- ocean, bluffs, bay and terrace

        float Shore(float z) => 2150 + 380 * Perlin(z / 3100f, 3.3f, Seed + 21) + 120 * Fbm(z / 800f, 8.1f, Seed + 22, 4) - 900 * MathF.Exp(-MathF.Pow(MathF.Abs(z - HeadZ) / 1050f, 2.6f));

        Spot CoastAt(float x, float z)
        {
            float sea = x - Shore(z) + 16 * Fbm(x / 170f, z / 170f, Seed + 23, 2);
            // a bay of three basins with ragged shores and a few low islands
            float wx = x + 170 * Fbm(x / 620f, z / 620f, Seed + 24, 4), wz = z + 170 * Fbm(x / 620f, z / 620f, Seed + 34, 4);
            float bay = SmoothMin(Basin(wx, wz, 0, 0, 430, 640), SmoothMin(Basin(wx, wz, 230, -760, 330, 420), Basin(wx, wz, 420, 700, 420, 300), 200), 200);
            if (bay < -90) bay = MathF.Max(bay, MathF.Min(520 * (Fbm(x / 520f, z / 520f, Seed + 33, 2) - 0.16f), -bay - 90));
            float inlet = Distance(Inlet, x, z), river = Distance(Stream, x, z), inside = MathF.Min(inlet, SmoothMin(bay, river, 120));
            float water = Bank(MathF.Min(sea, inside), x, z, Seed);
            // how high the ground stands behind the beach: headland, ordinary bluffs, or low shore around the bay
            float head = MathF.Exp(-(z - HeadZ) * (z - HeadZ) / (1250f * 1250f));
            float low = Smooth(2000, 950, MathF.Abs(z - BayZ));
            float bluff = Lerp(MathF.Max(19 + 11 * Perlin(z / 1500f, 5.5f, Seed + 25), 88 * head), 3.2f, low);
            float inland = 25 + 0.0105f * MathF.Max(sea, 0) + 4.5f * Fbm(x / 1700f, z / 1700f, Seed + 26, 2) + 22 * Smooth(-70, 70, sea - 3300 - 420 * Fbm(x / 1500f, z / 1500f, Seed + 27, 2));
            float top = Lerp(bluff, inland, Smooth(0, 2600, sea));
            // valley of the river and the lowland around the bay
            float valley = Distance(Axis, x, z) + 120 * Fbm(x / 900f, z / 900f, Seed + 28, 4) + 60;
            float flood = 2.4f + 0.0060f * Math.Clamp(river, 0, 700) + 0.5f * Perlin(x / 300f, z / 300f, Seed + 29);
            top = MathF.Min(top, 3 + 0.021f * MathF.Max(inside, 0));
            float sand = 62 + 26 * Perlin(z / 700f, 1.7f, Seed + 30) - 22 * head;
            var s = new Spot { Water = water, Sea = MathF.Max(sea, 0), Up = 6, Steep = 0.58f * Wall(x, z), Soft = 0.24f };
            s.Lid = MathF.Max(MathF.Min(top, 2.0f + MathF.Max(sea - sand, 0) * (0.95f + 0.35f * Perlin(z / 160f, 2.2f, Seed + 31))), 1.95f);
            s.Cap = flood + MathF.Max(valley, 0) * 0.5f;
            // the open ocean shelves slowly so that waves can break, the bay and the river drop off sooner
            s.Deep = sea < 0 ? Lerp(6, 26, Smooth(-150, -1500, sea)) : 4.5f; s.Shelf = sea < 0 ? 0.03f : Lerp(0.30f, 0.09f, Smooth(-40, 220, MathF.Min(river, inlet) - bay));
            s.Start = 9000; s.Canyon = 60000 + 850000 * MathF.Pow(Smooth(-0.3f, 0.40f, Fbm(x / 1500f, z / 1500f, Seed + 32, 2) - 0.5f * head), 1.4f);
            return s;
        }

        float Basin(float x, float z, float ox, float oz, float rx, float rz)
        {
            float a = (x - BayX - ox) / rx, b = (z - BayZ - oz) / rz; return (MathF.Sqrt(a * a + b * b) - 1) * MathF.Min(rx, rz);
        }

        // ---- dry valley between boulder hills

        Spot ValleyAt(float x, float z)
        {
            float wash = Bank(Distance(Stream, x, z), x, z, Seed);
            float half = 1780 + 430 * Perlin(z / 2500f, 4.4f, Seed + 21);
            float d = Distance(Axis, x, z) + 900 * Fbm(x / 2300f, z / 2300f, Seed + 22, 4);
            float floor = 2.1f + 0.0062f * MathF.Max(wash, 0) + 1.2f * Fbm(x / 800f, z / 800f, Seed + 23, 2);
            float hill = Smooth(half - 60, half + 900, d);
            var s = new Spot { Sea = 9000, Lid = NoLid, Up = 5, Soft = 0.72f, Steep = 0.46f, Start = 16000 + 130000 * MathF.Pow(Smooth(-0.4f, 0.4f, Fbm(x / 1300f, z / 1300f, Seed + 27, 2)), 1.5f) };
            // gravel fans run out from the hills, then the rock begins
            s.Cap = d < half ? floor : d < half + 260 ? floor + 0.055f * (d - half) : NoLid;
            // massifs and saddles, not an even wall of ridges
            float mass = Smooth(-0.40f, 0.45f, Fbm(x / 1700f, z / 1700f, Seed + 24, 3));
            if (s.Cap == NoLid) { s.Up = Lerp(3, 7, hill); s.Steep = Lerp(0.20f, 0.56f, hill) * (0.42f + 0.80f * mass); }
            foreach (var k in Knobs)
            {
                float kd = MathF.Sqrt((x - k.x) * (x - k.x) + (z - k.z) * (z - k.z)) / k.r * (1 + 0.45f * Fbm(x / 420f, z / 420f, Seed + 25, 3));
                if (kd < 1) { s.Cap = MathF.Max(s.Cap, floor + k.h * MathF.Pow(1 - kd * kd, 1.6f)); s.Steep = 0.42f; }
            }
            // the reservoir fills a hollow in the hills, with arms up the side valleys
            float c = MathF.Cos(LakeAng), sn = MathF.Sin(LakeAng), lx = x - LakeX, lz = z - LakeZ, a = (lx * c + lz * sn) / 1.5f, b = (-lx * sn + lz * c) * 1.25f;
            float lake = MathF.Sqrt(a * a + b * b) - 330 * (1 + 0.85f * Fbm(x / 520f, z / 520f, Seed + 26, 3));
            s.Canyon = s.Start * 1.25f;
            s.Water = MathF.Min(wash, Bank(lake, x, z, Seed + 3)); s.Deep = lake < wash ? 15 : 0; s.Shelf = 0.12f;   // 0: a dry bed
            return s;
        }
    }

    static DryLayout MakeDry(int seed, MapKind kind)
    {
        var rng = new Random(seed * 7919 + (int)kind);
        float R(float a, float b) => a + (b - a) * (float)rng.NextDouble();
        var l = new DryLayout { Kind = kind, Seed = rng.Next(1 << 20) };
        switch (kind)
        {
            case MapKind.SanDiegoCoast:
                l.Turn = rng.Next(2) * 2;
                l.BayZ = R(5000, 5700); l.BayX = 2050 + 1030; l.HeadZ = l.BayZ - R(2500, 3000);
                // drawn from the hills to the bay, then mirrored: this map has its sea at low x
                l.Stream = SideRiver(rng, -1300, l.BayZ + R(-1100, 900), W.Size - l.BayX, l.BayZ + R(-150, 150), 17);
                for (int i = 0; i < l.Stream.Length; i++) l.Stream[i].X = W.Size - l.Stream[i].X;
                l.Axis = Middle(l.Stream, 330);
                float iz = l.BayZ + (rng.Next(2) * 2 - 1) * R(260, 420);
                l.Inlet = new RiverPoint[] { new() { X = l.BayX - 1700, Z = iz + 130, Half = 110 }, new() { X = l.BayX - 900, Z = iz, Half = 72 }, new() { X = l.BayX - 250, Z = l.BayZ, Half = 95 } };
                break;
            case MapKind.SanDiegoMesas:
                l.Turn = 4 + rng.Next(4);
                l.Stream = River(rng, R(3500, 4100), R(3700, 4700), 0, 15, 1300, 0.50f);
                l.Axis = Middle(l.Stream, 440);
                l.PeakX = R(7000, 7500); l.PeakZ = R(900, 1500); if (rng.Next(2) == 0) l.PeakZ = W.Size - l.PeakZ;
                break;
            default:
                l.Turn = rng.Next(8);
                l.Stream = River(rng, R(3500, 4100), R(3900, 4600), 0, 34, 1700, 0.55f);
                l.Axis = Middle(l.Stream, 0);
                float side = rng.Next(2) * 2 - 1;
                l.LakeX = 4100 + side * R(2700, 2950); l.LakeZ = R(3000, 5200); l.LakeAng = R(0.9f, 2.2f);
                for (int i = 0; i < 4; i++) l.Knobs.Add((4000 + (rng.Next(2) * 2 - 1) * R(700, 1500), 700 + i * 1900 + R(0, 900), R(230, 430), R(45, 115)));
                break;
        }
        return l;
    }

    /// <summary>A smoothed copy of a river line (every sixth point), for the valley it runs in.</summary>
    static RiverPoint[] Middle(RiverPoint[] r, float half)
    {
        var o = new List<RiverPoint>();
        for (int i = 0; i < r.Length; i += 6)
        {
            float x = 0, z = 0; int n = 0;
            for (int k = Math.Max(i - 26, 0); k <= Math.Min(i + 26, r.Length - 1); k++) { x += r[k].X; z += r[k].Z; n++; }
            o.Add(new RiverPoint { X = x / n, Z = z / n, Half = half * (1 + 0.28f * Perlin(i / 40f, 9.1f, (int)half)) });
        }
        return o.ToArray();
    }

    /// <summary>Distance to the banks of a line of points; negative between them.</summary>
    static float Distance(RiverPoint[] r, float x, float z)
    {
        float best = 9000;
        for (int i = 1; i < r.Length; i++)
        {
            float ax = r[i - 1].X, az = r[i - 1].Z, dx = r[i].X - ax, dz = r[i].Z - az;
            float t = Math.Clamp(((x - ax) * dx + (z - az) * dz) / (dx * dx + dz * dz), 0f, 1f);
            float ex = ax + dx * t - x, ez = az + dz * t - z;
            best = MathF.Min(best, MathF.Sqrt(ex * ex + ez * ez) - (r[i - 1].Half + (r[i].Half - r[i - 1].Half) * t));
        }
        return best;
    }

    // ------------------------------------------------------------ generation

    static void SanDiego(int seed, MapKind kind, HeightField hf, TreeField trees)
    {
        var lay = MakeDry(seed, kind); const int n = C * C;
        float[] water = new float[n], deep = new float[n], shelf = new float[n], sea = new float[n], lid = new float[n], canyon = new float[n], up = new float[n], mount = new float[n]; var shape = new Shape();
        Parallel.For(0, C, iz =>
        {
            for (int ix = 0; ix < C; ix++)
            {
                float x = ix * 8f, z = iz * 8f; lay.ToLayout(ref x, ref z);
                int i = iz * C + ix; var s = lay.At(x, z);
                water[i] = s.Water; deep[i] = s.Deep; shelf[i] = s.Shelf; sea[i] = s.Sea; lid[i] = s.Lid; canyon[i] = s.Canyon; up[i] = s.Up;
                shape.Cap[i] = s.Cap; shape.Steep[i] = s.Steep; shape.Soft[i] = s.Soft; shape.Start[i] = s.Start;
            }
        });
        var area = new float[n];
        var h = Erode(257, null, 0, water, up, mount, 90, 0.8f, seed, null, shape);
        h = Erode(513, h, 257, water, up, mount, 40, 0.6f, seed, null, shape);
        h = Erode(C, h, 513, water, up, mount, 6, 0.3f, seed, area, shape);
        var creek = CanyonFloors(h, water, area, lid, canyon, shape);
        ComposeDry(lay, h, water, deep, shelf, sea, hf);
        PlantDry(lay, hf, water, sea, creek, trees);
    }

    /// <summary>Raises every hollow until its water runs out to a wet cell (flood fill from the shores, lowest ground first, 10 cm height bins).</summary>
    static void Drain(float[] h, bool[] wet, int n)
    {
        const float bin = 0.1f, eps = 0.003f; const int bins = 8000;
        var head = new int[bins]; Array.Fill(head, -1); var next = new int[h.Length]; var seen = new bool[h.Length];
        void Push(int i, int least) { int b = Math.Clamp((int)(h[i] / bin), least, bins - 1); next[i] = head[b]; head[b] = i; seen[i] = true; }
        for (int i = 0; i < h.Length; i++) if (wet[i]) Push(i, 0);
        for (int b = 0; b < bins; b++)
            while (head[b] >= 0)
            {
                int c = head[b], cx = c % n, cz = c / n; head[b] = next[c];
                for (int j = Math.Max(cz - 1, 0); j <= Math.Min(cz + 1, n - 1); j++)
                    for (int i = Math.Max(cx - 1, 0); i <= Math.Min(cx + 1, n - 1); i++)
                    {
                        int k = j * n + i; if (seen[k]) continue;
                        h[k] = MathF.Max(h[k], h[c] + eps); Push(k, b);
                    }
            }
    }

    /// <summary>
    /// Cuts the streams with a large enough catchment into the ground as canyons with flat floors. Under a lid the ground is the
    /// uncut mesa top and the canyons deepen from their heads down; elsewhere it is the eroded land itself.
    /// Returns the distance in metres from each cell to the nearest canyon floor (9000 where there is none).
    /// </summary>
    static float[] CanyonFloors(float[] h, float[] water, float[] area, float[] lid, float[] canyon, Shape shape)
    {
        var bed = (float[])h.Clone();
        for (int i = 0; i < h.Length; i++)
        {
            if (lid[i] >= NoLid || water[i] <= 0) continue;
            h[i] = MathF.Min(shape.Cap[i], lid[i]);
            bed[i] = Lerp(h[i], Math.Clamp(bed[i], h[i] - 88, h[i]), Smooth(canyon[i] * 0.8f, canyon[i] * 5, area[i]));
        }
        var from = new int[C * C]; Array.Fill(from, -1);
        float Half(int c) => Math.Clamp(7 + 0.020f * MathF.Sqrt(area[c]), 10, 58);
        float Cost(int c, int x, int z, out float d)
        {
            int sx = c % C, sz = c / C; d = MathF.Sqrt((sx - x) * (sx - x) + (sz - z) * (sz - z)) * 8 - Half(c);
            return bed[c] + 0.35f + 0.012f * (d + Half(c)) + MathF.Max(d, 0) * shape.Steep[c] * 1.08f;
        }
        for (int i = 0; i < from.Length; i++) if (water[i] > 0 && area[i] > canyon[i]) from[i] = i;
        // two sweeps hand each cell the canyon that would cut it lowest
        void Take(int x, int z, int dx, int dz)
        {
            int nx = x + dx, nz = z + dz; if (nx < 0 || nz < 0 || nx >= C || nz >= C) return;
            int i = z * C + x, s = from[nz * C + nx]; if (s < 0 || s == from[i]) return;
            if (from[i] < 0 || Cost(s, x, z, out _) < Cost(from[i], x, z, out _)) from[i] = s;
        }
        for (int z = 0; z < C; z++) { for (int x = 0; x < C; x++) { Take(x, z, -1, 0); Take(x, z, 0, -1); Take(x, z, -1, -1); Take(x, z, 1, -1); } for (int x = C - 1; x >= 0; x--) Take(x, z, 1, 0); }
        for (int z = C - 1; z >= 0; z--) { for (int x = C - 1; x >= 0; x--) { Take(x, z, 1, 0); Take(x, z, 0, 1); Take(x, z, 1, 1); Take(x, z, -1, 1); } for (int x = 0; x < C; x++) Take(x, z, -1, 0); }
        var creek = new float[C * C]; var cut = new float[C * C];
        Parallel.For(0, C, z =>
        {
            for (int x = 0; x < C; x++)
            {
                int i = z * C + x; creek[i] = 9000; cut[i] = h[i];
                if (from[i] < 0 || water[i] <= 0) continue;
                cut[i] = MathF.Min(h[i], Cost(from[i], x, z, out creek[i]));
            }
        });
        // one light blur takes the corners off
        Parallel.For(0, C, z =>
        {
            for (int x = 0; x < C; x++)
            {
                int i = z * C + x, l = z * C + Math.Max(x - 1, 0), r = z * C + Math.Min(x + 1, C - 1), u = Math.Max(z - 1, 0) * C + x, d = Math.Min(z + 1, C - 1) * C + x;
                h[i] = 0.5f * cut[i] + 0.125f * (cut[l] + cut[r] + cut[u] + cut[d]);
            }
        });
        return creek;
    }

    static void ComposeDry(DryLayout lay, float[] h, float[] water, float[] deep, float[] shelf, float[] sea, HeightField hf)
    {
        var hh = Upsample(h); var ww = Upsample(water); int N = W.HN, seed = lay.Seed;
        bool granite = lay.Kind == MapKind.SanDiegoValley, coast = lay.Kind == MapKind.SanDiegoCoast;
        Parallel.For(0, N, iz =>
        {
            for (int ix = 0; ix < N; ix++)
            {
                int i = iz * N + ix, c = Math.Min(iz >> 1, C - 1) * C + Math.Min(ix >> 1, C - 1);
                float w = ww[i], x = ix * 4f, z = iz * 4f, y;
                if (deep[c] <= 0 && w <= 6)
                {
                    // a wash: braided sand with a pool here and there
                    float pool = Smooth(0.34f, 0.62f, Perlin(x / 330f, z / 330f, seed + 73) + 0.25f * Perlin(x / 60f, z / 60f, seed + 74)) * Smooth(-2, -15, w);
                    y = 0.75f + 0.05f * w * Smooth(-14, 6, w) + 0.30f * Fbm(x / 46f, z / 46f, seed + 75, 3) - 1.7f * pool;
                }
                else if (w <= 0)
                {
                    float dm = MathF.Max(deep[c], 3) * (1 + 0.2f * Perlin(x / 260f, z / 260f, seed + 71));
                    float s0 = shelf[c] * (1 + 0.35f * Perlin(x / 420f, z / 420f, seed + 72));
                    y = -dm * (1 - MathF.Exp(w * s0 / dm));
                }
                else
                {
                    float land = MathF.Max(hh[i] - Beach, 0), s0 = coast && sea[c] < 400 ? 34 : 5;
                    if (coast && sea[c] > 400) land = MathF.Max(land, shelf[c] > 0.2f ? Smooth(3, 12, w) : Smooth(12, 40, w));   // rivers have banks, the bay has beaches
                    y = Beach * (1 - MathF.Exp(-w / s0)) + land * Smooth(0, 14, w);
                    if (deep[c] <= 0) y = Lerp(1.05f, y, Smooth(0, 16, w));   // low cut banks along the wash
                    int xl = Math.Max(ix - 2, 0), xr = Math.Min(ix + 2, N - 1), zl = Math.Max(iz - 2, 0) * N, zr = Math.Min(iz + 2, N - 1) * N;
                    float gx = (hh[iz * N + xr] - hh[iz * N + xl]) / 16f, gz = (hh[zr + ix] - hh[zl + ix]) / 16f;
                    float slope = MathF.Sqrt(gx * gx + gz * gz), rough = Smooth(0.16f, 0.5f, slope) * Smooth(2, 9, land);
                    // rain has cut the sea cliffs into flutes that run straight down
                    if (coast && sea[c] < 600) { float flute = Ridged(z / 36f, x / 170f, seed + 86, 3); y -= 11 * flute * flute * Smooth(0.45f, 0.85f, slope) * Smooth(3, 16, land); }
                    if (rough > 0.01f)
                    {
                        // gullies on canyon walls and bluffs; knuckles of granite on the inland hills
                        y += rough * (4.5f * (Ridged(x / 62f, z / 62f, seed + 81, 3) - 0.5f) + 0.8f * Perlin(x / 12f, z / 12f, seed + 82));
                        if (granite) y += rough * 5.5f * MathF.Pow(MathF.Max(0, 1 - 1.5f * Worley(x / 27f + 400, z / 27f + 400, seed + 84, 4096)), 0.7f) * Smooth(-0.05f, 0.35f, Fbm(x / 240f, z / 240f, seed + 85, 2));
                    }
                    y += 0.20f * Smooth(30, 160, w) * Perlin(x / 85f, z / 85f, seed + 83);
                }
                hf.H[i] = y;
            }
        });
    }

    // ------------------------------------------------------------ plants

    static void PlantDry(DryLayout lay, HeightField hf, float[] water, float[] sea, float[] creek, TreeField trees)
    {
        const float cell = 8f; const int per = (int)(TreeField.ChunkSize / cell);
        int seed = lay.Seed + 900, n = TreeField.ChunkN * per;
        bool coast = lay.Kind == MapKind.SanDiegoCoast;
        var tree = new float[n * n]; var shrub = new float[n * n]; var bluff = new float[n * n];
        Parallel.For(0, n, iz =>
        {
            for (int ix = 0; ix < n; ix++)
            {
                int i = iz * n + ix, c = iz * C + ix; float x = (ix + 0.5f) * cell, z = (iz + 0.5f) * cell, y = hf.Sample(x, z), w = water[c], s = sea[c];
                if (y < 1.7f || w < 5) continue;
                float slope = hf.Slope(x, z), north = 0.5f - 0.9f * hf.Normal(x, z).Z;    // north is -z
                float patch = Fbm(x / 210f, z / 210f, seed + 3, 4, 0.6f), fine = Perlin(x / 55f, z / 55f, seed + 4);
                float beach = coast ? Smooth(40, 130, s) : 1;
                // galleries of oak along the creeks, a few eucalyptus groves on the flats
                float gallery = Smooth(42, 4, creek[c]) * (0.30f + 0.70f * Smooth(-0.25f, 0.25f, patch)) + 0.8f * Smooth(75, 14, w) * Smooth(-0.1f, 0.3f, patch) * (lay.Kind == MapKind.SanDiegoValley ? 0.7f : 0.45f);
                float grove = Smooth(0.36f, 0.46f, Fbm(x / 520f, z / 520f, seed + 5, 3)) * 0.55f, hollow = Smooth(0.16f, 0.4f, slope) * Smooth(0.62f, 0.95f, north) * Smooth(0.05f, 0.35f, patch) * 0.22f;
                tree[i] = (MathF.Max(gallery, MathF.Max(grove * Smooth(0.2f, 0.1f, slope), hollow)) + 0.004f) * beach * (1 - Smooth(0.6f, 0.9f, slope));
                shrub[i] = (Smooth(0.09f, 0.26f, slope) * (0.25f + 0.75f * Smooth(0.25f, 0.85f, north)) * Smooth(-0.22f, 0.24f, patch + 0.3f * fine) + 0.05f * Smooth(0.10f, 0.4f, patch + 0.3f * fine) + 0.004f) * beach * (1 - Smooth(0.75f, 1.0f, slope));
                bluff[i] = coast && y > 22 ? Smooth(1300, 500, s) * Smooth(0.0f, 0.3f, patch) * 0.035f : 0;
            }
        });
        float kt = Budget(tree, DryTrees, 0.62f), ks = Budget(shrub, DryShrubs, 0.80f);

        Parallel.For(0, TreeField.ChunkN * TreeField.ChunkN, c =>
        {
            int cx = c % TreeField.ChunkN * per, cz = c / TreeField.ChunkN * per;
            var list = trees.Chunks[c]; list.Clear();
            for (int j = 0; j < per; j++)
                for (int i = 0; i < per; i++)
                {
                    int gx = cx + i, gz = cz + j, k = gz * n + gx; if (shrub[k] <= 0 && tree[k] <= 0) continue;
                    float r = Rand(gx, gz, seed + 11), pt = MathF.Min(tree[k] * kt, 0.62f), pb = bluff[k], ps = MathF.Min(shrub[k] * ks, 0.80f) * (1 - pt - pb);
                    int kind = r < pt ? 6 : r < pt + pb ? 3 : r < pt + pb + ps ? 8 : -1; if (kind < 0) continue;
                    float x = (gx + 0.5f + 0.86f * (Rand(gx, gz, seed + 12) - 0.5f)) * cell, z = (gz + 0.5f + 0.86f * (Rand(gx, gz, seed + 13) - 0.5f)) * cell;
                    if (hf.Sample(x, z) < 1.5f) continue;
                    float size = Rand(gx, gz, seed + 15), t = 0.35f * size + 0.65f * MathF.Sqrt(size);
                    // eucalyptus stand in clumps among the oaks
                    if (kind == 6 && Perlin(x / 170f, z / 170f, seed + 16) + 0.5f * (Rand(gx, gz, seed + 14) - 0.5f) < 0.17f) kind = 7;
                    float height = kind switch { 3 => Lerp(6, 13, t), 6 => Lerp(13, 29, t), 7 => Lerp(5.5f, 12.5f, t), _ => Lerp(1.0f, 3.1f, size * size * 0.6f + size * 0.4f) };
                    list.Add(new TreeInst { X = x, Z = z, Height = height, Rot = Rand(gx, gz, seed + 18) * MathF.Tau, Kind = (byte)kind });
                }
        });
        if (coast) BeachPalms(lay, hf, sea, trees);
    }

    /// <summary>A factor for the scores so that their sum comes out at the wanted number, with a limit per cell.</summary>
    static float Budget(float[] score, int want, float most)
    {
        float lo = 0, hi = 3;
        for (int it = 0; it < 14; it++)
        {
            float mid = (lo + hi) / 2; double sum = 0;
            for (int i = 0; i < score.Length; i += 7) sum += MathF.Min(score[i] * mid, most);
            if (sum * 7 > want) hi = mid; else lo = mid;
        }
        return (lo + hi) / 2;
    }

    /// <summary>Half a dozen small clusters of fan palms where the shore is low.</summary>
    static void BeachPalms(DryLayout lay, HeightField hf, float[] sea, TreeField trees)
    {
        var rng = new Random(lay.Seed + 77); int groups = 0;
        for (int tries = 0; tries < 4000 && groups < 7; tries++)
        {
            int ix = rng.Next(20, C - 20), iz = rng.Next(20, C - 20), c = iz * C + ix; float x = ix * 8, z = iz * 8, y = hf.Sample(x, z);
            if (sea[c] < 60 || sea[c] > 170 || y < 1.8f || y > 6 || hf.Slope(x, z) > 0.10f) continue;
            groups++;
            for (int k = 0; k < 9; k++)
            {
                float px = x + ((float)rng.NextDouble() - 0.5f) * 44, pz = z + ((float)rng.NextDouble() - 0.5f) * 44; if (hf.Sample(px, pz) < 1.7f) continue;
                trees.Add(new TreeInst { X = px, Z = pz, Height = 9 + 11 * (float)rng.NextDouble(), Rot = (float)rng.NextDouble() * MathF.Tau, Kind = 5 }, false);
            }
        }
    }
}