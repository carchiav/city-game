using System;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Sends every letter the game can write and gives every possible answer.</summary>
public partial class Letters : Node
{
    public override void _Ready()
    {
        var c = City.Founded(Difficulty.Hard, 4); c.CivicSize = BuildingFactory.CivicSize; c.NameMaker = Names.Make; for (int i = 0; i < c.Hf.H.Length; i++) c.Hf.H[i] = 12 + 2 * MathF.Sin(i % W.HN * 0.01f); c.Free = true; c.Prepare(); c.OpenBooks(); SimTest.StarterTown(c, 2600, 4096); foreach (var (l, x, z) in new[] { (Look.GasPlant, 2000f, 4196f), (Look.WaterTower, 2300, 4156), (Look.WaterPump, 2220, 4036), (Look.ElementarySchool, 3220, 3816), (Look.SmallPark, 3100, 3990) }) SimTest.Civic(c, l, new Vector2(x, z)); c.Utilities(); SimTest.ZoneRect(c, Zone.ResLow, 3120, 3626, 3700, 4076); SimTest.ZoneRect(c, Zone.ResMed, 2660, 3626, 3120, 3976); SimTest.ZoneRect(c, Zone.ComMed, 2660, 4036, 3300, 4156); SimTest.ZoneRect(c, Zone.IndMed, 2660, 4328, 3120, 4566);
        for (int d = 0; d < 900; d++) { c.StepDay(); if (d % 12 == 0) c.TrafficNow(); while (c.Current is { } l) c.Answer(l, 0); } c.Free = false; c.Money = 40e6; int bad = 0; GD.Print($"town of {c.Population}, month {City.Usd(c.Net_)}");
        foreach (string id in "red1,red2,red3,over,freight,pipe,teachers,match,leaving,rates,relief,benefactor,storm,potholes".Split(','))
        {
            int n = 1; for (int k = 0; k < n; k++)
            {
                try
                {
                    c.Send(id); var l = c.Current; if (l == null) { GD.Print($"-- {id}: nothing to send now"); break; } n = Math.Max(1, l.Choices.Count); if (k == 0) GD.Print($"## {id} | {l.From}, {l.Role} | {l.Title}\n   {l.Text}"); double m = c.Money, debt = c.Debt; float r = c.Rating; string t = l.Choices.Count > k ? l.Choices[k].label : "(ok)"; c.Answer(l, k); GD.Print($"   > {t}: money {City.Usd(c.Money - m)}, debt {City.Usd(c.Debt - debt)}, mood {c.Rating - r:+0;-0;0}"); while (c.Current is { } more) c.Answer(more, 0);
                }
                catch (Exception e) { bad++; GD.Print($"BAD {id} answer {k}: {e.Message} {e.StackTrace?.Split('\n').FirstOrDefault()}"); break; }
            }
        }
        for (int d = 0; d < 120; d++) c.StepDay(); GD.Print(bad == 0 ? "ALL LETTERS GOOD" : $"{bad} PROBLEMS"); GetTree().Quit();
    }
}