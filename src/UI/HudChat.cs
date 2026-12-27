using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Writing to the other players: Enter opens a line at the bottom left, Enter again sends it. What others write shows there for a while.</summary>
public sealed partial class Hud
{
    PanelContainer _chat; VBoxContainer _chatLog; LineEdit _chatLine; int _chatSeen = -1, _chatFrom, _chatHad; bool _chatOn; double _chatLeft; const int ChatLines = 8;
    void BuildChat()
    {
        _chat = new PanelContainer { Visible = false, CustomMinimumSize = new Vector2(350, 0), MouseFilter = MouseFilterEnum.Ignore }; AddChild(_chat); _chat.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomLeft, LayoutPresetMode.Minsize, 12); _chat.GrowVertical = GrowDirection.Begin; var v = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore }; v.AddThemeConstantOverride("separation", 4); _chat.AddChild(v);
        _chatLog = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore }; _chatLog.AddThemeConstantOverride("separation", 2); v.AddChild(_chatLog);
        _chatLine = new LineEdit { PlaceholderText = "Write to the others, Enter sends", MaxLength = 300, Visible = false, CustomMinimumSize = new Vector2(330, 0) }; v.AddChild(_chatLine);
        _chatLine.TextSubmitted += t => { P.Say(t); CloseChat(); }; _chatLine.FocusExited += () => { if (_chatLine.Text == "") CloseChat(); };
        _chatLine.GuiInput += e => { if (e is InputEventKey { Pressed: true, Keycode: Key.Escape }) { _chatLine.AcceptEvent(); CloseChat(); } };
    }
    /// <summary>Whether there is anybody to write to; opens the line if so.</summary>
    public bool OpenChat() { if (P == null || !P.On || !_g.Playing) return false; _chatLine.Visible = true; _chatSeen = -1; _chatLine.CallDeferred(Control.MethodName.GrabFocus); return true; }
    void CloseChat() { if (!_chatLine.Visible) return; _chatLine.Text = ""; _chatLine.Visible = false; _chatLine.ReleaseFocus(); _chatSeen = -1; }
    /// <summary>For tests: the lines on screen, and whether the player is writing.</summary>
    public (List<string> lines, bool writing) Chat => (_chat.Visible ? _chatLog.GetChildren().OfType<Label>().Select(l => l.Text).ToList() : new(), _chat.Visible && _chatLine.Visible);
    void ChatFrame(double dt)
    {
        if (_chat == null || P == null) return; bool on = P.On && _g.Playing; if (on != _chatOn) { _chatOn = on; _chatFrom = _chatHad = P.Said.Count; _chatSeen = -1; _chatLeft = 0; if (!on) CloseChat(); }
        if (!on) { _chat.Visible = false; return; } if (P.Said.Count != _chatSeen)
        {
            if (P.Said.Count > _chatHad) _chatLeft = 15; _chatSeen = _chatHad = P.Said.Count; foreach (var o in _chatLog.GetChildren()) { _chatLog.RemoveChild(o); o.QueueFree(); }
            foreach (var (who, text) in P.Said.Skip(Math.Max(_chatFrom, P.Said.Count - ChatLines))) { var by = P.Others.Prepend(P.Me).FirstOrDefault(p => p.Name == who); var l = L($"{who}: {text}", 14, by?.C ?? Theme_.Text, false, true); l.CustomMinimumSize = new Vector2(330, 0); _chatLog.AddChild(l); }
        }
        _chatLeft -= dt; _chat.Visible = _chatLine.Visible || _chatLeft > 0 && _chatLog.GetChildCount() > 0; if (!_chat.Visible) return; if (_chat.Size.Y > Size.Y * 0.4f && _chatLog.GetChildCount() > 1) { var old = _chatLog.GetChild(0); _chatLog.RemoveChild(old); old.QueueFree(); } // long messages push the oldest out
        var bar = (Control)_hint.GetParent(); float up = -12; if (bar.IsVisibleInTree() && bar.GlobalPosition.X < 380) up = bar.GlobalPosition.Y - Size.Y - 6; // over an open tray, beside the bar otherwise
        _chat.OffsetTop = _chat.OffsetBottom = up;
    }
}