using System;
using System.Collections.Generic;
using Godot;

namespace CityGame;

// Street-wall buildings are put together from slices: a run of bays with its own style, height and roofline.
// Walls on a lot line are plain, so neighbours close up into one continuous front.
sealed partial class Lot
{
    /// <summary>Families of fronts. Each has its own window shapes, relief and top.</summary>
    enum Idiom { Tenement, Chicago, Loft, Stucco, Deco, Panel, Frame }
    enum Extra { None, FireEscape, Bays, Rails, Balconies, Boxes, Loggia }
    enum Topper { Flat, Pitched, Mansard, Attic }
    enum Edge : byte { Street, Side, Party, Rear, Well }

    /// <summary>Colours and window styles of one front. Low, Mid and High are the first floors, the shaft and the top floor.</summary>
    struct Front { public Idiom Id; public Mat Wall, Base, Crown, Trim, Party, Metal; public Fac Low, Mid, High; public Trim Frame; public float Bay; }

    /// <summary>How a slice is cut: which sides are party walls, a slot in the front (Notch), light wells, and what is added. Round = a full front on every side; Roof below 0 = bare roof.</summary>
    struct Cut { public bool Left, Right, Plinth, NoSills, Rear, Round; public int Notch, NotchN, Low, Roof; public float NotchD, Well; public Extra Extra; public Topper Top; }

    static readonly uint[] DarkBricks = { 0x6F4740, 0x7A5145, 0x5F4A42, 0x58504C, 0x80594A }, PaleBricks = { 0x86736A, 0x9A8B7C, 0xABA08F, 0xB6AFA2, 0x7D6E66 };
    static readonly uint[] Stuccos = { 0xC9C2B2, 0xC2B59C, 0xB9AFA1, 0xCDC8BD, 0xAFA799, 0xA8ADA8, 0xBFA58C, 0xC4BBA8 }, Stones = { 0xA79D8B, 0x9B9180, 0xB1A897, 0x90887A };
    static readonly uint[] Panels = { 0xB0B1AC, 0x83898A, 0x565C60, 0x9C9686, 0x66716E, 0xBEBDB7, 0x4A5560 }, Metals = { 0x474F46, 0x564639, 0x7F7866, 0x3B464A, 0x8F8775, 0x5A5F62 };
    static readonly Mat Sedum = M(Tex.Leaves, 0x6C7842);

    Front PickFront(Idiom id)
    {
        if (Dry) id = id switch { Idiom.Tenement => Idiom.Stucco, Idiom.Chicago => R.Chance(0.5f) ? Idiom.Stucco : Idiom.Deco, Idiom.Loft => R.Chance(0.35f) ? Idiom.Loft : R.Chance(0.5f) ? Idiom.Panel : Idiom.Stucco, _ => id };
        var f = new Front { Id = id, Frame = Trim.Stone, Bay = 3f, Party = M(Tex.Brick, R.Pick<uint>(0x77655A, 0x826F62, 0x6A5C54)), Trim = M(Tex.Ashlar, R.Pick(Stones)), Metal = M(Tex.Plain, R.Pick(Metals)) };
        switch (id)
        {
            case Idiom.Tenement: f.Wall = M(Tex.Brick, R.Pick(DarkBricks), true); f.Base = R.Chance(0.6f) ? M(Tex.Ashlar, R.Pick(Stones)) : f.Wall.Mul(0.88f); f.Low = Fac.BrickTall; f.Mid = R.Chance(0.5f) ? Fac.BrickSash : Fac.BrickTall; f.High = Fac.BrickArch; f.Bay = 2.8f; break;
            case Idiom.Chicago: f.Wall = M(Tex.Brick, R.Pick(PaleBricks), true); f.Base = M(Tex.Ashlar, R.Pick(Stones)); f.Low = f.Mid = f.High = Fac.BrickTriple; f.Bay = 4.1f; break;
            case Idiom.Loft: f.Wall = M(Tex.Brick, R.Pick(DarkBricks), true); f.Base = f.Wall.Mul(0.86f); f.Low = f.Mid = f.High = Fac.LoftGrid; f.Bay = 4.1f; break;
            case Idiom.Stucco: f.Wall = M(Tex.Plaster, R.Pick(Dry ? Sunny : Stuccos), true); f.Base = R.Chance(0.5f) ? M(Tex.Ashlar, R.Pick(Stones)) : f.Wall.Mul(0.84f); f.Low = Fac.PlasterCasement; f.Mid = Fac.FrenchDoor; f.High = Fac.PlasterCasement; f.Bay = 2.9f; f.Trim = f.Wall.Mul(1.09f); f.Party = M(Tex.Plaster, 0xACA496); break;
            case Idiom.Deco: f.Wall = R.Chance(0.6f) ? (Dry ? M(Tex.Plaster, R.Pick(Sunny), true) : M(Tex.Brick, R.Pick(PaleBricks), true)) : M(Tex.Ashlar, R.Pick(Stones)); f.Base = M(Tex.Ashlar, R.Pick<uint>(0x6E6A64, 0x7F7668, 0x5C5A57)); f.Low = f.Mid = f.High = Fac.BrickPair; f.Bay = 3.3f; f.Metal = M(Tex.Plain, R.Pick<uint>(0x4B5A55, 0x5C4A38, 0x3F4A52)); break;
            case Idiom.Panel: f.Wall = M(Tex.Panel, R.Pick(Panels), true); f.Base = R.Chance(0.5f) ? M(Tex.Brick, R.Pick(DarkBricks)) : M(Tex.Ashlar, 0x6E6A64); f.Crown = R.Chance(0.5f) ? M(Tex.Plank, R.Pick<uint>(0x8B6A4C, 0x765A42, 0x9A7C5C)) : M(Tex.Panel, R.Pick(Panels)); f.Low = Fac.TowerPunched; f.Mid = f.High = Fac.PanelShift; f.Frame = Trim.DarkGrey; f.Bay = 3.5f; f.Trim = M(Tex.Plain, 0x3E4346); f.Party = M(Tex.Panel, 0x8F908B); break;
            default: f.Wall = Dry ? M(Tex.Plaster, R.Pick<uint>(0xD6D1C6, 0xC9C2B4, 0x8E8A82, 0xB8A890, 0x6E6C68), true) : M(Tex.Brick, R.Pick<uint>(0x58504C, 0x6F4740, 0xB3ABA0, 0x7D6E66, 0x4C4846), true); f.Base = f.Wall.Mul(0.9f); f.Low = f.Mid = f.High = Fac.TowerFull; f.Frame = Trim.DarkGrey; f.Bay = 3.9f; f.Trim = M(Tex.Plain, 0x34383B); break;
        }
        if (S.Wealth == 1) { f.Wall = f.Wall.Mul(0.78f); f.Base = f.Base.Mul(0.82f); }
        if (id != Idiom.Panel) f.Crown = f.Wall; return f;
    }

    static Extra ExtraFor(Idiom id, int k) => id switch
    {
        Idiom.Tenement => (k % 3) switch { 0 => Extra.FireEscape, 1 => Extra.Bays, _ => Extra.None },
        Idiom.Chicago => k % 2 == 0 ? Extra.None : Extra.Bays,
        Idiom.Loft => (k % 3) switch { 0 => Extra.None, 1 => Extra.Balconies, _ => Extra.FireEscape },
        Idiom.Stucco => (k % 3) switch { 0 => Extra.Rails, 1 => Extra.Balconies, _ => Extra.Bays },
        Idiom.Deco => k % 3 == 1 ? Extra.Bays : Extra.None,
        Idiom.Panel => (k % 3) switch { 0 => Extra.Balconies, 1 => Extra.Boxes, _ => Extra.Loggia },
        _ => k % 2 == 0 ? Extra.Loggia : Extra.Balconies
    };
    static Topper TopFor(Idiom id, int k) => id switch
    {
        Idiom.Tenement => k % 4 == 3 ? Topper.Mansard : Topper.Flat,
        Idiom.Stucco when Dry => k % 5 is 1 or 3 ? Topper.Pitched : Topper.Flat, Idiom.Stucco => (k % 5) switch { 1 => Topper.Pitched, 2 => Topper.Attic, 3 => Topper.Mansard, _ => Topper.Flat },
        Idiom.Panel or Idiom.Frame => k % 2 == 1 ? Topper.Attic : Topper.Flat,
        Idiom.Loft => k % 3 == 1 ? Topper.Attic : Topper.Flat,
        _ => Topper.Flat
    };

    // ------------------------------------------------------------ outlines

    static Vector2 Normal(Vector2 a, Vector2 b) { var e = (b - a).Normalized(); return new(-e.Y, e.X); }

    /// <summary>Polygon whose edges move outwards by their own distance.</summary>
    static Vector2[] Shift(Vector2[] p, Func<int, float> dist)
    {
        int n = p.Length; var o = new Vector2[n];
        for (int i = 0; i < n; i++)
        {
            int h = (i + n - 1) % n; Vector2 n0 = Normal(p[h], p[i]), n1 = Normal(p[i], p[(i + 1) % n]); float d0 = dist(h), d1 = dist(i), c = n0.Dot(n1), k = 1 - c * c;
            o[i] = k < 0.02f ? p[i] + n1 * d1 : p[i] + n0 * ((d0 - c * d1) / k) + n1 * ((d1 - c * d0) / k);
        }
        return o;
    }

    /// <summary>Moulding along the marked edges of a footprint, cut off square where a party wall starts.</summary>
    void Ledge(Vector2[] p, bool[] on, float y0, float y1, float outBy, Mat m, bool under = true)
    {
        var o = Shift(p, i => on[i] ? outBy : 0); int n = p.Length;
        for (int i = 0; i < n; i++)
        {
            if (!on[i]) continue; int j = (i + 1) % n;
            Quad(V3(o[i], y0), V3(o[j], y0), V3(o[j], y1), V3(o[i], y1), m); Quad(V3(o[i], y1), V3(o[j], y1), V3(p[j], y1), V3(p[i], y1), m);
            if (under) Quad(V3(p[i], y0), V3(p[j], y0), V3(o[j], y0), V3(o[i], y0), m, 0.6f, 0.6f);
            if (!on[(i + n - 1) % n]) Quad(V3(p[i], y0), V3(o[i], y0), V3(o[i], y1), V3(p[i], y1), m);
            if (!on[j]) Quad(V3(o[j], y0), V3(p[j], y0), V3(p[j], y1), V3(o[j], y1), m);
        }
    }

    /// <summary>Flat roof with a parapet and coping that stay inside the lot at party walls.</summary>
    void StreetRoof(Vector2[] p, bool[] open, float y, float parapet, Mat skin, Mat wall, Mat party, Mat coping, bool[] face = null)
    {
        Cap(p, y, skin); float yt = y + parapet; Top = MathF.Max(Top, yt); int n = p.Length; var o = Shift(p, i => open[i] ? 0.06f : 0); var q = Shift(p, _ => -0.32f); var lod = To;
        for (int i = 0; i < n; i++)
        {
            int j = (i + 1) % n; var m = (face ?? open)[i] ? wall : party; for (int l = 1; l <= 2; l++) { To = lod & (Lod)l; float ym = l == 2 ? yt + 0.08f : yt; Quad(V3(p[i], y), V3(p[j], y), V3(p[j], ym), V3(p[i], ym), m); Quad(V3(q[j], y), V3(q[i], y), V3(q[i], ym), V3(q[j], ym), m, 0.6f); } To = lod;
            Quad(V3(o[i], yt + 0.08f), V3(o[j], yt + 0.08f), V3(q[j], yt + 0.08f), V3(q[i], yt + 0.08f), coping);
            To = lod & Lod.Near; Quad(V3(o[i], yt - 0.02f), V3(o[j], yt - 0.02f), V3(o[j], yt + 0.08f), V3(o[i], yt + 0.08f), coping); Quad(V3(q[j], yt), V3(q[i], yt), V3(q[i], yt + 0.08f), V3(q[j], yt + 0.08f), coping); To = lod;
        }
    }

    /// <summary>Projecting cornice: corona in both meshes, frieze and brackets near only.</summary>
    void CrownMould(Vector2[] p, bool[] on, float y, float size, Mat m, float gap)
    {
        var s = To; Ledge(p, on, y - size * 0.42f, y, size * 0.75f, m); To &= Lod.Near; Ledge(p, on, y - size * 1.2f, y - size * 0.42f, size * 0.12f, m); Ledge(p, on, y - size * 1.38f, y - size * 1.2f, size * 0.26f, m);
        if (gap > 0) for (int i = 0; i < p.Length; i++)
            {
                if (!on[i]) continue; Vector3 a = V3(p[i]), b = V3(p[(i + 1) % p.Length]); float len = (b - a).Length(); if (len < 1.2f) continue; int n = Math.Max(1, (int)(len / gap)); Push(OnWall(a, b));
                for (int k = 0; k <= n; k++) { float x = Mathf.Lerp(0.14f, len - 0.14f, (float)k / n); Box(x - 0.11f, y - size * 1.12f, 0, x + 0.11f, y - size * 0.42f, size * 0.55f, m, Side.Front | Side.Left | Side.Right | Side.Bottom); }
                Pop();
            }
        To = s;
    }

    // ------------------------------------------------------------ relief on one wall

    void Piers(Vector3 a, Vector3 b, int n, float y0, float y1, float depth, float width, Mat m)
    {
        float len = (b - a).Length(); Push(OnWall(a, b));
        for (int i = 0; i <= n; i++) { float x = Math.Clamp(len * i / n, width / 2, len - width / 2); Box(x - width / 2, y0, 0, x + width / 2, y1, depth, m, Side.Front | Side.Left | Side.Right | Side.Top); }
        Pop();
    }

    /// <summary>Panels between the windows of one floor and the next.</summary>
    void Spandrels(Vector3 a, Vector3 b, int n, float y0, float fh, int floors, Fac style, Mat m, float depth)
    {
        var t = FacadeStyles.Rect(style); float bw = (b - a).Length() / n; Push(OnWall(a, b));
        for (int f = 1; f < floors; f++) for (int i = 0; i < n; i++) Box((i + t.X) * bw, y0 + (f - 1 + t.W) * fh + 0.05f, 0, (i + t.Y) * bw, y0 + (f + t.Z) * fh - 0.1f, depth, m, Side.Front | Side.Top | Side.Bottom);
        Pop();
    }

    void Relief(in Front f, Vector3 a, Vector3 b, float y0, float fh, int low, int mid, int high, bool sills)
    {
        float len = (b - a).Length(); int n = Math.Max(1, (int)MathF.Round(len / f.Bay)), all = low + mid + high; float bw = len / n, y1 = y0 + low * fh, y2 = y1 + mid * fh, y3 = y2 + high * fh; if (len < f.Bay * 0.55f) return;
        switch (f.Id)
        {
            case Idiom.Tenement: if (sills) { Sills(a, b, y0, fh, low, f.Bay, f.Low, f.Trim, false); Sills(a, b, y1, fh, mid, f.Bay, f.Mid, f.Trim); Sills(a, b, y2, fh, high, f.Bay, f.High, f.Trim, false); } break;
            case Idiom.Chicago: Piers(a, b, n, y0, y3, 0.24f, 0.72f, f.Wall); if (sills) Spandrels(a, b, n, y0, fh, all, f.Mid, f.Trim, 0.05f); if (sills) Sills(a, b, y0, fh, all, f.Bay, f.Mid, f.Trim, false); break;
            case Idiom.Loft: Piers(a, b, n, y0, y3, 0.26f, 0.85f, f.Wall); if (sills) Sills(a, b, y0, fh, all, f.Bay, f.Mid, f.Trim); break;
            case Idiom.Deco: Piers(a, b, n, y0, y3, 0.3f, 0.6f, f.Wall); if (all < 16) Spandrels(a, b, n, y0, fh, all, f.Mid, f.Metal, 0.07f); break;
            case Idiom.Stucco:
                if (!sills) break; Sills(a, b, y0, fh, low, f.Bay, f.Low, f.Trim, false); Sills(a, b, y2, fh, high, f.Bay, f.High, f.Trim, false); var t = FacadeStyles.Rect(f.Mid); Push(OnWall(a, b));
                for (int k = 0; k < mid; k++) for (int i = 0; i < n; i++)
                    {
                        float x0 = (i + t.X) * bw, x1 = (i + t.Y) * bw, ya = y1 + (k + t.Z) * fh, yb = y1 + (k + t.W) * fh; Quad(new(x0 - 0.16f, ya, 0.05f), new(x0, ya, 0.05f), new(x0, yb, 0.05f), new(x0 - 0.16f, yb, 0.05f), f.Trim); Quad(new(x1, ya, 0.05f), new(x1 + 0.16f, ya, 0.05f), new(x1 + 0.16f, yb, 0.05f), new(x1, yb, 0.05f), f.Trim);
                        Box(x0 - 0.2f, yb, 0, x1 + 0.2f, yb + (k == 0 ? 0.26f : 0.16f), k == 0 ? 0.2f : 0.07f, f.Trim, Side.Front | Side.Top | Side.Bottom);
                    }
                Pop(); break;
            case Idiom.Frame:
                Piers(a, b, n, y0, y3, 0.2f, 0.52f, f.Wall); Push(OnWall(a, b)); for (int k = 0; k <= all; k++) { float y = y0 + k * fh; Box(0, y - 0.3f, 0, len, y + 0.18f, 0.2f, f.Wall, Side.All & ~Side.Back); } Pop(); break;
        }
    }

    // ------------------------------------------------------------ one slice

    /// <summary>One slice of a street building from its first upper floor (y0) up, with roof. Returns the height of the main roof.</summary>
    float Slice(Front f, float x0, float x1, float zB, float zF, float y0, float fh, int floors, Cut c)
    {
        bool attic = c.Top == Topper.Attic && floors > 2 && zF - zB > 9; if (attic) floors--; else if (c.Top == Topper.Attic) c.Top = Topper.Flat;
        if (c.Top is Topper.Pitched or Topper.Mansard) { c.NotchN = 0; c.Well = 0; }
        float w = x1 - x0, ye = y0 + floors * fh, zm = (zB + zF) / 2; int n = Math.Max(1, (int)MathF.Round(w / f.Bay)); float b = w / n; var lod = To;
        var pts = new List<Vector2>(); var tag = new List<Edge>(); void P(float x, float z, Edge e) { pts.Add(new(x, z)); tag.Add(e); }
        Edge left = c.Left ? Edge.Party : Edge.Side, right = c.Right ? Edge.Party : Edge.Side; float na = x0 + c.Notch * b, nb = na + c.NotchN * b, zn = zF - c.NotchD;
        if (c.NotchN > 0)
        {
            if (na > x0 + 0.1f) { P(x0, zF, Edge.Street); P(na, zF, Edge.Side); }
            P(na, zn, Edge.Street); if (nb < x1 - 0.1f) { P(nb, zn, Edge.Side); P(nb, zF, Edge.Street); P(x1, zF, right); } else P(x1, zn, right);
        }
        else { P(x0, zF, Edge.Street); P(x1, zF, right); }
        bool well = c.Well > 0 && zF - zB > 10; float q = c.Well;
        if (well && c.Right) { P(x1, zm + 2, Edge.Well); P(x1 - q, zm + 2, Edge.Well); P(x1 - q, zm - 2, Edge.Well); P(x1, zm - 2, Edge.Party); }
        P(x1, zB, c.Round ? Edge.Side : Edge.Rear); P(x0, zB, left);
        if (well && c.Left) { P(x0, zm - 2, Edge.Well); P(x0 + q, zm - 2, Edge.Well); P(x0 + q, zm + 2, Edge.Well); P(x0, zm + 2, Edge.Party); }
        var p = pts.ToArray(); int k = p.Length; bool[] open = new bool[k], street = new bool[k]; for (int i = 0; i < k; i++) { open[i] = tag[i] != Edge.Party; street[i] = tag[i] is Edge.Street or Edge.Side; }

        // walls: base floors, shaft and top floor in their own styles
        int low = Math.Min(c.Low, floors - 1), high = floors - low >= 2 ? 1 : 0, mid = floors - low - high; float y1 = y0 + low * fh, y2 = y1 + mid * fh; Fac rear = f.Party.Tex == Tex.Brick ? Fac.BrickTall : Fac.SlabPunched;
        for (int i = 0; i < k; i++)
        {
            Vector3 a = V3(p[i]), e = V3(p[(i + 1) % k]), ay = a with { Y = y0 }, ey = e with { Y = y0 };
            if (c.Plinth) Quad(a, e, ey, ay, tag[i] == Edge.Party ? f.Party : f.Base.Mul(0.9f));
            if (tag[i] == Edge.Party) { Blind(ay, ey, ye, f.Party, f.Mid, f.Frame, f.Bay, floors); continue; }
            if (tag[i] is Edge.Rear or Edge.Well) { Wall(ay, ey, ye, f.Party.Facade(rear, f.Frame), 3.2f, floors); continue; }
            if (low > 0) Wall(ay, ey, y1, f.Base.Facade(f.Low, f.Frame), f.Bay, low);
            if (mid > 0) Wall(ay with { Y = y1 }, ey with { Y = y1 }, y2, f.Wall.Facade(f.Mid, f.Frame), f.Bay, mid);
            if (high > 0) Wall(ay with { Y = y2 }, ey with { Y = y2 }, ye, f.Crown.Facade(f.High, f.Frame), f.Bay, high);
            To = lod & Lod.Near; Relief(f, a, e, y0, fh, low, mid, high, !c.NoSills); To = lod;
        }
        To = lod & Lod.Near;
        if (low > 0) Ledge(p, street, y1 - 0.16f, y1 + 0.1f, f.Id is Idiom.Panel or Idiom.Frame ? 0.06f : 0.16f, f.Trim);
        if (high > 0 && mid > 0 && f.Id is Idiom.Tenement or Idiom.Chicago or Idiom.Stucco) Ledge(p, street, y2 - 0.12f, y2 + 0.08f, 0.12f, f.Trim);
        if (f.Id == Idiom.Panel) for (int i = 1; i < floors; i += floors > 14 ? 3 : 1) Ledge(p, street, y0 + i * fh - 0.05f, y0 + i * fh + 0.05f, 0.04f, f.Trim);
        To = lod;

        // top
        float yr = ye, mx = w / 2;
        if (c.Top == Topper.Pitched)
        {
            var tiles = R.Chance(Dry ? 0.95f : 0.35f) ? M(Tex.ClayTile, R.Pick(Clays)) : M(Tex.Shingle, R.Pick(Shingles)); const float pitch = 0.6f; RowRoof(x0, x1, zB, zF, ye, pitch, tiles, f.Trim); yr = ye + (zF - zB) / 2 * pitch; Tri(new(x1, ye, zF), new(x1, ye, zB), new(x1, yr, zm), f.Party); Tri(new(x0, ye, zB), new(x0, ye, zF), new(x0, yr, zm), f.Party);
            int dn = Math.Max(1, n / 2); for (int i = 0; i < dn; i++) Dormer(x0 + (i + 0.5f) * w / dn, zF - 1.4f, ye + 1.4f * pitch + 0.1f, 1.5f, 1.4f, 0.55f, 3f, f.Wall, tiles, f.Trim, Fac.WinCasement, f.Frame); Chimney(x0 + 0.7f, zm - 1f, ye, yr + 1.1f, 0.8f, 1.5f, 0x7A5145);
        }
        else if (c.Top == Topper.Mansard)
        {
            var slate = M(Tex.Shingle, R.Pick<uint>(0x4A5058, 0x4F4B4B, 0x565A52)); Mansard(x0, x1, zB, zF, ye, slate, f.Trim); CrownMould(p, street, ye + 0.05f, 0.6f, f.Trim, 1.2f); yr = ye + 2.7f;
            for (int i = 0; i < n; i++) if (n < 4 || i % 2 == 0 || i == n - 1) Dormer(x0 + (i + 0.5f) * b, zF - 0.22f, ye + 0.4f, 1.35f, 1.6f, 0.55f, 1.5f, f.Trim, M(Tex.SeamRoof, 0x5C6466), f.Trim, Fac.WinSash, f.Frame);
            Chimney(x0 + 0.55f, zm, ye + 1f, yr + 1.5f, 0.8f, 1.8f, 0x7A5145); AcUnit(x0 + w * 0.6f, yr, zm - 1); Vent(x0 + w * 0.4f, yr, zm + 1);
        }
        else
        {
            float par = attic ? 0.45f : f.Id is Idiom.Panel or Idiom.Frame ? 0.65f : 0.95f; var cope = f.Id == Idiom.Stucco ? f.Trim : f.Id is Idiom.Panel or Idiom.Frame ? f.Trim : M(Tex.Ashlar, 0x9C9384); StreetRoof(p, open, ye, par, R.Pick(Roofing, Roofing, RoofLight, RoofGravel), f.Id == Idiom.Panel ? f.Crown : f.Wall, f.Party, cope, street);
            Push(OnWall(new(x0, 0, zF), new(x1, 0, zF))); bool centre = c.NotchN == 0 && n >= 3;
            switch (f.Id)
            {
                case Idiom.Tenement:
                    Pop(); CrownMould(p, street, ye + par + 0.02f, 0.85f, f.Metal, 1.3f); Push(OnWall(new(x0, 0, zF), new(x1, 0, zF)));
                    if (centre && R.Chance(0.6f)) { float hw2 = MathF.Min(w * 0.2f, 1.7f), y = ye + par; Box(mx - hw2, y, -0.2f, mx + hw2, y + 0.7f, 0.3f, f.Metal, Side.Ring | Side.Top); Tri(new(mx - hw2 - 0.15f, y + 0.7f, 0.36f), new(mx + hw2 + 0.15f, y + 0.7f, 0.36f), new(mx, y + 1.35f, 0.36f), f.Metal); Tri(new(mx + hw2 + 0.15f, y + 0.7f, -0.2f), new(mx - hw2 - 0.15f, y + 0.7f, -0.2f), new(mx, y + 1.35f, -0.2f), f.Metal); Quad(new(mx + hw2 + 0.15f, y + 0.7f, 0.36f), new(mx + hw2 + 0.15f, y + 0.7f, -0.2f), new(mx, y + 1.35f, -0.2f), new(mx, y + 1.35f, 0.36f), f.Metal); Quad(new(mx - hw2 - 0.15f, y + 0.7f, -0.2f), new(mx - hw2 - 0.15f, y + 0.7f, 0.36f), new(mx, y + 1.35f, 0.36f), new(mx, y + 1.35f, -0.2f), f.Metal); Top = MathF.Max(Top, y + 1.35f); }
                    break;
                case Idiom.Chicago: Pop(); CrownMould(p, street, ye + 0.12f, 0.55f, f.Trim, 0); Push(OnWall(new(x0, 0, zF), new(x1, 0, zF))); if (c.NotchN == 0) for (int i = 0; i <= n; i++) { float x = Math.Clamp(i * b, 0.4f, w - 0.4f); Box(x - 0.4f, ye, -0.34f, x + 0.4f, ye + par + 0.45f, 0.24f, f.Trim, Side.Ring | Side.Top); } break;
                case Idiom.Loft:
                    To = lod & Lod.Near; if (c.NotchN == 0) for (float x = 0.5f; x < w - 0.3f; x += 0.85f) Box(x - 0.2f, ye + 0.05f, 0, x + 0.2f, ye + 0.5f, 0.16f, f.Wall, Side.Front | Side.Left | Side.Right | Side.Bottom); To = lod;
                    if (centre) { float a = b * (n / 2 - (n % 2 == 0 ? 1 : 0)), e = b * (n / 2 + 1); Box(a, ye + par, -0.32f, e, ye + par + 0.9f, 0.02f, f.Wall, Side.Ring); Box(a - 0.06f, ye + par + 0.9f, -0.38f, e + 0.06f, ye + par + 1.0f, 0.1f, cope, Side.All); Top = MathF.Max(Top, ye + par + 1); } break;
                case Idiom.Stucco: Pop(); CrownMould(p, street, ye + 0.1f, 0.5f, f.Trim, 0); Push(OnWall(new(x0, 0, zF), new(x1, 0, zF))); break;
                case Idiom.Deco: if (c.NotchN == 0) for (int i = 0; i <= n; i++) { float x = Math.Clamp(i * b, 0.3f, w - 0.3f), up = par + 0.35f + 1.5f * MathF.Max(0, 1 - MathF.Abs(i - n / 2f) / (n / 2f)); Box(x - 0.3f, ye, -0.32f, x + 0.3f, ye + up, 0.3f, f.Wall, Side.Ring | Side.Top, f.Trim); Top = MathF.Max(Top, ye + up); } break;
                case Idiom.Panel: Pop(); Ledge(p, street, ye + par - 0.02f, ye + par + 0.16f, 0.45f, f.Trim); for (int i = 0; i < k; i++) if (street[i]) { int j = (i + 1) % k; Quad(V3(p[j], ye + par), V3(p[i], ye + par), V3(p[i], ye + par + 0.16f), V3(p[j], ye + par + 0.16f), f.Trim); } Push(OnWall(new(x0, 0, zF), new(x1, 0, zF))); break;
            }
            Pop();
            if (attic) { Penthouse(x0 + (w > 9 ? 1f : 0.4f), x1 - (w > 9 ? 1f : 0.4f), zB + 0.8f, (c.NotchN > 0 ? zn : zF) - 2.5f, ye, fh, f, zF - 0.5f); yr = ye + fh; }
            else if (c.Roof >= 0) RoofScape(x0 + 0.5f, zB + 0.5f, x1 - 0.5f, (c.NotchN > 0 ? zn : zF) - 0.5f, ye, c.Roof, f.Party);
        }
        Adorn(f, c, x0, x1, zB, zF, y0 + low * fh, fh, floors - low, n, na, nb);
        return yr;
    }

    /// <summary>Balconies, bay windows, fire escapes and the like on the floors above y0.</summary>
    void Adorn(in Front f, in Cut c, float x0, float x1, float zB, float zF, float y0, float fh, int floors, int n, float na, float nb)
    {
        float w = x1 - x0, b = w / n; var lod = To; bool modern = f.Id is Idiom.Panel or Idiom.Frame; var glass = M(Tex.Plain, 0x8FA9A8); var solid = f.Id == Idiom.Panel ? f.Crown : f.Trim; bool glazed = modern && R.Chance(0.6f); int odd = R.I(2);
        Push(OnWall(new(x0, 0, zF), new(x1, 0, zF)));
        int s0 = c.NotchN > 0 ? c.Notch : -1, s1 = s0 + c.NotchN; bool Slot(int i) => i >= s0 && i < s1;
        switch (c.Extra)
        {
            case Extra.FireEscape: if (!Slot(n - 1)) FireEscape((n - 0.5f) * b, y0 + 0.5f, fh, floors); break;
            case Extra.Bays:
                {
                    int count = Math.Max(1, (int)MathF.Round(n / 3f)); float bw = Math.Clamp(b * 1.15f, 2.4f, 3.6f); int up = floors - (floors > 2 ? 1 : 0); if (up < 1) break;
                    for (int i = 0; i < count; i++) { int at = Math.Min(n - 1, (int)((i + 0.5f) * n / count)); if (Slot(at)) continue; float cx = Math.Clamp((at + 0.5f) * b, Math.Min(bw / 2 + 0.05f, w / 2), Math.Max(w - bw / 2 - 0.05f, w / 2)); BayStack(cx, bw, 0.85f, y0 + 0.12f, fh, up, f.Id == Idiom.Tenement && odd == 0 ? f.Metal : f.Wall, Fac.HouseTall, f.Frame, f.Trim, Roofing); }
                    break;
                }
            case Extra.Rails:
                To = lod & Lod.Near; for (int k = 0; k < floors - 1; k++) for (int i = 0; i < n; i++) if (k == 0 || (i + k) % 2 == odd) { float u = (i + 0.5f) * b, y = y0 + k * fh; Box(u - b * 0.32f, y - 0.02f, 0, u + b * 0.32f, y + 0.1f, 0.42f, f.Trim, Side.All & ~Side.Back); Railing(new(u - b * 0.3f, y + 0.1f, 0.38f), new(u + b * 0.3f, y + 0.1f, 0.38f), 0.95f, Black, 0.24f); }
                To = lod; break;
            case Extra.Balconies:
                for (int i = 0; i < n; i++) { if (Slot(i) || (n < 3 ? i != 0 : n < 5 ? i % 2 != 0 : i % 3 != odd)) continue; float u = (i + 0.5f) * b; int up = floors - (f.Id == Idiom.Stucco && floors > 2 ? 1 : 0); if (modern) BalconyStack(u, b * 0.9f, 1.4f, y0 + 0.1f, fh, up, Conc, glazed ? glass : solid, glazed, glazed ? glass : solid); else if (floors > 6) BalconyStack(u, b * 0.86f, 1.2f, y0 + 0.1f, fh, up, ConcDark, f.Metal, false, f.Metal); else IronBalconies(u, b * 0.86f, y0 + 0.1f, fh, up); }
                break;
            case Extra.Boxes:
                {
                    int count = Math.Max(1, n / 3); for (int i = 0; i < count; i++) { int at = Math.Min(n - 1, (int)((i + 0.5f) * n / count)); if (Slot(at)) continue; int from = (i + odd) % 2 == 0 && floors > 2 ? 1 : 0; float bw = MathF.Min(b * 1.0f, 4f); BoxBay(Math.Clamp((at + 0.5f) * b, Math.Min(bw / 2 + 0.1f, w / 2), Math.Max(w - bw / 2 - 0.1f, w / 2)), bw, 1.0f, y0 + from * fh, fh, floors - from - (from == 0 && floors > 2 ? 1 : 0), f.Crown, Fac.TowerFull, f.Frame, f.Trim); }
                    break;
                }
        }
        // slabs and railings across the slot in the front; the far mesh gets one patterned sheet
        if (c.NotchN > 0 && c.Extra == Extra.Loggia && (lod & Lod.Far) != 0) { To = lod & Lod.Far; var m = (glazed ? glass : solid).Facade(Fac.BalconyFar, Trim.Grey); m.Bay = (nb - na) / c.NotchN; m.Floor = fh; Quad(new(na - x0, y0, -0.05f), new(nb - x0, y0, -0.05f), new(nb - x0, y0 + floors * fh, -0.05f), new(na - x0, y0 + floors * fh, -0.05f), m, new(0, 0), new(c.NotchN, floors), 0); To = lod; }
        if (c.NotchN > 0 && c.Extra == Extra.Loggia)
            for (int k = 0; k < floors; k++)
            {
                float a = na - x0, e = nb - x0, y = y0 + k * fh; To = lod & Lod.Near; Box(a, y - 0.2f, -c.NotchD, e, y + 0.02f, -0.03f, Conc, Side.Front | Side.Top | Side.Bottom); var rail = glazed ? glass : solid;
                if (glazed || modern && odd == 0 || floors > 8) { Quad(new(a, y + 0.06f, -0.08f), new(e, y + 0.06f, -0.08f), new(e, y + 1.05f, -0.08f), new(a, y + 1.05f, -0.08f), rail); To = lod & Lod.Near; Quad(new(e, y + 0.06f, -0.1f), new(a, y + 0.06f, -0.1f), new(a, y + 1.05f, -0.1f), new(e, y + 1.05f, -0.1f), rail.Mul(0.85f)); Box(a, y + 1.05f, -0.12f, e, y + 1.1f, -0.05f, Steel, Side.Front | Side.Top | Side.Back); To = lod; }
                else Railing(new(a, y + 0.02f, -0.1f), new(e, y + 0.02f, -0.1f), 1.05f, Black, 0.2f); for (int q = 0; q < c.NotchN; q++) Hang(Haunt.Balcony, Mathf.Lerp(a, e, q / (float)c.NotchN), 0.1f - c.NotchD, Mathf.Lerp(a, e, (q + 1f) / c.NotchN), -0.1f, y + 0.02f, 1.05f);
            }
        Pop();
        if (c.Rear) { Push(OnWall(new(x1, 0, zB), new(x0, 0, zB))); int m = Math.Max(1, (int)MathF.Round(w / 3.2f)); for (int i = 1; i < m; i += 3) if (modern) BalconyStack((i + 0.5f) * w / m, 2.9f, 1.4f, y0 + 0.1f, fh, floors, Conc, glazed ? glass : solid, glazed, glazed ? glass : solid); else if (floors > 6) BalconyStack((i + 0.5f) * w / m, 2.8f, 1.2f, y0 + 0.1f, fh, floors, ConcDark, f.Metal, false, f.Metal); else IronBalconies((i + 0.5f) * w / m, 2.8f, y0 + 0.1f, fh, floors); Pop(); }
    }

    /// <summary>Stack of balconies with iron railings; the far mesh keeps slabs only. Tall blocks use sheet metal fronts instead.</summary>
    void IronBalconies(float cx, float w, float y0, float fh, int floors)
    {
        var s = To; const float d = 1.15f; float gap = floors > 3 ? 0.38f : 0.24f;
        for (int k = 0; k < floors; k++)
        {
            float y = y0 + k * fh; To = s; Box(cx - w / 2, y - 0.16f, 0, cx + w / 2, y, d, ConcDark, Side.Front | Side.Top | Side.Bottom); To = s & Lod.Near; Box(cx - w / 2, y - 0.16f, 0, cx + w / 2, y, d, ConcDark, Side.Left | Side.Right);
            Railing(new(cx - w / 2 + 0.03f, y, d - 0.04f), new(cx + w / 2 - 0.03f, y, d - 0.04f), 1f, Black, gap); for (int q = -1; q <= 1; q += 2) Railing(new(cx + q * (w / 2 - 0.04f), y, 0.02f), new(cx + q * (w / 2 - 0.04f), y, d - 0.04f), 1f, Black, gap); Hang(Haunt.Balcony, cx - w / 2, 0.05f, cx + w / 2, d - 0.04f, y, 1f);
        }
        To = s;
    }

    /// <summary>Rectangular glazed box standing out from a wall, in a wall frame.</summary>
    void BoxBay(float cx, float w, float d, float y0, float fh, int floors, Mat wall, Fac style, Trim frame, Mat trim)
    {
        if (floors < 1) return; float a = cx - w / 2, b = cx + w / 2, y1 = y0 + floors * fh; var m = wall.Facade(style, frame); m.Floor = fh; m.Bay = w / Math.Max(1, (int)MathF.Round(w / 3.4f)); int n = Math.Max(1, (int)MathF.Round(w / 3.4f));
        Quad(new(a, y0, d), new(b, y0, d), new(b, y1, d), new(a, y1, d), m, new(0, 0), new(n, floors), 0); Quad(new(b, y0, d), new(b, y0, 0), new(b, y1, 0), new(b, y1, d), wall); Quad(new(a, y0, 0), new(a, y0, d), new(a, y1, d), new(a, y1, 0), wall); Quad(new(a, y1, d), new(b, y1, d), new(b, y1, 0), new(a, y1, 0), trim);
        var s = To; To &= Lod.Near; Quad(new(a, y0, 0), new(b, y0, 0), new(b, y0, d), new(a, y0, d), trim, 0.6f, 0.6f);
        // a slim frame around the box
        Box(a - 0.08f, y1, 0, b + 0.08f, y1 + 0.16f, d + 0.14f, trim, Side.Front | Side.Left | Side.Right | Side.Top | Side.Bottom); Box(a - 0.08f, y0 - 0.14f, 0, b + 0.08f, y0, d + 0.14f, trim, Side.Front | Side.Left | Side.Right | Side.Top | Side.Bottom); Box(a - 0.08f, y0, 0, a, y1, d + 0.14f, trim, Side.Front | Side.Left | Side.Right); Box(b, y0, 0, b + 0.08f, y1, d + 0.14f, trim, Side.Front | Side.Left | Side.Right);
        To = s;
    }

    // ------------------------------------------------------------ roofs

    /// <summary>Glazed top storey set back behind a planted terrace that reaches to zEdge.</summary>
    void Penthouse(float x0, float x1, float z0, float z1, float y, float h, in Front f, float zEdge)
    {
        if (x1 - x0 < 3 || z1 - z0 < 3) return; var p = Rect(x0, z0, x1, z1); var skin = f.Id == Idiom.Panel ? f.Crown : M(Tex.Panel, 0x6A6F71); Walls(p, y, y + h, skin.Facade(Fac.TowerFull, Trim.DarkGrey), 3.4f, 1); var o = Grow(p, 0.55f); Cap(o, y + h + 0.2f, RoofLight); Band(p, y + h, y + h + 0.2f, 0.55f, f.Trim.Tex == Tex.Plain ? f.Trim : DarkSteel); Top = MathF.Max(Top, y + h + 0.2f);
        var lod = To; Flat(x0, z1, x1, zEdge, y + 0.04f, M(Tex.Plank, 0x8C7A66)); To = lod & Lod.Near; Railing(new(x0, y + 0.3f, zEdge), new(x1, y + 0.3f, zEdge), 0.8f, DarkSteel, 0.3f); int n = Math.Max(1, (int)((x1 - x0) / 4.5f));
        for (int i = 0; i < n; i++) { float x = x0 + (i + 0.5f) * (x1 - x0) / n; Push(0, y, 0); RoofPlanter(x - 1.2f, zEdge - 0.45f, 1.8f); Pop(); if (i % 2 == 0) TableSet2(x + 0.6f, y + 0.04f, zEdge - 1.2f); }
        Hang(Haunt.Roof, x0, z1 + 0.1f, x1, zEdge, y + 0.04f, 1.06f); To = lod; float ys = y + h + 0.2f; AcUnit((x0 * 2 + x1) / 3, ys, z0 + 2.2f, 1.8f, 1f, 1.3f); if (x1 - x0 > 9) { AcUnit((x0 + x1 * 2) / 3, ys, z0 + 2.4f, 1.6f, 1f, 1.2f); if (R.Chance(0.5f)) RoofSolarFlat(x0 + 1.2f, z1 - 0.6f, ys, (int)((x1 - x0 - 2.4f) / 1.05f), 2); } Vent(x1 - 1, ys, z0 + 1);
    }
    void RoofPlanter(float x, float z, float w) { var s = Save(); To &= Lod.Near; Rigid(x, z, Fit.RigidTop); BoxC(x, 0, z, w, 0.5f, 0.6f, M(Tex.Plain, 0x5C5E60), Side.NoBottom, Bark); for (int i = 0; i < 2; i++) { Push(x + (i - 0.5f) * w / 2, 0.45f, z); Dome(0, 0, 0, 0.42f, 1.3f, 6, 2, i == 0 ? Hedging : Sedum); Pop(); } Load(s); }

    /// <summary>What stands on a flat roof. kind: 0 plant, 1 deck, 2 planted roof, 3 solar panels, 4 water tank.</summary>
    void RoofScape(float x0, float z0, float x1, float z1, float y, int kind, Mat wall)
    {
        float w = x1 - x0, d = z1 - z0; if (w < 3.4f || d < 5) { Vent((x0 + x1) / 2, y, (z0 + z1) / 2); return; }
        float sw = MathF.Min(3.4f, w * 0.45f), side = R.Sign(), sx = side > 0 ? x1 - sw / 2 - 0.5f : x0 + sw / 2 + 0.5f, a = side > 0 ? x0 + 0.4f : x0 + sw + 1f, b = side > 0 ? x1 - sw - 1f : x1 - 0.4f, zd = z0 + d * 0.45f; if (w < 9) { a = x0 + 0.3f; b = x1 - 0.3f; }
        LiftHouse(sx, y, z0 + 2.4f, sw, 2.7f, 3.6f, wall); if (w > 19 && d > 9) LiftHouse(x0 + x1 - sx, y, z0 + 2.2f, 2.8f, 2.4f, 3f, wall);
        switch (kind % 5)
        {
            case 1: RoofGarden((a + b) / 2, y, z1 - MathF.Min(d * 0.45f, 4.6f) / 2 - 0.3f, MathF.Min(b - a, 9f), MathF.Min(d * 0.45f, 4.6f)); if (w > 9) AcUnit((x0 + x1) / 2, y, z0 + 2f); break;
            case 2:
                Flat(a, zd, b, z1 - 0.3f, y + 0.09f, Sedum); if (w > 9) Flat((a + b) / 2 - 0.5f, zd, (a + b) / 2 + 0.5f, z1 - 0.3f, y + 0.11f, Slabs); { var s = To; To &= Lod.Near; for (int i = 0; i < 3 + (int)(w / 5); i++) { Push(R.F(a + 0.5f, b - 0.5f), y + 0.09f, R.F(zd + 0.4f, z1 - 0.8f)); Dome(0, 0, 0, R.F(0.25f, 0.5f), 0.9f, 6, 2, M(Tex.Leaves, R.Pick<uint>(0x7F7A46, 0x55683A, 0x8A6E55))); Pop(); } To = s; }
                if (w > 9) AcUnit((x0 + x1) / 2, y, z0 + 2f); break;
            case 3: RoofSolarFlat(a + 0.3f, z1 - 0.5f, y, Math.Max(1, (int)((b - a - 0.6f) / 1.05f)), Math.Max(1, (int)(d * 0.5f / 2f))); if (w > 9) AcUnit((x0 + x1) / 2, y, z0 + 2f); break;
            default:
                for (int i = 0; i < 2 + (int)(w / 7); i++) AcUnit(R.F(a + 0.9f, b - 0.9f), y, R.F(zd, z1 - 0.9f), R.F(1.2f, 2.2f), R.F(0.9f, 1.3f), R.F(1f, 1.4f)); if (kind % 5 == 4 && d > 9 && !Dry) WaterTank((x0 + x1) / 2, y, z0 + d * 0.4f, w < 9 ? 1.2f : 1.6f);
                if (w > 8) { var s = Save(); To &= Lod.Near; Rigid((a + b) / 2, zd, Fit.RigidTop); Box(a + 0.5f, y + 0.3f, zd - 0.9f, b - 0.5f, y + 0.8f, zd - 0.4f, M(Tex.Panel, 0x9DA0A0)); Load(s); } break;
        }
        Vent(R.F(a, b), y, z0 + 0.8f); Vent(R.F(a, b), y, zd - 1.4f, 1f);
    }

    // ------------------------------------------------------------ ground floors

    /// <summary>Ground floor of a slice with shops set back between piers, and a door to the flats. Fills the slice from 0 to h. Returns the number of shops.</summary>
    int Storefronts(in Front f, float x0, float x1, float zB, float zF, float h, bool hall, int k0, bool sides = true)
    {
        var lod = To; if (sides) { Blind(new(x1, 0, zF), new(x1, 0, zB), h, f.Party, Fac.Shopfront, Trim.DarkGrey, 4f, 1); Blind(new(x0, 0, zB), new(x0, 0, zF), h, f.Party, Fac.Shopfront, Trim.DarkGrey, 4f, 1); }
        Quad(new(x1, 0, zB), new(x0, 0, zB), new(x0, h, zB), new(x1, h, zB), f.Party); BackWall(x0, x1, zB, h, Steel, 9f, true, x1 - x0 > 12f, S.Look != Look.ShopSmall); To = lod & Lod.Far; Quad(new(x0, 0, zF), new(x1, 0, zF), new(x1, h, zF), new(x0, h, zF), f.Base); To = lod;
        float w = x1 - x0, b = w; const float rec = 0.75f; Push(OnWall(new(x0, 0, zF), new(x1, 0, zF)));
        if (hall && w > 6.8f)
        {
            b -= 2.0f; To = lod & Lod.Near; float c = b + 1.0f; Box(b, 0, -rec, w - 0.01f, h, 0.0f, f.Base, Side.Front | Side.Left | Side.Right); Box(c - 0.85f, 0, 0, c + 0.85f, 3.35f, 0.1f, f.Trim, Side.Front | Side.Left | Side.Right | Side.Top); Push(0, 0, 0.1f); Door(c, 0.08f, 1.05f, 2.25f, R.Pick(DoorCols), f.Trim); Pane(c - 0.5f, 2.5f, c + 0.5f, 3.1f, 0.03f, Fac.WinSmall, Trim.DarkGrey); Pop(); Box(c - 0.95f, 3.35f, 0, c + 0.95f, 3.5f, 0.75f, f.Metal, Side.All); LetterBoxes(c - 0.72f, 1.5f, 2); To = lod;
        }
        int n = Math.Max(1, (int)MathF.Round(b / 6.6f)); float u = b / n; int aw0 = R.I(4);
        for (int i = 0; i < n; i++) ShopBay(i * u, (i + 1) * u, h - 1.15f, h - 0.35f, rec, k0 + i, f.Base, ((aw0 + i) % 4) switch { 0 => 1, 2 => 2, _ => 0 }, R.Chance(0.5f));
        To = lod & Lod.Near; Box(0, h - 0.36f, -0.05f, w, h + 0.06f, 0.2f, f.Trim, Side.Front | Side.Top | Side.Bottom); To = lod; Pop(); return n;
    }

    /// <summary>One shop behind the building line, in a wall frame: piers, lit soffit, window, door, fascia with sign.</summary>
    void ShopBay(float u0, float u1, float top, float h, float rec, int slot, Mat pier, int awning, bool doorLeft)
    {
        var s = To; float pw = 0.34f, a = u0 + pw, b = u1 - pw, dw = 1.2f; bool wide = b - a > 3.2f; var bm = Fill(Hue.Board, slot);
        To = s & Lod.Far; if (To != 0) { var m = Glass.Facade(Fac.WinShop, Trim.DarkGrey); m.Bay = (b - a) / 2; m.Floor = top - 0.4f; Quad(new(a, 0.4f, 0.03f), new(b, 0.4f, 0.03f), new(b, top, 0.03f), new(a, top, 0.03f), m, new(0, 0), new(2, 1), 0); }
        To = s & Lod.Near; Box(u0 + 0.01f, 0, -rec, a, h, 0.12f, pier, Side.Front | Side.Left | Side.Right); Box(b, 0, -rec, u1 - 0.01f, h, 0.12f, pier, Side.Front | Side.Left | Side.Right); Box(u0 - 0.02f, 0, 0, a + 0.05f, 0.5f, 0.18f, pier.Mul(0.8f), Side.Front | Side.Left | Side.Right | Side.Top); Box(b - 0.05f, 0, 0, u1 + 0.02f, 0.5f, 0.18f, pier.Mul(0.8f), Side.Front | Side.Left | Side.Right | Side.Top);
        Quad(new(a, 0.085f, 0), new(b, 0.085f, 0), new(b, 0.085f, -rec), new(a, 0.085f, -rec), Slabs); Glow(1f, 1f); Quad(new(a, top, 0.04f), new(a, top, -rec), new(b, top, -rec), new(b, top, 0.04f), OffWhite, 0.8f, 0.8f); BoxC((a + b) / 2, top - 0.04f, -rec * 0.45f, (b - a) * 0.7f, 0.04f, 0.1f, LampGlow, Side.Bottom | Side.Front);
        Push(0, 0, -rec); float d0 = doorLeft ? a : b - dw, d1 = d0 + dw, g0 = wide && doorLeft ? d1 + 0.1f : a, g1 = wide && !doorLeft ? d0 - 0.1f : b; if (!wide) { d0 = (a + b - dw) / 2; d1 = d0 + dw; }
        if (wide)
        {
            Box(g0, 0, 0, g1, 0.45f, 0.1f, bm.Mul(0.8f), Side.Front | Side.Top); Pane(g0, 0.45f, g1, top, 0.04f, Fac.WinShop, Trim.DarkGrey, Math.Max(1, (int)MathF.Round((g1 - g0) / 1.8f))); float gx = doorLeft ? d1 : d0 - 0.1f; Box(gx, 0, 0, gx + 0.1f, top, 0.12f, DarkSteel, Side.Front | Side.Left | Side.Right);
        }
        else { Pane(a, 0.1f, d0 - 0.05f, top, 0.04f, Fac.WinShop, Trim.DarkGrey); Pane(d1 + 0.05f, 0.1f, b, top, 0.04f, Fac.WinShop, Trim.DarkGrey); }
        Pane(d0, 0.09f, d1, 2.35f, 0.02f, Fac.WinDoor, Trim.DarkGrey); Pane(d0, 2.42f, d1, top, 0.02f, Fac.WinShop, Trim.DarkGrey); Box(d0, 2.35f, 0, d1, 2.42f, 0.08f, DarkSteel, Side.Front | Side.Bottom | Side.Top); Pop();
        Box(a, top, 0, b, h + 0.02f, 0.05f, bm, Side.Front | Side.Bottom); To = s; BrandSign(slot, (a + b) / 2, (top + h) / 2, MathF.Min(b - a, 4.6f), h - top - 0.04f, 0.07f, false);
        if (awning > 0) BrandAwning(a, b, top + 0.02f, 1.25f, slot, awning == 2, 0.6f); To = s;
    }

    /// <summary>Entrance to flats at the wall plane. kind: 0 stone surround, 1 stoop, 2 glazed lobby.</summary>
    void Entry(float y0, int kind, in Front f)
    {
        if (kind == 0) { FlatEntrance(y0, f.Trim); return; }
        if (kind == 1) { var l = To; To &= Lod.Near; Stoop(0, y0, f.Base.Tex == Tex.Ashlar ? f.Base : Conc, f.Trim, f.Frame); To = l; return; }
        var s = To; To &= Lod.Near; float t = y0 + 2.75f; Box(-2.2f, y0, 0, 2.2f, t + 0.15f, 0.14f, DarkSteel, Side.Front | Side.Left | Side.Right | Side.Top); Push(0, 0, 0.14f); Pane(-2.05f, y0 + 0.1f, -0.98f, t, 0.03f, Fac.WinShop, Trim.DarkGrey); Pane(0.98f, y0 + 0.1f, 2.05f, t, 0.03f, Fac.WinShop, Trim.DarkGrey); Door(0, y0, 1.7f, 2.3f, 0, DarkSteel, false, true); Pop();
        Box(-2.5f, t + 0.15f, 0, 2.5f, t + 0.36f, 1.7f, f.Id == Idiom.Panel ? f.Crown : DarkSteel, Side.All); BoxC(0, t + 0.11f, 0.95f, 3.6f, 0.05f, 0.12f, LampGlow, Side.Bottom | Side.Front); BoxC(-2.3f, y0, 1.55f, 0.09f, t + 0.15f - y0, 0.09f, DarkSteel, Side.Ring); Box(-2.45f, 0, 0, 2.45f, y0 - 0.02f, 1.1f, Conc, Side.Front | Side.Left | Side.Right | Side.Top); Steps(0.4f, 1.1f, 2.6f, y0 - 0.02f, Conc); To = s;
        Planter(-1.7f, 0.75f, 1.0f, 0.45f);
    }

    /// <summary>Strip between a block of flats and the pavement. kind: 0 hedge, 1 railing, 2 low wall, 3 patios.</summary>
    void FrontYard(float x0, float x1, float zF, float doorX, int kind, in Front f)
    {
        if (hd - zF < 1.2f) return; const float pw = 1.1f; if (doorX > x0) { Pave(doorX - pw, zF, doorX + pw, hd, Slabs, 0.082f); Glow(0.1f, 0.6f); }
        for (int s = 0; s < 2; s++)
        {
            float a = s == 0 ? x0 + 0.15f : MathF.Max(x0 + 0.15f, doorX + pw + 0.1f), b = s == 0 ? doorX - pw - 0.1f : x1 - 0.15f; if (b - a < 1.2f) continue;
            if (kind == 3) { Pave(a, zF, b, hd - 0.7f, M(Tex.Plank, 0x8C7A66), 0.079f); Hedge(a, hd - 0.4f, b, hd - 0.4f, 0.5f, 0.95f); int n = Math.Max(1, (int)((b - a) / 4f)); for (int i = 1; i < n; i++) { float x = a + i * (b - a) / n; FenceWood(x, zF, x, hd - 0.7f, 1.3f, 0x7E6A54); } if (b - a > 2.5f) TableSet((a + b) / 2, (zF + hd - 0.7f) / 2, false, 0xD8D5CC); continue; }
            Pave(a, zF, b, hd - 0.1f, R.Chance(0.5f) ? Bark : Lawn, 0.077f); if (kind == 0) Hedge(a, hd - 0.4f, b, hd - 0.4f, 0.55f, 0.85f); else if (kind == 1) FenceSteel(a, hd - 0.15f, b, hd - 0.15f, 1f, 0x202224, 0.2f); else GardenWall(a, hd - 0.18f, b, hd - 0.18f, 0.6f, f.Wall.Unpainted(), Conc);
            for (float x = a + 0.6f; x < b - 0.3f; x += R.F(1f, 1.7f)) Shrub(x, zF + R.F(0.5f, 0.8f), R.F(0.32f, 0.5f), R.F(0.4f, 0.9f), R.Pick<uint>(0x4C6130, 0x3F5530, 0x6B7340, 0x7A5A52));
            if (b - a > 5) Tree((a + b) / 2, hd - 1.2f, 4.5f, 7f);
        }
    }

    /// <summary>
    /// Everything behind a street building down to the rear lot line. Any depth works. kind: 0 garden with a little parking, 1 parking court, 2 all garden.
    /// Cars stand there only when a drive leads to them (MakeLane): in rows when there is room for an aisle, else in a short column beside the drive.
    /// </summary>
    void RearCourt(float zB, int kind)
    {
        bool was = _snug; _snug = true; if (!was && !_lawn) SideLawns(-hd, zB); if (_lane == 0) { Garden(zB, -hd); _snug = was; return; } if (S.Park == 1) { Mouth(zB); _snug = was; return; }
        Unsqueeze(); float s = _lane, lw = _laneW, d = zB + hd, lx = s * (hw - lw / 2), l0 = MathF.Min(s * (hw - 0.1f), s * (hw - lw + 0.12f)), l1 = MathF.Max(s * (hw - 0.1f), s * (hw - lw + 0.12f)), taken = lw, zp = -hd; float X0(float a, float b) => MathF.Min(s * a, s * b); float X1(float a, float b) => MathF.Max(s * a, s * b); _neck = zB; _least = 3.1f / (lw - 0.15f); // x below counts towards the drive
        if (d >= 11.7f && (kind == 1 || d >= 21))
        {
            // rows across the back, the aisle meets the drive
            int want = Want, across = (int)((_lotW - 1f) / BayW); bool two = kind == 1 && d >= 17.6f && want > across; zp = -hd + (two ? 17f : 11.6f); float za = -hd + 8.5f, far = MathF.Max(-hw + 0.5f, hw - 0.5f - BayW * (kind == 1 ? two ? want - (int)(lw / BayW) : want : Math.Min(want, 6))); if (two) far = want >= 2 * across ? -hw + 0.5f : MathF.Max(-hw + 0.5f, hw - 0.5f - BayW * MathF.Ceiling((want + lw / BayW) / 2)); if (far + hw > 3.4f) { Pave(X0(-hw + 0.1f, far - 0.5f), -hd, X1(-hw + 0.1f, far - 0.5f), zp, Lawn, 0.0705f); for (float z = -hd + 3; z < zp - 1; z += 6) Tree(s * (far - hw - 0.5f) / 2, z, 5, 9); Hedge(s * (far - 0.8f), -hd + 0.4f, s * (far - 0.8f), zp - 0.4f, 0.6f, 1.1f); } Pave(X0(far - 0.5f, hw), -hd, X1(far - 0.5f, hw), zp, Tarmac, 0.07f); Bays(X0(far, hw - 0.5f), -hd + 0.4f, X1(far, hw - 0.5f), -hd + 5.4f, false, 1); if (two) Bays(X0(far, hw - lw - 0.2f), zp - 5.2f, X1(far, hw - lw - 0.2f), zp - 0.2f, false, -1);
            Route((lx, hd), (lx, za), (s * (far + 1.4f), za)); if (lw > 5) Route((lx, hd), (lx, za), (s * (hw - 1.6f), za)); if (!two) Dumpster(s * (far + 1.2f), zp - 0.8f, 180); LampPost(s * (far - 0.15f), -hd + 0.3f, 5); Pave(l0, zp - 0.2f, l1, hd, Tarmac, 0.0705f);
        }
        else
        {
            int n = Math.Min(Math.Min(Want, kind == 0 ? 4 : 5), (int)((d - 0.8f) / BayW)); float a = hw - lw - 5.1f; Pave(l0, -hd + 0.3f, l1, hd, Tarmac, 0.0705f); Pave(X0(a - 0.1f, hw - lw + 0.2f), -hd + 0.3f, X1(a - 0.1f, hw - lw + 0.2f), -hd + 0.5f + n * BayW, Tarmac, 0.07f); Bays(X0(a, a + 5), -hd + 0.4f, X1(a, a + 5), -hd + 0.4f + n * BayW, true, -_lane); Route((lx, hd), (lx, -hd + 1.7f)); taken = lw + 5.3f;
        }
        _least = 0; if (_lotW - taken > 2.6f) { Squeeze(taken); Garden(zB, zp); Unsqueeze(); } Squeeze(lw);
    }

    /// <summary>Garden between a building and zp: terrace, path, trees, and something to do in each 12 m stretch. Fenced where it ends at the lot line.</summary>
    void Garden(float zB, float zp)
    {
        float d = zB - zp; bool back = zp < -hd + 0.1f; if (d < 0.3f) return; if (d < 3.2f) { Pave(-hw, zp, hw, zB, Slabs, 0.071f); if (d > 1.2f) { Bin(hw - 0.8f, zB - 0.6f); Bin(hw - 1.5f, zB - 0.6f, 0x2F4A66); } return; }
        float g = zB - zp; if (g < 1.4f) return; Pave(-hw, zp, hw, zB, Lawn, 0.071f); float t = MathF.Min(2.4f, g * 0.5f); Pave(-hw, zB - t, hw, zB, R.Chance(0.5f) ? Slabs : M(Tex.Paver, 0x8E8578), 0.08f);
        uint wood = R.Pick<uint>(0x7E6A54, 0x8A6B4A, 0x6E655A); for (int k = -1; k <= 1; k += 2) if (k != _lane) FenceWood(k * (hw - 0.06f), zB, k * (hw - 0.06f), zp, 1.7f, wood); if (!back) Hedge(-hw + 0.5f, zp + 0.4f, hw - 0.5f, zp + 0.4f, 0.6f, 1.2f); else FenceWood(hw, -hd + 0.1f, -hw, -hd + 0.1f, 1.7f, wood);
        Bin(hw - 0.7f, zB - 0.6f); Bin(hw - 1.4f, zB - 0.6f, 0x2F4A66); for (float x = -hw + 2.2f; x < hw - 2; x += 6.5f) if (R.Chance(0.6f)) TableSet(x, zB - 1.2f, R.Chance(0.4f), R.Pick(AwningCols)); if (g < 5) { for (float x = -hw + 1; x < hw; x += 1.8f) Shrub(x, zp + 1f, 0.5f, 0.9f); return; }
        // the garden: a path down the middle, trees along the sides, and something to do in each 12 m stretch
        float g1 = zB - t, len = g1 - zp - 1; Pave(-0.65f, zp, 0.65f, g1, Slabs, 0.082f); int rows = Math.Max(1, (int)(len / 6.5f)), cols = Math.Max(1, (int)(W / 13));
        for (int i = 0; i < rows; i++) { float z = g1 - (i + 0.5f) * len / rows; for (int k = -1; k <= 1; k += 2) for (int j = 0; j < cols; j++) { float x = k * Mathf.Lerp(1.8f, hw - 1.6f, cols == 1 ? 0.9f : (j + 0.75f) / cols); if (R.Chance(0.8f)) Tree(x, z + R.F(-1.2f, 1.2f), 5, 9.5f); } }
        if (W > 11 && len > 6) for (int i = 0; i < Math.Max(1, (int)(len / 12)); i++)
            {
                float z = g1 - (i + 0.5f) * len / Math.Max(1, (int)(len / 12)), x = hw * 0.45f * (i % 2 == 0 ? 1 : -1); int what = (Var + i) % 4;
                if (what == 0) { for (int k = 0; k < 3; k++) GardenBed(x + (k - 1) * 1.6f, z, 1.1f, 2.6f, k); } else if (what == 1) { Pave(x - 2.4f, z - 2f, x + 2.4f, z + 2f, Pebbles, 0.084f); TableSet(x - 1f, z, true, 0x2F5A43); Bench(x + 1.6f, z, -90); } else if (what == 2 && W > 20 && len > 9) PlaySet(x, z, false); else { Bench(x, z + 1.4f, 0); FlowerBed(x, z - 0.6f, 1.2f, R.Pick<uint>(0x9A5A66, 0xB08A3E, 0x7A6AA0)); }
                Bench(-0.65f * (i % 2 == 0 ? 1 : -1) - 0.5f * (i % 2 == 0 ? 1 : -1), z + 2, i % 2 == 0 ? 90 : -90);
            }
        if (W > 9) LampPost(0.95f, g1 - len * 0.5f, 3f);
    }

    /// <summary>Where the slices of a wide building meet, as fractions of its width.</summary>
    static float[] Divide(float w, int v)
    {
        if (w < 13) return new[] { 0f, 1 };
        if (w < 20) return (v % 3) switch { 0 => new[] { 0f, 1 }, 1 => new[] { 0f, 0.44f, 1 }, _ => new[] { 0f, 0.6f, 1 } };
        if (w < 28) return (v % 3) switch { 0 => new[] { 0f, 0.5f, 1 }, 1 => new[] { 0f, 0.3f, 0.7f, 1 }, _ => new[] { 0f, 0.36f, 1 } };
        if (w < 36) return (v % 3) switch { 0 => new[] { 0f, 0.26f, 0.54f, 0.78f, 1 }, 1 => new[] { 0f, 0.28f, 0.72f, 1 }, _ => new[] { 0f, 0.4f, 0.66f, 1 } };
        int n = (int)MathF.Round(w / (v % 2 == 0 ? 10.5f : 13f)); var a = new float[n + 1]; for (int i = 0; i <= n; i++) a[i] = Math.Clamp((i + (i > 0 && i < n ? 0.16f * ((i * 7 + v) % 3 - 1) : 0)) / n, 0, 1); return a;
    }
    static readonly int[] StepUp = { 0, 1, 0, -1, 1, 0, -1 };

    // ------------------------------------------------------------ walk-up apartments

    void WalkUp()
    {
        int v = Var; bool low = S.Stage <= 2; /* Middle density: two or three floors */ int floors = low && v % 4 == 1 ? 2 : BuildingFactory.Floors(S.Look, S.Stage); const float fh = 3.1f, y0 = 0.62f; float zF = hd - 2.4f, zB = MathF.Max(zF - Math.Clamp(D * 0.5f, 11f, 15f), -hd + 1f); Base(Lawn, 0x86827A); int yard = S.Stage >= 6 ? 2 : v % 3 == 0 ? 1 : 0; MakeLane(zB, yard);
        bool apart = v % 2 == 0; var at = Divide(W, v); int m = at.Length - 1; var body = PickFront(v switch { 1 => Idiom.Stucco, 3 => Idiom.Panel, 5 => Idiom.Chicago, _ => Idiom.Frame });
        for (int i = 0; i < m; i++)
        {
            float x0 = -hw + W * at[i], x1 = -hw + W * at[i + 1]; bool middle = !apart && m >= 3 && i % 2 == 1; var f = apart ? PickFront((Idiom)((v * 2 + i * 3) % 7)) : body; if (!apart && i % 2 == 1) (f.Wall, f.Crown) = f.Id == Idiom.Panel ? (f.Crown, f.Wall) : (f.Wall.Mul(0.9f), f.Crown);
            int fl = Math.Clamp(floors + (apart ? StepUp[(v + i * 2) % 7] : middle ? 1 : i % 2 == 1 ? -1 : 0), 2, low ? 3 : 99), n = Math.Max(1, (int)MathF.Round((x1 - x0) / f.Bay)); float b = (x1 - x0) / n, z = zF - (middle ? 1.5f : 0);
            var c = new Cut { Left = true, Right = true, Plinth = true, Low = 1, Well = x1 - x0 > 9.5f ? 1.4f : 0, Extra = ExtraFor(f.Id, v + i), Top = TopFor(f.Id, v / 2 + i), Roof = (v + i * 2) % 5, Rear = S.Wealth > 1 }; if (low && c.Top == Topper.Attic) c.Top = Topper.Flat;
            int door = n / 2; if (c.Extra == Extra.Loggia && n >= 2) { c.Notch = n / 2; c.NotchN = 1; c.NotchD = 1.6f; } else if (c.Extra == Extra.Loggia) c.Extra = Extra.Balconies;
            Slice(f, x0, x1, zB, z, y0, fh, fl, c); if (x1 - x0 > 4.9f) { Push(OnWall(new(x1, 0, zB), new(x0, 0, zB))); BackDoor((x1 - x0) / MathF.Round((x1 - x0) / 3.2f) * 0.85f, y0, f.Trim); Pop(); } float dx = x0 + (door + 0.5f) * b; bool main = apart || m == 1 || (m >= 3 ? middle : i == 0);
            if (main) { Push(dx, 0, c.NotchN > 0 ? z - c.NotchD : z); Entry(y0, (v + i) % 3, f); Pop(); }
            FrontYard(x0, x1, z, main ? dx : x0 - 5, (v + i) % 4, f); if (main) { if (c.NotchN > 0) Pave(dx - 1.1f, z - c.NotchD, dx + 1.1f, z, Slabs, 0.082f); if (x1 - x0 > 11) BikeRack(dx + 3.2f, hd - 1f, 0, 4); }
        }
        RearCourt(zB, yard);
    }

    // ------------------------------------------------------------ shops with flats above

    void MixedUse()
    {
        int floors = BuildingFactory.Floors(S.Look, S.Stage), v = Var; const float gh = 4.4f, fh = 3.15f; float zF = hd - 0.6f, zB = MathF.Max(-hd + 1.2f, zF - Math.Clamp(D * 0.56f, 11f, 16f)); Base(M(Tex.Concrete, 0x8D8A83), 0x86827A); MakeLane(zB, 1); Forecourt(zF, Slabs, 0.8f);
        bool apart = v % 2 == 0; var at = Divide(W, v + 1); int m = at.Length - 1, shop = 0; var body = PickFront(v switch { 1 => Idiom.Chicago, 3 => Idiom.Frame, 5 => Idiom.Stucco, _ => Idiom.Panel }); bool turret = v == 5 && W > 10;
        for (int i = 0; i < m; i++)
        {
            float x0 = -hw + W * at[i], x1 = -hw + W * at[i + 1]; var f = apart ? PickFront((Idiom)((v * 3 / 2 + i * 3 + 2) % 7)) : body; if (!apart && i % 2 == 1) (f.Wall, f.Crown) = f.Id == Idiom.Panel ? (f.Crown, f.Wall) : (f.Wall.Mul(0.9f), f.Crown);
            int up = Math.Max(1, floors - 1 + (apart ? StepUp[(v + i * 3 + 1) % 7] : m >= 3 && i % 2 == 1 ? 1 : i % 2 == 1 ? -1 : 0)), n = Math.Max(1, (int)MathF.Round((x1 - x0) / f.Bay)), slot = shop; shop += Storefronts(f, x0, x1, zB, zF, gh, true, shop);
            var c = new Cut { Left = true, Right = true, Low = f.Id is Idiom.Deco or Idiom.Tenement && up > 3 ? 1 : 0, Well = x1 - x0 > 9.5f ? 1.4f : 0, Extra = ExtraFor(f.Id, v / 2 + i), Top = TopFor(f.Id, v / 2 + i + 1), Roof = (v + i * 2 + 1) % 5, Rear = S.Wealth > 1 }; if (c.Extra == Extra.FireEscape && S.Wealth == 3) c.Extra = Extra.None;
            if (c.Extra == Extra.Loggia) { c.Notch = n - 1; c.NotchN = 1; c.NotchD = 1.5f; if (n < 2) { c.NotchN = 0; c.Extra = Extra.Boxes; } }
            float yr = Slice(f, x0, x1, zB, zF, gh, fh, up, c); if (c.NotchN > 0) Quad(new(x1 - (x1 - x0) / n, gh + 0.03f, zF), new(x1, gh + 0.03f, zF), new(x1, gh + 0.03f, zF - c.NotchD), new(x1 - (x1 - x0) / n, gh + 0.03f, zF - c.NotchD), Slabs);
            if (turret && i == 0) Turret(x0 + 1.75f, zF - 1.35f, 1.75f, gh + 0.1f, gh + up * fh + 1.6f, fh, f, M(Tex.SeamRoof, 0x5E7A70)); if (v % 3 == 0) { Push(OnWall(new(x0, 0, zF), new(x1, 0, zF))); BrandBlade(slot, (x1 - x0) * (i % 2 == 0 ? 0.33f : 0.66f), gh + 0.45f, 0.95f); Pop(); } if (i == (_lane > 0 ? m - 1 : 0)) Gateway(f, zB, zF, gh, fh, up);
        }
        RearCourt(zB, 1); if (W > 14) Bollards(-hw + 1, hw - 1, hd - 0.2f, 3.5f);
    }

    /// <summary>Round corner turret with a pointed roof.</summary>
    void Turret(float x, float z, float r, float y0, float y1, float fh, in Front f, Mat roof)
    {
        var p = new Vector2[10]; for (int i = 0; i < 10; i++) { float a = MathF.Tau * (i - 0.5f) / 10; p[i] = new(x + MathF.Sin(a) * r, z + MathF.Cos(a) * r); } int fl = Math.Max(1, (int)MathF.Round((y1 - y0) / fh));
        for (int i = 0; i < 10; i++) { Vector3 a = V3(p[i], y0), b = V3(p[(i + 1) % 10], y0); var m = f.Wall.Facade(Fac.HouseTall, f.Frame); m.Bay = (b - a).Length(); m.Floor = (y1 - y0) / fl; Quad(a, b, b with { Y = y1 }, a with { Y = y1 }, m, new(i, 0), new(i + 1, fl), 0); }
        var s = To; To &= Lod.Near; Cap(p, y0, f.Trim, true); for (int i = 0; i <= fl; i++) { float y = y0 + i * (y1 - y0) / fl; Band(p, y - 0.1f, y + 0.12f, 0.1f, f.Trim); } To = s; Cyl(x, z, y1, y1 + 0.3f, r * 1.12f, r * 1.16f, 14, f.Trim, false); Cyl(x, z, y1 + 0.28f, y1 + r * 2.1f, r * 1.2f, 0.04f, 14, roof, false); Top = MathF.Max(Top, y1 + r * 2.1f + 0.5f); To &= Lod.Near; Cyl(x, z, y1 + r * 2.05f, y1 + r * 2.1f + 0.7f, 0.06f, 0.02f, 5, Black, false); To = s;
    }

    // ------------------------------------------------------------ apartment slab: sections of different height on a shared base

    void ApartmentSlab()
    {
        int floors = BuildingFactory.Floors(S.Look, S.Stage), v = Var; const float fh = 3.0f, gh = 4.1f; float zF = hd - Math.Clamp(D * 0.15f, 3.4f, 5.5f), bd = Math.Clamp(D * 0.4f, 12f, 15f), zB = zF - bd - 1.5f; Base(Lawn, 0x86827A); if (S.Park == 1) MakeLane(zB - 1, 2); var lod = To;
        var f = PickFront(v switch { 0 or 5 => Idiom.Panel, 1 => Idiom.Chicago, 2 or 6 => Idiom.Frame, 3 => Idiom.Stucco, 4 => Idiom.Deco, _ => Idiom.Loft }); if (f.Id == Idiom.Stucco) { f.Mid = Fac.SlabPunched; f.Low = f.High = Fac.SlabPunched; f.Bay = 3.2f; }
        // base from lot line to lot line: lobby glass, garden flats, a terrace on top
        var pod = Rect(-hw, zB - 1, hw, zF + 0.8f); bool[] ends = { true, false, true, false }; Wall(new(-hw, 0, zF + 0.8f), new(hw, 0, zF + 0.8f), gh, f.Base.Facade(Fac.Lobby, Trim.DarkGrey), 3.6f); Blind(new(hw, 0, zF + 0.8f), new(hw, 0, zB - 1), gh, f.Party, Fac.Lobby, Trim.DarkGrey, 3.6f, 1); Blind(new(-hw, 0, zB - 1), new(-hw, 0, zF + 0.8f), gh, f.Party, Fac.Lobby, Trim.DarkGrey, 3.6f, 1); Wall(new(hw, 0, zB - 1), new(-hw, 0, zB - 1), gh, f.Party.Facade(Fac.SlabPunched, Trim.DarkGrey), 3.4f);
        StreetRoof(pod, ends, gh, 0.9f, Slabs, f.Base, f.Party, f.Trim); To = lod & Lod.Near; Piers(new(-hw, 0, zF + 0.8f), new(hw, 0, zF + 0.8f), Math.Max(2, (int)(W / 7.2f)), 0, gh, 0.18f, 0.6f, f.Base); To = lod;
        const float core = 3.2f, inset = 1.6f; float xa = -hw + inset, w = W - 2 * inset; int m = Math.Max(2, (int)MathF.Round(w / 14f)); float sw = (w - (m - 1) * core) / m; int prev = 0; var tower = f.Id is Idiom.Panel or Idiom.Frame ? M(Tex.Panel, R.Pick<uint>(0x6F5848, 0x55666C, 0x77705E, 0x5E665A, 0x565C60)) : f.Trim;
        for (int i = 0; i < m; i++)
        {
            int fl = Math.Max(4, floors - 1 + (i == m / 2 ? 1 : -((i + v) % 3))); float x0 = xa + i * (sw + core), x1 = x0 + sw, off = (i + v) % 2 == 0 ? 0 : -1.5f; var g = f; if ((i + v) % 2 == 1) { if (f.Id == Idiom.Panel) (g.Wall, g.Crown) = (f.Crown, f.Wall); else g.Wall = f.Wall.Mul(0.9f); }
            var c = new Cut { Left = i > 0, Right = i < m - 1, NoSills = fl * W > 230, Low = 0, Extra = f.Id switch { Idiom.Panel => v == 0 ? Extra.Balconies : Extra.Loggia, Idiom.Frame => i % 2 == 0 ? Extra.Loggia : Extra.Balconies, Idiom.Chicago or Idiom.Deco => i % 2 == 0 ? Extra.Bays : Extra.Balconies, _ => Extra.Balconies }, Top = (i + v) % 3 == 0 && f.Id != Idiom.Chicago ? Topper.Attic : Topper.Flat, Roof = (v + i * 2) % 5, Rear = true };
            int n = Math.Max(1, (int)MathF.Round(sw / f.Bay)); if (c.Extra == Extra.Loggia) { c.Notch = n / 2; c.NotchN = 1; c.NotchD = 1.6f; } Slice(g, x0, x1, zB + 1.5f + off, zF + off, gh, fh, fl, c);
            if (i > 0) { float yt = gh + Math.Max(fl, prev) * fh + 3.2f; var t = Rect(x0 - core, zB + 1f, x0, zF - 0.4f); Walls(t, gh, yt, tower.Facade(Fac.Stairwell, Trim.DarkGrey), core, Math.Max(fl, prev) + 1); FlatRoof(t, yt, 0.4f, Roofing, tower, DarkSteel); } prev = fl;
        }
        // lobby, garden, parking behind
        Push(0, 0, zF + 0.8f); Entry(0.12f, 2, f); Pop(); FrontYard(-hw, hw, zF + 0.8f, 0, v % 2 == 0 ? 3 : 0, f); for (int k = -1; k <= 1; k += 2) { Tree(k * hw * 0.5f, hd - 1.3f, 6, 9); LampPost(k * 2.2f, hd - 0.7f, 3.2f); } RearCourt(zB - 1, 2);
    }

    // ------------------------------------------------------------ courtyard apartments: wings of different height around a garden

    void CourtyardApartment()
    {
        int v = Var, floors = S.Stage <= 2 ? 3 : S.Stage <= 4 ? 4 : 5; const float fh = 3.05f, y0 = 0.55f; float zF = hd - 2.4f, zB = -hd + (D > 38 ? 12f : 6.8f), ci = zB + Math.Clamp((zF - zB) * 0.4f, 9f, 12.5f); if (zF - ci > 24) { zB += zF - ci - 24; ci = zF - 24; } Base(Lawn, 0x86827A); MakeLane(zB, 1); float wing = Math.Clamp(W * 0.27f, 8.2f, 12f);
        bool ell = v % 4 == 2, comb = W > 44 && v % 2 == 1; var id = v switch { 0 => Idiom.Tenement, 1 => Idiom.Stucco, 2 => Idiom.Chicago, 3 => Idiom.Panel, 4 => Idiom.Deco, 5 => Idiom.Frame, 6 => Idiom.Loft, _ => Idiom.Stucco }; var f = PickFront(id); var lod = To; float xi = hw - wing;
        Extra ex = id switch { Idiom.Tenement or Idiom.Deco or Idiom.Chicago => Extra.Bays, Idiom.Stucco => v == 1 ? Extra.Rails : Extra.Balconies, Idiom.Panel => Extra.Boxes, _ => Extra.Balconies };
        // centre block across the back, then the wings that reach the street
        float mid0 = -xi, mid1 = ell ? hw : xi; var cc = new Cut { Left = true, Right = true, Plinth = true, Low = 1, Extra = ex, Top = v % 3 == 1 && S.Stage > 2 ? Topper.Attic : Topper.Flat, Roof = 1 + v % 3, Rear = true }; Slice(f, mid0, mid1, zB, ci, y0, fh, floors + (v % 2 == 0 && S.Stage > 2 ? 1 : 0), cc);
        for (int k = 0; k < (ell ? 1 : comb ? 3 : 2); k++)
        {
            float x0 = k == 0 ? -hw : k == 1 ? xi : -wing * 0.42f, x1 = k == 0 ? -xi : k == 1 ? hw : wing * 0.42f; var g = f; if (k == 2) g.Wall = f.Wall.Mul(0.92f); int fl = Math.Max(2, floors + (k == 2 ? -1 : (k + v) % 2 == 0 ? 0 : -1));
            var c = new Cut { Left = k == 0, Right = k == 1, Plinth = true, Low = 1, Extra = ex == Extra.Balconies ? Extra.Bays : ex, Top = (k + v) % 3 == 2 && id != Idiom.Stucco && S.Stage > 2 ? Topper.Attic : Topper.Flat, Roof = (v + k * 3) % 5 }; if (id == Idiom.Stucco && v == 7) c.Top = k == 0 ? Topper.Flat : Topper.Pitched; Slice(g, x0, x1, k == 2 ? ci - 0.5f : zB, zF, y0, fh, fl, c); FrontYard(x0, x1, zF, x0 - 5, v % 3, f);
            // tower at the inner front corner of the first wing
            if (k == 0 && v % 2 == 0 && id != Idiom.Loft) { float r = 2.1f; Turret(x1 - r * 0.7f, zF - r * 0.65f, r, y0, y0 + (fl + 1) * fh, fh, f, M(Tex.SeamRoof, R.Pick<uint>(0x5E7A70, 0x4E565C, 0x6A5A4A))); }
        }
        // doors on every side of the court
        float cz = (ci + zF) / 2, bx = (mid0 + mid1) / 2; void DoorAt(Vector3 a, Vector3 b) { Push(OnWall(a, b)); float len = (b - a).Length(); int n = Math.Max(1, (int)MathF.Round(len / f.Bay)); Push((n / 2 + 0.5f) * len / n, 0, 0); Entry(y0, v % 2 == 0 ? 0 : 2, f); Pop(); Pop(); }
        DoorAt(new(-xi, 0, zF), new(-xi, 0, ci)); if (!ell) DoorAt(new(xi, 0, ci), new(xi, 0, zF)); if (!comb) DoorAt(new(mid0, 0, ci), new(mid1, 0, ci));
        // the garden court
        float gx0 = mid0, gx1 = mid1, gw = gx1 - gx0, gd = zF - ci; var path = R.Pick(Slabs, M(Tex.Brick, 0x7A5F52), Pebbles); Pave(gx0, ci, gx1, ci + 1.9f, path, 0.081f); Pave(gx0, ci, gx0 + 1.9f, zF, path, 0.0805f); if (!ell) Pave(gx1 - 1.9f, ci, gx1, zF, path, 0.0805f); Pave(gx0, zF, gx1, hd, path, 0.079f);
        int beds = comb ? 2 : 1; for (int q = 0; q < beds; q++)
        {
            float cx = beds == 1 ? bx : (q == 0 ? (mid0 - wing * 0.42f) / 2 : (mid1 + wing * 0.42f) / 2), hx = beds == 1 ? gw / 2 : (gw - wing * 0.84f) / 4; Pave(cx - 0.9f, ci + 1.9f, cx + 0.9f, zF, path, 0.0815f); if (hx > 4 && gd > 9) { Rigid(cx, cz); Disc(cx, cz, 0.087f, 2.5f, 18, path); Warped(); if (v % 2 == 0) Prop(cx, cz, 0, () => Fountain(1.2f)); else { Planter(cx, cz, 2.2f, 2.2f); Tree(cx, cz, 7, 9); } }
            for (int k = -1; k <= 1; k += 2) for (int j = -1; j <= 1; j += 2) { float qx = cx + k * hx * 0.52f, qz = cz + j * gd * 0.25f; if (hx > 5) { Hedge(qx - hx * 0.22f, qz + gd * 0.12f, qx + hx * 0.22f, qz + gd * 0.12f, 0.5f, 0.6f); Bench(cx + k * 1.6f, cz + j * 2.9f, k > 0 ? -90 : 90); } Tree(qx, qz, 5, 8.5f); Shrub(qx + k * 0.9f, qz - 1f, 0.5f, 0.8f); LampPost(cx + k * 1.25f, cz + j * gd * 0.38f, 2.9f); }
        }
        // gate at the street
        var pier = f.Wall.Unpainted(); void Rail(float a, float b) { if (b - a < 0.8f) return; GardenWall(a, hd - 0.3f, b, hd - 0.3f, 0.7f, pier, Conc); FenceSteel(a, hd - 0.3f, b, hd - 0.3f, 1.6f, 0x25282A, 0.28f); }
        Rail(gx0 + 0.1f, bx - 1.5f); Rail(bx + 1.5f, gx1 - 0.1f); Prop(bx, hd - 0.4f, 0, () => { for (int k = -1; k <= 1; k += 2) { BoxC(k * 1.4f, 0, 0, 0.55f, 2.6f, 0.55f, pier); BoxC(k * 1.4f, 2.6f, 0, 0.7f, 0.14f, 0.7f, Conc, Side.All); } BoxC(0, 2.5f, 0, 2.3f, 0.09f, 0.09f, Black, Side.All); BoxC(0, 2.36f, 0, 0.3f, 0.14f, 0.2f, LampGlow, Side.All); });
        RearCourt(zB, 1);
    }

    // ------------------------------------------------------------ live-work: a studio or workshop with two or three floors above, one per 8 m

    void LiveWork()
    {
        const float gh = 4.2f, fh = 3.1f; float zF = hd - (D > 20 ? 1.6f : 0.8f), zB = MathF.Max(-hd + 2.4f, zF - 13f); Base(M(Tex.Concrete, 0x8D8A83), 0x86827A); MakeLane(zB, 1); int units = Math.Max(1, (int)MathF.Round(W / 8f)), v = Var; float uw = W / units; Forecourt(zF, Slabs, 0.65f); var lod = To;
        for (int i = 0; i < units; i++)
        {
            int k = v + i * 3; float x0 = -hw + i * uw, x1 = x0 + uw; var f = PickFront((k % 8) switch { 0 => Idiom.Tenement, 1 => Idiom.Loft, 2 => Idiom.Frame, 3 => Idiom.Panel, 4 => Idiom.Loft, 5 => Idiom.Stucco, 6 => Idiom.Deco, _ => Idiom.Panel }); int up = 2 + (S.Stage > 3 && k % 3 == 1 ? 1 : 0);
            if (k % 8 is 1 or 4 or 7)
            {
                // workshop: glazed roller door and a side entrance
                Blind(new(x1, 0, zF), new(x1, 0, zB), gh, f.Party, Fac.Shopfront, Trim.DarkGrey, 4f, 1); Blind(new(x0, 0, zB), new(x0, 0, zF), gh, f.Party, Fac.Shopfront, Trim.DarkGrey, 4f, 1); Quad(new(x1, 0, zB), new(x0, 0, zB), new(x0, gh, zB), new(x1, gh, zB), f.Party); Quad(new(x0, 0, zF), new(x1, 0, zF), new(x1, gh, zF), new(x0, gh, zF), f.Base);
                Push(OnWall(new(x0, 0, zF), new(x1, 0, zF))); Pane(0.6f, 0.1f, uw * 0.62f, 3.0f, 0.05f, Fac.WinDark, Trim.DarkGrey, 1, 4); To = lod & Lod.Near; Box(0.38f, 0, 0, 0.6f, 3.2f, 0.2f, DarkSteel, Side.Front | Side.Left | Side.Right); Box(uw * 0.62f, 0, 0, uw * 0.62f + 0.22f, 3.2f, 0.2f, DarkSteel, Side.Front | Side.Left | Side.Right); Box(0.38f, 3.0f, 0, uw * 0.62f + 0.22f, 3.25f, 0.3f, DarkSteel, Side.Front | Side.Top | Side.Bottom);
                Door(uw * 0.84f, 0.1f, 1.05f, 2.2f, R.Pick(DoorCols), f.Trim); Pane(uw * 0.84f - 0.5f, 2.5f, uw * 0.84f + 0.5f, 3.1f, 0.03f, Fac.WinSmall, f.Frame); Box(uw * 0.84f - 0.8f, 3.2f, 0, uw * 0.84f + 0.8f, 3.35f, 0.9f, f.Metal, Side.All); To = lod; BrandSign(i, uw * 0.33f, 3.66f, 3f, 0.75f, 0.1f); To = lod & Lod.Near; Box(0, gh - 0.16f, 0, uw, gh + 0.08f, 0.14f, f.Trim, Side.Front | Side.Top | Side.Bottom); To = lod; Pop();
            }
            else Storefronts(f, x0, x1, zB, zF, gh, true, i);
            var c = new Cut { Left = true, Right = true, Extra = (k % 8) switch { 0 => Extra.Bays, 2 => Extra.Loggia, 3 => Extra.Boxes, 5 => Extra.Rails, 6 => Extra.None, 7 => Extra.Balconies, _ => Extra.None }, Top = k % 8 is 2 or 7 ? Topper.Attic : k % 8 == 5 ? Topper.Pitched : Topper.Flat, Roof = 1 + k % 3 }; if (c.Extra == Extra.Loggia) { c.Notch = 1; c.NotchN = 1; c.NotchD = 1.4f; } if (c.Top == Topper.Attic) up = 3; Slice(f, x0, x1, zB, zF, gh, fh, up, c);
            Push((x0 + x1) / 2, 0, zB, 180); RollDoor(-uw / 2 + 0.6f, -uw / 2 + 3.3f, 0.08f, 2.6f, 0x7E8486); Door(uw / 2 - 1.3f, 0.1f, 0.95f, 2.1f, 0x5C6466, DarkSteel); Pop(); if (hd - zF > 1.2f) { Planter(x0 + 1.2f, hd - 0.55f, 1.4f, 0.5f); if (i % 2 == 0) BikeRack(x1 - 1.5f, zF + 0.7f, 0, 2); }
        }
        RearCourt(zB, 1);
    }
}
