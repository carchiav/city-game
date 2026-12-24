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
    const float Size = 256; City _c; Shader _sh; ShaderMaterial _mat; readonly Dictionary<int, MeshInstance3D> _tiles = new(); readonly HashSet<int> _dirty = new(); readonly Dictionary<int, List<(Vector3 p, Vector3 d)>> _spots = new(); float _wait; const int N = (int)(W.Size / Size);
    public void Init(City c)
    {
        _c = c; _sh = GD.Load<Shader>("res://shaders/yard.gdshader"); _mat = new ShaderMaterial { Shader = _sh }; _mat.SetShaderParameter("grass_a", GD.Load<Texture2D>("res://assets/textures/grass_a/color.jpg")); _mat.SetShaderParameter("paving", GD.Load<Texture2D>("res://assets/textures/asphalt_a/color.jpg"));
        Gfx.Changed += Ranges; c.Zones.Changed += Mark; c.BuildingAdded += b => Mark(b.Box); c.BuildingRemoved += b => Mark(b.Box); c.BuildingChanged += b => { if (b.State == BuildState.Active && b.Age < 90) Mark(b.Box); }; Mark(new Rect2(0, 0, W.Size, W.Size));
    }
    void Ranges() { foreach (var t in _tiles.Values) t.VisibilityRangeEnd = 1500 * Math.Max(1, Gfx.Reach); }
    public override void _ExitTree() => Gfx.Changed -= Ranges;
    void Mark(Rect2 r) { r = r.Grow(50); for (int z = Math.Max(0, (int)(r.Position.Y / Size)); z <= Math.Min(N - 1, (int)(r.End.Y / Size)); z++) for (int x = Math.Max(0, (int)(r.Position.X / Size)); x <= Math.Min(N - 1, (int)(r.End.X / Size)); x++) _dirty.Add(z * N + x); }
    public override void _Process(double delta) { if (_dirty.Count == 0 || (_wait -= (float)delta) > 0) return; _wait = 0.12f; int i = _dirty.First(); _dirty.Remove(i); Build(i); if (_dirty.Count > 40) _wait = 0; }
    /// <summary>Parked cars in the courts of one area.</summary>
    public IEnumerable<(Vector3 p, Vector3 d)> Spots(Rect2 r) { foreach (var (i, l) in _spots) if (r.Intersects(new Rect2(i % N * Size, i / N * Size, Size, Size))) foreach (var s in l) yield return s; }

    void Build(int tile)
    {
        if (_tiles.Remove(tile, out var old)) old.QueueFree(); _spots.Remove(tile); var area = new Rect2(tile % N * Size, tile / N * Size, Size, Size); var v = new List<Vector3>(); var uv = new List<Vector2>(); var col = new List<Color>(); var idx = new List<int>(); var spots = new List<(Vector3, Vector3)>();
        foreach (var c in _c.Zones.CellsIn(area))
        {
            if (c.B != null || c.Zone is Zone.None or Zone.Civic or Zone.IndAgri || !area.HasPoint(c.C)) continue; Building b = null; for (int r = c.Row - 1; r >= 0 && b == null; r--) b = c.St.At(c.Col, r)?.B; if (b?.Civic != null) b = null;
            bool park = b != null && !b.IsHome && b.State != BuildState.Construction || (b != null && b.IsHome && b.Look is Look.ApartmentSlab or Look.ApartmentTower); int first = b == null ? 0 : c.Row; if (b != null) while (first > 0 && c.St.At(c.Col, first - 1)?.B == null) first--;
            float kind = b == null ? 1 : park ? 0.5f : 0, tone = (b?.Id * 37 % 100 ?? 50) / 100f; int o = v.Count; var e = c.St.E; float mid = (c.St.S[c.Col] + c.St.S[c.Col + 1]) * 0.5f; var dir = e.C.Dir(mid); var outw = e.C.Right(mid) * c.St.Side; var at = e.C.At(mid) + outw * e.T.Half;
            // Fan from the middle, two rings, so the surface follows the ground.
            void V(Vector2 q) { float h = _c.Hf.Sample(q.X, q.Y) + 0.05f; var w = q - at; v.Add(new Vector3(q.X, h, q.Y)); uv.Add(new Vector2(w.Dot(dir) + c.Col * W.Cell, w.Dot(outw) - first * W.Cell)); col.Add(new Color(kind, tone, 0, 1)); }
            V(c.C); int n = c.P.Length; for (int i = 0; i < n; i++) { V(c.C.Lerp(c.P[i], 0.5f)); V(c.P[i]); V(c.P[i].Lerp(c.P[(i + 1) % n], 0.5f)); } int m = n * 3; bool cw = Poly.SignedArea(c.P) > 0;
            void T(int a, int b2, int d) { idx.Add(o + a); if (cw) { idx.Add(o + b2); idx.Add(o + d); } else { idx.Add(o + d); idx.Add(o + b2); } }
            for (int i = 0; i < n; i++) { int h = 1 + i * 3, p = h + 1, q = h + 2, h2 = 1 + (i + 1) % n * 3, p2 = h2 + 1; T(0, h, h2); T(h, p, q); T(h, q, h2); T(h2, q, p2); }
            if (park && c.Row == first && c.Fullness > 0.9f) for (int k = 0; k < 3; k++) { var q = at + dir * (k * 2.6f - 2.6f) + outw * (first * W.Cell + 2.9f); if (Poly.Contains(c.P, q)) spots.Add((new Vector3(q.X, _c.Hf.Sample(q.X, q.Y) + 0.06f, q.Y), new Vector3(outw.X, 0, outw.Y))); }
        }
        if (spots.Count > 0) _spots[tile] = spots; if (idx.Count == 0) return; var arr = new Godot.Collections.Array(); arr.Resize((int)Mesh.ArrayType.Max); arr[(int)Mesh.ArrayType.Vertex] = v.ToArray(); arr[(int)Mesh.ArrayType.TexUV] = uv.ToArray(); arr[(int)Mesh.ArrayType.Color] = col.ToArray(); var nrm = new Vector3[v.Count]; for (int i = 0; i < nrm.Length; i++) nrm[i] = _c.Hf.Normal(v[i].X, v[i].Z); arr[(int)Mesh.ArrayType.Normal] = nrm; arr[(int)Mesh.ArrayType.Index] = idx.ToArray();
        var mesh = new ArrayMesh(); mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arr); mesh.SurfaceSetMaterial(0, _mat); var inst = new MeshInstance3D { Mesh = mesh, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = 1500 * Math.Max(1, Gfx.Reach) }; AddChild(inst); _tiles[tile] = inst;
    }
}

public sealed partial class City
{
    /// <summary>Plants a garden behind a finished building: a hedge along the back, a few trees and shrubs. Done once per lot.</summary>
    public void PlantYard(Building b)
    {
        if (b.Edge == null || b.Civic != null || b.Dev == Dev.IR) return; var rng = new Random(b.Id * 131 + 7); bool home = b.IsHome && b.Look is not (Look.ApartmentSlab or Look.ApartmentTower);
        foreach (var c in Zones.CellsIn(b.Box.Grow(44)))
        {
            if (c.B != null || c.Row == 0 || c.Zone is Zone.None or Zone.Civic) continue; Building own = null; for (int r = c.Row - 1; r >= 0 && own == null; r--) own = c.St.At(c.Col, r)?.B; if (own != b) continue; bool last = c.St.At(c.Col, c.Row + 1) == null; int n = home ? rng.Next(3) : rng.Next(4) == 0 ? 1 : 0;
            for (int i = 0; i < n; i++) { var p = c.C + new Vector2((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f) * 5; bool bush = rng.Next(3) == 0; if (Poly.Contains(c.P, p)) Trees.Add(Local(new TreeInst { X = p.X, Z = p.Y, Kind = (byte)(bush ? 4 : rng.Next(2)), Height = bush ? 1.2f + (float)rng.NextDouble() : 4.5f + (float)rng.NextDouble() * 5, Rot = (float)rng.NextDouble() * 6.28f })); }
            if (!last) continue; var outw = c.St.E.C.Right(c.St.S[c.Col]) * c.St.Side; var dir = c.St.E.C.Dir(c.St.S[c.Col]); var back = c.C + outw * 3.2f; for (float x = -3.6f; x <= 3.6f; x += 1.45f) { var p = back + dir * x; if (Poly.Contains(c.P, p, 0.2f)) Trees.Add(new TreeInst { X = p.X, Z = p.Y, Kind = 4, Height = 1.5f + (float)rng.NextDouble() * 0.5f, Rot = x }); }
        }
    }
}