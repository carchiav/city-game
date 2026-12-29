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
        if (_zone == null) ReadUses(file); Assumed(); Shore(); Green(); Marks(); Skyline(); Civics(); Sites(); Zones(); Bases(); NoteFronts(); RealLots(); Houses(); Middles(); SayAssumed(); Compare(); Around(); Live(int.Parse(ShotRig.Arg("days", "12"))); SkylineCheck(); SiteWork(); if (_c.MyLines.Count > 0) { TransitReport("after some days"); CheckTracks(); }
    }

    /// <summary>Who lives and works beyond the outline, as it really is: workers a day in both directions and minutes from the edge. Worked out from the 2023 job and home counts for each city around, county surveys of 2016 to 2020 and a border survey of 2020; the parts inside the outline are estimates. Counted for about 1.5 million people inside, so it shrinks with the city.</summary>
    void Around()
    {
        float f = Math.Clamp(_c.Population / 1.5e6f, 0.02f, 1); _c.Areas.Clear();
        foreach (var (name, come, go, min) in new[] { ("South Bay and Tijuana", 118000f, 30000f, 18f), ("El Cajon and East County", 94000f, 30000f, 12f), ("North County and Riverside", 124000f, 54000f, 20f), ("Orange County and Los Angeles", 14000f, 18000f, 32f) }) _c.Areas.Add(new Beyond { Name = name, Workers = MathF.Round(come * f), Jobs = MathF.Round(go * f), Minutes = min });
        foreach (var (n, road, spot) in _c.WaysOut()) { int to = spot.Y > 11000 ? 0 : spot.Y > -15000 ? 1 : spot.Y < -46000 && spot.X < -12000 ? 3 : 2; _c.Areas[to].Ways.Add(spot); } _c.AreasChanged();
        foreach (var a in _c.Areas) Say($"beyond: {a.Name}: {a.Workers:N0} would come, {a.Jobs:N0} jobs, {a.Minutes:0} min, {a.Ways.Count} roads"); foreach (var (n, road, spot) in _c.WaysOut().Where(w => w.n.Legs[0].E.T.Rank >= 3)) Say($"  {road} ({n.Legs[0].E.T.Name}) at ({spot.X:0}, {spot.Y:0}) to {_c.Areas[_c.AreaAt(spot)].Name}");
    }

    /// <summary>Trees in the parks and woods of the map, a few on the golf courses.</summary>
    void Green()
    {
        int n = 0; for (int j = 0; j < _uh; j += 2) for (int i = 0; i < _uw; i += 2) { byte k = _zone[j * _uw + i]; double chance = k switch { 201 => 0.085, 202 => 0.26, 203 => 0.035, _ => 0 }; if (chance == 0) continue; var p = _u0 + new Vector2(i + _r.NextSingle() * 2, j + _r.NextSingle() * 2) * _us; chance *= 0.4 + 1.6 * Math.Clamp(EnvNoise.Fbm(p.X / 90, p.Y / 90, 31, 2) + 0.5f, 0, 1); if (_r.NextDouble() > chance || !W.Inside(p.X, p.Y, 6) || _c.Hf.Sample(p.X, p.Y) < 0.8f) continue; if (_c.Net.Nearest(p, 26, out float s) is { } e && e.C.Closest(p, out float d) >= 0 && d < e.T.Half + 3.5f) continue; _c.PlaceTree(_r.Next(5) switch { 0 or 1 => 7, 2 => 6, _ => 5 }, p, 7 + 11 * _r.NextSingle(), _r.NextSingle() * 6.28f); n++; } Say($"{n} trees in parks");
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

    void Civics()
    {
        var made = new Dictionary<string, int>(); int no = 0; bool Put(Look look, Vector2 at, string name, float reach) { var def = CivicDef.Of(look); City.Placement best = null; float least = 1e9f; for (float r = 0; r <= reach; r += 16) { for (int k = 0; k < (r == 0 ? 1 : 10); k++) { var p = at + Curve2.Unit(k * MathF.PI / 5) * r; var pl = _c.PlanCivic(def, p); if (pl.Error != null || pl.Lost > 0) continue; float far = ((pl.Quad[0] + pl.Quad[2]) / 2).DistanceTo(at); if (far < least) { least = far; best = pl; } } if (best != null && least < r + 16) break; } if (best == null || _c.PlaceCivic(best) is not { } b) return false; b.State = BuildState.Active; b.Progress = 1; if (name != "") b.Name = name; return true; }
        foreach (var p in _places.Where(p => !p.Kind.StartsWith("mark:")).OrderByDescending(p => p.W * p.D))
        {
            int u = Use(p.P); bool town = u >= 0 && _c.Centers.Count > 0 && _c.TownAllowed(p.P); float area = p.W * p.D; bool small = area < 5500; Look? k = p.Kind switch
            {
                "school" => p.Name.Contains("High") ? small ? Look.CityHighSchool : Look.HighSchool : p.Name.Contains("Preschool") || p.Name.Contains("Day") ? null : small ? Look.CitySchool : Look.ElementarySchool, "college" or "university" => area > 30000 ? Look.College : Look.CityCollege, "hospital" => area > 3500 ? Look.Hospital : null, "clinic" => Look.HealthCenter,
                "fire_station" => area > 1500 ? Look.FireStation : Look.FireHouse, "police" => area > 4000 ? Look.PoliceHQ : Look.PolicePost, "library" => area > 4000 ? Look.Library : Look.BranchLibrary, "museum" => area > 2500 ? Look.Museum : null, "townhall" => Look.CityHall, "bus_station" => null, "dog_park" => Look.DogPark, "playground" => Look.Playground, "park" => area > 40000 ? Look.LargePark : area > 12000 ? Look.SportsField : area > 1200 ? Look.SmallPark : null, _ => null
            }; if (k is not { } look) continue; if (_c.Buildings.Values.Any(b => b.Civic?.Look == look && b.Center.DistanceTo(p.P) < (look is Look.Hospital or Look.Museum ? 260 : 90))) continue;
            bool ok = Put(look, p.P, p.Name, Math.Clamp(MathF.Sqrt(area) * 0.7f, 48, 200)); if (!ok && look == Look.ElementarySchool) ok = Put(Look.CitySchool, p.P, p.Name, 120); if (!ok && look == Look.HighSchool) ok = Put(Look.CityHighSchool, p.P, p.Name, 160); if (!ok && look == Look.FireStation) ok = Put(Look.FireHouse, p.P, p.Name, 90); if (ok) made[p.Kind] = made.GetValueOrDefault(p.Kind) + 1; else no++;
        }
        Say("services: " + string.Join(", ", made.Select(m => $"{m.Key} {m.Value}")) + $"; no room for {no}");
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
            if (Central(c.C) && z is not Zone.ResLow and not Zone.IndMed ? _c.BlockAt(c, dev, BlockFloors(fl)) : _c.BuiltAtOnce(c, dev, fl)) { n++; kinds[z] = kinds.GetValueOrDefault(z) + 1; }
        }
        Say($"{n} buildings on {tried} tries: " + string.Join(", ", kinds.OrderByDescending(k => k.Value).Select(k => $"{k.Key} {k.Value}"))); foreach (var b in _c.Buildings.Values) if (b.State == BuildState.Construction) { b.State = BuildState.Active; b.Progress = 1; b.Occupancy = b.IsHome ? 0.93f : 0.86f; b.Age = 400; }
        Supplies();
    }

    /// <summary>Power and water for everybody: plants on open land by a street, as far from homes as there is room.</summary>
    void Supplies()
    {
        _c.Free = true; _c.StepDay(); var homes = new HashSet<(int, int)>(); foreach (var b in _c.Buildings.Values) if (b.IsHome) homes.Add(((int)(b.Center.X / 100), (int)(b.Center.Y / 100))); int Homes(Vector2 p, int far) { int n = 0, x = (int)(p.X / 100), z = (int)(p.Y / 100); for (int a = -far; a <= far; a++) for (int b = -far; b <= far; b++) if (homes.Contains((x + a, z + b))) n++; return n; }
        void More(Look look, Func<float> made, Func<float> used, float each) { int n = 0; var def = CivicDef.Of(look); var spots = Plots().Where(c => c.Zone == Zone.IndMed && c.B?.Civic == null && c.Row == 0).Where((_, i) => i % 5 == 0).Select(c => (c.C, h: Homes(c.C, look == Look.GasPlant ? 4 : 1) + _r.NextSingle())).OrderBy(c => c.h).Take(1500).ToList(); float have = made(), want = used() * 1.25f; foreach (var (at, _) in spots) { if (have >= want) break; var pl = _c.PlanCivic(def, at); if (pl.Error != null || _c.PlaceCivic(pl) is not { } b) continue; b.State = BuildState.Active; b.Progress = 1; have += each; n++; } Say($"{n} x {def.Name}: {have:0} for {used():0}"); }
        More(Look.GasPlant, () => _c.PowerMade, () => _c.PowerUsed, 85); More(Look.WaterPump, () => _c.WaterMade, () => _c.WaterUsed, 60);
    }

    void Live(int days)
    {
        _c.SetHour(12); for (int d = 0; d < days; d++) { _c.StepDay(); if (d % 4 == 3) { _c.TrafficNow(); _c.TrafficDone(); } while (_c.Current is { } l) _c.Answer(l, 0); if (d % 4 == 3 || d == days - 1) { var b = _c.Buildings.Values; Say($"day {d + 1}: {_c.Population:N0} people, {_c.Jobs:N0} jobs, {b.Count} buildings, {b.Count(x => x.State == BuildState.Abandoned)} given up, power {_c.PowerMade:0}/{_c.PowerUsed:0}, water {_c.WaterMade:0}/{_c.WaterUsed:0}, {_c.Hoods.Count} neighborhoods"); } }
        foreach (var b in _c.Buildings.Values.Where(b => b.State == BuildState.Abandoned).ToArray()) _c.TearDown(b);
    }
}