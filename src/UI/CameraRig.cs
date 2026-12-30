using System;
using Godot;

namespace CityGame;

/// <summary>Free camera from street level up to the whole map, with smooth motion, and a mode that follows somebody.</summary>
public partial class CameraRig : Node3D
{
    public Camera3D Cam; public HeightField Hf; public Vector3 Focus = new(4096, 20, 4096); public float Dist = 900, Yaw = 0.6f, Pitch = 0.85f; Vector3 _f; float _d, _y, _p; public bool Locked; public bool EdgeScroll; /// <summary>Counts up whenever the player moves the view, so that whatever steers it can let go.</summary>
    public int Touched;
    /* added to where the camera is, by an earthquake */ public Vector3 Jolt; public Vector3? Follow; const float MinD = 7; float MaxD => Math.Max(5200, W.Size * 0.72f) * (Beyond ? 2.2f : 1); /// <summary>While land is being bought the view may leave the map.</summary>
    public bool Beyond;

    public override void _Ready() { Cam = new Camera3D { Near = 0.4f, Far = 26000, Fov = 48 }; AddChild(Cam); Cam.MakeCurrent(); Jump(); }
    public void Jump() { _f = Focus; _d = Dist; _y = Yaw; _p = Pitch; Apply(); }
    public void GoTo(Vector3 p, float dist = 0) { Touched++; Focus = p; if (dist > 0) Dist = dist; }

    public void Orbit(Vector2 d) { Touched++; Yaw -= d.X * 0.0052f; Pitch = Math.Clamp(Pitch + d.Y * 0.0042f, 0.04f, 1.55f); }
    public void Pan(Vector2 d) { Touched++; float k = Dist * 0.00125f; Move(new Vector2(-d.X, -d.Y) * k); }
    void Move(Vector2 m) { float s = MathF.Sin(Yaw), c = MathF.Cos(Yaw); Focus += new Vector3(c * m.X + s * m.Y, 0, -s * m.X + c * m.Y); float b = Beyond ? 12000 : 0; Focus = new Vector3(Math.Clamp(Focus.X, -b, W.Size + b), Focus.Y, Math.Clamp(Focus.Z, -b, W.Size + b)); }
    public void Zoom(float steps, Vector3? toward)
    {
        Touched++; float was = Dist; Dist = Math.Clamp(Dist * MathF.Pow(0.84f, steps), MinD, MaxD); if (Follow != null || toward is not { } t || steps < 0) return; float k = 1 - Dist / was; var a = Anchor(t, was); float b = Beyond ? 12000 : 0; Focus = new Vector3(Math.Clamp(Mathf.Lerp(Focus.X, a.X, k), -b, W.Size + b), Focus.Y, Math.Clamp(Mathf.Lerp(Focus.Z, a.Y, k), -b, W.Size + b));
    }
    /// <summary>How far ahead of the camera a zoom may aim, in view distances: up to here exactly at the pointer, beyond that less and less, never past one more.</summary>
    const float Reach = 2;
    /// <summary>The spot a zoom closes in on. Near the horizon the ground under the pointer lies kilometres away, and a sixth of that with every notch threw the view across the map.
    /// Such a spot is pulled in along the line from the camera to it: it stays in the same direction, and hardly moves up or down on the screen because it is so far off.</summary>
    Vector2 Anchor(Vector3 t, float dist)
    {
        float back = MathF.Cos(Pitch) * dist; var cam = new Vector2(Focus.X + MathF.Sin(Yaw) * back, Focus.Z + MathF.Cos(Yaw) * back); var to = new Vector2(t.X, t.Z) - cam; float far = to.Length() / dist; if (far <= Reach) return new Vector2(t.X, t.Z);
        float over = far - Reach; return cam + to * ((Reach + over / (1 + over)) / far);
    }

    public void Step(float dt)
    {
        if (!Locked)
        {
            var m = Vector2.Zero; if (Input.IsKeyPressed(Key.W) || Input.IsKeyPressed(Key.Up)) m.Y -= 1; if (Input.IsKeyPressed(Key.S) || Input.IsKeyPressed(Key.Down)) m.Y += 1; if (Input.IsKeyPressed(Key.A) || Input.IsKeyPressed(Key.Left)) m.X -= 1; if (Input.IsKeyPressed(Key.D) || Input.IsKeyPressed(Key.Right)) m.X += 1; if (Input.IsKeyPressed(Key.Ctrl)) m = Vector2.Zero;
            if (EdgeScroll && Follow == null && DisplayServer.WindowIsFocused()) { var q = GetViewport().GetMousePosition(); var sz = GetViewport().GetVisibleRect().Size; if (q.X < 3) m.X -= 1; if (q.Y < 3) m.Y -= 1; if (q.X > sz.X - 4) m.X += 1; if (q.Y > sz.Y - 4) m.Y += 1; }
            if (m != Vector2.Zero) { Touched++; Follow = null; Move(m.Normalized() * Math.Max(Dist, 25) * 0.95f * dt * (Input.IsKeyPressed(Key.Shift) ? 2.2f : 1)); }
            if (Input.IsKeyPressed(Key.Q)) { Touched++; Yaw += dt * 1.5f; } if (Input.IsKeyPressed(Key.E)) { Touched++; Yaw -= dt * 1.5f; }
        }
        if (Follow is { } t) Focus = t; else Focus.Y = Mathf.Lerp(Focus.Y, Math.Max(Hf.Sample(Focus.X, Focus.Z), 0) + Math.Min(1.4f, Dist * 0.05f), Math.Min(1, dt * 8));
        float k = 1 - MathF.Exp(-dt * 11); _f = _f.Lerp(Focus, Follow != null ? 1 - MathF.Exp(-dt * 16) : k); _d *= MathF.Pow(Dist / _d, k); _y += (Yaw - _y) * k; _p += (Pitch - _p) * k; Apply();
    }

    void Apply()
    {
        if (Cam == null) return; var dir = new Vector3(MathF.Sin(_y) * MathF.Cos(_p), MathF.Sin(_p), MathF.Cos(_y) * MathF.Cos(_p)); var at = _f + dir * _d; if (Hf != null) at.Y = Math.Max(at.Y, Math.Max(Hf.Sample(at.X, at.Z), 0) + 1.3f);
        Cam.GlobalPosition = at + Jolt; Cam.LookAt(_f - Jolt * 0.5f, MathF.Abs(dir.Y) > 0.9995f ? new Vector3(-MathF.Sin(_y), 0, -MathF.Cos(_y)) : Vector3.Up); Cam.Near = Math.Clamp(_d * 0.01f, 0.15f, 6); Cam.Far = Math.Max(26000, _d * 2 + 22000);
    }
    public float Shown => _d; public Vector3 ShownFocus => _f;
}
