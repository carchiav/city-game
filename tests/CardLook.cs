using System;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Card pictures of some looks into a folder of their own: --looks SgEncinitas,LmSalk --out folder. The same size and light as UniqueBake, but signs are seen from the street, so that their words can be read. Never writes into the assets.</summary>
public partial class CardLook : Node
{
    SubViewport _v; Camera3D _cam; MeshInstance3D _m; SpecialDef[] _l; int _i = -1, _wait; string _dir;
    public override void _Ready()
    {
        BuildingFactory.Init(); _dir = ShotRig.Arg("out", ""); if (_dir == "" || System.IO.Path.GetFullPath(_dir).Contains("assets")) { GD.Print("needs --out, not in the assets"); GetTree().Quit(); return; } System.IO.Directory.CreateDirectory(_dir); _l = ShotRig.Arg("looks", "") is { Length: > 0 } w ? w.Split(',').Select(x => Special.Of(Enum.Parse<Look>(x))).ToArray() : Special.Tray(Special.Signs).ToArray(); RenderingServer.GlobalShaderParameterSet("night", 0f); Gfx.Night = 0;
        _v = new SubViewport { Size = new Vector2I(832, 496), TransparentBg = true, OwnWorld3D = true, Msaa3D = Viewport.Msaa.Msaa8X, RenderTargetUpdateMode = SubViewport.UpdateMode.Always }; AddChild(_v);
        _v.AddChild(new WorldEnvironment { Environment = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color(0, 0, 0, 0), AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color(0.72f, 0.8f, 0.92f), AmbientLightEnergy = 0.9f, TonemapMode = Godot.Environment.ToneMapper.Aces, TonemapWhite = 6 } });
        var sun = new DirectionalLight3D { LightEnergy = 1.8f, LightColor = new Color(1, 0.95f, 0.87f), ShadowEnabled = true, DirectionalShadowMaxDistance = 700 }; _v.AddChild(sun); sun.RotationDegrees = new Vector3(-40, 42, 0); _cam = new Camera3D { Fov = 24, Near = 1, Far = 3000 }; _v.AddChild(_cam); _m = new MeshInstance3D(); _v.AddChild(_m);
    }
    /// <summary>The model without the foundation that reaches into the ground.</summary>
    static ArrayMesh Above(ArrayMesh m)
    {
        var o = new ArrayMesh(); for (int i = 0; i < m.GetSurfaceCount(); i++) { var a = m.SurfaceGetArrays(i); var v = a[(int)Mesh.ArrayType.Vertex].AsVector3Array(); var x = a[(int)Mesh.ArrayType.Index].AsInt32Array(); var keep = new System.Collections.Generic.List<int>(); for (int k = 0; k < x.Length; k += 3) if (v[x[k]].Y > -0.4f && v[x[k + 1]].Y > -0.4f && v[x[k + 2]].Y > -0.4f) { keep.Add(x[k]); keep.Add(x[k + 1]); keep.Add(x[k + 2]); } a[(int)Mesh.ArrayType.Index] = keep.ToArray(); o.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a, null, null, m.SurfaceGetFormat(i)); o.SurfaceSetMaterial(o.GetSurfaceCount() - 1, m.SurfaceGetMaterial(i)); } return o;
    }
    public override void _Process(double delta)
    {
        if (DisplayServer.GetName() == "headless") { GD.Print("needs a window"); GetTree().Quit(); return; }
        if (_i >= 0 && ++_wait < 6) return; if (_i >= 0) { var img = _v.GetTexture().GetImage(); img.Convert(Image.Format.Rgba8); var used = img.GetUsedRect(); float k = Math.Min(200f / used.Size.X, 116f / used.Size.Y); var cut = img.GetRegion(used); cut.Resize(Math.Max(1, (int)(used.Size.X * k)), Math.Max(1, (int)(used.Size.Y * k)), Image.Interpolation.Lanczos); cut.SavePng(System.IO.Path.Combine(_dir, _l[_i].Look + ".png")); }
        if (++_i >= _l.Length) { GD.Print($"[bake] {_l.Length} pictures in {_dir}"); GetTree().Quit(); return; } _wait = 0; var d = _l[_i]; if (d.Street) { var (mesh, _, high) = BuildingFactory.Sign(d.Look, new SignRoad(6.2f, 9, 2, d.Many ? "MY STREET" : "")); _m.Mesh = Above(mesh); _m.CustomAabb = new Aabb(new Vector3(-200, -10, -200), new Vector3(400, 400, 400)); var mid = new Vector3(0, high * 0.5f, 0); _cam.Position = mid + new Vector3(-0.2f, -0.02f, 1).Normalized() * 46; _cam.LookAt(mid, Vector3.Up); return; } var s = new BuildingSpec(d.Look, (byte)d.W, (byte)d.D, 4, 2, 0); var m = BuildingFactory.GetNow(s); _m.Mesh = Above(m.Near); _m.CustomAabb = new Aabb(new Vector3(-200, -10, -200), new Vector3(400, 400, 400));
        float wide = MathF.Max(d.W, d.D) * 8, r = MathF.Sqrt(wide * wide * 0.5f + m.Height * m.Height * 0.3f), away = r / MathF.Tan(Mathf.DegToRad(12)) * 1.02f; var at = new Vector3(0, m.Height * 0.46f, 0); _cam.Position = at + new Vector3(-0.5f, 0.42f, 1).Normalized() * away; _cam.LookAt(at, Vector3.Up);
    }
}