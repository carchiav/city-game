using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Exact type: plots zoned for one building type get that type and nothing else, in every zone; undo, saving, a new road, a new class of people and layouts keep the choice. --only ResLow,ComHigh for a few zones.</summary>
public partial class ExactType : Node3D
{
    int _bad; void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    public override void _Ready() { try { All(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "EXACT TYPE GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }
    const float X = 4096, Z = 4096;
    static City Town(bool center) { var c = Checks.Flat(); c.NameMaker = Names.Make; c.Free = true; for (int i = 0; i < 4; i++) SimTest.Road(c, RoadKind.Road, new Vector2(X - 260, Z + i * 104), new Vector2(X + 260, Z + i * 104)); foreach (float x in new[] { -260f, -87f, 87f, 260f }) for (int i = 0; i < 3; i++) SimTest.Road(c, RoadKind.Road, new Vector2(X + x, Z + i * 104), new Vector2(X + x, Z + i * 104 + 104)); if (center) c.Centers.Add(new(new Vector2(X, Z + 150), 480, CenterKind.Downtown, 1.6f)); return c; }
    static List<ZoneCell> Cells(City c) => c.Zones.CellsIn(new Rect2(X - 420, Z - 170, 840, 660)).ToList();
    static byte Id(Look l) => (byte)((int)l + 1);
    void All()
    {
        BuildingFactory.Init(); string some = ShotRig.Arg("only", ""); var rng = new Random(3); var clock = System.Diagnostics.Stopwatch.StartNew(); int kinds = Lots.CanAsk(Zone.ResLow).Length; GD.Print($"   the list of types takes {clock.ElapsedMilliseconds} ms");
        for (var z = Zone.ResLow; z < Zone.Count; z++)
        {
            if (z == Zone.Civic || some != "" && !some.Split(',').Contains(z.ToString())) continue; var c = Town(City.HighRise(z)); var asks = Lots.CanAsk(z); GD.Print($"   {z}: {string.Join(", ", asks.Select(People.Words))}"); Check($"{z}: there is something to choose", asks.Length > 0);
            foreach (var ask in asks)
            {
                foreach (var b in c.Buildings.Values.ToList()) c.QaRemove(b); var cells = Cells(c); c.PaintZone(cells, z, Id(ask)); int painted = cells.Count(q => q.Asked == ask); var devs = Lots.ByZone[(int)z].Where(d => Lots.Makes(z, d, ask)).ToArray(); var front = cells.Where(q => q.Row == 0).OrderBy(_ => rng.Next()).ToList(); for (int i = 0; i < c.Demand.Length; i++) c.Demand[i] = 90000;
                foreach (var q in front) if (q.B == null) c.QaBuild(q, devs[rng.Next(devs.Length)]); var got = c.Buildings.Values.Where(b => b.Civic == null).ToList(); int right = got.Count(b => b.Look == ask), taken = cells.Count(q => q.B != null);
                Check($"{z}: only {People.Words(ask)}", painted > cells.Count * 0.95f && right == got.Count && right >= 4, $"{right} of {got.Count}, {100 * taken / cells.Count}% of the plots, stages {(got.Count > 0 ? $"{got.Min(b => b.Spec.Stage)} to {got.Max(b => b.Spec.Stage)}" : "none")}");
            }
        }
        if (some != "") return; Keeps(); Grows();
    }
    void Keeps()
    {
        var c = Town(false); var cells = Cells(c); byte court = Id(Look.CottageCourt), duplex = Id(Look.Duplex); int n = c.PaintZone(cells, Zone.ResLow); Check("zoned without a type", n > 0 && cells.All(q => q.Only == 0)); c.Free = false; c.Money = 1e7; double was = c.Money; var left = cells.Where(q => q.C.X < X).ToList(); c.PaintZone(left, Zone.ResLow, court); Check("asking for a type later costs nothing", c.Money == was && left.All(q => q.Only == court)); c.Undo(); Check("undone", cells.All(q => q.Only == 0 && q.Zone == Zone.ResLow)); c.Free = true;
        c.PaintZone(left, Zone.ResLow, court); c.PaintZone(cells.Where(q => q.C.X >= X), Zone.ResLow, duplex); int courts = cells.Count(q => q.Only == court), duplexes = cells.Count(q => q.Only == duplex); var again = SaveGame.FromBytes(SaveGame.Bytes(c)); var l = Cells(again); Check("saved with the city", l.Count(q => q.Only == court) == courts && l.Count(q => q.Only == duplex) == duplexes, $"{courts} and {duplexes} plots");
        Check("a type the zone does not build is left out", c.PaintZone(cells.Take(3).ToList(), Zone.ResLow, Id(Look.OfficeTower)) > 0 && cells.Take(3).All(q => q.Only == 0)); c.PaintZone(cells.Take(3).ToList(), Zone.ResLow, court);
        SimTest.Road(c, RoadKind.Road, new Vector2(X - 170, Z), new Vector2(X - 170, Z + 104)); var now = Cells(c).Where(q => q.C.X < X - 100 && q.C.Y < Z + 104 && q.C.Y > Z && q.Zone == Zone.ResLow).ToList(); Check("a new road leaves the choice on the plots around", now.Count(q => q.Only == court) > now.Count * 0.9f, $"{now.Count(q => q.Only == court)} of {now.Count}");
        foreach (var q in Cells(c).Where(q => q.Row == 0)) if (q.B == null) c.QaBuild(q, Dev.R1); Check("two types side by side do not mix", c.Buildings.Values.All(b => b.Cells.All(q => q.Asked == b.Look)), $"{c.Buildings.Values.Count(b => b.Look == Look.CottageCourt)} courts, {c.Buildings.Values.Count(b => b.Look == Look.Duplex)} duplexes");
        c = Town(false); cells = Cells(c); c.PaintZone(cells, Zone.ResLow, Id(Look.CottageLow)); for (int i = 0; i < c.Demand.Length; i++) c.Demand[i] = 90000; foreach (var q in cells.Where(q => q.Row == 0)) if (q.B == null) c.QaBuild(q, Dev.R1); foreach (var b in c.Buildings.Values.ToList()) { b.State = BuildState.Active; b.Progress = 1; c.QaTrade(b, 1); } int up = c.Buildings.Values.Count(b => b.Dev == Dev.R2); Check("a wealthier crowd keeps the type", c.Buildings.Values.All(b => b.Look == Look.CottageLow), $"{up} of {c.Buildings.Count} moved up");
        var why = c.WhyEmpty(cells.FirstOrDefault(q => q.B == null && q.Row == 0)); if (why != null) GD.Print($"   an empty plot says: {why.What} {why.Help}");
    }
    /// <summary>The same with builders who choose for themselves, a few hundred tries each.</summary>
    void Grows()
    {
        var c = Town(false); var cells = Cells(c); c.PaintZone(cells.Where(q => q.C.X < X), Zone.ResMed, Id(Look.CottageCourt)); c.PaintZone(cells.Where(q => q.C.X >= X), Zone.ResMed); c.Boost = true; c.QaPower(); for (int k = 0; k < 900; k++) { for (int i = 0; i < c.Demand.Length; i++) c.Demand[i] = 90000; c.QaTry((Dev)(k % 3)); } var asked = c.Buildings.Values.Where(b => b.Center.X < X - 10).ToList(); var free = c.Buildings.Values.Where(b => b.Center.X > X + 10).ToList();
        Check("builders on their own: only courts where asked, a mix beside it", asked.Count > 5 && asked.All(b => b.Look == Look.CottageCourt) && free.Select(b => b.Look).Distinct().Count() > 2, $"{asked.Count} courts; beside it {string.Join(", ", free.GroupBy(b => b.Look).Select(g => $"{g.Count()} {People.Words(g.Key)}"))}");
    }
}

public sealed partial class City
{
    internal void QaServe() { UpdateServices(); UpdateLand(); }
    internal void QaRemove(Building b) => Unregister(b);
    internal bool QaBuild(ZoneCell q, Dev d) { int s0 = q.Asked is { } a ? Lots.LeastStage(q.Zone, a) : Lots.Stages(q.Zone).min; return GrowAt(q, d, q.Zone, s0, 0.7f); }
    internal void QaTrade(Building b, int way) { for (int i = 0; i < DemandBar.Length; i++) DemandBar[i] = 1; foreach (var h in Hoods) for (int i = 0; i < h.Bar.Length; i++) h.Bar[i] = 1; for (int i = 0; i < LandValue.Length; i++) LandValue[i] = 0.8f; Trade(b, way); }
    internal void QaPower() { for (int i = 0; i < LandValue.Length; i++) LandValue[i] = 0.5f; }
    internal void QaTry(Dev d) { foreach (var e in Net.Edges.Values) _ratio[e.Comp] = (9, 9); RefreshFree(); TryGrow(d); }
}