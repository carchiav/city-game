using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>How full the lines of a saved city are over some weeks (--city file --days 30 --kind Bus): nobody should be left behind at a stop, and no line should run empty.</summary>
public partial class Buses : Node3D
{
    public override void _Ready()
    {
        var c = SaveGame.Load(ShotRig.Arg("city")); c.CivicSize = BuildingFactory.CivicSize; string kind = ShotRig.Arg("kind", "Bus"); int days = int.Parse(ShotRig.Arg("days", "30")); c.UpdateLines(); void Say(string when)
        {
            var l = c.Lines.Where(x => kind == "all" || x.Kind.ToString() == kind).ToList(); int depots = c.Buildings.Values.Count(b => b.Look == Look.BusDepot); GD.Print($"{when}: {l.Count} lines, {l.Sum(x => x.Vehicles)} vehicles, {depots} bus depots, {l.Sum(x => x.Riders):0} riders a day, by transit {c.Traffic.BusShare + c.Traffic.RailShare:P1}; over 100% full: {l.Count(x => c.CrowdOn(x).full > 1)}, over 85%: {l.Count(x => c.CrowdOn(x).full > 0.85f)}, under 10%: {l.Count(x => c.CrowdOn(x).full < 0.1f)}");
            foreach (var x in l.OrderByDescending(x => c.CrowdOn(x).full)) { var (full, at) = c.CrowdOn(x); GD.Print($"   {full * 100,4:0}% {x.Name,-30} {x.Vehicles,2} vehicles ({(x.Mine?.Vehicles > 0 ? "set" : "auto")}), every {x.Headway / 60:0.0} min, round {x.Trip / 60:0} min, {x.Stops.Count} stops, {x.Riders:0} riders, fullest at {at?.Name}"); }
        }
        for (int i = 0; i < 6; i++) c.TrafficNow(); Say("now"); if (ShotRig.Arg("watch") is { Length: > 0 } at) { Watch(c, at); return; } if (ShotRig.Arg("depots") == "1") foreach (var b in c.Buildings.Values.Where(b => b.Look == Look.BusDepot).Skip(1).ToList()) b.State = BuildState.Abandoned; if (ShotRig.Arg("crowd") is { Length: > 0 } more) foreach (var b in c.Buildings.Values) if (b.IsHome) b.Capacity = (int)(b.Capacity * float.Parse(more)); var sw = System.Diagnostics.Stopwatch.StartNew(); int d = 0; for (; d < days && sw.Elapsed.TotalSeconds < 50; d++) { c.StepDay(); if (d % 2 == 0) c.TrafficNow(); } Say($"after {d} days"); GetTree().Quit();
    }
    /// <summary>On the street for a while (--watch x,z --secs 45 --even 0|1): how close vehicles of one line follow each other, and how long any of them stands.</summary>
    async void Watch(City c, string at)
    {
        Life.EvenOut = ShotRig.Arg("even", "1") == "1"; var p = at.Split(',').Select(float.Parse).ToArray(); Game.TestCity = () => c; var g = new Game(); AddChild(g); while (g.Life == null || g.Busy) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); while (c.Current is { } m) c.Answer(m, 0); g.HoldHour = 17.4f; c.Paused = false; c.Speed = 3; g.Rig.Focus = new Vector3(p[0], 14, p[1]); g.Rig.Dist = 900; g.Rig.Pitch = 1.2f; g.Rig.Jump();
        double pairs = 0, all = 0, worst = 0; string who = ""; var ids = new HashSet<(TransitLine, int)>(); for (double t = 0; t < float.Parse(ShotRig.Arg("secs", "45")); t += GetProcessDeltaTime()) { await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); while (c.Current is { } m) c.Answer(m, 0); if (t < 8) continue; var l = g.Life.Cars.Where(v => v.Line != null).ToList(); all += l.Count; foreach (var v in l) { ids.Add((v.Line, v.Unit)); if (l.Any(o => o != v && o.Line == v.Line && o.Way == v.Way && o.Pos.DistanceTo(v.Pos) < 60)) pairs++; if (v.Wait > worst) { worst = v.Wait; who = $"{v.Line.Kind} {v.Line.Name}: {g.Life.WhyStands(v)}"; } } }
        GD.Print($"{ids.Count} buses and streetcars seen; {(all > 0 ? pairs / all : 0):P1} of the time one is within 60 m of the next of its line; longest stand {worst:0} s, {who}"); GetTree().Quit();
    }
}