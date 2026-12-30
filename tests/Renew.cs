using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Brings the demo city up to a new version of the game (--city file --name "Harbor Mesa" --days 12): opens it, lets it live with the new rules for some days, tidies its transit and saves it. Run this for every version that is installed.</summary>
public partial class Renew : Node3D
{
    public override void _Ready() { try { All(); } catch (Exception e) { GD.Print("BAD  stopped: " + e); } GetTree().Quit(); }
    /// <summary>Where three highway lanes shrink to one all at once (the interchanges of older versions), the last piece of highway becomes a narrow one: 3, 2, 1.</summary>
    static void Gentle(City c)
    {
        foreach (var n in c.Net.Nodes.Values.Where(n => n.Legs.Length == 2 && n.Legs.All(l => l.E.T.Merges && l.E.T.OneWay)).ToList())
        {
            var big = n.Edges.FirstOrDefault(e => e.T.Fwd > 2); if (big == null || n.Edges.Min(e => e.T.Fwd) > 1) continue; var far = big.Other(n); if (big.Length < 110) { GD.Print($"   three lanes to one at {n.P.X:0},{n.P.Y:0}: too short, {big.Length:0} m"); continue; }
            GD.Print($"   three lanes to one at {n.P.X:0},{n.P.Y:0}: {big.Length:0} m become a narrow highway, up to a place with {far.Edges.Count} roads"); bool free = c.Free; c.Free = true; if (!c.UpgradeRoad(big, RoadType.Of(RoadKind.HighwayNarrow), false, out string why)) GD.Print("   BAD  " + why); c.Free = free;
        }
    }
    /// <summary>Where four or more small police stations crowd a center, one headquarters takes their place (--police 1). Only for the demo cities: nobody's own buildings are taken away. The land goes back to what the neighbors are.</summary>
    static void Headquarters(City c)
    {
        float Crime() { double s = 0, n = 0; foreach (var b in c.Buildings.Values) if (b.IsHome) { s += (double)c.Crime[W.SimIndex(b.Center.X, b.Center.Y)] * b.Count; n += b.Count; } return n > 0 ? (float)(s / n * 100) : 0; }
        void Days(int n) { for (int i = 0; i < n; i++) c.StepDay(); } List<Building> Posts() => c.Buildings.Values.Where(b => b.Look == Look.PolicePost && b.State == BuildState.Active).ToList(); Days(4); float was = Crime(); int gone = 0, put = 0; GD.Print($"   police: {Posts().Count} small stations, {c.Buildings.Values.Count(b => b.Look == Look.PoliceStation)} full ones, crime {was:0.0} of 100"); bool free = c.Free; c.Free = true;
        for (int round = 0; round < 12; round++)
        {
            var posts = Posts(); var best = posts.Select(b => posts.Where(o => o.Center.DistanceTo(b.Center) < 850).ToList()).OrderByDescending(l => l.Count).FirstOrDefault(); if (best == null || best.Count < 4) break; var mid = best.Aggregate(Vector2.Zero, (a, b) => a + b.Center) / best.Count; City.Placement at = null; int least = 9;
            for (int r = 0; r < 16 && (at == null || r < 6); r++) for (int k = 0; k < 14; k++) { var pl = c.PlanCivic(CivicDef.Of(Look.PoliceHQ), mid + Curve2.Unit(k * MathF.Tau / 14 + r * 0.3f) * r * 22); if (pl.Error == null && pl.Lost < least && !c.BuildingsIn(Poly.Bounds(pl.Quad)).Any(b => b.IsHome && b.Count > 260 || b.Look is Look.OfficeTower or Look.ApartmentTower)) { least = pl.Lost; at = pl; } }
            if (at == null || c.PlaceCivic(at) is not { } hq) { GD.Print($"   no room for a headquarters near ({mid.X:0},{mid.Y:0})"); break; } put++; c.FinishAll();
            foreach (var b in best) { var g = b.Ground; var zone = c.BuildingsIn(Poly.Bounds(g).Grow(30)).Where(o => o.Civic == null && o.Zone is not Zone.None and not Zone.Civic).GroupBy(o => o.Zone).OrderByDescending(q => q.Count()).Select(q => q.Key).FirstOrDefault(); c.Bulldoze(b); gone++; if (zone == Zone.None) continue; var cells = c.Zones.Strips.Values.SelectMany(q => q).SelectMany(x => x.Cells).Where(x => x != null && x.B == null && Poly.Contains(g, x.C)).ToList(); if (cells.Count > 0) c.PaintZone(cells, zone); }
            GD.Print($"   police headquarters at ({hq.Center.X:0},{hq.Center.Y:0}) for {best.Count} small stations, {least} buildings bought");
        }
        c.Free = free; Days(12); GD.Print($"{(put == 0 || Crime() <= was + 0.5f ? "ok  " : "BAD ")} police: {put} headquarters instead of {gone} small stations, {Posts().Count} left; crime {was:0.0} before, {Crime():0.0} now");
    }
    void All()
    {
        string file = ShotRig.Arg("city"), name = ShotRig.Arg("name", "Harbor Mesa"); var c = SaveGame.Load(file); if (ShotRig.Arg("knit") == "1") { int had = c.Net.Edges.Count; c = c.Knit(); GD.Print($"   pieces of road {had:N0} to {c.Net.Edges.Count:N0}"); } c.Name = name; c.CivicSize = BuildingFactory.CivicSize; c.NameMaker = Names.Make; float hour = c.Hour; double money = c.Money, ev = c.NextEvent; c.NextEvent = 1e9; int was = c.Population; var said = c.MyLines.ToDictionary(l => l, l => l.Name); Gentle(c); Square.Ramps(c); GD.Print($"   lots moved off bends: {c.ClearCorners()}"); if (ShotRig.Arg("police") == "1") Headquarters(c); GD.Print($"   merge lanes changed to the rules of today: {c.RuleLanes()}"); GD.Print($"   ground lowered under junctions: {UnderJunctions.Clear(c.Hf, c.Net.Nodes.Values, 0, 0, W.HN - 1, W.HN - 1)} spots"); for (int i = 0; i < 5; i++) c.TrafficNow();
        string Transit() { var l = c.Lines; return $"{l.Count} lines, {l.Sum(x => x.Vehicles)} vehicles, {l.Sum(x => x.Riders):0} riders, {c.Traffic.BusShare + c.Traffic.RailShare:P1} of trips, fullest {(l.Count > 0 ? l.Max(x => c.CrowdOn(x).full) : 0):P0}, trouble: {string.Join(", ", c.MyLines.Where(x => x.Trouble != null).Select(x => x.Name + " " + x.Trouble))}"; }
        GD.Print($"before: {was:N0} people, {Transit()}");
        // Bus lines that hardly anybody takes only cost money.
        foreach (var l in c.MyLines.Where(l => l.Kind == TransitKind.Bus && l.Runs is { Riders: < 110 }).ToList()) { GD.Print($"   gone: {l.Name}, {l.Runs.Riders:0} riders a day"); c.DropLine(l); } foreach (var l in c.MyLines.Where(l => l.Trouble != null && !l.Paused && ShotRig.Arg("clean") == "1").ToList()) { GD.Print($"   gone: {l.Name}, {l.Trouble}"); c.DropLine(l); } c.LineChanged(); int days = int.Parse(ShotRig.Arg("days", "12")); var sw = System.Diagnostics.Stopwatch.StartNew(); for (int d = 0; d < days && sw.Elapsed.TotalSeconds < 50; d++) { c.StepDay(); if (d % 2 == 1) c.TrafficNow(); }
        for (int g = 0; g < 400 && days > 0 && MathF.Abs(c.Hour - hour) > 0.6f; g++) c.StepDay(); c.TrafficNow(); c.Money = Math.Max(c.Money, money); c.NextEvent = Math.Max(c.Day + 30, ev); GD.Print($"after: {c.Population:N0} people, {Transit()}; {c.Hour:0.0} o'clock, ${c.Money / 1e6:0} million"); foreach (var l in c.MyLines) GD.Print($"   {l.Kind} {l.Name}: {l.Runs?.Vehicles} vehicles, {l.Runs?.Riders:0} riders, {(l.Runs == null ? 0 : c.CrowdOn(l.Runs).full):P0} full");
        SaveGame.Save(c, name).Wait(); var q = SaveGame.Load(System.IO.Path.Combine(SaveGame.Dir, name + ".city")); q.UpdateLines(); GD.Print($"{(Math.Abs(q.Population - c.Population) <= c.Population / 1000 && q.MyLines.Count == c.MyLines.Count && q.MyLines.All(l => l.Trouble == null) ? "ok   saved and opens again" : "BAD  not the same after opening")}: {q.Population:N0} people, {q.MyLines.Count} lines, {System.IO.Path.Combine(SaveGame.Dir, name + ".city")}");
    }
}