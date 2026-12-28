using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Threading.Tasks; using Godot;
namespace CityGame;

/// <summary>
/// The whole game, played from outside: whoever plays looks at a picture, writes down what to do, and gets the next picture. Nothing but mouse and keys reaches the game.
/// --dir folder: write steps to "do.txt" there (first under another name, then rename). They are done one after the other, then "seen n.jpg" and "seen n.txt" appear; pixels count in the picture.
/// Steps: click x y | rclick x y | double x y | move x y | drag x y x y ... | wheel x y n | key Name [ctrl|shift] | hold Name secs | type text | wait secs | shot name | quit. --city file starts in a saved city.
/// Steps in metres, through the same tools the mouse holds, so prices, rules and refusals are the same: look x z dist [pitch yaw] | road Kind x z x z ... [curve|free|grid|ring] | with Kind [mode] (road tool in hand, then tap x z) | zone Zone x z x z | place Look x z | line Bus x z x z ... | layout Name x z [quarter turns] | raze x z ... | tap x z (a click with whatever is in hand) | days n | map (writes the roads and buildings to map.txt).
/// </summary>
public partial class Hand : Node3D
{
    Game _g; string _dir; int _n, _errors; double _slow; string _lastError = ""; ulong _was; (double ms, string what) _tap;
    SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    async Task Wait(double s) { for (double t = 0; t < s; t += GetProcessDeltaTime()) await Frame(); }
    public override void _Process(double delta) { LetIn(); ulong now = Time.GetTicksMsec(); if (_was != 0) _slow = Math.Max(_slow, now - _was); _was = now; }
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
            case "key": { var k = Enum.Parse<Key>(char.IsDigit(w[1][0]) ? "Key" + w[1] : w[1], true); string with = w.Length > 2 ? w[2] : ""; Stroke(k, true, with); await Frame(); Stroke(k, false, with); await Frame(); break; }
            case "hold": { var k = Enum.Parse<Key>(w[1], true); Stroke(k, true, ""); await Wait(N(2)); Stroke(k, false, ""); await Frame(); break; }
            case "type": foreach (char c in line.Trim()[5..]) { Input.ParseInputEvent(new InputEventKey { Unicode = c, Keycode = (Key)char.ToUpper(c), Pressed = true }); await Frame(); Input.ParseInputEvent(new InputEventKey { Unicode = c, Keycode = (Key)char.ToUpper(c), Pressed = false }); await Frame(); } break;
            case "look": { var r = _g.Rig; r.Follow = null; r.GoTo(new Vector3(N(1), Math.Max(0, _g.City.Hf.Sample(N(1), N(2))), N(2)), N(3)); if (w.Length > 4) r.Pitch = N(4); if (w.Length > 5) r.Yaw = N(5); r.Jump(); await Wait(0.8); break; }
            case "with": With(w[1], w.Length > 2 ? w[2] : ""); await Frame(); break; case "tap": for (int i = 1; i + 1 < w.Length; i += 2) { Tap(V(i)); await Frame(); } break;
            case "road": { string how = char.IsLetter(w[^1][0]) ? w[^1] : ""; With(w[1], how); for (int i = 2; i + 1 < w.Length && !char.IsLetter(w[i][0]); i += 2) { Tap(V(i)); await Frame(); await Frame(); } _hint = _g.RoadT.Hint; _g.RoadT.Cancel(); await Frame(); break; }
            case "zone": _g.SetTool(_g.ZoneT); var kind = w[1].Split(':'); _g.ZoneT.Zone = Enum.Parse<Zone>(kind[0], true); _g.ZoneT.Only = kind.Length > 1 ? (byte)(Enum.Parse<Look>(kind[1], true) + 1) : (byte)0; _g.ZoneT.Brush = ZoneBrush.Box; for (int i = 2; i + 3 < w.Length; i += 4) { _g.ZoneT.Hover(V(i), false); _g.ZoneT.Click(V(i), true); _g.ZoneT.Hover(V(i + 2), false); _g.ZoneT.Click(V(i + 2), false); await Frame(); } _g.SetTool(null); break;
            case "place": { var look = Enum.Parse<Look>(w[1], true); _g.SetTool(_g.CivicT); _g.CivicT.Def = CivicDef.Of(look); Tap(V(2)); await Frame(); _g.SetTool(null); break; }
            case "line": _g.SetTool(_g.LineT); _g.LineT.Start(Enum.Parse<TransitKind>(w[1], true)); for (int i = 2; i + 1 < w.Length; i += 2) { Tap(V(i)); await Frame(); } _g.LineT.Cancel(); _g.SetTool(null); break;
            case "layout": { string say = w[1].Replace('_', ' '); var l = LayoutShelf.Ready.Concat(LayoutShelf.Mine).First(q => q.Name.Contains(say, StringComparison.OrdinalIgnoreCase)); _g.SetTool(_g.LayoutT); _g.LayoutT.Take(l); _g.LayoutT.Hover(V(2), false); for (int i = 0; w.Length > 4 && i < (int)N(4); i++) _g.LayoutT.Key(Godot.Key.Tab); await Frame(); Tap(V(2)); await Frame(); _g.SetTool(null); break; }
            case "raze": _g.SetTool(_g.DozeT); for (int i = 1; i + 1 < w.Length; i += 2) { Tap(V(i)); await Frame(); } _g.SetTool(null); break;
            case "days": { if (_g.City.Guest) throw new InvalidOperationException("only the host can let days pass; use wait"); bool still = _g.City.Paused; _g.City.Paused = false; double to = _g.City.Day + N(1); while (_g.City.Day < to && !_g.City.Paused) { ulong t = Time.GetTicksMsec(); while (_g.City.Day < to && Time.GetTicksMsec() - t < 25) _g.City.Tick(0.25f); await Frame(); } _g.City.Paused |= still; break; }
            case "film": _ = Film(w[1], N(2), w.Length > 3 ? N(3) : 24); break;
            case "to": { var from = Game.TestMouse ?? GetViewport().GetVisibleRect().Size / 2; double most = w.Length > 3 ? N(3) : 0.6, t = 0; do { t += GetProcessDeltaTime(); var p = V(1); Game.TestMouse = from.Lerp(_g.Rig.Cam.UnprojectPosition(new Vector3(p.X, Math.Max(0, _g.City.Hf.Sample(p.X, p.Y)), p.Y)), (float)Mathf.SmoothStep(0, 1, Math.Min(1, t / most))); await Frame(); } while (t < most); break; }
            case "paint": _g.SetTool(_g.ZoneT); _g.ZoneT.Zone = Enum.Parse<Zone>(w[1], true); _g.ZoneT.Brush = ZoneBrush.Fill; await Frame(); break;
            case "trees": { /* trees x z x z [size 0-4] [kind]: one stroke of the tree brush */ _g.Hud.OpenGroup("Parks"); _g.SetTool(_g.TreeT); _g.TreeT.Size = w.Length > 5 ? int.Parse(w[5]) : 2; _g.TreeT.Kind = w.Length > 6 ? int.Parse(w[6]) : -1; var a = new Vector2(float.Parse(w[1]), float.Parse(w[2])); var b = new Vector2(float.Parse(w[3]), float.Parse(w[4])); _g.TreeT.Click(a, true); for (int i = 1; i <= 30; i++) _g.TreeT.Hover(a.Lerp(b, i / 30f), false); _g.TreeT.Click(b, false); await Frame(); break; } case "carry": _g.CivicT.Def = CivicDef.Of(Enum.Parse<Look>(w[1], true)); _g.SetTool(_g.CivicT); await Frame(); break; case "drop": _g.SetTool(null); await Frame(); break;
            case "glide": { var r = _g.Rig; r.Follow = null; var from = r.Focus; float d0 = r.Dist, p0 = r.Pitch, y0 = r.Yaw; double most = N(6); for (double t = 0; t < most; t += GetProcessDeltaTime()) { float f = (float)Mathf.SmoothStep(0, 1, t / most); var at = new Vector2(from.X, from.Z).Lerp(V(1), f); r.GoTo(new Vector3(at.X, Math.Max(0, _g.City.Hf.Sample(at.X, at.Y)), at.Y), Mathf.Lerp(d0, N(3), f)); r.Pitch = Mathf.Lerp(p0, N(4), f); r.Yaw = Mathf.Lerp(y0, N(5), f); r.Jump(); await Frame(); } break; }
            case "aim": { for (int i = 1; i + 1 < w.Length; i += 2) { var q = new Vector3(N(i), Math.Max(0, _g.City.Hf.Sample(N(i), N(i + 1))), N(i + 1)); var l = _g.Rig.Cam.GlobalTransform.AffineInverse() * q; float s = -l.Z * MathF.Tan(Mathf.DegToRad(_g.Rig.Cam.Fov) / 2); Say($"{(l.X / s + 1) * 32:0.0} {(1 - l.Y / s) * 32:0.0}"); } break; } // where a player without a window, who looks the same way, has to point (64 by 64)
            case "map": Map(); break;
            case "wait": await Wait(N(1)); break; case "shot": await Wait(0.2); Shot(line.Trim()[5..]); break; case "quit": GetTree().Quit(); break; default: throw new ArgumentException("no such step; help lists them all");
        }
    }
    /// <summary>A click on the ground, as the mouse would make it, with whatever tool is in hand.</summary>
    void Tap(Vector2 p) { var t = _g.Tool; if (t == null) return; float y = Math.Max(0, _g.City.Hf.Sample(p.X, p.Y)); _g.RoadT.Aim = y; _g.DozeT.Aim = y; _g.DozeT.Seen = _g.MoveT.Seen = null; var sw = System.Diagnostics.Stopwatch.StartNew(); t.Hover(p, false); double hover = sw.Elapsed.TotalMilliseconds; t.Click(p, true); t.Click(p, false); if (sw.Elapsed.TotalMilliseconds > _tap.ms) _tap = (sw.Elapsed.TotalMilliseconds, $"{t.GetType().Name} at {p.X:0} {p.Y:0}: hover {hover:0}, click {sw.Elapsed.TotalMilliseconds - hover:0} ms"); }
    void With(string kind, string how) { if (_g.Tool == _g.RoadT) _g.RoadT.Cancel(); _g.RoadT.Kind = Enum.Parse<RoadKind>(kind, true); _g.RoadT.Mode = how switch { "curve" => RoadMode.Curve, "free" => RoadMode.Free, "grid" => RoadMode.Grid, "ring" => RoadMode.Roundabout, "upgrade" => RoadMode.Upgrade, _ => RoadMode.Straight }; if (_g.Tool != _g.RoadT) _g.SetTool(_g.RoadT); }
    void Map()
    {
        var c = _g.City; var l = new List<string>(); foreach (var e in c.Net.Edges.Values.Concat(c.Rail.Edges.Values)) l.Add($"{e.T.Kind} {e.Id}: {e.C.A.X:0},{e.C.A.Y:0} to {e.C.B.X:0},{e.C.B.Y:0} height {e.Y[0]:0.0} to {e.Y[^1]:0.0}{(e.Bridge.Any(b => b) ? " bridge" : "")} {e.Length:0} m, {e.Name}, {e.TotalCars:0} cars{(e.A.Outside || e.B.Outside ? ", leaves the map" : "")}");
        foreach (var b in c.Buildings.Values) if (b.Civic != null) l.Add($"{b.Look}: {b.Center.X:0},{b.Center.Y:0} power {b.Powered} water {b.Watered}"); foreach (var s in c.MyLines) l.Add($"line {s.Name}: {s.Stops.Count} stops {s.Trouble}"); File.WriteAllLines(Path.Combine(_dir, "map.txt"), l);
    }
    /// <summary>Films the window while other steps go on: one picture each time, named by its milliseconds, for a video.</summary>
    async Task Film(string name, double secs, double fps)
    {
        string to = Path.Combine(_dir, "film " + name); Directory.CreateDirectory(to); var sw = System.Diagnostics.Stopwatch.StartNew(); double next = 0; int busy = 0;
        while (sw.Elapsed.TotalSeconds < secs) { await Frame(); double t = sw.Elapsed.TotalSeconds; if (t < next || busy > 6) continue; next = Math.Max(next + 1 / fps, t - 0.5 / fps); var img = GetViewport().GetTexture().GetImage(); string file = Path.Combine(to, $"{(int)(t * 1000):000000}.jpg"); System.Threading.Interlocked.Increment(ref busy); _ = Task.Run(() => { img.SaveJpg(file, 0.9f); img.Dispose(); System.Threading.Interlocked.Decrement(ref busy); }); }
        while (busy > 0) await Frame(); File.WriteAllText(Path.Combine(to, "done.txt"), $"{sw.Elapsed.TotalSeconds:0.00}");
    }
    void Shot(string name) { if (!NoScreen) Photo(name); }
    void Photo(string name) => GetViewport().GetTexture().GetImage().SaveJpg(Path.Combine(_dir, name + ".jpg"), 0.88f);

    public override async void _Ready()
    {
        AppDomain.CurrentDomain.FirstChanceException += (_, e) => { if (System.Threading.Thread.CurrentThread.Name?.StartsWith("players") == true) return; /* a line that ends is no error */ _errors++; _lastError = $"{e.Exception.GetType().Name}: {e.Exception.Message} {e.Exception.StackTrace?.Split('\n').FirstOrDefault()?.Trim()}"; };
        _dir = ShotRig.Arg("dir", ShotRig.Arg("play")); _pictures = !NoScreen && ShotRig.Arg("pictures", "on") != "off"; Settings.Player = ShotRig.Arg("name", "Claude"); if (ShotRig.Arg("rooms") is { Length: > 0 } rooms) Rooms.Use = rooms; Directory.CreateDirectory(_dir); string file = ShotRig.Arg("city", ""); DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1600, 900)); Game.TestCity = null; _g = new Game(); AddChild(_g); while (_g.City == null || _g.Busy) await Frame(); Settings.Player = ShotRig.Arg("name", "Claude"); _g.Hud.Heard = s => { if (_heard.Count < 60 && !_heard.Contains(s)) _heard.Add(s); }; await Wait(1);
        if (file != "") { _g.Open(() => SaveGame.Open(file), true); while (_g.Busy) await Frame(); await Wait(2); }
        string todo = Path.Combine(_dir, "do.txt"); await Seen(); while (true)
        {
            if (!File.Exists(todo)) { await Frame(); continue; } string[] steps; try { steps = File.ReadAllLines(todo); File.Delete(todo); } catch (IOException) { await Frame(); continue; }
            foreach (string s in steps) await Step(s); while (_g.Busy) await Frame(); await Wait(_pictures ? 0.25 : 0.02); await Seen();
        }
    }
    async Task Seen()
    {
        await Frame(); _n++; if (_pictures) Shot($"seen {_n}"); string news = News(); var c = _g.City; string says = string.Join(" | ", All(_g.Hud).OfType<Button>().Where(b => b.HasMeta("t")).Select(b => b.GetMeta("t").AsString()));
        File.WriteAllText(Path.Combine(_dir, "seen.tmp"), $"{_n}: {(_g.Playing ? $"{c.Name}, {c.Date:MMM yyyy}, {c.Population:N0} people, {c.Jobs:N0} jobs, ${c.Money:N0}, speed {(c.Paused ? 0 : c.Speed)}" : "title")}; day {c.Day - Math.Floor(c.Day) + c.Date.Day:0}, power {c.PowerUsed:0} of {c.PowerMade:0}, water {c.WaterUsed:0} of {c.WaterMade:0}, camera {_g.Rig.Focus.X:0} {_g.Rig.Focus.Z:0} {_g.Rig.Dist:0} {_g.Rig.Pitch:0.00} {_g.Rig.Yaw:0.00}; {Engine.GetFramesPerSecond():0} frames a second, longest {_slow:0} ms{(_tap.ms > 60 ? $" ({_tap.what})" : "")}; {_errors} errors {_lastError}\nmessages: {says}{(news == "" ? "" : "\n" + news)}"); File.Move(Path.Combine(_dir, "seen.tmp"), Path.Combine(_dir, $"seen {_n}.txt"), true); _slow = 0; _tap = default;
    }
}