using System;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Do platforms beside a track without a station building stand in a street: --city file. For each one what is in its way where it was asked for, and where it stands now; then all buildings of stations. Headless.</summary>
public partial class BareTest : Node3D
{
	public override void _Ready() { try { Run(); } catch (Exception e) { GD.Print("BAD  stopped: " + e); } GetTree().Quit(); }
	void Run()
	{
		var c = SaveGame.Load(ShotRig.Arg("city")); GD.Print($"Undone while opening: {City.Evicted} buildings"); var org = new Vector2(W.TX, W.TZ) * W.Tile; int n = 0, was = 0, now = 0, kept = 0, moved = 0; c.LineChanged();
		foreach (var s in c.MyLines.Where(l => l.Kind == TransitKind.Train && !l.Paused).SelectMany(l => l.Stops).Where(s => s.B == 0 && !s.Lost).GroupBy(s => s.At.Round()).Select(g => g.First()))
		{
			if (c.Rail.Nearest(s.P, 14, out float p0, x => x.T.Kind == RoadKind.Rail) is not { } e0 || c.Rail.Nearest(s.At, 14, out float p1, x => x.T.Kind == RoadKind.Rail) is not { } e1) continue; n++; if (RaisedStops.High(c, e1, p1)) continue; int a = c.BareHits(e0, p0), b = c.BareHits(e1, p1); if (a == 0) { var put = e0.C.At(p0); if (put.DistanceTo(s.At) > 0.5f) { moved++; GD.Print($"BAD  a clear stop moved: {s.P.Round()} to {s.At.Round()}"); } else kept++; } if (a > 0) was++; if (b > 0) now++;
			if (a > 0 || b > 0) GD.Print($"   stop at {s.P.Round()}: {a} places in a street, now {b} at {s.At.Round()}, {s.P.DistanceTo(s.At):0} m on; track {e1.Length:0} m long there, streets: {string.Join(", ", c.Net.EdgesIn(new Rect2(s.At, Vector2.Zero).Grow(20)).Select(r => { r.C.Closest(s.At, out float d); return $"{r.T.Kind} {r.Name} {d:0.0} m"; }).Take(4))}");
		}
		GD.Print($"{(now > 0 ? "BAD  " : "OK   ")}{n} stops without a building, {was} had a platform in a street, {now} have one now");
		GD.Print($"{(moved > 0 ? "BAD  " : "OK   ")}{kept} stops clear of streets stay where they were put, {moved} moved");
		var other = SaveGame.FromBytes(SaveGame.Lean(c)); other.LineChanged(); var mine = c.MyLines.SelectMany(l => l.Stops).Select(s => s.At).ToList(); var theirs = other.MyLines.SelectMany(l => l.Stops).Select(s => s.At).ToList(); int apart = mine.Count != theirs.Count ? 999 : mine.Zip(theirs).Count(q => q.First.DistanceTo(q.Second) > 0.02f); GD.Print($"{(apart > 0 ? "BAD  " : "OK   ")}{mine.Count} stops of all lines, {apart} at another place for a guest who gets this city");
		foreach (var d in Special.All.Where(d => d.Group is Special.Landmarks or Special.Campus)) { var l = c.Buildings.Values.Where(b => b.Look == d.Look).ToList(); GD.Print($"   {(l.Count == 0 ? "MISSING" : l.All(b => b.Powered) ? "stands " : "NO POWER")} {d.Name}: {string.Join("; ", l.Select(b => $"{b.Center.Round()} {b.State} street {(b.Edge == null ? "none" : b.Edge.Name)}, powered {b.Powered}"))}"); }
		int bad = 0, all = 0; foreach (var b in c.Buildings.Values.Where(b => b.Look is Look.LmDepot or Look.TrainStation or Look.TrainTransfer))
		{
			all++; var q = b.Ground; string hit = null; foreach (var r in c.Net.EdgesIn(b.Box)) { if (r.T.IsSubway) continue; for (float k = 0; k <= r.Length && hit == null; k += 3) { var p = r.C.At(k); if (Poly.Contains(q, p) && MathF.Abs(r.HeightAt(k) - b.Y) < 4.5f) hit = $"{r.T.Kind} {r.Name} at {p.Round()}"; } }
			if (hit != null) { bad++; GD.Print($"   {b.Name ?? b.Look.ToString()} at {b.Center.Round()}: {hit}"); }
		}
		GD.Print($"{(bad > 0 ? "BAD  " : "OK   ")}{all} station buildings, {bad} with a street through their lot");
	}
}
