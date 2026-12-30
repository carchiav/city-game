using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>Opens a saved city (--city file) and every tray of the bottom bar, with a picture of each (--out folder, --wide 1600): nothing may run off the screen, every card must sit in some tray, and the ` key must hide the bubbles.</summary>
public partial class Menus : Node3D
{
    Game _g; City _c; string _dir; int _bad; SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    async Task Shot(string n) { for (int i = 0; i < 4; i++) await Frame(); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(_dir, n + ".png")); }
    static IEnumerable<Node> All(Node n) { foreach (var c in n.GetChildren()) { yield return c; foreach (var d in All(c)) yield return d; } }
    IEnumerable<Button> Seen => All(_g.Hud).OfType<Button>().Where(b => b.IsVisibleInTree());
    static string Words(Button b) => b.Text.Trim() != "" ? b.Text.Trim() : All(b).OfType<Label>().FirstOrDefault()?.Text ?? "";
    async Task Click(string text) { var b = Seen.LastOrDefault(x => Words(x) == text); if (b == null) { Check("button " + text, false, "not on screen"); return; } b.EmitSignal(BaseButton.SignalName.Pressed); await Frame(); await Frame(); }
    readonly HashSet<string> _cards = new();
    async Task Look_(string name) { await Shot(name); var room = _g.Hud.Size; var off = Seen.Where(b => { var r = b.GetGlobalRect(); return r.Position.X < -1 || r.End.X > room.X + 1 || r.End.Y > room.Y + 1; }).Select(Words).ToList(); foreach (var b in Seen) _cards.Add(Words(b)); Check($"{name}: all of it is on the screen", off.Count == 0, string.Join(", ", off)); }
    public override async void _Ready() { try { await Run(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "MENUS GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }

    async Task Run()
    {
        _dir = ProjectSettings.GlobalizePath(ShotRig.Arg("out", "user://menus")); System.IO.Directory.CreateDirectory(_dir); int w = int.Parse(ShotRig.Arg("wide", "1600")); DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.NoFocus, true); DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(w, w * 9 / 16));
        string file = ShotRig.Arg("city"); Game.TestCity = () => SaveGame.Load(file); _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); _c = _g.City; while (_c.Current is { } m) _c.Answer(m, 0); _c.Paused = true; for (int i = 0; i < 40; i++) await Frame();
        foreach (string g in new[] { "Roads", "Zones", "Utilities", "Services", "Parks", "Transit", "Unique" })
        {
            await Click(g); await Look_(g);
            if (g == "Roads") foreach (string t in new[] { "One-way and angled", "Highways", "Extras", "Junctions", "Parking", "Streets" }) { await Click(t); await Look_("Roads " + t); if (t != "Parking" && t != "Extras" && t != "Junctions") { bool high = _g.RoadT.Kind is RoadKind.Ramp or RoadKind.Highway or RoadKind.HighwayWide or RoadKind.Highway1 or RoadKind.Highway2; Check(t + " holds the right road", high == (t == "Highways"), $"{_g.RoadT.Kind}"); } }
            if (g == "Unique") { foreach (string t in new[] { "Shops and food", "Offices", Special.Landmarks, Special.Campus, "Apartments" }) { await Click(t); await Look_("Unique " + t); } Check("every unique building has a card", Special.Unique.All(d => _cards.Contains(d.Name))); await Click("Stacked boxes"); Check("a unique building is in hand", _g.Tool == _g.AssetT && _g.AssetT.Look == Look.UqStacked); }
            if (g == "Zones") { await Click("Exact type"); await Look_("Zones exact"); await Click("Middle density"); await Look_("Zones exact medium"); await Click("Exact type"); }
            if (g == "Services") { await Click("City lots"); await Look_("Services city"); await Click("City elementary school"); Check("the city school is in hand", _g.CivicT.Def?.Look == Look.CitySchool); await Click("Roomy lots"); Check("roomy lots swaps it for the ordinary one", _g.CivicT.Def?.Look == Look.ElementarySchool, $"{_g.CivicT.Def?.Name}"); }
        }
        var lost = CivicDef.All.Where(d => !_cards.Contains(d.Name) && (d.Look != Look.CoalPlant || _c.Here.Coal || _c.Free)).Select(d => d.Name).ToList(); Check("every service, park, station and garage has a card", lost.Count == 0, string.Join(", ", lost));
        await Click("Roads"); await Click("Highways"); await Click("Zones"); await Click("Roads"); Check("the road tray opens again", _g.Tool == _g.RoadT, $"{_g.RoadT.Kind}");
        await Click("Highway ramp"); await Click("Highway ramp"); Check("a card stays lit when clicked twice", Seen.Any(b => Words(b) == "Highway ramp" && b.ButtonPressed)); while (_g.Tool != null) _g.SetTool(null);
        bool was = _g.Hud.ShowIcons; Input.ParseInputEvent(new InputEventKey { Keycode = Key.Quoteleft, PhysicalKeycode = Key.Quoteleft, Pressed = true }); await Frame(); await Frame(); Check("` hides the bubbles", _g.Hud.ShowIcons != was); await Shot("bubbles off");
    }
}