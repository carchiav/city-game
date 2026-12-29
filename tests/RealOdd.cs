using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;

namespace CityGame;

public partial class RealCity
{
    /// <summary>
    /// --odd file.lines: every street beside the line the map has for it. Where the distance between the two changes within 60 m, the street bends and the real one does not.
    /// A divided road has two lines on the map and one here, so any line that runs the same way counts, and the one that fits best is followed.
    /// </summary>
    void Odd(string file)
    {
        var net = new Dictionary<(int, int), List<(Vector2 a, Vector2 b)>>(); var shift = new Vector2(-W.TX, -W.TZ) * W.Tile; using (var f = new BinaryReader(new BufferedStream(File.OpenRead(file), 1 << 20))) for (int n = f.ReadInt32(); n > 0; n--)
        {
            Vector2? was = null; for (int m = f.ReadInt32(); m > 0; m--) { var p = new Vector2(f.ReadSingle(), f.ReadSingle()) + shift; if (was is { } o) { int parts = (int)(o.DistanceTo(p) / 40) + 1; for (int k = 0; k < parts; k++) { var a = o.Lerp(p, k / (float)parts); var b = o.Lerp(p, (k + 1) / (float)parts); var c = ((int)MathF.Floor((a.X + b.X) / 128), (int)MathF.Floor((a.Y + b.Y) / 128)); if (!net.TryGetValue(c, out var x)) net[c] = x = new(); x.Add((a, b)); } } was = p; }
        }
        List<float> Beside(Vector2 p, Vector2 dir) { var l = new List<float>(); int u = (int)MathF.Floor(p.X / 64), v = (int)MathF.Floor(p.Y / 64); for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) if (net.TryGetValue((u + i, v + j), out var q)) foreach (var (a, b) in q) { var w = b - a; float m = w.Length(); if (m < 0.01f || MathF.Abs((w / m).Dot(dir)) < 0.8f) continue; float t = (p - a).Dot(w) / (m * m); if (t < -4 / m || t > 1 + 4 / m) continue; var at = a + w * t; if (at.DistanceTo(p) < 45) l.Add((p - at).Dot(Curve2.RightOf(dir))); } return l; }
        var all = new System.Collections.Concurrent.ConcurrentBag<(float by, float turn, St s, Vector2 p, string text)>(); System.Threading.Tasks.Parallel.ForEach(_s.Where(s => s.C != null && s.A != s.B), s =>
        {
            float len = s.Len; var at = new List<(Vector2 p, Vector2 dir, List<float> l)>(); for (float t = 6; t <= len - 6; t += 10) { float d = t; Vector2 p = s.C[^1].B, dir = s.C[^1].Dir(s.C[^1].Length); foreach (var c in s.C) { if (d <= c.Length) { p = c.At(d); dir = c.Dir(d); break; } d -= c.Length; } at.Add((p, dir, Beside(p, dir))); }
            for (int i = 0; i < at.Count; i++)
            {
                if (at[i].l.Count == 0) continue; float best = 1e9f; string text = ""; foreach (float o in at[i].l) { float now = o, lo = o, hi = o; var say = new List<float> { o }; for (int k = i + 1; k < at.Count && k <= i + 6; k++) { if (at[k].l.Count == 0) break; float next = at[k].l.MinBy(q => MathF.Abs(q - now)); if (MathF.Abs(next - now) > 9) break; now = next; lo = Math.Min(lo, now); hi = Math.Max(hi, now); say.Add(now); } if (hi - lo < best) { best = hi - lo; text = string.Join(" ", say.Select(q => $"{q:0}")); } }
                if (best < 5 || best > 1e8f) continue; int j = Math.Min(at.Count - 1, i + 6); float turn = 0; for (int k = i + 1; k <= j; k++) turn += MathF.Abs(at[k - 1].dir.AngleTo(at[k].dir)); all.Add((best, turn, s, at[Math.Min(at.Count - 1, i + 3)].p, text));
            }
        });
        bool Wide(St s) => !s.Link && s.T.Fwd + s.T.Back >= 3; bool Ramp(St s) => s.Link || s.Exit; var kinds = new (string name, Func<St, bool> of)[] { ("freeways", s => s.Main || s.Branch), ("wide streets", s => Wide(s) && !s.Main && !s.Branch && !s.Exit), ("ramps", s => Ramp(s) && !s.Branch), ("small streets", s => !Wide(s) && !Ramp(s) && !s.Main) };
        foreach (var (name, of) in kinds) { var shown = new List<Vector2>(); int far = 0; foreach (var (by, turn, s, p, text) in all.Where(x => of(x.s)).OrderByDescending(x => x.by)) { if (shown.Any(q => q.DistanceTo(p) < 150)) continue; shown.Add(p); if (by >= 8) far++; if (shown.Count <= (int)float.Parse(ShotRig.Arg("show", "25"))) GD.Print($"ODD {name}: {by:0.0} m at {p.X:0},{p.Y:0} {s.T.Kind} {s.Name}, {s.Len:0} m, turns {turn * 57.3f:0}; beside the map {text}"); } Say($"{name}: {shown.Count} places at least 5 m off within 60 m, {far} at least 8"); }
    }
    /// <summary>--sketch x,z,size;...: the streets as they are planned, from the corner x,z, with the lines of the map in black.</summary>
    void Sketch(string file)
    {
        if (ShotRig.Arg("sketch") is not { Length: > 3 } list) return; int no = 0; foreach (string q in list.Split(';'))
        {
            var v = q.Split(',').Select(t => float.Parse(t, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); const int px = 1000; float k = px / v[2]; var im = Image.CreateEmpty(px, px, false, Image.Format.Rgb8); im.Fill(new Color(0.93f, 0.93f, 0.9f)); var box = new Rect2(v[0], v[1], v[2], v[2]); void Dot(Vector2 p, float r, Color c) { p = (p - box.Position) * k; int R = (int)r; for (int y = -R; y <= R; y++) for (int x = -R; x <= R; x++) { int a = (int)p.X + x, b = (int)p.Y + y; if (a >= 0 && b >= 0 && a < px && b < px) im.SetPixel(a, b, c); } }
            foreach (var s in _s.Where(s => s.C != null).OrderBy(s => s.T.Fast)) { var col = s.T.IsRamp ? new Color(1, 0.6f, 0.2f) : s.T.Fast ? new Color(0.35f, 0.45f, 0.75f) : s.Exit ? new Color(0.9f, 0.75f, 0.5f) : s.T.Fwd + s.T.Back > 2 ? new Color(0.45f, 0.45f, 0.5f) : new Color(0.65f, 0.65f, 0.65f); foreach (var c in s.C) if (box.Grow(100).HasPoint(c.At(c.Length / 2)) || box.HasPoint(c.A) || box.HasPoint(c.B)) for (float d = 0; d <= c.Length; d += 0.8f / k) for (float t = -s.T.Asphalt; t <= s.T.Asphalt; t += 0.8f / k) Dot(c.Offset(d, t), 0, col); }
            foreach (var n in _k.Where(n => box.HasPoint(n.P))) Dot(n.P, 3, n.S.Count == 2 ? Colors.White : n.Lights ? Colors.Red : Colors.Yellow);
            if (ShotRig.Arg("dump") == "1") foreach (var s in _s.Where(s => s.C != null && (box.HasPoint(s.A.P) || box.HasPoint(s.B.P)))) GD.Print($"STREET {s.T.Kind} {s.Name}{(s.Exit ? " exit" : "")}: {string.Join(" ", s.P.Select(p => $"{p.X - box.Position.X:0},{p.Y - box.Position.Y:0}"))}; curves {string.Join(" ", s.C.Select(c => c.IsArc ? $"R{c.R:0}/{c.Length:0}" : $"{c.Length:0}"))}");
            var shift = new Vector2(-W.TX, -W.TZ) * W.Tile; using (var f = new BinaryReader(new BufferedStream(File.OpenRead(file), 1 << 20))) for (int n = f.ReadInt32(); n > 0; n--) { Vector2? was = null; for (int m = f.ReadInt32(); m > 0; m--) { var p = new Vector2(f.ReadSingle(), f.ReadSingle()) + shift; if (was is { } o && (box.Grow(200).HasPoint(o) || box.Grow(200).HasPoint(p))) for (float d = 0, l = o.DistanceTo(p); d < l; d += 0.8f / k) Dot(o.Lerp(p, d / l), 0, Colors.Black); was = p; } }
            im.SavePng(Path.Combine(ShotRig.Arg("out"), $"sketch{++no}.png"));
        }
    }
}