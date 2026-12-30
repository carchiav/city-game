using System;
using System.Collections.Generic;
using Godot;

namespace CityGame;

public static partial class BuildingFactory
{
    static readonly Dictionary<(Look, SignRoad), (ArrayMesh near, ArrayMesh far, float high)> _signs = new();
    /// <summary>A sign for a street as wide as this one: close by, far away, and how high it is. Made once for each width and wording. Main thread.</summary>
    internal static (ArrayMesh near, ArrayMesh far, float high) Sign(Look look, SignRoad road)
    {
        if (_signs.TryGetValue((look, road), out var have)) return have; if (_signs.Count > 200) _signs.Clear(); var (near, far, high) = SignParts(look, road); return _signs[(look, road)] = (near.ToMesh(_mat, FarShape.Lods(near)), far.ToMesh(_mat), high);
    }
    internal static (MeshBuf near, MeshBuf far, float high) SignParts(Look look, SignRoad road)
    {
        var near = new MeshBuf(); var far = new MeshBuf(); var lot = new Lot(new BuildingSpec(look, 3, 1, 4, 2, 0), 0, near, far) { Road = road }; try { lot.Build(); } catch (Exception e) { GD.PushError($"sign {look}: {e}"); } near.Tall(lot.Top); far.Tall(lot.Top); return (near, far, lot.Top);
    }
}

/// <summary>Shows the signs over streets. Each belongs to a road and is drawn anew when the road changes.</summary>
public partial class SignView : Node3D
{
    City _c; readonly Dictionary<int, List<(RoadSign sign, MeshInstance3D near, MeshInstance3D far, float high)>> _on = new(); MeshInstance3D _ghost; (Look, SignRoad) _ghostIs; (int road, RoadSign sign)? _lit;
    public int Count { get { int n = 0; foreach (var l in _on.Values) n += l.Count; return n; } }

    public void Init(City c)
    {
        _c = c; AddToGroup(MapMode.HideGroup); c.Net.Changed += (edges, _, removed, _) => { foreach (int id in removed) Clear(id); foreach (var e in edges) if (e.Signs.Length > 0 || _on.ContainsKey(e.Id)) Show(e); }; c.SignsMoved += Show; foreach (var e in c.Net.Signed) Show(e);
    }
    void Clear(int id) { if (_on.Remove(id, out var l)) foreach (var x in l) { x.near.QueueFree(); x.far.QueueFree(); } }
    /// <summary>x runs to the right of the road, y up, z back along it.</summary>
    static Transform3D At(RoadEdge e, float s) { var d = e.C.Dir(s); return new Transform3D(new Basis(new Vector3(-d.Y, 0, d.X), Vector3.Up, new Vector3(-d.X, 0, -d.Y)), e.Pos(s)); }
    void Show(RoadEdge e)
    {
        Clear(e.Id); if (e.Signs.Length == 0 || !_c.Net.Edges.ContainsKey(e.Id)) return; var l = new List<(RoadSign, MeshInstance3D, MeshInstance3D, float)>();
        foreach (var q in e.Signs)
        {
            var (near, far, high) = BuildingFactory.Sign(q.Look, SignRoad.Of(e.T, q.Words)); var at = At(e, _c.PostsAt(e, q)); float reach = 230 * Gfx.Reach; MeshInstance3D Made(ArrayMesh m, float a, float b, bool shadow) { var n = new MeshInstance3D { Mesh = m, Transform = at, VisibilityRangeBegin = a, VisibilityRangeEnd = b, CastShadow = shadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off }; n.SetInstanceShaderParameter("lot_size", new Vector2(24, 8)); AddChild(n); return n; }
            l.Add((q, Made(near, 0, reach, true), Made(far, reach, 2600 * Gfx.Reach, false), high));
        }
        _on[e.Id] = l;
    }

    /// <summary>The sign that the pointer is on: its board and arch, or one of its posts.</summary>
    public (RoadEdge e, RoadSign sign)? Pick(Vector3 o, Vector3 d, float far)
    {
        (RoadEdge, RoadSign)? hit = null; foreach (var (id, l) in _on) foreach (var x in l)
        {
            if (!_c.Net.Edges.TryGetValue(id, out var e) || x.near.GlobalPosition.DistanceSquaredTo(o) > 640000) continue; var t = x.near.Transform; Vector3 p = t.Basis.Transposed() * (o - t.Origin), v = t.Basis.Transposed() * d; if (MathF.Abs(v.Z) < 0.02f) continue; float k = -p.Z / v.Z; if (k < 0 || k > far + 25) continue; p += v * k; if (p.Y < 0 || p.Y > x.high + 0.3f) continue;
            float post = Special.Of(x.sign.Look) is { Median: true } ? 0 : Math.Min(e.T.Asphalt + 0.75f, e.T.Half - 0.9f), wide = post > 0 ? post + 0.6f : 4.6f; if (p.Y > 5.2f ? MathF.Abs(p.X) < wide : MathF.Abs(MathF.Abs(p.X) - post) < 0.8f) { hit = (e, x.sign); far = k; }
        }
        return hit;
    }
    /// <summary>The sign that would be taken away shines.</summary>
    public void Light((RoadEdge e, RoadSign sign)? s)
    {
        var now = s is { } a ? (a.e.Id, a.sign) : ((int, RoadSign)?)null; if (now == _lit) return; Set(_lit, 0); _lit = now; Set(now, 1); void Set((int road, RoadSign sign)? w, float v) { if (w is { } q && _on.TryGetValue(q.road, out var l)) foreach (var x in l) if (x.sign == q.sign) { x.near.SetInstanceShaderParameter("highlight", v); x.far.SetInstanceShaderParameter("highlight", v); } }
    }
    /// <summary>See-through picture of a sign that is about to be put up, or nothing.</summary>
    public void Ghost(RoadEdge e, float s, Look look, string words, bool ok)
    {
        if (e == null) { if (_ghost != null) _ghost.Visible = false; return; } if (_ghost == null) { _ghost = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Transparency = 0.2f }; AddChild(_ghost); _ghost.SetInstanceShaderParameter("lot_size", new Vector2(24, 8)); }
        var road = SignRoad.Of(e.T, words); if (_ghost.Mesh == null || _ghostIs != (look, road)) { _ghostIs = (look, road); _ghost.Mesh = BuildingFactory.Sign(look, road).near; } _ghost.Transform = At(e, s); _ghost.Visible = true; _ghost.SetInstanceShaderParameter("highlight", ok ? 0.45f : 0f); _ghost.SetInstanceShaderParameter("decay", ok ? 0f : 1f);
    }
}
