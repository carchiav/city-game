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
        Gfx.Changed += Ranges; c.Zones.Changed += Mark; c.BuildingAdded += b => Mark(b.Box); c.BuildingRemoved += b => { Mark(b.Box); c.DropMouths(b.Id); }; c.BuildingChanged += b => { if (b.State == BuildState.Active && b.Age < 90) Mark(b.Box); }; Mark(new Rect2(0, 0, W.Size, W.Size));
    }
    void Ranges() { foreach (var t in _tiles.Values) t.VisibilityRangeEnd = 1500 * Math.Max(1, Gfx.Reach); foreach (var t in _cross.Values) t.VisibilityRangeEnd = 1000 * Math.Max(1, Gfx.Reach); }
    public override void _ExitTree() => Gfx.Changed -= Ranges;
    void Mark(Rect2 r) { r = r.Grow(50); for (int z = Math.Max(0, (int)(r.Position.Y / Size)); z <= Math.Min(N - 1, (int)(r.End.Y / Size)); z++) for (int x = Math.Max(0, (int)(r.Position.X / Size)); x <= Math.Min(N - 1, (int)(r.End.X / Size)); x++) _dirty.Add(z * N + x); }
    public override void _Process(double delta) { _c.ClearMouths(); for (int i = _again.Count - 1; i >= 0; i--) if (_again[i].when < Time.GetTicksMsec()) { _dirty.Add(_again[i].tile); _again.RemoveAt(i); } if (_dirty.Count == 0 || (_wait -= (float)delta) > 0) return; _wait = 0.12f; if (_dirty.Count <= 40) { Next(); return; } _wait = 0; var sw = System.Diagnostics.Stopwatch.StartNew(); while (_dirty.Count > 0 && sw.Elapsed.TotalMilliseconds < 6) Next(); }
    /// <summary>Builds the waiting tile that is nearest to the camera.</summary>
    void Next() { var p = GetViewport().GetCamera3D()?.GlobalPosition ?? Vector3.Zero; int best = -1; float bd = 1e18f; foreach (int i in _dirty) { float dx = (i % N + 0.5f) * Size - p.X, dz = (i / N + 0.5f) * Size - p.Z, d = dx * dx + dz * dz; if (d < bd) { bd = d; best = i; } } _dirty.Remove(best); Build(best); }
    public int Waiting => _dirty.Count; public static int Shut; public static double CrossMs, TileMs;
    /// <summary>Parked cars in the courts of one area.</summary>
    public IEnumerable<(Vector3 p, Vector3 d)> Spots(Rect2 r) { foreach (var (i, l) in _spots) if (r.Intersects(new Rect2(i % N * Size, i / N * Size, Size, Size))) foreach (var s in l) yield return s; }

    /// <summary>
    /// Lots are straight in front, streets are not. Whatever lies between the front of a lot and the pavement of a curved street
    /// is laid out as part of the lot: lawn where it has lawn, driveway where it has a driveway.
    /// </summary>
    void Apron(Building b, List<Vector3> v, List<Vector2> uv, List<Color> col, List<int> idx) { Apron(b, b.Ground[0], b.Ground[1], b.Front, true, v, uv, col, idx); for (int k = 1; k <= 3; k += 2) { var p0 = b.Ground[k]; var p1 = b.Ground[(k + 1) % 4]; if (p0.DistanceTo(p1) < 3) continue; var o = Curve2.RightOf((p1 - p0).Normalized()); if (o.Dot((p0 + p1) / 2 - b.Center) < 0) o = -o; Apron(b, p0, p1, o, false, v, uv, col, idx); } }
    void Apron(Building b, Vector2 fl, Vector2 fr, Vector2 outw, bool face, List<Vector3> v, List<Vector2> uv, List<Color> col, List<int> idx)
    {
        float w = fl.DistanceTo(fr); int n = Math.Max(2, (int)MathF.Ceiling(w / 1.5f)); var near = _c.Net.EdgesIn(new Rect2(fl, Vector2.Zero).Expand(fr).Grow(22)).Where(e => !e.T.IsPath && !e.BridgeAt(e.C.Closest((fl + fr) / 2, out _))).ToArray(); if (near.Length == 0) return; var gap = new float[n + 1]; float most = 0;
        for (int i = 0; i <= n; i++)
        {
            // Step towards the street until the property line is reached. Going at an angle takes a few steps.
            var p = fl.Lerp(fr, i / (float)n); float d = 0; bool hit = false; for (int k = 0; k < 14 && d < 20; k++) { float g = 1e9f; var q = p + outw * d; foreach (var e in near) { float s = e.C.Closest(q, out float x); bool end = s < 0.01f && e.A.Edges.Count == 1 || s > e.Length - 0.01f && e.B.Edges.Count == 1; g = Math.Min(g, x - e.T.Half + (end ? 3 : 0)); } if (g < 0.06f) { hit = true; break; } d += g; } if (hit && !face && (d > 14 || d > 0.3f && Taken(p + outw * (d * 0.5f)) || d > 3 && Taken(p + outw * (d - 1)))) hit = false; /* beside the lot only slivers that belong to nobody */ gap[i] = hit ? Math.Max(0, d) : -1; most = Math.Max(most, gap[i]);
        }
        bool Taken(Vector2 q) { var o = _c.BuildingAt(q); return o != null && o != b; }
        if (most < 0.35f) return; var front = face ? BuildingFactory.Front(b.Shape) : null; if (face && front == null) _late = true; bool paved = !b.IsHome && b.Civic == null && b.Dev <= Dev.CO3;
        for (int i = 0; i < n; i++)
        {
            float g0 = gap[i] >= 0 ? gap[i] : gap[i + 1], g1 = gap[i + 1] >= 0 ? gap[i + 1] : gap[i]; if (!face && (gap[i] < 0 || gap[i + 1] < 0)) continue; if (g0 < 0.05f && g1 < 0.05f || g0 < 0) continue; var a = fl.Lerp(fr, i / (float)n); var c = fl.Lerp(fr, (i + 1) / (float)n); int at = front is { Length: > 0 } ? Math.Clamp((int)((i + 0.5f) / n * front.Length), 0, front.Length - 1) : -1; byte k = at >= 0 ? front[at] : paved ? (byte)2 : (byte)0; float kind = k == 0 ? 0 : k == 1 ? 0.35f : 0.68f; int o = v.Count, m = Math.Max(1, (int)(Math.Max(g0, g1) / 4) + 1);
            for (int r = 0; r <= m; r++) foreach (var (p, g) in new[] { (a, g0), (c, g1) }) { var q = p + outw * (g * r / m); float t = r / (float)m, h = Mathf.Lerp(b.Y + 0.05f, Road(q), t); v.Add(new Vector3(q.X, Math.Max(h, _c.Hf.Sample(q.X, q.Y) + 0.04f), q.Y)); uv.Add(new Vector2(q.X, q.Y)); col.Add(new Color(kind, 0.5f, 0, 1)); }
            for (int r = 0; r < m; r++) { int x = o + r * 2; idx.Add(x); idx.Add(x + 1); idx.Add(x + 2); idx.Add(x + 1); idx.Add(x + 3); idx.Add(x + 2); }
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
        var e = b.Edge; if (!e.T.HasWalk) { _c.SetMouths(b, Array.Empty<Vector2>()); return; } var open = Openings(b); if (open == null) { _late = true; return; } var fl = b.Ground[0]; var dir = (b.Ground[1] - fl).Normalized(); var mouths = new List<Vector2>(); foreach (var (a, z) in open) { float s = e.C.Closest(fl + dir * ((a + z) / 2), out float far); if (far > e.T.Half + 9 || e.BridgeAt(s)) continue; float r = Math.Min(1.9f, (z - a) / 2); int n = 1 + (int)((z - a - 2 * r) / 2.6f + 0.95f); for (int i = 0; i < n; i++) mouths.Add(fl + dir * (n == 1 ? (a + z) / 2 : Mathf.Lerp(a + r, z - r, i / (n - 1f)))); } _c.SetMouths(b, mouths.ToArray()); if (b.State == BuildState.Construction) return;
        foreach (var (a, z) in open)
        {
            float mid = e.C.Closest(fl + dir * ((a + z) / 2), out float far), s0 = e.C.Closest(fl + dir * a, out _), s1 = e.C.Closest(fl + dir * z, out _); if (far > e.T.Half + 9 || e.BridgeAt(mid) || mid < e.CutA - 1 || mid > e.Length - e.CutB + 1 || MathF.Abs(s1 - s0) < 0.5f) continue; int side = (fl + dir * ((a + z) / 2) - e.C.At(mid)).Dot(e.C.Right(mid)) >= 0 ? 1 : -1, n = Math.Max(1, (int)MathF.Ceiling((z - a) / (e.C.IsArc ? 1.5f : 4))); float sg = MathF.Sign(s1 - s0), asph = e.T.Asphalt, tuck = e.C.IsArc ? 0.10f : 0.04f; var rows = new (Vector3 p, float x, float s)[7, n + 1];
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n; var q = fl + dir * Mathf.Lerp(a, z, t); float s = e.C.Closest(q, out float d), road = e.HeightAt(s) + 0.158f, lotY = b.Y + 0.078f, up = lotY - road, foot, inside = 0.03f; var outw = e.C.Right(s) * side;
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
    const int Fine = 2, Edge_ = 28, Side_ = (int)Size / Fine + 2 * Edge_; readonly byte[] _on = new byte[Side_ * Side_]; readonly int[] _off = new int[8]; static readonly (int x, int y)[] Eight = { (1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0), (-1, -1), (0, -1), (1, -1) };
    /// <summary>
    /// Ground that belongs to nobody but is shut in by lots and streets on all sides: the middle of a block, a wedge on the inside
    /// of a bend. Next to a street it is lawn, further in it is left to grow.
    /// </summary>
    void Enclosed(Rect2 area, List<Vector3> v, List<Vector2> uv, List<Color> col, List<int> idx)
    {
        Array.Clear(_on); var o = area.Position - Vector2.One * Edge_ * Fine; var box = area.Grow(Edge_ * Fine); int built = 0; void Put(Vector2 p, byte k) { int x = (int)MathF.Floor((p.X - o.X) / Fine), y = (int)MathF.Floor((p.Y - o.Y) / Fine); if (x >= 0 && y >= 0 && x < Side_ && y < Side_) _on[y * Side_ + x] = Math.Max(_on[y * Side_ + x], k); }
        foreach (var b in _c.BuildingsIn(box)) { built++; int x0 = Math.Max(0, (int)((b.Box.Position.X - o.X) / Fine)), x1 = Math.Min(Side_ - 1, (int)((b.Box.End.X - o.X) / Fine)), y0 = Math.Max(0, (int)((b.Box.Position.Y - o.Y) / Fine)), y1 = Math.Min(Side_ - 1, (int)((b.Box.End.Y - o.Y) / Fine)); for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) if (Poly.Contains(b.Ground, o + new Vector2(x + 0.5f, y + 0.5f) * Fine, 0.2f)) _on[y * Side_ + x] = 1; }
        if (built < 3) return; foreach (var e in _c.Net.EdgesIn(box)) if (!e.T.IsPath) for (float s = 0; s <= e.Length; s += 2.5f) if (!e.BridgeAt(s)) for (float t = -e.T.Half; t <= e.T.Half; t += 2.5f) Put(e.C.Offset(s, t), 2); foreach (var e in _c.Rail.EdgesIn(box)) if (e.T.Kind == RoadKind.Rail) for (float s = 0; s <= e.Length; s += 2.5f) for (float t = -e.T.Half; t <= e.T.Half; t += 2.5f) Put(e.C.Offset(s, t), 3);
        for (int y = Edge_; y < Side_ - Edge_; y++) for (int x = Edge_; x < Side_ - Edge_; x++)
        {
            if (_on[y * Side_ + x] != 0) continue; int shut = 0, lots = 0, road = 99, slim = 99; for (int w = 0; w < 8; w++) { var (dx, dy) = Eight[w]; int far = dx != 0 && dy != 0 ? 20 : Edge_, k = 1; for (; k < far; k++) { byte q = _on[(y + dy * k) * Side_ + x + dx * k]; if (q == 0) continue; shut++; if (q == 1) lots++; else if (q == 2) road = Math.Min(road, k); break; } if (shut <= w) break; _off[w] = k; if (w >= 4) slim = Math.Min(slim, _off[w - 4] + k); } if (shut < 8 || lots < 3) continue; Shut++;
            float kind = road <= 4 || slim <= 8 ? 0 : 1; /* a strip between two lots is part of their gardens */ int a = v.Count; var p = o + new Vector2(x, y) * Fine; bool wet = false; for (int i = 0; i < 4; i++) { var q = p + new Vector2(i & 1, i >> 1) * Fine + new Vector2((i & 1) == 0 ? -1.5f : 1.5f, i < 2 ? -1.5f : 1.5f) * 1f; float h = _c.Hf.Sample(q.X, q.Y); wet |= h < W.Water + 0.3f; v.Add(new Vector3(q.X, h + 0.035f, q.Y)); uv.Add(q); col.Add(new Color(kind, 0.5f, 0, 1)); } if (wet) { v.RemoveRange(a, 4); uv.RemoveRange(a, 4); col.RemoveRange(a, 4); continue; } idx.Add(a); idx.Add(a + 1); idx.Add(a + 2); idx.Add(a + 1); idx.Add(a + 3); idx.Add(a + 2);
        }
    }

    /// <summary>A lot on this tile was not finished yet: look again a little later.</summary>
    bool _late; readonly List<(int tile, double when)> _again = new();
    void Build(int tile)
    {
        long t0 = System.Diagnostics.Stopwatch.GetTimestamp(); _late = false; Lay(tile); TileMs += System.Diagnostics.Stopwatch.GetElapsedTime(t0).TotalMilliseconds; if (_late) _again.Add((tile, Time.GetTicksMsec() + 1500));
    }
    /// <summary>One or two plots left over between lots are too narrow for a building of their own: the neighbor uses them.</summary>
    static Building Beside(ZoneCell c)
    {
        int a = c.Col, z = c.Col; while (z - a < 3 && c.St.At(a - 1, 0) is { B: null }) a--; while (z - a < 3 && c.St.At(z + 1, 0) is { B: null }) z++; if (z - a >= 2) return null; var l = c.St.At(a - 1, 0)?.B; var r = c.St.At(z + 1, 0)?.B; if (l?.Civic != null || l?.State == BuildState.Construction) l = null; if (r?.Civic != null || r?.State == BuildState.Construction) r = null; return l ?? r;
    }
    void Lay(int tile)
    {
        if (_tiles.Remove(tile, out var old)) old.QueueFree(); if (_cross.Remove(tile, out old)) old.QueueFree(); var ways = new RoadBuf(); _spots.Remove(tile); var area = new Rect2(tile % N * Size, tile / N * Size, Size, Size); var v = new List<Vector3>(); var uv = new List<Vector2>(); var col = new List<Color>(); var idx = new List<int>(); var spots = new List<(Vector3, Vector3)>();
        foreach (var c in _c.Zones.CellsIn(area))
        {
            if (c.B != null || c.Zone is Zone.None or Zone.Civic or Zone.IndAgri || !area.HasPoint(c.C)) continue; Building b = null; for (int r = c.Row - 1; r >= 0 && b == null; r--) b = c.St.At(c.Col, r)?.B; if (b?.Civic != null) b = null; b ??= Beside(c);
            bool park = b != null && !b.IsHome && b.State != BuildState.Construction; int first = b == null ? 0 : c.Row; if (b != null) while (first > 0 && c.St.At(c.Col, first - 1)?.B == null) first--;
            float kind = b == null ? 1 : park ? 0.5f : 0, tone = (b?.Id * 37 % 100 ?? 50) / 100f; int o = v.Count; var e = c.St.E; float mid = (c.St.S[c.Col] + c.St.S[c.Col + 1]) * 0.5f; var dir = e.C.Dir(mid); var outw = e.C.Right(mid) * c.St.Side; var at = e.C.At(mid) + outw * e.T.Half;
            // Fan from the middle, two rings, so the surface follows the ground.
            void V(Vector2 q) { float h = _c.Hf.Sample(q.X, q.Y) + 0.05f; var w = q - at; v.Add(new Vector3(q.X, h, q.Y)); uv.Add(new Vector2(w.Dot(dir) + c.Col * W.Cell, w.Dot(outw) - first * W.Cell)); col.Add(new Color(kind, tone, 0, 1)); }
            int n = c.P.Length; bool cw = Poly.SignedArea(c.P) > 0;
            void T(int a, int b2, int d) { idx.Add(o + a); if (cw) { idx.Add(o + b2); idx.Add(o + d); } else { idx.Add(o + d); idx.Add(o + b2); } }
            // Level ground needs no points in between: a fan over the corners stays within two centimetres of it.
            float Up(Vector2 q) => _c.Hf.Sample(q.X, q.Y); float hc = Up(c.C); bool flat = true; for (int i = 0; i < n && flat; i++) { var a = c.P[i]; var b2 = c.P[(i + 1) % n]; float ha = Up(a); flat = MathF.Abs(Up(a.Lerp(b2, 0.5f)) - (ha + Up(b2)) / 2) < 0.02f && MathF.Abs(Up(c.C.Lerp(a, 0.5f)) - (hc + ha) / 2) < 0.02f; }
            V(c.C); if (flat) { for (int i = 0; i < n; i++) V(c.P[i]); for (int i = 0; i < n; i++) T(0, 1 + i, 1 + (i + 1) % n); }
            else
            {
                for (int i = 0; i < n; i++) { V(c.C.Lerp(c.P[i], 0.5f)); V(c.P[i]); V(c.P[i].Lerp(c.P[(i + 1) % n], 0.5f)); }
                for (int i = 0; i < n; i++) { int h = 1 + i * 3, p = h + 1, q = h + 2, h2 = 1 + (i + 1) % n * 3, p2 = h2 + 1; T(0, h, h2); T(h, p, q); T(h, q, h2); T(h2, q, p2); }
            }
            if (park && c.Row == first && c.Fullness > 0.9f) for (int k = 0; k < 3; k++) { var q = at + dir * (k * 2.6f - 2.6f) + outw * (first * W.Cell + 2.9f); if (Poly.Contains(c.P, q)) spots.Add((new Vector3(q.X, _c.Hf.Sample(q.X, q.Y) + 0.06f, q.Y), new Vector3(outw.X, 0, outw.Y))); }
        }
        foreach (var b in _c.BuildingsIn(area)) if (area.HasPoint(b.Center) && b.Edge != null) { Apron(b, v, uv, col, idx); long t1 = System.Diagnostics.Stopwatch.GetTimestamp(); Crossing(b, ways); CrossMs += System.Diagnostics.Stopwatch.GetElapsedTime(t1).TotalMilliseconds; } Enclosed(area, v, uv, col, idx);
        if (ways.I.Count > 0) { var at = new Vector3(area.Position.X, 0, area.Position.Y); for (int i = 0; i < ways.P.Count; i++) ways.P[i] -= at; var way = new MeshInstance3D { Mesh = ways.ToMesh(_paved), Position = at, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = 1000 * Math.Max(1, Gfx.Reach) }; AddChild(way); _cross[tile] = way; }
        if (spots.Count > 0) _spots[tile] = spots; if (idx.Count == 0) return; for (int i = 0; i < uv.Count; i++) if (uv[i].X > 1500 || uv[i].Y > 1500) uv[i] -= area.Position; /* small numbers: the packed format keeps only so many digits */ using var arr = new Godot.Collections.Array(); arr.Resize((int)Mesh.ArrayType.Max); arr[(int)Mesh.ArrayType.Vertex] = v.ToArray(); arr[(int)Mesh.ArrayType.TexUV] = uv.ToArray(); arr[(int)Mesh.ArrayType.Color] = col.ToArray(); var nrm = new Vector3[v.Count]; for (int i = 0; i < nrm.Length; i++) nrm[i] = _c.Hf.Normal(v[i].X, v[i].Z); arr[(int)Mesh.ArrayType.Normal] = nrm; arr[(int)Mesh.ArrayType.Index] = idx.ToArray();
        var mesh = new ArrayMesh(); mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arr, null, null, Mesh.ArrayFormat.FlagCompressAttributes); mesh.SurfaceSetMaterial(0, _mat); var inst = new MeshInstance3D { Mesh = mesh, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = 1500 * Math.Max(1, Gfx.Reach) }; AddChild(inst); _tiles[tile] = inst;
    }
}

public sealed partial class City
{
    /// <summary>Plants a garden behind a finished building: a hedge along the back, a few trees and shrubs. Done once per lot.</summary>
    public void PlantYard(Building b)
    {
        if (b.Edge == null || b.Civic != null || b.Dev == Dev.IR) return; var rng = new Random(b.Id * 131 + 7); bool home = b.IsHome && b.Look is not (Look.ApartmentSlab or Look.ApartmentMid or Look.ApartmentTower);
        foreach (var c in Zones.CellsIn(b.Box.Grow(44)))
        {
            if (c.B != null || c.Row == 0 || c.Zone is Zone.None or Zone.Civic) continue; Building own = null; for (int r = c.Row - 1; r >= 0 && own == null; r--) own = c.St.At(c.Col, r)?.B; if (own != b) continue; bool last = c.St.At(c.Col, c.Row + 1) == null; int n = home ? rng.Next(3) : rng.Next(4) == 0 ? 1 : 0;
            for (int i = 0; i < n; i++) { var p = c.C + new Vector2((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f) * 5; bool bush = rng.Next(3) == 0; if (Poly.Contains(c.P, p)) Trees.Add(Local(new TreeInst { X = p.X, Z = p.Y, Kind = (byte)(bush ? 4 : rng.Next(2)), Height = bush ? 1.2f + (float)rng.NextDouble() : 4.5f + (float)rng.NextDouble() * 5, Rot = (float)rng.NextDouble() * 6.28f })); }
            if (!last) continue; var outw = c.St.E.C.Right(c.St.S[c.Col]) * c.St.Side; var dir = c.St.E.C.Dir(c.St.S[c.Col]); var back = c.C + outw * 3.2f; for (float x = -3.6f; x <= 3.6f; x += 1.45f) { var p = back + dir * x; if (Poly.Contains(c.P, p, 0.2f)) Trees.Add(new TreeInst { X = p.X, Z = p.Y, Kind = 4, Height = 1.5f + (float)rng.NextDouble() * 0.5f, Rot = x }); }
        }
    }
}