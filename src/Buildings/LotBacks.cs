using System;
using Godot;

namespace CityGame;

/// <summary>The backs of buildings: what makes a rear wall more than a blank sheet. All of it is in the near mesh only, and none of it draws from the lot's dice, so the rest of a building stays as it was.</summary>
sealed partial class Lot
{
	/// <summary>Ground floor of a rear wall from x0 to x1 at z: service doors with a lamp and a small roof, high windows, meters, downpipes. every: metres per door. gate: a roller door too.</summary>
	void BackWall(float x0, float x1, float z, float h, Mat pipe, float every = 9f, bool panes = true, bool gate = false, bool doors = true)
	{
		float w = x1 - x0; if (w < 3.2f || h < 2.8f) return; var lod = To; var dice = R; To &= Lod.Near; if (To == 0) { To = lod; return; }
		int n = Math.Max(1, (int)MathF.Round(w / every)); float u = w / n; Push(OnWall(new(x1, 0, z), new(x0, 0, z)));
		for (int i = 0; i < n; i++)
		{
			float c = (i + 0.5f) * u, d = c - MathF.Min(u * 0.28f, 2.4f), a = d + 1.1f; if (!doors) a = i * u + 0.7f;
			else { Door(d, 0.1f, 1f, 2.1f, 0x5C6466, DarkSteel); Box(d - 0.75f, 2.42f, 0, d + 0.75f, 2.5f, 0.75f, DarkSteel, Side.All & ~Side.Back); if (i % 2 == 0 && d > 2f) BoxC(d - 1.15f, 0.9f, 0.13f, 0.6f, 0.95f, 0.24f, Steel); }
			if (gate && i == 0 && (i + 1) * u - a > 3.6f) { RollDoor(a + 0.5f, a + 3.2f, 0.08f, 2.8f, 0x8A8F90); a += 3.7f; }
			if (panes) for (float x = a + 0.3f; x + 1.3f < (i + 1) * u; x += 2.3f) { Pane(x, 1.9f, x + 1.1f, 2.75f, 0.03f, Fac.WinSmall, Trim.DarkGrey); Box(x - 0.08f, 1.8f, 0, x + 1.18f, 1.9f, 0.09f, Conc, Side.Front | Side.Top); }
		}
		for (int i = 0; i <= n; i++) BoxC(Math.Clamp(i * u, 0.2f, w - 0.2f), 0.1f, 0.06f, 0.11f, h - 0.1f, 0.11f, pipe, Side.Front | Side.Left | Side.Right);
		Pop(); R = dice; To = lod;
	}

	/// <summary>One back door in a wall frame, with steps down when the floor lies higher than the ground.</summary>
	void BackDoor(float x, float y, Mat trim, bool glazed = false, float w = 0.95f)
	{
		var lod = To; var dice = R; To &= Lod.Near; if (To != 0) { Door(x, y, w, 2.1f, 0x5E6B66, trim, true, glazed); if (y > 0.3f) Steps(x, 0, w + 0.5f, y - 0.03f, Conc); } R = dice; To = lod;
	}
}