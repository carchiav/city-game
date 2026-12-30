using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>Small things in the menus (--city file, --out folder, with a window): Borrow is gray while nobody lends, wealth is a word in the Buildings tray, the school icon waits until a town has 500 people.</summary>
public partial class MenuWords : Node3D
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
    public override async void _Ready() { try { await Run(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "MENU WORDS GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }
	static void Call(object o, string name) => o.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public, Type.EmptyTypes).Invoke(o, null);
	async Task Run()
	{
		_dir = ProjectSettings.GlobalizePath(ShotRig.Arg("out", "user://words")); System.IO.Directory.CreateDirectory(_dir); DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.NoFocus, true); DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1600, 900));
		string file = ShotRig.Arg("city"); Game.TestCity = () => SaveGame.Load(file); _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); _c = _g.City; while (_c.Current is { } q) _c.Answer(q, 0); _c.Paused = true; _c.Free = false; for (int i = 0; i < 40; i++) await Frame();
		Call(_g.Hud, "OpenBudget"); List<Button> Lend() => Seen.Where(b => Words(b).StartsWith("Borrow ")).ToList(); async Task Wait() { for (int i = 0; i < 60; i++) await Frame(); }
		_c.RedMonths = 20; await Wait(); Check("nobody lends: three gray buttons", _c.LoanRoom == 0 && Lend().Count == 3 && Lend().All(b => b.Disabled), $"room {_c.LoanRoom:N0}, gray {Lend().Count(b => b.Disabled)} of {Lend().Count}"); await Shot("borrow gray");
		_c.RedMonths = 0; _c.Money = 5e8; await Wait(); Check("somebody lends, the window still open: none gray", _c.LoanRoom >= 1e5 && Lend().Count == 3 && Lend().All(b => !b.Disabled), $"room {_c.LoanRoom:N0}, gray {Lend().Count(b => b.Disabled)} of {Lend().Count}"); await Shot("borrow open");
		Seen.First(b => b.HasMeta("x") || All(b).OfType<Label>().Any(l => l.Text == "Buildings")).EmitSignal(BaseButton.SignalName.Pressed); await Frame(); await Frame();
		var said = new List<string>(); string Now() { var l = All(_g.Hud).OfType<Label>().Where(x => x.IsVisibleInTree()).Select(x => x.Text).ToList(); int k = l.IndexOf("Wealth"); return k < 0 ? "?" : l.Skip(k + 1).FirstOrDefault(x => x is not ("-" or "+")) ?? "?"; }
		for (int w = 1; w <= 3; w++) { _g.AssetT.Wealth = w; typeof(Hud).GetField("_built", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(_g.Hud, null); Call(_g.Hud, "RefreshTool"); await Frame(); said.Add(Now()); if (w == 2) await Shot("wealth"); } Check("wealth in words", string.Join(" ", said) == "Low Middle High", string.Join(" ", said));
		foreach (var b in _c.Buildings.Values) if (b.Homes > 0) b.Schooled[0] = 0; var keep = _c.Pop.ToArray(); float Most(int people) { _c.Pop[1] = people; _c.Pop[2] = _c.Pop[3] = 0; foreach (var h in _c.Hoods) { h.Need[(int)NeedKind.School] = 0; h.Seen[(int)NeedKind.School] = 0; } for (int i = 0; i < 12; i++) Call(_c, "HoodNeeds"); return _c.Hoods.Max(h => h.Seen[(int)NeedKind.School]); }
		float a = Most(139), d = Most(499), e2 = Most(500); keep.CopyTo(_c.Pop, 0); Check("no school icon below 500 people, one from 500 on", a == 0 && d == 0 && e2 > 0, $"139: {a}, 499: {d}, 500: {e2}");
	}
}