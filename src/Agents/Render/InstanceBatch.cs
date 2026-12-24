using System;
using Godot;

namespace CityGame;

/// <summary>A MultiMesh whose instance buffer is filled from C# every frame without garbage.</summary>
internal sealed class InstanceBatch
{
    public const int Stride = 16; // 12 transform + 4 custom floats
    readonly MultiMeshInstance3D _node; readonly MultiMesh _mm; readonly Rid _rid;
    float[] _buf = Array.Empty<float>();
    int _count, _shown; Vector3 _min, _max; readonly float _reach;

    public int Count => _count;
    public MultiMeshInstance3D Node => _node;

    public InstanceBatch(Node3D parent, string name, Mesh mesh, Material mat, GeometryInstance3D.ShadowCastingSetting shadow, float reach)
    {
        _reach = reach;
        _mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = mesh };
        _node = new MultiMeshInstance3D { Name = name, Multimesh = _mm, MaterialOverride = mat, CastShadow = shadow, Visible = false, PhysicsInterpolationMode = Godot.Node.PhysicsInterpolationModeEnum.Off };
        parent.AddChild(_node);
        _rid = _mm.GetRid();
    }

    public void Begin() { _count = 0; _min = new Vector3(1e9f, 1e9f, 1e9f); _max = -_min; }

    /// <summary>Reserves one instance and returns its 16 floats. x, y, z are the basis columns.</summary>
    public void Add(in Vector3 x, in Vector3 y, in Vector3 z, in Vector3 o, float c0, float c1, float c2, float c3)
    {
        int i = _count * Stride;
        if (i + Stride > _buf.Length) Array.Resize(ref _buf, Math.Max(8 * Stride, _buf.Length * 2));
        var b = _buf.AsSpan(i, Stride);
        b[0] = x.X; b[1] = y.X; b[2] = z.X; b[3] = o.X;
        b[4] = x.Y; b[5] = y.Y; b[6] = z.Y; b[7] = o.Y;
        b[8] = x.Z; b[9] = y.Z; b[10] = z.Z; b[11] = o.Z;
        b[12] = c0; b[13] = c1; b[14] = c2; b[15] = c3;
        _min = _min.Min(o); _max = _max.Max(o); _count++;
    }

    public void End()
    {
        if (_count == 0) { if (_shown != 0) { _node.Visible = false; _shown = 0; } return; }
        int cap = _buf.Length / Stride;
        if (_mm.InstanceCount != cap) _mm.InstanceCount = cap;
        RenderingServer.MultimeshSetBuffer(_rid, new ReadOnlySpan<float>(_buf));
        var r = new Vector3(_reach, _reach, _reach);
        RenderingServer.MultimeshSetCustomAabb(_rid, new Aabb(_min - r, _max - _min + 2 * r));
        if (_shown != _count) { _mm.VisibleInstanceCount = _count; if (_shown == 0) _node.Visible = true; _shown = _count; }
    }
}

/// <summary>Cheap sphere test against the current camera, so hidden people and cars cost nothing.</summary>
internal struct ViewCull
{
    Vector3 _pos, _x, _y, _z; float _tx, _ty, _nx, _ny; bool _on;
    /// <summary>1 for a normal lens; smaller when zoomed in, so detail distances grow.</summary>
    public float Zoom;

    public static ViewCull From(Node3D n)
    {
        var c = new ViewCull { Zoom = 1 };
        var cam = n.IsInsideTree() ? n.GetViewport().GetCamera3D() : null;
        if (cam == null || cam.Projection != Camera3D.ProjectionType.Perspective) return c;
        var t = cam.GlobalTransform; var size = n.GetViewport().GetVisibleRect().Size;
        c._pos = t.Origin; c._x = t.Basis.X.Normalized(); c._y = t.Basis.Y.Normalized(); c._z = -t.Basis.Z.Normalized();
        c._ty = MathF.Tan(Mathf.DegToRad(cam.Fov) * 0.5f); c._tx = c._ty * size.X / Math.Max(1, size.Y);
        c._nx = MathF.Sqrt(1 + c._tx * c._tx); c._ny = MathF.Sqrt(1 + c._ty * c._ty); c._on = true;
        c.Zoom = c._ty / 0.52f;
        return c;
    }

    public readonly bool Sees(in Vector3 p, float r)
    {
        if (!_on) return true;
        var d = p - _pos; float z = d.Dot(_z);
        if (z < -r) return false;
        return Math.Abs(d.Dot(_x)) - z * _tx < r * _nx && Math.Abs(d.Dot(_y)) - z * _ty < r * _ny;
    }
}
