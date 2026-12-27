using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>--city file --name x --share 0.6 --days 60: brings homes and workplaces of a demo city into balance. The worst staffed workplaces make room for homes where homes would do well, then the city grows on by itself. --share 0 only lets it grow.</summary>
public partial class Even : Node3D
{
    public override void _Ready() { try { All(); } catch (Exception e) { GD.Print("BAD  stopped: " + e); } GetTree().Quit(); }
    readonly Random _r = new(4);
    /// <summary>Power, water and landfills keep ahead of the city; new ones go near those that stand.</summary>
    internal void Supply(City c)
    {
        int n = 0; bool Add(Look k) { var like = c.Buildings.Values.Where(b => b.Civic?.Look == k).ToList(); if (like.Count == 0) return false; for (int i = 0; i < 500; i++) { var b = like[_r.Next(like.Count)]; float far = 80 + i * 2.5f; var pl = c.PlanCivic(CivicDef.Of(k), b.Center + new Vector2(_r.NextSingle() - 0.5f, _r.NextSingle() - 0.5f) * 2 * far); if (pl.Error != null || pl.Lost > (i < 350 ? 0 : 4) || c.PlaceCivic(pl) == null) continue; n++; c.FinishAll(); return true; } return false; }
        for (float g = c.PowerMade; g < c.PowerUsed * 1.15f + 20; g += 85) if (!Add(Look.GasPlant)) break; for (float g = c.WaterMade; g < c.WaterUsed * 1.15f + 20; g += 60) if (!Add(Look.WaterPump)) break; for (float g = c.GarbageCap; g < c.GarbageMade * 1.1f; g += 90) if (!Add(Look.Incinerator)) break; if (n > 0) { GD.Print($"  {n} more plants and pumps, power {c.PowerUsed:0} of {c.PowerMade:0}"); c.StepDay(); }
    }
    static void Mood(City c) => GD.Print($"  content {c.Rating:0}; crime {c.AvgCrime:0.00}, air {c.AvgAir:0.00}, trip {c.AvgCommute:0.0} min, roads {c.RoadState:0.00}, tax {c.Tax.Average():0.0}, education {c.Education:0}, wages {c.WageAvg:0.00}, school {c.EnrollmentRate(0):0.00} {c.EnrollmentRate(1):0.00}, homes like it {c.Buildings.Values.Where(b => b.IsHome).Sum(b => b.Desirability * b.Count) / Math.Max(1, c.Population):0.00}; needs {string.Join(", ", Enumerable.Range(0, 7).Select(k => $"{(NeedKind)k} {c.Hoods.Where(h => h.Need[k] > 0.22f).Sum(h => h.People) * 100 / Math.Max(1, c.Population):0}%"))}");
    /// <summary>What a good mayor adds as the city grows: a school, a post, a clinic or a park where a neighborhood lacks one.</summary>
    internal static int Care(City c)
    {
        int n = 0; foreach (var h in c.Hoods.ToArray()) for (int k = 0; k < 6; k++)
        {
            if (h.Need[k] < 0.22f || h.People < 150) continue; bool town = c.Centers.Any(q => q.P.DistanceTo(h.Center) < q.R * 1.7f); var look = (NeedKind)k switch { NeedKind.Fire => Look.FireHouse, NeedKind.Police => town && c.Buildings.Values.Count(b => b.Look == Look.PolicePost && b.Center.DistanceTo(h.Center) < 800) > 1 ? Look.PoliceHQ : Look.PolicePost, NeedKind.Health => town ? Look.HealthCenter : Look.Clinic, NeedKind.School => town ? Look.CitySchool : Look.ElementarySchool, NeedKind.HighSchool => Look.CityHighSchool, _ => town ? Look.Plaza : Look.SmallPark };
            City.Placement best = null; int least = 6; for (int r = 0; r < 10 && least > 0; r++) for (int a = 0; a < 8; a++) { var pl = c.PlanCivic(CivicDef.Of(look), h.Center + Curve2.Unit(a * MathF.PI / 4 + r * 0.4f) * r * 24); if (pl.Error == null && pl.Lost < least) { least = pl.Lost; best = pl; } if (r == 0) break; } if (best != null && c.PlaceCivic(best) != null) n++;
        }
        c.FinishAll(); return n;
    }
    void All()
    {
        var c = SaveGame.Load(ShotRig.Arg("city")); c.CivicSize = BuildingFactory.CivicSize; c.NameMaker = Names.Make; bool free = c.Free; double money = c.Money, ev = c.NextEvent; c.Free = true; c.NextEvent = 1e9; var w = System.Diagnostics.Stopwatch.StartNew(); float share = float.Parse(ShotRig.Arg("share", "0.6"), System.Globalization.CultureInfo.InvariantCulture); int days = int.Parse(ShotRig.Arg("days", "60")); double secs = double.Parse(ShotRig.Arg("secs", "400")); c.TrafficNow();
        void Say(string s) => GD.Print($"{s}: {c.Population:N0} people, {c.Jobs:N0} jobs, open {c.OpenJobs:0}, out of work {c.Unemployment:P1}, {c.Buildings.Count:N0} buildings, {c.Buildings.Values.Count(b => b.State == BuildState.Abandoned)} empty, demand homes {c.Demand[0]:0} {c.Demand[1]:0} {c.Demand[2]:0}, work {string.Join(" ", c.Demand.Skip(3).Select(d => d.ToString("0")))}, {w.Elapsed.TotalSeconds:0} s");
        Say("before"); Mood(c); Supply(c); if (share > 0)
        {
            float go = Math.Max(0, c.OpenJobs - c.Jobs * 0.1f) * share, gone = 0; int n = 0, bad = 0; var to = new Dictionary<Zone, List<ZoneCell>>(); foreach (var b in c.Buildings.Values.Where(b => b.State == BuildState.Abandoned).ToArray()) c.TearDown(b);
            foreach (var b in c.Buildings.Values.Where(b => b.Civic == null && !b.IsHome && !b.Fixed && b.State == BuildState.Active && b.Edge != null && b.Zone != Zone.ComTower && !b.Edge.T.Fast).OrderBy(b => b.Occupancy * (c.HoodOf(b)?.Staffed[(int)b.Dev] ?? 1) + (b.Id * 7919 % 100) / 500f + (b.Dev <= Dev.CS3 ? 0.12f : 0)).ToArray())
            {
                if (gone >= go) break; if (c.Score(Dev.R2, b.Center, b.Edge) < 0.40f) { bad++; continue; } float near = c.Centers.Count == 0 ? 9 : c.Centers.Min(q => q.P.DistanceTo(b.Center) / q.R); var z = ShotRig.Arg("low") == "1" ? near < 1.6f ? Zone.ResMed : Zone.ResLow : near < 2.2f || b.Edge.T.Rank >= 2 ? Zone.ResHigh : Zone.ResMed; if (!to.TryGetValue(z, out var l)) to[z] = l = new(); l.AddRange(b.Cells.ToArray()); gone += b.Count; n++; c.TearDown(b);
            }
            foreach (var (z, l) in to) c.PaintZone(l.Where(q => q.St.At(q.Col, q.Row) == q).ToList(), z); GD.Print($"  {n} workplaces with {gone:0} jobs make room for homes, {bad} stand where nobody wants to live"); Say("cleared");
        }
        int d = 0; for (; d < days && w.Elapsed.TotalSeconds < secs; d++) { c.StepDay(); if (d % 4 == 3) c.TrafficNow(); if (d % 12 == 11) c.FinishAll(); if (d % 10 == 3) { Supply(c); int n = Care(c); if (n > 0) GD.Print($"  {n} more schools, posts, clinics and parks"); Mood(c); } if (d % 20 == 19) Say($"day {d + 1}"); while (c.Current is { } mail) c.Answer(mail, 0); } Supply(c); c.TrafficNow(); Say($"after {d} days"); Mood(c); GD.Print($"  power {c.PowerUsed:0} of {c.PowerMade:0}, water {c.WaterUsed:0} of {c.WaterMade:0}, trash {c.GarbageMade:0} of {c.GarbageCap:0}, hauled {c.Hauled:0}; money {c.Net_:0} a month; walk {c.Traffic.WalkShare:P0}, bus {c.Traffic.BusShare:P0}, rail {c.Traffic.RailShare:P0}, car {c.Traffic.CarShare:P0}");
        c.Free = free; c.Money = money; c.NextEvent = ev; string name = ShotRig.Arg("name", c.Name); if (ShotRig.Arg("title") is { Length: > 0 } t) c.Name = t; SaveGame.Save(c, name).Wait(); GD.Print($"saved {name}");
    }
}