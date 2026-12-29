using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using static CityGame.EnvNoise;

namespace CityGame;

/// <summary>
/// The land around the first map, without end. One function of the place tells how high it stands, so it is the same whatever was bought
/// before and in which order: it carries on the coasts, rivers and heights found along the edge of the first map, and the farther out, the
/// more it goes its own way. Seen from the city it is drawn coarsely (TerrainView); a tile that is bought gets it in full, with trees.
/// Coordinates here count from the corner of the first map (W.TX and W.TZ give the shift).
/// </summary>
public sealed partial class FarLand
{
    /// <summary>Heights all the way round the first map, one every 8 m: north side eastwards, east side southwards, and on.</summary>
    public const int Around = 4096; const float Step = 8, S = W.Home, Loop = 4 * S;
    public readonly float[] Rim;
    readonly double[] _sum = new double[2 * Around + 1];
    readonly List<(float a, float len)> _seas = new(); readonly List<(int side, float at, float half)> _rivers = new();
    readonly int _seed; readonly MapKind _kind; public MapKind Kind => _kind; readonly bool _dry; readonly RealLand _real;

    public FarLand(int seed, MapKind kind, float[] rim)
    {
        _seed = seed * 31 + (int)kind * 977 + 4243; _kind = kind; _dry = kind >= MapKind.SanDiegoCoast; Rim = rim; if (kind == MapKind.SanDiegoReal) { _real = RealLand.SanDiego; return; }
        for (int i = 0; i < 2 * Around; i++) _sum[i + 1] = _sum[i] + Math.Max(rim[i % Around], 0);
        // stretches of water along the edge: wide ones are sea, narrow ones rivers
        int start = -1; for (int i = 0; i < Around; i++) if (rim[i] >= 0) { start = i; break; }
        if (start < 0) { _seas.Add((0, Loop)); return; }
        for (int k = 0; k < Around; k++)
        {
            int i = (start + k) % Around; if (rim[i] >= -0.2f) continue; int n = 0, dry = 0; float low = 0; while (k + n < Around && dry < 6) { float h = rim[(i + n) % Around]; dry = h >= -0.2f ? dry + 1 : 0; low = Math.Min(low, h); n++; } n -= dry;
            float len = n * Step; if (len >= 560) _seas.Add((i * Step, len)); else if (len >= 16 && low < -0.8f) { float mid = (i + n * 0.5f) * Step % Loop; int side = (int)(mid / S); _rivers.Add((side, side switch { 0 => mid, 1 => mid - S, 2 => 3 * S - mid, _ => 4 * S - mid }, len / 2)); }
            k += n;
        }
    }

    /// <summary>Reads the edge of the first map while it still stands alone.</summary>
    public static float[] Edge(HeightField hf)
    {
        var r = new float[Around]; int q = Around / 4; for (int i = 0; i < q; i++) { float a = i * Step; r[i] = hf.Sample(a, 0); r[q + i] = hf.Sample(S, a); r[2 * q + i] = hf.Sample(S - a, S); r[3 * q + i] = hf.Sample(0, S - a); }
        return r;
    }

    // ------------------------------------------------------------ the shape of it

    float Mean(float s, float half)
    {
        // whole samples only would make a step in the land every 20 m outwards
        double n = Math.Clamp(half / Step, 1, Around / 2 - 2), a = (s / Step - n) % Around; if (a < 0) a += Around; double To(double p) { int k = Math.Min((int)p, 2 * Around - 1); return _sum[k] + (p - k) * (_sum[k + 1] - _sum[k]); } return (float)((To(a + 2 * n + 1) - To(a)) / (2 * n + 1));
    }

    static float Wander(int i, float d, int seed) => 420 * Perlin(d / 1500 + 0.37f, i * 7.7f, seed + 71) * Smooth(0, 900, d) + 1300 * Perlin(d / 5200 + 0.21f, i * 3.1f, seed + 72) * Smooth(0, 4500, d);

    /// <summary>Height without the finest detail. Water: about how far it is to the shore, negative in the water.</summary>
    public float At(float x, float z, out float water)
    {
        if (_real != null) { float y = _real.At(x, z); water = y * 8; return y; }
        // just inside the first map, where a smooth curve looks back over the edge: as at the edge
        if (x > 0 && z > 0 && x < S && z < S) { float w = Math.Min(x, S - x), n = Math.Min(z, S - z); if (w < n) x = x < S / 2 ? 0 : S; else z = z < S / 2 ? 0 : S; }
        float qx = Math.Clamp(x, 0, S), qz = Math.Clamp(z, 0, S), d = MathF.Sqrt((x - qx) * (x - qx) + (z - qz) * (z - qz)), s = qz <= 0 ? qx : qx >= S ? S + qz : qz >= S ? 3 * S - qx : 4 * S - qz;
        s += 0.5f * d * Fbm(x / 3600, z / 3600, _seed + 1, 4) * Smooth(0, 900, d);
        float sea = 9000; foreach (var (a, len) in _seas)
        {
            if (len >= Loop) { sea = -9000; break; } float t = (s - a) % Loop; if (t < 0) t += Loop; float w = t < len ? -Math.Min(t, len - t) : Math.Min(t - len, Loop - t);
            if (len < 3400) w += len * 0.7f * Smooth(0, len * 1.6f, d); sea = Math.Min(sea, w); // bays and lakes close again
        }
        if (sea < 1200 && sea > -1200) sea += 60 * Fbm(x / 420, z / 420, _seed + 2, 3) * Smooth(0, 500, d);
        float river = 9000; for (int i = 0; i < _rivers.Count; i++)
        {
            var (side, at, half) = _rivers[i]; float along = side is 0 or 2 ? x : z, o = side switch { 0 => -z, 1 => x - S, 2 => z - S, _ => -x }; if (o < 0) continue;
            float c = at + Wander(i, o, _seed), lean = (at + Wander(i, o + 30, _seed) - c) / 30; river = Math.Min(river, MathF.Abs(along - c) / MathF.Sqrt(1 + lean * lean) - Math.Max(half, 9) * (1 + 0.25f * Perlin(o / 700, i, _seed + 3)));
        }
        if (!_dry) { float lake = (0.30f - Fbm(x / 2700, z / 2700, _seed + 4, 4)) * 1700 + (1 - Smooth(500, 2400, d)) * 1500; river = Math.Min(river, Math.Max(lake, -260)); }
        water = Math.Min(sea, river); if (water < 400) water += 8 * Fbm(x / 130, z / 130, _seed + 5, 2) * Smooth(0, 200, d);
        if (water <= 0)
        {
            float deep = (sea <= river ? Lerp(7, 26, Smooth(-150, -1700, water)) : river > -30 ? 4.5f : 9) * (1 + 0.2f * Perlin(x / 260, z / 260, _seed + 6)), fall = sea <= river ? _dry ? 0.045f : 0.11f : 0.16f; return -deep * (1 - MathF.Exp(water * fall / deep));
        }
        float land = _dry ? Dry(x, z, d, s, sea, river) : Green(x, z, d, s, water);
        return 1.9f * (1 - MathF.Exp(-water / (_dry && sea > river ? 6 : 32))) + Math.Max(land - 1.9f, 0) * Smooth(0, _dry ? 16 : 90, water);
    }

    /// <summary>How mountainous the country is around here, 0 to 1.</summary>
    float Range(float x, float z, float d) => Smooth(0.06f, 0.42f, Fbm(x / 10500, z / 10500, _seed + 11, 3)) * Smooth(1500, 7000, d);

    float Green(float x, float z, float d, float s, float water)
    {
        float edge = Mean(s, Math.Clamp(d * 0.4f, 40, 4000)), far = Smooth(0, 5000, d), level = Lerp(edge, 14 + 34 * Math.Max(0, 0.35f + Fbm(x / 6500, z / 6500, _seed + 12, 3)), far);
        float hills = Smooth(-0.05f, 0.42f, Fbm(x / 3600, z / 3600, _seed + 13, 3)), wx = x + 260 * Fbm(x / 1500, z / 1500, _seed + 14, 3), wz = z + 260 * Fbm(x / 1500, z / 1500, _seed + 15, 3), crest = Ridged(wx / 1500, wz / 1500, _seed + 16, 5), high = Range(x, z, d) + (1 - far) * Smooth(70, 260, edge) * 0.7f;
        float y = level + 62 * hills * (crest - 0.25f) + high * (20 + 330 * MathF.Pow(Ridged(wx / 3400, wz / 3400, _seed + 17, 6), 1.5f)) + 3 * Fbm(x / 500, z / 500, _seed + 18, 2);
        return Soft(Math.Max(y, 2.2f), 2.2f + 0.028f * water + 0.24f * Math.Max(0, water - 110), 9);
    }

    float Dry(float x, float z, float d, float s, float sea, float river)
    {
        float edge = Mean(s, Math.Clamp(d * 0.4f, 40, 4000)), far = Smooth(0, 5000, d), wx = x + 330 * Fbm(x / 1100, z / 1100, _seed + 21, 4), wz = z + 330 * Fbm(x / 1100, z / 1100, _seed + 22, 4), high = Range(x, z, d), y;
        if (_kind == MapKind.SanDiegoValley)
        {
            float hill = Smooth(-0.02f, 0.30f, Fbm(x / 3300, z / 3300, _seed + 23, 4)); y = Lerp(edge, 9 + 8 * Fbm(x / 2200, z / 2200, _seed + 24, 2), far) + hill * (22 + 170 * MathF.Pow(Ridged(wx / 1500, wz / 1500, _seed + 25, 6), 1.3f)) + high * 210 * Ridged(wx / 3000, wz / 3000, _seed + 26, 5);
        }
        else
        {
            float top = Lerp(edge * 1.06f, (_kind == MapKind.SanDiegoCoast ? 58 : 92) + 0.004f * Math.Min(sea, 9000) + 30 * Fbm(x / 4200, z / 4200, _seed + 27, 2), far);
            // level mesa tops, with canyons that branch the way water would have cut them
            float whole = Smooth(-0.34f, 0.16f, Fbm(x / 2900, z / 2900, _seed + 28, 2)), a = MathF.Abs(Fbm(wx / 1900, wz / 1900, _seed + 29, 3)), b = MathF.Abs(Fbm(wx / 760, wz / 760, _seed + 30, 3)); float cut = Math.Max(1 - Smooth(0.018f, 0.115f, a), 0.8f * (1 - Smooth(0.014f, 0.12f, b)) * (1 - Smooth(0.10f, 0.30f, a))) * whole;
            y = top - cut * Math.Min(76, Math.Max(0, top - 5)) * Smooth(0, 700, d) + high * (30 + 330 * MathF.Pow(Ridged(wx / 3300, wz / 3300, _seed + 31, 6), 1.4f));
        }
        y += 2.5f * Fbm(x / 600, z / 600, _seed + 32, 2);
        if (sea < 6000) y = Math.Min(y, Soft(24 + 11 * Perlin(x / 1500, z / 1500, _seed + 33) + 0.026f * Math.Max(sea, 0), 2 + 0.75f * Math.Max(0, sea - 58), 3)); // beach, bluff, terrace
        if (river < 3000) y = Soft(y, 2.4f + 0.0065f * Math.Min(river, 700) + 0.5f * Math.Max(0, river - 330 - 90 * Fbm(x / 700, z / 700, _seed + 34, 3)), 6);
        return Math.Max(y, 2);
    }

    /// <summary>The lower of two heights with the corner rounded off.</summary>
    static float Soft(float a, float b, float k) { float t = Math.Max(k - MathF.Abs(a - b), 0) / k; return Math.Min(a, b) - t * t * k * 0.25f; }

    // ------------------------------------------------------------ meeting what is there

    /// <summary>
    /// Where land that is there already ends, its height and this function differ a little. Those differences, noted every 32 m along the border,
    /// are carried out into the new land and fade away over 1.4 km, so the two meet without a step.
    /// </summary>
    public sealed class Seam
    {
        const float Cell = 1024; readonly Dictionary<(int, int), List<(float x, float z, float d)>> _at = new();
        public void Add(float x, float z, float d) { var k = ((int)MathF.Floor(x / Cell), (int)MathF.Floor(z / Cell)); if (!_at.TryGetValue(k, out var l)) _at[k] = l = new(); l.Add((x, z, d)); }
        public float this[float x, float z]
        {
            get
            {
                int cx = (int)MathF.Floor(x / Cell), cz = (int)MathF.Floor(z / Cell); float near = 1e12f; double sum = 0, all = 0;
                for (int j = -2; j <= 2; j++) for (int i = -2; i <= 2; i++) if (_at.TryGetValue((cx + i, cz + j), out var l)) foreach (var (px, pz, d) in l) { float r = (px - x) * (px - x) + (pz - z) * (pz - z); near = Math.Min(near, r); double w = 1.0 / ((r + 150.0) * (r + 150.0)); sum += w * d; all += w; }
                return all == 0 ? 0 : (float)(sum / all) * (1 - Smooth(0, 1400, MathF.Sqrt(near)));
            }
        }
    }

    /// <summary>Fills every tile of the square that is not kept: the bought ones in full, the rest only as a view of what lies there.</summary>
    public void Fill(HeightField hf, bool[] kept, bool[] fresh)
    {
        var done = (bool[])kept.Clone(); _there = (bool[])kept.Clone(); Pass(hf, done, fresh, true); for (int i = 0; i < done.Length; i++) done[i] |= fresh[i]; var rest = new bool[done.Length]; for (int i = 0; i < done.Length; i++) rest[i] = !done[i]; Pass(hf, done, rest, false);
    }

    void Pass(HeightField hf, bool[] kept, bool[] make, bool full)
    {
        int T = W.Tiles, N = W.HN, q = W.TileN; if (Array.TrueForAll(make, x => !x)) return; float ox = W.TX * W.Tile, oz = W.TZ * W.Tile; bool Has(int x, int z) => x >= 0 && z >= 0 && x < T && z < T && kept[z * T + x];
        // the border of what is there, against the land as it would be
        var seam = new Seam(); for (int z = 0; z < T; z++) for (int x = 0; x < T; x++) if (kept[z * T + x])
            for (int side = 0; side < 4; side++)
            {
                if (Has(x + (side == 1 ? 1 : side == 3 ? -1 : 0), z + (side == 0 ? -1 : side == 2 ? 1 : 0))) continue;
                for (int i = 0; i <= q; i += 8) { int hx = side is 0 or 2 ? x * q + i : (side == 1 ? x + 1 : x) * q, hz = side is 1 or 3 ? z * q + i : (side == 2 ? z + 1 : z) * q; float wx = hx * 4f + ox, wz = hz * 4f + oz; seam.Add(wx, wz, hf.H[hz * N + hx] - At(wx, wz, out _)); }
            }
        for (int tz = 0; tz < T; tz++) for (int tx = 0; tx < T; tx++) if (make[tz * T + tx])
        {
            var y = full ? Whole(tx * W.Tile + ox, tz * W.Tile + oz) : Rough(tx * W.Tile + ox, tz * W.Tile + oz); const int c = 128; var fix = new float[(c + 1) * (c + 1)]; int X = tx, Z = tz; Parallel.For(0, c + 1, j => { for (int i = 0; i <= c; i++) fix[j * (c + 1) + i] = seam[(X + i / (float)c) * W.Tile + ox, (Z + j / (float)c) * W.Tile + oz]; });
            Parallel.For(0, q + 1, j => { int a = Math.Min(j >> 3, c - 1); float v = j / 8f - a; for (int i = 0; i <= q; i++) { int b = Math.Min(i >> 3, c - 1), k = a * (c + 1) + b; float u = i / 8f - b; y[j * (q + 1) + i] += Lerp(Lerp(fix[k], fix[k + 1], u), Lerp(fix[k + c + 1], fix[k + c + 2], u), v); } });
            // the last bit, sample by sample, over 60 m: how far off this land is at the nearest point of each tile that is there, corners too, so that two new tiles beside each other do the same
            var near = new List<(int dx, int dz, float[] mx, float[] mz)>(); for (int dz = -1; dz <= 1; dz++) for (int dx = -1; dx <= 1; dx++) if ((dx != 0 || dz != 0) && Has(tx + dx, tz + dz)) near.Add((dx, dz, Bends(hf, y, X, Z, dx, dz, true), Bends(hf, y, X, Z, dx, dz, false)));
            if (near.Count > 0)
            {
                var raw = (float[])y.Clone(); const int reach = Bent; Parallel.For(0, q + 1, j =>
                {
                    for (int i = 0; i <= q; i++)
                    {
                        if (j > reach && j < q - reach && i == reach + 1) i = q - reach; float sum = 0, all = 0, best = 1e9f, lean = 0; foreach (var (dx, dz, mx, mz) in near) { int a = dx < 0 ? 0 : dx > 0 ? q : i, b = dz < 0 ? 0 : dz > 0 ? q : j; float r = (a - i) * (a - i) + (b - j) * (b - j); if (r >= reach * reach) continue; best = Math.Min(best, r); float w = 1 / (r * r + 1e-5f); sum += w * (hf.H[(Z * q + b) * N + X * q + a] - raw[b * (q + 1) + a]); all += w; int k = 1 + (int)(MathF.Sqrt(r) / 3); if (mx != null) lean += w * Mid(mx, b, k) * Math.Abs(a - i); if (mz != null) lean += w * Mid(mz, a, k) * Math.Abs(b - j); }
                        if (all > 0) y[j * (q + 1) + i] = Meet(raw[j * (q + 1) + i], sum / all, lean / all, MathF.Sqrt(best));
                    }
                });
            }
            for (int j = 0; j <= q; j++) for (int i = 0; i <= q; i++)
            {
                if ((i == 0 || j == 0 || i == q || j == q) && (i == 0 && Has(tx - 1, tz) || i == q && Has(tx + 1, tz) || j == 0 && Has(tx, tz - 1) || j == q && Has(tx, tz + 1) || i == 0 && j == 0 && Has(tx - 1, tz - 1) || i == q && j == 0 && Has(tx + 1, tz - 1) || i == 0 && j == q && Has(tx - 1, tz + 1) || i == q && j == q && Has(tx + 1, tz + 1))) continue;
                hf.H[(tz * q + j) * N + tx * q + i] = y[j * (q + 1) + i];
            }
        }
    }

    /// <summary>One tile, one height every 32 m and straight lines between.</summary>
    float[] Rough(float ox, float oz)
    {
        const int c = 128, q = W.TileN; var g = new float[(c + 1) * (c + 1)]; Parallel.For(0, c + 1, j => { for (int i = 0; i <= c; i++) g[j * (c + 1) + i] = At(ox + i * 32, oz + j * 32, out _); });
        var o = new float[(q + 1) * (q + 1)]; Parallel.For(0, q + 1, j => { int a = Math.Min(j >> 3, c - 1); float v = j / 8f - a; for (int i = 0; i <= q; i++) { int b = Math.Min(i >> 3, c - 1), k = a * (c + 1) + b; float u = i / 8f - b; o[j * (q + 1) + i] = Lerp(Lerp(g[k], g[k + 1], u), Lerp(g[k + c + 1], g[k + c + 2], u), v); } });
        return o;
    }

    static float Cubic(float a, float b, float c, float d) => (9 * (b + c) - a - d) * 0.0625f;

    /// <summary>One tile in full: every 8 m from the function, a smooth curve between, then rock and gullies where it is steep.</summary>
    float[] Whole(float ox, float oz, int qx = W.TileN, int qz = W.TileN, Func<int, int, float> bold = null)
    {
        const int pad = 3; int c = qx / 2 + 1 + 2 * pad, cz = qz / 2 + 1 + 2 * pad; var g = new float[c * cz]; Parallel.For(0, cz, j => { for (int i = 0; i < c; i++) g[j * c + i] = At(ox + (i - pad) * 8, oz + (j - pad) * 8, out _); });
        float G(int i, int j) => (i & 1) == 0 ? (j & 1) == 0 ? g[(j >> 1) * c + (i >> 1)] : Cubic(g[((j >> 1) - 1) * c + (i >> 1)], g[(j >> 1) * c + (i >> 1)], g[((j >> 1) + 1) * c + (i >> 1)], g[((j >> 1) + 2) * c + (i >> 1)]) : Row(i, j); float Row(int i, int j) => Cubic(G(i - 3, j), G(i - 1, j), G(i + 1, j), G(i + 3, j));
        var o = new float[(qx + 1) * (qz + 1)]; Parallel.For(0, qz + 1, j =>
        {
            for (int i = 0; i <= qx; i++)
            {
                int a = i + 2 * pad, b = j + 2 * pad; float y = G(a, b); if (y > 1.5f && _real == null)
                {
                    int ca = a >> 1, cb = b >> 1; float gx = (g[cb * c + ca + 1] - g[cb * c + ca - 1]) / 16, gz = (g[(cb + 1) * c + ca] - g[(cb - 1) * c + ca]) / 16, slope = MathF.Sqrt(gx * gx + gz * gz), rough = Smooth(0.16f, 0.55f, slope) * Smooth(2, 9, y) * (bold?.Invoke(i, j) ?? 1), x = ox + i * 4, z = oz + j * 4;
                    if (rough > 0.01f) y += rough * ((_dry ? 4.5f : 7) * (Ridged(x / (_dry ? 62 : 75), z / (_dry ? 62 : 75), _seed + 81, 3) - 0.5f) + 0.9f * Perlin(x / 11, z / 11, _seed + 82)); y += 0.2f * Smooth(2, 6, y) * Perlin(x / 85, z / 85, _seed + 83);
                }
                o[j * (qx + 1) + i] = y;
            }
        });
        return o;
    }

    // ------------------------------------------------------------ what grows on it

    /// <summary>The first map itself, where the land is real and nothing has to be made up.</summary>
    public void First(HeightField hf, TreeField trees)
    {
        int n = W.HomeN; Array.Copy(Whole(0, 0, n - 1, n - 1), hf.H, n * n); int side = (int)(W.Home / 128); Parallel.For(0, side * side, c => { var l = trees.Chunks[c]; l.Clear(); Plant(l, c % side, c / side, trees, null, hf.Sample, hf.Normal); });
    }

    /// <summary>One tile exactly as a new map has it, counted from the corner of the first map.</summary>
    internal float[] Fresh(int tx, int tz) => Whole(tx * W.Tile, tz * W.Tile);

    /// <summary>Trees for one tile that was bought, in the city's own coordinates.</summary>
    public int Plant(HeightField hf, TreeField trees, int tx, int tz)
    {
        const int side = 32; int all = 0;
        Parallel.For(0, side * side, c =>
        {
            var list = trees.Chunks[(tz * side + c / side) * TreeField.ChunkN + tx * side + c % side]; list.Clear(); Plant(list, tx * side + c % side, tz * side + c / side, trees, _there, hf.Sample, hf.Normal);
            System.Threading.Interlocked.Add(ref all, list.Count);
        });
        return all;
    }
}

public static partial class MapGenerator
{
    /// <summary>One 8 m spot of new land in green country: woods in clumps, denser on slopes, thinner high up.</summary>
    internal static void GreenPlant(List<TreeInst> to, float x, float z, float wx, float wz, float y, float slope, int kx, int kz, int seed)
    {
        float d = GreenDense(wx, wz, y, slope, seed, out float limit);
        if (Rand(kx, kz, seed + 11) >= d * limit) return; var t = Pick(kx, kz, wx, wz, y, d, seed, y < 5 ? 60 : 400); t.X = x; t.Z = z; to.Add(t);
    }

    /// <summary>One 8 m spot of dry country: scrub on slopes that look north, oaks in the canyons, a few eucalyptus groves on the flats.</summary>
    internal static void DryPlant(List<TreeInst> to, float x, float z, float wx, float wz, float y, float slope, float north, int kx, int kz, int seed)
    {
        float tree = DryDense(wx, wz, slope, north, seed, out float patch), fine = Perlin(wx / 55, wz / 55, seed + 4);
        float shrub = (Smooth(0.09f, 0.26f, slope) * (0.25f + 0.75f * Smooth(0.25f, 0.85f, north)) * Smooth(-0.22f, 0.24f, patch + 0.3f * fine) + 0.05f * Smooth(0.10f, 0.4f, patch + 0.3f * fine) + 0.004f) * (1 - Smooth(0.75f, 1.0f, slope));
        float r = Rand(kx, kz, seed + 11), pt = Math.Min(tree * 0.62f, 0.62f), ps = Math.Min(shrub * 0.9f, 0.8f) * (1 - pt); int kind = r < pt ? 6 : r < pt + ps ? 8 : -1; if (kind < 0) return; float size = Rand(kx, kz, seed + 15), t = 0.35f * size + 0.65f * MathF.Sqrt(size);
        if (kind == 6 && Perlin(wx / 170, wz / 170, seed + 16) + 0.5f * (Rand(kx, kz, seed + 14) - 0.5f) < 0.17f) kind = 7;
        to.Add(new TreeInst { X = x, Z = z, Height = kind switch { 6 => Lerp(13, 29, t), 7 => Lerp(5.5f, 12.5f, t), _ => Lerp(1.0f, 3.1f, size * size * 0.6f + size * 0.4f) }, Rot = Rand(kx, kz, seed + 18) * MathF.Tau, Kind = (byte)kind });
    }
}
