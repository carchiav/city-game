using System;
using System.Collections.Generic;
using Godot;

namespace CityGame;

/// <summary>
/// The real shape of a lot, in lot space. Streets bend, so a lot can be far wider at the back than in front, or run to a point.
/// The ground and buildings that stand wall to wall follow the whole lot. Courts, drives and free-standing shops keep to a calmer
/// outline inside it, the snug one, which never gets much wider than the front; what lies beyond is garden.
/// bld_uber.gdshader does the same sums for meshes that the graphics card bends.
/// </summary>
readonly struct Outline
{
    /// <summary>How much wider than the front the snug outline may be at the back.</summary>
    const float Ease = 1.15f;
    /// <summary>Corners seen from the street: front, back, and the back corners of the snug outline.</summary>
    public readonly Vector2 Fl, Fr, Bl, Br, Sl, Sr, Size;
    /// <summary>Exactly the plain rectangle. Bent: so far from it that bays and drives are laid out anew.</summary>
    public readonly bool Plain, Bent, Wide;

    public Outline(Vector2 size, Vector4 f, Vector4 b)
    {
        var h = size * 0.5f; Size = size; Fl = new(f.X - h.X, f.Y + h.Y); Fr = new(h.X + f.Z, h.Y + f.W); Bl = Sl = new(b.X - h.X, b.Y - h.Y); Br = Sr = new(h.X + b.Z, b.W - h.Y);
        Plain = MathF.Abs(f.X) + MathF.Abs(f.Y) + MathF.Abs(f.Z) + MathF.Abs(f.W) + MathF.Abs(b.X) + MathF.Abs(b.Y) + MathF.Abs(b.Z) + MathF.Abs(b.W) <= 0.001f; if (Plain) return;
        float front = Fl.DistanceTo(Fr), w = Bl.DistanceTo(Br), most = Ease * MathF.Max(front, 0.9f * size.X);
        if (w > most) { Wide = true; var e = (Br - Bl) / w; float t = Math.Clamp(((Fl.X + Fr.X) * 0.5f - Bl.X) / MathF.Max(e.X, 0.2f), most * 0.5f, w - most * 0.5f); Sl = Bl + e * (t - most * 0.5f); Sr = Sl + e * most; }
        static bool Off(float real, float plain) => MathF.Abs(real / plain - 1) > 0.04f; var x = (Fr - Fl).Normalized();
        Bent = Wide || Off(front, size.X) || Off(w, size.X) || Off(Fl.DistanceTo(Bl), size.Y) || Off(Fr.DistanceTo(Br), size.Y) || MathF.Abs(x.Dot((Fl - Bl).Normalized())) > 0.06f || MathF.Abs(x.Dot((Fr - Br).Normalized())) > 0.06f;
    }

    /// <summary>Where a point of the plain rectangle ends up.</summary>
    public Vector2 Map(float x, float z, bool snug) { float u = x / Size.X + 0.5f, v = z / Size.Y + 0.5f; return (snug ? Sl.Lerp(Sr, u) : Bl.Lerp(Br, u)).Lerp(Fl.Lerp(Fr, u), v); }
    /// <summary>The same, with what one metre across and one metre towards the street turn into there.</summary>
    public Vector2 Map(float x, float z, bool snug, out Vector2 jx, out Vector2 jz)
    {
        Vector2 bl = snug ? Sl : Bl, br = snug ? Sr : Br; float u = x / Size.X + 0.5f, v = z / Size.Y + 0.5f; jx = (br - bl).Lerp(Fr - Fl, v) / Size.X; jz = (Fl - bl).Lerp(Fr - br, u) / Size.Y; return bl.Lerp(br, u).Lerp(Fl.Lerp(Fr, u), v);
    }
    /// <summary>Where a point goes that belongs to a stiff thing hanging on a pivot.</summary>
    public Vector2 Stiff(Vector2 pivot, float x, float z, bool snug)
    {
        var at = Map(pivot.X, pivot.Y, snug, out var jx, out var jz); float lx = MathF.Max(jx.Length(), 0.05f), det = MathF.Max(jx.X * jz.Y - jx.Y * jz.X, 0.02f), s = Math.Clamp(MathF.Min(lx, det / lx), 0.3f, 1); var t = jx / lx; return at + t * ((x - pivot.X) * s) + new Vector2(-t.Y, t.X) * ((z - pivot.Y) * s);
    }

    /// <summary>Trees and bushes for the ground beside the snug outline, in lot space.</summary>
    public List<TreeInst> SpareTrees(int seed)
    {
        var l = new List<TreeInst>(); if (!Wide) return l; var r = new Rng(seed);
        for (int k = 0; k < 2; k++)
        {
            Vector2 a = k == 0 ? Sl : Sr, b = k == 0 ? Bl : Br, f = k == 0 ? Fl : Fr; float w = a.DistanceTo(b), deep = f.DistanceTo((a + b) * 0.5f); if (w < 3.5f) continue;
            for (float d = r.F(2f, 4f); d < deep * 0.72f; d += r.F(6f, 9f)) for (float x = r.F(1.8f, 5f); x < w * (1 - d / deep) - 1.6f; x += r.F(6f, 11f)) { var p = a.Lerp(b, x / (w * (1 - d / deep))).Lerp(f, d / deep); bool bush = r.Chance(0.3f); l.Add(new TreeInst { X = p.X, Z = p.Y, Height = bush ? r.F(1.1f, 1.9f) : r.F(5f, 9.5f), Rot = r.F(0, MathF.Tau), Kind = (byte)(bush ? 4 : r.I(3)) }); }
        }
        return l;
    }
}

/// <summary>What a piece of a lot does when the lot is bent.</summary>
enum Stay : byte
{
    Bays, // a row of parking bays: as many as fit at their true size
    Lane, // a drive or path: keeps its width
    Line, // a hedge, fence or wall along a line: keeps its thickness (detailed mesh only)
}

/// <summary>
/// A piece of a lot with a true size. Near and Far are its first corners in the two meshes, End the corner after its last one in the
/// detailed mesh. The rectangle is in lot space; for a line it holds the two ends. Neck and Least: bays are left out when the lot keeps less
/// than this share of its width at that z, because no car could get past the building. Open: each bay is reached straight from the street.
/// </summary>
readonly record struct Piece(Stay What, int Near, int End, int Far, float X0, float Z0, float X1, float Z1, bool Snug, bool AlongX = false, int Dir = 0, float BayW = 0, int N = 0, float Neck = 0, float Least = 0, bool Open = false)
{
    /// <summary>
    /// Lays out a row of bays on a bent lot and returns how many fit. at: corner of the first bay on the street side (or the right side
    /// for a column), t: along the row, u: across it, w and d: size of a bay.
    /// </summary>
    public int Row(in Outline o, out Vector2 at, out Vector2 t, out Vector2 u, out float w, out float d)
    {
        var (x0, z0, x1, z1, col, snug) = (X0, Z0, X1, Z1, AlongX, Snug); var q = o; float len = col ? z1 - z0 : x1 - x0, dep = d = col ? x1 - x0 : z1 - z0;
        Vector2 P(float a, float b) => col ? q.Map(x1 - b, z1 - a, snug) : q.Map(x0 + a, z1 - b, snug); // a runs along the row, b across it
        float a0 = col ? z1 - o.Size.Y / 2 : -o.Size.X / 2 - x0, a1 = col ? z1 + o.Size.Y / 2 : o.Size.X / 2 - x0, b0 = col ? x1 - o.Size.X / 2 : z1 - o.Size.Y / 2, b1 = col ? x1 + o.Size.X / 2 : z1 + o.Size.Y / 2; // where the lot ends
        if (Least > 0) { q.Map(0, Neck, snug, out var across0, out _); if (across0.Length() < Least) { at = t = u = default; w = 1; return 0; } } // the drive past the building would be too narrow
        Vector2 m0 = P(0, dep / 2), m1 = P(len, dep / 2), mid = P(len / 2, dep / 2); t = (m1 - m0).Normalized(); u = new Vector2(t.Y, -t.X); w = len / N; at = m0; var along = t; var across = u; float A(Vector2 p) => (p - m0).Dot(along); float B(Vector2 p) => (p - mid).Dot(across);
        if (B(P(len / 2, dep)) - B(P(len / 2, 0)) < dep * 0.7f) return 0;
        // the free stretch: between the ends of the strip, and as far from the edges of the lot as planned
        float lo = MathF.Max(MathF.Max(A(P(0, 0)), A(P(0, dep))), A(P(a0, dep / 2)) + MathF.Min(-a0, 6)), hi = MathF.Min(MathF.Min(A(P(len, 0)), A(P(len, dep))), A(P(a1, dep / 2)) - MathF.Min(a1 - len, 6)), free = hi - lo, wish = MathF.Min(BayW, w); int n = (int)(free / wish + 0.03f); if (n <= 0) return 0;
        float s0 = B(P(len / 2, b0)) + MathF.Min(-b0, 3) + dep / 2, s1 = B(P(len / 2, b1)) - MathF.Min(b1 - dep, 3) - dep / 2, shift = s0 > s1 ? (s0 + s1) / 2 : Math.Clamp(0, s0, s1);
        w = MathF.Min(free / n, MathF.Max(2.85f, w)); at = m0 + t * (lo + (free - n * w) / 2) + u * (shift - dep / 2); return n;
    }

    /// <summary>The four corners of a drive that keeps its width, in the order of Lot.Flat.</summary>
    public void Lane(in Outline o, Span<Vector2> c)
    {
        float xm = (X0 + X1) / 2, half = (X1 - X0) / 2, l = MathF.Min(X0 + o.Size.X / 2, 3), r = MathF.Min(o.Size.X / 2 - X1, 3); Vector2 a = o.Map(xm, Z1, Snug, out var ja, out _), b = o.Map(xm, Z0, Snug, out var jb, out _), t = (a - b).Normalized(), s = new(t.Y, -t.X);
        for (int k = 0; k < 2; k++)
        {
            // the ends follow the lot line, not the drive
            float z = k == 0 ? Z1 : Z0; var m = k == 0 ? a : b; var e = (k == 0 ? ja : jb).Normalized(); float cut = 1 / MathF.Max(e.Dot(s), 0.4f), lo = (o.Map(-o.Size.X / 2, z, Snug) - m).Dot(e) + l + half * cut, hi = (o.Map(o.Size.X / 2, z, Snug) - m).Dot(e) - r - half * cut; m += e * (lo > hi ? (lo + hi) / 2 : Math.Clamp(0, lo, hi));
            c[k == 0 ? 0 : 3] = m - e * (half * cut); c[k == 0 ? 1 : 2] = m + e * (half * cut);
        }
    }

    /// <summary>Corner k (0 to 3) of a level piece on a bent lot.</summary>
    public void Corner(in Outline o, int k, ref Vector3 p, ref Vector3 n, ref Vector2 uv, ref Vector2 g, ref float bay)
    {
        Vector2 c; if (What == Stay.Bays) { int m = Row(o, out var at, out var t, out var u, out float w, out float d); c = at + (k is 1 or 2 ? t * (w * m) : Vector2.Zero) + (m > 0 && k >= 2 ? u * d : Vector2.Zero); g = new Vector2(k is 1 or 2 ? m : 0, k >= 2 ? 1 : 0); bay = w; }
        else { Span<Vector2> q = stackalloc Vector2[4]; Lane(o, q); c = q[k]; }
        p = new Vector3(c.X, p.Y, c.Y); n = Vector3.Up; uv = new Vector2(c.X, -c.Y);
    }

    /// <summary>A corner of a hedge or fence: the line goes with the lot, the thickness stays.</summary>
    public void Beside(in Outline o, ref Vector3 p, ref Vector3 n, ref Vector2 uv)
    {
        Vector2 a = new(X0, Z0), d = new(X1 - X0, Z1 - Z0); float len = d.Length(); d /= len; var v = new Vector2(p.X, p.Z) - a; float s = Math.Clamp(v.Dot(d), 0, len), side = v.X * -d.Y + v.Y * d.X, past = v.Dot(d) - s;
        var at = o.Map(a.X + d.X * s, a.Y + d.Y * s, Snug, out var jx, out var jz); var t = (jx * d.X + jz * d.Y).Normalized(); var r = new Vector2(-t.Y, t.X); var q = at + r * side + t * past; float along = n.X * d.X + n.Z * d.Y, off = n.X * -d.Y + n.Z * d.X;
        p = new Vector3(q.X, p.Y, q.Y); var h = t * along + r * off; n = new Vector3(h.X, n.Y, h.Y); if (MathF.Abs(n.Y) > 0.9f) uv = new Vector2(q.X, -q.Y);
    }
}

/// <summary>The way of a car from the street to a row of bays: points on a straight lot, the first on its front edge.</summary>
readonly record struct Way(Vector3[] At, bool Snug);

/// <summary>A place for a car that is not in a row of bays, such as on a driveway. Hold: how far it goes with the stiff house at Pivot instead of with the ground. Street: where its own drive leaves the street, if it has one.</summary>
readonly record struct Stand(Vector3 Pos, Vector3 Dir, Vector2 Pivot, float Hold, bool Snug, float Street = float.NaN)
{
    public Vector2 On(in Outline o, Vector3 p) { var g = o.Map(p.X, p.Z, Snug); return Hold > 0 ? g.Lerp(o.Stiff(Pivot, p.X, p.Z, Snug), Hold) : g; }
}

sealed partial class Lot
{
    /// <summary>Things with a true size, in the order they were drawn.</summary>
    public readonly List<Piece> Pieces = new();
    public readonly List<Stand> Stands = new(); /// <summary>For each tree whether it keeps to the snug outline.</summary>
    public readonly List<bool> Hugs = new();
    /// <summary>What follows keeps to the snug outline (see Outline). The ground of the lot is lawn. Pivot of the stiff thing being drawn.</summary>
    bool _snug, _lawn; Vector2 _pivot;
    /// <summary>One more place for a car, where the things around it are drawn.</summary>
    void Put(ParkingSpot s, float street = float.NaN) { Spots.Add(s); Stands.Add(new Stand(s.Pos, s.Dir, _pivot, _fit == Fit.Warp ? 0 : 1, _snug, street)); }

    /// <summary>Lots whose building stands on its own and that are laid out within the snug outline altogether. Houses keep their gardens up to the fence; buildings that stand wall to wall fill the lot.</summary>
    internal static bool Loose(Look l) => l is Look.Diner or Look.StripMall or Look.OfficePark or Look.OfficeSmall or Look.TechCampus or Look.GardenApartment or Look.OfficeWarehouse || l is >= Look.Workshop and <= Look.Refinery or >= Look.LightFactory and <= Look.Distribution
        || l is >= Look.GasStation and <= Look.MedicalPlaza and not (Look.BoutiqueRow or Look.Flagship or Look.DepartmentStore or Look.FoodHall or Look.Cinema or Look.Showroom or Look.Convenience or Look.Taproom or Look.PatioRestaurant);

    /// <summary>Whether what is drawn now stands where it stands in the lot, not turned into a frame.</summary>
    bool Level(out Vector3 o) { o = X.Origin; return _fit == Fit.Warp && X.Basis.X.X > 0.9999f && X.Basis.Z.Z > 0.9999f; }
    void Note(Stay what, int near, int far, float x0, float z0, float x1, float z1, bool alongX = false, int dir = 0, float bayW = 0, int n = 0)
    {
        if (Level(out var o)) Pieces.Add(new Piece(what, (To & Lod.Near) != 0 ? near : -1, Near.Verts, (To & Lod.Far) != 0 ? far : -1, x0 + o.X, z0 + o.Z, x1 + o.X, z1 + o.Z, _snug, alongX, dir, bayW, n, _neck, _least, _open));
    }

    /// <summary>The ways cars take from the street to the bays, for whoever moves them.</summary>
    public readonly List<Way> Ways = new();
    /// <summary>Records where cars drive: from the front edge of the lot to the end of an aisle, down the middle of the lane. The ground has to be paved and free.</summary>
    void Route(params (float x, float z)[] p) { var at = new Vector3[p.Length]; for (int i = 0; i < at.Length; i++) at[i] = new(p[i].x + X.Origin.X, 0.08f, p[i].z + X.Origin.Z); Ways.Add(new Way(at, _snug)); }
    /// <summary>The same for a way that climbs.</summary>
    void RouteUp(List<Vector3> p) => Ways.Add(new Way(p.ToArray(), _snug));

    // ------------------------------------------------------------ a drive beside a building that otherwise fills its lot

    /// <summary>Side of the lot with a drive to the court behind (-1 left, 0 none, 1 right), how much width it takes, and how far the rest of the lot has moved over for it.</summary>
    int _lane; float _laneW, _shift;
    /// <summary>For the bays that follow: where the way to them is narrowest (z), and how much of its width the lot must keep there for a car to pass. 0: always.</summary>
    float _neck, _least;
    /// <summary>The bays that follow lie right at the street: cars turn into each of them from there.</summary>
    bool _open;

    /// <summary>
    /// Call when the depth of a building is known and before anything is drawn at its width: if there will be cars behind it, the building
    /// gives up a strip at one side for the drive. From here on W and hw are those of the rest of the lot. RearCourt lays out the drive.
    /// </summary>
    void MakeLane(float zB, int kind)
    {
        float d = zB + hd; if (kind == 2 || W < 15.9f || d < 6.2f) return; _lane = Var % 2 == 0 ? 1 : -1; _laneW = W > 39 && d > 11.7f ? 6.4f : 3.8f; _snug = true; if (!_lawn) SideLawns(-hd, hd); Squeeze(_laneW);
    }
    /// <summary>What follows is drawn in the part of the lot that is left beside a strip of this width on the side of the drive.</summary>
    void Squeeze(float strip) { _shift = -_lane * strip / 2; W = _lotW - strip; hw = W / 2; Push(_shift, 0, 0); }
    void Unsqueeze() { Pop(); _shift = 0; W = _lotW; hw = W / 2; }

    /// <summary>The floors above the drive when a building closes the street all the same: a gateway with a wall on the lot line.</summary>
    void Gateway(in Front f, float zB, float zF, float gh, float fh, int floors)
    {
        if (_lane == 0) return; var lod = To; float a = _lane > 0 ? hw : -hw - _laneW, b = a + _laneW, w0 = _lane > 0 ? b - 0.3f : a; Slice(f, a, b, zB, zF, gh, fh, floors, new Cut { Left = _lane < 0, Right = _lane > 0, Roof = -1 }); Quad(new(a, gh, zB), new(b, gh, zB), new(b, gh, zF), new(a, gh, zF), OffWhite.Lit(0.25f), 0.6f, 0.6f);
        Box(w0, 0, zB, w0 + 0.3f, gh, zF, f.Base, Side.Ring); Box(a, gh - 0.4f, zF - 0.3f, b, gh, zF + 0.02f, f.Base, Side.Front | Side.Back | Side.Bottom); To = lod & Lod.Near; for (float z = zF - 2.5f; z > zB + 1; z -= 5) BoxC((a + b) / 2, gh - 0.06f, z, 0.9f, 0.06f, 0.2f, LampGlow, Side.Bottom | Side.Front | Side.Back); To = lod;
    }

    /// <summary>A drive or path from z0 to z1 that is as wide on a bent lot as on a straight one.</summary>
    void Lane(float x0, float z0, float x1, float z1, Mat m, float y = 0.078f) { int near = Near.Verts, far = Far.Verts; Flat(x0, z0, x1, z1, y, m); Note(Stay.Lane, near, far, x0, z0, x1, z1); }

    /// <summary>A car on a drive in front of a house that stands stiff on its pivot, with its door at zDoor.</summary>
    void Park(float x, float z, float dir, Vector2 pivot, float zDoor)
    {
        var p = new Vector3(x, 0.08f, z); var d = new Vector3(0, 0, dir); Spots.Add(new(p, d)); Stands.Add(new Stand(p, d, pivot, Math.Clamp((hd - z) / MathF.Max(hd - zDoor, 0.5f), 0, 1), _snug, x));
    }

    /// <summary>Lawn between the snug outline and the real side lines of the lot. Nothing on a straight lot.</summary>
    void SideLawns(float z0, float z1)
    {
        bool was = _snug; for (int l = 0; l < 2; l++)
        {
            if ((To & (Lod)(1 << l)) == 0) continue; var buf = l == 0 ? Near : Far;
            for (int k = -1; k <= 1; k += 2)
            {
                int i = buf.Verts; for (int j = 0; j < 4; j++) { _snug = j is 1 or 2 == k < 0; var p = new Vector3(k * hw, 0.066f, j < 2 ? z1 : z0); Vert(buf, p, Vector3.Up, new Vector2(p.X, -p.Z), default, Lawn, 1, 0); }
                buf.Tri(i, i + 1, i + 2); buf.Tri(i, i + 2, i + 3);
            }
        }
        _snug = was;
    }
}
