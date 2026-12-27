using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Writing to the other players: Enter opens a line at the bottom left, Enter again sends it. What others write shows there for a while. While the line is open, everything said so far is above it, to scroll through.</summary>
public sealed partial class Hud
{
    PanelContainer _chat; VBoxContainer _chatLog; ScrollContainer _chatScroll; Button _chatNew; LineEdit _chatLine; int _chatSeen = -1, _chatFrom, _chatHad, _chatRead, _chatWho = -1; bool _chatOn, _chatOpen, _chatEnd = true; double _chatLeft, _chatSet; const int ChatLines = 8, ChatKept = 300;
    void BuildChat()
    {
        _chat = new PanelContainer { Visible = false, CustomMinimumSize = new Vector2(350, 0), MouseFilter = MouseFilterEnum.Ignore, MouseForcePassScrollEvents = false /* at either end of the history the wheel must not move the camera */ }; AddChild(_chat); _chat.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomLeft, LayoutPresetMode.Minsize, 12); _chat.GrowVertical = GrowDirection.Begin; var v = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore }; v.AddThemeConstantOverride("separation", 4); _chat.AddChild(v);
        _chatScroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, VerticalScrollMode = ScrollContainer.ScrollMode.ShowNever, MouseFilter = MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(330, 0) }; v.AddChild(_chatScroll);
        _chatLog = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ExpandFill }; _chatLog.AddThemeConstantOverride("separation", 2); _chatScroll.AddChild(_chatLog);
        _chatNew = B("", () => _chatEnd = true); _chatNew.Visible = false; v.AddChild(_chatNew);
        _chatLine = new LineEdit { PlaceholderText = "Write to the others, Enter sends", MaxLength = 300, Visible = false, CustomMinimumSize = new Vector2(330, 0) }; v.AddChild(_chatLine);
        _chatLine.TextSubmitted += t => { P.Say(t); CloseChat(); }; _chatLine.FocusExited += () => { if (_chatLine.Text == "") CloseChat(); };
        _chatLine.GuiInput += e => { if (e is not InputEventKey { Pressed: true } k) return; int by = k.Keycode switch { Key.Pageup => -160, Key.Pagedown => 160, Key.Up => -40, Key.Down => 40, _ => 0 }; if (by != 0) { ScrollChat(by); _chatLine.AcceptEvent(); } else if (k.Keycode == Key.Escape) { _chatLine.AcceptEvent(); CloseChat(); } };
    }
    void ScrollChat(int by) => _chatScroll.GetVScrollBar().Value += by;
    /// <summary>The mouse wheel over what others just wrote opens everything said before, instead of moving the camera.</summary>
    public bool ChatWheel(Vector2 at) { if (_chat is not { Visible: true } || _chatOpen || !_chat.GetGlobalRect().HasPoint(at)) return false; return OpenChat(); }
    /// <summary>Whether there is anybody to write to; opens the line if so.</summary>
    public bool OpenChat() { if (P == null || !P.On || !_g.Playing) return false; _chatLine.Visible = true; _chatLine.CallDeferred(Control.MethodName.GrabFocus); return true; }
    void CloseChat() { if (!_chatLine.Visible) return; _chatLine.Text = ""; _chatLine.Visible = false; _chatLine.ReleaseFocus(); }
    /// <summary>For tests: the lines on screen, and whether the player is writing.</summary>
    public (List<string> lines, bool writing) Chat => (_chat.Visible ? _chatLog.GetChildren().OfType<Label>().Select(l => l.Text).ToList() : new(), _chat.Visible && _chatLine.Visible);
    /// <summary>For tests: how far down the history is, how far it goes, and what the button for new messages says.</summary>
    public (double at, double end, string news, Rect2 box) ChatAt { get { var b = _chatScroll.GetVScrollBar(); return (b.Value, b.MaxValue - b.Page, _chatNew.Visible ? _chatNew.Text.Trim() : "", _chatScroll.GetGlobalRect()); } }
    Color ChatColor(string who) => P.Others.Prepend(P.Me).FirstOrDefault(p => p.Name == who)?.C ?? Theme_.Text;
    /// <summary>For tests: the color of the last line somebody wrote.</summary>
    public Color? ChatPaint(string who) => _chatLog.GetChildren().OfType<Label>().LastOrDefault(l => (string)l.GetMeta("who") == who)?.GetThemeColor("font_color");
    void ChatFrame(double dt)
    {
        if (_chat == null || P == null) return; bool on = P.On && _g.Playing; if (on != _chatOn) { _chatOn = on; _chatFrom = _chatHad = P.Said.Count; _chatSeen = -1; _chatLeft = 0; if (!on) CloseChat(); }
        if (!on) { _chat.Visible = false; return; }
        if (_chatOpen != _chatLine.Visible) { _chatOpen = !_chatOpen; _chatSeen = -1; _chatEnd = true; _chatScroll.VerticalScrollMode = _chatOpen ? ScrollContainer.ScrollMode.Auto : ScrollContainer.ScrollMode.ShowNever; _chat.MouseFilter = _chatOpen ? MouseFilterEnum.Stop : MouseFilterEnum.Ignore; _chatScroll.MouseFilter = _chatOpen ? MouseFilterEnum.Pass : MouseFilterEnum.Ignore; } // over the short one the mouse still reaches the city
        if (P.Said.Count != _chatSeen)
        {
            if (P.Said.Count > _chatHad) _chatLeft = 15; int from = Math.Max(_chatFrom, P.Said.Count - (_chatOpen ? ChatKept : ChatLines)); if (_chatSeen >= 0) from = Math.Max(from, _chatSeen); else foreach (var o in _chatLog.GetChildren()) { _chatLog.RemoveChild(o); o.QueueFree(); }
            foreach (var (who, text) in P.Said.Skip(from)) { var l = L($"{who}: {text}", 14, ChatColor(who), false, true); l.SetMeta("who", who); l.CustomMinimumSize = new Vector2(300, 0); l.SizeFlagsHorizontal = SizeFlags.ExpandFill; _chatLog.AddChild(l); }
            _chatSeen = _chatHad = P.Said.Count; while (!_chatOpen && _chatLog.GetChildCount() > ChatLines) { var old = _chatLog.GetChild(0); _chatLog.RemoveChild(old); old.QueueFree(); }
        }
        if (_chatWho != P.Changes) { _chatWho = P.Changes; foreach (var l in _chatLog.GetChildren().OfType<Label>()) l.AddThemeColorOverride("font_color", ChatColor((string)l.GetMeta("who"))); } // whoever left is white, whoever is back has their color again
        _chatLeft -= dt; _chat.Visible = _chatOpen || _chatLeft > 0 && _chatLog.GetChildCount() > 0; if (!_chat.Visible) return; float need = _chatLog.GetCombinedMinimumSize().Y, high = Math.Min(need, Size.Y * 0.4f); if (_chatNew.Visible) high = Math.Max(30, high - _chatNew.GetCombinedMinimumSize().Y - 4); /* the word about new ones takes its room from the end, so the text being read stands still */ if (MathF.Abs(_chatScroll.CustomMinimumSize.Y - high) > 0.5f) _chatScroll.CustomMinimumSize = new Vector2(330, high); _chatScroll.Visible = need > 0;
        // At the end it stays at the end. Whoever has scrolled up keeps their place while others write.
        var b = _chatScroll.GetVScrollBar(); double end = b.MaxValue - b.Page; if (_chatEnd && _chatSet > 0 && b.Value < Math.Min(_chatSet, end) - 1) _chatEnd = false; else if (_chatEnd) b.Value = end; else if (b.Value >= end - 2) _chatEnd = true; _chatSet = _chatEnd ? b.Value : 0; if (_chatEnd) _chatRead = P.Said.Count; int more = P.Said.Count - _chatRead; _chatNew.Visible = more > 0; if (more > 0) _chatNew.Text = more == 1 ? "1 new message below" : $"{more} new messages below";
        if (_chat.Size.Y > _chat.GetCombinedMinimumSize().Y + 1) _chat.ResetSize(); var bar = (Control)_hint.GetParent(); float up = -12; if (bar.IsVisibleInTree() && bar.GlobalPosition.X < 380) up = bar.GlobalPosition.Y - Size.Y - 6; // over an open tray, beside the bar otherwise
        _chat.OffsetTop = _chat.OffsetBottom = up;
    }
}
