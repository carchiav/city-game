using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>
/// The tests inside the finished game, for whoever checks it on a computer without the source (a person, or Claude on a Mac). Everything comes after "--":
///   --list 1                      names all tests
///   --suite quick|full|multi|windows|Name,Name   runs them, several at once, each in a game of its own with its own folder for saves: --out folder, --jobs 4, --nowindows 1
///   --test Name [its arguments]   runs one test here
///   --play folder                 the real game, played from outside with short commands (see Hand.cs)
/// The runner writes report.json, report.md, status.json (while it runs) and one log for each test. It ends with 0 when nothing is wrong. The player's own saves and settings are never touched.
/// </summary>
public partial class Suite : Node
{
    static bool _on; const string Home = "CITYGAME_HOME"; /// <summary>This game has a folder of its own, away from the player's cities.</summary>
    public static bool Apart => System.Environment.GetEnvironmentVariable(Home) != null;
    /// <summary>Every test and every played game gets a folder of its own for saves and settings, never the player's.</summary>
    static void Isolate(ProcessStartInfo psi, string home) { Directory.CreateDirectory(home); psi.Environment[Home] = home; foreach (string k in new[] { "APPDATA", "LOCALAPPDATA", "XDG_DATA_HOME", "XDG_CONFIG_HOME", "XDG_CACHE_HOME" }) { string d = Path.Combine(home, k.Contains("LOCAL") || k.Contains("CACHE") ? "l" : "r"); Directory.CreateDirectory(d); psi.Environment[k] = d; } if (OS.GetName() == "macOS") psi.Environment["HOME"] = home; /* a Mac finds Library/Application Support from here */ }
    /// <summary>Starts the same test again in a folder of its own and passes on what it says.</summary>
    partial class Relay : Node
    {
        public override void _Ready()
        {
            bool head = DisplayServer.GetName() == "headless"; if (!head) DisplayServer.WindowSetMode(DisplayServer.WindowMode.Minimized); string home = ShotRig.Arg("home", ShotRig.Arg("play") is { Length: > 0 } p ? Path.Combine(Path.GetFullPath(p), "home") : Path.Combine(Path.GetTempPath(), "City Game test " + System.Environment.ProcessId)); var psi = new ProcessStartInfo(OS.GetExecutablePath()) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true, StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8 };
            Isolate(psi, home); if (head) psi.ArgumentList.Add("--headless"); else { psi.ArgumentList.Add("--windowed"); psi.ArgumentList.Add("--resolution"); psi.ArgumentList.Add("1280x720"); } psi.ArgumentList.Add("--"); foreach (string a in OS.GetCmdlineUserArgs()) psi.ArgumentList.Add(a);
            Task.Run(() => { int code = 4; try { using var p = Process.Start(psi); AppDomain.CurrentDomain.ProcessExit += (_, _) => { try { if (!p.HasExited) p.Kill(true); } catch (Exception) { } }; void Say(string s) { if (s != null) { Console.WriteLine(s); Console.Out.Flush(); } } p.OutputDataReceived += (_, e) => Say(e.Data); p.ErrorDataReceived += (_, e) => Say(e.Data); p.BeginOutputReadLine(); p.BeginErrorReadLine(); while (!p.WaitForExit(500)) { } Thread.Sleep(300); /* not until everybody has let go of its output: the helper of an update waits for this copy to end */ code = p.ExitCode; } catch (Exception e) { Console.WriteLine("BAD  could not be started: " + e.Message); } Callable.From(() => GetTree().Quit(code)).CallDeferred(); });
        }
    }
    /// <summary>Called when the game starts. True: a test runs, and the game itself stays away.</summary>
    public static bool Start(Node at)
    {
        if (_on || Game.TestCity != null) return false; string test = ShotRig.Arg("test"), play = ShotRig.Arg("play"); if (test == "" && play == "" && ShotRig.Arg("suite") == "" && ShotRig.Arg("list") == "") return false; _on = true; Node n = new Suite(); string home = System.Environment.GetEnvironmentVariable(Home);
        if (test != "" || play != "") { if (home == null && !OS.HasFeature("editor")) { at.GetTree().Root.CallDeferred(Node.MethodName.AddChild, new Relay()); return true; } if (home != null && !Path.GetFullPath(OS.GetUserDataDir()).StartsWith(Path.GetFullPath(home))) { GD.Print($"BAD  this test would use the player's own folder {OS.GetUserDataDir()}, so it does not run"); at.GetTree().Quit(3); return true; } }
        if (play != "" || test != "") { string name = play != "" ? "Hand" : test; var t = typeof(Suite).Assembly.GetType("CityGame." + name); if (t == null || !typeof(Node).IsAssignableFrom(t) || t.GetConstructor(Type.EmptyTypes) == null) { GD.Print($"BAD  there is no test called {name}"); at.GetTree().Quit(2); return true; } n = (Node)Activator.CreateInstance(t); n.Name = name; }
        at.GetTree().Root.CallDeferred(Node.MethodName.AddChild, n); return true;
    }

    /// <summary>One test. {town} is a town the suite grows first, {out} its folder. Known: it complains without a new fault, and why.</summary>
    public record Test(string Name, string Args = "", string In = "quick", bool Window = false, int Secs = 120, bool Alone = false, string Known = null, string About = "", int Group = 0) { public string Label => Args == "" ? Name : $"{Name} {Args}"; public bool NeedsTown => Args.Contains("{town}"); }
    public static readonly Test[] All =
    {
        new("SimTest", About: "six years of a town: growth, money, traffic, broken paths"), new("MoveTest", About: "moving buildings"), new("ToolTest", About: "tools and undo"), new("Joins", About: "every road type joined to every other"), new("HoodTest", "--only small", About: "neighborhoods"), new("DisasterTest", "--part quake,fire", About: "how strong earthquakes and wildfires are"), new("DisasterTest", "--part share,save --city {town}", "quick multi", About: "disasters in a shared and a saved city"), new("LineTest", About: "transit lines"), new("LineDraw", About: "drawing lines with clicks, undo, and the forecast"), new("Letters", About: "letters and stories"), new("TutorialTest", Secs: 180, About: "every step of the tutorial, and that it saves nothing"), new("BeyondTest", Secs: 180, About: "places outside the map: jobs, workers, saving"), new("GoalTest", About: "side goals: offered, taken, reached, missed, saved"), new("Start", About: "starting every kind of map"),
        new("Spill", About: "queues that back up"), new("Subway", About: "tunnels, stations, trains"), new("DriveTest", Secs: 240, About: "driveways"), new("LeftIn", About: "into and out of lots from the right lane"), new("TurnAround", "--secs 28 --road Road4,RoadWide,Avenue", Secs: 150, About: "turning around at a light"), new("ClockTest", "--city {town}", About: "time of day"), new("LevelRoad", "--part climb", About: "level roads over hills"), new("DrawPen", About: "drawing roads: pull, bend, by hand, ramps"), new("DrawOver", About: "drawing over a road turns it into another kind"), new("HopTest", About: "bridges by themselves"), new("CurveTest", About: "curves and chains of curves"), new("LaneStretch", About: "a lane more or less on a part of a road"), new("GridPen", About: "block grids"), new("MoveJoint", "--city {town}", About: "junctions, ends and bends dragged somewhere else, and undone"), new("TrayCount", About: "the road tray: nothing lost, not too much of it"), new("ForecastTest", "--part same --city {town}", Secs: 180, About: "looking at the forecast of a road changes nothing in the city"), new("UniqueTest", About: "unique and odd buildings"), new("ExactType", About: "zones for one building type"), new("ArrowTest", "--city {town}", About: "arrows on the road say what the lanes do"), new("TreeBrushTest", "--city {town} --slow 8", About: "trees keep clear of everything built"), new("ParkFarTest", "--city {town}", About: "parking in the next neighborhood"), new("DiamondJoin", "--part joins", About: "one-way roads at a diverging diamond"), new("FireNext", "--part rules", About: "fire crews"), new("Memory", About: "memory that is not given back"),
        new("RoomTest", "--part rooms", "quick multi", About: "the room server: codes, data through a room, rude visitors"), new("RoomTest", "--part updates", "quick multi", About: "new versions: signed notes, downloads that break off, the swap"), new("PartTest", "--part rules", "full", About: "freeways that part and join: every lane leads somewhere"), new("SignTest", "", "full", About: "signs over the streets through building, undo and saving"), new("CareTest", "--care good --years 2", "full", About: "a town with schools and doctors"), new("CrossPlay", "--part make --dir {out}/cross", "quick", About: "a shared city written down for another kind of computer"), new("Together", "--city {town} --part build", "quick multi", About: "host and two guests in one process build at once"), new("Together", "--city {town} --part undo", "quick multi", About: "undo with others in the city"), new("Together", "--city {town} --part run --secs 30", "quick multi", About: "a shared city runs on and stays the same"), new("Together", "--city {town} --part traffic", "quick multi", About: "traffic sent to the guests"), new("Together", "--city {town} --part mix --seed 1", "quick multi", About: "three players do random things at the same spots"), new("Together", "--city {town} --part mix --seed 2 --late 6", "multi", About: "the same over a slow connection"),
        new("Players", "--role host --city {town} --meet {out}/meet --cap 90", "multi windows", true, 240, Group: 1, About: "three real games, connected: the host"), new("Players", "--role one --meet {out}/meet --cap 90", "multi windows", true, 240, Group: 1, About: "first guest"), new("Players", "--role two --meet {out}/meet --cap 90", "multi windows", true, 240, Group: 1, About: "second guest"),
        new("Players", "--part rude --role host --city {town} --city2 {town} --meet {out}/rude --port 27640 --cap 90", "multi windows", true, 240, Group: 2, About: "lost connections: the host"), new("Players", "--part rude --role one --meet {out}/rude --port 27640 --cap 90", "multi windows", true, 240, Group: 2, About: "a guest"), new("Players", "--part rude --role two --meet {out}/rude --port 27640 --cap 90", "multi windows", true, 240, Group: 2, About: "a guest whose game dies on purpose"), new("Players", "--part rude --role two --again 1 --meet {out}/rude --port 27640 --cap 90", "multi windows", true, 240, Group: 2, About: "and who comes back"),
        new("Show", "--days 400 --only 01,02,05,12,15 --out {out}/pictures", "windows", true, 240, About: "a new town with pictures to look at"), new("Play", "", "windows", true, 240, true, About: "real clicks: roads, zones, menus"), new("Menus", "--city {town} --out {out}/menus", "windows", true, 180, About: "every tray of the bottom bar"), new("Scroll", "", "windows", true, 180, About: "scrolling panels"), new("Street", "", "windows", true, 240, Known: "cars that touch or leave the circle slowly change from run to run (#180): repeat it before you believe it", About: "cars on streets, in circles and jams"), new("LabelTest", "--city {town}", "windows", true, 180, Known: "made for a city with many neighborhoods; a small town has too few names", About: "names of neighborhoods"),
        new("HoodTest", "--only big", "full", Secs: 240), new("Balance", "", "full", Secs: 240, About: "starting money"), new("Ramps", "", "full", Secs: 240, About: "ramps and merging"), new("Jams", "", "full", Secs: 240), new("Checks", "--only ramps", "full", Secs: 240), new("Crush", "", "full", Secs: 240, About: "jams have consequences"), new("Weave", "--part rules", "full", Secs: 240, About: "merge lanes"), new("TwinMerge", "--part rules", "full", Secs: 240, About: "two lanes join a freeway"), new("FreewayLanes", "--part rules", "full", Secs: 240), new("RampGap", "", "full", Secs: 240), new("MergeJam", "", "full", Secs: 240, About: "a crawling freeway lets cars in"), new("Lights", "", "full", Secs: 240, About: "green time and green waves"), new("TruckTurn", "", "full", Secs: 240, About: "trucks and cars turn side by side"), new("LiftFare", "--city {town}", "full", Secs: 240, About: "a lift costs money"), new("Corners", "--city {town}", "full", Secs: 240, About: "lots keep out of bends"), new("Heights", "--city {town}", "full", Secs: 240), new("Raze", "", "full", Secs: 240), new("Stubs", "--city {town}", "full", Secs: 240),
    };

    readonly object _lock = new(); readonly List<Dictionary<string, object>> _done = new(); string _out, _town; int _all; Stopwatch _sw = Stopwatch.StartNew(); bool _mac = OS.GetName() == "macOS"; readonly SemaphoreSlim _windows = new(3); readonly HashSet<int> _lanes = new();
    public override void _Ready()
    {
        if (ShotRig.Arg("list") != "") { foreach (var t in All.Where(t => t.In != "never")) GD.Print($"{t.Label,-78} {t.In,-14} {(t.Window ? "window  " : "        ")}{t.About}"); GetTree().Quit(); return; }
        string what = ShotRig.Arg("suite"); _out = Path.GetFullPath(ShotRig.Arg("out", Path.Combine(OS.GetUserDataDir(), "tests"))); Directory.CreateDirectory(_out); foreach (string d in new[] { "cross", "meet", "rude", "pictures", "menus", "logs" }) Directory.CreateDirectory(Path.Combine(_out, d));
        bool blind = ShotRig.Arg("nowindows") != "" || DisplayServer.GetName() == "headless" && ShotRig.Arg("windows") == "" || ShotRig.Arg("blind") != ""; /* three games at once are too much for weak graphics: without windows they show the same */
        var picks = All.Select(t => t.Group > 0 && blind ? t with { Window = false } : t).Where(t => t.In != "never" && (what == "full" || what.Split(',').Any(w => t.In.Split(' ').Contains(w) || t.Name.Equals(w, StringComparison.OrdinalIgnoreCase)))).ToList(); bool none = ShotRig.Arg("nowindows") != "" || DisplayServer.GetName() == "headless" && ShotRig.Arg("windows") == ""; var left = none ? picks.Where(t => t.Window).ToList() : new(); picks.RemoveAll(left.Contains);
        foreach (var t in left) Note(t, "skipped", 0, 0, new() { "needs a window" }, ""); _all = picks.Count + left.Count; GD.Print($"{picks.Count} tests, {left.Count} left out for want of a window. Reports go to {_out}"); int jobs = Math.Clamp(int.Parse(ShotRig.Arg("jobs", Math.Clamp(System.Environment.ProcessorCount / 3, 1, 6).ToString())), 1, 12);
        Task.Run(() => { try { Everything(picks, jobs); } catch (Exception e) { Console.WriteLine("BAD  the suite itself stopped: " + e); lock (_lock) _done.Add(new() { ["test"] = "suite", ["result"] = "bad", ["problems"] = new[] { e.ToString() } }); } Callable.From(End).CallDeferred(); });
    }

    void Everything(List<Test> picks, int jobs)
    {
        if (picks.Any(t => t.NeedsTown)) { _town = Path.Combine(_out, "town.city"); var make = new Test("MakeTown", "--to {out}/town.city --days 500", Secs: 300, About: "grows the town the other tests use"); _all++; if (File.Exists(_town)) File.Delete(_town); Run(make); if (!File.Exists(_town)) { foreach (var t in picks.Where(t => t.NeedsTown || t.Group > 0)) Note(t, "skipped", 0, 0, new() { "there is no town" }, ""); picks.RemoveAll(t => t.NeedsTown || t.Group > 0); } }
        Parallel.ForEach(picks.Where(t => !t.Window && !t.Alone && t.Group == 0), new ParallelOptions { MaxDegreeOfParallelism = jobs }, t => Run(t)); foreach (var g in picks.Where(t => t.Group > 0).GroupBy(t => t.Group)) Task.WaitAll(g.Select(t => Task.Factory.StartNew(() => Run(t), TaskCreationOptions.LongRunning)).ToArray());
        Parallel.ForEach(picks.Where(t => t.Window && !t.Alone && t.Group == 0), new ParallelOptions { MaxDegreeOfParallelism = Math.Min(2, jobs) }, t => Run(t)); foreach (var t in picks.Where(t => t.Alone)) Run(t);
    }

    static readonly Regex Wrong = new(@"^\s*BAD\b|\bPROBLEMS\b|\bFAILED\b|^FAIL\b|Unhandled|System\.\w*Exception|handle_crash|Program crashed"), Engine_ = new(@"^\s*(ERROR|SCRIPT ERROR|USER ERROR)"), Fine = new(@"^\s*0 PROBLEMS");
    void Run(Test t)
    {
        int lane; lock (_lanes) { lane = 0; while (!_lanes.Add(lane)) lane++; } var sw = Stopwatch.StartNew(); var lines = new List<string>(); int code = -1; bool late = false; string log = Path.Combine(_out, "logs", Regex.Replace(t.Label.Replace(" {out}", " ").Replace("{town}", "town"), @"[^\w\-]+", " ").Trim() + ".txt");
        try
        {
            string home = Path.Combine(_out, "lanes", lane.ToString()); var psi = new ProcessStartInfo(OS.GetExecutablePath()) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true, StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8 };
            Isolate(psi, home);
            if (OS.HasFeature("editor")) { psi.ArgumentList.Add("--path"); psi.ArgumentList.Add(ProjectSettings.GlobalizePath("res://")); } if (!t.Window) psi.ArgumentList.Add("--headless"); else { psi.ArgumentList.Add("--windowed"); psi.ArgumentList.Add("--resolution"); psi.ArgumentList.Add("1280x720"); } string driver = ShotRig.Arg("driver"); if (t.Window && driver != "") { psi.ArgumentList.Add("--rendering-driver"); psi.ArgumentList.Add(driver); } psi.ArgumentList.Add("--"); psi.ArgumentList.Add("--test"); psi.ArgumentList.Add(t.Name);
            foreach (string a in t.Args.Split(' ', StringSplitOptions.RemoveEmptyEntries)) psi.ArgumentList.Add(a.Replace("{town}", _town ?? "").Replace("{out}", _out)); if (t.Window && !t.Args.Contains("--out")) { string pics = Path.Combine(_out, "pictures", t.Name); Directory.CreateDirectory(pics); psi.ArgumentList.Add("--out"); psi.ArgumentList.Add(pics); }
            using var p = Process.Start(psi); void Line(string s) { if (s != null) lock (lines) lines.Add(s); } p.OutputDataReceived += (_, e) => Line(e.Data); p.ErrorDataReceived += (_, e) => Line(e.Data); p.BeginOutputReadLine(); p.BeginErrorReadLine(); int most = (int)(t.Secs * double.Parse(ShotRig.Arg("slow", "1"), System.Globalization.CultureInfo.InvariantCulture)); if (!p.WaitForExit(most * 1000)) { late = true; p.Kill(true); } p.WaitForExit(); code = p.ExitCode;
        }
        catch (Exception e) { lines.Add("BAD  could not be started: " + e.Message); }
        finally { lock (_lanes) _lanes.Remove(lane); }
        List<string> l; lock (lines) l = lines.ToList(); File.WriteAllLines(log, l); bool dies = l.Any(x => x.Contains("GOOD (now it dies)") || x.StartsWith("PLAYERS GOOD") && t.Args.Contains("rude")); var bad = l.Where(x => Wrong.IsMatch(x) && !Fine.IsMatch(x)).Take(20).ToList(); if (late) bad.Insert(0, $"stopped after {sw.Elapsed.TotalSeconds:0} s"); else if (code != 0 && !dies) bad.Insert(0, $"ended with {code}"); if (l.Count < 3 && !late && !dies) bad.Add("said nothing"); Note(t, bad.Count == 0 ? "good" : t.Known != null ? "known" : late ? "late" : "bad", sw.Elapsed.TotalSeconds, code, bad, log, l.Count(x => Engine_.IsMatch(x)), l.Where(x => Engine_.IsMatch(x)).Distinct().Take(5).ToList());
    }

    void Note(Test t, string result, double secs, int code, List<string> bad, string log, int errors = 0, List<string> first = null)
    {
        lock (_lock)
        {
            _done.Add(new() { ["test"] = t.Name, ["arguments"] = t.Args, ["about"] = t.About, ["result"] = result, ["seconds"] = Math.Round(secs, 1), ["exit"] = code, ["problems"] = bad, ["note"] = t.Known, ["engine_errors"] = errors, ["first_engine_errors"] = first ?? new(), ["log"] = log }); Console.WriteLine($"{result,-8} {secs,5:0} s  {t.Label}{(bad.Count > 0 ? "   " + string.Join(" | ", bad.Take(3).Select(b => b.Trim()[..Math.Min(160, b.Trim().Length)])) : "")}"); Console.Out.Flush();
            File.WriteAllText(Path.Combine(_out, "status.json"), JsonSerializer.Serialize(new { finished = false, done = _done.Count, of = _all, seconds = Math.Round(_sw.Elapsed.TotalSeconds) }));
        }
    }
    void End()
    {
        int N(string r) => _done.Count(d => (string)d["result"] == r); int wrong = N("bad") + N("late"); var info = new Dictionary<string, object> { ["game"] = (string)ProjectSettings.GetSetting("application/config/version"), ["system"] = $"{OS.GetName()} {OS.GetVersion()}", ["processor"] = $"{System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture} {OS.GetProcessorName()}, {System.Environment.ProcessorCount} threads", ["graphics"] = RenderingServer.GetVideoAdapterName(), ["when"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm"), ["seconds"] = Math.Round(_sw.Elapsed.TotalSeconds), ["good"] = N("good"), ["bad"] = N("bad"), ["late"] = N("late"), ["known"] = N("known"), ["skipped"] = N("skipped"), ["tests"] = _done };
        File.WriteAllText(Path.Combine(_out, "report.json"), JsonSerializer.Serialize(info, new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping })); File.WriteAllText(Path.Combine(_out, "status.json"), JsonSerializer.Serialize(new { finished = true, done = _done.Count, of = _all, wrong }));
        var s = new StringBuilder($"# City Game {info["game"]}: test report\n\n{info["system"]}, {info["processor"]}, {info["graphics"]}\n\n{N("good")} good, {N("bad")} bad, {N("late")} too slow or stuck, {N("known")} complain for a known reason, {N("skipped")} left out. {info["seconds"]} s.\n\n| Result | Test | Seconds | What |\n|---|---|---|---|\n"); foreach (var d in _done.OrderBy(d => (string)d["result"] switch { "bad" => 0, "late" => 1, "known" => 2, "skipped" => 3, _ => 4 })) s.Append($"| {d["result"]} | {d["test"]} {d.GetValueOrDefault("arguments")} | {d.GetValueOrDefault("seconds")} | {string.Join("; ", ((IEnumerable<string>)d["problems"]).Take(4)).Replace("|", "/")} {d.GetValueOrDefault("note")} |\n"); File.WriteAllText(Path.Combine(_out, "report.md"), s.ToString());
        try { Directory.Delete(Path.Combine(_out, "lanes"), true); } catch (Exception) { } GD.Print($"{(wrong == 0 ? "SUITE GOOD" : $"{wrong} PROBLEMS")}: {N("good")} good, {N("bad")} bad, {N("late")} late, {N("known")} known, {N("skipped")} left out. {Path.Combine(_out, "report.md")}"); GetTree().Quit(wrong == 0 ? 0 : 1);
    }
}

/// <summary>Grows a small town and writes it down: --to file --days 500.</summary>
public partial class MakeTown : Node3D
{
    public override void _Ready() { try { var c = CityGame.Show.Make(); string f = ShotRig.Arg("to"); SaveGame.Save(c, "suite town").Wait(); File.Copy(Path.Combine(SaveGame.Dir, "suite town.city"), f, true); var q = SaveGame.Load(f); GD.Print($"{(q.Population == c.Population && q.Net.Edges.Count == c.Net.Edges.Count ? "TOWN GOOD" : "BAD  not the same after opening")}: {q.Population:N0} people, {q.Net.Edges.Count} roads, {q.Buildings.Count} buildings"); } catch (Exception e) { GD.Print("BAD  stopped: " + e); } GetTree().Quit(); }
}

/// <summary>
/// Whether two kinds of computers can share a city. --part make --dir folder: a host writes down its city, its traffic and everything it would send for a while, and what the city looks like at the end. --part read --dir folder, on the other computer: joins that city as a guest from the same bytes, compares, builds a road and writes down its save and its answer. --part back --dir folder, on the first one again: opens that save and takes the answer.
/// </summary>
public partial class CrossPlay : Node3D
{
    int _bad; void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    public override void _Ready() { try { string d = ShotRig.Arg("dir"); Directory.CreateDirectory(d); switch (ShotRig.Arg("part", "make")) { case "make": Make(d); break; case "read": Read(d); break; default: Back(d); break; } } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "CROSS PLAY GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }
    static RoadEdge Road(City c, int salt, float len, RoadKind k)
    {
        var r = new Random(salt); for (int i = 0; i < 6000; i++) { var p = new Vector2(400 + (float)r.NextDouble() * (W.Size - 800), 400 + (float)r.NextDouble() * (W.Size - 800)); var q = p + Curve2.Unit((float)r.NextDouble() * 6.28f) * len; var m = (p + q) / 2; if (!W.Inside(q.X, q.Y, 60) || c.Net.Nearest(m, len * 0.5f + 90, out _) != null || c.Hf.Sample(p.X, p.Y) < 2 || c.Hf.Sample(q.X, q.Y) < 2 || MathF.Abs(c.Hf.Sample(p.X, p.Y) - c.Hf.Sample(q.X, q.Y)) > 9) continue; var pl = c.Planner.Plan(new List<Curve2> { Curve2.Line(p, q) }, RoadType.Of(k), 0, 0); if (pl.Ok) return c.BuildRoad(pl).FirstOrDefault(); } return null;
    }
    static string State(City c, City.Sync s) => $"{OS.GetName()} {System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture}|{Session.Version}|{c.Population}|{Math.Round(c.Money)}|{c.Net.Edges.Count}|{c.Buildings.Count}|{s.Digest()}|{s.Plots()}";
    void Same(string mine, string theirs) { var a = mine.Split('|'); var b = theirs.Split('|'); GD.Print($"here {a[0]}, there {b[0]}"); Check("the same version", a[1] == b[1], $"{a[1]} {b[1]}"); Check("people, money, roads and buildings", a[2] == b[2] && a[3] == b[3] && a[4] == b[4] && a[5] == b[5], $"{string.Join(" ", a[2..6])} and {string.Join(" ", b[2..6])}"); var off = a[6].Split(' ').Except(b[6].Split(' ')).Select(x => x.Split(':')[0]).ToList(); int plots = a[7].Split(';').Except(b[7].Split(';')).Count(); Check("every kind of piece", off.All(x => x == "Zones") && plots <= 3, $"{(off.Count == 0 ? "all the same" : string.Join(", ", off) + " differ")}, {plots} squares with other plots"); }
    void Make(string d)
    {
        var c0 = CityGame.Show.Make(); var bytes = SaveGame.Bytes(c0); var h = SaveGame.FromBytes(bytes); h.TrafficNow(); h.Money = 5e8; bytes = SaveGame.Bytes(h); h = SaveGame.FromBytes(bytes); h.TrafficNow(); var traffic = h.SendTraffic().Result; h.Shared = true; h.TakeSeat(0, 3); var s = new City.Sync(h, false); var sent = new List<byte[]>(); h.Paused = false; h.Speed = 3;
        for (int i = 0; i < 160; i++) { if (i is 8 or 40 or 70) { var e = Road(h, i, 180, i == 8 ? RoadKind.Road : i == 40 ? RoadKind.Avenue : RoadKind.Highway); Check($"the host builds {(i == 8 ? "a road" : i == 40 ? "an avenue" : "a highway")}", e != null); if (e != null && i < 70) h.PaintZone(h.Zones.CellsIn(e.C.Bounds(40)).Where(q => q.B == null && q.Zone == Zone.None).ToList(), Zone.ResMed); } if (i < 110) for (int k = 0; k < 15; k++) h.Tick(1 / 60f); else h.Paused = true; sent.Add(s.Pulse()); }
        using var w = new BinaryWriter(File.Create(Path.Combine(d, "shared.bin"))); void Put(byte[] b) { b = Wire.Pack(b, true); w.Write(b.Length); w.Write(b); } Put(bytes); Put(traffic); w.Write(sent.Count); foreach (var b in sent) Put(b); File.WriteAllText(Path.Combine(d, "state.txt"), State(h, s)); GD.Print($"{h.Population:N0} people, {sent.Count} pulses, {w.BaseStream.Length / 1048576.0:0.0} MB");
        w.Flush(); w.Dispose(); var (g, gs) = Join(d); Same(State(g, gs), File.ReadAllText(Path.Combine(d, "state.txt")));
    }
    (City, City.Sync) Join(string d)
    {
        using var r = new BinaryReader(File.OpenRead(Path.Combine(d, "shared.bin"))); byte[] Get() => Wire.Open(r.ReadBytes(r.ReadInt32()), 0, 1 << 28); var g = SaveGame.FromBytes(Get()); g.Guest = g.Shared = true; g.TakeSeat(1, Session.Top); g.TakeTraffic(Get()); var sw = Stopwatch.StartNew(); while (!g.Counted && sw.Elapsed.TotalSeconds < 60) { g.PumpTraffic(); Thread.Sleep(1); } Check("the traffic comes over", g.Counted && g.Traffic.Trips.Count > 0, $"{g.Traffic.Trips.Count:N0} trips"); var s = new City.Sync(g, true); int n = r.ReadInt32(); for (int i = 0; i < n; i++) s.FromHost(0, Get()); return (g, s);
    }
    void Read(string d)
    {
        var (g, s) = Join(d); Same(State(g, s), File.ReadAllText(Path.Combine(d, "state.txt"))); s.Pulse(); var save = SaveGame.Bytes(g); var e = Road(g, 500, 170, RoadKind.Road); Check("a guest builds a road", e != null); var say = s.Pulse(); Check("and says so", say != null); using var w = new BinaryWriter(File.Create(Path.Combine(d, "answer.bin"))); w.Write(save.Length); w.Write(save); w.Write(say.Length); w.Write(say); w.Write(e.Id); w.Write(g.Net.Edges.Count); w.Write(g.Population); w.Write(OS.GetName());
    }
    void Back(string d)
    {
        using var r = new BinaryReader(File.OpenRead(Path.Combine(d, "answer.bin"))); var h = SaveGame.FromBytes(r.ReadBytes(r.ReadInt32())); var say = r.ReadBytes(r.ReadInt32()); int id = r.ReadInt32(), n = r.ReadInt32(), people = r.ReadInt32(); GD.Print($"a save and an answer from {r.ReadString()}, read on {OS.GetName()}"); Check("the save opens here", h.Population == people, $"{h.Population:N0} people"); h.Shared = true; h.TakeSeat(0, 3); var s = new City.Sync(h, false); s.FromGuest(say); Check("the guest's road is built here", h.Net.Edges.ContainsKey(id) && h.Net.Edges.Count == n, $"road {id}, {h.Net.Edges.Count} and {n} roads");
    }
}

/// <summary>Joins a city that a person has opened on another computer, watches it and says how it goes: --at address --secs 60 --name Claude --build 0|1 (1 builds one road and takes it back) --out folder.</summary>
public partial class JoinCheck : Node3D
{
    int _bad; Game _g; void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); } async Task Frame() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); async Task<bool> Until(Func<bool> f, double s) { var t = Stopwatch.StartNew(); while (t.Elapsed.TotalSeconds < s) { if (f()) return true; await Frame(); } return f(); }
    public override async void _Ready() { try { await All(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "JOIN GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(_bad == 0 ? 0 : 1); }
    async Task All()
    {
        string at = ShotRig.Arg("at"), o = ShotRig.Arg("out"), open = ShotRig.Arg("host"); double secs = double.Parse(ShotRig.Arg("secs", "60"), System.Globalization.CultureInfo.InvariantCulture); async Task Shot(string n) { if (o == "" || DisplayServer.GetName() == "headless") return; Directory.CreateDirectory(o); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(Path.Combine(o, n + ".png")); }
        if (open != "") Game.TestCity = () => SaveGame.Load(open); _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); Settings.Player = ShotRig.Arg("name", "Claude"); var P = _g.Party; if (open != "") { await Invite(secs, Shot); return; } if (at == "") { _g.Hud.OpenJoin(); Check("a city shows up in the network", await Until(() => _g.Hud.FoundCities > 0, 15)); await Shot("found"); return; }
        P.Join(at); string was = ""; if (!await Until(() => { if (P.Status != was) GD.Print($"--   {was = P.Status}"); return P.Joined && !_g.Busy && P.Sync != null; }, 180)) { Check("gets into the city", false, P.Status); return; } var c = _g.City; GD.Print($"in {c.Name}: {c.Population:N0} people, {c.Net.Edges.Count:N0} roads, with {string.Join(", ", P.Others.Select(p => p.Name))}"); await Shot("joined"); var t = Stopwatch.StartNew(); double next = 10, day = c.Day; double worst = 0; int frames = 0;
        if (ShotRig.Arg("build") == "1") { var e = CrossRoad(c); Check("builds a road", e != null); await Until(() => false, 4); if (e != null) { Check("it is still there", c.Net.Edges.ContainsKey(e.Id)); string u = c.Undo(); Check("and takes it back", !c.Net.Edges.ContainsKey(e.Id), u); } }
        while (t.Elapsed.TotalSeconds < secs && P.On) { await Frame(); frames++; worst = Math.Max(worst, GetProcessDeltaTime() * 1000); if (t.Elapsed.TotalSeconds > next) { next += 10; GD.Print($"--   {t.Elapsed.TotalSeconds:0} s: day {c.Day:0.0}, {c.Population:N0} people, {_g.FrameMs:0.0} ms a frame, put right: {string.Join(", ", P.Sync.Righted.Select(q => $"{q.Key} {q.Value}"))}"); } } Check("still connected at the end", P.On, P.Status); GD.Print($"{frames / Math.Max(1, t.Elapsed.TotalSeconds):0} frames a second, longest {worst:0} ms, {c.Day - day:0.0} days went by"); await Shot("at the end"); P.Stop(false);
    }
    /// <summary>--host file: opens that city to others, lets everybody in and says what happens. The file itself is never written.</summary>
    async Task Invite(double secs, Func<string, Task> shot)
    {
        var P = _g.Party; string no = P.Host(int.Parse(ShotRig.Arg("port", Session.Port.ToString()))); Check("the city is open to others", no == null, no ?? P.Address); if (no != null) return; var c = _g.City; c.Paused = false; var t = Stopwatch.StartNew(); double next = 10; int most = 0, roads = c.Net.Edges.Count; string was = "";
        while (t.Elapsed.TotalSeconds < secs) { await Frame(); foreach (var k in P.Knocking.Where(k => k.Name != "").ToArray()) P.Let(k, true); string who = string.Join(", ", P.Others.Select(p => $"{p.Name}{(p.In ? "" : " (coming in)")}")); if (who != was) { GD.Print($"--   {t.Elapsed.TotalSeconds:0} s, here now: {(who == "" ? "nobody" : who)}"); was = who; if (P.Others.Any(p => p.In)) await shot($"guests {++most}"); } if (c.Net.Edges.Count != roads) { GD.Print($"--   roads: {roads} -> {c.Net.Edges.Count}"); roads = c.Net.Edges.Count; } if (t.Elapsed.TotalSeconds > next) { next += 10; GD.Print($"--   {t.Elapsed.TotalSeconds:0} s: day {c.Day:0.0}, {c.Population:N0} people, {_g.FrameMs:0.0} ms a frame"); } }
        Check("somebody was here", most > 0); P.Stop(false);
    }
    static RoadEdge CrossRoad(City c) { var r = new Random(7); for (int i = 0; i < 6000; i++) { var p = new Vector2(400 + (float)r.NextDouble() * (W.Size - 800), 400 + (float)r.NextDouble() * (W.Size - 800)); var q = p + Curve2.Unit((float)r.NextDouble() * 6.28f) * 150; if (!W.Inside(q.X, q.Y, 60) || c.Net.Nearest((p + q) / 2, 170, out _) != null || c.BuildingsIn(new Rect2((p + q) / 2, Vector2.Zero).Grow(110)).Any()) continue; var pl = c.Planner.Plan(new List<Curve2> { Curve2.Line(p, q) }, RoadType.Of(RoadKind.Street), 0, 0); if (pl.Ok) return c.BuildRoad(pl).FirstOrDefault(); } return null; }
}