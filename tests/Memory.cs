using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Meets people, lives some years, saves, loads, and checks that everybody and everything came back.</summary>
public partial class Memory : Node
{
    static int _bad; static void Check(string what, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {what} {more}"); }
    public override void _Ready()
    {
        var c = City.Founded(Difficulty.Relaxed, 4); c.Name = "Memory test"; c.CivicSize = BuildingFactory.CivicSize; c.NameMaker = Names.Make; for (int i = 0; i < c.Hf.H.Length; i++) c.Hf.H[i] = 12 + 2 * MathF.Sin(i % W.HN * 0.01f); c.Free = true; c.Prepare(); c.OpenBooks(); SimTest.StarterTown(c, 2600, 4096); SimTest.Civic(c, Look.GasPlant, new Vector2(2000, 4196)); SimTest.Civic(c, Look.WaterTower, new Vector2(2300, 4156)); SimTest.Civic(c, Look.WaterPump, new Vector2(2220, 4036)); SimTest.Civic(c, Look.ElementarySchool, new Vector2(3220, 3816)); SimTest.Civic(c, Look.HighSchool, new Vector2(3450, 4486)); c.Utilities();
        SimTest.ZoneRect(c, Zone.ResLow, 3120, 3626, 3700, 4076); SimTest.ZoneRect(c, Zone.ResMed, 2660, 3626, 3120, 3976); SimTest.ZoneRect(c, Zone.ComMed, 2660, 4036, 3300, 4156); SimTest.ZoneRect(c, Zone.IndMed, 2660, 4328, 3120, 4566);
        void Run(City q, int days) { for (int d = 0; d < days; d++) { q.StepDay(); if (d % 12 == 0) q.TrafficNow(); while (q.Current is { } l) q.Answer(l, 0); } }
        Run(c, 900); GD.Print($"town of {c.Population} after {c.Date:MMM yyyy}, limit {Settings.PeopleLimit} (automatic {Settings.PeopleAuto}, preset {Gfx.Preset})");
        var homes = c.Buildings.Values.Where(b => b.IsHome && b.Count > 0).ToList(); var r = new Random(3); var met = new List<(Known k, string name)>(); for (int i = 0; i < 40 && homes.Count > 0; i++) { var h = homes[r.Next(homes.Count)]; var p = People.Of(c, h, r.Next(h.Count)); var k = c.Meet(p); if (k != null && met.All(m => m.k != k)) met.Add((k, p.Name)); }
        Check("met people", met.Count > 30, $"{met.Count}"); Check("same person when asked again", met.All(m => People.Of(c, c.Buildings[m.k.P.Home], m.k.P.Index) == m.k.P)); met[0].k.Keep = true;
        var t0 = Time.GetTicksMsec(); Run(c, 2190); GD.Print($"six years on: {c.Date:MMM yyyy}, {c.Population} people, {(Time.GetTicksMsec() - t0) / 1000.0:0.0} s");
        Check("names never changed", met.All(m => m.k.P.Name == m.name)); Check("everyone here has a home", met.Where(m => m.k.Gone == "").All(m => c.Buildings.TryGetValue(m.k.P.Home, out var h) && h.IsHome)); Check("everyone with a job has a workplace", met.Where(m => m.k.P.Work != 0).All(m => c.Buildings.ContainsKey(m.k.P.Work))); Check("no two share a place", met.Where(m => m.k.Gone == "").GroupBy(m => (m.k.P.Home, m.k.P.Index)).All(g => g.Count() == 1));
        var lives = met.SelectMany(m => m.k.Life.Skip(1)).ToList(); GD.Print($"{lives.Count} things happened to {met.Count(m => m.k.Life.Count > 1)} of them; gone {met.Count(m => m.k.Gone != "")}, out of work {met.Count(m => m.k.P.Job == "Between jobs")}, city unemployment {c.Unemployment:P0}"); foreach (var m in met.OrderByDescending(m => m.k.Life.Count).Take(5)) { GD.Print($"  {m.k.P.Name}, {m.k.P.Age}, {m.k.P.Job}, earns {City.Usd(People.Pay(c, m.k.P))}: " + string.Join(" | ", m.k.Life.Select(x => new DateTime(2025, 1, 1).AddDays(x.day).ToString("MMM yyyy") + " " + x.text))); GD.Print("     " + People.Story(c, m.k.P)); }
        int hold = c.Friends.Count; Settings.People = 20; c.TrimFriends(Settings.PeopleLimit); Check("limit makes room, keeps the kept", c.Friends.Count == 20 && c.Friends.Contains(met[0].k), $"{hold} to {c.Friends.Count}"); Settings.People = 0;

        SaveGame.Save(c, "zz test").Wait(); string file = System.IO.Path.Combine(SaveGame.Dir, "zz test.city"); GD.Print($"saved {new System.IO.FileInfo(file).Length / 1048576.0:0.0} MB"); Check("listed", SaveGame.List().Any(x => x.File == file)); t0 = Time.GetTicksMsec(); var q = SaveGame.Load(file); q.CivicSize = BuildingFactory.CivicSize; q.NameMaker = Names.Make; GD.Print($"loaded in {(Time.GetTicksMsec() - t0) / 1000.0:0.0} s");
        void Same(string n, double a, double b, double tol = 0) => Check(n, Math.Abs(a - b) <= tol * Math.Max(1, Math.Abs(a)) + 1e-6, $"{a:0.###} / {b:0.###}");
        Same("money", c.Money, q.Money); Same("day", c.Day, q.Day); Same("people", c.Population, q.Population, 0.002); Same("jobs", c.Jobs, q.Jobs, 0.002); Same("buildings", c.Buildings.Count, q.Buildings.Count); Same("roads", c.Net.Edges.Count, q.Net.Edges.Count); Same("debt", c.Debt, q.Debt); Same("hoods", c.Hoods.Count, q.Hoods.Count); Same("rating", c.Rating, q.Rating, 0.02); Same("education", c.Education, q.Education, 0.01); Same("unemployment", c.Unemployment, q.Unemployment, 0.03); Same("wage", c.Wage[0], q.Wage[0], 0.01); Same("trees", c.Trees.Total, q.Trees.Total); Same("chapter", c.ChapterNo, q.ChapterNo);
        int Zoned(City x) => x.Zones.Strips.Values.SelectMany(s => s).SelectMany(s => s.Cells).Count(z => z != null && z.Zone != Zone.None); Same("zoned plots", Zoned(c), Zoned(q), 0.003); Same("friends", c.Friends.Count, q.Friends.Count); Check("friends are the same people in the same lives", c.Friends.Zip(q.Friends).All(z => z.First.P.Name == z.Second.P.Name && z.First.P.Home == z.Second.P.Home && z.First.P.Work == z.Second.P.Work && z.First.P.Avatar == z.Second.P.Avatar && z.First.Life.Count == z.Second.Life.Count && z.First.Keep == z.Second.Keep)); Check("found at home after loading", q.Friends.Where(k => k.Gone == "").All(k => People.Of(q, q.Buildings[k.P.Home], k.P.Index) == k.P));
        Run(c, 120); Run(q, 120); Same("people four months later", c.Population, q.Population, 0.06); Same("monthly balance later", c.Net_, q.Net_, 0.35); System.IO.File.Delete(file); GD.Print(_bad == 0 ? "ALL GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit();
    }
}