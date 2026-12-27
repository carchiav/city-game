using System; using System.Linq; using Godot;
namespace CityGame;
/// <summary>--city file --node 52 (or --x --z) --hours 8,12,17: what every arm of a junction with lights needs and gets: traffic by where it goes, seconds of green, how full it is.</summary>
public partial class Greens : Node
{
    public override void _Ready() { try { All(); } catch (Exception e) { GD.Print("BAD  stopped: " + e); } GetTree().Quit(); }
    void All()
    {
        var c = SaveGame.Load(ShotRig.Arg("city")); while (c.Current is { } m) c.Answer(m, 0); Junctions.OldShares = ShotRig.Arg("old") == "1"; c.TrafficNow(); var n = ShotRig.Arg("node") is { Length: > 0 } id ? c.Net.Nodes[int.Parse(id)] : c.Net.Nodes.Values.Where(x => x.Control == NodeControl.Signals).OrderBy(x => x.P.DistanceTo(new Vector2(float.Parse(ShotRig.Arg("x")), float.Parse(ShotRig.Arg("z"))))).First(); int k = n.Legs.Length; var L = n.Legs;
        GD.Print($"node {n.Id} at {n.P}, {n.Control}, set {n.Set}, splits {SignalPhase.Splits(n, 0)} {SignalPhase.Splits(n, 1)}, lanes by hand {string.Join(" ", Enumerable.Range(0, k).Select(i => n.Linked(i)))}; turns known {n.Turn.Length == k * k}");
        for (int i = 0; i < k; i++) GD.Print($"   arm {i}: {L[i].E.Name} {L[i].E.Id} {L[i].E.T.Kind}, {L[i].E.Length:0} m, arrives {L[i].CanArrive} leaves {L[i].CanLeave}, group {SignalPhase.Group(n, i)} first {SignalPhase.First(n, i)}, lanes {(L[i].CanArrive ? L[i].E.CarLanes(L[i].Way) : 0)}, at the line {(L[i].CanArrive ? Lanes.AtLine(L[i].E, L[i].Way) : 0)}, pocket {L[i].CanArrive && Lanes.Pocket(L[i].E, L[i].Way)}, heads {L[i].Dir(0)}");
        for (int i = 0; i < k; i++) if (L[i].CanArrive) { float all = Enumerable.Range(0, k).Sum(j => j == i || !L[j].CanLeave ? 0 : n.Turn[i * k + j]); GD.Print($"   from {i}: " + string.Join(", ", Enumerable.Range(0, k).Where(j => j != i && L[j].CanLeave).Select(j => $"to {j} {n.Turn[i * k + j] / Math.Max(0.01f, all) * 100:0}% ({(-L[i].Dir(0)).Cross(L[j].Dir(0)):0.0})")) + $"; left share {Junctions.LeftShare(n, i, out _, null):0.00}"); }
        GD.Print($"   as saved, {c.Hour:0.0} o'clock: round {n.Cycle:0} s, " + string.Join(", ", Enumerable.Range(0, k).Where(i => L[i].CanArrive).Select(i => $"arm {i} green {SignalPhase.GreenFor(n, i):0} s, waiting {L[i].E.Queue[L[i].Way] * Junctions.Real:0}")));
        foreach (float h in ShotRig.Arg("hours", "8,12,17").Split(',').Select(float.Parse))
        {
            c.SetHour(h); c.WarmUp(); foreach (var (x, l) in c.InStep(h, true)) if (x == n) { n.Cycle = l.Round.Cycle; n.Green = l.Round.Green; n.Left0 = l.Round.Left0; n.Left1 = l.Round.Left1; } var q = new float[16]; var cap = new float[16]; for (int i = 0; i < k; i++) q[i] = L[i].CanArrive ? Junctions.Flow(L[i].E, L[i].Way, h) : 0; Junctions.Capacity(n, q, cap); var own = SignalPhase.Plan(n, q);
            GD.Print($"   {h}:00: round {n.Cycle:0} s (alone it would take {own.cycle:0})"); for (int i = 0; i < k; i++) if (L[i].CanArrive) GD.Print($"      arm {i} {L[i].E.Name}: green {SignalPhase.GreenFor(n, i):0} s; {q[i] * Junctions.Real:0} cars an hour come, {cap[i] * Junctions.Real:0} get through, {q[i] / cap[i]:0.00} full, waiting {L[i].E.Queue[L[i].Way] * Junctions.Real:0}");
        }
    }
}