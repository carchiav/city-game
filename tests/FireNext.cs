using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>
/// What a fire crew does when its fire is over (request 174). --part rules (the default): the rules alone, a fire next door, none left, a crew that is relieved. --part truck: the engines on the
/// street, on to the fire next door when the first building burns down before they arrive, and back to normal when nothing burns any more; --case next|corner|none for one of the three, so they can run side by side.
/// </summary>
public partial class FireNext : Node3D
{
    int _bad; City _c; Building _st; readonly List<Building> _used = new();
    void Must(bool ok, string what) { if (!ok) _bad++; GD.Print((ok ? "GOOD  " : "BAD  ") + what); }
    SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    public override async void _Ready() { try { if (ShotRig.Arg("part", "rules") == "truck") await Truck(); else { BuildingFactory.Init(); _c = Town(); Rules(); } } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "FIRES GOOD" : $"FOUND {_bad} PROBLEMS"); GetTree().Quit(); }

    City Town()
    {
        var c = Street.Make(); foreach (var p in new[] { new Vector2(-60, 100), new Vector2(60, -100), new Vector2(60, 200), new Vector2(-60, -200) })
        {
            var pl = c.PlanCivic(CivicDef.Of(Look.FireStation), p + new Vector2(4096, 4096)); if (pl.Error != null) continue; _st = c.PlaceCivic(pl); break;
        }
        if (_st == null) throw new Exception("no room for a fire station"); c.FinishAll(); c.StepDay(); c.Utilities(); if (_st.State != BuildState.Active) throw new Exception($"the station is {_st.State}"); c.Blazes.Clear(); c.Speed = 1; return c;
    }

    List<Building> Beside(Rect2 box, params Building[] not) => _c.Buildings.Values.Where(b => !not.Contains(b) && Fit(b) && box.Grow(16).Intersects(b.Box)).ToList();
    bool Fit(Building b) => b.Civic == null && b.State == BuildState.Active && b.Edge != null && b.Burnt < 0.01f;
    bool Fresh(Building b) => Fit(b) && _used.All(u => u.Center.DistanceTo(b.Center) > 130) && _c.Route(_st, b, Mode.Car, Purpose.Work, false) != null;
    /// <summary>A building with a neighbor on each side that no case used yet.</summary>
    (Building a, Building b, Building c) Row()
    {
        foreach (var a in _c.Buildings.Values.Where(Fresh).OrderBy(b => b.Id)) { var l = Beside(a.Box, a); if (l.Count < 2) continue; _used.Add(a); return (a, l[0], l[1]); }
        throw new Exception("no three buildings in a row left");
    }
    City.Blaze Burn(Building b, float fire, Building from = null, float eta = -1, bool crew = false, float burnt = 0) { _c.Ignite(b); var f = _c.BlazeAt(b) ?? throw new Exception("it does not catch fire"); f.Fire = fire; f.Station = from; f.Eta = eta; f.Crew = crew; f.Burnt = burnt; return f; }
    int Calls => _c.Blazes.Count(f => f.Station == _st);
    float Run(float most, Func<bool> until) { float t = 0; while (t < most && !until()) { _c.BurnFires(0.1f); t += 0.1f; } return t; }

    void Rules()
    {
        GD.Print("-- it burns down while the crew is on its way, and the house next door burns with nobody to call");
        var (a, b, _) = Row(); var fa = Burn(a, 0.6f, _st, 20, false, 0.99999f); var fb = Burn(b, 0.3f); int calls = 0; void Called(City.Blaze f) => calls++; _c.FireStarted += Called;
        _c.BurnFires(0.1f); Must(!_c.Buildings.ContainsKey(a.Id) && _c.BlazeAt(a) == null, "the first building is gone"); Must(fb.Station == _st && fa.Next == fb && calls == 0, "its crew goes on to the fire next door, without a new call"); Must(!fb.Crew && fb.Eta is > 19 and <= 20, $"and is no quicker or slower for it: {fb.Eta:0.0} s left of 20");
        float t = Run(40, () => fb.Crew); Must(fb.Crew && t is > 18 and < 21, $"it arrives after {t:0} s"); t = Run(150, () => _c.BlazeAt(b) == null); Must(_c.BlazeAt(b) == null && _c.Buildings.ContainsKey(b.Id) && b.Burnt < 0.6f, $"and puts it out in {t:0} s, {b.Burnt * 100:0}% burnt"); Must(Calls == 0 && fb.Next == null && calls == 0, "then the crew is free"); _c.FireStarted -= Called; _c.Blazes.Clear();

        GD.Print("-- it burns down and nothing near it burns");
        (a, _, _) = Row(); var far = _c.Buildings.Values.Where(x => Fresh(x) && x.Center.DistanceTo(a.Center) > 150).OrderBy(x => x.Id).First(); fa = Burn(a, 0.6f, _st, 20, false, 0.99999f); var ff = Burn(far, 0.3f); _c.BurnFires(0.1f); Must(!_c.Buildings.ContainsKey(a.Id) && fa.Next == null && Calls == 0, "the crew is free again"); Must(ff.Station == null, "it is not sent to a fire far away without a call"); _c.Blazes.Clear();
        var three = _c.Buildings.Values.Where(x => x != far && Fresh(x)).OrderBy(x => x.Center.DistanceTo(_st.Center)).Take(4).ToList(); foreach (var x in three) _c.Ignite(x); Must(three.Count == 4 && Calls == 3 && three.Take(3).All(x => _c.BlazeAt(x)?.Station == _st), $"the station answers three new calls, as ever: {Calls}"); _c.Blazes.Clear();

        GD.Print("-- a crew that is done is quicker next door than the one on its way there, and a third building burns with nobody coming");
        Building d; (a, b, d) = Row(); fa = Burn(a, 0.001f, _st, 0, true); fb = Burn(b, 0.6f, _st, 50); var fd = Burn(d, 0.3f); _c.BurnFires(0.1f); Must(_c.BlazeAt(a) == null && _c.Buildings.ContainsKey(a.Id), "the first fire is out"); Must(fa.Next == fb && fb.Eta <= 3, $"its crew takes the worst fire beside it: {fb.Eta:0.0} s"); Must(fd.Station == _st && fd.Eta is > 49 and <= 50, $"the crew it relieves goes to the third one: {fd.Eta:0.0} s"); _c.Blazes.Clear();

        GD.Print("-- fires that need nobody else");
        (a, b, d) = Row(); fa = Burn(a, 0.001f, _st, 0, true); fb = Burn(b, 0.6f, _st, 2); fd = Burn(d, 0.3f, _st, 0, true); _c.BurnFires(0.1f); Must(fa.Next == null && fb.Eta is > 1.8f and < 2 && fd.Crew && Calls == 2, "a crew that arrives sooner, or is there already, keeps its fire"); _c.Blazes.Clear();

        GD.Print("-- the station is torn down while its crew is on its way");
        (a, b, _) = Row(); fa = Burn(a, 0.6f, _st, 20, false, 0.99999f); fb = Burn(b, 0.3f); _c.Buildings.Remove(_st.Id); _c.BurnFires(0.1f); Must(fa.Next == null && fb.Station == null, "nobody goes on from a station that is gone"); _c.Buildings[_st.Id] = _st; _c.Blazes.Clear();
    }

    async Task Truck()
    {
        Game.TestCity = Town; var g = new Game(); AddChild(g); while (g.Life == null || g.Busy) await Frame(); _c = g.City; while (_c.Current is { } m) _c.Answer(m, 0); g.HoldHour = 10; _c.Speed = 1; _c.Paused = false;
        async Task<double> Wait(double most, Func<bool> until, Action each = null) { double t = 0; while (t < most && !until()) { await Frame(); while (_c.Current is { } m) _c.Answer(m, 0); if (_c.Paused) _c.Paused = false; each?.Invoke(); t += Math.Min(0.1, GetProcessDeltaTime()); } return t; }
        static City.Blaze Last(Car v) { var f = v.Fire; while (f?.Next != null) f = f.Next; return f; }
        string only = ShotRig.Arg("case"); foreach (string name in new[] { "next", "corner", "none" })
        {
            if (only != "" && only != name) continue; bool beside = name != "none", corner = name == "corner"; GD.Print($"-- {name}: burnt down on the way, {(corner ? "with a fire next door that faces another street" : beside ? "with a fire next door on the same street" : "nothing else burns")}"); _c.Blazes.Clear();
            Building Next(Building x) => Beside(x.Box, x).FirstOrDefault(o => (o.Edge != x.Edge) == corner); var a = _c.Buildings.Values.Where(x => Fresh(x) && x.Center.DistanceTo(_st.Center) is > 170 and < 1000 && (!beside || Next(x) != null)).OrderBy(x => x.Center.DistanceTo(_st.Center)).FirstOrDefault(); if (a == null) { GD.Print("NOT COVERED: this town has no such pair of buildings"); continue; }
            _used.Add(a); var b = beside ? Next(a) : null; g.Rig.Focus = new Vector3(a.Center.X, a.Y, a.Center.Y); g.Rig.Dist = 150; g.Rig.Pitch = 0.9f; g.Rig.Jump(); await Wait(1, () => false); _c.Ignite(a); var fa = _c.BlazeAt(a); Must(fa?.Station == _st, $"engines leave, there in {fa?.Eta:0} s"); if (fa?.Station == null) continue;
            // The first case drives all the way from the station; the others begin close by, which saves half a minute each.
            if (name != "next") fa.Eta = Math.Min(fa.Eta, 11); var crew = new HashSet<Car>(); double way = await Wait(60, () => crew.Count > 1 && fa.Eta < 9 || fa.Eta < 5 || fa.Crew, () => { fa.Fire = Math.Min(fa.Fire, 0.5f); foreach (var v in g.Life.Cars) if (v.Fire == fa && !v.Gone) crew.Add(v); });
            Must(crew.Count > 0 && !fa.Crew, $"{crew.Count} on the street after {way:0} s, {fa.Eta:0.0} s left"); if (crew.Count == 0) continue; var goal = b ?? a; float Off(Car v) => new Vector2(v.Pos.X, v.Pos.Z).DistanceTo(goal.Center);
            City.Blaze fb = null; void Tell(string when) { GD.Print($"     {when}: city {(fb == null ? "nothing burns" : fb.Crew ? $"crew at work, {fb.Fire * 100:0}% on fire" : $"crew there in {fb.Eta:0.0} s")}"); foreach (var v in crew) { var on = _c.Net.Edges.GetValueOrDefault(v.Edge); GD.Print($"       {v.Kind}: {Off(v):0} m off, {v.V:0.0} m/s, street {v.I + 1} of {v.T.Edges.Length} ({on?.T.Kind} {v.Edge}), at {v.S:0} of {on?.Length:0} m, stops at {v.End:0}, waits {v.Wait:0} s, held up by reason {v.For}{(v.Crossing ? ", in a junction" : "")}{(v.Gone ? ", GONE" : "")}{(v.Fade > 0 ? ", fading: " + v.FadeWhy : "")}, fire {(v.Fire == null ? "none" : v.Fire == fa ? "the old one" : Last(v) == fb ? "the new one" : "another")}{(v.Urgent ? ", siren" : "")}"); } }
            if (beside) { fb = Burn(b, 0.3f); GD.Print($"     first {a.Look} on road {a.Edge.Id}, second {b.Look} on road {b.Edge.Id}, {a.Center.DistanceTo(b.Center):0} m apart"); } fa.Fire = 0.6f; fa.Burnt = 0.99999f; await Wait(3, () => !_c.Buildings.ContainsKey(a.Id)); Must(!_c.Buildings.ContainsKey(a.Id), "the building is gone before they arrive"); Tell("as it falls");
            if (beside)
            {
                // The fire is kept alight until an engine stands there: once it is out they rightly turn back, and nothing could be seen of them any more.
                Must(fb.Station == _st && fa.Next == fb, "the city sends them next door"); double t = 0, there = -1, tell = 5; bool Stands(Car v) => !v.Gone && Last(v) == fb && v.V < 0.5f && Off(v) < 80;
                await Wait(35, () => crew.Any(Stands) || crew.All(v => v.Gone), () => { fb.Fire = Math.Clamp(fb.Fire, 0.2f, 0.4f); t += Math.Min(0.1, GetProcessDeltaTime()); if (fb.Crew && there < 0) there = t; if (t > tell) { tell += 5; Tell($"after {t:0} s"); } });
                bool stands = crew.Any(Stands); if (!stands) Tell("NOT THERE"); Must(stands, $"an engine that was on its way stands there after {t:0} s"); Must(there < 0 || t - there < 15, $"not long after the city says so: {(there < 0 ? "sooner" : $"{t - there:0} s later")}");
                var all = g.Life.Cars.Where(v => !v.Gone && Last(v) == fb).ToList(); Must(all.Count is 1 or 2 && all.All(crew.Contains), $"the same engines, no new ones: {all.Count}, {all.Count(v => !crew.Contains(v))} new");
                await Wait(15, () => fb.Crew, () => fb.Fire = Math.Clamp(fb.Fire, 0.2f, 0.4f)); Must(fb.Crew, "the crew is at work"); fb.Fire = Math.Min(fb.Fire, 0.05f); await Wait(15, () => _c.BlazeAt(b) == null); Must(_c.BlazeAt(b) == null && _c.Buildings.ContainsKey(b.Id), "it is out and the building stands");
            }
            Must(crew.Any(v => !v.Gone), "the engines are still on the street when it is over"); double back = await Wait(30, () => crew.All(v => v.Gone || v.Fire == null && !v.Urgent)); if (back >= 30) Tell("STILL WITH A SIREN"); Must(back < 30 && Calls == 0, $"no siren any more after {back:0} s, {crew.Count(v => !v.Gone)} of {crew.Count} still on the street; calls left {Calls}");
        }
    }
}
