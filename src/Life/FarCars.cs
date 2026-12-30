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
    static int Limit => Gfx.Preset switch { GfxPreset.High => 16000, GfxPreset.Ultra => 70000 /* all of a city of half a million in the rush */, _ => 0 };
    public static bool On => Limit > 0;

    public void Init(City c)
    {
        _c = _city = c; _run.Clear(); _mat = new() { Shader = GD.Load<Shader>("res://shaders/far_car.gdshader") }; _glow = new() { Shader = GD.Load<Shader>("res://shaders/far_car_glow.gdshader") };
        _mm = new() { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = Shape() };
        // Both draw the same list, once as boxes and once as lamps.
        _body = Show(_mm, _mat); _lampMesh = new() { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = VehicleRenderer.LampMesh() }; _lamps = Show(_lampMesh, _glow);
    }
    /// <summary>A car in twenty triangles: the body, and the cabin on top of it, whose sides are glass (UV: 1 on the cabin, 1 on glass). x, y and z run from -0.5 to 0.5 with the front at +z; far_car.gdshader makes a truck out of it by stretching the cabin over the whole length.</summary>
    static ArrayMesh Shape()
    {
        var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles);
        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float cabin, float glass) { var n = (c - a).Cross(b - a).Normalized(); foreach (var v in new[] { a, b, c, a, c, d }) { st.SetNormal(n); st.SetUV(new Vector2(cabin, glass)); st.AddVertex(v); } }
        void Box(float x0, float x1, float y0, float y1, float z0, float z1, float t0, float t1, float tx, float cabin) // t: where the roof begins and ends, tx: half its width
        {
            Vector3 P(int x, int y, int z) => new(y == 0 ? x == 0 ? x0 : x1 : x == 0 ? -tx : tx, y == 0 ? y0 : y1, y == 0 ? z == 0 ? z0 : z1 : z == 0 ? t0 : t1);
            Quad(P(0, 1, 0), P(1, 1, 0), P(1, 1, 1), P(0, 1, 1), cabin, 0); Quad(P(0, 0, 1), P(0, 1, 1), P(1, 1, 1), P(1, 0, 1), cabin, cabin); Quad(P(1, 0, 0), P(1, 1, 0), P(0, 1, 0), P(0, 0, 0), cabin, cabin); Quad(P(1, 0, 1), P(1, 1, 1), P(1, 1, 0), P(1, 0, 0), cabin, cabin); Quad(P(0, 0, 0), P(0, 1, 0), P(0, 1, 1), P(0, 0, 1), cabin, cabin);
        }
        Box(-0.5f, 0.5f, -0.5f, 0.08f, -0.5f, 0.5f, -0.5f, 0.5f, 0.5f, 0); Box(-0.47f, 0.47f, 0.08f, 0.5f, -0.36f, 0.24f, -0.26f, 0.08f, 0.40f, 1); return st.Commit();
    }
    MultiMesh _lampMesh;
    MultiMeshInstance3D Show(MultiMesh m, Material mat) { var i = new MultiMeshInstance3D { Multimesh = m, MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = new Aabb(new Vector3(-500, -200, -500), new Vector3(W.Size + 1000, 2500, W.Size + 1000)), Visible = false }; AddChild(i); return i; }

    /// <summary>One frame. "move" is how many seconds traffic moves on; real cars are drawn within "real" metres of "at".</summary>
    public void Step(float dt, float move, Vector2 at, float real, bool map)
    {
        if (Near >= 0) real = Near; _clock += move; Clock = _clock; /* also under the map: Life puts its cars where these would be by now */ bool on = On && !map; _body.Visible = on && Shown > 0; _lamps.Visible = _body.Visible && Gfx.Night > 0.15f; if (!on) { _edges = null; _wait = 0; return; }
        var near = new Vector3(at.X, at.Y, real); _mat.SetShaderParameter("clock", _clock); _mat.SetShaderParameter("near_at", near); _glow.SetShaderParameter("clock", _clock); _glow.SetShaderParameter("near_at", near);
        // Freeways and ramps have a circle of their own: Life says how far their cars are there.
        var fast = new Vector3(at.X, at.Y, Life.FreewayReal < 0 || Near >= 0 ? real : Life.FreewayReal); _mat.SetShaderParameter("near_fast", fast); _glow.SetShaderParameter("near_fast", fast);
        if (_edges == null) { if ((_wait -= dt) > 0 && (OldOrder || at.DistanceTo(_from) < 500)) return; _edges = Order(at); _at = _n = 0; _most = Limit; _full = 1e9f; if (_buf.Length != _most * Size) _buf = new float[_most * Size]; }
        // A part of the city each frame, then all of it goes to the graphics card at once.
        int stop = Opening.On ? int.MaxValue : _n + 2500; long began = System.Diagnostics.Stopwatch.GetTimestamp(); while (_at < _edges.Length && _n < stop) { Fill(_edges[_at++]); if (_at % 64 == 0 && !Opening.On && _edges.Length >= City.BigFrom && System.Diagnostics.Stopwatch.GetElapsedTime(began).TotalMilliseconds > 3) break; /* most roads of a county are empty, but they are many */ } if (_at < _edges.Length) return;
        _edges = null; _wait = 2.5f; Shown = _n; if (Note) { _has.Clear(); _has.UnionWith(_next); _next.Clear(); } foreach (var m in new[] { _mm, _lampMesh }) { if (m.InstanceCount != _most) m.InstanceCount = _most; m.VisibleInstanceCount = _n; if (_n > 0) RenderingServer.MultimeshSetBuffer(m.GetRid(), _buf); }
    }

    /// <summary>For tests: roads in the order they were built, as in 4.5. In a big city the cars ran out before the newest roads got any, wherever those were.</summary>
    public static bool OldOrder;
    /// <summary>How far around the player every road has the cars that belong there; beyond it they ran out.</summary>
    public float Full => MathF.Min(_full, W.Size * 2); float _full = 1e9f; Vector2 _from; readonly int[] _ring = new int[66]; RoadEdge[] _roads; (Vector2, Vector2)[] _ends; byte[] _in; int _endsFor = -1, _endsOf;
    /// <summary>All roads, those around the player first, in rings of 250 metres. When there are more cars than can be drawn, they run out far away and not next door.</summary>
    RoadEdge[] Order(Vector2 at)
    {
        _from = at; if (OldOrder) return _c.Net.Edges.Values.Where(e => !e.T.IsPath).ToArray();
        // Where they are is kept until roads change: a hundred thousand of them lie all over the memory, and looking at each took twenty milliseconds.
        if (_ends == null || _endsFor != _c.RoadsVersion || _endsOf != _c.Net.Edges.Count) { _endsFor = _c.RoadsVersion; _endsOf = _c.Net.Edges.Count; _roads = _c.Net.Edges.Values.Where(e => !e.T.IsPath).ToArray(); _ends = _roads.Select(e => (e.A.P, e.B.P)).ToArray(); _in = new byte[_roads.Length]; }
        Array.Clear(_ring); for (int i = 0; i < _ends.Length; i++) { var (a, b) = _ends[i]; float d = MathF.Min(((a + b) / 2).DistanceSquaredTo(at), MathF.Min(a.DistanceSquaredTo(at), b.DistanceSquaredTo(at))); int r = _in[i] = (byte)Math.Clamp((int)(MathF.Sqrt(d) / 250), 0, 63); _ring[r + 1]++; }
        for (int i = 1; i < _ring.Length; i++) _ring[i] += _ring[i - 1]; var l = new RoadEdge[_roads.Length]; for (int i = 0; i < _roads.Length; i++) l[_ring[_in[i]]++] = _roads[i]; return l;
    }

    static uint Mix(uint x) { x ^= x >> 16; x *= 0x7feb352d; x ^= x >> 15; x *= 0x846ca68b; return x ^ x >> 16; }
    static float Part(uint x) => (Mix(x) & 0xffff) / 65536f;

    static uint Seed(RoadEdge e, int w, int ln) => Mix((uint)(e.Id * 64 + w * 32 + ln)); static float Pace(RoadEdge e) => e.T.SpeedKmh / 3.6f * 0.75f;
    /// <summary>Where on its lane a driving car starts, 0 to 1. Steps of the golden ratio keep them apart however many there are, and nobody jumps when one more comes.</summary>
    static float Phase(uint seed, uint r, int i, int a) => Part(seed) + i * 0.618034f + (Part(r + 1) - 0.5f) * 0.35f / Math.Max(1, a);
    /// <summary>The same for a slow freeway, where cars are close together: every car has a place of its own, a car and a half long, and the places are taken in an order that keeps them spread.</summary>
    static int Places(float len, float cars) { int n = Math.Max(1, (int)(len / 11.5f)); return cars < n * 0.95f ? n : Math.Max(1, (int)(len / 7.4f)); } static float Slot(uint seed, int i, int n) { int k = Math.Max(1, (int)(n * 0.618f)); while (Gcd(k, n) != 1) k++; return Part(seed) + (float)((long)i * k % n) / n; } static int Gcd(int a, int b) { while (b != 0) (a, b) = (b, a % b); return a; }
    /// <summary>When a freeway gets slower or faster, its cars go on from where they are: speed and offset of each direction that has ever been slow.</summary>
    static readonly System.Collections.Generic.Dictionary<int, (float v, float off)> _run = new(); static float Shift(int key, float usual, float v, float len) { if (!_run.TryGetValue(key, out var r)) { if (v == usual) return 0; r = (usual, 0); } if (r.v == v) return r.off; float off = r.off + Clock * (r.v - v) / len; off -= MathF.Floor(off); _run[key] = (v, off); return off; }
    static float Clock; static City _city; static byte[] _paintNo;
    /// <summary>Where the driving cars of one lane are at this moment, along the road in the direction they drive, and their paint (255: a truck). The same sum as in Fill and far_car.gdshaderinc: Life puts its cars there, so that nobody jumps when they take over.</summary>
    public static void Spots(RoadEdge e, int w, int ln, float hour, System.Collections.Generic.List<(float s, byte paint)> into)
    {
        if (e.C.Links != null) { SpotsAlong(e, w, ln, hour, into); return; } into.Clear(); int lanes = e.CarLanes(w); if (ln < 0 || ln >= lanes || e.Length < 8) return; var (moving, wait, _) = Life.OnRoad(e, w, hour); wait -= Life.InLine(e, w); float len = e.Length, trucks = e.Trucks[w] / (e.Cars[w] + e.Trucks[w] + 0.01f); uint seed = Seed(e, w, ln); float share = _city == null ? 1 : _city.Creep(e, w), per = (share < 1 ? moving + wait : moving) * Share(e, w, ln, lanes); int most = share < 1 ? Places(len, per) : int.MaxValue, a = Math.Min(most, (int)(per + Part(seed + 1))); var run = _run.TryGetValue(e.Id * 2 + w, out var got) ? got : (v: Pace(e), off: 0f);
        Paints();
        for (int i = 0; i < a; i++) { uint r = Mix(seed + 7919u * (uint)(i + 3)); bool truck = Part(r + 5) < trucks; float u = (share < 1 ? Slot(seed, i, most) : Phase(seed, r, i, a)) + run.off; u -= MathF.Floor(u); u += Clock * run.v / len; float s = (u - MathF.Floor(u)) * len; if (s < len - Math.Max(truck ? 11 : 4.7f, (int)(Life.LineIn(e, w, ln) + Part(seed + 2)) * Junctions.Room)) into.Add((s, truck ? (byte)255 : _paintNo[Math.Min(999, (int)(Part(r) * 1000))])); }
    }

    static void Paints() { if (_paintNo == null) { var l = new byte[1000]; byte no = 0; var last = VehicleRenderer.PaintOf(0); for (int i = 0; i < 1000; i++) { var c = VehicleRenderer.PaintOf((i + 0.5f) / 1000); if (c != last) { no++; last = c; } l[i] = no; } _paintNo = l; } } // PaintOf goes through the paints in order
    /// <summary>A road that winds is a few arcs one behind the other for the graphics card, each with its share of the cars, which start over at its end like on any road. Where the cars of one of its lanes are on each: the same sums as above.</summary>
    static void SpotsAlong(RoadEdge e, int w, int ln, float hour, System.Collections.Generic.List<(float s, byte paint)> into)
    {
        into.Clear(); int lanes = e.CarLanes(w); if (ln < 0 || ln >= lanes || e.Length < 8) return; Paints(); var (moving, wait, _) = Life.OnRoad(e, w, hour); wait -= Life.InLine(e, w); float trucks = e.Trucks[w] / (e.Cars[w] + e.Trucks[w] + 0.01f), share = _city == null ? 1 : _city.Creep(e, w), all = (share < 1 ? moving + wait : moving) * Share(e, w, ln, lanes); var runs = e.C.Links.Loose;
        for (int q = 0; q < runs.Length; q++)
        {
            var (from, len, _) = runs[q]; if (len < 8) continue; if (w == 1) from = e.Length - from - len; uint seed = Mix(Seed(e, w, ln) + 977u * (uint)q); float per = all * len / e.Length; int most = share < 1 ? Places(len, per) : int.MaxValue, a = Math.Min(most, (int)(per + Part(seed + 1))); var run = _run.TryGetValue(Key(e, w, q), out var got) ? got : (v: Pace(e), off: 0f);
            for (int i = 0; i < a; i++) { uint r = Mix(seed + 7919u * (uint)(i + 3)); bool truck = Part(r + 5) < trucks; float u = (share < 1 ? Slot(seed, i, most) : Phase(seed, r, i, a)) + run.off; u -= MathF.Floor(u); u += Clock * run.v / len; float s = (u - MathF.Floor(u)) * len; if (s < len - (truck ? 11 : 4.7f)) into.Add((from + s, truck ? (byte)255 : _paintNo[Math.Min(999, (int)(Part(r) * 1000))])); }
        }
    }
    static int Key(RoadEdge e, int w, int q) => e.Id * 2 + w + (q << 23);
    /// <summary>The same roads in the list that is drawn. Who waits stands at the end, and what does not fit there on the arc before.</summary>
    void FillAlong(RoadEdge e)
    {
        var runs = e.C.Links.Loose; float h = _c.Hour; for (int w = 0; w < (e.T.OneWay ? 1 : 2); w++)
        {
            int lanes = e.CarLanes(w); if (lanes == 0) continue; var (moving, wait, light) = Life.OnRoad(e, w, h); float line = Life.InLine(e, w); wait = Math.Max(0, wait - line); float share = _c.Creep(e, w); if (share < 1) { moving += wait; wait = 0; } wait += Math.Min(light, e.Length * lanes / Junctions.Room * 0.3f); float trucks = e.Trucks[w] / (e.Cars[w] + e.Trucks[w] + 0.01f), v = Pace(e) * share;
            for (int ln = 0; ln < lanes; ln++)
            {
                float rest = wait / lanes + Life.LineIn(e, w, ln), side = Lanes.Offset(e, w, ln, 1e4f), all = moving * Share(e, w, ln, lanes); for (int k = runs.Length - 1; k >= 0; k--)
                {
                    int q = w == 0 ? k : runs.Length - 1 - k; var (from, len, c) = runs[q]; if (len < 8) continue; float bend = c.IsArc ? c.Sweep / len : 0, shift = Shift(Key(e, w, q), Pace(e), v, len); var y = new Vector4(e.HeightAt(from), e.HeightAt(from + len / 3), e.HeightAt(from + len * 2 / 3), e.HeightAt(from + len)); if (w == 1) { bend = -bend; y = new(y.W, y.Z, y.Y, y.X); } var p = w == 0 ? c.A : c.B; var d = w == 0 ? c.Dir(0) : -c.Dir(c.Length);
                    uint seed = Mix(Seed(e, w, ln) + 977u * (uint)q); float go = all * len / e.Length, room = Math.Max(0, (len - 12) / Junctions.Room), stand = Math.Clamp(rest, 0, room); rest -= stand; if (rest < 0.5f) rest = 0; float off = Part(seed); int most = share < 1 ? Places(len, go) : int.MaxValue, a = Math.Min(most, (int)(go + Part(seed + 1))), b = (int)(stand + (stand > 0 || k == runs.Length - 1 ? Part(seed + 2) : 0));
                    for (int i = 0; i < a + b; i++)
                    {
                        if (_n >= _most) { if (_full > 1e8f) _full = e.C.At(e.Length / 2).DistanceTo(_from); return; } uint r = Mix(seed + 7919u * (uint)(i + 3)); bool truck = Part(r + 5) < trucks; var col = truck ? new Color(0.68f, 0.68f, 0.67f) : VehicleRenderer.PaintOf(Part(r)); int o = _n++ * Size; var f = _buf; float phase = i < a ? (share < 1 ? Slot(seed, i, most) : Phase(seed, r, i, a)) + shift : off;
                        f[o] = p.X; f[o + 1] = p.Y; f[o + 2] = MathF.Atan2(d.Y, d.X); f[o + 3] = bend; f[o + 4] = y.X; f[o + 5] = y.Y; f[o + 6] = y.Z; f[o + 7] = y.W; f[o + 8] = len; f[o + 9] = side; f[o + 10] = v; f[o + 11] = phase - MathF.Floor(phase); f[o + 12] = col.R; f[o + 13] = col.G; f[o + 14] = col.B; f[o + 15] = e.T.Fast ? 0 : 1; f[o + 16] = b * Junctions.Room; f[o + 17] = i < a ? -1 : i - a + 1; f[o + 18] = truck ? 2.5f : 1.85f; f[o + 19] = truck ? 11 : 4.7f;
                    }
                }
            }
        }
    }

    /// <summary>For tests: the roads that have cars in the list that is drawn now.</summary>
    public System.Collections.Generic.HashSet<int> Roads() => new(_has); readonly System.Collections.Generic.HashSet<int> _has = new(), _next = new();
    void Fill(RoadEdge e) { int was = _n; Fill1(e); if (Note && _n > was) _next.Add(e.Id); }
    /// <summary>The part of the driving cars that keeps to this lane: all lanes the same, but few or none where the line for an exit stands.</summary>
    static float Share(RoadEdge e, int w, int ln, int lanes) { if (Life.InLine(e, w) < 0.5f) return 1f / lanes; float all = 0; for (int i = 0; i < lanes; i++) all += Life.Free(e, w, i); return all < 0.2f ? 1f / lanes : Life.Free(e, w, ln) / all; }
    public static bool Note; /// <summary>For tests: this many metres instead of the circle Life says, to see the distant cars close up.</summary>
    public static float Near = -1;
    void Fill1(RoadEdge e)
    {
        if (e.Length < 8 || !_c.Net.Edges.ContainsKey(e.Id)) return; if (e.C.Links != null) { FillAlong(e); return; } float len = e.Length, h = _c.Hour; var y = new Vector4(e.HeightAt(0), e.HeightAt(len / 3), e.HeightAt(len * 2 / 3), e.HeightAt(len)); float bend = e.C.IsArc ? e.C.Sweep / len : 0;
        for (int w = 0; w < (e.T.OneWay ? 1 : 2); w++)
        {
            int lanes = e.CarLanes(w); if (lanes == 0) continue; var (moving, wait, light) = Life.OnRoad(e, w, h); float line = Life.InLine(e, w); wait = Math.Max(0, wait - line); float share = _c.Creep(e, w); if (share < 1) { moving += wait; wait = 0; } wait += Math.Min(light, len * lanes / Junctions.Room * 0.3f); float trucks = e.Trucks[w] / (e.Cars[w] + e.Trucks[w] + 0.01f), v = Pace(e) * share, shift = Shift(e.Id * 2 + w, Pace(e), v, len);
            var p = w == 0 ? e.C.A : e.C.B; var d = w == 0 ? e.C.Dir(0) : -e.C.Dir(len); float dir = MathF.Atan2(d.Y, d.X), k = w == 0 ? bend : -bend; var hy = w == 0 ? y : new Vector4(y.W, y.Z, y.Y, y.X);
            for (int ln = 0; ln < lanes || line > 0.5f && ln == lanes && ln == Life.ExitLane(e, w) /* the exit lane beside the freeway */; ln++)
            {
                uint seed = Seed(e, w, ln); float go = ln < lanes ? moving * Share(e, w, ln, lanes) : 0, stand = Math.Min((ln < lanes ? wait / lanes : 0) + Life.LineIn(e, w, ln), (len - 12) / Junctions.Room), off = Part(seed); int most = share < 1 ? Places(len, go) : int.MaxValue, a = Math.Min(most, (int)(go + Part(seed + 1))), b = (int)(Math.Max(0, stand) + Part(seed + 2)); float side = Lanes.Offset(e, w, ln, 1e4f);
                for (int i = 0; i < a + b; i++)
                {
                    if (_n >= _most) { if (_full > 1e8f) _full = e.C.At(len / 2).DistanceTo(_from); return; } uint r = Mix(seed + 7919u * (uint)(i + 3)); bool truck = Part(r + 5) < trucks; var c = truck ? new Color(0.68f, 0.68f, 0.67f) : VehicleRenderer.PaintOf(Part(r)); int o = _n++ * Size; var f = _buf;
                    float phase = i < a ? (share < 1 ? Slot(seed, i, most) : Phase(seed, r, i, a)) + shift : off;
                    f[o] = p.X; f[o + 1] = p.Y; f[o + 2] = dir; f[o + 3] = k; f[o + 4] = hy.X; f[o + 5] = hy.Y; f[o + 6] = hy.Z; f[o + 7] = hy.W; f[o + 8] = len; f[o + 9] = side; f[o + 10] = v; f[o + 11] = phase - MathF.Floor(phase);
                    f[o + 12] = c.R; f[o + 13] = c.G; f[o + 14] = c.B; f[o + 15] = e.T.Fast ? 0 : 1; /* which circle counts */ f[o + 16] = b * Junctions.Room; f[o + 17] = i < a ? -1 : i - a + 1; f[o + 18] = truck ? 2.5f : 1.85f; f[o + 19] = truck ? 11 : 4.7f;
                }
            }
        }
    }
}