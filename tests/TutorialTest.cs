using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>Plays the tutorial from the title screen with the same tools a player has: each step ends when it is done and not before, skipping works, nothing is saved, and leaving gives back a clean title. With a window and --out folder also pictures.</summary>
public partial class TutorialTest : Node3D
{
    int _bad; Game _g; City _c; Tutorial _t; string _dir; SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    public override async void _Ready() { try { await Run(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "TUTORIAL GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }
    async Task Wait(float s) { var sw = System.Diagnostics.Stopwatch.StartNew(); do await Frame(); while (sw.Elapsed.TotalSeconds < s); }
    async Task Open() { while (_g.Life == null || _g.Busy) await Frame(); await Frame(); _c = _g.City; _t = _g.Hud.Lesson; }
    static int Files() { string d = ProjectSettings.GlobalizePath("user://saves"); return System.IO.Directory.Exists(d) ? System.IO.Directory.GetFiles(d, "*", System.IO.SearchOption.AllDirectories).Length : 0; }
    string Id => _t.At?.Id ?? "end";
    async Task Still(string id, string when) { await Wait(_dir == "" ? 1.9f : 0.3f); Check($"{id}: goes on only when done ({when})", Id == id, Id); }
    async Task Goes(string id) { for (int i = 0; i < 600 && Id == id; i++) await Wait(0.02f); Check($"{id}: done, and the next one comes", Id != id, Id); }
    async Task Picture(string name)
    {
        await Wait(1.2f); var at = _g.Hud.LessonAt; var card = _g.Hud.LessonCard; if (at != null && DisplayServer.GetName() != "headless") { var r = at.GetGlobalRect(); Check($"{name}: the card leaves the button free", !r.Intersects(card), $"{r} {card}"); Check($"{name}: the button is on the screen", _g.GetViewport().GetVisibleRect().Encloses(r), $"{r}"); }
        if (_dir == "") return; GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(_dir, name + ".png"));
    }
    void Pointed(string what, string name) { var b = _g.Hud.LessonAt as Button; string has = b == null ? "nothing" : b.Text.Trim() != "" ? b.Text.Trim() : b.FindChildren("*", "Label", true, false).OfType<Label>().FirstOrDefault()?.Text ?? b.TooltipText; Check($"the ring is at {what}", has == name || name != "" && has.StartsWith(name), has); }
    void Drag(Vector2 a, Vector2 b) { _g.ZoneT.Hover(a, false); _g.ZoneT.Click(a, true); _g.ZoneT.Hover(b, false); _g.ZoneT.Click(b, false); }
    bool Put(Look l, Vector2 near) { _g.Hud.OpenGroup(null); _g.CivicT.Def = CivicDef.Of(l); _g.SetTool(_g.CivicT); int n = _c.Buildings.Count; for (int r = 0; r < 14 && _c.Buildings.Count == n; r++) for (int a = 0; a < 12 && _c.Buildings.Count == n; a++) { var p = near + Curve2.Unit(a * MathF.PI / 6) * r * 14; var pl = _c.PlanCivic(CivicDef.Of(l), p); if (pl.Error != null || pl.Lost > 0) continue; _g.CivicT.Hover(p, false); _g.CivicT.Click(p, true); _g.CivicT.Click(p, false); } _g.SetTool(null); return _c.Buildings.Count > n; }

    async Task Run()
    {
        _dir = ShotRig.Arg("out", ""); if (_dir != "") System.IO.Directory.CreateDirectory(_dir); string only = ShotRig.Arg("part", "all"); Game.TestMouse = new Vector2(960, 420); _g = new Game(); AddChild(_g); await Open(); Check("the title comes first, without a tutorial", !_g.Playing && _t == null && !_c.Guided); int files = Files();
        if (_dir != "") { await Wait(1); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(_dir, "0 title.png")); }
        var button = _g.Hud.FindChildren("*", "Button", true, false).OfType<Button>().FirstOrDefault(b => b.Text.Trim() == "Tutorial"); Check("the title has the button", button != null); button?.EmitSignal(BaseButton.SignalName.Pressed); await Frame(); await Open();
        Check("it opens the practice map at the first step", _g.Playing && _c.Guided && _t != null && Id == "camera"); if (_t == null) return; Check("no letter, no menus in the way", _c.Desk.Count == 0 && !_g.Hud.LetterOpen); _g.AutosaveMinutes = 0.03; Vector2 S(float a, float b) => _t.Spot(a, b);

        if (only is "all" or "one")
        {
            // 1 the camera
            await Still("camera", "nothing moved"); await Picture("1 camera"); _g.Rig.Orbit(new Vector2(90, 20)); await Wait(0.1f); _g.Rig.Zoom(4, null); await Still("camera", "turned and zoomed, not moved"); for (int i = 0; i < 6; i++) { _g.Rig.Pan(new Vector2(40, 0)); await Frame(); } await Goes("camera");
            // 2 a road
            await Wait(0.4f); Pointed("Roads", "Roads"); await Picture("2 road, the button"); _g.Hud.OpenGroup("Roads"); await Wait(0.4f); Check("a road in hand: the marks on the land lead on", _g.Hud.LessonAt == null); await Picture("2 road, the tray"); var rt = _g.RoadT; void Street(Vector2 a, Vector2 b) { rt.Mode = RoadMode.Straight; rt.Hover(a, false); rt.Click(a, true); rt.Click(a, false); rt.Hover(b, false); rt.Click(b, true); rt.Click(b, false); rt.Cancel(); }
            Street(S(150, -60), S(150, -240)); await Still("road", "a street that joins nothing"); _g.Undo(); Street(S(-40, 0), S(-40, 200)); await Goes("road"); _g.SetTool(null); Check("the street is there", _c.Net.Nearest(S(-40, 150), 3, out _) != null);
            // 3 zones
            await Wait(0.4f); Pointed("Zones", "Zones"); _g.Hud.OpenGroup("Zones"); var z = _g.ZoneT; z.Brush = ZoneBrush.Box; z.Zone = Zone.ResLow; foreach (int s in new[] { -1, 1 }) Drag(S(-40 + s * 12, 40), S(-40 + s * 36, 180)); await Still("zones", "homes only"); Pointed("the shops", "Local shops"); await Picture("3 zones, shops"); z.Zone = Zone.ComLow; Drag(S(20, 12), S(100, 36)); await Wait(0.5f); Pointed("the workshops", "Light industry"); z.Zone = Zone.IndMed; Drag(S(220, 12), S(380, 44)); await Goes("zones"); _g.SetTool(null);
            // 4 power and water
            await Wait(0.4f); Pointed("Utilities", "Utilities"); _g.Hud.OpenGroup("Utilities"); await Wait(0.4f); Pointed("the wind turbine", "Wind turbine"); Check("turbine", Put(Look.WindTurbine, S(-120, 40))); await Still("power", "no water yet"); Check("water tower", Put(Look.WaterTower, S(-160, -40))); await Goes("power");
            // 5 people
            await Wait(0.4f); _c.Paused = false; _c.Speed = 4; int days = 0; for (; days < 120 && _c.Population < 40; days++) { _c.StepDay(); if (days % 10 == 9) await Frame(); } Check("people come soon", _c.Population >= 40 && days < 45, $"{_c.Population} people after {days} days, about {days * 3} s at the fastest speed; power {_c.PowerMade}/{_c.PowerUsed}, water {_c.WaterMade}/{_c.WaterUsed}"); await Goes("people");
            // 6 money
            await Wait(0.4f); Check("time is slow again", _c.Speed == 1); Check("a month is in the books", _c.Expense.Count > 0, $"{_c.Date:MMM d}, {_c.Expense.Count} costs, {_c.Income.Count} kinds of income"); Pointed("the money button", "Money"); await Still("money", "nothing opened"); _g.Hud.Show("money"); await Picture("6 money"); await Still("money", "still open"); _g.Hud.CloseWindow(); await Goes("money");
            // 7 a service
            await Wait(0.4f); Pointed("Services", "Services"); _g.Hud.OpenGroup("Services"); await Wait(0.4f); Pointed("the fire station", "Fire station"); await Still("service", "only looked"); Check("fire station", Put(Look.FireStation, S(120, -50))); await Goes("service");
            // 8 a bus line
            await Wait(0.4f); Pointed("Transit", "Transit"); _g.Hud.OpenGroup("Transit"); await Wait(0.4f); Pointed("the depot", "Bus depot"); Check("bus depot", Put(Look.BusDepot, S(-200, 60))); _g.Hud.OpenGroup("Transit"); await Wait(0.5f); Pointed("the line", "Bus line"); await Picture("8 bus line"); _g.LineT.Start(TransitKind.Bus); _g.SetTool(null); _g.SetTool(_g.LineT); foreach (var p in new[] { S(-40, 150), S(60, 0), S(300, 0) }) { _g.LineT.Hover(p, false); _g.LineT.Click(p, true); _g.LineT.Click(p, false); } await Still("bus", "still drawing"); _g.LineT.Cancel(); GD.Print($"    power {_c.PowerMade:0.0}/{_c.PowerUsed:0.0}, water {_c.WaterMade:0.0}/{_c.WaterUsed:0.0}"); await Goes("bus"); _g.SetTool(null);
        }
        else while (Id != "jam") { string was = Id; _t.Skip(); await Wait(0.1f); Check($"skipping {was} goes on", Id != was, Id); }

        // 9 the jam
        await Wait(0.4f); Check("power and water for the grown town", _c.PowerMade > _c.PowerUsed && _c.WaterMade > _c.WaterUsed, $"power {_c.PowerMade:0}/{_c.PowerUsed:0}, water {_c.WaterMade:0}/{_c.WaterUsed:0}"); if (only != "jam") Check("the bus line runs", _c.MyLines.Count == 1 && _c.MyLines[0].Trouble == null, _c.MyLines.FirstOrDefault()?.Trouble ?? ""); float before = _t.Load(); Check("there is a jam", before > 1.05f, $"{before * 100:0}% full, {_c.Population:N0} people, {_c.Jobs:N0} jobs"); Pointed("the maps", "City maps"); await Still("jam", "not looked at"); _g.Hud.Show("maps"); await Wait(0.4f); Pointed("the traffic map", "Traffic"); await Picture("9 jam, maps"); _g.Hud.CloseWindow(); _g.SetView(DataView.Traffic); await Wait(0.5f); Pointed("Roads", "Roads"); await Still("jam", "only looked"); _g.Hud.OpenGroup("Roads"); await Wait(0.4f); Pointed("the avenue", "Avenue"); await Picture("9 jam, the avenue"); string loads = $"{_t.Load() * 100:0}"; float least = _t.Load(); if (only == "jam") { _c.Speed = 4; for (int i = 0; i < 20; i++) { await Wait(1); least = Math.Min(least, _t.Load()); loads += $" {_t.Load() * 100:0}"; } _c.Speed = 1; } Check("the jam stays while the player thinks", least > 1, $"{loads}% in 20 seconds at the fastest speed, {_c.Hour:0.0} o'clock");
        var (na, nb) = _t.Narrow; var mid = (na + nb) / 2; if (ShotRig.Arg("fix") == "second") { var rt = _g.RoadT; Vector2 a2 = S(780, 210), b2 = S(1200, 210); rt.Mode = RoadMode.Straight; rt.Hover(a2, false); rt.Click(a2, true); rt.Click(a2, false); rt.Hover(b2, false); rt.Click(b2, true); rt.Click(b2, false); rt.Cancel(); Check("a second road is there", _c.Net.Nearest(S(990, 210), 3, out _) != null); await Wait(0.6f); Check("a second road ends the jam, or the card says what is still missing", _t.At.Parts[1].Done() || _t.At.Stuck() != null, $"{_t.Load() * 100:0}% full after that. {_t.At.Stuck()}"); if (!_t.Ready) _t.Skip(); }
        else { _g.RoadT.Kind = RoadKind.Avenue; _g.RoadT.Mode = RoadMode.Upgrade; _g.RoadT.Hover(mid, false); _g.RoadT.Click(mid, true); _g.RoadT.Click(mid, false); var lag = System.Diagnostics.Stopwatch.StartNew(); await Wait(0.3f); GD.Print($"    slowest frame after the change about {lag.ElapsedMilliseconds - 300} ms"); var now = _c.Net.Nearest(mid, 12, out _); Check("the road is an avenue now", now?.T.Kind == RoadKind.Avenue, now?.T.Name); await Wait(0.6f); Check("an avenue ends the jam", _t.Load() < 0.95f && _t.Ready, $"{_t.Load() * 100:0}% full after that"); }
        await Picture("9 jam, fixed"); await Goes("jam");
        // the end
        Check("the end comes last", _t.Over); await Picture("10 the end"); _g.SaveNow("Practice"); await Wait(3); Check("nothing was saved", Files() == files && !SaveGame.Taken("Tutorial") && !SaveGame.Taken("Practice"), $"{Files()} files, {files} before"); Check("no letters, chapters or fires", _c.Desk.Count == 0 && _c.ChapterNo == 0 && _c.Blazes.Count == 0);
        _g.Hud.LeaveLesson(false); await Frame(); await Open(); await Wait(0.5f); Check("back at a clean title", !_g.Playing && _t == null && !_c.Guided && _g.Hud.LessonAt == null && _g.Hud.FindChildren("*", "Button", true, false).OfType<Button>().Any(b => b.IsVisibleInTree() && b.Text.Trim() == "New city")); Check("no Continue for the tutorial", !_g.Hud.FindChildren("*", "Button", true, false).OfType<Button>().Any(b => b.Text.Contains("Continue Tutorial"))); Check("nothing saved on the way out", Files() == files);
        // once more, and straight to a city
        _g.Hud.OpenTutorial(); await Frame(); await Open(); Check("it can be played again", _t != null && Id == "camera"); while (!_t.Over) { _t.Skip(); await Frame(); } _g.Hud.LeaveLesson(true); await Frame(); await Open(); await Wait(0.3f); Check("Start a city opens the window for a new one", _g.Hud.WindowOpen && !_g.Playing && _g.Hud.Lesson == null); Check("still nothing saved", Files() == files);
    }
}