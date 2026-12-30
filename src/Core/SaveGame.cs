using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>Saved cities: one compressed file each in the user folder.</summary>
public static partial class SaveGame
{
    /// <summary>Cities saved by the first version (4) and by the second (5) still open. 6 knows lanes that are joined by hand, 7 has no lines that run by themselves, 8 has land bought by the tile, kinds of city centers and traffic that only passes through, 9 has crosswalks between junctions, 10 has the narrow highway and ramps that remember the merge lane they asked for, 11 has a clock that runs apart from the calendar, 13 has plots zoned for one building type, 14 has custom city centers, 15 may hold a building that 7.1 does not know, 16 seven more landmarks, 17 highways with five and six lanes.</summary>
    const int Version = 17, Oldest = 4; public static string Dir => ProjectSettings.GlobalizePath("user://saves");
    public readonly record struct Info(string File, string Name, int Pop, double Money, string Date, DateTime When);
    /* the same signs on every computer: a Mac would take names that Windows cannot open */ static string Safe(string n) { n = new string(n.Select(c => c < 32 || "<>:\"/\\|?*".Contains(c) ? '_' : c).ToArray()).TrimEnd('.', ' '); return n.Trim().Length == 0 ? "City" : n.Trim(); }

    static MemoryStream Pack(City c) => new(Bytes(c)); /* how it is written: SaveParts.cs */
    /// <summary>
    /// Adds tiles of land to a city. All its maps get their size when they are made, so the city is written down and read again into the larger square; what stands moves over
    /// when land comes in to the west or the north. Take the copy on the main thread, and make the city from it on any other. The tiles count from the corner of the square as it is now.
    /// </summary>
    public static Func<City> Grow(City c, IEnumerable<(int x, int z)> tiles) { var ms = Pack(c); var more = tiles.ToList(); return () => { ms.Position = 0; using var r = new BinaryReader(ms); return Read(r, Version, more); }; }
    /// <summary>The whole city in one piece, to hand to a player who joins; and the city from it.</summary>
    public static byte[] Bytes(City c) => Whole(Sheets(c)); /// <summary>For a guest who gets the host's traffic along with it: the tables a computer needs only to count for itself are empty, and take no room on the way.</summary>
    public static byte[] Lean(City c) { c.LeanFlow = true; try { return Bytes(c); } finally { c.LeanFlow = false; } } public static City FromStream(Stream s) { using var r = new BinaryReader(s); return Read(r, Version); } public static City FromBytes(byte[] b) { using var r = new BinaryReader(new MemoryStream(b)); return Read(r, Version); } public static int Format => Version;
    /// <summary>How far everything moves while a city is read into a larger square.</summary>
    internal static Vector2 Move;

    public const string Auto = " (autosave)"; static Task _last = Task.CompletedTask;
    static string PathOf(string name) => Path.Combine(Dir, Safe(name) + ".city");
    public static bool Same(string a, string b) => string.Equals(Safe(a), Safe(b), StringComparison.OrdinalIgnoreCase);
    /// <summary>Whether a saved city goes by this name already.</summary>
    public static bool Taken(string name) => File.Exists(PathOf(name)) || File.Exists(PathOf(name + Auto));
    /// <summary>The name itself, or with a number behind it when a saved city has it already.</summary>
    public static string NewName(string name) { if (!Taken(name)) return name; for (int i = 2; ; i++) if (!Taken($"{name} {i}")) return $"{name} {i}"; }
    /// <summary>Opens a city to play on. It goes by the name of its file, so saving it never lands on another one.</summary>
    public static City Open(string file) => Ready(file)();
    /// <summary>The same in two steps: the file is read at once, so it may be written over before the city is made from it.</summary>
    public static Func<City> Ready(string file) { var ms = new MemoryStream(File.ReadAllBytes(file)); return () => { ms.Position = 0; return Named(Load(ms), file); }; }
    static City Named(City c, string file) { string n = Path.GetFileNameWithoutExtension(file); if (n.EndsWith(Auto)) n = n[..^Auto.Length]; if (n.Trim().Length > 0 && !Same(n, c.Name)) c.Name = n; return c; }

    /// <summary>Takes a copy at once and writes it on another thread, after whatever is still being written.</summary>
    public static Task Save(City c, string name)
    {
        if (c.Guided) return Task.CompletedTask; /* the tutorial */ Directory.CreateDirectory(Dir); var parts = Sheets(c); var info = (c.Name, c.Population, c.Money, c.Date.ToString("MMM d, yyyy")); string path = PathOf(name); var before = _last;
        return _last = Task.Run(async () =>
        {
            try { await before; } catch (Exception) { /* told to whoever asked for that one */ }
            // Written next to the old file first, so a crash never costs the last good save.
            string tmp = path + ".new"; try { using (var f = File.Create(tmp)) { using (var h = new BinaryWriter(f, System.Text.Encoding.UTF8, true)) { h.Write("CITY"); h.Write(Version); h.Write(info.Name); h.Write(info.Population); h.Write(info.Money); h.Write(info.Item4); } using var z = new BrotliStream(f, CompressionLevel.Fastest); foreach (var x in parts) x.To(z); } File.Move(tmp, path, true); }
            catch (Exception) { try { File.Delete(tmp); } catch (Exception) { } throw; }
        });
    }

    public static List<Info> List()
    {
        var l = new List<Info>(); if (!Directory.Exists(Dir)) return l;
        foreach (string f in Directory.GetFiles(Dir, "*.city")) try { using var r = new BinaryReader(File.OpenRead(f)); if (r.ReadString() != "CITY" || r.ReadInt32() is < Oldest or > Version) continue; l.Add(new Info(f, r.ReadString(), r.ReadInt32(), r.ReadDouble(), r.ReadString(), File.GetLastWriteTime(f))); } catch (Exception) { /* broken, or somebody else holds it: not on the list, and no reason to lose the others */ }
        return l.OrderByDescending(x => x.When).ToList();
    }

    public static City Load(string file) { using var f = File.OpenRead(file); return Load(f); }
    static City Load(Stream f)
    {
        int v; using (var h = new BinaryReader(f, System.Text.Encoding.UTF8, true)) { if (h.ReadString() != "CITY" || (v = h.ReadInt32()) is < Oldest or > Version) throw new InvalidDataException("Not a city file"); h.ReadString(); h.ReadInt32(); h.ReadDouble(); h.ReadString(); }
        using var z = new BrotliStream(f, CompressionMode.Decompress); using var r = new BinaryReader(new BufferedStream(z, 1 << 16)); return Read(r, v);
    }

    static void Top(City c, BinaryWriter w)
    {
        w.Write((byte)W.Tiles); w.Write((short)W.TX); w.Write((short)W.TZ); foreach (bool b in W.Now.own) w.Write(b); foreach (float h in (c.Land ??= c.MakeLand()).Rim) w.Write((short)Math.Clamp(MathF.Round(h * 20), -32000, 32000));
        w.Write(c.Name); w.Write(c.Seed); w.Write(c.MapKindId); w.Write(c.Money); w.Write(c.Day); w.Write(c.Rating); w.Write(c.Planner.NameSeed); foreach (float t in c.Tax) w.Write(t); w.Write(c.Funding.Count); foreach (var (k, v) in c.Funding) { w.Write(k); w.Write(v); }
    }
    // Heights to the centimetre, each as the difference from the one before, which packs well. Tile by tile, only of the land the city owns.
    // The real San Diego is in the game already: of its land only what differs from that file is kept (since 14, so the file must never change).
    static void Land(City c, int t, BinaryWriter w) { int q = W.TileN; var buf = new byte[(q + 1) * 2]; var real = Real(c, W.TX + t % W.Tiles, W.TZ + t / W.Tiles, 14); for (int zz = 0; zz <= q; zz++) { int last = 0, at = (t / W.Tiles * q + zz) * W.HN + t % W.Tiles * q; for (int x = 0; x <= q; x++) { int v = (int)MathF.Round((c.Hf.H[at + x] + 100) * 100) - (real == null ? 0 : real[zz * (q + 1) + x]); short d = (short)(v - last); last = v; buf[x * 2] = (byte)d; buf[x * 2 + 1] = (byte)(d >> 8); } w.Write(buf); } }
    static void Woods(City c, BinaryWriter w) { w.Write(c.Trees.Chunks.Sum(ch => ch.Count(t => !City.IsStreetTree(t)))); foreach (var ch in c.Trees.Chunks) foreach (var t in ch) { if (City.IsStreetTree(t)) continue; w.Write(t.X); w.Write(t.Z); w.Write((Half)t.Height); w.Write((Half)t.Rot); w.Write(t.Kind); } }
    static void WriteNet(BinaryWriter w, RoadNetwork net)
    {
        var s = net.Take(); w.Write(s.NextNode); w.Write(s.NextEdge); w.Write(s.Nodes.Count); foreach (var (id, p, y, set, links) in s.Nodes) { w.Write(id); V(w, p); w.Write(y); w.Write(set); w.Write((ushort)links.Length); foreach (var k in links) { w.Write(k.From); w.Write(k.Lane); w.Write(k.To); w.Write(k.Into); } }
        w.Write(s.Edges.Count); foreach (var e in s.Edges) { w.Write(e.id); w.Write(e.a); w.Write(e.b); w.Write(e.kind); Way(w, e.c); w.Write(e.y.Length); for (int i = 0; i < e.y.Length; i++) { w.Write(e.y[i]); w.Write(e.br[i]); } w.Write(e.name); w.Write(e.opt); w.Write((byte)e.cross.Length); foreach (float x in e.cross) w.Write(x); }
    }
    /// <summary>The line of a road: 0 a straight, 1 an arc, as ever; since 17 also 2, a road that winds, with its pieces.</summary>
    static void Way(BinaryWriter w, in Curve2 c) { if (c.Links is { } l) { w.Write((byte)2); w.Write((ushort)l.P.Length); foreach (var p in l.P) Way(w, p); return; } w.Write(c.IsArc); if (c.IsArc) { V(w, c.C); w.Write(c.R); w.Write(c.A0); w.Write(c.Sweep); } else { V(w, c.A); V(w, c.B); } }
    static Curve2 Way(BinaryReader r, bool whole = true) { byte form = r.ReadByte(); if (form == 2 && whole) { var p = new Curve2[r.ReadUInt16()]; if (p.Length < 2) throw new InvalidDataException("odd road"); for (int i = 0; i < p.Length; i++) p[i] = Way(r, false); return Chain.Exact(p); } if (form != 0) { var o = V(r); return Curve2.Arc(o, r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); } var a = V(r); return Curve2.Line(a, V(r)); }
    static void RestParts(City c, List<Action<BinaryWriter>> parts)
    {
        var zoned = new Lazy<List<ZoneCell>>(() => c.Zones.Strips.Values.SelectMany(x => x).SelectMany(x => x.Cells).Where(x => x != null && x.Zone != Zone.None).ToList()); parts.Add(w => {
        w.Write(c.Buildings.Count); foreach (var b in c.Buildings.Values)
        {
            w.Write(b.Id); w.Write((byte)b.Spec.Look); w.Write(b.Spec.WidthCells); w.Write(b.Spec.DepthCells); w.Write(b.Spec.Stage); w.Write(b.Spec.Wealth); w.Write(b.Spec.Seed); w.Write((byte)b.Zone); w.Write((byte)b.Dev); w.Write((byte)b.State); w.Write(b.Civic != null); foreach (var g in b.Ground) V(w, g);
            w.Write(b.Y); w.Write(b.Capacity); w.Write(b.Homes); w.Write(b.Occupancy); w.Write(b.Progress); w.Write(b.Desirability); w.Write(b.Commute); w.Write(b.Education); w.Write(b.Unhappy); w.Write(b.Age); w.Write(b.Name ?? ""); w.Write(b.Planted); w.Write(b.Powered); w.Write(b.Watered);
        } });
        parts.Add(w => { var zones = zoned.Value; w.Write(zones.Count); foreach (var q in zones) { V(w, q.C); w.Write((byte)q.Zone); } });
        parts.Add(c.WriteExtra); parts.Add(c.WriteFlow); parts.Add(w => { w.Write(c.History.Count); foreach (var (d, p, j, m) in c.History) { w.Write(d); w.Write(p); w.Write(j); w.Write(m); } }); parts.Add(c.WriteNew); parts.Add(w => { WriteNet(w, c.Rail); /* since 13: plots asked for one type of building, in the order of the zones above */ var asked = zoned.Value.Select((q, i) => (i, q.Only)).Where(x => x.Only != 0).ToList(); w.Write(asked.Count); foreach (var (i, only) in asked) { w.Write(i); w.Write(only); } c.WriteSide(w); City.WriteAreas(w, c); City.WritePlaces(w, c); c.WriteWorks(w); c.WriteSigns(w); c.WriteTrouble(w); /* always last */ });

    }

    /// <summary>The land of one tile as the game has it, counted like the saved heights; null on maps that are not a real place. Tiles count from the corner of the first map.</summary>
    internal static int[] Real(City c, int tx, int tz, int ver)
    {
        if (ver < 14 || c.MapKindId != (int)MapKind.SanDiegoReal) return null; var y = new FarLand(0, MapKind.SanDiegoReal, new float[FarLand.Around]).Fresh(tx, tz); var o = new int[y.Length]; for (int i = 0; i < o.Length; i++) o[i] = (int)MathF.Round((y[i] + 100) * 100); return o;
    }

    static City Read(BinaryReader r, int ver, List<(int x, int z)> more = null)
    {
        var was = W.Now; try { return Read(r, ver, more, 2); } catch { W.Set(was.tiles, was.tx, was.tz, was.own); throw; } finally { Move = default; }
    }
    static City Read(BinaryReader r, int ver, List<(int x, int z)> more, int n0)
    {
        // which land it is, before anything that takes its size from it
        var since = System.Diagnostics.Stopwatch.StartNew(); int x0 = 0, z0 = 0, q = W.TileN; var own = new[] { true, true, true, true }; float[] rim = null; if (ver >= 8) { n0 = r.ReadByte(); x0 = r.ReadInt16(); z0 = r.ReadInt16(); own = new bool[n0 * n0]; for (int i = 0; i < own.Length; i++) own[i] = r.ReadBoolean(); rim = new float[FarLand.Around]; for (int i = 0; i < rim.Length; i++) rim[i] = r.ReadInt16() / 20f; }
        var frame = W.Frame(n0, x0, z0, own, more); int dx = x0 - frame.tx, dz = z0 - frame.tz; W.Set(frame.tiles, frame.tx, frame.tz, frame.own); Move = new Vector2(dx, dz) * W.Tile;
        var c = new City { Name = r.ReadString(), Seed = r.ReadInt32(), MapKindId = r.ReadInt32(), Money = r.ReadDouble(), Day = r.ReadDouble(), Rating = r.ReadSingle() }; c.Planner.NameSeed = r.ReadInt32(); for (int i = 0; i < c.Tax.Length; i++) c.Tax[i] = r.ReadSingle(); for (int n = r.ReadInt32(); n > 0; n--) { string k = r.ReadString(); c.Funding[k] = r.ReadSingle(); }
        if (ver < 8) for (int zz = 0; zz < W.HN; zz++) { var b = r.ReadBytes(W.HN * 2); int last = 0; for (int x = 0; x < W.HN; x++) { last += x == 0 ? b[0] | b[1] << 8 /* counted from 100 m below the sea, so never negative */ : (short)(b[x * 2] | b[x * 2 + 1] << 8); c.Hf.H[zz * W.HN + x] = last / 100f - 100; } }
        else { var keep = more == null && ver == Version && own.Count(x => x) >= KeepLand ? new LandReader() : null; for (int t = 0; t < own.Length; t++) if (own[t]) { keep?.Begin(); var real = Real(c, x0 + t % n0, z0 + t / n0, ver); for (int zz = 0; zz <= q; zz++) { var b = r.ReadBytes((q + 1) * 2); keep?.Row(b); int last = 0, at = ((t / n0 + dz) * q + zz) * W.HN + (t % n0 + dx) * q; for (int x = 0; x <= q; x++) { last += x == 0 && real == null ? b[0] | b[1] << 8 /* counted from 100 m below the sea, so never negative */ : (short)(b[x * 2] | b[x * 2 + 1] << 8); c.Hf.H[at + x] = (real == null ? last : last + real[zz * (q + 1) + x]) / 100f - 100; } } keep?.End((t / n0 + dz) * W.Tiles + t % n0 + dx, (x0 + t % n0, z0 + t / n0)); } keep?.Done(c); }
        since.Stop(); City.Timed?.Invoke("open land", since.Elapsed.TotalMilliseconds); since.Restart(); for (int n = r.ReadInt32(); n > 0; n--) c.Trees.Add(new TreeInst { X = r.ReadSingle() + Move.X, Z = r.ReadSingle() + Move.Y, Height = (float)r.ReadHalf(), Rot = (float)r.ReadHalf(), Kind = r.ReadByte() }, false);
        c.Land = new FarLand(c.Seed, (MapKind)c.MapKindId, rim ?? FarLand.Edge(c.Hf)); if (ver >= 8) { var kept = new bool[W.Tiles * W.Tiles]; var fresh = new bool[kept.Length]; for (int t = 0; t < own.Length; t++) if (own[t]) kept[(t / n0 + dz) * W.Tiles + t % n0 + dx] = true; for (int t = 0; t < fresh.Length; t++) fresh[t] = W.Now.own[t] && !kept[t]; c.Land.Fill(c.Hf, kept, fresh); for (int t = 0; t < fresh.Length; t++) if (fresh[t]) c.Land.Plant(c.Hf, c.Trees, t % W.Tiles, t / W.Tiles); }
        City.Timed?.Invoke("open trees", since.Elapsed.TotalMilliseconds); since.Restart(); var s = ReadNet(r, ver); c.Net.Restore(s); c.RailTheRings(c.Net.Nodes.Values); City.Timed?.Invoke("open roads", since.Elapsed.TotalMilliseconds); var blds = new List<Building>(); ReadRest(c, r, ver, blds); return c;
    }
    static float[] Marks(BinaryReader r) { int n = r.ReadByte(); if (n == 0) return Array.Empty<float>(); var a = new float[n]; for (int i = 0; i < n; i++) a[i] = r.ReadSingle(); return a; }
    static RoadNetwork.Snapshot ReadNet(BinaryReader r, int ver)
    {
        var s = new RoadNetwork.Snapshot { NextNode = r.ReadInt32(), NextEdge = r.ReadInt32() }; for (int n = r.ReadInt32(); n > 0; n--) { var at = (r.ReadInt32(), V(r), r.ReadSingle(), ver >= 5 ? r.ReadByte() : (byte)0); var links = new LaneLink[ver >= 6 ? r.ReadUInt16() : 0]; for (int i = 0; i < links.Length; i++) links[i] = new(r.ReadInt32(), r.ReadSByte(), r.ReadInt32(), r.ReadSByte()); s.Nodes.Add((at.Item1, at.Item2, at.Item3, at.Item4, links)); }
        for (int n = r.ReadInt32(); n > 0; n--) { int id = r.ReadInt32(), a = r.ReadInt32(), b = r.ReadInt32(); byte kind = r.ReadByte(); var cv = Way(r); int k = r.ReadInt32(); var y = new float[k]; var br = new bool[k]; for (int i = 0; i < k; i++) { y[i] = r.ReadSingle(); br[i] = r.ReadBoolean(); } s.Edges.Add((id, a, b, kind, cv, y, br, r.ReadString(), ver >= 7 ? r.ReadUInt16() : ver >= 5 ? r.ReadByte() : (ushort)0, ver >= 9 ? Marks(r) : Array.Empty<float>(), Array.Empty<RoadSign>() /* they come at the end, see City.ReadSigns */)); }
        return s;
    }
    /// <summary>Called on the reading thread as soon as the buildings of a city are known, long before the city is ready.</summary>
    public static Action<City, List<Building>> Met;
    static void ReadRest(City c, BinaryReader r, int ver, List<Building> blds)
    {
        for (int n = r.ReadInt32(); n > 0; n--)
        {
            var b = new Building { Id = r.ReadInt32(), Spec = new BuildingSpec((Look)r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadInt32()), Zone = (Zone)r.ReadByte(), Dev = (Dev)r.ReadByte(), State = (BuildState)r.ReadByte() }; if (r.ReadBoolean()) b.Civic = CivicDef.Of(b.Spec.Look); var q = new Vector2[4]; for (int i = 0; i < 4; i++) q[i] = V(r); b.SetGround(q);
            b.Y = r.ReadSingle(); b.Capacity = r.ReadInt32(); b.Homes = r.ReadInt32(); b.Occupancy = r.ReadSingle(); b.Progress = r.ReadSingle(); b.Desirability = r.ReadSingle(); b.Commute = r.ReadSingle(); b.Education = r.ReadSingle(); b.Unhappy = r.ReadSingle(); b.Age = r.ReadSingle(); b.Name = r.ReadString() is { Length: > 0 } nm ? nm : null; b.Planted = r.ReadBoolean(); b.Powered = r.ReadBoolean(); b.Watered = r.ReadBoolean(); blds.Add(b);
        }
        Met?.Invoke(c, blds); var zones = new List<(Vector2, Zone, byte)>(); for (int n = r.ReadInt32(); n > 0; n--) zones.Add((V(r), (Zone)r.ReadByte(), 0)); c.ReadExtra(r, blds, ver); for (int n = r.ReadInt32(); n > 0; n--) c.History.Add((r.ReadDouble(), r.ReadInt32(), r.ReadInt32(), r.ReadDouble())); if (ver >= 5) { c.ReadNew(r, blds, ver); c.Rail.Restore(ReadNet(r, ver)); c.IntoTunnels(blds); } else c.ReadOld(blds); if (ver >= 13) for (int n = r.ReadInt32(); n > 0; n--) { int i = r.ReadInt32(); byte only = r.ReadByte(); if (i >= 0 && i < zones.Count && only <= (int)Look.Count) zones[i] = (zones[i].Item1, zones[i].Item2, only); } if (ver >= 14) { c.ReadSide(r); City.ReadAreas(r, c); City.ReadPlaces(r, c); } if (ver >= 17) { c.ReadWorks(r); c.ReadSigns(r); } c.FitGround(); c.Resume(blds, zones); if (ver < 7) { c.TakeOverAutomatic(); c.RenameHoods(); } c.ReadTrouble(r, ver);
    }
    static void V(BinaryWriter w, Vector2 v) { w.Write(v.X); w.Write(v.Y); } static Vector2 V(BinaryReader r) => new(r.ReadSingle() + Move.X, r.ReadSingle() + Move.Y);
}

public sealed partial class City
{
    static void Put(BinaryWriter w, float[] a) => w.Write(System.Runtime.InteropServices.MemoryMarshal.AsBytes(a.AsSpan())); static void Get(BinaryReader r, float[] a) { for (int i = 0; i < a.Length; i++) { float v = r.ReadSingle(); a[i] = float.IsNaN(v) ? 0 : v; /* until 7.3 queues of a very big city could be no number at all, and a save kept that */ } }
    /// <summary>People, work, money and story: everything that is not on the map.</summary>
    internal void WriteExtra(BinaryWriter w)
    {
        w.Write((byte)Level); w.Write(Free); w.Write(Over); w.Write(RedMonths); w.Write(Missed); w.Write(Prime); w.Write(Bonds.Count); foreach (var b in Bonds) { w.Write(b.Name); w.Write(b.Left); w.Write(b.Payment); w.Write(b.Rate); w.Write(b.Wait); }
        Put(w, Ages); w.Write(Participation); Put(w, Wage); w.Write(WageAvg); Put(w, Staffed); w.Write(Region); w.Write(Shock); w.Write(_drift); w.Write(_popBefore); w.Write(Aid); w.Write(AidMonths); w.Write(TaxHoliday); w.Write(StrikeMonths); w.Write(PipeMonths); w.Write(SchoolStaff); w.Write(MatchBy); w.Write(OldCare);
        w.Write(BuilderFees); w.Write(LastBuilderFees); w.Write(BuilderFeesEver); w.Write(ChapterNo); w.Write(ChapterDay); w.Write(ChapterTries); w.Write(GoodMonths); w.Write(NextEvent); w.Write(Desk.Count); foreach (var l in Desk) w.Write(l.Id); w.Write(_used.Count); foreach (string s in _used) w.Write(s);
        foreach (var b in Buildings.Values) { w.Write((byte)((b.Fixed ? 1 : 0) | (b.Gift ? 2 : 0) | (b.Base ? 4 : 0))); Put(w, b.Schooled); Put(w, b.Taught); } w.Write(Net.Edges.Count); foreach (var e in Net.Edges.Values) { w.Write(e.Id); w.Write(e.Wear); w.Write(e.PaidHomes); w.Write(e.PaidJobs); w.Write(e.PaidFront); w.Write(e.Hood?.Id ?? 0); } w.Write(Hoods.Count); foreach (var h in Hoods) { w.Write(h.Id); w.Write(h.Name ?? ""); Put(w, h.Wage); Put(w, h.Income); Put(w, h.Jobless); Put(w, h.Staffed); Put(w, h.Bar); }
        foreach (var d in new[] { Income, Expense }) { w.Write(d.Count); foreach (var (k, v) in d) { w.Write(k); w.Write(v); } } w.Write(Props.Count); foreach (var q in Props) { w.Write((byte)q.What); w.Write(q.Type); w.Write(q.Tint); w.Write(q.Pos.X); w.Write(q.Pos.Y); w.Write(q.Pos.Z); w.Write(q.Turn); } WriteFriends(w);
    }

    /// <summary>Traffic, pollution and demand as they stand. Without them a loaded city would breathe clean air on empty roads for a week and boom.</summary>
    internal bool LeanFlow;
    internal void WriteFlow(BinaryWriter w)
    {
        w.Write(Net.Edges.Count); foreach (var e in Net.Edges.Values) { w.Write(e.Id); Put(w, e.Cars); Put(w, e.Trucks); Put(w, e.Walkers); Put(w, e.Time); w.Write(e.BusRiders); w.Write(e.CommuteMin); w.Write(e.FreightMin); w.Write(e.Customers); w.Write(e.Jobless); w.Write(e.JobsNear); }
        Put(w, DemandBar); w.Write(GarbageLoad); lock (_balance) foreach (var d in new[] { _balance, _fill }) { w.Write(d.Count); foreach (var (k, v) in d) { w.Write(k); w.Write(v); } }
        var t = Traffic; w.Write(t.Wave != null && t.HoodTime != null); if (t.Wave == null || t.HoodTime == null) return; w.Write(t.EdgeId.Length); foreach (int id in t.EdgeId) w.Write(id); foreach (var c in t.Wave) foreach (var b in c) if (LeanFlow) w.Write(new byte[b.Length * 4]); else Put(w, b);
        w.Write(t.HoodAt.Count); foreach (var (k, v) in t.HoodAt) { w.Write(k); w.Write(v); } Put(w, t.HoodTime); Put(w, t.HoodExit); w.Write(t.JoblessAvg); w.Write(t.AvgCommuteMin); w.Write(t.WalkShare); w.Write(t.BusShare); w.Write(t.CarShare);
    }
    TrafficResult _was; readonly float[] _wasBar = new float[(int)Dev.Count]; float _wasGarbage;
    void ReadFlow(BinaryReader r, int ver)
    {
        var skip = new float[2]; for (int n = r.ReadInt32(); n > 0; n--) { Net.Edges.TryGetValue(r.ReadInt32(), out var e); Get(r, e?.Cars ?? skip); Get(r, e?.Trucks ?? skip); Get(r, e?.Walkers ?? skip); Get(r, e?.Time ?? skip); float a = r.ReadSingle(), b = r.ReadSingle(), c = r.ReadSingle(), d = r.ReadSingle(), f = r.ReadSingle(), g = r.ReadSingle(); if (e != null) { e.BusRiders = a; e.CommuteMin = b; e.FreightMin = c; e.Customers = d; e.Jobless = f; e.JobsNear = g; } }
        Get(r, _wasBar); _wasGarbage = r.ReadSingle(); foreach (var d in new[] { _balance, _fill }) for (int n = r.ReadInt32(); n > 0; n--) { int k = r.ReadInt32(); d[k] = r.ReadSingle(); }
        if (!r.ReadBoolean()) return; int m = r.ReadInt32(); var t = new TrafficResult { EdgeId = new int[m], Wave = new float[6][][], NodeId = Array.Empty<int>() }; for (int i = 0; i < m; i++) t.EdgeId[i] = r.ReadInt32(); for (int c = 0; c < 6; c++) { t.Wave[c] = new float[Waves][]; for (int b = 0; b < Waves; b++) t.Wave[c][b] = new float[m]; }
        if (ver >= 5) foreach (var c in t.Wave) foreach (var b in c) Get(r, b);
        // The first version kept one number for each direction. About half of it goes to work or comes home.
        else for (int b = 0; b < Waves; b++) for (int w = 0; w < 2; w++) { var x = new float[m]; Get(r, x); for (int i = 0; i < m; i++) { t.Wave[w][b][i] = t.Wave[2 + w][b][i] = x[i] * 0.25f; t.Wave[4 + w][b][i] = x[i] * 0.5f; } }
        for (int i = 0; i < m; i++) if (Net.Edges.TryGetValue(t.EdgeId[i], out var e)) for (int c = 0; c < 6; c++) { e.Why[c] = 0; for (int b = 0; b < Waves; b++) e.Why[c] += t.Wave[c][b][i]; }
        int h = r.ReadInt32(); for (int i = 0; i < h; i++) { int k = r.ReadInt32(); t.HoodAt[k] = r.ReadInt32(); } Get(r, t.HoodTime = new float[h * h]); Get(r, t.HoodExit = new float[h]); t.JoblessAvg = r.ReadSingle(); t.AvgCommuteMin = r.ReadSingle(); t.WalkShare = r.ReadSingle(); t.BusShare = r.ReadSingle(); t.CarShare = r.ReadSingle(); _was = t; foreach (var x in Hoods) if (t.HoodAt.TryGetValue(x.Id, out int hi)) x.Exit = t.HoodExit[hi];
    }
    internal void ReadExtra(BinaryReader r, List<Building> blds, int ver)
    {
        Level = (Difficulty)r.ReadByte(); Free = r.ReadBoolean(); Over = r.ReadBoolean(); RedMonths = r.ReadInt32(); Missed = r.ReadInt32(); Prime = r.ReadSingle(); for (int n = r.ReadInt32(); n > 0; n--) Bonds.Add(new Bond { Name = r.ReadString(), Left = r.ReadDouble(), Payment = r.ReadDouble(), Rate = r.ReadSingle(), Wait = r.ReadInt32() });
        Get(r, Ages); Participation = r.ReadSingle(); Get(r, Wage); WageAvg = r.ReadSingle(); Get(r, Staffed); Region = r.ReadSingle(); Shock = r.ReadSingle(); _drift = r.ReadSingle(); _popBefore = r.ReadInt32(); Aid = r.ReadDouble(); AidMonths = r.ReadInt32(); TaxHoliday = r.ReadInt32(); StrikeMonths = r.ReadInt32(); PipeMonths = r.ReadInt32(); SchoolStaff = r.ReadSingle(); if (ver >= 17) { MatchBy = r.ReadDouble(); OldCare = r.ReadBoolean(); } else OldCare = true;
        BuilderFees = r.ReadDouble(); LastBuilderFees = r.ReadDouble(); BuilderFeesEver = r.ReadDouble(); ChapterNo = r.ReadInt32(); ChapterDay = r.ReadDouble(); ChapterTries = r.ReadInt32(); GoodMonths = r.ReadInt32(); NextEvent = r.ReadDouble(); for (int n = r.ReadInt32(); n > 0; n--) _open.Add(r.ReadString()); for (int n = r.ReadInt32(); n > 0; n--) _used.Add(r.ReadString());
        foreach (var b in blds) { byte f = r.ReadByte(); b.Fixed = (f & 1) > 0; b.Gift = (f & 2) > 0; b.Base = (f & 4) > 0; Get(r, b.Schooled); Get(r, b.Taught); } for (int n = r.ReadInt32(); n > 0; n--) { int id = r.ReadInt32(); float x = r.ReadSingle(), ph = r.ReadSingle(), pj = r.ReadSingle(), pf = r.ReadSingle(); _hoodMemo[id] = r.ReadInt32(); if (Net.Edges.TryGetValue(id, out var e)) { e.Wear = x; e.PaidHomes = ph; e.PaidJobs = pj; e.PaidFront = pf; } } Hoods.Clear(); _hoodById.Clear(); for (int n = r.ReadInt32(); n > 0; n--) { var h = new Hood { Id = r.ReadInt32(), Name = r.ReadString() is { Length: > 0 } s ? s : null }; Get(r, h.Wage); Get(r, h.Income); Get(r, h.Jobless); Get(r, h.Staffed); Get(r, h.Bar); Hoods.Add(h); _hoodById[h.Id] = h; _nextHood = Math.Max(_nextHood, h.Id + 1); } foreach (var e in Net.Edges.Values) e.Hood = null; _hoodRoads = -1;
        foreach (var d in new[] { Income, Expense }) for (int n = r.ReadInt32(); n > 0; n--) { string k = r.ReadString(); d[k] = r.ReadDouble(); } for (int n = r.ReadInt32(); n > 0; n--) Props.Add(new Prop { What = (PropKind)r.ReadByte(), Type = r.ReadByte(), Tint = r.ReadByte(), Pos = new Vector3(r.ReadSingle() + SaveGame.Move.X, r.ReadSingle(), r.ReadSingle() + SaveGame.Move.Y), Turn = r.ReadSingle() }); ReadFriends(r); ReadFlow(r, ver);
    }
    /// <summary>What version 2 of the game added: levels, damage, ages by five years, centers, fires, and how the queues stand.</summary>
    internal void WriteNew(BinaryWriter w)
    {
        foreach (var b in Buildings.Values) { w.Write(b.Level); w.Write(b.Stage0); w.Write(b.Growth); w.Write(b.Burnt); } Put(w, Cohort); w.Write(Born); w.Write(Died); w.Write(Centers.Count); foreach (var c in Centers) { w.Write(c.P.X); w.Write(c.P.Y); w.Write(c.R); w.Write((byte)c.Kind); w.Write(c.Ring); CenterForm.Put(w, c.Form); } w.Write(ThroughShare);
        w.Write(Net.Edges.Count); foreach (var e in Net.Edges.Values) { w.Write(e.Id); Put(w, e.Queue); Put(w, e.Fill); Put(w, e.Inflow); Put(w, e.Blocked); w.Write(e.ParkDay); w.Write(e.ParkNight); w.Write(e.ParkSearch); } w.Write(Net.Nodes.Count); foreach (var n in Net.Nodes.Values) { w.Write(n.Id); w.Write(n.Green); w.Write(n.Turn.Length); Put(w, n.Turn); } w.Write(_beat); w.Write(Clock); WriteLines(w); WriteState(w);
    }
    /// <summary>Everything that moves slowly and would otherwise start over: needs, habits, crowding, signal timing, crashes.</summary>
    void WriteState(BinaryWriter w)
    {
        w.Write(_shapedAt); w.Write(CrashesYear); w.Write(Hoods.Count); foreach (var h in Hoods) { w.Write(h.Id); w.Write(h.Need.Length); Put(w, h.Need); Put(w, h.Seen); foreach (float x in new[] { h.Rides, h.OnFoot, h.Riding, h.Driving, h.CarsAHome, h.WithoutCar, h.RideMin, h.DriveMin, h.SearchMin }) w.Write(x); w.Write(h.Born); }
        w.Write(Net.Nodes.Count); foreach (var n in Net.Nodes.Values) { w.Write(n.Id); w.Write(n.Cycle); w.Write(n.Left0); w.Write(n.Left1); w.Write(n.Offset); w.Write(n.Hot); } w.Write(_crashed.Count); foreach (var e in _crashed) { w.Write(e.Id); w.Write(e.Crash); } w.Write(_crowd.Count); foreach (var (k, v) in _crowd) { w.Write(k); w.Write(v); }
    }
    void ReadState(BinaryReader r)
    {
        _shapedAt = r.ReadDouble(); CrashesYear = r.ReadSingle(); for (int n = r.ReadInt32(); n > 0; n--) { var h = HoodById(r.ReadInt32()) ?? new Hood(); int k = r.ReadInt32(); for (int i = 0; i < k * 2; i++) { float x = r.ReadSingle(); if (i % k < h.Need.Length) (i < k ? h.Need : h.Seen)[i % k] = x; } h.Rides = r.ReadSingle(); h.OnFoot = r.ReadSingle(); h.Riding = r.ReadSingle(); h.Driving = r.ReadSingle(); h.CarsAHome = r.ReadSingle(); h.WithoutCar = r.ReadSingle(); h.RideMin = r.ReadSingle(); h.DriveMin = r.ReadSingle(); h.SearchMin = r.ReadSingle(); h.Born = r.ReadDouble(); }
        for (int n = r.ReadInt32(); n > 0; n--) { var x = Net.Nodes.GetValueOrDefault(r.ReadInt32()) ?? new RoadNode(); x.Cycle = r.ReadSingle(); x.Left0 = r.ReadSingle(); x.Left1 = r.ReadSingle(); x.Offset = r.ReadSingle(); x.Hot = r.ReadInt32(); } for (int n = r.ReadInt32(); n > 0; n--) { int id = r.ReadInt32(); float t = r.ReadSingle(); if (Net.Edges.TryGetValue(id, out var e)) { e.Crash = t; _crashed.Add(e); } } for (int n = r.ReadInt32(); n > 0; n--) { int id = r.ReadInt32(); _crowd[id] = r.ReadSingle(); }
    }
    internal void ReadNew(BinaryReader r, List<Building> blds, int ver)
    {
        foreach (var b in blds) { b.Level = r.ReadByte(); b.Stage0 = r.ReadByte(); b.Growth = r.ReadSingle(); b.Burnt = r.ReadSingle(); } Get(r, Cohort); Born = r.ReadSingle(); Died = r.ReadSingle(); for (int n = r.ReadInt32(); n > 0; n--) Centers.Add(new(new Vector2(r.ReadSingle(), r.ReadSingle()) + SaveGame.Move, r.ReadSingle(), ver >= 8 ? (CenterKind)r.ReadByte() : CenterKind.Downtown, ver >= 12 ? Math.Clamp(r.ReadSingle(), City.RingMin, City.RingMax) : City.Ring, ver >= 14 ? CenterForm.Get(r) : null)); if (ver >= 8) ThroughShare = r.ReadSingle();
        var skip = new RoadEdge(); for (int n = r.ReadInt32(); n > 0; n--) { var e = Net.Edges.GetValueOrDefault(r.ReadInt32()) ?? skip; Get(r, e.Queue); Get(r, e.Fill); Get(r, e.Inflow); Get(r, e.Blocked); e.ParkDay = r.ReadSingle(); e.ParkNight = r.ReadSingle(); e.ParkSearch = r.ReadSingle(); } for (int n = r.ReadInt32(); n > 0; n--) { var x = Net.Nodes.GetValueOrDefault(r.ReadInt32()); float g = r.ReadSingle(); var t = new float[r.ReadInt32()]; Get(r, t); if (x != null) { x.Green = x.GreenWant = g; if (!SignalPhase.Real(new(x.Cycle, g, x.Left0, x.Left1)) || !float.IsFinite(x.Offset)) { x.Cycle = 40; x.Green = x.GreenWant = 0.5f; x.Left0 = x.Left1 = x.Offset = 0; if (x.Control == NodeControl.Signals) City.BadRounds++; } if (t.Length == x.Legs.Length * x.Legs.Length) x.Turn = t; } } _beat = r.ReadInt32(); Clock = ver >= 11 ? r.ReadDouble() : (Date.Year * 12 + Date.Month) * 24 + PlanHour; ReadLines(r); ReadState(r); if (ver < 17) ArmsInOrder(); ReadAges();
    }
    /// <summary>Until 7.3 an arm that comes in from due west could count as the first or as the last of its junction. What such a city remembers by the number of the arm (turns, and the signals by which road comes first) goes to the arm it was counted for.</summary>
    void ArmsInOrder()
    {
        static float Old(RoadNode n, Leg l) { float s = Math.Min(20, l.E.Length * 0.5f); var d = l.Dir(0); return MathF.Atan2(d.Y, d.X) + 0.05f * MathF.Atan2((l.At(s) - n.P).Dot(l.Right(0)), s); }
        foreach (var n in Net.Nodes.Values)
        {
            int k = n.Legs.Length; if (k < 3) continue; var was = Enumerable.Range(0, k).OrderBy(i => Old(n, n.Legs[i])).ToArray(); bool same = true; for (int i = 0; i < k; i++) same &= was[i] == i; if (same) continue;
            if (n.Turn.Length == k * k) { var t = new float[k * k]; for (int i = 0; i < k; i++) for (int j = 0; j < k; j++) t[was[i] * k + was[j]] = n.Turn[i * k + j]; n.Turn = t; }
            int main = was[0]; foreach (int i in was) if (n.Legs[i].E.T.Rank > n.Legs[main].E.T.Rank) main = i; if (n.Control != NodeControl.Signals || SignalPhase.Group(n, main) == 0) continue;
            float at = SignalPhase.Start(n, 0); n.Green = n.GreenWant = 1 - n.Green; (n.Left0, n.Left1) = (n.Left1, n.Left0); if (n.Cycle > 0) n.Offset = Mathf.PosMod(n.Offset + SignalPhase.Start(n, 1) - at, n.Cycle);
        }
    }
    /// <summary>A city from the first version: people keep their ages, and what has stood for a while counts as well kept.</summary>
    internal void ReadOld(List<Building> blds) { foreach (var h in Hoods) h.Name = null; /* named again by what they have become */ Spread5(Ages).CopyTo(Cohort, 0); foreach (var b in blds) { b.Stage0 = b.Spec.Stage; b.Level = (byte)(b.Age > 200 && b.Desirability > 0.55f ? 3 : b.Age > 60 && b.Desirability > 0.45f ? 2 : 1); } NextEvent = Math.Min(NextEvent, Day + 90); }

    /// <summary>
    /// Cities from before the subway have a line on columns in its place: same numbers in the file, but its track lies above the ground.
    /// It goes down to where tunnels run, its stations become entrances on the same street front, and everything still joins up.
    /// </summary>
    internal void IntoTunnels(List<Building> blds)
    {
        static string New(string s) => s == null ? null : s.Replace("monorail", "subway").Replace("Monorail", "Subway"); var (w, d) = BuildingFactory.CivicSize(Look.SubwayStation); var stations = blds.Where(b => b.Look == Look.SubwayStation && b.Civic != null).ToList();
        foreach (var b in stations)
        {
            b.Name = New(b.Name); if (b.Spec.WidthCells == w && b.Spec.DepthCells == d) continue; var g = b.Ground; var mid = (g[0] + g[1]) / 2; var side = (g[1] - g[0]).Normalized() * (w * W.Cell / 2); var back = (g[3] - g[0]).Normalized() * (d * W.Cell);
            b.Spec = b.Spec with { WidthCells = (byte)w, DepthCells = (byte)d }; b.Capacity = b.Civic.Jobs; b.SetGround(new[] { mid - side, mid + side, mid + side + back, mid - side + back });
        }
        foreach (var l in MyLines) if (l.Kind == TransitKind.Subway) l.Name = New(l.Name);
        var all = Rail.Edges.Values.Where(e => e.T.IsSubway).ToList(); double over = 0; foreach (var e in all) for (int i = 0; i < e.Y.Length; i++) { var p = e.C.At(e.Length * i / (e.Y.Length - 1)); over += (e.Y[i] - Hf.Sample(p.X, p.Y)) * e.Length / e.Y.Length; } if (over <= 0) return;
        foreach (var e in all) { e.Name = New(e.Name); Array.Fill(e.Bridge, false); for (int i = 0; i < e.Y.Length; i++) { float s = e.Length * i / (e.Y.Length - 1); e.Y[i] = RailPlanner.Lowest(e.C.At(s), e.C.Dir(s)) - RoadPlanner.Deep; } }
        // Platforms are level, nothing is steeper than a tunnel may be, and the ends that meet are as deep as each other. Every step only digs deeper, so it settles.
        var level = new List<(RoadEdge e, int a, int b)>(); foreach (var b in stations) if (Rail.Nearest(TrackPoint(b), 12, out float s, e => e.T.IsSubway) is { } t) { float step = t.Length / (t.Y.Length - 1); level.Add((t, Math.Max(0, (int)((s - Platform) / step)), Math.Min(t.Y.Length - 1, (int)MathF.Ceiling((s + Platform) / step)))); }
        for (int pass = 0; pass < 60; pass++)
        {
            bool moved = false; void Down(RoadEdge e, int i, float y) { if (y < e.Y[i] - 0.001f) { e.Y[i] = y; moved = true; } }
            foreach (var (e, a, b) in level) { float m = 1e9f; for (int i = a; i <= b; i++) m = Math.Min(m, e.Y[i]); for (int i = a; i <= b; i++) Down(e, i, m); }
            foreach (var e in all) { float lim = e.T.MaxGrade * 0.9f * e.Length / (e.Y.Length - 1); for (int i = 1; i < e.Y.Length; i++) Down(e, i, e.Y[i - 1] + lim); for (int i = e.Y.Length - 2; i >= 0; i--) Down(e, i, e.Y[i + 1] + lim); }
            foreach (var n in Rail.Nodes.Values) { if (n.Edges.Count == 0 || !n.Edges[0].T.IsSubway) continue; float m = n.Edges.Min(e => e.A == n ? e.Y[0] : e.Y[^1]); n.Y = m; foreach (var e in n.Edges) Down(e, e.A == n ? 0 : e.Y.Length - 1, m); } if (!moved) break;
        }
        RailVersion++;
    }

    readonly List<string> _open = new();

    /// <summary>Lots from before the game knew better may lie across the outer lane of a bend, or across the curve that joins two streets at a corner. They move back to the pavement; where that takes a lot of ground the building gets a little smaller.</summary>
    void OffTheBend(Building b)
    {
        if (b.Civic != null || b.Fixed || b.Edge is not { } e || e.C.Links != null /* no city from back then has roads that wind; a knitted one keeps its lots where they are */ || !StandsBack(b, e, out var q, out var spec)) return; b.Spec = spec; StoodBack++; b.SetGround(q); Attach(b); if (b.Edge == null) { b.Edge = e; b.EdgeS = e.C.Closest(b.FrontMid, out _); }
    }
    /// <summary>For each building as it stands now whether a road runs through it, looked up side by side. Changes nothing.</summary>
    (Vector2[] ground, float y, BuildingSpec spec, bool cut)[] CutThrough(List<Building> blds)
    {
        var o = new (Vector2[], float, BuildingSpec, bool)[blds.Count]; System.Threading.Tasks.Parallel.For(0, o.Length, i => { var b = blds[i]; o[i] = (b.Ground, b.Y, b.Spec, b.Civic == null && !b.Fixed && (Pierces(b) || RoadThrough(b.Ground, b.Y, true))); }); return o;
    }
    /// <summary>Lots that lost their street in an older version. Now that all of them stand again, each looks further for one and moves up to it; what still has none could never be lived in, so it goes.</summary>
    void Streetless(List<Building> blds)
    {
        foreach (var b in blds) { if (b.Edge != null || !Buildings.ContainsKey(b.Id)) continue; AttachNear(b); if (b.Edge != null) { MoveUp(b, null); continue; } ByPlots(b); if (b.Edge == null && b.Civic == null && !b.Fixed) { Unregister(b); Evicted++; } }
    }
    /// <summary>Puts loaded buildings and zones back and gets the simulation going again.</summary>
    internal void Resume(List<Building> blds, List<(Vector2 c, Zone z, byte only)> zones)
    {
        long since = System.Diagnostics.Stopwatch.GetTimestamp(); void Took(string what) { long now = System.Diagnostics.Stopwatch.GetTimestamp(); Timed?.Invoke("open " + what, System.Diagnostics.Stopwatch.GetElapsedTime(since, now).TotalMilliseconds); since = now; } _opening = true; foreach (var b in blds) Attach(b); EaseOld(blds); Took("attach"); var cut = CutThrough(blds); int at = 0; foreach (var b in blds) { int k = at++; Attach(b); OffTheBend(b); if (b.Civic == null && !b.Fixed && (b.Ground == cut[k].ground && b.Y == cut[k].y && b.Spec.Equals(cut[k].spec) ? cut[k].cut : Pierces(b) || RoadThrough(b.Ground, b.Y, true))) { Evicted++; continue; } /* grew through a road or across a ramp before the game knew better */ bool planted = b.Planted; Register(b); b.Planted = planted; } _opening = false; Took("buildings"); Streetless(blds); Took("streetless"); Zones.Zoned(zones); Zones.Touch(new Rect2(0, 0, W.Size, W.Size)); Took("zones"); RefitAll(); Took("refit"); foreach (var n in Net.Nodes.Values) UnderCurve(n, null); Took("under curves"); UnderLots(new Rect2I(0, 0, W.HN, W.HN)); Took("under lots"); ForgetTraffic(); if (_was != null) Traffic = _was; _was = null; GarbageLoad = _wasGarbage; var bars = Hoods.ToDictionary(h => h, h => (float[])h.Bar.Clone()); UpdateHoods(); Took("hoods"); Prepare(); Utilities(); Took("maps"); for (int i = 0; i < 16; i++) { UpdateLand(); UpdateCrime(); } Took("land and crime"); while (_mile < Milestones.Length && Population >= Milestones[_mile]) _mile++;
        Here.Apply(); Census(); HoodCensus(); Labour(); Enroll(); ComputeDemand(); foreach (var (h, b) in bars) b.CopyTo(h.Bar, 0); _wasBar.CopyTo(DemandBar, 0); GarbageLoad = _wasGarbage; foreach (string id in _open) Send(id); _open.Clear(); ClearUndo(); ServicesDirty = true; Took("the rest");
    }
}