using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Lets a saved city run without anybody looking and tells which junction first has a queue that is no number: --city file, --minutes of the city's clock, --count 1 with new traffic counts.</summary>
public partial class QueueSound : Node3D
{
    public override void _Ready()
    {
        var c = SaveGame.Load(ShotRig.Arg("city")); int bad = 0; void Look(string when) { int now = c.Net.Edges.Values.Count(e => !float.IsFinite(e.Now.Queue[0] + e.Now.Queue[1] + e.Now.Inflow[0] + e.Now.Inflow[1] + e.Plan.Queue[0] + e.Plan.Queue[1])); int less = c.Net.Edges.Values.Count(e => e.Why.Any(x => x < 0)); if (less > 0) { bad++; GD.Print($"BAD  {when}: {less} roads with less than nobody on them"); } GD.Print($"{(now + City.Mended_ == 0 ? "ok  " : "BAD ")} {when}: {now} roads without a number, {City.Mended_} mended"); bad += now; }
        { var x = c.Net.Nodes.GetValueOrDefault(6719); GD.Print($"{(City.BadRounds == 0 ? "ok  " : "BAD ")} rounds as saved: {City.BadRounds} of {c.Net.Nodes.Values.Count(n => n.Control == NodeControl.Signals)} lights without a proper one; node 6719: {x?.Cycle} {x?.Green} {x?.Left0} {x?.Left1} {x?.Offset}"); }
        int live = int.Parse(ShotRig.Arg("live", "0")); if (live > 0) { c.Speed = int.Parse(ShotRig.Arg("speed", "1")); for (int k = 0; k < live; k++) { c.SetHour(15); c.Paused = false; c.TrafficNow(); c.WarmUp(); Look($"round {k + 1}, filled, {City.BadRounds} lights"); for (int i = 0; i < 420; i++) { if (MathF.Abs(c.Hour - 15) > 0.8f) c.SetHour(15); while (c.Current is { } m) c.Answer(m, 0); c.Paused = false; c.Tick(1 / 60f); } Look($"round {k + 1}, live, {City.BadRounds} lights"); } GD.Print(bad + City.Mended_ + City.BadRounds == 0 ? "QUEUES GOOD" : $"{bad + City.Mended_ + City.BadRounds} PROBLEMS"); GetTree().Quit(); return; }
        Look("as saved"); c.WarmUp(); Look("filled"); foreach (float h in new[] { 3f, 8f, 13f, 17f, 22f }) { c.SetHour(h); c.WarmUp(); Look($"at {h:0}"); } c.PlanDay(); Look("a day that drivers plan by"); c.TrafficNow(); Look("counted anew"); foreach (float h in new[] { 8f, 15f, 17f }) { c.SetHour(h); c.WarmUp(); Look($"counted, at {h:0}"); } c.PlanDay(); Look("and planned again");
        GD.Print(bad + City.Mended_ == 0 ? "QUEUES GOOD" : $"{bad + City.Mended_} PROBLEMS"); GetTree().Quit();
    }
}
