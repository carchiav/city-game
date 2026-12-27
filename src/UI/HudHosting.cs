using System;
using System.Linq;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>The password of the room server in the menus, and the way without the server: one of the players is the host and opens a port on the router.</summary>
public partial class Hud
{
    string _typed = "";

    /// <summary>Asks for the password. What was typed stays when the menu is drawn anew.</summary>
    void PasswordPart(VBoxContainer v, bool wrong)
    {
        v.AddChild(Say(wrong ? "That is not the password. Ask whoever runs the server." : "This server is only for friends of whoever runs it. Type its password once, the game remembers it.", wrong ? Theme_.Warn : null)); var e = new LineEdit { Text = _typed, PlaceholderText = "Server password", MaxLength = 100, Secret = true, CustomMinimumSize = new Vector2(300, 0) }; e.TextChanged += t => _typed = t; Button ok = null;
        async void Done() { if (e.Text.Trim() == "" || ok.Disabled) return; ok.Disabled = true; string t = e.Text; var key = await Task.Run(() => RoomServer.SecretOf(t)); if (!IsInstanceValid(this)) return; bool same = Rooms.Secret != null && key.AsSpan().SequenceEqual(Rooms.Secret); if (IsInstanceValid(ok) && same) ok.Disabled = false; if (same) { Toast("That one was not right", 3); return; } Rooms.Secret = key; Settings.Save(_g); }
        ok = B("OK", Done, "people"); e.TextSubmitted += _ => Done(); v.AddChild(Row(e, ok)); v.AddChild(B("Don't have the server password?", OpenHosting, "eye", "Play with friends elsewhere without the server"));
    }

    static string Gateway() { try { return NetworkInterface.GetAllNetworkInterfaces().Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType is not (NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel or NetworkInterfaceType.Ppp)).Select(n => n.GetIPProperties()).Where(p => p.UnicastAddresses.Any(a => a.Address.ToString() == Finder.Here())).SelectMany(p => p.GatewayAddresses).Select(g => g.Address).FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork && a.ToString() != "0.0.0.0")?.ToString(); } catch (Exception e) when (e is NetworkInformationException or PlatformNotSupportedException or NotImplementedException) { return null; } }

    /// <summary>The way without the server, in three steps: this computer is the host, the router opens one port. Shows this computer's own numbers, so that nobody has to look for them.</summary>
    public void OpenHosting()
    {
        var v = Window("Play without the server", 480); string here = Finder.Here(), gate = Gateway(); int port = Session.Port; v.AddChild(Say("One of you is the host. The city runs on their computer, and the others connect straight to it. For that the host opens one port on their router, once. On the host's computer:", Theme_.Text));
        VBoxContainer Part(int n, string head) { var p = new PanelContainer(); p.AddThemeStyleboxOverride("panel", Theme_.Box(Theme_.Raised, 8, 12, 8)); v.AddChild(p); var q = new VBoxContainer(); q.AddThemeConstantOverride("separation", 4); p.AddChild(q); q.AddChild(L($"{n}.  {head}", 16, null, true)); return q; }
        void Value(VBoxContainer to, string name, string what, string copy) { var a = L(name, 14, Theme_.Dim); a.CustomMinimumSize = new Vector2(120, 0); to.AddChild(Row(a, L(what, 16, Colors.White, true), Stretch(), Go(B("Copy", () => { DisplayServer.ClipboardSet(copy); Toast("Copied", 0); })))); }
        Label Text(string t) { var l = Say(t); l.CustomMinimumSize = new Vector2(400, 0); return l; }

        var q1 = Part(1, "Open the port"); q1.AddChild(Text("In the settings of your router, look for Port forwarding and add this:")); Value(q1, "Port", $"{port}, TCP", port.ToString()); Value(q1, "To this computer", here, here); if (gate != null) q1.AddChild(Row(Go(B("Open the router's page", () => OS.ShellOpen("http://" + gate), "map"))));
        var q2 = Part(2, "Open the city"); if (P.Hosting) q2.AddChild(L("Done, it is open.", 14, Theme_.Good)); else if (_g.Playing && !P.On) q2.AddChild(Row(Go(B("Open this city now", () => { if (P.Host() is { } why) Toast(why, 3); else OpenHosting(); }, "people")))); else q2.AddChild(Text("Load your city. Then Menu, Play together, Don't have the server password? brings you back here."));
        var q3 = Part(3, "Send your friends your address"); q3.AddChild(Text("Search the web for \"what is my IP\" and send them that number. They type it under Join a city, and you let them in."));
        v.AddChild(Say("It does not work? Turn off any VPN on this computer. Some internet providers do not allow open ports: then let another friend be the host.")); v.AddChild(Row(B("Back", () => { if (_g.Playing) OpenParty(); else OpenJoin(); }, "home")));
    }
}
