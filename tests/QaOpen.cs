using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>The loading screen on every way to a city (--city file --out folder): the title, opening a saved city, more land, a new city. Says how long each takes, what the screen said, whether the camera and the clock are as they should be, and keeps pictures of the screen.</summary>
public partial class QaOpen : Node3D
{
    Game _g; string _dir; int _bad; void Check(string what, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {what} {more}"); }
    public override async void _Ready() { try { await All(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print($"== {_bad} bad"); GetTree().Quit(); }
    async Task Frame() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    static System.Collections.Generic.IEnumerable<Node> Deep(Node n) { yield return n; foreach (var c in n.GetChildren()) foreach (var d in Deep(c)) yield return d; }
    void Photo(string name) => GetViewport().GetTexture().GetImage().SaveJpg(System.IO.Path.Combine(_dir, name + ".jpg"));

    /// <summary>Follows one loading screen to its end.</summary>
    async Task Follow(string name)
    {
        double t0 = Time.GetTicksMsec(), pic = t0 + 700, last = -1; string said = ""; bool back = false; int shots = 0;
        while (_g.Busy)
        {
            await Frame(); var bar = Deep(_g.Hud).OfType<ProgressBar>().FirstOrDefault(b => b.GetParent() is ColorRect); if (bar == null) continue; foreach (var n in GetTree().Root.GetChildren()) if (n is TestBanner b) b.Visible = false; if (bar.Value < last - 0.01) back = true; last = bar.Value; string t = bar.GetParent().GetChildren().OfType<Label>().First().Text; if (!said.EndsWith(t)) said += (said == "" ? "" : $" {last:0}, ") + t;
            double now = Time.GetTicksMsec(); if (now > pic && shots < 7) { pic = now + 1300; Photo($"{name} {shots++} at {last:00}"); }
        }
        double took = (Time.GetTicksMsec() - t0) / 1000; Check($"{name}: {took:0.0} s", said != "" && !back, $"said \"{said}\", bar at the end {last:0}{(back ? ", went BACK" : "")}"); Check($"{name}: nothing left near the camera", _g.Blds.Waiting + _g.Yards.Near + _g.Roads.Waiting == 0 || !_g.Playing, $"buildings {_g.Blds.Waiting}, yards near {_g.Yards.Near}, streets {_g.Roads.Waiting}");
        for (int i = 0; i < 20; i++) await Frame(); Photo($"{name} then");
    }
    async Task All()
    {
        _dir = Qa.Out("user://qaopen"); System.IO.Directory.CreateDirectory(_dir); DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1600, 900));
        AddChild(_g = new Game()); await Follow("title"); Game.TestCity = () => _g.City; // from here on nothing is saved
        _g.OpenFile(Qa.City); await Follow("saved"); Check("the clock runs", !_g.City.Paused && _g.Playing);
        _g.Rig.Focus += new Vector3(300, 0, -200); _g.Rig.Dist = 420; _g.Rig.Yaw = 0.6f; _g.Rig.Jump(); _g.City.Speed = 2; _g.City.Paused = true; _g.City.Free = true; await Frame(); var was = _g.Rig.Focus; var o = W.Origin; int tiles = W.Tiles; _g.SetTool(_g.LandT); _g.LandT.Picked.Add((W.TX + W.Tiles, W.TZ)); _g.BuyLand(); await Follow("land");
        var by = o - W.Origin; Check("the camera is where it was", (_g.Rig.Focus - was - new Vector3(by.X, 0, by.Y)).Length() < 30 && MathF.Abs(_g.Rig.Dist - 420) < 1, $"{_g.Rig.Focus - was}, {_g.Rig.Dist:0} m"); Check("still paused, same pace, same tool", _g.City.Paused && _g.City.Speed == 2 && _g.Tool == _g.LandT); Check("more land", W.Tiles > tiles || W.Now.own.Count(x => x) > 4, $"{W.Now.own.Count(x => x)} squares");
        _g.Change(() => Game.Fresh("New land", MapKind.RiverValley, 77, Difficulty.Relaxed)); await Follow("new"); Check("a new city is there", _g.Playing && _g.City.Population == 0 && _g.City.Name == "New land", $"paused {_g.City.Paused}, letters on the desk {_g.City.Desk.Count}");
        _g.Change(() => throw new InvalidOperationException("broken on purpose")); while (_g.Busy) await Frame(); Check("after a city that cannot be opened the old one goes on", !Opening.On && _g.City != null && _g.City.Name == "New land");
    }
}