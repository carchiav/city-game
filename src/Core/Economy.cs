using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// People and work as linked equations. Ages decide who studies and who works; schools with a limited number of seats
/// decide who gets educated; education decides which jobs people can fill; jobs, vacancies and wages decide who moves in,
/// what shops sell and what the city collects. Nothing here is a scripted number: each step feeds the next.
///
///   ages       a[k] moves up by 1/width a year, plus births, deaths and newcomers
///   labour     L = people x (working age + 0.45 college age) x participation
///   schools    enrolled = children x seats in reach, shared by distance; crowding lowers what they learn
///   skills     diploma = 1 / (1 + e^-((EQ-42)/14)),  degree = 0.75 / (1 + e^-((EQ-92)/20))
///   matching   degree holders take degree jobs first, the rest compete one step down; what is left over is unemployment,
///              jobs nobody can fill are vacancies
///   wages      dW = 7.5% x vacancies - 6% x (unemployment over 5%) - 2% x (W - 1), each month and skill
///   Work, wages, spending and demand are worked out for each neighborhood (Hoods.cs), streets by the traffic model:
///   places     commuters from o to d = workers(o) x jobs(d) e^(-time/210 s) / sum over all d, balanced so no place is over-filled
/// </summary>
public sealed partial class City
{
    // ------------------------------------------------------------ ages

    public static readonly string[] AgeName = { "Under 5", "Elementary age, 5 to 13", "High school age, 14 to 17", "College age, 18 to 22", "Working age, 23 to 64", "65 and over" };
    static readonly float[] AgeYears = { 5, 9, 4, 5, 42, 0 }, Newcomers = { .075f, .115f, .045f, .125f, .575f, .065f };
    /// <summary>Share of residents in each age group.</summary>
    public readonly float[] Ages = { .070f, .115f, .048f, .085f, .572f, .110f }; int _popBefore;
    /// <summary>The same people in groups of five years, up to 90 and over. Who is how old spreads out by itself: newcomers come at every age, and nobody dies on a fixed birthday, so a city built in one year never buries a whole generation in another.</summary>
    public readonly float[] Cohort = Spread5(.070f, .115f, .048f, .085f, .572f, .110f); public float Born, Died;
    static readonly float[] Arrive = { .062f, .058f, .050f, .055f, .125f, .150f, .125f, .095f, .070f, .052f, .042f, .034f, .028f, .022f, .015f, .009f, .005f, .003f };
    /// <summary>Chance of dying within a year, by five-year group: tiny for the young, doubling about every eight years later on.</summary>
    static float Mortality(int group, float health) => (group == 0 ? 0.0012f : 0.00035f + 0.00006f * MathF.Exp(0.088f * (group * 5 + 2.5f))) * (1.35f - 0.55f * health / 100f);
    static float[] Spread5(params float[] a) { var c = new float[18]; int[] from = { 0, 5, 14, 18, 23, 65 }, to = { 5, 14, 18, 23, 65, 90 }; for (int k = 0; k < 6; k++) for (int y = from[k]; y < to[k]; y++) c[y / 5] += a[k] / (to[k] - from[k]) * (k == 5 ? 2 * (90 - y) / 25f * 0.98f : 1); return c; }
    /// <summary>Share of working-age people who have or want a job. Falls when people give up looking.</summary>
    public float Participation = 0.80f;
    /// <summary>Share of all residents in the labour force.</summary>
    public float WorkShare => (Ages[4] + Ages[3] * 0.45f) * Participation;

    void AgeMonth()
    {
        int pop = Population; if (pop < 1) { _popBefore = 0; return; } const float m = 1 / 12f; var c = Cohort; float up = 0, died = 0, mothers = c[4] * 0.6f + c[5] + c[6] + c[7] * 0.7f + c[8] * 0.15f, born = mothers * 0.053f * (0.7f + 0.6f * Health / 100f) * m;
        for (int k = 0; k < 18; k++) { float on = k < 17 ? c[k] / 5 * m : 0, lost = c[k] * Mortality(k, Health) * m; c[k] += up - on - lost; up = on; died += lost; } c[0] += born; Born = born * pop; Died = died * pop;
        // Whoever moved in since last month brings their own age. Some leave as well and others take their place, a few in every hundred a year.
        float g = Math.Clamp((pop - _popBefore) / (float)pop, 0, 0.6f) + 0.05f * m, sum = 0, all = Arrive.Sum(); _popBefore = pop; for (int k = 0; k < 18; k++) { c[k] = c[k] * (1 - g) + Arrive[k] / all * g; sum += c[k]; } for (int k = 0; k < 18; k++) c[k] /= sum; ReadAges();
        float want = 0.80f * (0.94f + 0.06f * WageAvg) * (1 - 0.35f * Math.Max(0, Unemployment - 0.06f)); Participation += (want - Participation) * 0.15f;
    }

    void ReadAges() { var c = Cohort; var a = Ages; a[0] = c[0]; a[1] = c[1] + 0.8f * c[2]; a[2] = 0.2f * c[2] + 0.6f * c[3]; a[3] = 0.4f * c[3] + 0.6f * c[4]; a[4] = 0.4f * c[4]; for (int k = 5; k < 13; k++) a[4] += c[k]; a[5] = 0; for (int k = 13; k < 18; k++) a[5] += c[k]; }

    /// <summary>Families with children look for houses, singles and couples for flats.</summary>
    static float KidFactor(Look l) => l switch { Look.House or Look.Mansion or Look.CottageLow => 1.35f, Look.RowHouse or Look.Duplex or Look.Triplex or Look.SmallHouse => 1.2f, Look.Fourplex => 0.95f, Look.CottageCourt or Look.LiveWork => 0.6f, Look.GardenApartment => 0.8f, Look.ApartmentTower => 0.6f, _ => 0.8f };
    float _kidNorm = 1;
    /// <summary>Children or students of a school level (0 elementary, 1 high school, 2 college) living in a building.</summary>
    public float Pupils(Building b, int level) => b.IsHome ? level < 2 ? b.Count * Ages[1 + level] * KidFactor(b.Look) / _kidNorm : b.Count * Ages[3] * Diploma(b.Education) * (b.Wealth == 1 ? 0.45f : b.Wealth == 2 ? 0.70f : 0.95f) : 0;

    // ------------------------------------------------------------ schools

    public static readonly string[] SchoolName = { "Elementary school", "High school", "College" };
    /// <summary>Children of school age, places and pupils by level, for the whole city.</summary>
    public readonly float[] SchoolAge = new float[3], Seats = new float[3], Enrolled = new float[3];
    public float EnrollmentRate(int level) => SchoolAge[level] < 0.5f ? 0 : Math.Min(1, Enrolled[level] / SchoolAge[level]);
    static float SeatsOf(CivicDef d, int level) => (level == 0 ? d.School : level == 1 ? d.High : d.College) > 0 ? d.Students : 0;

    /// <summary>
    /// Shares pupils out over the schools they can reach. A school pulls with its seats and closeness, and loses pull while
    /// it is over-full; what still does not fit stays home. Crowding and thin funding cut how much is learned.
    /// </summary>
    void Enroll()
    {
        var homes = _grown.Where(b => b.IsHome && b.State == BuildState.Active && b.Count > 0).ToArray(); double fam = 0, ppl = 0; foreach (var b in homes) { fam += b.Count * KidFactor(b.Look); ppl += b.Count; } _kidNorm = ppl > 0 ? (float)(fam / ppl) : 1;
        if (Net.Edges.Count >= BigFrom && !_wholeDay && !_opening) for (int lv = 0; lv < 3; lv++) { var steps = EnrollIn(lv, homes).GetEnumerator(); for (int k = 0; k < 5; k++) _jobs.Enqueue(() => Clocked("Enroll", () => steps.MoveNext())); } else for (int lv = 0; lv < 3; lv++) foreach (int _ in EnrollIn(lv, homes)) { }
    }
    /// <summary>One kind of school, in five steps: who there is, and four rounds of finding a place. In a very big city each step has a frame of its own.</summary>
    IEnumerable<int> EnrollIn(int lv, Building[] homes)
    {
        {
            var sch = Civics.Where(b => b.Civic != null && !b.Base && b.State == BuildState.Active && SeatsOf(b.Civic, lv) > 0).ToArray(); int S = sch.Length; var seats = new float[S]; var bal = new float[S]; var app = new float[S]; Array.Fill(bal, 1); float total = 0;
            for (int s = 0; s < S; s++) { seats[s] = SeatsOf(sch[s].Civic, lv) * Math.Min(1.05f, 0.35f + 0.65f * Fund(sch[s].Civic)) * (sch[s].Powered ? 1 : 0.3f) * SchoolStaff; total += seats[s]; }
            Seats[lv] = total; SchoolAge[lv] = 0; var kids = new float[homes.Length]; int stage = lv; Fast.InParts(kids.Length, (_, from, to) => { for (int h = from; h < to; h++) kids[h] = Pupils(homes[h], stage); }); foreach (float k in kids) SchoolAge[lv] += k;
            if (S == 0) { Enrolled[lv] = 0; foreach (var b in homes) { b.Schooled[lv] = 0; b.Taught[lv] = 0; } yield break; }
            var close = InReach(sch, 1.25f); var at = sch.Select(x => x.Center).ToArray(); var wide = sch.Select(x => x.Civic.Radius).ToArray(); var apps = new float[Fast.Parts][]; var went = new float[Fast.Parts]; int level = lv;
            for (int it = 0; it < 4; it++)
            {
                yield return it; Array.Clear(app); bool last = it == 3; if (last) Enrolled[lv] = 0; if (last) Array.Clear(_seatUse = new float[S]);
                Fast.InParts(homes.Length, (part, from, to) => { var app = apps[part] = new float[S]; var w = new float[S]; int lv = level; float placed = 0; for (int h = from; h < to; h++)
                {
                    var b = homes[h]; float sum = 0, near = 1; var mine = close[ReachCell(b.Center)]; foreach (int s in mine) { float x = b.Center.DistanceTo(at[s]) / wide[s]; w[s] = x < 1.25f ? seats[s] * bal[s] * MathF.Exp(-2.2f * x * x) : 0; sum += w[s]; near = Math.Min(near, x); }
                    // Some stay away: distance, poverty and, for teenagers, a home without work.
                    float go = sum <= 0 ? 0 : Math.Clamp(1 - 0.03f - 0.30f * near * near - (b.Wealth == 1 ? lv == 0 ? 0.03f : 0.12f : 0) - (lv == 1 ? 0.25f * (b.Edge?.Jobless ?? 0) : 0), 0, 1); float got = 0, q = 0;
                    if (sum > 0) foreach (int s in mine) { if (w[s] <= 0) continue; float a = kids[h] * go * w[s] / sum; app[s] += a; if (last) { float fit = Math.Min(1, _fit[s]); got += a * fit; q += a * fit * _teach[s]; } }
                    if (last) { b.Schooled[lv] = kids[h] > 0.01f ? got / kids[h] : go; b.Taught[lv] = got > 0.01f ? q / got : 0; placed += got; }
                } went[part] = placed; }); for (int p = 0; p < Fast.Parts; p++) { for (int s = 0; s < S; s++) app[s] += apps[p][s]; Enrolled[lv] += went[p]; }
                _fit = new float[S]; _teach = new float[S]; for (int s = 0; s < S; s++) { float over = app[s] / Math.Max(1, seats[s]); _fit[s] = 1.2f / Math.Max(1.2f, over); _teach[s] = Math.Clamp(1.12f - 0.45f * Math.Max(0, Math.Min(over, 1.2f) - 0.85f) / 0.35f, 0.5f, 1) * (0.55f + 0.45f * Math.Min(1.1f, Fund(sch[s].Civic))); if (!last) bal[s] *= MathF.Pow(1 / Math.Max(0.4f, over), 0.7f); else { sch[s].Users = Math.Min(app[s], seats[s] * 1.2f); sch[s].Places = seats[s]; } }
            }
        }
    }
    /// <summary>For each square of 512 m the numbers of the buildings that reach into it, "far" times their radius: a home need not ask all the schools of a county.</summary>
    static int[][] InReach(Building[] all, float far)
    {
        int n = (int)(W.Size / 512) + 1; var l = new List<int>[n * n]; for (int i = 0; i < all.Length; i++) { var c = all[i].Center; float r = all[i].Civic.Radius * far + 1; int x0 = Cell(c.X - r), x1 = Cell(c.X + r), z0 = Cell(c.Y - r), z1 = Cell(c.Y + r); for (int z = z0; z <= z1; z++) for (int x = x0; x <= x1; x++) (l[z * n + x] ??= new()).Add(i); }
        var res = new int[n * n][]; for (int i = 0; i < res.Length; i++) res[i] = l[i]?.ToArray() ?? Array.Empty<int>(); return res; int Cell(float v) => Math.Clamp((int)(v / 512), 0, n - 1);
    }
    static int ReachCell(Vector2 p) { int n = (int)(W.Size / 512) + 1; return Math.Clamp((int)(p.Y / 512), 0, n - 1) * n + Math.Clamp((int)(p.X / 512), 0, n - 1); }
    float[] _fit = Array.Empty<float>(), _teach = Array.Empty<float>(), _seatUse = Array.Empty<float>();
    /// <summary>1 normally; drops while teachers are on strike.</summary>
    public float SchoolStaff = 1;

    /// <summary>What the children of a home learn, in education points, given the schools they really attend.</summary>
    float LearnsTo(Building b, int i) => 34 + Math.Clamp(((HoodOf(b)?.Education ?? Education) - Education) * 0.12f, -6, 8) + 52 * b.Schooled[0] * b.Taught[0] + 44 * b.Schooled[1] * b.Taught[1] + 40 * b.Schooled[2] * b.Taught[2] + 14 * CovCulture[i] + (b.Wealth - 1) * 10;

    // ------------------------------------------------------------ skills

    public enum Skill { None, Diploma, Degree }
    public static readonly string[] SkillName = { "No diploma", "High school diploma", "College degree" };
    /// <summary>Share of adults who finished high school, and who hold a degree, at a given education level.</summary>
    public static float Diploma(float eq) => 1 / (1 + MathF.Exp(-(eq - 42) / 14)); public static float Degree(float eq) => 0.75f / (1 + MathF.Exp(-(eq - 92) / 20));

    static readonly float[][] Needs =
    {
        null, null, null, new[] { .85f, .15f, 0 }, new[] { .60f, .35f, .05f }, new[] { .35f, .50f, .15f }, new[] { .10f, .50f, .40f }, new[] { .05f, .30f, .65f },
        new[] { .90f, .10f, 0 }, new[] { .75f, .25f, 0 }, new[] { .40f, .50f, .10f }, new[] { .08f, .37f, .55f }
    };
    static readonly float[] NeedsTeach = { .10f, .25f, .65f }, NeedsCare = { .15f, .40f, .45f }, NeedsGuard = { .10f, .70f, .20f }, NeedsOther = { .50f, .40f, .10f }, NeedsAway = { .45f, .40f, .15f };
    public static float[] NeedsOf(Building b) => b.Civic == null ? Needs[(int)b.Dev] : b.Civic.Group switch { "Education" => NeedsTeach, "Health" => NeedsCare, "Safety" => NeedsGuard, _ => NeedsOther };

    // ------------------------------------------------------------ the labour market

    /// <summary>By skill: people in the labour force, jobs offered in the city, jobs filled, and the rates that follow.</summary>
    public readonly float[] Workers = new float[3], Offered = new float[3], Filled = new float[3], SkillJobless = new float[3], Vacant = new float[3], Wage = { 1, 1, 1 };
    public float LabourForce, Employed, OpenJobs, InCommuters, OutCommuters, WageAvg = 1;
    /// <summary>How well each kind of business can fill its jobs, 0 to 1.</summary>
    public readonly float[] Staffed = Enumerable.Repeat(1f, (int)Dev.Count).ToArray();
    public float JoblessOf(int wealth) => wealth == 1 ? .8f * SkillJobless[0] + .2f * SkillJobless[1] : wealth == 2 ? .7f * SkillJobless[1] + .3f * SkillJobless[2] : SkillJobless[2];
    public float WageOf(int wealth) => wealth == 1 ? .8f * Wage[0] + .2f * Wage[1] : wealth == 2 ? .7f * Wage[1] + .3f * Wage[2] : Wage[2];

    /// <summary>People from beyond the map who would take a job here, by how well the city is connected.</summary>
    float OutsideWorkers() => Areas.Count > 0 ? AreaWorkers() : Connections * 130;

    // ------------------------------------------------------------ the region

    /// <summary>The economy beyond the map: 1 is normal, booms go to about 1.15 and slumps to 0.75.</summary>
    public float Region = 1; public float Shock; float _drift;
    void RegionMonth()
    {
        _drift = Math.Clamp(_drift * 0.96f + ((float)_rng.NextDouble() - 0.5f) * 0.018f, -0.05f, 0.05f); Shock *= 0.93f; if (MathF.Abs(Shock) < 0.004f) Shock = 0;
        float want = 1 + 0.07f * MathF.Sin((float)(Day / 365.0 * Math.Tau / 7.5)) + _drift + Shock; Region += (Math.Clamp(want, 0.68f, 1.2f) - Region) * 0.4f;
    }

    // ------------------------------------------------------------ crowding of other services

    /// <summary>How many people a police station, clinic and so on can look after before the service thins out.</summary>
    static float Serves(CivicDef d) => d.Look switch { Look.PoliceStation => 9000, Look.FireStation => 11000, Look.Clinic => 3500, Look.PolicePost => 5500, Look.PoliceHQ => 32000, Look.FireHouse => 7500, Look.HealthCenter => 11000, Look.BranchLibrary => 4500, Look.Hospital => 26000, Look.Library => 9000, Look.Museum => 60000, _ => 0 };
    /// <summary>1 police, 2 fire, 3 health, 4 libraries: what of the same kind shares its people. 0 stands alone.</summary>
    static int ServiceOf(CivicDef d) => Serves(d) <= 0 ? 0 : d.Police > 0.5f ? 1 : d.Fire > 0 ? 2 : d.Health > 0 ? 3 : d.Look == Look.Museum ? 5 : 4;

    readonly List<Building>[] _serving = Enumerable.Range(0, 6).Select(_ => new List<Building>()).ToArray(); /* the same buildings by what they do: looking for them among all others for every single one took two seconds in a city of a million */
    /// <summary>The few buildings that serve others or are special, in the order in which Buildings has them: in a county one in a hundred.</summary>
    Building[] _civics; Building[] Civics => _civics ??= Buildings.Values.Where(Serving).ToArray(); static bool Serving(Building b) => b.Civic != null || b.Look >= Look.UqStacked;
    /// <summary>Every building in a row, for steps that share their work out over the processor (Fast.InParts): what takes long for each is looked up side by side and then added up in this order, so that the sums stay the same to the last digit. Returns how many there are.</summary>
    int Everybody() { int n = Buildings.Count, had = _allCount; if (_all.Length < n) _all = new Building[n + n / 16 + 64]; Buildings.Values.CopyTo(_all, 0); if (had > n) Array.Clear(_all, n, had - n); return _allCount = n; } Building[] _all = Array.Empty<Building>(); int _allCount;
    void ListServing() { foreach (var l in _serving) l.Clear(); foreach (var o in Civics) if (!o.Base && o.Civic is { } d && o.State == BuildState.Active && ServiceOf(d) is > 0 and var kind) _serving[kind].Add(o); }
    /// <summary>How far what each of them can take reaches for who comes, for all of them side by side.</summary>
    Dictionary<int, float> Loads() { var all = _serving.SelectMany(l => l).ToArray(); var how = new float[all.Length]; System.Threading.Tasks.Parallel.For(0, all.Length, i => how[i] = Load(all[i], new())); var d = new Dictionary<int, float>(); for (int i = 0; i < all.Length; i++) d[all[i].Id] = how[i]; return d; }
    float Load(Building b, List<(Vector2 at, float reach, float can)> _beside)
    {
        float cap = Serves(b.Civic); if (cap <= 0) return 1; float ppl = 0, reach = b.Civic.Radius * 0.75f; int kind = ServiceOf(b.Civic); _beside.Clear(); /* who lives near several of a kind goes to each of them for a part, as large as what it can take */
        foreach (var o in _serving[kind]) if (o != b && o.Civic is { } d && o.Center.DistanceTo(b.Center) < reach + d.Radius * 0.75f) _beside.Add((o.Center, d.Radius * 0.75f, Serves(d)));
        foreach (var h in BuildingsIn(new Rect2(b.Center, Vector2.Zero).Grow(reach))) if (h.IsHome && !h.Base && h.State == BuildState.Active && h.Center.DistanceTo(b.Center) < reach) { float all = cap; foreach (var (at, r, can) in _beside) if (h.Center.DistanceTo(at) < r) all += can; ppl += h.Count * cap / all; }
        b.Users = ppl; b.Places = cap; return ppl <= cap ? 1 : MathF.Max(0.3f, MathF.Pow(cap / ppl, 0.8f));
    }
}
