using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Threading.Tasks; using Godot;
namespace CityGame;

/// <summary>
/// The whole game, played from outside: whoever plays looks at a picture, writes down what to do, and gets the next picture. Nothing but mouse and keys reaches the game.
/// --dir folder: write steps to "do.txt" there (first under another name, then rename). They are done one after the other, then "seen n.jpg" and "seen n.txt" appear; pixels count in the picture.
/// Steps: click x y | rclick x y | double x y | move x y | drag x y x y ... | wheel x y n | key Name [ctrl|shift] | hold Name secs | type text | wait secs | shot name | quit. --city file starts in a saved city.
/// </summary>
public partial class Hand : Node3D
{
    Game _g; string _dir; int _n, _errors; double _slow; string _lastError = ""; ulong _was;
    SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    async Task Wait(double s) { for (double t = 0; t < s; t += GetProcessDeltaTime()) await Frame(); }
    public override void _Process(double delta) { ulong now = Time.GetTicksMsec(); if (_was != 0) _slow = Math.Max(_slow, now - _was); _was = now; }
    static IEnumerable<Node> All(Node n) { foreach (var c in n.GetChildren()) { yield return c; foreach (var d in All(c)) yield return d; } }
    MouseButtonMask _down;
    async Task To(Vector2 px) { var was = Game.TestMouse; Game.TestMouse = GetWindow().GetFinalTransform().AffineInverse() * px; Input.ParseInputEvent(new InputEventMouseMotion { Position = px, GlobalPosition = px, ButtonMask = _down }); await Frame(); await Frame(); }
    async Task Press(Vector2 px, MouseButton b, bool on, bool twice = false) { var m = b == MouseButton.Right ? MouseButtonMask.Right : MouseButtonMask.Left; _down = on ? _down | m : _down & ~m; Input.ParseInputEvent(new InputEventMouseButton { Position = px, GlobalPosition = px, ButtonIndex = b, Pressed = on, DoubleClick = twice && on, ButtonMask = _down }); await Frame(); await Frame(); }
    async Task Click(Vector2 px, MouseButton b, bool twice = false) { await To(px); await Press(px, b, true, twice); await Press(px, b, false); }
    void Stroke(Key k, bool on, string with) => Input.ParseInputEvent(new InputEventKey { Keycode = k, PhysicalKeycode = k, Pressed = on, CtrlPressed = with == "ctrl", ShiftPressed = with == "shift" });

    async Task Do(string line)
    {
        var w = line.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries); if (w.Length == 0 || w[0].StartsWith('#')) return; float N(int i) => float.Parse(w[i], System.Globalization.CultureInfo.InvariantCulture); Vector2 V(int i) => new(N(i), N(i + 1));
        switch (w[0])
        {
            case "click": await Click(V(1), MouseButton.Left); break; case "rclick": await Click(V(1), MouseButton.Right); break; case "double": await Click(V(1), MouseButton.Left); await Click(V(1), MouseButton.Left, true); break; case "move": await To(V(1)); break;
            case "drag": await To(V(1)); await Press(V(1), MouseButton.Left, true); for (int i = 3; i + 1 < w.Length; i += 2) { var a = V(i - 2); var b = V(i); for (int k = 1; k <= 12; k++) await To(a.Lerp(b, k / 12f)); } await Press(V(w.Length - 2), MouseButton.Left, false); break;
            case "wheel": await To(V(1)); for (int i = 0; i < Math.Abs((int)N(3)); i++) { await Press(V(1), N(3) > 0 ? MouseButton.WheelUp : MouseButton.WheelDown, true); await Press(V(1), N(3) > 0 ? MouseButton.WheelUp : MouseButton.WheelDown, false); } _down = 0; break;
            case "key": { var k = Enum.Parse<Key>(w[1], true); string with = w.Length > 2 ? w[2] : ""; Stroke(k, true, with); await Frame(); Stroke(k, false, with); await Frame(); break; }
            case "hold": { var k = Enum.Parse<Key>(w[1], true); Stroke(k, true, ""); await Wait(N(2)); Stroke(k, false, ""); await Frame(); break; }
            case "type": foreach (char c in line.Trim()[5..]) { Input.ParseInputEvent(new InputEventKey { Unicode = c, Keycode = (Key)char.ToUpper(c), Pressed = true }); await Frame(); Input.ParseInputEvent(new InputEventKey { Unicode = c, Keycode = (Key)char.ToUpper(c), Pressed = false }); await Frame(); } break;
            case "wait": await Wait(N(1)); break; case "shot": await Wait(0.2); Shot(line.Trim()[5..]); break; case "quit": GetTree().Quit(); break; default: GD.Print($"unknown step: {line}"); break;
        }
    }
    void Shot(string name) => GetViewport().GetTexture().GetImage().SaveJpg(Path.Combine(_dir, name + ".jpg"), 0.88f);

    public override async void _Ready()
    {
        AppDomain.CurrentDomain.FirstChanceException += (_, e) => { _errors++; _lastError = $"{e.Exception.GetType().Name}: {e.Exception.Message} {e.Exception.StackTrace?.Split('\n').FirstOrDefault()?.Trim()}"; };
        _dir = ShotRig.Arg("dir"); Directory.CreateDirectory(_dir); string file = ShotRig.Arg("city", ""); DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1600, 900)); Game.TestCity = null; _g = new Game(); AddChild(_g); while (_g.City == null || _g.Busy) await Frame(); await Wait(1);
        if (file != "") { _g.Open(() => SaveGame.Open(file), true); while (_g.Busy) await Frame(); await Wait(2); }
        string todo = Path.Combine(_dir, "do.txt"); await Seen(); while (true)
        {
            if (!File.Exists(todo)) { await Frame(); continue; } string[] steps; try { steps = File.ReadAllLines(todo); File.Delete(todo); } catch (IOException) { await Frame(); continue; }
            foreach (string s in steps) try { await Do(s); } catch (Exception e) { GD.Print($"step failed: {s}: {e.Message}"); } while (_g.Busy) await Frame(); await Wait(0.25); await Seen();
        }
    }
    async Task Seen()
    {
        await Frame(); _n++; Shot($"seen {_n}"); var c = _g.City; string says = string.Join(" | ", All(_g.Hud).OfType<Button>().Where(b => b.HasMeta("t")).Select(b => b.GetMeta("t").AsString()));
        File.WriteAllText(Path.Combine(_dir, "seen.tmp"), $"{_n}: {(_g.Playing ? $"{c.Name}, {c.Date:MMM yyyy}, {c.Population:N0} people, {c.Jobs:N0} jobs, ${c.Money:N0}, speed {(c.Paused ? 0 : c.Speed)}" : "title")}; {Engine.GetFramesPerSecond():0} frames a second, longest {_slow:0} ms; {_errors} errors {_lastError}\nmessages: {says}"); File.Move(Path.Combine(_dir, "seen.tmp"), Path.Combine(_dir, $"seen {_n}.txt"), true); _slow = 0;
    }
}