using System;
using System.Collections.Generic;
using Godot;

namespace CityGame;

// Parks, squares and sports grounds. All ground surfaces bend with the lot.
sealed partial class Lot
{
    static readonly Mat Sandy = M(Tex.Gravel, 0xB5A586), Paving = M(Tex.Paver, 0xA9A393), Boards = M(Tex.Plank, 0x9A7B56);

    // ------------------------------------------------------------ shapes

    /// <summary>Point on a smooth curve through the given points; t runs from 0 to the number of segments.</summary>
    static Vector2 Curve(Vector2[] p, float t)
    {
        int i = Math.Clamp((int)t, 0, p.Length - 2); float f = t - i; Vector2 a = p[Math.Max(0, i - 1)], b = p[i], c = p[i + 1], d = p[Math.Min(p.Length - 1, i + 2)];
        return p.Length == 2 ? b.Lerp(c, f) : 0.5f * (2 * b + (c - a) * f + (2 * a - 5 * b + 4 * c - d) * f * f + (3 * b - a - 3 * c + d) * f * f * f);
    }
    /// <summary>Path of even width along a smooth curve. closed: joins the last point to the first.</summary>
    void Ribbon(Vector2[] p, float w, Mat m, float y, bool closed = false)
    {
        if (w > 1.7f) Wander(p, closed); if (closed) { var q = new Vector2[p.Length + 1]; p.CopyTo(q, 0); q[^1] = p[0]; p = q; }
        int seg = p.Length - 1; var n = Vector3.Up; const float e = 0.05f;
        for (int l = 0; l < 2; l++)
        {
            if ((To & (Lod)(1 << l)) == 0) continue;
            var buf = l == 0 ? Near : Far; int k = seg == 1 ? 1 : l == 0 ? seg * 6 : seg, i0 = buf.Verts;
            for (int i = 0; i <= k; i++)
            {
                float t = (float)i * seg / k; var c = Curve(p, t); var d = Curve(p, MathF.Min(seg, t + e)) - Curve(p, MathF.Max(0, t - e));
                if (closed && (i == 0 || i == k)) d = Curve(p, e) - Curve(p, seg - e);
                d = d.Normalized(); var r = new Vector2(-d.Y, d.X) * w / 2;
                Vert(buf, X * new Vector3(c.X + r.X, y, c.Y + r.Y), n, new Vector2(c.X + r.X, -c.Y - r.Y), default, m, 1, 0); Vert(buf, X * new Vector3(c.X - r.X, y, c.Y - r.Y), n, new Vector2(c.X - r.X, -c.Y + r.Y), default, m, 1, 0);
            }
            for (int i = 0; i < k; i++) { int a = i0 + i * 2; buf.Tri(a, a + 2, a + 3); buf.Tri(a, a + 3, a + 1); }
        }
    }
    /// <summary>Soft-edged patch: ponds, beds, worn ground.</summary>
    void Blob(float cx, float cz, float rx, float rz, float y, Mat m, float rough = 0.12f, float seed = 1)
    {
        for (int l = 0; l < 2; l++)
        {
            if ((To & (Lod)(1 << l)) == 0) continue;
            var buf = l == 0 ? Near : Far; int n = l == 0 ? 32 : 10, i0 = buf.Verts; Vert(buf, X * new Vector3(cx, y, cz), Vector3.Up, new Vector2(cx, -cz), default, m, 1, 0);
            for (int i = 0; i <= n; i++) { var p = BlobEdge(cx, cz, rx, rz, i * MathF.Tau / n, rough, seed); Vert(buf, X * new Vector3(p.X, y, p.Y), Vector3.Up, new Vector2(p.X, -p.Y), default, m, 1, 0); }
            for (int i = 0; i < n; i++) buf.Tri(i0, i0 + 1 + i, i0 + 2 + i);
        }
    }
    static Vector2 BlobEdge(float cx, float cz, float rx, float rz, float a, float rough, float seed)
    {
        float k = 1 + rough * (MathF.Sin(a * 2 + seed) * 0.5f + MathF.Sin(a * 3 + seed * 2.3f) * 0.5f); return new(cx + MathF.Sin(a) * rx * k, cz + MathF.Cos(a) * rz * k);
    }

    /// <summary>Pond with a stone edge, reeds and a few boulders.</summary>
    void PondAt(float cx, float cz, float rx, float rz, float seed)
    {
        Blob(cx, cz, rx + 0.9f, rz + 0.9f, 0.09f, M(Tex.Soil, 0x5E5240), 0.12f, seed); Blob(cx, cz, rx, rz, 0.1f, Pond, 0.12f, seed); var s = Save(); To &= Lod.Near; _prop = true;
        for (int i = 0; i < 26; i++)
        {
            float a = i * MathF.Tau / 26 + R.F(-0.08f, 0.08f); var p = BlobEdge(cx, cz, rx + 0.3f, rz + 0.3f, a, 0.12f, seed); Push(p.X, 0, p.Y, R.F(0, 90));
            if (i % 5 < 2) for (int k = 0; k < 5; k++) { float x = R.F(-0.5f, 0.5f), z = R.F(-0.4f, 0.4f), h = R.F(0.7f, 1.5f); Tri(new(x - 0.06f, 0.05f, z), new(x + 0.06f, 0.05f, z), new(x + 0.1f, h, z), M(Tex.Leaves, 0x6B7A3C)); Tri(new(x + 0.06f, 0.05f, z), new(x - 0.06f, 0.05f, z), new(x + 0.1f, h, z), M(Tex.Leaves, 0x5A6A34)); }
            else Dome(0, -0.05f, 0, R.F(0.3f, 0.65f), R.F(0.5f, 0.8f), 6, 2, M(Tex.Stone, 0x9A9488));
            Pop();
        }
        Load(s);
    }
    /// <summary>Round flower bed with a stone rim and massed planting.</summary>
    void FlowerBed(float x, float z, float r, uint col)
    {
        var s = Save(); Rigid(x, z); Disc(x, z, 0.1f, r, 12, Bark); To &= Lod.Near; _prop = true; var rim = M(Tex.Ashlar, 0xB5AC98); Cyl(x, z, 0.02f, 0.2f, r + 0.12f, r + 0.12f, 20, rim, false); Ring(x, z, 0.2f, r - 0.06f, r + 0.12f, 20, rim);
        int n = (int)(r * r * 4.5f); for (int i = 0; i < n; i++) { float a = i * 2.4f, q = MathF.Sqrt((i + 0.5f) / n) * (r - 0.35f); Push(x + MathF.Sin(a) * q, 0.1f, z + MathF.Cos(a) * q, R.F(0, 60)); Dome(0, 0, 0, 0.32f, 1.1f, 6, 2, M(Tex.Leaves, i % 4 == 0 ? 0x5A6E34u : col)); Pop(); } Load(s);
    }
    /// <summary>Boundary of low railings with an opening (x range) at the front.</summary>
    void ParkRail(float gap0, float gap1, float h = 1.1f, bool back = true, uint col = 0x2C3A34)
    {
        const float e = 0.4f; FenceSteel(-hw + e, hd - e, gap0, hd - e, h, col, 0.42f); FenceSteel(gap1, hd - e, hw - e, hd - e, h, col, 0.42f); FenceSteel(-hw + e, hd - e, -hw + e, -hd + e, h, col, 0.42f); FenceSteel(hw - e, -hd + e, hw - e, hd - e, h, col, 0.42f); if (back) FenceSteel(-hw + e, -hd + e, hw - e, -hd + e, h, col, 0.42f);
    }
    void PicnicTable(float x, float z, float yaw) => Prop(x, z, yaw, () =>
    {
        BoxC(0, 0.72f, 0, 1.8f, 0.06f, 0.8f, Timber, Side.All); for (int k = -1; k <= 1; k += 2) { BoxC(0, 0.42f, k * 0.7f, 1.8f, 0.05f, 0.28f, Timber, Side.All); for (int q = -1; q <= 1; q += 2) Bar(new(q * 0.65f, 0, k * 0.75f), new(q * 0.65f, 0.72f, k * 0.2f), 0.08f, 0.08f, DarkTimber); Sit(-0.33f, k * 0.71f, k > 0 ? 180 : 0, k > 0); Sit(0.33f, k * 0.71f, k > 0 ? 180 : 0, true); }
    });
    void SignBoard(string word, float x, float z, float yaw, uint col = 0x5A4430) => Prop(x, z, yaw, () =>
    {
        for (int k = -1; k <= 1; k += 2) BoxC(k * 1.15f, 0, 0, 0.16f, 1.7f, 0.16f, DarkTimber); BoxC(0, 0.95f, 0, 2.3f, 0.62f, 0.08f, M(Tex.Plank, col), Side.All);
        for (int k = 0; k < 2; k++) { Push(0, 0, 0, k * 180); Push(0, 0, 0.04f); Sign(word, 0, 1.25f, 2.2f, 0.56f, 0.02f, col, Trim.Cream, false, false); Pop(); Pop(); }
    });
    /// <summary>Open pavilion with a hipped roof.</summary>
    void Pavilion4(float x, float z, float w, float d, uint roof)
    {
        var s = Save(); Rigid(x, z); Push(x, 0, z); Box(-w / 2, 0, -d / 2, w / 2, 0.18f, d / 2, Conc, Side.NoBottom, Slabs); HipRoof(-w / 2, w / 2, -d / 2, d / 2, 2.9f, 0.55f, M(Tex.Shingle, roof), White, 0.5f, false); To &= Lod.Near; Cap(Rect(-w / 2, -d / 2, w / 2, d / 2), 2.88f, Timber, true);
        int nx = Math.Max(1, (int)(w / 3)), nz = Math.Max(1, (int)(d / 3)); for (int i = 0; i <= nx; i++) for (int k = -1; k <= 1; k += 2) BoxC(-w / 2 + 0.2f + i * (w - 0.4f) / nx, 0.18f, k * (d / 2 - 0.2f), 0.2f, 2.7f, 0.2f, White, Side.Ring); for (int i = 1; i < nz; i++) for (int k = -1; k <= 1; k += 2) BoxC(k * (w / 2 - 0.2f), 0.18f, -d / 2 + 0.2f + i * (d - 0.4f) / nz, 0.2f, 2.7f, 0.2f, White, Side.Ring); Pop(); Load(s);
    }
    /// <summary>Trees at random with a minimum spacing, only where free says so.</summary>
    void Woods(int n, float x0, float z0, float x1, float z1, float hMin, float hMax, float gap, Func<float, float, bool> free)
    {
        var at = new List<Vector2>(); for (int i = 0; i < n * 6 && at.Count < n; i++)
        {
            var p = new Vector2(R.F(x0, x1), R.F(z0, z1)); if (!free(p.X, p.Y)) continue; bool ok = true; foreach (var q in at) if ((q - p).LengthSquared() < gap * gap) { ok = false; break; }
            if (ok) { at.Add(p); Tree(p.X, p.Y, hMin, hMax); }
        }
    }
    /// <summary>Distance from a point to a curved path.</summary>
    static float PathDist(Vector2[] p, float x, float z, bool closed = false)
    {
        float best = 1e9f; int n = (p.Length - 1) * 5; var at = new Vector2(x, z); for (int i = 0; i <= n; i++) best = MathF.Min(best, (Curve(p, (float)i * (p.Length - 1) / n) - at).LengthSquared());
        if (closed) for (int i = 1; i < 5; i++) best = MathF.Min(best, (p[^1].Lerp(p[0], i / 5f) - at).LengthSquared()); return MathF.Sqrt(best);
    }

    /// <summary>Tennis court (long axis z) with its markings and net, or a basketball court with two hoops.</summary>
    void Court(float cx, float cz, float yaw, float scale, bool basket, uint inner = 0x3E6A8A, uint outer = 0x4E7050)
    {
        Push(cx, 0, cz, yaw); float w = (basket ? 15f : 10.97f) * scale, l = (basket ? 28f : 23.77f) * scale, run = basket ? 0.7f : 1.3f; Pave(-w / 2 - run, -l / 2 - run * 1.5f, w / 2 + run, l / 2 + run * 1.5f, M(Tex.Asphalt, outer), 0.085f); Pave(-w / 2, -l / 2, w / 2, l / 2, M(Tex.Asphalt, inner), 0.092f); var s = To; To &= Lod.Near; const uint c = 0xD6D6D2; var white = M(Tex.Plain, c); Frame(-w / 2, -l / 2, w / 2, l / 2);
        if (!basket)
        {
            float sx = 4.115f * scale, sv = 6.4f * scale; Line(-sx, -l / 2, -sx, l / 2); Line(sx, -l / 2, sx, l / 2); Line(-sx, -sv, sx, -sv); Line(-sx, sv, sx, sv); Line(0, -sv, 0, sv); Line(0, l / 2 - 0.3f, 0, l / 2); Line(0, -l / 2, 0, -l / 2 + 0.3f);
            float q = w / 2 + 0.5f; var net = M(Tex.Plain, 0x3A4044); for (int k = -1; k <= 1; k += 2) Cyl(k * q, 0, 0, 1.07f, 0.06f, 0.06f, 6, DarkSteel); Quad(new(-q, 0.1f, 0.01f), new(q, 0.1f, 0.01f), new(q, 0.98f, 0.01f), new(-q, 0.98f, 0.01f), net); Quad(new(q, 0.1f, -0.01f), new(-q, 0.1f, -0.01f), new(-q, 0.98f, -0.01f), new(q, 0.98f, -0.01f), net); Box(-q, 0.95f, -0.03f, q, 1.02f, 0.03f, White, Side.All);
        }
        else
        {
            Line(-w / 2, 0, w / 2, 0); Ring(0, 0, 0.105f, 1.8f * scale - 0.05f, 1.8f * scale + 0.05f, 20, white);
            for (int e = -1; e <= 1; e += 2)
            {
                float zz = e * l / 2, key = 2.45f * scale, zk = zz - e * 5.8f * scale, from = e > 0 ? MathF.PI / 2 : -MathF.PI / 2; Pave(-key, MathF.Min(zz, zk), key, MathF.Max(zz, zk), M(Tex.Asphalt, 0x9A5440), 0.098f); Frame(-key, zk, key, zz); Ring(0, zk, 0.106f, 1.8f * scale - 0.05f, 1.8f * scale + 0.05f, 16, white, from, MathF.PI); Ring(0, zz - e * 1.575f * scale, 0.106f, 6.75f * scale - 0.05f, 6.75f * scale + 0.05f, 20, white, from, MathF.PI);
                Push(0, 0, zz + e * 0.35f, e > 0 ? 180 : 0); BoxC(0, 0, 0, 0.22f, 3.3f, 0.22f, DarkSteel, Side.Ring); Bar(new(0, 3.2f, 0), new(0, 3.4f, 1.2f), 0.14f, 0.14f, DarkSteel); BoxC(0, 2.9f, 1.25f, 1.8f, 1.05f, 0.05f, White, Side.All); Box(-0.3f, 3.0f, 1.28f, 0.3f, 3.05f, 1.29f, M(Tex.Plain, 0xB0382C), Side.Front); Ring(0, 1.55f, 3.05f, 0.2f, 0.25f, 12, M(Tex.Plain, 0xC96A24)); Cyl(0, 1.55f, 2.65f, 3.05f, 0.13f, 0.23f, 8, OffWhite, false); Pop();
            }
        }
        To = s; Pop();
    }
    /// <summary>Tall mesh fence on posts around a court area.</summary>
    void CourtFence(float x0, float z0, float x1, float z1, float h, float gate = 1.6f)
    {
        const uint c = 0x3E5A48; float gx = (x0 + x1) / 2; FenceSteel(x0, z1, gx - gate / 2, z1, h, c, 0.36f); FenceSteel(gx + gate / 2, z1, x1, z1, h, c, 0.36f); FenceSteel(x0, z0, x1, z0, h, c, 0.36f); FenceSteel(x0, z1, x0, z0, h, c, 0.36f); FenceSteel(x1, z0, x1, z1, h, c, 0.36f);
    }

    // ------------------------------------------------------------ neighbourhood parks

    void SmallPark()
    {
        Base(Lawn, 0x7E7A70); int v = Var; var path = v == 1 ? Paving : Sandy; Ribbon(new Vector2[] { new(-4, hd), new(-3.4f, 6), new(-7.6f, 0), new(-3.4f, -6), new(-4.5f, -hd) }, 2f, path, 0.082f); Ribbon(new Vector2[] { new(4, hd), new(3.4f, 6), new(7.6f, 0), new(3.4f, -6), new(4.5f, -hd) }, 2f, path, 0.083f); Ribbon(new Vector2[] { new(-hw, 1), new(-7.6f, 0) }, 1.8f, path, 0.0835f); Ribbon(new Vector2[] { new(7.6f, 0), new(hw, -1) }, 1.8f, path, 0.0836f); Rigid(0, 0); Disc(0, 0, 0.088f, 4.6f, 28, path); Warped();
        if (v == 0) Prop(0, 0, 0, () => Fountain(2.1f));
        else if (v == 1) { FlowerBed(0, 0, 2.2f, 0xA8506A); Prop(0, 0, 0, () => { var st = M(Tex.Ashlar, 0xB5AC98); BoxC(0, 0, 0, 1f, 1.5f, 1f, st); BoxC(0, 1.5f, 0, 1.3f, 0.15f, 1.3f, st, Side.All); Dome(0, 1.75f, 0, 0.5f, 1, 14, 6, M(Tex.Plain, 0x4E6A5E), -1.2f); }); }
        else { Rigid(0, 0); Gazebo(0, 0, 2.6f, 0x4A5350); Warped(); }
        for (int i = 0; i < 4; i++) { float a = MathF.PI / 4 + i * MathF.PI / 2; Bench(MathF.Sin(a) * 3.7f, MathF.Cos(a) * 3.7f, Mathf.RadToDeg(a) + 180); LampPost(MathF.Sin(a) * 5.4f, MathF.Cos(a) * 5.4f, 3.6f); }
        FlowerBed(0, 8.6f, 1.3f, 0xC9A04A); FlowerBed(0, -8.6f, 1.3f, 0x8A5A9A); foreach (var (x, z) in new[] { (-9.6f, 8.8f), (9.6f, 8.6f), (-9.8f, -8.8f), (9.4f, -9f), (-10f, 4.6f), (10.2f, -4.8f) }) Tree(x, z, 7, 11); Bin(-2.4f, 9.6f); Shrub(-10.6f, 3f, 0.6f, 0.8f); ParkRail(-6, 6, 0.9f, false); Hedge(-hw + 0.9f, -hd + 0.8f, -6.4f, -hd + 0.8f, 0.7f, 0.9f); Hedge(6.4f, -hd + 0.8f, hw - 0.9f, -hd + 0.8f, 0.7f, 0.9f);
    }

    void Playground()
    {
        Base(Lawn, 0x7E7A70); int v = Var; Ribbon(new Vector2[] { new(0, hd), new(0, 7.4f) }, 2.4f, Paving, 0.082f); Pave(-10, 5.6f, 10, 7.6f, Paving, 0.083f); PlaySet(v == 1 ? 2 : -2, -1.4f, true); float bx = v == 1 ? -8.6f : 8.8f; // sand pit beside the play set
        Rigid(bx, -4); Disc(bx, -4, 0.095f, 2.1f, 18, M(Tex.Gravel, 0xD0BC8E)); var s = Save(); To &= Lod.Near; Cyl(bx, -4, 0, 0.32f, 2.25f, 2.25f, 18, Timber, false); Ring(bx, -4, 0.32f, 2.05f, 2.25f, 18, Timber); Load(s); Warped();
        Prop(bx, 1.6f, 15, () => { Cyl(0, 0, 0, 0.18f, 1.3f, 1.3f, 16, M(Tex.Plain, 0x2D6A9A), true, M(Tex.Plain, 0xD9A82E)); for (int i = 0; i < 6; i++) { float a = i * MathF.Tau / 6; Bar(new(MathF.Sin(a) * 1.1f, 0.18f, MathF.Cos(a) * 1.1f), new(MathF.Sin(a) * 0.5f, 0.95f, MathF.Cos(a) * 0.5f), 0.05f, 0.05f, M(Tex.Plain, 0xB0382C)); } Cyl(0, 0, 0.18f, 0.95f, 0.05f, 0.05f, 6, Steel, false); });
        for (int i = 0; i < 3; i++) Bench(-6 + i * 4.2f + (i == 2 ? 2 : 0), 8.3f, 180); PicnicTable(-7.4f, 9.9f, 10); PicnicTable(7.6f, 9.9f, -8); Bin(3.2f, 8.2f); ParkRail(-1.4f, 1.4f, 1.1f, true, 0x2F6A4A); LampPost(-10, 8, 3.8f); LampPost(10, 8, 3.8f); foreach (var (x, z) in new[] { (-10.4f, -10.4f), (0f, -10.6f), (10.4f, -10f), (-10.8f, 3.4f), (10.6f, 10.4f), (-4.6f, 10.6f) }) Tree(x, z, 6, 10); Shrub(-10.6f, -5, 0.6f, 0.8f); Shrub(-10.8f, -3.6f, 0.5f, 0.6f, 0x8A5A6A);
    }

    void LargePark()
    {
        Base(Lawn, 0x7E7A70); int v = Var; float f = v == 1 ? -1 : 1; Vector2 P(float x, float z) => new(x * f, z); var path = v == 2 ? Paving : Sandy;
        var loop = new[] { P(0, 40), P(26, 36), P(39, 18), P(36, -10), P(38, -32), P(14, -40), P(-14, -36), P(-38, -38), P(-40, -10), P(-36, 14), P(-28, 34) }; var a1 = new[] { P(0, hd), P(0, 40), P(-3, 24), P(4, 8), P(2, -6), P(-6, -20), P(-14, -36), P(-14, -hd) }; var a2 = new[] { P(-hw, 2), P(-38, 2), P(-22, 8), P(4, 8), P(22, 12), P(39, 10), P(hw, 6) };
        Ribbon(loop, 3f, path, 0.082f, true); Ribbon(a1, 3f, path, 0.084f); Ribbon(a2, 2.6f, path, 0.0845f); PondAt(20 * f, -14, 14, 13, 2 + v); float Away(float x, float z, Vector2 c) => (new Vector2(x, z) - c).Length();
        bool Free(float x, float z) => MathF.Abs(x) < hw - 1.5f && MathF.Abs(z) < hd - 1.5f && Away(x, z, P(20, -14)) > 17 && Away(x, z, P(-18, -10)) > 11 && Away(x, z, P(-16, 23)) > 7 && Away(x, z, P(20, 24)) > 9.5f && PathDist(a1, x, z) > 3 && PathDist(a2, x, z) > 3 && PathDist(loop, x, z, true) > 3;
        Rigid(-16 * f, 23); Gazebo(-16 * f, 23, 4f, 0x4A5350); Warped(); Ribbon(new[] { P(-3, 24), P(-12, 23) }, 2.2f, path, 0.083f); PlaySet(20 * f, 25, true); Ribbon(new[] { P(21, 13), P(21, 20) }, 2f, path, 0.083f); FootBridge(20 * f, -14, 90, 30); Ribbon(new[] { P(2, -10), P(5, -14) }, 2.2f, path, 0.0835f); Ribbon(new[] { P(35, -14), P(37, -14) }, 2.2f, path, 0.0835f);
        for (int i = 0; i < 6; i++) { float q = (i + 0.5f) * MathF.Tau / 6; FlowerBed(4 * f + MathF.Sin(q) * 6.6f, 8 + MathF.Cos(q) * 6.2f, 1.2f, i % 2 == 0 ? 0x9A5A6Au : 0xC9A04Au); } Rigid(4 * f, 8); Disc(4 * f, 8, 0.09f, 4.4f, 26, Paving); Warped(); Prop(4 * f, 8, 0, () => Fountain(2.6f));
        for (int i = 0; i < 16; i++) { float t = i * 10f / 16; var c = Curve(loop, t); var d = (Curve(loop, t + 0.05f) - c).Normalized(); var r = new Vector2(-d.Y, d.X); if (i % 2 == 0) LampPost(c.X + r.X * 2, c.Y + r.Y * 2, 3.8f); else Bench(c.X - r.X * 2.1f, c.Y - r.Y * 2.1f, Mathf.RadToDeg(MathF.Atan2(r.X, r.Y))); }
        for (int i = 0; i < 5; i++) { var c = Curve(a1, 1.3f + i); LampPost(c.X + 2.1f, c.Y, 3.8f); } for (int i = 0; i < 4; i++) PicnicTable((-26 + i * 5f) * f, -16 + i % 2 * 5, i * 40); Woods(95, -hw + 2, -hd + 2, hw - 2, hd - 2, 8, 15, 4.6f, Free); for (int i = 0; i < 24; i++) { float x = R.F(-hw + 3, hw - 3), z = R.F(-hd + 3, hd - 3); if (Free(x, z)) Shrub(x, z, R.F(0.6f, 1.1f), R.F(0.7f, 1.2f)); }
        for (int s = -1; s <= 1; s += 2) { GardenWall(s * 3.4f, hd - 0.6f, s * (hw - 0.4f), hd - 0.6f, 0.6f, M(Tex.Stone, 0x9C9384), Conc); FenceSteel(s < 0 ? -hw + 0.4f : 3.4f, hd - 0.6f, s < 0 ? -3.4f : hw - 0.4f, hd - 0.6f, 1.5f, 0x2C3A34, 0.6f); Prop(s * 3.2f, hd - 0.7f, 0, () => { var st = M(Tex.Stone, 0x9C9384); BoxC(0, 0, 0, 0.9f, 2.6f, 0.9f, st); BoxC(0, 2.6f, 0, 1.15f, 0.2f, 1.15f, Conc, Side.All); Dome(0, 2.8f, 0, 0.32f, 1, 8, 3, LampGlow); }); }
    }
    /// <summary>Low arched footbridge, walked along local z.</summary>
    void FootBridge(float x, float z, float yaw, float len)
    {
        var s = Save(); Rigid(x, z); Push(x, 0, z, yaw); const float w = 2.4f, rise = 1.5f; int n = To.HasFlag(Lod.Near) ? 14 : 4; float Y(int i) => 0.1f + rise * MathF.Sin(MathF.PI * i / n);
        for (int i = 0; i < n; i++)
        {
            float a = -len / 2 + i * len / n, b = a + len / n; To = s.Item5; Quad(new(-w / 2, Y(i + 1), b), new(w / 2, Y(i + 1), b), new(w / 2, Y(i), a), new(-w / 2, Y(i), a), Boards); To &= Lod.Near;
            for (int k = -1; k <= 1; k += 2) { float q = k * w / 2; Bar(new(q, Y(i) - 0.14f, a), new(q, Y(i + 1) - 0.14f, b), 0.16f, 0.34f, DarkTimber); Bar(new(q, Y(i) + 1f, a), new(q, Y(i + 1) + 1f, b), 0.1f, 0.1f, DarkTimber); Bar(new(q, Y(i) + 0.5f, a), new(q, Y(i + 1) + 0.5f, b), 0.05f, 0.05f, DarkTimber); BoxC(q, 0, a, 0.14f, Y(i) + 1.05f, 0.14f, DarkTimber, Side.Open); }
        }
        Pop(); Load(s);
    }

    void Plaza()
    {
        int v = Var; var stone = M(Tex.Ashlar, v == 1 ? 0xB0A48Eu : 0x9E9A90u); Base(stone, 0x86827A); var dark = M(Tex.Cobble, 0x6E6C68); for (int i = -2; i <= 2; i++) { Pave(i * 8 - 0.35f, -hd, i * 8 + 0.35f, hd, dark, 0.075f); Pave(-hw, i * 8 - 0.35f, hw, i * 8 + 0.35f, dark, 0.0755f); } Rigid(0, 0); Disc(0, 0, 0.08f, 8.6f, 36, dark); Disc(0, 0, 0.085f, 7.8f, 36, M(Tex.Ashlar, 0xBDB5A2)); Warped();
        if (v == 0) Prop(0, 0, 0, () => Fountain(4.6f));
        else if (v == 1) Prop(0, 0, 0, () => { var st = M(Tex.Ashlar, 0xBDB39E); for (int i = 0; i < 3; i++) BoxC(0, i * 0.3f, 0, 6 - i * 1.2f, 0.3f, 6 - i * 1.2f, st); BoxC(0, 0.9f, 0, 2.2f, 2.4f, 2.2f, st); BoxC(0, 3.3f, 0, 2.7f, 0.3f, 2.7f, st, Side.All); Lathe(0, 0, stackalloc Vector2[] { new(3.6f, 0.8f), new(11f, 0.6f), new(11.2f, 0.95f), new(11.8f, 0.95f) }, 14, st); Dome(0, 11.8f, 0, 0.7f, 1.1f, 12, 5, M(Tex.Plain, 0xC9A24A), -0.6f); });
        else { for (int i = 0; i < 24; i++) { float a = i * MathF.Tau / 24, h = 1.5f + 0.4f * (i % 2); Prop(MathF.Sin(a) * 5, MathF.Cos(a) * 5, 0, () => { Cyl(0, 0, 0, 0.05f, 0.16f, 0.16f, 8, DarkSteel); Cyl(0, 0, 0.05f, h, 0.04f, 0.08f, 5, M(Tex.Plain, 0xC9DDE4), false); }); } Rigid(0, 0); Disc(0, 0, 0.092f, 5.8f, 28, M(Tex.Plain, 0x5E7A84).As(Kind.Water)); Warped(); }
        for (int k = 0; k < 4; k++)
        {
            float sx = k % 2 * 2 - 1, sz = k / 2 * 2 - 1; for (int i = 0; i < 2; i++) { float x = sx * (12 + i * 4.6f), z = sz * (i == 0 ? 15.6f : 12f); Prop(x, z, 0, () => { BoxC(0, 0, 0, 2.6f, 0.5f, 2.6f, M(Tex.Ashlar, 0xB5AC98), Side.NoBottom, Bark); BoxC(0, 0.5f, 1.1f, 2.7f, 0.08f, 0.5f, Timber, Side.All); BoxC(0, 0.5f, -1.1f, 2.7f, 0.08f, 0.5f, Timber, Side.All); }); Tree(x, z, 7, 10); }
            LampPost(sx * 10, sz * 10, 4.6f, true); Bench(sx * 9.6f, sz * 4, sx * -90); Bench(sx * 4, sz * 9.6f, sz > 0 ? 180 : 0);
        }
        Prop(-14.5f, 1, 90, () => { BoxC(0, 0, 0, 4f, 2.7f, 2.6f, M(Tex.Plank, 0x3E5A48, true)); BoxC(0, 2.7f, 0, 4.6f, 0.2f, 3.2f, DarkSteel, Side.All); Push(0, 0, 1.3f); Pane(-1.6f, 1.05f, 1.6f, 2.3f, 0.03f, Fac.WinShop, Trim.DarkGrey, 2); Box(-1.7f, 0.95f, 0, 1.7f, 1.03f, 0.45f, Timber, Side.All); Awning(-1.9f, 1.9f, 2.5f, 1.3f, 0x8E2F27, true, 0.5f); Sign("CAFE", 0, 3.25f, 2.4f, 0.6f, 0.05f, 0x3A2E24, Trim.Cream); Pop(); });
        for (int i = 0; i < 5; i++) TableSet(-10.8f + i % 2 * 1.4f, -4.6f + i * 2.3f, i % 2 == 0, 0x8E2F27); FlowerBed(14.4f, 0, 2f, v == 0 ? 0x9A5A6Au : 0xC9A04Au); BikeRack(15, 6.4f, 90, 6); Bollards(-hw + 1.5f, hw - 1.5f, hd - 0.5f, 2.6f); Wander(new Vector2[] { new(-6.8f, hd - 1), new(-6.8f, -hd + 1) }); Wander(new Vector2[] { new(6.8f, hd - 1), new(6.8f, -hd + 1) }); Wander(new Vector2[] { new(-hw + 1, -7), new(hw - 1, -7) });
    }

    void SportsField()
    {
        Base(Lawn, 0x7E7A70); float k = Var == 1 ? -1 : 1; uint team = Var switch { 0 => 0x2B4F86u, 1 => 0x8E2F27u, _ => 0x2F6A4Au }; float cx = -k * 8; TrackField(cx, 0, 23.6f, 48, 4, true); float bx = k * 21.6f; Rigid(bx, 0); Bleachers(bx, 0, -k * 90, 38, 6, team); Warped(); Wander(Lap(cx, 0, 26, 24), true);
        Rigid(k * 32, 32); Block(k * 32 - 5.5f, 25, k * 32 + 5.5f, 39, 0, 3.6f, 1, M(Tex.Brick, 0x83574A), Fac.CivicSquare, Trim.White, M(Tex.Plain, team), 0.7f, Roofing); Push(0, 0, 39); Door(k * 32, 0.08f, 1.8f, 2.3f, team, White, true); Sign("SPORTS", k * 32, 3.1f, 4.4f, 0.8f, 0.1f, team, Trim.White, true); Pop(); Warped();
        float px0 = k > 0 ? 21 : -hw + 1, px1 = k > 0 ? hw - 1 : -21; Pave(px0, 41, px1, hd, Tarmac, 0.076f); Bays(px0 + 0.4f, 41.4f, px1 - 0.4f, 46.4f, false, -1); Route((k * 36.4f, hd), (k * 36.4f, 49.4f), (k * 22.8f, 49.4f)); Ribbon(new Vector2[] { new(k * 29, 41), new(k * 29, 20), new(k * 29, -20), new(k * 29, -hd + 4) }, 2.2f, Paving, 0.083f);
        for (int s = -1; s <= 1; s += 2) for (int e = -1; e <= 1; e += 2) Floodlight(cx + s * 30.2f, e * 28, 18, s > 0 ? -90 - e * 25 : 90 + e * 25);
        Prop(cx, -54.6f, 0, () => { for (int q = -1; q <= 1; q += 2) BoxC(q * 3, 0, 0, 0.3f, 6, 0.3f, DarkSteel); BoxC(0, 3f, 0, 8f, 3.2f, 0.4f, Black, Side.All); Push(0, 0, 0.2f); Digits(24, -2, 4.6f, 1.6f, 0.03f); Digits(17, 2, 4.6f, 1.6f, 0.03f); Pop(); });
        FenceSteel(k > 0 ? -hw + 0.5f : -20, hd - 0.5f, k > 0 ? 20 : hw - 0.5f, hd - 0.5f, 1.6f); FenceSteel(-hw + 0.5f, hd - 0.5f, -hw + 0.5f, -hd + 0.5f, 1.6f, 0x6E7476, 0.8f); FenceSteel(hw - 0.5f, -hd + 0.5f, hw - 0.5f, 40, 1.6f, 0x6E7476, 0.8f); FenceSteel(-hw + 0.5f, -hd + 0.5f, hw - 0.5f, -hd + 0.5f, 1.6f, 0x6E7476, 0.8f);
        for (int i = 0; i < 12; i++) Tree(k * (hw - 3), -50 + i * 6.3f, 7, 11); for (int i = 0; i < 4; i++) { float s = i % 2 * 2 - 1, e = i / 2 * 2 - 1; Tree(cx + s * 27, e * 48, 7, 11); Tree(cx + s * 22, e * 53, 7, 11); } Flags(k > 0 ? 14 : -18, 53, 2);
    }

    // ------------------------------------------------------------ special parks

    void DogPark()
    {
        Base(Lawn, 0x7E7A70); int v = Var; var worn = M(Tex.Soil, 0x8A7452); Blob(-4, 1, 5.5f, 4, 0.075f, worn, 0.2f, 3 + v); Blob(6, -4, 4, 3.2f, 0.076f, worn, 0.2f, 5 + v); Blob(0, 7.6f, 3.4f, 1.8f, 0.077f, worn, 0.2f, 7); Pave(-2.4f, 8.6f, 2.4f, hd, Paving, 0.083f); Pave(2.4f, 9, 12, 11, Paving, 0.082f); const float h = 1.4f; const uint c = 0x2C3A34;
        // fence with a small pen between two gates, and a corner for small dogs
        FenceSteel(-hw + 0.5f, hd - 0.5f, -1.6f, hd - 0.5f, h, c); FenceSteel(1.6f, hd - 0.5f, hw - 0.5f, hd - 0.5f, h, c); FenceSteel(-hw + 0.5f, hd - 0.5f, -hw + 0.5f, -hd + 0.5f, h, c); FenceSteel(hw - 0.5f, -hd + 0.5f, hw - 0.5f, hd - 0.5f, h, c); FenceSteel(-hw + 0.5f, -hd + 0.5f, hw - 0.5f, -hd + 0.5f, h, c); FenceSteel(-2.2f, hd - 0.5f, -2.2f, 8.4f, h, c); FenceSteel(2.2f, 8.4f, 2.2f, hd - 0.5f, h, c); FenceSteel(-2.2f, 8.4f, -0.8f, 8.4f, h, c); FenceSteel(0.8f, 8.4f, 2.2f, 8.4f, h, c); FenceSteel(0.8f, 8.4f, 1.6f, 7.2f, h, c, 0.3f); FenceSteel(1.6f, hd - 0.5f, 0.4f, hd - 1.4f, h, c, 0.3f); FenceSteel(5, -hd + 0.5f, 5, -1, h, c); FenceSteel(5, -1, hw - 3, -1, h, c);
        Mat red = M(Tex.Plain, 0xB0382C), blu = M(Tex.Plain, 0x2D6A9A), yel = M(Tex.Plain, 0xD9A82E); // agility: ramp, weave poles, hurdles, tunnel, log, steps
        Prop(-9, -5, 25, () => { Quad(new(-0.6f, 0, 2.4f), new(0.6f, 0, 2.4f), new(0.6f, 1.6f, 0), new(-0.6f, 1.6f, 0), yel); Quad(new(0.6f, 0, -2.4f), new(-0.6f, 0, -2.4f), new(-0.6f, 1.6f, 0), new(0.6f, 1.6f, 0), blu); for (int k = -1; k <= 1; k += 2) { Bar(new(k * 0.55f, 0, 0.7f), new(k * 0.55f, 1.5f, 0), 0.08f, 0.08f, DarkSteel); Bar(new(k * 0.55f, 0, -0.7f), new(k * 0.55f, 1.5f, 0), 0.08f, 0.08f, DarkSteel); } });
        for (int i = 0; i < 6; i++) { int q = i; Prop(-3 + i * 0.7f, -6, 0, () => Cyl(0, 0, 0, 1f, 0.05f, 0.05f, 6, q % 2 == 0 ? red : White)); } for (int i = 0; i < 3; i++) Prop(-11 + i * 2.6f, 4 - i * 0.7f, 20, () => { for (int k = -1; k <= 1; k += 2) BoxC(k * 0.75f, 0, 0, 0.1f, 1f, 0.4f, White); BoxC(0, 0.5f, 0, 1.4f, 0.08f, 0.08f, red, Side.All); });
        Prop(0.5f, -2, -30, () => { for (int i = 0; i < 6; i++) Tube(new(0, 0.45f, -1.5f + i * 0.5f), new(0, 0.45f, -1f + i * 0.5f), 0.45f, 12, i % 2 == 0 ? blu : yel); }); Prop(8, 3, 0, () => Tube(new(-1.4f, 0.32f, 0), new(1.6f, 0.32f, 0.2f), 0.32f, 9, M(Tex.Plank, 0x6E543C))); Prop(9, -6, 0, () => { for (int i = 0; i < 3; i++) BoxC(i * 0.9f - 0.9f, 0, 0, 0.8f, i == 1 ? 0.65f : 0.4f, 0.8f, Timber); });
        Prop(4.4f, 8.2f, 0, () => { BoxC(0, 0, 0, 0.3f, 0.9f, 0.3f, Galv); Cyl(0.45f, 0, 0, 0.2f, 0.28f, 0.32f, 10, Steel, true, Pond); }); Bin(-3.4f, 8.8f, 0x3E6A46); Bin(3.2f, 7.8f, 0x3E6A46); for (int i = 0; i < 3; i++) Bench(6 + i * 3f, 8.3f, 180); Bench(-12, 8.2f, 160); SignBoard("LOGO", -4.2f, hd - 1f, 0, 0x3E5A48); LampPost(-2.8f, 7.6f, 4); LampPost(12.6f, 7.4f, 4); foreach (var (x, z) in new[] { (-13.6f, 9.4f), (-13.8f, -9f), (-5f, -10f), (2.6f, -9.4f), (13.6f, -9.6f), (13.8f, 5f), (-13.4f, 0f) }) Tree(x, z, 7, 12);
    }

    void CommunityGarden()
    {
        Base(Lawn, 0x7E7A70); int v = Var; Pave(-hw + 0.8f, -hd + 0.8f, hw - 0.8f, 8.6f, Pebbles, 0.08f); Pave(-1.1f, 8.6f, 1.1f, hd, Pebbles, 0.081f); uint[] crops = { 0x5A7A3A, 0x6E8A3C, 0x3F5F34, 0x8A8A3A, 0x6A4A5A, 0x4E7A4A, 0x8A6A3A }; float sx = v == 1 ? -1 : 1;
        for (int j = 0; j < 4; j++) for (int i = 0; i < 4; i++) { if (j == 0 && i == (v == 1 ? 0 : 3)) continue; RaisedBed((i - 1.5f) * 4.6f + (i < 2 ? -0.5f : 0.5f), -8.2f + j * 4.1f, 3.6f, 1.7f, crops[(i * 3 + j * 5 + v) % 7], (i + j * 3 + v) % 5); }
        Shed(sx * 8.6f, -9, sx * -90, 3f, 2.4f, 0x6B7883); Prop(sx * 5.2f, -10.4f, 0, () => { for (int i = 0; i < 3; i++) { float x = (i - 1) * 1.15f; for (int k = 0; k < 4; k++) { BoxC(x, 0.06f + k * 0.24f, 0.5f, 1.05f, 0.16f, 0.04f, Timber, Side.All); BoxC(x, 0.06f + k * 0.24f, -0.5f, 1.05f, 0.16f, 0.04f, Timber, Side.All); } BoxC(x, 0, 0, 1f, 0.5f + i * 0.15f, 0.9f, Earth); BoxC(x - 0.55f, 0, 0, 0.06f, 1f, 1.05f, Timber); } }); // compost bays
        Arbour(0, 9.4f); PicnicTable(-7.6f, 10.2f, 5); Bench(6.6f, 10.2f, 180); Prop(-10.6f, 3, 0, () => { Cyl(0, 0, 0, 1.1f, 0.34f, 0.34f, 12, M(Tex.Plain, 0x2D5A7A)); BoxC(0.6f, 0, 0, 0.12f, 1f, 0.12f, Timber); BoxC(0.72f, 0.85f, 0, 0.18f, 0.06f, 0.06f, Steel, Side.All); });
        Prop(-9.4f, 9.4f, 30, () => { BoxC(0, 0.35f, 0, 0.7f, 0.35f, 1f, M(Tex.Plain, 0x4E7A48)); for (int k = -1; k <= 1; k += 2) Bar(new(k * 0.25f, 0.4f, -0.5f), new(k * 0.3f, 0.6f, -1.3f), 0.05f, 0.05f, Timber); Tube(new(-0.05f, 0.2f, 0.7f), new(0.05f, 0.2f, 0.7f), 0.2f, 10, Black); });
        FencePicket(-hw + 0.4f, hd - 0.4f, -1.3f, hd - 0.4f); FencePicket(1.3f, hd - 0.4f, hw - 0.4f, hd - 0.4f); FenceWood(-hw + 0.3f, hd - 0.6f, -hw + 0.3f, -hd + 0.3f, 1.2f, 0x9A7B56); FenceWood(-hw + 0.3f, -hd + 0.3f, hw - 0.3f, -hd + 0.3f, 1.6f, 0x9A7B56); FenceWood(hw - 0.3f, -hd + 0.3f, hw - 0.3f, hd - 0.6f, 1.2f, 0x9A7B56); SignBoard("LOGO", 4f, hd - 1.2f, 0, 0x4E6A3A); Tree(-10.4f, 10.4f, 4, 6); Tree(10.4f, 10.4f, 4, 6); Tree(-sx * 10.6f, -10.6f, 4, 6);
    }
    /// <summary>Timber bed: 0 leafy rows, 1 tall beans on canes, 2 cabbages, 3 flowers, 4 bare soil with seedlings.</summary>
    void RaisedBed(float x, float z, float w, float d, uint col, int kind)
    {
        var s = Save(); Rigid(x, z); BoxC(x, 0, z, w, 0.42f, d, Timber, Side.Ring | Side.Top, Earth); To &= Lod.Near; _prop = true; Push(x, 0.42f, z);
        if (kind == 1)
        {
            for (int i = 0; i < 6; i++) { float q = -w / 2 + 0.35f + i * (w - 0.7f) / 5; for (int k = -1; k <= 1; k += 2) { Bar(new(q, 0, k * 0.5f), new(q, 1.9f, 0), 0.03f, 0.03f, Timber); Push(q, 0.75f, k * 0.28f); Dome(0, 0, 0, 0.28f, 2.4f, 6, 3, M(Tex.Leaves, col), -1f); Pop(); } } Bar(new(-w / 2 + 0.3f, 1.9f, 0), new(w / 2 - 0.3f, 1.9f, 0), 0.03f, 0.03f, Timber);
        }
        else
        {
            int nx = kind == 2 ? 6 : 8, nz = kind == 2 ? 3 : 4; float r = kind == 4 ? 0.09f : kind == 2 ? 0.24f : 0.2f;
            for (int j = 0; j < nz; j++) for (int i = 0; i < nx; i++) { Push(-w / 2 + (i + 0.5f) * w / nx, 0, -d / 2 + (j + 0.5f) * d / nz, i * 37 + j * 71); Dome(0, 0, 0, r * R.F(0.85f, 1.15f), kind == 3 ? 1.8f : 1.1f, 5, 2, M(Tex.Leaves, kind == 3 ? R.Pick<uint>(0xA8506A, 0xC9A03A, 0x7A5A90, 0xD0CCC0) : col)); Pop(); }
        }
        Pop(); Load(s);
    }

    void SportsCourts()
    {
        // courts are drawn at about three quarters of full size so that three fit the lot
        Base(M(Tex.Asphalt, 0x4E6A54), 0x7E7A70); int v = Var; float f = v == 1 ? -1 : 1; uint blue = v == 2 ? 0x8A5440u : 0x3E6A8Au; const float s = 0.76f; Court(-f * 5.6f, -9.6f, 90, s, false, blue, 0x4E6A54); Court(-f * 5.6f, 3.6f, 90, s, false, blue, 0x4E6A54); Court(f * 9.6f, -3f, 0, 0.74f, true, 0x5E6266, 0x4E6A54); Pave(-hw, 10.4f, hw, hd, Lawn, 0.09f); Pave(-hw + 1, 11, hw - 1, 12.8f, Paving, 0.095f); Pave(-1.2f, 12.8f, 1.2f, hd, Paving, 0.096f);
        CourtFence(-hw + 0.5f, -hd + 0.5f, hw - 0.5f, 10, 3.2f); FenceSteel(f * 3.6f, 10, f * 3.6f, -hd + 0.5f, 3.2f, 0x3E5A48, 0.4f); FenceSteel(MathF.Min(-f * 15, f * 3.6f), -3, MathF.Max(-f * 15, f * 3.6f), -3, 1.1f, 0x3E5A48, 0.5f);
        for (int k = -1; k <= 1; k += 2) { Floodlight(k * 14.9f, -14.9f, 9, k * -45); Floodlight(k * 14.9f, 9.4f, 9, k > 0 ? -135 : 135); Bench(k * 4.6f, 12.2f, 180); Bench(k * 8.4f, 12.2f, 180); Tree(k * 12.6f, 14.2f, 5, 7); Shrub(k * 6, 14.6f, 0.5f, 0.6f); } BikeRack(3.4f, 14.6f, 0, 4); Bin(-2, 13.2f); LampPost(-1.9f, 15, 3.8f);
    }

    void SkatePark()
    {
        var con = M(Tex.Concrete, 0xA09D95); Base(con, 0x7E7A70); float f = Var == 1 ? -1 : 1; Mat lip = M(Tex.Plain, 0x8E9496), dk = M(Tex.Concrete, 0x8A8780); const float h = 1.7f; // raised deck with two round bowls sunk into it
        float bx0 = MathF.Min(-f * 15, -f * 0.5f), bx1 = MathF.Max(-f * 15, -f * 0.5f), bz0 = -11, bz1 = 1.6f; Rigid(-f * 8, -4.7f); Box(bx0, 0, bz0, bx1, h, bz1, dk, Side.Ring); BowlDeck(bx0, bz0, bx1, bz1, h, new(-f * 11, -4.7f, 3.4f), new(-f * 4.1f, -4.7f, 2.6f), con, lip); var s = To; To &= Lod.Near; Railing(new(bx1, h, bz0 + 0.1f), new(bx0, h, bz0 + 0.1f), 1f, Steel, 0.8f); To = s;
        Push((bx0 + bx1) / 2, 0, bz1); Steps(-4.6f, 0, 2.4f, h, con); Quad(new(1.4f, 0.06f, 3.6f), new(6.4f, 0.06f, 3.6f), new(6.4f, h, 0), new(1.4f, h, 0), con); Tri(new(6.4f, 0.06f, 3.6f), new(6.4f, 0.06f, 0), new(6.4f, h, 0), dk); Tri(new(1.4f, 0.06f, 0), new(1.4f, 0.06f, 3.6f), new(1.4f, h, 0), dk); Pop(); Warped();
        // street section: quarter pipes, funbox with rail, rail, ledge
        QuarterPipe(f * 8.6f, -11, 0, 11, 1.6f, con, lip); QuarterPipe(f * 15.4f, -1, f > 0 ? -90 : 90, 9, 1.3f, con, lip); Rigid(f * 7, -1.4f); Push(f * 7, 0, -1.4f); Box(-2, 0, -1.2f, 2, 0.8f, 1.2f, con, Side.Left | Side.Right | Side.Top);
        for (int k = 0; k < 2; k++) { Push(0, 0, 0, k * 180); Quad(new(-2, 0.06f, 3.6f), new(2, 0.06f, 3.6f), new(2, 0.8f, 1.2f), new(-2, 0.8f, 1.2f), con); Tri(new(2, 0.06f, 3.6f), new(2, 0.06f, 1.2f), new(2, 0.8f, 1.2f), dk); Tri(new(-2, 0.06f, 1.2f), new(-2, 0.06f, 3.6f), new(-2, 0.8f, 1.2f), dk); Pop(); }
        To = s & Lod.Near; Bar(new(0, 1.2f, 1.4f), new(0, 1.2f, -1.4f), 0.07f, 0.07f, Steel); for (int k = -1; k <= 1; k += 2) Bar(new(0, 0.8f, k * 1.1f), new(0, 1.2f, k * 1.1f), 0.06f, 0.06f, Steel); To = s; Pop(); Warped();
        Prop(f * 2.6f, 5, 0, () => { Bar(new(-2.4f, 0.5f, 0), new(2.4f, 0.5f, 0), 0.08f, 0.08f, M(Tex.Plain, 0xD9A82E)); for (int k = -1; k <= 1; k += 2) Bar(new(k * 2, 0, 0), new(k * 2, 0.5f, 0), 0.07f, 0.07f, Steel); }); Prop(f * 10, 5.4f, 0, () => { BoxC(0, 0, 0, 5f, 0.45f, 0.9f, dk); BoxC(0, 0.42f, 0.44f, 5f, 0.05f, 0.05f, Steel, Side.All); });
        Pave(-hw, 9.2f, hw, hd, Lawn, 0.09f); Pave(-2, 9.2f, 2, hd, con, 0.095f); for (int i = 0; i < 3; i++) Bench(-12 + i * 3.4f, 9.9f, 180); Bin(3, 9.9f); BikeRack(7, 10.4f, 0, 6); for (int k = -1; k <= 1; k += 2) { Floodlight(k * 15.2f, 8.4f, 8, k > 0 ? -135 : 135); Tree(k * 13.6f, 10.6f, 6, 9); Tree(k * 5.4f, 10.8f, 5, 8); }
        FenceSteel(-hw + 0.4f, -hd + 0.4f, hw - 0.4f, -hd + 0.4f, 1.8f); FenceSteel(-hw + 0.4f, 9, -hw + 0.4f, -hd + 0.4f, 1.4f); FenceSteel(hw - 0.4f, -hd + 0.4f, hw - 0.4f, 9, 1.4f); uint[] spray = { 0xA85A6A, 0x3E8A9A, 0xC9A03A, 0x7A5AA0 }; Rigid(-f * 8, -4.7f); Push(OnWall(new(bx0, 0, bz1), new(bx1, 0, bz1))); To &= Lod.Near; for (int i = 0; i < 4; i++) { float x = 11 + i * 0.6f; Quad(new(x, 0.35f, 0.02f), new(x + 0.44f, 0.3f, 0.02f), new(x + 0.5f, 1.2f, 0.02f), new(x + 0.1f, 1.3f, 0.02f), M(Tex.Plain, spray[i])); } To = s; Pop(); Warped();
    }
    /// <summary>Flat deck with two round bowls (x, z, radius) cut into it.</summary>
    void BowlDeck(float x0, float z0, float x1, float z1, float h, Vector3 a, Vector3 b, Mat con, Mat lip)
    {
        var s = To; To = s & Lod.Far; if (To != 0) { Flat(x0, z0, x1, z1, h, con); Disc(a.X, a.Y, h + 0.02f, a.Z, 10, con.Mul(0.8f)); Disc(b.X, b.Y, h + 0.02f, b.Z, 10, con.Mul(0.8f)); }
        To = s & Lod.Near; float mid = a.X < b.X ? (a.X + a.Z + b.X - b.Z) / 2 : (a.X - a.Z + b.X + b.Z) / 2; const int n = 32;
        for (int q = 0; q < 2 && To != 0; q++)
        {
            var c = q == 0 ? a : b; bool left = c.X < mid; float u0 = left ? x0 : mid, u1 = left ? mid : x1; Vector3 P(float t, float r, float y) => new(c.X + MathF.Sin(t) * r, y, c.Y + MathF.Cos(t) * r);
            Vector3 Edge(float t) { float sx = MathF.Sin(t), cz = MathF.Cos(t), k = 1e9f; if (sx > 1e-4f) k = MathF.Min(k, (u1 - c.X) / sx); if (sx < -1e-4f) k = MathF.Min(k, (u0 - c.X) / sx); if (cz > 1e-4f) k = MathF.Min(k, (z1 - c.Y) / cz); if (cz < -1e-4f) k = MathF.Min(k, (z0 - c.Y) / cz); return new(c.X + sx * k, h, c.Y + cz * k); }
            foreach (var corner in new Vector3[] { new(u1, h, z1), new(u1, h, z0), new(u0, h, z0), new(u0, h, z1) }) { float t = MathF.Atan2(corner.X - c.X, corner.Z - c.Y); int i = (int)MathF.Floor((t + MathF.Tau) % MathF.Tau / MathF.Tau * n); Tri(Edge(MathF.Tau * i / n), corner, Edge(MathF.Tau * (i + 1) / n), con); }
            for (int i = 0; i < n; i++)
            {
                float t0 = MathF.Tau * i / n, t1 = MathF.Tau * (i + 1) / n; Quad(Edge(t0), Edge(t1), P(t1, c.Z, h), P(t0, c.Z, h), con);
                for (int j = 0; j < 5; j++) { float g0 = j / 5f * MathF.PI / 2, g1 = (j + 1) / 5f * MathF.PI / 2, r0 = c.Z - 1.5f * (1 - MathF.Cos(g0)), r1 = c.Z - 1.5f * (1 - MathF.Cos(g1)), y0 = h - (h - 0.1f) * MathF.Sin(g0), y1 = h - (h - 0.1f) * MathF.Sin(g1); Quad(P(t0, r0, y0), P(t1, r0, y0), P(t1, r1, y1), P(t0, r1, y1), con, Mathf.Lerp(1, 0.75f, j / 5f), Mathf.Lerp(1, 0.75f, (j + 1) / 5f)); }
            }
            Disc(c.X, c.Y, 0.1f, c.Z - 1.49f, 32, con.Mul(0.92f)); Ring(c.X, c.Y, h + 0.02f, c.Z - 0.04f, c.Z + 0.08f, 32, lip);
        }
        To = s;
    }
    /// <summary>Curved ramp facing local +z, back at z = 0.</summary>
    void QuarterPipe(float x, float z, float yaw, float w, float h, Mat m, Mat lip)
    {
        var s = Save(); Rigid(x, z); Push(x, 0, z, yaw); const int n = 6; const float deck = 1.1f; float run = h * 1.5f; var side = m.Mul(0.8f); Flat(-w / 2, 0, w / 2, deck, h, m); Box(-w / 2, 0, -0.02f, w / 2, h, 0, side, Side.Back); var lod = To; To = lod & Lod.Near;
        for (int i = 0; i < n; i++)
        {
            Vector2 P(float t) => new(deck + run * (1 - MathF.Cos(t * MathF.PI / 2)), h * (1 - MathF.Sin(t * MathF.PI / 2)) + 0.06f); var p = P(i / (float)n); var q = P((i + 1f) / n); Quad(new(-w / 2, q.Y, q.X), new(w / 2, q.Y, q.X), new(w / 2, p.Y, p.X), new(-w / 2, p.Y, p.X), m);
            Quad(new(w / 2, 0, q.X), new(w / 2, 0, p.X), new(w / 2, p.Y, p.X), new(w / 2, q.Y, q.X), side); Quad(new(-w / 2, 0, p.X), new(-w / 2, 0, q.X), new(-w / 2, q.Y, q.X), new(-w / 2, p.Y, p.X), side);
        }
        Box(-w / 2, 0, 0, w / 2, h, deck, side, Side.Left | Side.Right); Bar(new(-w / 2, h + 0.03f, deck), new(w / 2, h + 0.03f, deck), 0.08f, 0.08f, lip); Railing(new(w / 2, h, 0.05f), new(-w / 2, h, 0.05f), 1f, Steel, 0.8f); To = lod & Lod.Far; Quad(new(-w / 2, 0.08f, deck + run), new(w / 2, 0.08f, deck + run), new(w / 2, h, deck), new(-w / 2, h, deck), m); Pop(); Load(s);
    }

    void LinearPark()
    {
        Base(Lawn, 0x7E7A70); int v = Var; float s = v == 1 ? -1 : 1; var path = v == 2 ? Paving : Sandy; var way = new Vector2[] { new(-hw, 1.5f * s), new(-24, 1.2f * s), new(-14, -2.4f * s), new(-3, 0.8f * s), new(8, 2.6f * s), new(19, -1.8f * s), new(27, -0.5f * s), new(hw, 1.5f * s) }; float At(float x) { float best = 1e9f, z = 0; for (int i = 0; i <= 70; i++) { var c = Curve(way, i / 10f); if (MathF.Abs(c.X - x) < best) { best = MathF.Abs(c.X - x); z = c.Y; } } return z; }
        Ribbon(way, 2.6f, path, 0.084f); foreach (float x in new[] { -18f, 13f }) Ribbon(new Vector2[] { new(x, hd), new(x, At(x)) }, 1.8f, path, 0.083f); bool Clear(float x, float z, float d) => PathDist(way, x, z) > d && MathF.Abs(x + 18) > 2.2f && MathF.Abs(x - 13) > 2.2f;
        for (int i = 0; i < 9; i++) { float t = 0.45f + i * 0.76f; var c = Curve(way, t); var d = (Curve(way, t + 0.05f) - c).Normalized(); var r = new Vector2(-d.Y, d.X); if (i % 2 == 0) Bench(c.X + r.X * 1.9f, c.Y + r.Y * 1.9f, Mathf.RadToDeg(MathF.Atan2(-r.X, -r.Y))); else LampPost(c.X - r.X * 1.8f, c.Y - r.Y * 1.8f, 3.8f); }
        for (int i = 0; i < 4; i++) { float x = -26 + i * 17, side = At(x) > 0 ? -1 : 1; Blob(x, side * 5.2f, 3.4f, 1.3f, 0.078f, Bark, 0.15f, i); for (int q = 0; q < 9; q++) Shrub(x + (q - 4) * 0.7f, side * (5.2f + 0.45f * (q % 2 * 2 - 1)), 0.38f, 0.5f, i % 2 == 0 ? 0x9A5A6Au : 0xB0963Au); }
        for (int i = 0; i < 26; i++) { float x = R.F(-hw + 1.5f, hw - 1.5f), z = R.F(5f, 6.8f) * (i % 2 * 2 - 1); if (Clear(x, z, 2.2f)) Shrub(x, z, R.F(0.5f, 0.9f), R.F(0.6f, 1f), R.Pick<uint>(0x4C6130, 0x5A6E34, 0x3F5530, 0x6B7340)); } for (int i = 0; i < 14; i++) { float x = -hw + 2.6f + i * 4.6f, z = (i % 2 * 2 - 1) * R.F(5f, 6.6f); if (Clear(x, z, 2.6f)) Tree(x, z, 7, 12); } Bin(-15.8f, 6.2f); Bin(15.4f, 6.4f); Hedge(-hw + 0.6f, -hd + 0.6f, hw - 0.6f, -hd + 0.6f, 0.7f, 1f);
    }

    void WaterfrontPark()
    {
        // promenade along the back edge, which is the shore
        Base(Lawn, 0x9A948A); int v = Var; var deck = v == 1 ? Boards : Paving; var kerb = M(Tex.Ashlar, 0xB5AC98); float pz = -hd + 6.4f; Pave(-hw, -hd, hw, pz, deck, 0.085f); Pave(-hw, pz, hw, pz + 0.35f, kerb, 0.12f); Pave(-hw, -hd, hw, -hd + 0.7f, kerb, 0.12f); var s = Save(); To &= Lod.Near; for (float x = -hw + 0.3f; x < hw - 1; x += 4f) { Railing(new(MathF.Min(x + 4, hw - 0.3f), 0.1f, -hd + 0.35f), new(x, 0.1f, -hd + 0.35f), 1.1f, M(Tex.Plain, 0x5A666C), 0.32f); BoxC(x, 0.1f, -hd + 0.35f, 0.18f, 1.25f, 0.18f, Steel, Side.Open); } Load(s);
        var way = new Vector2[] { new(-hw, 3), new(-20, 5), new(-6, 1), new(8, 5.5f), new(22, 2), new(hw, 4) }; Ribbon(way, 2.4f, Sandy, 0.082f); foreach (float x in new[] { -13f, 0, 15f }) Ribbon(new Vector2[] { new(x, hd), new(x, 8), new(x * 0.9f, 0), new(x * 0.9f, pz) }, 2.2f, deck, 0.083f); float px = v == 1 ? -23 : 23; Wander(new Vector2[] { new(-hw + 1, -hd + 2.6f), new(hw - 1, -hd + 2.6f) }); Pavilion4(px, -4.5f, 7, 5, 0x4A5350); for (int i = 0; i < 2; i++) PicnicTable(px - 1.6f + i * 3.2f, -4.5f, 90);
        for (int i = 0; i < 9; i++) { float x = -28 + i * 7; LampPost(x, pz - 0.7f, 4.2f, i % 2 == 0); Bench(x + 3.5f, pz - 1.2f, 180); if (i % 3 == 1) { Prop(x + 1.7f, -hd + 1.4f, 180, () => { Cyl(0, 0, 0, 1.15f, 0.05f, 0.05f, 6, Steel, false); Tube(new(0, 1.25f, 0.25f), new(0, 1.35f, -0.25f), 0.12f, 8, Steel); }); Planter(x + 3.5f, pz - 2.8f, 2.6f, 0.9f); } } foreach (float x in new[] { -7f, 8f }) Prop(x, -hd + 1.2f, 0, () => { Cyl(0, 0, 0, 0.12f, 0.35f, 0.35f, 8, DarkSteel); Cyl(0, 0, 0.12f, 0.5f, 0.2f, 0.28f, 8, DarkSteel); });
        for (int i = 0; i < 7; i++) Tree(-28.5f + i * 9.3f, pz + 1.7f, 6, 9); Woods(22, -hw + 2, 0, hw - 2, hd - 1.5f, 7, 13, 5, (x, z) => PathDist(way, x, z) > 2.4f && MathF.Abs(x + 13) > 2.2f && MathF.Abs(x) > (z < 7 ? 9 : 2.2f) && MathF.Abs(x - 15) > 2.2f && MathF.Abs(x - px) > 5.5f); FlowerBed(-4.6f, 12, 1.4f, 0x9A5A6A); FlowerBed(4.6f, 12, 1.4f, 0xC9A04A); SignBoard("ARROW", -16.4f, hd - 1.2f, 0, 0x2D5C74); BikeRack(18.4f, hd - 1.6f, 0, 6); Bin(-1.9f, pz + 0.9f); Bin(16.6f, pz + 0.9f);
    }

    void NatureReserve()
    {
        Base(Lawn, 0x7E7A70); int v = Var; float f = v == 1 ? -1 : 1; Vector2 P(float x, float z) => new(x * f, z); float Away(float x, float z, Vector2 c) => (new Vector2(x, z) - c).Length(); var trail = M(Tex.Soil, 0x8A7350); var loop = new[] { P(-6, 22), P(-22, 20), P(-32, 8), P(-28, -10), P(-16, -22), P(2, -24), P(20, -20), P(31, -8), P(30, 10), P(16, 19) }; var way = new[] { P(-6, hd), P(-6, 22) };
        Blob(-4 * f, -2, 17, 12, 0.07f, M(Tex.Grass, 0x8A8442), 0.2f, 3 + v); Blob(18 * f, 2, 13, 11, 0.071f, M(Tex.Grass, 0x757C3C), 0.2f, 5 + v); Ribbon(loop, 1.9f, trail, 0.084f, true); Ribbon(way, 2.1f, trail, 0.0845f); PondAt(17 * f, -4, 9, 7, 4 + v); var s = Save(); // boardwalk over the pond
        Rigid(17 * f, -4); Push(17 * f, 0, -4, f > 0 ? 18 : -18); Box(-0.9f, 0.42f, -13, 0.9f, 0.52f, 11, Boards, Side.All); To &= Lod.Near; for (int i = 0; i < 13; i++) for (int k = -1; k <= 1; k += 2) BoxC(k * 0.85f, 0, -12.8f + i * 2f, 0.14f, i % 2 == 0 ? 1.45f : 0.5f, 0.14f, DarkTimber, Side.Open); for (int k = -1; k <= 1; k += 2) { Bar(new(k * 0.85f, 1.4f, -12.8f), new(k * 0.85f, 1.4f, 11), 0.08f, 0.06f, DarkTimber); Bar(new(k * 0.85f, 0.95f, -12.8f), new(k * 0.85f, 0.95f, 11), 0.05f, 0.05f, DarkTimber); } Pop(); Load(s);
        s = Save(); To &= Lod.Near; _prop = true; for (int i = 0; i < 320; i++) // tufts of tall grass and flowers
        {
            float x = R.F(-hw + 2, hw - 2), z = R.F(-hd + 2, hd - 2); bool meadow = Away(x, z, P(-4, -2)) < 17 || Away(x, z, P(18, 2)) < 13; if (!meadow || Away(x, z, P(17, -4)) < 10.5f || PathDist(loop, x, z, true) < 1.4f) continue; uint c = i % 7 == 0 ? 0xB0963Au : i % 11 == 0 ? 0x9A5A78u : R.Pick<uint>(0x7E8444, 0x6B7638, 0x928C50); float h = R.F(0.4f, 0.95f), w = R.F(0.25f, 0.5f); Push(x, 0.05f, z, R.F(0, 180));
            for (int q = 0; q < 2; q++) { Push(0, 0, 0, q * 180); Tri(new(-w, 0, 0), new(w * 0.3f, 0, 0), new(-w * 0.6f, h, 0.05f), M(Tex.Crops, c)); Tri(new(-w * 0.3f, 0, 0), new(w, 0, 0), new(w * 0.7f, h * 0.85f, 0.05f), M(Tex.Crops, c)); Pop(); } Pop();
        }
        Load(s); Rigid(-20 * f, 26); Push(-20 * f, 0, 26, f * 14 + 180); OpenShelter(); Pop(); Warped(); SignBoard("ARROW", -10.2f * f, hd - 2, 0, 0x5A4430); for (int i = 0; i < 4; i++) { var c = Curve(loop, 1.4f + i * 2.1f); Bench(c.X * 1.07f, c.Y * 1.09f, Mathf.RadToDeg(MathF.Atan2(-c.X, -c.Y))); }
        for (int i = 0; i < 9; i++) { float x = R.F(-34, 34), z = R.F(-27, 26), r = R.F(0.6f, 1.3f); bool rock = i % 2 == 0; if (PathDist(loop, x, z, true) < 2 || PathDist(way, x, z) < 2 || Away(x, z, P(17, -4)) < 12) continue; Prop(x, z, R.F(0, 180), () => { if (rock) Dome(0, -0.1f, 0, r, 0.7f, 8, 3, M(Tex.Stone, 0x8E897E)); else Tube(new(-1.8f, 0.3f, 0), new(1.8f, 0.34f, 0.3f), 0.3f, 8, M(Tex.Plank, 0x5E4A38)); }); }
        bool Free(float x, float z) => PathDist(loop, x, z, true) > 2.2f && PathDist(way, x, z) > 2.4f && Away(x, z, P(-4, -2)) > 13 && Away(x, z, P(18, -1)) > 13.5f && Away(x, z, P(-20, 26)) > 5.5f; Woods(120, -hw + 1.5f, -hd + 1.5f, hw - 1.5f, hd - 1.5f, 8, 17, 3.4f, Free); for (int i = 0; i < 50; i++) { float x = R.F(-hw + 2, hw - 2), z = R.F(-hd + 2, hd - 2); if (Free(x, z)) Shrub(x, z, R.F(0.6f, 1.3f), R.F(0.6f, 1.3f), R.Pick<uint>(0x4C6130, 0x5A6E34, 0x3F5530)); } FenceRail(-hw + 0.5f, hd - 0.5f, -6 * f - 3, hd - 0.5f); FenceRail(-6 * f + 3, hd - 0.5f, hw - 0.5f, hd - 0.5f);
    }
    /// <summary>Three-sided log shelter with a bench, open towards local +z.</summary>
    void OpenShelter()
    {
        var log = M(Tex.Plank, 0x6E543C); Box(-3, 0, -2, 3, 2.3f, -1.85f, log, Side.Front | Side.Back); Box(-3, 0, -2, -2.85f, 2.3f, 0.6f, log, Side.Left | Side.Right | Side.Front); Box(2.85f, 0, -2, 3, 2.3f, 0.6f, log, Side.Left | Side.Right | Side.Front); GableRoof(-3, 3, -2, 2, 2.4f, 0.5f, true, M(Tex.Shingle, 0x564535), DarkTimber, log, 0.5f, 0.4f, false);
        var s = To; To &= Lod.Near; for (int k = -1; k <= 1; k++) BoxC(k * 2.85f, 0, 1.9f, 0.2f, 2.4f, 0.2f, DarkTimber, Side.Ring); BoxC(0, 0.42f, -1.55f, 5f, 0.08f, 0.45f, Timber, Side.All); Box(-3, 0, -2, 3, 0.1f, 2, Slabs, Side.Top); To = s;
    }
}
