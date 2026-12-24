using System;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Moves placed buildings about: they keep what they were, take their track along, cost a fifth, and undo puts everything back.</summary>
public partial class MoveTest : Node
{
    int _bad; void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    public override void _Ready() { try { All(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "MOVING GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }
    void All()
    {
        var c = City.Founded(Difficulty.Relaxed, 4); c.CivicSize = BuildingFactory.CivicSize; c.NameMaker = Names.Make; c.ChapterDay = 1; c.Money = 9e8; for (int i = 0; i < c.Hf.H.Length; i++) c.Hf.H[i] = 14; c.Prepare(); const float ox = 3000, oz = 4096; SimTest.StarterTown(c, ox, oz);
        var b = SimTest.Civic(c, Look.FireStation, new Vector2(ox + 230, oz - 150)); for (int i = 0; i < 8; i++) c.StepDay(); string name = b.Name; var at = b.Center; double money = c.Money; var pl = c.PlanMove(b, new Vector2(ox + 230, oz + 160)); Check("a new spot is found", pl.Error == null, pl.Error ?? ""); double cost = pl.Cost; var n = c.Move(pl); Check("it moved", n != null && n.Center.DistanceTo(at) > 150 && c.Buildings.Values.Count(x => x.Look == Look.FireStation) == 1, $"{n?.Center.DistanceTo(at):0} m"); Check("same name", n.Name == name, n.Name); Check("for a fifth of the price", Math.Abs(cost - c.PriceOf(b.Civic) * 0.2) < 1 && Math.Abs(money - c.Money - cost) < 1, City.Usd(cost)); for (int i = 0; i < 8; i++) c.StepDay(); Check("and opens again", n.State == BuildState.Active && c.CovFire[W.SimIndex(n.Center.X, n.Center.Y)] > 0.3f && c.CovFire[W.SimIndex(at.X, at.Y)] < 0.95f, $"cover {c.CovFire[W.SimIndex(n.Center.X, n.Center.Y)]:0.00}");
        pl = c.PlanMove(n, n.Center + new Vector2(8, 0)); Check("a small step on its own ground is allowed", pl.Error == null, pl.Error ?? ""); string w = c.Undo(); Check("undo puts it back", w == "move" && c.Buildings.Values.Single(x => x.Look == Look.FireStation).Center.DistanceTo(at) < 0.1f, w);
        var t = SimTest.Civic(c, Look.TrainStation, new Vector2(ox + 340, oz + 520)); int tracks = c.Rail.Edges.Count; for (int i = 0; i < 8; i++) c.StepDay(); City.Placement to = null; for (int k = 0; k < 400 && (to == null || to.Error != null || to.Quad[0].DistanceTo(t.Ground[0]) < 200); k++) to = c.PlanMove(t, new Vector2(ox + 40 + k % 20 * 48, oz - 560 + k / 20 * 36)); Check("a station finds a new spot", to.Error == null, to.Error ?? ""); var t2 = c.Move(to); Check("its track comes along", t2 != null && c.Rail.Edges.Count == tracks && c.Rail.Nearest(City.TrackPoint(t2), 3, out _) != null && c.Rail.Nearest(City.TrackPoint(t), 3, out _) == null, $"{c.Rail.Edges.Count} pieces"); c.Undo(); Check("and goes back", c.Rail.Edges.Count == tracks && c.Rail.Nearest(City.TrackPoint(t), 3, out _) != null, ""); c.Free = true; var f = c.PlaceFree(Look.OfficeTower, 7, 3, 3, new Vector2(ox + 500, oz + 900), 0.4f, 5, 5, true); var g = c.MoveFree(f, new Vector2(ox + 700, oz + 900), 1.1f); Check("dev mode moves anything, turned any way", g != null && g.Center.DistanceTo(new Vector2(ox + 700, oz + 900)) < 1 && g.Spec == f.Spec, ""); while (c.Undo() != null) { } Check("undoing everything leaves the town as it was", c.Buildings.Count == 0 && c.Rail.Edges.Count == 0, "");
    }
}
