using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// Wildfires. The fire runs from square to square (16 m) over grass, brush and trees: with the dry wind from the east, faster uphill, not over water, wide roads and lots, less where it burned before.
/// It catches the buildings beside it, flying embers start it again further on, and every fire station that works holds some of the edge, first where homes are in its way.
/// One step is a quarter of an event hour. The map of what burns and what has burned (Scars) is all that the picture and the other players need.
/// </summary>
public sealed partial class City
{
    /// <summary>What a square says: 0 nothing, Cleared: crews have cleared it, up to Char: black ground, which grows green again over two years, more than that: it burns now.</summary>
    public const byte Cleared = 1, Char = 200; public const int ScarSide = 64; public const float FireStep = 0.25f;
    /// <summary>Burned land in pieces of 1,024 m, 64 by 64 squares each.</summary>
    public readonly Dictionary<int, byte[]> Scars = new(); public int ScarsVersion; double _faded; bool ScarsFade => Scars.Count > 0; static int ScarTiles => W.SimN / ScarSide;
    byte ScarAt(int x, int z) => Scars.TryGetValue(z / ScarSide * ScarTiles + x / ScarSide, out var t) ? t[z % ScarSide * ScarSide + x % ScarSide] : (byte)0;
    void Scar(int c, byte v) { int x = c % W.SimN, z = c / W.SimN, k = z / ScarSide * ScarTiles + x / ScarSide; if (!Scars.TryGetValue(k, out var t)) Scars[k] = t = new byte[ScarSide * ScarSide]; t[z % ScarSide * ScarSide + x % ScarSide] = v; }
    /// <summary>Every fourth date the ground is a little greener.</summary>
    void FadeScars(bool date)
    {
        if (!date || Scars.Count == 0 || Trouble is { Kind: Doom.Wildfire, Stage: < Disaster.Told } || Day - _faded < 4) return; _faded = Day; foreach (var (k, t) in Scars.ToArray()) { bool any = false; for (int i = 0; i < t.Length; i++) { if (t[i] > Char) t[i] = Char; else if (t[i] > 0) t[i] = t[i] == Cleared ? (byte)0 : (byte)(t[i] - 1); any |= t[i] > 0; } if (!any) Scars.Remove(k); } ScarsVersion++;
    }

    // ------------------------------------------------------------ what there is to burn

    readonly Dictionary<int, (float[] fuel, int[] road)> _fuel = new();
    /// <summary>How much there is to burn on a square: 0 nothing, 0.25 dry grass, 1 thick brush or trees.</summary>
    float Fuel(int x, int z)
    {
        if (x < 0 || z < 0 || x >= W.SimN || z >= W.SimN) return 0; int k = z / 8 * (W.SimN / 8) + x / 8; if (!_fuel.TryGetValue(k, out var f)) _fuel[k] = f = FuelOf(x / 8, z / 8); float v = f.fuel[z % 8 * 8 + x % 8]; if (v <= 0) return 0; byte s = ScarAt(x, z); if (s == Cleared) return 0; return s > Char ? v : v * (1 - 0.9f * s / Char);
    }
    (float[], int[]) FuelOf(int cx, int cz)
    {
        const float S = 16; var fuel = new float[64]; var road = new int[64]; var cover = new int[64]; Vector2 o = new(cx * 128, cz * 128); var box = new Rect2(o, new Vector2(128, 128)); void Mark(Vector2 p, int id) { int x = (int)MathF.Floor((p.X - o.X) / 4), z = (int)MathF.Floor((p.Y - o.Y) / 4); if (x < 0 || z < 0 || x > 31 || z > 31) return; int c = z / 4 * 8 + x / 4; cover[c] |= 1 << (z % 4 * 4 + x % 4); if (id != 0 && (road[c] == 0 || id < road[c])) road[c] = id; }
        foreach (var e in Net.EdgesIn(box)) { if (e.T.IsSubway || e.AnyBridge) continue; float half = Math.Max(1.5f, e.T.Half); for (float s = 0; s <= e.Length; s += 3) { var p = e.C.At(s); if (!box.Grow(half).HasPoint(p)) continue; var d = e.C.Dir(s); for (float w = -half; w <= half; w += 3) Mark(p + new Vector2(-d.Y, d.X) * w, e.T.IsPath ? 0 : e.Id); } }
        foreach (var b in BuildingsIn(box)) { var g = b.Box.Intersection(box); for (float z = o.Y + 2 + 4 * MathF.Floor((g.Position.Y - o.Y) / 4); z < g.End.Y + 2; z += 4) for (float x = o.X + 2 + 4 * MathF.Floor((g.Position.X - o.X) / 4); x < g.End.X + 2; x += 4) if (Poly.Contains(b.Ground, new Vector2(x, z), 0.5f)) Mark(new Vector2(x, z), 0); }
        for (int i = 0; i < 64; i++) { float x = o.X + (i % 8 + 0.5f) * S, z = o.Y + (i / 8 + 0.5f) * S; fuel[i] = W.Inside(x, z) && Hf.Sample(x, z) > 0.3f ? 0.25f : 0; }
        int ch = TreeField.ChunkIndex(o.X + 64, o.Y + 64); foreach (var t in Trees.Chunks[ch]) { int x = Math.Clamp((int)((t.X - o.X) / S), 0, 7), z = Math.Clamp((int)((t.Z - o.Y) / S), 0, 7); if (fuel[z * 8 + x] > 0) fuel[z * 8 + x] += t.Kind switch { 8 => 0.30f, 4 => 0.25f, 3 => 0.35f, 6 => 0.40f, _ => 0.20f }; }
        for (int i = 0; i < 64; i++) { float open = 1 - System.Numerics.BitOperations.PopCount((uint)cover[i]) / 16f; fuel[i] = open < 0.45f ? 0 : Math.Min(1, fuel[i]) * open; if (fuel[i] < 0.08f) fuel[i] = 0; } return (fuel, road);
    }
    /// <summary>Whether a wildfire could begin here.</summary>
    public bool Burns(Vector2 p) { if (!W.Inside(p.X, p.Y)) return false; int cx = (int)(p.X / 128), cz = (int)(p.Y / 128), x = (int)(p.X / 16) % 8, z = (int)(p.Y / 16) % 8; if (_burnsAt != (cx, cz, RoadsVersion, Buildings.Count)) { _burnsAt = (cx, cz, RoadsVersion, Buildings.Count); _burns = FuelOf(cx, cz).Item1; } return _burns[z * 8 + x] > 0 && ScarAt((int)(p.X / 16), (int)(p.Y / 16)) is 0 or (> Cleared and < 120); }
    (int, int, int, int) _burnsAt; float[] _burns;
    /// <summary>A place outside town with homes downwind of it. Null when there is none.</summary>
    Vector2? FireSpot(int seed, Vector2? near)
    {
        var wind = WindOf(seed); var side = new Vector2(-wind.Y, wind.X); for (int i = 0; i < 600; i++) { var p = new Vector2((float)Luck(seed + 40, i), (float)Luck(seed + 41, i)) * W.Size; if (!W.Inside(p.X, p.Y) || Hf.Sample(p.X, p.Y) < 0.3f || BuildingsIn(new Rect2(p, Vector2.Zero).Grow(250)).Any()) continue; int homes = 0; for (int k = 0; k < 7 && homes < 12; k++) homes += BuildingsIn(new Rect2(p + wind * (600 + 300 * k), Vector2.Zero).Grow(200)).Count(); if (homes >= 12 && Burns(p) && Wide(p)) { _fuel.Clear(); return p; } } _fuel.Clear(); return null;
    }
    /// <summary>Whether at least 25 acres hang together here, or the fire would go out at once.</summary>
    bool Wide(Vector2 p) { int n = W.SimN, first = (int)(p.Y / 16) * n + (int)(p.X / 16); var seen = new HashSet<int> { first }; var q = new Queue<int>(); q.Enqueue(first); while (q.TryDequeue(out int c)) { if (seen.Count >= 400) return true; for (int k = 0; k < 4; k++) { int x = c % n + Around[k].x, z = c / n + Around[k].z; if (Fuel(x, z) > 0 && seen.Add(z * n + x)) q.Enqueue(z * n + x); } } return false; }
    public Vector2? FireSpotForTest(int seed) => FireSpot(seed, null); public void Tidy(double hour) { TroubledNow(); Calmly(() => { Trouble.Stage = Disaster.Passing; FireRun(hour, () => true); }); }
    /// <summary>Where the wind blows to: from the east, give or take 25 degrees.</summary>
    public static Vector2 WindOf(int seed) { float a = MathF.PI + (float)(Luck(seed + 42, 7) - 0.5) * 0.87f; return new Vector2(MathF.Cos(a), MathF.Sin(a)); }

    // ------------------------------------------------------------ how it spreads

    /// <summary>For the five strengths: metres that the front runs in an event hour, and how long and narrow the wind makes it. The fire knows only sixteen directions, which makes a long ellipse too thin: these are rounder than the real 0.80 to 0.96, so that as much burns as should.</summary>
    static readonly float[] Head = { 100, 180, 300, 450, 600 }, Narrow = { 0.78f, 0.83f, 0.885f, 0.917f, 0.927f }; static float Of(float[] a, float strength) { float s = Math.Clamp(strength, 1, 5) - 1; int i = Math.Min(3, (int)s); return Mathf.Lerp(a[i], a[i + 1], s - i); }
    static readonly (int x, int z)[] Around = { (1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (1, -1), (-1, 1), (-1, -1), (2, 1), (2, -1), (-2, 1), (-2, -1), (1, 2), (1, -2), (-1, 2), (-1, -2) };
    readonly PriorityQueue<int, (float, int)> _next = new(); readonly Dictionary<int, float> _due = new(); readonly Queue<(int c, int step)> _hot = new(); readonly SortedDictionary<int, (float fuel, int until)> _close2 = new(); readonly SortedDictionary<int, float> _houses2 = new(); int _step, _burned; float _held, _water; byte _phase; readonly List<int> _new = new(); Vector2 _wind;
    /// <summary>Buildings that burn in a wildfire now. For the picture, on every computer.</summary>
    public readonly List<int> Aflame = new(); public int BurnedSquares => _burned; public const double MoreCrews = 400000; public const int MostBurned = 58600; /* for tests: nothing but the spreading itself */ public bool BareFire;

    void FireClear() { _next.Clear(); _due.Clear(); _hot.Clear(); _close2.Clear(); _houses2.Clear(); _new.Clear(); Aflame.Clear(); _fuel.Clear(); _step = 0; _burned = 0; _held = _water = 0; _phase = 0; }
    bool FireBegin(Disaster d) { if (!Burns(d.At)) return false; FireClear(); _wind = BareFire ? new Vector2(-1, 0) : WindOf(d.Seed); d.Ends = d.Strikes + 12 + 4 * d.Strength; int c = (int)(d.At.Y / 16) * W.SimN + (int)(d.At.X / 16); Kindle(c, 0); return true; }
    void Kindle(int c, float t) { if (_due.TryGetValue(c, out float was) && was <= t) return; _due[c] = t; _next.Enqueue(c, (t, c)); }
    /// <summary>For Beat: what the fire did since the last beat is done before the city goes on, so that the two take the same turns at every speed.</summary>
    void FireFirst() { if (Trouble is { Kind: Doom.Wildfire, Stage: Disaster.Struck or Disaster.Passing }) Calmly(() => FireRun(Day * 2 + 0.5, () => true)); }

    void FireRun(double hour, Func<bool> room)
    {
        using var _lapse = Lapse("disaster wildfire"); var d = Trouble; if (d.Letter > 0) return; while (d.Strikes + (_step - (_phase == 2 ? 1 : 0) + 0.5) * FireStep < hour)
        {
            float t = (_step + (_phase == 2 ? 0 : 1)) * FireStep, last = (float)(d.Ends - d.Strikes); if (_phase == 0) { int n = 0; while (_next.TryPeek(out int c, out var at) && at.Item1 <= Math.Min(t, last) && _burned < MostBurned) { _next.Dequeue(); if (_due.TryGetValue(c, out float best) && best == at.Item1) { _due[c] = -1; Catch(c, at.Item1, d); } if ((++n & 3) == 0 && !room()) return; } _phase = 1; if (!room()) return; }
            if (_phase == 1) { _step++; if (!BareFire) { Embers(d, t); Homes(d, t); } _phase = 2; if (!room()) return; } if (!BareFire) Crews(d); _phase = 0; while (_hot.TryPeek(out var h) && _step - h.step >= 1) { _hot.Dequeue(); int age = _step - h.step; Scar(h.c, age >= 5 ? Char : (byte)(256 - age)); if (age < 5) { _cool.Enqueue(h); } } while (_cool.Count > 0) _hot.Enqueue(_cool.Dequeue()); _new.Clear(); ScarsVersion++;
            Aflame.Clear(); Aflame.AddRange(_houses2.Keys); bool goes = t < last && _burned < MostBurned && _due.Any(x => x.Value >= 0); if (!goes && _houses2.Count == 0 && _hot.Count == 0) { FireOut(d); return; } if (!room()) return;
        }
    }
    readonly Queue<(int c, int step)> _cool = new();
    void FireOut(Disaster d) { foreach (var t in Scars.Values) for (int i = 0; i < t.Length; i++) if (t[i] > Char) t[i] = Char; int gone = _burned; FireClear(); _burned = gone; _faded = Day; d.Ends = Day * 2; d.Letter = Day * 2 + 1; if (d.Damaged > 0) Sadden(d); Paper(d); ScarsVersion++; _jobs.Enqueue(StartTraffic); TroubleChanged?.Invoke(); }

    /// <summary>A square catches fire, and it is worked out when it reaches the squares around it.</summary>
    void Catch(int c, float t, Disaster d)
    {
        int n = W.SimN, x = c % n, z = c / n; float f = Fuel(x, z); if (f <= 0 || ScarAt(x, z) >= Char) return; Scar(c, 255); _hot.Enqueue((c, _step)); _new.Add(c); _burned++; var here = new Vector2(x + 0.5f, z + 0.5f) * 16; float y = Hf.Sample(here.X, here.Y), head = Of(Head, d.Strength), e = Of(Narrow, d.Strength);
        foreach (var (dx, dz) in Around)
        {
            int nx = x + dx, nz = z + dz; float g = Fuel(nx, nz); if (g <= 0 || ScarAt(nx, nz) >= Char) continue; int q = nz * n + nx; if (_due.TryGetValue(q, out float was) && was < 0) continue;
            // Nothing slips through between two squares that do not burn.
            if (dx != 0 && dz != 0) { if (Math.Abs(dx) == 1 && Math.Abs(dz) == 1) { if (Fuel(x + dx, z) <= 0 && Fuel(x, z + dz) <= 0) continue; } else if (Math.Abs(dx) == 2) { if (Fuel(x + dx / 2, z) <= 0 || Fuel(x + dx / 2, z + dz) <= 0) continue; } else if (Fuel(x, z + dz / 2) <= 0 || Fuel(x + dx, z + dz / 2) <= 0) continue; }
            var way = new Vector2(dx, dz); float far = way.Length() * 16, rise = Hf.Sample(here.X + dx * 16, here.Y + dz * 16) - y, slope = Math.Clamp(MathF.Exp(0.069f * Mathf.RadToDeg(MathF.Atan2(rise, far))), 0.5f, 3); float v = head * (0.5f + 0.25f * (f + g)) * slope * (1 - e) / (1 - e * way.Normalized().Dot(_wind)); Kindle(q, t + far / v);
        }
        if (BareFire) return; foreach (var b in BuildingsIn(new Rect2(here, Vector2.Zero).Grow(8 + 30))) { if (b.Harm >= 1 || b.Base || _houses2.ContainsKey(b.Id)) continue; float was = _close2.TryGetValue(b.Id, out var o) ? o.fuel : 0; _close2[b.Id] = (Math.Max(was, f), _step + 5); }
        int road = _fuel[z / 8 * (n / 8) + x / 8].road[z % 8 * 8 + x % 8]; if (road != 0 && Net.Edges.TryGetValue(road, out var way2) && way2.ShutFor <= 0) Block(way2, 2, false, null);
    }
    /// <summary>The wind carries embers 100 to 400 m ahead: into the next canyon, or onto a roof.</summary>
    void Embers(Disaster d, float t)
    {
        int n = W.SimN; double p = 0.02 * (d.Strength < 2.5f ? 0.3 : 1); if (t > d.Ends - d.Strikes) return; foreach (int c in _new)
        {
            if (Luck(d.Seed + 50, c) >= p) continue; float far = 100 + 300 * (float)Luck(d.Seed + 51, c), turn = (float)(Luck(d.Seed + 52, c) - 0.5) * 0.6f; var at = new Vector2(c % n + 0.5f, c / n + 0.5f) * 16 + _wind.Rotated(turn) * far; if (!W.Inside(at.X, at.Y)) continue; int x = (int)(at.X / 16), z = (int)(at.Y / 16); if (Fuel(x, z) > 0 && ScarAt(x, z) < Char) Kindle(z * n + x, t + 0.5f); else if (BuildingAt(at) is { } b && b.Harm < 1) _close2[b.Id] = (0.5f, _step + 3);
        }
    }
    /// <summary>Buildings catch fire from the brush beside them and from the house next door, and burn down in twelve event hours when nobody comes.</summary>
    void Homes(Disaster d, float t)
    {
        int most = Math.Max(3, (int)(_grown.Count * (d.ByHand ? 0.08 : 0.02))); foreach (int id in _close2.Where(x => x.Value.until < _step).Select(x => x.Key).ToArray()) _close2.Remove(id);
        void Light(Building b, double p, int salt) { if (_houses2.Count + d.Destroyed >= most || b.State is BuildState.Construction || _houses2.ContainsKey(b.Id) || b.Harm >= HurtFrom || MostHarm(b) <= 0) return; if (b.Spec.Stage >= 4) p *= 0.4; if (Luck(d.Seed + 60 + _step * 131 + salt, b.Id) < p) _houses2[b.Id] = 0.05f; }
        foreach (var (id, (fuel, _)) in _close2.ToArray()) if (Buildings.TryGetValue(id, out var b)) Light(b, 1 - Math.Exp(-0.35 * fuel * FireStep), 0); foreach (var (id, harm) in _houses2.ToArray()) if (harm > 0.15f && t <= d.Ends - d.Strikes && Buildings.TryGetValue(id, out var b)) foreach (var o in BuildingsIn(b.Box.Grow(9)).OrderBy(o => o.Id)) if (o != b) Light(o, 0.036 * FireStep, id % 997 + 7);
        foreach (var (id, was) in _houses2.ToArray()) { if (!Buildings.TryGetValue(id, out var b)) { _houses2.Remove(id); continue; } float now = was + FireStep / 12; if ((int)(now / 0.15f) != (int)(was / 0.15f) || now >= 1) Harm(b, Math.Min(1, now), Doom.Wildfire, d); if (now >= 1 || b.Harm >= 1) _houses2.Remove(id); else _houses2[id] = now; }
    }
    /// <summary>The stations within 4 km send a third of their crews. Each holds 120 m of the edge in an event hour, less in a strong wind, first where homes stand downwind, and saves one or two burning houses. Crews from other cities make it more than twice as much.</summary>
    void Crews(Disaster d) /* those from outside need two hours to get here */
    {
        float n = 0; foreach (var s in AllFireHouses()) if (s.State == BuildState.Active && s.Harm < HurtFrom && Buildings.ContainsKey(s.Id) && s.Center.DistanceTo(d.At) < 4000) n += Fund(s.Civic) / 3; n = Math.Min(n, 5); if (d.Help && d.Strikes + _step * FireStep > d.HelpAt + 2) n = n * 2 + 2; if (n <= 0 || _step < 6) return; _water = Math.Min(_water + 1.5f * n * FireStep, 12); _held = Math.Min(_held + 120 * n * (1.2f - 0.17f * d.Strength) * FireStep / 16, 60);
        while (_water >= 1 && _houses2.Count > 0) { int save = _houses2.OrderBy(x => x.Value).ThenBy(x => x.Key).First().Key; float harm = _houses2[save]; _houses2.Remove(save); _water -= 1; if (Buildings.TryGetValue(save, out var b)) Harm(b, Math.Max(harm, 0.2f), Doom.Wildfire, d); }
        if (_held < 1) return; float t = _step * FireStep; int sn = W.SimN; var edge = _due.Where(x => x.Value >= 0 && x.Value < t + 1.5f).OrderBy(x => x.Value).ThenBy(x => x.Key).Take(240).Select(x => (c: x.Key, when: x.Value, home: BuildingsIn(new Rect2(new Vector2(x.Key % sn + 0.5f, x.Key / sn + 0.5f) * 16 + _wind * 100, Vector2.Zero).Grow(100)).Any())).OrderBy(x => x.home ? 0 : 1).ThenBy(x => x.when).ThenBy(x => x.c).ToArray(); foreach (var (c, _, _) in edge) { if (_held < 1) break; _held -= 1; _due[c] = -1; Scar(c, Cleared); }
    }
    /// <summary>The one thing the player can do while it burns: pay for crews from other cities.</summary>
    public void SendHelp() { if (Wishes(Wish.Trouble, "help") || Trouble is not { Kind: Doom.Wildfire, Help: false, Stage: < Disaster.Told }) return; Trouble.HelpAt = EventHour; if (!Free) Money -= MoreCrews; TroubleChanged?.Invoke(); }

    // ------------------------------------------------------------ saved and shared

    int[] _packed; int _packedAt = -1; /// <summary>The scars as numbers: the piece, then how many squares in a row have which value.</summary>
    int[] Packed() { if (_packedAt == ScarsVersion && _packed != null) return _packed; _packedAt = ScarsVersion; var l = new List<int>(); foreach (var (k, t) in Scars.OrderBy(x => x.Key)) { l.Add(-1 - k); for (int i = 0; i < t.Length;) { int j = i; while (j < t.Length && t[j] == t[i]) j++; l.Add((j - i) << 8 | t[i]); i = j; } } return _packed = l.ToArray(); }
    void Unpack(int[] l, int mx = 0, int mz = 0) { Scars.Clear(); byte[] t = null; int i = 0; foreach (int v in l) if (v < 0) { int k = -1 - v; i = 0; t = new byte[ScarSide * ScarSide]; Scars[k] = t; } else if (t != null) for (int n = v >> 8; n > 0 && i < t.Length; n--) t[i++] = (byte)v; ScarsVersion++; }
    void WriteFire(BinaryWriter w)
    {
        w.Write((byte)1); w.Write(W.SimN); w.Write(_faded); w.Write(Scars.Count); foreach (var (k, t) in Scars.OrderBy(x => x.Key)) { w.Write((short)(k % ScarTiles)); w.Write((short)(k / ScarTiles)); w.Write(t); } bool on = Trouble is { Kind: Doom.Wildfire, Stage: < Disaster.Told }; w.Write(on); w.Write(Trouble?.HelpAt ?? 0); w.Write(_burned); if (!on) return;
        void Cell(int c) { w.Write((short)(c % W.SimN)); w.Write((short)(c / W.SimN)); } w.Write(_wind.X); w.Write(_wind.Y); w.Write(_step); w.Write(_held); w.Write(_water); w.Write(_phase); w.Write(_due.Count); foreach (var (c, t) in _due.OrderBy(x => x.Key)) { Cell(c); w.Write(t); } w.Write(_hot.Count); foreach (var (c, s) in _hot) { Cell(c); w.Write(s); } w.Write(_new.Count); foreach (int c in _new) Cell(c); w.Write(_close2.Count); foreach (var (id, x) in _close2) { w.Write(id); w.Write(x.fuel); w.Write(x.until); } w.Write(_houses2.Count); foreach (var (id, x) in _houses2) { w.Write(id); w.Write(x); }
    }
    void ReadFire(BinaryReader r)
    {
        if (r.ReadByte() == 0) return; r.ReadInt32(); _faded = r.ReadDouble(); int mx = (int)MathF.Round(SaveGame.Move.X / 16), mz = (int)MathF.Round(SaveGame.Move.Y / 16); for (int n = r.ReadInt32(); n > 0; n--) { int x = r.ReadInt16() + mx / ScarSide, z = r.ReadInt16() + mz / ScarSide; var t = r.ReadBytes(ScarSide * ScarSide); if (x >= 0 && z >= 0 && x < ScarTiles && z < ScarTiles) Scars[z * ScarTiles + x] = t; } ScarsVersion++; bool on = r.ReadBoolean(); double help = r.ReadDouble(); if (Trouble != null) Trouble.HelpAt = help; _burned = r.ReadInt32(); if (!on) return;
        int Cell() { int x = r.ReadInt16() + mx, z = r.ReadInt16() + mz; return z * W.SimN + x; } _wind = new Vector2(r.ReadSingle(), r.ReadSingle()); _step = r.ReadInt32(); _held = r.ReadSingle(); _water = r.ReadSingle(); _phase = r.ReadByte(); for (int n = r.ReadInt32(); n > 0; n--) { int c = Cell(); float t = r.ReadSingle(); _due[c] = t; if (t >= 0) _next.Enqueue(c, (t, c)); } for (int n = r.ReadInt32(); n > 0; n--) { int c = Cell(); _hot.Enqueue((c, r.ReadInt32())); } for (int n = r.ReadInt32(); n > 0; n--) _new.Add(Cell()); for (int n = r.ReadInt32(); n > 0; n--) { int id = r.ReadInt32(); _close2[id] = (r.ReadSingle(), r.ReadInt32()); } for (int n = r.ReadInt32(); n > 0; n--) { int id = r.ReadInt32(); _houses2[id] = r.ReadSingle(); } Aflame.AddRange(_houses2.Keys);
    }
    void FireWire(Wire f)
    {
        int[] map = f.Reads ? null : Packed(), on = f.Reads ? null : Aflame.ToArray(); f.Many(ref map); f.Many(ref on); f.X(ref _burned); if (!f.Reads) return; if (_packed == null || !map.AsSpan().SequenceEqual(_packed)) { Unpack(map); _packed = map; _packedAt = ScarsVersion; } Aflame.Clear(); Aflame.AddRange(on);
    }
}