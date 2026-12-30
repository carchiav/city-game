using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>What can be done to roads after they are built, and the tracks that run beside them.</summary>
public sealed partial class City
{
    // ------------------------------------------------------------ extras on a road

    static double PerMetre(RoadOpt o) => o switch { RoadOpt.BusLane => 700, RoadOpt.Tram => 12000, RoadOpt.Tram | RoadOpt.TramFwd or RoadOpt.Tram | RoadOpt.TramBack => 7000, RoadOpt.NoParking => 60, RoadOpt.Grass or RoadOpt.Paved or RoadOpt.Verge => 90, _ => 25 };
    public double ExtraCost(RoadEdge e, RoadOpt o) => o == RoadOpt.RushLane ? RushLaneCost(e) : e.Length * PerMetre(o) * Here.Build * Prices * ((o & RoadOpt.OneRail) != 0 && e.Has(RoadOpt.Tram) ? 0.1 : 1); // turning a track around costs little
    /// <summary>Why this road can't have it, or null when it can.</summary>
    public string WhyNoExtra(RoadEdge e, RoadOpt o) => e.T.IsPath ? "Not on a foot path" : (o & ~RoadOpt.OneRail) switch
    {
        RoadOpt.BusLane when Math.Max(e.T.Fwd, e.T.Back) < 2 => "Needs two lanes in one direction", RoadOpt.BusLane or RoadOpt.Tram when e.T.Fast => "Not on a highway", RoadOpt.RushLane => WhyNoRushLane(e), RoadOpt.NoParking when e.T.Parking <= 0 => "Nobody can park here anyway", RoadOpt.Grass or RoadOpt.Paved or RoadOpt.Verge when !e.T.HasWalk => "Nothing grows beside a highway", _ => null
    };
    public bool SetExtra(RoadEdge e, RoadOpt o, bool on, out string why)
    {
        if (o == RoadOpt.RushLane) return SetRushLane(e, on, out why); why = on ? WhyNoExtra(e, o) : null; if (why != null) return false; double cost = on ? ExtraCost(e, o) : ExtraCost(e, o) * 0.1; if (Purse < cost) { why = "Not enough money"; return false; }
        var u = Begin("upgrade", e.C.Bounds(60)); Spend(u, cost); bool verge = (o & RoadOpt.Verge) != 0, tram = (o & RoadOpt.Tram) != 0; Net.SetOpt(e, tram ? e.Opt & ~(RoadOpt.Tram | RoadOpt.OneRail) | (on ? o : 0) : verge ? e.Opt & ~RoadOpt.Verge | (on ? o : 0) : on ? e.Opt | o : e.Opt & ~o); if (tram && on) RailTheRings(new[] { e.A, e.B }); Net.Commit(); return true;
    }
    /// <summary>Whether a road has exactly this extra. The three kinds of verge share two switches.</summary>
    public static bool HasExtra(RoadEdge e, RoadOpt o) => (o & RoadOpt.Verge) != 0 ? (e.Opt & RoadOpt.Verge) == o : (o & RoadOpt.OneRail) != 0 ? e.Has(RoadOpt.OneRail) : e.Has(o);
    /// <summary>Which way a new one-way track should run here: on from the tracks that lead to this road, 0 along it and 1 against it.</summary>
    public static int FlowOf(RoadEdge e) { int f = 0; foreach (var x in e.A.Edges) if (x != e && x.Has(RoadOpt.OneRail)) f += x.Rails(x.B == e.A ? 0 : 1) ? 1 : -1; foreach (var x in e.B.Edges) if (x != e && x.Has(RoadOpt.OneRail)) f += x.Rails(x.A == e.B ? 0 : 1) ? 1 : -1; return f < 0 ? 1 : 0; }

    /// <summary>Repaints a road with one more lane each way where cars used to park, or gives the parking back.</summary>
    public bool SetLanes(RoadEdge e, bool on, out string why)
    {
        if (on && e.Flex) /* the lane is there already, now it is for traffic all day */ { why = null; var u = Begin("upgrade", e.C.Bounds(60)); Net.SetOpt(e, e.Opt & ~RoadOpt.RushLane); Net.Commit(); return true; } var to = on ? e.T.Wider : e.T.IsWide ? e.T.Shape : e.T.Kind == RoadKind.OneWay3 ? RoadKind.OneWay : null; why = e.T.IsPath || e.T.Fast ? "Only on ordinary roads" : e.T.Kind == RoadKind.Street ? "Too narrow for more lanes. Change it into a road first" : e.T.Slant ? "This street is all about its parking. Change it into a four-lane road instead" : "It already works that way"; return to is { } k && UpgradeRoad(e, RoadType.Of(k), false, out why);
    }

    // ------------------------------------------------------------ junctions

    public double ControlCost(byte set) => (set switch { 0 => 0, 1 + (int)NodeControl.Signals => 600000, 1 + (int)NodeControl.None => 2000, 1 + (int)NodeControl.RightOnly => 45000, _ => 8000 }) * Here.Build * Prices;
    public string SetControl(RoadNode n, byte set)
    {
        if (n.Set == set) return "It already works that way"; if (n.Legs.Any(l => l.E.T.Merges)) return "Traffic merges here, it can't stop"; if (set == RoadNetwork.SharedLights && n.Control != NodeControl.Signals) return "Put up traffic lights here first"; if (set == 1 + (int)NodeControl.RightOnly && !RoadNetwork.CanBeRightOnly(n)) return "Needs a two-way road that runs straight through"; if (set == 1 + (int)NodeControl.RightOnly && n.Legs.Any(l => (l.AtStart ? l.E.B : l.E.A) is { Legs.Length: 1, Outside: false })) return "Somebody would have no way back out of the dead end there"; double cost = ControlCost(set); if (Purse < cost) return "Not enough money";
        var u = Begin("upgrade", new Rect2(n.P, Vector2.Zero).Grow(60)); Spend(u, cost); Net.SetControl(n, set); Net.Commit(); return null;
    }
    /// <summary>A crosswalk between two junctions. It has a light of its own (Life/Buttons.cs), and nobody has to walk to the corner and back.</summary>
    public string WhyNoCrosswalk(RoadEdge e, float s) => e.T.IsPath ? "A foot path needs no crosswalk" : e.T.Fast || !e.T.HasWalk ? "Nobody walks along a highway" : e.AnyBridge && e.BridgeAt(s) ? "Not on a bridge" : s < 6 || s > e.Length - 6 || Near(e, e.A, s, 1) || Near(e, e.B, e.Length - s, 0) ? $"Too close to the intersection. Keep {Units.Len(RoadEdge.CrossAway)} away, people cross there already" : e.CrossNear(s, 30) || s + ToCrossing(e, e.A) < 30 && e.A.Legs.Length == 2 || e.Length - s + ToCrossing(e, e.B) < 30 && e.B.Legs.Length == 2 ? "There is a crosswalk right beside it" : null;
    /// <summary>Whether a real intersection lies too close, d metres from this end of the road, also beyond a bend or a seam. Turn lanes stay clear as well.</summary>
    static bool Near(RoadEdge e, RoadNode n, float d, int way)
    {
        for (int i = 0; i < 6; i++) { if (n.Legs.Length > 2) return d - (e.A == n ? e.CutA : e.CutB) < Math.Max(RoadEdge.CrossAway, Lanes.Pocket(e, way) ? Lanes.PocketLength + Lanes.Taper + 4 : 0); if (n.Legs.Length < 2 || d > 120) return false; var o = n.Legs[0].E == e ? n.Legs[1].E : n.Legs[0].E; if (o == e) return false; d += o.Length; way = o.A == n ? 0 : 1; n = o.A == n ? o.B : o.A; e = o; } return false;
    }
    public double CrosswalkCost(RoadEdge e) => (90000 + 12000 * (e.T.Fwd + e.T.Back)) * Here.Build * Prices;
    public string AddCrosswalk(RoadEdge e, float s)
    {
        if (WhyNoCrosswalk(e, s) is { } why) return why; double cost = CrosswalkCost(e); if (Purse < cost) return "Not enough money"; var u = Begin("upgrade", e.C.Bounds(60)); Spend(u, cost); Net.SetCross(e, e.Cross.Append(s).OrderBy(x => x).ToArray()); Net.Commit(); return null;
    }
    public string RemoveCrosswalk(RoadEdge e, float at) { var u = Begin("upgrade", e.C.Bounds(60)); Spend(u, 4000 * Here.Build * Prices); Net.SetCross(e, e.Cross.Where(x => MathF.Abs(x - at) > 0.5f).ToArray()); Net.Commit(); return null; }
    /// <summary>How far it is from this end of a road to the next place where people may cross. Plain bends and seams don't count.</summary>
    static float ToCrossing(RoadEdge e, RoadNode n)
    {
        float d = 0; for (int i = 0; i < 12 && n.Legs.Length == 2 && !n.Zebra; i++) { var o = n.Legs[0].E == e ? n.Legs[1].E : n.Legs[0].E; if (o == e) break; bool fwd = o.A == n; if (o.Cross.Length > 0) return d + (fwd ? o.Cross[0] : o.Length - o.Cross[^1]); d += o.Length; n = fwd ? o.B : o.A; e = o; } return Math.Min(d, 1500);
    }
    /// <summary>Metres people walk to get from this spot to the door across the road, by way of the nearest crosswalk. 0 on quiet streets, which they cross anywhere.</summary>
    public static float WayAcross(RoadEdge e, float s) => WayAcross(e, s, ToCrossing(e, e.A), ToCrossing(e, e.B));
    static float WayAcross(RoadEdge e, float s, float a, float b) { if (e.T.Kind == RoadKind.Street || e.T.IsPath || !e.T.HasWalk) return 0; float d = Math.Min(s + a, e.Length - s + b); if (e.Cross.Length == 0) return 2 * d; float light = Pushed(e).walk * 1.3f; /* the wait there, as metres of walking */ foreach (float c in e.Cross) d = Math.Min(d, MathF.Abs(c - s) + light / 2); return 2 * d; }
    /// <summary>What crossing costs on average along a whole road, for trips between its two sides. Half of all doors are on the other side.</summary>
    static float Crossing(RoadEdge e) { if (e.T.Kind == RoadKind.Street || e.T.IsPath || !e.T.HasWalk) return 0; float a = ToCrossing(e, e.A), b = ToCrossing(e, e.B), sum = 0; for (int i = 0; i < 12; i++) sum += WayAcross(e, e.Length * (i + 0.5f) / 12, a, b); return sum / 24; }
    static IEnumerable<Leg> Arms(RoadNode n) => n.Legs.Where(l => l.CanArrive && l.E.T.CanPocket);
    public double PocketCost(RoadNode n) => Arms(n).Count() * 380000.0 * Here.Build * Prices;
    /// <summary>Gives every arm its own left-turn lane where the parking lane used to be, or takes them away again.</summary>
    public string SetPockets(RoadNode n, bool on)
    {
        var arms = Arms(n).ToArray(); if (arms.Length == 0) return "These roads have no room for a turn lane"; double cost = on ? PocketCost(n) : 0; if (Purse < cost) return "Not enough money"; if (on && arms.All(l => l.E.Length - l.E.CutA - l.E.CutB < Lanes.PocketLength + Lanes.Taper + 6)) return "The blocks here are too short for turn lanes";
        var u = Begin("upgrade", new Rect2(n.P, Vector2.Zero).Grow(120)); Spend(u, cost); foreach (var l in arms) { var o = l.AtStart ? RoadOpt.TurnA : RoadOpt.TurnB; Net.SetOpt(l.E, on ? l.E.Opt | o : l.E.Opt & ~o); if (n.Links.Length > 0) n.Links = n.Links.Where(k => k.From != l.E.Id).ToArray(); /* other lanes than before: they start over */ } Net.Commit(); return null;
    }

    // ------------------------------------------------------------ tracks

    /// <summary>Railways and subways: a network of their own. Railways cross the roads on the level or on bridges, subways run far below everything and meet nothing but each other.</summary>
    public readonly RoadNetwork Rail = new(); public readonly RoadPlanner RailPlanner; public int RailVersion;

    public List<RoadEdge> BuildTrack(RoadPlan plan)
    {
        if (!plan.Ok || Purse < plan.Cost) return null; var u = Begin("rail", PlanBounds(plan)); Spend(u, plan.Cost); foreach (var b in HitBy(plan)) { u.Removed.Add(b); Unregister(b); }
        var made = RailPlanner.Build(plan); AfterTracks(made, u); return made;
    }
    void AfterTracks(List<RoadEdge> made, UndoStep u)
    {
        if (made.All(e => e.T.IsSubway)) return; /* nothing on the surface notices a tunnel */ var all = new HashSet<RoadEdge>(); foreach (var e in made) { var now = Rail.Edges.ContainsKey(e.Id) ? e : Rail.Nearest(e.C.At(e.Length / 2), 1.5f, out _, x => x.T == e.T); if (now != null && now.T.Kind == RoadKind.Rail) all.Add(now); }
        if (all.Count > 0) { var rect = RoadPlanner.Conform(Hf, Rail, all, u?.Heights, Net); HoldLots(rect, u); if (rect.Size.X > 0) Hf.NotifyChanged(rect); }
        foreach (var e in made) { var gone = Trees.RemoveWhere(e.C.Bounds(e.T.Half + 3), t => { e.C.Closest(new Vector2(t.X, t.Z), out float d); return d < e.T.Half + 1.5f; }); u?.Trees.AddRange(gone); }
    }
    /// <summary>Half the length of a subway platform. It is longer than the lot above it and reaches out under the neighbors.</summary>
    public const float Platform = 34;
    /// <summary>Every station brings the piece of track or tunnel that runs through it, ready to be joined at both ends.</summary>
    void LayStationTrack(Building b, RoadKind kind)
    {
        var dir = (b.Ground[1] - b.Ground[0]).Normalized(); var mid = TrackPoint(b); bool deep = kind == RoadKind.Subway; float half = deep ? Platform : b.Ground[0].DistanceTo(b.Ground[1]) / 2; var c = Curve2.Line(mid - dir * half, mid + dir * half); float y = deep ? RailPlanner.PlatformY(c, b.Y) : b.Y + 0.02f; if (deep && TunnelAt(mid, dir) != null) return; int n = RoadNetwork.ProfileCount(c.Length); var ys = new float[n]; Array.Fill(ys, y);
        Rail.AddEdge(Rail.AddNode(c.A, y), Rail.AddNode(c.B, y), RoadType.Of(kind), c, ys, new bool[n], System.Text.RegularExpressions.Regex.Replace(b.Name ?? "Harbor", @"\s*(train|subway)?\s*station$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase) + (deep ? " Subway" : " Line")); if (b.Civic.CrossX is { } cx) { var q = CrossPoint(b, cx); float back = b.Ground[0].DistanceTo(b.Ground[3]) / 2, up = y + CrossRise; var c2 = Curve2.Line(q - b.Front * back, q + b.Front * back); int n2 = RoadNetwork.ProfileCount(c2.Length); var y2 = new float[n2]; Array.Fill(y2, up); var br = new bool[n2]; Array.Fill(br, true); Rail.AddEdge(Rail.AddNode(c2.A, up), Rail.AddNode(c2.B, up), RoadType.Of(kind), c2, y2, br, "Crosstown Line"); } Rail.Commit();
    }
    /// <summary>The tunnel that already runs along where a platform would be. A new station there opens on that line and digs nothing.</summary>
    RoadEdge TunnelAt(Vector2 mid, Vector2 dir) => Rail.Nearest(mid, 12, out float s, e => e.T.IsSubway) is { } t && MathF.Abs(t.C.Dir(s).Dot(dir)) > 0.94f ? t : null;
    /// <summary>Whether another tunnel lies where the platform of a new subway station has to go.</summary>
    bool TunnelInTheWay(Placement pl)
    {
        var dir = (pl.Quad[1] - pl.Quad[0]).Normalized(); var mid = (pl.Quad[0] + pl.Quad[2]) / 2; var gone = pl.From != null ? OwnPlatform(pl.From) : null; if (TunnelAt(mid, dir) is { } on && on != gone) return false;
        var c = Curve2.Line(mid - dir * Platform, mid + dir * Platform); float y = RailPlanner.PlatformY(c, pl.Y); foreach (var e in Rail.EdgesIn(c.Bounds(12))) if (e.T.IsSubway && e != gone) for (float s = 0; s <= c.Length; s += 4) { float q = e.C.Closest(c.At(s), out float d); if (d < 2 * e.T.Half - 0.5f && MathF.Abs(e.HeightAt(q) - y) < RoadPlanner.Under - 0.6f) return true; } return false;
    }
    /// <summary>Where the platform of a new subway station will lie: its middle line and its height. Null when it opens on a tunnel that is already there.</summary>
    public (Curve2 c, float y)? PlatformOf(Placement pl) { var dir = (pl.Quad[1] - pl.Quad[0]).Normalized(); var mid = (pl.Quad[0] + pl.Quad[2]) / 2; if (TunnelAt(mid, dir) != null) return null; var c = Curve2.Line(mid - dir * Platform, mid + dir * Platform); return (c, RailPlanner.PlatformY(c, pl.Y)); }
    /// <summary>The platform a subway station brought along, as long as nobody has joined a tunnel to it. It goes when the station goes.</summary>
    RoadEdge OwnPlatform(Building b) => b.Civic?.Stop == RoadKind.Subway && Rail.Nearest(TrackPoint(b), 12, out _, e => e.T.IsSubway) is { } t && t.Length < 2 * Platform + 1 && t.A.Edges.Count == 1 && t.B.Edges.Count == 1 ? t : null;
    /// <summary>How far the upper track of a transfer station lies above the lower one.</summary>
    public const float CrossRise = Lot.HighBed;
    public double TrackClearCost(RoadEdge e) => e.Length * 900 * Here.Build;
    public void BulldozeTrack(RoadEdge e) { var u = Begin("bulldoze", e.C.Bounds(60)); Spend(u, TrackClearCost(e)); Rail.Remove(e); Rail.Commit(); }

    /// <summary>One place where a track crosses a road on the level.</summary>
    public sealed class LevelCrossing { public RoadEdge Track, Road; /* others that cross at the same spot, where tracks join */ public List<RoadEdge> More; public bool Has(RoadEdge t) => t == Track || More != null && More.Contains(t); public float TrackS, S; public Vector2 P; public float Y; /* 0 open, 1 closed */ public float Gate; public bool Train; /* half as wide as the trains need it, along the road: more where the track crosses at an angle */ public float Half = 3.9f; public float Before => Math.Max(7.5f, Half + 2.5f); public float Behind => Half + 1; }
    /// <summary>Counts up whenever the list of level crossings was made anew.</summary>
    public int CrossingsVersion { get; private set; } readonly List<LevelCrossing> _level = new(); (int, int) _levelFor = (-1, -1);
    public List<LevelCrossing> Crossings
    {
        get
        {
            if (_levelFor == (RoadsVersion, RailVersion)) return _level; if (_levelFor.Item2 == RailVersion && (Rail.Edges.Count == 0 || !Touched(_levelFor.Item1, e => _level.Exists(x => x.Road == e) || Rail.EdgesIn(e.C.Bounds(12)).Any(t => t.T.Kind == RoadKind.Rail)))) { _levelFor = (RoadsVersion, RailVersion); return _level; } CrossingsVersion++; _levelFor = (RoadsVersion, RailVersion); _level.Clear(); var hits = new List<(float, float)>();
            foreach (var t in Rail.Edges.Values) if (t.T.Kind == RoadKind.Rail) foreach (var e in Net.EdgesIn(t.C.Bounds(2)))
            {
                hits.Clear(); Curve2.Intersect(t.C, e.C, hits); foreach (var (ts, s) in hits) if (MathF.Abs(t.HeightAt(ts) - e.HeightAt(s)) < 2.5f) if (_level.Find(x => x.Road == e && MathF.Abs(x.S - s) < 4) is { } same) { if (!same.Has(t)) (same.More ??= new()).Add(t); } else _level.Add(new LevelCrossing { Track = t, Road = e, TrackS = ts, S = s, P = e.C.At(s), Y = e.HeightAt(s), Half = 3.9f / Math.Max(0.4f, MathF.Abs(t.C.Dir(ts).Cross(e.C.Dir(s)))) });
            }
            return _level;
        }
    }

    // ------------------------------------------------------------ keeping lots level

    /// <summary>
    /// In cities built before this was put right some roads sank a little below the ground they were built on, and it showed as a bare strip across the asphalt.
    /// Puts the ground back under them. Returns how many roads needed it.
    /// </summary>
    internal bool Sunk(RoadEdge e) { if (e.T.IsSubway) return false; bool off = false; for (float s = 0; s <= e.Length && !off; s += 3) { if (e.BridgeAt(s) || Rail.Edges.Count > 0 && Rail.Nearest(e.C.At(s), 12, out _, x => !x.T.IsSubway) != null) continue; float y = e.HeightAt(s); foreach (float x in new[] { -e.T.Asphalt * 0.8f, 0, e.T.Asphalt * 0.8f }) { var p = e.C.Offset(s, x); if (Hf.Sample(p.X, p.Y) > y - 0.08f) off = true; } } return off; }
    internal int FitGround()
    {
        var bad = new List<RoadEdge>(); foreach (var e in Net.Edges.Values) if (Sunk(e)) bad.Add(e);
        foreach (var e in bad)
        {
            var g = e.C.Bounds(e.Side + 4); for (int z = Math.Max(0, (int)(g.Position.Y / 4)); z <= Math.Min(W.HN - 1, (int)(g.End.Y / 4) + 1); z++) for (int x = Math.Max(0, (int)(g.Position.X / 4)); x <= Math.Min(W.HN - 1, (int)(g.End.X / 4) + 1); x++)
            {
                var p = new Vector2(x * 4, z * 4); RoadEdge best = null; float bd = 2.9f, at = 0; foreach (var f in Net.EdgesIn(new Rect2(p, Vector2.Zero).Grow(3))) { if (f.T.IsSubway) continue; float s = f.C.Closest(p, out float d); if (f.BridgeAt(s)) continue; d -= f.Side; if (d < bd) { bd = d; best = f; at = s; } }
                if (best != null && bad.Contains(best)) Hf.H[z * W.HN + x] = Math.Min(best.HeightAt(at) - 0.2f, RoadTop(p)); // a lower road beside it must stay clear, too
            }
        }
        return bad.Count;
    }

    /// <summary>New roads reshape the land around them. Whatever already stands there keeps its own level ground, or lawns and parked cars would sink into it.</summary>
    void HoldLots(Rect2I r, UndoStep u)
    {
        if (r.Size.X <= 0) return; var box = new Rect2(r.Position.X * W.HStep, r.Position.Y * W.HStep, r.Size.X * W.HStep, r.Size.Y * W.HStep); int x0 = r.Position.X, z0 = r.Position.Y, x1 = r.End.X - 1, z1 = r.End.Y - 1;
        foreach (var b in BuildingsIn(box))
        {
            var g = b.Box.Grow(12); bool afloat = Special.Of(b.Look) is { Water: true }; /* a ship: the sea stays under it */ for (int z = Math.Max(z0, (int)(g.Position.Y / 4)); z <= Math.Min(z1, (int)(g.End.Y / 4) + 1); z++) for (int x = Math.Max(x0, (int)(g.Position.X / 4)); x <= Math.Min(x1, (int)(g.End.X / 4) + 1); x++)
            {
                var p = new Vector2(x * 4, z * 4); float d = DistOut(b.Ground, p); if (d > 10) continue; float y = Terraces.Under(b, p); int i = z * W.HN + x; float h = Hf.H[i]; if (d < 2.9f) { if (afloat && h <= y || UnderRoad(p)) continue; Hf.H[i] = Math.Min(y, RoadTop(p)); } else { float room = (d - 2.9f) * 0.55f; if (h > y + room && !UnderRoad(p)) Hf.H[i] = y + room; }
            }
        }
        UnderLots(r); bool UnderRoad(Vector2 p) { foreach (var net in new[] { Net, Rail }) foreach (var e in net.EdgesIn(new Rect2(p, Vector2.Zero).Grow(2))) { if (e.T.IsSubway) continue; float s = e.C.Closest(p, out float d); if (d < e.Side + 2.9f && !e.BridgeAt(s)) return true; } return false; }
    }
}
