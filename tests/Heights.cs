using System.Linq;
using Godot;

namespace CityGame;

/// <summary>--city file: how tall each city center is, ring by ring, against what its kind allows.</summary>
public partial class Heights : Node
{
    public override void _Ready()
    {
        var c = SaveGame.Load(ShotRig.Arg("city")); int i = 0; float top = 0;
        foreach (var k in c.Centers.OrderBy(k => k.Kind))
        {
            var all = c.Buildings.Values.Where(b => City.HighRise(b.Zone) && b.State != BuildState.Abandoned && b.Center.DistanceTo(k.P) < k.R).Select(b => (b, f: BuildingFactory.Floors(b.Look, b.Spec.Stage), d: b.Center.DistanceTo(k.P) / k.R, h: BuildingFactory.HeightFor(b.Look, b.Spec.Stage))).ToList(); if (all.Count == 0) continue;
            var five = all.OrderByDescending(x => x.f).Take(5).ToList(); float mean = (float)five.Average(x => x.f); if (k.Kind == CenterKind.Downtown) top = Mathf.Max(top, mean);
            GD.Print($"  {i++} {Center.Name(k.Kind)} at {k.P.X:0},{k.P.Y:0}, radius {k.R:0}: {all.Count} tall, five tallest {mean:0} floors ({mean / Mathf.Max(1, top) * 100:0}% of the main one); allowed in the middle {c.FloorsAt(k.P, 60, false):0}; floors from the middle out: {string.Join(", ", Enumerable.Range(0, 5).Select(q => all.Where(x => (int)(x.d * 5) == q).Select(x => (float)x.f).DefaultIfEmpty().Average().ToString("0")))}");
            foreach (var x in five.Take(3)) GD.Print($"       {x.b.Look} stage {x.b.Spec.Stage}, {x.f} floors, {x.h:0} m, {x.d * 100:0}% out, wanted {c.FloorsAt(x.b.Center):0}, zone {x.b.Zone}");
        }
        GetTree().Quit();
    }
}