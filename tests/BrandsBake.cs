using System;
using System.Collections.Generic;
using Godot;

namespace CityGame;

/// <summary>
/// Developer tool: draws the logo atlas of all brands (assets/buildings/bld_brands.res). Run again after any change to Brands.cs:
/// cg.ps1 run -Scene res://tests/BrandsBake.tscn [-GameArgs --out,folder] (needs a window). RGB is the day look, alpha says how much each part shines at night.
/// </summary>
public partial class BrandsBake : Node
{
    const int Page = 2048, Words = 64, IconCols = 21; // pages are drawn at twice the final size
    SubViewport _vp; LogoSheet _sheet; int _step = -1, _wait; byte[] _col; readonly byte[] _atlas = new byte[Brands.AtlasW * Brands.AtlasH * 4];
    static int Pages => (Brands.All.Length + Words - 1) / Words;

    public override void _Ready()
    {
        _vp = new SubViewport { Size = new Vector2I(Page, Page), TransparentBg = false, RenderTargetUpdateMode = SubViewport.UpdateMode.Always, Msaa2D = Viewport.Msaa.Msaa4X }; AddChild(_vp);
        _vp.AddChild(_sheet = new LogoSheet { Size = new Vector2(Page, Page) }); GD.Print($"{Brands.All.Length} brands, {Pages} pages of words");
    }

    public override void _Process(double delta)
    {
        if (_step >= 0 && ++_wait < 4) return; _wait = 0;
        if (_step >= 0)
        {
            var img = _vp.GetTexture().GetImage(); img.Convert(Image.Format.Rgba8); img.ShrinkX2(); var d = img.GetData(); if (_step % 2 == 0) _col = d; else Copy(_step / 2, _col, d);
        }
        if (++_step >= (Pages + 1) * 2) { SetProcess(false); Finish(); return; }
        _sheet.Page = _step / 2 < Pages ? _step / 2 : -1; _sheet.Mask = _step % 2 == 1; _sheet.QueueRedraw();
    }

    void Copy(int page, byte[] col, byte[] mask)
    {
        const int half = Page / 2; bool icons = page == Pages; int n = icons ? Brands.All.Length : Words, s = Brands.IconSize;
        for (int i = 0; i < n; i++)
        {
            int id = icons ? i : page * Words + i; if (id >= Brands.All.Length) break; int w = icons ? s : Brands.CellW, h = icons ? s : Brands.CellH;
            int sx = icons ? i % IconCols * s : i % 4 * w, sy = icons ? i / IconCols * s : i / 4 * h, dx = icons ? id % Brands.IconCols * s : id % Brands.Cols * w, dy = icons ? Brands.IconTop + id / Brands.IconCols * s : id / Brands.Cols * h;
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { int a = ((sy + y) * half + sx + x) * 4, b = ((dy + y) * Brands.AtlasW + dx + x) * 4; _atlas[b] = col[a]; _atlas[b + 1] = col[a + 1]; _atlas[b + 2] = col[a + 2]; _atlas[b + 3] = mask[a]; }
        }
    }

    void Finish()
    {
        var img = Image.CreateFromData(Brands.AtlasW, Brands.AtlasH, false, Image.Format.Rgba8, _atlas); string dir = ShotRig.Arg("out");
        if (dir != "") { System.IO.Directory.CreateDirectory(dir); for (int k = 0; k < 4; k++) { var p = img.GetRegion(new Rect2I(0, k * 1024, 2048, 1024)); var m = (Image)p.Duplicate(); p.Convert(Image.Format.Rgb8); p.SavePng(System.IO.Path.Combine(dir, $"atlas{k}.png")); var a = m.GetData(); for (int i = 0; i < a.Length; i += 4) { a[i] = a[i + 1] = a[i + 2] = a[i + 3]; a[i + 3] = 255; } m = Image.CreateFromData(2048, 1024, false, Image.Format.Rgba8, a); m.SavePng(System.IO.Path.Combine(dir, $"glow{k}.png")); } }
        ulong t = Time.GetTicksMsec(); img.GenerateMipmaps(); var e = img.Compress(Image.CompressMode.Bptc, Image.CompressSource.Srgb); GD.Print($"compress: {e} {img.GetFormat()} {img.GetDataSize() / 1048576f:0.0} MB in {(Time.GetTicksMsec() - t) / 1000f:0.0} s");
        GD.Print("save: ", ResourceSaver.Save(ImageTexture.CreateFromImage(img), "res://assets/buildings/bld_brands.res", ResourceSaver.SaverFlags.Compress)); GetTree().Quit();
    }
}

/// <summary>Draws one page of signs, or all square logos when Page is -1.</summary>
public partial class LogoSheet : Control
{
    public int Page; public bool Mask;
    Color _f, _a, _b; Vector2 _o; float _r; static readonly Dictionary<char, Font> Fonts = new();

    // ------------------------------------------------------------ page

    public override void _Draw()
    {
        DrawRect(new Rect2(0, 0, 2048, 2048), Colors.Black);
        if (Page < 0) { for (int i = 0; i < Brands.All.Length; i++) Icon(Brands.All[i], new Vector2(i % 21 * 96, i / 21 * 96)); return; }
        for (int i = 0; i < 64 && Page * 64 + i < Brands.All.Length; i++) Cell(Brands.All[Page * 64 + i], new Vector2(i % 4 * 512, i / 4 * 128));
    }

    static Color Hex(uint v) => new((v << 8) | 255);
    /// <summary>Dark letters on a light board mean a lit box; light letters shine by themselves.</summary>
    void Begin(in Brand b)
    {
        _f = Hex(b.Ink); _a = Hex(b.Accent); _b = Hex(b.Board); if (!Mask) return; bool box = _f.Luminance < _b.Luminance || b.Tier == 1 && b.Id % 3 == 0;
        float lit = box ? b.Tier == 3 ? 0.22f : 0.42f : 0; _f = Colors.White; _a = new Color(0.9f, 0.9f, 0.9f); _b = new Color(lit, lit, lit);
    }

    void Icon(in Brand b, Vector2 at)
    {
        Begin(b); DrawRect(new Rect2(at, new Vector2(96, 96)), _b); var c = at + new Vector2(48, 48); var s = b.Symbol;
        if (b.Tier == 3 && b.Id % 2 == 0) DrawArc(c, 42, 0, MathF.Tau, 48, _a, 3, true); else if (b.Tier < 3 && b.Id % 3 == 0) { DrawCircle(c, 43, _f); (_f, _b) = (_b, _f); if (Mask) _b = new Color(0.5f, 0.5f, 0.5f); }
        if (s is Sym.None or Sym.Mono) Letter(b, c, 62); else Put(s, c, b.Tier == 3 ? 27 : 33);
    }

    void Letter(in Brand b, Vector2 c, int size)
    {
        string t = b.Name.StartsWith("The ") ? b.Name.Substring(4, 1) : b.Name.Substring(0, 1); if (b.Name.Contains('&')) { t += b.Name[b.Name.IndexOf('&') + 2]; size = size * 3 / 4; } var f = FontOf(b.Font); float w = f.GetStringSize(t, HorizontalAlignment.Left, -1, size).X;
        DrawString(f, c + new Vector2(-w / 2, Cap(f, size) / 2), t, HorizontalAlignment.Left, -1, size, _f);
    }

    // ------------------------------------------------------------ one sign

    static readonly HashSet<char> Upper = new("ILTKE1234589");
    static Font FontOf(char c)
    {
        if (Fonts.TryGetValue(c, out var f)) return f;
        (string name, int weight, int gap, bool italic) = c switch
        {
            'I' => ("Impact", 400, 1, false), 'S' => ("Segoe UI", 900, 0, false), 'C' => ("Comic Sans MS", 700, 0, false), 'B' => ("Bauhaus 93", 400, 0, false), 'M' => ("Magneto", 700, 0, false), 'R' => ("Ravie", 400, 0, false), 'N' => ("Snap ITC", 400, 0, false), 'T' => ("Stencil", 400, 1, false),
            'P' => ("Playbill", 400, 2, false), 'L' => ("Gill Sans Ultra Bold Condensed", 400, 1, false), 'K' => ("Rockwell", 800, 0, false), 'J' => ("Jokerman", 400, 0, false), 'E' => ("Eras ITC", 700, 0, false), 'X' => ("Brush Script MT", 400, 0, true),
            'g' => ("Georgia", 700, 0, false), 't' => ("Trebuchet MS", 700, 0, false), 'c' => ("Candara", 700, 0, false), 'r' => ("Rockwell", 700, 0, false), 'p' => ("Segoe Print", 700, 0, false), 's' => ("Segoe Script", 700, 0, false), 'h' => ("Bahnschrift", 600, 0, false), 'o' => ("Century Gothic", 700, 0, false),
            'k' => ("Poor Richard", 400, 1, false), 'a' => ("Palatino Linotype", 700, 0, false), 'm' => ("Matura MT Script Capitals", 400, 0, false),
            '1' => ("Century Gothic", 400, 9, false), '2' => ("Palatino Linotype", 400, 6, false), '3' => ("Felix Titling", 400, 5, false), '4' => ("Copperplate Gothic", 300, 3, false), '5' => ("Georgia", 400, 7, false), '6' => ("Gabriola", 400, 1, false), '7' => ("Palatino Linotype", 400, 0, true), '8' => ("Segoe UI", 400, 7, false), '9' => ("Constantia", 400, 6, false),
            'w' => ("Segoe UI", 600, 6, false),
            _ => ("Vivaldi", 400, 1, true)
        };
        var sf = new SystemFont { FontNames = new[] { name }, FontWeight = weight, FontItalic = italic, GenerateMipmaps = false, SubpixelPositioning = TextServer.SubpixelPositioning.Disabled, Hinting = TextServer.Hinting.None };
        return Fonts[c] = gap == 0 ? sf : new FontVariation { BaseFont = sf, SpacingGlyph = gap };
    }
    static float Cap(Font f, int size) => f.GetAscent(size) * 0.72f;

    static string Tag(BrandKind k) => k switch
    {
        BrandKind.Cafe => "coffee", BrandKind.Bakery => "bakery", BrandKind.Burgers => "burgers", BrandKind.Noodles => "noodles", BrandKind.Tacos => "taqueria", BrandKind.Pizza => "pizza", BrandKind.Shoes => "shoes", BrandKind.Fashion => "clothing", BrandKind.Jewelry => "fine jewelry", BrandKind.Florist => "flowers", BrandKind.Barber => "hair", BrandKind.Gallery => "art", BrandKind.Books => "books",
        BrandKind.Records => "records", BrandKind.Toys => "toys", BrandKind.Pets => "pet shop", BrandKind.Bikes => "bicycles", BrandKind.Electronics => "electronics", BrandKind.Phones => "phones", BrandKind.Hardware => "hardware", BrandKind.Laundry => "laundry", BrandKind.Convenience => "corner store", BrandKind.Industry => "works", BrandKind.Logistics => "freight", BrandKind.Design => "design", BrandKind.AutoRepair => "auto repair", BrandKind.Clinic => "health",
        BrandKind.Pharmacy => "pharmacy", BrandKind.Optician => "eyewear", BrandKind.Grill => "kitchen", BrandKind.FineDining => "restaurant", BrandKind.Bar => "bar", BrandKind.Taproom => "taproom", BrandKind.FoodHall => "food hall", BrandKind.Grocery => "market", BrandKind.Fuel => "fuel", BrandKind.Bank => "bank", BrandKind.Gym => "fitness", BrandKind.Cinema => "cinema", BrandKind.Bowling => "bowling", BrandKind.Furniture => "furniture", BrandKind.Tires => "tires", BrandKind.CarWash => "car wash",
        BrandKind.CarDealer => "motors", BrandKind.Hotel => "hotel", BrandKind.Motel => "motel", BrandKind.Storage => "storage", BrandKind.Department => "department store", BrandKind.Law => "attorneys", BrandKind.Insurance => "insurance", BrandKind.Software => "software", BrandKind.Architects => "architects", _ => "bioscience"
    };

    int Fit(Font f, string t, float w, int max) { while (max > 12 && f.GetStringSize(t, HorizontalAlignment.Left, -1, max).X > w) max -= 1; return max; }
    /// <summary>Centered text. Shadow draws a loud second colour behind it.</summary>
    void Text(Font f, string t, Vector2 c, int size, Color col, bool shadow = false)
    {
        float w = f.GetStringSize(t, HorizontalAlignment.Left, -1, size).X; var at = c + new Vector2(-w / 2, Cap(f, size) / 2);
        if (shadow) { var sc = Mask ? new Color(0.45f, 0.45f, 0.45f) : _a; for (int i = 1; i <= 5; i++) DrawString(f, at + new Vector2(i, i), t, HorizontalAlignment.Left, -1, size, sc); }
        DrawString(f, at, t, HorizontalAlignment.Left, -1, size, col);
    }

    void Cell(in Brand b, Vector2 at)
    {
        Begin(b); DrawRect(new Rect2(at, new Vector2(512, 128)), _b); var f = FontOf(b.Font); string name = Upper.Contains(b.Font) ? b.Name.ToUpperInvariant() : b.Name, tag = Tag(b.Kind); bool loud = b.Tier == 1; int lay = b.Layout; float my = at.Y + 64; const float pad = 16;
        if (b.Tier == 3) tag = tag.ToUpperInvariant(); var small = b.Tier == 3 ? FontOf('w') : b.Tier == 2 ? FontOf('o') : FontOf('S'); bool sym = b.Symbol is not (Sym.None or Sym.Mono); float sr = loud ? 50 : b.Tier == 2 ? 44 : 34, left = at.X + pad, right = at.X + 512 - pad;
        if (lay == 8) { DrawRect(new Rect2(at + new Vector2(9, 9), new Vector2(494, 110)), _a, false, 3); left += 12; right -= 12; }
        if (loud && b.Id % 4 == 1 && lay != 6) { DrawRect(new Rect2(at + new Vector2(0, 0), new Vector2(512, 9)), _a); DrawRect(new Rect2(at + new Vector2(0, 119), new Vector2(512, 9)), _a); }
        bool symLeft = sym && lay is 0 or 3 or 6 or 9, symRight = sym && lay == 2; if (!sym && b.Symbol == Sym.Mono) { symLeft = true; }
        if (symLeft && b.Tier < 3 && lay is 0 or 3 && b.Id % 3 == 1)
        {
            // logo on a field of the lettering colour
            DrawRect(new Rect2(at, new Vector2(124, 128)), _f); var keep = (_f, _b, _a); (_f, _b) = (_b, _f); if (Mask) { _b = new Color(0.52f, 0.52f, 0.52f); _f = _a = Colors.White; DrawRect(new Rect2(at, new Vector2(124, 128)), _b); }
            if (sym) Put(b.Symbol, new Vector2(at.X + 62, my), sr * 0.95f); else Letter(b, new Vector2(at.X + 62, my), 84); (_f, _b, _a) = keep; left = at.X + 136;
        }
        else if (symLeft)
        {
            var keep = (_f, _a, _b); if (lay == 9) { Burst(new Vector2(left + 50, my), 62, _a); bool dark = Hex(b.Accent).Luminance < 0.45f; var ink = Hex(dark == (Hex(b.Ink).Luminance > Hex(b.Board).Luminance) ? b.Ink : b.Board); (_f, _a, _b) = Mask ? (new Color(0.3f, 0.3f, 0.3f), new Color(0.6f, 0.6f, 0.6f), _a) : (ink, ink.Lerp(_a, 0.45f), _a); }
            if (sym) Put(b.Symbol, new Vector2(left + sr, my), lay == 9 ? sr * 0.78f : sr); else Letter(b, new Vector2(left + sr, my), 84); (_f, _a, _b) = keep; left += sr * 2 + (loud ? 18 : 22);
        }
        if (symRight) { Put(b.Symbol, new Vector2(right - sr, my), sr); right -= sr * 2 + 16; }
        if (b.Font is 'M' or 'X' or 'v') { left += 4; right -= 10; } float mx = (left + right) / 2, w = right - left; bool shadow = loud && lay == 9 && _a != _f && b.Id % 2 == 0;
        int max = loud ? 84 : b.Tier == 2 ? 76 : 60; if (b.Font == '6' || b.Font == 'v' || b.Font == 'P') max += 26;
        // long names break in two lines
        int one = Fit(f, name, w, max); string l1 = name, l2 = null; if (lay == 6 || one < (loud ? 50 : 40) && name.Contains(' ')) { (l1, l2) = Split(name); int two = Math.Min(Fit(f, l1, w, 56), Fit(f, l2, w, 56)); if (lay != 6 && two <= one + 2) l2 = null; else one = two; if (l2 == null) l1 = name; }
        if (l2 != null) { float gap = Cap(f, one) * 0.5f + 7; float k = b.Font is '6' or 'v' or 's' ? 1.25f : 1; Text(f, l1, new(mx, my - gap * k), one, _f, shadow); Text(f, l2, new(mx, my + gap * k), one, _f, shadow); return; }
        if (lay is 3 or 4 && !(name.ToLowerInvariant().Contains(tag.ToLowerInvariant())))
        {
            float cap = Cap(f, one), ts = b.Tier == 3 ? 21 : 27; int tz = (int)ts; float dy = ts * 0.5f + 2; Text(f, l1, new(mx, my - dy), one, _f); float ty = my - dy + cap / 2 + ts * 0.5f + 11; float tw = small.GetStringSize(tag, HorizontalAlignment.Left, -1, tz).X; Text(small, tag, new(mx, ty), tz, _a.Luminance == _b.Luminance ? _f : _a);
            if (lay == 4 && w - tw > 60) { float a = tw / 2 + 16, e = MathF.Min(w / 2, f.GetStringSize(l1, HorizontalAlignment.Left, -1, one).X / 2); if (e > a + 8) { DrawLine(new(mx - e, ty), new(mx - a, ty), _a, 2.5f); DrawLine(new(mx + a, ty), new(mx + e, ty), _a, 2.5f); } }
            return;
        }
        if (lay == 5 && sym) // the picture stands between two words
        {
            var (a, c) = Split(name); int z = Math.Min(Fit(f, a, w / 2 - sr - 10, max), Fit(f, c, w / 2 - sr - 10, max)); float wa = f.GetStringSize(a, HorizontalAlignment.Left, -1, z).X, wc = f.GetStringSize(c, HorizontalAlignment.Left, -1, z).X, tot = wa + wc + sr * 2 + 28, x = mx - tot / 2; Text(f, a, new(x + wa / 2, my), z, _f); Put(b.Symbol, new(x + wa + 14 + sr, my), sr); Text(f, c, new(x + tot - wc / 2, my), z, _f); return;
        }
        Text(f, l1, new(mx, my), one, _f, shadow);
    }

    static (string, string) Split(string n)
    {
        int best = -1; float bd = 99; for (int i = 1; i < n.Length - 1; i++) if (n[i] == ' ') { float d = MathF.Abs(i - n.Length / 2f) + (n[i - 1] == '&' ? 1.5f : 0); if (d < bd) { bd = d; best = i; } } return best < 0 ? (n, "") : (n.Substring(0, best), n.Substring(best + 1));
    }

    // ------------------------------------------------------------ drawing in symbol units: -1 to 1, y down

    void Put(Sym s, Vector2 c, float r) { _o = c; _r = r; Symbol(s); }
    Vector2 V(float x, float y) => _o + new Vector2(x, y) * _r;
    void F(Color c, params float[] p) { var v = new Vector2[p.Length / 2]; for (int i = 0; i < v.Length; i++) v[i] = V(p[i * 2], p[i * 2 + 1]); DrawColoredPolygon(v, c); }
    void C(Color c, float x, float y, float r) => DrawCircle(V(x, y), r * _r, c);
    void E(Color c, float x, float y, float rx, float ry, float rot = 0) { var v = new Vector2[28]; float q = Mathf.DegToRad(rot), cs = MathF.Cos(q), sn = MathF.Sin(q); for (int i = 0; i < 28; i++) { float a = MathF.Tau * i / 28, px = MathF.Cos(a) * rx, py = MathF.Sin(a) * ry; v[i] = V(x + px * cs - py * sn, y + px * sn + py * cs); } DrawColoredPolygon(v, c); }
    /// <summary>Round-ended stroke through points.</summary>
    void L(Color c, float w, params float[] p) { for (int i = 0; i < p.Length; i += 2) { C(c, p[i], p[i + 1], w / 2); if (i > 0) DrawLine(V(p[i - 2], p[i - 1]), V(p[i], p[i + 1]), c, w * _r); } }
    /// <summary>Arc in degrees, 0 to the right, clockwise.</summary>
    void A(Color c, float x, float y, float r, float a0, float a1, float w) => DrawArc(V(x, y), r * _r, Mathf.DegToRad(a0), Mathf.DegToRad(a1), 40, c, w * _r);
    void R(Color c, float x0, float y0, float x1, float y1, float rad = 0)
    {
        if (rad <= 0) { DrawRect(new Rect2(V(x0, y0), new Vector2(x1 - x0, y1 - y0) * _r), c); return; } var v = new List<Vector2>(); (float x, float y, float a)[] k = { (x1 - rad, y0 + rad, -90), (x1 - rad, y1 - rad, 0), (x0 + rad, y1 - rad, 90), (x0 + rad, y0 + rad, 180) };
        foreach (var (x, y, a) in k) for (int i = 0; i <= 6; i++) { float q = Mathf.DegToRad(a + i * 15); v.Add(V(x + MathF.Cos(q) * rad, y + MathF.Sin(q) * rad)); } DrawColoredPolygon(v.ToArray(), c);
    }
    /// <summary>Half disc. up: dome, otherwise bowl.</summary>
    void H(Color c, float x, float y, float rx, float ry, bool up) { var v = new Vector2[17]; for (int i = 0; i < 17; i++) { float a = MathF.PI * i / 16; v[i] = V(x + MathF.Cos(a) * rx, y + MathF.Sin(a) * ry * (up ? -1 : 1)); } DrawColoredPolygon(v, c); }
    void Poly(Color c, float x, float y, float r, int n, float rot = 0, float inner = 0)
    {
        int m = inner > 0 ? n * 2 : n; var v = new Vector2[m]; for (int i = 0; i < m; i++) { float a = Mathf.DegToRad(rot - 90) + MathF.Tau * i / m, q = inner > 0 && i % 2 == 1 ? inner : r; v[i] = V(x + MathF.Cos(a) * q, y + MathF.Sin(a) * q); } DrawColoredPolygon(v, c);
    }
    void Burst(Vector2 c, float r, Color col) { _o = c; _r = r; Poly(col, 0, 0, 1, 14, 6, 0.8f); }

    void Symbol(Sym s)
    {
        Color f = _f, a = _a, b = _b;
        switch (s)
        {
            case Sym.Cup: R(f, -0.72f, -0.2f, 0.42f, 0.72f, 0.24f); A(f, 0.42f, 0.18f, 0.32f, -90, 90, 0.17f); L(f, 0.12f, -0.85f, 0.88f, 0.6f, 0.88f); for (int i = 0; i < 2; i++) { float x = -0.38f + i * 0.42f; L(a, 0.12f, x, -0.38f, x + 0.12f, -0.55f, x - 0.02f, -0.72f, x + 0.1f, -0.9f); } break;
            case Sym.Kettle: E(f, -0.05f, 0.3f, 0.66f, 0.52f); F(f, 0.4f, 0.1f, 0.92f, -0.38f, 1f, -0.18f, 0.55f, 0.52f); A(f, -0.05f, -0.12f, 0.56f, 190, 350, 0.13f); C(a, -0.05f, -0.32f, 0.13f); R(f, -0.6f, 0.7f, 0.5f, 0.84f); break;
            case Sym.Donut: C(f, 0, 0, 0.9f); C(a, 0, -0.02f, 0.76f); C(b, 0, 0, 0.27f); for (int i = 0; i < 9; i++) { float q = i * 0.7f, x = MathF.Cos(q) * 0.52f, y = MathF.Sin(q) * 0.52f; L(i % 2 == 0 ? f : b, 0.09f, x - 0.06f, y - 0.05f, x + 0.06f, y + 0.05f); } break;
            case Sym.Bread: R(f, -0.85f, -0.05f, 0.85f, 0.62f, 0.2f); C(f, -0.48f, -0.1f, 0.4f); C(f, 0, -0.16f, 0.44f); C(f, 0.48f, -0.1f, 0.4f); for (int i = -1; i <= 1; i++) L(b, 0.1f, i * 0.45f - 0.1f, 0.12f, i * 0.45f + 0.1f, -0.25f); break;
            case Sym.Wheat: L(f, 0.09f, 0, 0.95f, 0, -0.5f); E(f, 0, -0.74f, 0.13f, 0.25f); for (int i = 0; i < 3; i++) for (int k = -1; k <= 1; k += 2) E(i == 1 ? a : f, k * 0.27f, -0.4f + i * 0.36f, 0.12f, 0.27f, k * 38); break;
            case Sym.Burger: H(f, 0, -0.08f, 0.86f, 0.74f, true); R(a, -0.92f, -0.02f, 0.92f, 0.15f, 0.07f); R(f, -0.84f, 0.22f, 0.84f, 0.42f, 0.09f); R(f, -0.84f, 0.5f, 0.84f, 0.84f, 0.16f); for (int i = 0; i < 4; i++) E(b, -0.42f + i * 0.28f, -0.4f - (i % 2) * 0.16f, 0.07f, 0.045f); break;
            case Sym.Bowl: H(f, 0, 0.05f, 0.88f, 0.72f, false); R(f, -0.35f, 0.7f, 0.35f, 0.88f); for (int i = 0; i < 4; i++) A(a, -0.48f + i * 0.32f, 0.0f, 0.2f, 180, 360, 0.09f); L(f, 0.08f, 0.1f, -0.15f, 0.78f, -0.95f); L(f, 0.08f, 0.32f, -0.12f, 0.96f, -0.8f); break;
            case Sym.Taco: H(a, 0.05f, 0.3f, 0.88f, 1.0f, true); for (int i = 0; i < 6; i++) { float q = MathF.PI * (i + 0.5f) / 6; C(a, 0.02f - MathF.Cos(q) * 0.82f, 0.28f - MathF.Sin(q) * 0.86f, 0.15f); } H(f, -0.06f, 0.52f, 0.86f, 1.02f, true); for (int i = 0; i < 4; i++) C(b, -0.45f + i * 0.26f, 0.25f - (i % 2) * 0.3f, 0.06f); break;
            case Sym.Chili: { var p = new List<float>(); for (int i = 0; i <= 10; i++) { float q = i / 10f; p.Add(-0.55f + q * 1.45f); p.Add(-0.3f + MathF.Sin(q * 2.2f) * 0.85f - q * 0.1f); } for (int i = 0; i < 10; i++) L(f, 0.62f * (1 - i / 10.5f), p[i * 2], p[i * 2 + 1], p[i * 2 + 2], p[i * 2 + 3]); L(a, 0.16f, -0.6f, -0.52f, -0.75f, -0.9f); E(a, -0.58f, -0.52f, 0.32f, 0.12f); break; }
            case Sym.Pizza: F(f, -0.72f, -0.5f, 0.72f, -0.5f, 0, 0.95f); R(a, -0.85f, -0.82f, 0.85f, -0.46f, 0.17f); C(b, -0.25f, -0.18f, 0.15f); C(b, 0.26f, -0.1f, 0.13f); C(b, 0, 0.32f, 0.13f); break;
            case Sym.Fork: L(f, 0.13f, -0.4f, 0.92f, -0.4f, -0.1f); for (int i = -1; i <= 1; i++) L(f, 0.09f, -0.4f + i * 0.17f, -0.92f, -0.4f + i * 0.17f, -0.4f); A(f, -0.4f, -0.4f, 0.17f, 0, 180, 0.11f); L(a, 0.13f, 0.4f, 0.92f, 0.4f, 0.1f); F(a, 0.33f, 0.12f, 0.33f, -0.95f, 0.55f, -0.75f, 0.62f, -0.3f, 0.58f, 0.12f); break;
            case Sym.Pan: L(f, 0.19f, 0.2f, -0.32f, 0.9f, -0.85f); C(f, -0.2f, 0.2f, 0.68f); C(b, -0.2f, 0.2f, 0.54f); E(f, -0.25f, 0.22f, 0.36f, 0.3f); C(a, -0.2f, 0.2f, 0.15f); break;
            case Sym.Egg: E(f, 0, 0.1f, 0.62f, 0.8f); C(a, 0, 0.25f, 0.28f); break;
            case Sym.Glass: H(f, 0, -0.4f, 0.55f, 0.75f, false); F(f, -0.55f, -0.4f, -0.45f, -0.92f, 0.45f, -0.92f, 0.55f, -0.4f); H(a, 0, -0.42f, 0.42f, 0.6f, false); L(f, 0.1f, 0, 0.2f, 0, 0.85f); L(f, 0.12f, -0.38f, 0.88f, 0.38f, 0.88f); break;
            case Sym.Beer: R(a, -0.62f, -0.45f, 0.35f, 0.9f, 0.1f); A(a, 0.38f, 0.2f, 0.34f, -90, 90, 0.17f); for (int i = 0; i < 3; i++) R(b, -0.42f + i * 0.27f, -0.12f, -0.33f + i * 0.27f, 0.62f, 0.04f); C(f, -0.5f, -0.5f, 0.27f); C(f, -0.12f, -0.62f, 0.32f); C(f, 0.25f, -0.5f, 0.25f); R(f, -0.7f, -0.5f, 0.45f, -0.26f, 0.11f); break;
            case Sym.Barrel: F(f, -0.5f, -0.85f, 0.5f, -0.85f, 0.68f, -0.35f, 0.72f, 0, 0.68f, 0.35f, 0.5f, 0.85f, -0.5f, 0.85f, -0.68f, 0.35f, -0.72f, 0, -0.68f, -0.35f); R(b, -0.66f, -0.5f, 0.66f, -0.4f); R(b, -0.66f, 0.4f, 0.66f, 0.5f); C(a, 0, 0, 0.2f); break;
            case Sym.Basket: F(f, -0.9f, -0.15f, 0.9f, -0.15f, 0.62f, 0.82f, -0.62f, 0.82f); A(f, 0, -0.15f, 0.55f, 180, 360, 0.13f); for (int i = -1; i <= 1; i++) L(b, 0.09f, i * 0.4f, 0.08f, i * 0.33f, 0.6f); R(a, -0.95f, -0.25f, 0.95f, -0.06f, 0.08f); break;
            case Sym.Carrot: F(f, -0.45f, -0.3f, -0.2f, -0.45f, 0.2f, -0.45f, 0.45f, -0.3f, 0.32f, 0.2f, 0, 0.98f, -0.32f, 0.2f); for (int i = -1; i <= 1; i++) E(a, i * 0.26f, -0.68f, 0.13f, 0.32f, i * 32); L(b, 0.07f, -0.3f, 0, 0, 0.02f); L(b, 0.07f, 0.28f, 0.25f, 0.05f, 0.27f); break;
            case Sym.Apple: C(f, -0.3f, 0.15f, 0.5f); C(f, 0.3f, 0.15f, 0.5f); E(f, 0, 0.45f, 0.5f, 0.45f); L(f, 0.1f, 0, -0.2f, 0.08f, -0.72f); E(a, 0.36f, -0.66f, 0.3f, 0.14f, -25); break;
            case Sym.Leaf: { var v = new float[40]; for (int i = 0; i < 20; i++) { float q = i <= 10 ? i / 10f : (20 - i) / 10f, h = MathF.Sin(q * MathF.PI) * 0.46f * (i <= 10 ? 1 : -1); float x = -0.75f + q * 1.5f; v[i * 2] = (x + h) * 0.72f + 0.02f; v[i * 2 + 1] = (-x + h) * 0.72f; } F(f, v); L(b, 0.08f, -0.42f, 0.42f, 0.35f, -0.35f); L(f, 0.11f, -0.78f, 0.82f, -0.42f, 0.44f); L(b, 0.06f, -0.08f, 0.08f, -0.08f, -0.24f); L(b, 0.06f, 0, 0, 0.3f, 0.02f); break; }
            case Sym.Flower: for (int i = 0; i < 6; i++) { float q = MathF.Tau * i / 6; E(f, MathF.Sin(q) * 0.55f, -MathF.Cos(q) * 0.55f, 0.27f, 0.4f, i * 60); } C(a, 0, 0, 0.27f); break;
            case Sym.Tulip: F(f, -0.5f, -0.85f, -0.22f, -0.5f, 0, -0.95f, 0.22f, -0.5f, 0.5f, -0.85f, 0.48f, -0.15f, 0.2f, 0.12f, -0.2f, 0.12f, -0.48f, -0.15f); L(a, 0.1f, 0, 0.1f, 0, 0.95f); E(a, 0.32f, 0.5f, 0.12f, 0.38f, 38); E(a, -0.32f, 0.6f, 0.12f, 0.33f, -38); break;
            case Sym.Acorn: E(f, 0, 0.25f, 0.5f, 0.62f); F(f, -0.1f, 0.8f, 0.1f, 0.8f, 0, 1); H(a, 0, 0, 0.66f, 0.55f, true); R(a, -0.68f, -0.06f, 0.68f, 0.1f, 0.07f); L(a, 0.12f, 0, -0.5f, 0.1f, -0.85f); break;
            case Sym.Pine: for (int i = 0; i < 3; i++) { float y = -0.95f + i * 0.45f, w = 0.42f + i * 0.17f; F(f, 0, y, w, y + 0.72f, -w, y + 0.72f); } R(a, -0.1f, 0.67f, 0.1f, 0.98f); break;
            case Sym.Palm: L(a, 0.15f, -0.15f, 0.95f, 0, 0.3f, 0.12f, -0.25f); for (int i = 0; i < 5; i++) { float q = Mathf.DegToRad(-195 + i * 52); float dx = MathF.Cos(q), dy = MathF.Sin(q); E(f, 0.12f + dx * 0.42f, -0.35f + dy * 0.36f + 0.05f, 0.46f, 0.14f, Mathf.RadToDeg(q) + (dx > 0 ? 12 : -12)); } break;
            case Sym.Cactus: L(f, 0.4f, 0, 0.72f, 0, -0.65f); L(f, 0.24f, 0, 0.25f, -0.55f, 0.25f, -0.55f, -0.2f); L(f, 0.24f, 0, 0.02f, 0.55f, 0.02f, 0.55f, -0.45f); L(a, 0.1f, -0.8f, 0.94f, 0.8f, 0.94f); C(a, 0, -0.9f, 0.12f); break;
            case Sym.Mushroom: H(f, 0, 0.1f, 0.85f, 0.95f, true); R(a, -0.25f, 0.1f, 0.25f, 0.85f, 0.14f); C(b, -0.35f, -0.25f, 0.15f); C(b, 0.28f, -0.4f, 0.17f); break;
            case Sym.Sun: C(f, 0, 0, 0.48f); for (int i = 0; i < 12; i++) { float q = MathF.Tau * i / 12, x = MathF.Cos(q), y = MathF.Sin(q); L(i % 2 == 0 ? f : a, 0.1f, x * 0.66f, y * 0.66f, x * (i % 2 == 0 ? 0.94f : 0.82f), y * (i % 2 == 0 ? 0.94f : 0.82f)); } break;
            case Sym.Moon: { var v = new float[60]; for (int i = 0; i < 30; i++) { float x, y; if (i < 16) { float q = Mathf.DegToRad(55 + i * 250f / 15); x = MathF.Cos(q) * 0.88f; y = MathF.Sin(q) * 0.88f; } else { float q = Mathf.DegToRad(-62 - (i - 16) * 0.0f); float t = (i - 15) / 15f, a0 = -86, a1 = -274; q = Mathf.DegToRad(a0 + (a1 - a0) * t); x = 0.5f + MathF.Cos(q) * 0.72f; y = MathF.Sin(q) * 0.72f; } v[i * 2] = x; v[i * 2 + 1] = y; } F(f, v); Poly(a, 0.48f, -0.1f, 0.3f, 5, 0, 0.13f); break; }
            case Sym.Star: Poly(f, 0, 0.05f, 0.98f, 5, 0, 0.42f); break;
            case Sym.Comet: Poly(f, 0.42f, 0.32f, 0.58f, 5, 12, 0.25f); L(a, 0.12f, 0.1f, -0.2f, -0.75f, -0.85f); L(f, 0.12f, -0.12f, 0.08f, -0.95f, -0.45f); L(a, 0.12f, -0.12f, 0.42f, -0.8f, 0.08f); break;
            case Sym.Flame: F(f, 0.05f, -0.98f, 0.28f, -0.5f, 0.6f, -0.12f, 0.66f, 0.35f, 0.42f, 0.8f, 0, 0.95f, -0.42f, 0.8f, -0.66f, 0.35f, -0.55f, -0.1f, -0.32f, -0.3f, -0.18f, 0, -0.08f, -0.5f); F(a, 0.02f, -0.05f, 0.3f, 0.35f, 0.24f, 0.7f, 0, 0.84f, -0.24f, 0.7f, -0.28f, 0.4f); break;
            case Sym.Drop: { C(f, 0, 0.32f, 0.6f); F(f, 0, -0.95f, 0.55f, 0.08f, -0.55f, 0.08f); A(a, 0, 0.32f, 0.38f, 20, 95, 0.12f); break; }
            case Sym.Bolt: F(f, 0.22f, -0.98f, -0.6f, 0.16f, -0.08f, 0.16f, -0.24f, 0.98f, 0.62f, -0.22f, 0.1f, -0.22f); break;
            case Sym.Wave: for (int k = 0; k < 3; k++) { var p = new float[26]; for (int i = 0; i < 13; i++) { p[i * 2] = -0.9f + i * 0.15f; p[i * 2 + 1] = -0.5f + k * 0.5f + MathF.Sin(i * MathF.PI / 3) * 0.18f; } L(k == 1 ? a : f, 0.18f, p); } break;
            case Sym.Mountain: F(a, 0.25f, 0.7f, 0.55f, -0.15f, 0.98f, 0.7f); F(f, -0.98f, 0.7f, -0.15f, -0.8f, 0.68f, 0.7f); F(b, -0.4f, -0.35f, -0.15f, -0.62f, 0.1f, -0.35f, 0, -0.22f, -0.12f, -0.34f, -0.26f, -0.2f); break;
            case Sym.Anchor: A(f, 0, -0.72f, 0.18f, 0, 360, 0.12f); L(f, 0.15f, 0, -0.52f, 0, 0.8f); L(f, 0.14f, -0.38f, -0.3f, 0.38f, -0.3f); A(f, 0, 0.12f, 0.7f, 15, 165, 0.16f); F(f, 0.95f, 0.12f, 0.62f, 0.05f, 0.5f, 0.5f); F(f, -0.95f, 0.12f, -0.62f, 0.05f, -0.5f, 0.5f); break;
            case Sym.Bird: F(f, -0.45f, 0.1f, -1f, 0.42f, -0.92f, 0.62f, -0.2f, 0.5f); E(f, -0.05f, 0.12f, 0.6f, 0.42f, -18); C(f, 0.48f, -0.36f, 0.3f); F(a, 0.7f, -0.5f, 1.02f, -0.32f, 0.72f, -0.18f); C(b, 0.54f, -0.42f, 0.07f); E(a, -0.15f, 0.1f, 0.4f, 0.2f, -12); L(f, 0.07f, -0.05f, 0.5f, -0.05f, 0.92f, 0.08f, 0.92f); L(f, 0.07f, 0.18f, 0.45f, 0.18f, 0.92f, 0.31f, 0.92f); break;
            case Sym.Owl: F(f, -0.6f, -0.95f, -0.2f, -0.68f, 0.2f, -0.68f, 0.6f, -0.95f, 0.66f, 0, 0.55f, 0.6f, 0.25f, 0.92f, -0.25f, 0.92f, -0.55f, 0.6f, -0.66f, 0); C(b, -0.27f, -0.32f, 0.25f); C(b, 0.27f, -0.32f, 0.25f); C(a, -0.25f, -0.32f, 0.13f); C(a, 0.25f, -0.32f, 0.13f); F(a, -0.1f, -0.16f, 0.1f, -0.16f, 0, 0.08f); for (int i = 0; i < 3; i++) A(b, -0.3f + i * 0.3f, 0.3f, 0.13f, 0, 180, 0.07f); break;
            case Sym.Fish: E(f, 0.12f, 0, 0.72f, 0.42f); F(f, -0.4f, 0, -0.95f, -0.45f, -0.8f, 0, -0.95f, 0.45f); C(b, 0.5f, -0.1f, 0.08f); A(b, 0.15f, 0, 0.32f, -50, 50, 0.08f); F(a, 0, -0.36f, 0.3f, -0.36f, -0.05f, -0.68f); break;
            case Sym.Paw: E(f, 0, 0.42f, 0.5f, 0.42f); for (int i = 0; i < 4; i++) { float q = Mathf.DegToRad(-150 + i * 40); E(i % 3 == 0 ? f : f, MathF.Cos(q) * 0.72f, 0.18f + MathF.Sin(q) * 0.78f, 0.17f, 0.25f, -28 + i * 19); } break;
            case Sym.Cat: F(f, -0.72f, -0.92f, -0.2f, -0.5f, -0.7f, 0); F(f, 0.72f, -0.92f, 0.2f, -0.5f, 0.7f, 0); E(f, 0, 0.12f, 0.75f, 0.68f); E(a, -0.3f, 0, 0.12f, 0.16f); E(a, 0.3f, 0, 0.12f, 0.16f); F(b, -0.1f, 0.24f, 0.1f, 0.24f, 0, 0.38f); for (int k = -1; k <= 1; k += 2) { L(b, 0.05f, k * 0.25f, 0.4f, k * 0.62f, 0.32f); L(b, 0.05f, k * 0.25f, 0.5f, k * 0.6f, 0.54f); } break;
            case Sym.Dog: E(f, 0, 0.05f, 0.58f, 0.72f); E(a, -0.62f, -0.1f, 0.24f, 0.56f, 12); E(a, 0.62f, -0.1f, 0.24f, 0.56f, -12); C(b, -0.22f, -0.15f, 0.09f); C(b, 0.22f, -0.15f, 0.09f); E(b, 0, 0.3f, 0.17f, 0.12f); A(b, 0, 0.4f, 0.16f, 20, 160, 0.06f); break;
            case Sym.Bull: E(f, 0, 0.3f, 0.42f, 0.64f); E(f, -0.55f, 0, 0.28f, 0.13f, 18); E(f, 0.55f, 0, 0.28f, 0.13f, -18); A(a, -0.42f, -0.72f, 0.45f, 60, 185, 0.18f); A(a, 0.42f, -0.72f, 0.45f, -5, 120, 0.18f); C(b, -0.19f, 0.12f, 0.07f); C(b, 0.19f, 0.12f, 0.07f); E(b, 0, 0.7f, 0.24f, 0.13f); break;
            case Sym.Moose: E(f, 0, 0.45f, 0.26f, 0.52f); F(f, -0.24f, 0.3f, 0.24f, 0.3f, 0.14f, -0.05f, -0.14f, -0.05f); for (int k = -1; k <= 1; k += 2) { L(a, 0.16f, k * 0.1f, 0, k * 0.5f, -0.22f, k * 0.86f, -0.4f); L(a, 0.13f, k * 0.5f, -0.22f, k * 0.45f, -0.72f); L(a, 0.13f, k * 0.72f, -0.32f, k * 0.78f, -0.85f); L(a, 0.12f, k * 0.86f, -0.4f, k * 0.98f, -0.05f); C(b, k * 0.1f, 0.3f, 0.05f); } break;
            case Sym.Fox: F(f, -0.85f, -0.85f, -0.3f, -0.45f, 0.3f, -0.45f, 0.85f, -0.85f, 0.72f, 0.1f, 0, 0.9f, -0.72f, 0.1f); F(a, -0.68f, 0.12f, -0.18f, 0.2f, 0, 0.88f); F(a, 0.68f, 0.12f, 0.18f, 0.2f, 0, 0.88f); C(b, -0.27f, -0.05f, 0.08f); C(b, 0.27f, -0.05f, 0.08f); C(b, 0, 0.76f, 0.11f); break;
            case Sym.Pig: F(f, -0.72f, -0.82f, -0.2f, -0.6f, -0.66f, -0.1f); F(f, 0.72f, -0.82f, 0.2f, -0.6f, 0.66f, -0.1f); C(f, 0, 0.08f, 0.76f); E(a, 0, 0.28f, 0.33f, 0.24f); E(b, -0.12f, 0.28f, 0.06f, 0.1f); E(b, 0.12f, 0.28f, 0.06f, 0.1f); C(b, -0.3f, -0.12f, 0.08f); C(b, 0.3f, -0.12f, 0.08f); break;
            case Sym.Rooster: C(a, -0.22f, -0.68f, 0.2f); C(a, 0.05f, -0.78f, 0.22f); C(a, 0.32f, -0.66f, 0.18f); C(f, 0.05f, -0.28f, 0.45f); F(f, -0.38f, -0.2f, 0.48f, -0.2f, 0.72f, 0.95f, -0.72f, 0.95f); F(a, 0.44f, -0.42f, 0.95f, -0.2f, 0.44f, -0.08f); E(a, 0.5f, 0.12f, 0.13f, 0.22f); C(b, 0.18f, -0.34f, 0.08f); break;
            case Sym.Turtle: H(f, -0.1f, 0.35f, 0.72f, 0.82f, true); C(a, 0.78f, 0.12f, 0.22f); R(a, 0.5f, 0.12f, 0.78f, 0.34f); R(a, -0.6f, 0.32f, -0.3f, 0.66f, 0.1f); R(a, 0.12f, 0.32f, 0.42f, 0.66f, 0.1f); for (int i = -1; i <= 1; i++) Poly(b, -0.1f + i * 0.38f, i == 0 ? -0.15f : 0.08f, 0.17f, 6); C(b, 0.84f, 0.08f, 0.05f); break;
            case Sym.Moth: for (int k = -1; k <= 1; k += 2) { F(f, k * 0.06f, -0.3f, k * 0.6f, -0.82f, k * 0.98f, -0.62f, k * 0.85f, 0, k * 0.4f, 0.14f, k * 0.06f, 0.1f); F(a, k * 0.06f, 0.1f, k * 0.42f, 0.16f, k * 0.72f, 0.42f, k * 0.5f, 0.85f, k * 0.2f, 0.62f); C(b, k * 0.6f, -0.38f, 0.12f); L(f, 0.05f, k * 0.03f, -0.5f, k * 0.25f, -0.92f); } E(f, 0, 0.05f, 0.09f, 0.55f); break;
            case Sym.Elephant: E(a, -0.62f, -0.15f, 0.36f, 0.5f); E(a, 0.62f, -0.15f, 0.36f, 0.5f); E(f, 0, -0.15f, 0.48f, 0.58f); L(f, 0.28f, 0, 0.3f, 0, 0.72f); L(f, 0.24f, 0, 0.72f, 0.3f, 0.84f); C(b, -0.2f, -0.2f, 0.07f); C(b, 0.2f, -0.2f, 0.07f); break;
            case Sym.Cross: R(f, -0.28f, -0.85f, 0.28f, 0.85f, 0.08f); R(f, -0.85f, -0.28f, 0.85f, 0.28f, 0.08f); break;
            case Sym.Pill: L(f, 0.62f, -0.42f, 0.42f, 0, 0); L(a, 0.62f, 0.05f, -0.05f, 0.42f, -0.42f); F(f, -0.24f, -0.2f, 0.2f, 0.24f, 0, 0.44f, -0.44f, 0); L(b, 0.08f, -0.22f, -0.2f, 0.22f, 0.24f); break;
            case Sym.Tooth: F(f, -0.62f, -0.6f, -0.35f, -0.85f, 0, -0.68f, 0.35f, -0.85f, 0.62f, -0.6f, 0.66f, -0.15f, 0.48f, 0.3f, 0.4f, 0.9f, 0.2f, 0.88f, 0.1f, 0.3f, -0.1f, 0.3f, -0.2f, 0.88f, -0.4f, 0.9f, -0.48f, 0.3f, -0.66f, -0.15f); A(a, 0, -0.35f, 0.3f, 30, 150, 0.1f); break;
            case Sym.Heart: C(f, -0.38f, -0.28f, 0.44f); C(f, 0.38f, -0.28f, 0.44f); F(f, -0.79f, -0.12f, 0, -0.35f, 0.79f, -0.12f, 0, 0.85f); break;
            case Sym.Coin: C(f, 0, 0, 0.88f); C(b, 0, 0, 0.74f); C(f, 0, 0, 0.64f); Poly(a, 0, 0.02f, 0.46f, 5, 0, 0.2f); break;
            case Sym.Column: F(f, -0.95f, -0.42f, 0, -0.92f, 0.95f, -0.42f); for (int i = 0; i < 4; i++) R(i % 2 == 0 ? f : f, -0.72f + i * 0.4f, -0.3f, -0.5f + i * 0.4f, 0.55f); R(a, -0.88f, 0.62f, 0.88f, 0.84f); break;
            case Sym.Dumbbell: R(f, -0.5f, -0.1f, 0.5f, 0.1f); for (int k = -1; k <= 1; k += 2) { R(f, k * 0.52f - 0.13f, -0.62f, k * 0.52f + 0.13f, 0.62f, 0.09f); R(a, k * 0.82f - 0.11f, -0.4f, k * 0.82f + 0.11f, 0.4f, 0.08f); } break;
            case Sym.Reel: C(f, 0, 0, 0.88f); for (int i = 0; i < 5; i++) { float q = MathF.Tau * i / 5 - 1.57f; C(b, MathF.Cos(q) * 0.52f, MathF.Sin(q) * 0.52f, 0.2f); } C(a, 0, 0, 0.14f); break;
            case Sym.Ticket: R(f, -0.92f, -0.5f, 0.92f, 0.5f, 0.1f); C(b, -0.92f, 0, 0.18f); C(b, 0.92f, 0, 0.18f); for (int i = 0; i < 4; i++) R(b, 0.4f, -0.4f + i * 0.22f, 0.47f, -0.28f + i * 0.22f); Poly(a, -0.22f, 0, 0.34f, 5, 0, 0.15f); break;
            case Sym.Popcorn: C(f, -0.4f, -0.5f, 0.27f); C(f, 0, -0.68f, 0.3f); C(f, 0.4f, -0.5f, 0.27f); C(f, 0, -0.35f, 0.3f); F(a, -0.7f, -0.28f, 0.7f, -0.28f, 0.48f, 0.92f, -0.48f, 0.92f); F(b, -0.38f, -0.28f, -0.14f, -0.28f, -0.1f, 0.92f, -0.27f, 0.92f); F(b, 0.14f, -0.28f, 0.38f, -0.28f, 0.27f, 0.92f, 0.1f, 0.92f); break;
            case Sym.Pin: E(f, 0, 0.4f, 0.42f, 0.56f); F(f, -0.2f, -0.55f, 0.2f, -0.55f, 0.36f, 0.2f, -0.36f, 0.2f); C(f, 0, -0.68f, 0.27f); R(a, -0.21f, -0.42f, 0.21f, -0.32f); R(a, -0.24f, -0.24f, 0.24f, -0.14f); break;
            case Sym.Book: F(f, -0.06f, -0.55f, -0.45f, -0.72f, -0.95f, -0.62f, -0.95f, 0.55f, -0.45f, 0.45f, -0.06f, 0.65f); F(f, 0.06f, -0.55f, 0.45f, -0.72f, 0.95f, -0.62f, 0.95f, 0.55f, 0.45f, 0.45f, 0.06f, 0.65f); for (int k = -1; k <= 1; k += 2) for (int i = 0; i < 3; i++) L(b, 0.06f, k * 0.24f, -0.3f + i * 0.24f, k * 0.76f, -0.4f + i * 0.24f); L(a, 0.1f, -0.95f, 0.75f, -0.45f, 0.64f, 0, 0.84f, 0.45f, 0.64f, 0.95f, 0.75f); break;
            case Sym.Quill: F(f, 0.85f, -0.95f, 0.1f, -0.6f, -0.32f, 0, -0.4f, 0.4f, 0.05f, 0.28f, 0.5f, -0.1f, 0.35f, -0.12f, 0.7f, -0.4f); L(b, 0.06f, 0.6f, -0.68f, -0.3f, 0.32f); L(f, 0.08f, -0.35f, 0.35f, -0.62f, 0.85f); A(a, -0.1f, 0.86f, 0.42f, 180, 330, 0.07f); break;
            case Sym.Disc: C(f, 0, 0, 0.92f); for (int i = 0; i < 3; i++) A(b, 0, 0, 0.48f + i * 0.14f, 0, 360, 0.035f); C(a, 0, 0, 0.34f); C(b, 0, 0, 0.09f); break;
            case Sym.Note: E(f, -0.45f, 0.62f, 0.3f, 0.22f, -18); E(f, 0.42f, 0.45f, 0.3f, 0.22f, -18); L(f, 0.12f, -0.2f, 0.55f, -0.2f, -0.62f); L(f, 0.12f, 0.67f, 0.38f, 0.67f, -0.8f); F(a, -0.26f, -0.75f, 0.73f, -0.95f, 0.73f, -0.58f, -0.26f, -0.38f); break;
            case Sym.Kite: F(f, 0.2f, -0.98f, 0.8f, -0.3f, 0.05f, 0.42f, -0.4f, -0.45f); F(a, 0.2f, -0.98f, 0.8f, -0.3f, 0.2f, -0.36f); L(f, 0.07f, 0.05f, 0.42f, -0.2f, 0.62f, -0.05f, 0.78f, -0.45f, 0.95f); F(a, -0.36f, 0.5f, -0.04f, 0.72f, -0.34f, 0.76f); break;
            case Sym.Blocks: R(f, -0.82f, 0.05f, -0.06f, 0.8f, 0.09f); R(a, 0.06f, 0.05f, 0.82f, 0.8f, 0.09f); R(f, -0.38f, -0.82f, 0.38f, -0.07f, 0.09f); C(b, -0.44f, 0.42f, 0.18f); Poly(b, 0.44f, 0.47f, 0.24f, 3); R(b, -0.15f, -0.6f, 0.15f, -0.3f); break;
            case Sym.Wheel: A(f, 0, 0, 0.8f, 0, 360, 0.17f); for (int i = 0; i < 8; i++) { float q = MathF.Tau * i / 8; L(i % 2 == 0 ? f : a, 0.06f, 0, 0, MathF.Cos(q) * 0.74f, MathF.Sin(q) * 0.74f); } C(f, 0, 0, 0.16f); break;
            case Sym.Bike: A(f, -0.56f, 0.38f, 0.38f, 0, 360, 0.1f); A(f, 0.56f, 0.38f, 0.38f, 0, 360, 0.1f); L(a, 0.1f, -0.56f, 0.38f, -0.25f, -0.25f, 0.36f, -0.25f, 0, 0.38f, -0.56f, 0.38f); L(a, 0.1f, 0, 0.38f, -0.28f, -0.38f); L(a, 0.1f, 0.56f, 0.38f, 0.32f, -0.5f, 0.55f, -0.55f); L(f, 0.12f, -0.45f, -0.42f, -0.15f, -0.42f); break;
            case Sym.Shoe: F(f, -0.85f, -0.45f, -0.35f, -0.5f, -0.05f, -0.15f, 0.35f, 0.05f, 0.85f, 0.18f, 0.95f, 0.45f, -0.88f, 0.45f); R(a, -0.9f, 0.45f, 0.96f, 0.68f, 0.09f); for (int i = 0; i < 3; i++) L(b, 0.06f, -0.22f + i * 0.18f, -0.18f + i * 0.13f, -0.08f + i * 0.18f, -0.34f + i * 0.12f); break;
            case Sym.Boot: F(f, -0.5f, -0.92f, 0.2f, -0.92f, 0.18f, -0.05f, 0.45f, 0.12f, 0.85f, 0.25f, 0.92f, 0.62f, -0.55f, 0.62f); R(a, -0.58f, 0.62f, 0.95f, 0.85f, 0.06f); R(b, -0.48f, -0.7f, 0.18f, -0.6f); break;
            case Sym.Hanger: A(f, 0, -0.58f, 0.22f, 150, 395, 0.11f); L(f, 0.12f, 0.05f, -0.36f, 0, -0.12f, -0.92f, 0.5f, 0.92f, 0.5f, 0, -0.12f); L(a, 0.1f, -0.5f, 0.76f, 0.5f, 0.76f); break;
            case Sym.Shirt: F(f, -0.35f, -0.78f, -0.95f, -0.4f, -0.7f, 0, -0.48f, -0.14f, -0.48f, 0.82f, 0.48f, 0.82f, 0.48f, -0.14f, 0.7f, 0, 0.95f, -0.4f, 0.35f, -0.78f, 0, -0.55f); R(a, -0.48f, 0.12f, 0.48f, 0.34f); break;
            case Sym.Diamond: F(f, -0.55f, -0.65f, 0.55f, -0.65f, 0.95f, -0.18f, 0, 0.88f, -0.95f, -0.18f); L(b, 0.06f, -0.9f, -0.18f, 0.9f, -0.18f); L(b, 0.06f, -0.3f, -0.18f, 0, 0.75f, 0.3f, -0.18f, 0, -0.6f, -0.3f, -0.18f); break;
            case Sym.Ring: A(f, 0, 0.3f, 0.52f, 0, 360, 0.15f); F(a, -0.3f, -0.92f, 0.3f, -0.92f, 0.48f, -0.66f, 0, -0.18f, -0.48f, -0.66f); break;
            case Sym.Crown: F(f, -0.85f, -0.5f, -0.42f, -0.05f, 0, -0.8f, 0.42f, -0.05f, 0.85f, -0.5f, 0.68f, 0.5f, -0.68f, 0.5f); R(a, -0.68f, 0.58f, 0.68f, 0.76f); C(f, -0.86f, -0.56f, 0.11f); C(f, 0, -0.86f, 0.11f); C(f, 0.86f, -0.56f, 0.11f); break;
            case Sym.Chair: R(f, -0.6f, -0.78f, 0.6f, 0.4f, 0.24f); R(a, -0.5f, 0.1f, 0.5f, 0.42f, 0.09f); R(f, -0.9f, -0.12f, -0.52f, 0.62f, 0.16f); R(f, 0.52f, -0.12f, 0.9f, 0.62f, 0.16f); R(f, -0.6f, 0.42f, 0.6f, 0.62f); L(f, 0.11f, -0.68f, 0.62f, -0.72f, 0.88f); L(f, 0.11f, 0.68f, 0.62f, 0.72f, 0.88f); break;
            case Sym.Lamp: R(f, -0.38f, -0.42f, 0.38f, 0.55f, 0.07f); R(a, -0.24f, -0.28f, 0.24f, 0.42f, 0.05f); F(f, -0.52f, -0.42f, 0.52f, -0.42f, 0.22f, -0.75f, -0.22f, -0.75f); A(f, 0, -0.78f, 0.14f, 180, 360, 0.08f); R(f, -0.5f, 0.55f, 0.5f, 0.76f, 0.05f); R(f, -0.03f, -0.28f, 0.03f, 0.42f); break;
            case Sym.House: F(f, -0.95f, -0.05f, 0, -0.88f, 0.95f, -0.05f, 0.78f, 0.12f, 0, -0.55f, -0.78f, 0.12f); F(f, -0.62f, 0.12f, 0, -0.42f, 0.62f, 0.12f, 0.62f, 0.82f, -0.62f, 0.82f); R(a, -0.17f, 0.25f, 0.17f, 0.82f); break;
            case Sym.Plug: R(f, -0.5f, -0.32f, 0.5f, 0.32f, 0.16f); R(a, -0.3f, -0.8f, -0.14f, -0.32f); R(a, 0.14f, -0.8f, 0.3f, -0.32f); L(f, 0.15f, 0, 0.3f, 0, 0.62f, 0.3f, 0.78f, 0.62f, 0.62f); break;
            case Sym.Phone: R(f, -0.46f, -0.92f, 0.46f, 0.92f, 0.14f); R(b, -0.36f, -0.72f, 0.36f, 0.62f); C(b, 0, 0.77f, 0.08f); F(a, 0.06f, -0.55f, -0.26f, 0.02f, -0.02f, 0.02f, -0.08f, 0.46f, 0.26f, -0.14f, 0.02f, -0.14f); break;
            case Sym.Hammer: L(a, 0.2f, 0.1f, -0.1f, -0.6f, 0.82f); F(f, -0.35f, -0.62f, 0.02f, -0.9f, 0.55f, -0.4f, 0.92f, -0.22f, 0.8f, 0.05f, 0.38f, 0.02f, 0.1f, 0.12f); break;
            case Sym.Nut: Poly(f, 0, 0, 0.94f, 6, 30); C(b, 0, 0, 0.44f); A(a, 0, 0, 0.6f, 0, 360, 0.08f); break;
            case Sym.Wrench: L(f, 0.26f, -0.5f, 0.5f, 0.38f, -0.38f); C(f, 0.46f, -0.46f, 0.42f); F(b, 0.42f, -0.42f, 0.55f, -0.95f, 1.1f, -1.1f, 0.95f, -0.55f); C(f, -0.55f, 0.55f, 0.32f); C(b, -0.55f, 0.55f, 0.14f); break;
            case Sym.Gear: for (int i = 0; i < 8; i++) { float q = MathF.Tau * i / 8; L(f, 0.26f, MathF.Cos(q) * 0.5f, MathF.Sin(q) * 0.5f, MathF.Cos(q) * 0.8f, MathF.Sin(q) * 0.8f); } C(f, 0, 0, 0.68f); C(b, 0, 0, 0.32f); C(a, 0, 0, 0.16f); break;
            case Sym.Tire: C(f, 0, 0, 0.9f); for (int i = 0; i < 16; i++) { float q = MathF.Tau * i / 16; L(b, 0.06f, MathF.Cos(q) * 0.8f, MathF.Sin(q) * 0.8f, MathF.Cos(q) * 0.96f, MathF.Sin(q) * 0.96f); } C(b, 0, 0, 0.56f); C(a, 0, 0, 0.46f); for (int i = 0; i < 5; i++) { float q = MathF.Tau * i / 5; C(b, MathF.Cos(q) * 0.25f, MathF.Sin(q) * 0.25f, 0.1f); } break;
            case Sym.Bubbles: C(f, -0.3f, 0.25f, 0.55f); C(a, 0.48f, -0.18f, 0.38f); C(f, -0.02f, -0.68f, 0.24f); C(f, 0.6f, 0.6f, 0.16f); A(b, -0.3f, 0.25f, 0.36f, 190, 260, 0.09f); A(b, 0.48f, -0.18f, 0.22f, 190, 260, 0.08f); break;
            case Sym.Car: F(f, -0.95f, 0.05f, -0.62f, -0.02f, -0.35f, -0.42f, 0.3f, -0.42f, 0.62f, -0.02f, 0.92f, 0.08f, 0.96f, 0.4f, -0.95f, 0.4f); F(b, -0.42f, -0.02f, -0.26f, -0.3f, -0.04f, -0.3f, -0.04f, -0.02f); F(b, 0.06f, -0.02f, 0.06f, -0.3f, 0.26f, -0.3f, 0.46f, -0.02f); for (int k = -1; k <= 1; k += 2) { C(b, k * 0.52f, 0.4f, 0.26f); C(a, k * 0.52f, 0.4f, 0.19f); } break;
            case Sym.Scissors: L(f, 0.13f, -0.35f, 0.35f, 0.55f, -0.9f); L(f, 0.13f, 0.35f, 0.35f, -0.55f, -0.9f); A(a, -0.45f, 0.62f, 0.25f, 0, 360, 0.12f); A(a, 0.45f, 0.62f, 0.25f, 0, 360, 0.12f); C(b, 0, -0.12f, 0.06f); break;
            case Sym.Comb: R(f, -0.92f, -0.42f, 0.92f, -0.08f, 0.1f); for (int i = 0; i < 9; i++) R(i % 2 == 0 ? f : a, -0.88f + i * 0.21f, -0.1f, -0.77f + i * 0.21f, 0.5f, 0.04f); break;
            case Sym.Washer: R(f, -0.72f, -0.88f, 0.72f, 0.88f, 0.12f); R(b, -0.6f, -0.62f, 0.6f, -0.55f); C(b, 0, 0.14f, 0.5f); C(a, 0, 0.14f, 0.38f); C(b, 0.48f, -0.74f, 0.07f); L(b, 0.08f, -0.24f, 0.14f, -0.08f, 0.04f, 0.08f, 0.2f, 0.24f, 0.1f); break;
            case Sym.Sock: F(f, -0.35f, -0.92f, 0.3f, -0.92f, 0.3f, 0.05f, 0.75f, 0.35f, 0.72f, 0.7f, 0.4f, 0.85f, -0.2f, 0.6f, -0.35f, 0.2f); R(a, -0.35f, -0.78f, 0.3f, -0.62f); R(a, -0.35f, -0.48f, 0.3f, -0.32f); C(a, 0.55f, 0.6f, 0.2f); break;
            case Sym.Glasses: A(f, -0.48f, 0.08f, 0.36f, 0, 360, 0.14f); A(f, 0.48f, 0.08f, 0.36f, 0, 360, 0.14f); A(f, 0, 0.02f, 0.14f, 180, 360, 0.11f); L(f, 0.1f, -0.84f, 0, -0.98f, -0.3f); L(f, 0.1f, 0.84f, 0, 0.98f, -0.3f); C(a, -0.48f, 0.08f, 0.2f); C(a, 0.48f, 0.08f, 0.2f); break;
            case Sym.Eye: { var v = new float[40]; for (int i = 0; i < 20; i++) { float q = i <= 10 ? i / 10f : (20 - i) / 10f, h = MathF.Sin(q * MathF.PI) * 0.58f; v[i * 2] = -0.96f + q * 1.92f; v[i * 2 + 1] = i <= 10 ? -h : h; } F(f, v); C(b, 0, 0, 0.42f); C(a, 0, 0, 0.32f); C(b, 0, 0, 0.14f); break; }
            case Sym.Frame: R(f, -0.85f, -0.72f, 0.85f, 0.72f); R(b, -0.68f, -0.55f, 0.68f, 0.55f); F(a, -0.58f, 0.45f, -0.15f, -0.2f, 0.12f, 0.15f, 0.28f, -0.02f, 0.58f, 0.45f); C(a, 0.36f, -0.28f, 0.13f); break;
            case Sym.Key: A(f, -0.45f, -0.05f, 0.34f, 0, 360, 0.18f); L(f, 0.16f, -0.1f, -0.05f, 0.88f, -0.05f); L(f, 0.15f, 0.82f, 0, 0.82f, 0.32f); L(a, 0.15f, 0.55f, 0, 0.55f, 0.25f); break;
            case Sym.Bed: L(f, 0.16f, -0.9f, -0.6f, -0.9f, 0.72f); R(f, -0.9f, 0.12f, 0.92f, 0.45f, 0.06f); L(f, 0.16f, 0.88f, 0.2f, 0.88f, 0.72f); R(a, -0.72f, -0.18f, -0.22f, 0.12f, 0.12f); F(f, -0.12f, 0.12f, -0.05f, -0.2f, 0.55f, -0.2f, 0.88f, 0.05f, 0.9f, 0.14f); break;
            case Sym.Lock: A(f, 0, -0.25f, 0.4f, 180, 360, 0.18f); R(f, -0.65f, -0.18f, 0.65f, 0.82f, 0.12f); C(a, 0, 0.22f, 0.16f); R(a, -0.06f, 0.22f, 0.06f, 0.56f); break;
            case Sym.Box: F(f, -0.8f, -0.4f, 0, -0.08f, 0, 0.92f, -0.8f, 0.52f); F(a, 0.8f, -0.4f, 0.05f, -0.08f, 0.05f, 0.92f, 0.8f, 0.52f); F(f, 0, -0.86f, 0.76f, -0.48f, 0, -0.18f, -0.76f, -0.48f); L(b, 0.09f, -0.38f, -0.68f, 0.38f, -0.33f); break;
            case Sym.Truck: R(f, -0.95f, -0.5f, 0.28f, 0.38f, 0.05f); F(a, 0.36f, -0.22f, 0.7f, -0.22f, 0.95f, 0.1f, 0.95f, 0.38f, 0.36f, 0.38f); foreach (float x in new[] { -0.55f, 0.6f }) { C(b, x, 0.42f, 0.27f); C(f, x, 0.42f, 0.19f); } break;
            case Sym.Tag: F(f, -0.9f, -0.15f, -0.15f, -0.9f, 0.85f, -0.85f, 0.9f, 0.15f, 0.15f, 0.9f); C(b, 0.5f, -0.5f, 0.14f); L(a, 0.12f, -0.32f, -0.02f, 0.1f, 0.4f); L(a, 0.12f, -0.08f, -0.26f, 0.34f, 0.16f); break;
            case Sym.Scales: L(f, 0.1f, 0, -0.85f, 0, 0.8f); L(f, 0.12f, -0.4f, 0.84f, 0.4f, 0.84f); L(f, 0.1f, -0.68f, -0.6f, 0.68f, -0.6f); for (int k = -1; k <= 1; k += 2) { L(f, 0.05f, k * 0.62f, -0.6f, k * 0.62f - 0.3f, 0.1f); L(f, 0.05f, k * 0.62f, -0.6f, k * 0.62f + 0.3f, 0.1f); H(a, k * 0.62f, 0.08f, 0.35f, 0.3f, false); } break;
            case Sym.Umbrella: H(f, 0, 0, 0.9f, 0.85f, true); for (int i = 0; i < 3; i++) H(b, -0.6f + i * 0.6f, 0.02f, 0.29f, 0.2f, true); L(a, 0.1f, 0, -0.1f, 0, 0.66f); A(a, 0.17f, 0.66f, 0.17f, 0, 180, 0.1f); break;
            case Sym.Shield: F(f, 0, -0.95f, 0.75f, -0.68f, 0.72f, 0.1f, 0.42f, 0.62f, 0, 0.95f, -0.42f, 0.62f, -0.72f, 0.1f, -0.75f, -0.68f); F(a, 0, -0.68f, 0.5f, -0.5f, 0.48f, 0.05f, 0.28f, 0.42f, 0, 0.66f); break;
            case Sym.Robot: R(f, -0.7f, -0.45f, 0.7f, 0.65f, 0.18f); C(b, -0.3f, 0, 0.17f); C(b, 0.3f, 0, 0.17f); C(a, -0.3f, 0, 0.08f); C(a, 0.3f, 0, 0.08f); L(b, 0.09f, -0.28f, 0.38f, 0.28f, 0.38f); L(f, 0.09f, 0, -0.45f, 0, -0.75f); C(a, 0, -0.82f, 0.13f); R(f, -0.92f, -0.15f, -0.76f, 0.3f, 0.05f); R(f, 0.76f, -0.15f, 0.92f, 0.3f, 0.05f); break;
            case Sym.Brackets: L(f, 0.17f, -0.42f, -0.62f, -0.92f, 0, -0.42f, 0.62f); L(f, 0.17f, 0.42f, -0.62f, 0.92f, 0, 0.42f, 0.62f); L(a, 0.15f, 0.16f, -0.72f, -0.16f, 0.72f); break;
            case Sym.Pencil: F(f, 0.42f, -0.92f, 0.92f, -0.42f, -0.32f, 0.82f, -0.82f, 0.32f); F(a, -0.82f, 0.32f, -0.32f, 0.82f, -0.95f, 0.95f); L(b, 0.07f, 0.2f, -0.66f, 0.68f, -0.18f); break;
            case Sym.Triangle: Poly(f, 0, 0.15f, 1f, 3); Poly(b, 0, 0.15f, 0.62f, 3); Poly(a, 0, 0.15f, 0.36f, 3); break;
            case Sym.Compass: A(f, 0, 0, 0.84f, 0, 360, 0.11f); F(f, 0.42f, -0.42f, 0.14f, 0.14f, -0.14f, -0.14f); F(a, -0.42f, 0.42f, -0.14f, -0.14f, 0.14f, 0.14f); for (int i = 0; i < 4; i++) { float q = MathF.Tau * i / 4; C(f, MathF.Cos(q) * 0.68f, MathF.Sin(q) * 0.68f, 0.06f); } break;
            case Sym.Helix: for (int i = 0; i < 9; i++) { float y = -0.88f + i * 0.22f, x = MathF.Sin(i * 0.72f + 0.4f) * 0.48f; L(a, 0.05f, -x, y, x, y); } { var p = new float[36]; var q = new float[36]; for (int i = 0; i < 18; i++) { float y = -0.92f + i * 0.108f, x = MathF.Sin(i * 0.353f + 0.35f) * 0.5f; p[i * 2] = x; p[i * 2 + 1] = y; q[i * 2] = -x; q[i * 2 + 1] = y; } L(f, 0.14f, p); L(f, 0.14f, q); } break;
            case Sym.Flask: F(f, -0.2f, -0.8f, 0.2f, -0.8f, 0.2f, -0.2f, 0.78f, 0.78f, 0.62f, 0.92f, -0.62f, 0.92f, -0.78f, 0.78f, -0.2f, -0.2f); F(a, -0.34f, 0.28f, 0.34f, 0.28f, 0.6f, 0.76f, -0.6f, 0.76f); L(f, 0.13f, -0.32f, -0.84f, 0.32f, -0.84f); C(b, -0.1f, 0.56f, 0.09f); C(b, 0.2f, 0.42f, 0.06f); break;
            case Sym.Arrow: F(f, -0.9f, -0.25f, 0.1f, -0.25f, 0.1f, -0.72f, 0.95f, 0, 0.1f, 0.72f, 0.1f, 0.25f, -0.9f, 0.25f); L(b, 0.08f, -0.75f, 0, 0.35f, 0); break;
            case Sym.Saw: Poly(f, 0, 0, 0.96f, 14, 0, 0.74f); C(b, 0, 0, 0.3f); C(a, 0, 0, 0.18f); break;
            case Sym.Hex: Poly(f, 0, 0, 0.95f, 6); Poly(b, 0, 0, 0.72f, 6); Poly(a, 0, 0, 0.46f, 6); break;
            case Sym.Rings: A(f, -0.36f, 0.2f, 0.46f, 0, 360, 0.11f); A(a, 0.36f, 0.2f, 0.46f, 0, 360, 0.11f); A(f, 0, -0.38f, 0.46f, 0, 360, 0.11f); break;
            case Sym.Bars: for (int i = 0; i < 4; i++) { float h = new[] { 0.45f, 0.85f, 0.6f, 0.3f }[i]; R(i == 1 ? a : f, -0.82f + i * 0.44f, -h, -0.5f + i * 0.44f, h, 0.06f); } break;
            case Sym.Arch: H(f, 0, 0.05f, 0.85f, 0.9f, true); R(f, -0.85f, 0, 0.85f, 0.9f); H(b, 0, 0.1f, 0.58f, 0.64f, true); R(b, -0.58f, 0.08f, 0.58f, 0.9f); H(a, 0, 0.2f, 0.34f, 0.4f, true); R(a, -0.34f, 0.18f, 0.34f, 0.9f); break;
            case Sym.Clock: A(f, 0, 0, 0.82f, 0, 360, 0.13f); for (int i = 0; i < 4; i++) { float q = MathF.Tau * i / 4; L(f, 0.08f, MathF.Cos(q) * 0.62f, MathF.Sin(q) * 0.62f, MathF.Cos(q) * 0.68f, MathF.Sin(q) * 0.68f); } L(a, 0.1f, 0, -0.5f, 0, 0, 0.34f, 0.2f); break;
            case Sym.Rocket: F(f, 0, -0.98f, 0.3f, -0.55f, 0.36f, 0.05f, 0.26f, 0.5f, -0.26f, 0.5f, -0.36f, 0.05f, -0.3f, -0.55f); F(f, 0.34f, 0.05f, 0.72f, 0.45f, 0.68f, 0.72f, 0.26f, 0.5f); F(f, -0.34f, 0.05f, -0.72f, 0.45f, -0.68f, 0.72f, -0.26f, 0.5f); C(b, 0, -0.28f, 0.16f); F(a, -0.2f, 0.56f, 0.2f, 0.56f, 0, 0.98f); break;
        }
    }
}