using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// Birds near the camera by day: pigeons on pavements and park paths, crows, gulls by the water, pelicans in a line along a warm coast. A flock flies as one, over the roofs, and comes
/// down along a street or a path. Whoever walks into them sends them off. Only for show: nothing counts them and nothing is saved.
/// </summary>
public partial class Birds : Node3D
{
    public enum Kind : byte { Pigeon, Gull, Crow, Pelican }
    enum Mode : byte { Cruise, Approach, Landing, Ground }
    sealed class Bird { public Vector3 P, V, Off, Spot; public float Beat, Hard = 1, Fold, Peck, Wait, Bank, Yaw, Size, Burst, Rate; public Color C; public bool Down; }
    sealed class Flock { public Kind K; public Mode M; public readonly List<Bird> B = new(); public Vector3 P, V, Goal, Land, Along; public float Clock, Roof, Look, Until, Turn, Down; public bool Away; }

    City _c; Life _life; MultiMesh _mm; MultiMeshInstance3D _show; readonly List<Flock> _flocks = new(); readonly Random _r = new(5); float[] _buf = Array.Empty<float>(); Vector2 _from; float _next, _within = 150; bool _fresh = true; const int Size = 20;
    /// <summary>For tests: how many there are, how many of them on the ground, how often somebody scared a flock, and milliseconds for the last frame.</summary>
    public int Count => _flocks.Sum(f => f.B.Count); public int OnGround => _flocks.Sum(f => f.B.Count(b => b.Down)); public int Scared, Landed, Tried, Found, Late; public double Ms; public IEnumerable<(Kind k, Vector3 p, int n, bool down)> Flocks => _flocks.Select(f => (f.K, f.M == Mode.Ground ? f.Land : f.P, f.B.Count, f.M == Mode.Ground)); public IEnumerable<(Vector3 p, string m)> Modes => _flocks.SelectMany(f => f.B.Select(b => (b.P, f.M.ToString()))); public IEnumerable<Vector3> All => _flocks.SelectMany(f => f.B).Select(b => b.P);
    static int Most => Gfx.Preset switch { GfxPreset.Low => 10, GfxPreset.Medium => 22, GfxPreset.High => 40, _ => 65 };
    static float Fast(Kind k) => k switch { Kind.Pigeon => 13, Kind.Gull => 9, Kind.Crow => 9.5f, _ => 11 }; static float Span(Kind k) => k switch { Kind.Pigeon => 0.72f, Kind.Gull => 1.35f, Kind.Crow => 1.0f, _ => 2.3f }; static float Rate(Kind k) => k switch { Kind.Pigeon => 6.2f, Kind.Gull => 2.7f, Kind.Crow => 3.5f, _ => 1.5f };
    float F(float a, float b) => a + (b - a) * (float)_r.NextDouble();

    public void Init(City c, Life life)
    {
        _c = c; _life = life; _mm = new() { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = Shape() };
        _show = new() { Multimesh = _mm, MaterialOverride = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/bird.gdshader") }, CastShadow = GeometryInstance3D.ShadowCastingSetting.On, CustomAabb = new Aabb(new Vector3(-500, -200, -500), new Vector3(W.Size + 1000, 2500, W.Size + 1000)), Visible = false }; AddChild(_show);
    }

    /// <summary>One bird, one metre from tip to tip, looking along -Z.</summary>
    static ArrayMesh Shape()
    {
        var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); void V(Vector3 p, Vector3 n, Vector2 uv) { st.SetNormal(n.Normalized()); st.SetUV(uv); st.AddVertex(p); }
        var ring = new (float z, float r, float y, float c)[] { (0.20f, 0.012f, 0.012f, 0.8f), (0.10f, 0.042f, 0.004f, 1), (-0.02f, 0.066f, 0, 1), (-0.12f, 0.058f, 0.006f, 1), (-0.18f, 0.036f, 0.022f, 1), (-0.225f, 0.040f, 0.032f, 1), (-0.262f, 0.018f, 0.028f, 0.6f), (-0.30f, 0.002f, 0.020f, 0.45f) }; const int N = 7;
        for (int i = 0; i + 1 < ring.Length; i++) for (int k = 0; k < N; k++) { Vector3 P(int j, int q, out Vector3 n) { float a = q * MathF.Tau / N; n = new(MathF.Cos(a), MathF.Sin(a), 0); var g = ring[j]; return new Vector3(n.X * g.r, n.Y * g.r + g.y, g.z); } var a0 = P(i, k, out var n0); var a1 = P(i, k + 1, out var n1); var b0 = P(i + 1, k, out _); var b1 = P(i + 1, k + 1, out _); var ua = new Vector2(-1, ring[i].c); var ub = new Vector2(-1, ring[i + 1].c); V(a0, n0, ua); V(b0, n0, ub); V(a1, n1, ua); V(a1, n1, ua); V(b0, n0, ub); V(b1, n1, ub); }
        var up = Vector3.Up; var tail = new Vector2(-1, 0.75f); V(new(-0.02f, 0.012f, 0.12f), up, tail); V(new(0.02f, 0.012f, 0.12f), up, tail); V(new(0.065f, 0.008f, 0.29f), up, tail); V(new(-0.02f, 0.012f, 0.12f), up, tail); V(new(0.065f, 0.008f, 0.29f), up, tail); V(new(-0.065f, 0.008f, 0.29f), up, tail);
        var wing = new (float x, float a, float b, float w)[] { (0.04f, -0.105f, 0.070f, 0), (0.16f, -0.135f, 0.070f, 0.25f), (0.27f, -0.150f, 0.055f, 0.5f), (0.40f, -0.095f, 0.045f, 0.8f), (0.50f, 0.005f, 0.030f, 1) };
        foreach (int s in new[] { -1, 1 }) for (int i = 0; i + 1 < wing.Length; i++) { var (p, q) = (wing[i], wing[i + 1]); Vector3 A(float x, float z) => new(s * x, 0.03f, z); var u0 = new Vector2(p.w, 1); var u1 = new Vector2(q.w, 1); V(A(p.x, p.a), up, u0); V(A(q.x, q.a), up, u1); V(A(q.x, q.b), up, u1); V(A(p.x, p.a), up, u0); V(A(q.x, q.b), up, u1); V(A(p.x, p.b), up, u0); }
        foreach (int s in new[] { -1, 1 }) { var leg = new Vector2(-2, 1); float x = s * 0.028f; V(new(x - 0.006f, 0, 0.01f), up, leg); V(new(x + 0.006f, 0, 0.01f), up, leg); V(new(x, -0.155f, -0.01f), up, leg); V(new(x, 0, 0), up, leg); V(new(x, 0, 0.014f), up, leg); V(new(x, -0.155f, -0.01f), up, leg); V(new(x - 0.016f, -0.153f, -0.045f), up, leg); V(new(x + 0.016f, -0.153f, -0.045f), up, leg); V(new(x, -0.153f, 0.01f), up, leg); } // legs and feet, out only on the ground
        return st.Commit();
    }

    /// <summary>One frame: "move" is how many seconds pass in the streets, "far" how far away the camera is.</summary>
    public void Step(float dt, float move, Vector3 focus, float far, float hour, bool map)
    {
        bool on = !map && far < 900; _show.Visible = on && _flocks.Count > 0; if (!on) { if (_flocks.Count > 0) _flocks.Clear(); _fresh = true; return; }
        _within = Math.Clamp(far * 1.1f, 32, 150); long t0 = System.Diagnostics.Stopwatch.GetTimestamp(); bool day = hour is > 5.8f and < 19.8f; var at = new Vector2(focus.X, focus.Z);
        if (_from.DistanceTo(at) > 260) { _flocks.Clear(); _fresh = true; _next = 0; } if (_from.DistanceTo(at) > 60 || _fresh) _from = at; if ((_next -= dt) < 0) { _next = 0.4f; if (day && (move > 0 || _fresh)) { int n = Count, most = Most; for (int i = 0; i < (_fresh ? 24 : 1) && n < most * 0.9f; i++) if (Come(at, most - n)) n = Count; _fresh = false; } }
        if (move > 0) { move = Math.Min(move, 0.12f); foreach (var f in _flocks) { if (!day) f.Away = true; Fly(f, move, at); } }
        _flocks.RemoveAll(f => f.B.Count == 0 || Flat(f.M == Mode.Ground ? f.Land : f.P).DistanceTo(at) > (f.Away ? 300 : 430)); Draw(); Ms = (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
    }
    static Vector2 Flat(Vector3 v) => new(v.X, v.Z); float Ground(Vector2 p) => Math.Max(W.Water, _c.Hf.Sample(p.X, p.Y));
    /// <summary>The highest thing around a spot.</summary>
    float Top(Vector2 p, float r) { float t = Ground(p); foreach (var b in _c.BuildingsIn(new Rect2(p, Vector2.Zero).Grow(r))) t = Math.Max(t, b.Y + (BuildingFactory.Shape(b.Shape)?.Height ?? BuildingFactory.HeightFor(b.Look, b.Spec.Stage))); return t; }
    bool Sea(Vector2 p) => W.Inside(p.X, p.Y, 0) && _c.Hf.Sample(p.X, p.Y) < W.Water - 0.5f;

    // ------------------------------------------------------------ who comes

    bool Come(Vector2 at, int room)
    {
        // By the water mostly gulls, in town mostly pigeons.
        int wet = 0; for (int i = 0; i < 12; i++) if (Sea(at + Vector2.FromAngle(i * MathF.Tau / 12) * (i % 2 == 0 ? 160 : 320))) wet++; float g = wet / 12f, roll = (float)_r.NextDouble();
        var k = g > 0.25f && _c.Here.Climate == 1 && roll < 0.12f && !_flocks.Any(q => q.K == Kind.Pelican) ? Kind.Pelican : roll < 0.12f + g * 1.4f ? Kind.Gull : roll < 0.80f ? Kind.Pigeon : Kind.Crow;
        int n = Math.Min(room, k switch { Kind.Pigeon => _r.Next(5, 13), Kind.Gull => _r.Next(2, 6), Kind.Crow => _r.Next(2, 4), _ => _r.Next(4, 8) }); if (n < 2) return false;
        var f = new Flock { K = k }; var p = at + Vector2.FromAngle(F(0, MathF.Tau)) * (_fresh ? F(20, 200) : F(260, 330)); if (!W.Inside(p.X, p.Y, 30)) return false; float y = Top(p, 25) + F(10, 26); f.P = new(p.X, y, p.Y); NewGoal(f, at); var d = Flat(f.Goal - f.P).Normalized(); f.V = new Vector3(d.X, 0, d.Y) * Fast(k); f.Until = F(5, 30);
        for (int i = 0; i < n; i++)
        {
            var b = new Bird { Size = Span(k) * F(0.9f, 1.1f), Rate = Rate(k) * F(0.9f, 1.12f), Beat = F(0, 6.28f), Burst = F(0, 3) };
            if (k == Kind.Pelican) b.Off = new(i * 1.1f, 0, i * 3.0f); else { float r = k == Kind.Gull ? 9 : 1.3f * MathF.Sqrt(n) + 1; b.Off = new(F(-r, r), F(-r, r) * 0.35f, F(-r, r) * 1.2f); }
            float t = F(0.8f, 1.15f); b.C = k switch { Kind.Pigeon => _r.Next(12) switch { 0 => new Color(0.82f, 0.81f, 0.78f), 1 or 2 => new Color(0.34f, 0.25f, 0.21f), 3 => new Color(0.16f, 0.17f, 0.20f), _ => new Color(0.36f * t, 0.39f * t, 0.45f * t) }, Kind.Gull => _r.Next(4) == 0 ? new Color(0.52f, 0.47f, 0.41f) : new Color(0.93f, 0.93f, 0.92f), Kind.Crow => new Color(0.035f, 0.035f, 0.045f), _ => new Color(0.30f * t, 0.27f * t, 0.24f * t) };
            b.P = f.P + Turned(f, b.Off); b.V = f.V; f.B.Add(b);
        }
        // Some are already down when the player arrives.
        if (_fresh && k != Kind.Pelican && _r.NextDouble() < 0.55 && Spot(f, at, _within)) { f.M = Mode.Ground; f.Until = F(6, 60); foreach (var b in f.B) { b.P = b.Spot; b.V = default; b.Down = true; b.Fold = 1; b.Hard = 0; b.Yaw = F(0, 6.28f); } }
        _flocks.Add(f); return true;
    }
    void NewGoal(Flock f, Vector2 at)
    {
        for (int i = 0; i < 8; i++) { var p = at + Vector2.FromAngle(F(0, MathF.Tau)) * F(40, f.K == Kind.Pelican ? 260 : 150); f.Goal = new(p.X, 0, p.Y); if (f.K is Kind.Pigeon or Kind.Crow || Sea(p)) break; }
    }
    /// <summary>A place to come down with a clear way in: a pavement, a path in a park, or the beach.</summary>
    bool Spot(Flock f, Vector2 at, float within)
    {
        for (int i = 0; i < 26; i++)
        {
            Vector3 land, along; Func<Vector3> one; float high = 0.13f; Vector2? over = null;
            if (f.K == Kind.Gull)
            {
                var p = at + Vector2.FromAngle(F(0, MathF.Tau)) * F(5, within); if (!W.Inside(p.X, p.Y, 40)) continue; float y = _c.Hf.Sample(p.X, p.Y); if (y < W.Water + 0.35f || y > W.Water + 3.2f || _c.Net.Nearest(p, 16, out _) != null || Top(p, 14) > y + 1) continue;
                float a = F(0, 6.28f); land = new(p.X, y, p.Y); along = new(MathF.Cos(a), 0, MathF.Sin(a)); one = () => { var q = p + new Vector2(F(-7, 7), F(-7, 7)); return new(q.X, Math.Max(W.Water, _c.Hf.Sample(q.X, q.Y)) + 0.02f, q.Y); };
            }
            else if (_r.Next(3) == 0 && _life.ParkPath(_r, at, within, out var pp, out var pd)) { land = pp; along = pd; var side = new Vector3(-pd.Z, 0, pd.X); one = () => land + along * F(-3.2f, 3.2f) + side * F(-0.8f, 0.8f) + Vector3.Up * 0.03f; }
            else
            {
                var es = _c.Net.EdgesIn(new Rect2(at, Vector2.Zero).Grow(within)); RoadEdge e = null; int seen = 0; foreach (var x in es) if ((x.T.IsPath || x.T.HasWalk) && !x.T.Fast && x.C.IsLine && !x.AnyBridge && x.Length - x.CutA - x.CutB > 34 && x.C.At(x.Length / 2).DistanceTo(at) < within + 30 && _r.Next(++seen) == 0) e = x; if (e == null) return false;
                float s = F(e.CutA + 12, e.Length - e.CutB - 12); if (e.CrossNear(s, 8)) continue; int sd = _r.Next(2) * 2 - 1; float off = e.T.IsPath ? 0 : e.T.WalkOffset * sd, lat = e.T.IsPath ? 0.8f : 0.7f; land = e.Pos(s, off) + Vector3.Up * high; over = e.C.At(s); /* they come in over the middle of the street */ var d = e.C.Dir(s) * (_r.Next(2) * 2 - 1); along = new(d.X, 0, d.Y); one = () => { float q = Math.Clamp(s + F(-4.5f, 4.5f), e.CutA + 2, e.Length - e.CutB - 2); return e.Pos(q, off + F(-lat, lat)) + Vector3.Up * high; };
            }
            // They need an open lane in the air, longer between tall buildings.
            var l2 = over ?? Flat(land); float roof = Top(l2, 24) - land.Y; if (roof > 110) continue; float far = 34 + roof * 1.3f; if (roof > 25) { var end = l2 + Flat(along) * far; roof = Math.Max(roof, Top(end, 16) - land.Y); if (roof > 125) continue; } bool free = true; for (float q = 14; q < far && free; q += 11) { var p = l2 + Flat(along) * q; if (!W.Inside(p.X, p.Y, 10) || Top(p, 2) > land.Y + 3 + q * 0.4f || _c.Net.DeckOver(p, land.Y, 3) < 1e6f) free = false; } if (!free) continue;
            f.Land = land; f.Along = along; f.Roof = roof; f.Goal = new Vector3(l2.X, land.Y + roof + 7, l2.Y) + along * far; foreach (var b in f.B) b.Spot = one(); return true;
        }
        return false;
    }

    // ------------------------------------------------------------ flying

    /// <summary>A place in the flock, turned the way it flies: x to the right, z behind.</summary>
    static Vector3 Turned(Flock f, Vector3 o) { var d = new Vector2(f.V.X, f.V.Z); d = d.LengthSquared() < 0.01f ? Vector2.Right : d.Normalized(); return new Vector3(-d.Y * o.X - d.X * o.Z, o.Y, d.X * o.X - d.Y * o.Z); }
    void Off(Flock f) { f.M = Mode.Cruise; f.Clock = 0; f.Until = F(18, 50); f.P = f.Land + Vector3.Up * 2.5f; f.V = f.Along * 7 + Vector3.Up * 5; f.Goal = f.Land + f.Along * (60 + f.Roof * 1.5f); f.Turn = 0; f.Down = 2.4f; foreach (var b in f.B) if (b.Down) { b.Wait = F(0, 0.7f); b.Down = false; b.Hard = 1; } }

    void Fly(Flock f, float dt, Vector2 at)
    {
        f.Clock += dt; float cruise = Fast(f.K) * (f.Away ? 1.3f : 1);
        if (f.M == Mode.Ground) { Peck(f, dt); if (f.M == Mode.Ground) return; }
        // The one the others follow.
        f.Down = Math.Max(0, f.Down - dt); var here = Flat(f.P); var to = Flat(f.Goal) - here; float left = to.Length();
        if (f.M == Mode.Cruise) { if (f.Away) { if (f.Clock > 1) { f.Goal = new(here.X + f.V.X * 60, 0, here.Y + f.V.Z * 60); f.Clock = 0; } } else if (left < 22) NewGoal(f, at); if (!f.Away && f.Clock > f.Until && f.K != Kind.Pelican) { f.Clock = 0; f.Until = F(10, 30); Tried++; if (Spot(f, at, _within)) { Found++; f.M = Mode.Approach; f.Until = 40; } } }
        else if (f.M == Mode.Approach) { if (left < 9 && MathF.Abs(f.Goal.Y - f.P.Y) < 14) { f.M = Mode.Landing; f.Clock = 0; } else if (f.Clock > f.Until || f.Away) { Late++; f.M = Mode.Cruise; f.Clock = 0; f.Until = F(10, 30); NewGoal(f, at); } }
        Vector3 want; float turn = f.K == Kind.Pigeon ? 1.5f : f.K == Kind.Crow ? 1.2f : 0.7f;
        if (f.M == Mode.Landing) { var go = f.Land + Vector3.Up * 1.2f - f.P; want = go.Normalized() * Math.Clamp(go.Length() * 0.5f, 4, cruise); f.V = f.V.MoveToward(want, dt * 9); }
        else
        {
            // Over the roofs, and around what is too tall to climb over in time.
            if ((f.Look -= dt) < 0 && f.Down <= 0) { f.Look = 0.35f; float yaw = MathF.Atan2(to.Y, to.X); f.Turn = 0; float best = 1e9f; foreach (float a in new[] { 0f, 0.6f, -0.6f, 1.2f, -1.2f, 2f, -2f }) { var d = Vector2.FromAngle(yaw + a); float top = 0; foreach (float q in new[] { 8f, 24, 42, 62, 90 }) top = Math.Max(top, Top(here + d * q, 11) - q * 0.4f); if (top < best - 3) { best = top; f.Turn = a; } if (top < f.P.Y + 6) break; } float roof = Top(here, 7); foreach (float q in new[] { 16f, 34, 54, 80, 110 }) roof = Math.Max(roof, Top(here + Vector2.FromAngle(yaw + f.Turn) * q, 11)); f.Roof = Math.Max(roof + 7, Ground(here) + (f.K switch { Kind.Pelican => 9, Kind.Gull => 24, Kind.Crow => 17, _ => 20 }) + 5 * MathF.Sin(f.Clock * 0.21f + f.B.Count)); }
            var dir = Vector2.FromAngle(MathF.Atan2(to.Y, to.X) + f.Turn); var now = new Vector2(f.V.X, f.V.Z); if (now.LengthSquared() < 0.01f) now = dir; float off = now.AngleTo(dir); if (f.Roof > f.P.Y + 12 && f.Down <= 0) cruise *= 0.6f; /* slower while it climbs along a tower */ var next = now.Rotated(Math.Clamp(off, -turn * dt, turn * dt)).Normalized() * Mathf.MoveToward(now.Length(), cruise, dt * 5);
            float high = f.M == Mode.Approach ? Math.Max(f.Goal.Y, left < 25 ? 0 : f.Roof) : f.Roof; if (f.Down > 0) high = f.P.Y + 20; f.V = new(next.X, Mathf.MoveToward(f.V.Y, Math.Clamp((high - f.P.Y) * 0.7f, f.M == Mode.Approach ? -9 : -5, high - f.P.Y > 14 ? 9.5f : 6), dt * 9), next.Y);
        }
        f.P += f.V * dt; int down = 0; bool last = f.M == Mode.Landing;
        foreach (var b in f.B)
        {
            if (b.Wait > 0) { b.Wait -= dt; continue; } bool own = last && Flat(f.P).DistanceTo(Flat(f.Land)) < 16; Vector3 aim = own ? b.Spot : f.P + Turned(f, b.Off * (last ? 0.4f : Math.Min(1, 0.35f + f.Clock * 0.08f))) + new Vector3(MathF.Sin(f.Clock * 0.9f + b.Off.X * 3), MathF.Sin(f.Clock * 1.3f + b.Off.Z * 2) * 0.5f, MathF.Cos(f.Clock * 0.8f + b.Off.Z * 3)) * (f.K == Kind.Pelican ? 0.15f : 0.7f), lead = own ? default : f.V;
            if (b.Down) { down++; Settle(b, dt); continue; } if (Glide(b, aim, lead, own, dt, cruise)) { down++; Landed++; }
        }
        if (last && (down == f.B.Count || f.Clock > 22)) { /* late ones still glide in, see Peck */ f.M = Mode.Ground; f.Clock = 0; f.Until = F(20, 80); }
    }
    /// <summary>One bird flies towards a place, or down to its own spot. True once it stands there.</summary>
    bool Glide(Bird b, Vector3 aim, Vector3 lead, bool own, float dt, float cruise)
    {
        var gap = aim - b.P; float d = gap.Length(); if (own && d < 0.25f) { b.Down = true; b.P = b.Spot; b.Yaw = MathF.Atan2(b.V.Z, b.V.X); b.V = default; b.Bank = 0; return true; }
        var want = own ? gap / Math.Max(0.01f, d) * Math.Clamp(d * 1.3f, 1.2f, cruise * 0.9f) : lead + gap * 1.1f; if (want.Length() > cruise * 1.5f) want = want.Normalized() * cruise * 1.5f; var was = b.V; b.V = b.V.MoveToward(want, dt * (own ? 14 : 11)); b.P += b.V * dt; var acc = (b.V - was) / Math.Max(0.001f, dt); var fw = Flat(b.V); if (fw.LengthSquared() > 0.05f) { fw = fw.Normalized(); b.Bank = Mathf.Lerp(b.Bank, Math.Clamp((acc.X * -fw.Y + acc.Z * fw.X) * 0.09f, -0.9f, 0.9f), Math.Min(1, dt * 4)); }
        // Wings beat when it climbs or brakes, and in bursts with a glide between them.
        bool big = b.Rate < 3; b.Burst -= dt; if (b.Burst < (big ? -3.2f : -0.5f)) b.Burst = big ? F(1, 2.6f) : F(1.5f, 4); bool beat = b.V.Y > 0.6f || own && d < 7 || b.Burst > 0; b.Hard = Mathf.MoveToward(b.Hard, beat ? own ? 1.1f : 0.9f : 0.03f, dt * 4); b.Beat += dt * b.Rate * MathF.Tau * (own && d < 5 ? 1.35f : 1) * (b.Hard > 0.05f ? 1 : 0); b.Fold = Mathf.MoveToward(b.Fold, 0, dt * 6); b.Peck = 0; return false;
    }
    static void Settle(Bird b, float dt) { b.Hard = Mathf.MoveToward(b.Hard, 0, dt * 5); b.Fold = Mathf.MoveToward(b.Fold, 1, dt * 4); }

    /// <summary>On the ground: a few steps, a peck, and up and away when somebody comes too close.</summary>
    void Peck(Flock f, float dt)
    {
        bool go = f.Clock > f.Until || f.Away; f.Look -= dt; if (f.Look < 0)
        {
            f.Look = 0.15f; int near = 0; foreach (var w in _life.Walkers.Concat<Actor>(_life.Idlers))
            {
                if (w.Pos.DistanceSquaredTo(f.Land) > 150) continue; foreach (var b in f.B) if (b.Down && w.Pos.DistanceSquaredTo(b.P) < 2.4f) { near++; var a = Flat(b.P - w.Pos).Normalized(); if (a == default) a = Vector2.Right; var t = Flat(b.P) + a.Rotated(F(-0.7f, 0.7f)) * F(1.6f, 3f); b.Spot = OnLine(f, new(t.X, b.P.Y, t.Y)); b.Down = false; b.V = (b.Spot - b.P).Normalized() * 2 + Vector3.Up * 2.2f; }
            }
            if (near >= Math.Max(3, f.B.Count / 4) || near > 0 && _r.Next(9) == 0) { go = true; Scared++; }
        }
        if (go) { Off(f); return; }
        foreach (var b in f.B)
        {
            if (!b.Down) { Glide(b, b.Spot, default, true, dt, 5); continue; } Settle(b, dt); if (b.Wait > 0) { b.Wait -= dt; b.Peck = Mathf.MoveToward(b.Peck, b.Burst > 0.5f ? 0.5f + 0.5f * MathF.Sin(b.Wait * 13) : 0, dt * 9); continue; }
            // Next: peck where it stands, look around, or walk on a little.
            if (b.V == default) { b.Burst = (float)_r.NextDouble(); if (b.Burst > 0.35f) { b.Wait = F(0.4f, 1.8f); b.Yaw += F(-0.5f, 0.5f); } else { b.Yaw += F(-1.4f, 1.4f); var p = b.P + new Vector3(MathF.Cos(b.Yaw), 0, MathF.Sin(b.Yaw)) * F(0.3f, 1.1f); p = OnLine(f, p); var d = p - b.P; if (d.LengthSquared() < 0.01f) continue; b.Yaw = MathF.Atan2(d.Z, d.X); b.Spot = p; b.V = d.Normalized() * 0.32f; } }
            else { b.P += b.V * dt; b.Peck = 0.12f + 0.12f * MathF.Sin(f.Clock * 22 + b.Off.X); if ((b.Spot - b.P).Dot(b.V) <= 0) b.V = default; }
        }
    }
    /// <summary>Keeps somebody on the strip where the flock came down, so nobody walks into the road or a wall, at the height of the ground there.</summary>
    Vector3 OnLine(Flock f, Vector3 p)
    {
        if (f.K == Kind.Gull) { p.Y = Math.Max(W.Water, _c.Hf.Sample(p.X, p.Z)) + 0.02f; return p; } var o = p - f.Land; var side = new Vector3(-f.Along.Z, 0, f.Along.X); float a = Math.Clamp(o.Dot(f.Along), -7, 7), s = Math.Clamp(o.Dot(side), -0.8f, 0.8f); var q = f.Land + f.Along * a + side * s; var e = _c.Net.Nearest(Flat(q), 14, out float at, x => x.T.HasWalk || x.T.IsPath); if (e != null) { float h = e.HeightAt(at) + 0.13f; if (MathF.Abs(h - f.Land.Y) < 1.5f && MathF.Abs(e.HeightAt(e.C.Closest(Flat(f.Land), out _)) + 0.13f - f.Land.Y) < 0.05f) q.Y = h; } return q;
    }

    void Draw()
    {
        int n = 0, most = Most + 24; if (_mm.InstanceCount != most) { _mm.InstanceCount = most; _buf = new float[most * Size]; }
        foreach (var f in _flocks) foreach (var b in f.B)
        {
            if (n >= most) break; Vector3 fw; bool fly = !b.Down && b.V.LengthSquared() > 0.3f; if (fly) { fw = b.V.Normalized(); fw.Y *= 0.6f; fw = fw.Normalized(); } else fw = new Vector3(MathF.Cos(b.Yaw), 0, MathF.Sin(b.Yaw)); float dip = fly ? 0 : b.Peck * 0.85f - 0.20f; if (!fly) fw = (fw - Vector3.Up * dip).Normalized();
            var r = fw.Cross(Vector3.Up).Normalized(); var u = r.Cross(fw); if (fly && b.Bank != 0) { float c = MathF.Cos(b.Bank), s = MathF.Sin(b.Bank); (r, u) = (r * c - u * s, u * c + r * s); }
            float k = b.Size, o = f.K == Kind.Gull ? 0.75f : f.K == Kind.Pigeon ? 0.88f : 1; int i = n++ * Size; var p = b.P + (fly ? default : Vector3.Up * k * 0.15f); var q = _buf;
            q[i] = r.X * k; q[i + 1] = u.X * k; q[i + 2] = -fw.X * k; q[i + 3] = p.X; q[i + 4] = r.Y * k; q[i + 5] = u.Y * k; q[i + 6] = -fw.Y * k; q[i + 7] = p.Y; q[i + 8] = r.Z * k; q[i + 9] = u.Z * k; q[i + 10] = -fw.Z * k; q[i + 11] = p.Z; q[i + 12] = b.C.R; q[i + 13] = b.C.G; q[i + 14] = b.C.B; q[i + 15] = 1; q[i + 16] = b.Beat % MathF.Tau; q[i + 17] = b.Hard; q[i + 18] = b.Fold; q[i + 19] = o;
        }
        _mm.VisibleInstanceCount = n; if (n > 0) RenderingServer.MultimeshSetBuffer(_mm.GetRid(), _buf);
    }
}

public partial class Life
{
    /// <summary>Somewhere on a path in one of the parks near the camera, and which way the path runs there.</summary>
    internal bool ParkPath(Random r, Vector2 at, float within, out Vector3 p, out Vector3 along)
    {
        p = along = default; Trail w = null; int n = 0; foreach (var h in _places.Values) if (h.Park && h.Ways != null && Flat(h.Mid).DistanceTo(at) < within) foreach (var t in h.Ways) if (t != null && t.Length > 10 && r.Next(++n) == 0) w = t; if (w == null) return false; p = w.On(w.Length * (0.2f + 0.6f * (float)r.NextDouble()), out along); return along.LengthSquared() > 0.5f;
    }
}