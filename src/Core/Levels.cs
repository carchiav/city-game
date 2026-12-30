using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>What the player made a city center into. Saves store the number.</summary>
public enum CenterKind : byte { Downtown, Hub, Suburban, Custom }
/// <summary>The heart of a skyline: where it peaks, how far it reaches, and how tall it may get.</summary>
public readonly record struct Center(Vector2 P, float R, CenterKind Kind = CenterKind.Downtown, float Ring = City.Ring, CenterForm Form = null)
{
    public void Deconstruct(out Vector2 p, out float r) { p = P; r = R; }
    /// <summary>0 in the middle, 1 at the edge of the circle or on the outline drawn by hand, more outside.</summary>
    public float Away(Vector2 q) => Form == null ? P.DistanceTo(q) / R : Form.Away(q - P);
    public static implicit operator Center((Vector2 p, float r) t) => new(t.p, t.r);
    public static string Name(CenterKind k) => k switch { CenterKind.Hub => "Satellite hub", CenterKind.Suburban => "Suburban center", CenterKind.Custom => "Custom center", _ => "Main downtown" };
}

/// <summary>Fires that start, grow, spread and have to be put out by somebody who gets there in time.</summary>
public sealed partial class City
{
    public sealed class Blaze { public Building B, Station; public float Fire = 0.06f, Burnt, Eta = -1; public bool Crew, Told, Quiet; /* where it began, and how many buildings have caught fire from there */ public Blaze Root; public int Size = 1; /* the fire next door that its crew went on to */ public Blaze Next; }
    public readonly List<Blaze> Blazes = new(); /// <summary>A fire broke out, and engines (if any) are leaving their station.</summary>
    public event Action<Blaze> FireStarted; public event Action<Blaze, bool> FireOver;
    public Blaze BlazeAt(Building b) { foreach (var f in Blazes) if (f.B == b) return f; return null; }

    /// <summary>Once a date: old wiring, kitchens and workshops. Bigger towns have more of them; crews nearby also inspect and prevent.</summary>
    void Incidents()
    {
        if (Guided || _grown.Count < 25) return; double sum = Risks(out var risk); int n = 0; for (double left = Math.Min(sum * 7, 3); left > 0; left--) if (_rng.NextDouble() < left) n++;
        for (; n > 0; n--) { double u = _rng.NextDouble() * sum; for (int i = 0; i < _grown.Count; i++) if (_grown[i] is var b && b.State == BuildState.Active && !b.Fixed && (u -= risk[i]) <= 0) { Ignite(b); break; } }
    }
    float Risk(Building b) => (b.Dev == Dev.ID ? 0.000034f : b.Wealth == 1 ? 0.000021f : 0.000012f) * (1.15f - 0.05f * b.Level) * (1 - 0.45f * Math.Min(1, CovFire[W.SimIndex(b.Center.X, b.Center.Y)])) * TroubleScale;

    /// <summary>Seconds that sirens still lose to the queues standing on their way at this moment.</summary>
    float Held(Trip way) { float t = 0; for (int i = 0; i < way.Edges.Length; i++) if (Net.Edges.TryGetValue(way.Edges[i], out var e)) { int w = way.Dirs[i]; t += 1.5f + Math.Min(15, 0.15f * 3600 * e.Queue[w] / Math.Max(60, e.Out[w])); } return t; }

    /// <summary>From this size on City Hall no longer reports every fire and crash, only what is serious: a fire that spreads, a public building, or many losses.</summary>
    public const int QuietFrom = 50000; public bool BigCity => Population >= QuietFrom; int _lost, _lostFar;
    public void Ignite(Building b, Blaze from = null)
    {
        if (BlazeAt(b) != null || b.Burnt > 0.02f || !Buildings.ContainsKey(b.Id) || Wishes(Wish.Fire, "", b.Id)) return; var f = new Blaze { B = b, Quiet = _hush }; f.Root = from?.Root ?? f; if (from != null) f.Root.Size++; Blazes.Add(f);
        // The nearest crew that isn't out already. Each station can answer three calls at once.
        float best = 1e9f; foreach (var s in FireHouses())
        {
            if (s.Look is not (Look.FireStation or Look.FireHouse) || s.State != BuildState.Active || Blazes.Count(x => x.Station == s) >= 3) continue; float far = s.Center.DistanceTo(b.Center); if (far > 3600 || far > best * 14) continue; var way = Route(s, b, Mode.Car, Purpose.Work, false); if (way == null) continue;
            // Sirens and lights: cars pull over, red lights don't count for much, but a jammed street still slows them down.
            float t = 9 / Math.Max(0.4f, Fund(s.Civic)) + way.Meters / 17 + Held(way); if (t < best) { best = t; f.Station = s; f.Eta = t; }
        }
        var at = new Vector3(b.Center.X, b.Y, b.Center.Y); string where = b.IsHome ? $"a home on {b.Edge?.Name ?? "the edge of town"}" : b.Name ?? b.Civic?.Name ?? $"a building on {b.Edge?.Name}";
        if (BigCity && b.Civic == null) { if (f.Root.Size == 3 && !f.Root.Told) { f.Root.Told = true; Say($"A fire is spreading: three buildings are burning near {b.Edge?.Name ?? "the edge of town"}.", 3, at); } }
        else Say(f.Station != null ? $"Fire at {where}. Engines are on their way from {f.Station.Name ?? "the fire station"}." : $"Fire at {where}, and no fire station can get there.", f.Station != null ? 2 : 3, at); FireStarted?.Invoke(f);
    }

    /// <summary>
    /// A fire is over, one way or the other: its crew, there already or still on the way, takes the worst fire next to it that nobody has reached yet, without a new call. Those on the way arrive when
    /// they would have arrived here. A fire whose own crew gets there sooner keeps it; a slower crew that is relieved this way goes to the next fire beside these, if there is one.
    /// </summary>
    void PassOn(Blaze f)
    {
        var crew = f.Station; float eta = f.Crew ? 3 : f.Eta; var by = f.B.Box; bool first = true; while (crew != null && eta >= 0 && Buildings.ContainsKey(crew.Id))
        {
            eta = Math.Max(eta, 0.1f); var near = by.Grow(16); Blaze next = null;
            foreach (var o in Blazes) if (o != f && !o.Crew && Buildings.ContainsKey(o.B.Id) && near.Intersects(o.B.Box) && (o.Station == null || o.Eta < 0 || o.Eta > eta) && (next == null || o.Fire > next.Fire)) next = o;
            if (next == null) return; var (slower, late) = (next.Station, next.Eta); next.Station = crew; next.Eta = eta; if (first) f.Next = next; first = false; (crew, eta, by) = (slower, late, by.Merge(next.B.Box));
        }
    }

    /// <summary>Real seconds at normal speed. A fire takes under two minutes to fill a house and another one and a half to burn it down, so a crew from anywhere inside its reach comes in time unless the streets are jammed.</summary>
    internal void BurnFires(float dt)
    {
        if (Blazes.Count == 0) return; dt *= Speed == 1 ? 1 : Speed == 2 ? 1.8f : 3.3f; foreach (var f in Blazes.ToArray())
        {
            var b = f.B; _hush = f.Quiet; if (!Buildings.ContainsKey(b.Id)) { Blazes.Remove(f); PassOn(f); continue; } float size = Math.Clamp(Poly.Area(b.Ground) / 700f, 0.7f, 3);
            if (f.Eta >= 0 && !f.Crew && (f.Eta -= dt) <= 0) { f.Crew = true; if (!Buildings.ContainsKey(f.Station.Id)) { f.Crew = false; f.Eta = -1; } }
            f.Fire = Math.Clamp(f.Fire + dt * (f.Crew ? -1 / (30 * size) : 1 / 105f), 0, 1); f.Burnt += f.Fire * dt / (140 * size); b.Burnt = Math.Max(b.Burnt, f.Burnt * 0.9f); b.Occupancy = Math.Min(b.Occupancy, 1 - 0.8f * f.Fire);
            if (f.Fire <= 0) { Blazes.Remove(f); PassOn(f); if (!BigCity || b.Civic != null || f.Root.Told && !Blazes.Any(x => x.Root == f.Root)) Say($"The fire {On(b)} is out.", 1, new Vector3(b.Center.X, b.Y, b.Center.Y)); BuildingChanged?.Invoke(b); FireOver?.Invoke(f, true); continue; }
            if (f.Burnt >= 1)
            {
                Blazes.Remove(f); PassOn(f); bool tell = !BigCity || b.Civic != null || f.Root.Told; if (!tell) { _lost++; if (f.Station == null) _lostFar++; } if (tell) Say($"Fire destroyed {(b.IsHome ? $"a home on {b.Edge?.Name}" : b.Name ?? b.Civic?.Name ?? "a building")}.{(f.Station == null ? " There is no fire station in reach." : " The engines came too late.")}", 3, new Vector3(b.Center.X, b.Y, b.Center.Y)); if (tell) Print("Fire", $"Fire destroys {(b.IsHome ? $"a home on {b.Edge?.Name}" : b.Name ?? b.Civic?.Name ?? "a building")}", f.Station == null ? "There is no fire station in reach." : "The engines came too late.", 3, 1.5f, 25, new Vector3(b.Center.X, b.Y, b.Center.Y)); FireOver?.Invoke(f, false); Unregister(b); ServicesDirty |= b.Civic != null; continue;
            }
            // Flames jump to whatever stands close, much less once a crew is hosing down the walls.
            if (f.Fire > 0.65f && _rng.NextDouble() < dt * 0.007 * (f.Crew ? 0.15 : 1)) { var near = BuildingsIn(b.Box.Grow(9)).Where(o => o != b && o.State != BuildState.Construction && BlazeAt(o) == null && o.Burnt < 0.02f && !o.Base && o.Civic?.Group != "Parks" && Poly.Penetration(Grown(b.Ground, 7), o.Ground) > 0).ToList(); if (near.Count > 0) Ignite(near[_rng.Next(near.Count)], f); }
            BuildingChanged?.Invoke(b);
        }
        _hush = false; string On(Building b) => b.IsHome ? $"on {b.Edge?.Name}" : $"at {b.Name ?? b.Civic?.Name ?? "the building"}";
        static Vector2[] Grown(Vector2[] q, float by) { var c = (q[0] + q[1] + q[2] + q[3]) / 4; return q.Select(p => p + (p - c).Normalized() * by * 1.4f).ToArray(); }
    }

    // ------------------------------------------------------------ levels

    /// <summary>What a building still lacks for the next level, 0 to 1 and beyond. Homes want services and good land; businesses want staff and custom.</summary>
    public float Quality(Building b)
    {
        int i = W.SimIndex(b.Center.X, b.Center.Y); float env = b.Desirability; if (b.IsHome) { float care = (Math.Min(1, CovSchool[i]) + Math.Min(1, CovHealth[i]) + Math.Min(1, CovPolice[i]) + Math.Min(1, CovFire[i]) + Math.Min(1, CovPark[i])) / 5, work = 1 - (HoodOf(b)?.JoblessOf(b.Wealth) ?? Unemployment) * 2; return 0.50f * env + 0.32f * care + 0.12f * Math.Clamp(work, 0, 1) + 0.06f * Math.Min(1, b.Occupancy); }
        var h = HoodOf(b); return 0.42f * env + 0.26f * (h?.Staffed[(int)b.Dev] ?? 1) + 0.20f * Math.Min(1, b.Occupancy) + 0.12f * (b.Dev <= Dev.CS3 ? b.Edge?.Customers ?? 0 : CovFire[i] * 0.5f + CovPolice[i] * 0.5f);
    }
    static readonly float[] LevelNeeds = { 0.45f, 0.54f, 0.63f, 0.72f }; int _levelAt;

    /// <summary>
    /// Buildings improve from level 1 to 5 while their street treats them well, and slide back when it does not. Higher levels hold
    /// a few more people, use less water and power and are worth more. At the top, wealthier people or firms take over if they
    /// want to live or work here; at the bottom, those who can afford it leave.
    /// </summary>
    void LevelUp()
    {
        int n = _grown.Count; if (n == 0) return; int todo = Math.Min(n, Math.Max(40, n / 4)); for (int k = 0; k < todo; k++)
        {
            var b = _grown[_levelAt++ % n]; if (b.State != BuildState.Active || b.Fixed || !Buildings.ContainsKey(b.Id) || b.Edge == null || b.Harm >= HurtFrom) continue; if (b.Burnt > 0) { b.Burnt = Math.Max(0, b.Burnt - 0.12f); BuildingChanged?.Invoke(b); if (b.Burnt > 0) continue; } if (b.Stage0 == 0) b.Stage0 = b.Spec.Stage; float q = Quality(b);
            float up = b.Level < 5 ? q - LevelNeeds[b.Level - 1] : 0.012f, down = b.Level > 1 ? LevelNeeds[b.Level - 2] - 0.07f - q : 0; b.Growth += up > 0 ? Math.Min(up, 0.15f) * 0.95f : down > 0 ? -Math.Min(down, 0.15f) * 0.8f : -b.Growth * 0.15f;
            if (b.Growth >= 1) { b.Growth = 0; if (b.Level < 5) SetLevel(b, b.Level + 1); else Trade(b, 1); } else if (b.Growth <= -1) { b.Growth = 0; if (b.Level > 1) SetLevel(b, b.Level - 1); else Trade(b, -1); }
        }
        if (_levelAt > 1 << 28) _levelAt = 0;
    }
    public event Action<Building, int> Levelled;

    void SetLevel(Building b, int level)
    {
        int was = b.Level; b.Level = (byte)level; bool stands = Lots.Stands(b.Look, b.Zone, b.Stage0); int top = stands ? 5 : Lots.Stages(b.Zone).max, stage = Math.Clamp(b.Stage0 + (level - 1) / 2, 1, Math.Max(b.Stage0, Math.Min(top, 8))); if (!stands) stage = Lots.StageFor(b.Look, b.Zone, stage); float area = Poly.Area(b.Ground); b.Capacity = Math.Max(2, (int)MathF.Round(Lots.CapacityOf(b.Look, b.Dev, stage, area) * (1 + 0.03f * (level - 1)))); if (b.Homes > 0) b.Homes = Lots.HomesOf(b.Look, stage, area, b.Wealth);
        if (Asleep(b.Zone, b.Center)) stage = b.Spec.Stage; /* left outside the circles: it gets better or worse, never taller */ if (stage > b.Spec.Stage && TooTall(b, b.Look, stage)) stage = b.Spec.Stage; if (stage != b.Spec.Stage) Rebuild(b, b.Spec with { Stage = (byte)stage }); else BuildingChanged?.Invoke(b); Levelled?.Invoke(b, level - was);
    }

    /// <summary>The next class up or down moves in, if there is one that wants this spot.</summary>
    void Trade(Building b, int way)
    {
        Dev to = (b.Dev, way) switch { (Dev.R1, 1) => Dev.R2, (Dev.R2, 1) => Dev.R3, (Dev.CS1, 1) => Dev.CS2, (Dev.CS2, 1) => Dev.CS3, (Dev.CO2, 1) => Dev.CO3, (Dev.ID, 1) => Dev.IM, (Dev.IM, 1) => Dev.IHT, (Dev.R3, -1) => Dev.R2, (Dev.R2, -1) => Dev.R1, (Dev.CS3, -1) => Dev.CS2, (Dev.CS2, -1) => Dev.CS1, (Dev.CO3, -1) => Dev.CO2, (Dev.IHT, -1) => Dev.IM, (Dev.IM, -1) => Dev.ID, _ => Dev.Count }; if (to == Dev.Count || !Lots.ByZone[(int)b.Zone].Contains(to)) return;
        var h = HoodOf(b); float bar = 0.4f * DemandBar[(int)to] + 0.6f * (h?.Bar[(int)to] ?? 0); if (way > 0 && (Score(to, b.Center, b.Edge) < 0.50f || bar < 0.35f || Demand[(int)to] < b.Capacity || Capped[(int)to])) return;
        int wealth = Lots.WealthOf(to); var look = b.Look; if (Lots.LookFits(b.Zone, to, b.Look) == false && Asleep(b.Zone, b.Center)) return; /* a tower left outside the circles stays what it is */ if (Lots.LookFits(b.Zone, to, b.Look) == false && !b.Cells.Any(c => c.Asked == b.Look) /* what the player asked for stays that */) look = Lots.Successor(b.Zone, to, b.Stage0, b.Spec.WidthCells, b.Spec.DepthCells, _rng, NearCenter(b.Center)) ?? b.Look; if (TooTall(b, look, Lots.StageFor(look, b.Zone, b.Stage0))) return; b.Stage0 = (byte)(Asleep(b.Zone, b.Center) ? b.Spec.Stage : Lots.Stands(look, b.Zone, b.Stage0) ? b.Stage0 : Lots.StageFor(look, b.Zone, b.Stage0));
        b.Dev = to; b.Level = (byte)(way > 0 ? 2 : 1); float area = Poly.Area(b.Ground); b.Homes = Lots.HomesOf(look, b.Stage0, area, wealth); b.Capacity = Lots.CapacityOf(look, to, b.Stage0, area); Rebuild(b, b.Spec with { Look = look, Wealth = (byte)wealth, Stage = b.Stage0 }); if (!b.IsHome) b.Name = NameMaker(b.Spec); Levelled?.Invoke(b, way * 5);
    }
    /// <summary>The same lot with another building on it. People and plots stay.</summary>
    void Rebuild(Building b, BuildingSpec s) { float occ = b.Occupancy; Unregister(b); b.Spec = s; Attach(b); Register(b); b.Occupancy = occ; }

    // ------------------------------------------------------------ city centers

    /// <summary>
    /// Points the player chose as the hearts of the city, each with its reach. They shape every high-rise zone: mixed use, homes and offices. One makes a single peak that steps down all around;
    /// each has its own height by what kind it is, however many there are. At the edge of the circle mixed use is no taller than Apartments and towers are the smallest there are; beyond it there are none.
    /// </summary>
    public readonly List<Center> Centers = new(); /// <summary>Floors in the middle of a main downtown.</summary>
    public const float Peak = 48; public const float CenterMin = 150, CenterMax = 1600;
    /// <summary>How tall a center gets, measured against a main downtown.</summary>
    public static float Height(CenterKind k) => k switch { CenterKind.Hub => 0.5f, CenterKind.Suburban => 1 / 3f, _ => 1 };
    /// <summary>
    /// Floors a tall building should have at a spot: a straight line from the peak in the middle of a center down to the apartments that stand around the edge of its circle (Rim).
    /// Every block and every lot goes a little over or under that line, so the skyline is ragged and never a cone, but nothing is lower than those apartments. Null outside the circles.
    /// </summary>
    public float? FloorsAt(Vector2 p, float peak = 60, bool rough = true)
    {
        if (Centers.Count == 0) return null; float away = 99; int near = 0; for (int i = 0; i < Centers.Count; i++) { float d = Centers[i].Away(p); if (d < away) { away = d; near = i; } } if (away > 1) return null; if (Centers[near].Form is { } form) return Shaped(form, away, p, peak, rough); float edge = Rim(near), x = 1 - away, much = Height(Centers[near].Kind), top = Math.Max(Math.Min(Peak, peak) * much, edge); /* half or a third of what the main downtown can reach today, also while the city is still small */ if (much < 1) peak = Math.Min(Peak, peak) * much * 1.15f; p += W.Origin;
        float line = edge + (top - edge) * x; if (!rough) return line;
        float block = Math.Clamp(EnvNoise.Fbm(p.X / 95, p.Y / 95, 41, 2) * 1.7f, -1, 1), lot = Hash(MathF.Floor(p.X / 30), MathF.Floor(p.Y / 30)) * 2 - 1, wild = 0.5f + 0.5f * Math.Clamp(x * 2.5f, 0, 1); float f = line * MathF.Exp(wild * (0.24f * block + 0.27f * lot)); if (x > 0.12f && Hash(MathF.Floor(p.Y / 30) + 311, MathF.Floor(p.X / 30)) < 0.09f) f *= 1.28f; return Math.Clamp(f, edge, Math.Max(peak, edge));
        static float Hash(float a, float b) { uint h = (uint)(int)a * 374761393u + (uint)(int)b * 668265263u; h = (h ^ (h >> 13)) * 1274126177u; return ((h ^ (h >> 16)) & 0xffff) / 65535f; }
    }
    /// <summary>Floors for a number of meters: a roof with its machines, and storeys of 3.5 m.</summary>
    static float Storeys(float meters) => Math.Max(2, (meters - 5) / 3.5f);
    /// <summary>Whether a building that stands would grow over the limit of a custom center by becoming this. One that is over it already stays as it is.</summary>
    bool TooTall(Building b, Look look, int stage) => (HighRise(b.Zone) || b.Zone == Zone.ResHigh) && BuildingFactory.HeightFor(look, stage) is var h && h > BuildingFactory.HeightFor(b.Look, b.Spec.Stage) + 0.5f && h > Roof(b.Center);
    /// <summary>Floors in a custom center: as many as its curve leaves room for, or as many as the city can carry yet. The limit holds for every single building (Roof), so blocks and lots only go under it.</summary>
    static float Shaped(CenterForm form, float away, Vector2 p, float peak, bool rough)
    {
        float most = Storeys(form.Roof(away)); if (peak <= 0) return Math.Max(2, most * 0.4f); float line = Math.Min(most, Math.Max(peak, 2)); if (!rough) return line; p += W.Origin; float block = Math.Clamp(EnvNoise.Fbm(p.X / 95, p.Y / 95, 41, 2) * 1.7f, -1, 1); uint h = (uint)(int)MathF.Floor(p.X / 30) * 374761393u + (uint)(int)MathF.Floor(p.Y / 30) * 668265263u; h = (h ^ (h >> 13)) * 1274126177u; float lot = ((h ^ (h >> 16)) & 0xffff) / 65535f * 2 - 1; return Math.Clamp(line * MathF.Exp(0.16f * block + 0.20f * lot - 0.12f), 2, most);
    }
    /// <summary>The meters nobody may build above at a spot. No limit where no custom center rules.</summary>
    public float Roof(Vector2 p) { float away = 1.0001f, roof = float.MaxValue; foreach (var c in Centers) { float d = c.Away(p); if (d < away) { away = d; roof = c.Form?.Roof(d) ?? float.MaxValue; } } return roof; }
    /// <summary>The smallest building the Apartments zone makes, in floors.</summary>
    public static int LeastFlats => BuildingFactory.Floors(Look.WalkUp, Lots.Stages(Zone.ResHigh).min);
    float[] _rim = Array.Empty<float>(); int _rimAge;
    /// <summary>Floors of the apartments standing around the edge of a center's circle, on average; the smallest there are when there are none. No tower zone builds lower.</summary>
    public float Rim(int center) { if (_rim.Length != Centers.Count) Rims(); return _rim[center]; }
    void Rims()
    {
        var sum = new (float f, int n)[Centers.Count]; foreach (var b in Buildings.Values) if (b.Zone == Zone.ResHigh && b.State != BuildState.Abandoned && b.Look is Look.WalkUp or Look.ApartmentSlab or Look.ApartmentMid) for (int i = 0; i < sum.Length; i++) { float r = Centers[i].R, d = Centers[i].Away(b.Center) * r; if (d > r * 0.88f && d < r + Math.Max(120, r * 0.3f)) sum[i] = (sum[i].f + BuildingFactory.Floors(b.Look, b.Spec.Stage), sum[i].n + 1); }
        _rim = sum.Select(s => s.n == 0 ? LeastFlats : s.f / s.n).ToArray();
    }
    /// <summary>The tallest anybody builds for a size limit of 1 to 8.</summary>
    static float PeakOf(int stage) => stage switch { <= 3 => 8, 4 => 11, 5 => 17, 6 => 27, 7 => 40, _ => 60 };
    /// <summary>What can be built as a tall building in a zone: each type with the sizes that fill it well.</summary>
    static (Look look, int s0, int s1)[] TallKinds(Zone z, Dev d) => z == Zone.ResHigh ? new[] { (Look.WalkUp, 3, 5), (Look.ApartmentSlab, 1, 5), (Look.ApartmentMid, 4, 8) } : d <= Dev.R3 ? new[] { (Look.WalkUp, 3, 5), (Look.ApartmentSlab, 1, 5), (Look.ApartmentMid, 4, 8), (Look.ApartmentTower, 5, 8) }
        : d >= Dev.CO2 ? new[] { (Look.OfficeLow, 3, 8), (Look.OfficeBlock, 4, 7), (Look.OfficeMid, 5, 8), (Look.OfficeHigh, 5, 8), (Look.OfficeTower, 4, 8) } : z == Zone.ComTower ? new[] { (Look.Hotel, 1, 8), (Look.OfficeMid, 5, 8), (Look.OfficeHigh, 5, 8) } : new[] { (Look.MixedUse, 3, 8), (Look.MixedTall, 4, 8), (Look.MixedTall, 4, 8), (Look.Hotel, 3, 8) };
    /// <summary>Builds what comes closest to a number of floors, or somewhat less when the demand does not carry it yet.</summary>
    bool GrowTall(ZoneCell at, Dev dev, Zone zone, float floors, float least, float score)
    {

        if (_rng.Next(6) > 0) least = Math.Max(least, floors * 0.6f); var tried = new HashSet<(Look, int)>(); var kinds = TallKinds(zone, dev); if (at.Asked is { } ask) { kinds = kinds.Where(k => k.look == ask).ToArray(); if (kinds.Length == 0) { int s0 = Lots.LeastStage(zone, ask); for (int s = Math.Min(s0 + 1, 8); s >= s0; s--) if (GrowAt(at, dev, zone, s, score, ask)) return true; return false; } } float roof = Roof(at.C); if (roof < 1e6f) foreach (var (i, j) in new[] { (0, 3), (-3, 2), (3, 2) }) if (at.St?.At(at.Col + i, at.Row + j) is { } o) roof = Math.Min(roof, Roof(o.C)); /* the middle of the lot lies behind the front plot, or beside it */ if (roof < 1e6f) { var fit = kinds.SelectMany(k => Enumerable.Range(k.s0, k.s1 - k.s0 + 1).Select(s => (k.look, s0: s, s1: s))).Where(k => BuildingFactory.HeightFor(k.look, k.s0) <= roof).ToArray(); if (fit.Length > 0) kinds = fit; else { var low = kinds.MinBy(k => BuildingFactory.HeightFor(k.look, k.s0)); kinds = new[] { (low.look, low.s0, low.s0) }; } /* nothing this zone knows is that low: the lowest it has */ }
        bool small = Centers.Any(c => c.Kind != CenterKind.Downtown && c.Away(at.C) < 1) && !Centers.Any(c => c.Kind == CenterKind.Downtown && c.Away(at.C) < 1); float most = Math.Max(floors * (small ? 1.06f : 1.25f) + 1, kinds.Min(k => BuildingFactory.Floors(k.look, k.s0)) + 0.1f); // when nothing fits the plot, not something far too tall instead
        for (float f = floors; ; f = Math.Max(f * 0.84f, least))
        {
            (Look look, int stage) best = default; float off = 99; foreach (var (l, a, b) in kinds) for (int s = a; s <= b; s++) { if (BuildingFactory.Floors(l, s) > most) continue; float o = MathF.Abs(MathF.Log(BuildingFactory.Floors(l, s) / f)) + (BuildingFactory.Floors(l, s) < least - 0.6f ? 5 : 0) + 0.13f * _rng.NextSingle(); if (o < off && !tried.Contains((l, s))) { off = o; best = (l, s); } }
            if (off < 99 && tried.Add(best) && GrowAt(at, dev, zone, best.stage, score, best.look)) return true; if (f <= least + 0.01f) return false;
        }
    }
    /// <summary>How far the ring around a new center reaches, in radii; each center has its own, and at RingMin there is none. No high-rises there, but Apartments build taller towards the circle and middle density parks underground.</summary>
    public const float Ring = 1.6f, RingMin = 1, RingMax = 3;
    /// <summary>Distance from the nearest center in radii of its circle: below 1 inside, up to Ring in the ring around it. Large without centers.</summary>
    public float FromCenter(Vector2 p) { float best = 99; foreach (var c in Centers) best = Math.Min(best, c.Away(p)); return best; }
    public bool NearCenter(Vector2 p) { foreach (var c in Centers) if (c.Away(p) <= c.Ring) return true; return false; }
    /// <summary>Whether a spot lies in the inner half of the ring of a center.</summary>
    public bool InnerRing(Vector2 p) { foreach (var c in Centers) if (c.Away(p) is var d && d > 1 && d < 1 + (c.Ring - 1) / 2) return true; return false; }
    /// <summary>Whether a spot lies in the circle of a Main downtown. Where circles overlap, the center that rules the height there decides (FloorsAt), so hubs and suburban centers keep their own look.</summary>
    public bool MainDowntown(Vector2 p) { float best = 99; Center at = default; foreach (var c in Centers) { float d = c.Away(p); if (d < best) { best = d; at = c; } } return best <= 1 && (at.Kind == CenterKind.Downtown || at.Form?.Top >= CenterForm.Glass); }
    /// <summary>Zones for apartments and towers: their cars go into a garage below.</summary>
    public static bool Dense(Zone z) => z == Zone.ResHigh || HighRise(z);
    /// <summary>After a center changed: which buildings now have their cars underground.</summary>
    void Dig() { foreach (var b in Buildings.Values.ToList()) { bool on = NearCenter(b.Center), core = MainDowntown(b.Center), had = b.Cellar, stood = b.Core; if (had == on && stood == core) continue; var was = b.Shape; b.Cellar = on; b.Core = core; if (b.Shape == was) continue; b.Cellar = had; b.Core = stood; Rebuild(b, b.Spec); } }
    /// <summary>The zones that follow the city centers.</summary>
    public static bool HighRise(Zone z) => z is Zone.ComHigh or Zone.ResTower or Zone.ComTower;
    /// <summary>Whether high-rises may be zoned here: anywhere without a center, otherwise only inside a circle.</summary>
    public bool TownAllowed(Vector2 p) { if (Centers.Count == 0) return true; foreach (var c in Centers) if (c.Away(p) <= 1) return true; return false; }
    /// <summary>A high-rise plot that no circle covers any more. It keeps its zoning, but nothing new goes up on it, and it wakes when a circle covers it again. A tower that stands there stays as it is.</summary>
    public bool Asleep(Zone z, Vector2 p) => Centers.Count > 0 && HighRise(z) && !TownAllowed(p);
    /// <summary>Towers that stand outside every circle, and empty high-rise plots that wait there.</summary>
    public (int towers, int plots) Outside() { int t = 0, n = 0; if (Centers.Count == 0) return (0, 0); foreach (var b in Buildings.Values) if (HighRise(b.Zone) && !TownAllowed(b.Center)) t++; foreach (var ss in Zones.Strips.Values) foreach (var s in ss) foreach (var c in s.Cells) if (c is { B: null } && HighRise(c.Zone) && !TownAllowed(c.C)) n++; return (t, n); }
    /// <summary>After circles changed: the high-rise plots of the city look and grow by the new ones.</summary>
    void Wake() { int n = 0; var r = new Rect2(); foreach (var ss in Zones.Strips.Values) foreach (var s in ss) foreach (var c in s.Cells) if (c != null && HighRise(c.Zone)) r = n++ == 0 ? new Rect2(c.C, Vector2.Zero) : r.Expand(c.C); if (n > 0) Zones.Touch(r.Grow(12)); }
    /// <summary>Takes over circles the player has just drawn. Empty high-rise plots outside keep their zoning and wait; what is built stays. Returns how many plots wait now.</summary>
    public int SetCenters(List<Center> was)
    {
        var u = Begin("center", new Rect2(0, 0, 1, 1), false); u.Centers = was; Wake(); Dig(); return Outside().plots;
    }
    public int CenterNear(Vector2 p, float reach) { int best = -1; float bd = reach; for (int i = 0; i < Centers.Count; i++) { float d = Centers[i].P.DistanceTo(p); if (d < bd) { bd = d; best = i; } } return best; }
}