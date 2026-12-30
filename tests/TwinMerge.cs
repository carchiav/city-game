using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>A two-lane road that joins a highway: both lanes run on beside it and end one after the other. --part rules (lengths, lanes, undo, taking it away), --part cars (--main Highway|HighwayNarrow|HighwayWide, --link 1200 and --through 2400 cars an hour, --off 1: as it was), --part look --out folder, --part deck (high up on a slope: heights, walls, paint and lane widths), --deck 1 (cars and pictures up there)</summary>
public partial class TwinMerge : Node3D
{
    int _bad; City _c; void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); } static float Num(string k, string d) => float.Parse(ShotRig.Arg(k, d), System.Globalization.CultureInfo.InvariantCulture);
    static Vector2 P(float x, float z) => new(4096 + x, 4096 + z);
    /// <summary>How high above the land everything is built, and land that rises along the highway and falls away to the side the two lanes come from.</summary>
    float _up; static City Hill() { var c = Checks.Flat(); for (int z = 0; z < W.HN; z++) for (int x = 0; x < W.HN; x++) c.Hf.H[z * W.HN + x] = 45 + 0.035f * Math.Clamp(x * 4f - 4096, -900, 1500) - 0.05f * Math.Clamp(z * 4f - 4096, -100, 200); c.Prepare(); return c; }
    RoadEdge[] Lay(RoadKind k, List<Curve2> way, Vector2? to = null) { var p = _c.Planner.Plan(way, RoadType.Of(k), _up, _up, null, to); if (!p.Ok || _c.BuildRoad(p) is not { } made) { Check($"{k} is built", false, p.Error); return Array.Empty<RoadEdge>(); } return made.ToArray(); }
    public override async void _Ready() { City.OldKnots = ShotRig.Arg("knots", "0") == "1"; try { switch (ShotRig.Arg("part", "rules")) { case "cars": await Cars(false); break; case "look": await Cars(true); break; case "city": Old(); break; case "deck": Deck(); break; default: Rules(); break; } } catch (Exception e) { Check("ran to the end", false, e.ToString()); } GD.Print(_bad == 0 ? "TWIN GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }

    /// <summary>A highway going east, and two lanes that come in from the south in a long bend and join it at x = 0, first to its middle as the road tool does it.</summary>
    (RoadNode n, RoadEdge link) Make(RoadKind main, float z, float after = 1500)
    {
        Lay(main, new() { Curve2.Line(P(-900, z), P(after, z)) }); var at = P(0, z); var main0 = new PathMaker.Main(new Vector2(1, 0), 0, RoadType.Of(main).Asphalt + RoadType.Of(RoadKind.HighwayNarrow).Asphalt + 1.4f, 1, at);
        Lay(RoadKind.HighwayNarrow, PathMaker.Slip(P(-330, z + 150), null, null, at, new Vector2(1, 0), main0), at); var n = _c.Net.NearestNode(at, 3, x => x.Legs.Length > 2); return (n, n?.Edges.FirstOrDefault(e => TwinLane.Is(n, e)));
    }
    string All() => string.Join(";", _c.Net.Edges.Values.OrderBy(e => e.Id).Select(e => $"{e.Id},{e.A.Id},{e.B.Id},{e.T.Kind},{e.Length:0.00},{(int)e.Opt},{e.Tapers}")) + string.Join(";", _c.Net.Nodes.Values.OrderBy(n => n.Id).SelectMany(n => n.Links));
    /// <summary>The highway behind the junction, piece by piece.</summary>
    string Along(float z) => string.Join(", ", _c.Net.Edges.Values.Where(e => e.T.TakesMergeLane && MathF.Abs(e.A.P.Y - 4096 - z) < 1 && MathF.Abs(e.B.P.Y - 4096 - z) < 1).OrderBy(e => e.A.P.X).Select(e => $"{e.A.P.X - 4096:0}..{e.B.P.X - 4096:0} {e.T.Fwd}{(e.Merge(0) ? "+1" : "")}"));

    void Rules()
    {
        _c = Checks.Flat(); _c.Free = true; float z = -1800; void One(RoadKind k, float after, string want)
        {
            z += 500; var (n, link) = Make(k, z, after); if (link == null) { Check($"two lanes join a {k}", false, $"{n?.Edges.Count} roads"); return; } string was = All(); string Kinds() => string.Join(" ", Along(z).Split(", ").Select(x => x.Split(' ')[1]).Distinct()); string first = Kinds(); var why = _c.SetMergeLane(n, link, MergeLane.Auto); string now = Along(z); Check($"two lanes onto a {k} with {after} m behind", want == "" ? why != null && All() == was : now == want, $"{now} {why}"); if (want == "") return;
            string built = All(); link = n.Edges.First(e => TwinLane.Is(n, e)); int leg = Array.FindIndex(n.Legs, l => l.E == link); var on = LaneRules.Of(n, leg).ToList(); Check("   each has a lane to itself", on.Count == 2 && (k == RoadKind.HighwayWide || on.All(l => LaneRules.Alone(n, leg, Array.FindIndex(n.Legs, q => q.E.Id == l.To), l.Into))), string.Join(" ", on.Select(l => $"{l.Lane}>{l.Into}"))); Check("   it ends beside the highway, not in its middle", link.C.B.DistanceTo(n.P) > 4, $"{link.C.B.DistanceTo(n.P):0.0} m");
            foreach (var j in _c.Net.Nodes.Values.Where(j => j.Legs.Length == 2 && MathF.Abs(j.P.Y - 4096 - z) < 1 && j.Legs[0].E.T != j.Legs[1].E.T)) Check($"   the lane closes slowly at {j.P.X - 4096:0}", RoadBlend.Of(j) != null, $"over {j.Legs.Sum(l => l.Cut):0} m");
            Check("   a second time changes nothing", _c.SetMergeLane(n, link, MergeLane.Auto) == null && All() == built); MergeLane.Tidy(_c.Net); Check("   tidying up leaves it alone", All() == built); _c.Undo(); Check("   undo brings back what was there", All() == was); _c.SetMergeLane(n = _c.Net.NearestNode(n.P, 1), n.Edges.First(e => TwinLane.Is(n, e)), MergeLane.Auto); _c.SetMergeLane(n, n.Edges.First(e => TwinLane.Is(n, e)), 0); Check("   taking it away leaves the highway as it was", Kinds() == first, Along(z));
        }
        One(RoadKind.Highway, 1500, "-900..0 3, 0..350 4+1, 350..700 4, 700..1500 3"); One(RoadKind.HighwayNarrow, 1500, "-900..0 2, 0..350 3+1, 350..700 3, 700..1500 2"); One(RoadKind.HighwayWide, 1500, Parting.Old ? "-900..0 4, 0..350 4+1, 350..1500 4" : "-900..0 4, 0..350 5+1, 350..700 5, 700..1500 4"); /* since there are highways with five lanes */ One(RoadKind.Highway, 500, "-900..0 3, 0..220 4+1, 220..440 4, 440..500 3"); One(RoadKind.Highway, 250, "");
    }

    /// <summary>The same join high up on a slope: both decks level with each other as long as they touch, no wall on anybody's asphalt or paint, and both lanes at full width all the way through.</summary>
    void Deck()
    {
        foreach (var k in new[] { RoadKind.HighwayNarrow, RoadKind.Highway, RoadKind.HighwayWide })
        {
            _c = Hill(); _c.Free = true; _up = 8; var (n, link) = Make(k, 0); if (link == null) { Check($"two lanes join a raised {k}", false, $"{n?.Edges.Count} roads"); continue; } Shape(n, $"{k}, as built"); var why = _c.SetMergeLane(n, link, MergeLane.Auto); Check($"{k}: both lanes get their own", why == null, $"{Along(0)} {why}"); if (why != null) continue; Shape(n, $"{k}, with lanes");
            int leg = Array.FindIndex(n.Legs, l => TwinLane.Is(n, l.E)); var on = LaneRules.Of(n, leg).ToList(); Check("   two lanes lead into two", on.Count == 2 && on.Select(l => l.Into).Distinct().Count() == 2, string.Join(" ", on.Select(l => $"{l.Lane}>{l.Into}")));
            var mid = LanePaint.Lines(n).SelectMany(l => l.Of).Distinct().Where(l => l.I == leg).OrderBy(l => l.A).ToList(); float near = 99; if (mid.Count == 2) for (int q = 0; q < mid[0].Mid.Length; q++) near = Math.Min(near, mid[0].Mid[q].DistanceTo(mid[1].Mid[q])); Check("   and never squeeze together", mid.Count == 2 && near > 3, $"{near:0.0} m between their middles");
        }
    }
    void Shape(RoadNode n, string name)
    {
        var link = n.Legs.First(l => TwinLane.Is(n, l.E)); var main = n.Legs.First(l => l.CanArrive && l.E != link.E); Check($"{name}: it stands on a bridge", link.E.BridgeAt(link.E.Length - link.Cut - 1) && main.E.BridgeAt(main.E.Length - main.Cut - 1), $"cut {link.Cut:0} and {main.Cut:0} m");
        float off = 0, at = 0; int seen = 0; for (float s = 0; s < link.E.Length; s += 1) { var p = link.At(s); float q = main.E.C.Closest(p, out float d); if (d - main.E.T.Asphalt - link.E.T.Asphalt > 1.5f) break; seen++; float up = MathF.Abs(main.E.HeightAt(q) - link.Y(s)); if (up > off) { off = up; at = s; } } Check("   the two decks are level while they touch", seen > 20 && off < 0.4f, $"{off:0.00} m apart at {at:0} of {seen} m");
        // Walls of either road that stand on the other one, and walls close to the lines that are painted in the junction.
        int on = 0; var walls = new List<Vector2>(); foreach (var (a, b) in new[] { (link, main), (main, link) })
        {
            var open = RoadMesher.Openings(a.E); for (float s = a.E.CutA; s <= a.E.Length - a.E.CutB; s += 0.5f) for (int sd = -1; sd <= 1; sd += 2) { if (open != null && open.Any(o => o.side == sd && s > o.a - 0.05f && s < o.b + 0.05f)) continue; var p = a.E.C.Offset(s, (a.E.T.Asphalt + 0.22f + a.E.Extra(s, sd)) * sd); float q = b.E.C.Closest(p, out float d); if (q > 0.02f && q < b.E.Length - 0.02f && d < b.E.T.Asphalt && MathF.Abs(b.E.HeightAt(q) - a.E.HeightAt(s)) < RoadPlanner.ClearHeight) on++; if (p.DistanceTo(n.P) < 200) walls.Add(p); }
        }
        Check("   no wall stands on the other road", on == 0, $"{on * 0.5f:0} m of it"); float close = 99; foreach (var l in LanePaint.Lines(n)) for (int q = 0; q < l.S.Length; q++) if (l.S[q] != LanePaint.Style.None) { var p = new Vector2(l.P[q].X, l.P[q].Z); foreach (var w in walls) close = Math.Min(close, w.DistanceTo(p)); } Check("   no wall comes near the painted lanes", walls.Count > 0 && close > 0.8f, $"{close:0.0} m");
    }

    /// <summary>Every place in a saved city where two lanes join a highway: can they get lanes of their own?</summary>
    void Old()
    {
        _c = SaveGame.Load(ShotRig.Arg("city")); _c.Free = true; int k = 0; foreach (var at in _c.Net.Nodes.Values.Where(n => n.Edges.Any(e => TwinLane.Is(n, e))).Select(n => n.P).ToList()) { k++; var n = _c.Net.NearestNode(at, 1); var link = n.Edges.First(e => TwinLane.Is(n, e)); string was = All(); var why = _c.SetMergeLane(n, link, MergeLane.Auto); float got = why == null ? MergeLane.Length(n, n.Edges.First(e => TwinLane.Is(n, e))) : 0; string near = _c.Net.EdgesIn(new Rect2(at, Vector2.Zero).Grow(60)).Where(e => !e.T.Fast).Select(e => e.Name).FirstOrDefault(); GD.Print($"      at {at.Round()} near {near}: {(why ?? $"{got:0} m each")}"); if (why == null) { _c.Undo(); Check("   undo", All() == was); } } GD.Print($"      {k} places"); foreach (var e in _c.Net.Edges.Values.Where(e => e.T.OneWay && e.T.Fwd == 2 && e.B.Edges.Count > 2 && e.B.Edges.Any(x => x != e && x.T.TakesMergeLane && x.T.OneWay))) GD.Print($"      two lanes ({e.T.Kind}) end at {e.B.P.Round()}, {e.B.Shape}: {string.Join(", ", e.B.Legs.Select(l => $"{l.E.T.Kind} {(l.AtStart ? "out" : "in")} {l.Dir(0)}"))}");
    }
    async Task Cars(bool look)
    {
        SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); Engine.MaxFps = 60; bool deck = ShotRig.Arg("deck", "0") == "1"; if (deck) _up = 8; Game.TestCity = () => deck ? Hill() : Checks.Flat(); var g = new Game(); AddChild(g); while (g.Life == null || g.Busy) await Frame(); _c = g.City; _c.Free = true; while (_c.Current is { } m) { _c.Answer(m, 0); await Frame(); } g.HoldHour = 11; Gfx.Set((GfxPreset)3);
        var kind = Enum.Parse<RoadKind>(ShotRig.Arg("main", "Highway")); var (n, link) = Make(kind, 0); var why = ShotRig.Arg("off") == "1" ? null : _c.SetMergeLane(n, link, MergeLane.Auto); _c.Net.Commit(); GD.Print($"      {Along(0)} {why}"); var house = _c.PlaceFree(Look.ApartmentSlab, 5, 2, 7, P(-1500, 1500), 0, 4, 4, false); house.State = BuildState.Active; house.Occupancy = 1; for (int i = 0; i < 4; i++) await Frame();
        Building By(Vector2 p) { var e = _c.Net.Nearest(p, 14, out float s); return new() { Id = -7, Spec = new BuildingSpec(Look.House, 2, 3, 1, 1, 1), Edge = e, EdgeS = s }; } Trip Way(Vector2 a, Vector2 b) { var r = _c.Route(By(a), By(b), Mode.Car, Purpose.Work, false); return new Trip { Wealth = 2, Mode = Mode.Car, Purpose = Purpose.Work, Weight = 1, Edges = r.Edges, Dirs = r.Dirs, Meters = r.Meters, Seconds = r.Seconds }; }
        var ways = new[] { (n: "from the two lanes", t: Way(P(-325, 148), P(1480, 0)), h: Num("link", "1200")), (n: "on the highway", t: Way(P(-880, 0), P(1480, 0)), h: Num("through", "2400")) };
        g.Life.Empty = true; g.Life.Clear(); g.Rig.Focus = new Vector3(4096 + 230, 14, 4096 + 20); g.Rig.Dist = 620; g.Rig.Pitch = 1.1f; g.Rig.Yaw = 0; g.Rig.Jump(); _c.Paused = false; _c.Speed = look ? 1 : 3; var next = new double[2]; double now = 0, secs = Num("secs", look ? "60" : "200"); int told = 0, turn = 0, touch = 0, in0 = 0; var on = new Dictionary<Car, (int k, double from, double stood, float slow)>(); var done = new List<(int k, double took, double stood, float slow)>(); var near = new HashSet<(Car, Car)>();
        while (now < secs)
        {
            await Frame(); while (_c.Current is { } m) _c.Answer(m, 0); float dt = g.Life.Moved; if (dt <= 0) continue; now += dt; for (int k = 0; k < 2; k++) if (now > next[k] && (look || now < secs - 90)) { var v = g.Life.Put(People.Of(_c, house, turn++ % 60), ways[k].t, turn % 12 == 0 ? VehicleKind.BoxTruck : VehicleKind.Sedan, 0, 14); if (v != null) { in0++; v.V = 18; on[v] = (k, now, 0, 99); next[k] = Math.Max(next[k] + 3600 / ways[k].h, now - 6); } }
            foreach (var (v, q) in on.ToArray()) { if (v.Gone || v.I == v.T.Edges.Length - 1 && v.Pos.X > 4096 + 1300) { on.Remove(v); done.Add((q.k, now - q.from, q.stood, q.slow)); continue; } if (v.V < 0.5f && q.stood == 0 && now - q.from > 1 && told++ < 10) GD.Print($"      stands at {v.Pos.X - 4096:0}, z {v.Pos.Z - 4096:0}: {ways[q.k].n}, {v.Kind}, lane {v.Lane} wants {v.Want}, for {v.For}, why {v.Why}, {(v.Crossing ? "in the junction" : "")} behind {(v.By == null ? "nobody" : $"{ways[on.GetValueOrDefault(v.By).k].n} at {v.By.Pos.X - 4096:0} lane {v.By.Lane}")}"); on[v] = (q.k, q.from, q.stood + (v.V < 0.5f ? dt : 0), now - q.from > 6 ? Math.Min(q.slow, v.V) : q.slow); }
            var l = on.Keys.Where(v => !v.Gone && v.Pos.X > 4096 - 60 && v.Pos.X < 4096 + 900).ToList(); for (int i = 0; i < l.Count; i++) for (int j = i + 1; j < l.Count; j++) { var d = l[j].Pos - l[i].Pos; if (MathF.Abs(d.X) < (l[i].Len + l[j].Len) * 0.5f - 0.3f && MathF.Abs(d.Z) < 1.5f && near.Add((l[i], l[j]))) { touch++; if (touch < 9) GD.Print($"      touch at {l[i].Pos.X - 4096:0}: {string.Join(" and ", new[] { l[i], l[j] }.Select(v => $"{ways[on[v].k].n}, lane {v.Lane} wants {v.Want}, {v.V:0} m/s, z {v.Pos.Z - 4096:0.0}{(v.Crossing ? " in the junction" : "")}"))}"); } }
            if (look && now > secs - 0.1) break;
        }
        if (look) { string to = ShotRig.Arg("out", "."); System.IO.Directory.CreateDirectory(to); foreach (var (name, x, d) in new[] { ("whole", 330f, 900f), ("join", 60f, 210f), ("nose", -65f, 110f), ("first", 350f, 230f), ("second", 700f, 230f) }) { g.Rig.Focus = new Vector3(4096 + x, deck ? n.Y : 14, 4096 + 8); g.Rig.Dist = d; g.Rig.Pitch = name == "nose" ? 0.85f : 1.25f; g.Rig.Yaw = name == "nose" ? -MathF.PI / 2 : 0; g.Rig.Jump(); for (int i = 0; i < 40; i++) await Frame(); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng($"{to}/{name}.png"); } return; }
        for (int k = 0; k < 2; k++) { var l = done.Where(x => x.k == k).ToList(); if (l.Count == 0) { Check($"cars {ways[k].n} get through", false, "none"); continue; } var slow = l.Select(x => x.slow).OrderBy(x => x).ToList(); Check($"cars {ways[k].n} never stand", l.All(x => x.stood < 3), $"{l.Count} cars, {l.Average(x => x.took):0} s each, slowest {slow[0]:0.0} m/s, a tenth under {slow[slow.Count / 10]:0.0}, half under {slow[slow.Count / 2]:0.0}; {l.Count(x => x.stood >= 3)} stood"); }
        Check("all cars get through", on.Count <= in0 * 0.02f, $"{on.Count} of {in0} are still on the way"); Check("cars keep apart", touch == 0, $"{touch}");
    }
}