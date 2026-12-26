using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>Opens every panel that can scroll, at two window sizes, and checks that the bar stands clear of what is in it, that nothing is cut off, and that nothing changes where no bar is needed. Options: --out folder, --city file.</summary>
public partial class Scroll : Node3D
{
    Game _g; City _c; string _dir, _size = ""; int _bad, _bars; readonly List<string> _made = new(); SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); async Task Frames(int n) { for (int i = 0; i < n; i++) await Frame(); }
    void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    static IEnumerable<Node> All(Node n) { foreach (var c in n.GetChildren()) { yield return c; foreach (var d in All(c)) yield return d; } }
    /// <summary>Takes the picture and measures every scroll box on the screen.</summary>
    async Task Look(string n, bool? scrolls = null)
    {
        await Frames(20); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(Path.Combine(_dir, $"{_size} {n}.png")); var boxes = All(_g.Hud).OfType<ScrollContainer>().Where(x => x.IsVisibleInTree() && x.Size.Y > 0).ToList(); if (boxes.Count == 0) { Check($"{_size} {n}", n == "news", "no scroll box"); return; }
        for (int i = 0; i < 6; i++) { var was = boxes.Select(x => (x.Size, x.GetVScrollBar().Visible)).ToList(); await Frame(); if (!was.SequenceEqual(boxes.Select(x => (x.Size, x.GetVScrollBar().Visible)))) { Check($"{_size} {n}", false, "never comes to rest"); break; } }
        foreach (var s in boxes)
        {
            var bar = s.GetVScrollBar(); float k = s.GetGlobalTransform().Scale.X, left = s.GetGlobalRect().Position.X, end = bar.Visible ? bar.GetGlobalRect().Position.X : s.GetGlobalRect().End.X, far = left; string what = ""; if (bar.Visible) _bars++;
            foreach (var c in All(s).OfType<Control>().Where(c => c != bar && !bar.IsAncestorOf(c) && c is not HScrollBar && c.IsVisibleInTree() && c.Size.X > 0)) { float r = c.GetGlobalRect().End.X; if (r > far + 0.01f) { far = r; what = c.GetType().Name; } }
            float gap = (end - far) / k; Control panel = s; while (panel.GetParent() is Control up && panel is not PanelContainer) panel = up; var o = panel.GetGlobalRect(); var room = GetViewport().GetVisibleRect(); bool inside = o.Position.X >= 0 && o.End.X <= room.Size.X + 0.5f, clear = bar.Visible ? gap is >= 9.5f and <= 14 : gap is >= -0.5f and < 1.5f; float asks = s.GetChildren().OfType<Control>().Where(c => c is not Godot.ScrollBar).Max(c => c.GetCombinedMinimumSize().X); bool loose = !bar.Visible && s.Size.X > Math.Max(asks, s.CustomMinimumSize.X) + 3;
            Check($"{_size} {n}", clear && inside && !loose && (scrolls == null || scrolls == bar.Visible), $"{(bar.Visible ? "scrolls" : "fits")}, gap {gap:0.0} ({what}), contents {(far - left) / k:0} wide, box {s.Size.X:0}, panel {o.Size.X / k:0}{(inside ? "" : ", outside the screen")}{(loose ? $", wider than the {asks:0} it needs" : "")}");
        }
    }
    public override async void _Ready() { try { await Run(); } catch (Exception e) { GD.Print("BAD  stopped: " + e); _bad++; } foreach (string f in _made) File.Delete(f); GD.Print(_bad == 0 ? "SCROLL GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }
    async Task Run()
    {
        _dir = ProjectSettings.GlobalizePath(ShotRig.Arg("out", "user://scroll")); Directory.CreateDirectory(_dir); string city = ShotRig.Arg("city"); DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1280, 720)); Game.TestCity = city == "" ? Street.Make : () => SaveGame.Load(city); Game.TestMouse = new Vector2(640, 60); _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); _c = _g.City; while (_c.Current is { } m) _c.Answer(m, 0); _c.Paused = true;
        // Twelve saved cities, only their first lines, in the folder of this test run and never among the player's own.
        if (SaveGame.Dir.Replace('\\', '/').Contains("/_engine/") || Suite.Apart) { Directory.CreateDirectory(SaveGame.Dir); for (int i = 0; i < 12; i++) { string f = Path.Combine(SaveGame.Dir, $"scroll test {i}.city"); using (var w = new BinaryWriter(File.Create(f))) { w.Write("CITY"); w.Write(5); w.Write($"Scroll {i}"); w.Write(1234 * i); w.Write(1e6 * i); w.Write("Jan 1, 2030"); } _made.Add(f); } }
        // Somebody with a home, a job and a family, whom the player has known for long; and a house and a shop.
        Building home = null; Person who = null; foreach (var b in _c.Buildings.Values.Where(b => b.IsHome && b.Count > 6)) { for (int i = 0; i < b.Count && who == null; i++) { var q = People.Of(_c, b, i); if (_c.Buildings.ContainsKey(q.Work) && i + Math.Max(1, b.Homes) < b.Count) (home, who) = (b, q); } if (who != null) break; } if (who == null) { Check("somebody with a home, a job and a family", false); return; }
        _g.Life.SelectAt(who, home); for (int i = 0; i < 6; i++) who.Tie.Note(_c.Day - 400 + 60 * i, "Something happened that takes a line or two to tell, as most things do."); var shop = _c.Buildings.Values.FirstOrDefault(b => !b.IsHome && b.Civic == null && b.Count > 0); var few = _c.Buildings.Values.FirstOrDefault(b => b.Civic != null);
        foreach (var b in _c.Buildings.Values.Where(b => b.IsHome && b.Count > 0).Take(30)) _c.Meet(People.Of(_c, b, 0)); for (int i = 0; i < 40; i++) _g.Hud.News(new News($"News number {i}: {(i % 3 == 0 ? "short." : "the city talks about something that takes more than one line to tell, so that the text has to wrap somewhere.")}", null, i % 4));
        foreach (var size in new[] { new Vector2I(1280, 720), new Vector2I(1600, 900) })
        {
            DisplayServer.WindowSetSize(size); _size = $"{size.X}"; await Frames(10); GD.Print($"     window {GetWindow().Size}, picture {GetViewport().GetVisibleRect().Size}");
            _g.Life.SelectAt(who, home); await Look("person", size.Y < 800 ? true : null); if (All(_g.Hud).OfType<ScrollContainer>().FirstOrDefault(x => x.IsVisibleInTree()) is { } at) { at.ScrollVertical = 9999; await Look("person, end", size.Y < 800 ? true : null); } _g.Life.Select(null);
            _g.Select(home, null); await Look("home"); if (shop != null) { _g.Select(shop, null); await Look("shop"); } if (few != null) { _g.Select(few, null); await Look("service"); } _g.Select(null, _c.Net.Edges.Values.First(e => !e.T.IsPath)); await Look("road"); _g.Select(null, null);
            _g.Hud.Show("news"); await Look("news", null); /* a page of at most five stories, nothing to scroll */ _g.Hud.Show("load"); await Look("load", _made.Count > 0 ? true : null); _g.Hud.Show("friends"); await Look("friends", true); _g.Hud.Show("lines"); await Look("lines"); _g.Hud.CloseWindow();
            bool free = _c.Free; _c.Free = true; _g.Select(home, null); _g.Hud.ToggleDevPanel(); await Frames(40); await Look("dev"); if (All(_g.Hud).OfType<Button>().LastOrDefault(x => x.Text == "City" && x.IsVisibleInTree()) is { } tab) { tab.EmitSignal(BaseButton.SignalName.Pressed); await Frames(40); await Look("dev, city"); } _g.Hud.ToggleDevPanel(); _g.Select(null, null); _c.Free = free;
        }
        Check("bars were seen", _bars >= 8, $"{_bars}");
    }
}
