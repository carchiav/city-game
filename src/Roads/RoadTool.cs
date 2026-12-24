using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

public enum RoadMode { Straight, Curve, Grid, Roundabout, Upgrade }

/// <summary>
/// The road tool: click to start, move to see the finished road live, click to build and carry on from the end.
/// Snaps to roads, junctions, 45 degree angles, the 8 m grid and the guide lines of nearby roads.
/// </summary>
public sealed class RoadTool : ITool
{
    readonly City _c; readonly RoadView _view; readonly Node3D _root; readonly Action<string, int> _toast;
    public RoadKind Kind = RoadKind.Road; public RoadMode Mode = RoadMode.Straight;
    public bool SnapRoads = true, SnapAngle = true, SnapGrid = true, SnapGuides = true;
    public float Elevation; public int BlockCols = 14, BlockRows = 14; // grid mode block size in cells, road to road
    public float RingRadius = 24f; public int Variant;
    public event Action Changed;

    struct Anchor { public Vector2 P; public RoadNode Node; public RoadEdge Edge; public float S; public Vector2? Dir, Axis; public float Elev; }
    Anchor? _start; Anchor _hover; RoadPlan _plan; readonly List<RoadPlan> _many = new(); RoadEdge _up; string _ringError; bool _dragging;
    readonly List<(Vector2 a, Vector2 b)> _guides = new(); readonly List<MeshInstance3D> _ghosts = new();
    float _mouseY; Vector2 _raw; string _key = "";

    public RoadTool(City c, RoadView v, Node3D root, Action<string, int> toast) { _c = c; _view = v; _root = root; _toast = toast; }
    RoadType T => RoadType.Of(Kind);

    public string Hint => Mode switch
    {
        RoadMode.Grid => _start == null ? "Click a corner of the new grid" : "Click the opposite corner.  [ ] change block size",
        RoadMode.Roundabout => "Click a junction or open ground.  [ ] change size",
        RoadMode.Upgrade => "Click or drag over roads to change them.  Click a one-way road again to flip it",
        RoadMode.Curve => _start == null ? "Click where the curve starts" : "Click where it ends.  Tab changes the bend",
        _ => _start == null ? "Click to start a road" : "Click to build.  Right-click to stop"
    } + (Mode is RoadMode.Straight or RoadMode.Curve ? "     PgUp / PgDn  height" : "");

    public void Enter() { Reset(); }
    public void Exit() { Reset(); }
    void Reset() { _start = null; _plan = null; _many.Clear(); _up = null; _dragging = false; ClearGhosts(); _guides.Clear(); _key = ""; Changed?.Invoke(); }
    public bool Cancel() { if (_start != null) { Reset(); return true; } if (Elevation != 0) { Elevation = 0; Changed?.Invoke(); return true; } return false; }

    // ------------------------------------------------------------ input

    public bool Key(Key k)
    {
        switch (k)
        {
            case Godot.Key.Pageup: Elevation = Math.Min(36, Elevation + 3); break;
            case Godot.Key.Pagedown: Elevation = Math.Max(0, Elevation - 3); break;
            case Godot.Key.Tab: Variant++; break;
            case Godot.Key.Bracketleft: Resize(-1); break;
            case Godot.Key.Bracketright: Resize(1); break;
            default: return false;
        }
        _key = ""; Changed?.Invoke(); return true;
    }
    public void Resize(int d)
    {
        if (Mode == RoadMode.Grid) { BlockCols = Math.Clamp(BlockCols + d, 5, 30); BlockRows = BlockCols; } else if (Mode == RoadMode.Roundabout) RingRadius = Math.Clamp(RingRadius + d * 4, 20, 56);
        _key = "";
    }

    public void Hover(Vector2 p, bool overUi)
    {
        _raw = p; if (overUi) return;
        _hover = Mode == RoadMode.Upgrade ? new Anchor { P = p } : Snap(p);
        // Only plan again when something that matters has moved.
        string key = $"{_hover.P.X:0.00},{_hover.P.Y:0.00},{Kind},{Mode},{Elevation},{Variant},{BlockCols},{RingRadius},{_start?.P},{_c.Net.Version},{(int)(_c.Money / 100)}";
        if (key == _key && Mode != RoadMode.Upgrade) return; _key = key;
        Replan();
        if (Mode == RoadMode.Upgrade && _dragging) ApplyUpgrade(false);
    }

    void Replan()
    {
        _plan = null; _many.Clear(); _up = null; _ringError = null;
        switch (Mode)
        {
            case RoadMode.Upgrade: _up = _c.Net.Nearest(_raw, 18, out _); break;
            case RoadMode.Roundabout: _ringError = _c.TestRoundabout(_hover.P, RingRadius, out _); break;
            case RoadMode.Grid when _start != null: PlanGrid(); break;
            case RoadMode.Straight or RoadMode.Curve when _start != null:
                var pcs = Path(); if (pcs == null) break;
                _plan = _c.Planner.Plan(pcs, T, _start.Value.Elev, _hover.Node != null || _hover.Edge != null ? 0 : Elevation);
                if (_plan.Ok && _c.Purse < _plan.Cost) _plan.Error = "Not enough money";
                break;
        }
        DrawGhosts();
    }

    public void Click(Vector2 p, bool pressed)
    {
        if (Mode == RoadMode.Upgrade) { _dragging = pressed; if (pressed) { _touched.Clear(); ApplyUpgrade(true); } return; }
        if (!pressed) return;
        if (Mode == RoadMode.Roundabout)
        {
            if (_ringError != null) { _toast(_ringError, 2); return; }
            _c.BuildRoundabout(_hover.P, RingRadius); _key = ""; Sfx.Play("road"); return;
        }
        if (_start == null) { var a = _hover; a.Elev = a.Node != null || a.Edge != null ? 0 : Elevation; _start = a; _key = ""; Sfx.Play("click"); Changed?.Invoke(); return; }
        if (Mode == RoadMode.Grid)
        {
            if (_many.Count == 0) return; double cost = _many.Sum(m => m.Cost);
            if (_c.Purse < cost) { _toast("Not enough money", 2); return; }
            _c.BeginGroup(); int built = 0;
            foreach (var m in _many.ToArray()) { var q = _c.Planner.Plan(m.Pieces, T, 0, 0); if (q.Ok && _c.BuildRoad(q) != null) built++; }
            _c.EndGroup(); Sfx.Play("road"); Reset(); if (built == 0) _toast("Nothing could be built there", 2); return;
        }
        if (_plan == null) return;
        if (!_plan.Ok) { _toast(_plan.Error, 2); Sfx.Play("deny"); return; }
        var end = _plan.Pieces[^1]; var endP = end.B; var endD = end.Dir(end.Length); float elev = _hover.Node != null || _hover.Edge != null ? 0 : Elevation; bool joined = _plan.Cross.Any(x => !x.Over && x.S > _plan.Length - 2);
        if (_c.BuildRoad(_plan) == null) { _toast("Not enough money", 2); return; }
        Sfx.Play("road");
        // Carry on from the end unless the road just joined another one.
        if (joined) _start = null; else { var n = _c.Net.NearestNode(endP, 2f); _start = new Anchor { P = endP, Node = n, Dir = endD, Elev = elev }; }
        _plan = null; _key = ""; ClearGhosts(); Changed?.Invoke();
    }

    readonly HashSet<int> _touched = new();
    void ApplyUpgrade(bool first)
    {
        var e = _up; if (e == null || _touched.Contains(e.Id)) return;
        bool flip = first && e.T.Kind == Kind && e.T.OneWay; if (e.T.Kind == Kind && !flip) return;
        var mid = e.C.At(e.Length / 2);
        if (!_c.UpgradeRoad(e, T, flip, out var why)) { if (first) { _toast(why, 2); Sfx.Play("deny"); } return; }
        var now = _c.Net.Nearest(mid, 2, out _); if (now != null) _touched.Add(now.Id); Sfx.Play("road"); _key = "";
    }

    // ------------------------------------------------------------ path shapes

    Vector2? StartDir(Vector2 toward)
    {
        var s = _start.Value;
        if (s.Dir is { } d0) return d0;
        if (s.Node is { Edges.Count: 1 } n) { var l = n.AnyLegs[0]; return -l.Dir(0); }
        if (s.Edge != null || s.Node != null)
        {
            // Leave an existing road square to it, or along it when building ramps.
            var e = s.Edge ?? s.Node.Edges.OrderBy(x => x.Id).First(); float es = s.Edge != null ? s.S : e.A == s.Node ? 0 : e.Length;
            var t = e.C.Dir(es); var r = Curve2.RightOf(t); var v = toward - s.P;
            if (Kind == RoadKind.Ramp || (T.Fast && e.T.Fast)) return e.T.OneWay ? t : t * MathF.Sign(t.Dot(v) + 1e-4f);
            return r * (r.Dot(v) >= 0 ? 1 : -1);
        }
        return null;
    }

    List<Curve2> Path()
    {
        var a = _start.Value.P; var b = _hover.P; if (a.DistanceTo(b) < 1f) return null;
        if (Mode == RoadMode.Straight) return new() { Curve2.Line(a, b) };
        var d = StartDir(b) ?? PathMaker.Snap45(MathF.Abs((b - a).X) >= MathF.Abs((b - a).Y) ? new Vector2((b - a).X, 0) : new Vector2(0, (b - a).Y));
        var v = b - a; var right = Curve2.RightOf(d); float x = v.Dot(d), y = v.Dot(right), side = y >= 0 ? 1 : -1; y = MathF.Abs(y);
        if (y < 0.6f && x > 0) return new() { Curve2.Line(a, a + d * x) };
        var options = new List<List<Curve2>>();
        void Try(float turn) { var p = PathMaker.Bend(a, d, b, turn * side); if (p != null && p.All(q => !q.IsArc || q.R >= T.Half + 4)) options.Add(p); }
        float ang = MathF.Atan2(y, x) * 180 / MathF.PI;
        // Arrive square at an existing road when one of the bends allows it.
        if (_hover.Edge != null)
        {
            var nrm = _hover.Edge.C.Right(_hover.S);
            foreach (float t in new[] { 90f, 45f, 135f }) { float r = t * side * MathF.PI / 180; var ed = d * MathF.Cos(r) + right * MathF.Sin(r); if (MathF.Abs(ed.Dot(nrm)) > 0.98f) Try(t); }
        }
        if (ang < 40) { Try(45); Try(90); } else { Try(90); Try(45); }
        Try(135);
        if (y >= 2 * (T.Half + 4))
        {
            // Hairpin: two quarter turns.
            var one = Curve2.ArcFrom(a + d * Math.Max(x, 0), d, y / 2, side * MathF.PI / 2); var two = Curve2.ArcFrom(one.B, one.Dir(one.Length), y / 2, side * MathF.PI / 2);
            var u = new List<Curve2>(); if (x > 0.3f) u.Add(Curve2.Line(a, one.A)); u.Add(one); u.Add(two); if (x < -0.3f) u.Add(Curve2.Line(two.B, b)); options.Add(u);
        }
        if (options.Count == 0) return new() { Curve2.Line(a, b) };
        return options[Math.Abs(Variant) % options.Count];
    }

    void PlanGrid()
    {
        var a = _start.Value.P; var b = _hover.P; float cw = BlockCols * 8, rw = BlockRows * 8;
        var ux = StartDir(b) is { } sd && _start.Value.Edge != null ? sd : new Vector2(1, 0); var uy = Curve2.RightOf(ux);
        var v = b - a; float w = v.Dot(ux), h = v.Dot(uy); int nx = (int)MathF.Round(MathF.Abs(w) / cw), ny = (int)MathF.Round(MathF.Abs(h) / rw);
        if (nx + ny == 0 || nx > 14 || ny > 14) return; ux *= MathF.Sign(w); uy *= MathF.Sign(h); float W2 = nx * cw, H = ny * rw;
        void Add(Vector2 p, Vector2 q)
        {
            if (p.DistanceTo(q) < 8) return;
            // Skip lines that already exist.
            var mid = (p + q) * 0.5f; var e = _c.Net.Nearest(mid, 3, out float es); if (e != null && MathF.Abs(e.C.Dir(es).Dot((q - p).Normalized())) > 0.95f) return;
            _many.Add(_c.Planner.Plan(new() { Curve2.Line(p, q) }, T, 0, 0));
        }
        bool round = _c.Planner.RoundCorners; _c.Planner.RoundCorners = false;
        for (int i = 0; i <= nx; i++) Add(a + ux * (i * cw), a + ux * (i * cw) + uy * H);
        for (int j = 0; j <= ny; j++) Add(a + uy * (j * rw), a + uy * (j * rw) + ux * W2);
        _c.Planner.RoundCorners = round;
    }

    // ------------------------------------------------------------ snapping

    Anchor Snap(Vector2 p)
    {
        _guides.Clear();
        float reach = Mathf.Clamp(Overlay.MetresPerPixel * 16f, 5f, 26f);
        var net = _c.Net; Vector2? from = _start?.P;
        if (SnapRoads)
        {
            // The tip of a rounded corner: starting or ending a road there turns it back into a junction.
            foreach (var c in net.EdgesIn(new Rect2(p - Vector2.One * 40, Vector2.One * 80))) if (RoadPlanner.Tip(c) is { } tip && tip != _start?.P && tip.DistanceTo(p) < Math.Min(reach + 5, 13) && !T.IsPath && !T.Fast) return new Anchor { P = tip, Axis = c.C.Dir(0) };
            var n = net.NearestNode(p, reach + 4, x => _start?.Node != x); if (n != null) return new Anchor { P = n.P, Node = n };
            var e = net.Nearest(p, reach + 7, out float s);
            if (e != null)
            {
                float best = MathF.Round(s / 8f) * 8f;
                if (from is { } f && Mode == RoadMode.Straight)
                {
                    // Prefer the point where a 45 degree line from the start meets the road.
                    float bd = reach + 6; var hits = new List<(float, float)>();
                    foreach (var d in Rays()) { hits.Clear(); Curve2.Intersect(Curve2.Line(f, f + d * 3000), e.C, hits); foreach (var (_, sb) in hits) if (MathF.Abs(sb - s) < bd) { bd = MathF.Abs(sb - s); best = sb; } }
                }
                best = Math.Clamp(best, 0, e.Length); if (best < 9) best = 0; else if (best > e.Length - 9) best = e.Length;
                var node = best == 0 ? e.A : best == e.Length ? e.B : null;
                return new Anchor { P = e.C.At(best), Edge = node == null ? e : null, Node = node, S = best };
            }
        }
        var q = p;
        if (from is { } a && SnapAngle && Mode == RoadMode.Straight)
        {
            Vector2 dir = default; float bd = 1e9f; foreach (var d in Rays()) { float t = (p - a).Dot(d); if (t <= 0) continue; float off = (p - a - d * t).Length(); if (off < bd) { bd = off; dir = d; } }
            float len = Math.Max(0, (p - a).Dot(dir));
            // Whole cells along the road; on true diagonals step from grid corner to grid corner.
            bool axis = MathF.Abs(dir.X) < 0.001f || MathF.Abs(dir.Y) < 0.001f, diag = MathF.Abs(MathF.Abs(dir.X) - MathF.Abs(dir.Y)) < 0.001f;
            float step = SnapGrid ? (diag && !axis ? 8f * MathF.Sqrt(2) : 8f) : 0.5f;
            len = MathF.Max(step, MathF.Round(len / step) * step); q = a + dir * len;
            if (SnapGuides) q = Guide(q, a, dir, reach);
        }
        else
        {
            if (SnapGrid) q = new Vector2(MathF.Round(p.X / 8) * 8, MathF.Round(p.Y / 8) * 8);
            if (SnapGuides) q = Guide(q, null, default, reach);
        }
        q = new Vector2(Math.Clamp(q.X, 0, W.Size), Math.Clamp(q.Y, 0, W.Size));
        return new Anchor { P = q };
    }

    IEnumerable<Vector2> Rays()
    {
        var s = _start.Value; float b = 0;
        if (s.Dir is { } d) b = MathF.Atan2(d.Y, d.X); else if (s.Axis is { } ax) b = MathF.Atan2(ax.Y, ax.X); else if (s.Edge != null) { var t = s.Edge.C.Dir(s.S); b = MathF.Atan2(t.Y, t.X); } else if (s.Node?.AnyLegs.Length > 0) { var t = s.Node.AnyLegs[0].Dir(0); b = MathF.Atan2(t.Y, t.X); }
        for (int i = 0; i < 8; i++) { var u = Curve2.Unit(b + i * MathF.PI / 4); yield return new Vector2(MathF.Abs(u.X) < 1e-4f ? 0 : u.X, MathF.Abs(u.Y) < 1e-4f ? 0 : u.Y); }
    }

    /// <summary>Lines up with nearby junctions and road ends, showing a guide line when it does.</summary>
    Vector2 Guide(Vector2 q, Vector2? from, Vector2 dir, float reach)
    {
        float tol = Math.Min(reach * 0.6f, 9f); Vector2 best = q; float bd = tol; (Vector2, Vector2)? line = null;
        foreach (var n in _c.Net.Nodes.Values)
        {
            float far = n.P.DistanceTo(q); if (far < 12 || far > 420 || n.Edges.Count == 0) continue;
            foreach (var l in n.AnyLegs)
            {
                foreach (var g in new[] { l.Dir(0), l.Right(0) })
                {
                    float t = (q - n.P).Dot(g); var on = n.P + g * t; float off = on.DistanceTo(q); if (off >= bd) continue;
                    if (from is { } a)
                    {
                        // Keep to the ray being drawn: move along it to where it meets the guide.
                        float den = dir.X * g.Y - dir.Y * g.X; if (MathF.Abs(den) < 0.3f) continue; var w = n.P - a; float k = (w.X * g.Y - w.Y * g.X) / den; if (k < 8) continue; on = a + dir * k; if (on.DistanceTo(q) >= bd) continue; off = on.DistanceTo(q);
                    }
                    bd = off; best = on; line = (n.P, on);
                }
            }
        }
        if (line is { } ln) _guides.Add(ln);
        return best;
    }

    // ------------------------------------------------------------ preview

    void ClearGhosts() { foreach (var g in _ghosts) g.QueueFree(); _ghosts.Clear(); }

    void DrawGhosts()
    {
        ClearGhosts(); var ok = new Color(0.30f, 0.68f, 1f, 0.72f); var bad = new Color(1f, 0.25f, 0.18f, 0.72f);
        if (_plan != null) Ghost(_plan, _plan.Ok ? ok : bad);
        foreach (var m in _many) Ghost(m, m.Ok ? ok : bad);
        if (Mode == RoadMode.Roundabout)
        {
            var pl = new RoadPlan { Type = RoadType.Of(RoadKind.OneWay) }; var c = _hover.P; for (int i = 0; i < 4; i++) pl.Pieces.Add(Curve2.Arc(c, RingRadius, -i * MathF.PI / 2, -MathF.PI / 2));
            pl.Length = pl.Pieces.Sum(x => x.Length); float y = Math.Max(_c.Hf.Sample(c.X, c.Y), 0) + (_hover.Node != null ? _hover.Node.Y - _c.Hf.Sample(c.X, c.Y) : 0.3f); pl.Y = new[] { y, y }; pl.Bridge = new bool[2]; Ghost(pl, _ringError == null ? ok : bad);
        }
        if (Mode == RoadMode.Upgrade && _up != null)
        {
            var pl = new RoadPlan { Type = T, Length = _up.Length, Y = _up.Y, Bridge = _up.Bridge }; pl.Pieces.Add(_up.C); Ghost(pl, _up.T.Kind == Kind && !T.OneWay ? new Color(0.7f, 0.7f, 0.7f, 0.5f) : ok);
        }
    }

    void Ghost(RoadPlan p, Color col)
    {
        if (p.Y == null) return; var buf = new RoadBuf(); float acc = 0;
        foreach (var c in p.Pieces) { float a = acc; RoadMesher.Sweep(buf, c, p.Type, 0, c.Length, s => p.HeightAt(a + s) + 0.22f, s => p.BridgeAt(a + s), 0, 0, 0); acc += c.Length; }
        if (buf.Count == 0) return; var o = new Vector3(p.Pieces[0].A.X, 0, p.Pieces[0].A.Y); for (int i = 0; i < buf.P.Count; i++) buf.P[i] -= o;
        var mat = (ShaderMaterial)_view.GhostMat.Duplicate(); mat.SetShaderParameter("ghost_color", col); mat.RenderPriority = 5;
        var mi = new MeshInstance3D { Mesh = buf.ToMesh(mat), Position = o, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; _root.AddChild(mi); _ghosts.Add(mi);
    }

    float Y(Vector2 p) => Math.Max(_c.Hf.Sample(p.X, p.Y), 0) + 0.4f;
    Vector3 V(Vector2 p) => new(p.X, Y(p), p.Y);

    public void DrawOverlay(Overlay o)
    {
        var blue = new Color(0.45f, 0.80f, 1f); var red = new Color(1f, 0.42f, 0.34f); var white = new Color(1, 1, 1, 0.9f);
        foreach (var (a, b) in _guides) o.Line3(V(a), V(b), new Color(1f, 0.86f, 0.35f, 0.75f), 1.5f, true);
        if (Mode != RoadMode.Upgrade) o.Ring(V(_hover.P), _hover.Node != null ? 5.5f : _hover.Edge != null ? 4.5f : 3f, _hover.Node != null || _hover.Edge != null ? new Color(1f, 0.86f, 0.35f) : blue, 2.2f);
        if (_plan != null)
        {
            var col = _plan.Ok ? blue : red; DrawPlan(o, _plan, col);
            var at = _plan.At(_plan.Length, out var ed); string txt = $"{_plan.Length:0} m    {City.Usd(_plan.Cost)}";
            if (_plan.MaxGrade > 0.02f) txt += $"    {_plan.MaxGrade * 100:0.0}%"; if (Elevation > 0) txt += $"    +{Elevation:0} m"; if (_plan.Bridge.Any(b => b)) txt += "    bridge"; if (_plan.Demolished > 0) txt += $"    clears {_plan.Demolished}";
            o.Label(new Vector3(at.X, _plan.HeightAt(_plan.Length) + 2, at.Y), _plan.Ok ? txt : _plan.Error, _plan.Ok ? white : red, new Vector2(18, -30));
            // Curve radius and turn.
            foreach (var c in _plan.Pieces) if (c.IsArc && MathF.Abs(c.Sweep) > 0.1f) { var m = c.At(c.Length / 2); float sg = MathF.Sign(c.Sweep); var ip = m + c.Right(c.Length / 2) * sg * Math.Min(c.R * 0.45f, 22); o.Label(V(ip), $"{MathF.Abs(c.Sweep) * 180 / MathF.PI:0}°  R {c.R:0} m", new Color(1, 1, 1, 0.8f), Vector2.Zero, 13); }
            Angles(o, white);
        }
        else if (_start != null && Mode != RoadMode.Grid) o.Ring(V(_start.Value.P), 4, blue, 2);
        if (_many.Count > 0) { double cost = _many.Where(m => m.Ok).Sum(m => m.Cost); foreach (var m in _many) DrawPlan(o, m, m.Ok ? blue : red, false); o.Label(V(_hover.P), $"{_many.Count} roads    {City.Usd(cost)}    blocks {BlockCols * 8} m", white, new Vector2(18, -30)); }
        if (Mode == RoadMode.Roundabout) o.Label(V(_hover.P), _ringError ?? $"{RingRadius * 2:0} m across    {City.Usd(City.RingCost(RingRadius))}", _ringError == null ? white : red, new Vector2(18, -30));
        if (Mode == RoadMode.Upgrade && _up != null) { var m = _up.C.At(_up.Length / 2); string s = _up.T.Kind == Kind ? T.OneWay ? $"{_up.Name}: click to flip direction" : $"{_up.Name} is already a {T.Name.ToLower()}" : $"{_up.Name}: {_up.T.Name} to {T.Name}    {City.Usd(City.UpgradeCost(_up, T))}"; o.Label(new Vector3(m.X, _up.HeightAt(_up.Length / 2) + 2, m.Y), s, white, new Vector2(18, -30)); }
    }

    /// <summary>Centre line, whole-cell ticks and the plots the road will open up.</summary>
    void DrawPlan(Overlay o, RoadPlan p, Color col, bool plots = true)
    {
        float acc = 0; var line = new List<Vector3>(); var faint = new Color(col.R, col.G, col.B, 0.20f);
        foreach (var c in p.Pieces)
        {
            int n = Math.Max(1, (int)(c.Length / (c.IsArc ? 3f : 12f)));
            for (int i = 0; i <= n; i++) { float s = c.Length * i / n; var q = c.At(s); line.Add(new Vector3(q.X, p.HeightAt(acc + s) + 0.6f, q.Y)); }
            if (plots && p.Type.Zonable && Overlay.MetresPerPixel < 1.1f)
                for (int side = -1; side <= 1; side += 2)
                {
                    float inner = c.IsArc ? side * MathF.Sign(c.Sweep) : 0, ro = c.R - inner * p.Type.Half, deep = inner > 0 ? Math.Min(48, MathF.Floor(ro * 0.55f / 8) * 8) : 48; if (deep < 8) continue; int cnt = Math.Max(1, (int)MathF.Round(c.Length * (c.IsArc ? ro / c.R : 1) / 8)); if (cnt > 90) continue;
                    for (int i = 0; i <= cnt; i++) { float s = c.Length * i / cnt; if (p.BridgeAt(acc + s)) continue; o.Line3(V(c.Offset(s, side * p.Type.Half)), V(c.Offset(s, side * (p.Type.Half + deep))), faint, 1); }
                    for (float d = 0; d <= deep; d += 8) { var row = new List<Vector3>(); int k = c.IsArc ? Math.Max(4, cnt) : Math.Max(2, cnt / 3); for (int i = 0; i <= k; i++) row.Add(V(c.Offset(c.Length * i / k, side * (p.Type.Half + d)))); o.Poly3(row, faint, 1); }
                }
            acc += c.Length;
        }
        o.Poly3(line, col, 2.2f);
    }

    /// <summary>Shows the angle to the road being continued or left.</summary>
    void Angles(Overlay o, Color col)
    {
        var s = _start.Value; Vector2? r = null; if (s.Node is { Edges.Count: > 0 } n) r = n.AnyLegs[0].Dir(0); else if (s.Edge != null) r = s.Edge.C.Dir(s.S); if (r is not { } d || _plan.Trims.Count > 0) return;
        var e = _plan.Pieces[0].Dir(0); float a0 = MathF.Atan2(d.Y, d.X), a1 = MathF.Atan2(e.Y, e.X), sw = Mathf.Wrap(a1 - a0, -MathF.PI, MathF.PI); if (MathF.Abs(sw) < 0.02f || MathF.Abs(sw) > 3.12f) return;
        var pts = new List<Vector3>(); for (int i = 0; i <= 16; i++) pts.Add(V(s.P + Curve2.Unit(a0 + sw * i / 16f) * 16)); o.Poly3(pts, col, 1.5f);
        o.Label(V(s.P + Curve2.Unit(a0 + sw / 2) * 24), $"{MathF.Abs(sw) * 180 / MathF.PI:0}°", col, Vector2.Zero, 13);
    }
}
