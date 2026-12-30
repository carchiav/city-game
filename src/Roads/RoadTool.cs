using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

public enum RoadMode { Straight, Curve, Free, Grid, Roundabout, Upgrade, Extras, Junction, Lanes, Draw }

/// <summary>
/// The road tool: click to start, move to see the finished road live, click to build and carry on from the end.
/// It pulls gently towards whatever is near the pointer, in this order: junctions and road ends, the roads themselves whatever
/// their height, guide lines, whole plots along the road, right and half right angles. Away from all of that it goes where you point.
/// Ramps, highways and tracks leave and join in smooth curves. In Free mode, hold the button to draw by hand.
/// </summary>
public sealed partial class RoadTool : ITool
{
    readonly City _c; readonly RoadView _view; readonly Node3D _root; readonly Action<string, int> _toast;
    public RoadKind Kind = RoadKind.Road; public RoadMode Mode = RoadMode.Straight;
    public bool SnapRoads = true, SnapAngle = true, SnapGrid = true, SnapGuides = true;
    /// <summary>Level: a road keeps the height it begins at instead of staying the same height over the land, and climbs only where a hill would leave it in a trench (LevelRoads.cs). For every road but ramps and paths.</summary>
    public bool Even; public bool CanEven => !T.IsRail && !T.IsPath && Kind != RoadKind.Ramp && Lays(Mode); bool Levels => Even && CanEven; LevelLine _even; /* what Elevation was where the piece in hand begins, and where the first one began */ float _at0, _first;
    /// <summary>The second road of a pair lies just as high as the first, all along.</summary>
    LevelLine Second => _even == null ? null : _even with { Back = T.OneWay, Follow = _plan?.Y }; /// <summary>The road under the pointer, as it would be built. For tests.</summary>
    public RoadPlan Shown => _plan;
    public float Elevation; public int BlockCols = 14, BlockRows = 14; // grid mode block size in cells, road to road
    public float RingRadius = 24f; public int Variant;
    /// <summary>What Extras adds or takes away, and what Junctions sets (0 automatic, otherwise 1 + NodeControl; 9 turn lanes; ByHand joins single lanes).</summary>
    public RoadOpt Extra = RoadOpt.BusLane; public byte Control; /// <summary>Extras repaints for one more lane each way instead of parking.</summary>
    public bool Widen; /// <summary>Extras gives the highway a lane all the way from one ramp to the next.</summary>
    public bool Reach; (RoadNode n, RoadEdge ramp, float len, bool whole, bool asked) _reach; string _reachNo; int _reachWay;
    void FindReach() { _reach = default; _reachNo = null; if (_up == null) return; _reachWay = _up.T.OneWay || _up.C.Lateral(_raw, out _) >= 0 ? 0 : 1; _reach = _c.LaneBetween(_up, _reachWay, out _reachNo); }
    void ApplyReach(bool first)
    {
        FindReach(); if (_up == null) return; string no = _reachNo; if (no == null) { if (first) _adding = !_reach.asked; if (_adding ? _reach.whole : !_reach.asked) { if (first) no = "There is a lane all the way already, because these ramps are close together"; else return; } else no = _c.SetReach(_up, _reachWay, _adding); } if (no != null) { if (first) { _toast(no, 2); Sfx.Play("deny"); } return; } Sfx.Play("road"); _key = "";
    }
    /// <summary>How long a merge lane new ramps get, and the Merge lane button gives to old ones, in metres. 0 is none.</summary>
    public float MergeSize; /* none unless the player wants one: a ramp runs into a lane of the highway, or into the new one where the highway gets wider. Whether the player picked that length: then it is meant exactly, whatever ramps are near */ public bool MergePicked; public const byte Merging = 12; /// <summary>Whether the length of merge lanes matters right now.</summary>
    public bool Merges => Mode == RoadMode.Junction ? Control == Merging : Easing || Kind == RoadKind.Ramp && Lays(Mode);
    /// <summary>Draws a second road beside the first: metres of ground between the two, or -1 for just one. One-way roads run the other way there.</summary>
    public float Gap = -1; public static readonly float[] Gaps = { -1, 0, 8, 16, 24, 40, 80 }; public bool CanPair => !T.IsRail && !T.IsPath && Kind != RoadKind.Ramp && Lays(Mode); bool Pair => Gap >= 0 && CanPair; RoadPlan _twin;
    /// <summary>Where a new crosswalk would go, and the one under the pointer (-1 for none).</summary>
    float _crossS, _crossHas = -1; public const byte Crosswalk = 13; bool Walking => Mode == RoadMode.Junction && Control == Crosswalk; public const byte ByHand = 11; bool Joining => Mode == RoadMode.Junction && Control == ByHand;
    /// <summary>The lane in hand while joining lanes: its junction, the road it arrives on and its number. Leaving is the lane under the pointer that leads away.</summary>
    (int node, int edge, int lane)? _lane; (int edge, int lane, bool leaving)? _spot;
    bool OneRail => !Widen && !Reach && (Extra & RoadOpt.OneRail) != 0; bool Has(RoadEdge e) => OneRail ? false : Widen ? RushLane.Fits(e.T) && !e.Flex : City.HasExtra(e, Extra);
    /// <summary>Height of the surface under the pointer. Set by the game before each Hover.</summary>
    public float? Aim;
    public event Action Changed;

    struct Anchor { public Vector2 P; public RoadNode Node; public RoadEdge Edge; public float S; public Vector2? Dir, Axis; /* how high over the ground; null at a road that is there already: that has a height of its own, see Lift */ public float? Elev; public readonly bool Tied => Node != null || Edge != null || Axis != null; }
    Anchor? _start; Anchor _hover; Vector2? _bend; RoadPlan _plan; readonly List<RoadPlan> _many = new(); RoadEdge _up; RoadNode _node; string _ringError; float _ring = 24; bool _dragging, _adding;
    readonly List<(Vector2 a, Vector2 b)> _guides = new(); readonly List<Node3D> _ghosts = new(); string _pull = "";
    Vector2 _raw; string _key = ""; readonly List<Vector2> _ink = new(); bool _inking;
    /// <summary>Roads drawn in one go remember where each of them started, so Ctrl+Z steps back along the line.</summary>
    readonly List<(City.UndoStep step, Anchor from)> _chain = new();

    public RoadTool(City c, RoadView v, Node3D root, Action<string, int> toast) { _c = c; _view = v; _root = root; _toast = toast; }
    RoadType T => RoadType.Of(Kind);
    RoadNetwork Net => T.IsRail ? _c.Rail : _c.Net;
    RoadPlanner Planner => T.IsRail ? _c.RailPlanner : _c.Planner;

    public string Hint => Mode switch
    {
        RoadMode.Grid => _start == null ? "Click a corner of the new grid, or hold and pull" : _held ? "Let go to build.  [ ]  block size.  Tab  longer blocks" : "Click the opposite corner.  [ ]  block size.  Tab  longer blocks",
        RoadMode.Roundabout => "Click a junction, a road or open ground.  [ ] change size",
        RoadMode.Lanes when Easing => "Click where a ramp meets a highway for a merge lane, or between two ramps for one all the way.  [ ]  length.  Tab  add a lane", RoadMode.Lanes => More > 0 ? "Click a road for one lane more, or drag along a part of it.  Tab  take a lane away" : "Click a road for one lane less, or drag along a part of it.  Tab  merge lanes",
        RoadMode.Upgrade when Directed => "Hold and drag along roads the way the cars should go, then let go"
        , RoadMode.Upgrade => "Click or drag over roads to change them",
        RoadMode.Extras when Reach => "Click a highway between two ramps, or drag along it, on the side you mean", RoadMode.Extras when OneRail => "Hold and drag along roads the way the streetcars should go, then let go",
        RoadMode.Extras => "Click or drag along roads to add it.  Click a road that has it to take it away",
        RoadMode.Junction when Control == ByHand => _lane == null ? "Click the dot of a lane that arrives" : "Click the dots where these cars may go, again to part them.  Right-click when done.  Backspace  back to automatic",
        RoadMode.Junction when Walking => "Click a road between two junctions to put a crosswalk there.  Click one to take it away",
        RoadMode.Junction when Control == Merging => "Click where a ramp meets a highway.  [ ]  length.  Click again to take the lane away",
        RoadMode.Junction when Control == 1 + (byte)NodeControl.Signals => "Click a junction.  Tab  both directions get green together", RoadMode.Junction when Control == RoadNetwork.SharedLights => "Click a junction.  Tab  one direction after the other", RoadMode.Junction => "Click a junction",
        RoadMode.Curve => _start == null ? "Click where the curve starts" : "Click where it ends.  Tab changes the bend",
        RoadMode.Free => _start == null ? "Click to start, or hold and draw by hand" : _inking ? "Let go to build" : _bend == null && _start.Value.Dir == null ? "Click where it should bend towards" : "Click where it ends.  Right-click to stop",
        _ => _start == null ? !T.IsRail && !T.IsPath && _c.Exits == 0 && !Net.Nodes.Values.Any(n => n.Outside) ? "Start at the green line, the edge of your land: that road brings people in" : Mode == RoadMode.Draw ? "Click where the road starts, or hold and pull.  Shift  draw by hand.  Alt  no snapping" : "Click to start" : _tail ? "Pull to bend the road, let go to build" : _inking ? "Let go to build" : Mode == RoadMode.Draw ? "Click where it ends.  Hold there and pull to bend it.  Right-click to stop" : "Click to build.  Right-click to stop"
    } + (T.IsSubway ? "     The tunnel runs deep below everything" : Lays(Mode) ? "     PgUp / PgDn  height" + (Merges && MergeSize > 0 ? "     [ ]  merge lane" : Kind == RoadKind.Ramp ? "     Tab  extra lane" : CanMeet ? _meet ? "     Tab  bridge" : "     Tab  traffic lights" : Pair ? "     [ ]  space between the two" : "") : "") + "     Ctrl+Z  undo";

    public void Enter() { Reset(); }
    public void Exit() { Calm(); Reset(); }
    void Reset() { EndStroke(); EndDrag(); _chain.Clear(); _start = null; _bend = null; _meet = _held = _tail = false; _bow = null; _inking = false; _ink.Clear(); _plan = null; _over = null; _many.Clear(); _up = null; _node = null; _lane = null; _spot = null; ClearGhosts(); _guides.Clear(); _pull = ""; _key = ""; Changed?.Invoke(); }
    public bool Cancel()
    {
        if (_stroking) { EndStroke(); ClearGhosts(); _key = ""; return true; } if (_lane != null) { _lane = null; Changed?.Invoke(); return true; } if (_tail) { _tail = false; _bow = null; _key = ""; Changed?.Invoke(); return true; } if (_bend != null) { _bend = null; _key = ""; Changed?.Invoke(); return true; } if (_start != null) { Reset(); return true; } if (Elevation != 0) { Elevation = 0; Changed?.Invoke(); return true; } return false;
    }

    /// <summary>One change dragged over several roads is one step for undo.</summary>
    void EndDrag() { if (!_dragging) return; _dragging = false; _c.EndGroup(); }

    public bool TakeBack()
    {
        if (_stroking) { EndStroke(); ClearGhosts(); _key = ""; return true; } EndDrag(); _held = _tail = false; _bow = null; _plan = null; _up = null; _node = null; _many.Clear(); ClearGhosts(); _key = ""; if (_bend != null) { _bend = null; Changed?.Invoke(); return true; } if (_start == null) return false;
        if (_chain.Count == 0) { Reset(); _toast("Start point removed", 0); return true; }
        var (step, from) = _chain[^1]; if (step != _c.LastStep) { Reset(); return false; }
        // Back to where that piece began. Undo made its junction and road anew, so look them up again.
        _chain.RemoveAt(_chain.Count - 1); _c.Undo(); from.Node = from.Node != null ? Net.Nodes.GetValueOrDefault(from.Node.Id) : null; from.Edge = from.Edge != null ? Net.Edges.GetValueOrDefault(from.Edge.Id) : null; _start = from; _at0 = _chain.Count == 0 ? _first : from.Elev ?? _first; _toast("Road undone", 0); Changed?.Invoke(); return true;
    }

    // ------------------------------------------------------------ input

    public bool Key(Key k)
    {
        switch (k)
        {
            case Godot.Key.Pageup: Elevation = Math.Min(36, Elevation + 3); break;
            case Godot.Key.Pagedown: Elevation = Math.Max(Levels ? -18 : 0, Elevation - 3); /* a level road can be dug in on purpose */ break;
            case Godot.Key.Tab: if (Mode == RoadMode.Lanes) NextLanes(); else if (Mode == RoadMode.Grid) NextBlocks(); else if (Mode == RoadMode.Junction && Control is 1 + (byte)NodeControl.Signals or RoadNetwork.SharedLights) Control = Control == RoadNetwork.SharedLights ? (byte)(1 + (byte)NodeControl.Signals) : RoadNetwork.SharedLights; else if (CanMeet) _meet = !_meet; else if (Kind == RoadKind.Ramp && Lays(Mode) && Mode != RoadMode.Curve) NextRamp(); else Variant++; break;
            case Godot.Key.Bracketleft: Resize(-1); break;
            case Godot.Key.Bracketright: Resize(1); break;
            case Godot.Key.Backspace or Godot.Key.Delete when Joining && _node != null: if (_c.ClearLinks(_node, _lane?.edge ?? 0)) { _toast(_lane == null ? "All lanes here work by themselves again" : "This road's lanes work by themselves again", 0); Sfx.Play("road"); } break;
            default: return false;
        }
        _key = ""; Changed?.Invoke(); return true;
    }
    public void Resize(int d)
    {
        if (Mode == RoadMode.Grid) { BlockCols = Math.Clamp(BlockCols + d, 5, 30); BlockRows = Rows; } else if (Mode == RoadMode.Roundabout) RingRadius = Math.Clamp(RingRadius + d * 4, 20, 56); else if (Pair) Gap = Gaps[Math.Clamp(Array.IndexOf(Gaps, Gap) + d, 1, Gaps.Length - 1)]; else if (Merges) { MergeSize = MergeLane.Sizes[Math.Clamp(Array.IndexOf(MergeLane.Sizes, MergeSize) + d, Easing ? 1 : 0, MergeLane.Sizes.Length - 1)]; MergePicked = MergeSize != MergeLane.Auto; }
        _key = "";
    }

    /// <summary>Alt held: nothing pulls the pointer anywhere, for as long as it is down.</summary>
    void Loose(Action a) { var (r, n, g, u) = (SnapRoads, SnapAngle, SnapGrid, SnapGuides); if (Input.IsKeyPressed(Godot.Key.Alt)) SnapRoads = SnapAngle = SnapGrid = SnapGuides = false; try { a(); } finally { (SnapRoads, SnapAngle, SnapGrid, SnapGuides) = (r, n, g, u); } }
    public void Hover(Vector2 p, bool overUi)
    {
        _raw = p; if (T.IsSubway || Elevation < 0 && !Levels) Elevation = 0; if (overUi) return; if (Mode is RoadMode.Grid or RoadMode.Roundabout && T.IsRail) Mode = RoadMode.Draw;
        Loose(() => _hover = OnRoads ? new Anchor { P = p } : Mode == RoadMode.Roundabout ? RingSpot(p) : _tail ? Pulled(p) : Snap(p));
        if (_inking && _ink[^1].DistanceTo(p) > 3) _ink.Add(p);
        // Only plan again when something that matters has moved.
        string key = $"{_hover.P.X:0.00},{_hover.P.Y:0.00},{Kind},{Mode},{Elevation},{Even},{Variant},{Gap},{BlockCols},{BlockRows},{RingRadius},{_start?.P},{_bend},{_bow},{_meet},{NewLane},{_ink.Count},{Net.Version},{(int)(_c.Money / 100)}"; bool over = OnRoads;
        if (key == _key && !over) return; _key = key;
        Replan();
        if (_stroking) { Stroke(); FreshJob(); return; } FreshJob(); if (_dragging) { if (Mode == RoadMode.Upgrade) ApplyUpgrade(false); else if (Mode == RoadMode.Extras) ApplyExtra(false); }
    }

    void Replan()
    {
        using var hop = Bridges(); _plan = null; _over = null; _fix = null; _twin = null; _many.Clear(); _rampLanes.Clear(); _ringError = null; var was = (_up, _node); _up = null; _node = null;
        switch (Mode)
        {
            case RoadMode.Lanes when Easing: _node = _c.Net.NearestNode(_raw, 45, n => City.RampsAt(n).Any()); if (_node == null) { _up = _c.RoadAt(_raw, 24, Aim, out _, x => x.T.TakesMergeLane); FindReach(); } break;
            case RoadMode.Extras when Reach: _up = _c.RoadAt(_raw, 24, Aim, out _, x => x.T.TakesMergeLane); FindReach(); break; case RoadMode.Upgrade or RoadMode.Extras or RoadMode.Lanes: _up = _c.RoadAt(_raw, 18, Aim, out _); break;
            case RoadMode.Junction when Joining && _lane is { } held && _c.Net.Nodes.TryGetValue(held.node, out var pin) && pin.Legs.Any(l => l.E.Id == held.edge && l.CanArrive): _node = pin; _spot = SpotAt(_raw); break;
            case RoadMode.Junction when Walking: _lane = null; _spot = null; _up = _c.RoadAt(_raw, 18, Aim, out _crossS); _crossHas = -1; if (_up != null) foreach (float x in _up.Cross) if (MathF.Abs(x - _crossS) < 5) _crossHas = x; break;
            case RoadMode.Junction when Control == Merging: _lane = null; _spot = null; _node = _c.Net.NearestNode(_raw, 60, n => City.RampsAt(n).Any()); break;
            case RoadMode.Junction: _lane = null; _node = (Joining ? _c.Net.NearestNode(_raw, 130, n => LaneRules.Freeway(n) && Touches(n, _raw)) : null) ?? _c.Net.NearestNode(_raw, 34, n => n.Legs.Length > 2 && n.Shape == JunctionShape.Junction); _spot = Joining ? SpotAt(_raw) : null; break;
            case RoadMode.Roundabout: _ring = _c.FitRoundabout(_hover.P, RingRadius, out _ringError); break;
            case RoadMode.Grid when _start != null: PlanGrid(); break;
            case RoadMode.Straight or RoadMode.Curve or RoadMode.Free or RoadMode.Draw when _start != null && !(_held && _raw.DistanceTo(_press) < Still):
                var pcs = Path(); if (pcs == null || PlanOver(pcs)) break; (_up0, _up1) = Heights(pcs);
                _plan = Planner.Plan(pcs, T, _up0, _up1, _from, _to, null, _even); if (_no != null) _plan.Error = _no; else if (!_plan.Ok && T.Merges && Flows && !_inking && Swing() is { } free) _plan = free; if (!_plan.Ok && !_inking && (_no != null || Kind == RoadKind.Ramp && (Crowded(_start.Value, _main0) || Crowded(_hover, _main1))) && Elsewhere() is { } tip) _plan.Error = tip.StartsWith("Traffic") ? tip : _plan.Error + ". " + tip;
                if (OneEnds && (!Lines || !_plan.Ok) && Strand() is { } strand) _plan = strand; else if (OwnHalf() is { } half) _plan = half;
        if (Pair) { _twin = Beside(pcs); if (_twin != null && !_twin.Ok) _plan.Error ??= _twin.Error; }
                if (!_plan.Ok) FindFix(); PlanRampLanes(); if (CanMeet != _couldMeet) { _couldMeet = CanMeet; Changed?.Invoke(); } if (_plan.Ok && _c.Purse < _plan.Cost + (_twin?.Cost ?? 0) + LaneCost) _plan.Error = "Not enough money";
                break;
        }
        if (was != (_up, _node) || _up == null) DrawGhosts();
    }

    public void Click(Vector2 p, bool pressed)
    {
        if (!pressed && _stroking) { Finish(); return; } if (!pressed) { EndDrag(); if (_inking) { _inking = false; if (_ink.Count > 6 && _over != null) BuildOver(); else if (_ink.Count > 6 && _plan != null) { Build(); _start = null; _chain.Clear(); } _ink.Clear(); _key = ""; Changed?.Invoke(); } else LiftDraw(); return; }
        if (Easing) { if (_node != null) SetMerge(); else ApplyReach(true); return; } if (Directed) { EndDrag(); EndStroke(); _stroking = true; Stroke(); return; } if (Mode is RoadMode.Upgrade or RoadMode.Extras) { EndDrag(); _c.BeginGroup("upgrade"); _dragging = true; _touched.Clear(); if (Mode == RoadMode.Upgrade) ApplyUpgrade(true); else ApplyExtra(true); return; }
        if (Joining) { Join(); return; } if (Mode == RoadMode.Junction) { ApplyControl(); return; }
        if (Mode == RoadMode.Roundabout)
        {
            if (_ringError != null) { _toast(_ringError, 2); return; }
            _c.BuildRoundabout(_hover.P, _ring); _key = ""; Sfx.Play("road"); return;
        }
        if (PressDraw(p)) return; if (_start == null) { Begin(); if (Mode == RoadMode.Free) { _inking = true; _ink.Clear(); _ink.Add(_start.Value.P); } return; }
        if (Mode == RoadMode.Grid)
        {
            BuildGrid(); return;
        }
        if (Mode == RoadMode.Free && _bend == null && _start.Value.Dir == null && !Flows) { if (_hover.P.DistanceTo(_start.Value.P) > 8) { _bend = _hover.P; _key = ""; Sfx.Play("click"); Changed?.Invoke(); } return; }
        if (_over != null) BuildOver(); else if (_plan != null) Build();
    }

    void Build()
    {
        using var hop = Bridges(); if (!_plan.Ok) { if (TakeFix()) return; _toast(_plan.Error, 2); Sfx.Play("deny"); return; } var moves = Astray(_plan.From != null, _plan.To != null).ToList(); if (moves.Count > 0) { _c.BeginGroup("upgrade"); int over = 0; foreach (var (n, e) in moves) if (_c.IntoHalf(n, e)) over++; var again = Planner.Plan(_way, T, _up0, _up1, _plan.From, _plan.To, null, _even); if (!again.Ok) { _c.EndGroup(); if (over > 0) _c.Undo(); _key = ""; _toast(again.Error, 2); Sfx.Play("deny"); return; } _plan = again; }
        var end = _plan.Pieces[^1]; var endP = end.B; var endD = end.Dir(end.Length); float elev = _up1; bool joined = _plan.Cross.Any(x => !x.Over && x.S > _plan.Length - 2);
        bool ramp = T.Merges && T.OneWay, two = _twin is { Ok: true }; if ((ramp || two) && moves.Count == 0) _c.BeginGroup("upgrade"); var made = T.IsRail ? _c.BuildTrack(_plan) : _c.BuildRoad(_plan); if (two && made != null) { var tw = Planner.Plan(_twin.Pieces, T, T.OneWay ? _up1 : _up0, T.OneWay ? _up0 : _up1, null, null, null, Second); if (tw.Ok) _c.BuildRoad(tw); else _toast($"The second road was left out. {tw.Error}", 2); _c.EndGroup(); } if (moves.Count > 0 && !ramp && !two) _c.EndGroup(); if (made == null) { if (ramp || two) _c.EndGroup(); _toast("Not enough money", 2); return; }
        if (ramp)
        {
            // A new ramp brings its merge lane, where there is room for one.
            string no = null; bool any = false; foreach (var p in new[] { _plan.From ?? _plan.Pieces[0].A, _plan.To ?? endP }) if (_c.Net.NearestNode(p, 2, x => x.Legs.Length > 2) is { } at) if (MergeSize > 0 && LaneCost <= 0) foreach (var r in City.RampsAt(at).ToArray()) if (made.Contains(r) && Net.Edges.ContainsKey(r.Id)) { var why = _c.SetMergeLane(at, r, MergeSize, MergePicked); if (why == null) any = true; else { no = why; _c.SetMergeLane(at, r, 0); } }
            if (LayRampLanes(_plan.From ?? _plan.Pieces[0].A, _plan.To ?? endP) is { } lacks) _toast($"Built without the extra lane. {lacks}", 0); foreach (var p in new[] { _plan.From ?? _plan.Pieces[0].A, _plan.To ?? endP }) if (_c.Net.NearestNode(p, 2, x => x.Legs.Length > 1) is { } parts) _c.SpreadAt(parts); /* where a highway parts, both halves begin on their own lanes */ _c.EndGroup(); if (!any && no != null) _toast($"Built without a merge lane. {no}", 0);
        }
        Sfx.Play("road"); _chain.Add((_c.LastStep, _start.Value)); _bend = null; _meet = false;
        // Carry on from the end unless the road just joined another one.
        if (joined) { _start = null; _chain.Clear(); } else { var n = Net.NearestNode(endP, 2f, x => x.Edges.Count == 0 || Joins(x.Edges[0])); _start = new Anchor { P = endP, Node = n, Dir = endD, Elev = elev }; _at0 = Elevation; }
        _plan = null; _key = ""; ClearGhosts(); Changed?.Invoke();
    }

    /// <summary>The second road of a pair, on the left of the first. Its ends reach for the roads the first one is joined to.</summary>
    RoadPlan Beside(List<Curve2> first)
    {
        float off = 2 * T.Half + Gap; var l = new List<Curve2>(); foreach (var c in first)
        {
            if (!c.IsArc) { l.Add(Curve2.Line(c.Offset(0, -off), c.Offset(c.Length, -off))); continue; } float r = c.R + MathF.Sign(c.Sweep) * off; if (r < Math.Max(T.Half + 4, T.MinRadius)) return new RoadPlan { Type = T, Error = "Too tight a curve for two roads" }; l.Add(Curve2.Arc(c.C, r, c.A0, c.Sweep));
        }
        for (int i = 1; i < l.Count; i++) if (l[i].A.DistanceTo(l[i - 1].B) > 0.5f) return new RoadPlan { Type = T, Error = "Two roads side by side need a bend here. Hold the button at the end and pull" };
        if (Lines && _bow == null && _start.Value.Dir is { } was && _chain.Count > 0 && was.Dot(first[0].Dir(0)) < 0.99f) return new RoadPlan { Type = T, Error = "Two roads side by side need a bend here. Hold the button at the end and pull" };
        Curve2 To(Curve2 c, Anchor a) { if (c.IsArc || !a.Tied) return c; var d = c.Dir(0); float best = 1e9f; var at = c.B; var hits = new List<(float sa, float sb)>(); var ray = Curve2.Line(c.B - d * Math.Min(60, c.Length - 1), c.B + d * 60); foreach (var e in Net.EdgesIn(ray.Bounds(4))) { hits.Clear(); Curve2.Intersect(ray, e.C, hits); foreach (var (sa, _) in hits) { var p = ray.At(sa); if (p.DistanceTo(c.B) < best) { best = p.DistanceTo(c.B); at = p; } } } return Curve2.Line(c.A, at); }
        l[^1] = To(l[^1], _hover); l[0] = To(l[0].Reversed(), _start.Value).Reversed(); if (T.OneWay) { l = l.Select(c => c.Reversed()).Reverse().ToList(); } return Planner.Plan(l, T, T.OneWay ? _up1 : _up0, T.OneWay ? _up0 : _up1, null, null, null, Second);
    }

    /// <summary>A one-way road from one road end to another, as at a diverging diamond, where the two directions lie apart and the local road ends between them.</summary>
    bool OneEnds => !RoadPlanner.OldEnds && T.OneWay && !T.Fast && !_inking && _bend == null && _bow == null && _start?.Node is { Edges.Count: > 0 and < 3 } && _hover.Node is { Edges.Count: > 0 and < 3 };
    /// <summary>It leaves the one straight ahead, swings over and arrives in line with the other. So both directions fit side by side at the end of a two-way road, and flow into its own half.</summary>
    RoadPlan Strand()
    {
        var a = _start.Value.P; var b = _hover.P;
        var way = (b - a).Normalized(); if (On(_start.Value.Node, way, true) is not { } da || On(_hover.Node, way, false) is not { } db) return null;
        // At a road with a median each direction has a half of its own: the strand runs right into the middle of that, beside the point where the road ends.
        float ha = Half(_start.Value.Node), hb = Half(_hover.Node); if (ha == 0 && Own(_start.Value, true, b) is { } own0) ha = own0.at.DistanceTo(a); if (hb == 0 && Own(_hover, false, a) is { } own1) hb = own1.at.DistanceTo(b);
        if (ha + hb > 0) { var a1 = a + Curve2.RightOf(da) * ha; var b1 = b + Curve2.RightOf(db) * hb; if (PathMaker.Smooth(a1, da, b1, db) is { } own && (_way = own) != null && Aside(() => Planner.Plan(own, T, _up0, _up1, ha > 0 ? a : null, hb > 0 ? b : null, null, _even)) is { Ok: true } side) return side; if (Own(_start.Value, true, b) is { sure: true } || Own(_hover, false, a) is { sure: true }) return null; }
        if (PathMaker.Smooth(a, da, b, db) is not { } l) return null;
        var plan = Planner.Plan(l, T, _up0, _up1, null, null, null, _even); return plan.Ok ? plan : null;
    }
    /// <summary>The way a one-way road runs on from the end of a road (or into it), or null where that would be too sharp a turn.</summary>
    static Vector2? On(RoadNode n, Vector2 to, bool leave) { Vector2? best = null; float most = 0.5f; foreach (var e in n.Edges) { if (e.T.IsPath || e.T.OneWay && (e.B == n) != leave) continue; var d = e.A == n ? -e.C.Dir(0) : e.C.Dir(e.Length); if (!leave) d = -d; float k = d.Dot(to); if (k > most) { most = k; best = d; } } return best; }
    /// <summary>How far beside the end of a road with a median the middle of one of its halves lies, 0 where there is no median.</summary>
    float Half(RoadNode n) { foreach (var e in n.Edges) if (e.T.MedianHalf > 0 && !e.T.OneWay) return Math.Max((e.T.MedianHalf + e.T.Asphalt - e.T.Parking) / 2, T.Half); return 0; }
    /// <summary>
    /// The same for a one-way road that is drawn any other way: straight, or from the end of a road with a median out to open ground. It keeps its shape and only begins (or ends) in the half
    /// its traffic uses, once the other direction has a road of its own there or when it is drawn towards that side. Null when there is no such half, it is taken, or that doesn't fit.
    /// </summary>
    RoadPlan OwnHalf()
	{
		if (RoadPlanner.OldEnds || !T.OneWay || T.Fast && Halves.Old || _inking || _bend != null || _bow != null || Pair || _start is not { } s) return null; var a = s.P; var b = _hover.P;
		var a1 = Own(s, true, b); var b1 = Own(_hover, false, a); if (a1 == null && b1 == null) return null; bool must = a1 is { sure: true } || b1 is { sure: true };
		var keep = (_start, _hover, _from, _to, _main0, _main1, _no); var end = _hover; if (a1 is { } p0) { s.P = p0.at; s.Dir = p0.dir; } if (b1 is { } p1) { end.P = p1.at; end.Dir = p1.dir; } _start = s; _hover = end;
		/* a bend that reaches a road at its far end runs into that one in line as well */ var l = Mode == RoadMode.Curve && (b1 ?? null) is var q && (q != null || end.Node is { Edges.Count: 1 }) ? PathMaker.Smooth(s.P, StartDir(end.P), end.P, q?.dir ?? Along(end, end.P - s.P, false)) : Mode == RoadMode.Curve && Variant == 0 && a1 is { } u && !end.Tied && (b - s.P).Normalized().Dot(u.dir) > (u.sure ? 0.75f : 0.985f) ? /* away from the other one in one even bend */ PathMaker.Smooth(s.P, u.dir, b, null) : Path(); var (from, to, no) = (_from, _to, _no); (_start, _hover, _from, _to, _main0, _main1, _no) = keep; if (l == null || no != null) return null; _way = l;
		var plan = Aside(() => Planner.Plan(l, T, _up0, _up1, a1 != null ? a : from, b1 != null ? b : to, null, _even)); return plan.Ok || must ? plan : null;
	}
	/// <summary>
	/// Where the road in hand begins (or ends) in its own half of the road that ends here, and the way it runs there. Null where there is no such half, where it is taken, or where the road goes straight on alone. sure: the
	/// other direction has its road here already, so that this one belongs beside it and nowhere else.
	/// </summary>
	(Vector2 at, Vector2 dir, bool sure)? Own(Anchor q, bool leave, Vector2 other)
	{
		if (q.Node is not { Edges.Count: > 0 and < 3 } n || Halves.Way(n, leave) != null) return null; var way = (leave ? other - q.P : q.P - other).Normalized(); var spot = Halves.Spot(n, T, leave); if (spot is { } x && x.dir.Dot(way) <= 0.5f) return null;
		if (spot == null) { float h = T.Fast ? 0 : Half(n); if (h <= 0 || On(n, way, leave) is not { } d) return null; spot = (q.P + Curve2.RightOf(d) * h, d); }
		var (at, dir) = spot.Value; bool both = n.Edges.Any(e => e.T.OneWay); var r = at - q.P; bool fast = Halves.Main(n) is { } m && (m.T.Fast || T.Fast && _start is { Tied: true } && _hover.Tied); return both || fast || (other - q.P).Dot(r) > r.LengthSquared() * 0.5f ? (at, dir, both && Halves.Main(n) != null) : null;
	}
	/// <summary>The way of such a road as it was planned, before corners were rounded.</summary>
	List<Curve2> _way;
	/// <summary>The one-way roads at either end of the road in hand that will move over into their own half when it is built.</summary>
	IEnumerable<(RoadNode n, RoadEdge e)> Astray(bool from, bool to)
	{
		foreach (var (q, leave, on) in new[] { (_start ?? default, true, from), (_hover, false, to) }) if (on && q.Node is { } n && Halves.Way(n, !leave) is { } e && Halves.Astray(n, e)) yield return (n, e);
	}
	RoadPlan Aside(Func<RoadPlan> plan) { var l = Astray(true, true).Select(x => x.e).ToHashSet(); if (l.Count > 0) Planner.Ignore = l; try { return plan(); } finally { Planner.Ignore = null; } }
	/// <summary>How high over the ground the road in hand begins and ends.</summary>
    float _up0, _up1;
    (float, float) Heights(List<Curve2> way)
    {
        // A level road: the height at the start, and whatever PgUp and PgDn added since. Where it joins a road it ends at the height of that one. Below the ground on purpose, it may be that much deeper in a hill too.
        float? Of(Anchor q) => q.Node != null ? q.Node.Y : q.Edge != null ? q.Edge.HeightAt(q.S) : null; float y0 = Levels ? Of(_start.Value) ?? Under(way[0].A, way[0].Dir(0)) + (_start.Value.Elev ?? _at0) : 0; _even = Levels ? new LevelLine(y0, Of(_hover) ?? y0 + Elevation - _at0, Of(_hover) != null, Math.Max(0, -Elevation), false, Pair ? -(2 * T.Half + Gap) : 0) : null;
        bool known = _start.Value.Elev != null, open = !_hover.Tied; float a = _start.Value.Elev ?? Lift(_start.Value, way[0].A, way[0].Dir(0)), b = open ? Elevation : Lift(_hover, way[^1].B, way[^1].Dir(way[^1].Length));
        // From a raised end down to the ground: one even slope. Where the land comes up to meet the road, as at the far bank of a river, it lands there instead of flying on over it.
        if (!known && a > 0 && b == 0) a = Land(way, a, true); else if (!open && b > 0 && a == 0) b = Land(way, b, false); return (a, b);
    }
    /// <summary>The height of the ground as the plan of a road sees it: across most of its width, and never below the water.</summary>
    float Under(Vector2 p, Vector2 dir) { var r = Curve2.RightOf(dir) * T.Half * 0.7f; return Math.Max(W.Water, (_c.Hf.Sample(p.X, p.Y) * 2 + _c.Hf.Sample(p.X + r.X, p.Y + r.Y) + _c.Hf.Sample(p.X - r.X, p.Y - r.Y)) * 0.25f); }
    /// <summary>How far a road that is there already lies over the ground at this spot. 0 where it lies on the ground, or on a bank of earth.</summary>
    float Lift(Anchor a, Vector2 p, Vector2 dir)
    {
        bool raised = a.Edge != null ? a.Edge.BridgeAt(a.S) : a.Node != null && a.Node.Edges.Any(e => e.BridgeAt(e.A == a.Node ? 0 : e.Length)); return raised ? Math.Max(0, (a.Node?.Y ?? a.Edge.HeightAt(a.S)) - Under(p, dir)) : 0;
    }
    /// <summary>The most height the raised end can pass on without lifting the road over land that already lies about as high as a straight line to the other end.</summary>
    float Land(List<Curve2> way, float up, bool atStart)
    {
        float len = way.Sum(c => c.Length), at = 0; float y0 = Under(way[0].A, way[0].Dir(0)) + (atStart ? up : 0), y1 = Under(way[^1].B, way[^1].Dir(way[^1].Length)) + (atStart ? 0 : up); float most = up;
        foreach (var c in way) { for (float s = 0; s < c.Length; s += 8) { float t = (at + s) / len, left = atStart ? 1 - t : t; if (left > 0.05f) most = Math.Min(most, (Math.Max(0, Mathf.Lerp(y0, y1, t) - Under(c.At(s), c.Dir(s))) + 1) / left); } at += c.Length; } return most;
    }

    readonly HashSet<int> _touched = new();
    void ApplyUpgrade(bool first)
    {
        var e = _up; if (e == null || _touched.Contains(e.Id)) return;
        if (e.T.Kind == Kind) return;
        var mid = e.C.At(e.Length / 2);
        if (!_c.UpgradeRoad(e, T, false, out var why)) { if (first) { _toast(why, 2); Sfx.Play("deny"); } return; }
        Touched(mid);
    }
    void ApplyExtra(bool first)
    {
        if (Reach) { ApplyReach(first); return; } var e = _up; if (e == null || _touched.Contains(e.Id)) return; if (first) _adding = !Has(e); if (Has(e) == _adding) return; var mid = e.C.At(e.Length / 2);
        if (!(Widen ? _c.SetLanes(e, _adding, out var why) : _c.SetExtra(e, Extra, _adding, out why))) { if (first) { _toast(why, 2); Sfx.Play("deny"); } return; } Touched(mid);
    }
    // ------------------------------------------------------------ one-way strokes
    // Hold the button, drag the way it should run, let go: until then nothing changes, and arrows show what will happen.

    /// <summary>Whether what is being laid runs one way, so that the drag says which.</summary>
    bool Directed => Mode == RoadMode.Upgrade ? T.OneWay && !T.IsRail : Mode == RoadMode.Lanes && !Easing || Mode == RoadMode.Extras && OneRail;
    sealed class Stretch { public RoadEdge E; public float In, At, Deep; public int Way; public bool Moved; }
    readonly List<Stretch> _legs = new(); bool _stroking;
    static float Enough(RoadEdge e) => Math.Min(16, e.Length * 0.35f);
    void EndStroke() { _stroking = false; _legs.Clear(); }

    /// <summary>The cursor has moved: which roads the stroke covers now, and which way it goes along each.</summary>
    void Stroke()
    {
        var e = _up; if (e == null || e.T.IsPath || e.T.IsRail) return; if (_legs.Count > 0 && Under(_legs[^1].E, e)) e = _legs[^1].E; float s = e.C.Closest(_raw, out _); if (_legs.Count == 0) { _legs.Add(new Stretch { E = e, In = s, At = s, Way = RestWay(e) }); DrawGhosts(); return; }
        void Follow(Stretch l) { l.At = s; float far = s - l.In; l.Deep = Math.Max(l.Deep, MathF.Abs(far)); if (MathF.Abs(far) < Math.Min(5, l.E.Length * 0.2f)) return; l.Way = far > 0 ? 0 : 1; l.Moved = true; }
        if (_legs[^1].E == e) { Follow(_legs[^1]); return; }
        if (_legs.Count > 1 && _legs[^2].E == e) { _legs.RemoveAt(_legs.Count - 1); Follow(_legs[^1]); DrawGhosts(); return; } // back the way it came
        // A side street that was only brushed at a junction does not count.
        while (_legs.Count > 1 && _legs[^1].Deep < Enough(_legs[^1].E) && Between(_legs[^2], e, _legs) is { Count: > 0 } way && way.Count < 3) _legs.RemoveAt(_legs.Count - 1);
        if (_legs.Any(l => l.E == e) || Between(_legs[^1], e, _legs) is not { } path) return; var last = _legs[^1]; var n = path[0].from;
        // Nobody who slides from a bridge onto the road below means all the ramps in between: hardly begun, the stroke begins anew down there.
        if (path.Take(path.Count - 1).Sum(q => q.e.Length) > 80 + 2 * last.E.C.At(last.At).DistanceTo(_raw)) { if (_legs.Count == 1 && last.Deep < 40) { _legs.Clear(); Stroke(); } return; }
        // The first road goes towards where the drag left it. Pressed right at the junction, it was not meant at all.
        last.Way = last.E.B == n && (last.E.A != n || last.Way == 0) ? 0 : 1; last.Moved = true; last.At = last.Way == 0 ? last.E.Length : 0; if (_legs.Count == 1 && MathF.Abs(last.At - last.In) < Enough(last.E) && path.Count == 1) _legs.Clear();
        foreach (var (x, from) in path) { int w = x.A == from ? 0 : 1; _legs.Add(new Stretch { E = x, In = w == 0 ? 0 : x.Length, At = w == 0 ? x.Length : 0, Deep = x.Length, Way = w, Moved = true }); } var end = _legs[^1]; end.At = s; end.Deep = MathF.Abs(s - end.In); DrawGhosts();
    }
    /// <summary>Whether the pointer still lies on this road, only that another one passes over or under it there: the stroke goes on along the first.</summary>
    bool Under(RoadEdge on, RoadEdge other) { if (on == other) return false; float s = on.C.Closest(_raw, out float d); return d < on.T.Half + 1 && s > 1 && s < on.Length - 1 && MathF.Abs(on.HeightAt(s) - other.HeightAt(other.C.Closest(_raw, out _))) > 3.5f; }
    /// <summary>The roads from the end of one leg up to and including another road, the shortest way: a quick hand skips a few.</summary>
    List<(RoadEdge e, RoadNode from)> Between(Stretch a, RoadEdge to, List<Stretch> used)
    {
        var dist = new Dictionary<RoadNode, float>(); var by = new Dictionary<RoadNode, RoadEdge>(); var q = new PriorityQueue<RoadNode, float>(); void Put(RoadNode n, float d, RoadEdge e) { if (dist.TryGetValue(n, out float o) && o <= d) return; dist[n] = d; by[n] = e; q.Enqueue(n, d); }
        bool first = used.Count > 0 && used[0] == a; if (first || a.Way == 0) Put(a.E.B, first ? a.E.Length - a.At : 0, null); if (first || a.Way == 1) Put(a.E.A, first ? a.At : 0, null); RoadNode hit = null;
        while (q.TryDequeue(out var n, out float d)) { if (d > dist[n]) continue; if (n == to.A || n == to.B) { hit = n; break; } if (d > 900) break; foreach (var x in n.Edges) if (x != a.E && !x.T.IsPath && x != to && !used.Any(l => l.E == x)) Put(x.Other(n), d + x.Length, x); }
        if (hit == null) return null; var l0 = new List<(RoadEdge, RoadNode)> { (to, hit) }; for (var n = hit; by[n] is { } x; ) { n = x.Other(n); l0.Insert(0, (x, n)); } return l0;
    }
    /// <summary>The stroke as it counts: without a road at its end that was hardly touched.</summary>
    List<Stretch> Kept() => _legs.Count > 1 && _legs[^1].Deep < Enough(_legs[^1].E) ? _legs.GetRange(0, _legs.Count - 1) : _legs;
    /// <summary>Which way a road would run after a click without a drag: what runs one way already turns around, anything else follows what it joins.</summary>
    int RestWay(RoadEdge e) => Mode == RoadMode.Upgrade ? e.T == T ? 1 : 0 : e.Has(RoadOpt.OneRail) ? e.Rails(0) ? 1 : 0 : City.FlowOf(e);
    double StrokeCost(Stretch l) => Mode == RoadMode.Upgrade ? Price(l.E, l.Way == 1).cost : _c.ExtraCost(l.E, RailFor(l.E, l.Way)); static RoadOpt RailFor(RoadEdge e, int way) => RoadOpt.Tram | (e.T.OneWay ? 0 : way == 0 ? RoadOpt.TramFwd : RoadOpt.TramBack);
    /// <summary>The button is let go: now it happens, as one step for undo.</summary>
    void Finish()
    {
        var job = PlanJob(); if (Mode == RoadMode.Lanes) { EndStroke(); FinishJob(job); _jobKey = _key = ""; ClearGhosts(); Changed?.Invoke(); return; }
        var todo = Kept().Where(l => !InPart(l)).Select(l => (l.E.Id, mid: l.E.C.At(l.E.Length / 2), dir: l.E.C.Dir(l.E.Length / 2) * (l.Way == 0 ? 1 : -1))).ToList(); EndStroke(); _jobKey = ""; if (todo.Count == 0 && job == null) return; int done = 0; string bad = null; _c.BeginGroup("upgrade"); FinishJob(job);
        foreach (var (id, mid, dir) in todo)
        {
            if (!_c.Net.Edges.TryGetValue(id, out var e)) e = _c.Net.Nearest(mid, 2, out _); if (e == null) continue; e.C.Closest(mid, out _); int way = e.C.Dir(e.C.Closest(mid, out _)).Dot(dir) >= 0 ? 0 : 1; string why;
            if (Mode == RoadMode.Upgrade) { if (e.T == T && way == 0) continue; if (_c.UpgradeRoad(e, T, way == 1, out why)) done++; else bad = why; }
            else { var o = RailFor(e, way); if ((e.Opt & (RoadOpt.Tram | RoadOpt.OneRail)) == o) { if (e.T.OneWay && todo.Count == 1) bad = "On a one-way street the track already runs one way"; continue; } if (_c.SetExtra(e, o, true, out why)) done++; else bad = why; }
        }
        _c.EndGroup(); if (bad != null) { _toast(bad, 2); if (done == 0) Sfx.Play("deny"); } if (done > 0) Sfx.Play("road"); _key = ""; ClearGhosts(); Changed?.Invoke();
    }
    static void Arrows(Overlay o, RoadEdge e, int way, float side, Color col, float size, float apart)
    {
        int n = Math.Max(1, (int)(e.Length / apart)); for (int i = 0; i < n; i++) { float s = e.Length * (i + 0.5f) / n; var d = way == 0 ? e.C.Dir(s) : -e.C.Dir(s); var r = new Vector2(-d.Y, d.X); var p = e.C.Offset(s, side); float y = e.HeightAt(s) + 0.7f; Vector3 V(Vector2 q) => new(q.X, y, q.Y); o.Poly3(new List<Vector3> { V(p - d * size + r * size), V(p + d * size), V(p - d * size - r * size) }, col, 3.4f); }
    }
    void DrawStroke(Overlay o)
    {
        var legs = _stroking ? Kept() : _up is { } u && !u.T.IsPath ? new List<Stretch> { new() { E = u, Way = RestWay(u) } } : new List<Stretch>(); if (Mode == RoadMode.Lanes) { DrawJob(o); return; } if (legs.Count == 0) return; float k = Math.Clamp(Overlay.MetresPerPixel * 11, 2.6f, 14);
        foreach (var l in legs) Arrows(o, l.E, l.Way, 0, _stroking ? White : new Color(White, 0.55f), k, Math.Max(24, k * 6)); if (_job != null) { DrawJob(o); return; } var at = legs[^1].E; var mid = at.C.At(at.Length / 2); double cost = legs.Sum(StrokeCost); string bad = Mode == RoadMode.Extras ? _c.WhyNoExtra(at, RailFor(at, legs[^1].Way)) : legs.Select(l => Price(l.E, l.Way == 1).no).FirstOrDefault(x => x != null);
        string txt = bad ?? (_stroking ? $"{(legs.Count == 1 ? at.Name : $"{legs.Count} roads")}: let go to {(cost > 0 ? "build" : "turn it this way")}" : $"{at.Name}: hold and drag the way it should run") + (cost > 0 ? $"    {City.Usd(cost)}" : "") + (Mode == RoadMode.Upgrade && bad == null ? HousesGo(legs.Sum(l => Price(l.E, l.Way == 1).lost)) : ""); o.Label(new Vector3(mid.X, at.HeightAt(at.Length / 2) + 2, mid.Y), txt, bad == null ? White : Red, new Vector2(18, -30));
    }
    void Touched(Vector2 mid) { var now = _c.Net.Nearest(mid, 2, out _); if (now != null) _touched.Add(now.Id); Sfx.Play("road"); _key = ""; }
    void ApplyControl()
    {
        if (Walking) { if (_up == null) return; string no = _crossHas >= 0 ? _c.RemoveCrosswalk(_up, _crossHas) : _c.AddCrosswalk(_up, _crossS); if (no != null) { _toast(no, 2); Sfx.Play("deny"); } else Sfx.Play("road"); _key = ""; return; }
        if (_node != null && Control == Merging) { SetMerge(); return; }
        if (_node == null) return; string bad = Control == 9 ? _c.SetPockets(_node, !HasPockets(_node)) : _c.SetControl(_node, Control); if (bad != null) { _toast(bad, 2); Sfx.Play("deny"); } else Sfx.Play("road"); _key = "";
    }
    /// <summary>The ramps here get a merge lane of the chosen length; clicking one that has just that takes it away.</summary>
    void SetMerge()
    {
        string bad = null; int done = 0; bool off = MergeSize <= 0 || Has(_node); _c.BeginGroup("upgrade"); foreach (var r in City.RampsAt(_node).ToArray()) { if (off && MergeLane.Length(_node, r) < 1) continue; var why = _c.SetMergeLane(_node, r, off ? 0 : MergeSize, off || MergePicked); if (why == null) done++; else bad = why; } _c.EndGroup(); if (done == 0) { _toast(bad ?? "There is no merge lane here", 2); Sfx.Play("deny"); } else Sfx.Play("road"); _key = "";
        _node = null;
    }
    /// <summary>Whether all ramps here have a merge lane as long as the chosen one, or as long as fits.</summary>
    bool Has(RoadNode n) => City.RampsAt(n).All(r => MergeLane.Length(n, r) is > 1 and var l && MathF.Abs(l - (_c.MergeRoom(n, r, MergeSize, out _) is > 0 and var fit ? fit : l)) < 62);

    // ------------------------------------------------------------ joining lanes by hand

    /// <summary>Where the dot of a lane lies: at the stop line for traffic that arrives, where the road begins for traffic that leaves.</summary>
    internal static Vector3 DotOf(Leg l, int lane, bool leaving, out Vector3 dir)
    {
        var e = l.E; int way = leaving ? 1 - l.Way : l.Way; float s = leaving ? l.AtStart ? e.CutA : e.CutB : e.Length - (l.AtStart ? e.CutA : e.CutB); return Life.Place(e, way, s, Lanes.Offset(e, way, lane, leaving ? Math.Max(0, e.Length - e.CutA - e.CutB) : 0), out dir) + Vector3.Up * 0.5f;
    }
    /// <summary>Whether a point lies on the long piece of asphalt where a freeway parts or comes together, or just beside its dots.</summary>
    static bool Touches(RoadNode n, Vector2 p)
    {
        foreach (var l in n.Legs) { float s = l.E.C.Closest(p, out float d); if (d < l.E.Side + 3 && (l.AtStart ? s : l.E.Length - s) < l.Cut + 10) return true; } return false;
    }
    IEnumerable<(Leg l, int lane, bool leaving, Vector3 at)> Dots(RoadNode n)
    {
        for (int i = 0; i < n.Legs.Length; i++)
        {
            var l = n.Legs[i]; if (l.CanArrive) for (int k = Lanes.Pocket(l.E, l.Way) ? -1 : 0; k < LaneRules.Count(n, l, true); k++) yield return (l, k, false, DotOf(l, k, false, out _));
            if (l.CanLeave && _lane is { } h && (h.edge != l.E.Id || LaneRules.CanTurnBack(n, i))) for (int k = 0; k < LaneRules.Count(n, l, false); k++) yield return (l, k, true, DotOf(l, k, true, out _));
        }
    }
    (int edge, int lane, bool leaving)? SpotAt(Vector2 p)
    {
        if (_node == null) return null; float best = Math.Max(1.7f, Overlay.MetresPerPixel * 14); (int, int, bool)? hit = null; foreach (var (l, k, leaving, at) in Dots(_node)) { float d = new Vector2(at.X, at.Z).DistanceTo(p); if (d < best) { best = d; hit = (l.E.Id, k, leaving); } } return hit;
    }
    void Join()
    {
        if (_node == null) return; if (_spot is not { } s) { _lane = null; Changed?.Invoke(); return; }
        if (!s.leaving) { _lane = _lane is { } was && was.edge == s.edge && was.lane == s.lane ? null : (_node.Id, s.edge, s.lane); Sfx.Play("click"); Changed?.Invoke(); return; }
        var h = _lane.Value; var k = new LaneLink(h.edge, (sbyte)h.lane, s.edge, (sbyte)s.lane); int leg = Array.FindIndex(_node.Legs, l => l.E.Id == h.edge && l.CanArrive); if (leg < 0) return;
        string bad = _c.SetLink(_node, k, !LaneRules.Of(_node, leg).Contains(k)); if (bad != null) { _toast(bad, 2); Sfx.Play("deny"); } else Sfx.Play("road"); _key = "";
    }
    static readonly Color[] LaneColors = { new(1f, 0.55f, 0.35f), new(0.40f, 0.85f, 1f), new(1f, 0.87f, 0.35f), new(0.60f, 0.95f, 0.50f), new(0.88f, 0.62f, 1f), new(1f, 0.62f, 0.78f) };
    /// <summary>Every lane and where it leads: thin where the road works by itself, bold where it was set by hand.</summary>
    /// <summary>Arrows on every streetcar track that runs one way only.</summary>
    public static void Flow(Overlay o, City c)
    {
        foreach (var e in c.Net.Edges.Values) if (e.Has(RoadOpt.Tram) && (e.Has(RoadOpt.OneRail) || e.T.OneWay)) { int w = e.Rails(0) ? 0 : 1, n = Math.Max(1, (int)(e.Length / 60)); for (int i = 0; i < n; i++) { float s = e.Length * (i + 0.5f) / n, x = (w == 0 ? 1 : -1) * e.T.LaneOffset(0); var d = w == 0 ? e.C.Dir(s) : -e.C.Dir(s); var r = new Vector2(-d.Y, d.X); var p = e.C.Offset(s, x); float y = e.HeightAt(s) + 0.6f; Vector3 V(Vector2 q) => new(q.X, y, q.Y); o.Poly3(new List<Vector3> { V(p - d * 3 + r * 3), V(p + d * 3), V(p - d * 3 - r * 3) }, new Color(1, 0.85f, 0.35f, 0.95f), 3f); } }
    }
    void DrawLanes(Overlay o)
    {
        if (_node is not { } n) return; bool any = false; for (int i = 0; i < n.Legs.Length; i++) any |= n.Linked(i) && n.Own?.Contains(n.Legs[i].E.Id) != true;
        for (int i = 0; i < n.Legs.Length; i++)
        {
            var l = n.Legs[i]; if (!l.CanArrive) continue; bool hand = n.Linked(i) && n.Own?.Contains(l.E.Id) != true; foreach (var k in LaneRules.Of(n, i))
            {
                int j = Array.FindIndex(n.Legs, x => x.E.Id == k.To && x.CanLeave); if (j < 0) continue; bool mine = _lane is { } h && h.edge == k.From && h.lane == k.Lane; if (_lane == null && _spot is { leaving: false } s) mine = s.edge == k.From && s.lane == k.Lane; bool focus = _lane != null || _spot != null;
                var a = DotOf(l, k.Lane, false, out var da); var d = DotOf(n.Legs[j], k.Into, true, out var dd); Life.Curve(a, da, d, dd, out var b, out var c); var pts = new List<Vector3>(); for (int q = 0; q <= 20; q++) pts.Add(Life.Bez(a, b, c, d, q / 20f)); var col = LaneColors[(k.Lane + 6) % 6]; o.Poly3(pts, new Color(col, mine ? 1 : focus ? 0.28f : hand ? 0.95f : 0.6f), mine ? 4.5f : hand ? 3f : 1.6f);
            }
        }
        foreach (var (l, k, leaving, at) in Dots(n))
        {
            bool over = _spot is { } s && s.edge == l.E.Id && s.lane == k && s.leaving == leaving, held = !leaving && _lane is { } h && h.edge == l.E.Id && h.lane == k; var col = leaving ? new Color(1, 1, 1, 0.95f) : LaneColors[(k + 6) % 6]; o.Dot(at, over || held ? 9 : leaving ? 5.5f : 7, col, held ? White : new Color(0, 0, 0, 0.65f), held ? 3 : 1.5f);
        }
        if (_lane is { } g && _spot is { leaving: true } t && n.Legs.FirstOrDefault(l => l.E.Id == g.edge && l.CanArrive) is { E: not null } from && n.Legs.FirstOrDefault(l => l.E.Id == t.edge && l.CanLeave) is { E: not null } to) { var a = DotOf(from, g.lane, false, out var da); var d = DotOf(to, t.lane, true, out var dd); Life.Curve(a, da, d, dd, out var b, out var c); var pts = new List<Vector3>(); for (int q = 0; q <= 20; q++) pts.Add(Life.Bez(a, b, c, d, q / 20f)); o.Poly3(pts, new Color(1, 1, 1, 0.7f), 1.5f); }
        o.Label(new Vector3(n.P.X, n.Y + 5.6f, n.P.Y), any ? "Lanes joined by hand" : "Lanes work by themselves", White, new Vector2(18, -34)); if (any) o.Label(new Vector3(n.P.X, n.Y + 5.6f, n.P.Y), "Backspace for automatic", White, new Vector2(18, -8), 13);
    }

    static bool HasPockets(RoadNode n) => n.Legs.Any(l => l.E.Has(l.AtStart ? RoadOpt.TurnA : RoadOpt.TurnB));

    // ------------------------------------------------------------ path shapes

    /// <summary>Ramps, highways and tracks flow in and out of the road they are tied to instead of meeting it at an angle.</summary>
    bool Flows => (T.Fast || T.IsRail) && (Lines || Mode == RoadMode.Free) && _start is { } s && (s.Dir != null || s.Tied || _hover.Tied) || Mode == RoadMode.Curve && Kind == RoadKind.Ramp && _start is { } c && (OnHighway(c) || OnHighway(_hover));
    /// <summary>Whether a ramp would leave or join a highway at this point, somewhere along it and not at its bare end.</summary>
    static bool OnHighway(Anchor a) => a.Edge != null ? a.Edge.T.TakesMergeLane : a.Node != null && a.Node.Legs.Count(l => l.E.T.TakesMergeLane) > 1;

    Vector2? StartDir(Vector2 toward)
    {
        var s = _start.Value;
        if (s.Dir is { } d0) return d0;
        // The tip of a rounded corner: both streets can run on, or a new one can turn off square to them.
        if (s.Axis is { } ax) { var v = toward - s.P; var side = Curve2.RightOf(ax); return MathF.Abs(v.Dot(ax)) >= MathF.Abs(v.Dot(side)) ? ax * (v.Dot(ax) >= 0 ? 1 : -1) : side * (v.Dot(side) >= 0 ? 1 : -1); }
        if (s.Node is { Edges.Count: 1 } n && !Flows) { var l = n.AnyLegs[0]; return -l.Dir(0); }
        if (s.Edge != null || s.Node != null) return Along(s, toward - s.P, true);
        return null;
    }

    /// <summary>
    /// The direction in which a road should leave (or reach) the one it is tied to. Fast roads and tracks run along it with the
    /// traffic; anything else stands square to it.
    /// </summary>
    Vector2? Along(Anchor a, Vector2 v, bool leaving)
    {
        bool Runs(RoadEdge e) => T.IsRail || T.Fast && e.T.Fast; float Sign(float x) => x >= 0 ? 1 : -1;
        if (a.Edge is { } e) { var t = e.C.Dir(a.S); if (Runs(e)) return e.T.OneWay ? t : T.Merges && !e.T.Merges ? t * Sign(t.Cross(leaving ? v : -v)) /* a ramp leaves and joins on the right-hand side of its own direction */ : t * Sign(t.Dot(v)); var r = Curve2.RightOf(t); return r * Sign(r.Dot(v)); }
        if (a.Node is not { } n) return null; Vector2? best = null; bool sided = Kind == RoadKind.Ramp && OnHighway(a); float bd = T.IsRail || sided ? -1e9f : -2; /* a track runs on from its end even when it has to come round in a wide turn, and so does a ramp from its highway */ bool Side(RoadEdge e, Vector2 d) => !sided || !e.T.TakesMergeLane || e.T.OneWay || d.Cross(leaving ? v : -v) >= 0; /* on the right-hand side of a two-way highway, as anywhere else along it */
        foreach (var l in n.AnyLegs)
        {
            // Straight on over the junction, or along one of its roads, whichever way traffic really goes there.
            var o = l.Dir(0); bool runs = Runs(l.E); if (!runs && n.Edges.Count > 1) { foreach (var q in new[] { Curve2.RightOf(o), -Curve2.RightOf(o), -o }) if (q.Dot(v) > bd) { bd = q.Dot(v); best = q; } continue; }
            // The bare end of a street: a ramp runs straight on into it, or meets it square when that would mean turning back on itself.
            if (T.Fast && !runs && (leaving ? -o : o).Dot(v) < 0.35f * v.Length()) { best = Curve2.RightOf(o) * Sign(Curve2.RightOf(o).Dot(v)); continue; }
            if (sided && !l.E.T.TakesMergeLane) continue; if (leaving) { if (l.CanLeave && runs && n.Edges.Count > 1 && o.Dot(v) > bd && Side(l.E, o)) { bd = o.Dot(v); best = o; } if (l.CanArrive && -o.Dot(v) > bd && Side(l.E, -o)) { bd = -o.Dot(v); best = -o; } }
            else { if (l.CanLeave && o.Dot(v) > bd && Side(l.E, o)) { bd = o.Dot(v); best = o; } if (l.CanArrive && runs && n.Edges.Count > 1 && -o.Dot(v) > bd && Side(l.E, -o)) { bd = -o.Dot(v); best = -o; } }
        }
        return best is { } b ? _swing.n == n ? b.Normalized().Rotated(_swing.by) : b.Normalized() : null;
    }

    /// <summary>While other bends are tried: how far a ramp turns aside at the end of a street, instead of running straight on into it.</summary>
    (RoadNode n, float by) _swing;
    /// <summary>
    /// Another gentle bend between the same two ends, for a ramp whose first one is in the way of something. Where a street begins or ends, several ramps may come together there, and each
    /// can reach it from its own side. The bend nearest to the first one wins. Null when none fits; then everything is as it was before.
    /// </summary>
    RoadPlan Swing()
    {
        var up = (_up0, _up1); foreach (bool leaving in new[] { false, true })
        {
            var a = leaving ? _start.Value : _hover; if (a.Node is not { } n || leaving && a.Dir != null || OnHighway(a) || !n.Legs.Any(l => !l.E.T.Fast)) continue;
            foreach (float t in new[] { 20f, -20, 40, -40, 60, -60, 80, -80 })
            {
                _swing = (n, Mathf.DegToRad(t)); var way = Path(); if (way == null || _no != null) continue; var d = leaving ? -way[0].Dir(0) : way[^1].Dir(way[^1].Length);
                if (!n.Legs.Any(l => !l.E.T.Fast && (leaving ? l.CanArrive : l.CanLeave) && l.Dir(0).Dot(d) > -0.2f)) continue; /* never back against the street it leads into */ (_up0, _up1) = Heights(way); var plan = Planner.Plan(way, T, _up0, _up1, _from, _to, null, _even); if (plan.Ok) { _swing = default; return plan; }
            }
        }
        _swing = default; Path(); (_up0, _up1) = up; return null;
    }

    /// <summary>Whether the road in hand is a one-way highway with no more lanes than this one: then it begins on the outer lanes of it, like a ramp.</summary>
    bool Slim(RoadType t) => !Parting.Old && T.Merges && T.OneWay && t.TakesMergeLane && t.OneWay && T.Fwd <= t.Fwd; /* where the highway goes on narrower than it came, the lanes are there already */ static bool Splits(Anchor a) => a.Node is { } n && n.Edges.Count == 2 && n.Edges[0].T.Fwd != n.Edges[1].T.Fwd;
    /// <summary>The highway a ramp leaves (or joins) at an anchor, seen the way the ramp runs, or null where it only carries on from the end of a road.</summary>
    PathMaker.Main? MainAt(Anchor a, Vector2 dir, bool leaving, Vector2 other)
    {
        PathMaker.Main Make(float bend, RoadType t) { float side = t.OneWay && (other - a.P).Dot(Curve2.RightOf(dir)) < 0 ? -1 : 1; return Kind == RoadKind.Ramp ? MergeLane.Tie(a.P, dir, bend, t, side, MergeSize > 0) : Slim(t) ? MergeLane.Tie(a.P, dir, bend, t, side, MergeSize > 0 && leaving && T.Fwd < t.Fwd && !Splits(a), T) : new(dir, bend, Room(t), side, a.P); }
        float Bend(Curve2 c, bool with) => !c.IsArc ? 0 : MathF.Sign(c.Sweep) * (with ? 1 : -1) / c.R; float Room(RoadType t) => t.Asphalt + T.Asphalt + 1.4f;
        if (a.Edge is { } e) return e.T.Fast && (Kind != RoadKind.Ramp || e.T.TakesMergeLane) ? Make(Bend(e.C.Piece(a.S), e.C.Dir(a.S).Dot(dir) > 0), e.T) : null;
        if (a.Node is not { Legs.Length: > 1 } n) return null; bool main = Kind == RoadKind.Ramp && OnHighway(a); /* not another ramp that lies along it */ bool Is(RoadEdge e) => main ? e.T.TakesMergeLane : e.T.Fast; int on = Array.FindIndex(n.Legs, l => Is(l.E) && (leaving ? l.Dir(0) : -l.Dir(0)).Dot(dir) > 0.985f), back = Array.FindIndex(n.Legs, l => Is(l.E) && (leaving ? -l.Dir(0) : l.Dir(0)).Dot(dir) > 0.985f); if (on < 0 || back < 0) return null;
        var m = n.Legs[on]; var whole = n.Legs[back].E.T; /* the piece with all the lanes */ return Kind == RoadKind.Ramp && !m.E.T.TakesMergeLane ? null : Make(Bend(m.E.C.Piece(m.AtStart ? 0 : m.E.Length), m.AtStart == leaving), !Parting.Old && whole.OneWay && whole.TakesMergeLane && m.E.T.OneWay ? whole : m.E.T);
    }

    /// <summary>The middle of the highway at either end of the ramp in hand, which itself begins on the outer lane.</summary>
    Vector2? _from, _to; /// <summary>The way of the road in hand, as the blue preview shows it.</summary>
    public IReadOnlyList<Curve2> Preview => _plan?.Pieces;
    /// <summary>The highway at either end of the ramp in hand, and why it can't join there, if it can't.</summary>
    PathMaker.Main? _main0, _main1; string _no;
    /// <summary>
    /// A ramp only ever runs out of (or into) the outer lane. At a spot where another ramp does so already on the same side, the two would lie in each other; and too close to the
    /// highway there is no bend gentle enough.
    /// </summary>
    void Mind(List<Curve2> way)
    {
        if (Kind != RoadKind.Ramp || _main0 == null && _main1 == null) return; bool Taken(Anchor a, PathMaker.Main m) => a.Node != null && a.Node.Edges.Any(r => r.T.Kind == RoadKind.Ramp && (r.C.At(r.A == a.Node ? Math.Min(30, r.Length / 2) : r.Length - Math.Min(30, r.Length / 2)) - a.P).Dot(Curve2.RightOf(m.Dir)) * m.Side > 0);
        if (_main0 is { } f && Taken(_start.Value, f) || _main1 is { } t && Taken(_hover, t)) { _no = "There is a ramp at this spot already"; return; }
        if (way == null || _main0 is { } g && (way[0].Dir(0).Dot(g.Dir) < 0.985f || way[0].A.DistanceTo(g.At) > 1) || _main1 is { } u && (way[^1].Dir(way[^1].Length).Dot(u.Dir) < 0.985f || way[^1].B.DistanceTo(u.At) > 1)) _no = "No room for a gentle bend here";
    }
    /// <summary>Where along the highway the ramp in hand would fit, in words. Null when it fits nowhere near. It really tries: the next place in either direction where the same ramp can be built.</summary>
    string Elsewhere()
    {
        var keep = (_start, _hover, _from, _to, _main0, _main1, _no); string say = null; var ends = new List<(bool leave, Vector2 p, Vector2 dir)>(); if (_main1 is { } t) ends.Add((false, _hover.P, t.Dir)); if (_main0 is { } f) ends.Add((true, _start.Value.P, f.Dir)); var line = _hover.P - _start.Value.P;
        // Drawn against the traffic: the same ramp from the other end is the one that fits this side of the highway.
        if (ends.Any(q => q.dir.Dot(line) < 0)) { (_start, _hover) = (_hover, _start.Value); _no = null; if (Path() is { } back && _no == null) { var (u0, u1) = Heights(back); if (Planner.Plan(back, T, u0, u1, _from, _to) is { Ok: true } p0) { say = "Traffic on this side runs the other way: draw the ramp from its other end"; _fix = (_start.Value, _hover, p0); } } (_start, _hover, _from, _to, _main0, _main1, _no) = keep; if (say != null) return say; }
        foreach (var (leave, p, dir) in ends)
        {
            var at = new[] { p, p }; var go = new[] { dir, -dir }; for (int d = 20; d <= 200 && say == null; d += 20) for (int k = 0; k < 2 && say == null; k++)
            {
                int w = leave ? k : 1 - k; if (go[w] == Vector2.Zero) continue; var e = Net.Nearest(at[w] + go[w] * 20, 8, out float s, x => x.T.TakesMergeLane); if (e == null) { go[w] = Vector2.Zero; continue; } at[w] = e.C.At(s); go[w] = e.C.Dir(s) * (e.C.Dir(s).Dot(go[w]) >= 0 ? 1 : -1); if (s < 14 || s > e.Length - 14) continue;
                var a = new Anchor { P = at[w], Edge = e, S = s }; if (leave) _start = a; else _hover = a; _no = null; if (Path() is { } way && _no == null) { var (u0, u1) = Heights(way); if (Planner.Plan(way, T, u0, u1, _from, _to) is { Ok: true } p1) { say = $"{(leave ? "Leave" : "Join")} the highway about {Units.Len(d)} further {(w == 0 ? "on" : "back")}"; _fix = (_start.Value, _hover, p1); } }
                (_start, _hover, _from, _to, _main0, _main1, _no) = keep;
            }
            if (say != null) break;
        }
        return say;
    }
    /// <summary>Whether another ramp meets the highway close to an end of this one.</summary>
    bool Crowded(Anchor a, PathMaker.Main? m) => m != null && _c.Net.EdgesIn(new Rect2(a.P, Vector2.Zero).Grow(130)).Any(r => r.T.Kind == RoadKind.Ramp && (OnHighway(new Anchor { Node = r.A }) && r.A.P.DistanceTo(a.P) < 130 || OnHighway(new Anchor { Node = r.B }) && r.B.P.DistanceTo(a.P) < 130));
    List<Curve2> Path() { _from = _to = null; _main0 = _main1 = null; _no = null; var way = Shape(); if (_main0 != null || _main1 != null) Mind(way); return way ?? (_no != null ? PathMaker.Smooth(_start.Value.P, null, _hover.P, null) : null); }
    List<Curve2> Shape()
    {
        var a = _start.Value.P; var b = _hover.P; if (a.DistanceTo(b) < 1f) return null; float minR = Math.Max(T.Half + 4, T.MinRadius);
        if (_inking && _ink.Count > 6)
        {
            var ink = new List<Vector2>(_ink); float cut = Math.Min(36, a.DistanceTo(b) * 0.35f); if (_hover.Tied) ink.Add(b); if (Flows && Kind == RoadKind.Ramp)
            {
                // Drawn by hand the ramp still begins on the outer lane: the first bit of the line, across the highway, does not count.
                if (_start.Value.Tied && Along(_start.Value, b - a, true) is { } d0 && MainAt(_start.Value, d0, true, b) is { } m0) { ink.RemoveAll(q => q.DistanceTo(a) < cut); ink.Insert(0, m0.At); _from = a; _main0 = m0; }
                if (_hover.Tied && Along(_hover, b - a, false) is { } d1 && MainAt(_hover, d1, false, a) is { } m1) { ink.RemoveAll(q => q.DistanceTo(b) < cut); ink.Add(m1.At); _to = b; _main1 = m1; }
            }
            return PathMaker.Fit(ink, Flows || _start.Value.Tied ? StartDir(ink[Math.Min(4, ink.Count - 1)]) : null, _hover.Tied ? Along(_hover, b - ink[Math.Max(0, ink.Count - 6)], false) : null, minR);
        }
        if (Flows && T.Merges)
        {
            Vector2? da = _start.Value.Dir ?? (_start.Value.Tied ? Along(_start.Value, b - a, true) : null), db = _hover.Dir ?? (_hover.Tied ? Along(_hover, b - a, false) : null); var from = _start.Value.Dir == null && da is { } u ? MainAt(_start.Value, u, true, b) : null; var to = _hover.Dir == null && db is { } w ? MainAt(_hover, w, false, a) : null;
            if ((from != null || to != null) && (PathMaker.Slip(a, da, from, b, db, to, Kind != RoadKind.Ramp && !Parting.Old) ?? Tight(from?.At ?? a, da, to?.At ?? b, db)) is { } slip) { if (Kind != RoadKind.Ramp) { if (from is { } f0 && f0.At.DistanceTo(a) > 0.05f) _from = a; if (to is { } t0 && t0.At.DistanceTo(b) > 0.05f) _to = b; } if (Kind == RoadKind.Ramp) { _from = from != null ? a : null; _to = to != null ? b : null; _main0 = from; _main1 = to; } return Mode == RoadMode.Curve ? Bends(slip) : slip; }
            if (Kind == RoadKind.Ramp && (from != null || to != null)) { _main0 = from; _main1 = to; return null; }
            // With Tab: the same gentle way out of the highway, and then another bend towards an open end.
            List<Curve2> Bends(List<Curve2> way)
            {
                var l = new List<List<Curve2>> { way }; bool open = from != null ? to == null && !_hover.Tied : !_start.Value.Tied && _start.Value.Dir == null; if (open && way.Count > 1 && way.Sum(c => MathF.Abs(c.Sweep)) < 2.6f) { var w = from != null ? way : way.AsEnumerable().Reverse().Select(c => c.Reversed()).ToList(); var c0 = w[0]; var dir = c0.Dir(c0.Length); foreach (float t in new[] { 90f, 45, 135 }) if (PathMaker.Bend(c0.B, dir, w[^1].B, t * (dir.Cross(w[^1].B - c0.B) >= 0 ? 1 : -1)) is { } p && p.All(c => !c.IsArc || c.R >= 30)) { p.Insert(0, c0); l.Add(from != null ? p : p.AsEnumerable().Reverse().Select(c => c.Reversed()).ToList()); } } return l[Math.Abs(Variant) % l.Count];
            }
            // Where there is no room for a long gentle bend, any that still flows along the highway.
            List<Curve2> Tight(Vector2 p, Vector2? dp, Vector2 q, Vector2? dq) => PathMaker.Smooth(p, dp, q, dq) is { } s && (from == null || s[0].Dir(0).Dot(dp.Value) > 0.99f) && (to == null || s[^1].Dir(s[^1].Length).Dot(dq.Value) > 0.99f) && s.TrueForAll(c => !c.IsArc || c.R >= minR && MathF.Abs(c.Sweep) < 3) ? s : null;
        }
        if (_bow is { } bow) return Bow(a, b, bow, minR); if (Flows) return PathMaker.Smooth(a, _start.Value.Dir ?? (_start.Value.Tied ? Along(_start.Value, b - a, true) : null), b, _hover.Dir ?? (_hover.Tied ? Along(_hover, b - a, false) : null));
        if (Lines) return new() { Curve2.Line(a, b) };
        if (Mode == RoadMode.Free)
        {
            if (_bend is { } m) return m.DistanceTo(b) < 2 ? null : PathMaker.Smooth(a, (m - a).Normalized(), b, _hover.Tied && Along(_hover, b - m, false) is { } sq && sq.Dot((b - m).Normalized()) > 0.6f ? sq : (b - m).Normalized());
            return PathMaker.Smooth(a, _start.Value.Dir, b, _start.Value.Dir != null && _hover.Tied ? Along(_hover, b - a, false) : null);
        }
        var d = StartDir(b) ?? PathMaker.Snap45(MathF.Abs((b - a).X) >= MathF.Abs((b - a).Y) ? new Vector2((b - a).X, 0) : new Vector2(0, (b - a).Y));
        var v = b - a; var right = Curve2.RightOf(d); float x = v.Dot(d), y = v.Dot(right), side = y >= 0 ? 1 : -1; y = MathF.Abs(y);
        if (y < 0.6f && x > 0) return new() { Curve2.Line(a, a + d * x) };
        var options = new List<List<Curve2>>();
        void Try(float turn) { var p = PathMaker.Bend(a, d, b, turn * side); if (p != null && p.All(q => !q.IsArc || q.R >= minR)) options.Add(p); }
        float ang = MathF.Atan2(y, x) * 180 / MathF.PI;
        // Arrive square at an existing road when one of the bends allows it.
        if (_hover.Edge != null)
        {
            var nrm = _hover.Edge.C.Right(_hover.S);
            foreach (float t in new[] { 90f, 45f, 135f }) { float r = t * side * MathF.PI / 180; var ed = d * MathF.Cos(r) + right * MathF.Sin(r); if (MathF.Abs(ed.Dot(nrm)) > 0.98f) Try(t); }
        }
        if (ang < 40) { Try(45); Try(90); } else { Try(90); Try(45); }
        Try(135);
        if (y >= 2 * minR)
        {
            // Hairpin: two quarter turns.
            var one = Curve2.ArcFrom(a + d * Math.Max(x, 0), d, y / 2, side * MathF.PI / 2); var two = Curve2.ArcFrom(one.B, one.Dir(one.Length), y / 2, side * MathF.PI / 2);
            var u = new List<Curve2>(); if (x > 0.3f) u.Add(Curve2.Line(a, one.A)); u.Add(one); u.Add(two); if (x < -0.3f) u.Add(Curve2.Line(two.B, b)); options.Add(u);
        }
        if (options.Count == 0) return new() { Curve2.Line(a, b) };
        return options[Math.Abs(Variant) % options.Count];
    }

    void PlanGrid()
    {
        var a = _start.Value.P; var b = _hover.P; float cw = BlockCols * 8, rw = BlockRows * 8;
        // In line with the street it grows out of, or else with the one it ends at.
        var ux = StartDir(b) ?? DirAt(_hover) ?? new Vector2(1, 0); var uy = Curve2.RightOf(ux);
        var v = b - a; float w = v.Dot(ux), h = v.Dot(uy); int nx = (int)MathF.Round(MathF.Abs(w) / cw), ny = (int)MathF.Round(MathF.Abs(h) / rw);
        if (nx + ny == 0 || nx > 14 || ny > 14) return; ux *= MathF.Sign(w); uy *= MathF.Sign(h);
        // Blocks that already have their street are left out, one by one, so a grid can grow out of another one.
        void Line(Vector2 p, Vector2 step, int n)
        {
            var dir = step.Normalized(); int from = -1;
            for (int i = 0; i <= n; i++)
            {
                bool want = false; if (i < n) { var e = _c.Net.Nearest(p + step * (i + 0.5f), 3, out float es); want = e == null || MathF.Abs(e.C.Dir(es).Dot(dir)) <= 0.95f; }
                if (want) { if (from < 0) from = i; } else if (from >= 0) { _many.Add(_c.Planner.Plan(new() { Curve2.Line(p + step * from, p + step * i) }, T, 0, 0)); from = -1; }
            }
        }
        bool round = _c.Planner.RoundCorners; _c.Planner.RoundCorners = false;
        for (int i = 0; i <= nx; i++) Line(a + ux * (i * cw), uy * rw, ny);
        for (int j = 0; j <= ny; j++) Line(a + uy * (j * rw), ux * cw, nx);
        _c.Planner.RoundCorners = round;
    }

    // ------------------------------------------------------------ snapping

    /// <summary>Whether the road in hand can be joined to this one.</summary>
    bool Joins(RoadEdge e) => T.IsRail ? e.T.Kind == Kind : true;

    /// <summary>Roundabouts drop onto the nearest junction, from well outside it too, then onto roads, and only then onto open ground.</summary>
    Anchor RingSpot(Vector2 p)
    {
        _guides.Clear(); _pull = ""; if (SnapRoads)
        {
            // An old roundabout is replaced by a bigger one with the same middle.
            foreach (var e in _c.Net.EdgesIn(new Rect2(p, Vector2.Zero).Grow(8))) if (e.T.Kind == RoadKind.OneWay && e.C.IsArc && e.C.R <= 56 && e.C.C.DistanceTo(p) < e.C.R + 9 && e.B.Edges.Any(x => x != e && x.C.IsArc && x.C.C.DistanceTo(e.C.C) < 0.5f)) return new Anchor { P = e.C.C };
            float reach = Mathf.Clamp(Overlay.MetresPerPixel * 44f, 20f, 46f); RoadNode best = null; float bd = reach; foreach (var e in _c.Net.EdgesIn(new Rect2(p, Vector2.Zero).Grow(reach))) foreach (var n in new[] { e.A, e.B }) { if (n.Edges.Count < 3 && n.Edges.Count != 1) continue; float d = n.P.DistanceTo(p) + (Aim is { } y ? Math.Max(0, MathF.Abs(n.Y - y) - 3) * 2 : 0) + (n.Edges.Count == 1 ? 8 : 0); if (d < bd) { bd = d; best = n; } }
            if (best != null) return new Anchor { P = best.P, Node = best }; var on = _c.RoadAt(p, reach * 0.6f, Aim, out float s); if (on != null && !on.T.IsPath) { s = Math.Clamp(MathF.Round(s / 4) * 4, 0, on.Length); return new Anchor { P = on.C.At(s), Edge = on, S = s }; }
        }
        return new Anchor { P = SnapGrid ? new Vector2(MathF.Round(p.X / 8) * 8, MathF.Round(p.Y / 8) * 8) : p };
    }

    Anchor Snap(Vector2 p)
    {
        _guides.Clear(); _pull = "";
        // About 22 pixels of pull, in metres at this zoom.
        float reach = Mathf.Clamp(Overlay.MetresPerPixel * 22f, 5f, 30f); var net = Net; Vector2? from = _start?.P;
        if (SnapRoads)
        {
            var box = new Rect2(p, Vector2.Zero).Grow(Math.Max(40, reach + 20)); var near = net.EdgesIn(box);
            // The tip of a rounded corner: starting or ending a road there turns it back into a junction.
            // Pointing anywhere on the bend counts, but a real junction close by wins.
            if (!T.IsPath && !T.Fast && !T.IsRail && Mode != RoadMode.Roundabout)
            {
                float jn = 1e9f; foreach (var c in near) foreach (var q0 in new[] { c.A, c.B }) if (q0.Edges.Count != 2) jn = Math.Min(jn, q0.P.DistanceTo(p));
                foreach (var c in near)
                {
                    if (RoadPlanner.Tip(c) is not { } tip || tip == _start?.P) continue; float s0 = c.C.Closest(p, out float bd), td = tip.DistanceTo(p); bool onBend = bd < c.T.Half + 2 && s0 > c.Length * 0.08f && s0 < c.Length * 0.92f;
                    if (onBend || td < Math.Clamp(reach + 5, 10, 28) && td < jn) { _pull = "corner"; return new Anchor { P = tip, Axis = c.C.Dir(0) }; }
                }
            }
            // Roads and their ends. Pointing at the pavement is as good as pointing at the middle, and height never matters:
            // the new road climbs or dips to meet this one. It only decides between two roads that cross over each other.
            Anchor best = default; float bs = 1e9f;
            foreach (var e in near)
            {
                if (!Joins(e)) continue; float s = e.C.Closest(p, out float d), high = Aim is { } y ? Math.Max(0, MathF.Abs(e.HeightAt(s) - y) - 2) : 0, gap = Math.Max(0, d - e.T.Half) + Math.Min(high, 20) * 0.6f; if (gap > reach) continue;
                foreach (var (n, end) in new[] { (e.A, 0f), (e.B, e.Length) }) { if (_start?.Node == n) continue; float nd = n.P.DistanceTo(p) + high; if (nd < Math.Max(reach * 0.7f, e.T.Half * 0.9f) && nd * 0.5f < bs) { bs = nd * 0.5f; best = new Anchor { P = n.P, Node = n }; } }
                if (_start?.Edge == e && from is { } f0 && f0.DistanceTo(p) < e.T.Half + 6) continue; if (3 + gap >= bs) continue; float at = Mark(e, s, from, reach); if (T.Fast && e.T.Fast || T.IsRail) at = MathF.Round(s / 2) * 2;
                float keep = T.IsRail || T.Fast ? 14 : 9; float Keep(RoadNode n) => Kind == RoadKind.Ramp && e.T.Fast && n.Edges.Count <= 2 ? Math.Min(40, e.Length * 0.35f) : keep; /* no tiny piece of highway between a ramp and a joint that does nothing */ if (at < Keep(e.A)) at = 0; else if (at > e.Length - Keep(e.B)) at = e.Length; var node = at <= 0 ? e.A : at >= e.Length ? e.B : null; if (node != null && node == _start?.Node) continue; bs = 3 + gap; best = new Anchor { P = e.C.At(at), Edge = node == null ? e : null, Node = node, S = at };
            }
            if (bs < 1e8f) { _pull = best.Node != null ? best.Node.Edges.Count > 1 ? "junction" : "road end" : "road"; return best; }
        }
        var q = p; bool whole = SnapGrid && !T.Fast && !T.IsRail; bool rays = Lines && !Flows || Mode == RoadMode.Free && !_inking && _bend == null && _start?.Dir == null;
        if (_inking) return new Anchor { P = Inside(p) };
        if (from is { } a && rays)
        {
            var v = p - a; float len = v.Length(); if (len < 0.5f) return new Anchor { P = p }; Vector2? dir = null;
            if (SnapAngle)
            {
                // Right angles pull harder than half ones; further out the pull weakens to a few metres to either side.
                float bo = 1e9f; foreach (var (d, strong) in Rays()) { float along = v.Dot(d); if (along <= 0) continue; float off = (v - d * along).Length(), tol = Math.Min(len * (strong ? 0.17f : 0.10f), reach * (strong ? 1.1f : 0.7f)); if (off < tol && off < bo) { bo = off; dir = d; } }
            }
            var u = dir ?? v / len; float L = dir is { } d1 ? v.Dot(d1) : len; if (whole) L = Math.Max(8, MathF.Round(L / 8) * 8); q = a + u * L; if (SnapGuides) q = Guide(q, a, u, reach);
        }
        else
        {
            // Open ground: line up with what is near, or with the 8 m grid of the land when nothing is.
            bool lined = false; if (SnapGuides) { var g = Guide(p, null, default, reach); lined = g != p; q = g; } if (!lined && whole && net.Nearest(p, 120, out _, Joins) == null) q = new Vector2(MathF.Round(p.X / 8) * 8, MathF.Round(p.Y / 8) * 8);
        }
        return new Anchor { P = Inside(q) };
    }
    /// <summary>The map edge pulls too: a road that nearly reaches it is meant to leave the city.</summary>
    Vector2 Inside(Vector2 q) { float m = Mathf.Clamp(Overlay.MetresPerPixel * 18, 8, 60); return W.ToBorder(q, m); }

    /// <summary>The best point to join a road: square across from where we come from, on a straight or half-right line, or at a whole plot.</summary>
    float Mark(RoadEdge e, float s, Vector2? from, float reach)
    {
        float best = SnapGrid ? MathF.Round(s / 8f) * 8f : s;
        if (from is { } f && (Lines || Mode == RoadMode.Free))
        {
            float bd = Math.Min(reach, 14) * 0.8f; var hits = new List<(float, float)>(); float foot = e.C.Closest(f, out _); if (MathF.Abs(foot - s) < bd) { bd = MathF.Abs(foot - s) * 0.7f; best = foot; }
            if (SnapAngle) foreach (var (d, _) in Rays()) { hits.Clear(); Curve2.Intersect(Curve2.Line(f, f + d * 3000), e.C, hits); foreach (var (_, sb) in hits) if (MathF.Abs(sb - s) < bd) { bd = MathF.Abs(sb - s); best = sb; } }
        }
        return Math.Clamp(best, 0, e.Length);
    }

    /// <summary>Directions that pull: straight on, square and half-right from the road we leave, or from the compass on open ground.</summary>
    IEnumerable<(Vector2 d, bool strong)> Rays()
    {
        float b = DirAt(_start.Value) is { } t ? MathF.Atan2(t.Y, t.X) : Nearby(_start.Value.P);
        for (int i = 0; i < 8; i++) { var u = Curve2.Unit(b + i * MathF.PI / 4); yield return (new Vector2(MathF.Abs(u.X) < 1e-4f ? 0 : u.X, MathF.Abs(u.Y) < 1e-4f ? 0 : u.Y), i % 2 == 0); }
    }
    /// <summary>A road that starts in the open runs parallel to its neighbours.</summary>
    float Nearby(Vector2 p) { var e = Net.Nearest(p, 220, out float s, Joins); if (e == null) return 0; var t = e.C.Dir(s); return MathF.Atan2(t.Y, t.X); }
    static Vector2? DirAt(Anchor a) => a.Dir ?? (a.Axis is { } x ? x : a.Edge != null ? a.Edge.C.Dir(a.S) : a.Node?.AnyLegs.Length > 0 ? a.Node.AnyLegs[0].Dir(0) : null);

    /// <summary>Lines up with nearby junctions and road ends, showing a guide line when it does. Where two guides cross, their crossing wins.</summary>
    Vector2 Guide(Vector2 q, Vector2? from, Vector2 dir, float reach)
    {
        float tol = Math.Min(reach * 0.55f, 9f); var on = new List<(Vector2 p, Vector2 n, Vector2 g, float off)>();
        foreach (var e in Net.EdgesIn(new Rect2(q, Vector2.Zero).Grow(420))) if (Joins(e)) foreach (bool atA in new[] { true, false })
        {
            var n = atA ? e.A : e.B; float far = n.P.DistanceTo(q); if (far < 12 || far > 420) continue; var t = atA ? e.C.Dir(0) : e.C.Dir(e.Length);
            foreach (var g in new[] { t, Curve2.RightOf(t) })
            {
                float k = (q - n.P).Dot(g); var at = n.P + g * k; float off = at.DistanceTo(q); if (off >= tol) continue;
                if (from is { } a)
                {
                    // Keep to the line being drawn: move along it to where it meets the guide.
                    float den = dir.X * g.Y - dir.Y * g.X; if (MathF.Abs(den) < 0.3f) continue; var w = n.P - a; float m = (w.X * g.Y - w.Y * g.X) / den; if (m < 8) continue; at = a + dir * m; off = at.DistanceTo(q); if (off >= tol) continue;
                }
                on.Add((at, n.P, g, off));
            }
        }
        if (on.Count == 0) return q; on.Sort((x, y) => x.off.CompareTo(y.off)); var one = on[0];
        if (from == null) foreach (var two in on) { float den = one.g.X * two.g.Y - one.g.Y * two.g.X; if (MathF.Abs(den) < 0.5f) continue; var w = two.n - one.n; float m = (w.X * two.g.Y - w.Y * two.g.X) / den; var x = one.n + one.g * m; if (x.DistanceTo(q) > tol * 1.4f) continue; _guides.Add((one.n, x)); _guides.Add((two.n, x)); return x; }
        _guides.Add((one.n, one.p)); return one.p;
    }

    // ------------------------------------------------------------ preview

    void ClearGhosts() { foreach (var g in _ghosts) g.QueueFree(); _ghosts.Clear(); }

    void DrawGhosts()
    {
        ClearGhosts(); var ok = new Color(0.30f, 0.68f, 1f, 0.72f); var bad = new Color(1f, 0.25f, 0.18f, 0.72f);
        if (_plan != null) Ghost(_plan, _plan.Ok ? ok : bad); if (_twin is { Pieces.Count: > 0 }) Ghost(_twin, _twin.Ok && _plan.Ok ? ok : bad);
        if (_fix is { } offer) Ghost(offer.plan, new Color(0.35f, 0.85f, 0.45f, 0.8f)); GhostOver(ok, bad); foreach (var m in _many) Ghost(m, m.Ok ? ok : bad);
        foreach (var m in _many.Append(_plan)) if (m != null && m.Ok) foreach (var (e, tip) in m.Square) Ghost(RoadPlan.Legs(e, tip), ok);
        if (Mode == RoadMode.Roundabout)
        {
            var pl = new RoadPlan { Type = RoadType.Of(RoadKind.OneWay) }; var c = _hover.P; for (int i = 0; i < 4; i++) pl.Pieces.Add(Curve2.Arc(c, _ring, -i * MathF.PI / 2, -MathF.PI / 2));
            pl.Length = pl.Pieces.Sum(x => x.Length); float y = Math.Max(_c.Hf.Sample(c.X, c.Y), 0) + (_hover.Node != null ? _hover.Node.Y - _c.Hf.Sample(c.X, c.Y) : _hover.Edge != null ? _hover.Edge.HeightAt(_hover.S) - _c.Hf.Sample(c.X, c.Y) : 0.3f); pl.Y = new[] { y, y }; pl.Bridge = new bool[2]; Ghost(pl, _ringError == null ? ok : bad);
        }
        if (Mode == RoadMode.Lanes) { if (_job != null) GhostJob(_job, ok); return; } if (NewLane) foreach (var (job, _, _) in _rampLanes) if (job.Ok) GhostJob(job, new Color(0.45f, 0.85f, 0.55f, 0.72f));
        if (_stroking) { if (_job != null) GhostJob(_job, ok); foreach (var l in Kept()) if (!InPart(l)) { var pl = new RoadPlan { Type = Mode == RoadMode.Upgrade ? T : l.E.T, Length = l.E.Length, Y = l.E.Y, Bridge = l.E.Bridge }; pl.Pieces.Add(l.E.C); Ghost(pl, ok); } }
        else if (Mode == RoadMode.Extras && Reach) { } else if (Mode is RoadMode.Upgrade or RoadMode.Extras && _up != null)
        {
            var t = Mode == RoadMode.Upgrade ? T : _up.T; var pl = new RoadPlan { Type = t, Length = _up.Length, Y = _up.Y, Bridge = _up.Bridge }; pl.Pieces.Add(_up.C); Ghost(pl, Mode == RoadMode.Extras ? Has(_up) ? new Color(1f, 0.6f, 0.3f, 0.5f) : ok : _up.T.Kind == Kind && !T.OneWay ? new Color(0.7f, 0.7f, 0.7f, 0.5f) : ok);
        }
    }

    void Ghost(RoadPlan p, Color col) { if (GhostOf(p, col, _view, _root) is { } g) _ghosts.Add(g); }
    /// <summary>A see-through model of a planned road.</summary>
    static Shader _through;
    /// <summary>The same once more, faint, where a hill or a house hides the road that is planned.</summary>
    static ShaderMaterial Through(ShaderMaterial m, Color col)
    {
        if (_through == null) { string code = m.Shader.Code; int a = code.IndexOf("render_mode"); _through = new Shader { Code = a >= 0 ? code.Insert(a + 11, " depth_test_disabled,") : code.Insert(code.IndexOf(";") + 1, "\nrender_mode depth_test_disabled;") }; }
        var t = (ShaderMaterial)m.Duplicate(); t.Shader = _through; t.SetShaderParameter("ghost_color", new Color(col, col.A * 0.42f)); t.RenderPriority = 4; return t;
    }
    /// <summary>The see-through roads on screen that are this player's own, for the others to see. Foreign: one of another player is being made.</summary>
    public static readonly List<(Node3D node, RoadPlan plan, Color col)> Ghosts = new(); public static bool Foreign;
    public static Node3D GhostOf(RoadPlan p, Color col, RoadView view, Node3D root) { var g = GhostNode(p, col, view, root); if (g == null || Foreign || Game.I?.Party?.On != true) return g; Ghosts.RemoveAll(x => !GodotObject.IsInstanceValid(x.node) || x.node.IsQueuedForDeletion()); Ghosts.Add((g, p, col)); return g; }
    static Node3D GhostNode(RoadPlan p, Color col, RoadView view, Node3D root)
    {
        if (p.Y == null) return null; if (p.Type.IsSubway) { var g = TunnelView.Ghost(p, col); root.AddChild(g); return g; } var buf = new RoadBuf(); float acc = 0;
        foreach (var c in p.Pieces) { float a = acc; RoadMesher.Sweep(buf, c, p.Type, 0, c.Length, s => p.HeightAt(a + s) + 0.22f, s => p.BridgeAt(a + s), 0, 0, 0); acc += c.Length; }
        if (buf.Count == 0) return null; var o = new Vector3(p.Pieces[0].A.X, 0, p.Pieces[0].A.Y); for (int i = 0; i < buf.P.Count; i++) buf.P[i] -= o;
        var mat = (ShaderMaterial)view.GhostMat.Duplicate(); mat.SetShaderParameter("ghost_color", col); mat.RenderPriority = 5; mat.NextPass = Through(mat, col);
        var mi = new MeshInstance3D { Mesh = buf.ToMesh(mat), Position = o, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; root.AddChild(mi); return mi;
    }

    float Y(Vector2 p) => T.IsSubway ? _c.Hf.Sample(p.X, p.Y) - RoadPlanner.Deep + 0.4f : Math.Max(_c.Hf.Sample(p.X, p.Y), 0) + 0.4f;
    float Y(Anchor a) => a.Node != null ? a.Node.Y + 0.4f : a.Edge != null ? a.Edge.HeightAt(a.S) + 0.4f : Y(a.P);
    Vector3 V(Vector2 p) => new(p.X, Y(p), p.Y);
    static readonly Color Blue = new(0.45f, 0.80f, 1f), Red = new(1f, 0.42f, 0.34f), White = new(1, 1, 1, 0.9f), Gold = new(1f, 0.86f, 0.35f);

    public void DrawOverlay(Overlay o)
    {
        foreach (var (a, b) in _guides) o.Line3(V(a), V(b), new Color(Gold, 0.75f), 1.5f, true);
        if (Joining) { DrawLanes(o); return; } if (Mode == RoadMode.Junction) { DrawJunction(o); return; }
        if (!OnRoads)
        {
            var at = new Vector3(_hover.P.X, Y(_hover), _hover.P.Y); o.Ring(at, _hover.Node != null || _hover.Axis != null ? 5.5f : _hover.Edge != null ? 4.5f : 3f, _hover.Tied ? Gold : Blue, 2.2f);
            // From this height down to the ground, so it is clear what is being joined.
            if (T.IsSubway) Plumb(o, _hover.P, at.Y); else if (_hover.Tied && at.Y - Y(_hover.P) > 2) { o.Line3(at, V(_hover.P), new Color(Gold, 0.6f), 1.5f, true); if (_plan == null) o.Label(at, $"joins at +{Units.Size(at.Y - Y(_hover.P))}", White, new Vector2(18, 14), 13); }
        }
        if (_plan != null)
        {
            var col = _plan.Ok ? Blue : Red; DrawPlan(o, _plan, col);
            var at = _plan.At(_plan.Length, out _); string txt = $"{City.Usd(_plan.Cost + (_twin?.Cost ?? 0) + LaneCost)}    {(_plan.MaxGrade >= 0.095f && !T.IsSubway ? $"{_plan.MaxGrade * 100:0}% steep" : Units.Len(_plan.Length))}";
            float over = _even != null ? _plan.HeightAt(_plan.Length) - Under(at, Vector2.Right) : _hover.Tied ? 0 : Elevation; if (MathF.Abs(over) > 0.5f) txt += over > 0 ? $"    {Units.Size(over)} above the ground" : $"    {Units.Size(-over)} into the hill"; txt += BridgeOf(_plan); if (T.IsSubway) txt += $"    {Units.Size(Enumerable.Range(0, 21).Max(i => { var q = _plan.At(_plan.Length * i / 20, out _); return Math.Max(_c.Hf.Sample(q.X, q.Y), 0) - _plan.HeightAt(_plan.Length * i / 20); }))} deep"; if (_plan.Level.Count > 0) txt += $"    {_plan.Level.Count} level crossing{(_plan.Level.Count == 1 ? "" : "s")}"; txt += HousesGo(_plan.Demolished);
            o.Label(new Vector3(at.X, _plan.HeightAt(_plan.Length) + 2, at.Y), _plan.Ok ? txt : _plan.Error, _plan.Ok ? White : Red, new Vector2(18, -30)); DrawNotes(o, new Vector3(at.X, _plan.HeightAt(_plan.Length) + 2, at.Y));
            // Curve radius and turn.
            if (_plan.Pieces.Count < 5 && (Mode != RoadMode.Draw || _tail)) foreach (var c in _plan.Pieces) if (c.IsArc && MathF.Abs(c.Sweep) > 0.1f) { var m = c.At(c.Length / 2); float sg = MathF.Sign(c.Sweep); var ip = m + c.Right(c.Length / 2) * sg * Math.Min(c.R * 0.45f, 22); o.Label(V(ip), $"{MathF.Abs(c.Sweep) * 180 / MathF.PI:0}°  R {Units.Len(c.R)}", new Color(1, 1, 1, 0.8f), Vector2.Zero, 13); }
            Angles(o, White);
        }
        else if (_over != null) DrawOver(o); else if (_start != null && Mode != RoadMode.Grid) o.Ring(new Vector3(_start.Value.P.X, Y(_start.Value), _start.Value.P.Y), 4, Blue, 2);
        if (_tail && _bow is { } pull) { var p0 = V(_end.P); var p1 = V(_end.P + pull * Math.Max(12, Overlay.MetresPerPixel * 60)); o.Line3(p0, p1, Gold, 2, true); o.Dot(p1, 5, Gold, new Color(0, 0, 0, 0.6f), 1.5f); }
        if (_bend is { } bend) { o.Line3(V(_start.Value.P), V(bend), new Color(Blue, 0.6f), 1.5f, true); o.Line3(V(bend), V(_hover.P), new Color(Blue, 0.6f), 1.5f, true); o.Ring(V(bend), 3, Blue, 2); }
        if (_inking && _ink.Count > 2) o.Poly3(_ink.Select(V).ToList(), new Color(1, 1, 1, 0.35f), 1.5f);
        if (_many.Count > 0) DrawGrid(o);
        if (Mode == RoadMode.Roundabout) o.Label(V(_hover.P), _ringError ?? $"{Units.Len(_ring * 2)} across{(_ring != RingRadius ? ", to fit" : "")}    {City.Usd(City.RingCost(_ring))}", _ringError == null ? White : Red, new Vector2(18, -30));
        if (Easing) { if (_node is { } joint) DrawMerge(o, joint, new Vector3(joint.P.X, joint.Y + 0.6f, joint.P.Y)); else DrawReach(o); return; } if (Mode == RoadMode.Extras && Reach) { DrawReach(o); return; } if (Mode == RoadMode.Extras && !Widen && (Extra & RoadOpt.Tram) != 0) Flow(o, _c); if (Directed) { DrawStroke(o); return; } if (_up == null) return; var mid = _up.C.At(_up.Length / 2); var spot = new Vector3(mid.X, _up.HeightAt(_up.Length / 2) + 2, mid.Y);
        if (Mode == RoadMode.Upgrade) { var (no, cost, lost) = Price(_up, false); bool same = _up.T.Kind == Kind; o.Label(spot, same ? $"{_up.Name} is already a {T.Name.ToLower()}" : no != null ? $"{_up.Name}: {no}" : $"{_up.Name}: {_up.T.Name} to {T.Name.ToLower()}    {City.Usd(cost)}{HousesGo(lost)}", same || no == null ? White : Red, new Vector2(18, -30)); }
        else if (Mode == RoadMode.Extras) o.Label(spot, Has(_up) ? $"{_up.Name}: click to {(Widen || Extra == RoadOpt.RushLane ? "bring the parking back" : "remove")}" : Widen && _up.Flex ? $"{_up.Name}: the rush-hour lane is for traffic all day, no parking" : Extra == RoadOpt.RushLane && !Widen && City.WhyNoRushLane(_up) == null ? $"{_up.Name}: one more lane{(_up.T.OneWay ? "" : " each way")} from {RushLane.Hours}, parking the rest of the time    {City.Usd(_c.ExtraCost(_up, Extra))}" : Widen ? _up.T.Wider is { } wk ? $"{_up.Name}: {RoadType.Of(wk).Fwd} lanes each way, no parking    {City.Usd(City.UpgradeCost(_up, RoadType.Of(wk)))}" : "No room for more lanes here" : _c.WhyNoExtra(_up, Extra) ?? $"{_up.Name}    {City.Usd(_c.ExtraCost(_up, Extra))}", White, new Vector2(18, -30));
    }

    /// <summary>What a junction can take, arm by arm, against what arrives at this hour.</summary>
    void DrawJunction(Overlay o)
    {
        if (Walking) { DrawCrosswalk(o); return; } if (_node is not { } n) return; var c = new Vector3(n.P.X, n.Y + 0.6f, n.P.Y); if (Control == Merging) { DrawMerge(o, n, c); return; } o.Ring(c, n.Legs.Max(l => l.Cut) + 3, Heat(n.Factor), 3); string now = n.Control switch { NodeControl.Signals => "Traffic lights", NodeControl.Stop => "Stop signs", NodeControl.AllStop => "All-way stop", NodeControl.RightOnly => "Right turns only", _ => "Right of way" };
        o.Label(c + Vector3.Up * 5, $"{now}{(n.Set is 0 or RoadNetwork.AutoLights ? " (automatic)" : "")}    {n.Factor:0.00} full", White, new Vector2(18, -34));
        foreach (var l in n.Legs) { if (!l.CanArrive) continue; int w = l.Way; var p = l.At(l.Cut + 10); o.Label(new Vector3(p.X, l.Y(l.Cut + 10) + 1.5f, p.Y), $"{l.E.Fill[w]:0.00}{(l.E.Queue[w] > 1 ? $"    {l.E.Queue[w]:0} waiting" : "")}", Heat(l.E.Fill[w]), Vector2.Zero, 13); }
        if (Control == 9) o.Label(c + Vector3.Up * 5, HasPockets(n) ? "Click to remove the turn lanes" : $"Add left-turn lanes    {City.Usd(_c.PocketCost(n))}", White, new Vector2(18, -8), 13); else if (Control != n.Set) o.Label(c + Vector3.Up * 5, $"Change it    {City.Usd(_c.ControlCost(Control))}", White, new Vector2(18, -8), 13);
    }
    /// <summary>The new crosswalk, and how far people walk today to get to the other side.</summary>
    void DrawCrosswalk(Overlay o)
    {
        if (_up is not { } e) return; if (_crossHas >= 0) { var at = e.Pos(_crossHas) + Vector3.Up * 0.6f; o.Ring(at, e.T.Asphalt + 2, new Color(1f, 0.6f, 0.3f), 3); o.Label(at, "Click to take the crosswalk away", White, new Vector2(18, -30)); return; } string no = _c.WhyNoCrosswalk(e, _crossS); var col = no == null ? Blue : Red; foreach (float d in new[] { -1.4f, 0, 1.4f }) { float s = Math.Clamp(_crossS + d, 0, e.Length); o.Line3(e.Pos(s, -e.T.Asphalt) + Vector3.Up * 0.5f, e.Pos(s, e.T.Asphalt) + Vector3.Up * 0.5f, col, 3); } float way = City.WayAcross(e, _crossS);
        o.Label(e.Pos(_crossS) + Vector3.Up * 2, no ?? $"Crosswalk    {City.Usd(_c.CrosswalkCost(e))}    {(way < 1 ? "people cross this quiet street anywhere already" : $"to the other side is a walk of {Units.Len(way)} today")}", no == null ? White : Red, new Vector2(18, -30));
    }
    /// <summary>The stretch between two ramps that would get a lane all the way, and what it costs.</summary>
    void DrawReach(Overlay o)
    {
        if (_up == null) return; var at = _up.Pos(_up.C.Closest(_raw, out _)) + Vector3.Up * 2; if (_reachNo != null) { o.Label(at, _reachNo, Red, new Vector2(18, -30)); return; } var g = MergeLane.GapOf(_up, _reachWay); float have = 0; foreach (var (e, w) in g.L) { if (e.Merge(w)) have += e.Length; int side = w == 0 ? 1 : -1; float x = (e.T.Asphalt + e.T.MergeW * 0.5f) * side; var l = new List<Vector3>(); int k = Math.Max(2, (int)(e.Length / 12)); for (int i = 0; i <= k; i++) l.Add(e.Pos(e.Length * i / k, x) + Vector3.Up * 0.6f); o.Poly3(l, _reach.asked ? new Color(1f, 0.6f, 0.3f) : Gold, 5); }
        o.Label(at, _reach.asked ? $"A lane all the way, {Units.Len(_reach.len)}. Click for the normal length" : _reach.whole ? $"A lane runs all the way already, {Units.Len(_reach.len)}" : $"A lane all the way, {Units.Len(_reach.len)}    {City.Usd(_c.MergeCost(Math.Max(0, _reach.len - have)))}", White, new Vector2(18, -30));
    }
    /// <summary>Where the merge lanes of this junction are, or would be.</summary>
    void DrawMerge(Overlay o, RoadNode n, Vector3 c)
    {
        o.Ring(c, 14, Gold, 3); int row = 0; bool off = MergeSize <= 0 || Has(n); foreach (var r in City.RampsAt(n))
        {
            MergeLane.At(n, r, out bool joins, out var main, out int way, out _); float now = MergeLane.Length(n, r), room = _c.MergeRoom(n, r, Math.Max(1, MergeSize), out var why), show = off ? now : room; float left = show; if (show > 0) foreach (var (e, w) in MergeLane.Run(n, main, way, joins, show, (_, _) => true, out _))
            {
                var pts = new List<Vector3>(); float len = Math.Min(left, e.Length), at = e.T.LaneOffset(e.T.Lanes(w)) * (w == 0 ? 1 : -1); for (int i = 0; i <= 12; i++) { float s = len * i / 12; pts.Add(e.Pos(joins == (w == 0) ? s : e.Length - s, at) + Vector3.Up * 0.6f); } o.Poly3(pts, off ? new Color(1, 0.6f, 0.3f) : Blue, 5); left -= e.Length;
            }
            string txt = off ? now > 1 ? $"Click to take away the {Units.Len(now)} merge lane" : "No merge lane here" : room <= 0 ? why : $"{(joins ? "Merge lane" : "Exit lane")}, {Units.Len(room)}    {City.Usd(_c.MergeCost(Math.Max(0, room - now)))}{(now > 1 ? $"    now {Units.Len(now)}" : "")}"; o.Label(c + Vector3.Up * 5, txt, !off && room <= 0 ? Red : White, new Vector2(18, -34 + 26 * row++));
        }
    }
    public static Color Heat(float v) => v < 0.7f ? new Color(0.55f, 0.95f, 0.6f) : v < 0.95f ? new Color(1f, 0.88f, 0.4f) : v < 1.1f ? new Color(1f, 0.62f, 0.3f) : new Color(1f, 0.36f, 0.32f);

    /// <summary>Centre line, whole-cell ticks and the plots the road will open up.</summary>
    void DrawPlan(Overlay o, RoadPlan p, Color col, bool plots = true)
    {
        float acc = 0; var line = new List<Vector3>(); var faint = new Color(col.R, col.G, col.B, 0.20f);
        foreach (var c in p.Pieces)
        {
            int n = Math.Max(1, (int)(c.Length / (c.IsArc ? 3f : 12f)));
            for (int i = 0; i <= n; i++) { float s = c.Length * i / n; var q = c.At(s); line.Add(new Vector3(q.X, p.HeightAt(acc + s) + 0.6f, q.Y)); }
            if (plots && p.Type.Zonable && Overlay.MetresPerPixel < 1.1f)
                for (int side = -1; side <= 1; side += 2)
                {
                    float inner = c.IsArc ? side * MathF.Sign(c.Sweep) : 0, ro = c.R - inner * p.Type.Half, deep = inner > 0 ? Math.Min(48, MathF.Floor(ro * 0.55f / 8) * 8) : 48; if (deep < 8) continue; int cnt = Math.Max(1, (int)MathF.Round(c.Length * (c.IsArc ? ro / c.R : 1) / 8)); if (cnt > 90) continue;
                    for (int i = 0; i <= cnt; i++) { float s = c.Length * i / cnt; if (p.BridgeAt(acc + s)) continue; o.Line3(V(c.Offset(s, side * p.Type.Half)), V(c.Offset(s, side * (p.Type.Half + deep))), faint, 1); }
                    for (float d = 0; d <= deep; d += 8) { var row = new List<Vector3>(); int k = c.IsArc ? Math.Max(4, cnt) : Math.Max(2, cnt / 3); for (int i = 0; i <= k; i++) row.Add(V(c.Offset(c.Length * i / k, side * (p.Type.Half + d)))); o.Poly3(row, faint, 1); }
                }
            acc += c.Length;
        }
        o.Poly3(line, col, 2.2f); if (p.Type.IsSubway) { for (int i = 1; i < line.Count; i++) o.Line3(Street(line[i - 1]), Street(line[i]), new Color(1, 1, 1, 0.55f), 1.5f, true); Plumb(o, p.At(0, out _), p.HeightAt(0)); }
        // One-way roads show which way they will run.
        if (p.Type.OneWay) for (float s = 12; s < p.Length - 4; s += Math.Max(26, Overlay.MetresPerPixel * 90)) { var q = p.At(s, out var d); float y = p.HeightAt(s) + 0.7f, k = Math.Clamp(Overlay.MetresPerPixel * 9, 2, 9); var r = Curve2.RightOf(d); Vector3 At(Vector2 v) => new(v.X, y, v.Y); o.Poly3(new() { At(q - d * k + r * k * 0.7f), At(q), At(q - d * k - r * k * 0.7f) }, White, 2.2f); }
    }

    /// <summary>A tunnel is drawn where it really lies. A dashed line in the street above it, and one straight up at each end, show what it runs under.</summary>
    void Plumb(Overlay o, Vector2 p, float y) { var a = new Vector3(p.X, y, p.Y); var b = Street(a); o.Line3(a, b, new Color(1, 1, 1, 0.55f), 1.5f, true); o.Ring(b, 2, new Color(1, 1, 1, 0.7f), 1.5f); }
    Vector3 Street(Vector3 q) => new(q.X, Math.Max(_c.Hf.Sample(q.X, q.Z), 0) + 0.5f, q.Z);

    /// <summary>Shows the angle to the road being continued or left.</summary>
    void Angles(Overlay o, Color col)
    {
        var s = _start.Value; Vector2? r = null; if (s.Node is { Edges.Count: > 0 } n) r = n.AnyLegs[0].Dir(0); else if (s.Edge != null) r = s.Edge.C.Dir(s.S); if (r is not { } d || _plan.Trims.Count > 0) return;
        var e = _plan.Pieces[0].Dir(0); float a0 = MathF.Atan2(d.Y, d.X), a1 = MathF.Atan2(e.Y, e.X), sw = Mathf.Wrap(a1 - a0, -MathF.PI, MathF.PI); if (MathF.Abs(sw) < 0.02f || MathF.Abs(sw) > 3.12f) return;
        float y = Y(s); Vector3 At(Vector2 q) => new(q.X, y, q.Y); var pts = new List<Vector3>(); for (int i = 0; i <= 16; i++) pts.Add(At(s.P + Curve2.Unit(a0 + sw * i / 16f) * 16)); o.Poly3(pts, col, 1.5f);
        o.Label(At(s.P + Curve2.Unit(a0 + sw / 2) * 24), $"{MathF.Abs(sw) * 180 / MathF.PI:0}°", col, Vector2.Zero, 13);
    }
}
