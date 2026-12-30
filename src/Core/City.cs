using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

public readonly record struct News(string Text, Vector3? Where, int Kind); // Kind 0 info, 1 good, 2 warning, 3 bad

/// <summary>The whole city: land, roads, zones, buildings, money and time. All player commands go through here.</summary>
public sealed partial class City
{
    public string Name = "New City"; public int Seed; public int MapKindId;
    public readonly HeightField Hf = new(); public readonly TreeField Trees = new();
    public readonly RoadNetwork Net = new(); public readonly RoadPlanner Planner; public readonly ZoneGrid Zones;
    public readonly Dictionary<int, Building> Buildings = new();
    int _nextBuilding = 1;
    readonly List<Building>[] _bhash = new List<Building>[W.Tiles * W.Tiles * 64 * 64];
    public double Money = 65e6;

    public event Action<Building> BuildingAdded, BuildingRemoved, BuildingChanged;
    public event Action<News> Newsflash;
    /// <summary>Lot size of a placed building in cells; filled in from the building factory.</summary>
    public Func<Look, (int w, int d)> CivicSize = _ => (4, 4);
    public Func<BuildingSpec, string> NameMaker = s => s.Look.ToString();

    public City()
    {
        for (int i = 0; i < _bhash.Length; i++) _bhash[i] = new();
        Planner = new RoadPlanner(Net, Hf) { Other = Rail, BuildingTest = TestRoad }; RailPlanner = new RoadPlanner(Rail, Hf) { Other = Net, BuildingTest = TestRoad }; Zones = new ZoneGrid(Net, Hf) { BuildingsIn = BuildingsIn, Rail = Rail, Asleep = Asleep };
        Rail.Changed += (edges, _, removed, rect) => { Zones.Rebuild(new HashSet<int>(), rect); Shade(edges, removed, rect); RailVersion++; };
        Net.Changed += (edges, nodes, removed, rect) => { var at = Net.Places; if (at.Length < 2) { using (Lapse("edit plots")) Zones.Rebuild(removed, rect); using (Lapse("edit reattach")) Reattach(rect); } else foreach (var q in at) { Zones.Rebuild(removed.Where(id => Zones.Strips.TryGetValue(id, out var s) && s[0].E.C.Bounds(s[0].E.T.Half).Intersects(q, true)).ToHashSet(), q); Reattach(q); } using (Lapse("edit street trees")) { LineStreets(removed, edges.Select(e => e.Id)); Shade(edges, removed, rect); } RoadsVersion++; NoteEdit(edges, nodes, removed); }; TrafficUpdated += AfterWork;
    }
    public int RoadsVersion;

    public void Say(string text, int kind = 0, Vector3? where = null) { if (!_hush) Newsflash?.Invoke(new News(text, where, kind)); }

    // ------------------------------------------------------------ building registry

    static void Hash(Rect2 r, Action<int> f)
    {
        int x0 = Math.Clamp((int)(r.Position.X / 64), 0, W.Tiles * 64 - 1), x1 = Math.Clamp((int)(r.End.X / 64), 0, W.Tiles * 64 - 1), z0 = Math.Clamp((int)(r.Position.Y / 64), 0, W.Tiles * 64 - 1), z1 = Math.Clamp((int)(r.End.Y / 64), 0, W.Tiles * 64 - 1);
        for (int z = z0; z <= z1; z++) for (int x = x0; x <= x1; x++) f(z * W.Tiles * 64 + x);
    }

    public IEnumerable<Building> BuildingsIn(Rect2 r)
    {
        var set = new HashSet<Building>();
        Hash(r, i => { foreach (var b in _bhash[i]) if (b.Box.Intersects(r)) set.Add(b); });
        return set;
    }
    public Building BuildingAt(Vector2 p)
    {
        foreach (var b in BuildingsIn(new Rect2(p, Vector2.Zero).Grow(1))) if (Poly.Contains(b.Ground, p, 0.3f)) return b;
        return null;
    }

    void Register(Building b)
    {
        b.Cellar = Centers.Count > 0 && NearCenter(b.Center); b.Core = MainDowntown(b.Center); if (b.Id == 0) b.Id = Fresh(_nextBuilding); _nextBuilding = Math.Max(_nextBuilding, b.Id + 1);
        Buildings[b.Id] = b; if (Serving(b)) _civics = null; Hash(b.Box, i => _bhash[i].Add(b));
        b.Cells.RemoveAll(c => { if (c.B == b && Poly.Contains(b.Ground, c.C)) return false; if (c.B == b) c.B = null; return true; }); // the ground may have changed since it took these
        foreach (var c in Zones.CellsIn(b.Box))
            if (Poly.Contains(b.Ground, c.C)) { c.B?.Cells.Remove(c); c.B = b; if (!b.Cells.Contains(c)) b.Cells.Add(c); }
        if (b.Edge == null && !_opening) ByPlots(b);
        BuildingAdded?.Invoke(b);
    }

    void Unregister(Building b)
    {
        if (!Buildings.Remove(b.Id)) return; if (Serving(b)) _civics = null;
        Hash(b.Box, i => _bhash[i].Remove(b));
        foreach (var c in b.Cells) c.B = null;
        b.Cells.Clear(); b.Planted = false;
        Trees.RemoveWhere(b.Box, t => Poly.Contains(b.Ground, new Vector2(t.X, t.Z)));
        BuildingRemoved?.Invoke(b);
    }

    public void Changed(Building b) => BuildingChanged?.Invoke(b);

    /// <summary>Points buildings at the road in front of them again after the network changed.</summary>
    void Reattach(Rect2 rect)
    {
        foreach (var b in BuildingsIn(rect.Grow(30))) Attach(b);
    }
    /// <summary>The street a building is on. One that stands further back than any rule allows still belongs to the street its plots were cut along: that is where it grew.</summary>
    void Attach(Building b) { AttachNear(b); if (b.Edge == null) ByPlots(b); }
    bool _opening;
    void ByPlots(Building b)
    {
        var e = b.Cells.Where(c => c.St.E.T.Zonable && Fronts(b.Civic, c.St.E) && Net.Edges.GetValueOrDefault(c.St.E.Id) == c.St.E).GroupBy(c => c.St.E).OrderByDescending(g => g.Count()).ThenBy(g => g.Key.Id).FirstOrDefault()?.Key; if (e == null) return;
        var f = b.FrontMid; b.Edge = e; b.EdgeS = e.C.Closest(f, out _); b.EdgeSide = (f - e.C.At(b.EdgeS)).Dot(e.C.Right(b.EdgeS)) >= 0 ? 1 : -1;
    }
    void AttachNear(Building b)
    {
        var f = b.FrontMid;
        b.Edge = Net.Nearest(f, 22f, out float s, e => Fronts(b.Civic, e) && !e.BridgeAt(e.C.Closest(f, out _)) && FacesRoad(b, e, f, 6.5f)) ?? Net.Nearest(f, 34f, out s, e => Fronts(b.Civic, e) && !e.BridgeAt(e.C.Closest(f, out _)) && FacesRoad(b, e, f, 6.5f));
        // Where a street got narrower or was laid anew a little further off, a longer front yard still leads to it, as long as nothing stands in the way.
        b.Edge ??= Net.Nearest(f, 44f, out s, e => Fronts(b.Civic, e) && !e.BridgeAt(e.C.Closest(f, out _)) && FacesRoad(b, e, f, FarFront) && WayOut(b, e, f));
        if (b.Edge == null && Special.Of(b.Look) is { Water: true }) b.Edge = Net.Nearest(f, ShoreReach + 14, out s, e => Fronts(b.Civic, e) && !e.BridgeAt(e.C.Closest(f, out _)));
        if (b.Edge == null && b.Fixed && b.Civic == null) b.Edge = Net.Nearest(f, SiteReach, out s, e => e.T.Zonable && !e.BridgeAt(e.C.Closest(f, out _))); // in the middle of a campus or behind a mall: on foot from the next street
        b.EdgeS = s; if (b.Edge != null) b.EdgeSide = (f - b.Edge.C.At(s)).Dot(b.Edge.C.Right(s)) >= 0 ? 1 : -1;
    }
    /// <summary>How far a building placed by hand may lie from the street it belongs to.</summary>
    public const float SiteReach = 150;
    /// <summary>The longest way from the front of a lot to the pavement of its street.</summary>
    const float FarFront = 16;
    /// <summary>Whether the ground between a lot and the pavement is free of other lots, roads and tracks, and about level.</summary>
    bool WayOut(Building b, RoadEdge e, Vector2 f)
    {
        float s = e.C.Closest(f, out float d); if (MathF.Abs(e.HeightAt(s) - b.Y) > 3) return false; var to = (e.C.At(s) - f) / Math.Max(d, 0.1f); if (to.Dot(b.Front) < 0.8f) return false; var box = new Rect2(f, Vector2.Zero).Expand(e.C.At(s)); var lots = BuildingsIn(box).Where(o => o != b).ToList(); var roads = Net.EdgesIn(box).Concat(Rail.EdgesIn(box)).Where(x => x != e && !x.T.IsSubway).ToList();
        for (float t = 0.8f; t < d - e.T.Half - 0.2f; t += 1) { var p = f + to * t; if (lots.Any(o => Poly.Contains(o.Ground, p)) || roads.Any(x => { x.C.Closest(p, out float w); return w < x.T.Half; })) return false; } return true;
    }
    /// <summary>Where a lot that lies on the curve of its street would end when it stands back from it, and how large a building still fits there. False when it lies well as it is.</summary>
    static bool StandsBack(Building b, RoadEdge e, out Vector2[] q, out BuildingSpec spec)
    {
        q = (Vector2[])b.Ground.Clone(); spec = b.Spec; float back = ZoneGrid.StandBack(q, e), side = 0; var kept = (Vector2[])q.Clone(); if (ZoneGrid.OffCorner(q, e, 10) is { } off) { back += off.Y; side = off.X; } else q = kept;
        if (back < 0.1f && side < 0.1f) return false; var (w0, _, d0, _) = Lots.SizeWish(b.Look, b.Spec.Stage); int w = b.Spec.WidthCells, d = b.Spec.DepthCells;
        spec = spec with { WidthCells = (byte)Math.Max(Math.Min(w0, w), w - (int)MathF.Round(side / W.Cell)), DepthCells = (byte)Math.Max(Math.Min(d0, d), d - (int)MathF.Round(back / W.Cell)) }; return true;
    }
    /// <summary>Whether a lot lies under the pavement or the sidewalk of a bend. half: from the middle of the street to where lots begin.</summary>
    static bool OverBend(Vector2[] lot, Curve2 c, float half) { for (float s = 0; s <= c.Length; s += 1.5f) if (Poly.Contains(lot, c.Offset(s, half)) || Poly.Contains(lot, c.Offset(s, -half)) || Poly.Contains(lot, c.At(s))) return true; return false; }
    /// <summary>A service or a building placed by hand keeps its size, so where a bend cuts into its lot it moves: along its street first, and a few meters back if that does not do. It stays where it is when nothing is free there.</summary>
    bool SlidesOff(Building b, RoadNode n, out Vector2[] q)
    {
        q = null; var g = b.Ground; if (b.Civic?.Stop != null || g.Length != 4) return false; var c = RoadMesher.BendArc(n, out var leg, out _); float half = leg.E.T.Half - 0.4f; if (!OverBend(g, c, half)) return false; Vector2 along = (g[1] - g[0]).Normalized(), back = (g[3] - g[0]).Normalized();
        for (float d = 0.5f; d <= 16; d += 0.5f) for (int k = 0; k < 5; k++)
        {
            var by = k switch { 0 => along * d, 1 => -along * d, 2 when d <= 4 => back * d, 3 => along * d + back * Math.Min(3, d), 4 => -along * d + back * Math.Min(3, d), _ => Vector2.Zero }; if (by == Vector2.Zero) continue; var to = g.Select(p => p + by).ToArray(); if (OverBend(to, c, half)) continue; var box = Poly.Bounds(to); if (!W.Inside(box.Position.X, box.Position.Y, 4) || !W.Inside(box.End.X, box.End.Y, 4)) continue;
            if (BuildingsIn(box).Any(o => o != b && Poly.Penetration(o.Ground, to) > 0.1f) || Rail.EdgesIn(box).Any(e => !e.T.IsSubway && Lies(to, e, e.T.Half - 1)) || Net.EdgesIn(box).Any(e => Lies(to, e, e.T.Half - 0.4f)) || Net.EdgesIn(box).SelectMany(e => new[] { e.A, e.B }).Distinct().Any(o => o != n && o.Shape == JunctionShape.Bend && o.Legs.Length == 2 && OverBend(to, RoadMesher.BendArc(o, out var l2, out _), l2.E.T.Half - 0.4f))) continue; q = to; return true;
        }
        return Pinched(b, c, half, out q); static bool Lies(Vector2[] lot, RoadEdge e, float half) { for (float s = Math.Min(e.CutA, e.Length); s <= e.Length - e.CutB; s += 3) if (Poly.Contains(lot, e.C.Offset(s, half)) || Poly.Contains(lot, e.C.Offset(s, -half)) || Poly.Contains(lot, e.C.At(s))) return true; return false; }
    }
    /// <summary>Hemmed in by neighbors it gives up the strip on the side of the bend, up to a sixth of its width or depth: the yard gets narrower, the drawing follows.</summary>
    static bool Pinched(Building b, Curve2 c, float half, out Vector2[] q)
    {
        q = null; var g = b.Ground; if (b.Civic?.Stop != null || g.Length != 4 || !OverBend(g, c, half)) return false; float wide = g[0].DistanceTo(g[1]), deep = g[0].DistanceTo(g[3]); float least = 1e9f; bool left = g[0].DistanceSquaredTo(c.At(c.Length / 2)) + g[3].DistanceSquaredTo(c.At(c.Length / 2)) < g[1].DistanceSquaredTo(c.At(c.Length / 2)) + g[2].DistanceSquaredTo(c.At(c.Length / 2)), front = g[0].DistanceSquaredTo(c.At(c.Length / 2)) + g[1].DistanceSquaredTo(c.At(c.Length / 2)) < g[2].DistanceSquaredTo(c.At(c.Length / 2)) + g[3].DistanceSquaredTo(c.At(c.Length / 2));
        for (float x = 0; x <= 0.17f; x += 0.01f) for (float z = 0; z <= 0.17f; z += 0.01f)
        {
            float cost = x * wide * deep + z * deep * wide; if (cost >= least) continue; var t = (Vector2[])g.Clone(); if (left) { t[0] = t[0].Lerp(t[1], x); t[3] = t[3].Lerp(t[2], x); } else { t[1] = t[1].Lerp(t[0], x); t[2] = t[2].Lerp(t[3], x); }
            if (front) (t[0], t[1]) = (t[0].Lerp(t[3], z), t[1].Lerp(t[2], z)); else (t[3], t[2]) = (t[3].Lerp(t[0], z), t[2].Lerp(t[1], z)); if (!OverBend(t, c, half)) { q = t; least = cost; }
        }
        return q != null;
    }
    /// <summary>Every lot in the city that a bend cuts into. For a demo city that gets a new version.</summary>
    public int ClearCorners() { int was = CornerLots().Count; FreeCorners(Net.Nodes.Values.ToList(), null); return was - CornerLots().Count; }
    public List<(Building b, RoadNode n)> CornerLots() => Net.Nodes.Values.Where(n => n.Shape == JunctionShape.Bend && n.Legs.Length == 2).SelectMany(n => { var c = RoadMesher.BendArc(n, out var leg, out _); return BuildingsIn(new Rect2(n.P, Vector2.Zero).Grow(40)).Where(b => OverBend(b.Ground, c, leg.E.T.Half - 0.4f)).Select(b => (b, n)); }).ToList();
    /// <summary>Where a junction has become a plain corner, its two streets now meet in a curve. The lots inside it stand back, as they would have if they had been built there today.</summary>
    void FreeCorners(IEnumerable<RoadNode> at, UndoStep u)
    {
        foreach (var n in at.Distinct().ToList())
        {
            if (n.Shape != JunctionShape.Bend || !Net.Nodes.ContainsKey(n.Id)) continue; UnderCurve(n, u); foreach (var b in BuildingsIn(new Rect2(n.P, Vector2.Zero).Grow(40)).ToList())
            {
                Vector2[] q; var spec = b.Spec; if (b.Civic != null || b.Fixed) { if (BlazeAt(b) != null || !SlidesOff(b, n, out q)) continue; } else { if (BlazeAt(b) != null) continue; if (b.Edge is not { } e || e.A != n && e.B != n || !StandsBack(b, e, out q, out spec)) { var arc = RoadMesher.BendArc(n, out var into, out _); if (!Pinched(b, arc, into.E.T.Half - 0.4f, out q)) continue; spec = b.Spec; } }
                var m = b; if (u != null) { m = Copy(b); m.State = b.State; m.Progress = b.Progress; m.Y = b.Y; m.Unhappy = b.Unhappy; m.Burnt = b.Burnt; } Unregister(b); if (u != null && !u.Added.Remove(b)) u.Removed.Add(b); m.Spec = spec; m.SetGround(q); LevelLot(m, u); Attach(m); Register(m); u?.Added.Add(m);
            }
        }
    }
    /// <summary>
    /// A street that got narrower leaves a strip of ground in front of its lots. Their fronts move up to the pavement again, unless something else stands there.
    /// With a step to undo a copy takes the place of the building, so that taking it back brings the old lot back.
    /// </summary>
    bool MoveUp(Building b, UndoStep u)
    {
        if (b.Civic != null || b.Fixed || b.Edge is not { } e || !e.T.Zonable || BlazeAt(b) != null) return false; var q = (Vector2[])b.Ground.Clone(); float most = 0;
        for (int i = 0; i < 2; i++)
        {
            var to = (q[i] - q[3 - i]).Normalized(); for (int turn = 0; turn < 4; turn++) { float s = e.C.Closest(q[i], out float d), left = d - e.T.Half - 0.02f; if (left < 0.05f || d < 1) break; var near = (e.C.At(s) - q[i]) / d; float go = to.Dot(near); if (go < 0.6f) { to = near; go = 1; } left /= go; if (left > FarFront + 4) return false; q[i] += to * left; most = Math.Max(most, left); }
        }
        if (most < 1) return false; ZoneGrid.StandBack(q, e); float was = Poly.Area(b.Ground), area = Poly.Area(q); if (area < was + 6 || BuildingsIn(Poly.Bounds(q)).Any(o => o != b && Poly.Penetration(o.Ground, q) > 0.4f) || RoadThrough(q)) return false;
        float wide = Math.Max(4, (b.Ground[0].DistanceTo(b.Ground[1]) + b.Ground[2].DistanceTo(b.Ground[3])) / 2); var (_, _, _, d1) = Lots.SizeWish(b.Look, b.Spec.Stage); int deep = Math.Max(b.Spec.DepthCells, Math.Min(b.Spec.DepthCells + (int)MathF.Round((area - was) / wide / W.Cell), Math.Min(Strip.Rows, d1 + 1)));
        var n = b; if (u != null) { n = Copy(b); n.State = b.State; n.Progress = b.Progress; n.Y = b.Y; n.Unhappy = b.Unhappy; n.Burnt = b.Burnt; } Unregister(b); if (u != null && !u.Added.Remove(b)) u.Removed.Add(b); n.Spec = n.Spec with { DepthCells = (byte)deep }; n.SetGround(q); n.Homes = Math.Max(n.Homes, Lots.HomesOf(n.Look, n.Spec.Stage, area, n.Wealth)); n.Capacity = Math.Max(n.Capacity, Lots.CapacityOf(n.Look, n.Dev, n.Spec.Stage, area));
        LevelLot(n, u); Attach(n); Register(n); u?.Added.Add(n); return true;
    }
    /// <summary>Lots face streets; parks may also sit on a foot path.</summary>
    static bool Fronts(CivicDef d, RoadEdge e) => e.T.Zonable || (d?.Group == "Parks" && e.T.IsPath);
    static bool FacesRoad(Building b, RoadEdge e, Vector2 f, float far)
    {
        float s = e.C.Closest(f, out float d);
        return d < e.T.Half + far && (d < 0.5f || (e.C.At(s) - f).Normalized().Dot(b.Front) > 0.55f); // on a bend the lot stands a little back
    }

    // ------------------------------------------------------------ roads

    static string InWay(Building b) { string n = b.Civic.Name; return $"The {char.ToLower(n[0])}{n[1..]} is in the way. Move it or demolish it first"; }

    (bool blocked, int lost) TestRoad(RoadPlan p)
    {
        int lost = 0; bool blocked = false;
        foreach (var b in HitBy(p)) if (b.Civic != null) { blocked = true; p.Error ??= InWay(b); } else { lost++; p.Cost += (float)BuyOut(b); }
        return (blocked, lost);
    }

    HashSet<Building> HitBy(RoadPlan p)
    {
        var hit = new HashSet<Building>(); if (p.Type.IsSubway) return hit; float half = p.Type.Half - 0.35f, acc = 0;
        foreach (var (e, tip) in p.Square) hit.UnionWith(HitBy(RoadPlan.Legs(e, tip)));
        foreach (var c in p.Pieces)
        {
            foreach (var b in BuildingsIn(c.Bounds(p.Type.Half)))
            {
                if (hit.Contains(b)) continue;
                for (float s = 0; s <= c.Length; s += 4)
                {
                    if (p.BridgeAt(acc + s) && p.HeightAt(acc + s) - 1.5f > b.Y + TallOf(b)) continue; if (b.Civic?.Stop != null && (acc + s < 3 || acc + s > p.Length - 3)) continue; // tracks start at a station's own track
                    if (Poly.Contains(b.Ground, c.Offset(s, half)) || Poly.Contains(b.Ground, c.Offset(s, -half)) || Poly.Contains(b.Ground, c.At(s))) { hit.Add(b); break; }
                }
                if (!hit.Contains(b) && b.Civic?.Stop == null)
                    foreach (var g in b.Ground) { float gs = acc + c.Closest(g, out float d); if (d < half && !(p.BridgeAt(gs) && p.HeightAt(gs) - 1.5f > b.Y + TallOf(b))) { hit.Add(b); break; } }
            }
            acc += c.Length;
        }
        return hit;
    }

    /// <summary>How high a building reaches above its lot, with room to grow a little.</summary>
    static float TallOf(Building b) => BuildingFactory.HeightFor(b.Look, Math.Min(8, b.Spec.Stage + (b.Civic != null ? 0 : 1))) * 1.1f + 2;
    /// <summary>Whether a building sticks up into a raised road or track.</summary>
    public bool Pierces(Building b)
    {
        float top = b.Y + TallOf(b); foreach (var net in new[] { Net, Rail }) foreach (var e in net.EdgesIn(b.Box))
        {
            if (e.T.IsSubway || !e.AnyBridge) continue; float half = e.Side - 0.35f; for (float s = 0; s <= e.Length; s += 4) { if (!e.BridgeAt(s) || e.HeightAt(s) < b.Y + 3 || e.HeightAt(s) - 1.5f > top) continue; if (Poly.Contains(b.Ground, e.C.Offset(s, half)) || Poly.Contains(b.Ground, e.C.Offset(s, -half)) || Poly.Contains(b.Ground, e.C.At(s))) return true; }
            foreach (var g in b.Ground) { float s = e.C.Closest(g, out float d); if (d < half && e.BridgeAt(s) && e.HeightAt(s) > b.Y + 3 && e.HeightAt(s) - 1.5f < top) return true; }
        }
        return false;
    }

    public List<RoadEdge> BuildRoad(RoadPlan plan)
    {
        if (!plan.Ok || Purse < plan.Cost) return null;
        var u = Begin("road", PlanBounds(plan));
        Spend(u, plan.Cost);
        foreach (var b in HitBy(plan)) { u.Removed.Add(b); Unregister(b); }
        var made = Planner.Build(plan);
        if (made.Count == 0) { return made; }
        AfterRoads(made, u);
        return made;
    }

    static Rect2 PlanBounds(RoadPlan p) { var r = p.Pieces[0].Bounds(120); foreach (var c in p.Pieces) r = r.Merge(c.Bounds(120)); foreach (var t in p.Trims) r = r.Merge(t.e.C.Bounds(120)); foreach (var q in p.Square) r = r.Merge(q.e.C.Bounds(140)); return r; }

    /// <summary>The road the player points at. Where one runs above another, the height of the pointer decides.</summary>
    public RoadEdge RoadAt(Vector2 p, float reach, float? aim, out float s, Func<RoadEdge, bool> ok = null) => Pointed(Net, p, reach, aim, out s, ok);
    public static RoadEdge Pointed(RoadNetwork net, Vector2 p, float reach, float? aim, out float s, Func<RoadEdge, bool> ok = null)
    {
        RoadEdge best = null; float bd = reach; s = 0; foreach (var e in net.EdgesIn(new Rect2(p, Vector2.Zero).Grow(reach))) { if (e.T.IsSubway || ok != null && !ok(e)) continue; float t = e.C.Closest(p, out float d); if (d > reach) continue; if (aim is { } y) d += Math.Max(0, MathF.Abs(e.HeightAt(t) - y) - 1.5f) * 2; if (d < bd) { bd = d; best = e; s = t; } } return best;
    }
    /// <summary>Where a line of sight meets the deck of a raised road, before it reaches the ground.</summary>
    public static bool RayDeck(RoadNetwork net, Vector3 o, Vector3 d, float far, out Vector3 hit)
    {
        hit = default; float best = far; var end = o + d * Math.Min(far, 6000); var box = new Rect2(new Vector2(o.X, o.Z), Vector2.Zero).Expand(new Vector2(end.X, end.Z)); if (MathF.Abs(d.Y) < 1e-3f) return false;
        foreach (var e in net.EdgesIn(box))
        {
            if (!e.AnyBridge) continue; float y = e.HeightAt(e.Length / 2), t = 0, s = 0, off = 1e9f; for (int k = 0; k < 5; k++) { t = (y - o.Y) / d.Y; if (t <= 0) break; var q = o + d * t; s = e.C.Closest(new Vector2(q.X, q.Z), out off); y = e.HeightAt(s); }
            if (t > 0 && t < best && off < e.T.Half + 1.2f && (e.T.IsRail || e.BridgeAt(s))) { best = t; hit = o + d * t; }
        }
        return best < far;
    }
    /// <summary>The subway tunnel in a line of sight, as if the ground were glass. Only asked while the tunnels are shown, or when nothing on the surface is under the pointer.</summary>
    public RoadEdge RayTunnel(Vector3 o, Vector3 d, out float s, out Vector3 hit)
    {
        s = 0; hit = default; RoadEdge best = null; if (d.Y > -1e-3f) return null; float near = 1e9f; var end = o + d * Math.Min((-120 - o.Y) / d.Y, 9000); foreach (var e in Rail.EdgesIn(new Rect2(new Vector2(o.X, o.Z), Vector2.Zero).Expand(new Vector2(end.X, end.Z)).Grow(6)))
        {
            if (!e.T.IsSubway) continue; float y = e.HeightAt(e.Length / 2) + 1, t = 0, q = 0, off = 1e9f; for (int k = 0; k < 6; k++) { t = (y - o.Y) / d.Y; var p = o + d * t; q = e.C.Closest(new Vector2(p.X, p.Z), out off); y = e.HeightAt(q) + 1; }
            if (t > 0 && off < e.T.Half + 1.5f && t < near) { near = t; best = e; s = q; hit = o + d * t; }
        }
        return best;
    }

    /// <summary>Shapes the ground to a whole network that was put in at once, place by place.</summary>
    /// <summary>A building on this plot today, for a city that is drawn from a map instead of grown. floors: about how tall, 0 for whatever suits the place.</summary>
    internal bool BuiltAtOnce(ZoneCell at, Dev dev, float floors) { var z = at.Zone; Demand[(int)dev] = 1e6f; var (s0, s1) = Lots.Stages(z); if (z == Zone.ResHigh || HighRise(z)) { float f = floors > 0 ? floors : FloorsAt(at.C) ?? 5; if (GrowTall(at, dev, z, f, Math.Max(2, f * 0.45f), 0.6f)) return true; Demand[(int)dev] = 1e6f; return GrowAt(at, dev, z, s0, 0.6f); } int s = floors >= 4 ? s1 : _rng.Next(s0, Math.Min(s1, s0 + 2) + 1); return GrowAt(at, dev, z, s, 0.6f); }
    internal void LaidAtOnce(IEnumerable<RoadEdge> made) { foreach (var g in made.GroupBy(e => ((int)(e.C.At(e.Length / 2).X / 384), (int)(e.C.At(e.Length / 2).Y / 384))).OrderBy(g => g.Key).ToList()) AfterRoads(g.ToList(), null); }

    void AfterRoads(IEnumerable<RoadEdge> made, UndoStep u)
    {
        var alive = new HashSet<RoadEdge>();
        foreach (var e in made) { if (Net.Edges.ContainsKey(e.Id)) alive.Add(e); foreach (var n in new[] { e.A, e.B }) foreach (var x in n.Edges) alive.Add(x); }
        // Merged edges replaced some of the new ones, so pick up whatever now lies there.
        foreach (var e in made) if (!Net.Edges.ContainsKey(e.Id)) { var near = Net.Nearest(e.C.At(e.Length / 2), 1.5f, out _); if (near != null) alive.Add(near); }
        Rect2I rect; using (Lapse("edit ground")) rect = RoadPlanner.Conform(Hf, Net, alive, u?.Heights, Rail); using (Lapse("edit lots level")) HoldLots(rect, u);
        foreach (var e in alive)
        {
            var gone = Trees.RemoveWhere(e.C.Bounds(e.T.Half + 3), t => { if (IsStreetTree(t)) return false; float s = e.C.Closest(new Vector2(t.X, t.Z), out float d); return d < e.Side + (e.T.Fast ? 4 : 1.5f); });
            u?.Trees.AddRange(gone);
        }
        if (rect.Size.X > 0) { using (Lapse("edit ground told")) Hf.NotifyChanged(rect); using (Lapse("edit soften")) Soften(rect.Grow(10), u); } using (Lapse("edit corners")) FreeCorners(alive.SelectMany(e => new[] { e.A, e.B }), u);
    }

    public bool UpgradeRoad(RoadEdge e, RoadType t, bool flip, out string why)
    {
        why = WhyNoUpgrade(e, t, flip, out double cost, out _); if (why != null) return false; // LaneRange.cs
        if (Purse < cost) { why = "Not enough money"; return false; }
        var u = Begin("upgrade", e.C.Bounds(120)); Spend(u, cost);
        var pl = new RoadPlan { Type = t, Length = e.Length, Y = e.Y, Bridge = e.Bridge }; pl.Pieces.Add(e.C);
        if (t.Half > e.T.Half + 0.1f) foreach (var b in HitBy(pl)) { u.Removed.Add(b); Unregister(b); }
        var c = e.C; Net.ChangeType(e, t, flip); Net.Commit();
        var now = Net.Nearest(c.At(c.Length / 2), 1.5f, out _); if (now == null) return true; var made = new List<RoadEdge> { now };
        // The outer lane lies elsewhere now, and the ramps that meet it come along.
        var ends = new[] { now.A, now.B }; if (t.Merges) foreach (var n in ends) Spread(n, made); if (t.TakesMergeLane) foreach (var n in ends) if (Net.Nodes.ContainsKey(n.Id)) RefitAt(n, made); made.RemoveAll(x => !Net.Edges.ContainsKey(x.Id)); AfterRoads(made, u); if (t.Half < e.T.Half - 0.1f) foreach (var b in BuildingsIn(now.C.Bounds(e.T.Half + FarFront)).ToList()) if (b.Edge == now) MoveUp(b, u); return true;
    }
    /// <summary>A side road that a wider road here would leave without any room between its two junctions. Those that have none already don't count: it can't get worse.</summary>
    static RoadEdge Squeezed(RoadEdge e, RoadType t)
    {
        if (e.T.Fast || t.Fast || e.T.IsRail || t.IsRail) return null; foreach (var n in new[] { e.A, e.B }) foreach (var x in n.Edges)
        {
            if (x == e || x.T.Fast || x.T.IsPath || x.T.IsRail) continue; var far = x.A == n ? x.B : x.A; float there = RoadNetwork.Takes(far, x); if (there <= 0 || far == n) continue; float cos = (e.A == n ? e.C.Dir(0) : e.C.Dir(e.Length)).Dot(x.A == n ? x.C.Dir(0) : x.C.Dir(x.Length)); if (MathF.Abs(cos) > 0.94f) continue;
            if (RoadNetwork.Takes(n, x) + there + RoadNetwork.Apart <= x.Length && RoadNetwork.Takes(x.T, t, cos) + there + RoadNetwork.Apart > x.Length) return x;
        }
        return null;
    }
    public static float UpgradeCost(RoadEdge e, RoadType t) => e.T == t ? 0 : e.T.Shape == t.Shape || e.T.Wider == t.Kind || t.Wider == e.T.Kind ? 260 * e.Length * RoadType.Of(RoadKind.Road).CostPerM / 7200 : /* only paint and signs */ Math.Max(0.35f * t.CostPerM, t.CostPerM - e.T.CostPerM * 0.6f) * e.Length;

    // ------------------------------------------------------------ roundabouts

    public static float RingCost(float r) => MathF.Tau * r * RoadType.Of(RoadKind.OneWay).CostPerM + 60 * RoadType.Of(RoadKind.OneWay).CostPerM;

    /// <summary>One road that meets the ring: where it is cut, and which part stays.</summary>
    struct RingArm { public RoadEdge E; public float S; public bool KeepStart; public Vector2 P; public float Out; }
    const float RingEase = 45;

    /// <summary>
    /// Works out how a ring fits here. Whatever crosses it is cut and joined to it, and whatever lies inside goes: a junction, a
    /// whole knot of junctions, or the middle of a road. Returns why it can't be done, or null.
    /// </summary>
    string RingFit(Vector2 p, float r, out float y, out List<RingArm> arms, out List<RoadEdge> inside)
    {
        arms = new(); inside = new(); var n = Net.NearestNode(p, 3f, x => x.Legs.Length > 0); var under = n == null ? Net.Nearest(p, 6, out _) : null; y = n?.Y ?? (under != null ? under.HeightAt(under.C.Closest(p, out _)) : 0); float reach = r + 8;
        if (n == null && under == null) { for (int i = 0; i < 16; i++) { var q = p + Curve2.Unit(i * MathF.Tau / 16) * r; y += Hf.Sample(q.X, q.Y) / 16; } y = Math.Max(y, 1.1f); }
        if (!W.Inside(p.X - reach, p.Y - reach, 8) || !W.Inside(p.X + reach, p.Y + reach, 8)) return "Outside the map";
        float lo = 1e9f, hi = -1e9f; for (int i = 0; i < 16; i++) { var q = p + Curve2.Unit(i * MathF.Tau / 16) * r; float h = Hf.Sample(q.X, q.Y); lo = Math.Min(lo, h); hi = Math.Max(hi, h); } if (lo < 0.3f) return "In the water"; if (hi - lo > 9 || MathF.Abs(y - (hi + lo) / 2) > 7) return "Too steep here";
        foreach (var e in Net.EdgesIn(new Rect2(p, Vector2.Zero).Grow(reach + 14)))
        {
            float near = e.C.Closest(p, out float d); if (d > reach + e.T.Half - 0.5f) continue; if (MathF.Abs(e.HeightAt(near) - y) > RoadPlanner.ClearHeight + 1) { if (e.BridgeAt(near) || e.HeightAt(near) > y) continue; return "Too steep here"; }
            // Where the road passes the middle of the ring.
            bool In(float s) => e.C.At(s).DistanceTo(p) < r; var cuts = new List<float>(); bool was = In(0); for (float s = 0; s < e.Length;) { float to = Math.Min(e.Length, s + 1); bool now = In(to); if (now != was) { float l = s, h = to; for (int i = 0; i < 14; i++) { float m = (l + h) / 2; if (In(m) == was) l = m; else h = m; } cuts.Add((l + h) / 2); was = now; } s = to; }
            if (cuts.Count == 0) { if (In(e.Length / 2)) { if (e.T.Fast) return "Highways can't join a roundabout"; inside.Add(e); continue; } if (d > r + e.T.Half + 1) continue; return "Another road runs too close"; } if (e.T.Fast) return "Highways can't join a roundabout"; if (cuts.Count > 2 || cuts.Count == 2 && In(0)) return "The road bends too much here";
            for (int k = 0; k < cuts.Count; k++) { float s = cuts[k]; bool keepStart = cuts.Count == 2 ? k == 0 : !In(0); var at = e.C.At(s); var arm = new RingArm { E = e, S = s, KeepStart = keepStart, P = at, Out = keepStart ? s : e.Length - s }; if (arm.Out < 13) return "The next junction is too close"; if (MathF.Abs(e.C.Dir(s).Dot((at - p).Normalized())) < 0.5f) return "The road only brushes past here"; if (MathF.Abs(e.HeightAt(s) - y) > Math.Min(4.5f, arm.Out * 0.06f + 1)) return "Too steep here"; arms.Add(arm); }
        }
        var angles = arms.Select(x => MathF.Atan2(x.P.Y - p.Y, x.P.X - p.X)).OrderBy(x => x).ToList(); for (int i = 0; i < angles.Count && angles.Count > 1; i++) if (Mathf.PosMod(angles[(i + 1) % angles.Count] - angles[i], MathF.Tau) * r < 19) return "These roads need a bigger roundabout";
        return null;
    }

    /// <summary>Why a roundabout can't go here, or null when it can.</summary>
    public string TestRoundabout(Vector2 p, float r, out int lost)
    {
        lost = 0; string bad = RingFit(p, r, out _, out _, out _); if (bad != null) return bad; float reach = r + 8; foreach (var b in BuildingsIn(new Rect2(p, Vector2.Zero).Grow(reach))) if (DistOut(b.Ground, p) < reach - 0.4f) { if (b.Civic != null) return InWay(b); lost++; }
        return Purse < RingCost(r) ? "Not enough money" : null;
    }

    /// <summary>The size closest to the wanted one that fits, or the wanted one and why it doesn't.</summary>
    public float FitRoundabout(Vector2 p, float want, out string bad)
    {
        bad = TestRoundabout(p, want, out _); if (bad is null or "Not enough money" or "In the water" or "Outside the map") return want; for (float d = 2; d <= 40; d += 2) foreach (float r in new[] { want - d, want + d }) if (r is >= 16 and <= 60 && TestRoundabout(p, r, out _) == null) { bad = null; return r; } return want;
    }

    public bool BuildRoundabout(Vector2 p, float r)
    {
        var mid = Net.NearestNode(p, 3f, x => x.Legs.Length > 0); if (mid != null) p = mid.P; if (TestRoundabout(p, r, out _) != null || RingFit(p, r, out float y, out var arms, out var inside) != null) return false; var box = new Rect2(p, Vector2.Zero).Grow(r + 8);
        var u = Begin("roundabout", box.Grow(110)); Spend(u, RingCost(r)); u.Island = (p, r - 8); bool rails = arms.Any(x => x.E.Has(RoadOpt.Tram));
        foreach (var b in BuildingsIn(box).ToList()) if (DistOut(b.Ground, p) < r + 7.6f) { u.Removed.Add(b); Unregister(b); }
        u.Trees.AddRange(Trees.RemoveWhere(box, t => new Vector2(t.X, t.Z).DistanceTo(p) < r + 9));
        var ring = new List<(float a, RoadNode n)>(); var touched = new List<RoadEdge>(); foreach (var e in inside) Net.Remove(e, false);
        foreach (var road in arms.GroupBy(x => x.E).ToList())
        {
            // Cut from the far end first, so that the first part still lies where it did.
            var e = road.Key; var cuts = road.OrderByDescending(x => x.S).ToList(); var nodes = new List<RoadNode>(); foreach (var c in cuts) { var m = Net.Split(e, c.S); nodes.Add(m); ring.Add((MathF.Atan2(m.P.Y - p.Y, m.P.X - p.X), m)); e = m.Edges.FirstOrDefault(x => x.B == m && x.A == e.A) ?? m.Edges.FirstOrDefault(x => x.B == m) ?? e; /* a cut right at the end of a road gives the junction that is there already */ }
            foreach (var m in nodes) foreach (var x in m.Edges.ToArray()) if (x.C.At(x.Length / 2).DistanceTo(p) < r - 0.1f) Net.Remove(x, false);
            // The road eases to the height of the ring over its last stretch.
            foreach (var m in nodes) { float off = y - m.Y; m.Y = y; foreach (var x in m.Edges) { x.Keep(); bool a = x.A == m; float len = Math.Min(RingEase, x.Length * 0.8f); for (int i = 0; i < x.Y.Length; i++) { float s = x.Length * i / (x.Y.Length - 1), from = a ? s : x.Length - s; if (from < len) { float k = 1 - from / len; x.Y[i] += off * k * k * (3 - 2 * k); } } touched.Add(x); } }
        }
        if (ring.Count == 0) ring.Add((0, Net.AddNode(p + new Vector2(r, 0), y)));
        ring.Sort((a, b) => a.a.CompareTo(b.a));
        for (int i = ring.Count - 1; i >= 0; i--)
        {
            // Extra points keep every arc of the ring at a quarter turn or less.
            float a = ring[i].a, gap = ring.Count == 1 ? MathF.Tau : Mathf.PosMod(ring[(i + 1) % ring.Count].a - a, MathF.Tau); int parts = (int)MathF.Ceiling(gap / 1.6f);
            for (int k = parts - 1; k >= 1; k--) { float q = a + gap * k / parts; ring.Insert(i + 1, (q, Net.AddNode(p + Curve2.Unit(q) * r, y))); }
        }
        string name = (touched.Count > 0 ? touched[0].Name.Split(" ")[0] : "Orchard") + " Circle"; var one = RoadType.Of(RoadKind.OneWay);
        for (int i = 0; i < ring.Count; i++)
        {
            // Traffic keeps right, so it runs anticlockwise: from the next point back to this one.
            var (a0, to) = ring[i]; var (a1, from) = ring[(i + 1) % ring.Count]; float gap = Mathf.PosMod(a1 - a0, MathF.Tau); if (gap < 0.01f) gap = MathF.Tau;
            var c = Curve2.Arc(p, r, a0 + gap, -gap); int cnt = RoadNetwork.ProfileCount(c.Length); var ys = new float[cnt]; Array.Fill(ys, y); touched.Add(Net.AddEdge(from, to, one, c, ys, new bool[cnt], name, 0, rails ? RoadOpt.Tram : 0));
        }
        Net.Commit(); AfterRoads(touched, u);
        var rng = new Random((int)(p.X * 7 + p.Y)); float isle = r - 9.5f;
        Trees.Add(new TreeInst { X = p.X, Z = p.Y, Kind = (byte)rng.Next(2), Height = 9 + rng.Next(4), Rot = (float)rng.NextDouble() * 6.28f });
        for (int i = 0; i < (int)(isle * 0.8f); i++) { var q = p + Curve2.Unit(i * MathF.Tau / (int)(isle * 0.8f) + 0.3f) * isle * 0.62f; Trees.Add(new TreeInst { X = q.X, Z = q.Y, Kind = 4, Height = 1.1f + 0.6f * (float)rng.NextDouble(), Rot = i }); }
        return true;
    }

    // ------------------------------------------------------------ zones

    public static readonly int[] ZoneCost = { 0, 300, 500, 900, 350, 600, 1100, 150, 450, 800, 0, 2200, 2600, 400, 900 };

    /// <summary>Zones or dezones cells. Buildings that no longer fit their zone are left until bulldozed or outgrown. only: the one building type that may come here (Look + 1); asking for another type on land that has the zone already costs nothing.</summary>
    public int PaintZone(IEnumerable<ZoneCell> cells, Zone z, byte only = 0)
    {
        if (only != 0 && !Lots.CanAsk(z, (Look)(only - 1))) only = 0; var list = cells.Where(c => (c.Zone != z || c.Only != only) && (c.B == null || c.B.Civic == null)).ToList();
        if (HighRise(z) && list.Count > 0 && list.RemoveAll(c => !TownAllowed(c.C)) > 0 && list.Count == 0) return -2;
        if (list.Count == 0) return 0;
        float cost = z == Zone.None ? 0 : list.Count(c => c.Zone != z) * ZoneCost[(int)z];
        if (Purse < cost) return -1;
        var r = new Rect2(list[0].C, Vector2.Zero); foreach (var c in list) r = r.Expand(c.C);
        var u = Begin("zone", r.Grow(20), false); Spend(u, cost);
        foreach (var c in list) { u.Zoned.Add((c.C, c.Zone, c.Only)); (c.Zone, c.Only) = (z, only); }
        Zones.Touch(r.Grow(12));
        return list.Count;
    }

    // ------------------------------------------------------------ placed buildings

    public sealed class Placement { public Vector2[] Quad; public float Y; public string Error; public int Lost; public double Cost, Buy; public RoadEdge Edge; public CivicDef Def; /// <summary>The building that is being moved here, if it already stands somewhere.</summary>
        public Building From; }

    /// <summary>Taking a building down and putting it up again costs a fifth of a new one.</summary>
    public const double MoveShare = 0.2;
    public static bool CanMove(Building b) => b != null && b.State != BuildState.Abandoned && (b.Civic != null || b.Fixed);
    public Placement PlanMove(Building b, Vector2 at) => PlanCivic(b.Civic, at, b);
    /// <summary>The same building on another lot: it keeps its name, its people and, for a station, a track of its own.</summary>
    public Building Move(Placement pl)
    {
        if (pl.Error != null || pl.From is not { } b || !Buildings.ContainsKey(b.Id)) return null; var u = Begin("move", Poly.Bounds(pl.Quad, 60).Merge(b.Box.Grow(60))); Spend(u, pl.Cost); u.Removed.Add(b); Unregister(b); if (b.Civic.Stop is { } kind) { if (kind == RoadKind.Subway) { if (OwnPlatform(b) is { } own) Rail.Remove(own); } else foreach (var p in TrackPoints(b)) { var t = Rail.Nearest(p, 4, out _, x => x.T.Kind == kind); if (t != null && t.A.Edges.Count == 1 && t.B.Edges.Count == 1) Rail.Remove(t); } Rail.Commit(); }
        foreach (var o in BuildingsIn(Poly.Bounds(pl.Quad)).ToList()) if (Poly.Penetration(o.Ground, pl.Quad) > 0.4f) { u.Removed.Add(o); Unregister(o); } var nb = Copy(b); nb.State = Free ? BuildState.Active : BuildState.Construction; nb.Progress = Free ? 1 : 0.35f; nb.Y = pl.Y; nb.SetGround(pl.Quad); LevelLot(nb, u); Attach(nb); Register(nb); u.Added.Add(nb); if (b.Civic.Stop is { } track) LayStationTrack(nb, track); ServicesDirty = true; Moved?.Invoke(b, nb); return nb;
    }
    /// <summary>Dev mode: moves anything that was put down by hand to any spot, turned any way.</summary>
    public Building MoveFree(Building b, Vector2 at, float angle)
    {
        if (!Buildings.ContainsKey(b.Id)) return null; var q = FreeQuad(at, angle, b.Spec.WidthCells, b.Spec.DepthCells); double cost = Free ? 0 : Worth(b) * 0.6 * MoveShare; if (Purse < cost) return null; var u = Begin("move", Poly.Bounds(q, 60).Merge(b.Box.Grow(60))); Spend(u, cost); u.Removed.Add(b); Unregister(b); var nb = Copy(b); nb.State = b.State; nb.Progress = b.Progress; nb.Y = Terraces.Of(b.Look) != null ? FrontHeight(q) : FreeHeight(q); nb.SetGround(q); var e = Net.Nearest(nb.FrontMid, 14, out float s, x => x.T.Zonable); if (e != null) nb.Y = e.HeightAt(s) + 0.08f; LevelLot(nb, u); Attach(nb); Register(nb); u.Added.Add(nb); ServicesDirty = true; Moved?.Invoke(b, nb); return nb;
    }
    public event Action<Building, Building> Moved;
    static Building Copy(Building b) { var n = new Building { Spec = b.Spec, Zone = b.Zone, Dev = b.Dev, Civic = b.Civic, Capacity = b.Capacity, Occupancy = b.Occupancy, Homes = b.Homes, Name = b.Name, Fixed = b.Fixed, Gift = b.Gift, Base = b.Base, Level = b.Level, Stage0 = b.Stage0, Growth = b.Growth, Desirability = b.Desirability, Education = b.Education, Commute = b.Commute, Age = b.Age, Users = b.Users, Places = b.Places }; b.Schooled.CopyTo(n.Schooled, 0); b.Taught.CopyTo(n.Taught, 0); return n; }

    public Placement PlanCivic(CivicDef def, Vector2 at, Building from = null)
    {
        var (w, d) = CivicSize(def.Look); float W2 = w * W.Cell, D = d * W.Cell;
        var pl = new Placement { Def = def, From = from };
        var e = Net.Nearest(at, D + 40, out float s, x => Fronts(def, x));
        if (e == null)
        {
            pl.Quad = new[] { at + new Vector2(-W2 / 2, D / 2), at + new Vector2(W2 / 2, D / 2), at + new Vector2(W2 / 2, -D / 2), at + new Vector2(-W2 / 2, -D / 2) };
            pl.Y = Math.Max(Hf.Sample(at.X, at.Y), 0) + 0.1f; pl.Error = def.Group == "Parks" ? "Needs a road or path next to it" : "Needs a road next to it"; return pl;
        }
        pl.Edge = e;
        s = Math.Clamp(MathF.Round(s / 4f) * 4f, 0, e.Length);
        var dir = e.C.Dir(s); var right = e.C.Right(s); int side = (at - e.C.At(s)).Dot(right) >= 0 ? 1 : -1;
        var outw = right * side; var obsRight = -dir * side; float off = e.T.Half;
        for (int it = 0; it < 14; it++)
        {
            var c0 = e.C.At(s) + outw * off; bool clear = true;
            foreach (float q in new[] { -0.5f, 0.5f }) { e.C.Closest(c0 + obsRight * W2 * q, out float dd); if (dd < e.T.Half - 0.2f) clear = false; }
            if (clear) break; off += 1f;
        }
        var f = e.C.At(s) + outw * off;
        pl.Quad = new[] { f - obsRight * W2 / 2, f + obsRight * W2 / 2, f + obsRight * W2 / 2 + outw * D, f - obsRight * W2 / 2 + outw * D };
        pl.Y = e.HeightAt(s) + 0.08f;
        if (e.BridgeAt(s)) pl.Error = "Can't build beside a bridge";
        CheckSite(pl);
        pl.Cost = PriceOf(def) * (from != null ? MoveShare : 1) + pl.Buy; if (Purse < pl.Cost) pl.Error ??= "Not enough money";
        return pl;
    }

    void CheckSite(Placement pl)
    {
        var box = Poly.Bounds(pl.Quad);
        if (!W.Inside(box.Position.X, box.Position.Y, 4) || !W.Inside(box.End.X, box.End.Y, 4)) { pl.Error ??= "Outside the map"; return; }
        float lo = 1e9f, hi = -1e9f; int wet = 0, n = 0;
        for (int i = 0; i <= 4; i++) for (int j = 0; j <= 4; j++)
        {
            var p = pl.Quad[0].Lerp(pl.Quad[1], i / 4f).Lerp(pl.Quad[3].Lerp(pl.Quad[2], i / 4f), j / 4f);
            float h = Hf.Sample(p.X, p.Y); lo = Math.Min(lo, h); hi = Math.Max(hi, h); n++; if (h < 0.2f) wet++;
        }
        if (wet > (pl.Def.Look == Look.WaterPump ? n * 0.6f : pl.Def.Look == Look.WaterfrontPark ? n * 0.3f : 0)) pl.Error ??= pl.Def.Look == Look.WaterfrontPark ? "Too much of it is in the water. Only its back may reach in, so use a street a little farther from the shore" : "In the water";
        if (pl.Def.Look == Look.WaterfrontPark)
        {
            var o = (pl.Quad[3] - pl.Quad[0]).Normalized(); bool shore = false;
            for (int i = 0; i <= 4 && !shore; i++) for (float d = 0; d <= 40 && !shore; d += 5) { var q = pl.Quad[3].Lerp(pl.Quad[2], i / 4f) + o * d; shore = Hf.Sample(q.X, q.Y) < -0.2f; }
            if (!shore) { float Off(Vector2 from, Vector2 dir) { for (float d = 0; d <= 400; d += 5) { var q = from + dir * d; if (W.Inside(q.X, q.Y, 0) && Hf.Sample(q.X, q.Y) < -0.2f) return d; } return -1; } float behind = Off((pl.Quad[3] + pl.Quad[2]) / 2, o); pl.Error ??= behind > 40 ? $"The shore is {Units.Len(behind)} behind it. It has to be {Units.Len(40)} or less" : Off((pl.Quad[0] + pl.Quad[1]) / 2, -o) >= 0 ? "The water is on its street side. Its back has to face the water: use the other side of the street" : "Its back has to face the water, and there is none behind it"; }
        }
        float dep = pl.Quad[0].DistanceTo(pl.Quad[3]);
        if (hi - pl.Y > 5f + dep * 0.12f || pl.Y - lo > 5f + dep * 0.12f) pl.Error ??= "Too steep here";
        foreach (var e in Net.EdgesIn(box))
            for (float s = 0; s <= e.Length; s += 4)
            {
                if (Poly.Contains(pl.Quad, e.C.At(s), e.T.Half - 0.6f) && InsideDeep(pl.Quad, e, s)) { pl.Error ??= "A road is in the way"; break; }
            }
        foreach (var corner in Net.EdgesIn(box).SelectMany(e => new[] { e.A, e.B }).Distinct()) if (corner.Shape == JunctionShape.Bend && corner.Legs.Length == 2) { var c = RoadMesher.BendArc(corner, out var leg, out _); if (OverBend(pl.Quad, c, leg.E.T.Half - 0.4f)) pl.Error ??= "The street curves through this lot. Try a little further from the corner"; }
        var mine = pl.From?.Civic?.Stop != null ? TrackPoints(pl.From).Select(p => Rail.Nearest(p, 4, out _, x => x.T.Kind == pl.From.Civic.Stop)).ToList() : new(); if (pl.Def.Stop == RoadKind.Subway) { var at = (pl.Quad[0] + pl.Quad[2]) / 2; if (Buildings.Values.Any(b => b != pl.From && b.Civic?.Stop == RoadKind.Subway && b.Center.DistanceTo(at) < 2 * Platform + 12)) pl.Error ??= "Too close to another subway station"; else if (TunnelInTheWay(pl)) pl.Error ??= "Another subway tunnel is in the way"; } foreach (var e in Rail.EdgesIn(box)) if (!mine.Contains(e) && !e.T.IsSubway) for (float s = 0; s <= e.Length; s += 4) if (Poly.Contains(pl.Quad, e.C.At(s), e.T.Half - 1)) { pl.Error ??= "A track is in the way. Place the station first, then join its track"; break; }
        foreach (var b in BuildingsIn(box)) if (b != pl.From && Poly.Penetration(b.Ground, pl.Quad) > 0.4f) { if (b.Civic != null) pl.Error ??= InWay(b); else { pl.Lost++; pl.Buy += BuyOut(b); } }
    }
    static bool InsideDeep(Vector2[] q, RoadEdge e, float s) =>
        Poly.Contains(q, e.C.Offset(s, e.T.Half - 0.5f), -0.2f) || Poly.Contains(q, e.C.Offset(s, -e.T.Half + 0.5f), -0.2f) || Poly.Contains(q, e.C.At(s), -0.2f);

    public Building PlaceCivic(Placement pl)
    {
        if (pl.Error != null) return null;
        var u = Begin("building", Poly.Bounds(pl.Quad, 60)); Spend(u, pl.Cost);
        foreach (var b in BuildingsIn(Poly.Bounds(pl.Quad)).ToList()) if (Poly.Penetration(b.Ground, pl.Quad) > 0.4f) { u.Removed.Add(b); Unregister(b); }
        var (w, d) = CivicSize(pl.Def.Look); int seed = (int)(pl.Quad[0].X * 13 + pl.Quad[0].Y * 7);
        var nb = new Building { Spec = new BuildingSpec(pl.Def.Look, (byte)w, (byte)d, 4, 2, seed), Zone = Zone.Civic, Civic = pl.Def, Capacity = pl.Def.Jobs, Occupancy = 1, Dev = Dev.CO2, State = BuildState.Construction, Y = pl.Y, Name = NameMaker(new BuildingSpec(pl.Def.Look, (byte)w, (byte)d, 4, 2, seed)) };
        nb.SetGround(pl.Quad); LevelLot(nb, u); Attach(nb); Register(nb); u.Added.Add(nb); if (pl.Def.Stop is { } track) LayStationTrack(nb, track);
        ServicesDirty = true;
        return nb;
    }

    /// <summary>Flattens the ground under a lot and eases it into the surroundings.</summary>
    void LevelLot(Building b, UndoStep u)
    {
        Terraces.Fit(this, b); var box = b.Box.Grow(22);
        int x0 = Math.Max(0, (int)(box.Position.X / 4)), x1 = Math.Min(W.HN - 1, (int)(box.End.X / 4) + 1), z0 = Math.Max(0, (int)(box.Position.Y / 4)), z1 = Math.Min(W.HN - 1, (int)(box.End.Y / 4) + 1);
        u?.Heights.Save(Hf, x0, z0, x1, z1);
        var roads = Net.EdgesIn(box).Concat(Rail.EdgesIn(box)).Where(e => !e.T.IsSubway).ToArray(); var others = BuildingsIn(box).Where(o => o != b).ToArray(); bool any = false;
        for (int z = z0; z <= z1; z++) for (int x = x0; x <= x1; x++)
        {
            var p = new Vector2(x * 4, z * 4); float dist = DistOut(b.Ground, p);
            if (dist > 20) continue; float y = Terraces.Under(b, p);
            bool road = false; float top = 1e9f; foreach (var e in roads) { float s = e.C.Closest(p, out float d); top = Math.Min(top, RoadPlanner.Most(e, s, d)); if (d < e.Side + 2.9f && !e.BridgeAt(s)) { road = true; break; } }
            if (road) continue;
            if (dist > 0.1f) { bool other = false; foreach (var o in others) if (DistOut(o.Ground, p) < 2.6f) { other = true; break; } if (other) continue; }
            int i = z * W.HN + x; float h = Hf.H[i], nh = h;
            if (dist < 2.9f) nh = y; else { float room = (dist - 2.9f) * 0.55f; nh = Math.Clamp(h, y - room, y + room); } if (nh > h) nh = Math.Max(h, Math.Min(nh, top)); /* never up through a road or the tracks */
            if (nh != h) { Hf.H[i] = nh; any = true; }
        }
        var all = new Rect2I(x0, z0, x1 - x0 + 1, z1 - z0 + 1); if (UnderLots(all, b) > 0 || any) Hf.NotifyChanged(all); Soften(new Rect2I(x0 - 9, z0 - 9, x1 - x0 + 19, z1 - z0 + 19), u);
        var gone = Trees.RemoveWhere(b.Box.Grow(5), t => { var p = new Vector2(t.X, t.Z); float d = DistOut(b.Ground, p); return d < 1.5f || !IsStreetTree(t) && d < Crown(t) && !others.Any(o => Poly.Contains(o.Ground, p)); /* a wide crown would grow into the new walls; what stands in a neighbor's yard stays */ }); u?.Trees.AddRange(gone);
    }

    static float DistOut(Vector2[] q, Vector2 p)
    {
        if (Poly.Contains(q, p)) return 0; float best = 1e9f;
        for (int i = 0; i < q.Length; i++) best = Math.Min(best, Geometry2D.GetClosestPointToSegment(p, q[i], q[(i + 1) % q.Length]).DistanceTo(p));
        return best;
    }

    // ------------------------------------------------------------ bulldozing

    public float Bulldoze(Building b)
    {
        float cost = (float)BuyOut(b);
        var u = Begin("bulldoze", b.Box.Grow(20)); Spend(u, cost); u.Removed.Add(b);
        Unregister(b); ServicesDirty |= b.Civic != null; if (OwnPlatform(b) is { } own) { Rail.Remove(own); Rail.Commit(); }
        Settle(b, u); return cost;
    }
    public void Bulldoze(RoadEdge e) => Bulldoze(new List<RoadEdge> { e });
    /// <summary>Several pieces in one go, one step to undo.</summary>
    public void Bulldoze(List<RoadEdge> l)
    {
        var face = l.SelectMany(Facing).Distinct().ToList(); var area = l[0].C.Bounds(120); foreach (var e in l) area = area.Merge(e.C.Bounds(120)); var u = Begin("bulldoze", area); BeforeWork(area, u); Spend(u, l.Sum(ClearCost) + face.Sum(BuyOut)); bool fast = l.Any(e => e.T.TakesMergeLane);
        foreach (var b in face) { u.Removed.Add(b); Unregister(b); ServicesDirty |= b.Civic != null; } foreach (var e in l) Net.Remove(e); if (fast) MergeLane.Tidy(Net, area.Grow(400)); Net.Commit(); if (l.Any(e => e.T.Fast)) Regrow(area.Grow(400), u); if (l.Any(e => e.T.Merges)) Rejoin(l.SelectMany(e => new[] { e.A, e.B }).Distinct(), u); FreeCorners(l.SelectMany(e => new[] { e.A, e.B }), u);
    }
    /// <summary>All pieces of a ramp from one junction to the next. It is built from a few curves, but to the player it is one thing.</summary>
    public static List<RoadEdge> RampOf(RoadEdge e)
    {
        var l = new List<RoadEdge> { e }; if (e.T.Kind != RoadKind.Ramp) return l; foreach (var from in new[] { e.A, e.B }) { var n = from; var at = e; while (n.Edges.Count == 2 && !n.Outside && l.Count < 60) { var x = n.Edges[0] == at ? n.Edges[1] : n.Edges[0]; if (x.T != e.T || l.Contains(x)) break; l.Add(x); at = x; n = x.Other(n); } } return l;
    }
    /// <summary>The buildings that front this road. Without it nobody could reach them, so they go when it goes.</summary>
    public List<Building> Facing(RoadEdge e) { var l = new List<Building>(); foreach (var b in BuildingsIn(e.C.Bounds(e.T.Half + 24))) if (b.Edge?.Id == e.Id) l.Add(b); return l; }
    public double ClearCost(RoadEdge e) => e.Length * e.T.Half * 55 * Here.Build * (e.T.IsPath ? 0.3 : 1);
    public bool TreesAt(Vector2 p, float r) => Trees.Any(new Rect2(p, Vector2.Zero).Grow(r), t => new Vector2(t.X, t.Z).DistanceTo(p) < r);
    public void BulldozeTrees(Vector2 p, float r) => Trees.RemoveWhere(new Rect2(p, Vector2.Zero).Grow(r), t => new Vector2(t.X, t.Z).DistanceTo(p) < r);

    // ------------------------------------------------------------ undo

    public sealed class UndoStep
    {
        public string What; public Rect2 Area; public double Cost, Paid; public RoadNetwork.Notes Roads, Tracks; public readonly HeightPatch Heights = new();
        public readonly List<Building> Removed = new(), Added = new(); public readonly List<TreeInst> Trees = new(); public readonly List<Vector2> Planted = new(); public readonly List<(Vector2 c, Zone z, byte only)> Zoned = new();
        public (Vector2 p, float r)? Island; public List<Center> Centers; /// <summary>Something was done in it, even if it was free, like turning a one-way road around.</summary>
        public bool Any; /// <summary>With several players: only what this step itself changed (SealUndo).</summary>
        public readonly List<RoadDelta> RoadParts = new(), TrackParts = new(); public bool Sealed; public readonly Dictionary<Vector2, (Zone z, byte only)> ZonedNow = new(); /// <summary>Lines as they were before and after (LineDraw.cs).</summary>
        public readonly List<(LineMemo was, LineMemo now)> LineWas = new();
    }
    readonly List<UndoStep> _undo = new();
    public bool CanUndo => _undo.Count > 0;

    UndoStep _group;
    /// <summary>Everything done until EndGroup is undone in one go.</summary>
    public void BeginGroup(string what = "roads") { EndGroup(); SealUndo(); _group = new UndoStep { What = what, Roads = Net.Open(), Tracks = Rail.Open() }; }
    public void EndGroup() { if (_group != null) if (_group.Cost > 0 || _group.Any) Keep(_group); else Shut(_group); _group = null; }
    void Keep(UndoStep u) { _undo.Add(u); if (_undo.Count > UndoDepth) { Shut(_undo[0]); _undo.RemoveAt(0); } }
    /// <summary>Nobody goes back to this step any more.</summary>
    void Shut(UndoStep u) { Net.Close(u.Roads); Rail.Close(u.Tracks); u.Roads = u.Tracks = null; }
    const int UndoDepth = 60; public UndoStep LastStep => _undo.Count > 0 ? _undo[^1] : null;

    /// <summary>For whole cities drawn by a program: nothing is remembered for Ctrl+Z, which would copy every road each time.</summary>
    public bool NoUndo;
    UndoStep Begin(string what, Rect2 area, bool zones = true)
    {
        using var _lapse = Lapse("edit undo note"); if (NoUndo) return new UndoStep { What = what, Area = area }; if (_group == null) SealUndo(); bool work = what is "road" or "upgrade" or "roundabout";
        if (_group != null)
        {
            _group.Area = _group.Cost > 0 || _group.Any ? _group.Area.Merge(area) : area; _group.Any = true;
            foreach (var c in Zones.CellsIn(area.Grow(60))) if (c.Zone != Zone.None) _group.Zoned.Add((c.C, c.Zone, c.Only)); if (work) BeforeWork(area, _group);
            return _group;
        }
        var u = new UndoStep { What = what, Area = area, Roads = what is "road" or "upgrade" or "bulldoze" or "roundabout" or "sign" ? Net.Open() : null, Tracks = what is "rail" or "building" or "bulldoze" or "move" ? Rail.Open() : null };
        if (zones) foreach (var c in Zones.CellsIn(area.Grow(60))) if (c.Zone != Zone.None) u.Zoned.Add((c.C, c.Zone, c.Only));
        Keep(u); if (work) BeforeWork(area, u);
        return u;
    }
    void Spend(UndoStep u, double cost) { u.Cost += Math.Max(cost, 0.01); if (!Free) { Money -= cost; u.Paid += cost; } }

    /// <summary>Whether another player has placed something since where this step would bring a road, a track or a building back.</summary>
    bool Occupied(UndoStep u)
    {
        bool Placed(Building b) => (b.Civic != null || b.Fixed) && !u.Removed.Any(r => r.Id == b.Id) && !u.Added.Any(r => r.Id == b.Id);
        foreach (var r in u.Removed) if (BuildingsIn(r.Box).Any(b => Placed(b) && Poly.Penetration(b.Ground, r.Ground) > 0.4f)) return true;
        foreach (var (_, was, now) in u.RoadParts.Concat(u.TrackParts).SelectMany(p => p.Edges))
        {
            if (was == null || now != null && now.Fits(was) || was.Kind >= RoadType.All.Length) continue; var t = RoadType.All[was.Kind]; if (t.IsSubway || t.IsPath) continue; float w = Math.Max(0, t.Half - 1.4f);
            foreach (var b in BuildingsIn(was.C.Bounds(t.Half)).Where(Placed)) for (float s = 0; s <= was.C.Length; s += 3) if (Poly.Contains(b.Ground, was.C.At(s), -0.3f) || Poly.Contains(b.Ground, was.C.Offset(s, w), -0.3f) || Poly.Contains(b.Ground, was.C.Offset(s, -w), -0.3f)) return true;
        }
        return false;
    }
    public string Undo()
    {
        EndGroup(); if (_undo.Count == 0) return null; SealUndo();
        var u = _undo[^1]; _undo.RemoveAt(_undo.Count - 1); bool roads = u.Roads != null || u.RoadParts.Count > 0; if (u.RoadParts.Count > 0 && !Net.Untouched(u.RoadParts[^1]) || u.TrackParts.Count > 0 && !Rail.Untouched(u.TrackParts[^1]) || Shared && (Occupied(u) || LinesMoved(u))) { Shut(u); return "changed"; }
        if (u.LineWas.Count > 0 && u.Roads == null && u.Tracks == null && !u.Any && u.Cost == 0) { LinesBack(u); return u.What; }
        foreach (var b in u.Added) if (Buildings.TryGetValue(b.Id, out var now)) Unregister(now);
        // Anything that grew on the restored ground since then has to go.
        if (roads || u.Removed.Count > 0)
            foreach (var r in u.Removed) foreach (var b in BuildingsIn(r.Box).ToList()) if (Poly.Penetration(b.Ground, r.Ground) > 0.4f) Unregister(b);
        using (Lapse("undo ground")) u.Heights.Restore(Hf);
        using var _lapse = Lapse("undo the rest"); if (u.Roads != null) Net.Restore(u.Roads); if (u.Tracks != null) Rail.Restore(u.Tracks); for (int i = u.RoadParts.Count - 1; i >= 0; i--) if (Net.Untouched(u.RoadParts[i])) Net.Undo(u.RoadParts[i]); for (int i = u.TrackParts.Count - 1; i >= 0; i--) if (Rail.Untouched(u.TrackParts[i])) Rail.Undo(u.TrackParts[i]);
        if (u.Island is { } isle) Trees.RemoveWhere(new Rect2(isle.p, Vector2.Zero).Grow(isle.r), t => new Vector2(t.X, t.Z).DistanceTo(isle.p) < isle.r);
        UndoTrees(u); if (u.Centers != null) { Centers.Clear(); Centers.AddRange(u.Centers); Dig(); Wake(); }
        // Taking a road back again also takes what has been built along it since.
        if (roads) foreach (var b in BuildingsIn(u.Area.Grow(40)).ToList()) { if (b.Civic == null && !b.Fixed && RoadThrough(b.Ground, b.Y, true)) { Unregister(b); continue; } /* it grew where the road comes back */ if (b.Edge == null || Net.Edges.GetValueOrDefault(b.Edge.Id) != b.Edge) { Attach(b); if (b.Edge == null && b.Civic == null && !b.Fixed) Unregister(b); } }
        foreach (var b in u.Removed) { if (Buildings.TryGetValue(b.Id, out var other)) Unregister(other); b.Cells.Clear(); Attach(b); Register(b); }
        // Oldest last, so the first record of a plot wins.
        for (int i = u.Zoned.Count - 1; i >= 0; i--) { var (c, z, only) = u.Zoned[i]; var cell = Zones.CellAt(c); if (cell != null && cell.B?.Civic == null && (!u.Sealed || (cell.Zone, cell.Only) == u.ZonedNow.GetValueOrDefault(c))) (cell.Zone, cell.Only) = (z, only); }
        Zones.Touch(u.Area.Grow(60)); Money += u.Paid; ServicesDirty |= _civics == null || Net.Edges.Count < BigFrom; TookBack(u); LinesBack(u);
        return u.What;
    }
    public void ClearUndo() { foreach (var u in _undo) Shut(u); _undo.Clear(); }
}
