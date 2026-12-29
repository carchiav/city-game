using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Pictures of any building, from the front (upper row) and from behind (lower row), three to a sheet. --looks House,WalkUp:w:d:stage:wealth:variant:glass --out folder [--name x] [--far 1] [--near 1.3] [--up 0.5]. Needs a window.</summary>
public partial class ModelLook : Node
{
	const int W = 620, H = 440; SubViewport _v; Camera3D _cam; MeshInstance3D _m; readonly List<BuildingSpec> _l = new(); int _i = -1, _wait; string _dir, _name; Image _sheet; float _near, _up;
	public override void _Ready()
	{
		BuildingFactory.Init(); _dir = ShotRig.Arg("out"); _name = ShotRig.Arg("name", "sheet"); _near = float.Parse(ShotRig.Arg("near", "1"), System.Globalization.CultureInfo.InvariantCulture); _up = float.Parse(ShotRig.Arg("up", "0.5"), System.Globalization.CultureInfo.InvariantCulture); System.IO.Directory.CreateDirectory(_dir); RenderingServer.GlobalShaderParameterSet("night", 0f); Gfx.Night = 0;
		foreach (var t in ShotRig.Arg("looks", "House").Split(',')) { var q = t.Split(':'); var l = Enum.Parse<Look>(q[0]); var (w0, w1, d0, d1) = BuildingFactory.SizeRange(l); int N(int i, int d) => q.Length > i && q[i] != "" ? int.Parse(q[i]) : d; int v = N(5, 0) % BuildingFactory.Variants(l), s = 0; while (BuildingFactory.VariantOf(l, s) != v) s++; _l.Add(new BuildingSpec(l, (byte)N(1, (w0 + w1) / 2), (byte)N(2, (d0 + d1) / 2), (byte)N(3, 3), (byte)N(4, 2), s, 0, (byte)N(6, 0))); }
		_v = new SubViewport { Size = new Vector2I(W, H), OwnWorld3D = true, Msaa3D = Viewport.Msaa.Msaa4X, RenderTargetUpdateMode = SubViewport.UpdateMode.Always }; AddChild(_v);
		_v.AddChild(new WorldEnvironment { Environment = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color(0.62f, 0.74f, 0.86f), AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color(0.72f, 0.8f, 0.92f), AmbientLightEnergy = 0.8f, TonemapMode = Godot.Environment.ToneMapper.Aces, TonemapWhite = 6 } });
		var sun = new DirectionalLight3D { LightEnergy = 1.7f, LightColor = new Color(1, 0.95f, 0.87f), ShadowEnabled = true, DirectionalShadowMaxDistance = 900 }; _v.AddChild(sun); sun.RotationDegrees = new Vector3(-42, 60, 0); _cam = new Camera3D { Fov = 26, Near = 1, Far = 6000 }; _v.AddChild(_cam); _m = new MeshInstance3D(); _v.AddChild(_m); var g = new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(3000, 3000) }, Position = new Vector3(0, -0.15f, 0), MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.48f, 0.50f, 0.36f), Roughness = 0.8f } }; _v.AddChild(g);
	}
	public override void _Process(double delta)
	{
		if (_i >= 0 && ++_wait < 5) return;
		if (_i >= 0) { int k = _i / 2 % 3, row = _i % 2; if (_i % 6 == 0) _sheet = Image.CreateEmpty(W * Math.Min(3, _l.Count - _i / 2), H * 2, false, Image.Format.Rgb8); var im = _v.GetTexture().GetImage(); im.Convert(Image.Format.Rgb8); _sheet.BlitRect(im, new Rect2I(0, 0, W, H), new Vector2I(k * W, row * H)); if (_i % 6 == 5 || _i == _l.Count * 2 - 1) _sheet.SaveJpg(System.IO.Path.Combine(_dir, $"{_name}{_i / 6}.jpg"), 0.88f); }
		if (++_i >= _l.Count * 2) { GetTree().Quit(); return; }
		_wait = 0; var s = _l[_i / 2]; var m = BuildingFactory.GetNow(s); int T(ArrayMesh a) => a == null ? 0 : Enumerable.Range(0, a.GetSurfaceCount()).Sum(k => a.SurfaceGetArrayIndexLen(k) / 3); if (_i % 2 == 0) GD.Print($"{s.Look} {s.WidthCells}x{s.DepthCells} st{s.Stage} w{s.Wealth}: {m.Height:0} m, {T(m.Near):N0} near, {T(m.Far):N0} far");
		_m.Mesh = ShotRig.Arg("far", "0") == "1" ? m.Far : m.Near; _m.CustomAabb = new Aabb(new Vector3(-400, -20, -400), new Vector3(800, 500, 800)); float w = MathF.Max(s.WidthCells, s.DepthCells) * 8, r = MathF.Sqrt(w * w * 0.30f + m.Height * m.Height * 0.28f), away = r / MathF.Tan(Mathf.DegToRad(13)) * 0.92f / _near; var at = new Vector3(0, m.Height * 0.36f, 0); bool back = _i % 2 == 1; _cam.Position = at + new Vector3(back ? -0.5f : 0.5f, _up, back ? -1 : 1).Normalized() * away; _cam.LookAt(at, Vector3.Up);
	}
}
