using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>Rooms on the room server in the menus for playing together, and the offer of a new version on the title screen.</summary>
public partial class Hud
{
    VBoxContainer _roomBox; string _roomsSeen; bool _roomsBusy; ulong _roomsAt; List<Rooms.Room> _rooms_; string _roomsSay = ""; bool _roomsLocked, _roomsWrong; byte[] _roomsKey;

    Button Choice(string name, string what, string icon, Action act) { var b = B(name + "\n      " + what, act, icon); b.Alignment = HorizontalAlignment.Left; b.CustomMinimumSize = new Vector2(430, 54); return b; }
    /// <summary>For the host: who else may come in over the server, or what is there to know about the open room.</summary>
    void RoomPart(VBoxContainer v)
    {
        if (Rooms.Server == "") { v.AddChild(B("Set a room server", OpenRoomServer, "gear", "For playing over the internet without changing anything on your router")); return; }
        if (P.Room is not { } r) { v.AddChild(Choice("Friends with a code", "Anywhere. You get a code to send them", "pin", () => Open(false))); v.AddChild(Choice("Everybody on the server", "Anywhere. Your city is in the list of the server", "people", () => Open(true))); v.AddChild(B("Don't have the server password?", OpenHosting, "eye")); return; }
        if (r.Locked) { PasswordPart(v, r.Wrong); v.AddChild(B("Close the room", () => P.CloseRoom(), "close")); return; } if (!r.Up) v.AddChild(Say(r.Trouble, Theme_.Warn)); string code = Rooms.Pretty(r.Code); var c = L(code, 30, Colors.White, true); v.AddChild(Row(L(r.Public ? "Everybody on the server" : "Friends with a code", 15), Stretch(), c, B("Copy", () => { DisplayServer.ClipboardSet(code); Toast("Code copied", 0); }))); v.AddChild(Say(r.Public ? "Your city is in the list under Join a city. The code works too." : "Give your friends this code. They type it under Join a city, and you let each of them in.")); v.AddChild(B("Close the room", () => P.CloseRoom(), "close", "Whoever is here can stay. Nobody else finds the city through the server"));
        void Open(bool open) { Settings.Save(_g); if (P.OpenRoom(open) is { } why) Toast(why, 3); }
    }
    public void OpenRoomServer()
    {
        var v = Window("Room server", 460); v.AddChild(Say("Lists open cities, connects players over the internet and offers new versions of the game." + (Rooms.Built != "" ? " Leave this empty for the one that came with the game." : ""))); var e = new LineEdit { Text = Settings.Rooms, PlaceholderText = "Address", MaxLength = 200, CustomMinimumSize = new Vector2(300, 0) }; void Done() { Settings.Rooms = Session.Clean(e.Text, 200); Settings.Save(_g); _rooms_ = null; _roomsSeen = null; CloseWindow(); if (_g.Playing) OpenParty(); else OpenJoin(); } e.TextSubmitted += _ => Done(); v.AddChild(Row(e, B("Save", Done, "people")));
    }

    /// <summary>For whoever wants to join: the public rooms, asked for every few seconds while the window is open.</summary>
    void RoomList(VBoxContainer v) { v.AddChild(Row(L("Open cities on the server", 13, Theme_.Dim), Stretch(), B("Room server", OpenRoomServer, "gear"))); _roomBox = new VBoxContainer(); v.AddChild(_roomBox); _roomsSeen = null; _roomsAt = 0; }
    async void AskRooms() { _roomsBusy = true; _roomsKey = Rooms.Secret; try { _rooms_ = await Rooms.List(Rooms.Server); _roomsSay = ""; _roomsLocked = false; } catch (Rooms.Locked e) { _rooms_ = null; _roomsSay = e.Message; _roomsLocked = true; _roomsWrong = e.Wrong; _roomsSeen = null; } catch (Rooms.Says e) { _rooms_ = null; _roomsSay = e.Message; _roomsLocked = false; } _roomsBusy = false; _roomsAt = Time.GetTicksMsec() + 5000; }
    void ShowRooms()
    {
        if (_roomBox == null || !IsInstanceValid(_roomBox)) return; if (Rooms.Server != "" && !_roomsBusy && (_roomsLocked ? Rooms.Secret != _roomsKey : Time.GetTicksMsec() >= _roomsAt)) AskRooms(); string say = Rooms.Server == "" ? "No room server is set" : _roomsSay != "" ? _roomsSay : _rooms_ == null ? "Looking" : _rooms_.Count == 0 ? "None right now. Did a friend send you a code? Type it below" : ""; string now = say + string.Join("|", _rooms_ ?? new()); if (now == _roomsSeen) return; _roomsSeen = now; Wipe(_roomBox); if (_roomsLocked && Rooms.Server != "") { PasswordPart(_roomBox, _roomsWrong); return; } if (say != "") { _roomBox.AddChild(L(say, 14, Theme_.Dim)); return; }
        var box = _roomBox; if (_rooms_.Count > 4) { var s = new ScrollContainer { CustomMinimumSize = new Vector2(450, 250), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled }; box.AddChild(s); s.AddChild(box = new VBoxContainer()); }
        foreach (var r in _rooms_) { bool same = r.Version == Session.Version; var b = B($"{r.City}\n{r.Who}, {r.Players} of {r.Most} players{(Session.Differs(r.Version) is { } d ? ", " + d : r.Players >= r.Most ? ", full" : "")}", () => { Settings.Save(_g); P.Join(r.Code); }, null, Rooms.Pretty(r.Code)); b.Alignment = HorizontalAlignment.Left; b.CustomMinimumSize = new Vector2(440, 54); b.Disabled = !same || r.Players >= r.Most; box.AddChild(b); }
    }

    // ------------------------------------------------------------ new versions

    async void OfferUpdate(VBoxContainer v) { Updates.Tidy(); if (!await Updates.Look() || !IsInstanceValid(this) || !IsInstanceValid(v) || v != _title) return; var b = B($"Update to version {Updates.Found.Version}", OpenUpdate, "star"); b.CustomMinimumSize = new Vector2(280, 46); b.AddThemeColorOverride("font_color", Theme_.Good); v.AddChild(b); v.MoveChild(b, 2); }
    /// <summary>What this version brings, and a look whether there is a newer one.</summary>
    public void OpenVersion()
    {
        var v = Window($"Version {Updates.Mine}", 460); if (Updates.NewsFor == Updates.Mine) { v.AddChild(L("New in this version", 14, Theme_.Accent, true)); foreach (string s in Updates.News) { var l = L("\u2022  " + s, 14, null, false, true); l.CustomMinimumSize = new Vector2(430, 0); v.AddChild(l); } v.AddChild(Gap(4)); }
        var say = Say(""); say.Visible = false; Button look = null; look = B("Look for updates", Ask, "star"); v.AddChild(look); v.AddChild(say);
        async void Ask()
        {
            look.Disabled = true; say.Visible = true; say.Text = "Looking"; bool any = await Updates.Look(true); if (!IsInstanceValid(this) || !IsInstanceValid(say)) return; look.Disabled = false; if (any) { CloseWindow(); OpenUpdate(); return; } say.Text = Updates.Answered ? "You have the newest version." : "Neither GitHub nor the room server answered. Try again later.";
        }
    }
    /// <summary>The button and the line that says how it goes, for tests.</summary>
    public (Button go, Label say) Updating { get; private set; }
    public void OpenUpdate()
    {
        var n = Updates.Found; if (n == null) return; var f = n.Files[Updates.System_]; string target = Updates.Target; var v = Window($"Version {n.Version}", 460); v.AddChild(Say($"You have {Updates.Mine}. The download is {f.Size / 1e6:0} MB. The game then closes, puts the new version in place and starts again. Your cities stay as they are.")); var say = Say(""); var bar = new ProgressBar { CustomMinimumSize = new Vector2(430, 22), Visible = false, MaxValue = 1, Step = 0.001 }; v.AddChild(bar); v.AddChild(say); var stop = new CancellationTokenSource(); v.TreeExiting += () => stop.Cancel(); Button go = null; go = B("Update now", Start, "star"); v.AddChild(go); Updating = (go, say);
        async void Start()
        {
            if (Updates.Obstacle(target, f.Size * 4) is { } no) { say.Text = no; return; } go.Disabled = true; bar.Visible = true; double share = 0; say.Text = "Downloading"; string server = Rooms.Server, dir = Updates.Folder; var job = Task.Run(async () => { string zip = await Updates.Fetch(server, f, dir, x => Volatile.Write(ref share, x), stop.Token, Rooms.Use == null ? n.Version : null); Volatile.Write(ref share, 1); string fresh = Updates.Unpack(zip, target); File.Delete(zip); return fresh; });
            while (!job.IsCompleted) { await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); if (!IsInstanceValid(bar)) return; bar.Value = Volatile.Read(ref share); if (bar.Value >= 1) say.Text = "Checking and unpacking"; } if (!IsInstanceValid(this) || !IsInstanceValid(say)) return;
            try { string fresh = await job; Updates.Swap(target, fresh, System.Environment.ProcessId); _g.Quit(); } catch (Exception e) { say.Text = e is Rooms.Says ? e.Message : "That did not work: " + e.Message + ". Nothing was changed"; go.Disabled = false; bar.Visible = false; }
        }
    }
}
