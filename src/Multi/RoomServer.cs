using System;
using System.Buffers;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace CityGame;

/// <summary>
/// The room server: it lists open cities, brings host and guest together and passes on what they send each other, so only this one computer needs an open port. It also offers the newest version of the game.
/// It knows nothing about cities and runs none. Compiled into the game (for the tests) and into the small program in server/; it uses nothing from the engine.
///
/// A connection starts with one line, fields parted by tabs, first "CityRooms2" (NEWEST and GET also with "CityRooms1", so that games up to 6.0.1 still get the new version; rooms they do not):
///   LIST                                          answer: ROOM code city who players most version, one line each, then END
///   OPEN public|private key city who version most answer: OPENED code most (players allowed here). The line stays: the host says STATE players city or PING, the server says KNOCK token, PING, or MOST n when that number changes
///   JOIN code                                     answer: GO, and from then on it is the line to the host; or NO reason
///   TAKE token                                    the host picks up a guest who knocked. Answer: GO or NO
///   NEWEST                                        answer: NEWEST and the signed note about the newest version (base64), or NONE
///   GET file offset                               answer: SEND bytes, then the file from there on; or NO reason
/// LIST, OPEN and JOIN are for those who know the password of the server, if it has one: the server says WELCOME, or ASK and a random word. The visitor then answers KEY and what the password,
/// that word and the first line give together (Proof), so the password itself never travels. After that WELCOME, or NO PASSWORD, and only then the answer.
/// </summary>
public sealed class RoomServer : IDisposable
{
    public const string Hello = "CityRooms2", Old = "CityRooms1"; public const int Port = 27540; const string Letters = "ABCDEFGHJKMNPQRSTUVWXYZ23456789"; const int Buffer = 65536;
    /// <summary>How many players one city may have on this server: whoever runs it decides (players.txt). Asked for when a room opens and every few seconds after, so a change counts for open rooms too. The game can't do more than Top.</summary>
    public Func<int> Players = () => Usual; public const int Usual = 3 /* what games know that hear no number */, Start = 4 /* what players.txt begins with */, Top = 8; int Allowed() => Math.Clamp(Players(), 2, Top); public TimeSpan Beats = TimeSpan.FromSeconds(10);
    /// <summary>What the password gives (SecretOf). Null: everybody may open rooms and join.</summary>
    public readonly byte[] Secret;
    /// <summary>The password in the form that both sides work with. Slow on purpose, so that trying out many takes long. Capital letters and spaces around it do not matter.</summary>
    public static byte[] SecretOf(string password) { string p = (password ?? "").Trim().ToLowerInvariant(); return p == "" ? null : Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(p), Encoding.UTF8.GetBytes("City Game rooms"), 200000, HashAlgorithmName.SHA256, 32); }
    public static string Proof(byte[] secret, string word, string line) => Convert.ToHexString(HMACSHA256.HashData(secret, Encoding.UTF8.GetBytes(word + (char)10 + line)));
    /// <summary>What one visitor and all of them together may do.</summary>
    public int MostLines = 600, MostFrom = 32, MostRooms = 200, MostRoomsFrom = 5, MostAMinute = 120, MostWrong = 12, MostLoads = 8; /// <summary>Behind some VPNs everybody seems to come from one address: then the limits for one visitor are those for all, or a few players would lock out the rest.</summary>
    public void OneAddress() { MostFrom = MostLines; MostRoomsFrom = MostRooms; MostAMinute = 1500; MostWrong = 60; }
    readonly HashSet<string> _seen = new(); /* only counted, never shown */ long _told = -600000; /// <summary>From how many different addresses visitors have come since the start.</summary>
    public int Addresses { get { lock (_seen) return _seen.Count; } }
    void Refused(string what) { long now = Environment.TickCount64; if (now - Interlocked.Read(ref _told) < 600000) return; Interlocked.Exchange(ref _told, now); _log($"turned somebody away: {what}. Visitors so far came from {Addresses} address{(Addresses == 1 ? ": if a VPN makes them all look like one, start the server with --one-address" : "es")}"); }
    public TimeSpan Quiet = TimeSpan.FromSeconds(40), Pick = TimeSpan.FromSeconds(15);

    sealed class Room { public string Code, City, Who, Version, From; public bool Public; public int Players = 1, Most = Usual, Asked = Usual, Waiting; public NetworkStream S; public readonly SemaphoreSlim Pen = new(1, 1); public CancellationTokenSource Off = new(); }
    sealed class Guest { public string Code; public readonly TaskCompletionSource<NetworkStream> Came = new(TaskCreationOptions.RunContinuationsAsynchronously); public readonly TaskCompletionSource Done = new(TaskCreationOptions.RunContinuationsAsynchronously); }
    sealed class Visitor { public int Lines, Rooms, Calls, Wrong; public long Minute; }
    readonly ConcurrentDictionary<string, Room> _rooms = new(); readonly ConcurrentDictionary<string, Guest> _guests = new(); readonly Dictionary<string, Visitor> _from = new(); readonly TcpListener _door; readonly CancellationTokenSource _off = new(); int _lines, _loads; readonly Action<string> _log;
    /// <summary>The newest version, once it is here in full and checked: the signed note, and which files belong to it.</summary>
    public volatile Offer Newest; public sealed record Offer(byte[] Note, Dictionary<string, string> Files);
    public int At { get; } public int Rooms => _rooms.Count; public int Lines => Volatile.Read(ref _lines); long _passed; public long Passed => Interlocked.Read(ref _passed);

    public RoomServer(int port = Port, bool home = false, Action<string> log = null, byte[] secret = null)
    {
        _log = log ?? (_ => { }); Secret = secret; if (home) _door = new TcpListener(IPAddress.Loopback, port); else _door = TcpListener.Create(port); _door.Start(64); At = ((IPEndPoint)_door.LocalEndpoint).Port; _ = Open();
    }
    public void Dispose() { _off.Cancel(); _door.Stop(); }

    /// <summary>The code of a room follows from the host's secret key, so a host that was cut off gets the same one again, also from a server that was started anew.</summary>
    public static string CodeOf(string key) { var h = SHA256.HashData(Encoding.UTF8.GetBytes("city room " + key)); ulong n = BitConverter.ToUInt64(h); var c = new char[6]; for (int i = 0; i < 6; i++) { c[i] = Letters[(int)(n % (ulong)Letters.Length)]; n /= (ulong)Letters.Length; } return new string(c); }
    /// <summary>A code as somebody types it: small letters, a dash or spaces do not matter. Null when it is none.</summary>
    public static string Code(string s) { s = new string((s ?? "").Where(c => c != '-' && c != ' ').ToArray()).ToUpperInvariant(); return s.Length == 6 && s.All(Letters.Contains) ? s : null; }
    static string Clean(string s, int most) { s = new string((s ?? "").Where(c => !char.IsControl(c)).ToArray()).Trim(); return s.Length > most ? s[..most] : s; }

    async Task Open()
    {
        while (!_off.IsCancellationRequested) try { var t = await _door.AcceptTcpClientAsync(_off.Token); _ = Serve(t); }
            catch (OperationCanceledException) { return; } catch (ObjectDisposedException) { return; } catch (Exception e) { if (_off.IsCancellationRequested) return; _log("could not take a connection: " + e.Message); await Task.Delay(200); }
    }
    static string Who(TcpClient t) { var a = (t.Client.RemoteEndPoint as IPEndPoint)?.Address ?? IPAddress.None; if (a.IsIPv4MappedToIPv6) a = a.MapToIPv4(); if (a.AddressFamily != AddressFamily.InterNetworkV6) return a.ToString(); return Convert.ToHexString(a.GetAddressBytes(), 0, 8); /* one home has a whole range of these */ }
    T With<T>(string from, Func<Visitor, T> f) { lock (_from) { if (!_from.TryGetValue(from, out var v)) _from[from] = v = new(); long m = Environment.TickCount64 / 60000; if (v.Minute != m) { v.Minute = m; v.Calls = v.Wrong = 0; if (_from.Count > 5000) foreach (var k in _from.Where(x => x.Value.Lines == 0 && x.Value.Minute != m).Select(x => x.Key).ToList()) _from.Remove(k); } return f(v); } }

    async Task Serve(TcpClient t)
    {
        string from; try { from = Who(t); } catch { t.Dispose(); return; }
        if (Interlocked.Increment(ref _lines) > MostLines || !With(from, v => { v.Lines++; return v.Lines <= MostFrom && ++v.Calls <= MostAMinute; })) { Refused("too many connections from one address"); Leave(); return; } lock (_seen) if (_seen.Count < 10000) _seen.Add(from);
        try
        {
            t.NoDelay = true; var s = t.GetStream(); string line; using (var c = Until(TimeSpan.FromSeconds(10))) line = await ReadLine(s, 600, c.Token); var p = (line ?? "").Split('\t'); if (p.Length < 2 || p[0] != Hello && p[0] != Old) return; bool rooms = p[1] is "LIST" or "OPEN" or "JOIN";
            if (rooms && p[0] == Old) { await Write(s, p[1] == "LIST" ? "ROOM\tUPDATE\tUpdate the game first\tthe button is on the title screen\t1\t3\tnew\nEND" : "NO\tUpdate the game first, with the button on the title screen"); await Hush(t, s); return; } if (rooms && !await Welcome(t, s, line, from)) return;
            switch (p[1])
            {
                case "LIST": { var b = new StringBuilder(); foreach (var r in _rooms.Values.Where(r => r.Public).OrderBy(r => r.Players >= r.Most).ThenBy(r => r.City).Take(100)) b.Append($"ROOM\t{r.Code}\t{r.City}\t{r.Who}\t{r.Players}\t{r.Most}\t{r.Version}\n"); await Write(s, b + "END"); await Hush(t, s); break; }
                case "OPEN" when p.Length >= 8: await Host(s, p, from); break;
                case "JOIN" when p.Length >= 3: await Join(t, s, p[2], from); break;
                case "TAKE" when p.Length >= 3: if (!_guests.TryRemove(p[2], out var g) || !g.Came.TrySetResult(s)) { await Write(s, "NO\tThe guest has gone"); await Hush(t, s); } else await g.Done.Task; break;
                case "NEWEST": await Write(s, Newest is { } n ? "NEWEST\t" + Convert.ToBase64String(n.Note) : "NONE"); await Hush(t, s); break;
                case "GET" when p.Length >= 4: await Give(t, s, p[2], p[3]); break;
            }
        }
        catch (Exception e) when (e is IOException or OperationCanceledException or SocketException or ObjectDisposedException or InvalidDataException) { }
        catch (Exception e) { _log("a connection ended badly: " + e); }
        finally { Leave(); }
        void Leave() { Interlocked.Decrement(ref _lines); With(from, v => v.Lines--); t.Dispose(); }
    }
    async Task<bool> Welcome(TcpClient t, NetworkStream s, string line, string from)
    {
        if (Secret == null) { await Write(s, "WELCOME"); return true; } async Task<bool> No(string why) { await Write(s, "NO\t" + why); await Hush(t, s); return false; } if (With(from, v => v.Wrong >= MostWrong)) { Refused("too many wrong tries from one address"); return await No("Too many wrong tries. Wait a minute"); }
        string word = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)), said; await Write(s, "ASK\t" + word); using (var c = Until(TimeSpan.FromSeconds(10))) said = await ReadLine(s, 200, c.Token); if (said == null) return false;
        if (said.StartsWith("KEY\t") && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(said[4..]), Encoding.UTF8.GetBytes(Proof(Secret, word, line)))) { await Write(s, "WELCOME"); return true; } With(from, v => ++v.Wrong); return await No("PASSWORD");
    }
    CancellationTokenSource Until(TimeSpan t) { var c = CancellationTokenSource.CreateLinkedTokenSource(_off.Token); c.CancelAfter(t); return c; }
    async Task Write(NetworkStream s, string line) { using var c = Until(TimeSpan.FromSeconds(15)); await s.WriteAsync(Encoding.UTF8.GetBytes(line + "\n"), c.Token); }
    /// <summary>Says that nothing more comes and waits a moment for the other side to hang up: otherwise the last words can get lost.</summary>
    async Task Hush(TcpClient t, NetworkStream s) { t.Client.Shutdown(SocketShutdown.Send); var b = new byte[256]; using var c = Until(TimeSpan.FromSeconds(3)); try { while (await s.ReadAsync(b, c.Token) > 0) { } } catch (Exception e) when (e is IOException or OperationCanceledException) { } }
    /// <summary>One line, letter by letter: what follows it may be the first bytes of something else.</summary>
    public static async Task<string> ReadLine(Stream s, int most, CancellationToken c) { var l = new List<byte>(); var b = new byte[1]; while (true) { if (await s.ReadAsync(b, c) == 0) return null; if (b[0] == '\n') return Encoding.UTF8.GetString(l.ToArray()); if (l.Count >= most) throw new InvalidDataException("a line that is too long"); l.Add(b[0]); } }

    async Task Host(NetworkStream s, string[] p, string from)
    {
        if (p[3].Length is < 20 or > 100) { await Write(s, "NO\tThe key is too short"); return; }
        var r = new Room { Public = p[2] == "public", Code = CodeOf(p[3]), City = Clean(p[4], 40), Who = Clean(p[5], 24), Version = Clean(p[6], 24), Asked = int.TryParse(p[7], out int most) ? Math.Clamp(most, 2, Top) : Usual, S = s, From = from }; r.Most = Math.Min(r.Asked, Allowed()); if (r.City == "") r.City = "A city"; if (r.Who == "") r.Who = "Player";
        if (_rooms.Count >= MostRooms || !With(from, v => { if (v.Rooms >= MostRoomsFrom) return false; v.Rooms++; return true; })) { Refused("too many rooms"); await Write(s, "NO\tThe server has no room left"); return; }
        try
        {
            _rooms.AddOrUpdate(r.Code, r, (_, old) => { old.Off.Cancel(); return r; }); // the same key: the host is back before the server noticed that it was gone
            await Tell(r, $"OPENED\t{r.Code}\t{r.Most}"); _log($"{(r.Public ? "public" : "private")} room opened, {_rooms.Count} in all; visitors from {Addresses} address{(Addresses == 1 ? "" : "es")} so far"); _ = Beat(r);
            while (true) { string l; using (var c = CancellationTokenSource.CreateLinkedTokenSource(_off.Token, r.Off.Token)) { c.CancelAfter(Quiet); l = await ReadLine(s, 400, c.Token); } if (l == null) break; var q = l.Split('\t'); if (q[0] == "STATE" && q.Length >= 3) { if (int.TryParse(q[1], out int n)) r.Players = Math.Clamp(n, 1, Top); if (Clean(q[2], 40) is { Length: > 0 } city) r.City = city; } }
        }
        finally { r.Off.Cancel(); _rooms.TryRemove(new KeyValuePair<string, Room>(r.Code, r)); With(from, v => v.Rooms--); _log($"room closed, {_rooms.Count} left"); }
    }
    async Task Tell(Room r, string line) { await r.Pen.WaitAsync(_off.Token); try { await Write(r.S, line); } finally { r.Pen.Release(); } }
    async Task Beat(Room r) { try { while (!r.Off.IsCancellationRequested) { await Task.Delay(Beats, r.Off.Token); int most = Math.Min(r.Asked, Allowed()); if (most != r.Most) { r.Most = most; await Tell(r, "MOST\t" + most); } else await Tell(r, "PING"); } } catch (Exception) { r.Off.Cancel(); } }

    async Task Join(TcpClient t, NetworkStream s, string code, string from)
    {
        async Task No(string why) { await Write(s, "NO\t" + why); await Hush(t, s); }
        if (With(from, v => v.Wrong >= MostWrong)) { Refused("too many wrong codes from one address"); await No("Too many wrong codes. Wait a minute"); return; }
        if (Code(code) is not { } k || !_rooms.TryGetValue(k, out var r)) { With(from, v => ++v.Wrong); await No("There is no room with this code. It may be closed"); return; }
        if (r.Players >= r.Most) { await No("The city is full"); return; } if (Interlocked.Increment(ref r.Waiting) > 6) { Interlocked.Decrement(ref r.Waiting); await No("Too many are waiting at this city. Try again in a moment"); return; }
        string token = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)); var g = new Guest { Code = k }; _guests[token] = g; NetworkStream host = null;
        try
        {
            try { await Tell(r, "KNOCK\t" + token); host = await g.Came.Task.WaitAsync(Pick, _off.Token); } catch (Exception e) when (e is TimeoutException or IOException or ObjectDisposedException or OperationCanceledException) { _guests.TryRemove(token, out _); if (!g.Came.TrySetCanceled() && g.Came.Task.IsCompletedSuccessfully) host = g.Came.Task.Result; } finally { Interlocked.Decrement(ref r.Waiting); }
            if (host == null) { await No("The host does not answer"); return; }
            await Write(host, "GO"); await Write(s, "GO"); await Task.WhenAll(Pass(s, host), Pass(host, s));
        }
        finally { g.Done.TrySetResult(); }
    }
    /// <summary>Passes on what comes, no faster than the other side takes it. When one side has said everything the other may still finish.</summary>
    async Task Pass(NetworkStream a, NetworkStream b)
    {
        var buf = ArrayPool<byte>.Shared.Rent(Buffer); using var c = CancellationTokenSource.CreateLinkedTokenSource(_off.Token);
        try { while (true) { c.CancelAfter(Quiet); int n = await a.ReadAsync(buf.AsMemory(0, Buffer), c.Token); if (n == 0) { b.Socket.Shutdown(SocketShutdown.Send); return; } c.CancelAfter(TimeSpan.FromSeconds(60)); await b.WriteAsync(buf.AsMemory(0, n), c.Token); Interlocked.Add(ref _passed, n); } }
        catch (Exception e) when (e is IOException or OperationCanceledException or SocketException or ObjectDisposedException) { a.Close(); b.Close(); }
        finally { ArrayPool<byte>.Shared.Return(buf); }
    }

    async Task Give(TcpClient t, NetworkStream s, string name, string from)
    {
        if (Newest is not { } o || !o.Files.TryGetValue(name, out string path) || !long.TryParse(from, out long at)) { await Write(s, "NO\tThis file is not here any more"); await Hush(t, s); return; }
        if (Interlocked.Increment(ref _loads) > MostLoads) { Interlocked.Decrement(ref _loads); await Write(s, "NO\tMany are getting the new version right now. Try again in a few minutes"); await Hush(t, s); return; }
        var buf = ArrayPool<byte>.Shared.Rent(Buffer); try
        {
            using var f = new FileStream(path, FileMode.Open, System.IO.FileAccess.Read, FileShare.Read | FileShare.Delete, Buffer, true); if (at < 0 || at > f.Length) at = 0; f.Position = at; await Write(s, $"SEND\t{f.Length - at}"); int n; while ((n = await f.ReadAsync(buf.AsMemory(0, Buffer), _off.Token)) > 0) { using var c = Until(TimeSpan.FromSeconds(60)); await s.WriteAsync(buf.AsMemory(0, n), c.Token); } await Hush(t, s);
        }
        finally { ArrayPool<byte>.Shared.Return(buf); Interlocked.Decrement(ref _loads); }
    }
}
