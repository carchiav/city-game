using System;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// Traffic far from where the player looks, on High and Ultra. Each direction of each road gets as many cars as the equations count there at this hour, and its queue at the end.
/// The graphics card moves them (far_car.gdshaderinc), so ten thousands cost next to nothing. Within near_at the cars of Life drive instead. Nobody here turns or stops at a light:
/// a car leaves its road where it ends, and another one enters the next.
/// </summary>
public partial class FarCars : Node3D
{
    City _c; MultiMesh _mm; MultiMeshInstance3D _body, _lamps; ShaderMaterial _mat, _glow; float[] _buf = Array.Empty<float>(); int _n, _at, _most; RoadEdge[] _edges; float _clock, _wait; const int Size = 20;
    public int Shown { get; private set; }
    /// <summary>How many of them at most. 0 switches them off.</summary>
    static int Limit => Gfx.Preset switch { GfxPreset.High => 16000, GfxPreset.Ultra => 50000, _ => 0 };
    public static bool On => Limit > 0;

    public void Init(City c)
    {
        _c = c; _mat = new() { Shader = GD.Load<Shader>("res://shaders/far_car.gdshader") }; _glow = new() { Shader = GD.Load<Shader>("res://shaders/far_car_glow.gdshader") };
        _mm = new() { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = new BoxMesh { Size = Vector3.One } };
        // Both draw the same list, once as boxes and once as lamps.
        _body = Show(_mm, _mat); _lampMesh = new() { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = VehicleRenderer.LampMesh() }; _lamps = Show(_lampMesh, _glow);
    }
    MultiMesh _lampMesh;
    MultiMeshInstance3D Show(MultiMesh m, Material mat) { var i = new MultiMeshInstance3D { Multimesh = m, MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = new Aabb(new Vector3(-500, -200, -500), new Vector3(W.Size + 1000, 2500, W.Size + 1000)), Visible = false }; AddChild(i); return i; }

    /// <summary>One frame. "move" is how many seconds traffic moves on; real cars are drawn within "real" metres of "at".</summary>
    public void Step(float dt, float move, Vector2 at, float real, bool map)
    {
        bool on = On && !map; _body.Visible = on && Shown > 0; _lamps.Visible = _body.Visible && Gfx.Night > 0.15f; if (!on) { _edges = null; _wait = 0; return; }
        _clock += move; Clock = _clock; var near = new Vector3(at.X, at.Y, real); _mat.SetShaderParameter("clock", _clock); _mat.SetShaderParameter("near_at", near); _glow.SetShaderParameter("clock", _clock); _glow.SetShaderParameter("near_at", near);
        // Freeways and ramps have a circle of their own: Life says how far their cars are there.
        var fast = new Vector3(at.X, at.Y, Life.FreewayReal < 0 ? real : Life.FreewayReal); _mat.SetShaderParameter("near_fast", fast); _glow.SetShaderParameter("near_fast", fast);
        if (_edges == null) { if ((_wait -= dt) > 0) return; _edges = _c.Net.Edges.Values.Where(e => !e.T.IsPath).ToArray(); _at = _n = 0; _most = Limit; if (_buf.Length != _most * Size) _buf = new float[_most * Size]; }
        // A part of the city each frame, then all of it goes to the graphics card at once.
        int stop = _n + 2500; while (_at < _edges.Length && _n < stop) Fill(_edges[_at++]); if (_at < _edges.Length) return;
        _edges = null; _wait = 2.5f; Shown = _n; foreach (var m in new[] { _mm, _lampMesh }) { if (m.InstanceCount != _most) m.InstanceCount = _most; m.VisibleInstanceCount = _n; if (_n > 0) RenderingServer.MultimeshSetBuffer(m.GetRid(), _buf); }
    }

    static uint Mix(uint x) { x ^= x >> 16; x *= 0x7feb352d; x ^= x >> 15; x *= 0x846ca68b; return x ^ x >> 16; }
    static float Part(uint x) => (Mix(x) & 0xffff) / 65536f;

    static uint Seed(RoadEdge e, int w, int ln) => Mix((uint)(e.Id * 64 + w * 32 + ln)); static float Pace(RoadEdge e) => e.T.SpeedKmh / 3.6f * 0.75f;
    /// <summary>Where on its lane a driving car starts, 0 to 1. Steps of the golden ratio keep them apart however many there are, and nobody jumps when one more comes.</summary>
    static float Phase(uint seed, uint r, int i, int a) => Part(seed) + i * 0.618034f + (Part(r + 1) - 0.5f) * 0.35f / Math.Max(1, a);
    static float Clock; static byte[] _paintNo;
    /// <summary>Where the driving cars of one lane are at this moment, along the road in the direction they drive, and their paint (255: a truck). The same sum as in Fill and far_car.gdshaderinc: Life puts its cars there, so that nobody jumps when they take over.</summary>
    public static void Spots(RoadEdge e, int w, int ln, float hour, System.Collections.Generic.List<(float s, byte paint)> into)
    {
        into.Clear(); int lanes = e.CarLanes(w); if (ln < 0 || ln >= lanes || e.Length < 8) return; var (moving, _, _) = Life.OnRoad(e, w, hour); float len = e.Length, trucks = e.Trucks[w] / (e.Cars[w] + e.Trucks[w] + 0.01f); uint seed = Seed(e, w, ln); int a = (int)(moving / lanes + Part(seed + 1));
        if (_paintNo == null) { _paintNo = new byte[1000]; byte no = 0; var last = VehicleRenderer.PaintOf(0); for (int i = 0; i < 1000; i++) { var c = VehicleRenderer.PaintOf((i + 0.5f) / 1000); if (c != last) { no++; last = c; } _paintNo[i] = no; } } // PaintOf goes through the paints in order
        for (int i = 0; i < a; i++) { uint r = Mix(seed + 7919u * (uint)(i + 3)); bool truck = Part(r + 5) < trucks; float u = Phase(seed, r, i, a); u -= MathF.Floor(u); u += Clock * Pace(e) / len; float s = (u - MathF.Floor(u)) * len; if (s < len - (truck ? 11 : 4.7f)) into.Add((s, truck ? (byte)255 : _paintNo[Math.Min(999, (int)(Part(r) * 1000))])); }
    }

    void Fill(RoadEdge e)
    {
        if (e.Length < 8 || !_c.Net.Edges.ContainsKey(e.Id)) return; float len = e.Length, h = _c.Hour; var y = new Vector4(e.HeightAt(0), e.HeightAt(len / 3), e.HeightAt(len * 2 / 3), e.HeightAt(len)); float bend = e.C.IsArc ? e.C.Sweep / len : 0;
        for (int w = 0; w < (e.T.OneWay ? 1 : 2); w++)
        {
            int lanes = e.CarLanes(w); if (lanes == 0) continue; var (moving, wait, light) = Life.OnRoad(e, w, h); wait += Math.Min(light, len * lanes / Junctions.Room * 0.3f); float trucks = e.Trucks[w] / (e.Cars[w] + e.Trucks[w] + 0.01f), v = Pace(e);
            var p = w == 0 ? e.C.A : e.C.B; var d = w == 0 ? e.C.Dir(0) : -e.C.Dir(len); float dir = MathF.Atan2(d.Y, d.X), k = w == 0 ? bend : -bend; var hy = w == 0 ? y : new Vector4(y.W, y.Z, y.Y, y.X);
            for (int ln = 0; ln < lanes; ln++)
            {
                uint seed = Seed(e, w, ln); float go = moving / lanes, stand = Math.Min(wait / lanes, (len - 12) / Junctions.Room), off = Part(seed); int a = (int)(go + Part(seed + 1)), b = (int)(Math.Max(0, stand) + Part(seed + 2)); float side = Lanes.Offset(e, w, ln, 1e4f);
                for (int i = 0; i < a + b; i++)
                {
                    if (_n >= _most) return; uint r = Mix(seed + 7919u * (uint)(i + 3)); bool truck = Part(r + 5) < trucks; var c = truck ? new Color(0.68f, 0.68f, 0.67f) : VehicleRenderer.PaintOf(Part(r)); int o = _n++ * Size; var f = _buf;
                    float phase = i < a ? Phase(seed, r, i, a) : off;
                    f[o] = p.X; f[o + 1] = p.Y; f[o + 2] = dir; f[o + 3] = k; f[o + 4] = hy.X; f[o + 5] = hy.Y; f[o + 6] = hy.Z; f[o + 7] = hy.W; f[o + 8] = len; f[o + 9] = side; f[o + 10] = v; f[o + 11] = phase - MathF.Floor(phase);
                    f[o + 12] = c.R; f[o + 13] = c.G; f[o + 14] = c.B; f[o + 15] = e.T.Fast ? 0 : 1; /* which circle counts */ f[o + 16] = b * Junctions.Room; f[o + 17] = i < a ? -1 : i - a + 1; f[o + 18] = truck ? 2.5f : 1.85f; f[o + 19] = truck ? 11 : 4.7f;
                }
            }
        }
    }
}