using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

public enum Mode : byte { Walk, Car, Bus, Truck }
public enum Purpose : byte { Work, Shop, Leisure, Freight, School }

/// <summary>One sampled journey out of the traffic equations. Visible cars and people are always playing one of these.</summary>
public sealed class Trip
{
    public int From, To;          // building ids; 0 means beyond the map
    public byte Wealth; public Mode Mode; public Purpose Purpose; public bool Back;
    public float Weight;          // journeys a day this sample stands for
    public int[] Edges; public byte[] Dirs; // 0 = A to B
    public float Meters, Seconds;
}

/// <summary>
/// Aggregate traffic: a gravity model says how many go where, and drivers settle on routes the way real ones do.
/// Homes choose in waves. Each wave sees the travel times that everyone else causes, so the fast road fills first and
/// the next wave starts to find the side streets worth it, until no route is clearly better than another. The waves are
/// kept from run to run and only part of each reconsiders, so traffic shifts gradually instead of jumping.
/// </summary>
public sealed partial class City
{
    /// <summary>The traffic run in progress belongs to another network after loading.</summary>
    void ForgetTraffic() { _traffic = null; _trafficQueued = false; Traffic = new(); }
    Task<TrafficResult> _traffic; int _trafficRoads = -1; bool _trafficQueued;
    public TrafficResult Traffic { get; private set; } = new();
    public event Action TrafficUpdated;

    public sealed class TrafficResult
    {
        public int[] EdgeId = Array.Empty<int>(); public float[] Cars0, Cars1, Trucks0, Trucks1, Walk0, Walk1, Commute, Freight, Riders;
        public readonly List<Trip> Trips = new();
        public readonly Dictionary<int, List<Trip>> CarTrips = new(), WalkTrips = new(), BusTrips = new(); // by edge id
        public float[][] Wave0, Wave1; public float[] Jobless, JobsNear, FlowAll, FlowWork; public float JoblessAvg; public float[] HoodTime; public Dictionary<int, int> HoodAt = new(); public float[] HoodExit; public float AvgCommuteMin = 10, WalkShare, BusShare, CarShare; public double Millis;
    }

    sealed class Snap
    {
        public int Nodes, Edges; public int[] A, B, Id; public float[] Len, T0, T1; public bool[] OneWay, Bus, Walk, Path; public Vector2[] Mid; public float[] Free, Cap, D0, D1, Tr0, Tr1; public float[][] Wave0, Wave1; public bool Fresh;
        public int[] WHead, WNext, WTo, WEdge; public byte[] WDir; public int WArcs;    // the same for people on foot, always both ways
        public int[] Head, Next, To, ArcEdge; public byte[] ArcDir; public int Arcs;      // outgoing arcs
        public float[][] Work, JobsW; public float[] Shop, Park, Goods, Res;
        public List<(int id, int n, byte wealth, bool home, float shop, float park, float seat)>[] Blds; public int[] Dist, HoodNode; public int H; public Dictionary<int, int> HoodAt; public float[] Kids, Seat, Fill; public List<int> Exits = new(); public float OutJobs; public int Seed; public float[] BalPrev;
    }
    readonly Dictionary<int, float> _balance = new(), _fill = new();
    const int Waves = 10, Haulers = 8; const float Rethink = 0.45f;
    /// <summary>How much longer a road takes when it is this full. Hardly at all up to half its capacity, 1.9 times at capacity, then a queue that grows with every extra car.</summary>
    static float Delay_(float load) => load < 1.15f ? 1 + 0.9f * load * load * load * load : 2.574f + (load - 1.15f) * 5.475f;
    /// <summary>People judge routes differently: about 7% either way, always the same for one home and one road.</summary>
    static readonly float[] Taste = MakeTaste(); static float[] MakeTaste() { var r = new Random(4711); var t = new float[4096]; for (int i = 0; i < t.Length; i++) { double u = Math.Sqrt(-2 * Math.Log(1 - r.NextDouble())) * Math.Cos(6.2832 * r.NextDouble()); t[i] = (float)Math.Exp(Math.Clamp(u, -2.2, 2.2) * 0.075); } return t; }
    static float TasteOf(int who, int road) => Taste[(int)(((uint)who * 2654435761u + (uint)road * 40503u) >> 7) & 4095];

    public void StartTraffic()
    {
        if (_traffic != null) { _trafficQueued = true; return; }
        if (Net.Edges.Count == 0) return;
        UpdateHoods(); _trafficRoads = RoadsVersion; var s = TakeSnap();
        _traffic = Task.Run(() => { var sw = System.Diagnostics.Stopwatch.StartNew(); var r = Assign(s); r.Millis = sw.Elapsed.TotalMilliseconds; return r; });
    }

    /// <summary>All sampled trips that use a road.</summary>
    public IEnumerable<Trip> TripsOn(int edge)
    {
        foreach (var m in new[] { Traffic.CarTrips, Traffic.WalkTrips, Traffic.BusTrips }) if (m.TryGetValue(edge, out var l)) foreach (var t in l) yield return t;
    }

    /// <summary>For tests and loading: run one assignment to completion.</summary>
    public void TrafficNow() { StartTraffic(); _traffic?.Wait(); PumpTraffic(); }

    void PumpTraffic()
    {
        if (_traffic == null || !_traffic.IsCompleted) return;
        var t = _traffic; _traffic = null;
        if (t.IsFaulted) { GD.PushError(t.Exception?.InnerException?.ToString()); return; }
        var r = t.Result;
        for (int i = 0; i < r.EdgeId.Length; i++)
        {
            if (!Net.Edges.TryGetValue(r.EdgeId[i], out var e)) continue;
            e.Cars[0] = r.Cars0[i]; e.Cars[1] = r.Cars1[i]; e.Trucks[0] = r.Trucks0[i]; e.Trucks[1] = r.Trucks1[i];
            e.Walkers[0] = r.Walk0[i]; e.Walkers[1] = r.Walk1[i]; e.BusRiders = r.Riders[i]; e.CommuteMin = r.Commute[i]; e.FreightMin = r.Freight[i];
            e.Customers = 1 - MathF.Exp(-(e.TotalCars * 0.0011f + (e.Walkers[0] + e.Walkers[1]) * 0.0030f + e.BusRiders * 0.002f));
            for (int d = 0; d < 2; d++) e.Time[d] = e.FreeTime * (1 + 0.35f * e.Wear) * Delay_(e.Load(d));
            // The matching of skills sets how many are out of work in the city; how many jobs a street can reach sets where they live.
            float hu = e.Hood == null || e.Hood.Labour < 1 ? Unemployment : e.Hood.Unemployed / e.Hood.Labour; e.Jobless = r.Jobless[i] < 0 ? hu : Math.Clamp(hu + (r.Jobless[i] - r.JoblessAvg) * 0.35f, 0, 0.9f); e.JobsNear = r.JobsNear[i];
        }
        Traffic = r; foreach (var h in Hoods) if (r.HoodAt.TryGetValue(h.Id, out int hi) && hi < r.HoodExit.Length) h.Exit = r.HoodExit[hi]; TrafficUpdated?.Invoke();
        if (_trafficQueued) { _trafficQueued = false; StartTraffic(); }
    }

    Snap TakeSnap()
    {
        var edges = Net.Edges.Values.ToArray(); int m = edges.Length; var nodes = Net.Nodes.Values.ToArray();
        for (int i = 0; i < nodes.Length; i++) nodes[i].Index = i;
        var depots = Buildings.Values.Where(b => b.Look == Look.BusDepot && b.State == BuildState.Active && b.Powered).ToArray();
        var s = new Snap
        {
            Nodes = nodes.Length, Edges = m, A = new int[m], B = new int[m], Id = new int[m], Len = new float[m], T0 = new float[m], T1 = new float[m], OneWay = new bool[m], Bus = new bool[m], Walk = new bool[m], Path = new bool[m], WHead = new int[nodes.Length], WNext = new int[m * 2], WTo = new int[m * 2], WEdge = new int[m * 2], WDir = new byte[m * 2], Mid = new Vector2[m],
            Work = new[] { null, new float[m], new float[m], new float[m] }, JobsW = new[] { null, new float[m], new float[m], new float[m] }, Shop = new float[m], Park = new float[m], Goods = new float[m], Res = new float[m],
            Blds = new List<(int, int, byte, bool, float, float, float)>[m], Dist = new int[m], Kids = new float[m], Seat = new float[m], Fill = new float[m * 4], Head = new int[nodes.Length], Next = new int[m * 2], To = new int[m * 2], ArcEdge = new int[m * 2], ArcDir = new byte[m * 2], OutJobs = OutsideJobs(), Seed = (int)Day * 31 + 7, BalPrev = new float[m * 4], Free = new float[m], Cap = new float[m], D0 = new float[m], D1 = new float[m], Tr0 = new float[m], Tr1 = new float[m], Wave0 = new float[Waves][], Wave1 = new float[Waves][]
        };
        Array.Fill(s.Head, -1); Array.Fill(s.WHead, -1); var index = new Dictionary<int, int>(m);
        float Delay(RoadNode n, RoadEdge e) { if (n.Control == NodeControl.Signals) return 9; if (n.Control == NodeControl.Stop) foreach (var l in n.Legs) if (l.E == e) return l.Stop ? 5 : 1; return 1; }
        for (int i = 0; i < m; i++)
        {
            var e = edges[i]; index[e.Id] = i; s.Id[i] = e.Id; s.A[i] = e.A.Index; s.B[i] = e.B.Index; s.Len[i] = e.Length; s.D0[i] = Delay(e.B, e); s.D1[i] = Delay(e.A, e); s.Free[i] = e.FreeTime * (1 + 0.35f * e.Wear); s.Cap[i] = e.T.Capacity; s.Tr0[i] = e.Trucks[0] * 2; s.Tr1[i] = e.Trucks[1] * 2;
            s.OneWay[i] = e.T.OneWay; s.Walk[i] = e.T.HasWalk; s.Path[i] = e.T.IsPath; s.Mid[i] = e.C.At(e.Length / 2); s.Dist[i] = e.Hood?.Index ?? 0; s.Blds[i] = new();
            foreach (var d in depots) if (e.T.Zonable && d.Center.DistanceTo(s.Mid[i]) < d.Civic.Radius * (0.5f + 0.5f * Fund(d.Civic))) s.Bus[i] = true;
            e.Bus = s.Bus[i];
            if (!e.T.IsPath) { Arc(e.A.Index, e.B.Index, i, 0); if (!e.T.OneWay) Arc(e.B.Index, e.A.Index, i, 1); }
            if (e.T.HasWalk) { Foot(e.A.Index, e.B.Index, i, 0); Foot(e.B.Index, e.A.Index, i, 1); }
            for (int w = 1; w <= 3; w++) { s.BalPrev[i * 4 + w] = _balance.GetValueOrDefault(e.Id * 4 + w, 1); s.Fill[i * 4 + w] = _fill.GetValueOrDefault(e.Id * 4 + w, 1); }
        }
        // Bring over what each wave drove last time. Roads built since start out empty.
        s.Fresh = Traffic.Wave0 == null; for (int b = 0; b < Waves; b++) { s.Wave0[b] = new float[m]; s.Wave1[b] = new float[m]; }
        if (!s.Fresh) for (int k = 0; k < Traffic.EdgeId.Length; k++) if (index.TryGetValue(Traffic.EdgeId[k], out int i)) for (int b = 0; b < Waves; b++) { s.Wave0[b][i] = Traffic.Wave0[b][k]; s.Wave1[b][i] = Traffic.Wave1[b][k]; }
        void Arc(int a, int b, int e, byte d) { int k = s.Arcs++; s.To[k] = b; s.ArcEdge[k] = e; s.ArcDir[k] = d; s.Next[k] = s.Head[a]; s.Head[a] = k; }
        void Foot(int a, int b, int e, byte d) { int k = s.WArcs++; s.WTo[k] = b; s.WEdge[k] = e; s.WDir[k] = d; s.WNext[k] = s.WHead[a]; s.WHead[a] = k; }
        s.H = Math.Max(1, Hoods.Count); s.HoodAt = Hoods.ToDictionary(h => h.Id, h => h.Index); s.HoodNode = Hoods.Select(h => h.Edges.OrderBy(e => (e.T.IsPath ? 1e9f : 0) + e.C.At(e.Length / 2).DistanceSquaredTo(h.Center)).First().B.Index).ToArray();
        foreach (var n in nodes) if (n.Outside && n.Legs.Length > 0) s.Exits.Add(n.Index);
        foreach (var b in Buildings.Values)
        {
            if (b.State != BuildState.Active || b.Edge == null || !index.TryGetValue(b.Edge.Id, out int i)) continue; int c = b.Count;
            float shop = 0, park = 0, seat = 0, share = WorkShare;
            if (b.IsHome) { s.Work[b.Wealth][i] += c * share * (HoodOf(b) is { Labour: > 1 } hd ? 1 - hd.Unemployed / hd.Labour : 1); // people out of work do not commute
                s.Res[i] += c; for (int lv = 0; lv < 3; lv++) s.Kids[i] += Pupils(b, lv) * b.Schooled[lv]; }
            else
            {
                for (int w = 1; w <= 3; w++) s.JobsW[w][i] += c * JobShare(b, w); if (b.Civic?.Students > 0) { seat = Math.Max(1, b.Users); s.Seat[i] += seat; }
                if (b.Civic == null && b.Dev <= Dev.CS3) shop = c; else if (b.Civic != null) park = (b.Civic.Park + b.Civic.Culture) * 60;
                s.Shop[i] += shop; s.Park[i] += park; if (b.Dev is Dev.ID or Dev.IM or Dev.IHT or Dev.IR && b.Civic == null) s.Goods[i] += c * (b.Dev == Dev.ID ? 0.75f : 0.30f); else if (shop > 0) s.Goods[i] += c * 0.06f;
            }
            if (c > 0 || park > 0) s.Blds[i].Add((b.Id, c, (byte)b.Wealth, b.IsHome, shop, park, seat));
        }
        return s;
    }

    sealed class Tree
    {
        public readonly float[] T, D; public readonly int[] Pred, Order; public int Count; readonly PriorityQueue<int, float> _q = new(); readonly bool[] _done;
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
        public void Run(Snap s, int[] head, int[] next, int[] to, int who)
        {
            while (_q.TryDequeue(out int u, out _))
            {
                if (_done[u]) continue; _done[u] = true; Order[Count++] = u;
                for (int a = head[u]; a >= 0; a = next[a])
                {
                    int v = to[a]; if (_done[v]) continue; int e = s.ArcEdge[a]; float t = T[u] + (s.ArcDir[a] == 0 ? s.T0[e] : s.T1[e]) * (who == 0 ? 1 : TasteOf(who, s.Id[e]));
                    if (t < T[v]) { T[v] = t; D[v] = D[u] + s.Len[e]; Pred[v] = a; _q.Enqueue(v, t); }
                }
            }
        }
    }

    TrafficResult Assign(Snap s)
    {
        int m = s.Edges; var r = new TrafficResult { EdgeId = s.Id, Commute = new float[m], Freight = new float[m], Jobless = new float[m], JobsNear = new float[m] }; Array.Fill(r.Jobless, -1);
        // Reverse adjacency gives paths towards an origin, needed because of one-way roads.
        var rHead = new int[s.Nodes]; Array.Fill(rHead, -1); var rNext = new int[s.Arcs]; var rTo = new int[s.Arcs];
        for (int a = 0; a < s.Arcs; a++) { int e = s.ArcEdge[a]; int from = s.ArcDir[a] == 0 ? s.A[e] : s.B[e], to = s.To[a]; rTo[a] = from; rNext[a] = rHead[to]; rHead[to] = a; }
        var dests = Enumerable.Range(0, m).Where(i => s.JobsW[1][i] + s.JobsW[2][i] + s.JobsW[3][i] > 0.5f || s.Shop[i] > 0 || s.Park[i] > 0 || s.Seat[i] > 0).ToArray();
        var origins = Enumerable.Range(0, m).Where(i => s.Res[i] > 0.5f).ToArray();
        int threads = Math.Clamp(System.Environment.ProcessorCount / 3, 1, 6); var parts = new Part[threads];
        float[] outShare = { 0, .55f, .37f, .08f };
        // Current total by road, wave by wave: take one wave out, let it choose again, put it back.
        var sum0 = new float[m]; var sum1 = new float[m]; for (int b = 0; b < Waves; b++) for (int i = 0; i < m; i++) { sum0[i] += s.Wave0[b][i]; sum1[i] += s.Wave1[b][i]; }
        void Times() { for (int i = 0; i < m; i++) { s.T0[i] = s.Free[i] * Delay_((sum0[i] + s.Tr0[i]) / s.Cap[i]) + s.D0[i]; s.T1[i] = s.Free[i] * Delay_((sum1[i] + s.Tr1[i]) / s.Cap[i]) + s.D1[i]; } }
        var waves = Enumerable.Range(0, Waves).Select(b => origins.Where(o => (int)(((uint)s.Id[o] * 2654435761u) >> 12) % Waves == b).ToArray()).ToArray();
        for (int wave = 0; wave < Waves; wave++)
        {
        Times(); var group = waves[wave]; int wv = wave;
        Parallel.For(0, threads, new ParallelOptions { MaxDegreeOfParallelism = threads }, th =>
        {
            var p = parts[th] ??= new Part(m, s.H, s.Nodes); Array.Clear(p.C0); Array.Clear(p.C1); if (th >= group.Length) return; var go = p.Go; var back = p.Home; var feet = p.Feet; var wd = p.Buf[0]; var acc = p.Acc;
            var time = p.Buf[1]; var dist = p.Buf[2]; var wgt = p.Buf[3]; var car = p.Buf[4]; var foot = p.Buf[5]; var bus = p.Buf[6];
            var rng = new Random(s.Seed * 17 + th + wv * 1009);
            for (int oi = th; oi < group.Length; oi += threads)
            {
                int o = group[oi], who = s.Id[o];
                go.Clear(); go.Seed(s.B[o], s.T0[o] * 0.5f, s.Len[o] * 0.5f); if (!s.OneWay[o]) go.Seed(s.A[o], s.T1[o] * 0.5f, s.Len[o] * 0.5f); go.Run(s, s.Head, s.Next, s.To, who);
                back.Clear(); back.Seed(s.A[o], s.T0[o] * 0.5f, s.Len[o] * 0.5f); if (!s.OneWay[o]) back.Seed(s.B[o], s.T1[o] * 0.5f, s.Len[o] * 0.5f); back.Run(s, rHead, rNext, rTo, who);
                feet.Clear(); feet.Seed(s.A[o], s.Len[o] * 0.5f, s.Len[o] * 0.5f); feet.Seed(s.B[o], s.Len[o] * 0.5f, s.Len[o] * 0.5f); feet.RunFoot(s, 2600);
                foreach (int d in dests)
                {
                    wd[d] = d == o ? s.Len[d] * 0.33f : !s.Walk[d] ? 1e9f : Math.Min(1e9f, Math.Min(feet.T[s.A[d]], feet.T[s.B[d]]) + s.Len[d] * 0.5f);
                    if (s.Path[d]) { time[d] = float.MaxValue; dist[d] = 1e9f; continue; }
                    float ta = go.T[s.A[d]] + s.T0[d] * 0.5f, tb = s.OneWay[d] ? float.MaxValue : go.T[s.B[d]] + s.T1[d] * 0.5f;
                    if (d == o) { time[d] = 15; dist[d] = s.Len[d] * 0.33f; }
                    else if (ta <= tb) { time[d] = ta; dist[d] = go.D[s.A[d]] + s.Len[d] * 0.5f; } else { time[d] = tb; dist[d] = go.D[s.B[d]] + s.Len[d] * 0.5f; }
                }
                Array.Clear(car); Array.Clear(foot); Array.Clear(bus);
                double comT = 0, comN = 0, idle = 0, force = 0; int od = s.Dist[o]; float near = 0; foreach (int d in dests) if (time[d] < 1e8f) near += (s.JobsW[1][d] + s.JobsW[2][d] + s.JobsW[3][d]) * MathF.Exp(-time[d] / 210f); r.JobsNear[o] = near;
                // Work, by wealth: jobs pull in proportion to how many there are and how close they are.
                for (int w = 1; w <= 3; w++)
                {
                    float ppl = s.Work[w][o]; if (ppl < 0.05f) continue; force += ppl; float sum = 0;
                    foreach (int d in dests) { float j = s.JobsW[w][d]; float g = j > 0 && time[d] < 1e8f ? j * s.BalPrev[d * 4 + w] * MathF.Exp(-time[d] / 210f) : 0; wgt[d] = g; sum += g; }
                    int ex = -1; float te = float.MaxValue; foreach (int x in s.Exits) if (go.T[x] < te) { te = go.T[x]; ex = x; }
                    float gx = ex >= 0 && te < 1e8f ? s.OutJobs * outShare[w] * 0.5f * MathF.Exp(-(te + 60) / 420f) : 0; float all = sum + gx;
                    if (all <= 1e-6f) { idle += ppl; comT += ppl * 2400; comN += ppl; continue; }
                    foreach (int d in dests)
                    {
                        float f = ppl * wgt[d] / all; if (f <= 0) continue; p.Bal[d * 4 + w] += f; idle += f * (1 - s.Fill[d * 4 + w]); f *= s.Fill[d * 4 + w]; if (f <= 1e-6f) continue; comN += f; p.FlowW[od * s.H + s.Dist[d]] += f; p.FlowW[s.Dist[d] * s.H + od] += f;
                        Split(s, o, d, dist[d], wd[d], w, f, out float fw, out float fb, out float fc); float sh = fw / f; comT += f * (sh * Math.Min(wd[d], 3000) * 0.42f + (1 - sh) * (time[d] + 45)); foot[d] += fw; bus[d] += fb; car[d] += fc;
                    }
                    if (gx > 0) { float f = ppl * gx / all / 1.15f; comT += f * (te + 240); comN += f; Load(s, p, go, acc, ex, f, true); p.Car += f; }
                    if (sum > 0) Sample(w, Purpose.Work, ppl * sum / all, 1 + (ppl > 25 ? 1 : 0), sum);
                    if (gx > 0 && rng.NextDouble() < 0.5) MakeOut(w, ex, ppl * gx / all);
                }
                // Shops and parks draw everyone, mostly from nearby.
                for (int k = 0; k < 3; k++)
                {
                    float ppl = k == 2 ? s.Kids[o] : s.Res[o] * (k == 0 ? 0.42f : 0.12f), sum = 0; var src = k == 0 ? s.Shop : k == 1 ? s.Park : s.Seat; if (ppl <= 0.01f) continue;
                    foreach (int d in dests) { float g = src[d] > 0 && (time[d] < 1e8f || wd[d] < 1e8f) ? src[d] * MathF.Exp(-Math.Min(dist[d], wd[d]) / (k == 0 ? 620f : k == 1 ? 480f : 560f)) : 0; wgt[d] = g; sum += g; }
                    if (sum <= 1e-5f) continue; if (k < 2) ppl *= Math.Min(1, sum / 4f);
                    foreach (int d in dests) { float f = ppl * wgt[d] / sum; if (f <= 0) continue; p.Flow[od * s.H + s.Dist[d]] += f; p.Flow[s.Dist[d] * s.H + od] += f; Split(s, o, d, dist[d], wd[d], k == 2 ? 1 : 2, f, out float fw, out float fb, out float fc); foot[d] += fw; bus[d] += fb; car[d] += fc; }
                    Sample(0, k == 0 ? Purpose.Shop : k == 1 ? Purpose.Leisure : Purpose.School, ppl, k == 0 ? 2 : 1, sum);
                }
                if (force > 0.5) r.Jobless[o] = (float)(idle / force);
                r.Commute[o] = comN > 0 ? 3 + (float)(comT / comN) / 60f * 2.2f : 10;
                LoadAll(car, p.C0, p.C1, false); LoadFeet(); LoadAll(bus, p.R0, p.R0, true);

                void LoadFeet()
                {
                    // Out and home again on the same way, so both directions get the same number.
                    Array.Clear(acc);
                    foreach (int d in dests)
                    {
                        float v = foot[d]; if (v <= 0) continue; p.Foot += v; if (d == o) { p.W0[d] += v * 0.3f; p.W1[d] += v * 0.3f; continue; }
                        int n = feet.T[s.A[d]] <= feet.T[s.B[d]] ? s.A[d] : s.B[d]; if (feet.T[n] >= 1e8f) continue; acc[n] += v; p.W0[d] += v * 0.6f; p.W1[d] += v * 0.6f;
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

                void LoadAll(float[] f, float[] f0, float[] f1, bool both)
                {
                    for (int dir = 0; dir < 2; dir++)
                    {
                        var tr = dir == 0 ? go : back; Array.Clear(acc);
                        foreach (int d in dests)
                        {
                            float v = f[d]; if (v <= 0) continue; if (f == car) p.Car += v * 0.5f; else p.Bus += v * 0.5f;
                            if (d == o) { f0[d] += v * 0.3f; (s.OneWay[d] ? f0 : f1)[d] += v * 0.3f; continue; }
                            bool viaA;
                            if (dir == 0) viaA = s.OneWay[d] || tr.T[s.A[d]] + s.T0[d] * 0.5f <= tr.T[s.B[d]] + s.T1[d] * 0.5f;
                            else viaA = !s.OneWay[d] && tr.T[s.A[d]] + s.T1[d] * 0.5f <= tr.T[s.B[d]] + s.T0[d] * 0.5f;
                            int n = viaA ? s.A[d] : s.B[d]; if (tr.T[n] >= 1e8f) continue; acc[n] += v;
                            // Driving away from A along the destination is A to B; coming back towards A is B to A.
                            ((dir == 0) == viaA ? f0 : f1)[d] += v * 0.6f;
                        }
                        for (int k = tr.Count - 1; k >= 0; k--)
                        {
                            int n = tr.Order[k]; float v = acc[n]; if (v <= 0) continue; int a = tr.Pred[n];
                            if (a < 0) { bool atB = n == s.B[o]; ((dir == 0) == atB ? f0 : f1)[o] += v * 0.6f; continue; }
                            int e = s.ArcEdge[a]; (s.ArcDir[a] == 0 ? f0 : f1)[e] += v;
                            acc[dir == 0 ? (s.ArcDir[a] == 0 ? s.A[e] : s.B[e]) : (s.ArcDir[a] == 0 ? s.B[e] : s.A[e])] += v;
                        }
                    }
                }

                void Sample(int w, Purpose why, float ppl, int count, float sum)
                {
                    for (int c = 0; c < count; c++)
                    {
                        float u = (float)rng.NextDouble() * sum; int d = -1; foreach (int x in dests) { if (wgt[x] <= 0) continue; d = x; u -= wgt[x]; if (u <= 0) break; }
                        if (d < 0) continue; int ww = w == 0 ? 0 : w;
                        int from = PickHome(o, ww, out byte wealth), to = PickTo(d, why, ww); if (from == 0 || to == 0) continue;
                        Split(s, o, d, dist[d], wd[d], Math.Max((int)wealth, 1), 1, out float fw, out float fb, out _); double q = rng.NextDouble();
                        var mode = q < fw ? Mode.Walk : q < fw + fb ? Mode.Bus : Mode.Car; bool ret = rng.Next(2) == 0;
                        var t = mode == Mode.Walk ? FootPath(d, ret) : Path(ret ? back : go, o, d, ret); if (t == null) continue;
                        t.From = ret ? to : from; t.To = ret ? from : to; t.Wealth = wealth; t.Mode = mode; t.Purpose = why; t.Back = ret; t.Weight = ppl / count; t.Meters = mode == Mode.Walk ? wd[d] : dist[d]; t.Seconds = mode == Mode.Walk ? wd[d] / 1.35f : time[d];
                        p.Trips.Add(t);
                    }
                }
                void MakeOut(int w, int ex, float f)
                {
                    int from = PickHome(o, w, out byte wealth); if (from == 0) return; var es = new List<int>(); var ds = new List<byte>(); int n = ex;
                    while (go.Pred[n] >= 0) { int a = go.Pred[n]; es.Add(s.Id[s.ArcEdge[a]]); ds.Add(s.ArcDir[a]); n = s.ArcDir[a] == 0 ? s.A[s.ArcEdge[a]] : s.B[s.ArcEdge[a]]; }
                    es.Add(s.Id[o]); ds.Add((byte)(n == s.B[o] ? 0 : 1)); es.Reverse(); ds.Reverse();
                    p.Trips.Add(new Trip { From = from, To = 0, Wealth = wealth, Mode = Mode.Car, Purpose = Purpose.Work, Weight = f, Edges = es.ToArray(), Dirs = ds.ToArray(), Meters = go.D[ex], Seconds = go.T[ex] });
                }
                Trip Path(Tree tr, int oe, int d, bool ret)
                {
                    if (d == oe) { byte dd = (byte)(s.OneWay[d] ? 0 : rng.Next(2)); return new Trip { Edges = new[] { s.Id[d] }, Dirs = new[] { dd } }; }
                    var es = new List<int>(); var ds = new List<byte>(); bool viaA;
                    if (!ret) viaA = s.OneWay[d] || tr.T[s.A[d]] + s.T0[d] * 0.5f <= tr.T[s.B[d]] + s.T1[d] * 0.5f; else viaA = !s.OneWay[d] && tr.T[s.A[d]] + s.T1[d] * 0.5f <= tr.T[s.B[d]] + s.T0[d] * 0.5f;
                    int n = viaA ? s.A[d] : s.B[d]; if (tr.T[n] >= 1e8f) return null;
                    es.Add(s.Id[d]); ds.Add((byte)(!ret == viaA ? 0 : 1));
                    while (tr.Pred[n] >= 0) { int a = tr.Pred[n], e = s.ArcEdge[a]; es.Add(s.Id[e]); ds.Add(s.ArcDir[a]); n = !ret ? (s.ArcDir[a] == 0 ? s.A[e] : s.B[e]) : (s.ArcDir[a] == 0 ? s.B[e] : s.A[e]); }
                    es.Add(s.Id[oe]); ds.Add((byte)((n == s.B[oe]) == !ret ? 0 : 1));
                    // The outbound tree was walked from the far end; the homebound one already runs the right way.
                    if (!ret) { es.Reverse(); ds.Reverse(); }
                    return new Trip { Edges = es.ToArray(), Dirs = ds.ToArray() };
                }
                int PickHome(int e, int w, out byte wealth)
                {
                    float sum = 0; foreach (var b in s.Blds[e]) if (b.home && (w == 0 || b.wealth == w)) sum += b.n; float u = (float)rng.NextDouble() * sum; wealth = 1;
                    foreach (var b in s.Blds[e]) if (b.home && (w == 0 || b.wealth == w)) { u -= b.n; if (u <= 0) { wealth = b.wealth; return b.id; } }
                    return 0;
                }
                int PickTo(int e, Purpose why, int w)
                {
                    float sum = 0; foreach (var b in s.Blds[e]) sum += V(b); if (sum <= 0) return 0; float u = (float)rng.NextDouble() * sum;
                    foreach (var b in s.Blds[e]) { u -= V(b); if (u <= 0 && V(b) > 0) return b.id; } return 0;
                    float V((int id, int n, byte wealth, bool home, float shop, float park, float seat) b) => b.home ? 0 : why == Purpose.Work ? b.n : why == Purpose.Shop ? b.shop : why == Purpose.School ? b.seat : b.park;
                }
            }
        });
        // Only part of the wave changes its mind at once, unless this is the first time anyone drives here.
        var w0 = s.Wave0[wave]; var w1 = s.Wave1[wave]; float mix = s.Fresh ? 1 : Rethink;
        for (int i = 0; i < m; i++) { float n0 = 0, n1 = 0; foreach (var p in parts) if (p != null) { n0 += p.C0[i]; n1 += p.C1[i]; } n0 = w0[i] + (n0 - w0[i]) * mix; n1 = w1[i] + (n1 - w1[i]) * mix; sum0[i] += n0 - w0[i]; sum1[i] += n1 - w1[i]; w0[i] = n0; w1[i] = n1; }
        }
        Times(); r.Wave0 = s.Wave0; r.Wave1 = s.Wave1;

        // Freight: everything industrial ships to the nearest way off the map, or to the shops when there is none.
        // Shippers judge routes a little differently, and only some change their mind at a time. With one shared answer all
        // trucks would jump to the other of two equal roads at every update, and back again at the next.
        bool exits = s.Exits.Count > 0; var fr = new Part(m, s.H, 0); var rg = new Random(s.Seed); var trees = new Tree[Haulers]; var accs = new float[Haulers][];
        Parallel.For(0, Haulers, new ParallelOptions { MaxDegreeOfParallelism = threads }, q =>
        {
            var tr = trees[q] = new Tree(s.Nodes); accs[q] = new float[s.Nodes]; tr.Clear(); foreach (int x in s.Exits) tr.Seed(x, 0, 0);
            if (!exits) { int k = 0; foreach (int d in dests) if (s.Shop[d] > 0 && k++ < 40) { tr.Seed(s.A[d], s.T0[d], s.Len[d]); tr.Seed(s.B[d], s.T0[d], s.Len[d]); } }
            tr.Run(s, rHead, rNext, rTo, 7919 * (q + 1));
        });
        for (int e = 0; e < m; e++)
        {
            int hq = (int)(((uint)s.Id[e] * 2654435761u) >> 9) % Haulers; var ft = trees[hq]; var acc2 = accs[hq]; float tb = ft.T[s.B[e]] + s.T0[e] * 0.5f, ta = s.OneWay[e] ? float.MaxValue : ft.T[s.A[e]] + s.T1[e] * 0.5f; float t = Math.Min(ta, tb); r.Freight[e] = exits && t < 1e8f ? 2 + t / 60f * 2.2f : 26;
            float g = s.Goods[e]; if (g <= 0.05f || t >= 1e8f) continue; bool viaB = tb <= ta; acc2[viaB ? s.B[e] : s.A[e]] += g; (viaB ? fr.C0 : fr.C1)[e] += g; if (!s.OneWay[e]) (viaB ? fr.C1 : fr.C0)[e] += g;
            var src = s.Blds[e].Where(b => !b.home && b.n > 0).ToList(); if (src.Count == 0) continue;
            for (int c = 0; c < 2; c++)
            {
                var es = new List<int> { s.Id[e] }; var ds = new List<byte> { (byte)(viaB ? 0 : 1) }; int n = viaB ? s.B[e] : s.A[e];
                while (ft.Pred[n] >= 0) { int a = ft.Pred[n], x = s.ArcEdge[a]; es.Add(s.Id[x]); ds.Add(s.ArcDir[a]); n = s.ArcDir[a] == 0 ? s.B[x] : s.A[x]; }
                bool inbound = c == 1; if (inbound) { bool ok = true; foreach (int id in es) { int q = Array.IndexOf(s.Id, id); if (s.OneWay[q]) { ok = false; break; } } if (!ok) continue; es.Reverse(); ds.Reverse(); for (int q = 0; q < ds.Count; q++) ds[q] ^= 1; }
                int bid = src[rg.Next(src.Count)].id;
                fr.Trips.Add(new Trip { From = inbound ? 0 : bid, To = inbound ? bid : 0, Wealth = 1, Mode = Mode.Truck, Purpose = Purpose.Freight, Weight = g, Edges = es.ToArray(), Dirs = ds.ToArray(), Seconds = t, Meters = 0, Back = inbound });
            }
        }
        for (int hq = 0; hq < Haulers; hq++) for (int k = trees[hq].Count - 1; k >= 0; k--)
        {
            var ft = trees[hq]; var acc2 = accs[hq];
            int n = ft.Order[k]; float v = acc2[n]; int a = ft.Pred[n]; if (v <= 0 || a < 0) continue; int e = s.ArcEdge[a]; (s.ArcDir[a] == 0 ? fr.C0 : fr.C1)[e] += v; if (!s.OneWay[e]) (s.ArcDir[a] == 0 ? fr.C1 : fr.C0)[e] += v;
            acc2[s.ArcDir[a] == 0 ? s.B[e] : s.A[e]] += v;
        }

        if (!s.Fresh) for (int i = 0; i < m; i++) { fr.C0[i] = s.Tr0[i] * 0.5f + (fr.C0[i] - s.Tr0[i] * 0.5f) * 0.3f; fr.C1[i] = s.Tr1[i] * 0.5f + (fr.C1[i] - s.Tr1[i] * 0.5f) * 0.3f; }

        // How long it takes from the middle of each neighborhood to every other.
        int nh = s.HoodNode.Length; r.HoodAt = s.HoodAt; r.HoodTime = new float[nh * nh]; r.HoodExit = new float[nh]; Parallel.For(0, nh, new ParallelOptions { MaxDegreeOfParallelism = threads }, () => new Tree(s.Nodes), (i, _, tr) => { tr.Clear(); tr.Seed(s.HoodNode[i], 0, 0); tr.Run(s, s.Head, s.Next, s.To, 0); for (int j = 0; j < nh; j++) r.HoodTime[i * nh + j] = tr.T[s.HoodNode[j]]; float te = 3600; foreach (int x in s.Exits) te = Math.Min(te, tr.T[x]); r.HoodExit[i] = te; return tr; }, _ => { });
        // Combine the threads.
        r.Cars0 = sum0; r.Cars1 = sum1; r.Walk0 = new float[m]; r.Walk1 = new float[m]; r.Riders = new float[m]; r.Trucks0 = fr.C0; r.Trucks1 = fr.C1; float tc = 0, tw = 0, tb2 = 0; var bal = new float[m * 4]; r.FlowAll = new float[s.H * s.H]; r.FlowWork = new float[s.H * s.H];
        foreach (var p in parts)
        {
            if (p == null) continue; tc += p.Car; tw += p.Foot; tb2 += p.Bus; r.Trips.AddRange(p.Trips);
            for (int i = 0; i < m; i++) { r.Walk0[i] += p.W0[i]; r.Walk1[i] += p.W1[i]; r.Riders[i] += p.R0[i]; }
            for (int i = 0; i < bal.Length; i++) bal[i] += p.Bal[i]; for (int i = 0; i < r.FlowAll.Length; i++) { r.FlowWork[i] += p.FlowW[i]; r.FlowAll[i] += p.FlowW[i] + p.Flow[i]; }
        }
        r.Trips.AddRange(fr.Trips);
        // Workplaces that got more applicants than jobs pull less next time.
        lock (_balance) for (int i = 0; i < m; i++) for (int w = 1; w <= 3; w++) { float j = s.JobsW[w][i]; if (j > 0.5f) _balance[s.Id[i] * 4 + w] = Math.Clamp(s.BalPrev[i * 4 + w] * MathF.Pow((j + 1) / (bal[i * 4 + w] + 1), 0.6f), 0.05f, 6f); _fill[s.Id[i] * 4 + w] = Math.Min(1, j / Math.Max(0.5f, bal[i * 4 + w])); }
        float jl = 0, jn = 0; foreach (int o in origins) if (r.Jobless[o] >= 0) { float n = s.Work[1][o] + s.Work[2][o] + s.Work[3][o]; jl += r.Jobless[o] * n; jn += n; } r.JoblessAvg = jn > 0 ? jl / jn : 0;
        float tot = Math.Max(1, tc + tw + tb2); r.CarShare = tc / tot; r.WalkShare = tw / tot; r.BusShare = tb2 / tot; r.AvgCommuteMin = origins.Length > 0 ? origins.Average(o => r.Commute[o]) : 10;
        foreach (int i in Enumerable.Range(0, m)) if (s.Res[i] <= 0.5f)
        {
            // Empty roads estimate a commute from their neighbours so new districts can judge the spot.
            float best = 1e9f; int bi = -1; foreach (int o in origins) { float d = s.Mid[o].DistanceSquaredTo(s.Mid[i]); if (d < best) { best = d; bi = o; } }
            r.Commute[i] = bi >= 0 ? r.Commute[bi] + MathF.Sqrt(best) / 14f / 60f * 2.2f : 10;
        }
        foreach (var t in r.Trips)
        {
            var map = t.Mode == Mode.Walk ? r.WalkTrips : t.Mode == Mode.Bus ? r.BusTrips : r.CarTrips;
            foreach (int id in t.Edges) { if (!map.TryGetValue(id, out var l)) map[id] = l = new(); l.Add(t); }
        }
        return r;
    }

    /// <summary>
    /// The way one particular person takes between two buildings, by the same costs the equations use.
    /// Returns null when there is no way, so nobody is ever sent somewhere the traffic model could not.
    /// </summary>
    public Trip Route(Building from, Building to, Mode mode, Purpose why, bool back)
    {
        if (from?.Edge == null || to?.Edge == null || !Net.Edges.ContainsKey(from.Edge.Id) || !Net.Edges.ContainsKey(to.Edge.Id)) return null;
        bool foot = mode == Mode.Walk; bool Ok(RoadEdge e) => foot ? e.T.HasWalk : !e.T.IsPath; if (!Ok(from.Edge) || !Ok(to.Edge)) return null;
        Trip Done(List<RoadEdge> es, List<byte> ds, float m, float s) => new() { From = from.Id, To = to.Id, Mode = mode, Purpose = why, Back = back, Weight = 1, Wealth = (byte)from.Wealth, Edges = es.Select(e => e.Id).ToArray(), Dirs = ds.ToArray(), Meters = m, Seconds = s };
        if (from.Edge == to.Edge && (foot || !from.Edge.T.OneWay || to.EdgeS > from.EdgeS)) { float m = MathF.Abs(to.EdgeS - from.EdgeS); return Done(new() { from.Edge }, new() { (byte)(to.EdgeS >= from.EdgeS ? 0 : 1) }, m, foot ? m / 1.35f : m / 10); }
        float Cost(RoadEdge e, int d) => foot ? e.Length : (e.Time[d] + 3) * TasteOf(from.Id, e.Id);
        var best = new Dictionary<int, float>(); var prev = new Dictionary<int, (RoadEdge e, byte d)>(); var done = new HashSet<int>(); var q = new PriorityQueue<RoadNode, float>();
        void Seed(RoadNode n, float c, byte d) { if (best.TryGetValue(n.Id, out float o) && o <= c) return; best[n.Id] = c; prev[n.Id] = (from.Edge, d); q.Enqueue(n, c); }
        float f = from.EdgeS / Math.Max(1, from.Edge.Length); Seed(from.Edge.B, Cost(from.Edge, 0) * (1 - f), 0); if (foot || !from.Edge.T.OneWay) Seed(from.Edge.A, Cost(from.Edge, 1) * f, 1);
        float g = to.EdgeS / Math.Max(1, to.Edge.Length), end = float.MaxValue; RoadNode last = null; byte lastD = 0;
        while (q.TryDequeue(out var u, out float cu))
        {
            if (cu >= end) break; if (!done.Add(u.Id)) continue;
            if (to.Edge.A == u && cu + Cost(to.Edge, 0) * g < end) { end = cu + Cost(to.Edge, 0) * g; last = u; lastD = 0; }
            if (to.Edge.B == u && (foot || !to.Edge.T.OneWay) && cu + Cost(to.Edge, 1) * (1 - g) < end) { end = cu + Cost(to.Edge, 1) * (1 - g); last = u; lastD = 1; }
            foreach (var e in u.Edges)
            {
                if (!Ok(e)) continue; byte d = (byte)(e.A == u ? 0 : 1); if (!foot && d == 1 && e.T.OneWay) continue; var v = e.Other(u); float c = cu + Cost(e, d);
                if (done.Contains(v.Id) || (best.TryGetValue(v.Id, out float o) && o <= c)) continue; best[v.Id] = c; prev[v.Id] = (e, d); q.Enqueue(v, c);
            }
        }
        if (last == null) return null;
        var path = new List<RoadEdge> { to.Edge }; var dirs = new List<byte> { lastD }; var at = last; float len = to.Edge.Length * 0.5f;
        for (int guard = 0; guard < 4000; guard++) { var (e, d) = prev[at.Id]; path.Add(e); dirs.Add(d); len += e.Length; if (e == from.Edge) break; at = d == 0 ? e.A : e.B; }
        path.Reverse(); dirs.Reverse(); return Done(path, dirs, len, foot ? len / 1.35f : end);
    }

    sealed class Part
    {
        public readonly float[] C0, C1, W0, W1, R0, Bal, Flow, FlowW; public readonly List<Trip> Trips = new(); public float Car, Foot, Bus; public readonly Tree Go, Home, Feet; public readonly float[][] Buf; public readonly float[] Acc;
        public Part(int m, int h, int n) { if (n > 0) { Go = new Tree(n); Home = new Tree(n); Feet = new Tree(n); Acc = new float[n]; Buf = new float[7][]; for (int i = 0; i < 7; i++) Buf[i] = new float[m]; } Flow = new float[h * h]; FlowW = new float[h * h]; C0 = new float[m]; C1 = new float[m]; W0 = new float[m]; W1 = new float[m]; R0 = new float[m]; Bal = new float[m * 4]; }
    }

    static void Load(Snap s, Part p, Tree tr, float[] acc, int node, float f, bool both)
    {
        int n = node; while (tr.Pred[n] >= 0) { int a = tr.Pred[n], e = s.ArcEdge[a]; (s.ArcDir[a] == 0 ? p.C0 : p.C1)[e] += f; if (both && !s.OneWay[e]) (s.ArcDir[a] == 0 ? p.C1 : p.C0)[e] += f; n = s.ArcDir[a] == 0 ? s.A[e] : s.B[e]; }
    }

    /// <summary>Walk, bus or drive: depends on distance, wealth and whether buses serve both ends.</summary>
    static void Split(Snap s, int o, int d, float meters, float feet, int wealth, float f, out float walk, out float bus, out float car)
    {
        float w = feet < 2600 ? 0.94f * MathF.Exp(-MathF.Pow(feet / (wealth == 1 ? 780f : wealth == 2 ? 620f : 460f), 1.7f)) : 0;
        float b = s.Bus[o] && s.Bus[d] && meters > 350 ? (1 - w) * (wealth == 1 ? 0.46f : wealth == 2 ? 0.28f : 0.08f) : 0;
        if (meters >= 1e8f) { walk = f; bus = car = 0; return; } // only a path leads there
        walk = f * w; bus = f * b; car = f * (1 - w - b) * (f == 1 ? 1 : 1 / 1.15f);
    }
}
