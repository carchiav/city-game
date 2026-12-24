using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Watches the neighborhoods of a growing town and of a very big city: does every street belong to one, are they connected, sensibly sized and steady, and do they notice what is missing?</summary>
public partial class HoodTest : Node
{
    int _bad; void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    static int Loose(City c) => c.Hoods.Count(h => { var left = new HashSet<RoadEdge>(h.Edges); if (left.Count == 0) return true; var q = new Stack<RoadEdge>(); var f = left.First(); left.Remove(f); q.Push(f); while (q.Count > 0) { var e = q.Pop(); foreach (var n in new[] { e.A, e.B }) foreach (var x in n.Edges) if (left.Remove(x)) q.Push(x); } return left.Count > 0; });
    static float Act(Hood h) => h.People + h.Jobs; static string Sizes(City c) { var l = c.Hoods.Select(Act).OrderBy(x => x).ToList(); return $"{l.Count} neighborhoods of {l[0]:0} to {l[^1]:0} people and jobs, half of them over {l[l.Count / 2]:0} (wish {c.HoodWish:0})"; }
    void Sane(City c, string n) { Check($"{n}: every street belongs to one", c.Net.Edges.Values.All(e => e.T.Fast || e.Hood != null && c.Hoods.Contains(e.Hood) && e.Hood.Edges.Contains(e)), Sizes(c)); Check($"{n}: each is one connected piece", Loose(c) == 0, $"{Loose(c)} are not"); var big = c.Hoods.Where(h => Act(h) > c.HoodWish * 2.4f).ToList(); Check($"{n}: none is far too big", big.Count <= Math.Max(1, c.Hoods.Count / 20), $"{big.Count} over {c.HoodWish * 2.4f:0}, widest {c.Hoods.Max(h => h.Span):0} m"); }
    public override void _Ready() { try { All(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "NEIGHBORHOODS GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }
    void All()
    {
        var sw = System.Diagnostics.Stopwatch.StartNew(); if (ShotRig.Arg("only") != "big")
        {
            var c = City.Founded(Difficulty.Relaxed, 4); c.Free = true; c.CivicSize = l => (4, 4); c.NameMaker = Names.Make; c.ChapterDay = 1; for (int i = 0; i < c.Hf.H.Length; i++) c.Hf.H[i] = 14; c.Prepare(); const float ox = 3000, oz = 4096; SimTest.StarterTown(c, ox, oz); SimTest.ZoneRect(c, Zone.ResLow, ox + 64, oz - 448, ox + 960, oz - 120); SimTest.ZoneRect(c, Zone.ComLow, ox + 64, oz - 60, ox + 960, oz + 60); SimTest.ZoneRect(c, Zone.ResMed, ox + 64, oz + 64, ox + 960, oz + 228); SimTest.ZoneRect(c, Zone.IndMed, ox + 64, oz + 230, ox + 960, oz + 460);
            SimTest.Civic(c, Look.GasPlant, new Vector2(2000, oz + 120)); SimTest.Civic(c, Look.WaterPump, new Vector2(2600, oz - 60)); SimTest.Civic(c, Look.WaterTower, new Vector2(2400, oz + 60)); c.Utilities(); int days = int.Parse(ShotRig.Arg("days", "720")), was = c.HoodVersion; for (int d = 0; d < days; d++) { c.StepDay(); c.TrafficDone(); if (d % 180 == 179) { GD.Print($"day {d + 1}: {c.Population:N0} people, {Sizes(c)}, {c.HoodVersion - was} border changes in half a year"); was = c.HoodVersion; } }
            Sane(c, "town"); Check("borders settle down", c.HoodVersion - was < 40, $"{sw.Elapsed.TotalSeconds:0} s"); foreach (var h in c.Hoods.OrderByDescending(Act).Take(5)) GD.Print($"   {h.Name}: {h.People:0} people, {h.Jobs:0} jobs, needs {string.Join(", ", c.NeedsShown(h).Select(k => $"{City.NeedName[(int)k]} {h.Need[(int)k]:0.00}"))}; builds to stage {c.Ceiling(h, out string why)} {why}");
            // A fire station and a park take their icons away again.
            var worst = c.Hoods.Where(h => Act(h) > 150).OrderByDescending(h => h.Need[(int)NeedKind.Fire]).First(); float before = worst.Need[(int)NeedKind.Fire]; Check("no fire station shows", before > City.ShowNeed, $"{before:0.00}"); var e = worst.Edges.OrderByDescending(x => x.Length).First(); var site = SimTest.Civic(c, Look.FireStation, e.C.At(e.Length / 2) + e.C.Right(e.Length / 2) * 30); Check("a fire station can be placed", site != null, ""); for (int d = 0; d < 40; d++) { c.StepDay(); c.TrafficDone(); } var now = c.HoodAtSpot(e.C.At(e.Length / 2)); Check("and then the icon goes", now != null && now.Seen[(int)NeedKind.Fire] == 0, $"{before:0.00} to {now?.Need[(int)NeedKind.Fire]:0.00}");
            var l = c.Border(now); Check("borders can be drawn", l.Count > 0 && l.All(x => x.Length > 3), $"{l.Count} lines, {l.Sum(x => x.Length)} points");
        }
        string f = System.IO.Path.Combine(ProjectSettings.GlobalizePath("user://saves"), "zz mega.city"); if (ShotRig.Arg("only") != "small" && System.IO.File.Exists(f))
        {
            sw.Restart(); var c = SaveGame.Load(f); GD.Print($"big city opened in {sw.Elapsed.TotalSeconds:0.0} s, {c.Population:N0} people"); Sane(c, "big city"); int v = c.HoodVersion; var ms = new List<double>(); for (int d = 0; d < 30; d++) { sw.Restart(); c.StepDay(); ms.Add(sw.Elapsed.TotalMilliseconds); c.TrafficDone(); } ms.Sort(); Sane(c, "a month later"); GD.Print($"{c.HoodVersion - v} border changes, a day takes {ms[ms.Count / 2]:0} ms, worst {ms[^1]:0}"); sw.Restart(); c.HoodMap(); double t0 = sw.Elapsed.TotalMilliseconds; sw.Restart(); foreach (var h in c.Hoods) c.Border(h); GD.Print($"map {t0:0.0} ms, all borders {sw.Elapsed.TotalMilliseconds:0.0} ms"); foreach (var g in c.Hoods.SelectMany(c.NeedsShown).GroupBy(x => x).OrderByDescending(x => x.Count())) GD.Print($"   {City.NeedName[(int)g.Key]}: {g.Count()} of {c.Hoods.Count}"); GD.Print($"   tallest allowed: {string.Join(" ", c.Hoods.GroupBy(h => c.Ceiling(h, out _)).OrderBy(x => x.Key).Select(x => $"{x.Key}:{x.Count()}"))}, crashes a year {c.CrashesYear:0}");
        }
    }
}
