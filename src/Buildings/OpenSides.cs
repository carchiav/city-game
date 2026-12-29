using System;
using System.Collections.Generic;
using Godot;

namespace CityGame;

/// <summary>
/// Closes the open sides of a model. The parts of a lot are drawn from the side one is meant to see: the back of a parapet, the inside of a
/// ramp or the underside of a canopy often has no face, and the game draws nothing there, so one looks through the building. Here the finished
/// model is looked at from all around, in memory, and every face whose empty back shows gets a second one. Any thread.
/// </summary>
static class OpenSides
{
	const int Least = 200, Most = 560; const float Thin = 0.3f; [ThreadStatic] static float[] _any, _front; [ThreadStatic] static int[] _who, _hits;
	static readonly (float az, float el)[] Views = Make(); static (float, float)[] Make() { var l = new List<(float, float)>(); for (int i = 0; i < 8; i++) { l.Add((MathF.Tau * i / 8 + 0.2f, 0.7f)); l.Add((MathF.Tau * i / 8 + 0.2f, 0.14f)); } l.Add((0.2f, 1.5f)); return l.ToArray(); }

	/// <summary>The triangles whose back shows, as places in the list of corners.</summary>
	public static int[] Find(MeshBuf m)
	{
		if (m.Mute || m.Indices == 0) return Array.Empty<int>(); var box = m.Bounds(); float size = Math.Max(4, box.Size.Length()); int Px = Math.Clamp((int)(size * 2.6f), Least, Most); /* a fin on a tower is thinner than a 200th of the tower */ if (_any == null || _any.Length < Px * Px) { _any = new float[Px * Px]; _front = new float[Px * Px]; _who = new int[Px * Px]; } var any = _any.AsSpan(0, Px * Px); var front = _front.AsSpan(0, Px * Px); var who = _who; if (_hits == null || _hits.Length < m.Indices / 3) _hits = new int[m.Indices / 3 + 1024]; var hits = _hits; Array.Clear(hits, 0, m.Indices / 3);
		var mid = box.GetCenter(); float k = Px / size, half = Px / 2f;
		foreach (var (az, el) in Views)
		{
			var d = new Vector3(MathF.Sin(az) * MathF.Cos(el), MathF.Sin(el), MathF.Cos(az) * MathF.Cos(el)); var r = Vector3.Up.Cross(d).Normalized(); var u = d.Cross(r); any.Fill(-1e9f); front.Fill(-1e9f); var P = m.P; var I = m.I;
			for (int i = 0; i < m.Indices; i += 3)
			{
				Vector3 a = P[I[i]] - mid, b = P[I[i + 2]] - mid, c = P[I[i + 1]] - mid; float ax = a.Dot(r) * k + half, ay = a.Dot(u) * k + half, bx = b.Dot(r) * k + half, by = b.Dot(u) * k + half, cx = c.Dot(r) * k + half, cy = c.Dot(u) * k + half, area = (bx - ax) * (cy - ay) - (by - ay) * (cx - ax); if (MathF.Abs(area) < 1e-4f) continue; bool good = area > 0;
				int x0 = Math.Max(0, (int)MathF.Ceiling(Math.Min(ax, Math.Min(bx, cx)) - 0.5f)), x1 = Math.Min(Px - 1, (int)MathF.Floor(Math.Max(ax, Math.Max(bx, cx)) - 0.5f)), y0 = Math.Max(0, (int)MathF.Ceiling(Math.Min(ay, Math.Min(by, cy)) - 0.5f)), y1 = Math.Min(Px - 1, (int)MathF.Floor(Math.Max(ay, Math.Max(by, cy)) - 0.5f)); if (x0 > x1 || y0 > y1) continue;
				float az0 = a.Dot(d), bz = b.Dot(d) - az0, cz = c.Dot(d) - az0, inv = 1 / area, bdx = (cy - ay) * inv, bdy = -(cx - ax) * inv, cdx = -(by - ay) * inv, cdy = (bx - ax) * inv;
				for (int y = y0; y <= y1; y++) { float qx = x0 + 0.5f - ax, qy = y + 0.5f - ay, wb = qx * bdx + qy * bdy, wc = qx * cdx + qy * cdy; int q = y * Px + x0; for (int x = x0; x <= x1; x++, q++, wb += bdx, wc += cdx) { if (wb < 0 || wc < 0 || wb + wc > 1) continue; float z = az0 + bz * wb + cz * wc; if (z > any[q]) { any[q] = z; who[q] = i; } if (good && z > front[q]) front[q] = z; } }
			}
			for (int q = 0; q < any.Length; q++) if (any[q] > -1e8f && any[q] - front[q] >= Thin && mid.Y + (q / Px + 0.5f - half) / k * u.Y + d.Y * any[q] > 0.1f) hits[who[q] / 3]++;
		}
		var l = new List<int>(); for (int i = 0; i < m.Indices / 3; i++) if (hits[i] >= 1) l.Add(i * 3); return l.ToArray();
	}

	/// <summary>Gives these triangles a back, drawn as plain wall even where the front has windows. Bays, fences and hedges, which are laid out anew on a bent lot, stay as they are.</summary>
	public static void Close(MeshBuf m, int[] open, List<Piece> pieces, bool near)
	{
		if (open.Length == 0 || m.Mute) return; int next = 0, was = m.Verts; m.Room(open.Length * 3, open.Length * 3);
		foreach (int t in open)
		{
			int v = Math.Min(m.I[t], Math.Min(m.I[t + 1], m.I[t + 2])); if (near) { while (next < pieces.Count && pieces[next].End <= v) next++; if (next < pieces.Count && v >= pieces[next].Near) continue; } if (!near && m.Verts > 65000) return; int at = m.Verts;
			for (int j = 0; j < 3; j++) { int i = m.I[t + j], q = i * 4; uint c1 = BitConverter.ToUInt32(m.C1, q); if ((Kind)(c1 & 255) == Kind.Facade) c1 &= 0xffffff00; m.Put(m.P[i], -m.N[i], m.U[i], m.G[i], BitConverter.ToUInt32(m.C0, q), c1, BitConverter.ToUInt32(m.C2, q), BitConverter.ToUInt32(m.C3, q)); }
			m.I[m.Indices++] = at; m.I[m.Indices++] = at + 2; m.I[m.Indices++] = at + 1;
		}
	}
}