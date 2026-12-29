using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Shows the plots beside the roads: square, wedge, triangle or trapezoid, coloured by zone.</summary>
public partial class ZoneView : Node3D
{
    const float Chunk = 256; static int N => W.Tiles * 16;
    ZoneGrid _z; HeightField _hf; ShaderMaterial _mat; readonly Dictionary<int, MeshInstance3D> _m = new(); readonly HashSet<int> _dirty = new(); MeshInstance3D _preview; bool _full;

    public static readonly Color[] Col = { new(1, 1, 1, 0.05f), new(0.36f, 0.86f, 0.40f, 0.42f), new(0.16f, 0.72f, 0.30f, 0.50f), new(0.05f, 0.52f, 0.22f, 0.60f), new(0.40f, 0.70f, 1f, 0.42f), new(0.20f, 0.52f, 0.98f, 0.50f), new(0.12f, 0.32f, 0.86f, 0.60f), new(0.72f, 0.80f, 0.30f, 0.45f), new(0.98f, 0.80f, 0.25f, 0.48f), new(0.95f, 0.60f, 0.12f, 0.56f), new(0.7f, 0.6f, 0.9f, 0.3f), new(0.02f, 0.38f, 0.24f, 0.66f), new(0.20f, 0.20f, 0.72f, 0.66f), new(0.42f, 0.86f, 0.88f, 0.44f), new(0.08f, 0.62f, 0.70f, 0.54f) };

    public void Init(ZoneGrid z, HeightField hf)
    {
        _z = z; _hf = hf; _mat = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/zone.gdshader") }; Visible = false;
        _preview = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; AddChild(_preview);
        z.Changed += r => { foreach (int i in Chunks(r)) _dirty.Add(i); };
        for (int i = 0; i < N * N; i++) _dirty.Add(i);
    }
    static IEnumerable<int> Chunks(Rect2 r)
    {
        int x0 = Math.Clamp((int)(r.Position.X / Chunk), 0, N - 1), x1 = Math.Clamp((int)(r.End.X / Chunk), 0, N - 1), z0 = Math.Clamp((int)(r.Position.Y / Chunk), 0, N - 1), z1 = Math.Clamp((int)(r.End.Y / Chunk), 0, N - 1);
        for (int z = z0; z <= z1; z++) for (int x = x0; x <= x1; x++) yield return z * N + x;
    }

    /// <summary>Off, or on. With everything the plots under buildings are outlined as well.</summary>
    public void Show(bool on, bool everything = false) { Visible = on; if (_full != everything) { _full = everything; for (int i = 0; i < N * N; i++) _dirty.Add(i); } }

    public override void _Process(double delta)
    { using var _lapse = City.Lapse("frame ZoneView");
        if (!Visible || _dirty.Count == 0) return;
        foreach (int c in _dirty.Take(24).ToArray()) { _dirty.Remove(c); Build(c); }
    }

    void Build(int c)
    {
        var o = new Vector3(c % N * Chunk, 0, c / N * Chunk); var r = new Rect2(o.X, o.Z, Chunk, Chunk);
        var cells = _z.CellsIn(r).Where(x => r.HasPoint(x.C) && (x.B == null || _full));
        var mesh = Mesh(cells, x => x.B != null ? new Color(Col[(int)x.Zone], 0.18f) : x.Only != 0 && _z.Asleep?.Invoke(x.Zone, x.C) != true ? new Color(Col[(int)x.Zone].Lerp(Colors.White, 0.45f), Col[(int)x.Zone].A) /* paler: zoned for one building type */ : _z.Asleep?.Invoke(x.Zone, x.C) == true ? new Color(Col[(int)x.Zone].Lerp(new Color(0.5f, 0.5f, 0.5f), 0.6f), Col[(int)x.Zone].A * 0.45f) : Col[(int)x.Zone], o, 0.30f);
        if (!_m.TryGetValue(c, out var mi)) { if (mesh == null) return; mi = new MeshInstance3D { Position = o, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; AddChild(mi); _m[c] = mi; }
        mi.Mesh = mesh;
    }

    /// <summary>What this player is about to zone, for the others to see.</summary>
    public (IReadOnlyCollection<ZoneCell> cells, Color col) Held { get; private set; }
    /// <summary>What another player is about to zone. It shows even while the zones do not.</summary>
    public void Lay(MeshInstance3D at, IReadOnlyCollection<ZoneCell> cells, Color col) { if (cells.Count == 0) { at.Mesh = null; return; } var a = cells.First().C; var o = new Vector3(a.X, 0, a.Y); at.Position = o; at.Mesh = Mesh(cells, _ => col, o, 0.46f); }
    public void Preview(IReadOnlyCollection<ZoneCell> cells, Color col)
    {
        Held = (cells?.ToArray(), col); if (cells == null || cells.Count == 0) { _preview.Mesh = null; return; } var a = cells.First().C; var o = new Vector3(a.X, 0, a.Y); _preview.Position = o; _preview.Mesh = Mesh(cells, _ => col, o, 0.42f);
    }

    ArrayMesh Mesh(IEnumerable<ZoneCell> cells, Func<ZoneCell, Color> col, Vector3 o, float lift)
    {
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var cs = new List<Color>();
        foreach (var c in cells)
        {
            var k = col(c); Vector3 V(Vector2 p) => new(p.X - o.X, _hf.Sample(p.X, p.Y) + lift, p.Y - o.Z); var m = V(c.C);
            for (int i = 0; i < c.P.Length; i++)
            {
                var a = c.P[i]; var b = c.P[(i + 1) % c.P.Length]; var e = b - a; float l = e.Length(); if (l < 0.02f) continue; float d = MathF.Abs((c.C - a).Dot(new Vector2(-e.Y, e.X) / l));
                v.Add(V(a)); v.Add(V(b)); v.Add(m); uv.Add(new(0, 0)); uv.Add(new(0, 0)); uv.Add(new(d, 0)); cs.Add(k); cs.Add(k); cs.Add(k);
            }
        }
        if (v.Count == 0) return null;
        var arr = new Godot.Collections.Array(); arr.Resize((int)Godot.Mesh.ArrayType.Max); arr[(int)Godot.Mesh.ArrayType.Vertex] = v.ToArray(); arr[(int)Godot.Mesh.ArrayType.TexUV] = uv.ToArray(); arr[(int)Godot.Mesh.ArrayType.Color] = cs.ToArray();
        var am = new ArrayMesh(); am.AddSurfaceFromArrays(Godot.Mesh.PrimitiveType.Triangles, arr); am.SurfaceSetMaterial(0, _mat); return am;
    }
}
