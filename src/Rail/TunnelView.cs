using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// The subway below the streets: tunnels, platforms, the ways down and the trains, drawn through the ground. Hidden, and free of cost, until
/// the game shows it: see Game.Below. Nothing here is part of the normal picture.
/// </summary>
public partial class TunnelView : Node3D
{
    City _c; MeshInstance3D _inner, _solid, _outer; InstanceBatch _head, _mid; static ShaderMaterial _in, _out, _core, _cars; (int, int, int) _made = (-1, 0, 0); double _look; Life _life;

    /// <summary>One place along a tunnel: rail height, direction, whether a platform lies here, metres along.</summary>
    readonly record struct Spot(Vector3 P, Vector2 D, bool Wide, float S);

    // Half outlines from the floor to the crown, seen along the track with the rails at height 0.
    static readonly Vector2[] Tube = { new(3.7f, -0.55f), new(3.95f, 1.4f), new(3.55f, 3.2f), new(2.3f, 4.5f), new(0, 5.05f) }, Hall = { new(6.7f, -0.55f), new(6.8f, 2.2f), new(6.3f, 4.2f), new(4.2f, 5.4f), new(0, 5.8f) };
    const float Inner = Life.PlatEdge, Outer = Life.PlatWall, Floor = Life.PlatHeight; // platforms: edge at the track, edge at the wall, height above the rails

    sealed class Buf
    {
        readonly List<Vector3> _p = new(), _n = new(); readonly List<Vector2> _u = new(); readonly List<Color> _k = new(); readonly List<int> _i = new();
        public int V(Vector3 p, Vector3 n, Color c, float s = 0) { _p.Add(p); _n.Add(n); _u.Add(new Vector2(0, s)); _k.Add(c); return _p.Count - 1; }
        /// <summary>Four corners in order round the face; it is turned so that it faces the way its normals point.</summary>
        public void Face(int a, int b, int c, int d) { var n = (_p[b] - _p[a]).Cross(_p[d] - _p[a]); if (n.LengthSquared() < 1e-8f) n = (_p[c] - _p[b]).Cross(_p[d] - _p[b]); if (n.Dot(_n[a] + _n[b] + _n[c] + _n[d]) > 0) (b, d) = (d, b); _i.Add(a); _i.Add(b); _i.Add(c); _i.Add(a); _i.Add(c); _i.Add(d); }
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, Color k) => Face(V(a, n, k), V(b, n, k), V(c, n, k), V(d, n, k));
        public ArrayMesh Mesh() { if (_i.Count == 0) return null; using var a = new Godot.Collections.Array(); a.Resize((int)Godot.Mesh.ArrayType.Max); a[(int)Godot.Mesh.ArrayType.Vertex] = _p.ToArray(); a[(int)Godot.Mesh.ArrayType.Normal] = _n.ToArray(); a[(int)Godot.Mesh.ArrayType.TexUV] = _u.ToArray(); a[(int)Godot.Mesh.ArrayType.Color] = _k.ToArray(); a[(int)Godot.Mesh.ArrayType.Index] = _i.ToArray(); var m = new ArrayMesh(); m.AddSurfaceFromArrays(Godot.Mesh.PrimitiveType.Triangles, a); return m; }
    }

    static void Materials()
    {
        if (_in != null) return; var shell = GD.Load<Shader>("res://shaders/subway_shell.gdshader"); var solid = GD.Load<Shader>("res://shaders/subway_solid.gdshader");
        _in = new ShaderMaterial { Shader = new Shader { Code = shell.Code.Replace("cull_back", "cull_front") }, RenderPriority = 20 }; _in.SetShaderParameter("inside", true); _core = new ShaderMaterial { Shader = solid, RenderPriority = 21 }; _cars = new ShaderMaterial { Shader = solid, RenderPriority = 21 }; _cars.SetShaderParameter("car", true); _out = new ShaderMaterial { Shader = shell, RenderPriority = 22 };
    }

    public void Init(City c, Life life)
    {
        _c = c; _life = life; Name = "Subway"; Visible = false; Materials(); MeshInstance3D Part(Material m) { var x = new MeshInstance3D { MaterialOverride = m, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; AddChild(x); return x; }
        _inner = Part(_in); _solid = Part(_core); _outer = Part(_out); const GeometryInstance3D.ShadowCastingSetting off = GeometryInstance3D.ShadowCastingSetting.Off;
        _head = new(this, "Heads", RailMesh.Build((int)RailKind.SubwayHead, 1), _cars, off, 12); _mid = new(this, "Cars", RailMesh.Build((int)RailKind.SubwayMid, 1), _cars, off, 12);
    }

    public override void _Process(double delta)
    { using var _lapse = City.Lapse("frame TunnelView");
        if (!Visible || _c == null) { _look = 0; return; } if ((_look -= delta) <= 0) { _look = 0.4; var now = (_c.RailVersion, _c.LinesDrawn, Paints()); if (now != _made) { _made = now; Rebuild(); } }
        _head.Begin(); _mid.Begin(); foreach (var x in _life.Below) { bool end = x.Kind == RailKind.SubwayTail; var z = x.Dir.Normalized(); if (end) z = -z; var r = Vector3.Up.Cross(z).Normalized(); var k = RailRenderer.LineColor(x.Paint).SrgbToLinear(); /* how far the doors are open, plus 1 for a car in the middle, below zero where the car faces backwards */ float open = (Math.Clamp(x.Doors, 0, 1) * 0.9f + 0.01f + (x.Kind == RailKind.SubwayMid ? 1 : 0)) * (end ? -1 : 1); (x.Kind == RailKind.SubwayMid ? _mid : _head).Add(r, z.Cross(r), z, x.Pos, k.R, k.G, k.B, open); } _head.End(); _mid.End();
    }
    /// <summary>Changes when a line gets another color or a station comes or goes.</summary>
    int Paints() { int h = 17; foreach (var l in _c.Lines) if (l.Kind == TransitKind.Subway) h = h * 31 + l.Paint + l.Way.Count * 8; foreach (var b in _c.Buildings.Values) if (b.Civic?.Stop == RoadKind.Subway) h += b.Id * 7919; return h; }

    // ------------------------------------------------------------ shapes

    static readonly Color Plain = new Color(0.60f, 0.68f, 0.78f).SrgbToLinear(), Bed = new Color(0.30f, 0.33f, 0.38f).SrgbToLinear(), Steel = new Color(0.86f, 0.90f, 0.94f).SrgbToLinear(), Stone = new Color(0.76f, 0.77f, 0.76f).SrgbToLinear(), Side = new Color(0.52f, 0.54f, 0.56f).SrgbToLinear(), Warn = new Color(0.95f, 0.78f, 0.28f).SrgbToLinear();
    static Vector3 At(in Spot s, float x, float y) { var r = Curve2.RightOf(s.D); return new(s.P.X + r.X * x, s.P.Y + y, s.P.Z + r.Y * x); }

    static void Shell(Buf b, List<Spot> path, Color c, bool capA, bool capB)
    {
        int n = Tube.Length * 2 - 1, prev = -1; Vector2 Pt(Vector2[] o, int i) => i < o.Length ? o[i] : new Vector2(-o[n - 1 - i].X, o[n - 1 - i].Y);
        for (int q = 0; q < path.Count; q++)
        {
            var s = path[q]; var o = s.Wide ? Hall : Tube; int first = -1; if (q == 0 && capA) Cap(s, o, -1); if (q == path.Count - 1 && capB) Cap(s, o, 1);
            for (int i = 0; i < n; i++) { var a = Pt(o, (i + n - 1) % n); var z = Pt(o, (i + 1) % n); var t = (z - a).Normalized(); var m = new Vector2(t.Y, -t.X); if (m.Dot(Pt(o, i) - new Vector2(0, 2.2f)) < 0) m = -m; var p = Pt(o, i); var r = Curve2.RightOf(s.D); int v = b.V(At(s, p.X, p.Y), new Vector3(r.X * m.X, m.Y, r.Y * m.X), c, s.S); if (i == 0) first = v; }
            if (prev >= 0) for (int i = 0; i < n; i++) { int j = (i + 1) % n; b.Face(prev + i, prev + j, first + j, first + i); } prev = first;
        }
        void Cap(Spot s, Vector2[] o, float way) { var d = new Vector3(s.D.X, 0, s.D.Y) * way; for (int i = 1; i < n - 2; i++) b.Quad(At(s, Pt(o, 0).X, Pt(o, 0).Y), At(s, Pt(o, i).X, Pt(o, i).Y), At(s, Pt(o, i + 1).X, Pt(o, i + 1).Y), At(s, Pt(o, i + 1).X, Pt(o, i + 1).Y), d, c); }
    }
    static void Tracks(Buf b, List<Spot> path)
    {
        for (int q = 1; q < path.Count; q++)
        {
            var s = path[q - 1]; var t = path[q]; if (t.S - s.S < 0.01f) continue; void Flat(float x0, float x1, float y, Color c) => b.Quad(At(s, x0, y), At(s, x1, y), At(t, x1, y), At(t, x0, y), Vector3.Up, c);
            foreach (int k in stackalloc[] { -1, 1 }) { float x = k * RailSizes.SubwayGap / 2; Flat(x - 1.3f, x + 1.3f, -0.18f, Bed); foreach (int w in stackalloc[] { -1, 1 }) Flat(x + w * 0.7175f - 0.09f, x + w * 0.7175f + 0.09f, -0.02f, Steel); }
        }
    }
    static void Platforms(Buf b, List<Spot> path, Color line)
    {
        for (int q = 1; q < path.Count; q++)
        {
            var s = path[q - 1]; var t = path[q]; if (!s.Wide || !t.Wide || t.S - s.S < 0.01f) continue; var r = Curve2.RightOf(s.D);
            foreach (int k in stackalloc[] { -1, 1 })
            {
                void Flat(float x0, float x1, float y, Color c) => b.Quad(At(s, k * x0, y), At(s, k * x1, y), At(t, k * x1, y), At(t, k * x0, y), Vector3.Up, c); Flat(Inner, Outer, Floor, Stone); Flat(Inner + 0.35f, Inner + 0.75f, Floor + 0.03f, Warn); Flat(Outer - 0.6f, Outer, Floor + 0.03f, line);
                var inward = new Vector3(-r.X * k, 0, -r.Y * k); b.Quad(At(s, k * Inner, -0.3f), At(t, k * Inner, -0.3f), At(t, k * Inner, Floor), At(s, k * Inner, Floor), inward, Side); if (q == 1 || !path[q - 2].Wide || path[q - 2].S > s.S - 0.01f) End(s, -1); if (q == path.Count - 1 || !path[q + 1].Wide || path[q + 1].S < t.S + 0.01f) End(t, 1);
                void End(Spot e, float way) => b.Quad(At(e, k * Inner, -0.3f), At(e, k * Outer, -0.3f), At(e, k * Outer, Floor), At(e, k * Inner, Floor), new Vector3(e.D.X, 0, e.D.Y) * way, Side);
            }
        }
    }
    /// <summary>A passage from the street to the platform: a clear square tube with a pale floor.</summary>
    static void Duct(Buf glass, Buf solid, Vector3 a, Vector3 z, Vector3 across, float half, Vector3 up, Color c)
    {
        across = across.Normalized() * half; Vector3[] p = { a - across, a + across, a + across + up, a - across + up }, q = { z - across, z + across, z + across + up, z - across + up }; float len = a.DistanceTo(z); var mid = (a + z + up) / 2;
        for (int i = 0; i < 4; i++) { int j = (i + 1) % 4; var n = (p[j] - p[i]).Cross(q[i] - p[i]).Normalized(); if (n.Dot((p[i] + q[j]) / 2 - mid) < 0) n = -n; glass.Face(glass.V(p[i], n, c), glass.V(p[j], n, c), glass.V(q[j], n, c, len), glass.V(q[i], n, c, len)); }
        if (MathF.Abs((z - a).Normalized().Y) > 0.95f) return; int steps = Math.Max(1, (int)(len / 0.62f)); for (int i = 0; i < steps; i++) { float u = (i + 0.12f) / steps, v = (i + 0.88f) / steps; var lift = Vector3.Up * 0.05f; var e = across * 0.84f; solid.Quad(a.Lerp(z, u) - e + lift, a.Lerp(z, u) + e + lift, a.Lerp(z, v) + e + lift, a.Lerp(z, v) - e + lift, Vector3.Up, Stone); }
    }

    // ------------------------------------------------------------ the whole network

    void Rebuild()
    {
        var shell = new Buf(); var solid = new Buf(); var paint = new Dictionary<RoadEdge, Color>(); foreach (var l in _c.Lines) if (l.Kind == TransitKind.Subway) foreach (var w in l.Way) paint.TryAdd(w.e, RailRenderer.LineColor(l.Paint).Lightened(0.12f).SrgbToLinear());
        var halls = new List<(Vector2 mid, RoadEdge e, float s, Building b)>(); foreach (var b in _c.Buildings.Values) if (b.Civic?.Stop == RoadKind.Subway && _c.Rail.Nearest(b.Center, 12, out float s, e => e.T.IsSubway) is { } t) halls.Add((t.C.At(s), t, s, b));
        foreach (var e in _c.Rail.Edges.Values)
        {
            if (!e.T.IsSubway) continue; var c = paint.GetValueOrDefault(e, Plain); var cuts = new List<float> { 0, e.Length }; int n = Math.Max(1, (int)MathF.Round(e.Length / (!e.C.IsLine ? 5 : 8))); for (int i = 1; i < n; i++) cuts.Add(e.Length * i / n); var near = halls.Where(h => h.mid.DistanceTo(e.C.At(e.C.Closest(h.mid, out _))) < City.Platform + 1).ToList();
            foreach (var h in near) foreach (int k in new[] { -1, 1 }) { float s = h.e == e ? h.s + k * City.Platform : e.C.Closest(h.mid + h.e.C.Dir(h.s) * k * City.Platform, out float off) is var q && off < 3 ? q : -1; if (s > 0.5f && s < e.Length - 0.5f) cuts.Add(s); }
            cuts.Sort(); bool Wide(float s) => near.Any(h => h.mid.DistanceTo(e.C.At(s)) < City.Platform); var path = new List<Spot>(); Spot Make(float s, bool wide) { var p = e.C.At(s); return new(new Vector3(p.X, e.HeightAt(s), p.Y), e.C.Dir(s), wide, s); }
            for (int i = 0; i + 1 < cuts.Count; i++) { if (cuts[i + 1] - cuts[i] < 0.05f) continue; bool w = Wide((cuts[i] + cuts[i + 1]) / 2); if (path.Count == 0 || path[^1].Wide != w) path.Add(Make(cuts[i], w)); path.Add(Make(cuts[i + 1], w)); }
            Shell(shell, path, c, e.A.Edges.Count == 1, e.B.Edges.Count == 1); Tracks(solid, path); Platforms(solid, path, c);
        }
        foreach (var (_, e, s, b) in halls)
        {
            // Stairs and passages from the street down to both platforms, and the lift. The places are those of Lot.SubwayStation.
            var c = paint.GetValueOrDefault(e, Plain); var f = new Vector3(b.Front.X, 0, b.Front.Y); var r = Vector3.Up.Cross(f); var o = new Vector3(b.Center.X, b.Y, b.Center.Y); Vector3 L(float x, float y, float z) => o + r * x + f * z + Vector3.Up * y;
            if (Life.WayOf(_c, b) is { } way) { var done = new HashSet<Vector3>(); foreach (var q in way.Down) for (int i = 1; i < q.Length; i++) { if (!done.Add(q[i])) continue; var go = q[i] - q[i - 1]; go.Y = 0; Duct(shell, solid, q[i - 1], q[i], Vector3.Up.Cross(go), i == 1 ? 1.7f : 1.3f, Vector3.Up * 2.7f, c); } }
            float sf = e.C.Closest(new Vector2(L(-3.1f, 0, -4.7f).X, L(-3.1f, 0, -4.7f).Z), out _); var lift = L(4.2f, 0, -4.7f); e.C.Closest(new Vector2(lift.X, lift.Z), out float d); if (d < 6.5f && d > 3) Duct(shell, solid, new Vector3(lift.X, e.HeightAt(sf) + Floor, lift.Z) - f * 1.1f, lift - f * 1.1f, r, 1.1f, f * 2.2f, c);
        }
        var m = shell.Mesh(); _inner.Mesh = m; _outer.Mesh = m; _solid.Mesh = solid.Mesh();
    }

    /// <summary>The tunnel that a plan would dig, in one color.</summary>
    public static Node3D Ghost(RoadPlan p, Color col)
    {
        Materials(); var shell = new Buf(); var solid = new Buf(); var c = new Color(col.R, col.G, col.B).SrgbToLinear(); var path = new List<Spot>(); float acc = 0;
        foreach (var q in p.Pieces) { int n = Math.Max(1, (int)MathF.Round(q.Length / (!q.IsLine ? 5 : 8))); for (int i = path.Count == 0 ? 0 : 1; i <= n; i++) { float s = q.Length * i / n; var at = q.At(s); path.Add(new(new Vector3(at.X, p.HeightAt(acc + s), at.Y), q.Dir(s), false, acc + s)); } acc += q.Length; }
        Shell(shell, path, c, true, true); Tracks(solid, path); var root = new Node3D(); var m = shell.Mesh(); foreach (var (mesh, mat) in new[] { (m, _in), (solid.Mesh(), _core), (m, _out) }) { if (mesh == null) continue; var x = (ShaderMaterial)mat.Duplicate(); x.RenderPriority += 4; root.AddChild(new MeshInstance3D { Mesh = mesh, MaterialOverride = x, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }); } return root;
    }
}