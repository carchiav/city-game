using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>
/// The steps of a beat that go through every building or every road of the city. In a county each of them held a frame up for 50 to 160 ms, nearly all of it waiting for memory: 370,000 buildings lie all over it.
/// So what a step needs to know about each is looked up side by side and laid out in a row, and then added up in the order of Buildings as ever. The sums are the same to the last digit in a city of any size (test: DaySum).
/// </summary>
public sealed partial class City
{
    /// <summary>What a step noted about each building. One set, used again by every step.</summary>
    struct Noted { public int At, N; public byte Kind; public float A, B, C, D, E, F, G, H, I; } Noted[] _noted = Array.Empty<Noted>();
    int Noting() { int n = Everybody(); if (_noted.Length < n) _noted = new Noted[_all.Length]; return n; }

    /// <summary>Numbers for squares of a map, noted side by side (one list for each piece of Fast.InParts) and then put down in bands of the map, so that each square gets them in the same order as one after the other.</summary>
    sealed class Dots { public int[] At = new int[1024]; public float[] V = new float[1024]; public int N; public void Add(int at, float v) { if (N == At.Length) { Array.Resize(ref At, N * 2); Array.Resize(ref V, N * 2); } At[N] = at; V[N++] = v; } }
    readonly Dots[] _dots = Enumerable.Range(0, Fast.Parts).Select(_ => new Dots()).ToArray(); const int Bands = 24;
    static void Rows(Action<int, int> f) => Parallel.For(0, Bands, q => f(N * q / Bands, N * (q + 1) / Bands)); static void Wipe(float[] map) => Rows((top, below) => Array.Clear(map, top * N, (below - top) * N));
    void PutDown(float[] map, bool most) => Rows((top, below) => { int from = top * N, to = below * N; foreach (var d in _dots) { var at = d.At; var v = d.V; for (int k = 0; k < d.N; k++) { int i = at[k]; if (i < from || i >= to) continue; if (most) map[i] = Math.Max(map[i], v[k]); else map[i] += v[k]; } } });
    /// <summary>Notes for buildings, by the square they stand in.</summary>
    void DotBuildings(Func<Building, float> f) { int n = Everybody(); Fast.InParts(n, (p, from, to) => { var d = _dots[p]; d.N = 0; for (int k = from; k < to; k++) { var b = _all[k]; float v = f(b); if (v != 0) d.Add(W.SimIndex(b.Center.X, b.Center.Y), v); } }); }
    /// <summary>Notes for roads, every 16 metres along each.</summary>
    void DotRoads(Func<RoadEdge, float> f, float least) { var all = Net.Edges.Values.ToArray(); Fast.InParts(all.Length, (p, from, to) => { var d = _dots[p]; d.N = 0; for (int k = from; k < to; k++) { var e = all[k]; if (e.Closed) continue; float t = f(e); if (t <= 0 || t < least) continue; for (float s = 8; s < e.Length; s += 16) { var q = e.C.At(s); d.Add(W.SimIndex(q.X, q.Y), t); } } }); }

    // Each map in steps, drawn on paper of its own (_tmp) and copied in the last one: a very big city does one a frame, and nobody ever sees or counts with half a map.
    void UpdateAir() => InOne(AirSteps); void UpdateNoise() => InOne(NoiseSteps); void UpdateCrime() => InOne(CrimeSteps); void UpdateLand() => InOne(LandSteps);
    static void InOne(Action[] steps) { foreach (var s in steps) s(); } Action[] AirSteps => new Action[] { AirBegins, AirOfRoads, () => Blur(_tmp, 4), () => Blur(_tmp, 9), AirEnds }; Action[] NoiseSteps => new Action[] { NoiseBegins, NoiseOfWork, () => Blur(_tmp, 1), () => Blur(_tmp, 2), NoiseEnds }; Action[] CrimeSteps => new Action[] { CrimeBegins, () => Blur(_tmp, 3), () => Blur(_tmp, 5), CrimeEnds }; Action[] LandSteps => new Action[] { LandBeside, () => Blur(_tmp, 3), () => Blur(_tmp, 6), LandEnds };
    void OneByOne(string name, Action[] steps) { foreach (var s in steps) _jobs.Enqueue(() => Clocked(name, s)); }

    void AirBegins()
    {
        Wipe(_tmp); DotBuildings(b => { if (b.Base || b.State == BuildState.Construction) return 0; float v = b.Civic != null ? b.Civic.Air * 60 : b.Dev switch { Dev.ID => b.Count * 0.26f, Dev.IM => b.Count * 0.15f, Dev.IR => b.Count * 0.08f, _ => 0 }; return v > 0 ? v : 0; }); PutDown(_tmp, false);
    }
    void AirOfRoads()
    {
        DotRoads(e => (e.TotalCars + 3 * (e.Trucks[0] + e.Trucks[1])) * 0.00055f * (Junctions.Bustle / 3f), 0); PutDown(_tmp, false);
    }
    void AirEnds() => Parallel.For(0, N, z => { for (int i = z * N, end = i + N; i < end; i++) Air[i] = 1 - MathF.Exp(-_tmp[i] * 2.4f); });

    void NoiseBegins()
    {
        Wipe(_tmp); DotRoads(e => MathF.Sqrt(e.TotalCars * (e.T.Fast ? 1.6f : 1)) * 0.011f, 0.02f); PutDown(_tmp, true);
    }
    void NoiseOfWork()
    {
        int n = Everybody(); var loud = new List<(Vector2 at, float radius, float v)>[Fast.Parts];
        // Loading docks, forklifts and shift changes: industry stays a bad neighbour even without smoke.
        Fast.InParts(n, (p, from, to) => { var l = loud[p] = new(); for (int k = from; k < to; k++) { var b = _all[k]; if (b.Base || b.State != BuildState.Active) continue; if (b.Civic is { Noise: > 0 } d) l.Add((b.Center, Math.Min(d.Radius, 300), d.Noise)); else if (b.Dev is Dev.ID or Dev.IM) l.Add((b.Center, 150, b.Dev == Dev.ID ? 0.42f : 0.28f)); } });
        Rows((top, below) => { foreach (var l in loud) foreach (var (at, radius, v) in l) Stamp(_tmp, at, radius, v, true, top, below); });
    }
    void NoiseEnds() => Rows((top, below) => { for (int i = top * N; i < below * N; i++) Noise[i] = Math.Min(1, _tmp[i] * 1.6f); });

    void CrimeBegins()
    {
        Wipe(_tmp); DotBuildings(b =>
        {
            if (b.Base || b.Civic != null || b.State == BuildState.Construction) return 0;
            float w = b.Wealth == 1 ? 1f : b.Wealth == 2 ? 0.45f : 0.3f;
            return b.State == BuildState.Abandoned ? 1.6f : b.Count * 0.010f * w * (1 + (HoodOf(b)?.JoblessOf(b.Wealth) ?? Unemployment) * 3) * (1.3f - b.Education / 200f);
        }); PutDown(_tmp, false);
    }
    void CrimeEnds() => Parallel.For(0, N, z => { for (int i = z * N, end = i + N; i < end; i++) Crime[i] = (1 - MathF.Exp(-_tmp[i] * 4.2f)) * (1 - 0.74f * Math.Min(1, CovPolice[i] * 1.15f)); });

    /// <summary>What stands on the land makes the ground around it dearer or cheaper: the first part of UpdateLand.</summary>
    void LandBeside() { Wipe(_tmp); DotBuildings(b => b.Base || b.State == BuildState.Construction ? 0 : b.State == BuildState.Abandoned ? -1.6f : b.Civic != null ? 0 : b.Wealth == 3 ? 2.2f : b.Wealth == 2 ? 0.8f : b.Dev == Dev.ID ? -2.6f : b.Dev == Dev.IM ? -1.5f : -0.15f); PutDown(_tmp, false); }

    void Census()
    {
        SideLook();
        Array.Clear(Pop); Array.Clear(JobsBy); Array.Clear(Supply); Jobs = 0; _grown.Clear();
        double edu = 0, hp = 0, land = 0, air = 0, crime = 0, com = 0, happy = 0; int people = 0, blds = 0; int n = Noting(); var note = _noted; const byte None = 0, Serves = 1, Empty = 2, Rises = 3, Home = 4, Work = 5;
        Fast.InParts(n, (_, from, to) => { for (int k = from; k < to; k++)
        {
            var b = _all[k]; ref var q = ref note[k]; if (b.Base) { q.Kind = None; continue; } if (b.Civic != null) { q.Kind = b.State == BuildState.Active ? Serves : None; q.N = b.Count; continue; }
            q.Kind = b.State == BuildState.Abandoned ? Empty : b.State != BuildState.Active ? Rises : b.IsHome ? Home : Work; q.At = b.IsHome ? b.Wealth : (int)b.Dev; int c = q.N = b.Count; q.H = b.Capacity; q.I = b.Occupancy; if (q.Kind < Home) { q.At = (int)b.Dev | (b.IsHome ? 256 : 0); continue; } int i = W.SimIndex(b.Center.X, b.Center.Y); q.A = LandValue[i]; q.At = (int)b.Dev | (b.IsHome ? 256 : 0) | b.Wealth << 16;
            if (q.Kind == Home) { q.B = b.Education * c; q.C = (45 + 50 * CovHealth[i] - 40 * Air[i]) * c; q.D = Air[i] * c; q.E = Crime[i] * c; q.F = b.Commute * c; q.G = b.Desirability * c; }
        } });
        for (int k = 0; k < n; k++)
        {
            ref var q = ref note[k]; if (q.Kind == None) continue; if (q.Kind == Serves) { Jobs += q.N; continue; } _grown.Add(_all[k]); if (q.Kind < Home) continue;
            blds++; land += q.A; if (q.Kind == Home) { Pop[q.At >> 16] += q.N; people += q.N; edu += q.B; hp += q.C; air += q.D; crime += q.E; com += q.F; happy += q.G; } else { JobsBy[q.At & 255] += q.N; Jobs += q.N; }
        }
        // Only now, with everybody counted: Grown follows Population, which is still being added up in the loop above. HoodCensus counts the same way.
        float least = Mathf.Lerp(0.75f, 0.45f, Grown); for (int k = 0; k < n; k++) { ref var q = ref note[k]; if (q.Kind < Rises) continue; int cap = (int)q.H; Supply[q.At & 255] += q.Kind == Rises ? cap * 0.9f : cap * Math.Max(q.I, (q.At & 256) != 0 ? 0.75f : least); }
        if (people > 0)
        {
            Education = (float)(edu / people); Health = (float)Math.Clamp(hp / people, 5, 100); AvgAir = (float)(air / people); AvgCrime = (float)(crime / people); AvgCommute = (float)(com / people);
            float r = 50 + ((float)(happy / people) - 0.60f) * 85 - AvgCrime * 34 - AvgAir * 30 - Math.Max(0, Unemployment - 0.04f) * 130 - GarbageLoad * 18 - PowerLoss - WaterLoss - (Tax.Average() - 9) * 4.5f + (Education - 55) * 0.10f - (1 - RoadState) * 22 + (WageAvg - 1) * 25
                + (SchoolAge[0] > 60 ? (EnrollmentRate(0) - 0.6f) * 14 : 0) + (SchoolAge[1] > 60 ? (EnrollmentRate(1) - 0.5f) * 8 : 0) - Math.Max(0, AvgCommute - TripFine) * 0.9f - Gloom;
            Rating += (Math.Clamp(r, 0, 100) - Rating) * 0.02f;
        }
        AvgLand = blds > 0 ? (float)(land / blds) : 0;
    }

    /// <summary>Who lives and works in each neighborhood.</summary>
    void HoodPeople()
    {
        Array.Clear(Spare); float grown = Grown; float work = WorkShare; foreach (var h in Hoods) { Array.Clear(h.Pop); Array.Clear(h.Workers); Array.Clear(h.Offered); Array.Clear(h.Supply); Array.Clear(h.JobsW); h.TownHomes = h.TownJobs = h.People = h.Jobs = h.Kids = h.InSchool = h.Land = 0; h.Education = 0; }
        int n = Noting(); var note = _noted; const byte None = 0, Idle = 1, Home = 2, Work = 3; float floors = Mathf.Lerp(0.75f, 0.45f, grown); var all = Hoods;
        Fast.InParts(n, (_, from, to) => { for (int k = from; k < to; k++)
        {
            var b = _all[k]; ref var q = ref note[k]; q.Kind = None; q.I = grown > 0 && !b.Base && b.Civic == null && !b.IsHome && b.State == BuildState.Active ? b.Capacity * Math.Max(0, 0.8f - b.Occupancy) * grown : 0; q.N = (int)b.Dev;
            var h = HoodOf(b); if (h == null || b.Base || b.State == BuildState.Abandoned || (uint)h.Index >= (uint)all.Count || all[h.Index] != h) continue; q.At = h.Index; q.Kind = Idle; int c = b.Count; if (b.Civic == null) q.H = b.State == BuildState.Construction ? b.Capacity * 0.9f : b.Capacity * Math.Max(b.Occupancy, b.IsHome ? 0.75f : floors); else q.N = -1; if (b.State != BuildState.Active || c == 0) continue;
            q.Kind = b.IsHome ? Home : Work; if (!b.IsHome) continue;
            q.A = b.Education * c; q.B = LandValue[W.SimIndex(b.Center.X, b.Center.Y)] * c; float l = c * work, hs = Diploma(b.Education), col = Math.Min(hs, Degree(b.Education)); q.C = l * col; q.D = l * (hs - col); q.E = l * (1 - hs); q.F = Pupils(b, 0); q.G = Pupils(b, 1);
        } });
        for (int k = 0; k < n; k++)
        {
            ref var q = ref note[k]; if (q.I != 0) Spare[q.N] += q.I; if (q.Kind == None) continue; var h = all[q.At]; if (q.N >= 0) h.Supply[q.N] += q.H; if (q.Kind == Idle) continue; var b = _all[k]; int c = b.Count;
            if (b.Zone == Zone.ComHigh) { if (q.Kind == Home) h.TownHomes += c; else h.TownJobs += c * 1.4f; }
            if (q.Kind == Home) { h.Pop[b.Wealth] += c; h.People += c; h.Education += q.A; h.Land += q.B; h.Workers[2] += q.C; h.Workers[1] += q.D; h.Workers[0] += q.E; h.Kids += q.F; h.InSchool += q.F * b.Schooled[0]; h.Kids += q.G; h.InSchool += q.G * b.Schooled[1]; }
            else { var w3 = NeedsOf(b); for (int s = 0; s < 3; s++) h.Offered[s] += c * w3[s]; h.Jobs += c; for (int w = 1; w <= 3; w++) h.JobsW[w] += c * JobShare(b, w); }
        }
        foreach (var h in Hoods) { if (h.People > 0) { h.Education /= h.People; h.Land /= h.People; } else h.Education = Education; h.Labour = h.Workers[0] + h.Workers[1] + h.Workers[2]; if (h.Name == null && h.People + h.Jobs > 60) h.Name = NameHood(h); }
    }

    /// <summary>Everybody is a beat older, and what is being built goes on.</summary>
    void GrowConstruction()
    {
        int n = Everybody(); var rising = new List<Building>[Fast.Parts]; Fast.InParts(n, (p, from, to) => { var l = rising[p] = new(); for (int k = from; k < to; k++) { var b = _all[k]; b.Age += 1f / Beats; if (b.State == BuildState.Construction && b.Harm < 1) l.Add(b); } });
        foreach (var l in rising) foreach (var b in l)
        {
            b.Progress += b.PerBeat;
            if (b.Progress >= 1) { b.Progress = 1; b.State = BuildState.Active; if (b.Civic == null) b.Occupancy = 0.35f; else ServicesDirty = true; }
            BuildingChanged?.Invoke(b);
        }
    }

    /// <summary>How likely each building is to catch fire, and all of it together.</summary>
    double Risks(out float[] each) { int n = _grown.Count; if (_risks.Length < n) _risks = new float[n + n / 8]; var r = each = _risks; Fast.InParts(n, (_, from, to) => { for (int i = from; i < to; i++) { var b = _grown[i]; r[i] = b.State == BuildState.Active && !b.Fixed ? Risk(b) : 0; } }); double sum = 0; for (int i = 0; i < n; i++) sum += r[i]; return sum; } float[] _risks = Array.Empty<float>();
}
