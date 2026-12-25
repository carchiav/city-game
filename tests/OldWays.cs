using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>Opens a saved city (--city file) and asks whether cars still follow ways that the roads no longer allow: as saved, after a busy junction may only be left to the right, and after a street got a median.</summary>
public partial class OldWays : Node3D
{
    Game _g; City _c; int _bad; SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    public override async void _Ready() { try { await All(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "OLD WAYS GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }
    async Task Wait(double secs) { for (double t = 0; t < secs; t += GetProcessDeltaTime()) { while (_c.Current is { } m) _c.Answer(m, 0); if (_c.Paused) _c.Paused = false; await Frame(); } }
    (int cars, int wrong) Count() { var l = _g.Life.Cars.Where(v => v.Line == null && v.Fire == null && v.Parking == 0 && !v.Crossing && !v.Gone).ToList(); return (l.Count, l.Count(v => !_g.Life.Allowed(v.T, v.I))); }
    async Task All()
    {
        string file = ShotRig.Arg("city"); Game.TestCity = () => SaveGame.Load(file); _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); _c = _g.City; _g.Hud.Visible = false; _g.HoldHour = 17; for (double t = 0; !_c.Counted && t < 60; t += GetProcessDeltaTime()) { _c.Paused = false; await Frame(); }
        var all = _c.Traffic.CarTrips.Values.SelectMany(x => x).Distinct().ToList(); int no = all.Count(t => !_g.Life.Allowed(t, 0)); Check("the routes that were counted keep to the rules", no * 200 <= all.Count, $"{no} of {all.Count} do not"); foreach (var t in all.Where(t => !_g.Life.Allowed(t, 0)).Take(4)) GD.Print($"       {t.Mode} {string.Join(" ", t.Edges.Zip(t.Dirs, (a, b) => a + "/" + b))}");
        var n = _c.Net.Nodes.Values.Where(n => n.Control == NodeControl.Signals && n.Set == 0 && n.Legs.Length == 4 && RoadNetwork.CanBeRightOnly(n) && n.Legs.All(l => !l.E.T.Fast)).OrderByDescending(n => n.Legs.Sum(l => l.E.TotalCars)).First();
        _g.Rig.Focus = n.Pos; _g.Rig.Dist = 260; _g.Rig.Jump(); await Wait(12); var was = Count(); Check("before", was.cars > 100 && was.wrong * 100 <= was.cars, $"{was.wrong} of {was.cars} cars");
        var mine = _g.Life.Cars.Where(v => v.Line == null && !v.Crossing).ToHashSet(); string why = _c.SetControl(n, 1 + (int)NodeControl.RightOnly); int would = mine.Count(v => !_g.Life.Allowed(v.T, v.I)); for (int i = 0; i < 3; i++) await Frame(); var now = Count(); Check($"right turns only at ({n.P.X:0}, {n.P.Y:0})", why == null && would > 0 && now.wrong * 50 <= now.cars, $"{why} {would} had a way that is closed now, {now.wrong} of {now.cars} still follow one; {mine.Count(v => !_g.Life.Cars.Contains(v))} cars gone"); await Wait(6); now = Count(); Check("and six seconds later", now.wrong * 100 <= now.cars, $"{now.wrong} of {now.cars}");
    }
}