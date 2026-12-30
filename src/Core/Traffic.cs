using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

public enum Mode : byte { Walk, Car, Bus, Truck, Rail }
public enum Purpose : byte { Work, Shop, Leisure, Freight, School }

/// <summary>One sampled journey out of the traffic equations. Visible cars and people are always playing one of these.</summary>
public sealed class Trip
{
    public int From, To;          // building ids; 0 means beyond the map
    public byte Wealth; public Mode Mode; public Purpose Purpose; public bool Back;
    public float Weight;          // journeys a day this sample stands for
    public int[] Edges; public byte[] Dirs; // 0 = A to B
    public float Meters, Seconds; /// <summary>Only the walk to or from a stop is shown; the rest of the way is by rail.</summary>
    public bool Ride; /// <summary>The station building where this walk begins or ends (0 for a stop in the street), the station at the other end of the ride, and whether the walk ends at the station.</summary>
    public int Station, Other; public bool Ends; /// <summary>Its first and last road are on the right side of the median already, or there is no such way.</summary>
    internal bool Sided, Stranded; /// <summary>Only passes by, from one way off the map to another.</summary>
    public bool Through;
}

/// <summary>
/// Aggregate traffic: a gravity model says how many go where, and drivers settle on routes the way real ones do.
/// Homes choose in waves. Each wave sees the travel times that everyone else causes, so the fast road fills first and
/// the next wave starts to find the side streets worth it, until no route is clearly better than another. The waves are
/// kept from run to run and only part of each reconsiders, so traffic shifts gradually instead of jumping.
/// Trips to work load the morning rush, trips home the evening one, and people choose their way out by the first and their
/// way back by the second. What a junction can take (Junctions.cs), what the queue behind it blocks and how long it takes to
/// find a place to park all go into the time a trip costs, and so into where people go and whether they drive at all.
/// </summary>
public sealed partial class City
{
    /// <summary>The traffic run in progress belongs to another network after loading.</summary>
    void ForgetTraffic() { _traffic = null; _snapping = null; _trafficQueued = false; _restTill = 0; _arriving.Clear(); Traffic = new(); Counted = false; }
    /// <summary>Whether the routes were counted once since the city opened. It says nothing about how many there are: a town without cars has been counted too.</summary>
    public bool Counted { get; private set; }
    /// <summary>What a finished run still has to change in the city, one piece a frame, so that nobody sees the picture stop.</summary>
    readonly Queue<Action> _arriving = new();
    Task<TrafficResult> _traffic; int _trafficRoads = -1; bool _trafficQueued;
    public TrafficResult Traffic { get; private set; } = new();
    public event Action TrafficUpdated;

    public sealed class TrafficResult
    {
        /// <summary>Seconds from each neighborhood to the nearest road into each area outside; empty without areas.</summary>
        public float[] HoodOut = Array.Empty<float>();
        public int[] EdgeId = Array.Empty<int>(); public float[] Cars0, Cars1, Trucks0, Trucks1, Walk0, Walk1, Commute, Freight, Riders, Search, ParkDay, ParkNight; public float[][] Why; public int[] NodeId, NodeAt, NodeLegs; /* seconds along every road, both ways, in the morning and then in the evening rush: what drivers judge by */ public float[] Rush, Lets; public float[] Turn, RailOD, Waits, LotDay, LotNight, StopOn, StopOff, StopFull; public int[] LotId; public int[] StopId;
        public readonly List<Trip> Trips = new();
        public readonly Dictionary<int, List<Trip>> CarTrips = new(), WalkTrips = new(), BusTrips = new(); // by edge id
        /// <summary>Cars by reason and direction (see RoadEdge.Why), then by wave, then by road.</summary>
        public float[][][] Wave; /* cars that only pass through, by direction and road, and how many a day */ public float[][] Pass; public float Passing; public float[] Jobless, JobsNear, FlowAll, FlowWork, /* of these, by transit and by car */ FlowRide, FlowCar; public float JoblessAvg; public float[] HoodTime; /* from each neighborhood to each other one, and last of all off the map: seconds lost to traffic, seconds on empty roads, and the road that costs the most */ public float[] HoodLate, HoodEmpty; public int[] HoodChoke; public Dictionary<int, int> HoodAt = new(); public float[] HoodExit; public float AvgCommuteMin = 10, WalkShare, BusShare, CarShare, RailShare, OnBus; /* per neighborhood: trips on foot, by transit, by car, then trips both could make with their times */ public float[] HoodMode; public double Millis; internal object Notes; internal int NextWave, Roads = -1; /* what each wave of a very big city decided (BigCount.cs) */
    }

    /// <summary>For tests: a lift costs time and no money, as up to 6.1.2.</summary>
    public static bool OldLift;
    /// <summary>What a lift costs on top of the wait, as seconds: a taxi takes about $3.50 and $1.10 a minute, every second lift is one (the others come from family, friends and neighbors), and a dollar is worth more time the less somebody earns.</summary>
    static float Fare(float drive, int wealth) => 0.5f * (3.5f + 1.1f * Math.Min(drive, 3600) / 60) * (wealth == 1 ? 260 : wealth == 2 ? 130 : 55);

    sealed class Snap
    {
        public AreaSnap Areas; public WaveNote[] Was; public TrafficResult Last; public Desks Paper; public int FirstWave, Roads; public float Part = 1; public float[] WasCommute, WasJobless, WasNear; /* BigCount.cs */
        public float Mix; public int Nodes, Edges; public int[] A, B, Id; /* where each direction of a road leaves from and arrives at. A junction with right turns only counts as two, one for each side of its main road */ public int[] A0, A1, B0, B1; public int Tail(int e, int dir) => dir == 0 ? A0[e] : B1[e]; public int Head_(int e, int dir) => dir == 0 ? B0[e] : A1[e]; public float[] /* basic wait at the end in the evening; D0 and D1 are the morning */ E0, E1; public float[] Len, T0, T1; /* metres of detour to a door across the road */ public float[] Around; public bool[] OneWay, Bus, Walk, Path; public Vector2[] Mid; public float[] Free, Link, D0, D1, Tr0, Tr1, CapA0, CapA1, CapP0, CapP1, P0, P1, Search; public float[][][] Wave; public float[][] Pass; public float Share; public bool[] Fast; public int[] Rank; public Vector2[] At_; public bool Fresh; public bool[] NoTruck; /* a street of closed ground (Bases.cs): nobody from there counts in the averages, and nobody from outside parks there */ public bool[] Shut;
        public int[] LegA, LegB, NodeAt, NodeLegs, NodeId; public int TurnSize; public float[] Bays, /* the same in the daytime, when a rush-hour lane is mostly not for parking */ BaysDay, Own, Cars_, BusV; public (int id, Vector2 p, float bays)[] Lots; public TransitMap Stops; public int[][] Near; public float[][] NearFeet;
        public int[] WHead, WNext, WTo, WEdge; public byte[] WDir; public int WArcs;    // the same for people on foot, always both ways
        public int[] Head, Next, To, From, ArcEdge /* -1 joins the end of one road to the start of another, inside a junction whose lanes were set by hand */; public byte[] ArcDir; public int Arcs; public Ways There;     // outgoing arcs
        public float[][] Work, JobsW; public float[] Shop, Park, Goods, Res;
        public List<(int id, int n, byte wealth, bool home, float shop, float park, float seat)>[] Blds; public int[] Dist, HoodNode; public int H; public float[] HoodWas; public Vector2[] HoodPos; public Dictionary<int, int> HoodAt; public float[] Kids, Seat, Fill, HasCar, CarN, HomeN; public List<int> Exits = new(); public float OutJobs; public int Seed; public float[] BalPrev;
    }
    readonly Dictionary<int, float> _balance = new(), _fill = new();
    const int Waves = 10, Haulers = 8; /// <summary>How many drivers think again in one count. Were it many, they would all leave a full road for the quiet one beside it and be back the next time, and road times would jump. Right after roads were built or torn down more do, so new ways fill up soon. Steady: always this share (tests).</summary>
    const float Rethink = 0.2f, Rethought = 0.45f; public static float Steady; int _mixRoads = -1; float _mix = Rethink;
    float Mixing(bool fresh) { bool built = _mixRoads >= 0 && _mixRoads != RoadsVersion; _mixRoads = RoadsVersion; if (fresh) { _mix = Rethought / 0.8f; return 1; } _mix = built ? Rethought : Math.Max(Rethink, _mix * 0.8f); return Steady > 0 ? Steady : _mix; }
    /// <summary>How much longer a road takes when it is this full. Hardly at all up to half its capacity, 1.9 times at capacity, then a queue that grows with every extra car.</summary>
    public static float Delay_(float load) => load < 1.15f ? 1 + 0.9f * load * load * load * load : 2.574f + (load - 1.15f) * 5.475f;
    /// <summary>How much a job pulls at someone who lives this many seconds away.</summary>
    static float Pull(float t) => MathF.Exp(-t / 210f) + 0.025f * MathF.Exp(-t / 1100f);
    /// <summary>People judge routes differently: about 7% either way, always the same for one home and one road.</summary>
    static readonly float[] Taste = MakeTaste(); static float[] MakeTaste() { var r = new Random(4711); var t = new float[4096]; for (int i = 0; i < t.Length; i++) { double u = Math.Sqrt(-2 * Math.Log(1 - r.NextDouble())) * Math.Cos(6.2832 * r.NextDouble()); t[i] = (float)Math.Exp(Math.Clamp(u, -2.2, 2.2) * 0.075); } return t; }
    static float TasteOf(int who, int road) => Taste[(int)(((uint)who * 2654435761u + (uint)road * 40503u) >> 7) & 4095];

    /// <summary>After each count of a very big city the computer rests for twice as long as it took, or at the higher speeds one would follow the other without end. Whoever builds a road waits for nothing.</summary>
    /* for tests: one count right after the other */ public static bool NoRest; long _restTill; bool Resting => !NoRest && _restTill > System.Environment.TickCount64 && Net.Edges.Count >= BigFrom && _trafficRoads == RoadsVersion;
    void AfterRest() { if (!_trafficQueued || _traffic != null || _snapping != null || _arriving.Count > 0 || Resting) return; _trafficQueued = false; StartTraffic(); }
    public void StartTraffic()
    {
        if (HostCounts()) return; if (_traffic != null || _snapping != null || _arriving.Count > 0 || Resting) { _trafficQueued = true; return; }
        if (Net.Edges.Count == 0) return;
        UpdateHoods(); _trafficRoads = RoadsVersion; Clocked("snap closed", MarkClosed); if (Net.Edges.Count >= BigFrom && !SnapAtOnce && !_wholeDay) { _snapping = Snapping().GetEnumerator(); _snapFor = (RoadsVersion, HoodVersion); return; } Snap s = null; Clocked("snap", () => s = TakeSnap()); Count(s);
    }
    /// <summary>For tests: the copy of a very big city for the count in one frame, as up to 7.3.</summary>
    public static bool SnapAtOnce; bool _wholeDay; IEnumerator<Snap> _snapping; (int roads, int hoods) _snapFor;
    /// <summary>A very big city is copied a piece a frame. When roads or neighborhoods change in the middle, the copy starts over.</summary>
    void Snapped()
    {
        if (_snapFor != (RoadsVersion, HoodVersion)) { _snapping = null; StartTraffic(); return; } bool more = false; Clocked("snap piece", () => more = _snapping.MoveNext()); if (!more) { _snapping = null; return; } if (_snapping.Current is not { } s) return; _snapping = null; Count(s);
    }
    Snap TakeSnap() { foreach (var s in Snapping()) if (s != null) return s; return null; }
    void Count(Snap s)
    {
        _traffic = Task.Run(() => { var sw = System.Diagnostics.Stopwatch.StartNew(); if (s.Stops.Count > 0) Clocked("count near stops", () => FindStops(s)); if (s.Last != null) Clocked("count after an edit", () => Outlive(s, s.Last)); s.Last = null; var r = Assign(s); Clocked("count rounds", () => AsSent(r)); r.Millis = sw.Elapsed.TotalMilliseconds; return r; });
    }

    /// <summary>All sampled trips that use a road.</summary>
    public IEnumerable<Trip> TripsOn(int edge)
    {
        foreach (var m in new[] { Traffic.CarTrips, Traffic.WalkTrips, Traffic.BusTrips }) if (m.TryGetValue(edge, out var l)) foreach (var t in l) yield return t;
    }

    /// <summary>For tests and loading: run one assignment to completion.</summary>
    public void TrafficNow() { while (_arriving.Count > 0) PumpTraffic(); _restTill = 0; StartTraffic(); while (_snapping != null) Snapped(); _traffic?.Wait(); do PumpTraffic(); while (_arriving.Count > 0); }

    internal void PumpTraffic()
    {
        if (_snapping != null) { Snapped(); return; } if (_arriving.Count > 0) { _arriving.Dequeue()(); return; } if (_sent != null) HostCounts();
        if (_traffic == null || !_traffic.IsCompleted) return;
        var t = _traffic; _traffic = null;
        if (t.IsFaulted) { Counted = true; GD.PushError(t.Exception?.InnerException?.ToString()); return; }
        var r = t.Result; _restTill = System.Environment.TickCount64 + (long)Math.Min(r.Millis * 2, 60000);
        for (int i = 0; i < r.EdgeId.Length; i++)
        {
            if (!Net.Edges.TryGetValue(r.EdgeId[i], out var e)) continue;
            for (int c = 0; c < 6; c++) e.Why[c] = r.Why[c][i]; e.ParkSearch = r.Search[i]; e.ParkDay = r.ParkDay[i]; e.ParkNight = r.ParkNight[i];
            e.Cars[0] = r.Cars0[i]; e.Cars[1] = r.Cars1[i]; e.Trucks[0] = r.Trucks0[i]; e.Trucks[1] = r.Trucks1[i];
            e.Walkers[0] = r.Walk0[i]; e.Walkers[1] = r.Walk1[i]; e.CommuteMin = r.Commute[i]; e.FreightMin = r.Freight[i];
            e.Customers = 1 - MathF.Exp(-(e.TotalCars * 0.0011f + (e.Walkers[0] + e.Walkers[1]) * 0.0030f + e.BusRiders * 0.002f));
            e.Time[0] = r.Waits[i * 2]; e.Time[1] = r.Waits[i * 2 + 1];
            // The matching of skills sets how many are out of work in the city; how many jobs a street can reach sets where they live.
            float hu = e.Hood == null || e.Hood.Labour < 1 ? Unemployment : e.Hood.Unemployed / e.Hood.Labour; e.Jobless = r.Jobless[i] < 0 ? hu : Math.Clamp(hu + (r.Jobless[i] - r.JoblessAvg) * 0.35f, 0, 0.9f); e.JobsNear = r.JobsNear[i];
        }
        for (int i = 0; i < r.NodeId.Length; i++) if (Net.Nodes.TryGetValue(r.NodeId[i], out var n) && n.Legs.Length == r.NodeLegs[i]) { int k2 = r.NodeLegs[i] * r.NodeLegs[i]; if (n.Turn.Length != k2) n.Turn = new float[k2]; Array.Copy(r.Turn, r.NodeAt[i], n.Turn, 0, k2); }
        LotUse.Clear(); for (int i = 0; i < r.LotId.Length; i++) LotUse[r.LotId[i]] = (r.LotDay[i], r.LotNight[i]); _arriving.Enqueue(() => Clocked("retime", Retime)); _arriving.Enqueue(() => Clocked("red am", () => _redA = RedWaits(Junctions.Am + 0.5f))); _arriving.Enqueue(() => Clocked("red pm", () => _redP = RedWaits(Junctions.Pm + 0.5f))); /* for the next count, a frame each */ _arriving.Enqueue(() => Clocked("stops", () => LoadStops(r))); _arriving.Enqueue(() => Clocked("hoods of traffic", () => Arrived(r))); _arriving.Enqueue(() => { if (_trafficQueued) { _trafficQueued = false; Clocked("next traffic", StartTraffic); } });
    }
    void Arrived(TrafficResult r)
    {
        Traffic = r; Counted = true; foreach (var h in Hoods) if (r.HoodAt.TryGetValue(h.Id, out int hi) && hi < r.HoodExit.Length) { h.Exit = r.HoodExit[hi]; if (r.HoodMode != null && hi * 8 + 7 < r.HoodMode.Length) { int q = hi * 8; h.SearchMin = r.HoodMode[q + 6] > 1 ? r.HoodMode[q + 7] / r.HoodMode[q + 6] / 60 : 0; float all = r.HoodMode[q] + r.HoodMode[q + 1] + r.HoodMode[q + 2]; if (all > 0.5f) { h.OnFoot = r.HoodMode[q] / all; h.Riding = r.HoodMode[q + 1] / all; h.Driving = r.HoodMode[q + 2] / all; } float both = r.HoodMode[q + 3]; h.RideMin = both > 1 ? r.HoodMode[q + 4] / both / 60 : 0; h.DriveMin = both > 1 ? r.HoodMode[q + 5] / both / 60 : 0; } } TrafficUpdated?.Invoke();
    }

    /// <summary>The copy of the city that a count works from, in pieces of a few milliseconds: null after each, the copy itself after the last.</summary>
    IEnumerable<Snap> Snapping()
    {
        var edges = Net.Edges.Values.ToArray(); int m = edges.Length; var nodes = Net.Nodes.Values.ToArray();
        for (int i = 0; i < nodes.Length; i++) nodes[i].Index = i;
        var twin = new Dictionary<int, int>(); int all = nodes.Length; foreach (var n in nodes) if (n.Control == NodeControl.RightOnly) { if (n.Exits.Length == 0) twin[n.Index] = all++; }
        // Where lanes were set by hand, every road has a place of its own to arrive at and one to leave from, and only what is allowed lies between.
        var hand = new Dictionary<int, int>(); int joins = 0; foreach (var n in nodes) if (n.Exits.Length > 0) { hand[n.Index] = all; int k = n.Legs.Length; all += k * 2; joins += k * (k - 1); }
        int At(RoadNode n, RoadEdge e, bool atStart, bool leaving) => hand.TryGetValue(n.Index, out int own) ? own + Math.Max(0, Array.FindIndex(n.Legs, l => l.E == e && l.AtStart == atStart)) * 2 + (leaving ? 1 : 0) : n.Half(e, atStart, leaving) == 1 && twin.TryGetValue(n.Index, out int q) ? q : n.Index;
        ToScale(); var s = new Snap
        {
            Nodes = all, Edges = m, A = new int[m], B = new int[m], A0 = new int[m], A1 = new int[m], B0 = new int[m], B1 = new int[m], Id = new int[m], Around = new float[m], Len = new float[m], T0 = new float[m], T1 = new float[m], P0 = new float[m], P1 = new float[m], CapA0 = new float[m], CapA1 = new float[m], CapP0 = new float[m], CapP1 = new float[m], Search = new float[m], NoTruck = new bool[m], Shut = new bool[m], LegA = new int[m], LegB = new int[m], Bays = new float[m], BaysDay = new float[m], Own = new float[m], Cars_ = new float[m], BusV = new float[m], NodeAt = new int[all], NodeLegs = new int[all], NodeId = nodes.Select(n => n.Id).ToArray(), OneWay = new bool[m], Bus = new bool[m], Walk = new bool[m], Path = new bool[m], WHead = new int[all], WNext = new int[m * 2], WTo = new int[m * 2], WEdge = new int[m * 2], WDir = new byte[m * 2], Mid = new Vector2[m],
            Work = new[] { null, new float[m], new float[m], new float[m] }, JobsW = new[] { null, new float[m], new float[m], new float[m] }, Shop = new float[m], Park = new float[m], Goods = new float[m], Res = new float[m],
            Blds = new List<(int, int, byte, bool, float, float, float)>[m], Dist = new int[m], Kids = new float[m], HasCar = new float[m * 4], CarN = new float[m * 4], HomeN = new float[m * 4], Seat = new float[m], Fill = new float[m * 4], Head = new int[all], Next = new int[m * 2 + joins], To = new int[m * 2 + joins], From = new int[m * 2 + joins], ArcEdge = new int[m * 2 + joins], ArcDir = new byte[m * 2 + joins], OutJobs = OutsideJobs(), Seed = (int)(Day * Beats) * 31 + 7, Roads = RoadsVersion, Paper = _desks, BalPrev = new float[m * 4], Free = new float[m], Link = new float[m], D0 = new float[m], D1 = new float[m], E0 = new float[m], E1 = new float[m], Tr0 = new float[m], Tr1 = new float[m], Wave = new float[6][][]
        };
        yield return null;
        // What every arm of every junction can take in the morning and in the evening, with the traffic there was last time.
        var index = new Dictionary<int, int>(m); for (int i = 0; i < m; i++) index[edges[i].Id] = i; var armA = new float[m * 2]; var armP = new float[m * 2]; Array.Fill(armA, 1e6f); Array.Fill(armP, 1e6f);
        for (int i = 0; i < nodes.Length; i++) { int k = nodes[i].Legs.Length; s.NodeAt[i] = s.TurnSize; s.NodeLegs[i] = k; s.TurnSize += k * k; }
        Fast.InParts(nodes.Length, (_, first, end) => { float[] qa = new float[16], qp = new float[16], ca = new float[16], cp = new float[16]; RoadEdge.AtHour = 1; /* both are rush hours */ for (int i = first; i < end; i++)
        {
            var n = nodes[i]; int k = Math.Min(16, n.Legs.Length); if (k == 0 || n.Legs.Length > 16) continue;
            for (int j = 0; j < k; j++) { var l = n.Legs[j]; qa[j] = l.CanArrive ? Junctions.Flow(l.E, l.Way, Junctions.Am + 0.5f) : 0; qp[j] = l.CanArrive ? Junctions.Flow(l.E, l.Way, Junctions.Pm + 0.5f) : 0; }
            Junctions.Capacity(n, qa, ca, true); Junctions.Capacity(n, qp, cp, true); for (int j = 0; j < k; j++) if (n.Legs[j].CanArrive) { float open = 1 - 0.8f * n.Legs[j].E.Blocked[n.Legs[j].Way]; int me = index[n.Legs[j].E.Id] * 2 + n.Legs[j].Way; armA[me] = ca[j] * open; armP[me] = cp[j] * open; }
        } RoadEdge.AtHour = 0; }); yield return null;
        foreach (var (real, q) in twin) { s.NodeAt[q] = s.NodeAt[real]; s.NodeLegs[q] = s.NodeLegs[real]; } foreach (var (real, q) in hand) for (int g = 0; g < s.NodeLegs[real] * 2; g++) { s.NodeAt[q + g] = s.NodeAt[real]; s.NodeLegs[q + g] = s.NodeLegs[real]; }
        Array.Fill(s.Head, -1); Array.Fill(s.WHead, -1);
        // At lights people wait as long as their red lasts, less where a green wave brings them (GreenWaves.cs), and lose a moment braking and starting again.
        var redA = OldWaves ? null : _redA ?? RedWaits(Junctions.Am + 0.5f); var redP = OldWaves ? null : _redP ?? RedWaits(Junctions.Pm + 0.5f); _redA = _redP = null; yield return null;
        float Delay(RoadNode n, RoadEdge e, bool eve) { if (n.Shape is JunctionShape.Through or JunctionShape.Bend) return 0; if (n.Control == NodeControl.Signals) { if (OldWaves || !(eve ? redP : redA).TryGetValue(n, out var red)) return 9; int me = Array.FindIndex(n.Legs, l => l.E == e && l.CanArrive); return me < 0 || red.Length != n.Legs.Length /* built on since */ ? 9 : 2 + 0.6f * red[me]; /* so that the average light costs the nine seconds it always did: trips get no longer, only different */ } if (n.Control == NodeControl.AllStop) return 6; if (n.Control == NodeControl.RightOnly) { int me = Array.FindIndex(n.Legs, l => l.E == e); return me == n.MainA || me == n.MainB ? 0 : e.T.Merges ? 1 : 4; } if (n.Control == NodeControl.Stop) foreach (var l in n.Legs) if (l.E == e) return l.Stop ? 5 : 1; return 1; }
        Fast.InParts(m, (_, first, end) => { for (int i = first; i < end; i++)
        {
            var e = edges[i]; s.Id[i] = e.Id; s.A[i] = e.A.Index; s.B[i] = e.B.Index; s.A0[i] = At(e.A, e, true, true); s.A1[i] = At(e.A, e, true, false); s.B0[i] = At(e.B, e, false, false); s.B1[i] = At(e.B, e, false, true); s.Len[i] = e.Length; s.D0[i] = Delay(e.B, e, false); s.D1[i] = Delay(e.A, e, false); s.E0[i] = Delay(e.B, e, true); s.E1[i] = Delay(e.A, e, true); s.Around[i] = Crossing(e); s.Free[i] = e.FreeTime * (1 + 0.35f * e.Wear) + Pushed(e).car * e.Cross.Length + (e.ShutFor > 0 ? OutDelay : 0); /* red while people cross */ s.Link[i] = Junctions.Sat * (e.T.Kind == RoadKind.Street ? 0.6f : 1) * Math.Max(1, e.MostLanes(0)) * (e.Crash > 0 ? 0.45f : 1) * (1 - Pushed(e).red) * (e.ShutFor > 0 ? OutShare : 1); s.CapA0[i] = armA[i * 2]; s.CapP0[i] = armP[i * 2]; s.CapA1[i] = armA[i * 2 + 1]; s.CapP1[i] = armP[i * 2 + 1]; if (e.B.Legs.Length < 3) s.CapA0[i] = s.CapP0[i] = 1e6f; if (e.A.Legs.Length < 3) s.CapA1[i] = s.CapP1[i] = 1e6f; if (Junctions.OffFreeway(e)) { float lets = Junctions.Entry(e); s.CapA0[i] = Math.Min(s.CapA0[i], lets); s.CapP0[i] = Math.Min(s.CapP0[i], lets); } /* the wait to get into a ramp (City.Exiting) counts for those who take it, not for everybody on the freeway */
            s.Search[i] = e.ParkSearch; s.NoTruck[i] = e.Has(RoadOpt.NoTrucks); s.Shut[i] = e.Closed; s.LegA[i] = Array.FindIndex(e.A.Legs, l => l.E == e && l.AtStart); s.LegB[i] = Array.FindIndex(e.B.Legs, l => l.E == e && !l.AtStart); s.BusV[i] = e.Has(RoadOpt.BusLane) ? 1 : 0; s.Tr0[i] = e.Trucks[0] * 2; s.Tr1[i] = e.Trucks[1] * 2;
            s.OneWay[i] = e.T.OneWay; s.Walk[i] = e.T.HasWalk; s.Path[i] = e.T.IsPath; s.Mid[i] = e.C.At(e.Length / 2); s.Dist[i] = e.Hood?.Index ?? 0; s.Blds[i] = new();
        } }); yield return null;
        for (int i = 0; i < m; i++)
        {
            var e = edges[i];
            if (!e.T.IsPath) { Arc(s.A0[i], s.B0[i], i, 0); if (!e.T.OneWay) Arc(s.B1[i], s.A1[i], i, 1); }
            if (e.T.HasWalk) { Foot(e.A.Index, e.B.Index, i, 0); Foot(e.B.Index, e.A.Index, i, 1); }
            for (int w = 1; w <= 3; w++) { s.BalPrev[i * 4 + w] = _balance.GetValueOrDefault(e.Id * 4 + w, 1); s.Fill[i * 4 + w] = _fill.GetValueOrDefault(e.Id * 4 + w, 1); } if (i % 30000 == 29999) yield return null;
        }
        yield return null;
        foreach (var (real, q) in hand) { var n = nodes[real]; for (int i = 0; i < n.Legs.Length; i++) for (int j = 0; j < n.Legs.Length; j++) if (n.Legs[i].CanArrive && n.Legs[j].CanLeave && n.May(i, j)) Arc(q + i * 2, q + j * 2 + 1, -1, 0); }
        // Bring over what each wave drove last time. Roads built since start out empty.
        s.Share = Math.Clamp(ThroughShare, 0, 1); s.Pass = new[] { new float[m], new float[m] }; s.Fast = edges.Select(e => e.T.Fast).ToArray(); s.Rank = edges.Select(e => e.T.Rank).ToArray(); s.At_ = nodes.Select(n => n.P).ToArray(); if (Traffic.Pass != null) for (int k = 0; k < Traffic.EdgeId.Length; k++) if (index.TryGetValue(Traffic.EdgeId[k], out int i)) { s.Pass[0][i] = Traffic.Pass[0][k]; s.Pass[1][i] = Traffic.Pass[1][k]; }
        yield return null; s.Fresh = Traffic.Wave == null; s.Mix = Mixing(s.Fresh); for (int c = 0; c < 6; c++) { s.Wave[c] = new float[Waves][]; for (int b = 0; b < Waves; b++) s.Wave[c][b] = new float[m]; }
        if (!s.Fresh) { var was = Traffic; var now = new int[was.EdgeId.Length]; for (int k = 0; k < now.Length; k++) now[k] = index.TryGetValue(was.EdgeId[k], out int i) ? i : -1; Parallel.For(0, 6 * Waves, q => { var from = was.Wave[q / Waves][q % Waves]; var to = s.Wave[q / Waves][q % Waves]; for (int k = 0; k < now.Length; k++) if (now[k] >= 0) to[now[k]] = from[k]; }); }
        void Arc(int a, int b, int e, byte d) { int k = s.Arcs++; s.To[k] = b; s.From[k] = a; s.ArcEdge[k] = e; s.ArcDir[k] = d; s.Next[k] = s.Head[a]; s.Head[a] = k; }
        void Foot(int a, int b, int e, byte d) { int k = s.WArcs++; s.WTo[k] = b; s.WEdge[k] = e; s.WDir[k] = d; s.WNext[k] = s.WHead[a]; s.WHead[a] = k; }
        yield return null; s.H = Math.Max(1, Hoods.Count); s.HoodPos = Hoods.Select(h => h.Center).ToArray(); if (Traffic.HoodTime != null) { int n0 = Traffic.HoodAt.Count; s.HoodWas = new float[s.H * s.H]; var at0 = Hoods.Select(h => Traffic.HoodAt.TryGetValue(h.Id, out int k) ? k : -1).ToArray(); for (int i = 0; i < Hoods.Count; i++) for (int j = 0; j < Hoods.Count; j++) if (at0[i] >= 0 && at0[j] >= 0) s.HoodWas[i * s.H + j] = Traffic.HoodTime[at0[i] * n0 + at0[j]]; } s.HoodAt = Hoods.ToDictionary(h => h.Id, h => h.Index); s.HoodNode = Hoods.Select(h => { var mid = h.Edges.MinBy(e => (e.T.IsPath ? 1e9f : hand.ContainsKey(e.B.Index) ? 1e8f : 0) + e.C.At(e.Length / 2).DistanceSquaredTo(h.Center)); return hand.ContainsKey(mid.B.Index) && index.TryGetValue(mid.Id, out int me) ? s.B0[me] : mid.B.Index; }).ToArray();
        foreach (var n in nodes) if (n.Outside && n.Legs.Length > 0) s.Exits.Add(n.Index);
        s.Areas = SnapAreas(s.Exits.Select(x => nodes[x]));
        yield return null;
        // What takes long for each building is worked out side by side, then added up in the same order as ever.
        var drives = new float[m]; var all_ = Buildings.Values.ToArray(); var on = new int[all_.Length]; var known = new (float cars, float kids, float own, float jobless)[all_.Length]; Fast.InParts(all_.Length, (_, first, end) => { for (int k = first; k < end; k++) { var b = all_[k]; on[k] = -1; if (b.Base && b.Edge?.Closed != true || b.State != BuildState.Active || b.Edge == null || !index.TryGetValue(b.Edge.Id, out int i)) continue; on[k] = i; float kids = 0; if (b.IsHome) for (int lv = 0; lv < 3; lv++) kids += Pupils(b, lv) * b.Schooled[lv]; known[k] = (b.IsHome ? CarsPerHome(b) : 0, kids, OwnBays(b), b.IsHome && HoodOf(b) is { Labour: > 1 } hd ? hd.Unemployed / hd.Labour : 0); } });
        for (int nr = 0; nr < all_.Length; nr++)
        {
            if (nr % 50000 == 0) yield return null; int i = on[nr]; if (i < 0) continue; var b = all_[nr]; int c = b.Count;
            float shop = 0, park = 0, seat = 0, share = WorkShare;
            if (b.IsHome) { s.Work[b.Wealth][i] += c * share * (1 - known[nr].jobless); // people out of work do not commute
                { float homes = b.Homes * b.Occupancy, cars = homes * known[nr].cars; s.Cars_[i] += cars; s.CarN[i * 4] += cars; s.CarN[i * 4 + b.Wealth] += cars; s.HasCar[i * 4] += c * share; s.HasCar[i * 4 + b.Wealth] += c * share; s.HomeN[i * 4] += homes; } s.Res[i] += c; s.Kids[i] += known[nr].kids; }
            else
            {
                for (int w = 1; w <= 3; w++) s.JobsW[w][i] += c * JobShare(b, w); if (b.Civic?.Students > 0) { seat = Math.Max(1, b.Users); s.Seat[i] += seat; }
                if (b.Civic == null && b.Dev <= Dev.CS3) shop = c; else if (b.Civic != null) park = (b.Civic.Park + b.Civic.Culture) * 60;
                s.Shop[i] += shop; s.Park[i] += park; if (b.Base) { } else if (b.Dev is Dev.ID or Dev.IM or Dev.IHT or Dev.IR && b.Civic == null) s.Goods[i] += c * (b.Dev == Dev.ID ? 0.24f : 0.10f); else if (shop > 0) s.Goods[i] += c * 0.02f; // loads a day for each job, out and in
            }
            float own = known[nr].own; s.Own[i] += own; if (own >= 1) drives[i] += Math.Min(b.Width, 2 * DriveRoom(b.Edge, b)); if (c > 0 || park > 0) s.Blds[i].Add((b.Id, c, (byte)b.Wealth, b.IsHome, shop, park, seat));
        }
        yield return null; Fast.InParts(m, (_, first, end) => { for (int i = first; i < end; i++) { edges[i].Drives = drives[i]; s.Bays[i] = s.Shut[i] ? 0 : KerbBays(edges[i]); s.BaysDay[i] = s.Bays[i] * (edges[i].Flex ? RushLane.ByDay : 1); } });
        // How likely a trip finds a car free at home: cars against workers, by income.
        for (int i = 0; i < m * 4; i++) s.HasCar[i] = CarFree(s.CarN[i], s.HasCar[i]);
        yield return null; s.Lots = Civics.Where(b => b.Civic?.Bays > 0 && !b.Base && b.State == BuildState.Active).Select(b => (b.Id, b.Center, (float)b.Civic.Bays)).ToArray(); Clocked("snap stops", () => s.Stops = BuildStops(index));
        if (Traffic.Notes is WaveNote[] had && Traffic.Roads == RoadsVersion && !s.Fresh && Traffic.EdgeId.AsSpan().SequenceEqual(s.Id) && Traffic.NodeId.AsSpan().SequenceEqual(s.NodeId) && Traffic.NodeLegs.AsSpan().SequenceEqual(s.NodeLegs) && Traffic.Turn.Length == s.TurnSize && Traffic.StopId.AsSpan().SequenceEqual(s.Stops.Id)) { s.Was = had; s.FirstWave = Traffic.NextWave; s.WasCommute = Traffic.Commute; s.WasJobless = Traffic.Jobless; s.WasNear = Traffic.JobsNear; }
        s.Last = Traffic; yield return s;
    }
    /// <summary>The stops people can walk to from each road: the nearest one of each line.</summary>
    static void FindStops(Snap s)
    {
        s.Near = new int[s.Edges][]; s.NearFeet = new float[s.Edges][]; Parallel.For(0, s.Edges, i =>
        {
            var l = new List<(int j, float d)>(); for (int j = 0; j < s.Stops.Count; j++) { float d = s.Stops.At[j].DistanceTo(s.Mid[i]) * Winding + s.Stops.Around[j]; if (d < s.Stops.Reach[j]) l.Add((j, d)); }
            l.Sort((a, b) => a.d.CompareTo(b.d)); { var lines = new HashSet<int>(); l.RemoveAll(x => !lines.Add(s.Stops.LineOf[x.j])); if (l.Count > 6) l.RemoveRange(6, l.Count - 6); } /* the nearest stop of every line that comes by */ s.Near[i] = l.Select(x => x.j).ToArray(); s.NearFeet[i] = l.Select(x => x.d).ToArray();
        });
    }

    sealed class Tree
    {
        public readonly float[] T, D; public readonly int[] Pred, Order; public int Count; readonly Heap _q = new(); readonly bool[] _done;
        public Tree(int n) { T = new float[n]; D = new float[n]; Pred = new int[n]; Order = new int[n]; _done = new bool[n]; }
        public void Clear() { Array.Fill(T, float.MaxValue); Array.Fill(Pred, -1); Array.Clear(_done); Count = 0; _q.Clear(); }
        public void Seed(int n, float t, float d) { if (t < T[n]) { T[n] = t; D[n] = d; Pred[n] = -1; _q.Enqueue(n, t); } }
        /// <summary>Walking distances from the seeds, up to a limit nobody walks beyond.</summary>
        public void RunFoot(Snap s, float limit)
        {
            while (_q.TryDequeue(out int u, out _))
            {
                if (_done[u]) continue; _done[u] = true; Order[Count++] = u; if (T[u] > limit) continue;
                for (int a = s.WHead[u]; a >= 0; a = s.WNext[a]) { int v = s.WTo[a]; if (_done[v]) continue; float t = T[u] + s.Len[s.WEdge[a]]; if (t < T[v]) { T[v] = D[v] = t; Pred[v] = a; _q.Enqueue(v, t); } }
            }
        }
        public void Run(Snap s, Ways ways, int who, float[] t0, float[] t1, bool truck = false)
        {
            var first = ways.First; var arcs = ways.All; var T = this.T; var done = _done; uint me = (uint)who * 2654435761u; var taste = Taste;
            while (_q.TryDequeue(out int u, out _))
            {
                if (done[u]) continue; done[u] = true; Order[Count++] = u; float tu = T[u];
                for (int k = first[u], end = first[u + 1]; k < end; k++)
                {
                    ref readonly var w = ref arcs[k]; int v = w.To; if (done[v]) continue; int e = w.Road; if (e < 0) { if (tu < T[v]) { T[v] = tu; D[v] = D[u]; Pred[v] = w.Arc; _q.Enqueue(v, tu); } continue; } float t = tu + (w.Dir == 0 ? t0[e] : t1[e]) * (who == 0 ? 1 : taste[(int)((me + w.Key) >> 7) & 4095]); if (truck && s.NoTruck[e]) t = tu + (w.Dir == 0 ? t0[e] : t1[e]) * (who == 0 ? 1 : taste[(int)((me + w.Key) >> 7) & 4095]) * 8;
                    if (t < T[v]) { T[v] = t; D[v] = D[u] + s.Len[e]; Pred[v] = w.Arc; _q.Enqueue(v, t); }
                }
            }
        }
    }
    /// <summary>The arcs that lead away from each junction, side by side in memory. Key is what a road adds to the taste of whoever drives there (TasteOf).</summary>
    readonly record struct Way_(int To, int Road, int Arc, int Dir, uint Key);
    sealed class Ways
    {
        public readonly int[] First; public readonly Way_[] All;
        public Ways(Snap s, int[] head, int[] next, int[] to) { First = new int[s.Nodes + 1]; All = new Way_[s.Arcs]; int k = 0; for (int n = 0; n < s.Nodes; n++) { First[n] = k; for (int a = head[n]; a >= 0; a = next[a]) { int e = s.ArcEdge[a]; All[k++] = new(to[a], e, a, s.ArcDir[a], e < 0 ? 0 : (uint)s.Id[e] * 40503u); } } First[s.Nodes] = k; }
    }
    /// <summary>What waits for its turn, the soonest first. The same steps as .NET's own queue, so that equal times come out in the same order, but without its detours.</summary>
    sealed class Heap
    {
        (float t, int n)[] _a = new (float, int)[256]; int _count; public void Clear() => _count = 0;
        public void Enqueue(int n, float t)
        {
            if (_count == _a.Length) Array.Resize(ref _a, _count * 2); var a = _a; int i = _count++; while (i > 0) { int p = i - 1 >> 2; if (!(t < a[p].t)) break; a[i] = a[p]; i = p; } a[i] = (t, n);
        }
        public bool TryDequeue(out int n, out float t)
        {
            if (_count == 0) { n = 0; t = 0; return false; } var a = _a; (t, n) = a[0]; int size = --_count; if (size == 0) return true; var x = a[size]; int i = 0;
            for (int c; (c = i * 4 + 1) < size;) { int best = c, end = Math.Min(c + 4, size); float bt = a[c].t; for (int k = c + 1; k < end; k++) if (a[k].t < bt) { bt = a[k].t; best = k; } if (x.t <= bt) break; a[i] = a[best]; i = best; } a[i] = x; return true;
        }
    }

    TrafficResult Assign(Snap s)
    {
        s.Stops.Solve(); int m = s.Edges, S = s.Stops.Count; var r = new TrafficResult { EdgeId = s.Id, Commute = new float[m], Freight = new float[m], Jobless = new float[m], JobsNear = new float[m], NodeId = s.NodeId, NodeAt = s.NodeAt, NodeLegs = s.NodeLegs, StopId = s.Stops.Id, Roads = s.Roads, LotId = s.Lots.Select(l => l.id).ToArray() }; Array.Fill(r.Jobless, -1);
        // Reverse adjacency gives paths towards an origin, needed because of one-way roads.
        var rHead = new int[s.Nodes]; Array.Fill(rHead, -1); var rNext = new int[s.Arcs]; var rTo = new int[s.Arcs];
        for (int a = 0; a < s.Arcs; a++) { int from = s.From[a], to = s.To[a]; rTo[a] = from; rNext[a] = rHead[to]; rHead[to] = a; } var there = s.There = new Ways(s, s.Head, s.Next, s.To); var home = new Ways(s, rHead, rNext, rTo);
        var dests = Enumerable.Range(0, m).Where(i => s.JobsW[1][i] + s.JobsW[2][i] + s.JobsW[3][i] > 0.5f || s.Shop[i] > 0 || s.Park[i] > 0 || s.Seat[i] > 0).ToArray();
        var origins = Enumerable.Range(0, m).Where(i => s.Res[i] > 0.5f).ToArray();
        int threads = Math.Clamp(System.Environment.ProcessorCount / 3, 1, 8); var parts = new Part[threads]; bool big = m >= BigFrom; /* BigCount.cs */ long since = System.Diagnostics.Stopwatch.GetTimestamp(); void Took(string what) { Timed?.Invoke("count " + what, System.Diagnostics.Stopwatch.GetElapsedTime(since).TotalMilliseconds); since = System.Diagnostics.Stopwatch.GetTimestamp(); }
        float[] outShare = { 0, .55f, .37f, .08f };
        // Current total by reason and road: take one wave out, let it choose again, put it back.
        var sum = new float[6][]; for (int c = 0; c < 6; c++) { sum[c] = new float[m]; for (int b = 0; b < Waves; b++) { var w = s.Wave[c][b]; for (int i = 0; i < m; i++) sum[c][i] += w[i]; } } for (int i = 0; i < m; i++) { sum[4][i] += s.Pass[0][i]; sum[5][i] += s.Pass[1][i]; }
        float K = Junctions.Bustle; float oa = K * Junctions.Out[Junctions.Am], ha = K * Junctions.Home[Junctions.Am], xa = K * Junctions.Other[Junctions.Am], la = K * Junctions.Lorry[Junctions.Am], op = K * Junctions.Out[Junctions.Pm], hp = K * Junctions.Home[Junctions.Pm], xp = K * Junctions.Other[Junctions.Pm], lp = K * Junctions.Lorry[Junctions.Pm];
        var bus0 = new float[m]; var bus1 = new float[m];
        // Seconds along every road in the morning (T) and in the evening (P): the drive itself, then the wait at its end.
        void Times()
        {
            for (int i = 0; i < m; i++)
            {
                float a0 = sum[0][i] * oa + sum[2][i] * ha + sum[4][i] * xa + s.Tr0[i] * la, a1 = sum[1][i] * oa + sum[3][i] * ha + sum[5][i] * xa + s.Tr1[i] * la, p0 = sum[0][i] * op + sum[2][i] * hp + sum[4][i] * xp + s.Tr0[i] * lp, p1 = sum[1][i] * op + sum[3][i] * hp + sum[5][i] * xp + s.Tr1[i] * lp;
                s.T0[i] = Cost(i, a0, s.CapA0[i], s.D0[i]); s.T1[i] = Cost(i, a1, s.CapA1[i], s.D1[i]); s.P0[i] = Cost(i, p0, s.CapP0[i], s.E0[i]); s.P1[i] = Cost(i, p1, s.CapP1[i], s.E1[i]);
                // Buses stop a lot. In their own lane the traffic beside them doesn't matter.
                float free = s.Free[i] * 1.25f + 5; bus0[i] = s.BusV[i] > 0 ? free : s.T0[i] * 1.05f + s.Len[i] * 0.03f; bus1[i] = s.BusV[i] > 0 ? free : s.T1[i] * 1.05f + s.Len[i] * 0.03f;
            }
        }
        // Most look for work close by; a few put up with a long way, so a jam sends people elsewhere without emptying the roads.
        float Cost(int i, float flow, float cap, float basic) => s.Free[i] * Delay_(flow / s.Link[i]) + (cap > 9e5f ? basic : Junctions.Wait(flow / cap, cap, basic));
        r.Walk0 = new float[m]; r.Walk1 = new float[m]; r.Riders = new float[m]; var bal = new float[m * 4]; r.FlowAll = new float[s.H * s.H]; r.FlowWork = new float[s.H * s.H]; r.FlowRide = new float[s.H * s.H]; r.FlowCar = new float[s.H * s.H]; r.HoodMode = new float[s.H * 8]; r.Turn = new float[s.TurnSize]; r.RailOD = new float[S * S]; var arr = new[] { new float[m], new float[m], new float[m] }; float drove = 0, walked = 0, railed = 0;
        var waves = big ? null : Enumerable.Range(0, Waves).Select(b => origins.Where(o => (int)(((uint)s.Id[o] * 2654435761u) >> 12) % Waves == b).ToArray()).ToArray(); Took("begins"); if (big) CountBig(s, r, dests, origins.Where(o => !s.Shut[o]).ToArray() /* nobody from closed ground */, sum, Times, outShare, r.Trips, bal, arr, out drove, out walked, out railed);
        for (int wave = 0; wave < Waves && !big; wave++)
        {
        Times(); var group = waves[wave]; int wv = wave;
        Parallel.For(0, threads, new ParallelOptions { MaxDegreeOfParallelism = threads }, th =>
        {
            var p = parts[th] ??= new Part(m, s.H, s.Nodes, s.TurnSize, S); foreach (var a in p.C) Array.Clear(a); if (th >= group.Length) return; var go = p.Go; var back = p.Home; var feet = p.Feet; var wd = p.Buf[0]; var acc = p.Acc;
            var time = p.Buf[1]; var dist = p.Buf[2]; var wgt = p.Buf[3]; var carW = p.Buf[4]; var foot = p.Buf[5]; var bus = p.Buf[6]; var carO = p.Buf[7]; var ride = p.Buf[8]; var busT = p.Buf[9]; var draw = p.Buf[10]; var on = p.On; var off = p.Off;
            var rng = new Random(s.Seed * 17 + th + wv * 1009);
            for (int oi = th; oi < group.Length; oi += threads)
            {
                int o = group[oi], who = s.Id[o]; var was = (p.Car, p.Foot, p.Bus, p.Rail);
                go.Clear(); go.Seed(s.B0[o], s.T0[o] * 0.5f, s.Len[o] * 0.5f); if (!s.OneWay[o]) go.Seed(s.A1[o], s.T1[o] * 0.5f, s.Len[o] * 0.5f); go.Run(s, there, who, s.T0, s.T1);
                back.Clear(); back.Seed(s.A0[o], s.P0[o] * 0.5f, s.Len[o] * 0.5f); if (!s.OneWay[o]) back.Seed(s.B1[o], s.P1[o] * 0.5f, s.Len[o] * 0.5f); back.Run(s, home, who, s.P0, s.P1);
                feet.Clear(); feet.Seed(s.A[o], s.Len[o] * 0.5f, s.Len[o] * 0.5f); feet.Seed(s.B[o], s.Len[o] * 0.5f, s.Len[o] * 0.5f); feet.RunFoot(s, 2600);
                // Buses follow the same way as the cars.
                bool anyBus = s.Bus[o]; if (anyBus) for (int k = 0; k < go.Count; k++) { int n = go.Order[k], a = go.Pred[n]; if (a < 0) { acc[n] = 20; continue; } int e = s.ArcEdge[a]; acc[n] = acc[s.From[a]] + (e < 0 ? 0 : s.ArcDir[a] == 0 ? bus0[e] : bus1[e]); }
                bool anyRail = S > 0 && s.Near[o].Length > 0; if (anyRail) for (int j = 0; j < S; j++) { float best = 1e9f; int at = -1; for (int q = 0; q < s.Near[o].Length; q++) { int a = s.Near[o][q]; if (a == j) continue; float t = s.NearFeet[o][q] / 1.35f + s.Stops.Wait[a] + s.Stops.Time[a * S + j]; if (t < best) { best = t; at = a; } } p.Best[j] = best; p.From[j] = at; }
                foreach (int d in dests)
                {
                    wd[d] = d == o ? s.Len[d] * 0.33f + s.Around[d] : !s.Walk[d] ? 1e9f : Math.Min(1e9f, Math.Min(feet.T[s.A[d]], feet.T[s.B[d]]) + s.Len[d] * 0.5f); ride[d] = busT[d] = 1e9f;
                    if (anyRail && d != o) { var nd = s.Near[d]; for (int q = 0; q < nd.Length; q++) { float t = p.Best[nd[q]] + s.NearFeet[d][q] / 1.35f; if (t < ride[d]) { ride[d] = t; on[d] = p.From[nd[q]]; off[d] = nd[q]; } } }
                    if (s.Path[d]) { time[d] = float.MaxValue; dist[d] = 1e9f; continue; }
                    float ta = go.T[s.A0[d]] + s.T0[d] * 0.5f, tb = s.OneWay[d] ? float.MaxValue : go.T[s.B1[d]] + s.T1[d] * 0.5f;
                    if (d == o) { time[d] = 15; dist[d] = s.Len[d] * 0.33f; }
                    else if (ta <= tb) { time[d] = ta; dist[d] = go.D[s.A0[d]] + s.Len[d] * 0.5f; if (anyBus && s.Bus[d]) busT[d] = 260 + acc[s.A0[d]]; } else { time[d] = tb; dist[d] = go.D[s.B1[d]] + s.Len[d] * 0.5f; if (anyBus && s.Bus[d]) busT[d] = 260 + acc[s.B1[d]]; }
                }
                Array.Clear(carW); Array.Clear(carO); Array.Clear(foot); Array.Clear(bus);
                double comT = 0, comN = 0, idle = 0, force = 0; int od = s.Dist[o]; float near = 0; foreach (int d in dests) if (time[d] < 1e8f) { float close = MathF.Exp(-time[d] / 210f); near += (s.JobsW[1][d] + s.JobsW[2][d] + s.JobsW[3][d]) * close; draw[d] = close + 0.025f * MathF.Exp(-time[d] / 1100f) /* Pull */ + (ride[d] < 2400 ? 0.5f * Pull(ride[d] - 45) : 0); } r.JobsNear[o] = near;
                // Work, by wealth: jobs pull in proportion to how many there are and how close they are, by car or by train.
                for (int w = 1; w <= 3; w++)
                {
                    float ppl = s.Work[w][o]; if (ppl < 0.05f) continue; force += ppl; float pull = 0;
                    foreach (int d in dests) { float j = s.JobsW[w][d]; float g = j > 0 && time[d] < 1e8f ? j * s.BalPrev[d * 4 + w] * draw[d] : 0; wgt[d] = g; pull += g; }
                    int ex = -1; float te = float.MaxValue; foreach (int x in s.Exits) if (go.T[x] < te) { te = go.T[x]; ex = x; }
                    float gx = ex >= 0 && te < 1e8f ? s.OutJobs * outShare[w] * 0.5f * MathF.Exp(-(te + 60) / 420f) : 0; float all = pull + gx;
                    if (all <= 1e-6f) { idle += ppl; comT += ppl * 2400; comN += ppl; continue; }
                    foreach (int d in dests)
                    {
                        float f = ppl * wgt[d] / all; if (f <= 0) continue; p.Bal[d * 4 + w] += f; idle += f * (1 - s.Fill[d * 4 + w]); f *= s.Fill[d * 4 + w]; if (f <= 1e-6f) continue; comN += f; p.FlowW[od * s.H + s.Dist[d]] += f; p.FlowW[s.Dist[d] * s.H + od] += f;
                        Split(d, w, f, s.HasCar[o * 4 + w], out float fw, out float fb, out float fr, out float fc); How(d, fb + fr, fc); comT += fw * Math.Min(wd[d], 3000) * 0.42f + fb * busT[d] * 0.9f + fr * ride[d] * 0.8f + fc * (time[d] + 45 + s.Search[d]); foot[d] += fw; bus[d] += fb; carW[d] += fc / 1.15f; p.Arr[0][d] += fc / 1.15f; if (fr > 0) Board(d, fr);
                    }
                    if (gx > 0) { float f = ppl * gx / all / 1.15f; comT += f * (te + 240); comN += f; Load(s, p, go, ex, f, o, 0); Load(s, p, back, ex, f, o, 1); p.Car += f; }
                    if (pull > 0) Sample(w, Purpose.Work, ppl * pull / all, 1 + (ppl > 25 ? 1 : 0), pull);
                    if (gx > 0 && rng.NextDouble() < 0.5) MakeOut(w, ex, ppl * gx / all);
                }
                // Shops and parks draw everyone, mostly from nearby.
                for (int k = 0; k < 3; k++)
                {
                    float ppl = k == 2 ? s.Kids[o] : s.Res[o] * (k == 0 ? 0.42f : 0.12f), pull = 0; var src = k == 0 ? s.Shop : k == 1 ? s.Park : s.Seat; if (ppl <= 0.01f) continue;
                    // Shops where nobody finds a place to park lose out to the ones where they do.
                    foreach (int d in dests) { float g = src[d] > 0 && (time[d] < 1e8f || wd[d] < 1e8f) ? src[d] * MathF.Exp(-Math.Min(dist[d] + s.Search[d] * 1.2f, wd[d]) / (k == 0 ? 620f : k == 1 ? 480f : 560f)) : 0; wgt[d] = g; pull += g; }
                    if (pull <= 1e-5f) continue; if (k < 2) ppl *= Math.Min(1, pull / 4f);
                    foreach (int d in dests) { float f = ppl * wgt[d] / pull; if (f <= 0) continue; p.Flow[od * s.H + s.Dist[d]] += f; p.Flow[s.Dist[d] * s.H + od] += f; Split(d, k == 2 ? 1 : 2, f, k == 2 ? 0.4f : s.HasCar[o * 4], out float fw, out float fb, out float fr, out float fc, k != 2 /* a parent drives, that is no taxi */); How(d, fb + fr, fc); foot[d] += fw; bus[d] += fb; carO[d] += fc / 1.15f; if (k < 2) p.Arr[1 + k][d] += fc / 1.15f; if (fr > 0) Board(d, fr); }
                    Sample(0, k == 0 ? Purpose.Shop : k == 1 ? Purpose.Leisure : Purpose.School, ppl, k == 0 ? 2 : 1, pull);
                }
                if (force > 0.5) r.Jobless[o] = (float)(idle / force);
                r.Commute[o] = comN > 0 ? 3 + (float)(comT / comN) / 60f * 2.2f : 10;
                LoadAll(carW, p.C[0], p.C[1], p.C[2], p.C[3], true); LoadAll(carO, p.C[4], p.C[5], p.C[4], p.C[5], true); if (anyBus) LoadAll(bus, p.R0, p.R0, p.R0, p.R0, false); LoadFeet(); if (s.Shut[o]) (p.Car, p.Foot, p.Bus, p.Rail) = was;

                // Walk, ride or drive. Three things decide it: whether there is a car at home for this trip, how long each way takes from
                // door to door, and what people can afford. "own" is the share of trips that find a car. Whoever has none walks
                // further and rides if a line goes there; without one they need a lift: a quarter of an hour until it comes, and about every second one is a taxi that has to be paid (Fare).
                void How(int d, float ride, float car) { int a = od * s.H + s.Dist[d], b = s.Dist[d] * s.H + od; p.FlowR[a] += ride; p.FlowR[b] += ride; p.FlowC[a] += car; p.FlowC[b] += car; }
            void Split(int d, int wealth, float f, float own, out float walk, out float byBus, out float byRail, out float car, bool pays = true)
                {
                    Pick(d, wealth, f * own, false, out walk, out byBus, out byRail, out car); if (own < 0.999f) { Pick(d, wealth, f * (1 - own), true, out float w2, out float b2, out float r2, out float c2, pays); walk += w2; byBus += b2; byRail += r2; car += c2; }
                    var q = p.Mode; int at = od * 8; q[at + 6] += f; q[at + 7] += f * s.Search[d]; q[at] += walk; q[at + 1] += byBus + byRail; q[at + 2] += car; if (ride[d] < 5400 && time[d] < 1e8f) { q[at + 3] += f; q[at + 4] += f * ride[d]; q[at + 5] += f * (time[d] + 45 + s.Search[d]); }
                }
                void Pick(int d, int wealth, float f, bool none, out float walk, out float byBus, out float byRail, out float car, bool pays = true)
                {
                    float w = wd[d] < 2600 ? 0.94f * MathF.Exp(-MathF.Pow(wd[d] / ((wealth == 1 ? 780f : wealth == 2 ? 620f : 460f) * (none ? 1.6f : 1)), 1.7f)) : 0; byBus = byRail = car = 0;
                    if (dist[d] >= 1e8f) { walk = f; return; } // only a path leads there
                    walk = f * w; float left = f - walk; bool b = busT[d] < 4000 && dist[d] > 350, t = ride[d] < 4000 && dist[d] > 300; if (!b && !t) { car = left; return; }
                    float drive = time[d] + 45 + (none ? 900 + (pays && !OldLift ? Fare(time[d], wealth) : 0) : s.Search[d]), ub = b ? MathF.Exp((drive - busT[d]) / 600f + (wealth == 1 ? 0.17f : wealth == 2 ? -0.64f : -2.1f)) : 0, ur = t ? MathF.Exp((drive - ride[d]) / 600f + (wealth == 1 ? 0.45f : wealth == 2 ? -0.10f : -0.85f)) : 0, sum1 = 1 + ub + ur;
                    byBus = left * ub / sum1; byRail = left * ur / sum1; car = left / sum1;
                }
                // Riders walk to the stop from home; the ride itself is counted between the stops.
                void Board(int d, float f) { p.Od[on[d] * S + off[d]] += f; p.Rail += f; int e = s.Stops.Edge[on[d]]; if (e >= 0 && e != o) foot[e] += f; p.W0[d] += f * 0.3f; p.W1[d] += f * 0.3f; }

                void LoadFeet()
                {
                    // Out and home again on the same way, so both directions get the same number.
                    Array.Clear(acc); foreach (int d in dests) Go(d); if (anyRail) foreach (int a in s.Near[o]) { int e = s.Stops.Edge[a]; if (e >= 0) Go(e); }
                    void Go(int d)
                    {
                        float v = foot[d]; if (v <= 0) return; foot[d] = 0; p.Foot += v; if (d == o) { p.W0[d] += v * 0.3f; p.W1[d] += v * 0.3f; return; }
                        int n = feet.T[s.A[d]] <= feet.T[s.B[d]] ? s.A[d] : s.B[d]; if (feet.T[n] >= 1e8f) return; acc[n] += v; p.W0[d] += v * 0.6f; p.W1[d] += v * 0.6f;
                    }
                    for (int k = feet.Count - 1; k >= 0; k--)
                    {
                        int n = feet.Order[k]; float v = acc[n]; if (v <= 0) continue; int a = feet.Pred[n]; if (a < 0) { p.W0[o] += v * 0.6f; p.W1[o] += v * 0.6f; continue; }
                        int e = s.WEdge[a]; p.W0[e] += v; p.W1[e] += v; acc[s.WDir[a] == 0 ? s.A[e] : s.B[e]] += v;
                    }
                }
                Trip FootPath(int d, bool ret)
                {
                    if (d == o) { byte dd = (byte)rng.Next(2); return new Trip { Edges = new[] { s.Id[d] }, Dirs = new[] { dd } }; }
                    int n = feet.T[s.A[d]] <= feet.T[s.B[d]] ? s.A[d] : s.B[d]; if (feet.T[n] >= 1e8f) return null;
                    var es = new List<int> { s.Id[d] }; var ds = new List<byte> { (byte)(n == s.A[d] ? 0 : 1) };
                    while (feet.Pred[n] >= 0) { int a = feet.Pred[n], e = s.WEdge[a]; es.Add(s.Id[e]); ds.Add(s.WDir[a]); n = s.WDir[a] == 0 ? s.A[e] : s.B[e]; }
                    es.Add(s.Id[o]); ds.Add((byte)(n == s.B[o] ? 0 : 1));
                    if (ret) for (int i = 0; i < ds.Count; i++) ds[i] ^= 1; else { es.Reverse(); ds.Reverse(); }
                    return new Trip { Edges = es.ToArray(), Dirs = ds.ToArray() };
                }

                void LoadAll(float[] f, float[] out0, float[] out1, float[] home0, float[] home1, bool cars)
                {
                    for (int dir = 0; dir < 2; dir++)
                    {
                        var tr = dir == 0 ? go : back; var t0 = dir == 0 ? s.T0 : s.P0; var t1 = dir == 0 ? s.T1 : s.P1; var f0 = dir == 0 ? out0 : home0; var f1 = dir == 0 ? out1 : home1; Array.Clear(acc); bool any = false;
                        foreach (int d in dests)
                        {
                            float v = f[d]; if (v <= 0) continue; any = true; if (cars) p.Car += v * 0.5f; else p.Bus += v * 0.5f;
                            if (d == o) { f0[d] += v * 0.3f; (s.OneWay[d] ? f0 : f1)[d] += v * 0.3f; continue; }
                            bool viaA;
                            if (dir == 0) viaA = s.OneWay[d] || tr.T[s.A0[d]] + t0[d] * 0.5f <= tr.T[s.B1[d]] + t1[d] * 0.5f;
                            else viaA = !s.OneWay[d] && tr.T[s.A1[d]] + t1[d] * 0.5f <= tr.T[s.B0[d]] + t0[d] * 0.5f;
                            int n = dir == 0 ? viaA ? s.A0[d] : s.B1[d] : viaA ? s.A1[d] : s.B0[d]; if (tr.T[n] >= 1e8f) continue; acc[n] += v; if (cars) Turn(n, tr.Pred[n], d, viaA, v, dir);
                            // Driving away from A along the destination is A to B; coming back towards A is B to A.
                            ((dir == 0) == viaA ? f0 : f1)[d] += v * 0.6f;
                        }
                        if (!any) return;
                        for (int k = tr.Count - 1; k >= 0; k--)
                        {
                            int n = tr.Order[k]; float v = acc[n]; if (v <= 0) continue; int a = tr.Pred[n];
                            if (a < 0) { bool atB = n == (dir == 0 ? s.B0[o] : s.B1[o]); ((dir == 0) == atB ? f0 : f1)[o] += v * 0.6f; continue; }
                            int e = s.ArcEdge[a], u = dir == 0 ? s.From[a] : s.To[a]; acc[u] += v; if (e < 0) continue; (s.ArcDir[a] == 0 ? f0 : f1)[e] += v;
                            if (cars) Turn(u, tr.Pred[u], e, (s.ArcDir[a] == 0) == (dir == 0), v, dir);
                        }
                    }
                }
                // Books traffic from one arm of a junction to another. "pred" is the arc nearer home, "far" the road on the other side.
                void Turn(int n, int pred, int far, bool farAtA, float v, int dir)
                {
                    int k = s.NodeLegs[n]; if (k < 3) return; if (pred >= 0 && s.ArcEdge[pred] < 0) { n = dir == 0 ? s.From[pred] : s.To[pred]; pred = (dir == 0 ? go : back).Pred[n]; } int homeLeg; if (pred < 0) homeLeg = n == (dir == 0 ? s.B0[o] : s.B1[o]) ? s.LegB[o] : s.LegA[o]; else { int e = s.ArcEdge[pred]; bool endsAtB = (s.ArcDir[pred] == 0) == (dir == 0); homeLeg = endsAtB ? s.LegB[e] : s.LegA[e]; }
                    int farLeg = farAtA ? s.LegA[far] : s.LegB[far]; if (homeLeg < 0 || farLeg < 0) return; int i = dir == 0 ? homeLeg : farLeg, j = dir == 0 ? farLeg : homeLeg; p.Turns[s.NodeAt[n] + i * k + j] += v;
                }

                void Sample(int w, Purpose why, float ppl, int count, float pull)
                {
                    for (int c = 0; c < count; c++)
                    {
                        float u = (float)rng.NextDouble() * pull; int d = -1; foreach (int x in dests) { if (wgt[x] <= 0) continue; d = x; u -= wgt[x]; if (u <= 0) break; }
                        if (d < 0) continue; int ww = w == 0 ? 0 : w;
                        int from = PickHome(o, ww, out byte wealth), to = PickTo(d, why, ww); if (from == 0 || to == 0) continue;
                        Split(d, Math.Max((int)wealth, 1), 1, why == Purpose.School ? 0.4f : s.HasCar[o * 4 + Math.Max((int)wealth, 1)], out float fw, out float fb, out float fr, out _); double q = rng.NextDouble();
                        var mode = q < fw ? Mode.Walk : q < fw + fb ? Mode.Bus : q < fw + fb + fr ? Mode.Rail : Mode.Car; bool ret = rng.Next(2) == 0; int stop = mode == Mode.Rail ? s.Stops.Edge[on[d]] : -1; if (mode == Mode.Rail && stop < 0) continue;
                        var t = mode == Mode.Walk ? FootPath(d, ret) : mode == Mode.Rail ? FootPath(stop, ret) : Path(ret ? back : go, o, d, ret); if (t == null) continue;
                        t.From = ret ? to : from; t.To = ret ? from : to; t.Wealth = wealth; t.Mode = mode == Mode.Rail ? Mode.Walk : mode; t.Ride = mode == Mode.Rail; if (t.Ride) { t.Station = s.Stops.House[on[d]]; t.Other = s.Stops.House[off[d]]; t.Ends = !ret; } t.Purpose = why; t.Back = ret; t.Weight = ppl / count; t.Meters = mode == Mode.Walk ? wd[d] : dist[d]; t.Seconds = mode == Mode.Walk ? wd[d] / 1.35f : mode == Mode.Rail ? ride[d] : time[d];
                        p.Trips.Add(t);
                    }
                }
                void MakeOut(int w, int ex, float f)
                {
                    int from = PickHome(o, w, out byte wealth); if (from == 0) return; var es = new List<int>(); var ds = new List<byte>(); int n = ex;
                    while (go.Pred[n] >= 0) { int a = go.Pred[n]; if (s.ArcEdge[a] >= 0) { es.Add(s.Id[s.ArcEdge[a]]); ds.Add(s.ArcDir[a]); } n = s.From[a]; }
                    es.Add(s.Id[o]); ds.Add((byte)(n == s.B0[o] ? 0 : 1)); es.Reverse(); ds.Reverse();
                    p.Trips.Add(new Trip { From = from, To = 0, Wealth = wealth, Mode = Mode.Car, Purpose = Purpose.Work, Weight = f, Edges = es.ToArray(), Dirs = ds.ToArray(), Meters = go.D[ex], Seconds = go.T[ex] });
                }
                Trip Path(Tree tr, int oe, int d, bool ret)
                {
                    if (d == oe) { byte dd = (byte)(s.OneWay[d] ? 0 : rng.Next(2)); return new Trip { Edges = new[] { s.Id[d] }, Dirs = new[] { dd } }; }
                    var es = new List<int>(); var ds = new List<byte>(); bool viaA;
                    if (!ret) viaA = s.OneWay[d] || tr.T[s.A0[d]] + s.T0[d] * 0.5f <= tr.T[s.B1[d]] + s.T1[d] * 0.5f; else viaA = !s.OneWay[d] && tr.T[s.A1[d]] + s.P1[d] * 0.5f <= tr.T[s.B0[d]] + s.P0[d] * 0.5f;
                    int n = !ret ? viaA ? s.A0[d] : s.B1[d] : viaA ? s.A1[d] : s.B0[d]; if (tr.T[n] >= 1e8f) return null;
                    es.Add(s.Id[d]); ds.Add((byte)(!ret == viaA ? 0 : 1));
                    while (tr.Pred[n] >= 0) { int a = tr.Pred[n], e = s.ArcEdge[a]; if (e >= 0) { es.Add(s.Id[e]); ds.Add(s.ArcDir[a]); } n = !ret ? s.From[a] : s.To[a]; }
                    es.Add(s.Id[oe]); ds.Add((byte)(!ret ? n == s.B0[oe] ? 0 : 1 : n == s.B1[oe] ? 1 : 0));
                    // The outbound tree was walked from the far end; the homebound one already runs the right way.
                    if (!ret) { es.Reverse(); ds.Reverse(); }
                    return new Trip { Edges = es.ToArray(), Dirs = ds.ToArray() };
                }
                int PickHome(int e, int w, out byte wealth)
                {
                    float sum1 = 0; foreach (var b in s.Blds[e]) if (b.home && (w == 0 || b.wealth == w)) sum1 += b.n; float u = (float)rng.NextDouble() * sum1; wealth = 1;
                    foreach (var b in s.Blds[e]) if (b.home && (w == 0 || b.wealth == w)) { u -= b.n; if (u <= 0) { wealth = b.wealth; return b.id; } }
                    return 0;
                }
                int PickTo(int e, Purpose why, int w)
                {
                    float sum1 = 0; foreach (var b in s.Blds[e]) sum1 += V(b); if (sum1 <= 0) return 0; float u = (float)rng.NextDouble() * sum1;
                    foreach (var b in s.Blds[e]) { u -= V(b); if (u <= 0 && V(b) > 0) return b.id; } return 0;
                    float V((int id, int n, byte wealth, bool home, float shop, float park, float seat) b) => b.home ? 0 : why == Purpose.Work ? b.n : why == Purpose.Shop ? b.shop : why == Purpose.School ? b.seat : b.park;
                }
            }
        });
        // Only part of the wave changes its mind at once, unless this is the first time anyone drives here.
        float mix = s.Mix;
        for (int c = 0; c < 6; c++) { var w = s.Wave[c][wave]; var t = sum[c]; for (int i = 0; i < m; i++) { float n = 0; foreach (var p in parts) if (p != null) n += p.C[c][i]; n = w[i] + (n - w[i]) * mix; t[i] += n - w[i]; w[i] = n; } }
        }
        Took("waves"); var passTurns = new float[s.TurnSize]; var passTrips = new List<Trip>(); Times(); PassBy(s, r, sum, big ? drove : parts.Sum(p => p?.Car ?? 0), passTurns, passTrips); Took("passing");
        /* what is left of roads that nobody uses any more: old waves taken away and new ones put in leave a few billionths of a car, and less than nobody breaks the queues */ foreach (var t in sum) for (int i = 0; i < m; i++) if (t[i] < 0) t[i] = 0; Times(); r.Wave = s.Wave; r.Why = sum; r.Waits = new float[m * 2]; r.Rush = new float[m * 4]; r.Lets = new float[m * 2]; for (int i = 0; i < m; i++) { r.Lets[i * 2] = s.CapA0[i]; r.Lets[i * 2 + 1] = s.CapA1[i]; r.Rush[i * 4] = s.T0[i]; r.Rush[i * 4 + 1] = s.T1[i]; r.Rush[i * 4 + 2] = s.P0[i]; r.Rush[i * 4 + 3] = s.P1[i]; r.Waits[i * 2] = (s.T0[i] + s.P0[i]) * 0.5f; r.Waits[i * 2 + 1] = (s.T1[i] + s.P1[i]) * 0.5f; }

        // Freight: everything industrial ships to the nearest way off the map, or to the shops when there is none.
        // Shippers judge routes a little differently, and only some change their mind at a time. With one shared answer all
        // trucks would jump to the other of two equal roads at every update, and back again at the next.
        // They leave by one set of routes and arrive by another, because of one-way roads and junctions that only allow right turns.
        bool exits = s.Exits.Count > 0; var fr = new Part(m, s.H, 0, s.TurnSize, 0); var rg = new Random(s.Seed); var trees = new Tree[Haulers * 2]; var accs = new float[Haulers * 2][]; var ends = new Dictionary<int, (int d, byte dir)>[Haulers * 2]; /* with no way off the map: the shopping street behind each corner where a load ends or begins */
        Parallel.For(0, Haulers * 2, new ParallelOptions { MaxDegreeOfParallelism = threads }, q =>
        {
            bool ship = q < Haulers; var tr = trees[q] = new Tree(s.Nodes); accs[q] = new float[s.Nodes]; tr.Clear(); foreach (int x in s.Exits) tr.Seed(x, 0, 0); var end = ends[q] = new(); void Shop(int n, int d, byte dir, float t) { if (t < tr.T[n]) end[n] = (d, dir); tr.Seed(n, t, s.Len[d]); }
            if (!exits) { int k = 0; foreach (int d in dests) if (s.Shop[d] > 0 && k++ < 40) { if (ship) { Shop(s.A0[d], d, 0, s.T0[d]); if (!s.OneWay[d]) Shop(s.B1[d], d, 1, s.T1[d]); } else { Shop(s.B0[d], d, 0, s.T0[d]); if (!s.OneWay[d]) Shop(s.A1[d], d, 1, s.T1[d]); } } }
            if (ship) tr.Run(s, home, 7919 * (q + 1), s.T0, s.T1, true); else tr.Run(s, there, 7919 * (q - Haulers + 1), s.P0, s.P1, true);
        });
        for (int e = 0; e < m; e++)
        {
            int hq = (int)(((uint)s.Id[e] * 2654435761u) >> 9) % Haulers; r.Freight[e] = 26; float g = s.Goods[e] * s.Stops.Lorries * (exits ? 0.5f : 1); /* what leaves the map goes in full, big loads */ List<(int id, int n, byte wealth, bool home, float shop, float park, float seat)> src = null;
            for (int c = 0; c < 2; c++)
            {
                bool inbound = c == 1; var ft = trees[inbound ? hq + Haulers : hq]; var acc2 = accs[inbound ? hq + Haulers : hq]; int nb = inbound ? s.B1[e] : s.B0[e], na = inbound ? s.A0[e] : s.A1[e];
                // Out: by the end the road leads to. In: whichever end a truck gets to first.
                float tb = inbound && s.OneWay[e] ? float.MaxValue : ft.T[nb] + (inbound ? s.T1[e] : s.T0[e]) * 0.5f, ta = !inbound && s.OneWay[e] ? float.MaxValue : ft.T[na] + (inbound ? s.T0[e] : s.T1[e]) * 0.5f, t = Math.Min(ta, tb); if (!inbound && exits && t < 1e8f) r.Freight[e] = 2 + t / 60f * 2.2f;
                if (g <= 0.05f || t >= 1e8f) continue; bool viaB = tb <= ta; int n = viaB ? nb : na; acc2[n] += g; (viaB != inbound ? fr.C[0] : fr.C[1])[e] += g; src ??= s.Blds[e].Where(b => !b.home && b.n > 0).ToList(); if (src.Count == 0) continue;
                var es = new List<int> { s.Id[e] }; var ds = new List<byte> { (byte)(viaB != inbound ? 0 : 1) }; while (ft.Pred[n] >= 0) { int a = ft.Pred[n], x = s.ArcEdge[a]; if (x >= 0) { es.Add(s.Id[x]); ds.Add(s.ArcDir[a]); } n = inbound ? s.From[a] : s.To[a]; }
                // The last stretch goes to the door of a shop. Without it trucks would drop out of the picture at the corner before.
                int door = 0; if (ends[inbound ? hq + Haulers : hq].TryGetValue(n, out var last)) { var shops = last.d == e ? null : s.Blds[last.d].Where(b => !b.home && b.shop > 0).ToList(); if (shops == null || shops.Count == 0) continue; door = shops[rg.Next(shops.Count)].id; es.Add(s.Id[last.d]); ds.Add(last.dir); } if (inbound) { es.Reverse(); ds.Reverse(); }
                int bid = src[rg.Next(src.Count)].id; fr.Trips.Add(new Trip { From = inbound ? door : bid, To = inbound ? bid : door, Wealth = 1, Mode = Mode.Truck, Purpose = Purpose.Freight, Weight = g, Edges = es.ToArray(), Dirs = ds.ToArray(), Seconds = t, Meters = 0, Back = inbound });
            }
        }
        for (int hq = 0; hq < Haulers * 2; hq++) for (int k = trees[hq].Count - 1; k >= 0; k--)
        {
            var ft = trees[hq]; var acc2 = accs[hq]; int n = ft.Order[k]; float v = acc2[n]; int a = ft.Pred[n]; if (v <= 0 || a < 0) continue; int e = s.ArcEdge[a]; if (e >= 0) (s.ArcDir[a] == 0 ? fr.C[0] : fr.C[1])[e] += v; acc2[hq < Haulers ? s.To[a] : s.From[a]] += v;
        }
        for (int hq = 0; hq < Haulers * 2; hq++) foreach (var (n, w) in ends[hq]) fr.C[w.dir][w.d] += accs[hq][n]; if (!s.Fresh) for (int i = 0; i < m; i++) { fr.C[0][i] = s.Tr0[i] * 0.5f + (fr.C[0][i] - s.Tr0[i] * 0.5f) * 0.3f; fr.C[1][i] = s.Tr1[i] * 0.5f + (fr.C[1][i] - s.Tr1[i] * 0.5f) * 0.3f; }

        Took("freight");
        // How long it takes from the middle of each neighborhood to every other.
        int nh = s.HoodNode.Length; r.HoodAt = s.HoodAt; r.HoodTime = new float[nh * nh]; r.HoodExit = new float[nh]; r.HoodLate = new float[nh * (nh + 1)]; r.HoodEmpty = new float[nh * (nh + 1)]; r.HoodChoke = new int[nh * (nh + 1)];
        if (big) HoodTimesBig(s, r, nh); else Parallel.For(0, nh, new ParallelOptions { MaxDegreeOfParallelism = threads }, () => (tr: new Tree(s.Nodes), empty: new float[s.Nodes], late: new float[s.Nodes], at: new int[s.Nodes]), (i, _, x) =>
        {
            var tr = x.tr; tr.Clear(); tr.Seed(s.HoodNode[i], 0, 0); tr.Run(s, there, 0, s.T0, s.T1); for (int j = 0; j < nh; j++) r.HoodTime[i * nh + j] = tr.T[s.HoodNode[j]]; float te = 3600; int ex = -1; foreach (int q in s.Exits) if (tr.T[q] < te) { te = tr.T[q]; ex = q; } r.HoodExit[i] = te;
            // The same ways on empty roads, and the one road on each of them that costs the most time.
            for (int k = 0; k < tr.Count; k++) { int n = tr.Order[k], a = tr.Pred[n]; if (a < 0) { x.empty[n] = x.late[n] = 0; x.at[n] = -1; continue; } int u = s.From[a], e = s.ArcEdge[a]; x.empty[n] = x.empty[u]; x.late[n] = x.late[u]; x.at[n] = x.at[u]; if (e < 0) continue; bool fwd = s.ArcDir[a] == 0; float free = s.Free[e] + (fwd ? s.D0[e] : s.D1[e]), late = (fwd ? s.T0[e] : s.T1[e]) - free; x.empty[n] += free; if (late > x.late[n]) { x.late[n] = late; x.at[n] = e; } }
            void Keep(int to, int slot) { if (to < 0 || tr.T[to] > 1e8f) { r.HoodChoke[slot] = -1; return; } r.HoodEmpty[slot] = x.empty[to]; r.HoodLate[slot] = Math.Max(0, tr.T[to] - x.empty[to]); r.HoodChoke[slot] = x.at[to] < 0 ? -1 : s.Id[x.at[to]]; } for (int j = 0; j < nh; j++) Keep(s.HoodNode[j], i * (nh + 1) + j); Keep(ex, i * (nh + 1) + nh); return x;
        }, _ => { });
        Took("times between neighborhoods"); if (S > 0) RideBetweenHoods(s, r, nh);
        // People hear about a new jam, or a new road, over some weeks: the job market must not turn on its heel each time traffic does.
        if (s.HoodWas != null) for (int i = 0; i < nh; i++) for (int j = 0; j < nh; j++) { float was = s.HoodWas[i * nh + j]; if (was > 0 && was < 1e8f && r.HoodTime[i * nh + j] < 1e8f) r.HoodTime[i * nh + j] = was + (r.HoodTime[i * nh + j] - was) * 0.3f; }
        // Combine the threads.
        r.Cars0 = new float[m]; r.Cars1 = new float[m]; for (int i = 0; i < m; i++) { r.Cars0[i] = sum[0][i] + sum[2][i] + sum[4][i]; r.Cars1[i] = sum[1][i] + sum[3][i] + sum[5][i]; }
        r.Trucks0 = fr.C[0]; r.Trucks1 = fr.C[1]; float tc = drove * 1.15f, tw = walked, tb2 = 0, tr2 = railed;
        foreach (var p in parts)
        {
            if (p == null) continue; tc += p.Car * 1.15f; tw += p.Foot; tb2 += p.Bus; tr2 += p.Rail; r.Trips.AddRange(p.Trips);
            for (int i = 0; i < m; i++) { r.Walk0[i] += p.W0[i]; r.Walk1[i] += p.W1[i]; r.Riders[i] += p.R0[i]; for (int c = 0; c < 3; c++) arr[c][i] += p.Arr[c][i]; } for (int i = 0; i < r.Turn.Length; i++) r.Turn[i] += p.Turns[i]; for (int i = 0; i < r.RailOD.Length; i++) r.RailOD[i] += p.Od[i];
            for (int i = 0; i < r.HoodMode.Length; i++) r.HoodMode[i] += p.Mode[i]; for (int i = 0; i < bal.Length; i++) bal[i] += p.Bal[i]; for (int i = 0; i < r.FlowAll.Length; i++) { r.FlowWork[i] += p.FlowW[i]; r.FlowRide[i] += p.FlowR[i]; r.FlowCar[i] += p.FlowC[i]; r.FlowAll[i] += p.FlowW[i] + p.Flow[i]; }
        }
        for (int i = 0; i < r.Turn.Length; i++) r.Turn[i] += passTurns[i]; r.Trips.AddRange(passTrips); r.Trips.AddRange(fr.Trips); Took("sums"); FindParking(s, r, arr); Took("parking"); if (S > 0) { CountRiders(s, r); double byBus = 0, any = 0; for (int a = 0; a < S; a++) for (int b = 0; b < S; b++) { any += r.RailOD[a * S + b]; if (s.Stops.IsBus[a]) byBus += r.RailOD[a * S + b]; } r.OnBus = any > 0 ? (float)(byBus / any) : 0; }
        // Workplaces that got more applicants than jobs pull less next time.
        lock (_balance) for (int i = 0; i < m; i++) for (int w = 1; w <= 3; w++) { float j = s.JobsW[w][i]; if (j > 0.5f) _balance[s.Id[i] * 4 + w] = Math.Clamp(s.BalPrev[i * 4 + w] * MathF.Pow((j + 1) / (bal[i * 4 + w] + 1), 0.6f * s.Part /* as much as people think again */), 0.05f, 6f); _fill[s.Id[i] * 4 + w] = Math.Min(1, j / Math.Max(0.5f, bal[i * 4 + w])); }
        origins = origins.Where(o => !s.Shut[o]).ToArray(); float jl = 0, jn = 0; foreach (int o in origins) if (r.Jobless[o] >= 0) { float n = s.Work[1][o] + s.Work[2][o] + s.Work[3][o]; jl += r.Jobless[o] * n; jn += n; } r.JoblessAvg = jn > 0 ? jl / jn : 0;
        float tot = Math.Max(1, tc + tw + tb2 + tr2); r.CarShare = tc / tot; r.WalkShare = tw / tot; r.BusShare = (tb2 + tr2 * r.OnBus) / tot; r.RailShare = tr2 * (1 - r.OnBus) / tot; r.AvgCommuteMin = origins.Length > 0 ? origins.Average(o => r.Commute[o]) : 10;
        Took("market"); var near1 = big ? (float[])r.JobsNear.Clone() : null; if (origins.Length > 0) Parallel.For(0, m, new ParallelOptions { MaxDegreeOfParallelism = threads }, i =>
        {
            // Empty roads estimate a commute from their neighbours so new districts can judge the spot.
            bool fresh = near1 != null && s.Res[i] > 0.5f && near1[i] == 0; /* somebody just moved in and their wave has not had its turn */ if (s.Res[i] > 0.5f && !fresh) return; float best = 1e9f; int bi = -1; foreach (int o in origins) { if (fresh && near1[o] == 0) continue; float d = s.Mid[o].DistanceSquaredTo(s.Mid[i]); if (d < best) { best = d; bi = o; } }
            if (bi < 0) { r.Commute[i] = 10; return; } if (fresh) r.JobsNear[i] = near1[bi]; r.Commute[i] = r.Commute[bi] + MathF.Sqrt(best) / 14f / 60f * 2.2f;
        });
        else Array.Fill(r.Commute, 10); Took("commutes of empty streets");
        foreach (var t in r.Trips)
        {
            var map = t.Mode == Mode.Walk ? r.WalkTrips : t.Mode == Mode.Bus ? r.BusTrips : r.CarTrips;
            foreach (int id in t.Edges) { if (!map.TryGetValue(id, out var l)) map[id] = l = new(); l.Add(t); }
        }
        Took("trips by road"); return r;
    }
    /// <summary>
    /// The way one particular person takes between two buildings, by the same costs the equations use.
    /// Returns null when there is no way, so nobody is ever sent somewhere the traffic model could not.
    /// </summary>
    public Trip Route(Building from, Building to, Mode mode, Purpose why, bool back)
    {
        if (from?.Edge == null || to?.Edge == null || !Net.Edges.ContainsKey(from.Edge.Id) || !Net.Edges.ContainsKey(to.Edge.Id)) return null;
        using var _lapse = Lapse(mode == Mode.Walk ? "a way on foot" : "a way from door to door"); bool foot = mode == Mode.Walk; bool Ok(RoadEdge e) => foot ? e.T.HasWalk : !e.T.IsPath; if (!Ok(from.Edge) || !Ok(to.Edge)) return null;
        if (!foot && (SideWay(from) >= 0 || SideWay(to) >= 0 || Net.ByHand)) { var by = Drive(from.Edge, from.EdgeS, SideWay(from), to.Edge, to.EdgeS, SideWay(to), from.Id, mode == Mode.Truck); if (by == null) return null; by.From = from.Id; by.To = to.Id; by.Mode = mode; by.Purpose = why; by.Back = back; by.Wealth = (byte)from.Wealth; return by; }
        Trip Done(List<RoadEdge> es, List<byte> ds, float m, float s) => new() { From = from.Id, To = to.Id, Mode = mode, Purpose = why, Back = back, Weight = 1, Wealth = (byte)from.Wealth, Edges = es.Select(e => e.Id).ToArray(), Dirs = ds.ToArray(), Meters = m, Seconds = s };
        if (from.Edge == to.Edge && (foot || !from.Edge.T.OneWay || to.EdgeS > from.EdgeS)) { float m = MathF.Abs(to.EdgeS - from.EdgeS); return Done(new() { from.Edge }, new() { (byte)(to.EdgeS >= from.EdgeS ? 0 : 1) }, m, foot ? m / 1.35f : m / 10); }
        float Cost(RoadEdge e, int d) => foot ? e.Length : (e.Time[d] + 3) * TasteOf(from.Id, e.Id);
        // A place is a junction and, where only right turns are allowed, one of its two sides.
        var best = new Dictionary<int, float>(); var prev = new Dictionary<int, (RoadEdge e, byte d)>(); var done = new HashSet<int>(); var q = new PriorityQueue<(RoadNode n, int half), float>();
        int Into(RoadEdge e, int d) => foot ? 0 : (d == 0 ? e.B : e.A).Half(e, d == 1, false); int OutOf(RoadEdge e, int d) => foot ? 0 : (d == 0 ? e.A : e.B).Half(e, d == 0, true); static int Key(RoadNode n, int h) => n.Id * 2 + h;
        void Reach(RoadEdge e, byte d, float c) { var n = d == 0 ? e.B : e.A; int h = Into(e, d), k = Key(n, h); if (done.Contains(k) || best.TryGetValue(k, out float o) && o <= c) return; best[k] = c; prev[k] = (e, d); q.Enqueue((n, h), c); }
        float f = from.EdgeS / Math.Max(1, from.Edge.Length); Reach(from.Edge, 0, Cost(from.Edge, 0) * (1 - f)); if (foot || !from.Edge.T.OneWay) Reach(from.Edge, 1, Cost(from.Edge, 1) * f);
        float g = to.EdgeS / Math.Max(1, to.Edge.Length), end = float.MaxValue; int last = -1; byte lastD = 0;
        while (q.TryDequeue(out var u, out float cu))
        {
            int ku = Key(u.n, u.half); if (cu >= end) break; if (!done.Add(ku)) continue;
            if (to.Edge.A == u.n && OutOf(to.Edge, 0) == u.half && cu + Cost(to.Edge, 0) * g < end) { end = cu + Cost(to.Edge, 0) * g; last = ku; lastD = 0; }
            if (to.Edge.B == u.n && (foot || !to.Edge.T.OneWay) && OutOf(to.Edge, 1) == u.half && cu + Cost(to.Edge, 1) * (1 - g) < end) { end = cu + Cost(to.Edge, 1) * (1 - g); last = ku; lastD = 1; }
            foreach (var e in u.n.Edges) { if (!Ok(e)) continue; byte d = (byte)(e.A == u.n ? 0 : 1); if (!foot && (d == 1 && e.T.OneWay || OutOf(e, d) != u.half)) continue; Reach(e, d, cu + Cost(e, d)); }
        }
        if (last < 0) return null;
        var path = new List<RoadEdge> { to.Edge }; var dirs = new List<byte> { lastD }; int at = last; float len = to.Edge.Length * 0.5f;
        for (int guard = 0; guard < 4000; guard++) { var (e, d) = prev[at]; path.Add(e); dirs.Add(d); len += e.Length; if (e == from.Edge) break; at = Key(d == 0 ? e.A : e.B, OutOf(e, d)); }        path.Reverse(); dirs.Reverse(); return Done(path, dirs, len, foot ? len / 1.35f : end);
    }

    sealed class Part
    {
        public readonly float[][] C = new float[6][], Arr = new float[3][]; public readonly float[] W0, W1, R0, Bal, Flow, FlowW, FlowR, FlowC, Turns, Od, Best; public readonly int[] From, On, Off; public readonly List<Trip> Trips = new(); public float Car, Foot, Bus, Rail; public readonly float[] Mode; public readonly Tree Go, Home, Feet; public readonly float[][] Buf; public readonly float[] Acc;
        public Part(int m, int h, int n, int turns, int stops) { if (n > 0) { Go = new Tree(n); Home = new Tree(n); Feet = new Tree(n); Acc = new float[n]; Buf = new float[11][]; for (int i = 0; i < 11; i++) Buf[i] = new float[m]; On = new int[m]; Off = new int[m]; } for (int c = 0; c < 6; c++) C[c] = new float[m]; for (int c = 0; c < 3; c++) Arr[c] = new float[m]; Mode = new float[h * 8]; Flow = new float[h * h]; FlowW = new float[h * h]; FlowR = new float[h * h]; FlowC = new float[h * h]; W0 = new float[m]; W1 = new float[m]; R0 = new float[m]; Bal = new float[m * 4]; Turns = new float[turns]; Od = new float[stops * stops]; Best = new float[stops]; From = new int[stops]; }
    }

    /// <summary>People who work beyond the map: out in the morning, home in the evening.</summary>
    static void Load(Snap s, Part p, Tree tr, int node, float f, int o, int dir)
    {
        if (tr.T[node] >= 1e8f) return; var f0 = p.C[dir == 0 ? 0 : 2]; var f1 = p.C[dir == 0 ? 1 : 3]; int n = node, before = -1; while (tr.Pred[n] >= 0)
        {
            int a = tr.Pred[n], e = s.ArcEdge[a]; if (e < 0) { n = dir == 0 ? s.From[a] : s.To[a]; continue; } bool d0 = s.ArcDir[a] == 0, nearB = d0 == (dir == 0); (d0 ? f0 : f1)[e] += f; int here = nearB ? s.LegB[e] : s.LegA[e], k = s.NodeLegs[n]; if (before >= 0 && here >= 0 && k > 2) p.Turns[s.NodeAt[n] + (dir == 0 ? here * k + before : before * k + here)] += f;
            before = nearB ? s.LegA[e] : s.LegB[e]; n = dir == 0 ? s.From[a] : s.To[a];
        }
        bool atB = n == (dir == 0 ? s.B0[o] : s.B1[o]); ((dir == 0) == atB ? f0 : f1)[o] += f * 0.6f;
    }
}