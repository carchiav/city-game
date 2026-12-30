using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Godot;

namespace CityGame;

/// <summary>
/// The services of RealCity. First every public place of the map near its real spot and with its real name (tool/Public.cs has sorted out what the map has twice),
/// then what the game needs beyond that: power, water and garbage where they really are dealt with or on empty land, and a station, clinic or school in every neighborhood that would still go without.
/// </summary>
public partial class RealCity
{
    readonly Dictionary<string, (int had, int made)> _care = new(); readonly Dictionary<string, List<string>> _noRoom = new();
    static float DistTo(City.Placement p, Vector2 at) => ((p.Quad[0] + p.Quad[2]) / 2).DistanceTo(at);

    /// <summary>What a lot takes away from the map: 0 on open land, 1 where houses or shops really stand.</summary>
    float Taken(Vector2[] q) { int n = 0; for (int i = 0; i <= 2; i++) for (int j = 0; j <= 2; j++) { var p = q[0].Lerp(q[1], i / 2f).Lerp(q[3].Lerp(q[2], i / 2f), j / 2f); int u = Use(p); if (u >= 0 && _zone[u] is > 0 and < (byte)Zone.Count) n++; } return n / 9f; }

    /// <summary>The free lot nearest to a spot, rather on the land the place really has than on that of its neighbors. Never where something stands, unless lose allows a few houses.</summary>
    Building PutNear(Look look, Vector2 at, string name, float reach, int lose = 0, float own = 60)
    {
        var def = CivicDef.Of(look); City.Placement best = null; float least = 1e9f; for (float r = 0; r <= reach && r < least + 24; r += r < 160 ? 16 : 32)
        {
            int n = r == 0 ? 1 : Math.Max(10, (int)(r * MathF.Tau / 48)); for (int k = 0; k < n; k++) { var p = at + Curve2.Unit(k * MathF.Tau / n + r) * r; if (!W.Inside(p.X, p.Y, 20)) continue; var pl = _c.PlanCivic(def, p); if (pl.Error != null || pl.Lost > lose) continue; float cost = DistTo(pl, at) + own * Taken(pl.Quad) + 25 * pl.Lost; if (cost < least) { least = cost; best = pl; } }
        }
        return best == null ? null : Build(best, name);
    }
    Building Build(City.Placement pl, string name) { if (_c.BuildingsIn(Poly.Bounds(pl.Quad)).Any(b => b.Fixed && Poly.Penetration(b.Ground, pl.Quad) > 0.4f)) return null; /* a landmark stays (up to 7.2 the university put its lot over the Campus theater) */ if (_c.PlaceCivic(pl) is not { } b) return null; if (b.Edge?.Closed == true) { _c.TearDown(b); return null; } /* not on the air base */ b.State = BuildState.Active; b.Progress = 1; b.Age = 400; if (!string.IsNullOrEmpty(name)) b.Name = name; return b; }

    /// <summary>Every public place of the map: the look that fits what is there, smaller ones where that has no room.</summary>
    void Services()
    {
        string[] order = { "townhall", "hospital", "school3", "school2", "school1", "college", "university", "fire_station", "police", "library", "museum", "stadium", "clinic", "park", "reserve", "playground", "dog_park" }; var high = _places.Where(p => p.Kind == "school3").Select(p => p.P).ToList();
        foreach (var p in _places.Where(p => order.Contains(p.Kind)).OrderBy(p => Array.IndexOf(order, p.Kind)).ThenByDescending(p => p.W * p.D))
        {
            float area = p.W * p.D, reach = Math.Clamp(MathF.Sqrt(area) * 0.75f, 72, 260); int u = Use(p.P); bool dense = u >= 0 && _zone[u] is (byte)Zone.ResHigh or (byte)Zone.ResTower or (byte)Zone.ComHigh or (byte)Zone.ComTower; bool Is(string w) => w.Split('|').Any(x => p.Name.Contains(x, StringComparison.OrdinalIgnoreCase)); Look[] looks; bool teens = false;
            switch (p.Kind)
            {
                case "townhall": looks = new[] { Look.CityHall }; reach = 160; break;
                case "hospital": looks = new[] { Look.Hospital, Look.HealthCenter }; reach = Math.Max(reach, 160); break;
                case "school3": looks = area >= 9000 ? new[] { Look.HighSchool, Look.CityHighSchool } : new[] { Look.CityHighSchool }; reach = Math.Max(reach, 110); break;
                case "school2": teens = !high.Any(h => h.DistanceTo(p.P) < 2300); /* the game knows no middle schools: they teach teenagers where no high school is near, and children elsewhere */ if (teens) high.Add(p.P); looks = teens ? new[] { Look.HighSchool, Look.CityHighSchool } : new[] { Look.ElementarySchool, Look.CitySchool }; break;
                case "school1": looks = area >= 5000 ? new[] { Look.ElementarySchool, Look.CitySchool } : new[] { Look.CitySchool }; break;
                case "college": case "university": looks = area > 30000 ? new[] { Look.College, Look.CityCollege } : new[] { Look.CityCollege }; reach = Math.Max(reach, 110); break;
                case "fire_station": looks = new[] { Look.FireStation, Look.FireHouse }; reach = 130; break;
                case "police": looks = area > 2000 && Is("headquarters") ? new[] { Look.PoliceHQ, Look.PoliceStation, Look.PolicePost } : new[] { Look.PoliceStation, Look.PolicePost }; reach = 130; break;
                case "library": looks = area > 1400 ? new[] { Look.Library, Look.BranchLibrary } : new[] { Look.BranchLibrary }; reach = 130; break;
                case "museum": looks = new[] { Look.Museum }; if (area < 2500) continue; break;
                case "stadium": looks = new[] { Look.Stadium }; reach = 260; break;
                case "clinic": looks = dense ? new[] { Look.HealthCenter, Look.Clinic } : new[] { Look.Clinic }; reach = 100; break;
                case "dog_park": looks = new[] { Look.DogPark }; break;
                case "playground": looks = new[] { Look.Playground }; break;
                case "reserve": looks = new[] { Look.NatureReserve }; reach = Math.Clamp(MathF.Sqrt(area) * 0.75f, 72, 900); break;
                default: { var l = new List<Look>(); if (Is("beach|bay|shore|harbor|harbour|embarcadero|cove|waterfront")) l.Add(Look.WaterfrontPark); if (Is("skate")) l.Add(Look.SkatePark); if (Is("garden")) l.Add(Look.CommunityGarden); if (Is("sport|athletic|field|little league|soccer|ball")) l.Add(Look.SportsField); if (area > 14000) l.Add(Look.LargePark); if (area > 9500) l.Add(Look.SportsField); if (area > 2500) l.Add(Look.SportsCourts); l.Add(Look.SmallPark); looks = l.ToArray(); break; }
            }
            if (p.Kind.StartsWith("school") && _c.Buildings.Values.Any(b => Special.Of(b.Look) != null && b.Civic?.High > 0 && Poly.Contains(b.Ground, p.P))) { var (h0, o0) = _care.GetValueOrDefault(p.Kind); _care[p.Kind] = (h0 + 1, o0 + 1); continue; } /* a landmark is this school */ if (p.Kind is "museum" or "clinic" && _c.Buildings.Values.Any(b => b.Civic is { } d && (d.Look == Look.Museum && p.Kind == "museum" && b.Center.DistanceTo(p.P) < 260 || d.Health > 0 && p.Kind == "clinic" && b.Center.DistanceTo(p.P) < 420))) continue;
            Building made = null; foreach (var look in looks) if ((made = PutNear(look, p.P, p.Name, reach)) != null) break; if (made == null && p.Kind.StartsWith("school")) made = PutNear(Look.CitySchool, p.P, p.Name, 220);
            var (had, ok) = _care.GetValueOrDefault(p.Kind); _care[p.Kind] = (had + 1, ok + (made != null ? 1 : 0)); if (made == null) { if (!_noRoom.TryGetValue(p.Kind, out var l)) _noRoom[p.Kind] = l = new(); l.Add($"{p.Name} {p.P.Round()} {area:0} m2"); continue; } More(p, made, area);
        }
        Say("services: " + string.Join(", ", _care.Select(m => $"{m.Key} {m.Value.made} of {m.Value.had}"))); foreach (var (k, l) in _noRoom) GD.Print($"   no room for {k}: " + string.Join("; ", l.Take(12)) + (l.Count > 12 ? $" and {l.Count - 12} more" : ""));
    }

    /// <summary>What else stands on large grounds: more houses of a university, the field of a school, playground and courts in a big park.</summary>
    void More(Place p, Building first, float area)
    {
        void On(Look look, string name, int k, int n) { var way = Curve2.Unit(p.Angle * MathF.PI / 180); var at = p.P + way * p.W * ((k + 0.5f) / n - 0.5f) * 0.8f; if (PutNear(look, at, name, Math.Clamp(MathF.Sqrt(area) * 0.4f, 40, 160), 0, 400) is { } b && Taken(b.Ground) > 0.4f) _c.TearDown(b); }
        string own = string.IsNullOrEmpty(p.Name) ? "" : p.Name; string Of(string what) => own == "" ? "" : own + ", " + what; if (p.Kind is "college" or "university") { int n = Math.Clamp((int)(area / 130000), 1, 8); for (int k = 0; k < n && n > 1; k++) On(k % 2 == 0 ? Look.College : Look.CityCollege, Of($"building {k + 2}"), k, n); }
        else if (p.Kind.StartsWith("school") && area > 30000) On(Look.SportsField, Of("field"), 1, 2); else if (p.Kind == "park" && first.Civic.Look is Look.LargePark or Look.SportsField && area > 30000) { On(Look.Playground, Of("playground"), 0, 2); On(Look.SportsCourts, Of("courts"), 1, 2); if (area > 90000) On(Look.SportsField, Of("field"), 1, 3); }
    }

    // ------------------------------------------------------------ power, water, garbage

    /// <summary>Plants, pumps and landfills, first where the real ones are, then on land the map leaves empty.</summary>
    void Works()
    {
        _c.Free = true; _c.StepDay(); Say($"needed: power {_c.PowerUsed:0}, water {_c.WaterUsed:0}, garbage {_c.GarbageMade:0} for {_c.Population:N0} people and {_c.Jobs:N0} jobs");
        var homes = new Dictionary<(int, int), float>(); foreach (var b in _c.Buildings.Values) if (b.IsHome) { var k = ((int)(b.Center.X / 128), (int)(b.Center.Y / 128)); homes[k] = homes.GetValueOrDefault(k) + b.Count; } float Around(Vector2 p, int far) { float n = 0; int x = (int)(p.X / 128), z = (int)(p.Y / 128); for (int a = -far; a <= far; a++) for (int b = -far; b <= far; b++) n += homes.GetValueOrDefault((x + a, z + b)); return n; }
        float power = _c.PowerMade, water = _c.WaterMade, waste = _c.GarbageCap - City.CountyHaul - _c.Hauled, needP = _c.PowerUsed * 1.18f + 40, needW = _c.WaterUsed * 1.18f + 20, needG = _c.GarbageMade * 1.12f; var made = new Dictionary<Look, int>(); bool Add(Look look, Vector2 at, string name, float reach, int lose) { if (PutNear(look, at, name, reach, lose, 30) is not { } b) return false; Count(b); return true; } void Count(Building b) { made[b.Civic.Look] = made.GetValueOrDefault(b.Civic.Look) + 1; power += b.Civic.Power; water += b.Civic.Water; waste += b.Civic.Garbage; }
        foreach (var p in _places.Where(p => p.Kind == "landfill")) for (int k = 0; k < Math.Clamp((int)(p.W * p.D / 40000), 2, 40) && waste < needG; k++) if (!Add(k % 3 == 2 ? Look.Landfill : Look.Incinerator, p.P + Curve2.Unit(p.Angle * MathF.PI / 180) * p.W * ((k * 0.37f % 1) - 0.5f), p.Name == "" ? "" : k == 0 ? p.Name : $"{p.Name} {k + 1}", 700, 2)) break;
        foreach (var p in _places.Where(p => p.Kind == "plant" && p.W * p.D > 6000)) for (int k = 0; k < Math.Clamp((int)(p.W * p.D / 24000), 1, 8) && power < needP; k++) if (!Add(p.Name.Contains("Storage") ? Look.SolarFarm : Look.GasPlant, p.P + Curve2.Unit(p.Angle * MathF.PI / 180) * p.W * ((k * 0.37f % 1) - 0.5f), k == 0 ? p.Name : "", 420, 4)) break;
        foreach (var p in _places.Where(p => p.Kind == "waterworks")) for (int k = 0; k < Math.Clamp((int)(p.W * p.D / 3000), 1, 10) && water < needW; k++) if (!Add(Look.WaterPump, p.P, k == 0 ? p.Name : "", 260, 1)) break; foreach (var p in _places.Where(p => p.Kind == "reservoir")) if (water < needW) Add(Look.WaterTower, p.P, p.Name, 120, 1);
        foreach (var p in _places.Where(p => p.Kind == "substation")) if (power < needP) Add(Around(p.P, 3) < 900 ? Look.GasPlant : Look.SolarFarm, p.P, p.Name.Replace(" Substation", " Power Station"), 150, 2);
        // Then along streets where the map has nothing at all, far from homes first.
        var free = new List<(Vector2 p, float h)>(); foreach (var e in _c.Net.Edges.Values) if (e.T.Zonable && !e.AnyBridge && e.Length > 60) for (float s = 40; s < e.Length - 20; s += 64) foreach (int side in new[] { -1, 1 }) { var p = e.C.At(s) + e.C.Right(s) * side * (e.T.Half + 58); int u = Use(p); if (u < 0 || _zone[u] != 0 || !W.Inside(p.X, p.Y, 90)) continue; int empty = 0; for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++) { int v = Use(p + new Vector2(a, b) * 44); if (v >= 0 && _zone[v] == 0) empty++; } if (empty >= 8) free.Add((p, Around(p, 3) + _r.NextSingle() * 40)); } free = free.OrderBy(f => f.h).ToList(); int looked = free.Count, solar = 0;
        bool Here(Look look, Vector2 at, int lose) { var pl = _c.PlanCivic(CivicDef.Of(look), at); if (pl.Error != null || pl.Lost > lose || lose == 0 && Taken(pl.Quad) > 0.15f || Build(pl, "") is not { } b) return false; Count(b); return true; }
        foreach (var (p, h) in free) if (waste < needG && h < 2500) { if (Here(Look.Incinerator, p, 0)) continue; } else break; foreach (var (p, h) in free) { if (power >= needP) break; if (h > 700 ? Here(Look.SolarFarm, p, 0) : solar++ % 2 == 0 ? Here(Look.SolarFarm, p, 0) : Here(Look.GasPlant, p, 0)) continue; } foreach (var (p, _) in free) { if (water >= needW) break; Here(Look.WaterPump, p, 0); }
        // What is still missing goes between workshops, as far from homes as they lie.
        var works = Plots().Where(c => c.Zone == Zone.IndMed && c.B?.Civic == null && c.Row == 0).Where((_, i) => i % 4 == 0).Select(c => (p: c.C, h: Around(c.C, 3) + _r.NextSingle())).OrderBy(c => c.h).Take(4000).ToList(); foreach (var (p, _) in works) { if (waste >= needG) break; Here(Look.Incinerator, p, 5); } foreach (var (p, _) in works) { if (power >= needP) break; Here(Look.GasPlant, p, 5); } foreach (var (p, _) in works) { if (water >= needW) break; Here(Look.WaterPump, p, 1); }
        Say($"works: {string.Join(", ", made.OrderByDescending(m => m.Value).Select(m => $"{m.Value} x {CivicDef.Of(m.Key).Name}"))}; power {power:0} for {needP / 1.18f:0}, water {water:0} for {needW / 1.18f:0}, garbage {waste:0} for {needG / 1.12f:0}; {looked} empty spots seen");
    }

    // ------------------------------------------------------------ nobody goes without

    static readonly Type[] NoTypes = Type.EmptyTypes; void Do(string name) => typeof(City).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public, null, NoTypes, null).Invoke(_c, null);
    /// <summary>Looks at every neighborhood like Needs.cs does and builds what it lacks, a few rounds, because every new place also takes load off the others. Only unnamed places are added; what has a real name stands already.</summary>
    void Care()
    {
        var added = new Dictionary<Look, int>(); var given = new HashSet<(int, NeedKind)>(); for (int round = 0; round < 9; round++)
        {
            Do("UpdateServices"); Do("Enroll"); Do("UpdateCrime"); Do("Measure"); int n = 0; var fresh = new List<(Look look, Vector2 p)>(); int fire = 0, police = 0, health = 0, young = 0, teens = 0, park = 0; var homes = _c.Buildings.Values.Where(b => b.Civic == null && b.State == BuildState.Active).GroupBy(b => _c.HoodOf(b)?.Id ?? -1).ToDictionary(g => g.Key, g => g.ToArray());
            foreach (var h in _c.Hoods.OrderByDescending(h => h.People).ToList())
            {
                if (!homes.TryGetValue(h.Id, out var all)) continue; var f = _c.FactsOf(h); if (f.Weight < 60) continue; float size = Math.Clamp((f.Weight - 60) / 240, 0, 1), live = Math.Clamp((h.People - 50) / 200, 0, 1); bool Lacks(float need, float margin) => need > City.ShowNeed - margin;
                if (Lacks(size * (1 - f.Fire / 0.22f), 0.10f)) { fire++; Give(h, all, f.Weight > 2500 && f.Dense > 60 ? Look.FireHouse : Look.FireStation, b => b.Count); } if (Lacks(size * (f.Crime - 0.20f) / 0.35f, 0.06f)) { police++; Give(h, all, f.Weight > 9000 && f.Dense > 90 ? Look.PoliceHQ : Look.PoliceStation, b => b.Count); }
                if (Lacks(live * (1 - f.Health / 0.25f) * 0.9f, 0.08f)) { health++; Give(h, all, h.People > 7000 ? Look.HealthCenter : Look.Clinic, b => b.IsHome ? b.Count : 0); } if (Lacks(live * (1 - f.Parks / 0.16f) * 0.7f, 0.06f)) { park++; Give(h, all, Look.Playground, b => b.IsHome ? b.Count : 0); }
                if (f.Kids0 >= 12 && Lacks((0.72f - f.Seated0 / f.Kids0) / 0.55f, 0.10f)) { young++; Give(h, all, Look.CitySchool, b => _c.Pupils(b, 0) * (1 - b.Schooled[0])); } if (f.Kids1 >= 12 && Lacks((0.55f - f.Seated1 / f.Kids1) / 0.55f, 0.10f)) { teens++; Give(h, all, Look.CityHighSchool, b => _c.Pupils(b, 1) * (1 - b.Schooled[1])); }
            }
            Say($"round {round + 1}: of {_c.Hoods.Count} neighborhoods lack fire {fire}, police {police}, health {health}, school {young}, high school {teens}, parks {park}; {n} places added"); if (n == 0) break;

            void Give(Hood h, Building[] all, Look look, Func<Building, float> who)
            {
                // The spot from which most of those who lack it can be reached; a few houses may go for it, best on a corner of shops or on nothing at all.
                var def = CivicDef.Of(look); float R = def.Radius; if (fresh.Any(x => x.look == look && x.p.DistanceTo(h.Center) < R * 0.8f)) return; /* that one may do for both: the next round tells */ var need = all.Select(b => (b.Center, w: who(b))).Where(x => x.w > 0).ToArray(); if (need.Length == 0) return; if (need.Length > 700) need = need.Where((_, i) => i % (need.Length / 500) == 0).ToArray(); var spots = all.Length > 120 ? all.Where((_, i) => i % (all.Length / 80) == 0) : all;
                foreach (var (p, _) in spots.Select(b => (b.Center, s: need.Sum(x => x.w * Math.Max(0, 1 - x.Center.DistanceSquaredTo(b.Center) / (R * R))) * (b.IsHome && b.Homes > 6 ? 0.8f : 1))).OrderByDescending(x => x.s).Take(14)) { if (Try(look, p, 3)) return; } foreach (var b in spots.Take(30)) if (Try(look, b.Center, 6)) return;
                bool Try(Look l, Vector2 p, int lose) { var pl = _c.PlanCivic(CivicDef.Of(l), p); if (pl.Error != null || pl.Lost > lose || Build(pl, "") is null) return false; fresh.Add((l, p)); added[l] = added.GetValueOrDefault(l) + 1; n++; return true; }
            }
        }
        Do("UpdateServices"); Do("Enroll"); Do("UpdateCrime"); for (int k = 0; k < 10; k++) Do("HoodNeeds"); // needs change slowly: the icons should know at once what stands now
        Say("added so that no neighborhood goes without: " + string.Join(", ", added.OrderByDescending(a => a.Value).Select(a => $"{a.Value} x {CivicDef.Of(a.Key).Name}")));
    }

    /// <summary>What the city lacks and what a month costs, in words.</summary>
    void Books()
    {
        Do("UpdateServices"); Do("Enroll"); Do("UpdateCrime"); Do("Measure"); var shown = new SortedDictionary<string, List<string>>(); foreach (var h in _c.Hoods) foreach (var k in _c.NeedsShown(h)) { if (!shown.TryGetValue(City.NeedName[(int)k], out var l)) shown[City.NeedName[(int)k]] = l = new(); l.Add($"{h.Name} {h.Center.Round()} {_c.NeedOf(h, k):0.00}"); } Say($"icons over {_c.Hoods.Count(h => _c.NeedsShown(h).Any())} of {_c.Hoods.Count} neighborhoods"); foreach (var (k, l) in shown) GD.Print($"   {k}: {l.Count}: " + string.Join("; ", l.Take(8)));
        Do("Month"); double inc = _c.Income.Values.Sum(), exp = _c.Expense.Values.Sum(); Say($"a month: {City.Usd(inc)} in, {City.Usd(exp)} out, {City.Usd(inc - exp)} left; a year {City.Usd((inc - exp) * 12)}"); GD.Print("   in: " + string.Join(", ", _c.Income.OrderByDescending(x => x.Value).Select(x => $"{x.Key} {City.Usd(x.Value)}"))); GD.Print("   out: " + string.Join(", ", _c.Expense.OrderByDescending(x => x.Value).Select(x => $"{x.Key} {City.Usd(x.Value)}")));
        GD.Print("   by kind: " + string.Join(", ", _c.Buildings.Values.Where(b => b.Civic != null).GroupBy(b => b.Civic.Name).OrderByDescending(g => g.Sum(b => _c.RunningCost(b))).Select(g => $"{g.Count()} {g.Key} {City.Usd(g.Sum(b => _c.RunningCost(b)))}"))); GD.Print($"   schools: children {_c.SchoolAge[0]:0} for {_c.Seats[0]:0} places, teenagers {_c.SchoolAge[1]:0} for {_c.Seats[1]:0}, students {_c.SchoolAge[2]:0} for {_c.Seats[2]:0}; garbage {_c.GarbageMade:0} for {_c.GarbageCap:0}");
        foreach (var g in _c.Buildings.Values.Where(b => b.IsHome).GroupBy(b => b.Zone)) GD.Print($"   {g.Key}: {g.Sum(b => b.Count):N0} people in {g.Count():N0} buildings");
    }
}
