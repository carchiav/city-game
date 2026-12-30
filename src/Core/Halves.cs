using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// Where a two-way road ends and goes on as two one-way roads, one each way. Each of them begins (or ends) in the half of the two-way road that its traffic uses, side by side with the other, and not in the middle of
/// it. The same for streets, highways and ramps. A one-way road that was built down the middle moves over into its half as soon as the other one comes.
/// </summary>
public static class Halves
{
	/// <summary>As up to 7.2, for tests: only streets that meet an avenue or a boulevard know halves.</summary>
	public static bool Old;
	/// <summary>The two-way road that ends here, or null where none does, or more than one.</summary>
	public static RoadEdge Main(RoadNode n)
	{
		RoadEdge m = null; if (Old || n.Edges.Count > 3) return null; foreach (var e in n.Edges) { if (e.T.IsPath || e.T.IsRail || e.A == e.B) return null; if (e.T.OneWay) continue; if (m != null) return null; m = e; } return m;
	}
	/// <summary>How far beside the middle of the two-way road the middle of the one-way road lies: over the lanes that it carries on, but never so near that the two one-way roads lie in each other.</summary>
	public static float Beside(RoadType two, RoadType one) => two.MedianHalf > 0 && !two.Fast && !one.Fast ? Math.Max((two.MedianHalf + two.Asphalt - two.Parking) / 2, one.Half) : two.Fast || one.Fast ? one.Asphalt /* side by side, so that no strip of land lies between them where they begin */ : Math.Max(two.MedianHalf + two.Fwd * two.LaneW * 0.5f, one.Asphalt);
	/// <summary>Where a one-way road of this type belongs that leaves here (or arrives), and which way its traffic goes there.</summary>
	public static (Vector2 at, Vector2 dir)? Spot(RoadNode n, RoadType one, bool leave)
	{
		if (Main(n) is not { } m) return null; var d = m.A == n ? -m.C.Dir(0) : m.C.Dir(m.Length); if (!leave) d = -d; return (n.P + Curve2.RightOf(d) * Beside(m.T, one), d);
	}
	/// <summary>The one-way road that leaves here, or the one that arrives.</summary>
	public static RoadEdge Way(RoadNode n, bool leave) => n.Edges.FirstOrDefault(e => e.T.OneWay && (e.A == n) == leave);
	/// <summary>Whether this one-way road goes on from the end of a two-way road, but not in its own half.</summary>
	public static bool Astray(RoadNode n, RoadEdge e)
	{
		bool leave = e.A == n; return e.T.OneWay && Spot(n, e.T, leave) is { } s && (leave ? e.C.Dir(0) : e.C.Dir(e.Length)).Dot(s.dir) > 0.5f && (leave ? e.C.A : e.C.B).DistanceTo(s.at) > 0.6f;
	}
}

public sealed partial class City
{
	/// <summary>Bends the end of a one-way road over into its half of the two-way road that it goes on from. The rest of it stays where it is. False, and nothing has changed, where that does not fit.</summary>
	public bool IntoHalf(RoadNode n, RoadEdge strand)
	{
		if (!Halves.Astray(n, strand)) return false; bool leave = strand.A == n; var (at, dir) = Halves.Spot(n, strand.T, leave).Value;
		var chain = new List<RoadEdge> { strand }; var o = strand.Other(n); float len = strand.Length; while (len < 170 && o.Edges.Count == 2 && !o.Outside && chain.Count < 12) { var x = o.Edges[0] == chain[^1] ? o.Edges[1] : o.Edges[0]; if (x.T != strand.T || (leave ? x.A : x.B) != o || chain.Contains(x)) break; chain.Add(x); len += x.Length; o = x.Other(o); }
		var area = new Rect2(n.P, Vector2.Zero).Grow(120); foreach (var e in chain) area = area.Merge(e.C.Bounds(120)); var u = Begin("upgrade", area); RoadNode cut = null; const float Most = 130;
		if (len > Most + 30) { float far = 0; for (int i = 0; i < chain.Count; i++) { var e = chain[i]; if (far + e.Length < Most) { far += e.Length; continue; } float s = Most - far; if (s > 12 && e.Length - s > 12) { cut = Net.Split(e, leave ? s : e.Length - s); e = cut.Edges.First(x => (leave ? x.B : x.A) == cut); chain.RemoveRange(i, chain.Count - i); chain.Add(e); o = cut; } else { chain.RemoveRange(i + 1, chain.Count - i - 1); o = leave ? e.B : e.A; } break; } }
		var last = chain[^1]; var q = leave ? last.C.B : last.C.A; var dq = leave ? last.C.Dir(last.Length) : last.C.Dir(0); var gone = chain.ToHashSet(); bool tied = o.Edges.Any(e => !gone.Contains(e)); float Up(RoadNode x) => Math.Max(0, x.Y - Math.Max(W.Water, Hf.Sample(x.P.X, x.P.Y)));
		var way = leave ? PathMaker.Smooth(at, dir, q, dq) : PathMaker.Smooth(q, dq, at, dir); RoadPlan plan = null; if (way != null)
		{
			Planner.Ignore = gone; plan = Planner.Plan(way, strand.T, leave ? Up(n) : Up(o), leave ? Up(o) : Up(n), leave ? n.P : tied ? o.P : null, leave ? tied ? o.P : null : n.P); Planner.Ignore = null;
			if (!plan.Ok || plan.Demolished > 0 || plan.Cross.Any(c => !c.Over && c.S > 1 && c.S < plan.Length - 1) || plan.Cross.Count(c => !c.Over) != (tied ? 2 : 1)) plan = null;
		}
		if (plan == null) { if (cut != null) Net.TryMerge(cut); Net.Commit(); return false; }
		Spend(u, 0); var ends = new[] { (n, n.Links, strand.Id), (o, o.Links, last.Id) }; var opt = strand.Opt | last.Opt & (RoadOpt.TurnA | RoadOpt.TurnB); string name = strand.Name; float wear = strand.Wear; Net.Swap(chain); var news = Planner.Build(plan); foreach (var e in news) if (Net.Edges.ContainsKey(e.Id)) { e.Name = name; e.Wear = wear; e.Opt = opt; }
		foreach (var (x, links, was) in ends) if (links.Length > 0 && Net.Nodes.ContainsKey(x.Id) && x.Edges.FirstOrDefault(e => news.Contains(e)) is { } now) { x.Links = links; RoadNetwork.Rename(x, was, now.Id); Net.SetLinks(x, x.Links); }
		if (cut != null && Net.Nodes.ContainsKey(cut.Id)) Net.TryMerge(cut); Net.Commit(); AfterRoads(news, u); return true;
	}
}