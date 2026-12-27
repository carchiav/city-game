using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Reflection;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using CityGame;

/// <summary>
/// The newest version of the game from the releases on GitHub. Only what the signed note names is fetched, and offered only when size and checksum are right.
/// A public repository needs no key. If the page does not answer, for example because the repository is private, it asks GitHub's interface with a key, if there is one.
/// </summary>
sealed class Shelf
{
    readonly string _dir, _repo, _api; readonly Action<string> _log; readonly HttpClient _web; readonly Releases _page; public string Version { get; private set; } = "0"; string Note => Path.Combine(_dir, "update.txt"); HashSet<string> _keep = new(); int _files; bool _told;
    /// <summary>The zip with this program in the newest version, once it is here and checked.</summary>
    public string Program { get; private set; }
    public Shelf(string dir, string repo, string page, string api, Action<string> log) { (_dir, _repo, _api, _log) = (dir, repo, api, log); _page = new Releases(page != "" ? page : "https://github.com/" + repo); _web = new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false, ConnectTimeout = TimeSpan.FromSeconds(20) }) { Timeout = Timeout.InfiniteTimeSpan }; }
    /// <summary>What is here from before.</summary>
    public RoomServer.Offer Kept() { try { return File.Exists(Note) && UpdateNote.Read(File.ReadAllBytes(Note)) is { } n ? Take(n, File.ReadAllBytes(Note)) : null; } catch (IOException) { return null; } }
    RoomServer.Offer Take(UpdateNote n, byte[] note) { var have = new Dictionary<string, string>(); foreach (var f in n.Files.Values) { string p = Path.Combine(_dir, f.Name); if (!File.Exists(p) || new FileInfo(p).Length != f.Size || UpdateNote.ShaOf(p) != f.Sha) return null; have[f.Name] = p; } Version = n.Version; _files = n.Files.Count; _keep = have.Keys.ToHashSet(); Program = n.Files.TryGetValue("Server", out var s) ? have[s.Name] : null; return new(note, have); }

    public async Task<RoomServer.Offer> Look(CancellationToken stop)
    {
        var note = await _page.Note(stop); string key = null; Dictionary<string, string> assets = null; if (note == null) { key = Key(); (note, assets) = await Ask(key, stop); if (note == null) return null; }
        if (UpdateNote.Read(note) is not { } n) { _log("the note of the newest release is not signed by the right key: left alone"); return null; } if (!UpdateNote.Newer(n.Version, Version) && !(n.Version == Version && n.Files.Count > _files)) return null;
        foreach (var f in n.Files.Values)
        {
            string p = Path.Combine(_dir, f.Name), part = Path.Combine(_dir, "City-Game-" + f.Sha[..16] + ".zip.part"); if (File.Exists(p) && new FileInfo(p).Length == f.Size && UpdateNote.ShaOf(p) == f.Sha) continue; if (assets != null && !assets.ContainsKey(f.Name)) { _log($"{f.Name} is not on the release yet"); return null; } if (new DriveInfo(Path.GetFullPath(_dir)).AvailableFreeSpace < f.Size + (200L << 20)) { _log("too little space on the disk for the new version"); return null; }
            _log($"getting {f.Name}, {f.Size / 1e6:0} MB"); using var slow = CancellationTokenSource.CreateLinkedTokenSource(stop); slow.CancelAfter(TimeSpan.FromHours(2)); if (assets == null) { bool all = false; for (int i = 0; i < 5 && !(all = await _page.Get(n.Version, f, part, null, slow.Token)); i++) await Task.Delay(3000, slow.Token); if (!all) { _log($"{f.Name} did not come in full: going on with it at the next look"); return null; } } else using (var o = File.Create(part)) await Save(assets[f.Name], key, o, f.Size, f.Size, slow.Token);
            if (UpdateNote.ShaOf(part) != f.Sha) { File.Delete(part); _log($"{f.Name} came damaged: trying again later"); return null; } File.Move(part, p, true);
        }
        var got = Take(n, note); if (got != null) File.WriteAllBytes(Note, note); return got;
    }
    /// <summary>Old versions go, once nobody can ask for them any more. Only files this program fetched itself.</summary>
    public void Tidy() { foreach (string f in Directory.GetFiles(_dir, "City-Game-*.zip").Concat(Directory.GetFiles(_dir, "City-Game-*.zip.part"))) if (!_keep.Contains(Path.GetFileName(f))) try { File.Delete(f); } catch (IOException) { } }

    // ------------------------------------------------------------ GitHub's interface, with a key

    async Task<(byte[] note, Dictionary<string, string> assets)> Ask(string key, CancellationToken stop)
    {
        using var brief = CancellationTokenSource.CreateLinkedTokenSource(stop); brief.CancelAfter(TimeSpan.FromMinutes(1)); string text; using (var r = await Ask($"{_api}/repos/{_repo}/releases/latest", key, "application/vnd.github+json", brief.Token)) text = await r.Content.ReadAsStringAsync(brief.Token);
        using var d = JsonDocument.Parse(text); var assets = new Dictionary<string, string>(); foreach (var a in d.RootElement.GetProperty("assets").EnumerateArray()) assets[a.GetProperty("name").GetString()] = a.GetProperty("url").GetString(); if (!assets.TryGetValue("update.txt", out string at)) return default; using var ms = new MemoryStream(); await Save(at, key, ms, 0, 4000, brief.Token); return (ms.ToArray(), assets);
    }
    async Task<HttpResponseMessage> Ask(string url, string key, string accept, CancellationToken c)
    {
        for (int i = 0; i < 5; i++)
        {
            using var q = new HttpRequestMessage(HttpMethod.Get, url); q.Headers.UserAgent.ParseAdd("room-server"); q.Headers.Accept.ParseAdd(accept); if (key != "" && url.StartsWith(_api + "/", StringComparison.Ordinal)) q.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key); /* the key goes to GitHub alone, not to where the files lie */ var r = await _web.SendAsync(q, HttpCompletionOption.ResponseHeadersRead, c);
            if ((int)r.StatusCode is >= 300 and < 400 && r.Headers.Location is { } to) { string next = new Uri(new Uri(url), to).ToString(); r.Dispose(); if (_api.StartsWith("https:") && !next.StartsWith("https:")) throw new InvalidDataException("sent on to a place without encryption"); url = next; continue; }
            if (!r.IsSuccessStatusCode) { int s = (int)r.StatusCode; r.Dispose(); throw new HttpRequestException(s is 401 or 403 or 404 ? $"GitHub says {s}: is it reachable, and is the repository public or a key there that may read it?" : $"GitHub says {s}"); } return r;
        }
        throw new HttpRequestException("sent on too often");
    }
    async Task Save(string url, string key, Stream to, long size, long most, CancellationToken c) { using var r = await Ask(url, key, "application/octet-stream", c); using var s = await r.Content.ReadAsStreamAsync(c); var b = new byte[1 << 17]; long all = 0; int n; while ((n = await s.ReadAsync(b, c)) > 0) { if ((all += n) > most) throw new InvalidDataException("the file is longer than it should be"); await to.WriteAsync(b.AsMemory(0, n), c); } if (size > 0 && all != size) throw new InvalidDataException("the file is shorter than it should be"); }
    static string Key()
    {
        string k = Environment.GetEnvironmentVariable("CITY_GITHUB_KEY")?.Trim(); if (!string.IsNullOrEmpty(k)) return k; try { var i = new ProcessStartInfo("gh", "auth token") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true }; using var p = Process.Start(i); string o = p.StandardOutput.ReadToEnd().Trim(); p.WaitForExit(10000); return p.HasExited && p.ExitCode == 0 ? o : ""; } catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException) { return ""; }
    }

    // ------------------------------------------------------------ this program itself

    /// <summary>The version this program was built with, the same number as the game.</summary>
    public static string Mine { get { var v = Assembly.GetExecutingAssembly().GetName().Version; return v == null ? "0" : $"{v.Major}.{v.Minor}.{Math.Max(0, v.Build)}"; } }
    const string Inside = "CityRooms.exe"; string Fresh => Path.Combine(_dir, "CityRooms.new.exe"); static string Old => Path.ChangeExtension(Environment.ProcessPath, ".old.exe"); string Refused => Path.Combine(_dir, "refused.txt");
    /// <summary>
    /// The program out of the newest release, laid ready beside the files, when it is newer than this one. It comes from the same signed note as the game, and has to show first that it runs on this computer.
    /// Only where a start file starts it again after it ends (CITY_ROOMS_AGAIN), or the server would be gone. The start files themselves are left alone: the port is in there.
    /// </summary>
    public bool Ready()
    {
        if (Program == null || !OperatingSystem.IsWindows() || !UpdateNote.Newer(Version, Mine)) return false; string about = Path.GetFileName(Program); if (File.Exists(Refused) && File.ReadAllText(Refused) == about) return false;
        if (Environment.GetEnvironmentVariable("CITY_ROOMS_AGAIN") != "1") { if (!_told) _log("there is a newer room server, but nothing here would start it again. Use \"Start room server.cmd\" from the new version"); _told = true; return false; }
        string why; try
        {
            using (var z = ZipFile.OpenRead(Program)) (z.GetEntry(Inside) ?? throw new InvalidDataException("it is not in the file")).ExtractToFile(Fresh, true); var i = new ProcessStartInfo(Fresh, "--fit") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true }; using var p = Process.Start(i); var said = p.StandardOutput.ReadToEndAsync(); if (!p.WaitForExit(30000)) { p.Kill(); why = "it does not end its test"; } else if (p.ExitCode == 0 && said.Result.Trim().StartsWith("FIT ")) return true; else why = "it fails its test";
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or System.ComponentModel.Win32Exception or InvalidOperationException) { why = e.Message; }
        _log($"the room server in version {Version} is not used: {why}"); try { File.WriteAllText(Refused, about); File.Delete(Fresh); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } return false;
    }
    /// <summary>Changes places with the new one. Windows lets a program that runs be renamed, but not overwritten. True: end now, the start file starts the new one.</summary>
    public bool Swap()
    {
        string me = Environment.ProcessPath; try { if (File.Exists(Old)) File.Delete(Old); File.Move(me, Old); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { if (!_told) _log($"the new room server is ready, but this account may not replace the program ({e.Message}). Double-click \"Start with Windows.cmd\" once more, it sets the rights"); _told = true; return false; }
        try { File.Move(Fresh, me); return true; } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { File.Move(Old, me); _log("the new room server could not be put in place: " + e.Message); return false; }
    }
    /// <summary>The program before this one goes once this one runs.</summary>
    public static void Clean() { try { if (File.Exists(Old)) File.Delete(Old); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } }
}
