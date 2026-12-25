using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>
/// The buildings of the web map: one mesh per 512 m square with nothing but shape and use, made from the simple models that
/// BuildingFactory keeps. Each square has a second mesh of footprints for the view from above, a quarter as big. Baking a whole city
/// takes less time than the map needs to fade in, so the meshes are thrown away when it closes.
/// </summary>
public sealed partial class MapBuildings : Node3D
{
    static int N => W.Tiles * 8; const float Side = 512, Small = 2.2f; // parts thinner than about two metres are noise on a map
    City _c; readonly MeshInstance3D[] _at = new MeshInstance3D[N * N]; readonly ArrayMesh[] _tall = new ArrayMesh[N * N], _flat = new ArrayMesh[N * N]; readonly HashSet<int> _dirty = new(); readonly Dictionary<int, int> _drawn = new(); ShaderMaterial _still, _moving, _lit; MeshInstance3D _pick; Building _picked; float _rise = -1; double _wait; readonly ConcurrentQueue<(int q, int run, Out tall, Out flat)> _done = new(); int _run, _busy;

    public void Init(City c)
    {
        _c = c; ShaderMaterial M(string n) => new() { Shader = GD.Load<Shader>($"res://shaders/{n}.gdshader") }; _still = M("map_bld"); _moving = M("map_bld_moving"); _lit = M("map_bld_lit");
        _pick = new MeshInstance3D { MaterialOverride = _lit, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false }; AddChild(_pick); c.BuildingAdded += Mark; c.BuildingRemoved += Mark; c.BuildingChanged += Look_;
    }
    public override void _ExitTree() { if (_c == null) return; _c.BuildingAdded -= Mark; _c.BuildingRemoved -= Mark; _c.BuildingChanged -= Look_; _c = null; Clear(); }
    static int SquareOf(Building b) => Math.Clamp((int)(b.Center.Y / Side), 0, N - 1) * N + Math.Clamp((int)(b.Center.X / Side), 0, N - 1);
    void Mark(Building b) { if (Visible) _dirty.Add(SquareOf(b)); }
    static int State(Building b) => HashCode.Combine(b.Spec, b.State == BuildState.Construction);
    void Look_(Building b) { if (Visible && (!_drawn.TryGetValue(b.Id, out int was) || was != State(b))) Mark(b); }

    public void Open() { Visible = true; _dirty.Clear(); _drawn.Clear(); foreach (var b in _c.Buildings.Values) _dirty.Add(SquareOf(b)); var all = _dirty.ToArray(); _dirty.Clear(); foreach (int q in all) Order(q); }
    /// <summary>Squares that are still being made.</summary>
    public int Waiting => _busy;
    public void Clear() { Visible = false; _run++; _busy = 0; for (int i = 0; i < _at.Length; i++) { if (_at[i] != null) _at[i].Mesh = null; _tall[i]?.Dispose(); _flat[i]?.Dispose(); _tall[i] = _flat[i] = null; } _pick.Mesh = null; _picked = null; _pick.Visible = false; }

    /// <summary>How far the buildings stand up. Resting shapes use the cheaper shader, and lying down the smaller mesh.</summary>
    public float Rise { set { if (value == _rise) return; bool other = Pose(value) != Pose(_rise); _rise = value; if (other) for (int i = 0; i < _at.Length; i++) Dress(i); } }
    static int Pose(float r) => r <= 0 ? 0 : r < 1 ? 1 : 2;
    void Dress(int i) { if (_at[i] == null) return; _at[i].Mesh = _rise <= 0 ? _flat[i] : _tall[i]; _at[i].MaterialOverride = Pose(_rise) == 1 ? _moving : _still; }

    public void Step(double delta, Building lit)
    {
        if (lit != _picked) { _picked = lit; _pick.Mesh?.Dispose(); _pick.Mesh = null; if (lit != null) { _pick.Position = new Vector3(lit.Center.X, 0, lit.Center.Y); _pick.Mesh = Work(Take(new[] { lit }, out _), _pick.Position).tall?.Mesh(); } _pick.Visible = _pick.Mesh != null; }
        var sw = System.Diagnostics.Stopwatch.StartNew(); while (sw.Elapsed.TotalMilliseconds < 7 && _done.TryDequeue(out var d)) if (d.run == _run) { _busy--; Put(d.q, d.tall, d.flat); }
        if (_dirty.Count == 0 || (_wait -= delta) > 0) return; _wait = 0.2; int next = _dirty.First(); _dirty.Remove(next); Order(next); // a growing city changes all the time: one square after the other
    }

    // ------------------------------------------------------------ baking

    readonly record struct Job(FarShape Shape, FarLot Lot, float Ground, int Use, bool Site);
    sealed class Out
    {
        public readonly List<Vector3> P = new(); public readonly List<byte> C = new(); public readonly List<int> I = new();
        public ArrayMesh Mesh()
        {
            if (I.Count == 0) return null; using var a = new Godot.Collections.Array(); a.Resize((int)Godot.Mesh.ArrayType.Max); a[(int)Godot.Mesh.ArrayType.Vertex] = P.ToArray(); a[(int)Godot.Mesh.ArrayType.Custom0] = C.ToArray(); a[(int)Godot.Mesh.ArrayType.Index] = I.ToArray();
            var m = new ArrayMesh(); m.AddSurfaceFromArrays(Godot.Mesh.PrimitiveType.Triangles, a, null, null, (Mesh.ArrayFormat)((long)Godot.Mesh.ArrayCustomFormat.Rgba8Unorm << (int)Godot.Mesh.ArrayFormat.FormatCustom0Shift)); return m;
        }
    }

    Job[] Take(IEnumerable<Building> all, out bool late)
    {
        late = false; var l = new List<Job>(); foreach (var b in all)
        {
            var s = BuildingFactory.Shape(b.Shape); if (s == null) { late = true; continue; } _drawn[b.Id] = State(b);
            var (f, k) = b.Warp(); l.Add(new Job(s, new FarLot(s, b.Xform(), f, k, new Vector2(b.Spec.WidthCells * W.Cell, b.Spec.DepthCells * W.Cell), default, 0, 0), b.Y, MapMode.UseOf(b.Look), b.State == BuildState.Construction));
        }
        return l.ToArray();
    }

    static Vector3 Origin(int q) => new((q % N + 0.5f) * Side, 0, (q / N + 0.5f) * Side);
    /// <summary>Has a square made on another thread. The list of its buildings is taken here, on this one.</summary>
    void Order(int q)
    {
        var area = new Rect2(q % N * Side, q / N * Side, Side, Side); var jobs = Take(_c.BuildingsIn(area).Where(b => SquareOf(b) == q), out bool late); if (late) _dirty.Add(q); int run = _run; _busy++;
        Crew.Do(() => { Out tall = new(), flat = new(); try { (tall, flat) = Work(jobs, Origin(q)); } finally { _done.Enqueue((q, run, tall, flat)); } }, true);
    }
    void Put(int q, Out tall, Out flat)
    {
        _tall[q]?.Dispose(); _flat[q]?.Dispose(); _tall[q] = tall.Mesh(); _flat[q] = flat.Mesh(); if (_at[q] == null) { if (_tall[q] == null) return; _at[q] = new MeshInstance3D { Position = Origin(q) }; AddChild(_at[q]); } Dress(q);
    }
    static bool Seen(in FarShape.Part p) => p.Area >= Small * Small * 4 && (p.Wide >= Small * 0.6f || p.Area >= Small * Small * 20);
    static (Out tall, Out flat) Work(Job[] jobs, Vector3 origin)
    {
        var tall = new Out(); var flat = new Out(); int[] at = Array.Empty<int>(), low = at; Vector3[] p = Array.Empty<Vector3>(), n = p; foreach (var j in jobs)
        {
            // Corners are bent to their lot when the first triangle asks for them. In at: -1 not bent yet, -2 bent, otherwise the place in the mesh.
            int all = j.Shape.V.Length; if (all > p.Length) { at = new int[all]; low = new int[all]; p = new Vector3[all]; n = new Vector3[all]; } Array.Fill(at, -1, 0, all); Array.Fill(low, -1, 0, all);
            foreach (var part in j.Shape.Parts) if (Seen(part)) for (int i = part.I0; i < part.I1; i += 3)
            {
                for (int k = 0; k < 3; k++) { int v = j.Shape.I[i + k]; if (at[v] != -1) continue; ref var c = ref j.Shape.V[v]; var q = c.P; var u = FarShape.Normal(c.N); Vector2 uv = default, g = default; float bay = 1; uint c2 = c.C2; FarBaker.Bend(j.Lot, c.C3, ref q, ref u, ref uv, ref g, ref bay, ref c2); p[v] = q; n[v] = j.Lot.X.Basis * u; at[v] = -2; }
                int a = j.Shape.I[i], b = j.Shape.I[i + 1], d = j.Shape.I[i + 2]; float top = Math.Max(p[a].Y, Math.Max(p[b].Y, p[d].Y)); bool up = n[a].Y > 0.3f; if (n[a].Y < -0.5f || !up && top < 0.3f || j.Site && top > 0.3f) continue; // undersides, the rims of lots, and what is still being built
                int kind = (int)(j.Shape.V[a].C1 & 255); if (kind == (int)CityGame.Kind.Water && part.Area < 120) kind = 0; // garden pools
                for (int k = 0; k < 3; k++) { int v = j.Shape.I[i + k]; if (at[v] < 0) at[v] = Corner(tall, j, kind, p[v], n[v], origin, false); tall.I.Add(at[v]); if (!up) continue; if (low[v] < 0) low[v] = Corner(flat, j, kind, p[v], n[v], origin, true); flat.I.Add(low[v]); }
            }
        }
        return (tall, flat);
    }
    /// <summary>One corner, with what the shader wants to know about it. The light falls from the north-west, as on any map with hills.</summary>
    static int Corner(Out o, in Job j, int kind, Vector3 p, Vector3 n, Vector3 origin, bool lying)
    {
        bool ground = p.Y < 0.3f && n.Y > 0.9f; int what = kind == (int)CityGame.Kind.Water && n.Y > 0.9f ? 3 : !ground ? 0 : kind == (int)CityGame.Kind.Lawn ? 2 : 1; float lean = MathF.Sqrt(Math.Max(0, 1 - n.Y * n.Y)), turn = n.X * -0.55f + n.Z * -0.83f, shade = n.Y < 0.3f ? 0.13f - 0.055f * turn : Math.Max(0, 0.12f * lean - 0.16f * turn), h = Math.Max(p.Y, 0); // walls all a little darker than roofs, slopes by the way they face
        var w = j.Lot.X * p - origin; if (lying && h > 0.3f) w.Y -= (h - 0.3f) * 0.988f; o.P.Add(w); int q = Math.Clamp((int)(h * 128), 0, 65535); o.C.Add((byte)(j.Use | what << 5)); o.C.Add((byte)(255 * shade)); o.C.Add((byte)(q >> 8)); o.C.Add((byte)q); return o.P.Count - 1;
    }
}