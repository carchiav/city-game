using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// A neighborhood: connected streets that belong together. Its borders follow how much goes on, what kind of place it is and the
/// big roads around it, and shift as the city changes (HoodShapes.cs). It has its own workers, jobs, wages, schooling, spending
/// and demand, and trades people with the neighborhoods around it by travel time.
/// </summary>
public sealed class Hood
{
    public int Id, Index; public string Name; public Vector2 Center; public readonly List<RoadEdge> Edges = new();
    public readonly float[] Pop = new float[4], Workers = new float[3], Offered = new float[3], Filled = new float[3], Jobless = new float[3], Vacant = new float[3], Wage = { 1, 1, 1 }, Income = { 1, 1, 1 };
    public readonly float[] Supply = new float[(int)Dev.Count], Room = new float[(int)Dev.Count], Want = new float[(int)Dev.Count], Bar = new float[(int)Dev.Count], Staffed = Enumerable.Repeat(1f, (int)Dev.Count).ToArray();
    public readonly float[] JobsW = new float[4]; public float TownHomes, TownJobs, People, Jobs, Labour, Employed, Unemployed, Education = 40, Kids, InSchool, Land, Exit = 600, Span, /* people from here who work beyond the map */ Away; public double Born = -1e6; /* its streets have changed since Going, what goes on along them, and Span were added up */ internal bool Moved = true; internal float Going; /// <summary>How badly each thing is missing here, 0 to 1 (Needs.cs).</summary>
    public readonly float[] Need = new float[(int)NeedKind.Count], Seen = new float[(int)NeedKind.Count]; public float Homes, Trips; public int Buildings; /// <summary>How people here get around: shares of all trips on foot, by transit and by car.</summary>
    public float OnFoot, Riding, Driving = 1; /* share of people near a stop, slowly */ public float Rides; /// <summary>Cars a home owns, homes without one, and minutes door to door by transit and by car, for trips both could make.</summary>
    public float CarsAHome = 1.5f, WithoutCar, RideMin, DriveMin; /// <summary>Minutes people from here spend looking for a place to park where they are going.</summary>
    public float SearchMin; /// <summary>Whether the warning of a jam here was up at the last look.</summary>
    public bool Jammed;
    /// <summary>All its numbers in one row, or taken over from one, for playing together.</summary>
    public float[] Numbers(float[] from)
    {
        float[][] all = { Pop, Workers, Offered, Filled, Jobless, Vacant, Wage, Income, Supply, Room, Want, Bar, Staffed, JobsW, Need, Seen }; int n = all.Sum(a => a.Length), i = n;
        if (from == null) { var r = new float[n + 28]; int k = 0; foreach (var a in all) { a.CopyTo(r, k); k += a.Length; } foreach (float x in new[] { TownHomes, TownJobs, People, Jobs, Labour, Employed, Unemployed, Education, Kids, InSchool, Land, Exit, Away, Homes, Trips, Buildings, OnFoot, Riding, Driving, Rides, CarsAHome, WithoutCar, RideMin, DriveMin, SearchMin, Center.X, Center.Y, Span }) r[i++] = x; return r; }
        if (from.Length != n + 28) return null; int q = 0; foreach (var a in all) { Array.Copy(from, q, a, 0, a.Length); q += a.Length; }
        TownHomes = from[i++]; TownJobs = from[i++]; People = from[i++]; Jobs = from[i++]; Labour = from[i++]; Employed = from[i++]; Unemployed = from[i++]; Education = from[i++]; Kids = from[i++]; InSchool = from[i++]; Land = from[i++]; Exit = from[i++]; Away = from[i++]; Homes = from[i++]; Trips = from[i++]; Buildings = (int)from[i++]; OnFoot = from[i++]; Riding = from[i++]; Driving = from[i++]; Rides = from[i++]; CarsAHome = from[i++]; WithoutCar = from[i++]; RideMin = from[i++]; DriveMin = from[i++]; SearchMin = from[i++]; Center = new(from[i++], from[i++]); Span = from[i++]; return from;
    }
    public float JoblessOf(int wealth) => wealth == 1 ? .8f * Jobless[0] + .2f * Jobless[1] : wealth == 2 ? .7f * Jobless[1] + .3f * Jobless[2] : Jobless[2];
    public float IncomeOf(int wealth) => wealth == 1 ? .8f * Income[0] + .2f * Income[1] : wealth == 2 ? .7f * Income[1] + .3f * Income[2] : Income[2];
    /// <summary>What a resident of this class has to spend, against a normal year.</summary>
    public float Spending(int wealth) => IncomeOf(wealth) * (1 - 0.75f * JoblessOf(wealth));
}

public sealed partial class City
{
    public readonly List<Hood> Hoods = new(); readonly Dictionary<int, Hood> _hoodById = new(); readonly Dictionary<int, int> _hoodMemo = new(); int _hoodRoads = -1, _nextHood = 1;
    public Hood HoodOf(Building b) => b.Edge?.Hood; public Hood HoodById(int id) => _hoodById.GetValueOrDefault(id);

    /// <summary>How well a job far away still counts as one you could take. Rather a long trip than no work at all.</summary>
    static float Reach(float t, float far) => MathF.Exp(-t / far) + 0.10f * MathF.Exp(-t / (far * 7.14f));

    /// <summary>Seconds by road from one neighborhood to another, from the last traffic run, or a guess for new ones.</summary>
    float HoodTime(Hood a, Hood b)
    {
        if (a == b) return 45; if (Traffic.HoodTime != null && Traffic.HoodAt.TryGetValue(a.Id, out int i) && Traffic.HoodAt.TryGetValue(b.Id, out int j)) { float t = Traffic.HoodTime[i * Traffic.HoodAt.Count + j]; if (t < 1e8f) return 25 + t; if (Traffic.HoodAt.Count > 0) return 1e9f; } return 25 + a.Center.DistanceTo(b.Center) / 8f;
    }

    // ------------------------------------------------------------ what each neighborhood has

    /// <summary>What each kind wants in all; 0 in a town, 1 in a city of 80,000 and more, where demand is worked out more carefully; and floors that stand empty and fill up before anybody builds new ones.</summary>
    readonly float[] Wanted = new float[(int)Dev.Count]; float Grown => Math.Clamp((Population - 20000) / 60000f, 0, 1); public readonly float[] Spare = new float[(int)Dev.Count];
    void HoodCensus() { UpdateHoods(); HoodPeople(); HoodPlots(); }
    /// <summary>Who lives and works in each neighborhood.</summary>
    void HoodPeople()
    {
        Array.Clear(Spare); float grown = Grown; if (grown > 0) foreach (var b in _grown) if (!b.IsHome && b.State == BuildState.Active) Spare[(int)b.Dev] += b.Capacity * Math.Max(0, 0.8f - b.Occupancy) * grown; float work = WorkShare; foreach (var h in Hoods) { Array.Clear(h.Pop); Array.Clear(h.Workers); Array.Clear(h.Offered); Array.Clear(h.Supply); Array.Clear(h.JobsW); h.TownHomes = h.TownJobs = h.People = h.Jobs = h.Kids = h.InSchool = h.Land = 0; h.Education = 0; }
        foreach (var b in Buildings.Values)
        {
            var h = HoodOf(b); if (h == null || b.Base || b.State == BuildState.Abandoned) continue; int c = b.Count; if (b.Civic == null) h.Supply[(int)b.Dev] += b.State == BuildState.Construction ? b.Capacity * 0.9f : b.Capacity * Math.Max(b.Occupancy, b.IsHome ? 0.75f : Mathf.Lerp(0.75f, 0.45f, Grown)); if (b.State != BuildState.Active || c == 0) continue;
            if (b.Zone == Zone.ComHigh) { if (b.IsHome) h.TownHomes += c; else h.TownJobs += c * 1.4f; }
            if (b.IsHome)
            {
                h.Pop[b.Wealth] += c; h.People += c; h.Education += b.Education * c; h.Land += LandValue[W.SimIndex(b.Center.X, b.Center.Y)] * c; float l = c * work, hs = Diploma(b.Education), col = Math.Min(hs, Degree(b.Education)); h.Workers[2] += l * col; h.Workers[1] += l * (hs - col); h.Workers[0] += l * (1 - hs);
                for (int lv = 0; lv < 2; lv++) { float k = Pupils(b, lv); h.Kids += k; h.InSchool += k * b.Schooled[lv]; }
            }
            else { var n = NeedsOf(b); for (int k = 0; k < 3; k++) h.Offered[k] += c * n[k]; h.Jobs += c; for (int w = 1; w <= 3; w++) h.JobsW[w] += c * JobShare(b, w); }
        }
        foreach (var h in Hoods) { if (h.People > 0) { h.Education /= h.People; h.Land /= h.People; } else h.Education = Education; h.Labour = h.Workers[0] + h.Workers[1] + h.Workers[2]; if (h.Name == null && h.People + h.Jobs > 60) h.Name = NameHood(h); }
    }
    /// <summary>Zoned plots still free, by what could be built on them.</summary>
    void HoodPlots()
    {
        foreach (var h in Hoods) Array.Clear(h.Room);
        RefreshFree(); for (int z = 1; z < (int)Zone.Count; z++)
        {
            var kinds = Lots.ByZone[z]; if (kinds.Length == 0) continue; var least = _leastLots[z] ??= kinds.Select(d => LeastLots((Zone)z, d)).ToArray(); Strip st = null;
            foreach (var c in _free[z]) { var h = c.St.E.Hood; if (h == null || c.B != null && c.B.State != BuildState.Abandoned) continue; if (c.St != st) { st = c.St; FreeDepths(st, (Zone)z); } for (int k = 0; k < kinds.Length; k++) if ((c.Asked is not { } ask || Lots.Makes((Zone)z, kinds[k], ask)) && (!RealRoom || HasRoom(c.Col, st.Cols, least[k]))) h.Room[(int)kinds[k]]++; }
        }
    }
    /// <summary>
    /// A gap of a plot or two between finished lots is no room for a workshop. An old, big city has thousands of them; counted as free plots they drew most of what the city wanted to places where nothing can stand,
    /// and the neighborhoods that do have such buildings and real room looked full. Only plots where the smallest lot of a kind fits count. For tests: off counts every empty plot, as up to 4.4.
    /// </summary>
    public static bool RealRoom = true; static readonly (int w, int d)[][][] _leastLots = new (int, int)[(int)Zone.Count][][]; int[] _freeDepth = new int[64];
    static (int w, int d)[] LeastLots(Zone z, Dev d) { var l = Sizes(z, d).Select(x => (x.w0, x.d0)); if (Dense(z)) l = l.Concat(TallKinds(z, d).Select(k => { var (w0, _, d0, _) = Lots.SizeWish(k.look, k.s0); return (w0, d0); })); return l.Distinct().ToArray(); }
    /// <summary>For each plot along a street, how far back the ground of this zone is free.</summary>
    void FreeDepths(Strip st, Zone z) { if (_freeDepth.Length < st.Cols) _freeDepth = new int[st.Cols * 2]; for (int c = 0; c < st.Cols; c++) { int r = 0; while (r < Strip.Rows && st.At(c, r) is { } x && x.Zone == z && (x.B == null || x.B.State == BuildState.Abandoned)) r++; _freeDepth[c] = r; } }
    bool HasRoom(int col, int cols, (int w, int d)[] least)
    {
        foreach (var (w, d) in least) { if (_freeDepth[col] < d) continue; int run = 1; for (int c = col - 1; c >= 0 && run < w && _freeDepth[c] >= d; c--) run++; for (int c = col + 1; c < cols && run < w && _freeDepth[c] >= d; c++) run++; if (run >= w) return true; } return false;
    }
    // ------------------------------------------------------------ the labour market between neighborhoods

    /// <summary>
    /// Workers apply for jobs they are trained for, near ones first: applications(i to j) = workers(i) x jobs(j) e^(-time/210 s) / all jobs in reach.
    /// Each job takes one of its applicants; the rest try again among what is left, then one skill level down. Where few jobs
    /// can be reached, many never find one, so unemployment is a matter of where you live as well as what you learned.
    /// </summary>
    void Labour()
    {
        int H = Hoods.Count; float away = OutsideJobs(); Array.Clear(Workers); Array.Clear(Offered); Array.Clear(Filled); OutCommuters = InCommuters = Employed = 0; foreach (var h in Hoods) h.Away = 0; if (H == 0) { LabourForce = Unemployment = OpenJobs = 0; return; }
        var A = Access(); var ex = new float[H]; for (int i = 0; i < H; i++) ex[i] = Connections <= 0 ? 0 : Areas.Count > 0 ? ToAreas(Hoods[i], false) : MathF.Exp(-Hoods[i].Exit / 420f);
        var left = new float[H, 3]; var got = new float[H]; var pay = new float[H, 3]; var paid = new float[H, 3]; var job = new float[H]; var app = new float[H * H]; var ask = new float[H]; var rem = new float[H]; var toOut = new float[H]; var takes = new float[H]; var pays = new float[H]; var sums = new float[H]; var seeks = new bool[H];
        foreach (var h in Hoods) { h.Employed = 0; Array.Clear(h.Filled); }
        // Even in good times some people are between two jobs, a few more when the region is doing badly.
        float between = 0.032f * Math.Clamp(1.8f - 0.8f * Region, 0.8f, 1.4f);
        for (int k = 2; k >= 0; k--)
        {
            float outLeft = away * NeedsAway[k]; for (int i = 0; i < H; i++) { left[i, k] = Hoods[i].Workers[k] * (1 - between); rem[i] = 0; for (int q = k; q < 3; q++) rem[i] += left[i, q]; got[i] = rem[i]; job[i] = Hoods[i].Offered[k]; }
            for (int round = 0; round < 5; round++)
            {
                Array.Clear(ask); Array.Clear(toOut); Array.Clear(seeks); Array.Clear(sums); float outAsk = 0;
                for (int i = 0; i < H; i++)
                {
                    if (rem[i] < 0.02f) continue; var near = A.AsSpan(i * H, H); float pull = Fast.Dot(job, near); float ext = outLeft * ex[i], all = pull + ext; if (all < 0.01f) continue; float seek = rem[i] * (1 - MathF.Exp(-1.8f * all / Math.Max(1, rem[i])));
                    seeks[i] = true; Fast.Ask(app.AsSpan(i * H, H), ask, job, near, seek / all); toOut[i] = seek * ext / all; outAsk += toOut[i];
                }
                float of = Math.Min(1, outLeft / Math.Max(0.01f, outAsk)); for (int i = 0; i < H; i++) { float t = toOut[i] * of; if (t <= 0) continue; rem[i] -= t; OutCommuters += t; Hoods[i].Away += t; pay[i, k] += t * (0.9f + 0.15f * Region); paid[i, k] += t; } outLeft -= outAsk * of;
                for (int j = 0; j < H; j++) { takes[j] = ask[j] <= 0 ? 0 : Math.Min(1, job[j] / ask[j]); pays[j] = takes[j] * Hoods[j].Wage[k]; }
                for (int i = 0; i < H; i++) { if (!seeks[i]) continue; var row = app.AsSpan(i * H, H); float t = Fast.Dot(row, takes); if (t <= 0) continue; rem[i] -= t; paid[i, k] += t; pay[i, k] += Fast.Dot(row, pays); Fast.Add(sums, row, takes, 1); }
                for (int j = 0; j < H; j++) { job[j] = Math.Max(0, job[j] - sums[j]); Hoods[j].Filled[k] += sums[j]; }
            }
            // Whoever is left keeps looking one level down, whatever they trained for.
            for (int i = 0; i < H; i++) { float keep = got[i] > 0 ? Math.Clamp(rem[i] / got[i], 0, 1) : 0; Hoods[i].Employed += got[i] - rem[i]; for (int q = k; q < 3; q++) left[i, q] *= keep; }
        }
        // People from beyond the map take part of what stays open, where the roads bring them.
        if (Areas.Count > 0 && Connections > 0) for (int i = 0; i < H; i++) ex[i] = ToAreas(Hoods[i], true); float inn = OutsideWorkers(); for (int k = 0; k < 3; k++) { float some = inn * NeedsAway[k]; for (int round = 0; round < (Areas.Count > 0 ? 5 : 1) && some > 0.5f; round++) { float sum = 0; foreach (var h in Hoods) sum += Math.Max(0, h.Offered[k] - h.Filled[k]) * ex[h.Index]; if (sum <= 0.01f) break; float take = some / sum; if (Areas.Count == 0) take = Math.Min(1, take); /* by hand, as many come as are said to live there, as long as there is work, near the edge first */ foreach (var h in Hoods) { float t = Math.Max(0, h.Offered[k] - h.Filled[k]) * Math.Min(0.75f, ex[h.Index] * take); h.Filled[k] += t; InCommuters += t; some -= t; } } }

        for (int i = 0; i < H; i++) for (int k = 0; k < 3; k++) left[i, k] += Hoods[i].Workers[k] * between;
        OpenJobs = 0; float idle = 0; var lost = new float[3]; foreach (var h in Hoods)
        {
            int i = h.Index; h.Unemployed = 0; for (int k = 0; k < 3; k++)
            {
                h.Unemployed += left[i, k]; lost[k] += left[i, k]; h.Jobless[k] = Ease(h.Jobless[k], h.Workers[k] < 0.5f ? 0 : left[i, k] / h.Workers[k]); h.Vacant[k] = h.Offered[k] > 0.5f ? Math.Clamp(1 - h.Filled[k] / h.Offered[k], 0, 1) : 0; if (paid[i, k] > 0.05f) h.Income[k] = Ease(h.Income[k], pay[i, k] / paid[i, k]);
                Workers[k] += h.Workers[k]; Offered[k] += h.Offered[k]; Filled[k] += h.Filled[k]; OpenJobs += h.Offered[k] - h.Filled[k];
            }
            idle += h.Unemployed; Employed += h.Employed; for (int d = (int)Dev.CS1; d < (int)Dev.Count; d++) { float f = 0; for (int k = 0; k < 3; k++) f += Needs[d][k] * (1 - h.Vacant[k]); h.Staffed[d] += (f - h.Staffed[d]) * 0.06f; }
        }
        LabourForce = Workers[0] + Workers[1] + Workers[2]; Unemployment = LabourForce < 1 ? 0 : Math.Clamp(idle / LabourForce, 0, 0.95f); for (int k = 0; k < 3; k++) { SkillJobless[k] = Workers[k] < 1 ? 0 : Math.Clamp(lost[k] / Workers[k], 0, 0.95f); Vacant[k] = Offered[k] > 1 ? Math.Clamp(1 - Filled[k] / Offered[k], 0, 1) : 0; }
        for (int d = (int)Dev.CS1; d < (int)Dev.Count; d++) { float s = 0, n = 0; foreach (var h in Hoods) { s += h.Staffed[d] * h.Supply[d]; n += h.Supply[d]; } Staffed[d] = n > 0 ? s / n : 1; }
        static float Ease(float a, float b) => a + (b - a) * 0.2f;
    }
    /// <summary>How well each neighborhood reaches each other one, and two powers of it: how far people go for shops, and how far firms look for workers. Only a new traffic result or new borders change it, so it is kept until then.</summary>
    float[] _access = Array.Empty<float>(), _shopping = Array.Empty<float>(), _hiring = Array.Empty<float>(); object _accessOf; int _accessFor = -1;
    float[] Access()
    {
        int H = Hoods.Count; if (_accessOf == (object)Traffic && _accessFor == HoodVersion && _access.Length == H * H) return _access;
        float far = Patience; var a = new float[H * H]; var s = new float[H * H]; var w = new float[H * H]; Fast.InParts(H, (_, from, to) => { for (int i = from; i < to; i++) for (int j = 0; j < H; j++) { float x = Reach(HoodTime(Hoods[i], Hoods[j]), far); a[i * H + j] = x; s[i * H + j] = MathF.Pow(x, 2.2f); w[i * H + j] = MathF.Pow(x, 0.9f); } });
        (_accessOf, _accessFor, _shopping, _hiring) = (Traffic, HoodVersion, s, w); return _access = a;
    }

    /// <summary>Wages rise where jobs stay open and fall where people near by are out of work. Neighboring neighborhoods pull each other along.</summary>
    void WageMonth()
    {
        int H = Hoods.Count; if (H == 0 || _access.Length != H * H) return; var next = new float[H, 3]; Array.Clear(Wage); var n = new float[3];
        for (int j = 0; j < H; j++) for (int k = 0; k < 3; k++) { var h = Hoods[j]; float ww = 0, uu = 0, jj = 0, wg = 0; for (int i = 0; i < H; i++) { float a = _access[i * H + j]; ww += Hoods[i].Workers[k] * a; uu += Hoods[i].Workers[k] * Hoods[i].Jobless[k] * a; float o = Hoods[i].Offered[k] * a; jj += o; wg += o * Hoods[i].Wage[k]; } float u = ww > 0 ? uu / ww : 0, around = jj > 0 ? wg / jj : h.Wage[k]; next[j, k] = Math.Clamp(h.Wage[k] + 0.075f * h.Vacant[k] - 0.06f * Math.Max(0, u - 0.05f) - 0.055f * (h.Wage[k] - 1) + 0.02f * (Region - 1) + 0.08f * (around - h.Wage[k]), 0.7f, 1.6f); }
        for (int j = 0; j < H; j++) for (int k = 0; k < 3; k++) { Hoods[j].Wage[k] = next[j, k]; Wage[k] += next[j, k] * (Hoods[j].Offered[k] + 0.01f); n[k] += Hoods[j].Offered[k] + 0.01f; } for (int k = 0; k < 3; k++) Wage[k] /= n[k];
        float l = Math.Max(1, LabourForce), s = 0; foreach (var h in Hoods) for (int k = 0; k < 3; k++) s += h.Workers[k] * h.Income[k]; WageAvg = LabourForce < 1 ? 1 : s / l;
    }

    // ------------------------------------------------------------ demand

    /// <summary>
    /// Homes follow jobs, shops follow spending, offices and industry follow the workers who can reach them, each spread over
    /// the neighborhoods by travel time and by how much zoned room they have. The city's bars are the sum of its neighborhoods.
    /// </summary>
    float _trip = -1; void ComputeDemand()
    {
        int conn = 0, exits = 0; foreach (var n in Net.Nodes.Values) if (n.Outside && n.Legs.Length > 0) { exits++; conn += n.Legs[0].E.T.Rank >= 4 ? 3 : n.Legs[0].E.T.Rank == 3 ? 2 : 1; } Connections = conn; Exits = exits; int H = Hoods.Count; float pop = Population, share = WorkShare, outside = OutsideJobs();
        float capR = 0, capC = 0, capI = 0; foreach (var b in Buildings.Values) if (b.Civic != null && !b.Base && b.State == BuildState.Active) { capR += b.Civic.CapR; capC += b.Civic.CapC; capI += b.Civic.CapI; }
        float push = (1.05f + Math.Clamp((Rating - 40) / 200f, -0.10f, 0.14f)) * (0.55f + 0.45f * Region); foreach (var h in Hoods) Array.Clear(h.Want); var loose = new float[(int)Dev.Count]; // wanted, but nowhere zoned for it
        Access(); var add = new float[H];

        // Homes near work. In a big city people come for posts that somebody can really take: a desk that has stood empty for months draws only a few.
        // And where getting to work takes long all over a big city, fewer families want to come at all, until the roads and lines catch up.
        float big = Grown; _trip = _trip < 0 ? AvgCommute : _trip + (AvgCommute - _trip) * 0.05f; float Draw(Hood h) { float o = h.Offered[0] + h.Offered[1] + h.Offered[2], f = o < 1 ? 1 : Math.Clamp((h.Filled[0] + h.Filled[1] + h.Filled[2]) / o, 0, 1); return Mathf.Lerp(1, 0.35f + 0.65f * f, big); }
        float[] cap = { 0, 1e9f, 3500 + capR * 3 + conn * 600, 600 + capR * 1.3f + conn * 120 }, start = { 0, 240, 110, 10 }, outShare = { 0, 0.55f, 0.37f, 0.08f }; var size = new float[H];
        for (int w = 1; w <= 3; w++)
        {
            int d = w - 1; foreach (var h in Hoods) size[h.Index] = (h.Supply[0] + h.Supply[1] + h.Supply[2] + h.Room[d] * 5) * (w == 1 ? 1 : w == 2 ? 0.5f + h.Land : 0.15f + 1.7f * h.Land) + 0.01f;
            foreach (var h in Hoods) if (h.JobsW[w] > 0) Spread(h.Index, h.JobsW[w] * Draw(h) / share * push, _access, size, d); Settle(d); SpreadEven(outside * outShare[w] / share * push + start[w], size, d, true);
            // Fewer come where neighbours are out of work, more where pay is good and schools teach.
            float total = 0; foreach (var h in Hoods) { float hs = h.People > 0 ? Diploma(h.Education) : Diploma(Education), deg = h.People > 0 ? Degree(h.Education) : Degree(Education); h.Want[d] *= Math.Clamp(1 - 1.5f * Math.Max(0, h.JoblessOf(w) - 0.06f), 0.4f, 1) * (0.90f + 0.10f * h.IncomeOf(w)) * (w == 1 ? 1.12f - 0.22f * hs : w == 2 ? 0.82f + 0.36f * hs : 0.75f + 1.1f * deg); total += h.Want[d]; }
            total += loose[d]; Capped[d] = total > cap[w]; if (Capped[d]) Scale(d, cap[w] / total);
        }
        // Long trips keep newcomers away, all of them from 38 minutes on. Nobody who lives here is driven out by that alone.
        if (big > 0 && _trip > 24) { float want = 0, have = 0; for (int d = 0; d < 3; d++) { want += loose[d]; foreach (var h in Hoods) { want += h.Want[d]; have += h.Supply[d]; } } if (want > have) { float to = (have + (want - have) * Mathf.Lerp(1, Math.Clamp((38 - _trip) / 14, 0, 1), big)) / want; for (int d = 0; d < 3; d++) Scale(d, to); } }
        // Shops where the spending is
        for (int c = 0; c < 3; c++)
        {
            int d = (int)Dev.CS1 + c; foreach (var h in Hoods) size[h.Index] = h.Supply[d] + h.Room[d] * 3 + 0.001f; if (Hoods.All(h => h.Room[d] + h.Supply[d] <= 0)) { foreach (var h in Hoods) loose[d] += Buys(h, c) * push; loose[d] += c == 0 ? 24 : c == 1 ? 12 : 0; continue; }
            foreach (var h in Hoods) { float x = Buys(h, c) * push; if (x > 0.05f) Spread(h.Index, x, _shopping, size, d); } Settle(d); SpreadEven(c == 0 ? 24 : c == 1 ? 12 : 0, size, d, false);
        }
        // Offices and industry where the right workers are
        float capO = 1200 + capC * 1.6f + conn * 300, capInd = 700 + conn * 2600 + capI, com = 0; foreach (var h in Hoods) for (int d = (int)Dev.CS1; d <= (int)Dev.CO3; d++) com += h.Supply[d]; float free = LabourForce > 1 ? Math.Clamp(1 - (com * 0.92f + outside * 0.6f) / LabourForce, 0, 1) : 0, big2 = Math.Clamp((pop - 600) / Math.Max(1, pop), 0, 1), big3 = Math.Clamp((pop - 5000) / Math.Max(1, pop), 0, 1);
        var ind = new[] { (int)Dev.ID, (int)Dev.IM, (int)Dev.IHT }; foreach (int d in new[] { (int)Dev.CO2, (int)Dev.CO3, (int)Dev.ID, (int)Dev.IM, (int)Dev.IHT, (int)Dev.IR })
        {
            foreach (var h in Hoods) size[h.Index] = h.Supply[d] + h.Room[d] * 4 + 0.001f; bool none = Hoods.All(h => h.Room[d] + h.Supply[d] <= 0);
            foreach (var h in Hoods)
            {
                if (h.Labour <= 0) continue; float hs = (h.Workers[1] + h.Workers[2]) / h.Labour, deg = h.Workers[2] / h.Labour, hd = Math.Clamp(1.0f - hs * 0.85f, 0.08f, 0.85f), ht = Math.Clamp((deg - 0.07f) * 1.7f, 0, 0.60f);
                float x = (Dev)d switch { Dev.CO2 => h.People * big2 * 0.085f * (0.30f + 0.75f * hs + 0.5f * deg), Dev.CO3 => h.People * big3 * 0.17f * deg, Dev.IR => h.People * 0.006f, Dev.ID => h.Labour * free * push * hd, Dev.IM => h.Labour * free * push * Math.Max(0, 1 - hd - ht), _ => h.Labour * free * push * ht } * Region; if (d == (int)Dev.ID && TaxHoliday > 0) x *= 1.3f; if (none) loose[d] += x; else if (x > 0.02f) Spread(h.Index, x, _hiring, size, d);
            }
            Settle(d);
            float seed = (Dev)d switch { Dev.IR => 24, Dev.ID => 80, Dev.IM => 40, _ => 0 }; if (none) loose[d] += seed; else SpreadEven(seed, size, d, false);
        }
        float Total(int d) => Hoods.Sum(h => h.Want[d]) + loose[d]; float o2 = Total((int)Dev.CO2), o3 = Total((int)Dev.CO3), it = ind.Sum(Total);
        if (Capped[(int)Dev.CO2] = o2 > capO) Scale((int)Dev.CO2, capO / o2); if (Capped[(int)Dev.CO3] = o3 > capO * 0.8f) Scale((int)Dev.CO3, capO * 0.8f / o3); bool ic = it > capInd; foreach (int d in ind) { Capped[d] = ic; if (ic) Scale(d, capInd / it); }
        // Nobody opens a business that will find no staff: where workers are short all over the city, no more posts are wanted than there are hands for them.
        if (big > 0 && Offered[0] + Offered[1] + Offered[2] is var all && all > 1 && (Filled[0] + Filled[1] + Filled[2]) / all is var taken && taken < 0.92f)
        {
            float grown = 0, sum = 0; foreach (var b in _grown) if (!b.IsHome && b.State == BuildState.Active) grown += b.Count; for (int d = (int)Dev.CS1; d < (int)Dev.Count; d++) sum += Total(d); float most = Math.Max(0, LabourForce * 0.97f + InCommuters - Math.Max(0, all - grown) * taken); if (sum > most) for (int d = (int)Dev.CS1; d < (int)Dev.Count; d++) Scale(d, Mathf.Lerp(1, most / sum, big * Math.Min(1, (0.92f - taken) * 12)));
        }

        for (int d = 0; d < (int)Dev.Count; d++)
        {
            float tax = Math.Max(0, 1 - (Tax[d] - 9) * (Tax[d] > 9 ? 0.062f : 0.040f)), want = loose[d] * tax; foreach (var h in Hoods)
            {
                h.Want[d] *= tax * (d > (int)Dev.R3 ? 0.45f + 0.55f * h.Staffed[d] : 1); want += h.Want[d]; float gap = h.Want[d] - h.Supply[d]; h.Bar[d] += (Math.Clamp(gap / (h.Want[d] * 0.14f + 14), -1, 1) - h.Bar[d]) * 0.2f;
            }
            if (Boost) want += 6000 * Push; Wanted[d] = want; Demand[d] = want - Supply[d];
        }
        // Who finds no home of the kind they are after takes another one: most of what is missing is shared among all three.
        if (big > 0) { float want = Wanted[0] + Wanted[1] + Wanted[2], gap = Demand[0] + Demand[1] + Demand[2]; if (want > 1) for (int d = 0; d < 3; d++) Demand[d] = Mathf.Lerp(Demand[d], gap * Wanted[d] / want, 0.75f * big); }
        for (int d = 0; d < (int)Dev.Count; d++)
        {
            float want = Wanted[d]; DemandBar[d] += (Math.Clamp(Demand[d] / (want * 0.10f + 60), -1, 1) - DemandBar[d]) * 0.25f;
        }

        float Buys(Hood h, int c) { float p1 = h.Pop[1] * h.Spending(1), p2 = h.Pop[2] * h.Spending(2), p3 = h.Pop[3] * h.Spending(3); return c == 0 ? p1 * .095f + p2 * .045f : c == 1 ? p1 * .035f + p2 * .115f + p3 * .06f : p2 * .018f + p3 * .19f; }
        void Scale(int d, float f) { foreach (var h in Hoods) h.Want[d] *= f; loose[d] *= f; }
        void Spread(int from, float x, float[] near, float[] sz, int d) { var row = near.AsSpan(from * H, H); float sum = Fast.Dot(sz, row); if (sum <= 0) { loose[d] += x; return; } Fast.Add(add, sz, row, x / sum); }
        void Settle(int d) { foreach (var h in Hoods) h.Want[d] += add[h.Index]; Array.Clear(add); }
        void SpreadEven(float x, float[] sz, int d, bool exits) { float sum = 0; foreach (var h in Hoods) sum += sz[h.Index] * (exits ? MathF.Exp(-h.Exit / 420f) + 0.05f : 1); if (sum <= 0) { loose[d] += x; return; } foreach (var h in Hoods) h.Want[d] += x * sz[h.Index] * (exits ? MathF.Exp(-h.Exit / 420f) + 0.05f : 1) / sum; }
    }

    /// <summary>What workers here earn in a year, on average.</summary>
    public double PayOf(Hood h) => (h.Income[0] * h.Workers[0] * Here.Salary[0] + h.Income[1] * h.Workers[1] * Here.Salary[1] + h.Income[2] * h.Workers[2] * Here.Salary[2]) / Math.Max(1, h.Labour) * Prices;
    /// <summary>Journeys a day from one neighborhood to another, all purposes or to work only.</summary>
    /// <summary>How many of the trips between two neighborhoods, there and back, go by transit and by car. The rest walk.</summary>
    public (float ride, float car) How(Hood a, Hood b) { if (Traffic.FlowRide == null || !Traffic.HoodAt.TryGetValue(a.Id, out int i) || !Traffic.HoodAt.TryGetValue(b.Id, out int j)) return default; int n = Traffic.HoodAt.Count; return (Traffic.FlowRide[i * n + j] + Traffic.FlowRide[j * n + i], Traffic.FlowCar[i * n + j] + Traffic.FlowCar[j * n + i]); }
    public float Flow(Hood a, Hood b, bool work = false) { var f = work ? Traffic.FlowWork : Traffic.FlowAll; if (f == null || !Traffic.HoodAt.TryGetValue(a.Id, out int i) || !Traffic.HoodAt.TryGetValue(b.Id, out int j)) return 0; return f[i * Traffic.HoodAt.Count + j]; }
}