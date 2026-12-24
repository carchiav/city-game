using System;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Do the hourly queues move as many cars as the routes put on the roads? For a saved city (--city file), hour by hour: vehicles the routes want on all roads, and what the queues let in.</summary>
public partial class Flows : Node3D
{
    public override void _Ready()
    {
        var c = SaveGame.Load(ShotRig.Arg("city")); c.Paused = false; for (int i = 0; i < 6; i++) c.TrafficNow(); 
        GD.Print($"{c.Name}: {c.Population:N0} people"); for (int day = 0; day < 2; day++) for (int h = 0; h < 30; h += 1)
        {
            c.StepDay(); float hour = c.Hour; double want = 0, got = 0, len = 0; int full = 0, n = 0, over = 0; float q = 0; foreach (var e in c.Net.Edges.Values) if (!e.T.IsPath) for (int w = 0; w < (e.T.OneWay ? 1 : 2); w++) { float f = Junctions.Flow(e, w, hour); want += f * e.Length; got += e.Inflow[w] * e.Length; len += e.Length; n++; if (e.Fill[w] > 1) full++; if (e.Inflow[w] > f * 1.5f + 10) over++; q += e.Queue[w] * Junctions.Real; }
            if (day == 1 && h % 2 == 0) GD.Print($"  hour {hour,4:0.0}: routes {want / len,5:0} an hour on the average road, queues move {got / len,5:0} ({got / Math.Max(1, want):0.00} times); {full} of {n} over full, {over} with half as many again as the routes, {q:0} cars waiting");
        }
        GetTree().Quit();
    }
}
