using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>
/// Cars on the lots of offices, shops and factories over the day, with the camera on them all the time: they fill in the morning and empty in the evening, as the equations say, and only by cars that really drive in or out.
/// --city file --from 6.3 --to 10 (morning) or --from 16.2 --to 20.3 (evening), --speed 4, --kind office|shop|any
/// </summary>
public partial class LotDay : Node3D
{
    int _bad; Game _g; City _c; SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    public override async void _Ready() { if (ShotRig.Arg("was") == "7.2") { RushLane.OldOut = Life.OldYield = true; } /* --was 7.2: cars at driveways and behind junctions as they were then */  try { await Run(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "LOTS GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }
    async Task Run()
    {
        float from = float.Parse(ShotRig.Arg("from", "6.3")), to = float.Parse(ShotRig.Arg("to", "10")); string file = ShotRig.Arg("city"), kind = ShotRig.Arg("kind", "office"); Game.TestCity = () => { var c = SaveGame.Load(file); c.SetHour(from); return c; };
        bool Fits(Building b) => b.State == BuildState.Active && !b.IsHome && b.Civic == null && b.Edge != null && (kind == "office" ? b.Zone is Zone.OffLow or Zone.OffMed : kind == "shop" ? b.Zone is Zone.ComLow or Zone.ComMed or Zone.ComHigh : true);
        if (int.Parse(ShotRig.Arg("preset", "3")) is var set) Gfx.Preset = (GfxPreset)set; _g = new Game(); AddChild(_g); Gfx.Preset = (GfxPreset)set; while (_g.Life == null || _g.Busy) await Frame(); _c = _g.City; _g.Hud.Visible = false; _c.Speed = 1; for (int i = 0; i < 4000 && !_c.Counted; i++) { _c.Paused = false; await Frame(); }
        var own = _c.Buildings.Values.Where(Fits).Where(b => City.OwnBays(b) > 3).ToList(); var mid = own.OrderByDescending(b => own.Where(o => o.Center.DistanceTo(b.Center) < 90).Sum(City.OwnBays)).First(); _g.Rig.Focus = new Vector3(mid.Center.X, 0, mid.Center.Y); _g.Rig.Dist = 150; _g.Rig.Jump(); _c.SetHour(from);
        var cam = GetViewport().GetCamera3D(); List<Bay> In() => _g.Life.Standing.Where(b => b.LotId != 0 && b.Since < 1e8 && _c.Buildings.TryGetValue(b.LotId, out var x) && Fits(x) && b.P.DistanceTo(cam.GlobalPosition) < 260 && cam.IsPositionInFrustum(b.P)).ToList();
        async Task Pass(double secs) { double t = 0; while (t < secs) { await Frame(); while (_c.Current is { } m) _c.Answer(m, 0); _c.Paused = false; t += Math.Min(0.1, GetProcessDeltaTime()); } }
        await Pass(5); _c.SetHour(from); _c.Speed = int.Parse(ShotRig.Arg("speed", "4")); GD.Print($"-- {mid.Edge.Name}, {Junctions.Daily(mid.Edge.TotalCars):N0} vehicles a day"); var was = new Dictionary<long, bool>(); int came = 0, left = 0, n = 0; float next = from, apart = 0, first = -1, last = 0, due0 = 0, due1 = 0, biggest = 0, prev = -1; double all = 0; long frames = (long)Engine.GetProcessFrames();
        while (_c.Hour < to && _c.Hour >= from - 0.1f && all < 330)
        {
            await Frame(); while (_c.Current is { } m) _c.Answer(m, 0); _c.Paused = false; all += Math.Min(0.1, GetProcessDeltaTime()); if (_c.Hour < next) continue; next += 0.25f; var l = In(); if (l.Count == 0) continue;
            foreach (var b in l) { if (was.TryGetValue(b.Id, out bool w) && w != b.Taken) { if (b.Taken) came++; else left++; } was[b.Id] = b.Taken; }
            float due = l.Average(b => 0.10f + 0.75f * _c.Daytime * _c.Buildings[b.LotId].Occupancy), have = l.Count(b => b.Taken) / (float)l.Count; if (first < 0) { first = have; due0 = due; } last = have; due1 = due; if (prev >= 0) biggest = Math.Max(biggest, MathF.Abs(have - prev)); prev = have; apart += MathF.Abs(have - due); n++;
            GD.Print($"    {_c.Hour,5:0.00}: {l.Count(b => b.Taken),3} of {l.Count} places taken, {have * 100:0}%; the equations say {due * 100:0}%   ({came} came, {left} left)");
        }
        GD.Print("    why: " + string.Join(", ", Life.LotWhy.Select(q => $"{q.Key} {q.Value}")) + $"; {_g.Life.Cars.Count} cars; {((long)Engine.GetProcessFrames() - frames) / Math.Max(1, all):0} pictures a second"); bool morning = from < 12; Check(morning ? "lots fill in the morning" : "lots empty in the evening", (morning ? last > first + 0.05f : last < first - 0.05f) && MathF.Abs(last - due1) < 0.1f, $"{first * 100:0}% to {last * 100:0}%, the equations {due0 * 100:0}% to {due1 * 100:0}%"); Check("about as full as the equations say", n > 0 && apart / n < 0.15f, $"{apart / Math.Max(1, n) * 100:0} points apart on average"); Check("little by little", biggest < 0.3f, $"at most {biggest * 100:0} points in a quarter of an hour");
    }
}