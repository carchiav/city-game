using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>Draws leafy twigs (one per texture layer) as RGBA pictures. Used only by the asset baker.</summary>
public sealed class LeafPainter
{
    public const int Size = 512, SS = 3, S = Size * SS;
    readonly float[] _r = new float[S * S], _g = new float[S * S], _b = new float[S * S], _a = new float[S * S];
    readonly Random _rng;

    LeafPainter(int seed) { _rng = new Random(seed); }
    float R(float a, float b) => a + (b - a) * (float)_rng.NextDouble();

    enum Shape { Oak, Maple, Birch, Small, Gum, Holly }

    struct Leaf { public float X, Y, Ang, Len, Depth; }

    /// <summary>Layers: 0-1 oak, 2-3 maple, 4-5 birch, 6 fir branch, 7 bush, 10 fan palm (4 tiles), 11 eucalyptus, 12 live oak, 13 chaparral. The bark layers stay empty.</summary>
    public static Image[] PaintAll()
    {
        var o = new Image[TreeMeshes.Layers];
        Parallel.For(0, 14, new ParallelOptions { MaxDegreeOfParallelism = 6 }, i =>
        {
            if (i is TreeMeshes.BarkLayer or TreeMeshes.BirchLayer) return;
            var p = new LeafPainter(100 + i);
            switch (i)
            {
                case 0: case 1: p.Spray(Shape.Oak, new Vector3(0.265f, 0.375f, 0.125f), 0.050f, 0.36f, 10); break;
                case 2: case 3: p.Spray(Shape.Maple, new Vector3(0.335f, 0.45f, 0.150f), 0.054f, 0.36f, 10); break;
                case 4: case 5: p.Spray(Shape.Birch, new Vector3(0.40f, 0.49f, 0.19f), 0.036f, 0.34f, 11); break;
                case 6: p.Fir(new Vector3(0.215f, 0.325f, 0.165f)); break;
                case TreeMeshes.PalmLayer: p.Fan(0, 0, new Vector3(0.35f, 0.44f, 0.17f), 2.35f, 1); p.Fan(1, 0, new Vector3(0.33f, 0.42f, 0.18f), 2.15f, 1); p.Fan(0, 1, new Vector3(0.50f, 0.40f, 0.26f), 1.20f, 0.75f); break;
                case TreeMeshes.GumLayer: p.Spray(Shape.Gum, new Vector3(0.37f, 0.435f, 0.285f), 0.105f, 0.36f, 11); break;
                case TreeMeshes.LiveOakLayer: p.Spray(Shape.Holly, new Vector3(0.235f, 0.305f, 0.135f), 0.036f, 0.37f, 12); break;
                case TreeMeshes.ScrubLayer: p.Spray(Shape.Small, new Vector3(0.375f, 0.405f, 0.245f), 0.030f, 0.38f, 12); break;
                default: p.Spray(Shape.Small, new Vector3(0.31f, 0.42f, 0.165f), 0.050f, 0.35f, 10); break;
            }
            o[i] = p.Finish();
        });
        return o;
    }

    // ---------------------------------------------------------------- broadleaf twig

    void Spray(Shape shape, Vector3 color, float leafLen, float reach, int sides)
    {
        var leaves = new List<Leaf>();
        var twigs = new List<(Vector2 a, Vector2 b, float w)>();
        // main twig from the bottom middle upwards with a slight bend, side twigs alternating
        var p = new Vector2(0.5f, 0.99f); float ang = R(-0.12f, 0.12f), total = 0.74f; int n = sides * 2;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n; ang += R(-0.10f, 0.10f) - ang * 0.15f;
            var q = p + new Vector2(MathF.Sin(ang), -MathF.Cos(ang)) * (total / n);
            twigs.Add((p, q, Mathf.Lerp(0.0085f, 0.003f, t)));
            if (i >= 1)
            {
                float side = (i & 1) == 0 ? 1 : -1;
                float len = reach * MathF.Pow(MathF.Sin(MathF.PI * (0.12f + 0.80f * t)), 1.2f) * R(0.38f, 1.18f) + 0.05f;
                SideTwig(q, ang + side * R(0.75f, 1.12f), len, leafLen, leaves, twigs, 0);
            }
            p = q;
        }
        leaves.Add(new Leaf { X = p.X, Y = p.Y, Ang = ang, Len = leafLen, Depth = 1 });
        foreach (var t in twigs) Line(t.a, t.b, t.w, new Vector3(0.23f, 0.17f, 0.11f));
        leaves.Sort((x, y) => x.Depth.CompareTo(y.Depth));
        foreach (var l in leaves) PaintLeaf(shape, l, color);
    }

    void SideTwig(Vector2 p, float ang, float len, float leafLen, List<Leaf> leaves, List<(Vector2, Vector2, float)> twigs, int level)
    {
        float step = leafLen * 0.55f; int n = Math.Max(1, (int)(len / step));
        for (int i = 0; i < n; i++)
        {
            ang += R(-0.13f, 0.13f) + (0 - ang) * 0.05f; // twigs curve towards the light
            var q = p + new Vector2(MathF.Sin(ang), -MathF.Cos(ang)) * step;
            twigs.Add((p, q, Mathf.Lerp(level == 0 ? 0.0042f : 0.0022f, 0.0014f, i / (float)n)));
            for (int s = -1; s <= 1; s += 2)
                if (R(0, 1) < (level == 0 && i < n / 2 ? 0.25f : 0.74f))
                    leaves.Add(new Leaf { X = q.X, Y = q.Y, Ang = ang + s * R(0.6f, 1.25f), Len = leafLen * R(0.70f, 1.20f), Depth = R(0, 1) });
            if (level == 0 && i > 0 && i < n - 1) SideTwig(q, ang + ((i & 1) == 0 ? -1 : 1) * R(0.6f, 1.0f), MathF.Max(len * R(0.22f, 0.42f) * (1.15f - i / (float)n), leafLen * 1.2f), leafLen, leaves, twigs, 1);
            p = q;
        }
        leaves.Add(new Leaf { X = p.X, Y = p.Y, Ang = ang + R(-0.2f, 0.2f), Len = leafLen, Depth = R(0.5f, 1) });
    }

    /// <summary>How far inside the leaf outline a point is (over 0 = inside). u runs along the midrib 0..1, v sideways, both in leaf lengths.</summary>
    static float Outline(Shape s, float u, float v, float warp)
    {
        if (u < 0 || u > 1) return -1;
        float av = MathF.Abs(v);
        switch (s)
        {
            case Shape.Oak:
            {
                float w = 0.30f * MathF.Pow(MathF.Sin(MathF.PI * MathF.Pow(u, 0.72f) * 0.985f), 0.8f) * (0.55f + 0.6f * u);
                float lobes = MathF.Sin(u * 21f + (v > 0 ? 0 : 0.9f) + warp);
                return w * (1 + 0.30f * lobes) - av;
            }
            case Shape.Maple:
            {
                // five pointed lobes around the leaf base
                float x = u - 0.12f, r = MathF.Sqrt(x * x + v * v), a = MathF.Atan2(av, x), best = 0;
                Lobe(0, 0.86f, 0.62f); Lobe(0.88f, 0.72f, 0.56f); Lobe(1.80f, 0.44f, 0.60f);
                return best - r;
                void Lobe(float at, float len, float width)
                {
                    float d = MathF.Abs(a - at) / width;
                    float spread = d >= 1 ? 0 : MathF.Pow(1 - d, 0.72f);
                    best = MathF.Max(best, MathF.Max(0.20f, len * spread) * (1 + 0.05f * MathF.Sin(a * 34)));
                }
            }
            case Shape.Birch:
            {
                float w = 0.40f * MathF.Pow(MathF.Sin(MathF.PI * MathF.Pow(u, 0.56f)), 0.9f);
                return w * (1 + 0.07f * MathF.Abs(MathF.Sin(u * 40))) - av;
            }
            case Shape.Gum:   // long, narrow and curved like a sickle
                return 0.075f * MathF.Pow(MathF.Sin(MathF.PI * MathF.Pow(u, 0.62f)), 0.75f) - MathF.Abs(v - 0.13f * MathF.Sin(u * MathF.PI));
            case Shape.Holly:   // small, stiff, with a spiny edge
                return 0.29f * MathF.Pow(MathF.Sin(MathF.PI * MathF.Pow(u, 0.80f)), 0.7f) * (1 + 0.16f * MathF.Abs(MathF.Sin(u * 19))) - av;
            default:
                return 0.27f * MathF.Pow(MathF.Sin(MathF.PI * MathF.Pow(u, 0.85f)), 0.85f) - av;
        }
    }

    void PaintLeaf(Shape shape, Leaf l, Vector3 color)
    {
        float len = l.Len * S, dx = MathF.Sin(l.Ang), dy = -MathF.Cos(l.Ang);
        float stalk = 0.14f * len, bx = l.X * S + dx * stalk, by = l.Y * S + dy * stalk;
        Line(new Vector2(l.X, l.Y), new Vector2(bx / S, by / S), 0.0014f, new Vector3(0.34f, 0.36f, 0.15f));
        float light = Mathf.Lerp(0.58f, 1.06f, l.Depth) * R(0.90f, 1.12f), warm = R(-0.035f, 0.055f), warp = R(-0.6f, 0.6f);
        float fold = R(0.80f, 0.97f), squash = R(0.72f, 1.0f); if (R(0, 1) < 0.5f) squash = -squash;
        var c = (color + new Vector3(warm, warm * 0.35f, -warm * 0.2f)) * light;
        int x0 = Math.Max(0, (int)(bx - len * 1.1f)), x1 = Math.Min(S - 1, (int)(bx + len * 1.1f));
        int y0 = Math.Max(0, (int)(by - len * 1.1f)), y1 = Math.Min(S - 1, (int)(by + len * 1.1f));
        // soft contact shadow on whatever is below
        float off = 0.05f * len;
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                int k = y * S + x; if (_a[k] <= 0) continue;
                float px = (x - bx - off * 0.6f) / len, py = (y - by - off) / len;
                float m = Outline(shape, px * dx + py * dy, (px * -dy + py * dx) / squash, warp);
                if (m > 0) { float d = 1 - 0.36f * MathF.Min(1, m * 14); _r[k] *= d; _g[k] *= d; _b[k] *= d; }
            }
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                float px = (x - bx) / len, py = (y - by) / len;
                float u = px * dx + py * dy, v = (px * -dy + py * dx) / squash, m = Outline(shape, u, v, warp);
                if (m <= 0) continue;
                float shade = v > 0 ? 1.05f : fold;                                  // folded along the midrib
                shade *= 0.90f + 0.16f * u;                                          // tip catches more light
                shade *= 0.93f + 0.10f * EnvNoise.Perlin(x / 9f, y / 9f, 5);
                float rib = MathF.Abs(v) < 0.013f ? 1 : 0;
                float side = shape == Shape.Maple ? 0 : MathF.Abs(Frac((u - MathF.Abs(v) * 0.75f) * 7.5f) - 0.5f) < 0.06f ? 0.45f : 0;
                float vein = MathF.Max(rib, side) * 0.22f;
                float edge = 1 - 0.20f * (1 - MathF.Min(1, m * 12));
                int k = y * S + x;
                _r[k] = (c.X + vein * 0.16f) * shade * edge; _g[k] = (c.Y + vein * 0.17f) * shade * edge; _b[k] = (c.Z + vein * 0.08f) * shade * edge; _a[k] = 1;
            }
    }

    // ---------------------------------------------------------------- fir branch

    void Fir(Vector3 color)
    {
        // a flat, tapering branch: main stem, side shoots in pairs, needles in dense rows
        var shoots = new List<(Vector2 p, float ang, float len, float depth)>();
        var p = new Vector2(0.5f, 0.995f); const int n = 26; float ang = 0;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n; ang += R(-0.05f, 0.05f) - ang * 0.2f;
            var q = p + new Vector2(MathF.Sin(ang), -MathF.Cos(ang)) * (0.95f / n);
            Line(p, q, Mathf.Lerp(0.011f, 0.003f, t), new Vector3(0.25f, 0.18f, 0.12f));
            shoots.Add((p, ang, 0.06f, 0.95f));
            float len = 0.44f * MathF.Pow(1 - t, 0.75f) * MathF.Min(1, 0.55f + t * 3.2f) + 0.03f;
            for (int s = -1; s <= 1; s += 2)
                if (i > 0) shoots.Add((q, ang + s * R(0.78f, 1.05f), len * R(0.72f, 1.08f), R(0, 0.9f)));
            p = q;
        }
        shoots.Add((p, ang, 0.05f, 1));
        shoots.Sort((a, b) => a.depth.CompareTo(b.depth));
        foreach (var s in shoots) Shoot(s.p, s.ang, s.len, color, Mathf.Lerp(0.55f, 1.08f, s.depth), 0);
    }

    void Shoot(Vector2 p, float ang, float len, Vector3 color, float light, int level)
    {
        const float step = 0.0043f; int n = Math.Max(2, (int)(len / step));
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n; ang += R(-0.02f, 0.02f) - ang * 0.004f;
            var q = p + new Vector2(MathF.Sin(ang), -MathF.Cos(ang)) * step;
            Line(p, q, 0.0022f, new Vector3(0.27f, 0.20f, 0.12f) * light);
            float needle = 0.026f * (1 - 0.35f * t);
            for (int s = -1; s <= 1; s += 2)
            {
                float na = ang + s * R(0.65f, 1.05f);
                var tip = q + new Vector2(MathF.Sin(na), -MathF.Cos(na)) * needle * R(0.8f, 1.15f);
                float l = light * R(0.78f, 1.2f) * (0.9f + 0.35f * t); // fresh tips are lighter
                Line(q, tip, 0.0021f, new Vector3(color.X + 0.05f * t, color.Y + 0.05f * t, color.Z) * l);
            }
            if (level == 0 && i > 6 && i % 11 == 0 && len > 0.12f) Shoot(q, ang + ((i / 11 & 1) == 0 ? 1 : -1) * 0.8f, len * 0.30f * (1.1f - t), color, light, 1);
            p = q;
        }
    }

    // ---------------------------------------------------------------- fan palm leaf

    /// <summary>A fan of narrow, folded leaflets on a stalk, in one quarter of the picture. spread: half angle of the fan.</summary>
    void Fan(int tx, int ty, Vector3 color, float spread, float full)
    {
        const int T = S / 2; const int leaflets = 44; int ox = tx * T, oy = ty * T;
        var len = new float[leaflets]; var off = new float[leaflets]; var tone = new float[leaflets];
        for (int i = 0; i < leaflets; i++) { float q = MathF.Abs((i + 0.5f) / leaflets * 2 - 1); len[i] = (0.505f - 0.075f * q * q) * R(0.88f, 1.04f); off[i] = R(-0.25f, 0.25f); tone[i] = R(0.84f, 1.14f); }
        Vector2 At(float x, float y) => new((tx + x) * 0.5f, (ty + y) * 0.5f);
        Line(At(0.5f, 0.995f), At(0.5f, 0.52f), 0.0085f, color * 0.9f + new Vector3(0.10f, 0.07f, 0.02f));
        for (int y = 0; y < T; y++)
            for (int x = 0; x < T; x++)
            {
                float px = (x + 0.5f) / T - 0.5f, py = 0.52f - (y + 0.5f) / T, r = MathF.Sqrt(px * px + py * py), ang = MathF.Atan2(px, py) + 0.10f * r * MathF.Sin(px * 23);
                float f = (ang / spread * 0.5f + 0.5f) * leaflets; int i = (int)MathF.Floor(f); if (i < 0 || i >= leaflets) continue;
                float t = r / len[i]; if (t >= 1) continue;
                // joined in the middle, then every leaflet narrows to a point
                float across = MathF.Abs(f - i - 0.5f - off[i] * MathF.Max(0, t - 0.5f)) * 2, wide = t < 0.52f ? 1.01f : MathF.Pow(1 - (t - 0.52f) / 0.48f, 0.72f) * full; if (across > wide) continue;
                float shade = Mathf.Lerp(0.70f, 1.08f, MathF.Sqrt(t)) * tone[i] * (f - i > 0.5f ? 1.10f : 0.82f) * (0.94f + 0.12f * EnvNoise.Perlin(x / 7f, y / 7f, 9));
                float tip = MathF.Max(0, t - 0.78f) * 1.6f; var c = color * shade; c = c.Lerp(new Vector3(0.50f, 0.42f, 0.26f), tip * 0.6f);
                int k = (oy + y) * S + ox + x; _r[k] = c.X; _g[k] = c.Y; _b[k] = c.Z; _a[k] = 1;
            }
    }

    void Line(Vector2 a, Vector2 b, float width, Vector3 color)
    {
        a *= S; b *= S; float w = MathF.Max(width * S * 0.5f, 0.7f);
        int x0 = Math.Max(0, (int)(MathF.Min(a.X, b.X) - w - 1)), x1 = Math.Min(S - 1, (int)(MathF.Max(a.X, b.X) + w + 1));
        int y0 = Math.Max(0, (int)(MathF.Min(a.Y, b.Y) - w - 1)), y1 = Math.Min(S - 1, (int)(MathF.Max(a.Y, b.Y) + w + 1));
        var d = b - a; float ll = MathF.Max(d.LengthSquared(), 1e-4f);
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                var q = new Vector2(x, y) - a; float t = Math.Clamp(q.Dot(d) / ll, 0, 1); q -= d * t;
                float dist = q.Length(); if (dist > w) continue;
                float side = 1.12f - 0.4f * dist / w; int k = y * S + x;
                _r[k] = color.X * side; _g[k] = color.Y * side; _b[k] = color.Z * side; _a[k] = 1;
            }
    }

    // ---------------------------------------------------------------- output

    static float Frac(float x) => x - MathF.Floor(x);

    Image Finish()
    {
        var px = new Vector4[Size * Size];
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float r = 0, g = 0, b = 0, a = 0;
                for (int j = 0; j < SS; j++)
                    for (int i = 0; i < SS; i++) { int k = (y * SS + j) * S + x * SS + i; float w = _a[k]; r += _r[k] * w; g += _g[k] * w; b += _b[k] * w; a += w; }
                px[y * Size + x] = new Vector4(r, g, b, a) / (SS * SS);
            }
        return ToImage(px, Size, Size);
    }

    /// <summary>Premultiplied floats to RGBA8, spreading colour into the empty area so mipmaps get no dark fringe.</summary>
    public static Image ToImage(Vector4[] px, int w, int h)
    {
        var levels = new List<(Vector4[] p, int w, int h)> { (px, w, h) };
        while (levels[^1].w > 1 && levels[^1].h > 1)
        {
            var (p, pw, ph) = levels[^1]; int nw = pw / 2, nh = ph / 2; var q = new Vector4[nw * nh];
            for (int y = 0; y < nh; y++)
                for (int x = 0; x < nw; x++) q[y * nw + x] = p[y * 2 * pw + x * 2] + p[y * 2 * pw + x * 2 + 1] + p[(y * 2 + 1) * pw + x * 2] + p[(y * 2 + 1) * pw + x * 2 + 1];
            levels.Add((q, nw, nh));
        }
        var data = new byte[w * h * 4];
        Parallel.For(0, h, y =>
        {
            for (int x = 0; x < w; x++)
            {
                var c = px[y * w + x]; float alpha = c.W; int l = 0;
                while (c.W < 0.02f && l < levels.Count - 1) { l++; var (p, pw, ph) = levels[l]; c = p[Math.Min(y >> l, ph - 1) * pw + Math.Min(x >> l, pw - 1)]; }
                float inv = c.W > 0 ? 1 / c.W : 0; int k = (y * w + x) * 4;
                data[k] = B(c.X * inv); data[k + 1] = B(c.Y * inv); data[k + 2] = B(c.Z * inv); data[k + 3] = B(alpha);
            }
        });
        return Image.CreateFromData(w, h, false, Image.Format.Rgba8, data);
        static byte B(float v) => (byte)Math.Clamp(v * 255f + 0.5f, 0, 255);
    }
}
