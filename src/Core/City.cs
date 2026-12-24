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
    readonly List<Building>[] _bhash = new List<Building>[128 * 128];
    public double Money = 65e6;

    public event Action<Building> BuildingAdded, BuildingRemoved, BuildingChanged;
    public event Action<News> Newsflash;
    /// <summary>Lot size of a placed building in cells; filled in from the building factory.</summary>
    public Func<Look, (int w, int d)> CivicSize = _ => (4, 4);
    public Func<Look, int, string> NameMaker = (l, s) => l.ToString();

    public City()
    {
        for (int i = 0; i < _bhash.Length; i++) _bhash[i] = new();
        Planner = new RoadPlanner(Net, Hf); Zones = new ZoneGrid(Net, Hf) { BuildingsIn = BuildingsIn };
        Planner.BuildingTest = TestRoad;
        Net.Changed += (edges, nodes, removed, rect) => { Zones.Rebuild(removed, rect); Reattach(rect); LineStreets(removed, edges.Select(e => e.Id)); RoadsVersion++; };
    }
    public int RoadsVersion;

    public void Say(string text, int kind = 0, Vector3? where = null) => Newsflash?.Invoke(new News(text, where, kind));

    // ------------------------------------------------------------ building registry

    static void Hash(Rect2 r, Action<int> f)
    {
        int x0 = Math.Clamp((int)(r.Position.X / 64), 0, 127), x1 = Math.Clamp((int)(r.End.X / 64), 0, 127), z0 = Math.Clamp((int)(r.Position.Y / 64), 0, 127), z1 = Math.Clamp((int)(r.End.Y / 64), 0, 127);
        for (int z = z0; z <= z1; z++) for (int x = x0; x <= x1; x++) f(z * 128 + x);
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
        if (b.Id == 0) b.Id = _nextBuilding++; _nextBuilding = Math.Max(_nextBuilding, b.Id + 1);
        Buildings[b.Id] = b; Hash(b.Box, i => _bhash[i].Add(b));
        foreach (var c in Zones.CellsIn(b.Box))
            if (Poly.Contains(b.Ground, c.C)) { c.B?.Cells.Remove(c); c.B = b; if (!b.Cells.Contains(c)) b.Cells.Add(c); }
        BuildingAdded?.Invoke(b);
    }

    void Unregister(Building b)
    {
        if (!Buildings.Remove(b.Id)) return;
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
    void Attach(Building b)
    {
        var f = b.FrontMid;
        b.Edge = Net.Nearest(f, 22f, out float s, e => Fronts(b.Civic, e) && !e.BridgeAt(e.C.Closest(f, out _)) && FacesRoad(b, e, f));
        b.EdgeS = s; if (b.Edge != null) b.EdgeSide = (f - b.Edge.C.At(s)).Dot(b.Edge.C.Right(s)) >= 0 ? 1 : -1;
    }
    /// <summary>Lots face streets; parks may also sit on a foot path.</summary>
    static bool Fronts(CivicDef d, RoadEdge e) => e.T.Zonable || (d?.Group == "Parks" && e.T.IsPath);
    static bool FacesRoad(Building b, RoadEdge e, Vector2 f)
    {
        float s = e.C.Closest(f, out float d);
        return d < e.T.Half + 3.5f && (d < 0.5f || (e.C.At(s) - f).Normalized().Dot(b.Front) > 0.6f);
    }

    // ------------------------------------------------------------ roads

    (bool blocked, int lost) TestRoad(RoadPlan p)
    {
        int lost = 0; bool blocked = false;
        foreach (var b in HitBy(p)) if (b.Civic != null) blocked = true; else { lost++; p.Cost += (float)BuyOut(b); }
        return (blocked, lost);
    }

    HashSet<Building> HitBy(RoadPlan p)
    {
        var hit = new HashSet<Building>(); float half = p.Type.Half - 0.35f, acc = 0;
        foreach (var (e, tip) in p.Square) { float h = e.HeightAt(e.Length / 2); var legs = new RoadPlan { Type = e.T, Length = e.A.P.DistanceTo(tip) + e.B.P.DistanceTo(tip), Y = new[] { h, h }, Bridge = new bool[2] }; legs.Pieces.Add(Curve2.Line(e.A.P, tip)); legs.Pieces.Add(Curve2.Line(tip, e.B.P)); hit.UnionWith(HitBy(legs)); }
        foreach (var c in p.Pieces)
        {
            foreach (var b in BuildingsIn(c.Bounds(p.Type.Half)))
            {
                if (hit.Contains(b)) continue;
                for (float s = 0; s <= c.Length; s += 4)
                {
                    if (p.BridgeAt(acc + s) && p.HeightAt(acc + s) - b.Y > 26) continue;
                    if (Poly.Contains(b.Ground, c.Offset(s, half)) || Poly.Contains(b.Ground, c.Offset(s, -half)) || Poly.Contains(b.Ground, c.At(s))) { hit.Add(b); break; }
                }
                if (!hit.Contains(b))
                    foreach (var g in b.Ground) { c.Closest(g, out float d); if (d < half) { hit.Add(b); break; } }
            }
            acc += c.Length;
        }
        return hit;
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

    void AfterRoads(IEnumerable<RoadEdge> made, UndoStep u)
    {
        var alive = new HashSet<RoadEdge>();
        foreach (var e in made) { if (Net.Edges.ContainsKey(e.Id)) alive.Add(e); foreach (var n in new[] { e.A, e.B }) foreach (var x in n.Edges) alive.Add(x); }
        // Merged edges replaced some of the new ones, so pick up whatever now lies there.
        foreach (var e in made) if (!Net.Edges.ContainsKey(e.Id)) { var near = Net.Nearest(e.C.At(e.Length / 2), 1.5f, out _); if (near != null) alive.Add(near); }
        var rect = RoadPlanner.Conform(Hf, Net, alive, u?.Heights);
        foreach (var e in alive)
        {
            var gone = Trees.RemoveWhere(e.C.Bounds(e.T.Half + 3), t => { if (IsStreetTree(t)) return false; float s = e.C.Closest(new Vector2(t.X, t.Z), out float d); return d < e.T.Half + 1.5f; });
            u?.Trees.AddRange(gone);
        }
        if (rect.Size.X > 0) Hf.NotifyChanged(rect);
    }

    public bool UpgradeRoad(RoadEdge e, RoadType t, bool flip, out string why)
    {
        why = null;
        if (e.T == t && !flip) { why = "Already that type"; return false; }
        if (e.T.IsPath || t.IsPath) { why = e.T.IsPath ? "Foot paths can't be widened into roads" : "Roads can't be turned into foot paths"; return false; }
        if (t.Half > e.T.Half + 0.1f)
        {
            var plan = new RoadPlan { Type = t, Length = e.Length, Y = e.Y, Bridge = e.Bridge }; plan.Pieces.Add(e.C);
            if (HitBy(plan).Any(b => b.Civic != null)) { why = "A placed building is in the way"; return false; }
        }
        float cost = e.T == t ? 0 : UpgradeCost(e, t); if (t.Half > e.T.Half + 0.1f) { var wide = new RoadPlan { Type = t, Length = e.Length, Y = e.Y, Bridge = e.Bridge }; wide.Pieces.Add(e.C); cost += (float)HitBy(wide).Sum(BuyOut); }
        if (Purse < cost) { why = "Not enough money"; return false; }
        var u = Begin("upgrade", e.C.Bounds(120)); Spend(u, cost);
        var pl = new RoadPlan { Type = t, Length = e.Length, Y = e.Y, Bridge = e.Bridge }; pl.Pieces.Add(e.C);
        if (t.Half > e.T.Half + 0.1f) foreach (var b in HitBy(pl)) { u.Removed.Add(b); Unregister(b); }
        var c = e.C; Net.ChangeType(e, t, flip); Net.Commit();
        var now = Net.Nearest(c.At(c.Length / 2), 1.5f, out _); if (now != null) AfterRoads(new[] { now }, u);
        return true;
    }
    public static float UpgradeCost(RoadEdge e, RoadType t) => e.T == t ? 0 : Math.Max(0.35f * t.CostPerM, t.CostPerM - e.T.CostPerM * 0.6f) * e.Length;

    // ------------------------------------------------------------ roundabouts

    public static float RingCost(float r) => MathF.Tau * r * RoadType.Of(RoadKind.OneWay).CostPerM + 60 * RoadType.Of(RoadKind.OneWay).CostPerM;

    /// <summary>Why a roundabout can't go here, or null when it can.</summary>
    public string TestRoundabout(Vector2 p, float r, out int lost)
    {
        lost = 0; float reach = r + 8; var n = Net.NearestNode(p, 3f, x => x.Legs.Length > 0);
        if (!W.Inside(p.X - reach, p.Y - reach, 8) || !W.Inside(p.X + reach, p.Y + reach, 8)) return "Outside the map";
        float y = n?.Y ?? Hf.Sample(p.X, p.Y), lo = 1e9f, hi = -1e9f; var box = new Rect2(p, Vector2.Zero).Grow(reach);
        for (int i = 0; i < 16; i++) { var q = p + Curve2.Unit(i * MathF.Tau / 16) * r; float h = Hf.Sample(q.X, q.Y); lo = Math.Min(lo, h); hi = Math.Max(hi, h); }
        if (lo < 0.3f) return "In the water"; if (hi - lo > 7 || MathF.Abs(y - (hi + lo) / 2) > 6) return "Too steep here";
        var angles = new List<float>();
        foreach (var e in Net.EdgesIn(box))
        {
            float s = e.C.Closest(p, out float d); if (d > reach + e.T.Half - 0.5f || (MathF.Abs(e.HeightAt(s) - y) > RoadPlanner.ClearHeight && e.A != n && e.B != n)) continue;
            if (n == null || (e.A != n && e.B != n)) return e.T.IsPath ? "A foot path is in the way" : "Another road is in the way";
            if (e.T.Fast) return "Highways can't join a roundabout"; if (e.A == e.B || e.Other(n).P.DistanceTo(p) < r + 13) return "The roads here are too short";
            float es = RingCut(e, n, p, r); if (MathF.Abs(e.HeightAt(es) - y) > 2.6f) return "Too steep here"; var v = e.C.At(es) - p; angles.Add(MathF.Atan2(v.Y, v.X));
        }
        angles.Sort(); for (int i = 0; i < angles.Count && angles.Count > 1; i++) if (Mathf.PosMod(angles[(i + 1) % angles.Count] - angles[i], MathF.Tau) * r < 19) return "These roads need a bigger roundabout";
        foreach (var b in BuildingsIn(box)) if (DistOut(b.Ground, p) < reach - 0.4f) { if (b.Civic != null) return "A placed building is in the way"; lost++; }
        return Purse < RingCost(r) ? "Not enough money" : null;
    }

    static float RingCut(RoadEdge e, RoadNode n, Vector2 p, float r)
    {
        bool a = e.A == n; float s = 0; Vector2 At(float t) => e.C.At(a ? t : e.Length - t); while (s < e.Length && At(s).DistanceTo(p) < r) s += 0.5f;
        float lo = Math.Max(0, s - 0.5f), hi = Math.Min(s, e.Length); for (int i = 0; i < 16; i++) { float m = (lo + hi) / 2; if (At(m).DistanceTo(p) < r) lo = m; else hi = m; }
        return a ? hi : e.Length - hi;
    }

    public bool BuildRoundabout(Vector2 p, float r)
    {
        if (TestRoundabout(p, r, out _) != null) return false;
        var n = Net.NearestNode(p, 3f, x => x.Legs.Length > 0); if (n != null) p = n.P; var box = new Rect2(p, Vector2.Zero).Grow(r + 8);
        var u = Begin("roundabout", box.Grow(110)); Spend(u, RingCost(r)); u.Island = (p, r - 8);
        foreach (var b in BuildingsIn(box).ToList()) if (DistOut(b.Ground, p) < r + 7.6f) { u.Removed.Add(b); Unregister(b); }
        u.Trees.AddRange(Trees.RemoveWhere(box, t => new Vector2(t.X, t.Z).DistanceTo(p) < r + 9));
        float y = n?.Y ?? 0; if (n == null) { for (int i = 0; i < 16; i++) { var q = p + Curve2.Unit(i * MathF.Tau / 16) * r; y += Hf.Sample(q.X, q.Y) / 16; } y = Math.Max(y, 1.1f); }
        var ring = new List<(float a, RoadNode n)>(); var touched = new List<RoadEdge>();
        if (n != null)
            foreach (var e in n.Edges.ToArray())
            {
                var m = Net.Split(e, RingCut(e, n, p, r)); m.Y = y; var stub = m.Edges.FirstOrDefault(x => x.Other(m) == n); if (stub != null) Net.Remove(stub, false);
                touched.AddRange(m.Edges); var v = m.P - p; ring.Add((MathF.Atan2(v.Y, v.X), m));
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
            var c = Curve2.Arc(p, r, a0 + gap, -gap); int cnt = RoadNetwork.ProfileCount(c.Length); var ys = new float[cnt]; Array.Fill(ys, y); touched.Add(Net.AddEdge(from, to, one, c, ys, new bool[cnt], name));
        }
        Net.Commit(); AfterRoads(touched, u);
        var rng = new Random((int)(p.X * 7 + p.Y)); float isle = r - 9.5f;
        Trees.Add(new TreeInst { X = p.X, Z = p.Y, Kind = (byte)rng.Next(2), Height = 9 + rng.Next(4), Rot = (float)rng.NextDouble() * 6.28f });
        for (int i = 0; i < (int)(isle * 0.8f); i++) { var q = p + Curve2.Unit(i * MathF.Tau / (int)(isle * 0.8f) + 0.3f) * isle * 0.62f; Trees.Add(new TreeInst { X = q.X, Z = q.Y, Kind = 4, Height = 1.1f + 0.6f * (float)rng.NextDouble(), Rot = i }); }
        return true;
    }

    // ------------------------------------------------------------ zones

    public static readonly int[] ZoneCost = { 0, 300, 500, 900, 350, 600, 1100, 150, 450, 800, 0 };

    /// <summary>Zones or dezones cells. Buildings that no longer fit their zone are left until bulldozed or outgrown.</summary>
    public int PaintZone(IEnumerable<ZoneCell> cells, Zone z)
    {
        var list = cells.Where(c => c.Zone != z && (c.B == null || c.B.Civic == null)).ToList();
        if (list.Count == 0) return 0;
        float cost = z == Zone.None ? 0 : list.Count * ZoneCost[(int)z];
        if (Purse < cost) return -1;
        var r = new Rect2(list[0].C, Vector2.Zero); foreach (var c in list) r = r.Expand(c.C);
        var u = Begin("zone", r.Grow(20), false); Spend(u, cost);
        foreach (var c in list) { u.Zoned.Add((c.C, c.Zone)); c.Zone = z; }
        Zones.Touch(r.Grow(12));
        return list.Count;
    }

    // ------------------------------------------------------------ placed buildings

    public sealed class Placement { public Vector2[] Quad; public float Y; public string Error; public int Lost; public double Cost, Buy; public RoadEdge Edge; public CivicDef Def; }

    public Placement PlanCivic(CivicDef def, Vector2 at)
    {
        var (w, d) = CivicSize(def.Look); float W2 = w * W.Cell, D = d * W.Cell;
        var pl = new Placement { Def = def };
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
        pl.Cost = PriceOf(def) + pl.Buy; if (Purse < pl.Cost) pl.Error ??= "Not enough money";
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
        if (wet > (pl.Def.Look == Look.WaterPump ? n * 0.6f : pl.Def.Look == Look.WaterfrontPark ? n * 0.3f : 0)) pl.Error ??= "In the water";
        if (pl.Def.Look == Look.WaterfrontPark)
        {
            var o = (pl.Quad[3] - pl.Quad[0]).Normalized(); bool shore = false;
            for (int i = 0; i <= 4 && !shore; i++) for (float d = 0; d <= 40 && !shore; d += 5) { var q = pl.Quad[3].Lerp(pl.Quad[2], i / 4f) + o * d; shore = Hf.Sample(q.X, q.Y) < -0.2f; }
            if (!shore) pl.Error ??= "Its back has to face the water";
        }
        float dep = pl.Quad[0].DistanceTo(pl.Quad[3]);
        if (hi - pl.Y > 5f + dep * 0.12f || pl.Y - lo > 5f + dep * 0.12f) pl.Error ??= "Too steep here";
        foreach (var e in Net.EdgesIn(box))
            for (float s = 0; s <= e.Length; s += 4)
            {
                if (Poly.Contains(pl.Quad, e.C.At(s), e.T.Half - 0.6f) && InsideDeep(pl.Quad, e, s)) { pl.Error ??= "A road is in the way"; break; }
            }
        foreach (var b in BuildingsIn(box)) if (Poly.Penetration(b.Ground, pl.Quad) > 0.4f) { if (b.Civic != null) pl.Error ??= "Another placed building is in the way"; else { pl.Lost++; pl.Buy += BuyOut(b); } }
    }
    static bool InsideDeep(Vector2[] q, RoadEdge e, float s) =>
        Poly.Contains(q, e.C.Offset(s, e.T.Half - 0.5f), -0.2f) || Poly.Contains(q, e.C.Offset(s, -e.T.Half + 0.5f), -0.2f) || Poly.Contains(q, e.C.At(s), -0.2f);

    public Building PlaceCivic(Placement pl)
    {
        if (pl.Error != null) return null;
        var u = Begin("building", Poly.Bounds(pl.Quad, 60)); Spend(u, pl.Cost);
        foreach (var b in BuildingsIn(Poly.Bounds(pl.Quad)).ToList()) if (Poly.Penetration(b.Ground, pl.Quad) > 0.4f) { u.Removed.Add(b); Unregister(b); }
        var (w, d) = CivicSize(pl.Def.Look); int seed = (int)(pl.Quad[0].X * 13 + pl.Quad[0].Y * 7);
        var nb = new Building { Spec = new BuildingSpec(pl.Def.Look, (byte)w, (byte)d, 4, 2, seed), Zone = Zone.Civic, Civic = pl.Def, Capacity = pl.Def.Jobs, Occupancy = 1, Dev = Dev.CO2, State = BuildState.Construction, Y = pl.Y, Name = NameMaker(pl.Def.Look, seed) };
        nb.SetGround(pl.Quad); LevelLot(nb, u); Attach(nb); Register(nb); u.Added.Add(nb);
        ServicesDirty = true;
        return nb;
    }

    /// <summary>Flattens the ground under a lot and eases it into the surroundings.</summary>
    void LevelLot(Building b, UndoStep u)
    {
        var box = b.Box.Grow(22); float y = b.Y - 0.1f;
        int x0 = Math.Max(0, (int)(box.Position.X / 4)), x1 = Math.Min(W.HN - 1, (int)(box.End.X / 4) + 1), z0 = Math.Max(0, (int)(box.Position.Y / 4)), z1 = Math.Min(W.HN - 1, (int)(box.End.Y / 4) + 1);
        u?.Heights.Save(Hf, x0, z0, x1, z1);
        var roads = Net.EdgesIn(box).ToArray(); var others = BuildingsIn(box).Where(o => o != b).ToArray(); bool any = false;
        for (int z = z0; z <= z1; z++) for (int x = x0; x <= x1; x++)
        {
            var p = new Vector2(x * 4, z * 4); float dist = DistOut(b.Ground, p);
            if (dist > 20) continue;
            bool road = false; foreach (var e in roads) { float s = e.C.Closest(p, out float d); if (d < e.T.Half + 2.9f && !e.BridgeAt(s)) { road = true; break; } }
            if (road) continue;
            if (dist > 0.1f) { bool other = false; foreach (var o in others) if (DistOut(o.Ground, p) < 2.6f) { other = true; break; } if (other) continue; }
            int i = z * W.HN + x; float h = Hf.H[i], nh = h;
            if (dist < 2.9f) nh = y; else { float room = (dist - 2.9f) * 0.55f; nh = Math.Clamp(h, y - room, y + room); }
            if (nh != h) { Hf.H[i] = nh; any = true; }
        }
        if (any) Hf.NotifyChanged(new Rect2I(x0, z0, x1 - x0 + 1, z1 - z0 + 1));
        var gone = Trees.RemoveWhere(b.Box, t => DistOut(b.Ground, new Vector2(t.X, t.Z)) < 1.5f); u?.Trees.AddRange(gone);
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
        Unregister(b); ServicesDirty |= b.Civic != null;
        return cost;
    }
    public void Bulldoze(RoadEdge e)
    {
        var u = Begin("bulldoze", e.C.Bounds(120)); Spend(u, ClearCost(e));
        Net.Remove(e); Net.Commit(); _ = u;
    }
    public double ClearCost(RoadEdge e) => e.Length * e.T.Half * 55 * Here.Build * (e.T.IsPath ? 0.3 : 1);
    public void BulldozeTrees(Vector2 p, float r) => Trees.RemoveWhere(new Rect2(p, Vector2.Zero).Grow(r), t => new Vector2(t.X, t.Z).DistanceTo(p) < r);

    // ------------------------------------------------------------ undo

    public sealed class UndoStep
    {
        public string What; public Rect2 Area; public double Cost, Paid; public RoadNetwork.Snapshot Roads; public readonly HeightPatch Heights = new();
        public readonly List<Building> Removed = new(), Added = new(); public readonly List<TreeInst> Trees = new(); public readonly List<(Vector2 c, Zone z)> Zoned = new();
        public (Vector2 p, float r)? Island;
    }
    readonly List<UndoStep> _undo = new();
    public bool CanUndo => _undo.Count > 0;

    UndoStep _group;
    /// <summary>Everything done until EndGroup is undone in one go.</summary>
    public void BeginGroup() => _group = new UndoStep { What = "roads", Roads = Net.Take() };
    public void EndGroup() { if (_group != null && _group.Cost > 0) _undo.Add(_group); _group = null; }

    UndoStep Begin(string what, Rect2 area, bool zones = true)
    {
        if (_group != null)
        {
            _group.Area = _group.Cost > 0 ? _group.Area.Merge(area) : area;
            foreach (var c in Zones.CellsIn(area.Grow(60))) if (c.Zone != Zone.None) _group.Zoned.Add((c.C, c.Zone));
            return _group;
        }
        var u = new UndoStep { What = what, Area = area, Roads = what is "road" or "upgrade" or "bulldoze" or "roundabout" ? Net.Take() : null };
        if (zones) foreach (var c in Zones.CellsIn(area.Grow(60))) if (c.Zone != Zone.None) u.Zoned.Add((c.C, c.Zone));
        _undo.Add(u); if (_undo.Count > 24) _undo.RemoveAt(0);
        return u;
    }
    void Spend(UndoStep u, double cost) { u.Cost += Math.Max(cost, 0.01); if (!Free) { Money -= cost; u.Paid += cost; } }

    public string Undo()
    {
        if (_undo.Count == 0) return null;
        var u = _undo[^1]; _undo.RemoveAt(_undo.Count - 1);
        foreach (var b in u.Added) if (Buildings.ContainsKey(b.Id)) Unregister(b);
        // Anything that grew on the restored ground since then has to go.
        if (u.Roads != null || u.Removed.Count > 0)
            foreach (var r in u.Removed) foreach (var b in BuildingsIn(r.Box).ToList()) if (Poly.Penetration(b.Ground, r.Ground) > 0.4f) Unregister(b);
        u.Heights.Restore(Hf);
        if (u.Roads != null) Net.Restore(u.Roads);
        if (u.Island is { } isle) Trees.RemoveWhere(new Rect2(isle.p, Vector2.Zero).Grow(isle.r), t => new Vector2(t.X, t.Z).DistanceTo(isle.p) < isle.r);
        foreach (var t in u.Trees) Trees.Add(t);
        foreach (var b in u.Removed) { b.Cells.Clear(); Attach(b); Register(b); }
        // Oldest last, so the first record of a plot wins.
        for (int i = u.Zoned.Count - 1; i >= 0; i--) { var (c, z) = u.Zoned[i]; var cell = Zones.CellAt(c); if (cell != null && cell.B?.Civic == null) cell.Zone = z; }
        Zones.Touch(u.Area.Grow(60)); Money += u.Paid; ServicesDirty = true;
        return u.What;
    }
    public void ClearUndo() => _undo.Clear();
}
