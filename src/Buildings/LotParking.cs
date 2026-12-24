using System;
using System.Collections.Generic;
using Godot;

namespace CityGame;

// Public car parks: pocket lot, surface lot, solar lot and multi-storey garage, plus the small parts the stations share with them.
sealed partial class Lot
{
    const float BayW = 2.6f, BayL = 5.2f;
    const uint ParkBlue = 0x1D549E;
    static readonly Mat Kerb = M(Tex.Concrete, 0xA6A39A), PaintW = M(Tex.Plain, 0xD0D0CB);
    /// <summary>Lamps that light level surfaces around them at night: place, reach, strength. Applied by Shine.</summary>
    readonly List<(Vector3 at, float r, float s)> _pools = new();

    // ------------------------------------------------------------ ground

    /// <summary>Level surface split into tiles, so that lamps can light it softly (see Shine).</summary>
    void Tiles(float x0, float z0, float x1, float z1, Mat m, float y = 0.075f, float step = 3.5f, float ao = 1)
    {
        for (int l = 0; l < 2; l++)
        {
            if ((To & (Lod)(1 << l)) == 0) continue;
            var buf = l == 0 ? Near : Far; float s = l == 0 ? step : step * 2.6f; int nx = Math.Max(1, (int)MathF.Round((x1 - x0) / s)), nz = Math.Max(1, (int)MathF.Round((z1 - z0) / s)), i0 = buf.Verts;
            for (int j = 0; j <= nz; j++) for (int i = 0; i <= nx; i++) { var p = X * new Vector3(Mathf.Lerp(x0, x1, (float)i / nx), y, Mathf.Lerp(z0, z1, (float)j / nz)); Vert(buf, p, Vector3.Up, new Vector2(p.X, -p.Z), default, m, ao, 0); }
            for (int j = 0; j < nz; j++) for (int i = 0; i < nx; i++) { int a = i0 + j * (nx + 1) + i, b = a + nx + 1; buf.Tri(b, b + 1, a + 1); buf.Tri(b, a + 1, a); }
        }
    }

    /// <summary>n painted bays side by side from x0, cars along z with their nose towards dir. Adds the parking spots.</summary>
    void Stalls(float x0, float z0, int n, int dir, Mat? ground = null, bool stops = false, bool record = true, float ao = 1)
    {
        var m = (ground ?? Tarmac).As(Kind.Parking).WithTrim(Trim.PaintWhite); m.Bay = BayW; m.Floor = BayL; const float y = 0.085f;
        for (int l = 0; l < 2; l++)
        {
            if ((To & (Lod)(1 << l)) == 0) continue;
            var buf = l == 0 ? Near : Far; int step = l == 0 ? 1 : 4, rows = l == 0 ? 2 : 1;
            for (int i = 0; i < n; i += step) for (int r = 0; r < rows; r++)
                {
                    int e = Math.Min(n, i + step), i0 = buf.Verts; float g0 = (float)r / rows, g1 = (r + 1f) / rows;
                    void V(float bay, float g) { var p = X * new Vector3(x0 + bay * BayW, y, z0 + BayL * (1 - g)); Vert(buf, p, Vector3.Up, new Vector2(p.X, -p.Z), new Vector2(bay, g), m, ao, 0); }
                    V(i, g0); V(e, g0); V(e, g1); V(i, g1); buf.Tri(i0, i0 + 1, i0 + 2); buf.Tri(i0, i0 + 2, i0 + 3);
                }
        }
        var s = To; To &= Lod.Near;
        for (int i = 0; i < n; i++)
        {
            float cx = x0 + (i + 0.5f) * BayW; if (record) Put(new ParkingSpot(X * new Vector3(cx, y, z0 + BayL / 2), X.Basis * new Vector3(0, 0, dir)));
            if (stops) BoxC(cx, y, z0 + (dir > 0 ? BayL - 0.52f : 0.52f), 1.7f, 0.12f, 0.17f, M(Tex.Concrete, 0xB4B1A6));
        }
        To = s;
    }

    /// <summary>Two wide accessible bays with a hatched strip between them; takes the room of three bays.</summary>
    void AccessBays(float x0, float z0, int dir, Mat? ground = null, bool record = true)
    {
        Pave(x0, z0, x0 + 3 * BayW, z0 + BayL, ground ?? Tarmac, 0.084f); var s = To; To &= Lod.Near; float a = x0 + 3.1f, b = x0 + 4.7f, e = x0 + 3 * BayW; Hatch(a, z0, b, z0 + BayL);
        Line(x0, z0, x0, z0 + BayL, 0.1f, 0x5C93D6, 0.09f); Line(e, z0, e, z0 + BayL, 0.1f, 0x5C93D6, 0.09f);
        for (int i = 0; i < 2; i++)
        {
            float cx = i == 0 ? (x0 + a) / 2 : (b + e) / 2; Access(cx, z0 + (dir > 0 ? 1.5f : BayL - 1.5f), dir > 0 ? 180 : 0); if (record) Put(new ParkingSpot(X * new Vector3(cx, 0.085f, z0 + BayL / 2), X.Basis * new Vector3(0, 0, dir)));
            BoxC(cx, 0.085f, z0 + (dir > 0 ? BayL - 0.52f : 0.52f), 1.7f, 0.12f, 0.17f, M(Tex.Plain, 0x3E6EB0));
            Prop(cx, z0 + (dir > 0 ? BayL + 0.25f : -0.25f), dir > 0 ? 180 : 0, () => { Cyl(0, 0, 0, 2.1f, 0.03f, 0.03f, 5, Steel, false); BoxC(0, 1.5f, 0.04f, 0.42f, 0.62f, 0.03f, M(Tex.Plain, ParkBlue), Side.All); BoxC(0, 1.68f, 0.06f, 0.2f, 0.24f, 0.02f, White, Side.Front); });
        }
        To = s;
    }
    void Hatch(float x0, float z0, float x1, float z1, uint col = 0x5C93D6)
    {
        float w = x1 - x0, d = z1 - z0; Frame(x0, z0, x1, z1, 0.1f, col, 0.09f); for (float c = 0.8f; c < w + d; c += 0.8f) Line(x0 + MathF.Max(0, c - d), z0 + MathF.Min(c, d), x0 + MathF.Min(c, w), z0 + MathF.Max(0, c - w), 0.1f, col, 0.09f);
    }
    /// <summary>Wheelchair symbol painted on the ground, its top towards local -z.</summary>
    void Access(float x, float z, float yaw)
    {
        Push(x, 0, z, yaw); Flat(-0.75f, -0.8f, 0.75f, 0.8f, 0.0905f, M(Tex.Plain, 0x2A66B4)); const uint w = 0xD8D8D4; const float y = 0.094f; Disc(-0.06f, -0.5f, y, 0.12f, 8, M(Tex.Plain, w)); Ring(-0.02f, 0.2f, y, 0.27f, 0.36f, 12, M(Tex.Plain, w), 1.1f, 4.4f);
        Line(-0.07f, -0.34f, -0.03f, 0.06f, 0.12f, w, y); Line(-0.05f, 0.05f, 0.28f, 0.05f, 0.1f, w, y); Line(0.25f, 0.05f, 0.4f, 0.44f, 0.1f, w, y); Line(-0.07f, -0.16f, 0.2f, -0.16f, 0.08f, w, y); Pop();
    }
    /// <summary>Painted arrow on a lane, pointing along local +z.</summary>
    void LaneArrow(float x, float z, float yaw, float len = 3f, float y = 0.0905f)
    {
        var s = To; To &= Lod.Near; Push(x, 0, z, yaw); Flat(-0.08f, -len / 2, 0.08f, len / 2 - 0.9f, y, PaintW); Tri(new(0, y, len / 2), new(0.34f, y, len / 2 - 1.05f), new(-0.34f, y, len / 2 - 1.05f), PaintW); Pop(); To = s;
    }
    /// <summary>Planted island with a kerb and rounded ends.</summary>
    void Isle(float x0, float z0, float x1, float z1, Mat top, float r = 0.9f)
    {
        r = MathF.Min(r, MathF.Min(x1 - x0, z1 - z0) / 2 - 0.03f); var p = Rounded(x0, z0, x1, z1, r, 4); var s = To; To = s & Lod.Near; Walls(p, 0, 0.18f, Kerb); Cap(p, 0.18f, Kerb); Cap(Grow(p, -0.16f), 0.185f, top); To = s & Lod.Far; Flat(x0, z0, x1, z1, 0.12f, top); To = s;
    }
    /// <summary>Low planting on an island.</summary>
    void IslePlants(float x0, float x1, float z, float gap = 1.3f)
    {
        for (float x = x0 + 0.5f; x < x1 - 0.2f; x += gap * R.F(0.8f, 1.25f)) { Push(0, 0.12f, 0); Shrub(x, z + R.F(-0.2f, 0.2f), R.F(0.3f, 0.5f), R.F(0.35f, 0.7f), R.Pick<uint>(0x4C6130, 0x5F7038, 0x3F5530, 0x7A7F48)); Pop(); }
    }

    // ------------------------------------------------------------ light at night

    /// <summary>Lights the level surfaces around the lamps placed so far. Call when the ground is finished.</summary>
    void Shine()
    {
        foreach (var b in new[] { Near, Far })
            for (int i = 0; i < b.Verts; i++)
            {
                if (b.N[i].Y < 0.95f) continue; var p = b.P[i]; float sum = 0;
                foreach (var (at, r, s) in _pools) { float dy = p.Y - at.Y; if (dy < -0.6f || dy > 1.3f) continue; float d = ((p.X - at.X) * (p.X - at.X) + (p.Z - at.Z) * (p.Z - at.Z)) / (r * r); if (d < 1) sum += s * (1 - d) * (1 - d); }
                if (sum > 0) { ref byte g = ref b.C2[i * 4 + 3]; g = Math.Max(g, (byte)(MathF.Min(1, MathF.Sqrt(sum)) * 255)); }
            }
    }
    /// <summary>Tall slim lamp with one or two flat heads along local x.</summary>
    void YardLamp(float x, float z, float yaw = 0, float h = 7.5f, int heads = 2, float y = 0)
    {
        _pools.Add((X * new Vector3(x, y, z), 12.5f, 0.5f)); if (y > 0) Push(0, y, 0);
        Prop(x, z, yaw, () =>
        {
            var m = M(Tex.Plain, 0x4A5054); BoxC(0, 0, 0, 0.42f, 0.55f, 0.42f, Conc); Cyl(0, 0, 0.5f, h, 0.08f, 0.05f, 6, m, false);
            for (int k = 0; k < heads; k++) { float q = k == 0 ? 1 : -1; BoxC(q * 0.7f, h - 0.06f, 0, 1.4f, 0.06f, 0.06f, m, Side.All); BoxC(q * 1.5f, h - 0.07f, 0, 0.75f, 0.1f, 0.32f, m); BoxC(q * 1.5f, h - 0.1f, 0, 0.62f, 0.03f, 0.24f, LampCold, Side.All); }
        });
        if (y > 0) Pop();
    }

    // ------------------------------------------------------------ lettering from strokes, for words that are not on the sign atlas

    static readonly Dictionary<char, Vector2[][]> Glyphs = MakeGlyphs();
    static Dictionary<char, Vector2[][]> MakeGlyphs()
    {
        // unit height, about 0.62 wide, centre lines of the strokes
        static Vector2[] P(params float[] v) { var p = new Vector2[v.Length / 2]; for (int i = 0; i < p.Length; i++) p[i] = new(v[i * 2], v[i * 2 + 1]); return p; }
        static Vector2[] Arc(float cx, float cy, float rx, float ry, float a0, float a1, int n, params float[] lead) { var p = new List<Vector2>(P(lead)); for (int i = 0; i <= n; i++) { float a = Mathf.DegToRad(Mathf.Lerp(a0, a1, (float)i / n)); p.Add(new(cx + MathF.Cos(a) * rx, cy + MathF.Sin(a) * ry)); } return p.ToArray(); }
        static Vector2[] With(Vector2[] a, params float[] tail) { var l = new List<Vector2>(a); l.AddRange(P(tail)); return l.ToArray(); }
        var bowl = With(Arc(0.3f, 0.685f, 0.23f, 0.225f, 90, -90, 6, 0.09f, 0.91f), 0.09f, 0.46f);
        return new()
        {
            ['B'] = new[] { P(0.09f, 0, 0.09f, 1), With(Arc(0.29f, 0.705f, 0.2f, 0.205f, 90, -90, 6, 0.09f, 0.91f), 0.09f, 0.5f), With(Arc(0.31f, 0.295f, 0.23f, 0.205f, 90, -90, 6, 0.09f, 0.5f), 0.09f, 0.09f) }, ['U'] = new[] { With(Arc(0.31f, 0.32f, 0.23f, 0.23f, 180, 360, 8, 0.08f, 1), 0.54f, 1) }, ['W'] = new[] { P(0, 1, 0.16f, 0), P(0.16f, 0, 0.31f, 0.78f), P(0.31f, 0.78f, 0.46f, 0), P(0.46f, 0, 0.62f, 1) }, ['Y'] = new[] { P(0.03f, 1, 0.31f, 0.46f, 0.59f, 1), P(0.31f, 0.5f, 0.31f, 0) },
            ['A'] = new[] { P(0.03f, 0, 0.31f, 0.95f, 0.59f, 0), P(0.13f, 0.3f, 0.49f, 0.3f) }, ['C'] = new[] { Arc(0.32f, 0.5f, 0.24f, 0.41f, 48, 312, 10) }, ['D'] = new[] { P(0.09f, 0, 0.09f, 1), With(Arc(0.28f, 0.5f, 0.26f, 0.41f, 90, -90, 7, 0.09f, 0.91f), 0.09f, 0.09f) },
            ['E'] = new[] { P(0.09f, 0, 0.09f, 1), P(0.09f, 0.91f, 0.55f, 0.91f), P(0.09f, 0.5f, 0.5f, 0.5f), P(0.09f, 0.09f, 0.55f, 0.09f) }, ['G'] = new[] { With(Arc(0.32f, 0.5f, 0.24f, 0.41f, 48, 345, 11), 0.56f, 0.46f, 0.36f, 0.46f) }, ['I'] = new[] { P(0.31f, 0, 0.31f, 1) },
            ['K'] = new[] { P(0.09f, 0, 0.09f, 1), P(0.56f, 1, 0.14f, 0.46f), P(0.26f, 0.6f, 0.59f, 0) }, ['L'] = new[] { P(0.09f, 0, 0.09f, 1), P(0.09f, 0.09f, 0.55f, 0.09f) }, ['M'] = new[] { P(0.07f, 0, 0.07f, 0.95f, 0.31f, 0.3f, 0.55f, 0.95f, 0.55f, 0) }, ['N'] = new[] { P(0.08f, 0, 0.08f, 0.95f, 0.54f, 0.05f, 0.54f, 1) },
            ['O'] = new[] { Arc(0.31f, 0.5f, 0.25f, 0.41f, 0, 360, 14) }, ['P'] = new[] { P(0.09f, 0, 0.09f, 1), bowl }, ['R'] = new[] { P(0.09f, 0, 0.09f, 1), bowl, P(0.3f, 0.46f, 0.55f, 0) }, ['T'] = new[] { P(0.31f, 0, 0.31f, 1), P(0.02f, 0.91f, 0.6f, 0.91f) },
            ['S'] = new[] { With(Arc(0.31f, 0.705f, 0.22f, 0.205f, 35, 250, 6), 0.4f, 0.47f, 0.51f, 0.36f, 0.53f, 0.26f, 0.45f, 0.13f, 0.31f, 0.09f, 0.17f, 0.12f, 0.08f, 0.22f) },
        };
    }
    static Vector2 SignUv(string word) { int i = SignIndex(word); return new((i % BuildingLayers.SignCols + 0.5f) / BuildingLayers.SignCols, (i / BuildingLayers.SignCols + 0.5f) / BuildingLayers.SignRows); }
    static Mat Lettering(Trim t, uint board = 0x202428) => M(Tex.Plain, board).As(Kind.Sign, 1).WithTrim(t);
    /// <summary>Raised letters on a wall frame, lit at night. h is the letter height.</summary>
    void Word(string word, float cx, float cy, float h, float z, Trim col, float thick = 0.17f)
    {
        var m = Lettering(col); var on = SignUv("+"); float x = cx - (word.Length - 1) * 0.4f * h - 0.31f * h; var lod = To; To = lod & Lod.Near;
        foreach (char c in word) { if (Glyphs.TryGetValue(c, out var g)) foreach (var line in g) Stroke(line, x, cy - h / 2, h, z, thick * h, m, on); x += 0.8f * h; }
        To = lod & Lod.Far; float w = word.Length * 0.4f * h; Quad(new(cx - w, cy - h * 0.28f, z), new(cx + w, cy - h * 0.28f, z), new(cx + w, cy + h * 0.28f, z), new(cx - w, cy + h * 0.28f, z), m, on, on, 0); To = lod;
    }
    void Stroke(Vector2[] p, float ox, float oy, float h, float z, float th, Mat m, Vector2 on)
    {
        int n = p.Length; Vector3 A = default, B = default; bool loop = p[0].DistanceTo(p[n - 1]) < 0.001f;
        for (int i = 0; i < n; i++)
        {
            var d0 = i > 0 ? (p[i] - p[i - 1]).Normalized() : loop ? (p[0] - p[n - 2]).Normalized() : (p[1] - p[0]).Normalized(); var d1 = i < n - 1 ? (p[i + 1] - p[i]).Normalized() : loop ? (p[1] - p[0]).Normalized() : d0;
            var s = new Vector2(-(d0.Y + d1.Y), d0.X + d1.X); s *= th / MathF.Max(0.55f, s.LengthSquared()); var c = p[i] * h; Vector3 a = new(ox + c.X - s.X, oy + c.Y - s.Y, z), b = new(ox + c.X + s.X, oy + c.Y + s.Y, z);
            if (i > 0) Quad(A, a, b, B, m, on, on, 0); A = a; B = b;
        }
    }
    /// <summary>Lit board without lettering in a wall frame.</summary>
    void Board(float x0, float y0, float x1, float y1, float z, uint col) { var off = new Vector2(0.001f, 0.001f); Quad(new(x0, y0, z), new(x1, y0, z), new(x1, y1, z), new(x0, y1, z), Lettering(Trim.White, col), off, off, 0); }
    /// <summary>Square blue P sign in a wall frame.</summary>
    void PSign(float cx, float cy, float size, float z) { Board(cx - size / 2, cy - size / 2, cx + size / 2, cy + size / 2, z, ParkBlue); var on = SignUv("+"); var m = Lettering(Trim.White); float h = size * 0.72f; foreach (var l in Glyphs['P']) Stroke(l, cx - h * 0.32f, cy - h / 2, h, z + 0.012f + size * 0.002f, h * 0.2f, m, on); }
    /// <summary>P sign on a post, readable from both sides.</summary>
    void PPost(float x, float z, float yaw, float h = 3.4f, float size = 1.1f)
    {
        var s = Save(); Rigid(x, z); _prop = true; Push(x, 0, z, yaw); To = s.Item5 & Lod.Near; BoxC(0, 0, 0, 0.12f, h, 0.12f, DarkSteel, Side.Ring); Box(-size / 2 - 0.04f, h, -0.09f, size / 2 + 0.04f, h + size + 0.08f, 0.09f, DarkSteel, Side.All); To = s.Item5;
        for (int k = 0; k < 2; k++) { Push(0, 0, 0, k * 180); PSign(0, h + size / 2 + 0.04f, size, 0.1f); Pop(); } Pop(); Load(s);
    }

    // ------------------------------------------------------------ equipment

    void PayMachine(float x, float z, float yaw) => Prop(x, z, yaw, () =>
    {
        BoxC(0, 0, 0, 0.8f, 0.1f, 0.7f, Conc); BoxC(0, 0.1f, 0, 0.55f, 1.6f, 0.42f, M(Tex.Plain, 0x3E464B)); Push(0, 0, 0.21f); Board(-0.22f, 1.2f, 0.22f, 1.52f, 0.012f, 0x9FC4DC); Box(-0.22f, 0.55f, 0, 0.22f, 1.1f, 0.012f, M(Tex.Plain, 0xB9BDBE), Side.Front); Box(-0.1f, 0.62f, 0, 0.1f, 0.7f, 0.03f, Black, Side.Front | Side.Top); Pop();
        for (int k = 0; k < 2; k++) { Push(0, 0, 0, k * 180); PSign(0, 2.0f, 0.52f, 0.06f); Pop(); } BoxC(0, 1.7f, 0, 0.56f, 0.6f, 0.1f, M(Tex.Plain, ParkBlue), Side.Left | Side.Right | Side.Top);
    });
    /// <summary>Red and white arm that closes a lane; the post stands at x, the arm reaches towards local +x. Raised arms point up.</summary>
    void Barrier(float x, float z, float yaw, float len, bool up = false) => Prop(x, z, yaw, () =>
    {
        BoxC(0, 0, 0, 0.36f, 1.05f, 0.32f, M(Tex.Plain, 0xD9A82E)); BoxC(0, 1.05f, 0, 0.3f, 0.12f, 0.28f, DarkSteel); float a = up ? 1.36f : 0; var d = new Vector3(MathF.Cos(a), MathF.Sin(a), 0); int n = (int)(len / 0.55f);
        for (int i = 0; i < n; i++) Bar(new Vector3(0.1f, 0.95f, 0) + d * (i * 0.55f), new Vector3(0.1f, 0.95f, 0) + d * ((i + 1) * 0.55f), 0.07f, 0.12f, M(Tex.Plain, i % 2 == 0 ? 0xD2D2CEu : 0xB0322Au));
    });
    /// <summary>Attendant's cabin with windows all round, on a kerbed island along local z.</summary>
    void PayBooth(float x, float z, float yaw, uint accent)
    {
        var s = Save(); Rigid(x, z); Push(x, 0, z, yaw); BoxC(0, 0.18f, 0, 1.5f, 2.55f, 2.3f, M(Tex.Panel, 0xC2C5C6), Side.Ring); To = s.Item5 & Lod.Near;
        for (int k = 0; k < 4; k++) { float w = k % 2 == 0 ? 0.6f : 1.0f; Push(0, 0.18f, 0, k * 90); Push(0, 0, k % 2 == 0 ? 1.15f : 0.75f); Pane(-w, 0.95f, w, 2.25f, 0.02f, Fac.WinShop, Trim.DarkGrey, k % 2 == 0 ? 1 : 2); Pop(); Pop(); }
        Box(-0.95f, 0.1f, -1.7f, 0.95f, 0.2f, 1.7f, Kerb); To = s.Item5; BoxC(0, 2.73f, 0, 2.3f, 0.2f, 3.1f, M(Tex.Plain, accent), Side.All); To = s.Item5 & Lod.Near; BoxC(0, 2.7f, 0, 1.2f, 0.04f, 0.3f, LampCold, Side.All); Pop(); Load(s); _pools.Add((X * new Vector3(x, 0, z), 6f, 0.8f));
    }
    /// <summary>Charging post with a lit screen and a cable, facing local +z.</summary>
    void Charger(float x, float z, float yaw) => Prop(x, z, yaw, () =>
    {
        BoxC(0, 0, 0, 0.5f, 0.1f, 0.42f, Conc); BoxC(0, 0.1f, 0, 0.38f, 1.55f, 0.24f, M(Tex.Plain, 0xD2D5D4)); BoxC(0, 1.65f, 0, 0.4f, 0.07f, 0.26f, M(Tex.Plain, 0x3BA06A).As(Kind.Lamp), Side.All); Push(0, 0, 0.12f); Board(-0.12f, 1.12f, 0.12f, 1.42f, 0.01f, 0x7FD0A4); Pop();
        Bar(new(0.2f, 1.05f, 0.05f), new(0.32f, 0.4f, 0.14f), 0.035f, 0.035f, Black); Bar(new(0.32f, 0.4f, 0.14f), new(0.16f, 0.85f, 0.15f), 0.035f, 0.035f, Black);
    });
    /// <summary>Tilted roof of solar panels over bays, from z1 (low side, height yl) up to z0 (height yh). Posts stand at zp every three bays.</summary>
    void SolarRoof(float x0, float x1, float z0, float z1, float yl, float yh, float zp, bool posts = true)
    {
        var lod = To; const float th = 0.12f; float Y(float z) => Mathf.Lerp(yl, yh, (z1 - z) / (z1 - z0)); Quad(new(x0, yl + th, z1), new(x1, yl + th, z1), new(x1, yh + th, z0), new(x0, yh + th, z0), M(Tex.Solar, 0x4E5569));
        Quad(new(x0, yl, z1), new(x1, yl, z1), new(x1, yl + th, z1), new(x0, yl + th, z1), Steel); Quad(new(x1, yh, z0), new(x0, yh, z0), new(x0, yh + th, z0), new(x1, yh + th, z0), Steel); To = lod & Lod.Near;
        Quad(new(x1, yl, z1), new(x1, yh, z0), new(x1, yh + th, z0), new(x1, yl + th, z1), Steel); Quad(new(x0, yh, z0), new(x0, yl, z1), new(x0, yl + th, z1), new(x0, yh + th, z0), Steel); var under = M(Tex.Plain, 0x9A9E9F).Lit(0.45f); Quad(new(x1, yl, z1), new(x0, yl, z1), new(x0, yh, z0), new(x1, yh, z0), under, 0.55f, 0.55f);
        for (int i = 0; i < 3; i++) { float z = Mathf.Lerp(z0, z1, 0.14f + i * 0.36f), y = Y(z) - 0.09f; Bar(new(x0, y, z), new(x1, y, z), 0.1f, 0.16f, Steel); }
        int n = Math.Max(1, (int)MathF.Round((x1 - x0) / (3 * BayW)));
        for (int i = 0; i <= n; i++)
        {
            float x = Math.Clamp(Mathf.Lerp(x0, x1, (float)i / n), x0 + 0.2f, x1 - 0.2f); Bar(new(x, Y(z0) - 0.28f, z0 + 0.3f), new(x, Y(z1) - 0.28f, z1 - 0.3f), 0.16f, 0.26f, Steel); if (!posts) continue; float yp = Y(zp) - 0.3f; BoxC(x, 0, zp, 0.6f, 0.6f, 0.6f, Conc); BoxC(x, 0.6f, zp, 0.24f, yp - 0.6f, 0.3f, Steel, Side.Ring);
            if (i < n) { float cx = x + 1.5f * BayW; Box(cx - 1f, Y(zp + 1.2f) - 0.22f, zp + 1.1f, cx + 1f, Y(zp + 1.2f) - 0.16f, zp + 1.26f, LampCold, Side.All); }
        }
        To = lod; Top = MathF.Max(Top, yh + th);
    }

    // ------------------------------------------------------------ surface lots

    void ParkingSmall()
    {
        var lod = To; uint accent = 0x2B4F86; float k = Var == 2 ? -1 : 1; var ground = Var == 2 ? M(Tex.Paver, 0x8C887F) : Tarmac; Base(Lawn, 0x86827A);
        if (Var == 1)
        {
            // two rows along the street, drive on the right
            Tiles(-11, -11.4f, 11, 6, Tarmac); Tiles(4, 6, 10.2f, hd, Tarmac, 0.0755f); Stalls(-10.4f, -11.2f, 8, -1, null, true); AccessBays(-10.4f, 0.4f, 1); Stalls(-2.6f, 0.4f, 2, 1, null, true); Isle(2.75f, 0.2f, 3.95f, 6.2f, Bark); IslePlants(2.9f, 3.8f, 3f);
            Route((7.1f, hd), (7.1f, -2.8f), (-9.1f, -2.8f)); LaneArrow(8.7f, 9, 180); LaneArrow(5.6f, 9, 0); LaneArrow(-2, -2.8f, 90); Isle(-11.4f, 6.1f, 3.8f, 11.4f, Lawn, 1.2f); for (int i = 0; i < 3; i++) Tree(-9 + i * 4.8f, 8.9f, 5, 7.5f); Hedge(-10.6f, 10.8f, 2.6f, 10.8f, 0.6f, 0.8f); PayMachine(3.3f, 5.2f, 0); PPost(2.9f, 10.3f, 0); YardLamp(-3, 6.5f, 90, 6f, 1); YardLamp(3.4f, 1.2f, 90, 6f, 1); Bench(-6.6f, 7.2f, 180);
            FenceSteel(-hw + 0.3f, 6, -hw + 0.3f, -hd + 0.3f, 1.5f, 0x3A4044); FenceSteel(-hw + 0.3f, -hd + 0.3f, hw - 0.3f, -hd + 0.3f, 1.5f, 0x3A4044); FenceSteel(hw - 0.3f, -hd + 0.3f, hw - 0.3f, 10, 1.5f, 0x3A4044);
        }
        else
        {
            // a lane with bays on both sides and a strip of garden
            float X_(float x) => k * x; void PaveK(float a, float z0, float b, float z1, Mat m, float y) => Tiles(MathF.Min(k * a, k * b), z0, MathF.Max(k * a, k * b), z1, m, y);
            PaveK(-6.5f, -11.4f, 10.9f, 7.6f, Tarmac, 0.075f); PaveK(-1.3f, 7.6f, 5.7f, hd, Tarmac, 0.0755f); int right = Var == 2 ? 6 : 7;
            // rows are drawn in a frame turned a quarter, so local x runs along the lot depth
            Push(0, 0, 0, -90 * k); float a0 = k > 0 ? -11.2f : 11.2f - right * BayW, a1 = k > 0 ? -11.2f : 11.2f - 6 * BayW; Stalls(a0, k > 0 ? -10.7f : -10.7f, right, -1, ground, true); Stalls(a1, 1.1f, 6, 1, ground, true); Pop();
            Route((X_(2.2f), hd), (X_(2.2f), -9.8f)); LaneArrow(X_(0.6f), 9.4f, 0); LaneArrow(X_(3.9f), 9.4f, 180); LaneArrow(X_(2.2f), -2, 180); Isle(MathF.Min(X_(-6.4f), X_(-1.4f)), 4.7f, MathF.Max(X_(-6.4f), X_(-1.4f)), 7.7f, Bark); IslePlants(MathF.Min(X_(-6f), X_(-2f)), MathF.Max(X_(-6f), X_(-2f)), 7f); PayMachine(X_(-2.6f), 5.6f, k * 90);
            if (Var == 2) { Isle(MathF.Min(X_(5.7f), X_(10.8f)), 4.7f, MathF.Max(X_(5.7f), X_(10.8f)), 7.7f, Bark); IslePlants(MathF.Min(X_(6f), X_(10.4f)), MathF.Max(X_(6f), X_(10.4f)), 6.2f); Tree(X_(8.2f), 6.2f, 5, 7); }
            PPost(X_(-2f), 10.6f, 0); YardLamp(X_(-6.9f), -3.4f, k > 0 ? 0 : 180, 6f, 1); YardLamp(X_(5.6f), 8.3f, k > 0 ? 180 : 0, 6f, 1); for (int i = 0; i < 3; i++) Tree(X_(-9.4f), -8.2f + i * 7.4f, 6, 9); Tree(X_(-4.2f), 6.2f, 4.5f, 6);
            Bench(X_(-8f), 2.8f, k * 90); Pave(MathF.Min(X_(-8.4f), X_(-7f)), -11.4f, MathF.Max(X_(-8.4f), X_(-7f)), hd, Slabs, 0.08f); PlantBedRow(MathF.Min(X_(-11.6f), X_(-9f)), MathF.Max(X_(-11.6f), X_(-9f)), 9.8f);
            var brick = M(Tex.Brick, Var == 2 ? 0x83574Au : 0x8F6B5Au); if (Var == 2) { GardenWall(X_(11.6f), -hd + 0.4f, X_(11.6f), 9, 1.6f, brick, Conc); GardenWall(-hw + 0.4f, -hd + 0.4f, hw - 0.4f, -hd + 0.4f, 1.6f, brick, Conc); } else { FenceSteel(X_(11.6f), -hd + 0.4f, X_(11.6f), 10, 1.5f, 0x3A4044); Hedge(-hw + 0.9f, -hd + 0.6f, hw - 0.9f, -hd + 0.6f, 0.6f, 1.2f); }
        }
        To = lod; Bollards(Var == 1 ? -11 : k > 0 ? -11.4f : 6.6f, Var == 1 ? 2.6f : k > 0 ? -6.6f : 11.4f, hd - 0.5f, 1.8f); Bin(k * -7.8f, Var == 1 ? 7f : 5.4f, accent); Shine();
    }

    void SurfaceLot()
    {
        var lod = To; float k = Var == 1 ? -1 : 1, med = Var == 2 ? 2.4f : 0; Base(Lawn, 0x86827A); uint accent = Var switch { 0 => 0x2B4F86u, 1 => 0x2F6A5Au, _ => 0x8A4A2Au };
        // from the back: row, aisle, double row (with a planted strip in one variant), aisle, row, green edge to the street
        float za = -hd + 1.3f, zb = za + BayL + 6.5f, zc = zb + BayL + med, zd = zc + BayL + 6.5f, ze = zd + BayL; Tiles(-hw + 1.2f, za - 0.1f, hw - 1.2f, ze + 0.15f, Tarmac); float dx = k * 19.4f; Tiles(dx - 3.9f, ze + 0.15f, dx + 3.9f, hd, Tarmac, 0.0755f);
        const float ri = 14.3f; Stalls(-21.8f, za, 8, -1, null, true); Stalls(1f, za, 8, -1, null, true); Isle(-0.95f, za - 0.1f, 0.95f, za + BayL - 0.4f, Bark); Tree(0, za + 2.4f, 5, 8); IslePlants(-0.7f, 0.7f, za + 4f);
        Stalls(-ri, zb, 11, 1); Stalls(-ri, zc, 11, -1);
        if (med > 0) { Isle(-ri, zb + BayL + 0.05f, ri, zc - 0.05f, Pebbles, 1f); for (int i = 0; i < 5; i++) Tree(-11.4f + i * 5.7f, zc - med / 2, 5, 8); IslePlants(-ri + 0.4f, ri - 0.4f, zc - med / 2, 1.0f); }
        for (int s = -1; s <= 1; s += 2)
        {
            Isle(MathF.Min(s * (ri + 0.1f), s * (ri + 2f)), zb + 0.3f, MathF.Max(s * (ri + 0.1f), s * (ri + 2f)), zc + BayL - 0.3f, Bark); Tree(s * (ri + 1.05f), zb + 2.2f, 5, 8); Tree(s * (ri + 1.05f), zc + 3.2f, 5, 8); for (float z = zb + 0.9f; z < zc + BayL - 0.8f; z += 1.2f) { Push(0, 0.12f, 0); Shrub(s * (ri + 1.05f) + R.F(-0.3f, 0.3f), z, R.F(0.3f, 0.45f), R.F(0.35f, 0.6f)); Pop(); }
            LaneArrow(s * 19.4f, zb + BayL, s > 0 ? 180 : 0); YardLamp(s * 7.2f, zc - med / 2, 90, 8f); YardLamp(s * 21.9f, zb + BayL, 90, 8f, 1);
        }
        // front row: accessible bays next to the drive
        float fx = k > 0 ? 15.2f - 3 * BayW : -15.2f; AccessBays(fx, zd, 1); Stalls(k > 0 ? fx - 11 * BayW : fx + 3 * BayW, zd, 11, 1, null, true); Isle(k > 0 ? -22.7f : 21f, zd + 0.3f, k > 0 ? -21.3f : 22.7f, ze, Bark, 0.6f);
        LaneArrow(-6, zb - 3.2f, 90); LaneArrow(8, zb - 3.2f, 90); LaneArrow(-8, zd - 3.2f, -90); LaneArrow(6, zd - 3.2f, -90); LaneArrow(dx + 2.4f, ze - 0.4f, 180, 2.4f); LaneArrow(dx - 2.4f, ze - 0.4f, 0, 2.4f);
        float in_ = dx + 2.28f, a1 = zb - 3.25f, a2 = zd - 3.25f; Route((in_, hd), (in_, ze - 1.5f), (dx, a2), (-k * 20.2f, a2)); Route((in_, hd), (in_, ze - 1.5f), (dx, a2), (dx, a1), (-k * 20.2f, a1));
        // entrance: booth between the lanes, barriers, signs
        float bz = MathF.Min(ze + 1.7f, hd - 2f); PayBooth(dx, bz, 0, accent); Barrier(dx + 0.7f, bz + 1.3f, 0, 2.4f, true); Barrier(dx - 0.95f, bz - 1.2f, 180, 2.4f); PPost(dx - k * 5.2f, hd - 1.1f, 0, 3.6f, 1.3f); PylonSign("PARKING", dx - k * 7.4f, hd - 1.1f, 3.4f, 0.85f, 0.7f, ParkBlue, Trim.White); PayMachine(dx - k * 5f, ze + 0.5f, 180);
        // green edges
        float g0 = -hw + 1.2f, g1 = k > 0 ? dx - 9.6f : hw - 1.2f; if (k < 0) g0 = dx + 9.6f; Hedge(g0, hd - 0.9f, g1, hd - 0.9f, 0.8f, 0.9f); for (float x = g0 + 1.5f; x < g1; x += 6.6f) Tree(x, (ze + hd) / 2 - 0.1f, 6, 9.5f); PlantBedRow(g0, g1, ze + 0.75f);
        FenceSteel(-hw + 0.4f, ze, -hw + 0.4f, -hd + 0.4f, 1.3f, 0x3A4044); FenceSteel(-hw + 0.4f, -hd + 0.4f, hw - 0.4f, -hd + 0.4f, 1.3f, 0x3A4044); FenceSteel(hw - 0.4f, -hd + 0.4f, hw - 0.4f, ze, 1.3f, 0x3A4044); BikeRack(dx - k * 6.8f, ze + 1.4f, 0, 5); To = lod; Shine();
    }

    void ParkingSolar()
    {
        var lod = To; float k = Var == 1 ? -1 : 1; Base(Lawn, 0x86827A); var ev = M(Tex.Asphalt, 0x4E7560); uint accent = 0x2F7A52;
        const float za = -23f, zb = -11.4f, zc = 5.4f, len = 18 * BayW, xs = -len / 2; Tiles(-hw + 0.9f, za - 0.1f, hw - 0.9f, 22.3f, Tarmac, 0.075f, 4.2f); float dx = k * 22; Tiles(dx - 3.4f, 22.3f, dx + 3.4f, hd, Tarmac, 0.0755f);
        Stalls(-29.9f, za, 23, -1, null, true); Stalls(xs, zb, 18, 1, ev); Stalls(xs, zb + BayL, 18, -1, ev); Stalls(xs, zc, 18, 1); AccessBays(k > 0 ? xs + 15 * BayW : xs, zc + BayL, -1); Stalls(k > 0 ? xs : xs + 3 * BayW, zc + BayL, 15, -1);
        Route((dx, hd), (dx, 19), (-k * 22, 19)); Route((dx, hd), (dx, 19), (k * 28.4f, 19), (k * 28.4f, 2.2f), (-k * 22, 2.2f)); Route((dx, hd), (dx, 19), (k * 28.4f, 19), (k * 28.4f, -14.6f), (-k * 28.4f, -14.6f));
        // canopies over the double rows; the back row gets its own in two variants
        foreach (float z0 in stackalloc[] { zb, zc })
        {
            float zm = z0 + BayL;
            if (Var == 1) { SolarRoof(xs - 0.4f, -xs + 0.4f, z0 - 0.4f, zm - 0.15f, 3.3f, 4.5f, zm - 0.3f); Push(0, 0, 2 * zm, 180); SolarRoof(xs - 0.4f, -xs + 0.4f, zm - BayL - 0.4f, zm - 0.15f, 3.3f, 4.5f, zm, false); Pop(); }
            else SolarRoof(xs - 0.4f, -xs + 0.4f, z0 - 0.5f, z0 + 2 * BayL + 0.5f, 3.2f, 4.7f, zm);
            for (int i = 0; i < 6; i++) _pools.Add((new(xs + (i + 0.5f) * len / 6, 0, zm), 9f, 0.55f));
        }
        if (Var != 2) { SolarRoof(-30.2f, 30.2f, za - 0.3f, za + BayL + 0.5f, 3.2f, 4.1f, za + 0.3f); for (int i = 0; i < 7; i++) _pools.Add((new(-27 + i * 9, 0, za + 3), 8f, 0.5f)); } else for (int i = 0; i < 8; i++) Tree(-28 + i * 8, za - 0.2f, 5, 7);
        // a post for every pair of bays, on both sides of the middle line
        for (int i = 0; i < 9; i++) { float x = xs + (2 * i + 1) * BayW; Charger(x, zb + BayL - 0.32f, 180); Charger(x, zb + BayL + 0.32f, 0); }
        for (int s = -1; s <= 1; s += 2) foreach (float z0 in stackalloc[] { zb, zc })
            { float a = -xs + 0.15f, b = -xs + 1.75f; Isle(MathF.Min(s * a, s * b), z0 + 0.4f, MathF.Max(s * a, s * b), z0 + 2 * BayL - 0.4f, Bark, 0.7f); for (int i = 0; i < 7; i++) { Push(0, 0.12f, 0); Shrub(s * (a + b) / 2 + R.F(-0.2f, 0.2f), z0 + 1.2f + i * 1.35f, R.F(0.3f, 0.45f), R.F(0.35f, 0.65f)); Pop(); } LaneArrow(s * 28.4f, z0 + BayL, s > 0 ? 180 : 0); }
        for (int i = 0; i < 4; i++) { LaneArrow(-18 + i * 12, -14.6f, 90); LaneArrow(-18 + i * 12, 2.2f, -90); LaneArrow(-18 + i * 12, 19, 90); }
        YardLamp(-15, 22.7f, 90, 7.5f, 1); YardLamp(9, 22.7f, 90, 7.5f, 1); YardLamp(-31.3f, -3, 0, 7.5f, 1); YardLamp(31.3f, -3, 180, 7.5f, 1); LaneArrow(dx - 1.6f, 22.4f, k > 0 ? 180 : 0, 2.2f); LaneArrow(dx + 1.6f, 22.4f, k > 0 ? 0 : 180, 2.2f);
        // battery and inverter cabinets, signs, hedge
        Prop(k * -29.4f, 22.9f, 0, () => { BoxC(0, 0, 0, 3.4f, 0.12f, 1.4f, Conc); for (int i = 0; i < 3; i++) { BoxC(-1.1f + i * 1.1f, 0.12f, 0, 1f, 1.9f, 1f, M(Tex.Panel, 0xC2C5C6)); BoxC(-1.1f + i * 1.1f, 0.5f, 0.51f, 0.7f, 1.1f, 0.02f, M(Tex.MetalRib, 0x8E9496), Side.Front); } });
        PPost(dx - k * 5f, hd - 0.8f, 0, 3.6f, 1.3f); PylonSign("PARKING", dx - k * 8f, hd - 0.8f, 3.4f, 0.85f, 0.7f, accent, Trim.White); PayMachine(dx - k * 11.4f, 22.9f, 180); PayMachine(xs - 0.9f, zb + BayL, -90);
        float g0 = k > 0 ? -26.5f : dx + 13, g1 = k > 0 ? dx - 13 : 26.5f; Hedge(g0, hd - 0.6f, g1, hd - 0.6f, 0.6f, 0.8f); for (float x = g0 + 2; x < g1; x += 8) Tree(x, hd - 0.9f, 5, 7); FenceSteel(-hw + 0.3f, 22, -hw + 0.3f, -hd + 0.3f, 1.3f, 0x3A4044); FenceSteel(-hw + 0.3f, -hd + 0.3f, hw - 0.3f, -hd + 0.3f, 1.3f, 0x3A4044); FenceSteel(hw - 0.3f, -hd + 0.3f, hw - 0.3f, 22, 1.3f, 0x3A4044);
        To = lod; Shine();
    }

    // ------------------------------------------------------------ garage

    void ParkingGarage()
    {
        const int n = 5; const float fh = 3.15f, x0 = -23, x1 = 15.6f, xr = 22.6f, z0 = -19, z1 = 15, zu = 11, zd = -13, roof = n * fh, tx = -17.6f; var lod = To; Base(M(Tex.Concrete, 0x8A8780), 0x7E7A70);
        // concrete with steel rails, brick with stone caps, or dark panels with coloured fins
        var skin = Var switch { 0 => M(Tex.Concrete, 0xB9B6AC), 1 => M(Tex.Brick, 0x8F6656), _ => M(Tex.Panel, 0x59636A) }; var cap = Var == 1 ? M(Tex.Ashlar, 0xB9AF9A) : Var == 0 ? M(Tex.Plain, ParkBlue) : Steel; var con = M(Tex.Concrete, 0xA3A098); var deck = M(Tex.Concrete, 0x8B8983).Lit(0.5f); var ceil = M(Tex.Concrete, 0xB4B1A8).Lit(0.5f); uint[] fins = { 0x2F7C7A, 0x5FA08A, 0xD9A82E, 0xC9CED0 };
        Tiles(-hw + 0.5f, z1, hw - 0.5f, hd, Slabs, 0.076f); Tiles(9.4f, z1 - 0.4f, x1, hd, Tarmac, 0.08f);

        for (int i = 0; i <= n; i++)
        {
            float y = i * fh; bool top = i == n; Push(0, y, 0); var fl = top ? M(Tex.Concrete, 0x918F89) : deck; float ao = top ? 1 : 0.55f;
            To = i == 0 || top ? lod : lod & Lod.Near; if (top) Tiles(x0, z0, x1, z1, fl, 0.07f, 4f); else Flat(x0, z0, x1, z1, 0.07f, fl, ao);
            if (i > 0) { To = lod & Lod.Near; Quad(new(x0, -0.28f, z0), new(x1, -0.28f, z0), new(x1, -0.28f, z1), new(x0, -0.28f, z1), ceil, 0.6f, 0.6f); }
            // bays: outer rows on every level, the inner double row only holds cars on the roof
            To = top ? lod : lod & Lod.Near; Stalls(-20.8f, z0 + 0.25f, i == 0 ? 14 : 12, -1, fl, false, true, ao); Stalls(-15.6f, z1 - 0.25f - BayL, i == 0 ? 9 : 10, 1, fl, false, true, ao); Stalls(-15.6f, -7.1f, 10, 1, fl, false, top, ao); Stalls(-15.6f, -7.1f + BayL, 10, -1, fl, false, top, ao);
            To = lod & Lod.Near; for (int s = 0; s < 3; s++) { LaneArrow(-12 + s * 9, 6.5f, -90); LaneArrow(-12 + s * 9, -10.3f, 90); }
            if (i < n) for (int s = 0; s < 6; s++) for (int q = 0; q < 2; q++) { float lx = -18 + s * 6, lz = q == 0 ? 6.5f : -10.3f; Box(lx - 0.8f, fh - 0.4f, lz - 0.1f, lx + 0.8f, fh - 0.34f, lz + 0.1f, LampCold, Side.Bottom); }
            // spandrels
            To = lod; float lo = i == 0 ? 0 : -0.46f, hi = top ? 1.0f : 0.5f; Box(i == 0 ? tx : x0, lo, z1 - 0.22f, i == 0 ? 9.2f : x1, hi, z1, skin, Side.All & ~Side.Left); Box(x0, lo, z0, x1, hi, z0 + 0.22f, skin, Side.All); Box(x0, lo, z0, x0 + 0.22f, hi, z1, skin, Side.All);
            To = lod & Lod.Near; float e0 = i == 0 ? tx : x0, e1 = i == 0 ? 9.2f : x1; Box(e0, hi, z1 - 0.27f, e1, hi + 0.09f, z1 + 0.06f, cap, Side.All); Box(x0 - 0.06f, hi, z0 - 0.06f, x1, hi + 0.09f, z0 + 0.27f, cap, Side.All); Box(x0 - 0.06f, hi, z0, x0 + 0.27f, hi + 0.09f, z1, cap, Side.All);
            if (!top) for (int r = 0; r < 3; r++) { float ry = hi + 0.24f + r * 0.17f; Box(e0, ry, z1 - 0.13f, e1, ry + 0.045f, z1 - 0.09f, Steel, Side.Front | Side.Back | Side.Top); Box(x0, ry, z0 + 0.09f, x1, ry + 0.045f, z0 + 0.13f, Steel, Side.Front | Side.Back | Side.Top); Box(x0 + 0.09f, ry, z0, x0 + 0.13f, ry + 0.045f, 9.6f, Steel, Side.Left | Side.Right | Side.Top); }
            Box(x1 - 0.1f, 0, zd, x1 + 0.1f, 0.95f, zu, con, Side.Left | Side.Right | Side.Top); Pop();
        }

        // the way in, round the ground floor, and for each level up the ramps and round the decks below it
        var way = new List<Vector3> { new(13.8f, 0.08f, hd), new(13.8f, 0.08f, 13) }; Route((13.8f, hd), (13.8f, 6.4f), (-18.4f, 6.4f), (-18.4f, -10.4f), (13, -10.4f));
        for (int i = 1; i <= n; i++)
        {
            float y0 = (i - 1) * fh + 0.07f, y = i * fh + 0.07f; way.Add(new(19.1f, y0, 13)); way.Add(new(19.1f, y0, zu)); way.Add(new(19.1f, y, zd)); way.Add(new(19.1f, y, -16)); way.Add(new(13, y, -16)); way.Add(new(13, y, -10.4f)); way.Add(new(-18.4f, y, -10.4f)); way.Add(new(-18.4f, y, 6.4f)); way.Add(new(13, y, 6.4f)); RouteUp(way); way.Add(new(13, y, 13));
        }
        // columns on bay lines and a shear wall between the double rows
        To = lod & Lod.Near; for (int i = 0; i < 6; i++) { float x = i < 5 ? -23.4f + 7.8f * i + (i == 0 ? 0.7f : 0) : x1 - 0.3f; BoxC(x, 0, z0 + 0.35f, 0.5f, roof, 0.55f, con, Side.Ring); BoxC(x, 0, z1 - 0.35f, 0.5f, roof, 0.55f, con, Side.Ring); if (i > 0 && i < 5) { BoxC(x, 0, 3.6f, 0.5f, roof - 0.2f, 0.5f, con.Lit(0.45f), Side.Ring); BoxC(x, 0, -7.4f, 0.5f, roof - 0.2f, 0.5f, con.Lit(0.45f), Side.Ring); } }
        Box(-13, 0, -2.02f, 7.8f, roof - 0.2f, -1.78f, con.Lit(0.5f), Side.Front | Side.Back | Side.Left | Side.Right);
        if (Var == 1) for (int i = 0; i < 6; i++) { bool end = i == 5; float w = end ? 0.6f : 1f, x = end ? x1 - 0.25f : x0 + 0.5f + i * (x1 - x0 - 1) / 5; BoxC(x, 0, z1 + 0.04f, w, roof + 1.15f, 0.36f, skin); BoxC(x, 0, z0 - 0.04f, w, roof + 1.15f, 0.36f, skin); }
        if (Var == 2) for (int i = 0; i < 74; i++) { float x = tx + 0.3f + i * 0.45f; if (x > x1 - 0.2f) break; float j = R.F(-0.5f, 0.5f); Box(x - 0.03f, fh * 1.2f + j, z1 + 0.1f, x + 0.03f, roof + 0.9f + j, z1 + 0.42f, M(Tex.Plain, fins[(i / 5 + i % 3) % 4]), Side.Front | Side.Left | Side.Right | Side.Top); }
        To = lod & Lod.Far; Box(x0 + 0.7f, 0, z0 + 0.7f, x1, roof - 0.3f, z1 - 0.7f, M(Tex.Concrete, 0x55534F).Lit(0.75f), Side.Ring); if (Var == 2) Quad(new(tx, fh * 1.2f, z1 + 0.3f), new(x1, fh * 1.2f, z1 + 0.3f), new(x1, roof + 0.9f, z1 + 0.3f), new(tx, roof + 0.9f, z1 + 0.3f), M(Tex.MetalRib, 0x7FA08C));

        // ramps: one straight run per level in an open bay on the side
        float run = zu - zd, slope = MathF.Atan(fh / run), rl = MathF.Sqrt(run * run + fh * fh);
        for (int i = 0; i < n; i++)
        {
            float y = i * fh, mx = (x1 + xr) / 2; To = i == n - 1 ? lod : lod & Lod.Near; var tilt = new Transform3D(new Basis(Vector3.Right, slope), new Vector3(0, y + fh / 2, (zu + zd) / 2)); Push(tilt); var fl = i == n - 1 ? M(Tex.Concrete, 0x8B8983) : deck; float ao = i == n - 1 ? 1 : 0.6f; Flat(x1, -rl / 2, xr, rl / 2, 0.07f, fl, ao); To = lod & Lod.Near; if (i > 0) Box(x1, -0.3f, -rl / 2, xr, -0.28f, rl / 2, ceil, Side.Bottom); Flat(mx - 0.06f, -rl / 2, mx + 0.06f, rl / 2, 0.08f, M(Tex.Plain, 0xD8A93A)); LaneArrow(mx + 1.6f, 2, 180, 3, 0.082f); LaneArrow(mx - 1.6f, -2, 0, 3, 0.082f); To = lod; Box(xr - 0.2f, -0.44f, -rl / 2 - 0.05f, xr, 0.55f, rl / 2 + 0.05f, skin, Side.Left | Side.Right | Side.Top | Side.Bottom); To = lod & Lod.Near; Box(xr - 0.25f, 0.55f, -rl / 2, xr + 0.05f, 0.64f, rl / 2, cap, Side.Left | Side.Right | Side.Top); Pop();
            // landings: front one at the foot of this ramp, back one at its head
            for (int q = 0; q < 2; q++)
            {
                float ly = q == 0 ? y : y + fh, a = q == 0 ? zu : z0, b = q == 0 ? z1 : zd; bool open = q == 1 && i == n - 1; To = open || q == 0 && i == n - 1 ? lod : lod & Lod.Near; Flat(x1, a, xr, b, ly + 0.07f, open ? M(Tex.Concrete, 0x918F89) : deck, open ? 1 : 0.6f); To = lod & Lod.Near; if (ly > 0) Box(x1, ly - 0.3f, a, xr, ly - 0.28f, b, ceil, Side.Bottom);
                To = lod; float hi = ly + (open ? 1f : 0.5f), lo = ly > 0 ? ly - 0.46f : 0; Box(xr - 0.22f, lo, a, xr, hi, b, skin, Side.All); if (q == 0) Box(x1, lo, z1 - 0.22f, xr, hi, z1, skin, Side.All); else Box(x1, lo, z0, xr, hi, z0 + 0.22f, skin, Side.All); To = lod & Lod.Near; Box(xr - 0.27f, hi, a, xr + 0.06f, hi + 0.09f, b, cap, Side.All); if (q == 0) Box(x1, hi, z1 - 0.27f, xr + 0.06f, hi + 0.09f, z1 + 0.06f, cap, Side.All); else Box(x1, hi, z0 - 0.06f, xr + 0.06f, hi + 0.09f, z0 + 0.27f, cap, Side.All);
            }
        }
        To = lod & Lod.Near; foreach (float z in stackalloc[] { z0 + 0.35f, zd, -5f, 3f, zu, z1 - 0.35f }) BoxC(xr - 0.3f, 0, z, 0.55f, z <= zd ? roof : roof - (z - zd) / run * fh, 0.55f, con, Side.Ring);
        To = lod; Tri(new(xr - 0.02f, 0, zu), new(xr - 0.02f, 0, zd), new(xr - 0.02f, fh, zd), skin); Box(x1, 0, z0, xr, fh, zd, skin, Side.Right | Side.Back); To = lod & Lod.Near; Push(xr, 0, 0, 90); Door(16, 0.08f, 1f, 2.1f, 0x5C6670, DarkSteel); Pop(); To = lod;

        // stair and lift tower with the big sign
        float ty = roof + 3.7f, ta = x0 - 0.35f, tb = 9.5f, tz = z1 + 0.35f; var glass = M(Tex.Panel, 0xA9B0B3); Vector2[] tp = Rect(ta, tb, tx, tz); Walls(tp, 0, ty, skin, 0, 1, false, 0); Push(OnWall(new(ta, 0, tz), new(tx, 0, tz))); float tw = tx - ta; var gm = glass.Facade(Fac.Lobby, Trim.DarkGrey); gm.Bay = tw / 3; gm.Floor = fh; Quad(new(0, 0, 0), new(tw, 0, 0), new(tw, roof, 0), new(0, roof, 0), gm, new(0, 0), new(3, n), 3);
        Quad(new(0, roof, 0), new(tw, roof, 0), new(tw, ty, 0), new(0, ty, 0), skin); PSign(tw / 2, roof + 1.95f, 2.9f, 0.1f); To = lod & Lod.Near; for (int i = 1; i <= n; i++) Box(0, i * fh - 0.2f, 0, tw, i * fh + 0.12f, 0.12f, cap, Side.Front | Side.Top | Side.Bottom); Box(0, 0, 0, tw, 0.4f, 0.1f, con, Side.Front | Side.Top); Push(0, 0, 0.12f); Door(tw * 0.32f, 0.08f, 1.9f, 2.4f, 0, DarkSteel, false, true); Pop(); Box(0, 2.7f, 0, tw, 2.9f, 1.7f, cap, Side.All); To = lod; Pop();
        Push(OnWall(new(ta, 0, tb), new(ta, 0, tz))); PSign((tz - tb) / 2, roof + 1.95f, 2.9f, 0.1f); Pop(); FlatRoof(tp, ty, 0.4f, Roofing, skin, cap, 0.2f); To = lod & Lod.Near; Push(tx, roof, 0, 90); Door(-(tb + 2.6f), 0.08f, 1.2f, 2.2f, 0x5C6670, DarkSteel); Pop(); To = lod;

        // vehicle entrance: header with the word, barriers, ticket posts
        Push(0, 0, z1); Box(9.2f, fh - 0.5f, -0.1f, x1 + 0.1f, fh + 0.85f, 0.5f, cap, Side.All); Sign("PARKING", (9.2f + x1) / 2, fh + 0.18f, 5f, 1.15f, 0.52f, ParkBlue, Trim.White, true, false); Pop(); To = lod & Lod.Near; for (int i = 0; i < 12; i++) BoxC(9.7f + i * 0.5f, fh - 0.72f, z1 + 0.2f, 0.5f, 0.14f, 0.1f, M(Tex.Plain, i % 2 == 0 ? 0x232527u : 0xD9A82Eu), Side.All); To = lod;
        Barrier(12.1f, z1 - 1.4f, 0, 2.4f, true); Barrier(12.2f, z1 - 1.1f, 180, 2.4f); Prop(12.2f, z1 + 0.6f, 0, () => { BoxC(0, 0, -0.6f, 0.6f, 0.14f, 3f, Kerb); BoxC(0, 0.14f, 0.5f, 0.34f, 1.15f, 0.3f, M(Tex.Plain, 0xD9A82E)); BoxC(0, 0.75f, 0.66f, 0.2f, 0.25f, 0.02f, Black, Side.Front); }); LaneArrow(10.8f, z1 + 2.8f, 0, 2.4f, 0.094f); LaneArrow(14f, z1 + 2.8f, 180, 2.4f, 0.094f);

        // roof lamps, street edge
        for (int i = 0; i < 3; i++) YardLamp(-14 + i * 12, -1.9f, 90, 5.5f, 2, roof); YardLamp(-14, z0 + 0.5f, -90, 5.5f, 1, roof); YardLamp(8, z0 + 0.5f, -90, 5.5f, 1, roof); YardLamp(8, z1 - 0.5f, 90, 5.5f, 1, roof); YardLamp(-7, z1 - 0.5f, 90, 5.5f, 1, roof);
        _pools.Add((new(12.4f, 0, z1 + 1), 8, 0.7f)); _pools.Add((new(-20, 0, z1 + 2), 7, 0.6f)); for (int i = 0; i < 4; i++) { float x = -13.5f + i * 6.2f; if (Var == 1) { Planter(x, hd - 2.9f, 2.6f, 1f); } else Isle(x - 1.6f, z1 + 1.1f, x + 1.6f, z1 + 2.6f, Bark, 0.7f); Tree(x, z1 + (Var == 1 ? 3.6f : 1.9f), 5, 7.5f); } for (int i = 0; i < 4; i++) { float x = -13.5f + i * 6.2f; if (Var != 1) IslePlants(x - 1.4f, x + 1.4f, z1 + 1.9f, 0.9f); }
        LampPost(-16.4f, hd - 1f, 4.2f); LampPost(6.6f, hd - 1f, 4.2f); LampPost(18.6f, hd - 1f, 4.2f); BikeRack(19, z1 + 2.2f, 0, 6); PPost(7.6f, hd - 0.9f, 0, 3.2f, 1.1f); To = lod; Shine(); Top = ty + 0.5f;
    }
}
