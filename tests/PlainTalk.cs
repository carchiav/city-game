using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>What holds the city back (--part held) and before and after for road work (--part work), headless with --city file; with a window and --out folder a picture of each.</summary>
public partial class PlainTalk : Node
{
    int _bad; void Check(string n, bool ok, string d = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {d}"); }
    public override async void _Ready() { try { if (ShotRig.Arg("out") is { Length: > 0 } dir) await Pictures(dir); else { BuildingFactory.Init(); if (ShotRig.Arg("part") == "work") Work(); else Held(); } } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "PLAIN TALK GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }
    static void Read(City c) { while (c.Current is { } l) c.Answer(l, l.Choices.Count - 1); }
    static void Days(City c, double days) { double to = c.Day + days; while (c.Day < to) { Read(c); c.StepDay(); c.TrafficDone(); } }

    void Held()
    {
        var all = new HashSet<string>(); void Say(City c, string when) { var top = c.HeldBack(); var l = c.Brakes(); foreach (var b in l) all.Add(b.Text); Check("line and list agree", top == null || top == l[0]); GD.Print($"   {when}: {top?.Text ?? "nothing"}      [{string.Join(", ", l.Take(4).Select(b => $"{b.Key} {b.Much:0.00}"))}]"); }
        string file = ShotRig.Arg("city"); if (file != "")
        {
            var c = SaveGame.Load(file); c.TrafficNow(); Say(c, "opened"); double worst = 0, sum = 0; for (int i = 0; i < 40; i++) c.HeldBack(); GC.Collect(); GD.Print($"   out of work {c.Unemployment * 100:0.0}%, posts empty {c.OpenJobs / Math.Max(1, c.Jobs) * 100:0.0}%, trip {c.AvgCommute:0} min"); for (int i = 0; i < 20; i++) { var sw = System.Diagnostics.Stopwatch.StartNew(); c.HeldBack(); double ms = sw.Elapsed.TotalMilliseconds; if (i > 0) { sum += ms; worst = Math.Max(worst, ms); } } Check("quick enough for every few seconds", worst < 3, $"{sum / 19:0.00} ms, at most {worst:0.00}");
            string was = c.HeldBack()?.Key; int swaps = 0; for (int i = 0; i < int.Parse(ShotRig.Arg("looks", "20")); i++) { Days(c, 2); var b = c.HeldBack(); if (b?.Key != was) { swaps++; was = b?.Key; Say(c, $"CHANGED day {c.Day:0}"); } else if (i % 4 == 3) Say(c, $"day {c.Day:0}"); } Check("no flicker", swaps <= 2, $"{swaps} changes");
            void Must(string n, string key, Action on, Action off) { on(); Check(n, c.HeldBack()?.Key == key, c.HeldBack()?.Text); Say(c, n); off(); }
            c.Free = false; double cash = c.Money; Must("no money", "money", () => c.Money = -5, () => c.Money = cash); float made = c.PowerMade; Must("no power", "power", () => c.PowerMade = c.PowerUsed * 0.5f, () => c.PowerMade = made); float un = c.Unemployment; Must("out of work", "jobs", () => c.Unemployment = 0.5f, () => c.Unemployment = un); int ex = c.Exits; Must("no way out", "exit", () => c.Exits = 0, () => c.Exits = ex);
            var tax = c.Tax.ToArray(); Must("high taxes", "tax", () => { for (int i = 0; i < c.Tax.Length; i++) c.Tax[i] = 25; }, () => tax.CopyTo(c.Tax, 0));
        }
        else
        {
            var c = GoalTest.Town(); Check("nothing to say in an empty town", c.HeldBack() == null); string was = null; int swaps = 0, weeks = 0; while (c.Day < 200) { Days(c, 5); weeks++; var b = c.HeldBack(); if (b?.Key != was) { swaps++; Say(c, $"day {c.Day:0}, {c.Population} people"); was = b?.Key; } } Check("the sentence does not jump about", swaps < weeks / 3, $"{swaps} changes in {weeks} looks"); if (ShotRig.Arg("keep") is { Length: > 0 } to) System.IO.File.WriteAllBytes(to, SaveGame.Bytes(c));
        }
        Check("each sentence fits in two or three lines", all.All(t => t.Length <= 100), $"longest {(all.Count > 0 ? all.MaxBy(t => t.Length) : "")}");
    }

    void Work()
    {
        var c = SaveGame.Load(ShotRig.Arg("city")); c.Free = true; c.TrafficNow(); c.TrafficNow(); var heard = new List<string>(); void Hear(City x) => x.Newsflash += n => { if (n.Text.Contains(": ") && (n.Text.Contains("faster") || n.Text.Contains("slower") || n.Text.Contains("cars a day") || n.Text.Contains("same as before"))) heard.Add(n.Text); }; Hear(c); var times = new List<double>(); City.Timed = (n, ms) => { if (n == "road work") times.Add(ms); };
        // The street is measured here a second time, in another way: piece by piece.
        (float secs, float cars) Street(City x, string name, Rect2 box, float meters) { float len = 0, t = 0, cars = 0; bool two = false; foreach (var e in x.Net.Edges.Values) if (e.Name == name && !e.T.IsRamp && !e.T.IsPath && e.C.Bounds(e.T.Half).Intersects(box)) for (int d = 0; d < (e.T.OneWay ? 1 : 2); d++) { two |= d == 1 || e.T.Fast; len += e.Length; t += e.Time[d]; cars += e.Cars[d] * e.Length; } float m = two ? len / 2 : len; return (t / len * meters, Junctions.Daily(cars / m)); }
        // the worst spots, far from each other, get wider roads
        var spots = new List<Vector2>(); foreach (var (e, _, share) in c.Delays(200))
        {
            if (spots.Count >= 6 || e.T.IsRamp || e.T.Fast || e.T.Wider == null || !c.Net.Edges.ContainsKey(e.Id) || spots.Any(p => p.DistanceTo(e.C.At(0)) < 1300)) continue; var at = e.C.At(0); int did = 0; var why = new Dictionary<string, int>(); foreach (var x in c.Net.Edges.Values.Where(x => x.Name == e.Name && x.C.At(0).DistanceTo(at) < 600).ToList()) if (c.Net.Edges.ContainsKey(x.Id) && x.T.Wider is { } k) if (c.UpgradeRoad(x, RoadType.Of(k), false, out string no)) did++; else if (no != null) why[no] = why.GetValueOrDefault(no) + 1; if (did == 0) { GD.Print($"      {e.Name} ({e.T.Name}) cannot be wider: {string.Join(" | ", why.OrderByDescending(q => q.Value).Take(3).Select(q => $"{q.Key} x{q.Value}"))}"); continue; } spots.Add(at); GD.Print($"   {e.Name} ({e.T.Name}), {share * 100:0.0}% of all time lost: {did} pieces made wider");
        }
        var works = c.Works.ToList(); Check("work close together is one project", spots.Count > 2 && works.Count == spots.Count, $"{spots.Count} places, {works.Count} projects"); foreach (var w in works) GD.Print($"      {City.Usd(w.Paid)}, {w.Streets.Count} streets: {string.Join("; ", w.Streets.Where(s => s.Own).Select(s => $"{s.Name} {s.Meters:0} m, {s.Secs:0} s, {s.Cars:0} cars"))}");
        // work that is taken back leaves nothing
        var far = c.Net.Edges.Values.Where(e => !e.T.IsRamp && !e.T.Fast && e.T.Wider != null && works.All(w => !w.Area.Grow(900).HasPoint(e.C.At(0))) && Junctions.Daily(e.TotalCars) is > 900 and < 3500).OrderBy(e => e.Id).ToList(); int n0 = works.Count; foreach (var e in far) if (c.UpgradeRoad(e, RoadType.Of(e.T.Wider.Value), false, out _)) break; int two = c.Works.Count; c.Undo(); Check("work taken back is forgotten", two == n0 + 1 && c.Works.Count == n0, $"{two}, then {c.Works.Count}");
        // half way: saved and loaded
        Days(c, 9.5); Check("silent while the traffic still changes", heard.Count == 0); static string Of(City.RoadWork w) => $"{w.Area} {w.Day:R} {w.Paid:R} {w.People} {w.Counts} " + string.Join(";", w.Streets.Select(s => $"{s.Name} {s.Box} {s.Meters:R} {s.Secs:R} {s.Cars:R} {s.SumSecs:R} {s.SumCars:R} {s.Seen} {s.Own} {s.Fast}")); var c2 = SaveGame.FromBytes(SaveGame.Bytes(c)); Check("saved and loaded", c2.Works.Count == n0 && c.Works.Select(Of).SequenceEqual(c2.Works.Select(Of)), $"{c.Works[0].Counts} counts so far"); Check("another player does not get it", SaveGame.FromBytes(SaveGame.Lean(c)).Works.Count == 0);
        c = c2; c.Free = true; Hear(c); works = c.Works.ToList(); double left = 0; while (c.Works.Count > 0 && left < 20) { Days(c, 0.5); left += 0.5; } Check("done after two weeks, a line each at most", c.Works.Count == 0 && left < 9 && heard.Count <= n0, $"{left} days more, {heard.Count} lines"); Check("wider roads show", heard.Any(h => h.Contains("faster"))); foreach (var h in heard) GD.Print("      LINE " + h);
        foreach (var w in works) foreach (var s in w.Streets.Where(s => s.Own && s.Seen > 0)) { var x = Street(c, s.Name, s.Box, s.Meters); bool said = heard.Any(h => h.StartsWith(s.Name + ":")); GD.Print($"      {s.Name}: before {s.Secs:0} s, {s.Cars:0} cars; {s.Seen} looks {s.SumSecs / s.Seen:0} s, {s.SumCars / s.Seen:0} cars; measured here now {x.secs:0} s, {x.cars:0}"); if (said) Check("the line agrees with the street", Math.Abs(x.secs - s.SumSecs / s.Seen) < Math.Max(25, s.Secs * 0.3f), s.Name); }
        // small work that changes nothing: nothing is said
        heard.Clear(); int put = 0; spots.Clear(); foreach (var e in far) { if (put >= 10) break; if (!c.Net.Edges.TryGetValue(e.Id, out var x) || x.Length < 60 || spots.Any(p => p.DistanceTo(x.C.At(0)) < 700)) continue; if (c.UpgradeRoad(x, RoadType.Of(x.T.Wider.Value), false, out _)) { spots.Add(x.C.At(0)); put++; } } int many = c.Works.Count; left = 0; while (c.Works.Count > 0 && left < 25) { Days(c, 0.5); left += 0.5; } Check("small work in quiet streets is seldom worth a line", put > 3 && heard.Count <= Math.Max(1, put / 5), $"{put} places, {many} projects, {heard.Count} lines: {string.Join(" | ", heard)}");
        var slow = times.OrderDescending().ToList(); Check("quick", slow.Count > 5 && slow[2] < 3, $"{slow.Count} times, {slow.Average():0.00} ms, the slowest {string.Join(" ", slow.Take(5).Select(t => $"{t:0.0}"))}"); City.Timed = null;
    }
    async Task Wait(double s) => await ToSignal(GetTree().CreateTimer(s, true, false, true), SceneTreeTimer.SignalName.Timeout);
    async Task Pictures(string dir)
    {
        System.IO.Directory.CreateDirectory(dir); DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1600, 900)); string file = ShotRig.Arg("city"); Game.TestCity = () => file.EndsWith(".raw") /* what --keep wrote */ ? SaveGame.FromBytes(System.IO.File.ReadAllBytes(file)) : SaveGame.Load(file); var g = new Game(); AddChild(g); while (g.Life == null || g.Busy || g.City == null) await Wait(0.1); var c = g.City; Read(c); c.Paused = true; await Wait(4.5);
        async Task Shot(string n) { await Wait(1); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng($"{dir}/{n}.png"); }
        Button Seen() => g.Hud.FindChildren("*", "Button", true, false).OfType<Button>().FirstOrDefault(b => b.IsVisibleInTree() && b.Text is "Show me" or "Zones" or "Parks" or "Roads" or "Money" or "Utilities" && b.GetGlobalRect().Position.X < 360 && b.GetGlobalRect().Position.Y < 600);
        var go = Seen(); Check("the sentence is on the screen, or gone where nothing is wrong", go != null == (c.HeldBack() != null), c.HeldBack()?.Text); await Shot("1 held back"); if (go != null) { var from = g.Rig.Focus; go.EmitSignal(BaseButton.SignalName.Pressed); await Wait(2.5); await Shot("2 after the button"); Check("the button did something", g.Rig.Focus.DistanceTo(from) > 5 || g.SelH != null || go.Text != "Show me", $"{g.Rig.Focus.DistanceTo(from):0} m"); g.SelectHood(null); } g.Hud.OpenHelp("now"); await Shot("4 what my city needs"); var first = g.Hud.Lacks().FirstOrDefault().head; Check("line and page say the same first", c.HeldBack() == null || first + "." == c.HeldBack().Text, first); g.Hud.CloseWindow();
        var jam = c.Delays(20).Select(x => x.e).FirstOrDefault(x => !x.T.Fast && !x.T.IsRamp) ?? c.Net.Edges.Values.Where(x => !x.T.IsRamp).MaxBy(x => x.TotalCars); var w = new City.RoadWork { Area = jam.C.Bounds(60), Day = c.Day, People = c.Population }; w.Streets.Add(new City.StreetWas { Name = jam.Name, Box = jam.C.Bounds(200), Meters = 600, Secs = 320, Cars = 15200, SumSecs = 92 * 3, SumCars = 14010 * 3, Seen = 3, Own = true }); if (c.WorkLine(w) is { } l) { c.Say(l.text, 1, l.at); Check("the line", true, l.text); } else Check("the line", false); await Shot("3 before and after"); GD.Print("LOOK DONE");
    }
}
