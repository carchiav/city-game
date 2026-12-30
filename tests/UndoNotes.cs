using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// Whether undo brings the roads back exactly, now that a step only notes what it changes: hundreds of random steps of every kind, city days in between, some taken back, everything compared with a full copy of the network.
/// --city file, --steps 200, --seed 1, --ticks 6 (tenths of a second the city runs after each step), --all 1 (at the end everything that can still be taken back).
/// </summary>
public partial class UndoNotes : Node
{
    City _c; Random _r;
    public override void _Ready() { try { Go(); } catch (Exception e) { GD.Print("BAD  " + e); } GetTree().Quit(); }
    static float Num(string k, string d) => float.Parse(ShotRig.Arg(k, d), System.Globalization.CultureInfo.InvariantCulture);
    void Go()
    {
        _r = new((int)Num("seed", "1")); RoadNetwork.Twice = true; var c = _c = SaveGame.Load(ShotRig.Arg("city")); c.CivicSize = BuildingFactory.CivicSize; c.Free = true; if (Num("shared", "0") == 1) c.Shared = true; var done = new SortedDictionary<string, int>(); int steps = (int)Num("steps", "200"), back = 0; int ticks = (int)Num("ticks", "6"); var sw = Stopwatch.StartNew();
        var home = c.Buildings.Values.Where(b => b.IsHome).OrderByDescending(b => b.Homes).First().Center; Vector2 Near() => home + Curve2.Unit((float)_r.NextDouble() * MathF.Tau) * MathF.Sqrt((float)_r.NextDouble()) * 900; RoadEdge Any(Func<RoadEdge, bool> f = null) { for (int i = 0; i < 60; i++) if (c.Net.Nearest(Near(), 150, out _, f) is { } e) return e; return null; } RoadNode Knot() { for (int i = 0; i < 60; i++) if (c.Net.NearestNode(Near(), 150, x => x.Legs.Length > 2) is { } n) return n; return null; }
        var kinds = new[] { RoadKind.Street, RoadKind.Road, RoadKind.Road4, RoadKind.OneWay, RoadKind.Avenue, RoadKind.Highway, RoadKind.Path };
        bool Draw(RoadKind k, float up) { for (int i = 0; i < 80; i++) { var a = Near(); if (c.Net.NearestNode(a, 60) is { } n && _r.Next(2) == 0) a = n.P; var plan = c.Planner.Plan(new() { Curve2.Line(a, a + Curve2.Unit((float)_r.NextDouble() * MathF.Tau) * _r.Next(60, 420)) }, RoadType.Of(k), up, up); if (plan.Ok && c.BuildRoad(plan) is { Count: > 0 }) return true; } return false; }
        for (int i = 0; i < steps; i++)
        {
            int what = _r.Next(13); string name = ""; bool ok = true;
            switch (what)
            {
                case 0 or 1: name = "street"; ok = Draw(kinds[_r.Next(kinds.Length)], 0); break;
                case 2: name = "raised road"; ok = Draw(_r.Next(2) == 0 ? RoadKind.Highway : RoadKind.Road, 9); break;
                case 3: name = "other type"; { var e = Any(x => x.T.Zonable); ok = e != null && c.UpgradeRoad(e, RoadType.Of(kinds[_r.Next(5)]), _r.Next(3) == 0, out string why); } break;
                case 4: name = "tear down"; { var e = Any(); if (e != null) c.Bulldoze(e); } break;
                case 5: name = "tear down a big road"; { var e = Any(x => x.T.Rank >= 4); ok = e != null; if (ok) c.Bulldoze(City.RampOf(e)); } break;
                case 6: name = "extra"; { var e = Any(x => x.T.HasWalk); var o = new[] { RoadOpt.NoParking, RoadOpt.BusLane, RoadOpt.Tram, RoadOpt.NoTrucks, RoadOpt.RushLane, RoadOpt.Grass }[_r.Next(6)]; ok = e != null && c.SetExtra(e, o, !e.Has(o), out _); } break;
                case 7: name = "signs"; { var n = Knot(); ok = n != null && c.SetControl(n, (byte)_r.Next(5)) == null; } break;
                case 8: name = "circle"; ok = false; for (int k = 0; k < 40 && !ok; k++) { var n = Knot(); ok = n != null && c.BuildRoundabout(n.P, 24); } break;
                case 9: name = "crosswalk"; { var e = Any(x => x.T.HasWalk && !x.T.IsPath && x.Length > 100); ok = e != null && c.AddCrosswalk(e, e.Length / 2) == null; } break;
                case 10: name = "several as one"; c.BeginGroup(); for (int k = _r.Next(4); k > 0; k--) Draw(RoadKind.Street, 0); if (_r.Next(2) == 0 && Any() is { } g) c.Bulldoze(g); c.EndGroup(); break;
                case 11: name = "lanes by hand"; { var n = Knot(); ok = n != null && n.Legs.Any(l => l.CanArrive); if (ok) { int leg = Array.FindIndex(n.Legs, l => l.CanArrive); var into = n.Legs.Where((l, k) => k != leg && l.CanLeave).FirstOrDefault(); if (into.E != null) { c.BeginGroup("upgrade"); c.SetExtra(n.Legs[leg].E, RoadOpt.NoTrucks, !n.Legs[leg].E.Has(RoadOpt.NoTrucks), out _); c.Net.SetLinks(n, new[] { new LaneLink(n.Legs[leg].E.Id, 0, into.E.Id, 0) }); c.Net.Commit(); c.EndGroup(); } } } break;
                default: name = "back"; { int k = _r.Next(1, 4); for (; k > 0 && c.CanUndo; k--) { c.Undo(); back++; } } break;
            }
            done[ok ? name : name + " (did not go)"] = done.GetValueOrDefault(ok ? name : name + " (did not go)") + 1; for (int t = 0; t < ticks; t++) c.Tick(0.1f); if (RoadNetwork.Wrong.Count > 0) { GD.Print($"BAD  after step {i}, {name}: " + string.Join("; ", RoadNetwork.Wrong.Take(5))); RoadNetwork.Wrong.Clear(); }
        }
        if (Num("all", "1") == 1) while (c.CanUndo) { c.Undo(); back++; } foreach (var w in RoadNetwork.Wrong.Take(8)) GD.Print("BAD  " + w);
        GD.Print($"{c.Name}: {steps} steps ({string.Join(", ", done.Select(q => $"{q.Value} {q.Key}"))}), {back} taken back, {RoadNetwork.Compared} comparisons with a full copy, {sw.Elapsed.TotalSeconds:0} s"); GD.Print("done");
    }
}
