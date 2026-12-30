using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// Draws a line of each kind with nothing but clicks, as a player does: depot, rails, stations and tunnels have to come with it. Then pulls stops and routes, takes stops out, undoes all of it,
/// saves and opens, and compares what the tool said about riders with what the line carries weeks later. --only Bus,Streetcar,Subway,Train, --city file: guesses against the lines of a saved city.
/// </summary>
public partial class LineDraw : Node
{
    int _bad; void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    public override void _Ready() { try { if (ShotRig.Arg("city") != "") Saved(); else All(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "DRAWING GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }
    static Vector2 At(float x, float z) => new(4096 + x, 4096 + z); static void Settle(City c, int n) { for (int i = 0; i < n; i++) { c.StepDay(); c.TrafficNow(); } }
    LineTool _t; City _c; int _clicks; readonly List<string> _said = new();
    void Tap(Vector2 p) { _t.Hover(p, false); _t.Click(p, true); _t.Click(p, false); _clicks++; } void Pull(Vector2 a, Vector2 b) { _t.Hover(a, false); _t.Click(a, true); for (int i = 1; i <= 4; i++) _t.Hover(a.Lerp(b, i / 4f), false); _t.Click(b, false); }
    string Shape() => string.Join(" | ", _c.MyLines.Select(l => $"{l.Name} {string.Join(" ", l.Stops.Select(s => $"{s.P.X - 4096:0},{s.P.Y - 4096:0}"))}{(l.Loop ? " loop" : "")}")); string Whole() => $"{_c.Buildings.Count} buildings, {_c.Rail.Edges.Count} tracks, {_c.Net.Edges.Values.Count(e => e.Has(RoadOpt.Tram))} rails, ${_c.Money:0}; {Shape()}";
    static LineGuess Wait(System.Threading.Tasks.Task<LineGuess> t) { t?.Wait(); return t?.Result; }

    void All()
    {
        int Out(float h) => Life.OutAt(12, h); Check("all vehicles are out in rush hour, fewer at noon, few at night", Out(17) == 12 && Out(12) < 12 && Out(3) < Out(12) && Life.OutAt(1, 3) == 1, $"of 12: {Out(3)} at 3, {Out(8)} at 8, {Out(12)} at noon, {Out(17)} at 17, {Out(22)} at 22");
        string only = ShotRig.Arg("only"); foreach (var k in new[] { TransitKind.Bus, TransitKind.Streetcar, TransitKind.Subway, TransitKind.Train }) if (only == "" || only.Split(',').Contains(k.ToString())) Kind(k);
    }
    void Kind(TransitKind k)
    {
        GD.Print($"--- {k}"); var c = _c = LineTest.Make(k == TransitKind.Bus ? 1 : 2, 9000); c.Free = false; c.Money = 3e9; Settle(c, 4); _said.Clear(); _t = new LineTool(c, (s, _) => _said.Add(s)); _clicks = 0; bool rail = k is TransitKind.Train or TransitKind.Subway; c.ClearUndo();
        var stops = k switch { TransitKind.Train => new[] { At(-1260, 276), At(1240, 276) }, TransitKind.Subway => new[] { At(-1260, 20), At(0, 20), At(1240, 20) }, _ => new[] { At(-1440, 0), At(-1260, 0), At(-1080, 0), At(1060, 0), At(1300, 0) } }; string empty = Whole(); double money = c.Money, told = 0; var states = new List<string>();
        _t.Start(k); _t.Enter(); LineGuess last = null; for (int i = 0; i < stops.Length; i++)
        {
            states.Add(Whole()); var sw = System.Diagnostics.Stopwatch.StartNew(); _t.Hover(stops[i], false); double ms = sw.Elapsed.TotalMilliseconds; var s = _t.Next; if (s is not { Ok: true }) { Check($"stop {i + 1} can be clicked", false, s?.Error ?? "nothing planned"); return; } if (i > 0) told += s.Cost; LineGuess g = null; if (i > 0) { sw.Restart(); var task = c.Guess(k, _t.Line, i == 1 ? First(_t) : null, i, false, s); double asked = sw.Elapsed.TotalMilliseconds; g = last = Wait(task); GD.Print($"      stop {i + 1}: {(s.Cost > 0 ? City.Usd(s.Cost) + " for " + s.What(i == 1 && rail) + ", " : "")}{g?.Riders:0} riders, {g?.Vehicles} vehicles, {City.Usd(g?.Month ?? 0)} a month. Planned in {ms:0} ms, asked in {asked:0} ms, answered in {sw.Elapsed.TotalMilliseconds:0} ms"); }
            Tap(stops[i]); if (i == 0) Check("nothing is built with the first click", Whole() == states[0], Whole());
        }
        var l = _t.Line; Check("clicks alone make the line", l != null && l.Stops.Count == stops.Length && c.MyLines.Count == 1, $"{_clicks} clicks, {string.Join(" / ", _said)}"); if (l == null) return; Check("it costs what the pointer said", Math.Abs(money - c.Money - told) < Math.Max(2e5, told * 0.02), $"said {City.Usd(told)}, took {City.Usd(money - c.Money)}"); Check("it only waits for builders", City.OnlyWaits(l) || l.Trouble == null, l.Trouble ?? "runs"); string made = Whole();
        // All of it back, click by click, and once more.
        for (int i = stops.Length - 1; i > 1; i--) { _t.TakeBack(); Check($"Backspace takes stop {i + 1} back with all that came with it", Whole() == states[i], Whole() == states[i] ? "" : $"{states[i]}  now  {Whole()}"); } _t.TakeBack(); Check("and the line itself", Whole() == empty, Whole()); Check("the first stop is still in hand", _t.Next == null && _t.Line == null && _t.TakeBack());
        foreach (var p in stops) Tap(p); l = _t.Line; Check("drawn again it is the same", Whole() == made, Whole()); _t.Cancel(); GD.Print($"      {_said.LastOrDefault()}"); c.FinishAll(); c.Free = true; int people = c.Population; Settle(c, 3); Check("it runs", l.Trouble == null && l.Runs?.Vehicles > 0, l.Trouble ?? $"{l.Runs?.Vehicles} vehicles, {l.Runs?.Length:0} m"); var plain = Wait(c.Guess(k, l, null, 0, false, null)); float Slow() => c.Traffic.Trips.Where(t => t.Mode == Mode.Car && t.Seconds < 7200).Average(t => t.Seconds); float s0 = Slow(); Settle(c, 21); float real = l.Runs?.Riders ?? 0; GD.Print($"      full {c.CrowdOn(l.Runs).full:0.00} at {c.CrowdOn(l.Runs).where?.Name}, load {l.Load:0.0}, every {l.Runs.Headway:0} s, a ride takes {c.Traffic.Trips.Where(t => t.Ride).Select(t => t.Seconds).DefaultIfEmpty().Average():0} s; {string.Join(", ", l.Runs.Stops.Select(x => $"{x.On:0} on, {c.CrowdAt(x):0.00}, next {x.Next[0].time:0}"))}"); var after = Wait(c.Guess(k, l, null, 0, false, null));
        Check("about as many ride as the tool said", last != null && real > 0 && last.Riders / real is > 0.6f and < 1.6f, $"said {last?.Riders:0} while drawing and {plain?.Riders:0} once built, {after?.Riders:0} asked now, {real:0} ride; vehicles {last?.Vehicles} against {l.Runs?.Vehicles}; {people} people then, {c.Population} now; a drive takes {Slow():0} s, {s0:0} before"); c.Free = false; c.ClearUndo();
        // Changing it.
        string before = Whole(); if (!rail)
        {
            var spot = l.Stops[1].At; Pull(spot, At(-1260, 120)); Check("a stop can be pulled to another street", l.Stops.Count == 5 && l.Stops[1].P.DistanceTo(At(-1260, 120)) < 60 && l.Trouble == null, $"{Shape()} {l.Trouble}"); c.Undo(); Check("and goes back", Whole() == before, Whole()); _t.Cancel();
            _t.Edit(l); Tap(At(0, 0)); Check("a click on the route adds a stop in its place", l.Stops.Count == 6 && MathF.Abs(l.Stops[3].P.X - 4096) < 60 && l.Trouble == null, Shape()); _t.Hover(l.Stops[3].At, false); Tap(l.Stops[3].At); Check("a click on a stop takes it out", l.Stops.Count == 5 && l.Trouble == null, Shape()); c.Undo(); c.Undo(); Check("both can be undone", Whole() == before, Whole()); _t.Cancel();
            _t.Start(k); Pull(At(400, 0), At(400, 0) + new Vector2(200, 0)); Check("the route itself can be pulled", l.Stops.Count == 6 && MathF.Abs(l.Stops[3].P.X - 4696) < 60, Shape()); c.Undo(); _t.Cancel();
            _t.Start(k); foreach (var p in new[] { At(-1500, -200), At(-1020, -200), At(-1020, 200), At(-1500, 200) }) Tap(p); Tap(_t.Line.Stops[0].At); var ring = c.MyLines[^1]; Check("a click on the first stop closes the loop", ring != l && ring.Loop && ring.Trouble == null && ring.Runs?.Calls.Count == 4, $"{ring.Trouble} {ring.Runs?.Calls.Count} calls"); while (c.CanUndo && c.MyLines.Count > 1) c.Undo(); Check("undone after it was finished", Whole() == before, Whole());
        }
        else if (k == TransitKind.Subway)
        {
            _t.Edit(l); Tap(l.Stops[1].At); Check("a station can be left out", l.Stops.Count == 2 && l.Trouble == null && l.Runs != null, $"{l.Trouble} {l.Runs?.Trip:0} s"); c.Undo(); Check("and comes back", Whole() == before, Whole()); _t.Cancel(); _t.Start(k); Tap(At(-1260, 20)); Tap(At(1240, 20)); Check("a second line uses the stations and tunnels that are there", c.MyLines.Count == 2 && c.MyLines[1].Stops.Count == 2 && Whole().Split(';')[0] == before.Split(';')[0] && c.MyLines[1].Trouble == null, $"{Whole()} {c.MyLines[1].Trouble}"); c.Undo(); _t.Cancel();
        }
        c.DeleteLine(l); Check("a deleted line is gone", c.MyLines.Count == 0 && !c.Lines.Any(x => x.Mine == l)); c.Undo(); l = c.MyLines.FirstOrDefault(); Check("and Ctrl+Z brings it back", Whole() == before && l?.Runs != null, Whole());
        var back = SaveGame.Grow(c, Array.Empty<(int, int)>())(); back.UpdateLines(); var o = back.MyLines[0]; Check("saved and opened it is the same line", o.Stops.Count == l.Stops.Count && o.Trouble == null && MathF.Abs(o.Runs.Length - l.Runs.Length) < 1 && o.Runs.Vehicles == l.Runs.Vehicles, $"{o.Trouble} {o.Runs?.Length:0} m and {l.Runs.Length:0} m, {o.Runs?.Vehicles} and {l.Runs.Vehicles} vehicles");
        if (k == TransitKind.Bus) { c.Money = 1e6; var d = c.Buildings.Values.First(b => b.Look == Look.BusDepot); c.Bulldoze(d); c.UpdateLines(); _t.Start(k); Tap(At(-1440, 0)); _t.Hover(At(1060, 0), false); Check("too little money says how much it takes", _t.Next?.Error?.StartsWith("This takes") == true, _t.Next?.Error); _t.Cancel(); }
    }
    static LineStep First(LineTool t) => (LineStep)typeof(LineTool).GetField("_first", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(t);

    /// <summary>What the tool would have said about each line a city has, against what it carries.</summary>
    void Saved()
    {
        var c = SaveGame.Load(ShotRig.Arg("city")); c.CivicSize = BuildingFactory.CivicSize; for (int i = 0; i < 4; i++) c.TrafficNow(); double a = 0, b = 0, off = 0; int n = 0; double main = 0, most = 0; foreach (var l in c.MyLines.Where(l => l.Runs != null)) { var sw = System.Diagnostics.Stopwatch.StartNew(); var t = c.Guess(l.Kind, l, null, 0, false, null); double m = sw.Elapsed.TotalMilliseconds; var g = Wait(t); main = Math.Max(main, m); most = Math.Max(most, sw.Elapsed.TotalMilliseconds); if (g == null) continue; float r = l.Runs.Riders; a += g.Riders; b += r; off += Math.Abs(g.Riders - r); n++; GD.Print($"   {l.Name,-20} said {g.Riders,6:0}, carries {r,6:0}, vehicles {g.Vehicles} and {l.Runs.Vehicles}, round {g.Seconds / 60:0} and {l.Runs.Trip / 60:0} min, really {l.Runs.Real / 60:0}, {l.Runs.Slow / 60:0} of it lost to traffic, {c.CrowdOn(l.Runs).full * 100:0}% full. {c.StateOf(l.Runs).Word}. {c.StateOf(l.Runs).Why}"); }
        if (c.MyLines.Where(l => l.Runs != null && c.StateOf(l.Runs).Word == "Late" && c.StateOf(l.Runs).Why.Contains("bus lane")).MaxBy(l => l.Runs.Slow) is { } late) { string why = c.StateOf(late.Runs).Why, street = why[(why.IndexOf(" on ") + 4)..why.IndexOf('.')]; float real = late.Runs.Real; c.Free = true; int put = c.Net.Edges.Values.ToList().Count(e => e.Name == street && c.SetExtra(e, RoadOpt.BusLane, true, out _)); c.LineChanged(); Check("the bus lane it asks for makes the line quicker", late.Runs.Real < real - 30, $"{late.Name}, {put} pieces of {street}: {real / 60:0} to {late.Runs.Real / 60:0} minutes a round"); }
        Check("the guesses for the lines there are", n > 0 && a / b is > 0.8 and < 1.25, $"{n} lines, {a:0} said, {b:0} carried, off by {off / Math.Max(1, b) * 100:0}% on the whole; at most {main:0} ms asked, {most:0} ms until the answer");
    }
}
