using System;
using System.Collections.Generic;
using Godot;

namespace CityGame;

/// <summary>
/// Grows the tree models from code. Every model is 1 m tall (the instance scale is the height in metres),
/// stands on y = 0 and has one surface: bark and leaf cards share a texture array.
/// Vertex colour: R shade inside the crown, G how much the wind moves it, B random per card, A texture layer / 16.
/// </summary>
public sealed class TreeMeshes
{
    public const int BarkLayer = 8, BirchLayer = 9, PalmLayer = 10, GumLayer = 11, LiveOakLayer = 12, ScrubLayer = 13, GumBarkLayer = 14, PalmBarkLayer = 15, Layers = 16;
    /// <summary>Half the side of the impostor square, in tree heights. The baker and the shader both use it.</summary>
    public static readonly float[] ImpostorHalf = { 0.68f, 0.64f, 0.58f, 0.56f, 0.95f, 0.56f, 0.62f, 0.86f, 1.36f };
    /// <summary>Crown radius in tree heights, for the shade on the ground.</summary>
    public static readonly float[] CrownRadius = { 0.46f, 0.38f, 0.26f, 0.21f, 0.68f, 0.11f, 0.27f, 0.70f, 1.10f };

    public readonly List<Vector3> Pos = new(), Nrm = new();
    public readonly List<Vector2> Uv = new();
    public readonly List<Color> Col = new();
    public readonly List<int> Idx = new();
    readonly Random _rng;

    TreeMeshes(int seed) { _rng = new Random(seed); }
    float R(float a, float b) => a + (b - a) * (float)_rng.NextDouble();

    /// <summary>lod 0 = near, 1 = middle distance.</summary>
    public static TreeMeshes Build(int kind, int lod)
    {
        var m = new TreeMeshes(40 + kind);
        switch (kind)
        {
            case 0: m.Broadleaf(lod, new Crown { Base = 0.24f, Width = 0.46f, Widest = 0.42f, Puffs = 17, Puff = 0.185f, Trunk = 0.026f, LayerA = 0, LayerB = 1, Bark = BarkLayer }); break;
            case 1: m.Broadleaf(lod, new Crown { Base = 0.20f, Width = 0.38f, Widest = 0.36f, Puffs = 16, Puff = 0.170f, Trunk = 0.020f, LayerA = 2, LayerB = 3, Bark = BarkLayer }); break;
            case 2: m.Broadleaf(lod, new Crown { Base = 0.24f, Width = 0.25f, Widest = 0.38f, Puffs = 16, Puff = 0.130f, Trunk = 0.013f, LayerA = 4, LayerB = 5, Bark = BirchLayer, Droop = 0.55f }); break;
            case 3: m.Conifer(lod); break;
            case 5: m.Palm(lod); break;
            case 6: m.Broadleaf(lod, new Crown { Base = 0.32f, Width = 0.25f, Widest = 0.52f, Puffs = 19, Puff = 0.092f, Trunk = 0.014f, LayerA = GumLayer, LayerB = GumLayer, Bark = GumBarkLayer, Droop = 0.62f }); break;
            case 7: m.Broadleaf(lod, new Crown { Base = 0.17f, Width = 0.70f, Widest = 0.36f, Puffs = 27, Puff = 0.205f, Trunk = 0.036f, LayerA = LiveOakLayer, LayerB = LiveOakLayer, Bark = BarkLayer }); break;
            case 8: m.Scrub(lod); break;
            default: m.Bush(lod); break;
        }
        return m;
    }

    public ArrayMesh ToMesh(Material mat)
    {
        var a = new Godot.Collections.Array(); a.Resize((int)Mesh.ArrayType.Max);
        a[(int)Mesh.ArrayType.Vertex] = Pos.ToArray(); a[(int)Mesh.ArrayType.Normal] = Nrm.ToArray();
        a[(int)Mesh.ArrayType.TexUV] = Uv.ToArray(); a[(int)Mesh.ArrayType.Color] = Col.ToArray(); a[(int)Mesh.ArrayType.Index] = Idx.ToArray();
        var mesh = new ArrayMesh(); mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a);
        mesh.SurfaceSetMaterial(0, mat);
        return mesh;
    }

    struct Crown { public float Base, Width, Widest, Puff, Trunk, Droop; public int Puffs, LayerA, LayerB, Bark; }

    // ---------------------------------------------------------------- broadleaf trees

    void Broadleaf(int lod, Crown c)
    {
        // foliage masses spread over an egg-shaped crown, each fed by its own limb
        var puffs = new List<(Vector3 p, float r)>();
        float top = 1 - c.Puff * 0.80f, low = c.Base + c.Puff * 0.55f;
        for (int i = 0; i < c.Puffs; i++)
        {
            Vector3 best = default; float bestGap = -1;
            for (int k = 0; k < 24; k++)
            {
                float t = MathF.Pow(R(0, 1), 0.85f), ang = R(0, MathF.Tau);
                float env = t < c.Widest ? Mathf.Lerp(0.66f, 1, MathF.Sin(t / c.Widest * MathF.PI / 2)) : MathF.Sqrt(MathF.Max(0, 1 - MathF.Pow((t - c.Widest) / (1.02f - c.Widest), 2)));
                float rad = MathF.Max(0, c.Width * env - c.Puff * 0.62f) * (R(0, 1) < 0.24f ? R(0.1f, 0.6f) : R(0.82f, 1.02f));
                var p = new Vector3(MathF.Cos(ang) * rad, Mathf.Lerp(low, top, t), MathF.Sin(ang) * rad);
                float gap = 9; foreach (var q in puffs) gap = MathF.Min(gap, q.p.DistanceTo(p));
                if (gap > bestGap) { bestGap = gap; best = p; }
            }
            puffs.Add((best, c.Puff * R(0.84f, 1.16f)));
        }

        var lean = new Vector3(R(-0.02f, 0.02f), 0, R(-0.02f, 0.02f));
        Vector3 Stem(float y) => new Vector3(lean.X * MathF.Sin(y * 5), y, lean.Z * MathF.Sin(y * 4 + 1));
        float StemR(float y) => c.Trunk * (MathF.Pow(1 - y * 0.86f, 1.15f) + 0.75f * MathF.Exp(-y * 42));
        float stemTop = Mathf.Lerp(c.Base, 1, 0.72f);
        Tube(y => Stem(y * stemTop), y => StemR(y * stemTop), lod == 0 ? 8 : 5, lod == 0 ? 9 : 4, c.Bark, 9);
        if (lod == 0)
            foreach (var (p, r) in puffs)
            {
                float side = new Vector2(p.X, p.Z).Length(); if (side < 0.05f) continue;
                float y0 = Math.Clamp(p.Y - side * R(0.75f, 1.15f), c.Base * 0.88f, stemTop); var a = Stem(y0);
                var mid = a.Lerp(p, 0.5f) + new Vector3(0, -0.05f * side + 0.01f, 0) + new Vector3(R(-1, 1), 0, R(-1, 1)) * side * 0.09f;
                float ra = StemR(y0) * 0.55f;
                Tube(t => a.Lerp(mid, t).Lerp(mid.Lerp(p, t), t), t => Mathf.Lerp(ra, 0.0022f, MathF.Pow(t, 0.8f)), 4, 4, c.Bark, 3);
            }

        var centre = new Vector3(0, Mathf.Lerp(c.Base, 1, 0.42f), 0); float halfH = (1 - c.Base) / 2;
        int cards = lod == 0 ? 20 : 5; float size = lod == 0 ? 1.50f : 2.2f;
        foreach (var (p, r) in puffs)
        {
            float spin = R(0, MathF.Tau);
            for (int i = 0; i < cards; i++)
            {
                // even spread over a sphere, fewer cards underneath
                float y = 1 - (i + 0.5f) / cards * 1.62f, ring = MathF.Sqrt(MathF.Max(0, 1 - y * y)), a = i * 2.39996f + spin;
                var dir = new Vector3(MathF.Cos(a) * ring, y, MathF.Sin(a) * ring);
                var grow = (dir + new Vector3(R(-0.45f, 0.45f), 0.30f - c.Droop * 1.3f, R(-0.45f, 0.45f))).Normalized();
                var root = p + dir * r * (lod == 0 ? 0.12f : 0.05f) - grow * r * 0.28f;
                var side = grow.Cross(new Vector3(R(-1, 1), R(-1, 1), R(-1, 1))).Normalized();
                float s = r * size * R(0.88f, 1.14f);
                Card(root, grow, side, s, s, R(0, 1) < 0.5f ? c.LayerA : c.LayerB, p, centre, c.Width, halfH);
            }
        }
    }

    void Bush(int lod)
    {
        int n = 7; var centre = new Vector3(0, 0.36f, 0);
        for (int i = 0; i < n; i++)
        {
            float a = i * 2.4f + R(-0.3f, 0.3f), d = i == 0 ? 0 : R(0.26f, 0.44f);
            var p = new Vector3(MathF.Cos(a) * d, i == 0 ? 0.58f : R(0.24f, 0.42f), MathF.Sin(a) * d); float r = R(0.30f, 0.38f);
            int cards = lod == 0 ? 9 : 3;
            for (int k = 0; k < cards; k++)
            {
                float y = 1 - (k + 0.5f) / cards * 1.15f, ring = MathF.Sqrt(MathF.Max(0, 1 - y * y)), b = k * 2.39996f + i;
                var dir = new Vector3(MathF.Cos(b) * ring, y, MathF.Sin(b) * ring);
                var grow = (dir + new Vector3(R(-0.4f, 0.4f), 0.5f, R(-0.4f, 0.4f))).Normalized();
                var side = grow.Cross(new Vector3(R(-1, 1), R(-1, 1), R(-1, 1))).Normalized();
                float s = r * (lod == 0 ? 1.45f : 2.0f) * R(0.9f, 1.1f);
                var root = p - grow * r * 0.4f; root.Y = MathF.Max(root.Y, 0.0f);
                Card(root, grow, side, s, s, 7, p, centre, 0.7f, 0.55f);
            }
        }
    }

    /// <summary>A mound of stiff twigs, about twice as wide as it is tall, with bare gaps between its stems.</summary>
    void Scrub(int lod)
    {
        const int n = 15; var centre = new Vector3(0, 0.25f, 0);
        for (int i = 0; i < n; i++)
        {
            float a = i * 2.39996f + R(-0.3f, 0.3f), d = i == 0 ? 0.05f : 0.16f + 0.62f * MathF.Sqrt(i / (float)n) * R(0.8f, 1.12f), r = R(0.32f, 0.43f) * (1.15f - 0.40f * d);
            var p = new Vector3(MathF.Cos(a) * d, r * (i % 3 == 0 ? R(0.55f, 0.75f) : R(0.05f, 0.35f)) + 0.26f * (1 - d), MathF.Sin(a) * d);
            int cards = lod == 0 ? 12 : 4;
            for (int k = 0; k < cards; k++)
            {
                float y = 1 - (k + 0.5f) / cards * 1.10f, ring = MathF.Sqrt(MathF.Max(0, 1 - y * y)), b = k * 2.39996f + i;
                var dir = new Vector3(MathF.Cos(b) * ring, y, MathF.Sin(b) * ring);
                var grow = (dir + new Vector3(R(-0.4f, 0.4f), 0.45f, R(-0.4f, 0.4f))).Normalized();
                var side = grow.Cross(new Vector3(R(-1, 1), R(-1, 1), R(-1, 1))).Normalized();
                float s = r * (lod == 0 ? 1.35f : 2.0f) * R(0.85f, 1.15f);
                var root = p - grow * r * 0.35f;
                if ((k & 1) == 1) // every other card lies on the outside of the mound, so it is closed from above too
                {
                    grow = (Vector3.Up - dir * dir.Y + new Vector3(R(-0.5f, 0.5f), 0, R(-0.5f, 0.5f))).Normalized();
                    side = grow.Cross(dir).Normalized(); s *= 1.15f; root = p + dir * r * 0.45f - grow * s * 0.5f;
                }
                root.Y = MathF.Max(root.Y, -0.30f);
                Card(root, grow, side, s, s, ScrubLayer, p, centre, 1.05f, 0.62f);
            }
        }
    }

    // ---------------------------------------------------------------- fan palm

    void Palm(int lod)
    {
        Vector3 Stem(float y) => new(0.022f * y * y, y, 0.006f * MathF.Sin(y * 3));
        const float top = 0.925f;
        Tube(t => Stem(t * top), t => 0.0118f * (1 - 0.30f * t) + 0.0075f * MathF.Exp(-t * 34), lod == 0 ? 9 : 5, lod == 0 ? 8 : 3, PalmBarkLayer, 26);
        int fans = lod == 0 ? 36 : 18, dead = lod == 0 ? 18 : 9, heart = lod == 0 ? 12 : 7;
        for (int i = 0; i < heart; i++) // short young leaves fill the middle of the crown
        {
            float a = i * 2.39996f, pitch = R(-0.1f, 1.45f); var outw = new Vector3(MathF.Cos(a), 0, MathF.Sin(a));
            FanLeaf(Stem(top) - Vector3.Up * 0.006f, outw * MathF.Cos(pitch) + Vector3.Up * MathF.Sin(pitch), new Vector3(-outw.Z, 0, outw.X), 0.078f, 0.066f, i & 1, 0.45f);
        }
        for (int i = 0; i < fans + dead; i++)
        {
            // fresh leaves stand up in the middle and hang at the outside, last year's make a skirt round the trunk
            bool dry = i >= fans; float t = dry ? (i - fans + 0.5f) / dead : (i + 0.5f) / fans, a = i * 2.39996f + R(-0.2f, 0.2f);
            float pitch = dry ? R(-1.42f, -1.10f) : Mathf.Lerp(1.40f, -0.80f, MathF.Pow(t, 0.80f)) + R(-0.14f, 0.14f);
            var outw = new Vector3(MathF.Cos(a), 0, MathF.Sin(a)); var grow = outw * MathF.Cos(pitch) + Vector3.Up * MathF.Sin(pitch);
            float len = dry ? R(0.070f, 0.095f) : R(0.102f, 0.136f) * (lod == 0 ? 1 : 1.08f);
            var root = Stem(top + (dry ? -0.012f - 0.040f * t : 0.012f - 0.020f * t)) + outw * (dry ? 0.008f : 0.004f);
            var flat = new Vector3(-outw.Z, 0, outw.X).Rotated(grow, dry ? 0 : R(-0.75f, 0.75f));
            FanLeaf(root, grow, flat, len * (dry ? 0.62f : 0.98f), len, dry ? 2 : i & 1, dry ? 0.62f : Mathf.Lerp(1, 0.50f, t));
        }
    }

    /// <summary>One fan leaf with its stalk, folded along the middle and bending under its own weight. tile: which quarter of the picture.</summary>
    void FanLeaf(Vector3 root, Vector3 grow, Vector3 side, float width, float length, int tile, float shade)
    {
        int b = Pos.Count; float rnd = R(0, 1); var up = side.Cross(grow).Normalized(); if (up.Y < 0) up = -up;
        for (int j = 0; j < 3; j++)
            for (int i = 0; i < 3; i++)
            {
                float u = i * 0.5f - 0.5f, v = j * 0.5f;
                var p = root + side * (u * width) + grow * (v * length) + Vector3.Down * (v * v * length * 0.24f) - up * (MathF.Abs(u) * width * 0.22f * v);
                Pos.Add(p); Nrm.Add((up * 0.9f + grow * 0.35f + side * u * 0.8f).Normalized());
                Uv.Add(new Vector2((tile & 1) * 0.5f + 0.006f + (u + 0.5f) * 0.488f, (tile >> 1) * 0.5f + 0.006f + (1 - v) * 0.488f));
                Col.Add(new Color(shade * Mathf.Lerp(0.55f, 1, v), 0.7f * v, rnd, PalmLayer / 16f));
            }
        for (int j = 0; j < 2; j++) for (int i = 0; i < 2; i++) { int a = b + j * 3 + i; Idx.AddRange(new[] { a, a + 1, a + 3, a + 1, a + 4, a + 3 }); }
    }

    // ---------------------------------------------------------------- fir

    void Conifer(int lod)
    {
        Tube(y => new Vector3(0.006f * MathF.Sin(y * 6), y * 0.96f, 0.006f * MathF.Cos(y * 5)), y => 0.0175f * (1 - y * 0.93f) + 0.010f * MathF.Exp(-y * 45), lod == 0 ? 7 : 4, lod == 0 ? 6 : 2, BarkLayer, 12);
        int whorls = lod == 0 ? 20 : 14, per = lod == 0 ? 6 : 5; float spin = 0;
        for (int w = 0; w < whorls; w++)
        {
            float t = w / (whorls - 1f), y = Mathf.Lerp(0.105f, 0.93f, MathF.Pow(t, 0.92f));
            float len = 0.232f * MathF.Pow(1 - t, 0.82f) * Mathf.Lerp(0.86f, 1, MathF.Min(1, t * 6)) + 0.034f;
            spin += 2.39996f;
            int n = t > 0.85f ? per - 2 : per;
            for (int i = 0; i < n; i++)
            {
                float a = spin + i * MathF.Tau / n + R(-0.16f, 0.16f), l = len * R(0.80f, 1.14f);
                var outw = new Vector3(MathF.Cos(a), 0, MathF.Sin(a));
                // low branches hang, high ones reach up
                var grow = (outw + Vector3.Up * Mathf.Lerp(-0.30f, 0.55f, MathF.Pow(t, 1.3f))).Normalized();
                var flat = new Vector3(-outw.Z, 0, outw.X); var up = flat.Cross(grow); if (up.Y < 0) up = -up;
                float yy = y + R(-0.026f, 0.026f) * (1 - t), width = MathF.Max(l * (lod == 0 ? 1.0f : 1.4f), lod == 0 ? 0.105f : 0.18f), length = l * 1.12f;
                for (int k = 0; k < 2; k++)
                {
                    float tilt = (k == 0 ? 0.80f : -0.80f) + R(-0.15f, 0.15f);
                    var side = (flat * MathF.Cos(tilt) + up * MathF.Sin(tilt)).Normalized();
                    FirCard(new Vector3(0, yy, 0) + outw * 0.004f, grow, side, width, length, t);
                }
            }
        }
        for (int k = 0; k < 2; k++) FirCard(new Vector3(0, 0.875f, 0), Vector3.Up, k == 0 ? Vector3.Right : Vector3.Back, 0.075f, 0.125f, 1);
    }

    void FirCard(Vector3 root, Vector3 grow, Vector3 side, float width, float length, float t)
    {
        int b = Pos.Count; float rnd = R(0, 1);
        var up = side.Cross(grow).Normalized(); if (up.Y < 0) up = -up;
        for (int i = 0; i < 4; i++)
        {
            float u = (i & 1) == 0 ? -0.5f : 0.5f, v = i < 2 ? 0 : 1;
            var p = root + side * (u * width) + grow * (v * length) + Vector3.Down * (v * v * length * 0.10f);
            Pos.Add(p);
            var radial = new Vector3(p.X, 0, p.Z); radial = radial.LengthSquared() > 1e-6f ? radial.Normalized() : grow;
            Nrm.Add((radial * 0.75f + Vector3.Up * 0.45f + up * 0.35f + side * u * 0.5f).Normalized());
            Uv.Add(new Vector2(u + 0.5f, 1 - v));
            float shade = Mathf.Lerp(0.30f, 1, MathF.Pow(v, 0.8f)) * Mathf.Lerp(0.72f, 1, t);
            Col.Add(new Color(shade, v * 0.6f, rnd, 6 / 16f));
        }
        Idx.AddRange(new[] { b, b + 1, b + 2, b + 1, b + 3, b + 2 });
    }

    // ---------------------------------------------------------------- pieces

    /// <summary>One leafy twig. Normals point out of the foliage mass and the crown, so the tree shades as a soft volume.</summary>
    void Card(Vector3 root, Vector3 grow, Vector3 side, float w, float h, int layer, Vector3 puff, Vector3 centre, float halfW, float halfH)
    {
        int b = Pos.Count; float rnd = R(0, 1); bool flip = R(0, 1) < 0.5f;
        for (int i = 0; i < 4; i++)
        {
            float u = (i & 1) == 0 ? -0.5f : 0.5f, v = i < 2 ? 0 : 1;
            var p = root + side * (u * w) + grow * (v * h);
            Pos.Add(p);
            var rel = new Vector3((p.X - centre.X) / halfW, (p.Y - centre.Y) / halfH, (p.Z - centre.Z) / halfW);
            var n = (p - puff).Normalized() * 0.62f + rel.Normalized() * 0.55f + Vector3.Up * 0.18f;
            Nrm.Add(n.Normalized());
            Uv.Add(new Vector2(flip ? 0.5f - u : u + 0.5f, 1 - v));
            float depth = rel.Length(), shade = Mathf.Lerp(0.34f, 1, EnvNoise.Smooth(0.30f, 0.98f, depth)) * Mathf.Lerp(0.60f, 1, EnvNoise.Smooth(-1, 0.45f, rel.Y));
            Col.Add(new Color(shade, 0.25f + 0.75f * v, rnd, layer / 16f));
        }
        Idx.AddRange(new[] { b, b + 1, b + 2, b + 1, b + 3, b + 2 });
    }

    /// <summary>A bent, tapering tube for trunks and limbs. t runs 0..1 along it.</summary>
    void Tube(Func<float, Vector3> path, Func<float, float> radius, int sides, int segs, int layer, float vRepeat)
    {
        int b = Pos.Count;
        for (int s = 0; s <= segs; s++)
        {
            float t = s / (float)segs; if (segs > 4) t = MathF.Pow(t, 1.35f); // more rings near the root flare
            var p = path(t); var d = (path(MathF.Min(1, t + 0.02f)) - path(MathF.Max(0, t - 0.02f))).Normalized();
            var x = MathF.Abs(d.Y) > 0.95f ? Vector3.Right : Vector3.Up; var u = d.Cross(x).Normalized(); var v = u.Cross(d);
            float r = radius(t);
            for (int i = 0; i <= sides; i++)
            {
                float a = i * MathF.Tau / sides; var n = u * MathF.Cos(a) + v * MathF.Sin(a);
                Pos.Add(p + n * r); Nrm.Add(n); Uv.Add(new Vector2(i / (float)sides, t * vRepeat * 0.5f));
                Col.Add(new Color(Mathf.Lerp(0.66f, 0.34f, EnvNoise.Smooth(0.10f, 0.6f, p.Y)), 0, 0.5f, layer / 16f));
            }
        }
        for (int s = 0; s < segs; s++)
            for (int i = 0; i < sides; i++)
            {
                int a = b + s * (sides + 1) + i, c = a + sides + 1;
                Idx.AddRange(new[] { a, a + 1, c, a + 1, c + 1, c });
            }
    }
}