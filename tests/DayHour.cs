using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>
/// The road panel: do the 24 hours of a day add up to the vehicles a day, and does it say what it should? --city file, --hour 17, --out folder (a picture, with a window).
/// </summary>
public partial class DayHour : Node3D
{
    Game _g; int _bad; SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    public override async void _Ready() { try { await All(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad > 0 ? $"{_bad} PROBLEMS" : "DAY AND HOUR GOOD"); GetTree().Quit(); }
    void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    static IEnumerable<Node> Every(Node n) { foreach (var c in n.GetChildren()) { yield return c; foreach (var d in Every(c)) yield return d; } }
    async Task<List<string>> Panel(RoadEdge e) { _g.Select(null, e); for (int i = 0; i < 40; i++) await Frame(); return Every(_g.Hud).OfType<Label>().Where(l => l.IsVisibleInTree() && l.Text != "").Select(l => l.Text).ToList(); }
    static string After(List<string> l, string name) { int i = l.IndexOf(name); return i >= 0 && i + 1 < l.Count ? l[i + 1] : null; }
    async Task All()
    {
        string file = ShotRig.Arg("city"); Game.TestCity = () => SaveGame.Load(file); _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); var c = _g.City; while (c.Current is { } m) c.Answer(m, 0); c.SetHour(float.Parse(ShotRig.Arg("hour", "17"))); for (int i = 0; i < 4000 && !c.Counted; i++) await Frame(); c.Paused = true;
        var roads = c.Net.Edges.Values.Where(e => !e.T.IsPath && e.TotalCars > 20).ToList(); double off = 0, most = 0, least = 1; RoadEdge worst = null; var peaks = new List<double>();
        foreach (var e in roads) { double day = Junctions.Daily(e.TotalCars), sum = 0, top = 0; for (int h = 0; h < 24; h++) { double x = Junctions.Hourly(e, h + 0.5f); sum += x; top = Math.Max(top, x); } double d = Math.Abs(sum / day - 1); if (d > off) (off, worst) = (d, e); peaks.Add(top / day); most = Math.Max(most, top / day); least = Math.Min(least, top / day); }
        peaks.Sort(); Check("24 hours make a day on every road", roads.Count > 0 && off < 0.02, $"{roads.Count} roads, at most {off * 100:0.00}% off{(worst != null ? $" ({worst.Name})" : "")}"); Check("the busiest hour is a sensible part of the day", least > 0.05 && most < 0.25, $"{least * 100:0.0}% to {most * 100:0.0}%, middle {peaks[peaks.Count / 2] * 100:0.0}%");
        foreach (var e in roads.OrderBy(e => Math.Abs(e.TotalCars - 1884)).Take(1).Concat(roads.OrderByDescending(e => e.Trucks[0] + e.Trucks[1]).Take(1)).Concat(roads.Where(e => !e.T.OneWay).OrderBy(e => Math.Abs(e.TotalCars - 600)).Take(1)))
        {
            var l = await Panel(e); string day = After(l, "Vehicles a day"), lorry = After(l, "Trucks a day"), hour = After(l, "Vehicles this hour"); Check($"{e.Name}, {e.T.Name}", day != null && lorry != null && hour != null && !l.Contains("Cars a day") && After(l, "Vehicles a day") == $"{Junctions.Daily(e.TotalCars):N0}", $"a day {day}, trucks {lorry}, this hour {hour}; before: cars a day {e.Cars[0] + e.Cars[1]:N0}, trucks {e.Trucks[0] + e.Trucks[1]:N0}");
        }
        foreach (string n in new[] { "Vehicles a day", "Trucks a day", "Vehicles this hour", "Pass by each day" }) Check($"\"{n}\" is explained", ((Dictionary<string, string>)typeof(Hud).GetField("Meaning", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).GetValue(null)).ContainsKey(n));
        foreach (var k in new[] { RoadKind.Street, RoadKind.Road, RoadKind.Avenue, RoadKind.Highway }) { var t = RoadType.Of(k); GD.Print($"--   card {t.Name}: up to about {Mathf.Round(Junctions.Most(t) / 100) * 100:N0} vehicles an hour{(t.OneWay ? "" : " each way")}"); }
        if (ShotRig.Arg("out") is { Length: > 0 } o) { var e = roads.Where(x => x.T.OneWay && !x.T.Fast).OrderBy(x => Math.Abs(x.TotalCars - 1884)).First(); _g.Rig.Focus = e.Pos(e.Length / 2); _g.Rig.Dist = 260; _g.Rig.Jump(); await Panel(e); for (int i = 0; i < 120; i++) await Frame(); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(o, "road panel.png")); }
    }
}