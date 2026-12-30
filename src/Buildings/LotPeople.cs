using System;
using System.Collections.Generic;
using Godot;

namespace CityGame;

/// <summary>Where people spend a while outside: at home, or in a park.</summary>
enum Haunt : byte { Balcony, Porch, Patio, Roof, Court, Lawn, Play, Walk, /* in front of a damaged building */ Street }

/// <summary>
/// A place for one person on a lot, in lot space: the floor between their feet and the way they look. Rail: height of the railing right in front
/// of them, 0 for none. Fit, Pivot and Snug say how it moves when the lot is bent, like the thing it stands on.
/// </summary>
readonly record struct Post(Vector3 Pos, Vector3 Dir, bool Seat, float Rail, Fit Fit, Vector2 Pivot, bool Snug)
{
    /// <summary>Where it ends up on a lot of this shape, or false when the deck there gets too narrow or too wide to trust.</summary>
    public bool On(in Outline o, out Vector3 p, out Vector3 d)
    {
        var fit = Fit; var pivot = Pivot; bool snug = Snug; var q = o; Vector2 At(Vector3 v) => fit == Fit.Warp ? q.Map(v.X, v.Z, snug) : q.Stiff(pivot, v.X, v.Z, snug);
        var c = At(Pos); var f = At(Pos + Dir * 0.5f) - c; var r = At(Pos + new Vector3(-Dir.Z, 0, Dir.X) * 0.5f) - c; float a = f.Length() * 2, b = r.Length() * 2; p = new Vector3(c.X, fit == Fit.Rigid && Pos.Y > 0 ? 0.06f + (Pos.Y - 0.06f) * MathF.Min(b, 1) : Pos.Y, c.Y); d = new Vector3(f.X, 0, f.Y).Normalized(); return a is > 0.9f and < 1.4f && b is > 0.9f and < 1.4f;
    }
}
/// <summary>A few places that belong together: one balcony, one bench, friends on a lawn. Ring: they stand in a ring and look at each other. Lit: a lamp is near.</summary>
readonly record struct Party(Haunt What, int From, int Count, bool Ring, bool Lit);
/// <summary>A stretch of path with nothing in the way. Loop: its end is its beginning. Wide: room for two side by side.</summary>
readonly record struct Stroll(Vector3[] Pts, bool Loop, bool Wide, bool Snug, Haunt What);

/// <summary>Every place on one kind of lot where people can be outside. Kept with the finished shape, so it always matches the model.</summary>
sealed class OutPlan { public static readonly OutPlan None = new(); public Post[] Posts = Array.Empty<Post>(); public Party[] Parties = Array.Empty<Party>(); public Stroll[] Strolls = Array.Empty<Stroll>(); }

/// <summary>
/// The code that draws a balcony, porch, deck, bench or path also notes it here. When the detailed mesh is ready, Outdoors looks at the triangles
/// themselves and keeps only places with a level floor and room for a body.
/// </summary>
sealed partial class Lot
{
    readonly record struct Nook(Haunt What, Transform3D X, float X0, float Z0, float X1, float Z1, float Rail, Fit Fit, Vector2 Pivot, bool Snug);
    readonly record struct Chair(Vector3 Pos, Vector3 Dir, int Set, Fit Fit, Vector2 Pivot, bool Snug);
    readonly List<Nook> _nooks = new(); readonly List<Chair> _chairs = new(); readonly List<(Vector2[] p, bool closed)> _ways = new(); readonly List<Vector2> _lamps = new(), _swings = new(); int _sets;

    /// <summary>Looks with somebody to show: homes and parks.</summary>
    static bool Peopled(Look l) => City.IsHomeLook(l) || GreenLook(l);
    /// <summary>Homes with a garden that everybody in the building uses.</summary>
    static bool Shared(Look l) => l is Look.CottageCourt or Look.GardenApartment or Look.CourtyardApartment or Look.WalkUp or Look.ApartmentSlab or Look.ApartmentTower;
    internal static bool GreenLook(Look l) => l is Look.SmallPark or Look.LargePark or Look.Plaza or Look.SportsField or Look.Playground or Look.DogPark or Look.CommunityGarden or Look.SportsCourts or Look.SkatePark or Look.LinearPark or Look.WaterfrontPark or Look.NatureReserve;

    /// <summary>A floor at height y where people may stand, in the frame being drawn in, open towards +z (back: towards -z). rail: height of a railing along that open edge.</summary>
    void Hang(Haunt what, float x0, float z0, float x1, float z1, float y, float rail = 0, bool back = false)
    {
        if (!Peopled(S.Look) || x1 - x0 < 0.8f || z1 - z0 < 0.6f) return; var f = back ? new Transform3D(new Basis(Vector3.Up, MathF.PI), new Vector3(0, y, 0)) : new Transform3D(Basis.Identity, new Vector3(0, y, 0)); if (back) (x0, z0, x1, z1) = (-x1, -z1, -x0, -z0);
        _nooks.Add(new Nook(what, X * f, x0, z0, x1, z1, rail, _fit, _pivot, _snug));
    }
    /// <summary>A place to sit, 0.45 m high: where the hips are and which way the knees point (degrees, 0 is +z). more: belongs to the same table or bench as the one before.</summary>
    void Sit(float x, float z, float yaw, bool more = false, float y = 0)
    {
        if (!Peopled(S.Look)) return; if (!more) _sets++; float a = Mathf.DegToRad(yaw); _chairs.Add(new Chair(X * new Vector3(x, y, z), X.Basis * new Vector3(MathF.Sin(a), 0, MathF.Cos(a)), _sets, _fit, _pivot, _snug));
    }
    /// <summary>A path people stroll along.</summary>
    void Wander(Vector2[] p, bool closed = false) { if (!GreenLook(S.Look)) return; var q = new Vector2[p.Length]; for (int i = 0; i < q.Length; i++) { var v = X * new Vector3(p[i].X, 0, p[i].Y); q[i] = new(v.X, v.Z); } _ways.Add((q, closed)); }
    /// <summary>Once around a running track.</summary>
    static Vector2[] Lap(float cx, float cz, float r, float s) { var l = new Vector2[18]; for (int i = 0; i < 9; i++) { float a = Math.Max(0, i - 2) * MathF.PI / 7; var p = i < 3 ? new Vector2(r, s * (i - 1)) : new Vector2(r * MathF.Cos(a), s + r * MathF.Sin(a)); l[i] = new(cx + p.X, cz + p.Y); l[i + 9] = new(cx - p.X, cz - p.Y); } return l; }
    void LampAt(float x, float z) { var p = X * new Vector3(x, 0, z); _lamps.Add(new(p.X, p.Z)); }
    void Swings(float x, float z) { var p = X * new Vector3(x, 0, z); _swings.Add(new(p.X, p.Z)); }

    // ------------------------------------------------------------ what the mesh says

    /// <summary>A small map of one floor, in cells: how high the floor is, what it is made of, and where a body of radius R would touch something between Low and High.</summary>
    sealed class Floor
    {
        public readonly Transform3D Back; public readonly float X0, Z0, C, R, Low, High, Step; public readonly int W, H; public readonly float[] Top; public readonly byte[] Skin; public readonly bool[] Bad; public int Seen = -1; public float LotLo, LotHi;
        public Floor(Transform3D x, float x0, float z0, float x1, float z1, float cell, float step, float low, float high, float r)
        {
            Back = x.AffineInverse(); X0 = x0; Z0 = z0; C = cell; Step = step; Low = low; High = high; R = r; W = Math.Max(1, (int)MathF.Ceiling((x1 - x0) / cell)); H = Math.Max(1, (int)MathF.Ceiling((z1 - z0) / cell)); Top = new float[W * H]; Array.Fill(Top, -1e9f); Skin = new byte[W * H]; Bad = new bool[W * H]; LotLo = x.Origin.Y - 0.12f; LotHi = x.Origin.Y + high;
        }
        public (float x, float z) At(int i) => (X0 + (i % W + 0.5f) * C, Z0 + (i / W + 0.5f) * C);
        int Cell(float x, float z) { int i = (int)MathF.Floor((x - X0) / C), j = (int)MathF.Floor((z - Z0) / C); return i < 0 || j < 0 || i >= W || j >= H ? -1 : j * W + i; }
        public bool Level(float x, float z, out float y) { int i = Cell(x, z); y = i < 0 ? -1e9f : Top[i]; return y > -1e8f && Skin[i] != 255; }
        public bool Hit(float x, float z) { int i = Cell(x, z); return i < 0 || Bad[i]; }
        /// <summary>Room for somebody to stand with both feet on the same level floor. any: also on earth and asphalt, but never in water.</summary>
        public bool Free(float x, float z, bool any, out float y)
        {
            y = 0; int i = Cell(x, z); if (i < 0 || Bad[i] || (y = Top[i]) < -1e8f || !Good(Skin[i], any)) return false; const float f = 0.15f;
            for (int k = 0; k < 4; k++) { int n = Cell(x + (k == 0 ? f : k == 1 ? -f : 0), z + (k == 2 ? f : k == 3 ? -f : 0)); if (n < 0 || MathF.Abs(Top[n] - y) > 0.025f || !Good(Skin[n], any)) return false; } return true;
        }
        static bool Good(byte t, bool any) => t != 255 && (any || (Tex)t is not (Tex.Soil or Tex.Leaves or Tex.Crops or Tex.Asphalt or Tex.Coal or Tex.Trash));

        public void Block(float x, float z, float r)
        {
            r += R; int i0 = Math.Max(0, (int)((x - r - X0) / C)), i1 = Math.Min(W - 1, (int)((x + r - X0) / C)), j0 = Math.Max(0, (int)((z - r - Z0) / C)), j1 = Math.Min(H - 1, (int)((z + r - Z0) / C)); for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++) { float dx = X0 + (i + 0.5f) * C - x, dz = Z0 + (j + 0.5f) * C - z; if (dx * dx + dz * dz < r * r) Bad[j * W + i] = true; }
        }
        public void Add(Vector3 a, Vector3 b, Vector3 c, Vector3 n, byte skin)
        {
            a = Back * a; b = Back * b; c = Back * c; float lo = MathF.Min(a.Y, MathF.Min(b.Y, c.Y)), hi = MathF.Max(a.Y, MathF.Max(b.Y, c.Y)); if (hi < -0.12f || lo > High) return;
            if (n.Y > 0.9f && lo >= -0.12f && hi <= Step)
            {
                float den = (b.Z - c.Z) * (a.X - c.X) + (c.X - b.X) * (a.Z - c.Z); if (MathF.Abs(den) < 1e-7f) return; Range(MathF.Min(a.X, MathF.Min(b.X, c.X)), MathF.Max(a.X, MathF.Max(b.X, c.X)), MathF.Min(a.Z, MathF.Min(b.Z, c.Z)), MathF.Max(a.Z, MathF.Max(b.Z, c.Z)), out int i0, out int i1, out int j0, out int j1);
                for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++) { float x = X0 + (i + 0.5f) * C, z = Z0 + (j + 0.5f) * C, u = ((b.Z - c.Z) * (x - c.X) + (c.X - b.X) * (z - c.Z)) / den, v = ((c.Z - a.Z) * (x - c.X) + (a.X - c.X) * (z - c.Z)) / den; if (u < -1e-4f || v < -1e-4f || u + v > 1.0001f) continue; float y = u * a.Y + v * b.Y + (1 - u - v) * c.Y; int k = j * W + i; if (y > Top[k]) { Top[k] = y; Skin[k] = skin; } }
            }
            if (hi <= Low) return;
            // The part of the triangle at body height, seen from above.
            Span<Vector3> p = stackalloc Vector3[8], q = stackalloc Vector3[8]; p[0] = a; p[1] = b; p[2] = c; int m = Cut(p, 3, q, Low, 1); if (m == 0) return; m = Cut(q, m, p, High, -1); if (m == 0) return; float x0 = 1e9f, x1 = -1e9f, z0 = 1e9f, z1 = -1e9f; for (int i = 0; i < m; i++) { x0 = MathF.Min(x0, p[i].X); x1 = MathF.Max(x1, p[i].X); z0 = MathF.Min(z0, p[i].Z); z1 = MathF.Max(z1, p[i].Z); }
            Range(x0 - R, x1 + R, z0 - R, z1 + R, out int a0, out int a1, out int b0, out int b1); for (int j = b0; j <= b1; j++) for (int i = a0; i <= a1; i++) { int k = j * W + i; if (!Bad[k] && Near(p, m, X0 + (i + 0.5f) * C, Z0 + (j + 0.5f) * C, R)) Bad[k] = true; }
        }
        void Range(float x0, float x1, float z0, float z1, out int i0, out int i1, out int j0, out int j1) { i0 = Math.Max(0, (int)MathF.Floor((x0 - X0) / C)); i1 = Math.Min(W - 1, (int)MathF.Floor((x1 - X0) / C)); j0 = Math.Max(0, (int)MathF.Floor((z0 - Z0) / C)); j1 = Math.Min(H - 1, (int)MathF.Floor((z1 - Z0) / C)); }
        static int Cut(ReadOnlySpan<Vector3> p, int n, Span<Vector3> o, float y, int up)
        {
            int m = 0; for (int i = 0; i < n; i++) { var a = p[i]; var b = p[(i + 1) % n]; float da = (a.Y - y) * up, db = (b.Y - y) * up; if (da >= 0) o[m++] = a; if (da >= 0 != db >= 0) o[m++] = a.Lerp(b, da / (da - db)); } return m;
        }
        static bool Near(ReadOnlySpan<Vector3> p, int n, float x, float z, float r)
        {
            bool pos = true, neg = true; for (int i = 0; i < n; i++)
            {
                var a = p[i]; var b = p[(i + 1) % n]; float ex = b.X - a.X, ez = b.Z - a.Z, px = x - a.X, pz = z - a.Z, l = ex * ex + ez * ez, t = l < 1e-9f ? 0 : Math.Clamp((px * ex + pz * ez) / l, 0, 1), dx = px - ex * t, dz = pz - ez * t; if (dx * dx + dz * dz < r * r) return true; float s = ex * pz - ez * px; if (s < -1e-6f) pos = false; if (s > 1e-6f) neg = false;
            }
            return pos != neg; // inside; a wall seen from above has no inside
        }
    }

    /// <summary>Works out where people can really be. Call it after Build with a detailed mesh that was kept.</summary>
    public OutPlan Outdoors()
    {
        if (!Peopled(S.Look) || Near.Mute || Near.Indices == 0) return OutPlan.None; var r = new Rng(S.Seed * 31 + (int)S.Look * 977 + S.WidthCells); var posts = new List<Post>(); var parties = new List<Party>(); var strolls = new List<Stroll>(); bool park = GreenLook(S.Look); const float body = 0.28f;
        var floors = new List<Floor>(); foreach (var n in _nooks) floors.Add(new Floor(n.X, n.X0, n.Z0, n.X1, n.Z1, n.X1 - n.X0 > 6 ? 0.1f : 0.07f, 0.07f, 0.1f, 1.8f, body));
        // Chairs of one table share a floor; it only asks whether the back, chest and head are clear.
        var sets = new List<(int from, int n)>(); for (int i = 0; i < _chairs.Count; i++) if (i > 0 && _chairs[i].Set == _chairs[i - 1].Set) sets[^1] = (sets[^1].from, sets[^1].n + 1); else sets.Add((i, 1));
        int seats = floors.Count; foreach (var (from, n) in sets) { float x0 = 1e9f, x1 = -1e9f, z0 = 1e9f, z1 = -1e9f; for (int i = from; i < from + n; i++) { var p = _chairs[i].Pos; x0 = MathF.Min(x0, p.X); x1 = MathF.Max(x1, p.X); z0 = MathF.Min(z0, p.Z); z1 = MathF.Max(z1, p.Z); } floors.Add(new Floor(new Transform3D(Basis.Identity, new Vector3(0, _chairs[from].Pos.Y, 0)), x0 - 0.8f, z0 - 0.8f, x1 + 0.8f, z1 + 0.8f, 0.08f, 0.2f, 0.64f, 1.45f, 0.13f)); }
        Floor lawn = null; float lw = _lotW / 2; if (park) floors.Add(lawn = new Floor(new Transform3D(Basis.Identity, new Vector3(0, Ground, 0)), -lw, -hd, lw, hd, 0.2f, 0.29f, 0.31f, 1.85f, body)); if (floors.Count == 0) return OutPlan.None;
        Survey(floors);
        // Nobody stands where somebody else has their legs.
        for (int i = 0; i < _nooks.Count; i++) foreach (var c in _chairs) { var q = floors[i].Back * (c.Pos + c.Dir * 0.36f); if (MathF.Abs(q.Y) < 0.6f) floors[i].Block(q.X, q.Z, 0.32f); }
        for (int i = 0; i < _nooks.Count; i++) Settle(_nooks[i], floors[i], ref r, posts, parties);
        for (int i = 0; i < sets.Count; i++)
        {
            var (from, n) = sets[i]; var f = floors[seats + i]; int at = posts.Count; for (int k = from; k < from + n; k++)
            {
                var c = _chairs[k]; if (f.Hit(c.Pos.X, c.Pos.Z)) continue; float feet = c.Pos.Y; if (!f.Level(c.Pos.X + c.Dir.X * 0.42f, c.Pos.Z + c.Dir.Z * 0.42f, out float y)) continue; feet += y; // no floor where the feet go
                if (MathF.Abs(y) > 0.07f) continue; posts.Add(new Post(new Vector3(c.Pos.X, feet, c.Pos.Z), c.Dir, true, 0, c.Fit, c.Pivot, c.Snug)); lawn?.Block(c.Pos.X + c.Dir.X * 0.4f, c.Pos.Z + c.Dir.Z * 0.4f, 0.3f);
            }
            if (posts.Count > at) { var p = _chairs[from].Pos; parties.Add(new Party(park ? Swing(p.X, p.Z) ? Haunt.Play : Haunt.Lawn : Shared(S.Look) && p.Y < 1 ? Haunt.Court : p.Y > 3 ? Haunt.Roof : Haunt.Patio, at, posts.Count - at, false, Lamplight(p.X, p.Z))); }
        }
        if (park) { Paths(lawn, strolls); Gather(lawn, strolls, ref r, posts, parties); }
        return posts.Count + strolls.Count == 0 ? OutPlan.None : new OutPlan { Posts = posts.ToArray(), Parties = parties.ToArray(), Strolls = strolls.ToArray() };
    }
    bool Lamplight(float x, float z) { foreach (var l in _lamps) if ((l.X - x) * (l.X - x) + (l.Y - z) * (l.Y - z) < 20) return true; return false; }
    bool Swing(float x, float z) { if (S.Look == Look.Playground) return true; foreach (var l in _swings) if ((l.X - x) * (l.X - x) + (l.Y - z) * (l.Y - z) < 120) return true; return false; }

    /// <summary>Goes through the triangles once and hands each to the floors it is near.</summary>
    void Survey(List<Floor> floors)
    {
        const float side = 4; int nx = (int)(_lotW / side) + 5, nz = (int)(D / side) + 5; float ox = -_lotW / 2 - 8, oz = -hd - 8; var by = new List<Floor>[nx * nz];
        int Ix(float x) => Math.Clamp((int)((x - ox) / side), 0, nx - 1); int Iz(float z) => Math.Clamp((int)((z - oz) / side), 0, nz - 1);
        foreach (var f in floors)
        {
            var x = f.Back.AffineInverse(); float x0 = 1e9f, x1 = -1e9f, z0 = 1e9f, z1 = -1e9f; for (int k = 0; k < 4; k++) { var p = x * new Vector3(f.X0 + (k % 2) * f.W * f.C, 0, f.Z0 + (k / 2) * f.H * f.C); x0 = MathF.Min(x0, p.X); x1 = MathF.Max(x1, p.X); z0 = MathF.Min(z0, p.Z); z1 = MathF.Max(z1, p.Z); }
            for (int j = Iz(z0 - f.R); j <= Iz(z1 + f.R); j++) for (int i = Ix(x0 - f.R); i <= Ix(x1 + f.R); i++) (by[j * nx + i] ??= new()).Add(f);
            foreach (var t in Trees) { var p = f.Back * new Vector3(t.X, 0, t.Z); f.Block(p.X, p.Z, t.Kind == 4 ? 0.6f * t.Height : t.Kind == 3 ? MathF.Min(1.7f, 0.2f * t.Height) : t.Height < 5 ? 0.24f * t.Height : 0.35f); }
        }
        for (int i = 0; i + 2 < Near.Indices; i += 3)
        {
            int ia = Near.I[i]; var a = Near.P[ia]; var b = Near.P[Near.I[i + 1]]; var c = Near.P[Near.I[i + 2]]; float lo = MathF.Min(a.Y, MathF.Min(b.Y, c.Y)), hi = MathF.Max(a.Y, MathF.Max(b.Y, c.Y)); byte skin = (Kind)Near.C1[ia * 4] == Kind.Water ? (byte)255 : Near.C0[ia * 4 + 3];
            int i0 = Ix(MathF.Min(a.X, MathF.Min(b.X, c.X))), i1 = Ix(MathF.Max(a.X, MathF.Max(b.X, c.X))), j0 = Iz(MathF.Min(a.Z, MathF.Min(b.Z, c.Z))), j1 = Iz(MathF.Max(a.Z, MathF.Max(b.Z, c.Z)));
            for (int j = j0; j <= j1; j++) for (int k = i0; k <= i1; k++) { if (by[j * nx + k] is not { } l) continue; foreach (var f in l) { if (f.Seen == i) continue; f.Seen = i; if (hi < f.LotLo || lo > f.LotHi) continue; f.Add(a, b, c, Near.N[ia], skin); } }
        }
    }

    /// <summary>One, two or three people on a balcony, porch or deck; a big terrace takes a few groups. The first stands at the railing.</summary>
    static void Settle(in Nook n, Floor f, ref Rng r, List<Post> posts, List<Party> parties)
    {
        float area = (n.X1 - n.X0) * (n.Z1 - n.Z0); int groups = Math.Clamp((int)(area / 13), 1, 3), most = area < 2.6f ? 1 : area < 5 ? 2 : 3; var taken = new List<Vector2>(); for (int g = 0; g < groups; g++)
        {
            int from = posts.Count; var mine = new List<Vector2>(); for (int k = 0; k < most; k++)
            {
                float best = -1e9f; Vector2 at = default; float y = 0; for (int i = 0; i < f.Top.Length; i++)
                {
                    if (f.Bad[i] || f.Top[i] < -1e8f) continue; var (x, z) = f.At(i); float s = r.F() * 0.7f + (n.Rail > 0 ? (z - n.Z0) * (k == 0 ? 3 : 1.2f) : 0); bool ok = true; foreach (var t in taken) if ((t - new Vector2(x, z)).LengthSquared() < 6.8f) { ok = false; break; } if (!ok) continue; float d = 9; foreach (var t in mine) d = MathF.Min(d, (t - new Vector2(x, z)).Length()); if (k > 0) { if (d is < 0.76f or > 1.6f) continue; s -= MathF.Abs(d - 0.95f) * 2.5f; }
                    if (s > best && f.Free(x, z, true, out float h)) { best = s; at = new Vector2(x, z); y = h; }
                }
                if (best < -1e8f) break; float rail = 0; if (n.Rail > 0 && n.Z1 - at.Y < 0.55f && f.Hit(at.X, n.Z1 - 0.04f) && f.Hit(at.X - 0.2f, n.Z1 - 0.04f) && f.Hit(at.X + 0.2f, n.Z1 - 0.04f)) { float z = n.Z1 - 0.31f; if (f.Free(at.X, z, true, out float h)) { at.Y = z; y = h; rail = n.Rail - h; } }
                mine.Add(at); posts.Add(new Post(n.X * new Vector3(at.X, y, at.Y), (n.X.Basis * Vector3.Back).Normalized(), false, rail, n.Fit, n.Pivot, n.Snug));
            }
            if (posts.Count == from) break; taken.AddRange(mine); parties.Add(new Party(n.What, from, posts.Count - from, false, false));
        }
    }

    /// <summary>Cuts the paths of a park into stretches with room to walk.</summary>
    void Paths(Floor f, List<Stroll> strolls)
    {
        foreach (var (raw, closed) in _ways)
        {
            var p = raw; if (closed) { p = new Vector2[raw.Length + 1]; raw.CopyTo(p, 0); p[^1] = raw[0]; } var line = new List<Vector2>(); int fine = (p.Length - 1) * 40; float acc = 0; var last = p[0]; line.Add(last); for (int i = 1; i <= fine; i++) { var c = Curve(p, (float)i * (p.Length - 1) / fine); acc += c.DistanceTo(last); last = c; if (acc >= 0.5f) { line.Add(c); acc = 0; } } if (line.Count < 8) continue;
            var ok = new bool[line.Count]; var wide = new bool[line.Count]; var h = new float[line.Count]; int good = 0; for (int i = 0; i < line.Count; i++)
            {
                var d = (line[Math.Min(i + 1, line.Count - 1)] - line[Math.Max(i - 1, 0)]).Normalized(); var s = new Vector2(-d.Y, d.X); var c = line[i]; bool At(float q, out float y) => f.Free(c.X + s.X * q, c.Y + s.Y * q, true, out y); ok[i] = At(0, out float y0) & At(0.5f, out float y1) & At(-0.5f, out float y2); wide[i] = ok[i] && At(0.85f, out _) && At(-0.85f, out _); h[i] = Ground + y0; if (ok[i]) good++;
            }
            if (closed && good == line.Count) { Put(0, line.Count, true); continue; }
            for (int i = 0; i < line.Count;) { if (!ok[i]) { i++; continue; } int j = i; while (j < line.Count && ok[j]) j++; if (j - i >= 18) Put(i, j, false); i = j; }
            void Put(int a, int b, bool loop) { var l = new Vector3[b - a]; bool w = true; for (int i = a; i < b; i++) { l[i - a] = new Vector3(line[i].X, h[i], line[i].Y); w &= wide[i]; } strolls.Add(new Stroll(l, loop, w, _snug, Haunt.Walk)); }
        }
    }

    /// <summary>Friends on the grass and on squares: rings of two to four, and some on their own. Most stay near a path, nobody stands on one.</summary>
    void Gather(Floor f, List<Stroll> strolls, ref Rng r, List<Post> posts, List<Party> parties)
    {
        float hx = _lotW / 2 - 1.6f, hz = hd - 1.6f, area = _lotW * D; int most = Math.Clamp((int)(area / 48), 6, 70); bool hard = S.Look is Look.SportsCourts; var mid = new List<Vector2>(); Span<Vector2> at = stackalloc Vector2[4]; Span<float> y = stackalloc float[4];
        for (int t = 0; t < most * 30 && mid.Count < most; t++)
        {
            var c = new Vector2(r.F(-hx, hx), r.F(-hz, hz)); float chance = r.F(), turn = r.F(0, MathF.Tau), size = r.F(); float way = 99; foreach (var s in strolls) foreach (var q in s.Pts) way = MathF.Min(way, (q.X - c.X) * (q.X - c.X) + (q.Z - c.Y) * (q.Z - c.Y)); way = MathF.Sqrt(way); if (strolls.Count > 0 && (way < 1.9f || chance > (way < 6 ? 1 : way < 9.9f ? 0.6f : 0.3f))) continue;
            bool ok = true; foreach (var m in mid) if ((m - c).LengthSquared() < 17) { ok = false; break; } if (!ok) continue; int n = size < 0.22f ? 1 : size < 0.62f ? 2 : size < 0.87f ? 3 : 4; float ring = n switch { 1 => 0, 2 => 0.5f, 3 => 0.58f, _ => 0.72f };
            for (int k = 0; k < n && ok; k++) { float a = turn + k * MathF.Tau / n + r.F(-0.16f, 0.16f), d = ring * r.F(0.94f, 1.12f); at[k] = c + new Vector2(MathF.Sin(a), MathF.Cos(a)) * d; ok = f.Free(at[k].X, at[k].Y, hard, out y[k]); } if (!ok) continue;
            int from = posts.Count; for (int k = 0; k < n; k++) { var d = n == 1 ? new Vector2(MathF.Sin(turn), MathF.Cos(turn)) : (c - at[k]).Normalized(); posts.Add(new Post(new Vector3(at[k].X, Ground + y[k], at[k].Y), new Vector3(d.X, 0, d.Y), false, 0, Fit.Warp, default, _snug)); }
            mid.Add(c); parties.Add(new Party(Swing(c.X, c.Y) ? Haunt.Play : Haunt.Lawn, from, n, n > 1, Lamplight(c.X, c.Y)));
        }
    }
}

public static partial class BuildingFactory
{
    /// <summary>Where people can be outside on a lot of this kind, or null while its detailed mesh has not been made yet.</summary>
    internal static OutPlan Outdoors(BuildingSpec spec) => Cache.TryGetValue(Reduce(spec), out var e) ? e.People : null;
    /// <summary>The true size of the shape that is drawn, for bending it.</summary>
    internal static Outline LineOf(BuildingSpec spec, Vector4 front, Vector4 back) { spec = Reduce(spec); return new Outline(new Vector2(spec.WidthCells, spec.DepthCells) * 8, front, back); }
}

public partial class BuildingView
{
    /// <summary>Whether this building shows its detailed mesh right now. Only that one has balconies.</summary>
    internal static bool Detailed(Building b) => b.View is View v && v.Near.IsValid;
    /// <summary>For tests: the detailed mesh of a building, bent to its lot.</summary>
    internal static ArrayMesh Bent(Building b) => b.View is View v ? BuildingFactory.Fitted(b.Shape, Lot(v)) : null;
}
