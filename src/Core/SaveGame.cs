using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>Saved cities: one compressed file each in the user folder.</summary>
public static class SaveGame
{
    const int Version = 4; public static string Dir => ProjectSettings.GlobalizePath("user://saves");
    public readonly record struct Info(string File, string Name, int Pop, double Money, string Date, DateTime When);
    static string Safe(string n) { foreach (char c in Path.GetInvalidFileNameChars()) n = n.Replace(c, '_'); return n.Trim().Length == 0 ? "City" : n.Trim(); }

    /// <summary>Takes a copy at once and writes it on another thread.</summary>
    public static Task Save(City c, string name)
    {
        Directory.CreateDirectory(Dir); var ms = new MemoryStream(8 << 20); using (var w = new BinaryWriter(ms, System.Text.Encoding.UTF8, true)) Write(c, w); var info = (c.Name, c.Population, c.Money, c.Date.ToString("MMM d, yyyy")); string path = Path.Combine(Dir, Safe(name) + ".city");
        return Task.Run(() =>
        {
            // Written next to the old file first, so a crash never costs the last good save.
            string tmp = path + ".new"; using (var f = File.Create(tmp)) { using (var h = new BinaryWriter(f, System.Text.Encoding.UTF8, true)) { h.Write("CITY"); h.Write(Version); h.Write(info.Name); h.Write(info.Population); h.Write(info.Money); h.Write(info.Item4); } using var z = new BrotliStream(f, CompressionLevel.Fastest); ms.Position = 0; ms.CopyTo(z); } File.Move(tmp, path, true);
        });
    }

    public static List<Info> List()
    {
        var l = new List<Info>(); if (!Directory.Exists(Dir)) return l;
        foreach (string f in Directory.GetFiles(Dir, "*.city")) try { using var r = new BinaryReader(File.OpenRead(f)); if (r.ReadString() != "CITY" || r.ReadInt32() != Version) continue; l.Add(new Info(f, r.ReadString(), r.ReadInt32(), r.ReadDouble(), r.ReadString(), File.GetLastWriteTime(f))); } catch (IOException) { }
        return l.OrderByDescending(x => x.When).ToList();
    }

    public static City Load(string file)
    {
        using var f = File.OpenRead(file); using (var h = new BinaryReader(f, System.Text.Encoding.UTF8, true)) { if (h.ReadString() != "CITY" || h.ReadInt32() != Version) throw new InvalidDataException("Not a city file"); h.ReadString(); h.ReadInt32(); h.ReadDouble(); h.ReadString(); }
        using var z = new BrotliStream(f, CompressionMode.Decompress); using var r = new BinaryReader(new BufferedStream(z, 1 << 16)); return Read(r);
    }

    static void Write(City c, BinaryWriter w)
    {
        w.Write(c.Name); w.Write(c.Seed); w.Write(c.MapKindId); w.Write(c.Money); w.Write(c.Day); w.Write(c.Rating); w.Write(c.Planner.NameSeed); foreach (float t in c.Tax) w.Write(t); w.Write(c.Funding.Count); foreach (var (k, v) in c.Funding) { w.Write(k); w.Write(v); }
        // Heights to the centimetre, each as the difference from the one before, which packs well.
        var buf = new byte[W.HN * 2]; for (int zz = 0; zz < W.HN; zz++) { int last = 0; for (int x = 0; x < W.HN; x++) { int v = (int)MathF.Round((c.Hf.H[zz * W.HN + x] + 100) * 100); short d = (short)(v - last); last = v; buf[x * 2] = (byte)d; buf[x * 2 + 1] = (byte)(d >> 8); } w.Write(buf); }
        w.Write(c.Trees.Chunks.Sum(ch => ch.Count(t => !City.IsStreetTree(t)))); foreach (var ch in c.Trees.Chunks) foreach (var t in ch) { if (City.IsStreetTree(t)) continue; w.Write(t.X); w.Write(t.Z); w.Write((Half)t.Height); w.Write((Half)t.Rot); w.Write(t.Kind); }
        var s = c.Net.Take(); w.Write(s.NextNode); w.Write(s.NextEdge); w.Write(s.Nodes.Count); foreach (var (id, p, y) in s.Nodes) { w.Write(id); V(w, p); w.Write(y); }
        w.Write(s.Edges.Count); foreach (var e in s.Edges) { w.Write(e.id); w.Write(e.a); w.Write(e.b); w.Write(e.kind); w.Write(e.c.IsArc); if (e.c.IsArc) { V(w, e.c.C); w.Write(e.c.R); w.Write(e.c.A0); w.Write(e.c.Sweep); } else { V(w, e.c.A); V(w, e.c.B); } w.Write(e.y.Length); for (int i = 0; i < e.y.Length; i++) { w.Write(e.y[i]); w.Write(e.br[i]); } w.Write(e.name); }
        w.Write(c.Buildings.Count); foreach (var b in c.Buildings.Values)
        {
            w.Write(b.Id); w.Write((byte)b.Spec.Look); w.Write(b.Spec.WidthCells); w.Write(b.Spec.DepthCells); w.Write(b.Spec.Stage); w.Write(b.Spec.Wealth); w.Write(b.Spec.Seed); w.Write((byte)b.Zone); w.Write((byte)b.Dev); w.Write((byte)b.State); w.Write(b.Civic != null); foreach (var g in b.Ground) V(w, g);
            w.Write(b.Y); w.Write(b.Capacity); w.Write(b.Homes); w.Write(b.Occupancy); w.Write(b.Progress); w.Write(b.Desirability); w.Write(b.Commute); w.Write(b.Education); w.Write(b.Unhappy); w.Write(b.Age); w.Write(b.Name ?? ""); w.Write(b.Planted); w.Write(b.Powered); w.Write(b.Watered);
        }
        var zones = c.Zones.Strips.Values.SelectMany(x => x).SelectMany(x => x.Cells).Where(x => x != null && x.Zone != Zone.None).ToList(); w.Write(zones.Count); foreach (var q in zones) { V(w, q.C); w.Write((byte)q.Zone); }
        c.WriteExtra(w); w.Write(c.History.Count); foreach (var (d, p, j, m) in c.History) { w.Write(d); w.Write(p); w.Write(j); w.Write(m); }
    }

    static City Read(BinaryReader r)
    {
        var c = new City { Name = r.ReadString(), Seed = r.ReadInt32(), MapKindId = r.ReadInt32(), Money = r.ReadDouble(), Day = r.ReadDouble(), Rating = r.ReadSingle() }; c.Planner.NameSeed = r.ReadInt32(); for (int i = 0; i < c.Tax.Length; i++) c.Tax[i] = r.ReadSingle(); for (int n = r.ReadInt32(); n > 0; n--) { string k = r.ReadString(); c.Funding[k] = r.ReadSingle(); }
        for (int zz = 0; zz < W.HN; zz++) { var b = r.ReadBytes(W.HN * 2); int last = 0; for (int x = 0; x < W.HN; x++) { last += (short)(b[x * 2] | b[x * 2 + 1] << 8); c.Hf.H[zz * W.HN + x] = last / 100f - 100; } }
        for (int n = r.ReadInt32(); n > 0; n--) c.Trees.Add(new TreeInst { X = r.ReadSingle(), Z = r.ReadSingle(), Height = (float)r.ReadHalf(), Rot = (float)r.ReadHalf(), Kind = r.ReadByte() }, false);
        var s = new RoadNetwork.Snapshot { NextNode = r.ReadInt32(), NextEdge = r.ReadInt32() }; for (int n = r.ReadInt32(); n > 0; n--) s.Nodes.Add((r.ReadInt32(), V(r), r.ReadSingle()));
        for (int n = r.ReadInt32(); n > 0; n--) { int id = r.ReadInt32(), a = r.ReadInt32(), b = r.ReadInt32(); byte kind = r.ReadByte(); Curve2 cv; if (r.ReadBoolean()) { var o = V(r); cv = Curve2.Arc(o, r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); } else { var p = V(r); cv = Curve2.Line(p, V(r)); } int k = r.ReadInt32(); var y = new float[k]; var br = new bool[k]; for (int i = 0; i < k; i++) { y[i] = r.ReadSingle(); br[i] = r.ReadBoolean(); } s.Edges.Add((id, a, b, kind, cv, y, br, r.ReadString())); }
        c.Net.Restore(s); var blds = new List<Building>();
        for (int n = r.ReadInt32(); n > 0; n--)
        {
            var b = new Building { Id = r.ReadInt32(), Spec = new BuildingSpec((Look)r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadInt32()), Zone = (Zone)r.ReadByte(), Dev = (Dev)r.ReadByte(), State = (BuildState)r.ReadByte() }; if (r.ReadBoolean()) b.Civic = CivicDef.Of(b.Spec.Look); var q = new Vector2[4]; for (int i = 0; i < 4; i++) q[i] = V(r); b.SetGround(q);
            b.Y = r.ReadSingle(); b.Capacity = r.ReadInt32(); b.Homes = r.ReadInt32(); b.Occupancy = r.ReadSingle(); b.Progress = r.ReadSingle(); b.Desirability = r.ReadSingle(); b.Commute = r.ReadSingle(); b.Education = r.ReadSingle(); b.Unhappy = r.ReadSingle(); b.Age = r.ReadSingle(); b.Name = r.ReadString() is { Length: > 0 } nm ? nm : null; b.Planted = r.ReadBoolean(); b.Powered = r.ReadBoolean(); b.Watered = r.ReadBoolean(); blds.Add(b);
        }
        var zones = new List<(Vector2, Zone)>(); for (int n = r.ReadInt32(); n > 0; n--) zones.Add((V(r), (Zone)r.ReadByte())); c.ReadExtra(r, blds); for (int n = r.ReadInt32(); n > 0; n--) c.History.Add((r.ReadDouble(), r.ReadInt32(), r.ReadInt32(), r.ReadDouble())); c.Resume(blds, zones); return c;
    }
    static void V(BinaryWriter w, Vector2 v) { w.Write(v.X); w.Write(v.Y); } static Vector2 V(BinaryReader r) => new(r.ReadSingle(), r.ReadSingle());
}

public sealed partial class City
{
    static void Put(BinaryWriter w, float[] a) { foreach (float x in a) w.Write(x); } static void Get(BinaryReader r, float[] a) { for (int i = 0; i < a.Length; i++) a[i] = r.ReadSingle(); }
    /// <summary>People, work, money and story: everything that is not on the map.</summary>
    internal void WriteExtra(BinaryWriter w)
    {
        w.Write((byte)Level); w.Write(Free); w.Write(Over); w.Write(RedMonths); w.Write(Missed); w.Write(Prime); w.Write(Bonds.Count); foreach (var b in Bonds) { w.Write(b.Name); w.Write(b.Left); w.Write(b.Payment); w.Write(b.Rate); w.Write(b.Wait); }
        Put(w, Ages); w.Write(Participation); Put(w, Wage); w.Write(WageAvg); Put(w, Staffed); w.Write(Region); w.Write(Shock); w.Write(_drift); w.Write(_popBefore); w.Write(Aid); w.Write(AidMonths); w.Write(TaxHoliday); w.Write(StrikeMonths); w.Write(PipeMonths); w.Write(SchoolStaff);
        w.Write(BuilderFees); w.Write(LastBuilderFees); w.Write(BuilderFeesEver); w.Write(ChapterNo); w.Write(ChapterDay); w.Write(ChapterTries); w.Write(GoodMonths); w.Write(NextEvent); w.Write(Desk.Count); foreach (var l in Desk) w.Write(l.Id); w.Write(_used.Count); foreach (string s in _used) w.Write(s);
        foreach (var b in Buildings.Values) { w.Write((byte)((b.Fixed ? 1 : 0) | (b.Gift ? 2 : 0))); Put(w, b.Schooled); Put(w, b.Taught); } w.Write(Net.Edges.Count); foreach (var e in Net.Edges.Values) { w.Write(e.Id); w.Write(e.Wear); w.Write(e.PaidHomes); w.Write(e.PaidJobs); w.Write(e.PaidFront); w.Write(e.Hood?.Id ?? 0); } w.Write(Hoods.Count); foreach (var h in Hoods) { w.Write(h.Id); w.Write(h.Name ?? ""); Put(w, h.Wage); Put(w, h.Income); Put(w, h.Jobless); Put(w, h.Staffed); Put(w, h.Bar); }
        foreach (var d in new[] { Income, Expense }) { w.Write(d.Count); foreach (var (k, v) in d) { w.Write(k); w.Write(v); } } w.Write(Props.Count); foreach (var q in Props) { w.Write((byte)q.What); w.Write(q.Type); w.Write(q.Tint); w.Write(q.Pos.X); w.Write(q.Pos.Y); w.Write(q.Pos.Z); w.Write(q.Turn); } WriteFriends(w); WriteFlow(w);
    }

    /// <summary>Traffic, pollution and demand as they stand. Without them a loaded city would breathe clean air on empty roads for a week and boom.</summary>
    void WriteFlow(BinaryWriter w)
    {
        w.Write(Net.Edges.Count); foreach (var e in Net.Edges.Values) { w.Write(e.Id); Put(w, e.Cars); Put(w, e.Trucks); Put(w, e.Walkers); Put(w, e.Time); w.Write(e.BusRiders); w.Write(e.CommuteMin); w.Write(e.FreightMin); w.Write(e.Customers); w.Write(e.Jobless); w.Write(e.JobsNear); }
        Put(w, DemandBar); w.Write(GarbageLoad); lock (_balance) foreach (var d in new[] { _balance, _fill }) { w.Write(d.Count); foreach (var (k, v) in d) { w.Write(k); w.Write(v); } }
        var t = Traffic; w.Write(t.Wave0 != null && t.HoodTime != null); if (t.Wave0 == null || t.HoodTime == null) return; w.Write(t.EdgeId.Length); foreach (int id in t.EdgeId) w.Write(id); for (int b = 0; b < Waves; b++) { Put(w, t.Wave0[b]); Put(w, t.Wave1[b]); }
        w.Write(t.HoodAt.Count); foreach (var (k, v) in t.HoodAt) { w.Write(k); w.Write(v); } Put(w, t.HoodTime); Put(w, t.HoodExit); w.Write(t.JoblessAvg); w.Write(t.AvgCommuteMin); w.Write(t.WalkShare); w.Write(t.BusShare); w.Write(t.CarShare);
    }
    TrafficResult _was; readonly float[] _wasBar = new float[(int)Dev.Count]; float _wasGarbage;
    void ReadFlow(BinaryReader r)
    {
        var skip = new float[2]; for (int n = r.ReadInt32(); n > 0; n--) { Net.Edges.TryGetValue(r.ReadInt32(), out var e); Get(r, e?.Cars ?? skip); Get(r, e?.Trucks ?? skip); Get(r, e?.Walkers ?? skip); Get(r, e?.Time ?? skip); float a = r.ReadSingle(), b = r.ReadSingle(), c = r.ReadSingle(), d = r.ReadSingle(), f = r.ReadSingle(), g = r.ReadSingle(); if (e != null) { e.BusRiders = a; e.CommuteMin = b; e.FreightMin = c; e.Customers = d; e.Jobless = f; e.JobsNear = g; } }
        Get(r, _wasBar); _wasGarbage = r.ReadSingle(); foreach (var d in new[] { _balance, _fill }) for (int n = r.ReadInt32(); n > 0; n--) { int k = r.ReadInt32(); d[k] = r.ReadSingle(); }
        if (!r.ReadBoolean()) return; int m = r.ReadInt32(); var t = new TrafficResult { EdgeId = new int[m], Wave0 = new float[Waves][], Wave1 = new float[Waves][] }; for (int i = 0; i < m; i++) t.EdgeId[i] = r.ReadInt32(); for (int b = 0; b < Waves; b++) { Get(r, t.Wave0[b] = new float[m]); Get(r, t.Wave1[b] = new float[m]); }
        int h = r.ReadInt32(); for (int i = 0; i < h; i++) { int k = r.ReadInt32(); t.HoodAt[k] = r.ReadInt32(); } Get(r, t.HoodTime = new float[h * h]); Get(r, t.HoodExit = new float[h]); t.JoblessAvg = r.ReadSingle(); t.AvgCommuteMin = r.ReadSingle(); t.WalkShare = r.ReadSingle(); t.BusShare = r.ReadSingle(); t.CarShare = r.ReadSingle(); _was = t; foreach (var x in Hoods) if (t.HoodAt.TryGetValue(x.Id, out int hi)) x.Exit = t.HoodExit[hi];
    }
    internal void ReadExtra(BinaryReader r, List<Building> blds)
    {
        Level = (Difficulty)r.ReadByte(); Free = r.ReadBoolean(); Over = r.ReadBoolean(); RedMonths = r.ReadInt32(); Missed = r.ReadInt32(); Prime = r.ReadSingle(); for (int n = r.ReadInt32(); n > 0; n--) Bonds.Add(new Bond { Name = r.ReadString(), Left = r.ReadDouble(), Payment = r.ReadDouble(), Rate = r.ReadSingle(), Wait = r.ReadInt32() });
        Get(r, Ages); Participation = r.ReadSingle(); Get(r, Wage); WageAvg = r.ReadSingle(); Get(r, Staffed); Region = r.ReadSingle(); Shock = r.ReadSingle(); _drift = r.ReadSingle(); _popBefore = r.ReadInt32(); Aid = r.ReadDouble(); AidMonths = r.ReadInt32(); TaxHoliday = r.ReadInt32(); StrikeMonths = r.ReadInt32(); PipeMonths = r.ReadInt32(); SchoolStaff = r.ReadSingle();
        BuilderFees = r.ReadDouble(); LastBuilderFees = r.ReadDouble(); BuilderFeesEver = r.ReadDouble(); ChapterNo = r.ReadInt32(); ChapterDay = r.ReadDouble(); ChapterTries = r.ReadInt32(); GoodMonths = r.ReadInt32(); NextEvent = r.ReadDouble(); for (int n = r.ReadInt32(); n > 0; n--) _open.Add(r.ReadString()); for (int n = r.ReadInt32(); n > 0; n--) _used.Add(r.ReadString());
        foreach (var b in blds) { byte f = r.ReadByte(); b.Fixed = (f & 1) > 0; b.Gift = (f & 2) > 0; Get(r, b.Schooled); Get(r, b.Taught); } for (int n = r.ReadInt32(); n > 0; n--) { int id = r.ReadInt32(); float x = r.ReadSingle(), ph = r.ReadSingle(), pj = r.ReadSingle(), pf = r.ReadSingle(); _hoodMemo[id] = r.ReadInt32(); if (Net.Edges.TryGetValue(id, out var e)) { e.Wear = x; e.PaidHomes = ph; e.PaidJobs = pj; e.PaidFront = pf; } } Hoods.Clear(); _hoodById.Clear(); for (int n = r.ReadInt32(); n > 0; n--) { var h = new Hood { Id = r.ReadInt32(), Name = r.ReadString() is { Length: > 0 } s ? s : null }; Get(r, h.Wage); Get(r, h.Income); Get(r, h.Jobless); Get(r, h.Staffed); Get(r, h.Bar); Hoods.Add(h); _hoodById[h.Id] = h; _nextHood = Math.Max(_nextHood, h.Id + 1); } foreach (var e in Net.Edges.Values) e.Hood = null; _hoodRoads = -1;
        foreach (var d in new[] { Income, Expense }) for (int n = r.ReadInt32(); n > 0; n--) { string k = r.ReadString(); d[k] = r.ReadDouble(); } for (int n = r.ReadInt32(); n > 0; n--) Props.Add(new Prop { What = (PropKind)r.ReadByte(), Type = r.ReadByte(), Tint = r.ReadByte(), Pos = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()), Turn = r.ReadSingle() }); ReadFriends(r); ReadFlow(r);
    }
    readonly List<string> _open = new();

    /// <summary>Puts loaded buildings and zones back and gets the simulation going again.</summary>
    internal void Resume(List<Building> blds, List<(Vector2 c, Zone z)> zones)
    {
        foreach (var b in blds) { Attach(b); bool planted = b.Planted; Register(b); b.Planted = planted; } foreach (var (p, z) in zones) if (Zones.CellAt(p) is { } cell) cell.Zone = z; Zones.Touch(new Rect2(0, 0, W.Size, W.Size)); ForgetTraffic(); if (_was != null) Traffic = _was; _was = null; GarbageLoad = _wasGarbage; var bars = Hoods.ToDictionary(h => h, h => (float[])h.Bar.Clone()); UpdateHoods(); Prepare(); Utilities(); for (int i = 0; i < 16; i++) { UpdateLand(); UpdateCrime(); } while (_mile < Milestones.Length && Population >= Milestones[_mile]) _mile++;
        Here.Apply(); Census(); Labour(); Enroll(); ComputeDemand(); foreach (var (h, b) in bars) b.CopyTo(h.Bar, 0); _wasBar.CopyTo(DemandBar, 0); GarbageLoad = _wasGarbage; foreach (string id in _open) Send(id); _open.Clear(); ClearUndo(); ServicesDirty = true;
    }
}