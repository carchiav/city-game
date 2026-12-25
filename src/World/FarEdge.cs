using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using static CityGame.EnvNoise;

namespace CityGame;

/// <summary>Where the country begins that is not the city's: how its ground and its woods carry on from the land beside it.</summary>
public sealed partial class FarLand
{
    /// <summary>The tiles that were there before the last ones were bought: their woods grow on over the old edge.</summary>
    bool[] _there;
    /// <summary>Over how many samples new ground bends from the slope of the old into its own.</summary>
    const int Bent = 32;

    /// <summary>The mean of a list around a place.</summary>
    static float Mid(float[] m, int i, int k) { if (m.Length == 1) return m[0]; float sum = 0; int a = Math.Max(i - k, 0), b = Math.Min(i + k, m.Length - 1); for (int x = a; x <= b; x++) sum += m[x]; return sum / (b - a + 1); }
    static float Bend(float within, float beyond, float height) => Math.Clamp(within - beyond, -3f, 3f) * Smooth(2, 9, height);
    /// <summary>New ground so many samples from the old: it starts at the height of the old, goes on with its slope, and is itself again after 60 and 128 m. Land stays land and water stays water.</summary>
    static float Meet(float raw, float off, float lean, float r)
    {
        float y = raw + off * (1 - Smooth(0, 15, r)); lean *= 1 - Smooth(0, Bent, r); return lean > 0 ? y + lean * Smooth(0.5f, 6, y) : Math.Max(y + lean, Math.Min(y, 2.2f));
    }
    /// <summary>How much steeper a tile that is there climbs towards a new one than the new one goes on, all along the side between them, in metres a sample.</summary>
    static float[] Bends(HeightField hf, float[] y, int X, int Z, int dx, int dz, bool x)
    {
        if ((x ? dx : dz) == 0) return null; const int q = W.TileN, k = 3; int N = W.HN; var m = new float[dx != 0 && dz != 0 ? 1 : q + 1]; int sx = x ? dx * k : 0, sz = x ? 0 : dz * k;
        for (int i = 0; i < m.Length; i++) { int a = dx < 0 ? 0 : dx > 0 ? q : i, b = dz < 0 ? 0 : dz > 0 ? q : i, at = (Z * q + b) * N + X * q + a; m[i] = Bend((hf.H[at] - hf.H[at + sz * N + sx]) / k, (y[(b - sz) * (q + 1) + a - sx] - y[b * (q + 1) + a]) / k, hf.H[at]); }
        return m;
    }

    /// <summary>Shapes the strip around the square as it would be if it were bought.</summary>
    public void Skirt(Apron ap)
    {
        var H = ap.Hf.H; int N = W.HN; const int R = Apron.R; float ox = W.TX * W.Tile, oz = W.TZ * W.Tile; var seam = new Seam(); void Note(int x, int z) { float wx = x * 4f + ox, wz = z * 4f + oz; seam.Add(wx, wz, H[z * N + x] - At(wx, wz, out _)); }
        for (int i = 0; i < N; i += 8) { Note(i, 0); Note(i, N - 1); Note(0, i); Note(N - 1, i); }
        var strips = new (int x0, int z0, int nx, int nz, int ux, int uz)[] { (-R, -R, N - 1 + 2 * R, R, 0, -1), (-R, N - 1, N - 1 + 2 * R, R, 0, 1), (-R, 0, R, N - 1, -1, 0), (N - 1, 0, R, N - 1, 1, 0) }; var raws = new float[4][]; var off = new float[4][]; var bend = new float[4][];
        float Away(int x, int z) { int u = Math.Max(Math.Max(-x, x - N + 1), 0), v = Math.Max(Math.Max(-z, z - N + 1), 0); return MathF.Sqrt(u * u + v * v); }
        for (int s = 0; s < 4; s++)
        {
            // rock and gullies fade towards the outer side, where the coarse country begins
            var (x0, z0, nx, nz, ux, uz) = strips[s]; var raw = raws[s] = Whole(ox + x0 * 4f, oz + z0 * 4f, nx, nz, (i, j) => 1 - Smooth(80, 118, Away(x0 + i, z0 + j))); int fx = nx / 8, fz = nz / 8; var fix = new float[(fx + 1) * (fz + 1)];
            Parallel.For(0, fz + 1, j => { for (int i = 0; i <= fx; i++) fix[j * (fx + 1) + i] = seam[ox + (x0 + i * 8) * 4f, oz + (z0 + j * 8) * 4f]; });
            Parallel.For(0, nz + 1, j => { int a = Math.Min(j >> 3, fz - 1); float v = j / 8f - a; for (int i = 0; i <= nx; i++) { int b = Math.Min(i >> 3, fx - 1), k = a * (fx + 1) + b; float u = i / 8f - b; raw[j * (nx + 1) + i] += Lerp(Lerp(fix[k], fix[k + 1], u), Lerp(fix[k + fx + 1], fix[k + fx + 2], u), v); } });
            float Raw(int x, int z) => raw[(z - z0) * (nx + 1) + x - x0]; off[s] = new float[N]; bend[s] = new float[N];
            for (int i = 0; i < N; i++) { int x = ux == 0 ? i : ux < 0 ? 0 : N - 1, z = uz == 0 ? i : uz < 0 ? 0 : N - 1; float h = H[z * N + x], r = Raw(x, z); off[s][i] = h - r; bend[s][i] = Bend((h - H[(z - uz * 3) * N + x - ux * 3]) / 3, (Raw(x + ux * 3, z + uz * 3) - r) / 3, h); }
        }
        for (int s = 0; s < 4; s++)
        {
            var (x0, z0, nx, nz, _, _) = strips[s]; var raw = raws[s]; Parallel.For(0, nz + 1, j =>
            {
                for (int i = 0; i <= nx; i++)
                {
                    int x = x0 + i, z = z0 + j; if (!ap.Out(x, z)) continue; float y = raw[j * (nx + 1) + i], r = Away(x, z); if (r < Bent)
                    {
                        int cx = Math.Clamp(x, 0, N - 1), cz = Math.Clamp(z, 0, N - 1), u = Math.Abs(x - cx), v = Math.Abs(z - cz), sx = x < 0 ? 2 : 3, sz = z < 0 ? 0 : 1, k = 1 + (int)(r / 3), w = (int)(r / 2); float t = u / (float)(u + v), o = 0, lean = 0;
                        if (u > 0) { o += t * Mid(off[sx], cz, w); lean += u * Mid(bend[sx], cz, k); } if (v > 0) { o += (1 - t) * Mid(off[sz], cx, w); lean += v * Mid(bend[sz], cx, k); } y = Meet(y, o, lean, r);
                    }
                    ap.H[ap.Index(x, z)] = y;
                }
            });
        }
    }

    // ------------------------------------------------------------ woods

    /// <summary>The nearest point of the tiles in a list, which of them it is on, and how far away. Looks one tile around.</summary>
    public static float Nearest(bool[] there, float x, float z, out Vector2 at, out int tx, out int tz)
    {
        int T = W.Tiles, cx = (int)MathF.Floor(x / W.Tile), cz = (int)MathF.Floor(z / W.Tile); float best = W.Tile * W.Tile; at = new Vector2(x, z); tx = tz = -9;
        for (int j = Math.Max(cz - 1, 0); j <= Math.Min(cz + 1, T - 1); j++) for (int i = Math.Max(cx - 1, 0); i <= Math.Min(cx + 1, T - 1); i++)
        {
            if (!there[j * T + i]) continue; float qx = Math.Clamp(x, i * W.Tile, (i + 1) * W.Tile), qz = Math.Clamp(z, j * W.Tile, (j + 1) * W.Tile), d = (qx - x) * (qx - x) + (qz - z) * (qz - z); if (d < best || tx < 0 && d <= best) { best = d; at = new Vector2(qx, qz); tx = i; tz = j; }
        }
        return MathF.Sqrt(best);
    }

    /// <summary>
    /// What grows on 128 m of new land, bought or only seen from the city. Close to land that is there its woods carry on, as if in a mirror that is not quite even: the same kinds, as dense, with the same clearings.
    /// Farther out the woods follow their own rule. So no wood ends where the land of the city does, and what one sees is what one gets.
    /// </summary>
    public void Plant(List<TreeInst> to, int cx, int cz, TreeField trees, bool[] there, Func<float, float, float> ground, Func<float, float, Vector3> normal)
    {
        const int per = 16; int seed = _seed + 900; float ox = cx * 128f, oz = cz * 128f, ax = ox + W.TX * W.Tile, az = oz + W.TZ * W.Tile; Dictionary<(int, int), TreeInst> old = null; HashSet<int> read = null;
        for (int j = 0; j < per; j++) for (int i = 0; i < per; i++)
        {
            float lx = (i + 0.5f) * 8, lz = (j + 0.5f) * 8, wx = ax + lx, wz = az + lz; int kx = (int)MathF.Floor(wx / 8), kz = (int)MathF.Floor(wz / 8); float x = ox + lx + 6.9f * (Rand(kx, kz, seed + 12) - 0.5f), z = oz + lz + 6.9f * (Rand(kx, kz, seed + 13) - 0.5f), y = ground(x, z); if (y < 1.7f) continue; var n = normal(x, z); float slope = MathF.Sqrt(n.X * n.X + n.Z * n.Z) / n.Y;
            if (there != null)
            {
                float d = Nearest(there, x, z, out var q, out int tx, out int tz), w = tx < 0 ? 0 : 1 - Smooth(40, 400, d + 80 * Perlin(wx / 190, wz / 190, seed + 31)); if (w > 0 && Rand(kx, kz, seed + 32) < w)
                {
                    float sway = 30 * Smooth(0, 70, d), px = Math.Clamp(2 * q.X - x + sway * Perlin(wx / 85, wz / 85, seed + 33), tx * W.Tile + 1, (tx + 1) * W.Tile - 1), pz = Math.Clamp(2 * q.Y - z + sway * Perlin(wx / 85, wz / 85, seed + 34), tz * W.Tile + 1, (tz + 1) * W.Tile - 1);
                    int c = TreeField.ChunkIndex(px, pz); old ??= new(); read ??= new(); if (read.Add(c)) foreach (var t in trees.Chunks[c]) if (!City.IsStreetTree(t) && t.Kind >= 5 == _dry) old[((int)(t.X / 8), (int)(t.Z / 8))] = t;
                    if (slope < 0.85f && old.TryGetValue(((int)(px / 8), (int)(pz / 8)), out var like)) { like.X = x; like.Z = z; like.Height *= 0.9f + 0.2f * Rand(kx, kz, seed + 35); like.Rot = Rand(kx, kz, seed + 18) * MathF.Tau; to.Add(like); } continue;
                }
            }
            if (_dry) MapGenerator.DryPlant(to, x, z, wx, wz, y, slope, 0.5f - 0.9f * n.Z, kx, kz, seed); else MapGenerator.GreenPlant(to, x, z, wx, wz, y, slope, kx, kz, seed);
        }
    }

    /// <summary>
    /// A picture of the woods around the city, to paint them where no real trees are drawn: red the share of 8 m spots with a tree, green how far it is to the city's land (white 1024 m), blue how many of the trees are firs.
    /// Near the city it counts the trees that stand there, farther out it follows the same rule as Plant.
    /// </summary>
    public Image Woods(Apron ap, IEnumerable<List<TreeInst>> near)
    {
        const int m = 1024, F = Apron.FarN; float at = ap.Box.X, reach = ap.Box.Z, per = reach / m, step = reach / F; var own = W.Now.own; int seed = _seed + 900; var all = new int[m * m]; var firs = new int[m * m]; var px = new byte[m * m * 3]; var H = ap.Far;
        foreach (var l in near) foreach (var t in l) if (t.Height > 5) { int k = (int)((t.Z - at) / per) * m + (int)((t.X - at) / per); all[k]++; if (t.Kind == 3) firs[k]++; }
        Parallel.For(0, m, j =>
        {
            for (int i = 0; i < m; i++)
            {
                float x = at + (i + 0.5f) * per, z = at + (j + 0.5f) * per, wx = x + W.TX * W.Tile, wz = z + W.TZ * W.Tile, d = Math.Min(1024, Nearest(own, x, z, out _, out _, out _)), k = Smooth(400, 480, d), share = 0, fir = 0;
                if (k > 0)
                {
                    float u = Math.Clamp((x - at) / step - 0.5f, 1, F - 2.01f), v = Math.Clamp((z - at) / step - 0.5f, 1, F - 2.01f); int a = (int)u, b = (int)v, c = b * F + a; float y = Lerp(Lerp(H[c], H[c + 1], u - a), Lerp(H[c + F], H[c + F + 1], u - a), v - b);
                    if (y > 1.7f) { float gx = (H[c + 1] - H[c - 1]) / (2 * step), gz = (H[c + F] - H[c - F]) / (2 * step), slope = MathF.Sqrt(gx * gx + gz * gz); if (_dry) share = Math.Min(0.62f, 0.62f * MapGenerator.DryDense(wx, wz, slope, 0.5f + 0.9f * gz / MathF.Sqrt(1 + slope * slope), seed, out _)); else { share = MapGenerator.GreenDense(wx, wz, y, slope, seed, out float limit); share *= limit; fir = MapGenerator.Firs(wx, wz, y, seed, out _); } }
                }
                int q = j * m + i, n = all[q]; if (k < 1) { share = Lerp(Math.Min(1, n * 64 / (per * per)), share, k); fir = Lerp(n > 0 ? firs[q] / (float)n : 0, fir, k); }
                px[q * 3] = (byte)(share * 255 + 0.5f); px[q * 3 + 1] = (byte)(d / 1024 * 255 + 0.5f); px[q * 3 + 2] = (byte)(fir * 255 + 0.5f);
            }
        });
        return Image.CreateFromData(m, m, false, Image.Format.Rgb8, px);
    }
}

public static partial class MapGenerator
{
    /// <summary>How thick the woods are at a spot of new green country, 0 to about 0.8, before slope and height thin them out (limit).</summary>
    internal static float GreenDense(float wx, float wz, float y, float slope, int seed, out float limit)
    {
        limit = (1 - Smooth(0.6f, 0.9f, slope)) * (1 - Smooth(230, 330, y)); if (limit <= 0) return 0; float ux = 160 * Perlin(wx / 420, wz / 420, seed + 1), uz = 160 * Perlin(wx / 420, wz / 420, seed + 2);
        return Density(Fbm((wx + ux) / 1150, (wz + uz) / 1150, seed + 3, 5, 0.55f) + 0.14f * Smooth(0.04f, 0.3f, slope) + 0.12f * Smooth(6, 2, y) + 0.15f * Perlin(wx / 260, wz / 260, seed + 4), 0.17f); // as many woods as the first map has (TreeTarget)
    }
    /// <summary>The share of firs among the trees at a place.</summary>
    internal static float Firs(float x, float z, float y, int seed, out float patch) { patch = Perlin(x / 310f, z / 310f, seed + 16); return Smooth(0.05f, 0.45f, patch + Smooth(45, 150, y) * 0.9f) * 0.92f + 0.03f; }
    /// <summary>How thick oaks and eucalyptus stand at a spot of dry country.</summary>
    internal static float DryDense(float wx, float wz, float slope, float north, int seed, out float patch)
    {
        patch = Fbm(wx / 210, wz / 210, seed + 3, 4, 0.6f); float grove = Smooth(0.31f, 0.42f, Fbm(wx / 520, wz / 520, seed + 5, 3)) * 0.65f * Smooth(0.2f, 0.1f, slope), hollow = Smooth(0.16f, 0.4f, slope) * Smooth(0.62f, 0.95f, north) * Smooth(0.0f, 0.3f, patch) * 0.45f; return (Math.Max(grove, hollow) + 0.004f) * (1 - Smooth(0.6f, 0.9f, slope));
    }
}
