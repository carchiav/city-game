using System;
using System.Collections.Generic;
using Godot;

namespace CityGame;

/// <summary>
/// Two surfaces in exactly the same place flicker: the graphics card shows one or the other as the view moves. By day nobody notices, at dusk one
/// has lit windows and the other not. So whatever lies flat on something else is lifted by a finger's width, the smaller one on top.
/// </summary>
static class Stacks
{
    const float Same = 0.0041f, Lift = 0.015f, Least = 0.01f;
    struct Sheet { public int First, Count; public Vector3 N; public float D, Area; public Vector2 Lo, Hi; public float Up; }

    /// <summary>Lifts what lies on something else. Gives the area that would have flickered, in square metres.</summary>
    public static float Part(MeshBuf m, Action<Vector3, Vector3, float> tell = null)
    {
        if (m.Mute || m.Indices == 0) return 0; int tris = m.Indices / 3; var up = new int[m.Verts]; for (int i = 0; i < up.Length; i++) up[i] = i;
        int Root(int v) { while (up[v] != v) v = up[v] = up[up[v]]; return v; }
        for (int i = 0; i < m.Indices; i += 3) { int a = Root(m.I[i]), b = Root(m.I[i + 1]), c = Root(m.I[i + 2]); up[b] = a; up[Root(c)] = a; }

        // Triangles that share corners make one sheet. Only flat ones count.
        var of = new int[m.Verts]; Array.Fill(of, -1); var list = new List<Sheet>(tris / 2); var next = new int[tris]; var last = new List<int>();
        for (int t = 0; t < tris; t++)
        {
            int v = m.I[t * 3], r = Root(v), s = of[r]; if (s < 0) { of[r] = s = list.Count; list.Add(new Sheet { First = t, N = m.N[v], D = m.N[v].Dot(m.P[v]), Lo = new Vector2(1e9f, 1e9f), Hi = new Vector2(-1e9f, -1e9f) }); last.Add(t); } else { next[last[s]] = t + 1; last[s] = t; }
            var sh = list[s]; sh.Count++; Vector3 A = m.P[v], B = m.P[m.I[t * 3 + 1]], C = m.P[m.I[t * 3 + 2]]; sh.Area += (B - A).Cross(C - A).Length() / 2;
            for (int k = 0; k < 3; k++) { int q = m.I[t * 3 + k]; if (MathF.Abs(sh.N.Dot(m.P[q]) - sh.D) > 0.002f || sh.N.Dot(m.N[q]) < 0.9999f) sh.Area = float.NaN; var f = Flat(m.P[q], sh.N); sh.Lo = sh.Lo.Min(f); sh.Hi = sh.Hi.Max(f); }
            list[s] = sh;
        }

        // Sheets that face the same way, in the order of how far out they are.
        var ways = new Dictionary<(int, int, int), List<int>>(); for (int i = 0; i < list.Count; i++) { var n = list[i].N; if (!(list[i].Area > Least)) continue; var key = ((int)MathF.Round(n.X * 200), (int)MathF.Round(n.Y * 200), (int)MathF.Round(n.Z * 200)); if (!ways.TryGetValue(key, out var w)) ways[key] = w = new(); w.Add(i); }
        float found = 0; bool moved = false; var put = new float[list.Count];
        foreach (var w in ways.Values)
        {
            if (w.Count < 2) continue; w.Sort((a, b) => { int c = list[a].D.CompareTo(list[b].D); return c != 0 ? c : a.CompareTo(b); });
            for (int i = 0; i < w.Count;) { int j = i + 1; while (j < w.Count && list[w[j]].D - list[w[i]].D < 0.0015f) j++; /* drawn a little higher on purpose stays higher */ if (j - i > 1) w.Sort(i, j - i, Comparer<int>.Create((a, b) => { float x = MathF.Round(list[a].Area, 1), y = MathF.Round(list[b].Area, 1); return x != y ? y.CompareTo(x) : a.CompareTo(b); })); i = j; }
            // From the inside out: each one keeps its distance to everything below it that it covers.
            for (int i = 0; i < w.Count; i++)
            {
                var b = list[w[i]]; float at = b.D; for (int j = i - 1; j >= 0; j--)
                {
                    var a = list[w[j]]; float gap = b.D - a.D; if (gap > 0.12f) break; bool same = gap < Same; float need = put[w[j]] + (same ? Lift : MathF.Min(Lift, gap)); if (need <= at + 1e-5f && !same) continue;
                    float wide = MathF.Min(a.Hi.X, b.Hi.X) - MathF.Max(a.Lo.X, b.Lo.X), high = MathF.Min(a.Hi.Y, b.Hi.Y) - MathF.Max(a.Lo.Y, b.Lo.Y); if (wide < 0.02f || high < 0.02f || wide * high < Least) continue;
                    float both = 0; for (int t = a.First; t >= 0; t = next[t] - 1) for (int u = b.First; u >= 0; u = next[u] - 1) both += Common(m, t, u, a.N); if (both < Least) continue;
                    if (same) { found += both; tell?.Invoke((m.P[m.I[a.First * 3]] + m.P[m.I[b.First * 3]]) / 2, a.N, both); } at = MathF.Max(at, need);
                }
                put[w[i]] = at; if (at > b.D) { b.Up = at - b.D; list[w[i]] = b; moved = true; }
            }
        }
        if (moved) for (int v = 0; v < m.Verts; v++) { int s = of[Root(v)]; if (s >= 0 && list[s].Up > 0) m.P[v] += list[s].N * list[s].Up; }        return found;
    }

    /// <summary>A point on its sheet, seen from the front.</summary>
    static Vector2 Flat(Vector3 p, Vector3 n) { float x = MathF.Abs(n.X), y = MathF.Abs(n.Y), z = MathF.Abs(n.Z); return y >= x && y >= z ? new Vector2(p.X, p.Z) : x >= z ? new Vector2(p.Z, p.Y) : new Vector2(p.X, p.Y); }

    /// <summary>Area that two triangles in one plane share.</summary>
    static float Common(MeshBuf m, int t, int u, Vector3 n)
    {
        Span<Vector2> a = stackalloc Vector2[10], b = stackalloc Vector2[10]; Span<Vector2> q = stackalloc Vector2[3]; for (int k = 0; k < 3; k++) { a[k] = Flat(m.P[m.I[t * 3 + k]], n); q[k] = Flat(m.P[m.I[u * 3 + k]], n); }
        int c = 3; float turn = (q[1] - q[0]).Cross(q[2] - q[0]); if (MathF.Abs(turn) < 1e-6f) return 0;
        for (int e = 0; e < 3 && c > 2; e++)
        {
            Vector2 o = q[e], d = q[(e + 1) % 3] - o; int into = 0; for (int i = 0; i < c; i++) { var p = a[i]; var r = a[(i + 1) % c]; float sp = d.Cross(p - o) * turn, sr = d.Cross(r - o) * turn; if (sp >= 0) b[into++] = p; if (sp >= 0 != sr >= 0) b[into++] = p + (r - p) * (sp / (sp - sr)); }
            c = into; for (int i = 0; i < c; i++) a[i] = b[i];
        }
        float s = 0; for (int i = 1; i + 1 < c; i++) s += (a[i] - a[0]).Cross(a[i + 1] - a[0]); s = MathF.Abs(s) / 2; float g = Flat3(n); return g > 0.1f ? s / g : 0;
    }
    static float Flat3(Vector3 n) => MathF.Max(MathF.Abs(n.X), MathF.Max(MathF.Abs(n.Y), MathF.Abs(n.Z)));
}
