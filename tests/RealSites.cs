using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Buildings of campuses, malls, hospitals, terminals and business parks, one by one where the real ones stand: lots of zones only fill the ground along streets. The list comes from tool/Sites.cs ("site:kind:floors").</summary>
public partial class RealCity
{
    /// <summary>What can stand for a kind of real building, the best first, with the stage it is built at.</summary>
    static (Look look, int stage)[] SiteLooks(string kind, int floors, int seed)
    {
        (Look, int)[] tall = floors >= 21 ? new[] { (Look.OfficeHigh, 6), (Look.OfficeMid, 8) } : floors >= 14 ? new[] { (Look.OfficeMid, 6), (Look.OfficeBlock, 8) } : floors >= 9 ? new[] { (Look.OfficeBlock, 5), (Look.OfficeMid, 3) } : new[] { (Look.OfficeLow, floors >= 7 ? 7 : floors >= 5 ? 5 : floors >= 4 ? 3 : 1) }, low = { (Look.OfficePark, 4), (Look.TechCampus, 5), (Look.OfficeSmall, 2) };
        bool swap = seed % 3 == 0; return kind switch
        {
            "Campus" => floors >= 5 ? tall.Concat(low).ToArray() : swap || floors is 3 or 4 ? new[] { (Look.OfficeLow, 2), (Look.TechCampus, 5), (Look.OfficePark, 4), (Look.OfficeSmall, 2) } : new[] { (Look.TechCampus, 5), (Look.OfficePark, 6), (Look.OfficeLow, 1), (Look.OfficeSmall, 2) },
            "Med" => floors >= 4 ? tall.Append((Look.MedicalPlaza, 6)).Concat(low).ToArray() : new[] { (Look.MedicalPlaza, 5), (Look.OfficePark, 4), (Look.OfficeSmall, 2), (Look.TechCampus, 5) },
            "Office" or "Civic" => floors >= 4 ? tall.Concat(low).ToArray() : swap ? new[] { (Look.OfficePark, 4), (Look.TechCampus, 5), (Look.OfficeSmall, 2), (Look.OfficeLow, 1) } : new[] { (Look.TechCampus, 5), (Look.OfficePark, 6), (Look.OfficeSmall, 2), (Look.OfficeLow, 1) },
            "Church" => new[] { (Look.OfficeSmall, 2), (Look.MedicalPlaza, 4), (Look.OfficePark, 4) }, "Hall" => new[] { (Look.DepartmentStore, 5), (Look.TechCampus, 8), (Look.OfficePark, 7) }, "Hotel" => floors >= 5 || floors == 0 ? new[] { (Look.Hotel, Math.Clamp(1 + (floors - 6) * 7 / 19, 1, 8)), (Look.Motel, 4), (Look.WalkUp, 2) } : new[] { (Look.Motel, 4), (Look.Hotel, 1), (Look.OfficeLow, 1) },
            "Shop" => new[] { (Look.DepartmentStore, 4), (Look.BigBox, 4), (Look.StripMall, 4), (Look.FoodHall, 4), (Look.Flagship, 4), (Look.BoutiqueRow, 4), (Look.ShopSmall, 2) }.OrderBy(q => swap && q.Item1 == Look.BigBox ? 0 : 1).ToArray(),
            "Ind" => (seed % 4) switch { 0 => new[] { (Look.Distribution, 4), (Look.Warehouse, 5), (Look.LightFactory, 4), (Look.FlexIndustrial, 4) }, 1 => new[] { (Look.OfficeWarehouse, 4), (Look.LightFactory, 4), (Look.FlexIndustrial, 4), (Look.Warehouse, 5) }, _ => new[] { (Look.LightFactory, 4), (Look.Warehouse, 5), (Look.OfficeWarehouse, 4), (Look.FlexIndustrial, 4) } },
            "Home" => floors >= 13 ? new[] { (Look.ApartmentMid, 5), (Look.ApartmentSlab, 7) } : floors >= 6 ? new[] { (Look.ApartmentSlab, Math.Clamp(1 + (floors - 6) * 7 / 8, 1, 8)), (Look.WalkUp, 5) } : swap ? new[] { (Look.CourtyardApartment, 3), (Look.WalkUp, 3), (Look.ApartmentSlab, 1) } : new[] { (Look.WalkUp, 3), (Look.CourtyardApartment, 3), (Look.ApartmentSlab, 1) },
            "Park" => new[] { (Look.ParkingGarage, 4) }, "Stadium" => new[] { (Look.Stadium, 4), (Look.DepartmentStore, 6), (Look.Cinema, 4) }, _ => low
        };
    }

    void Sites()
    {
        var todo = _places.Where(p => p.Kind.StartsWith("site:")).ToList(); _places.RemoveAll(p => p.Kind.StartsWith("site:")); if (todo.Count == 0 || ShotRig.Arg("sites", "1") == "0") return; bool free = _c.Free; _c.Free = true; int made = 0, jobs = 0, homes = 0, far = 0; var kinds = new Dictionary<string, (int all, int made)>(); var why = new Dictionary<string, int>(); float want = 0, got = 0;
        foreach (var m in todo)
        {
            var part = m.Kind.Split(':'); string kind = part[1]; int floors = int.Parse(part[2]), seed = Math.Abs((int)(m.P.X * 7 + m.P.Y * 13)); want += m.W * m.D; float a = m.Angle * MathF.PI / 180; string no = null; var b = Site(kind, floors, seed, m, a, ref no); var k = kinds.GetValueOrDefault(kind); kinds[kind] = (k.all + 1, k.made + (b == null ? 0 : 1));
            if (b == null) { why[no ?? "no way in"] = why.GetValueOrDefault(no ?? "no way in") + 1; if (ShotRig.Arg("sitewhy") == "1") GD.Print($"   no {kind} at {m.P.Round()} {m.W:0} x {m.D:0} {m.Name}: {no}"); continue; }
            if (m.Name != "" && b.Civic == null) b.Name = m.Name; b.Age = 400; made++; got += b.Width * b.Ground[0].DistanceTo(b.Ground[3]); if (b.IsHome) homes += b.Capacity; else jobs += b.Capacity; if (b.Edge.C.At(b.EdgeS).DistanceTo(b.FrontMid) > 45) far++;
        }
        _c.Free = free; Say($"sites: {made} of {todo.Count} lots, {got / 1e4:0} of {want / 1e4:0} ha, {jobs:N0} jobs, room for {homes:N0} people, {far} more than 45 m from their street; " + string.Join(", ", kinds.OrderByDescending(k => k.Value.all).Select(k => $"{k.Key} {k.Value.made}/{k.Value.all}"))); Say("   not: " + string.Join(", ", why.OrderByDescending(k => k.Value).Select(k => $"{k.Key} {k.Value}")));
    }

    Building Site(string kind, int floors, int seed, Place m, float a, ref string no)
    {
        int cu = Math.Max(3, (int)MathF.Round(m.W / 8)), cv = Math.Max(3, (int)MathF.Round(m.D / 8)); var looks = SiteLooks(kind, floors, seed); var best = default((Look look, int stage, Vector2 p, float a, int w, int d)); float least = 1e9f;
        for (int less = 0; less <= 2 && least > 1e8f; less++) for (int o = 0; o < looks.Length; o++)
        {
            var (look, stage) = looks[o]; var (w0, w1, d0, d1) = BuildingFactory.SizeRange(look); int more = CivicDef.Of(look) == null ? look is Look.OfficeLow or Look.OfficeMid or Look.WalkUp or Look.ApartmentSlab ? 1 : 2 : 0;
            for (int turn = 0; turn < 4; turn++)
            {
                // the first side of the real one lies along a; a front looks across its width
                int w = turn % 2 == 0 ? cu : cv, d = turn % 2 == 0 ? cv : cu; float miss = 0; int w2 = Math.Clamp(w - less, w0, w1 + more), d2 = Math.Clamp(d - less, d0, d1 + more); miss = Math.Abs(w2 - w) * d + Math.Abs(d2 - d) * w; if (w2 > w + 1 || d2 > d + 1) continue; float front = a + MathF.PI / 2 + turn * MathF.PI / 2, cost0 = miss / (w * d) * 60 + o * 7;
                for (int k = 0; k < 9; k++)
                {
                    var p = m.P + (k == 0 ? Vector2.Zero : Curve2.Unit(a + (k - 1) * MathF.PI / 4) * 5); float cost = cost0 + (k == 0 ? 0 : 6); if (cost >= least) break; var q = City.FreeQuad(p, front, w2, d2); if (_c.PlaceError(q, look) is { } e) { no ??= e; continue; }
                    if (OnRoad(q)) { no ??= "On a sidewalk"; continue; } float lo = 1e9f, hi = -1e9f; foreach (var c in q) { float h = _c.Hf.Sample(c.X, c.Y); lo = Math.Min(lo, h); hi = Math.Max(hi, h); } if (hi - lo > 9) { no ??= "Too steep"; continue; }
                    var mid = (q[0] + q[1]) / 2; var road = _c.Net.Nearest(mid, City.SiteReach - 2, out float s, x => x.T.Zonable && !x.BridgeAt(x.C.Closest(mid, out _))); if (road == null) { no ??= "No street near"; continue; } var to = road.C.At(s) - mid; float len = to.Length(); cost += len * 0.25f - 12 * Curve2.Unit(front).Dot(to / Math.Max(len, 0.1f)); if (MathF.Abs(road.HeightAt(s) - (lo + hi) / 2) > 14) cost += 20;
                    if (cost < least) { least = cost; best = (look, stage, p, front, w2, d2); }
                }
            }
        }
        if (least > 1e8f) return null; int wealth = 2 + (seed % 5 == 0 ? 1 : 0); var b = _c.PlaceFree(best.look, best.stage, wealth, seed % 9973, best.p, best.a, best.w, best.d, true); if (b != null && b.Edge == null) { _c.TearDown(b); no = "No way to a street"; return null; } if (b == null) no = "Refused"; return b;
    }
    /// <summary>Whether the sites have light, water and people who come.</summary>
    void SiteWork()
    {
        var all = _c.Buildings.Values.Where(b => b.Fixed && b.Civic == null && Special.Of(b.Look) == null).ToList(); if (all.Count == 0) return; var come = new HashSet<int>(); foreach (var t in _c.Traffic.Trips) { come.Add(t.From); come.Add(t.To); }
        Say($"sites after that: {all.Count} stand, {all.Count(b => b.Powered)} with power, {all.Count(b => b.Watered)} with water, {all.Count(b => come.Contains(b.Id))} in the sample of trips, filled {all.Average(b => b.Occupancy):P0}, {all.Sum(b => b.IsHome ? 0 : b.Count):N0} at work and {all.Sum(b => b.IsHome ? b.Count : 0):N0} living there");
    }
    /// <summary>Whether a lot lies on the pavement or the sidewalk of a street.</summary>
    bool OnRoad(Vector2[] q) { var box = Poly.Bounds(q, 2); foreach (var e in _c.Net.EdgesIn(box)) for (float s = 0; s <= e.Length; s += 3) { if (e.BridgeAt(s)) continue; foreach (float h in stackalloc[] { -e.T.Half + 0.3f, 0, e.T.Half - 0.3f }) if (Poly.Contains(q, e.C.Offset(s, h))) return true; } return false; }
}
