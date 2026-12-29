using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>What of the zoned land stays without a building, and how many homes and jobs stand in each part of the map.</summary>
public partial class RealCity
{
    void Leftover(string when)
    {
        var t = new Dictionary<Zone, int[]>(); foreach (var st in _c.Zones.Strips.Values.SelectMany(q => q)) for (int c = 0; c < st.Cols; c++)
        {
            if (st.At(c, 0) is not { } x || x.Zone is Zone.None or Zone.Civic) continue; if (!t.TryGetValue(x.Zone, out var n)) t[x.Zone] = n = new int[8]; if (x.B != null) { n[0]++; continue; }
            int l = c, r = c; bool Free(int i) => st.At(i, 0) is { B: null } y && y.Zone == x.Zone; while (Free(l - 1)) l--; while (Free(r + 1)) r++; int run = r - l + 1, deep = 0; while (st.At(c, deep) is { B: null } y && y.Zone == x.Zone) deep++; n[deep < 3 ? 1 : run == 1 ? 2 : run == 2 ? 3 : run <= 4 ? 4 : run <= 8 ? 5 : 6]++;
        }
        Say($"{when}: front plots built / empty and shallow / gaps of 1 / 2 / 3-4 / 5-8 / longer: " + string.Join("; ", t.OrderBy(k => k.Key).Select(k => $"{k.Key} {k.Value[0]} / {string.Join(" / ", k.Value.Skip(1).Take(6))}")));
        var b = _c.Buildings.Values; Say($"{when}: homes {b.Sum(x => x.Homes):N0}, room for {b.Where(x => x.IsHome).Sum(x => (long)x.Capacity):N0} people and {b.Where(x => !x.IsHome).Sum(x => (long)x.Capacity):N0} jobs; " + string.Join(", ", b.GroupBy(x => x.Spec.Look).OrderByDescending(g => g.Count()).Take(40).Select(g => $"{g.Key} {g.Count()}")));
    }

    /// <summary>One building on a plot, tried a few times: offices and halls come in many sizes, and the first kind drawn often needs a wider or deeper lot than there is here. It counts as finished at once, because only finished buildings take in the plot or two that are left over beside them.</summary>
    bool Somehow(ZoneCell c, Dev dev, float floors)
    {
        if (dev == Dev.R3 && c.Zone == Zone.ResLow && (FreeRun(c) < 4 || c.St.At(c.Col, 3) is not { B: null, Zone: Zone.ResLow })) dev = Dev.R2; /* no villa fits there, it needs four plots along the street and back from it: an ordinary house instead of a tiny one */
        bool trade = c.Zone is Zone.IndMed or Zone.OffLow or Zone.OffMed or Zone.ComLow or Zone.ComMed; for (int k = 0; k < (trade ? 7 : 1); k++)
        {
            var d = k < 3 ? dev : c.Zone == Zone.IndMed ? k % 2 == 0 ? Dev.ID : Dev.IM : k == 6 && c.Zone is Zone.ComLow or Zone.ComMed ? Dev.CS1 : dev; if (!_c.BuiltAtOnce(c, d, k < 4 ? floors : 0)) continue;
            if (c.B is { State: BuildState.Construction } b) { b.State = BuildState.Active; b.Progress = 1; b.Occupancy = b.IsHome ? 0.93f : 0.86f; _done.Add(b); } return true;
        }
        return false;
    }
    static int FreeRun(ZoneCell c) { int l = c.Col, r = c.Col; while (c.St.At(l - 1, 0) is { B: null } a && a.Zone == c.Zone) l--; while (c.St.At(r + 1, 0) is { B: null } b && b.Zone == c.Zone) r++; return r - l + 1; }
    readonly List<Building> _done = new();
    /// <summary>Young enough (under City.Settled, 55 days) that nobody tears them down for something bigger while the new city finds its level.</summary>
    void Settle() { foreach (var b in _done) b.Age = 10 + _r.Next(30); }
}