using System;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Puts one unique building into a saved city at a given place, its front at the street there, and saves the city under another name: --city file --look LmMcParlane --at x,z (coordinates of the first map) --street Viewridge --name "San Diego". Ordinary buildings in the way go; --dry 1 only says what is there.</summary>
public partial class PutMark : Node3D
{
	public override void _Ready() { try { Run(); } catch (Exception e) { GD.Print("BAD  stopped: " + e); } GetTree().Quit(); }
	void Run()
	{
		var inv = System.Globalization.CultureInfo.InvariantCulture; BuildingFactory.Init(); var c = SaveGame.Load(ShotRig.Arg("city")); c.CivicSize = BuildingFactory.CivicSize; c.NameMaker = Names.Make; c.Prepare(); GD.Print($"{c.Name}: {c.Population:N0} people, {c.Buildings.Count:N0} buildings, map starts at {W.Origin}, saved {c.Buildings.Values.Count(b => Special.Of(b.Look) is { Rare: false, Many: false })} unique ones");
		var look = Enum.Parse<Look>(ShotRig.Arg("look")); var def = Special.Of(look); var w = ShotRig.Arg("at").Split(','); var at = new Vector2(float.Parse(w[0], inv), float.Parse(w[1], inv)) - W.Origin; string street = ShotRig.Arg("street", "");
		var e = c.Net.Nearest(at, 120, out float s, x => x.T.Zonable && (street == "" || x.Name.Contains(street))); if (e == null) { GD.Print("BAD  no such street near by: " + string.Join(", ", c.Net.EdgesIn(new Rect2(at - Vector2.One * 150, Vector2.One * 300)).Select(x => $"{x.Name} ({x.T.Kind})").Distinct())); return; }
		s = e.C.Closest(at, out _); var on = e.C.At(s); var side = Curve2.RightOf(e.C.Dir(s)); if (side.Dot(at - on) < 0) side = -side; float a = MathF.Atan2(-side.Y, -side.X); var p = on + side * (e.T.Half + def.D * W.Cell / 2 + 0.1f); var q = City.FreeQuad(p, a, def.W, def.D);
		GD.Print($"   {e.Name} ({e.T.Kind}), {on.DistanceTo(at):0} m away; the lot moves {p.DistanceTo(at):0.0} m to {(p + W.Origin).Round()}, here {p.Round()}, front at {Mathf.RadToDeg(a):0} degrees; ground {c.Hf.Sample(p.X, p.Y):0.0} m, street {e.HeightAt(s):0.0} m");
		var there = c.BuildingsIn(Poly.Bounds(q)).Where(b => Poly.Penetration(b.Ground, q) > 0.3f).ToList(); foreach (var b in there) GD.Print($"   in the way: {b.Look} {b.Name}, {b.Capacity} jobs, {b.Homes} homes, {Poly.Area(b.Ground):0} m2"); GD.Print($"   power made {c.PowerMade:0}, used {c.PowerUsed:0}"); var moved = there.Where(b => b.Civic != null).ToList(); if (ShotRig.Arg("dry") == "1") return;
		if (there.Any(b => b.Civic is { } v && (v.Power <= 0 || ShotRig.Arg("move") != "1") || Special.Of(b.Look) != null)) { GD.Print("BAD  a service or a unique building is in the way"); return; }
		bool free = c.Free; double money = c.Money; c.Free = true; foreach (var b in there) c.Bulldoze(b); string why = c.PlaceError(q, look); var put = why == null ? c.PlaceFree(look, 4, Lots.WealthOf(def.Dev), 7, p, a, def.W, def.D, true) : null; /* a plant that the map builder had put here finds another place, away from homes */ foreach (var b in moved) if (put != null)
		{
			int bw = b.Spec.WidthCells, bd = b.Spec.DepthCells; Building again = null; foreach (var x in c.Net.EdgesIn(new Rect2(p - Vector2.One * 3500, Vector2.One * 7000)).Where(x => x.T.Zonable && x.Length > 40).OrderBy(x => x.C.At(x.Length / 2).DistanceTo(p)))
			{
				for (float u = 20; u < x.Length - 10 && again == null; u += 20) foreach (int k in new[] { 1, -1 }) { var o = x.C.At(u); var r = Curve2.RightOf(x.C.Dir(u)) * k; var m = o + r * (x.T.Half + bd * W.Cell / 2 + 0.1f); float g = MathF.Atan2(-r.Y, -r.X); var z = City.FreeQuad(m, g, bw, bd); if (c.PlaceError(z, b.Look) != null || c.RoadThrough(z)) continue; if (z.Max(v => c.Hf.Sample(v.X, v.Y)) - z.Min(v => c.Hf.Sample(v.X, v.Y)) > 9 || c.BuildingsIn(new Rect2(m, Vector2.Zero).Grow(150)).Any(v => v.Homes > 0)) continue; again = c.PlaceFree(b.Look, b.Spec.Stage, b.Spec.Wealth, b.Spec.Seed, m, g, bw, bd, true); if (again != null) { again.Name = b.Name; break; } }
				if (again != null) break;
			}
			GD.Print(again == null ? $"BAD  no place for {b.Name}" : $"   {b.Name} now at {(again.Center + W.Origin).Round()}, {again.Center.DistanceTo(p):0} m away, on {again.Edge?.Name}"); if (again == null) { put = null; why = "no place for " + b.Name; }
		}
		c.Free = free; c.Money = money; if (put == null) { GD.Print($"BAD  {def.Name}: {why ?? "refused"}"); return; }
		GD.Print($"   {put.Name} stands at {put.Center.Round()}, ground {put.Y:0.0} m, street {(put.Edge == null ? "none" : put.Edge.Name)}, {put.Capacity} jobs"); string name = ShotRig.Arg("name", c.Name); SaveGame.Save(c, name).Wait(); string file = System.IO.Path.Combine(SaveGame.Dir, name + ".city"); int n = c.Buildings.Count, people = c.Population;
		if (ShotRig.Arg("check", "1") == "1") { c = null; GC.Collect(); var d = SaveGame.Load(file); GD.Print($"{(d.HasUnique(look) && d.Buildings.Count == n && d.Population == people ? "ok   saved and opens again" : "BAD  not the same after opening")}: {d.Population:N0} people, {d.Buildings.Count:N0} buildings"); } GD.Print("file " + file);
	}
}