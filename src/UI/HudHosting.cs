using System;
using System.Linq;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>The password of the room server in the menus, and the way without it: one of the players' own computers is the server, with a port passed on by the router.</summary>
public partial class Hud
{
    string _typed = "";

    /// <summary>Asks for the password. What was typed stays when the menu is drawn anew.</summary>
    void PasswordPart(VBoxContainer v, bool wrong)
    {
        v.AddChild(Say(wrong ? "That is not the password. Ask whoever runs the server." : "This server is only for friends of whoever runs it. Type its password once, the game remembers it.", wrong ? Theme_.Warn : null)); var e = new LineEdit { Text = _typed, PlaceholderText = "Server password", MaxLength = 100, Secret = true, CustomMinimumSize = new Vector2(300, 0) }; e.TextChanged += t => _typed = t; Button ok = null;
        async void Done() { if (e.Text.Trim() == "" || ok.Disabled) return; ok.Disabled = true; string t = e.Text; var key = await Task.Run(() => RoomServer.SecretOf(t)); if (!IsInstanceValid(this)) return; bool same = Rooms.Secret != null && key.AsSpan().SequenceEqual(Rooms.Secret); if (IsInstanceValid(ok) && same) ok.Disabled = false; if (same) { Toast("That one was not right", 3); return; } Rooms.Secret = key; Settings.Save(_g); }
        ok = B("OK", Done, "people"); e.TextSubmitted += _ => Done(); v.AddChild(Row(e, ok)); v.AddChild(B("Don't have the password?", OpenHosting, "pin", "Play with friends elsewhere without this server: one of your computers does its work"));
    }

    static string Gateway() { try { return NetworkInterface.GetAllNetworkInterfaces().Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType is not (NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel or NetworkInterfaceType.Ppp)).Select(n => n.GetIPProperties()).Where(p => p.UnicastAddresses.Any(a => a.Address.ToString() == Finder.Here())).SelectMany(p => p.GatewayAddresses).Select(g => g.Address).FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork && a.ToString() != "0.0.0.0")?.ToString(); } catch (Exception e) when (e is NetworkInformationException or PlatformNotSupportedException or NotImplementedException) { return null; } }

    /// <summary>Step by step: one computer is the server. Shows this computer's own numbers, so that nobody has to look for them.</summary>
    public void OpenHosting()
    {
        var v = Window("Play without the password", 720); var s = new ScrollContainer { CustomMinimumSize = new Vector2(700, 600), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled }; v.AddChild(s); var box = new VBoxContainer { CustomMinimumSize = new Vector2(675, 0) }; box.AddThemeConstantOverride("separation", 10); s.AddChild(box); string here = Finder.Here(), gate = Gateway(); int port = Session.Port;
        Label Text(string t, int size = 14, Color? c = null) { var l = L(t, size, c ?? Theme_.Dim, false, true); l.CustomMinimumSize = new Vector2(590, 0); return l; }
        var top = Text("One of you is the server: that computer opens the city, and the others connect straight to it. The router at that home has to let them through. You set this up once, and only that one player does it.", 15, Theme_.Text); top.CustomMinimumSize = new Vector2(670, 0); box.AddChild(top); box.AddChild(new HostingMap { Port = port, Here = here });
        int n = 0; VBoxContainer Part(string head) { n++; var p = new PanelContainer(); p.AddThemeStyleboxOverride("panel", Theme_.Box(Theme_.Raised, 8, 14, 10)); box.AddChild(p); var r = Row(); r.AddThemeConstantOverride("separation", 14); p.AddChild(r); var no = L($"{n}", 26, Theme_.Accent, true); no.CustomMinimumSize = new Vector2(26, 0); no.SizeFlagsVertical = SizeFlags.ShrinkBegin; r.AddChild(no); var q = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill }; q.AddThemeConstantOverride("separation", 6); r.AddChild(q); q.AddChild(L(head, 16, null, true)); return q; }
        void Value(VBoxContainer to, string name, string what) { var a = L(name, 14, Theme_.Dim); a.CustomMinimumSize = new Vector2(190, 0); to.AddChild(Row(a, L(what, 16, Colors.White, true), Stretch(), Go(B("Copy", () => { DisplayServer.ClipboardSet(what); Toast("Copied", 0); })))); }

        var q1 = Part("Choose the computer that is the server"); q1.AddChild(Text("Take the one with the best internet and the strongest processor. It has to be on, with the city open, whenever you play. Do the next steps on that computer. If a VPN runs there, turn it off while you play."));
        var q2 = Part("Open the city on it"); q2.AddChild(Text("Load the city, then Menu, Play together, Open this city to others. " + (Game.Mac ? "If the Mac asks whether the game may accept connections, allow it." : Game.Linux ? $"If this computer has a firewall, allow TCP port {port} in it." : "If Windows asks whether the game may use the network, tick private networks and allow it.")));
        var q3 = Part("Open the settings page of your router"); q3.AddChild(Text("Type this address into a web browser. The name and password for it are often on a sticker on the router. Some routers use an app instead.")); if (gate != null) { Value(q3, "Your router", gate); q3.AddChild(Row(Go(B("Open that page", () => OS.ShellOpen("http://" + gate), "map")))); } else q3.AddChild(Text("The address is on the same sticker, often 192.168.0.1 or 192.168.1.1."));
        var q4 = Part("Pass the port on"); q4.AddChild(Text("Look for Port forwarding. It may be under Advanced, NAT, Firewall or Virtual server. Add one entry with these numbers. If the page asks for an outside and an inside port, use the same number for both.")); Value(q4, "Port", port.ToString()); Value(q4, "Protocol", "TCP"); Value(q4, "To this computer", here); q4.AddChild(Text("The last number can change when the computer starts again. Many routers can keep it the same: look for Address reservation or Static DHCP. If friends can't get in one day, look here first."));
        var q5 = Part("Give your friends your outside address"); q5.AddChild(Text($"Search the web for \"what is my IP\" on that computer. It looks like 203.0.113.7. Your friends type it under Join a city, with the port behind it, like 203.0.113.7:{port}. Then you click Let in. The address can change from time to time, so look again if it stops working.")); q5.AddChild(Text("Send it only to people you trust, and close the city when you are done. What is sent is not encrypted."));
        var w = new PanelContainer(); w.AddThemeStyleboxOverride("panel", Theme_.Box(Theme_.Raised, 8, 14, 10)); box.AddChild(w); var wv = new VBoxContainer(); wv.AddThemeConstantOverride("separation", 6); w.AddChild(wv); wv.AddChild(L("It does not work?", 16, Theme_.Warn, true));
        foreach (string t in new[] { "Try it from another home. From inside your own, the outside address often does not work even when all is well.", "Is the city open to others, and does everybody have the same version of the game?", "Compare the outside address on the router's own page with the one from the web. If they differ, or the router's begins with 100.64 to 100.127, your internet provider shares one address among many homes. Then no port can be passed on. Ask the provider for an address of your own, or let another player be the server.", "Two routers in a row, for example the provider's box and your own: both have to pass the port on, or set the first one to bridge mode." }) { var l = Text("\u2022  " + t); l.CustomMinimumSize = new Vector2(640, 0); wv.AddChild(l); }
        box.AddChild(Row(B("Back", () => { if (_g.Playing) OpenParty(); else OpenJoin(); }, "home")));
    }
}

/// <summary>Who connects to whom: friends, the internet, the router, the computer with the city.</summary>
public partial class HostingMap : Control
{
    public int Port; public string Here = ""; public HostingMap() { CustomMinimumSize = new Vector2(675, 104); }
    public override void _Draw()
    {
        var spots = new (float x, string name, string sub)[] { (75, "Friends", "Join a city"), (285, "Your router", $"passes on port {Port}"), (560, "The server", Here) }; float y = 34;
        void Way(float a, float b, string t) { DrawLine(new Vector2(a, y), new Vector2(b - 10, y), Theme_.Accent, 2, true); DrawColoredPolygon(new[] { new Vector2(b, y), new Vector2(b - 11, y - 6), new Vector2(b - 11, y + 6) }, Theme_.Accent); var s = Theme_.Font.GetStringSize(t, HorizontalAlignment.Left, -1, 12); DrawString(Theme_.Font, new Vector2((a + b - s.X) / 2, y - 9), t, HorizontalAlignment.Left, -1, 12, Theme_.Dim); }
        Way(125, 235, "internet"); Way(335, 510, "your home"); foreach (var (x, name, sub) in spots) { DrawStyleBox(Theme_.Box(Theme_.Raised, 8, 0, 0, Theme_.Accent), new Rect2(x - 46, 10, 92, 48)); void Mid(string t, float at, int size, Color c, Font f) { var s = f.GetStringSize(t, HorizontalAlignment.Left, -1, size); DrawString(f, new Vector2(x - s.X / 2, at), t, HorizontalAlignment.Left, -1, size, c); } Mid(name, 39, 14, Colors.White, Theme_.Bold); Mid(sub, 80, 13, Theme_.Dim, Theme_.Font); }
    }
}
