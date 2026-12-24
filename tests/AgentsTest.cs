using System;
using System.Collections.Generic;
using Godot;

namespace CityGame;

/// <summary>Visual test for people and vehicles. Args: --out DIR --set people|cars|street|checks|all, --kinds 0,1,.. (cars), --close 1 (cars).</summary>
public partial class AgentsTest : Node3D
{
    PedRenderer _peds; VehicleRenderer _cars; Camera3D _cam; VehicleInst[] _c = Array.Empty<VehicleInst>(); DirectionalLight3D _sun; WorldEnvironment _env;
    PedInst[] _p = Array.Empty<PedInst>(); 
    int _frames; long _bytes, _ticks; // cost of SetFrame since the last change of scene
    public override void _Ready()
    {
        var sky = new ProceduralSkyMaterial
        {
            SkyTopColor = new Color(0.20f, 0.38f, 0.68f), SkyHorizonColor = new Color(0.72f, 0.80f, 0.88f),
            GroundBottomColor = new Color(0.12f, 0.12f, 0.12f), GroundHorizonColor = new Color(0.45f, 0.45f, 0.44f), SkyCurve = 0.12f, GroundCurve = 0.05f,
        };
        _env = new WorldEnvironment
        {
            Environment = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Sky, Sky = new Sky { SkyMaterial = sky, ProcessMode = Sky.ProcessModeEnum.Quality },
                AmbientLightSource = Godot.Environment.AmbientSource.Sky, TonemapMode = Godot.Environment.ToneMapper.Aces, TonemapWhite = 6f, TonemapExposure = 0.95f,
                GlowEnabled = true, GlowIntensity = 0.35f, GlowHdrThreshold = 1.2f,
            },
        };
        AddChild(_env);
        _sun = new DirectionalLight3D
        {
            ShadowEnabled = true, LightEnergy = 1.35f, LightColor = new Color(1f, 0.955f, 0.88f), DirectionalShadowMaxDistance = 160, RotationDegrees = new Vector3(-48, 38, 0),
            DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel4Splits, ShadowBias = 0.03f, ShadowNormalBias = 1.2f, LightAngularDistance = 0.5f,
        };
        AddChild(_sun);
        var ground = new StandardMaterial3D { Uv1Scale = new Vector3(100, 100, 1), RoughnessTexture = Tex("rough"), AlbedoTexture = Tex("color"), NormalEnabled = true, NormalTexture = Tex("normal"), TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic, AlbedoColor = new Color(0.85f, 0.85f, 0.85f) };
        AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(400, 400) }, MaterialOverride = ground });
        _peds = new PedRenderer(); AddChild(_peds); _cars = new VehicleRenderer(); AddChild(_cars);
        _cam = new Camera3D { Fov = 40, Near = 0.05f, Far = 4000 }; AddChild(_cam); _cam.MakeCurrent();

        var shots = new List<ShotRig.Shot>(); string set = ShotRig.Arg("set", "people");
        if (set is "people" or "all") PeopleShots(shots);
        if (set is "cars" or "all") CarShots(shots);
        if (set is "street" or "all") StreetShots(shots);
        if (set is "checks" or "all") CheckShots(shots);
        AddChild(new ShotRig(_cam, shots, ShotRig.Arg("out", "user://shots")));
    }

    static ImageTexture Tex(string n)
    {
        var img = GD.Load<Texture2D>($"res://assets/textures/asphalt_a/{n}.jpg").GetImage();
        if (img.IsCompressed()) img.Decompress(); img.GenerateMipmaps();
        return ImageTexture.CreateFromImage(img);
    }

    static PedInst Ped(int avatar, Vector3 pos, float yaw, PedAnim anim, float phase, byte tint = 0) => new()
    { Avatar = (byte)avatar, Pos = pos, Dir = new Vector3(MathF.Sin(yaw), 0, MathF.Cos(yaw)), Anim = anim, Phase = phase, Tint = tint, Scale = 1 };

    static VehicleInst Car(VehicleKind k, Vector3 pos, float yaw, int paint, float steer = 0, CarLights l = CarLights.None) => new()
    { Kind = k, Pos = pos, Dir = new Vector3(MathF.Sin(yaw), 0, MathF.Cos(yaw)), Paint = (byte)paint, Steer = steer, Odometer = 3.3f, Lights = l };

    // Four views of each kind: front three-quarter, rear three-quarter, side and front.
    void CarShots(List<ShotRig.Shot> s)
    {
        string kinds = ShotRig.Arg("kinds", "0,1,2,3,4,5,6,7,8,9,10,11,12,13"); int[] paints = { 11, 0, 8, 6, 0, 0, 0, 0, 11, 0, 0, 0, 0, 17 };
        foreach (var ks in kinds.Split((char)44))
        {
            int i = int.Parse(ks); var k = (VehicleKind)i; var inf = VehicleRenderer.Info(k); float d = Math.Max(inf.Length * 1.12f, inf.Height * 1.9f), h = inf.Height;
            void One(string n, Vector3 from, Vector3 to, float fov, CarLights l = CarLights.None) => s.Add(new($"car{i:00}_{n}", from, to, fov, () => _c = new[] { Car(k, Vector3.Zero, n == "rear" ? MathF.PI : 0, paints[i], n == "front" ? 0.4f : 0, l) }));
            var c = new Vector3(0, h * 0.46f, 0);
            One("front", new Vector3(d * 0.62f, h * 0.95f, d * 0.95f), c, 38); One("rear", new Vector3(d * 0.62f, h * 1.05f, d * 0.95f), c, 38, CarLights.Brake | CarLights.Head);
            One("side", new Vector3(d * 1.35f, h * 0.6f, 0), c, 34); One("nose", new Vector3(0.4f, h * 0.75f, d * 1.15f), c, 30);
            if (ShotRig.Arg("close") != "") One("close", new Vector3(inf.Width * 0.5f + 1.7f, 1.45f, inf.Length * 0.5f + 0.5f), new Vector3(0.45f, 0.72f, inf.Length * 0.5f - 1.3f), 46);
        }
    }

    /// <summary>300 vehicles and 400 people on three parallel streets, about 260 m long.</summary>
    (VehicleInst[], PedInst[]) Crowd(bool night)
    {
        var r = new Random(7); var c = new VehicleInst[300]; var p = new PedInst[400];
        int[] mix = { 0, 0, 0, 0, 0, 1, 1, 1, 1, 2, 2, 2, 2, 2, 3, 3, 3, 4, 4, 5, 5, 6, 7, 8, 9, 10, 11, 12, 13 };
        for (int street = 0, i = 0; street < 3; street++) for (int lane = 0; lane < 4; lane++)
            {
                float z = -130 + (float)r.NextDouble() * 8, x = street * 60 - 60 + (lane - 1.5f) * 3.4f; bool up = lane >= 2;
                for (int n = 0; n < 25; n++, i++)
                {
                    var k = (VehicleKind)mix[r.Next(mix.Length)]; float len = VehicleRenderer.Info(k).Length; z += len / 2 + 1.5f + (float)r.NextDouble() * 5;
                    var l = night ? CarLights.Head : CarLights.None; if (r.Next(4) == 0) l |= CarLights.Brake; if (r.Next(8) == 0) l |= r.Next(2) == 0 ? CarLights.Left : CarLights.Right; if (k is VehicleKind.Police or VehicleKind.Ambulance or VehicleKind.FireEngine) l |= CarLights.Beacon;
                    c[i] = Car(k, new Vector3(x, 0, z), up ? 0 : MathF.PI, VehicleRenderer.RandomPaint(r), 0, l); c[i].Odometer = (float)r.NextDouble() * 9; z += len / 2;
                }
            }
        for (int i = 0; i < p.Length; i++)
        {
            float x = r.Next(3) * 60 - 60 + (r.Next(2) == 0 ? -1 : 1) * (9.2f + (float)r.NextDouble() * 2.2f); int a = r.Next(7);
            p[i] = Ped(r.Next(18), new Vector3(x, 0, -130 + (float)r.NextDouble() * 260), r.Next(2) * MathF.PI + (float)(r.NextDouble() - 0.5) * 0.3f, a < 3 ? PedAnim.Walk : a < 5 ? PedAnim.WalkFast : a == 5 ? PedAnim.Idle : PedAnim.Phone, (float)r.NextDouble() * 5, (byte)r.Next(256));
            p[i].Scale = 0.94f + (float)r.NextDouble() * 0.12f;
        }
        return (c, p);
    }

    void SetNight(bool on)
    {
        Gfx.Night = on ? 1 : 0; RenderingServer.GlobalShaderParameterSet("night", Gfx.Night); _sun.LightEnergy = on ? 0.06f : 1.35f; _sun.LightColor = on ? new Color(0.6f, 0.7f, 1f) : new Color(1f, 0.955f, 0.88f);
        var sky = (ProceduralSkyMaterial)_env.Environment.Sky.SkyMaterial; sky.EnergyMultiplier = on ? 0.12f : 1;
    }

    void StreetShots(List<ShotRig.Shot> s)
    {
        var day = Crowd(false); var dark = Crowd(true); var none = (Array.Empty<VehicleInst>(), Array.Empty<PedInst>());
        void One(string n, Vector3 a, Vector3 b, float fov = 50)
        {
            s.Add(new("empty_" + n, a, b, fov, () => { SetNight(false); (_c, _p) = none; }));
            s.Add(new("street_" + n, a, b, fov, () => { SetNight(false); (_c, _p) = day; _frames = 0; }));
            s.Add(new("night_" + n, a, b, fov, () => { SetNight(true); (_c, _p) = dark; }));
        }
        One("walk", new Vector3(9.6f, 1.75f, 26), new Vector3(2.5f, 1.0f, 8)); One("low", new Vector3(14, 7, 60), new Vector3(0, 0, 20)); One("high", new Vector3(60, 55, 130), new Vector3(0, 0, 0)); One("far", new Vector3(260, 190, 420), new Vector3(0, 0, 0), 40);
        foreach (var g in new[] { GfxPreset.Low, GfxPreset.High, GfxPreset.Ultra }) s.Add(new("preset_" + g, new Vector3(14, 7, 60), new Vector3(0, 0, 20), 50, () => { SetNight(false); Gfx.Set(g); (_c, _p) = day; }));
    }

    // Selection glow, the faded look under data maps, all lamp states, and the two reduced car meshes seen up close.
    void CheckShots(List<ShotRig.Shot> s)
    {
        void Pair(string n, Action before) => s.Add(new(n, new Vector3(1.5f, 2.0f, 9.5f), new Vector3(0.4f, 0.9f, 0), 42, () =>
        {
            before(); _c = new[] { Car(VehicleKind.Sedan, new Vector3(-1.6f, 0, 0), 0.5f, 4), Car(VehicleKind.Taxi, new Vector3(2.4f, 0, -2.5f), 0.4f, 0) }; _p = new[] { Ped(4, new Vector3(1.2f, 0, 3), 0.3f, PedAnim.Walk, 0.3f), Ped(9, new Vector3(2.4f, 0, 2.6f), 0.2f, PedAnim.Idle, 0.3f) };
            _c[0].Highlight = _p[0].Highlight = n == "highlight";
        }));
        Pair("highlight", () => SetNight(false)); Pair("dataview", () => RenderingServer.GlobalShaderParameterSet("data_view", 1f));
        foreach (bool rear in new[] { false, true })
            s.Add(new(rear ? "lamps_rear" : "lamps_front", new Vector3(0, 3.2f, 15), new Vector3(0, 0.9f, 0), 46, () =>
            {
                RenderingServer.GlobalShaderParameterSet("data_view", 0f); SetNight(true); _p = Array.Empty<PedInst>(); _c = new VehicleInst[5]; var k = new[] { VehicleKind.Sedan, VehicleKind.Police, VehicleKind.Bus, VehicleKind.FireEngine, VehicleKind.Suv };
                for (int i = 0; i < 5; i++) _c[i] = Car(k[i], new Vector3((i - 2) * 3.6f, 0, -VehicleRenderer.Info(k[i]).Length / 2), rear ? MathF.PI : 0, 1, 0, CarLights.Head | (i % 2 == 0 ? CarLights.Brake | CarLights.Left : CarLights.Beacon));
            }));
        s.Add(new("lod_mid", new Vector3(12, 3, 20), new Vector3(0, 1, 0), 50, () => { SetNight(false); Gfx.Set(GfxPreset.Low); Line(); })); s.Add(new("lod_far", new Vector3(50, 10, 84), new Vector3(0, 1, 0), 50, Line));
        void Line() { _c = new VehicleInst[6]; for (int i = 0; i < 6; i++) _c[i] = Car((VehicleKind)new[] { 0, 2, 3, 4, 5, 6 }[i], new Vector3((i % 3 - 1) * 3.2f, 0, i / 3 * -7), 0, 5 + i); }
    }

    void PeopleShots(List<ShotRig.Shot> s)
    {
        for (int row = 0; row < 3; row++)
        {
            int r0 = row;
            s.Add(new($"sheet_{row}", new Vector3(0, 1.35f, 6.4f), new Vector3(0, 0.92f, 0), 40, () =>
            {
                _p = new PedInst[6];
                for (int k = 0; k < 6; k++) _p[k] = Ped(r0 * 6 + k, new Vector3((k - 2.5f) * 1.1f, 0, 0), 0.55f, PedAnim.Walk, 0.1f + 0.17f * k);
            }));
        }
        s.Add(new("tints", new Vector3(0, 1.35f, 6.4f), new Vector3(0, 0.92f, 0), 40, () =>
        {
            _p = new PedInst[12];
            for (int k = 0; k < 12; k++) _p[k] = Ped(new[] { 8, 6, 12, 5, 4, 1 }[k % 6], new Vector3((k % 6 - 2.5f) * 1.1f, 0, k / 6 * -1.5f), 0.3f, k < 6 ? PedAnim.Idle : PedAnim.WalkFast, k * 0.2f, (byte)(k * 19 + 3));
        }));
        s.Add(new("runner", new Vector3(0.5f, 1.35f, 3.2f), new Vector3(0, 0.92f, 0), 36, () => _p = new[] { Ped(17, new Vector3(-0.6f, 0, 0), 0.5f, PedAnim.WalkFast, 0.15f), Ped(17, new Vector3(0.6f, 0, 0), 2.6f, PedAnim.WalkFast, 0.5f, 77) }));
        s.Add(new("face_f", new Vector3(0.25f, 1.62f, 1.1f), new Vector3(0, 1.52f, 0), 34, () => _p = new[] { Ped(8, Vector3.Zero, 0, PedAnim.Idle, 0.3f), Ped(11, new Vector3(-0.65f, 0, -0.5f), 0.1f, PedAnim.Idle, 0.3f) }));
        s.Add(new("phone", new Vector3(0.8f, 1.45f, 1.9f), new Vector3(0, 1.1f, 0), 40, () => _p = new[] { Ped(9, new Vector3(-0.4f, 0, 0), 0.4f, PedAnim.Phone, 1f), Ped(13, new Vector3(0.45f, 0, 0), 0.2f, PedAnim.Phone, 2f) }));
        for (int k = 0; k < 6; k++)
        {
            int k0 = k;
            s.Add(new($"stride_{k}", new Vector3(3.6f, 1.0f, 0), new Vector3(0, 0.9f, 0), 34, () => _p = new[] { Ped(11, new Vector3(0, 0, -0.7f), 0, PedAnim.Walk, k0 * 0.2f), Ped(9, new Vector3(0, 0, 0.7f), 0, PedAnim.WalkFast, k0 * 1.03f / 6) }));
        }
    }

    public override void _Process(double delta)
    {
        long a = GC.GetAllocatedBytesForCurrentThread(), t = System.Diagnostics.Stopwatch.GetTimestamp(); var eye = _cam.GlobalPosition;
        _peds.SetFrame(_p, eye); _cars.SetFrame(_c, eye);
        _bytes += GC.GetAllocatedBytesForCurrentThread() - a; _ticks += System.Diagnostics.Stopwatch.GetTimestamp() - t;
        if (++_frames == 1) _bytes = _ticks = 0; // the first frame grows the buffers
        if (_frames == 21 && _c.Length == 300) GD.Print($"[cpu] SetFrame, 300 vehicles and 400 people: {_ticks * 1000.0 / System.Diagnostics.Stopwatch.Frequency / 20:0.00} ms, {_bytes / 20} bytes allocated per frame");
    }
}
