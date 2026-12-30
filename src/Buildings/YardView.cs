using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// Leaves no bare ground in a zone. Plots behind a building, which can never get a street of their own, become its back
/// garden or parking court. Plots still waiting for a building are planted. Nothing reaches past the zoned plots.
/// </summary>
public partial class YardView : Node3D
{
    const float Size = 256; City _c; Shader _sh; ShaderMaterial _mat; readonly Dictionary<int, MeshInstance3D> _tiles = new(), _cross = new(); ShaderMaterial _paved; readonly HashSet<int> _dirty = new(); readonly Dictionary<int, List<(Vector3 p, Vector3 d)>> _spots = new(); float _wait; static int N => W.Tiles * 16;
    public void Init(City c)
    {
        _c = c; _sh = GD.Load<Shader>("res://shaders/yard.gdshader"); _mat = new ShaderMaterial { Shader = _sh }; _mat.SetShaderParameter("grass_a", GD.Load<Texture2D>("res://assets/textures/grass_a/color.jpg")); _mat.SetShaderParameter("paving", GD.Load<Texture2D>("res://assets/textures/asphalt_a/color.jpg"));
        _paved = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/road.gdshader") }; foreach (var (name, file) in new[] { ("asphalt_col", "asphalt_a/color"), ("asphalt_nrm", "asphalt_a/normal"), ("concrete_col", "concrete/color"), ("grass_col", "grass_a/color") }) _paved.SetShaderParameter(name, GD.Load<Texture2D>($"res://assets/textures/{file}.jpg")); // the same material as the pavement, lamplight included
        GetParent()?.GetChildren().OfType<TerrainView>().FirstOrDefault()?.Carry(_mat); Gfx.Changed += Ranges; c.Zones.Changed += Mark; c.BuildingAdded += b => Mark(b.Box); c.BuildingRemoved += b => { Mark(b.Box); c.DropMouths(b.Id); }; c.BuildingChanged += b => { if (b.State == BuildState.Active && b.Age < 90) Mark(b.Box); }; Mark(new Rect2(0, 0, W.Size, W.Size));
    }
    void Ranges() { foreach (var t in _tiles.Values) t.VisibilityRangeEnd = 1500 * Math.Max(1, Gfx.Reach); foreach (var t in _cross.Values) t.VisibilityRangeEnd = 1000 * Math.Max(1, Gfx.Reach); }
    public override void _ExitTree() => Gfx.Changed -= Ranges;
    void Mark(Rect2 r) { r = r.Grow(50); for (int z = Math.Max(0, (int)(r.Position.Y / Size)); z <= Math.Min(N - 1, (int)(r.End.Y / Size)); z++) for (int x = Math.Max(0, (int)(r.Position.X / Size)); x <= Math.Min(N - 1, (int)(r.End.X / Size)); x++) { int i = z * N + x; _dirty.Add(i); if (!_c.Growing && _laid.Contains(i)) _now.Add(i); } _marked = true; }
    /// <summary>The waiting tiles near enough to be seen, the nearest last. All others wait until the camera comes: a county has fifty thousand.</summary>
    readonly List<(float d, int i)> _line = new(); /* how many of them have nothing yet, and whether a player waits for them */ int _bare; readonly HashSet<int> _laid = new(), _now = new(); bool _marked = true; Vector3 _lineAt; float _lined;
    void Line()
    {
        var p = GetViewport().GetCamera3D()?.GlobalPosition ?? Vector3.Zero; float far = 1500 * Math.Max(1, Gfx.Reach) * 1.15f + Size; if (!_marked && far == _lined && p.DistanceSquaredTo(_lineAt) < 100 * 100) return; _marked = false; _lineAt = p; _lined = far; _line.Clear(); if (_dirty.Count == 0) return;
        int At(float v) => Math.Clamp((int)MathF.Floor(v / Size), 0, N - 1); for (int z = At(p.Z - far); z <= At(p.Z + far); z++) for (int x = At(p.X - far); x <= At(p.X + far); x++) { float dx = (x + 0.5f) * Size - p.X, dz = (z + 0.5f) * Size - p.Z, d = dx * dx + dz * dz; if (d < far * far && _dirty.Contains(z * N + x)) _line.Add((d, z * N + x)); }
        _line.Sort((a, b) => b.d.CompareTo(a.d)); _bare = _rush = 0; foreach (var (_, i) in _line) { bool now = _now.Contains(i); if (now) _rush++; if (now || !_laid.Contains(i)) _bare++; }
    }
    public override void _Process(double delta) { using var _lapse = City.Lapse("frame YardView"); if (Opening.On) { if (Opening.Now == Opening.Step.Yards) { var t = System.Diagnostics.Stopwatch.StartNew(); while (Near > 0 && t.Elapsed.TotalMilliseconds < Opening.Room) Next(); } return; } _c.Calmly(() => _c.ClearMouths()); for (int i = _again.Count - 1; i >= 0; i--) if (_again[i].when < Time.GetTicksMsec()) { _dirty.Add(_again[i].tile); _marked = true; _again.RemoveAt(i); } Line(); _wait -= (float)delta; if (_half == null && (_line.Count == 0 || _wait > 0 && _rush == 0)) return; var sw = System.Diagnostics.Stopwatch.StartNew(); double room = _rush > 0 ? 12 : 3; do { if (_half == null) { if (_line.Count == 0 || _wait > 0 && _rush == 0) return; Begin(); } if (!Go()) _wait = _bare <= 40 ? 0.12f : 0; } while (sw.Elapsed.TotalMilliseconds < room); }
    /// <summary>The tile that is being laid out, a little in every frame: one takes 20 to 40 ms, and a flight over the city brings up many. What it replaces stays until it is done.</summary>
    IEnumerator<int> _half; int _halfOf, _rush;
    void Begin() { int best = _line[^1].i; _line.RemoveAt(_line.Count - 1); _dirty.Remove(best); bool now = _now.Remove(best); if (now) _rush--; if (_laid.Add(best) | now) _bare--; _halfOf = best; _late = false; _half = Lay(best).GetEnumerator(); }
    /// <summary>One more piece of it. False when it is done.</summary>
    bool Go() { long t0 = System.Diagnostics.Stopwatch.GetTimestamp(); bool more = _half.MoveNext(); TileMs += System.Diagnostics.Stopwatch.GetElapsedTime(t0).TotalMilliseconds; if (more) return true; _half.Dispose(); _half = null; if (_late) _again.Add((_halfOf, Time.GetTicksMsec() + 1500)); return false; }
    /// <summary>Builds the waiting tile that is nearest to the camera.</summary>
    void Next() { if (_half == null) { Line(); if (_line.Count == 0) return; Begin(); } while (Go()) { } }
    /// <summary>Tiles still to be laid out that lie close to the camera.</summary>
    public int Near { get { Line(); int n = 0; foreach (var (d, _) in _line) if (d < 1100 * 1100) n++; return n; } }
    public int Waiting { get { Line(); return _line.Count; } } public static int Shut; public static double CrossMs, TileMs;
    /// <summary>Parked cars in the courts of one area.</summary>
    public IEnumerable<(Vector3 p, Vector3 d)> Spots(Rect2 r) { foreach (var (i, l) in _spots) if (r.Intersects(new Rect2(i % N * Size, i / N * Size, Size, Size))) foreach (var s in l) yield return s; }

    /// <summary>The curves in which two of these streets run into each other at a corner, and how far each reaches to its sides.</summary>
    static (Curve2 c, float half)[] Curves(IEnumerable<RoadEdge> l) => l.SelectMany(e => new[] { e.A, e.B }).Where(n => n.Shape == JunctionShape.Bend && n.Legs.Length == 2).Distinct().Select(n => (RoadMesher.BendArc(n, out var leg, out _), leg.E.T.Half)).ToArray();
    /// <summary>
    /// Lots are straight in front, streets are not. Whatever lies between the front of a lot and the pavement of a curved street
    /// is laid out as part of the lot: lawn where it has lawn, driveway where it has a driveway.
    /// </summary>
    void Apron(Building b, List<Vector3> v, List<Vector2> uv, List<Color> col, List<int> idx) { Apron(b, b.Ground[0], b.Ground[1], b.Front, true, v, uv, col, idx); for (int k = 1; k <= 3; k += 2) { var p0 = b.Ground[k]; var p1 = b.Ground[(k + 1) % 4]; if (p0.DistanceTo(p1) < 3) continue; var o = Curve2.RightOf((p1 - p0).Normalized()); if (o.Dot((p0 + p1) / 2 - b.Center) < 0) o = -o; Apron(b, p0, p1, o, false, v, uv, col, idx); } }
    void Apron(Building b, Vector2 fl, Vector2 fr, Vector2 outw, bool face, List<Vector3> v, List<Vector2> uv, List<Color> col, List<int> idx)
    {
        float w = fl.DistanceTo(fr); int n = Math.Max(2, (int)MathF.Ceiling(w / 1.5f)); var near = _c.Net.EdgesIn(new Rect2(fl, Vector2.Zero).Expand(fr).Grow(22)).Where(e => !e.T.IsPath && !e.BridgeAt(e.C.Closest((fl + fr) / 2, out _))).ToArray(); if (near.Length == 0) return; var curves = Curves(near); var gap = new float[n + 1]; float most = 0;
        for (int i = 0; i <= n; i++)
        {
            // Step towards the street until the property line is reached. Going at an angle takes a few steps.
            var p = fl.Lerp(fr, i / (float)n); float d = 0; bool hit = false; for (int k = 0; k < 14 && d < 20; k++) { float g = 1e9f; var q = p + outw * d; foreach (var e in near) { float s = e.C.Closest(q, out float x); bool end = s < 0.01f && e.A.Edges.Count == 1 || s > e.Length - 0.01f && e.B.Edges.Count == 1; g = Math.Min(g, x - e.T.Half + (end ? 3 : 0)); } foreach (var (c, half) in curves) { float s = c.Closest(q, out float x); if (s > 0.01f && s < c.Length - 0.01f) g = Math.Min(g, x - half); } if (g < 0.06f) { hit = true; break; } d += g; } if (hit && face && d > 3 && MathF.Abs(Road(p + outw * d) - Terraces.Level(b, p)) > 0.6f + d * 0.3f) hit = false; if (hit && !face && (d > 14 || d > 0.3f && Taken(p + outw * (d * 0.5f)) || d > 3 && Taken(p + outw * (d - 1)) || MathF.Abs(Road(p + outw * d) - Terraces.Level(b, p)) > 0.6f + d * 0.15f)) hit = false; /* beside the lot only slivers that belong to nobody, and no street high above or far below */ gap[i] = hit ? Math.Max(0, d) : -1; most = Math.Max(most, gap[i]);
        }
        bool Taken(Vector2 q) { var o = _c.BuildingAt(q); return o != null && o != b; }
        if (most < 0.35f) return; var front = face ? BuildingFactory.Front(b.Shape) : null; if (face && front == null) _late = true; bool paved = !b.IsHome && b.Civic == null && b.Dev <= Dev.CO3; Span<Pt> quad = stackalloc Pt[4];
        for (int i = 0; i < n; i++)
        {
            float g0 = gap[i] >= 0 ? gap[i] : gap[i + 1], g1 = gap[i + 1] >= 0 ? gap[i + 1] : gap[i]; if (!face && (gap[i] < 0 || gap[i + 1] < 0)) continue; if (g0 < 0.05f && g1 < 0.05f || g0 < 0) continue; var a = fl.Lerp(fr, i / (float)n); var c = fl.Lerp(fr, (i + 1) / (float)n); int at = front is { Length: > 0 } ? Math.Clamp((int)((i + 0.5f) / n * front.Length), 0, front.Length - 1) : -1; byte k = at >= 0 ? front[at] : paved ? (byte)2 : (byte)0; float kind = k == 0 ? 0 : k == 1 ? 0.35f : 0.68f; int o = v.Count, m = Math.Max(1, (int)(Math.Max(g0, g1) / 4) + 1);
            Pt At(Vector2 p, float g, int r) { var q = p + outw * (g * r / m); return new Pt(q, q, new Color(kind, 0.5f, 0, 1), 0.04f, Mathf.Lerp(Terraces.Level(b, p) + 0.05f, Road(q), r / (float)m)); }
            for (int r = 0; r < m; r++) { quad[0] = r == 0 ? At(a, g0, 0) : quad[3]; quad[1] = r == 0 ? At(c, g1, 0) : quad[2]; quad[2] = At(c, g1, r + 1); quad[3] = At(a, g0, r + 1); Drape(quad, o, v, uv, col, idx); }
        }
        float Road(Vector2 q) { float y = b.Y, bd = 1e9f; foreach (var e in near) { float s = e.C.Closest(q, out float d); if (d - e.T.Half < bd) { bd = d - e.T.Half; y = e.HeightAt(s) + 0.13f; } } return y; }
    }

    /// <summary>Where cars cross the front edge of a lot, in metres along it from the left corner seen from the street: as wide as the paving there. Null while the lot is still being worked out.</summary>
    static List<(float a, float z)> Openings(Building b)
    {
        var front = BuildingFactory.Front(b.Shape); if (front == null) return null; var l = new List<(float a, float z)>(); var (wf, wb) = b.Warp(); var lot = BuildingFactory.Parking(b.Shape, wf, wb); if (lot.Drives.Length == 0) return l; float w = b.Width, plain = b.Spec.WidthCells * W.Cell, hw = plain / 2, step = plain / front.Length, lane = b.IsHome && b.Homes <= 4 ? 1.75f : 2.6f; var x = b.Xform(); var dir = (b.Ground[1] - b.Ground[0]) / w; var straight = BuildingFactory.Parking(b.Shape, default, default).Drives;
        foreach (var way in lot.Drives)
        {
            // How wide it is shows on the model of the straight lot, where the same drive may lie a little to the side.
            var m3 = x * way[0]; float at = (new Vector2(m3.X, m3.Z) - b.Ground[0]).Dot(dir), on = at / w * plain; foreach (var s in straight) if (MathF.Abs(s[0].X + hw - at / w * plain) < MathF.Abs(on - at / w * plain) || on == at / w * plain) on = s[0].X + hw; if (MathF.Abs(on - at / w * plain) > 4) on = at / w * plain; int i = Math.Clamp((int)(on / step), 0, front.Length - 1); byte k = front[i]; float left = lane, right = lane; if (k != 0) { int p = i, q = i; while (p > 0 && front[p - 1] == k) p--; while (q + 1 < front.Length && front[q + 1] == k) q++; float dl = on - p * step, dr = (q + 1) * step - on; if (dl < 6.6f) left = Math.Max(1, dl); if (dr < 6.6f) right = Math.Max(1, dr); } l.Add((Math.Max(0, at - left), Math.Min(w, at + right)));
        }
        l.Sort((p, q) => p.a.CompareTo(q.a)); for (int i = l.Count - 1; i > 0; i--) if (l[i].a < l[i - 1].z + 0.6f) { l[i - 1] = (l[i - 1].a, Math.Max(l[i - 1].z, l[i].z)); l.RemoveAt(i); } return l;
    }

    /// <summary>
    /// The way over the pavement at every driveway, from the front edge of the lot to the kerb: concrete, level with the walk, a little wider
    /// at the kerb and with a short ramp down to the road. Where the street climbs past a level lot it slopes up or down to the drive.
    /// </summary>
    void Crossing(Building b, RoadBuf m)
    {
        var e = b.Edge; if (!e.T.HasWalk) { _c.SetMouths(b, Array.Empty<Vector2>()); return; } var open = Openings(b); if (open == null) { _late = true; return; } var fl = b.Ground[0]; var dir = (b.Ground[1] - fl).Normalized(); var mouths = new List<Vector2>(); foreach (var (a, z) in open) { float s = e.C.Closest(fl + dir * ((a + z) / 2), out float far); if (far > e.T.Half + 17 || e.BridgeAt(s)) continue; float r = Math.Min(1.9f, (z - a) / 2); int n = 1 + (int)((z - a - 2 * r) / 2.6f + 0.95f); for (int i = 0; i < n; i++) mouths.Add(fl + dir * (n == 1 ? (a + z) / 2 : Mathf.Lerp(a + r, z - r, i / (n - 1f)))); } _c.SetMouths(b, mouths.ToArray()); if (b.State == BuildState.Construction) return;
        foreach (var (a, z) in open)
        {
            float mid = e.C.Closest(fl + dir * ((a + z) / 2), out float far), s0 = e.C.Closest(fl + dir * a, out _), s1 = e.C.Closest(fl + dir * z, out _); if (far > e.T.Half + 17 || e.BridgeAt(mid) || mid < e.CutA - 1 || mid > e.Length - e.CutB + 1 || MathF.Abs(s1 - s0) < 0.5f) continue; int side = (fl + dir * ((a + z) / 2) - e.C.At(mid)).Dot(e.C.Right(mid)) >= 0 ? 1 : -1, n = Math.Max(1, (int)MathF.Ceiling((z - a) / (!e.C.IsLine ? 1.5f : 4))); float sg = MathF.Sign(s1 - s0), asph = e.T.Asphalt, tuck = !e.C.IsLine ? 0.10f : 0.04f; var rows = new (Vector3 p, float x, float s)[7, n + 1];
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n; var q = fl + dir * Mathf.Lerp(a, z, t); float s = e.C.Closest(q, out float d), road = e.HeightAt(s) + 0.158f, lotY = Terraces.Level(b, q) + 0.078f, up = lotY - road, foot, inside = 0.03f; var outw = e.C.Right(s) * side;
                // Up to a higher lot over as much of the pavement as it takes; down to a lower one beyond the pavement.
                if (up >= 0) foot = Math.Max(asph + 0.35f, Math.Min(d - up / 0.14f, d - 0.05f)); else { foot = Math.Min(e.T.Half, d - 0.05f); inside = Math.Clamp(-up / 0.14f - (d - foot), 0.03f, 5); } var flat = asph + Math.Min(0.34f, (foot - asph) * 0.5f);
                void Row(int r, float lat, float y, float wide) { float ss = s + sg * wide * (2 * t - 1); var p = r < 2 ? q + outw * (lat - d) : e.C.At(ss) + e.C.Right(ss) * side * lat; y += r < 2 ? 0 : e.HeightAt(ss) - e.HeightAt(s); if (lat > e.T.Half + 0.3f) y = Math.Max(y, _c.Hf.Sample(p.X, p.Y) + 0.07f); rows[r, i] = (new Vector3(p.X, y, p.Y), side * lat, ss); }
                Row(0, d + inside, lotY, 0); Row(1, d, up >= 0 ? lotY : Mathf.Lerp(road, lotY, (d - foot) / (d + inside - foot)), 0); Row(2, foot, road, 0); Row(3, flat, road, 0); Row(4, asph - tuck, road - 0.006f, 0.35f); Row(5, asph - 0.46f, road - 0.146f, 0.35f); Row(6, asph - tuck, road - 0.146f, 0.8f);
            }
            float type = (float)e.T.Kind; int V((Vector3 p, float x, float s) v, Vector3 nn) => m.Add(v.p, nn, v.x, v.s, RoadMesher.SKerb, -1, type, 99, 99, 0); void Face((Vector3 p, float x, float s) v0, (Vector3 p, float x, float s) v1, (Vector3 p, float x, float s) v2, (Vector3 p, float x, float s) v3, Vector3 way) { var nn = (v1.p - v0.p).Cross(v2.p - v0.p) + (v2.p - v0.p).Cross(v3.p - v0.p); if (nn.LengthSquared() < 1e-9f) return; nn = nn.Normalized(); if (nn.Dot(way) < 0) nn = -nn; int o = V(v0, nn); V(v1, nn); V(v2, nn); V(v3, nn); m.Quad(o, o + 1, o + 2, o + 3); }
            for (int r = 0; r < 5; r++) for (int i = 0; i < n; i++) Face(rows[r, i], rows[r, i + 1], rows[r + 1, i + 1], rows[r + 1, i], Vector3.Up);
            // The sides: a short slope at the kerb, and a low wall where the way climbs over the pavement.
            foreach (int i in new[] { 0, n }) { var away = (rows[4, i].p - rows[4, n - i].p).Normalized(); Face(rows[4, i], rows[5, i], rows[6, i], rows[6, i], away + Vector3.Up); for (int r = 0; r < 3; r++) { var (p, q) = (rows[r, i], rows[r + 1, i]); float base_ = e.HeightAt(p.s) + 0.05f; if (p.p.Y < base_ + 0.13f && q.p.Y < base_ + 0.13f) continue; var p1 = (new Vector3(p.p.X, base_, p.p.Z), p.x, p.s); var q1 = (new Vector3(q.p.X, base_, q.p.Z), q.x, q.s); Face(p, q, q1, p1, away); } }
        }
    }
    const int Fine = 2, Edge_ = 28, Side_ = (int)Size / Fine + 2 * Edge_; readonly byte[] _on = new byte[Side_ * Side_], _how = new byte[Side_ * Side_]; readonly int[] _at = new int[(Side_ + 1) * (Side_ + 1)]; readonly int[] _off = new int[8]; static readonly (int x, int y)[] Eight = { (1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0), (-1, -1), (0, -1), (1, -1) };
    /// <summary>What lies where on a tile and around it: 1 a lot, 2 a street, 3 a railway, 4 a plot waiting for a building, 5 a garden or parking court, 0 nothing.</summary>
    void Survey(Rect2 area)
    {
        Array.Clear(_on); var o = area.Position - Vector2.One * Edge_ * Fine; var box = area.Grow(Edge_ * Fine); _built = 0; void Put(Vector2 p, byte k) { int x = (int)MathF.Floor((p.X - o.X) / Fine), y = (int)MathF.Floor((p.Y - o.Y) / Fine); if (x >= 0 && y >= 0 && x < Side_ && y < Side_) _on[y * Side_ + x] = Math.Max(_on[y * Side_ + x], k); }
        foreach (var b in _c.BuildingsIn(box)) { _built++; int x0 = Math.Max(0, (int)((b.Box.Position.X - o.X) / Fine)), x1 = Math.Min(Side_ - 1, (int)((b.Box.End.X - o.X) / Fine)), y0 = Math.Max(0, (int)((b.Box.Position.Y - o.Y) / Fine)), y1 = Math.Min(Side_ - 1, (int)((b.Box.End.Y - o.Y) / Fine)); for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) if (Poly.Contains(b.Ground, o + new Vector2(x + 0.5f, y + 0.5f) * Fine, 0.2f)) _on[y * Side_ + x] = 1; }
        foreach (var e in _c.Net.EdgesIn(box)) if (!e.T.IsPath) for (float s = e.A.Shape == JunctionShape.Bend ? e.CutA : 0, end = e.B.Shape == JunctionShape.Bend ? e.Length - e.CutB : e.Length; s <= end; s += 2.5f) if (!e.BridgeAt(s)) for (float t = -e.T.Half; t <= e.T.Half; t += 2.5f) Put(e.C.Offset(s, t), 2); foreach (var (c, half) in Curves(_c.Net.EdgesIn(box))) for (float s = 0; s <= c.Length; s += 2) for (float t = -half; t <= half; t += 2) Put(c.Offset(s, t), 2); foreach (var e in _c.Rail.EdgesIn(box)) if (e.T.Kind == RoadKind.Rail) for (float s = 0; s <= e.Length; s += 2.5f) for (float t = -e.T.Half; t <= e.T.Half; t += 2.5f) Put(e.C.Offset(s, t), 3);
        // Free plots are drawn by themselves and never twice. Ground that lies open to plots still waiting for a building looks like them.
        foreach (var c in _c.Zones.CellsIn(box)) if (Use(c).how is not Yard.None and var how) { var r = Poly.Bounds(c.P); for (int y = Math.Max(0, (int)((r.Position.Y - o.Y) / Fine)); y <= Math.Min(Side_ - 1, (int)((r.End.Y - o.Y) / Fine)); y++) for (int x = Math.Max(0, (int)((r.Position.X - o.X) / Fine)); x <= Math.Min(Side_ - 1, (int)((r.End.X - o.X) / Fine)); x++) if (_on[y * Side_ + x] == 0 && Poly.Contains(c.P, o + new Vector2(x + 0.5f, y + 0.5f) * Fine)) _on[y * Side_ + x] = how == Yard.Waiting ? (byte)4 : (byte)5; }
    }
    readonly float[] _soft = new float[Side_ * Side_]; int _built; bool _fade; const float Fade = 12;
    /// <summary>How far each spot of a tile lies from open land, in metres. Plots waiting for a building fade out towards it. A gap of one spot is no open land.</summary>
    void Soften()
    {
        bool Free(int x, int y) => _on[y * Side_ + x] == 0; Array.Fill(_soft, 99); for (int y = 0; y + 1 < Side_; y++) for (int x = 0; x + 1 < Side_; x++) if (Free(x, y) && Free(x + 1, y) && Free(x, y + 1) && Free(x + 1, y + 1)) { int at = y * Side_ + x; _soft[at] = _soft[at + 1] = _soft[at + Side_] = _soft[at + Side_ + 1] = 0; }
        const float A = Fine, B = Fine * 1.4142f; for (int y = 1; y + 1 < Side_; y++) for (int x = 1; x + 1 < Side_; x++) { int at = y * Side_ + x; _soft[at] = Math.Min(_soft[at], Math.Min(Math.Min(_soft[at - 1], _soft[at - Side_]) + A, Math.Min(_soft[at - Side_ - 1], _soft[at - Side_ + 1]) + B)); }
        for (int y = Side_ - 2; y > 0; y--) for (int x = Side_ - 2; x > 0; x--) { int at = y * Side_ + x; _soft[at] = Math.Min(_soft[at], Math.Min(Math.Min(_soft[at + 1], _soft[at + Side_]) + A, Math.Min(_soft[at + Side_ + 1], _soft[at + Side_ - 1]) + B)); }
    }
    /// <summary>How clearly a spot on a waiting plot shows that it is zoned: 0 beside open land, 1 further in.</summary>
    float Shown(Vector2 p, Rect2 area)
    {
        var q = (p - area.Position) / Fine + Vector2.One * (Edge_ - 0.5f); int x = Math.Clamp((int)q.X, 0, Side_ - 2), y = Math.Clamp((int)q.Y, 0, Side_ - 2), at = y * Side_ + x; float a = q.X - x, b = q.Y - y; return Math.Clamp((Mathf.Lerp(Mathf.Lerp(_soft[at], _soft[at + 1], a), Mathf.Lerp(_soft[at + Side_], _soft[at + Side_ + 1], a), b) - Fine) / Fade, 0, 1);
    }
    /// <summary>
    /// Ground that belongs to nobody but is shut in by lots and streets on all sides: the middle of a block, a wedge on the inside
    /// of a bend. Next to a street it is lawn, further in it is left to grow.
    /// </summary>
    IEnumerable<int> Enclosed(Rect2 area, List<Vector3> v, List<Vector2> uv, List<Color> col, List<int> idx)
    {
        if (_built < 3) yield break; Array.Clear(_how); var o = area.Position - Vector2.One * Edge_ * Fine;
        for (int y = Edge_ - 2; y <= Side_ - Edge_ + 1; y++) for (int x = Edge_ - 2; x <= Side_ - Edge_ + 1; x++)
        {
            if (_on[y * Side_ + x] != 0) continue; bool waits = false; int shut = 0, lots = 0, road = 99, slim = 99; for (int w = 0; w < 8; w++) { var (dx, dy) = Eight[w]; int far = dx != 0 && dy != 0 ? 20 : Edge_ - 1, k = 1; for (; k < far; k++) { byte q = _on[(y + dy * k) * Side_ + x + dx * k]; if (q is 0 or 5) continue; if (q == 4) { waits = true; continue; } shut++; if (q == 1) lots++; else if (q == 2) road = Math.Min(road, k); break; } if (shut < w) break; _off[w] = k; if (w >= 4) slim = Math.Min(slim, _off[w - 4] + k); } if (shut < 7 || lots < 3) continue; Shut++;
            _how[y * Side_ + x] = shut == 8 && !waits && (road <= 4 || slim <= 8) ? (byte)1 : (byte)2; /* a strip between two lots is part of their gardens */ if (x == Side_ - Edge_ + 1 && y % 16 == 0) yield return 0;
        }
        yield return 0;
        // A last bit between a garden and the lot or street next to it belongs to the garden.
        for (int y = Edge_ - 2; y <= Side_ - Edge_ + 1; y++) for (int x = Edge_ - 2; x <= Side_ - Edge_ + 1; x++) { int at = y * Side_ + x; if (_on[at] != 0 || _how[at] != 0) continue; bool garden = false, wall = false; foreach (var (dx, dy) in Eight) for (int k = 1; k < 3; k++) { byte q = _on[at + (dy * Side_ + dx) * k]; garden |= q == 5; wall |= q is 1 or 2; } if (garden && wall) _how[at] = 1; } yield return 0;
        // It reaches one spot under the lots and pavements around it, so no bare strip stays along them, and under free plots, but only just above the ground there.
        for (int y = Edge_ - 1; y <= Side_ - Edge_; y++) for (int x = Edge_ - 1; x <= Side_ - Edge_; x++) { int at = y * Side_ + x; if (_how[at] != 0 || _on[at] == 0) continue; foreach (var (dx, dy) in Eight) if (_how[at + dy * Side_ + dx] is 1 or 2) { _how[at] = 3; break; } } yield return 0;
        const int M = Side_ + 1; Array.Fill(_at, -1); for (int y = Edge_; y < Side_ - Edge_; y += 8) { for (int x = Edge_; x < Side_ - Edge_; x += 8) Sheet(x, y, 8); yield return 0; }
        // As few and as large squares as the ground and the colours allow. Up to 4 m they fit the points of the ground as they are. What lies under a lot or a street does no harm.
        void Sheet(int x, int y, int n)
        {
            bool any = false, one = true; for (int j = 0; j < n; j++) for (int i = 0; i < n; i++) { int at = (y + j) * Side_ + x + i; if (_how[at] != 0) any = true; if (_how[at] is 0 or 3 && _on[at] is not (1 or 2)) one = false; } if (!any) return;
            if (n == 1) { Square(Point(x, y), Point(x + 1, y), Point(x, y + 1), Point(x + 1, y + 1)); return; }
            (float open, float wild, float up) tone = (-1, 0, 0); for (int j = 0; j <= n && one; j++) for (int i = 0; i <= n && one; i++) { var t = Tone(x + i, y + j); if (t.open < 0) continue; if (tone.open < 0) tone = t; else one = t == tone; }
            if (one && n > 2) { Span<Pt> q = stackalloc Pt[4]; for (int i = 0; i < 4; i++) q[i] = new Pt(o + new Vector2(x + (i < 2 ? n : 0), y + (i is 1 or 2 ? n : 0)) * Fine, default, default, 0); one = Fits(q, true); }
            if (one) Square(Point(x, y, tone), Point(x + n, y, tone), Point(x, y + n, tone), Point(x + n, y + n, tone)); else for (int k = 0; k < 4; k++) Sheet(x + (k & 1) * n / 2, y + (k >> 1) * n / 2, n / 2);
        }
        void Square(int a, int b, int c, int d) { if (a < 0 || b < 0 || c < 0 || d < 0) return; idx.Add(a); idx.Add(b); idx.Add(c); idx.Add(b); idx.Add(d); idx.Add(c); }
        // Where lawn turns into wild ground the two blend, and towards open land it thins out. Under lots and streets, where nothing is seen, "open" is -1.
        (float open, float wild, float up) Tone(int x, int y)
        {
            float wild = 0, open = 0, up = 0.042f; int n = 0; for (int k = 0; k < 16; k++) { int at = (y + 1 - (k >> 2)) * Side_ + x + 1 - (k & 3); byte z = _how[at]; if (z is 0 or 3 && _on[at] != 0) { if (_on[at] >= 4 && (k & 3) is 1 or 2 && k >> 2 is 1 or 2) up = 0.012f; continue; } n++; if (z == 0) open++; else wild += z - 1; } return n == 0 ? (-1, 0, up) : (Math.Min(1, open / n * 1.7f), Math.Min(1, (wild + open * 2) / n), up);
        }
        int Point(int x, int y, (float open, float wild, float up)? of = null)
        {
            ref int at = ref _at[y * M + x]; if (at != -1) return at; var q = o + new Vector2(x, y) * Fine; float h = _c.Hf.Sample(q.X, q.Y); if (h < W.Water + 0.3f) return at = -2; var t = Tone(x, y); bool unseen = t.open < 0; if (unseen) t = of ?? (0, 0, t.up); v.Add(new Vector3(q.X, h + t.up, q.Y)); uv.Add(q); col.Add(new Color(1, 0.5f, t.open, t.wild)); int k = v.Count - 1; if (!unseen) at = k; return k;
        }
    }
    /// <summary>A lot on this tile was not finished yet: look again a little later.</summary>
    bool _late; readonly List<(int tile, double when)> _again = new();
    /// <summary>One or two plots left over between lots are too narrow for a building of their own: the neighbor uses them.</summary>
    static Building Beside(ZoneCell c)
    {
        int a = c.Col, z = c.Col; while (z - a < 3 && c.St.At(a - 1, 0) is { B: null }) a--; while (z - a < 3 && c.St.At(z + 1, 0) is { B: null }) z++; if (z - a >= 2) return null; var l = c.St.At(a - 1, 0)?.B; var r = c.St.At(z + 1, 0)?.B; if (l?.Civic != null || l?.State == BuildState.Construction) l = null; if (r?.Civic != null || r?.State == BuildState.Construction) r = null; return l ?? r;
    }
    enum Yard { None, Waiting, Garden, Parking }
    /// <summary>A corner of a piece of grass or paving: how far it lies above the ground (L), and its own height (H) where that is more.</summary>
    record struct Pt(Vector2 P, Vector2 Uv, Color C, float L, float H = -1e9f)
    {
        public Pt To(Pt b, float t) => new(P.Lerp(b.P, t), Uv.Lerp(b.Uv, t), C.Lerp(b.C, t), L + (b.L - L) * t, H + (b.H - H) * t);
    }
    /// <summary>Keeps the part of a piece where x * nx + z * nz is at least d.</summary>
    static int Cut(ReadOnlySpan<Pt> p, Span<Pt> to, float nx, float nz, float d)
    {
        int n = 0; for (int i = 0; i < p.Length; i++) { var a = p[i]; var b = p[i + 1 < p.Length ? i + 1 : 0]; float da = a.P.X * nx + a.P.Y * nz - d, db = b.P.X * nx + b.P.Y * nz - d; bool ina = da > -0.002f, inb = db > -0.002f; if (ina) to[n++] = a; if (ina != inb && MathF.Abs(da) > 0.002f && MathF.Abs(db) > 0.002f) to[n++] = a.To(b, da / (da - db)); } return n;
    }
    /// <summary>
    /// Lays a convex piece on the ground. The ground bends every 4 m, and between the corners of a larger piece its folds came up through the grass as jagged brown lines.
    /// So a piece is cut along the triangles the ground is drawn with, unless it lies well enough as it is. Points from "o" on are shared.
    /// </summary>
    void Drape(ReadOnlySpan<Pt> p, int o, List<Vector3> v, List<Vector2> uv, List<Color> col, List<int> idx)
    {
        const float S = W.HStep; float x0 = 1e9f, x1 = -1e9f, z0 = 1e9f, z1 = -1e9f, area = 0; for (int i = 0; i < p.Length; i++) { var a = p[i].P; var b = p[(i + 1) % p.Length].P; x0 = Math.Min(x0, a.X); x1 = Math.Max(x1, a.X); z0 = Math.Min(z0, a.Y); z1 = Math.Max(z1, a.Y); a -= p[0].P; b -= p[0].P; area += a.X * b.Y - b.X * a.Y; /* from its own corner, see Poly.SignedArea */ } bool cw = area > 0; if (p.Length > 24) { Fan(p); return; }
        // Along its sides a piece gets a point wherever the ground bends there. Its neighbor gets the same ones, so no slit opens between the two.
        Span<Pt> rim = stackalloc Pt[96]; Span<float> on = stackalloc float[40]; int corners = 0, r = 1; var mid = p[0]; for (int i = 1; i < p.Length; i++) mid = mid.To(p[i], 1f / (i + 1)); rim[0] = mid; for (int i = 0; i < p.Length; i++)
        {
            var a = p[i]; var b = p[(i + 1) % p.Length]; rim[r++] = a; corners++; int n = 0; on[n++] = 0; void Lines(Span<float> t, float from, float to) { if (MathF.Abs(to - from) < 0.01f) return; for (int k = (int)MathF.Ceiling(Math.Min(from, to) / S); k * S < Math.Max(from, to) && n < 38; k++) t[n++] = (k * S - from) / (to - from); } Lines(on, a.P.X, b.P.X); Lines(on, a.P.Y, b.P.Y); Lines(on, a.P.X + a.P.Y, b.P.X + b.P.Y); on[n++] = 1; on[..n].Sort(); if (r + n > 90) { r = 0; break; }
            float G(float t) { var q = a.P.Lerp(b.P, t); return _c.Hf.Sample(q.X, q.Y); } float last = 0, hl = G(0); for (int k = 1; k + 1 < n; k++) { float t = on[k], u = on[k + 1]; if (t - last < 0.01f || u - t < 0.01f) continue; float h = G(t); if (MathF.Abs(h - hl - (G(u) - hl) * (t - last) / (u - last)) < 0.004f) continue; rim[r++] = a.To(b, t); last = t; hl = h; }
        }
        if (!_fade && r == corners + 1 && Fits(p)) { Fan(p); return; } if (!_fade && r > corners + 1) { rim[r++] = rim[1]; if (Fits(rim[..r])) { Fan(rim[..r]); return; } }
        Span<Pt> a1 = stackalloc Pt[40], a2 = stackalloc Pt[40], a3 = stackalloc Pt[40], a4 = stackalloc Pt[40]; for (int z = (int)MathF.Floor(z0 / S); z * S < z1; z++)
        {
            int n = Cut(p, a1, 0, 1, z * S); n = Cut(a1[..n], a2, 0, -1, -(z + 1) * S); if (n < 3) continue; for (int x = (int)MathF.Floor(x0 / S); x * S < x1; x++) { int m = Cut(a2[..n], a1, 1, 0, x * S); m = Cut(a1[..m], a3, -1, 0, -(x + 1) * S); if (m < 3) continue; float d = (x + z + 1) * S; Fan(a4[..Cut(a3[..m], a4, 1, 1, d)]); Fan(a4[..Cut(a3[..m], a4, -1, -1, -d)]); }
        }
        void Fan(ReadOnlySpan<Pt> q)
        {
            if (q.Length < 3) return; float w = 0; for (int i = 1; i + 1 < q.Length; i++) { var e = q[i].P - q[0].P; var f = q[i + 1].P - q[0].P; w += MathF.Abs(e.X * f.Y - e.Y * f.X); } if (w < 0.004f) return; int first = At(q[0]), last = At(q[1]); for (int i = 2; i < q.Length; i++) { int k = At(q[i]); if (first != last && last != k && k != first) { idx.Add(first); idx.Add(cw ? last : k); idx.Add(cw ? k : last); } last = k; }
        }
        int At(in Pt q) { for (int i = v.Count - 1; i >= o; i--) if (MathF.Abs(v[i].X - q.P.X) < 0.004f && MathF.Abs(v[i].Z - q.P.Y) < 0.004f) return i; v.Add(new Vector3(q.P.X, Math.Max(q.H, _c.Hf.Sample(q.P.X, q.P.Y) + q.L), q.P.Y)); uv.Add(q.Uv); col.Add(q.C); return v.Count - 1; }
    }
    /// <summary>Whether a piece that is only held at its corners lies on the ground everywhere: nowhere may the ground come up through it, nowhere may it float.</summary>
    bool Fits(ReadOnlySpan<Pt> p, bool straight = false)
    {
        var h = _c.Hf; Span<float> y = stackalloc float[p.Length]; for (int i = 0; i < p.Length; i++) y[i] = h.Sample(p[i].P.X, p[i].P.Y); static bool Off(float d) => d > 0.02f || d < -0.07f;
        for (int i = 0; i < p.Length; i++) for (int far = 0; far < 2; far++) { int j = far == 0 ? (i + 1) % p.Length : 0; if (far == 1 && (i < 2 || i + 1 == p.Length)) continue; int n = (int)(p[i].P.DistanceTo(p[j].P) / 1.3f); for (int k = 1; k < n; k++) { float t = k / (float)n; var q = p[i].P.Lerp(p[j].P, t); float d = h.Sample(q.X, q.Y) - Mathf.Lerp(y[i], y[j], t); if (Off(d) || straight && far == 0 && MathF.Abs(d) > 0.005f) return false; } }
        for (int i = 1; i + 1 < p.Length; i++)
        {
            var a = p[0].P; var b = p[i].P - a; var c = p[i + 1].P - a; float k = b.X * c.Y - b.Y * c.X; if (MathF.Abs(k) < 0.01f) continue; int x0 = (int)MathF.Ceiling((a.X + Math.Min(0, Math.Min(b.X, c.X))) / 4), x1 = (int)((a.X + Math.Max(0, Math.Max(b.X, c.X))) / 4), z0 = (int)MathF.Ceiling((a.Y + Math.Min(0, Math.Min(b.Y, c.Y))) / 4), z1 = (int)((a.Y + Math.Max(0, Math.Max(b.Y, c.Y))) / 4);
            for (int z = z0; z <= z1; z++) for (int x = x0; x <= x1; x++) { float qx = x * 4 - a.X, qz = z * 4 - a.Y, s = (qx * c.Y - qz * c.X) / k, t = (b.X * qz - b.Y * qx) / k; if (s >= 0 && t >= 0 && s + t <= 1 && Off(h.At(x, z) - y[0] - (y[i] - y[0]) * s - (y[i + 1] - y[0]) * t)) return false; }
        }
        return true;
    }
    /// <summary>
    /// What a free plot looks like, and whose it is. Behind a shop it is parking, between two lots the neighbor uses it, in front it waits for a building.
    /// Behind a home the garden ends at the fence: what lies beyond is open land, or the inside of a block, which is laid out by itself.
    /// </summary>
    static (Yard how, Building b) Use(ZoneCell c)
    {
        if (c.B != null || c.Zone is Zone.None or Zone.Civic or Zone.IndAgri) return (Yard.None, null); bool Parks(Building b) => b.Civic == null && !b.IsHome && b.State != BuildState.Construction;
        for (int r = c.Row - 1; r >= 0; r--) if (c.St.At(c.Col, r)?.B is { } front) return Parks(front) ? (Yard.Parking, front) : (Yard.None, front);
        return Beside(c) is { } side ? (Parks(side) ? Yard.Parking : Yard.Garden, side) : (Yard.Waiting, null);
    }
    IEnumerable<int> Lay(int tile)
    {
        var ways = new RoadBuf(); var area = new Rect2(tile % N * Size, tile / N * Size, Size, Size); var v = new List<Vector3>(); var uv = new List<Vector2>(); var col = new List<Color>(); var idx = new List<int>(); var spots = new List<(Vector3, Vector3)>();
        Survey(area); yield return 0; Soften(); yield return 0; int done = 0; foreach (var c in _c.Zones.CellsIn(area).ToArray()) { Plot(c, area, v, uv, col, idx, spots); if (++done % 8 == 0) yield return 0; }
        foreach (var b in _c.BuildingsIn(area).ToArray()) if (area.HasPoint(b.Center) && b.Edge != null && _c.Buildings.TryGetValue(b.Id, out var here) && here == b) { Apron(b, v, uv, col, idx); long t1 = System.Diagnostics.Stopwatch.GetTimestamp(); Crossing(b, ways); CrossMs += System.Diagnostics.Stopwatch.GetElapsedTime(t1).TotalMilliseconds; yield return 0; }
        foreach (var _ in Enclosed(area, v, uv, col, idx)) yield return 0; Show(tile, area, ways, v, uv, col, idx, spots);
    }
    void Plot(ZoneCell c, Rect2 area, List<Vector3> v, List<Vector2> uv, List<Color> col, List<int> idx, List<(Vector3, Vector3)> spots)
    {
        if (!area.HasPoint(c.C)) return; var (how, b) = Use(c); if (how == Yard.None) return; Span<Pt> room = stackalloc Pt[24];
        bool park = how == Yard.Parking; int first = b == null ? 0 : c.Row; if (b != null) while (first > 0 && c.St.At(c.Col, first - 1)?.B == null) first--;
        float kind = b == null ? 1 : park ? 0.5f : 0, tone = (b?.Id * 37 % 100 ?? 50) / 100f; var e = c.St.E; float mid = (c.St.S[c.Col] + c.St.S[c.Col + 1]) * 0.5f; var dir = e.C.Dir(mid); var outw = e.C.Right(mid) * c.St.Side; var at = e.C.At(mid) + outw * e.T.Half;
        var piece = room[..Math.Min(room.Length, c.P.Length)]; for (int i = 0; i < piece.Length; i++) { var w = c.P[i] - at; piece[i] = new Pt(c.P[i], new Vector2(w.Dot(dir) + c.Col * W.Cell, w.Dot(outw) - first * W.Cell), new Color(kind, tone, 0, 1), 0.05f); } int from = v.Count; if (b == null) { float least = 1, most = 0; foreach (var q in piece) { float z = Shown(q.P, area); least = Math.Min(least, z); most = Math.Max(most, z); } float m = Shown(c.C, area); _fade = Math.Max(most, m) - Math.Min(least, m) > 0.02f; } Drape(piece, from, v, uv, col, idx); _fade = false; if (b == null) for (int i = from; i < v.Count; i++) col[i] = new Color(0.85f, Shown(new Vector2(v[i].X, v[i].Z), area), 0, 1);
        if (park && c.Row == first && c.Fullness > 0.9f) for (int k = 0; k < 3; k++) { var q = at + dir * (k * 2.6f - 2.6f) + outw * (first * W.Cell + 2.9f); if (Poly.Contains(c.P, q)) spots.Add((new Vector3(q.X, _c.Hf.Sample(q.X, q.Y) + 0.06f, q.Y), new Vector3(outw.X, 0, outw.Y))); }
    }
    void Show(int tile, Rect2 area, RoadBuf ways, List<Vector3> v, List<Vector2> uv, List<Color> col, List<int> idx, List<(Vector3, Vector3)> spots)
    {
        if (_tiles.Remove(tile, out var old)) old.QueueFree(); if (_cross.Remove(tile, out old)) old.QueueFree(); _spots.Remove(tile);
        if (ways.I.Count > 0) { var at = new Vector3(area.Position.X, 0, area.Position.Y); for (int i = 0; i < ways.P.Count; i++) ways.P[i] -= at; var way = new MeshInstance3D { Mesh = ways.ToMesh(_paved), Position = at, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = 1000 * Math.Max(1, Gfx.Reach) }; AddChild(way); _cross[tile] = way; }
        if (spots.Count > 0) _spots[tile] = spots; if (idx.Count == 0) return; for (int i = 0; i < uv.Count; i++) if (uv[i].X > 1500 || uv[i].Y > 1500) uv[i] -= area.Position; /* small numbers: the packed format keeps only so many digits */ using var arr = new Godot.Collections.Array(); arr.Resize((int)Mesh.ArrayType.Max); arr[(int)Mesh.ArrayType.Vertex] = v.ToArray(); arr[(int)Mesh.ArrayType.TexUV] = uv.ToArray(); arr[(int)Mesh.ArrayType.Color] = col.ToArray(); var nrm = new Vector3[v.Count]; for (int i = 0; i < nrm.Length; i++) nrm[i] = _c.Hf.Normal(v[i].X, v[i].Z); arr[(int)Mesh.ArrayType.Normal] = nrm; arr[(int)Mesh.ArrayType.Index] = idx.ToArray();
        var mesh = new ArrayMesh(); mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arr, null, null, Mesh.ArrayFormat.FlagCompressAttributes); mesh.SurfaceSetMaterial(0, _mat); var inst = new MeshInstance3D { Mesh = mesh, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = 1500 * Math.Max(1, Gfx.Reach) }; inst.SetMeta("yard", true); AddChild(inst); _tiles[tile] = inst;
    }
}

public sealed partial class City
{
    /// <summary>Plants a few trees and shrubs on the ground behind a finished building, where it lies inside a block. Open land beyond the last fence stays as it is. Done once per lot.</summary>
    public void PlantYard(Building b)
    {
        if (b.Edge == null || b.Civic != null || b.Dev == Dev.IR) return; var rng = new Random(b.Id * 131 + 7); bool home = b.IsHome && b.Look is not (Look.ApartmentSlab or Look.ApartmentMid or Look.ApartmentTower);
        foreach (var c in Zones.CellsIn(b.Box.Grow(44)))
        {
            if (c.B != null || c.Row == 0 || c.Zone is Zone.None or Zone.Civic) continue; Building own = null; for (int r = c.Row - 1; r >= 0 && own == null; r--) own = c.St.At(c.Col, r)?.B; if (own != b) continue; var far = c.C + c.St.E.C.Right(c.St.S[c.Col]) * c.St.Side * 20; if (!BuildingsIn(new Rect2(far, Vector2.Zero).Grow(10)).Any(o => o != b)) continue; int n = home ? rng.Next(3) : rng.Next(4) == 0 ? 1 : 0;
            for (int i = 0; i < n; i++) { var p = c.C + new Vector2((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f) * 5; bool bush = rng.Next(3) == 0; if (Poly.Contains(c.P, p)) Trees.Add(Local(new TreeInst { X = p.X, Z = p.Y, Kind = (byte)(bush ? 4 : rng.Next(2)), Height = bush ? 1.2f + (float)rng.NextDouble() : 4.5f + (float)rng.NextDouble() * 5, Rot = (float)rng.NextDouble() * 6.28f })); }
        }
    }
}