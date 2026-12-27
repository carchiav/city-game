using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>
/// The same piece of freeway on the web map and in the streets: what color the map gives it, how many cars belong in each lane and how many are there, first as up to 6.1.2 and then as now. With a window also pictures.
/// --city file --edge id[,id] --hour 17 --out folder --meet 1 --lines n (without --edge: the n longest lines before an exit, and as many roads that many want but few reach).
/// </summary>
public partial class MapStreets : Node3D
{
    Game _g; City _c; int _bad; SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); static float Num(string k, string d) => float.Parse(ShotRig.Arg(k, d), System.Globalization.CultureInfo.InvariantCulture);
    void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    async Task Pass(double secs) { ulong t = Time.GetTicksMsec(); while (Time.GetTicksMsec() - t < secs * 1000) await Frame(); }
    void Go(Vector2 p, float dist) { _g.Rig.Focus = new Vector3(p.X, 14, p.Y); _g.Rig.Dist = dist; _g.Rig.Jump(); }
    static void Old(bool old) { City.OldWish = old; Life.OldLines = old; }

    public override async void _Ready()
    {
        try { await All(); } catch (Exception e) { Check("ran to the end", false, e.ToString()); } Old(false); GD.Print(_bad == 0 ? "MAP AND STREETS GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit();
    }

    async Task All()
    {
        string file = ShotRig.Arg("city"), dir = ShotRig.Arg("out"); Game.TestCity = () => SaveGame.Load(file); _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); _c = _g.City; while (_c.Current is { } m) _c.Answer(m, 0); Gfx.Set((GfxPreset)(int)Num("preset", "3")); float hour = Num("hour", "17"); _g.HoldHour = hour; Life.Ask = true;
        _c.SetHour(hour); _c.Paused = false; _c.Speed = 1; for (int i = 0; i < 4000 && !_c.Counted; i++) await Frame(); _c.WarmUp(); await Pass(0.5); int many = (int)Num("lines", "2"); var spots = new List<(RoadEdge e, string why)>();
        if (ShotRig.Arg("edge") is { Length: > 0 } ids) foreach (string id in ids.Split(',')) spots.Add((_c.Net.Edges[int.Parse(id)], "asked for"));
        else
        {
            void Take(IEnumerable<RoadEdge> l, string why) { int n = 0; foreach (var e in l) { if (n >= many) break; if (spots.Any(s => s.e.C.At(0).DistanceTo(e.C.At(0)) < 900)) continue; spots.Add((e, why)); n++; } } var fast = _c.Net.Edges.Values.Where(e => e.T.TakesMergeLane && e.T.OneWay && e.Length > 150).ToList();
            Take(fast.Where(e => Life.InLine(e, 0) > 5 && e.Queue[0] - e.Now.Side[0] < 1).OrderByDescending(e => Life.InLine(e, 0) / e.Length), "a line before an exit"); Take(fast.Where(e => e.Queue[0] < 0.5f && e.Now.Meant[0] > 1300).OrderBy(e => e.Now.Inflow[0] / e.Now.Meant[0]), "many want it, few get there");
        }
        var left = new List<string>(); int red0 = 0, red1 = 0; double bare0 = 0, bare1 = 0; foreach (var e in _c.Net.Edges.Values) if (e.T.TakesMergeLane) for (int w = 0; w < (e.T.OneWay ? 1 : 2); w++) foreach (bool old in new[] { true, false }) { Old(old); if (City.Looks(e, _c.Busy(e, w)) < 0.85f) continue; var (go, wait, _) = Life.OnRoad(e, w, _c.Hour); bool bare = (go + wait) / (e.Length * e.T.Lanes(w)) * 100 < 1.5f; if (old) { red0++; if (bare) bare0 += e.Length; } else { red1++; if (bare) { bare1 += e.Length; left.Add($"{e.Name} {e.T.Kind} {e.Id} at {e.C.At(e.Length / 2).Round()} {e.Length:0} m: map {City.Looks(e, _c.Busy(e, w)):0.00}, day {e.Fill[w]:0.00}, gets there {e.Inflow[w]:0} of {Junctions.Flow(e, w, _c.Hour):0}, out {e.Now.Out[w]:0} can {e.Now.Can[w]:0}, {go:0.0} drive {wait:0.0} wait, side {e.Now.Side[w]:0.0}"); } } }
        foreach (string s in left.Take(14)) GD.Print("--      " + s); Old(false); GD.Print($"--   red freeway pieces: {red0} before, {red1} now; red with hardly a car on them: {bare0 / 1000:0.0} km before, {bare1 / 1000:0.0} km now"); Check("the map paints no empty freeway red", bare1 < Math.Max(1500, bare0 * 0.15), $"{bare1 / 1000:0.0} km");

        int k = 0; foreach (var (e, why) in spots)
        {
            k++; var at = e.C.At(e.Length / 2); foreach (bool old in ShotRig.Arg("both", "1") == "1" ? new[] { true, false } : new[] { false })
            {
                Old(old); string tag = old ? "before" : "now"; Go(at + new Vector2(3500, 3500), 400); await Pass(0.7); _g.Map.On = true; _g.Map.Traffic = true; Go(at, 900); await Pass(2.5); if (dir != "") { await Frame(); GetViewport().GetTexture().GetImage().SavePng($"{dir}/{k} map {tag}.png"); }
                _g.Map.On = false; Go(at, 330); var seen = new List<string>(); foreach (float s in new[] { 0.3f, 1.2f, 2 }) { await Pass(s); seen.Add($"{_g.Life.Cars.Count(v => v.Edge == e.Id && !v.Crossing && !v.Gone)}"); } GD.Print($"       cars after 0.3, 1.5 and 3.5 seconds: {string.Join(", ", seen)}; freeway cars real up to {Life.FreewayReal:0} m; refused: {_g.Life.WhyNot(e, 0)}"); if (dir != "") { await Frame(); GetViewport().GetTexture().GetImage().SavePng($"{dir}/{k} streets {tag}.png"); }
                var (go, wait, _) = Life.OnRoad(e, 0, _c.Hour); int lanes = e.T.Lanes(0), top = lanes + (e.Merge(0) ? 1 : 0); var here = _g.Life.Cars.Where(v => v.Edge == e.Id && !v.Crossing && !v.Gone && !v.Off).ToList(); float line = Life.InLine(e, 0);
                GD.Print($"-- {k}, {tag}: {e.Name} {e.Id} at {at.Round()}, {e.Length:0} m ({why}); map {City.Looks(e, _c.Busy(e, 0)):0.00}, wanted {Junctions.Flow(e, 0, _c.Hour):0}, gets there {e.Inflow[0]:0}; {go:0} drive, {wait:0} wait, {line:0} of them for an exit in lane {Life.ExitLane(e, 0)}; speed share {_c.Creep(e, 0):0.00}");
                GD.Print("       lanes from the inside, cars (standing, mean speed): " + string.Join(", ", Enumerable.Range(0, top).Select(ln => { var l = here.Where(v => v.Lane == ln).ToList(); return $"{l.Count} ({l.Count(v => v.V < 2)}, {(l.Count > 0 ? l.Average(v => v.V) : 0):0.0} m/s)"; })));
                if (old) continue; if (line > 5) { int x = Life.ExitLane(e, 0); int stand = here.Count(v => v.Lane >= x - 1 && v.V < 4); var free = here.Where(v => v.Lane < x - 1 || v.Lane < x && Life.Free(e, 0, v.Lane) > 0.7f).ToList(); Check("the line stands in the lane of the exit", stand > line * 0.55f, $"{stand} of {line:0}"); if (free.Count > 3) Check("the others drive past it" /* the lane beside the line may be slow, the inner ones may not */, free.GroupBy(v => v.Lane).Max(q => q.Average(v => v.V)) > 9, $"{free.Average(v => v.V):0.0} m/s"); }
            }
        }
    }
}