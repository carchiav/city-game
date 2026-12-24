using System;
using System.Collections.Generic;
using Godot;

namespace CityGame;

// Missing-middle housing: duplex, triplex, fourplex. Courts and garden apartments are in LotGarden.cs.
sealed partial class Lot
{
    /// <summary>Wall-mounted letter boxes, one per home, in a wall frame.</summary>
    void LetterBoxes(float x, float y, int n)
    {
        var s = To; To &= Lod.Near; for (int i = 0; i < n; i++) BoxC(x, y - i * 0.3f, 0.07f, 0.3f, 0.22f, 0.14f, M(Tex.Plain, 0x2A2D30), Side.Front | Side.Left | Side.Right | Side.Top); To = s;
    }

    /// <summary>Drive along one side of the lot to a few bays beside its end, behind the building.</summary>
    void SideDrive(float side, float zBack, Mat m, int most)
    {
        const float w = 3.1f; float x0 = side < 0 ? -hw + 0.2f : hw - 0.2f - w, yard = zBack + hd; bool was = _snug; _snug = true; Lane(x0, -hd + 0.4f, x0 + w, hd, m);
        int n = Math.Min(Math.Min(most, Want), (int)((yard - 1f) / BayW)); if (n > 0) { float a = side < 0 ? x0 + w + 0.05f : x0 - 5.05f, z1 = -hd + 0.5f + n * BayW; Pave(a, -hd + 0.4f, a + 5, z1 + 0.1f, m, 0.077f); Bays(a, -hd + 0.5f, a + 5, z1, true, -(int)side, BayW, true, m); Route((x0 + w / 2, hd), (x0 + w / 2, -hd + 1.8f)); } _snug = was;
    }

    // ------------------------------------------------------------ duplex

    void Duplex()
    {
        int v = Var; var h = PickHouseLook(S.Wealth); int floors = v is 3 or 2 ? 2 : S.Stage >= 3 || v == 4 ? 2 : 1; bool wide = W > 20; Base(Lawn, 0x8A867C);
        float fs = Math.Clamp(D * 0.24f, 4.8f, 7.5f), zF = hd - fs, bd = Math.Clamp(D * 0.36f, 8.4f, 11f), zB = zF - bd, bw = MathF.Min(W - (v is 1 or 3 or 4 ? 3.2f : 6f), wide ? 15f : 12.8f), pitch = R.F(0.5f, 0.68f); var vols = new List<Vol>();
        float d1 = -bw * 0.12f, d2 = bw * 0.12f, porchD = 0, nose = 0; bool sideStair = false; float px = 0; uint col2 = R.Pick(DoorCols);
        switch (v)
        {
            case 0: // craftsman pair: long roof, twin front gables, wide porches
            case 6:
                h.Wall = M(Tex.Siding, R.Pick(Sidings), true); h.Corners = true; h.Shutters = false; h.Eave = 0.7f; vols.Add(new Vol(-bw / 2, bw / 2, zB, zF, floors, v == 0 ? 'G' : 'H', true, 0.5f)); porchD = MathF.Min(2f, fs - 4.2f); d1 = -bw * 0.25f; d2 = bw * 0.25f;
                if (v == 0) { vols.Add(new Vol(-bw / 2, -bw * 0.02f, zF - 2.5f, zF + 0.02f, floors, 'G', false, 0.62f)); vols.Add(new Vol(bw * 0.02f, bw / 2, zF - 2.5f, zF + 0.02f, floors, 'G', false, 0.62f)); }
                break;
            case 1: // stucco and clay tile, garages in the middle
                h.Wall = M(Tex.Plaster, R.Pick<uint>(0xCBB994, 0xC4A98A, 0xCFC6B4, 0xBE9A7E), true); h.Roof = M(Tex.ClayTile, R.Pick(Clays), true); h.Corners = h.Shutters = false; h.Frame = Trim.Brown; h.Trim = M(Tex.Plain, 0x6E5440); h.Casing = h.Wall.Mul(1.06f);
                vols.Add(new Vol(-bw / 2, bw / 2, zB, zF, floors, 'H', true, 0.4f)); vols.Add(new Vol(-3.1f, 3.1f, zF - 3f, zF + 1.8f, 1, 'H', false, 0.4f) { GarageFront = true }); d1 = -bw / 2 + 1.7f; d2 = bw / 2 - 1.7f; break;
            case 2: // colonial with paired doors under one portico
                h.Wall = Dry ? M(Tex.Plaster, R.Pick(Sunny), true) : R.Chance(0.5f) ? M(Tex.Brick, R.Pick(Bricks), true) : M(Tex.Siding, 0xCFCBC0, true); h.Shutters = !Dry; h.Win = Fac.WinColonial; d1 = -0.85f; d2 = 0.85f; vols.Add(new Vol(-bw / 2, bw / 2, zB, zF, 2, 'G', true, 0.6f)); break;
            case 3: // stacked flats, gable to the street, outside stair
                bw = MathF.Min(bw, 9.2f); px = 1.5f; vols.Add(new Vol(px - bw / 2, px + bw / 2, zB - 1.5f, zF, 2, 'G', false, 0.75f)); d1 = d2 = px + bw * 0.2f; sideStair = true; porchD = 1.9f; break;
            case 4: // doors in the middle under a shared gable
                vols.Add(new Vol(-bw / 2, bw / 2, zB, zF, 2, 'H', true, 0.5f) { GarageFront = true }); vols.Add(new Vol(-bw * 0.17f, bw * 0.17f, zF - 3f, zF + 1.1f, 2, 'G', false, 0.8f) { NoFrontWindows = true }); d1 = -bw * 0.085f; d2 = bw * 0.085f; break;
            case 5: // offset halves
                nose = MathF.Min(1.8f, fs - 4.6f); vols.Add(new Vol(-bw / 2, 0.1f, zB, zF, floors, 'G', true, pitch)); vols.Add(new Vol(0, bw / 2, zB + nose, zF + nose, floors, 'G', true, pitch) { Wall = M(h.Wall.Tex, h.Wall.Tex == Tex.Brick ? R.Pick(Bricks) : h.Wall.Tex == Tex.Siding ? R.Pick(Sidings) : R.Pick(Renders), true) }); d1 = -bw * 0.22f; d2 = bw * 0.22f; break;
            default: // modern mirrored boxes
                h.Wall = M(Tex.Plaster, 0xC9C6BE, true); h.Trim = M(Tex.Plain, 0x2F3336); h.Casing = h.Trim; h.Frame = Trim.DarkGrey; h.Win = Fac.WinPicture; h.Shutters = h.Corners = false; h.Y0 = 0.25f; var wood = M(Tex.Plank, R.Pick<uint>(0x8B6240, 0x6F5038), true);
                vols.Add(new Vol(-bw / 2, bw / 2, zB, zF, 2, 'F', true, 0) { Fh = 3f }); vols.Add(new Vol(-bw / 2 - 0.06f, -bw * 0.22f, zF - 4f, zF + 1f, 2, 'F', true, 0) { Fh = 3.1f, Wall = wood }); vols.Add(new Vol(bw * 0.22f, bw / 2 + 0.06f, zF - 4f, zF + 1f, 2, 'F', true, 0) { Fh = 3.1f, Wall = wood }); d1 = -bw * 0.1f; d2 = bw * 0.1f; break;
        }
        var m0 = vols[0]; m0.HasDoor = true; m0.DoorX = d1; m0.DoorX2 = d2; vols[0] = m0; if (v == 0) for (int i = 1; i < 3; i++) { var t = vols[i]; t.HasDoor = true; t.DoorX = d1; t.DoorX2 = d2; vols[i] = t; } if (v == 5) { var t = vols[1]; t.HasDoor = true; t.DoorX = d2; vols[1] = t; }
        float cx = (m0.X0 + m0.X1) / 2, cz = (m0.Z0 + m0.Z1) / 2; Rigid(cx, cz); for (int i = 0; i < vols.Count; i++) { HouseVol(vols, i, h); if (v == 1 && vols[i].GarageFront) TwinGarage(vols[i], h); }
        float DoorZ(float x) { float z = zF; foreach (var q in vols) if (x > q.X0 && x < q.X1) z = MathF.Max(z, q.Z1); return z; }
        // entrances
        if (v is 0 or 6)
        {
            Push(0, 0, zF); var stone = M(Tex.Stone, 0x9C9384); for (int k = 0; k < 2; k++) { float dx = k == 0 ? d1 : d2, a = k == 0 ? -bw / 2 + 0.2f : 0.35f, b = k == 0 ? -0.35f : bw / 2 - 0.2f; Door(dx, h.Y0, 1f, 2.1f, k == 0 ? h.DoorCol : col2, h.Trim); Porch(a, b, porchD, h.Y0 - 0.03f, h.Y0 + 2.45f, stone, h.Trim, h.Roof, h.Trim, true, dx, false, 0.24f, true); }
            Pop();
        }
        else if (v == 2) { Push(0, 0, zF); Door(d1, h.Y0, 0.95f, 2.1f, h.DoorCol, h.Trim, false); Door(d2, h.Y0, 0.95f, 2.1f, h.DoorCol, h.Trim); Portico(0, 3.8f, 1.7f, h.Y0, h); Pop(); }
        else if (sideStair)
        {
            Push(0, 0, zF); Door(d1, h.Y0, 1f, 2.1f, h.DoorCol, h.Trim); Porch(m0.X0 + 0.1f, m0.X1 - 0.1f, porchD, h.Y0 - 0.03f, h.Y0 + 2.4f, M(Tex.Plank, 0x8C7A66), h.Trim, h.Roof, h.Trim, true, d1); Pop(); OutsideStair(m0.X0, zF - 1.2f, h.Y0, m0.Fh, h.Trim, col2);
        }
        else for (int k = 0; k < 2; k++)
            {
                float dx = k == 0 ? d1 : d2; Push(0, 0, DoorZ(dx)); Door(dx, h.Y0, 1f, 2.1f, k == 0 ? h.DoorCol : col2, h.Trim, true); Box(dx - 0.8f, 0, 0, dx + 0.8f, h.Y0 - 0.02f, 1.1f, Conc, Side.Front | Side.Left | Side.Right | Side.Top); Steps(dx, 1.1f, 1.3f, h.Y0 - 0.02f, Conc);
                if (v is 7 or 4) { var s = To; To &= Lod.Near; Box(dx - 0.8f, h.Y0 + 2.35f, 0, dx + 0.8f, h.Y0 + 2.48f, 1.2f, h.Trim, Side.All); To = s; } else ShedRoof(dx - 0.9f, dx + 0.9f, 0, 1.1f, h.Y0 + 2.35f, h.Y0 + 2.75f, h.Roof, h.Trim, 0.1f); Pop();
            }
        if (v == 4) { Push(0, 0, zF); for (int k = -1; k <= 1; k += 2) GarageDoor(k * bw * 0.335f, 0.08f, 2.6f, 2.25f, h.GarageCol, h.Trim); Pop(); Push(0, 0, zF + 1.1f); Window(0, h.Y0 + 3.7f, 1.8f, 1.5f, h.Win, h.Frame, h.Casing); Pop(); }
        float ye = m0.Eaves(h.Y0); if (m0.Roof != 'F' && v != 3) for (int k = -1; k <= 1; k += 2) if (R.Chance(0.7f)) Chimney(cx + k * bw * 0.24f, cz - 1f, ye, ye + bd / 2 * m0.Pitch + 0.9f, 0.7f, 0.7f, 0x8E5140);
        PlantBed(m0.X0, m0.X1, zF, (d1 + d2) / 2, porchD, S.Wealth, v == 3 ? -hw + 1.7f : v == 4 ? bw * 0.335f : v == 1 ? 0 : hw - 1.5f, v == 3 ? 4.8f : v == 1 ? 5.8f : 2.8f, v != 3); Box2Ground(vols); Warped();
        // drives, paths, yard
        var drive = S.Wealth == 1 ? M(Tex.Concrete, 0x86837B) : R.Pick(Tarmac, M(Tex.Concrete, 0x98958C), Slabs); var pv = new Vector2(cx, cz);
        if (v == 1) { Path(-2.9f, 2.9f, hd, -2.9f, 2.9f, zF + 1.8f, pv, drive); Park(-1.4f, zF + 4.6f, 1, pv, zF + 1.8f); Park(1.4f, zF + 4.6f, 1, pv, zF + 1.8f); }
        else if (v == 4) for (int k = -1; k <= 1; k += 2) { float x = k * bw * 0.335f; Path(x - 1.4f, x + 1.4f, hd, x - 1.4f, x + 1.4f, zF, pv, drive); Park(x, MathF.Min(zF + 3.6f, hd - 2.3f), 1, pv, zF); }
        else if (v == 3) { Path(-hw + 0.4f, -hw + 3f, hd, -hw + 0.4f, -hw + 3f, zF - 2f, new(-hw + 1.7f, zF), drive); Park(-hw + 1.7f, MathF.Min(zF + porchD + 2.4f, hd - 2.3f), 1, new(-hw + 1.7f, zF), zF - 2f); }
        else for (int k = -1; k <= 1; k += 2) { float x = k * (hw - 1.5f), z = MathF.Min(zF + MathF.Max(porchD, MathF.Max(nose, v == 7 ? 1 : 0)) + 2.4f, hd - 2.3f); Path(x - 1.45f, x + 1.45f, hd, x - 1.45f, x + 1.45f, zF, pv, drive, 0.079f); Park(x, z, 1, pv, zF); }
        for (int k = 0; k < 2; k++) { float dx = k == 0 ? d1 : d2, z = DoorZ(dx) + (porchD > 0 ? porchD : 1.1f) + 0.5f; if (k == 1 && d2 - d1 < 2f) break; Path(dx - 0.5f, dx + 0.5f, hd, dx - 0.5f, dx + 0.5f, z, pv, Slabs, 0.085f); }
        SharedYard(zB, 2); float mx = d1 * (v == 1 ? 0.8f : 0.4f); Mailbox(mx - 0.2f, hd - 0.6f); Mailbox(mx + 0.3f, hd - 0.6f); if (v != 1) Tree(R.Sign() * 0.6f, hd - 2.2f, 5, 8);
    }

    void TwinGarage(in Vol v, in HouseLook h)
    {
        Push((v.X0 + v.X1) / 2, 0, v.Z1); for (int k = -1; k <= 1; k += 2) GarageDoor(k * 1.45f, 0.08f, 2.45f, 2.2f, h.GarageCol, h.Trim); Pop();
    }

    void Portico(float cx, float w, float d, float y0, in HouseLook h)
    {
        Box(cx - w / 2, 0, 0, cx + w / 2, y0 - 0.02f, d, Conc, Side.Front | Side.Left | Side.Right | Side.Top); Steps(cx, d, w * 0.75f, y0 - 0.02f, Conc); var s = To; To &= Lod.Near;
        for (int k = -1; k <= 1; k += 2) Cyl(cx + k * (w / 2 - 0.25f), d - 0.2f, y0, y0 + 2.45f, 0.13f, 0.11f, 10, h.Trim, false); Box(cx - w / 2, y0 + 2.45f, 0, cx + w / 2, y0 + 2.7f, d, h.Trim, Side.All); To = s;
        GableRoof(cx - w / 2, cx + w / 2, -0.2f, d, y0 + 2.7f, 0.45f, false, h.Roof, h.Trim, h.Trim, 0.12f, 0.1f, false);
    }

    /// <summary>Open wooden stair up the left side of a house to a door on the first floor.</summary>
    void OutsideStair(float xWall, float z, float y0, float fh, Mat trim, uint door)
    {
        var s = To; To &= Lod.Near; var w = M(Tex.Plank, 0x8C7A66); float top = y0 + fh, run = 4.6f, x0 = xWall - 1.15f; Push(OnWall(new(xWall, 0, z - run - 1.6f), new(xWall, 0, z))); Door(0.8f, top, 0.95f, 2.05f, door, trim); Pop();
        Box(x0, top - 0.15f, z - run - 1.6f, xWall, top, z - run, w, Side.All); for (int i = 0; i < 4; i++) BoxC(i % 2 == 0 ? x0 + 0.08f : xWall - 0.08f, 0, i < 2 ? z - run - 1.5f : z - run - 0.1f, 0.12f, top - 0.15f, 0.12f, w, Side.Ring);
        int n = 14; for (int i = 0; i < n; i++) { float t = (i + 0.5f) / n; Box(x0 + 0.06f, t * top - 0.04f, z - run * t - 0.16f, xWall - 0.06f, t * top + 0.02f, z - run * t + 0.16f, w, Side.All); }
        Bar(new(x0 + 0.03f, 0, z), new(x0 + 0.03f, top - 0.1f, z - run), 0.06f, 0.25f, w); Bar(new(x0 + 0.03f, 0.95f, z), new(x0 + 0.03f, top + 0.9f, z - run), 0.06f, 0.08f, trim); for (int i = 0; i <= 7; i++) { float t = i / 7f; BoxC(x0 + 0.03f, t * top, z - run * t, 0.05f, 0.95f, 0.05f, trim, Side.Ring); }
        Railing(new(x0 + 0.03f, top, z - run - 1.55f), new(x0 + 0.03f, top, z - run), 0.95f, trim); Railing(new(x0, top, z - run - 1.57f), new(xWall, top, z - run - 1.57f), 0.95f, trim); To = s;
    }

    /// <summary>Back garden split between n homes, with fences, patios and trees.</summary>
    void SharedYard(float zB, int n)
    {
        float d = zB + hd; if (d < 3) return; _snug = false; uint fc = R.Pick<uint>(0x8A6B4A, 0x9A8264, 0x6E5A48); const float e = 0.2f; float zf = zB + 2.5f;
        FenceWood(-hw + e, zf, -hw + e, -hd + e, 1.7f, fc); FenceWood(-hw + e, -hd + e, hw - e, -hd + e, 1.7f, fc); FenceWood(hw - e, -hd + e, hw - e, zf, 1.7f, fc);
        for (int i = 0; i < n; i++)
        {
            float a = Mathf.Lerp(-hw, hw, (float)i / n), b = Mathf.Lerp(-hw, hw, (i + 1f) / n), c = (a + b) / 2; if (i > 0) FenceWood(a, zB - 0.3f, a, -hd + e, 1.6f, fc); Pave(c - 1.9f, zB - 2.8f, c + 1.9f, zB, S.Wealth == 1 ? M(Tex.Concrete, 0x86837B) : R.Pick(Slabs, M(Tex.Plank, 0x8C7258)), 0.085f);
            if (S.Wealth > 1 || R.Chance(0.4f)) TableSet(c, zB - 1.5f, R.Chance(0.5f), R.Pick(AwningCols)); if (d > 6.5f) { Tree(c + R.F(-1.5f, 1.5f), -hd + R.F(1.6f, 3f), 4.5f, 9f); if (R.Chance(0.4f)) Shed(b - 1.8f, -hd + 1.7f, 0, 1.9f, 2f, 0x7A6248); else if (R.Chance(0.4f)) VegPatch(b - 2.4f, -hd + 2.2f); }
            Bin(a + 0.9f, zB + 0.6f, i % 2 == 0 ? 0x3C4A42u : 0x2F4A66u);
        }
        _snug = true;
    }

    // ------------------------------------------------------------ triplex

    void Triplex()
    {
        int v = Var; var h = PickHouseLook(S.Wealth); bool brick = v is 2 or 5; h.Wall = brick ? M(Tex.Brick, R.Pick(Bricks), true) : M(Tex.Siding, R.Pick(Sidings), true); if (S.Wealth == 1) h.Wall = h.Wall.Mul(0.86f); h.Corners = !brick; h.Shutters = false; h.Y0 = 0.6f; h.Win = Fac.WinSash; h.Trim = White.Tint(0xCFCCC3); h.Casing = h.Trim; h.Frame = Trim.White;
        Base(Lawn, 0x8A867C); const float fh = 2.95f; float side = v % 2 == 0 ? 1 : -1, bw = MathF.Min(W - 5.2f, 9.6f), cx = -side * ((W - bw) / 2 - 1.1f), fs = 4.2f, zF = hd - fs, bd = Math.Clamp(D * 0.48f, 11f, 15f), zB = zF - bd, ye = h.Y0 + 3 * fh; bool hip = v is 3 or 6; bool full = v is 0 or 4 or 7; float doorX = cx - side * bw * (full ? 0.3f : 0.32f);
        var vols = new List<Vol> { new(cx - bw / 2, cx + bw / 2, zB, zF, 3, hip ? 'H' : 'N', true, 0.35f) { Fh = fh, HasDoor = true, DoorX = doorX, NoFrontWindows = true } }; Rigid(cx, (zF + zB) / 2); HouseVol(vols, 0, h);
        if (!hip) { var fp = Rect(cx - bw / 2, zB, cx + bw / 2, zF); FlatRoof(fp, ye, 0.5f, Roofing, h.Wall, h.Trim, 0.2f); Cornice(fp, ye + 0.5f, 0.75f, h.Trim, true); AcUnit(cx, ye, zB + 3f, 1.3f, 0.9f, 1.1f); Vent(cx + 2, ye, zB + 5f); Chimney(cx + bw * 0.3f, zB + bd * 0.4f, ye, ye + 1.7f, 0.7f, 0.7f, 0x7A4A3C); }
        Push(0, 0, zF); Door(doorX, h.Y0, 1.05f, 2.1f, h.DoorCol, h.Trim); LetterBoxes(doorX + side * 0.95f, h.Y0 + 1.5f, 3);
        float pa = full ? cx - bw / 2 + 0.1f : MathF.Min(doorX - side * bw * 0.17f, doorX + side * bw * 0.27f), pb = full ? cx + bw / 2 - 0.1f : MathF.Max(doorX - side * bw * 0.17f, doorX + side * bw * 0.27f); const float pd = 2.1f; var deck = M(Tex.Plank, 0x8C7A66); Stop(pa, 0, pb, pd);
        if (!brick)
        {
            // three stacked porches
            for (int f = 0; f < 3; f++)
            {
                float y = h.Y0 + f * fh; Box(pa, f == 0 ? 0 : y - 0.25f, 0, pb, y - 0.02f, pd, f == 0 ? deck : h.Trim, Side.All & ~Side.Back, deck); var s = To; To &= Lod.Near;
                int np = full ? 4 : 3; for (int i = 0; i < np; i++) { float x = Mathf.Lerp(pa + 0.1f, pb - 0.1f, i / (np - 1f)); BoxC(x, y, pd - 0.12f, 0.18f, fh - 0.25f, 0.18f, h.Trim, Side.Ring); }
                float ga = f == 0 ? MathF.Max(pa, doorX - 0.75f) : pb, gb = f == 0 ? MathF.Min(pb, doorX + 0.75f) : pb; Railing(new(pa + 0.1f, y, pd - 0.12f), new(ga, y, pd - 0.12f), 0.95f, h.Trim, 0.24f); if (gb < pb - 0.4f) Railing(new(gb, y, pd - 0.12f), new(pb - 0.1f, y, pd - 0.12f), 0.95f, h.Trim, 0.24f); Railing(new(pa + 0.08f, y, 0.05f), new(pa + 0.08f, y, pd - 0.12f), 0.95f, h.Trim, 0.24f); Railing(new(pb - 0.08f, y, 0.05f), new(pb - 0.08f, y, pd - 0.12f), 0.95f, h.Trim, 0.24f); To = s;
                if (f > 0) Door(doorX, y, 0.95f, 2.05f, h.DoorCol, h.Trim, true); Hang(f == 0 ? Haunt.Porch : Haunt.Balcony, pa, 0.05f, pb, pd - 0.12f, y - 0.02f, 0.97f);
            }
            if (v is 4 or 3) GableRoof(pa - 0.1f, pb + 0.1f, -0.3f, pd + 0.1f, ye, 0.42f, false, h.Roof, h.Trim, h.Wall, 0.25f, 0.2f, false); else { Box(pa - 0.2f, ye - 0.05f, 0, pb + 0.2f, ye + 0.3f, pd + 0.25f, h.Trim, Side.All & ~Side.Back, Roofing); } Steps(doorX, pd, 1.4f, h.Y0 - 0.02f, Conc);
        }
        else { Box(doorX - 1f, 0, 0, doorX + 1f, h.Y0 - 0.02f, 1.1f, Conc, Side.Front | Side.Left | Side.Right | Side.Top); Steps(doorX, 1.1f, 1.5f, h.Y0 - 0.02f, Conc); Box(doorX - 1f, h.Y0 + 2.6f, 0, doorX + 1f, h.Y0 + 2.85f, 1f, h.Trim, Side.All); for (int f = 1; f < 3; f++) Window(doorX, h.Y0 + f * fh + 0.8f, 1f, 1.5f, h.Win, h.Frame, h.Casing); }
        // the other half: bay windows or plain sashes
        if (full) for (int f = 0; f < 3; f++) for (int i = 0; i < 2; i++) Window(cx + side * bw * (0.05f + i * 0.27f), h.Y0 + f * fh + 0.8f, 1.05f, 1.5f, h.Win, h.Frame, h.Casing);
        else BayStack(cx + side * bw * 0.22f, bw * 0.4f, 0.95f, h.Y0 - 0.1f, fh, 3, h.Wall, Fac.HouseTall, Trim.White, h.Trim, Roofing); Pop();
        if (S.Wealth < 3) FireRear(cx, zB, h.Y0, fh); PlantBed(cx - bw / 2 + (side < 0 ? 0.9f : 0), cx + bw / 2 - (side > 0 ? 0.9f : 0), zF, doorX, full && !brick ? pd : 0.4f, S.Wealth); Box2Ground(vols); Warped();
        Path(doorX - 0.6f, doorX + 0.6f, hd, doorX - 0.6f, doorX + 0.6f, zF + (brick ? 1.6f : pd + 0.5f), new(cx, (zF + zB) / 2), Slabs, 0.085f); SideDrive(side, zB, S.Wealth == 1 ? M(Tex.Concrete, 0x86837B) : Tarmac, 3); YardStrip(zB, side);
        if (R.Chance(0.6f)) { float a = side > 0 ? -hw + 0.3f : -hw + 3.8f, b = side > 0 ? hw - 3.8f : hw - 0.3f; if (v % 3 == 0) FenceSteel(a, hd - 0.2f, doorX - 0.8f, hd - 0.2f, 1f, 0x2A2D30, 0.2f); else FencePicket(a, hd - 0.2f, doorX - 0.8f, hd - 0.2f); if (v % 3 == 0) FenceSteel(doorX + 0.8f, hd - 0.2f, b, hd - 0.2f, 1f, 0x2A2D30, 0.2f); else FencePicket(doorX + 0.8f, hd - 0.2f, b, hd - 0.2f); }
    }
    /// <summary>Wooden back porches and stair behind a triple-decker.</summary>
    void FireRear(float cx, float zB, float y0, float fh)
    {
        var s = To; To &= Lod.Near; var w = M(Tex.Plank, 0x7E6E5C); Push(cx, 0, zB, 180); for (int f = 1; f < 3; f++) { float y = y0 + f * fh; Box(-2.2f, y - 0.2f, 0, 2.2f, y, 1.6f, w, Side.All & ~Side.Back); Railing(new(-2.2f, y, 1.55f), new(2.2f, y, 1.55f), 0.95f, w, 0.3f); Door(1.2f, y, 0.9f, 2f, 0xB9B4A8, w); Hang(Haunt.Balcony, -2.2f, 0.05f, 2.2f, 1.55f, y, 0.95f); Bar(new(-2f, y - fh, 0.9f), new(1f, y - 0.1f, 0.9f), 0.8f, 0.14f, w); }
        for (int i = 0; i < 2; i++) BoxC(i * 4.2f - 2.1f, 0, 1.5f, 0.15f, y0 + 2 * fh, 0.15f, w, Side.Ring); Pop(); To = s;
    }
    void YardStrip(float zB, float driveSide)
    {
        float d = zB + hd, x = -driveSide * (hw - 1.8f); uint fc = 0x8A6B4A; FenceWood(-driveSide * (hw - 0.15f), zB + 3, -driveSide * (hw - 0.15f), -hd + 0.2f, 1.7f, fc); FenceWood(-hw + 0.2f, -hd + 0.2f, hw - 0.2f, -hd + 0.2f, 1.7f, fc);
        if (d > 6) { Tree(x, -hd + 2.2f, 5, 9); Tree(x * 0.75f, zB - 1.8f, 4, 6); } Bin(x, zB + 0.5f); Bin(x + driveSide * 0.7f, zB + 0.5f, 0x2F4A66); Bin(x + driveSide * 1.4f, zB + 0.5f, 0x5C6470);
    }

    // ------------------------------------------------------------ fourplex

    void Fourplex()
    {
        int v = Var; var h = PickHouseLook(S.Wealth); int look = v % 4; h.Wall = look switch { 0 or 1 or 3 when Dry => M(Tex.Plaster, R.Pick(Sunny), true), 0 => M(Tex.Brick, R.Pick(Bricks), true), 1 => M(Tex.Plaster, R.Pick(Renders), true), 2 => M(Tex.Siding, R.Pick(Sidings), true), _ => M(Tex.Brick, R.Pick<uint>(0xAE9478, 0xCFC8BB, 0x935943), true) }; if (S.Wealth == 1) h.Wall = h.Wall.Mul(0.86f);
        h.Corners = look == 2; h.Shutters = v is 0 or 6; h.Y0 = 0.6f; h.Win = v == 5 ? Fac.WinCasement : Fac.WinSash; h.Trim = M(Tex.Plain, v == 5 ? 0x3B4146u : 0xCFCCC3u); h.Casing = h.Trim; h.Frame = v == 5 ? Trim.DarkGrey : Trim.White; if (v == 1 || Dry) h.Roof = M(Tex.ClayTile, R.Pick(Clays), true);
        Base(Lawn, 0x8A867C); const float fh = 3.0f; float side = v % 2 == 0 ? 1 : -1, bw = MathF.Min(W - 5.4f, 15f), cx = -side * ((W - bw) / 2 - 0.7f), fs = Math.Clamp(D * 0.2f, 4.4f, 6.5f), zF = hd - fs, bd = Math.Clamp(D * 0.38f, 9.5f, 12f), zB = zF - bd, ye = h.Y0 + 2 * fh; bool flat = v is 3 or 4 or 7;
        var vols = new List<Vol> { new(cx - bw / 2, cx + bw / 2, zB, zF, 2, flat ? 'N' : 'H', true, 0.45f) { Fh = fh, HasDoor = true, DoorX = cx, NoFrontWindows = true } }; if (v is 1 or 6) vols.Add(new Vol(cx - 1.9f, cx + 1.9f, zF - 2f, zF + 0.9f, 2, 'G', false, 0.7f) { Fh = fh, NoFrontWindows = true });
        Rigid(cx, (zF + zB) / 2); for (int i = 0; i < vols.Count; i++) HouseVol(vols, i, h); if (flat) { var fp = Rect(cx - bw / 2, zB, cx + bw / 2, zF); FlatRoof(fp, ye, 0.8f, Roofing, h.Wall, h.Trim, 0.25f); Cornice(fp, ye + 0.7f, 0.6f, h.Trim, look == 0); AcUnit(cx - 2.5f, ye, zB + 3f, 1.3f, 0.9f, 1.1f); AcUnit(cx + 2.5f, ye, zB + 3f, 1.3f, 0.9f, 1.1f); } else Chimney(cx + bw * 0.2f, zB + 3f, ye, ye + bd * 0.24f + 1.3f, 0.8f, 0.8f, 0x8E5140);
        // central entry with a tall stair window
        float ze = vols.Count > 1 ? zF + 0.9f : zF; Push(0, 0, ze); Door(cx, h.Y0, 1.5f, 2.2f, h.DoorCol, h.Trim, true, true); Window(cx, h.Y0 + 3.15f, 1.3f, 2.1f, Fac.WinArch, h.Frame, h.Casing); LetterBoxes(cx + 1.45f, h.Y0 + 1.55f, 2); LetterBoxes(cx - 1.35f, h.Y0 + 1.55f, 2);
        bool gallery = v is 3 or 7; if (gallery)
        {
            // porches on both floors across the whole front, on a narrow lot a little short of the drive
            float inset = W < 20 ? 0.8f : 0.1f, pa = cx - bw / 2 + (side < 0 ? inset : 0.1f), pb = cx + bw / 2 - (side > 0 ? inset : 0.1f); const float pd = 2.1f; var deck = M(Tex.Plank, 0x8C7A66); Stop(pa, 0, pb, pd);
            for (int f = 0; f < 2; f++)
            {
                float y = h.Y0 + f * fh; Box(pa, f == 0 ? 0 : y - 0.25f, 0, pb, y - 0.02f, pd, f == 0 ? Conc : h.Trim, Side.All & ~Side.Back, deck); var s = To; To &= Lod.Near;
                for (int i = 0; i < 6; i++) { float x = Mathf.Lerp(pa + 0.12f, pb - 0.12f, i / 5f); if (f == 0) BoxC(x, y, pd - 0.16f, 0.36f, 0.8f, 0.36f, h.Wall.Unpainted()); BoxC(x, y, pd - 0.16f, 0.2f, fh - 0.25f, 0.2f, h.Trim, Side.Ring); }
                if (f == 1) Railing(new(pa + 0.1f, y, pd - 0.14f), new(pb - 0.1f, y, pd - 0.14f), 0.95f, h.Trim, 0.24f); else for (int k = -1; k <= 1; k += 2) Railing(new(k < 0 ? pa + 0.1f : cx + 1f, y, pd - 0.14f), new(k < 0 ? cx - 1f : pb - 0.1f, y, pd - 0.14f), 0.95f, h.Trim, 0.24f); for (int k = -1; k <= 1; k += 2) Railing(new(k < 0 ? pa + 0.08f : pb - 0.08f, y, 0.05f), new(k < 0 ? pa + 0.08f : pb - 0.08f, y, pd - 0.14f), 0.95f, h.Trim, 0.24f); To = s; for (int k = 0; k < 2; k++) Hang(f == 0 ? Haunt.Porch : Haunt.Balcony, k == 0 ? pa : cx, 0.05f, k == 0 ? cx : pb, pd - 0.14f, y - 0.02f, 0.97f);
            }
            Box(pa - 0.2f, ye - 0.05f, 0, pb + 0.2f, ye + 0.3f, pd + 0.25f, h.Trim, Side.All & ~Side.Back, Roofing); Steps(cx, pd, 2f, h.Y0 - 0.02f, Conc);
        }
        else if (v % 3 == 0) Portico(cx, 3.2f, 1.5f, h.Y0, h); else { Box(cx - 1.2f, 0, 0, cx + 1.2f, h.Y0 - 0.02f, 1.3f, Conc, Side.Front | Side.Left | Side.Right | Side.Top); Steps(cx, 1.3f, 1.8f, h.Y0 - 0.02f, Conc); var s = To; To &= Lod.Near; Box(cx - 1.3f, h.Y0 + 2.55f, 0, cx + 1.3f, h.Y0 + 2.75f, 1.4f, h.Trim, Side.All); To = s; } Pop();
        // four matching window groups
        Push(0, 0, zF); float gc = bw * 0.29f, gw = MathF.Min(bw * 0.32f, 4f); bool bays = v is 2 or 5; for (int k = -1; k <= 1; k += 2)
        {
            float x = cx + k * gc; if (bays) { BayStack(x, gw, 0.85f, h.Y0 - 0.1f, fh, 2, h.Wall, Fac.HouseTall, h.Frame, h.Trim, Roofing); continue; }
            for (int f = 0; f < 2; f++)
            {
                float y = h.Y0 + f * fh; if (f == 1 && !h.Shutters && !gallery) { Window(x, y + 0.1f, 1.7f, 2.15f, Fac.WinDoor, Trim.DarkGrey, h.Casing); Balcony(x, y, MathF.Min(gw, 3f), 1.15f, Conc, h.Trim, v == 4); Window(x + k * 1.75f, y + 0.85f, 0.95f, 1.35f, h.Win, h.Frame, h.Casing); }
                else for (int q = -1; q <= 1; q += 2) Window(x + q * gw * 0.27f, y + 0.8f, 1.05f, 1.45f, h.Win, h.Frame, h.Casing, h.Shutters && gw > 3.4f, h.ShutterCol);
            }
        }
        if (!bays) { var s2 = To; To &= Lod.Near; Box(cx - bw / 2, h.Y0 + fh - 0.14f, 0, cx - 2f, h.Y0 + fh + 0.02f, 0.06f, h.Trim, Side.Front | Side.Top | Side.Bottom); Box(cx + 2f, h.Y0 + fh - 0.14f, 0, cx + bw / 2, h.Y0 + fh + 0.02f, 0.06f, h.Trim, Side.Front | Side.Top | Side.Bottom); To = s2; } Pop();
        PlantBed(cx - bw / 2 + (side < 0 ? 0.9f : 0), cx + bw / 2 - (side > 0 ? 0.9f : 0), zF + (gallery ? 2.1f : bays ? 0.7f : 0), cx, 0, S.Wealth); Box2Ground(vols); Warped(); Path(cx - 0.8f, cx + 0.8f, hd, cx - 0.8f, cx + 0.8f, ze + 1.9f, new(cx, (zF + zB) / 2), Slabs, 0.085f); SideDrive(side, zB, Tarmac, 4); YardStrip(zB, side);
        for (int k = -1; k <= 1; k += 2) { float a = k < 0 ? (side < 0 ? -hw + 3.8f : -hw + 0.4f) : cx + 1.1f, b = k < 0 ? cx - 1.1f : (side > 0 ? hw - 3.8f : hw - 0.4f); if (v % 2 == 0) Hedge(a, hd - 0.45f, b, hd - 0.45f, 0.6f, 0.8f); Tree((a + b) / 2, hd - 2.2f, 5, 8.5f); }
    }

    // ------------------------------------------------------------ garden furniture

    void GardenBed(float x, float z, float w, float l, int i) => Prop(x, z, 0, () =>
    {
        BoxC(0, 0, 0, w, 0.32f, l, Timber, Side.Ring); Flat(-w / 2 + 0.05f, -l / 2 + 0.05f, w / 2 - 0.05f, l / 2 - 0.05f, 0.28f, Bark); uint[] c = { 0x4C6130, 0x6E7F3A, 0x8A5A5E, 0x59703C, 0x9A8440 };
        for (int k = 0; k < 4; k++) { Push(0, 0.26f, (k + 0.5f) * l / 4 - l / 2); Dome(0, 0, 0, w * 0.38f, 1.0f + 0.4f * (k % 2), 5, 2, M(Tex.Leaves, c[(i + k) % c.Length])); Pop(); }
    });
    void Arbour(float x, float z) => Prop(x, z, 0, () =>
    {
        for (int i = 0; i < 4; i++) BoxC((i % 2 * 2 - 1) * 0.95f, 0, (i / 2 * 2 - 1) * 0.35f, 0.11f, 2.3f, 0.11f, White, Side.Ring); for (int k = -1; k <= 1; k += 2) BoxC(0, 2.3f, k * 0.35f, 2.5f, 0.14f, 0.07f, White, Side.All); for (int i = 0; i < 6; i++) BoxC(-1f + i * 0.4f, 2.44f, 0, 0.06f, 0.09f, 1.1f, White, Side.All);
        for (int k = -1; k <= 1; k += 2) { Push(k * 0.95f, 0.4f, 0); Dome(0, 0, 0, 0.4f, 3.2f, 6, 3, Hedging); Pop(); } Push(0, 2.3f, 0); Dome(0, 0, 0, 1.05f, 0.42f, 7, 2, M(Tex.Leaves, 0x5F6E3A)); Pop();
    });
    void Gazebo(float x, float z, float r, uint roof) => Prop(x, z, 0, () =>
    {
        Cyl(0, 0, 0, 0.25f, r, r, 8, M(Tex.Plank, 0x8C7A66)); for (int i = 0; i < 8; i++) { float a = i * MathF.Tau / 8; BoxC(MathF.Sin(a) * r * 0.92f, 0.25f, MathF.Cos(a) * r * 0.92f, 0.11f, 2.25f, 0.11f, White, Side.Ring); } Cyl(0, 0, 2.45f, 2.65f, r * 1.02f, r * 1.02f, 8, White, false); Cyl(0, 0, 2.62f, 3.7f, r * 1.2f, 0.05f, 8, M(Tex.Shingle, roof), false); Cyl(0, 0, 2.6f, 2.62f, r * 0.9f, r * 1.2f, 8, White.Mul(0.6f), false);
        for (int i = 1; i < 8; i++) { if (i == 0) continue; float a = i * MathF.Tau / 8, b = (i + 1) * MathF.Tau / 8; if (i == 7) break; Bar(new(MathF.Sin(a) * r * 0.92f, 1.1f, MathF.Cos(a) * r * 0.92f), new(MathF.Sin(b) * r * 0.92f, 1.1f, MathF.Cos(b) * r * 0.92f), 0.06f, 0.07f, White); }
    });

    /// <summary>Saw-tooth roof: vertical glazing facing the back, slopes falling to the front. n teeth from front to back.</summary>
    void SawRoof(float x0, float x1, float z0, float z1, float y, int n, float h, Mat roof, Mat wall)
    {
        float step = (z1 - z0) / n; for (int i = 0; i < n; i++)
        {
            float b = z0 + i * step, f = b + step; Quad(new(x0, y, f), new(x1, y, f), new(x1, y + h, b), new(x0, y + h, b), roof); Wall(new(x1, y, b), new(x0, y, b), y + h, M(Tex.Plain, 0x6E7476).Facade(Fac.OfficeRibbon, Trim.Grey), 2.4f, 1, true); Tri(new(x1, y, f), new(x1, y, b), new(x1, y + h, b), wall); Tri(new(x0, y, b), new(x0, y, f), new(x0, y + h, b), wall);
            var s = To; To &= Lod.Near; Box(x0 - 0.05f, y + h - 0.05f, b - 0.1f, x1 + 0.05f, y + h + 0.1f, b + 0.15f, DarkSteel, Side.All); To = s;
        }
        Top = MathF.Max(Top, y + h);
    }
}
