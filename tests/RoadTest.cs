using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Builds sample roads through the real planner and takes pictures of them.</summary>
public partial class RoadTest : Node3D
{
    readonly HeightField _hf = new(); readonly RoadNetwork _net = new(); RoadPlanner _plan;

    void Build(RoadKind k, float e0, float e1, params Curve2[] c)
    {
        var p = _plan.Plan(c.ToList(), RoadType.Of(k), e0, e1);
        if (!p.Ok) { GD.Print($"PLAN FAILED {k} {c[0].A}->{c[^1].B}: {p.Error}"); return; }
        var made = _plan.Build(p);
        RoadPlanner.Conform(_hf, _net, made, null);
    }
    static Vector2 P(float x, float z) => new(4000 + x, 4000 + z);
    void L(RoadKind k, float x0, float z0, float x1, float z1, float e0 = 0, float e1 = 0) => Build(k, e0, e1, Curve2.Line(P(x0, z0), P(x1, z1)));
    void B(RoadKind k, float x0, float z0, float dx, float dz, float x1, float z1, float turn)
    {
        var l = PathMaker.Bend(P(x0, z0), new Vector2(dx, dz).Normalized(), P(x1, z1), turn);
        if (l == null) { GD.Print("bend failed"); return; }
        Build(k, 0, 0, l.ToArray());
    }

    public override void _Ready()
    {
        for (int z = 0; z < W.HN; z++) for (int x = 0; x < W.HN; x++)
            _hf.H[z * W.HN + x] = 20 + 2.5f * MathF.Sin(x * 0.021f) * MathF.Cos(z * 0.017f) + (x * 4 > 4480 && x * 4 < 4620 ? -32 * MathF.Sin((x * 4 - 4480) / 140f * MathF.PI) : 0);
        _plan = new RoadPlanner(_net, _hf);
        // Grid with mixed junctions
        L(RoadKind.Road, 0, 0, 320, 0); L(RoadKind.Street, 0, 96, 320, 96); L(RoadKind.Street, 0, 0, 0, 192); L(RoadKind.Road, 112, -96, 112, 192);
        L(RoadKind.Avenue, 240, -200, 240, 200); L(RoadKind.Street, 0, 192, 112, 192);
        // Curves
        B(RoadKind.Street, 112, 192, 0, 1, 208, 288, -90); B(RoadKind.Road, 0, 0, -1, 0, -160, -96, 45); B(RoadKind.Street, 0, 96, -1, 0, -96, 192, -90);
        L(RoadKind.Street, 112, 48, 208, 48); L(RoadKind.Street, 40, 96, 88, 144);
        // Diagonal junction, corner to round, dead end
        L(RoadKind.Street, 0, 192, -80, 272); L(RoadKind.Street, -80, 272, -80, 340); L(RoadKind.Street, -80, 340, -20, 340);
        // Bridge over the river, one-way, highway with a tangent ramp and an overpass
        L(RoadKind.Road, 320, 0, 760, 0); L(RoadKind.OneWay, 112, -96, 240, -96);
        L(RoadKind.Highway, -200, -300, 420, -300);
        B(RoadKind.Ramp, 40, -300, 1, 0, 112, -228, 90);
        L(RoadKind.Road, 112, -228, 112, -96); L(RoadKind.Road, 330, -200, 330, -420, 9, 9);
        _net.Commit();
        GD.Print($"edges {_net.Edges.Count}, nodes {_net.Nodes.Count}");
        foreach (var g in _net.Nodes.Values.GroupBy(n => n.Shape)) GD.Print($"  {g.Key}: {g.Count()}");

        var view = new RoadView(); AddChild(view); view.Init(_net, _hf);
        AddChild(Ground());
        var env = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Sky, Sky = new Sky { SkyMaterial = new ProceduralSkyMaterial() }, TonemapMode = Godot.Environment.ToneMapper.Aces, SsaoEnabled = true, AmbientLightEnergy = 1 };
        AddChild(new WorldEnvironment { Environment = env });
        AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-48, 35, 0), ShadowEnabled = true, LightEnergy = 1.3f, DirectionalShadowMaxDistance = 500 });
        var cam = new Camera3D { Far = 12000, Near = 0.5f }; AddChild(cam);
        Vector3 V(float x, float y, float z) { var p = P(x, z); return new Vector3(p.X, 20 + y, p.Y); }
        var shots = new List<ShotRig.Shot>
        {
            new("r1_overview", V(120, 330, 380), V(110, 0, 40)),
            new("r2_avenue_junction", V(205, 26, 42), V(242, 0, -4)),
            new("r3_street_level", V(118, 2.2f, 60), V(112, 1.5f, -10), 60),
            new("r4_curve", V(150, 60, 330), V(150, 0, 240)),
            new("r5_diagonals", V(-40, 70, 330), V(-40, 0, 220)),
            new("r6_bridge", V(420, 34, 110), V(540, 0, -10)),
            new("r7_ramp", V(30, 60, -200), V(90, 0, -290)),
            new("r8_t_junction_top", V(112, 60, 49), V(112, 0, 48)),
            new("r9_overpass", V(270, 22, -250), V(335, 6, -310)),
        };
        AddChild(new ShotRig(cam, shots, ShotRig.Arg("out", "user://shots")));
    }

    MeshInstance3D Ground()
    {
        // Plain triangles over the test area at terrain resolution.
        var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles);
        int x0 = 3600 / 4, x1 = 4840 / 4, z0 = 3500 / 4, z1 = 4440 / 4;
        for (int z = z0; z <= z1; z++) for (int x = x0; x <= x1; x++)
            { st.SetNormal(_hf.Normal(x * 4, z * 4)); st.SetUV(new Vector2(x, z)); st.AddVertex(new Vector3(x * 4, _hf.At(x, z), z * 4)); }
        int w = x1 - x0 + 1;
        for (int z = 0; z < z1 - z0; z++) for (int x = 0; x < x1 - x0; x++)
            { int i = z * w + x; st.AddIndex(i); st.AddIndex(i + 1); st.AddIndex(i + w); st.AddIndex(i + 1); st.AddIndex(i + w + 1); st.AddIndex(i + w); }
        return new MeshInstance3D { Mesh = st.Commit(), MaterialOverride = new StandardMaterial3D { AlbedoTexture = GD.Load<Texture2D>("res://assets/textures/grass_a/color.jpg"), Roughness = 1 } };
    }
}
