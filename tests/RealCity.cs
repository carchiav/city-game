using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// Builds the real San Diego on the real land. Headless. --roads file: the streets, cleaned by _engine/work/san diego/tool (geo.exe folder roads name x0 z0 x1 z1), --file where the city is saved, --whole 1 all the land.
/// The road data is © OpenStreetMap contributors (ODbL).
/// </summary>
public partial class RealCity : Node // the second half is RealFill.cs
{
    sealed class Kn { public Vector2 P; public byte Set; public bool Edge, Lights; public List<St> S = new(); /* the freeway that runs through here: which way, how it bends, and its pieces before and after */ public Vector2? Dir; public float Bend; public St In, Out; public Nd N; /* the end of an avenue that parts into two ramps (RealTwins), and which way a ramp goes on from the end of such a road */ public bool Fork; public Vector2? Go; }
    sealed class St { public Kn A, B; public RoadType T; public int Rank; public string Name; public List<Vector2> P = new(); public List<sbyte> L = new(); public List<Curve2> C; public bool Link => Rank == 8; public bool Main => T.Fast && T.OneWay && !Link; public bool Exit, /* the last piece of a ramp, a street in the game */ Tied, /* a branch of a freeway: laid like a ramp, but it is the freeway itself */ Branch; public float Far; public float Len => C.Sum(c => c.Length); }
    sealed class Nd { public Vector2 P; public float Y, G; public Kn K; public readonly List<(Pc p, bool start)> L = new(); public RoadNode N; }
    sealed class Pc { public St S; public Curve2 C; public float From; public Nd A, B; public float[] Y, G, Lb; public bool[] Air, Br, Fill; public float Ds => C.Length / (Y.Length - 1); public float Pull = 1; public RoadEdge E; public int I(float s) => Math.Clamp((int)MathF.Round(s / C.Length * (Y.Length - 1)), 0, Y.Length - 1); }
    City _c; readonly List<Kn> _k = new(); readonly List<St> _s = new(); readonly List<Pc> _p = new(); readonly List<Nd> _n = new(); readonly System.Diagnostics.Stopwatch _w = System.Diagnostics.Stopwatch.StartNew();
    void Say(string s) => GD.Print($"{_w.Elapsed.TotalSeconds,6:0.0} s  {s}");
    public override void _Ready() { try { if (ShotRig.Arg("check") is { Length: > 3 } done) CheckOnly(done, ShotRig.Arg("uses")); else Go(); } catch (Exception e) { GD.Print("BAD  stopped: " + e); } GetTree().Quit(); }

    /// <summary>Traffic lights of the real map that the game has no signals for, by what stands in the way.</summary>
    void Lamps() { var lost = _n.Where(n => n.K is { Lights: true } k && k.S.Count > 2 && n.N != null && _c.Net.Nodes.ContainsKey(n.N.Id)).Select(n => n.N).ToList(); string Why(RoadNode n) => n.Control == NodeControl.Signals ? "signals" : n.Legs.Length < 3 ? "two roads left" : (n.Shape == JunctionShape.Merge ? "sharp angle" : n.Shape.ToString()) + (n.Legs.Any(l => l.E.T.IsRamp) ? ", with a ramp" : "") + $", {n.Control}"; foreach (var g in lost.GroupBy(Why).OrderByDescending(g => g.Count())) Say($"lights on the map: {g.Key} {g.Count()}" + (g.Key == "signals" ? "" : "; " + string.Join(" | ", g.Take(4).Select(n => $"{n.P.X:0},{n.P.Y:0} " + string.Join(" + ", n.Legs.Select(l => l.E.Name).Distinct()))))); }
    void Keep() { Lamps(); if (ShotRig.Arg("file") is { Length: > 3 } to) { _c.Free = false; _c.Money = 250e6; SaveGame.Save(_c, "San Diego").Wait(); File.Copy(Path.Combine(SaveGame.Dir, "San Diego.city"), to, true); Say($"saved {to}, {new FileInfo(to).Length / 1e6:0.0} MB"); } }
    void Go()
    {
        if (ShotRig.Arg("books") is { Length: > 3 } look) { BuildingFactory.Init(); _c = SaveGame.Load(look); _c.CivicSize = BuildingFactory.CivicSize; _c.Free = true; for (int i = 0; i < 8; i++) _c.StepDay(); Books(); return; } // --books file: what a finished city lacks and costs, nothing is built
        BuildingFactory.Init(); if (ShotRig.Arg("open") is { Length: > 3 } old) { _c = SaveGame.Load(old); _c.CivicSize = BuildingFactory.CivicSize; _c.NameMaker = Names.Make; _c.Prepare(); _c.LineChanged(); if (ShotRig.Arg("sea") == "1") { Sea(); Keep(); return; } if (ShotRig.Arg("touch") == "1") { ReadUses(ShotRig.Arg("uses")); Touch(); StreetSigns(); Keep(); return; } if (ShotRig.Arg("humble") == "1") { HumblerNow(); Keep(); return; } if (ShotRig.Arg("uses") is { Length: > 3 } u1) { ReadUses(u1); _c.RealPlaces.Clear(); _c.RealPlaces.AddRange(_places.Where(p => p.Kind == "hood").Select(p => (p.Name, p.P))); HoodNamesAnew(); Schooled(); Around(); Keep(); return; } TransitReport("opened"); CheckTracks(); return; } _c = ShotRig.Arg("tiles") is { Length: > 3 } some ? Area(some) : Game.Fresh("San Diego", MapKind.SanDiegoReal, 1, Difficulty.Relaxed, true); if (ShotRig.Arg("whole") == "1") _c = RealLand.Whole(_c); _c.CivicSize = BuildingFactory.CivicSize; _c.NameMaker = Names.Make; _c.Prepare(); _c.ChapterNo = City.Chapters.Length; _c.NextEvent = 1e9;
        Levels("new"); Read(ShotRig.Arg("roads")); if (ShotRig.Arg("only") == "coast") { CoastList(); if (ShotRig.Arg("then") == "1") { Coast(); AirportRoad(); FrontStreet(Look.LmDelMar, "Racetrack Drive", "Jimmy Durante Boulevard", 180); CoastList(); } return; } if (ShotRig.Arg("crop") == "1") Crop(); if (ShotRig.Arg("coast") != "0") { Coast(); AirportRoad(); FrontStreet(Look.LmDelMar, "Racetrack Drive", "Jimmy Durante Boulevard", 180); if (ShotRig.Arg("only") == "fit") { FitLots(); return; } ClearLots(); } if (ShotRig.Arg("uses") is { Length: > 3 } u0) { ReadUses(u0); Yards(); } if (ShotRig.Arg("spikes") != "0") Spikes(); if (ShotRig.Arg("beside") != "0" && ShotRig.Arg("transit") is { Length: > 3 } rails0) Beside(rails0); Say($"{_s.Count} streets, {_k.Count} junctions"); _map = _s.Where(s => s.Main).Select(s => new List<Vector2>(s.P)).ToList(); Push(true); _pushed = _s.Where(s => s.Main).Select(s => new List<Vector2>(s.P)).ToList(); if (ShotRig.Arg("twins") != "0") Twins(); Ends(); Gores(); Freeways(); Push(false); Ramps(); _pushed = _s.Where(s => s.Branch).Select(s => new List<Vector2>(s.P)).ToList(); Bends(); Rest(); Sharp(); Circles(); if (ShotRig.Arg("odd") is { Length: > 3 } lines) { Odd(lines); Sketch(lines); return; } if (ShotRig.Arg("only") == "curves") { Curves(); return; } Cut(); Water(); Heights(); Pairs(); Lay(); Lanes(); if (ShotRig.Arg("over") != "old") Bare("with merge lanes"); Draw(); Report(); Levels("built"); if (ShotRig.Arg("transit") is { Length: > 3 } rails) { Transit(rails); CheckTracks(); } if (ShotRig.Arg("uses") is { Length: > 3 } uses) { Fill(uses); Touch(); } StreetSigns();
        Keep();
    }

    /// <summary>--tiles x,z,nx,nz: only this part of the land, in tiles of 4096 m from the corner of the first map.</summary>
    static City Area(string tiles)
    {
        var v = tiles.Split(',').Select(int.Parse).ToArray(); int n = Math.Max(v[2], v[3]); var own = new bool[n * n]; for (int z = 0; z < v[3]; z++) for (int x = 0; x < v[2]; x++) own[z * n + x] = true; W.Set(n, v[0], v[1], own); var c = City.Founded(Difficulty.Relaxed, (int)MapKind.SanDiegoReal); c.Name = "San Diego"; c.Seed = 1; c.MapKindId = (int)MapKind.SanDiegoReal; c.Free = true; c.Planner.NameSeed = 1;
        c.Land = new FarLand(1, MapKind.SanDiegoReal, new float[FarLand.Around]); c.Land.Fill(c.Hf, new bool[n * n], own); for (int t = 0; t < own.Length; t++) if (own[t]) c.Land.Plant(c.Hf, c.Trees, t % n, t / n); return c;
    }
    void Levels(string when) => Say($"{when}: " + string.Join(", ", new[] { ("Coronado", 32.6859, -117.1831), ("Broadway and 5th", 32.7158, -117.1603), ("airport", 32.7336, -117.19), ("Balboa Park", 32.7315, -117.1465), ("bay", 32.70, -117.172) }.Select(q => { var q0 = RealLandTest.Spot(q.Item2, q.Item3); var p = q0 - new Vector2(W.TX, W.TZ) * W.Tile; return $"{q.Item1} ({p.X:0},{p.Y:0}) {_c.Hf.Sample(p.X, p.Y):0.0} m, file {RealLand.SanDiego.At(q0.X, q0.Y):0.0}"; })));
    void Read(string file)
    {
        var shift = new Vector2(-W.TX, -W.TZ) * W.Tile; /* the corner of the land moves when there is more of it */ using var f = new BinaryReader(new BufferedStream(File.OpenRead(file), 1 << 20)); if (f.ReadString() != "STREETS1") throw new InvalidDataException(file); for (int n = f.ReadInt32(); n > 0; n--) { var k = new Kn { P = new Vector2(f.ReadSingle(), f.ReadSingle()) + shift, Set = f.ReadByte() }; int b = f.ReadByte(); k.Edge = (b & 1) > 0; k.Lights = (b & 2) > 0; _k.Add(k); }
        for (int n = f.ReadInt32(); n > 0; n--) { var s = new St { A = _k[f.ReadInt32()], B = _k[f.ReadInt32()], T = RoadType.All[f.ReadByte()], Rank = f.ReadByte(), Name = f.ReadString() };   for (int m = f.ReadInt32(); m > 0; m--) { var p = new Vector2(f.ReadSingle(), f.ReadSingle()) + shift; sbyte l = f.ReadSByte(); if (s.P.Count > 0 && s.P[^1].DistanceTo(p) < 0.3f) { s.L[^1] = l; continue; } s.P.Add(p); s.L.Add(l); } if (s.P.Count < 2) continue; s.P[0] = s.A.P; s.P[^1] = s.B.P; _s.Add(s); s.A.S.Add(s); s.B.S.Add(s); }
    }

    // ------------------------------------------------------------ curves
    static float Along(List<Vector2> p) { float l = 0; for (int i = 1; i < p.Count; i++) l += p[i].DistanceTo(p[i - 1]); return l; }
    static (Vector2 p, Vector2 d) At(List<Vector2> p, float s) { for (int i = 1; i < p.Count; i++) { float l = p[i].DistanceTo(p[i - 1]); if (s <= l || i == p.Count - 1) return (p[i - 1].Lerp(p[i], l < 1e-4f ? 0 : Math.Clamp(s / l, 0, 1)), (p[i] - p[i - 1]).Normalized()); s -= l; } return (p[^1], Vector2.Right); }
    static Vector2 DirAt(List<Vector2> p, float s, float half = 12) { float l = Along(p); var a = At(p, Math.Max(0, s - half)).p; var b = At(p, Math.Min(l, s + half)).p; return (b - a).Normalized(); }
    static List<Vector2> Part(List<Vector2> p, float a, float b) { var o = new List<Vector2> { At(p, a).p }; float s = 0; for (int i = 1; i < p.Count - 1; i++) { s += p[i].DistanceTo(p[i - 1]); if (s > a + 1 && s < b - 1) o.Add(p[i]); } o.Add(At(p, b).p); return o; }
    static float Off(List<Vector2> p, Vector2 a, Vector2 b) { var c = Curve2.Line(a, b); float m = 0; foreach (var q in p) { c.Closest(q, out float d); m = Math.Max(m, d); } return m; }
    static Curve2? Three(Vector2 a, Vector2 m, Vector2 b) { var d = (b - a).Normalized(); float h = (m - a).Dot(Curve2.RightOf(d)), half = a.DistanceTo(b) / 2; if (MathF.Abs(h) < 0.3f || MathF.Abs(h) > half * 1.6f) return null; /* the chord leaves the arc at half its turn */ float th = 2 * MathF.Atan2(MathF.Abs(h), half); float x = -th * MathF.Sign(-h); var dir = d * MathF.Cos(th) + Curve2.RightOf(d) * MathF.Sin(x) * 1f; return PathMaker.Tangent(a, dir, b); }
    /// <summary>A few long arcs and straights along the line of the map.</summary>
    static List<Curve2> Fit(List<Vector2> p, Vector2? da, Vector2? db, float least)
    {
        var c = Fit1(p, da, db, least); float l = Along(p); if (c == null || l < 50) return c; float worst = 0; for (float s = 0; s < l; s += 8) { var q = At(p, s).p; float m = 1e9f; foreach (var x in c) { x.Closest(q, out float d); m = Math.Min(m, d); } worst = Math.Max(worst, m); }
        if (worst < (l > 200 ? 3.6f : 5)) return c; var way = DirAt(p, l / 2, 16); var a = Fit(Part(p, 0, l / 2), da, way, least); var b = Fit(Part(p, l / 2, l), way, db, least); return a == null || b == null ? c : a.Concat(b).ToList();
    }
    static List<Curve2> Fit1(List<Vector2> p, Vector2? da, Vector2? db, float least)
    {
        var a = p[0]; var b = p[^1]; float l = Along(p); if (l < 0.5f) return null; float give = Math.Clamp(l * 0.03f, 1.2f, 3.5f); if (da == null && db == null && Off(p, a, b) < give) return new() { Curve2.Line(a, b) };
        // one bend, or two that run into each other, if that is as good as the map
        bool Close(List<Curve2> t) { if (t == null || t.Exists(q => q.IsArc && (q.R < least || MathF.Abs(q.Sweep) > 3))) return false; for (float s = 0; s <= l; s += 6) { var q = At(p, s).p; float m = 1e9f; foreach (var x in t) { x.Closest(q, out float d); m = Math.Min(m, d); } if (m > give) return false; } return true; }
        if (l > 16) { var one = da is { } u1 ? PathMaker.Tangent(a, u1, b) : db is { } v1 ? PathMaker.Tangent(b, -v1, a)?.Reversed() : Three(a, At(p, l / 2).p, b); if (one is { } o1 && !(da != null && db != null && o1.Dir(o1.Length).Dot(db.Value) < 0.9995f) && Close(new() { o1 })) return new() { o1 }; foreach (float r in new[] { 10f, 25f, 45f }) { var two = PathMaker.Biarc(a, da ?? DirAt(p, 0, Math.Min(r, l / 3)), b, db ?? DirAt(p, l, Math.Min(r, l / 3))); if (two != null && two.TrueForAll(q => q.Length > 12) && Close(two)) return two; } } var c = PathMaker.Fit(new(p), da, db, least);
        if (c == null || c.Count == 0 || c[0].A.DistanceTo(a) > 0.5f || c[^1].B.DistanceTo(b) > 0.5f) c = PathMaker.Smooth(a, da, b, db) ?? new() { Curve2.Line(a, b) };
        // little bits join their neighbor, as long as nobody would see the difference
        for (int turn = 0; turn < 4; turn++) for (int i = c.Count - 1; i > 0; i--)
        {
            var x = c[i - 1]; var y = c[i]; if (Math.Min(x.Length, y.Length) > 32) continue; bool first = i == 1 && da == null, last = i == c.Count - 1 && db == null; Curve2? Best() { foreach (var t in new[] { first && last ? Three(x.A, x.B, y.B) : null, first && last && x.A.DistanceTo(y.B) > 1 ? Curve2.Line(x.A, y.B) : null, PathMaker.Tangent(x.A, x.Dir(0), y.B), PathMaker.Tangent(y.B, -y.Dir(y.Length), x.A)?.Reversed() }) if (t is { } q && (!q.IsArc || q.R >= least && MathF.Abs(q.Sweep) < 2.6f) && (first || q.Dir(0).Dot(x.Dir(0)) > 0.996f) && (last || q.Dir(q.Length).Dot(y.Dir(y.Length)) > 0.996f)) { float m = 0; foreach (var z in new[] { x.At(x.Length / 2), x.B, y.At(y.Length / 2) }) { q.Closest(z, out float d); m = Math.Max(m, d); } if (m < 2.6f) return q; } return null; }
            if (Best() is { } one2) { c[i - 1] = one2; c.RemoveAt(i); }
        }
        return c;
    }

    /// <summary>The game draws roads a little wider than some are. Where two lie side by side the lesser one moves over, evenly along its way; junctions stay, but those of a freeway move along with it.</summary>
    void Push(bool mains)
    {
        const float step = 10; var way = _s.Where(s => s.C == null || s.Main || !mains).Where(s => !mains || s.Main).ToList(); var pts = new Dictionary<St, Vector2[]>(); var lev = new Dictionary<St, sbyte[]>(); var full = new Dictionary<St, float>(); foreach (var s in way) { float l = Along(s.P); int n = Math.Max(2, (int)(l / step) + 1); full[s] = l; pts[s] = Enumerable.Range(0, n + 1).Select(i => At(s.P, l * i / n).p).ToArray(); lev[s] = Enumerable.Range(0, n + 1).Select(i => (sbyte)Level(s, l * i / n)).ToArray(); if (s.C != null) pts[s] = Enumerable.Range(0, n + 1).Select(i => OnCurve(s, i / (float)n)).ToArray(); }
        static Vector2 OnCurve(St s, float f) { float d = f * s.Len; foreach (var c in s.C) { if (d <= c.Length) return c.At(d); d -= c.Length; } return s.C[^1].B; } var moved = new Dictionary<St, float>(); var orig = pts.ToDictionary(p => p.Key, p => (Vector2[])p.Value.Clone());
        for (int round = 0; round < 14; round++)
        {
            var cell = new Dictionary<(int, int), List<(St s, int i)>>(); foreach (var (s, p) in pts) for (int i = 0; i < p.Length; i++) { var k = ((int)MathF.Floor(p[i].X / 45), (int)MathF.Floor(p[i].Y / 45)); if (!cell.TryGetValue(k, out var l)) cell[k] = l = new(); l.Add((s, i)); }
            var push = new System.Collections.Concurrent.ConcurrentDictionary<St, Vector2[]>(); System.Threading.Tasks.Parallel.ForEach(way.Where(s => s.C == null), s =>
            {
                var p = pts[s]; var d = new Vector2[p.Length]; bool any = false; for (int i = 0; i < p.Length; i++)
                {
                    var dir = (p[Math.Min(i + 1, p.Length - 1)] - p[Math.Max(i - 1, 0)]).Normalized(); var right = Curve2.RightOf(dir); var best = new Dictionary<St, (float d, int i)>(); int u = (int)MathF.Floor(p[i].X / 45), v = (int)MathF.Floor(p[i].Y / 45); for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++) if (cell.TryGetValue((u + a, v + b), out var l)) foreach (var (o, j) in l) if (o != s) { float q = pts[o][j].DistanceTo(p[i]); if (!best.TryGetValue(o, out var w) || q < w.d) best[o] = (q, j); }
                    foreach (var (o, (_, j)) in best)
                    {
                        if (lev[o][j] != lev[s][i]) continue; bool joined = false; foreach (var k in new[] { s.A, s.B }) if ((k == o.A || k == o.B) && k.P.DistanceTo(p[i]) < (s.T.Fast && o.T.Fast ? 65 : 60)) joined = true; if (joined) continue; var z = pts[o]; var od = (z[Math.Min(j + 1, z.Length - 1)] - z[Math.Max(j - 1, 0)]).Normalized(); if (MathF.Abs(od.Dot(dir)) < 0.86f) continue; float need = s.T.Half + o.T.Half + 1.2f, side = (p[i] - z[j]).Dot(Curve2.RightOf(od)) * MathF.Sign(od.Dot(dir)), off = MathF.Abs(side); if (off >= need || MathF.Abs((p[i] - z[j]).Dot(od)) > step) continue;
                        float share = o.C != null ? 1 : Order(s) == Order(o) ? 0.5f : Order(s) < Order(o) ? 0.9f : 0.1f; /* opposite sides of one freeway keep to the right */ float sign = off < 1 && od.Dot(dir) < 0 ? 1 : side >= 0 ? 1 : -1; d[i] += right * sign * (need - off) * share; any = true;
                    }
                }
                if (any) push[s] = d;
            });
            if (push.Count == 0) break; foreach (var (s, d) in push)
            {
                var p = pts[s]; int n = p.Length; bool free = s.Main; var e = d; for (int t = 0; t < 4; t++) { var o = (Vector2[])e.Clone(); for (int i = 0; i < n; i++) { var a = o[Math.Max(0, i - 1)]; var b = o[Math.Min(n - 1, i + 1)]; o[i] = e[i] * 0.4f + (e[Math.Max(0, i - 1)] + e[Math.Min(n - 1, i + 1)]) * 0.3f; } e = o; } float m = 0;
                for (int i = 0; i < n; i++) { float f = 1; if (!free || s.A.Edge) f = Math.Min(f, i / 4f); if (!free || s.B.Edge) f = Math.Min(f, (n - 1 - i) / 4f); p[i] += e[i] * Math.Min(1, f) * 1.3f; var off = p[i] - orig[s][i]; if (off.Length() > 14) p[i] = orig[s][i] + off.Normalized() * 14; m = Math.Max(m, p[i].DistanceTo(orig[s][i])); } moved[s] = m;
            }
            if (mains) foreach (var k in _k) { var l = k.S.Where(s => s.Main && !k.Edge).ToList(); if (l.Count < 2) continue; var c = Vector2.Zero; foreach (var s in l) c += s.A == k ? pts[s][0] : pts[s][^1]; c /= l.Count; foreach (var s in l) if (s.A == k) pts[s][0] = c; else pts[s][^1] = c; k.P = c; }
        }
        int n1 = 0; foreach (var (s, m) in moved) { if (m < 0.4f) continue; n1++; s.P = pts[s].ToList(); s.L = lev[s].ToList(); if (!mains) { s.P[0] = s.A.P; s.P[^1] = s.B.P; } } if (mains) foreach (var s in way) { if (moved.GetValueOrDefault(s) < 0.4f) { s.P[0] = s.A.P; s.P[^1] = s.B.P; } } Say($"{n1} {(mains ? "pieces of freeway" : "ramps and streets")} moved over a little"); static int Order(St s) => s.Main ? 100 : s.Link ? 20 : s.T.Rank;
    }

    /// <summary>A freeway is one long curve; the places where ramps meet it lie on it.</summary>
    void Freeways()
    {
        var next = new Dictionary<St, St>(); var prev = new Dictionary<St, St>(); foreach (var k in _k) { var ins = k.S.Where(s => s.Main && s.B == k); var outs = k.S.Where(s => s.Main && s.A == k).ToList(); foreach (var (i, o, _) in ins.SelectMany(i => outs.Select(o => (i, o, d: DirAt(i.P, Along(i.P)).Dot(DirAt(o.P, 0)) + 0.02f * Math.Min(i.T.Fwd, o.T.Fwd)))).Where(x => x.d > 0.75f).OrderByDescending(x => x.d)) if (!next.ContainsKey(i) && !prev.ContainsKey(o)) { next[i] = o; prev[o] = i; } }
        var chains = new List<List<St>>(); var used = new HashSet<St>(); foreach (var s in _s.Where(s => s.Main && !prev.ContainsKey(s)).Concat(_s.Where(s => s.Main))) { if (!used.Add(s)) continue; var l = new List<St> { s }; while (next.TryGetValue(l[^1], out var n) && used.Add(n)) l.Add(n); chains.Add(l); }
        int off = 0; foreach (var l in chains.Where(l => l.Count > 0).OrderByDescending(l => l.Sum(s => Along(s.P))).Take(ShotRig.Arg("draw") == null ? 0 : 40)) GD.Print($"   freeway {l[0].Name} {l.Count} pieces {l.Sum(s => Along(s.P)):0} m from {l[0].A.P.Round()} to {l[^1].B.P.Round()}"); foreach (var l in chains.OrderByDescending(l => l.Sum(s => Along(s.P))))
        {
            // where it runs into another freeway that goes on, its last piece is a link like any other
            while (l.Count > 0 && l[^1].B.Dir != null) { l[^1].Rank = 8; l[^1].Branch = true; l[^1].T = RoadType.Of(RoadKind.HighwayNarrow); l.RemoveAt(l.Count - 1); off++; } while (l.Count > 0 && l[0].A.Dir != null) { l[0].Rank = 8; l[0].Branch = true; l[0].T = RoadType.Of(RoadKind.HighwayNarrow); l.RemoveAt(0); off++; } if (l.Count == 0) continue;
            var ink = new List<Vector2>(l[0].P); foreach (var s in l.Skip(1)) ink.AddRange(s.P.Skip(1)); var road = Fit(ink, null, null, 60); { float worst = 0; Vector2 wp = default; for (float s = 0; s < Along(ink); s += 15) { var q = At(ink, s).p; float m = road.Min(c => { c.Closest(q, out float d); return d; }); if (m > worst) { worst = m; wp = q; } } if (worst > 3) GD.Print($"   {l[0].Name}: up to {worst:0.0} m beside the map at {wp.Round()}"); } var joints = new List<float> { 0 }; foreach (var c in road) joints.Add(joints[^1] + c.Length); float all = joints[^1], at = 0; var stops = new List<float> { 0 };
            for (int i = 0; i + 1 < l.Count; i++) { float best = 1e9f, s0 = at; for (int c = 0; c < road.Count; c++) { if (joints[c + 1] < at) continue; float s = joints[c] + road[c].Closest(l[i].B.P, out float d); if (s < at + 8 || s > all - 8) continue; if (d < best - 0.01f) { best = d; s0 = s; } if (best < 30 && joints[c + 1] > s0 + 900) break; } float j = joints.OrderBy(q => MathF.Abs(q - s0)).First(); if (MathF.Abs(j - s0) < 24 && j > at + 8 && j < all - 8) s0 = j; if (s0 <= at) s0 = Math.Min(all, at + 10); stops.Add(s0); at = s0; } stops.Add(all);
            for (int i = 0; i < l.Count; i++) { var s = l[i]; s.C = new(); for (int c = 0; c < road.Count; c++) { float a = Math.Max(stops[i], joints[c]), b = Math.Min(stops[i + 1], joints[c + 1]); if (b - a > 0.05f) s.C.Add(road[c].Sub(a - joints[c], b - joints[c])); } }
            foreach (var s in l) if (s.C.Count == 0) throw new Exception("empty piece of freeway"); for (int i = 0; i < l.Count; i++) { var s = l[i]; Set(s.A, s.C[0].A, s.C[0], true); if (i > 0) s.A.In = l[i - 1]; s.A.Out = s; if (i == l.Count - 1) { Set(s.B, s.C[^1].B, s.C[^1], false); s.B.In = s; } }
        }
        void Set(Kn k, Vector2 p, Curve2 c, bool start) { k.P = p; k.Dir = c.Dir(start ? 0 : c.Length); k.Bend = c.IsArc ? MathF.Sign(c.Sweep) / c.R : 0; } Say($"{chains.Count} freeways, {off} of them run into others");
    }

    /// <summary>Ramps begin beside the freeway, on its outer lane, and only then follow the line of the map.</summary>
    void Ramps()
    {
        int plain = 0, again = 0, n = 0; var links = _s.Where(s => s.C == null && s.Link).ToList();
        // where ramps part or meet they all run the same way
        var ways = new Dictionary<Kn, Vector2>(); var open = new HashSet<(Kn, St)>(); var turnOut = new Dictionary<(Kn, St), float>(); foreach (var k in links.SelectMany(s => new[] { s.A, s.B }).Distinct()) if (k.Dir == null && k.S.All(s => s.Link || s.Main) && k.S.Count > 1) { var d = Vector2.Zero; var ins = k.S.Where(s => s.B == k).ToList(); var outs = k.S.Where(s => s.A == k).ToList(); foreach (var s in ins) d += DirAt(s.P, Along(s.P), 20) / Math.Max(1, ins.Count); foreach (var s in outs) d += DirAt(s.P, 0, 20) / Math.Max(1, outs.Count); if (d.Length() < 0.3f) continue; d = d.Normalized(); if (ins.Any(s => DirAt(s.P, Along(s.P), 20).Dot(d) < 0.7f) || outs.Any(s => DirAt(s.P, 0, 20).Dot(d) < 0.7f)) continue; /* a real fork, not a place where one turns left and one right */ ways[k] = d; /* the two that part turn away from each other at once, so that they are soon apart */ foreach (var (l, start) in new[] { (outs, true), (ins, false) }) if (l.Count == 2) { float Side(St s) => (At(s.P, start ? Math.Min(60, Along(s.P) / 2) : Math.Max(Along(s.P) - 60, Along(s.P) / 2)).p - k.P).Dot(Curve2.RightOf(d)); bool first = Side(l[0]) > Side(l[1]); foreach (var s in l) { float right = (s == l[0]) == first ? 1 : -1; turnOut[(k, s)] = right * (start ? 1 : -1) * 0.075f; open.Add((k, s)); } } }
        foreach (var s in links)
        {
            n++; s.P[0] = s.A.P; s.P[^1] = s.B.P; float len = Along(s.P); (Vector2? d, PathMaker.Main? m) End(Kn k, bool start)
            {
                if (k.Go is { } on) return (on, null); if (ways.TryGetValue(k, out var w)) return (turnOut.TryGetValue((k, s), out float x) ? (w + Curve2.RightOf(w) * x).Normalized() : w, null); if (k.Dir is not { } d) return (null, null); bool mine = (start ? k.In : k.Out) == s; var main = start ? k.In ?? k.Out : k.Out ?? k.In; if (mine || k.In == null && start || k.Out == null && !start || main == null) return (d, null); /* where the freeway itself begins or ends, its widest and straightest branch goes on as the freeway; only the others stand beside it */ if ((start ? k.Out : k.In) == null && Heir(k, start, d) == s) return (d, null); var q = At(s.P, start ? Math.Min(45, len / 2) : Math.Max(len - 45, len / 2)).p; float side = (q - k.P).Dot(Curve2.RightOf(d)) >= 0 ? 1 : -1; return (d, MergeLane.Tie(k.P, d, k.Bend, main.T, side, side > 0, s.T));
            }
            var (da, ma) = End(s.A, true); var (db, mb) = End(s.B, false); s.Tied = ma != null || mb != null; var way = s.P; var pa = s.A.P; var pb = s.B.P; if (ma is { } m0) way = Beside(s, way, true, m0.Side); if (mb is { } m1) way = Beside(s, way, false, m1.Side); len = Along(way); Curve2? lead = null, tail = null; if (len > 150)
            {
                // one long piece from where two part to where they are apart: a joint in between would cut their junction short
                foreach (float r in new[] { 75f, 65f, 55f }) { if (lead == null && ma == null && da is { } u0 && turnOut.ContainsKey((s.A, s)) && PathMaker.Tangent(pa, u0, At(way, r).p) is { } c && (!c.IsArc || c.R > 45) && Strays(new() { c }, Part(way, 0, r)) < 3.5f) lead = c; if (tail == null && mb == null && db is { } v0 && turnOut.ContainsKey((s.B, s)) && PathMaker.Tangent(pb, -v0, At(way, len - r).p) is { } e && (!e.IsArc || e.R > 45) && Strays(new() { e }, Part(way, len - r, len)) < 3.5f) tail = e.Reversed(); }
                if (lead is { } l0) { way = Part(way, Reach(way, l0.B), Along(way)); pa = way[0] = l0.B; da = l0.Dir(l0.Length); } if (tail is { } l1) { way = Part(way, 0, Reach(way, l1.A)); pb = way[^1] = l1.A; db = l1.Dir(0); } len = Along(way);
            }
            void Done(List<Curve2> c) { Tidy(c); if (lead is { } l0) c.Insert(0, l0); if (tail is { } l1) c.Add(l1); s.C = c; } if (ma == null && mb == null) { Done(Fit(way, da, db, s.Branch ? 60 : 32)); continue; } List<Curve2> all = null; float far = s.Branch ? 220 : 130, first = ma != null ? Math.Min(far, len * 0.4f) : 0, last = mb != null ? Math.Min(far, len * 0.4f) : 0; if (len < 300 || Off(way, pa, pb) < 6) foreach (float share in new[] { 0.55f, 1f }) { all = Slip(pa, da, ma, pb, db, mb, s.Branch, share); if (all != null && Strays(all, way) > (share < 1 ? 4 : len > 90 ? 5 : 9)) all = null; if (all != null) break; } /* where the real ramp runs beside the freeway it swings out half as far: the bend back does the rest */
            foreach (float share in new[] { 0.55f, 1f }) foreach (float k in new[] { 1f, 1.5f, 0.7f, 2f }) { if (all != null) break; float f = Math.Min(first * k, len * 0.48f), g = Math.Min(last * k, len * 0.48f); var u = At(way, f).p; var du = DirAt(way, f); var v = At(way, len - g).p; var dv = DirAt(way, len - g); var one = ma != null ? Slip(pa, da, ma, u, du, null, s.Branch, share) : new(); var two = mb != null ? Slip(v, dv, null, pb, db, mb, s.Branch, share) : new(); if (one == null || two == null) continue; var mid = len - f - g > 3 ? Fit(Part(way, f, len - g), ma != null ? du : da, mb != null ? dv : db, 30) : new(); if (mid == null) continue; all = one.Concat(mid).Concat(two).ToList(); if (all.Any(c => c.IsArc && c.R < 14) || share < 1 && Strays(all, way) > 4) all = null; }
            if (all == null) { plain++; var p = ma?.At ?? pa; var q = mb?.At ?? pb; all = PathMaker.Smooth(p, da, q, db); /* a loop that does not fit on its lane still follows the real line, never the shortest way */ if (all == null || Strays(all, way) > 9) { var on = new List<Vector2>(way) { [0] = p, [^1] = q }; var fit = Fit(on, da, db, 14); if (fit is { Count: > 0 } && !fit.Any(x => x.IsArc && x.R < 11) && (all == null || Strays(fit, way) < Strays(all, way))) { all = fit; again++; } } all ??= new() { Curve2.Line(p, q) }; if (Strays(all, way) is > 12 and var st) GD.Print($"   ramp {st:0} m beside its line at ({s.A.P.X:0}, {s.A.P.Y:0}): {s.Name}, {len:0} m"); } Done(all);
        }
        Say($"{n} ramps, {plain} of them drawn as well as it goes, {again} along the real line");
        static St Heir(Kn k, bool start, Vector2 d) => k.S.Where(x => x.Link && (start ? x.A : x.B) == k).OrderByDescending(x => x.Branch).ThenByDescending(x => x.T.Asphalt).ThenByDescending(x => (start ? DirAt(x.P, 0, 40) : DirAt(x.P, Along(x.P), 40)).Dot(d)).FirstOrDefault();
        static float Reach(List<Vector2> p, Vector2 q) { float b = 1e9f, at = 0, l = Along(p); for (float s = 0; s <= l; s += 1) { float d = At(p, s).p.DistanceTo(q); if (d < b) { b = d; at = s; } } return at; }
        static float Strays(List<Curve2> l, List<Vector2> p) { float m = 0; foreach (var q in p) { float b = 1e9f; foreach (var c in l) { c.Closest(q, out float d); b = Math.Min(b, d); } m = Math.Max(m, b); } return m; }
    }

    void Rest()
    {
        int bad = 0; System.Threading.Tasks.Parallel.ForEach(_s.Where(s => s.C == null).ToList(), s => { s.P[0] = s.A.P; s.P[^1] = s.B.P; s.C = Pieces(s.P, s.T) ?? new() { Curve2.Line(s.A.P, s.B.P) }; }); foreach (var s in _s) if (s.C == null) { GD.Print($"   no curve for {s.Name} at {s.A.P.Round()} to {s.B.P.Round()}, {s.P.Count} points"); s.C = new() { Curve2.Line(s.A.P, s.B.P) }; } foreach (var s in _s) { if (s.Link || s.Main) continue; if (s.C.Any(c => c.IsArc && c.R < s.T.Half + 3.9f)) { bad++; } } foreach (var s in _s) { s.C.RemoveAll(c => c.Length < 0.05f); if (s.C.Count == 0) s.C.Add(Curve2.Line(s.A.P, s.B.P)); } Say($"{_s.Sum(s => s.C.Count)} curves, {bad} streets with a bend that is too tight");
    }

    // ------------------------------------------------------------ pieces, crossings, heights
    static float Ground(HeightField h, Vector2 p, Vector2 right, float half) => (h.Sample(p.X, p.Y) * 2 + h.Sample(p.X + right.X * half, p.Y + right.Y * half) + h.Sample(p.X - right.X * half, p.Y - right.Y * half)) * 0.25f;
    void Cut()
    {
        Nd Node(Vector2 p, Kn k) { var n = new Nd { P = p, K = k }; _n.Add(n); return n; } foreach (var k in _k) k.N = Node(k.P, k); foreach (var s in _s)
        {
            float from = 0, poly = Along(s.P), len = s.Len; var at = s.A.N; for (int i = 0; i < s.C.Count; i++)
            {
                var c = s.C[i]; var end = i == s.C.Count - 1 ? s.B.N : Node(c.B, null); int n = RoadNetwork.ProfileCount(c.Length); var p = new Pc { S = s, C = c, From = from, A = at, B = end, Y = new float[n], G = new float[n], Lb = new float[n], Air = new bool[n], Br = new bool[n], Fill = new bool[n] }; _p.Add(p); at.L.Add((p, true)); end.L.Add((p, false));
                for (int j = 0; j < n; j++) { float d = c.Length * j / (n - 1); p.G[j] = Ground(_c.Hf, c.At(d), c.Right(d), s.T.Half * 0.7f); p.Air[j] = Level(s, (from + d) / len * poly) > 0; p.Lb[j] = p.G[j] < W.Water - 0.4f ? W.Water + 5.2f : W.Water + 1.1f; p.Y[j] = Math.Max(p.G[j], p.Lb[j]); } from += c.Length; at = end;
            }
        }
        foreach (var n in _n) if (n.L.Count > 0) { n.G = n.L.Average(l => l.start ? l.p.G[0] : l.p.G[^1]); n.Y = Math.Max(n.G, n.L.Max(l => l.start ? l.p.Lb[0] : l.p.Lb[^1])); } _n.RemoveAll(n => n.L.Count == 0);
    }
    static int Level(St s, float at) { for (int i = 1; i < s.P.Count; i++) { float l = s.P[i].DistanceTo(s.P[i - 1]); if (at <= l || i == s.P.Count - 1) return s.L[i - 1]; at -= l; } return 0; }
    /// <summary>The highest (or lowest) level the map gives this street near here.</summary>
    static int Near(Pc p, float s) { float k = Along(p.S.P) / p.S.Len; int v = 0; for (float d = -14; d <= 14; d += 7) { int l = Level(p.S, (p.From + s + d) * k); if (Math.Abs(l) > Math.Abs(v)) v = l; } return v; }
    List<(Pc up, float su, Pc low, float sl)> _over = new();
    void Heights()
    {
        var cells = new Dictionary<(int, int), List<Pc>>(); foreach (var p in _p) { var b = p.C.Bounds(1); for (int x = (int)(b.Position.X / 64); x <= (int)(b.End.X / 64); x++) for (int z = (int)(b.Position.Y / 64); z <= (int)(b.End.Y / 64); z++) { if (!cells.TryGetValue((x, z), out var l)) cells[(x, z)] = l = new(); l.Add(p); } }
        var seen = new HashSet<(Pc, Pc)>(); var hits = new List<(float, float)>(); int level = 0; var said = new List<string>(); var unsure = new List<(Pc a, float sa, Pc b, float sb, Vector2 q)>(); var known = new List<(St up, St low, Vector2 q)>(); void Above(Pc up, float su, Pc low, float sl, Vector2 q) { _over.Add((up, su, low, sl)); known.Add((up.S, low.S, q)); } foreach (var l in cells.Values) for (int i = 0; i < l.Count; i++) for (int j = i + 1; j < l.Count; j++)
        {
            var a = l[i]; var b = l[j]; if (a.S == b.S || !seen.Add((a, b)) || !seen.Add((b, a))) continue; hits.Clear(); Curve2.Intersect(a.C, b.C, hits, 0.02f); foreach (var (sa, sb) in hits)
            {
                var q = a.C.At(sa); if (a.S.Main && b.S.Main && a.S.Name == b.S.Name && MathF.Abs(a.C.Dir(sa).Dot(b.C.Dir(sb))) > 0.9f) { if (a.C.Dir(sa).Dot(b.C.Dir(sb)) < 0) GD.Print($"BAD  two sides of {a.S.Name} cross at {q.Round()}"); continue; } bool ends = false; foreach (var k in new[] { a.S.A, a.S.B }) if ((k == b.S.A || k == b.S.B) && k.P.DistanceTo(q) < (a.S.Tied || b.S.Tied ? 60 : 26)) ends = true; if (ends) continue; int la = Near(a, sa), lb = Near(b, sb); if (la == lb) { if (a.S.T.Kind == RoadKind.Ramp && b.S.T.Kind == RoadKind.Ramp) continue; level++; if (said.Count < 25) said.Add($"   ({q.X:0},{q.Y:0}) {a.S.T.Kind} {a.S.Name} and {b.S.T.Kind} {b.S.Name}, both {la}"); unsure.Add((a, sa, b, sb, q)); continue; } Above(la > lb ? a : b, la > lb ? sa : sb, la > lb ? b : a, la > lb ? sb : sa, q);
            }
        }
        // Where the map says nothing about which is above: what it says a little further along the two, else how the same two roads cross close by. A guess that goes against the crossing next to it would lift both higher and higher.
        int along = 0, close = 0; foreach (var (a, sa, b, sb, q) in unsure)
        {
            int say = 0; foreach (float d in new[] { 25f, 40, 60, 80 }) { int va = 0, vb = 0; foreach (float e in new[] { -d, d }) { int u = Level(a.S, (a.From + sa + e) * Along(a.S.P) / a.S.Len), v = Level(b.S, (b.From + sb + e) * Along(b.S.P) / b.S.Len); if (Math.Abs(u) > Math.Abs(va)) va = u; if (Math.Abs(v) > Math.Abs(vb)) vb = v; } if (va != vb) { say = va > vb ? 1 : -1; along++; break; } }
            if (say == 0) { float best = 700; foreach (var (up, low, at) in known) { if (up.Name == low.Name) continue; bool one = up.Name == a.S.Name && low.Name == b.S.Name, two = up.Name == b.S.Name && low.Name == a.S.Name; float m = at.DistanceTo(q); if ((one || two) && m < best) { best = m; say = one ? 1 : -1; } }
                if (say == 0 && a.S.T.Fast != b.S.T.Fast) { var (fast, slow) = a.S.T.Fast ? (a.S, b.S) : (b.S, a.S); int top = a.S.T.Fast ? 1 : -1; best = 350; /* a ramp goes with the freeway it belongs to, which crosses the same street */ foreach (var (up, low, at) in known) { float m = at.DistanceTo(q); if (m >= best || up.T.Fast == low.T.Fast) continue; var (kf, ks) = up.T.Fast ? (up, low) : (low, up); if (ks.Name != slow.Name) continue; best = m; say = up.T.Fast ? top : -top; }
                    if (say == 0) { best = 450; foreach (var (up, low, at) in known) { float m = at.DistanceTo(q); if (m >= best || up.T.Fast == low.T.Fast || (up.T.Fast ? up : low).Name != fast.Name) continue; best = m; say = up.T.Fast ? top : -top; } } }
                if (say != 0) close++; }
            if (say == 0) say = a.S.T.Fast && !b.S.T.Fast ? -1 : b.S.T.Fast && !a.S.T.Fast ? 1 : a.S.T.Rank <= b.S.T.Rank ? 1 : -1; if (say > 0) Above(a, sa, b, sb, q); else Above(b, sb, a, sa, q);
        }
        Say($"which road is above: {along} from what the map says further along, {close} from the same two roads close by, {unsure.Count - along - close} guessed");
        Say($"{_over.Count} places where one road crosses above another, {level} without a word about which"); foreach (var t in said) GD.Print(t);
        // Every road follows its ground, evenly; where two cross the upper one goes up and the lower one down until there is room, and no road gets too steep.
        foreach (var (up, su, low, sl) in _over) { float w = low.S.T.Half + 9; for (int i = 0; i < up.Y.Length; i++) if (MathF.Abs(i * up.Ds - su) < w) up.Air[i] = up.Br[i] = true; }
        const float need = 6.1f; for (int round = 0; round < 900; round++)
        {
            if (round is 450 or 550 or 650) Ease();
            System.Threading.Tasks.Parallel.ForEach(_p, p => { float w = (p.S.T.Fast ? 0.02f : 0.06f) * p.Pull, top = p.S.T.MaxGrade * 0.8f * p.Ds; var y = p.Y; y[0] = p.A.Y; y[^1] = p.B.Y; for (int turn = 0; turn < 2; turn++) for (int c = 1; c < y.Length - 1; c++) { int i = turn == 0 ? c : y.Length - 1 - c; float k = p.Air[i] ? 0 : w, v = (k * p.G[i] + (y[i - 1] + y[i + 1]) * 0.5f) / (k + 1); float lo = Math.Max(y[i - 1], y[i + 1]) - top, hi = Math.Min(y[i - 1], y[i + 1]) + top; y[i] = Math.Max(p.Lb[i], lo > hi ? (lo + hi) / 2 : Math.Clamp(v, lo, hi)); } });
            foreach (var (up, su, low, sl) in _over) { int i = up.I(su), j = low.I(sl); float gap = need - (up.Y[i] - low.Y[j]); if (gap <= 0) continue; bool dig = low.G[j] > W.Water + 2.5f && !low.Air[j] && low.Y[j] > low.G[j] - 5; float d = dig ? gap * 0.35f : 0; Shift(up, i, gap - d, low.S.T.Half + 5); if (d > 0) Shift(low, j, -d, up.S.T.Half + 5); }
            foreach (var n in _n) { float sum = 0, k = 0, lo = -1e9f, hi = 1e9f, least = W.Water + 1.1f; foreach (var (p, start) in n.L) { float v = start ? p.Y[1] : p.Y[^2]; sum += v; k++; float top = p.S.T.MaxGrade * 0.8f * p.Ds; lo = Math.Max(lo, v - top); hi = Math.Min(hi, v + top); least = Math.Max(least, start ? p.Lb[0] : p.Lb[^1]); bool air = start ? p.Air[0] : p.Air[^1]; if (!air) { float hold = (p.S.T.Fast ? 0.02f : 0.06f) * p.Pull; sum += hold * n.G; k += hold; } } n.Y = Math.Max(least, lo > hi ? (lo + hi) / 2 : Math.Clamp(sum / k, lo, hi)); }
        }
        static void Shift(Pc p, int at, float d, float wide) { int r = Math.Max(1, (int)(wide / p.Ds)); for (int i = Math.Max(0, at - r); i <= Math.Min(p.Y.Length - 1, at + r); i++) p.Y[i] += d; if (at - r <= 0) p.A.Y += d * 0.5f; if (at + r >= p.Y.Length - 1) p.B.Y += d * 0.5f; }
        foreach (var (up, su, low, sl) in _over) { float h = up.Y[up.I(su)]; if (h > up.G[up.I(su)] + 16) GD.Print($"   high: {up.S.T.Kind} {up.S.Name} at {up.C.At(su).Round()} {h:0} m over {low.S.T.Kind} {low.S.Name} {low.Y[low.I(sl)]:0} m, ground {up.G[up.I(su)]:0}, map levels {Near(up, su)} and {Near(low, sl)}"); }
        int tight = 0, steep = 0; foreach (var (up, su, low, sl) in _over) if (up.Y[up.I(su)] - low.Y[low.I(sl)] < 5) tight++; foreach (var p in _p) { p.Y[0] = p.A.Y; p.Y[^1] = p.B.Y; float m = 0; for (int i = 1; i < p.Y.Length; i++) m = Math.Max(m, MathF.Abs(p.Y[i] - p.Y[i - 1]) / p.Ds); if (m > p.S.T.MaxGrade * 1.1f) { steep++; if (steep < 12) GD.Print($"   steep {m:0.00} {p.S.T.Kind} {p.S.Name} at {p.C.At(p.C.Length / 2).Round()}, {p.C.Length:0} m, ground {string.Join(" ", p.G.Select(g => $"{g:0}"))}, road {string.Join(" ", p.Y.Select(g => $"{g:0}"))}"); } for (int i = 0; i < p.Y.Length; i++) { float up = p.Y[i] - p.G[i]; if (p.Fill[i]) continue; if (p.G[i] < W.Water - 0.4f || up > (p.S.T.Zonable && !p.Air[i] ? 9 : 3.4f)) p.Br[i] = true; } for (int i = 1; i < p.Y.Length - 1; i++) if (p.Br[i - 1] && p.Br[i + 1]) p.Br[i] = true; } Over();
        Say($"heights: {tight} crossings with less than 5 m of room, {steep} of {_p.Count} pieces steeper than such a road should be");
    }

    // ------------------------------------------------------------ into the city
    void Lay()
    {
        foreach (var n in _n) { n.N = _c.Net.AddNode(n.P, n.Y); if (n.K is { } k && k.S.Count > 2 && !k.S.Any(s => s.T.Fast && s.T.OneWay)) n.N.Set = (byte)(k.Lights ? 1 + (int)NodeControl.Signals : k.Set == 4 ? 1 + (int)NodeControl.RightOnly : 0); }
        foreach (var p in _p) p.E = _c.Net.AddEdge(p.A.N, p.B.N, p.S.T, p.C, p.Y, p.Br, p.S.Name); foreach (var p in _p) if (p.S.Exit) p.E.Opt |= RoadOpt.NoParking; _c.Net.Commit(); Say($"{_c.Net.Edges.Count} pieces of road in the city"); _c.LaidAtOnce(_p.Select(p => p.E)); Say("ground shaped"); var tiny = _p.Where(p => p.C.Length < 25).ToList(); if (ShotRig.Arg("tiny") == "1") { foreach (var p in tiny) GD.Print($"TINY {p.C.At(0).X:0} {p.C.At(0).Y:0} {p.C.Length:0} of {p.S.Len:0} m {p.S.T.Kind} {p.S.Name}"); return; } Say($"{tiny.Count} pieces under 25 m, {tiny.Count(p => p.S.Len < 25)} of them whole streets; " + string.Join(", ", tiny.GroupBy(p => p.S.T.Kind).Select(g => $"{g.Key} {g.Count()}")) + "; for example " + string.Join(" ", tiny.Where(p => p.S.Len > 60 && !p.S.Link).OrderBy(p => p.C.Length).Where((_, i) => i % 97 == 0).Take(12).Select(p => $"{p.S.Name} {p.C.At(0).Round()} {p.C.Length:0} of {p.S.Len:0} m")));
    }
    void Lanes()
    {
        int yes = 0; var no = new Dictionary<string, int>(); foreach (var n in _c.Net.Nodes.Values.ToArray()) { if (!_c.Net.Nodes.ContainsKey(n.Id)) continue; foreach (var e in City.RampsAt(n).ToArray()) { if (MergeLane.Length(n, e) > 1 || MergeLane.Own(n, e)) continue; if (_c.SetMergeLane(n, e, MergeLane.Auto) is { } why) no[why] = no.GetValueOrDefault(why) + 1; else yes++; } } int even = 0, own = 0; foreach (var n in _c.Net.Nodes.Values.ToArray()) if (_c.Net.Nodes.ContainsKey(n.Id) && Parting.At(n) is { Even: true }) { even++; if (_c.SpreadAt(n)) own++; } Say($"{even} places where a freeway parts or joins with as many lanes as before, {own} of them bent onto their own lanes"); Say($"{yes} merge lanes; not: " + string.Join("; ", no.Select(x => $"{x.Value} {x.Key}")));
    }
    /// <summary>--draw "x,z,size;..." with --out folder: the pieces as they lie, wide as they are; short ones red, junctions yellow, joints white.</summary>
    void Draw()
    {
        if (ShotRig.Arg("draw") is not { Length: > 3 } list) return; int no = 0; foreach (string q in list.Split(';')) { var v = q.Split(',').Select(t => float.Parse(t, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); const int px = 1500; float k = px / v[2]; var im = Image.CreateEmpty(px, px, false, Image.Format.Rgb8); im.Fill(new Color(0.93f, 0.93f, 0.9f)); void Dot(Vector2 p, float r, Color c) { p = (p - new Vector2(v[0], v[1])) * k; int R = Math.Max(1, (int)(r * k)); for (int y = -R; y <= R; y++) for (int x = -R; x <= R; x++) if (x * x + y * y <= R * R) { int a = (int)p.X + x, b = (int)p.Y + y; if (a >= 0 && b >= 0 && a < px && b < px) im.SetPixel(a, b, c); } }
            var box = new Rect2(v[0], v[1], v[2], v[2]); var es = _c.Net.EdgesIn(box).OrderBy(e => e.Pos(e.Length / 2).Y).ToList(); foreach (var e in es) { var col = e.T.IsRamp ? new Color(1, 0.6f, 0.2f) : e.T.Fast ? new Color(0.35f, 0.45f, 0.75f) : e.T.Fwd + e.T.Back > 2 ? new Color(0.45f, 0.45f, 0.5f) : new Color(0.65f, 0.65f, 0.65f); if (e.Length < 25) col = new Color(0.9f, 0.2f, 0.2f); for (float s = 0; s <= e.Length; s += 1 / k) { bool br = e.BridgeAt(s); for (float t = -e.T.Asphalt; t <= e.T.Asphalt; t += 0.8f / k) Dot(e.C.Offset(s, t), 0, br ? col.Darkened(0.35f) : col); } } foreach (var n in es.SelectMany(e => new[] { e.A, e.B }).Distinct()) Dot(n.P, 2, n.Edges.Count == 2 ? Colors.White : Colors.Yellow); im.SavePng(Path.Combine(ShotRig.Arg("out"), $"map{++no}.png")); }
    }
    void Report() { var es = _c.Net.Edges.Values; Say($"{es.Count} pieces, {es.Sum(e => e.Length) / 1000:0} km, {es.GroupBy(e => e.Comp).Count()} separate nets, ways out {_c.Connections}; memory {GC.GetTotalMemory(true) / 1e9:0.0} GB"); }
}
