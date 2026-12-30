using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>How a road stands at its two ends: vehicles waiting, how full that arm of the junction is, vehicles an hour getting in, what the routes wanted there when that was worked out, and vehicles an hour the junction lets out.</summary>
public sealed class Jam
{
    public readonly float[] Queue = new float[2], Fill = new float[2], Inflow = new float[2], Meant = new float[2], Out = new float[2];
    /// <summary>The part of Queue that stands in the exit lane for a ramp, here or further ahead; and vehicles in such a line that found no room on the freeway at all. The latter shut the road like a full one.</summary>
    public readonly float[] Side = new float[2], Over = new float[2]; /// <summary>Vehicles an hour that the end of this road could let out when it was last looked at, however many came; 0 before that.</summary>
    public readonly float[] Can = new float[2]; /// <summary>Whether that is all its lanes can bring, so that no queue can begin here however busy it is.</summary>
    public bool Runs(int w, int lanes) => Can[w] >= 0.9f * Junctions.Sat * Math.Max(1, lanes);
    /// <summary>Vehicles waiting at the end of a freeway for each ramp that leaves there, by arm of the junction; null where none does. Where they stand is in Laid: their lane reaches back over as many pieces of the freeway as it needs.</summary>
    internal readonly float[][] Line = new float[2][]; internal readonly List<(Jam on, int way, float n, float over)>[] Laid = new List<(Jam, int, float, float)>[2];
    /// <summary>Takes the line for the ramps off the roads it stands on, to be laid out again.</summary>
    internal void Lift(int w) { if (Laid[w] is not { Count: > 0 } l) return; foreach (var (on, way, n, over) in l) { on.Side[way] = Math.Max(0, on.Side[way] - n); on.Queue[way] = Math.Max(0, on.Queue[way] - n); on.Over[way] = Math.Max(0, on.Over[way] - over); } l.Clear(); }
    /// <summary>No ramp leaves here any more: whoever waited for it goes on with the others.</summary>
    internal void Rejoin(int w) { if (Line[w] == null) return; Lift(w); foreach (float x in Line[w]) Queue[w] += x; Line[w] = null; }
    /// <summary>After roads changed: nothing is laid out until the next look at each junction, so no line stays behind on a road it no longer reaches.</summary>
    internal void Unlay() { for (int w = 0; w < 2; w++) { Queue[w] = Math.Max(0, Queue[w] - Side[w]); Side[w] = Over[w] = 0; Laid[w]?.Clear(); } }
    /// <summary>Whether everything known about this end is a number at all.</summary>
    internal bool Sound(int w) { if (!float.IsFinite(Queue[w] + Fill[w] + Inflow[w] + Meant[w] + Out[w] + Side[w] + Over[w]) || !float.IsFinite(Can[w])) return false; if (Line[w] != null) foreach (float x in Line[w]) if (!float.IsFinite(x)) return false; return true; }
    /// <summary>Begins anew at this end with so many vehicles an hour, and leaves nothing impossible on the roads its line stood on.</summary>
    internal void Afresh(int w, float flow) { if (Laid[w] != null) foreach (var (on, way, n, over) in Laid[w]) if (!float.IsFinite(n + over + on.Side[way] + on.Over[way] + on.Queue[way])) on.Side[way] = on.Over[way] = on.Queue[way] = 0; else { on.Side[way] = Math.Max(0, on.Side[way] - n); on.Queue[way] = Math.Max(0, on.Queue[way] - n); on.Over[way] = Math.Max(0, on.Over[way] - over); } Laid[w]?.Clear(); Line[w] = null; Queue[w] = Side[w] = Over[w] = Can[w] = Fill[w] = Out[w] = 0; Inflow[w] = Meant[w] = flow; }
    internal void Empty() { for (int w = 0; w < 2; w++) { Queue[w] = Side[w] = Over[w] = Can[w] = 0; Line[w] = null; Laid[w]?.Clear(); } }
    /// <summary>Vehicles waiting for a ramp that leaves at the end of this road, wherever they stand.</summary>
    public float Waiting(int w) { float s = 0; if (Line[w] != null) foreach (float x in Line[w]) s += x; return s; }
}

/// <summary>The city through the day: rush hours, queues that grow and reach back, green times that follow them, and cars that need a place to stand.</summary>
public sealed partial class City
{
    // ------------------------------------------------------------ queues, hour by hour

    RoadNode[] _flowNodes = Array.Empty<RoadNode>(); int _flowFor = -1, _flowAt, _planAt; double _flowOwed, _planOwed; readonly float[] _q = new float[16], _cap = new float[16], _out = new float[16], _dem = new float[16], _sh = new float[256], _mv = new float[256]; int _flowDay = -1;
    /// <summary>Clock hours between two looks at the same junction.</summary>
    const float FlowStep = 0.2f, /* the same on the streets, where an hour lasts so long that a change has to show within seconds */ FlowNow = FlowStep / LongDay; /* how held up a road is, evened out over about an hour: with steps this long a full street empties and fills by turns, and one bad moment is no bad day */ const float ShutStep = 0.25f;

    /// <summary>
    /// Moves the queues on, a few junctions at a time so no frame feels it: those on the streets by some hours of the clock, and those of the day that
    /// drivers plan by, which passes in a month. The same equations; only the second one teaches them how badly each road is held up.
    /// </summary>
    void Flowing(double hours, double clock, bool whole = false)
    {
        TurnLanes(); if (_flowFor != RoadsVersion) using (Lapse("queues after an edit")) { _flowFor = RoadsVersion; _flowNodes = Net.Nodes.Values.Where(n => n.Legs.Length > 0).ToArray(); _flowAt = _planAt = 0; foreach (var e in Net.Edges.Values) { e.Now.Unlay(); e.Plan.Unlay(); } } int all = _flowNodes.Length; if (all == 0) return;
        void Run(double by, float step, float at, bool plan, ref double owed, ref int next) { owed += by / step * all; int todo = (int)Math.Min(owed, all * 6.0); owed -= todo; for (int k = 0; k < todo; k++) { Pass(_flowNodes[next], at, step, plan); if (++next == all) next = 0; } }
        float h = PlanHour; if (_warmAt < 0) Run(clock, whole ? FlowStep : FlowNow, Hour, false, ref _flowOwed, ref _flowAt); Run(hours, FlowStep, h, true, ref _planOwed, ref _planAt);
        // In the quiet of the night: remember how badly each road was held up yesterday. Drivers plan around it.
        // A city that was just opened goes on with what its drivers knew when it was saved.
        int day = Date.Month; if (_flowDay < 0) { _flowDay = day; foreach (var e in Net.Edges.Values) for (int w = 0; w < 2; w++) e.Held[w] = e.Blocked[w]; } if (day != _flowDay && h > 3) { _flowDay = day; Learn(); }
    }
    void Learn() { foreach (var e in Net.Edges.Values) for (int w = 0; w < 2; w++) { e.Blocked[w] += (e.Held[w] - e.Blocked[w]) * 0.4f; e.Held[w] = 0; } }
    /// <summary>A whole day at once that drivers learn from, for tools that change a city.</summary>
    public void PlanDay() { if (_flowFor != RoadsVersion) Flowing(0, 0); for (float t = 3.5f; t < 27.5f; t += FlowStep) foreach (var n in _flowNodes) Pass(n, t % 24, FlowStep, true); Learn(); }

    /// <summary>Vehicles that fit on a road in one direction, nose to tail, in counted vehicles.</summary>
    static float Storage(RoadEdge e, int w) => Math.Max(4, e.Length - (w == 0 ? e.CutB : e.CutA)) * Math.Max(1, e.Open(w)) / (Junctions.Room * Junctions.Real);

    /// <summary>Whether the lane beside the freeway is there for the ramp: then a short line for it takes no room from the others.</summary>
    static float Own(RoadEdge e, int w) => e.Merge(w) ? 1 : 0; static float OneLane(RoadEdge e, int w) => Storage(e, w) / Math.Max(1, e.Open(w));
    /// <summary>Vehicles that fit beside the line for a ramp.</summary>
    static float Beside(Jam x, RoadEdge e, int w) { float lane = OneLane(e, w); return Math.Max(lane, Storage(e, w) - Math.Max(0, x.Side[w] - lane * Own(e, w))); }
    /// <summary>How full a road is with vehicles that stand in everybody's way. A line in the exit lane is not among them as long as it fits there.</summary>
    static float Full(Jam x, RoadEdge e, int w) => (x.Queue[w] - x.Side[w] + x.Over[w]) / Beside(x, e, w);

    /// <summary>Vehicles an hour that find room on a ramp: what its end lets out, and what still fits on it. Ramps are short, so a jam there would otherwise open and shut them by turns and lose whoever came in between.</summary>
    static float Takes(Jam x, RoadEdge ramp, float dt) => x.Can[0] <= 0 ? 1e9f : x.Can[0] + Math.Max(0, Storage(ramp, 0) - x.Queue[0]) / dt;

    /// <summary>How busy a road is at this hour: 1 is as much as it can take. The worse of the traffic on it and the junction it runs into.</summary>
    public float Busy(RoadEdge e) { float v = 0; for (int w = 0; w < 2; w++) if (e.T.Lanes(w) > 0) v = Math.Max(v, Busy(e, w)); return v; }
    /// <summary>For tests: everybody who would like to use a road counts on it, as up to 6.1.2, also those a jam further back keeps away.</summary>
    public static bool OldWish;
    /// <summary>The same for one direction. What counts are the vehicles that really get here, as in the streets: whoever still stands in a jam further back makes that road red and not this one. A road with a queue of its own stays as busy as people find it.</summary>
    public float Busy(RoadEdge e, int w) => Math.Max(e.Fill[w], Reaches(e, w) / (Junctions.Sat * Math.Max(1, e.CarLanes(w)) * (e.T.Fast ? 1 : 0.9f)));
    /// <summary>Vehicles an hour that get here now. As many as want to, unless a jam before this road holds some of them back.</summary>
    public float Reaches(RoadEdge e, int w) { float want = Junctions.Flow(e, w, Hour); var x = e.Now; return OldWish || x.Meant[w] <= 0.5f || (x.Queue[w] - x.Side[w]) * Junctions.Real * Junctions.Room / Math.Max(1, e.CarLanes(w)) >= 26 /* metres, as on the map */ ? want : want * Math.Min(1, x.Inflow[w] / x.Meant[w]); }
    /// <summary>
    /// How busy a road looks in the traffic views. Freeways stay green while cars still keep their distance, up to about 0.68 of what they can take, and are yellow from there until 0.85, where red begins as on
    /// every other road. Streets and ramps look as they are. For colors only: nothing in the equations reads this.
    /// </summary>
    public static float Looks(RoadEdge e, float busy) => e.T.IsRamp ? OnRamp(e, busy) : !e.T.TakesMergeLane || busy >= 0.85f ? busy : busy > 0.68f ? 0.55f + (busy - 0.68f) * (0.30f / 0.17f) : 0.55f * (busy / 0.68f) * (busy / 0.68f);
    /// <summary>
    /// How busy a ramp is, from the vehicles that really get onto it: those still waiting for it stand on the road before it, and count there. A ramp whose lane is full but moves, with nobody
    /// standing and nothing at its end that holds anyone up, is as busy as can be without being slow, so it stays below red. A queue on it, or an end that lets out less than the lane brings, shows as it is.
    /// </summary>
    static float OnRamp(RoadEdge e, float busy)
    {
        var x = e.Now; if (Junctions.OldExits || x.Meant[0] <= 0.5f) return busy; int lanes = Math.Max(1, e.CarLanes(0)); float real = Math.Max(x.Fill[0], x.Inflow[0] / (Junctions.Sat * lanes)); bool stands = x.Queue[0] * Junctions.Real * Junctions.Room / lanes >= 26; /* metres, as on the map */ return x.Runs(0, lanes) && !stands ? Math.Min(real, 0.8f) : real;
    }
    /// <summary>Fills the streets with the queues of this hour at once, after a city is opened: the last four hours in a moment.</summary>
    /// <summary>The same for a very big city that is on screen already: a share of the junctions a frame, for about four seconds, instead of all of them in one frame of more than a second. The queues in the streets wait for it.</summary>
    public void WarmSoon() { if (Net.Edges.Count < BigFrom) { WarmUp(); return; } Flowing(0, 0); foreach (var e in Net.Edges.Values) e.Now.Empty(); _warmAt = 0; _warmHour = Hour; }
    int _warmAt = -1; float _warmHour; const int WarmSteps = 20, WarmFrames = 240;
    void Warming()
    {
        if (_flowFor != RoadsVersion) { Flowing(0, 0); _warmAt -= _warmAt % Math.Max(1, _flowNodes.Length); } int all = _flowNodes.Length; for (int k = all * WarmSteps / WarmFrames + 1; k > 0; k--) { int step = all == 0 ? WarmSteps : _warmAt / all; if (step >= WarmSteps) { _warmAt = -1; _flowOwed = 0; return; } Pass(_flowNodes[_warmAt++ % all], Mathf.PosMod(_warmHour - 4 + FlowStep * (step + 1), 24), FlowStep, false); }
    }
    public void WarmUp() { _warmAt = -1; Flowing(0, 0); _flowOwed = 0; foreach (var e in Net.Edges.Values) e.Now.Empty(); for (float t = -4 + FlowStep; t < 0.01f; t += FlowStep) foreach (var n in _flowNodes) Pass(n, Mathf.PosMod(Hour + t, 24), FlowStep, false); }

    /// <summary>How many roads had an impossible number in their queue and began anew: tests want none. Junction by junction one of them would spread to the whole city, and every car there would stand still.</summary>
    public static int Mended_;
    void Sound(RoadNode n, float h, bool plan)
    {
        foreach (var l in n.Legs) { var x = plan ? l.E.Plan : l.E.Now; for (int w = 0; w < 2; w++) if (!x.Sound(w) || !float.IsFinite(l.E.Held[w] + l.E.Shut[w] + l.E.Blocked[w])) { if (Mended_++ < 6) GD.PushWarning($"A queue without a number at {n.P}, road {l.E.Id} ({l.E.T.Kind} {l.E.Name}) way {w}, plan {plan}, hour {h}: " + About(n, plan)); x.Afresh(w, Junctions.Flow(l.E, w, h)); if (!float.IsFinite(l.E.Held[w])) l.E.Held[w] = 0; if (!float.IsFinite(l.E.Shut[w])) l.E.Shut[w] = 0; if (!float.IsFinite(l.E.Blocked[w])) l.E.Blocked[w] = 0; } }
    }
    string About(RoadNode n, bool plan) { int k = n.Legs.Length; return $"node {n.Id} {n.Shape} {n.Control} cycle {n.Cycle} green {n.Green} {n.Left0} {n.Left1} turn [{string.Join(" ", n.Turn)}] shares [{string.Join(" ", _sh.Take(k * k))}] moved [{string.Join(" ", _mv.Take(k * k))}]" + string.Concat(n.Legs.Select((l, i) => { var x = plan ? l.E.Plan : l.E.Now; int w = l.Way; return $"{(char)10}   arm {i} road {l.E.Id} {l.E.T.Kind} {l.E.Length:0.0} m cuts {l.E.CutA:0.0} {l.E.CutB:0.0} way {w} arrives {l.CanArrive} leaves {l.CanLeave} merge {l.E.Merge(w)} open {l.E.Open(w)} dem {_dem[i]} q {_q[i]} cap {_cap[i]} out {_out[i]} queue {x.Queue[0]} {x.Queue[1]} side {x.Side[0]} {x.Side[1]} over {x.Over[0]} {x.Over[1]} fill {x.Fill[0]} {x.Fill[1]} inflow {x.Inflow[0]} {x.Inflow[1]} meant {x.Meant[0]} {x.Meant[1]} can {x.Can[0]} {x.Can[1]} line {(x.Line[w] == null ? "none" : string.Join(" ", x.Line[w]))} gate {GateShare(l.E)} shut {l.E.ShutFor} held {l.E.Held[0]} {l.E.Held[1]}"; })); }
    void Pass1(RoadNode n, float h, float dt, bool plan)
    {
        var L = n.Legs; int k = L.Length; if (k > 16) return; Jam On(RoadEdge e) => plan ? e.Plan : e.Now;
        if (k == 1 || n.Outside) { foreach (var l in L) { var x = On(l.E); if (l.CanLeave) { int o = l.AtStart ? 0 : 1; x.Inflow[o] = x.Meant[o] = Junctions.Flow(l.E, o, h); } if (l.CanArrive) { x.Queue[l.Way] = 0; x.Can[l.Way] = Junctions.Sat * Math.Max(1, l.E.CarLanes(l.Way)); x.Fill[l.Way] = x.Inflow[l.Way] / (Junctions.Sat * Math.Max(1, l.E.CarLanes(l.Way))); } } return; }
        for (int i = 0; i < k; i++) { bool a = L[i].CanArrive; var e = L[i].E; int w = L[i].Way; _dem[i] = a ? Junctions.Flow(e, w, h) : 0; /* the hour changes everywhere at once; only what a jam holds back, or lets go, travels from junction to junction */ var x = On(e); _q[i] = !a ? 0 : x.Meant[w] > 0.5f ? _dem[i] * Math.Min(4, x.Inflow[w] / x.Meant[w]) : _dem[i]; if (a && e.T.IsRamp && !Junctions.OldExits && x.Meant[w] > 0.5f) _q[i] = Math.Min(_q[i], Math.Max(x.Inflow[w], Junctions.Entry(e))); /* a full lane brings no more because more people want to use it */ }
        // Who goes where, from the routes; the split of what leaves when no route is known yet.
        bool known = n.Turn.Length == k * k; for (int i = 0; i < k; i++) { float s = 0; for (int j = 0; j < k; j++) { float t = i == j || !L[j].CanLeave || !n.May(i, j) ? 0 : known && k > 2 ? n.Turn[i * k + j] : 0; _sh[i * k + j] = t; s += t; } if (s <= 0.01f) { s = 0; for (int j = 0; j < k; j++) if (i != j && L[j].CanLeave && n.May(i, j)) { float t = 1 + Junctions.Flow(L[j].E, L[j].AtStart ? 0 : 1, h); _sh[i * k + j] = t; s += t; } } for (int j = 0; j < k && s > 0; j++) _sh[i * k + j] /= s; }
        Junctions.Capacity(n, _q, _cap, plan); float worst = 0;
        for (int i = 0; i < k; i++)
        {
            _out[i] = 0; for (int j = 0; j < k; j++) _mv[i * k + j] = 0; if (!L[i].CanArrive) continue; var e = L[i].E; int w = L[i].Way; var me = On(e);
            // A full road ahead lets nobody in: that is how a jam climbs back from junction to junction.
            float shut = 0, most = 0; int ahead = 0; for (int j = 0; j < k; j++) if (_sh[i * k + j] > 0) { var o = L[j].E; int ow = L[j].AtStart ? 0 : 1; float x = _sh[i * k + j] * Mathf.SmoothStep(0.75f, 1f, Full(On(o), o, ow)); shut += x; if (x > most) { most = x; ahead = o.Id; } }
            float cap = _cap[i] * (1 - 0.92f * shut) * GateShare(e) * (e.ShutFor > 0 ? OutShare : 1), full;
            if (k == 2 && e.T.IsRamp && L[1 - i].CanLeave && L[1 - i].E.T.IsRamp && !Junctions.OldExits) cap = Math.Min(_cap[i] * GateShare(e), Takes(On(L[1 - i].E), L[1 - i].E, dt)); /* the next piece of the same ramp */
            if (Junctions.Exits(n, i)) full = Exiting(n, i, h, dt, plan);
            else
            {
                if (me.Line[w] != null) me.Rejoin(w); float side = me.Side[w], here = me.Queue[w] - side + _q[i] * dt, go = Math.Min(here, cap * dt); _out[i] = me.Out[w] = go / dt; here = Math.Min(here - go, Beside(me, e, w) * 1.02f); me.Queue[w] = here + side; full = (_q[i] + here / 0.5f) / Math.Max(30, cap); for (int j = 0; j < k; j++) _mv[i * k + j] = _out[i] * _sh[i * k + j];
            }
            me.Can[w] = cap; if (plan) { e.Shut[w] += (shut - e.Shut[w]) * ShutStep; if (ahead != 0 && (e.Shut[w] > e.Held[w] || e.Ahead[w] == 0 && shut > 0.1f)) e.Ahead[w] = ahead; e.Held[w] = Math.Max(e.Held[w], e.Shut[w]); }
            me.Fill[w] += (Math.Min(full, 2.5f) - me.Fill[w]) * 0.5f; if (_q[i] > 8 || me.Queue[w] > 1) worst = Math.Max(worst, me.Fill[w]);
        }
        if (plan) n.PlanFactor = worst; else n.Factor = worst;
        for (int j = 0; j < k; j++)
        {
            if (!L[j].CanLeave) continue; int w = L[j].AtStart ? 0 : 1; float want = Math.Max(0, Junctions.Flow(L[j].E, w, h)), through = 0, came = 0; for (int i = 0; i < k; i++) { through += _dem[i] * _sh[i * k + j]; came += _mv[i * k + j]; }
            // What starts on this road itself, plus whatever really got through the junction. The others have arrived: their trip ends before the next junction.
            var to = On(L[j].E); to.Inflow[w] = Math.Max(0, want - through) + came * (through > want ? want / through : 1); to.Meant[w] = want; /* never less than nobody (Junctions.Flow): 0 through and less wanted was 0 times infinity, and that number went through all queues */
        }
    }

    /// <summary>
    /// A freeway that a ramp leaves. The ramp takes no more than its lanes and whatever stands on it allow; who does not get in waits for it on the freeway, in the exit lane, and the others
    /// drive past in the lanes that are left. A jam further down the ramp so holds up those who want to go there, and nobody else until their line has filled the freeway. Returns how full the arm is.
    /// </summary>
    float Exiting(RoadNode n, int i, float h, float dt, bool plan)
    {
        var L = n.Legs; int k = L.Length, w = L[i].Way, lanes = Math.Max(1, L[i].E.CarLanes(w)); var e = L[i].E; Jam On(RoadEdge x) => plan ? x.Plan : x.Now; var me = On(e);
        if (me.Line[w] is { } was && was.Length != k) me.Rejoin(w); var line = me.Line[w] ??= new float[k]; me.Lift(w); bool Ramp(int j) => j != i && L[j].CanLeave && L[j].E.T.IsRamp;
        float total = _cap[i] * GateShare(e), rest = 0, held = 0, gone = 0, wants = 0, lets = 0, sum = 0; int wide = 0, on = -1;
        for (int j = 0; j < k; j++)
        {
            float sh = _sh[i * k + j]; if (!Ramp(j)) { if (line[j] > 0) { me.Queue[w] += line[j]; line[j] = 0; } if (j != i && L[j].CanLeave && n.May(i, j)) { if (on < 0) on = j; var x = L[j].E; int xw = L[j].AtStart ? 0 : 1; rest += sh; if (sh > 0) held += sh * Mathf.SmoothStep(0.75f, 1f, Full(On(x), x, xw)); } continue; }
            var o = L[j].E; float all = 0, mine = _dem[i] * sh; for (int a = 0; a < k; a++) all += _dem[a] * _sh[a * k + j]; float d = _q[i] * sh, room = Math.Min(total, Math.Min(Junctions.Entry(o) * (o.Crash > 0 ? 0.45f : 1), Takes(On(o), o, dt))) * (all > mine && mine > 0 ? mine / all : 1);
            float have = line[j] + d * dt, go = Math.Min(have, room * dt); line[j] = have - go; _mv[i * k + j] = go / dt; gone += go / dt; wants += d + line[j] / 0.5f; if (sh > 0 || have > 0) lets += room; sum += line[j]; if (line[j] > 0.05f) wide++;
        }
        // The others have what the ramp leaves of the junction, and no more than the lanes nobody stands in.
        float taken = Math.Clamp(sum / OneLane(e, w) - Own(e, w), 0, Math.Min(wide, lanes - 1)), cap = Math.Max(30, Math.Min(n.Linked(i) ? Math.Min(total, Junctions.Sat * LaneRules.Through(n, i)) /* joined by hand: only the lanes that lead on */ : total, Math.Min(total - gone, total * (1 - taken / lanes)))) * (1 - 0.92f * (rest > 0.001f ? held / rest : 0)), side = me.Side[w], q = _q[i] * rest, here = me.Queue[w] - side + q * dt, by = Math.Min(here, cap * dt);
        for (int j = 0; j < k; j++) if (!Ramp(j)) _mv[i * k + j] = by / dt * (rest > 0.001f ? _sh[i * k + j] / rest : j == on ? 1 : 0); _out[i] = me.Out[w] = gone + by / dt;
        LineUp(me, e, w, h, plan, sum, Math.Max(1, wide)); here = Math.Min(here - by, Beside(me, e, w) * 1.02f); me.Queue[w] = here + me.Side[w];
        // Nobody waits for the ramp: the arm is as full as it always was. Otherwise it is what its drivers find on average, those who stand and those who pass.
        float full = (_q[i] + here / 0.5f) / Math.Max(30, total * (1 - 0.92f * held)); if (sum <= 0.05f) return full; float pass = q + here / 0.5f; return Math.Max(full, (wants * Math.Min(2.5f, wants / Math.Max(30, lets)) + pass * Math.Min(2.5f, pass / Math.Max(30, cap))) / Math.Max(1, wants + pass));
    }
    /// <summary>Stands the line for a ramp in the outer lane, from the ramp back along the freeway for as far as it reaches. Beyond the edge of the map it is out of sight; where the freeway begins inside the city, the rest shuts its last piece.</summary>
    void LineUp(Jam me, RoadEdge e, int w, float h, bool plan, float sum, int wide)
    {
        if (sum <= 0) return; var l = me.Laid[w] ??= new(); var at = e; int way = w; Stack<(RoadEdge e, int way)> more = null; /* where freeways join, the other ones that bring cars: the line goes on there when the busiest has no room left, and shuts a road only when none has */ Jam end = null; int endWay = 0; for (int piece = 0; ; piece++)
        {
            var x = plan ? at.Plan : at.Now; float own = Own(at, way), put = Math.Min(sum, Math.Max(0, OneLane(at, way) * (own + Math.Min(wide - own, at.T.Lanes(way) - 1)) - x.Side[way])); x.Side[way] += put; x.Queue[way] += put; sum -= put; l.Add((x, way, put, 0)); if (sum <= 0.001f) return;
            var n = way == 0 ? at.A : at.B; if (n.Outside || n.Legs.Length < 2) return; int to = -1, from = -1; float most = -1; for (int j = 0; j < n.Legs.Length; j++) if (n.Legs[j].E == at && n.Legs[j].AtStart == (way == 0)) to = j;
            if (to >= 0 && piece < 60 && n.Control is NodeControl.None or NodeControl.RightOnly) for (int j = 0; j < n.Legs.Length; j++) { var g = n.Legs[j]; if (j == to || !g.CanArrive || !g.E.T.TakesMergeLane || g.E.CarLanes(g.Way) < 2 || g.E == e && g.Way == w || !n.May(j, to)) continue; float f = Junctions.Flow(g.E, g.Way, h); int other = j; if (f > most) { most = f; other = from; from = j; } if (other >= 0) (more ??= new()).Push((n.Legs[other].E, n.Legs[other].Way)); }
            if (from < 0) { if (end == null) { end = x; endWay = way; } if (more is { Count: > 0 }) { (at, way) = more.Pop(); continue; } end.Over[endWay] += sum; l.Add((end, endWay, 0, sum)); return; } at = n.Legs[from].E; way = n.Legs[from].Way;
        }
    }

    // ------------------------------------------------------------ parking

    /// <summary>Where a car at the kerb stands along the road: place i on one side (1 right, -1 left). The painted lines use the same numbers.</summary>
    public static float BayAt(RoadEdge e, int i, int side) { var (from, step) = Stalls(e); return from + (i + 0.5f) * step + (e.T.Slant ? e.T.OneWay || side > 0 ? 1.53f : -1.53f : 0); }
    /// <summary>Whether parking runs straight on into the next piece of the same street at this end: no junction, no crossing, no change of road.</summary>
    public static bool RunsOn(RoadEdge e, bool atA)
    {
        var n = atA ? e.A : e.B; var L = n.Legs; if (L.Length != 2 || n.Zebra || n.Shape is not (JunctionShape.Through or JunctionShape.Bend) || L[0].E == L[1].E) return false; var o = L[0].E == e ? L[1].E : L[0].E; return o.T == e.T && e.Kerb && o.Kerb && e.Flex == o.Flex;
    }
    /// <summary>Where the row of parking places starts and how long each one is. Between two pieces of a street the last place ends right at the joint, so no odd bit is left over. road.gdshaderinc does the same sum.</summary>
    public static (float from, float step) Stalls(RoadEdge e)
    {
        float from = RunsOn(e, true) ? e.CutA : 0; if (!RunsOn(e, false)) return (from, e.T.Stall); float len = e.Length - e.CutB - from; return (from, len / Math.Max(1, MathF.Floor(len / e.T.Stall + 0.25f)));
    }
    /// <summary>Metres of kerb on either side of a driveway where nobody may park: half the driveway and half a place.</summary>
    public static float DriveRoom(RoadEdge e, Building b) => (e.T.Slant ? 3.03f : 3.1f) + (b.IsHome && b.Homes <= 4 ? 1.75f : 2.6f);
    /// <summary>Whether a car parked here would stand in front of a driveway.</summary>
    public bool AtDriveway(RoadEdge e, float along, int side) { if (e.CrossNear(along, RoadEdge.CrossClear)) return true; if (_mouths.TryGetValue(e.Id, out var l)) foreach (var (lot, m, k) in l) if (k == side && Buildings.TryGetValue(lot, out var b) && MathF.Abs(m - along) < DriveRoom(e, b)) return true; return false; }
    /// <summary>The places in front of driveways, one bit each, for the paint on the road: 32 bytes for each road by its slot, 16 for either side.</summary>
    public void KerbMarks(byte[] bits)
    {
        Array.Clear(bits); foreach (var (id, l) in _mouths) if (Net.Edges.TryGetValue(id, out var e) && e.T.Parking > 0 && e.Slot >= 0 && (e.Slot + 1) * 32 <= bits.Length) foreach (var (lot, m, side) in l) if (Buildings.TryGetValue(lot, out var b)) { float room = DriveRoom(e, b), at = m - BayAt(e, 0, side), step = Stalls(e).step; for (int i = Math.Max(0, (int)MathF.Floor((at - room) / step) + 1); i < 128 && i * step < at + room; i++) bits[e.Slot * 32 + (side > 0 ? 16 : 0) + i / 8] |= (byte)(1 << i % 8); }
        foreach (var e in Net.Edges.Values) if (e.Cross.Length > 0 && e.T.Parking > 0 && e.Slot >= 0 && (e.Slot + 1) * 32 <= bits.Length) for (int side = -1; side <= 1; side += 2) for (int i = 0; i < 128; i++) { float at = BayAt(e, i, side); if (at > e.Length) break; if (e.CrossNear(at, RoadEdge.CrossClear)) bits[e.Slot * 32 + (side > 0 ? 16 : 0) + i / 8] |= (byte)(1 << i % 8); }
    }
    /// <summary>Places at the kerb on both sides, clear of junctions, turn lanes, crossings and driveways.</summary>
    public static float KerbBays(RoadEdge e)
    {
        if (!e.Kerb || e.AnyBridge) return 0; float len = e.Length - e.CutA - e.CutB - (RunsOn(e, true) ? 0 : 10) - (RunsOn(e, false) ? 0 : 10), off = (Lanes.Pocket(e, 0) ? Lanes.PocketLength : 0) + (Lanes.Pocket(e, 1) ? Lanes.PocketLength : 0); float all = MathF.Floor(Math.Max(0, len) / e.T.Stall) * e.KerbSides - e.Cross.Length * 2 * e.KerbSides * RoadEdge.CrossClear / e.T.Stall - off / e.T.Stall * (e.T.OneWay ? 1 : 1.4f) - (Math.Max(0, RushLane.RightRoom(e, 0) - 10) + Math.Max(0, RushLane.RightRoom(e, 1) - 10) + Math.Max(0, RushLane.OutRoom(e, 0) - 10) + Math.Max(0, RushLane.OutRoom(e, 1) - 10)) / e.T.Stall; return Math.Max(0, Math.Max(all * 0.12f, all - 0.86f * e.Drives / e.T.Stall)); // neighbors' driveways share some of the kerb between them
    }
    /// <summary>
    /// Cars a household owns: more with more money, fewer in denser homes, and fewer still where a stop is within a walk or where
    /// there is never a place to park. People sell a car once they can do without it, so this follows the neighborhood slowly.
    /// </summary>
    public float CarsPerHome(Building b) { var h = HoodOf(b); return (b.Wealth == 1 ? 1.0f : b.Wealth == 2 ? 1.6f : 2.0f) * (b.Zone switch { Zone.ResLow => 1.05f, Zone.ResMed => 0.80f, _ => 0.55f }) * (h == null ? 1 : 1 - (0.28f * h.Rides + 0.18f * h.Need[(int)NeedKind.Parking]) * (b.Wealth == 1 ? 1.1f : b.Wealth == 2 ? 0.9f : 0.6f)); }
    /// <summary>Homes that own no car at all, and trips that find one free, from cars and workers per home.</summary>
    public static float NoCar(float carsPerHome) => MathF.Exp(-1.4f * Math.Max(0, carsPerHome)); public static float CarFree(float cars, float workers) => workers < 0.01f ? 1 : 1 - MathF.Exp(-1.6f * cars / workers);
    /// <summary>Places on the lot itself. Houses have room for 80 cars for every 100 people. Middle density has 20 beside the building, or 40 in a garage below it in and around a city center. High density has a garage for 25.</summary>
    public static float OwnBays(Building b)
    {
        if (b.Civic != null) return b.Civic.Stop != null || b.Civic.Bays > 0 || b.Civic.City != null ? 0 : b.Civic.Jobs * 0.4f; if (b.IsHome) return MathF.Max(b.Zone == Zone.ResLow ? 1 : 0, MathF.Round(b.Capacity * (b.Zone switch { Zone.ResLow => 0.80f, Zone.ResMed => b.Garage ? 0.40f : 0.20f, _ => 0.25f })));
        return b.Capacity * (b.Zone switch { Zone.ComLow or Zone.OffLow => 0.8f, Zone.ComMed => 0.22f, Zone.OffMed => 0.30f, Zone.IndAgri or Zone.IndMed or Zone.IndHigh => 0.8f, _ => b.Garage ? 0.10f : 0.03f });
    }
    /// <summary>How full the public lots and garages are, by building.</summary>
    public readonly Dictionary<int, (float day, float night)> LotUse = new();
    /// <summary>Share of cars in place at this hour, between the night and the middle of a working day.</summary>
    public float Daytime => DayAt(Hour); public static float DayAt(float h) => Mathf.SmoothStep(6.5f, 9.5f, h) * (1 - Mathf.SmoothStep(16.5f, 20f, h)); public float KerbUse(RoadEdge e) => e.Flex ? RushLane.Room(Hour) * Math.Clamp(Mathf.Lerp(e.ParkNight, Math.Min(1, e.ParkDay) * RushLane.ByDay, Daytime), 0, 1) : Math.Clamp(Mathf.Lerp(e.ParkNight, e.ParkDay, Daytime), 0, 1);

    /// <summary>
    /// Stands every car somewhere. Whatever does not fit on the lots goes to the kerb in front, then to free kerbs and public
    /// lots a few blocks away. The fuller the area, the longer drivers circle, and that time and the walk back count as part of the trip.
    /// </summary>
    /* and where nothing is free within that, every second one walks as far as this, from a street or garage in the next neighborhood; the rest give up */ public const float ParkFar = 650; /// <summary>For tests: nobody parks further away than ParkWalk, as up to 6.1.2.</summary>
    public static bool OldParking; public const float ParkWalk = 400; /// <summary>Metres people walk from their car at most.</summary>
    static void FindParking(Snap s, TrafficResult r, float[][] arr)
    {
        int m = s.Edges; r.Search = new float[m]; r.ParkDay = new float[m]; r.ParkNight = new float[m]; r.LotDay = new float[s.Lots.Length]; r.LotNight = new float[s.Lots.Length]; const float G = 128; var cell = new Dictionary<(int, int), List<int>>(); (int, int) At(Vector2 p) => ((int)(p.X / G), (int)(p.Y / G));
        for (int i = 0; i < m; i++) if (s.Bays[i] > 0) { var c = At(s.Mid[i]); if (!cell.TryGetValue(c, out var l)) cell[c] = l = new(); l.Add(i); }
        for (int time = 0; time < 2; time++)
        {
            var need = new float[m]; var used = new float[m]; var lack = new float[m]; var walk = new float[m]; var lot = new float[s.Lots.Length]; bool day = time == 0; var bays = day ? s.BaysDay : s.Bays; for (int i = 0; i < m; i++) { need[i] = Math.Max(0, (day ? 0.42f * s.Cars_[i] + 0.80f * arr[0][i] + 0.10f * arr[1][i] + 0.15f * arr[2][i] : s.Cars_[i] + 0.04f * arr[1][i]) - s.Own[i]); if (s.Shut[i]) need[i] = 0; used[i] = Math.Min(need[i], bays[i]); lack[i] = need[i] - used[i]; }
            for (int pass = 0; pass < (OldParking ? 3 : 4); pass++) for (int i = 0; i < m; i++)
            {
                if (lack[i] < 0.3f) continue; float reach = pass == 0 ? 170 : pass == 1 ? 300 : pass == 2 ? ParkWalk : ParkFar, sum = 0; var c = At(s.Mid[i]); var near = new List<(int j, float w)>(); int span = pass + 2;
                for (int j = 0; j < s.Lots.Length; j++) { float d = s.Lots[j].p.DistanceTo(s.Mid[i]), free = s.Lots[j].bays - lot[j]; if (free > 0.1f && d < (pass == 3 ? ParkFar : Math.Min(reach + 80, ParkWalk))) { float w = free * 1.4f * MathF.Exp(-d / 130); near.Add((-1 - j, w)); sum += w; } }
                for (int x = c.Item1 - span; x <= c.Item1 + span; x++) for (int y = c.Item2 - span; y <= c.Item2 + span; y++) if (cell.TryGetValue((x, y), out var l)) foreach (int j in l) { float free = bays[j] - used[j]; if (j == i || free < 0.1f) continue; float d = s.Mid[j].DistanceTo(s.Mid[i]); if (d > reach) continue; float w = free * MathF.Exp(-d / 110); near.Add((j, w)); sum += w; }
                if (sum <= 0) continue; float want = pass == 3 ? lack[i] * 0.5f : lack[i]; foreach (var (j, w) in near) { float x = want * w / sum; if (j < 0) { x = Math.Min(x, s.Lots[-1 - j].bays - lot[-1 - j]); lot[-1 - j] += x; } else { x = Math.Min(x, bays[j] - used[j]); used[j] += x; } lack[i] -= x; walk[i] += x * (j < 0 ? s.Lots[-1 - j].p : s.Mid[j]).DistanceTo(s.Mid[i]); }
            }
            for (int i = 0; i < m; i++)
            {
                float full = bays[i] > 0 ? used[i] / bays[i] : need[i] > 0.5f ? 1 : 0, none = need[i] > 0.5f ? lack[i] / need[i] : 0; if (day) { r.ParkDay[i] = full + none; float look = (need[i] > 0.5f ? 8 + 85 * full * full * full * full : 0) + 420 * none + (need[i] > 0.5f ? walk[i] / need[i] / 1.35f : 0); r.Search[i] = s.Search[i] + (look - s.Search[i]) * 0.4f; } else r.ParkNight[i] = full + none; if (s.Shut[i]) { if (day) r.ParkDay[i] = 0.3f; else r.ParkNight[i] = 0.3f; }
            }
            for (int j = 0; j < lot.Length; j++) (day ? r.LotDay : r.LotNight)[j] = s.Lots[j].bays > 0 ? lot[j] / s.Lots[j].bays : 0;
        }
    }
}
