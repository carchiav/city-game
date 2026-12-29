using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>Models with missing faces: draws every model in memory from 17 sides and looks for places where the nearest surface is turned away, which the game leaves out, so one sees through the wall. Near and far version. --only LmGeisel,House  --least 1 (square meters) --show 60 --far 0. Headless.</summary>
public partial class Holes : Node
{
	const int Px = 260; long _took, _was, _more;
	sealed record Found(string Name, bool Far, float Area, float Share, Vector3 At, Vector3 Way, uint Color, int Verts, float Flipped);
	public override void _Ready() { try { All(); } catch (Exception e) { GD.Print("BAD  stopped: " + e); } GetTree().Quit(); }
	void All()
	{
		BuildingFactory.Init(); string only = ShotRig.Arg("only", ""); var names = only == "" ? null : only.Split(','); float least = float.Parse(ShotRig.Arg("least", "1"), System.Globalization.CultureInfo.InvariantCulture); int show = int.Parse(ShotRig.Arg("show", "60")); bool both = ShotRig.Arg("far", "1") != "0";
		var specs = new HashSet<BuildingSpec>(); foreach (Look l in Enum.GetValues<Look>())
		{
			if (l == Look.Count || names != null && !names.Contains(l.ToString())) continue; var (w0, w1, d0, d1) = BuildingFactory.SizeRange(l); foreach (var (w, d) in new[] { (w0, d0), (w1, d1), ((w0 + w1) / 2, (d0 + d1) / 2) }) foreach (int stage in new[] { 2, 4, 8 }) foreach (int rich in new[] { 1, 2, 3 }) for (int s = 0; s < 12; s++) foreach (byte core in new byte[] { 0, 1 }) specs.Add(BuildingFactory.Reduce(new BuildingSpec(l, (byte)w, (byte)d, (byte)stage, (byte)rich, s * 7919 + 3, 0, core)));
		}
		var few = specs.GroupBy(s => (s.Look, s.Core)).SelectMany(g => g.OrderBy(s => (uint)HashCode.Combine((int)s.Look * 7, s.WidthCells, s.DepthCells, s.Stage, s.Wealth, s.Seed)).Take(names == null ? 9 : 40)).ToList(); var got = new ConcurrentBag<Found>(); var broke = new ConcurrentBag<string>(); int big = 0;
		Parallel.ForEach(few, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(2, System.Environment.ProcessorCount / 3) }, () => (new MeshBuf(), new MeshBuf(), new float[Px * Px], new float[Px * Px], new int[Px * Px]), (s, _, b) =>
		{
			var (near, far, any, front, who) = b; var lot = new Lot(s, s.Seed, near, far); string name = $"{s.Look} {s.WidthCells}x{s.DepthCells} stage {s.Stage} wealth {s.Wealth} variant {s.Seed}{(s.Core == 1 ? " glass" : "")}"; try { lot.Build(); } catch (Exception e) { broke.Add($"{name}: {e.GetType().Name} {e.Message} {e.StackTrace?.Split('\n').FirstOrDefault()?.Trim()}"); return b; }
			if (ShotRig.Arg("raw", "0") == "0") { var w = System.Diagnostics.Stopwatch.StartNew(); int a = near.Verts, f = far.Verts; OpenSides.Close(near, OpenSides.Find(near), lot.Pieces, true); OpenSides.Close(far, OpenSides.Find(far), lot.Pieces, false); System.Threading.Interlocked.Add(ref _took, w.ElapsedTicks); System.Threading.Interlocked.Add(ref _was, a + f); System.Threading.Interlocked.Add(ref _more, near.Verts + far.Verts - a - f); } if (far.Verts > 65535) { System.Threading.Interlocked.Increment(ref big); broke.Add($"{name}: far version has {far.Verts:N0} corners, more than 65,535: its faces get mixed up"); }
			foreach (var (m, isFar) in both ? new[] { (near, false), (far, true) } : new[] { (near, false) }) got.Add(Look1(name, m, isFar, any, front, who)); return b;
		}, _ => { });
		foreach (string x in broke.OrderBy(x => x).Take(30)) GD.Print("BAD  " + x); var bad = got.Where(f => f.Area >= least).ToList(); GD.Print($"{few.Count} models, {got.Count} meshes looked at; with holes {bad.Count}, corners over the limit {big}, lit from the wrong side {got.Count(f => f.Flipped > 1)}");
		GD.Print($"closing took {_took * 1000.0 / System.Diagnostics.Stopwatch.Frequency / few.Count:0.0} ms a model, {_more * 100.0 / Math.Max(1, _was):0.0} % more corners"); foreach (var g in bad.GroupBy(f => (Look: f.Name.Split(' ')[0], f.Far)).OrderByDescending(g => g.Max(f => f.Area)).Take(show)) { var f = g.MaxBy(f => f.Area); GD.Print($"HOLE {f.Area,7:0.0} m2 {f.Share * 100,5:0.0} %  {(f.Far ? "far " : "near")} {f.Name}   ({g.Count()} of {got.Count(q => q.Far == g.Key.Far && q.Name.Split(' ')[0] == g.Key.Look)} models) at {f.At.X:0.0},{f.At.Y:0.0},{f.At.Z:0.0} faces {f.Way.X:0.0},{f.Way.Y:0.0},{f.Way.Z:0.0} color {f.Color:X6}"); }
		foreach (var f in got.Where(f => f.Flipped > 1).GroupBy(f => f.Name.Split(' ')[0]).Select(g => g.MaxBy(f => f.Flipped)).OrderByDescending(f => f.Flipped).Take(20)) GD.Print($"DARK {f.Flipped,7:0.0} m2 {(f.Far ? "far " : "near")} {f.Name}"); GD.Print(bad.Count == 0 && broke.IsEmpty ? "MODELS GOOD" : $"{bad.Count + broke.Count} PROBLEMS");
	}
	static Found Look1(string name, MeshBuf m, bool far, float[] any, float[] front, int[] who)
	{
		var box = m.Bounds(); float size = Math.Max(4, box.Size.Length()); var mid = box.GetCenter(); float worst = 0, share = 0; Vector3 at = default, way = default; uint color = 0; float flipped = 0;
		for (int i = 0; i < m.Indices; i += 3) { Vector3 a = m.P[m.I[i]], b = m.P[m.I[i + 2]], c = m.P[m.I[i + 1]], n = (b - a).Cross(c - a); if (n.Dot(m.N[m.I[i]]) < -1e-4f * n.Length()) flipped += n.Length() * 0.5f; }
		for (int v = 0; v < 17; v++)
		{
			float az = MathF.Tau * (v % 8) / 8 + 0.2f, el = v == 16 ? 1.5f : v < 8 ? 0.14f : 0.7f; var d = new Vector3(MathF.Sin(az) * MathF.Cos(el), MathF.Sin(el), MathF.Cos(az) * MathF.Cos(el)); /* towards the viewer */ var r = Vector3.Up.Cross(d).Normalized(); var u = d.Cross(r); float k = Px / size; Array.Fill(any, -1e9f); Array.Fill(front, -1e9f);
			for (int i = 0; i < m.Indices; i += 3)
			{
				Vector3 a = m.P[m.I[i]], b = m.P[m.I[i + 2]], c = m.P[m.I[i + 1]], n = (b - a).Cross(c - a); float face = n.Dot(d); if (MathF.Abs(face) < 1e-7f) continue; bool good = face > 0; Vector3 A = a - mid, B = b - mid, C = c - mid; float ax = A.Dot(r) * k + Px / 2f, ay = A.Dot(u) * k + Px / 2f, bx = B.Dot(r) * k + Px / 2f, by = B.Dot(u) * k + Px / 2f, cx = C.Dot(r) * k + Px / 2f, cy = C.Dot(u) * k + Px / 2f, az0 = A.Dot(d), bz = B.Dot(d), cz = C.Dot(d);
				float area = (bx - ax) * (cy - ay) - (by - ay) * (cx - ax); if (MathF.Abs(area) < 1e-6f) continue; int x0 = Math.Max(0, (int)MathF.Ceiling(Math.Min(ax, Math.Min(bx, cx)) - 0.5f)), x1 = Math.Min(Px - 1, (int)MathF.Floor(Math.Max(ax, Math.Max(bx, cx)) - 0.5f)), y0 = Math.Max(0, (int)MathF.Ceiling(Math.Min(ay, Math.Min(by, cy)) - 0.5f)), y1 = Math.Min(Px - 1, (int)MathF.Floor(Math.Max(ay, Math.Max(by, cy)) - 0.5f));
				for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) { float px = x + 0.5f, py = y + 0.5f, wb = ((px - ax) * (cy - ay) - (py - ay) * (cx - ax)) / area, wc = ((bx - ax) * (py - ay) - (by - ay) * (px - ax)) / area, wa = 1 - wb - wc; if (wa < 0 || wb < 0 || wc < 0) continue; float z = az0 * wa + bz * wb + cz * wc; int q = y * Px + x; if (z > any[q]) { any[q] = z; who[q] = i; } if (good && z > front[q]) front[q] = z; }
			}
			// What is a little behind it and faces us covers for it: a thin wall drawn from both sides. Under the ground nobody looks.
			int holes = 0, seen = 0; var tally = new Dictionary<int, int>(); for (int q = 0; q < any.Length; q++) { if (any[q] < -1e8f) continue; seen++; if (any[q] - front[q] < 0.3f) continue; var p = mid + r * ((q % Px + 0.5f - Px / 2f) / k) + u * ((q / Px + 0.5f - Px / 2f) / k) + d * any[q]; if (p.Y < 0.12f) continue; holes++; tally[who[q]] = tally.GetValueOrDefault(who[q]) + 1; }
			float sq = holes / (k * k); if (sq <= worst || holes < 6) continue; worst = sq; share = holes / (float)Math.Max(1, seen); int t = tally.MaxBy(x => x.Value).Key; Vector3 ta = m.P[m.I[t]], tb = m.P[m.I[t + 2]], tc = m.P[m.I[t + 1]]; at = (ta + tb + tc) / 3; way = (tb - ta).Cross(tc - ta).Normalized(); int o = m.I[t] * 4; color = (uint)(m.C0[o] << 16 | m.C0[o + 1] << 8 | m.C0[o + 2]);
		}
		return new Found(name, far, worst, share, at, way, color, m.Verts, flipped);
	}
}