using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>Where in the source the open and wrongly lit faces come from. --only Look,Look --raw 1 --show 40 --far 0|1|2 (near, both, far). Headless.</summary>
public partial class HoleWhere : Node
{
	const int Px = 400;
	public override void _Ready() { try { All(); } catch (Exception e) { GD.Print("BAD  stopped: " + e); } GetTree().Quit(); }
	void All()
	{
		BuildingFactory.Init(); string only = ShotRig.Arg("only", ""); var names = only == "" ? null : only.Split(','); int show = int.Parse(ShotRig.Arg("show", "60")), many = int.Parse(ShotRig.Arg("many", "6")); bool raw = ShotRig.Arg("raw", "0") == "1"; string fars = ShotRig.Arg("far", "0");
		var few = new List<BuildingSpec>(); foreach (Look l in Enum.GetValues<Look>())
		{
			if (l == Look.Count || l.ToString().StartsWith("Lm") || names != null && !names.Contains(l.ToString())) continue; var (w0, w1, d0, d1) = BuildingFactory.SizeRange(l); var set = new HashSet<BuildingSpec>(); foreach (var (w, d) in new[] { (w0, d0), (w1, d1), ((w0 + w1) / 2, (d0 + d1) / 2) }) foreach (int stage in new[] { 2, 4, 8 }) foreach (int rich in new[] { 1, 2, 3 }) for (int s = 0; s < 12; s++) foreach (byte core in new byte[] { 0, 1 }) set.Add(BuildingFactory.Reduce(new BuildingSpec(l, (byte)w, (byte)d, (byte)stage, (byte)rich, s * 7919 + 3, 0, core)));
			few.AddRange(set.GroupBy(s => s.Core).SelectMany(g => g.OrderBy(s => (uint)HashCode.Combine((int)s.Look * 7, s.WidthCells, s.DepthCells, s.Stage, s.Wealth, s.Seed)).Take(many)));
		}
		var sum = new ConcurrentDictionary<string, (double area, int n, double most, string on, double dark)>(); long tris = 0, ftris = 0;
		Parallel.ForEach(few, new ParallelOptions { MaxDegreeOfParallelism = 10 }, s =>
		{
			var near = new MeshBuf(); var far = new MeshBuf(); var lot = new Lot(s, s.Seed, near, far); lot.Build(); System.Threading.Interlocked.Add(ref tris, near.Indices / 3); System.Threading.Interlocked.Add(ref ftris, far.Indices / 3); int nv = near.Verts, fv = far.Verts;
			if (!raw) { OpenSides.Close(near, OpenSides.Find(near), lot.Pieces, true); OpenSides.Close(far, OpenSides.Find(far), lot.Pieces, false); }
			var ask = new[] { new Dictionary<int, (float hole, float dark)>(), new Dictionary<int, (float hole, float dark)>() };
			for (int k = 0; k < 2; k++) { if (k == 0 && fars == "2" || k == 1 && fars == "0") continue; var m = k == 0 ? near : far; foreach (var (t, a, d) in Bad(m)) { int v = Math.Min(m.I[t], Math.Min(m.I[t + 1], m.I[t + 2])); var o = ask[k].GetValueOrDefault(v); ask[k][v] = (o.hole + a, o.dark + d); } }
			var n2 = new MeshBuf(); var f2 = new MeshBuf(); var l2 = new Lot(s, s.Seed, n2, f2);
			Action<int> Hook(int k) => v => { if (ask[k].TryGetValue(v, out var h)) { string w = (k == 1 ? "far  " : "near ") + Where(); sum.AddOrUpdate(w, (h.hole, 1, h.hole, $"{s.Look} {s.WidthCells}x{s.DepthCells} st{s.Stage} w{s.Wealth} v{s.Seed}{(s.Core == 1 ? " glass" : "")}", h.dark), (_, o) => (o.area + h.hole, o.n + 1, Math.Max(o.most, h.hole), h.hole > o.most ? $"{s.Look} {s.WidthCells}x{s.DepthCells} st{s.Stage} w{s.Wealth} v{s.Seed}{(s.Core == 1 ? " glass" : "")}" : o.on, o.dark + h.dark)); } };
			n2.Watch = Hook(0); f2.Watch = Hook(1); l2.Build();
		});
		GD.Print($"{few.Count} models, {tris / (double)few.Count:0} triangles near, {ftris / (double)few.Count:0} far; open {sum.Values.Sum(v => v.area):0} m2");
		foreach (var (w, v) in sum.Where(v => v.Value.area > 0.05).OrderByDescending(v => v.Value.area).Take(show)) GD.Print($"OPEN {v.area,8:0.0} m2 {v.n,5} faces, most {v.most,6:0.0}  {w}   | {v.on}");
		foreach (var (w, v) in sum.Where(v => v.Value.dark > 0.05).OrderByDescending(v => v.Value.dark).Take(20)) GD.Print($"DARK {v.dark,8:0.0} m2 {v.n,5} faces  {w}   | {v.on}");
	}
	static readonly HashSet<string> Prim = new() { "Vert", "Quad", "Poly", "Tri", "Box", "BoxC", "Decal", "Cyl", "Tube", "Bar", "Dome", "Flat", "Cap", "Band", "Add", "Where" };
	static readonly float Thin = float.Parse(ShotRig.Arg("thin", "0.3"), System.Globalization.CultureInfo.InvariantCulture); static readonly int Deep = int.Parse(ShotRig.Arg("deep", "1"));
	static string Where()
	{
		var l = new List<string>(); string prim = ""; foreach (var f in new StackTrace(2, true).GetFrames()) { var m = f.GetMethod(); if (m == null) continue; string n = m.Name; if (n is "Hook" or "Add" or "Vert" || n.Contains("Emit") || n.Contains("Hook")) continue; if (m.DeclaringType?.FullName?.Contains("Lot") != true) { if (l.Count > 0) break; continue; } if (Prim.Contains(n)) { prim = n; continue; } if (n.StartsWith('<')) n = n[1..n.IndexOf('>')] + "'"; if (l.Count == 0 && prim != "") n = prim + " in " + n; l.Add($"{n}:{System.IO.Path.GetFileNameWithoutExtension(f.GetFileName())}:{f.GetFileLineNumber()}:{f.GetFileColumnNumber()}"); if (l.Count == Deep) break; }
		return string.Join(" < ", l);
	}
	static List<(int, float, float)> Bad(MeshBuf m)
	{
		var any = new float[Px * Px]; var front = new float[Px * Px]; var who = new int[Px * Px]; var box = m.Bounds(); if (box.Position.Y < -1) box = new Aabb(new Vector3(box.Position.X, -1, box.Position.Z), new Vector3(box.Size.X, box.End.Y + 1, box.Size.Z)); float size = Math.Max(4, box.Size.Length()); var mid = box.GetCenter(); var worst = new Dictionary<int, float>(); var res = new List<(int, float, float)>();
		for (int i = 0; i < m.Indices; i += 3) { Vector3 a = m.P[m.I[i]], b = m.P[m.I[i + 2]], c = m.P[m.I[i + 1]], n = (b - a).Cross(c - a); if (n.Dot(m.N[m.I[i]]) < -1e-4f * n.Length()) res.Add((i, 0, n.Length() * 0.5f)); }
		for (int v = 0; v < 17; v++)
		{
			float az = MathF.Tau * (v % 8) / 8 + 0.2f, el = v == 16 ? 1.5f : v < 8 ? 0.14f : 0.7f; var d = new Vector3(MathF.Sin(az) * MathF.Cos(el), MathF.Sin(el), MathF.Cos(az) * MathF.Cos(el)); var r = Vector3.Up.Cross(d).Normalized(); var u = d.Cross(r); float k = Px / size; Array.Fill(any, -1e9f); Array.Fill(front, -1e9f);
			for (int i = 0; i < m.Indices; i += 3)
			{
				Vector3 a = m.P[m.I[i]] - mid, b = m.P[m.I[i + 2]] - mid, c = m.P[m.I[i + 1]] - mid; float ax = a.Dot(r) * k + Px / 2f, ay = a.Dot(u) * k + Px / 2f, bx = b.Dot(r) * k + Px / 2f, by = b.Dot(u) * k + Px / 2f, cx = c.Dot(r) * k + Px / 2f, cy = c.Dot(u) * k + Px / 2f, az0 = a.Dot(d), bz = b.Dot(d), cz = c.Dot(d), area = (bx - ax) * (cy - ay) - (by - ay) * (cx - ax); if (MathF.Abs(area) < 1e-6f) continue; bool good = area > 0;
				int x0 = Math.Max(0, (int)MathF.Ceiling(Math.Min(ax, Math.Min(bx, cx)) - 0.5f)), x1 = Math.Min(Px - 1, (int)MathF.Floor(Math.Max(ax, Math.Max(bx, cx)) - 0.5f)), y0 = Math.Max(0, (int)MathF.Ceiling(Math.Min(ay, Math.Min(by, cy)) - 0.5f)), y1 = Math.Min(Px - 1, (int)MathF.Floor(Math.Max(ay, Math.Max(by, cy)) - 0.5f));
				for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) { float px = x + 0.5f, py = y + 0.5f, wb = ((px - ax) * (cy - ay) - (py - ay) * (cx - ax)) / area, wc = ((bx - ax) * (py - ay) - (by - ay) * (px - ax)) / area, wa = 1 - wb - wc; if (wa < 0 || wb < 0 || wc < 0) continue; float z = az0 * wa + bz * wb + cz * wc; int q = y * Px + x; if (z > any[q]) { any[q] = z; who[q] = i; } if (good && z > front[q]) front[q] = z; }
			}
			var tally = new Dictionary<int, int>(); for (int q = 0; q < any.Length; q++) { if (any[q] < -1e8f || any[q] - front[q] < Thin) continue; float py = mid.Y + ((q / Px + 0.5f - Px / 2f) / k) * u.Y + d.Y * any[q]; if (py < 0.12f) continue; tally[who[q]] = tally.GetValueOrDefault(who[q]) + 1; }
			foreach (var (t, n) in tally) worst[t] = Math.Max(worst.GetValueOrDefault(t), n / (k * k));
		}
		foreach (var (t, a) in worst) res.Add((t, a, 0)); return res;
	}
}
