using System;
using System.Collections.Generic;
using Godot;

namespace CityGame;

/// <summary>Flames, smoke and firelight on burning buildings. The flames come out of the building's own walls and roof and spread over it as the fire grows.</summary>
public partial class FireView : Node3D
{
    sealed class Burning { public MultiMeshInstance3D Flames, Smoke; public OmniLight3D Light; public Node3D Root; public float Shown, High; }
    City _c; readonly Dictionary<City.Blaze, Burning> _on = new(); ShaderMaterial _fire, _smoke; QuadMesh _card, _puff;
    public int Count => _on.Count;
    public void Init(City c)
    {
        _c = c; _fire = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/fire.gdshader"), RenderPriority = 2 }; _smoke = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/smoke.gdshader"), RenderPriority = 3 };
        _card = new QuadMesh { Size = new Vector2(1.5f, 1), CenterOffset = new Vector3(0, 0.45f, 0), Material = _fire }; _puff = new QuadMesh { Size = new Vector2(2, 2), Material = _smoke };
    }
    public override void _Process(double delta)
    { using var _lapse = City.Lapse("frame FireView");
        if (_c == null || _c.Blazes.Count + _on.Count == 0) return; foreach (var f in _c.Blazes) if (!_on.ContainsKey(f) && Start(f) is { } b) _on[f] = b;
        foreach (var (f, b) in new List<KeyValuePair<City.Blaze, Burning>>(_on))
        {
            // When it is out, the last flames die down and the smoke thins before everything goes.
            bool live = _c.Blazes.Contains(f); float want = live ? f.Fire : 0; b.Shown = Mathf.MoveToward(b.Shown, want, (float)delta * (live ? 0.35f : 0.18f)); if (!live && b.Shown <= 0.001f) { b.Root.QueueFree(); _on.Remove(f); continue; }
            b.Flames.SetInstanceShaderParameter("level", b.Shown); b.Smoke.SetInstanceShaderParameter("level", MathF.Sqrt(b.Shown)); float t = (float)Time.GetTicksMsec() * 0.001f; b.Light.LightEnergy = b.Shown * (2.6f + 1.1f * MathF.Sin(t * 11) + 0.8f * MathF.Sin(t * 17.3f + 1)) * (0.35f + 0.65f * Gfx.Night);
        }
    }

    Burning Start(City.Blaze f)
    {
        var b = f.B; var m = BuildingFactory.Get(b.Shape); if (m == null) return null; var x = b.Xform(); var (wf, wb) = b.Warp(); var rng = new Random(b.Id); var pts = new List<Vector3>(); float high = Math.Max(3, m.Height);
        // Places on the walls and the roof, taken from the model itself.
        for (int s = 0; s < m.Near.GetSurfaceCount(); s++) { var a = m.Near.SurfaceGetArrays(s); var v = a[(int)Mesh.ArrayType.Vertex].AsVector3Array(); for (int i = 0; i < 1400 && v.Length > 0 && pts.Count < 110; i++) { var p = v[rng.Next(v.Length)]; if (p.Y < Math.Min(1.4f, high * 0.2f) || p.Y > high * 0.98f || MathF.Abs(p.X) > b.Spec.WidthCells * 4 - 0.3f || MathF.Abs(p.Z) > b.Spec.DepthCells * 4 - 0.3f) continue; bool far = true; foreach (var q in pts) if (q.DistanceSquaredTo(p) < 1.6f) { far = false; break; } if (far) pts.Add(p); } }
        if (pts.Count == 0) pts.Add(new Vector3(0, high * 0.6f, 0)); var root = new Node3D(); AddChild(root); var start = pts[rng.Next(pts.Count)]; float reach = 1; foreach (var p in pts) reach = Math.Max(reach, p.DistanceTo(start)); var mid = x * BuildingFactory.WarpPoint(b.Shape, wf, wb, start);
        MultiMeshInstance3D Make(Mesh mesh, int n, Func<int, (Vector3 p, Color c)> at) { var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = mesh, InstanceCount = n }; for (int i = 0; i < n; i++) { var (p, c) = at(i); mm.SetInstanceTransform(i, new Transform3D(Basis.Identity, p)); mm.SetInstanceCustomData(i, c); } var o = new MultiMeshInstance3D { Multimesh = mm, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = new Aabb(new Vector3(b.Center.X - 60, b.Y - 2, b.Center.Y - 60), new Vector3(200, high + 160, 200)) }; root.AddChild(o); return o; }
        var y = new Burning { Root = root, High = high }; y.Flames = Make(_card, pts.Count, i => { var p = pts[i]; float when = Math.Clamp(0.92f * p.DistanceTo(start) / reach - 0.12f * p.Y / high, 0.01f, 0.95f); return (x * BuildingFactory.WarpPoint(b.Shape, wf, wb, p), new Color((float)rng.NextDouble(), 1.5f + (float)rng.NextDouble() * 1.9f + Math.Min(2, high * 0.03f), when, 0)); });
        var top = new Vector3(b.Center.X, b.Y + high * 0.75f, b.Center.Y); y.Smoke = Make(_puff, 46, i => (top + new Vector3(((float)rng.NextDouble() - 0.5f) * b.Width * 0.5f, 0, ((float)rng.NextDouble() - 0.5f) * b.Width * 0.5f), new Color(i / 46f, (float)rng.NextDouble(), 3.0f + b.Width * 0.10f + (float)rng.NextDouble() * 1.6f, 0))); y.Smoke.SetInstanceShaderParameter("tall", 58f + high * 0.5f);
        y.Light = new OmniLight3D { LightColor = new Color(1f, 0.52f, 0.18f), OmniRange = 26 + high * 0.6f, Position = new Vector3(mid.X, b.Y + Math.Min(high * 0.6f, 14), mid.Z), LightEnergy = 0, ShadowEnabled = false, DistanceFadeEnabled = true, DistanceFadeBegin = 500, DistanceFadeLength = 200 }; root.AddChild(y.Light); return y;
    }
}
