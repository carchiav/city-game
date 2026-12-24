using System;
using Godot;

namespace CityGame;

// Station where two railways cross: one along the lot at ground level, one on a viaduct from the back to the street. The game draws both tracks.
sealed partial class Lot
{
    /// <summary>Middle of the lower double track (local z), middle of the upper one (local x) and the height of its bed above the lot. The lower bed is at lot level, as in TrainStation.</summary>
    public const float LowTrackZ = -14, HighTrackX = 14, HighBed = 8.2f;

    /// <summary>Lift door in a shaft wall that is r away from its middle.</summary>
    void LiftDoor(float x, float z, float yaw, float r, float y) { var s = To; To &= Lod.Near; Push(x, 0, z, yaw); Box(-0.72f, y, r, 0.72f, y + 2.4f, r + 0.07f, Steel, Side.NoBottom); Box(-0.5f, y + 0.05f, r, 0.5f, y + 2.1f, r + 0.09f, M(Tex.Plain, 0xB9BDBE), Side.Front); Pop(); To = s; }

    void TicketMachine(float x, float z, float yaw, uint col) => Prop(x, z, yaw, () => { BoxC(0, 0, 0, 1.0f, 1.95f, 0.5f, M(Tex.Plain, 0x3E464B)); BoxC(0, 1.95f, 0.04f, 1.0f, 0.22f, 0.58f, M(Tex.Plain, col).Lit(0.7f)); Push(0, 0, 0.25f); Board(-0.36f, 1.05f, 0.16f, 1.5f, 0.012f, 0x9FC4DC); Box(-0.36f, 0.6f, 0, 0.36f, 0.95f, 0.012f, M(Tex.Plain, 0xB9BDBE), Side.Front); Box(0.24f, 1.1f, 0, 0.38f, 1.4f, 0.03f, Black, Side.Front | Side.Top); Pop(); });

    /// <summary>Height of the roof over the upper platforms above their floor; u runs from -1 to 1 across it.</summary>
    float ShedRise(float u) => Var switch { 0 => 5.6f + 2.9f * (1 - u * u), 1 => 5.9f + 1.9f * MathF.Pow(MathF.Abs(u), 1.6f), _ => 5.4f + 2.6f * (1 - MathF.Abs(u)) };

    void TrainTransfer()
    {
        const float L = 47.2f, H = 39.4f, y = 1.0f, tx = HighTrackX, yp = HighBed + 1, xl = tx - 9.1f, xr = tx + 9.1f, zn0 = LowTrackZ + 4.5f, zn1 = -4.5f, zf0 = -23f, zf1 = LowTrackZ - 4.5f, deck = 2.5f; var lod = To; uint low = LineCols[Var], high = LineCols[(Var + 1) % 3]; var hue = M(Tex.Plain, high); var con = M(Tex.Concrete, 0xB5B1A6); var steps = M(Tex.Concrete, 0xA6A39A); var skin = Var == 1 ? M(Tex.Membrane, 0xC4C6C3) : Var == 2 ? M(Tex.ClayTile, 0x965F4A) : M(Tex.SeamRoof, 0x76828A);
        Base(M(Tex.Gravel, 0x6E6A63), 0x7E7A70); TransferForecourt(low); Rigid(0, 0);

        // lower line: two platforms, the near one widened to a deck that everything starts from
        Platform(-L, L, zf0, zf1, 0, y, 1); Platform(-L, L, zn0, zn1, 0, y, -1); Box(-22, 0, zn1, 41, y, deck, steps, Side.Left | Side.Right | Side.Front); Tiles(-22, zn1, 41, deck, M(Tex.Paver, 0x9E9A91), y, 3f); Box(-14, 0, -29.5f, 2.3f, y, -26.7f, steps, Side.NoBottom, M(Tex.Paver, 0x9E9A91)); Box(-14, 0, -26.7f, -9.4f, y, zf0, steps, Side.NoBottom, M(Tex.Paver, 0x9E9A91)); Box(37.4f, 0, -26.7f, 42, y, zf0, steps, Side.NoBottom, M(Tex.Paver, 0x9E9A91));
        foreach (int s in stackalloc[] { -1, 1 }) { float a = s < 0 ? -46.4f : 25.5f, b = s < 0 ? -12.5f : 46.4f; PlatformRoof(a, b, zn0 + 0.2f, -6.9f, zn1 - 0.1f, y, 4.55f, 4.95f, skin, low); PlatformRoof(a, b, zf0 + 0.3f, zf0 + 0.3f, zf1 - 0.2f, y, 4.55f, 5.05f, skin, low, 5); }

        // viaduct: box girder on pairs of round columns, clear of the lower tracks
        const float by = HighBed - 1.65f; Quad(new(tx - 6.6f, HighBed - 0.6f, -hd), new(tx - 6.6f, HighBed - 0.6f, hd), new(tx - 6.6f, HighBed + 0.15f, hd), new(tx - 6.6f, HighBed + 0.15f, -hd), con); Quad(new(tx + 6.6f, HighBed - 0.6f, hd), new(tx + 6.6f, HighBed - 0.6f, -hd), new(tx + 6.6f, HighBed + 0.15f, -hd), new(tx + 6.6f, HighBed + 0.15f, hd), con);
        Quad(new(tx - 4.6f, by, -hd), new(tx - 4.6f, by, hd), new(tx - 6.6f, HighBed - 0.6f, hd), new(tx - 6.6f, HighBed - 0.6f, -hd), con, 0.7f, 0.9f); Quad(new(tx + 4.6f, by, hd), new(tx + 4.6f, by, -hd), new(tx + 6.6f, HighBed - 0.6f, -hd), new(tx + 6.6f, HighBed - 0.6f, hd), con, 0.7f, 0.9f); Quad(new(tx - 4.6f, by, -hd), new(tx + 4.6f, by, -hd), new(tx + 4.6f, by, hd), new(tx - 4.6f, by, hd), con.Mul(0.9f), 0.6f, 0.6f);
        Flat(tx - 6.6f, -hd, tx + 6.6f, hd, HighBed - 0.03f, M(Tex.Gravel, 0x6E6A63)); foreach (int s in stackalloc[] { -1, 1 }) { Span<Vector3> e = stackalloc Vector3[] { new(tx - 4.6f, by, s * hd), new(tx + 4.6f, by, s * hd), new(tx + 6.6f, HighBed - 0.6f, s * hd), new(tx + 6.6f, HighBed + 0.15f, s * hd), new(tx - 6.6f, HighBed + 0.15f, s * hd), new(tx - 6.6f, HighBed - 0.6f, s * hd) }; if (s < 0) e.Reverse(); Poly(e, con); }
        foreach (float z in stackalloc[] { -38f, -24.4f, -2.6f, 8.2f, 18.8f, 29.2f, 38.2f })
        {
            Box(tx - 8.3f, by - 0.95f, z - 0.75f, tx + 8.3f, by, z + 0.75f, con, Side.All); foreach (int s in stackalloc[] { -1, 1 }) { float x = tx + s * 5.6f; To = lod & Lod.Far; BoxC(x, 0, z, 1.2f, by - 0.95f, 1.2f, con, Side.Ring); To = lod & Lod.Near; Cyl(x, z, 0, by - 0.95f, 0.66f, 0.6f, 16, con, false); Cyl(x, z, 0, 0.35f, 0.8f, 0.8f, 16, ConcDark); To = lod; }
        }

        // upper platforms, turned a quarter: local x runs along the line
        var floor = M(Tex.Paver, 0xA6A299); Push(tx, 0, 0, 90); Platform(-H, H, 4.5f, 9.1f, HighBed - 0.6f, yp, -1, floor); Platform(-H, H, -9.1f, -4.5f, HighBed - 0.6f, yp, 1, floor); Pop();
        foreach (int s in stackalloc[] { -1, 1 }) { float x = tx + s * 9.1f; Box(MathF.Min(x, x + s * 0.16f), HighBed - 0.75f, -H, MathF.Max(x, x + s * 0.16f), yp + 0.05f, H, hue, Side.All); }
        void Guard(float x, float z0, float z1) { To = lod & Lod.Near; Box(x - 0.02f, yp + 0.08f, z0, x + 0.02f, yp + 1.15f, z1, M(Tex.Plain, 0x9DB4B6), Side.Left | Side.Right); Box(x - 0.05f, yp + 1.15f, z0, x + 0.05f, yp + 1.21f, z1, Steel, Side.All); int n = Math.Max(1, (int)((z1 - z0) / 2.2f)); for (int i = 0; i <= n; i++) BoxC(x, yp, Mathf.Lerp(z0, z1, (float)i / n), 0.09f, 1.2f, 0.06f, Steel, Side.Ring); To = lod; }
        Guard(xl + 0.06f, -H, -29.5f); Guard(xl + 0.06f, -23f, -4.2f); Guard(xl + 0.06f, 2.5f, H); Guard(xr - 0.06f, -H, -26.6f); Guard(xr - 0.06f, -23f, -4.2f); Guard(xr - 0.06f, 2.5f, H); To = lod & Lod.Near; foreach (int s in stackalloc[] { -1, 1 }) foreach (int e in stackalloc[] { -1, 1 }) Railing(new(tx + s * 4.6f, yp, e * (H - 0.05f)), new(tx + s * 9f, yp, e * (H - 0.05f)), 1.15f, DarkSteel, 0.3f); To = lod;

        // one roof over both upper platforms and the tracks between them
        const float R0 = 31f, half = 9.9f; int seg = Var == 2 ? 2 : 10; var under = M(Tex.Plain, 0xCDCFCB).Lit(0.45f); var glass = Glass.Facade(Fac.OfficeGlass, Trim.SpandrelWhite); glass.Bay = 3.1f; glass.Floor = 2f; float RoofY(float u) => yp + ShedRise(u);
        for (int i = 0; i < seg; i++)
        {
            float ua = -1 + 2f * i / seg, ub = -1 + 2f * (i + 1) / seg, xa = tx + ua * half, xb = tx + ub * half, ya = RoofY(ua), yb = RoofY(ub); bool lit = Var == 0 && i is 4 or 5 || Var == 1 && i is 1 or 8; Vector3 a = new(xa, ya + 0.2f, R0), b = new(xb, yb + 0.2f, R0), c = new(xb, yb + 0.2f, -R0), d = new(xa, ya + 0.2f, -R0), dn = new(0, -0.2f, 0);
            if (lit && Var < 2) { Quad(a, b, c, d, glass, new(0, 0), new(1, 20), 0); Quad(b + dn, a + dn, d + dn, c + dn, glass, new(0, 0), new(1, 20), 0); } else { Quad(a, b, c, d, skin); Quad(b + dn, a + dn, d + dn, c + dn, Var == 2 ? M(Tex.Plank, 0x9A7450).Lit(0.5f) : under, 0.85f, 0.85f); }
            Vector3 lo = new(0, -0.3f, 0), up = new(0, 0.12f, 0); Quad(a + lo, b + lo, b + up, a + up, hue); Quad(c + lo, d + lo, d + up, c + up, hue); To = lod & Lod.Near; Quad(b + lo, a + lo, a + up, b + up, hue); Quad(d + lo, c + lo, c + up, d + up, hue); To = lod;
        }
        foreach (int s in stackalloc[] { -1, 1 }) { float x = tx + s * half, e = RoofY(1); Box(x - 0.08f, e - 0.12f, -R0, x + 0.08f, e + 0.32f, R0, hue, Side.All); }
        for (int i = 0; i <= 8; i++)
        {
            float z = -R0 + 0.6f + i * (2 * R0 - 1.2f) / 8; foreach (int s in stackalloc[] { -1, 1 }) { float x = tx + s * 8.75f, e = RoofY(0.885f); To = lod & Lod.Far; BoxC(x, yp, z, 0.3f, e - yp, 0.3f, White, Side.Ring); To = lod & Lod.Near; Cyl(x, z, yp, e - 0.05f, 0.14f, 0.12f, 10, White, false); BoxC(x, yp, z, 0.44f, 0.3f, 0.44f, Steel); Bar(new(x, e - 1.6f, z), new(x - s * 2.4f, RoofY(0.64f) - 0.12f, z), 0.12f, 0.12f, White); }
            To = lod & Lod.Near; for (int q = 0; q < 10; q++) { float ua = -1 + q * 0.2f, ub = ua + 0.2f; Bar(new(tx + ua * half, RoofY(ua) - 0.12f, z), new(tx + ub * half, RoofY(ub) - 0.12f, z), 0.16f, 0.24f, White); }
            if (i < 8) { float m = z + (R0 - 0.6f) / 8; foreach (int s in stackalloc[] { -1, 1 }) { BoxC(tx + s * 6.6f, RoofY(0.667f) - 0.35f, m, 0.14f, 0.07f, 5f, LampCold, Side.All); Bench(tx + s * 8.1f, m, 0); } } To = lod; if (i < 8) foreach (int s in stackalloc[] { -1, 1 }) _pools.Add((new(tx + s * 6.8f, yp, z + 3.8f), 6.5f, 0.34f));
        }
        Top = MathF.Max(Top, yp + 9f);

        // ways between the levels: stair, two escalators and a lift on each side of the near platform, stair and escalator from the far one
        foreach (int s in stackalloc[] { -1, 1 })
        {
            float a = s < 0 ? xl : xr, b = a + s * 14.3f; Flight(a, b, -4.2f, -2.5f, yp, y, steps); Flight(a, b, -2.3f, -1.25f, yp, y, steps, true); Flight(a, b, -1.15f, -0.1f, yp, y, steps, true); float lx = a + s * 1.35f; LiftShaft(lx, 1.25f, 0, yp + 3.1f, 2.5f, 2.5f, high, -s * 90, yp); LiftDoor(lx, 1.25f, s * 90, 1.25f, y);
            Flight(a, b, -26.6f, -24.6f, yp, y, steps); Flight(a, b, -24.4f, -23.2f, yp, y, steps, true); To = lod & Lod.Near; foreach (float t in stackalloc[] { 0.33f, 0.66f }) { float x = Mathf.Lerp(a, b, t), h = Mathf.Lerp(yp, y, t) - 0.5f; BoxC(x, 0, -2.2f, 0.45f, h, 2.6f, con, Side.Ring); BoxC(x, 0, -24.9f, 0.45f, h, 2.4f, con, Side.Ring); } To = lod;
            // light roof over the flights, following their slope
            foreach (float z in stackalloc[] { -4.5f, -26.9f }) { float w = z > -10 ? 4.7f : 4.0f; Vector3 p = new(a + s * 0.4f, yp + 3.0f, z), q = new(b + s * 0.8f, y + 3.1f, z), o = new(0, 0, w), n = new(0, 0.12f, 0); if (s < 0) { (p, q) = (q, p); } Quad(p + o + n, q + o + n, q + n, p + n, skin.Tex == Tex.ClayTile ? M(Tex.SeamRoof, 0x7A6A5C) : skin); Quad(q + o, p + o, p, q, under, 0.8f, 0.8f); To = lod & Lod.Near; Bar(p, q, 0.12f, 0.24f, hue); Bar(p + o, q + o, 0.12f, 0.24f, hue); foreach (float t in stackalloc[] { 0.04f, 0.35f, 0.66f, 0.97f }) { var m = p.Lerp(q, t); float g = Mathf.Lerp(s < 0 ? y : yp, s < 0 ? yp : y, t) - 0.2f; BoxC(m.X, g, m.Z, 0.1f, m.Y - g, 0.1f, Steel, Side.Ring); BoxC(m.X, g, m.Z + w, 0.1f, m.Y - g, 0.1f, Steel, Side.Ring); } To = lod; }
        }
        LiftShaft(xl - 1.35f, -28.1f, 0, yp + 3.1f, 2.5f, 2.5f, high, 90, yp); LiftDoor(xl - 1.35f, -28.1f, -90, 1.25f, y);

        // furniture and signs: 1 and 2 below, 3 and 4 above
        Push(0, y - Ground, 0); for (int i = 0; i < 4; i++) foreach (int s in stackalloc[] { -1, 1 }) { float x = s < 0 ? -44 + i * 8.6f : 28 + i * 5.2f; Bench(x, zn1 - 0.8f, 180); Bench(x, zf0 + 0.7f, 0); if (i % 2 == 0) { Bin(x + 1.8f, zn1 - 0.7f, 0x3A4044); Bin(x + 1.8f, zf0 + 0.7f, 0x3A4044); } } TicketMachine(-16, 1.7f, 180, low); TicketMachine(-14.6f, 1.7f, 180, low); TicketMachine(38.6f, 1.6f, 180, low); Pop();
        foreach (float x in stackalloc[] { -40f, -22f, 32f }) { PlatformSign(x, y + 2.75f, -6.9f, 90, 1, low, false); PlatformSign(x, y + 2.75f, zf0 + 2f, 90, 2, low, false); } foreach (float z in stackalloc[] { -20f, 4f, 24f }) { PlatformSign(tx - 6.8f, yp + 2.9f, z, 0, 3, high, false); PlatformSign(tx + 6.8f, yp + 2.9f, z, 0, 4, high, false); }
        Railing(new(-L, y, zf0 + 0.08f), new(-14, y, zf0 + 0.08f), 1.15f, DarkSteel, 0.45f); Railing(new(-9.4f, y, zf0 + 0.08f), new(37.4f, y, zf0 + 0.08f), 1.15f, DarkSteel, 0.45f); Railing(new(42, y, zf0 + 0.08f), new(L, y, zf0 + 0.08f), 1.15f, DarkSteel, 0.45f); Railing(new(-L, y, zn1 - 0.08f), new(-22, y, zn1 - 0.08f), 1.1f, DarkSteel, 0.45f); Railing(new(41, y, zn1 - 0.08f), new(L, y, zn1 - 0.08f), 1.1f, DarkSteel, 0.45f); Railing(new(25.4f, y, deck - 0.08f), new(33.4f, y, deck - 0.08f), 1.1f, DarkSteel, 0.45f);
        Railing(new(-14, y, -29.4f), new(2.3f, y, -29.4f), 1.1f, DarkSteel, 0.45f); Railing(new(-13.95f, y, -29.4f), new(-13.95f, y, zf0), 1.1f, DarkSteel, 0.45f); foreach (int s in stackalloc[] { -1, 1 }) { Railing(new(s * (L - 0.05f), y, zn0 + 0.6f), new(s * (L - 0.05f), y, zn1 - 0.1f), 1.1f, DarkSteel, 0.45f); Railing(new(s * (L - 0.05f), y, zf0 + 0.1f), new(s * (L - 0.05f), y, zf1 - 0.6f), 1.1f, DarkSteel, 0.45f); }

        // station house on the left, glass hall below the viaduct on the right, steps and a ramp to the deck
        Push(-21, 0, 0); StationHouse(1, low); Pop(); _pools.Add((new(-21, 0, 11), 9, 0.45f)); var frame = M(Tex.Panel, 0x8F9498); var hall = Rect(3.4f, deck + 0.1f, 24.6f, 13.6f); Walls(hall, 0, 4.7f, frame.Facade(Fac.Lobby, Trim.DarkGrey), 3.5f, 1); Box(2.4f, 4.7f, deck, 25.6f, 5.1f, 15.4f, hue, Side.All, Roofing); To = lod & Lod.Near; for (int i = 0; i < 6; i++) BoxC(5.2f + i * 3.5f, 4.66f, 14.5f, 1.6f, 0.05f, 0.2f, LampCold, Side.All);
        Push(0, 0, 13.6f); foreach (float x in stackalloc[] { 11.4f, 14f, 16.6f }) Door(x, 0.09f, 2f, 2.7f, 0, Steel, false, true); Pop(); Push(0, 0, 15.42f); To = lod; Box(8.6f, 4.35f, -0.2f, 19.4f, 5.45f, 0, M(Tex.Plain, 0x23282B), Side.All); To = lod & Lod.Near; foreach (int s in stackalloc[] { -1, 1 }) { Push(tx + s * 4.6f, 4.9f, 0.02f); Rnd2(0.4f, M(Tex.Plain, s < 0 ? low : high).Lit(0.8f)); Pop(); } To = lod; Word("STATION", tx, 4.9f, 0.62f, 0.02f, Trim.White); Pop(); _pools.Add((new(tx, 0, 16), 10, 0.5f));
        Steps(-0.2f, deck, 4.4f, y, steps, 0.32f); Steps(28.6f, deck, 4f, y, steps, 0.32f); Quad(new(34f, 0.08f, 12.4f), new(36.4f, 0.08f, 12.4f), new(36.4f, y, deck), new(34f, y, deck), Slabs); To = lod & Lod.Near; Quad(new(36.4f, 0, 12.4f), new(36.4f, 0, deck), new(36.4f, y, deck), new(36.4f, 0.08f, 12.4f), steps); Quad(new(34f, 0, deck), new(34f, 0, 12.4f), new(34f, 0.08f, 12.4f), new(34f, y, deck), steps); Railing(new(36.35f, y, deck), new(36.35f, 0.08f, 12.4f), 0.95f, DarkSteel, 0.8f); Railing(new(34.05f, y, deck), new(34.05f, 0.08f, 12.4f), 0.95f, DarkSteel, 0.8f); To = lod;
        foreach (float x in stackalloc[] { -30f, -8f, 30f }) YardLamp(x, zf0 + 0.6f, 90, 5.5f, 1, y); Warped(); Shine();
    }

    /// <summary>Square in front of the transfer station: bicycles, trees, a lane to drop people off, short-stay bays. Behind the tracks a strip of green.</summary>
    void TransferForecourt(uint line)
    {
        var lod = To; const float hf = 40; Tiles(-hw, 2.5f, hw, hf, Slabs, 0.075f, 3f); Tiles(-44.5f, 29.8f, 45, 35.4f, Tarmac, 0.08f, 3f); Tiles(26.2f, 18.2f, 47.2f, 29.8f, Tarmac, 0.0795f); Pave(-44.5f, 35.4f, -38.5f, hf, Tarmac, 0.081f); Pave(39, 35.4f, 45, hf, Tarmac, 0.081f); Pave(-hw + 0.6f, -hf + 0.4f, hw - 0.6f, -30.4f, Lawn, 0.08f); Pave(-hw + 0.6f, -30.4f, hw - 0.6f, -29.8f, Slabs, 0.081f);
        AccessBays(26.6f, 18.4f, -1); Stalls(26.6f + 3 * BayW, 18.4f, 4, -1, null, true); Route((42, hf), (42, 26.8f), (28, 26.8f)); for (int i = 0; i < 4; i++) LaneArrow(-26 + i * 16, 31.3f, 90); LaneArrow(-41.5f, 37.4f, 180, 2.4f); LaneArrow(42, 37.4f, 0, 2.4f); PPost(25.6f, 28.4f, 90, 2.8f, 0.9f);
        // lay-by with a hatched edge, zebra in front of the hall
        Hatch(-32, 33.6f, 4, 35.3f, 0xC9A43A); To = lod & Lod.Near; for (int i = 0; i < 8; i++) Flat(12.1f + i * 0.55f - 0.15f, 30, 12.1f + i * 0.55f + 0.15f, 35.2f, 0.09f, PaintW); To = lod; Bollards(-36, 9, 29.4f, 2.2f); Bollards(19, 24, 29.4f, 2.2f);
        BikeShelter(-37.4f, 15.4f, 0, 15); BikeShelter(-37.4f, 20.6f, 0, 15); for (int i = 0; i < 3; i++) BikeRack(tx_(i), 21.2f, 0, 6); for (int i = 0; i < 3; i++) BikeRack(tx_(i), 25.4f, 0, 6); static float tx_(int i) => HighTrackX - 5 + i * 5;
        for (int i = 0; i < 5; i++) { float x = -24 + i * 6.4f; if (i == 2) { Rigid(x, 21.5f); FlowerBed(x, 21.5f, 2.3f, 0x9A5A66); Warped(); continue; } Isle(x - 1.8f, 19.4f, x + 1.8f, 23.4f, Bark, 1.4f); IslePlants(x - 1.5f, x + 1.5f, 20.4f, 0.9f); Tree(x, 21.6f, 6, 9.5f); Bench(x, 24.4f, 0); Bench(x, 18.4f, 180); }
        float a = -37, b = 37.6f; Isle(a, 36.2f, b, 39.4f, Lawn, 1.2f); Push(0, 0.12f, 0); Hedge(a + 1.4f, 38.7f, b - 1.4f, 38.7f, 0.6f, 0.7f); Pop(); for (float x = a + 4; x < b - 2; x += 9.3f) if (MathF.Abs(x - 14) > 9.8f) Tree(x, 37.4f, 6, 9);
        foreach (var (x, z) in stackalloc[] { (-42f, 27f), (-28f, 28f), (-10f, 28f), (3f, 28f), (22.6f, 28.2f), (-28f, 17f), (-4f, 16.5f) }) { LampPost(x, z, 4.4f); _pools.Add((new(x, 0, z), 9, 0.36f)); } YardLamp(46.8f, 24, 180, 6, 1); Flags(-20, 15.4f, 2); Prop(1.4f, 17.6f, 0, () => { BoxC(0, 0, 0, 1.5f, 2.3f, 0.25f, DarkSteel); for (int q = 0; q < 2; q++) { Push(0, 0, 0, q * 180); Board(-0.62f, 0.7f, 0.62f, 2.1f, 0.135f, 0xAFC4CF); Pop(); } });
        // kiosk
        Rigid(-33, 25.6f); BoxC(-33, 0, 25.6f, 3.6f, 2.7f, 2.4f, M(Tex.Panel, 0xC6C8C5), Side.Ring); BoxC(-33, 2.7f, 25.6f, 4.6f, 0.22f, 3.6f, M(Tex.Plain, line), Side.All); To = lod & Lod.Near; Push(-33, 0, 26.8f); Pane(-1.4f, 0.95f, 1.4f, 2.4f, 0.03f, Fac.WinShop, Trim.DarkGrey, 2); Pop(); To = lod; Warped(); TableSet(-29.8f, 26.4f, true, line); TableSet(-29.6f, 23.8f, true, line);
        // behind the tracks
        for (int i = 0; i < 11; i++) { float x = -44 + i * 8.8f; if (MathF.Abs(x - HighTrackX) > 8.6f) Tree(x, -36.6f + (i % 2) * 2.2f, 6, 10); } Hedge(-hw + 0.8f, -hf + 0.9f, hw - 0.8f, -hf + 0.9f, 0.8f, 1.4f); Box(-26, 0, -25.4f, -23, 1f, -23, M(Tex.Concrete, 0xA6A39A), Side.NoBottom); Push(-24.5f, 0, -25.4f, 180); Steps(0, 0, 3f, 1f, M(Tex.Concrete, 0xA6A39A), 0.32f); Pop(); Pave(-25.4f, -30f, -23.6f, -26.8f, Slabs, 0.082f);
    }
}
