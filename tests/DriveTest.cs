using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>
/// Whether cars can really drive from the street to every parking place: goes through every look in every size, stage, wealth and variant, on straight and
/// bent lots, and compares the drives with the finished detailed model, trees and other parked cars.
/// Arguments: --look name[,name...], --straight 1 (no bent lots), --list n (that many examples per kind of fault, default 1). Needs no window.
/// </summary>
public partial class DriveTest : Node
{
    /// <summary>How far the back corners move, as shares of the width, left and right, and how far the right front corner moves forward, as a share of the depth.</summary>
    static readonly (string name, float l, float r, float f)[] Shapes = { ("straight", 0, 0, 0), ("wider 1.4", -0.2f, 0.2f, 0), ("wider 2.4", -0.7f, 0.7f, 0), ("one side 2.2", 0, 1.2f, 0), ("narrower 0.75", 0.12f, -0.13f, 0), ("narrower 0.45", 0.27f, -0.28f, 0), ("slanted", 0.3f, 0.3f, 0), ("skewed street", 0, 0, 0.12f) };
    /// <summary>Half the width that has to be free, and heights between which something is in the way of a car.</summary>
    const float Half = 1.2f, Low = 0.15f, High = 2.1f;

    sealed class Sum { public int Lots, Bays, Drives, Lost, Blocked, Short, Soft, Turn, Empty, Full; public readonly SortedDictionary<string, List<string>> Notes = new(); public void Note(string kind, string s) { if (!Notes.TryGetValue(kind, out var l)) Notes[kind] = l = new(); if (l.Count < 40) l.Add(s); } }
    [ThreadStatic] static MeshBuf _near, _far; [ThreadStatic] static Vector3[] _p, _n;

    public override void _Ready()
    {
        if (ShotRig.Arg("town") != "") { Town(); GetTree().Quit(); return; } var sw = Stopwatch.StartNew(); var want = ShotRig.Arg("look"); bool straight = ShotRig.Arg("straight") != ""; int list = int.Parse(ShotRig.Arg("list", "1")); var all = new Sum();
        foreach (Look l in Enum.GetValues<Look>())
        {
            if (l == Look.Count || want != "" && !want.Split(',').Contains(l.ToString())) continue; var specs = new HashSet<BuildingSpec>(); var (a, b, c, d) = BuildingFactory.SizeRange(l); bool grown = !(a == b && c == d && l >= Look.CoalPlant); var seeds = Enumerable.Range(0, BuildingFactory.Variants(l)).Select(v => { int s = 0; while (BuildingFactory.VariantOf(l, s) != v) s++; return s; }).ToArray();
            for (int w = a; w <= b; w++) for (int e = c; e <= d; e++) for (int st = 1; st <= 8; st++) for (int r = 1; r <= 3; r++) foreach (int s in seeds) specs.Add(BuildingFactory.Reduce(new BuildingSpec(l, (byte)w, (byte)e, (byte)st, (byte)r, s)));
            var sum = new Sum(); Parallel.ForEach(specs, s => Check(s, straight || !grown ? 1 : Shapes.Length, sum)); if (sum.Bays == 0) { GD.Print($"  {l}: {sum.Lots} lots, no bays"); all.Lots += sum.Lots; continue; }
            GD.Print($"  {l}: {sum.Lots} lots ({sum.Empty} without bays), {sum.Bays} bays, {sum.Drives} drives; bays without a drive {sum.Lost}, drives blocked {sum.Blocked}, not from the street {sum.Short}, over planting {sum.Soft}, way into the bay blocked {sum.Turn}, something in the bay {sum.Full}"); foreach (var (k, n) in sum.Notes) foreach (var q in n.OrderBy(q => q.Length).ThenBy(q => q).Take(list)) GD.Print($"      {k}: {q}");
            all.Lots += sum.Lots; all.Bays += sum.Bays; all.Drives += sum.Drives; all.Lost += sum.Lost; all.Blocked += sum.Blocked; all.Short += sum.Short; all.Soft += sum.Soft; all.Turn += sum.Turn; all.Full += sum.Full;
        }
        GD.Print($"[drives] {all.Lots} lots, {all.Bays} bays, {all.Drives} drives; bays without a drive {all.Lost}, drives blocked {all.Blocked}, not from the street {all.Short}, over planting {all.Soft}, way into the bay blocked {all.Turn}, something in the bay {all.Full}; {sw.Elapsed.TotalSeconds:0} s"); GetTree().Quit();
    }

    /// <summary>The real lots of a town on winding streets, and how bent they are.</summary>
    static void Town()
    {
        var c = Curvy.Make(); var sum = new Sum(); var lean = new List<float>(); var back = new List<float>();
        foreach (var b in c.Buildings.Values)
        {
            var size = new Vector2(b.Spec.WidthCells, b.Spec.DepthCells) * 8; var (wf, wb) = b.Warp(); var o = new Outline(size, wf, wb); if (b.Civic == null) { var e = (o.Fr - o.Fl).Normalized(); lean.Add(MathF.Abs(((o.Sl + o.Sr - o.Fl - o.Fr) / 2).Dot(e)) / size.X); back.Add(o.Sl.DistanceTo(o.Sr) / size.X); }
            Check(BuildingFactory.Reduce(b.Shape), new[] { ("in town", wf, wb) }, sum);
        }
        string Spread(List<float> l) { l.Sort(); return string.Join(" ", new[] { 0.05f, 0.25f, 0.5f, 0.75f, 0.9f, 0.95f, 0.99f, 1f }.Select(q => l[(int)(q * (l.Count - 1))].ToString("0.00"))); }
        GD.Print($"sideways lean of the back as a share of the width (5, 25, 50, 75, 90, 95, 99, 100 %): {Spread(lean)}; width of the back: {Spread(back)}");
        GD.Print($"[drives] town: {sum.Lots} lots, {sum.Bays} bays, {sum.Drives} drives; bays without a drive {sum.Lost}, drives blocked {sum.Blocked}, not from the street {sum.Short}, over planting {sum.Soft}, way into the bay blocked {sum.Turn}, something in the bay {sum.Full}"); foreach (var (k, n) in sum.Notes) foreach (var q in n) GD.Print($"      {k}: {q}");
    }

    static void Check(BuildingSpec s, int shapes, Sum sum)
    {
        var size = new Vector2(s.WidthCells, s.DepthCells) * 8; var l = new (string, Vector4, Vector4)[shapes]; for (int k = 0; k < shapes; k++) { var (name, a, r, f) = Shapes[k]; var b = new Building { Spec = s }; b.SetGround(new Vector2[] { new(0, 0), new(size.X, f * size.Y), new(size.X * (1 + r), -size.Y), new(a * size.X, -size.Y) }); var (wf, wb) = b.Warp(); l[k] = k == 0 ? (name, default, default) : (name, wf, wb); } Check(s, l, sum);
    }
    static void Check(BuildingSpec s, (string name, Vector4 front, Vector4 back)[] shapes, Sum sum)
    {
        var near = _near ??= new MeshBuf(); var far = _far ??= new MeshBuf { Mute = true }; var lot = new Lot(s, s.Seed, near, far); lot.Build(); int nv = near.Verts; if (_p == null || _p.Length < nv) { _p = new Vector3[nv * 2]; _n = new Vector3[nv * 2]; } Array.Copy(near.P, _p, nv); Array.Copy(near.N, _n, nv); var size = new Vector2(s.WidthCells, s.DepthCells) * 8; var rows = lot.Pieces.FindAll(p => p.What == Stay.Bays);
        for (int k = 0; k < shapes.Length; k++)
        {
            var (name, wf, wb) = shapes[k]; var o = new Outline(size, wf, wb); if (!o.Plain) { Array.Copy(_p, near.P, nv); Array.Copy(_n, near.N, nv); FarBaker.Fit(near, new FarLot(null, Transform3D.Identity, wf, wb, size, Vector2.One, 0.5f, 0), lot.Pieces); }
            Judge(s, name, near, lot, o, BuildingFactory.Park(o, rows, lot.Stands, lot.Ways), sum);
        }
    }

    static void Judge(BuildingSpec s, string shape, MeshBuf m, Lot lot, in Outline o, LotParking q, Sum sum)
    {
        string At(Vector2 p) => $"{s.WidthCells}x{s.DepthCells} st{s.Stage} w{s.Wealth} v{s.Seed} {shape} at ({p.X:0.0}, {p.Y:0.0})"; int lost = 0, blocked = 0, cut = 0, soft = 0, turn = 0, full = 0; var notes = new List<(string, string)>();
        if (q.Spots.Length > 0)
        {
            // what stands in the way, as outlines seen from above, and the paved ground
            var levels = new Dictionary<int, List<(Vector2[] p, Rect2 box, Tex tex)>>(); var ground = new List<(Vector3 a, Vector3 b, Vector3 c, Rect2 box, Tex tex)>(); var outline = o;
            List<(Vector2[] p, Rect2 box, Tex tex)> Solid(float y)
            {
                int key = (int)MathF.Round(y * 10); if (levels.TryGetValue(key, out var l)) return l; levels[key] = l = new(); y = y < 0.2f ? 0 : y - 0.08f;
                for (int i = 0; i < m.Indices; i += 3) { int ia = m.I[i]; Vector3 a = m.P[ia], b = m.P[m.I[i + 1]], c = m.P[m.I[i + 2]]; if (MathF.Max(a.Y, MathF.Max(b.Y, c.Y)) < y + Low || MathF.Min(a.Y, MathF.Min(b.Y, c.Y)) > y + High) continue; var p = Slab(a, b, c, y); if (p.Length > 1) l.Add((p, Around(p), (Tex)(m.C0[ia * 4 + 3] & 127))); }
                if (y == 0) foreach (var (t, hug) in lot.Trees.Zip(lot.Hugs)) if (t.Kind != 4) { var d = Disc(outline.Map(t.X, t.Z, hug), 0.3f); l.Add((d, Around(d), Tex.Leaves)); }
                return l;
            }
            for (int i = 0; i < m.Indices; i += 3)
            {
                int ia = m.I[i]; Vector3 a = m.P[ia], b = m.P[m.I[i + 1]], c = m.P[m.I[i + 2]]; float lo = MathF.Min(a.Y, MathF.Min(b.Y, c.Y)), hi = MathF.Max(a.Y, MathF.Max(b.Y, c.Y)); var tex = (Tex)(m.C0[ia * 4 + 3] & 127);
                if (hi < Low && lo > 0 && m.N[ia].Y > 0.8f) ground.Add((a, b, c, Around(F(a), F(b), F(c)), tex));
            }
            bool Free(Vector2 a, Vector2 b, float half, float y, out Vector2 at, out Tex tex) { var d = b - a; at = a; tex = default; if (d.Length() < 0.05f) return true; var u = d.Normalized(); var v = new Vector2(-u.Y, u.X) * half; var strip = new[] { a - v, b - v, b + v, a + v }; var box = Around(strip); foreach (var (p, r, t) in Solid(y)) if (r.Intersects(box, true) && Meet(p, strip)) { var mid = Vector2.Zero; foreach (var w in p) mid += w / p.Length; at = mid; tex = t; return false; } return true; }
            Tex? Below(Vector2 p) { float top = -1; Tex? t = null; foreach (var (a, b, c, box, tex) in ground) if (box.Grow(0.01f).HasPoint(p) && Level(a, b, c, p) is { } y && y > top) { top = y; t = tex; } return t; }

            var ends = new float[q.Drives.Length]; foreach (var p in q.Spots) if (p.Drive >= 0) ends[p.Drive] = MathF.Max(ends[p.Drive], p.Along);
            for (int w = 0; w < q.Drives.Length; w++)
            {
                var line = q.Drives[w]; var start = F(line[0]); var e = (o.Fr - o.Fl).Normalized(); float along = (start - o.Fl).Dot(e), off = MathF.Abs((start - o.Fl).Dot(new Vector2(-e.Y, e.X))); if (off > 0.15f || along < Half || along > o.Fl.DistanceTo(o.Fr) - Half) { cut++; notes.Add(("not from the street", At(start))); }
                bool bad = false, green = false; for (int j = 0; j + 1 < line.Length && !bad; j++) if (line[j].Y == line[j + 1].Y && !Free(F(line[j]), F(line[j + 1]), Half, line[j].Y, out var at, out var tex)) { bad = true; notes.Add(("blocked", At(at) + $" by {tex}")); } if (bad) blocked++;
                for (int j = 0; j + 1 < line.Length && !green; j++) { Vector2 a = F(line[j]), b = F(line[j + 1]), u = (b - a).Normalized(), v = new(-u.Y, u.X); float len = a.DistanceTo(b); for (float t = 0.15f; t < len && !green; t += 1.1f) for (int h = -1; h <= 1; h++) { var p = a + u * t + v * (h * (Half - 0.1f)); if (line[j].Y > 0.2f || (p - outline.Fl).Dot(new Vector2(-e.Y, e.X)) > -0.05f) continue; if (Below(p) is not { } g || g is Tex.Grass or Tex.Leaves or Tex.Soil) { green = true; notes.Add(("over planting", At(p) + $" {Below(p)}")); break; } } } if (green) soft++;
            }
            for (int i = 0; i < q.Spots.Length; i++)
            {
                var c = q.Spots[i]; var at = F(c.Pos); if (c.Drive < 0) { lost++; notes.Add(("bay without a drive", At(at))); continue; }
                // from the lane into the bay, and no other car standing on the way there
                var line = q.Drives[c.Drive]; float left = c.Along; Vector2 leave = F(line[0]); bool bad = false; for (int j = 0; j + 1 < line.Length; j++) { Vector2 a = F(line[j]), b = F(line[j + 1]); float len = a.DistanceTo(b); var e = a.Lerp(b, Math.Clamp(left / len, 0, 1)); leave = e; for (int h = 0; h < q.Spots.Length && !bad; h++) if (h != i && a.DistanceTo(e) > 0.1f && MathF.Abs(q.Spots[h].Pos.Y - line[j].Y) < 1 && Meet(Car(q.Spots[h], 0.85f), Strip(a, e, 1.0f))) { bad = true; notes.Add(("other car on the drive", At(F(q.Spots[h].Pos)))); } left -= len; if (left <= 0) break; }
                var mouth = at + (leave - at).LimitLength(2.2f); if (!bad && leave.DistanceTo(at) > 0.6f) { if (!Free(leave, mouth, 0.85f, c.Pos.Y, out var hit, out var tex)) { bad = true; notes.Add(("way into the bay blocked", At(hit) + $" by {tex}")); } for (int h = 0; h < q.Spots.Length && !bad; h++) if (h != i && MathF.Abs(q.Spots[h].Pos.Y - c.Pos.Y) < 1 && Meet(Car(q.Spots[h], 0.7f), Strip(leave, mouth, 0.7f))) { bad = true; notes.Add(("way into the bay through another", At(at))); } } if (bad) turn++;
                if (!Free(at - F(c.Dir) * 1.9f, at + F(c.Dir) * 1.9f, 0.8f, c.Pos.Y, out var on, out var what)) { full++; notes.Add(("something in the bay", At(on) + $" by {what}")); }
            }
        }
        lock (sum) { sum.Lots++; if (q.Spots.Length == 0) sum.Empty++; sum.Bays += q.Spots.Length; sum.Drives += q.Drives.Length; sum.Lost += lost; sum.Blocked += blocked; sum.Short += cut; sum.Soft += soft; sum.Turn += turn; sum.Full += full; foreach (var (k, t) in notes) sum.Note(k, t); }
    }

    static Vector2 F(Vector3 p) => new(p.X, p.Z);
    static Rect2 Around(params Vector2[] p) { var r = new Rect2(p[0], Vector2.Zero); foreach (var q in p) r = r.Expand(q); return r; }
    static Vector2[] Strip(Vector2 a, Vector2 b, float half) { var u = (b - a).Normalized(); var v = new Vector2(-u.Y, u.X) * half; return new[] { a - v, b - v, b + v, a + v }; }
    static Vector2[] Car(ParkingSpot s, float half) => Strip(F(s.Pos - s.Dir * 2.1f), F(s.Pos + s.Dir * 2.1f), half);
    static Vector2[] Disc(Vector2 c, float r) => Enumerable.Range(0, 6).Select(i => c + Vector2.FromAngle(i * MathF.Tau / 6) * r).ToArray();
    /// <summary>The part of a triangle between Low and High over a floor at y, from above.</summary>
    static Vector2[] Slab(Vector3 a, Vector3 b, Vector3 c, float y)
    {
        var p = new List<Vector3> { a, b, c }; for (int k = 0; k < 2; k++) { var o = new List<Vector3>(6); for (int i = 0; i < p.Count; i++) { Vector3 v = p[i], w = p[(i + 1) % p.Count]; float dv = k == 0 ? v.Y - y - Low : y + High - v.Y, dw = k == 0 ? w.Y - y - Low : y + High - w.Y; if (dv >= 0) o.Add(v); if (dv >= 0 != dw >= 0) o.Add(v.Lerp(w, dv / (dv - dw))); } p = o; } return p.Select(F).ToArray();
    }
    /// <summary>Whether two convex outlines overlap by more than a hair.</summary>
    static bool Meet(Vector2[] a, Vector2[] b)
    {
        for (int k = 0; k < 2; k++) { var e = k == 0 ? b : a; for (int i = 0; i < e.Length; i++) { var d = e[(i + 1) % e.Length] - e[i]; if (d.LengthSquared() < 1e-6f) continue; var n = new Vector2(-d.Y, d.X).Normalized(); float a0 = 1e9f, a1 = -1e9f, b0 = 1e9f, b1 = -1e9f; foreach (var p in a) { float t = p.Dot(n); a0 = MathF.Min(a0, t); a1 = MathF.Max(a1, t); } foreach (var p in b) { float t = p.Dot(n); b0 = MathF.Min(b0, t); b1 = MathF.Max(b1, t); } if (a1 < b0 + 0.03f || b1 < a0 + 0.03f) return false; } } return true;
    }
    /// <summary>Height of a level triangle above a point, or null beside it.</summary>
    static float? Level(Vector3 a, Vector3 b, Vector3 c, Vector2 p)
    {
        float den = (b.Z - c.Z) * (a.X - c.X) + (c.X - b.X) * (a.Z - c.Z); if (MathF.Abs(den) < 1e-6f) return null; float u = ((b.Z - c.Z) * (p.X - c.X) + (c.X - b.X) * (p.Y - c.Z)) / den, v = ((c.Z - a.Z) * (p.X - c.X) + (a.X - c.X) * (p.Y - c.Z)) / den; return u < -0.001f || v < -0.001f || u + v > 1.001f ? null : u * a.Y + v * b.Y + (1 - u - v) * c.Y;
    }
}
