using System;
using System.Collections.Generic;
using Godot;

namespace CityGame;

/// <summary>
/// Developer tool: builds the texture arrays and the sign atlas used by the building shader and saves them in assets/buildings.
/// Every albedo layer is divided by its mean colour and stored at half scale, so the shader's tint IS the average albedo.
/// Run once with a window (the sign atlas renders text): cg.ps1 run -Scene res://tests/BuildingsBake.tscn
/// </summary>
public partial class BuildingsBake : Node
{
    const int N = 512;
    const string Src = "res://assets/textures/", Dst = "res://assets/buildings/";

    sealed class Layer
    {
        public Vector3[] Col = new Vector3[N * N];   // linear
        public float[] H = new float[N * N];         // height in metres, used when Nrm is null
        public Vector2[] Nrm;                        // tangent-space normal xy
        public float[] Rough = new float[N * N], Ao = new float[N * N], Mask;
        public Layer(float rough = 0.85f) { Array.Fill(Rough, rough); Array.Fill(Ao, 1f); Array.Fill(Col, Vector3.One * 0.5f); }
    }

    int _frame; SubViewport _vp;

    public override void _Ready()
    {
        _vp = new SubViewport { Size = new Vector2I(2048, 2048), TransparentBg = false, RenderTargetUpdateMode = SubViewport.UpdateMode.Always };
        AddChild(_vp);
        _vp.AddChild(new ColorRect { Color = Colors.Black, Size = new Vector2(2048, 2048) });
        int cw = 2048 / BuildingLayers.SignCols, ch = 2048 / BuildingLayers.SignRows;
        string[][] fonts = { new[] { "Segoe UI Black", "Arial Black" }, new[] { "Georgia" }, new[] { "Impact" }, new[] { "Trebuchet MS" }, new[] { "Segoe UI Semibold" }, new[] { "Rockwell", "Georgia" } };
        for (int i = 0; i < BuildingLayers.Signs.Length; i++)
        {
            string t = BuildingLayers.Signs[i];
            var cell = new Control { Position = new Vector2(i % BuildingLayers.SignCols * cw, i / BuildingLayers.SignCols * ch), Size = new Vector2(cw, ch), ClipContents = true };
            _vp.AddChild(cell);
            if (t == "+") { cell.AddChild(Bar(cw / 2 - 16, 14, 32, 100)); cell.AddChild(Bar(cw / 2 - 50, 48, 100, 32)); continue; }
            if (t == "ARROW") { cell.AddChild(Bar(130, 56, 190, 18)); cell.AddChild(new Polygon2D { Polygon = new[] { new Vector2(310, 30), new Vector2(390, 65), new Vector2(310, 100) } }); continue; }
            if (t == "LOGO") { cell.AddChild(new Polygon2D { Polygon = new[] { new Vector2(256, 12), new Vector2(312, 64), new Vector2(256, 116), new Vector2(200, 64) } }); cell.AddChild(new Polygon2D { Color = Colors.Black, Polygon = new[] { new Vector2(256, 40), new Vector2(282, 64), new Vector2(256, 88), new Vector2(230, 64) } }); continue; }
            if (t == "0123456789") { for (int d = 0; d < 10; d++) { var l = new Label { Text = t[d].ToString(), Position = new Vector2(d * 51.2f, 0), Size = new Vector2(51.2f, ch), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; l.AddThemeFontOverride("font", new SystemFont { FontNames = fonts[0], FontWeight = 900 }); l.AddThemeFontSizeOverride("font_size", 80); cell.AddChild(l); } continue; }
            bool civic = i >= 36 && i < 52;
            var font = new SystemFont { FontNames = fonts[civic ? 4 : i * 7 % fonts.Length], FontWeight = 700, GenerateMipmaps = false };
            int size = 96;
            while (size > 20 && font.GetStringSize(t, HorizontalAlignment.Left, -1, size).X > cw - 36) size -= 2;
            var lab = new Label { Text = t, Size = new Vector2(cw, ch), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            lab.AddThemeFontOverride("font", font); lab.AddThemeFontSizeOverride("font_size", size); lab.AddThemeColorOverride("font_color", Colors.White);
            cell.AddChild(lab);
        }
    }

    static ColorRect Bar(float x, float y, float w, float h) => new() { Position = new Vector2(x, y), Size = new Vector2(w, h), Color = Colors.White };

    public override void _Process(double delta)
    {
        if (++_frame != 6) return;
        DirAccess.MakeDirRecursiveAbsolute(ProjectSettings.GlobalizePath(Dst));
        var sign = _vp.GetTexture().GetImage();
        sign.Convert(Image.Format.R8); sign.GenerateMipmaps();
        Check(sign.CompressFromChannels(Image.CompressMode.S3Tc, Image.UsedChannels.R), "sign compress");
        Check(ResourceSaver.Save(ImageTexture.CreateFromImage(sign), Dst + "bld_signs.res", ResourceSaver.SaverFlags.Compress), "signs");

        var alb = new Godot.Collections.Array<Image>(); var nrm = new Godot.Collections.Array<Image>();
        for (int i = 0; i < (int)Tex.Count; i++)
        {
            var l = Make((Tex)i);
            Finish(l, (Tex)i, out var a, out var n);
            alb.Add(a); nrm.Add(n);
        }
        var ta = new Texture2DArray(); Check(ta.CreateFromImages(alb), "albedo array");
        var tn = new Texture2DArray(); Check(tn.CreateFromImages(nrm), "normal array");
        Check(ResourceSaver.Save(ta, Dst + "bld_albedo.res", ResourceSaver.SaverFlags.Compress), "albedo");
        Check(ResourceSaver.Save(tn, Dst + "bld_normal.res", ResourceSaver.SaverFlags.Compress), "normal");
        GetTree().Quit();
    }

    static void Check(Error e, string what) => GD.Print($"{what}: {e}");

    // ------------------------------------------------------------ packing

    static float ToSrgb(float v) => v <= 0.0031308f ? v * 12.92f : 1.055f * MathF.Pow(v, 1 / 2.4f) - 0.055f;
    static float ToLin(float v) => v <= 0.04045f ? v / 12.92f : MathF.Pow((v + 0.055f) / 1.055f, 2.4f);
    static byte B(float v) => (byte)Math.Clamp((int)(v * 255f + 0.5f), 0, 255);

    static void Finish(Layer l, Tex id, out Image a, out Image n)
    {
        var mean = Vector3.Zero;
        foreach (var c in l.Col) mean += c;
        mean /= N * N;
        GD.Print($"layer {(int)id} {id}: mean sRGB {ToSrgb(mean.X):0.000} {ToSrgb(mean.Y):0.000} {ToSrgb(mean.Z):0.000}");
        var da = new byte[N * N * 4]; var dn = new byte[N * N * 4];
        var size = BuildingLayers.Size[(int)id];
        float px = size.X / N, py = size.Y / N;
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                int i = y * N + x;
                var c = l.Col[i];
                da[i * 4] = B(ToSrgb(Math.Min(1, c.X / mean.X * 0.5f)));
                da[i * 4 + 1] = B(ToSrgb(Math.Min(1, c.Y / mean.Y * 0.5f)));
                da[i * 4 + 2] = B(ToSrgb(Math.Min(1, c.Z / mean.Z * 0.5f)));
                da[i * 4 + 3] = l.Mask == null ? (byte)255 : B(l.Mask[i]);
                Vector2 nn;
                if (l.Nrm != null) nn = l.Nrm[i];
                else
                {
                    float hx = l.H[y * N + (x + 1) % N] - l.H[y * N + (x + N - 1) % N];
                    float hy = l.H[(y + 1) % N * N + x] - l.H[(y + N - 1) % N * N + x];
                    var v = new Vector3(-hx / (2 * px), hy / (2 * py), 1).Normalized(); // image y is down, normal map y is up
                    nn = new Vector2(v.X, v.Y);
                }
                dn[i * 4] = B(nn.X * 0.5f + 0.5f); dn[i * 4 + 1] = B(nn.Y * 0.5f + 0.5f);
                dn[i * 4 + 2] = B(l.Rough[i]); dn[i * 4 + 3] = B(l.Ao[i]);
            }
        a = Image.CreateFromData(N, N, false, Image.Format.Rgba8, da);
        n = Image.CreateFromData(N, N, false, Image.Format.Rgba8, dn);
        a.GenerateMipmaps(); n.GenerateMipmaps();
        var ea = a.Compress(Image.CompressMode.Bptc, Image.CompressSource.Srgb);
        var en = n.Compress(Image.CompressMode.Bptc, Image.CompressSource.Generic);
        if (ea != Error.Ok || en != Error.Ok) GD.Print($"  compress failed {ea} {en}");
    }

    // ------------------------------------------------------------ sources

    static Image Load(string name, string map)
    {
        string p = Src + name + "/" + map + ".jpg";
        if (!ResourceLoader.Exists(p)) return null;
        var im = GD.Load<Texture2D>(p).GetImage();
        if (im.IsCompressed()) im.Decompress();
        im.ClearMipmaps(); im.Convert(Image.Format.Rgb8);
        return im;
    }

    /// <summary>Photo textures, box filtered to 512 x 512.</summary>
    static Layer Photo(string name, float saturation = 1f, float contrast = 1f, float roughMul = 1f)
    {
        var l = new Layer();
        void Sample(string map, bool srgb, Action<int, Vector3> put)
        {
            var im = Load(name, map); if (im == null) return;
            var d = im.GetData(); int w = im.GetWidth(), h = im.GetHeight(), kx = Math.Max(1, w / N), ky = Math.Max(1, h / N);
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    var s = Vector3.Zero;
                    for (int j = 0; j < ky; j++)
                        for (int i = 0; i < kx; i++)
                        {
                            int o = ((y * h / N + j) * w + x * w / N + i) * 3;
                            var c = new Vector3(d[o] / 255f, d[o + 1] / 255f, d[o + 2] / 255f);
                            s += srgb ? new Vector3(ToLin(c.X), ToLin(c.Y), ToLin(c.Z)) : c;
                        }
                    put(y * N + x, s / (kx * ky));
                }
        }
        Sample("color", true, (i, c) => l.Col[i] = c);
        var mean = Vector3.Zero; foreach (var c in l.Col) mean += c; mean /= N * N;
        for (int i = 0; i < N * N; i++)
        {
            var c = l.Col[i]; float g = c.X * 0.3f + c.Y * 0.59f + c.Z * 0.11f;
            c = new Vector3(g, g, g).Lerp(c, saturation);
            l.Col[i] = (mean + (c - mean) * contrast).Clamp(Vector3.One * 0.004f, Vector3.One);
        }
        l.Nrm = new Vector2[N * N];
        Sample("normal", false, (i, c) => l.Nrm[i] = new Vector2(c.X * 2 - 1, c.Y * 2 - 1));
        Sample("rough", false, (i, c) => l.Rough[i] = Math.Clamp(c.X * roughMul, 0.05f, 1f));
        Sample("ao", false, (i, c) => l.Ao[i] = c.X);
        return l;
    }

    // ------------------------------------------------------------ tileable noise

    static uint Hash(int x, int y, int s) { uint h = (uint)(x * 374761393 + y * 668265263 + s * 1274126177); h = (h ^ (h >> 13)) * 1274126177u; return h ^ (h >> 16); }
    static float Rnd(int x, int y, int s) => (Hash(x, y, s) & 0xFFFFFF) / 16777216f;
    static float Noise(float x, float y, int period, int s)
    {
        int ix = (int)MathF.Floor(x), iy = (int)MathF.Floor(y); float fx = x - ix, fy = y - iy;
        fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
        int P(int v) => ((v % period) + period) % period;
        float a = Rnd(P(ix), P(iy), s), b = Rnd(P(ix + 1), P(iy), s), c = Rnd(P(ix), P(iy + 1), s), d = Rnd(P(ix + 1), P(iy + 1), s);
        return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
    }
    /// <summary>Tileable fractal noise, u and v in 0..1, about 0..1.</summary>
    static float Fbm(float u, float v, int baseFreq, int oct, int s)
    {
        float sum = 0, amp = 0.5f, norm = 0; int f = baseFreq;
        for (int o = 0; o < oct; o++) { sum += amp * Noise(u * f, v * f, f, s + o * 17); norm += amp; amp *= 0.5f; f *= 2; }
        return sum / norm;
    }
    static float Smooth(float a, float b, float x) { x = Math.Clamp((x - a) / (b - a), 0, 1); return x * x * (3 - 2 * x); }
    static Vector3 Grey(float g) => new(g, g, g);

    // ------------------------------------------------------------ layers

    delegate void Px(float u, float v, int i, Layer l);
    static Layer Gen(float rough, Px f)
    {
        var l = new Layer(rough);
        for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) f((x + 0.5f) / N, (y + 0.5f) / N, y * N + x, l);
        return l;
    }

    static Layer Make(Tex t)
    {
        switch (t)
        {
            case Tex.Brick: return Photo("brick_a", 0.75f, 0.95f, 1.1f);
            case Tex.Stone: return Photo("brick_b", 0.7f, 0.9f, 1.1f);
            case Tex.Concrete: return Photo("concrete", 1f, 1.25f, 1.2f);
            case Tex.Plaster: return Photo("plaster", 1f, 1f, 1.2f);
            case Tex.ClayTile: return Tiles();
            case Tex.Asphalt: return AsphaltLayer();
            case Tex.Grass: return Photo("grass_a");
            case Tex.Gravel: return Photo("gravel_b", 0.8f);
            case Tex.Cobble: return Photo("paving", 0.6f);
            case Tex.Soil: return Soil();
            case Tex.Coal: return Photo("gravel_a", 0.3f, 1.2f, 0.8f);
            case Tex.Plain:
                return Gen(0.55f, (u, v, i, l) => { float n = Fbm(u, v, 4, 6, 1); l.Col[i] = Grey(0.47f + 0.06f * n); l.H[i] = 0.0004f * n; l.Rough[i] = 0.48f + 0.14f * n; });
            case Tex.Siding:
                return Gen(0.7f, (u, v, i, l) =>
                {
                    float b = v * 8; int row = (int)b; float f = b - row; // f grows downwards
                    float grain = Fbm(u * 0.999f, v, 6, 5, 3) * 0.5f + Noise(u * 24, v * 256, 256, 9) * 0.5f;
                    float joint = MathF.Abs(((u + Rnd(row, 0, 4)) % 1f) - 0.5f) < 0.0016f ? 1 : 0;
                    float shade = 1f - 0.62f * Smooth(0.13f, 0.0f, f) - 0.25f * joint;
                    l.Col[i] = Grey((0.47f + 0.05f * grain + 0.03f * Rnd(row, 1, 5)) * shade);
                    l.H[i] = 0.016f * Smooth(0f, 0.04f, f) * (0.35f + 0.65f * f) + 0.0005f * grain;
                    l.Ao[i] = 1f - 0.5f * Smooth(0.16f, 0.0f, f);
                    l.Rough[i] = 0.62f + 0.15f * grain;
                });
            case Tex.Shingle:
                return Gen(0.93f, (u, v, i, l) =>
                {
                    float r = v * 12; int row = (int)r; float f = r - row;
                    float cu = u * 7 + (row % 2) * 0.5f + 0.17f * Rnd(row, 7, 1); int col = ((int)MathF.Floor(cu) % 7 + 7) % 7; float cf = cu - MathF.Floor(cu);
                    float tone = 0.72f + 0.5f * Rnd(col, row, 2); float grit = Noise(u * 256, v * 256, 256, 3);
                    float slot = Smooth(0.03f, 0.012f, MathF.Min(cf, 1 - cf)) * (Rnd(col, row, 8) > 0.3f ? 1f : 0.4f);
                    float lap = Smooth(0.14f, 0f, f);
                    l.Col[i] = Grey(0.42f * tone * (0.8f + 0.4f * grit) * (1 - 0.55f * lap) * (1 - 0.6f * slot));
                    l.H[i] = 0.007f * Smooth(0f, 0.06f, f) * (0.5f + 0.5f * f) - 0.004f * slot + 0.0015f * grit + 0.002f * Rnd(col, row, 5);
                    l.Ao[i] = 1 - 0.4f * lap - 0.3f * slot;
                });
            case Tex.MetalRib:
                return Gen(0.45f, (u, v, i, l) =>
                {
                    float c = u * 8; float f = c - MathF.Floor(c);
                    float prof = Smooth(0.12f, 0.26f, f) - Smooth(0.74f, 0.88f, f);
                    float streak = Fbm(u, v * 0.999f, 8, 4, 5) * 0.4f + Noise(u * 64, v * 4, 64, 2) * 0.6f;
                    float seam = Smooth(0.004f, 0.0015f, MathF.Abs(v - 0.5f));
                    l.Col[i] = Grey((0.44f + 0.1f * streak) * (0.78f + 0.22f * prof) * (1 - 0.35f * seam));
                    l.H[i] = 0.03f * prof; l.Rough[i] = 0.4f + 0.2f * streak; l.Ao[i] = 0.72f + 0.28f * prof;
                });
            case Tex.SeamRoof:
                return Gen(0.4f, (u, v, i, l) =>
                {
                    float c = u * 4; float f = MathF.Abs(c - MathF.Floor(c) - 0.5f);
                    float rib = Smooth(0.045f, 0.02f, f), near = Smooth(0.13f, 0.045f, f);
                    float n = Fbm(u, v, 4, 5, 6);
                    l.Col[i] = Grey((0.46f + 0.08f * n) * (1 - 0.3f * near * (1 - rib)));
                    l.H[i] = 0.03f * rib; l.Rough[i] = 0.36f + 0.16f * n; l.Ao[i] = 1 - 0.35f * near * (1 - rib);
                });
            case Tex.Plank:
                return Gen(0.8f, (u, v, i, l) =>
                {
                    float c = u * 10; int col = (int)c; float f = c - col; float e = MathF.Min(f, 1 - f);
                    float grain = Noise(u * 160, v * 8 + (int)(Rnd(col, 0, 3) * 9), 160, col) * 0.6f + Fbm(u, v, 8, 4, 12) * 0.4f;
                    float gap = Smooth(0.05f, 0.02f, e);
                    l.Col[i] = new Vector3(0.5f, 0.47f, 0.43f) * (0.75f + 0.35f * Rnd(col, 1, 7)) * (0.72f + 0.5f * grain) * (1 - 0.75f * gap);
                    l.H[i] = -0.008f * gap + 0.0012f * grain; l.Ao[i] = 1 - 0.5f * gap; l.Rough[i] = 0.7f + 0.2f * grain;
                });
            case Tex.Paver:
                return Gen(0.85f, (u, v, i, l) =>
                {
                    float r = v * 4; int row = (int)r; float fy = r - row; float cu = u * 4 + (row % 2) * 0.5f; int col = (int)MathF.Floor(cu) % 4; float fx = cu - MathF.Floor(cu);
                    float e = MathF.Min(MathF.Min(fx, 1 - fx), MathF.Min(fy, 1 - fy)); float gap = Smooth(0.022f, 0.008f, e);
                    float n = Fbm(u, v, 8, 5, 21), grit = Noise(u * 256, v * 256, 256, 4);
                    l.Col[i] = new Vector3(0.5f, 0.49f, 0.47f) * (0.84f + 0.2f * Rnd(col, row, 9)) * (0.84f + 0.24f * n + 0.1f * grit) * (1 - 0.55f * gap);
                    l.H[i] = -0.005f * gap + 0.0008f * grit; l.Ao[i] = 1 - 0.4f * gap;
                });
            case Tex.Leaves: return LeavesLayer();
            case Tex.Solar:
                return Gen(0.12f, (u, v, i, l) =>
                {
                    float cx = u * 6, cy = v * 10; float fx = cx - MathF.Floor(cx), fy = cy - MathF.Floor(cy);
                    float frame = MathF.Min(MathF.Min(u, 1 - u), MathF.Min(v, 1 - v) * 1.6f) < 0.022f ? 1 : 0;
                    float gap = MathF.Min(MathF.Min(fx, 1 - fx), MathF.Min(fy, 1 - fy)) < 0.03f ? 1 : 0;
                    float bus = MathF.Abs(fx - 0.33f) < 0.012f || MathF.Abs(fx - 0.67f) < 0.012f ? 0.5f : 0;
                    var cell = new Vector3(0.016f, 0.03f, 0.085f) * (0.85f + 0.3f * Rnd((int)cx, (int)cy, 3));
                    l.Col[i] = cell.Lerp(new Vector3(0.25f, 0.27f, 0.3f), Math.Max(gap * 0.55f, bus)).Lerp(new Vector3(0.6f, 0.61f, 0.63f), frame);
                    l.Rough[i] = frame > 0 ? 0.4f : 0.12f; l.H[i] = 0.004f * frame;
                });
            case Tex.Panel:
                return Gen(0.4f, (u, v, i, l) =>
                {
                    float r = v * 3; int row = (int)r; float fy = r - row; float c = u * 2; int col = (int)c; float fx = c - col;
                    float e = MathF.Min(MathF.Min(fx, 1 - fx) * 1.5f, MathF.Min(fy, 1 - fy)); float gap = Smooth(0.02f, 0.009f, e);
                    float n = Fbm(u, v, 5, 4, 31);
                    l.Col[i] = Grey((0.47f + 0.05f * Rnd(col, row, 3) + 0.03f * n) * (1 - 0.7f * gap));
                    l.H[i] = -0.012f * gap; l.Ao[i] = 1 - 0.6f * gap; l.Rough[i] = 0.34f + 0.12f * n;
                });
            case Tex.Ashlar:
                return Gen(0.8f, (u, v, i, l) =>
                {
                    float r = v * 6; int row = (int)r; float fy = r - row; float cu = u * 2 + (row % 2) * 0.5f; int col = (int)MathF.Floor(cu) % 2; float fx = cu - MathF.Floor(cu);
                    float e = MathF.Min(MathF.Min(fx, 1 - fx) * 3f, MathF.Min(fy, 1 - fy)); float gap = Smooth(0.045f, 0.012f, e);
                    float n = Fbm(u, v, 6, 6, 41), vein = Fbm(u, v, 3, 3, 47);
                    l.Col[i] = new Vector3(0.5f, 0.485f, 0.46f) * (0.88f + 0.16f * Rnd(col, row, 5)) * (0.82f + 0.24f * n + 0.12f * vein) * (1 - 0.42f * gap);
                    l.H[i] = -0.012f * gap + 0.002f * n; l.Ao[i] = 1 - 0.5f * gap;
                });
            case Tex.Door:
                return Gen(0.5f, (u, v, i, l) =>
                {
                    float d = 1;
                    float[] ys = { 0.05f, 0.24f, 0.29f, 0.6f, 0.66f, 0.95f };
                    for (int c = 0; c < 2; c++) for (int r = 0; r < 3; r++)
                            d = MathF.Min(d, RectDist(u, v * 2.1f, c == 0 ? 0.12f : 0.54f, ys[r * 2] * 2.1f, c == 0 ? 0.46f : 0.88f, ys[r * 2 + 1] * 2.1f));
                    float groove = Smooth(0.035f, 0.0f, MathF.Abs(d)); float n = Fbm(u, v, 8, 4, 51);
                    float edge = MathF.Min(MathF.Min(u, 1 - u), MathF.Min(v, 1 - v) * 2) < 0.012f ? 0.5f : 1;
                    float knob = Smooth(0.03f, 0.02f, new Vector2(u - 0.93f, (v - 0.53f) * 2.1f).Length());
                    l.Col[i] = Grey(0.5f * (0.95f + 0.1f * n) * (1 - 0.45f * groove) * edge * (1 - 0.7f * knob)); l.H[i] = -0.012f * groove; l.Ao[i] = 1 - 0.4f * groove;
                });
            case Tex.GarageDoor:
                return Gen(0.5f, (u, v, i, l) =>
                {
                    float r = v * 4; int row = (int)r; float fy = r - row; float c = u * 4; float fx = c - MathF.Floor(c);
                    float d = RectDist(fx, fy, 0.07f, 0.17f, 0.93f, 0.83f); float groove = Smooth(0.07f, 0f, MathF.Abs(d));
                    float seam = Smooth(0.05f, 0.015f, MathF.Min(fy, 1 - fy)); float n = Fbm(u, v, 8, 4, 61);
                    l.Col[i] = Grey(0.5f * (0.95f + 0.1f * n) * (1 - 0.28f * groove) * (1 - 0.5f * seam)); l.H[i] = -0.008f * groove - 0.012f * seam; l.Ao[i] = 1 - 0.3f * seam;
                });
            case Tex.Stripe:
                {
                    var l = Gen(0.8f, (u, v, i, k) => { k.Col[i] = Grey(0.47f + 0.06f * Noise(u * 128, v * 128, 128, 3)); });
                    l.Mask = new float[N * N];
                    for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) l.Mask[y * N + x] = x / (N / 4) % 2 == 0 ? 1 : 0;
                    return l;
                }
            case Tex.Crops: return CropsLayer();
            case Tex.Trash: return TrashLayer();
            case Tex.Membrane:
                return Gen(0.85f, (u, v, i, l) =>
                {
                    float c = u * 4; float f = MathF.Abs(c - MathF.Floor(c) - 0.5f); float seam = Smooth(0.018f, 0.006f, f);
                    float n = Fbm(u, v, 3, 6, 71), stain = Smooth(0.55f, 0.75f, Fbm(u, v, 4, 4, 77)); float grit = Noise(u * 256, v * 256, 256, 6);
                    l.Col[i] = Grey(0.48f * (0.85f + 0.24f * n + 0.08f * grit) * (1 - 0.22f * stain) * (1 - 0.25f * seam)); l.H[i] = 0.003f * seam + 0.0008f * grit;
                });
        }
        return new Layer();
    }

    /// <summary>Distance to a rectangle outline in the same units as the inputs (negative inside).</summary>
    static float RectDist(float x, float y, float x0, float y0, float x1, float y1)
    {
        float dx = MathF.Max(x0 - x, x - x1), dy = MathF.Max(y0 - y, y - y1);
        return dx > 0 && dy > 0 ? MathF.Sqrt(dx * dx + dy * dy) : MathF.Max(dx, dy);
    }

    static Layer Tiles()
    {
        var l = Photo("rooftile", 0.9f, 1.4f, 1f);
        // the photo is very even: vary each tile a little and darken the laps (13 x 13 tiles)
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                int i = y * N + x; float u = (x + 0.5f) / N * 13, v = (y + 0.5f) / N * 13; float fu = u - MathF.Floor(u);
                float tone = 0.78f + 0.42f * Rnd((int)u, (int)v, 5); float side = MathF.Max(0, l.Nrm[i].X) + MathF.Max(0, -l.Nrm[i].X) * 0.6f;
                l.Col[i] *= tone * (1 - 0.45f * Math.Clamp(side, 0, 1)) * (0.88f + 0.12f * Smooth(0, 0.25f, fu));
                l.Rough[i] = Math.Clamp(l.Rough[i] + 0.25f, 0, 1);
            }
        return l;
    }

    static Layer AsphaltLayer() => Gen(0.9f, (u, v, i, l) =>
    {
        float grit = Noise(u * 256, v * 256, 256, 1) * 0.6f + Noise(u * 128, v * 128, 128, 2) * 0.4f, n = Fbm(u, v, 3, 5, 3);
        float a = Fbm(u, v, 5, 5, 8); float crack = Smooth(0.012f, 0.002f, MathF.Abs(a - 0.5f)) * Smooth(0.5f, 0.62f, Fbm(u, v, 3, 3, 14));
        float speck = grit > 0.78f ? 0.25f : 0;
        l.Col[i] = new Vector3(0.5f, 0.5f, 0.505f) * (0.72f + 0.3f * n + 0.3f * (grit - 0.5f) + speck) * (1 - 0.55f * crack);
        l.H[i] = 0.004f * grit - 0.006f * crack; l.Rough[i] = 0.82f + 0.15f * grit; l.Ao[i] = 1 - 0.4f * crack;
    });

    static Layer Soil() => Gen(0.97f, (u, v, i, l) =>
    {
        float n = Fbm(u, v, 5, 7, 81), m = Fbm(u, v, 3, 4, 88), grit = Noise(u * 256, v * 256, 256, 9);
        float stone = Smooth(0.8f, 0.86f, Noise(u * 64, v * 64, 64, 12));
        l.Col[i] = new Vector3(0.33f, 0.235f, 0.15f).Lerp(new Vector3(0.44f, 0.34f, 0.235f), m) * (0.6f + 0.65f * n + 0.25f * grit);
        l.Col[i] = l.Col[i].Lerp(new Vector3(0.42f, 0.4f, 0.37f), stone * 0.7f);
        l.H[i] = 0.03f * n + 0.006f * grit + 0.012f * stone; l.Ao[i] = 0.65f + 0.35f * Smooth(0.25f, 0.6f, n);
    });

    /// <summary>Paint n tileable ellipses, later ones on top. The callback gives the colour from index and depth 0..1.</summary>
    static void Splat(Layer l, int n, int seed, float rMin, float rMax, float aspect, Func<int, float, Vector3> col)
    {
        for (int k = 0; k < n; k++)
        {
            float z = (float)k / n, cx = Rnd(k, 0, seed) * N, cy = Rnd(k, 1, seed) * N, r = Mathf.Lerp(rMin, rMax, Rnd(k, 2, seed)) * N;
            float a = Rnd(k, 3, seed) * MathF.Tau, ca = MathF.Cos(a), sa = MathF.Sin(a);
            float tx = (Rnd(k, 4, seed) - 0.5f) * 1.2f, ty = (Rnd(k, 5, seed) - 0.5f) * 1.2f; var c = col(k, z); int R = (int)r + 1;
            for (int y = -R; y <= R; y++)
                for (int x = -R; x <= R; x++)
                {
                    float px = (x * ca + y * sa) / r, py = (-x * sa + y * ca) / (r * aspect); float w = 1 - 0.55f * px; // pointed at one end
                    if (px * px + py * py / (w * w) > 1) continue;
                    int i = (((int)cy + y) % N + N) % N * N + (((int)cx + x) % N + N) % N;
                    l.Col[i] = c * (MathF.Abs(py) < 0.12f ? 0.85f : 1f); l.Nrm[i] = new Vector2(tx, ty) * 0.7f; l.Ao[i] = 0.35f + 0.65f * z;
                }
        }
    }

    static Layer LeavesLayer()
    {
        var l = new Layer(0.7f) { Nrm = new Vector2[N * N] };
        Array.Fill(l.Col, new Vector3(0.01f, 0.018f, 0.006f)); Array.Fill(l.Ao, 0.3f);
        Splat(l, 3600, 3, 0.012f, 0.03f, 0.5f, (k, z) => new Vector3(0.055f + 0.05f * Rnd(k, 8, 1), 0.13f + 0.09f * Rnd(k, 9, 1), 0.03f) * (0.25f + 1.0f * z));
        return l;
    }

    static Layer CropsLayer()
    {
        var soil = Soil(); var l = new Layer(0.9f) { Nrm = new Vector2[N * N] };
        for (int i = 0; i < N * N; i++) { l.Col[i] = soil.Col[i] * 0.55f; l.Ao[i] = 0.7f; }
        // four rows of leafy plants along v
        for (int k = 0; k < 5200; k++)
        {
            float z = k / 5200f; int row = k % 4; float off = (Rnd(k, 1, 91) + Rnd(k, 2, 91) + Rnd(k, 3, 91)) / 3 - 0.5f;
            int cx = (int)((row + 0.5f + off * 0.95f) / 4 * N), cy = (int)(Rnd(k, 4, 91) * N); float r = 5 + 6 * Rnd(k, 5, 91), a = Rnd(k, 6, 91) * MathF.Tau;
            var c = new Vector3(0.1f + 0.05f * Rnd(k, 7, 91), 0.2f + 0.1f * Rnd(k, 8, 91), 0.035f) * (0.45f + 0.8f * z) * (1.1f - MathF.Abs(off));
            float ca = MathF.Cos(a), sa = MathF.Sin(a);
            for (int y = -11; y <= 11; y++) for (int x = -11; x <= 11; x++)
                {
                    float px = (x * ca + y * sa) / r, py = (-x * sa + y * ca) / (r * 0.35f); if (px * px + py * py > 1) continue;
                    int i = ((cy + y) % N + N) % N * N + ((cx + x) % N + N) % N;
                    l.Col[i] = c; l.Nrm[i] = new Vector2(ca, sa) * 0.35f; l.Ao[i] = 0.6f + 0.4f * z;
                }
        }
        return l;
    }

    static Layer TrashLayer()
    {
        var soil = Soil(); var l = new Layer(0.8f) { Nrm = new Vector2[N * N] };
        for (int i = 0; i < N * N; i++) l.Col[i] = soil.Col[i] * 0.8f;
        Vector3[] pal = { new(0.55f, 0.55f, 0.52f), new(0.03f, 0.03f, 0.035f), new(0.35f, 0.24f, 0.13f), new(0.1f, 0.2f, 0.42f), new(0.5f, 0.46f, 0.38f), new(0.4f, 0.08f, 0.06f), new(0.12f, 0.28f, 0.12f), new(0.6f, 0.6f, 0.6f) };
        Splat(l, 2600, 5, 0.006f, 0.032f, 0.75f, (k, z) => pal[(int)(Rnd(k, 8, 2) * pal.Length)] * (0.4f + 0.6f * z));
        return l;
    }
}
