using System;
using Godot;

namespace CityGame;

/// <summary>Offices of San Diego that are landmarks to the people who work there.</summary>
sealed partial class Lot
{
	/// <summary>Capitals and small capitals on a wall, starting at x0: a lower case letter is drawn as a smaller capital.</summary>
	void SmallCaps(string text, float x0, float y, float h, float z, Mat m) { foreach (char c in text) { if (c == ' ') { x0 += h * 0.5f; continue; } float q = char.IsLower(c) ? h * 0.76f : h; TextD(char.ToUpperInvariant(c).ToString(), x0 + q / 3, y, q, z, m); x0 += q * 0.93f; } }

	// McParlane & Associates, 4830 Viewridge Avenue: one long, low floor of pale plaster. A deep fascia runs over dark windows that stand back behind square posts,
	// two plain pieces of wall come forward. In front planting, a drive with parking and a bank with trees down to the street. Right of the picture is north.
	void LmMcParlane()
	{
		Base(Conc, 0x86827A); Rigid(0, 0); var wall = M(Tex.Plaster, 0xD3C6AF); var low = M(Tex.Plaster, 0xC3B59D); var cope = M(Tex.Plain, 0x74808A); var ink = M(Tex.Plain, 0x2B2725); var white = M(Tex.Plain, 0xF1EEE8); var mulch = M(Tex.Soil, 0x7A6048);
		const float l = -25, r = 25, back = -27, glass = 4.7f, front = 7, head = 3.15f, roof = 4.75f;
		Box(l, 0, back, r, roof, glass, wall, Side.Ring); Box(l, head, glass, r, roof, front, wall, Side.Front | Side.Left | Side.Right | Side.Bottom); FlatRoof(Rect(l, back, r, front), roof, 0.7f, RoofLight, wall, cope);
		NearA(() => { Box(l - 0.05f, head - 0.02f, front, r + 0.05f, head + 0.62f, front + 0.07f, low, Side.All); Band(Rect(l, back, r, front), roof + 0.52f, roof + 0.72f, 0.07f, cope); });
		// the plain pieces of wall and the posts between the windows
		(float a, float b)[] solid = { (-22.4f, -15.6f), (17.2f, 23.6f) }; foreach (var (a, b) in solid) { Box(a, 0, glass, b, head, front + 0.1f, wall, Side.Ring); NearA(() => { float x = a + 1.9f; BoxC(x, 2.5f, front + 0.16f, 0.26f, 0.5f, 0.14f, ink, Side.All); BoxC(x, 2.56f, front + 0.17f, 0.16f, 0.36f, 0.16f, LampGlow, Side.Front | Side.Bottom); }); }
		float[] post = { -10.2f, -4.8f, 0.6f, 6, 11.4f }; foreach (float x in post) Box(x - 0.36f, 0, front - 0.72f, x + 0.36f, head, front, wall, Side.Ring); foreach (float x in new[] { l + 0.36f, r - 0.36f }) Box(x - 0.36f, 0, front - 0.72f, x + 0.36f, head, front, wall, Side.Ring);
		Push(0, 0, glass); (float a, float b, int door)[] bays = { (-15.6f, -10.2f, 1), (-10.2f, -4.8f, 0), (-4.8f, 0.6f, 0), (0.6f, 6, 2), (6, 11.4f, 0), (11.4f, 17.2f, 1) };
		foreach (var (a, b, door) in bays) { float x = a + 0.35f, e = b - 0.35f; if (door > 0) { float dx = door == 1 ? x + 1.1f : e - 1.1f; Pane(dx - 1, 0.05f, dx + 1, 2.5f, 0.06f, Fac.WinDoor, Trim.DarkGrey, 2); Pane(dx - 1, 2.5f, dx + 1, head, 0.06f, Fac.WinDark, Trim.DarkGrey, 1); if (door == 1) x += 2.2f; else e -= 2.2f; } Pane(x, 0.12f, e, head, 0.06f, Fac.WinShop, Trim.DarkGrey, Math.Max(1, (int)MathF.Round((e - x) / 1.6f))); }
		Door(-23.75f, 0.05f, 1, 2.3f, 0x3A3532, wall, false); Pop();
		// the name, with the red square beside it, and the number of the house
		NearA(() => { const float z = front + 0.03f; BoxC(-14.5f, head + 0.66f, front, 1.5f, 1.05f, 0.08f, M(Tex.Plain, 0xC8322B), Side.All); TextD("MPA", -14.5f, head + 1.0f, 0.36f, z + 0.02f, white); SmallCaps("McParlane", -13.4f, head + 1.24f, 0.5f, z, ink); SmallCaps("&Associates", -13.4f, head + 0.68f, 0.5f, z, ink); TextD("4830", 21.6f, 2.45f, 0.34f, front + 0.13f, ink); });
		// windows at the sides, doors and a roller door at the back
		for (int k = -1; k <= 1; k += 2) { Push(k * r, 0, -10, k * 90); for (int i = 0; i < 4; i++) { float x = -12.5f + i * 7; Pane(x - 1.5f, 0.95f, x + 1.5f, 2.6f, 0.05f, Fac.WinDark, Trim.DarkGrey, 2); } Pop(); }
		Push(0, 0, back, 180); RollDoor(-19, -15.4f, 0, 3.1f, 0x9B948A); RollDoor(9.4f, 13, 0, 3.1f, 0x9B948A); foreach (float x in new[] { -11.6f, -1.2f, 6.2f, 20.6f }) Door(x, 0.05f, 1, 2.2f, 0x6E675E, wall); for (int i = 0; i < 3; i++) Pane(-9.4f + i * 3.1f, 1.1f, -7.6f + i * 3.1f, 2.5f, 0.05f, Fac.WinDark, Trim.DarkGrey, 1); Pop();
		// machines for the air on the roof: mechanical engineers have good ones
		float[] ax = { -19, -11.5f, -3, 5.5f, 13, 20 }; for (int i = 0; i < ax.Length; i++) AcUnit(ax[i], roof, i % 2 == 0 ? -6 : -16.5f, 2.6f, 1.25f, 1.9f); NearA(() => { for (int i = 0; i < ax.Length - 1; i++) Bar(new(ax[i] + 1.4f, roof + 0.35f, -11.2f), new(ax[i + 1] - 1.4f, roof + 0.35f, -11.2f), 0.18f, 0.18f, Steel); }); Top = MathF.Max(Top, 6.4f);

		// planting along the front, open at the doors
		Warped(); (float a, float b)[] beds = { (-24.6f, -15.9f), (-12.6f, 2.8f), (6.2f, 11.2f), (14, 24.6f) }; foreach (var (a, b) in beds) { Pave(a, front + 0.3f, b, front + 2.6f, mulch, 0.12f); for (float x = a + 0.8f; x < b - 0.5f; x += 1.7f) { int k = (int)((x + 40) * 3) % 4; if (k == 0) AgaveA(x, front + 1.4f, 0.6f); else Shrub(x, front + 1.4f, 0.55f, k == 1 ? 0.7f : 1, k == 2 ? 0xA8485Au : k == 3 ? 0x5E7036u : 0x4C6130u); } } Palm(-1.6f, front + 1.6f, 10.5f); Palm(8.6f, front + 1.6f, 8);
		// the drive in from the street and around the building, parking at the bank and at the sides
		const float drive = 11, lane = 13.2f; Route((drive, hd), (drive, lane), (-28.2f, lane), (-28.2f, -30), (28.2f, -30), (28.2f, lane), (drive, lane));
		Stalls(-26, 16.6f, 12, 1, Conc, true); Stalls(15.6f, 16.6f, 4, 1, Conc, true); Bays(-hw + 0.3f, -24, -hw + 5.4f, 6, true, -1, 2.7f, true, Conc); Bays(hw - 5.4f, -24, hw - 0.3f, 6, true, 1, 2.7f, true, Conc);
		// the bank down to the sidewalk, on both sides of the drive
		foreach (var (a, b) in new[] { (-hw + 0.6f, drive - 3.4f), (drive + 3.4f, hw - 0.6f) })
		{
			const float z0 = 22.6f, z1 = 24.4f, z2 = 27, z3 = 35.1f, y = 0.09f, up = 0.95f; Vector3 A = new(a, y, z0), B = new(b, y, z0), C = new(b, y, z3), D = new(a, y, z3), a1 = new(a + 1.6f, up, z1), b1 = new(b - 1.6f, up, z1), c1 = new(b - 1.6f, up, z2), d1 = new(a + 1.6f, up, z2);
			Quad(d1, c1, b1, a1, mulch); Quad(D, C, c1, d1, mulch); Quad(B, A, a1, b1, mulch); Quad(C, B, b1, c1, mulch); Quad(A, D, d1, a1, mulch);
			for (float x = a + 2.4f; x < b - 2; x += 1.25f) { int k = (int)((x + 50) * 7) % 9; Push(0, 0.4f, 0); Shrub(x, 25.2f + k * 0.95f, 0.6f + k % 4 * 0.16f, 0.7f + k % 5 * 0.16f, k == 4 ? 0xB0586Au : k % 3 == 0 ? 0x6B7440u : k % 3 == 1 ? 0x55672Fu : 0x46582Cu); Pop(); }
		}
		float[] tx = { -32, -25.5f, -19.5f, -3.4f, 3, 19.5f, 26.5f, 32.5f }; for (int i = 0; i < tx.Length; i++) TreeOf(tx[i], 27.6f + i % 3 * 2, 8.5f + i * 5 % 4 * 1.5f, i % 3); for (int i = 0; i < 7; i++) TreeOf(-31 + i * 10.3f, -hd + 1.6f, 9 + i % 3 * 2, i % 3);
		LampPost(drive - 4.4f, 21.8f, 4.6f); LampPost(-31, 14, 4.6f);
		Prop(drive - 4.6f, hd - 1.6f, 0, () => { Cyl(0, 0, 0, 2.2f, 0.04f, 0.04f, 6, Steel, false); BoxC(0, 1.5f, 0.05f, 0.45f, 0.65f, 0.04f, M(Tex.Plain, 0x3E6EB0), Side.All); });
	}
}