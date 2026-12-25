using System;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// Only for tests with a window (scenes under res://tests): says in plain words which test runs and that the city is still opening, instead of an empty blue window, and makes room as soon as
/// there is something to see. Say puts a caption at the lower edge, for whoever watches. In the game itself it goes away at once.
/// </summary>
public partial class TestBanner : CanvasLayer
{
    static TestBanner I; Node2D _card, _line; string _name, _say; double _t; int _seen;
    static string Words(string n) => n switch { "Cross" => "crosswalks in the middle of a road", "BirdTest" => "birds", "Playtest" => "Claude plays the game", "Rides" => "people in the subway", "Trams" or "Loops" or "Rounds" => "streetcars turning back", "Ramps" or "Flow" => "ramps and merging", "Street" or "Rows" => "cars on a street", "LandTest" => "buying land", "HoodLook" => "neighborhoods and trips", "Postcards" or "Above" => "taking pictures", "Demo" => "the demo city", "UndoKeys" => "undo", "Menus" or "Scroll" => "menus", "MapTest" => "the map", _ => n };

    public override void _Ready()
    {
        string scene = OS.GetCmdlineArgs().FirstOrDefault(a => a.StartsWith("res://tests/")); if (scene == null || DisplayServer.GetName() == "headless") { QueueFree(); return; }
        I = this; Layer = 120; _name = Words(System.IO.Path.GetFileNameWithoutExtension(scene)); DisplayServer.WindowSetTitle($"City Game test: {_name}"); _card = new(); AddChild(_card); _line = new(); AddChild(_line);
        // Straight to the graphics card: the test may keep the game busy before the first picture.
        Card("The city opens in a moment"); RenderingServer.ForceDraw(true, 0.01); RenderingServer.ForceDraw(true, 0.01); _dir = ShotRig_("banner"); Photo();
    }
    // For checking this banner: --banner folder saves what the window shows, at the start and every three seconds.
    string _dir; double _all, _next = 3; int _n; static string ShotRig_(string k) { var a = OS.GetCmdlineUserArgs(); int i = Array.IndexOf(a, "--" + k); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; } void Photo() { if (_dir == null) return; System.IO.Directory.CreateDirectory(_dir); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(_dir, $"b{_n++:00}.png")); }
    // Asking for a window that does not take the keyboard drops its "visible" mark on Windows, and the screen keeps the first picture, an empty blue one. This puts the mark back.
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h); [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int how); int _tick;
    void Seen()
    {
        if (_tick++ % 15 != 0) return; if (_tick < 200) DisplayServer.WindowSetTitle($"City Game test: {_name}"); if (OS.GetName() != "Windows") return; var h = (IntPtr)DisplayServer.WindowGetNativeHandle(DisplayServer.HandleType.WindowHandle); if (h != IntPtr.Zero && !IsWindowVisible(h)) ShowWindow(h, 8); // 8: show it, but leave the keyboard where it is
    }
    void Card(string more)
    {
        var r = _card.GetCanvasItem(); RenderingServer.CanvasItemClear(r); var s = GetViewport().GetVisibleRect().Size; RenderingServer.CanvasItemAddRect(r, new Rect2(Vector2.Zero, s), new Color(0.055f, 0.075f, 0.10f)); var f = ThemeDB.FallbackFont;
        f.DrawString(r, new Vector2(0, s.Y * 0.47f), "Test: " + _name, HorizontalAlignment.Center, s.X, 34, Colors.White); f.DrawString(r, new Vector2(0, s.Y * 0.47f + 42), more, HorizontalAlignment.Center, s.X, 18, new Color(0.65f, 0.75f, 0.85f));
    }
    /// <summary>What is happening right now, for whoever watches. Null takes the caption away.</summary>
    public static void Say(string what) { if (I == null) return; I._say = what; var r = I._line.GetCanvasItem(); RenderingServer.CanvasItemClear(r); if (what == null) return; var s = I.GetViewport().GetVisibleRect().Size; var f = ThemeDB.FallbackFont; float w = f.GetStringSize(what, HorizontalAlignment.Left, -1, 20).X + 36; RenderingServer.CanvasItemAddRect(r, new Rect2((s.X - w) / 2, 64, w, 38), new Color(0.05f, 0.08f, 0.12f, 0.85f)); f.DrawString(r, new Vector2((s.X - w) / 2 + 18, 90), what, HorizontalAlignment.Left, -1, 20, Colors.White); }
    public override void _Process(double delta)
    {
        Seen(); _all += delta; if (_dir != null && _all > _next && _n < 12) { _next = _all + 3; Photo(); } if (_card == null || !_card.Visible) return; _t += delta; bool game = IsInstanceValid(Game.I) && Game.I.IsInsideTree(), there = game ? Game.I.Life != null && !Game.I.Busy : GetViewport().GetCamera3D() != null; _seen = there ? _seen + 1 : 0; if (_seen > 3) _card.Visible = false; else Card(_t < 1.5 ? "The city opens in a moment" : $"The city opens in a moment ({_t:0} s)");
    }
}