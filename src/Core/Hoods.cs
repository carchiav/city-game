using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// A neighborhood: connected road segments no more than half a mile across. It has its own workers, jobs, wages, schooling,
/// spending and demand, and trades people with the neighborhoods around it by travel time.
/// </summary>
public sealed class Hood
{
    public int Id, Index; public string Name; public Vector2 Center; public readonly List<RoadEdge> Edges = new();
    public readonly float[] Pop = new float[4], Workers = new float[3], Offered = new float[3], Filled = new float[3], Jobless = new float[3], Vacant = new float[3], Wage = { 1, 1, 1 }, Income = { 1, 1, 1 };
    public readonly float[] Supply = new float[(int)Dev.Count], Room = new float[(int)Dev.Count], Want = new float[(int)Dev.Count], Bar = new float[(int)Dev.Count], Staffed = Enumerable.Repeat(1f, (int)Dev.Count).ToArray();
    public readonly float[] JobsW = new float[4]; public float TownHomes, TownJobs, People, Jobs, Labour, Employed, Unemployed, Education = 40, Kids, InSchool, Land, Exit = 600;
    public float JoblessOf(int wealth) => wealth == 1 ? .8f * Jobless[0] + .2f * Jobless[1] : wealth == 2 ? .7f * Jobless[1] + .3f * Jobless[2] : Jobless[2];
    public float IncomeOf(int wealth) => wealth == 1 ? .8f * Income[0] + .2f * Income[1] : wealth == 2 ? .7f * Income[1] + .3f * Income[2] : Income[2];
    /// <summary>What a resident of this class has to spend, against a normal year.</summary>
    public float Spending(int wealth) => IncomeOf(wealth) * (1 - 0.75f * JoblessOf(wealth));
}

public sealed partial class City
{
    public const float HoodSize = 800; // metres: half a mile
    public readonly List<Hood> Hoods = new(); readonly Dictionary<int, Hood> _hoodById = new(); readonly Dictionary<int, int> _hoodMemo = new(); int _hoodRoads = -1, _nextHood = 1;
    public Hood HoodOf(Building b) => b.Edge?.Hood; public Hood HoodById(int id) => _hoodById.GetValueOrDefault(id);

    // ------------------------------------------------------------ drawing the borders

    /// <summary>Gives new road segments to the neighborhood they touch while it stays under half a mile across, or starts a new one.</summary>
    void UpdateHoods()
    {
        if (_hoodRoads == RoadsVersion) return; _hoodRoads = RoadsVersion; var all = Net.Edges.Values.Where(e => !e.T.Fast).OrderBy(e => e.Id).ToList(); var box = new Dictionary<Hood, Rect2>(); foreach (var h in Hoods) h.Edges.Clear();
        foreach (var e in all) { e.Hood ??= _hoodMemo.TryGetValue(e.Id, out int id) ? HoodById(id) : null; if (e.Hood != null) Put(e, e.Hood); }
        // Splitting a long road puts its pieces further out than its middle was. What no longer fits half a mile moves to a neighbour.
        foreach (var h in Hoods) if (h.Edges.Count > 1 && box.TryGetValue(h, out var r0) && (r0.Size.X > HoodSize || r0.Size.Y > HoodSize))
        {
            var keep = Window(Window(h.Edges, true), false); var set = new HashSet<RoadEdge>(keep); foreach (var e in h.Edges) if (!set.Contains(e)) { e.Hood = null; _hoodMemo.Remove(e.Id); }
            h.Edges.Clear(); box.Remove(h); foreach (var e in keep) Put(e, h);
        }
        List<RoadEdge> Window(List<RoadEdge> es, bool x)
        {
            float At(RoadEdge e) { var q = e.C.At(e.Length / 2); return x ? q.X : q.Y; } var o = es.OrderBy(At).ToList(); int bi = 0, bj = 0; float sum = 0, most = -1;
            for (int i = 0, j = 0; j < o.Count; j++) { sum += o[j].Length; while (At(o[j]) - At(o[i]) > HoodSize) sum -= o[i++].Length; if (sum > most) { most = sum; bi = i; bj = j; } } return o.GetRange(bi, bj - bi + 1);
        }
        var open = new Queue<RoadEdge>(all.Where(e => e.Hood == null)); int idle = 0;
        while (open.Count > 0)
        {
            var e = open.Dequeue(); Hood best = null; float bd = 1e9f; var m = e.C.At(e.Length / 2);
            foreach (var n in new[] { e.A, e.B }) foreach (var o in n.Edges) if (o.Hood != null && Fits(o.Hood, m)) { float d = box[o.Hood].GetCenter().DistanceTo(m); if (d < bd) { bd = d; best = o.Hood; } }
            if (best != null) { Put(e, best); idle = 0; continue; }
            if (++idle <= open.Count) { open.Enqueue(e); continue; }
            best = new Hood { Id = _nextHood++ }; Hoods.Add(best); _hoodById[best.Id] = best; Put(e, best); idle = 0;
        }
        // Slivers join a neighbour that has room for them.
        foreach (var h in Hoods.Where(h => h.Edges.Count is > 0 and < 4).ToArray())
        {
            var to = h.Edges.SelectMany(e => new[] { e.A, e.B }).SelectMany(n => n.Edges).Select(e => e.Hood).Where(o => o != null && o != h && o.Edges.Count >= h.Edges.Count).Distinct().FirstOrDefault(o => { var r = box[o].Merge(box[h]); return r.Size.X <= HoodSize && r.Size.Y <= HoodSize; });
            if (to == null) continue; foreach (var e in h.Edges.ToArray()) Put(e, to); h.Edges.Clear();
        }
        foreach (var h in Hoods.Where(h => h.Edges.Count == 0).ToArray()) { Hoods.Remove(h); _hoodById.Remove(h.Id); }
        for (int i = 0; i < Hoods.Count; i++) { var h = Hoods[i]; h.Index = i; h.Center = box[h].GetCenter(); }
        bool Fits(Hood h, Vector2 p) { var r = box[h].Expand(p); return r.Size.X <= HoodSize && r.Size.Y <= HoodSize; }
        void Put(RoadEdge e, Hood h) { var m = e.C.At(e.Length / 2); e.Hood = h; _hoodMemo[e.Id] = h.Id; h.Edges.Add(e); box[h] = box.TryGetValue(h, out var r) ? r.Expand(m) : new Rect2(m, Vector2.Zero); }
    }

    /// <summary>How well a job far away still counts as one you could take. Rather a long trip than no work at all.</summary>
    static float Reach(float t) => MathF.Exp(-t / 210f) + 0.10f * MathF.Exp(-t / 1500f);

    /// <summary>Seconds by road from one neighborhood to another, from the last traffic run, or a guess for new ones.</summary>
    float HoodTime(Hood a, Hood b)
    {
        if (a == b) return 45; if (Traffic.HoodTime != null && Traffic.HoodAt.TryGetValue(a.Id, out int i) && Traffic.HoodAt.TryGetValue(b.Id, out int j)) { float t = Traffic.HoodTime[i * Traffic.HoodAt.Count + j]; if (t < 1e8f) return 25 + t; if (Traffic.HoodAt.Count > 0) return 1e9f; } return 25 + a.Center.DistanceTo(b.Center) / 8f;
    }

    // ------------------------------------------------------------ what each neighborhood has

    void HoodCensus()
    {
        UpdateHoods(); float work = WorkShare; foreach (var h in Hoods) { Array.Clear(h.Pop); Array.Clear(h.Workers); Array.Clear(h.Offered); Array.Clear(h.Supply); Array.Clear(h.Room); Array.Clear(h.JobsW); h.TownHomes = h.TownJobs = h.People = h.Jobs = h.Kids = h.InSchool = h.Land = 0; h.Education = 0; }
        foreach (var b in Buildings.Values)
        {
            var h = HoodOf(b); if (h == null || b.State == BuildState.Abandoned) continue; int c = b.Count; if (b.Civic == null) h.Supply[(int)b.Dev] += b.State == BuildState.Construction ? b.Capacity * 0.9f : b.Capacity * Math.Max(b.Occupancy, 0.75f); if (b.State != BuildState.Active || c == 0) continue;
            if (b.Zone == Zone.ComHigh) { if (b.IsHome) h.TownHomes += c; else h.TownJobs += c * 1.4f; }
            if (b.IsHome)
            {
                h.Pop[b.Wealth] += c; h.People += c; h.Education += b.Education * c; h.Land += LandValue[W.SimIndex(b.Center.X, b.Center.Y)] * c; float l = c * work, hs = Diploma(b.Education), col = Math.Min(hs, Degree(b.Education)); h.Workers[2] += l * col; h.Workers[1] += l * (hs - col); h.Workers[0] += l * (1 - hs);
                for (int lv = 0; lv < 2; lv++) { float k = Pupils(b, lv); h.Kids += k; h.InSchool += k * b.Schooled[lv]; }
            }
            else { var n = NeedsOf(b); for (int k = 0; k < 3; k++) h.Offered[k] += c * n[k]; h.Jobs += c; for (int w = 1; w <= 3; w++) h.JobsW[w] += c * JobShare(b, w); }
        }
        foreach (var h in Hoods) { if (h.People > 0) { h.Education /= h.People; h.Land /= h.People; } else h.Education = Education; h.Labour = h.Workers[0] + h.Workers[1] + h.Workers[2]; if (h.Name == null && h.People + h.Jobs > 20) h.Name = NameHood(h); }
        // Zoned plots still free, by what could be built on them.
        RefreshFree(); for (int z = 1; z < (int)Zone.Count; z++) foreach (var c in _free[z]) { var h = c.St.E.Hood; if (h == null || c.B != null && c.B.State != BuildState.Abandoned) continue; foreach (var d in Lots.ByZone[z]) h.Room[(int)d]++; }
    }
    string NameHood(Hood h)
    {
        string st = h.Edges.Where(e => !e.T.IsPath).GroupBy(e => e.Name).OrderByDescending(g => g.Sum(e => e.Length)).Select(g => g.Key.Split(' ')[0]).FirstOrDefault(n => Hoods.All(o => o.Name == null || !o.Name.StartsWith(n))) ?? h.Edges[0].Name.Split(' ')[0]; string s = st + (h.Jobs > h.People * 1.5f ? " Works" : (h.Id % 5) switch { 0 => " Park", 1 => " Heights", 2 => " Quarter", 3 => " Hill", _ => " Side" });
        if (Hoods.All(o => o.Name != s)) return s; foreach (string pre in new[] { "New ", "Upper ", "Lower ", "East ", "West ", "North ", "South ", "Old ", "Little ", "Greater " }) if (Hoods.All(o => o.Name != pre + s)) return pre + s; return $"{s} {h.Id}";
    }

    // ------------------------------------------------------------ the labour market between neighborhoods

    /// <summary>
    /// Workers apply for jobs they are trained for, near ones first: applications(i to j) = workers(i) x jobs(j) e^(-time/210 s) / all jobs in reach.
    /// Each job takes one of its applicants; the rest try again among what is left, then one skill level down. Where few jobs
    /// can be reached, many never find one, so unemployment is a matter of where you live as well as what you learned.
    /// </summary>
    void Labour()
    {
        int H = Hoods.Count; float away = OutsideJobs(); Array.Clear(Workers); Array.Clear(Offered); Array.Clear(Filled); OutCommuters = InCommuters = Employed = 0; if (H == 0) { LabourForce = Unemployment = OpenJobs = 0; return; }
        var A = new float[H * H]; var ex = new float[H]; for (int i = 0; i < H; i++) { for (int j = 0; j < H; j++) A[i * H + j] = Reach(HoodTime(Hoods[i], Hoods[j])); ex[i] = Connections > 0 ? MathF.Exp(-Hoods[i].Exit / 420f) : 0; } _access = A;
        var left = new float[H, 3]; var got = new float[H]; var pay = new float[H, 3]; var paid = new float[H, 3]; var job = new float[H]; var app = new float[H * H]; var ask = new float[H]; var rem = new float[H];
        foreach (var h in Hoods) { h.Employed = 0; Array.Clear(h.Filled); }
        // Even in good times some people are between two jobs, a few more when the region is doing badly.
        float between = 0.032f * Math.Clamp(1.8f - 0.8f * Region, 0.8f, 1.4f);
        for (int k = 2; k >= 0; k--)
        {
            float outLeft = away * NeedsAway[k]; for (int i = 0; i < H; i++) { left[i, k] = Hoods[i].Workers[k] * (1 - between); rem[i] = 0; for (int q = k; q < 3; q++) rem[i] += left[i, q]; got[i] = rem[i]; job[i] = Hoods[i].Offered[k]; }
            for (int round = 0; round < 5; round++)
            {
                Array.Clear(ask); Array.Clear(app); float outAsk = 0; var toOut = new float[H];
                for (int i = 0; i < H; i++)
                {
                    if (rem[i] < 0.02f) continue; float pull = 0; for (int j = 0; j < H; j++) pull += job[j] * A[i * H + j]; float ext = outLeft * ex[i], all = pull + ext; if (all < 0.01f) continue; float seek = rem[i] * (1 - MathF.Exp(-1.8f * all / Math.Max(1, rem[i])));
                    for (int j = 0; j < H; j++) { float a = seek * job[j] * A[i * H + j] / all; app[i * H + j] = a; ask[j] += a; } toOut[i] = seek * ext / all; outAsk += toOut[i];
                }
                float of = Math.Min(1, outLeft / Math.Max(0.01f, outAsk)); for (int i = 0; i < H; i++) { float t = toOut[i] * of; if (t <= 0) continue; rem[i] -= t; OutCommuters += t; pay[i, k] += t * (0.9f + 0.15f * Region); paid[i, k] += t; } outLeft -= outAsk * of;
                for (int j = 0; j < H; j++)
                {
                    if (ask[j] <= 0) continue; float f = Math.Min(1, job[j] / ask[j]), w = Hoods[j].Wage[k], sum = 0; for (int i = 0; i < H; i++) { float t = app[i * H + j] * f; if (t <= 0) continue; rem[i] -= t; sum += t; pay[i, k] += t * w; paid[i, k] += t; } job[j] = Math.Max(0, job[j] - sum); Hoods[j].Filled[k] += sum;
                }
            }
            // Whoever is left keeps looking one level down, whatever they trained for.
            for (int i = 0; i < H; i++) { float keep = got[i] > 0 ? Math.Clamp(rem[i] / got[i], 0, 1) : 0; Hoods[i].Employed += got[i] - rem[i]; for (int q = k; q < 3; q++) left[i, q] *= keep; }
        }
        // People from beyond the map take part of what stays open, where the roads bring them.
        float inn = OutsideWorkers(); for (int k = 0; k < 3; k++) { float sum = 0; foreach (var h in Hoods) sum += Math.Max(0, h.Offered[k] - h.Filled[k]) * ex[h.Index]; if (sum <= 0) continue; float take = Math.Min(1, inn * NeedsAway[k] / sum); foreach (var h in Hoods) { float t = Math.Max(0, h.Offered[k] - h.Filled[k]) * Math.Min(0.75f, ex[h.Index] * take); h.Filled[k] += t; InCommuters += t; } }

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
    float[] _access = Array.Empty<float>();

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
    void ComputeDemand()
    {
        int conn = 0; foreach (var n in Net.Nodes.Values) if (n.Outside && n.Legs.Length > 0) conn += n.Legs[0].E.T.Rank >= 4 ? 3 : n.Legs[0].E.T.Rank == 3 ? 2 : 1; Connections = conn; int H = Hoods.Count; float pop = Population, share = WorkShare, outside = OutsideJobs();
        float capR = 0, capC = 0, capI = 0; foreach (var b in Buildings.Values) if (b.Civic != null && b.State == BuildState.Active) { capR += b.Civic.CapR; capC += b.Civic.CapC; capI += b.Civic.CapI; }
        float push = (1.05f + Math.Clamp((Rating - 40) / 200f, -0.10f, 0.14f)) * (0.55f + 0.45f * Region); foreach (var h in Hoods) Array.Clear(h.Want); var loose = new float[(int)Dev.Count]; // wanted, but nowhere zoned for it
        if (_access.Length != H * H) { _access = new float[H * H]; for (int i = 0; i < H; i++) for (int j = 0; j < H; j++) _access[i * H + j] = Reach(HoodTime(Hoods[i], Hoods[j])); }

        // Homes near work
        float[] cap = { 0, 1e9f, 3500 + capR * 3 + conn * 600, 600 + capR * 1.3f + conn * 120 }, start = { 0, 240, 110, 10 }, outShare = { 0, 0.55f, 0.37f, 0.08f }; var size = new float[H];
        for (int w = 1; w <= 3; w++)
        {
            int d = w - 1; foreach (var h in Hoods) size[h.Index] = (h.Supply[0] + h.Supply[1] + h.Supply[2] + h.Room[d] * 5) * (w == 1 ? 1 : w == 2 ? 0.5f + h.Land : 0.15f + 1.7f * h.Land) + 0.01f;
            foreach (var h in Hoods) if (h.JobsW[w] > 0) Spread(h.Index, h.JobsW[w] / share * push, 1, size, d); SpreadEven(outside * outShare[w] / share * push + start[w], size, d, true);
            // Fewer come where neighbours are out of work, more where pay is good and schools teach.
            float total = 0; foreach (var h in Hoods) { float hs = h.People > 0 ? Diploma(h.Education) : Diploma(Education), deg = h.People > 0 ? Degree(h.Education) : Degree(Education); h.Want[d] *= Math.Clamp(1 - 1.5f * Math.Max(0, h.JoblessOf(w) - 0.06f), 0.4f, 1) * (0.90f + 0.10f * h.IncomeOf(w)) * (w == 1 ? 1.12f - 0.22f * hs : w == 2 ? 0.82f + 0.36f * hs : 0.75f + 1.1f * deg); total += h.Want[d]; }
            total += loose[d]; Capped[d] = total > cap[w]; if (Capped[d]) Scale(d, cap[w] / total);
        }
        // Shops where the spending is
        for (int c = 0; c < 3; c++)
        {
            int d = (int)Dev.CS1 + c; foreach (var h in Hoods) size[h.Index] = h.Supply[d] + h.Room[d] * 3 + 0.001f; if (Hoods.All(h => h.Room[d] + h.Supply[d] <= 0)) { foreach (var h in Hoods) loose[d] += Buys(h, c) * push; loose[d] += c == 0 ? 24 : c == 1 ? 12 : 0; continue; }
            foreach (var h in Hoods) { float x = Buys(h, c) * push; if (x > 0.05f) Spread(h.Index, x, 2.2f, size, d); } SpreadEven(c == 0 ? 24 : c == 1 ? 12 : 0, size, d, false);
        }
        // Offices and industry where the right workers are
        float capO = 1200 + capC * 1.6f + conn * 300, capInd = 700 + conn * 2600 + capI, com = 0; foreach (var h in Hoods) for (int d = (int)Dev.CS1; d <= (int)Dev.CO3; d++) com += h.Supply[d]; float free = LabourForce > 1 ? Math.Clamp(1 - (com * 0.92f + outside * 0.6f) / LabourForce, 0, 1) : 0, big2 = Math.Clamp((pop - 600) / Math.Max(1, pop), 0, 1), big3 = Math.Clamp((pop - 5000) / Math.Max(1, pop), 0, 1);
        var ind = new[] { (int)Dev.ID, (int)Dev.IM, (int)Dev.IHT }; foreach (int d in new[] { (int)Dev.CO2, (int)Dev.CO3, (int)Dev.ID, (int)Dev.IM, (int)Dev.IHT, (int)Dev.IR })
        {
            foreach (var h in Hoods) size[h.Index] = h.Supply[d] + h.Room[d] * 4 + 0.001f; bool none = Hoods.All(h => h.Room[d] + h.Supply[d] <= 0);
            foreach (var h in Hoods)
            {
                if (h.Labour <= 0) continue; float hs = (h.Workers[1] + h.Workers[2]) / h.Labour, deg = h.Workers[2] / h.Labour, hd = Math.Clamp(1.0f - hs * 0.85f, 0.08f, 0.85f), ht = Math.Clamp((deg - 0.07f) * 1.7f, 0, 0.60f);
                float x = (Dev)d switch { Dev.CO2 => h.People * big2 * 0.085f * (0.30f + 0.75f * hs + 0.5f * deg), Dev.CO3 => h.People * big3 * 0.17f * deg, Dev.IR => h.People * 0.006f, Dev.ID => h.Labour * free * push * hd, Dev.IM => h.Labour * free * push * Math.Max(0, 1 - hd - ht), _ => h.Labour * free * push * ht } * Region; if (d == (int)Dev.ID && TaxHoliday > 0) x *= 1.3f; if (none) loose[d] += x; else if (x > 0.02f) Spread(h.Index, x, 0.9f, size, d);
            }
            float seed = (Dev)d switch { Dev.IR => 24, Dev.ID => 80, Dev.IM => 40, _ => 0 }; if (none) loose[d] += seed; else SpreadEven(seed, size, d, false);
        }
        float Total(int d) => Hoods.Sum(h => h.Want[d]) + loose[d]; float o2 = Total((int)Dev.CO2), o3 = Total((int)Dev.CO3), it = ind.Sum(Total);
        if (Capped[(int)Dev.CO2] = o2 > capO) Scale((int)Dev.CO2, capO / o2); if (Capped[(int)Dev.CO3] = o3 > capO * 0.8f) Scale((int)Dev.CO3, capO * 0.8f / o3); bool ic = it > capInd; foreach (int d in ind) { Capped[d] = ic; if (ic) Scale(d, capInd / it); }

        for (int d = 0; d < (int)Dev.Count; d++)
        {
            float tax = Math.Max(0, 1 - (Tax[d] - 9) * (Tax[d] > 9 ? 0.062f : 0.040f)), want = loose[d] * tax; foreach (var h in Hoods)
            {
                h.Want[d] *= tax * (d > (int)Dev.R3 ? 0.45f + 0.55f * h.Staffed[d] : 1); want += h.Want[d]; float gap = h.Want[d] - h.Supply[d]; h.Bar[d] += (Math.Clamp(gap / (h.Want[d] * 0.14f + 14), -1, 1) - h.Bar[d]) * 0.2f;
            }
            if (Boost) want += 6000; Demand[d] = want - Supply[d]; DemandBar[d] += (Math.Clamp(Demand[d] / (want * 0.10f + 60), -1, 1) - DemandBar[d]) * 0.25f;
        }

        float Buys(Hood h, int c) { float p1 = h.Pop[1] * h.Spending(1), p2 = h.Pop[2] * h.Spending(2), p3 = h.Pop[3] * h.Spending(3); return c == 0 ? p1 * .095f + p2 * .045f : c == 1 ? p1 * .035f + p2 * .115f + p3 * .06f : p2 * .018f + p3 * .19f; }
        void Scale(int d, float f) { foreach (var h in Hoods) h.Want[d] *= f; loose[d] *= f; }
        void Spread(int from, float x, float near, float[] sz, int d) { float sum = 0; for (int j = 0; j < H; j++) sum += sz[j] * MathF.Pow(_access[from * H + j], near); if (sum <= 0) { loose[d] += x; return; } for (int j = 0; j < H; j++) Hoods[j].Want[d] += x * sz[j] * MathF.Pow(_access[from * H + j], near) / sum; }
        void SpreadEven(float x, float[] sz, int d, bool exits) { float sum = 0; foreach (var h in Hoods) sum += sz[h.Index] * (exits ? MathF.Exp(-h.Exit / 420f) + 0.05f : 1); if (sum <= 0) { loose[d] += x; return; } foreach (var h in Hoods) h.Want[d] += x * sz[h.Index] * (exits ? MathF.Exp(-h.Exit / 420f) + 0.05f : 1) / sum; }
    }

    /// <summary>Journeys a day from one neighborhood to another, all purposes or to work only.</summary>
    public float Flow(Hood a, Hood b, bool work = false) { var f = work ? Traffic.FlowWork : Traffic.FlowAll; if (f == null || !Traffic.HoodAt.TryGetValue(a.Id, out int i) || !Traffic.HoodAt.TryGetValue(b.Id, out int j)) return 0; return f[i * Traffic.HoodAt.Count + j]; }
}