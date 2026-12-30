using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// Puts every building on the ground, bent to the shape of its lot. Around the camera each building is an instance of its own
/// with the detailed mesh. All others are part of one merged mesh per 256 m block (FarMesh.cs), in three versions: with every
/// part, and twice without the parts that are too small to see from there. A detailed building only switches its merged twin
/// off in the block's table, so there is never a gap: the simple one shows until the detailed one is ready.
/// </summary>
public partial class BuildingView : Node3D
{
    /// <summary>One building as drawn. X, Front, Back and Open describe how its lot lies.</summary>
    sealed class View { public Building B; public FarShape Shape; public Block In; public int Row, Hash = -1; public Transform3D X; public Vector4 Front, Back; public Outline Line; public Vector2 Open; public Aabb Box; public Vector3 Mid; public float Extra; public Rid Near; public ArrayMesh Own; public bool Asked, Shown; public float Grown; /* never merged: has turning blades, or the block is full */ public bool Single => Row < 0; public Vector2 Size => new(B.Spec.WidthCells * W.Cell, B.Spec.DepthCells * W.Cell);
        /// <summary>Gets a detailed mesh of its own: always on integrated graphics, elsewhere when it has bays or drives and the lot is too bent for the shared one.</summary>
        public bool Alone => !Single && !B.Rising && (OwnMesh || Relaid); public bool Relaid => Line.Bent && Shape.Pieces.Length > 0;
    }

    /// <summary>One 256 m square of the map. Version goes up with every building that comes or goes; Is says which version each mesh shows. Want is the level that suits the distance.</summary>
    sealed class Block
    {
        public Vector3 Origin; public readonly FarRows Rows = new(); public readonly List<View> Views = new(), /* those that are never merged: a handful in a whole city */ Lone = new(); public readonly List<(int row, int version)> Gone = new(); public float Lo = 1e9f, Hi = -1e9f, Extra;
        public int Version, Want = Levels - 1; public readonly int[] Is = { -1, -1, -1 }; public readonly ArrayMesh[] Mesh = new ArrayMesh[Levels]; public ArrayMesh On; public Rid Inst; public bool Busy, Soon, Off;
        public bool Old(int level) => Is[level] != Version && (level == Want || level == Levels - 1);
    }
    /// <summary>On integrated graphics every finished building near the camera gets a mesh bent for its lot. Elsewhere most share one per look and the graphics card bends it.</summary>
    static bool OwnMesh => Gfx.Preset <= GfxPreset.Medium;
    readonly record struct Baked(Block Block, int Version, bool[] Did, ArrayMesh[] Mesh, View[] Views); readonly record struct Fitted(View View, ArrayMesh Mesh);

    const float Side = 256; const int Levels = 3; static int N => W.Tiles * 16;
    City _c; Rid _scenario; readonly Block[] _blocks = new Block[N * N]; readonly List<View> _near = new(); readonly HashSet<Building> _todo = new(); readonly Queue<Building> _line = new(); readonly HashSet<Block> _stale = new(), _fresh = new(); readonly ConcurrentQueue<Baked> _baked = new(); readonly ConcurrentQueue<Fitted> _fitted = new(); readonly List<(float d, View v)> _ask = new();
    readonly HashSet<Building> _rising = new(); /* building sites: they grow a little every frame */ Building _lit; MeshInstance3D _ghost; Look _ghostLook = Look.Count; Vector3 _at = new(1e9f, 0, 0); bool _again = true, _left; int _jobs, _fitting, _unseen; double _trim;
    /// <summary>Tests set this to 0 to see the merged version of everything.</summary>
    internal static float NearScale = 1;
    static float NearDist => NearScale * Gfx.Preset switch { GfxPreset.Low => 160, GfxPreset.Medium => 260, GfxPreset.High => 600, _ => 1800 };
    /// <summary>From these distances the merged blocks leave out parts that are about as small as a pixel there: Small metres.</summary>
    static (float mid, float far) Thin => Gfx.Preset switch { GfxPreset.Low => (600, 1700), GfxPreset.Medium => (900, 2400), GfxPreset.High => (2000, 5200), _ => (3200, 9000) };
    static readonly float[] Small = { 0, 1.2f, 2.8f };

    public void Init(City c)
    {
        _c = c; _scenario = GetWorld3D().Scenario; c.BuildingAdded += Add; c.BuildingRemoved += Drop; c.BuildingChanged += Refresh; Gfx.Changed += Again; VisibilityChanged += OnVisibility; foreach (var b in c.Buildings.Values) Add(b);
    }
    public override void _ExitTree()
    {
        if (_c == null || _left) return; _left = true; Gfx.Changed -= Again; _c.BuildingAdded -= Add; _c.BuildingRemoved -= Drop; _c.BuildingChanged -= Refresh;
        foreach (var v in _near) Unnear(v); _near.Clear();
        foreach (var k in _blocks) if (k != null) { foreach (var v in k.Views) if (v.B.View == v) v.B.View = null; if (k.Inst.IsValid) RenderingServer.FreeRid(k.Inst); foreach (var m in k.Mesh) m?.Dispose(); k.Rows.Mat.Dispose(); }
    }
    void Again() => _again = true;
    void Add(Building b) { if (_todo.Add(b)) _line.Enqueue(b); }
    /// <summary>Buildings that are not on screen yet: their models are still being made.</summary>
    public int Waiting => _todo.Count + _unseen + (Opening.On ? _ask.Count + _fitting : 0);

    // ------------------------------------------------------------ every frame

    public override void _Process(double delta)
    { using var _lapse = City.Lapse("frame BuildingView");
        if (_c == null || _muted || GetViewport().GetCamera3D() is not { } cam) return; var sw = Stopwatch.StartNew(); bool filling = _todo.Count > 300; var p = cam.GlobalPosition; bool jump = p.DistanceSquaredTo(_at) > 250 * 250;
        for (int n = _line.Count; n > 0 && sw.Elapsed.TotalMilliseconds < (Opening.On ? Opening.Room : filling ? 22 : 1); n--)
        {
            var b = _line.Dequeue(); if (!_todo.Contains(b)) continue; if (!_c.Buildings.ContainsKey(b.Id)) { _todo.Remove(b); continue; }
            var s = BuildingFactory.Shape(b.Shape); if (s == null) { _line.Enqueue(b); continue; } _todo.Remove(b); _c.Calmly(() => Make(b, s)); /* its garden comes with it */
        }
        long at = City.Timed == null ? 0 : Stopwatch.GetTimestamp(); void Step(string what) { if (City.Timed == null) return; City.Timed("buildings " + what, Stopwatch.GetElapsedTime(at).TotalMilliseconds); at = Stopwatch.GetTimestamp(); } while (_baked.TryDequeue(out var k)) Swap(k); Step("swap");
        while (_fitted.TryDequeue(out var n)) { _fitting--; if (n.View.Asked && !n.View.Near.IsValid) Detail(n.View, n.Mesh, true); else n.Mesh.Dispose(); n.View.Asked = false; } Step("fitted");
        if (_rising.Count > 0 && !_c.Paused) foreach (var b in _rising.ToArray()) Refresh(b); Step("rising");
        if (_again || p.DistanceSquaredTo(_at) > 9) { _at = p; _again = false; Choose(p, Opening.On ? Opening.Room : filling || jump ? 14 : 1.5); } Step("choose");
        if (_stale.Count > 0 && !(Opening.On && filling)) /* a block is merged once, when all of it stands */ Bake(Opening.On ? 200 : filling || _unseen > 300 ? Crew.Hands * 2 : 2); Step("bake");
        Send(filling || jump || Opening.On ? 1000 : 16); Step("send"); if ((_trim += delta) > 0.1) { _trim = 0; BuildingFactory.Trim(); }
        double ms = sw.Elapsed.TotalMilliseconds; Spent += ms; Worst = Math.Max(Worst, ms);
    }
    /// <summary>Milliseconds spent here on the main thread, in all and in the slowest frame. For tests, which set them back to 0.</summary>
    internal double Spent, Worst;

    void Make(Building b, FarShape s)
    {
        if (b.View is View old) Forget(old); var (wf, wb) = b.Warp(); int i = Math.Clamp((int)(b.Center.Y / Side), 0, N - 1) * N + Math.Clamp((int)(b.Center.X / Side), 0, N - 1); var k = _blocks[i] ??= new Block { Origin = new Vector3((i % N + 0.5f) * Side, 0, (i / N + 0.5f) * Side) };
        var v = new View { B = b, Shape = s, In = k, X = b.Xform(), Front = wf, Back = wb, Box = BuildingFactory.WarpBounds(b.Shape, s.Bounds, wf, wb), Extra = s.Height * 1.5f, Row = s.Turns ? -1 : k.Rows.Take() }; if (s.Blind) v.Open = new Vector2(OpenSide(b, true), OpenSide(b, false));
        v.Line = new Outline(v.Size, wf, wb); v.Mid = v.X * v.Box.GetCenter(); b.View = v; k.Views.Add(v); if (v.Single) k.Lone.Add(v); k.Lo = Math.Min(k.Lo, b.Y + Terraces.Span(b.Spec).low); k.Hi = Math.Max(k.Hi, b.Y + s.Height); k.Extra = Math.Max(k.Extra, v.Extra); _unseen++;
        if (!v.Single) { k.Rows.Place(v.Row, v.X.Basis.X, b.Y); k.Version++; _stale.Add(k); } _again = true; Refresh(b);
    }
    static float TintSeed(Building b) => (b.Id * 0.6180339f + b.Spec.Seed * 0.113f) % 1f;

    /// <summary>1 when that side of the lot runs along another street, so its wall gets windows. The first side is on the left of someone facing the lot.</summary>
    float OpenSide(Building b, bool left)
    {
        var g = b.Ground; var mid = left ? (g[0] + g[3]) * 0.5f : (g[1] + g[2]) * 0.5f; var o = mid + (mid - b.Center).Normalized() * 3; var e = _c.Net.Nearest(o, 22, out _, x => x != b.Edge && !x.T.IsPath); if (e == null) return 0; e.C.Closest(o, out float d); return d < e.T.Half + 5 ? 1 : 0;
    }

    void Refresh(Building b)
    {
        if (b.View is not View v) return; if (v.Near.IsValid && v.Own == null && v.Relaid && v.Alone) { _near.Remove(v); Unnear(v); v.In.Soon = _again = true; } // finished: from here on with bays that fit the lot
        float up = b.Rise(_c.BeatTime), grow = b.Rising ? v.Grown = Math.Max(v.Grown, Math.Clamp(up, 0.02f, 0.998f)) : 1; if (b.Rising && b.Harm < 1) _rising.Add(b); else _rising.Remove(b); bool power = b.Powered && b.State != BuildState.Abandoned, own = _lit == b || _row.Contains(b); int lit = own ? 1 : _theirs.TryGetValue(b, out int seat) ? seat + 2 : 0; int worn = b.State == BuildState.Abandoned ? 2 : Math.Max(b.Burnt, b.Harm - 0.26f) > 0.04f ? 3 : b.Wealth == 1 && !b.IsJob ? 1 : 0; float decay = worn == 2 ? 1 : worn == 3 ? 0.25f + 0.7f * b.Hurt : worn == 1 ? 0.12f : 0;
        int h = HashCode.Combine((int)(grow * (v.Near.IsValid ? 6000 : 255)), power, (int)(decay * 40), lit, v.Near.IsValid); if (h == v.Hash) return; v.Hash = h;
        if (!v.Single) { v.In.Rows.State(v.Row, grow, power, v.Near.IsValid, lit, worn, Sign(b)); _fresh.Add(v.In); }
        if (v.Near.IsValid) { Set(v, PConstruct, grow); Set(v, PPowered, power ? 1f : 0f); Set(v, PDecay, decay); Set(v, PHighlight, (float)lit); }
        if (!b.Planted && !b.Rising)
        {
            b.Planted = true; if (_c.Guest) return; /* the host plants, and the trees come over */ _c.PlantYard(b); void Plant(TreeInst t, Vector2 at) { var q = v.X * new Vector3(at.X, 0, at.Y); _c.Trees.Add(_c.Local(new TreeInst { X = q.X, Z = q.Z, Height = t.Height, Rot = t.Rot, Kind = t.Kind })); }
            for (int i = 0; i < v.Shape.Trees.Length; i++) { var t = v.Shape.Trees[i]; Plant(t, v.Line.Map(t.X, t.Z, v.Shape.Snug[i])); } if (b.Civic == null) foreach (var t in v.Line.SpareTrees(b.Id * 31 + 5)) Plant(t, new Vector2(t.X, t.Z));
        }
    }

    void Drop(Building b) { _todo.Remove(b); if (b.View is View v) { Forget(v); b.View = null; } if (_lit == b) _lit = null; _row.Remove(b); _theirs.Remove(b); _rising.Remove(b); }
    void Forget(View v)
    {
        v.Asked = false; if (v.Near.IsValid) { _near.Remove(v); Unnear(v); } if (!v.Shown) _unseen--;
        // Off at once; the row is free again when no mesh on screen mentions it.
        var k = v.In; k.Views.Remove(v); if (v.Single) { k.Lone.Remove(v); return; } k.Rows.State(v.Row, 0, false, true, 0, 0); _fresh.Add(k); k.Soon = true; k.Version++; k.Gone.Add((v.Row, k.Version)); _stale.Add(k);
    }
    public void Highlight(Building b) { if (_row.Count > 0) HighlightAll(Array.Empty<Building>()); if (_lit == b) return; var was = _lit; _lit = b; if (was != null) Refresh(was); if (b != null) Refresh(b); }
    /// <summary>Lights up several buildings at once: everything along a road that is about to go.</summary>
    public void HighlightAll(IReadOnlyCollection<Building> all) { if (_lit != null) { var one = _lit; _lit = null; Refresh(one); } if (all.Count == _row.Count && _row.IsSupersetOf(all)) return; var was = _row; _row = new HashSet<Building>(all); foreach (var b in was) if (!_row.Contains(b)) Refresh(b); foreach (var b in _row) if (!was.Contains(b)) Refresh(b); }
    HashSet<Building> _row = new(); Dictionary<Building, int> _theirs = new(); /// <summary>What the other players have selected, with their seats: it glows in their colors.</summary>
    public void Theirs(Dictionary<Building, int> now) { if (now.Count == _theirs.Count && now.All(x => _theirs.TryGetValue(x.Key, out int s) && s == x.Value)) return; var was = _theirs; _theirs = now; foreach (var b in was.Keys) Refresh(b); foreach (var b in now.Keys) Refresh(b); } /// <summary>For tests: the seat of the player for whom this building glows, or -1.</summary>
    public int GlowsFor(Building b) => _theirs.GetValueOrDefault(b, -1);

    // ------------------------------------------------------------ merged blocks

    void Bake(int most)
    {
        int started = 0; foreach (var k in _stale)
        {
            if (_jobs >= most * 2 || started >= most) break; if (k.Busy) continue; var did = new bool[Levels]; bool any = false; for (int l = 0; l < Levels; l++) any |= did[l] = k.Old(l); if (!any) { _stale.Remove(k); break; }
            k.Busy = true; _jobs++; started++; int version = k.Version; var views = k.Views.FindAll(v => !v.Single).ToArray(); var lots = new FarLot[views.Length]; for (int i = 0; i < lots.Length; i++) { var v = views[i]; lots[i] = Lot(v); }
            Crew.Do(() => { var m = new ArrayMesh[Levels]; for (int l = 0; l < Levels; l++) if (did[l]) m[l] = FarBaker.Bake(k.Origin, lots, Small[l]); _baked.Enqueue(new Baked(k, version, did, m, views)); }, true);
        }
    }

    void Swap(Baked r)
    {
        var k = r.Block; k.Busy = false; _jobs--; if (_left) { foreach (var m in r.Mesh) m?.Dispose(); return; } var old = new List<ArrayMesh>();
        // Versions that were not made again have to go: they still mention rows that are about to be free.
        for (int l = 0; l < Levels; l++) if (r.Did[l] || k.Is[l] != r.Version) { if (k.Mesh[l] != null) old.Add(k.Mesh[l]); k.Mesh[l] = r.Mesh[l]; k.Is[l] = r.Did[l] ? r.Version : -1; }
        foreach (var v in r.Views) if (!v.Shown) { v.Shown = true; if (v.B.View == v) _unseen--; }
        Put(k); foreach (var m in old) m.Dispose(); for (int i = k.Gone.Count - 1; i >= 0; i--) if (k.Gone[i].version <= r.Version) { k.Rows.Give(k.Gone[i].row); k.Gone.RemoveAt(i); }
        if (k.Old(Levels - 1) || k.Old(k.Want)) _stale.Add(k); else _stale.Remove(k);
    }

    /// <summary>Shows the version of a block that suits its distance, or the nearest one there is.</summary>
    void Put(Block k)
    {
        ArrayMesh m = null; for (int l = k.Want; l < Levels && m == null; l++) m = k.Mesh[l]; for (int l = k.Want - 1; l >= 0 && m == null; l--) m = k.Mesh[l]; if (m == k.On && k.Inst.IsValid) return; k.On = m;
        if (!k.Inst.IsValid) { k.Inst = RenderingServer.InstanceCreate(); RenderingServer.InstanceSetScenario(k.Inst, _scenario); RenderingServer.InstanceSetTransform(k.Inst, new Transform3D(Basis.Identity, k.Origin)); RenderingServer.InstanceGeometrySetMaterialOverride(k.Inst, k.Rows.Mat.GetRid()); RenderingServer.InstanceSetVisible(k.Inst, !k.Off && Seen); }
        RenderingServer.InstanceSetBase(k.Inst, m?.GetRid() ?? default);
    }

    /// <summary>Hands changed tables to the graphics card: all where a detailed building came or went, the rest a few a frame.</summary>
    void Send(int most)
    {
        if (_fresh.Count == 0) return; foreach (var k in _fresh) if (k.Soon || most-- > 0) { k.Rows.Send(); bool off = k.Rows.AllHidden; if (off != k.Off) { k.Off = off; if (k.Inst.IsValid) RenderingServer.InstanceSetVisible(k.Inst, !k.Off && Seen); } k.Soon = false; _fresh.Remove(k); }
    }

    // ------------------------------------------------------------ what is near the camera

    static readonly StringName PLot = "lot_size", PFront = "warp_front", PBack = "warp_back", POpen = "open_sides", PTint = "tint_seed", PConstruct = "construct", PPowered = "powered", PDecay = "decay", PHighlight = "highlight", PBrand = "brand";
    /// <summary>The business whose signs this building carries.</summary>
    static int Sign(Building b) => Brands.For(b.Look, b.Wealth, b.Spec.Seed).Id;
    static void Set(View v, StringName what, Variant x) => RenderingServer.InstanceGeometrySetShaderParameter(v.Near, what, x);

    /// <summary>Picks the version of every block and the buildings that get their detailed mesh, for at most so many milliseconds.</summary>
    void Choose(Vector3 p, double room)
    {
        float reach = NearDist; var (mid, far) = Thin; var sw = Stopwatch.StartNew();
        for (int i = _near.Count - 1; i >= 0; i--)
        {
            var v = _near[i]; if (v.Single) continue; float r = (reach + v.Extra * NearScale) * 1.03f + 4; if (v.Mid.DistanceSquaredTo(p) < r * r) continue;
            Unnear(v); _near[i] = _near[^1]; _near.RemoveAt(_near.Count - 1); v.In.Soon = true; Refresh(v.B);
        }
        _ask.Clear(); foreach (var k in _blocks)
        {
            if (k == null) continue; float dx = Math.Max(MathF.Abs(p.X - k.Origin.X) - Side / 2, 0), dz = Math.Max(MathF.Abs(p.Z - k.Origin.Z) - Side / 2, 0), dy = Math.Max(Math.Max(k.Lo - p.Y, p.Y - k.Hi), 0), d = MathF.Sqrt(dx * dx + dy * dy + dz * dz);
            int want = d < mid * (k.Want == 0 ? 1.06f : 1) ? 0 : d < far * (k.Want == 1 ? 1.06f : 1) ? 1 : 2; if (want != k.Want) { k.Want = want; if (k.Old(want)) _stale.Add(k); Put(k); } if (d > mid * 1.5f) Lose(k, 0); if (d > far * 1.5f) Lose(k, 1);
            // Far away only those that are never merged. Looking through all buildings of a county took longer than there is room for in a frame, so it never got done.
            foreach (var v in d > reach + k.Extra + 60 ? k.Lone : k.Views)
            {
                if (v.Near.IsValid) continue; float r = v.Single ? 1e6f : reach + v.Extra * NearScale, e = v.Mid.DistanceSquaredTo(p); if (e > r * r) continue;
                if (sw.Elapsed.TotalMilliseconds > room) { _again = true; continue; } if (v.Asked) continue; var m = v.Alone ? null : BuildingFactory.Take(v.B.Shape); if (m == null) _ask.Add((e, v)); else Detail(v, m, false);
            }
        }
        // Order the missing models a few at a time, nearest first, so a fast flight never waits for places it has left. Each one
        // that is finished also costs this thread a moment to hand it to the graphics card.
        if (_ask.Count == 0) return; _again = true; int free = Opening.On ? 400 - Crew.Waiting : Math.Min(Crew.Hands * 3 - Crew.Waiting, room > 2 ? 99 : Gfx.Preset >= GfxPreset.High ? 16 : 5); if (free <= 0) return; if (_ask.Count > free) _ask.Sort((a, b) => a.d.CompareTo(b.d));
        for (int i = 0; i < Math.Min(free, _ask.Count); i++)
        {
            var v = _ask[i].v; if (!v.Alone) { BuildingFactory.Order(v.B.Shape); continue; }
            v.Asked = true; _fitting++; var lot = Lot(v); var spec = v.B.Shape; Crew.Do(() => _fitted.Enqueue(new Fitted(v, BuildingFactory.Fitted(spec, lot))), true);
        }
    }

    static void Lose(Block k, int level) { if (k.Mesh[level] is not { } m || k.On == m) return; k.Mesh[level] = null; k.Is[level] = -1; m.Dispose(); }

    static FarLot Lot(View v) => new(v.Shape, v.X, v.Front, v.Back, v.Size, v.Open, TintSeed(v.B), v.Row);
    static void Unnear(View v) { RenderingServer.FreeRid(v.Near); v.Near = default; if (v.Own != null) { v.Own.Dispose(); v.Own = null; } else BuildingFactory.Release(v.B.Shape); }

    /// <summary>Gives a building its detailed mesh and switches its merged twin off in the same frame.</summary>
    void Detail(View v, ArrayMesh mesh, bool own)
    {
        if (own) v.Own = mesh;
        var i = v.Near = RenderingServer.InstanceCreate2(mesh.GetRid(), _scenario); RenderingServer.InstanceSetTransform(i, v.X); RenderingServer.InstanceSetCustomAabb(i, v.Box); if (!Seen) RenderingServer.InstanceSetVisible(i, false); _near.Add(v);
        Set(v, PLot, v.Size); Set(v, PFront, v.Front); Set(v, PBack, v.Back); Set(v, POpen, v.Open); Set(v, PTint, TintSeed(v.B)); Set(v, PBrand, Sign(v.B)); if (v.Single && !v.Shown) { v.Shown = true; _unseen--; } v.In.Soon = true; Refresh(v.B);
    }

    void OnVisibility()
    {
        bool on = Seen; foreach (var v in _near) RenderingServer.InstanceSetVisible(v.Near, on); foreach (var k in _blocks) if (k != null && k.Inst.IsValid) RenderingServer.InstanceSetVisible(k.Inst, on && !k.Off);
    }

    // ------------------------------------------------------------ the web map

    /// <summary>The web map draws the buildings its own way (MapBuildings.cs): everything here rests out of sight, only see-through previews still show.</summary>
    public bool Muted { get => _muted; set { if (_muted == value) return; _muted = value; OnVisibility(); _again = true; } } bool _muted; bool Seen => !_muted && IsVisibleInTree(); public Building Lit => _lit;

    // ------------------------------------------------------------ see-through previews

    /// <summary>The see-through building in this player's hand, for the others to see.</summary>
    public (BuildingSpec spec, float y, Vector2[] quad, float light, float bad)? Held { get; private set; }
    /// <summary>A see-through building in another player's hand. Null until its shape is made.</summary>
    public MeshInstance3D Stand(MeshInstance3D at, BuildingSpec spec, float y, Vector2[] quad, float light, float bad)
    {
        var m = BuildingFactory.Get(spec); if (m == null) return at; if (at == null || !IsInstanceValid(at)) { at = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Transparency = 0.25f }; AddChild(at); } at.Mesh = m.Near; at.SetInstanceShaderParameter("lot_size", new Vector2(spec.WidthCells * W.Cell, spec.DepthCells * W.Cell)); var t = new Building { Spec = spec, Y = y }; t.SetGround(quad); at.Transform = t.Xform(); at.Visible = true; at.SetInstanceShaderParameter("highlight", light); at.SetInstanceShaderParameter("decay", bad); return at;
    }
    BuildingSpec _anySpec; bool _any;
    /// <summary>See-through model of any asset in dev mode.</summary>
    public void GhostAny(BuildingSpec? maybe, float y, Vector2[] quad, float glow)
    {
        Held = quad == null || maybe is not { } see ? null : (see, y, quad, 0.5f, 0f); if (quad == null || maybe is not { } spec) { if (_ghost != null) _ghost.Visible = false; return; } if (_ghost == null) { _ghost = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Transparency = 0.25f }; AddChild(_ghost); }
        if (!_any || !spec.Equals(_anySpec)) { var m = BuildingFactory.Get(spec); if (m == null) return; _anySpec = spec; _any = true; _ghostLook = Look.Count; _ghost.Mesh = m.Near; _ghost.SetInstanceShaderParameter("lot_size", new Vector2(spec.WidthCells * W.Cell, spec.DepthCells * W.Cell)); }
        var t = new Building { Spec = spec, Y = y }; t.SetGround(quad); _ghost.Transform = t.Xform(); _ghost.Visible = true; _ghost.SetInstanceShaderParameter("highlight", 0.5f); _ghost.SetInstanceShaderParameter("decay", 0f);
    }

    /// <summary>See-through model of a building the player is about to place.</summary>
    public void Ghost(CivicDef d, Vector2[] quad, float y, bool ok)
    {
        if (d == null) { Held = null; if (_ghost != null) _ghost.Visible = false; return; } if (_ghost == null) { _ghost = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Transparency = 0.25f }; AddChild(_ghost); }
        var (w, dp) = _c.CivicSize(d.Look); var spec = new BuildingSpec(d.Look, (byte)w, (byte)dp, 4, 2, 1); Held = quad == null ? null : (spec, y, quad, ok ? 0.7f : 0f, ok ? 0f : 1f); if (_ghostLook != d.Look) { _ghostLook = d.Look; _any = false; _ghost.Mesh = BuildingFactory.GetNow(spec).Near; _ghost.SetInstanceShaderParameter("lot_size", new Vector2(w * W.Cell, dp * W.Cell)); }
        var t = new Building { Spec = spec, Y = y }; t.SetGround(quad); _ghost.Transform = t.Xform(); _ghost.Visible = true; _ghost.SetInstanceShaderParameter("highlight", ok ? 0.7f : 0f); _ghost.SetInstanceShaderParameter("decay", ok ? 0f : 1f);
    }
}
