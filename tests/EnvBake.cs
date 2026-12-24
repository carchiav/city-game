using System;
using System.Threading.Tasks;
using Godot;
using static CityGame.EnvNoise;

namespace CityGame;

/// <summary>
/// Dev tool, not part of the game: makes the textures in assets/env from the project's source textures and from code.
/// Run tests/EnvBake.tscn -- --what all|ground|meadow|cloud|water|leaf (leaf also redraws the impostors). Needs a window: texture arrays cannot be saved headless.
/// </summary>
public partial class EnvBake : Node
{
    const string Dir = "res://assets/env/";

    public override void _Ready()
    {
        string what = ShotRig.Arg("what", "all"), preview = ShotRig.Arg("out", "");
        bool all = what == "all";
        if (all || what == "ground") Ground();
        if (all || what == "meadow") Meadow(preview);
        if (all || what == "cloud") Clouds(preview);
        if (all || what == "water") Water();
        if (all || what == "leaf") Leaves(preview);
        GetTree().Quit();
    }

    static void Save(Resource r, string name)
    {
        var err = ResourceSaver.Save(r, Dir + name, ResourceSaver.SaverFlags.Compress);
        GD.Print($"[bake] {name}: {err}");
    }

    static void SaveArray(Image[] images, string name)
    {
        var t = new Texture2DArray(); t.CreateFromImages(new Godot.Collections.Array<Image>(images)); Save(t, name);
    }

    static Image Load(string tex, string map)
    {
        var img = GD.Load<Texture2D>($"res://assets/textures/{tex}/{map}.jpg").GetImage();
        if (img.IsCompressed()) img.Decompress();
        img.ClearMipmaps(); img.Convert(Image.Format.Rgb8);
        return img;
    }

    // ---------------------------------------------------------------- ground layers

    /// <summary>Layers: 0 grass_a, 1 grass_b, 2 dirt, 3 rock, 4 sand. Albedo with a height value in alpha, and a normal array.</summary>
    static void Ground()
    {
        string[] src = { "grass_a", "grass_b", "dirt", "rock", "gravel_b" };
        var alb = new Image[5]; var nrm = new Image[5];
        for (int l = 0; l < 5; l++)
        {
            var c = Load(src[l], "color"); int n = c.GetWidth(); var d = c.GetData();
            var o = new byte[n * n * 4];
            // remove large blotches so the repeat does not show from the air; the average colour stays
            var low = LowPass(d, n, 8); Vector3 mean = Vector3.Zero;
            foreach (var v in low) mean += v; mean /= low.Length;
            float flat = l == 3 ? 0.65f : l == 2 ? 0.85f : 0.9f;
            int layer = l;
            Parallel.For(0, n, y =>
            {
                for (int x = 0; x < n; x++)
                {
                    int i = (y * n + x) * 3, k = (y * n + x) * 4;
                    var p = new Vector3(d[i], d[i + 1], d[i + 2]) / 255f; var lo = SampleLow(low, 8, (x + 0.5f) / n, (y + 0.5f) / n);
                    p *= new Vector3(Lerp(1, mean.X / lo.X, flat), Lerp(1, mean.Y / lo.Y, flat), Lerp(1, mean.Z / lo.Z, flat));
                    float lum = p.X * 0.3f + p.Y * 0.6f + p.Z * 0.1f, ml = mean.X * 0.3f + mean.Y * 0.6f + mean.Z * 0.1f;
                    if (layer == 4) { float s = Lerp(ml, lum, 0.6f) / ml; p = new Vector3(0.71f, 0.62f, 0.47f) * s; }
                    if (layer == 2) { p = p.Lerp(new Vector3(0.50f, 0.41f, 0.29f) * (lum / ml), 0.72f); }
                    if (layer == 3) { p = p.Lerp(new Vector3(0.47f, 0.45f, 0.42f) * (lum / ml), 0.75f); }
                    o[k] = B(p.X); o[k + 1] = B(p.Y); o[k + 2] = B(p.Z); o[k + 3] = B(0.5f + (lum - ml) * 1.6f);
                }
            });
            var a = Image.CreateFromData(n, n, false, Image.Format.Rgba8, o);
            a.GenerateMipmaps(); a.Compress(Image.CompressMode.S3Tc, Image.CompressSource.Srgb); alb[l] = a;
            var m = Load(src[l], "normal"); m.GenerateMipmaps(true); m.Compress(Image.CompressMode.S3Tc, Image.CompressSource.Normal); nrm[l] = m;
            GD.Print($"[bake] {src[l]} mean {mean * 255}, {a.GetFormat()}, {m.GetFormat()}");
        }
        SaveArray(alb, "ground_albedo.res"); SaveArray(nrm, "ground_normal.res");
    }

    static byte B(float v) => (byte)Math.Clamp(v * 255f + 0.5f, 0, 255);

    static Vector3[] LowPass(byte[] d, int n, int m)
    {
        var o = new Vector3[m * m]; int s = n / m;
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { int i = (y * n + x) * 3; o[y / s * m + x / s] += new Vector3(d[i], d[i + 1], d[i + 2]) / 255f; }
        for (int i = 0; i < o.Length; i++) o[i] /= s * s;
        return o;
    }

    static Vector3 SampleLow(Vector3[] p, int m, float u, float v)
    {
        float x = u * m - 0.5f + m, y = v * m - 0.5f + m; int xi = (int)x, yi = (int)y; float fx = x - xi, fy = y - yi;
        Vector3 P(int a, int b) => p[(b % m) * m + a % m];
        return P(xi, yi).Lerp(P(xi + 1, yi), fx).Lerp(P(xi, yi + 1).Lerp(P(xi + 1, yi + 1), fx), fy);
    }

    /// <summary>
    /// Tiling masks for the look of open land. R = clumps from half a metre up, G = big ragged patches, B = tufts and weeds, A = another ragged mask.
    /// </summary>
    static void Meadow(string preview)
    {
        const int N = 1024; var a = new Vector2[N * N]; var b = new Vector2[N * N];
        Parallel.For(0, N, y =>
        {
            for (int x = 0; x < N; x++)
            {
                float u = x / (float)N, v = y / (float)N;
                float wx = 0.05f * Tile(u, v, 6, 301, 4), wy = 0.05f * Tile(u, v, 6, 302, 4);
                float clump = Rough(u + wx * 0.4f, v + wy * 0.4f, 9, 310, 6, 0.72f), patch = Rough(u + wx, v + wy, 3, 320, 8, 0.56f), mask = Rough(u + wy, v + wx, 5, 340, 7, 0.60f);
                float tuft = 1 - Worley((u + wx * 0.3f + 2) * 90, (v + wy * 0.3f + 2) * 90, 330, 90) * 1.25f + 0.55f * Tile(u, v, 24, 331, 3) + 0.4f * Tile(u, v, 6, 332, 2);
                a[y * N + x] = new Vector2(clump, patch); b[y * N + x] = new Vector2(tuft, mask);
            }
        });
        Stretch(a, true); Stretch(a, false); Stretch(b, true); Stretch(b, false);
        var d = new byte[N * N * 4];
        for (int i = 0; i < a.Length; i++) { d[i * 4] = B(a[i].X); d[i * 4 + 1] = B(a[i].Y); d[i * 4 + 2] = B(b[i].X); d[i * 4 + 3] = B(b[i].Y); }
        var img = Image.CreateFromData(N, N, false, Image.Format.Rgba8, d);
        if (preview != "") { var p = (Image)img.Duplicate(); p.Convert(Image.Format.Rgb8); p.SavePng(System.IO.Path.Combine(preview, "meadow.png")); }
        img.GenerateMipmaps(); img.CompressFromChannels(Image.CompressMode.Bptc, Image.UsedChannels.Rgba);
        GD.Print($"[bake] meadow {img.GetFormat()}");
        Save(ImageTexture.CreateFromImage(img), "meadow.res");
    }

    static float Rough(float u, float v, int per, int seed, int oct, float gain)
    {
        float s = 0, a = 1, n = 0;
        for (int o = 0; o < oct; o++) { s += a * Perlin(u * per + o * 0.37f, v * per + o * 0.71f, seed + o, per); n += a; a *= gain; per *= 2; }
        return s / n;
    }

    // ---------------------------------------------------------------- clouds

    /// <summary>Tiling noise: R = billowy cloud shapes, G = fine wisps that eat into the edges.</summary>
    static void Clouds(string preview)
    {
        const int N = 512; var d = new byte[N * N * 2]; var v = new Vector2[N * N];
        Parallel.For(0, N, y =>
        {
            for (int x = 0; x < N; x++)
            {
                float u = x / (float)N, w = y / (float)N;
                float wx = 0.028f * Tile(u, w, 5, 90, 3), wy = 0.028f * Tile(u, w, 5, 91, 3);
                float a = u + wx, b = w + wy, bil = 0, amp = 0.55f, norm = 0; int per = 5;
                for (int o = 0; o < 5; o++) { bil += amp * (1 - Worley((a + 8) * per, (b + 8) * per, 20 + o, per)); norm += amp; amp *= 0.52f; per *= 2; }
                bil /= norm;
                float big = 0.5f + 0.5f * Tile(a, b, 4, 40, 3);
                float fine = 0, fa = 0.5f; per = 16;
                for (int o = 0; o < 4; o++) { fine += fa * (1 - Worley((u + 4) * per, (w + 4) * per, 60 + o, per)); fa *= 0.5f; per *= 2; }
                v[y * N + x] = new Vector2(bil * 0.62f + big * 0.62f - 0.12f, fine);
            }
        });
        Stretch(v, true); Stretch(v, false);
        for (int i = 0; i < v.Length; i++) { d[i * 2] = B(v[i].X); d[i * 2 + 1] = B(v[i].Y); }
        var img = Image.CreateFromData(N, N, false, Image.Format.Rg8, d);
        if (preview != "") img.SavePng(System.IO.Path.Combine(preview, "cloud.png"));
        img.GenerateMipmaps(); Save(ImageTexture.CreateFromImage(img), "cloud.res");
    }

    /// <summary>Turn values into ranks, so a coverage threshold in the shader means "this part of the sky".</summary>
    static void Stretch(Vector2[] v, bool first)
    {
        var s = new float[v.Length]; var idx = new int[v.Length];
        for (int i = 0; i < v.Length; i++) { s[i] = first ? v[i].X : v[i].Y; idx[i] = i; }
        Array.Sort(s, idx);
        for (int r = 0; r < idx.Length; r++) { float t = r / (float)idx.Length; if (first) v[idx[r]].X = t; else v[idx[r]].Y = t; }
    }

    static float Tile(float u, float v, int per, int seed, int oct)
    {
        float s = 0, a = 1, n = 0;
        for (int o = 0; o < oct; o++) { s += a * Perlin(u * per, v * per, seed + o, per); n += a; a *= 0.5f; per *= 2; }
        return s / n;
    }

    // ---------------------------------------------------------------- water ripples

    /// <summary>Tiling ripple normals from many small waves around one main direction.</summary>
    static void Water()
    {
        const int N = 512; var h = new float[N * N]; var rng = new Random(5);
        var waves = new (int kx, int ky, float a, float p)[110];
        for (int i = 0; i < waves.Length; i++)
        {
            float k = 5 + 34 * MathF.Pow((float)rng.NextDouble(), 1.3f), dir = 0.5f + ((float)rng.NextDouble() - 0.5f) * 3.0f;
            waves[i] = ((int)MathF.Round(k * MathF.Cos(dir)), (int)MathF.Round(k * MathF.Sin(dir)), 1f / MathF.Pow(k, 1.05f), (float)rng.NextDouble() * 6.283f);
        }
        Parallel.For(0, N, y =>
        {
            for (int x = 0; x < N; x++)
            {
                float u = x / (float)N, v = y / (float)N, s = 0;
                float wu = u + 0.012f * Tile(u, v, 6, 11, 2), wv = v + 0.012f * Tile(u, v, 6, 12, 2);
                foreach (var w in waves) { float c = MathF.Sin(6.28318f * (w.kx * wu + w.ky * wv) + w.p); s += w.a * (1 - 1.6f * MathF.Abs(c)); }
                h[y * N + x] = s * 0.75f + 0.55f * Tile(u, v, 22, 14, 4);
            }
        });
        var d = new byte[N * N * 3]; float str = 26;
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float gx = h[y * N + (x + 1) % N] - h[y * N + (x + N - 1) % N], gy = h[(y + 1) % N * N + x] - h[(y + N - 1) % N * N + x];
                var n = new Vector3(-gx * str * 0.5f, -gy * str * 0.5f, 1).Normalized(); int k = (y * N + x) * 3;
                d[k] = B(n.X * 0.5f + 0.5f); d[k + 1] = B(n.Y * 0.5f + 0.5f); d[k + 2] = B(n.Z * 0.5f + 0.5f);
            }
        var img = Image.CreateFromData(N, N, false, Image.Format.Rgb8, d);
        img.GenerateMipmaps(true); img.Compress(Image.CompressMode.S3Tc, Image.CompressSource.Normal);
        Save(ImageTexture.CreateFromImage(img), "ripple_normal.res");
    }

    // ---------------------------------------------------------------- leaves and bark

    static void Leaves(string preview)
    {
        var img = LeafPainter.PaintAll();
        if (preview != "")
        {
            var sheet = Image.CreateEmpty(2048, 1024, false, Image.Format.Rgba8); sheet.Fill(new Color(0.75f, 0.8f, 0.85f));
            int[] show = { 0, 2, 4, 6, 10, 11, 12, 13 };
            for (int i = 0; i < 8; i++) sheet.BlendRect(img[show[i]], new Rect2I(0, 0, 512, 512), new Vector2I(i % 4 * 512, i / 4 * 512));
            sheet.SavePng(System.IO.Path.Combine(preview, "leaves.png"));
        }
        // bark: 0 grey-brown furrowed, 1 white birch, 2 eucalyptus (smooth, peeling in pale strips), 3 palm trunk (fine rings and cracks)
        var c = Load("bark", "color"); c.Resize(512, 512); var d = c.GetData(); int n = 512;
        var o = new byte[4][]; for (int i = 0; i < 4; i++) o[i] = new byte[n * n * 3];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                int k = (y * n + x) * 3; float lum = (d[k] * 0.3f + d[k + 1] * 0.6f + d[k + 2] * 0.1f) / 255f;
                float f = MathF.Pow(lum / 0.47f, 1.5f);
                o[0][k] = B(0.36f * f); o[0][k + 1] = B(0.30f * f); o[0][k + 2] = B(0.235f * f);
                float mark = Smooth(0.30f, 0.46f, Tile2(x / 512f, y / 512f, 3, 22, 77)) * Smooth(-0.2f, 0.3f, Tile2(x / 512f, y / 512f, 9, 5, 78));
                float wh = Lerp(0.80f + 0.25f * (lum - 0.47f), 0.13f, mark) * (0.94f + 0.08f * Tile2(x / 512f, y / 512f, 5, 14, 79));
                float strip = Smooth(-0.12f, 0.22f, Tile2(x / 512f, y / 512f, 9, 2, 81)), g = (0.92f + 0.35f * (lum - 0.47f)) * (0.95f + 0.08f * Tile2(x / 512f, y / 512f, 14, 6, 82));
                o[2][k] = B(Lerp(0.47f, 0.76f, strip) * g); o[2][k + 1] = B(Lerp(0.39f, 0.70f, strip) * g); o[2][k + 2] = B(Lerp(0.30f, 0.60f, strip) * g);
                float ring = 0.5f + 0.5f * MathF.Sin((y / 512f * 34 + 0.35f * Tile2(x / 512f, y / 512f, 4, 9, 83)) * MathF.Tau), crack = Smooth(0.18f, 0.40f, Tile2(x / 512f, y / 512f, 26, 3, 84));
                float tr = (0.80f + 0.24f * ring) * (1 - 0.35f * crack) * (0.85f + 0.5f * lum);
                o[3][k] = B(0.50f * tr); o[3][k + 1] = B(0.445f * tr); o[3][k + 2] = B(0.375f * tr);
                o[1][k] = B(wh); o[1][k + 1] = B(wh * 0.975f); o[1][k + 2] = B(wh * 0.93f);
            }
        // bark sits in the same array as the leaves, so a whole tree needs one material
        var tree = img; int[] at4 = { TreeMeshes.BarkLayer, TreeMeshes.BirchLayer, TreeMeshes.GumBarkLayer, TreeMeshes.PalmBarkLayer };
        for (int i = 0; i < 4; i++) { tree[at4[i]] = Image.CreateFromData(n, n, false, Image.Format.Rgb8, o[i]); tree[at4[i]].Convert(Image.Format.Rgba8); }

        var (far, farN) = ImpostorBaker.Bake(tree);
        if (preview != "")
        {
            const int F = ImpostorBaker.Size; var sheet = Image.CreateEmpty(F * 16, F * TreeField.Species, false, Image.Format.Rgba8); sheet.Fill(new Color(0.62f, 0.68f, 0.55f));
            var sheetN = Image.CreateEmpty(F * 16, F * TreeField.Species, false, Image.Format.Rgba8);
            for (int f = 0; f < far.Length; f++) { var at = new Vector2I(f % 16 * F, f / 16 * F); sheet.BlendRect(far[f], new Rect2I(0, 0, F, F), at); sheetN.BlendRect(farN[f], new Rect2I(0, 0, F, F), at); }
            sheet.SavePng(System.IO.Path.Combine(preview, "impostors.png")); sheetN.SavePng(System.IO.Path.Combine(preview, "impostors_n.png"));
        }
        foreach (var i in tree) { i.GenerateMipmaps(false, true, 0.5f); i.CompressFromChannels(Image.CompressMode.S3Tc, Image.UsedChannels.Rgba); }
        SaveArray(tree, "tree_near.res");
        foreach (var i in far) { i.GenerateMipmaps(false, true, 0.5f); i.CompressFromChannels(Image.CompressMode.S3Tc, Image.UsedChannels.Rgba); }
        SaveArray(far, "tree_far.res");
        foreach (var i in farN) { i.Convert(Image.Format.Rgb8); i.GenerateMipmaps(); i.Compress(Image.CompressMode.S3Tc, Image.CompressSource.Generic); }
        SaveArray(farN, "tree_far_normal.res");
    }
    static float Tile2(float u, float v, int px, int py, int seed)
    {
        // different repeat in x and y: sample a square tile and stretch
        int p = Math.Max(px, py); float s = 0, a = 1;
        for (int o = 0; o < 3; o++) { s += a * Perlin(u * px, v * py, seed + o, 0) * Edge(u) + a * Perlin((u - 1) * px, v * py, seed + o, 0) * (1 - Edge(u)); a *= 0.5f; px *= 2; py *= 2; }
        return s / 1.75f;
        static float Edge(float t) => 1 - Smooth(0.8f, 1, t);
    }
}
