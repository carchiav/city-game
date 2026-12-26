using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>
/// The transit map: a real click on a stop shows its riders and makes its lines thicker, a click beside it puts everything back. And the numbers at the pointer while a station or a stop is placed. --city file, --out folder. Needs a window.
/// </summary>
public partial class StopClick : Node3D
{
    Game _g; City _c; int _bad; string _dir; SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    public override async void _Ready() { try { await All(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "STOPS GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }
    async Task Wait(double s) { for (double t = 0; t < s; t += GetProcessDeltaTime()) { await Frame(); while (_c?.Current is { } m) _c.Answer(m, 0); } }
    async Task Shot(string name) { await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng($"{_dir}/{name}.png"); }
    void Click(Vector2 at) { foreach (bool down in new[] { true, false }) GetViewport().PushInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = down, Position = at, GlobalPosition = at }, true); }
    void Over(Vector2 p, float dist) { _g.Rig.Focus = new Vector3(p.X, _c.Hf.Sample(p.X, p.Y), p.Y); _g.Rig.Dist = dist; _g.Rig.Pitch = 1.5f; _g.Rig.Yaw = 0; _g.Rig.Jump(); }
    async Task All()
    {
        string file = ShotRig.Arg("city"); _dir = ShotRig.Arg("out"); if (!System.IO.File.Exists(file)) { GD.Print("BAD  needs --city <file>"); GetTree().Quit(); return; } Game.TestCity = () => SaveGame.Load(file); _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); _c = _g.City; await Wait(1); _c.Paused = true; for (int i = 0; i < 1500 && !_c.Counted; i++) await Frame();
        // a stop in the middle of a line that shares its streets with others
        var s = _c.Stops.Where(q => q.Line >= 0 && q.Line < _c.Lines.Count && _c.Lines[q.Line].Kind == TransitKind.Bus).OrderByDescending(q => _c.Lines.Count(l => l.Way.Any(w => w.e == q.Track))).ThenByDescending(q => q.On).First(); Over(s.P, 1500); _g.Map.On = true; _g.Map.Transit = true; await Wait(3); await Shot("map_before");
        var at = _g.Rig.Cam.UnprojectPosition(new Vector3(s.P.X, s.Track.HeightAt(s.S) + 0.5f, s.P.Y)); Click(at); await Wait(1.5); string said = _g.Map.Said; Check("a click on a stop shows its riders", said.Contains("riders a day") && said.Contains("get on"), said.Replace("\n", " / ")); Check("and names its line", said.Contains(_c.Lines[s.Line].Name)); Check("no street or building is chosen instead", _g.SelB == null && _g.SelE == null); await Shot("map_stop");
        Vector2 free = default; for (int k = 0; k < 400 && free == default; k++) { var q = new Vector2(300 + k * 37 % 900, 200 + k * 53 % 450); if (_c.Stops.All(z => _g.Rig.Cam.UnprojectPosition(new Vector3(z.P.X, z.Track.HeightAt(z.S), z.P.Y)).DistanceTo(q) > 45)) free = q; } Click(free); await Wait(0.6); Check("a click beside it closes the card", _g.Map.Said == "", _g.Map.Said); _g.Select(null, null); Click(at); await Wait(0.3); _g.Map.Transit = false; Check("switching the lines off closes it too", _g.Map.Said == ""); _g.Map.On = false; await Wait(1);
        // the ruler, with real clicks on the map: three points, one taken out, one step back
        _g.Map.On = true; _g.Hud.Measure(); var ruler = _g.Tool as MeasureTool; Check("the ruler is in hand", ruler != null); Vector2 At(Vector2 q) => _g.Rig.Cam.UnprojectPosition(new Vector3(q.X, Math.Max(_c.Hf.Sample(q.X, q.Y), 0), q.Y)); var a0 = s.P + new Vector2(-400, 150); var a1 = a0 + new Vector2(300, 0); var a2 = a1 + new Vector2(0, -400);
        foreach (var q in new[] { a0, a1, a2 }) { Game.TestMouse = At(q); await Frame(); Click(At(q)); await Frame(); await Frame(); } Check("three clicks measure 700 m", ruler.Points.Count == 3 && Math.Abs(ruler.Total - 700) < 12, $"{ruler.Points.Count} points, {ruler.Total:0.0} m, says {MeasureTool.Say(ruler.Total)}"); Check("the numbers are right", MeasureTool.Say(1609.344f) == "1.00 mi  (5,280 ft)" && MeasureTool.Say(30.48f) == "100 ft", MeasureTool.Say(1609.344f)); await Shot("ruler"); Check("nothing in the city was chosen", _g.SelB == null && _g.SelE == null);
        Game.TestMouse = At(a1); await Frame(); Click(At(a1)); await Frame(); Check("a click on a point takes it out", ruler.Points.Count == 2 && Math.Abs(ruler.Total - 500) < 12, $"{ruler.Total:0.0} m"); ruler.TakeBack(); Check("Ctrl+Z takes back one point", ruler.Points.Count == 1); Check("right click starts over, then puts it away", ruler.Cancel() && !ruler.Cancel()); _g.SetTool(null); _g.Map.On = false; Game.TestMouse = null; await Wait(0.5);
        // a click on a building says what its land is zoned for
        var kinds = _c.Buildings.Values.Where(b => b.Civic == null && b.State == BuildState.Active && b.Cells.Count > 0).GroupBy(b => b.Zone).Select(g => g.First()).ToList(); int right = 0; foreach (var b in kinds) { _g.Select(b, null); await Frame(); await Frame(); string name = Hud.ZoneInfo.FirstOrDefault(i => i.z == b.Cells[0].Zone).name; var words = _g.Hud.FindChildren("*", "Label", true, false).Cast<Label>().Where(l => l.IsVisibleInTree()).Select(l => l.Text).ToList(); if (words.Contains("Zoned for") && Hud.ZonedFor(b).Contains(name) && words.Contains(Hud.ZonedFor(b))) right++; else GD.Print($"     {b.Zone}: {Hud.ZonedFor(b)} | {name}"); }
        Check("the panel of a building names its zone", right == kinds.Count && right > 3, $"{right} of {kinds.Count} zones"); Over(kinds[0].Center, 220); await Wait(1); _g.Select(kinds[0], null); await Wait(0.7); await Shot("zoned"); _g.Select(null, null);
        // while zoning: which kinds of city center count for the zone, and what the nearest one does at this spot
        foreach (var i in Hud.ZoneInfo) { string rule = _c.CenterRule(i.z), here = _c.Centers.Count > 0 ? _c.CenterHere(i.z, _c.Centers[0].P) : null; bool counts = City.Dense(i.z) || i.z is Zone.ResMed or Zone.ComMed or Zone.OffMed; bool names = rule.Contains("any kind"); Check($"{i.name}: the tray says whether centers count", counts == names && (here != null) == counts, $"{here ?? "-"}"); }
        // the numbers while a station is placed
        foreach (var (look, name) in new[] { (Look.SubwayStation, "subway"), (Look.TrainStation, "rail") })
        {
            var def = CivicDef.All.FirstOrDefault(d => d.Look == look); if (def == null) { Check($"there is a {name} station", false); continue; } var p = _c.Centers.Count > 0 ? _c.Centers[0].P : s.P; var k = City.KindOf(def.Stop.Value); var (people, jobs) = LineTool.Within(_c, p, k); float r = City.CircleOf(k); int all = _c.Buildings.Values.Where(b => b.Count > 0 && b.Center.DistanceTo(p) < r).Sum(b => b.Count); string words = LineTool.InReach(_c, p, k);
            Check($"{name} station: people and jobs apart, and together they are all", people > 0 && jobs > 0 && Math.Abs(people + jobs - all) <= 1 && words.Contains("at home") && words.Contains("jobs"), words);
        }
    }
}