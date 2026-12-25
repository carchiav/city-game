using System;
using Godot;

namespace CityGame;

/// <summary>Window grids the shader can draw. One cell is one bay by one floor.</summary>
enum Fac : byte
{
    // whole-quad windows for walls with modelled openings
    WinSash, WinCasement, WinPicture, WinColonial, WinSmall, WinShop, WinDoor, WinArch, WinDark,
    // houses seen from afar
    House, HouseTall,
    // apartments
    BrickSash, BrickPair, PlasterCasement, SlabPunched, TowerFull, TowerPunched, TowerGlass, BalconyFar, Stairwell,
    // shops, offices, hotels
    Shopfront, Lobby, OfficeRibbon, OfficePunched, OfficeGrid, OfficeCurtain, OfficeGlass, OfficeDark, OfficePiers, OfficeFins, Hotel, HotelSuite,
    // industry
    IndustrialPanes, Clerestory, ShedStrip, TechGlass,
    // civic
    CivicTall, CivicSquare, School, Ward,
    // street fronts
    BrickTall, BrickArch, BrickTriple, LoftGrid, FrenchDoor, PanelShift,
    // modern towers in a Main downtown
    GlassDeep, GlassWarm,
    Count
}

/// <summary>Colours for frames, mullions, spandrels, painted lines and sign letters.</summary>
enum Trim : byte
{
    White, Cream, Stone, Grey, DarkGrey, Black, Bronze, Aluminium, Brown, Wood, Red, DarkRed, Green, DarkGreen, Blue, Navy, Teal, Yellow, Orange, Sand, Slate, Buff, LightBlue, Pink,
    SpandrelBlue, SpandrelGreen, SpandrelGrey, SpandrelBronze, SpandrelBlack, SpandrelWhite, PaintWhite, PaintYellow,
    Count
}

static class FacadeStyles
{
    [Flags] enum F { None = 0, Sill = 1, Lintel = 2, Band = 4, Spandrel = 8, DarkFrame = 16, Balcony = 32, Shift = 64, Arch = 128 }
    enum Room { Bare = 0, Curtains = 1, Blinds = 2, Shop = 3 }

    static readonly Vector4[] Data = new Vector4[192];

    /// <summary>Window rectangle in cell fractions, frame width and recess in metres, panes, glass colour and mirror strength, share of lit windows, light colour (0 warm, 1 cold).</summary>
    static void Set(Fac f, float x0, float x1, float y0, float y1, float frame, int cols, int rows, float depth, uint glass, float mirror, float lit, float cold, Room room, F flags = F.None)
    {
        int i = (int)f * 4; var c = new Color((glass << 8) | 255).SrgbToLinear();
        Data[i] = new Vector4(x0, x1, y0, y1); Data[i + 1] = new Vector4(frame, cols, rows, depth);
        Data[i + 2] = new Vector4(c.R, c.G, c.B, mirror); Data[i + 3] = new Vector4(lit, (int)room, (int)flags, cold);
    }

    static FacadeStyles() { Fill(); }
    public static Vector4[] Table() => Data;
    /// <summary>Window rectangle of a style as cell fractions (x0, x1, y0, y1).</summary>
    public static Vector4 Rect(Fac f) => Data[(int)f * 4];

    static void Fill()
    {
        Set(Fac.WinSash, 0, 1, 0, 1, 0.055f, 1, 2, 0.05f, 0x9FB3BF, 0.10f, 0.55f, 0.12f, Room.Curtains);
        Set(Fac.WinCasement, 0, 1, 0, 1, 0.06f, 2, 1, 0.05f, 0x9FB3BF, 0.10f, 0.55f, 0.12f, Room.Curtains);
        Set(Fac.WinPicture, 0, 1, 0, 1, 0.06f, 3, 1, 0.06f, 0x9FB3BF, 0.14f, 0.7f, 0.15f, Room.Curtains);
        Set(Fac.WinColonial, 0, 1, 0, 1, 0.05f, 3, 4, 0.05f, 0x9FB3BF, 0.10f, 0.55f, 0.1f, Room.Curtains);
        Set(Fac.WinSmall, 0, 1, 0, 1, 0.05f, 1, 1, 0.05f, 0x9FB3BF, 0.10f, 0.3f, 0.2f, Room.Blinds);
        Set(Fac.WinShop, 0, 1, 0, 1, 0.06f, 1, 1, 0.12f, 0x9DB0B8, 0.08f, 0.95f, 0.45f, Room.Shop, F.DarkFrame);
        Set(Fac.WinDoor, 0, 1, 0, 1, 0.09f, 2, 1, 0.08f, 0x9DB0B8, 0.10f, 0.9f, 0.35f, Room.Shop, F.DarkFrame);
        Set(Fac.WinArch, 0, 1, 0, 1, 0.07f, 2, 3, 0.12f, 0x8FA5B0, 0.12f, 0.6f, 0.25f, Room.Bare);
        Set(Fac.WinDark, 0, 1, 0, 1, 0.05f, 4, 1, 0.1f, 0x26323A, 0.45f, 0.4f, 0.6f, Room.Bare, F.DarkFrame);

        Set(Fac.House, 0.30f, 0.70f, 0.30f, 0.80f, 0.12f, 1, 2, 0.03f, 0x9FB3BF, 0.10f, 0.45f, 0.12f, Room.Curtains);
        Set(Fac.HouseTall, 0.27f, 0.73f, 0.20f, 0.82f, 0.12f, 1, 2, 0.03f, 0x9FB3BF, 0.10f, 0.45f, 0.12f, Room.Curtains);

        Set(Fac.BrickSash, 0.30f, 0.70f, 0.27f, 0.80f, 0.055f, 1, 2, 0.14f, 0x9FB3BF, 0.20f, 0.38f, 0.12f, Room.Curtains, F.Sill | F.Lintel);
        Set(Fac.BrickPair, 0.20f, 0.80f, 0.27f, 0.80f, 0.06f, 2, 2, 0.14f, 0x9FB3BF, 0.20f, 0.38f, 0.15f, Room.Curtains, F.Sill | F.Lintel);
        Set(Fac.PlasterCasement, 0.28f, 0.72f, 0.26f, 0.80f, 0.06f, 2, 1, 0.16f, 0x9FB3BF, 0.20f, 0.38f, 0.12f, Room.Curtains, F.Sill);
        Set(Fac.SlabPunched, 0.24f, 0.76f, 0.30f, 0.82f, 0.05f, 2, 1, 0.14f, 0x9FB3BF, 0.22f, 0.38f, 0.2f, Room.Curtains, F.Sill);
        Set(Fac.TowerFull, 0.10f, 0.90f, 0.06f, 0.88f, 0.05f, 3, 1, 0.15f, 0x9CB4C2, 0.30f, 0.38f, 0.18f, Room.Curtains, F.DarkFrame | F.Band);
        Set(Fac.TowerPunched, 0.20f, 0.80f, 0.22f, 0.86f, 0.05f, 2, 1, 0.2f, 0x9CB4C2, 0.26f, 0.38f, 0.18f, Room.Curtains, F.DarkFrame);
        Set(Fac.TowerGlass, 0.02f, 0.98f, 0.10f, 0.96f, 0.04f, 2, 1, 0.04f, 0x9DBDCB, 0.42f, 0.45f, 0.2f, Room.Curtains, F.Spandrel);
        Set(Fac.BalconyFar, 0.04f, 0.96f, 0.0f, 0.94f, 0.05f, 2, 1, 0.0f, 0x9CB4C2, 0.28f, 0.4f, 0.18f, Room.Curtains, F.Balcony);
        Set(Fac.Stairwell, 0.40f, 0.60f, 0.10f, 0.90f, 0.05f, 1, 2, 0.12f, 0x9FB3BF, 0.10f, 0.9f, 0.5f, Room.Bare);

        Set(Fac.Shopfront, 0.05f, 0.95f, 0.14f, 0.76f, 0.05f, 2, 1, 0.14f, 0x9DB0B8, 0.08f, 0.92f, 0.45f, Room.Shop, F.DarkFrame);
        Set(Fac.Lobby, 0.03f, 0.97f, 0.02f, 0.90f, 0.05f, 2, 2, 0.1f, 0x93A9B4, 0.18f, 1.0f, 0.35f, Room.Shop, F.DarkFrame);
        Set(Fac.OfficeRibbon, 0.0f, 1.0f, 0.32f, 0.84f, 0.05f, 2, 1, 0.12f, 0x7F99A6, 0.42f, 0.45f, 0.75f, Room.Blinds, F.DarkFrame);
        Set(Fac.OfficePunched, 0.16f, 0.84f, 0.24f, 0.84f, 0.05f, 2, 1, 0.22f, 0x7F99A6, 0.32f, 0.42f, 0.7f, Room.Blinds, F.DarkFrame);
        Set(Fac.OfficeGrid, 0.10f, 0.90f, 0.12f, 0.90f, 0.05f, 2, 1, 0.30f, 0x7F99A6, 0.36f, 0.42f, 0.7f, Room.Blinds, F.DarkFrame);
        Set(Fac.OfficeCurtain, 0.02f, 0.98f, 0.27f, 0.98f, 0.035f, 2, 1, 0.03f, 0x86A9BA, 0.66f, 0.42f, 0.7f, Room.Blinds, F.Spandrel);
        Set(Fac.OfficeGlass, 0.015f, 0.985f, 0.015f, 0.985f, 0.03f, 2, 1, 0.02f, 0x8DB2C4, 0.78f, 0.38f, 0.7f, Room.Blinds, F.Spandrel);
        Set(Fac.OfficeDark, 0.02f, 0.98f, 0.22f, 0.98f, 0.04f, 2, 1, 0.03f, 0x4A5B66, 0.72f, 0.4f, 0.65f, Room.Blinds, F.Spandrel | F.DarkFrame);
        Set(Fac.OfficePiers, 0.19f, 0.81f, 0.22f, 0.98f, 0.04f, 2, 1, 0.12f, 0x4A5B66, 0.72f, 0.4f, 0.65f, Room.Blinds, F.Spandrel | F.DarkFrame);
        Set(Fac.OfficeFins, 0.08f, 0.92f, 0.16f, 0.98f, 0.04f, 1, 1, 0.12f, 0x7FA0AF, 0.55f, 0.42f, 0.7f, Room.Blinds, F.Spandrel);
        Set(Fac.Hotel, 0.18f, 0.82f, 0.22f, 0.82f, 0.05f, 2, 1, 0.16f, 0x9CB4C2, 0.24f, 0.55f, 0.08f, Room.Curtains, F.DarkFrame);
        Set(Fac.HotelSuite, 0.06f, 0.94f, 0.12f, 0.90f, 0.05f, 3, 1, 0.12f, 0x9CB4C2, 0.34f, 0.55f, 0.08f, Room.Curtains, F.DarkFrame | F.Band);

        Set(Fac.IndustrialPanes, 0.12f, 0.88f, 0.22f, 0.84f, 0.05f, 5, 5, 0.12f, 0x8FA0A2, 0.12f, 0.55f, 0.55f, Room.Bare, F.DarkFrame | F.Sill);
        Set(Fac.Clerestory, 0.03f, 0.97f, 0.66f, 0.90f, 0.05f, 4, 1, 0.08f, 0x93A7AE, 0.18f, 0.7f, 0.6f, Room.Bare, F.DarkFrame);
        Set(Fac.ShedStrip, 0.0f, 1.0f, 0.70f, 0.88f, 0.03f, 2, 1, 0.02f, 0xB9C4C4, 0.05f, 0.7f, 0.6f, Room.Bare);
        Set(Fac.TechGlass, 0.01f, 0.99f, 0.10f, 0.90f, 0.04f, 2, 1, 0.06f, 0x93B7C6, 0.50f, 0.5f, 0.6f, Room.Blinds, F.Spandrel);

        Set(Fac.CivicTall, 0.28f, 0.72f, 0.16f, 0.86f, 0.07f, 2, 4, 0.28f, 0x8FA5B0, 0.14f, 0.55f, 0.2f, Room.Bare, F.Sill | F.Lintel);
        Set(Fac.CivicSquare, 0.20f, 0.80f, 0.26f, 0.84f, 0.06f, 2, 2, 0.2f, 0x8FA5B0, 0.16f, 0.5f, 0.45f, Room.Blinds, F.Sill);
        Set(Fac.School, 0.06f, 0.94f, 0.28f, 0.86f, 0.06f, 4, 2, 0.14f, 0x93A9B4, 0.16f, 0.35f, 0.6f, Room.Blinds, F.Sill);
        Set(Fac.Ward, 0.12f, 0.88f, 0.28f, 0.82f, 0.05f, 2, 1, 0.12f, 0x8FAAB6, 0.28f, 0.75f, 0.75f, Room.Blinds, F.DarkFrame);
        Set(Fac.BrickTall, 0.29f, 0.71f, 0.20f, 0.84f, 0.055f, 1, 2, 0.16f, 0x9FB3BF, 0.20f, 0.38f, 0.12f, Room.Curtains, F.Sill | F.Lintel);
        Set(Fac.BrickArch, 0.28f, 0.72f, 0.24f, 0.86f, 0.055f, 1, 2, 0.16f, 0x9FB3BF, 0.20f, 0.36f, 0.12f, Room.Curtains, F.Sill | F.Arch);
        Set(Fac.BrickTriple, 0.12f, 0.88f, 0.27f, 0.82f, 0.06f, 3, 1, 0.16f, 0x9FB3BF, 0.24f, 0.4f, 0.15f, Room.Curtains, F.Sill);
        Set(Fac.LoftGrid, 0.13f, 0.87f, 0.20f, 0.87f, 0.045f, 4, 3, 0.2f, 0x93A9B4, 0.24f, 0.4f, 0.2f, Room.Curtains, F.DarkFrame | F.Sill);
        Set(Fac.FrenchDoor, 0.29f, 0.71f, 0.05f, 0.80f, 0.07f, 2, 1, 0.18f, 0x9FB3BF, 0.20f, 0.38f, 0.1f, Room.Curtains);
        Set(Fac.PanelShift, 0.25f, 0.75f, 0.10f, 0.88f, 0.05f, 2, 1, 0.16f, 0x9CB4C2, 0.28f, 0.4f, 0.18f, Room.Curtains, F.DarkFrame | F.Shift);
        Set(Fac.GlassDeep, 0.015f, 0.985f, 0.015f, 0.985f, 0.03f, 2, 1, 0.02f, 0x4F88A8, 0.80f, 0.38f, 0.6f, Room.Blinds, F.Spandrel);
        Set(Fac.GlassWarm, 0.015f, 0.985f, 0.015f, 0.985f, 0.03f, 2, 1, 0.02f, 0xD2A45A, 0.88f, 0.40f, 0.3f, Room.Blinds, F.Spandrel);
    }

    /// <summary>Preferred bay width in metres.</summary>
    public static float BayWidth(Fac f) => f switch
    {
        Fac.BrickSash => 2.9f, Fac.BrickPair or Fac.TowerFull => 3.6f, Fac.PlasterCasement => 3.1f, Fac.SlabPunched or Fac.TowerPunched or Fac.Lobby => 3.2f, Fac.TowerGlass => 2.8f,
        Fac.BalconyFar or Fac.Shopfront or Fac.Hotel or Fac.CivicTall or Fac.CivicSquare or Fac.Ward => 3.4f, Fac.HotelSuite => 3.8f, Fac.OfficeFins => 1.8f, Fac.IndustrialPanes or Fac.Clerestory => 4f, Fac.School => 4.2f, _ => 3f
    };

    public static Vector4[] Trims()
    {
        uint[] rgb =
        {
            0xE6E4DE, 0xD9CFB8, 0xB9B1A2, 0x8B8D8E, 0x4A4C4F, 0x1C1D1F, 0x4B3B2C, 0xB4B8BB, 0x5B4030, 0x8A6340, 0xA82E24, 0x6E241F, 0x4E7A48, 0x2C4533, 0x2D5C94, 0x1E2D4A, 0x2F7C7A, 0xD9A82E, 0xC96A24, 0xCDB791, 0x5C6670, 0xB79A72, 0x9DB6C6, 0xC98A8A,
            0x3F6076, 0x44665F, 0x7F8B93, 0x5C4A38, 0x1A1E22, 0xC9CED0, 0xD6D6D2, 0xD8A93A
        };
        var t = new Vector4[64];
        for (int i = 0; i < 64; i++)
        {
            var c = new Color((rgb[Math.Min(i, rgb.Length - 1)] << 8) | 255).SrgbToLinear();
            float metal = i == (int)Trim.Aluminium ? 0.7f : i == (int)Trim.Bronze ? 0.5f : i >= (int)Trim.SpandrelBlue && i <= (int)Trim.SpandrelBlack ? 0.55f : i == (int)Trim.SpandrelWhite ? 0.1f : 0f;
            t[i] = new Vector4(c.R, c.G, c.B, metal);
        }
        return t;
    }

    public static Vector4[] Layers()
    {
        var t = new Vector4[32];
        for (int i = 0; i < (int)Tex.Count; i++)
        {
            var s = BuildingLayers.Size[i];
            float metal = (Tex)i switch { Tex.MetalRib => 0.25f, Tex.SeamRoof => 0.35f, Tex.Solar => 0.3f, Tex.Panel => 0.08f, _ => 0f };
            t[i] = new Vector4(1 / s.X, 1 / s.Y, 1f, metal);
        }
        return t;
    }
}
