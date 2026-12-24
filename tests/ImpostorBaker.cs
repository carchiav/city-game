using System;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>
/// Draws the tree models into small pictures with a software rasteriser: 9 species x 4 turns x 4 camera heights (0, 30, 60, 90 degrees).
/// Layer = species * 16 + turn * 4 + height. Used only by the asset baker.
/// </summary>
public static class ImpostorBaker
{
    public const int Size = 256, SS = 4, Frames = TreeField.Species * 16;

    /// <summary>textures: the 16 tree layers as RGBA8 images. Returns colour (with alpha) and normal (x, y, shade) images.</summary>
    public static (Image[] color, Image[] normal) Bake(Image[] textures)
    {
        var tex = new byte[textures.Length][];
        for (int i = 0; i < tex.Length; i++) { var im = (Image)textures[i].Duplicate(); im.Convert(Image.Format.Rgba8); tex[i] = im.GetData(); }
        var models = new TreeMeshes[TreeField.Species];
        for (int k = 0; k < models.Length; k++) models[k] = TreeMeshes.Build(k, 0);
        var col = new Image[Frames]; var nrm = new Image[Frames];
        // few at a time: each frame needs about 32 MB while it is drawn
        Parallel.For(0, Frames, new ParallelOptions { MaxDegreeOfParallelism = 6 }, f => { (col[f], nrm[f]) = Draw(models[f / 16], TreeMeshes.ImpostorHalf[f / 16], f / 4 % 4 * MathF.Tau / 4 + 0.4f, f % 4 * MathF.PI / 6, tex); });
        return (col, nrm);
    }

    static (Image, Image) Draw(TreeMeshes m, float half, float turn, float elev, byte[][] tex)
    {
        const int N = Size * SS;
        var depth = new float[N * N]; Array.Fill(depth, -1e9f); var c = new Vector3[N * N]; var n = new Vector3[N * N]; var ao = new float[N * N];
        // camera basis: looking at the middle of the tree from a height of "elev"
        var back = new Vector3(MathF.Sin(turn) * MathF.Cos(elev), MathF.Sin(elev), MathF.Cos(turn) * MathF.Cos(elev));
        var right = new Vector3(MathF.Cos(turn), 0, -MathF.Sin(turn)); var up = back.Cross(right);
        var mid = new Vector3(0, 0.5f, 0); int vc = m.Pos.Count; var s = new Vector3[vc];
        for (int i = 0; i < vc; i++)
        {
            var p = m.Pos[i] - mid;
            s[i] = new Vector3((p.Dot(right) / half * 0.5f + 0.5f) * N, (0.5f - p.Dot(up) / half * 0.5f) * N, p.Dot(back));
        }
        for (int t = 0; t < m.Idx.Count; t += 3)
        {
            int ia = m.Idx[t], ib = m.Idx[t + 1], ic = m.Idx[t + 2]; Vector3 a = s[ia], b = s[ib], d = s[ic];
            float area = (b.X - a.X) * (d.Y - a.Y) - (b.Y - a.Y) * (d.X - a.X); if (MathF.Abs(area) < 1e-4f) continue;
            int x0 = Math.Max(0, (int)MathF.Min(a.X, MathF.Min(b.X, d.X))), x1 = Math.Min(N - 1, (int)MathF.Max(a.X, MathF.Max(b.X, d.X)) + 1);
            int y0 = Math.Max(0, (int)MathF.Min(a.Y, MathF.Min(b.Y, d.Y))), y1 = Math.Min(N - 1, (int)MathF.Max(a.Y, MathF.Max(b.Y, d.Y)) + 1);
            var img = tex[(int)(m.Col[ia].A * 16 + 0.5f)];
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float px = x + 0.5f, py = y + 0.5f;
                    float wb = ((px - a.X) * (d.Y - a.Y) - (py - a.Y) * (d.X - a.X)) / area, wc = ((b.X - a.X) * (py - a.Y) - (b.Y - a.Y) * (px - a.X)) / area, wa = 1 - wb - wc;
                    if (wa < 0 || wb < 0 || wc < 0) continue;
                    float z = a.Z * wa + b.Z * wb + d.Z * wc; int k = y * N + x; if (z <= depth[k]) continue;
                    var uv = m.Uv[ia] * wa + m.Uv[ib] * wb + m.Uv[ic] * wc;
                    int tx = ((int)(uv.X * 512) % 512 + 512) % 512, ty = ((int)(uv.Y * 512) % 512 + 512) % 512, q = (ty * 512 + tx) * 4;
                    if (img[q + 3] < 120) continue;
                    depth[k] = z;
                    // average in linear light
                    c[k] = new Vector3(Lin(img[q]), Lin(img[q + 1]), Lin(img[q + 2])) * (0.90f + 0.2f * m.Col[ia].B);
                    var w = m.Nrm[ia] * wa + m.Nrm[ib] * wb + m.Nrm[ic] * wc;
                    n[k] = new Vector3(w.Dot(right), w.Dot(up), MathF.Max(w.Dot(back), 0.05f)).Normalized();
                    ao[k] = m.Col[ia].R * wa + m.Col[ib].R * wb + m.Col[ic].R * wc;
                }
        }
        var co = new Vector4[Size * Size]; var no = new Vector4[Size * Size];
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                Vector3 cs = default, ns = default; float hit = 0, sh = 0;
                for (int j = 0; j < SS; j++)
                    for (int i = 0; i < SS; i++) { int k = (y * SS + j) * N + x * SS + i; if (depth[k] < -1e8f) continue; hit++; cs += c[k]; ns += n[k]; sh += ao[k]; }
                float cover = hit / (SS * SS); if (hit == 0) continue;
                cs /= hit; ns = (ns / hit).Normalized(); sh /= hit;
                co[y * Size + x] = new Vector4(Gam(cs.X), Gam(cs.Y), Gam(cs.Z), 1) * cover;
                no[y * Size + x] = new Vector4(ns.X * 0.5f + 0.5f, ns.Y * 0.5f + 0.5f, sh, 1) * cover;
            }
        return (LeafPainter.ToImage(co, Size, Size), LeafPainter.ToImage(no, Size, Size));
    }

    static float Lin(byte b) => MathF.Pow(b / 255f, 2.2f);
    static float Gam(float v) => MathF.Pow(MathF.Max(v, 0), 1 / 2.2f);
}