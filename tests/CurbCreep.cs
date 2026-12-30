using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>
/// Why cars inch along in the curb lane before one address. --city file, --name "Saucy Badger" --street "West Franklin" --number 736. Lists every place that fits and stops when none does; --part find only does that.
/// Then watches that side of the street: who is first with nobody close ahead, what holds them, how fast, and how many cars leave each piece. --secs 60, --speed 1, --hour 17 (else the hour the city was saved at), --back 260 (meters watched behind the address and ahead of it), --lines 40.
/// </summary>
public partial class CurbCreep : Node3D
{
    Game _g; City _c; int _bad; SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    static float Num(string a, string or) => float.Parse(ShotRig.Arg(a, or), System.Globalization.CultureInfo.InvariantCulture);
    public override async void _Ready() { if (ShotRig.Arg("was") == "7.2") { RushLane.OldOut = Life.OldYield = true; } /* --was 7.2: cars at driveways and behind junctions as they were then */  try { await All(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "CURB LANE DONE" : $"{_bad} PROBLEMS"); GetTree().Quit(); }

    /// <summary>What the equations and the road say about one direction of a piece of street.</summary>
    string Road(RoadEdge e, int w)
    {
        var n = w == 0 ? e.B : e.A; int leg = Array.FindIndex(n.Legs, l => l.E == e && l.AtStart == (w == 1)); var (moving, wait, light) = Life.OnRoad(e, w, _c.Hour);
        return $"{e.Name} {e.Id}/{w} {e.T.Kind} {e.Length:0} m, {e.CarLanes(w)} of {e.T.Lanes(w)} lanes for cars, parking {e.T.Parking:0.0}{(e.Has(RoadOpt.NoParking) ? " (none)" : "")}, kerb {_c.KerbUse(e):P0} full, turn lane {Lanes.Pocket(e, w)}, grade {e.Grade(e.Length / 2):P0}, crash {e.Crash:0}, wear {e.Wear:0.0}, crosswalks {e.Cross.Length}; equations: {moving:0.0} moving, {wait:0.0} in the queue, {light:0.0} at the light, fill {e.Fill[w]:0.00}, now out {e.Now.Out[w]:0} of {e.Now.Can[w]:0}/h, in {e.Now.Inflow[w]:0}; ends at node {n.Id} ({n.P.X:0},{n.P.Y:0}) {n.Shape} {n.Control}, {n.Legs.Length} arms{(n.Control == NodeControl.Signals && leg >= 0 ? $", green {SignalPhase.GreenFor(n, leg):0} of {n.Cycle:0} s" : "")}{(leg >= 0 && n.Linked(leg) ? ", lanes joined by hand" : "")}";
    }

    async Task All()
    {
        string file = ShotRig.Arg("city"), name = ShotRig.Arg("name", "Saucy Badger").Replace('_', ' '), street = ShotRig.Arg("street", "West Franklin").Replace('_', ' '); int number = (int)Num("number", "736"); bool find = ShotRig.Arg("part", "") == "find";
        if (find) _c = SaveGame.Load(file);
        else
        {
            Game.TestCity = () => SaveGame.Load(file); _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); _c = _g.City; while (_c.Current is { } m) _c.Answer(m, 0);
            Life.OldPullOut = ShotRig.Arg("old", "") == "1"; _c.Paused = false; _c.Speed = (int)Num("speed", "1"); if (ShotRig.Arg("hour", "") != "") _c.SetHour(Num("hour", "17")); for (int i = 0; i < 2000 && !_c.Counted; i++) await Frame();
        }
        GD.Print($"{_c.Name}, {_c.Date:d MMMM yyyy}, {_c.Hour:0.0} h");

        // The address first: the same name may stand on several streets, and the same street in several cities.
        bool Named(Building b) => b.Name?.Contains(name, StringComparison.OrdinalIgnoreCase) == true; bool Street(Building b) => b.Edge?.Name?.Contains(street, StringComparison.OrdinalIgnoreCase) == true;
        string Say(Building b) => $"{b.Name ?? People.Words(b.Look)}, {People.HouseNumber(b)} {b.Edge?.Name ?? "no road"} at ({b.Center.X:0},{b.Center.Y:0}), {b.State}, road {b.Edge?.Id} at {b.EdgeS:0} of {b.Edge?.Length:0} m, side {b.EdgeSide}";
        foreach (var b in _c.Buildings.Values.Where(Named)) GD.Print("   by name:   " + Say(b)); foreach (var b in _c.Buildings.Values.Where(b => Street(b) && People.HouseNumber(b) == number)) GD.Print("   by number: " + Say(b));
        var shop = _c.Buildings.Values.FirstOrDefault(b => Named(b) && Street(b) && People.HouseNumber(b) == number); if (shop == null) { _bad++; GD.Print($"BAD  no {name} at {number} {street} in this city"); return; } GD.Print("ok   found: " + Say(shop));

        // The curb lane on its side, and the pieces of street before and after it, straight on over joints and junctions for --back meters.
        var home = shop.Edge; int way = home.T.OneWay || shop.EdgeSide > 0 ? 0 : 1; var line = new List<(RoadEdge e, int w)> { (home, way) }; float back = Num("back", "260");
        (RoadEdge, int)? On(RoadEdge e, int w, bool ahead) { var n = (w == 0) == ahead ? e.B : e.A; var d = e.C.Dir(n == e.B ? e.Length : 0) * (w == 0 ? 1 : -1); (RoadEdge, int)? best = null; float most = 0.8f; foreach (var l in n.Legs) { if (l.E == e || !(ahead ? l.CanLeave : l.CanArrive)) continue; float x = ahead ? l.Dir(0).Dot(d) : -l.Dir(0).Dot(d); if (x > most) { most = x; best = (l.E, ahead ? l.AtStart ? 0 : 1 : l.Way); } } return best; }
        float far = 0; for (var x = On(home, way, true); x is { } q && far < back && line.All(o => o.e != q.Item1); x = On(q.Item1, q.Item2, true)) { line.Add(q); far += q.Item1.Length; }
        far = 0; for (var x = On(home, way, false); x is { } q && far < back && line.All(o => o.e != q.Item1); x = On(q.Item1, q.Item2, false)) { line.Insert(0, q); far += q.Item1.Length; }
        foreach (var (e, w) in line) GD.Print($"   {(e == home ? "HERE " : "     ")}{Road(e, w)}"); if (find) return;

        _g.Rig.Focus = new Vector3(shop.FrontMid.X, _c.Hf.Sample(shop.FrontMid.X, shop.FrontMid.Y), shop.FrontMid.Y); _g.Rig.Dist = 120; _g.Rig.Pitch = 0.8f; _g.Rig.Jump();
        float secs = Num("secs", "60"), pace = Life.Pace[_c.Speed - 1]; int lines = (int)Num("lines", "40"), at = 0; var index = line.Select((x, i) => (x, i)).ToDictionary(q => (q.x.e.Id, q.x.w), q => q.i);
        var why = new Dictionary<string, (float creep, float stand)>(); var heads = new Dictionary<string, (float secs, HashSet<Car> who)>(); var run = new Dictionary<Car, float>(); var told = new Dictionary<Car, float>(); var last = new Dictionary<Car, int>(); var left = new int[line.Count]; var hops = new Dictionary<Car, (int starts, bool moves)>(); double t = 0; float seen = 0, creep = 0, stood = 0;
        while (t < secs + 4)
        {
            await Frame(); while (_c.Current is { } m) _c.Answer(m, 0); if (_c.Paused) _c.Paused = false; float dt = (float)Math.Min(0.1, GetProcessDeltaTime()); t += dt; if (t < 4) continue; float ds = dt * pace;
            foreach (var v in _g.Life.Cars.ToArray())
            {
                if (v.Gone || v.Off || v.Crossing || !index.TryGetValue((v.Edge, v.Way), out int i)) continue; if (last.TryGetValue(v, out int was) && was < i) for (int k = was; k < i; k++) left[k]++; last[v] = i; var (e, w) = line[i]; if (v.Parking != 0 || v.Lane < e.CarLanes(w) - 1) { run.Remove(v); continue; }
                seen += ds; bool slow = v.V < 2.2f; if (!slow) { run.Remove(v); hops.Remove(v); continue; } bool moves = v.V > 0.15f; if (moves) creep += ds; else stood += ds;
                var h = hops.GetValueOrDefault(v); if (moves && !h.moves) h.starts++; h.moves = moves; hops[v] = h;
                // Whoever has eight meters or more to the next car in the lane, over the joint as well, heads a queue. The others only follow.
                float gap = 1e9f; foreach (var o in _g.Life.Cars) if (o != v && !o.Gone && !o.Off && (o.Pos - v.Pos) is var d && d.Dot(v.Dir) is > 0 and var ahead && ahead < 45 && MathF.Abs(d.Dot(new Vector3(-v.Dir.Z, 0, v.Dir.X))) < 1.9f && o.Dir.Dot(v.Dir) > 0.3f) gap = Math.Min(gap, ahead - (o.Len + v.Len) * 0.5f);
                string held = v.For switch { 1 => "the car ahead", 2 => "a car beside, or a gap left for one", 3 => "people, crosswalk, rails or somebody parking", 4 => v.I == v.T.Edges.Length - 1 ? v.Spot == null ? "its destination, no place yet" : "its parking place" : "a turn of its line", 5 => "a car in or behind the junction", 6 => "the lane it needs", 7 => "the junction, " + v.Why switch { 1 => "people", 2 => "no room behind it", 3 => "red light or stop sign", 4 => "somebody in it", 5 => "others go first", _ => "wrong lane" }, _ => "nothing" };
                if (gap < 8) continue; var a = why.GetValueOrDefault(held); why[held] = moves ? (a.creep + ds, a.stand) : (a.creep, a.stand + ds); if (!heads.TryGetValue($"{e.Id}: {held}", out var hh)) hh = (0, new()); hh.who.Add(v); heads[$"{e.Id}: {held}"] = (hh.secs + ds, hh.who);
                float r = run[v] = run.GetValueOrDefault(v) + ds; if (r < 3 || t - told.GetValueOrDefault(v, -99) < 4 || at >= lines) continue; told[v] = (float)t; at++; float stop = e.Length - (w == 0 ? e.CutB : e.CutA) - v.Nose;
                GD.Print($"   {t - 4,4:0} s {v.Kind} #{v.P.Seed % 1000} on {e.Id} s {v.S:0} of {e.Length:0}, {stop:0.0} m to node {(w == 0 ? e.B : e.A).Id}, lane {v.Lane}>{v.Want}, v {v.V:0.0}, slow for {r:0} s, {h.starts} starts, clear ahead {(gap > 1e8f ? "45+" : gap.ToString("0.0"))} m; held by {held}, room {(v.Room > 1e8f ? "free" : v.Room.ToString("0.0"))} at {v.RoomV:0.0}; leg {v.I + 1}/{v.T.Edges.Length}, turn {v.Turn:0.0}, end in {(v.End > 0 && v.I == v.T.Edges.Length - 1 ? (v.End - v.S).ToString("0.0") : "-")}, asks {v.Ask:0}, wait {v.Wait:0}, fade {v.Fade:0.0}: {_g.Life.WhyStands(v)}");
            }
        }
        GD.Print($"{secs:0} s watched at speed {_c.Speed}: {seen:0} car seconds in the curb lane, {creep:0} inching, {stood:0} standing"); GD.Print("   who heads a queue there (8 m or more clear ahead), in car seconds inching / standing:");
        foreach (var (k, x) in why.OrderByDescending(q => q.Value.creep + q.Value.stand)) GD.Print($"      {k}: {x.creep:0.0} / {x.stand:0.0}"); foreach (var (k, x) in heads.OrderByDescending(q => q.Value.secs).Take(12)) GD.Print($"      road {k}: {x.secs:0} s, {x.who.Count} cars");
        for (int i = 0; i < line.Count; i++) { var (e, w) = line[i]; int here = _g.Life.Cars.Count(v => !v.Gone && !v.Off && v.Edge == e.Id && v.Way == w); GD.Print($"   road {e.Id}/{w}: {here} cars on it, {left[i]} drove on in all lanes = {left[i] * 3600 / (secs * pace):0} real vehicles/h; equations {e.Now.Out[w] * Junctions.Real:0}, at most {e.Now.Can[w] * Junctions.Real:0}"); }
        if (seen < 1) { _bad++; GD.Print("NOT COVERED: nobody drove in that lane"); }
    }
}
