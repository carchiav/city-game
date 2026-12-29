using System;
using System.Collections.Generic;
using Godot;

namespace CityGame;

// Detached houses, mansions, farms: rigid buildings on a warped garden.
sealed partial class Lot
{
    struct Vol
    {
        public float X0, X1, Z0, Z1, Pitch; public int Floors; public char Roof; // G gable, H hip, F flat, S none
        public bool RidgeX; public Mat? Wall; public float DoorX, DoorX2; public bool HasDoor, GarageFront, NoFrontWindows, /* no blank places in the side walls */ Sides; public float Fh;
        public Vol(float x0, float x1, float z0, float z1, int floors, char roof, bool ridgeX, float pitch) { this = default; X0 = MathF.Min(x0, x1); X1 = MathF.Max(x0, x1); Z0 = z0; Z1 = z1; Floors = floors; Roof = roof; RidgeX = ridgeX; Pitch = pitch; Fh = 2.85f; DoorX2 = 999; }
        public readonly float Eaves(float y0) => y0 + Floors * Fh;
    }
    struct HouseLook
    {
        public Mat Wall, Trim, Roof, Casing; public Fac Win; public Trim Frame; public bool Shutters, Corners; public uint ShutterCol, DoorCol, GarageCol; public float Y0, Eave;
    }

    /// <summary>Southern California: walls of light stucco under clay tile instead of brick and slate.</summary>
    static bool Dry => BuildingFactory.Style == 1;
    static readonly uint[] Sunny = { 0xD9D2C2, 0xD2C5AC, 0xC9B694, 0xD6CCBA, 0xC4B197, 0xDAD5CA, 0xC6A88A, 0xCFC2A6 };

    HouseLook PickHouseLook(int wealth)
    {
        HouseLook h = default; bool brick = R.Chance(Dry ? 0.03f : wealth == 1 ? 0.2f : 0.35f), render = !brick && R.Chance(Dry ? (wealth == 1 ? 0.6f : 0.74f) : wealth == 1 ? 0.15f : 0.3f);
        h.Wall = brick ? M(Tex.Brick, R.Pick(Bricks), true) : render ? M(Tex.Plaster, R.Pick(Dry ? Sunny : Renders), true) : M(Tex.Siding, R.Pick(Sidings), true);
        if (wealth == 1) h.Wall = h.Wall.Mul(0.8f);
        h.Roof = render && R.Chance(Dry ? 0.72f : 0.6f) ? M(Tex.ClayTile, R.Pick(Clays), true) : wealth == 1 && R.Chance(0.25f) ? M(Tex.SeamRoof, R.Pick<uint>(0x7A7F80, 0x6E4A3C, 0x5C6B66), true) : M(Tex.Shingle, R.Pick(Shingles), true);
        h.Trim = wealth == 1 ? M(Tex.Plain, R.Pick<uint>(0xB9B4A6, 0xC4C0B4, 0x9A958A)) : render || R.Chance(0.75f) ? White : M(Tex.Plain, R.Pick<uint>(0x3B4146, 0xC9BFA8, 0x4A3A2C));
        h.Casing = h.Trim; h.Win = wealth == 3 ? R.Pick(Fac.WinColonial, Fac.WinSash, Fac.WinCasement) : R.Pick(Fac.WinSash, Fac.WinSash, Fac.WinCasement); h.Frame = h.Trim.R < 0x70 ? Trim.DarkGrey : Trim.White;
        h.Shutters = !render && wealth > 1 && R.Chance(0.45f); h.ShutterCol = R.Pick<uint>(0x33424A, 0x3A4B3B, 0x5A2A25, 0x2B2D30); h.DoorCol = R.Pick(DoorCols); h.GarageCol = R.Pick<uint>(0xD6D2C6, 0xCBC5B6, 0x8A857B, 0x6B5038);
        h.Corners = h.Wall.Tex == Tex.Siding; h.Y0 = wealth == 1 ? 0.35f : 0.45f; h.Eave = R.F(0.42f, 0.62f);
        return h;
    }

    static bool Covered(List<Vol> vols, int self, float x, float y, float z, float y0)
    {
        for (int i = 0; i < vols.Count; i++) { if (i == self) continue; var v = vols[i]; if (x > v.X0 - 0.5f && x < v.X1 + 0.5f && z > v.Z0 - 0.1f && z < v.Z1 + 0.1f && y < v.Eaves(y0) + 0.7f) return true; }
        return false;
    }

    /// <summary>Walls with windows, corner boards, plinth and roof for one block of a house.</summary>
    void HouseVol(List<Vol> vols, int self, in HouseLook h)
    {
        var v = vols[self]; var wall = v.Wall ?? h.Wall; float y0 = h.Y0, ye = v.Eaves(y0);
        var fp = Rect(v.X0, v.Z0, v.X1, v.Z1); var lod = To; Faced(v.X0, v.X1, v.Z1, ye);
        for (int side = 0; side < 4; side++)
        {
            Vector3 a = new(fp[side].X, 0, fp[side].Y), b = new(fp[(side + 1) % 4].X, 0, fp[(side + 1) % 4].Y); float len = (b - a).Length(); Stop(a, b, ye);
            bool front = side == 0, back = side == 2; float bayW = front ? 2.9f : back ? 3.3f : 4.2f; int bays = Math.Max(1, (int)MathF.Round(len / bayW)); float bw = len / bays;
            Push(OnWall(a, b));
            // plinth strip, then the wall; the far mesh shows windows through the shader
            To = lod & Lod.Near; Quad(new(-0.03f, 0, 0.03f), new(len + 0.03f, 0, 0.03f), new(len + 0.03f, y0 - 0.02f, 0.03f), new(-0.03f, y0 - 0.02f, 0.03f), wall.Tex == Tex.Brick ? Conc : M(Tex.Concrete, 0x918E86));
            Quad(new(0, 0, 0), new(len, 0, 0), new(len, ye, 0), new(0, ye, 0), wall, 1, 0.72f);
            To = lod & Lod.Far;
            if (To != 0)
            {
                bool plain = front && v.GarageFront && v.Floors == 1; var m = plain ? wall : wall.Facade(Fac.House, h.Frame); m.Bay = bw; m.Floor = v.Fh;
                Quad(new(0, y0, 0), new(len, y0, 0), new(len, ye, 0), new(0, ye, 0), m, new(R.I(8), 0), default, 0, 1, 0.72f);
                FixGrid(Far, bays, v.Floors); Quad(new(0, 0, 0), new(len, 0, 0), new(len, y0, 0), new(0, y0, 0), wall);
            }
            To = lod & Lod.Near;
            if (To != 0)
            {
                if (h.Corners) { Box(0, y0, 0, 0.12f, ye, 0.025f, h.Trim, Side.Front | Side.Right); Box(len - 0.12f, y0, 0, len, ye, 0.025f, h.Trim, Side.Front | Side.Left); }
                if (h.Corners && v.Floors > 1 && front) Box(0.12f, y0 + v.Fh - 0.1f, 0, len - 0.12f, y0 + v.Fh + 0.08f, 0.03f, h.Trim, Side.Front | Side.Top | Side.Bottom);
                for (int f = 0; f < v.Floors; f++)
                    for (int i = 0; i < bays; i++)
                    {
                        float u = (i + 0.5f) * bw, y = y0 + f * v.Fh + 0.85f; var p = a + (b - a) / len * u; var o = (b - a).Cross(Vector3.Up) / len * 0.3f;
                        if (Covered(vols, self, p.X + o.X, y + 0.6f, p.Z + o.Z, y0)) continue;
                        if (f == 0 && front && v.HasDoor && (MathF.Abs(p.X - v.DoorX) < 1.25f || MathF.Abs(p.X - v.DoorX2) < 1.25f)) continue;
                        if (front && v.NoFrontWindows) continue;
                        if (f == 0 && front && v.GarageFront) continue;
                        if (!front && !back && !v.Sides && R.Chance(0.3f)) continue;
                        bool big = f == 0 && (front || back) && bw > 2.7f && R.Chance(0.35f);
                        float w = Math.Clamp(bw * 0.4f, 0.85f, 1.35f); if (back && f == 0 && v.HasDoor && i == bays / 2) { bool wide = bw > 2.7f; Door(u, y0, wide ? 1.7f : 0.95f, 2.1f, h.DoorCol, h.Casing, true, true); BoxC(u, 0, 0.5f, wide ? 2.3f : 1.5f, y0 - 0.02f, 1f, Conc); continue; }
                        if (big) Window(u, y - 0.2f, MathF.Min(bw * 0.68f, 2.1f), 1.6f, Fac.WinPicture, h.Frame, h.Casing); else Window(u, y, w, 1.4f, h.Win, h.Frame, h.Casing, h.Shutters && front && bw > 2.2f, h.ShutterCol);
                    }
            }
            To = lod; Pop();
        }
        if (v.Roof == 'G')
        {
            GableRoof(v.X0, v.X1, v.Z0, v.Z1, ye, v.Pitch, v.RidgeX, h.Roof, h.Trim, wall.Tex == Tex.Brick && R.Chance(0.4f) ? M(Tex.Siding, 0xD2C9B4, true) : wall, h.Eave, 0.35f);
            if (v.RidgeX) Mended(v.X0, v.X1, v.Z0, v.Z1, ye, v.Pitch, false); // attic window in gables facing the street
            float half = (v.X1 - v.X0) / 2; if (!v.RidgeX && half * v.Pitch > 1.7f) { Push((v.X0 + v.X1) / 2, 0, v.Z1); Window(0, ye + 0.35f, 0.8f, MathF.Min(1f, half * v.Pitch * 0.45f), Fac.WinSmall, h.Frame, h.Casing); Pop(); }
        }
        else if (v.Roof == 'H') { HipRoof(v.X0, v.X1, v.Z0, v.Z1, ye, v.Pitch, h.Roof, h.Trim, h.Eave); if (v.X1 - v.X0 > v.Z1 - v.Z0 + 1) Mended(v.X0, v.X1, v.Z0, v.Z1, ye, v.Pitch, true); }
        else if (v.Roof == 'F') FlatRoof(fp, ye, 0.35f, Roofing, wall, h.Trim, 0.2f);
    }

    /// <summary>Set the grid of the quad just added to whole bays and floors.</summary>
    static void FixGrid(MeshBuf b, int bays, int floors)
    {
        int i = b.Verts - 4; float g0 = b.G[i].X; b.G[i] = new(g0, 0); b.G[i + 1] = new(g0 + bays, 0); b.G[i + 2] = new(g0 + bays, floors); b.G[i + 3] = new(g0, floors);
    }

    void GarageFront(in Vol v, in HouseLook h)
    {
        float cx = (v.X0 + v.X1) / 2, w = v.X1 - v.X0; Push(cx, 0, v.Z1); bool dbl = w > 5.4f;
        GarageDoor(0, 0.08f, dbl ? 4.8f : 2.6f, 2.25f, h.GarageCol, h.Trim); Pop();
    }

    void House(bool cottage)
    {
        int wealth = cottage ? 1 : Math.Max(2, (int)S.Wealth); var h = PickHouseLook(wealth);
        float gs = R.Sign(), fs = Math.Clamp(D * 0.24f, 4.6f, 8f), zF = hd - fs, bd = Math.Clamp(D * 0.33f, 7.2f, 10f) + (S.Stage > 4 ? 0.8f : 0), zB = zF - bd, maxW = W - 2.4f; bool wide = W >= 23;
        int floors = cottage ? 1 : S.Stage >= 4 || Var % 2 == 0 ? 2 : 1;
        int t = cottage ? new[] { 4, 3, 6, 4, 3, 6, 6, 3 }[Var % 8] : new[] { 0, 2, 1, 3, 4, 5, 6, 0 }[Var % 8];
        Base(Lawn, 0x8A867C); _snug = true; // the house and its drive; the garden goes to the real edge
        var vols = new List<Vol>(); float doorX = 0, driveX = 0, driveW = 3f, driveZ = zF; bool detachedGarage = false; float porchD = 0, porchX0 = 0, porchX1 = 0; char modern = ' ';
        float S_(float x) => x * gs;
        switch (t)
        {
            case 0: // cross gable with a garage wing
                {
                    float bw = MathF.Min(maxW, wide ? R.F(14, 16) : 13f), gw = bw > 13 ? 6f : 4.6f, wing = R.F(1.8f, 2.6f);
                    vols.Add(new Vol(-bw / 2, bw / 2, zB, zF, floors, 'G', true, 0.62f)); vols.Add(new Vol(S_(bw / 2 - gw), S_(bw / 2), zF - 3, zF + wing, floors, 'G', false, 0.8f) { GarageFront = true });
                    porchX0 = MathF.Min(S_(-bw / 2), S_(bw / 2 - gw)); porchX1 = MathF.Max(S_(-bw / 2), S_(bw / 2 - gw)); porchD = 1.7f; doorX = S_(bw / 2 - gw - 1.5f);
                    driveX = S_(bw / 2 - gw / 2); driveW = gw > 5.4f ? 5f : 3f; driveZ = zF + wing; break;
                }
            case 1: // hip roof with a hipped bay
                {
                    float bw = wide ? 12f : MathF.Min(maxW, 12.6f), gw = wide ? 6f : 4.4f;
                    if (wide) { float o = -S_(3f); vols.Add(new Vol(-bw / 2 + o, bw / 2 + o, zB, zF, floors, 'H', true, 0.52f)); vols.Add(new Vol(o + S_(bw / 2), o + S_(bw / 2 + gw), zF - 7, zF - 0.8f, 1, 'H', false, 0.52f) { GarageFront = true }); driveX = o + S_(bw / 2 + gw / 2); driveW = 5f; driveZ = zF - 0.8f; doorX = o + S_(1.2f); vols.Add(new Vol(o - S_(bw / 2 - 0.0f), o - S_(bw / 2 - 4.6f), zF - 3, zF + 1.3f, floors, 'H', false, 0.6f)); }
                    else { vols.Add(new Vol(-bw / 2, bw / 2, zB, zF, floors, 'H', true, 0.52f)); vols.Add(new Vol(S_(bw / 2 - gw), S_(bw / 2), zF - 3, zF + 1.8f, 1, 'H', false, 0.55f) { GarageFront = true }); driveX = S_(bw / 2 - gw / 2); driveZ = zF + 1.8f; doorX = S_(bw / 2 - gw - 1.6f); }
                    break;
                }
            case 2: // symmetrical two storey
                {
                    float bw = wide ? 12.4f : MathF.Min(11f, W - 5f), o = wide ? -S_(3.2f) : -S_((W - bw) / 2 - 1.1f); floors = 2;
                    vols.Add(new Vol(-bw / 2 + o, bw / 2 + o, zB, zF, 2, 'G', true, 0.58f)); doorX = o; h.Shutters = h.Wall.Tex != Tex.Plaster;
                    if (wide) { vols.Add(new Vol(o + S_(bw / 2), o + S_(bw / 2 + 6f), zF - 7.4f, zF - 1.2f, 1, 'G', true, 0.58f) { GarageFront = true }); driveX = o + S_(bw / 2 + 3f); driveW = 5f; driveZ = zF - 1.2f; }
                    else { detachedGarage = true; driveX = S_(hw - 1.9f); }
                    break;
                }
            case 3: // bungalow: big roof, dormer, full porch
                {
                    float bw = MathF.Min(W - 5.4f, cottage ? 8.6f : 11f), o = -S_((W - bw) / 2 - 0.85f); if (wide) o = -S_(2.4f);
                    vols.Add(new Vol(-bw / 2 + o, bw / 2 + o, zB, zF, 1, 'G', true, 0.68f)); doorX = o + R.F(-1, 1) * bw * 0.18f; porchD = MathF.Min(2.1f, fs - 4f); porchX0 = -bw / 2 + o; porchX1 = bw / 2 + o; detachedGarage = !cottage; driveX = S_(hw - 1.9f);
                    break;
                }
            case 4: // gable to the street
                {
                    float bw = MathF.Min(W - 5.6f, cottage ? 7.4f : 8.8f), o = -S_((W - bw) / 2 - 1.3f); if (wide) o = -S_(3f);
                    vols.Add(new Vol(-bw / 2 + o, bw / 2 + o, zB - 1.4f, zF, cottage ? 1 : 2, 'G', false, cottage ? 0.55f : 0.85f)); doorX = o - S_(bw * 0.24f); porchD = 1.8f; porchX0 = -bw / 2 + o; porchX1 = bw / 2 + o; detachedGarage = !cottage; driveX = S_(hw - 1.9f);
                    break;
                }
            case 5: // modern boxes
                {
                    float bw = MathF.Min(maxW, wide ? 15f : 12.8f), gw = 5.8f; modern = 'M'; h.Wall = M(Tex.Plaster, R.Pick<uint>(0xDCDAD5, 0xCFCBC2, 0xB9B6AF), true); h.Trim = M(Tex.Plain, 0x2F3336); h.Casing = h.Trim; h.Frame = Trim.DarkGrey; h.Win = Fac.WinPicture; h.Shutters = false; h.Corners = false; h.Y0 = 0.25f; h.GarageCol = 0x5B4632;
                    vols.Add(new Vol(S_(-bw / 2), S_(bw / 2 - gw), zB, zF, 1, 'F', true, 0) { Fh = 3.1f }); vols.Add(new Vol(S_(bw / 2 - gw), S_(bw / 2), zB + 0.6f, zF + 1.2f, 2, 'F', true, 0) { Fh = 3.0f, GarageFront = true, Wall = M(Tex.Plank, R.Pick<uint>(0x8B6240, 0x6F5038, 0x9A7450), true) });
                    vols.Add(new Vol(S_(-bw / 2 + 1.4f), S_(bw / 2 - gw), zB + 1, zF - 1.4f, 2, 'F', true, 0) { Fh = 3.05f });
                    driveX = S_(bw / 2 - gw / 2); driveW = 5f; driveZ = zF + 1.2f; doorX = S_(bw / 2 - gw - 1.1f); break;
                }
            default: // ranch
                {
                    float bw = MathF.Min(maxW, wide ? 18f : 13.4f), gw = bw > 14 ? 6f : 4.4f; bool hip = R.Chance(0.5f); if (cottage) { bw = MathF.Min(W - 6.8f, 11.5f); gw = 0; }
                    vols.Add(new Vol(S_(-bw / 2), S_(bw / 2), zB + 0.8f, zF, 1, hip ? 'H' : 'G', true, 0.42f));
                    if (gw > 0) { vols.Add(new Vol(S_(bw / 2 - gw), S_(bw / 2), zF - 3, zF + 1.6f, 1, hip ? 'H' : 'G', false, 0.42f) { GarageFront = true }); driveX = S_(bw / 2 - gw / 2); driveW = gw > 5 ? 5f : 3f; driveZ = zF + 1.6f; }
                    else { driveX = S_(hw - 1.8f); driveZ = zF - 1.2f; } // up to the fence
                    doorX = S_(bw / 2 - MathF.Max(gw, 3) - 1.6f); break;
                }
        }
        var main = vols[0]; main.HasDoor = true; main.DoorX = doorX; vols[0] = main;
        var pivot = new Vector2((main.X0 + main.X1) / 2, (main.Z0 + main.Z1) / 2);
        Rigid(pivot.X, pivot.Y);
        for (int i = 0; i < vols.Count; i++) { HouseVol(vols, i, h); if (vols[i].GarageFront) GarageFront(vols[i], h); }

        // front door, porch or canopy
        var deck = h.Wall.Tex == Tex.Brick ? M(Tex.Brick, 0x7A5145) : R.Chance(0.5f) ? Conc : M(Tex.Plank, 0x8C7A66);
        Push(0, 0, main.Z1);
        Door(doorX, h.Y0, 1.0f, 2.1f, h.DoorCol, h.Trim, true);
        if (porchD > 0) Porch(porchX0 + 0.1f, porchX1 - 0.1f, porchD, h.Y0 - 0.03f, h.Y0 + 2.45f, deck, h.Trim, h.Roof, h.Trim, t >= 3 && R.Chance(0.7f), doorX, false, t == 3 ? 0.24f : 0.16f, t == 3 && !cottage);
        else if (t == 2)
        {
            // classical portico
            Box(doorX - 1.4f, 0, 0, doorX + 1.4f, h.Y0 - 0.02f, 1.5f, Conc, Side.Front | Side.Left | Side.Right | Side.Top); Steps(doorX, 1.5f, 1.8f, h.Y0 - 0.02f, Conc);
            var s = To; To &= Lod.Near; for (int k = -1; k <= 1; k += 2) Cyl(doorX + k * 1.15f, 1.3f, h.Y0, h.Y0 + 2.45f, 0.13f, 0.11f, 10, h.Trim, false); Box(doorX - 1.4f, h.Y0 + 2.45f, 0, doorX + 1.4f, h.Y0 + 2.7f, 1.5f, h.Trim, Side.NoBottom | Side.Bottom); To = s;
            GableRoof(doorX - 1.4f, doorX + 1.4f, -0.2f, 1.5f, h.Y0 + 2.7f, 0.5f, false, h.Roof, h.Trim, h.Trim, 0.12f, 0.1f, false);
        }
        else
        {
            Box(doorX - 0.9f, 0, 0, doorX + 0.9f, h.Y0 - 0.02f, 1.1f, Conc, Side.Front | Side.Left | Side.Right | Side.Top); Steps(doorX, 1.1f, 1.4f, h.Y0 - 0.02f, Conc);
            if (modern == 'M') { var s = To; To &= Lod.Near; Box(doorX - 1.2f, h.Y0 + 2.35f, 0, doorX + 1.2f, h.Y0 + 2.5f, 1.4f, h.Trim, Side.All); To = s; }
            else ShedRoof(doorX - 0.95f, doorX + 0.95f, 0, 1.0f, h.Y0 + 2.35f, h.Y0 + 2.75f, h.Roof, h.Trim, 0.1f);
        }
        Pop();

        // roof extras
        float ye = main.Eaves(h.Y0), half = (main.Z1 - main.Z0) / 2;
        if (t == 3) Dormer(pivot.X, zF - 1.5f, ye + 1.5f * 0.68f + 0.1f, 2.6f, 1.35f, 0.6f, 3.2f, h.Wall, h.Roof, h.Trim, h.Win, h.Frame);
        if (t == 2 && wealth == 3) for (int k = -1; k <= 1; k++) Dormer(pivot.X + k * 3.4f, zF - 1.6f, ye + 1.6f * 0.58f + 0.1f, 1.5f, 1.3f, 0.8f, 3f, h.Wall, h.Roof, h.Trim, h.Win, h.Frame);
        if (main.Roof != 'F' && R.Chance(cottage ? 0.5f : 0.75f))
        {
            uint cb = h.Wall.Tex == Tex.Brick ? 0x8E5140 : R.Pick(Bricks); float top = ye + half * main.Pitch + 0.9f;
            if (main.RidgeX && t != 1) { float cx = R.Chance(0.6f) ? main.X0 - 0.3f : main.X1 + 0.3f; if (gs > 0 == cx > pivot.X && t is 0 or 6) cx = pivot.X * 2 - cx; Chimney(cx, pivot.Y, 0, top, 0.75f, 1.3f, cb); }
            else Chimney(pivot.X + R.F(-1.5f, 1.5f), pivot.Y - 1.4f, ye, top, 0.9f, 0.7f, cb);
        }
        if (main.Roof != 'F') Vent(pivot.X + R.F(-2, 2), ye + half * main.Pitch * 0.45f, pivot.Y - half * 0.5f, 0.8f);
        if (modern == 'M') { AcUnit(pivot.X, main.Eaves(h.Y0) + 3.05f, zB + 2.2f, 1.2f, 0.8f, 1f); }
        if (wealth > 1 && Var % 4 == 1 && main.Roof != 'F' && main.RidgeX) RoofSolar(pivot.X, zF - half * 0.55f, ye + half * 0.45f * main.Pitch + 0.24f, main.Pitch, 4, 2);

        // foundation planting
        Rigid(pivot.X, pivot.Y); foreach (var v in vols) if (!v.GarageFront) PlantBed(v.X0, v.X1, v.Z1, doorX, porchD > 0 && v.Z1 <= zF + 0.01f ? porchD : 0, wealth, driveX, detachedGarage ? driveW + 1.4f : driveW);
        Box2Ground(vols);
        Warped();

        // drive and front path
        var drive = wealth == 1 ? (R.Chance(0.5f) ? Pebbles : M(Tex.Concrete, 0x8F8C84)) : wealth == 3 ? Setts : R.Pick(Tarmac, M(Tex.Concrete, 0xA3A097), Slabs);
        bool drv = !(cottage && Var % 3 == 0);
        if (drv)
        {
            if (detachedGarage)
            {
                float gz = zB - 1.5f; Path(driveX - driveW / 2, driveX + driveW / 2, hd, driveX - driveW / 2, driveX + driveW / 2, MathF.Max(gz, -hd + 7f), new(driveX, gz), drive);
                Rigid(driveX, gz - 2); float gx0 = driveX - 1.7f, gx1 = driveX + 1.7f, g1 = MathF.Max(gz, -hd + 7f); var gv = new List<Vol> { new(gx0, gx1, g1 - 5.6f, g1, 1, 'G', false, 0.6f) { GarageFront = true, Fh = 2.4f } }; var h2 = h; h2.Y0 = 0.1f; h2.Eave = 0.3f; HouseVol(gv, 0, h2); GarageFront(gv[0], h2); Warped();
            }
            else Path(driveX - driveW / 2, driveX + driveW / 2, hd, driveX - driveW / 2, driveX + driveW / 2, driveZ, pivot, drive);
            // a car beside the house stands as far in front of it as the street allows
            bool past = detachedGarage || driveZ < zF - 1; if (past || hd - driveZ > 5f) Park(driveX, past ? MathF.Min(hd - 2.3f, zF + porchD + 2.4f) : MathF.Min(hd - 2.6f, driveZ + 2.8f), 1, detachedGarage ? new(driveX, zB - 1.5f) : pivot, detachedGarage ? MathF.Max(zB - 1.5f, -hd + 7f) : driveZ);
        }
        float pz = main.Z1 + (porchD > 0 ? porchD : t == 2 ? 1.5f : 1.1f) + 0.3f; var walk = wealth == 3 ? Setts : R.Chance(0.5f) ? Slabs : M(Tex.Concrete, 0xA3A097);
        Path(doorX - 0.6f, doorX + 0.6f, hd, doorX - 0.6f, doorX + 0.6f, pz, pivot, walk, 0.085f);
        Yard(wealth, vols, zB - (t == 4 ? 1.4f : 0), doorX, driveX, drv && detachedGarage ? driveX : float.NaN, driveW);
    }

    /// <summary>For lots two plots deep or one wide: a short front yard, a shallow house and a strip of garden behind it. On one plot there is no drive, on three a garage.</summary>
    void SmallHouse()
    {
        int wealth = S.Wealth, t = Var % 4; var h = PickHouseLook(wealth); bool narrow = W < 12, garage = W > 20; float gs = R.Sign(), fs = Math.Clamp(D * 0.22f, 3.4f, 6f), bd = Math.Clamp(D * 0.41f, 6.2f, 8.2f), zF = hd - fs, zB = zF - bd, bw = narrow ? W - 1.7f : garage ? 10.8f : MathF.Min(W - 5.4f, 10.4f), gw = garage ? 4.4f : 0, o = narrow ? 0 : garage ? -gs * gw / 2 : -gs * ((W - bw) / 2 - 1.1f);
        bool flat = t == 3 && wealth > 1; if (flat) { h.Wall = M(Tex.Plaster, R.Pick<uint>(0xDCDAD5, 0xCFCBC2, 0xB9B6AF), true); h.Trim = h.Casing = M(Tex.Plain, 0x2F3336); h.Frame = Trim.DarkGrey; h.Shutters = h.Corners = false; h.Y0 = 0.25f; }
        Base(Lawn, 0x8A867C); _snug = true; var vols = new List<Vol> { new(o - bw / 2, o + bw / 2, zB, zF, narrow && wealth > 1 && Var % 2 == 0 ? 2 : 1, flat ? 'F' : t == 2 && !narrow ? 'H' : 'G', !(narrow || t == 0), narrow ? 0.75f : t == 0 ? 0.5f : 0.58f) { Fh = flat ? 3.1f : 2.8f } };
        if (garage) vols.Add(new Vol(o + gs * bw / 2, o + gs * (bw / 2 + gw), zB + 1.2f, zF - 0.8f, 1, flat ? 'F' : 'G', true, 0.5f) { Fh = 2.6f, GarageFront = true });
        float doorX = o + (narrow ? gs * bw * 0.22f : t == 0 ? -gs * bw * 0.2f : R.F(-0.12f, 0.12f) * bw), driveX = garage ? o + gs * (bw + gw) / 2 : gs * (hw - 1.9f), driveW = narrow ? 0 : 2.8f, driveZ = garage ? zF - 0.8f : zF - 2.2f, porchD = t % 2 == 0 || narrow ? 0 : 1.5f; if (flat) porchD = 0;
        var main = vols[0]; main.HasDoor = true; main.DoorX = doorX; vols[0] = main; var pivot = new Vector2(o, (zF + zB) / 2); Rigid(pivot.X, pivot.Y); for (int i = 0; i < vols.Count; i++) { HouseVol(vols, i, h); if (vols[i].GarageFront) GarageFront(vols[i], h); }
        Push(0, 0, zF); Door(doorX, h.Y0, 0.95f, 2.1f, h.DoorCol, h.Trim, true);
        if (porchD > 0) Porch(main.X0 + 0.1f, main.X1 - 0.1f, porchD, h.Y0 - 0.03f, h.Y0 + 2.4f, R.Chance(0.5f) ? Conc : M(Tex.Plank, 0x8C7A66), h.Trim, h.Roof, h.Trim, R.Chance(0.6f), doorX, false, 0.16f, false);
        else { Box(doorX - 0.8f, 0, 0, doorX + 0.8f, h.Y0 - 0.02f, 1f, Conc, Side.Front | Side.Left | Side.Right | Side.Top); Steps(doorX, 1f, 1.3f, h.Y0 - 0.02f, Conc); if (flat) { var s = To; To &= Lod.Near; Box(doorX - 1.1f, h.Y0 + 2.35f, 0, doorX + 1.1f, h.Y0 + 2.5f, 1.2f, h.Trim, Side.All); To = s; } else ShedRoof(doorX - 0.9f, doorX + 0.9f, 0, 0.95f, h.Y0 + 2.35f, h.Y0 + 2.7f, h.Roof, h.Trim, 0.1f); }
        Pop(); float ye = main.Eaves(h.Y0), half = main.RidgeX || main.Roof == 'H' ? bd / 2 : bw / 2; if (!flat) { if (R.Chance(0.45f)) Chimney(o + R.F(-1, 1) * bw * 0.2f, pivot.Y - 0.8f, ye, ye + half * main.Pitch + 0.8f, 0.8f, 0.6f, R.Pick(Bricks)); Vent(o + R.F(-1.2f, 1.2f), ye + half * main.Pitch * 0.45f, pivot.Y - half * 0.4f, 0.7f); } else AcUnit(o, ye + 0.05f, pivot.Y, 1.1f, 0.8f, 0.9f);
        PlantBed(main.X0, main.X1, zF, doorX, porchD, wealth, narrow ? 1e6f : driveX, driveW); Box2Ground(vols); Warped();
        if (!narrow) { Path(driveX - driveW / 2, driveX + driveW / 2, hd, driveX - driveW / 2, driveX + driveW / 2, driveZ, pivot, wealth == 1 ? Pebbles : R.Pick(Tarmac, M(Tex.Concrete, 0xA3A097), Slabs)); if (!garage || hd - driveZ > 5) Park(driveX, garage ? hd - 2.5f : MathF.Min(hd - 2.5f, zF + 0.6f), 1, pivot, driveZ); }
        Path(doorX - 0.55f, doorX + 0.55f, hd, doorX - 0.55f, doorX + 0.55f, zF + (porchD > 0 ? porchD : 1f) + 0.3f, pivot, wealth == 3 ? Setts : R.Chance(0.5f) ? Slabs : M(Tex.Concrete, 0xA3A097), 0.085f);
        Yard(wealth, vols, zB, doorX, narrow ? doorX : driveX, narrow || garage ? float.NaN : driveX, narrow ? 1 : driveW);
    }

    /// <summary>Darkened strip of ground around the walls so houses do not look pasted on the grass.</summary>
    void Box2Ground(List<Vol> vols)
    {
        var s = Save(); To &= Lod.Near;
        foreach (var v in vols)
        {
            const float g = 0.55f; const float y = 0.072f;
            Quad(new(v.X0 - g, y, v.Z1 + g), new(v.X1 + g, y, v.Z1 + g), new(v.X1, y, v.Z1), new(v.X0, y, v.Z1), Bark, 0.95f, 0.45f); Quad(new(v.X1 + g, y, v.Z0 - g), new(v.X0 - g, y, v.Z0 - g), new(v.X0, y, v.Z0), new(v.X1, y, v.Z0), Bark, 0.95f, 0.45f);
            Quad(new(v.X1 + g, y, v.Z1 + g), new(v.X1 + g, y, v.Z0 - g), new(v.X1, y, v.Z0), new(v.X1, y, v.Z1), Bark, 0.95f, 0.45f); Quad(new(v.X0 - g, y, v.Z0 - g), new(v.X0 - g, y, v.Z1 + g), new(v.X0, y, v.Z1), new(v.X0, y, v.Z0), Bark, 0.95f, 0.45f);
        }
        Load(s);
    }

    /// <summary>Shrubs along a front wall, with gaps at the door and at a drive (or one on either side of the middle).</summary>
    void PlantBed(float x0, float x1, float z, float doorX, float porch, int wealth, float driveX = 1e6f, float driveW = 0, bool both = false)
    {
        z += porch + 0.45f; int n = (int)((x1 - x0) / 1.1f);
        for (int i = 0; i < n; i++)
        {
            float x = x0 + (i + 0.5f) * (x1 - x0) / n; if (MathF.Abs(x - doorX) < 1.3f || MathF.Abs((both ? MathF.Abs(x) : x) - driveX) < driveW / 2 + 1.7f || R.Chance(wealth == 1 ? 0.6f : 0.25f)) continue;
            var s = Save(); Shrub(x, z + R.F(-0.1f, 0.15f), R.F(0.35f, 0.6f), R.F(0.45f, 0.95f), R.Pick<uint>(0x4C6130, 0x3F5530, 0x5A6E34, 0x6B7340, 0x7A4F4A, 0x4C6130)); Load(s);
        }
    }

    void RoofSolar(float cx, float z, float y, float pitch, int cols, int rows)
    {
        var s = To; To &= Lod.Near; float a = MathF.Atan(pitch), c = MathF.Cos(a), sn = MathF.Sin(a);
        for (int i = 0; i < cols; i++) for (int j = 0; j < rows; j++)
            {
                float x0 = cx + (i - cols / 2f) * 1.05f, l0 = (j - rows / 2f) * 1.7f, l1 = l0 + 1.65f; Vector3 P(float x, float l) => new(x, y + l * sn + 0.08f, z - l * c);
                Decal(P(x0, l0), P(x0 + 1f, l0), P(x0 + 1f, l1), P(x0, l1), M(Tex.Solar, 0x4E5569));
            }
        To = s;
    }

    /// <summary>Front hedges or fences, back garden, trees. gz/driveSide: keep a side drive clear.</summary>
    void Yard(int wealth, List<Vol> vols, float zBack, float doorX, float driveX, float sideDrive, float driveW)
    {
        _snug = false; float e = 0.25f, zMid = vols[0].Z1 - 1.5f; bool clearL = !float.IsNaN(sideDrive) && sideDrive < 0, clearR = !float.IsNaN(sideDrive) && sideDrive > 0; int kind = wealth == 3 ? 2 : wealth == 1 ? (R.Chance(0.5f) ? 0 : 1) : R.Pick(0, 0, 2, 3);
        uint fc = R.Pick<uint>(0x8A6B4A, 0x9A8264, 0x6E5A48, 0xB8B2A4);
        void Run(float ax, float az, float bx, float bz, float h)
        {
            if (kind == 2) Hedge(ax, az, bx, bz, 0.7f, h, R.Pick<uint>(0x47592C, 0x3F5530)); else if (kind == 1) FenceSteel(ax, az, bx, bz, 1.2f, 0x8A9092, 0.9f); else FenceWood(ax, az, bx, bz, h, fc);
        }
        float hh = kind == 2 ? 1.6f : 1.75f, i2 = kind == 2 ? 0.4f : e;
        Run(-hw + i2, zMid, -hw + i2, -hd + i2, hh); Run(-hw + i2, -hd + i2, hw - i2, -hd + i2, hh); Run(hw - i2, -hd + i2, hw - i2, zMid, hh);
        if (kind != 1)
        {
            float l = vols[0].X0, r = vols[0].X1; foreach (var v in vols) { l = MathF.Min(l, v.X0); r = MathF.Max(r, v.X1); }
            if (!clearL && l > -hw + 1) Run(-hw + i2, zMid, l, zMid, hh); if (!clearR && r < hw - 1) Run(r, zMid, hw - i2, zMid, hh);
        }
        // street edge
        int f = wealth == 1 ? R.Pick(0, 0, 1, 4) : R.Pick(0, 1, 2, 3, 0); float gapA = doorX - 0.8f, gapB = doorX + 0.8f, dA = driveX - driveW / 2 - 0.6f, dB = driveX + driveW / 2 + 0.6f;
        void Edge(float a, float b) { if (b - a < 0.8f) return; float z = hd - 0.45f; if (f == 1) FencePicket(a, z, b, z); else if (f == 2) Hedge(a, z, b, z, 0.6f, 0.9f); else if (f == 3) GardenWall(a, z, b, z, 0.6f, M(Tex.Brick, 0x8E5140), Conc); else if (f == 4) FenceSteel(a, z, b, z, 1.0f, 0x8A9092, 0.9f); }
        if (f > 0)
        {
            float lo1 = MathF.Min(gapA, dA), hi1 = gapA < dA ? gapB : dB, lo2 = MathF.Max(gapA, dA), hi2 = gapA < dA ? dB : gapB;
            Edge(-hw + 0.3f, lo1); if (lo2 > hi1) Edge(hi1, lo2); Edge(MathF.Max(hi1, hi2), hw - 0.3f);
        }
        // back garden
        float yardD = zBack + hd;
        if (yardD > 5)
        {
            var pave = wealth == 1 ? M(Tex.Concrete, 0x8F8C84) : R.Pick(Slabs, M(Tex.Plank, 0x8C7258)); float px = vols[0].X0 + 1f, pw = MathF.Min(6f, vols[0].X1 - vols[0].X0 - 2);
            Rigid((vols[0].X0 + vols[0].X1) / 2, (vols[0].Z0 + vols[0].Z1) / 2); Pave(px, zBack - 3.2f, px + pw, zBack, pave, 0.09f); Hang(Haunt.Patio, px, zBack - 3.2f, px + pw, zBack - 0.1f, 0.09f, 0, true); Warped();
            if (wealth > 1) TableSet(px + pw * 0.5f, zBack - 1.7f, R.Chance(0.6f), R.Pick(AwningCols));
            float bx = clearR ? -hw + 2.4f : hw - 2.4f;
            if (wealth > 1 && yardD > 9 && W > 20 && Var % 2 == 0) Pool(-S1(bx) * hw * 0.3f, -hd + yardD * 0.36f, 7f, 3.6f);
            else if (R.Chance(0.35f)) VegPatch(-S1(bx) * hw * 0.45f, -hd + 2.6f);
            if (R.Chance(wealth == 1 ? 0.8f : 0.5f) && !(clearL || clearR)) Shed(bx, -hd + 2.2f, bx > 0 ? -90 : 90, 2.2f, 2.6f, R.Pick<uint>(0x7A6248, 0x5F6F5A, 0x8E4B3D, 0x6B7883));
        }
        float bs = driveX < 0 ? 1 : -1; Bin(bs * (hw - 0.8f), zMid + 0.9f); Bin(bs * (hw - 1.5f), zMid + 0.9f, 0x2F4A66); // away from the drive
        if (R.Chance(0.6f)) Mailbox(doorX + 1.2f, hd - 0.7f);
        // trees: one or two in front, more behind
        float fx = MathF.Abs(driveX - doorX) > 1 ? -MathF.Sign(driveX) * hw * R.F(0.45f, 0.7f) : hw * 0.6f; if (R.Chance(0.75f) && hd - vols[0].Z1 > 4.2f) Tree(fx, hd - R.F(2f, 3f), 5.5f, wealth == 3 ? 10f : 8.5f);
        int nb = Math.Max(1, (int)(W * MathF.Max(0, yardD - 3) / 95f)); for (int i = 0; i < nb; i++) Tree(R.F(-hw + 1.6f, hw - 1.6f), -hd + R.F(1.4f, MathF.Max(1.8f, yardD - 5f)), 5f, wealth == 3 ? 12f : 9.5f);
    }
    static float S1(float v) => v < 0 ? -1 : 1;

    void Pool(float x, float z, float w, float d) => Prop(x, z, 0, () =>
    {
        Flat(-w / 2 - 1.3f, -d / 2 - 1.3f, w / 2 + 1.3f, d / 2 + 1.3f, 0.03f, Slabs); Band(Rect(-w / 2, -d / 2, w / 2, d / 2), 0.02f, 0.1f, 0.3f, M(Tex.Ashlar, 0xBDB6A6), 0, false); Flat(-w / 2, -d / 2, w / 2, d / 2, 0.06f, PoolWater);
        for (int i = 0; i < 2; i++) { Push(-w / 2 + 1.2f + i * 1.4f, 0, -d / 2 - 0.8f, 0); BoxC(0, 0.25f, 0, 0.62f, 0.08f, 1.3f, White, Side.All); Quad(new(-0.31f, 0.33f, -0.35f), new(0.31f, 0.33f, -0.35f), new(0.31f, 0.75f, -0.75f), new(-0.31f, 0.75f, -0.75f), White); Quad(new(0.31f, 0.33f, -0.35f), new(-0.31f, 0.33f, -0.35f), new(-0.31f, 0.75f, -0.75f), new(0.31f, 0.75f, -0.75f), White); Pop(); }
    });
    void VegPatch(float x, float z) => Prop(x, z, 0, () => { for (int i = 0; i < 2; i++) { Push(i * 1.7f - 0.85f, 0, 0); BoxC(0, 0, 0, 1.3f, 0.3f, 2.8f, Timber, Side.Ring); Flat(-0.6f, -1.35f, 0.6f, 1.35f, 0.27f, M(Tex.Crops, 0x55603A)); Pop(); } });

    // ------------------------------------------------------------ mansion

    void Mansion()
    {
        var h = PickHouseLook(3); int v = Var % 4; bool stone = v == 1; h.Wall = v switch { 0 when Dry => M(Tex.Plaster, R.Pick(Sunny), true), 0 => M(Tex.Brick, R.Pick<uint>(0x8E5140, 0x9A6049, 0xCFC8BB), true), 1 => M(Tex.Stone, 0xA89F8C, true), 2 => M(Tex.Plaster, R.Pick<uint>(0xDCD6C8, 0xD8C9A8, 0xD9D6CE), true), _ => M(Tex.Plaster, 0xD9D6CE, true) };
        h.Roof = v == 2 || Dry && v != 3 ? M(Tex.ClayTile, R.Pick(Clays), true) : M(Tex.Shingle, R.Pick<uint>(0x3F4448, 0x4C4B4B, 0x4A5350), true); h.Trim = White; h.Casing = White; h.Frame = Trim.White; h.Win = Fac.WinColonial; h.Corners = false; h.Shutters = v == 0; h.Y0 = 0.7f; h.Eave = 0.6f; h.DoorCol = R.Pick<uint>(0x2B2D30, 0x4B3323, 0x26364F);
        float bw = MathF.Min(W - 7f, 15f + S.Stage * 1.2f), bd = Math.Clamp(D * 0.28f, 9f, 13f), fs = Math.Clamp(D * 0.36f, 9f, 18f), zF = hd - fs, zB = zF - bd; float gs = R.Sign(); bool wings = W >= 31;
        Base(Lawn, 0x8A867C); _snug = true; var vols = new List<Vol>(); float mw = wings ? bw * 0.52f : bw;
        vols.Add(new Vol(-mw / 2, mw / 2, zB, zF, 2, v == 0 ? 'G' : 'H', true, 0.72f) { Fh = 3.3f, HasDoor = true, DoorX = 0 });
        if (wings) { vols.Add(new Vol(-bw / 2, -mw / 2 + 0.01f, zB - 0.5f, zF + 1.6f, 2, v == 0 ? 'G' : 'H', false, 0.72f) { Fh = 3.3f }); vols.Add(new Vol(mw / 2 - 0.01f, bw / 2, zB - 0.5f, zF + 1.6f, 2, v == 0 ? 'G' : 'H', false, 0.72f) { Fh = 3.3f }); }
        float gx = gs * (bw / 2 + 3.6f); bool side = W / 2 - bw / 2 > 7.2f; if (side) vols.Add(new Vol(gs * bw / 2, gs * (bw / 2 + 6.6f), zB + 0.5f, zF - 2f, 1, v == 0 ? 'G' : 'H', true, 0.6f) { Fh = 3f, GarageFront = true });
        float pz = (zF + zB) / 2; Rigid(0, pz);
        for (int i = 0; i < vols.Count; i++) { HouseVol(vols, i, h); if (vols[i].GarageFront) GarageFront(vols[i], h); }
        float ye = vols[0].Eaves(h.Y0);
        Push(0, 0, zF);
        // two storey portico
        float pw = MathF.Min(mw * 0.62f, 7.5f), pd = 2.6f; Box(-pw / 2 - 0.3f, 0, 0, pw / 2 + 0.3f, h.Y0, pd + 0.3f, M(Tex.Ashlar, 0xBDB6A6), Side.Front | Side.Left | Side.Right | Side.Top); Steps(0, pd + 0.3f, pw * 0.7f, h.Y0, M(Tex.Ashlar, 0xBDB6A6), 0.34f);
        for (int i = 0; i < 4; i++) { float x = -pw / 2 + 0.3f + i * (pw - 0.6f) / 3; Cyl(x, pd - 0.2f, h.Y0, ye - 0.6f, 0.27f, 0.22f, 12, White, false); var s = To; To &= Lod.Near; BoxC(x, h.Y0, pd - 0.2f, 0.7f, 0.2f, 0.7f, White); BoxC(x, ye - 0.75f, pd - 0.2f, 0.62f, 0.16f, 0.62f, White, Side.All); To = s; }
        Box(-pw / 2 - 0.1f, ye - 0.6f, 0, pw / 2 + 0.1f, ye + 0.1f, pd + 0.1f, White, Side.NoBottom | Side.Bottom); GableRoof(-pw / 2 - 0.1f, pw / 2 + 0.1f, -2f, pd + 0.1f, ye + 0.1f, 0.42f, false, h.Roof, White, White, 0.2f, 0.2f, false);
        Door(0, h.Y0, 1.7f, 2.6f, h.DoorCol, White); Window(0, h.Y0 + 4.0f, 1.8f, 1.7f, Fac.WinColonial, Trim.White, White); Pop();
        Chimney(-mw / 2 + 1.2f, pz, ye, ye + bd / 2 * 0.72f + 1.4f, 1.2f, 0.8f, 0x8E5140); Chimney(mw / 2 - 1.2f, pz, ye, ye + bd / 2 * 0.72f + 1.4f, 1.2f, 0.8f, 0x8E5140);
        for (int k = -1; k <= 1; k += 2) Dormer(k * mw * 0.36f, zF - 1.7f, ye + 1.7f * 0.72f + 0.1f, 1.6f, 1.4f, 0.8f, 3f, h.Wall.Tex == Tex.Plaster ? h.Wall : White, h.Roof, White, Fac.WinSash, Trim.White);
        Box2Ground(vols); PlantBed(-bw / 2, bw / 2, wings ? zF + 1.6f : zF, 0, 0, 3); Warped();

        // sweep of gravel with a fountain, gate piers, clipped hedges
        var grav = Pebbles; float cz = (hd + zF + pd) / 2 + 0.5f, rad = MathF.Min(5.8f, (hd - zF - pd) / 2 - 0.6f); Path(-2.1f, 2.1f, hd, -2.1f, 2.1f, zF + pd + 1.8f, new(0, pz), grav, 0.074f); Rigid(0, cz);
        bool round = rad > 4.6f; float lap = rad * 0.655f; if (rad > 2.6f) Disc(0, cz, 0.078f, rad, 28, grav); if (round) { Disc(0, cz, 0.09f, rad * 0.4f, 16, Lawn); Prop(0, cz, 0, () => { Fountain(rad * 0.3f); }); } // room to drive round a fountain, or just a forecourt
        if (side) { float dx = gs * (bw / 2 + 3.3f), pa = MathF.Min(dx - gs * 3.6f, dx + gs * 2.5f), pb = MathF.Max(dx - gs * 3.6f, dx + gs * 2.5f); Path(gs > 0 ? pa - 1.6f : pa, gs < 0 ? pb + 1.6f : pb, cz + 1.6f, pa, pb, zF - 2f, new(0, pz), grav, 0.074f); Rigid(0, cz); Pave(MathF.Min(0, dx + gs * 2.5f), cz - 1.6f, MathF.Max(0, dx + gs * 2.5f), cz + 1.6f, grav, 0.072f); if (rad > 2.6f) { float gc = dx - gs * 1.1f; Round(gs, (gs * (rad + 1f), cz), (gc, cz), (gc, zF + 1.5f)); Ways[^1].Pivots[^1] = new(0, pz); Rigid(0, pz); Put(new(new(gc, 0.08f, zF + 1), Vector3.Forward)); Rigid(0, cz); } }
        if (rad > 2.6f) { float at = -gs * (round ? lap : rad * 0.7f), zc = round ? cz : cz - 0.9f; if (!round) Pave(at - 1.3f, zc - 2.4f, at + 1.3f, zc + 2.4f, grav, 0.077f); Put(new(new(at, 0.08f, zc), Vector3.Back)); Round(-gs, (at, cz)); }
        void Round(float s, params (float x, float z)[] on) { var p = new List<(float x, float z)> { (0, hd) }; if (!round) p.Add((0, cz)); else for (int i = 0; i < 5; i++) { float a = i * 0.36f; p.Add((s * MathF.Sin(a) * lap, cz + MathF.Cos(a) * lap)); } p.AddRange(on); Route(p.ToArray()); } // in and round the fountain on one side
        for (int k = -1; k <= 1; k += 2) if (side && k * gs > 0) Hedge(k * (rad + 1.4f), cz + 2f, k * (rad + 1.4f), hd - 2f, 0.7f, 0.8f); else Hedge(k * (rad + 1.4f), zF + pd + 1f, k * (rad + 1.4f), hd - 2f, 0.7f, 0.8f); // the hedge lets the way to the garage through
        Warped(); var wallM = stone ? h.Wall : M(Tex.Brick, 0x8E5140);
        for (int k = -1; k <= 1; k += 2) { Prop(k * 3f, hd - 0.5f, 0, () => { Stop(-0.3f, -0.3f, 0.3f, 0.3f); BoxC(0, 0, 0, 0.75f, 2.1f, 0.75f, wallM); BoxC(0, 2.1f, 0, 0.95f, 0.18f, 0.95f, Conc, Side.All); Dome(0, 2.28f, 0, 0.3f, 1, 8, 3, LampGlow, -0.5f); }); GardenWall(k > 0 ? 3.4f : -hw + 0.2f, hd - 0.5f, k > 0 ? hw - 0.2f : -3.4f, hd - 0.5f, 0.75f, wallM, Conc); FenceSteel(k > 0 ? 3.4f : -hw + 0.2f, hd - 0.5f, k > 0 ? hw - 0.2f : -3.4f, hd - 0.5f, 1.8f, 0x25282A, 0.3f); }
        _snug = false; Hedge(-hw + 0.5f, hd - 1.2f, -hw + 0.5f, -hd + 0.5f, 0.9f, 2.2f); Hedge(-hw + 0.5f, -hd + 0.5f, hw - 0.5f, -hd + 0.5f, 0.9f, 2.2f); Hedge(hw - 0.5f, -hd + 0.5f, hw - 0.5f, hd - 1.2f, 0.9f, 2.2f);
        for (int k = -1; k <= 1; k += 2)
        {
            bool way = side && k * gs > 0; Shrub(k * 4.5f, hd - 1.1f, 0.5f, 1.2f);
            for (int i = 0; i < 3; i++) Tree(k * R.F(MathF.Min(hw - 2, rad + 3f), hw - 1.6f), R.F(way ? MathF.Min(cz + 2.8f, hd - 1.8f) : zF, hd - (way ? 1.6f : 2.5f)), 8, 14);
        }
        // back terrace, pool, lawn
        float yd = zB + hd; if (yd > 6)
        {
            _snug = true; Rigid(0, pz); Pave(-mw / 2, zB - 4f, mw / 2, zB, M(Tex.Ashlar, 0xB4AD9D), 0.09f); Hang(Haunt.Patio, -mw / 2, zB - 4f, mw / 2, zB - 0.1f, 0.09f, 0, true); Warped(); TableSet(-2.4f, zB - 2.2f, true, 0xC9BFA8); TableSet(2.4f, zB - 2.2f, true, 0xC9BFA8); _snug = false;
            if (yd > 11) Pool(0, -hd + (yd - 4) * 0.45f, MathF.Min(12f, W * 0.4f), 4.6f); for (int i = 0; i < 6; i++) Tree(R.Sign() * R.F(hw * 0.55f, hw - 1.6f), R.F(-hd + 1.6f, zB - 2), 8, 15);
        }
        _snug = true; for (int i = 0; i < 4; i++) LampPost((i % 2 * 2 - 1) * 4.6f, i < 2 ? zF + pd + 0.7f : hd - 1.5f, 2.6f);
    }

    /// <summary>Two-tier fountain centred on the current frame.</summary>
    void Fountain(float r)
    {
        var st = M(Tex.Ashlar, 0xA9A294); Cyl(0, 0, 0, 0.55f, r, r, 20, st, false); Ring(0, 0, 0.55f, r - 0.28f, r, 20, st); Lathe(0, 0, stackalloc Vector2[] { new(0.4f, r - 0.28f), new(0.55f, r - 0.28f) }, 20, st, true); Disc(0, 0, 0.42f, r - 0.27f, 20, Pond);
        Cyl(0, 0, 0.3f, 1.3f, r * 0.14f, r * 0.1f, 8, st, false); Cyl(0, 0, 1.25f, 1.5f, r * 0.12f, r * 0.42f, 14, st, false); Disc(0, 0, 1.49f, r * 0.4f, 14, Pond); Cyl(0, 0, 1.45f, 2.1f, r * 0.07f, r * 0.05f, 6, st, false); Cyl(0, 0, 2.05f, 2.2f, r * 0.05f, r * 0.18f, 10, st, true, Pond);
    }

    // ------------------------------------------------------------ farm

    void Farm()
    {
        Base(M(Tex.Grass, 0x4F5E2E).As(Kind.Lawn), 0x6E5D47); int v = Var;
        // yard along the road, fields behind
        float yard = MathF.Min(26f, D * 0.5f), zy = hd - yard; var dirt = M(Tex.Soil, 0x7A6247);
        Pave(-hw + 1, zy, hw - 1, hd - 6, dirt, 0.07f); Pave(-3.5f, hd - 6, 0.5f, hd, dirt, 0.07f);
        float fz0 = -hd + 1, fz1 = zy - 1.5f; int fields = Math.Max(1, (int)(W / 28)); uint[] crops = { 0x5F6E3A, 0x8C7A3E, 0x4C6231, 0x9A8648 };
        for (int i = 0; i < fields && fz1 - fz0 > 4; i++) { float a = Mathf.Lerp(-hw + 1, hw - 1, (float)i / fields), b = Mathf.Lerp(-hw + 1, hw - 1, (i + 1f) / fields) - 1.4f; bool hedgeRow = R.Chance(0.5f); CropField(a, fz0, b, fz1, crops[(i + v) % crops.Length], (i + v) % 3 != 1); if (hedgeRow && i > 0) Hedge(a - 0.7f, fz1, a - 0.7f, fz0, 0.9f, 1.3f); }
        // barn
        float bw = Math.Clamp(W * 0.3f, 9f, 14f), bl = Math.Clamp(yard * 0.62f, 10f, 17f), bx = hw - bw / 2 - 3f, bz = zy + bl / 2 + 1f; Rigid(bx, bz); Barn(bx, bz, bw, bl, R.Pick<uint>(0x7E2F26, 0x7E2F26, 0x8A8378, 0x5E3A2C));
        // silos
        int ns = 1 + S.Stage / 3; for (int i = 0; i < ns; i++) { float sx = bx - bw / 2 - 2.4f - i * 4.2f, sz = zy + 3.2f; if (sx < -hw + 12) break; Silo(sx, sz, 1.8f, 8.5f + S.Stage * 0.6f, i % 2 == 0 ? Galv : M(Tex.Concrete, 0xA6A39B)); }
        // farmhouse
        var h = PickHouseLook(S.Wealth == 3 ? 2 : 1); h.Wall = M(Tex.Siding, 0xD0CCC0, true); h.Corners = true; float hx = -hw + 7f, hz = hd - 11f; Rigid(hx, hz); var vols = new List<Vol> { new(hx - 4.6f, hx + 4.6f, hz - 3.8f, hz + 3.8f, 2, 'G', true, 0.75f) { HasDoor = true, DoorX = hx } };
        HouseVol(vols, 0, h); Push(0, 0, hz + 3.8f); Door(hx, h.Y0, 1f, 2.1f, h.DoorCol, h.Trim); Porch(hx - 4.4f, hx + 4.4f, 1.9f, h.Y0 - 0.03f, h.Y0 + 2.4f, M(Tex.Plank, 0x8C7A66), h.Trim, h.Roof, h.Trim, true, hx); Pop(); Chimney(hx + 3f, hz, vols[0].Eaves(h.Y0), vols[0].Eaves(h.Y0) + 3.9f, 0.8f, 0.7f, 0x7A4A3C); Warped();
        // machinery shed, bales, trough, fence
        if (W > 36) { float mx = 0.5f, mz = zy + 4.5f; Rigid(mx, mz); OpenShed(mx - 4.5f, mz - 3.2f, mx + 4.5f, mz + 3.2f); Warped(); }
        for (int i = 0; i < 5; i++) { float x = bx - bw / 2 - 2f - i % 3 * 1.6f, z = hd - 8.5f - i / 3 * 1.5f; Prop(x, z, 90, () => { Tube(new(0, 0.7f, -0.6f), new(0, 0.7f, 0.6f), 0.7f, 10, M(Tex.Crops, 0xA48B52)); Push(0, 0.7f, 0.6f); Rnd2(0.7f, M(Tex.Crops, 0xB79C60)); Pop(); Push(0, 0.7f, -0.6f, 180); Rnd2(0.7f, M(Tex.Crops, 0xB79C60)); Pop(); }); }
        FenceRail(-hw + 0.4f, hd - 0.5f, -4f, hd - 0.5f); FenceRail(1f, hd - 0.5f, hw - 0.4f, hd - 0.5f); FenceRail(-hw + 0.4f, zy - 0.8f, hw - 0.4f, zy - 0.8f);
        for (int i = 0; i < 4; i++) Tree(-hw + R.F(1.5f, 12), R.F(zy, hd - 17), 7, 12); Tree(-hw + 2f, hd - 3f, 8, 12);
    }
    /// <summary>Vertical disc facing +z.</summary>
    void Rnd2(float r, Mat m) { Span<Vector3> p = stackalloc Vector3[10]; for (int i = 0; i < 10; i++) { float a = MathF.Tau * i / 10; p[i] = new(MathF.Cos(a) * r, MathF.Sin(a) * r, 0); } Poly(p, m); }

    void CropField(float x0, float z0, float x1, float z1, uint col, bool tall)
    {
        Flat(x0, z0, x1, z1, 0.08f, M(Tex.Crops, col)); if (!tall) return;
        // rows of plants with some height, seen from low cameras
        var s = Save(); To &= Lod.Near; _prop = true; var m = M(Tex.Crops, col); int n = Math.Min(26, (int)((x1 - x0) / 1.5f));
        for (int i = 0; i < n; i++) { float x = Mathf.Lerp(x0, x1, (i + 0.5f) / n); const float h = 0.75f, w = 0.42f; Quad(new(x - w, 0.06f, z0), new(x - w, 0.06f, z1), new(x, h, z1), new(x, h, z0), m, 0.5f, 1); Quad(new(x + w, 0.06f, z1), new(x + w, 0.06f, z0), new(x, h, z0), new(x, h, z1), m, 0.5f, 1); Tri(new(x - w, 0.06f, z1), new(x + w, 0.06f, z1), new(x, h, z1), m); Tri(new(x + w, 0.06f, z0), new(x - w, 0.06f, z0), new(x, h, z0), m); }
        Load(s);
    }
    void FenceRail(float ax, float az, float bx, float bz)
    {
        var s = Save(); To &= Lod.Near; _prop = true; float len = MathF.Sqrt((bx - ax) * (bx - ax) + (bz - az) * (bz - az)); if (len < 1) { Load(s); return; }
        Push(OnWall(new(ax, 0, az), new(bx, 0, bz))); for (int i = 0; i < 3; i++) Box(0, 0.35f + i * 0.36f, -0.02f, len, 0.47f + i * 0.36f, 0.02f, Timber, Side.Front | Side.Back | Side.Top); int n = Math.Max(1, (int)(len / 2.8f)); for (int i = 0; i <= n; i++) BoxC(len * i / n, 0, 0, 0.13f, 1.35f, 0.13f, Timber); Pop(); Load(s);
    }
    /// <summary>Gambrel-roofed barn with big doors, ridge along z.</summary>
    void Barn(float cx, float cz, float w, float l, uint col)
    {
        var wall = M(Tex.Plank, col, true); var roof = M(Tex.SeamRoof, 0x74797A, true); float he = 4.2f, r = w / 2, k = r * 0.62f, y1 = he + (r - k) * 1.5f, y2 = y1 + k * 0.5f; Push(cx, 0, cz);
        Box(-r, 0, -l / 2, r, he, l / 2, wall, Side.Ring);
        float z = l / 2, e = 0.35f; Span<Vector3> p = stackalloc Vector3[] { new(-r, he, z), new(r, he, z), new(k, y1, z), new(0, y2, z), new(-k, y1, z) };
        for (int s = 0; s < 2; s++)
        {
            Push(0, 0, 0, s * 180); Poly(p, wall);
            Quad(new(r + 0.3f, he - 0.45f, z + e), new(r + 0.3f, he - 0.45f, -z - e), new(k, y1 + 0.12f, -z - e), new(k, y1 + 0.12f, z + e), roof); Quad(new(k, y1 + 0.12f, z + e), new(k, y1 + 0.12f, -z - e), new(0, y2 + 0.12f, -z - e), new(0, y2 + 0.12f, z + e), roof);
            var lod = To; To &= Lod.Near; Bar(new(r + 0.28f, he - 0.5f, z + e), new(k, y1 + 0.02f, z + e), 0.08f, 0.22f, White); Bar(new(k, y1 + 0.02f, z + e), new(0, y2 + 0.02f, z + e), 0.08f, 0.22f, White); Bar(new(-r - 0.28f, he - 0.5f, z + e), new(-k, y1 + 0.02f, z + e), 0.08f, 0.22f, White); Bar(new(-k, y1 + 0.02f, z + e), new(0, y2 + 0.02f, z + e), 0.08f, 0.22f, White);
            Push(0, 0, z); Box(-1.9f, 0.05f, 0, 1.9f, 3.3f, 0.08f, wall.Mul(0.85f), Side.Front | Side.Left | Side.Right | Side.Top);
            foreach (float q in new[] { -1.9f, -0.05f, 0.05f, 1.9f }) BoxC(q, 0.05f, 0.09f, 0.14f, 3.25f, 0.06f, White, Side.Front | Side.Left | Side.Right); Box(-1.95f, 3.2f, 0.06f, 1.95f, 3.36f, 0.12f, White, Side.Front | Side.Top | Side.Bottom); Bar(new(-1.85f, 0.15f, 0.1f), new(-0.1f, 3.2f, 0.1f), 0.05f, 0.14f, White); Bar(new(1.85f, 0.15f, 0.1f), new(0.1f, 3.2f, 0.1f), 0.05f, 0.14f, White);
            Window(0, he + 0.5f, 1.2f, 1.2f, Fac.WinCasement, Trim.White, White); Pop(); To = lod; Pop();
        }
        var t = To; To &= Lod.Near; for (int s = 0; s < 2; s++) { Push(0, 0, 0, s * 180); for (int i = 0; i < 3; i++) { Push(OnWall(new(r, 0, l / 2), new(r, 0, -l / 2))); Window(l * (i + 1) / 4, 1.5f, 0.9f, 0.9f, Fac.WinCasement, Trim.White, White); Pop(); } Pop(); }
        for (int i = 0; i < 2; i++) { float q = (i - 0.5f) * l * 0.5f; BoxC(0, y2, q, 0.8f, 0.8f, 0.8f, White, Side.Ring); Cyl(0, q, y2 + 0.8f, y2 + 1.3f, 0.65f, 0.02f, 4, roof, false, null, MathF.PI / 4); }
        To = t; Top = MathF.Max(Top, y2 + 0.8f); Pop();
    }
    void Silo(float x, float z, float r, float h, Mat m)
    {
        var s = Save(); Rigid(x, z); Cyl(x, z, 0, h, r, r, 16, m, false); Dome(x, h, z, r, 0.55f, 16, 3, M(Tex.SeamRoof, 0xA5A9AA)); To &= Lod.Near; for (int i = 1; i < 5; i++) Cyl(x, z, h * i / 5 - 0.05f, h * i / 5 + 0.05f, r + 0.03f, r + 0.03f, 16, DarkSteel, false);
        Box(x - 0.25f, 0, z + r, x + 0.25f, h, z + r + 0.12f, DarkSteel, Side.Front | Side.Left | Side.Right); Tube(new(x + r * 0.6f, 0.4f, z + r), new(x, h + r * 0.6f, z), 0.12f, 6, Steel); Load(s); Top = MathF.Max(Top, h + r * 0.55f);
    }
    void OpenShed(float x0, float z0, float x1, float z1, bool farm = true)
    {
        ShedRoof(x0 - 0.3f, x1 + 0.3f, z0 - 0.3f, z1 + 0.5f, 3.9f, 3.0f, M(Tex.MetalRib, 0x8B5140, true), DarkSteel); var m = M(Tex.MetalRib, 0x8E9496, true); Box(x0, 0, z0, x1, 3.0f, z0 + 0.1f, m, Side.Front | Side.Back); Box(x0, 0, z0, x0 + 0.1f, 3.2f, z1, m, Side.Left | Side.Right); Box(x1 - 0.1f, 0, z0, x1, 3.2f, z1, m, Side.Left | Side.Right);
        var s = To; To &= Lod.Near; for (int i = 0; i < 4; i++) BoxC(Mathf.Lerp(x0 + 0.1f, x1 - 0.1f, i / 3f), 0, z1, 0.18f, 3.85f, 0.18f, DarkSteel, Side.Ring);
        // a tractor-like hulk, hay and crates inside; racks of stock when it is not a farm
        float cx = (x0 + x1) / 2; if (!farm) { for (int k = 0; k < 3; k++) { for (int i = 0; i < 3; i++) { BoxC(cx + (i - 1) * 2.1f, 0.3f + k * 0.85f, z0 + 1f, 1.7f, 0.55f, 0.9f, M(i == 1 ? Tex.Plank : Tex.Plain, i == 0 ? 0x8C9AA3u : i == 1 ? 0x9A7B54u : 0xB08A4Au)); } Box(x0 + 0.3f, 0.2f + k * 0.85f, z0 + 0.5f, x1 - 0.3f, 0.3f + k * 0.85f, z0 + 1.5f, DarkSteel, Side.All); } To = s; return; }
        BoxC(cx - 2f, 0.7f, (z0 + z1) / 2, 1.3f, 0.8f, 2.6f, M(Tex.Plain, 0x3E6B3C), Side.All); BoxC(cx - 2f, 1.5f, (z0 + z1) / 2 - 0.6f, 1.2f, 1.1f, 1.2f, M(Tex.Plain, 0x23282B)); for (int i = 0; i < 4; i++) { float wx = cx - 2f + (i % 2 * 2 - 1) * 0.75f, wz = (z0 + z1) / 2 + (i / 2 * 2 - 1) * 0.95f, wr = i / 2 == 0 ? 0.75f : 0.45f; Tube(new(wx - 0.18f, wr, wz), new(wx + 0.18f, wr, wz), wr, 12, Black); Push(wx + 0.18f, wr, wz, 90); Rnd2(wr, Black); Pop(); Push(wx - 0.18f, wr, wz, -90); Rnd2(wr, Black); Pop(); }
        for (int i = 0; i < 5; i++) BoxC(cx + 1.2f + i % 2 * 1.3f, i / 2 * 0.7f, z0 + 1.2f, 1.2f, 0.7f, 0.8f, M(Tex.Crops, 0xA48B52)); To = s;
    }
}
