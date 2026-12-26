using System;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>--city file --a "East College" --b "Old Linden": where streets with these names meet, and what kind of joint that is.</summary>
public partial class FindStreet : Node
{
    public override void _Ready() { try { All(); } catch (Exception e) { GD.Print("BAD  stopped: " + e); } GetTree().Quit(); }
    void All()
    {
        var c = SaveGame.Load(ShotRig.Arg("city")); string a = ShotRig.Arg("a", "").Replace('_', ' '), b = ShotRig.Arg("b", "").Replace('_', ' '); bool Is(RoadEdge e, string s) => e.Name?.Contains(s, StringComparison.OrdinalIgnoreCase) == true;
        foreach (var n in c.Net.Nodes.Values.Where(n => n.Edges.Any(e => Is(e, a)) && (b == "" || n.Edges.Any(e => Is(e, b))))) GD.Print($"{c.Name}: node {n.Id} at ({n.P.X:0}, {n.P.Y:0}), {n.Shape} {n.Control}: {string.Join(" | ", n.Legs.Select(l => $"{l.E.Name} {l.E.Id} {l.E.T.Kind} {l.E.Length:0} m, {l.E.T.Lanes(0)}+{l.E.T.Lanes(1)} lanes, {l.E.CarLanes(0)}+{l.E.CarLanes(1)} for cars, cut {l.Cut:0.0}, {(l.E.C.IsArc ? $"bend of {l.E.C.R:0} m" : "straight")}, asphalt {l.E.T.Asphalt * 2:0.0} m, cars {l.E.Cars[0]:0}+{l.E.Cars[1]:0}, full {l.E.Fill[0]:0.00}+{l.E.Fill[1]:0.00}, queue {l.E.Queue[0]:0}+{l.E.Queue[1]:0}"))}; lanes carried around: {(RoadBlend.Of(n) != null ? "straight" : RoadBlend.Corner(n) != null ? "corner" : "no")}; angle {(n.Legs.Length == 2 ? Mathf.RadToDeg(MathF.Acos(Math.Clamp(-n.Legs[0].Dir(0).Dot(n.Legs[1].Dir(0)), -1, 1))) : 0):0}");
        // The same kind of place everywhere: a joint of two streets where fewer lanes go on than arrive.
        var narrow = c.Net.Nodes.Values.Where(n => n.Legs.Length == 2 && n.Legs.All(l => !l.E.T.Fast && !l.E.T.Merges && !l.E.T.IsPath)).Select(n => (n, a: n.Legs[0].E, b: n.Legs[1].E)).Where(x => x.a.T.Fwd != x.b.T.Fwd && !x.a.T.OneWay && !x.b.T.OneWay).ToList(); GD.Print($"{narrow.Count} joints of two streets with different numbers of lanes: {string.Join(", ", narrow.GroupBy(x => x.n.Shape).Select(g => $"{g.Count()} {g.Key}"))}");
    }
}
