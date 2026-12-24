using System;
using Godot;

namespace CityGame;

// Signs that show the business in the building. The model only says "shop number 2 of this building"; the shader picks the logo
// from the brand given to the instance, so many buildings share one model and still have their own names.
sealed partial class Lot
{
    /// <summary>What a brand quad shows. Loose = letters fixed to the wall behind them.</summary>
    enum Logo { Word, Icon, LooseWord, LooseIcon }
    /// <summary>Brand colours for plain surfaces: sign board, lettering, second colour, neon tube.</summary>
    enum Hue { Board = 4, Ink = 5, Accent = 6, Neon = 7 }

    /// <summary>A surface in the colours of a shop. Works with every texture; striped cloth keeps its white stripes.</summary>
    Mat Fill(Hue hue = Hue.Board, int slot = 0, Tex tex = Tex.Plain) { var m = M(tex, 0x808080); m.Kind = Kind.Brand; m.Style = (byte)((int)hue | (int)Brands.PoolFor(S.Look) << 3); m.Floor = slot / 32f; return m; }

    void LogoQuad(Logo what, int slot, float x0, float y0, float x1, float y1, float z, float u0, float u1, float v0, float v1, Mat? wall = null, Trim letters = Trim.White)
    {
        var m = wall ?? M(Tex.Plain, 0x808080); m.Kind = Kind.Brand; m.Style = (byte)((int)what | (int)Brands.PoolFor(S.Look) << 3); m.Floor = slot / 32f; m.Trim = (byte)letters; bool keep = _prop; _prop = true;
        Quad(new(x0, y0, z), new(x1, y0, z), new(x1, y1, z), new(x0, y1, z), m, new(u0, v1), new(u1, v0), 0); _prop = keep;
    }

    /// <summary>Sign board in a wall frame. The logo keeps its shape; what is left of the board is filled with its edge colour.</summary>
    void BrandSign(int slot, float cx, float cy, float w, float h, float z, bool frame = true, Logo what = Logo.Word)
    {
        float a = what == Logo.Word ? 4 : 1, sw = MathF.Min(w, h * a), sh = sw / a, x0 = cx - w / 2, x1 = cx + w / 2, y0 = cy - h / 2, y1 = cy + h / 2, a0 = cx - sw / 2, a1 = cx + sw / 2, b0 = cy - sh / 2, b1 = cy + sh / 2; const float e = 0.004f;
        LogoQuad(what, slot, a0, b0, a1, b1, z, 0, 1, 0, 1); if (w > sw + 0.02f) { LogoQuad(what, slot, x0, b0, a0, b1, z, e, e, 0, 1); LogoQuad(what, slot, a1, b0, x1, b1, z, 1 - e, 1 - e, 0, 1); }
        if (h > sh + 0.02f) { LogoQuad(what, slot, x0, b1, x1, y1, z, 0, 1, e * 3, e * 3); LogoQuad(what, slot, x0, y0, x1, b0, z, 0, 1, 1 - e * 3, 1 - e * 3); }
        if (!frame) return; var s = To; To &= Lod.Near; bool keep = _prop; _prop = true; Box(x0 - 0.05f, y0 - 0.05f, z - 0.16f, x1 + 0.05f, y1 + 0.05f, z - 0.012f, DarkSteel, Side.Ring | Side.Top | Side.Bottom); _prop = keep; To = s;
    }

    /// <summary>Loose letters on a wall of the given material, lit at night. Black and cream swap places when the wall would swallow them.</summary>
    void BrandLetters(int slot, float cx, float cy, float w, float z, Mat wall, Trim letters, Logo what = Logo.LooseWord) { float h = what == Logo.LooseWord ? w / 4 : w; if (wall.Kind != Kind.Brand && letters != Trim.Bronze) letters = wall.R * 0.3f + wall.G * 0.6f + wall.B * 0.1f > 118 ? Trim.Black : letters == Trim.Black ? Trim.Cream : letters; LogoQuad(what, slot, cx - w / 2, cy - h / 2, cx + w / 2, cy + h / 2, z, 0, 1, 0, 1, wall.Unpainted(), letters); }

    /// <summary>Square logo sign that sticks out over the pavement, in a wall frame. y is its lower edge.</summary>
    void BrandBlade(int slot, float x, float y, float size)
    {
        bool keep = _prop; _prop = true; for (int k = -1; k <= 1; k += 2) { Push(x, 0, 0.22f + size / 2, k * 90); BrandSign(slot, 0, y + size / 2, size, size, 0.07f, false, Logo.Icon); Pop(); }
        var s = To; To &= Lod.Near; Box(x - 0.066f, y, 0.22f, x + 0.066f, y + size, 0.22f + size, Fill(Hue.Board, slot), Side.Front | Side.Back | Side.Top | Side.Bottom); Bar(new(x, y + size * 0.85f, 0), new(x, y + size * 0.85f, 0.24f), 0.05f, 0.05f, DarkSteel); Bar(new(x, y + size * 0.15f, 0), new(x, y + size * 0.15f, 0.24f), 0.05f, 0.05f, DarkSteel); To = s; _prop = keep;
    }

    /// <summary>Tall sign that sticks out from a wall with the name running up it. y is its lower edge.</summary>
    void BrandTall(int slot, float x, float y, float len, float w, bool neon = false)
    {
        bool keep = _prop; _prop = true; for (int k = -1; k <= 1; k += 2) { Push(x, y + len / 2, 0.3f + w / 2, k * 90); Push(new Transform3D(new Basis(Vector3.Back, MathF.PI / 2), Vector3.Zero)); BrandSign(slot, 0, 0, len, w, 0.13f, false); Pop(); Pop(); }
        Box(x - 0.125f, y, 0.3f, x + 0.125f, y + len, 0.3f + w, Fill(Hue.Board, slot), Side.Front | Side.Back | Side.Top | Side.Bottom); var s = To; To &= Lod.Near;
        if (neon) for (int k = 0; k < 2; k++) { float z = k == 0 ? 0.26f : 0.34f + w; Box(x - 0.05f, y - 0.1f, z - 0.04f, x + 0.05f, y + len + 0.1f, z + 0.04f, Fill(Hue.Neon, slot), Side.All); } for (int i = 0; i < 3; i++) { float q = y + len * (0.15f + i * 0.35f); Bar(new(x, q, 0), new(x, q, 0.34f), 0.08f, 0.08f, DarkSteel); } To = s; _prop = keep;
    }

    /// <summary>Lit name on the wall or crown of a tall building, on a dark strip so it reads from far off.</summary>
    void SkySign(Vector3 a, Vector3 b, float y, float w, float z = 0.35f, bool icon = false)
    {
        Push(OnWall(a, b)); float cx = (b - a).Length() / 2; w = MathF.Min(w, cx * 1.8f); float h = icon ? w : w / 4; var dark = M(Tex.Panel, 0x1E2224); BrandLetters(0, cx, y, w, z + 0.012f, dark, Trim.White, icon ? Logo.LooseIcon : Logo.LooseWord); Box(cx - w / 2 - 0.5f, y - h / 2 - 0.3f, 0, cx + w / 2 + 0.5f, y + h / 2 + 0.3f, z, dark, Side.NoBottom | Side.Bottom); Pop();
    }

    // ------------------------------------------------------------ signs at the street

    /// <summary>
    /// Sign of a shop at the edge of the road, readable from both directions of travel when yaw is 90.
    /// kind 0: two posts, box and logo with bulbs; 1: one tall pole; 2: box on a clad base; 3: dark slab with loose letters; 4: low wall.
    /// </summary>
    void StreetSign(float x, float z, int kind, float h = 6, float yaw = 90, int slot = 0)
    {
        if (kind == 4) yaw = 0; if (yaw == 0) x = Math.Clamp(x, -hw + 2.45f, hw - 2.45f); else if (yaw == 90) z = MathF.Min(z, hd - (kind switch { 0 or 1 => 1.9f, 2 => 1.75f, _ => 1.25f })); // stays inside the lot, with its foot out of the bays behind
        var s = Save(); _prop = true; Rigid(x, z); Push(x, Ground, z, yaw); var near = To & Lod.Near; var all = To; var board = Fill(Hue.Board, slot);
        for (int i = Trees.Count - 1; i >= 0; i--) if (MathF.Abs(Trees[i].X - _shift - x) < 3.2f && MathF.Abs(Trees[i].Z - z) < 4.5f) { Trees.RemoveAt(i); Hugs.RemoveAt(i); } // keep it in view
        void Faces(Action a) { for (int k = 0; k < 2; k++) { Push(0, 0, 0, k * 180); a(); Pop(); } }
        switch (kind)
        {
            case 0:
                {
                    float w = 3.6f, sh = 1.1f, y = h - 2.6f; for (int k = -1; k <= 1; k += 2) BoxC(k * 0.6f, 0, 0, 0.22f, k < 0 ? h : y + 0.5f, 0.22f, Fill(Hue.Accent, slot), Side.Ring | Side.Top); Box(-w / 2, y, -0.2f, w / 2, y + sh, 0.2f, board, Side.All); Box(-1.9f, y + sh, -0.17f, -0.1f, y + sh + 1.8f, 0.17f, board, Side.All);
                    Faces(() => BrandSign(slot, 0, y + sh / 2, w - 0.1f, sh - 0.1f, 0.215f, false)); for (int k = 0; k < 2; k++) { Push(-1f, 0, 0, k * 180); BrandSign(slot, 0, y + sh + 0.9f, 1.66f, 1.66f, 0.185f, false, Logo.Icon); Pop(); }
                    To = near; for (int i = 0; i < 9; i++) for (int k = -1; k <= 1; k += 2) BoxC(-w / 2 + 0.2f + i * 0.4f, y - 0.12f, k * 0.16f, 0.12f, 0.12f, 0.12f, LampGlow, Side.All); Box(-1.4f, y - 1.2f, -0.1f, 1.4f, y - 0.35f, 0.1f, White, Side.All); for (int k = 0; k < 2; k++) { Push(0, 0, 0, k * 180); for (int i = 0; i < 3; i++) Box(-1.2f, y - 0.62f - i * 0.22f, 0.1f, 1.2f - i * 0.45f, y - 0.5f - i * 0.22f, 0.112f, Black, Side.Front); Pop(); } break;
                }
            case 1:
                {
                    float w = 3.4f, sh = 0.86f; BoxC(0, 0, 0, 0.34f, h - 2, 0.34f, Tier == 1 ? Fill(Hue.Accent, slot) : DarkSteel, Side.Ring); Box(-1.05f, h - 2.1f, -0.2f, 1.05f, h, 0.2f, board, Side.All); Box(-w / 2, h - 3.1f, -0.18f, w / 2, h - 3.1f + sh, 0.18f, board, Side.All);
                    Faces(() => { BrandSign(slot, 0, h - 1.05f, 2f, 2f, 0.215f, false, Logo.Icon); BrandSign(slot, 0, h - 3.1f + sh / 2, w - 0.08f, sh - 0.06f, 0.195f, false); }); break;
                }
            case 2:
                {
                    float w = 3.2f; var stone = M(Tier == 3 ? Tex.Ashlar : Tex.Brick, Tier == 3 ? 0x9C9384u : 0x8E5F4Cu); Box(-0.65f, 0, -0.3f, 0.65f, h - 1.6f, 0.3f, stone, Side.Ring | Side.Top); Box(-w / 2, h - 1.6f, -0.24f, w / 2, h, 0.24f, board, Side.All); Faces(() => BrandSign(slot, 0, h - 0.8f, w - 0.12f, 1.44f, 0.255f, false)); To = near; Box(-w / 2 - 0.08f, h, -0.32f, w / 2 + 0.08f, h + 0.12f, 0.32f, DarkSteel, Side.All); break;
                }
            case 3:
                {
                    var slab = M(Tex.Panel, 0x23272A); float w = 1.9f; Box(-w / 2, 0, -0.2f, w / 2, h, 0.2f, slab, Side.Ring | Side.Top); Faces(() => { BrandLetters(slot, 0, h - 1.05f, 1.35f, 0.212f, slab, Trim.Cream, Logo.LooseIcon); BrandLetters(slot, 0, h - 2.2f, 1.8f, 0.212f, slab, Trim.Cream); }); To = near; Box(-w / 2 - 0.02f, 0.25f, -0.23f, w / 2 + 0.02f, 0.33f, 0.23f, LampGlow, Side.Ring); BoxC(0, 0, 0, w + 0.5f, 0.12f, 0.9f, M(Tex.Ashlar, 0x9C9384)); break;
                }
            default:
                {
                    var wall = Tier == 3 ? M(Tex.Ashlar, 0xA79D8B) : Tier == 2 ? M(Tex.Brick, 0x8E5F4C) : M(Tex.Plaster, 0xC9C2B0); Box(-2.3f, 0, -0.28f, 2.3f, 0.45f, 0.28f, wall, Side.Ring | Side.Top); Box(-2.1f, 0.45f, -0.18f, 2.1f, 1.62f, 0.18f, wall, Side.Ring | Side.Top); Faces(() => BrandSign(slot, 0, 1.05f, 3.9f, 0.96f, 0.2f)); To = near; Box(-2.2f, 1.62f, -0.26f, 2.2f, 1.72f, 0.26f, Conc, Side.All); break;
                }
        }
        To = all; Pop(); Load(s);
    }

    /// <summary>Stack of name plates for a row of shops, along the street.</summary>
    void TenantSign(float x, float z, int slots)
    {
        x = Math.Clamp(x, -hw + 2.5f, hw - 2.5f); for (int i = Trees.Count - 1; i >= 0; i--) if (MathF.Abs(Trees[i].X - _shift - x) < 4f && MathF.Abs(Trees[i].Z - z) < 2.5f) { Trees.RemoveAt(i); Hugs.RemoveAt(i); } var s = Save(); _prop = true; Rigid(x, z); Push(x, Ground, z); int rows = Math.Min(slots, 5); float w = 3.6f, y0 = 1.1f, rh = 0.8f, h = y0 + rows * (rh + 0.08f) + 0.7f; var frame = Tier == 3 ? M(Tex.Ashlar, 0x9C9384) : Tier == 2 ? M(Tex.Brick, 0x8E5F4C) : M(Tex.Plain, 0x5A6468);
        for (int k = -1; k <= 1; k += 2) BoxC(k * (w / 2 + 0.22f), 0, 0, 0.44f, h, 0.5f, frame, Side.Ring | Side.Top); Box(-w / 2, y0 - 0.1f, -0.13f, w / 2, h - 0.35f, 0.13f, DarkSteel, Side.All);
        for (int k = 0; k < 2; k++) { Push(0, 0, 0, k * 180); for (int i = 0; i < rows; i++) BrandSign(i, 0, h - 0.8f - i * (rh + 0.08f), w - 0.1f, rh, 0.145f, false); Pop(); } To &= Lod.Near; Box(-w / 2 - 0.55f, h - 0.1f, -0.36f, w / 2 + 0.55f, h + 0.12f, 0.36f, Conc, Side.All); Pop(); Load(s);
    }
}