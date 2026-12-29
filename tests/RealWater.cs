using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Part of RealCity: roads and water. What the map calls a bridge is one, with room under it by its length; where it says nothing the road lies on a bank or a quay. Tall bridges get their real height.</summary>
public partial class RealCity
{
    /// <summary>Bridges that ships pass under: name of the road, the highest place in coordinates of the first map, height of the road there, how steep it climbs, how round the top is. The bridge to Coronado leaves 200 feet over the channel and climbs 4.67 %.</summary>
    static readonly (string Name, Vector2 Top, float High, float Grade, float Round)[] Tall = { ("Route 75", new(6050, 7300), 64.5f, 0.0467f, 5350) };

    /// <summary>Works out for every place on every road how low it may lie (Lb) and where it is a bank instead of a bridge (Fill).</summary>
    void Water()
    {
        int bridges = 0, banks = 0; float bank = 0; var said = new List<string>(); foreach (var g in _p.GroupBy(p => p.S))
        {
            var l = g.OrderBy(p => p.From).ToList(); var run = new List<(Pc p, int i)>(); foreach (var p in l) for (int i = 0; i < p.Y.Length; i++) { if (p.G[i] < W.Water - 0.4f) run.Add((p, i)); else End(); } End();
            void End()
            {
                if (run.Count == 0) return; var (p0, i0) = run[0]; var (p1, i1) = run[^1]; float len = p1.From + i1 * p1.Ds - p0.From - i0 * p0.Ds, deep = run.Min(r => r.p.G[r.i]); bool bridge = run.Exists(r => Near(r.p, r.i * r.p.Ds) > 0) || len > 220 && deep < -3;
                if (bridge) { bridges++; float room = Math.Clamp(1.5f + len * 0.02f, 2.4f, 8.5f); foreach (var (p, i) in run) p.Lb[i] = W.Water + room; } else { banks++; bank += len; foreach (var (p, i) in run) { p.Lb[i] = W.Water + 1.6f; p.Fill[i] = true; } if (len > 60) said.Add($"   {g.Key.T.Kind} {g.Key.Name} on a bank through {len:0} m of water at {p0.C.At(i0 * p0.Ds).Round()}, bed {deep:0.0} m"); } run.Clear();
            }
        }
        foreach (var p in _p) for (int i = 0; i < p.Y.Length; i++) p.Y[i] = Math.Max(p.G[i], p.Lb[i]);
        Say($"{bridges} bridges over water, {banks} roads on a bank beside or in it ({bank:0} m)"); foreach (var t in said.Take(20)) GD.Print(t); foreach (var t in Tall) High(t.Name, t.Top - new Vector2(W.TX, W.TZ) * W.Tile, t.High, t.Grade, t.Round);
    }
    bool Beach(Vector2 p) => Use(p) is >= 0 and var u && _zone[u] == 205;
    /// <summary>Nothing grows on the beaches.</summary>
    void Shore() { var gone = _c.Trees.RemoveWhere(new Rect2(0, 0, W.Size, W.Size), t => Beach(new Vector2(t.X, t.Z))); Say($"{gone.Count} bushes taken off the beaches"); }

    void High(string name, Vector2 top, float high, float grade, float round)
    {
        var near = _p.Where(p => p.S.Main && p.S.Name == name).Select(p => { float s = p.C.Closest(top, out float d); return (p, s, d); }).Where(q => q.d < 60).OrderBy(q => q.d).ToList(); if (near.Count == 0) return; var ways = new List<(Pc p, float s, float d)>(); foreach (var q in near) if (ways.TrueForAll(w => w.p.C.Dir(w.s).Dot(q.p.C.Dir(q.s)) < 0)) ways.Add(q);
        float level = round * grade; float H(float d) => d < level ? high - d * d / (2 * round) : high - level * level / (2 * round) - grade * (d - level); int n = 0; foreach (var (p0, s0, _) in ways) foreach (bool on in new[] { true, false })
        {
            var p = p0; float from = s0, gone = 0; for (int guard = 0; guard < 200 && p != null; guard++)
            {
                for (int i = 0; i < p.Y.Length; i++) { float s = i * p.Ds; if (p == p0 && (on ? s < s0 : s > s0)) continue; float h = H(gone + MathF.Abs(s - from)); if (h <= p.Lb[i]) continue; p.Lb[i] = h; p.Air[i] = true; p.Fill[i] = false; p.Y[i] = Math.Max(p.Y[i], h); n++; } gone += on ? p.C.Length - from : from; if (H(gone) < 0) break;
                var end = on ? p.B : p.A; var way = p.C.Dir(on ? p.C.Length : 0); p = end.L.Where(l => l.start == on && l.p != p && l.p.S.Main).Select(l => l.p).OrderByDescending(q => q.C.Dir(on ? 0 : q.C.Length).Dot(way)).FirstOrDefault(); if (p == null) break; from = on ? 0 : p.C.Length;
            }
        }
        Say($"{name}: {ways.Count} sides climb to {high:0} m at {top.Round()} ({n} points)");
    }
}
