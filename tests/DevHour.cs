using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>The +1 hour button of dev mode: only there in dev mode, exactly one hour a click, past midnight too, and nothing but the clock and a held sun changes.</summary>
public partial class DevHour : Node3D
{
    Game _g; City _c; int _bad;
    void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    async Task Frames(int n) { for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
    static IEnumerable<Node> All(Node n) { foreach (var c in n.GetChildren()) { yield return c; foreach (var d in All(c)) yield return d; } }
    string Shown => All(_g.Hud).OfType<Label>().FirstOrDefault(l => l.Text.StartsWith($"{_c.Date:MMMM yyyy}    "))?.Text ?? "no clock";
    /// <summary>A real click with the mouse in the middle of the button.</summary>
    void Click(Button b) { var at = b.GetGlobalRect().GetCenter(); foreach (bool down in new[] { true, false }) GetViewport().PushInput(new InputEventMouseButton { Position = at, GlobalPosition = at, ButtonIndex = MouseButton.Left, Pressed = down, ButtonMask = down ? MouseButtonMask.Left : 0 }, true); }
    public override async void _Ready() { try { await Run(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "DEV HOUR GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }

    async Task Run()
    {
        Game.TestCity = () => { var c = Game.Fresh("Dev hour", MapKind.Plains, 5, Difficulty.Relaxed); c.ChapterDay = 1; return c; };
        _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frames(1); _c = _g.City; while (_c.Current is { } m) _c.Answer(m, 0); _c.Paused = true; _g.DayCycle = true; await Frames(5);
        var b = All(_g.Hud).OfType<Button>().Single(x => x.Text == "+1 hour"); var bar = b.GetParent().GetParent().GetParent<Control>();
        Check("hidden in normal play", !b.IsVisibleInTree());
        _g.ToggleDev(); await Frames(5); float wide = bar.Size.X; Check("there in dev mode", b.IsVisibleInTree(), $"{b.GetGlobalRect()}");

        // Paused, with the sun held, from 11:37 at night into the next day.
        _c.Speed = 2; _c.SetHour(23.625); _g.HoldHour = 15; await Frames(3); Check("the sun is held before the click", _g.Hour == 15);
        double clock = _c.Clock, day = _c.Day, money = _c.Money, beat = _c.BeatTime; int people = _c.Population;
        Click(b); string now = Shown;
        Check("one click is one hour", Math.Abs(_c.Clock - clock - 1) < 1e-9, $"{clock:0.000} to {_c.Clock:0.000}");
        Check("past midnight into the next day", Math.Floor(_c.Clock / 24) == Math.Floor(clock / 24) + 1 && Math.Abs(_c.Hour - 0.625f) < 1e-4f, $"{_c.Hour:0.000}");
        Check("the clock on screen shows it at once", now.EndsWith("    12:37 AM"), now);
        Check("still paused, same speed", _c.Paused && _c.Speed == 2);
        Check("date, money and growth stay", _c.Day == day && _c.Money == money && _c.BeatTime == beat && _c.Population == people);
        await Frames(3); Check("the sun follows the clock again", _g.HoldHour == null && Math.Abs(_g.Hour - _c.Hour) < 1e-4f && Math.Abs(_g.Sky.TimeOfDay - _c.Hour) < 1e-4f, $"sun {_g.Hour:0.000}");

        // While the city runs.
        _c.Speed = 3; _c.Paused = false; await Frames(3); clock = _c.Clock; day = _c.Day; Click(b);
        Check("the same while the city runs", Math.Abs(_c.Clock - clock - 1) < 1e-9 && _c.Day == day && !_c.Paused && _c.Speed == 3);

        _c.Paused = true; _g.ToggleDev(); await Frames(5); clock = _c.Clock; b.EmitSignal(BaseButton.SignalName.Pressed);
        Check("gone again after dev mode", !b.IsVisibleInTree() && _c.Clock == clock); Check("the bar is narrow again", bar.Size.X < wide - 40, $"{wide:0} to {bar.Size.X:0}");
    }
}
