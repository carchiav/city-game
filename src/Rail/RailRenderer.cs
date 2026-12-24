using System;
using Godot;

namespace CityGame;

/// <summary>
/// Draws every visible train, monorail and streetcar. One MultiMesh per kind and detail level, two materials for all of them, no per-car nodes.
/// Meshes are made in code when the node enters the tree (a few milliseconds each), so there is nothing to bake or export.
/// </summary>
public partial class RailRenderer : Node3D
{
    const int N = (int)RailKind.Count;
    // Linear line colours: red, blue, green, orange, purple, teal, gold, magenta.
    static readonly Vector4[] Paints = { new(0.46f, 0.014f, 0.018f, 1), new(0.012f, 0.085f, 0.36f, 1), new(0.014f, 0.20f, 0.075f, 1), new(0.70f, 0.17f, 0.010f, 1), new(0.115f, 0.030f, 0.25f, 1), new(0.008f, 0.215f, 0.235f, 1), new(0.68f, 0.37f, 0.015f, 1), new(0.45f, 0.020f, 0.17f, 1) };
    /// <summary>Line colour for maps and menus, matching the stripe on the cars.</summary>
    public static Color LineColor(int paint) { var p = Paints[paint & 7]; return new Color(p.X, p.Y, p.Z).LinearToSrgb(); }

    readonly InstanceBatch[] _near = new InstanceBatch[N], _mid = new InstanceBatch[N], _far = new InstanceBatch[N], _shadow = new InstanceBatch[N], _shadowFar = new InstanceBatch[N];
    InstanceBatch _contact, _pool, _glow;

    public override void _Ready()
    {
        var near = Fx("rail_near"); var far = Fx("rail_far"); var spec = new Vector4[N]; var doors = new Vector4[N]; var lamps = new Vector4[N];
        for (int k = 0; k < N; k++) { var s = RailMesh.Specs[k]; spec[k] = new(s.Back, s.Nose, s.NoseLen, s.Family); doors[k] = s.Doors; lamps[k] = new(s.Lamp.X, s.Lamp.Y, 0, 0); }
        foreach (var m in new[] { near, far }) { m.SetShaderParameter("spec", spec); m.SetShaderParameter("doors_at", doors); m.SetShaderParameter("lamp_at", lamps); m.SetShaderParameter("paints", Paints); }
        const GeometryInstance3D.ShadowCastingSetting off = GeometryInstance3D.ShadowCastingSetting.Off, only = GeometryInstance3D.ShadowCastingSetting.ShadowsOnly; var mesh = new ArrayMesh[3];
        for (int k = 0; k < N; k++)
        {
            // the tail of a monorail or streetcar is its head turned round
            var kind = (RailKind)k; if (kind is not (RailKind.MonoTail or RailKind.TramTail)) for (int l = 0; l < 3; l++) mesh[l] = RailMesh.Build(k, l);
            else for (int l = 0; l < 3; l++) mesh[l] = (l == 0 ? _near : l == 1 ? _mid : _far)[k - 2].Node.Multimesh.Mesh as ArrayMesh;
            float reach = RailSizes.Length[k] * 0.6f; _near[k] = new(this, $"Near{kind}", mesh[0], near, off, reach); _mid[k] = new(this, $"Mid{kind}", mesh[1], far, off, reach); _far[k] = new(this, $"Far{kind}", mesh[2], far, off, reach);
            _shadow[k] = new(this, $"Shadow{kind}", mesh[1], far, only, reach); _shadowFar[k] = new(this, $"ShadowFar{kind}", mesh[2], far, only, reach);
        }
        _contact = new(this, "Contact", new PlaneMesh { Size = Vector2.One }, Fx("veh_contact"), off, 14); _pool = new(this, "Pool", new PlaneMesh { Size = Vector2.One }, Fx("veh_pool"), off, 24); _glow = new(this, "Glow", GlowMesh(), Fx("rail_glow"), off, 14);
    }

    static ShaderMaterial Fx(string n) => new() { Shader = GD.Load<Shader>($"res://shaders/{n}.gdshader") };

    /// <summary>Two billboard squares, one per lamp.</summary>
    static ArrayMesh GlowMesh()
    {
        var p = new Vector3[8]; var uv = new Vector2[8]; var idx = new int[12]; int[] q = { 0, 1, 2, 2, 1, 3 }; for (int i = 0; i < 8; i++) { p[i] = new(i / 4 * 2 - 1, 0, 0); uv[i] = new(i & 1, i >> 1 & 1); } for (int i = 0; i < 12; i++) idx[i] = i / 6 * 4 + q[i % 6];
        using var a = new Godot.Collections.Array(); a.Resize((int)Mesh.ArrayType.Max); a[(int)Mesh.ArrayType.Vertex] = p; a[(int)Mesh.ArrayType.TexUV] = uv; a[(int)Mesh.ArrayType.Index] = idx; var m = new ArrayMesh(); m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a); return m;
    }

    /// <summary>Call every frame with the cars to draw.</summary>
    public void SetFrame(ReadOnlySpan<RailCar> cars, Vector3 cameraPos)
    {
        if (_glow == null) return;
        for (int i = 0; i < N; i++) { _near[i].Begin(); _mid[i].Begin(); _far[i].Begin(); _shadow[i].Begin(); _shadowFar[i].Begin(); }
        _contact.Begin(); _pool.Begin(); _glow.Begin(); int q = (int)Gfx.Preset; var cull = ViewCull.From(this); float night = Gfx.Night;
        float nearD = (q switch { 0 => 18f, 1 => 42f, 2 => 75f, _ => 200f }) / cull.Zoom, midD = (q switch { 0 => 110f, 1 => 210f, 2 => 340f, _ => 900f }) / cull.Zoom, farD = (q switch { 0 => 1400f, 1 => 2200f, 2 => 3000f, _ => 5000f }) / Math.Max(0.6f, cull.Zoom), shadowD = q switch { 0 => 60f, 1 => 140f, 2 => 280f, _ => 700f };
        for (int i = 0; i < cars.Length; i++)
        {
            ref readonly var c = ref cars[i]; int k = (int)c.Kind; if ((uint)k >= N) continue; float d = c.Pos.DistanceTo(cameraPos); if (d > farD || c.Dir.LengthSquared() < 1e-6f) continue;
            var s = RailMesh.Specs[k]; bool tail = c.Kind is RailKind.TrainTail or RailKind.MonoTail or RailKind.TramTail, head = c.Kind is RailKind.TrainEngine or RailKind.MonoHead or RailKind.TramHead;
            var z = c.Dir.Normalized(); if (tail) z = -z; var x = Vector3.Up.Cross(z); if (x.LengthSquared() < 1e-6f) continue; x = x.Normalized(); var y = z.Cross(x);
            // +x is on the left of the direction the mesh faces
            int side = tail ? -c.DoorSide : c.DoorSide; int open = (int)(Math.Clamp(c.Doors, 0, 1) * 63 + 0.5f), code = (side <= 0 ? open : 0) + 64 * (side >= 0 ? open : 0); uint seed = (uint)(c.Paint * N + k + 1) * 2654435761u >> 24; // must not depend on the order of the list
            float full = Math.Clamp(c.Full, 0, 1), id = (c.Paint & 7) + 16 * k, bits = (head ? 1 : tail ? 2 : 0) + 4 * seed, half = RailSizes.Length[k] * 0.5f; var mid = c.Pos + y * 1.6f;
            if (cull.Sees(mid, half + 1.5f))
            {
                (d - half < nearD ? _near : d - half < midD ? _mid : _far)[k].Add(x, y, z, c.Pos, code, full, id, bits);
                if (s.Family != 1 && d < 320f * Gfx.Reach) _contact.Add(x * 3.5f, y, z * (half * 2 + 0.5f), c.Pos - y * (s.Family == 0 ? RailSizes.RailTop - 0.24f : -0.012f), 0.85f, 0.30f, 0, 0);
            }
            if (d < shadowD + half) (d - half < nearD ? _shadow : _shadowFar)[k].Add(x, y, z, c.Pos, 0, 0, id, bits + 1024);
            if (night > 0.15f && (head || tail) && cull.Sees(mid, half + 12))
            {
                _glow.Add(x, y, z, c.Pos, s.Lamp.X, s.Lamp.Y - (tail ? 0.12f : 0), s.Front - 0.35f, head ? 1 : 2); if (q > 0 && head && s.Family != 1 && d < 380f) _pool.Add(x * 9f, y, z * 18f, c.Pos + z * (half + 8.6f) - y * (s.Family == 0 ? 0.2f : -0.03f), 0, 0, 0, 0);
            }
        }
        for (int i = 0; i < N; i++) { _near[i].End(); _mid[i].End(); _far[i].End(); _shadow[i].End(); _shadowFar[i].End(); }
        _contact.End(); _pool.End(); _glow.End();
    }

    /// <summary>Triangles of a kind at a detail level (0 near, 1 mid, 2 far), for tests.</summary>
    public int TriangleCount(RailKind kind, int level) => ((ArrayMesh)(level == 0 ? _near : level == 1 ? _mid : _far)[(int)kind].Node.Multimesh.Mesh).SurfaceGetArrayIndexLen(0) / 3;
}
