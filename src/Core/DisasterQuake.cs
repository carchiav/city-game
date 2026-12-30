using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// Earthquakes. How hard the ground shakes follows from the magnitude and the distance to the part of the fault that broke (Campbell 1981, for places near a fault in California), more on soft ground
/// beside the water. Every building has its own luck, always the same for the same earthquake, and gives way at a strength that depends on what it is: the usual bell curves of damage estimates.
/// </summary>
public sealed partial class City
{
    public const float QuakeLeast = 5, QuakeMost = 6.9f;
    /// <summary>Magnitude from a number between 0 and 1: ten times fewer for every one more, from 5.0 to 6.9.</summary>
    public static float QuakeSize(double u) => (float)(5 - Math.Log10(1 - u * (1 - Math.Pow(10, -0.9 * (QuakeMost - QuakeLeast)))) / 0.9);
    /// <summary>Peak shaking as a share of gravity, so many meters from the broken part of the fault.</summary>
    public static float Shaking(float m, float meters) { double r = Math.Sqrt(meters * (double)meters / 1e6 + 9); return (float)(0.0159 * Math.Exp(0.868 * m) * Math.Pow(r + 0.0606 * Math.Exp(0.7 * m), -1.09)); }
    /// <summary>Metres of the fault that break.</summary>
    public static float RuptureLength(float m) => 1000 * MathF.Pow(10, 0.69f * m - 3.22f);
    public static float ShakeSeconds(float m) => 5 + 6 * Math.Max(0, m - 4.5f);
    public const float SoftFactor = 1.4f, LuckSpread = 0.64f;

    // Rose Canyon fault, from La Jolla through Old Town and downtown into the bay, in metres from the corner of the first map. Rough: from published maps, from memory.
    static readonly Vector2[] RoseCanyon = { new(-9500, -19700), new(-3964, -11517), new(-232, -5963), new(1630, 140), new(5372, 4582), new(6302, 9574), new(8200, 19000) };
    /// <summary>The fault on this map: the real one at San Diego, elsewhere a line across the land that the map number decides.</summary>
    public Vector2[] Fault()
    {
        if (MapKindId == (int)MapKind.SanDiegoReal) return RoseCanyon.Select(p => p - W.Origin).ToArray(); var mid = new Vector2(W.Home * (0.3f + 0.4f * (float)Luck(Seed, 501)), W.Home * (0.3f + 0.4f * (float)Luck(Seed, 502))) - W.Origin; float a = MathF.PI * (0.35f + 0.3f * (float)Luck(Seed, 503)); var way = Curve2.Unit(a); var side = new Vector2(-way.Y, way.X); return Enumerable.Range(-3, 7).Select(i => mid + way * i * 6000 + side * 700 * ((float)Luck(Seed, 510 + i) - 0.5f)).ToArray();
    }
    /// <summary>Where along the fault it begins when nobody chose the spot: somewhere under or close to the city's own land.</summary>
    Vector2 QuakeSpot(int seed) { var f = Fault(); var all = new List<Vector2>(); for (int i = 0; i + 1 < f.Length; i++) for (int k = 0; k < 20; k++) { var p = f[i].Lerp(f[i + 1], k / 20f); if (p.X > -3000 && p.Y > -3000 && p.X < W.Size + 3000 && p.Y < W.Size + 3000) all.Add(p); } return all.Count == 0 ? new Vector2(W.Size, W.Size) / 2 : all[(int)(Luck(seed, 9) * all.Count) % all.Count]; }

    /// <summary>The part of the fault that breaks, around the chosen spot. Away from the known fault a smaller one breaks right there, in the same direction.</summary>
    internal Vector2[] Rupture(Vector2 at, float m)
    {
        var f = Fault(); int best = 0; float near = 1e30f, tb = 0; for (int i = 0; i + 1 < f.Length; i++) { var d = f[i + 1] - f[i]; float t = Math.Clamp((at - f[i]).Dot(d) / d.LengthSquared(), 0, 1), q = (f[i] + d * t).DistanceTo(at); if (q < near) { near = q; best = i; tb = t; } }
        float half = RuptureLength(m) / 2; if (near > 1500) { var way = (f[best + 1] - f[best]).Normalized(); return new[] { at - way * half, at + way * half }; }
        var back = new List<Vector2>(); var on = f[best].Lerp(f[best + 1], tb); float left = half; var p = on; for (int i = best; i >= 0 && left > 0; i--) { float l = p.DistanceTo(f[i]); p = l <= left ? f[i] : p.Lerp(f[i], left / l); left -= l; back.Add(p); } back.Reverse(); back.Add(on); left = half; p = on; for (int i = best + 1; i < f.Length && left > 0; i++) { float l = p.DistanceTo(f[i]); p = l <= left ? f[i] : p.Lerp(f[i], left / l); left -= l; back.Add(p); } return back.ToArray();
    }
    static float ToLine(Vector2[] l, Vector2 p) { float best = 1e30f; for (int i = 0; i + 1 < l.Length; i++) { var d = l[i + 1] - l[i]; float n = d.LengthSquared(), t = n < 1e-6f ? 0 : Math.Clamp((p - l[i]).Dot(d) / n, 0, 1); best = Math.Min(best, (l[i] + d * t).DistanceSquaredTo(p)); } return MathF.Sqrt(best); }

    /// <summary>Low, soft ground beside water, which shakes harder: squares of 128 m less than 6 m high within 600 m of water.</summary>
    bool[] SoftGround()
    {
        int n = W.Tiles * 32; var wet = new bool[n * n]; var low = new bool[n * n]; Fast.InParts(n, (_, from, to) => { for (int z = from; z < to; z++) for (int x = 0; x < n; x++) { float sum = 0, least = 1e9f; for (int j = 0; j < 4; j++) for (int i = 0; i < 4; i++) { float h = Hf.At(x * 32 + i * 8 + 4, z * 32 + j * 8 + 4); sum += h; least = Math.Min(least, h); } wet[z * n + x] = least < -0.3f; low[z * n + x] = sum / 16 is > -1 and < 6; } });
        var soft = new bool[n * n]; for (int z = 0; z < n; z++) for (int x = 0; x < n; x++) { if (!low[z * n + x]) continue; for (int j = -4; j <= 4 && !soft[z * n + x]; j++) for (int i = -4; i <= 4; i++) if (i * i + j * j <= 22 && x + i >= 0 && z + j >= 0 && x + i < n && z + j < n && wet[(z + j) * n + x + i]) { soft[z * n + x] = true; break; } } return soft;
    }

    /// <summary>Shaking at which half of these buildings are damaged, not safe any more, and down.</summary>
    public static (float hurt, float unsafe_, float down) Strength(Building b)
    {
        int floors = b.Spec.Stage; bool low = b.Look is Look.CottageLow or Look.House or Look.Mansion or Look.RowHouse || b.IsHome && b.Spec.Stage <= 3; if (low) return (0.43f, 0.91f, 1.34f); return b.Spec.Stage >= 7 || b.Look is Look.OfficeTower or Look.ApartmentTower ? (0.35f, 0.80f, 1.40f) : (0.30f, 0.65f, 1.10f);
    }
    /// <summary>Damage from 0 to 1 at this shaking, for a building whose luck is a number around 0: every step of luck makes it a third weaker or stronger.</summary>
    public static float QuakeHarm(float g, (float hurt, float unsafe_, float down) s, double luck)
    {
        float a = g * (float)Math.Exp(LuckSpread * luck); if (a < s.hurt * 0.6f) return 0; return a < s.hurt ? Mathf.Lerp(0.05f, HurtFrom, (a / s.hurt - 0.6f) / 0.4f) : a < s.unsafe_ ? Mathf.Lerp(HurtFrom, UnsafeFrom, (a - s.hurt) / (s.unsafe_ - s.hurt)) : a < s.down ? Mathf.Lerp(UnsafeFrom, 0.99f, (a - s.unsafe_) / (s.down - s.unsafe_)) : 1;
    }

    /// <summary>What one shake does to everything that stands. Reads the city and changes nothing, so it may run beside the game while the calendar waits.</summary>
    Blow ScoreQuake(float m, Vector2 at, int seed, Building[] all, RoadEdge[] roads, double hour, bool after, bool byHand)
    {
        var line = Rupture(at, m); var soft = SoftGround(); int sn = W.Tiles * 32; float G(Vector2 p) => Shaking(m, ToLine(line, p)) * (soft[Math.Clamp((int)(p.Y / 128), 0, sn - 1) * sn + Math.Clamp((int)(p.X / 128), 0, sn - 1)] ? SoftFactor : 1);
        var harm = new float[all.Length]; var hard = new float[all.Length]; var spark = new float[all.Length]; double[] risk = new double[Fast.Parts]; Fast.InParts(all.Length, (part, from, to) =>
        {
            for (int i = from; i < to; i++)
            {
                var b = all[i]; if (b.Base) continue; float g = G(b.Center); double luck = Bell(seed, b.Id); var s = Strength(b); harm[i] = QuakeHarm(g, s, luck); hard[i] = g * (float)Math.Exp(LuckSpread * luck) / s.down; if (harm[i] < 0.15f) harm[i] = 0;
                if (g > 0.15f && b.State == BuildState.Active && !b.Fixed) { double p = g / 0.3 / 2000; risk[part] += p; spark[i] = (float)(p / Math.Max(1e-9, Luck(seed + 5, b.Id))); }
            }
        });
        // Never so many that a city cannot come back: of the buildings that would be down only the worst hit are, the others can be repaired.
        int most = Math.Max(3, (int)(all.Length * (byHand ? 0.08 : 0.02) * (after ? 0.1 : 1))); var down = new List<int>(); for (int i = 0; i < all.Length; i++) if (harm[i] >= 1 && MostHarm(all[i]) >= 1) down.Add(i); if (down.Count > most) { down.Sort((a, b) => hard[a] != hard[b] ? hard[b].CompareTo(hard[a]) : all[a].Id.CompareTo(all[b].Id)); foreach (int i in down.Skip(most)) harm[i] = 0.95f; }
        // The nearest first: the shaking runs outwards from where it began.
        var far = new List<(float d, int i)>(); for (int i = 0; i < all.Length; i++) if (harm[i] > 0) far.Add((all[i].Center.DistanceSquaredTo(at), i)); var order = far.ToArray(); Array.Sort(order, (a, b) => a.d != b.d ? a.d.CompareTo(b.d) : all[a.i].Id.CompareTo(all[b.i].Id));
        // Fires from broken gas lines and wires, where the least luck meets the hardest shaking.
        int fires = (int)Math.Min(after ? 1 : 12, risk.Sum() + Luck(seed + 6, 1)); var sparks = Enumerable.Range(0, all.Length).Where(i => spark[i] > 0 && harm[i] < 1).OrderByDescending(i => spark[i]).ThenBy(i => all[i].Id).Take(fires).Select(i => all[i].Id).ToArray();
        // Roads: bridges crack or break, streets on soft ground tear open. The big ones are open again first.
        var shut = new List<(RoadEdge e, bool broken, float g)>(); foreach (var e in roads) { if (e.Closed || e.T.IsSubway || e.T.IsPath) continue; var p = e.C.At(e.Length / 2); float g = G(p); if (g < 0.1f) continue; double luck = Bell(seed + 7, e.Id); if (e.AnyBridge) { float a = g * (float)Math.Exp(0.6 * luck); if (a > 0.6f) shut.Add((e, a > 0.9f, g)); } else if (g > 0.35f && soft[Math.Clamp((int)(p.Y / 128), 0, sn - 1) * sn + Math.Clamp((int)(p.X / 128), 0, sn - 1)] && Luck(seed + 8, e.Id) < 0.25 * g / 0.35) shut.Add((e, false, g)); }
        if (after) shut.RemoveAll(x => x.e.ShutFor <= 0 && x.g < 0.3f); shut.Sort((a, b) => a.e.T.Rank != b.e.T.Rank ? b.e.T.Rank.CompareTo(a.e.T.Rank) : a.e.Id.CompareTo(b.e.Id)); int cut = shut.Count(x => x.broken), limit = Math.Max(2, roads.Count(e => e.AnyBridge) / 8); var list = new List<(RoadEdge, float, bool)>(); int bad = 0; for (int i = 0; i < shut.Count; i++) { var (e, broken, _) = shut[i]; broken &= bad < limit; if (broken) bad++; float days = 3 + 27f * i / Math.Max(20, shut.Count); list.Add((e, MathF.Round(broken ? days * 1.5f + 10 : days), broken)); }
        // The power goes out where poles and transformers shook hard, longer the harder.
        var dark = new List<(int, float)>(); if (!after) { int dn = W.Tiles * 16; var there = new HashSet<int>(); foreach (var b in all) there.Add(DarkIndex(b.Center)); foreach (int sq in there.OrderBy(x => x)) { float g = G(new Vector2((sq % dn + 0.5f) * DarkSide, (sq / dn + 0.5f) * DarkSide)) * (0.75f + 0.5f * (float)Luck(seed + 9, sq)); if (g > 0.2f) dark.Add((sq, (float)(hour + 24 * Math.Min(2, g / 0.3f)))); } }
        return new Blow { Hits = order.Select(x => (all[x.i], harm[x.i])).ToArray(), Roads = list.ToArray(), Sparks = sparks, Dark = dark.ToArray(), Crews = all.Where(s => s.Look is Look.FireStation or Look.FireHouse).ToArray() };
    }
}
