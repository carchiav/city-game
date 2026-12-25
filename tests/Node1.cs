using System.Linq;
using Godot;

namespace CityGame;

/// <summary>--city file --x --z: what one junction is made of, and what it carries.</summary>
public partial class Node1 : Node
{
    public override void _Ready()
    {
        var c = SaveGame.Load(ShotRig.Arg("city")); var p = new Vector2(float.Parse(ShotRig.Arg("x")), float.Parse(ShotRig.Arg("z"))); var n = c.Net.Nodes.Values.OrderBy(n => n.P.DistanceTo(p)).First(); while (c.Current is { } mail) c.Answer(mail, 0); if (ShotRig.Arg("days") is { Length: > 0 } dd) for (int i = 0; i < int.Parse(dd); i++) { c.StepDay(); c.TrafficDone(); while (c.Current is { } m) c.Answer(m, 0); } else c.TrafficNow();
        if (ShotRig.Arg("ground") == "1") foreach (var l in n.Legs) foreach (float off in new[] { -l.E.T.Half - 2, -l.E.T.Half + 1, 0, l.E.T.Half - 1, l.E.T.Half + 2 }) GD.Print($"    {l.E.T.Kind} {l.E.Id} off {off:0}: " + string.Join("  ", Enumerable.Range(0, 11).Select(i => { float s = i * 7; var q = l.Off(s, off); return $"{l.Y(s):0.0}/{c.Hf.Sample(q.X, q.Y):0.0}{(l.E.BridgeAt(l.AtStart ? s : l.E.Length - s) ? "b" : "")}"; })));
        GD.Print($"  node {n.Id} at {n.P}: {n.Shape}, {n.Control}, set {n.Set}, main {n.MainA} {n.MainB}, factor {n.Factor:0.00}"); foreach (var l in n.Legs) GD.Print($"    {l.E.T.Kind} {l.E.Id} {l.E.Name}, starts here {l.AtStart}, angle {Mathf.RadToDeg(l.Angle):0}, gap to the next {Mathf.RadToDeg(l.Gap):0}, cut {l.Cut:0.0}, length {l.E.Length:0}, arrives {l.CanArrive}, stop {l.Stop}, fillet {l.HasFillet}, cars {l.E.Cars[0]:0} {l.E.Cars[1]:0}, trucks {l.E.Trucks[0]:0} {l.E.Trucks[1]:0}, full {l.E.Fill[0]:0.00} {l.E.Fill[1]:0.00}, merges {l.E.T.Merges}"); GetTree().Quit();
    }
}