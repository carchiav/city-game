using System;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Pictures of single buildings, big enough to judge the drawing. --looks LmMidway,LmSalk (or all landmarks), --out folder, --near 1 closer. Also counts triangles.</summary>
public partial class LandmarkLook : Node
{
    SubViewport _v; Camera3D _cam; MeshInstance3D _m, _sea; Look[] _l; int[][] _as; int _i = -1, _wait; string _dir;
    public override void _Ready()
    {
        BuildingFactory.Init(); _dir = ShotRig.Arg("out"); System.IO.Directory.CreateDirectory(_dir); string w = ShotRig.Arg("looks", ""); _l = w == "" ? Special.All.Where(d => d.Group == Special.Landmarks).Select(d => d.Look).ToArray() : w.Split(',').Select(x => Enum.Parse<Look>(x.Split(':')[0])).ToArray(); /* Look:stage:cells wide:cells deep:seed, for those that come in many sizes */ if (w != "") _as = w.Split(',').Select(x => { var q = x.Split(':').Skip(1).Select(int.Parse).ToArray(); return q.Length < 4 ? null : q; }).ToArray(); RenderingServer.GlobalShaderParameterSet("night", 0f); Gfx.Night = 0;
        _v = new SubViewport { Size = new Vector2I(1280, 760), OwnWorld3D = true, Msaa3D = Viewport.Msaa.Msaa4X, RenderTargetUpdateMode = SubViewport.UpdateMode.Always }; AddChild(_v);
        _v.AddChild(new WorldEnvironment { Environment = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color(0.62f, 0.74f, 0.86f), AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color(0.72f, 0.8f, 0.92f), AmbientLightEnergy = 0.8f, TonemapMode = Godot.Environment.ToneMapper.Aces, TonemapWhite = 6 } });
        var sun = new DirectionalLight3D { LightEnergy = 1.7f, LightColor = new Color(1, 0.95f, 0.87f), ShadowEnabled = true, DirectionalShadowMaxDistance = 1200 }; _v.AddChild(sun); sun.RotationDegrees = new Vector3(-42, 48, 0); _cam = new Camera3D { Fov = 26, Near = 1, Far = 6000 }; _v.AddChild(_cam); _m = new MeshInstance3D(); _v.AddChild(_m); _sea = new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(3000, 3000) } }; _v.AddChild(_sea);
    }
    public override void _Process(double delta)
    {
        if (_i >= 0 && ++_wait < 6) return; if (_i >= 0) _v.GetTexture().GetImage().SavePng(System.IO.Path.Combine(_dir, _l[_i] + (_as?[_i] is { } o ? "-" + string.Join("-", o) : "") + ".png")); if (++_i >= _l.Length) { GD.Print($"[look] {_l.Length} pictures"); GetTree().Quit(); return; }
        _wait = 0; var d = Special.Of(_l[_i]); var s = new BuildingSpec(d.Look, (byte)d.W, (byte)d.D, 4, 2, 0); if (_as?[_i] is { } z) { s = new BuildingSpec(d.Look, (byte)z[1], (byte)z[2], (byte)z[0], 2, z[3]); d = d with { W = z[1], D = z[2] }; } var t = System.Diagnostics.Stopwatch.StartNew(); var m = BuildingFactory.GetNow(s); int Tri(ArrayMesh a) => a == null ? 0 : Enumerable.Range(0, a.GetSurfaceCount()).Sum(k => a.SurfaceGetArrayIndexLen(k) / 3); GD.Print($"{d.Look}: {m.Height:0} m, {Tri(m.Near):N0} triangles near, {Tri(m.Far):N0} far, {t.ElapsedMilliseconds} ms"); _m.Mesh = ShotRig.Arg("far", "0") == "1" ? m.Far : m.Near; _m.CustomAabb = new Aabb(new Vector3(-400, -20, -400), new Vector3(800, 500, 800));
        _sea.Position = new Vector3(0, d.Water ? -2.5f : -0.15f, 0); _sea.MaterialOverride = new StandardMaterial3D { AlbedoColor = d.Water ? new Color(0.16f, 0.33f, 0.40f) : new Color(0.48f, 0.50f, 0.36f), Roughness = 0.6f }; float near = float.Parse(ShotRig.Arg("near", "1")), wide = MathF.Max(d.W, d.D) * 8, r = MathF.Sqrt(wide * wide * 0.30f + m.Height * m.Height * 0.28f), away = r / MathF.Tan(Mathf.DegToRad(13)) * 0.92f / near; var at = new Vector3(float.Parse(ShotRig.Arg("atx", "0")), ShotRig.Arg("aty", "") is { Length: > 0 } ay ? float.Parse(ay) : m.Height * 0.38f, float.Parse(ShotRig.Arg("atz", "0"))); _cam.Position = at + new Vector3(float.Parse(ShotRig.Arg("side", "0.55")), float.Parse(ShotRig.Arg("up", "0.45")), ShotRig.Arg("back", "0") == "1" ? -1 : 1).Normalized() * away; _cam.LookAt(at, Vector3.Up); if (ShotRig.Arg("night", "0") == "1") { RenderingServer.GlobalShaderParameterSet("night", 1f); Gfx.Night = 1; foreach (var c in _v.GetChildren()) { if (c is DirectionalLight3D q) q.LightEnergy = 0.06f; if (c is WorldEnvironment e) { e.Environment.AmbientLightEnergy = 0.12f; e.Environment.BackgroundColor = new Color(0.03f, 0.04f, 0.08f); } } }
    }
}