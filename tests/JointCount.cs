using System;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>How much of a road net are real junctions, and how much only joints where one road changes its shape: --city file. Headless.</summary>
public partial class JointCount : Node3D
{
	public override void _Ready() { try { Run(); } catch (Exception e) { GD.Print("BAD  stopped: " + e); } GetTree().Quit(); }
	void Run()
	{
		var c = SaveGame.Load(ShotRig.Arg("city")); var all = c.Net.Nodes.Values.ToList(); var es = c.Net.Edges.Values.ToList(); GD.Print($"{c.Name}: {es.Count:N0} pieces, {es.Sum(e => e.Length) / 1000:N0} km, {all.Count:N0} nodes");
		foreach (var g in all.GroupBy(n => Math.Min(6, n.Legs.Length)).OrderBy(g => g.Key)) GD.Print($"   {g.Key}{(g.Key == 6 ? " or more" : "")} roads meet: {g.Count():N0}");
		var joint = all.Where(n => n.Legs.Length == 2 && n.Legs[0].E.T.Kind == n.Legs[1].E.T.Kind && n.Legs[0].E.Name == n.Legs[1].E.Name).ToList(); GD.Print($"   {joint.Count:N0} are joints of one road, same kind and name: {100f * joint.Count / all.Count:0} % of all nodes");
		float Bend(RoadNode n) { Vector2 d(RoadEdge e) => e.A == n ? e.C.Dir(0) : -e.C.Dir(e.Length); return 180 - MathF.Abs(Mathf.RadToDeg(d(n.Legs[0].E).AngleTo(d(n.Legs[1].E)))); }
		var js = joint.ToHashSet(); var b = joint.Select(Bend).ToList(); GD.Print($"   at a joint the road turns at once by more than 3 degrees: {b.Count(x => x > 3):N0}, 10: {b.Count(x => x > 10):N0}, 25: {b.Count(x => x > 25):N0}"); foreach (int m in new[] { 25, 40, 60 }) GD.Print($"   pieces under {m} m: {es.Count(e => e.Length < m):N0}, with a joint at an end {es.Count(e => e.Length < m && (js.Contains(e.A) || js.Contains(e.B))):N0}");
	}
}