using System;
using System.Collections.Generic;
using Godot;

namespace CityGame;
/// <summary>
/// A place where a parked car fits, in lot space. Drive: which of the lot's drives leads to it (BuildingFactory.Parking), or -1.
/// Along: metres from the street along that drive to the point in front of the bay.
/// </summary>
public readonly record struct ParkingSpot(Vector3 Pos, Vector3 Dir, int Drive = -1, float Along = 0);
/// <summary>Where cars stand on a lot and how they get there. Each drive is a line of points in lot space from the front edge of the lot to the end of an aisle, wide enough for a car all along.</summary>
public sealed record LotParking(ParkingSpot[] Spots, Vector3[][] Drives) { public static readonly LotParking None = new(Array.Empty<ParkingSpot>(), Array.Empty<Vector3[]>()); }

/// <summary>The way of a car from the street to a row of bays: points on a straight lot, the first on its front edge. Pivots: what each point past the street goes with, when that is something stiff. Keep: stays as far from the side of the lot as planned, like the bays beside it.</summary>
readonly record struct Way(Vector3[] At, bool Snug, Vector2[] Pivots = null, bool Keep = false)
{
    /// <summary>Point k on a lot.</summary>
    public Vector3 On(in Outline o, int k)
    {
        var p = At[k]; if (Pivots != null && k > 0) { var s = o.Stiff(Pivots[k], p.X, p.Z, Snug); return new Vector3(s.X, p.Y, s.Y); }
        var g = o.Map(p.X, p.Z, Snug, out var across, out _); float side = o.Size.X / 2 - MathF.Abs(p.X), w = across.Length(); if (Keep && side < 4 && w < 1 && w > 0.01f) g -= across / w * (MathF.Sign(p.X) * side * (1 - w)); return new Vector3(g.X, p.Y, g.Y);
    }
}
/// <summary>A wall of something stiff at the height of a car. On a bent lot it may end up in a drive that follows the ground.</summary>
readonly record struct Solid(Vector2 A, Vector2 B, Vector2 Pivot, bool Snug);

/// <summary>Everything about cars on one model: rows of bays, single places, the drives to them and the walls beside those.</summary>
sealed class LotPlan
{
    public static readonly LotPlan None = new(); const float Half = 1.3f; // half the width a car needs, and a little for window frames
    public Piece[] Rows = Array.Empty<Piece>(); public Stand[] Stands = Array.Empty<Stand>(); public Way[] Ways = Array.Empty<Way>(); public Solid[] Solids = Array.Empty<Solid>();
    public static LotPlan Of(Lot l) => l.Spots.Count == 0 ? None : new LotPlan { Rows = l.Pieces.FindAll(p => p.What == Stay.Bays).ToArray(), Stands = l.Stands.ToArray(), Ways = l.Ways.ToArray(), Solids = l.Solids.ToArray() };

    /// <summary>Whether the lot is so bent that a wall stands in a drive. Then it goes without cars, except those with a free drive of their own.</summary>
    public bool Shut(in Outline o)
    {
        if (!o.Bent || Solids.Length == 0) return false; var lay = Lay(o, out int shared); for (int i = 0; i < shared; i++) for (int k = 0; k + 1 < lay.Drives[i].Length; k++) if (Hit(o, lay.Drives[i][k], lay.Drives[i][k + 1])) return true; return false;
    }
    bool Hit(in Outline o, Vector3 from, Vector3 to, float half = Half)
    {
        Vector2 a = new(from.X, from.Z), d = new Vector2(to.X, to.Z) - a; float len = d.Length(); if (len < 0.01f) return false; d /= len; var n = new Vector2(-d.Y, d.X);
        foreach (var s in Solids)
        {
            // the wall in the frame of the lane, cut to its length, against its width
            Vector2 p = o.Stiff(s.Pivot, s.A.X, s.A.Y, s.Snug) - a, q = o.Stiff(s.Pivot, s.B.X, s.B.Y, s.Snug) - a; float u0 = p.Dot(d), u1 = q.Dot(d), v0 = p.Dot(n), v1 = q.Dot(n); if (MathF.Max(u0, u1) < 0 || MathF.Min(u0, u1) > len) continue;
            if (MathF.Abs(u1 - u0) > 0.01f) { float V(float u) => v0 + (v1 - v0) * Math.Clamp((u - u0) / (u1 - u0), 0, 1); (v0, v1) = (V(Math.Clamp(u0, 0, len)), V(Math.Clamp(u1, 0, len))); } if (MathF.Min(v0, v1) < half && MathF.Max(v0, v1) > -half) return true;
        }
        return false;
    }

    /// <summary>Lays out places and drives on a lot and finds the drive for each place.</summary>
    public LotParking Lay(in Outline o) => Lay(o with { Shut = Shut(o) }, out _);
    /// <summary>shared: how many of the drives, which come first, lead to rows and not to a single place.</summary>
    LotParking Lay(in Outline o, out int shared)
    {
        var l = new List<ParkingSpot>(32); var lines = new List<Vector3[]>(); shared = Ways.Length; foreach (var w in Ways) { var q = new Vector3[w.At.Length]; for (int k = 0; k < q.Length; k++) q[k] = w.On(o, k); lines.Add(q); }
        var fl = o.Fl; var across = (o.Fr - o.Fl).Normalized(); void Own(ParkingSpot s, Vector2 street) { lines.Add(new[] { new Vector3(street.X, 0.08f, street.Y), s.Pos }); l.Add(s with { Drive = lines.Count - 1, Along = lines[^1][0].DistanceTo(s.Pos) }); }
        foreach (var p in Rows)
        {
            Vector2 at, t, u; float w, d; int n = p.N; if (o.Bent) n = p.Row(o, out at, out t, out u, out w, out d);
            else { at = p.AlongX ? new(p.X1, p.Z1) : new(p.X0, p.Z1); t = p.AlongX ? new(0, -1) : new(1, 0); u = p.AlongX ? new(-1, 0) : new(0, -1); w = (p.AlongX ? p.Z1 - p.Z0 : p.X1 - p.X0) / n; d = p.AlongX ? p.X1 - p.X0 : p.Z1 - p.Z0; }
            for (int i = 0; i < n; i++)
            {
                Vector2 c = at + t * (w * (i + 0.5f)) + u * (d / 2), h = c - u * p.Dir; if (!o.Bent) { c = o.Map(c.X, c.Y, p.Snug); h = o.Map(h.X, h.Y, p.Snug); } h = (h - c).Normalized(); var s = new ParkingSpot(new Vector3(c.X, 0.085f, c.Y), new Vector3(h.X, 0, h.Y));
                if (!p.Open) { l.Add(s); continue; } var side = new Vector2(-across.Y, across.X); Own(s, c + h * ((fl - c).Dot(side) / h.Dot(side)));
            }
        }
        foreach (var s in Stands) { bool own = !float.IsNaN(s.Street); if (o.Shut && !own) continue; var c = s.On(o, s.Pos); var h = (s.On(o, s.Pos + s.Dir) - c).Normalized(); var q = new ParkingSpot(new Vector3(c.X, s.Pos.Y, c.Y), new Vector3(h.X, 0, h.Y)); if (!own) { l.Add(q); continue; } var street = o.Map(s.Street, o.Size.Y / 2, s.Snug); if (!o.Bent || !Hit(o, new(street.X, 0, street.Y), q.Pos) && !Hit(o, q.Pos + q.Dir * 2, q.Pos - q.Dir * 2, 0.85f)) Own(q, street); } // no car where the house stands in the way

        var ends = new float[lines.Count]; for (int i = 0; i < l.Count; i++)
        {
            // the drive that passes closest in front of either end of the bay
            var s = l[i]; if (s.Drive >= 0) { ends[s.Drive] = s.Along; continue; } float best = 4.4f, along = 0; int which = -1;
            for (int k = 0; k < 2; k++) { var m = s.Pos + s.Dir * (k == 0 ? 2.5f : -2.5f); for (int w = 0; w < shared; w++) { var q = lines[w]; float at = 0; for (int j = 0; j + 1 < q.Length; j++) { var v = q[j + 1] - q[j]; float len = v.Length(), t = Math.Clamp((m - q[j]).Dot(v) / (len * len), 0, 1), d = m.DistanceTo(q[j] + v * t); if (d < best - 0.01f) { best = d; which = w; along = at + t * len; } at += len; } } }
            l[i] = s with { Drive = which, Along = along }; if (which >= 0) ends[which] = MathF.Max(ends[which], along);
        }
        // drives end at their last bay, and those without a bay go
        var name = new int[lines.Count]; int kept = 0, first = 0; for (int i = 0; i < name.Length; i++) { name[i] = -1; /* a bay whose drive goes is reached straight from the street */ if (ends[i] <= 0) continue; name[i] = kept; if (i < shared) first++; lines[kept++] = Cut(lines[i], ends[i]); } shared = first; lines.RemoveRange(kept, lines.Count - kept); for (int i = 0; i < l.Count; i++) if (l[i].Drive >= 0) l[i] = l[i] with { Drive = name[l[i].Drive] };
        return new LotParking(l.ToArray(), lines.ToArray());
    }
    static Vector3[] Cut(Vector3[] q, float end)
    {
        float at = 0; for (int j = 0; j + 1 < q.Length; j++) { float len = q[j].DistanceTo(q[j + 1]); if (at + len < end - 0.01f) { at += len; continue; } var r = q[..(j + 2)]; r[^1] = q[j].Lerp(q[j + 1], Math.Clamp((end - at) / len, 0, 1)); return r; } return q;
    }
}

sealed partial class Lot
{    /// <summary>The ways cars take from the street to the bays, for whoever moves them.</summary>
    public readonly List<Way> Ways = new();
    /// <summary>Records where cars drive: from the front edge of the lot to the end of an aisle, down the middle of the lane. The ground has to be paved and free.</summary>
    void Route(params (float x, float z)[] p) { foreach (var (rx, rz) in p) if (rz > hd - 0.7f) Mouth(rx - 1.7f, rx + 1.7f, rz); var at = new Vector3[p.Length]; for (int i = 0; i < at.Length; i++) at[i] = new(p[i].x + X.Origin.X, 0.08f, p[i].z + X.Origin.Z); Vector2[] with = null; if (_fit != Fit.Warp) Array.Fill(with = new Vector2[p.Length], _pivot); Ways.Add(new Way(at, _snug, with, _lane == 0)); }
    /// <summary>The same for a way that climbs.</summary>
    void RouteUp(List<Vector3> p) => Ways.Add(new Way(p.ToArray(), _snug));

    // ------------------------------------------------------------ a drive beside a building that otherwise fills its lot

    /// <summary>How a building of its own shape stands: stiff on this point, or, with a drive beside it, following the lot so that it stays out of the drive.</summary>
    void Anchor(float x, float z) { if (_lane != 0) Warped(); else Rigid(x, z); }

    /// <summary>Side of the lot with a drive to the court behind (-1 left, 0 none, 1 right), how much width it takes, and how far the rest of the lot has moved over for it.</summary>
    int _lane; float _laneW, _shift;
    /// <summary>For the bays that follow: where the way to them is narrowest (z), and how much of its width the lot must keep there for a car to pass. 0: always.</summary>
    float _neck, _least;
    /// <summary>The bays that follow lie right at the street: cars turn into each of them from there.</summary>
    bool _open;
    /// <summary>For the columns of bays that follow: from their mouth to the middle of the lane beside them.</summary>
    float _aisle = 3;

    /// <summary>
    /// Call when the depth of a building is known and before anything is drawn at its width: if there will be cars behind it, the building
    /// gives up a strip at one side for the drive. From here on W and hw are those of the rest of the lot. RearCourt lays out the drive.
    /// </summary>
    void MakeLane(float zB, int kind)
    {
        float d = zB + hd; bool below = S.Park == 1; if (W < 15.9f || !below && (kind == 2 || d < 6.2f)) return; _lane = Var % 2 == 0 ? 1 : -1; _laneW = below ? 4.2f : W > 39 && d > 11.7f && Want > 9 ? 6.4f : 3.8f; _snug = true; if (!_lawn) SideLawns(-hd, hd); Squeeze(_laneW);
    }
    /// <summary>Front and height of the gateway over the drive, if there is one.</summary>
    float _gate = float.NaN, _gateH;
    /// <summary>Places the rules ask for on this lot: a car for every five residents in middle density, somewhat more at shops and offices. 99 where a lot takes what fits.</summary>
    int Want { get { if (S.Park != 2) return 99; float area = _lotW * D; int homes = Lots.HomesOf(S.Look, S.Stage, area, S.Wealth); if (homes > 0) return Math.Max(1, (int)MathF.Round(homes * Lots.Household(S.Look, S.Wealth) * 0.20f)); var (far, per) = Lots.Workspace(S.Look, S.Stage); return Math.Max(2, (int)MathF.Round(area * far / per * (S.Look is Look.OfficeLow or Look.OfficeMid or Look.OfficeBlock or Look.OfficeSmall ? 0.30f : 0.22f))); } }

    /// <summary>
    /// The drive of a building with its garage below: it ends at a dark mouth under the building, or at a low ramp house with a green roof beside it.
    /// Behind it the lot is all garden. One car can be on its way down, out of sight.
    /// </summary>
    void Mouth(float zB)
    {
        Unsqueeze(); float s = _lane, lw = _laneW, x0 = MathF.Min(s * (hw - 0.1f), s * (hw - lw + 0.1f)), x1 = MathF.Max(s * (hw - 0.1f), s * (hw - lw + 0.1f)), cx = (x0 + x1) / 2; bool gate = !float.IsNaN(_gate); float h = gate ? _gateH : 3.3f, zm = gate ? MathF.Min(_gate - 1.8f, zB + 9f) : zB + 7.4f; var lod = To;
        var wall = M(Tex.Concrete, 0x8E8B84); var dark = M(Tex.Plain, 0x15171A); var yellow = M(Tex.Plain, 0xC9992E); Pave(x0, zm, x1, hd, Tarmac, 0.0705f);
        // jambs and the beam over the mouth, then the dark behind them
        const float top = 2.55f; if (!gate) { Wall(new(x1, 0, zm), new(x1, 0, zB), h, wall); Wall(new(x0, 0, zB), new(x0, 0, zm), h, wall); Flat(x0, zB, x1, zm, h, Sedum); }
        Wall(new(x1, 0, zB), new(x0, 0, zB), h, wall); Quad(new(x0, 0.075f, zm - 1.5f), new(x1, 0.075f, zm - 1.5f), new(x1, top, zm - 1.5f), new(x0, top, zm - 1.5f), dark); Quad(new(x0, top, zm - 1.5f), new(x1, top, zm - 1.5f), new(x1, top, zm), new(x0, top, zm), dark); Quad(new(x0, 0.076f, zm), new(x1, 0.076f, zm), new(x1, 0.076f, zm - 1.5f), new(x0, 0.076f, zm - 1.5f), M(Tex.Plain, 0x2A2C2F));
        Box(x0, 0, zm - 1.5f, x0 + 0.4f, top, zm, wall, Side.Front | Side.Right | Side.Left); Box(x1 - 0.4f, 0, zm - 1.5f, x1, top, zm, wall, Side.Front | Side.Left | Side.Right); Box(x0, top, zm - 0.4f, x1, h, zm + 0.02f, wall, Side.Front | Side.Bottom | Side.Top);
        To = lod & Lod.Near; if (!gate) { Band(Rect(x0, zB, x1, zm), h - 0.25f, h + 0.12f, 0.06f, Conc); for (float z = zB + 0.9f; z < zm - 0.5f; z += 1.5f) Shrub2(cx, z); }
        Push(0, 0, zm + 0.03f); if (h > 3.2f) Sign("PARKING", cx, MathF.Min(top + 0.36f, h - 0.32f), MathF.Min(lw - 1.2f, 2.6f), 0.5f, 0.05f, 0x2D5C94, Trim.White, true); Pop();
        Bar(new(x0 + 0.4f, 2.28f, zm + 0.12f), new(x1 - 0.4f, 2.28f, zm + 0.12f), 0.09f, 0.09f, yellow); for (int k = 0; k < 2; k++) BoxC(k == 0 ? x0 + 0.46f : x1 - 0.46f, 0.08f, zm + 0.3f, 0.16f, 0.95f, 0.16f, yellow, Side.NoBottom); BoxC(cx, top - 0.05f, zm - 0.7f, 1.2f, 0.05f, 0.2f, LampCold, Side.All); To = lod;
        Put(new(new(cx, 0.08f, zm - 4.2f), Vector3.Back)); Route((cx, hd), (cx, zm - 4.2f)); int lane = _lane; _lane = 0; Garden(zB, -hd); _lane = lane; Squeeze(lw);
        void Shrub2(float x, float z) { Push(x, h, z); Dome(0, 0, 0, 0.55f, 0.9f, 6, 2, Hedging); Pop(); }
    }

    /// <summary>What follows is drawn in the part of the lot that is left beside a strip of this width on the side of the drive.</summary>
    void Squeeze(float strip) { _shift = -_lane * strip / 2; W = _lotW - strip; hw = W / 2; Push(_shift, 0, 0); }
    void Unsqueeze() { Pop(); _shift = 0; W = _lotW; hw = W / 2; }

    /// <summary>The floors above the drive when a building closes the street all the same: a gateway with a wall on the lot line.</summary>
    void Gateway(in Front f, float zB, float zF, float gh, float fh, int floors)
    {
        if (_lane == 0) return; _gate = zF; _gateH = gh; var lod = To; float a = _lane > 0 ? hw : -hw - _laneW, b = a + _laneW, w0 = _lane > 0 ? b - 0.3f : a; Slice(f, a, b, zB, zF, gh, fh, floors, new Cut { Left = _lane < 0, Right = _lane > 0, Roof = -1 }); Quad(new(a, gh, zB), new(b, gh, zB), new(b, gh, zF), new(a, gh, zF), OffWhite.Lit(0.25f), 0.6f, 0.6f);
        Box(w0, 0, zB, w0 + 0.3f, gh, zF, f.Base, Side.Ring); Box(a, gh - 0.4f, zF - 0.3f, b, gh, zF + 0.02f, f.Base, Side.Front | Side.Back | Side.Bottom); To = lod & Lod.Near; for (float z = zF - 2.5f; z > zB + 1; z -= 5) BoxC((a + b) / 2, gh - 0.06f, z, 0.9f, 0.06f, 0.2f, LampGlow, Side.Bottom | Side.Front | Side.Back); To = lod;
    }

    /// <summary>Walls that may end up in a drive on a bent lot. Walls that follow the ground can't: they stay beside it.</summary>
    public readonly List<Solid> Solids = new();
    void Stop(Vector3 a, Vector3 b, float y1) { if (_fit == Fit.Warp) return; a = X * a; b = X * b; if (a.Y < 1.5f && X.Origin.Y + y1 > 0.5f) Solids.Add(new Solid(new(a.X, a.Z), new(b.X, b.Z), _pivot, _snug)); }
    /// <summary>The same for a thing that is no wall, such as pumps on their island.</summary>
    void Stop(float x0, float z0, float x1, float z1) { Stop(new Vector3(x0, 0, z1), new Vector3(x1, 0, z1), 2); Stop(new Vector3(x1, 0, z0), new Vector3(x0, 0, z0), 2); Stop(new Vector3(x0, 0, z0), new Vector3(x0, 0, z1), 2); Stop(new Vector3(x1, 0, z1), new Vector3(x1, 0, z0), 2); }
}