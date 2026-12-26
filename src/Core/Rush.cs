using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>How a road stands at its two ends: vehicles waiting, how full that arm of the junction is, vehicles an hour getting in, what the routes wanted there when that was worked out, and vehicles an hour the junction lets out.</summary>
public sealed class Jam { public readonly float[] Queue = new float[2], Fill = new float[2], Inflow = new float[2], Meant = new float[2], Out = new float[2]; }

/// <summary>The city through the day: rush hours, queues that grow and reach back, green times that follow them, and cars that need a place to stand.</summary>
public sealed partial class City
{
    // ------------------------------------------------------------ queues, hour by hour

    RoadNode[] _flowNodes = Array.Empty<RoadNode>(); int _flowFor = -1, _flowAt, _planAt; double _flowOwed, _planOwed; readonly float[] _q = new float[16], _cap = new float[16], _out = new float[16], _dem = new float[16], _sh = new float[256]; int _flowDay = -1;
    /// <summary>Clock hours between two looks at the same junction.</summary>
    const float FlowStep = 0.2f, /* the same on the streets, where an hour lasts so long that a change has to show within seconds */ FlowNow = FlowStep / LongDay; /* how held up a road is, evened out over about an hour: with steps this long a full street empties and fills by turns, and one bad moment is no bad day */ const float ShutStep = 0.25f;

    /// <summary>
    /// Moves the queues on, a few junctions at a time so no frame feels it: those on the streets by some hours of the clock, and those of the day that
    /// drivers plan by, which passes in a month. The same equations; only the second one teaches them how badly each road is held up.
    /// </summary>
    void Flowing(double hours, double clock, bool whole = false)
    {
        if (_flowFor != RoadsVersion) { _flowFor = RoadsVersion; _flowNodes = Net.Nodes.Values.Where(n => n.Legs.Length > 0).ToArray(); _flowAt = _planAt = 0; } int all = _flowNodes.Length; if (all == 0) return;
        void Run(double by, float step, float at, bool plan, ref double owed, ref int next) { owed += by / step * all; int todo = (int)Math.Min(owed, all * 6.0); owed -= todo; for (int k = 0; k < todo; k++) { Pass(_flowNodes[next], at, step, plan); if (++next == all) next = 0; } }
        float h = PlanHour; Run(clock, whole ? FlowStep : FlowNow, Hour, false, ref _flowOwed, ref _flowAt); Run(hours, FlowStep, h, true, ref _planOwed, ref _planAt);
        // In the quiet of the night: remember how badly each road was held up yesterday. Drivers plan around it.
        // A city that was just opened goes on with what its drivers knew when it was saved.
        int day = Date.Month; if (_flowDay < 0) { _flowDay = day; foreach (var e in Net.Edges.Values) for (int w = 0; w < 2; w++) e.Held[w] = e.Blocked[w]; } if (day != _flowDay && h > 3) { _flowDay = day; Learn(); }
    }
    void Learn() { foreach (var e in Net.Edges.Values) for (int w = 0; w < 2; w++) { e.Blocked[w] += (e.Held[w] - e.Blocked[w]) * 0.4f; e.Held[w] = 0; } }
    /// <summary>A whole day at once that drivers learn from, for tools that change a city.</summary>
    public void PlanDay() { if (_flowFor != RoadsVersion) Flowing(0, 0); for (float t = 3.5f; t < 27.5f; t += FlowStep) foreach (var n in _flowNodes) Pass(n, t % 24, FlowStep, true); Learn(); }

    /// <summary>Vehicles that fit on a road in one direction, nose to tail, in counted vehicles.</summary>
    static float Storage(RoadEdge e, int w) => Math.Max(4, e.Length - (w == 0 ? e.CutB : e.CutA)) * Math.Max(1, e.T.Lanes(w)) / (Junctions.Room * Junctions.Real);

    /// <summary>How busy a road is at this hour: 1 is as much as it can take. The worse of the traffic on it and the junction it runs into.</summary>
    public float Busy(RoadEdge e) { float h = Hour, v = 0; for (int w = 0; w < 2; w++) { int l = e.T.Lanes(w); if (l == 0) continue; v = Math.Max(v, Math.Max(e.Fill[w], Junctions.Flow(e, w, h) / (Junctions.Sat * Math.Max(1, e.CarLanes(w)) * (e.T.Fast ? 1 : 0.9f)))); } return v; }
    /// <summary>
    /// How busy a road looks in the traffic views. Freeways stay green while cars still keep their distance, up to about 0.68 of what they can take, and are yellow from there until 0.85, where red begins as on
    /// every other road. Streets and ramps look as they are. For colors only: nothing in the equations reads this.
    /// </summary>
    public static float Looks(RoadEdge e, float busy) => !e.T.TakesMergeLane || busy >= 0.85f ? busy : busy > 0.68f ? 0.55f + (busy - 0.68f) * (0.30f / 0.17f) : 0.55f * (busy / 0.68f) * (busy / 0.68f);
    /// <summary>Fills the streets with the queues of this hour at once, after a city is opened: the last four hours in a moment.</summary>
    public void WarmUp() { Flowing(0, 0); _flowOwed = 0; foreach (var e in Net.Edges.Values) e.Queue[0] = e.Queue[1] = 0; for (float t = -4 + FlowStep; t < 0.01f; t += FlowStep) foreach (var n in _flowNodes) Pass(n, Mathf.PosMod(Hour + t, 24), FlowStep, false); }

    void Pass(RoadNode n, float h, float dt, bool plan)
    {
        var L = n.Legs; int k = L.Length; if (k > 16) return; Jam On(RoadEdge e) => plan ? e.Plan : e.Now;
        if (k == 1 || n.Outside) { foreach (var l in L) { var x = On(l.E); if (l.CanLeave) { int o = l.AtStart ? 0 : 1; x.Inflow[o] = x.Meant[o] = Junctions.Flow(l.E, o, h); } if (l.CanArrive) { x.Queue[l.Way] = 0; x.Fill[l.Way] = x.Inflow[l.Way] / (Junctions.Sat * Math.Max(1, l.E.CarLanes(l.Way))); } } return; }
        for (int i = 0; i < k; i++) { bool a = L[i].CanArrive; var e = L[i].E; int w = L[i].Way; _dem[i] = a ? Junctions.Flow(e, w, h) : 0; /* the hour changes everywhere at once; only what a jam holds back, or lets go, travels from junction to junction */ var x = On(e); _q[i] = !a ? 0 : x.Meant[w] > 0.5f ? _dem[i] * Math.Min(4, x.Inflow[w] / x.Meant[w]) : _dem[i]; }
        // Who goes where, from the routes; the split of what leaves when no route is known yet.
        bool known = n.Turn.Length == k * k; for (int i = 0; i < k; i++) { float s = 0; for (int j = 0; j < k; j++) { float t = i == j || !L[j].CanLeave || !n.May(i, j) ? 0 : known && k > 2 ? n.Turn[i * k + j] : 0; _sh[i * k + j] = t; s += t; } if (s <= 0.01f) { s = 0; for (int j = 0; j < k; j++) if (i != j && L[j].CanLeave && n.May(i, j)) { float t = 1 + Junctions.Flow(L[j].E, L[j].AtStart ? 0 : 1, h); _sh[i * k + j] = t; s += t; } } for (int j = 0; j < k && s > 0; j++) _sh[i * k + j] /= s; }
        Junctions.Capacity(n, _q, _cap, plan); float worst = 0;
        for (int i = 0; i < k; i++)
        {
            _out[i] = 0; if (!L[i].CanArrive) continue; var e = L[i].E; int w = L[i].Way; var me = On(e);
            // A full road ahead lets nobody in: that is how a jam climbs back from junction to junction.
            float shut = 0, most = 0; int ahead = 0; for (int j = 0; j < k; j++) if (_sh[i * k + j] > 0) { var o = L[j].E; int ow = L[j].AtStart ? 0 : 1; float x = _sh[i * k + j] * Mathf.SmoothStep(0.75f, 1f, On(o).Queue[ow] / Storage(o, ow)); shut += x; if (x > most) { most = x; ahead = o.Id; } }
            float cap = _cap[i] * (1 - 0.92f * shut) * GateShare(e), here = me.Queue[w] + _q[i] * dt, go = Math.Min(here, cap * dt); _out[i] = me.Out[w] = go / dt; me.Queue[w] = Math.Min(here - go, Storage(e, w) * 1.02f); if (plan) { e.Shut[w] += (shut - e.Shut[w]) * ShutStep; if (ahead != 0 && (e.Shut[w] > e.Held[w] || e.Ahead[w] == 0 && shut > 0.1f)) e.Ahead[w] = ahead; e.Held[w] = Math.Max(e.Held[w], e.Shut[w]); }
            float full = (_q[i] + me.Queue[w] / 0.5f) / Math.Max(30, cap); me.Fill[w] += (Math.Min(full, 2.5f) - me.Fill[w]) * 0.5f; if (_q[i] > 8 || me.Queue[w] > 1) worst = Math.Max(worst, me.Fill[w]);
        }
        if (plan) n.PlanFactor = worst; else n.Factor = worst;
        for (int j = 0; j < k; j++)
        {
            if (!L[j].CanLeave) continue; int w = L[j].AtStart ? 0 : 1; float want = Junctions.Flow(L[j].E, w, h), through = 0, came = 0; for (int i = 0; i < k; i++) { through += _dem[i] * _sh[i * k + j]; came += _out[i] * _sh[i * k + j]; }
            // What starts on this road itself, plus whatever really got through the junction. The others have arrived: their trip ends before the next junction.
            var to = On(L[j].E); to.Inflow[w] = Math.Max(0, want - through) + came * (through > want ? want / through : 1); to.Meant[w] = want;
        }
    }

    // ------------------------------------------------------------ parking

    /// <summary>Where a car at the kerb stands along the road: place i on one side (1 right, -1 left). The painted lines use the same numbers.</summary>
    public static float BayAt(RoadEdge e, int i, int side) { var (from, step) = Stalls(e); return from + (i + 0.5f) * step + (e.T.Slant ? e.T.OneWay || side > 0 ? 1.53f : -1.53f : 0); }
    /// <summary>Whether parking runs straight on into the next piece of the same street at this end: no junction, no crossing, no change of road.</summary>
    public static bool RunsOn(RoadEdge e, bool atA)
    {
        var n = atA ? e.A : e.B; var L = n.Legs; if (L.Length != 2 || n.Zebra || n.Shape is not (JunctionShape.Through or JunctionShape.Bend) || L[0].E == L[1].E) return false; var o = L[0].E == e ? L[1].E : L[0].E; return o.T == e.T && e.T.Parking > 0 && !e.Has(RoadOpt.NoParking) && !o.Has(RoadOpt.NoParking);
    }
    /// <summary>Where the row of parking places starts and how long each one is. Between two pieces of a street the last place ends right at the joint, so no odd bit is left over. road.gdshaderinc does the same sum.</summary>
    public static (float from, float step) Stalls(RoadEdge e)
    {
        float from = RunsOn(e, true) ? e.CutA : 0; if (!RunsOn(e, false)) return (from, e.T.Stall); float len = e.Length - e.CutB - from; return (from, len / Math.Max(1, MathF.Floor(len / e.T.Stall + 0.25f)));
    }
    /// <summary>Metres of kerb on either side of a driveway where nobody may park: half the driveway and half a place.</summary>
    public static float DriveRoom(RoadEdge e, Building b) => (e.T.Slant ? 3.03f : 3.1f) + (b.IsHome && b.Homes <= 4 ? 1.75f : 2.6f);
    /// <summary>Whether a car parked here would stand in front of a driveway.</summary>
    public bool AtDriveway(RoadEdge e, float along, int side) { if (e.CrossNear(along, RoadEdge.CrossClear)) return true; if (_mouths.TryGetValue(e.Id, out var l)) foreach (var (lot, m, k) in l) if (k == side && Buildings.TryGetValue(lot, out var b) && MathF.Abs(m - along) < DriveRoom(e, b)) return true; return false; }
    /// <summary>The places in front of driveways, one bit each, for the paint on the road: 32 bytes for each road by its slot, 16 for either side.</summary>
    public void KerbMarks(byte[] bits)
    {
        Array.Clear(bits); foreach (var (id, l) in _mouths) if (Net.Edges.TryGetValue(id, out var e) && e.T.Parking > 0 && e.Slot >= 0 && (e.Slot + 1) * 32 <= bits.Length) foreach (var (lot, m, side) in l) if (Buildings.TryGetValue(lot, out var b)) { float room = DriveRoom(e, b), at = m - BayAt(e, 0, side), step = Stalls(e).step; for (int i = Math.Max(0, (int)MathF.Floor((at - room) / step) + 1); i < 128 && i * step < at + room; i++) bits[e.Slot * 32 + (side > 0 ? 16 : 0) + i / 8] |= (byte)(1 << i % 8); }
        foreach (var e in Net.Edges.Values) if (e.Cross.Length > 0 && e.T.Parking > 0 && e.Slot >= 0 && (e.Slot + 1) * 32 <= bits.Length) for (int side = -1; side <= 1; side += 2) for (int i = 0; i < 128; i++) { float at = BayAt(e, i, side); if (at > e.Length) break; if (e.CrossNear(at, RoadEdge.CrossClear)) bits[e.Slot * 32 + (side > 0 ? 16 : 0) + i / 8] |= (byte)(1 << i % 8); }
    }
    /// <summary>Places at the kerb on both sides, clear of junctions, turn lanes, crossings and driveways.</summary>
    public static float KerbBays(RoadEdge e)
    {
        if (e.T.Parking <= 0 || e.Has(RoadOpt.NoParking) || e.AnyBridge) return 0; float len = e.Length - e.CutA - e.CutB - (RunsOn(e, true) ? 0 : 10) - (RunsOn(e, false) ? 0 : 10), off = (Lanes.Pocket(e, 0) ? Lanes.PocketLength : 0) + (Lanes.Pocket(e, 1) ? Lanes.PocketLength : 0); float all = MathF.Floor(Math.Max(0, len) / e.T.Stall) * 2 - e.Cross.Length * 4 * RoadEdge.CrossClear / e.T.Stall - off / e.T.Stall * (e.T.OneWay ? 1 : 1.4f); return Math.Max(0, Math.Max(all * 0.12f, all - 0.86f * e.Drives / e.T.Stall)); // neighbors' driveways share some of the kerb between them
    }
    /// <summary>
    /// Cars a household owns: more with more money, fewer in denser homes, and fewer still where a stop is within a walk or where
    /// there is never a place to park. People sell a car once they can do without it, so this follows the neighborhood slowly.
    /// </summary>
    public float CarsPerHome(Building b) { var h = HoodOf(b); return (b.Wealth == 1 ? 1.0f : b.Wealth == 2 ? 1.6f : 2.0f) * (b.Zone switch { Zone.ResLow => 1.05f, Zone.ResMed => 0.80f, _ => 0.55f }) * (h == null ? 1 : 1 - (0.28f * h.Rides + 0.18f * h.Need[(int)NeedKind.Parking]) * (b.Wealth == 1 ? 1.1f : b.Wealth == 2 ? 0.9f : 0.6f)); }
    /// <summary>Homes that own no car at all, and trips that find one free, from cars and workers per home.</summary>
    public static float NoCar(float carsPerHome) => MathF.Exp(-1.4f * Math.Max(0, carsPerHome)); public static float CarFree(float cars, float workers) => workers < 0.01f ? 1 : 1 - MathF.Exp(-1.6f * cars / workers);
    /// <summary>Places on the lot itself. Houses have room for 80 cars for every 100 people. Middle density has 20 beside the building, or 40 in a garage below it in and around a city center. High density has a garage for 25.</summary>
    public static float OwnBays(Building b)
    {
        if (b.Civic != null) return b.Civic.Stop != null || b.Civic.Bays > 0 || b.Civic.City != null ? 0 : b.Civic.Jobs * 0.4f; if (b.IsHome) return MathF.Max(b.Zone == Zone.ResLow ? 1 : 0, MathF.Round(b.Capacity * (b.Zone switch { Zone.ResLow => 0.80f, Zone.ResMed => b.Garage ? 0.40f : 0.20f, _ => 0.25f })));
        return b.Capacity * (b.Zone switch { Zone.ComLow or Zone.OffLow => 0.8f, Zone.ComMed => 0.22f, Zone.OffMed => 0.30f, Zone.IndAgri or Zone.IndMed or Zone.IndHigh => 0.8f, _ => b.Garage ? 0.10f : 0.03f });
    }
    /// <summary>How full the public lots and garages are, by building.</summary>
    public readonly Dictionary<int, (float day, float night)> LotUse = new();
    /// <summary>Share of cars in place at this hour, between the night and the middle of a working day.</summary>
    public float Daytime => Mathf.SmoothStep(6.5f, 9.5f, Hour) * (1 - Mathf.SmoothStep(16.5f, 20f, Hour)); public float KerbUse(RoadEdge e) => Math.Clamp(Mathf.Lerp(e.ParkNight, e.ParkDay, Daytime), 0, 1);

    /// <summary>
    /// Stands every car somewhere. Whatever does not fit on the lots goes to the kerb in front, then to free kerbs and public
    /// lots a few blocks away. The fuller the area, the longer drivers circle, and that time and the walk back count as part of the trip.
    /// </summary>
    public const float ParkWalk = 400; /// <summary>Metres people walk from their car at most.</summary>
    static void FindParking(Snap s, TrafficResult r, float[][] arr)
    {
        int m = s.Edges; r.Search = new float[m]; r.ParkDay = new float[m]; r.ParkNight = new float[m]; r.LotDay = new float[s.Lots.Length]; r.LotNight = new float[s.Lots.Length]; const float G = 128; var cell = new Dictionary<(int, int), List<int>>(); (int, int) At(Vector2 p) => ((int)(p.X / G), (int)(p.Y / G));
        for (int i = 0; i < m; i++) if (s.Bays[i] > 0) { var c = At(s.Mid[i]); if (!cell.TryGetValue(c, out var l)) cell[c] = l = new(); l.Add(i); }
        for (int time = 0; time < 2; time++)
        {
            var need = new float[m]; var used = new float[m]; var lack = new float[m]; var walk = new float[m]; var lot = new float[s.Lots.Length]; bool day = time == 0; for (int i = 0; i < m; i++) { need[i] = Math.Max(0, (day ? 0.42f * s.Cars_[i] + 0.80f * arr[0][i] + 0.10f * arr[1][i] + 0.15f * arr[2][i] : s.Cars_[i] + 0.04f * arr[1][i]) - s.Own[i]); used[i] = Math.Min(need[i], s.Bays[i]); lack[i] = need[i] - used[i]; }
            for (int pass = 0; pass < 3; pass++) for (int i = 0; i < m; i++)
            {
                if (lack[i] < 0.3f) continue; float reach = pass == 0 ? 170 : pass == 1 ? 300 : ParkWalk, sum = 0; var c = At(s.Mid[i]); var near = new List<(int j, float w)>(); int span = pass + 2;
                for (int j = 0; j < s.Lots.Length; j++) { float d = s.Lots[j].p.DistanceTo(s.Mid[i]), free = s.Lots[j].bays - lot[j]; if (free > 0.1f && d < Math.Min(reach + 80, ParkWalk)) { float w = free * 1.4f * MathF.Exp(-d / 130); near.Add((-1 - j, w)); sum += w; } }
                for (int x = c.Item1 - span; x <= c.Item1 + span; x++) for (int y = c.Item2 - span; y <= c.Item2 + span; y++) if (cell.TryGetValue((x, y), out var l)) foreach (int j in l) { float free = s.Bays[j] - used[j]; if (j == i || free < 0.1f) continue; float d = s.Mid[j].DistanceTo(s.Mid[i]); if (d > reach) continue; float w = free * MathF.Exp(-d / 110); near.Add((j, w)); sum += w; }
                if (sum <= 0) continue; float want = lack[i]; foreach (var (j, w) in near) { float x = want * w / sum; if (j < 0) { x = Math.Min(x, s.Lots[-1 - j].bays - lot[-1 - j]); lot[-1 - j] += x; } else { x = Math.Min(x, s.Bays[j] - used[j]); used[j] += x; } lack[i] -= x; walk[i] += x * (j < 0 ? s.Lots[-1 - j].p : s.Mid[j]).DistanceTo(s.Mid[i]); }
            }
            for (int i = 0; i < m; i++)
            {
                float full = s.Bays[i] > 0 ? used[i] / s.Bays[i] : need[i] > 0.5f ? 1 : 0, none = need[i] > 0.5f ? lack[i] / need[i] : 0; if (day) { r.ParkDay[i] = full + none; float look = (need[i] > 0.5f ? 8 + 85 * full * full * full * full : 0) + 420 * none + (need[i] > 0.5f ? walk[i] / need[i] / 1.35f : 0); r.Search[i] = s.Search[i] + (look - s.Search[i]) * 0.4f; } else r.ParkNight[i] = full + none;
            }
            for (int j = 0; j < lot.Length; j++) (day ? r.LotDay : r.LotNight)[j] = s.Lots[j].bays > 0 ? lot[j] / s.Lots[j].bays : 0;
        }
    }
}
