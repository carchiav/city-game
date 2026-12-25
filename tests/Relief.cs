using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Where a city loses the most time in traffic, and which junctions the queues start at (--city file --days 32).
/// With --list file (tests/relief.txt for Harbor Mesa, tests/relief_plus.txt for Harbor Mesa Plus): does the road work on that list with the tools a player has, and leaves out what is not there any more, was changed, or would cost a service or more than four buildings.
/// With --rounds n: looks for such work itself, at the front of the longest queues; --note file writes the list. Then --nights n lets the queues settle, --days n lets the city live on,
/// --every n sees to power, water, garbage and services that often, and --name x saves it (--to file: a copy of the save).</summary>
public partial class Relief : Node
{
    City _c; readonly Dictionary<(int, int), float> _full = new();
    public override void _Ready() { try { All(); } catch (Exception e) { GD.Print("BAD  stopped: " + e); } GetTree().Quit(); }
    static string At(Vector2 p) => $"({p.X:0},{p.Y:0})";
    /// <summary>Seconds a day that everybody together loses on this road in one direction, against an empty road.</summary>
    static double Lost(RoadEdge e, int w) => e.Cars[w] * (double)Math.Max(0, e.Time[w] - e.FreeTime * (1 + 0.35f * e.Wear) - 9);
    IEnumerable<(RoadEdge e, int w)> Ways() => _c.Net.Edges.Values.Where(e => !e.T.IsPath && !e.T.IsRail).SelectMany(e => Enumerable.Range(0, e.T.OneWay ? 1 : 2).Select(w => (e, w)));
    /// <summary>How full of waiting cars each road gets through the day: 1 when the queue reaches back to the junction before.</summary>
    void Look() { foreach (var (e, w) in Ways()) { float q = e.Queue[w] * Junctions.Room * Junctions.Real / (Math.Max(4, e.Length - (w == 0 ? e.CutB : e.CutA)) * Math.Max(1, e.T.Lanes(w))); if (q > _full.GetValueOrDefault((e.Id, w))) _full[(e.Id, w)] = q; } }
    /// <summary>Follows a queue forward to the road it starts on.</summary>
    (RoadEdge e, int w) Head(RoadEdge e, int w)
    {
        var seen = new HashSet<(int, int)>(); while (seen.Add((e.Id, w)) && e.Blocked[w] > 0.12f)
        {
            var n = w == 0 ? e.B : e.A; int k = n.Legs.Length, i = Array.FindIndex(n.Legs, l => l.E == e && l.Way == w); if (i < 0 || k < 2) break; if (k == 2) { var o = n.Legs[1 - i]; w = o.AtStart ? 0 : 1; e = o.E; continue; } if (n.Turn.Length != k * k) break; float all = 0, most = 0.02f; int to = -1; for (int j = 0; j < k; j++) all += n.Turn[i * k + j]; if (all <= 0) break;
            for (int j = 0; j < k; j++) { if (j == i || !n.Legs[j].CanLeave) continue; int ow = n.Legs[j].AtStart ? 0 : 1; float v = n.Turn[i * k + j] / all * Mathf.SmoothStep(0.75f, 1f, _full.GetValueOrDefault((n.Legs[j].E.Id, ow))); if (v > most) { most = v; to = j; } } if (to < 0) break; w = n.Legs[to].AtStart ? 0 : 1; e = n.Legs[to].E;
        }
        return (e, w);
    }
    string Arm(RoadEdge e, int w)
    {
        var n = w == 0 ? e.B : e.A; int leg = Array.FindIndex(n.Legs, l => l.E == e && l.Way == w); var qa = new float[Math.Max(16, n.Legs.Length)]; var qp = new float[qa.Length]; var ca = new float[qa.Length]; var cp = new float[qa.Length]; for (int i = 0; i < n.Legs.Length; i++) if (n.Legs[i].CanArrive) { qa[i] = Junctions.Flow(n.Legs[i].E, n.Legs[i].Way, Junctions.Am + 0.5f); qp[i] = Junctions.Flow(n.Legs[i].E, n.Legs[i].Way, Junctions.Pm + 0.5f); }
        if (n.Legs.Length > 16 || leg < 0) return "?"; Junctions.Capacity(n, qa, ca, true); Junctions.Capacity(n, qp, cp, true); int k = n.Legs.Length; bool known = n.Turn.Length == k * k; float left = Junctions.LeftShare(n, leg, out _, qp); string To(int i) { float all = 0; if (!known) return ""; for (int j = 0; j < k; j++) all += n.Turn[i * k + j]; return all <= 0 ? "" : " to " + string.Join("/", Enumerable.Range(0, k).Where(j => j != i && n.Legs[j].CanLeave).Select(j => $"{Mathf.RadToDeg(n.Legs[j].Angle):0}° {n.Turn[i * k + j] / all:0%}")); }
        return $"{e.T.Kind} {e.Name} {At(e.C.At(e.Length / 2))} {e.Length:0} m to {At(n.P)}: {e.Time[w]:0} s instead of {e.FreeTime:0}, {e.Cars[w]:0} cars {e.Trucks[w]:0} trucks, left {left:0%}{(Lanes.Pocket(e, w) ? " pocket" : "")}, queue {_full.GetValueOrDefault((e.Id, w)):0.0}, blocked {e.Blocked[w]:0.00}{(e.Has(RoadOpt.Tram) ? " tram" : "")}{(e.Has(RoadOpt.BusLane) ? " bus lane" : "")}{(e.AnyBridge ? " bridge" : "")} | {n.Shape} {n.Control}{(n.Set != 0 ? "*" : "")}{(n.Links.Length > 0 ? " lanes by hand" : "")}: {string.Join(", ", n.Legs.Select((l, j) => $"{(j == leg ? ">" : "")}{l.E.T.Kind} {Mathf.RadToDeg(l.Angle):0}° {l.E.Length:0} m {(l.CanArrive ? $"{qa[j]:0}/{ca[j]:0} {qp[j]:0}/{cp[j]:0}{(Lanes.Pocket(l.E, l.Way) ? " pocket" : "")}{To(j)}" : "out")}"))}";
    }
    // ------------------------------------------------------------ what a player would do there

    readonly List<string> _done = new(); int _lost;
    static string N(float v) => v.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
    /// <summary>Waiting at a junction in the two rush hours, all arms together, for the traffic that was there before anything changed.</summary>
    static double Wait(RoadNode n, float[] qa, float[] qp, int arm, out float full)
    {
        var ca = new float[16]; var cp = new float[16]; Junctions.Capacity(n, qa, ca, true); Junctions.Capacity(n, qp, cp, true); double sum = 0; full = 0; for (int i = 0; i < n.Legs.Length; i++) { if (!n.Legs[i].CanArrive) continue; sum += qa[i] * (double)Junctions.Wait(qa[i] / ca[i], ca[i], 0) + qp[i] * (double)Junctions.Wait(qp[i] / cp[i], cp[i], 0); if (i == arm) full = Math.Max(qa[i] / ca[i], qp[i] / cp[i]); } return sum;
    }
    /// <summary>The next bigger road: first the same one with its parking painted over, then a wider one.</summary>
    static RoadKind? Bigger(RoadType t) => t.Wider ?? t.Kind switch { RoadKind.Street => RoadKind.Road, RoadKind.RoadWide => RoadKind.Road4Wide, RoadKind.Road4Wide => RoadKind.BoulevardWide, RoadKind.AvenueWide => RoadKind.BoulevardWide, _ => null };
    RoadNode NodeAt(Vector2 p) => _c.Net.Nodes.Values.Where(n => n.Legs.Length > 2).OrderBy(n => n.P.DistanceSquaredTo(p)).FirstOrDefault(n => n.P.DistanceTo(p) < 3);
    /// <summary>One change, with the tools a player has. False when it isn't possible, isn't what the list says any more, or costs too many buildings.</summary>
    bool Do(string what, Vector2 at, string was, string to)
    {
        if (what == "road")
        {
            var e = _c.Net.Edges.Values.OrderBy(x => x.C.At(x.Length / 2).DistanceSquaredTo(at)).FirstOrDefault(); if (e == null || e.C.At(e.Length / 2).DistanceTo(at) > 3 || e.T.Kind.ToString() != was || !Enum.TryParse<RoadKind>(to, out var k)) return false; var fixedOnes = _c.Buildings.Values.Where(b => b.Fixed || b.Civic != null).Select(b => b.Id).ToHashSet(); int before = _c.Buildings.Count;
            if (!_c.UpgradeRoad(e, RoadType.Of(k), false, out _)) return false; int gone = before - _c.Buildings.Count; if (gone > 4 || fixedOnes.Any(id => !_c.Buildings.ContainsKey(id))) { _c.Undo(); return false; } _lost += gone; return true;
        }
        if (NodeAt(at) is not { } n || $"{n.Control}" != was && what == "signals") return false; return what == "signals" ? _c.SetControl(n, 1 + (int)NodeControl.Signals) == null : _c.SetPockets(n, true) == null;
    }
    /// <summary>Tries what a player would try at the front of a queue, cheapest first, and keeps what makes the waiting there shorter.</summary>
    bool Improve(RoadEdge e0, int w0)
    {
        var e = e0; int w = w0; var n = w == 0 ? e.B : e.A; for (int g = 0; g < 8 && n.Legs.Length == 2; g++) { var o = n.Legs[0].E == e ? n.Legs[1] : n.Legs[0]; w = o.AtStart ? 0 : 1; e = o.E; n = w == 0 ? e.B : e.A; } int k = n.Legs.Length, arm = Array.FindIndex(n.Legs, l => l.E == e && l.Way == w); if (k < 3 || k > 16 || arm < 0 || n.Shape != JunctionShape.Junction || n.Outside) return false;
        var P = n.P; var qa = new float[16]; var qp = new float[16]; for (int i = 0; i < k; i++) if (n.Legs[i].CanArrive) { qa[i] = Junctions.Flow(n.Legs[i].E, n.Legs[i].Way, Junctions.Am + 0.5f); qp[i] = Junctions.Flow(n.Legs[i].E, n.Legs[i].Way, Junctions.Pm + 0.5f); } var turn = n.Turn.ToArray(); double wait = Wait(n, qa, qp, arm, out float full); var note = $"{e.T.Kind} {e.Name} {At(P)} {full:0.00}"; bool any = false;
        void Mend() { n = _c.Net.NearestNode(P, 3, x => x.Legs.Length == k) ?? n; if (n.Turn.Length != turn.Length) n.Turn = turn.ToArray(); }
        bool Try(string what, Vector2 at, string was, string to) { if (!Do(what, at, was, to)) return false; Mend(); if (n.Legs.Length != k) { _c.Undo(); Mend(); return false; } double now = Wait(n, qa, qp, arm, out float f); if (now > wait * 0.93) { _c.Undo(); Mend(); return false; } wait = now; full = f; _done.Add($"{what} {N(at.X)} {N(at.Y)} {was} {to}"); note += $" > {what}{(what == "road" ? " " + to : "")} {f:0.00}"; return any = true; }
        if (full > 0.85f && n.Control is not NodeControl.Signals && !n.Legs.Any(l => l.E.T.Merges)) Try("signals", P, $"{n.Control}", "Signals"); if (full > 0.85f && n.Legs.Any(l => l.CanArrive && l.E.T.CanPocket && !Lanes.Pocket(l.E, l.Way))) Try("pockets", P, "-", "-");
        for (int g = 0; g < 4 && full > 0.88f; g++) { bool better = false; foreach (int i in Enumerable.Range(0, k).Where(i => n.Legs[i].CanArrive && !n.Legs[i].E.T.Fast).OrderBy(i => i == arm ? 0 : 1).ThenByDescending(i => Math.Max(qa[i], qp[i])).ToArray()) { var x = n.Legs[i].E; if (Bigger(x.T) is not { } to) continue; if (Try("road", x.C.At(x.Length / 2), $"{x.T.Kind}", $"{to}")) { better = true; Along(P, i, to); break; } } if (!better) break; }
        // The road goes on behind the junction with as many lanes, where that is only paint.
        void Along(Vector2 p, int from, RoadKind kind) { if (turn.Length != k * k) return; int best = -1; for (int j = 0; j < k; j++) if (j != from && n.Legs[j].CanLeave && (best < 0 || turn[from * k + j] > turn[from * k + best])) best = j; if (best < 0) return; var o = n.Legs[best].E; if (o.T.Fast || o.T.Wider != kind) return; var at = o.C.At(o.Length / 2); var was = $"{o.T.Kind}"; if (Do("road", at, was, $"{kind}")) { _done.Add($"road {N(at.X)} {N(at.Y)} {was} {kind}"); note += " +on"; Mend(); } }
        if (any) GD.Print("   " + note); return any;
    }
    /// <summary>Whole days of traffic and queues while nobody moves in or out: how the roads settle after a change, in seconds and not in months.</summary>
    void Nights(int k) { double d0 = _c.Day; for (int d = 0; d < k; d++) { for (int i = 0; i < 21; i++) { _c.Day += 1.5; _c.WarmUp(); } _c.TrafficNow(); } _c.Day = d0; _c.WarmUp(); foreach (var e in _c.Net.Edges.Values) for (int w = 0; w < 2; w++) e.Held[w] = e.Blocked[w]; }
    void Say(string s) => GD.Print($"{s}: people {_c.Population:N0}, content {_c.Rating:0.0}, trip {_c.AvgCommute:0.0} min, lost {Ways().Sum(x => City.Lost(x.e, x.w)) / 1e6:0.0}M s, blocked {_c.Net.Edges.Values.Sum(e => e.Blocked[0] + e.Blocked[1]):0}, power {_c.PowerUsed:0}/{_c.PowerMade:0}, water {_c.WaterUsed:0}/{_c.WaterMade:0}, open jobs {_c.OpenJobs:0}, leave {_c.OutCommuters:0}, come {_c.InCommuters:0}, {Parts()}, {_clock.Elapsed.TotalSeconds:0} s");
    /// <summary>What a trip is made of, over everybody: minutes by car, by transit, looking for parking, and how people travel.</summary>
    string Parts() { double n = Math.Max(1, _c.Hoods.Sum(h => h.People)); double M(Func<Hood, float> f) => _c.Hoods.Sum(h => (double)f(h) * h.People) / n; var t = _c.Traffic; return $"drive {M(h => h.DriveMin):0.0} ride {M(h => h.RideMin):0.0} parking {M(h => h.SearchMin):0.0} min, car {t.CarShare:P0} transit {t.BusShare + t.RailShare:P0} walk {t.WalkShare:P0}"; }
    readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();
    void Better()
    {
        var c = _c; bool free = c.Free; double money = c.Money, ev = c.NextEvent; float hour = c.Hour; c.Free = true; c.NextEvent = 1e9; int I(string a, string d) => int.Parse(ShotRig.Arg(a, d)); double secs = I("secs", "400"); Say("opened");
        if (ShotRig.Arg("list") is { Length: > 0 } list) { int ok = 0, no = 0; foreach (var l in System.IO.File.ReadAllLines(list)) { var p = l.Split(' '); if (p.Length < 5) continue; float F(string x) => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture); if (Do(p[0], new Vector2(F(p[1]), F(p[2])), p[3], p[4])) { ok++; _done.Add(l); } else { no++; GD.Print("   not here any more, or different: " + l); } } GD.Print($"list: {ok} done, {no} left out, {_lost} buildings gone"); }
        int rounds = I("rounds", "0"), nights = I("nights", "3"); if (rounds > 0 || _done.Count > 0 || ShotRig.Arg("nights") is { Length: > 0 }) { Nights(nights); Say("after the roads settled"); }
        int Round() { int n = 0; foreach (var (e, w, share) in c.Delays(I("top", "50"))) if (share > 0.002f && c.Net.Edges.ContainsKey(e.Id) && Improve(e, w)) n++; return n; }
        for (int r = 0; r < rounds && _clock.Elapsed.TotalSeconds < secs; r++) { int n = Round(); if (n == 0) break; Nights(nights); Say($"round {r + 1}, {n} junctions, {_lost} buildings gone"); }
        c.FinishAll(); int days = I("days", "0"), every = I("every", "0"), until = I("until", "9999"); var even = new Even(); for (int d = 0; d < days && _clock.Elapsed.TotalSeconds < secs; d++)
        {
            while (c.Current is { } m) c.Answer(m, 0); c.StepDay(); c.TrafficDone(); if (d % 10 == 9) Say($"day {d + 1}");
            if (every > 0 && d % every == every - 1 && d < until) { even.Supply(c); int care = Even.Care(c), n = rounds > 0 ? Round() : 0; GD.Print($"   {care} schools, posts, clinics and parks, {n} junctions, {_lost} buildings gone so far"); }
        }
        for (int g = 0; g < 60 && MathF.Abs(c.Hour - hour) > 0.6f; g++) { c.StepDay(); c.TrafficDone(); } Say("in the end"); int i = 0; foreach (var (e, w, share) in c.Delays(I("show", "12"))) GD.Print($"{++i,2}. {share:0.0%}: {Arm(e, w)}");
        c.Free = free; c.Money = money; c.NextEvent = Math.Max(c.Day + 30, ev); if (ShotRig.Arg("note") is { Length: > 0 } note) System.IO.File.WriteAllLines(note, _done); if (ShotRig.Arg("name") is { Length: > 0 } name) { SaveGame.Save(c, name).Wait(); var from = System.IO.Path.Combine(SaveGame.Dir, name + ".city"); if (ShotRig.Arg("to") is { Length: > 0 } to) System.IO.File.Copy(from, to, true); GD.Print($"saved {from}"); }
    }
    void All()
    {
        if (ShotRig.Arg("rounds") is { Length: > 0 } || ShotRig.Arg("list") is { Length: > 0 }) { BuildingFactory.Init(); _c = SaveGame.Load(Qa.City); _c.CivicSize = BuildingFactory.CivicSize; _c.NameMaker = Names.Make; Better(); return; }
        BuildingFactory.Init(); var c = _c = SaveGame.Load(Qa.City); c.CivicSize = BuildingFactory.CivicSize; c.NameMaker = Names.Make; int days = int.Parse(ShotRig.Arg("days", "0")), show = int.Parse(ShotRig.Arg("show", "30")); var clock = System.Diagnostics.Stopwatch.StartNew(); double b0 = c.Net.Edges.Values.Sum(e => e.Blocked[0] + e.Blocked[1]);
        GD.Print($"start {c.Date:d MMM}, {c.Hour:0.0} o'clock: trip {c.AvgCommute:0.0} min, people {c.Population:N0}, content {c.Rating:0.0}, blocked {b0:0.0}"); for (int d = 0; d < days; d++) { while (c.Current is { } m) c.Answer(m, 0); c.StepDay(); c.TrafficDone(); Look(); if (d == 0 || d % 5 == 4) GD.Print($"  day {d + 1}, {c.Hour:0.0} o'clock: blocked {c.Net.Edges.Values.Sum(e => e.Blocked[0] + e.Blocked[1]):0.0}, held today {c.Net.Edges.Values.Sum(e => e.Held[0] + e.Held[1]):0.0}, trip {c.AvgCommute:0.0} min, people {c.Population:N0}, content {c.Rating:0.0}, {clock.Elapsed.TotalSeconds:0} s"); }
        var all = Ways().Select(x => (x.e, x.w, lost: Lost(x.e, x.w))).Where(x => x.lost > 0).ToList(); double sum = all.Sum(x => x.lost); GD.Print($"lost {sum / 1e6:0.00}M car seconds a day; roads held up {c.Net.Edges.Values.Count(e => e.Blocked[0] > 0.2f || e.Blocked[1] > 0.2f)}");
        var by = new Dictionary<(RoadEdge, int), (double lost, int n)>(); foreach (var (e, w, lost) in all) { var h = Head(e, w); var (a, n) = by.GetValueOrDefault(h); by[h] = (a + lost, n + 1); } int i = 0; foreach (var ((e, w), (lost, n)) in by.OrderByDescending(x => x.Value.lost).Take(show)) GD.Print($"{++i,2}. {lost / sum:0.0%} over {n} roads, {Lost(e, w) / sum:0.0%} itself: {Arm(e, w)}");
    }
}