using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>The second half of RealCity: landmarks on their real spots, schools and stations near theirs, zones by what really stands there, and a building on every plot at once instead of years of growing. --uses file (geo.exe folder uses name x0 z0 x1 z1), --days how long the city lives afterwards.</summary>
public partial class RealCity
{
    sealed record Place(string Kind, string Name, Vector2 P, float Angle, float W, float D);
    int _uw, _uh; float _us; Vector2 _u0; byte[] _zone, _floors, _rich; readonly List<Place> _places = new(); readonly Random _r = new(5);
    void ReadUses(string file)
    {
        using var f = new BinaryReader(new BufferedStream(new GZipStream(File.OpenRead(file), CompressionMode.Decompress), 1 << 20)); if (f.ReadString() != "USES1") throw new InvalidDataException(file); _uw = f.ReadInt32(); _uh = f.ReadInt32(); _u0 = new Vector2(f.ReadSingle(), f.ReadSingle()) - new Vector2(W.TX, W.TZ) * W.Tile; _us = f.ReadSingle(); int n = _uw * _uh; _zone = f.ReadBytes(n); _floors = f.ReadBytes(n); _rich = f.ReadBytes(n);
        for (int k = f.ReadInt32(); k > 0; k--) { string kind = f.ReadString(), name = f.ReadString(); var p = new Vector2(f.ReadSingle(), f.ReadSingle()) - new Vector2(W.TX, W.TZ) * W.Tile; _places.Add(new(kind, name, p, f.ReadSingle(), f.ReadSingle(), f.ReadSingle())); } ReadLots(f);
    }
    int Use(Vector2 p) { int i = (int)((p.X - _u0.X) / _us), j = (int)((p.Y - _u0.Y) / _us); return i < 0 || j < 0 || i >= _uw || j >= _uh ? -1 : j * _uw + i; }
    IEnumerable<ZoneCell> Plots() => _c.Zones.Strips.Values.SelectMany(q => q).SelectMany(s => s.Cells).Where(c => c != null);

    void Fill(string file)
    {
        if (_zone == null) ReadUses(file); _c.RealPlaces.Clear(); _c.RealPlaces.AddRange(_places.Where(p => p.Kind == "hood").Select(p => (p.Name, p.P))); Assumed(); Shore(); ShellWay(); Green(); Marks(); Campus(); Skyline(); Services(); Sites(); Zones(); Bases(); NoteFronts(); RealLots(); Houses(); Groves(); Middles(); Schooled(); Closed("built"); Works(); Care(); Closed("services"); Leftover("filled"); SayAssumed(); Compare(); Around(); Live(int.Parse(ShotRig.Arg("days", "12"))); SkylineCheck(); SiteWork(); WalkCheck(); Leftover("after some days"); HoodNamesAnew(); if (_c.MyLines.Count > 0) { TransitReport("after some days"); CheckTracks(); }
    }

    /// <summary>Who lives and works beyond the outline, as it really is: workers a day in both directions and minutes from the edge. Worked out from the 2023 job and home counts for each city around, county surveys of 2016 to 2020 and a border survey of 2020; the parts inside the outline are estimates. Counted for about 1.5 million people inside, so it shrinks with the city.</summary>
    void Around()
    {
        float f = Math.Clamp(_c.Population / 1.5e6f, 0.02f, 1); _c.Areas.Clear();
        foreach (var (name, come, go, min) in new[] { ("South Bay and Tijuana", 118000f, 30000f, 18f), ("El Cajon and East County", 94000f, 30000f, 12f), ("North County and Riverside", 124000f, 54000f, 20f), ("Orange County and Los Angeles", 14000f, 18000f, 32f) }) _c.Areas.Add(new Beyond { Name = name, Workers = MathF.Round(come * f), Jobs = MathF.Round(go * f), Minutes = min });
        foreach (var (n, road, spot) in _c.WaysOut()) { int to = spot.Y > 11000 ? 0 : spot.Y > -15000 ? 1 : spot.Y < -46000 && spot.X < -12000 ? 3 : 2; _c.Areas[to].Ways.Add(spot); } _c.AreasChanged();
        foreach (var a in _c.Areas) Say($"beyond: {a.Name}: {a.Workers:N0} would come, {a.Jobs:N0} jobs, {a.Minutes:0} min, {a.Ways.Count} roads"); foreach (var (n, road, spot) in _c.WaysOut().Where(w => w.n.Legs[0].E.T.Rank >= 3)) Say($"  {road} ({n.Legs[0].E.T.Name}) at ({spot.X:0}, {spot.Y:0}) to {_c.Areas[_c.AreaAt(spot)].Name}");
    }

    /// <summary>The air base at Miramar: whatever stands on streets that hang together with none of the city's is closed ground, scenery only (Bases.cs).</summary>
    void Closed(string when)
    {
        var seen = new HashSet<RoadNode>(); var nets = new List<(HashSet<RoadNode> N, int Roads, bool Out)>(); foreach (var n in _c.Net.Nodes.Values) { if (!seen.Add(n)) continue; var set = new HashSet<RoadNode> { n }; var q = new Stack<RoadNode>(); q.Push(n); int roads = 0; bool way = false; while (q.Count > 0) { var u = q.Pop(); way |= u.Outside; foreach (var e in u.Edges) { roads++; var o = e.Other(u); if (seen.Add(o)) { set.Add(o); q.Push(o); } } } nets.Add((set, roads / 2, way)); }
        var main = nets.OrderByDescending(n => n.Roads).First(); int b0 = 0, p0 = 0, s0 = 0, small = 0; foreach (var n in nets) { if (n.N == main.N || n.Out) continue; if (n.Roads < 12) { small++; continue; } s0 += n.Roads; foreach (var b in _c.Buildings.Values.Where(b => b.Edge != null && !b.Base && n.N.Contains(b.Edge.A)).ToList()) { _c.Enclose(b); b0++; if (b.Civic != null) p0++; } }
        Say($"closed ground, {when}: {b0} buildings on {s0} streets of their own, {p0} of them services; {small} small loose nets");
    }

    /// <summary>Trees in the parks and woods of the map, a few on the golf courses.</summary>
    void Green()
    {
        int n = 0; for (int j = 0; j < _uh; j += 2) for (int i = 0; i < _uw; i += 2) { byte k = _zone[j * _uw + i]; double chance = k switch { 201 => 0.085, 202 => 0.26, 203 => 0.035, _ => 0 }; if (chance == 0) continue; var p = _u0 + new Vector2(i + _r.NextSingle() * 2, j + _r.NextSingle() * 2) * _us; chance *= 0.4 + 1.6 * Math.Clamp(EnvNoise.Fbm(p.X / 90, p.Y / 90, 31, 2) + 0.5f, 0, 1); if (_r.NextDouble() > chance || !W.Inside(p.X, p.Y, 6) || _c.Hf.Sample(p.X, p.Y) < 0.8f) continue; if (_c.Net.Nearest(p, 26, out float s) is { } e && e.C.Closest(p, out float d) >= 0 && d < e.T.Half + 3.5f) continue; _c.PlaceTree(_r.Next(5) switch { 0 or 1 => 7, 2 => 6, _ => 5 }, p, 7 + 11 * _r.NextSingle(), _r.NextSingle() * 6.28f); n++; } Say($"{n} trees in parks"); Wild();
    }

    /// <summary>Wild land of the map: the dense, tangled forest along rivers and creeks (206), trees with brush under them, and scrub on the hills (207), low bushes with bare ground between.</summary>
    void Wild()
    {
        int trees = 0, brush = 0, scrub = 0; for (int j = 0; j < _uh; j += 2) for (int i = 0; i < _uw; i += 2)
        {
            byte k = _zone[j * _uw + i]; if (k == 0 && Steep(i, j)) k = 208; /* the sides of the valleys and canyons, where the map says nothing: scrub there too, a little thinner */ if (k is not (206 or 207 or 208)) continue; float thick = Math.Clamp(EnvNoise.Fbm(i / 11f, j / 11f, 37, 2) + 0.5f, 0, 1); double roll = _r.NextDouble();
            if (k == 206) { if (roll < 0.62 + 0.36 * thick && Put(_r.Next(20) switch { < 7 => 2, < 12 => 0, < 16 => 7, _ => 4 }, 6 + 8 * _r.NextSingle())) trees++; if (_r.NextDouble() < 0.40 && Put(4, 1.4f + 1.6f * _r.NextSingle())) brush++; }
            else if (roll < Math.Max(0, thick - 0.42) * (k == 207 ? 0.42 : 0.34) /* a few, in groups: the ground itself is painted as chaparral */ && Put(_r.Next(2) == 0 ? 4 : 8, 1.2f + 1.6f * _r.NextSingle())) scrub++;
            bool Put(int kind, float tall)
            {
                var p = _u0 + new Vector2(i + _r.NextSingle() * 2, j + _r.NextSingle() * 2) * _us; if (kind == 4 && tall > 4) tall *= 0.3f; if (!W.Inside(p.X, p.Y, 6) || _c.Hf.Sample(p.X, p.Y) < 0.8f) return false;
                foreach (var net in new[] { _c.Net, _c.Rail }) if (net.Nearest(p, 26, out _) is { } e) { e.C.Closest(p, out float d); if (d < e.T.Half + (kind is 4 or 8 ? 2 : 3.5f)) return false; }
                _c.PlaceTree(kind, p, tall, _r.NextSingle() * 6.28f); return true;
            }
        }
        bool Steep(int i, int j) { var p = _u0 + new Vector2(i, j) * _us; if (!W.Inside(p.X, p.Y, 12)) return false; float y = _c.Hf.Sample(p.X, p.Y), dx = _c.Hf.Sample(p.X + 8, p.Y) - y, dz = _c.Hf.Sample(p.X, p.Y + 8) - y; return y > 2 && dx * dx + dz * dz > 64 * 0.05f; /* more than 22 m up on 100 */ }
        Say($"wild land: {trees} trees and {brush} bushes along rivers and creeks, {scrub} bushes of scrub");
    }

    /// <summary>Each landmark where it really stands, its front to the street nearest to it. Where a street runs through its lot it moves aside a little.</summary>
    void Landmarks()
    {
        int n = 0; foreach (var m in _places.Where(p => p.Kind.StartsWith("mark:")))
        {
            if (!Enum.TryParse<Look>(m.Kind[5..], out var look) || Special.Of(look) is not { } def || _c.HasUnique(look)) continue; float w = def.W * W.Cell, d = def.D * W.Cell, a = m.Angle * MathF.PI / 180; var best = default((Vector2 p, float a)); float least = 1e9f; string why = null; var edge = _c.Net.Nearest(m.P, 400, out float es, x => x.T.Zonable); if (MathF.Abs(m.W - m.D) < m.W * 0.16f && edge != null) { var ed = edge.C.Dir(es); a = MathF.Atan2(ed.Y, ed.X); } var to = edge == null ? Vector2.Down : (edge.C.At(es) - m.P).Normalized();
            // the long side of the real one along the long side of ours
            float front0 = w >= d ? a + MathF.PI / 2 : a; for (int turn = 0; turn < (MathF.Abs(w - d) < 12 ? 4 : 2); turn++) { float front = front0 + turn * MathF.PI / (MathF.Abs(w - d) < 12 ? 2 : 1); for (float r = 0; r <= 150; r += 8) for (int k = 0; k < (r == 0 ? 1 : 16); k++) { var p = m.P + Curve2.Unit(k * MathF.PI / 8) * r; float cost = r - 30 * Curve2.Unit(front).Dot(to); if (cost >= least) continue; if (_c.PlaceError(City.FreeQuad(p, front, def.W, def.D), look) is { } e) { if (r == 0) why ??= e; continue; } least = cost; best = (p, front); } }
            if (least > 1e8f) { GD.Print($"   no room for {def.Name} at {m.P.Round()}: {why}"); continue; } var b = _c.PlaceFree(look, 4, Lots.WealthOf(def.Dev), 7, best.p, best.a, def.W, def.D, true); if (b == null) GD.Print($"   {def.Name} was refused"); else { n++; GD.Print($"   {def.Name} at {best.p.Round()}, {best.p.DistanceTo(m.P):0} m from the real spot"); }
        }
        Say($"{n} landmarks");
    }

    /// <summary>The corners of downtown as in tool/Uses.cs.</summary>
    static readonly Vector2[] Downtown = { new(4330, 3300), new(4700, 3330), new(5030, 3560), new(5560, 3640), new(6060, 3700), new(6380, 3960), new(6420, 4700), new(6420, 5250), new(6130, 5560), new(5600, 5820), new(5230, 5380), new(4650, 5230), new(4240, 4950), new(4170, 4300) };
    void Zones()
    {
        var was = _c.Centers.ToList(); var o = new Vector2(W.TX, W.TZ) * W.Tile; if (CenterForm.Draw(Downtown.Select(p => p - o).ToArray(), 152, new[] { 1f, 1f, 0.86f, 0.62f, 0.34f }, 1.15f) is { } center) { _c.Centers.Clear(); _c.Centers.Add(center); _c.SetCenters(was); } else GD.Print("BAD  no center");
        var by = new Dictionary<Zone, List<ZoneCell>>(); var count = new int[256]; foreach (var st in _c.Zones.Strips.Values.SelectMany(q => q))
        {
            // Three plots side by side get one zone over their whole depth, so that lots fit on them: the one most of the ground has.
            for (int c0 = 0; c0 < st.Cols; c0 += 3)
            {
                Array.Clear(count); int all = 0; var cells = new List<ZoneCell>(); for (int c = c0; c < Math.Min(st.Cols, c0 + 3); c++) for (int r = 0; r < Strip.Rows; r++) if (st.At(c, r) is { } x) { cells.Add(x); int u = Use(x.C); if (r > 3) continue; all++; if (u >= 0 && _zone[u] < (byte)Zone.Count) count[_zone[u]] += r == 0 ? 2 : 1; }
                if (all == 0) continue; int best = 0; for (int z = 1; z < (int)Zone.Count; z++) if (count[z] > count[best] || best == 0 && count[z] > 0) best = z; int built = count.Sum() - count[0]; if (best == 0 || built < all * 0.36f) continue; var zone = (Zone)best; if (City.HighRise(zone) && !_c.TownAllowed(cells[0].C)) zone = zone == Zone.ResTower ? Zone.ResHigh : zone == Zone.ComTower ? Zone.OffMed : Zone.ComMed;
                if (!by.TryGetValue(zone, out var l)) by[zone] = l = new(); l.AddRange(cells.Where(x => x.B == null && !Beach(x.C)));
            }
        }
        foreach (var (z, l) in by) if (_c.PaintZone(l, z) < 0) GD.Print($"BAD  {z} refused"); Say("zones: " + string.Join(", ", by.OrderByDescending(k => k.Value.Count).Select(k => $"{k.Key} {k.Value.Count}")));
    }

    void Houses()
    {
        int n = 0, tried = 0; var kinds = new Dictionary<Zone, int>(); foreach (var st in _c.Zones.Strips.Values.SelectMany(q => q).OrderByDescending(s => s.E.T.Rank).ToList()) for (int pass = 0; pass < 2; pass++) for (int col = 0; col < st.Cols; col++)
        {
            if (st.At(col, 0) is not { B: null, Zone: not Zone.None and not Zone.Civic } c) continue; int u = Use(c.C), rich = u < 0 || _rich[u] == 0 ? 2 : _rich[u], fl = u < 0 ? 0 : _floors[u]; tried++; var z = c.Zone; double luck = _r.NextDouble(); if (luck < 0.12) rich = Math.Max(1, rich - 1); else if (luck > 0.88) rich = Math.Min(3, rich + 1); bool home = z is Zone.ResLow or Zone.ResMed or Zone.ResHigh or Zone.ResTower || z == Zone.ComHigh && _r.Next(4) == 0;
            var dev = home ? (Dev)(rich - 1) : z switch { Zone.ComLow or Zone.ComMed => _r.Next(7) == 0 ? Dev.CO2 : (Dev)((int)Dev.CS1 + rich - 1), Zone.ComHigh => _r.Next(2) == 0 ? Dev.CS3 : Dev.CO2, Zone.ComTower => _r.Next(3) == 0 ? Dev.CO2 : Dev.CO3, Zone.OffLow or Zone.OffMed => _r.Next(3) == 0 ? Dev.CO3 : Dev.CO2, _ => _r.Next(3) == 0 ? Dev.ID : Dev.IM };
            if (Central(c.C) && z is not Zone.ResLow and not Zone.IndMed ? _c.BlockAt(c, dev, BlockFloors(fl)) : Somehow(c, dev, fl)) { n++; kinds[z] = kinds.GetValueOrDefault(z) + 1; }
        }
        Say($"{n} buildings on {tried} tries: " + string.Join(", ", kinds.OrderByDescending(k => k.Value).Select(k => $"{k.Key} {k.Value}"))); Settle(); foreach (var b in _c.Buildings.Values) if (b.State == BuildState.Construction) { b.State = BuildState.Active; b.Progress = 1; b.Occupancy = b.IsHome ? 0.93f : 0.86f; b.Age = 400; }
        // power, water, garbage and what the neighborhoods lack: RealCare.cs
    }

    /// <summary>The borders of the neighborhoods have settled: each gets the name of the place it really is.</summary>
    void HoodNamesAnew()
    {
        if (_c.RealPlaces.Count == 0) return; _c.RenameHoods(); var l = _c.Hoods.Where(h => h.Name != null).ToList(); var real = _c.RealPlaces.Select(p => p.Name).ToHashSet(); int own = l.Count(h => real.Contains(h.Name)), beside = l.Count(h => !real.Contains(h.Name) && real.Any(n => h.Name.StartsWith(n + " "))), street = l.Count(h => h.Edges.Any(e => e.Name == h.Name) && !real.Contains(h.Name));
        Say($"names: {l.Count} neighborhoods, {own} with the name of a real place, {beside} beside one, {street} after their street, {l.Count - own - beside - street} invented; {_c.RealPlaces.Count} real places; " + string.Join(", ", l.OrderByDescending(h => h.People).Take(40).Select(h => h.Name)));
    }

    /// <summary>Everybody moved in at once with the schooling of a small town; San Diego is among the best taught cities, nearly half with a degree. By income, my estimate: a sixth, a third, three fifths with a degree.</summary>
    void Schooled()
    {
        foreach (var b in _c.Buildings.Values) if (b.IsHome) b.Education = (b.Wealth == 1 ? 68 : b.Wealth == 2 ? 92 : 118) + _r.Next(-8, 9);
    }

    void Live(int days)
    {
        _c.SetHour(12); for (int d = 0; d < days; d++) { _c.StepDay(); if (d % 4 == 3) { _c.TrafficNow(); _c.TrafficDone(); if (d is 7 or 11) Humbler(); } while (_c.Current is { } l) _c.Answer(l, 0); if (d % 4 == 3 || d == days - 1) { var b = _c.Buildings.Values; Say($"day {d + 1}: {_c.Population:N0} people, {_c.Jobs:N0} jobs, {b.Count} buildings, {b.Count(x => x.State == BuildState.Abandoned)} given up, power {_c.PowerMade:0}/{_c.PowerUsed:0}, water {_c.WaterMade:0}/{_c.WaterUsed:0}, {_c.Hoods.Count} neighborhoods"); } }
        foreach (var b in _c.Buildings.Values.Where(b => b.State == BuildState.Abandoned).ToArray()) _c.TearDown(b);
        Care(); Books(); // again: the neighborhoods have only now found their borders
    }
}
