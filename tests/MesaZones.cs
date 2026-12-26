using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// Zoning and demand of a demo city (--city file). By itself it only measures: what each kind of building is wanted for, how much empty land it could really use, what stops the rest, workers, jobs and empty rooms,
/// and which small repairs of the zoning would be justified. Nothing is saved.
/// --name "Harbor Mesa 4.5" makes those repairs and saves them as a new city, only into the user folder of a test lane, then opens the copy again and checks it. --most 400: most plots at a street it may change.
/// --copy file --days 14: lets the city and its repaired copy grow side by side in memory and compares them (--secs 25: longest time for each).
/// It never changes demand, takes nothing down and builds nothing.
/// </summary>
public partial class MesaZones : Node
{
    const int Kinds = (int)Dev.Count; const float LeastStaffed = 0.72f, FillShare = 0.5f, OpenShare = 0.6f;
    int _bad; readonly Stopwatch _w = Stopwatch.StartNew(); void Must(bool ok, string what) { if (!ok) _bad++; GD.Print((ok ? "GOOD  " : "BAD  ") + what); }
    public override void _Ready() { try { Run(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print($"{_w.Elapsed.TotalSeconds:0} s in all"); GD.Print(_bad == 0 ? "MESA ZONES GOOD" : $"FOUND {_bad} PROBLEMS"); GetTree().Quit(); }

    static bool Industry(Dev d) => d is Dev.ID or Dev.IM or Dev.IHT; static bool IndustryZone(Zone z) => z is Zone.IndMed or Zone.IndHigh; static bool HomeZone(Zone z) => z is Zone.ResLow or Zone.ResMed or Zone.ResHigh or Zone.ResTower;
    static City Open(string file) { var c = SaveGame.Load(file); c.CivicSize = BuildingFactory.CivicSize; c.NameMaker = Names.Make; return c; }
    static string Hash(string file) { using var f = File.OpenRead(file); return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(f)); }
    static List<ZoneCell> Fronts(City c) => c.Zones.Strips.Values.SelectMany(x => x).Where(s => s.E.T.Zonable).SelectMany(s => Enumerable.Range(0, s.Cols).Select(q => s.At(q, 0))).Where(x => x != null).ToList();
    static IEnumerable<ZoneCell> All(City c) => c.Zones.Strips.Values.SelectMany(x => x).SelectMany(s => s.Cells).Where(x => x != null);
    static bool Empty(ZoneCell x) => x.B == null && x.Zone != Zone.None && x.Zone != Zone.Civic;

    void Run()
    {
        BuildingFactory.Init(); string file = Qa.City, name = ShotRig.Arg("name").Trim(), copy = ShotRig.Arg("copy"); int days = int.Parse(ShotRig.Arg("days", "14"));
        if (!File.Exists(file)) { Must(false, $"no city at '{file}'"); return; }
        if (copy != "") { if (!File.Exists(copy)) Must(false, $"no city at '{copy}'"); else Compare(file, copy, days); return; }
        // Where a copy may go is settled before anything slow starts.
        string to = Path.Combine(SaveGame.Dir, name + ".city"); if (name != "" && !MaySave(file, name, to)) return; string was = Hash(file);

        var c = Open(file); GD.Print($"{c.Name}: {c.Population:N0} people, {c.Date:d MMM yyyy}, opened in {_w.Elapsed.TotalSeconds:0.0} s"); if (name != "" && SaveGame.Same(name, c.Name)) { Must(false, $"the copy needs a name of its own, not '{c.Name}'"); return; }
        var a = Measure(c, true); var plan = Plan(c, a, int.Parse(ShotRig.Arg("most", "400"))); Tell(c, plan);
        if (name == "") { GD.Print("Only measured, nothing changed or saved."); Must(Hash(file) == was, "the city file is as it was"); return; }
        if (plan.Count == 0) { GD.Print("No repair of the zoning is justified here, so no copy was saved."); Must(Hash(file) == was, "the city file is as it was"); return; }

        // Repair, with everything else kept as it is.
        var before = Mark.Of(c); var zones = All(c).ToDictionary(x => x, x => x.Zone); var want = plan.SelectMany(p => p.Run.Cells.Select(x => (x, p.To))).ToDictionary(p => p.x, p => p.To); bool free = c.Free; c.Free = true;
        try { foreach (var g in plan.GroupBy(p => p.To)) { var l = g.SelectMany(p => p.Run.Cells).ToList(); int n = c.PaintZone(l, g.Key); if (n != l.Count) Must(false, $"{g.Key}: {n} of {l.Count} plots changed"); } } finally { c.Free = free; } c.ClearUndo();
        var changed = zones.Where(x => x.Key.Zone != x.Value).Select(x => x.Key).ToList(); Must(changed.Count == want.Count && changed.All(x => x.B == null && want.TryGetValue(x, out var z) && x.Zone == z), $"{changed.Count:N0} empty plots have a new zone, and no other plot changed"); var after = Mark.Of(c); Must(before.Same(after, out string diff), "buildings, parks, services, roads, rails, money and taxes are untouched" + diff);

        string old = c.Name; c.Name = name; SaveGame.Save(c, name).Wait(); GD.Print($"Saved {to} ({new FileInfo(to).Length / 1e6:0.0} MB), a copy of {old}"); Must(Hash(file) == was, "the city file it came from is as it was");
        var kept = want.Select(x => (at: x.Key.C, z: x.Value)).ToList(); var counts = Zoned(c); c = null; GC.Collect();
        var d = Open(to); Must(d.Name == name, $"the copy opens as {d.Name}"); int found = kept.Count(k => d.Zones.CellAt(k.at)?.Zone == k.z); Must(found == kept.Count, $"{found:N0} of {kept.Count:N0} new zones are there after opening it again"); Must(after.Same(Mark.Of(d), out diff), "the copy has the same buildings, parks, services, roads, rails, money and taxes" + diff);
        var again = Zoned(d); var off = counts.Keys.Union(again.Keys).Where(z => counts.GetValueOrDefault(z) != again.GetValueOrDefault(z)).Select(z => $"{z} {counts.GetValueOrDefault(z):N0} to {again.GetValueOrDefault(z):N0}").ToList(); Must(off.Count == 0, "every zone has as many plots as when it was saved" + (off.Count > 0 ? ": " + string.Join(", ", off) : ""));
        var b = Measure(d, false); Side(a, b);
    }

    /// <summary>Only into a test lane, never over the source, and never over a city that is there already unless --over 1.</summary>
    bool MaySave(string file, string name, string to)
    {
        string dir = Path.GetFullPath(SaveGame.Dir).Replace('\\', '/'); if (!dir.Contains("/_engine/lanes/", StringComparison.OrdinalIgnoreCase)) { Must(false, $"refuses to save into {dir}: that is not a test lane. Run it with cg.ps1"); return false; }
        if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) { Must(false, $"'{name}' can't be a file name"); return false; }
        if (string.Equals(Path.GetFullPath(to), Path.GetFullPath(file), StringComparison.OrdinalIgnoreCase)) { Must(false, "refuses to save over the city it reads"); return false; }
        if (File.Exists(to) && ShotRig.Arg("over") != "1") { Must(false, $"{to} is there already; --over 1 replaces that test copy"); return false; } return true;
    }

    /// <summary>Everything a repair of the zoning must leave alone.</summary>
    sealed record Mark(int Buildings, long Lots, int Civic, int Parks, int Roads, int Rails, int Props, int Lines, double Money, float Tax, int People)
    {
        public static Mark Of(City c) { long l = 0; foreach (var b in c.Buildings.Values) l += HashCode64(b.Id, (int)b.Look, (int)b.State, (int)b.Zone, b.Capacity); return new(c.Buildings.Count, l, c.Buildings.Values.Count(b => b.Civic != null), c.Buildings.Values.Count(b => b.Civic?.Group == "Parks"), c.Net.Edges.Count, c.Rail.Edges.Count, c.Props.Count, c.MyLines.Count, c.Money, c.Tax.Sum(), c.Population); }
        static long HashCode64(params int[] v) { long h = 1469598103934665603; foreach (int x in v) h = unchecked((h ^ x) * 1099511628211); return h; }
        public bool Same(Mark o, out string diff)
        {
            var l = new List<string>(); void Is(string what, double a, double b) { if (Math.Abs(a - b) > 0.005) l.Add($"{what} {a:N0} to {b:N0}"); }
            Is("buildings", Buildings, o.Buildings); if (Buildings == o.Buildings && Lots != o.Lots) l.Add("some building is not what it was"); Is("services", Civic, o.Civic); Is("parks", Parks, o.Parks); Is("roads", Roads, o.Roads); Is("rails", Rails, o.Rails); Is("props", Props, o.Props); Is("lines", Lines, o.Lines); Is("money", Money, o.Money); Is("tax", Tax, o.Tax); Is("people", People, o.People);
            diff = l.Count == 0 ? "" : ": " + string.Join(", ", l); return l.Count == 0;
        }
    }
    static Dictionary<Zone, int> Zoned(City c) => All(c).Where(x => x.Zone != Zone.None).GroupBy(x => x.Zone).ToDictionary(g => g.Key, g => g.Count());

    // ------------------------------------------------------------ measuring

    sealed class Audit
    {
        /// <summary>By kind: what the city wants, what is left once empty rooms are filled, how many plots at a street could be built on today, people or jobs for each such plot, and how many that makes.</summary>
        public readonly float[] Demand = new float[Kinds], Asked = new float[Kinds], Per = new float[Kinds], Room = new float[Kinds]; public readonly int[] Free = new int[Kinds], Ready = new int[Kinds]; public int EmptyPlots, Stranded, Unzoned, People, Jobs, Gone; public float Idle, Open, HomeRooms, WorkRooms; public readonly Dictionary<(ZoneCell, Dev), MzBar> Why = new();
    }

    Audit Measure(City c, bool tell)
    {
        double t0 = _w.Elapsed.TotalSeconds; var a = new Audit(); var fronts = Fronts(c); var empty = fronts.Where(Empty).ToList(); a.EmptyPlots = empty.Count; a.Unzoned = fronts.Count(x => x.B == null && x.Zone == Zone.None);
        var active = c.Buildings.Values.Where(b => b.Civic == null && b.State == BuildState.Active).ToList(); a.People = c.Population; a.Jobs = c.Jobs; a.Idle = c.Unemployment; a.Open = c.OpenJobs; a.Gone = c.Buildings.Values.Count(b => b.State == BuildState.Abandoned); a.HomeRooms = active.Where(b => b.IsHome).Sum(b => (float)Math.Max(0, b.Capacity - b.Count)); a.WorkRooms = active.Where(b => !b.IsHome).Sum(b => (float)Math.Max(0, b.Capacity - b.Count));
        // People or jobs for each plot at the street, from what really stands in this city.
        var cap = new float[Kinds]; var wide = new int[Kinds]; foreach (var b in active) { int n = b.Cells.Count(q => q.Row == 0 && q.St.E == b.Edge); if (n == 0) continue; cap[(int)b.Dev] += b.Capacity; wide[(int)b.Dev] += n; }
        foreach (var x in empty) foreach (var d in Lots.ByZone[(int)x.Zone]) a.Why[(x, d)] = c.MzWhy(d, x);
        for (int d = 0; d < Kinds; d++) { a.Demand[d] = c.Demand[d]; a.Asked[d] = c.Demand[d] - c.Spare[d]; a.Per[d] = wide[d] > 0 ? cap[d] / wide[d] : 3; }
        foreach (var ((_, d), why) in a.Why) { a.Free[(int)d]++; if (why == MzBar.Open) a.Ready[(int)d]++; } for (int d = 0; d < Kinds; d++) a.Room[d] = a.Ready[d] * a.Per[d];
        a.Stranded = Runs(fronts, Empty).Where(r => Stuck(a, r)).Sum(r => r.Wide); if (!tell) return a;

        GD.Print($"People {c.Population:N0}, workers {c.LabourForce:N0}, {c.Unemployment * 100:0.0}% out of work; jobs {c.Jobs:N0}, {c.OpenJobs:N0} open; {c.InCommuters:N0} come in to work, {c.OutCommuters:N0} go out"); string[] skill = { "no diploma", "diploma", "degree" };
        for (int k = 0; k < 3; k++) GD.Print($"   {skill[k]}: {c.Workers[k]:N0} workers, {c.SkillJobless[k] * 100:0.0}% out of work; {c.Offered[k]:N0} posts, {c.Vacant[k] * 100:0.0}% open"); GD.Print($"   empty rooms: {a.HomeRooms:N0} people in homes, {a.WorkRooms:N0} jobs in workplaces; {a.Gone:N0} abandoned buildings; content {c.Rating:0}, trip to work {c.AvgCommute:0.0} min");
        GD.Print($"Plots at a street: {fronts.Count:N0}, of them {empty.Count:N0} zoned and empty, {a.Unzoned:N0} without a zone"); foreach (var g in fronts.Where(x => x.Zone != Zone.None && x.Zone != Zone.Civic).GroupBy(x => x.Zone).OrderBy(g => g.Key)) { int e = g.Count(x => x.B == null); GD.Print($"   {g.Key}: {g.Count():N0}, {e:N0} empty ({e * 100f / g.Count():0}%)"); }
        GD.Print("What the city wants, and the empty land for it (each reason is the first that stops it, in the order builders ask, whatever the city wants):");
        for (int d = 0; d < Kinds; d++)
        {
            var dev = (Dev)d; string unit = Lots.IsHomeDev(dev) ? "people" : "jobs"; var why = a.Why.Where(x => x.Key.Item2 == dev).GroupBy(x => x.Value).OrderBy(g => g.Key).Select(g => $"{g.Key} {g.Count():N0}");
            GD.Print($"   {Lots.DevName[d]}: bar {c.DemandBar[d]:+0.00;-0.00}, wants {c.Demand[d]:N0}, has {c.Supply[d]:N0}, {c.Spare[d]:N0} empty rooms fill first, builders are asked for {Math.Max(0, a.Asked[d]):N0} {unit}{(c.Capped[d] ? ", held back by a limit" : "")}{(Lots.IsHomeDev(dev) ? "" : $", staffed {c.Staffed[d] * 100:0}%")}");
            if (a.Free[d] > 0) GD.Print($"      {a.Free[d]:N0} empty plots allow it: {string.Join(", ", why)}. Ready ones hold about {a.Room[d]:N0} {unit} ({a.Per[d]:0.0} a plot){(a.Asked[d] > 3 ? $"; all that is asked for needs about {a.Asked[d] / a.Per[d]:N0} plots" : "")}"); else GD.Print("      no empty plot allows it");
        }
        // Why industry turns land down: is it only the price?
        foreach (var dev in new[] { Dev.ID, Dev.IM, Dev.IHT })
        {
            var no = a.Why.Where(x => x.Key.Item2 == dev && x.Value == MzBar.Spot).Select(x => x.Key.Item1).ToList(); if (no.Count == 0) continue; int at50 = 0, at30 = 0; float land = 0, freight = 0; foreach (var x in no) { int i = W.SimIndex(x.C.X, x.C.Y); float v = c.LandValue[i]; land += v; freight += x.St.E.FreightMin; c.LandValue[i] = Math.Min(v, 0.5f); if (c.MzAsk(dev, x).Score >= City.MzViable) at50++; c.LandValue[i] = Math.Min(v, 0.3f); if (c.MzAsk(dev, x).Score >= City.MzViable) at30++; c.LandValue[i] = v; }
            GD.Print($"   {Lots.DevName[(int)dev]} turns down {no.Count:N0} spots: land value {land / no.Count * 100:0} on average, trucks {freight / no.Count:0} min to the edge; {at50:N0} would do if land were worth 50, {at30:N0} at 30");
        }
        GD.Print("Why empty plots stay empty (the wanted kind that gets furthest):"); foreach (var g in empty.GroupBy(x => x.Zone).OrderByDescending(g => g.Count())) GD.Print($"   {g.Key}: {string.Join(", ", g.Select(x => Reason(c, a, x)).GroupBy(x => x).OrderByDescending(x => x.Count()).Select(x => $"{x.Key} {x.Count():N0}"))}");
        // Land that industry would take, but that is kept for something nobody asks for. For the player to decide; no repair touches it.
        int spare = 0; foreach (var x in empty) { if (IndustryZone(x.Zone) || City.HighRise(x.Zone) || Lots.ByZone[(int)x.Zone].Any(d => a.Asked[(int)d] > 3) || !NearIndustry(c, x.C)) continue; if (Try(new[] { x }, Zone.IndMed, () => c.MzAsk(Dev.IM, x) is { Bar: not PlotBar.NoDemand and not PlotBar.EmptyRooms } k && k.Score >= City.MzViable)) spare++; }
        GD.Print($"   {spare:N0} empty plots near industry have a zone of which nothing is wanted now, on land that light manufacturing would accept"); GD.Print($"   measured in {_w.Elapsed.TotalSeconds - t0:0.0} s"); return a;
    }
    static string Reason(City c, Audit a, ZoneCell x) { var l = Lots.ByZone[(int)x.Zone].Where(d => a.Asked[(int)d] > 3).Select(d => a.Why[(x, d)]).ToList(); if (l.Count == 0) return "nothing of it wanted"; return l.Max() switch { MzBar.Asleep => "outside the city centers", MzBar.NoPower => "no power", MzBar.Spot => "spot not good enough or land too dear", MzBar.Mix => "too much of one kind", MzBar.HoodFull => "neighborhood has enough", MzBar.Weak => "spot a little too weak", MzBar.NoFit => "no building fits", MzBar.Low => "nobody builds tall here", _ => "ready" }; }

    // ------------------------------------------------------------ rows of plots

    /// <summary>Plots side by side at one street with the same zone and nothing on them, with the free ones behind.</summary>
    sealed class Row { public Strip St; public int From, Wide; public Zone Zone; public List<ZoneCell> Front = new(), Cells = new(); public int Deep => Front.Min(f => { int r = 0; while (r < Strip.Rows && St.At(f.Col, r) is { B: null } x && x.Zone == Zone) r++; return r; }); }
    static List<Row> Runs(List<ZoneCell> fronts, Func<ZoneCell, bool> pick)
    {
        var l = new List<Row>(); Row r = null; foreach (var x in fronts)
        {
            if (!pick(x)) { r = null; continue; } if (r == null || r.St != x.St || r.Zone != x.Zone || r.From + r.Wide != x.Col) l.Add(r = new Row { St = x.St, From = x.Col, Zone = x.Zone }); r.Wide++; r.Front.Add(x);
            for (int d = 0; d < Strip.Rows && x.St.At(x.Col, d) is { B: null } q && q.Zone == x.Zone; d++) r.Cells.Add(q);
        }
        return l;
    }
    /// <summary>Nothing its zone allows can ever start here, whatever is wanted: the ground is too small, or the spot rules out every kind. A neighborhood that has enough for now does not count.</summary>
    static bool Stuck(Audit a, Row r) => !City.HighRise(r.Zone) && r.Zone != Zone.IndAgri && r.Front.All(x => Lots.ByZone[(int)x.Zone].All(d => a.Why[(x, d)] is MzBar.Spot or MzBar.NoFit));
    static bool NearIndustry(City c, Vector2 p) => c.MzNear(p, 260).Any(b => b.Civic == null && b.State == BuildState.Active && Industry(b.Dev));
    static T Try<T>(IEnumerable<ZoneCell> cells, Zone z, Func<T> ask) { var was = cells.Select(x => (x, x.Zone)).ToList(); foreach (var (x, _) in was) x.Zone = z; try { return ask(); } finally { foreach (var (x, o) in was) x.Zone = o; } }

    // ------------------------------------------------------------ repairs

    sealed record Fix(Row Run, Zone To, Dev For, float Top, float Adds);

    /// <summary>
    /// Two repairs, both only on empty plots, both only for kinds that the city asks for, that find staff, and that have too little usable land:
    /// rows on which nothing of their zone can ever start get a zone that their own street already has and that a building would really start on; and plots without a zone beside working industry become light industry.
    /// They cover at most half of what is missing, and never more than a neighborhood itself wants.
    /// </summary>
    List<Fix> Plan(City c, Audit a, int most)
    {
        var left = new float[Kinds]; var ok = new bool[Kinds]; GD.Print("Is there too little land?"); for (int d = 0; d < Kinds; d++)
        {
            if (a.Asked[d] <= 3) continue; bool home = Lots.IsHomeDev((Dev)d); float need = a.Asked[d] - a.Room[d]; bool staff = home || c.Staffed[d] >= LeastStaffed; ok[d] = need > 0 && staff; left[d] = Math.Max(0, need) * FillShare;
            GD.Print($"   {Lots.DevName[d]}: {(need <= 0 ? "no, ready plots hold all that is asked for" : !staff ? $"yes, {need:N0} short, but only {c.Staffed[d] * 100:0}% of its jobs find workers, so more land would not help now" : $"yes, {need:N0} short")}");
        }
        var fronts = Fronts(c); int limit = Math.Min(most, (int)(a.EmptyPlots * 0.08f)); var may = new List<Fix>(); int tried = 0;
        foreach (var r in Runs(fronts, Empty)) { if (!Stuck(a, r)) continue; tried++; Fix best = null; foreach (var z in Beside(c, r)) if (Ask(c, a, r, z, ok) is { } f && (best == null || f.Top > best.Top)) best = f; if (best != null) may.Add(best); }
        int bare = 0; foreach (var r in Runs(fronts, x => x.B == null && x.Zone == Zone.None)) { if (r.Wide < 3 || r.Deep < 3 || !NearIndustry(c, r.Front[r.Wide / 2].C)) continue; bare++; if (Ask(c, a, r, Zone.IndMed, ok) is { } f && Industry(f.For)) may.Add(f); }
        GD.Print($"Repairs: {tried:N0} rows are stranded ({a.Stranded:N0} plots), {bare:N0} rows without a zone lie beside industry; something would start on {may.Count:N0} of them. Limit {limit:N0} plots");
        var used = new Dictionary<(Hood, Dev), float>(); var plan = new List<Fix>(); int n = 0, full = 0; foreach (var f in may.OrderByDescending(f => f.Top).ThenBy(f => f.Run.St.E.Id).ThenBy(f => f.Run.St.Side).ThenBy(f => f.Run.From))
        {
            int d = (int)f.For; var h = f.Run.St.E.Hood; if (n + f.Run.Wide > limit || f.Adds > left[d]) { full++; continue; } if (h != null) { float u = used.GetValueOrDefault((h, f.For)); if (h.Want[d] - h.Supply[d] < u + f.Adds) { full++; continue; } used[(h, f.For)] = u + f.Adds; }
            left[d] -= f.Adds; n += f.Run.Wide; plan.Add(f);
        }
        if (full > 0) GD.Print($"   {full:N0} left alone, because the city, their neighborhood or the limit has enough with the others"); return plan;
    }
    /// <summary>Zones that the same street or the ones it meets already have here, without high-rises and farms. A repair never brings something new to a street.</summary>
    static IEnumerable<Zone> Beside(City c, Row r)
    {
        var l = new SortedSet<Zone>(); var mid = r.Front[r.Wide / 2].C; foreach (var e in r.St.E.A.Edges.Concat(r.St.E.B.Edges).Append(r.St.E).Distinct()) if (c.Zones.Strips.TryGetValue(e.Id, out var ss)) foreach (var s in ss) for (int i = 0; i < s.Cols; i++) if (s.At(i, 0) is { } x && x.Zone != r.Zone && x.Zone != Zone.None && x.Zone != Zone.Civic && x.Zone != Zone.IndAgri && !City.HighRise(x.Zone) && x.C.DistanceTo(mid) < 160) l.Add(x.Zone); return l;
    }
    /// <summary>What would start on a row if it had this zone, by the same questions builders ask. Null when nothing wanted would, or when homes and trucks would end up side by side.</summary>
    static Fix Ask(City c, Audit a, Row r, Zone z, bool[] ok)
    {
        var mid = r.Front[r.Wide / 2].C; float reach = 40 + r.Wide * W.Cell / 2; if (IndustryZone(z) && (!NearIndustry(c, mid) || c.MzNear(mid, reach).Any(b => b.IsHome && b.State != BuildState.Abandoned))) return null; if (HomeZone(z) && c.MzNear(mid, reach).Any(b => b.Civic == null && b.State != BuildState.Abandoned && b.Dev is Dev.ID or Dev.IM)) return null;
        return Try(r.Cells, z, () => { Fix best = null; foreach (var d in Lots.ByZone[(int)z]) { if (!ok[(int)d]) continue; var k = r.Front.Select(x => c.MzWhy(d, x) == MzBar.Open ? c.MzAsk(d, x) : default).Where(x => x.Bar == PlotBar.Open).ToList(); if (k.Count < r.Wide * OpenShare || k.Count == 0) continue; float top = k.Max(x => x.Top); if (best == null || top > best.Top) best = new(r, z, d, top, r.Wide * a.Per[(int)d]); } return best; });
    }
    void Tell(City c, List<Fix> plan)
    {
        if (plan.Count == 0) { GD.Print("   none is justified"); return; } GD.Print($"   {plan.Count:N0} rows, {plan.Sum(p => p.Run.Wide):N0} plots at a street, {plan.Sum(p => p.Run.Cells.Count):N0} with those behind, of {Fronts(c).Count:N0} at a street");
        foreach (var g in plan.GroupBy(p => (p.Run.Zone, p.To, p.For)).OrderByDescending(g => g.Count())) GD.Print($"   {(g.Key.Zone == Zone.None ? "no zone" : g.Key.Zone.ToString())} to {g.Key.To} for {Lots.DevName[(int)g.Key.For]}: {g.Count():N0} rows, {g.Sum(p => p.Run.Wide):N0} plots, room for about {g.Sum(p => p.Adds):N0}");
        foreach (var p in plan.OrderByDescending(p => p.Run.Wide).Take(12)) { var m = p.Run.Front[p.Run.Wide / 2].C; GD.Print($"      {p.Run.St.E.Name} at ({m.X:0}, {m.Y:0}), {p.Run.Wide} wide: {(p.Run.Zone == Zone.None ? "no zone" : p.Run.Zone.ToString())} to {p.To}"); }
    }
    static void Side(Audit a, Audit b)
    {
        GD.Print($"Before and after, both right after opening: people {a.People:N0} / {b.People:N0}, jobs {a.Jobs:N0} / {b.Jobs:N0}, out of work {a.Idle * 100:0.0}% / {b.Idle * 100:0.0}%, open jobs {a.Open:N0} / {b.Open:N0}, empty rooms at home {a.HomeRooms:N0} / {b.HomeRooms:N0} and at work {a.WorkRooms:N0} / {b.WorkRooms:N0}, abandoned {a.Gone:N0} / {b.Gone:N0}"); GD.Print($"   stranded plots {a.Stranded:N0} / {b.Stranded:N0}, empty zoned plots {a.EmptyPlots:N0} / {b.EmptyPlots:N0}, without a zone {a.Unzoned:N0} / {b.Unzoned:N0}");
        for (int d = 0; d < Kinds; d++) GD.Print($"   {Lots.DevName[d]}: asked for {Math.Max(0, a.Asked[d]):N0} / {Math.Max(0, b.Asked[d]):N0}, ready plots {a.Ready[d]:N0} / {b.Ready[d]:N0}, room on them {a.Room[d]:N0} / {b.Room[d]:N0}");
    }

    // ------------------------------------------------------------ growing side by side

    /// <summary>The same number of days for the city and for its copy, in memory only. Traffic runs on another thread, so two runs of one city differ a little too.</summary>
    void Compare(string file, string copy, int days)
    {
        double most = double.Parse(ShotRig.Arg("secs", "25"), System.Globalization.CultureInfo.InvariantCulture); var zones = new Dictionary<(int, int), Zone>(); (int, int) Key(ZoneCell x) => ((int)MathF.Round(x.C.X * 4), (int)MathF.Round(x.C.Y * 4)); var a = Grow(file, null); var b = Grow(copy, a.days); if (a.days != b.days) { Must(false, $"grew for {a.days} and {b.days} days, so they can't be compared; allow more with --secs"); return; }
        GD.Print($"After {a.days} days, the city / its copy: people {a.pop:N0} / {b.pop:N0}, jobs {a.jobs:N0} / {b.jobs:N0}, out of work {a.idle * 100:0.0}% / {b.idle * 100:0.0}%, open jobs {a.open:N0} / {b.open:N0}, empty rooms at home {a.homes:N0} / {b.homes:N0} and at work {a.work:N0} / {b.work:N0}, abandoned {a.gone:N0} / {b.gone:N0}, empty zoned plots {a.empty:N0} / {b.empty:N0}");
        for (int d = 0; d < Kinds; d++) GD.Print($"   {Lots.DevName[d]}: new buildings {a.n[d]:N0} / {b.n[d]:N0}, with room for {a.cap[d]:N0} / {b.cap[d]:N0}; wants {a.want[d]:N0} / {b.want[d]:N0}");
        GD.Print($"   {b.changed:N0} plots at a street have another zone in the copy, {b.built:N0} of them built on by now"); Must(b.changed > 0, "the copy differs from the city in its zones");

        (int days, int pop, int jobs, float idle, float open, float homes, float work, int gone, int empty, int[] n, int[] cap, float[] want, int changed, int built) Grow(string f, int? just)
        {
            var c = Open(f); var had = c.Buildings.Keys.ToHashSet(); var other = new List<Vector2>(); foreach (var x in Fronts(c)) { if (just == null) zones[Key(x)] = x.Zone; else if (x.B == null && zones.TryGetValue(Key(x), out var z) && z != x.Zone) other.Add(x.C); } int day = 0; double t = _w.Elapsed.TotalSeconds; GD.Print($"{c.Name}: {c.Population:N0} people, {c.Jobs:N0} jobs"); while (day < (just ?? days) && _w.Elapsed.TotalSeconds - t < (just == null ? most : most * 1.6)) { c.StepDay(); day++; }
            var n = new int[Kinds]; var cap = new int[Kinds]; foreach (var b in c.Buildings.Values) if (b.Civic == null && !had.Contains(b.Id)) { n[(int)b.Dev]++; cap[(int)b.Dev] += b.Capacity; } var live = c.Buildings.Values.Where(b => b.Civic == null && b.State == BuildState.Active).ToList(); GD.Print($"   {day} days in {_w.Elapsed.TotalSeconds - t:0} s");
            return (day, c.Population, c.Jobs, c.Unemployment, c.OpenJobs, live.Where(b => b.IsHome).Sum(b => (float)Math.Max(0, b.Capacity - b.Count)), live.Where(b => !b.IsHome).Sum(b => (float)Math.Max(0, b.Capacity - b.Count)), c.Buildings.Values.Count(b => b.State == BuildState.Abandoned), Fronts(c).Count(Empty), n, cap, (float[])c.Demand.Clone(), other.Count, other.Count(p => c.Zones.CellAt(p)?.B != null));
        }
    }
}

/// <summary>What stops one kind of building on one plot, leaving aside whether the city wants it. In the order builders ask.</summary>
public enum MzBar : byte { Asleep, NoPower, Spot, Mix, HoodFull, Weak, NoFit, Low, Open }

public sealed partial class City
{
    /// <summary>Test helpers of MesaZones: the questions of AskBuilders without the one about demand, so land can be judged by itself.</summary>
    public const float MzViable = Viable; public PlotKind MzAsk(Dev d, ZoneCell f) => AskBuilders(d, f, false); public IEnumerable<Building> MzNear(Vector2 p, float r) => BuildingsIn(new Rect2(p, Vector2.Zero).Grow(r));
    public MzBar MzWhy(Dev d, ZoneCell f)
    {
        if (Asleep(f.Zone, f.C)) return MzBar.Asleep; if (!HasPower(f.St.E.Comp)) return MzBar.NoPower; var h = f.St.E.Hood; var k = AskBuilders(d, f, false); if (k.Score < Viable) return MzBar.Spot; if (Lopsided(f.Zone, h, d)) return MzBar.Mix; if (h != null && h.Bar[(int)d] < HoodFull) return MzBar.HoodFull; if (k.Top <= StartScore) return MzBar.Weak; if (!Fitting(f, d)) return MzBar.NoFit;
        return f.Zone is Zone.ResTower or Zone.ComTower && Ceiling(h, out _) < Lots.Stages(f.Zone).min ? MzBar.Low : MzBar.Open;
    }
}
