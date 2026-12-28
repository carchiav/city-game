using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>The parking map (Core/ParkMap.cs, ParkView.cs): free places at every hour, against the parking of the equations. --city file; with a window and --out folder also pictures: close, from above and on the web map.</summary>
public partial class ParkMapTest : Node3D
{
    int _bad; Game _g; City _c; SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    public override async void _Ready() { try { await Run(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "PARKING MAP GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }
    async Task Wait(int n) { for (int i = 0; i < n; i++) { while (_c.Current is { } m) _c.Answer(m, 0); await Frame(); } }
    async Task Run()
    {
        string file = ShotRig.Arg("city"), dir = ShotRig.Arg("out", ""); Game.TestCity = () => { var c = SaveGame.Load(file); int n = 0; foreach (var e in c.Net.Edges.Values.Where(e => City.WhyNoRushLane(e) == null && e.T.Parking > 0 && e.T.Wider != null).OrderByDescending(e => e.TotalCars).Take(12).Select(e => e.C.At(e.Length / 2)).ToList()) if (c.Net.Nearest(e, 1.5f, out _) is { } r && c.SetExtra(r, RoadOpt.RushLane, true, out _)) n++; for (int i = 0; i < 2; i++) c.TrafficNow(); return c; };
        _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); _c = _g.City; _c.Paused = true; for (int i = 0; i < 3000 && !_c.Counted; i++) await Frame();
        var es = _c.Net.Edges.Values.ToList(); foreach (float h in new[] { 3f, 8.5f, 12.5f, 17, 21 })
        {
            _c.SetHour(h); float n = 0, free = 0, lots = 0, lotFree = 0; int none = 0, wrong = 0; foreach (var e in es) { var (a, b) = _c.KerbNow(e); n += a; free += b; if (b > a + 0.01f || a > City.KerbBays(e) + 0.01f || a > 0 && MathF.Abs(a - b - _c.KerbUse(e) * City.KerbBays(e)) > 0.6f) wrong++; if (_c.ParkLook(e) is > 1 and < City.NoParks) none++; } foreach (var b in _c.Buildings.Values) { var (a, f) = _c.LotNow(b); lots += a; lotFree += f; }
            GD.Print($"    {h,4:0.0}: {free:N0} of {n:N0} free in the streets, {lotFree:N0} of {lots:N0} in lots and garages, {none} roads where drivers find none"); Check("free places add up", wrong == 0 && free >= 0 && free <= n, $"{wrong} wrong"); if (RushLane.Rush(h)) Check("no places in a rush-hour lane now", es.Where(e => e.Flex).All(e => _c.KerbNow(e).places == 0), $"{es.Count(e => e.Flex)} roads");
        }
        Check("roads nobody can park on are gray", es.Where(e => e.T.Fast).All(e => _c.ParkLook(e) >= City.NoParks)); _g.SetView(DataView.Parking); await Wait(150); Check("the map stays on", _g.View == DataView.Parking); if (dir == "") return;
        System.IO.Directory.CreateDirectory(dir); var busy = es.Where(e => _c.KerbNow(e).places > 5).OrderByDescending(e => Math.Max(e.ParkDay, e.ParkNight) * 3 + (e.Flex ? 1 : 0)).First(); var lot = _c.Buildings.Values.FirstOrDefault(b => b.Civic?.Bays > 0); var spot = lot != null ? new Vector3(lot.Center.X, 0, lot.Center.Y) : busy.Pos(busy.Length / 2);
        foreach (var (name, h, dist, pitch) in new[] { ("1 close, noon", 12.5f, 420f, 0.95f), ("2 close, night", 3f, 420f, 0.95f), ("3 from above", 12.5f, 2600f, 1.15f) }) { _c.SetHour(h); _g.HoldHour = 12; _g.Rig.Focus = spot; _g.Rig.Dist = dist; _g.Rig.Pitch = pitch; _g.Rig.Jump(); _g.SetView(DataView.None); _g.SetView(DataView.Parking); await Wait(200); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(dir, $"parking {name}.png")); }
        _g.Map.On = true; await Wait(150); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(dir, "parking 4 web map.png")); Check("the web map shows it too", _g.Map.On && _g.View == DataView.Parking);
    }
}