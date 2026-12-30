using System;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Side goals: offered, taken, reached, missed, refused, saved and loaded, not again within ten years.  --city file also prints what each goal measures there.</summary>
public partial class GoalTest : Node
{
    int _bad; void Check(string n, bool ok, string d = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {d}"); }
    static void Read(City c) { while (c.Current is { } l) c.Answer(l, l.Choices.Count - 1); }
    static bool Offer(City c, int most = 200) { for (int d = 0; d < most; d++) { if (c.Current is { } l) { if (l.Id.StartsWith("side offer")) return true; c.Answer(l, 0); } c.StepDay(); c.TrafficDone(); } return c.Current?.Id.StartsWith("side offer") == true; }
    static bool Month(City c, Func<bool> until, int days) { for (int d = 0; d < days; d++) { c.StepDay(); c.TrafficDone(); if (until()) return true; while (c.Current is { } l && !l.Id.StartsWith("side")) c.Answer(l, 0); } return false; }
    public static City Town()
    {
        var c = City.Founded(Difficulty.Hard, 4); c.Name = "Goals"; for (int i = 0; i < c.Hf.H.Length; i++) c.Hf.H[i] = 14; c.CivicSize = BuildingFactory.CivicSize; c.NameMaker = Names.Make; c.Prepare(); c.Money = 4e8; float ox = 3000, oz = 4096; SimTest.StarterTown(c, ox, oz);
        SimTest.ZoneRect(c, Zone.ResLow, ox + 64, oz - 448, ox + 960, oz - 120); SimTest.ZoneRect(c, Zone.ResMed, ox + 64, oz - 120, ox + 960, oz - 20); SimTest.ZoneRect(c, Zone.ComLow, ox + 64, oz - 60, ox + 960, oz + 60); SimTest.ZoneRect(c, Zone.IndMed, ox + 64, oz + 230, ox + 960, oz + 460); SimTest.ZoneRect(c, Zone.ResMed, ox + 64, oz + 64, ox + 960, oz + 228);
        SimTest.Civic(c, Look.CoalPlant, new Vector2(2000, oz + 120)); SimTest.Civic(c, Look.WaterTower, new Vector2(2400, oz + 60)); SimTest.Civic(c, Look.WaterTower, new Vector2(2500, oz + 60)); return c;
    }
    async System.Threading.Tasks.Task Wait(double s) => await ToSignal(GetTree().CreateTimer(s, true, false, true), SceneTreeTimer.SignalName.Timeout);
    async void Pictures(string dir)
    {
        System.IO.Directory.CreateDirectory(dir); var c = SaveGame.Load(ShotRig.Arg("city")); c.Free = false; c.ChapterNo = 6; c.ChapterDay = c.Day - 200; c.SideLog.Clear(); while (c.Current is { } l) c.Answer(l, 0); Game.TestCity = () => c; var g = new Game(); AddChild(g); while (g.Life == null || g.Busy || g.City != c) await Wait(0.1); await Wait(1); while (c.Current is { } l) c.Answer(l, 0); c.Paused = true;
        async System.Threading.Tasks.Task Shot(string n) { await Wait(1); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng($"{dir}/{n}.png"); }
        c.OfferSide(3); await Shot("1 offer"); c.Answer(c.Current, 0); c.OfferSide(13); c.Answer(c.Current, 0); c.SideLog.Add((6, c.Day - 900, City.SideWon)); c.SideLog.Add((9, c.Day - 500, City.SideMissed)); g.Hud.Show("goals"); await Shot("2 goals"); var s = g.Hud.FindChildren("*", "ScrollContainer", true, false).OfType<ScrollContainer>().Last(x => x.IsVisibleInTree()); s.ScrollVertical = 560; await Shot("3 goals"); s.ScrollVertical = 5000; await Shot("4 goals"); g.Hud.CloseWindow(); await Shot("5 panel");
        c.Aims[0].Need = 99; c.Aims[0].Now = 14; c.Send(FormattableString.Invariant($"side win 3 {c.Aims[0].Grant:0} {c.Aims[0].Grant - c.Aims[0].Paid:0} 17.4 15.2 15.4")); await Shot("6 reached"); c.Answer(c.Current, 0); c.ChapterNo = City.Chapters.Length; c.Aims[0].Need = 33.6f; c.Aims[0].Now = 34.4f; g.Hud.Show("goals"); await Shot("7 all chapters done"); c.ChapterNo = 0; c.ChapterDay = c.Day; c.Aims.Clear(); await Wait(0.5); s = g.Hud.FindChildren("*", "ScrollContainer", true, false).OfType<ScrollContainer>().Last(x => x.IsVisibleInTree()); s.ScrollVertical = 5000; await Shot("8 chapters to come"); GD.Print("LOOK DONE"); GetTree().Quit();
    }
    public override void _Ready()
    {
        if (ShotRig.Arg("out") is { Length: > 0 } dir) { Pictures(dir); return; }
        BuildingFactory.Init(); string file = ShotRig.Arg("city"); if (file != "") { Numbers(SaveGame.Load(file)); Done(); return; }
        Check("fourteen goals, all explained", City.SideGoals.Length == 14 && City.SideGoals.All(g => g.Ways.Length == 3 && g.Counts != null && g.Why != null && g.Ask.Contains("{0}") && g.Months > 0));
        var c = Town(); while (c.Population < 1200 && c.Day < 500) { c.StepDay(); c.TrafficDone(); while (c.Current is { } l) c.Answer(l, l.Id.StartsWith("side") ? 1 : 0); } GD.Print($"  day {c.Day:0}, {c.Population} people"); Numbers(c);
        c.SideLog.Clear(); c.NextSide = 0; c.ChapterNo = City.Chapters.Length; Read(c); bool offered = Offer(c, 70); Check("a letter offers a side goal", offered, c.Current?.Title ?? "no letter"); if (!offered) { Done(); return; }
        // refused
        var o = c.Current; GD.Print("   " + o.Text.Replace("\n", " ")); double cash = c.Money; int k0 = int.Parse(o.Id.Split(' ')[2]); c.Answer(o, 1); Check("no costs nothing", c.Money == cash && c.Aims.Count == 0); Check("the next offer is about three months away", c.NextSide - c.Day is > 80 and < 100, $"{c.NextSide - c.Day:0} days"); Check("a goal that was refused is not offered again", !c.SideFit().Contains(k0)); double day = c.Day; Check("nothing comes before that", !Offer(c, 60));
        // ten years
        int i0 = c.SideLog.FindIndex(l => l.K == k0); c.SideLog[i0] = (k0, c.Day - 3640, City.SideNo); Check("not within ten years", !c.SideFit().Contains(k0)); c.SideLog[i0] = (k0, c.Day - 3660, City.SideNo); Check("again after ten years", c.SideFit().Contains(k0) || !City.SideGoals[k0].Fits(c, City.SideGoals[k0].Now(c)) || c.InSlump && !City.SideGoals[k0].Cheap, $"{c.Population} people, slump {c.InSlump}");
        // taken, saved, reached
        c.SideLog.Clear(); Read(c); c.OfferSide(10); o = c.Current; cash = c.Money; double grant = c.SideGrant(10); c.Answer(o, 0); Check("yes pays a third at once", c.Aims.Count == 1 && Math.Abs(c.Money - cash - City.SideFirst(grant)) < 1, City.Usd(c.Money - cash)); Check("only one at a time in a small city", c.SideMost == 1);
        c.OfferSide(6); var b = SaveGame.FromBytes(SaveGame.Bytes(c)); var r = b.Aims.FirstOrDefault(); Check("saved and loaded: the goal", r != null && r.K == 10 && r.Need == c.Aims[0].Need && r.Paid == c.Aims[0].Paid && r.Day == c.Aims[0].Day && b.NextSide == c.NextSide && b.SideLog.SequenceEqual(c.SideLog)); Check("saved and loaded: the open letter", b.Current?.Text == c.Current?.Text && b.Current != null); c.Answer(c.Current, 1);
        { var old = Town(); var full = SaveGame.Bytes(old); int tail = 1 + 8 + 4 + 4 + 1 /* no areas outside */ + 1 /* no real places */; old = SaveGame.FromBytes(full[..^tail]); Check("a file of format 14 from before side goals opens", old.Aims.Count == 0 && old.NextSide == 150 && old.Net.Edges.Count > 0); }
        var run = c.Aims[0]; run.Need = 1; cash = c.Money; Check("reached at the next month", Month(c, () => c.Aims.Count == 0, 40)); var win = c.Desk.FirstOrDefault(l => l.Id.StartsWith("side win")); Check("a letter says so", win != null, win?.Text.Replace("\n", " ") ?? ""); Check("written down as reached", c.SideLog.Any(l => l.K == 10 && l.How == City.SideWon));
        // months in a row
        Read(c); c.SideLog.Clear(); c.OfferSide(13); c.Answer(c.Current, 0); c.Aims[0].Need = 0; int months = 0, m = c.Date.Month; Month(c, () => { if (c.Date.Month != m) { m = c.Date.Month; months++; } return c.Aims.Count == 0; }, 130); Check("three months in a row take three months", months == 3, $"{months}");
        // missed
        Read(c); c.SideLog.Clear(); c.OfferSide(0); c.Answer(c.Current, 0); double paid = c.Aims[0].Paid; c.Aims[0].Need = 1e9f; c.Aims[0].Day = c.Day - 366; double before = 0; var last = c.Money; Month(c, () => { before = last; last = c.Money; return c.Aims.Count == 0; }, 40); var lose = c.Desk.FirstOrDefault(l => l.Id.StartsWith("side lose")); Check("missed: a letter says so", lose != null && lose.Bad, lose?.Text.Replace("\n", " ") ?? ""); Check("the third goes back", lose != null && double.Parse(lose.Id.Split(' ')[4]) == Math.Round(paid) && last < before - paid * 0.5, $"{City.Usd(last - before)} that month, {City.Usd(paid)} back"); Check("written down as missed", c.SideLog.Any(l => l.K == 0 && l.How == City.SideMissed));
        // slump
        Read(c); c.SideLog.Clear(); c.Shock = -0.2f; Check("in a slump only cheap ones", c.SideFit().All(k => City.SideGoals[k].Cheap), string.Join(", ", c.SideFit().Select(k => City.SideGoals[k].Title))); c.Shock = 0;
        // free cities have no story
        c.Free = true; c.NextSide = 0; Read(c); Check("none in a city without money", !Offer(c, 35)); Done();
    }
    void Numbers(City c) { var sw = System.Diagnostics.Stopwatch.StartNew(); foreach (var g in City.SideGoals) g.Now(c); GD.Print($"   all fourteen measured in {sw.Elapsed.TotalMilliseconds:0.0} ms"); for (int k = 0; k < City.SideGoals.Length; k++) { var g = City.SideGoals[k]; float v = g.Now(c); GD.Print($"   {g.Title,-24} {g.Measure}: {g.Show(v)}, goal {g.Show(g.Need(c, v))}, fits {c.Population >= g.People && g.Fits(c, v)}, {City.Usd(c.SideGrant(k))}"); if (!float.IsFinite(v)) Check("a number", false, g.Title); } foreach (float t in new[] { 0.2f, 0.35f, 0.5f, 0.6f }) GD.Print($"   at {t}: air {c.HomesWhere(i => c.Air[i] >= t):N0}, noise {c.HomesWhere(i => c.Noise[i] >= t):N0}, park {c.HomesWhere(i => c.CovPark[i] >= t):N0}, fire {c.HomesWhere(i => c.CovFire[i] >= t):N0}, police {c.HomesWhere(i => c.CovPolice[i] >= t):N0}, health {c.HomesWhere(i => c.CovHealth[i] >= t):N0} of {c.HomesAll:N0}; empty {c.EmptyHomes:0.000}"); }
    void Done() { GD.Print(_bad == 0 ? "GOALS GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }
}