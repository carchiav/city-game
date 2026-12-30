using System;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>What a town without schools and doctors loses: the same town, with room for about 9,000 people and enough money, grows for some years. --care now|old|good (good: schools and clinics as it grows), --years 5, --help 4 (from that year on it gets them after all). Fires are put out by nobody in any of them.</summary>
public partial class CareTest : Node
{
    public override void _Ready() { try { Play(ShotRig.Arg("care", "now"), int.Parse(ShotRig.Arg("years", "5")), int.Parse(ShotRig.Arg("help", "99"))); } catch (Exception e) { GD.Print("BAD  stopped: " + e); } GetTree().Quit(); }
    static void Play(string care, int years, int help)
    {
        BuildingFactory.Init(); var c = City.Founded(Difficulty.Hard, 4); c.CivicSize = BuildingFactory.CivicSize; c.OldCare = care == "old"; for (int i = 0; i < c.Hf.H.Length; i++) c.Hf.H[i] = 12; c.Prepare(); c.Money = 3e9; const float ox = 1500, oz = 4096; const int N = 14;
        SimTest.Road(c, RoadKind.Road4, new Vector2(0, oz), new Vector2(ox + 112 * N, oz)); for (int i = 0; i <= N; i++) SimTest.Road(c, RoadKind.Street, new Vector2(ox + 112 * i, oz - 448), new Vector2(ox + 112 * i, oz + 448)); foreach (float dz in new[] { -448f, -336, -224, -112, 112, 224, 336, 448 }) SimTest.Road(c, RoadKind.Street, new Vector2(ox, oz + dz), new Vector2(ox + 112 * N, oz + dz));
        for (int i = 0; i < N; i++) { float x = ox + 112 * i; bool work = i % 7 is 3; SimTest.ZoneRect(c, work ? Zone.IndMed : Zone.ResLow, x, oz - 460, x + 112, oz - 62); SimTest.ZoneRect(c, Zone.ComLow, x, oz - 62, x + 112, oz + 62); SimTest.ZoneRect(c, work ? Zone.IndMed : i % 2 == 0 ? Zone.ResMed : Zone.ResLow, x, oz + 62, x + 112, oz + 460); }
        bool Put(Look l, float x, float z) { var def = CivicDef.Of(l); foreach (float dx in new[] { 0f, 56, -56, 112, -112, 168, -168 }) { var pl = c.PlanCivic(def, new Vector2(x + dx, z)); if (pl.Error == null) { c.PlaceCivic(pl); return true; } } GD.Print($"      no site for {l}"); return false; }
        for (int i = 0; i < 6; i++) Put(Look.WindTurbine, 300 + 90 * i, oz + 40); Put(Look.WaterPump, 900, oz - 40); Put(Look.WaterPump, 1000, oz - 40); Put(Look.WaterTower, 1100, oz + 40); Put(Look.Landfill, 260, oz - 60); foreach (int i in new[] { 3, 10 }) { Put(Look.SmallPark, ox + 112 * i + 60, oz - 300); Put(Look.SmallPark, ox + 112 * i + 60, oz + 300); }
        int stage = 0; void Serve() { int want = c.Population > 5000 ? 3 : c.Population > 3000 ? 2 : c.Population > 1200 ? 1 : 0; while (stage < want) { float x = ox + 112 * new[] { 7, 3, 11 }[stage] + 60; Put(Look.ElementarySchool, x, oz - 245); Put(Look.Clinic, x + 60, oz + 245); if (stage == 0) Put(Look.HighSchool, x + 200, oz + 330); stage++; } }
        for (int d = 0; d < years * 365; d++)
        {
            c.StepDay(); if (d % 10 == 0) c.TrafficNow(); while (c.Current is { } l) c.Answer(l, l.Choices.Count - 1); c.Money = Math.Max(c.Money, 1e9); if (d % 30 == 0 && (care == "good" || d >= help * 365)) Serve();
            if (d % 182 != 181) continue; var h = c.Buildings.Values.Where(b => b.IsHome && b.State == BuildState.Active).ToList(); GD.Print($"y{(d + 1) / 365f:0.0} {c.Population,5} people ({c.Pop[1]}/{c.Pop[2]}/{c.Pop[3]}), jobs {c.Jobs}, content {c.Rating:0}, homes full {h.Sum(b => b.Count) / Math.Max(1f, h.Sum(b => b.Capacity)):P0}, appeal {h.Average(b => b.Desirability):0.00}, left empty {c.Buildings.Values.Count(b => b.State == BuildState.Abandoned)}, bars {c.DemandBar[0]:0.0} {c.DemandBar[1]:0.0} {c.DemandBar[2]:0.0}, school {c.EnrollmentRate(0):P0}, minds {c.Minds:0.00}, a month {City.Usd(c.Net_)}");
        }
    }
}
