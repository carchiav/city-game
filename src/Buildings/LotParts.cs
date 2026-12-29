using System;
using Godot;

namespace CityGame;

// Reusable building and garden parts.
sealed partial class Lot
{
    // ------------------------------------------------------------ common materials

    static Mat M(Tex t, uint rgb, bool paint = false) => new(t, rgb, paint);
    static readonly Mat White = M(Tex.Plain, 0xDCDAD4), OffWhite = M(Tex.Plain, 0xCFCABD), Black = M(Tex.Plain, 0x232527), Steel = M(Tex.Plain, 0x8E9496), DarkSteel = M(Tex.Plain, 0x4B5054),
        Conc = M(Tex.Concrete, 0x98958D), ConcDark = M(Tex.Concrete, 0x7F7D77), Timber = M(Tex.Plank, 0x8A6B4A), DarkTimber = M(Tex.Plank, 0x54402E), Lawn = M(Tex.Grass, 0x455D2A).As(Kind.Lawn),
        Tarmac = M(Tex.Asphalt, 0x55565A), Slabs = M(Tex.Paver, 0x9A968C), Setts = M(Tex.Cobble, 0x8B8880), Earth = M(Tex.Soil, 0x5E4632), Bark = M(Tex.Soil, 0x4A3322), Hedging = M(Tex.Leaves, 0x47592C),
        Pebbles = M(Tex.Gravel, 0xA79F90), Roofing = M(Tex.Membrane, 0x77777A), RoofLight = M(Tex.Membrane, 0xABAAA5), RoofGravel = M(Tex.Gravel, 0x8D8A84), Galv = M(Tex.MetalRib, 0x9DA2A3), Glass = M(Tex.Plain, 0x9DB4BF),
        LampGlow = M(Tex.Plain, 0xFFE2B0).As(Kind.Lamp), LampCold = M(Tex.Plain, 0xE8F0FF).As(Kind.Lamp), RedBeacon = M(Tex.Plain, 0x8A2018).As(Kind.Beacon), Pond = M(Tex.Plain, 0x2C5560).As(Kind.Water), PoolWater = M(Tex.Plain, 0x3FA3B8).As(Kind.Water);

    static readonly uint[] Bricks = { 0x83574A, 0x916552, 0x745044, 0x9C7A62, 0xA8937C, 0x684A41, 0xC6C0B4, 0x6A615B, 0x8A6151 };
    static readonly uint[] Sidings = { 0xD9D5CA, 0xC6BCA4, 0xA3AFB2, 0x87957F, 0xB3A387, 0x6B7883, 0xC4B084, 0x8E4B3D, 0x5A6856, 0x868A8C, 0xD2C9B4, 0x9A8F84 };
    static readonly uint[] Renders = { 0xD8CFBC, 0xD0BD9C, 0xC4AE90, 0xD9D6CE, 0xBC9C80, 0xAEA99C, 0xCDB184, 0xB7BEBC, 0xC79A7C, 0xD6C8A8 };
    static readonly uint[] Shingles = { 0x4C4B4B, 0x5A5149, 0x6A5B4C, 0x3F4448, 0x67635F, 0x564535, 0x5B4A45, 0x4A5350 };
    static readonly uint[] Clays = { 0x965F4A, 0x8C5946, 0xA26C52, 0x805244 };
    static readonly uint[] DoorCols = { 0x7E2B24, 0x2E4A38, 0x26364F, 0x4B3323, 0x23272B, 0xB9B4A8, 0x8C5A2C, 0x3F6A72 };
    static readonly uint[] AwningCols = { 0x8E2F27, 0x2F5A43, 0x2C4668, 0xB07A2A, 0x5B2F48, 0x3B3B3D, 0x9B4A24, 0x2D6A6C };

    // ------------------------------------------------------------ windows and doors (in a wall frame, wall face at z = 0)

    /// <summary>A framed window: glass with a room behind, casing, sill and optional shutters.</summary>
    void Window(float cx, float y, float w, float h, Fac style, Trim frame, Mat casing, bool shutters = false, uint shutterCol = 0x33424A, float depth = 0.07f)
    {
        float x0 = cx - w / 2, x1 = cx + w / 2; var s = To; To &= Lod.Near;
        Pane(x0, y, x1, y + h, 0.03f, style, frame);
        const float c = 0.09f;
        // casing: front faces and outer edges
        void Strip(float ax, float ay, float bx, float by) => Quad(new(ax, ay, depth), new(bx, ay, depth), new(bx, by, depth), new(ax, by, depth), casing);
        Strip(x0 - c, y, x0, y + h); Strip(x1, y, x1 + c, y + h); Strip(x0 - c, y + h, x1 + c, y + h + 0.12f);
        Quad(new(x0 - c, y, 0), new(x0 - c, y, depth), new(x0 - c, y + h + 0.12f, depth), new(x0 - c, y + h + 0.12f, 0), casing);
        Quad(new(x1 + c, y, depth), new(x1 + c, y, 0), new(x1 + c, y + h + 0.12f, 0), new(x1 + c, y + h + 0.12f, depth), casing);
        Quad(new(x0 - c, y + h + 0.12f, depth), new(x1 + c, y + h + 0.12f, depth), new(x1 + c, y + h + 0.12f, 0), new(x0 - c, y + h + 0.12f, 0), casing);
        Box(x0 - c - 0.05f, y - 0.09f, 0, x1 + c + 0.05f, y, depth + 0.07f, casing, Side.Front | Side.Top | Side.Left | Side.Right | Side.Bottom); Dressed(cx, y, w, h, depth);
        if (shutters)
        {
            var sm = M(Tex.Siding, shutterCol, true); float sw = w * 0.36f;
            Box(x0 - c - sw, y, 0, x0 - c - 0.02f, y + h, 0.05f, sm, Side.Front | Side.Left | Side.Top); Box(x1 + c + 0.02f, y, 0, x1 + c + sw, y + h, 0.05f, sm, Side.Front | Side.Right | Side.Top);
        }
        To = s;
    }

    /// <summary>Glass quad covering one window; the random cell keeps curtains and lights different.</summary>
    void Pane(float x0, float y0, float x1, float y1, float z, Fac style, Trim frame, int cols = 1, int rows = 1)
    {
        var m = Glass.Facade(style, frame); m.Bay = (x1 - x0) / cols; m.Floor = (y1 - y0) / rows;
        var g = new Vector2(R.I(12), R.I(12));
        Quad(new(x0, y0, z), new(x1, y0, z), new(x1, y1, z), new(x0, y1, z), m, g, g + new Vector2(cols, rows), 0);
    }

    void Door(float cx, float y, float w, float h, uint col, Mat casing, bool light = true, bool glazed = false)
    {
        var s = To; To &= Lod.Near;
        float x0 = cx - w / 2, x1 = cx + w / 2;
        if (glazed) Pane(x0, y, x1, y + h, 0.03f, Fac.WinDoor, Trim.DarkGrey);
        else Decal(new(x0, y, 0.03f), new(x1, y, 0.03f), new(x1, y + h, 0.03f), new(x0, y + h, 0.03f), M(Tex.Door, col, true));
        Box(x0 - 0.12f, y, 0, x0, y + h, 0.09f, casing, Side.Front | Side.Left | Side.Right); Box(x1, y, 0, x1 + 0.12f, y + h, 0.09f, casing, Side.Front | Side.Left | Side.Right);
        Box(x0 - 0.16f, y + h, 0, x1 + 0.16f, y + h + 0.16f, 0.12f, casing, Side.Front | Side.Left | Side.Right | Side.Top | Side.Bottom);
        if (light) { BoxC(x1 + 0.35f, y + 1.75f, 0.09f, 0.14f, 0.26f, 0.14f, Black); BoxC(x1 + 0.35f, y + 1.79f, 0.1f, 0.1f, 0.16f, 0.17f, LampGlow, Side.Front | Side.Left | Side.Right); }
        To = s;
    }

    void GarageDoor(float cx, float y, float w, float h, uint col, Mat casing)
    {
        Decal(new(cx - w / 2, y, 0.05f), new(cx + w / 2, y, 0.05f), new(cx + w / 2, y + h, 0.05f), new(cx - w / 2, y + h, 0.05f), M(Tex.GarageDoor, col, true));
        var s = To; To &= Lod.Near;
        Box(cx - w / 2 - 0.12f, y, 0, cx - w / 2, y + h, 0.08f, casing, Side.Front | Side.Left | Side.Right); Box(cx + w / 2, y, 0, cx + w / 2 + 0.12f, y + h, 0.08f, casing, Side.Front | Side.Left | Side.Right);
        Box(cx - w / 2 - 0.12f, y + h, 0, cx + w / 2 + 0.12f, y + h + 0.15f, 0.08f, casing, Side.Front | Side.Left | Side.Right | Side.Top);
        To = s;
    }

    /// <summary>Roller shutter or loading door.</summary>
    void RollDoor(float x0, float x1, float y, float h, uint col, float z = 0.03f)
    {
        var m = M(Tex.Siding, col, true); Quad(new(x0, y, z), new(x1, y, z), new(x1, y + h, z), new(x0, y + h, z), m);
        var s = To; To &= Lod.Near; Box(x0 - 0.15f, y, 0, x0, y + h + 0.15f, 0.12f, DarkSteel, Side.Front | Side.Left | Side.Right); Box(x1, y, 0, x1 + 0.15f, y + h + 0.15f, 0.12f, DarkSteel, Side.Front | Side.Left | Side.Right);
        Box(x0, y + h, 0, x1, y + h + 0.15f, 0.12f, DarkSteel, Side.Front | Side.Bottom | Side.Top); To = s;
    }

    // ------------------------------------------------------------ signs

    static int SignIndex(string word) => Math.Max(0, Array.IndexOf(BuildingLayers.Signs, word));

    /// <summary>Lettered board in a wall frame. boxed = lit box sign, otherwise lit letters.</summary>
    void Sign(string word, float cx, float cy, float w, float h, float z, uint board, Trim letters, bool boxed = false, bool frame = true)
    {
        int i = SignIndex(word); float cu = 1f / BuildingLayers.SignCols, cv = 1f / BuildingLayers.SignRows, u0 = i % BuildingLayers.SignCols * cu, v0 = i / BuildingLayers.SignCols * cv;
        // the atlas cell is 4:1; show the middle of it when the board is squarer, pad with board colour when wider
        float sh = h, sw = MathF.Min(w, h * 4); float crop = MathF.Min(1, w / (h * 4)); u0 += cu * (1 - crop) / 2; float u1 = u0 + cu * crop;
        var m = M(Tex.Plain, board).As(Kind.Sign, boxed ? 1 : 0).WithTrim(letters);
        Vector3 P(float x, float y) => new(x, y, z);
        Quad(P(cx - sw / 2, cy - sh / 2), P(cx + sw / 2, cy - sh / 2), P(cx + sw / 2, cy + sh / 2), P(cx - sw / 2, cy + sh / 2), m, new(u0, v0 + cv), new(u1, v0), 0);
        if (w > sw + 0.01f)
        {
            var blank = new Vector2(0.001f, 0.001f); float a = cx - w / 2, b = cx - sw / 2, c = cx + sw / 2, d = cx + w / 2;
            Quad(P(a, cy - sh / 2), P(b, cy - sh / 2), P(b, cy + sh / 2), P(a, cy + sh / 2), m, blank, blank, 0); Quad(P(c, cy - sh / 2), P(d, cy - sh / 2), P(d, cy + sh / 2), P(c, cy + sh / 2), m, blank, blank, 0);
        }
        if (!frame) return;
        var s = To; To &= Lod.Near; var bm = M(Tex.Plain, board);
        Box(cx - w / 2, cy - h / 2, 0, cx + w / 2, cy + h / 2, z - 0.005f, bm, Side.Left | Side.Right | Side.Top | Side.Bottom); To = s;
    }

    /// <summary>Free-standing double-sided sign on posts.</summary>
    void PylonSign(string word, float x, float z, float w, float h, float y, uint board, Trim letters, float yaw = 0)
    {
        Push(x, 0, z, yaw);
        Push(0, 0, 0.12f); Sign(word, 0, y + h / 2, w, h, 0.02f, board, letters, true); Pop();
        Push(0, 0, -0.12f, 180); Sign(word, 0, y + h / 2, w, h, 0.02f, board, letters, true); Pop();
        Box(-w / 2, y, -0.12f, w / 2, y + h, 0.12f, DarkSteel, Side.Left | Side.Right | Side.Top | Side.Bottom);
        BoxC(-w * 0.3f, 0, 0, 0.16f, y, 0.16f, DarkSteel); BoxC(w * 0.3f, 0, 0, 0.16f, y, 0.16f, DarkSteel);
        Pop();
    }

    // ------------------------------------------------------------ roofs (axis-aligned rectangles in the current frame)

    /// <summary>Gable roof with overhangs, fascia, barge boards, soffits and gutters. ridgeX: ridge runs along x.</summary>
    void GableRoof(float x0, float x1, float z0, float z1, float y, float pitch, bool ridgeX, Mat roof, Mat trim, Mat wall, float eave = 0.5f, float gable = 0.35f, bool gutters = true, bool gableWall = true)
    {
        Push((x0 + x1) / 2, 0, (z0 + z1) / 2, ridgeX ? 0 : 90);
        float hx = (ridgeX ? x1 - x0 : z1 - z0) / 2, r = (ridgeX ? z1 - z0 : x1 - x0) / 2, th = 0.2f, lx = hx + gable, ez = r + eave, ye = y - pitch * eave, yr = y + pitch * r;
        // walls below the slopes
        if (gableWall)
        {
            Tri(new(hx, y, r), new(hx, y, -r), new(hx, yr, 0), wall); Tri(new(-hx, y, -r), new(-hx, y, r), new(-hx, yr, 0), wall);
        }
        for (int s = 0; s < 2; s++)
        {
            Push(0, 0, 0, s * 180);
            Quad(new(-lx, ye + th, ez), new(lx, ye + th, ez), new(lx, yr + th, 0), new(-lx, yr + th, 0), roof);
            var lod = To; To &= Lod.Near;
            Quad(new(-lx, ye, ez), new(lx, ye, ez), new(lx, ye + th, ez), new(-lx, ye + th, ez), trim);                       // fascia
            Quad(new(lx, ye, ez), new(-lx, ye, ez), new(-lx, yr, 0), new(lx, yr, 0), trim, 0.45f, 0.45f);                       // underside
            Quad(new(lx, ye, ez), new(lx, yr, 0), new(lx, yr + th, 0), new(lx, ye + th, ez), trim);                             // barge boards
            Quad(new(-lx, yr, 0), new(-lx, ye, ez), new(-lx, ye + th, ez), new(-lx, yr + th, 0), trim);
            if (gutters)
            {
                Box(-lx, ye + 0.05f, ez, lx, ye + 0.17f, ez + 0.11f, trim, Side.Front | Side.Top | Side.Bottom | Side.Left | Side.Right);
                Box(hx - 0.16f, 0.1f, r, hx - 0.06f, y - 0.15f, r + 0.09f, trim, Side.Front | Side.Left | Side.Right);
            }
            Quad(new(-lx, yr + th - pitch * 0.16f + 0.03f, 0.16f), new(lx, yr + th - pitch * 0.16f + 0.03f, 0.16f), new(lx, yr + th + 0.05f, 0), new(-lx, yr + th + 0.05f, 0), roof.Mul(0.86f)); // ridge cap
            To = lod;
            Pop();
        }
        Top = MathF.Max(Top, X.Origin.Y + yr + th);
        Pop();
    }

    /// <summary>Hip roof; a pyramid when the plan is square.</summary>
    void HipRoof(float x0, float x1, float z0, float z1, float y, float pitch, Mat roof, Mat trim, float eave = 0.5f, bool gutters = true)
    {
        bool alongX = x1 - x0 >= z1 - z0;
        Push((x0 + x1) / 2, 0, (z0 + z1) / 2, alongX ? 0 : 90);
        float hx = (alongX ? x1 - x0 : z1 - z0) / 2 + eave, r = (alongX ? z1 - z0 : x1 - x0) / 2 + eave, th = 0.2f, ye = y - 0.02f, yr = ye + th + pitch * r, rx = hx - r;
        for (int s = 0; s < 2; s++)
        {
            Push(0, 0, 0, s * 180);
            if (rx > 0.05f) Quad(new(-hx, ye + th, r), new(hx, ye + th, r), new(rx, yr, 0), new(-rx, yr, 0), roof); else Tri(new(-hx, ye + th, r), new(hx, ye + th, r), new(0, yr, 0), roof);
            Tri(new(hx, ye + th, r), new(hx, ye + th, -r), new(MathF.Max(rx, 0), yr, 0), roof);
            var lod = To; To &= Lod.Near;
            Quad(new(-hx, ye, r), new(hx, ye, r), new(hx, ye + th, r), new(-hx, ye + th, r), trim); Quad(new(hx, ye, r), new(hx, ye, -r), new(hx, ye + th, -r), new(hx, ye + th, r), trim);
            Quad(new(-hx, ye, r - eave - 0.05f), new(hx, ye, r - eave - 0.05f), new(hx, ye, r), new(-hx, ye, r), trim, 0.5f, 0.5f);
            Quad(new(hx - eave - 0.05f, ye, r), new(hx - eave - 0.05f, ye, -r), new(hx, ye, -r), new(hx, ye, r), trim, 0.5f, 0.5f);
            if (gutters)
            {
                Box(-hx, ye + 0.05f, r, hx, ye + 0.17f, r + 0.11f, trim, Side.Front | Side.Top | Side.Bottom); Box(hx, ye + 0.05f, -r, hx + 0.11f, ye + 0.17f, r, trim, Side.Right | Side.Top | Side.Bottom);
                Box(hx - eave - 0.2f, 0.1f, r - eave, hx - eave - 0.1f, ye, r - eave + 0.09f, trim, Side.Front | Side.Left | Side.Right);
            }
            // caps along the hips
            var cap = roof.Mul(0.86f); float rr = MathF.Max(rx, 0);
            Bar(new(hx, ye + th, r), new(rr, yr, 0), 0.22f, 0.07f, cap); Bar(new(hx, ye + th, -r), new(rr, yr, 0), 0.22f, 0.07f, cap);
            To = lod; Pop();
        }
        if (rx > 0.3f) { var lod = To; To &= Lod.Near; Bar(new(-rx, yr, 0), new(rx, yr, 0), 0.24f, 0.08f, roof.Mul(0.86f)); To = lod; }
        Top = MathF.Max(Top, X.Origin.Y + yr);
        Pop();
    }

    /// <summary>Single slope from the front edge (low) up to the back edge.</summary>
    void ShedRoof(float x0, float x1, float z0, float z1, float yFront, float yBack, Mat roof, Mat trim, float th = 0.16f, bool under = true)
    {
        Quad(new(x0, yFront + th, z1), new(x1, yFront + th, z1), new(x1, yBack + th, z0), new(x0, yBack + th, z0), roof);
        var lod = To; To &= Lod.Near;
        Quad(new(x0, yFront, z1), new(x1, yFront, z1), new(x1, yFront + th, z1), new(x0, yFront + th, z1), trim);
        Quad(new(x1, yFront, z1), new(x1, yBack, z0), new(x1, yBack + th, z0), new(x1, yFront + th, z1), trim); Quad(new(x0, yBack, z0), new(x0, yFront, z1), new(x0, yFront + th, z1), new(x0, yBack + th, z0), trim);
        if (under) Quad(new(x1, yFront, z1), new(x0, yFront, z1), new(x0, yBack, z0), new(x1, yBack, z0), trim, 0.5f, 0.5f); Quad(new(x1, yBack, z0), new(x0, yBack, z0), new(x0, yBack + th, z0), new(x1, yBack + th, z0), trim);
        To = lod;
    }

    /// <summary>Flat roof inside a parapet: roof skin, inner parapet faces, coping.</summary>
    void FlatRoof(Vector2[] p, float y, float parapet, Mat skin, Mat wall, Mat coping, float thick = 0.3f)
    {
        Cap(p, y, skin);
        Top = MathF.Max(Top, X.Origin.Y + y + parapet);
        if (parapet <= 0.05f) return;
        // The outer face goes to both meshes so the outline matches; the wall below ends at the roof level.
        for (int i = 0; i < p.Length; i++) { int j = (i + 1) % p.Length; Quad(new(p[i].X, y, p[i].Y), new(p[j].X, y, p[j].Y), new(p[j].X, y + parapet, p[j].Y), new(p[i].X, y + parapet, p[i].Y), wall); }
        var inner = Grow(p, -thick); var lod = To;
        for (int i = 0; i < p.Length; i++)
        {
            int j = (i + 1) % p.Length; float yt = y + parapet + 0.09f; To = lod & Lod.Near; // up to the top of the coping, or one looks through below it
            Quad(new(inner[j].X, y, inner[j].Y), new(inner[i].X, y, inner[i].Y), new(inner[i].X, yt, inner[i].Y), new(inner[j].X, yt, inner[j].Y), wall, 0.6f);
            To = lod & Lod.Far; yt = y + parapet; Quad(new(inner[j].X, y, inner[j].Y), new(inner[i].X, y, inner[i].Y), new(p[i].X, yt, p[i].Y), new(p[j].X, yt, p[j].Y), wall, 0.6f); // far away one slope is the back and the top
        }
        To = lod & Lod.Near;
        Band(p, y + parapet, y + parapet + 0.09f, 0.06f, coping, thick + 0.06f, true);
        To = lod;
    }

    /// <summary>Small gabled dormer on a slope facing +z. z is where its front wall stands, y the sill height of that wall.</summary>
    void Dormer(float cx, float z, float y, float w, float h, float pitch, float back, Mat wall, Mat roof, Mat trim, Fac style, Trim frame)
    {
        float x0 = cx - w / 2, x1 = cx + w / 2;
        Quad(new(x0, y, z), new(x1, y, z), new(x1, y + h, z), new(x0, y + h, z), wall);
        Quad(new(x1, y, z), new(x1, y, z - back), new(x1, y + h, z - back), new(x1, y + h, z), wall); Quad(new(x0, y, z - back), new(x0, y, z), new(x0, y + h, z), new(x0, y + h, z - back), wall);
        GableRoof(x0, x1, z - back, z, y + h, pitch, false, roof, trim, wall, 0.22f, 0.18f, false);
        Push(0, 0, z);
        if ((To & Lod.Far) != 0) { var s = To; To = Lod.Far; Pane(cx - w * 0.32f, y + 0.25f, cx + w * 0.32f, y + h - 0.05f, 0.04f, style, frame); To = s; }
        Window(cx, y + 0.28f, w * 0.62f, h - 0.4f, style, frame, trim); Pop();
    }

    void Chimney(float x, float z, float y0, float y1, float w, float d, uint brick)
    {
        BoxC(x, y0, z, w, y1 - y0, d, M(Tex.Brick, brick));
        var s = To; To &= Lod.Near;
        BoxC(x, y1, z, w + 0.16f, 0.14f, d + 0.16f, Conc, Side.All);
        int n = w > 0.9f || d > 0.9f ? 2 : 1; for (int i = 0; i < n; i++) Cyl(x + (w > d ? (i - (n - 1) / 2f) * 0.45f : 0), z + (w > d ? 0 : (i - (n - 1) / 2f) * 0.45f), y1 + 0.14f, y1 + 0.5f, 0.13f, 0.1f, 8, M(Tex.Plain, 0x9A5B43), true, Black);
        To = s; Top = MathF.Max(Top, X.Origin.Y + y1);
    }

    // ------------------------------------------------------------ porches, steps, railings, balconies

    /// <summary>Steps rising towards -z, top step flush with y1 at z.</summary>
    void Steps(float cx, float z, float w, float y1, Mat m, float tread = 0.3f)
    {
        var s = To; To &= Lod.Near; int n = Math.Max(1, (int)MathF.Round((y1 - Ground) / 0.17f)); float rise = (y1 - Ground) / n; Stop(cx - w / 2 - 0.15f, z is > 0 and < 3 ? 0 : z, cx + w / 2 + 0.15f, z + tread * n);
        for (int i = 0; i < n; i++) Box(cx - w / 2, 0, z, cx + w / 2, y1 - rise * i - (i == 0 ? 0.005f : 0), z + tread * (i + 1), m, Side.Front | Side.Top | Side.Left | Side.Right);
        To = s;
    }

    /// <summary>Railing from a to b with posts and balusters (drawn from both sides).</summary>
    void Railing(Vector3 a, Vector3 b, float h, Mat m, float gap = 0.32f)
    {
        var s = To; To &= Lod.Near; float len = (b - a).Length(); if (len < 0.2f) { To = s; return; }
        var up = Vector3.Up * h; Bar(a + up, b + up, 0.07f, 0.06f, m, true); Bar(a + Vector3.Up * 0.12f, b + Vector3.Up * 0.12f, 0.05f, 0.05f, m);
        int n = (int)(len / gap); var dir = (b - a) / len; var hw2 = dir * 0.02f;
        for (int i = 1; i < n; i++)
        {
            var p = a + (b - a) * ((float)i / n); var lo = p + Vector3.Up * 0.12f; var hi = p + up;
            Quad(lo - hw2, lo + hw2, hi + hw2, hi - hw2, m); Quad(lo + hw2, lo - hw2, hi - hw2, hi + hw2, m);
        }
        To = s;
    }

    /// <summary>Covered porch on a wall frame from x0 to x1, depth d, deck height y, eaves height h.</summary>
    void Porch(float x0, float x1, float d, float y, float h, Mat deck, Mat post, Mat roof, Mat trim, bool rail, float doorX, bool hip = false, float postW = 0.16f, bool brickBase = false)
    {
        Box(x0, 0, 0, x1, y, d, deck, Side.Front | Side.Left | Side.Right | Side.Top); Stop(x0, 0, x1, d); Faced(x0, x1, d, h);
        ShedRoof(x0 - 0.25f, x1 + 0.25f, 0, d + 0.3f, h, h + (d + 0.3f) * 0.3f, roof, trim);
        var s = To; To &= Lod.Near;
        Box(x0, h - 0.22f, d - 0.24f, x1, h + 0.02f, d - 0.06f, trim, Side.Front | Side.Back | Side.Bottom); // beam
        int n = Math.Max(2, (int)MathF.Round((x1 - x0) / 2.6f) + 1); float ps = (x1 - x0 - postW) / (n - 1);
        for (int i = 0; i < n; i++)
        {
            float px = x0 + postW / 2 + ps * i;
            if (MathF.Abs(px - doorX) < 0.75f && n > 2) px = doorX + (px < doorX ? -0.95f : 0.95f);
            if (brickBase) { BoxC(px, y, d - 0.2f, 0.42f, 0.8f, 0.42f, M(Tex.Brick, 0x8E5140)); BoxC(px, y + 0.8f, d - 0.2f, 0.5f, 0.07f, 0.5f, Conc); }
            BoxC(px, brickBase ? y + 0.87f : y, d - 0.15f, postW, h - y - (brickBase ? 1.05f : 0.2f), postW, post, Side.Ring);
        }
        if (rail)
        {
            float gl = MathF.Max(x0, doorX - 0.8f), gr = MathF.Min(x1, doorX + 0.8f);
            if (gl - x0 > 0.5f) Railing(new(x0 + 0.1f, y, d - 0.12f), new(gl, y, d - 0.12f), 0.92f, post); if (x1 - gr > 0.5f) Railing(new(gr, y, d - 0.12f), new(x1 - 0.1f, y, d - 0.12f), 0.92f, post);
            Railing(new(x0 + 0.08f, y, 0.1f), new(x0 + 0.08f, y, d - 0.12f), 0.92f, post); Railing(new(x1 - 0.08f, y, 0.1f), new(x1 - 0.08f, y, d - 0.12f), 0.92f, post);
        }
        Steps(doorX, d, 1.5f, y, deck.Tex == Tex.Plank ? deck : Conc); To = s; Hang(Haunt.Porch, x0, 0.1f, x1, d - 0.12f, y, rail ? 0.92f : 0);
    }

    /// <summary>Balcony in a wall frame: slab and a solid or glass front. Near mesh only.</summary>
    void Balcony(float cx, float y, float w, float d, Mat slab, Mat front, bool glass, float railH = 1.05f)
    {
        var s = To; To &= Lod.Near; float x0 = cx - w / 2, x1 = cx + w / 2;
        Box(x0, y - 0.2f, 0, x1, y, d, slab, Side.Open & ~Side.Back | Side.Bottom);
        var f = glass ? Glass.Facade(Fac.WinDark, Trim.Grey) : front;
        if (glass)
        {
            var g = M(Tex.Plain, 0x8FA9A8); g.Kind = Kind.Surface;
            Box(x0 + 0.04f, y + 0.06f, d - 0.04f, x1 - 0.04f, y + railH, d - 0.04f, g, Side.Front | Side.Back); Box(x0 + 0.04f, y + 0.06f, 0, x0 + 0.04f, y + railH, d - 0.04f, g, Side.Left | Side.Right); Box(x1 - 0.04f, y + 0.06f, 0, x1 - 0.04f, y + railH, d - 0.04f, g, Side.Left | Side.Right);
            Box(x0, y + railH, d - 0.08f, x1, y + railH + 0.05f, d, Steel);
        }
        else
        {
            Box(x0, y, d - 0.09f, x1, y + railH, d, f); Box(x0, y, 0, x0 + 0.09f, y + railH, d - 0.09f, f, Side.Left | Side.Right | Side.Top); Box(x1 - 0.09f, y, 0, x1, y + railH, d - 0.09f, f, Side.Left | Side.Right | Side.Top);
        }
        To = s; Hang(Haunt.Balcony, x0, 0.05f, x1, d - 0.05f, y, railH);
    }

    /// <summary>A stack of balconies over many floors; the far mesh gets one column with a balcony pattern.</summary>
    void BalconyStack(float cx, float w, float d, float y0, float fh, int floors, Mat slab, Mat front, bool glass, Mat farRail)
    {
        for (int f = 0; f < floors; f++) Balcony(cx, y0 + f * fh, w, d, slab, front, glass);
        var s = To; To &= Lod.Far; if (To != 0)
        {
            var m = farRail.Facade(Fac.BalconyFar, Trim.Grey); m.Bay = w; m.Floor = fh; float x0 = cx - w / 2, x1 = cx + w / 2, y1 = y0 + floors * fh - fh + 1.05f, g1 = floors - 1 + 1.05f / fh;
            Quad(new(x0, y0 - 0.2f, d), new(x1, y0 - 0.2f, d), new(x1, y1, d), new(x0, y1, d), m, new(0, 0), new(1, g1), 0);
            m.Bay = d; Quad(new(x1, y0 - 0.2f, d), new(x1, y0 - 0.2f, 0), new(x1, y1, 0), new(x1, y1, d), m, new(0, 0), new(1, g1), 0); Quad(new(x0, y0 - 0.2f, 0), new(x0, y0 - 0.2f, d), new(x0, y1, d), new(x0, y1, 0), m, new(0, 0), new(1, g1), 0);
        }
        To = s;
    }

    void Awning(float x0, float x1, float y, float d, uint col, bool striped, float drop = 0.75f)
    {
        var s = To; To &= Lod.Near; var m = M(striped ? Tex.Stripe : Tex.Plain, col, true);
        Quad(new(x0, y - drop, d), new(x1, y - drop, d), new(x1, y, 0.02f), new(x0, y, 0.02f), m); Quad(new(x1, y - drop, d), new(x0, y - drop, d), new(x0, y, 0.02f), new(x1, y, 0.02f), m.Mul(0.75f), 0.6f, 0.4f);
        Quad(new(x0, y - drop - 0.25f, d), new(x1, y - drop - 0.25f, d), new(x1, y - drop, d), new(x0, y - drop, d), m); Quad(new(x1, y - drop - 0.25f, d - 0.01f), new(x0, y - drop - 0.25f, d - 0.01f), new(x0, y - drop, d - 0.01f), new(x1, y - drop, d - 0.01f), m.Mul(0.75f));
        Tri(new(x0, y - drop, 0), new(x0, y - drop, d), new(x0, y, 0.02f), m); Tri(new(x1, y - drop, d), new(x1, y - drop, 0), new(x1, y, 0.02f), m);
        To = s;
    }


    // ------------------------------------------------------------ on the roof (pivot set per item)

    void AcUnit(float x, float y, float z, float w = 1.6f, float h = 1.1f, float d = 1.2f)
    {
        var s = Save(); To &= Lod.Near; if (_fit == Fit.Warp) Rigid(x, z, Fit.RigidTop); var m = M(Tex.Panel, 0xA9ACAA);
        BoxC(x, y + 0.18f, z, w, h, d, m); BoxC(x, y, z, w * 0.8f, 0.18f, d * 0.8f, DarkSteel, Side.Ring);
        Cyl(x - w * 0.2f, z, y + 0.18f + h, y + 0.3f + h, d * 0.32f, d * 0.32f, 10, DarkSteel, true, Black);
        if (w > 2f) Cyl(x + w * 0.22f, z, y + 0.18f + h, y + 0.3f + h, d * 0.32f, d * 0.32f, 10, DarkSteel, true, Black);
        Load(s);
    }
    void Vent(float x, float y, float z, float h = 0.7f)
    {
        var s = Save(); To &= Lod.Near; if (_fit == Fit.Warp) Rigid(x, z, Fit.RigidTop); Cyl(x, z, y, y + h, 0.12f, 0.12f, 6, Steel); Cyl(x, z, y + h, y + h + 0.14f, 0.2f, 0.1f, 6, Steel); Load(s);
    }
    void WaterTank(float x, float y, float z, float r = 1.5f, float h = 2.8f)
    {
        var s = Save(); if (_fit == Fit.Warp) Rigid(x, z, Fit.RigidTop); To &= Lod.Near;
        for (int i = 0; i < 4; i++) BoxC(x + (i % 2 * 2 - 1) * r * 0.62f, y, z + (i / 2 * 2 - 1) * r * 0.62f, 0.16f, 2.2f, 0.16f, DarkSteel, Side.Ring);
        BoxC(x, y + 2.2f, z, r * 1.8f, 0.15f, r * 1.8f, DarkSteel, Side.All);
        Load(s); s = Save(); if (_fit == Fit.Warp) Rigid(x, z, Fit.RigidTop);
        Cyl(x, z, y + 2.35f, y + 2.35f + h, r, r * 0.97f, 14, M(Tex.Plank, 0x6C5D50), false); Cyl(x, z, y + 2.35f + h, y + 2.35f + h + r * 0.62f, r * 1.08f, 0.02f, 14, M(Tex.SeamRoof, 0x6B6A66), false);
        Load(s); Top = MathF.Max(Top, y + 5.2f + r * 0.6f);
    }
    /// <summary>Stair or lift house standing on a roof.</summary>
    void LiftHouse(float x, float y, float z, float w, float h, float d, Mat m)
    {
        var s = Save(); if (_fit == Fit.Warp) Rigid(x, z, Fit.RigidTop);
        BoxC(x, y, z, w, h, d, m, Side.Ring | Side.Top, Roofing); To &= Lod.Near;
        BoxC(x, y + h, z, w + 0.3f, 0.14f, d + 0.3f, Conc, Side.All); Push(x, y, z + d / 2); Door(-w * 0.2f, 0.05f, 0.95f, 2.05f, 0x5D6468, DarkSteel); Pop();
        Box(x + w * 0.1f, y + h * 0.55f, z + d / 2, x + w * 0.38f, y + h * 0.8f, z + d / 2 + 0.05f, DarkSteel, Side.Front | Side.Top | Side.Left | Side.Right);
        Load(s); Top = MathF.Max(Top, y + h);
    }
    void Mast(float x, float y, float z, float h, bool beacon = true)
    {
        var s = Save(); if (_fit == Fit.Warp) Rigid(x, z, Fit.RigidTop); Cyl(x, z, y, y + h, 0.14f, 0.05f, 5, Steel); To &= Lod.Near;
        BoxC(x, y + h * 0.62f, z, 1.3f, 0.06f, 0.06f, Steel, Side.All); BoxC(x, y + h * 0.75f, z, 0.06f, 0.06f, 1.0f, Steel, Side.All);
        if (beacon) Dome(x, y + h, z, 0.22f, 1, 6, 2, RedBeacon, -0.8f); Load(s); Top = MathF.Max(Top, y + h);
    }
    void Helipad(float x, float y, float z, float r)
    {
        var s = Save(); if (_fit == Fit.Warp) Rigid(x, z, Fit.RigidTop); Cyl(x, z, y + 0.6f, y + 0.95f, r, r, 24, ConcDark, true, M(Tex.Concrete, 0x6E7072)); To &= Lod.Near;
        for (int i = 0; i < 6; i++) { float a = i * MathF.Tau / 6; BoxC(x + MathF.Sin(a) * r * 0.7f, y, z + MathF.Cos(a) * r * 0.7f, 0.25f, 0.6f, 0.25f, DarkSteel, Side.Ring); }
        Ring(x, z, y + 0.97f, r * 0.72f, r * 0.8f, 24, M(Tex.Plain, 0xD6D6D2)); var w = M(Tex.Plain, 0xD6D6D2); float k = r * 0.32f;
        Flat(x - k, z - k * 1.2f, x - k * 0.6f, z + k * 1.2f, y + 0.97f, w); Flat(x + k * 0.6f, z - k * 1.2f, x + k, z + k * 1.2f, y + 0.97f, w); Flat(x - k * 0.6f, z - k * 0.2f, x + k * 0.6f, z + k * 0.2f, y + 0.97f, w);
        for (int i = 0; i < 8; i++) { float a = i * MathF.Tau / 8; BoxC(x + MathF.Sin(a) * r * 0.94f, y + 0.95f, z + MathF.Cos(a) * r * 0.94f, 0.18f, 0.12f, 0.18f, LampCold); }
        Load(s); Top = MathF.Max(Top, y + 1.2f);
    }
    /// <summary>Flat ring facing up.</summary>
    void Ring(float x, float z, float y, float r0, float r1, int seg, Mat m, float from = 0, float sweep = MathF.Tau)
    {
        for (int i = 0; i < seg; i++)
        {
            float a = from + sweep * i / seg, b = from + sweep * (i + 1) / seg; Vector3 P(float t, float r) => new(x + MathF.Sin(t) * r, y, z + MathF.Cos(t) * r);
            if (r0 < 0.01f) Tri(P(a, r1), P(b, r1), P(a, 0), m); else Quad(P(a, r1), P(b, r1), P(b, r0), P(a, r0), m);
        }
    }
    void Disc(float x, float z, float y, float r, int seg, Mat m)
    {
        Span<Vector3> p = stackalloc Vector3[seg]; for (int i = 0; i < seg; i++) { float a = MathF.Tau * i / seg; p[i] = new(x + MathF.Sin(a) * r, y, z + MathF.Cos(a) * r); }
        Poly(p, m);
    }

    /// <summary>Scatter plant on a flat roof: lift house, air handling, ducts, vents.</summary>
    void RoofClutter(float x0, float z0, float x1, float z1, float y, int amount, Mat wall, bool lift = true)
    {
        float w = x1 - x0, d = z1 - z0; if (w < 4 || d < 4) { Vent((x0 + x1) / 2, y, (z0 + z1) / 2); return; }
        if (lift) { float lw = MathF.Min(w * 0.4f, R.F(3.2f, 4.4f)), ld = MathF.Min(d * 0.45f, R.F(3f, 4f)); LiftHouse(Mathf.Lerp(x0 + lw / 2 + 1, x1 - lw / 2 - 1, R.F()), y, z0 + ld / 2 + 1f, lw, 2.8f, ld, wall); }
        for (int i = 0; i < amount; i++)
        {
            float x = R.F(x0 + 1.3f, x1 - 1.3f), z = R.F((z0 + z1) / 2, z1 - 1.2f);
            if (R.Chance(0.6f)) AcUnit(x, y, z, R.F(1.3f, 2.6f), R.F(0.9f, 1.4f), R.F(1.1f, 1.5f)); else Vent(x, y, z, R.F(0.5f, 1.1f));
        }
        if (amount > 2 && w > 8)
        {
            var s = Save(); To &= Lod.Near; float dz = R.F(z0 + d * 0.45f, z1 - 1.5f), a = x0 + w * 0.2f, b = x1 - w * 0.2f; Rigid((a + b) / 2, dz, Fit.RigidTop);
            Box(a, y + 0.35f, dz - 0.3f, b, y + 0.9f, dz + 0.3f, Galv.Tint(0xA9ADAE)); for (float q = a + 0.5f; q < b; q += 2.2f) BoxC(q, y, dz, 0.1f, 0.35f, 0.5f, DarkSteel, Side.Ring); Load(s);
        }
    }

    // ------------------------------------------------------------ grounds

    /// <summary>The whole lot surface plus a skirt that hides uneven ground at the edges.</summary>
    void Base(Mat ground, uint skirt = 0x8F8B82)
    {
        bool snug = _snug; _snug = false; Warped(); Flat(-hw, -hd, hw, hd, Ground, ground); var m = M(Tex.Concrete, skirt);
        Box(-hw, -16, -hd, hw, Ground, hd, m, Side.Ring); /* deep enough for a neighbor on the next terrace */ _snug = snug; _lawn = ground.Kind == Kind.Lawn; if (snug && !_lawn) SideLawns(-hd, hd);
    }
    void Pave(float x0, float z0, float x1, float z1, Mat m, float y = 0.075f, float ao = 1) { Flat(x0, z0, x1, z1, y, m, ao); if (m.Tex != Tex.Grass) Mouth(x0, x1, z1); }

    /// <summary>Strip from the road (warped) to a rigid object, so paths still meet doors on bent lots.</summary>
    void Path(float x0, float x1, float zRoad, float xh0, float xh1, float zHouse, Vector2 pivot, Mat m, float y = 0.08f)
    {
        Mouth(x0, x1, zRoad); var n = Vector3.Up; Span<Vector3> p = stackalloc[] { new(x0, y, zRoad), new Vector3(x1, y, zRoad), new(xh1, y, zHouse), new(xh0, y, zHouse) };
        for (int l = 0; l < 2; l++)
        {
            if ((To & (Lod)(1 << l)) == 0) continue;
            var buf = l == 0 ? Near : Far; int i0 = buf.Verts;
            for (int i = 0; i < 4; i++) { if (i < 2) Warped(); else Rigid(pivot.X, pivot.Y); Vert(buf, X * p[i], n, new Vector2(p[i].X, -p[i].Z), default, m, 1, 0); }
            if ((x1 - x0) * (zRoad - zHouse) < 0) { buf.Tri(i0, i0 + 2, i0 + 1); buf.Tri(i0, i0 + 3, i0 + 2); } else { buf.Tri(i0, i0 + 1, i0 + 2); buf.Tri(i0, i0 + 2, i0 + 3); }
        }
        Warped();
    }

    /// <summary>Painted parking bays. Bays run along z (cars point along z) unless alongX. Records parking spots.</summary>
    void Bays(float x0, float z0, float x1, float z1, bool alongX, int dir, float bayW = 2.6f, bool lines = true, Mat? ground = null)
    {
        float len = alongX ? z1 - z0 : x1 - x0, dep = alongX ? x1 - x0 : z1 - z0; int n = Math.Max(1, (int)(len / bayW));
        var m = (ground ?? Tarmac).As(Kind.Parking, 0).WithTrim(Trim.PaintWhite); m.Bay = len / n; m.Floor = dep; int near = Near.Verts, far = Far.Verts;
        if (alongX) Quad(new(x1, 0.085f, z1), new(x1, 0.085f, z0), new(x0, 0.085f, z0), new(x0, 0.085f, z1), m, new(0, 0), new(n, 1), n);
        else Quad(new(x0, 0.085f, z1), new(x1, 0.085f, z1), new(x1, 0.085f, z0), new(x0, 0.085f, z0), m, new(0, 0), new(n, 1), n);
        Note(Stay.Bays, near, far, x0, z0, x1, z1, alongX, dir, bayW, n); bool row = Level(out _);
        for (int i = 0; i < n; i++)
        {
            float t = (i + 0.5f) / n; var p = alongX ? new Vector3((x0 + x1) / 2, 0.085f, Mathf.Lerp(z1, z0, t)) : new Vector3(Mathf.Lerp(x0, x1, t), 0.085f, (z0 + z1) / 2);
            var s = new ParkingSpot(X * p, X.Basis * (alongX ? new Vector3(dir, 0, 0) : new Vector3(0, 0, dir))); if (row) Spots.Add(s); else Put(s);
        }
    }

    /// <summary>Clipped hedge with a slightly uneven outline.</summary>
    void Hedge(float ax, float az, float bx, float bz, float w, float h, uint col = 0x47592C)
    {
        Fenced(az, bz); var s = Save(); To &= Lod.Near; _prop = true; int from = Near.Verts; var a = new Vector3(ax, 0, az); var b = new Vector3(bx, 0, bz); float len = (b - a).Length(); if (len < 0.3f) { Load(s); return; }
        int n = Math.Max(1, (int)(len / 1.4f)); var f = (b - a) / len; var r = f.Cross(Vector3.Up); var m = M(Tex.Leaves, col);
        Span<Vector2> prof = stackalloc Vector2[] { new(-0.5f, 0.02f), new(-0.52f, 0.72f), new(-0.3f, 1f), new(0.3f, 1f), new(0.52f, 0.72f), new(0.5f, 0.02f) };
        Span<Vector3> prev = stackalloc Vector3[6], cur = stackalloc Vector3[6], e = stackalloc Vector3[6];
        for (int i = 0; i <= n; i++)
        {
            var c = a + f * (len * i / n);
            for (int k = 0; k < 6; k++) { float j = k == 0 || k == 5 ? 0 : R.F(-0.05f, 0.05f); cur[k] = c + r * (-prof[k].X * w + j) + Vector3.Up * (prof[k].Y * h + j); }
            if (i > 0) for (int k = 0; k < 5; k++) Quad(prev[k], cur[k], cur[k + 1], prev[k + 1], m, k == 0 ? 0.6f : 1, 1);
            else Poly(cur, m);
            if (i == n) { for (int k = 0; k < 6; k++) e[k] = cur[5 - k]; Poly(e, m); }
            cur.CopyTo(prev);
        }
        Note(Stay.Line, from, 0, ax, az, bx, bz); Load(s);
    }

    /// <summary>Low leafy mound, optionally with a flower tint.</summary>
    void Shrub(float x, float z, float r, float h, uint col = 0x4C6130)
    {
        var s = Save(); To &= Lod.Near; _prop = true; Push(x, 0.05f, z, R.F(0, 60)); Dome(0, 0, 0, r, h / r, 8, 3, M(Tex.Leaves, col)); Pop(); Load(s);
    }

    void FenceWood(float ax, float az, float bx, float bz, float h, uint col, float baseY = 0)
    {
        Fenced(az, bz); var s = Save(); To &= Lod.Near; _prop = true; int from = Near.Verts; var a = new Vector3(ax, 0, az); var b = new Vector3(bx, 0, bz); float len = (b - a).Length(); if (len < 0.3f) { Load(s); return; }
        Push(OnWall(a, b)); var m = M(Tex.Plank, col, true); int n = Math.Max(1, (int)MathF.Round(len / 2.4f));
        Box(0, 0.06f, -0.03f, len, h, 0.03f, m, Side.Front | Side.Back | Side.Top, m, 0.7f);
        for (int i = 0; i <= n; i++) BoxC(len * i / n, 0, 0, 0.12f, h + 0.08f, 0.12f, m.Mul(0.9f));
        Pop(); Note(Stay.Line, from, 0, ax, az, bx, bz); Load(s);
    }
    void FencePicket(float ax, float az, float bx, float bz, uint col = 0xD8D5CC)
    {
        Fenced(az, bz); var s = Save(); To &= Lod.Near; _prop = true; var a = new Vector3(ax, 0, az); var b = new Vector3(bx, 0, bz); float len = (b - a).Length(); if (len < 0.5f) { Load(s); return; }
        Push(OnWall(a, b)); var m = M(Tex.Plain, col); int n = (int)(len / 0.2f);
        Box(0, 0.25f, -0.02f, len, 0.33f, 0.02f, m, Side.Front | Side.Back | Side.Top); Box(0, 0.68f, -0.02f, len, 0.76f, 0.02f, m, Side.Front | Side.Back | Side.Top);
        for (int i = 0; i < n; i++) { float x = (i + 0.5f) * len / n; Quad(new(x - 0.045f, 0.08f, 0.03f), new(x + 0.045f, 0.08f, 0.03f), new(x + 0.045f, 0.95f, 0.03f), new(x - 0.045f, 0.95f, 0.03f), m); Quad(new(x + 0.045f, 0.08f, 0.03f), new(x - 0.045f, 0.08f, 0.03f), new(x - 0.045f, 0.95f, 0.03f), new(x + 0.045f, 0.95f, 0.03f), m); }
        Pop(); Load(s);
    }
    /// <summary>Steel mesh fence drawn as posts, rails and sparse uprights.</summary>
    void FenceSteel(float ax, float az, float bx, float bz, float h, uint col = 0x6E7476, float gap = 0.45f)
    {
        Fenced(az, bz); var s = Save(); To &= Lod.Near; _prop = true; var a = new Vector3(ax, 0, az); var b = new Vector3(bx, 0, bz); float len = (b - a).Length(); if (len < 0.5f) { Load(s); return; }
        Push(OnWall(a, b)); var m = M(Tex.Plain, col); int n = Math.Max(1, (int)MathF.Round(len / 3f));
        Box(0, h - 0.06f, -0.025f, len, h, 0.025f, m, Side.Front | Side.Back | Side.Top); Box(0, 0.15f, -0.025f, len, 0.2f, 0.025f, m, Side.Front | Side.Back | Side.Top);
        for (int i = 0; i <= n; i++) BoxC(len * i / n, 0, 0, 0.08f, h + 0.05f, 0.08f, m);
        int k = Math.Min(90, (int)(len / gap)); for (int i = 0; i < k; i++) { float x = (i + 0.5f) * len / k; Quad(new(x - 0.014f, 0.2f, 0), new(x + 0.014f, 0.2f, 0), new(x + 0.014f, h, 0), new(x - 0.014f, h, 0), m); Quad(new(x + 0.014f, 0.2f, 0), new(x - 0.014f, 0.2f, 0), new(x - 0.014f, h, 0), new(x + 0.014f, h, 0), m); }
        Pop(); Load(s);
    }
    /// <summary>Low masonry wall with a coping.</summary>
    void GardenWall(float ax, float az, float bx, float bz, float h, Mat m, Mat coping, float t = 0.24f)
    {
        Fenced(az, bz); var s = Save(); To &= Lod.Near; _prop = true; int from = Near.Verts; var a = new Vector3(ax, 0, az); var b = new Vector3(bx, 0, bz); float len = (b - a).Length(); if (len < 0.3f) { Load(s); return; }
        Push(OnWall(a, b)); Box(0, 0, -t / 2, len, h, t / 2, m, Side.Ring); Box(-0.04f, h, -t / 2 - 0.04f, len + 0.04f, h + 0.07f, t / 2 + 0.04f, coping, Side.All); Pop(); Note(Stay.Line, from, 0, ax, az, bx, bz); Load(s);
    }

    void Prop(float x, float z, float yaw, Action build)
    {
        var s = Save(); To &= Lod.Near; _prop = true; Rigid(x, z); Push(x, Ground, z, yaw); build(); Pop(); Load(s);
    }
    void Bench(float x, float z, float yaw) => Prop(x, z, yaw, () =>
    {
        for (int i = 0; i < 3; i++) Box(-0.8f, 0.42f, -0.22f + i * 0.15f, 0.8f, 0.46f, -0.1f + i * 0.15f, Timber, Side.All); for (int i = 0; i < 2; i++) Box(-0.8f, 0.58f + i * 0.16f, -0.28f, 0.8f, 0.7f + i * 0.16f, -0.24f, Timber, Side.All);
        BoxC(-0.6f, 0, -0.03f, 0.06f, 0.42f, 0.4f, Black, Side.Ring); BoxC(0.6f, 0, -0.03f, 0.06f, 0.42f, 0.4f, Black, Side.Ring); BoxC(-0.6f, 0.42f, -0.29f, 0.05f, 0.5f, 0.05f, Black, Side.Ring); BoxC(0.6f, 0.42f, -0.29f, 0.05f, 0.5f, 0.05f, Black, Side.Ring); Sit(-0.36f, -0.08f, 0); Sit(0.36f, -0.08f, 0, true);
    });
    void Bin(float x, float z, uint col = 0x3C4A42) => Prop(x, z, R.F(-12, 12), () => { BoxC(0, 0.06f, 0, 0.52f, 0.92f, 0.6f, M(Tex.Plain, col)); BoxC(0, 0.98f, 0.02f, 0.58f, 0.07f, 0.68f, M(Tex.Plain, col).Mul(0.8f), Side.All); });
    void Dumpster(float x, float z, float yaw, uint col = 0x3E5C46) => Prop(x, z, yaw, () =>
    {
        var m = M(Tex.MetalRib, col, true); BoxC(0, 0.15f, 0, 1.9f, 1.05f, 1.2f, m); Quad(new(-1f, 1.2f, 0.66f), new(1f, 1.2f, 0.66f), new(1f, 1.42f, -0.62f), new(-1f, 1.42f, -0.62f), Black); BoxC(0, 1.1f, 0, 2.0f, 0.1f, 1.3f, m.Mul(0.8f), Side.Ring);
        Tri(new(1f, 1.2f, 0.66f), new(1f, 1.2f, -0.62f), new(1f, 1.42f, -0.62f), Black); Tri(new(-1f, 1.2f, -0.62f), new(-1f, 1.2f, 0.66f), new(-1f, 1.42f, -0.62f), Black);
    });
    /// <summary>Post lamp with a soft pool of light on the ground.</summary>
    void LampPost(float x, float z, float h = 4.2f, bool twin = false, uint col = 0x2E3234)
    {
        Prop(x, z, 0, () =>
        {
            var m = M(Tex.Plain, col); Cyl(0, 0, 0, 0.5f, 0.11f, 0.09f, 6, m, false); Cyl(0, 0, 0.5f, h, 0.06f, 0.045f, 6, m, false);
            if (twin) { BoxC(0, h, 0, 2.4f, 0.07f, 0.07f, m, Side.All); BoxC(-1.1f, h - 0.02f, 0, 0.6f, 0.12f, 0.26f, m); BoxC(1.1f, h - 0.02f, 0, 0.6f, 0.12f, 0.26f, m); BoxC(-1.1f, h - 0.05f, 0, 0.5f, 0.03f, 0.2f, LampGlow, Side.All); BoxC(1.1f, h - 0.05f, 0, 0.5f, 0.03f, 0.2f, LampGlow, Side.All); }
            else { Cyl(0, 0, h, h + 0.38f, 0.1f, 0.17f, 6, LampGlow, false); Cyl(0, 0, h + 0.38f, h + 0.56f, 0.26f, 0.03f, 6, m, false); }
        }); LampAt(x, z);
    }
    void Flagpole(float x, float z, float h, uint col) => Prop(x, z, 0, () =>
    {
        Cyl(0, 0, 0, h, 0.07f, 0.04f, 6, White, false); Dome(0, h, 0, 0.1f, 1, 6, 2, M(Tex.Plain, 0xC9A24A), -1); var m = M(Tex.Plain, col);
        Span<float> wave = stackalloc float[] { 0, 0.12f, -0.02f, 0.1f }; for (int i = 0; i < 3; i++) { float a = 0.05f + i * 0.6f, b = a + 0.6f; Quad(new(a, h - 1.35f, wave[i]), new(b, h - 1.4f, wave[i + 1]), new(b, h - 0.2f, wave[i + 1]), new(a, h - 0.15f, wave[i]), m); Quad(new(b, h - 1.4f, wave[i + 1]), new(a, h - 1.35f, wave[i]), new(a, h - 0.15f, wave[i]), new(b, h - 0.2f, wave[i + 1]), m); }
    });
    void Planter(float x, float z, float w, float d, uint col = 0x9A968C) { var s = Save(); To &= Lod.Near; _prop = true; Rigid(x, z); BoxC(x, 0.05f, z, w, 0.5f, d, M(Tex.Concrete, col), Side.NoBottom, Bark); float n = MathF.Max(1, MathF.Round(w / 0.8f)); for (int i = 0; i < n; i++) { Push(x + (i + 0.5f - n / 2) * w / n, 0.5f, z, R.F(0, 60)); Dome(0, 0, 0, MathF.Min(0.45f, d * 0.6f), 1.1f, 6, 2, M(Tex.Leaves, R.Pick<uint>(0x4C6130, 0x5A6E34, 0x3F5530))); Pop(); } Load(s); }
    void TableSet(float x, float z, bool parasol, uint col) => Prop(x, z, R.F(0, 90), () =>
    {
        Cyl(0, 0, 0.7f, 0.74f, 0.45f, 0.45f, 8, OffWhite); Cyl(0, 0, 0, 0.7f, 0.04f, 0.04f, 4, DarkSteel, false);
        for (int i = 0; i < 3; i++) { float a = i * 2.1f; Push(MathF.Sin(a) * 0.85f, 0, MathF.Cos(a) * 0.85f, Mathf.RadToDeg(a)); BoxC(0, 0.4f, 0, 0.42f, 0.05f, 0.42f, DarkTimber, Side.All); BoxC(0, 0.45f, 0.19f, 0.42f, 0.42f, 0.04f, DarkTimber, Side.NoBottom); BoxC(-0.17f, 0, 0, 0.04f, 0.4f, 0.36f, DarkSteel, Side.Ring); BoxC(0.17f, 0, 0, 0.04f, 0.4f, 0.36f, DarkSteel, Side.Ring); Sit(0, 0.02f, 180, i > 0); Pop(); }
        if (parasol) { Cyl(0, 0, 0.74f, 2.5f, 0.025f, 0.025f, 4, OffWhite, false); var m = M(Tex.Plain, col, true); Cyl(0, 0, 2.1f, 2.6f, 1.35f, 0.02f, 8, m, false); Cyl(0, 0, 2.09f, 2.1f, 1.34f, 1.35f, 8, m.Mul(0.6f), false); }
    });
    void Shed(float x, float z, float yaw, float w, float d, uint col) => Prop(x, z, yaw, () =>
    {
        var m = M(Tex.Plank, col, true); Box(-w / 2, 0, -d / 2, w / 2, 1.9f, d / 2, m, Side.Ring); GableRoof(-w / 2, w / 2, -d / 2, d / 2, 1.9f, 0.5f, false, M(Tex.Shingle, 0x4C4B4B), m.Mul(0.8f), m, 0.15f, 0.15f, false);
        Push(0, 0, d / 2); Decal(new(-0.45f, 0.05f, 0.02f), new(0.45f, 0.05f, 0.02f), new(0.45f, 1.8f, 0.02f), new(-0.45f, 1.8f, 0.02f), M(Tex.Door, col, true).Mul(0.8f)); Pop();
    });
    void Mailbox(float x, float z) => Prop(x, z, 0, () => { BoxC(0, 0, 0, 0.09f, 1.0f, 0.09f, Timber, Side.Ring); BoxC(0, 1.0f, 0, 0.2f, 0.24f, 0.46f, M(Tex.Plain, R.Pick<uint>(0x2A2D30, 0xC9C6BD, 0x7E2B24)), Side.All); });
    void BikeRack(float x, float z, float yaw, int n = 5) => Prop(x, z, yaw, () => { for (int i = 0; i < n; i++) { float p = (i - (n - 1) / 2f) * 0.7f; Bar(new(p, 0, -0.35f), new(p, 0.8f, -0.35f), 0.05f, 0.05f, Steel); Bar(new(p, 0, 0.35f), new(p, 0.8f, 0.35f), 0.05f, 0.05f, Steel); Bar(new(p, 0.8f, -0.37f), new(p, 0.8f, 0.37f), 0.05f, 0.05f, Steel); } });
    void Bollards(float x0, float x1, float z, float gap = 1.8f) { for (float x = x0; x <= x1 + 0.01f; x += gap) { float q = x; Prop(q, z, 0, () => { Cyl(0, 0, 0, 0.9f, 0.08f, 0.08f, 6, DarkSteel); Cyl(0, 0, 0.72f, 0.8f, 0.084f, 0.084f, 6, LampGlow, false); }); } }

    // ------------------------------------------------------------ trees

    void TreeOf(float x, float z, float h, int kind) { x += _shift; if (MathF.Abs(x) < _lotW / 2 - 0.4f && MathF.Abs(z) < hd - 0.4f) { Trees.Add(new TreeInst { X = x, Z = z, Height = h, Rot = R.F(0, MathF.Tau), Kind = (byte)kind }); Hugs.Add(_snug); } }
    /// <summary>A garden or street tree with a species that suits its size.</summary>
    void Tree(float x, float z, float hMin, float hMax) => TreeOf(x, z, R.F(hMin, hMax), R.Chance(0.12f) ? 3 : R.I(3));
}
