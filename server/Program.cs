using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using CityGame;

// The room server for City Game (src/Multi/RoomServer.cs), and the part that keeps the newest version of the game, and of this program, at hand (Shelf.cs).
//   CityRooms [--port 27540] [--files folder] [--repo owner/name] [--password file] [--every minutes] [--one-address]
//   CityRooms --try address:port          from any computer: does the server answer there, which version does it offer, does it ask for a password?
// The password is the first line of password.txt beside this program. Without that file everybody with the game can use the server. It is never logged.
// players.txt beside this program holds one number: how many players one city may have here (2 to 8). It is made at the first start, and a change counts within seconds, without a new start.
// A public repository needs no key. For a private one it comes from the environment (CITY_GITHUB_KEY) or from the GitHub program (gh) if that is signed in. It is never written down or logged.
// On the PC that makes the releases:
//   CityRooms --key                       makes the key for signing once, inside Windows, and prints its public half
//   CityRooms --sign version Windows=name,size,sha Mac=name,size,sha Linux=... Server=... --out update.txt

string Arg(string k, string or = "") { int i = Array.IndexOf(args, "--" + k); return i >= 0 && i + 1 < args.Length ? args[i + 1] : or; }
const string KeyName = "CityGame updates";
if (args.Contains("--fit")) { using var me = new RoomServer(0, true); if (!await Answers(me.At)) return 1; Console.WriteLine("FIT " + Shelf.Mine); return 0; }
if (args.Contains("--try"))
{
    string at = Arg("try"); int c = at.LastIndexOf(':'); string host = c > 0 ? at[..c] : at; int p = c > 0 && int.TryParse(at[(c + 1)..], out int q) ? q : RoomServer.Port;
    async Task<string> Ask(string line) { using var t = new System.Net.Sockets.TcpClient(); using var wait = new CancellationTokenSource(10000); await t.ConnectAsync(host, p, wait.Token); var s = t.GetStream(); await s.WriteAsync(Encoding.UTF8.GetBytes(line + "\n"), wait.Token); return await RoomServer.ReadLine(s, 8000, wait.Token); }
    string news; try { news = await Ask(RoomServer.Old + "\tNEWEST"); } catch (Exception e) when (e is System.Net.Sockets.SocketException or OperationCanceledException or ArgumentException) { Console.WriteLine($"NOTHING ANSWERS at {host} port {p}. Is the server running, does the VPN or router pass this port on to it, and does its firewall let the program through?"); return 1; } catch (Exception e) when (e is IOException or InvalidDataException) { news = null; }
    if (news == null || news != "NONE" && !news.StartsWith("NEWEST\t")) { Console.WriteLine($"SOMETHING ELSE answers at {host} port {p}, not the room server. Does the port lead to the right one?"); return 1; }
    string version = "no new version"; if (news != "NONE") try { version = UpdateNote.Read(Convert.FromBase64String(news[7..])) is { } n ? "version " + n.Version : "a version that is not signed"; } catch (FormatException) { }
    string first; try { first = await Ask(RoomServer.Hello + "\tLIST"); } catch (Exception e) when (e is IOException or InvalidDataException or OperationCanceledException or System.Net.Sockets.SocketException) { first = null; }
    Console.WriteLine($"IT WORKS: the room server answers at {host} port {p}. It offers {version}. " + (first == null ? "It is older than 6.1: games from 6.1 on can't open rooms there" : first.StartsWith("ASK\t") ? "Rooms need the password" : first == "WELCOME" ? "Rooms need no password" : "Rooms: " + first)); return 0;
}
if (args.Contains("--key") || args.Contains("--sign"))
{
    if (!OperatingSystem.IsWindows()) { Console.Error.WriteLine("The signing key lives on the Windows PC that makes the releases"); return 1; }
    string name = Arg("name", KeyName); bool there = CngKey.Exists(name); if (!there && !args.Contains("--key")) { Console.Error.WriteLine("There is no signing key here"); return 1; }
    using var cng = there ? CngKey.Open(name) : CngKey.Create(CngAlgorithm.ECDsaP256, name, new CngKeyCreationParameters { ExportPolicy = CngExportPolicies.None }); using var ec = new ECDsaCng(cng); if (args.Contains("--key")) { Console.WriteLine(Convert.ToBase64String(ec.ExportSubjectPublicKeyInfo())); return 0; }
    var files = args.Where(a => a.StartsWith("Windows=") || a.StartsWith("Mac=") || a.StartsWith("Linux=") || a.StartsWith("Server=")).Select(a => { var p = a.Split('=', 2); var q = p[1].Split(','); return (p[0], new UpdateNote.Item(q[0], long.Parse(q[1]), q[2].Replace("sha256:", ""))); }).ToList();
    var note = UpdateNote.Sign(UpdateNote.Text(Arg("sign"), files), ec); if (UpdateNote.Read(note, Convert.ToBase64String(ec.ExportSubjectPublicKeyInfo())) is not { } ok || ok.Files.Count != files.Count || files.Count == 0) { Console.Error.WriteLine("The note does not read back"); return 1; } File.WriteAllBytes(Arg("out", "update.txt"), note); Console.WriteLine($"signed: version {ok.Version}, {string.Join(", ", ok.Files.Keys)}"); return 0;
}

int players = 0; var one = new object();
void Log(string s) => Console.WriteLine($"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  {s}");
int port = int.Parse(Arg("port", RoomServer.Port.ToString())); string folder = Path.GetFullPath(Arg("files", Path.Combine(AppContext.BaseDirectory, "files"))), repo = Arg("repo"), words = Path.GetFullPath(Arg("password", Path.Combine(AppContext.BaseDirectory, "password.txt"))); Directory.CreateDirectory(folder); var off = new CancellationTokenSource(); /* never put away: the end of the program still asks for it */ Console.CancelKeyPress += (_, e) => { e.Cancel = true; off.Cancel(); }; AppDomain.CurrentDomain.ProcessExit += (_, _) => off.Cancel();
RoomServer server; try { server = new RoomServer(port, args.Contains("--home"), Log, First(out bool closed)); if (closed) { server.Dispose(); return 1; } } catch (System.Net.Sockets.SocketException e) { if (e.SocketErrorCode == System.Net.Sockets.SocketError.AddressAlreadyInUse && await Answers(port)) { Log($"The room server is already running on this computer and answers on port {port}. Players can use it. This second copy is not needed."); return 3; } Log($"port {port} cannot be used: {e.Message}"); return 1; }
players = HowMany(); server.Players = () => { lock (one) return players = HowMany(); }; if (args.Contains("--one-address")) server.OneAddress(); Log($"room server {Shelf.Mine} on port {server.At}, files in {folder}"); Log(server.Secret != null ? "rooms need the password from password.txt" : "no password.txt: everybody with the game can use the rooms"); Log($"up to {players} players in one city, from players.txt"); if (Arg("check") != "") UpdateNote.Key = Arg("check"); /* for tests: another key; what the games accept does not change */ if (UpdateNote.Key == "") Log("this build has no key for checking updates: it offers none"); Shelf.Clean();
var shelf = new Shelf(folder, repo, Arg("page"), Arg("github", "https://api.github.com"), Log); server.Newest = shelf.Kept(); if (server.Newest != null) Log("offering version " + shelf.Version); bool renew = false, asked = false;
try
{
    double every = double.Parse(Arg("every", "10"), System.Globalization.CultureInfo.InvariantCulture); if (repo == "") Log("no --repo: rooms only, no updates");
    while (true)
    {
        if (repo != "") try { if (await shelf.Look(off.Token) is { } o) { server.Newest = o; Log("offering version " + shelf.Version); shelf.Tidy(); asked = false; } if (!asked) { asked = true; if (shelf.Ready()) { renew = true; Log($"room server {shelf.Version} is ready. It takes over as soon as nobody plays"); } } } catch (Exception e) when (e is HttpRequestException or IOException or JsonException or InvalidDataException or TaskCanceledException && !off.IsCancellationRequested) { Log("could not look for a new version: " + e.Message); }
        var next = DateTime.UtcNow.AddMinutes(every); do { if (renew && server.Rooms == 0 && server.Lines == 0) { if (shelf.Swap()) { server.Dispose(); Log($"changing over to room server {shelf.Version}"); return 5; } renew = false; } var left = next - DateTime.UtcNow; await Task.Delay(left < TimeSpan.Zero ? TimeSpan.Zero : renew && left > TimeSpan.FromSeconds(5) ? TimeSpan.FromSeconds(5) : left, off.Token); } while (DateTime.UtcNow < next);
    }
}
catch (OperationCanceledException) { }
server.Dispose(); Log("stopped"); return 0;

/// <summary>What the password file gives, or null without one. A file that is there but cannot be read must not open the server to everybody.</summary>
byte[] First(out bool closed) { closed = false; if (!File.Exists(words)) return null; try { return RoomServer.SecretOf(File.ReadLines(words).FirstOrDefault()); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Log("password.txt cannot be read: " + e.Message); closed = true; return null; } }
/// <summary>The number in players.txt. While the file can't be read or holds no number, the one before counts. Without a file it is made, so that whoever runs the server finds it.</summary>
int HowMany()
{
    string file = Path.Combine(Path.GetDirectoryName(words), "players.txt"); int was = players == 0 ? RoomServer.Usual : players; try
    {
        if (!File.Exists(file)) { File.WriteAllText(file, $"{RoomServer.Usual}\r\n\r\nHow many players one city may have on this server, the host included: 2 to {RoomServer.Top}. Change the number in the first line and save. It counts within seconds.\r\n"); return RoomServer.Usual; }
        if (!int.TryParse((File.ReadLines(file).FirstOrDefault() ?? "").Trim(), out int n)) return was; n = Math.Clamp(n, 2, RoomServer.Top); if (players != 0 && n != was) Log($"up to {n} players in one city from now on"); return n;
    }
    catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return was; }
}
/// <summary>Whether a room server answers on this computer.</summary>
static async Task<bool> Answers(int port) { try { using var t = new System.Net.Sockets.TcpClient(); using var c = new CancellationTokenSource(4000); await t.ConnectAsync("127.0.0.1", port, c.Token); var s = t.GetStream(); await s.WriteAsync(Encoding.UTF8.GetBytes(RoomServer.Old + "\tNEWEST\n"), c.Token); return await RoomServer.ReadLine(s, 8000, c.Token) is { } l && (l == "NONE" || l.StartsWith("NEWEST\t")); } catch (Exception) { return false; } }
