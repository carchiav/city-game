using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace CityGame;

public enum Msg : byte { Hello = 1, Wait, No, City, Ready, Diff, Traffic, Ask, Fix, Here, Ghost, Wish, News, Who, Bye, Ping, Say, Piece }

/// <summary>One connection between two players. Sending, receiving, packing and unpacking happen on two threads of its own, so a slow line never holds up the game. Whoever has not been let in yet can only send a few short messages.</summary>
public sealed class Link : IDisposable
{
    readonly TcpClient _tcp; readonly BlockingCollection<(Msg m, byte[] b)> _out = new(); readonly ConcurrentQueue<(Msg m, byte[] b)> _in = new(); long _waiting, _sent, _got; int _strange; volatile bool _dead;
    /// <summary>Set once the player has been let in, or by whoever joins.</summary>
    public volatile bool Trusted; public string Why { get; private set; } public bool Dead => _dead; /// <summary>Bytes that wait to be sent.</summary>
    public long Waiting => Interlocked.Read(ref _waiting); public long Sent => Interlocked.Read(ref _sent); public long Got => Interlocked.Read(ref _got); public string From { get; }
    const int Short = 4096, Most = 256 << 20; const long MostOpen = 1L << 30; const int Silence = 25000;
    public Link(TcpClient tcp)
    {
        _tcp = tcp; tcp.NoDelay = true; From = (tcp.Client.RemoteEndPoint as IPEndPoint)?.Address.ToString() ?? ""; var s = tcp.GetStream(); s.ReadTimeout = Silence; s.WriteTimeout = 60000; new Thread(() => Write(s)) { IsBackground = true, Name = "players out" }.Start(); new Thread(() => Read(s)) { IsBackground = true, Name = "players in" }.Start();
    }
    public static async Task<Link> To(string host, int port) { var t = new TcpClient(); try { using var c = new CancellationTokenSource(8000); await t.ConnectAsync(host, port, c.Token); return new Link(t); } catch { t.Dispose(); throw; } }
    /// <summary>Pieces of the city that have not gone out yet.</summary>
    public int Pieces => _pieces; int _pieces;
    public void Send(Msg m, byte[] b) { if (_dead) return; if (m == Msg.Piece) Interlocked.Increment(ref _pieces); Interlocked.Add(ref _waiting, b.Length); try { _out.Add((m, b)); } catch (InvalidOperationException) { } }
    public bool Next(out Msg m, out byte[] b) { if (_in.TryDequeue(out var x)) { (m, b) = x; return true; } m = default; b = null; return false; }
    /// <summary>For tests: a line that carries only so many bytes a second.</summary>
    public static int Slow;
    void Write(NetworkStream s)
    {
        try
        {
            var head = new byte[6]; while (!_dead)
            {
                if (!_out.TryTake(out var x, 2000)) { if (_out.IsCompleted) break; x = (Msg.Ping, Array.Empty<byte>()); } var p = x.b; head[5] = 0; if (p.Length > 200 && x.m != Msg.Piece /* packed already */ && Wire.Pack(p, x.m != Msg.Traffic) is { } z && z.Length < p.Length) { p = z; head[5] = 1; }
                BitConverter.TryWriteBytes(head, p.Length); head[4] = (byte)x.m; s.Write(head); for (int at = 0; at < p.Length && !_dead; at += 65536) { s.Write(p, at, Math.Min(65536, p.Length - at)); if (Slow > 0) Thread.Sleep((int)(65536000L / Slow)); } /* in pieces: the time limit is for each */ if (x.m == Msg.Piece) Interlocked.Decrement(ref _pieces); Interlocked.Add(ref _sent, p.Length + 6); Interlocked.Add(ref _waiting, -x.b.Length);
            }
            if (_out.IsCompleted && !_dead) _tcp.Client?.Shutdown(SocketShutdown.Send);
        }
        catch (Exception e) { End(e.Message); }
    }
    void Read(NetworkStream s)
    {
        try
        {
            var head = new byte[6]; while (!_dead)
            {
                if (s.ReadAtLeast(head, 6, false) < 6) { End(""); return; } /* the other one has hung up */ int n = BitConverter.ToInt32(head); if (n < 0 || n > (Trusted ? Most : Short)) throw new InvalidDataException("a message that is too long"); var b = new byte[n]; s.ReadExactly(b); Interlocked.Add(ref _got, n + 6); var m = (Msg)head[4]; if (m == Msg.Ping) continue; if (!Trusted && ++_strange > 4) throw new InvalidDataException("too many messages");
                if (m == Msg.Piece) { if (Trusted && n > 0 && _parcels.TryGetValue(b[0], out var whole)) whole.Take(b); continue; } if (head[5] == 1) b = Wire.Open(b, 0, Trusted ? MostOpen : Short * 4);
                if (m == Msg.City && Trusted && b.Length > 9) { if (_parcels.TryGetValue(b[0], out var old)) old.Fail("the host sent another city"); _parcels[b[0]] = new Parcel(BitConverter.ToInt32(b, 1), BitConverter.ToInt32(b, 5)); } _in.Enqueue((m, b));
            }
        }
        catch (Exception e) { End(e is EndOfStreamException ? "" : e.Message); }
    }
    readonly ConcurrentDictionary<byte, Parcel> _parcels = new(); /// <summary>The city of this turn that is coming in; whoever has read it says Done.</summary>
    public Parcel Coming(byte turn) { if (!_parcels.TryGetValue(turn, out var p)) return null; if (_dead) p.Fail("the connection was lost"); return p; } public void Done(byte turn) => _parcels.TryRemove(turn, out _);
    void End(string why) { if (_dead) return; Why = why; _dead = true; foreach (var p in _parcels.Values) p.Fail("the connection was lost"); try { _tcp.Close(); } catch { } }
    /// <summary>Lets what waits go out first, for a moment, then hangs up.</summary>
    public void Dispose() { try { _out.CompleteAdding(); } catch { } _ = Task.Run(async () => { await Task.Delay(1500); End(""); }); }
}

/// <summary>Finds open cities in the same network: whoever wants to join calls out, and every host answers with its city.</summary>
public sealed class Finder : IDisposable
{
    public const int Port = 27519; const string Call = "CityGame?"; readonly UdpClient _u; volatile bool _off; readonly Func<string> _tell; readonly ConcurrentDictionary<string, (string city, string who, int players, int most, string version, DateTime at)> _found = new(); int _port;
    /// <summary>A host that answers. What it says: port, players, version, name of the player, name of the city, most players.</summary>
    public Finder(Func<string> tell, bool home) { _tell = tell; _u = new UdpClient(); _u.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true); _u.Client.Bind(new IPEndPoint(home ? IPAddress.Loopback : IPAddress.Any, Port)); _ = Listen(); }
    public Finder(bool home) { _u = new UdpClient(new IPEndPoint(home ? IPAddress.Loopback : IPAddress.Any, 0)) { EnableBroadcast = true }; _ = Listen(); _ = Ask(home); }
    async Task Listen()
    {
        while (!_off) try
            {
                var r = await _u.ReceiveAsync(); if (r.Buffer.Length > 600) continue; string s = Encoding.UTF8.GetString(r.Buffer); if (_tell != null) { if (s == Call) { var b = Encoding.UTF8.GetBytes(_tell()); await _u.SendAsync(b, r.RemoteEndPoint); } continue; }
                var p = s.Split('\n'); if (p.Length < 6 || p[0] != "CityGame!" || !int.TryParse(p[1], out _port) || !int.TryParse(p[2], out int n)) continue; _found[$"{r.RemoteEndPoint.Address}:{_port}"] = (Session.Clean(p[5], 40), Session.Clean(p[4], 24), n, p.Length > 6 && int.TryParse(p[6], out int most) ? most : Session.Usual, Session.Clean(p[3], 16), DateTime.UtcNow);
            }
            catch (ObjectDisposedException) { return; } catch { if (_off) return; await Task.Delay(200); }
    }
    async Task Ask(bool home)
    {
        var b = Encoding.UTF8.GetBytes(Call); while (!_off) { foreach (var a in home ? new[] { IPAddress.Loopback } : Around().Append(IPAddress.Broadcast).Append(IPAddress.Loopback)) try { await _u.SendAsync(b, new IPEndPoint(a, Port)); } catch { } await Task.Delay(2000); }
    }
    static IEnumerable<UnicastIPAddressInformation> Mine() { try { return NetworkInterface.GetAllNetworkInterfaces().Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback).OrderByDescending(n => n.GetIPProperties().GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork)).SelectMany(n => n.GetIPProperties().UnicastAddresses).Where(a => a.Address.AddressFamily == AddressFamily.InterNetwork).ToList(); } catch { return Array.Empty<UnicastIPAddressInformation>(); } }
    static IEnumerable<IPAddress> Around() { foreach (var a in Mine()) { var i = a.Address.GetAddressBytes(); var m = a.IPv4Mask.GetAddressBytes(); for (int k = 0; k < 4; k++) i[k] |= (byte)~m[k]; yield return new IPAddress(i); } }
    /// <summary>The address of this computer in its own network, for the others to type in.</summary>
    public static string Here() => Mine().Select(a => a.Address.ToString()).FirstOrDefault(a => !a.StartsWith("169.254.")) ?? "127.0.0.1";
    public List<(string at, string city, string who, int players, int most, string version)> Found => _found.Where(x => DateTime.UtcNow - x.Value.at < TimeSpan.FromSeconds(7)).OrderBy(x => x.Key.StartsWith("127.") ? 1 : 0).DistinctBy(x => (x.Value.city, x.Value.who)).Select(x => (x.Key, x.Value.city, x.Value.who, x.Value.players, x.Value.most, x.Value.version)).OrderBy(x => x.city).ToList();
    public void Dispose() { _off = true; _u.Dispose(); }
}