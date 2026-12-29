using System;
using Godot;

namespace CityGame;

/// <summary>
/// Sun, moon, sky, haze and tone mapping. Set TimeOfDay (0-24) whenever you like, every frame if needed;
/// call SetFocus each frame with the point the camera looks at so the shadow range follows the zoom.
/// </summary>
public partial class SkyRig : Node3D
{
    /// <summary>Colours at one sun height. Light is linear: sun and sky brightness are part of the colour.</summary>
    readonly record struct Key(float Elev, Color Zenith, Color Horizon, Color Sun, float Ambient, float Exposure);

    static readonly Key[] Keys =
    {
        new(-16, new(0.010f, 0.024f, 0.082f), new(0.034f, 0.056f, 0.125f), new(0.30f, 0.48f, 0.92f), 2.3f, 1.75f),
        new(-7,  new(0.025f, 0.044f, 0.135f), new(0.150f, 0.105f, 0.160f), new(0.17f, 0.24f, 0.42f), 3.0f, 1.80f),
        new(-2,  new(0.060f, 0.095f, 0.230f), new(0.560f, 0.270f, 0.170f), new(0.05f, 0.03f, 0.02f), 2.1f, 1.60f),
        new(3,   new(0.105f, 0.170f, 0.380f), new(0.900f, 0.480f, 0.240f), new(1.45f, 0.62f, 0.22f), 1.7f, 1.35f),
        new(10,  new(0.120f, 0.230f, 0.520f), new(0.780f, 0.600f, 0.440f), new(2.05f, 1.24f, 0.64f), 1.5f, 1.12f),
        new(24,  new(0.110f, 0.270f, 0.640f), new(0.600f, 0.720f, 0.860f), new(2.15f, 1.75f, 1.28f), 1.35f, 1.00f),
        new(60,  new(0.095f, 0.265f, 0.680f), new(0.540f, 0.720f, 0.920f), new(2.20f, 1.98f, 1.62f), 1.4f, 1.00f),
    };

    public DirectionalLight3D Sun { get; private set; }
    public Godot.Environment Env { get; private set; }
    /// <summary>Hour of the day, 0-24.</summary>
    public float TimeOfDay { get => _time; set => _time = ((value % 24) + 24) % 24; }
    /// <summary>Part of the sky covered by clouds, 0-1.</summary>
    public float CloudCover = 0.42f;

    /// <summary>Overall brightness, for a player setting.</summary>
    public float ExposureScale = 1;

    /// <summary>0 normal, 1 while a data map is shown: sets the data_view uniform and holds the exposure down for the pale materials.</summary>
    public float DataView { get => _dataView; set { if (value == _dataView) return; _dataView = value; RenderingServer.GlobalShaderParameterSet("data_view", value); _shownTime = 999; } }

    static bool Dry => EnvShared.Climate == 1;
    /// <summary>Southern California has about half the clouds.</summary>
    float Clouds => Dry ? CloudCover * 0.55f : CloudCover;

    int _shownClimate = -1; Vector3 _held; bool _heldMoon; internal static bool Hold, Plain;
    float _dataView, _time = 13, _shownElev = 999, _shownTime = 999, _shownCover = -1, _sinceRefresh = 9;
    ShaderMaterial _skyMat;
    int _refresh;
    bool _refreshPending = true, _quick;

    public override void _EnterTree()
    {
        if (Sun != null) return;
        ProcessPriority = 1000;
        _skyMat = EnvShared.Material("env_sky");
        _skyMat.SetShaderParameter("cloud_tex", GD.Load<Texture2D>("res://assets/env/cloud.res"));
        Env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = new Sky { SkyMaterial = _skyMat, RadianceSize = Sky.RadianceSizeEnum.Size128, ProcessMode = Sky.ProcessModeEnum.Incremental },
            AmbientLightSource = Godot.Environment.AmbientSource.Sky, AmbientLightSkyContribution = 1,
            ReflectedLightSource = Godot.Environment.ReflectionSource.Sky,
            TonemapMode = Godot.Environment.ToneMapper.Agx, TonemapAgxContrast = 1.42f,
            FogEnabled = true, FogMode = Godot.Environment.FogModeEnum.Exponential, FogSkyAffect = 0, FogAerialPerspective = 0,
            GlowEnabled = true, GlowIntensity = 0.55f, GlowBloom = 0.0f, GlowHdrThreshold = 1.25f, GlowBlendMode = Godot.Environment.GlowBlendModeEnum.Additive,
            AdjustmentEnabled = true, AdjustmentSaturation = 1.08f, AdjustmentContrast = 1.04f,
        };
        AddChild(new WorldEnvironment { Environment = Env });
        Sun = new DirectionalLight3D
        {
            ShadowEnabled = true, SkyMode = DirectionalLight3D.SkyModeEnum.LightOnly,
            DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel2Splits,
            DirectionalShadowFadeStart = 0.86f, DirectionalShadowBlendSplits = false,
            ShadowBias = 0.4f, ShadowNormalBias = 3f, LightAngularDistance = 0, DirectionalShadowPancakeSize = 0,
        };
        AddChild(Sun);
        SetFocus(new Vector3(W.Size / 2, 0, W.Size / 2), 600);
        Apply();
    }

    GfxPreset _biasFor = (GfxPreset)99; float _shape, _askedMax; Vector3 _anchor; double _mesh = 1;
    /// <summary>Fits the shadow range to the view: crisp near the street, wide from the air.</summary>
    public void SetFocus(Vector3 focus, float cameraDistance)
    {
        // Shadow edges are held still around this point while the sun moves. It stays put until the camera has gone some way.
        if (_anchor.DistanceSquaredTo(focus) > Math.Max(3600, cameraDistance * cameraDistance * 0.12f)) _anchor = focus;
        float d = Math.Clamp(cameraDistance, 10, 6000);
        float max = Math.Clamp(110 + d * 2.1f, 160, 6500);
        // steps of 6% keep shadow edges from crawling while zooming
        float step = MathF.Pow(1.06f, MathF.Round(MathF.Log(max) / MathF.Log(1.06f)));
        var cam = IsInsideTree() ? GetViewport().GetCamera3D() : null; var size = cam == null ? new Vector2(16, 9) : GetViewport().GetVisibleRect().Size; float tan = MathF.Tan(Mathf.DegToRad(cam?.Fov ?? 50) / 2), shape = tan * tan * (1 + size.X * size.X / Math.Max(1, size.Y * size.Y));
        if (MathF.Abs(step - _askedMax) < 0.5f && _biasFor == Gfx.Preset && MathF.Abs(shape - _shape) < 1e-5f) return; _biasFor = Gfx.Preset; _askedMax = step; _shape = shape;
        // from the air everything is far from the camera, so the first split must reach past the nearest ground
        float near = Math.Clamp(d * 0.75f / step, 0.05f, 0.5f);
        bool four = Sun.DirectionalShadowMode == DirectionalLight3D.ShadowMode.Parallel4Splits;
        FitSplits(cam?.Near ?? 0.1f, four ? new[] { MathF.Max(0.05f, near * 0.55f) * step, MathF.Max(0.16f, near * 1.15f) * step, MathF.Max(0.42f, near * 1.7f) * step, step } : new[] { MathF.Max(0.14f, near * 1.15f) * step, step });
        Sun.ShadowBias = Gfx.Preset switch { GfxPreset.Low => 0.7f, GfxPreset.Medium => 0.4f, GfxPreset.High => 0.25f, _ => 0.18f }; // too little and sunlit walls shade themselves in a flickering grid
    }

    /// <summary>
    /// The engine lays the shadow picture of every split on a grid that starts at the corner of the map. As the light turns, that grid would slip by
    /// a different odd bit each frame, and every shadow edge would shiver. So the splits are cut a little shorter or longer until the grid of the
    /// widest one is a whole number of times as coarse as each of the others; Aim then only moves the light by whole steps of it.
    /// </summary>
    void FitSplits(double near, float[] want)
    {
        int n = want.Length; double px = (Gfx.Preset switch { GfxPreset.Low => 2048, GfxPreset.Medium => 4096, GfxPreset.High => 8192, _ => 16384 }) / (n == 4 ? 2 : 1) - 2, t = _shape; bool over = Sun.DirectionalShadowBlendSplits; var cut = new double[n + 1]; cut[0] = near;
        double Round_(double a, double b) => Math.Sqrt((b - a) * (b - a) / 4 + b * b * t); double Reach(double a, double r) { double q = 0.25 + t; return (a / 2 + Math.Sqrt(Math.Max(0, a * a / 4 - 4 * q * (a * a / 4 - r * r)))) / (2 * q); } double From(int i, Func<int, double> at) => at(i == 0 || !over ? i : i - 1);
        _mesh = 4 * Round_(From(n - 1, i => i == 0 ? near : want[i - 1]), want[n - 1]) / px; if (_mesh < 0.6) _mesh *= 2;
        for (int i = 0; i < n; i++) { double a = From(i, x => cut[x]); int k = Math.Max(1, (int)Math.Round(_mesh * px / 4 / Round_(a, want[i]))); do cut[i + 1] = Reach(a, _mesh / k * px / 4); while (cut[i + 1] < cut[i] * 1.1 && --k > 0); }
        float At(int i) => (float)((cut[i] - near) / (cut[n] - near)); Sun.DirectionalShadowMaxDistance = (float)cut[n]; Sun.DirectionalShadowSplit1 = At(1); if (n == 4) { Sun.DirectionalShadowSplit2 = At(2); Sun.DirectionalShadowSplit3 = At(3); }
    }

    /// <summary>Turns the light, by a hair more or less than asked, so that the shadow grid lies the same way around the anchor as before.</summary>
    Basis Aim(Vector3 dir)
    {
        // Both long sides of the grid are measured from the corner of the map. Across, the anchor always lies at 0; up, at a whole number of steps.
        var plain = Basis.LookingAt(-dir, MathF.Abs(dir.Y) > 0.99f ? Vector3.Right : Vector3.Up); double px = _anchor.X, py = _anchor.Y, pz = _anchor.Z, far = Math.Sqrt(px * px + py * py + pz * pz); if (far < 200 || Plain) return plain; px /= far; py /= far; pz /= far;
        double c = px * dir.X + py * dir.Y + pz * dir.Z, qx = dir.X - c * px, qy = dir.Y - c * py, qz = dir.Z - c * pz, s = Math.Sqrt(qx * qx + qy * qy + qz * qz); if (s < 0.05) return plain; qx /= s; qy /= s; qz /= s;
        double up = Math.Round(far * s / _mesh) * _mesh / far; if (up < 1 && Math.Abs(up - s) < 1.5e-3 * Math.Abs(c)) { s = up; c = Math.Sign(c) * Math.Sqrt(1 - s * s); }
        var z = new Vector3((float)(px * c + qx * s), (float)(py * c + qy * s), (float)(pz * c + qz * s)); var x = new Vector3((float)(py * qz - pz * qy), (float)(pz * qx - px * qz), (float)(px * qy - py * qx)); return new Basis(x, z.Cross(x), z);
    }
    /// <summary>Height of the sun above the horizon in degrees for an hour of the day (long summer day, up from about 5:30 to 20:30).</summary>
    static float Elevation(float hour)
    {
        float a = (hour - 13) / 24 * MathF.Tau;
        const float lat = 0.68f, decl = 0.36f;
        return Mathf.RadToDeg(MathF.Asin(MathF.Sin(lat) * MathF.Sin(decl) + MathF.Cos(lat) * MathF.Cos(decl) * MathF.Cos(a)));
    }

    static Vector3 Direction(float elevDeg, float azimuth)
    {
        float e = Mathf.DegToRad(elevDeg);
        return new Vector3(MathF.Cos(e) * MathF.Sin(azimuth), MathF.Sin(e), MathF.Cos(e) * MathF.Cos(azimuth));
    }

    float _high; float Vivid => Mathf.Lerp(1.22f + 0.16f * _high, 0.82f, Gfx.Night);
    public override void _Process(double delta)
    { using var _lapse = City.Lapse("frame SkyRig");
        EnvShared.Tick(this, delta);
        _sinceRefresh += (float)delta;
        // seen from high up there is less thick air in between
        if (GetViewport().GetCamera3D() is { } cam) Env.FogDensity = Mathf.Lerp(Dry ? 0.000050f : 0.000040f, 0.000012f, EnvNoise.Smooth(150, 2400, cam.GlobalPosition.Y));
        // From high up a whole block is a few pixels, and their colours mix to gray: bring them out again.
        float high = GetViewport().GetCamera3D() is { } eye ? MathF.Round(EnvNoise.Smooth(350, 2600, eye.GlobalPosition.Y) * (1 - _dataView) * 50) / 50 : 0; if (high != _high) { _high = high; Env.AdjustmentSaturation = Vivid; Env.AdjustmentContrast = 1.06f + 0.10f * high; }
        if (MathF.Abs(_time - _shownTime) > (Hold ? 0.004f : 0.0002f) || Clouds != _shownCover || EnvShared.Climate != _shownClimate) Apply();
        if (_refreshPending && (_quick || _sinceRefresh > 0.6f))
        {
            _refreshPending = false; _sinceRefresh = 0; _refresh++;
            _skyMat.SetShaderParameter("refresh", (float)(_refresh % 1000)); // re-renders the reflection map
        }
    }

    void Apply()
    {
        _shownTime = _time; if (_shownClimate != EnvShared.Climate) { _shownClimate = EnvShared.Climate; _refreshPending = true; }
        float elev = Elevation(_time);
        int i = 1; while (i < Keys.Length - 1 && Keys[i].Elev < elev) i++;
        var a = Keys[i - 1]; var b = Keys[i];
        float t = EnvNoise.Smooth(a.Elev, b.Elev, elev);
        var zenith = a.Zenith.Lerp(b.Zenith, t); var horizon = a.Horizon.Lerp(b.Horizon, t); var sun = a.Sun.Lerp(b.Sun, t);
        float ambient = Mathf.Lerp(a.Ambient, b.Ambient, t), exposure = Mathf.Lerp(a.Exposure, b.Exposure, t);

        if (Dry) // a stronger, warmer sun, a deeper blue overhead and pale sea haze along the horizon
        {
            float day = EnvNoise.Smooth(4, 26, elev);
            sun *= new Color(1, 1, 1).Lerp(new Color(1.20f, 1.12f, 0.99f), day); zenith *= new Color(1, 1, 1).Lerp(new Color(0.86f, 0.96f, 1.03f), day);
            horizon *= new Color(1, 1, 1).Lerp(new Color(1.12f, 1.05f, 1.02f), day); ambient *= 1 - 0.10f * day; // clear air: a little less light in the shade, so walls and roofs stand out from each other
        }

        // east (+x) in the morning, south (+z) at noon, west in the evening; the moon stands high in the south-east
        bool moon = elev < -2.5f;
        var dir = moon ? Direction(47, 0.75f) : Direction(MathF.Max(elev, 1.2f), (13 - _time) / 24 * MathF.Tau * 1.12f);
        if (Hold) { if (_heldMoon != moon || _held.Dot(dir) < 0.99985f) { _held = dir; _heldMoon = moon; } dir = _held; }
        float power = moon ? EnvNoise.Smooth(-2.5f, -9, elev) : EnvNoise.Smooth(-2.5f, 1.5f, elev);
        sun *= power;

        float max = MathF.Max(MathF.Max(sun.R, sun.G), MathF.Max(sun.B, 0.0001f));
        Sun.LightColor = new Color(sun.R / max, sun.G / max, sun.B / max).LinearToSrgb();
        Sun.LightEnergy = max; Sun.Visible = power > 0.01f;
        Sun.Basis = Hold ? Basis.LookingAt(-dir, MathF.Abs(dir.Y) > 0.99f ? Vector3.Right : Vector3.Up) : Aim(dir);
        Env.TonemapExposure = exposure * ExposureScale * Mathf.Lerp(1, 0.42f, _dataView);
        // By day most of the light in the shade is what sunny ground and walls throw back, not the blue of the sky alone.
        var shade = horizon.Lerp(zenith, 0.5f); float soft = shade.R * 0.2126f + shade.G * 0.7152f + shade.B * 0.0722f; Env.AmbientLightColor = new Color(soft * 1.05f, soft, soft * 0.93f).LinearToSrgb();
        Env.AmbientLightEnergy = ambient; Env.AmbientLightSkyContribution = Mathf.Lerp(1, 0.25f, EnvNoise.Smooth(-3, 14, elev));
        Env.FogLightColor = horizon.Lerp(zenith, 0.38f).LinearToSrgb(); Env.FogLightEnergy = 0.9f; Env.FogSunScatter = moon ? 0.02f : 0.12f;

        float night = EnvNoise.Smooth(4.5f, -5f, elev);
        Gfx.Night = night; Env.AdjustmentSaturation = Vivid;
        RenderingServer.GlobalShaderParameterSet("night", night);
        RenderingServer.GlobalShaderParameterSet("env_sun_dir", dir);
        RenderingServer.GlobalShaderParameterSet("env_sun_col", new Vector3(sun.R, sun.G, sun.B));
        RenderingServer.GlobalShaderParameterSet("env_zenith", new Vector3(zenith.R, zenith.G, zenith.B));
        RenderingServer.GlobalShaderParameterSet("env_horizon", new Vector3(horizon.R, horizon.G, horizon.B));
        if (Clouds != _shownCover) { _shownCover = Clouds; _skyMat.SetShaderParameter("cover", Clouds); }
        // Around sunrise and sunset the light from the sky changes fast. Roofs face it, so every jump would show on them.
        _quick = !Hold && elev is > -11 and < 13; if (MathF.Abs(elev - _shownElev) > (_quick ? 0.01f : 0.4f))
        {
            if (MathF.Abs(elev - _shownElev) > 3) _sinceRefresh = 9; // a jump in time: do not wait
            _shownElev = elev; _refreshPending = true;
        }
    }
}