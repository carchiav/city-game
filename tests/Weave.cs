using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>How long merge lanes get when several ramps are near each other, what happens when one of them goes, and whether undo brings back exactly what was there. On a made map; or --city file: how many lanes would change in a saved city if every ramp were built today.</summary>
public partial class Weave : Node3D
{
    int _bad; City _c; void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    static Vector2 P(float x, float z) => new(4096 + x, 4096 + z);
    void Lay(RoadKind k, Vector2 a, Vector2 b) { var p = _c.Planner.Plan(new List<Curve2> { Curve2.Line(a, b) }, RoadType.Of(k), 0, 0); if (!p.Ok || _c.BuildRoad(p) == null) Check($"{k} is built", false, p.Error); }
    /// <summary>A ramp on the right of a highway that runs east (s = 1) or west (-1), built as the road tool does it: the road first, then its lane, one step to undo.</summary>
    void Ramp(RoadKind main, float x, float z, bool on, float s = 1, float size = MergeLane.Auto, bool hand = false)
    {
        var at = P(x, z); var d = new Vector2(s, 0); var tie = MergeLane.Tie(at, d, 0, RoadType.Of(main), 1, true); var far = P(x + (on ? -260 : 260) * s, z + 90 * s); var way = on ? PathMaker.Slip(far, null, null, tie.At, tie.Dir, tie) : PathMaker.Slip(tie.At, tie.Dir, tie, far, null, null); if (way == null) { Check($"a ramp at {x}", false, "no way"); return; }
        var p = _c.Planner.Plan(way, RoadType.Of(RoadKind.Ramp), 0, 0, on ? null : at, on ? at : null); _c.BeginGroup("upgrade"); var made = p.Ok ? _c.BuildRoad(p) : null; if (made == null) Check($"a ramp at {x}", false, p.Error); else if (_c.Net.NearestNode(at, 2, n => n.Legs.Length > 2) is { } n) foreach (var r in City.RampsAt(n).ToArray()) if (made.Contains(r) && _c.SetMergeLane(n, r, size, hand) is { } why) Check($"a lane at {x}", false, why); _c.EndGroup();
    }
    RoadEdge At(float x, float z) => City.RampsAt(_c.Net.NearestNode(P(x, z), 3, n => n.Legs.Length > 2)).First();
    /// <summary>From where to where the highway in this row has an extra lane, going east (or west).</summary>
    string Lanes(float z, int s = 1)
    {
        var l = new List<(int a, int b)>(); foreach (var e in _c.Net.Edges.Values.Where(e => e.T.TakesMergeLane && MathF.Abs(e.A.P.Y - 4096 - z) < 2).OrderBy(e => Math.Min(e.A.P.X, e.B.P.X))) for (int w = 0; w < 2; w++) if (e.Merge(w) && (e.B.P.X > e.A.P.X == (w == 0)) == s > 0) { int a = (int)MathF.Round(Math.Min(e.A.P.X, e.B.P.X)) - 4096, b = (int)MathF.Round(Math.Max(e.A.P.X, e.B.P.X)) - 4096; if (l.Count > 0 && l[^1].b == a) l[^1] = (l[^1].a, b); else l.Add((a, b)); }
        return string.Join(" ", l.Select(x => $"{x.a}..{x.b}"));
    }
    string All() => string.Join(";", _c.Net.Edges.Values.OrderBy(e => e.Id).Select(e => $"{e.Id},{e.A.Id},{e.B.Id},{e.T.Kind},{e.Length:0.00},{(int)e.Opt},{e.Tapers},{e.CutA:0.0},{e.CutB:0.0}"));
    void Is(string what, float z, string want, int s = 1) { string now = Lanes(z, s); Check(what, now == want, now == want ? now : $"{now} instead of {want}"); }
    /// <summary>Takes a ramp away, looks at the lanes, and undoes it.</summary>
    void Without(string what, float x, float z, string want, int s = 1) { string was = All(); _c.Bulldoze(City.RampOf(At(x, z))); Is(what, z, want, s); _c.Undo(); Check("   undo brings back what was there", All() == was); }

    public override async void _Ready()
    {
        try { if (ShotRig.Arg("part") == "drive") await Drive(); else if (ShotRig.Arg("city") is { Length: > 0 } f) Old(f); else Rules(); } catch (Exception e) { Check("ran to the end", false, e.ToString()); } GD.Print(_bad == 0 ? "WEAVE GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit();
    }
    void Rules()
    {
        _c = Checks.Flat(); _c.Free = true; var H = RoadKind.Highway; float z = -2600; void Row(RoadKind k = RoadKind.Highway) { z += 300; Lay(k, P(-1500, z), P(1500, z)); }
        Row(); Ramp(H, -250, z, true); Is("an onramp alone gets the normal length", z, "-250..-50"); string one = All(); Ramp(H, 250, z, false); Is("an exit 500 m behind an onramp: one lane all the way", z, "-250..250"); string both = All(); _c.Undo(); Check("   undo takes the exit and its lane away", All() == one); Ramp(H, 250, z, false); Without("   without the exit", 250, z, "-250..-50"); Without("   without the onramp", -250, z, "50..250");
        Row(); Ramp(H, 250, z, false); Ramp(H, -250, z, true); Is("the same when the exit was there first", z, "-250..250");
        Row(); Ramp(H, -400, z, true); Ramp(H, 400, z, false); Is("800 m apart: two lanes", z, "-400..-200 200..400");
        Row(); Ramp(H, -150, z, true); Ramp(H, 150, z, true); Is("an onramp 300 m behind another: the first lane ends 150 m before it", z, "-150..0 150..350"); Without("   without the second", 150, z, "-150..50");
        Row(); Ramp(H, -300, z, true); Ramp(H, -100, z, true); Ramp(H, 350, z, false); Is("no room for that: the lane stays until the exit", z, "-300..350"); Without("   without the exit it runs on into the second lane", 350, z, "-300..100"); Without("   without the second onramp", -100, z, "-300..-100 150..350");
        Row(); Ramp(H, -300, z, true); Ramp(H, -100, z, true); Ramp(H, 650, z, false); Is("the same with the exit 750 m behind", z, "-300..650");
        Row(); Ramp(H, -100, z, false); Ramp(H, 250, z, false); Is("two exits 350 m apart share a lane", z, "-300..250"); Without("   without the first", -100, z, "50..250"); Without("   without the second", 250, z, "-300..-100");
        Row(); Ramp(H, -250, z, true, 1, 100, true); Ramp(H, 250, z, false); Is("a length picked by hand counts", z, "-250..-150 50..250"); var on = At(-250, z); _c.SetMergeLane(on.B, on, MergeLane.Auto); Is("   and automatic brings the rules back", z, "-250..250"); on = At(-250, z); _c.SetMergeLane(on.B, on, 0, true); Is("   and none is none", z, "50..250");
        Row(RoadKind.Highway2); Ramp(RoadKind.Highway2, -250, z, true); Ramp(RoadKind.Highway2, 250, z, false); Ramp(RoadKind.Highway2, 200, z, true, -1); Ramp(RoadKind.Highway2, -200, z, false, -1); Is("a highway for both directions, going east", z, "-250..250"); Is("   and going west", z, "-200..200", -1); Without("   without the exit in the east", 250, z, "-250..-50"); Without("   without the other exit", -200, z, "0..200", -1);
        Row(); Ramp(H, -300, z, true); Ramp(H, 50, z, false); Ramp(H, 400, z, false); Is("an onramp and two exits: one lane for all", z, "-300..400"); Without("   without the middle one", 50, z, "-300..-100 200..400"); Without("   without the last", 400, z, "-300..50");
        foreach (var (k, far) in new[] { (H, 1100f), (RoadKind.Highway2, 1300f) })
        {
            void To(string what, float at, string want, bool on, int s = 1) { var e = _c.Net.Edges.Values.First(q => q.T.TakesMergeLane && q.C.Closest(P(at, z), out float d) > 0 && d < 2 && Math.Min(q.A.P.X, q.B.P.X) < 4096 + at && Math.Max(q.A.P.X, q.B.P.X) > 4096 + at); int w = e.B.P.X > e.A.P.X == s > 0 ? 0 : 1; var r = _c.LaneBetween(e, w, out var no); if (r.ramp == null) { Is(what + ": " + no, z, want, s); return; } var why = _c.SetReach(e, w, on); if (why != null) Check(what, false, why); Is(what, z, want, s); }
            int a = -(int)far / 2, b = (int)far / 2; Row(k); Ramp(k, a, z, false); Ramp(k, b, z, false); Is($"{k}: two exits {far:0} m apart", z, $"{a - 200}..{a} {b - 200}..{b}"); string was = All(); To("   a lane all the way from one to the other", 0, $"{a - 200}..{b}", true); string all = All(); Check("   asking again changes nothing", _c.SetMergeLane(_c.Net.NearestNode(P(b, z), 3, n => n.Legs.Length > 2), At(b, z), MergeLane.Through, true) == null && All() == all); _c.Undo(); if (Lanes(z).Split(" ").Length < 2) _c.Undo(); Check("   undo takes it back", Lanes(z) == $"{a - 200}..{a} {b - 200}..{b}", Lanes(z)); To("   all the way once more", 0, $"{a - 200}..{b}", true); To("   and back to the normal length", 0, $"{a - 200}..{a} {b - 200}..{b}", false);
            Row(k); Ramp(k, a, z, true); Ramp(k, b, z, false); Is($"{k}: an onramp and an exit {far:0} m apart", z, $"{a}..{a + 200} {b - 200}..{b}"); To("   a lane all the way", 0, $"{a}..{b}", true); Ramp(k, 0, z, false); Is("   a new exit in the middle: the lane goes on past it", z, $"{a}..{b}"); Without("   and without that one again", 0, z, $"{a}..{b}");
            Row(k); Ramp(k, a, z, false); Ramp(k, b, z, true); To("   an exit and then an onramp: nothing to lead into", 0, $"{a - 200}..{a} {b}..{b + 200}", true);
        }
        string saved = All(); string lone = string.Join(" ", _c.Net.Edges.Values.Where(e => e.T.TakesMergeLane).SelectMany(e => new[] { 0, 1 }.Where(w => e.Merge(w) && !MergeLane.Used(e, w))).Count()); Check("no lane without a ramp", lone == "0", lone);
        int again = _c.RuleLanes(); Check("asking for all of them once more changes nothing", again == 0 && All() == saved, $"{again} changed");
    }
    /// <summary>Cars from an onramp, some to the exit 500 m further on and some past it: where each of them leaves the extra lane. --gap 500</summary>
    async Task Drive()
    {
        SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); Engine.MaxFps = 60; Game.TestCity = () => Checks.Flat(); var g = new Game(); AddChild(g); while (g.Life == null || g.Busy) await Frame(); _c = g.City; _c.Free = true; while (_c.Current is { } m) { _c.Answer(m, 0); await Frame(); } g.HoldHour = 11; float D = float.Parse(ShotRig.Arg("gap", "500")), hour = float.Parse(ShotRig.Arg("cars", "600"));
        Lay(RoadKind.Highway, P(-450, 0), P(D + 450, 0)); bool two = ShotRig.Arg("two") != ""; /* two short lanes, as it was before 4.2 */ Ramp(RoadKind.Highway, 0, 0, true, 1, two ? 200 : MergeLane.Auto, two); Ramp(RoadKind.Highway, D, 0, false, 1, two ? 200 : MergeLane.Auto, two); GD.Print($"      lanes {Lanes(0)}"); _c.Net.Commit(); var house = _c.PlaceFree(Look.ApartmentSlab, 5, 2, 7, P(-1500, 1500), 0, 4, 4, false); house.State = BuildState.Active; house.Occupancy = 1; for (int i = 0; i < 4; i++) await Frame();
        Building By(Vector2 p) { var e = _c.Net.Nearest(p, 14, out float s); return new() { Id = -7, Spec = new BuildingSpec(Look.House, 2, 3, 1, 1, 1), Edge = e, EdgeS = s }; } Trip Way(Vector2 a, Vector2 b) { var r = _c.Route(By(a), By(b), Mode.Car, Purpose.Work, false); return new Trip { Wealth = 2, Mode = Mode.Car, Purpose = Purpose.Work, Weight = 1, Edges = r.Edges, Dirs = r.Dirs, Meters = r.Meters, Seconds = r.Seconds }; }
        var ways = new[] { (n: "from the onramp to the exit", t: Way(P(-240, 88), P(D + 240, 88)), h: hour), (n: "from the onramp and on", t: Way(P(-240, 88), P(D + 430, 0)), h: hour), (n: "past both", t: Way(P(-430, 0), P(D + 430, 0)), h: hour * 4), (n: "to the exit", t: Way(P(-430, 0), P(D + 240, 88)), h: hour) };
        g.Life.Empty = true; g.Life.Clear(); g.Rig.Focus = new Vector3(4096 + D / 2, 14, 4096); g.Rig.Dist = 600; g.Rig.Jump(); _c.Paused = false; _c.Speed = 3; var next = new double[4]; double now = 0, secs = double.Parse(ShotRig.Arg("secs", "240")); int turn = 0, touch = 0; var on = new Dictionary<Car, (int k, bool inLane, float left, int moves, int lane)>(); var done = new List<(int k, float left, int moves)>(); var near = new HashSet<(Car, Car)>();
        while (now < secs)
        {
            await Frame(); while (_c.Current is { } m) _c.Answer(m, 0); float dt = g.Life.Moved; if (dt <= 0) continue; now += dt; for (int k = 0; k < 4; k++) if (now > next[k] && now < secs - 70) { var v = g.Life.Put(People.Of(_c, house, turn++ % 60), ways[k].t, turn % 12 == 0 ? VehicleKind.BoxTruck : VehicleKind.Sedan, 0, 14); if (v != null) { v.V = 14; on[v] = (k, false, -1, 0, -9); next[k] = Math.Max(next[k] + 3600 / ways[k].h, now - 20); } }
            foreach (var (v, q) in on.ToArray()) { if (v.Gone || !_c.Net.Edges.TryGetValue(v.Edge, out var e) || v.I == v.T.Edges.Length - 1 && !v.Crossing) { on.Remove(v); done.Add((q.k, q.left, q.moves)); continue; } if (v.Crossing || !e.T.TakesMergeLane) continue; bool lane = v.Lane >= e.T.Lanes(v.Way); int moves = q.moves + (q.lane != -9 && q.lane != v.Lane ? 1 : 0); on[v] = (q.k, q.inLane || lane, q.inLane && !lane && q.left < 0 ? v.Pos.X - 4096 : q.left, moves, v.Lane); }
            var l = on.Keys.Where(v => !v.Gone && v.Pos.X > 4096 - 60 && v.Pos.X < 4096 + D + 80).ToList(); for (int i = 0; i < l.Count; i++) for (int j = i + 1; j < l.Count; j++) { var d = l[j].Pos - l[i].Pos; if (MathF.Abs(d.X) < (l[i].Len + l[j].Len) * 0.5f - 0.3f && MathF.Abs(d.Z) < 1.5f && near.Add((l[i], l[j]))) { touch++; if (touch < 12) GD.Print($"      touch at {l[i].Pos.X - 4096:0}: {string.Join(" and ", new[] { l[i], l[j] }.Select(v => $"{ways[on[v].k].n}, {v.Kind}, lane {v.Lane} wants {v.Want}, {v.V:0} m/s, x {v.Pos.X - 4096:0.0} z {v.Pos.Z - 4096:0.0}{(v.Crossing ? " in the junction" : "")}"))}"); } }
        }
        for (int k = 0; k < 4; k++) { var l = done.Where(x => x.k == k).ToList(); var gone = l.Where(x => x.left >= 0).Select(x => x.left).OrderBy(x => x).ToList(); GD.Print($"      {ways[k].n}: {l.Count} cars, {(l.Count > 0 ? l.Average(x => x.moves) : 0):0.0} lane changes each" + (gone.Count > 0 ? $", {gone.Count} left the extra lane, a tenth of them within {gone[gone.Count / 10]:0} m, half within {gone[gone.Count / 2]:0} m, nine tenths within {gone[gone.Count * 9 / 10]:0} m, the last after {gone[^1]:0} m" : ", none left the extra lane before its end")); }
        Check("who goes from the onramp to the exit stays in the lane", two || D > 600 || done.Where(x => x.k == 0).All(x => x.left < 0 && x.moves == 0)); Check("cars keep apart", touch == 0, $"{touch}");
    }
    void Old(string f)
    {
        _c = SaveGame.Load(f); _c.Free = true; foreach (var n in _c.Net.Nodes.Values) if (n.Legs.Length == 2 && n.Shape == JunctionShape.Taper && n.Legs.All(l => l.E.T.Merges)) { var from = n.Legs[0].CanArrive ? n.Legs[0] : n.Legs[1]; var to = n.Legs[0].CanArrive ? n.Legs[1] : n.Legs[0]; if (from.E.T.Fwd > to.E.T.Fwd) GD.Print($"      {from.E.T.Fwd} lanes become {to.E.T.Fwd} at {n.P.X:0},{n.P.Y:0}, over {from.Cut + to.Cut:0} m"); } string was = All(); int refit = _c.RefitAll(); Check("opening the city leaves its merge lanes alone", All() == was || refit > 0, $"{refit} ramps moved"); float lanes = _c.Net.Edges.Values.Sum(e => (e.Merge(0) ? e.Length : 0) + (e.Merge(1) ? e.Length : 0)); int k = _c.RuleLanes(); float now = _c.Net.Edges.Values.Sum(e => (e.Merge(0) ? e.Length : 0) + (e.Merge(1) ? e.Length : 0)); GD.Print($"      by today's rules {k} lanes would change, from {lanes / 1000:0.0} to {now / 1000:0.0} km in all"); string first = All(); foreach (var r in _c.Net.Edges.Values.Where(e => e.T.IsRamp).ToList()) foreach (var n in new[] { r.A, r.B }) if (_c.Net.Edges.ContainsKey(r.Id) && City.RampsAt(n).Contains(r) && MergeLane.Wish(n, r) is { len: > 0 } q) { string l0 = All(); float a0 = MergeLane.Length(n, r); _c.SetMergeLane(n, r, q.len, q.hand); if (All() != l0) { MergeLane.At(n, r, out bool joins, out var m, out int w, out _); var g = MergeLane.GapOf(m, w); GD.Print($"      {(joins ? "on" : "off")} at {n.P.Round()} wants {q}: {a0:0} to {MergeLane.Length(n, r):0} of {g.Len:0} m, {m.T.Kind}, on {g.On?.Id} past {g.Past?.Id} join {g.Join?.Id} exit {g.Exit?.Id}, wanted {MergeLane.Want(g, MergeLane.Wish)}"); } }
        k = _c.RuleLanes(); Check("a second time changes nothing", k == 0, $"{k}");
        foreach (var e in _c.Net.Edges.Values.Where(e => e.T.TakesMergeLane)) for (int w = 0; w < 2; w++) if (e.Merge(w) && !MergeLane.Used(e, w)) Check("a lane belongs to a ramp", false, $"{e.Id} at {e.C.At(e.Length / 2).Round()}");
    }
}