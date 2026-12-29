using System;
using Godot;

namespace CityGame;

// Landmarks of San Diego: unique buildings (Core/Special.cs, group "Landmarks") drawn after the real ones, in their real size as far as lots of 8 m allow.
// Those that stand in the water have no Base: y = 0 is the quay, the water lies 1.5 to 4 m below it.
sealed partial class Lot
{
    // ------------------------------------------------------------ helpers

    static Mat Glow(uint c) => M(Tex.Plain, c).As(Kind.Lamp);
    /// <summary>A cone or a pointed roof on a round tower, with a ball on top.</summary>
    void Spire(float x, float z, float y, float h, float r, int seg, Mat m, Mat? ball = null) { Cyl(x, z, y, y + h, r, 0.06f, seg, m, false); if (ball is { } b) Dome(x, y + h, z, 0.35f, 1, 6, 3, b, -0.9f); Top = MathF.Max(Top, X.Origin.Y + y + h); }
    /// <summary>A round tower with floors of windows.</summary>
    void Drum(float x, float z, float r, float y, float fh, int floors, Mat wall, Fac f, Trim t, int n = 16) => Walls(Ngon(x, z, r, n, 0.5f), y, y + fh * floors, wall.Facade(f, t), FacadeStyles.BayWidth(f), floors);
    /// <summary>A row of columns from a to b.</summary>
    void Columns(Vector2 a, Vector2 b, int n, float y0, float y1, float r, Mat m) { for (int i = 0; i < n; i++) { var p = a.Lerp(b, n == 1 ? 0.5f : i / (float)(n - 1)); Cyl(p.X, p.Y, y0, y1, r, r * 0.88f, 8, m, false); } }
    void PalmRow(float x0, float z0, float x1, float z1, int n, float h) { for (int i = 0; i < n; i++) { float t = n == 1 ? 0.5f : i / (float)(n - 1); Palm(x0 + (x1 - x0) * t, z0 + (z1 - z0) * t, h + i * 7 % 3); } }
    /// <summary>A pier of planks or concrete on piles. y = 0 is what one walks on.</summary>
    void Jetty(float x0, float z0, float x1, float z1, Mat deck, Mat pile, float gap = 8) { Box(x0, -0.8f, z0, x1, 0.02f, z1, pile, Side.All, deck); for (float z = z0 + 1.5f; z < z1; z += gap) for (int k = 0; k < 2; k++) { float x = k == 0 ? x0 + 1 : x1 - 1; Cyl(x, z, -12, -0.8f, 0.45f, 0.45f, 6, pile, false); } }

    void Rnd3(float x, float y, float z, float r, Mat m) => Disc(x, z, y, r, 8, m);

    /// <summary>An upright plate across the building with a round hole: o is its convex outline as (z, y), starting at the outer foot and going up; the first rim edges get a face.</summary>
    void Fin(float x, float w, Vector2[] o, Vector2 c, float r, int rim, Mat m)
    {
        var lod = To; w /= 2; Vector3 V(float s, Vector2 p) => new(x + s, p.Y, p.X); for (int e = 0; e < rim; e++) Quad(V(-w, o[e]), V(w, o[e]), V(w, o[(e + 1) % o.Length]), V(-w, o[(e + 1) % o.Length]), m);
        for (int l = 0; l < 2; l++)
        {
            To = lod & (l == 0 ? Lod.Near : Lod.Far); if (To == 0) continue; int seg = l == 0 ? 16 : 6; var a = new System.Collections.Generic.List<float>(); for (int i = 0; i < seg; i++) a.Add(MathF.Tau * i / seg); foreach (var q in o) a.Add(Mathf.PosMod((q - c).Angle(), MathF.Tau)); a.Sort();
            Vector2 Edge(float t) { var d = Vector2.FromAngle(t); float best = 1e9f; for (int e = 0; e < o.Length; e++) { var p = o[e] - c; var s = o[(e + 1) % o.Length] - o[e]; float k = d.Cross(s); if (MathF.Abs(k) < 1e-5f) continue; float far = p.Cross(s) / k; if (far > 0) best = MathF.Min(best, far); } return c + d * best; }
            for (int i = 0; i < a.Count; i++) { float t0 = a[i], t1 = i + 1 < a.Count ? a[i + 1] : a[0] + MathF.Tau; if (t1 - t0 < 1e-3f) continue; Vector2 p = Edge(t0), q = Edge(t1), u = c + Vector2.FromAngle(t0) * r, v = c + Vector2.FromAngle(t1) * r; Quad(V(w, q), V(w, p), V(w, u), V(w, v), m); Quad(V(-w, p), V(-w, q), V(-w, v), V(-w, u), m); if (l == 0) Quad(V(w, u), V(-w, u), V(-w, v), V(w, v), m.Mul(0.86f)); }
        }
        To = lod;
    }
    /// <summary>A smooth curved sheet: f gives the place for u and v from 0 to 1, seen from the side where u runs to the right and v up. grid: cells of a facade. under: how light the other side is, 0 leaves it out.</summary>
    void Skin(Func<float, float, Vector3> f, int nu, int nv, Mat m, Vector2 grid = default, float under = 0)
    {
        for (int l = 0; l < 2; l++) for (int s = 0; s < (under > 0 ? 2 : 1); s++)
            {
                if ((To & (Lod)(1 << l)) == 0) continue; var buf = l == 0 ? Near : Far; int a = l == 0 ? nu : Math.Max(1, nu / 2), b = l == 0 ? nv : Math.Max(1, nv / 2), i0 = buf.Verts; var mm = s == 0 ? m : m.Mul(under);
                for (int j = 0; j <= b; j++) for (int i = 0; i <= a; i++) { float u = i / (float)a, v = j / (float)b; const float e = 0.02f; var n = (X.Basis * (f(u + e, v) - f(u - e, v)).Cross(f(u, v + e) - f(u, v - e))).Normalized(); if (s == 1) n = -n; var p = X * f(u, v); Vert(buf, p, n, AutoUv(p, n), new Vector2(u, v) * grid, mm, 1, 0); }
                for (int j = 0; j < b; j++) for (int i = 0; i < a; i++) { int k = i0 + j * (a + 1) + i, t = k + a + 1; if (s == 0) { buf.Tri(k, k + 1, t + 1); buf.Tri(k, t + 1, t); } else { buf.Tri(k, t + 1, k + 1); buf.Tri(k, t, t + 1); } }
            }
    }

}
