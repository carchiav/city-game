using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Draws the road network in 256 m chunks, with lamps, signals, signs and bridge piers as instanced props.</summary>
public partial class RoadView : Node3D
{
    const float Chunk = 256f; static int N => W.Tiles * 16;
    public const int DataW = 128, KerbW = 512, KerbH = DataW * DataW / 16; // one square of SlotTexture; the kerbs have 32 bytes for each road, see City.KerbMarks
    RoadNetwork _net; HeightField _hf;
    ShaderMaterial _mat; public ShaderMaterial GhostMat;
    readonly Dictionary<int, MeshInstance3D> _meshes = new();
    readonly Dictionary<(int chunk, int prop), MultiMeshInstance3D> _props = new();
    readonly HashSet<int> _dirty = new();
    /// <summary>What the shader knows about each road: traffic and highlight, parking places in front of driveways, lane arrows.</summary>
    public SlotTexture Data { get; private set; } public SlotTexture Kerbs { get; private set; } public SlotTexture Arrows { get; private set; }
    Mesh[] _propMesh; Material _signalMat;
    public const float LampStep = 36f;

    enum Prop { Lamp, LampDouble, Signal, StopSign, Pier, PathLamp, Bench, TramSpan, TramPole, TramWire, RightArrow, Count }

    void Again() { foreach (var e in _net.Edges.Values) _dirty.Add(ChunkOf(e.C.At(e.Length / 2))); }
    public override void _ExitTree() => Gfx.Changed -= Again;
    public void Init(RoadNetwork net, HeightField hf)
    {
        _net = net; _hf = hf;
        _mat = Make("res://shaders/road.gdshader"); _mat.SetShaderParameter("players", Session.Lights); GhostMat = Make("res://shaders/road_ghost.gdshader");
        Data = new(DataW, DataW, Image.Format.Rgba8, "road_data", _mat, GhostMat); Kerbs = new(KerbW, KerbH, Image.Format.R8, "kerb_data", _mat); Arrows = new(DataW, DataW, Image.Format.Rgba8, "lane_data", _mat); Hold();
        BuildPropMeshes();
        net.Changed += OnChanged; net.Repainted += (l, k) => { foreach (var e in l) _dirty.Add(ChunkOf(e.C.At(e.Length / 2))); foreach (var n in k) _dirty.Add(ChunkOf(n.P)); };
        foreach (var e in net.Edges.Values) _dirty.Add(ChunkOf(e.C.At(e.Length / 2)));
        foreach (var n in net.Nodes.Values) _dirty.Add(ChunkOf(n.P));
        Gfx.Changed += Again;
    }

    static ShaderMaterial Make(string path)
    {
        var m = new ShaderMaterial { Shader = GD.Load<Shader>(path) };
        m.SetShaderParameter("asphalt_col", GD.Load<Texture2D>("res://assets/textures/asphalt_a/color.jpg"));
        m.SetShaderParameter("asphalt_nrm", GD.Load<Texture2D>("res://assets/textures/asphalt_a/normal.jpg"));
        m.SetShaderParameter("concrete_col", GD.Load<Texture2D>("res://assets/textures/concrete/color.jpg"));
        m.SetShaderParameter("grass_col", GD.Load<Texture2D>("res://assets/textures/grass_a/color.jpg"));
        return m;
    }

    static int ChunkOf(Vector2 p) => Math.Clamp((int)(p.Y / Chunk), 0, N - 1) * N + Math.Clamp((int)(p.X / Chunk), 0, N - 1);

    void OnChanged(HashSet<RoadEdge> edges, HashSet<RoadNode> nodes, HashSet<int> removed, Rect2 rect)
    {
        foreach (var e in edges) _dirty.Add(ChunkOf(e.C.At(e.Length / 2)));
        foreach (var n in nodes) { _dirty.Add(ChunkOf(n.P)); if (n.Shape == JunctionShape.Merge) foreach (var e in RoadMesher.Around(n)) _dirty.Add(ChunkOf(e.C.At(e.Length / 2))); }
        // Removed edges leave no reference, so refresh every chunk the edit touched.
        int x0 = Math.Clamp((int)(rect.Position.X / Chunk), 0, N - 1), x1 = Math.Clamp((int)(rect.End.X / Chunk), 0, N - 1);
        int z0 = Math.Clamp((int)(rect.Position.Y / Chunk), 0, N - 1), z1 = Math.Clamp((int)(rect.End.Y / Chunk), 0, N - 1);
        for (int z = z0; z <= z1; z++) for (int x = x0; x <= x1; x++) _dirty.Add(z * N + x); Bridges(rect);
    }
    /// <summary>Something below may have changed: the pillars of the bridges over it find their places again. A long bridge is often drawn with another chunk than the one it crosses here.</summary>
    void Bridges(Rect2 rect) { foreach (var e in _net.EdgesIn(rect)) if (e.AnyBridge) _dirty.Add(ChunkOf(e.C.At(e.Length / 2))); }
    /// <summary>What the view beside this one draws: the tracks for the roads, the roads for the tracks. Null where there is only one, as in some tests.</summary>
    RoadNetwork Other
    {
        get { if (_other == null && GetParent() is { } up) foreach (var x in up.GetChildren()) if (x is RoadView { _net: not null } v && v != this) { _other = v._net; _other.Changed += (_, _, _, rect) => Bridges(rect); break; } return _other; }
    }
    RoadNetwork _other;

    /// <summary>Squares of streets that are still to be drawn.</summary>
    public int Waiting => _dirty.Count;
    public override void _Process(double delta)
    { using var _lapse = City.Lapse("frame RoadView");
        if (_dirty.Count == 0) return;
        // A few after an edit, so building a road never makes the picture stumble; as many as fit when a city opens.
        var sw = System.Diagnostics.Stopwatch.StartNew(); double room = Opening.On ? Opening.Room : _dirty.Count > 60 ? 20 : 4; foreach (int c in _dirty) { Rebuild(c); _dirty.Remove(c); if (sw.Elapsed.TotalMilliseconds > room) break; }
    }

    /// <summary>Redraws the lights of junctions whose timing changed.</summary>
    public void Refresh(IEnumerable<RoadNode> nodes) { foreach (var n in nodes) if (_lamps.TryGetValue(n.Id, out var l)) foreach (var (m, at, leg) in l) { int i = leg % RightSide; if (IsInstanceValid(m) && at < m.InstanceCount && i < n.Legs.Length) m.SetInstanceCustomData(at, leg >= RightSide ? SignalPhase.RightLamp(n, i) : Timing(n, i)); } }
    /// <summary>Added to the number of an arm in _lamps: the small lamp of its right arrow, not its lights.</summary>
    const int RightSide = 1000; readonly List<(int node, int leg, Color timing)> _rightOf = new();
    /// <summary>The lights at a crosswalk between two junctions. People press a button there, so the lamp is told what to show: 2 green, 1 yellow, 0 red.</summary>
    public void Blink(int edge, int mark, int on) { if (_lamps.TryGetValue(-edge, out var l)) foreach (var (m, at, leg) in l) if (leg / 2 == mark && IsInstanceValid(m) && at < m.InstanceCount) m.SetInstanceCustomData(at, new Color(on, -1, 1, 0)); }
    /// <summary>For tests and for a picture drawn anew: what the light at this crosswalk shows now.</summary>
    public Func<int, float, int> LightNow;
    void CrossProps(RoadEdge e, List<Transform3D>[] props, List<Color> custom)
    {
        foreach (float c in e.Cross) for (int w = 0; w < (e.T.OneWay ? 1 : 2); w++) { float s = c + (w == 0 ? -2.7f : 2.7f); int sg = w == 0 ? 1 : -1; props[(int)Prop.Signal].Add(new Transform3D(Facing(e.C.Dir(s) * sg), e.Pos(s, (e.T.Asphalt + 0.75f) * sg) + Vector3.Up * 0.1f)); custom.Add(new Color((LightNow?.Invoke(e.Id, c) ?? 0) switch { 0 => 2, 1 => 1, _ => 0 }, -1, 1, 0)); _lampOf.Add((-e.Id, (int)(c * 10) * 2 + w)); }
    }
    public void SetTrafficView(float v) => _mat.SetShaderParameter("traffic_view", v);

    /// <summary>Per-road data for the shader: congestion (0..1.5 mapped to 0..1), volume and highlight.</summary>
    public void SetData(int slot, float congestion, float volume, float highlight)
    {
        int i = slot * 4; var d = Data.Bits; if (i < 0 || i >= d.Length) return;
        d[i] = (byte)(Math.Clamp(congestion / 1.5f, 0, 1) * 255); d[i + 1] = (byte)(Math.Clamp(volume, 0, 1) * 255); d[i + 2] = (byte)(highlight * 255); d[i + 3] = 255;
    }
    public void SetHighlight(int slot, float h) { if (slot >= 0 && slot * 4 < Data.Bits.Length) Data.Bits[slot * 4 + 2] = (byte)(h * 255); }
    /// <summary>Makes room for every road there is. Before anything is drawn or set, or the shader would look beyond the end.</summary>
    public void Hold() { int n = _net.Slots; Data.Hold(n); Kerbs.Hold(n); Arrows.Hold(n); }
    public void PushData() => Data.Push();

    void Rebuild(int chunk)
    {
        Hold(); _lampOf.Clear(); _rightOf.Clear(); var buf = new RoadBuf(); var far = new RoadBuf { Far = true }; bool shade = false; var props = new List<Transform3D>[(int)Prop.Count]; var custom = new List<Color>();
        for (int i = 0; i < props.Length; i++) props[i] = new();
        var area = new Rect2(chunk % N * Chunk, chunk / N * Chunk, Chunk, Chunk);
        var nodes = new HashSet<RoadNode>();
        foreach (var e in _net.EdgesIn(area))
        {
            if (e.T.IsSubway) continue; nodes.Add(e.A); nodes.Add(e.B);
            if (ChunkOf(e.C.At(e.Length / 2)) != chunk) continue;
            int flags = RoadMesher.EdgeFlags(e); RoadMesher.Edge(buf, e, flags); RoadMesher.Edge(far, e, flags); shade |= e.AnyBridge || !e.T.HasWalk && !e.T.IsPath;
            EdgeProps(e, props); CrossProps(e, props, custom);
        }
        foreach (var n in nodes)
        {
            if (ChunkOf(n.P) != chunk) continue;
            RoadMesher.Node(buf, n); RoadMesher.Node(far, n);
            NodeProps(n, props, custom); if (n.Legs.Length > 1) foreach (var (a, b, c, d) in City.RailCorners(n)) { int k = Math.Clamp((int)(a.DistanceTo(d) / 3), 1, 12); for (int i = 0; i < k; i++) Wire(props, Life.Bez(a, b, c, d, i / (float)k), Life.Bez(a, b, c, d, (i + 1) / (float)k)); }
        }
        if (!_meshes.TryGetValue(chunk, out var mi))
        {
            if (buf.Count == 0 && !_props.Keys.Any(k => k.chunk == chunk)) return;
            mi = new MeshInstance3D(); AddChild(mi); _meshes[chunk] = mi;
        }
        var origin = new Vector3(area.Position.X, 0, area.Position.Y);
        for (int i = 0; i < buf.P.Count; i++) buf.P[i] -= origin; for (int i = 0; i < far.P.Count; i++) far.P[i] -= origin;
        mi.Position = origin; mi.Mesh = buf.Count > 0 ? buf.ToMesh(_mat, far) : null; mi.CastShadow = shade ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off; // a kerb casts no shadow worth drawing, a bridge or a barrier does

        for (int p = 0; p < props.Length; p++)
        {
            var key = (chunk, p);
            if (!_props.TryGetValue(key, out var mm))
            {
                if (props[p].Count == 0) continue;
                mm = new MultiMeshInstance3D { VisibilityRangeEnd = p == (int)Prop.Pier ? 6000 : (p >= (int)Prop.PathLamp && p != (int)Prop.RightArrow ? 420 : 750) * Gfx.Reach, VisibilityRangeEndMargin = 40, CastShadow = p is (int)Prop.StopSign or (int)Prop.TramSpan or (int)Prop.TramPole or (int)Prop.TramWire ? GeometryInstance3D.ShadowCastingSetting.Off : GeometryInstance3D.ShadowCastingSetting.On };
                AddChild(mm); _props[key] = mm;
            }
            mm.Position = origin;
            var m = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = p is (int)Prop.Signal or (int)Prop.RightArrow, Mesh = _propMesh[p] };
            m.InstanceCount = props[p].Count;
            for (int i = 0; i < props[p].Count; i++)
            {
                var t = props[p][i]; t.Origin -= origin; m.SetInstanceTransform(i, t);
                if (p is (int)Prop.Signal or (int)Prop.RightArrow) { bool right = p == (int)Prop.RightArrow; m.SetInstanceCustomData(i, right ? _rightOf[i].timing : custom[i]); var (node, leg) = right ? (_rightOf[i].node, _rightOf[i].leg) : _lampOf[i]; if (!_lamps.TryGetValue(node, out var ll)) _lamps[node] = ll = new(); ll.RemoveAll(x => x.leg == leg); ll.Add((m, i, leg)); }
            }
            mm.Multimesh = m;
        }
    }

    static Basis Facing(Vector2 dir)
    {
        // Local -Z points along dir, +X to its right.
        var f = new Vector3(dir.X, 0, dir.Y); var r = new Vector3(-dir.Y, 0, dir.X);
        return new Basis(r, Vector3.Up, -f);
    }

    void EdgeProps(RoadEdge e, List<Transform3D>[] props)
    {
        var t = e.T; float len = e.Length;
        if (t.IsPath)
        {
            float edge = t.Asphalt + 0.22f; bool broad = t.Kind == RoadKind.Promenade; for (float s = 14; s < len - e.CutB - 1; s += 28)
            {
                if (s < e.CutA + 1) continue; if (broad) { for (int sd = -1; sd <= 1; sd += 2) { props[(int)Prop.PathLamp].Add(new Transform3D(Facing(-e.C.Right(s) * sd), e.Pos(s, edge * sd) + Vector3.Up * 0.08f)); foreach (float d in new[] { 7f, 12f }) if (s + d < len - e.CutB - 2 && !e.BridgeAt(s + d)) props[(int)Prop.Bench].Add(new Transform3D(Facing(-e.C.Right(s + d) * sd), e.Pos(s + d, (t.Asphalt - 0.75f) * sd) + Vector3.Up * 0.14f)); } continue; }
                props[(int)Prop.PathLamp].Add(new Transform3D(Facing(-e.C.Right(s)), e.Pos(s, 1.72f) + Vector3.Up * 0.08f));
                float b = s + 9; if (((int)(s / 28) & 1) == 0 && b < len - e.CutB - 2 && !e.BridgeAt(b)) props[(int)Prop.Bench].Add(new Transform3D(Facing(e.C.Right(b)), e.Pos(b, -1.9f) + Vector3.Up * 0.1f));
            }
        }
        else if (t.Kind != RoadKind.Ramp && !t.IsRail)
        {
            var walls = RoadMesher.Openings(e); for (int k = 0; k * LampStep * 0.5f + 9f < len - e.CutB - 1.5f; k++)
            {
                float s = 9f + k * LampStep * 0.5f; if (s < e.CutA + 1.5f || e.SignNear(s, e.T.MedianHalf > 1 ? 14 : 2.4f) /* a sign over the street, or one in the median that a lamp would hide */) continue;
                bool rightSide = (k & 1) == 0; float ground = e.HeightAt(s); if (_net.DeckOver(e.C.Offset(s, t.Divided ? 0 : (t.Asphalt + 0.5f) * (rightSide ? 1 : -1)), ground, 2.5f, e) < ground + 11.5f) continue; // it would stick up through the road above
                if (t.Divided)
                {
                    if (!rightSide || TramTurn.Open(e, s, 0.6f)) continue;
                    props[(int)Prop.LampDouble].Add(new Transform3D(Facing(e.C.Dir(s)), e.Pos(s) + Vector3.Up * 0.1f)); continue;
                }
                if (walls != null && walls.Any(w => w.side == (rightSide ? 1 : -1) && s > w.a - 1 && s < w.b + 1)) continue; if (e.CrossNear(s, 1.8f)) continue; float off = (t.HasWalk ? t.Asphalt + 0.55f : t.Asphalt + 0.5f + e.Extra(s, rightSide ? 1 : -1)) * (rightSide ? 1 : -1);
                // The arm reaches over the road: local -Z looks from the pole towards the centre line.
                var toward = e.C.Right(s) * (rightSide ? -1 : 1);
                props[(int)Prop.Lamp].Add(new Transform3D(Facing(toward), e.Pos(s, off) + Vector3.Up * 0.1f));
            }
        }
        if (e.Has(RoadOpt.Tram))
        {
            // Poles and overhead wires, one span at a time.
            float s0 = e.CutA, s1 = len - e.CutB; int n = Math.Max(1, (int)MathF.Round((s1 - s0) / (!e.C.IsLine ? 11f : 30f))); float wide = t.Asphalt + 0.9f;
            for (int i = 0; i < n; i++) { var a = e.Pos(Mathf.Lerp(s0, s1, i / (float)n)); var b = e.Pos(Mathf.Lerp(s0, s1, (i + 1) / (float)n)); var f = (b - a).Normalized(); var r = f.Cross(Vector3.Up).Normalized(); float rail = t.LaneOffset(0); if (e.Has(RoadOpt.TramBack)) rail = -rail; if (t.OneWay || e.Has(RoadOpt.OneRail)) Wire(props, a + r * rail, b + r * rail); else props[(int)Prop.TramSpan].Add(new Transform3D(new Basis(r * (rail / 2.4f), Vector3.Up, -f * a.DistanceTo(b)), a)); props[(int)Prop.TramPole].Add(new Transform3D(new Basis(r * (wide / 8f), Vector3.Up, -f), a)); }
            // Where streetcars turn back, one more wire follows the rails around.
            for (byte way = 0; way < 2; way++)
            {
                if ((e.Turns & (way == 0 ? 10 : 5)) == 0) continue; var turn = new TramTurn(e, way); float u0 = turn.Round ? TramTurn.Lead : 0, u1 = turn.L - u0; int k = Math.Max(1, (int)((u1 - u0) / 2.5f)); for (int i = 0; i < k; i++) Wire(props, turn.Spot(Mathf.Lerp(u0, u1, i / (float)k)), turn.Spot(Mathf.Lerp(u0, u1, (i + 1) / (float)k)));
                if (!turn.Round) continue; float mid = TramTurn.Set + TramTurn.Radius(t); var at = e.Pos(way == 0 ? s1 - mid : s0 + mid); var dir = e.C.Dir(way == 0 ? s1 - mid : s0 + mid); var fw = new Vector3(dir.X, 0, dir.Y); props[(int)Prop.TramPole].Add(new Transform3D(new Basis(fw.Cross(Vector3.Up).Normalized() * (wide / 8f), Vector3.Up, -fw), at));
            }
        }
        foreach (var (s, foot, h) in Piers(e, _hf, _net, Other)) { var p = e.C.At(s); var b = Facing(e.C.Dir(s)); props[(int)Prop.Pier].Add(new Transform3D(new Basis(b.X * (t.Half / 8f), b.Y * h, b.Z), new Vector3(p.X, foot, p.Y))); }
    }

    /// <summary>A piece of overhead wire from one point of the rails to another.</summary>
    static void Wire(List<Transform3D>[] props, Vector3 a, Vector3 b) { var f = b - a; float l = f.Length(); if (l < 0.05f) return; f /= l; props[(int)Prop.TramWire].Add(new Transform3D(new Basis(f.Cross(Vector3.Up).Normalized(), Vector3.Up, -f * l), a)); }

    /// <summary>The two legs of a pillar, for a road 16 m wide: from the middle of the road to their inner and outer side, and half as thick as they are along it. Wider roads have wider pillars.</summary>
    public const float LegIn = 2.85f, LegOut = 4.35f, LegDeep = 0.8f; const float Span = 28, Most = 44; /// <summary>Meters from one pillar to the next: 28 for ordinary bridges, up to 70 where the road is 50 m and more above its footings. A high bridge on short spans looks like a comb.</summary>
    static float SpanAt(float high) => Span + 42 * Math.Clamp((high - 16) / 34, 0, 1);
    /// <summary>
    /// The pillars of a bridge: where along it, how high its foot lies and how tall it is. One every 28 m. Where a leg would stand on a road or on tracks below, the pillar moves up to 12 m along
    /// or is left out. Only where that leaves a long stretch without any it may stand on the sidewalk or the verge, but never in the lanes.
    /// </summary>
    public static List<(float s, float foot, float high)> Piers(RoadEdge e, HeightField hf, RoadNetwork net, RoadNetwork other)
    {
        var l = new List<(float s, float foot, float high)>(); if (!e.AnyBridge) return l; float len = e.Length, k = e.T.Half / 8f; var below = new List<RoadEdge>(); foreach (var n in new[] { net, other }) if (n != null) foreach (var o in n.EdgesIn(e.C.Bounds(e.T.Half))) if (o != e && !o.T.IsSubway) below.Add(o);
        // 2: clear of everything, 1: clear of lanes and tracks, 0: in the way, -1: no pillar needed here.
        int Fits(float s, out float foot, out float high)
        {
            foot = high = 0; if (s < 4 || s > len - 4 || !e.BridgeAt(s)) return -1; var p = e.Pos(s); float g = hf.Sample(p.X, p.Z); if (p.Y - g + 0.05f < 2.2f) return -1; int fits = 2; var along = e.C.Dir(s) * LegDeep; for (int side = -1; side <= 1; side += 2) for (int i = 0; i < 4; i++) for (int j = -1; j <= 1; j++)
            {
                var q = e.C.Offset(s, side * Mathf.Lerp(LegIn, LegOut, i / 3f) * k) + along * j; g = Math.Min(g, hf.Sample(q.X, q.Y)); foreach (var o in below)
                {
                    float at = o.C.Closest(q, out float d); if (d > o.Side + 0.5f || o.HeightAt(at) > p.Y - 1.5f) continue; bool lanes = o.T.IsRail || o.BridgeAt(at) || d < o.T.Asphalt + 0.5f || o.Side > o.T.Half && d < o.T.Asphalt + o.T.MergeW + 0.5f; if (lanes) return 0; fits = 1;
                }
            }
            foot = g - 1.5f; high = p.Y - 1.45f - foot; return fits;
        }
        for (float s = 14, step; s < len - 8; s += step) { step = Span; for (int i = 0; i < 13; i++) { float at = s + (i + 1) / 2 * ((i & 1) == 0 ? -2 : 2); int fits = Fits(at, out float foot, out float high); if (i == 0 && fits < 0) break; if (fits < 2 || l.Count > 0 && at - l[^1].s < 16) continue; l.Add((at, foot, high)); step = SpanAt(high); break; } }
        for (float a = 0, b = 2; b <= len; b += 2)
        {
            if (e.BridgeAt(b) && b + 2 <= len && !l.Exists(q => MathF.Abs(q.s - b) <= 1)) continue; bool more = false; if (b - a >= Most && b - a >= Most - Span + SpanAt(e.Pos((a + b) / 2) is var mid ? mid.Y - hf.Sample(mid.X, mid.Z) : 0)) for (int j = 0; j * 2 < b - a - 32 && !more; j++) { float at = (a + b) / 2 + (j + 1) / 2 * ((j & 1) == 0 ? -2 : 2); if (Fits(at, out float foot, out float high) < 1) continue; l.Add((at, foot, high)); more = true; } if (more) b = a; else a = b;
        }
        l.Sort((a, b) => a.s.CompareTo(b.s)); return l;
    }

    /// <summary>What a lamp needs to know, small enough for its four numbers: where in the round we are, how long it is, its green (negative for the side road), and both arrows.</summary>
    static Color Timing(RoadNode n, int leg) => SignalPhase.Lamp(n, leg);
    readonly List<(int node, int leg)> _lampOf = new(); readonly Dictionary<int, List<(MultiMesh m, int at, int leg)>> _lamps = new();
    void NodeProps(RoadNode n, List<Transform3D>[] props, List<Color> signalData)
    {
        if (n.Control == NodeControl.None) return;
        for (int i = 0; i < n.Legs.Length; i++)
        {
            var l = n.Legs[i]; if (!l.CanArrive || !l.E.T.HasWalk || !l.Stop) continue;
            // Arriving traffic keeps right, which is the left side of the leg seen from the node.
            float s = Math.Min(l.Cut + 0.8f, l.E.Length * 0.5f);
            var p = l.Off(s, -(l.E.T.Asphalt + 0.75f));
            var basis = Facing(-l.Dir(s)); var pos = new Vector3(p.X, l.Y(s) + 0.1f, p.Y);
            if (n.Control == NodeControl.Signals)
            {
                props[(int)Prop.Signal].Add(new Transform3D(basis, pos));
                signalData.Add(Timing(n, i)); _lampOf.Add((n.Id, i));
                if (SignalPhase.HasRight(n, i)) { props[(int)Prop.RightArrow].Add(new Transform3D(basis, pos)); _rightOf.Add((n.Id, i + RightSide, SignalPhase.RightLamp(n, i))); }
            }
            else props[(int)Prop.StopSign].Add(new Transform3D(basis, pos));
        }
    }

    // ------------------------------------------------------------ prop shapes

    static void Box(SurfaceTool st, Vector3 c, Vector3 size, Color col)
    {
        var h = size * 0.5f;
        var dirs = new[] { Vector3.Right, Vector3.Left, Vector3.Up, Vector3.Down, Vector3.Back, Vector3.Forward };
        foreach (var d in dirs)
        {
            var u = MathF.Abs(d.Y) > 0.5f ? Vector3.Right : Vector3.Up; var v = d.Cross(u);
            var o = c + d * h; var uu = u * h; var vv = v * h;
            void P(Vector3 q) { st.SetColor(col); st.SetNormal(d); st.AddVertex(q); }
            P(o - uu - vv); P(o - uu + vv); P(o + uu + vv); P(o - uu - vv); P(o + uu + vv); P(o + uu - vv);
        }
    }

    static void Tube(SurfaceTool st, Vector3 a, Vector3 b, float ra, float rb, Color col, int n = 8)
    {
        var ax = (b - a).Normalized(); var u = MathF.Abs(ax.Y) > 0.9f ? Vector3.Right : Vector3.Up.Cross(ax).Normalized(); var v = ax.Cross(u);
        for (int i = 0; i < n; i++)
        {
            float t0 = MathF.Tau * i / n, t1 = MathF.Tau * (i + 1) / n;
            var d0 = u * MathF.Cos(t0) + v * MathF.Sin(t0); var d1 = u * MathF.Cos(t1) + v * MathF.Sin(t1);
            void P(Vector3 q, Vector3 nn) { st.SetColor(col); st.SetNormal(nn); st.AddVertex(q); }
            P(a + d0 * ra, d0); P(b + d1 * rb, d1); P(b + d0 * rb, d0); P(a + d0 * ra, d0); P(a + d1 * ra, d1); P(b + d1 * rb, d1);
        }
    }

    void BuildPropMeshes()
    {
        _signalMat = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/road_props.gdshader") };
        _propMesh = new Mesh[(int)Prop.Count];
        // Vertex colour alpha picks the material: 1 painted metal, 0.8 lamp glass, 0.6/0.5/0.4 red/amber/green lens, 0.2 concrete.
        var steel = new Color(0.20f, 0.22f, 0.24f, 1); var lamp = new Color(1, 0.9f, 0.7f, 0.8f); var concrete = new Color(0.62f, 0.61f, 0.58f, 0.2f);
        SurfaceTool St() { var s = new SurfaceTool(); s.Begin(Mesh.PrimitiveType.Triangles); return s; }
        ArrayMesh End(SurfaceTool s) { s.Index(); var m = s.Commit(); m.SurfaceSetMaterial(0, _signalMat); return m; }

        var a = St();
        Tube(a, Vector3.Zero, new(0, 0.6f, 0), 0.13f, 0.11f, steel); Tube(a, new(0, 0.6f, 0), new(0, 7.6f, 0), 0.085f, 0.055f, steel);
        Tube(a, new(0, 7.5f, 0), new(0, 8.1f, -0.7f), 0.045f, 0.04f, steel, 6); Tube(a, new(0, 8.1f, -0.7f), new(0, 8.2f, -1.9f), 0.04f, 0.035f, steel, 6);
        Box(a, new(0, 8.2f, -2.2f), new(0.24f, 0.10f, 0.75f), steel); Box(a, new(0, 8.14f, -2.2f), new(0.18f, 0.03f, 0.6f), lamp);
        _propMesh[(int)Prop.Lamp] = End(a);

        a = St();
        Tube(a, Vector3.Zero, new(0, 0.7f, 0), 0.16f, 0.13f, steel); Tube(a, new(0, 0.7f, 0), new(0, 9.4f, 0), 0.10f, 0.065f, steel);
        for (int sd = -1; sd <= 1; sd += 2)
        {
            Tube(a, new(0, 9.2f, 0), new(sd * 2.6f, 9.75f, 0), 0.05f, 0.04f, steel, 6);
            Box(a, new(sd * 3.0f, 9.78f, 0), new(0.85f, 0.11f, 0.28f), steel); Box(a, new(sd * 3.0f, 9.71f, 0), new(0.7f, 0.03f, 0.2f), lamp);
        }
        _propMesh[(int)Prop.LampDouble] = End(a);

        // Signal: pole with a mast arm over the arriving lanes. Local -Z is the driving direction, so -X points to the centre line.
        a = St();
        Tube(a, Vector3.Zero, new(0, 5.9f, 0), 0.12f, 0.085f, steel); Tube(a, new(0, 5.6f, 0), new(-4.6f, 6.0f, 0), 0.075f, 0.05f, steel, 6);
        void Head(Vector3 p)
        {
            Box(a, p, new(0.36f, 1.05f, 0.22f), new Color(0.05f, 0.05f, 0.05f, 1));
            Box(a, p + new Vector3(0, 0, -0.10f), new(0.52f, 1.25f, 0.02f), new Color(0.03f, 0.03f, 0.03f, 1));
            for (int q = 0; q < 3; q++) Box(a, p + new Vector3(0, 0.33f - q * 0.33f, 0.115f), new(0.22f, 0.22f, 0.03f), new Color(q == 0 ? 1 : q == 1 ? 1 : 0.1f, q == 0 ? 0.08f : q == 1 ? 0.6f : 1, q == 2 ? 0.45f : 0.02f, 0.6f - q * 0.1f));
        }
        Head(new(-3.0f, 5.62f, 0)); Head(new(-0.02f, 3.4f, 0.15f));
        // The arrow for cars turning left hangs over the inner lane. Its lenses are marked a little darker, and it hides where there is no arrow.
        Box(a, new(-4.45f, 5.50f, 0), new(0.36f, 1.05f, 0.22f), new Color(0.05f, 0.05f, 0.05f, 0.95f)); for (int q = 0; q < 3; q++) { var c = new Color(q == 0 ? 1 : q == 1 ? 1 : 0.1f, q == 0 ? 0.08f : q == 1 ? 0.6f : 1, q == 2 ? 0.45f : 0.02f, 0.38f - q * 0.04f); float y = 5.83f - q * 0.33f; Box(a, new(-4.43f, y, 0.115f), new(0.15f, 0.05f, 0.03f), c); Box(a, new(-4.51f, y + 0.035f, 0.115f), new(0.05f, 0.11f, 0.03f), c); Box(a, new(-4.51f, y - 0.035f, 0.115f), new(0.05f, 0.11f, 0.03f), c); }
        _propMesh[(int)Prop.Signal] = End(a);

        // The right arrow: a small lamp of two lenses beside the one on the pole, amber and green. It is dark while there is no arrow, and then the big lights count.
        a = St(); Box(a, new(0.42f, 3.4f, 0.15f), new(0.36f, 0.72f, 0.22f), new Color(0.05f, 0.05f, 0.05f, 0.95f)); Box(a, new(0.2f, 3.4f, 0.1f), new(0.14f, 0.06f, 0.06f), new Color(0.2f, 0.22f, 0.24f, 0.95f));
        for (int q = 0; q < 2; q++) { var c = new Color(q == 0 ? 1 : 0.1f, q == 0 ? 0.6f : 1, q == 0 ? 0.02f : 0.45f, 0.34f - q * 0.04f); float y = 3.565f - q * 0.33f; Box(a, new(0.40f, y, 0.265f), new(0.15f, 0.05f, 0.03f), c); Box(a, new(0.48f, y + 0.035f, 0.265f), new(0.05f, 0.11f, 0.03f), c); Box(a, new(0.48f, y - 0.035f, 0.265f), new(0.05f, 0.11f, 0.03f), c); }
        _propMesh[(int)Prop.RightArrow] = End(a);

        a = St();
        Tube(a, Vector3.Zero, new(0, 2.7f, 0), 0.035f, 0.035f, new Color(0.55f, 0.56f, 0.57f, 1), 6);
        var red = new Color(0.62f, 0.03f, 0.04f, 1); var white = new Color(0.85f, 0.85f, 0.85f, 1);
        void Oct(float r, float z, Color c, Vector3 nn)
        {
            for (int i = 1; i < 7; i++)
            {
                Vector3 Q(int k) { float t = MathF.PI / 8 + k * MathF.PI / 4; return new Vector3(MathF.Cos(t) * r, 2.45f + MathF.Sin(t) * r, z); }
                void P(Vector3 q) { a.SetColor(c); a.SetNormal(nn); a.AddVertex(q); }
                if (nn.Z > 0) { P(Q(0)); P(Q(i + 1)); P(Q(i)); } else { P(Q(0)); P(Q(i)); P(Q(i + 1)); }
            }
        }
        Oct(0.41f, 0.045f, white, Vector3.Back); Oct(0.37f, 0.052f, red, Vector3.Back); Oct(0.41f, 0.04f, new Color(0.5f, 0.5f, 0.5f, 1), Vector3.Forward);
        // S T O P out of small bars: x, y, width, height in a 3 x 5 letter cell.
        var bars = new (int l, float x, float y, float w, float h)[] {
            (0, 0, 1, 1, 0.2f), (0, -0.4f, 0.5f, 0.2f, 1), (0, 0, 0, 1, 0.2f), (0, 0.4f, -0.5f, 0.2f, 1), (0, 0, -1, 1, 0.2f),
            (1, 0, 1, 1, 0.2f), (1, 0, -0.1f, 0.22f, 2.1f),
            (2, 0, 1, 1, 0.2f), (2, 0, -1, 1, 0.2f), (2, -0.4f, 0, 0.2f, 2), (2, 0.4f, 0, 0.2f, 2),
            (3, 0, 1, 1, 0.2f), (3, 0, 0, 1, 0.2f), (3, -0.4f, 0, 0.2f, 2.2f), (3, 0.4f, 0.5f, 0.2f, 1) };
        foreach (var (l, bx, by, bw, bh) in bars)
            Box(a, new(-0.225f + l * 0.15f + bx * 0.105f, 2.45f + by * 0.095f, 0.056f), new(bw * 0.105f, bh * 0.095f, 0.004f), white);
        _propMesh[(int)Prop.StopSign] = End(a);

        a = St();
        Tube(a, Vector3.Zero, new(0, 0.35f, 0), 0.08f, 0.06f, steel); Tube(a, new(0, 0.35f, 0), new(0, 3.3f, 0), 0.045f, 0.035f, steel, 6);
        Tube(a, new(0, 3.3f, 0), new(0, 3.55f, 0), 0.13f, 0.17f, lamp); Tube(a, new(0, 3.55f, 0), new(0, 3.66f, 0), 0.24f, 0.05f, steel);
        _propMesh[(int)Prop.PathLamp] = End(a);
        // Bench: seat faces local -Z, towards the path.
        a = St(); var wood = new Color(0.30f, 0.17f, 0.085f, 1);
        for (int q = 0; q < 4; q++) Box(a, new(0, 0.45f, -0.18f + q * 0.115f), new(1.7f, 0.035f, 0.095f), wood);
        for (int q = 0; q < 3; q++) Box(a, new(0, 0.58f + q * 0.13f, 0.24f + q * 0.03f), new(1.7f, 0.10f, 0.03f), wood);
        for (int sd = -1; sd <= 1; sd += 2) { Box(a, new(sd * 0.68f, 0.22f, -0.16f), new(0.05f, 0.44f, 0.05f), steel); Box(a, new(sd * 0.68f, 0.45f, 0.24f), new(0.05f, 0.9f, 0.05f), steel); Box(a, new(sd * 0.68f, 0.42f, 0.03f), new(0.05f, 0.04f, 0.45f), steel); }
        _propMesh[(int)Prop.Bench] = End(a);

        // One span of streetcar wire: poles either side at the near end, a cross wire, and two running wires. Width 16 m and length 1 are scaled per instance.
        a = St(); var wire = new Color(0.05f, 0.05f, 0.055f, 1); float runs = 2.4f; for (int sd = -1; sd <= 1; sd += 2) Box(a, new(sd * runs, 5.6f, -0.5f), new(0.03f, 0.03f, 1f), wire); _propMesh[(int)Prop.TramSpan] = End(a); a = St(); Box(a, new(0, 5.6f, -0.5f), new(0.03f, 0.03f, 1.04f), wire); _propMesh[(int)Prop.TramWire] = End(a);
        a = St(); for (int sd = -1; sd <= 1; sd += 2) Tube(a, new(sd * 8f, 0, 0), new(sd * 8f, 7.0f, 0), 0.11f, 0.08f, steel, 6); Tube(a, new(-8f, 6.3f, 0), new(0, 5.72f, 0), 0.02f, 0.02f, wire, 4); Tube(a, new(0, 5.72f, 0), new(8f, 6.3f, 0), 0.02f, 0.02f, wire, 4);
        _propMesh[(int)Prop.TramPole] = End(a);

        // Pier: unit height, scaled per instance.
        a = St();
        Box(a, new(-3.6f, 0.45f, 0), new(1.5f, 0.9f, 1.6f), concrete); Box(a, new(3.6f, 0.45f, 0), new(1.5f, 0.9f, 1.6f), concrete);
        Box(a, new(0, 0.95f, 0), new(13f, 0.10f, 1.9f), concrete);
        _propMesh[(int)Prop.Pier] = End(a);
    }
}
