using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>
/// Two one-way roads that become one two-way road, streets and highways, drawn with the road tool as a player does it. between: both one-way roads are there, some way apart, and get joined to the end of the two-way
/// road one after the other. open: they are drawn from that end out to open ground, the first one straight ahead. Each has to end in the half its traffic uses, without crossing the other. --old 1 as in 7.2.
/// Headless; with a window and --out folder also pictures from above (--only Highway2+HighwayNarrow).
/// </summary>
public partial class HalfJoin : Node3D
{
	int _bad, _all; static Vector2 O = new(4000, 4000); static Vector2 Q(float x, float z) => O + new Vector2(x, z);
	static readonly (RoadKind two, RoadKind one)[] Kinds = { (RoadKind.Highway2, RoadKind.HighwayNarrow), (RoadKind.Highway2, RoadKind.Highway), (RoadKind.Highway2, RoadKind.Ramp), (RoadKind.Highway1, RoadKind.HighwayNarrow), (RoadKind.Highway1, RoadKind.Ramp), (RoadKind.Road4, RoadKind.OneWay), (RoadKind.Road4, RoadKind.OneWay3), (RoadKind.Road, RoadKind.OneWay), (RoadKind.Street, RoadKind.OneWay), (RoadKind.Avenue, RoadKind.OneWay), (RoadKind.Boulevard, RoadKind.OneWay3), (RoadKind.Avenue, RoadKind.Ramp), (RoadKind.Road4, RoadKind.Ramp) };
	public override async void _Ready() { try { BuildingFactory.Init(); if (ShotRig.Arg("out", "") is { Length: > 0 } dir) await Pictures(dir); else if (ShotRig.Arg("part") == "undo") Undos(); else All(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GetTree().Quit(); }
	static void Say(bool ok, string s) => GD.Print((ok ? "ok   " : "BAD  ") + s);

	void All()
	{
		Halves.Old = ShotRig.Arg("old") == "1"; string only = ShotRig.Arg("only", ""); foreach (var (two, one) in Kinds)
		{
			if (only != "" && only != $"{two}+{one}") continue; int bad = _bad, all = _all; var why = new Dictionary<string, int>();
			foreach (bool open in new[] { false, true }) foreach (var mode in new[] { RoadMode.Straight, RoadMode.Curve }) foreach (float gap in new[] { 26f, 44, 80 }) foreach (float side in new[] { 0f, 25, -25 }) foreach (bool leaveFirst in new[] { true, false })
			{
				if (open && side != 0) continue; _all++; string no = One(two, one, mode, open, gap, side, leaveFirst, out var c); if (no == null) continue; _bad++; if (ShotRig.Arg("why") == "1") GD.Print($"   gap {gap}, side {side}, {(leaveFirst ? "leaving" : "arriving")} first, {(open ? "open" : "between")} {mode}: {no}: " + string.Join("  ", c.Net.Edges.Values.OrderBy(e => e.Id).Select(e => $"{e.T.Kind} {e.C.A.X - O.X:0},{e.C.A.Y - O.Y:0}>{e.C.B.X - O.X:0},{e.C.B.Y - O.Y:0}{(e.C.IsArc ? $" R{e.C.R:0}" : "")}"))); string k = $"{(open ? "open" : "between")} {mode}: {no}"; why[k] = why.GetValueOrDefault(k) + 1;
			}
			Say(_bad == bad, $"{two} + {one}: {_all - all - (_bad - bad)} of {_all - all} good"); foreach (var (k, n) in why.OrderByDescending(x => x.Value).Take(6)) GD.Print($"       {n}x {k}");
		}
		GD.Print(_bad == 0 ? "HALVES JOIN" : $"{_bad} PROBLEMS of {_all}");
	}
	/// <summary>The two-way road comes from the south and ends at Q(0, 0). Northbound traffic leaves it on the east side, the other one-way road arrives on the west side. Null when all is well.</summary>
	string One(RoadKind two, RoadKind one, RoadMode mode, bool open, float gap, float side, bool leaveFirst, out City c)
	{
		c = Checks.Flat(); var view = new RoadView(); AddChild(view); view.Init(c.Net, c.Hf); string said = ""; var t = new RoadTool(c, view, this, (s, _) => said += s + ". ") { Kind = one, Mode = mode, SnapAngle = false, SnapGrid = false, SnapGuides = false }; t.Enter(); Draw(c, t, two, one, open, gap, side, leaveFirst); t.Exit(); view.QueueFree(); return Judge(c, one, gap, side, open) is { } no ? no + (said != "" ? " (" + said.Trim() + ")" : "") : null;
	}
	static Action<City> Second;
	/// <summary>Every road and the ground around it, to compare before and after.</summary>
	static string Print(City c) { var l = c.Net.Edges.Values.Select(e => $"{e.T.Kind} {e.C.A.X:0.0},{e.C.A.Y:0.0}>{e.C.B.X:0.0},{e.C.B.Y:0.0} {e.Length:0.0} {e.A.Y:0.00} {e.B.Y:0.00}").OrderBy(q => q, StringComparer.Ordinal).ToList(); double h = 0; for (int i = 0; i < c.Hf.H.Length; i++) h += c.Hf.H[i] * (1 + i % 97); return string.Join("; ", l) + $" ground {h:0.0}"; }
	/// <summary>The second road moves the first one over into its half: one step back takes the second road away, puts the first one back where it was, and the money comes back.</summary>
	void Undos()
	{
		foreach (var (two, one) in Kinds) foreach (bool open in new[] { false, true }) foreach (bool leaveFirst in new[] { true, false })
		{
			_all++; var c = Checks.Flat(); c.Free = false; c.Money = 90000000; var view = new RoadView(); AddChild(view); view.Init(c.Net, c.Hf); var t = new RoadTool(c, view, this, (s, _) => { }) { Kind = one, Mode = RoadMode.Straight, SnapAngle = false, SnapGrid = false, SnapGuides = false }; t.Enter(); string was = null; double money = 0; Second = q => { was = Print(q); money = q.Money; };
			Draw(c, t, two, one, open, 44, 0, leaveFirst); Second = null; t.Exit(); string built = Print(c); string back = c.Undo(); string now = Print(c); bool ok = built != was && back != null && now == was && Math.Abs(c.Money - money) < 1; view.QueueFree(); if (!ok) { _bad++; GD.Print($"BAD  {two} + {one}, {(open ? "open" : "between")}, {(leaveFirst ? "leaving" : "arriving")} first: undo says {back}, {(built == was ? "nothing was built, " : "")}{(now == was ? "roads as before" : "roads differ")}, money off by {c.Money - money:0}"); if (ShotRig.Arg("why") == "1") GD.Print("   was " + was + "\n   now " + now); }
		}
		GD.Print(_bad == 0 ? $"UNDO GOOD: {_all} of {_all}" : $"{_bad} PROBLEMS of {_all}");
	}
	static void Draw(City c, RoadTool t, RoadKind two, RoadKind one, bool open, float gap, float side, bool leaveFirst)
	{
		SimTest.Road(c, two, Q(0, 260), Q(0, 0)); float far = 130, h = gap / 2; if (!open) { SimTest.Road(c, one, Q(side + h, -far), Q(side + h, -far - 160)); SimTest.Road(c, one, Q(side - h, -far - 160), Q(side - h, -far)); }
		foreach (bool leave in new[] { leaveFirst, !leaveFirst }) { bool first = leave == leaveFirst; if (!first) Second?.Invoke(c); var end = End(c); var tip = open ? first ? Q(0, -far) : Q(leave ? gap : -gap, -far) : Q(side + (leave ? h : -h), -far); var (a, b) = leave ? (end, tip) : (tip, end); t.Hover(a, false); t.Click(a, true); t.Click(a, false); t.Hover(b, false); t.Click(b, true); t.Click(b, false); t.Cancel(); t.Cancel(); t.Cancel(); }
	}
	/// <summary>Where the two-way road ends now: a first road that goes off at an angle may have rounded the corner.</summary>
	static Vector2 End(City c) => c.Net.Edges.Values.Where(e => !e.T.OneWay).SelectMany(e => new[] { e.A.P, e.B.P }).Where(p => MathF.Abs(p.X - O.X) < 100 && MathF.Abs(p.Y - O.Y) < 280).OrderBy(p => p.Y).First();
	static string Judge(City c, RoadKind one, float gap, float side, bool open)
	{
		var n = c.Net.NearestNode(End(c), 1); if (n == null || n.Legs.Length != 3) return $"{n?.Legs.Length ?? 0} roads meet at the end"; int main = Array.FindIndex(n.Legs, l => !l.E.T.OneWay), go = Array.FindIndex(n.Legs, l => l.E.T.OneWay && l.E.A == n), come = Array.FindIndex(n.Legs, l => l.E.T.OneWay && l.E.B == n);
		if (main < 0 || go < 0 || come < 0) return "not one road each way"; if (!n.May(main, go) || !n.May(come, main)) return "no way through"; if (n.Control is NodeControl.Signals or NodeControl.Stop or NodeControl.AllStop) return "somebody has to stop"; float a = n.Legs[go].At(0).X - n.P.X, b = n.Legs[come].At(0).X - n.P.X; if (a < 1.5f || b > -1.5f) return "not in their own halves";
		// Both roads up to where the drawing ended: never closer than their asphalt lies apart, never on the wrong side of each other, no swing beyond where they have to go.
		List<Vector2> Way(RoadEdge e, bool on) { var l = new List<Vector2>(); var at = n; while (e != null && l.Count < 200) { bool s0 = e.A == at; for (float s = 0; s < e.Length; s += 3) l.Add(e.C.At(s0 ? s : e.Length - s)); at = e.Other(at); var was = e; e = at.Edges.Count == 2 ? at.Edges.First(x => x != was) : null; } return l; }
		var g = Way(n.Legs[go].E, true); var k = Way(n.Legs[come].E, false); float need = RoadType.Of(one) is var ty ? Math.Min(ty.Fwd * ty.LaneW + 1.35f, ty.Asphalt * 2 - 0.35f) : 0; /* lanes and edge lines clear of each other; shoulders may touch where they part */ foreach (var p in g) { var q = k.OrderBy(x => x.DistanceSquaredTo(p)).First(); if (p.X < q.X - 0.1f && MathF.Abs(p.Y - q.Y) < 5) return "they cross each other"; if (q.DistanceTo(p) < need - 0.35f) return "they lie in each other"; }
		float lo = Math.Min(0, side - gap / 2) - 12, hi = Math.Max(0, side + gap / 2) + 12; if (open) (lo, hi) = (-gap - 12, gap + 12); if (g.Concat(k).Where(p => p.Y > O.Y - 125).Any(p => p.X - O.X < lo || p.X - O.X > hi)) return "swings out";
		return c.Net.Edges.Values.Any(e => e.T.OneWay && e.C.IsArc && e.C.R < 24) ? "a very tight bend" : null;
	}

	SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
	async Task Wait(double s) { double t = 0; while (t < s) { await Frame(); t += Math.Min(0.1, GetProcessDeltaTime()); } }
	async Task Pictures(string dir)
	{
		System.IO.Directory.CreateDirectory(dir); DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(900, 1000)); O = new(3000, 3000); string only = ShotRig.Arg("only", "Highway2+HighwayNarrow,Road4+OneWay"); var names = only.Split(',');
		Game.TestCity = () => { var c = City.Founded(Difficulty.Relaxed, 4); c.Name = "Halves"; c.CivicSize = BuildingFactory.CivicSize; c.NameMaker = Names.Make; c.Free = true; c.ChapterDay = 1; for (int i = 0; i < c.Hf.H.Length; i++) c.Hf.H[i] = 14; c.Prepare(); return c; };
		var g = new Game(); AddChild(g); while (g.Life == null || g.Busy) await Frame(); var c = g.City; while (c.Current is { } m) c.Answer(m, 0); c.Paused = true; g.Hud.Visible = false; g.HoldHour = 13; Gfx.Set((GfxPreset)3); int no = 0;
		foreach (string name in names) foreach (string how in ShotRig.Arg("how", "between,open").Split(',')) foreach (int old in new[] { 1, 0 })
		{
			if (ShotRig.Arg("now") == "1" && old == 1) continue; O = new(2400 + 330 * (no % 5), 2500 + 700 * (no / 5)); no++; var v = name.Split('+'); Halves.Old = old == 1; var t = g.RoadT; t.Kind = Enum.Parse<RoadKind>(v[1]); t.Mode = RoadMode.Straight; t.SnapAngle = t.SnapGrid = t.SnapGuides = false; g.SetTool(t); Draw(c, t, Enum.Parse<RoadKind>(v[0]), t.Kind, how == "open", 44, 0, how == "open"); g.SetTool(null); Halves.Old = false;
			GD.Print($"{name} {how} {(old == 1 ? "before" : "now")}: {Judge(c, t.Kind, 44, 0, how == "open") ?? "good"}"); foreach (var (what, dist, z) in new[] { ("", 210f, -45f), (" near", 75, -12) }) { g.Rig.Focus = new Vector3(O.X, 14, O.Y + z); g.Rig.Dist = dist; g.Rig.Pitch = 1.45f; g.Rig.Yaw = 0; g.Rig.Jump(); await Wait(2.2); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(dir, $"{name} {how} {(old == 1 ? "before" : "now")}{what}.png")); }
		}
	}
}