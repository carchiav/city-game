using System;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Places outside the city: nothing jumps when they are first named, more work out there takes more people, none come without a road, saved and loaded, back to automatic.  --city file; with --out folder and a window also pictures.</summary>
public partial class BeyondTest : Node
{
    int _bad; void Check(string n, bool ok, string d = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {d}"); }
    static City Town() { if (ShotRig.Arg("city") is { Length: > 0 } f) return SaveGame.Load(f); var c = GoalTest.Town(); while (c.Population < 1500 && c.Day < 600) { c.StepDay(); c.TrafficDone(); while (c.Current is { } l) c.Answer(l, l.Id.StartsWith("side") ? 1 : 0); } return c; }
    static void Days(City c, int n) { for (int i = 0; i < n; i++) { c.StepDay(); c.TrafficDone(); while (c.Current is { } l) c.Answer(l, l.Id.StartsWith("side") ? 1 : 0); } }
    static (float o, float i) Now(City c) { c.WorkNow(); return (c.OutCommuters, c.InCommuters); }
    public override void _Ready()
    {
        if (ShotRig.Arg("out") is { Length: > 0 } dir) { Pictures(dir); return; }
        BuildingFactory.Init(); var c = Town(); c.TrafficNow(); GD.Print($"  {c.Population:N0} people, {c.Exits} roads off the map"); var a = Now(c); GD.Print($"  automatic: {a.o:N0} out, {a.i:N0} in"); Check("without areas nothing is written", c.Areas.Count == 0);
        c.NameAreas(); c.TrafficNow(); var b = Now(c); Check("named: every road leads somewhere", c.Areas.Count > 0 && c.WaysOut().All(w => c.AreaAt(w.spot) >= 0), string.Join(", ", c.Areas.Select(x => $"{x.Name} {x.Jobs:N0} jobs, {x.Workers:N0} workers, {x.Ways.Count} roads"))); Check("nothing jumps", Near(a.o, b.o) && Near(a.i, b.i), $"{b.o:N0} out, {b.i:N0} in");
        var x0 = c.Areas[0]; float j = x0.Jobs, w0 = x0.Workers; x0.Jobs = j * 6 + 3000; c.AreasChanged(); var more = Now(c); Check("more work out there, more people leave", more.o > b.o * 1.1f, $"{more.o:N0}"); x0.Minutes = 90; c.AreasChanged(); var far = Now(c); Check("far away, fewer", far.o < more.o, $"{far.o:N0}"); x0.Jobs = j; x0.Minutes = 0; x0.Workers = w0 + 20000; c.AreasChanged(); var come = Now(c); Check("more workers out there, more come in", come.i >= b.i, $"{come.i:N0}"); x0.Workers = w0;
        c.ShareAreas(); Check("the shares add up", Math.Abs(c.Areas.Sum(q => q.Out) - c.OutCommuters) < 2 && Math.Abs(c.Areas.Sum(q => q.In) - c.InCommuters) < 2);
        var none = c.AddArea(); none.Name = "Nowhere"; none.Jobs = none.Workers = 100000; c.AreasChanged(); var no = Now(c); Check("without a road nobody goes there", !c.Reached(c.Areas.Count - 1) && Near(no.o, b.o), $"{no.o:N0}"); var way = c.WaysOut()[0]; c.Leads(way.spot, none); Check("a road can lead there", c.AreaAt(way.spot) == c.Areas.Count - 1); none.Name = "Ñoño's";
        var r = SaveGame.FromBytes(SaveGame.Bytes(c)); Check("saved and loaded", r.Areas.Count == c.Areas.Count && r.Areas.Zip(c.Areas).All(q => q.First.Name == q.Second.Name && q.First.Jobs == q.Second.Jobs && q.First.Workers == q.Second.Workers && q.First.Minutes == q.Second.Minutes && q.First.Ways.SequenceEqual(q.Second.Ways)) && r.AreaAt(way.spot) == c.AreaAt(way.spot));
        { c.RealPlaces.Add(("Hillcrest", new Vector2(5, 7))); SaveGame.Save(c, "beyond test").Wait(); string at = System.IO.Path.Combine(SaveGame.Dir, "beyond test.city"); var f = SaveGame.Load(at); System.IO.File.Delete(at); Check("the same from a file on the disk", f.Areas.Count == c.Areas.Count && f.Areas[0].Name == c.Areas[0].Name && f.RealPlaces.Count == 1 && f.RealPlaces[0].Name == "Hillcrest"); c.RealPlaces.Clear(); } c.Areas.Clear(); c.AreasChanged(); c.TrafficNow(); var back = Now(c); Check("automatic again", Near(back.o, a.o) && Near(back.i, a.i), $"{back.o:N0} out, {back.i:N0} in"); var full = SaveGame.Bytes(c); Check("a file from before there were areas opens", SaveGame.FromBytes(full[..^2]).Areas.Count == 0); Days(c, 5); GD.Print(_bad == 0 ? "OUTSIDE GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit();
        static bool Near(float p, float q) => Math.Abs(p - q) <= 0.12f * Math.Max(p, q) + 15;
    }
    async System.Threading.Tasks.Task Wait(double s) => await ToSignal(GetTree().CreateTimer(s, true, false, true), SceneTreeTimer.SignalName.Timeout);
    async void Pictures(string dir)
    {
        System.IO.Directory.CreateDirectory(dir); var c = SaveGame.Load(ShotRig.Arg("city")); c.Areas.Clear(); Game.TestCity = () => c; var g = new Game(); AddChild(g); while (g.Life == null || g.Busy || g.City != c) await Wait(0.1); await Wait(1); while (c.Current is { } l) c.Answer(l, 0); c.Paused = true;
        async System.Threading.Tasks.Task Shot(string n) { await Wait(1); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng($"{dir}/{n}.png"); }
        g.Hud.Show("outside"); await Shot("1 automatic"); var b = g.Hud.FindChildren("*", "Button", true, false).OfType<Button>().First(x => x.IsVisibleInTree() && Said(x).Contains("Set it by hand")); b.EmitSignal(BaseButton.SignalName.Pressed); c.WorkNow(); await Shot("2 by hand"); g.Hud.CloseWindow(); g.Hud.Show("people"); await Shot("3 people"); GD.Print("LOOK DONE"); GetTree().Quit();
        static string Said(Node n) => (n is Button b ? b.Text : n is Label l ? l.Text : "") + string.Concat(n.GetChildren().Select(Said));
    }
}