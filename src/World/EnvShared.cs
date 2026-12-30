using System;
using Godot;

namespace CityGame;

/// <summary>Values shared by the terrain, water, sky and tree renderers: global shader uniforms and the tree-shade map.</summary>
public static class EnvShared
{
    static bool _ready;
    static ulong _frame = ulong.MaxValue;
    static Vector3 _region = new(-1, 0, 0);

    /// <summary>Seconds of animation time for wind, waves and clouds. Set Speed to 0 to freeze them.</summary>
    public static float Time { get; private set; }
    public static float Speed = 1;

    /// <summary>0 temperate, 1 Southern California: dry grass, sage scrub, sandstone, warmer light. Set it before the views are built.</summary>
    public static int Climate;
    /// <summary>1 where hills are strewn with granite boulders, and 1 where an open ocean breaks on the west side. Used with Climate 1.</summary>
    public static float Boulders, Surf;

    /// <summary>Sets the look for a map. MapGenerator.Generate calls it; call it yourself when a map comes from a save.</summary>
    public static void SetRegion(MapKind kind)
    {
        Climate = kind >= MapKind.SanDiegoCoast ? 1 : 0;
        Boulders = kind == MapKind.SanDiegoValley ? 1 : 0;
        Surf = kind is MapKind.SanDiegoCoast or MapKind.SanDiegoReal ? 1 : 0;
    }

    /// <summary>Shade under trees, one byte per height sample (same layout as HeightField.H). Filled by TreeView.</summary>
    public static byte[] Cover;
    /// <summary>The strip of land around the square, made by TerrainView. Its trees come from TreeView.</summary>
    public static Apron Around;
    public static event Action<Rect2I> CoverChanged;
    public static void NotifyCover(Rect2I r) => CoverChanged?.Invoke(r);

    public static ImageTexture NoScar;
    /// <summary>Registers the global uniforms that the env_ shaders use. Must run before those shaders are loaded.</summary>
    public static void EnsureGlobals() /* burned ground: DisasterView fills it */
    {
        if (_ready) { PushRegion(); return; }
        _ready = true;
        void Add(string name, RenderingServer.GlobalShaderParameterType type, Variant v)
        {
            if (!ProjectSettings.HasSetting("shader_globals/" + name)) RenderingServer.GlobalShaderParameterAdd(name, type, v);
        }
        Add("env_time", RenderingServer.GlobalShaderParameterType.Float, 0f);
        Add("env_cam", RenderingServer.GlobalShaderParameterType.Vec3, new Vector3(4096, 500, 4096));
        Add("env_sun_dir", RenderingServer.GlobalShaderParameterType.Vec3, new Vector3(0.4f, 0.8f, 0.4f).Normalized());
        Add("env_sun_col", RenderingServer.GlobalShaderParameterType.Vec3, new Vector3(1.6f, 1.5f, 1.3f));
        Add("env_zenith", RenderingServer.GlobalShaderParameterType.Vec3, new Vector3(0.11f, 0.29f, 0.68f));
        Add("env_horizon", RenderingServer.GlobalShaderParameterType.Vec3, new Vector3(0.62f, 0.78f, 0.95f));
        Add("env_region", RenderingServer.GlobalShaderParameterType.Vec3, Vector3.Zero);
        Add("scar_box", RenderingServer.GlobalShaderParameterType.Vec4, Vector4.Zero); var none = Image.CreateEmpty(1, 1, false, Image.Format.Rg8); NoScar = ImageTexture.CreateFromImage(none); Add("scar_tex", RenderingServer.GlobalShaderParameterType.Sampler2D, NoScar);
        Add("map_dims", RenderingServer.GlobalShaderParameterType.Vec4, new Vector4(8192, 128, 16, 0));
        PushRegion();
    }

    /// <summary>Hands the region to the shaders. Generate may run on another thread, so this waits for the next call from the main one.</summary>
    static void PushRegion()
    {
        var r = new Vector3(Climate, Boulders, Surf); if (r == _region) return;
        _region = r; RenderingServer.GlobalShaderParameterSet("env_region", r);
    }

    public static ShaderMaterial Material(string shader)
    {
        EnsureGlobals();
        return new ShaderMaterial { Shader = GD.Load<Shader>($"res://shaders/{shader}.gdshader") };
    }

    /// <summary>Called by every environment node each frame; only the first call does something.</summary>
    public static void Tick(Node node, double delta)
    {
        ulong f = Engine.GetProcessFrames();
        if (f == _frame) return;
        _frame = f;
        PushRegion();
        Time = (Time + (float)delta * Speed) % 100000f;
        RenderingServer.GlobalShaderParameterSet("env_time", Time);
        if (node.GetViewport()?.GetCamera3D() is { } cam) RenderingServer.GlobalShaderParameterSet("env_cam", cam.GlobalPosition);
    }
}