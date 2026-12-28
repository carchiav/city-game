using System;
using Godot;

namespace CityGame;

/// <summary>What a road carries at this moment, in words a player can compare: how many vehicles come, how many can flow, how busy the map paints it, and how much longer the drive takes than on an empty road.</summary>
public readonly record struct RoadLoad(float Comes, float Flows, float Look, float Times, float Waits, float Exit);

public sealed partial class City
{
    /// <summary>Both directions of a road now. Look and Times are those of the worse direction, on the scale of the traffic map: yellow from 0.56, red from 0.85, dark red from 1.11.</summary>
    public RoadLoad LoadOf(RoadEdge e)
    {
        float comes = 0, flows = 0, look = 0, times = 1, waits = 0, exit = 0; for (int w = 0; w < (e.T.OneWay ? 1 : 2); w++)
        {
            int lanes = e.CarLanes(w); if (lanes <= 0) continue; var x = e.Now; float each = (e.Cars[w] + e.Trucks[w] + 0.01f) / (e.Cars[w] + 2 * e.Trucks[w] + 0.01f); /* the equations count a truck as two */ comes += Reaches(e, w) * Junctions.Real * each;
            float free = Junctions.Sat * lanes * (e.T.Fast ? 1 : 0.9f), let = x.Can[w] > 0 ? Math.Min(free, x.Can[w]) : free; flows += let * Junctions.Real * each; waits += e.Queue[w] * Junctions.Real * each; if (e.T.TakesMergeLane) exit += x.Side[w] * Junctions.Real * each;
            float busy = Looks(e, Busy(e, w)), stands = Math.Max(x.Side[w], (e.Queue[w] - x.Side[w]) / lanes) * Junctions.Real * Junctions.Room; if (stands >= 26) busy = Math.Max(busy + 0.3f, 0.95f); look = Math.Max(look, busy); /* a queue counts as on the map */
            // An empty road still has its stop or its light at the end. A slow freeway spreads its waiting cars over the whole piece, everywhere else they stand at the end of it.
            var end = w == 0 ? e.B : e.A; float run = e.Length / (e.T.SpeedKmh / 3.6f * 0.75f), empty = run + (end.Legs.Length > 2 && end.Control != NodeControl.None ? 9 : 0), creep = Creep(e, w), wait = creep < 1 ? 0 : 3600 * Math.Max(0, e.Queue[w] - x.Side[w]) / Math.Max(60, let); times = Math.Max(times, (empty - run + (creep < 1 ? run / creep : run * WaveDrag(e, w)) + wait) / Math.Max(1, empty));
        }
        return new(comes, flows, look, times, waits, exit);
    }
}