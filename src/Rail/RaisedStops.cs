using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// Stations of a railway high above the ground, for stops on a bridge that have no building of their own: platforms on both sides of the tracks that follow their curve,
/// roofs, columns, and on each side a stair and a lift down to a place where nobody drives, over a footbridge where the street is wide.
/// </summary>
public partial class RaisedStops : Node3D
{
    /// <summary>Half a platform, its edges from the middle of the tracks, and its floor over the track bed. As at the stations on the ground (LotTransit.TrainStation).</summary>
    public const float Half = 46, Inner = 4.4f, Outer = 8.4f, Floor = 1.0f; const float Tall = 3.4f, Step = 2;
    /// <summary>One place along the platform: middle of the tracks, to the right, along.</summary>
    readonly record struct Rib(Vector3 P, Vector2 R, Vector2 D);
    /// <summary>Where a stair and its lift stand: middle of the foot, the way it runs, away from the tracks, the ground there and how long the footbridge to it is.</summary>
    public sealed class Tower { public Vector2 P, D, Out; public float At, Ground, Gap; public int Side; }
    readonly List<Node> _made = new(); City _c; ShaderMaterial _far, _near; /// <summary>For tests: how many stations stand and how many of their sides have no way down.</summary>
    public int Count, Closed;
    public override void _Ready() { _far = Fx(4500); _near = Fx(650); }
    static ShaderMaterial Fx(float reach) { var m = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/rail_stop.gdshader") }; m.SetShaderParameter("reach", reach); return m; }

    /// <summary>Whether a stop on this track is a raised one: on a bridge, with room for people below it.</summary>
    public static bool High(City c, RoadEdge e, float s) { var p = e.C.At(s); return e.T.Kind == RoadKind.Rail && e.HeightAt(s) - c.Hf.Sample(p.X, p.Y) > 3.6f; }
    public void Show(City c, IEnumerable<(Stop s, byte paint)> stops)
    {
        _c = c; foreach (var n in _made) n.QueueFree(); _made.Clear(); Count = Closed = 0; if (_far == null) return; foreach (var (s, paint) in stops) if (High(c, s.Track, s.S)) { Build(s, RailRenderer.LineColor(paint).SrgbToLinear()); Count++; }
    }

    /// <summary>The track from one end of the platform to the other, over the joints between its pieces.</summary>
    static List<Rib> Ribs(RoadEdge e0, float s0)
    {
        var l = new List<Rib>(); for (float a = -Half; a <= Half + 0.1f; a += Step) { var (e, s, w) = Walk(e0, s0, a); var d = e.C.Dir(s) * w; var p = e.C.At(s); l.Add(new Rib(new(p.X, e.HeightAt(s), p.Y), Curve2.RightOf(d), d)); } return l;
    }
    static (RoadEdge e, float s, int way) Walk(RoadEdge e, float s, float far)
    {
        int w = far < 0 ? -1 : 1, first = w; float left = MathF.Abs(far); for (int guard = 0; guard < 40; guard++)
        {
            float room = w > 0 ? e.Length - s : s; if (left <= room) return (e, s + w * left, w * first); left -= room; var n = w > 0 ? e.B : e.A; var t = w > 0 ? e.C.Dir(e.Length) : -e.C.Dir(0); RoadEdge next = null; float best = 0.8f; foreach (var o in n.Edges) { if (o == e || o.T != e.T) continue; var d = o.A == n ? o.C.Dir(0) : -o.C.Dir(o.Length); if (d.Dot(t) > best) { best = d.Dot(t); next = o; } }
            if (next == null) return (e, w > 0 ? e.Length : 0, w * first); w = next.A == n ? 1 : -1; e = next; s = w > 0 ? 0 : e.Length;
        }
        return (e, s, w * first);
    }

    /// <summary>A place for stair and lift beside the platform where no road, track, building or water is, as near as there is one. Null when there is none within 34 m.</summary>
    static Tower Place(City c, List<Rib> ribs, int side)
    {
        Tower best = null; float cost = 1e9f; for (float gap = 0; gap <= 34 && gap < cost; gap += 2) for (int i = 5; i < ribs.Count - 5; i++)
        {
            float at = -Half + i * Step, rate = gap + MathF.Abs(at) * 0.12f; if (rate >= cost) continue; var r = ribs[i]; var o = r.R * side; var p = new Vector2(r.P.X, r.P.Z) + o * (Outer + gap + Wide / 2 + 0.1f); if (!Free(c, p, r.D, o, r.P.Y + Floor, gap, out float y)) continue; cost = rate; best = new Tower { P = p, D = r.D, Out = o, At = at, Ground = y, Gap = gap, Side = side };
        }
        return best;
    }
    public const float Wide = 3.5f, Long = 11.4f;
    static bool Free(City c, Vector2 p, Vector2 d, Vector2 o, float floor, float gap, out float y)
    {
        y = 1e9f; float top = -1e9f; if (!W.Inside(p.X, p.Y, 20)) return false; var box = new Rect2(p, Vector2.Zero).Grow(Long / 2 + gap + 4); var roads = c.Net.EdgesIn(box).Concat(c.Rail.EdgesIn(box)).Where(e => !e.T.IsSubway).ToList(); var lots = c.BuildingsIn(box).ToList();
        for (int i = -2; i <= 2; i++) for (int j = -1; j <= 1; j++)
        {
            var q = p + d * (i * (Long / 4 + 0.15f)) + o * (j * (Wide / 2 + 0.2f)); float g = c.Hf.Sample(q.X, q.Y); y = Math.Min(y, g); top = Math.Max(top, g); if (g < W.Water + 0.4f) return false; foreach (var b in lots) if (Poly.Contains(b.Ground, q, 0.3f)) return false;
            foreach (var e in roads) { float s = e.C.Closest(q, out float far), h = e.HeightAt(s); if (e.BridgeAt(s) && h > floor + 4) continue; if (far < (e.T.IsRail ? e.T.Half : e.T.IsPath ? e.T.Asphalt : e.T.Asphalt + e.Side - e.T.Half + 0.9f)) return false; }
        }
        foreach (var e in roads) foreach (var n in new[] { e.A, e.B }) if (n.Edges.Count > 2 && n.P.DistanceTo(p) < 13) return false; if (top - y > 4) return false;
        for (float a = Wide / 2 + 1; a < Wide / 2 + gap; a += 2) { var q = p - o * a; foreach (var b in lots) if (Poly.Contains(b.Ground, q, 1.5f)) return false; foreach (var e in roads) { float s = e.C.Closest(q, out float far), h = e.HeightAt(s); if (far < e.T.Half + 1 && h > floor - 5 && h < floor + 5) return false; } } return true;
    }
    /// <summary>Both stairs of a station, for tests as well.</summary>
    public static Tower[] Ways(City c, RoadEdge e, float s) { var l = Ribs(e, s); return new[] { Place(c, l, 1), Place(c, l, -1) }; }

    // ------------------------------------------------------------ the drawing

    static Color C(uint rgb, float part = 1) { var c = new Color((rgb >> 16 & 255) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f).SrgbToLinear(); c.A = part; return c; }
    static readonly Color Conc = C(0xB9B6AC), Pale = C(0xCFCBC0), Under = C(0x9C998F), Yellow = C(0xD6A52C), Dark = C(0x33393D, 0.2f), Steel = C(0x9AA2A6, 0.2f), White = C(0xE6E6E2), Lamp = C(0xF4F0E6, 0.8f), Glass = C(0x8FA9B2, 0.2f), Wood = C(0x8A6B4A), Pave = C(0xA9A69C);
    sealed class Mesher
    {
        readonly List<Vector3> _p = new(), _n = new(); readonly List<Color> _c = new(); readonly List<Vector2> _u = new(); readonly List<int> _i = new(); public Vector3 O;
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color col) { var n = (b - a).Cross(d - a); if (n.LengthSquared() < 1e-9f) return; n = n.Normalized(); int i = _p.Count; foreach (var v in stackalloc[] { a, b, c, d }) { _p.Add(v - O); _n.Add(n); _c.Add(col); _u.Add(default); } _i.Add(i); _i.Add(i + 2); _i.Add(i + 1); _i.Add(i); _i.Add(i + 3); _i.Add(i + 2); }
        /// <summary>A box from its middle and half its three sides.</summary>
        public void Box(Vector3 m, Vector3 x, Vector3 y, Vector3 z, Color c) { if (x.Cross(y).Dot(z) < 0) z = -z; void F(Vector3 a, Vector3 u, Vector3 v) => Quad(m + a - u - v, m + a + u - v, m + a + u + v, m + a - u + v, c); F(x, y, z); F(-x, z, y); F(y, z, x); F(-y, x, z); F(z, x, y); F(-z, y, x); }
        public void Bar(Vector3 a, Vector3 b, float w, float h, Color c) { var d = b - a; if (d.LengthSquared() < 1e-6f) return; var r = MathF.Abs(d.Normalized().Y) > 0.98f ? Vector3.Right : d.Cross(Vector3.Up).Normalized(); var u = r.Cross(d).Normalized(); Box((a + b) / 2, r * w / 2, u * h / 2, d / 2, c); }
        public void Post(Vector3 foot, float high, float r, Color c, int seg = 12) { for (int i = 0; i < seg; i++) { float a = i * MathF.Tau / seg, b = (i + 1) * MathF.Tau / seg; Vector3 u = new(MathF.Sin(a) * r, 0, MathF.Cos(a) * r), v = new(MathF.Sin(b) * r, 0, MathF.Cos(b) * r), t = Vector3.Up * high; Quad(foot + u, foot + v, foot + v + t, foot + u + t, c); } }
        public ArrayMesh Done() { if (_p.Count == 0) return null; using var a = new Godot.Collections.Array(); a.Resize((int)Mesh.ArrayType.Max); a[(int)Mesh.ArrayType.Vertex] = _p.ToArray(); a[(int)Mesh.ArrayType.Normal] = _n.ToArray(); a[(int)Mesh.ArrayType.Color] = _c.ToArray(); a[(int)Mesh.ArrayType.TexUV] = _u.ToArray(); a[(int)Mesh.ArrayType.Index] = _i.ToArray(); var m = new ArrayMesh(); m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a); return m; }
    }
    static Vector3 V(Vector2 p, float y) => new(p.X, y, p.Y); static Vector3 Flat(Vector2 d) => new(d.X, 0, d.Y);

    void Build(Stop stop, Color line)
    {
        line.A = 1; var ribs = Ribs(stop.Track, stop.S); var mid = ribs[ribs.Count / 2]; var far = new Mesher { O = mid.P }; var near = new Mesher { O = mid.P }; Vector3 At(int i, float o, float y) { var r = ribs[Math.Clamp(i, 0, ribs.Count - 1)]; return r.P + Flat(r.R) * o + Vector3.Up * y; } int n = ribs.Count - 1; var ways = new[] { Place(_c, ribs, 1), Place(_c, ribs, -1) };
        for (int side = 1; side >= -1; side -= 2)
        {
            var way = ways[side > 0 ? 0 : 1]; if (way == null) Closed++; int door = way == null ? -99 : (int)MathF.Round((way.At + Half) / Step); void Strip(Mesher m, int i, float o0, float y0, float o1, float y1, Color c, bool turn = false) { var a = At(i, side * o0, y0); var b = At(i, side * o1, y1); var d = At(i + 1, side * o0, y0); var e = At(i + 1, side * o1, y1); if (side > 0 != turn) m.Quad(a, b, e, d, c); else m.Quad(b, a, d, e, c); }
            for (int i = 0; i < n; i++)
            {
                // the slab: floor, edge, outer face and underside, a pale edge and a yellow strip along the track
                Strip(far, i, Inner, Floor, Outer, Floor, Conc); Strip(far, i, Inner, Floor, Inner, -0.25f, Under, true); Strip(far, i, Outer, Floor, Outer, 0.3f, Under); Strip(far, i, Inner, 0.3f, Outer, 0.3f, Under, true); Strip(near, i, Inner, Floor + 0.012f, Inner + 0.35f, Floor + 0.012f, Pale); Strip(near, i, Inner + 0.4f, Floor + 0.014f, Inner + 1.0f, Floor + 0.014f, Yellow);
                bool open = Math.Abs(i - door) < 3; if (!open) { for (int k = 0; k < 3; k++) near.Bar(At(i, side * (Outer - 0.1f), Floor + 0.4f + k * 0.35f), At(i + 1, side * (Outer - 0.1f), Floor + 0.4f + k * 0.35f), 0.05f, 0.05f, k == 2 ? Steel : Dark); near.Bar(At(i, side * (Outer - 0.1f), Floor), At(i, side * (Outer - 0.1f), Floor + 1.1f), 0.06f, 0.06f, Dark); }
            }
            foreach (int i in new[] { 0, n }) { var a = At(i, side * Inner, 0.3f); var b = At(i, side * Outer, 0.3f); var up = Vector3.Up * (Floor - 0.3f); if (i == 0 == side > 0) far.Quad(a, a + up, b + up, b, Under); else far.Quad(b, b + up, a + up, a, Under); for (int k = 0; k < 3; k++) near.Bar(At(i, side * (Inner + 0.4f), Floor + 0.4f + k * 0.35f), At(i, side * (Outer - 0.1f), Floor + 0.4f + k * 0.35f), 0.05f, 0.05f, Dark); }
            // brackets out of the bridge, and a column under every second one where its foot is in nobody's way
            for (int i = 3, k = 0; i <= n - 3; i += 5, k++) { var r = ribs[i]; far.Box(At(i, side * (Outer - 1.9f), -0.35f), Flat(r.R) * 1.8f, Vector3.Up * 0.65f, Flat(r.D) * 0.45f, Under); if ((k & 1) == 1 && Foot(ribs[i], side, out var f, out float high)) { far.Post(f, high, 0.55f, Conc); far.Box(f + Vector3.Up * (high - 0.35f), Flat(r.R) * 1.0f, Vector3.Up * 0.35f, Flat(r.D) * 0.8f, Conc); } }
            // the roof over the middle, on posts along the back, with lights under it and a band in the color of the line
            for (int i = n / 2 - 11; i < n / 2 + 11; i++) { float y = Floor + Tall; Strip(far, i, Inner + 0.2f, y + 0.55f, Outer + 0.5f, y + 0.2f, White); Strip(far, i, Inner + 0.2f, y + 0.37f, Outer + 0.5f, y + 0.02f, Pale, true); Strip(far, i, Inner + 0.2f, y + 0.6f, Inner + 0.2f, y + 0.3f, line, true); Strip(far, i, Outer + 0.5f, y + 0.25f, Outer + 0.5f, y - 0.05f, line); Strip(near, i, 6.2f, y + 0.2f, 6.45f, y + 0.18f, Lamp, true); }
            for (int i = n / 2 - 10; i <= n / 2 + 10; i += 4) { if (Math.Abs(i - door) < 3) continue; far.Bar(At(i, side * (Outer - 0.5f), Floor), At(i, side * (Outer - 0.5f), Floor + Tall + 0.2f), 0.24f, 0.24f, Dark); near.Bar(At(i, side * (Outer - 0.5f), Floor + Tall - 0.7f), At(i, side * (Inner + 0.9f), Floor + Tall + 0.32f), 0.14f, 0.2f, Dark); }
            foreach (int i in new[] { n / 2 - 16, n / 2 - 8, n / 2 - 4, n / 2 + 4, n / 2 + 8, n / 2 + 16 }) if (Math.Abs(i - door) > 3) { var r = ribs[i]; near.Box(At(i, side * (Outer - 0.75f), Floor + 0.45f), Flat(r.R) * 0.24f, Vector3.Up * 0.04f, Flat(r.D) * 0.9f, Wood); near.Box(At(i, side * (Outer - 0.75f), Floor + 0.21f), Flat(r.R) * 0.18f, Vector3.Up * 0.2f, Flat(r.D) * 0.7f, Dark); }
            foreach (int i in new[] { 2, n - 2, 7, n - 7 }) { near.Post(At(i, side * (Outer - 0.45f), Floor), 4.4f, 0.07f, Dark, 8); near.Box(At(i, side * (Outer - 0.95f), Floor + 4.4f), Flat(ribs[i].R) * 0.6f, Vector3.Up * 0.05f, Flat(ribs[i].D) * 0.12f, Lamp); }
            foreach (int i in new[] { n / 2 - 6, n / 2 + 6 }) Sign(near, stop.Name, At(i, side * (Outer - 0.16f), Floor + 1.75f), ribs[i], side, line);
            if (way != null) Down(far, near, way, ribs[Math.Clamp(door, 0, n)], line);
        }
        Put(far, _far, 5000, true); Put(near, _near, 700, true);
    }
    void Put(Mesher m, ShaderMaterial fx, float reach, bool shade) { if (m.Done() is not { } mesh) return; var x = new MeshInstance3D { Mesh = mesh, MaterialOverride = fx, Position = m.O, VisibilityRangeEnd = reach * Gfx.Reach, CastShadow = shade ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off }; AddChild(x); _made.Add(x); }
    /// <summary>A plate with the name of the station on the railing, to be read from the train.</summary>
    void Sign(Mesher m, string name, Vector3 at, Rib r, int side, Color line)
    {
        float w = Math.Clamp(name.Length * 0.115f + 0.4f, 1.6f, 3.9f); m.Box(at, Flat(r.R) * 0.04f, Vector3.Up * 0.32f, Flat(r.D) * w, C(0x20303C)); m.Box(at + Vector3.Up * 0.38f, Flat(r.R) * 0.045f, Vector3.Up * 0.07f, Flat(r.D) * w, line);
        var inward = Flat(r.R) * -side; var text = new Label3D { Text = name, FontSize = 64, PixelSize = 0.0052f, Modulate = Colors.White, OutlineSize = 0, Position = at + inward * 0.06f, Basis = new Basis(Vector3.Up.Cross(inward).Normalized(), Vector3.Up, inward), VisibilityRangeEnd = 160 * Gfx.Reach, DoubleSided = false, Shaded = false }; AddChild(text); _made.Add(text);
    }
    bool Foot(Rib r, int side, out Vector3 foot, out float high)
    {
        var p = new Vector2(r.P.X, r.P.Z) + r.R * side * (Outer - 1.2f); float g = _c.Hf.Sample(p.X, p.Y); foot = V(p, g - 1); high = r.P.Y - 0.9f - foot.Y; if (high < 2.5f) return false; foreach (var b in _c.BuildingsIn(new Rect2(p, Vector2.Zero).Grow(3))) if (Poly.Contains(b.Ground, p, 0.8f)) return false;
        var box = new Rect2(p, Vector2.Zero).Grow(4); foreach (var e in _c.Net.EdgesIn(box).Concat(_c.Rail.EdgesIn(box))) { if (e.T.IsSubway) continue; float s = e.C.Closest(p, out float d); if (e.HeightAt(s) > r.P.Y - 1.5f) continue; if (d < (e.T.IsRail ? e.T.Half : e.T.Asphalt + e.Side - e.T.Half) + 1.2f) return false; } return true;
    }

    /// <summary>The footbridge, a stair that turns back on itself, and a glass lift beside its upper landing.</summary>
    void Down(Mesher far, Mesher near, Tower t, Rib rib, Color line)
    {
        float top = rib.P.Y + Floor, foot = t.Ground, h = top - foot; var o = Flat(t.Out); var d = Flat(t.D); Vector3 L(float along, float off, float y) => V(t.P, y) + d * along + o * off; const float lift = Long / 2 - 1.4f, z1 = Long / 2 - 2.8f, z0 = -Long / 2; float run0 = z0 + 1.4f, run1 = z1 - 1.5f;
        // from the platform to the landing and the lift
        float w0 = (z1 - 1.5f + Long / 2) / 2, hw = (Long / 2 - (z1 - 1.5f)) / 2, back = -Wide / 2 - t.Gap - 0.15f; far.Box(L(w0, (back - Wide / 2) / 2, top - 0.2f), d * hw, Vector3.Up * 0.2f, o * ((-Wide / 2 - back) / 2), Conc); if (t.Gap > 1) for (int e = -1; e <= 1; e += 2) { for (int k = 0; k < 3; k++) near.Bar(L(w0 + e * hw, back, top + 0.4f + k * 0.35f), L(w0 + e * hw, -Wide / 2, top + 0.4f + k * 0.35f), 0.05f, 0.05f, Steel); far.Bar(L(w0 + e * hw, back, top - 0.35f), L(w0 + e * hw, -Wide / 2, top - 0.35f), 0.25f, 0.6f, Under); }
        far.Box(L((run1 + z1) / 2, 0, top - 0.15f), d * ((z1 - run1) / 2), Vector3.Up * 0.15f, o * (Wide / 2), Conc);
        // flights, two beside each other
        int flights = Math.Max(1, (int)MathF.Ceiling(h / 3.1f)); float rise = h / flights, lane = Wide / 2 - 0.12f; for (int f = 0; f < flights; f++)
        {
            float y1 = top - f * rise, y2 = y1 - rise, a = f % 2 == 0 ? run1 : run0, b = f % 2 == 0 ? run0 : run1, off = f % 2 == 0 ? -lane / 2 - 0.05f : lane / 2 + 0.05f; Vector3 A = L(a, off, y1 - 0.24f), B = L(b, off, y2 - 0.24f); far.Bar(A, B, lane, 0.22f, Conc); int steps = Math.Max(2, (int)(rise / 0.172f)); for (int i = 0; i < steps; i++) { float u = (i + 0.5f) / steps; near.Box(L(Mathf.Lerp(a, b, u), off, Mathf.Lerp(y1, y2, u) - 0.09f), d * (MathF.Abs(b - a) / steps / 2), Vector3.Up * 0.08f, o * (lane / 2), Pale); }
            for (int e = -1; e <= 1; e += 2) { near.Bar(L(a, off + e * lane / 2, y1 + 1), L(b, off + e * lane / 2, y2 + 1), 0.05f, 0.06f, Steel); far.Bar(L(a, off + e * lane / 2, y1 + 0.45f), L(b, off + e * lane / 2, y2 + 0.45f), 0.03f, 0.9f, Glass); } if (f < flights - 1) far.Box(L(f % 2 == 0 ? (z0 + run0) / 2 : (z1 + run1) / 2, 0, y2 - 0.12f), d * (f % 2 == 0 ? (run0 - z0) / 2 : (z1 - run1) / 2), Vector3.Up * 0.12f, o * (Wide / 2), Conc);
        }
        foreach (float z in new[] { z0 + 0.15f, z1 - 0.1f }) foreach (int e in new[] { -1, 1 }) far.Bar(L(z, e * (Wide / 2 - 0.05f), foot - 1.2f), L(z, e * (Wide / 2 - 0.05f), top + 2.7f), 0.28f, 0.28f, Dark); far.Box(L((z0 + z1) / 2, 0, top + 2.8f), d * ((z1 - z0) / 2 + 0.4f), Vector3.Up * 0.1f, o * (Wide / 2 + 0.4f), White); far.Box(L((z0 + z1) / 2, 0, top + 2.62f), d * ((z1 - z0) / 2 + 0.42f), Vector3.Up * 0.08f, o * (Wide / 2 + 0.42f), line);
        // the lift
        far.Box(L(lift, 0, (foot - 1 + top + 3.4f) / 2), d * 1.15f, Vector3.Up * ((top + 3.4f - foot + 1) / 2), o * 1.15f, Glass); foreach (int e in new[] { -1, 1 }) foreach (int g in new[] { -1, 1 }) far.Bar(L(lift + e * 1.18f, g * 1.18f, foot - 1), L(lift + e * 1.18f, g * 1.18f, top + 3.5f), 0.16f, 0.16f, Dark); far.Box(L(lift, 0, top + 3.55f), d * 1.35f, Vector3.Up * 0.15f, o * 1.35f, line); for (float y = foot + 3; y < top; y += 3) far.Box(L(lift, 0, y), d * 1.2f, Vector3.Up * 0.08f, o * 1.2f, Dark);
        near.Box(L(lift, -1.17f, top + 1.05f), d * 0.55f, Vector3.Up * 1.05f, o * 0.02f, Steel); near.Box(L(lift, 1.17f, foot + 1.05f), d * 0.55f, Vector3.Up * 1.05f, o * 0.02f, Steel);
        // paving at the foot, and on to the nearest sidewalk
        var from = t.P + t.Out * (Wide / 2 + 0.9f); near.Box(V(t.P, foot + 0.02f), d * (Long / 2 + 0.6f), Vector3.Up * 0.08f, o * (Wide / 2 + 1.6f), Pave); if (_c.Net.Nearest(t.P, 60, out float es, x => x.T.HasWalk && !x.T.Fast) is not { } road) return; var side = road.C.Offset(es, road.T.Asphalt + 1); var other = road.C.Offset(es, -road.T.Asphalt - 1); var goal = side.DistanceTo(from) < other.DistanceTo(from) ? side : other; float len = goal.DistanceTo(from); int n = Math.Max(1, (int)(len / 2)); var dir = (goal - from) / Math.Max(0.1f, len); var r = Curve2.RightOf(dir) * 1.1f; if (len < 1) return;
        for (int i = 0; i < n; i++) { Vector3 G(float q, int s) { var p = from + dir * (len * q) + r * s; return V(p, _c.Hf.Sample(p.X, p.Y) + 0.1f); } float u = i / (float)n, v = (i + 1f) / n; near.Quad(G(u, -1), G(u, 1), G(v, 1), G(v, -1), Pave); }
    }
}
