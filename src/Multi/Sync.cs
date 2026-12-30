using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>What a piece of the city is, for keeping the cities of several players the same.</summary>
public enum Shard : byte { Height, Node, Edge, RailNode, RailEdge, Lot, Life, Zones, Trees, Line, Sect, /* the exact plots along a street, only sent when a square stays different after it was put right */ Plots }
/// <summary>Everything that lies in no place. The first ones a player may change, the ones from Vital on only the host sends.</summary>
public enum Sect { Rules, Time, Tax, Funding, Bonds, Centers, Props, Friends, Areas, Vital = 20, Books, Hoods, HoodMap, Demand, History, Desk, Fires, Crashes, Wear, Queues, Press, Trouble }
public readonly record struct ShardKey(Shard K, int Id)
{
    /// <summary>One of 4096 drawers, the same on every computer.</summary>
    public int Drawer { get { if (K is Shard.Height or Shard.Zones or Shard.Trees) return Id & 4095; uint h = ((uint)Id * 2654435761u) ^ ((uint)K + 1) * 40503u; h ^= h >> 15; h *= 2246822519u; h ^= h >> 13; return (int)(h & 4095); } }
}

public sealed partial class City
{
    /// <summary>Somebody else's computer runs this city: only what its changes bring in happens here, and what this player does goes there.</summary>
    public bool Guest; /// <summary>Several players are in this city, so Ctrl+Z takes back only what this player did.</summary>
    public bool Shared; /// <summary>The other players' computers count the traffic themselves instead of getting it from the host. Set by the host in dev mode.</summary>
    public bool GuestsCount; /// <summary>Hands something only the host can do over to it. Null for whoever runs the city.</summary>
    public Action<Wish, string, double> Ask;
    public enum Wish : byte { Answer, Month, Hour, Fire, Crash, Reshape, Count, Repave, SetHour, Finish, Level, Land, Wear, Trouble }
    bool Wishes(Wish w, string s = "", double x = 0) { if (!Guest) return false; Ask?.Invoke(w, s, x); return true; }
    /// <summary>The host does what another player asked for.</summary>
    public void Grant(Wish w, string s, double x)
    {
        int id = (int)Math.Clamp(x, int.MinValue, int.MaxValue); switch (w)
        {
            case Wish.Trouble: GrantTrouble(s); break; case Wish.Answer: if (Desk.Find(l => l.Id == s) is { } let) Answer(let, Math.Clamp(id, 0, Math.Max(0, let.Choices.Count - 1))); break; case Wish.Repave: Resurface(Math.Clamp(x, 0, 1e15)); break;
            case Wish.Month: if (Free) DevMonth(); break; case Wish.Hour: if (Free) DevHour(); break; case Wish.SetHour: if (Free) SetHour(Math.Clamp(x, 0, 24)); break; case Wish.Reshape: if (Free) DevReshape(); break; case Wish.Count: if (Free) StartTraffic(); break; case Wish.Finish: if (Free) FinishAll(); break; case Wish.Wear: if (Free) DevWear(x > 0 ? 0.9f : 0); break;
            case Wish.Fire: if (Free && Buildings.TryGetValue(id, out var b)) Ignite(b); break; case Wish.Crash: if (Free && Net.Edges.TryGetValue(id, out var e)) DevCrash(e); break; case Wish.Level: if (Free && Buildings.TryGetValue(id, out var h)) DevLevel(h, s == "-" ? -1 : 1); break;
        }
    }

    // ------------------------------------------------------------ a guest's beat

    /// <summary>A guest's city moves by the host's clock. Between two messages it runs on by itself, a beat only comes from the host.</summary>
    void GuestTick(float dt)
    {
        if (!Paused) { float part = Math.Min(dt, 0.25f) / MonthSeconds[Math.Clamp(Speed, 1, Fastest) - 1]; double hours = part * 24.0; Clock += hours / LongDay; Clocked("queues", () => Flowing(hours, hours / LongDay)); _acc = Math.Min(0.999f, _acc + part * DaysNow * Beats); }
        if (_jobs.Count > 0) { var j = _jobs.Dequeue(); Clocked(j.Method.Name, j); }
    }
    /// <summary>What the host's beat means here: the maps a player can look at are worked out on the spot, everything else has come in already.</summary>
    void GuestBeat(int beats)
    {
        int b = _beat; _grown.Clear(); foreach (var x in Buildings.Values) { x.Age += (float)beats / Beats; if (x.Civic == null && !x.Base) _grown.Add(x); } if (_jobs.Count > 12) return; bool date = Day == Math.Floor(Day); int month = Date.Month;
        if (b % 7 == 5) for (int k = 0; k < 9; k += 3) { int first = k; _jobs.Enqueue(() => UpdateServices(first, 3)); } if ((b % 6) switch { 1 => UpdateAir, 2 => UpdateNoise, 3 => UpdateCrime, 4 => (Action)UpdateLand, _ => null } is { } map) _jobs.Enqueue(map);
        if (GuestsCount && (b % 6 == 0 || RoadsVersion != _trafficRoads)) _jobs.Enqueue(StartTraffic); if (month != _guestMonth) { if (_guestMonth > 0) _jobs.Enqueue(() => MonthPassed?.Invoke()); _guestMonth = month; } if (date) _jobs.Enqueue(() => DayPassed?.Invoke());
    }
    int _guestMonth;

    // ------------------------------------------------------------ keeping cities the same

    /// <summary>
    /// Keeps the city of a host and of its guests the same. The city is cut into small pieces, each with a number: a junction, a road, a lot, the trees of one square. Whoever changes something sends the
    /// pieces that now look different, whatever it was that changed them, so every tool there is and every one still to come works for all players. The host runs the city and has the last word: a guest does
    /// at once what its player wants and sends it, and the host sends back how those pieces really are. Now and then a guest compares everything it has, drawer by drawer, and gets what is not the same.
    /// </summary>
    public sealed class Sync
    {
        readonly City _c; readonly bool _guest; readonly Dictionary<ShardKey, ulong> _seen = new(); HashSet<ShardKey> _dirty = new(); readonly HashSet<ShardKey> _force = new(); readonly Dictionary<ShardKey, uint> _wait = new(); readonly Dictionary<int, (int a, int b)> _ends = new(), _railEnds = new();
        uint _seq, _ack; readonly List<(uint seq, double sum)> _spent = new(); double _base; int _pulse, _scan, _linesWere = -1, _hoodsWere = -1, _roadsWere = -1, _historyWas = -1, _beatWas = -1, _part; int[] _ids = Array.Empty<int>(); Action _off;
        /// <summary>How many pieces went out and came in, for the tests and the player list.</summary>
        public long Sent, Got; public int Known => _seen.Count;
        /// <summary>Lots looked at in each pulse, for what changes without anybody saying so. Four pulses a second.</summary>
        const int ScanShare = 40; public const int Drawers = 4096, Parts = 256;

        public Sync(City c, bool guest)
        {
            _c = c; _guest = guest; _base = c.Money; Action<IEnumerable<RoadEdge>, IEnumerable<RoadNode>, IEnumerable<int>, Rect2> Watch(Shard edge, Shard node, Dictionary<int, (int, int)> ends) => (edges, nodes, removed, _) =>
            {
                foreach (int id in removed) { _dirty.Add(new(edge, id)); if (ends.Remove(id, out var ab)) { _dirty.Add(new(node, ab.Item1)); _dirty.Add(new(node, ab.Item2)); } }
                foreach (var e in edges) { _dirty.Add(new(edge, e.Id)); _dirty.Add(new(node, e.A.Id)); _dirty.Add(new(node, e.B.Id)); if (ends.TryGetValue(e.Id, out var was)) { _dirty.Add(new(node, was.Item1)); _dirty.Add(new(node, was.Item2)); } ends[e.Id] = (e.A.Id, e.B.Id); } foreach (var n in nodes) _dirty.Add(new(node, n.Id));
            };
            var road = Watch(Shard.Edge, Shard.Node, _ends); var rail = Watch(Shard.RailEdge, Shard.RailNode, _railEnds);
            void Roads(IReadOnlyCollection<RoadEdge> e, IReadOnlyCollection<RoadNode> n, HashSet<int> r, Rect2 q) => road(e, n, r, q); void Rails(IReadOnlyCollection<RoadEdge> e, IReadOnlyCollection<RoadNode> n, HashSet<int> r, Rect2 q) => rail(e, n, r, q);
            void Lot(Building b) { _dirty.Add(new(Shard.Lot, b.Id)); _dirty.Add(new(Shard.Life, b.Id)); }
            void Ground(Rect2I r) { for (int z = Math.Max(0, r.Position.Y) / Block; z <= Math.Min(W.HN, r.End.Y) / Block; z++) for (int x = Math.Max(0, r.Position.X) / Block; x <= Math.Min(W.HN, r.End.X) / Block; x++) if (x * Block < W.HN && z * Block < W.HN) _dirty.Add(new(Shard.Height, z * Blocks + x)); }
            void Zoned(Rect2 r) { int n = Squares; for (int z = Math.Max(0, (int)(r.Position.Y / Square)); z <= Math.Min(n - 1, (int)(r.End.Y / Square)); z++) for (int x = Math.Max(0, (int)(r.Position.X / Square)); x <= Math.Min(n - 1, (int)(r.End.X / Square)); x++) _dirty.Add(new(Shard.Zones, z * n + x)); } void Trees(int k) => _dirty.Add(new(Shard.Trees, k));
            c.Net.Changed += Roads; c.Rail.Changed += Rails; c.BuildingAdded += Lot; c.BuildingRemoved += Lot; c.BuildingChanged += Lot; c.Hf.Changed += Ground; c.Zones.Changed += Zoned; c.Trees.ChunkChanged += Trees;
            _off = () => { c.Net.Changed -= Roads; c.Rail.Changed -= Rails; c.BuildingAdded -= Lot; c.BuildingRemoved -= Lot; c.BuildingChanged -= Lot; c.Hf.Changed -= Ground; c.Zones.Changed -= Zoned; c.Trees.ChunkChanged -= Trees; };
            foreach (var e in c.Net.Edges.Values) _ends[e.Id] = (e.A.Id, e.B.Id); foreach (var e in c.Rail.Edges.Values) _railEnds[e.Id] = (e.A.Id, e.B.Id); foreach (var k in Everything()) if (k.K != Shard.Height) Note(k, Read(k));
        }
        public void Stop() { _off?.Invoke(); _off = null; } /// <summary>The next pulse says everything that lies in no place, for somebody who has just come.</summary>
        /// <summary>With the next pieces, whether it is its turn or not.</summary>
        public void Soon(Sect s) => _force.Add(new(Shard.Sect, (int)s));
        public void TellAll() { foreach (var s in Sects) if (s != Sect.Queues || !_c.GuestsCount) _force.Add(new(Shard.Sect, (int)s)); }

        // -------------------------------------------------- pieces

        const int Block = 32; static int Blocks => (W.HN + Block - 1) / Block; const float Square = 64; static int Squares => (int)MathF.Ceiling(W.Size / Square);
        static ulong Hash(byte[] b) { if (b == null) return 0; ulong h = 14695981039346656037ul ^ (ulong)b.Length; int i = 0; for (; i + 8 <= b.Length; i += 8) { h = (h ^ BitConverter.ToUInt64(b, i)) * 0x9E3779B97F4A7C15ul; h ^= h >> 32; } for (; i < b.Length; i++) h = (h ^ b[i]) * 1099511628211ul; h ^= h >> 29; return h == 0 ? 1 : h; }
        void Note(ShardKey k, byte[] b) { if (b == null) _seen.Remove(k); else _seen[k] = Hash(b); }
        static bool Two(Sect s) => s < Sect.Vital; static readonly Sect[] Sects = Enum.GetValues<Sect>();
        IEnumerable<ShardKey> Everything()
        {
            int blocks = (W.HN + Block - 1) / Block; for (int z = 0; z < blocks; z++) for (int x = 0; x < blocks; x++) yield return new(Shard.Height, z * blocks + x);
            foreach (int id in _c.Net.Nodes.Keys) yield return new(Shard.Node, id); foreach (int id in _c.Net.Edges.Keys) yield return new(Shard.Edge, id); foreach (int id in _c.Rail.Nodes.Keys) yield return new(Shard.RailNode, id); foreach (int id in _c.Rail.Edges.Keys) yield return new(Shard.RailEdge, id);
            foreach (int id in _c.Buildings.Keys) { yield return new(Shard.Lot, id); yield return new(Shard.Life, id); } for (int i = Squares * Squares - 1; i >= 0; i--) yield return new(Shard.Zones, i); for (int i = 0; i < _c.Trees.Chunks.Length; i++) yield return new(Shard.Trees, i); foreach (var l in _c.MyLines) yield return new(Shard.Line, l.Id); foreach (var s in Sects) if (Two(s)) yield return new(Shard.Sect, (int)s);
        }

        /// <summary>The same for one part of the drawers only. Squares of the map lie in them in turn, so nothing has to be looked through.</summary>
        IEnumerable<ShardKey> InPart(int part)
        {
            int each = Drawers / Parts, from = part * each; foreach (var (kind, n) in new[] { (Shard.Height, Blocks * Blocks), (Shard.Zones, Squares * Squares), (Shard.Trees, _c.Trees.Chunks.Length) }) for (int i = from; i < n; i += Drawers) for (int j = i; j < Math.Min(n, i + each); j++) yield return new(kind, j);
            bool Mine(ShardKey k) => k.Drawer / each == part; foreach (int id in _c.Net.Nodes.Keys) if (Mine(new(Shard.Node, id))) yield return new(Shard.Node, id); foreach (int id in _c.Net.Edges.Keys) if (Mine(new(Shard.Edge, id))) yield return new(Shard.Edge, id); foreach (int id in _c.Rail.Nodes.Keys) if (Mine(new(Shard.RailNode, id))) yield return new(Shard.RailNode, id); foreach (int id in _c.Rail.Edges.Keys) if (Mine(new(Shard.RailEdge, id))) yield return new(Shard.RailEdge, id);
            foreach (int id in _c.Buildings.Keys) { if (Mine(new(Shard.Lot, id))) yield return new(Shard.Lot, id); if (Mine(new(Shard.Life, id))) yield return new(Shard.Life, id); } foreach (var l in _c.MyLines) if (Mine(new(Shard.Line, l.Id))) yield return new(Shard.Line, l.Id);
        }

        byte[] Read(ShardKey k)
        {
            switch (k.K)
            {
                case Shard.Height: { int x0 = k.Id % Blocks * Block, z0 = k.Id / Blocks * Block; var b = new byte[Block * Block * 2]; int i = 0; for (int z = z0; z < z0 + Block; z++) for (int x = x0; x < x0 + Block; x++, i += 2) if (x < W.HN && z < W.HN) { ushort v = Cm(_c.Hf.H[z * W.HN + x]); b[i] = (byte)v; b[i + 1] = (byte)(v >> 8); } return b; }
                case Shard.Node: return _c.Net.Nodes.TryGetValue(k.Id, out var n) ? OfNode(RoadNetwork.Rec(n)) : null; case Shard.RailNode: return _c.Rail.Nodes.TryGetValue(k.Id, out n) ? OfNode(RoadNetwork.Rec(n)) : null;
                case Shard.Edge: return _c.Net.Edges.TryGetValue(k.Id, out var e) ? OfEdge(RoadNetwork.Rec(e)) : null; case Shard.RailEdge: return _c.Rail.Edges.TryGetValue(k.Id, out e) ? OfEdge(RoadNetwork.Rec(e)) : null;
                case Shard.Lot: { if (!_c.Buildings.TryGetValue(k.Id, out var b)) return null; var f = new Wire(); LotOf(f, b); return f.Bytes; } case Shard.Life: { if (!_c.Buildings.TryGetValue(k.Id, out var b)) return null; var f = new Wire(); LifeOf(f, b); return f.Bytes; }
                case Shard.Zones:
                {
                    int s = Squares; var at = new Vector2(k.Id % s, k.Id / s) * Square; List<(short x, short z, byte use, byte only)> l = null; foreach (var q in _c.Zones.CellsIn(new Rect2(at, new Vector2(Square, Square)))) if (q.Zone != Zone.None && (int)(q.C.X / Square) == k.Id % s && (int)(q.C.Y / Square) == k.Id / s) (l ??= new()).Add(((short)MathF.Round((q.C.X - at.X) * 8), (short)MathF.Round((q.C.Y - at.Y) * 8), (byte)q.Zone, q.Only));
                    if (l == null) return null; l.Sort(); var f = new Wire(); foreach (var (x, z, use, only) in l) { f.W.Write(x); f.W.Write(z); f.W.Write((byte)(use | (only != 0 ? 128 : 0))); if (only != 0) f.W.Write(only); } return f.Bytes;
                }
                case Shard.Trees: { if (k.Id < 0 || k.Id >= _c.Trees.Chunks.Length) return null; Wire f = null; foreach (var t in _c.Trees.Chunks[k.Id]) if (!IsStreetTree(t)) { f ??= new Wire(); f.W.Write(t.X); f.W.Write(t.Z); f.W.Write((Half)t.Height); f.W.Write((Half)t.Rot); f.W.Write(t.Kind); } return f?.Bytes; }
                case Shard.Line: { var l = _c.MyLines.Find(x => x.Id == k.Id); if (l == null) return null; var f = new Wire(); LineOf(f, l); return f.Bytes; }
                default: { var f = new Wire(); SectOf(f, (Sect)k.Id); return f.Bytes; }
            }
        }
        static string Cells(byte[] b) { if (b == null) return "none"; var f = new Wire(b); var l = new List<string>(); while (f.More) { string at = $"{f.R.ReadInt16()},{f.R.ReadInt16()}"; byte use = f.R.ReadByte(); l.Add($"{at}={use & 127}{(use > 127 ? "/" + f.R.ReadByte() : "")}"); } return $"[{l.Count}: {string.Join(" ", l)}]"; }
        static ushort Cm(float h) => (ushort)Math.Clamp(MathF.Round((h + 100) * 100), 0, 65535);
        static byte[] OfNode(NodeRec n) { var f = new Wire(); f.X(ref n.P); f.X(ref n.Y); f.X(ref n.Set); f.W.Write((ushort)n.Links.Length); foreach (var k in n.Links) { f.W.Write(k.From); f.W.Write(k.Lane); f.W.Write(k.To); f.W.Write(k.Into); } return f.Bytes; }
        static NodeRec ToNode(int id, byte[] b) { var f = new Wire(b); var n = new NodeRec { Id = id }; f.X(ref n.P); f.X(ref n.Y); f.X(ref n.Set); n.Links = new LaneLink[f.R.ReadUInt16()]; for (int i = 0; i < n.Links.Length; i++) n.Links[i] = new(f.R.ReadInt32(), f.R.ReadSByte(), f.R.ReadInt32(), f.R.ReadSByte()); return n; }
        /// <summary>The line of a road: 0 a straight, 1 an arc, 2 a road that winds, with its pieces.</summary>
        static void Way(Wire f, in Curve2 c) { if (c.Links is { } l) { f.W.Write((byte)2); f.W.Write((ushort)l.P.Length); foreach (var p in l.P) Way(f, p); return; } f.W.Write(c.IsArc); if (c.IsArc) { var m = c.C; f.X(ref m); f.W.Write(c.R); f.W.Write(c.A0); f.W.Write(c.Sweep); } else { var a = c.A; var b = c.B; f.X(ref a); f.X(ref b); } }
        static Curve2 Way(Wire f, bool whole = true)
        {
            var r = f.R; byte form = r.ReadByte(); if (form == 2 && whole) { var l = new Curve2[r.ReadUInt16()]; if (l.Length is < 2 or > 4000) throw new InvalidDataException("odd road"); for (int i = 0; i < l.Length; i++) if (!float.IsFinite((l[i] = Way(f, false)).Length)) throw new InvalidDataException("odd road"); return CityGame.Chain.Exact(l); }
            if (form != 0) { var m = Vector2.Zero; f.X(ref m); return Curve2.Arc(m, r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); } Vector2 p = default, q = default; f.X(ref p); f.X(ref q); return Curve2.Line(p, q);
        }
        static byte[] OfEdge(EdgeRec e) { var f = new Wire(); f.W.Write(e.A); f.W.Write(e.B); f.W.Write(e.Kind); Way(f, e.C); f.W.Write((ushort)e.Y.Length); for (int i = 0; i < e.Y.Length; i++) { f.W.Write(e.Y[i]); f.W.Write(e.Bridge[i]); } f.W.Write(e.Name); f.W.Write(e.Opt); f.W.Write((byte)e.Cross.Length); foreach (float x in e.Cross) f.W.Write(x); f.W.Write((byte)e.Signs.Length); foreach (var q in e.Signs) { f.W.Write(q.S); f.W.Write((byte)q.Look); f.W.Write(q.Words); } return f.Bytes; }
        static EdgeRec ToEdge(int id, byte[] b)
        {
            var f = new Wire(b); var r = f.R; var e = new EdgeRec { Id = id, A = r.ReadInt32(), B = r.ReadInt32(), Kind = r.ReadByte() }; e.C = Way(f);
            int n = r.ReadUInt16(); if (n < 2 || !float.IsFinite(e.C.Length) || e.C.Length > 20000) throw new InvalidDataException("odd road"); e.Y = new float[n]; e.Bridge = new bool[n]; for (int i = 0; i < n; i++) { f.X(ref e.Y[i]); e.Bridge[i] = r.ReadBoolean(); } e.Name = r.ReadString(); e.Opt = r.ReadUInt16(); e.Cross = new float[r.ReadByte()]; for (int i = 0; i < e.Cross.Length; i++) f.X(ref e.Cross[i]); e.Signs = new RoadSign[r.ReadByte()]; for (int i = 0; i < e.Signs.Length; i++) e.Signs[i] = new(r.ReadSingle(), (Look)r.ReadByte(), r.ReadString()); return e;
        }
        /// <summary>What a building is and where it stands.</summary>
        static void LotOf(Wire f, Building b)
        {
            var s = b.Spec; byte look = (byte)s.Look, w = s.WidthCells, d = s.DepthCells, st = s.Stage, we = s.Wealth, pk = s.Park, co = s.Core, zone = (byte)b.Zone, dev = (byte)b.Dev, bits = (byte)((b.Civic != null ? 1 : 0) | (b.Fixed ? 2 : 0) | (b.Gift ? 4 : 0) | (b.Base ? 8 : 0)); int seed = s.Seed;
            f.X(ref look); f.X(ref w); f.X(ref d); f.X(ref st); f.X(ref we); f.X(ref seed); f.X(ref pk); f.X(ref co); f.X(ref zone); f.X(ref dev); f.X(ref bits); f.X(ref b.Y); f.X(ref b.Capacity); f.X(ref b.Homes); f.X(ref b.Stage0); f.X(ref b.Name); var q = f.Reads ? new Vector2[4] : b.Ground; for (int i = 0; i < 4; i++) f.X(ref q[i]);
            if (!f.Reads) return; if (look >= (byte)Look.Count || w == 0 || d == 0) throw new InvalidDataException("odd building"); b.Spec = new BuildingSpec((Look)look, w, d, st, we, seed, pk, co); b.Zone = (Zone)zone; b.Dev = (Dev)dev; b.Civic = (bits & 1) > 0 ? CivicDef.Of((Look)look) : null; b.Fixed = (bits & 2) > 0; b.Gift = (bits & 4) > 0; b.Base = (bits & 8) > 0; if (b.Name == "") b.Name = null; b.SetGround(q);
        }
        /// <summary>How a building is doing. Its age is left out: that moves on by itself.</summary>
        static void LifeOf(Wire f, Building b)
        {
            byte st = (byte)((byte)b.State | (b.Powered ? 16 : 0) | (b.Watered ? 32 : 0)); f.X(ref st); if (f.Reads) { b.State = (BuildState)(st & 15); b.Powered = (st & 16) > 0; b.Watered = (st & 32) > 0; } f.X(ref b.Level); f.Step(ref b.Progress, 1 / 60000f); f.Step(ref b.Occupancy, 1 / 50000f); f.Step(ref b.Desirability, 0.01f, -300); f.Tiny(ref b.Burnt, 0.01f); f.Tiny(ref b.Harm, 0.01f); f.X(ref b.Cause); f.Step(ref b.Growth, 0.05f, -100); f.Step(ref b.Unhappy, 0.05f, -100);
            bool more = b.IsHome; f.X(ref more); if (more) { f.Tiny(ref b.Commute, 0.5f); f.Step(ref b.Education, 0.1f); for (int i = 0; i < 3; i++) { f.Tiny(ref b.Schooled[i], 0.01f); f.Tiny(ref b.Taught[i], 0.01f); } } /* who uses a clinic or a school every computer works out by itself (UpdateServices) */
        }
        static void LineOf(Wire f, MyLine l)
        {
            byte kind = (byte)l.Kind, bits = (byte)((l.Loop ? 1 : 0) | (l.Paused ? 2 : 0)); f.X(ref kind); f.X(ref l.Name); f.X(ref l.Paint); f.X(ref bits); f.X(ref l.Vehicles); if (f.Reads) { l.Kind = (TransitKind)kind; l.Loop = (bits & 1) > 0; l.Paused = (bits & 2) > 0; }
            int n = f.Count(l.Stops.Count, 4000); for (int i = 0; i < n; i++) { if (f.Reads && i >= l.Stops.Count) l.Stops.Add(new LineStop()); var s = l.Stops[i]; f.X(ref s.P); f.X(ref s.Y); f.X(ref s.B); } if (f.Reads && l.Stops.Count > n) l.Stops.RemoveRange(n, l.Stops.Count - n);
        }

        // -------------------------------------------------- everything without a place

        static void Book(Wire f, IDictionary<string, double> d) { int n = f.Count(d.Count, 4000); if (!f.Reads) foreach (var (k, v) in d) { f.W.Write(k); f.W.Write(v); } else { d.Clear(); for (int i = 0; i < n; i++) { string k = f.R.ReadString(); d[k] = f.R.ReadDouble(); } } }
        void SectOf(Wire f, Sect s)
        {
            var c = _c; bool r = f.Reads; switch (s)
            {
                case Sect.Rules: { f.X(ref c.Free); f.X(ref c.Boost); f.X(ref c.Push); byte lv = (byte)c.Level; f.X(ref lv); c.Level = (Difficulty)lv; float t = c.ThroughShare; f.X(ref t); if (r && t != c.ThroughShare) c.ThroughShare = t; bool over = c.Over; f.X(ref c.Over); if (r && c.Over && !over) c.GameOver?.Invoke(); bool own = c.GuestsCount; f.X(ref own); if (r && _guest && own != c.GuestsCount) { c.GuestsCount = own; if (own) c._jobs.Enqueue(c.StartTraffic); } break; }
                case Sect.Time: { f.X(ref c.Paused); int sp = c.Speed; f.X(ref sp); c.Speed = Math.Clamp(sp, 1, City.Fastest); break; }
                case Sect.Tax: f.All(c.Tax); break;
                case Sect.Funding: { int n = f.Count(c.Funding.Count, 200); if (!r) foreach (var (k, v) in c.Funding) { f.W.Write(k); f.W.Write(v); } else for (int i = 0; i < n; i++) { string k = f.R.ReadString(); float v = f.R.ReadSingle(); if (c.Funding.TryGetValue(k, out float was) && was != v && float.IsFinite(v)) { c.Funding[k] = v; c.ServicesDirty = true; } } break; }
                case Sect.Bonds: { int n = f.Count(c.Bonds.Count, 1000); for (int i = 0; i < n; i++) { if (r && i >= c.Bonds.Count) c.Bonds.Add(new Bond()); var b = c.Bonds[i]; f.X(ref b.Name); f.X(ref b.Left); f.X(ref b.Payment); f.X(ref b.Rate); f.X(ref b.Wait); } if (c.Bonds.Count > n) c.Bonds.RemoveRange(n, c.Bonds.Count - n); break; }
                case Sect.Centers: { int n = f.Count(c.Centers.Count, 1000); if (!r) foreach (var x in c.Centers) { var p = x.P; f.X(ref p); f.W.Write(x.R); f.W.Write((byte)x.Kind); f.W.Write(x.Ring); CenterForm.Put(f.W, x.Form); } else { c.Centers.Clear(); for (int i = 0; i < n; i++) { var p = Vector2.Zero; f.X(ref p); float q = 0, ring = 0; f.X(ref q); byte kind = f.R.ReadByte(); f.X(ref ring); c.Centers.Add(new(p, q, (CenterKind)kind, Math.Clamp(ring, RingMin, RingMax), CenterForm.Get(f.R))); } c.Dig(); c.Wake(); } break; }
                case Sect.Props: { int n = f.Count(c.Props.Count, 1 << 18); for (int i = 0; i < n; i++) { if (r && i >= c.Props.Count) c.Props.Add(new Prop()); var p = c.Props[i]; byte what = (byte)p.What; f.X(ref what); p.What = (PropKind)what; f.X(ref p.Type); f.X(ref p.Tint); f.X(ref p.Pos); f.X(ref p.Turn); } if (c.Props.Count > n) c.Props.RemoveRange(n, c.Props.Count - n); break; }
                case Sect.Areas: if (!r) City.WriteAreas(f.W, c); else City.ReadAreas(f.R, c); break;
                case Sect.Friends: if (!r) c.WriteFriends(f.W); else c.MergeFriends(f.R); break;
                case Sect.Vital:
                    foreach (var a in new[] { c.Ages, c.Cohort, c.Wage, c.Staffed, c.SchoolAge, c.Seats, c.Enrolled, c.Workers, c.Offered, c.Filled, c.SkillJobless, c.Vacant }) f.All(a); f.All(c.Pop); f.All(c.JobsBy); f.X(ref c.Jobs); f.X(ref c.Rating); f.X(ref c.Education); f.X(ref c.Health); f.X(ref c.AvgLand); f.X(ref c.AvgAir); f.X(ref c.AvgCrime); f.X(ref c.AvgCommute); f.X(ref c.Unemployment); f.X(ref c.GarbageLoad);
                    f.X(ref c.PowerMade); f.X(ref c.PowerUsed); f.X(ref c.WaterMade); f.X(ref c.WaterUsed); f.X(ref c.GarbageCap); f.X(ref c.GarbageMade); f.X(ref c.Connections); f.X(ref c.Exits); f.X(ref c.RoadUpkeep); f.X(ref c.RedMonths); f.X(ref c.Missed); f.X(ref c.Prime); f.X(ref c.Born); f.X(ref c.Died); f.X(ref c.Participation); f.X(ref c.WageAvg); f.X(ref c.Region); f.X(ref c.Shock); f.X(ref c.Aid); f.X(ref c.AidMonths); f.X(ref c.TaxHoliday); f.X(ref c.StrikeMonths); f.X(ref c.PipeMonths); f.X(ref c.SchoolStaff); f.X(ref c.OldCare); f.X(ref c.BuilderFees); f.X(ref c.LastBuilderFees); f.X(ref c.BuilderFeesEver);
                    f.X(ref c.ChapterNo); f.X(ref c.ChapterDay); f.X(ref c.ChapterTries); f.X(ref c.GoodMonths); f.X(ref c.BadStreak); f.X(ref c.NextEvent); f.X(ref c.CrashesYear); f.X(ref c.RoadBacklog); f.X(ref c.RoadState); f.X(ref c.Yields); f.X(ref c.LabourForce); f.X(ref c.Employed); f.X(ref c.OpenJobs); f.X(ref c.InCommuters); f.X(ref c.OutCommuters); f.X(ref c._mile); c.SideWire(f); break;
                case Sect.Books: Book(f, c.Income); Book(f, c.Expense); Book(f, c.LastIncome); Book(f, c.LastExpense); break;
                case Sect.Demand: f.All(c.Demand); f.All(c.DemandBar); f.All(c.Supply); f.All(c.Spare); for (int i = 0; i < c.Capped.Length; i++) f.X(ref c.Capped[i]); break;
                case Sect.Hoods: { int n = f.Count(c.Hoods.Count, 20000); for (int i = 0; i < n; i++) { int id = r ? 0 : c.Hoods[i].Id; f.X(ref id); var a = r ? null : c.Hoods[i].Numbers(null); f.Many(ref a); if (r) c.HoodById(id)?.Numbers(a); } break; }
                case Sect.HoodMap:
                {
                    int n = f.Count(c.Hoods.Count, 20000); if (!r) { foreach (var h in c.Hoods) { f.W.Write(h.Id); f.W.Write(h.Name ?? ""); var p = new Vector2(Wire.Rounded(h.Center.X), Wire.Rounded(h.Center.Y)); f.X(ref p); f.W.Write(Wire.Rounded(h.Span)); f.W.Write(h.Born); } var on = c.Net.Edges.Values.Where(e => e.Hood != null).OrderBy(e => e.Id).ToArray(); var ids = on.Select(e => e.Id).ToArray(); var of = on.Select(e => e.Hood.Index).ToArray(); f.Many(ref ids); f.Many(ref of); break; }
                    var all = new List<Hood>(); for (int i = 0; i < n; i++) { int id = f.R.ReadInt32(); var h = c._hoodById.GetValueOrDefault(id) ?? new Hood { Id = id }; f.X(ref h.Name); if (h.Name == "") h.Name = null; f.X(ref h.Center); f.X(ref h.Span); f.X(ref h.Born); h.Index = i; h.Edges.Clear(); all.Add(h); }
                    int[] eid = null, at = null; f.Many(ref eid); f.Many(ref at); foreach (var e in c.Net.Edges.Values) e.Hood = null; c.Hoods.Clear(); c._hoodById.Clear(); c._hoodMemo.Clear(); foreach (var h in all) { c.Hoods.Add(h); c._hoodById[h.Id] = h; } for (int i = 0; i < Math.Min(eid.Length, at.Length); i++) if (at[i] >= 0 && at[i] < n && c.Net.Edges.TryGetValue(eid[i], out var e)) c.Put(e, all[at[i]]); c.HoodVersion++; break;
                }
                case Sect.History: { int n = f.Count(c.History.Count); if (r) c.History.Clear(); for (int i = 0; i < n; i++) { var (d, p, j, m) = r ? default : c.History[i]; f.X(ref d); f.X(ref p); f.X(ref j); f.X(ref m); if (r) c.History.Add((d, p, j, m)); } break; }
                case Sect.Desk: { int n = f.Count(c.Desk.Count, 100); if (!r) { foreach (var l in c.Desk) f.W.Write(l.Id); break; } var ids = new List<string>(); for (int i = 0; i < n; i++) ids.Add(f.R.ReadString()); bool gone = c.Desk.RemoveAll(l => !ids.Contains(l.Id)) > 0; foreach (string id in ids) c.Send(id); if (gone) c.DeskChanged?.Invoke(); break; }
                case Sect.Fires: Fires(f); break; case Sect.Trouble: c.TroubleWire(f); break;
                case Sect.Crashes: { int n = f.Count(c._crashed.Count, 10000); if (!r) { foreach (var e in c._crashed) f.W.Write(e.Id); break; } var now = new HashSet<int>(); for (int i = 0; i < n; i++) now.Add(f.R.ReadInt32()); foreach (var e in c._crashed.ToArray()) if (!now.Contains(e.Id)) { e.Crash = 0; c._crashed.Remove(e); } foreach (int id in now) if (c.Net.Edges.TryGetValue(id, out var e) && !c._crashed.Contains(e)) { e.Crash = 3; c._crashed.Add(e); c.Crashed?.Invoke(e); } break; }
                case Sect.Wear: { int[] id = r ? null : c.Net.Edges.Values.Where(e => e.Wear > 0.004f).Select(e => e.Id).ToArray(); f.Many(ref id); var w = r ? new byte[id.Length] : id.Select(i => (byte)Math.Clamp(MathF.Round(c.Net.Edges[i].Wear * 200), 0, 255)).ToArray(); if (!r) { f.W.Write(w); break; } f.R.Read(w); foreach (var e in c.Net.Edges.Values) e.Wear = 0; for (int i = 0; i < id.Length; i++) if (c.Net.Edges.TryGetValue(id[i], out var e)) e.Wear = w[i] / 200f; break; }
                case Sect.Queues: { int[] id = r ? null : c.Net.Edges.Values.Where(e => !e.T.IsPath).Select(e => e.Id).ToArray(); f.Many(ref id); float[] a = r ? null : new float[id.Length * 8]; if (!r) for (int i = 0; i < id.Length; i++) { var e = c.Net.Edges[id[i]]; for (int w = 0; w < 2; w++) { a[i + id.Length * w] = e.Queue[w]; a[i + id.Length * (2 + w)] = e.Fill[w]; a[i + id.Length * (4 + w)] = e.Inflow[w]; a[i + id.Length * (6 + w)] = e.Blocked[w]; } } f.Many(ref a); if (r && a.Length == id.Length * 8) for (int i = 0; i < id.Length; i++) if (c.Net.Edges.TryGetValue(id[i], out var e)) for (int w = 0; w < 2; w++) { e.Queue[w] = a[i + id.Length * w]; e.Fill[w] = a[i + id.Length * (2 + w)]; e.Inflow[w] = a[i + id.Length * (4 + w)]; e.Blocked[w] = a[i + id.Length * (6 + w)]; } break; }
                case Sect.Press: { int n = f.Count(c._press.Count, 100); if (r) c._press.Clear(); for (int i = 0; i < n; i++) { var (until, q) = r ? (0, new Story()) : c._press[i]; f.X(ref until); f.X(ref q.Desk); f.X(ref q.Head); f.X(ref q.Text); f.X(ref q.Kind); f.X(ref q.Weight); bool at = q.Where != null; f.X(ref at); if (at) { var p = q.Where ?? default; f.X(ref p); if (r) q.Where = p; } if (r) c._press.Add((until, q)); } break; }
            }
        }
        void Fires(Wire f)
        {
            var c = _c; int n = f.Count(c.Blazes.Count, 5000); if (!f.Reads) { foreach (var b in c.Blazes) { f.W.Write(b.B.Id); f.W.Write(b.Station?.Id ?? 0); f.W.Write(b.Fire); f.W.Write(b.Burnt); f.W.Write(b.Eta); f.W.Write(b.Crew); f.W.Write(b.Told); f.W.Write(b.Root?.B.Id ?? 0); f.W.Write(b.Size); f.W.Write(b.Next?.B.Id ?? 0); } return; }
            var now = new HashSet<Blaze>(); var fresh = new List<Blaze>(); var tie = new List<(Blaze f, int root, int next)>(); for (int i = 0; i < n; i++)
            {
                int id = f.R.ReadInt32(), st = f.R.ReadInt32(); c.Buildings.TryGetValue(id, out var b); var x = b == null ? null : c.BlazeAt(b); if (x == null) { x = new Blaze { B = b }; x.Root = x; if (b != null) fresh.Add(x); } x.Station = c.Buildings.GetValueOrDefault(st); f.X(ref x.Fire); f.X(ref x.Burnt); f.X(ref x.Eta); f.X(ref x.Crew); f.X(ref x.Told); int root = f.R.ReadInt32(); f.X(ref x.Size); int next = f.R.ReadInt32(); if (x.Station == null) { x.Eta = -1; x.Crew = false; } if (b == null) continue; now.Add(x); tie.Add((x, root, next));
            }
            foreach (var x in fresh) c.Blazes.Add(x); foreach (var (x, root, next) in tie) { x.Root = c.Blazes.Find(o => o.B.Id == root) ?? x; if (next != 0) x.Next = c.Blazes.Find(o => o.B.Id == next); }
            foreach (var x in c.Blazes.ToArray()) if (!now.Contains(x)) { c.Blazes.Remove(x); x.Next ??= null; c.FireOver?.Invoke(x, c.Buildings.ContainsKey(x.B.Id)); } foreach (var x in fresh) c.FireStarted?.Invoke(x); foreach (var x in now) c.BuildingChanged?.Invoke(x.B);
        }

        // -------------------------------------------------- what changed here

        void Watch_()
        {
            _pulse++; void Sec(Sect s) => _dirty.Add(new(Shard.Sect, (int)s)); foreach (var s in Sects) if (Two(s) && (s < Sect.Props || _pulse % 6 == (int)s % 6)) Sec(s); if (_c.LinesVersion != _linesWere || _pulse % 5 == 0) { _linesWere = _c.LinesVersion; foreach (var l in _c.MyLines) _dirty.Add(new(Shard.Line, l.Id)); foreach (var k in _seen.Keys) if (k.K == Shard.Line) _dirty.Add(k); }
            if (_guest) return; if (_ids.Length == 0 || _scan >= _ids.Length) { _ids = _c.Buildings.Keys.ToArray(); _scan = 0; } int share = Math.Max(200, _ids.Length / ScanShare); for (int i = 0; i < share && _scan < _ids.Length; i++) _dirty.Add(new(Shard.Life, _ids[_scan++]));
            if (_pulse % 2 == 0) Sec(Sect.Trouble); Sec(Sect.Desk); Sec(Sect.Crashes); if (_c.Blazes.Count > 0 || _pulse % 4 == 0) Sec(Sect.Fires); if (_pulse % 4 == 1) { Sec(Sect.Vital); Sec(Sect.Demand); } if (_pulse % 8 == 2) { Sec(Sect.Books); Sec(Sect.Press); } if (_pulse % 16 == 3) Sec(Sect.Hoods); if (_pulse % 24 == 5) Sec(Sect.Wear); if (_pulse % 24 == 9) Sec(Sect.HoodMap); if (_pulse % 12 == 7 && !_c.GuestsCount) Sec(Sect.Queues);
            if (_c.HoodVersion != _hoodsWere || _c.RoadsVersion != _roadsWere) { _hoodsWere = _c.HoodVersion; _roadsWere = _c.RoadsVersion; Sec(Sect.HoodMap); } if (_c.History.Count != _historyWas) { _historyWas = _c.History.Count; Sec(Sect.History); }
        }
        List<(ShardKey k, byte[] b)> Collect()
        {
            Watch_(); var l = new List<(ShardKey, byte[])>(); var now = _dirty; _dirty = new(); int zones = 0; foreach (var k in now)
            {
                if (_guest && k.K == Shard.Sect && !Two((Sect)k.Id)) continue; if (k.K == Shard.Zones && ++zones > 1500) { _dirty.Add(k); continue; } var b = Read(k); ulong h = Hash(b); bool force = _force.Remove(k); if (!force && h == _seen.GetValueOrDefault(k)) continue; if (b == null) _seen.Remove(k); else _seen[k] = h; l.Add((k, b));
            }
            foreach (var k in _force) l.Add((k, Read(k))); _force.Clear(); Sent += l.Count; return l;
        }

        /// <summary>What to send now. For a guest null when nothing happened; the host always has the time of day to tell. Everything that is written here fits every guest: what differs goes on top (Head).</summary>
        public byte[] Pulse()
        {
            var l = Collect(); if (!_guest) return Body(l, null); double sum = _c.Money - _base; if (l.Count == 0 && sum == 0) return null; _seq++; if (sum != 0) { _spent.Add((_seq, sum)); _base = _c.Money; } foreach (var (k, _) in l) _wait[k] = _seq; var w = new Wire(); w.W.Write(_seq); w.W.Write(sum); w.W.Write(Body(l, null)); return w.Bytes;
        }
        byte[] Body(List<(ShardKey k, byte[] b)> l, List<int> drawers)
        {
            var f = new Wire(); if (!_guest) { f.W.Write(_c.Day); f.W.Write(_c.Clock); f.W.Write(_c._beat); f.W.Write(_c._acc); f.W.Write(_c.Money); } f.W.Write(drawers?.Count ?? 0); if (drawers != null) foreach (int d in drawers) f.W.Write((short)d);
            f.W.Write(l.Count); foreach (var (k, b) in l) { f.W.Write((byte)k.K); f.W.Write7BitEncodedInt(k.Id); f.W.Write7BitEncodedInt((b?.Length ?? -1) + 1); if (b != null) f.W.Write(b); } return f.Bytes;
        }
        static List<(ShardKey k, byte[] b)> Pieces(Wire f, HashSet<int> drawers)
        {
            for (int n = f.Count(0, Drawers); n > 0; n--) drawers.Add(f.R.ReadInt16()); int m = f.Count(0, 1 << 22); var l = new List<(ShardKey, byte[])>(Math.Min(m, 1 << 16)); for (; m > 0; m--) { var k = new ShardKey((Shard)f.R.ReadByte(), f.R.Read7BitEncodedInt()); if (k.K > Shard.Plots) throw new InvalidDataException("odd piece"); int len = f.R.Read7BitEncodedInt() - 1; if (len > 1 << 26) throw new InvalidDataException("odd piece"); var b = len < 0 ? null : f.R.ReadBytes(len); if (b != null && b.Length < len) throw new EndOfStreamException(); l.Add((k, b)); } return l;
        }

        /// <summary>The host takes over what a guest did. Gives back its number, which the guest hears of with the next pulse.</summary>
        public uint FromGuest(byte[] data)
        {
            var f = new Wire(data); uint seq = f.R.ReadUInt32(); double sum = f.R.ReadDouble(); var l = Pieces(f, new()); l.RemoveAll(x => x.k.K == Shard.Sect && !Two((Sect)x.k.Id)); if (double.IsFinite(sum) && !_c.Free) _c.Money += sum; Apply(l); foreach (var (k, _) in l) _force.Add(k); return seq;
        }
        /// <summary>A guest takes over how the city really is. Send what Pulse gives before this, so nothing the player just did is lost.</summary>
        public void FromHost(uint ack, byte[] body)
        {
            var c = _c; var f = new Wire(body); double day = f.R.ReadDouble(), clock = f.R.ReadDouble(); int beat = f.R.ReadInt32(); float acc = f.R.ReadSingle(); double money = f.R.ReadDouble(); var drawers = new HashSet<int>(); var l = Pieces(f, drawers); _ack = ack; _spent.RemoveAll(x => x.seq <= ack); foreach (var k in _wait.Where(x => x.Value <= ack).Select(x => x.Key).ToArray()) _wait.Remove(k);
            if (drawers.Count > 0) { foreach (var (k, b) in l) if (k.K != Shard.Plots && Hash(Read(k)) != Hash(b)) { Righted[k.K] = Righted.GetValueOrDefault(k.K) + 1; if (Righted[k.K] % 40 == 1 && Trace.Count < 40) { var o = Read(k); int at = -1; for (int i = 0; o != null && b != null && i < Math.Min(o.Length, b.Length); i++) if (o[i] != b[i]) { at = i; break; } Trace.Add($"{k.K} {k.Id}: {o?.Length ?? -1}/{b?.Length ?? -1} from {at}{(o != null && b != null && k.K == Shard.Life ? " " + Convert.ToHexString(o) + " " + Convert.ToHexString(b) : "")}"); } } var told = new HashSet<ShardKey>(l.Select(x => x.k)); foreach (int part in drawers.Select(d => d / (Drawers / Parts)).Distinct().ToArray()) foreach (var k in InPart(part)) if (k.K != Shard.Height && drawers.Contains(k.Drawer) && !told.Contains(k) && Read(k) != null) l.Add((k, null)); }
            l.RemoveAll(x => _wait.ContainsKey(x.k)); Apply(l); if (drawers.Count > 0) foreach (var (k, b) in l) if (k.K == Shard.Zones && Hash(Read(k)) != Hash(b) && Trace.Count < 60) Trace.Insert(0, $"zones {k.Id} still: {Cells(b)} but here {Cells(Read(k))}"); c.Money = money + _spent.Sum(x => x.sum); _base = c.Money; c.Day = day; double off = clock - c.Clock; c.Clock = Math.Abs(off) > 0.08 ? clock : c.Clock + off * 0.25; if (_beatWas < 0) _beatWas = c._beat; c._beat = beat; c._acc = acc; if (beat > _beatWas) c.GuestBeat(beat - _beatWas); _beatWas = beat;
            // Whatever taking this over changed on the side is no doing of the player. Nor are taxes, lines and the like that just came: they would go back as if this player had set them, over whatever somebody else has set by then.
            foreach (var (k, _) in l) if (k.K is Shard.Sect or Shard.Line) Note(k, Read(k));
            foreach (var k in _dirty) if (!_wait.ContainsKey(k)) Note(k, Read(k)); _dirty.Clear();
        }

        void Apply(List<(ShardKey k, byte[] b)> l)
        {
            if (l.Count == 0) return; Got += l.Count; var c = _c; c.SealUndo(); IEnumerable<(int id, byte[] b)> Of(Shard p) => l.Where(x => x.k.K == p).Select(x => (x.k.Id, x.b));
            foreach (var (id, b) in Of(Shard.Lot)) if (b == null && c.Buildings.TryGetValue(id, out var gone)) c.Unregister(gone);
            Heights(Of(Shard.Height)); Roads(c.Net, Of(Shard.Node), Of(Shard.Edge), Shard.Edge); Roads(c.Rail, Of(Shard.RailNode), Of(Shard.RailEdge), Shard.RailEdge); Section(Sect.Centers); if (_guest) foreach (var (id, b) in Of(Shard.Plots)) if (b != null && c.Net.Edges.TryGetValue(id, out var street)) c.Zones.Take(new Wire(b).R, street); Zoned(Of(Shard.Zones)); Lots_(Of(Shard.Lot)); if (!_guest) MakeRoom(Of(Shard.Edge)); Lives(Of(Shard.Life)); Wood(Of(Shard.Trees)); Lines_(Of(Shard.Line)); Section(Sect.HoodMap);
            foreach (var (id, b) in Of(Shard.Sect)) if (b != null && (Sect)id is not (Sect.Centers or Sect.HoodMap)) SectOf(new Wire(b), (Sect)id); c.ReopenGroup();
            void Section(Sect s) { foreach (var (id, b) in Of(Shard.Sect)) if (id == (int)s && b != null) SectOf(new Wire(b), s); }
        }
        void Heights(IEnumerable<(int id, byte[] b)> l)
        {
            foreach (var (id, b) in l) { if (b == null || b.Length != Block * Block * 2) continue; int x0 = id % Blocks * Block, z0 = id / Blocks * Block; if (x0 >= W.HN || z0 >= W.HN) continue; bool any = false; int i = 0; for (int z = z0; z < z0 + Block; z++) for (int x = x0; x < x0 + Block; x++, i += 2) if (x < W.HN && z < W.HN) { ushort v = (ushort)(b[i] | b[i + 1] << 8); ref float h = ref _c.Hf.H[z * W.HN + x]; if (Cm(h) != v) { h = v / 100f - 100; any = true; } } if (any) _c.Hf.NotifyChanged(new Rect2I(x0, z0, Math.Min(Block, W.HN - x0), Math.Min(Block, W.HN - z0))); }
        }
        void Roads(RoadNetwork net, IEnumerable<(int id, byte[] b)> nodes, IEnumerable<(int id, byte[] b)> edges, Shard edge)
        {
            var goneN = nodes.Where(x => x.b == null).Select(x => x.id).ToList(); var goneE = edges.Where(x => x.b == null).Select(x => x.id).ToList(); var ns = nodes.Where(x => x.b != null).Select(x => ToNode(x.id, x.b)).ToList(); var es = edges.Where(x => x.b != null).Select(x => ToEdge(x.id, x.b)).ToList(); if (goneN.Count + goneE.Count + ns.Count + es.Count == 0) return; bool rails = net == _c.Rail; es.RemoveAll(e => e.Kind >= RoadType.All.Length);
            foreach (int id in net.Patch(goneE, goneN, ns, es)) _force.Add(new(edge, id));
        }
        void Zoned(IEnumerable<(int id, byte[] b)> l)
        {
            Rect2? all = null; int s = Squares; foreach (var (id, b) in l)
            {
                var at = new Vector2(id % s, id / s) * Square; var box = new Rect2(at, new Vector2(Square, Square)); var set = new Dictionary<ZoneCell, (Zone z, byte only)>(); if (b != null)
                {
                    // By the middle of each plot: where two streets meet, plots can lie on each other, and a point alone does not say which one is meant.
                    var by = new Dictionary<(int, int), ZoneCell>(); foreach (var q in _c.Zones.CellsIn(box)) by.TryAdd(((int)MathF.Round((q.C.X - at.X) * 8), (int)MathF.Round((q.C.Y - at.Y) * 8)), q); var f = new Wire(b);
                    while (f.More) { int px = f.R.ReadInt16(), pz = f.R.ReadInt16(); byte use = f.R.ReadByte(), only = use > 127 ? f.R.ReadByte() : (byte)0; var z = (Zone)(use & 127); if (z >= Zone.Count || only > (int)Look.Count) continue; ZoneCell cell = null; for (int k = 0; k < 9 && cell == null; k++) by.TryGetValue((px + (k + 1) % 3 - 1, pz + (k / 3 + 1) % 3 - 1), out cell); cell ??= _c.Zones.CellAt(at + new Vector2(px, pz) / 8f); if (cell != null) set[cell] = (z, only); }
                }
                bool any = false; foreach (var q in _c.Zones.CellsIn(box)) if ((int)(q.C.X / Square) == id % s && (int)(q.C.Y / Square) == id / s && (q.Zone, q.Only) != set.GetValueOrDefault(q)) { (q.Zone, q.Only) = set.GetValueOrDefault(q); any = true; } if (any) all = all?.Merge(box) ?? box;
            }
            if (all is { } r) _c.Zones.Touch(r);
        }
        void Lots_(IEnumerable<(int id, byte[] b)> l)
        {
            var c = _c; foreach (var (id, bytes) in l)
            {
                if (bytes == null) continue; var n = new Building { Id = id }; LotOf(new Wire(bytes), n); if (c.Buildings.TryGetValue(id, out var b))
                {
                    if (b.Spec == n.Spec && b.Y == n.Y && b.Civic == n.Civic && b.Zone == n.Zone && b.Ground.AsSpan().SequenceEqual(n.Ground)) { b.Dev = n.Dev; b.Capacity = n.Capacity; b.Homes = n.Homes; b.Name = n.Name; b.Stage0 = n.Stage0; bool look = b.Fixed != n.Fixed; b.Fixed = n.Fixed; b.Gift = n.Gift; b.Base = n.Base; if (look) c.BuildingChanged?.Invoke(b); continue; }
                    c.Unregister(b); LotOf(new Wire(bytes), b);
                }
                else { b = n; foreach (var o in c.BuildingsIn(b.Box).ToList()) if (o.Id != id && Poly.Penetration(o.Ground, b.Ground) > 1.2f && !(o.Fixed && b.Fixed)) c.Unregister(o); /* the one that comes from outside is newer */ }
                b.Cells.Clear(); c.Attach(b); c.Register(b); if (b.Civic != null) c.ServicesDirty = true;
            }
        }
        /// <summary>A road that another player built goes through what has grown there in the meantime.</summary>
        void MakeRoom(IEnumerable<(int id, byte[] b)> l) { var c = _c; foreach (var (id, b) in l) if (b != null && c.Net.Edges.TryGetValue(id, out var e)) foreach (var o in c.BuildingsIn(e.C.Bounds(e.T.Half + 2)).ToList()) if (o.Civic == null && !o.Fixed && c.Pierces(o)) c.Unregister(o); }
        void Lives(IEnumerable<(int id, byte[] b)> l)
        {
            foreach (var (id, bytes) in l) if (bytes != null && _c.Buildings.TryGetValue(id, out var b)) { var (st, pr, lv, burnt, on) = (b.State, b.Progress, b.Level, b.Burnt, b.Powered); LifeOf(new Wire(bytes), b); if (b.State != st && b.Civic != null) _c.ServicesDirty = true; if (st != b.State || pr != b.Progress || lv != b.Level || burnt != b.Burnt || on != b.Powered) _c.BuildingChanged?.Invoke(b); }
        }
        void Wood(IEnumerable<(int id, byte[] b)> l)
        {
            foreach (var (id, b) in l) { if (id < 0 || id >= _c.Trees.Chunks.Length) continue; var ch = _c.Trees.Chunks[id]; ch.RemoveAll(t => !IsStreetTree(t)); if (b != null) { var r = new Wire(b); while (r.More) { var t = new TreeInst { X = r.R.ReadSingle(), Z = r.R.ReadSingle(), Height = (float)r.R.ReadHalf(), Rot = (float)r.R.ReadHalf(), Kind = r.R.ReadByte() }; if (float.IsFinite(t.X) && float.IsFinite(t.Z) && TreeField.ChunkIndex(t.X, t.Z) == id && t.Kind < TreeField.Species && t.Height is > 0 and < 100 && !IsStreetTree(t)) ch.Add(t); } } _c.Trees.Refresh(id); }
        }
        void Lines_(IEnumerable<(int id, byte[] b)> l)
        {
            bool any = false; foreach (var (id, b) in l) { any = true; var x = _c.MyLines.Find(m => m.Id == id); if (b == null) { if (x != null) _c.MyLines.Remove(x); continue; } if (x == null) _c.MyLines.Add(x = new MyLine { Id = id }); LineOf(new Wire(b), x); _c._nextLine = Math.Max(_c._nextLine, id + 1); } if (any) { _c.MyLines.Sort((a, b) => a.Id.CompareTo(b.Id)); _c.LineChanged(); }
        }

        // -------------------------------------------------- comparing

        static ulong Of(ShardKey k, byte[] b) => (Hash(b) ^ (ulong)k.Drawer << 40 ^ (ulong)(uint)k.Id << 8 ^ (ulong)k.K) * 0x9E3779B97F4A7C15ul;
        ulong[] Sums(int part) { var a = new ulong[Drawers / Parts]; foreach (var k in InPart(part)) { int d = k.Drawer; var b = Read(k); if (b != null) a[d % a.Length] += Of(k, b); } return a; }
        /// <summary>A guest's question to the host: one of 256 parts of the city as it is here. All of them in turn, or a certain one. Ask right after Pulse.</summary>
        public byte[] Question(int part = -1) { if (part < 0) part = _part++ % Parts; var f = new Wire(); f.W.Write((byte)part); foreach (ulong u in Sums(part)) f.W.Write(u); return f.Bytes; }
        readonly Dictionary<int, HashSet<int>> _still = new(); /* for each guest: what one is off with, another may have right */
    /// <summary>The host's answer: every piece in the drawers that do not match, or null when all is well. Call after Pulse.</summary>
        public byte[] Answer(byte[] question, out int wrong, int who = 0) // the guest notes in Righted what was off
        {
            var f = new Wire(question); int part = f.R.ReadByte(); wrong = 0; if (part >= Parts) return null; var mine = Sums(part); var bad = new HashSet<int>(); for (int i = 0; i < mine.Length; i++) if (f.R.ReadUInt64() != mine[i]) bad.Add(part * mine.Length + i); if (bad.Count == 0) return null; wrong = bad.Count;
            var l = new List<(ShardKey, byte[])>(); foreach (var k in InPart(part)) if (bad.Contains(k.Drawer) && Read(k) is { } b) l.Add((k, b));
        // Plots that were put right a moment ago and are still off are cut differently over there: then the plots themselves go along.
        var streets = new HashSet<int>(); if (!_still.TryGetValue(who, out var still)) _still[who] = still = new(); foreach (int d in Enumerable.Range(part * mine.Length, mine.Length)) if (!bad.Contains(d)) still.Remove(d); else if (!still.Add(d)) for (int i = d; i < Squares * Squares; i += Drawers) foreach (var e in _c.Net.EdgesIn(new Rect2(new Vector2(i % Squares, i / Squares) * Square, new Vector2(Square, Square)).Grow(64))) if (streets.Count < 400) streets.Add(e.Id);
        foreach (int id in streets) { var w = new Wire(); _c.Zones.Write(w.W, id); l.Add((new(Shard.Plots, id), w.Bytes)); }
        return Body(l, bad.ToList());
        }
        /// <summary>For tests: one number for everything a player can see or change.</summary>
        public string Digest() { var d = new SortedDictionary<Shard, ulong>(); foreach (var k in Everything()) if (k.K != Shard.Sect && Read(k) is { } b) d[k.K] = d.GetValueOrDefault(k.K) + Of(k, k.K == Shard.Zones ? Kinds(b) : b); return string.Join(" ", d.Select(x => $"{x.Key}:{x.Value:x}")); }
        /// <summary>How many plots of each kind: plots of neighboring streets can lie a step apart on two computers, which nobody sees.</summary>
        static byte[] Kinds(byte[] b) { var n = new int[(int)Zone.Count]; var f = new Wire(b); while (f.More) { f.R.ReadInt32(); byte use = f.R.ReadByte(); if (use > 127) f.R.ReadByte(); n[Math.Min(use & 127, n.Length - 1)]++; } var w = new Wire(); foreach (int i in n) w.W.Write(i); return w.Bytes; }
        /// <summary>For tests: plots of each kind in every square, for finding the squares that differ.</summary>
        public string Plots() => string.Join(";", Everything().Where(k => k.K == Shard.Zones).Select(k => (k.Id, b: Read(k))).Where(q => q.b != null).Select(q => { var f = new Wire(Kinds(q.b)); var l = new List<int>(); while (f.More) l.Add(f.R.ReadInt32()); return $"{q.Id}={string.Join(",", l)}"; }));
        /// <summary>For tests: what comparing had to put right, by kind.</summary>
        public readonly SortedDictionary<Shard, int> Righted = new(); public readonly List<string> Trace = new();
        /// <summary>For tests: which pieces two cities do not share.</summary>
        public static List<string> Compare(Sync a, Sync b) { var l = new List<string>(); foreach (var k in a.Everything().Concat(b.Everything()).Distinct()) { var x = a.Read(k); var y = b.Read(k); if (Hash(x) != Hash(y)) l.Add($"{k.K} {(k.K == Shard.Sect ? ((Sect)k.Id).ToString() : k.Id)}: {(x == null ? "missing at the host" : y == null ? "missing at the guest" : $"{x.Length} and {y.Length} bytes")}"); } return l; }
        /// <summary>For tests: where two pieces part, and how long each kind takes to read.</summary>
        public static string Detail(Sync a, Sync b, Shard kind, int id) { var x = a.Read(new(kind, id)); var y = b.Read(new(kind, id)); if (x == null || y == null) return "missing"; var l = new List<string>(); for (int i = 0; i < Math.Max(x.Length, y.Length) && l.Count < 12; i++) if (i >= x.Length || i >= y.Length || x[i] != y[i]) l.Add($"{i}:{(i < x.Length ? x[i] : -1)}/{(i < y.Length ? y[i] : -1)}"); return string.Join(" ", l); }
        public string Times() { var d = new Dictionary<Shard, (int n, double ms)>(); foreach (var k in Everything()) { long t = System.Diagnostics.Stopwatch.GetTimestamp(); Read(k); double ms = System.Diagnostics.Stopwatch.GetElapsedTime(t).TotalMilliseconds; var (n, m) = d.GetValueOrDefault(k.K); d[k.K] = (n + 1, m + ms); } return string.Join(", ", d.Select(x => $"{x.Key} {x.Value.n:N0} in {x.Value.ms:0} ms")); }
        /// <summary>For tests: everything the host shows but players cannot change.</summary>
        public byte[] Show(Sect s) => Read(new(Shard.Sect, (int)s)); public int Waiting => _wait.Count;
    }

    /// <summary>The people the players know, as another player has them. Whoever is known here already stays the same one, so an open panel keeps showing them.</summary>
    void MergeFriends(BinaryReader r)
    {
        var old = Friends.ToDictionary(k => (k.P.Seed, k.Met), k => k); Friends.Clear(); _knownAt.Clear(); ReadFriends(r); for (int i = 0; i < Friends.Count; i++)
        {
            var n = Friends[i]; if (!old.TryGetValue((n.P.Seed, n.Met), out var k)) continue; var p = k.P; var q = n.P; p.Home = q.Home; p.Index = q.Index; p.Work = q.Work; p.Age = q.Age; p.Since = q.Since; p.Retired = q.Retired; p.Wealth = q.Wealth; p.Job = q.Job; p.Car = q.Car; k.Seen = n.Seen; k.Born = n.Born; k.Moved = n.Moved; k.JobSince = n.JobSince; k.GoneSince = n.GoneSince; k.Keep = n.Keep; k.Kids = n.Kids; k.Address = n.Address; k.WorkName = n.WorkName; k.Gone = n.Gone; k.Life.Clear(); k.Life.AddRange(n.Life); Friends[i] = k; if (k.Gone == "") _knownAt[(p.Home, p.Index)] = k;
        }
    }
}