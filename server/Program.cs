using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using CityGame;

// The room server for City Game (src/Multi/RoomServer.cs), and the part that keeps the newest version of the game at hand.
//   CityRooms [--port 27540] [--files folder] [--repo owner/name] [--every minutes] [--one-address]
//   CityRooms --try address:port          from any computer: does the server answer there?
// The key for a private repository comes from the environment (CITY_GITHUB_KEY) or from the GitHub program (gh) if that is signed in. It is never written down or logged.
// On the PC that makes the releases:
//   CityRooms --key                       makes the key for signing once, inside Windows, and prints its public half
//   CityRooms --sign version Windows=name,size,sha Mac=name,size,sha --out update.txt

string Arg(string k, string or = "") { int i = Array.IndexOf(args, "--" + k); return i >= 0 && i + 1 < args.Length ? args[i + 1] : or; }
const string KeyName = "CityGame updates";
if (args.Contains("--try"))
{
    string at = Arg("try"); int c = at.LastIndexOf(':'); string host = c > 0 ? at[..c] : at; int p = c > 0 && int.TryParse(at[(c + 1)..], out int q) ? q : RoomServer.Port; using var t = new System.Net.Sockets.TcpClient(); using var wait = new CancellationTokenSource(10000);
    try { await t.ConnectAsync(host, p, wait.Token); } catch (Exception e) when (e is System.Net.Sockets.SocketException or OperationCanceledException or ArgumentException) { Console.WriteLine($"NOTHING ANSWERS at {host} port {p}. Is the server running, does the VPN pass this port on to it, and does its firewall let the program through?"); return 1; }
    try { var s = t.GetStream(); await s.WriteAsync(Encoding.UTF8.GetBytes(RoomServer.Hello + "\tLIST\n"), wait.Token); int rooms = 0; while (true) { string l = await RoomServer.ReadLine(s, 8000, wait.Token); if (l == null) break; if (l.StartsWith("ROOM\t")) { rooms++; continue; } if (l == "END") { Console.WriteLine($"IT WORKS: the room server answers at {host} port {p}, {rooms} public rooms"); return 0; } break; } } catch (Exception e) when (e is IOException or OperationCanceledException or InvalidDataException) { }
    Console.WriteLine($"SOMETHING ELSE answers at {host} port {p}, not the room server. Does the port lead to the right one?"); return 1;
}
if (args.Contains("--key") || args.Contains("--sign"))
{
    if (!OperatingSystem.IsWindows()) { Console.Error.WriteLine("The signing key lives on the Windows PC that makes the releases"); return 1; }
    string name = Arg("name", KeyName); bool there = CngKey.Exists(name); if (!there && !args.Contains("--key")) { Console.Error.WriteLine("There is no signing key here"); return 1; }
    using var cng = there ? CngKey.Open(name) : CngKey.Create(CngAlgorithm.ECDsaP256, name, new CngKeyCreationParameters { ExportPolicy = CngExportPolicies.None }); using var ec = new ECDsaCng(cng); if (args.Contains("--key")) { Console.WriteLine(Convert.ToBase64String(ec.ExportSubjectPublicKeyInfo())); return 0; }
    var files = args.Where(a => a.StartsWith("Windows=") || a.StartsWith("Mac=") || a.StartsWith("Linux=")).Select(a => { var p = a.Split('=', 2); var q = p[1].Split(','); return (p[0], new UpdateNote.Item(q[0], long.Parse(q[1]), q[2].Replace("sha256:", ""))); }).ToList();
    var note = UpdateNote.Sign(UpdateNote.Text(Arg("sign"), files), ec); if (UpdateNote.Read(note, Convert.ToBase64String(ec.ExportSubjectPublicKeyInfo())) is not { } ok || ok.Files.Count != files.Count || files.Count == 0) { Console.Error.WriteLine("The note does not read back"); return 1; } File.WriteAllBytes(Arg("out", "update.txt"), note); Console.WriteLine($"signed: version {ok.Version}, {string.Join(", ", ok.Files.Keys)}"); return 0;
}

void Log(string s) => Console.WriteLine($"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  {s}");
int port = int.Parse(Arg("port", RoomServer.Port.ToString())); string folder = Path.GetFullPath(Arg("files", Path.Combine(AppContext.BaseDirectory, "files"))), repo = Arg("repo"); Directory.CreateDirectory(folder); var off = new CancellationTokenSource(); /* never put away: the end of the program still asks for it */ Console.CancelKeyPress += (_, e) => { e.Cancel = true; off.Cancel(); }; AppDomain.CurrentDomain.ProcessExit += (_, _) => off.Cancel();
RoomServer server; try { server = new RoomServer(port, args.Contains("--home"), Log); } catch (System.Net.Sockets.SocketException e) { if (e.SocketErrorCode == System.Net.Sockets.SocketError.AddressAlreadyInUse && await Answers(port)) { Log($"The room server is already running on this computer and answers on port {port}. Players can use it. This second copy is not needed."); return 3; } Log($"port {port} cannot be used: {e.Message}"); return 1; }
if (args.Contains("--one-address")) server.OneAddress(); Log($"room server on port {server.At}, files in {folder}"); if (Arg("check") != "") UpdateNote.Key = Arg("check"); /* for tests: another key; what the games accept does not change */ if (UpdateNote.Key == "") Log("this build has no key for checking updates: it offers none"); var shelf = new Shelf(folder, repo, Arg("github", "https://api.github.com"), Log); server.Newest = shelf.Kept(); if (server.Newest != null) Log("offering version " + shelf.Version);
try
{
    double every = double.Parse(Arg("every", "10"), System.Globalization.CultureInfo.InvariantCulture); if (repo == "") Log("no --repo: rooms only, no updates");
    while (true) { if (repo != "") try { if (await shelf.Look(off.Token) is { } o) { server.Newest = o; Log("offering version " + shelf.Version); shelf.Tidy(); } } catch (Exception e) when (e is HttpRequestException or IOException or JsonException or InvalidDataException or TaskCanceledException && !off.IsCancellationRequested) { Log("could not look for a new version: " + e.Message); } await Task.Delay(TimeSpan.FromMinutes(every), off.Token); }
}
catch (OperationCanceledException) { }
server.Dispose(); Log("stopped"); return 0;
/// <summary>Whether a room server answers on this computer.</summary>
static async Task<bool> Answers(int port) { try { using var t = new System.Net.Sockets.TcpClient(); using var c = new CancellationTokenSource(4000); await t.ConnectAsync("127.0.0.1", port, c.Token); var s = t.GetStream(); await s.WriteAsync(Encoding.UTF8.GetBytes(RoomServer.Hello + "\tNEWEST\n"), c.Token); return await RoomServer.ReadLine(s, 8000, c.Token) is { } l && (l == "NONE" || l.StartsWith("NEWEST\t")); } catch (Exception) { return false; } }

/// <summary>The newest version of the game from the releases on GitHub. Only what the signed note names is fetched, and offered only when size and checksum are right.</summary>
sealed class Shelf
{
    readonly string _dir, _repo, _api; readonly Action<string> _log; readonly HttpClient _web; public string Version { get; private set; } = "0"; string Note => Path.Combine(_dir, "update.txt"); HashSet<string> _keep = new(); int _mac;
    public Shelf(string dir, string repo, string api, Action<string> log) { (_dir, _repo, _api, _log) = (dir, repo, api, log); _web = new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false, ConnectTimeout = TimeSpan.FromSeconds(20) }) { Timeout = Timeout.InfiniteTimeSpan }; }
    /// <summary>What is here from before.</summary>
    public RoomServer.Offer Kept() { try { return File.Exists(Note) && UpdateNote.Read(File.ReadAllBytes(Note)) is { } n ? Take(n, File.ReadAllBytes(Note)) : null; } catch (IOException) { return null; } }
    RoomServer.Offer Take(UpdateNote n, byte[] note) { var have = new Dictionary<string, string>(); foreach (var f in n.Files.Values) { string p = Path.Combine(_dir, f.Name); if (!File.Exists(p) || new FileInfo(p).Length != f.Size || UpdateNote.ShaOf(p) != f.Sha) return null; have[f.Name] = p; } Version = n.Version; _mac = n.Files.Count; _keep = have.Keys.ToHashSet(); return new(note, have); }
    public async Task<RoomServer.Offer> Look(CancellationToken stop)
    {
        string key = Key(); using var brief = CancellationTokenSource.CreateLinkedTokenSource(stop); brief.CancelAfter(TimeSpan.FromMinutes(1)); using var d = JsonDocument.Parse(await Text($"{_api}/repos/{_repo}/releases/latest", key, brief.Token)); var assets = new Dictionary<string, string>(); foreach (var a in d.RootElement.GetProperty("assets").EnumerateArray()) assets[a.GetProperty("name").GetString()] = a.GetProperty("url").GetString(); if (!assets.TryGetValue("update.txt", out string at)) return null;
        using var ms = new MemoryStream(); await Save(at, key, ms, 0, 4000, brief.Token); var note = ms.ToArray(); if (UpdateNote.Read(note) is not { } n) { _log("the note of the newest release is not signed by the right key: left alone"); return null; } if (!UpdateNote.Newer(n.Version, Version) && !(n.Version == Version && n.Files.Count > _mac)) return null;
        foreach (var f in n.Files.Values)
        {
            string p = Path.Combine(_dir, f.Name), part = p + ".part"; if (File.Exists(p) && new FileInfo(p).Length == f.Size && UpdateNote.ShaOf(p) == f.Sha) continue; if (!assets.TryGetValue(f.Name, out string url)) { _log($"{f.Name} is not on the release yet"); return null; } if (new DriveInfo(Path.GetFullPath(_dir)).AvailableFreeSpace < f.Size + (200L << 20)) { _log("too little space on the disk for the new version"); return null; }
            _log($"getting {f.Name}, {f.Size / 1e6:0} MB"); using var slow = CancellationTokenSource.CreateLinkedTokenSource(stop); slow.CancelAfter(TimeSpan.FromHours(2)); using (var o = File.Create(part)) await Save(url, key, o, f.Size, f.Size, slow.Token); if (UpdateNote.ShaOf(part) != f.Sha) { File.Delete(part); _log($"{f.Name} came damaged: trying again later"); return null; } File.Move(part, p, true);
        }
        var got = Take(n, note); if (got != null) File.WriteAllBytes(Note, note); return got;
    }
    /// <summary>Old versions go, once nobody can ask for them any more. Only files this program fetched itself.</summary>
    public void Tidy() { foreach (string f in Directory.GetFiles(_dir, "City-Game-*.zip").Concat(Directory.GetFiles(_dir, "City-Game-*.zip.part"))) if (!_keep.Contains(Path.GetFileName(f))) try { File.Delete(f); } catch (IOException) { } }
    async Task<string> Text(string url, string key, CancellationToken c) { using var r = await Ask(url, key, "application/vnd.github+json", c); return await r.Content.ReadAsStringAsync(c); }
    async Task<HttpResponseMessage> Ask(string url, string key, string accept, CancellationToken c)
    {
        for (int i = 0; i < 5; i++)
        {
            using var q = new HttpRequestMessage(HttpMethod.Get, url); q.Headers.UserAgent.ParseAdd("room-server"); q.Headers.Accept.ParseAdd(accept); if (key != "" && url.StartsWith(_api + "/", StringComparison.Ordinal)) q.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key); /* the key goes to GitHub alone, not to where the files lie */ var r = await _web.SendAsync(q, HttpCompletionOption.ResponseHeadersRead, c);
            if ((int)r.StatusCode is >= 300 and < 400 && r.Headers.Location is { } to) { string next = new Uri(new Uri(url), to).ToString(); r.Dispose(); if (_api.StartsWith("https:") && !next.StartsWith("https:")) throw new InvalidDataException("sent on to a place without encryption"); url = next; continue; }
            if (!r.IsSuccessStatusCode) { int s = (int)r.StatusCode; r.Dispose(); throw new HttpRequestException(s is 401 or 403 or 404 ? $"GitHub says {s}: is the key there, and may it read the repository?" : $"GitHub says {s}"); } return r;
        }
        throw new HttpRequestException("sent on too often");
    }
    async Task Save(string url, string key, Stream to, long size, long most, CancellationToken c) { using var r = await Ask(url, key, "application/octet-stream", c); using var s = await r.Content.ReadAsStreamAsync(c); var b = new byte[1 << 17]; long all = 0; int n; while ((n = await s.ReadAsync(b, c)) > 0) { if ((all += n) > most) throw new InvalidDataException("the file is longer than it should be"); await to.WriteAsync(b.AsMemory(0, n), c); } if (size > 0 && all != size) throw new InvalidDataException("the file is shorter than it should be"); }
    static string Key()
    {
        string k = Environment.GetEnvironmentVariable("CITY_GITHUB_KEY")?.Trim(); if (!string.IsNullOrEmpty(k)) return k; try { var i = new ProcessStartInfo("gh", "auth token") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true }; using var p = Process.Start(i); string o = p.StandardOutput.ReadToEnd().Trim(); p.WaitForExit(10000); return p.HasExited && p.ExitCode == 0 ? o : ""; } catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException) { return ""; }
    }
}
