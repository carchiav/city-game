using System;
using Godot;

namespace CityGame;

/// <summary>
/// Draws every visible vehicle. Each kind has three meshes; all of them share one near and one far material with
/// texture arrays, so a full street is a few dozen draw calls and there are no per-vehicle nodes.
/// </summary>
public partial class VehicleRenderer : Node3D
{
    const string Dir = "res://assets/vehicles/"; const int N = (int)VehicleKind.Count;
    // Fixed colours that replace Paint for service vehicles (index into the shader's paint list after the public ones).
    const int TaxiYellow = 18, PoliceBlack = 19, BusWhite = 20, FireRed = 21, ServiceWhite = 22, SanitationGreen = 23;
    static readonly int[] FixedPaint = { -1, -1, -1, -1, -1, TaxiYellow, PoliceBlack, -1, -1, BusWhite, SanitationGreen, ServiceWhite, FireRed, -1 };

    readonly InstanceBatch[] _near = new InstanceBatch[N], _mid = new InstanceBatch[N], _far = new InstanceBatch[N], _shadow = new InstanceBatch[N], _shadowFar = new InstanceBatch[N];
    readonly InstanceBatch[] _fade = new InstanceBatch[N]; InstanceBatch _contact, _pool, _glow, _dot; const float DotD = 1100;

    public override void _Ready()
    {
        var near = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/veh_near.gdshader") }; var far = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/veh_far.gdshader") }; var fade = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/veh_fade.gdshader") };
        var paints = new Vector4[24]; for (int i = 0; i < Paints.Length; i++) paints[i] = V(Paints[i].c);
        paints[TaxiYellow] = new(0.72f, 0.36f, 0.010f, 0.1f); paints[PoliceBlack] = new(0.007f, 0.007f, 0.009f, 0.1f); paints[BusWhite] = new(0.72f, 0.73f, 0.73f, 0);
        paints[FireRed] = new(0.42f, 0.010f, 0.008f, 0.1f); paints[ServiceWhite] = new(0.78f, 0.78f, 0.77f, 0); paints[SanitationGreen] = new(0.030f, 0.13f, 0.055f, 0.1f);
        var livery = new Vector4[N]; Array.Fill(livery, new Vector4(0.1f, 0.1f, 0.1f, 1));
        livery[(int)VehicleKind.Taxi] = new(0.006f, 0.006f, 0.006f, 1); livery[(int)VehicleKind.Police] = new(0.78f, 0.78f, 0.77f, 1); livery[(int)VehicleKind.Bus] = new(0.018f, 0.12f, 0.27f, 1);
        livery[(int)VehicleKind.Ambulance] = new(0.52f, 0.035f, 0.012f, 1); livery[(int)VehicleKind.FireEngine] = new(0.78f, 0.77f, 0.70f, 1); livery[(int)VehicleKind.GarbageTruck] = new(0.74f, 0.74f, 0.72f, 0); // alpha 0: amber beacons
        var looks = GD.Load<Resource>(Dir + "veh_info.res"); var lamps = (Vector4[])looks.GetMeta("lamps"); var cabin = (Vector4[])looks.GetMeta("cabin");
        foreach (var m in new[] { near, far, fade })
        {
            m.SetShaderParameter("mask_tex", GD.Load<Texture2DArray>(Dir + "veh_mask.res")); m.SetShaderParameter("shape_tex", GD.Load<Texture2DArray>(Dir + "veh_shape.res"));
            m.SetShaderParameter("decal_tex", GD.Load<Texture2D>(Dir + "veh_decal.res"));
            m.SetShaderParameter("paints", paints); m.SetShaderParameter("livery", livery); m.SetShaderParameter("lamps", lamps); m.SetShaderParameter("cabin", cabin);
        }
        const GeometryInstance3D.ShadowCastingSetting off = GeometryInstance3D.ShadowCastingSetting.Off;
        for (int k = 0; k < N; k++)
        {
            float reach = Infos[k].Length; Mesh M(int l) => GD.Load<Mesh>($"{Dir}veh_{k:00}_{l}.res");
            _near[k] = new InstanceBatch(this, $"Near{k}", M(0), near, off, reach); _mid[k] = new InstanceBatch(this, $"Mid{k}", M(1), far, off, reach);
            _far[k] = new InstanceBatch(this, $"Far{k}", M(2), far, off, reach); _shadow[k] = new InstanceBatch(this, $"Shadow{k}", M(1), far, GeometryInstance3D.ShadowCastingSetting.ShadowsOnly, reach);
            _fade[k] = new InstanceBatch(this, $"Fade{k}", M(1), fade, off, reach); _shadowFar[k] = new InstanceBatch(this, $"ShadowFar{k}", M(2), far, GeometryInstance3D.ShadowCastingSetting.ShadowsOnly, reach);
        }
        _contact = new InstanceBatch(this, "Contact", new PlaneMesh { Size = Vector2.One }, Fx("veh_contact"), off, 12);
        _pool = new InstanceBatch(this, "Pool", new PlaneMesh { Size = Vector2.One }, Fx("veh_pool"), off, 22);
        _glow = new InstanceBatch(this, "Glow", LampMesh(), Fx("veh_glow"), off, 12);
        var dot = Fx("veh_dot"); dot.SetShaderParameter("paints", paints); _dot = new InstanceBatch(this, "Dot", new BoxMesh { Size = Vector3.One }, dot, off, 12);
    }

    static Vector4 V(Color c) => new(c.R, c.G, c.B, c.A);
    static ShaderMaterial Fx(string n) => new() { Shader = GD.Load<Shader>($"res://shaders/{n}.gdshader") };

    /// <summary>The colour of a random car: 0..1 picks one, common ones more often.</summary>
    public static Color PaintOf(float u) { int n = (int)(u * 1000); foreach (var (c, share) in Paints) if ((n -= share) < 0) return c; return Paints[0].c; }

    public static ArrayMesh LampMesh()
    {
        var p = new Vector3[16]; var uv = new Vector2[16]; var idx = new int[24]; int[] q = { 0, 1, 2, 2, 1, 3 };
        for (int i = 0; i < 16; i++) { p[i] = new Vector3((i / 4 & 1) * 2 - 1, 0, i / 8 * 2 - 1); uv[i] = new Vector2(i & 1, i >> 1 & 1); }
        for (int i = 0; i < 24; i++) idx[i] = i / 6 * 4 + q[i % 6];
        var a = new Godot.Collections.Array(); a.Resize((int)Mesh.ArrayType.Max); a[(int)Mesh.ArrayType.Vertex] = p; a[(int)Mesh.ArrayType.TexUV] = uv; a[(int)Mesh.ArrayType.Index] = idx;
        var m = new ArrayMesh(); m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a); return m;
    }

    public void SetFrame(ReadOnlySpan<VehicleInst> cars, Vector3 cameraPos)
    {
        if (_glow == null) return;
        for (int i = 0; i < N; i++) { _near[i].Begin(); _mid[i].Begin(); _far[i].Begin(); _shadow[i].Begin(); _shadowFar[i].Begin(); _fade[i].Begin(); }
        _contact.Begin(); _pool.Begin(); _glow.Begin(); _dot.Begin();
        int q = (int)Gfx.Preset; var cull = ViewCull.From(this); float night = Gfx.Night;
        float nearD = (q switch { 0 => 14f, 1 => 32f, 2 => 55f, _ => 140f }) / cull.Zoom, midD = (q switch { 0 => 90f, 1 => 170f, 2 => 260f, _ => 700f }) / cull.Zoom;
        float farD = (q switch { 0 => 1000f, 1 => 1500f, 2 => 3000f, _ => 5500f }) / Math.Max(0.6f, cull.Zoom), shadowD = q switch { 0 => 45f, 1 => 110f, 2 => 220f, _ => 600f };
        for (int i = 0; i < cars.Length; i++)
        {
            ref readonly var c = ref cars[i]; int k = (int)c.Kind; ref readonly var inf = ref Infos[k];
            float d = c.Pos.DistanceTo(cameraPos); if (d > farD) continue;
            var z = c.Dir.Normalized(); var x = Vector3.Up.Cross(z).Normalized(); var y = z.Cross(x);
            float roll = c.Odometer / inf.WheelRadius; roll -= MathF.Floor(roll / MathF.Tau) * MathF.Tau;
            int fix = FixedPaint[k]; uint seed = (uint)(c.Paint * N + k + 1) * 2654435761u >> 24; // must not depend on the order of the list
            float bits = (int)c.Lights + (c.Highlight ? 32 : 0) + 64 * seed, id = (fix >= 0 ? fix : c.Paint % Paints.Length) + 64 * k;
            // Somebody who leaves on the spot thins out in a fine pattern. How far that has come travels with the wheels.
            if (c.Fade > 0) { _fade[k].Add(x, y, z, c.Pos, c.Steer, roll + 8 * MathF.Round(Math.Clamp(c.Fade, 0, 1) * 15), bits, id); if (d < 260f * Gfx.Reach) _contact.Add(x * (inf.Width * 1.16f), y, z * (inf.Length * 1.06f), c.Pos + y * 0.01f, 0.86f * (1 - c.Fade), 0.34f, 0, 0); continue; }
            float half = inf.Length * 0.5f; var mid = c.Pos + y * (inf.Height * 0.5f);
            if (cull.Sees(mid, half + 0.6f))
            {
                if (q >= 2 && d > DotD / cull.Zoom) _dot.Add(x, y, z, c.Pos, inf.Width, inf.Height, inf.Length, fix >= 0 ? fix : c.Paint % Paints.Length); else (d - half < nearD ? _near : d < midD ? _mid : _far)[k].Add(x, y, z, c.Pos, c.Steer, roll, bits, id);
                if (d < 260f * Gfx.Reach) _contact.Add(x * (inf.Width * 1.16f), y, z * (inf.Length * 1.06f), c.Pos + y * 0.01f, 0.86f, 0.34f, 0, 0);
            }
            if (d < shadowD + half) (d - half < 26f ? _shadow : _shadowFar)[k].Add(x, y, z, c.Pos, c.Steer, roll, bits, id + 1024);
            if (night > 0.15f && (c.Lights & (CarLights.Head | CarLights.Brake)) != 0)
            {
                _glow.Add(x, y, z, c.Pos, inf.LampX, inf.HeadY, half - 0.06f, (int)c.Lights + 64 * (int)(inf.TailY * 100));
                if (q > 0 && d < 320f && (c.Lights & CarLights.Head) != 0) _pool.Add(x * 8f, y, z * 14f, c.Pos + z * (half + 6.8f) + y * 0.03f, 0, 0, 0, 0);
            }
        }
        for (int i = 0; i < N; i++) { _near[i].End(); _mid[i].End(); _far[i].End(); _shadow[i].End(); _shadowFar[i].End(); _fade[i].End(); }
        _contact.End(); _pool.End(); _glow.End(); _dot.End();
    }
}
