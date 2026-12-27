using System;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>The menus for playing together: opening the city, joining one, who is there, and who knocks.</summary>
public partial class Hud
{
    Session P => _g.Party; HFlowContainer _players; VBoxContainer _knocks, _partyBox; int _partySeen = -1; readonly System.Collections.Generic.List<(Session.Player p, Button b)> _names = new(); Finder _finder; string _foundSeen; VBoxContainer _foundBox;

    /// <summary>The names at the top of the screen. A click goes to where that player looks.</summary>
    void BuildParty()
    {
        var v = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore }; AddChild(v); v.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterTop, LayoutPresetMode.Minsize, 12); v.GrowHorizontal = GrowDirection.Both; v.AddThemeConstantOverride("separation", 8); _players = new HFlowContainer { Alignment = FlowContainer.AlignmentMode.Center, MouseFilter = MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(550, 0) }; /* no wider than the room between the two bars: more players go on in a second line */ _players.AddThemeConstantOverride("h_separation", 6); _players.AddThemeConstantOverride("v_separation", 6); v.AddChild(_players); _knocks = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore }; v.AddChild(_knocks);
    }
    void PartyFrame()
    {
        if (P == null || _players == null) return; string lost = $"{P.Adrift} {P.Joining} {P.Status}"; if (lost != _lostSeen) { _lostSeen = lost; _partySeen = -1; if (_lostBox != null && IsInstanceValid(_lostBox)) FillLost(); } if (_finder != null) ShowFound(); ShowRooms(); if (P.Hosting) foreach (var (q, b) in _names) if (IsInstanceValid(b) && !b.IsQueuedForDeletion()) { string t = P.Progress(q) is { } far ? $"{q.Name}, {far}" : q.Name; if (b.Text != t) b.Text = t; } if (_partySeen == P.Changes) return; _names.Clear(); _partySeen = P.Changes; Wipe(_players); Wipe(_knocks); if (P.On && _g.Playing) foreach (var p in P.Others.Prepend(P.Me)) { var q = p; bool me = p == P.Me; var b = B(me ? $"{p.Name} (you)" : p.Name, () => { if (!me) P.Visit(q); }, null, me ? "You" : "Go to where this player looks"); b.AddThemeColorOverride("font_color", p.C); b.AddThemeColorOverride("font_hover_color", p.C.Lightened(0.3f)); if (me) { _players.AddChild(b); continue; } _names.Add((q, b)); _players.AddChild(Bubble(q, b)); } if (P.On && _g.Playing) _players.AddChild(B("Chat", () => OpenChat(), null, "Write to the others (Enter)"));
        if (P.Adrift) { var b = B(P.Joining ? "Not connected, joining again" : "Not connected", OpenLost, "people", "This is only a copy that stands still. Click to join again or to leave it"); b.AddThemeColorOverride("font_color", Theme_.Warn); b.AddThemeColorOverride("font_hover_color", Theme_.Warn); _players.AddChild(b); }
        foreach (var p in P.Knocking) if (p.Name != "") { var q = p; var box = new PanelContainer(); box.AddChild(Row(L($"{p.Name} wants to join your city", 15), B("Let in", () => P.Let(q, true), "people"), B("No", () => P.Let(q, false), "close"))); _knocks.AddChild(box); } if (_partyBox != null && IsInstanceValid(_partyBox)) FillParty();
    }
    /// <summary>A player's name and eye in one bubble, both in that player's color, so that nobody has to guess whose eye it is. While this view follows them the bubble has a border.</summary>
    Control Bubble(Session.Player q, Button name)
    {
        var eye = EyeOf(q, ""); eye.CustomMinimumSize = new Vector2(36, 0); foreach (var i in eye.GetChildren().OfType<Icon>()) i.Modulate = P.Watched == q ? Colors.White : q.C; void Side(Button b, bool left) { foreach (string s in new[] { "normal", "hover", "pressed", "hover_pressed" }) { var x = (StyleBoxFlat)b.GetThemeStylebox(s, "Button").Duplicate(); if (s == "normal") x.BgColor = Colors.Transparent; if (left) { x.CornerRadiusTopRight = x.CornerRadiusBottomRight = 0; x.ContentMarginRight = 8; } else x.CornerRadiusTopLeft = x.CornerRadiusBottomLeft = 0; b.AddThemeStyleboxOverride(s, x); } }
        var box = new PanelContainer { Theme = Theme_.Get() }; bool on = P.Watched == q; var back = Theme_.Box(Theme_.Raised, 7, 0, 0, on ? q.C : null); back.DrawCenter = true; box.AddThemeStyleboxOverride("panel", back); var r = Row(name, eye); r.AddThemeConstantOverride("separation", 0); box.AddChild(r); box.Ready += () => { Side(name, true); Side(eye, false); }; return box;
    }
    /// <summary>The button that lets this view follow another player's, pressed for as long as it does.</summary>
    Button EyeOf(Session.Player q, string text) { var b = B(text, () => { if (P.Watched == q) { P.StopWatching(); return; } CloseWindow(); Toast(P.Watch(q) ?? $"Watching {q.Name}. Move the view to stop", 0); }, "eye", $"See what {q.Name} sees, until you move the view", true); b.SetPressedNoSignal(P.Watched == q); return b; }
    void NameRow(VBoxContainer v) { var e = new LineEdit { Text = Settings.Player, MaxLength = 24, PlaceholderText = "Player", CustomMinimumSize = new Vector2(240, 0) }; e.TextChanged += t => { Settings.Player = Session.Clean(t, 24); }; e.FocusExited += () => Settings.Save(_g); var l = L("Your name", 14); l.CustomMinimumSize = new Vector2(110, 0); v.AddChild(Row(l, e)); }
    Label Say(string t, Color? c = null) { var l = L(t, 14, c ?? Theme_.Dim, false, true); l.CustomMinimumSize = new Vector2(430, 0); return l; }

    VBoxContainer _lostBox; string _lostSeen;
    /// <summary>For a guest who lost the others: that they are out, what they are looking at, and the way back in, with every step of it.</summary>
    public void OpenLost() { var v = Window("You are no longer connected", 480); _lostBox = new VBoxContainer(); _lostBox.AddThemeConstantOverride("separation", 8); v.AddChild(_lostBox); FillLost(); }
    void FillLost()
    {
        Wipe(_lostBox); var v = _lostBox; string who = P.HostWas; if (P.Joining)
        {
            v.AddChild(L(P.Status == "Waiting to be let in" ? $"Waiting for {who} to let you in" : P.Status, 16, Colors.White, true)); v.AddChild(Say("You are not in the city yet. It opens by itself as soon as you are in.")); v.AddChild(B("Stop waiting", () => P.Stop(false), "close")); return;
        }
        if (P.Status != "") v.AddChild(Say(P.Status.StartsWith("Nobody answers") ? $"Nobody answers. Either {who} has closed the city, or one of you has no internet right now." : P.Status.TrimEnd('.') + ".", Theme_.Warn)); v.AddChild(Say(P.Adrift ? $"You are not in {who}'s city any more. What you still see is only a copy that stands still: you can look around, but not build. The real city is safe with {who}." : $"You did not get into {who}'s city. It is safe with {who}."));
        v.AddChild(Choice("Join again", $"Back into {who}'s city. {who} has to let you in", "people", P.Again)); v.AddChild(Choice("Back to the title", P.Adrift ? "Leaves this copy. Nothing gets lost" : "Play something else", "home", () => { CloseWindow(); _g.Title(); }));
    }

    public void OpenParty() { if (P.Adrift) { OpenLost(); return; } if (!_g.Playing) { OpenJoin(); return; } var v = Window("Play together", 460); _partyBox = new VBoxContainer(); _partyBox.AddThemeConstantOverride("separation", 8); v.AddChild(_partyBox); FillParty(); }
    void FillParty()
    {
        Wipe(_partyBox); var v = _partyBox; if (!P.On)
        {
            v.AddChild(Say("Build in one city together: up to three players at home, and as many as the server allows over the server. It stays on this computer, and you let each of them in. Everybody needs the same version of the game.")); NameRow(v); v.AddChild(L("Who can join?", 15, null, true)); v.AddChild(Choice("Only at home", "Your home network. Needs no server and no password", "home", () => { Settings.Save(_g); if (P.Host() is { } why) Toast(why, 3); })); RoomPart(v); v.AddChild(Gap(4)); v.AddChild(B("Join another city instead", OpenJoin, "play1")); v.AddChild(Say(Game.Mac ? "Your Mac may ask once whether the game may find devices on your network. Allow it." : Game.Linux ? $"If this computer has a firewall, allow TCP port {P.At} in it." : "Windows may ask once whether the game may use the network. Allow it for private networks.")); return;
        }
        if (P.Hosting) { if (P.Room == null) v.AddChild(L("Open to your home network. Let more people in?", 15, null, true)); RoomPart(v); if (P.Room != null) v.AddChild(Say($"Players in your home network find the city by themselves under Join a city, or with {P.Address}. That address works nowhere else: friends elsewhere need the {(P.Room.Public ? "list or the " : "")}code.")); else { v.AddChild(Say("Players in your home network find the city by themselves under Join a city, or type this address, which works only there:")); var a = new LineEdit { Text = P.Address, Editable = false, SelectAllOnFocus = true }; v.AddChild(Row(a, B("Copy", () => { DisplayServer.ClipboardSet(P.Address); Toast("Address copied", 0); }))); a.SizeFlagsHorizontal = SizeFlags.ExpandFill; } if (Rooms.Server == "") v.AddChild(Say($"Over the internet your router has to pass port {P.At} (TCP) on to this computer, and the others use your public address. What is sent is not encrypted.")); }
        else v.AddChild(Say("You are a guest. The city is saved on the host's computer. Only the host can turn dev mode on, save it or open another city."));
        if (P.Hosting) v.AddChild(L($"{P.Others.Count + 1} of {P.Most} players{(P.Room is { Up: true } ? ". The server sets that number" : "")}", 13, Theme_.Dim)); foreach (var p in P.Others.Prepend(P.Me)) { var q = p; var n = L(p == P.Me ? $"{p.Name} (you)" : p.Name, 16, p.C, true); var r = Row(n, L(p.Seat == 0 ? "Host" : P.Progress(p) != null ? "On the way in" : "Guest", 13, Theme_.Dim), Stretch()); if (p != P.Me) { r.AddChild(B("Go there", () => { CloseWindow(); P.Visit(q); }, "pin")); r.AddChild(EyeOf(q, "Watch")); } if (P.Hosting && p != P.Me) r.AddChild(B("Send away", () => P.Remove(q), "close")); v.AddChild(r); }
        foreach (var p in P.Knocking) if (p.Name != "") { var q = p; v.AddChild(Row(L($"{p.Name} wants to join", 15), Stretch(), B("Let in", () => P.Let(q, true), "people"), B("No", () => P.Let(q, false), "close"))); }
        var cones = B("Show where the others look", () => { }, "eye", "The see-through cones from their cameras to the ground. Their pointers always show", true); cones.ButtonPressed = P.Cones; cones.Toggled += x => P.Cones = x; v.AddChild(cones); v.AddChild(P.Hosting ? B("Close the city to others", () => P.Stop(), "close") : B("Leave this city", () => { CloseWindow(); P.Stop(); }, "close"));
    }

    public void OpenJoin()
    {
        var v = Window("Join a city", 480); NameRow(v); RoomList(v); v.AddChild(L("Open cities in your network", 13, Theme_.Dim)); _foundBox = new VBoxContainer(); v.AddChild(_foundBox); _foundSeen = null; _finder?.Dispose(); try { _finder = new Finder(Session.Home); } catch (System.Net.Sockets.SocketException) { _finder = null; } var e = new LineEdit { PlaceholderText = "Room code or address", CustomMinimumSize = new Vector2(330, 0) }; var say = Say(""); var go = B("Join", () => { Settings.Save(_g); P.Join(e.Text); }, "people"); e.TextSubmitted += _ => go.EmitSignal(BaseButton.SignalName.Pressed); v.AddChild(L("Or type the room code, like ABC-DEF, or the host's address", 13, Theme_.Dim)); v.AddChild(Row(e, go)); v.AddChild(say); var stop = B("Stop waiting", () => P.Stop(false), "close"); v.AddChild(stop); _joinSay = say; _joinStop = stop; v.TreeExiting += () => { _finder?.Dispose(); _finder = null; if (P.Joining) P.Stop(false); }; ShowFound();
    }
    Label _joinSay; Button _joinStop; public int FoundCities => _finder?.Found.Count ?? 0; public bool TitleOff => _title == null;
    void ShowFound()
    {
        if (_joinSay != null && IsInstanceValid(_joinSay)) { _joinSay.Text = P.Status; _joinSay.Visible = P.Status != ""; _joinStop.Visible = P.Joining; } if (_foundBox == null || !IsInstanceValid(_foundBox)) return; var l = _finder?.Found ?? new(); string now = string.Join("|", l); if (now == _foundSeen) return; _foundSeen = now; Wipe(_foundBox); if (l.Count == 0) _foundBox.AddChild(L("None yet. The host opens one with Menu, Play together", 14, Theme_.Dim));
        foreach (var (at, city, who, n, most, ver) in l) { bool ok = ver == Session.Version && n < most; var b = B($"{city}\n{who}, {n} of {most} players{(Session.Differs(ver) is { } d ? ", " + d : n >= most ? ", full" : "")}", () => { Settings.Save(_g); P.Join(at); }, null, at); b.Alignment = HorizontalAlignment.Left; b.CustomMinimumSize = new Vector2(450, 54); b.Disabled = !ok; _foundBox.AddChild(b); }
    }
}