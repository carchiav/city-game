using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Two things that happen on the big roads whatever the city does: cars that only pass through, from one edge of the map to another, and waves of stop and go that run back through dense traffic without any cause in sight.</summary>
public sealed partial class City
{
    const int Tastes = 3;
    /// <summary>
    /// Through traffic: a share of the car trips people here make, between every two ways off the map that are not the same place, more between the bigger ones.
    /// They choose their way by the same times as everybody else, a few tastes apart, and only a part changes its mind at a time.
    /// </summary>
    static void PassBy(Snap s, TrafficResult r, float[][] sum, float cars, float[] turns, List<Trip> trips)
    {
        int m = s.Edges; var now = new[] { new float[m], new float[m] }; r.Pass = now; var rng = new Random(s.Seed + 77); float volume = 2 * cars * s.Share;
        if (volume > 0.5f && s.Exits.Count > 1)
        {
            // What the road at each end can take: nobody plans a journey through a place that is full before they get there.
            var gate = new Dictionary<int, (float into, float outof)>(); float Weight(int e) => s.Fast[e] ? s.Link[e] * 5 : s.Link[e] * (s.Rank[e] >= 2 ? 0.6f : 0.08f);
            foreach (int x in s.Exits) { float a = 0, b = 0; for (int k = s.Head[x]; k >= 0; k = s.Next[k]) if (s.ArcEdge[k] >= 0) a += Weight(s.ArcEdge[k]); gate[x] = (a, b); }
            for (int k = 0; k < s.Arcs; k++) if (s.ArcEdge[k] >= 0 && gate.TryGetValue(s.To[k], out var g)) gate[s.To[k]] = (g.into, g.outof + Weight(s.ArcEdge[k]));
            var trees = new Dictionary<int, Tree[]>(); foreach (var (x, g) in gate) if (g.into > 0) trees[x] = null;
            Parallel_(trees.Keys.ToArray(), x => { var l = new Tree[Tastes]; for (int v = 0; v < Tastes; v++) { var t = l[v] = new Tree(s.Nodes); t.Clear(); t.Seed(x, 0, 0); t.Run(s, s.There, 5171 * (v + 1), v == 1 ? s.P0 : s.T0, v == 1 ? s.P1 : s.T1); } return l; }, trees);
            var pairs = new List<(int a, int b, float w)>(); float all = 0; foreach (var (a, ga) in gate) if (ga.into > 0) foreach (var (b, gb) in gate) if (gb.outof > 0 && a != b && s.At_[a].DistanceTo(s.At_[b]) > 600 && trees[a][0].T[b] < 1e8f) { float w = ga.into * gb.outof; pairs.Add((a, b, w)); all += w; }
            var load = new Dictionary<int, float>(); foreach (var (a, b, w) in pairs) { float f = volume * w / all; load[a] = load.GetValueOrDefault(a) + f; load[~b] = load.GetValueOrDefault(~b) + f; }
            float Most(int x, bool into) { float cap = 0; for (int k = 0; k < s.Arcs; k++) if (s.ArcEdge[k] >= 0 && (into ? s.From[k] : s.To[k]) == x) cap += s.Link[s.ArcEdge[k]]; return 0.8f * cap / (Junctions.Bustle * Junctions.Other[Junctions.Pm]); }
            var room = load.ToDictionary(q => q.Key, q => Math.Min(1, Most(q.Key >= 0 ? q.Key : ~q.Key, q.Key >= 0) / Math.Max(1, q.Value)));
            foreach (var (a, b, w) in pairs)
            {
                float f = volume * w / all * Math.Min(room[a], room[~b]) / Tastes; if (f < 0.01f) continue; r.Passing += f * Tastes;
                for (int v = 0; v < Tastes; v++)
                {
                    var t = trees[a][v]; if (t.T[b] >= 1e8f) continue; var es = new List<int>(); var ds = new List<byte>(); int n = b, next = -1; byte nd = 0;
                    while (t.Pred[n] >= 0)
                    {
                        int k = t.Pred[n], e = s.ArcEdge[k]; if (e < 0) { n = s.From[k]; continue; } byte d = s.ArcDir[k]; now[d][e] += f; es.Add(s.Id[e]); ds.Add(d);
                        if (next >= 0) { int at = d == 0 ? s.B0[e] : s.A1[e], legs = s.NodeLegs[at], i = d == 0 ? s.LegB[e] : s.LegA[e], j = nd == 0 ? s.LegA[next] : s.LegB[next]; if (legs > 2 && i >= 0 && j >= 0) turns[s.NodeAt[at] + i * legs + j] += f; }
                        next = e; nd = d; n = s.From[k];
                    }
                    if (es.Count == 0) continue; es.Reverse(); ds.Reverse(); trips.Add(new Trip { Through = true, Wealth = (byte)(1 + rng.Next(3)), Mode = Mode.Car, Purpose = Purpose.Leisure, Weight = f, Edges = es.ToArray(), Dirs = ds.ToArray(), Meters = t.D[b], Seconds = t.T[b] });
                }
            }
        }
        float mix = s.Mix; for (int d = 0; d < 2; d++) for (int i = 0; i < m; i++) { float was = s.Pass[d][i]; now[d][i] = was + (now[d][i] - was) * mix; sum[4 + d][i] = Math.Max(0, sum[4 + d][i] + now[d][i] - was); }
    }
    static void Parallel_(int[] keys, Func<int, Tree[]> make, Dictionary<int, Tree[]> into) { var got = new Tree[keys.Length][]; System.Threading.Tasks.Parallel.For(0, keys.Length, i => got[i] = make(keys[i])); for (int i = 0; i < keys.Length; i++) into[keys[i]] = got[i]; }

    // ------------------------------------------------------------ slow freeways

    /// <summary>For tests: every piece of a slow freeway has a knot of standing cars at its end and empty road behind it, as up to 4.5.</summary>
    public static bool OldKnots; readonly Dictionary<int, (float share, ulong at)> _creep = new();
    /// <summary>The share of their speed cars drive at on a freeway that is slow but not stopped; 1 everywhere else. The equations keep the waiting cars of each piece at its end. Where the freeway simply goes on there,
    /// nobody stands before anything: those cars are spread over the whole piece and all of them drive slowly, down to walking speed where it is full, so a jam is one line from its first piece to its last. A piece that loses a lane keeps its standing queue.</summary>
    public float Creep(RoadEdge e, int w)
    {
        if (OldKnots || !e.T.TakesMergeLane) return 1; int key = e.Id * 2 + w; ulong now = Engine.GetProcessFrames(); if (_creep.TryGetValue(key, out var c) && now - c.at < 20) return c.share; float share = Creep1(e, w); _creep[key] = (share, now); return share;
    }
    static float Stands(RoadEdge e, int w, float wait) => wait / Math.Max(1, (e.Length - 6) * e.T.Lanes(w) / Junctions.Room * 0.9f);
    float Creep1(RoadEdge e, int w)
    {
        var n = w == 0 ? e.B : e.A; if (n.Outside || n.Control != NodeControl.None) return 1; var (go, wait, _) = Life.OnRoad(e, w, Hour); wait -= Life.InLine(e, w); /* who waits for an exit stands in its lane, and the others drive past */ if (wait < 0.5f) return 1;
        var d = w == 0 ? e.C.Dir(e.Length) : -e.C.Dir(0); RoadEdge best = null; int bw = 0; float most = 0.5f; foreach (var x in n.Edges) { if (x == e || !x.T.TakesMergeLane) continue; int xw = x.A == n ? 0 : 1; if (xw == 1 && x.T.OneWay) continue; float k = d.Dot(xw == 0 ? x.C.Dir(0) : -x.C.Dir(x.Length)); if (k > most) { most = k; best = x; bw = xw; } }
        if (best == null || best.T.Lanes(bw) < e.T.Lanes(w)) return 1; return Math.Clamp(go / (go + wait), Mathf.Lerp(0.12f, 0.04f, Mathf.SmoothStep(0.4f, 0.8f, Stands(e, w, wait))), 1); /* a full piece hardly moves at all: about walking speed */
    }

    // ------------------------------------------------------------ waves of stop and go

    /// <summary>Metres between two waves, and how fast they run back against the traffic: about ten miles an hour, on every highway in the world.</summary>
    const float WaveLength = 1150, WaveSpeed = 4.6f;
    readonly Dictionary<int, float> _chain = new(); int _chainFor = -1;
    /// <summary>How far down its highway each piece begins, so that a wave runs on from one piece into the one before.</summary>
    void Chain()
    {
        static bool Big(RoadEdge e) => e.T.Fast && e.T.Kind != RoadKind.Ramp; if (_chainFor >= 0 && !Touched(_chainFor, Big)) { _chainFor = RoadsVersion; return; } _chainFor = RoadsVersion; _chain.Clear();
        (RoadEdge, int) After(RoadEdge e, int w) { var n = w == 0 ? e.B : e.A; if (n.Outside) return (null, 0); var d = w == 0 ? e.C.Dir(e.Length) : -e.C.Dir(0); RoadEdge best = null; int bw = 0; float most = 0.5f; foreach (var x in n.Edges) { if (x == e || !Big(x)) continue; int xw = x.A == n ? 0 : 1; if (xw == 1 && x.T.OneWay) continue; float c = d.Dot(xw == 0 ? x.C.Dir(0) : -x.C.Dir(x.Length)); if (c > most) { most = c; best = x; bw = xw; } } return (best, bw); }
        var all = Net.Edges.Values.Where(Big).SelectMany(e => e.T.OneWay ? new[] { (e, 0) } : new[] { (e, 0), (e, 1) }).ToList(); var led = new HashSet<int>(); foreach (var (e, w) in all) { var (x, xw) = After(e, w); if (x != null) led.Add(x.Id * 2 + xw); }
        void Walk(RoadEdge e, int w) { float at = (e.Id * 389 + w * 211) % 5000; while (e != null && _chain.TryAdd(e.Id * 2 + w, at)) { at += e.Length; (e, w) = After(e, w); } }
        foreach (var (e, w) in all) if (!led.Contains(e.Id * 2 + w)) Walk(e, w); foreach (var (e, w) in all) Walk(e, w);
    }
    /// <summary>How ready this road is for waves: 0 while there is room to spare, 1 when it carries all it can. One driver who brakes a little is enough then, and everybody behind brakes a little more.</summary>
    public float Wavy(RoadEdge e, int w) { if (!e.T.Fast || e.T.Kind == RoadKind.Ramp) return 0; float load = Reaches(e, w) / (Junctions.Sat * Math.Max(1, e.CarLanes(w))); return Mathf.SmoothStep(0.55f, 0.95f, load); }
    /// <summary>How much longer a drive takes on a road with such waves than without, on average: some waves are small and some nearly stop everybody.</summary>
    public float WaveDrag(RoadEdge e, int w)
    {
        float g = Wavy(e, w); if (g < 0.03f) return 1; float wide = 0.05f + 0.13f * g, sum = 0; const int Sizes = 12, Steps = 24; for (int i = 0; i < Sizes; i++) { float deep = Math.Clamp(g * 1.25f - (i + 0.5f) / Sizes * 0.75f, 0, 0.93f); for (int k = 0; k < Steps; k++) sum += 1 / (1 - (deep < 0.05f ? 0 : deep) * (1 - Mathf.SmoothStep(wide * 0.45f, wide, (k + 0.5f) / Steps * 0.5f))); } return sum / (Sizes * Steps);
    }
    /// <summary>The share of their speed people drive at here because of a wave: 1 between the waves. It follows from the place and the time alone, so a wave is there before anybody looks, and still there, further back, when they look again.</summary>
    public float WaveAt(RoadEdge e, int w, float s, double time)
    {
        float slow = Creep(e, w); if (slow < 1) return slow; float g = Wavy(e, w); if (g < 0.03f) return 1; if (_chainFor != RoadsVersion) Chain(); if (!_chain.TryGetValue(e.Id * 2 + w, out float at)) return 1;
        double u = (at + s + WaveSpeed * time) / WaveLength; int k = (int)Math.Floor(u); float x = (float)(u - k), size = People.Mix(k, 91) % 1000 / 1000f; /* no two alike, and some never come to much */
        float deep = Math.Clamp(g * 1.25f - size * 0.75f, 0, 0.93f), wide = 0.05f + 0.13f * g; if (deep < 0.05f) return 1; float off = MathF.Abs(x - 0.5f); return 1 - deep * (1 - Mathf.SmoothStep(wide * 0.45f, wide, off));
    }
}