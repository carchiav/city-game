using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>
/// The SimCity 4 style simulation. No individual people: demand, land value, desirability, growth and money
/// are all equations over a 16 m grid and the buildings on it. Traffic lives in Traffic.cs.
/// </summary>
public sealed partial class City
{
    static int N => W.SimN;
    public readonly float[] LandValue = new float[N * N], Air = new float[N * N], Noise = new float[N * N], Crime = new float[N * N], Garbage = new float[N * N];
    public readonly float[] CovPolice = new float[N * N], CovFire = new float[N * N], CovHealth = new float[N * N], CovSchool = new float[N * N], CovHigh = new float[N * N], CovCollege = new float[N * N], CovCulture = new float[N * N], CovPark = new float[N * N];
    readonly float[] _nature = new float[N * N], _civicValue = new float[N * N], _tmp = new float[N * N], _tmp2 = new float[N * N];

    // Time
    public int Speed = 1; public const int Fastest = 4; public bool Paused; public double Day; float _acc;
    public DateTime Date => new DateTime(2025, 1, 1).AddDays((int)Day);
    /// <summary>Real seconds for a month at each speed: growth, money, aging and the news go by it.</summary>
    public static readonly float[] MonthSeconds = { 600, 330, 180, 90 };
    /// <summary>The day on the streets takes this much longer than a month in the calendar, so that the clock and the cars can be watched together: 40 minutes at normal speed, 6 at the fastest.</summary>
    public const float LongDay = 4;
    /// <summary>The clock on the streets, in hours. Whole days count on, for the days of the week. A new city begins in the morning.</summary>
    public double Clock = 8; public void SetHour(double h) => Clock = Math.Floor(Clock / 24) * 24 + h; /// <summary>One hour later on the streets, past midnight into the next day. The calendar, money and growth stay where they are.</summary>
    public void DevHour() { if (!Wishes(Wish.Hour)) Clock += 1; }
    /// <summary>The city lives through four rounds of growth, moving and working for every date in the calendar.</summary>
    public const int Beats = 4; int _beat; readonly Queue<Action> _jobs = new(); int DaysNow => DateTime.DaysInMonth(Date.Year, Date.Month);
    /// <summary>Time of day on the streets, 0 to 24.</summary>
    public float Hour => (float)(Clock - Math.Floor(Clock / 24) * 24);
    /// <summary>The hour in the day that drivers plan by. They learn from a whole day once a month, however long the day outside takes, so this one runs with the calendar: the first of the month starts at midnight.</summary>
    public float PlanHour { get { var d = Date; return Mathf.PosMod((float)((d.Day - 1 + (Day - Math.Floor(Day)) + Math.Min(_acc, 1) / Beats) / DateTime.DaysInMonth(d.Year, d.Month) * 24), 24); } }
    /// <summary>Beats since the city was opened, with the part of the present one.</summary>
    public double BeatTime => _beat + _acc;
    public event Action DayPassed, MonthPassed;
    public bool ServicesDirty = true;
    /// <summary>Dev mode: every kind of building is in demand.</summary>
    public bool Boost; /// <summary>How hard Boost pushes, for cities made by a tool.</summary>
    public float Push = 1;
    readonly Random _rng = new(12345);

    // City totals
    public readonly int[] Pop = new int[4]; public int Population => Pop[1] + Pop[2] + Pop[3];
    public readonly int[] JobsBy = new int[(int)Dev.Count]; public int Jobs;
    public readonly float[] Demand = new float[(int)Dev.Count], DemandBar = new float[(int)Dev.Count], Supply = new float[(int)Dev.Count];
    public readonly bool[] Capped = new bool[(int)Dev.Count];
    public readonly float[] Tax = Enumerable.Repeat(9f, (int)Dev.Count).ToArray();
    public float Education = 40, Health = 50, AvgLand, AvgAir, AvgCrime, AvgCommute = 10, Unemployment, Rating = 50, GarbageLoad;
    public float PowerMade, PowerUsed, WaterMade, WaterUsed, GarbageCap, GarbageMade;
    public int Connections, Exits; public float RoadUpkeep;
    public readonly List<(double day, int pop, int jobs, double money)> History = new();

    // Budget
    public readonly Dictionary<string, float> Funding = new() { ["Power"] = 1, ["Water"] = 1, ["Garbage"] = 1, ["Safety"] = 1, ["Health"] = 1, ["Education"] = 1, ["Parks"] = 1, ["Landmarks"] = 1, ["Transit"] = 1, ["Roads"] = 1 };
    public readonly SortedDictionary<string, double> Income = new(), Expense = new();
    public double Net_ => Income.Values.Sum() - Expense.Values.Sum();

    // Building categories kept for quick sampling
    readonly List<Building> _grown = new();
    readonly List<ZoneCell>[] _free = Enumerable.Range(0, (int)Zone.Count).Select(_ => new List<ZoneCell>()).ToArray(); int _freeVersion = -1;

    static readonly float[][] JobMix =
    {
        null, null, null, new[] { 0, .88f, .12f, 0 }, new[] { 0, .42f, .52f, .06f }, new[] { 0, .28f, .44f, .28f }, new[] { 0, .24f, .60f, .16f }, new[] { 0, .14f, .46f, .40f },
        new[] { 0, .92f, .08f, 0 }, new[] { 0, .84f, .16f, 0 }, new[] { 0, .48f, .46f, .06f }, new[] { 0, .20f, .54f, .26f }
    };
    public static float JobShare(Building b, int wealth) => b.Civic != null ? wealth == 1 ? 0.35f : wealth == 2 ? 0.5f : 0.15f : b.IsHome ? 0 : JobMix[(int)b.Dev][wealth];

    // ------------------------------------------------------------ time

    /// <summary>Advances the city by real seconds. Returns quickly; heavy traffic work runs on another thread.</summary>
    public void Tick(float dt)
    {
        Clocked("traffic result", PumpTraffic); AfterRest();
        if (ServicesDirty) { Clocked("services", UpdateServices); ServicesDirty = false; }
        if (Guest) { GuestTick(dt); return; } if (Paused) return;
        float part = Math.Min(dt, 0.25f) / MonthSeconds[Math.Clamp(Speed, 1, Fastest) - 1], days = part * DaysNow; double hours = part * 24.0; Clock += hours / LongDay; Clocked("queues", () => Flowing(hours, hours / LongDay)); Crashes(days / DaysNow * 24); BurnFires(dt); if (!DateHeld) _acc += days * Beats;
        // One piece of work a frame, so a big city never holds a frame up for all of it.
        if (_jobs.Count > 0) { long began = System.Diagnostics.Stopwatch.GetTimestamp(); do { var j = _jobs.Dequeue(); Calmly(() => Clocked(j.Method.Name, j)); } while (_acc >= 1 && _jobs.Count > 0 && System.Diagnostics.Stopwatch.GetElapsedTime(began).TotalMilliseconds < 5); /* behind: small ones together */ } else if (_acc >= 1) { _acc -= 1; Beat(); }
    }
    /// <summary>True while the city changes by itself. Ground, yards and trees show that calmly, one piece after another; what a player does they show at once.</summary>
    public bool Growing { get; private set; } public void Calmly(Action a) { bool was = Growing; Growing = true; try { a(); } finally { Growing = was; } }
    /// <summary>For tests: told what each step of the city is called and how many milliseconds it took.</summary>
    public static Action<string, double> Timed; /* and how many bytes of memory it asked for */ public static Action<string, long> Weighed; internal static void Clocked(string what, Action a) { if (Timed == null) { a(); return; } long t = System.Diagnostics.Stopwatch.GetTimestamp(), had = GC.GetAllocatedBytesForCurrentThread(); a(); Timed?.Invoke(what, System.Diagnostics.Stopwatch.GetElapsedTime(t).TotalMilliseconds); Weighed?.Invoke(what, GC.GetAllocatedBytesForCurrentThread() - had); }

    /// <summary>The same for the rest of a method: using var _ = City.Lapse("name").</summary>
    public static Stretch Lapse(string what) => new(Timed == null ? null : what); public readonly struct Stretch : IDisposable { readonly string _what; readonly long _t; public Stretch(string what) { _what = what; _t = what == null ? 0 : System.Diagnostics.Stopwatch.GetTimestamp(); } public void Dispose() { if (_what != null) Timed?.Invoke(_what, System.Diagnostics.Stopwatch.GetElapsedTime(_t).TotalMilliseconds); } }
    /// <summary>A whole date at once, for tests and for catching up.</summary>
    public void StepDay() { while (_jobs.Count > 0) _jobs.Dequeue()(); for (int k = 0; k < Beats; k++) { double h = 24.0 / DaysNow / Beats; Clock += h; Flowing(h, h, true); Crashes(24f / DaysNow / Beats); BurnFires(MonthSeconds[0] / DaysNow / Beats); Beat(); while (_jobs.Count > 0) _jobs.Dequeue()(); } }

    void Beat()
    {
        int b = _beat++; Day = Math.Round((Day + 1.0 / Beats) * Beats) / Beats; bool date = Day == Math.Floor(Day); int d = (int)Day;
        _jobs.Enqueue(() => { if (ServicesDirty) { UpdateServices(); ServicesDirty = false; } }); _jobs.Enqueue(GrowConstruction); _jobs.Enqueue(Census); _jobs.Enqueue(UpdateHoods); _jobs.Enqueue(HoodPeople); _jobs.Enqueue(HoodPlots); _jobs.Enqueue(Labour); if (date) _jobs.Enqueue(FriendsDay); if (b % 7 == 5) { _jobs.Enqueue(Enroll); int at_ = Net.Edges.Count >= BigFrom ? 1 : 3; for (int k = 0; k < 9; k += at_) { int first = k; _jobs.Enqueue(() => Clocked("services", () => UpdateServices(first, at_))); } }
        _jobs.Enqueue((b % 6) switch { 0 => Supplies, 1 => UpdateAir, 2 => UpdateNoise, 3 => UpdateCrime, 4 => UpdateLand, _ => Aging }); _jobs.Enqueue(ComputeDemand); if (b % 3 == 1) _jobs.Enqueue(HoodNeeds); _jobs.Enqueue(Develop); if (b % 2 == 0) _jobs.Enqueue(Infill); if (b % 5 == 2) _jobs.Enqueue(LevelUp); if (date && d % 7 == 3) _jobs.Enqueue(Incidents);
        if (b % 6 == 0 || RoadsVersion != _trafficRoads) _jobs.Enqueue(StartTraffic); if (date && Date.Day == 1) _jobs.Enqueue(() => { Month(); MonthPassed?.Invoke(); }); if (date) { _jobs.Enqueue(AskAboutZones); _jobs.Enqueue(() => DayPassed?.Invoke()); }
    }

    /// <summary>One-off maps that depend only on the land.</summary>
    public void Prepare()
    {
        ToScale(); Parallel.For(0, N, z =>
        {
            for (int x = 0; x < N; x++)
            {
                float wx = x * 16 + 8, wz = z * 16 + 8, h = Hf.Sample(wx, wz);
                _tmp[z * N + x] = h < 0 ? 1 : 0;
                _nature[z * N + x] = Math.Clamp(h / 160f, 0, 0.5f) + Math.Clamp(Hf.Slope(wx, wz) * 0.8f, 0, 0.15f);
            }
        });
        Blur(_tmp, 9); Blur(_tmp, 9);
        for (int i = 0; i < _nature.Length; i++) _nature[i] = Math.Min(1, _nature[i] * 0.5f + MathF.Sqrt(Math.Clamp(_tmp[i] * 2.2f, 0, 1)) * 0.45f);
        Here.Apply(); UpdateServices(); UpdateAir(); UpdateNoise(); UpdateLand(); UpdateCrime(); Census(); ComputeDemand();
    }

    // ------------------------------------------------------------ maps

    void Blur(float[] a, int r)
    {
        float k = 1f / (2 * r + 1);
        Parallel.For(0, N, z =>
        {
            float s = 0; int o = z * N;
            for (int x = -r; x <= r; x++) s += a[o + Math.Clamp(x, 0, N - 1)];
            for (int x = 0; x < N; x++) { _tmp2[o + x] = s * k; s += a[o + Math.Min(x + r + 1, N - 1)] - a[o + Math.Max(x - r, 0)]; }
        });
        // Down the map in strips of 64 columns: memory lies in rows, so a column on its own would fetch a new piece of it at every step.
        const int Strip = 64; Parallel.For(0, (N + Strip - 1) / Strip, q =>
        {
            int x0 = q * Strip, w = Math.Min(N - x0, Strip); Span<float> s = stackalloc float[Strip]; s.Clear();
            for (int z = -r; z <= r; z++) { var row = _tmp2.AsSpan(Math.Clamp(z, 0, N - 1) * N + x0, w); for (int x = 0; x < w; x++) s[x] += row[x]; }
            for (int z = 0; z < N; z++) { var to = a.AsSpan(z * N + x0, w); var next = _tmp2.AsSpan(Math.Min(z + r + 1, N - 1) * N + x0, w); var gone = _tmp2.AsSpan(Math.Max(z - r, 0) * N + x0, w); for (int x = 0; x < w; x++) { to[x] = s[x] * k; s[x] += next[x] - gone[x]; } }
        });
    }

    static void Stamp(float[] a, Vector2 c, float radius, float v, bool max, int top = 0, int below = int.MaxValue)
    {
        int r = (int)(radius / 16) + 1, cx = (int)(c.X / 16), cz = (int)(c.Y / 16);
        float one = 1 / (radius * radius); for (int z = Math.Max(top, cz - r); z <= Math.Min(Math.Min(N, below) - 1, cz + r); z++) for (int x = Math.Max(0, cx - r); x <= Math.Min(N - 1, cx + r); x++)
        {
            float dx = x * 16 + 8 - c.X, dz = z * 16 + 8 - c.Y, dd = (dx * dx + dz * dz) * one; if (dd >= 1) continue;
            float f = v * (1 - dd); int i = z * N + x;
            if (max) a[i] = Math.Max(a[i], f); else a[i] += f;
        }
    }

    float Fund(CivicDef d) => Funding.TryGetValue(d.Group, out float f) ? f : 1;

    List<(Vector2 at, float radius, float v)>[] _roundMarks; void UpdateServices() => UpdateServices(0, 9);
    readonly List<(Vector2 at, float radius, float v)>[] _marked = new List<(Vector2, float, float)>[9]; /// <summary>For tests: how many service maps were drawn, and how many were the same as before.</summary>
    public int MapsDrawn, MapsKept;
    /// <summary>The regular round draws three of the nine maps at a time, each in a frame of its own. Whatever the player changes is drawn at once.</summary>
    void UpdateServices(int first, int count)
    {
        // Each map on its own thread: a big city has many hundred parks and stations, and some of them reach a kilometer.
        var maps = new[] { CovPolice, CovFire, CovHealth, CovSchool, CovHigh, CovCollege, CovCulture, CovPark, _civicValue }; var marks = first > 0 && _roundMarks != null ? _roundMarks : null; /* the second and third part of a round draw what the first one found */
        if (marks == null) { marks = maps.Select(_ => new List<(Vector2 at, float radius, float v)>()).ToArray(); ListServing(); var crowd = Loads(); foreach (var b in Buildings.Values)
        {
            if (b.Base) continue; var d = b.Civic; if (d == null && b.Look >= Look.UqStacked && b.State == BuildState.Active && Special.Of(b.Look) is { Value: > 0 } odd) marks[8].Add((b.Center, odd.Radius, odd.Value)); /* people like to live near something special */ if (d == null || b.State != BuildState.Active) continue;
            float f = Fund(d) * (b.Powered || d.Group == "Parks" ? 1 : 0.35f) * crowd.GetValueOrDefault(b.Id, 1); float room = b.Places > 1 && d.Students > 0 ? Math.Clamp(1.1f * b.Places / Math.Max(1, b.Users), 0.35f, 1) * SchoolStaff : 1;
            void Mark(int map, float v) => marks[map].Add((b.Center, d.Radius, v));
            if (d.Police > 0) Mark(0, d.Police * f); if (d.Fire > 0) Mark(1, d.Fire * f); if (d.Health > 0) Mark(2, d.Health * f); if (d.School > 0) Mark(3, d.School * f * room); if (d.High > 0) Mark(4, d.High * f * room);
            if (d.College > 0) Mark(5, d.College * f * room); if (d.Culture > 0) Mark(6, d.Culture * f); if (d.Park > 0) Mark(7, d.Park * (0.4f + 0.6f * f)); if (d.Value != 0) Mark(8, d.Value);
        } } _roundMarks = first + count < 9 ? marks : null;
        // A map whose places are exactly the same as last time is still right.
        var todo = Enumerable.Range(first, count).Where(k => _marked[k] == null || !marks[k].SequenceEqual(_marked[k])).ToArray(); MapsDrawn += todo.Length; MapsKept += count - todo.Length; if (todo.Length == 0) return;
        const int Bands = 24; Parallel.For(0, todo.Length * Bands, q => { int k = todo[q / Bands], top = N * (q % Bands) / Bands, below = N * (q % Bands + 1) / Bands; Array.Clear(maps[k], top * N, (below - top) * N); foreach (var (at, radius, v) in marks[k]) Stamp(maps[k], at, radius, v, k < 7, top, below); }); foreach (int k in todo) _marked[k] = marks[k];
    }
    void UpdateAir()
    {
        Array.Clear(Air);
        foreach (var b in Buildings.Values)
        {
            if (b.Base || b.State == BuildState.Construction) continue; float v = 0; int i = W.SimIndex(b.Center.X, b.Center.Y);
            if (b.Civic != null) v = b.Civic.Air * 60; else v = b.Dev switch { Dev.ID => b.Count * 0.26f, Dev.IM => b.Count * 0.15f, Dev.IR => b.Count * 0.08f, _ => 0 };
            if (v > 0) Air[i] += v;
        }
        foreach (var e in Net.Edges.Values)
        {
            float t = (e.TotalCars + 3 * (e.Trucks[0] + e.Trucks[1])) * 0.00055f * (Junctions.Bustle / 3f); if (t <= 0 || e.Closed) continue;
            for (float s = 8; s < e.Length; s += 16) { var p = e.C.At(s); Air[W.SimIndex(p.X, p.Y)] += t; }
        }
        Blur(Air, 4); Blur(Air, 9);
        Parallel.For(0, N, z => { for (int i = z * N, end = i + N; i < end; i++) Air[i] = 1 - MathF.Exp(-Air[i] * 2.4f); });
    }

    void UpdateNoise()
    {
        Array.Clear(Noise);
        foreach (var e in Net.Edges.Values)
        {
            float t = MathF.Sqrt(e.TotalCars * (e.T.Fast ? 1.6f : 1)) * 0.011f; if (t < 0.02f || e.Closed) continue;
            for (float s = 8; s < e.Length; s += 16) { var p = e.C.At(s); int i = W.SimIndex(p.X, p.Y); Noise[i] = Math.Max(Noise[i], t); }
        }
        foreach (var b in Buildings.Values)
        {
            if (b.Base || b.State != BuildState.Active) continue;
            if (b.Civic is { Noise: > 0 } d) Stamp(Noise, b.Center, Math.Min(d.Radius, 300), d.Noise, true);
            // Loading docks, forklifts and shift changes: industry stays a bad neighbour even without smoke.
            else if (b.Dev is Dev.ID or Dev.IM) Stamp(Noise, b.Center, 150, b.Dev == Dev.ID ? 0.42f : 0.28f, true);
        }
        Blur(Noise, 1); Blur(Noise, 2);
        for (int i = 0; i < Noise.Length; i++) Noise[i] = Math.Min(1, Noise[i] * 1.6f);
    }

    void UpdateCrime()
    {
        Array.Clear(Crime);
        foreach (var b in Buildings.Values)
        {
            if (b.Base || b.Civic != null || b.State == BuildState.Construction) continue;
            float w = b.Wealth == 1 ? 1f : b.Wealth == 2 ? 0.45f : 0.3f;
            Crime[W.SimIndex(b.Center.X, b.Center.Y)] += b.State == BuildState.Abandoned ? 1.6f : b.Count * 0.010f * w * (1 + (HoodOf(b)?.JoblessOf(b.Wealth) ?? Unemployment) * 3) * (1.3f - b.Education / 200f);
        }
        Blur(Crime, 3); Blur(Crime, 5);
        Parallel.For(0, N, z => { for (int i = z * N, end = i + N; i < end; i++) Crime[i] = (1 - MathF.Exp(-Crime[i] * 4.2f)) * (1 - 0.74f * Math.Min(1, CovPolice[i] * 1.15f)); });
    }

    void UpdateLand()
    {
        Array.Clear(_tmp);
        foreach (var b in Buildings.Values)
        {
            if (b.Base || b.State == BuildState.Construction) continue;
            _tmp[W.SimIndex(b.Center.X, b.Center.Y)] += b.State == BuildState.Abandoned ? -1.6f : b.Civic != null ? 0 : b.Wealth == 3 ? 2.2f : b.Wealth == 2 ? 0.8f : b.Dev == Dev.ID ? -2.6f : b.Dev == Dev.IM ? -1.5f : -0.15f;
        }
        Blur(_tmp, 3); Blur(_tmp, 6);
        Parallel.For(0, N, z => { for (int i = z * N, end = i + N; i < end; i++)
        {
            // What makes land good is not limited to 1 before smoke, crime and noise take their part: tried for 4.5, that took 11% off all property in Harbor Mesa and left hundreds of buildings on spots too bad to last.
            float near = Math.Clamp(_tmp[i] * 2.2f, -0.3f, 0.24f), good = 0.17f + _nature[i] * 0.60f + Math.Min(0.35f, CovPark[i] * 0.26f) + _civicValue[i] * 0.8f + Math.Max(0, near) + CovSchool[i] * 0.05f + CovCulture[i] * 0.06f;
            float t = good + Math.Min(0, near) - Air[i] * 0.55f - Crime[i] * 0.30f - Noise[i] * 0.12f - GarbageLoad * 0.12f;
            LandValue[i] += (Math.Clamp(t, 0, 1) - LandValue[i]) * 0.35f;
        } });
    }

    // ------------------------------------------------------------ totals

    void Census()
    {
        SideLook();
        Array.Clear(Pop); Array.Clear(JobsBy); Array.Clear(Supply); Jobs = 0; _grown.Clear();
        double edu = 0, hp = 0, land = 0, air = 0, crime = 0, com = 0, happy = 0; int people = 0, blds = 0;
        foreach (var b in Buildings.Values)
        {
            if (b.Base) continue; if (b.Civic != null) { if (b.State == BuildState.Active) Jobs += b.Count; continue; }
            _grown.Add(b);
            if (b.State == BuildState.Abandoned) continue;
            if (b.State != BuildState.Active) continue;
            int c = b.Count, i = W.SimIndex(b.Center.X, b.Center.Y); blds++; land += LandValue[i];
            if (b.IsHome) { Pop[b.Wealth] += c; people += c; edu += b.Education * c; hp += (45 + 50 * CovHealth[i] - 40 * Air[i]) * c; air += Air[i] * c; crime += Crime[i] * c; com += b.Commute * c; happy += b.Desirability * c; }
            else { JobsBy[(int)b.Dev] += c; Jobs += c; }
        }
        // Only now, with everybody counted: Grown follows Population, which is still being added up in the loop above. HoodCensus counts the same way.
        float least = Mathf.Lerp(0.75f, 0.45f, Grown); foreach (var b in _grown) if (b.State != BuildState.Abandoned) Supply[(int)b.Dev] += b.State == BuildState.Construction ? b.Capacity * 0.9f : b.Capacity * Math.Max(b.Occupancy, b.IsHome ? 0.75f : least);
        if (people > 0)
        {
            Education = (float)(edu / people); Health = (float)Math.Clamp(hp / people, 5, 100); AvgAir = (float)(air / people); AvgCrime = (float)(crime / people); AvgCommute = (float)(com / people);
            float r = 50 + ((float)(happy / people) - 0.60f) * 85 - AvgCrime * 34 - AvgAir * 30 - Math.Max(0, Unemployment - 0.04f) * 130 - GarbageLoad * 18 - PowerLoss - WaterLoss - (Tax.Average() - 9) * 4.5f + (Education - 55) * 0.10f - (1 - RoadState) * 22 + (WageAvg - 1) * 25
                + (SchoolAge[0] > 60 ? (EnrollmentRate(0) - 0.6f) * 14 : 0) + (SchoolAge[1] > 60 ? (EnrollmentRate(1) - 0.5f) * 8 : 0) - Math.Max(0, AvgCommute - TripFine) * 0.9f;
            Rating += (Math.Clamp(r, 0, 100) - Rating) * 0.02f;
        }
        AvgLand = blds > 0 ? (float)(land / blds) : 0;
    }

    /// <summary>Share of the power or water the city needs that nobody makes: 0 while there is enough.</summary>
    public static float Missing(float used, float made) => used <= made ? 0 : Math.Clamp(1 - made / used, 0, 1);
    /// <summary>Points of contentment a shortage costs. Two percent missing is hardly noticed; with a quarter missing whole blocks are without, and it doesn't get worse than that.</summary>
    const float Grave = 0.25f; public float PowerLoss => 14 * Math.Min(1, Missing(PowerUsed, PowerMade) / Grave); public float WaterLoss => 10 * Math.Min(1, Missing(WaterUsed, WaterMade) / Grave);
    /// <summary>Minutes to work that nobody minds. People in a big city expect a longer way than people in a small town: 14 up to 20,000 people, 16 at 50,000, 19 at 180,000, 21 at 440,000.</summary>
    public float TripFine => 14 + 2.2f * MathF.Log(Math.Max(1, Population / 20000f));

    /// <summary>Jobs that residents can reach beyond the map through road connections.</summary>
    /// <summary>Jobs beyond the map that people here would take. More want to leave than a small road carries: what holds them back is the road itself, once it is full.</summary>
    public float OutsideJobs() => Connections == 0 ? 0 : Areas.Count > 0 ? AreaJobs() : Math.Min(180 + Connections * 420 + Exits * 1000, 140 + Population * 0.22f);

    // ------------------------------------------------------------ desirability

    /// <summary>How much a developer type likes a spot, about 0 to 1.2. Growth needs 0.42.</summary>
    public float Score(Dev d, Vector2 p, RoadEdge e) => Appeal(d, SpotFor(d, p, e));
    /// <summary>Everything about a spot that counts in its score. Kept apart from the score itself, so the panel of an empty plot can ask what one better thing would change (PlotWhy.cs).</summary>
    readonly record struct PlotSpot(float Land, float Air, float Crime, float Noise, float Park, float School, float Health, float Police, float Trip, float Customers, float Freight, float Garbage, float College, float Learned, float NoParking, float NoFire, float Litter, float NoSchool, float NoDoctor);
    PlotSpot SpotFor(Dev d, Vector2 p, RoadEdge e)
    {
        int i = W.SimIndex(p.X, p.Y); var h = e?.Hood; float com = e == null ? 1 : Math.Clamp((e.CommuteMin - EasyTrip) / 30f, -0.25f, 1) + (d <= Dev.R3 ? 1.1f * Math.Max(0, e.Jobless - 0.07f) + 0.12f * e.Wear : 0);
        return new(LandValue[i], Air[i], Crime[i], Noise[i], Math.Min(1, CovPark[i]), CovSchool[i] * 0.6f + CovHigh[i] * 0.4f, CovHealth[i], CovPolice[i], com, e?.Customers ?? 0, e == null ? 1 : Math.Clamp((e.FreightMin - 8f) / 40f, 0, 1), GarbageLoad, CovCollege[i], Education, h == null ? 0 : ParkLack(e), h == null ? 0 : h.Need[(int)NeedKind.Fire], h == null ? 0 : h.Need[(int)NeedKind.Garbage], h == null ? 0 : h.Need[(int)NeedKind.School] * Minds, h == null ? 0 : h.Need[(int)NeedKind.Health] * Minds);
    }
    static float Appeal(Dev d, in PlotSpot s)
    {
        float lv = s.Land, air = s.Air, cr = s.Crime, no = s.Noise, park = s.Park, sch = s.School, hp = s.Health, po = s.Police, com = s.Trip, cu = s.Customers, fr = s.Freight, g = s.Garbage, college = s.College;
        return -Drawback(d, s.NoParking, s.NoFire, s.Litter) - (d <= Dev.R3 ? 0.15f * s.NoSchool + 0.11f * s.NoDoctor : 0) + d switch
        {
            Dev.R1 => 0.62f + 0.10f * lv + 0.10f * park + 0.08f * sch + 0.06f * hp - 0.42f * air - 0.20f * cr - 0.15f * no - 0.28f * com - 0.15f * g,
            Dev.R2 => 0.42f + 0.42f * lv + 0.18f * park + 0.16f * sch + 0.10f * hp + 0.06f * po - 0.80f * air - 0.36f * cr - 0.24f * no - 0.30f * com - 0.20f * g,
            Dev.R3 => 0.10f + 0.90f * lv + 0.22f * park + 0.18f * sch + 0.12f * hp + 0.08f * po - 1.25f * air - 0.60f * cr - 0.34f * no - 0.28f * com - 0.3f * g,
            Dev.CS1 => 0.44f + 0.45f * cu - 0.10f * cr - 0.12f * air, Dev.CS2 => 0.34f + 0.45f * cu + 0.28f * lv - 0.30f * cr - 0.32f * air - 0.1f * g, Dev.CS3 => 0.05f + 0.42f * cu + 0.80f * lv - 0.45f * cr - 0.6f * air,
            Dev.CO2 => 0.40f + 0.42f * lv + 0.14f * cu + 0.12f * college - 0.42f * air - 0.30f * cr - 0.10f * com, Dev.CO3 => 0.12f + 0.86f * lv + 0.12f * cu + 0.18f * college - 0.6f * air - 0.4f * cr,
            Dev.IR => 0.60f - 0.35f * lv, Dev.ID => 0.80f - 0.75f * lv - 0.16f * fr, Dev.IM => 0.68f - 0.45f * lv - 0.18f * fr - 0.06f * cr, Dev.IHT => 0.36f + 0.22f * lv + 0.30f * s.Learned / 100f + 0.1f * college - 0.65f * air - 0.25f * cr,
            _ => 0
        };
    }

    // ------------------------------------------------------------ growth

    void GrowConstruction()
    {
        foreach (var b in Buildings.Values)
        {
            b.Age += 1f / Beats;
            if (b.State != BuildState.Construction) continue;
            b.Progress += b.PerBeat;
            if (b.Progress >= 1) { b.Progress = 1; b.State = BuildState.Active; if (b.Civic == null) b.Occupancy = 0.35f; else ServicesDirty = true; }
            BuildingChanged?.Invoke(b);
        }
    }

    int StageCap(int pop) => pop < 300 ? 2 : pop < 1000 ? 3 : pop < 2800 ? 4 : pop < 7000 ? 5 : pop < 16000 ? 6 : pop < 36000 ? 7 : 8;

    void RefreshFree()
    {
        if (_freeVersion == Zones.Version) return; _freeVersion = Zones.Version;
        foreach (var l in _free) l.Clear();
        var strips = Zones.Strips.Values.ToArray(); var found = new List<ZoneCell>[Fast.Parts]; /* side by side, and put together in the same order as one after the other */ Fast.InParts(strips.Length, (p, from, to) => { var l = found[p] = new(); for (int i = from; i < to; i++) foreach (var s in strips[i]) for (int c = 0; c < s.Cols; c++) { var x = s.At(c, 0); if (x != null && x.Zone != Zone.None && x.Zone != Zone.Civic && !Asleep(x.Zone, x.C)) l.Add(x); } }); foreach (var l in found) foreach (var x in l) _free[(int)x.Zone].Add(x);
    }

    /// <summary>Plots with nothing on them. In a big city they are few among a hundred thousand, and a builder who only looked around at random would hardly ever see one.</summary>
    readonly List<ZoneCell>[] _vacant = Enumerable.Range(0, (int)Zone.Count).Select(_ => new List<ZoneCell>()).ToArray();
    void RefreshVacant() { for (int z = 1; z < _vacant.Length; z++) { var all = _free[z]; var here = _vacant[z]; here.Clear(); if (all.Count == 0) continue; var found = new List<ZoneCell>[Fast.Parts]; Fast.InParts(all.Count, (p, from, to) => { var l = found[p] = new(); for (int i = from; i < to; i++) { var c = all[i]; if (c.B == null || c.B.State == BuildState.Abandoned) l.Add(c); } }); foreach (var l in found) here.AddRange(l); } }

    void Develop()
    {
        RefreshFree(); CountUprooted();
        int tries = Math.Min(46, 7 + Population / 400) + Math.Clamp((Population - 20000) / 3500, 0, 110); RefreshVacant(); if (Boost && Push > 1) tries = (int)(tries * Push);
        // In a very big city a few builders a frame, or all of them together would hold it up.
        int few = Net.Edges.Count >= BigFrom ? 8 : 16; for (; tries > few * 3 / 2 && !Boost; tries -= few) _jobs.Enqueue(() => Clocked("Develop", () => Build(few))); Build(tries);
    }
    void Build(int tries)
    {
        if (_freeVersion != Zones.Version) { RefreshFree(); RefreshVacant(); }
        for (int t = 0; t < tries; t++)
        {
            // Pick a type with demand, favouring the most wanted.
            float sum = 0; for (int d = 0; d < Demand.Length; d++) if (AskedFor(d) > LeastAsked) sum += MathF.Sqrt(AskedFor(d));
            if (sum <= 0) return;
            float r = (float)_rng.NextDouble() * sum; int dev = 0;
            for (; dev < Demand.Length - 1; dev++) if (AskedFor(dev) > LeastAsked) { r -= MathF.Sqrt(AskedFor(dev)); if (r <= 0) break; }
            if (AskedFor(dev) <= LeastAsked) continue;
            TryGrow((Dev)dev);
        }
    }

    static readonly Zone[][] ZonesFor = Enumerable.Range(0, (int)Dev.Count).Select(d => Enumerable.Range(1, (int)Zone.Count - 1).Select(z => (Zone)z).Where(z => Lots.ByZone[(int)z].Contains((Dev)d)).ToArray()).ToArray();

    /// <summary>What a site must offer by itself. Buildings give up below 0.26, so anything started under this would fail and be tried again for ever, however much it is wanted.</summary>
    const float Viable = 0.335f; int _dear; /// <summary>Days before anyone thinks of replacing a building.</summary>
    const float Settled = 55;
    /// <summary>People who lost their home because something new goes up on their lot, by the building that takes its place, and the day it happened. They count until as many live there again, or for a month: by then they have found something else.</summary>
    readonly Dictionary<int, (int people, double day)> _uprooted = new(); int _away;
    /// <summary>The largest part of all people that may be without their home at once because of that. A town that was built in a few weeks is old enough to be replaced all at the same time, and without this it would tear itself down.</summary>
    public static float UprootMost = 0.05f;
    /// <summary>Whether a home with this many people has to wait until others that were torn down are lived in again. One at a time always may go, however small the town.</summary>
    bool Waits(int people) => !Boost && _away > 0 && _away + people > Population * UprootMost;
    bool _uprootedKnown; /* A saved city does not say who had to go. Something new has about twice the room of what it replaces, so after opening every home that is being built counts for half its size. */
    void CountUprooted() { if (!_uprootedKnown) { _uprootedKnown = true; foreach (var b in Buildings.Values) if (b.IsHome && b.State == BuildState.Construction) _uprooted[b.Id] = (b.Capacity / 2, Day); } _away = 0; foreach (var (id, q) in _uprooted.ToArray()) { int still = Buildings.TryGetValue(id, out var b) && b.State != BuildState.Abandoned && Day - q.day <= 30 ? q.people - (b.State == BuildState.Active ? b.Count : 0) : 0; if (still <= 0) _uprooted.Remove(id); else _away += still; } }

    /// <summary>What a spot must score with everything counted before anybody starts there, how much of that can be luck, what the wishes of the neighborhood add or take, the point from which a neighborhood has too much of a kind, and how much of a kind the city must ask for.</summary>
    const float StartScore = 0.42f, StartLuck = 0.10f, HoodPull = 0.16f, HoodFull = -0.45f, LeastAsked = 3;
    /// <summary>What the city still wants of a kind once the rooms that stand empty are filled.</summary>
    float AskedFor(int d) => Demand[d] - Spare[d];
    /// <summary>High-rise mix keeps homes and businesses in balance: whether a neighborhood has too much of one for another of this kind.</summary>
    static bool Lopsided(Zone z, Hood h, Dev dev) { if (z != Zone.ComHigh || h == null) return false; float all = h.TownHomes + h.TownJobs; return all > 60 && (Lots.IsHomeDev(dev) ? h.TownHomes > all * 0.62f : h.TownJobs > all * 0.62f); }
    /// <summary>For tests: told which plot a builder went for (null when none was good enough) and whether something came of it. Off: a builder gives up after the first plot, as up to 4.4.</summary>
    public static Action<Dev, ZoneCell, bool> PlotTried; public static bool NextPlot = true; readonly List<(ZoneCell c, float s)> _plotPicks = new();

    void TryGrow(Dev dev)
    {
        // Sample a few plots and keep the most desirable: that is how districts sort themselves out.
        var zs = ZonesFor[(int)dev]; _plotPicks.Clear(); int total = 0; foreach (var z in zs) total += _free[(int)z].Count;
        if (total == 0) return; int open = 0; if (Grown > 0) foreach (var z in zs) open += _vacant[(int)z].Count;
        for (int k = 0; k < 16; k++)
        {
            bool look = k % 2 == 1 && open > 0; int i = _rng.Next(look ? open : total); ZoneCell c = null; foreach (var z in zs) { var l = look ? _vacant[(int)z] : _free[(int)z]; if (i < l.Count) { c = l[i]; break; } i -= l.Count; }
            if (c == null || c.St.At(c.Col, c.Row) != c || !c.St.E.T.Zonable) continue;
            if (c.B != null && (c.B.Civic != null || c.B.Fixed || c.B.State == BuildState.Construction || (c.B.State == BuildState.Active && (c.B.Age < Settled || c.B.IsHome && Waits(c.B.Count))))) continue;
            float raw = Score(dev, c.C, c.St.E); if (raw < Viable) { if (dev is Dev.ID or Dev.IM) _dear++; continue; } float s = raw + (float)_rng.NextDouble() * StartLuck - (c.B != null && c.B.State == BuildState.Active ? 0.10f : 0);
            // Streets fill up from what already stands, so a district closes in before it spreads.
            if (c.Asked is { } ask && !Lots.Makes(c.Zone, dev, ask)) continue; /* the player wants one type here, and this builder does not make it */ var hd = c.St.E.Hood; if (Lopsided(c.Zone, hd, dev)) continue; if (hd != null && !Boost) { if (hd.Bar[(int)dev] < HoodFull) continue; s += HoodPull * hd.Bar[(int)dev]; } s += Company(c); if (s > StartScore) _plotPicks.Add((c, s));
        }
        if (_plotPicks.Count == 0) { PlotTried?.Invoke(dev, null, false); return; } _plotPicks.Sort((a, b) => b.s.CompareTo(a.s));
        // A gap of a plot or two between finished lots looks best of all, having neighbors on both sides, but no workshop or warehouse fits in it. An old city is full of such gaps. When nothing can stand
        // on the empty plot a builder went for, they look at the next best one; before, the whole attempt was lost, and open blocks stayed empty however much was wanted.
        ZoneCell last = null; int looked = 0; foreach (var (c, s) in _plotPicks)
        {
            if (c == last) continue; last = c; bool empty = c.B == null, done = BuildOn(dev, c, s); PlotTried?.Invoke(dev, c, c.B != null && empty); if (done || !empty || open == 0 || !NextPlot || ++looked == 4) return;
        }
    }

    /// <summary>Puts up the best that fits on a plot. False when nothing fits there; true when something was built, or when what stopped it has nothing to do with the shape of the plot.</summary>
    bool BuildOn(Dev dev, ZoneCell best, float bs)
    {
        bs -= Company(best) + (best.St.E.Hood is { } bh && !Boost ? HoodPull * bh.Bar[(int)dev] : 0);
        var zone = best.Zone; var st = best.St;
        if (!HasPower(st.E.Comp)) { _noPower++; return true; }
        var (s0, s1) = Lots.Stages(zone); int cap = Math.Min(s1, StageCap(Population));
        int stage = Math.Clamp(1 + (int)((bs - 0.38f) * 15f), s0, Math.Max(s0, cap));
        if (cap < s0 && zone is Zone.ResHigh or Zone.ComHigh or Zone.IndHigh or Zone.ResTower or Zone.ComTower) stage = s0;
        if (zone is Zone.ResTower or Zone.ComTower) stage = Math.Max(stage, Math.Min(s1, s0 + (int)(bs * 3)));
        // With a center set, distance from it decides how tall every high-rise zone builds.
        int room = Math.Min(8, StageCap(Population) + 2); bool shaped = (HighRise(zone) || zone == Zone.ResHigh) && Centers.Count > 0 && FromCenter(best.C) <= 1;
        // In the ring around a circle Apartments are a little taller than elsewhere.
        if (zone == Zone.ResHigh && !shaped && NearCenter(best.C)) stage = Math.Clamp(stage + (InnerRing(best.C) ? 1 : 0), s0, Math.Max(s0, 5));
        // Without parking, transit or fire cover nobody lends money for anything tall. Zones that are only for towers stay empty.
        int roof = Ceiling(st.E.Hood, out _); if (shaped) { if (roof < s0 && zone is Zone.ResTower or Zone.ComTower && roof < s0) return true; if (dev <= Dev.R3 && !HasWater(st.E.Comp)) room = 3; if (_rimAge++ % 400 == 0) Rims(); if (FloorsAt(best.C, PeakOf(Math.Min(room, roof))) is { } fl) { GrowTall(best, dev, zone, fl, FloorsAt(best.C, 0, false) ?? LeastFlats, bs); return true; } } if (roof < stage) { if (roof < s0 && zone is Zone.ResTower or Zone.ComTower) { if (roof < s0) return true; } stage = Math.Max(Math.Min(stage, roof), s0); }
        if (dev <= Dev.R3 && !HasWater(st.E.Comp)) stage = Math.Min(stage, s0);
        if (best.Asked is { } ask) stage = Math.Max(stage, s0 = Lots.LeastStage(zone, ask)); for (; stage >= s0; stage--) if (GrowAt(best, dev, zone, stage, bs)) return true; return false;
    }

    /// <summary>Being next to finished lots is worth more to a developer than being first on an empty street.</summary>
    float Company(ZoneCell c)
    {
        if (c.B != null) return 0; bool l = Near(-1), r = Near(1); if (l && r) return 0.26f; if (l || r) return 0.17f; bool any = false; for (int i = 0; i < c.St.Cols && !any; i++) any = c.St.At(i, 0)?.B != null; if (any) return 0.03f;
        foreach (var n in new[] { c.St.E.A, c.St.E.B }) foreach (var e in n.Edges) if (e != c.St.E && Zones.Strips.TryGetValue(e.Id, out var ss)) foreach (var s in ss) for (int i = 0; i < s.Cols; i += Math.Max(1, s.Cols - 1)) if (s.At(i, 0)?.B != null) return -0.02f;
        return _grown.Count < 12 ? 0 : -0.10f;
        bool Near(int d) { for (int k = 1; k <= 2; k++) { var x = c.St.At(c.Col + d * k, 0); if (x == null) return k == 1; if (x.B != null) return true; if (x.Zone != c.Zone) return false; } return false; }
    }

    /// <summary>Lets the lot next door take in plots that are too narrow for anything of their own.</summary>
    bool Absorb(Strip st, int l, int r, Zone zone)
    {
        if (r - l > 2) return false;
        foreach (int side in new[] { -1, 1 })
        {
            var b = st.At(side < 0 ? l - 1 : r + 1, 0)?.B; if (b == null || b.Civic != null || b.Zone != zone || b.State != BuildState.Active || b.Edge != st.E || st.At(l, 0)?.Asked is { } ask && ask != b.Look) continue; int c0 = 99, c1 = -1; foreach (var c in b.Cells) if (c.St == st && c.Row == 0) { c0 = Math.Min(c0, c.Col); c1 = Math.Max(c1, c.Col); } if (c1 < 0) continue;
            c0 = Math.Min(c0, l); c1 = Math.Max(c1, r); int w = c1 - c0 + 1; if (w > Math.Max(5, b.Spec.WidthCells + 2) || w > b.Spec.WidthCells * 2) continue; bool free = true; for (int c = l; c <= r && free; c++) for (int d = 0; d < b.Spec.DepthCells; d++) { var x = st.At(c, d); if (x == null || x.B != null || x.Zone != zone) { free = false; break; } } if (!free || !ZoneGrid.LotQuad(st, c0, c1 + 1, b.Spec.DepthCells, out var q)) continue;
            if (BuildingsIn(Poly.Bounds(q)).Any(o => o != b && Poly.Penetration(o.Ground, q) > 0.4f) || RoadThrough(q)) continue;
            Unregister(b); b.Spec = b.Spec with { WidthCells = (byte)w }; b.SetGround(q); float area = Poly.Area(q); b.Homes = Math.Max(b.Homes, Lots.HomesOf(b.Look, b.Spec.Stage, area, b.Wealth)); b.Capacity = Math.Max(b.Capacity, Lots.CapacityOf(b.Look, b.Dev, b.Spec.Stage, area)); LevelLot(b, null); Attach(b); Register(b); return true;
        }
        return false;
    }

    int _infillAt;
    /// <summary>
    /// Goes along the streets, a few at a time, and closes the gaps: one or two plots left between two lots, or at the end of a
    /// row, go to the neighbor, and plots behind a building that no street reaches become part of its garden.
    /// </summary>
    void Infill()
    {
        int n = _free.Sum(l => l.Count); if (n == 0) return; _rounds++; for (int k = 0; k < Math.Min(24, n); k++)
        {
            int i = (_infillAt += 7) % n; if (_infillAt > 1 << 28) _infillAt = 0; ZoneCell c = null; foreach (var l in _free) { if (i < l.Count) { c = l[i]; break; } i -= l.Count; } if (c == null || c.St.At(c.Col, c.Row) != c) continue; var st = c.St;
            if (c.B == null) { int a = c.Col, b = c.Col; while (st.At(a - 1, 0) is { B: null } x && x.Zone == c.Zone && c.Col - a < 3) a--; while (st.At(b + 1, 0) is { B: null } y && y.Zone == c.Zone && b - c.Col < 3) b++; if (b - a < 2 && Absorb(st, a, b, c.Zone)) RefreshFree(); continue; }
            var o = c.B; if (o.Civic != null || o.Fixed || o.State != BuildState.Active || o.Edge != st.E || BlazeAt(o) != null) continue; if (Garden(o.Look) && (!_spread.TryGetValue(o.Id, out int next) || _rounds >= next)) { _spread[o.Id] = _rounds + 30 + o.Id % 17; if (Spread(o) is { } wide) { Regrow(o, wide, o.Spec); continue; } } int c0 = 99, c1 = -1, deep = 0; foreach (var q in o.Cells) if (q.St == st) { c0 = Math.Min(c0, q.Col); c1 = Math.Max(c1, q.Col); deep = Math.Max(deep, q.Row + 1); } if (c1 < 0 || deep >= Strip.Rows) continue;
            int more = deep; for (; more < Strip.Rows; more++) { bool ok = true; for (int x = c0; x <= c1 && ok; x++) ok = st.At(x, more) is { B: null } q && q.Like(c); if (!ok) break; } var (_, _, _, d1) = Lots.SizeWish(o.Look, o.Spec.Stage); more = Math.Min(more, Math.Max(deep, d1)); if (more == deep || !ZoneGrid.LotQuad(st, c0, c1 + 1, more, out var quad) || BuildingsIn(Poly.Bounds(quad)).Any(z => z != o && Poly.Penetration(z.Ground, quad) > 0.4f) || RoadThrough(quad)) continue;
            Regrow(o, quad, o.Spec with { DepthCells = (byte)more });
        }
    }
    /// <summary>The same building on more ground.</summary>
    void Regrow(Building o, Vector2[] quad, BuildingSpec s)
    {
        float occ = o.Occupancy; Unregister(o); o.Spec = s; o.SetGround(quad); float area = Poly.Area(quad); o.Homes = Math.Max(o.Homes, Lots.HomesOf(o.Look, o.Spec.Stage, area, o.Wealth)); o.Capacity = Math.Max(o.Capacity, Lots.CapacityOf(o.Look, o.Dev, o.Spec.Stage, area)); LevelLot(o, null); Attach(o); Register(o); o.Occupancy = occ;
    }

    // ------------------------------------------------------------ corners that are left over

    int _rounds; readonly Dictionary<int, int> _spread = new();
    /// <summary>Homes that stand in a garden, which may have any shape. Houses that fill their lot from side to side would swell with it.</summary>
    static bool Garden(Look l) => l is Look.CottageLow or Look.SmallHouse or Look.House or Look.Mansion or Look.Duplex or Look.Triplex or Look.Fourplex or Look.CottageCourt or Look.GardenApartment;

    /// <summary>
    /// Between streets that meet at an angle some ground is left that is too small or too crooked for a building: the tip of a corner, a wedge between two rows of lots.
    /// The garden beside it takes it in. Returns the new corners of the lot, or null when there is nothing to take.
    /// </summary>
    Vector2[] Spread(Building b)
    {
        var q = (Vector2[])b.Ground.Clone(); bool any = false; foreach (var (m0, f0, f1, m1) in new[] { (0, 1, 2, 3), (1, 0, 3, 2), (3, 0, 1, 2) }) if (SpreadTo(b, q, m0, f0, f1, m1) is { } w) { q = w; any = true; } return any ? q : null;
    }
    /// <summary>Moves one side of a lot outwards, the one between the corners m0 and m1; f0 and f1 stay where they are.</summary>
    Vector2[] SpreadTo(Building b, Vector2[] q, int m0, int f0, int f1, int m1)
    {
        const float Far = 16, Slack = 0.35f; bool back = m0 == 3; float was = Poly.Area(q); Vector2 A = q[m0], B = q[m1], u = (A - q[f0]).Normalized(), v = (B - q[f1]).Normalized(), side = (B - A).Normalized(); if (A.DistanceTo(B) < 3) return null;
        // Nothing to do when neighbors or streets stand all along this side, which is so for nearly every lot.
        int open = 0; for (int i = 0; i < 4; i++) { var p = A.Lerp(B, (i + 0.5f) / 4) + (u + v).Normalized() * 2.2f; if (BuildingAt(p) == null && Net.Nearest(p, 26, out _, e => !e.T.IsSubway && e.C.Closest(p, out float d) >= 0 && d < e.Side) == null) open++; } if (open == 0) return null;
        float far = Far; if (back) far = Math.Min(far, Strip.Rows * W.Cell + 2 - Math.Max(A.DistanceTo(q[f0]), B.DistanceTo(q[f1]))); if (far < 1.5f) return null;
        var A1 = A + u * far; var B1 = B + v * far; if ((B1 - A1).Dot(side) < 2) { float k = (B - A).Dot(side); far *= (k - 2) / Math.Max(0.1f, k - (B1 - A1).Dot(side)); if (far < 1.5f) return null; A1 = A + u * far; B1 = B + v * far; }
        var P = new[] { A1, q[f0], q[f1], B1 }; bool Holds(Vector2 at, Vector2 n) { foreach (var c in q) if ((c - at).Dot(n) < -Slack) return false; return true; }
        // Streets and tracks cut off what lies in them, along the property line.
        var box = Poly.Bounds(P, 1); foreach (var e in Net.EdgesIn(box).Concat(Rail.EdgesIn(box))) { if (e.T.IsSubway) continue; for (int turn = 0; turn < 6 && P.Length > 2; turn++) { float worst = 0.04f; Vector2 at = default, n = default; for (int i = 0; i < P.Length; i++) { var a = P[i]; var c = P[(i + 1) % P.Length]; int steps = Math.Max(1, (int)(a.DistanceTo(c) / 2)); for (int k = 0; k < steps; k++) { var p = a.Lerp(c, k / (float)steps); float s = e.C.Closest(p, out float d); bool end = s < 0.01f || s > e.Length - 0.01f; float lim = end && (s < 1 ? e.A : e.B).Edges.Count == 1 ? e.T.IsPath ? 2 : 7.6f : e.Side; if (lim - d <= worst) continue; worst = lim - d; var on = e.C.At(s); n = end ? (b.Center - on).Normalized() : e.C.Right(s) * MathF.Sign((b.Center - on).Dot(e.C.Right(s))); at = on + n * (lim + 0.02f); } } if (worst <= 0.04f) break; if (!Holds(at, n)) return null; P = Poly.Clip(P, at, n); } }
        if (P.Length < 3) return null; box = Poly.Bounds(P); foreach (var o in BuildingsIn(box)) if (o != b && !Apart(o.Ground)) return null;
        if (P.Any(p => p.DistanceTo(A1) < 0.1f) && P.Any(p => p.DistanceTo(B1) < 0.1f) && (back || !Zones.CellsIn(box).Any(c => c.B == null && c.Row == 0 && c.Zone == b.Zone && Poly.Contains(P, c.C)))) return null; // open land, not a corner that is left over
        foreach (var c in Zones.CellsIn(box)) if (c.B == null && Poly.Penetration(P, c.P) > 0.5f && Poly.Penetration(q, c.P) < Slack && Hopeful(b, c) && !Apart(c.P)) return null;
        bool Apart(Vector2[] o)
        {
            if (Poly.Penetration(P, o) < 0.05f) return true; float s = MathF.Sign(Poly.SignedArea(o)), most = 0; Vector2[] best = null; void Try(Vector2 at, Vector2 n) { if (!Holds(at, n)) return; var r = Poly.Clip(P, at, n); if (r.Length < 3) return; float a = Poly.Area(r); if (a > most) { most = a; best = r; } }
            for (int i = 0; i < o.Length; i++) { var e = o[(i + 1) % o.Length] - o[i]; if (e.LengthSquared() > 0.01f) Try(o[i], new Vector2(e.Y, -e.X).Normalized() * s); } if (best == null) return false; P = best; return true;
        }
        // Of all corners of what is left, the two that give the largest lot with a decent shape. The front stays in line with the street, and the house may not get smaller.
        var pts = new List<Vector2> { A, B }; for (int i = 0; i < P.Length; i++) { pts.Add(P[i]); pts.Add(P[i].Lerp(P[(i + 1) % P.Length], 0.5f)); } float top = was + Math.Max(10, was * 0.04f), fits = Math.Min(0.88f, Fits(b.Spec, q) - 0.03f), turn0 = MathF.Sign(Poly.SignedArea(q)); var row = (q[1] - q[0]).Normalized(); Vector2[] won = null;
        foreach (var a in pts) { if (!Dry(a) || !back && MathF.Abs((a - A).Cross(row)) > 1.2f) continue; foreach (var c in pts) { if ((c - a).Dot(side) < 3 || !Dry(c)) continue; var w = (Vector2[])q.Clone(); w[m0] = a; w[m1] = c; float area = Poly.Area(w); if (area <= top || area > was * 2.3f || MathF.Sign(Poly.SignedArea(w)) != turn0 || !Decent(w) || !Faces(w) || Fits(b.Spec, w) < fits) continue; top = area; won = w; } }
        return won == null || RoadThrough(won) || Treads(won) || BuildingsIn(Poly.Bounds(won)).Any(o => o != b && Poly.Penetration(o.Ground, won) > 0.4f) ? null : won;
        bool Faces(Vector2[] w) { if (b.Edge is not { } e) return true; var mid = (w[0] + w[1]) / 2; float s = e.C.Closest(mid, out float d); return d < 0.5f || (e.C.At(s) - mid).Dot(b.Front) > 0.8f * d; } // not past the end of its street
        bool Dry(Vector2 p) { if (!W.Inside(p.X, p.Y, 4)) return false; float h = Hf.Sample(p.X, p.Y); return h > W.Water + 0.35f && MathF.Abs(h - b.Y) < 3; }
        bool Decent(Vector2[] w) { for (int i = 0; i < 4; i++) { var a = (w[(i + 1) % 4] - w[i]).Normalized(); var c = (w[(i + 3) % 4] - w[i]).Normalized(); if (a.Dot(c) is > 0.8f or < -0.87f || a.Cross(c) * turn0 <= 0) return false; } return true; }
    }
    /// <summary>Whether a lot reaches over the edge of a pavement, even with one corner.</summary>
    bool Treads(Vector2[] q)
    {
        foreach (var e in Net.EdgesIn(Poly.Bounds(q))) { if (e.T.IsPath || e.T.IsSubway) continue; float w = e.T.Half - 0.45f; for (float s = e.CutA + 0.5f; s < e.Length - e.CutB; s += 1) if ((Poly.Contains(q, e.C.Offset(s, w)) || Poly.Contains(q, e.C.Offset(s, -w))) && !e.BridgeAt(s)) return true; } return false;
    }
    /// <summary>How large the building of a lot is drawn when its ground has these corners: 1 is full size.</summary>
    static float Fits(BuildingSpec s, Vector2[] q) { var b = new Building { Spec = s }; b.SetGround(q); var (f, r) = b.Warp(); var o = new Outline(new Vector2(s.WidthCells, s.DepthCells) * W.Cell, f, r); float least = 1; for (int i = -1; i <= 1; i++) { o.Map(i * s.WidthCells * 1.8f, 0, true, out var jx, out var jz); float l = Math.Max(0.05f, jx.Length()); least = Math.Min(least, Math.Min(l, (jx.X * jz.Y - jx.Y * jz.X) / l)); } return least; }
    /// <summary>Whether a free plot should stay free: the player zoned it for something else or not at all, the lot in front of it may want it, or the smallest building of its zone still fits there.</summary>
    bool Hopeful(Building b, ZoneCell c)
    {
        if (c.Zone != b.Zone || c.Asked is { } ask && ask != b.Look) return true; var st = c.St; if (st.At(c.Col, 0) is not { } front) return false; if (front.B != null) return front.B != b && Garden(front.B.Look); int deep = c.Zone is Zone.ResLow or Zone.ResMed ? 2 : 3;
        for (int w = 1; w <= 3; w++) for (int x = c.Col - w + 1; x <= c.Col; x++) { bool ok = true; for (int i = x; i < x + w && ok; i++) for (int d = 0; d < deep && ok; d++) ok = st.At(i, d) is { B: null } y && y.Like(c); if (ok && ZoneGrid.LotQuad(st, x, x + w, deep, out var q) && !RoadThrough(q) && !BuildingsIn(Poly.Bounds(q)).Any(o => o != b && Poly.Penetration(o.Ground, q) > 0.4f)) return true; } return false;
    }

    /// <summary>Now and then an owner in a low or medium zone builds something odd, or leaves something odd standing. Never the same one twice near by, and never where the player asked for a type.</summary>
    Look? Odd(ZoneCell at, Dev dev, Zone zone)
    {
        if (OddOne <= 0 || zone is not (Zone.ResLow or Zone.ResMed or Zone.ComLow or Zone.ComMed) || _rng.Next(OddOne) != 0) return null; var l = Special.RareFor(zone, dev, LandValue[W.SimIndex(at.C.X, at.C.Y)]); if (l.Length == 0) return null; var k = l[_rng.Next(l.Length)];
        return BuildingsIn(new Rect2(at.C, Vector2.Zero).Grow(420)).Any(b => b.Look == k) ? null : k;
    }
    /// <summary>One in this many buildings is an odd one. 0: none (tests).</summary>
    public static int OddOne = Special.RareOne;
    bool GrowAt(ZoneCell at, Dev dev, Zone zone, int stage, float score, Look? made = null)
    {
        var st = at.St; bool core = NearCenter(at.C), only = at.Only != 0; made ??= at.Asked; var look = made ?? Lots.PickLook(zone, dev, stage, _rng, core); for (int k = 0; made == null && k < 3 && look is >= Look.GasStation and <= Look.MedicalPlaza && BuildingsIn(new Rect2(at.C, Vector2.Zero).Grow(230)).Any(o => o.Look == look); k++) look = Lots.PickLook(zone, dev, stage, _rng, core); /* not two of the same next to each other */ if (made == null && Odd(at, dev, zone) is { } odd) look = odd; stage = Lots.StageFor(look, zone, stage); var (w0, w1, d0, d1) = Lots.SizeWish(look, stage);
        bool Goes(Building b) => b.Civic == null && !b.Fixed && b.State != BuildState.Construction && (b.State == BuildState.Abandoned || (b.Age >= Settled && (only && b.Look != look || made != null ? BuildingFactory.Floors(b.Look, b.Spec.Stage) <= BuildingFactory.Floors(look, stage) - (only && b.Look != look ? 0 : 1) : b.Spec.Stage <= stage && (b.Spec.Stage < stage || b.Wealth < Lots.WealthOf(dev)))));
        bool Usable(ZoneCell c) => c != null && c.Zone == zone && c.Only == at.Only && (c.B == null || Goes(c.B));
        // Widen the run of usable front plots around the chosen one.
        int l = at.Col, r = at.Col; while (at.Col - l < w1 && Usable(st.At(l - 1, 0))) l--; while (r - at.Col < w1 && Usable(st.At(r + 1, 0))) r++;
        // Big lots only count plots that reach back far enough, so a corner never spoils the lot beside it. In a logistics park, corners and small blocks get business units: no warehouse would ever fit there.
        int Deep(int col, int rows, out int a, out int b) { a = b = col; if (!Reaches(col)) return 0; while (col - a < 12 && Reaches(a - 1)) a--; while (b - col < 12 && Reaches(b + 1)) b++; return b - a + 1; bool Reaches(int x) { for (int d = 0; d < rows; d++) if (!Usable(st.At(x, d))) return false; return true; } }
        if (zone == Zone.IndHigh && !only && Deep(at.Col, 5, out _, out _) < 5) { look = Look.FlexIndustrial; (w0, w1, d0, d1) = Lots.SizeWish(look, stage); l = r = at.Col; while (at.Col - l < w1 && Usable(st.At(l - 1, 0)) && Deep(l - 1, 5, out _, out _) < 5) l--; while (r - at.Col < w1 && Usable(st.At(r + 1, 0)) && Deep(r + 1, 5, out _, out _) < 5) r++; }
        else if (w0 >= 4 && Deep(at.Col, d0, out int da, out int db) >= w0) { l = Math.Max(l, da); r = Math.Min(r, db); }
        int run = r - l + 1; if (run < w0) { if (Absorb(st, l, r, zone)) return true; if (made != null) return false; if (zone == Zone.ResMed && run > 1) { look = Look.WalkUp; stage = Lots.StageFor(look, zone, stage); } else if (zone is Zone.ResMed or Zone.ResHigh && stage <= 4) look = Look.RowHouse; else if (zone is Zone.ComLow or Zone.ComMed && dev <= Dev.CS3) look = Look.ShopSmall; else if (zone == Zone.ResLow && st.At(l - 1, 0)?.B?.State != BuildState.Construction && st.At(r + 1, 0)?.B?.State != BuildState.Construction) look = Look.SmallHouse; else return false; (w0, w1, d0, d1) = Lots.SizeWish(look, stage); if (run < w0) return false; }
        int want = Math.Min(run, _rng.Next(w0, w1 + 1)); if (run - want > 0 && run - want < Math.Max(2, w0) && w1 > 1) want = run <= w1 + 1 ? run : Math.Max(w0, want - 1);
        if (want < w0) return false;
        if (look == Look.CottageLow && want > 3) want = 2;
        // Keep lots packed against the ends of the run so no single plots are left over.
        int a0 = Math.Max(l, at.Col - want + 1), a1 = Math.Min(at.Col, r - want + 1); int c0 = (a0 - l) % want == 0 ? a0 : (a1 == r - want + 1 ? a1 : Math.Clamp(l + (at.Col - l) / want * want, a0, a1));
        int depth = 0; Vector2[] quad = null;
        // Where the first choice does not fit, beside a sharp corner or between two lots that stand askew, the same building may still do so a little narrower, shallower or further along. If not, the smallest one of its kind does.
        if (!Plain() && (made != null && !only || !Fit(look) && (Least() is not { } small || !Fit(small)))) return false;
        bool Plain()
        {
            for (int d = 0; d < Math.Min(d1, Strip.Rows); d++) { bool ok = true; for (int c = c0; c < c0 + want; c++) if (!Usable(st.At(c, d))) { ok = false; break; } if (!ok) break; depth++; }
            // Shallow plots: only the shop-house, the small shop and the small house fit on them.
            if (depth < d0) { if (depth < 2 || want > 3 || made != null) return false; if (dev <= Dev.R3 && zone != Zone.ResLow) { look = Look.LiveWork; want = 1; c0 = at.Col; } else if (dev <= Dev.CS3 && dev > Dev.R3) look = Look.ShopSmall; else return false; }
            // One more row behind would never get a street of its own, so the lot takes it in.
            if (depth == Math.Min(d1, Strip.Rows) && depth < Strip.Rows) { bool one = true; for (int c = c0; c < c0 + want; c++) if (!Usable(st.At(c, depth)) || (depth + 1 < Strip.Rows && Usable(st.At(c, depth + 1)))) { one = false; break; } if (one) depth++; }
            // On a bend a wide lot would have to stand far back from the street, so it gets narrower. A logistics park puts business units there.
            while (!ZoneGrid.LotQuad(st, c0, c0 + want, depth, out quad))
            {
                if (!st.E.C.IsArc) return false; if (want > w0) { want--; if (at.Col >= c0 + want) c0++; continue; } if (zone != Zone.IndHigh || only || look == Look.FlexIndustrial) return false; look = Look.FlexIndustrial; (w0, w1, d0, d1) = Lots.SizeWish(look, stage); if (want > w1) { c0 = Math.Clamp(at.Col - w1 / 2, c0, c0 + want - w1); want = w1; }
            }
            return Clear(quad);
        }
        bool Clear(Vector2[] q) => !RoadThrough(q) && !Treads(q) && !BuildingsIn(Poly.Bounds(q)).Any(b => Poly.Penetration(b.Ground, q) > 0.4f && !Goes(b));
        Look? Least() => only ? null : dev > Dev.R3 ? dev <= Dev.CS3 && zone is Zone.ComLow or Zone.ComMed ? Look.ShopSmall : null : zone == Zone.ResLow ? Look.SmallHouse : zone == Zone.ResMed ? Look.LiveWork : null;
        bool Fit(Look kind)
        {
            var (a0, a1, b0, b1) = Lots.SizeWish(kind, stage); float most = 0; int cc = 0, ww = 0, dd = 0; Vector2[] qq = null;
            for (int w = Math.Min(a1, run); w >= a0; w--) for (int x = Math.Max(l, at.Col - w + 1); x <= Math.Min(at.Col, r - w + 1); x++)
            {
                int d = 0; for (; d < Math.Min(b1, Strip.Rows); d++) { bool ok = true; for (int c = x; c < x + w && ok; c++) ok = Usable(st.At(c, d)); if (!ok) break; }
                for (; d >= b0; d--) { if (!ZoneGrid.LotQuad(st, x, x + w, d, out var q) || !Clear(q)) continue; float v = Poly.Area(q) * (x - l == 1 ? 0.7f : 1) * (r - x - w == 0 ? 0.7f : 1); /* a single plot left over is no use to anybody */ if (v > most) (most, cc, ww, dd, qq) = (v, x, w, d, q); break; }
            }
            if (qq == null) return false; (look, c0, want, depth, quad) = (kind, cc, ww, dd, qq); return true;
        }

        var old = new HashSet<Building>(); foreach (var b in BuildingsIn(Poly.Bounds(quad))) if (Poly.Penetration(b.Ground, quad) > 0.4f) old.Add(b);
        int had = 0, live = 0; foreach (var b in old) { if (b.Civic != null || b.Fixed || b.State == BuildState.Construction) return false; if (b.State == BuildState.Active) { had += b.Capacity; if (b.IsHome) live += b.Count; } } if (live > 0 && Waits(live)) return false;
        float area = Poly.Area(quad); int people = Lots.CapacityOf(look, dev, stage, area);
        // Replace what stands here only for something clearly bigger, or for a wealthier crowd.
        bool richer = had > 0 && old.All(b => b.State == BuildState.Abandoned || b.Wealth < Lots.WealthOf(dev)) && people >= had * 0.45f;
        if (had > 0 && people < had * 1.7f && !richer) return false;
        bool tall = zone is Zone.ResTower or Zone.ComTower || zone == Zone.ComHigh && Centers.Count > 0; float heart = tall && Centers.Count > 0 ? Math.Clamp(1.4f - 1.4f * FromCenter(at.C), 0, 1) : 0; if (people > Math.Max(Demand[(int)dev], 0) * (tall ? 2.4f + 3 * heart : 1.35f) + (tall ? 130 + 700 * heart : 26)) return false; // a tower is a bet on next year, and the best address is worth the biggest bet: or towers halfway out take the demand first and the middle stays empty
        foreach (var b in old) Unregister(b);

        int seed = _rng.Next(1, 1 << 20); var e = st.E; float sm = e.C.Closest((quad[0] + quad[1]) * 0.5f, out _);
        var nb = new Building { Spec = new BuildingSpec(look, (byte)want, (byte)depth, (byte)stage, (byte)Lots.WealthOf(dev), seed), Zone = zone, Dev = dev, Capacity = people, Homes = Lots.HomesOf(look, stage, area, Lots.WealthOf(dev)), State = BuildState.Construction, Y = e.HeightAt(sm) + 0.08f, Desirability = score, Education = 30 + (Education - 30) * 0.7f, Commute = e.CommuteMin, Edge = e, EdgeS = sm, EdgeSide = st.Side };
        nb.SetGround(quad); foreach (var c in Zones.CellsIn(nb.Box)) if (c.B == null && Poly.Contains(quad, c.C)) { c.B = nb; nb.Cells.Add(c); }
        if (Garden(look) && Spread(nb) is { } more)
        {
            // It is built to the size of the ground it really gets.
            var (_, most, _, _) = BuildingFactory.SizeRange(look); int across = Math.Clamp((int)MathF.Round((more[0].DistanceTo(more[1]) + more[2].DistanceTo(more[3])) / 2 / W.Cell), want, Math.Max(want, most)); var bigger = nb.Spec with { WidthCells = (byte)across }; if (Fits(bigger, more) > 0.9f) nb.Spec = bigger;
            nb.SetGround(more); area = Poly.Area(more); people = Math.Max(people, Lots.CapacityOf(look, dev, stage, area)); nb.Capacity = people; nb.Homes = Math.Max(nb.Homes, Lots.HomesOf(look, stage, area, nb.Wealth)); nb.EdgeS = e.C.Closest(nb.FrontMid, out _);
        }
        nb.Stage0 = (byte)stage; nb.Name = dev <= Dev.R3 ? null : NameMaker(nb.Spec); if (nb.Name != null) for (int i = 0; i < 6 && SameNameNear(nb); i++) { nb.Spec = nb.Spec with { Seed = (int)(((uint)seed * 7919u + (uint)i * 104729u) % (1 << 20)) + 1 }; nb.Name = NameMaker(nb.Spec); }
        LevelLot(nb, null); Register(nb); ChargeBuilder(nb); if (live > 0) { _uprooted[nb.Id] = (live, Day); _away += live; }
        Demand[(int)dev] -= people; Supply[(int)dev] += people * 0.9f;
        return true;
    }
    int _noPower;

    // ------------------------------------------------------------ occupancy, decline, education

    /// <summary>Every building gets a little older. A very big city takes them in parts, one a frame.</summary>
    void Aging()
    {
        var all = _grown.ToArray(); const int Part = 30000; for (int from = Part; from < all.Length; from += Part) { int at = from; _jobs.Enqueue(() => Clocked("Aging", () => Age(all.AsSpan(at, Math.Min(Part, all.Length - at))))); } Age(all.AsSpan(0, Math.Min(Part, all.Length)));
    }
    void Age(ReadOnlySpan<Building> some)
    {
        foreach (var b in some)
        {
            if (b.State == BuildState.Construction || !Buildings.ContainsKey(b.Id)) continue;
            int i = W.SimIndex(b.Center.X, b.Center.Y);
            if (b.Edge != null && !Net.Edges.ContainsKey(b.Edge.Id)) Attach(b);
            float s = b.Edge == null ? 0 : Score(b.Dev, b.Center, b.Edge);
            if (!b.Powered) s -= 0.35f; if (!b.Watered && b.Spec.Stage > 1) s -= 0.18f;
            b.Desirability += (s - b.Desirability) * 0.3f; if (b.Edge != null) b.Commute = b.Edge.CommuteMin;
            var hood = HoodOf(b); float dem = hood == null ? DemandBar[(int)b.Dev] : 0.4f * DemandBar[(int)b.Dev] + 0.6f * hood.Bar[(int)b.Dev];
            if (b.Fixed && Free) { b.Occupancy = Math.Max(b.Occupancy, 0.92f); if (b.IsHome) b.Education += (Math.Min(LearnsTo(b, i), 180) - b.Education) * 0.0045f; continue; }
            float target = Math.Clamp(0.35f + b.Desirability * 0.85f + dem * 0.25f, 0, 1); if (!b.IsHome) target *= (0.55f + 0.45f * (hood?.Staffed[(int)b.Dev] ?? 1)) * Math.Min(1, 0.4f + 0.6f * Region);
            // Posts that nobody takes for months are given up, floor by floor, until about one in eight is open. The rooms stay and fill again when more people live near by.
            if (!b.IsHome && b.State == BuildState.Active && hood != null && Grown > 0 && hood.Staffed[(int)b.Dev] is var staff && staff < 0.88f) target = Math.Min(target, Math.Max(0.45f, Mathf.Lerp(target, b.Occupancy * (staff + 0.12f), Grown)));
            if (b.State == BuildState.Active)
            {
                b.Occupancy += (target - b.Occupancy) * (target > b.Occupancy ? 0.22f : 0.14f);
                b.Unhappy = b.Desirability < 0.26f || b.Occupancy < 0.34f ? b.Unhappy + 1 : Math.Max(0, b.Unhappy - 2);
                if (b.Unhappy > 14 && !b.Fixed) { b.State = BuildState.Abandoned; b.Occupancy = 0; BuildingChanged?.Invoke(b); }
                // In a big city with far more desks than people the emptiest businesses close for good. Where homes are allowed too the lot is free for them at once.
                if (!b.IsHome && !b.Fixed && Grown > 0 && b.Occupancy < 0.52f && dem < -0.3f && hood != null && hood.Staffed[(int)b.Dev] < 0.86f && _rng.NextDouble() < Grown / 700) { if (Demand[0] + Demand[1] + Demand[2] > b.Capacity && Lots.ByZone[(int)b.Zone].Any(Lots.IsHomeDev)) { Unregister(b); continue; } b.State = BuildState.Abandoned; b.Occupancy = 0; BuildingChanged?.Invoke(b); }
                if (b.IsHome)
                {
                    b.Education += (Math.Min(LearnsTo(b, i), 180) - b.Education) * 0.0045f;
                }
            }
            else if (b.Desirability > 0.44f && dem > 0.15f && _rng.Next(6) == 0) { b.State = BuildState.Active; b.Occupancy = 0.4f; b.Unhappy = 0; BuildingChanged?.Invoke(b); }
            else if (_rng.Next(260) == 0) Unregister(b);
        }
    }

    // ------------------------------------------------------------ power, water, garbage

    /// <summary>Free county pickup, and how much more a private hauler will take for a steep price.</summary>
    public const float CountyHaul = 6, HaulerMax = 42; public float Hauled; /* what one unit inside the simulation is in the real world */ public const float MW = 0.25f, Tonnes = 7f; readonly Dictionary<int, (float power, float water)> _ratio = new(); /// <summary>Whether no road leads from a building to any power plant, though the city has one.</summary>
    public bool CutOff(Building b) => !Guest && PowerMade > 0 && (b.Edge == null || _ratio.GetValueOrDefault(b.Edge.Comp).power <= 0);
    public bool HasPower(int comp) => _ratio.TryGetValue(comp, out var r) && r.power > 0.4f;
    public bool HasWater(int comp) => _ratio.TryGetValue(comp, out var r) && r.water > 0.4f;

    void Supplies() { Utilities(); Running(ref _powerLow, PowerUsed, PowerMade, "power", "The city needs more power than its plants make. The first homes go dark.", $"Power is nearly used up: {PowerUsed * MW:0.0} of {PowerMade * MW:0.0} megawatts. Build another plant before homes go dark.", 3, 90); if (Population > 300) Running(ref _waterLow, WaterUsed, WaterMade, "water", "The city needs more water than it pumps. The first taps run dry.", $"Water is nearly used up: {Units.Water(WaterUsed, WaterMade)} a day. Add a pump or a tower before taps run dry.", 2, 175); }
    /// <summary>Warns once when a supply gets close to its limit, while there is still time to build, and again only after there was plenty in between. Past the limit it says so as often as any other trouble.</summary>
    void Running(ref bool low, float used, float made, string key, string over, string near, int kind, double every) { if (made <= 0) return; if (used > made) Tell(key, over, kind, null, every); else if (used > made * 0.95f && !low) Say(near, 2); if (used > made * 0.95f) low = true; else if (used < made * 0.88f) low = false; }
    bool _powerLow, _waterLow;

    int _compRoads = -1, _compEdges;
    public void Utilities()
    {
        // Pipes and cables run under every road, so whatever the roads join shares one supply.
        MarkClosed(); if (_compRoads != RoadsVersion || _compEdges != Net.Edges.Count) { _compRoads = RoadsVersion; _compEdges = Net.Edges.Count; int comp = 0; var seen = new HashSet<int>(); var q = new Stack<RoadNode>();
        foreach (var n in Net.Nodes.Values)
        {
            if (!seen.Add(n.Id)) continue; comp++; q.Push(n);
            while (q.Count > 0) { var x = q.Pop(); foreach (var e in x.Edges) { e.Comp = comp; var o = e.Other(x); if (seen.Add(o.Id)) q.Push(o); } } } /* only when a road came or went */
        }
        var use = new Dictionary<int, (float pm, float pu, float wm, float wu)>();
        PowerMade = PowerUsed = WaterMade = WaterUsed = GarbageCap = GarbageMade = 0;
        foreach (var b in Buildings.Values)
        {
            if (b.Base || b.State != BuildState.Active || b.Edge == null) continue;
            var u = use.GetValueOrDefault(b.Edge.Comp);
            float pu = Lots.PowerUse(b), wu = Lots.WaterUse(b); u.pu += pu; u.wu += wu; PowerUsed += pu; WaterUsed += wu; GarbageMade += Lots.GarbageMade(b);
            if (b.Civic != null)
            {
                float f = Fund(b.Civic), pw = b.Civic.Power * (0.4f + 0.6f * f), wt = b.Civic.Water * (0.4f + 0.6f * f) * (1 - Air[W.SimIndex(b.Center.X, b.Center.Y)] * 0.6f) * (PipeMonths > 0 ? 0.55f : 1);
                u.pm += pw; PowerMade += pw; u.wm += wt; WaterMade += wt; GarbageCap += b.Civic.Garbage * (0.4f + 0.6f * f);
            }
            use[b.Edge.Comp] = u;
        }
        _ratio.Clear();
        foreach (var (c, u) in use) _ratio[c] = (u.pu < 0.01f ? (u.pm > 0 ? 9 : 0) : u.pm / u.pu, u.wu < 0.01f ? (u.wm > 0 ? 9 : 0) : u.wm / u.wu);
        foreach (var b in Buildings.Values)
        {
            var r = b.Edge != null ? _ratio.GetValueOrDefault(b.Edge.Comp) : default; float h = (b.Id * 7919 % 1000) / 1000f;
            bool p = r.power >= 1 || (r.power > 0 && h < r.power) || b.Civic?.Power > 0 || b.Civic != null && r.power > 0.35f, w = r.water >= 1 || (r.water > 0 && h < r.water);
            if (b.Fixed && Free || b.Base) p = w = true;
            if (p != b.Powered || w != b.Watered) { b.Powered = p; b.Watered = w; BuildingChanged?.Invoke(b); if (b.Civic != null) ServicesDirty = true; }
        }
        // The county picks up what a small town throws away. Past about 700 people the city needs its own landfill.
        Hauled = Math.Clamp(GarbageMade - GarbageCap - CountyHaul, 0, HaulerMax); GarbageCap += CountyHaul + Hauled; float load = GarbageMade < 1 ? 0 : Math.Clamp(1.1f * (1 - GarbageCap / GarbageMade), 0, 1); GarbageLoad += (load - GarbageLoad) * 0.15f;
    }

    // ------------------------------------------------------------ money

    readonly Dictionary<string, double> _said = new();
    void Tell(string key, string text, int kind, Vector3? at = null, double every = 150)
    {
        if (BigCity && kind < 3) every *= 2.5; if (_said.TryGetValue(key, out double d) && Day - d < every * 0.35) return; _said[key] = Day; Say(text, kind, at);
    }

    static readonly int[] Milestones = { 100, 500, 1000, 2500, 5000, 10000, 25000, 50000, 100000, 250000, 500000, 1000000 }; int _mile;

    void Advise()
    {
        int pop = Population;
        while (_mile < Milestones.Length && pop >= Milestones[_mile]) { Say($"{Name} has grown to {Milestones[_mile]:N0} people.{(Milestones[_mile] == QuietFrom ? " From now on we only report serious fires and crashes, not every single one." : "")}", 1); if (Day > 2) Print("City", $"{Name} passes {Milestones[_mile]:N0} people", "City Hall thanks everybody who came, and asks for patience with the traffic.", 1, 0.9f, 30); _mile++; }
        if (_lost > 1 + pop / 60000) { Tell("lost", $"Fires have destroyed {_lost} buildings lately{(_lostFar * 2 > _lost ? ", most of them where no fire station can get to" : "")}. The fire map shows where cover is thin.", 2, null, 120); _lost = _lostFar = 0; }
        if (_noPower > 5 && PowerMade <= 0.1f) Tell("nopower", "Developers are waiting for electricity. Place a power plant beside a connected road.", 2, null, 45);
        _noPower = 0; if (_dear > 40 && Hoods.Sum(h => h.Room[(int)Dev.IM]) > 20) Tell("dear", "Factories want cheaper land than what is zoned for them. Zone industry further from parks, schools and downtown.", 0, null, 300); _dear = 0;
        if (pop > 300 && WaterUsed > WaterMade && WaterMade <= 0) Tell("water", "Homes need running water before anything bigger will be built.", 2, null, 90); // the other shortages: Supplies
        bool dump = Buildings.Values.Any(b => b.Civic?.Garbage > 0 && b.State == BuildState.Active); if (dump && Hauled > 2) Tell("garbage", $"The city throws away more than its landfill can take. A private hauler gets the rest, {Units.Mass(Hauled * Tonnes)} a month, and charges dearly for it.", Hauled > HaulerMax * 0.8f ? 2 : 0, null, 300); else if (dump && GarbageLoad > 0.2f) Tell("garbage", "Garbage is piling up on the curbs. The landfills are full.", 2, null, 120); else if (Hauled > HaulerMax * 0.8f) Tell("garbage", "The private hauler can hardly take any more, and charges dearly for it. The city needs its own landfill.", 2, null, 120); else if (Hauled > 2 && Hauled < 12) Tell("hauler", "We have outgrown free county pickup. A private hauler takes the rest until we build a landfill, and it isn\u2019t cheap.", 0, null, 900); else if (GarbageLoad > 0.2f) Tell("garbage", "Garbage is piling up on the curbs. The city needs more room for it.", 2, null, 120);
        // What one neighborhood is missing shows as an icon over it (Needs.cs), not as a message about the whole city.
        if (pop > 500 && Unemployment > 0.14f) Tell("jobs", $"Unemployment has reached {Unemployment * 100:0}%. Zone more workplaces.", 2, null, 120);
        if (!Free && Net_ < 0 && Money > 0 && Money < -Net_ * 12) Tell("deficit", $"The city is losing {Usd(-Net_)} a month. At that rate the money lasts {Math.Max(1, Money / -Net_):0} more months.", 2, null, 90);
        for (int lv = 0; lv < 2; lv++) if (Seats[lv] > 0 && SchoolAge[lv] > Seats[lv] * 1.15f) Tell("seats" + lv, $"{SchoolAge[lv]:N0} children want {(lv == 0 ? "an elementary" : "a high")} school place. There are {Seats[lv]:N0}.", 2, null, 200);
        int gap = 0; for (int k = 1; k < 3; k++) if (Offered[k] > 60 && Vacant[k] > 0.18f) gap = k; if (gap > 0) Tell("skills", $"Employers can't fill {Vacant[gap] * 100:0}% of the jobs that need a {(gap == 2 ? "college degree" : "high school diploma")}.".Replace("''", "\u2019").Replace("'", "\u2019"), 2, null, 200);
        if (pop > 600 && Connections == 0) Tell("conn", "Extend a road to the edge of the map to trade with the neighbors.", 0, null, 300);
        if (Capped[(int)Dev.R2] && OpenJobs > Jobs * 0.08f && pop > 3000) Tell("cap", "Employers can\u2019t find enough people. Families would move here for more parks, landmarks or road links.", 0, null, 300); else if (Capped[(int)Dev.R2] && DemandBar[(int)Dev.R1] > 0) Tell("cap", "Middle-income families want more parks before they move here.", 0, null, 300);
    }
}
