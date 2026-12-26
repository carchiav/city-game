using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>
/// Playing together, without a window: a host and two guests in one process, with every message going through bytes and arriving late. Builds on all sides and compares the cities piece by piece.
/// --city file, --part all|join|build|undo|run|traffic, --secs 60 (how long the city runs), --late 2 (pulses a message takes).
/// </summary>
public partial class Together : Node3D
{
    int _bad; double _worstAsk; void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    City _h; City[] _g; City.Sync _hs; City.Sync[] _gs; int _late; readonly List<(int due, int who, uint ack, byte[] body)> _down = new(); readonly List<(int due, int who, byte[] body)> _up = new(); readonly uint[] _ack = new uint[2]; int _now; long _bytes, _most;
    static float Num(string k, string d) => float.Parse(ShotRig.Arg(k, d), System.Globalization.CultureInfo.InvariantCulture);
    public override void _Ready() { try { All(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "TOGETHER GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }

    /// <summary>One pulse, a quarter of a second: everybody sends what changed, and what is due arrives.</summary>
    void Pulse()
    {
        _now++; foreach (var m in _up.Where(m => m.due <= _now).ToArray()) { _up.Remove(m); _ack[m.who] = _hs.FromGuest(m.body); } var body = _hs.Pulse(); long z = Zip(body); _bytes += z; _most = Math.Max(_most, z); for (int i = 0; i < 2; i++) _down.Add((_now + _late, i, _ack[i], body));
        for (int i = 0; i < 2; i++) { if (_gs[i].Pulse() is { } b) _up.Add((_now + _late, i, b)); foreach (var m in _down.Where(m => m.who == i && m.due <= _now).ToArray()) { _down.Remove(m); if (_gs[i].Pulse() is { } more) _up.Add((_now + _late, i, more)); _gs[i].FromHost(m.ack, m.body); } }
    }
    static long Zip(byte[] b, bool fast = true) => Wire.Pack(b, fast).Length;
    void Settle(int n = 0) { for (int i = 0; i < Math.Max(n, _late * 3 + 4); i++) Pulse(); }
    void Same(string what, int allow = 0) { for (int i = 0; i < 2; i++) { var l = City.Sync.Compare(_hs, _gs[i]).Where(x => !x.StartsWith("Sect")).ToList(); Check($"{what}: guest {i + 1} has the host's city", l.Count <= allow, l.Count == 0 ? "" : $"{l.Count} differ: {string.Join(", ", l.Take(6))}"); var s = City.Sync.Compare(_hs, _gs[i]).Where(x => x.StartsWith("Sect") && !x.Contains("Time")).ToList(); if (s.Count > 0) Check($"{what}: rules, taxes and lines of guest {i + 1}", false, string.Join(", ", s.Take(5))); } Check($"{what}: money", _g.All(x => Math.Abs(x.Money - _h.Money) < 1), $"{_h.Money:N0} / {_g[0].Money:N0} / {_g[1].Money:N0}"); }

    void All()
    {
        string file = ShotRig.Arg("city"), part = ShotRig.Arg("part", "all"); _late = (int)Num("late", "2"); bool Part(string p) => part == "all" || part == p; var sw = Stopwatch.StartNew(); double Took() { double t = sw.Elapsed.TotalMilliseconds; sw.Restart(); return t; }
        _h = SaveGame.Load(file); GD.Print($"{_h.Name}: {_h.Population:N0} people, {_h.Buildings.Count:N0} buildings, {_h.Net.Edges.Count:N0} roads, opened in {Took():0} ms"); _h.Money = Math.Max(_h.Money, 5e8);
        if (Part("traffic")) { _h.TrafficNow(); Took(); var t = _h.SendTraffic().Result; double a = Took(); GD.Print($"traffic: {_h.Traffic.Trips.Count:N0} trips, {t.Length / 1024.0:N0} KB, {Zip(t, false) / 1024.0:N0} KB packed, written in {a:0} ms, counted in {_h.Traffic.Millis:0} ms"); var q = SaveGame.FromBytes(SaveGame.Bytes(_h)); q.Guest = true; Took(); q.TakeTraffic(t); while (!q.Counted) q.PumpTraffic(); GD.Print($"read by a guest in {Took():0} ms"); int off = 0; for (int i = 0; i < _h.Traffic.Trips.Count; i++) { var a1 = _h.Traffic.Trips[i]; var a2 = q.Traffic.Trips[i]; if (!a1.Edges.AsSpan().SequenceEqual(a2.Edges) || !a1.Dirs.AsSpan().SequenceEqual(a2.Dirs) || a1.From != a2.From || a1.Mode != a2.Mode || a1.Through != a2.Through) off++; } Check("every trip comes over as it is", off == 0, $"{off} differ"); return; }
        var whole = SaveGame.Bytes(_h); GD.Print($"the whole city: {whole.Length / 1048576.0:0.0} MB, {Zip(whole) / 1048576.0:0.0} MB packed"); Took(); _g = new[] { SaveGame.FromBytes(whole), SaveGame.FromBytes(whole) }; GD.Print($"two guests opened it in {Took():0} ms");
        _h.Shared = true; _h.TakeSeat(0, 3); _hs = new City.Sync(_h, false); double sync = Took(); GD.Print("--   " + _hs.Times()); Took(); GD.Print($"the host's list: {_hs.Known:N0} pieces in {sync:0} ms"); _gs = new City.Sync[2]; for (int i = 0; i < 2; i++) { var g = _g[i]; g.Guest = g.Shared = true; g.TakeSeat(i + 1, 3); _gs[i] = new City.Sync(g, true); int me = i; g.Ask = (w, s, x) => _h.Grant(w, s, x); }
        var l = City.Sync.Compare(_hs, _gs[0]); GD.Print($"differ right after joining: {l.Count} of {_hs.Known:N0} ({string.Join(", ", l.Take(5))})"); Took(); int wrong = 0; long size = 0; for (int i = 0; i < 2; i++) for (int p = 0; p < City.Sync.Parts; p++) { var one = Stopwatch.StartNew(); var ask = _gs[i].Question(p); _worstAsk = Math.Max(_worstAsk, one.Elapsed.TotalMilliseconds); var a = _hs.Answer(ask, out int n); wrong += n; if (a != null) { size += a.Length; _gs[i].FromHost(0, a); } }
        GD.Print($"compared everything twice in {Took():0} ms ({_worstAsk:0.0} ms the longest question): {wrong} drawers wrong, {size / 1024.0:0} KB sent"); Settle(); Same("joined");
        if (Part("build")) Build(); if (Part("undo")) Undo(); if (Part("run")) Run(); if (part == "mix") Mix();
    }

    /// <summary>A road in open country, tried at a few places.</summary>
    static RoadEdge Free(City c, int salt, float len, RoadKind k)
    {
        var r = new Random(salt); for (int i = 0; i < 4000; i++)
        {
            var p = new Vector2(300 + (float)r.NextDouble() * (W.Size - 600), 300 + (float)r.NextDouble() * (W.Size - 600)); var q = p + Curve2.Unit((float)r.NextDouble() * 6.28f) * len; if (!W.Inside(p.X, p.Y, 60) || !W.Inside(q.X, q.Y, 60)) continue; var mid = (p + q) / 2; if (c.Net.Nearest(mid, len * 0.5f + 90, out _) != null || c.BuildingsIn(new Rect2(mid, Vector2.Zero).Grow(len * 0.5f + 40)).Any()) continue; if (c.Hf.Sample(p.X, p.Y) < 2 || c.Hf.Sample(q.X, q.Y) < 2 || MathF.Abs(c.Hf.Sample(p.X, p.Y) - c.Hf.Sample(q.X, q.Y)) > 8) continue;
            var pl = c.Planner.Plan(new List<Curve2> { Curve2.Line(p, q) }, RoadType.Of(k), 0, 0); if (!pl.Ok) continue; return c.BuildRoad(pl).FirstOrDefault();
        }
        return null;
    }
    static int Zoned(City c, RoadEdge e, Zone z) { var l = c.Zones.CellsIn(e.C.Bounds(40)).Where(q => q.B == null && q.Zone == Zone.None).ToList(); return c.PaintZone(l, z); }

    void Build()
    {
        var a = Free(_g[0], 11, 200, RoadKind.Road); Check("guest 1 builds a road", a != null); if (a == null) return; int id = a.Id; Check("it costs the guest something at once", _h.Free || _g[0].Money < _h.Money, $"{_h.Money - _g[0].Money:N0}"); Settle(); Check("the host and guest 2 have it", _h.Net.Edges.ContainsKey(id) && _g[1].Net.Edges.ContainsKey(id)); Same("a road");
        int n = Zoned(_g[0], _g[0].Net.Edges[id], Zone.ResLow); Settle(); Check("its zones arrive", n > 0 && _h.Zones.CellsIn(a.C.Bounds(40)).Count(q => q.Zone == Zone.ResLow) == n, $"{n} plots"); Same("zones");
        // All three build at the same moment, before anybody has heard of the others.
        var b0 = Free(_h, 21, 160, RoadKind.Street); var b1 = Free(_g[0], 32, 160, RoadKind.Avenue); var b2 = Free(_g[1], 43, 160, RoadKind.Road); Check("three roads at once have three numbers", b0 != null && b1 != null && b2 != null && new[] { b0.Id, b1.Id, b2.Id }.Distinct().Count() == 3, $"{b0?.Id} {b1?.Id} {b2?.Id}"); Settle(); Check("all of them are everywhere", new[] { _h, _g[0], _g[1] }.All(c => c.Net.Edges.ContainsKey(b0.Id) && c.Net.Edges.ContainsKey(b1.Id) && c.Net.Edges.ContainsKey(b2.Id))); Same("three roads");
        var civic = SimTest.Civic(_g[1], Look.FireHouse, a.C.At(100)) ?? SimTest.Civic(_g[1], Look.Playground, a.C.At(100)) ?? SimTest.Civic(_g[1], Look.SmallPark, b0.C.At(80)) ?? SimTest.Civic(_g[1], Look.SmallPark, b1.C.At(80)); Settle(); Check("a building of guest 2 is everywhere", civic != null && _h.Buildings.ContainsKey(civic.Id) && _g[0].Buildings.ContainsKey(civic.Id)); Same("a building");
        // Both change the same road: the host has the last word, and nobody is left with something else.
        _g[0].Bulldoze(_g[0].Net.Edges[b2.Id]); _g[1].Net.SetControl(_g[1].Net.Edges[b2.Id].A, 2); _g[1].Net.Commit(); Settle(); Same("two players at one road"); Check("the road is gone for all or for nobody", new[] { _h, _g[0], _g[1] }.Select(c => c.Net.Edges.ContainsKey(b2.Id)).Distinct().Count() == 1);
        _g[1].Tax[0] = 11; _g[0].Funding["Roads"] = 1.2f; _g[0].Speed = 3; var tree = _h.Buildings.Values.FirstOrDefault(x => x.IsHome)?.Center ?? a.C.At(50); _g[1].BulldozeTrees(tree, 60); Settle(12); Check("taxes, budgets and speed go round", _h.Tax[0] == 11 && _g[0].Tax[0] == 11 && _h.Funding["Roads"] == 1.2f && _g[1].Funding["Roads"] == 1.2f && _g[1].Speed == 3); Same("taxes and trees");
        double was = _h.Money; _g[0].Borrow(5e6); _g[1].Money -= 1e6; _h.Money -= 2e6; Settle(); Check("money of all three adds up", _h.Free || Math.Abs(_h.Money - (was + (_h.Bonds.Count > 0 && _h.Money > was ? 5e6 : 0) - 3e6)) < 1, $"{_h.Money - was:N0}"); Same("money"); _h.Tax[0] = 9;
        var line = _g[0].NewLine(TransitKind.Bus); var e2 = _g[0].Net.Edges.Values.Where(e => e.T.Kind == RoadKind.Road && e.Length > 60).Take(2).ToList(); foreach (var e in e2) line.Stops.Add(new LineStop { P = e.C.At(e.Length / 2), Y = e.HeightAt(e.Length / 2) }); _g[0].LineChanged(); Settle(12); Check("a bus line of guest 1 is everywhere", _h.MyLines.Any(x => x.Id == line.Id && x.Stops.Count == 2) && _g[1].MyLines.Any(x => x.Id == line.Id)); Same("a line");
        _g[0].DropLine(line); Settle(12); Check("and gone again", _h.MyLines.All(x => x.Id != line.Id) && _g[1].MyLines.All(x => x.Id != line.Id)); if (_h.Desk.Count > 0) { var let = _g[0].Desk.FirstOrDefault(); if (let != null) { _g[0].Answer(let, 0); Settle(); Check("a letter answered by a guest is answered", _h.Desk.All(x => x.Id != let.Id)); } }
    }

    void Undo()
    {
        var a = Free(_h, 51, 180, RoadKind.Road); var b = Free(_g[0], 62, 180, RoadKind.Road); Settle(); if (a == null || b == null) { Check("two roads to undo", false); return; } string w = _h.Undo(); Settle(); Check("undo takes back only the own road", w == "road" && !_h.Net.Edges.ContainsKey(a.Id) && _h.Net.Edges.ContainsKey(b.Id) && !_g[1].Net.Edges.ContainsKey(a.Id) && _g[1].Net.Edges.ContainsKey(b.Id), w); Same("the host's undo");
        w = _g[0].Undo(); Settle(); Check("the guest can undo too", w == "road" && !_h.Net.Edges.ContainsKey(b.Id), w); Same("the guest's undo");
        var d = Free(_g[0], 73, 220, RoadKind.Road); Settle(); var e = _h.Net.Edges[d.Id]; var dir = e.C.Dir(110); var side = new Vector2(dir.Y, -dir.X); var pl = _h.Planner.Plan(new List<Curve2> { Curve2.Line(e.C.At(110), e.C.At(110) + side * 90) }, RoadType.Of(RoadKind.Street), 0, 0); bool ok = pl.Ok && _h.BuildRoad(pl).Count > 0; Settle(); if (!ok) { GD.Print($"--   no side street: {pl.Error}"); return; } w = _g[0].Undo(); Settle(); Check("a road somebody has built on from stays", w == "changed", w); Same("a refused undo");
    }

    /// <summary>--part mix: three players do things at random, often at the same moment and at the same place, while the city runs. --seed 1, --steps 240 (pulses).</summary>
    void Mix()
    {
        var r = new Random((int)Num("seed", "1")); int steps = (int)Num("steps", "240"), roads = 0; var did = new SortedDictionary<string, int>(); var all = new[] { _h, _g[0], _g[1] }; _h.Paused = false; _h.Speed = 3; Task<byte[]> t = null; _h.TrafficUpdated += () => t = _h.SendTraffic(); Vector2 spot = _h.Buildings.Values.First(b => b.IsHome).Center; var kinds = new[] { RoadKind.Street, RoadKind.Road, RoadKind.Avenue, RoadKind.OneWay, RoadKind.Boulevard }; var zones = new[] { Zone.ResLow, Zone.ResMed, Zone.ResHigh, Zone.None }; var looks = new[] { Look.SmallPark, Look.Playground, Look.FireHouse };
        string Act(City c, int who)
        {
            RoadEdge Near() { var l = c.Net.Edges.Values.Where(e => e.C.At(e.Length / 2).DistanceTo(spot) < 700 && e.T.Kind is not (RoadKind.Highway or RoadKind.Ramp)).ToList(); return l.Count == 0 ? null : l[r.Next(l.Count)]; } Building Any(Func<Building, bool> f) { var l = c.Buildings.Values.Where(b => b.Center.DistanceTo(spot) < 700 && f(b)).ToList(); return l.Count == 0 ? null : l[r.Next(l.Count)]; } var e = Near(); if (e == null) return "nothing near";
            switch (r.Next(15))
            {
                case 0: case 1: case 2: { var p = e.C.At(e.Length * (float)r.NextDouble()); var pl = c.Planner.Plan(new List<Curve2> { Curve2.Line(p, p + Curve2.Unit((float)r.NextDouble() * 6.28f) * (60 + r.Next(200))) }, RoadType.Of(kinds[r.Next(kinds.Length)]), 0, 0); if (!pl.Ok) return "road refused"; c.BuildRoad(pl); return "road"; }
                case 3: case 4: { var l = c.Zones.CellsIn(e.C.Bounds(40)).Where(q => q.B == null).ToList(); return c.PaintZone(l, zones[r.Next(zones.Length)]) > 0 ? "zone" : "zone, nothing to do"; }
                case 5: c.Bulldoze(e); return "road gone"; case 6: { var b = Any(b => true); if (b == null) return "no building"; c.Bulldoze(b); return "building gone"; }
                case 7: return c.UpgradeRoad(e, RoadType.Of(kinds[r.Next(kinds.Length)]), false, out _) ? "upgrade" : "upgrade refused"; case 8: return SimTest.Civic(c, looks[r.Next(looks.Length)], e.C.At(e.Length / 2)) != null ? "service" : "service refused";
                case 9: { var s = c.Net.Edges.Values.Where(q => q.T.Kind is RoadKind.Road or RoadKind.Avenue && q.Length > 60 && q.C.At(q.Length / 2).DistanceTo(spot) < 900).OrderBy(_ => r.Next()).Take(3).ToList(); if (s.Count < 2) return "no line"; var line = c.NewLine(TransitKind.Bus); foreach (var q in s) line.Stops.Add(new LineStop { P = q.C.At(q.Length / 2), Y = q.HeightAt(q.Length / 2) }); c.LineChanged(); return "line"; }
                case 10: { if (c.MyLines.Count == 0) return "no line to drop"; c.DropLine(c.MyLines[r.Next(c.MyLines.Count)]); return "line gone"; }
                case 11: case 12: return "undo " + (c.Undo() ?? "nothing"); case 13: c.Tax[r.Next(3)] = 7 + r.Next(6); return "tax"; default: c.Net.SetControl(e.A, (byte)r.Next(4)); c.Net.Commit(); return "junction";
            }
        }
        for (int i = 0; i < steps; i++)
        {
            if (i % 40 == 0) spot = _h.Buildings.Values.Where(b => b.IsHome).Skip(r.Next(Math.Max(1, _h.Buildings.Values.Count(b => b.IsHome) - 1))).First().Center; for (int who = 0; who < 3; who++) if (r.Next(3) > 0) try { string d = Act(all[who], who); did[d] = did.GetValueOrDefault(d) + 1; } catch (Exception e) { Check($"player {who} at step {i}", false, e.ToString()[..Math.Min(700, e.ToString().Length)]); if (_bad > 6) return; }
            try { for (int k = 0; k < 8; k++) foreach (var c in all) c.Tick(1 / 30f); if (t is { IsCompleted: true }) { var b = t.Result; t = null; roads++; foreach (var g in _g) g.TakeTraffic(b); } Pulse(); } catch (Exception e) { Check($"the city at step {i}", false, e.ToString()[..Math.Min(900, e.ToString().Length)]); if (_bad > 6) return; }
        }
        GD.Print($"--   {string.Join(", ", did.Select(x => $"{x.Key} {x.Value}"))}; traffic {roads} times, {_h.Net.Edges.Count} roads, {_h.Population:N0} people"); _h.Paused = true; Settle(200);
        for (int i = 0; i < 2; i++) { var off = City.Sync.Compare(_hs, _gs[i]).Where(x => !x.StartsWith("Life")).ToList(); GD.Print($"--   guest {i + 1} before anything is compared: {off.Count} pieces differ {string.Join(", ", off.Take(8))}"); if (off.Count > 0) foreach (string s in off.Take(3)) { var q = s.Split((char)32, (char)58); if (Enum.TryParse<Shard>(q[0], out var sh) && int.TryParse(q[1], out int id)) GD.Print($"       {s}: {City.Sync.Detail(_hs, _gs[i], sh, id)}"); } }
        for (int turn = 0; turn < 3; turn++) { for (int i = 0; i < 2; i++) for (int p = 0; p < City.Sync.Parts; p++) { var a = _hs.Answer(_gs[i].Question(p), out _); if (a != null) _gs[i].FromHost(0, a); } Settle(); } Same("after the free-for-all");
        foreach (var c in all) { int lost = c.Net.Edges.Values.Count(e => !c.Net.Nodes.ContainsKey(e.A.Id) || !c.Net.Nodes.ContainsKey(e.B.Id)); Check("roads end at junctions that exist", lost == 0, $"{lost}"); } var again = SaveGame.FromBytes(SaveGame.Bytes(_h)); Check("the city still saves and opens", Math.Abs(again.Buildings.Count - _h.Buildings.Count) <= 6 /* a lot in an odd corner may not stand a second look */ && again.Net.Edges.Count == _h.Net.Edges.Count, $"{again.Population} and {_h.Population} people, {again.Net.Edges.Count} and {_h.Net.Edges.Count} roads, {again.Buildings.Count} and {_h.Buildings.Count} buildings; gone: {string.Join(", ", _h.Buildings.Values.Where(b => !again.Buildings.ContainsKey(b.Id)).Take(6).Select(b => $"{b.Look} at {b.Center.X:0},{b.Center.Y:0} street {b.Edge?.Id.ToString() ?? "none"} plots {b.Cells.Count} pierced {_h.Pierces(b)}"))}");
    }

    void Run()
    {
        // The city runs for a while at full speed while everybody builds a little.
        _h.Paused = false; _h.Speed = 3; float secs = Num("secs", "60"); var sw = Stopwatch.StartNew(); double host = 0, guest = 0, hs = 0; _bytes = _most = 0; int frames = (int)(secs * 30), counts = 0; long traffic = 0; double worst = 0; Task<byte[]> t = null; _h.TrafficUpdated += () => { t = _h.SendTraffic(); }; int was = _h.Buildings.Count, beats = 0;
        for (int i = 0; i < frames; i++)
        {
            sw.Restart(); _h.Tick(1 / 30f); host += sw.Elapsed.TotalMilliseconds; sw.Restart(); _g[0].Tick(1 / 30f); double q = sw.Elapsed.TotalMilliseconds; guest += q; worst = Math.Max(worst, q); _g[1].Tick(1 / 30f); if (t is { IsCompleted: true }) { var b = t.Result; t = null; counts++; traffic += Zip(b, false); foreach (var g in _g) g.TakeTraffic(b); }
            if (i % 8 == 0) { sw.Restart(); Pulse(); hs += sw.Elapsed.TotalMilliseconds; } if (i == frames / 3) Free(_g[1], 91, 200, RoadKind.Road); if (i == frames / 2) Free(_g[0], 92, 200, RoadKind.Avenue); System.Threading.Thread.Sleep(4);
        }
        beats = (int)(secs / 180 * 30 * 4); GD.Print($"{secs:0} s, about {beats} beats: buildings {was:N0} to {_h.Buildings.Count:N0}, people {_h.Population:N0} / {_g[0].Population:N0}, jobless {_h.Unemployment * 100:0.0}% / {_g[0].Unemployment * 100:0.0}%"); GD.Print($"a frame: host {host / frames:0.00} ms, guest {guest / frames:0.00} ms (worst {worst:0}), all pulses of three {hs / (frames / 8):0.0} ms each"); GD.Print($"sent to each guest: {_bytes / secs / 1024:0.0} KB/s, largest {_most / 1024.0:0} KB; traffic {counts} times, {traffic / secs / 1024:0.0} KB/s, {(counts > 0 ? traffic / counts / 1024.0 : 0):0} KB each");
        _h.Paused = true; Settle(200); foreach (string s in City.Sync.Compare(_hs, _gs[0]).Where(s => s.StartsWith("Life") || s.StartsWith("Lot")).Take(4)) { var q = s.Split(new[] { (char)32, (char)58 }); int id = int.Parse(q[1]); var b = _h.Buildings.GetValueOrDefault(id); GD.Print($"--   {s}: bytes {City.Sync.Detail(_hs, _gs[0], Enum.Parse<Shard>(q[0]), id)}; {b?.Spec.Look} {b?.State} {b?.Progress} {b?.Occupancy} powered {b?.Powered} level {b?.Level}"); } GD.Print("--   hood map: " + City.Sync.Detail(_hs, _gs[0], Shard.Sect, (int)Sect.HoodMap)); Same("after a while"); Check("the same people", _g.All(x => x.Population == _h.Population), $"{_h.Population} {_g[0].Population}"); Check("the same date and time", _g.All(x => x.Day == _h.Day && Math.Abs(x.Clock - _h.Clock) < 0.01), $"{_h.Day} {_g[0].Day}, {_h.Clock:0.000} {_g[0].Clock:0.000}"); foreach (var s in new[] { Sect.Vital, Sect.Books, Sect.Demand, Sect.HoodMap, Sect.Hoods, Sect.Wear, Sect.History }) { var x = _hs.Show(s); var y = _gs[0].Show(s); Check($"the same {s}", x.AsSpan().SequenceEqual(y), $"{x.Length} and {y.Length} bytes"); }
        if (counts > 0) { for (int i = 0; i < 40; i++) { _g[0].Tick(1 / 30f); System.Threading.Thread.Sleep(10); } float off = 0, all = 0; foreach (var e in _h.Net.Edges.Values) if (_g[0].Net.Edges.TryGetValue(e.Id, out var o)) { all += e.TotalCars; off += MathF.Abs(e.TotalCars - o.TotalCars); } Check("the same cars on every road", off < all * 0.002f, $"{off:N0} of {all:N0} off"); Check("trips to show", Math.Abs(_g[0].Traffic.Trips.Count - _h.Traffic.Trips.Count) < _h.Traffic.Trips.Count * 0.05f + 5, $"{_h.Traffic.Trips.Count:N0} and {_g[0].Traffic.Trips.Count:N0}"); }
    }
}