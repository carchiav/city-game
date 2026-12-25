using Godot;

namespace CityGame;

/// <summary>The water surface at y = 0, one sheet that reaches the horizon. Colour, shore and foam come from the bed height.</summary>
public partial class WaterView : Node3D
{
    const float Reach = 24000;
    ShaderMaterial _mat;
    TerrainView _terrain;

    /// <summary>Uses the height texture of the TerrainView in the same scene, so call it after TerrainView.Init.</summary>
    public void Init(HeightField hf)
    {
        ProcessPriority = 1000;
        _terrain = FindTerrain(GetTree().Root);
        _mat = EnvShared.Material("env_water");
        _mat.SetShaderParameter("ripple_tex", GD.Load<Texture2D>("res://assets/env/ripple_normal.res"));
        if (EnvShared.Surf > 0) // the Pacific: clear blue-green over the sand, deep blue outside
        {
            _mat.SetShaderParameter("shallow_col", new Color(0.29f, 0.52f, 0.50f)); _mat.SetShaderParameter("deep_col", new Color(0.020f, 0.135f, 0.245f));
        }
        if (_terrain != null) { _mat.SetShaderParameter("height_tex", _terrain.HeightTexture); _mat.SetShaderParameter("far_tex", _terrain.FarBed); _mat.SetShaderParameter("far_box", _terrain.FarBox); }
        else GD.PushError("WaterView.Init needs an initialised TerrainView in the scene");
        var plane = new PlaneMesh { Size = Vector2.One * (W.Size + 2 * Reach + 6000), SubdivideWidth = 24, SubdivideDepth = 24, Material = _mat };
        AddChild(new MeshInstance3D { Mesh = plane, Position = new Vector3(W.Size / 2, W.Water, W.Size / 2), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        ApplyPreset();
        Gfx.Changed += ApplyPreset;
    }

    static TerrainView FindTerrain(Node n)
    {
        if (n is TerrainView { HeightTexture: not null } t) return t;
        foreach (var c in n.GetChildren()) if (FindTerrain(c) is { } r) return r;
        return null;
    }

    void ApplyPreset() => _mat.SetShaderParameter("detail", Gfx.Preset == GfxPreset.Low ? 0f : 1f);
    public override void _ExitTree()
    {
        if (_mat == null) return;
        Gfx.Changed -= ApplyPreset; _mat.Dispose(); _mat = null;
    }
    public override void _Process(double delta) => EnvShared.Tick(this, delta);
}