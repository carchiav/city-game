using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>The city through the day: rush hours, queues that grow and reach back, green times that follow them, and cars that need a place to stand.</summary>
public sealed partial class City
{
    // ------------------------------------------------------------ queues, hour by hour

    RoadNode[] _flowNodes = Array.Empty<RoadNode>(); int _flowFor = -1, _flowAt; double _flowOwed; readonly float[] _q = new float[16], _cap = new float[16], _out = new float[16], _dem = new float[16], _sh = new float[256]; int _flowDay = -1;
    /// <summary>Clock hours between two looks at the same junction.</summary>
    const float FlowStep = 0.2f;

    /// <summary>Moves the queues on by some clock hours, a few junctions at a time so no frame feels it.</summary>
    void Flowing(double hours)
    {
        if (_flowFor != RoadsVersion) { _flowFor = RoadsVersion; _flowNodes = Net.Nodes.Values.Where(n => n.Legs.Length > 0).ToArray(); _flowAt = 0; } int all = _flowNodes.Length; if (all == 0) return;
        _flowOwed += hours / FlowStep * all; int todo = (int)Math.Min(_flowOwed, all * 6.0); _flowOwed -= todo; float h = Hour; for (int k = 0; k < todo; k++) { Pass(_flowNodes[_flowAt], h); if (++_flowAt == all) _flowAt = 0; }
        // In the quiet of the night: remember how badly each road was held up yesterday. Drivers plan around it.
        int day = Date.Month; if (day != _flowDay && h > 3) { _flowDay = day; foreach (var e in Net.Edges.Values) for (int w = 0; w < 2; w++) { e.Blocked[w] += (e.Held[w] - e.Blocked[w]) * 0.4f; e.Held[w] = 0; } }
    }

    /// <summary>Vehicles that fit on a road in one direction, nose to tail, in counted vehicles.</summary>
    static float Storage(RoadEdge e, int w) => Math.Max(4, e.Length - (w == 0 ? e.CutB : e.CutA)) * Math.Max(1, e.T.Lanes(w)) / (Junctions.Room * Junctions.Real);

    /// <summary>How busy a road is at this hour: 1 is as much as it can take. The worse of the traffic on it and the junction it runs into.</summary>
    public float Busy(RoadEdge e) { float h = Hour, v = 0; for (int w = 0; w < 2; w++) { int l = e.T.Lanes(w); if (l == 0) continue; v = Math.Max(v, Math.Max(e.Fill[w], Junctions.Flow(e, w, h) / (Junctions.Sat * Math.Max(1, e.CarLanes(w)) * (e.T.Fast ? 1 : 0.9f)))); } return v; }
    /// <summary>Fills the streets with the queues of this hour at once, after a city is opened.</summary>
    public void WarmUp() { _flowOwed = 0; for (int i = 0; i < 6; i++) Flowing(FlowStep); }

    void Pass(RoadNode n, float h)
    {
        var L = n.Legs; int k = L.Length; if (k > 16) return; const float dt = FlowStep;
        if (k == 1 || n.Outside) { foreach (var l in L) { if (l.CanLeave) l.E.Inflow[l.AtStart ? 0 : 1] = Junctions.Flow(l.E, l.AtStart ? 0 : 1, h); if (l.CanArrive) { l.E.Queue[l.Way] = 0; l.E.Fill[l.Way] = l.E.Inflow[l.Way] / (Junctions.Sat * Math.Max(1, l.E.CarLanes(l.Way))); } } return; }
        for (int i = 0; i < k; i++) { bool a = L[i].CanArrive; _q[i] = a ? L[i].E.Inflow[L[i].Way] : 0; _dem[i] = a ? Junctions.Flow(L[i].E, L[i].Way, h) : 0; }
        // Who goes where, from the routes; the split of what leaves when no route is known yet.
        bool known = n.Turn.Length == k * k; for (int i = 0; i < k; i++) { float s = 0; for (int j = 0; j < k; j++) { float t = i == j || !L[j].CanLeave ? 0 : known && k > 2 ? n.Turn[i * k + j] : 0; _sh[i * k + j] = t; s += t; } if (s <= 0.01f) { s = 0; for (int j = 0; j < k; j++) if (i != j && L[j].CanLeave) { float t = 1 + Junctions.Flow(L[j].E, L[j].AtStart ? 0 : 1, h); _sh[i * k + j] = t; s += t; } } for (int j = 0; j < k && s > 0; j++) _sh[i * k + j] /= s; }
        Junctions.Capacity(n, _q, _cap); float worst = 0;
        for (int i = 0; i < k; i++)
        {
            _out[i] = 0; if (!L[i].CanArrive) continue; var e = L[i].E; int w = L[i].Way;
            // A full road ahead lets nobody in: that is how a jam climbs back from junction to junction.
            float shut = 0; for (int j = 0; j < k; j++) if (_sh[i * k + j] > 0) { var o = L[j].E; int ow = L[j].AtStart ? 0 : 1; shut += _sh[i * k + j] * Mathf.SmoothStep(0.75f, 1f, o.Queue[ow] / Storage(o, ow)); }
            float cap = _cap[i] * (1 - 0.92f * shut) * GateShare(e), here = e.Queue[w] + _q[i] * dt, go = Math.Min(here, cap * dt); _out[i] = go / dt; e.Queue[w] = Math.Min(here - go, Storage(e, w) * 1.02f); e.Held[w] = Math.Max(e.Held[w], shut);
            float full = (_q[i] + e.Queue[w] / 0.5f) / Math.Max(30, cap); e.Fill[w] += (Math.Min(full, 2.5f) - e.Fill[w]) * 0.5f; if (_q[i] > 8 || e.Queue[w] > 1) worst = Math.Max(worst, e.Fill[w]);
        }
        n.Factor = worst;
        for (int j = 0; j < k; j++)
        {
            if (!L[j].CanLeave) continue; int w = L[j].AtStart ? 0 : 1; float want = Junctions.Flow(L[j].E, w, h), through = 0, came = 0; for (int i = 0; i < k; i++) { through += _dem[i] * _sh[i * k + j]; came += _out[i] * _sh[i * k + j]; }
            // What starts on this road itself, plus whatever really got through the junction.
            L[j].E.Inflow[w] = Math.Max(0, want - through) + came;
        }
    }

    /// <summary>Greens follow the busier of the two rushes, and lean towards the road that needs them.</summary>
    void Retime()
    {
        var late = new List<RoadNode>(); foreach (var n in Net.Nodes.Values)
        {
            if (n.Control != NodeControl.Signals) continue; float y0 = 0.02f, y1 = 0.02f; for (int i = 0; i < n.Legs.Length; i++) { var l = n.Legs[i]; if (!l.CanArrive) continue; float f = Math.Max(Junctions.Flow(l.E, l.Way, Junctions.Am + 0.5f), Junctions.Flow(l.E, l.Way, Junctions.Pm + 0.5f)) / (Junctions.Sat * Lanes.AtLine(l.E, l.Way)); if (SignalPhase.Group(n, i) == 0) y0 = Math.Max(y0, f); else y1 = Math.Max(y1, f); }
            float want = Math.Clamp(y0 / (y0 + y1), 0.24f, 0.76f); if (y0 + y1 < 0.12f) want = 0.5f; n.GreenWant += (want - n.GreenWant) * 0.4f; if (MathF.Abs(n.GreenWant - n.Green) > 0.05f) { n.Green = n.GreenWant; late.Add(n); }
        }
        if (late.Count > 0) SignalsRetimed?.Invoke(late);
    }
    public event Action<List<RoadNode>> SignalsRetimed;

    // ------------------------------------------------------------ parking

    /// <summary>Places at the kerb on both sides, clear of junctions, turn lanes and crossings.</summary>
    public static float KerbBays(RoadEdge e)
    {
        if (e.T.Parking <= 0 || e.Has(RoadOpt.NoParking) || e.AnyBridge) return 0; float len = e.Length - e.CutA - e.CutB - 20, off = (Lanes.Pocket(e, 0) ? Lanes.PocketLength : 0) + (Lanes.Pocket(e, 1) ? Lanes.PocketLength : 0); return Math.Max(0, MathF.Floor(Math.Max(0, len) / e.T.Stall) * 2 - off / e.T.Stall * (e.T.OneWay ? 1 : 1.4f));
    }
    /// <summary>Cars a household owns, by what it earns and how it lives.</summary>
    public static float CarsPerHome(Building b) => (b.Wealth == 1 ? 1.0f : b.Wealth == 2 ? 1.6f : 2.0f) * (b.Zone switch { Zone.ResLow => 1.05f, Zone.ResMed => 0.80f, _ => 0.55f });
    /// <summary>Places on the lot itself. Houses have a garage and a driveway, the middle sizes one place for every other home, apartment blocks and towers none at all.</summary>
    public static float OwnBays(Building b)
    {
        if (b.Civic != null) return b.Civic.Stop != null || b.Civic.Bays > 0 ? 0 : b.Civic.Jobs * 0.4f; if (b.IsHome) return b.Zone switch { Zone.ResLow => 2.3f * b.Homes, Zone.ResMed => 0.5f * b.Homes, _ => 0 };
        return b.Capacity * (b.Zone switch { Zone.ComLow => 0.8f, Zone.ComMed => 0.22f, Zone.IndAgri or Zone.IndMed or Zone.IndHigh => 0.8f, _ => 0.03f });
    }
    /// <summary>How full the public lots and garages are, by building.</summary>
    public readonly Dictionary<int, (float day, float night)> LotUse = new();
    /// <summary>Share of cars in place at this hour, between the night and the middle of a working day.</summary>
    public float Daytime => Mathf.SmoothStep(6.5f, 9.5f, Hour) * (1 - Mathf.SmoothStep(16.5f, 20f, Hour)); public float KerbUse(RoadEdge e) => Math.Clamp(Mathf.Lerp(e.ParkNight, e.ParkDay, Daytime), 0, 1);

    /// <summary>
    /// Stands every car somewhere. Whatever does not fit on the lots goes to the kerb in front, then to free kerbs and public
    /// lots up to about 250 m away. The fuller the area, the longer drivers circle, and that time counts as part of the trip.
    /// </summary>
    static void FindParking(Snap s, TrafficResult r, float[][] arr)
    {
        int m = s.Edges; r.Search = new float[m]; r.ParkDay = new float[m]; r.ParkNight = new float[m]; r.LotDay = new float[s.Lots.Length]; r.LotNight = new float[s.Lots.Length]; const float G = 128; var cell = new Dictionary<(int, int), List<int>>(); (int, int) At(Vector2 p) => ((int)(p.X / G), (int)(p.Y / G));
        for (int i = 0; i < m; i++) if (s.Bays[i] > 0) { var c = At(s.Mid[i]); if (!cell.TryGetValue(c, out var l)) cell[c] = l = new(); l.Add(i); }
        for (int time = 0; time < 2; time++)
        {
            var need = new float[m]; var used = new float[m]; var lack = new float[m]; var lot = new float[s.Lots.Length]; bool day = time == 0; for (int i = 0; i < m; i++) { need[i] = Math.Max(0, (day ? 0.42f * s.Cars_[i] + 0.80f * arr[0][i] + 0.10f * arr[1][i] + 0.15f * arr[2][i] : s.Cars_[i] + 0.04f * arr[1][i]) - s.Own[i]); used[i] = Math.Min(need[i], s.Bays[i]); lack[i] = need[i] - used[i]; }
            for (int pass = 0; pass < 2; pass++) for (int i = 0; i < m; i++)
            {
                if (lack[i] < 0.3f) continue; float reach = pass == 0 ? 170 : 300, sum = 0; var c = At(s.Mid[i]); var near = new List<(int j, float w)>(); int span = pass == 0 ? 2 : 3;
                for (int j = 0; j < s.Lots.Length; j++) { float d = s.Lots[j].p.DistanceTo(s.Mid[i]), free = s.Lots[j].bays - lot[j]; if (free > 0.1f && d < reach + 80) { float w = free * 1.4f * MathF.Exp(-d / 130); near.Add((-1 - j, w)); sum += w; } }
                for (int x = c.Item1 - span; x <= c.Item1 + span; x++) for (int y = c.Item2 - span; y <= c.Item2 + span; y++) if (cell.TryGetValue((x, y), out var l)) foreach (int j in l) { float free = s.Bays[j] - used[j]; if (j == i || free < 0.1f) continue; float d = s.Mid[j].DistanceTo(s.Mid[i]); if (d > reach) continue; float w = free * MathF.Exp(-d / 110); near.Add((j, w)); sum += w; }
                if (sum <= 0) continue; float want = lack[i]; foreach (var (j, w) in near) { float x = want * w / sum; if (j < 0) { x = Math.Min(x, s.Lots[-1 - j].bays - lot[-1 - j]); lot[-1 - j] += x; } else { x = Math.Min(x, s.Bays[j] - used[j]); used[j] += x; } lack[i] -= x; }
            }
            for (int i = 0; i < m; i++)
            {
                float full = s.Bays[i] > 0 ? used[i] / s.Bays[i] : need[i] > 0.5f ? 1 : 0, none = need[i] > 0.5f ? lack[i] / need[i] : 0; if (day) { r.ParkDay[i] = full + none; float look = (need[i] > 0.5f ? 8 + 85 * full * full * full * full : 0) + 420 * none; r.Search[i] = s.Search[i] + (look - s.Search[i]) * 0.4f; } else r.ParkNight[i] = full + none;
            }
            for (int j = 0; j < lot.Length; j++) (day ? r.LotDay : r.LotNight)[j] = s.Lots[j].bays > 0 ? lot[j] / s.Lots[j].bays : 0;
        }
    }
}
