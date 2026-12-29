using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// Every real building on a street gets a lot of its own: as many plots as its frontage has, all the ground behind it, and a building of its kind, about as wide and as tall. What is left over is filled the old way by Houses().
/// The list is at the end of the uses file (tool/LotList.cs). --real 0 leaves it out, to compare.
/// </summary>
public partial class RealCity
{
    /// <summary>The same list as in tool/LotList.cs.</summary>
    enum Is : byte { None, House, Twin, Row, Flats, Hotel, Motel, FastFood, Fuel, Grocery, BigBox, Warehouse, Storage, Restaurant, Bar, Cafe, Bank, CarRepair, CarSales, Clinic, Pharmacy, Convenience, Gym, Cinema, CarWash }
    sealed class Real
    {
        public Vector2 P, U; public float L, B, Size; public Zone Zone; public int Floors, Rich, Shops; public Is Kind;
        /// <summary>How far a point is from the building, 0 inside.</summary>
        public float Away(Vector2 p) { p -= P; float x = MathF.Abs(p.Dot(U)) - L / 2, y = MathF.Abs(p.X * U.Y - p.Y * U.X) - B / 2; return x <= 0 && y <= 0 ? 0 : new Vector2(Math.Max(x, 0), Math.Max(y, 0)).Length(); }
        /// <summary>Half of its size in a direction.</summary>
        public float Half(Vector2 d) => MathF.Abs(d.Dot(U)) * L / 2 + MathF.Abs(d.X * U.Y - d.Y * U.X) * B / 2;
        public Building Got;
    }
    sealed class Front { public Real R; public Strip St; public int C0, C1; public float Near, Wide; public int W => C1 - C0; }
    readonly List<Real> _real = new(); Dictionary<(int, int), List<Real>> _realAt = new();

    void ReadLots(BinaryReader f)
    {
        try { if (f.ReadString() != "LOTS1") return; } catch (EndOfStreamException) { return; }
        var o = new Vector2(W.TX, W.TZ) * W.Tile; for (int n = f.ReadInt32(); n > 0; n--) { var r = new Real { P = new Vector2(f.ReadSingle(), f.ReadSingle()) - o, U = Curve2.Unit(f.ReadSingle() * MathF.PI / 180), L = f.ReadSingle(), B = f.ReadSingle(), Size = f.ReadSingle(), Zone = (Zone)f.ReadByte(), Floors = f.ReadByte(), Rich = Math.Clamp((int)f.ReadByte(), 1, 3), Kind = (Is)f.ReadByte(), Shops = f.ReadByte() }; _real.Add(r); }
        foreach (var r in _real) { float h = r.L / 2 + 22; for (int i = (int)MathF.Floor((r.P.X - h) / 64); i <= (int)MathF.Floor((r.P.X + h) / 64); i++) for (int j = (int)MathF.Floor((r.P.Y - h) / 64); j <= (int)MathF.Floor((r.P.Y + h) / 64); j++) { if (!_realAt.TryGetValue((i, j), out var l)) _realAt[(i, j)] = l = new(); l.Add(r); } }
    }

    /// <summary>Which real building each column of a strip belongs to: the one nearest to the first rows, if it is near enough to have a yard there.</summary>
    List<Front> Fronts(Strip st)
    {
        var l = new List<Front>(); Front now = null; for (int c = 0; c < st.Cols; c++)
        {
            Real best = null; float least = 1e9f, near = 0; if (st.At(c, 0) is { B: null } x)
            {
                var o = st.E.C.Right((st.S[c] + st.S[c + 1]) / 2) * st.Side; var mid = x.C + o * 12; if (_realAt.TryGetValue(((int)MathF.Floor(mid.X / 64), (int)MathF.Floor(mid.Y / 64)), out var here)) foreach (var r in here)
                {
                    float a = r.Away(x.C), b = r.Away(x.C + o * 8), d = r.Away(x.C + o * 16), e = r.Away(x.C + o * 28), touch = Math.Min(Math.Min(a, b), Math.Min(d, e)); if (touch > (r.Size < 330 ? 9 : 16)) continue; float v = a + b + d + e * 0.5f + (r.Size < 60 ? 30 : 0); if (v < least) { least = v; best = r; near = a; }
                }
            }
            if (best == null) { now = null; continue; } if (now != null && now.R == best) { now.C1 = c + 1; now.Near = Math.Min(now.Near, near); continue; } l.Add(now = new Front { R = best, St = st, C0 = c, C1 = c + 1, Near = near });
        }
        // How wide the real lot is: up to the middle of the gap to the neighbors.
        for (int i = 0; i < l.Count; i++)
        {
            var f = l[i]; var u = st.E.C.Dir((st.S[f.C0] + st.S[f.C1]) / 2); float h = f.R.Half(u), lo = -h - 3, hi = h + 3; if (i > 0 && l[i - 1].C1 == f.C0) lo = Math.Min(-3, ((l[i - 1].R.P - f.R.P).Dot(u) + l[i - 1].R.Half(u) - h) / 2); if (i + 1 < l.Count && l[i + 1].C0 == f.C1) hi = Math.Max(3, ((l[i + 1].R.P - f.R.P).Dot(u) - l[i + 1].R.Half(u) + h) / 2); f.Wide = hi - lo;
        }
        var all = new List<Front>(); for (int a = 0, b; a < l.Count; a = b) { for (b = a + 1; b < l.Count && l[b].C0 == l[b - 1].C1;) b++; Share(l.GetRange(a, b - a), all); } return all;
    }

    /// <summary>The plots are 8 m wide and the lots are not. Divides the plots of an unbroken row so that every lot is as close to its real width and place as it can be; nobody whose lot is wider gets a single plot, rather one house in a long row goes without.</summary>
    static void Share(List<Front> row, List<Front> into)
    {
        int c0 = row[0].C0, cols = row[^1].C1 - c0, n = row.Count; if (n == 1) { into.Add(row[0]); return; } var st = row[0].St; var mid = new float[n]; for (int i = 0; i < n; i++) { float s = (st.S[row[i].C0] + st.S[row[i].C1]) / 2, off = (row[i].R.P - st.E.C.At(s)).Dot(st.E.C.Dir(s)); mid[i] = (s + Math.Clamp(off, -12, 12) - st.S[c0]) / W.Cell; }
        // cost[i, c]: the first i lots take the first c plots; took: how many of them the last one took.
        var cost = new float[n + 1, cols + 1]; var took = new int[n + 1, cols + 1]; for (int c = 1; c <= cols; c++) cost[0, c] = 1e9f; for (int i = 1; i <= n; i++) { float wide = row[i - 1].Wide / W.Cell; bool two = row[i - 1].Wide > 11.5f; for (int c = 0; c <= cols; c++) { cost[i, c] = cost[i - 1, c] + 5; took[i, c] = 0; for (int w = 1; w <= c && w <= wide + 3.5f; w++) { if (cost[i - 1, c - w] > 1e8f) continue; float d = w - wide, m = c - w / 2f - mid[i - 1], v = cost[i - 1, c - w] + d * d + Math.Min(m * m * 0.35f, 6) + (w == 1 && two ? 6 : 0); if (v < cost[i, c]) { cost[i, c] = v; took[i, c] = w; } } } }
        if (cost[n, cols] > 1e8f) { into.AddRange(row); return; } int at = cols; var got = new List<Front>(); for (int i = n; i > 0; i--) { int w = took[i, at]; if (w == 0) continue; row[i - 1].C1 = c0 + at; row[i - 1].C0 = c0 + at - w; at -= w; got.Add(row[i - 1]); } got.Reverse(); into.AddRange(got);
    }
    /// <summary>A lot for every real building that stands on a street, in the zone the building has.</summary>
    void RealLots()
    {
        if (_real.Count == 0 || ShotRig.Arg("real", "1") == "0") return; var all = new List<Front>(); foreach (var st in _c.Zones.Strips.Values.SelectMany(q => q).OrderByDescending(s => s.E.T.Rank)) all.AddRange(Fronts(st)); all.RemoveAll(f => _c.Centers.Count > 0 && _c.TownAllowed(f.R.P)); // downtown is laid out by other rules
        // On a corner a building belongs to the street where it has the wider front.
        var mine = all.GroupBy(f => f.R).Select(g => g.OrderByDescending(f => Math.Min(f.W * W.Cell, f.R.Half(f.St.E.C.Dir(f.St.S[f.C0])) * 2 + 6) - f.Near * 1.5f).First()).ToHashSet(); var plan = all.Where(mine.Contains).ToList();
        var by = new Dictionary<Zone, List<ZoneCell>>(); foreach (var f in plan) { var z = f.R.Zone; if (City.HighRise(z) || z is Zone.None or Zone.Civic || z >= Zone.Count) continue; for (int c = f.C0; c < f.C1; c++) for (int r = 0; r < Strip.Rows; r++) if (f.St.At(c, r) is { B: null } x && x.Zone != z && !City.HighRise(x.Zone)) { if (!by.TryGetValue(z, out var l)) by[z] = l = new(); l.Add(x); } }
        foreach (var (z, l) in by) if (_c.PaintZone(l, z) < 0) GD.Print($"BAD  {z} refused"); Say($"{plan.Count} fronts"); int n = 0, lots = 0; var made = new List<Building>(); foreach (var f in plan) if (!City.HighRise(f.R.Zone) && f.St.At(f.C0, 0) is { } at && !City.HighRise(at.Zone)) { int k = Lot(f, made); if (k > 0) n++; lots += k; }
        Say("built"); foreach (var b in made) _c.SpreadLot(b); Say($"{lots} lots for {n} of {plan.Count} real buildings on a street ({_real.Count} in all); {by.Sum(k => k.Value.Count)} plots got another zone");
    }

    /// <summary>Builds what comes closest to a real building. Returns how many lots it took: a long row or a big complex is several of the game's.</summary>
    int Lot(Front f, List<Building> made)
    {
        var st = f.St; int w = f.W, depth = 0; for (; depth < Strip.Rows; depth++) { bool ok = true; for (int c = f.C0; c < f.C1 && ok; c++) ok = st.At(c, depth) is { B: null }; if (!ok) break; } if (depth < 2) return 0; var zone = st.At(f.C0, 0).Zone; int n = 0;
        for (int c = f.C0; c < f.C1;)
        {
            int left = f.C1 - c, took = 0; foreach (var (look, stage) in Suits(f, zone, left, depth))
            {
                var (w0, w1, d0, _) = BuildingFactory.SizeRange(look); if (left < w0 || depth < d0) continue; if (look is Look.House or Look.Mansion) w1 += 2; int want = Math.Min(left, w1); if (left > w1) { int parts = (left + w1 - 1) / w1; want = Math.Clamp((left + parts - 1) / parts, w0, w1); }
                var dev = DevOf(look, f.R); int seed = Seed(look, f.R, stage); for (int d = depth; d >= d0 && took == 0; d--) if (_c.BuildLot(st, c, want, d, look, stage, dev, seed) is { } b) { made.Add(b); f.R.Got ??= b; took = want; } if (took > 0) break;
            }
            if (took == 0) c++; else { c += took; n++; }
            // One house stays one house, however wide its garden is.
            if (took > 0 && f.R.Zone == Zone.ResLow) break;
        }
        return n;
    }

    /// <summary>What the building could be in the game, best first.</summary>
    IEnumerable<(Look, int)> Suits(Front f, Zone zone, int w, int depth)
    {
        var r = f.R; int fl = r.Floors; double luck = _r.NextDouble(); bool back = f.Near > 12; int Tall(Look l, int most = 8) { int best = 1; for (int s = 1; s <= most; s++) if (Math.Abs(BuildingFactory.Floors(l, s) - fl) < Math.Abs(BuildingFactory.Floors(l, best) - fl)) best = s; return best; }
        switch (zone)
        {
            case Zone.ResLow:
                if (r.Kind == Is.Twin && w <= 3) yield return (Look.Duplex, fl > 1 ? 3 : 1); if (r.Rich == 3 && r.Size > 240 && w >= 4) yield return (Look.Mansion, 3); yield return (r.Rich == 1 && (fl < 2) ? Look.CottageLow : Look.House, fl > 1 || fl == 0 && r.Rich == 3 && luck < 0.5 ? 4 : 2); yield return (Look.SmallHouse, 1); break;
            case Zone.ResMed:
                if (fl == 0) fl = r.Size > 1400 ? 3 : 2; if (r.Kind == Is.Row && w <= 8) yield return (Look.RowHouse, fl > 2 ? 3 : 2);
                if (w <= 3) { if (r.Size < 240) yield return (luck < 0.55 ? Look.Duplex : Look.Triplex, 3); if (fl >= 3) yield return (Look.WalkUp, 2); yield return (r.Size < 240 ? Look.Duplex : luck < 0.75 ? Look.Fourplex : Look.WalkUp, 2); yield return (Look.Fourplex, 2); }
                else { if (fl >= 3) yield return (luck < 0.5 && depth > 3 ? Look.CourtyardApartment : Look.WalkUp, 2); yield return (r.Size < 700 || luck < 0.3 ? Look.CottageCourt : luck < 0.65 ? Look.GardenApartment : luck < 0.8 ? Look.CourtyardApartment : Look.WalkUp, luck < 0.65 ? 3 : 2); yield return (Look.WalkUp, 2); }
                yield return (Look.RowHouse, 2); yield return (Look.LiveWork, 2); break;
            case Zone.ResHigh:
                if (fl == 0) fl = r.Size > 2600 ? 5 : 4; if (fl >= 12) yield return (Look.ApartmentMid, Tall(Look.ApartmentMid)); if (fl >= 6) yield return (Look.ApartmentSlab, Tall(Look.ApartmentSlab)); if (w >= 4 && luck < 0.4) yield return (Look.CourtyardApartment, fl >= 5 ? 5 : 3); yield return (Look.WalkUp, Tall(Look.WalkUp)); yield return (Look.RowHouse, 3); yield return (Look.LiveWork, 3); break;
            case Zone.ComLow or Zone.ComMed:
                foreach (var l in Shop(r.Kind, r.Size)) if (l == Look.Hotel) { if (fl == 0) fl = 5; if (fl < 5 && w >= 5) yield return (Look.Motel, 2); yield return (l, Tall(l)); } else yield return (l, 3);
                if (fl >= 3 || fl == 0 && zone == Zone.ComMed && !back && luck < 0.35) { if (fl == 0) fl = 3; if (fl > 8) yield return (Look.MixedTall, Tall(Look.MixedTall)); yield return (Look.MixedUse, Tall(Look.MixedUse)); }
                if (back && w >= 5 && fl < 3) { if (r.Size > 5000) yield return (Look.BigBox, 3); if (r.Size > 2400 && r.Shops < 3) yield return (Look.Grocery, 3); yield return (Look.StripMall, 2); } if (back && w >= 3 && r.Size < 600) yield return (luck < 0.5 && w >= 4 ? Look.FastFood : Look.Diner, 2);
                if (w >= 3 && (r.Rich > 1 || r.Shops > 2) && fl < 2 && luck < 0.6) yield return (Look.BoutiqueRow, 2); yield return (Look.ShopSmall, fl >= 2 ? 5 : 2); break;
            case Zone.OffLow or Zone.OffMed:
                if (r.Kind == Is.Bank) yield return (Look.BankBranch, 2); if (r.Kind == Is.Clinic && w >= 4) yield return (Look.MedicalPlaza, fl > 2 ? 5 : 2); if (fl >= 8) yield return (Look.OfficeMid, Tall(Look.OfficeMid)); if (fl >= 3 || fl == 0 && zone == Zone.OffMed && r.Size > 1100) { if (fl == 0) fl = 3; yield return (Look.OfficeLow, Tall(Look.OfficeLow)); }
                if (w >= 5) yield return (Look.OfficePark, fl == 1 ? 1 : 2); if (w >= 4 && luck < 0.5) yield return (Look.MedicalPlaza, 2); yield return (Look.OfficeSmall, 2); yield return (Look.ShopSmall, fl >= 2 ? 5 : 2); break;
            case Zone.IndMed or Zone.IndHigh:
                if (r.Kind == Is.Storage) yield return (Look.SelfStorage, 2); if (r.Kind == Is.CarRepair) yield return (Look.AutoRepair, 2); if (r.Size > 5000) yield return (Look.Distribution, 3); if (r.Size > 1300 || r.Kind == Is.Warehouse) yield return (Look.Warehouse, 2); if (r.Size > 900) yield return (luck < 0.5 ? Look.LightFactory : Look.FlexIndustrial, 2);
                yield return (luck < 0.5 ? Look.Workshop : Look.FlexIndustrial, 2); yield return (Look.Workshop, 2); yield return (Look.ShopSmall, 1); break;
        }
    }
    static IEnumerable<Look> Shop(Is k, float size) => k switch { Is.Hotel => new[] { Look.Hotel }, Is.Motel => new[] { Look.Motel }, Is.FastFood => new[] { Look.FastFood, Look.CoffeeDrive, Look.Diner }, Is.Fuel => new[] { Look.GasStation }, Is.Grocery => size > 5000 ? new[] { Look.BigBox, Look.Grocery } : size > 700 ? new[] { Look.Grocery } : new[] { Look.Convenience }, Is.BigBox => new[] { Look.BigBox, Look.Showroom }, Is.Restaurant => size > 450 ? Array.Empty<Look>() : new[] { Look.PatioRestaurant, Look.Diner }, Is.Bar => size > 450 ? Array.Empty<Look>() : new[] { Look.Taproom }, Is.Bank => new[] { Look.BankBranch }, Is.CarRepair => new[] { Look.AutoRepair }, Is.CarSales => new[] { Look.CarDealer }, Is.Clinic => new[] { Look.MedicalPlaza, Look.OfficeSmall }, Is.Pharmacy => new[] { Look.Pharmacy }, Is.Convenience => new[] { Look.Convenience }, Is.Gym => new[] { Look.Gym }, Is.Cinema => new[] { Look.Cinema }, Is.CarWash => new[] { Look.CarWash }, Is.Storage => new[] { Look.SelfStorage }, _ => Array.Empty<Look>() };
    static bool Lives(Look l) => l is Look.CottageLow or Look.SmallHouse or Look.House or Look.Mansion or Look.RowHouse or Look.LiveWork or Look.Duplex or Look.Triplex or Look.Fourplex or Look.CottageCourt or Look.GardenApartment or Look.CourtyardApartment or Look.WalkUp or Look.ApartmentSlab or Look.ApartmentMid or Look.ApartmentTower;
    Dev DevOf(Look l, Real r) => Lives(l) ? l == Look.CottageLow ? Dev.R1 : l == Look.Mansion ? Dev.R3 : (Dev)(l == Look.House ? Math.Max(1, r.Rich - 1) : r.Rich - 1) : l is Look.OfficeSmall or Look.OfficePark or Look.OfficeLow or Look.OfficeMid or Look.MedicalPlaza or Look.BankBranch ? r.Rich == 3 || _r.Next(4) == 0 ? Dev.CO3 : Dev.CO2 : l is Look.Warehouse or Look.Distribution or Look.SelfStorage ? Dev.ID : l is Look.LightFactory or Look.FlexIndustrial or Look.Workshop ? _r.Next(3) == 0 ? Dev.ID : Dev.IM : l is Look.AutoRepair or Look.ShopSmall && r.Zone is Zone.IndMed or Zone.IndHigh ? Dev.IM : (Dev)((int)Dev.CS1 + r.Rich - 1);
    /// <summary>The number behind a building decides which of its plans it gets: a House with one floor or two.</summary>
    int Seed(Look l, Real r, int stage) { int s = _r.Next(1, 1 << 17) * 8; return l != Look.House ? s + _r.Next(8) : s + (stage >= 4 ? _r.Next(8) : _r.Next(3) * 2 + 3); }

    // ------------------------------------------------------------ comparing

    static string Sort(Zone z) => z switch { Zone.ResLow => "houses", Zone.ResMed or Zone.ResHigh or Zone.ResTower => "flats", Zone.ComLow or Zone.ComMed or Zone.ComHigh => "shops", Zone.OffLow or Zone.OffMed or Zone.ComTower => "offices", _ => "industry" };
    static float FloorsIn(Building b) => b.Look switch { Look.House => b.Spec.Stage >= 4 || b.Spec.Seed % 8 is 0 or 1 or 2 or 4 or 6 ? 2 : 1, Look.CottageLow => 1, Look.LiveWork => 3, Look.OfficePark => 2, _ => Lives(b.Look) && BuildingFactory.Floors(b.Look, b.Spec.Stage) == 1 ? Math.Max(1, MathF.Round((BuildingFactory.HeightFor(b.Look, b.Spec.Stage) - 3.4f) / 3)) : BuildingFactory.Floors(b.Look, b.Spec.Stage) };
    /// <summary>The real buildings on streets beside those of the game: how many, how wide their fronts are, how tall, and how many have one of their own sort where they really stand.</summary>
    void Compare()
    {
        if (_real.Count == 0) return; var fronts = _realFronts ?? new(); var game = _c.Buildings.Values.Where(b => b.Civic == null).ToList(); string[] sorts = { "houses", "flats", "shops", "offices", "industry" }; float Wide(Building b) => b.Ground[0].DistanceTo(b.Ground[1]); float Deep(Building b) => ((b.Ground[0] + b.Ground[1]) / 2).DistanceTo((b.Ground[2] + b.Ground[3]) / 2);
        foreach (string s in sorts) { var a = fronts.Where(f => Sort(f.R.Zone) == s).ToList(); var g = game.Where(b => Sort(b.Zone) == s).ToList(); if (a.Count == 0 && g.Count == 0) continue; var known = a.Where(f => f.R.Floors > 0).ToList(); var stood = a.Select(f => (f, b: _c.BuildingAt(f.R.P))).Where(q => q.b is { Civic: null }).ToList(); var same = stood.Where(q => Sort(q.b.Zone) == s).ToList();
            GD.Print($"   {s}: real {_real.Count(r => Sort(r.Zone) == s)}, on streets {a.Count}, game {g.Count} | front of the lot real {a.Average0(f => f.Wide):0.0} m, game {g.Average0(Wide):0.0} | lot depth game {g.Average0(Deep):0.0} m | floors real {known.Average0(f => f.R.Floors):0.0} (of {known.Count}), game {g.Average0(FloorsIn):0.0} | of the real ones on streets {100f * stood.Count / Math.Max(1, a.Count):0}% stand on a lot, {100f * same.Count / Math.Max(1, a.Count):0}% on one of their sort, {100f * same.Count(q => MathF.Abs(Wide(q.b) - q.f.Wide) < 6) / Math.Max(1, a.Count):0}% as wide within 6 m, floors within one {100f * same.Count(q => q.f.R.Floors > 0 && MathF.Abs(FloorsIn(q.b) - q.f.R.Floors) < 1.5f) / Math.Max(1, known.Count):0}%"); }
        GD.Print("   types: " + string.Join(", ", game.GroupBy(b => b.Look).OrderByDescending(k => k.Count()).Take(40).Select(k => $"{k.Key} {k.Count()}")));
    }
    List<Front> _realFronts;
    /// <summary>Notes which buildings stand on streets before anything is built, the same with and without RealLots.</summary>
    void NoteFronts() { if (_real.Count == 0) return; var all = _c.Zones.Strips.Values.SelectMany(q => q).SelectMany(Fronts).ToList(); _realFronts = all.GroupBy(f => f.R).Select(g => g.OrderByDescending(f => Math.Min(f.W * W.Cell, f.R.Half(f.St.E.C.Dir(f.St.S[f.C0])) * 2 + 6) - f.Near * 1.5f).First()).ToList(); }
}
static class RealSums { public static float Average0<T>(this IEnumerable<T> l, Func<T, float> f) { double s = 0; int n = 0; foreach (var x in l) { s += f(x); n++; } return n == 0 ? 0 : (float)(s / n); } }
