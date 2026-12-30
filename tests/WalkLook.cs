using System;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Pictures of one building from many places, as a person would walk around it. --look LmLeucadian --out folder --shots "name:ex,ey,ez:tx,ty,tz[:opening angle][:night][:far];..." in lot space: x to the right of somebody who looks at the front from the street is minus, z towards the street, y up. --seed n for another version.</summary>
public partial class WalkLook : Node
{
    readonly record struct Shot(string Name, Vector3 Eye, Vector3 To, float Fov, bool Night, bool Far);
    Shot[] _s; SubViewport _v; Camera3D _cam; MeshInstance3D _m; DirectionalLight3D _sun; Godot.Environment _env; BuildingModel _b; int _i = -1, _wait; string _dir;
    public override void _Ready()
    {
        static float F(string t) => float.Parse(t, System.Globalization.CultureInfo.InvariantCulture); static Vector3 V(string t) { var q = t.Split(','); return new(F(q[0]), F(q[1]), F(q[2])); }
        BuildingFactory.Init(); _dir = ShotRig.Arg("out"); System.IO.Directory.CreateDirectory(_dir); _s = ShotRig.Arg("shots").Split(';').Select(t => { var q = t.Split(':'); return new Shot(q[0], V(q[1]), V(q[2]), q.Length > 3 && float.TryParse(q[3], out float f) ? f : 45, q.Contains("night"), q.Contains("far")); }).ToArray();
        _v = new SubViewport { Size = new Vector2I(1280, 760), OwnWorld3D = true, Msaa3D = Viewport.Msaa.Msaa4X, RenderTargetUpdateMode = SubViewport.UpdateMode.Always }; AddChild(_v); _env = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color(0.72f, 0.8f, 0.92f), TonemapMode = Godot.Environment.ToneMapper.Aces, TonemapWhite = 6 }; _v.AddChild(new WorldEnvironment { Environment = _env });
        _sun = new DirectionalLight3D { LightColor = new Color(1, 0.95f, 0.87f), ShadowEnabled = true, DirectionalShadowMaxDistance = 900 }; _v.AddChild(_sun); _sun.RotationDegrees = new Vector3(-42, F(ShotRig.Arg("sun", "48")), 0); _cam = new Camera3D { Near = 0.2f, Far = 6000 }; _v.AddChild(_cam);
        var d = Special.Of(Enum.Parse<Look>(ShotRig.Arg("look"))); var t0 = System.Diagnostics.Stopwatch.StartNew(); _b = BuildingFactory.GetNow(new BuildingSpec(d.Look, (byte)d.W, (byte)d.D, 4, 2, int.Parse(ShotRig.Arg("seed", "0")))); int Tri(ArrayMesh a) => a == null ? 0 : Enumerable.Range(0, a.GetSurfaceCount()).Sum(k => a.SurfaceGetArrayIndexLen(k) / 3); GD.Print($"{d.Look}: {_b.Height:0} m, {Tri(_b.Near):N0} triangles near, {Tri(_b.Far):N0} far, {t0.ElapsedMilliseconds} ms");
        _m = new MeshInstance3D { CustomAabb = new Aabb(new Vector3(-400, -40, -400), new Vector3(800, 500, 800)) }; _v.AddChild(_m); float low = F(ShotRig.Arg("ground", "-0.15")); _v.AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(3000, 3000) }, Position = new Vector3(0, low, 0), MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.48f, 0.50f, 0.36f), Roughness = 0.6f } });
    }
    public override void _Process(double delta)
    {
        if (_i >= 0 && ++_wait < 5) return; if (_i >= 0) _v.GetTexture().GetImage().SaveJpg(System.IO.Path.Combine(_dir, _s[_i].Name + ".jpg"), 0.9f); if (++_i >= _s.Length) { GD.Print($"[walk] done, {_s.Length} pictures"); GetTree().Quit(); return; }
        _wait = 0; var s = _s[_i]; RenderingServer.GlobalShaderParameterSet("night", s.Night ? 1f : 0f); Gfx.Night = s.Night ? 1 : 0; _sun.LightEnergy = s.Night ? 0.06f : 1.7f; _env.AmbientLightEnergy = s.Night ? 0.12f : 0.8f; _env.BackgroundColor = s.Night ? new Color(0.03f, 0.04f, 0.08f) : new Color(0.62f, 0.74f, 0.86f);
        _m.Mesh = s.Far ? _b.Far : _b.Near; _cam.Fov = s.Fov; _cam.Position = s.Eye; _cam.LookAt(s.To, MathF.Abs((s.To - s.Eye).Normalized().Y) > 0.99f ? Vector3.Forward : Vector3.Up);
    }
}
