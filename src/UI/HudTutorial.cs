using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>The tutorial on the screen: a card at the left that says what to do and why, a ring and an arrow at the button that is needed next, and marks on the land. What is done is decided in Core/Tutorial.cs.</summary>
public partial class Hud
{
    public Tutorial Lesson { get; private set; } PanelContainer _lessonCard; VBoxContainer _lessonBox; LessonRing _lessonRing; readonly List<(Label mark, Label text, Func<bool> done)> _lessonParts = new(); Label _lessonStuck;
    /// <summary>The button the ring is around now, for tests.</summary>
    public Control LessonAt { get; private set; } public Rect2 LessonCard => _lessonCard == null ? default : _lessonCard.GetGlobalRect(); static readonly Color Marked = new(1f, 0.80f, 0.25f);

    public void OpenTutorial() => _g.Open(Tutorial.Make, true, "Getting the tutorial ready");
    /// <summary>Called whenever another city is on the screen: the tutorial begins with its own map and is gone with any other.</summary>
    void LessonCity()
    {
        if (Lesson != null && (C != Lesson.C || !_g.Playing)) { Lesson = null; _lessonCard?.QueueFree(); _lessonCard = null; _lessonRing?.QueueFree(); _lessonRing = null; _lessonParts.Clear(); LessonAt = null; _g.HoldHour = null; ShowIcons = _iconsWere; }
        if (Lesson != null || C?.Guided != true || !_g.Playing) return; _g.HoldHour = 10.5f; /* the sun stays up, whatever the clock says */ _iconsWere = ShowIcons; ShowIcons = false; /* what neighborhoods lack comes later */
        Lesson = new Tutorial(C) { Show = (p, d) => { var r = _g.Rig; r.Follow = null; r.Focus = new Vector3(p.X, r.Focus.Y, p.Y); r.Dist = d; }, Drawing = () => _g.LineT.Line != null };
        _lessonCard = new PanelContainer { CustomMinimumSize = new Vector2(380, 0), ZIndex = 10 }; _lessonCard.AddThemeStyleboxOverride("panel", Theme_.Box(Theme_.Ink with { A = 0.96f }, 10, 16, 14, Theme_.Accent)); _lessonBox = new VBoxContainer(); _lessonBox.AddThemeConstantOverride("separation", 8); _lessonCard.AddChild(_lessonBox); _leftBox.AddChild(_lessonCard); _leftBox.MoveChild(_lessonCard, 0);
        _lessonRing = new LessonRing { ZIndex = 30 }; AddChild(_lessonRing); Lesson.Changed += LessonPage; Lesson.Begin();
    }
    Label LessonText(string t, int size, Color? c = null) { var l = L(Units.Fill(t), size, c, false, true); l.CustomMinimumSize = new Vector2(346, 0); return l; }
    void LessonPage()
    {
        Wipe(_lessonBox); _lessonParts.Clear(); _lessonStuck = null; var s = Lesson.At;
        if (s == null)
        {
            CloseWindow(); _g.SetTool(null); _lessonBox.AddChild(Row(new Icon("star", 26), L("That is all you need", 19, null, true))); _lessonBox.AddChild(LessonText("Streets, homes, work, power and water, and a look at the money now and then. The rest you find out while you build. How to play in the menu helps when you are stuck.", 15));
            var go = Go(B("Start a city", () => LeaveLesson(true), "star")); go.CustomMinimumSize = new Vector2(346, 42); _lessonBox.AddChild(go); var back = B("Back to title", () => LeaveLesson(false), "home"); back.CustomMinimumSize = new Vector2(346, 42); _lessonBox.AddChild(back); _lessonCard.ResetSize(); return;
        }
        _lessonBox.AddChild(L($"Tutorial, step {Lesson.Now + 1} of {Lesson.Steps.Count}", 13, Theme_.Dim)); _lessonBox.AddChild(Meter((Lesson.Now + (Lesson.Ready ? 1f : 0)) / Lesson.Steps.Count, Theme_.Accent, 4)); _lessonBox.AddChild(Row(new Icon(s.Icon, 26), L(s.Head, 19, null, true), Stretch(), L(Lesson.Ready ? "Done" : "", 15, Theme_.Good, true))); _lessonBox.AddChild(LessonText(s.Text, 15));
        foreach (var p in s.Parts) { var mark = L("", 15, Theme_.Good, true); mark.CustomMinimumSize = new Vector2(20, 0); mark.HorizontalAlignment = HorizontalAlignment.Center; mark.VerticalAlignment = VerticalAlignment.Top; var text = LessonText(p.Text, 15); text.CustomMinimumSize = new Vector2(314, 0); _lessonBox.AddChild(Row(mark, text)); _lessonParts.Add((mark, text, p.Done)); }
        _lessonStuck = LessonText("", 14, Theme_.Warn); _lessonStuck.Visible = false; _lessonBox.AddChild(_lessonStuck); _lessonBox.AddChild(Row(B("Skip step", () => Lesson?.Skip(), "play1"), Stretch(), B("End tutorial", () => LeaveLesson(false), "close"))); LessonMarks(); _lessonCard.ResetSize();
    }
    public void LeaveLesson(bool start) => _g.Title(start ? () => { _title?.QueueFree(); _title = null; OpenNew(); } : null);
    void LessonMarks() { bool first = true; foreach (var (mark, text, done) in _lessonParts) { bool ok = Lesson.Ready || done(); mark.Text = ok ? "\u2713" : first ? "\u2192" : ""; mark.AddThemeColorOverride("font_color", ok ? Theme_.Good : Marked); text.AddThemeColorOverride("font_color", ok ? Theme_.Dim : Theme_.Text); if (!ok) first = false; } }

    double _lessonTick; bool _iconsWere = true;
    void LessonFrame(double delta)
    {
        if (Lesson == null || _g.Busy || C != Lesson.C) return; Lesson.View = _g.View; Lesson.Window = _window == null || !IsInstanceValid(_window) ? null : _window.FindChildren("*", "Label", true, false).OfType<Label>().FirstOrDefault()?.Text ?? ""; Lesson.Frame((float)delta, _g.Rig); if (Lesson == null || Lesson.Over) { LessonAt = null; _lessonRing.Show(default, false); return; }
        if ((_lessonTick -= delta) <= 0) { _lessonTick = 0.2; LessonMarks(); string st = Lesson.Ready ? null : Lesson.At.Stuck?.Invoke(); if (_lessonStuck != null && (_lessonStuck.Visible != (st != null) || _lessonStuck.Text != (st ?? ""))) { _lessonStuck.Text = st ?? ""; _lessonStuck.Visible = st != null; _lessonCard.ResetSize(); } if (_lessonCard.Size.Y > _lessonCard.GetCombinedMinimumSize().Y + 2) _lessonCard.ResetSize(); }
        var part = Lesson.Ready ? null : Lesson.At.Parts.FirstOrDefault(p => !p.Done()); LessonAt = part == null ? null : Next(part.Way); bool on = LessonAt != null && LessonAt.IsVisibleInTree(); var box = on ? LessonAt.GetGlobalTransform() * new Rect2(Vector2.Zero, LessonAt.Size) : default; _lessonRing.Show(box, on);
    }
    /// <summary>The first button on the way that is not pressed yet, or nothing when all are and the rest happens on the land.</summary>
    Control Next(string[] way)
    {
        foreach (string w in way)
        {
            int i = w.IndexOf(':'); string kind = w[..i], name = w[(i + 1)..]; switch (kind)
            {
                case "bar": if (!_groups.TryGetValue(name, out var b) || _open == name) break; return b;
                case "speed": var sp = _speed[int.Parse(name) - 1]; if (C.Paused || C.Speed != int.Parse(name)) return sp; break;
                case "side": if (_window == null) return _side.FindChildren("*", "Button", true, false).OfType<Button>().FirstOrDefault(x => x.TooltipText.StartsWith(name)); break;
                case "window": if (_window != null && Named(_window, name) is { } inside) return inside; break;
                default: if (_trayBox != null && Named(_trayBox, name) is { ButtonPressed: false } card) return card; break;
            }
        }
        return null;
    }
    /// <summary>A button by what is written on it: its own text, or the first label of a card.</summary>
    static Button Named(Node from, string name) => from.FindChildren("*", "Button", true, false).OfType<Button>().FirstOrDefault(b => !b.IsQueuedForDeletion() && (b.Text.Trim() == name || b.FindChildren("*", "Label", true, false).OfType<Label>().FirstOrDefault()?.Text == name));

    /// <summary>Marks on the land for the step: where a street could go, what fits where, and the piece of road that jams.</summary>
    public void PaintLesson(Overlay o)
    {
        if (Lesson?.At is not { } s || Lesson.Ready || _g.Map.On) return; Vector3 V(Vector2 p, float up = 1.5f) => new(p.X, Math.Max(C.Hf.Sample(p.X, p.Y), 0) + up, p.Y); void Flag(Vector2 p, string t) { o.Ring(V(p), 13, Marked, 4); o.Label(V(p, 6), t, Marked, new Vector2(18, -22), 15); }
        switch (s.Id)
        {
            case "road": var (a, b) = (Lesson.Spot(-40, 0), Lesson.Spot(-40, 200)); o.Line3(V(a), V(b), Marked, 4, true); Flag(a, "Start here"); Flag(b, "End here, or anywhere"); break;
            case "zones": if (!s.Parts[0].Done()) { if (C.Zones.CellsIn(new Rect2(Lesson.Spot(-40, 120), Vector2.Zero).Grow(40)).Any()) Flag(Lesson.Spot(-22, 120), "Homes"); } else if (!s.Parts[1].Done()) Flag(Lesson.Spot(60, 20), "Shops"); else if (!s.Parts[2].Done()) Flag(Lesson.Spot(300, 20), "Workshops"); break;
            case "bus": if (s.Parts[0].Done()) { Flag(Lesson.Spot(-40, 120), "People live here"); Flag(Lesson.Spot(60, 6), "Shops"); Flag(Lesson.Spot(300, 6), "Work"); } break;
            case "jam": var (from, to) = Lesson.Narrow; var mid = (from + to) / 2; o.Label(V(mid, 14), $"This piece is {Lesson.Load() * 100:0}% full", Marked, new Vector2(18, -26), 15); o.Ring(V(mid), 18, Marked, 4); break;
        }
    }
}

/// <summary>A ring that breathes around a button, with an arrow that points at it.</summary>
public partial class LessonRing : Control
{
    Rect2 _box; bool _on; double _t;
    public LessonRing() { MouseFilter = MouseFilterEnum.Ignore; Visible = false; }
    public override void _Ready() => SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    public void Show(Rect2 box, bool on) { _on = on; Visible = on; if (on) { _box = box; QueueRedraw(); } }
    /// <summary>Where the tip of the arrow is, for tests.</summary>
    public Vector2 Tip { get; private set; }
    public override void _Process(double d) => _t += d;
    public override void _Draw()
    {
        if (!_on) return; float k = 0.5f + 0.5f * MathF.Sin((float)_t * 4.5f); var c = new Color(1f, 0.80f, 0.25f); var r = _box.Grow(4 + 2 * k); var s = new StyleBoxFlat { BgColor = new Color(c, 0.05f + 0.07f * k), BorderColor = c, AntiAliasing = true }; s.SetBorderWidthAll(3); s.SetCornerRadiusAll(10); DrawStyleBox(s, r);
        bool above = r.Position.Y > 90; float x = r.GetCenter().X, y = above ? r.Position.Y - 4 - 7 * k : r.End.Y + 4 + 7 * k, up = above ? -1 : 1; Tip = new Vector2(x, y); void Arrow(float g, Color col) { DrawLine(new Vector2(x, y + up * 14), new Vector2(x, y + up * (42 + g)), col, 9 + g * 2); DrawColoredPolygon(new[] { new Vector2(x, y - up * g * 1.4f), new Vector2(x - 15 - g * 1.6f, y + up * (19 + g)), new Vector2(x + 15 + g * 1.6f, y + up * (19 + g)) }, col); }
        Arrow(2, new Color(0.05f, 0.07f, 0.10f, 0.85f)); Arrow(0, c);
    }
}