using System.Linq;
using Godot;

namespace CityGame;

/// <summary>The names of all neighborhoods in a saved city (--city file), by what they are like, and how often words come back.</summary>
public partial class Places : Node3D
{
    public override void _Ready()
    {
        var c = SaveGame.Load(ShotRig.Arg("city")); c.RenameHoods(); var l = c.Hoods.Where(h => h.Name != null).ToList(); foreach (var g in l.GroupBy(h => { var x = c.Character(h); return x.work ? "industry" : x.office ? "offices" : (x.shore ? "shore " : "") + (x.high ? "hill " : "") + (x.slope ? "slope " : "") + (x.rich ? "rich " : "") + (x.dense ? "dense" : "quiet"); }).OrderByDescending(g => g.Count())) GD.Print($"{g.Key}: " + string.Join(", ", g.Take(26).Select(h => h.Name)));
        var first = l.Select(h => h.Name.Split(' ')[0]).Where(w => w != "The").GroupBy(w => w).OrderByDescending(g => g.Count()).ToList(); var last = l.Where(h => h.Name.Contains(' ')).Select(h => h.Name.Split(' ')[^1]).GroupBy(w => w).OrderByDescending(g => g.Count()).ToList();
        GD.Print($"{l.Count} names, {l.Select(h => h.Name).Distinct().Count()} different; {first.Count} first words, most used {string.Join(" ", first.Take(6).Select(g => $"{g.Key} {g.Count()}"))}; {last.Count} endings, most used {string.Join(" ", last.Take(8).Select(g => $"{g.Key} {g.Count()}"))}; longest {l.Max(h => h.Name.Length)} letters"); foreach (var x in c.MyLines.TakeLast(6)) GD.Print("   line " + x.Name); GetTree().Quit();
    }
}