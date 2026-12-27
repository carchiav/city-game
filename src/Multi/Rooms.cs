using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>What the game asks of the room server (RoomServer.cs says how they talk).</summary>
public static class Rooms
{
    public sealed record Room(string Code, string City, string Who, int Players, int Most, string Version);
    /// <summary>Something the server said that the player should read.</summary>
    public class Says : Exception { public Says(string s) : base(s) { } }
    /// <summary>The server wants its password: none is known here, or it is not the right one.</summary>
    public sealed class Locked : Says { public readonly bool Wrong; public Locked(bool wrong) : base(wrong ? "That is not the password of the room server" : "The room server needs its password") => Wrong = wrong; }
    /// <summary>What the password gives, once the player has typed it (RoomServer.SecretOf). The password itself is not kept.</summary>
    public static volatile byte[] Secret;
    /// <summary>For tests: this server and no other.</summary>
    public static string Use; static string _built;
    /// <summary>The address that came with the game: rooms.txt is put in when the game is exported and is not in the source.</summary>
    public static string Built { get { if (_built != null) return _built; _built = ""; if (Godot.FileAccess.FileExists("res://rooms.txt")) using (var f = Godot.FileAccess.Open("res://rooms.txt", Godot.FileAccess.ModeFlags.Read)) _built = Session.Clean(f?.GetLine() ?? "", 200); return _built; } }
    public static string Server => Use ?? (Settings.Rooms != "" ? Settings.Rooms : Session.Home ? "" : Built);
    /// <summary>A code as people read it: ABC-DEF.</summary>
    public static string Pretty(string code) => code is { Length: 6 } ? code[..3] + "-" + code[3..] : code;
    static string Safe(string s) => Session.Clean(s, 60);

    /// <summary>The ordinary address first: where the newer kind (IPv6) is only half there, nobody should have to wait for it.</summary>
    static async Task<TcpClient> Dial(string host, int port)
    {
        try
        {
            using var c = new CancellationTokenSource(9000); var all = System.Net.IPAddress.TryParse(host, out var one) ? new[] { one } : await System.Net.Dns.GetHostAddressesAsync(host, c.Token);
            foreach (var a in all.OrderBy(x => x.AddressFamily == AddressFamily.InterNetworkV6).Take(4)) { var t = new TcpClient(a.AddressFamily) { NoDelay = true }; try { using var each = CancellationTokenSource.CreateLinkedTokenSource(c.Token); each.CancelAfter(4000); await t.ConnectAsync(a, port, each.Token); return t; } catch (Exception e) when (e is SocketException or OperationCanceledException) { t.Dispose(); } }
        }
        catch (Exception e) when (e is SocketException or OperationCanceledException or ArgumentException) { }
        throw new Says("The room server does not answer");
    }
    /// <summary>Calls the server and says one line. Where rooms are concerned the server may ask for its password first.</summary>
    public static async Task<(TcpClient t, NetworkStream s)> Call(string server, string line)
    {
        string host = server.Trim(); int port = RoomServer.Port, k = host.LastIndexOf(':'); if (k > 0 && host.IndexOf(':') == k && int.TryParse(host[(k + 1)..], out int q) && q is > 0 and < 65536) (host, port) = (host[..k], q); if (host == "") throw new Says("No room server is set");
        var t = await Dial(host, port); try { using var c = new CancellationTokenSource(8000); var s = t.GetStream(); bool news = line == "NEWEST" || line.StartsWith("GET\t"); string first = (news ? RoomServer.Old : RoomServer.Hello) + "\t" + line; await s.WriteAsync(Encoding.UTF8.GetBytes(first + "\n"), c.Token); if (news || line.StartsWith("TAKE\t")) return (t, s);
            string l = await RoomServer.ReadLine(s, 400, c.Token) ?? throw new Says("The room server is older than this game. Whoever runs it has to update it"); if (l.StartsWith("ASK\t")) { if (Secret is not { } key) throw new Locked(false); await s.WriteAsync(Encoding.UTF8.GetBytes("KEY\t" + RoomServer.Proof(key, l[4..], first) + "\n"), c.Token); l = await RoomServer.ReadLine(s, 400, c.Token); } if (l == "NO\tPASSWORD") throw new Locked(true); if (l != "WELCOME") throw new Says(l?.StartsWith("NO\t") == true ? Safe(l[3..]) : "The room server gave an odd answer"); return (t, s); }
        catch (Exception e) { t.Dispose(); if (e is Says) throw; throw new Says("The room server does not answer"); }
    }
    public static async Task<string[]> Hear(NetworkStream s, int wait = 8000, int most = 8000)
    {
        try { using var c = new CancellationTokenSource(wait); return (await RoomServer.ReadLine(s, most, c.Token) ?? throw new Says("The room server hung up")).Split('\t'); } catch (Exception e) when (e is IOException or OperationCanceledException or InvalidDataException) { throw new Says("The room server does not answer"); }
    }
    public static async Task<List<Room>> List(string server)
    {
        var (t, s) = await Call(server, "LIST"); using (t) { var l = new List<Room>(); while (l.Count < 200) { var p = await Hear(s); if (p[0] != "ROOM") break; if (p.Length >= 7 && RoomServer.Code(p[1]) is { } code && int.TryParse(p[4], out int n) && int.TryParse(p[5], out int most)) l.Add(new(code, Session.Clean(p[2], 40), Session.Clean(p[3], 24), n, most, Session.Clean(p[6], 24))); } return l; }
    }
    static async Task<Link> Line(string server, string ask, int wait) { var (t, s) = await Call(server, ask); try { var p = await Hear(s, wait); if (p[0] != "GO") throw new Says(p.Length > 1 && p[0] == "NO" ? Safe(p[1]) : "The room server gave an odd answer"); return new Link(t); } catch { t.Dispose(); throw; } }
    /// <summary>The line to the host of a room. From here on it is as if the two were connected directly.</summary>
    public static Task<Link> Join(string server, string code) => Line(server, "JOIN\t" + code, 25000);
    public static Task<Link> Take(string server, string token) => Line(server, "TAKE\t" + token, 10000);
    public static async Task<UpdateNote> Newest(string server) { var (t, s) = await Call(server, "NEWEST"); using (t) { var p = await Hear(s); try { return p[0] == "NEWEST" && p.Length > 1 ? UpdateNote.Read(Convert.FromBase64String(p[1])) : null; } catch (FormatException) { return null; } } }
}

/// <summary>Keeps a room open while the host plays: tells the server who is there, picks up guests who knock, and comes back with the same code when the line was cut.</summary>
public sealed class RoomLine : IDisposable
{
    readonly CancellationTokenSource _off = new(); readonly string _server, _key = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(20)), _who, _version; readonly int _asks; volatile int _most = Session.Usual; volatile string _city; volatile int _players = 1, _taking; readonly Action<Link> _guest;
    public bool Public { get; } public string Code { get; } /// <summary>Null while all is well, else what is wrong, for the host to read.</summary>
    public string Trouble => _trouble; volatile string _trouble = "Opening the room"; /// <summary>The server does not take the password that is known here.</summary>
    public volatile bool Locked, Wrong; public bool Up => _trouble == null; /// <summary>Counts up with every change.</summary>
    public int Changes => _changes; volatile int _changes;
    public RoomLine(string server, bool open, string city, string who, string version, int most, Action<Link> guest) { (_server, Public, _city, _who, _version, _asks, _guest) = (server, open, One(city), One(who), version, most, guest); Code = RoomServer.CodeOf(_key); _ = Task.Run(Keep); }
    static string One(string s) => (s ?? "").Replace('\t', ' ').Replace('\n', ' ');
    /// <summary>How many players the server allows in one city.</summary>
    public int Most => _most; void Allow(string[] p, int at) { int n = p.Length > at && int.TryParse(p[at], out int x) ? Math.Clamp(x, 2, _asks) : Session.Usual; if (n == _most) return; _most = n; Interlocked.Increment(ref _changes); }
    public void Set(int players, string city) { _players = players; _city = One(city); }
    void Now(string trouble) { if (_trouble == trouble) return; _trouble = trouble; Interlocked.Increment(ref _changes); }
    async Task Keep()
    {
        int wait = 2; while (!_off.IsCancellationRequested) // a room that was cut off opens again
        {
            try
            {
                var (t, s) = await Rooms.Call(_server, $"OPEN\t{(Public ? "public" : "private")}\t{_key}\t{_city}\t{_who}\t{_version}\t{_asks}"); using (t) using (_off.Token.Register(t.Dispose))
                {
                    var p = await Rooms.Hear(s); if (p[0] != "OPENED") throw new Rooms.Says(p.Length > 1 ? p[1] : "The room server gave an odd answer"); Allow(p, 2); Locked = false; Now(null); wait = 2; using var end = CancellationTokenSource.CreateLinkedTokenSource(_off.Token); var tell = Tell(s, end.Token);
                    try { while (true) { p = await Rooms.Hear(s, 30000); if (p[0] == "KNOCK" && p.Length > 1) _ = Take(p[1]); else if (p[0] == "MOST") Allow(p, 1); } } finally { end.Cancel(); await tell; }
                }
            }
            catch (Exception e) { if (_off.IsCancellationRequested) return; Wrong = e is Rooms.Locked { Wrong: true }; Locked = e is Rooms.Locked; if (Locked) { Now(e.Message); var was = Rooms.Secret; /* nothing to try again before the player types another one */ try { while (Rooms.Secret == was) await Task.Delay(300, _off.Token); } catch (OperationCanceledException) { return; } Locked = false; Now("Checking the password"); wait = 2; continue; } Now((e is Rooms.Says ? e.Message : "The line to the room server was cut") + ". Trying again"); }
            try { await Task.Delay(wait * 1000, _off.Token); } catch (OperationCanceledException) { return; } wait = Math.Min(30, wait * 2);
        }
    }
    async Task Tell(NetworkStream s, CancellationToken c) { try { while (true) { await s.WriteAsync(Encoding.UTF8.GetBytes($"STATE\t{_players}\t{_city}\n"), c); int told = _players; /* somebody who leaves makes room at once, so they can come straight back */ for (int i = 0; i < 20 && _players == told; i++) await Task.Delay(150, c); } } catch (Exception) { } }
    async Task Take(string token) { if (Interlocked.Increment(ref _taking) <= 6) try { var l = await Rooms.Take(_server, token); if (_off.IsCancellationRequested) l.Dispose(); else _guest(l); } catch (Exception) { } Interlocked.Decrement(ref _taking); }
    public void Dispose() => _off.Cancel();
}
