using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>
/// What the shaders know about each road (SlotTexture) with the numbers of a huge city: a small town whose roads begin at slot --slots. Reads the squares back from the graphics chip and compares them, builds a road
/// that needs one more square, says how much is sent in ten quiet seconds, and takes pictures of paint, arrows, driveways, traffic and a selected road. With a window; --slots 90000 --out folder
/// </summary>
public partial class SlotTest : Node3D
{
    Game _g; City _c; string _dir; int _bad; const float X = 4096, Z = 4096; SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    /// <summary>For any test: --slots n lets the roads begin at a high number.</summary>
    public static void High() => RoadNetwork.FirstSlot = int.Parse(ShotRig.Arg("slots", "0"));
    public override async void _Ready() { try { await All(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "SLOTS GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }
    async Task Secs(double s) { ulong until = Time.GetTicksMsec() + (ulong)(s * 1000); while (Time.GetTicksMsec() < until) await Frame(); }
    async Task Shot(string name, float x, float z, float dist, float pitch, float yaw)
    {
        _g.Rig.Focus = new Vector3(X + x, _c.Hf.Sample(X + x, Z + z), Z + z); _g.Rig.Dist = dist; _g.Rig.Yaw = yaw; _g.Rig.Pitch = pitch; _g.Rig.Jump(); await Secs(1.6); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(_dir, name + ".png"));
    }
    void Compare(string when)
    {
        foreach (var (name, t) in new[] { ("traffic", _g.Roads.Data), ("driveways", _g.Roads.Kerbs), ("arrows", _g.Roads.Arrows) }) { int same = 0, size = t.Bits.Length / t.Squares, used = t.Bits.Count(b => b != 0); for (int i = 0; i < t.Squares; i++) { using var img = t.Seen(i); if (img.GetData().AsSpan().SequenceEqual(t.Bits.AsSpan(i * size, size))) same++; } Check($"{when}: {name} on the chip as in the city", same == t.Squares && used > 0, $"{same} of {t.Squares} squares, {t.Bits.Length / 1024} KB, {used} bytes in use"); }
    }
    async Task All()
    {
        High(); _dir = ProjectSettings.GlobalizePath(ShotRig.Arg("out", "user://slots")); System.IO.Directory.CreateDirectory(_dir); DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1600, 900)); Game.TestCity = Street.Make; _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame();
        _c = _g.City; while (_c.Current is { } m) _c.Answer(m, 0); _g.Hud.CloseWindow(); _g.Hud.Visible = false; _g.HoldHour = 10; await Secs(2.5); int lo = _c.Net.Edges.Values.Min(e => e.Slot), hi = _c.Net.Edges.Values.Max(e => e.Slot); var r = _g.Roads;
        GD.Print($"{_c.Net.Edges.Count} roads, slots {lo} to {hi}, {r.Data.Squares} squares; on the chip {(r.Data.Bits.Length + r.Kerbs.Bits.Length + r.Arrows.Bits.Length) / 1024} KB"); Check("a square for every 16,384 slots", r.Data.Squares == hi / SlotTexture.Each + 1); Compare("at first");
        long d0 = r.Data.Sent, k0 = r.Kerbs.Sent, a0 = r.Arrows.Sent; await Secs(10); GD.Print($"sent in ten seconds: traffic {(r.Data.Sent - d0) / 1024} KB, driveways {(r.Kerbs.Sent - k0) / 1024} KB, arrows {(r.Arrows.Sent - a0) / 1024} KB");
        { var w = System.Diagnostics.Stopwatch.StartNew(); double[] ms = new double[3]; for (int i = 0; i < 200; i++) { w.Restart(); foreach (var e in _c.Net.Edges.Values) r.SetData(e.Slot, City.Looks(e, _c.Busy(e)), MathF.Min(1, e.TotalCars / 9000f), 0); ms[0] += w.Elapsed.TotalMilliseconds; w.Restart(); _c.KerbMarks(r.Kerbs.Bits); ms[1] += w.Elapsed.TotalMilliseconds; w.Restart(); _c.LaneMarks(r.Arrows.Bits); ms[2] += w.Elapsed.TotalMilliseconds; } GD.Print($"worked out once: traffic {ms[0] / 200:0.000}, driveways {ms[1] / 200:0.000}, arrows {ms[2] / 200:0.000} ms for {_c.Net.Edges.Count} roads"); w.Restart(); for (int i = 0; i < 200; i++) { r.Data.Push(); r.Kerbs.Push(); r.Arrows.Push(); } GD.Print($"looking for changes: {w.Elapsed.TotalMilliseconds / 200:0.000} ms"); }
        await Shot("1 street", -508, 0, 75, 1.0f, 0); await Shot("2 avenue", 0, 0, 70, 1.05f, 0); await Shot("3 shops", 444, 56, 60, 0.9f, 0.5f);
        var road = _c.Net.Edges.Values.Where(e => e.T.Kind == RoadKind.Avenue).OrderBy(e => e.C.At(e.Length / 2).DistanceTo(new Vector2(X, Z))).First(); _g.Select(null, road); await Shot("4 selected", 0, 0, 160, 0.9f, 0); int at = road.Slot * 4 + 2; Check("the selected road glows", r.Data.Bits[at] > 200, $"slot {road.Slot}"); Compare("selected"); _g.Select(null, null);
        _g.SetView(DataView.Traffic); await Shot("5 traffic", 0, 0, 900, 1.1f, 0); _g.SetView(DataView.None);
        // Build until the last square is full: the next road needs a new one while the game runs.
        int before = r.Data.Squares; RoadNetwork net = _c.Net; if (hi % SlotTexture.Each > SlotTexture.Each - 200) { for (int i = 0; i < 40 && net.Slots <= before * SlotTexture.Each; i++) SimTest.Road(_c, RoadKind.Avenue, new Vector2(X - 700 + i * 60, Z + 700), new Vector2(X - 700 + i * 60, Z + 900)); await Secs(2.5); Check("one more square while playing", r.Data.Squares == before + 1, $"{net.Slots} slots"); Compare("grown"); await Shot("6 grown", -400, 800, 260, 1.0f, 0); await Shot("7 as before", 0, 0, 70, 1.05f, 0); }
    }
}