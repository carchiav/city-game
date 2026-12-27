using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;

namespace CityGame;

/// <summary>The releases on GitHub, read like any visitor of the page does: no key, no account. What comes from here is only used when the signed note (UpdateNote.cs) vouches for it. Uses nothing from the engine; the room server has it too.</summary>
public sealed class Releases
{
    public const string Home = "https://github.com/carchiav/city-game"; readonly string _at; readonly HttpClient _web = new(new SocketsHttpHandler { ConnectTimeout = TimeSpan.FromSeconds(10) }) { Timeout = Timeout.InfiniteTimeSpan };
    public Releases(string at = Home) { _at = at.TrimEnd('/'); _web.DefaultRequestHeaders.UserAgent.ParseAdd("city-game"); }
    static bool Trouble(Exception e) => e is HttpRequestException or IOException or OperationCanceledException or System.Security.Authentication.AuthenticationException;

    /// <summary>The note of the newest release as it lies there, or null: no release, no note, no way there, or the page is not public.</summary>
    public async Task<byte[]> Note(CancellationToken stop = default)
    {
        try
        {
            using var c = CancellationTokenSource.CreateLinkedTokenSource(stop); c.CancelAfter(20000); using var r = await _web.GetAsync(_at + "/releases/latest/download/update.txt", HttpCompletionOption.ResponseHeadersRead, c.Token); if (!r.IsSuccessStatusCode) return null;
            using var s = await r.Content.ReadAsStreamAsync(c.Token); var b = new byte[4001]; int n = 0, k; while (n < b.Length && (k = await s.ReadAsync(b.AsMemory(n), c.Token)) > 0) n += k; return n is 0 or > 4000 ? null : b[..n];
        }
        catch (Exception e) when (Trouble(e) && !stop.IsCancellationRequested) { return null; }
    }

    /// <summary>Goes on with a file where it broke off. True when it has the size it should have; whether it is the right one is for the caller to check.</summary>
    public async Task<bool> Get(string version, UpdateNote.Item f, string part, Action<double> at, CancellationToken stop)
    {
        try
        {
            long have = File.Exists(part) ? new FileInfo(part).Length : 0; if (have > f.Size) { File.Delete(part); have = 0; } if (have == f.Size) return true; using var ask = new HttpRequestMessage(HttpMethod.Get, $"{_at}/releases/download/v{version}/{f.Name}"); if (have > 0) ask.Headers.Range = new RangeHeaderValue(have, null);
            using var c = CancellationTokenSource.CreateLinkedTokenSource(stop); c.CancelAfter(30000); using var r = await _web.SendAsync(ask, HttpCompletionOption.ResponseHeadersRead, c.Token); if (!r.IsSuccessStatusCode) return false; if (r.StatusCode != HttpStatusCode.PartialContent || r.Content.Headers.ContentRange?.From != have) have = 0;
            using var s = await r.Content.ReadAsStreamAsync(c.Token); using var file = new FileStream(part, have > 0 ? FileMode.Append : FileMode.Create, System.IO.FileAccess.Write); var b = new byte[1 << 17];
            while (have < f.Size) { c.CancelAfter(30000); int n = await s.ReadAsync(b.AsMemory(0, (int)Math.Min(b.Length, f.Size - have)), c.Token); if (n == 0) break; await file.WriteAsync(b.AsMemory(0, n), stop); have += n; at?.Invoke((double)have / f.Size); } return have == f.Size;
        }
        catch (Exception e) when (Trouble(e) && !stop.IsCancellationRequested) { return false; }
    }
}
