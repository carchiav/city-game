using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Signs over streets, headless: every sign over every street it fits on keeps clear of what drives there; it stays with its road when that is widened, turned around, split, joined again, torn down, undone, saved and opened; what it costs comes back. --part shape|road|save.</summary>
public partial class SignTest : Node3D
{
	int _bad, _all; static readonly Vector2 O = new(2000, 2000); static Vector2 Q(float x, float z) => O + new Vector2(x, z);
	public override void _Ready() { try { BuildingFactory.Init(); string part = ShotRig.Arg("part", ""); if (part is "" or "shape") Shapes(); if (part is "" or "road") Roads(); if (part is "" or "save") Saved(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? $"SIGNS GOOD: {_all} of {_all}" : $"{_bad} PROBLEMS of {_all}"); GetTree().Quit(); }
	void Check(string what, bool ok, string more = "") { _all++; if (!ok) _bad++; GD.Print((ok ? "ok   " : "BAD  ") + what + (more == "" ? "" : "  (" + more + ")")); }

	/// <summary>Nothing over the lanes lower than 5.85 m (trucks are 4.1 m, the wire of a streetcar hangs at 5.6 m), nothing on the ground where wheels go, nothing beyond the sidewalk.</summary>
	void Shapes()
	{
		int most = 0, mostFar = 0; Look big = default; foreach (var d in Special.Tray(Special.Signs)) foreach (RoadKind k in Enum.GetValues<RoadKind>())
		{
			RoadType t; try { t = RoadType.Of(k); } catch (Exception) { continue; /* tracks */ } if (t == null || !RoadNetwork.Fits(t, d.Look)) continue; foreach (string words in d.Many ? new[] { "OAK", "NORTH HARBOR HEIGHTS" } : new[] { "" })
			{
				var (near, far, high) = BuildingFactory.SignParts(d.Look, SignRoad.Of(t, words)); foreach (var (m, name) in new[] { (near, "near"), (far, "far") })
				{
					float low = 99, wide = 0, lane = 99; for (int i = 0; i < m.Verts; i++) { var p = m.P[i]; float x = MathF.Abs(p.X); if (x < t.Asphalt - 0.02f) low = MathF.Min(low, x < t.MedianHalf - 0.05f ? 99 : p.Y); if (p.Y < 5.85f && x < t.Asphalt - 0.02f && x > t.MedianHalf - 0.05f) lane = MathF.Min(lane, x); if (p.Y < 4) wide = MathF.Max(wide, x); }
					if (low < 5.85f || wide > t.Half - 0.02f || high < 6 || m.Verts == 0) Check($"{d.Look} over {k}, {name}", false, $"lowest over the lanes {low:0.00} m, widest at the ground {wide:0.0} of {t.Half:0.0} m, {high:0.0} m high"); else _all++;
				}
				if (near.Indices / 3 > most) (most, big) = (near.Indices / 3, d.Look); mostFar = Math.Max(mostFar, far.Indices / 3);
			}
		}
		Check("light enough", most < 16000 && mostFar < 3600, $"at most {most:N0} triangles near ({big}) and {mostFar:N0} far away");
	}

	static (float s, RoadEdge e, RoadSign q)? Find(City c, Look l) { foreach (var e in c.Net.Signed) foreach (var q in e.Signs) if (q.Look == l) return (q.S, e, q); return null; }
	static Vector2 Where(City c, Look l) => Find(c, l) is { } f ? f.e.C.At(f.s) : new(-1, -1);
	void Roads()
	{
		var c = Checks.Flat(); c.Free = false; c.Money = 90000000; var none = new[] { RoadKind.Path, RoadKind.Highway }; SimTest.Road(c, RoadKind.Road4, Q(0, 0), Q(400, 0)); SimTest.Road(c, RoadKind.Avenue, Q(0, 200), Q(400, 200)); SimTest.Road(c, RoadKind.Highway, Q(0, 420), Q(400, 420)); SimTest.Road(c, RoadKind.Path, Q(0, 520), Q(300, 520));
		RoadEdge At(float x, float z) => c.Net.Nearest(Q(x, z), 6, out _); float S(RoadEdge e, float x, float z) { c.Net.Nearest(Q(x, z), 6, out float s); return s; }
		double was = c.Money; string no = c.AddSign(At(150, 0), S(At(150, 0), 150, 0), Look.SgEncinitas); Check("put up", no == null && Where(c, Look.SgEncinitas).DistanceTo(Q(150, 0)) < 1, no ?? ""); double paid = was - c.Money; Check("paid for", Math.Abs(paid - c.SignCost(Look.SgEncinitas)) < 1 && paid > 1000, $"{paid:N0}");
		string back = c.Undo(); Check("undone, with the money", back == "sign" && Find(c, Look.SgEncinitas) == null && Math.Abs(c.Money - was) < 1, back ?? "nothing"); c.AddSign(At(150, 0), S(At(150, 0), 150, 0), Look.SgEncinitas);
		Check("only one of each", c.WhyNoSign(At(300, 0), 300, Look.SgEncinitas) != null, c.WhyNoSign(At(300, 0), 300, Look.SgEncinitas)); Check("not over a highway", c.WhyNoSign(At(200, 420), 200, Look.SgCarlsbad) != null, c.WhyNoSign(At(200, 420), 200, Look.SgCarlsbad)); Check("not over a path", c.WhyNoSign(At(150, 520), 150, Look.SgCarlsbad) != null, c.WhyNoSign(At(150, 520), 150, Look.SgCarlsbad)); Check("one for the median needs one", c.WhyNoSign(At(300, 0), 300, Look.SgNorthPark) != null, c.WhyNoSign(At(300, 0), 300, Look.SgNorthPark)); Check("not right beside another", c.WhyNoSign(At(170, 0), 170, Look.SgCarlsbad) != null, c.WhyNoSign(At(170, 0), 170, Look.SgCarlsbad)); double all = c.Money; c.Money = 5; no = c.AddSign(At(300, 0), 300, Look.SgCarlsbad); Check("not without money", no != null, no ?? ""); c.Money = all;
		no = c.AddSign(At(200, 200), S(At(200, 200), 200, 200), Look.SgNorthPark); Check("in the median", no == null, no ?? "");

		bool ok = c.UpgradeRoad(At(150, 0), RoadType.Of(RoadKind.Boulevard), false, out string why); Check("road widened, sign stays", ok && Where(c, Look.SgEncinitas).DistanceTo(Q(150, 0)) < 1 && Find(c, Look.SgEncinitas).Value.e.T.Kind == RoadKind.Boulevard, why ?? ""); c.Undo(); Check("widening undone", Find(c, Look.SgEncinitas) is { } f0 && f0.e.T.Kind == RoadKind.Road4 && f0.e.C.At(f0.s).DistanceTo(Q(150, 0)) < 1);
		ok = c.UpgradeRoad(At(200, 200), RoadType.Of(RoadKind.Road4), false, out why); Check("without a median its sign is gone", ok && Find(c, Look.SgNorthPark) == null, why ?? ""); c.Undo(); Check("and comes back", Where(c, Look.SgNorthPark).DistanceTo(Q(200, 200)) < 1);
		ok = c.UpgradeRoad(At(150, 0), RoadType.Of(RoadKind.OneWay), true, out why); Check("made one-way the other way around, same place", ok && Where(c, Look.SgEncinitas).DistanceTo(Q(150, 0)) < 1, why ?? ""); c.Undo();

		int edges = c.Net.Edges.Count; SimTest.Road(c, RoadKind.Road, Q(230, -100), Q(230, 100)); Check("a road crosses farther on: sign stays", c.Net.Edges.Count > edges && Where(c, Look.SgEncinitas).DistanceTo(Q(150, 0)) < 1); SimTest.Road(c, RoadKind.Road, Q(152, -100), Q(152, 100)); var at = Where(c, Look.SgEncinitas); var hit = Find(c, Look.SgEncinitas); Check("a road crosses right under it: it moves clear", hit != null && MathF.Abs(at.Y - O.Y) < 0.5f && MathF.Abs(at.X - O.X - 152) is > 11 and < 40, $"{at.X - O.X:0.0} m along, {(hit is { } h ? $"{MathF.Min(h.s - h.e.CutA, h.e.Length - h.e.CutB - h.s):0.0} m from the junction" : "gone")}");
		c.Undo(); Check("that undone, it is back in its place", Where(c, Look.SgEncinitas).DistanceTo(Q(150, 0)) < 1); foreach (var e in c.Net.Edges.Values.Where(e => MathF.Abs(e.C.At(e.Length / 2).X - O.X - 230) < 2).ToList()) c.Bulldoze(e); Check("the crossing goes, the road is one again", Where(c, Look.SgEncinitas).DistanceTo(Q(150, 0)) < 1 && c.Net.Edges.Count == edges, $"{c.Net.Edges.Count} roads");
		var on = Find(c, Look.SgEncinitas).Value.e; c.Bulldoze(on); Check("torn down with its road", Find(c, Look.SgEncinitas) == null && !c.HasUnique(Look.SgEncinitas)); c.Undo(); Check("and both come back", Where(c, Look.SgEncinitas).DistanceTo(Q(150, 0)) < 1);
		was = c.Money; var g = Find(c, Look.SgEncinitas).Value; c.RemoveSign(g.e, g.q); Check("taken down alone", Find(c, Look.SgEncinitas) == null && c.Net.Edges.ContainsKey(g.e.Id) && was > c.Money, $"{was - c.Money:N0}"); c.Undo(); Check("undone", Where(c, Look.SgEncinitas).DistanceTo(Q(150, 0)) < 1 && Math.Abs(c.Money - was) < 1);
	}

	/// <summary>All twenty over streets of one city, saved and opened again. And what the player sees: as many signs as there are.</summary>
	void Saved()
	{
		var c = Checks.Flat(); var all = Special.Tray(Special.Signs).ToList(); for (int i = 0; i < all.Count; i++) { SimTest.Road(c, all[i].Median ? RoadKind.Boulevard : i % 3 == 0 ? RoadKind.Road : RoadKind.Road4, Q(0, i * 60), Q(200, i * 60)); var e = c.Net.Nearest(Q(100, i * 60), 6, out float s); string no = c.AddSign(e, s, all[i].Look, all[i].Many ? "OCEAN HILLS" : null); if (no != null) Check($"{all[i].Look} stands", false, no); } var l = c.Net.Signed.SelectMany(e => e.Signs.Select(q => (e.Id, q))).OrderBy(x => x.Id).ToList(); Check("all of them stand", l.Count == all.Count, $"{l.Count} of {all.Count}");
		var b = SaveGame.Bytes(c); var d = SaveGame.FromBytes(b); var m = d.Net.Signed.SelectMany(e => e.Signs.Select(q => (e.Id, q))).OrderBy(x => x.Id).ToList(); Check("saved and opened: the same signs", l.SequenceEqual(m), $"{m.Count}"); var v = new SignView(); AddChild(v); v.Init(d); Check("all are shown", v.Count == all.Count, $"{v.Count}"); d.Bulldoze(d.Net.Signed[0]); Check("one less is shown", v.Count == all.Count - 1, $"{v.Count}"); d.Undo(); Check("and shown again", v.Count == all.Count, $"{v.Count}");
		foreach (var q in v.GetChildren().OfType<MeshInstance3D>().Take(1)) { var p = q.GlobalPosition; Check("a click on it finds it", v.Pick(p + new Vector3(30, 7, 3), new Vector3(-1, 0, -0.1f).Normalized(), 200) != null || v.Pick(p + new Vector3(3, 7, 30), new Vector3(-0.1f, 0, -1).Normalized(), 200) != null); Check("a click on the road under it does not", v.Pick(p + new Vector3(12, 1.5f, 12), new Vector3(-0.7f, 0.0f, -0.7f).Normalized(), 200) == null); }
	}
}
