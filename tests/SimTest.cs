using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Plays the game without graphics to check the balance of the simulation.</summary>
public partial class SimTest : Node
{
    public static Vector2 O = new(3400, 4096);

    public static bool Road(City c, RoadKind k, params Vector2[] p)
    {
        bool ok = true;
        for (int i = 0; i + 1 < p.Length; i++)
        {
            var pl = c.Planner.Plan(new List<Curve2> { Curve2.Line(p[i], p[i + 1]) }, RoadType.Of(k), 0, 0);
            if (!pl.Ok) { GD.Print($"  road {k} {p[i]}->{p[i + 1]}: {pl.Error}"); ok = false; continue; }
            c.BuildRoad(pl);
        }
        return ok;
    }
    public static void ZoneRect(City c, Zone z, float x0, float y0, float x1, float y1) =>
        c.PaintZone(c.Zones.CellsIn(new Rect2(x0, y0, x1 - x0, y1 - y0)).Where(q => q.C.X > x0 && q.C.X < x1 && q.C.Y > y0 && q.C.Y < y1), z);
    public static Building Civic(City c, Look l, Vector2 at)
    {
        for (int r = 0; r < 12; r++)
            for (int a = 0; a < 8; a++)
            {
                var pl = c.PlanCivic(CivicDef.Of(l), at + Curve2.Unit(a * MathF.PI / 4) * r * 24);
                if (pl.Error == null && pl.Lost == 0) return c.PlaceCivic(pl);
            }
        GD.Print($"  could not place {l}"); return null;
    }

    public static void StarterTown(City c, float ox, float oz, int blocks = 4)
    {
        // Avenue spine out to the west edge, streets every 112 m (two 48 m deep lots between them).
        bool west = Road(c, RoadKind.Road, new Vector2(0, oz), new Vector2(ox, oz)); if (!west) Road(c, RoadKind.Road, new Vector2(ox - 800, oz), new Vector2(ox, oz));
        Road(c, RoadKind.Avenue, new Vector2(ox, oz), new Vector2(ox + 1120, oz));
        for (int i = 0; i <= blocks * 2; i++) Road(c, i % 2 == 0 ? RoadKind.Road : RoadKind.Street, new Vector2(ox + 112 * i + 64, oz - 448), new Vector2(ox + 112 * i + 64, oz + 448));
        for (int j = 1; j <= 4; j++) { Road(c, RoadKind.Street, new Vector2(ox + 64, oz - 112 * j), new Vector2(ox + 64 + 224 * blocks, oz - 112 * j)); Road(c, RoadKind.Street, new Vector2(ox + 64, oz + 112 * j), new Vector2(ox + 64 + 224 * blocks, oz + 112 * j)); }
        // No way out to the west (the sea is there): try the other edges from the ends of the cross streets.
        for (int i = 0; !west && i <= blocks * 2; i += 2) west = Road(c, RoadKind.Road, new Vector2(ox + 112 * i + 64, oz + 448), new Vector2(ox + 112 * i + 64, W.Size)) || Road(c, RoadKind.Road, new Vector2(ox + 112 * i + 64, oz - 448), new Vector2(ox + 112 * i + 64, 0));
    }

    public override void _Ready()
    {
        var c = new City { Money = 4e8 };
        for (int i = 0; i < c.Hf.H.Length; i++) c.Hf.H[i] = 12 + 3 * MathF.Sin(i % W.HN * 0.01f) * MathF.Cos(i / W.HN * 0.013f);
        c.Newsflash += n => GD.Print($"  day {c.Day:0} [{n.Kind}] {n.Text}");
        c.Prepare();
        float ox = 3000, oz = 4096;
        StarterTown(c, ox, oz);
        GD.Print($"roads {c.Net.Edges.Count}, cells {c.Zones.Strips.Values.Sum(s => s.Sum(t => t.Cells.Count(x => x != null)))}, money {c.Money:0}");
        for (int j = -4; j < 4; j++) Road(c, RoadKind.Path, new Vector2(ox + 120, oz + 112 * j + (j == -1 ? 0 : j == 0 ? 0 : 0) ), new Vector2(ox + 120, oz + 112 * (j + 1)));
        ZoneRect(c, Zone.ResLow, ox + 64, oz - 448, ox + 960, oz - 120); ZoneRect(c, Zone.ResMed, ox + 64, oz - 120, ox + 960, oz - 20);
        ZoneRect(c, Zone.ComLow, ox + 64, oz - 60, ox + 960, oz + 60); ZoneRect(c, Zone.IndMed, ox + 64, oz + 230, ox + 960, oz + 460); ZoneRect(c, Zone.ResMed, ox + 64, oz + 64, ox + 960, oz + 228);
        Civic(c, Look.CoalPlant, new Vector2(2000, oz + 120)); Civic(c, Look.WaterTower, new Vector2(2400, oz + 60));
        c.Utilities();
        int years = int.Parse(ShotRig.Arg("years", "6")); bool water = false, school = false, land = false, police = false, fire = false, park = false, dens = false, high = false, clinic = false;
        var sw = System.Diagnostics.Stopwatch.StartNew(); double worst = 0;
        for (int d = 0; d < years * 365; d++)
        {
            var t = System.Diagnostics.Stopwatch.GetTimestamp(); c.StepDay(); worst = Math.Max(worst, System.Diagnostics.Stopwatch.GetElapsedTime(t).TotalMilliseconds); if (d % 8 == 0) c.TrafficNow();
            int p = c.Population;
            if (!water && p > 300) { water = true; Civic(c, Look.WaterPump, new Vector2(2600, oz - 60)); }
            if (!school && p > 700) { school = true; Civic(c, Look.ElementarySchool, new Vector2(ox + 1000, oz - 300)); Civic(c, Look.SmallPark, new Vector2(ox + 1000, oz - 180)); }
            if (!land && p > 900) { land = true; Civic(c, Look.Landfill, new Vector2(1500, oz + 120)); }
            if (!police && p > 1100) { police = true; Civic(c, Look.PoliceStation, new Vector2(ox + 1000, oz + 60)); } if (!fire && p > 1300) { fire = true; Civic(c, Look.FireStation, new Vector2(ox + 1000, oz + 160)); }
            if (!clinic && p > 1700) { clinic = true; Civic(c, Look.Clinic, new Vector2(ox + 40, oz - 250)); } if (!park && p > 2200) { park = true; Civic(c, Look.LargePark, new Vector2(ox + 1060, oz - 420)); }
            if (!high && p > 2600) { high = true; Civic(c, Look.HighSchool, new Vector2(ox + 40, oz - 420)); }
            if (!dens && p > 3000) { dens = true; ZoneRect(c, Zone.ComHigh, ox + 64, oz - 60, ox + 960, oz + 60); ZoneRect(c, Zone.ResHigh, ox + 64, oz + 64, ox + 960, oz + 228); }
            if (d % 180 == 179)
            {
                var by = c.Buildings.Values.Where(b => b.Civic == null).GroupBy(b => b.State).ToDictionary(g => g.Key, g => g.Count());
                GD.Print($"y{d / 365f:0.0} pop {p} ({c.Pop[1]}/{c.Pop[2]}/{c.Pop[3]}) jobs {c.Jobs} unemp {c.Unemployment:P0} ${c.Money:0} net {c.Net_:0}/mo  EQ {c.Education:0} rate {c.Rating:0} land {c.AvgLand:0.00} air {c.AvgAir:0.00} crime {c.AvgCrime:0.00} commute {c.AvgCommute:0} | power {c.PowerUsed:0}/{c.PowerMade:0} water {c.WaterUsed:0}/{c.WaterMade:0} trash {c.GarbageMade:0}/{c.GarbageCap:0} | {string.Join(" ", by.Select(k => k.Key + ":" + k.Value))}");
                GD.Print("    demand " + string.Join(" ", Enumerable.Range(0, (int)Dev.Count).Select(k => $"{Lots.DevShort[k]}:{c.Demand[k]:0}{(c.Capped[k] ? "cap" : "")}")));
                GD.Print($"    traffic {c.Traffic.Millis:0} ms, trips {c.Traffic.Trips.Count}, walk {c.Traffic.WalkShare:P0} bus {c.Traffic.BusShare:P0} car {c.Traffic.CarShare:P0}, max load {c.Net.Edges.Values.Max(e => e.Congestion):0.00}, busiest {c.Net.Edges.Values.Max(e => e.TotalCars):0}/day");
            }
        }
        GD.Print($"{years} years in {sw.Elapsed.TotalSeconds:0.0} s, worst day {worst:0.0} ms");
        GD.Print("looks: " + string.Join(", ", c.Buildings.Values.GroupBy(b => b.Look).OrderByDescending(g => g.Count()).Select(g => $"{g.Key} {g.Count()}")));
        GD.Print("homes per acre, and people per home:"); foreach (var g in c.Buildings.Values.Where(b => b.Homes > 0).GroupBy(b => b.Look).OrderBy(g => g.Average(b => b.Homes / Poly.Area(b.Ground)))) GD.Print($"    {g.Key,-20} {g.Min(b => b.Homes / Poly.Area(b.Ground) * 4047),5:0.0} to {g.Max(b => b.Homes / Poly.Area(b.Ground) * 4047),5:0.0}, average {g.Average(b => b.Homes / Poly.Area(b.Ground) * 4047),5:0.0}   people/home {g.Sum(b => b.Capacity) / (float)g.Sum(b => b.Homes):0.0}   lots {g.Count()}");
        int onPath = 0, carPath = 0, footHwy = 0; foreach (var t in c.Traffic.Trips) { bool pth = t.Edges.Any(e => c.Net.Edges[e].T.IsPath), fast = t.Edges.Any(e => c.Net.Edges[e].T.Fast); if (t.Mode == Mode.Walk) { if (pth) onPath++; if (fast) footHwy++; } else if (pth) carPath++; }
        GD.Print($"walking trips using foot paths {onPath}, vehicles on foot paths {carPath}, walkers on highways {footHwy}; busiest path {c.Net.Edges.Values.Where(e => e.T.IsPath).Select(e => e.Walkers[0] + e.Walkers[1]).DefaultIfEmpty().Max():0} people/day");
        GD.Print("stages: " + string.Join(", ", c.Buildings.Values.Where(b => b.Civic == null).GroupBy(b => b.Spec.Stage).OrderBy(g => g.Key).Select(g => $"{g.Key}:{g.Count()}")));
        // Every sampled trip must follow connected roads from its start to its end.
        int bad = 0, open = 0; foreach (var t in c.Traffic.Trips)
        {
            for (int i = 0; i + 1 < t.Edges.Length; i++)
            {
                var a = c.Net.Edges[t.Edges[i]]; var b = c.Net.Edges[t.Edges[i + 1]]; var end = t.Dirs[i] == 0 ? a.B : a.A; var start = t.Dirs[i + 1] == 0 ? b.A : b.B;
                if (end != start) { bad++; break; }
            }
            if (t.To != 0 && c.Buildings.TryGetValue(t.To, out var tb) && tb.Edge.Id != t.Edges[^1]) open++;
        }
        GD.Print($"trips checked {c.Traffic.Trips.Count}: broken paths {bad}, ends at wrong road {open}");
        GetTree().Quit();
    }
}
