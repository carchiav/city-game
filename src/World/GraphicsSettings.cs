using Godot;

namespace CityGame;

/// <summary>Turns a preset into engine settings. Low and Medium are for integrated graphics, High and Ultra for real cards.</summary>
public static class GraphicsSettings
{
    static Viewport _vp;

    /// <summary>
    /// Share of the window resolution to render at. Bigger windows get more pixels, but not in full proportion,
    /// so an integrated GPU still copes with a 1440p screen.
    /// </summary>
    static float RenderScale(GfxPreset preset, Vector2 size)
    {
        if (Gfx.Scale > 0) return Gfx.Scale;
        float at900 = preset switch { GfxPreset.Low => 0.55f, GfxPreset.Medium => 0.80f, _ => 1f };
        if (at900 >= 1) return 1;
        float ratio = Mathf.Max(size.X * size.Y, 1) / (1600f * 900f);
        return Mathf.Clamp(at900 * Mathf.Pow(ratio, -0.325f), 0.4f, 1f);
    }

    static void FitResolution()
    {
        if (!GodotObject.IsInstanceValid(_vp)) return;
        float scale = RenderScale(Gfx.Preset, _vp.GetVisibleRect().Size);
        _vp.Scaling3DMode = scale < 1 ? Viewport.Scaling3DModeEnum.Fsr : Viewport.Scaling3DModeEnum.Bilinear;
        _vp.Scaling3DScale = scale;
    }

    public static void Apply(GfxPreset preset, Viewport vp, SkyRig sky)
    {
        bool high = preset >= GfxPreset.High, ultra = preset == GfxPreset.Ultra;

        // resolution (kept up to date when the window is resized)
        if (_vp != vp)
        {
            if (GodotObject.IsInstanceValid(_vp)) _vp.SizeChanged -= FitResolution;
            _vp = vp; vp.SizeChanged += FitResolution;
        }
        vp.FsrSharpness = 1.3f; // sharper settings turn fine texture into a visible grid
        vp.TextureMipmapBias = 0;
        vp.UseTaa = false;
        vp.Msaa3D = ultra ? Viewport.Msaa.Msaa4X : high ? Viewport.Msaa.Msaa2X : Viewport.Msaa.Disabled;
        vp.ScreenSpaceAA = preset >= GfxPreset.Medium ? Viewport.ScreenSpaceAAEnum.Smaa : Viewport.ScreenSpaceAAEnum.Fxaa;
        vp.AnisotropicFilteringLevel = preset switch
        {
            GfxPreset.Low => Viewport.AnisotropicFiltering.Anisotropy2X, GfxPreset.Medium => Viewport.AnisotropicFiltering.Anisotropy4X,
            _ => Viewport.AnisotropicFiltering.Anisotropy16X,
        };
        vp.MeshLodThreshold = preset switch { GfxPreset.Low => 3f, GfxPreset.Medium => 1.8f, GfxPreset.High => 1f, _ => 0.5f };

        // shadows
        RenderingServer.DirectionalShadowAtlasSetSize(preset switch { GfxPreset.Low => 2048, GfxPreset.Medium => 4096, GfxPreset.High => 8192, _ => 16384 }, preset != GfxPreset.High);
        var q = preset switch
        {
            GfxPreset.Low => RenderingServer.ShadowQuality.SoftVeryLow, GfxPreset.Medium => RenderingServer.ShadowQuality.SoftLow,
            GfxPreset.High => RenderingServer.ShadowQuality.SoftMedium, _ => RenderingServer.ShadowQuality.SoftHigh,
        };
        RenderingServer.DirectionalSoftShadowFilterSetQuality(q);
        RenderingServer.PositionalSoftShadowFilterSetQuality(q);
        vp.PositionalShadowAtlasSize = high ? 4096 : 0;
        if (sky?.Sun != null)
        {
            sky.Sun.DirectionalShadowMode = high ? DirectionalLight3D.ShadowMode.Parallel4Splits : DirectionalLight3D.ShadowMode.Parallel2Splits;
            sky.Sun.DirectionalShadowBlendSplits = high;
            sky.Sun.LightAngularDistance = 0; // wide sun blur is dithered, and dither crawls
            sky.Sun.ShadowBlur = ultra ? 1.6f : 1;
        }

        // screen-space and volumetric effects
        if (sky?.Env is { } e)
        {
            e.GlowEnabled = preset != GfxPreset.Low;
            e.SsaoEnabled = high; e.SsaoRadius = 2.2f; e.SsaoIntensity = 2.0f; e.SsaoPower = 1.5f; e.SsaoLightAffect = 0.1f;
            RenderingServer.EnvironmentSetSsaoQuality(ultra ? RenderingServer.EnvironmentSsaoQuality.High : RenderingServer.EnvironmentSsaoQuality.Medium, !ultra, 0.5f, 2, 300, 900);
            e.SsilEnabled = ultra; e.SsrEnabled = high;
            e.SdfgiEnabled = false; // its cascades cannot follow a camera that zooms from the street to 3 km
            e.VolumetricFogEnabled = ultra;
            e.VolumetricFogDensity = 0.00012f; e.VolumetricFogLength = 700; e.VolumetricFogAnisotropy = 0.6f; e.VolumetricFogAmbientInject = 0.4f; e.VolumetricFogSkyAffect = 0;
        }
        if (Gfx.Preset != preset) Gfx.Set(preset); // setting it again would call back here for ever
        FitResolution();
    }
}