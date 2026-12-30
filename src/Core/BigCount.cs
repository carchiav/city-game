using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Threading;

namespace CityGame;

/// <summary>
/// The count of a very big city (Traffic.cs has the equations and counts every other city). The same waves, the same choices, but streets with homes are too many here to look at every other street one by one:
/// a neighborhood shares its taste in routes, nobody looks further than where the last hundredth of their work is, everybody chooses among all places in reach at once, and from those choices a few hundred small,
/// equal portions of trips are drawn and sent over the roads. What decides who finds work and staff (applications, jobs taken, people without one) is added up in full.
/// </summary>
public sealed partial class City
{
    /// <summary>From how many pieces of road on a city is counted this way. Tests change it.</summary>
    public static int BigFrom = 25000;
    /// <summary>A town of this game stands for a region made small: three vehicles on the road for every trip counted, a minute at the wheel counts as 2.2, and nobody looks for work farther off than some minutes. A map as large as the real place needs none of that: with it all of San Diego stood in a jam three times slower than empty roads, 67 minutes to work, and lost a third of its people in 16 days. So it fades from 25,000 to 40,000 pieces of road: 1.5 vehicles a trip, minutes as they are, 450 seconds instead of 210 (24 minutes to work; the real one about 25).</summary>
    public static float Patience = 210, Minute = 2.2f;
    /// <summary>Minutes to work that take nothing from the appeal of a home: 14 in a town, 24 where they are real minutes.</summary>
    public static float EasyTrip = 14;
    void ToScale() { float real = Math.Clamp((Net.Edges.Count - BigFrom) / 15000f, 0, 1); Patience = Godot.Mathf.Lerp(210, 450, real); Minute = Godot.Mathf.Lerp(2.2f, 1, real); EasyTrip = Godot.Mathf.Lerp(14, 24, real); Junctions.Bustle = Godot.Mathf.Lerp(3, 1.5f, real); }
    static float BigPull(float t) => MathF.Exp(-t / Patience) + 0.025f * MathF.Exp(-t / (Patience * 5.24f));
    /// <summary>Trips in one portion, unless a street has so many that it would be more than Portions, or so few that there would be next to none; and the share of the work in reach that is too far away to look for.</summary>
    const float Portion = 0.05f; const int Portions = 600; const float TooFar = 0.01f;

    struct Label { public float T; public int Pred; }
    readonly record struct Arm(int To, float Cost);
    /// <summary>One arc as the search runs over it: where it comes from, the road and its direction (road x 2 + direction, or -1 inside a junction), and which arm of the junction the road is at the beginning and at the end.</summary>
    readonly record struct Link_(int From, int Slot, float Len, short LegFrom, short LegTo);

    /// <summary>The roads once more, with junctions that lie side by side on the map side by side in memory. Way 0 leads away from home, way 1 looks back from there.</summary>
    sealed class Web
    {
        public readonly int N; public readonly int[] Of; public readonly int[][] First = new int[2][], To = new int[2][]; public readonly Link_[][] Links = new Link_[2][]; public readonly uint[][] Key = new uint[2][];
        public readonly int[] A, B, A0, A1, B0, B1, Legs, TurnAt, WFirst, WTo, WSlot, Exits;
        public Web(Snap s)
        {
            N = s.Nodes; int m = s.Edges; var at = new uint[N]; for (int e = 0; e < m; e++) { uint z = Curl(s.Mid[e].X, s.Mid[e].Y); at[s.A[e]] = at[s.B[e]] = at[s.A0[e]] = at[s.A1[e]] = at[s.B0[e]] = at[s.B1[e]] = z; }
            var order = Enumerable.Range(0, N).ToArray(); Array.Sort(at, order); Of = new int[N]; for (int i = 0; i < N; i++) Of[order[i]] = i; int[] Map(int[] a) => a.Select(x => Of[x]).ToArray();
            A = Map(s.A); B = Map(s.B); A0 = Map(s.A0); A1 = Map(s.A1); B0 = Map(s.B0); B1 = Map(s.B1); Exits = Map(s.Exits.ToArray()); Legs = order.Select(n => s.NodeLegs[n]).ToArray(); TurnAt = order.Select(n => s.NodeAt[n]).ToArray();
            for (int w = 0; w < 2; w++)
            {
                var from = w == 0 ? s.From : s.To; var to = w == 0 ? s.To : s.From; var first = First[w] = new int[N + 1]; for (int a = 0; a < s.Arcs; a++) first[Of[from[a]] + 1]++; for (int i = 0; i < N; i++) first[i + 1] += first[i]; var next = first.AsSpan(0, N).ToArray(); To[w] = new int[s.Arcs]; Links[w] = new Link_[s.Arcs]; Key[w] = new uint[s.Arcs];
                for (int a = 0; a < s.Arcs; a++) { int k = next[Of[from[a]]]++, e = s.ArcEdge[a]; To[w][k] = Of[to[a]]; bool ahead = s.ArcDir[a] == 0 == (w == 0); Links[w][k] = e < 0 ? new(Of[from[a]], -1, 0, -1, -1) : new(Of[from[a]], e * 2 + s.ArcDir[a], s.Len[e], (short)(ahead ? s.LegA[e] : s.LegB[e]), (short)(ahead ? s.LegB[e] : s.LegA[e])); Key[w][k] = e < 0 ? 0 : (uint)s.Id[e] * 40503u; }
            }
            WFirst = new int[N + 1]; WTo = new int[s.WArcs]; WSlot = new int[s.WArcs]; int q = 0; for (int i = 0; i < N; i++) { WFirst[i] = q; for (int a = s.WHead[order[i]]; a >= 0; a = s.WNext[a]) { WTo[q] = Of[s.WTo[a]]; WSlot[q++] = s.WEdge[a] * 2 + s.WDir[a]; } } WFirst[N] = q;
        }
        /// <summary>What every arc costs somebody with this taste.</summary>
        public void Price(int w, int who, float[] t0, float[] t1, Arm[] into) { var to = To[w]; var l = Links[w]; var key = Key[w]; uint me = (uint)who * 2654435761u; for (int k = 0; k < into.Length; k++) { int x = l[k].Slot; into[k] = new(to[k], x < 0 ? 0 : ((x & 1) == 0 ? t0[x >> 1] : t1[x >> 1]) * (who == 0 ? 1 : Taste[(int)((me + key[k]) >> 7) & 4095])); } }
    }
    /// <summary>A place on a line that winds through the whole map (Hilbert's curve): places near each other on it are near each other.</summary>
    static uint Curl(float px, float py) { uint x = (uint)Math.Clamp(px / 4, 0, 65535), y = (uint)Math.Clamp(py / 4, 0, 65535), d = 0; for (uint s = 32768; s > 0; s /= 2) { uint rx = (x & s) > 0 ? 1u : 0, ry = (y & s) > 0 ? 1u : 0; d += s * s * (3 * rx ^ ry); if (ry == 0) { if (rx == 1) { x = 65535 - x; y = 65535 - y; } (x, y) = (y, x); } } return d; }

    /// <summary>The quickest ways from one street, junction by junction. The last label of each list belongs to nobody and is never reached: roads without a way back point there.</summary>
    sealed class Quick
    {
        public readonly Label[] L; public readonly float[] D; public readonly int[] Order; public int Count; ulong[] _q = new ulong[8192]; int _n;
        public Quick(int n) { L = new Label[n + 1]; D = new float[n + 1]; Order = new int[n]; }
        public void Clear() { Array.Fill(L, new Label { T = float.MaxValue, Pred = -1 }); Count = _n = 0; }
        public void Seed(int n, float t, float d) { if (!(t < L[n].T)) return; L[n] = new Label { T = t, Pred = -1 }; D[n] = d; Push((ulong)BitConverter.SingleToUInt32Bits(t) << 32 | (uint)n); }
        void Push(ulong x) { if (_n == _q.Length) Array.Resize(ref _q, _n * 2); int i = _n++; while (i > 0) { int p = i - 1 >> 2; if (_q[p] <= x) break; _q[i] = _q[p]; i = p; } _q[i] = x; }
        /// <summary>
        /// Runs until everybody is reached, or, with "work", until all the work further away would not add a hundredth to what was found (and the way off the map would not either), or, with "need", until those "left" junctions are reached.
        /// </summary>
        public unsafe void Run(int[] first, Arm[] arms, Link_[] links, float[] work, double allWork, float outside, int[] exits, byte[] need, int left)
        {
            if (need != null && left == 0) return; int n = _n, count = 0, look = 512; double seen = 0, found = 0, lately = 0; bool way = outside <= 0;
            fixed (Label* l = L) fixed (float* dist = D) fixed (int* order = Order, fi = first) fixed (Arm* arm = arms) fixed (Link_* link = links)
            {
                var hold = GCHandle.Alloc(_q, GCHandleType.Pinned); var q = (ulong*)hold.AddrOfPinnedObject(); int size = _q.Length;
                while (n > 0)
                {
                    ulong x = q[0]; if (--n > 0)
                    {
                        ulong z = q[n]; int i = 0; for (int c = 1; c < n; c = i * 4 + 1) { int best = c, end = c + 4 < n ? c + 4 : n; ulong b = q[c]; for (int k = c + 1; k < end; k++) if (q[k] < b) { b = q[k]; best = k; } if (z <= b) break; q[i] = b; i = best; } q[i] = z;
                    }
                    int u = (int)(uint)x; float t = BitConverter.UInt32BitsToSingle((uint)(x >> 32)); if (t != l[u].T) continue; order[count++] = u;
                    if (need != null) { if (need[u] != 0 && --left == 0) break; }
                    else { int p = l[u].Pred; if (p >= 0) dist[u] = dist[link[p].From] + link[p].Len; if (work != null) { lately += work[u]; if (count == look) { look += 512; seen += lately; float pull = BigPull(t); found += lately * pull; lately = 0; if (!way) foreach (int e in exits) if (l[e].T <= t) way = true; if (t > 600 && (allWork - seen) * pull < TooFar * found && (way || outside * MathF.Exp(-(t + 60) / 420f) < TooFar * found)) break; } } }
                    for (int k = fi[u], end = fi[u + 1]; k < end; k++)
                    {
                        int v = arm[k].To; float tv = t + arm[k].Cost; if (!(tv < l[v].T)) continue; l[v].T = tv; l[v].Pred = k;
                        if (n == size) { hold.Free(); Array.Resize(ref _q, size * 2); hold = GCHandle.Alloc(_q, GCHandleType.Pinned); q = (ulong*)hold.AddrOfPinnedObject(); size = _q.Length; }
                        ulong y = (ulong)BitConverter.SingleToUInt32Bits(tv) << 32 | (uint)v; int i = n++; while (i > 0) { int p = i - 1 >> 2; if (q[p] <= y) break; q[i] = q[p]; i = p; } q[i] = y;
                    }
                }
                // Whoever was only seen from afar was not reached.
                if (need == null) for (int i = 0; i < n; i++) { int u = (int)(uint)q[i]; if (l[u].T == BitConverter.UInt32BitsToSingle((uint)(q[i] >> 32))) l[u].T = float.MaxValue; }
                hold.Free();
            }
            Count = count; _n = 0;
        }
        /// <summary>The same on foot, up to a limit nobody walks beyond. Only what the last walk touched is cleared before the next.</summary>
        public void Walk(Web web, float[] len, float limit)
        {
            while (_n > 0)
            {
                ulong x = _q[0], z = _q[--_n]; if (_n > 0) { int i = 0; for (int c = 1; c < _n; c = i * 4 + 1) { int best = c, end = Math.Min(c + 4, _n); for (int k = c + 1; k < end; k++) if (_q[k] < _q[best]) best = k; if (z <= _q[best]) break; _q[i] = _q[best]; i = best; } _q[i] = z; }
                int u = (int)(uint)x; float t = BitConverter.UInt32BitsToSingle((uint)(x >> 32)); if (t != L[u].T) continue; Order[Count++] = u; if (t > limit) continue;
                for (int k = web.WFirst[u]; k < web.WFirst[u + 1]; k++) { int v = web.WTo[k]; float tv = t + len[web.WSlot[k] >> 1]; if (tv < L[v].T) { L[v] = new Label { T = tv, Pred = k }; Push((ulong)BitConverter.SingleToUInt32Bits(tv) << 32 | (uint)v); } }
            }
        }
        public void Forget() { for (int k = 0; k < Count; k++) L[Order[k]] = new Label { T = float.MaxValue, Pred = -1 }; Count = _n = 0; }
    }

    /// <summary>Every street somebody may want to go to, in the order they lie on the map, one list for each thing about them.</summary>
    sealed class Goals
    {
        public readonly int Count; public readonly int[] Road, Of, Out0, Out1, In0, In1, Hood, Near; public readonly float[] Half, Jobs, Search; public readonly float[][] Work = new float[4][], Fill = new float[4][]; public readonly (int[] at, float[] draw)[] Free = new (int[], float[])[3]; public readonly float[] T0, T1, P0, P1; public readonly float[] WorkAt; public readonly double AllWork;
        public Goals(Snap s, Web web, int[] dests)
        {
            Road = dests.OrderBy(d => Curl(s.Mid[d].X, s.Mid[d].Y)).ToArray(); int n = Count = Road.Length; Of = new int[s.Edges]; Array.Fill(Of, -1); for (int k = 0; k < n; k++) Of[Road[k]] = k; int no = web.N; bool Drives(int d) => !s.Path[d];
            Out0 = Road.Select(d => Drives(d) ? web.A0[d] : no).ToArray(); Out1 = Road.Select(d => Drives(d) && !s.OneWay[d] ? web.B1[d] : no).ToArray(); In0 = Road.Select(d => Drives(d) && !s.OneWay[d] ? web.A1[d] : no).ToArray(); In1 = Road.Select(d => Drives(d) ? web.B0[d] : no).ToArray(); Hood = Road.Select(d => s.Dist[d]).ToArray(); Half = Road.Select(d => s.Len[d] * 0.5f).ToArray(); Search = Road.Select(d => s.Search[d]).ToArray();
            Jobs = Road.Select(d => s.JobsW[1][d] + s.JobsW[2][d] + s.JobsW[3][d]).ToArray(); for (int w = 1; w <= 3; w++) { int ww = w; Work[w] = Road.Select(d => s.JobsW[ww][d] > 0 ? s.JobsW[ww][d] * s.BalPrev[d * 4 + ww] : 0).ToArray(); Fill[w] = Road.Select(d => s.Fill[d * 4 + ww]).ToArray(); }
            for (int f = 0; f < 3; f++) { var src = f == 0 ? s.Shop : f == 1 ? s.Park : s.Seat; var at = Enumerable.Range(0, n).Where(k => src[Road[k]] > 0).ToArray(); Free[f] = (at, at.Select(k => src[Road[k]]).ToArray()); }
            Near = s.Near == null ? Array.Empty<int>() : Enumerable.Range(0, n).Where(k => s.Near[Road[k]].Length > 0).ToArray(); T0 = new float[n]; T1 = new float[n]; P0 = new float[n]; P1 = new float[n];
            WorkAt = new float[no]; for (int k = 0; k < n; k++) { if (Out0[k] == no) continue; AllWork += Jobs[k]; if (Out1[k] == no) WorkAt[Out0[k]] += Jobs[k]; else { WorkAt[Out0[k]] += Jobs[k] * 0.5f; WorkAt[Out1[k]] += Jobs[k] * 0.5f; } }
        }
        public void Clock(Snap s) { for (int k = 0; k < Count; k++) { int d = Road[k]; T0[k] = s.T0[d] * 0.5f; T1[k] = s.T1[d] * 0.5f; P0[k] = s.P0[d] * 0.5f; P1[k] = s.P1[d] * 0.5f; } }
    }

    /// <summary>What one share of the neighborhoods adds up to: vehicles by road and direction (to work, home again, everything else), people on foot, and what arrives at each goal.</summary>
    sealed class Tally
    {
        public readonly float[][] Cars = new float[3][], Bal = new float[4][], Arr = new float[3][]; public readonly float[] Feet, Turns; public readonly Dictionary<int, float> Rides = new(); public readonly List<Trip> Trips = new(); public double Car, Foot, Rail; public readonly List<int> Hoods = new(); public long Work;
        /// <summary>"old" is a paper of the last count: what has the right size is wiped and used again, a big city needs some hundred megabytes of it.</summary>
        public Tally(int m, int goals, int turns, Tally old = null) { float[] Take(float[] was, int n) { if (was == null || was.Length != n) return new float[n]; Array.Clear(was); return was; } for (int c = 0; c < 3; c++) { Cars[c] = Take(old?.Cars[c], m * 2); Arr[c] = new float[goals]; Bal[c + 1] = new float[goals]; } Feet = Take(old?.Feet, m * 2); Turns = Take(old?.Turns, turns); }
    }
    /// <summary>One worker's own paper: it is written over for every street.</summary>
    sealed class Counter
    {
        public readonly Quick Go, Back, Feet; public readonly Arm[] Out, In; public int Taste = -1; public readonly float[] Time, Draw, Wgt, Ride, Best, CarW, CarO, Foot, Block; public readonly int[] On, Off, From; public readonly (float w, float o)[] Acc; public readonly float[] Steps; public readonly byte[] Need; public readonly List<int> Cars = new(), Walks = new(), Needs = new(); public readonly List<(int k, int many)> Picks = new(); public readonly List<Wanted_> Asked = new(); public bool Rode;
        public Counter(Web web, int goals, int stops) { int n = web.N; Go = new(n); Back = new(n); Feet = new(n); Feet.Clear(); Out = new Arm[web.To[0].Length]; In = new Arm[Out.Length]; Time = new float[goals]; Draw = new float[goals]; Wgt = new float[goals]; Ride = new float[goals]; Array.Fill(Ride, 1e9f); CarW = new float[goals]; CarO = new float[goals]; Foot = new float[goals]; Block = new float[goals / 64 + 1]; On = new int[goals]; Off = new int[goals]; Best = new float[stops]; From = new int[stops]; Acc = new (float, float)[n + 1]; Steps = new float[n + 1]; Need = new byte[n + 1]; }
    }
    /// <summary>A trip to be drawn once both ways are known: to this goal, or off the map (-1).</summary>
    readonly record struct Wanted_(int Goal, Mode Mode, bool Back, int From, int To, byte Wealth, Purpose Why, float Weight, float Meters, float Seconds, int Station, int Other, int Stop);
    /// <summary>Chance, the same from count to count for the same street and the same day.</summary>
    struct Dice { ulong _x; public Dice(ulong seed) => _x = seed * 0x9E3779B97F4A7C15ul + 0x632BE59BD9B4E019ul; public float Next() { _x += 0x9E3779B97F4A7C15ul; ulong z = _x; z = (z ^ z >> 30) * 0xBF58476D1CE4E5B9ul; z = (z ^ z >> 27) * 0x94D049BB133111EBul; return (z >> 40) * (1f / (1 << 24)); } }

    /// <summary>Does "jobs" pieces of work on threads of its own that step back whenever the game itself needs the processor.</summary>
    static void Crew(int jobs, int threads, Action<int, int> work)
    {
        int next = -1; Exception bad = null; void Run(int me) { try { for (int j; (j = Interlocked.Increment(ref next)) < jobs && bad == null;) work(j, me); } catch (Exception e) { bad = e; } }
        var all = new Thread[Math.Min(jobs, threads)]; for (int i = 0; i < all.Length; i++) { int me = i; all[i] = new Thread(() => Run(me)) { IsBackground = true, Priority = ThreadPriority.BelowNormal }; all[i].Start(); } foreach (var t in all) t.Join(); if (bad != null) throw new AggregateException(bad);
    }

    /// <summary>
    /// What one wave added up to, kept until that wave thinks again. As long as no road and no stop changes, only as many waves choose anew in one count as there are people who change their mind anyway (Mixing), each of
    /// them in full, and the others go on as they decided last time: the same share of everybody moves, for a fifth of the work.
    /// </summary>
    sealed class WaveNote
    {
        public float[] Feet, Turns, Flow, FlowW, FlowR, FlowC, Mode; public int[] Road, Hoods, NewRoads, NewNodes /* Outlive.cs */; public readonly float[][] Bal = new float[4][], Arr = new float[3][]; public readonly Dictionary<int, float> Rides = new(); public readonly List<Trip> Trips = new(); public double Car, Foot, Rail;
    }
    /// <summary>Paper that goes from one count of this city to the next.</summary>
    sealed class Desks { public Tally[] Heaps; }
    readonly Desks _desks = new();
    /// <summary>For tests: every wave thinks again in every count, as before 7.1; and how many did in the last one.</summary>
    public static bool AllWaves; public static int WavesCounted;

    /// <summary>All ten waves of a very big city, everything about them that goes into the result, and the times between neighborhoods.</summary>
    static void CountBig(Snap s, TrafficResult r, int[] dests, int[] origins, float[][] sum, Action times, float[] outShare, List<Trip> trips, float[] bal, float[][] arr, out float cars, out float walked, out float railed)
    {
        int m = s.Edges, H = s.H, S = s.Stops.Count, threads = AllWaves ? Math.Max(1, System.Environment.ProcessorCount - 2) : Math.Max(1, System.Environment.ProcessorCount / 2) /* the other half is for the picture and everything else on this computer */, shares = threads * 2; var web = new Web(s); var goals = new Goals(s, web, dests); int G = goals.Count, none = web.N;
        // Neighborhoods are dealt out so that everybody has about as many streets. All streets of one are in the same hands, so nobody else writes into its rows.
        var by = origins.GroupBy(o => s.Dist[o]).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).ToArray(); var heaps = new Tally[shares]; var paper = s.Paper?.Heaps; Crew(shares, threads, (j, _) => heaps[j] = new Tally(m, G, s.TurnSize, paper != null && j < paper.Length ? paper[j] : null)); if (s.Paper != null) s.Paper.Heaps = heaps; foreach (var g in by) { var h = heaps.MinBy(x => x.Work); h.Hoods.Add(g.Key); h.Work += g.Count(); }
        int WaveOf(int o) => (int)(((uint)s.Id[o] * 2654435761u) >> 12) % Waves; int TasteFor(int hood) => 1 + (int)((uint)hood * 2654435761u >> 24) % 96; var idOf = s.HoodAt.ToDictionary(q => q.Value, q => q.Key); var streets = new int[shares][][]; for (int j = 0; j < shares; j++) { var mine = heaps[j].Hoods.SelectMany(h => by.First(g => g.Key == h)).OrderBy(o => TasteFor(idOf.GetValueOrDefault(s.Dist[o]))).ThenBy(o => s.Dist[o]).ThenBy(o => o).ToArray(); streets[j] = Enumerable.Range(0, Waves).Select(b => mine.Where(o => WaveOf(o) == b).ToArray()).ToArray(); }
        float[] flow = null, flowW = null, flowR = null, flowC = null, mode = null; var ids = new int[H]; Array.Fill(ids, -1); foreach (var (id, at) in s.HoodAt) ids[at] = id; var desks = new Counter[threads]; float outJobs = s.Exits.Count > 0 ? s.OutJobs : 0;
        var notes = s.Was != null && !AllWaves ? (WaveNote[])s.Was.Clone() : new WaveNote[Waves]; bool keep = notes[0] != null; int count = keep ? Math.Clamp((int)MathF.Ceiling(Waves * s.Mix - 0.01f), 1, Waves) : Waves; float mix = Math.Min(1, s.Mix * Waves / count); s.Part = count / (float)Waves; WavesCounted = count;
        if (keep) for (int i = 0; i < m; i++) if (s.Res[i] > 0.5f) { r.Commute[i] = s.WasCommute[i]; r.Jobless[i] = s.WasJobless[i]; r.JobsNear[i] = s.WasNear[i]; }
        for (int turn = 0; turn < count; turn++)
        {
            int wv = (s.FirstWave + turn) % Waves; times(); goals.Clock(s); var note = notes[wv] = new WaveNote { Feet = new float[m * 2], Turns = new float[s.TurnSize], Flow = flow = new float[H * H], FlowW = flowW = new float[H * H], FlowR = flowR = new float[H * H], FlowC = flowC = new float[H * H], Mode = mode = new float[H * 8], Road = goals.Road, Hoods = ids }; foreach (var d in desks) if (d != null) d.Taste = -1;
            Crew(shares, threads, (j, me) => { var h = heaps[j]; foreach (var c in h.Cars) Array.Clear(c); var d = desks[me] ??= new Counter(web, G, S); foreach (int o in streets[j][wv]) Street(o, h, d, wv); });
            // Only part of the wave changes its mind at once, unless this is the first time anyone drives here.
            Crew(threads, threads, (j, _) => { int a = (int)((long)m * j / threads), b = (int)((long)m * (j + 1) / threads); for (int c = 0; c < 6; c++) { var w = s.Wave[c][wv]; var t = sum[c]; int dir = c & 1; for (int i = a; i < b; i++) { float n = 0; int x = i * 2 + dir; foreach (var h in heaps) n += h.Cars[c >> 1][x]; n = w[i] + (n - w[i]) * mix; t[i] += n - w[i]; w[i] = n; } } });
            foreach (var h in heaps)
            {
                note.Car += h.Car; note.Foot += h.Foot; note.Rail += h.Rail; h.Car = h.Foot = h.Rail = 0; note.Trips.AddRange(h.Trips); h.Trips.Clear(); foreach (var (k, f) in h.Rides) { CollectionsMarshal.GetValueRefOrAddDefault(note.Rides, k, out _) += f; } h.Rides.Clear();
                for (int c = 0; c < 3; c++) { Gather(ref note.Arr[c], h.Arr[c]); Gather(ref note.Bal[c + 1], h.Bal[c + 1]); }
            }
            Crew(threads, threads, (j, _) => { int a = (int)((long)m * 2 * j / threads), b = (int)((long)m * 2 * (j + 1) / threads), ta = (int)((long)s.TurnSize * j / threads), tb = (int)((long)s.TurnSize * (j + 1) / threads); foreach (var h in heaps) { Fast.Add(note.Feet.AsSpan(a, b - a), h.Feet.AsSpan(a, b - a)); Array.Clear(h.Feet, a, b - a); Fast.Add(note.Turns.AsSpan(ta, tb - ta), h.Turns.AsSpan(ta, tb - ta)); Array.Clear(h.Turns, ta, tb - ta); } });
        }
        static void Gather(ref float[] to, float[] from) { to ??= new float[from.Length]; Fast.Add(to, from); Array.Clear(from); }
        r.Notes = notes; r.NextWave = (s.FirstWave + count) % Waves;
        double tc = 0, tw = 0, tr = 0; foreach (var n in notes) { tc += n.Car; tw += n.Foot; tr += n.Rail; trips.AddRange(n.Trips); foreach (var (k, f) in n.Rides) r.RailOD[k] += f; for (int c = 0; c < 3; c++) for (int k = 0; k < n.Road.Length; k++) { arr[c][n.Road[k]] += n.Arr[c][k]; bal[n.Road[k] * 4 + c + 1] += n.Bal[c + 1][k]; } } cars = (float)tc; walked = (float)tw; railed = (float)tr;
        Crew(threads, threads, (j, _) => { int a = (int)((long)m * j / threads), b = (int)((long)m * (j + 1) / threads); foreach (var n in notes) for (int i = a; i < b; i++) { r.Walk0[i] += n.Feet[i * 2]; r.Walk1[i] += n.Feet[i * 2 + 1]; } a = (int)((long)s.TurnSize * j / threads); b = (int)((long)s.TurnSize * (j + 1) / threads); foreach (var n in notes) Fast.Add(r.Turn.AsSpan(a, b - a), n.Turns.AsSpan(a, b - a)); });
        FillNew(s, notes, r); // Neighborhoods come and go while a wave waits for its turn: its numbers go to the same ones, wherever they are in the list today.
        flow = new float[H * H]; flowW = new float[H * H]; flowR = new float[H * H]; flowC = new float[H * H]; mode = new float[H * 8]; foreach (var n in notes) { int was = n.Hoods.Length; var now = n.Hoods.Select(id => s.HoodAt.TryGetValue(id, out int at) ? at : -1).ToArray(); Crew(threads, threads, (j, _) => { for (int a = j; a < was; a += threads) { int na = now[a]; if (na < 0) continue; for (int k = 0; k < 8; k++) mode[na * 8 + k] += n.Mode[a * 8 + k]; for (int b = 0; b < was; b++) { int nb = now[b]; if (nb < 0) continue; int x = a * was + b, y = na * H + nb; flow[y] += n.Flow[x]; flowW[y] += n.FlowW[x]; flowR[y] += n.FlowR[x]; flowC[y] += n.FlowC[x]; } } }); }
        r.HoodMode = mode; Crew(threads, threads, (j, _) => { for (int a = j; a < H; a += threads) for (int b = 0; b < H; b++) { int x = a * H + b, y = b * H + a; r.FlowWork[x] = flowW[x] + flowW[y]; r.FlowRide[x] = flowR[x] + flowR[y]; r.FlowCar[x] = flowC[x] + flowC[y]; r.FlowAll[x] = r.FlowWork[x] + flow[x] + flow[y]; } });

        void Street(int o, Tally p, Counter q, int wv)
        {
            int od = s.Dist[o], self = goals.Of[o]; var dice = new Dice((ulong)(uint)s.Seed << 32 | (uint)s.Id[o]); var go = q.Go; var back = q.Back; var feet = q.Feet; var time = q.Time; var draw = q.Draw; var wgt = q.Wgt; var ride = q.Ride; var on = q.On; var off = q.Off; float olen = s.Len[o] * 0.5f; bool one = s.OneWay[o];
            int taste = TasteFor(idOf.GetValueOrDefault(od)); if (q.Taste != taste) { q.Taste = taste; web.Price(0, taste, s.T0, s.T1, q.Out); web.Price(1, taste, s.P0, s.P1, q.In); }
            go.Clear(); go.Seed(web.B0[o], s.T0[o] * 0.5f, olen); if (!one) go.Seed(web.A1[o], s.T1[o] * 0.5f, olen); go.Run(web.First[0], q.Out, web.Links[0], goals.WorkAt, goals.AllWork, outJobs * 0.25f, web.Exits, null, 0);
            feet.Forget(); feet.Seed(web.A[o], olen, olen); feet.Seed(web.B[o], olen, olen); feet.Walk(web, s.Len, 2600);
            // Seconds to every goal by car, and by rail or bus for those with a stop near by.
            var l = go.L; for (int k = 0; k < G; k++) { float a = l[goals.Out0[k]].T + goals.T0[k], b = l[goals.Out1[k]].T + goals.T1[k]; time[k] = a <= b ? a < 1e8f ? a : 1e9f : b < 1e8f ? b : 1e9f; } if (self >= 0 && !s.Path[o]) time[self] = 15;
            bool rail = S > 0 && s.Near[o].Length > 0; if (rail || q.Rode) foreach (int k in goals.Near) ride[k] = 1e9f; q.Rode = rail;
            if (rail)
            {
                var near0 = s.Near[o]; Array.Fill(q.Best, 1e9f); for (int z = 0; z < near0.Length; z++) { int a = near0[z]; float t0 = s.NearFeet[o][z] / 1.35f + s.Stops.Wait[a]; var row = s.Stops.Time.AsSpan(a * S, S); for (int j = 0; j < S; j++) { float t = t0 + row[j]; if (t < q.Best[j] && j != a) { q.Best[j] = t; q.From[j] = a; } } }
                foreach (int k in goals.Near) { if (k == self) continue; int d = goals.Road[k]; var nd = s.Near[d]; var nf = s.NearFeet[d]; for (int z = 0; z < nd.Length; z++) { float t = q.Best[nd[z]] + nf[z] / 1.35f; if (t < ride[k]) { ride[k] = t; on[k] = q.From[nd[z]]; off[k] = nd[z]; } } }
            }
            r.JobsNear[o] = Draws(time, draw, goals.Jobs); if (rail) foreach (int k in goals.Near) if (ride[k] < 2400) draw[k] += time[k] < 1e8f ? 0.5f * BigPull(ride[k] - 45) : 0;
            double comT = 0, comN = 0, idle = 0, force = 0; int ex = -1; float te = float.MaxValue; foreach (int x in web.Exits) if (l[x].T < te) { te = l[x].T; ex = x; } float exits = 0; q.Asked.Clear(); q.Cars.Clear(); q.Walks.Clear(); q.Needs.Clear();
            // Work, by wealth: jobs pull in proportion to how many there are and how close they are, by car or by train.
            for (int w = 1; w <= 3; w++)
            {
                float ppl = s.Work[w][o]; if (ppl < 0.05f) continue; force += ppl; var (pull, kept) = Weigh(goals.Work[w], draw, goals.Fill[w], wgt, q.Block); float gx = ex >= 0 && te < 1e8f ? s.OutJobs * outShare[w] * 0.5f * MathF.Exp(-(te + 60) / 420f) : 0, all = pull + gx;
                if (all <= 1e-6f) { idle += ppl; comT += ppl * 2400; comN += ppl; continue; } float each = ppl / all; AddTo(p.Bal[w], goals.Work[w], draw, each); idle += (double)each * (pull - kept); float take = each * kept; comN += take; float part = Share(q, take, each, ref dice);
                foreach (var (k, many) in q.Picks) { float f = part * many; flowW[od * H + goals.Hood[k]] += f; Split(k, w, f, s.HasCar[o * 4 + w], out float fw, out float fr, out float fc); How(k, fr, fc); comT += fw * Math.Min(OnFoot(k), 3000) * 0.42f + fr * ride[k] * 0.8f + fc * (time[k] + 45 + goals.Search[k]); Walks(k, fw); Drives(k, fc / 1.15f, true); p.Arr[0][k] += fc / 1.15f; if (fr > 0) Board(k, fr); }
                if (gx > 0) { float f = ppl * gx / all / 1.15f; comT += f * (te + 240); comN += f; exits += f; p.Car += f; } if (take > 0) Sample(w, Purpose.Work, take, ppl > 25 ? 2 : 1);
                if (gx > 0 && dice.Next() < 0.5f) { int from = Home(w, out byte wealth); if (from != 0) q.Asked.Add(new(-1, Mode.Car, false, from, 0, wealth, Purpose.Work, ppl * gx / all, go.D[ex], te, 0, 0, -1)); }
            }
            // Shops and parks draw everyone, mostly from nearby. Shops where nobody finds a place to park lose out to the ones where they do.
            for (int b = 0; b < 3; b++)
            {
                float ppl = b == 2 ? s.Kids[o] : s.Res[o] * (b == 0 ? 0.42f : 0.12f); if (ppl <= 0.01f) continue; var (at, src) = goals.Free[b]; float reach = b == 0 ? 620f : b == 1 ? 480f : 560f; for (int i = 0; i < at.Length; i++) { int k = at[i]; float far = Math.Min(Far(k) + goals.Search[k] * 1.2f, OnFoot(k)); wgt[i] = far < 12000 ? -far / reach : -1e9f; }
                float pull = Exps(wgt, src, q.Block); if (pull <= 1e-5f) continue; if (b < 2) ppl *= Math.Min(1, pull / 4f); float part = Share(q, ppl, ppl / pull, ref dice, at);
                foreach (var (k, many) in q.Picks) { float f = part * many; flow[od * H + goals.Hood[k]] += f; Split(k, b == 2 ? 1 : 2, f, b == 2 ? 0.4f : s.HasCar[o * 4], out float fw, out float fr, out float fc, b != 2 /* a parent drives, that is no taxi */); How(k, fr, fc); Walks(k, fw); Drives(k, fc / 1.15f, false); if (b < 2) p.Arr[1 + b][k] += fc / 1.15f; if (fr > 0) Board(k, fr); }
                Sample(0, b == 0 ? Purpose.Shop : b == 1 ? Purpose.Leisure : Purpose.School, ppl, b == 0 ? 2 : 1);
            }
            if (force > 0.5) r.Jobless[o] = (float)(idle / force); r.Commute[o] = comN > 0 ? 3 + (float)(comT / comN) / 60f * Minute : 10;
            // Home again: only as far as anybody went.
            int left = 0; void Must(int n) { if (n != none && q.Need[n] == 0) { q.Need[n] = 1; q.Needs.Add(n); left++; } } foreach (int k in q.Cars) if (k != self) { Must(goals.In0[k]); Must(goals.In1[k]); } if (ex >= 0 && exits > 0) Must(ex);
            back.Clear(); back.Seed(web.A0[o], s.P0[o] * 0.5f, olen); if (!one) back.Seed(web.B1[o], s.P1[o] * 0.5f, olen); back.Run(web.First[1], q.In, web.Links[1], null, 0, 0, null, q.Need, left); foreach (int n in q.Needs) q.Need[n] = 0;
            Load(0); Load(1); foreach (int k in q.Cars) q.CarW[k] = q.CarO[k] = 0; LoadFeet(); foreach (var x in q.Asked) Draw(x);

            float Far(int k) { if (k == self) return s.Path[o] ? 1e9f : s.Len[o] * 0.33f; float a = l[goals.Out0[k]].T + goals.T0[k], b = l[goals.Out1[k]].T + goals.T1[k]; return a <= b ? a < 1e8f ? go.D[goals.Out0[k]] + goals.Half[k] : 1e9f : b < 1e8f ? go.D[goals.Out1[k]] + goals.Half[k] : 1e9f; }
            float OnFoot(int k) { int d = goals.Road[k]; return d == o ? s.Len[d] * 0.33f + s.Around[d] : !s.Walk[d] ? 1e9f : Math.Min(1e9f, Math.Min(feet.L[web.A[d]].T, feet.L[web.B[d]].T) + goals.Half[k]); }
            void How(int k, float byRide, float car) { int a = od * H + goals.Hood[k]; flowR[a] += byRide; flowC[a] += car; }
            void Drives(int k, float f, bool work) { if (f <= 0) return; if (q.CarW[k] == 0 && q.CarO[k] == 0) q.Cars.Add(k); (work ? q.CarW : q.CarO)[k] += f; }
            void Walks(int k, float f) { if (f <= 0) return; if (q.Foot[k] == 0) q.Walks.Add(k); q.Foot[k] += f; }
            // Walk, ride or drive: the words and the numbers are in Traffic.cs.
            void Split(int k, int wealth, float f, float own, out float walk, out float byRail, out float car, bool pays = true)
            {
                float wd = OnFoot(k), dist = Far(k); Pick(k, wealth, f * own, false, wd, dist, out walk, out byRail, out car, true); if (own < 0.999f) { Pick(k, wealth, f * (1 - own), true, wd, dist, out float w2, out float r2, out float c2, pays); walk += w2; byRail += r2; car += c2; }
                int at = od * 8; mode[at + 6] += f; mode[at + 7] += f * goals.Search[k]; mode[at] += walk; mode[at + 1] += byRail; mode[at + 2] += car; if (ride[k] < 5400 && time[k] < 1e8f) { mode[at + 3] += f; mode[at + 4] += f * ride[k]; mode[at + 5] += f * (time[k] + 45 + goals.Search[k]); }
            }
            void Pick(int k, int wealth, float f, bool noCar, float wd, float dist, out float walk, out float byRail, out float car, bool pays)
            {
                float w = wd < 2600 ? 0.94f * MathF.Exp(-MathF.Pow(wd / ((wealth == 1 ? 780f : wealth == 2 ? 620f : 460f) * (noCar ? 1.6f : 1)), 1.7f)) : 0; byRail = car = 0; if (dist >= 1e8f) { walk = f; return; } // only a path leads there
                walk = f * w; float rest = f - walk; if (!(ride[k] < 4000 && dist > 300)) { car = rest; return; }
                float drive = time[k] + 45 + (noCar ? 900 + (pays && !OldLift ? Fare(time[k], wealth) : 0) : goals.Search[k]), ur = MathF.Exp((drive - ride[k]) / 600f + (wealth == 1 ? 0.45f : wealth == 2 ? -0.10f : -0.85f)); byRail = rest * ur / (1 + ur); car = rest - byRail;
            }
            // Riders walk to the stop from home; the ride itself is counted between the stops.
            void Board(int k, float f) { CollectionsMarshal.GetValueRefOrAddDefault(p.Rides, on[k] * S + off[k], out _) += f; p.Rail += f; int e = s.Stops.Edge[on[k]], d = goals.Road[k]; if (e >= 0 && e != o) Steps(e, f); p.Feet[d * 2] += f * 0.3f; p.Feet[d * 2 + 1] += f * 0.3f; }

            // Every portion goes back along its way to the front door, those that meet add up. n is a junction, k the arc that leads there from home.
            void Load(int dir)
            {
                var tree = dir == 0 ? go : back; var lab = tree.L; var links = web.Links[dir]; var work = p.Cars[dir]; var other = p.Cars[2]; var acc = q.Acc; int root = dir == 0 ? web.B0[o] : web.B1[o]; if (tree.Count == 0 && q.Cars.Count == 0) return;
                foreach (int k in q.Cars)
                {
                    float vw = q.CarW[k], vo = q.CarO[k], v = vw + vo; int d = goals.Road[k]; p.Car += v * 0.5f; if (k == self) { int second = d * 2 + (one ? 0 : 1); work[d * 2] += vw * 0.3f; other[d * 2] += vo * 0.3f; work[second] += vw * 0.3f; other[second] += vo * 0.3f; continue; }
                    int na = dir == 0 ? goals.Out0[k] : goals.In0[k], nb = dir == 0 ? goals.Out1[k] : goals.In1[k]; bool viaA = dir == 0 ? lab[na].T + goals.T0[k] <= lab[nb].T + goals.T1[k] : lab[na].T + goals.P1[k] <= lab[nb].T + goals.P0[k]; int n = viaA ? na : nb; if (lab[n].T >= 1e8f) continue; acc[n].w += vw; acc[n].o += vo; Turn(n, lab[n].Pred, viaA ? s.LegA[d] : s.LegB[d], v);
                    int x = d * 2 + (dir == 0 == viaA ? 0 : 1); work[x] += vw * 0.6f; other[x] += vo * 0.6f;
                }
                if (exits > 0 && lab[ex].T < 1e8f) acc[ex].w += exits;
                for (int i = tree.Count - 1; i >= 0; i--)
                {
                    int n = tree.Order[i]; var (vw, vo) = acc[n]; if (vw + vo <= 0) continue; acc[n] = default; int k = lab[n].Pred; if (k < 0) { int x = o * 2 + (dir == 0 == (n == root) ? 0 : 1); work[x] += vw * 0.6f; other[x] += vo * 0.6f; continue; }
                    ref readonly var a = ref links[k]; ref var to = ref acc[a.From]; to.w += vw; to.o += vo; if (a.Slot < 0) continue; work[a.Slot] += vw; other[a.Slot] += vo; Turn(a.From, lab[a.From].Pred, a.LegFrom, vw + vo);
                }
                void Turn(int n, int pred, int far, float v)
                {
                    int legs = web.Legs[n]; if (legs < 3) return; if (pred >= 0 && links[pred].Slot < 0) { n = links[pred].From; pred = lab[n].Pred; } int home = pred < 0 ? n == root ? s.LegB[o] : s.LegA[o] : links[pred].LegTo; if (home < 0 || far < 0) return; p.Turns[web.TurnAt[n] + (dir == 0 ? home * legs + far : far * legs + home)] += v;
                }
            }
            // Out and home again on the same way, so both directions get the same number.
            void Steps(int d, float v)
            {
                p.Foot += v; if (d == o) { p.Feet[d * 2] += v * 0.3f; p.Feet[d * 2 + 1] += v * 0.3f; return; } int a = web.A[d], b = web.B[d], n = feet.L[a].T <= feet.L[b].T ? a : b; if (feet.L[n].T >= 1e8f) return; q.Steps[n] += v; p.Feet[d * 2] += v * 0.6f; p.Feet[d * 2 + 1] += v * 0.6f;
            }
            void LoadFeet()
            {
                foreach (int k in q.Walks) { Steps(goals.Road[k], q.Foot[k]); q.Foot[k] = 0; }
                for (int i = feet.Count - 1; i >= 0; i--) { int n = feet.Order[i]; float v = q.Steps[n]; if (v <= 0) continue; q.Steps[n] = 0; int k = feet.L[n].Pred; if (k < 0) { p.Feet[o * 2] += v * 0.6f; p.Feet[o * 2 + 1] += v * 0.6f; continue; } int x = web.WSlot[k], e = x >> 1; p.Feet[x] += v; p.Feet[x ^ 1] += v; q.Steps[(x & 1) == 0 ? web.A[e] : web.B[e]] += v; }
            }

            // A trip or two out of the portions, for the cars and people one can see.
            void Sample(int w, Purpose why, float ppl, int count)
            {
                int all = 0; foreach (var (_, many) in q.Picks) all += many; for (int c = 0; c < count && all > 0; c++)
                {
                    int u = Math.Min(all - 1, (int)(dice.Next() * all)), k = -1; foreach (var (at, many) in q.Picks) { k = at; u -= many; if (u < 0) break; } int from = Home(w, out byte wealth), to = Door(goals.Road[k], why); if (from == 0 || to == 0) continue; int rich = Math.Max((int)wealth, 1);
                    float wd = OnFoot(k), dist = Far(k), own = why == Purpose.School ? 0.4f : s.HasCar[o * 4 + rich]; Pick(k, rich, own, false, wd, dist, out float fw, out float fr, out _, true); if (own < 0.999f) { Pick(k, rich, 1 - own, true, wd, dist, out float w2, out float r2, out _, true); fw += w2; fr += r2; }
                    float z = dice.Next(); var by = z < fw ? Mode.Walk : z < fw + fr ? Mode.Rail : Mode.Car; int stop = by == Mode.Rail ? s.Stops.Edge[on[k]] : -1; if (by == Mode.Rail && stop < 0) continue; if (by == Mode.Car && q.CarW[k] == 0 && q.CarO[k] == 0 && k != self) continue;
                    q.Asked.Add(new(k, by, dice.Next() < 0.5f, from, to, wealth, why, ppl / count, by == Mode.Walk ? wd : dist, by == Mode.Walk ? wd / 1.35f : by == Mode.Rail ? ride[k] : time[k], by == Mode.Rail ? s.Stops.House[on[k]] : 0, by == Mode.Rail ? s.Stops.House[off[k]] : 0, stop));
                }
            }
            void Draw(Wanted_ x)
            {
                bool ret = x.Back; Trip t = x.Goal < 0 ? Way(go, 0, ex, -1, false) : x.Mode == Mode.Walk ? OnFeet(goals.Road[x.Goal]) : x.Mode == Mode.Rail ? OnFeet(x.Stop) : ByCar(x.Goal); if (t == null) return;
                t.From = ret ? x.To : x.From; t.To = ret ? x.From : x.To; t.Wealth = x.Wealth; t.Mode = x.Mode == Mode.Rail ? Mode.Walk : x.Mode; t.Ride = x.Mode == Mode.Rail; if (t.Ride) { t.Station = x.Station; t.Other = x.Other; t.Ends = !ret; } t.Purpose = x.Why; t.Back = ret; t.Weight = x.Weight; t.Meters = x.Meters; t.Seconds = x.Seconds; p.Trips.Add(t);
                Trip ByCar(int k)
                {
                    int d = goals.Road[k]; if (k == self) return new Trip { Edges = new[] { s.Id[d] }, Dirs = new[] { (byte)(one ? 0 : dice.Next() < 0.5f ? 0 : 1) } }; var lab = (ret ? back : go).L;
                    bool viaA = ret ? lab[goals.In0[k]].T + goals.P1[k] <= lab[goals.In1[k]].T + goals.P0[k] : lab[goals.Out0[k]].T + goals.T0[k] <= lab[goals.Out1[k]].T + goals.T1[k]; int n = ret ? viaA ? goals.In0[k] : goals.In1[k] : viaA ? goals.Out0[k] : goals.Out1[k]; return lab[n].T >= 1e8f ? null : Way(ret ? back : go, ret ? 1 : 0, n, d, viaA);
                }
                Trip Way(Quick tree, int dir, int n, int last, bool viaA)
                {
                    var lab = tree.L; var links = web.Links[dir]; int many = last < 0 ? 1 : 2; for (int a = n; lab[a].Pred >= 0; a = links[lab[a].Pred].From) if (links[lab[a].Pred].Slot >= 0) many++; var es = new int[many]; var ds = new byte[many]; int i = 0; void Put(int slot) { int at = dir == 0 ? many - 1 - i : i; es[at] = s.Id[slot >> 1]; ds[at] = (byte)(slot & 1); i++; }
                    if (last >= 0) Put(last * 2 + (dir == 0 == viaA ? 0 : 1)); while (lab[n].Pred >= 0) { ref readonly var a = ref links[lab[n].Pred]; if (a.Slot >= 0) Put(a.Slot); n = a.From; } Put(o * 2 + (dir == 0 ? n == web.B0[o] ? 0 : 1 : n == web.B1[o] ? 1 : 0)); return new Trip { Edges = es, Dirs = ds };
                }
                Trip OnFeet(int d)
                {
                    if (d == o) return new Trip { Edges = new[] { s.Id[d] }, Dirs = new[] { (byte)(dice.Next() < 0.5f ? 0 : 1) } }; int n = feet.L[web.A[d]].T <= feet.L[web.B[d]].T ? web.A[d] : web.B[d]; if (feet.L[n].T >= 1e8f) return null; var es = new List<int> { s.Id[d] }; var ds = new List<byte> { (byte)(n == web.A[d] ? 0 : 1) };
                    while (feet.L[n].Pred >= 0) { int x = web.WSlot[feet.L[n].Pred], e = x >> 1; es.Add(s.Id[e]); ds.Add((byte)(x & 1)); n = (x & 1) == 0 ? web.A[e] : web.B[e]; } es.Add(s.Id[o]); ds.Add((byte)(n == web.B[o] ? 0 : 1)); if (ret) for (int i = 0; i < ds.Count; i++) ds[i] ^= 1; else { es.Reverse(); ds.Reverse(); } return new Trip { Edges = es.ToArray(), Dirs = ds.ToArray() };
                }
            }
            int Home(int w, out byte wealth) { float all = 0; foreach (var b in s.Blds[o]) if (b.home && (w == 0 || b.wealth == w)) all += b.n; float u = dice.Next() * all; int id = 0; wealth = 1; foreach (var b in s.Blds[o]) if (b.home && (w == 0 || b.wealth == w)) { u -= b.n; id = b.id; wealth = b.wealth; if (u <= 0) break; } return id; }
            int Door(int e, Purpose why) { float V((int id, int n, byte wealth, bool home, float shop, float park, float seat) b) => b.home ? 0 : why == Purpose.Work ? b.n : why == Purpose.Shop ? b.shop : why == Purpose.School ? b.seat : b.park; float all = 0; foreach (var b in s.Blds[e]) all += V(b); float u = dice.Next() * all; int id = 0; foreach (var b in s.Blds[e]) { float v = V(b); if (v <= 0) continue; u -= v; id = b.id; if (u <= 0) break; } return id; }
        }
    }

    /// <summary>How long it takes from the middle of each neighborhood to every other one and off the map, the same ways on empty roads, and the one road on each of them that costs the most time.</summary>
    static void HoodTimesBig(Snap s, TrafficResult r, int nh)
    {
        var web = new Web(s); var arms = new Arm[web.To[0].Length]; web.Price(0, 0, s.T0, s.T1, arms); var links = web.Links[0]; int threads = Math.Max(1, System.Environment.ProcessorCount - 2); var node = s.HoodNode.Select(n => web.Of[n]).ToArray(); var desks = new (Quick tree, float[] empty, float[] late, int[] at)[threads];
        Crew(nh, threads, (i, me) =>
        {
            if (desks[me].tree == null) desks[me] = (new(web.N), new float[web.N], new float[web.N], new int[web.N]); var (tr, empty, lost, at) = desks[me]; tr.Clear(); tr.Seed(node[i], 0, 0); tr.Run(web.First[0], arms, links, null, 0, 0, null, null, 0); var l = tr.L; for (int j = 0; j < nh; j++) r.HoodTime[i * nh + j] = l[node[j]].T; float te = 3600; int ex = -1; foreach (int q in web.Exits) if (l[q].T < te) { te = l[q].T; ex = q; } r.HoodExit[i] = te;
            for (int k = 0; k < tr.Count; k++) { int n = tr.Order[k], a = l[n].Pred; if (a < 0) { empty[n] = lost[n] = 0; at[n] = -1; continue; } int u = links[a].From, x = links[a].Slot; empty[n] = empty[u]; lost[n] = lost[u]; at[n] = at[u]; if (x < 0) continue; int e = x >> 1; bool fwd = (x & 1) == 0; float free = s.Free[e] + (fwd ? s.D0[e] : s.D1[e]), late = (fwd ? s.T0[e] : s.T1[e]) - free; empty[n] += free; if (late > lost[n]) { lost[n] = late; at[n] = e; } }
            void Keep(int to, int slot) { if (to < 0 || l[to].T > 1e8f) { r.HoodChoke[slot] = -1; return; } r.HoodEmpty[slot] = empty[to]; r.HoodLate[slot] = Math.Max(0, l[to].T - empty[to]); r.HoodChoke[slot] = at[to] < 0 ? -1 : s.Id[at[to]]; } for (int j = 0; j < nh; j++) Keep(node[j], i * (nh + 1) + j); Keep(ex, i * (nh + 1) + nh);
        });
    }

    /// <summary>How much every goal pulls by car (Pull), and the sum of the jobs in reach.</summary>
    static float Draws(float[] time, float[] draw, float[] jobs)
    {
        int n = time.Length, i = 0, v = Vector<float>.Count; var sum = Vector<float>.Zero; float far = Patience * 5.24f; var a = new Vector<float>(-1 / Patience); var b = new Vector<float>(-1 / far); var c = new Vector<float>(0.025f); var most = new Vector<float>(1e5f);
        for (; i <= n - v; i += v) { var t = Vector.Min(new Vector<float>(time, i), most); var e = Vector.Exp(t * a); (e + c * Vector.Exp(t * b)).CopyTo(draw, i); sum += e * new Vector<float>(jobs, i); } float near = Vector.Sum(sum); for (; i < n; i++) { float e = MathF.Exp(-time[i] / Patience); draw[i] = e + 0.025f * MathF.Exp(-time[i] / far); near += e * jobs[i]; } return near;
    }
    /// <summary>What everybody wants (work x draw), what of it is left after the places are full, added up in blocks of 64 for Share.</summary>
    static (float all, float kept) Weigh(float[] work, float[] draw, float[] fill, float[] wgt, float[] block)
    {
        int n = work.Length, v = Vector<float>.Count; double all = 0, kept = 0; for (int b = 0, q = 0; b < n; b += 64, q++) { int end = Math.Min(b + 64, n), i = b; var sa = Vector<float>.Zero; var sk = Vector<float>.Zero; for (; i <= end - v; i += v) { var g = new Vector<float>(work, i) * new Vector<float>(draw, i); sa += g; g *= new Vector<float>(fill, i); sk += g; g.CopyTo(wgt, i); } float a = Vector.Sum(sa), k = Vector.Sum(sk); for (; i < end; i++) { float g = work[i] * draw[i]; a += g; g *= fill[i]; k += g; wgt[i] = g; } all += a; kept += k; block[q] = k; } return ((float)all, (float)kept);
    }
    /// <summary>wgt = e^wgt x src, added up in blocks of 64.</summary>
    static float Exps(float[] wgt, float[] src, float[] block)
    {
        int n = src.Length, v = Vector<float>.Count; double all = 0; var least = new Vector<float>(-80); for (int b = 0, q = 0; b < n; b += 64, q++) { int end = Math.Min(b + 64, n), i = b; var s = Vector<float>.Zero; for (; i <= end - v; i += v) { var x = new Vector<float>(wgt, i); var g = Vector.ConditionalSelect(Vector.GreaterThan(x, least), Vector.Exp(x) * new Vector<float>(src, i), Vector<float>.Zero); g.CopyTo(wgt, i); s += g; } float a = Vector.Sum(s); for (; i < end; i++) { wgt[i] = wgt[i] > -80 ? MathF.Exp(wgt[i]) * src[i] : 0; a += wgt[i]; } block[q] = a; all += a; } return (float)all;
    }
    static void AddTo(float[] to, float[] a, float[] b, float k) => Fast.Add(to, a, b, k);
    /// <summary>Deals out "trips" in equal portions over the goals, each getting as many as its weight allows, and returns the size of one. The portions lie at even distances along the list, so the whole comes out right and every part of town gets its due.</summary>
    static float Share(Counter q, float trips, float each, ref Dice dice, int[] names = null)
    {
        q.Picks.Clear(); if (trips <= 0) return 0; float part = Math.Max(trips / Portions, Math.Min(Portion, trips / 16)), step = part / each; int n = names?.Length ?? q.Wgt.Length; double next = dice.Next() * step, sum = 0;
        for (int b = 0, z = 0; b < n; b += 64, z++) { double after = sum + q.Block[z]; if (after <= next) { sum = after; continue; } int end = Math.Min(b + 64, n); for (int i = b; i < end; i++) { sum += q.Wgt[i]; if (sum <= next) continue; int many = 1 + (int)((sum - next) / step); next += (double)many * step; if (next <= sum) { next += step; many++; } q.Picks.Add((names == null ? i : names[i], many)); } sum = after; } return part;
    }
}
