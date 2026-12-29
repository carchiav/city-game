using System;
using System.Collections.Generic;
using Godot;

namespace CityGame;

public enum StreetStop : byte { Bus, Streetcar }

/// <summary>
/// One stop on the pavement. Pos is on the kerb line in the middle of the stop, at the height of the road surface. Dir is the unit
/// vector of travel, slope included; the pavement is on its right. Paint is the line colour, 0 to 7 (RailRenderer.LineColor). Shelter:
/// there is room for a glass shelter (pavement of 3.4 m or more). Bend is 1 / radius when the kerb curves, positive towards the pavement.
/// </summary>
public readonly record struct StopInst(Vector3 Pos, Vector3 Dir, StreetStop Kind, byte Paint, bool Shelter, float Bend = 0);

/// <summary>
/// Draws bus stops (13 m of kerb: sign, bench, shelter) and streetcar stops (28 m: low platform with a tactile strip, signs, shelter).
/// Call SetStops when they change; nothing has to be done per frame. A handful of instanced draws for the whole city.
/// </summary>
public partial class StopRenderer : Node3D
{
    /// <summary>Half the length of a stop along the kerb, for whoever keeps parked cars away from it.</summary>
    public static float HalfLength(StreetStop k) => k == StreetStop.Bus ? 6.5f : 14;
    static float Reach => 500 * Gfx.Reach;

    InstanceBatch _bus, _busRoof, _busGlass, _tram, _tramRoof, _tramGlass, _light; ShaderMaterial[] _fx; StopInst[] _stops = Array.Empty<StopInst>(); Vector3 _at = new(1e9f, 0, 0); bool _lit;

    public override void _Ready()
    {
        var solid = Fx("rail_stop"); var glass = Fx("rail_stopglass"); _fx = new[] { solid, glass }; var paints = new Vector4[8]; for (int i = 0; i < 8; i++) { var c = RailRenderer.LineColor(i).SrgbToLinear(); paints[i] = new(c.R, c.G, c.B, 1); } solid.SetShaderParameter("paints", paints);
        const GeometryInstance3D.ShadowCastingSetting on = GeometryInstance3D.ShadowCastingSetting.On, off = GeometryInstance3D.ShadowCastingSetting.Off;
        _bus = new(this, "BusStops", StopMesh.Bus(), solid, on, 8); _busRoof = new(this, "BusShelters", StopMesh.Shelter(-0.8f, 3.4f, 0.14f, 0.6f, 1.95f), solid, on, 8); _busGlass = new(this, "BusGlass", StopMesh.Glass(-0.8f, 3.4f, 0.14f, 0.6f, 1.95f), glass, off, 8);
        _tram = new(this, "StreetcarStops", StopMesh.Streetcar(), solid, on, 16); _tramRoof = new(this, "StreetcarShelters", StopMesh.Shelter(-4.5f, 4.5f, StopMesh.Deck, 0.75f, 2.05f), solid, on, 16); _tramGlass = new(this, "StreetcarGlass", StopMesh.Glass(-4.5f, 4.5f, StopMesh.Deck, 0.75f, 2.05f), glass, off, 16);
        _light = new(this, "StopLight", new PlaneMesh { Size = Vector2.One }, Fx("rail_stoplight"), off, 12); Gfx.Changed += Again; Again();
    }
    public override void _ExitTree() => Gfx.Changed -= Again;
    static ShaderMaterial Fx(string n) => new() { Shader = GD.Load<Shader>($"res://shaders/{n}.gdshader") };
    void Again() { _at = new(1e9f, 0, 0); foreach (var m in _fx) m.SetShaderParameter("reach", Reach); }

    /// <summary>All stops of the city. Copies what it needs.</summary>
    public void SetStops(ReadOnlySpan<StopInst> stops) { _stops = stops.ToArray(); _at = new(1e9f, 0, 0); }

    public override void _Process(double delta)
    { using var _lapse = City.Lapse("frame StopRenderer");
        // Only what is near goes to the graphics card, sorted out again after the camera has moved a little.
        if (_bus == null || GetViewport().GetCamera3D() is not { } cam) return; var eye = cam.GlobalPosition; bool lit = Gfx.Night > 0.12f; if (eye.DistanceSquaredTo(_at) < 144 && lit == _lit) return; _at = eye; _lit = lit; float reach = Reach + 14; foreach (var b in new[] { _bus, _busRoof, _busGlass, _tram, _tramRoof, _tramGlass, _light }) b.Begin();
        foreach (ref readonly var s in _stops.AsSpan())
        {
            float d = s.Pos.DistanceTo(eye); if (d > reach || s.Dir.LengthSquared() < 1e-6f) continue; var z = s.Dir.Normalized(); var x = Vector3.Up.Cross(z).Normalized(); var y = Vector3.Up; // x points to the road; posts stay upright on a slope
            bool bus = s.Kind == StreetStop.Bus; float paint = s.Paint & 7; (bus ? _bus : _tram).Add(x, y, z, s.Pos, paint, -s.Bend, 0, 0);
            if (s.Shelter) { (bus ? _busRoof : _tramRoof).Add(x, y, z, s.Pos, paint, -s.Bend, 0, 0); if (d < reach * 0.45f) (bus ? _busGlass : _tramGlass).Add(x, y, z, s.Pos, paint, -s.Bend, 0, 0); }
            if (lit && d < reach * 0.8f) _light.Add(x * 6f, y, z * (bus ? 11 : 26), s.Pos - x * (bus ? 1.2f : 1.1f) + z * (bus ? 1.6f : 0) + y * 0.16f, 0, 0, 0, 0);
        }
        foreach (var b in new[] { _bus, _busRoof, _busGlass, _tram, _tramRoof, _tramGlass, _light }) b.End();
    }

    /// <summary>Triangles of a stop with its shelter, for tests.</summary>
    public int Triangles(StreetStop k) { static int N(InstanceBatch b) => ((ArrayMesh)b.Node.Multimesh.Mesh).SurfaceGetArrayIndexLen(0) / 3; return k == StreetStop.Bus ? N(_bus) + N(_busRoof) + N(_busGlass) : N(_tram) + N(_tramRoof) + N(_tramGlass); }
}

/// <summary>Makes the meshes of the stops. +z is the direction of travel, w counts metres from the kerb onto the pavement (-x), y = 0 is the road surface.</summary>
sealed class StopMesh
{
    /// <summary>Floor of a streetcar platform above the road.</summary>
    public const float Deck = 0.30f; const float Walk = 0.14f, TramW = 2.2f;
    readonly List<Vector3> _p = new(), _n = new(); readonly List<Color> _c = new(); readonly List<Vector2> _u = new(); readonly List<int> _i = new();
    const float Paint = 1, Lamp = 0.8f, Line = 0.6f, Panel = 0.4f, Metal = 0.2f;
    static Color C(uint rgb, float part = Paint) { var c = new Color((rgb >> 16 & 255) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f).SrgbToLinear(); c.A = part; return c; }
    static readonly Color Dark = C(0x33393D, Metal), Steel = C(0x9AA2A6, Metal), White = C(0xE6E6E2), Hue = C(0xFFFFFF, Line), Wood = C(0x8A6B4A), Stone = C(0xA9A69C), Yellow = C(0xD6A52C), Red = C(0xA83226), Black = C(0x1E2224);

    /// <summary>Four corners, counter-clockwise from outside. Long ones get corners in between, so that they can follow a curved kerb.</summary>
    void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color col)
    {
        float ab = MathF.Abs(b.Z - a.Z), ad = MathF.Abs(d.Z - a.Z); int cuts = (int)(MathF.Max(ab, ad) / 2.4f); if (cuts > 0) { for (int k = 0; k <= cuts; k++) { float t = k / (cuts + 1f), q = (k + 1) / (cuts + 1f); if (ab > ad) Quad(a.Lerp(b, t), a.Lerp(b, q), d.Lerp(c, q), d.Lerp(c, t), col); else Quad(a.Lerp(d, t), b.Lerp(c, t), b.Lerp(c, q), a.Lerp(d, q), col); } return; }
        var n = (b - a).Cross(d - a).Normalized(); int i = _p.Count; foreach (var (v, u) in stackalloc[] { (a, new Vector2(0, 0)), (b, new Vector2(1, 0)), (c, new Vector2(1, 1)), (d, new Vector2(0, 1)) }) { _p.Add(v); _n.Add(n); _c.Add(col); _u.Add(u); }
        _i.Add(i); _i.Add(i + 2); _i.Add(i + 1); _i.Add(i); _i.Add(i + 3); _i.Add(i + 2);
    }
    /// <summary>Box between w0..w1 from the kerb, y0..y1 and z0..z1.</summary>
    void Box(float w0, float y0, float z0, float w1, float y1, float z1, Color c, bool bottom = false)
    {
        float a = -w1, b = -w0; Quad(new(a, y0, z1), new(b, y0, z1), new(b, y1, z1), new(a, y1, z1), c); Quad(new(b, y0, z0), new(a, y0, z0), new(a, y1, z0), new(b, y1, z0), c); Quad(new(b, y0, z1), new(b, y0, z0), new(b, y1, z0), new(b, y1, z1), c); Quad(new(a, y0, z0), new(a, y0, z1), new(a, y1, z1), new(a, y1, z0), c); Quad(new(a, y1, z1), new(b, y1, z1), new(b, y1, z0), new(a, y1, z0), c); if (bottom) Quad(new(a, y0, z0), new(b, y0, z0), new(b, y0, z1), new(a, y0, z1), c);
    }
    void Flat(float w0, float z0, float w1, float z1, float y, Color c) => Quad(new(-w1, y, z1), new(-w0, y, z1), new(-w0, y, z0), new(-w1, y, z0), c);
    /// <summary>Round post.</summary>
    void Post(float w, float z, float y0, float y1, float r, Color c, int seg = 8)
    {
        int k = _p.Count; for (int i = 0; i <= seg; i++) { float a = i * MathF.Tau / seg; var n = new Vector3(MathF.Sin(a), 0, MathF.Cos(a)); foreach (float y in stackalloc[] { y0, y1 }) { _p.Add(new Vector3(-w, y, z) + n * r); _n.Add(n); _c.Add(c); _u.Add(default); } } for (int i = 0; i < seg; i++) { int q = k + i * 2; _i.Add(q); _i.Add(q + 3); _i.Add(q + 2); _i.Add(q); _i.Add(q + 1); _i.Add(q + 3); }
    }
    /// <summary>Flat disc on both faces of a plate across the street, t from its middle.</summary>
    void Disc(float w, float y, float z, float r, Color c, int seg, float t)
    {
        for (int s = -1; s <= 1; s += 2) { int k = _p.Count; for (int i = 0; i < seg; i++) { float a = i * MathF.Tau / seg; _p.Add(new Vector3(-w + MathF.Cos(a) * r * s, y + MathF.Sin(a) * r, z + s * t)); _n.Add(new Vector3(0, 0, s)); _c.Add(c); _u.Add(default); } for (int i = 2; i < seg; i++) { _i.Add(k); _i.Add(k + i); _i.Add(k + i - 1); } }
    }
    /// <summary>Rectangle on both faces of a plate across the street, t thick.</summary>
    void Plate(float w0, float y0, float w1, float y1, float z, float t, Color c) => Box(w0, y0, z - t, w1, y1, z + t, c, true);

    /// <summary>Front of a bus or a streetcar as a white sign symbol, h high, standing on y. Drawn on both faces of a plate.</summary>
    void Symbol(float w, float y, float z, float h, float t, bool tram)
    {
        float b = h * 0.36f; Plate(w - b, y + h * 0.16f, w + b, y + h * (tram ? 0.80f : 0.92f), z, t, White); Plate(w - b * 0.78f, y + h * 0.46f, w + b * 0.78f, y + h * (tram ? 0.70f : 0.78f), z, t + 0.004f, Black); for (int s = -1; s <= 1; s += 2) Plate(w + s * b * 0.62f - h * 0.05f, y + h * 0.24f, w + s * b * 0.62f + h * 0.05f, y + h * 0.33f, z, t + 0.004f, Black);
        if (tram) { Plate(w - h * 0.03f, y + h * 0.80f, w + h * 0.03f, y + h * 0.95f, z, t, White); Plate(w - b * 0.7f, y + h * 0.94f, w + b * 0.7f, y + h, z, t, White); Plate(w - b * 1.15f, y + h * 0.02f, w + b * 1.15f, y + h * 0.07f, z, t, White); } else for (int s = -1; s <= 1; s += 2) Plate(w + s * b * 0.62f - h * 0.08f, y + h * 0.04f, w + s * b * 0.62f + h * 0.08f, y + h * 0.17f, z, t, White);
    }

    void Bench(float w, float z0, float z1, float y)
    {
        for (int i = 0; i < 3; i++) Box(w + i * 0.15f, y + 0.42f, z0, w + 0.12f + i * 0.15f, y + 0.46f, z1, Wood, true); Box(w + 0.46f, y + 0.6f, z0, w + 0.5f, y + 0.84f, z1, Wood, true); foreach (float z in stackalloc[] { z0 + 0.2f, z1 - 0.26f }) { Box(w + 0.02f, y, z, w + 0.44f, y + 0.42f, z + 0.06f, Dark); Box(w + 0.44f, y + 0.3f, z, w + 0.48f, y + 0.84f, z + 0.06f, Dark); }
    }
    void Bin(float w, float z, float y) { Post(w, z, y, y + 0.85f, 0.22f, Dark, 10); Post(w, z, y + 0.85f, y + 0.95f, 0.25f, Hue, 10); Flat(w - 0.2f, z - 0.2f, w + 0.2f, z + 0.2f, y + 0.9f, Black); }

    public static ArrayMesh Bus()
    {
        var m = new StopMesh(); const float zp = 4.5f, w = 0.5f, y = Walk; // the sign stands where the front door opens
        m.Post(w, zp, 0, 2.95f, 0.045f, Steel); m.Post(w, zp, 0, y + 0.12f, 0.09f, Dark); m.Plate(w + 0.05f, 2.15f, w + 0.75f, 2.9f, zp, 0.022f, Hue); m.Symbol(w + 0.4f, 2.22f, zp, 0.6f, 0.026f, false); m.Plate(w + 0.05f, 1.84f, w + 0.75f, 2.12f, zp, 0.02f, White); m.Plate(w + 0.13f, 1.95f, w + 0.5f, 2.01f, zp, 0.024f, Hue); m.Plate(w - 0.2f, 1.1f, w + 0.2f, 1.62f, zp, 0.05f, White); m.Plate(w - 0.16f, 1.16f, w + 0.16f, 1.5f, zp, 0.056f, C(0xB9C6CC));
        m.Bench(1.0f, -0.2f, 1.7f, y); m.Bin(0.75f, 5.6f, y);
        // yellow warning pad at the door, red kerb, white box on the road
        m.Flat(0.17f, zp - 1.4f, 0.8f, zp - 0.2f, y + 0.014f, Yellow); m.Flat(-0.01f, -6.5f, 0.15f, 6.5f, y + 0.012f, Red); m.Quad(new(0.012f, 0.01f, 6.5f), new(0.012f, 0.01f, -6.5f), new(0.012f, y + 0.012f, -6.5f), new(0.012f, y + 0.012f, 6.5f), Red);
        const float r = 2.55f, l = 6.4f, t = 0.11f, h = 0.022f; m.Flat(-r, -l, -r + t, l, h, White); m.Flat(-r, l - t, -0.2f, l, h, White); m.Flat(-r, -l, -0.2f, -l + t, h, White); return m.Done();
    }

    public static ArrayMesh Streetcar()
    {
        // low platform with ramps at both ends, pale edge and a yellow strip in front
        var m = new StopMesh(); const float l = 14, r = 12, y = Deck, g = Walk - 0.02f; m.Box(0, 0, -r, TramW, y, r, Stone);
        foreach (int s in stackalloc[] { -1, 1 }) { Vector3 a = new(0, y, s * r), b = new(-TramW, y, s * r), c = new(-TramW, g, s * l), d = new(0, g, s * l); if (s > 0) m.Quad(d, a, b, c, Stone); else m.Quad(a, d, c, b, Stone); m.Quad(s > 0 ? new(0, 0, s * l) : new(0, 0, s * r), s > 0 ? new(0, 0, s * r) : new(0, 0, s * l), s > 0 ? a : d, s > 0 ? d : a, Stone); if (s > 0) m.Quad(new(-TramW, 0, r), new(-TramW, 0, l), c, b, Stone); else m.Quad(new(-TramW, 0, -l), new(-TramW, 0, -r), b, c, Stone); }
        m.Flat(0, -r, 0.32f, r, y + 0.008f, C(0xCFCBC0)); m.Flat(0.36f, -r, 0.78f, r, y + 0.009f, Yellow); for (int i = 0; i < 60; i++) m.Flat(0.36f, -r + 0.18f + i * 0.4f, 0.78f, -r + 0.22f + i * 0.4f, y + 0.011f, C(0xA87F20)); m.Box(-0.015f, y - 0.09f, -r, 0.01f, y - 0.02f, r, Hue);
        // a tall sign at both ends
        foreach (float z in stackalloc[] { -10.4f, 10.4f }) { const float w = 1.45f; m.Post(w, z, 0, 3.7f, 0.055f, Dark); m.Post(w, z, 0, y + 0.14f, 0.11f, Dark); m.Disc(w, 3.15f, z, 0.5f, White, 24, 0.05f); m.Disc(w, 3.15f, z, 0.45f, Hue, 24, 0.056f); m.Symbol(w, 2.82f, z, 0.62f, 0.062f, true); m.Plate(w - 0.5f, 2.18f, w + 0.5f, 2.52f, z, 0.03f, White); m.Plate(w - 0.4f, 2.31f, w + 0.18f, 2.38f, z, 0.034f, Hue); }
        // line map, benches, bins, a railing along the back
        m.Box(1.98f, 0, 6.4f, 2.08f, y + 2.0f, 7.5f, Dark); m.Box(1.95f, y + 0.75f, 6.48f, 1.98f, y + 1.9f, 7.42f, C(0xDCE4E6, Panel)); m.Box(1.94f, y + 1.62f, 6.56f, 1.95f, y + 1.68f, 7.34f, Hue); for (int i = 0; i < 4; i++) m.Box(1.93f, y + 1.58f, 6.62f + i * 0.2f, 1.94f, y + 1.72f, 6.7f + i * 0.2f, White); m.Bench(1.42f, -2.6f, -0.4f, y); m.Bench(1.42f, 0.4f, 2.6f, y); m.Bin(1.8f, 5.5f, y); m.Bin(1.8f, -5.5f, y);
        foreach (int s in stackalloc[] { -1, 1 }) { float a = MathF.Min(s * 7.9f, s * 11.8f), b = MathF.Max(s * 7.9f, s * 11.8f); for (int i = 0; i <= 3; i++) m.Box(TramW - 0.1f, y, Mathf.Lerp(a, b - 0.05f, i / 3f), TramW - 0.05f, y + 1.05f, Mathf.Lerp(a, b - 0.05f, i / 3f) + 0.05f, Dark); m.Box(TramW - 0.11f, y + 1.02f, a, TramW - 0.04f, y + 1.08f, b, Dark, true); m.Box(TramW - 0.09f, y + 0.55f, a, TramW - 0.06f, y + 0.59f, b, Dark, true); }
        return m.Done();
    }

    /// <summary>Frame and roof of a glass shelter from z0 to z1, open to the road.</summary>
    public static ArrayMesh Shelter(float z0, float z1, float y, float w0, float w1)
    {
        var m = new StopMesh(); float h = y + 2.45f; int n = Math.Max(1, (int)MathF.Round((z1 - z0) / 2.2f)); m.Box(w0 - 0.15f, h, z0 - 0.15f, w1 + 0.12f, h + 0.1f, z1 + 0.15f, C(0x4A5257), true); m.Box(w0 - 0.17f, h + 0.02f, z0 - 0.17f, w0 - 0.13f, h + 0.2f, z1 + 0.17f, Hue, true); m.Box(w0 - 0.1f, h + 0.1f, z0 - 0.1f, w1 + 0.06f, h + 0.13f, z1 + 0.1f, C(0xB9BEBE));
        for (int i = 0; i <= n; i++) { float z = Mathf.Lerp(z0 + 0.04f, z1 - 0.04f, (float)i / n); m.Box(w1 - 0.05f, 0, z - 0.035f, w1 + 0.03f, h, z + 0.035f, Dark); } foreach (float z in stackalloc[] { z0 + 0.04f, z1 - 0.04f }) m.Box(w0 + 0.42f, 0, z - 0.03f, w0 + 0.48f, h, z + 0.03f, Dark); m.Box(w1 - 0.04f, y + 0.12f, z0, w1 + 0.02f, y + 0.18f, z1, Dark, true); m.Box((w0 + w1) / 2 - 0.05f, h - 0.04f, z0 + 0.3f, (w0 + w1) / 2 + 0.05f, h, z1 - 0.3f, C(0xF4F0E6, Lamp), true);
        // lit poster in the end that faces the coming traffic
        m.Box(w0 + 0.5f, y + 0.3f, z0 - 0.02f, w1 - 0.06f, y + 2.0f, z0 + 0.09f, Dark); foreach (float q in stackalloc[] { z0 - 0.021f, z0 + 0.091f }) { m.Plate(w0 + 0.56f, y + 0.4f, w1 - 0.12f, y + 1.92f, q, 0.004f, C(0xC9D8DC, Panel)); m.Plate(w0 + 0.56f, y + 0.4f, w1 - 0.12f, y + 0.95f, q, 0.008f, C(0xC77F3A, Panel)); m.Disc((w0 + w1) / 2 + 0.22f, y + 1.35f, q, 0.24f, C(0xD9482E, Panel), 14, 0.009f); } return m.Done();
    }
    public static ArrayMesh Glass(float z0, float z1, float y, float w0, float w1)
    {
        var m = new StopMesh(); float h = y + 2.4f; int n = Math.Max(1, (int)MathF.Round((z1 - z0) / 2.2f)); for (int i = 0; i < n; i++) { float a = Mathf.Lerp(z0, z1, (float)i / n) + 0.06f, b = Mathf.Lerp(z0, z1, (i + 1f) / n) - 0.06f; m.Quad(new(-w1, y + 0.18f, b), new(-w1, y + 0.18f, a), new(-w1, h, a), new(-w1, h, b), White); } m.Quad(new(-w1 + 0.05f, y + 0.18f, z1 - 0.04f), new(-w0 - 0.48f, y + 0.18f, z1 - 0.04f), new(-w0 - 0.48f, h, z1 - 0.04f), new(-w1 + 0.05f, h, z1 - 0.04f), White); return m.Done();
    }

    ArrayMesh Done()
    {
        using var a = new Godot.Collections.Array(); a.Resize((int)Mesh.ArrayType.Max); a[(int)Mesh.ArrayType.Vertex] = _p.ToArray(); a[(int)Mesh.ArrayType.Normal] = _n.ToArray(); a[(int)Mesh.ArrayType.Color] = _c.ToArray(); a[(int)Mesh.ArrayType.TexUV] = _u.ToArray(); a[(int)Mesh.ArrayType.Index] = _i.ToArray(); var m = new ArrayMesh(); m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a); return m;
    }
}
