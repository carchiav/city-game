using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>
/// The host counts the traffic of the whole map and sends the result, so everybody sees the same numbers on every road and the other computers are spared the heaviest work there is. With
/// City.GuestsCount they count for themselves instead: less to send, but more to do for each of them, and the numbers may differ a little.
/// </summary>
public sealed partial class City
{
    byte[] _sent;
    /// <summary>A finished count from the host. It arrives in the city the way one counted here does, a piece a frame.</summary>
    public void TakeTraffic(byte[] data) { if (Guest && !GuestsCount) _sent = data; }
    /// <summary>True when the host's count stands in for one of our own.</summary>
    bool HostCounts() { if (!Guest || GuestsCount) return false; if (_sent is { } d && _traffic == null && _arriving.Count == 0) { _sent = null; _traffic = Task.Run(() => ReadTraffic(d)); } return true; }
    /// <summary>The count as it stands, written down on another thread.</summary>
    public Task<byte[]> SendTraffic() { var t = Traffic; if (!Counted || t.Cars0 == null) return null; int[] a = new int[t.EdgeId.Length], b = new int[a.Length]; for (int i = 0; i < a.Length; i++) (a[i], b[i]) = Net.Edges.TryGetValue(t.EdgeId[i], out var e) ? (e.A.Id, e.B.Id) : (-1, -1); return Task.Run(() => WriteTraffic(t, a, b)); }
    /// <summary>The roads at every junction, the busiest first. Most trips go on by one of the first two, so a way takes hardly more than a bit a road.</summary>
    static Dictionary<int, List<int>> Fans(TrafficResult t, int[] a, int[] b)
    {
        var d = new Dictionary<int, List<int>>(); void At(int n, int e) { if (n < 0) return; if (!d.TryGetValue(n, out var l)) d[n] = l = new(); if (!l.Contains(e)) l.Add(e); } for (int i = 0; i < a.Length; i++) { At(a[i], i); At(b[i], i); }
        var busy = new float[a.Length]; for (int i = 0; i < busy.Length; i++) busy[i] = Wire.Rounded(t.Cars0[i]) + Wire.Rounded(t.Cars1[i]); foreach (var l in d.Values) l.Sort((x, y) => busy[x] != busy[y] ? busy[y].CompareTo(busy[x]) : x.CompareTo(y)); return d;
    }

    static void Numbers(Wire f, TrafficResult t)
    {
        f.Many(ref t.EdgeId); f.Many(ref t.NodeId); f.Many(ref t.NodeAt); f.Many(ref t.NodeLegs); f.Many(ref t.LotId); f.Many(ref t.StopId); f.Many(ref t.HoodChoke);
        foreach (int w in new[] { 0, 1 }) { f.Many(ref w == 0 ? ref t.Cars0 : ref t.Cars1); f.Many(ref w == 0 ? ref t.Trucks0 : ref t.Trucks1); f.Many(ref w == 0 ? ref t.Walk0 : ref t.Walk1); } f.Many(ref t.Commute); f.Many(ref t.Freight); f.Many(ref t.Riders); f.Many(ref t.Search); f.Many(ref t.ParkDay); f.Many(ref t.ParkNight); f.Many(ref t.Turn); f.Many(ref t.Waits); f.Many(ref t.LotDay); f.Many(ref t.LotNight); f.Many(ref t.StopOn); f.Many(ref t.StopOff); f.Many(ref t.StopFull);
        f.Many(ref t.Jobless); f.Many(ref t.JobsNear); f.Many(ref t.FlowAll); f.Many(ref t.FlowWork); f.Many(ref t.FlowRide); f.Many(ref t.FlowCar); f.Many(ref t.HoodTime); f.Many(ref t.HoodLate); f.Many(ref t.HoodEmpty); f.Many(ref t.HoodExit); f.Many(ref t.HoodMode);
        t.Why ??= new float[6][]; for (int i = 0; i < 6; i++) f.Many(ref t.Why[i]); bool pass = t.Pass != null; f.X(ref pass); if (pass) { t.Pass ??= new float[2][]; f.Many(ref t.Pass[0]); f.Many(ref t.Pass[1]); } f.X(ref t.Passing); f.X(ref t.JoblessAvg); f.X(ref t.AvgCommuteMin); f.X(ref t.WalkShare); f.X(ref t.BusShare); f.X(ref t.CarShare); f.X(ref t.RailShare); f.X(ref t.OnBus); f.X(ref t.Millis);
        var k = f.Reads ? null : t.HoodAt.Keys.ToArray(); var v = f.Reads ? null : t.HoodAt.Values.ToArray(); f.Many(ref k); f.Many(ref v); if (f.Reads) for (int i = 0; i < k.Length; i++) t.HoodAt[k[i]] = v[i];
    }
    /// <summary>Rounds a count the way it travels (one part in 65,000), so that the host sees the very numbers the others get.</summary>
    static void AsSent(TrafficResult t) { var f = new Wire(); Numbers(f, t); Numbers(new Wire(f.Bytes), t); foreach (var x in t.Trips) { x.Weight = Wire.Rounded(x.Weight); x.Meters = Wire.Rounded(x.Meters); x.Seconds = Wire.Rounded(x.Seconds); } }
    static byte[] WriteTraffic(TrafficResult t, int[] na, int[] nb)
    {
        var f = new Wire(); Numbers(f, t); f.Many(ref na); f.Many(ref nb); var fans = Fans(t, na, nb); var at = new Dictionary<int, int>(t.EdgeId.Length); for (int i = 0; i < t.EdgeId.Length; i++) at[t.EdgeId[i]] = i; var trips = t.Trips; int n = trips.Count; f.W.Write(n);
        int[] from = new int[n], to = new int[n], len = new int[n], st = new int[n], ot = new int[n]; float[] weight = new float[n], met = new float[n], sec = new float[n]; byte[] kind = new byte[n], more = new byte[n]; var way = new List<byte>(n * 32); var odd = new List<int>();
        for (int i = 0; i < n; i++) { var x = trips[i]; var es = x.Edges; var ds = x.Dirs; int m = Math.Min(es.Length, ds.Length); (from[i], to[i], len[i], st[i], ot[i], weight[i], met[i], sec[i]) = (x.From, x.To, m, x.Station, x.Other, x.Weight, x.Meters, x.Seconds); kind[i] = (byte)((byte)x.Mode | (byte)x.Purpose << 3 | x.Wealth << 6); more[i] = (byte)((x.Back ? 1 : 0) | (x.Ride ? 2 : 0) | (x.Ends ? 4 : 0) | (x.Through ? 8 : 0)); int node = -1, last = -1; for (int k = 0; k < m; k++) { int e = at.GetValueOrDefault(es[k]), d = ds[k] & 1, step = -1; if (node >= 0 && fans.TryGetValue(node, out var fan)) { step = 0; foreach (int o in fan) { if (o == e) break; if (o != last) step++; } if (e == last || step > 120 || (d == 0 ? na[e] : nb[e]) != node) step = -1; } if (step < 0) { way.Add(255); odd.Add(e << 1 | d); } else way.Add((byte)(step << 1 | d)); node = d == 0 ? nb[e] : na[e]; last = e; } }
        f.Many(ref from); f.Many(ref to); f.Many(ref len); f.Many(ref st); f.Many(ref ot); f.Many(ref weight); f.Many(ref met); f.Many(ref sec); f.W.Write(kind); f.W.Write(more); f.W.Write(way.Count); f.W.Write(way.ToArray()); var od = odd.ToArray(); f.Many(ref od); return f.Bytes;
    }
    static TrafficResult ReadTraffic(byte[] data)
    {
        var f = new Wire(data); var t = new TrafficResult(); Numbers(f, t); int[] na = null, nb = null, odd = null; f.Many(ref na); f.Many(ref nb); var fans = Fans(t, na, nb); int n = f.Count(0, 1 << 22); int[] from = null, to = null, len = null, st = null, ot = null; float[] weight = null, met = null, sec = null; f.Many(ref from); f.Many(ref to); f.Many(ref len); f.Many(ref st); f.Many(ref ot); f.Many(ref weight); f.Many(ref met); f.Many(ref sec); var kind = f.R.ReadBytes(n); var more = f.R.ReadBytes(n); int q = f.Count(0, 1 << 26); var b = f.R.ReadBytes(q); f.Many(ref odd); int p = 0, op = 0;
        for (int i = 0; i < n; i++)
        {
            var x = new Trip { From = from[i], To = to[i], Station = st[i], Other = ot[i], Weight = weight[i], Meters = met[i], Seconds = sec[i], Mode = (Mode)(kind[i] & 7), Purpose = (Purpose)(kind[i] >> 3 & 7), Wealth = (byte)(kind[i] >> 6), Back = (more[i] & 1) > 0, Ride = (more[i] & 2) > 0, Ends = (more[i] & 4) > 0, Through = (more[i] & 8) > 0, Edges = new int[len[i]], Dirs = new byte[len[i]] };
            int node = -1, last = -1; for (int k = 0; k < len[i]; k++, p++) { int e, d = b[p] & 1; if (b[p] == 255) { int w = odd[op++]; e = w >> 1; d = w & 1; } else { int step = b[p] >> 1; e = -1; foreach (int o in fans[node]) if (o != last && step-- == 0) { e = o; break; } } x.Edges[k] = t.EdgeId[e]; x.Dirs[k] = (byte)d; node = d == 0 ? nb[e] : na[e]; last = e; } t.Trips.Add(x); var map = x.Mode == Mode.Walk ? t.WalkTrips : x.Mode == Mode.Bus ? t.BusTrips : t.CarTrips; foreach (int id in x.Edges) { if (!map.TryGetValue(id, out var l)) map[id] = l = new(); l.Add(x); }
        }
        return t;
    }

    /// <summary>With several players each gives out numbers of its own for what it builds.</summary>
    public void TakeSeat(int seat, int seats) { Net.Seat = Rail.Seat = seat; Net.Seats = Rail.Seats = seats; }
    int Fresh(int next) => Net.Seats < 2 ? next : next + ((Net.Seat - next) % Net.Seats + Net.Seats) % Net.Seats;

    // ------------------------------------------------------------ taking back only one's own

    /// <summary>
    /// Before anything of another player comes in, every step this player can still take back is boiled down to what it changed itself. Up to then a step only remembers how the whole network was.
    /// </summary>
    void SealUndo()
    {
        if (!Shared) return; foreach (var u in _group == null ? _undo.ToArray() : _undo.Append(_group).ToArray())
        {
            if (u.Roads != null) { var d = Net.Since(u.Roads); if (!d.Empty) u.RoadParts.Add(d); u.Roads = null; } if (u.Tracks != null) { var d = Rail.Since(u.Tracks); if (!d.Empty) u.TrackParts.Add(d); u.Tracks = null; } u.Heights.Seal(Hf); if (!u.Sealed) { u.Sealed = true; foreach (var (at, _, _) in u.Zoned) if (Zones.CellAt(at) is { } cell) u.ZonedNow[at] = (cell.Zone, cell.Only); }
        }
    }
    /// <summary>The step a player is in the middle of goes on from how the city is now.</summary>
    void ReopenGroup() { if (Shared && _group is { Roads: null } g) { g.Roads = Net.Take(); g.Tracks = Rail.Take(); g.Sealed = false; } }
}