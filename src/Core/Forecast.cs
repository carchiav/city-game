using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>What a road that is not built yet would bring.</summary>
public sealed class Outlook
{
    /// <summary>Counted trips a day on the new road, averaged over its length. Junctions.Daily makes real vehicles of them.</summary>
    public float Cars;
    /// <summary>The street that loses the most cars, and how many trips a day. Null where that is not worth a word.</summary>
    public string Relief; public float Fewer; internal int ReliefId;
    /// <summary>How long it took on the worker, how long the game waited for it, and how many trips it looked at.</summary>
    public double Millis, Snap; public int Trips;
    /// <summary>All the player reads: one line. That a street would jam is not said: when it fills up others leave it, which these sums do not know, and it came true for one street in three (ForecastTest, 29 December).</summary>
    public string Line => Junctions.Daily(Cars) < 500 ? "Fewer than 500 cars a day" : $"About {Rough(Junctions.Daily(Cars)):N0} cars a day" + (Relief != null ? $", {Rough(Junctions.Daily(Fewer)):N0} fewer on {Relief}" : "");
    /// <summary>One digit that counts, and a half between small ones: more than that nobody knows before the road is there.</summary>
    public static float Rough(float x) { if (x < 1) return 0; float ten = MathF.Pow(10, MathF.Floor(MathF.Log10(x))), d = x / ten; return ten * (d < 3 ? MathF.Round(d * 2) / 2 : MathF.Round(d)); }
}
/// <summary>
/// Tells what a road will bring before it is paid for. The city already counts who drives where (Traffic.cs). Everybody who passes near the new road looks whether it would be quicker for them, by the same times and with
/// the same spread of tastes as in a real count; then the times are worked out again with the new traffic, a few times over. Where people want to go stays as it is, although a new road changes that too in the long run.
/// Nothing here touches the city: it works on copies, and the junctions that change are laid out in a small network of their own.
/// </summary>
public sealed partial class City
{
    /// <summary>What the sums do not know about a way, as a share of the time it takes.</summary>
    const float Unsure = 0.01f;
    RoadPlan _foreFor; int _foreNet = -1; long _foreSince; Task<Outlook> _fore; CancellationTokenSource _foreStop; bool _foreAsked; Outlook _foreSaid;
    /// <summary>Milliseconds the pointer has to rest before anything is worked out.</summary>
    public const int ForeRest = 250;

    /// <summary>What this plan will bring, or null while nobody knows yet: the pointer still moves, or it is being worked out. Nothing for a dead end. Call it every frame with the plan that is shown.</summary>
    public Outlook Foresee(RoadPlan plan)
    {
        if (plan == null || !plan.Ok || plan.Type.IsPath || plan.Type.IsRail || plan.Type.IsSubway || plan.Cross.Count(c => !c.Over) < 2) { StopForesee(); return null; }
        if (plan != _foreFor || Net.Version != _foreNet) { StopForesee(); _foreFor = plan; _foreNet = Net.Version; _foreSince = System.Environment.TickCount64; return null; }
        if (_foreSaid != null) return _foreSaid; if (_fore == null) { if (_foreAsked || System.Environment.TickCount64 - _foreSince < ForeRest || !Counted) return null; _foreAsked = true; var look = LookAt(plan); if (look == null) return null; var stop = _foreStop = new(); _fore = Task.Run(() => look.Work(stop.Token)); return null; }
        if (!_fore.IsCompleted) return null; var t = _fore; _fore = null; if (t.IsCompletedSuccessfully) return _foreSaid = t.Result; if (t.IsFaulted) GD.PushError(t.Exception?.InnerException?.ToString()); return null;
    }
    /// <summary>The first look of all takes ten times as long as the others, because its code is made ready. This does it behind the loading screen.</summary>
    public void WarmForesee() { if (Net.Edges.Values.FirstOrDefault(e => !e.T.IsPath && !e.T.Fast) is not { } e) return; var p = new RoadPlan { Pieces = new() { e.C }, Type = e.T, Length = e.Length }; p.Cross.Add(new() { Node = e.A }); p.Cross.Add(new() { E = e, S = e.Length / 2 }); LookAt(p); }
    void StopForesee() { _foreStop?.Cancel(); _foreStop = null; _fore = null; _foreFor = null; _foreSaid = null; _foreAsked = false; }
    /// <summary>For tests: the same at once.</summary>
    internal Outlook ForeseeNow(RoadPlan plan) { var look = LookAt(plan); return look?.Work(default); }

    // ------------------------------------------------------------ copies

    /// <summary>The network the junctions of a plan are laid out in. Only one worker uses it at a time.</summary>
    readonly Pad _pad = new();
    sealed class Pad { public RoadNetwork Net; public RoadPlanner Planner; public TrafficResult For; public Dictionary<int, int> At; }

    /// <summary>Copies what lies around a plan. Runs on the main thread, so it has to be quick.</summary>
    Look3 LookAt(RoadPlan plan)
    {
        long t0 = System.Diagnostics.Stopwatch.GetTimestamp(); var box = plan.Pieces[0].Bounds(0); foreach (var p in plan.Pieces) box = box.Merge(p.Bounds(0)); float reach = Math.Clamp(2 * plan.Length, 600, 1600); HashSet<RoadEdge> near; while (true) { near = Net.EdgesIn(box.Grow(reach)); if (near.Count <= 2600 || reach < 400) break; reach *= 0.7f; }
        var l = new Look3(plan, _pad, Traffic, near.Count); foreach (var e in near) if (!e.T.IsPath && !e.T.IsRail && !e.T.IsSubway) l.Add(e, e.FreeTime * (1 + 0.35f * e.Wear) + Pushed(e).car * e.Cross.Length, Junctions.Sat * (e.T.Kind == RoadKind.Street ? 0.6f : 1) * Math.Max(1, e.MostLanes(0)) * (e.Crash > 0 ? 0.45f : 1) * (1 - Pushed(e).red));
        // What the junctions close by can take now, by the same sum as in a count. Further away the numbers of the last count will do.
        var mid = plan.At(plan.Length / 2, out _); foreach (var n in l.Nodes.Keys.Where(n => n.Legs.Length is > 2 and <= 16).Select(n => (n, d: n.P.DistanceTo(mid))).Where(x => x.d < plan.Length / 2 + 450).OrderBy(x => x.d).Take(90).Select(x => x.n)) l.Caps(n);
        foreach (var c in plan.Cross) if (!c.Over) { if (c.Node != null) l.Copy(c.Node); else { l.Copy(c.E.A); l.Copy(c.E.B); } } foreach (var (e, _, _) in plan.Trims) { l.Copy(e.A); l.Copy(e.B); } foreach (var (e, _) in plan.Square) { l.Copy(e.A); l.Copy(e.B); foreach (var n in new[] { e.A, e.B }) foreach (var x in n.Edges) l.Copy(x.Other(n)); }
        l.Snap = System.Diagnostics.Stopwatch.GetElapsedTime(t0).TotalMilliseconds; return l;
    }

    /// <summary>One look into the future: copies of the roads around the plan, and the sums on them.</summary>
    sealed class Look3
    {
        readonly RoadPlan _plan; readonly Pad _pad; readonly TrafficResult _r; public double Snap;
        // One number for each road, or two or four: by direction, and by morning and evening.
        readonly List<int> _id = new(); readonly List<string> _name = new(); readonly List<float> _free = new(), _link = new(), _len = new(); readonly List<bool> _one = new(), _new = new();
        readonly List<int> _tail = new(), _head = new(); /* by road * 2 + direction */ readonly List<float> _real = new(), _flow = new(), _was = new(), _cap = new(), _basic = new(), _cars = new(), _day = new(); /* times, flows and room by (road * 2 + direction) * 2 + rush */
        readonly List<bool> _gone = new();
        public readonly Dictionary<RoadNode, int> Nodes = new(); int _nodes; readonly Dictionary<RoadEdge, int> _at = new(); readonly Dictionary<int, int> _byId;
        sealed class NodeCopy { public int Id; public Vector2 P; public float Y; public byte Set; public LaneLink[] Links; public HashSet<int> Known, Own; public Dictionary<int, int> Wide; }
        readonly Dictionary<int, NodeCopy> _nc = new(); readonly Dictionary<int, (int a, int b, RoadType t, Curve2 c, float[] y, bool[] br, string name, RoadOpt opt, float[] cross, float crash)> _ec = new();
        public Look3(RoadPlan plan, Pad pad, TrafficResult r, int n) { _plan = plan; _pad = pad; _r = r; _byId = new(n); }

        // ------------------------------------------------------------ on the main thread

        /// <summary>A junction with right turns only counts as two, one for each side of its main road, as in a count.</summary>
        int Of(RoadNode n, int half) { if (!Nodes.TryGetValue(n, out int i)) { Nodes[n] = i = _nodes; _nodes += 2; } return i + half; }
        public void Add(RoadEdge e, float free, float link)
        {
            int i = _id.Count; _at[e] = i; _byId[e.Id] = i; _id.Add(e.Id); _name.Add(e.Name); _free.Add(free); _link.Add(link); _len.Add(e.Length); _one.Add(e.T.OneWay); _new.Add(false); _gone.Add(false);
            _tail.Add(Of(e.A, e.A.Half(e, true, true))); _head.Add(Of(e.B, e.B.Half(e, false, false))); _tail.Add(Of(e.B, e.B.Half(e, false, true))); _head.Add(Of(e.A, e.A.Half(e, true, false)));
            for (int w = 0; w < 2; w++)
            {
                var n = w == 0 ? e.B : e.A; bool arm = n.Legs.Length > 2; _cars.Add(e.Cars[w] + e.Trucks[w]); _day.Add(0); float am = Junctions.Flow(e, w, Junctions.Am + 0.5f), pm = Junctions.Flow(e, w, Junctions.Pm + 0.5f); _flow.Add(am); _flow.Add(pm); _was.Add(am); _was.Add(pm); _real.Add(e.Time[w]); _real.Add(e.Time[w]); _cap.Add(arm ? 0 : 1e6f); _cap.Add(arm ? 0 : 1e6f); float basic = Basic(n, e); _basic.Add(basic); _basic.Add(basic);
            }
        }
        static float Basic(RoadNode n, RoadEdge e)
        {
            if (n.Shape is JunctionShape.Through or JunctionShape.Bend || n.Legs.Length < 2) return 0; if (n.Control == NodeControl.Signals) return 9; if (n.Control == NodeControl.AllStop) return 6; int me = -1; for (int i = 0; i < n.Legs.Length; i++) if (n.Legs[i].E == e) me = i;
            if (n.Control == NodeControl.RightOnly) return me == n.MainA || me == n.MainB ? 0 : e.T.Merges ? 1 : 4; return n.Control == NodeControl.Stop && me >= 0 && n.Legs[me].Stop ? 5 : 1;
        }
        readonly float[] _qa = new float[16], _qp = new float[16], _ca = new float[16], _cp = new float[16];
        public void Caps(RoadNode n)
        {
            for (int j = 0; j < n.Legs.Length; j++) { var l = n.Legs[j]; _qa[j] = l.CanArrive ? Junctions.Flow(l.E, l.Way, Junctions.Am + 0.5f) : 0; _qp[j] = l.CanArrive ? Junctions.Flow(l.E, l.Way, Junctions.Pm + 0.5f) : 0; }
            RoadEdge.AtHour = 1; Junctions.Capacity(n, _qa, _ca, true); Junctions.Capacity(n, _qp, _cp, true); RoadEdge.AtHour = 0; for (int j = 0; j < n.Legs.Length; j++) { var l = n.Legs[j]; if (!l.CanArrive || !_at.TryGetValue(l.E, out int i)) continue; float open = 1 - 0.8f * l.E.Blocked[l.Way]; int k = (i * 2 + l.Way) * 2; _cap[k] = _ca[j] * open; _cap[k + 1] = _cp[j] * open; }
        }
        public void Copy(RoadNode n)
        {
            if (!_nc.ContainsKey(n.Id)) Note(n); foreach (var e in n.Edges)
            {
                if (_ec.ContainsKey(e.Id)) continue; foreach (var x in new[] { e.A, e.B }) if (!_nc.ContainsKey(x.Id)) Note(x); _ec[e.Id] = (e.A.Id, e.B.Id, e.T, e.C, (float[])e.Y.Clone(), (bool[])e.Bridge.Clone(), e.Name, e.Opt, e.Cross, e.Crash);
            }
            void Note(RoadNode x) => _nc[x.Id] = new NodeCopy { Id = x.Id, P = x.P, Y = x.Y, Set = x.Set, Links = x.Links, Known = x.Known == null ? null : new(x.Known), Own = x.Own == null ? null : new(x.Own), Wide = x.Wide == null ? null : new(x.Wide) };
        }

        // ------------------------------------------------------------ on the worker

        readonly Dictionary<RoadEdge, int> _e2 = new(); /* roads of the small network */ readonly List<Arms> _changed = new(); int[] _headOf, _headLeg, _tailLeg, _tailOf; /* which changed junction an arc ends at or leaves from, and as which arm */
        sealed class Arms { public RoadNode N; public float[] Q = new float[16], C = new float[16], T; public int[] In = new int[16]; }
        int[][] _pieces; /* what became of each road that was cut */ float[][] _share; readonly List<int> _way = new(); /* the new road, piece by piece */ readonly List<bool> _turned = new(); int[] _stop; float[] _t; CancellationToken _off;

        public Outlook Work(CancellationToken off)
        {
            lock (_pad)
            {
                _off = off; long t0 = System.Diagnostics.Stopwatch.GetTimestamp(); if (off.IsCancellationRequested) return null; Known(); Build(); if (off.IsCancellationRequested) return null; var o = new Outlook { Snap = Snap }; if (_stop.Length > 1) { Share(o); if (off.IsCancellationRequested) return null; Tell(o); } o.Millis = System.Diagnostics.Stopwatch.GetElapsedTime(t0).TotalMilliseconds; return o;
            }
        }
        /// <summary>The times drivers go by, morning and evening apart, and what junctions further away can take.</summary>
        void Known()
        {
            if (_pad.For != _r) { var at = new Dictionary<int, int>(_r.EdgeId.Length); for (int i = 0; i < _r.EdgeId.Length; i++) at[_r.EdgeId[i]] = i; _pad.At = at; _pad.For = _r; }
            for (int i = 0; i < _id.Count; i++)
            {
                bool known = _pad.At.TryGetValue(_id[i], out int k); for (int w = 0; w < 2; w++) { int a = i * 2 + w; if (known && _r.Rush != null) { _real[a * 2] = _r.Rush[k * 4 + w]; _real[a * 2 + 1] = _r.Rush[k * 4 + 2 + w]; } if (_cap[a * 2] > 0) continue; float lets = known && _r.Lets != null ? _r.Lets[k * 2 + w] : 1e6f; _cap[a * 2] = _cap[a * 2 + 1] = lets; }
            }
        }

        /// <summary>Lays the plan out in the small network, as the city would build it, and takes over what changes: roads that are cut, junctions that are new or get one more arm, and the new road.</summary>
        void Build()
        {
            var net = _pad.Net ??= new RoadNetwork(); var planner = _pad.Planner ??= new RoadPlanner(net, null); if (net.Edges.Count > 0) net.Swap(net.Edges.Values.ToList()); var ns = new Dictionary<int, RoadNode>(); var es = new Dictionary<int, RoadEdge>(); foreach (var c in _nc.Values) { var n = net.AddNode(c.P, c.Y, c.Id); n.Set = c.Set; n.Links = c.Links; n.Known = c.Known; n.Own = c.Own; n.Wide = c.Wide; ns[c.Id] = n; }
            foreach (var (id, c) in _ec) { var e = net.AddEdge(ns[c.a], ns[c.b], c.t, c.c, c.y, c.br, c.name, id, c.opt); e.Cross = c.cross; e.Crash = c.crash; es[id] = e; if (_byId.TryGetValue(id, out int i)) _e2[e] = i; }
            var arms0 = ns.ToDictionary(x => x.Value, x => x.Value.Edges.Count); var p = new RoadPlan { Pieces = _plan.Pieces, Type = _plan.Type, Length = _plan.Length, Y = _plan.Y, Bridge = _plan.Bridge, From = _plan.From, To = _plan.To, Exact = _plan.Exact };
            foreach (var c in _plan.Cross) { var q = c; q.E = c.E == null ? null : es.GetValueOrDefault(c.E.Id); q.Node = c.Node == null ? null : ns.GetValueOrDefault(c.Node.Id); if (!c.Over) p.Cross.Add(q); } foreach (var (e, s, k) in _plan.Trims) if (es.TryGetValue(e.Id, out var x)) p.Trims.Add((x, s, k)); foreach (var (e, tip) in _plan.Square) if (es.TryGetValue(e.Id, out var x)) p.Square.Add((x, tip));
            if (net.Edges.Count == 0) { _stop = Array.Empty<int>(); return; } net.Commit(); planner.Build(p);

            // What is there now that was not there before: pieces of a road that was cut, or of the new one.
            int old = _id.Count; _pieces = new int[old][]; _share = new float[old][]; var cut = es.Where(x => !net.Edges.ContainsKey(x.Key) && _byId.ContainsKey(x.Key)).Select(x => (x.Value, i: _byId[x.Key])).ToList(); var found = new Dictionary<int, List<(float s, int i, bool turned)>>(); var made = new List<(float s, int i, bool turned, RoadEdge e)>();
            foreach (var (e, i) in cut) { _gone[i] = true; found[i] = new(); }
            foreach (var e in net.Edges.Values)
            {
                if (_e2.ContainsKey(e) || es.TryGetValue(e.Id, out var same) && same == e) continue; var m = e.C.At(e.Length / 2); var dir = e.C.Dir(e.Length / 2); int from = -1; float at = 0; bool turned = false; foreach (var (x, i) in cut) { float s = x.C.Closest(m, out float d); if (d < 1.5f && x.T == e.T && MathF.Abs(x.C.Dir(s).Dot(dir)) > 0.95f) { from = i; at = s; turned = x.C.Dir(s).Dot(dir) < 0; break; } }
                float acc = 0, best = 3; int on = -1; float where = 0; bool back = false; for (int k = 0; k < _plan.Pieces.Count; k++) { var c = _plan.Pieces[k]; float s = c.Closest(m, out float d); if (d < best) { best = d; on = k; where = acc + s; back = c.Dir(s).Dot(dir) < 0; } acc += c.Length; }
                int n = _id.Count; _e2[e] = n; _id.Add(-1); _name.Add(e.Name); float free = e.FreeTime; _free.Add(free); _link.Add(Junctions.Sat * (e.T.Kind == RoadKind.Street ? 0.6f : 1) * Math.Max(1, e.MostLanes(0))); _len.Add(e.Length); _one.Add(e.T.OneWay); _gone.Add(false); bool isNew = on >= 0 && (from < 0 || best < 0.5f && e.T == _plan.Type && from < 0); _new.Add(isNew);
                float part = from >= 0 ? Math.Clamp(e.Length / _len[from], 0, 1) : 0; for (int w = 0; w < 2; w++) { int o = from < 0 ? -1 : from * 2 + (turned ? 1 - w : w); _cars.Add(o < 0 ? 0 : _cars[o]); _day.Add(0); for (int h = 0; h < 2; h++) { _flow.Add(o < 0 ? 0 : _flow[o * 2 + h]); _was.Add(o < 0 ? 0 : _was[o * 2 + h]); _real.Add(0); _cap.Add(1e6f); _basic.Add(0); } _tail.Add(0); _head.Add(0); }
                if (from >= 0) found[from].Add((at, n, turned)); else if (isNew) made.Add((where, n, back, e));
            }
            foreach (var (i, l) in found) { l.Sort((a, b) => a.s.CompareTo(b.s)); if (l.Count == 0) { _gone[i] = false; continue; } _pieces[i] = l.Select(x => x.i * 2 + (x.turned ? 1 : 0)).ToArray(); _share[i] = l.Select(x => _len[x.i]).ToArray(); }

            // Junctions with other arms than before: they count by what the small network says.
            var changed = new HashSet<RoadNode>(); foreach (var n in net.Nodes.Values) if (n.Legs.Length > 0 && (!arms0.TryGetValue(n, out int k) || k != n.Edges.Count || n.Edges.Any(e => _new[_e2.GetValueOrDefault(e, 0)] && _e2.ContainsKey(e)))) changed.Add(n);
            int all = _id.Count * 2; _headOf = new int[all]; _headLeg = new int[all]; _tailLeg = new int[all]; _tailOf = new int[all]; Array.Fill(_headOf, -1); Array.Fill(_tailOf, -1); var idx = new Dictionary<int, int>(); foreach (var (n, i) in Nodes) idx[n.Id] = i; int Spot(RoadNode n) { if (ns.TryGetValue(n.Id, out var was) && was == n && idx.TryGetValue(n.Id, out int i)) return i; if (!idx.TryGetValue(-n.Id - 1, out i)) { idx[-n.Id - 1] = i = _nodes; _nodes += 2; } return i; }
            foreach (var (e, i) in _e2)
            {
                if (_gone[i] || !net.Edges.ContainsKey(e.Id)) continue; bool fresh = i >= old, a = changed.Contains(e.A), b = changed.Contains(e.B); if (fresh || a) { _tail[i * 2] = Spot(e.A) + (a ? e.A.Half(e, true, true) : OldHalf(e, true, true)); _head[i * 2 + 1] = Spot(e.A) + (a ? e.A.Half(e, true, false) : OldHalf(e, true, false)); } if (fresh || b) { _head[i * 2] = Spot(e.B) + (b ? e.B.Half(e, false, false) : OldHalf(e, false, false)); _tail[i * 2 + 1] = Spot(e.B) + (b ? e.B.Half(e, false, true) : OldHalf(e, false, true)); }
            }
            // The half of a far junction that a piece belongs to is the one its road belonged to.
            int OldHalf(RoadEdge e, bool atStart, bool leaving) { int me = _e2[e]; foreach (var (i, l) in found) foreach (var (_, n, turned) in l) if (n == me) { bool s = atStart != turned; int x = leaving ? s ? _tail[i * 2] : _tail[i * 2 + 1] : s ? _head[i * 2 + 1] : _head[i * 2]; return x & 1; } return 0; }
            foreach (var n in changed)
            {
                if (n.Legs.Length > 16) continue; var x = new Arms { N = n, T = new float[n.Legs.Length * n.Legs.Length] }; int me = _changed.Count; _changed.Add(x); for (int j = 0; j < n.Legs.Length; j++) { var l = n.Legs[j]; x.In[j] = -1; if (!_e2.TryGetValue(l.E, out int i)) continue; int arrive = i * 2 + l.Way, leave = i * 2 + 1 - l.Way; x.In[j] = arrive; _headOf[arrive] = me; _headLeg[arrive] = j; _tailOf[leave] = me; _tailLeg[leave] = j; }
            }

            // Times on the pieces: the drive shared out by length, the wait at the end only where that end still is the same.
            foreach (var (i, l) in found) if (_pieces[i] != null) for (int w = 0; w < 2; w++) for (int h = 0; h < 2; h++)
            {
                int o = (i * 2 + w) * 2 + h; float drive = _free[i] * Delay_(_was[o] / _link[i]), wait = Math.Max(0, _real[o] - drive), len = l.Sum(x => _len[x.i]); for (int k = 0; k < l.Count; k++) { int arc = l[k].i * 2 + (l[k].turned ? 1 - w : w); bool last = w == 0 ? k == l.Count - 1 : k == 0; float share = _len[l[k].i] / Math.Max(1, len); _real[arc * 2 + h] = drive * share + (last ? wait : 0); if (last) { _cap[arc * 2 + h] = _cap[o]; _basic[arc * 2 + h] = _basic[o]; } }
            }
            made.Sort((a, b) => a.s.CompareTo(b.s)); foreach (var (_, i, turned, _) in made) { _way.Add(i); _turned.Add(turned); }
            // Places where the new road meets the others.
            var stops = new List<int>(); if (made.Count > 0) for (int k = 0; k <= made.Count; k++) { var e = made[Math.Min(k, made.Count - 1)].e; bool turned = made[Math.Min(k, made.Count - 1)].turned; var n = (k == made.Count) != turned ? e.B : e.A; stops.Add(n.Edges.Any(x => !x.T.IsPath && (!_e2.TryGetValue(x, out int q) || !_new[q])) ? k : -1); } _meets = stops.ToArray(); _stop = stops.Where(k => k >= 0).ToArray();
            for (int k = 0; k < _way.Count; k++) for (int d = 0; d < 2; d++) { int arc = Arc(k, d); for (int h = 0; h < 2; h++) _real[arc * 2 + h] = _free[_way[k]]; }
        }
        int[] _meets; /// <summary>The arc along piece k of the new road, with the plan (0) or against it (1).</summary>
        int Arc(int k, int d) => _way[k] * 2 + (_turned[k] ? 1 - d : d);

        // ------------------------------------------------------------ who changes over

        /// <summary>How much people differ in what they find quick (City.Taste), and how many times the sum goes round.</summary>
        const int Rounds = 8, Most = 5000;
        sealed class Ride { public int[] Way; public float W; public byte Class; public int Rush; public bool Starts, Ends; /* the home street, whose taste they all share; 0 when it is not known */ public int Who; }
        static readonly float[][] Hours = { new[] { Junctions.At(Junctions.Out, Junctions.Am + 0.5f), Junctions.At(Junctions.Out, Junctions.Pm + 0.5f) }, new[] { Junctions.At(Junctions.Home, Junctions.Am + 0.5f), Junctions.At(Junctions.Home, Junctions.Pm + 0.5f) }, new[] { Junctions.At(Junctions.Other, Junctions.Am + 0.5f), Junctions.At(Junctions.Other, Junctions.Pm + 0.5f) }, new[] { 2 * Junctions.At(Junctions.Lorry, Junctions.Am + 0.5f), 2 * Junctions.At(Junctions.Lorry, Junctions.Pm + 0.5f) } };

        List<Ride> Rides()
        {
            var seen = new HashSet<Trip>(ReferenceEqualityComparer.Instance as IEqualityComparer<Trip>); var trips = new List<Trip>(); for (int i = 0; i < _pieces.Length; i++) if (_r.CarTrips.TryGetValue(_id[i], out var l)) foreach (var t in l) if (seen.Add(t)) trips.Add(t);
            int every = trips.Count / Most + 1; var rides = new List<Ride>(Math.Min(trips.Count, Most + 1)); var sum = new float[_pieces.Length * 2]; var way = new List<int>();
            for (int q = 0; q < trips.Count; q += every)
            {
                // The longest stretch of the way that lies on the roads around here.
                var t = trips[q]; var es = t.Edges; var ds = t.Dirs; if (es == null || ds == null || es.Length != ds.Length || t.Weight <= 0) continue; int from = 0, len = 0; for (int i = 0; i < es.Length;) { if (!_byId.ContainsKey(es[i])) { i++; continue; } int j = i; while (j < es.Length && _byId.ContainsKey(es[j])) j++; if (j - i > len) { from = i; len = j - i; } i = j; } if (len == 0) continue;
                var r = new Ride { W = t.Weight, Class = (byte)(t.Mode == Mode.Truck ? 3 : t.Purpose == Purpose.Work ? t.Back ? 1 : 0 : 2), Rush = t.Back ? 1 : 0, Starts = from == 0, Ends = from + len == es.Length }; if (t.Mode != Mode.Truck && !t.Through) { int home = t.Back ? es[^1] : es[0]; r.Who = _byId.TryGetValue(home, out int hi) && _pieces[hi] != null ? 0 : home; } way.Clear();
                for (int i = from; i < from + len; i++)
                {
                    int e = _byId[es[i]], w = ds[i] & 1; sum[e * 2 + w] += t.Weight; if (_pieces[e] is not { } p) { way.Add(e * 2 + w); continue; }
                    int a = 0, b = p.Length; if (i == 0 || i == es.Length - 1) { /* somewhere along this road they begin or end */ float u = (uint)(t.From * 7919 + t.To * 104729) % 1000 / 1000f * _share[e].Sum(); int at = 0; while (at < p.Length - 1 && u > _share[e][at]) u -= _share[e][at++]; if (es.Length == 1) { a = at; b = at + 1; } else if (i == 0 == (w == 0)) a = at; else b = at + 1; }
                    if (w == 0) for (int k = a; k < b; k++) way.Add(p[k]); else for (int k = b - 1; k >= a; k--) way.Add(p[k] ^ 1);
                }
                if (way.Count < 2 && (r.Starts || r.Ends)) continue; r.Way = way.ToArray(); rides.Add(r);
            }
            // The samples stand for everybody: together they have to give the traffic that is counted on these roads.
            foreach (var r in rides) { float has = 0, says = 0; foreach (int a in r.Way) { int e = a / 2, w = a & 1; if (e >= _pieces.Length) { for (int i = 0; i < _pieces.Length; i++) if (_pieces[i] is { } p) { int at = Array.FindIndex(p, x => x / 2 == e); if (at >= 0) { w ^= p[at] & 1; e = i; break; } } } if (e >= _pieces.Length) continue; has += _cars[e * 2 + w]; says += sum[e * 2 + w]; } r.W *= says > 0 ? Math.Clamp(has / says, 0.05f, 40) : 0; }
            return rides;
        }

        float Time(int arc, int h)
        {
            int k = arc * 2 + h, e = arc / 2; float drive = _free[e] * Delay_(_flow[k] / _link[e]), wait = _cap[k] > 9e5f ? _basic[k] : Junctions.Wait(_flow[k] / _cap[k], _cap[k], _basic[k]); return drive + wait;
        }

        void Share(Outlook o)
        {
            int m = _id.Count * 2, T = _stop.Length; _t = new float[m * 2]; var start = new float[m * 2]; for (int a = 0; a < m; a++) if (!_gone[a / 2]) for (int h = 0; h < 2; h++) { _t[a * 2 + h] = Math.Max(0.1f, _real[a * 2 + h]); start[a * 2 + h] = _headOf[a] >= 0 || _new[a / 2] ? -1 : Time(a, h); }
            var rides = Rides(); o.Trips = rides.Count; if (_off.IsCancellationRequested) return;
            // Which arcs leave and reach each spot. The new road itself is left out: its own times are added in between.
            var outs = new int[_nodes + 1]; var ins = new int[_nodes + 1]; var outArc = new int[m]; var inArc = new int[m]; bool Use(int a) => !_gone[a / 2] && !_new[a / 2] && ((a & 1) == 0 || !_one[a / 2]); for (int a = 0; a < m; a++) if (Use(a)) { outs[_tail[a] + 1]++; ins[_head[a] + 1]++; } for (int i = 0; i < _nodes; i++) { outs[i + 1] += outs[i]; ins[i + 1] += ins[i]; } var fo = outs.ToArray(); var fi = ins.ToArray(); for (int a = 0; a < m; a++) if (Use(a)) { outArc[fo[_tail[a]]++] = a; inArc[fi[_head[a]]++] = a; }
            var spot = new (int a, int b)[T]; for (int q = 0; q < T; q++) { int k = _stop[q]; if (k < _way.Count) { int a = Arc(k, 0); spot[q] = (_tail[a] & ~1, 0); } else { int a = Arc(k - 1, 0); spot[q] = (_head[a] & ~1, 0); } }
            var to = new float[T * 2][]; var from = new float[T * 2][]; var toBy = new int[T * 2][]; var fromBy = new int[T * 2][]; var turns = _changed.Select(c => new float[c.T.Length]).ToArray(); var flow = new float[m * 2]; var day = new float[m]; var old = _flow.ToArray(); var oldDay = _cars.ToArray(); var path = new List<int>(); var p0 = new float[400]; var ea = new float[T]; var eb = new float[T]; var ia = new int[T]; var ib = new int[T];
            Capacities(true, null);
            for (int round = 0; round < Rounds; round++)
            {
                if (_off.IsCancellationRequested) return; Parallel.For(0, T * 4, new ParallelOptions { MaxDegreeOfParallelism = 6 }, x => { int q = x / 4, h = x >> 1 & 1, k = q * 2 + h; if ((x & 1) == 0) (from[k], fromBy[k]) = Reach(spot[q].a, h, outs, outArc, _head); else (to[k], toBy[k]) = Reach(spot[q].a, h, ins, inArc, _tail); });
                Array.Clear(flow); Array.Clear(day); foreach (var t in turns) Array.Clear(t);
                foreach (var r in rides)
                {
                    var way = r.Way; int n = way.Length, h = r.Rush; if (p0.Length < n + 1) p0 = new float[n * 2]; float all = 0; for (int k = 0; k < n; k++) { p0[k] = all; all += _t[way[k] * 2 + h] * (k == 0 && r.Starts || k == n - 1 && r.Ends ? 0.5f : 1); } p0[n] = all;
                    // Where they would leave their way for the new road, and where they would come back to it.
                    float best = 1e9f, cutA = 0, cutB = 0; int ba = -1, bb = -1, bi = 0, bj = 0;
                    for (int q = 0; q < T; q++)
                    {
                        var f = from[q * 2 + h]; var g = to[q * 2 + h]; float a = 1e9f, b = 1e9f; int at = 0, bt = 0; for (int k = 0; k <= n; k++)
                        {
                            if (!(k == 0 && r.Starts) && !(k == n && r.Ends)) { int node = k < n ? _tail[way[k]] : _head[way[n - 1]]; if (g[node] + p0[k] < a) { a = g[node] + p0[k]; at = k; } if (f[node] + all - p0[k] < b) { b = f[node] + all - p0[k]; bt = k; } }
                        }
                        if (r.Starts && !_one[way[0] / 2]) { int back = way[0] ^ 1, node = _head[back]; float x = _t[back * 2 + h] * 0.5f; if (g[node] + x < a) { a = g[node] + x; at = -1; } } if (r.Ends && !_one[way[n - 1] / 2]) { int back = way[n - 1] ^ 1, node = _tail[back]; float x = _t[back * 2 + h] * 0.5f; if (f[node] + x < b) { b = f[node] + x; bt = -1; } }
                        ea[q] = a; eb[q] = b; ia[q] = at; ib[q] = bt;
                    }
                    for (int d = 0; d < (_plan.Type.OneWay ? 1 : 2); d++) for (int q = 0; q < T; q++) { if (ea[q] > all * 1.6f + 60) continue; float run = 0; int k = _stop[q]; for (int z = q + (d == 0 ? 1 : -1); z >= 0 && z < T; z += d == 0 ? 1 : -1) { while (k != _stop[z]) { run += _t[Arc(d == 0 ? k : k - 1, d) * 2 + h]; k += d == 0 ? 1 : -1; } if (ea[q] + run + eb[z] < best) { best = ea[q] + run + eb[z]; ba = q; bb = z; bi = ia[q]; bj = ib[z]; } } }
                    int came = -1, goes = -1; void Path() { path.Clear(); came = bi < 0 ? way[0] ^ 1 : bi > 0 ? way[bi - 1] : -1; if (came >= 0) path.Add(came); { var g = toBy[ba * 2 + h]; int node = bi < 0 ? _head[way[0] ^ 1] : bi < n ? _tail[way[bi]] : _head[way[n - 1]]; for (int guard = 0; guard < 400 && g[node] >= 0; guard++) { int a = g[node]; path.Add(a); node = _head[a]; } }
                    { int k = _stop[ba], end = _stop[bb]; while (k != end) { bool fwd = end > k; path.Add(Arc(fwd ? k : k - 1, fwd ? 0 : 1)); k += fwd ? 1 : -1; } } { int at = path.Count; var f = fromBy[bb * 2 + h]; int node = bj < 0 ? _tail[way[n - 1] ^ 1] : bj < n ? _tail[way[bj]] : _head[way[n - 1]]; for (int guard = 0; guard < 400 && f[node] >= 0; guard++) { int a = f[node]; path.Insert(at, a); node = _tail[a]; } } goes = bj < 0 ? way[n - 1] ^ 1 : bj < n ? way[bj] : -1; if (goes >= 0) path.Add(goes); }
                    float share = 0; if (ba >= 0)
                    {
                        cutA = bi < 0 ? 0 : p0[bi]; cutB = bj < 0 ? 0 : all - p0[bj]; float was = all - cutA - cutB, now = best - cutA - cutB; if (was > 0.5f && !(bi >= 0 && bj >= 0 && bj <= bi)) { if (now < was * 1.4f) share = Prefer(); }
                    }
                    float Prefer()
                    {
                        Path(); float sum = 0, odd = 0; void Feel(int a, float part, float sign) { float t = _t[a * 2 + h] * part; int id = _id[a / 2]; if (id < 0 || r.Who == 0) { sum += sign * t; odd += t * t; } else sum += sign * t * TasteOf(r.Who, id); } for (int k = Math.Max(0, bi); k < (bj < 0 ? n : bj); k++) Feel(way[k], k == 0 && r.Starts || k == n - 1 && r.Ends ? 0.5f : 1, -1);
                        for (int k = came >= 0 && bi > 0 ? 1 : 0; k < path.Count - (goes >= 0 && bj >= 0 ? 1 : 0); k++) Feel(path[k], k == 0 && bi < 0 || k == path.Count - 1 && bj < 0 ? 0.5f : 1, 1); float x = sum / (0.55f * MathF.Sqrt(odd * 0.075f * 0.075f + Unsure * Unsure * all * all) + 0.01f); return x > 12 ? 0 : 1 / (1 + MathF.Exp(x));
                    }
                    void Put(IReadOnlyList<int> l, float w) { for (int k = 0; k < l.Count; k++) { int a = l[k]; day[a] += w; flow[a * 2] += w * Junctions.Bustle * Hours[r.Class][0]; flow[a * 2 + 1] += w * Junctions.Bustle * Hours[r.Class][1]; if (k + 1 < l.Count && _headOf[a] is >= 0 and var c && _tailOf[l[k + 1]] == c) turns[c][_headLeg[a] * _changed[c].N.Legs.Length + _tailLeg[l[k + 1]]] += w; } }
                    float ww = r.W; if (share < 0.004f) { Turns(way, ww); continue; } Turns(way, ww * (1 - share)); void Turns(int[] l, float w) { for (int k = 0; k + 1 < l.Length; k++) if (_headOf[l[k]] is >= 0 and var c && _tailOf[l[k + 1]] == c) turns[c][_headLeg[l[k]] * _changed[c].N.Legs.Length + _tailLeg[l[k + 1]]] += w; }
                    float moved = ww * share; for (int k = Math.Max(0, bi); k < (bj < 0 ? n : bj); k++) { int a = way[k]; day[a] -= moved; flow[a * 2] -= moved * Junctions.Bustle * Hours[r.Class][0]; flow[a * 2 + 1] -= moved * Junctions.Bustle * Hours[r.Class][1]; }
                    Put(path, moved); if (came >= 0 && bi > 0) Off(came); if (goes >= 0 && bj >= 0) Off(goes); void Off(int a) { day[a] -= moved; flow[a * 2] -= moved * Junctions.Bustle * Hours[r.Class][0]; flow[a * 2 + 1] -= moved * Junctions.Bustle * Hours[r.Class][1]; }
                }
                // Not everybody at once, but as many as think again in each count after roads were built (Mixing). It matters: lights give an empty new road little green, and some never get going.
                float step = Math.Max(Rethink, Rethought * MathF.Pow(0.8f, round)); for (int a = 0; a < m; a++) { _day[a] += (day[a] - _day[a]) * step; for (int h = 0; h < 2; h++) { int k = a * 2 + h; _flow[k] += (Math.Max(0, old[k] + flow[k]) - _flow[k]) * step; } } Capacities(false, turns);
                for (int a = 0; a < m; a++) if (!_gone[a / 2]) for (int h = 0; h < 2; h++) { int k = a * 2 + h; float now = Time(a, h); _t[k] = Math.Max(0.1f, start[k] < 0 ? now : Math.Max(_free[a / 2], _real[k] + now - start[k])); }
            }
            float sumLen = 0, sum = 0; for (int k = 0; k < _way.Count; k++) { sumLen += _len[_way[k]]; sum += (_day[Arc(k, 0)] + _day[Arc(k, 1)]) * _len[_way[k]]; } o.Cars = sumLen > 0 ? sum / sumLen : 0;
        }
        /// <summary>What the junctions that change can take with the traffic of this round.</summary>
        void Capacities(bool first, float[][] turns)
        {
            RoadEdge.AtHour = 1; for (int c = 0; c < _changed.Count; c++)
            {
                var x = _changed[c]; var n = x.N; int k = n.Legs.Length; if (turns != null) { if (n.Turn.Length != k * k) n.Turn = new float[k * k]; Array.Copy(turns[c], n.Turn, k * k); }
                for (int h = 0; h < 2; h++)
                {
                    for (int j = 0; j < k; j++) x.Q[j] = n.Legs[j].CanArrive && x.In[j] >= 0 ? _flow[x.In[j] * 2 + h] : 0; if (k > 2) Junctions.Capacity(n, x.Q, x.C, true); for (int j = 0; j < k; j++) if (n.Legs[j].CanArrive && x.In[j] >= 0) { int a = x.In[j]; _cap[a * 2 + h] = k > 2 ? x.C[j] : 1e6f; _basic[a * 2 + h] = k < 2 ? 0 : Basic(n, n.Legs[j].E); }
                }
            }
            RoadEdge.AtHour = 0; if (first) foreach (var x in _changed) for (int j = 0; j < x.N.Legs.Length; j++) if (x.In[j] >= 0) for (int h = 0; h < 2; h++) _t[x.In[j] * 2 + h] = Math.Max(0.1f, Time(x.In[j], h));
        }

        /// <summary>The quickest way from one spot to all others around it, or from all others to it.</summary>
        (float[], int[]) Reach(int s, int h, int[] first, int[] arcs, List<int> next)
        {
            var d = new float[_nodes]; var by = new int[_nodes]; Array.Fill(d, 1e9f); Array.Fill(by, -1); var q = new PriorityQueue<int, float>(); d[s] = d[s + 1] = 0; q.Enqueue(s, 0); q.Enqueue(s + 1, 0);
            while (q.TryDequeue(out int u, out float at)) { if (at > d[u]) continue; if (at > 900) break; for (int k = first[u]; k < first[u + 1]; k++) { int a = arcs[k], v = next[a]; float t = at + _t[a * 2 + h]; if (t < d[v]) { d[v] = t; by[v] = a; q.Enqueue(v, t); } } } return (d, by);
        }

        // ------------------------------------------------------------ what to say

        void Tell(Outlook o)
        {
            float most = 500 / Junctions.Daily(1); for (int e = 0; e < _pieces.Length; e++) { float has = _cars[e * 2] + _cars[e * 2 + 1], less = -_day[e * 2] - _day[e * 2 + 1]; if (_gone[e] || less < most || less < has * 0.15f) continue; most = less; o.Relief = _name[e]; o.Fewer = less; o.ReliefId = _id[e]; }
        }
    }
}
