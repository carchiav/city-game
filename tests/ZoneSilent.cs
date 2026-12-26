using System;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Zoning where nothing can grow must be explained by itself, and zoning where something grows must not. --city file: zones empty plots of a saved city through the zoning tool, in memory only.</summary>
public partial class ZoneSilent : Node
{
    int _bad; void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    public override void _Ready() { try { All(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "ZONES EXPLAINED" : $"{_bad} PROBLEMS"); GetTree().Quit(); }
    void All()
    {
        BuildingFactory.Init(); var c = SaveGame.Load(ShotRig.Arg("city")); c.CivicSize = BuildingFactory.CivicSize; c.NameMaker = Names.Make;
        // Zoned plots that have stayed empty, a street at a time, of the kinds that are most often empty.
        var streets = c.Zones.Strips.Values.SelectMany(q => q).Where(s => s != null && s.E.T.Zonable && s.E.Name != null).ToList();
        var rows = streets.Select(s => (s, l: s.Cells.Where(x => x != null && x.B == null && x.Zone is not (Zone.None or Zone.Civic) && s.At(x.Col, 0) == x).ToList())).Where(x => x.l.Count >= 4).OrderByDescending(x => x.l.Count).ToList(); GD.Print($"   {rows.Count} streets with 4 or more empty zoned plots");
        int told = 0, silent = 0, grew = 0; var said = new System.Collections.Generic.List<string>(); c.Newsflash += n => { if (n.Text.StartsWith("Nothing has been built")) said.Add(n.Text); };
        var pick = rows.GroupBy(x => (x.l[0].Zone, x.s.E.Name)).Select(g => g.First()).GroupBy(x => x.l[0].Zone).SelectMany(g => g.Take(2)).Take(10).Select(x => (x.s, z: x.l[0].Zone, at: x.l.Where(q => q.Zone == x.l[0].Zone).Select(q => q.C).ToList())).ToList();
        foreach (var (s, z, at) in pick) c.WatchZone(at.Select(q => c.Zones.CellAt(q)), z, Hud.ZoneInfo.First(i => i.z == z).name.ToLowerInvariant()); var watch = System.Diagnostics.Stopwatch.StartNew(); int days = 0; for (; days < City.ZoneWait + pick.Count + 1 && watch.Elapsed.TotalSeconds < 55; days++) c.StepDay();
        foreach (var (s, z, at) in pick)
        {
            string name = Hud.ZoneInfo.First(i => i.z == z).name.ToLowerInvariant(), got = said.FirstOrDefault(t => t.Contains($"the plots you zoned for {name} on {s.E.Name}.")); var now = at.Select(q => c.Zones.CellAt(q)).Where(q => q != null && q.Zone == z).ToList(); bool built = now.Any(q => q.B != null), may = now.Any(q => c.WhyEmpty(q)?.Open == true);
            GD.Print($"   {z} on {s.E.Name}: {at.Count} plots, {(built ? "something was built" : may ? "could still start" : "nothing")}: {got ?? "no message"}"); if (built) grew++; if (got != null) told++; else if (!built && !may) silent++;
        }
        GD.Print($"   {days} days in {watch.Elapsed.TotalSeconds:0} s"); Check("enough days went by", days > City.ZoneWait + pick.Count);
        Check("an area that stays empty is explained", told > 0 && silent == 0, $"{told} explained, {silent} silent, {grew} built");
    }
}