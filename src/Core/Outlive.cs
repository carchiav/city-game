using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace CityGame;

/// <summary>
/// In a very big city what the waves decided outlives an edit of the roads. Until 7.3 one new street threw all ten away, and the next count did all of them anew: five times the work, so a new freeway drew nobody for minutes.
/// Now everything that belongs to a road or a junction moves over to its new place in the lists; what is gone is left out. A wave that has not been counted since knows nothing about what is new there,
/// so the turns and people on foot at new places are those of the waves that do, as much more as there are fewer of them. When over a hundredth of all roads changed everything is counted anew.
/// </summary>
public sealed partial class City
{
    /// <summary>For tests: every edit makes the next count a whole one, as up to 7.3.</summary>
    public static bool ForgetNotes;

    static void Outlive(Snap s, TrafficResult was)
    {
        if (ForgetNotes || StartOver || AllWaves || s.Was != null || s.Fresh || s.Edges < BigFrom || was.Notes is not WaveNote[] had || had.Any(n => n?.Feet == null) || was.Turn == null || was.Commute == null || !was.StopId.AsSpan().SequenceEqual(s.Stops.Id)) return;
        int m = s.Edges; var at = new Dictionary<int, int>(m); for (int i = 0; i < m; i++) at[s.Id[i]] = i; var to = new int[was.EdgeId.Length]; var kept = new bool[m]; var gone = new HashSet<int>(); for (int k = 0; k < to.Length; k++) if (at.TryGetValue(was.EdgeId[k], out int i)) { to[k] = i; kept[i] = true; } else { to[k] = -1; gone.Add(was.EdgeId[k]); }
        var roads = new List<int>(); for (int i = 0; i < m; i++) if (!kept[i]) roads.Add(s.Id[i]); if (gone.Count + roads.Count > m / 100) return;
        var before = new Dictionary<int, int>(was.NodeId.Length); for (int j = 0; j < was.NodeId.Length; j++) before[was.NodeId[j]] = j; var from = new int[s.NodeId.Length]; var nodes = new List<int>(); for (int i = 0; i < from.Length; i++) { from[i] = before.TryGetValue(s.NodeId[i], out int j) && was.NodeLegs[j] == s.NodeLegs[i] ? j : -1; if (from[i] < 0) nodes.Add(s.NodeId[i]); }
        var now = new WaveNote[had.Length]; Parallel.For(0, had.Length, w =>
        {
            var o = had[w]; var n = now[w] = new WaveNote { Flow = o.Flow, FlowW = o.FlowW, FlowR = o.FlowR, FlowC = o.FlowC, Mode = o.Mode, Hoods = o.Hoods, Car = o.Car, Foot = o.Foot, Rail = o.Rail, Feet = new float[m * 2], Turns = new float[s.TurnSize], NewRoads = Both(o.NewRoads, roads), NewNodes = Both(o.NewNodes, nodes) };
            for (int k = 0; k < to.Length; k++) if (to[k] >= 0) { n.Feet[to[k] * 2] = o.Feet[k * 2]; n.Feet[to[k] * 2 + 1] = o.Feet[k * 2 + 1]; } for (int i = 0; i < from.Length; i++) if (from[i] >= 0) Array.Copy(o.Turns, was.NodeAt[from[i]], n.Turns, s.NodeAt[i], s.NodeLegs[i] * s.NodeLegs[i]);
            foreach (var (k, f) in o.Rides) n.Rides[k] = f; n.Trips.AddRange(gone.Count == 0 ? o.Trips : o.Trips.Where(t => !Array.Exists(t.Edges, gone.Contains)));
            var there = Enumerable.Range(0, o.Road.Length).Where(k => to[o.Road[k]] >= 0).ToArray(); n.Road = there.Select(k => to[o.Road[k]]).ToArray(); float[] Of(float[] a) => a == null ? null : there.Select(k => a[k]).ToArray(); for (int c = 0; c < 3; c++) { n.Arr[c] = Of(o.Arr[c]); n.Bal[c + 1] = Of(o.Bal[c + 1]); }
        });
        // Whoever lives on a new street and has not been asked yet: a trip like everybody's.
        float[] Moved(float[] a, float other) { var b = new float[m]; Array.Fill(b, other); for (int k = 0; k < to.Length; k++) if (to[k] >= 0) b[to[k]] = a[k]; return b; }
        s.WasCommute = Moved(was.Commute, was.AvgCommuteMin); s.WasJobless = Moved(was.Jobless, -1); s.WasNear = Moved(was.JobsNear, was.JobsNear.Length > 0 ? was.JobsNear.Average() : 0); s.FirstWave = was.NextWave; s.Was = now;
        static int[] Both(int[] a, List<int> b) => a == null ? b.ToArray() : a.Union(b).ToArray();
    }

    /// <summary>Turns and people on foot at places that some waves have not been asked about yet.</summary>
    static void FillNew(Snap s, WaveNote[] notes, TrafficResult r)
    {
        var roads = new Dictionary<int, int>(); var nodes = new Dictionary<int, int>(); foreach (var n in notes) { if (n.NewRoads != null) foreach (int id in n.NewRoads) roads[id] = roads.GetValueOrDefault(id) + 1; if (n.NewNodes != null) foreach (int id in n.NewNodes) nodes[id] = nodes.GetValueOrDefault(id) + 1; } int all = notes.Length;
        if (roads.Count > 0) for (int i = 0; i < s.Edges; i++) if (roads.TryGetValue(s.Id[i], out int miss) && miss < all) { float x = all / (float)(all - miss); r.Walk0[i] *= x; r.Walk1[i] *= x; }
        if (nodes.Count > 0) for (int i = 0; i < s.NodeId.Length; i++) if (nodes.TryGetValue(s.NodeId[i], out int miss) && miss < all) { float x = all / (float)(all - miss); int k = s.NodeLegs[i]; foreach (ref float t in r.Turn.AsSpan(s.NodeAt[i], k * k)) t *= x; }
    }
}
