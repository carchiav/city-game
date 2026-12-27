using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>The room server and updates from inside the game, all on this computer: rooms, codes, data through a room, visitors who behave badly, a server that is started anew, files that break off or are not the right ones, and the swap of an old game for a new one.</summary>
public partial class RoomTest : Node
{
    int _bad; void Check(string what, bool ok, string more = "") { if (!ok) _bad++; Console.WriteLine($"{(ok ? "ok  " : "BAD ")} {what}   {more}"); }
    static async Task<bool> Until(Func<bool> f, double secs = 6) { var t = Stopwatch.StartNew(); while (t.Elapsed.TotalSeconds < secs) { if (f()) return true; await Task.Delay(20); } return f(); }
    static async Task<string> Fails(Func<Task> f) { try { await f(); return null; } catch (Rooms.Says e) { return e.Message; } catch (Exception e) { return "?? " + e.GetType().Name + " " + e.Message; } }
    public override void _Ready() { bool mac = Game.Mac; string part = ShotRig.Arg("part"); Task.Run(async () => { try { if (part is "" or "rooms") { await Room(); await Rude(); } if (part is "" or "rooms" or "limit") await Limit(); if (part is "" or "rooms" or "password") await Password(); if (part is "" or "rooms" or "versions") await Versions(); if (part is "" or "updates" or "github") await GitHub(); if (part is "" or "updates") { await Update(); await Swap(mac); } } catch (Exception e) { Check("stopped", false, e.ToString()); } Console.WriteLine(_bad == 0 ? "ROOMS GOOD" : $"{_bad} PROBLEMS"); Callable.From(() => GetTree().Quit(_bad == 0 ? 0 : 1)).CallDeferred(); }); }

    async Task Room()
    {
        var sv = new RoomServer(0, true); string at = $"127.0.0.1:{sv.At}"; var came = new List<Link>(); void Guest(Link l) { lock (came) came.Add(l); }
        using var pub = new RoomLine(at, true, "Harbor\tMesa", "Ann", "0.5.2/12", 3, Guest); using var priv = new RoomLine(at, false, "Secret", "Bob", "0.5.2/12", 3, Guest); Check("two rooms open", await Until(() => pub.Up && priv.Up), $"{pub.Trouble} {priv.Trouble}"); pub.Set(2, "Harbor Mesa");
        var l = await Rooms.List(at); Check("only the public one is in the list", l.Count == 1 && l[0].Code == pub.Code && l[0].Who == "Ann", string.Join(", ", l)); await Task.Delay(3300); l = await Rooms.List(at); Check("the list follows the city", l.Count == 1 && l[0].Players == 2 && l[0].City == "Harbor Mesa", string.Join(", ", l));
        Check("codes as people type them", RoomServer.Code(Rooms.Pretty(priv.Code).ToLowerInvariant()) == priv.Code && RoomServer.Code("192.168.1.20") == null && RoomServer.Code("ABC-DE1") == null, Rooms.Pretty(priv.Code));
        string no = await Fails(() => Rooms.Join(at, "ZZZZZZ")); Check("a wrong code", no?.StartsWith("There is no room") == true, no);
        // as much as a big city and its traffic, both ways at once
        var a = await Rooms.Join(at, priv.Code.ToLowerInvariant()); a.Trusted = true; Check("the host gets the guest", await Until(() => { lock (came) return came.Count == 1; })); var h = came[0]; h.Trusted = true; var r = new Random(4); byte[] Some(int n) { var b = new byte[n]; r.NextBytes(b); return b; } var up = Some(30 << 20); var down = Some(60 << 20); var sw = Stopwatch.StartNew(); a.Send(Msg.Say, Encoding.UTF8.GetBytes("first")); a.Send(Msg.Traffic, up); h.Send(Msg.Traffic, down); h.Send(Msg.Say, Encoding.UTF8.GetBytes("last"));
        async Task<List<(Msg, byte[])>> Get(Link k, int n) { var q = new List<(Msg, byte[])>(); await Until(() => { while (k.Next(out var m, out var b)) q.Add((m, b)); return q.Count >= n || k.Dead; }, 30); return q; }
        var one = await Get(h, 2); var two = await Get(a, 2); Check("90 MB go through whole and in order", one.Count == 2 && Encoding.UTF8.GetString(one[0].Item2) == "first" && one[1].Item2.AsSpan().SequenceEqual(up) && two.Count == 2 && two[0].Item2.AsSpan().SequenceEqual(down) && Encoding.UTF8.GetString(two[1].Item2) == "last", $"{90 / sw.Elapsed.TotalSeconds:0} MB/s");
        await Task.Delay(500); a.Send(Msg.Bye, Array.Empty<byte>()); a.Dispose(); var bye = await Get(h, 1); Check("the last word arrives before the line closes", bye.Count == 1 && bye[0].Item1 == Msg.Bye); Check("the host hears that the guest has gone", await Until(() => h.Dead, 8)); h.Dispose(); Check("nothing is left over", await Until(() => sv.Lines == 2, 8), $"{sv.Lines} lines, two rooms");
        // the server goes and comes back
        int port = sv.At; string code = pub.Code; sv.Dispose(); Check("the host reads that the server is gone", await Until(() => !pub.Up && !priv.Up, 8), pub.Trouble); no = await Fails(() => Rooms.List(at)); Check("so does whoever looks for a city", no == "The room server does not answer", no);
        RoomServer again = null; await Until(() => { try { again = new RoomServer(port, true); return true; } catch (SocketException) { return false; } }); Check("the rooms come back with the same code", await Until(() => pub.Up && priv.Up, 12) && (await Rooms.List(at)).FirstOrDefault()?.Code == code);
        pub.Set(3, "Harbor Mesa"); await Task.Delay(3300); no = await Fails(() => Rooms.Join(at, code)); Check("a full city", no == "The city is full", no); pub.Dispose(); Check("a closed room leaves the list", await Until(() => again.Rooms == 1)); again.Dispose();
    }

    /// <summary>How many may play in one city is the server's number. --server address: a server from before 6.1.2, which does not know such a number.</summary>
    async Task Limit()
    {
        if (ShotRig.Arg("server") is { Length: > 0 } older) { using var o = new RoomLine(older, false, "Harbor Mesa", "Ann", "0.6.2/12", Session.Top, _ => { }); Check("a room on an older server", await Until(() => o.Up), o.Trouble); Check("three there, as always", o.Most == 3, $"{o.Most}"); return; }
        int allowed = 5; using var sv = new RoomServer(0, true) { Players = () => allowed, Beats = TimeSpan.FromSeconds(0.5) }; string at = $"127.0.0.1:{sv.At}"; using var room = new RoomLine(at, true, "Harbor Mesa", "Ann", "0.6.2/12", Session.Top, _ => { }); using var old = new RoomLine(at, true, "Old Town", "Bob", "0.6.1.1/12", 3, _ => { }); Check("a room takes the server's number", await Until(() => room.Up && old.Up) && room.Most == 5, $"{room.Most}"); Check("an older game stays at three", old.Most == 3, $"{old.Most}");
        room.Set(4, "Harbor Mesa"); await Task.Delay(3300); var l = await Rooms.List(at); Check("the list says so", l.FirstOrDefault(x => x.Code == room.Code) is { Players: 4, Most: 5 }, string.Join(", ", l)); string no = await Fails(async () => (await Rooms.Join(at, room.Code)).Dispose()); Check("a fifth gets in", no == null, no);
        allowed = 4; Check("a lower number arrives while the room is open", await Until(() => room.Most == 4), $"{room.Most}"); no = await Fails(async () => (await Rooms.Join(at, room.Code)).Dispose()); Check("now it is full", no == "The city is full", no); allowed = 99; Check("never more than the game can take", await Until(() => room.Most == Session.Top), $"{room.Most}"); allowed = 0; Check("never fewer than two", await Until(() => room.Most == 2), $"{room.Most}"); allowed = 8; Check("the older game never gets more than three", await Until(() => room.Most == 8 && old.Most == 3) && old.Up, $"{old.Most}");
    }

    /// <summary>A server with a password: who gets in, who does not, and what a game from before 6.1 is told.</summary>
    async Task Password()
    {
        Check("dev mode does not open with any word", !Settings.Unlock(Settings.DevKey("nothing")) && !Settings.Unlock("")); if (ShotRig.Arg("code") is { Length: > 0 } word) Check("but with its code", Settings.Unlock(Settings.DevKey(word)) && Settings.Dev);
        var kept = Rooms.Secret; var key = RoomServer.SecretOf("Blue Heron"); var sv = new RoomServer(0, true, null, key); string at = $"127.0.0.1:{sv.At}"; try
        {
            async Task<bool?> Locked(Func<Task> f) { try { await f(); return null; } catch (Rooms.Locked e) { return e.Wrong; } }
            Rooms.Secret = null; Check("without the password no list", await Locked(() => Rooms.List(at)) == false); Check("nor a way in", await Locked(() => Rooms.Join(at, "ABCDEF")) == false); Check("but new versions are for everybody", await Rooms.Newest(at) == null);
            Rooms.Secret = RoomServer.SecretOf("blue hero"); Check("a wrong one is told so", await Locked(() => Rooms.List(at)) == true); var came = new List<Link>(); using var room = new RoomLine(at, true, "Harbor Mesa", "Ann", "0.6.1/12", 3, l => { lock (came) came.Add(l); }); Check("a room with a wrong password waits for another", await Until(() => room.Locked && room.Wrong) && sv.Rooms == 0);
            Rooms.Secret = RoomServer.SecretOf("  BLUE heron "); Check("the right one opens it, in any letters", await Until(() => room.Up, 8), room.Trouble); var l = await Rooms.List(at); Check("and shows the list", l.Count == 1 && l[0].City == "Harbor Mesa"); using (var a = await Rooms.Join(at, room.Code)) Check("and lets a friend through", await Until(() => { lock (came) return came.Count == 1; }));
            async Task<string> Old(string line) { using var t = new TcpClient(); await t.ConnectAsync("127.0.0.1", sv.At); var s = t.GetStream(); await s.WriteAsync(Encoding.UTF8.GetBytes(RoomServer.Old + "\t" + line + "\n")); using var c = new CancellationTokenSource(4000); return await RoomServer.ReadLine(s, 4000, c.Token); }
            string old = await Old("LIST"); Check("an older game reads that it has to be updated", old?.Contains("Update the game first") == true && !old.Contains("Harbor"), old); old = await Old("JOIN\t" + room.Code); Check("and can't join", old?.StartsWith("NO\t") == true, old); old = await Old("OPEN\tpublic\tabcdefghijabcdefghijabcdef\ta\tb\t0.6.0/12\t3"); Check("nor open a room", old?.StartsWith("NO\t") == true && sv.Rooms == 1, old); Check("but gets the new version", await Old("NEWEST") == "NONE");
            Rooms.Secret = RoomServer.SecretOf("guess"); string no = null; for (int i = 0; i < 20 && no?.StartsWith("Too many") != true; i++) no = await Fails(() => Rooms.List(at)); Check("nobody can try out passwords", no?.StartsWith("Too many wrong") == true, no); Rooms.Secret = key; no = await Fails(() => Rooms.List(at)); Check("not even with the right one, for a minute", no?.StartsWith("Too many wrong") == true, no);
            var open = new RoomServer(0, true); Check("a server without a password lets everybody in", (await Rooms.List($"127.0.0.1:{open.At}")).Count == 0); open.Dispose();
        }
        finally { sv.Dispose(); Rooms.Secret = kept; }
    }

    /// <summary>Updates from a page that answers like the releases on GitHub do: sent on to another place, parts of a file on request, connections that break off.</summary>
    async Task GitHub()
    {
        string dir = Path.Combine(Path.GetTempPath(), "city page " + System.Environment.ProcessId); Directory.CreateDirectory(dir); int port; { var l = new TcpListener(IPAddress.Loopback, 0); l.Start(); port = ((IPEndPoint)l.LocalEndpoint).Port; l.Stop(); } using var web = new HttpListener(); web.Prefixes.Add($"http://127.0.0.1:{port}/"); web.Start(); var was = Updates.Page; string wasKey = UpdateNote.Key; try
        {
            using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256); UpdateNote.Key = Convert.ToBase64String(key.ExportSubjectPublicKeyInfo()); var body = new byte[12 << 20]; new Random(8).NextBytes(body); string file = Path.Combine(dir, "x.zip"); File.WriteAllBytes(file, body); var item = new UpdateNote.Item("City-Game-9.9-Windows.zip", body.Length, UpdateNote.ShaOf(file)); var note = UpdateNote.Sign(UpdateNote.Text("9.9", new[] { ("Windows", item), ("Mac", item), ("Linux", item), ("Server", item with { Name = "City-Game-9.9-Server.zip" }) }), key); int cuts = 1, asked = 0; bool gone = false; string from = null;
            _ = Task.Run(async () => { while (web.IsListening) { HttpListenerContext c; try { c = await web.GetContextAsync(); } catch (Exception) { return; } try { string p = c.Request.Url.AbsolutePath; var o = c.Response; if (gone) o.StatusCode = 404; else if (p == "/r/releases/latest/download/update.txt") o.Redirect($"http://127.0.0.1:{port}/files/note"); else if (p == "/files/note") o.OutputStream.Write(note); else if (p == "/r/releases/download/v9.9/" + item.Name) o.Redirect($"http://127.0.0.1:{port}/files/zip"); else if (p == "/files/zip") { asked++; string range = c.Request.Headers["Range"]; int a = 0; if (range != null) { from = range; a = int.Parse(range["bytes=".Length..^1]); o.StatusCode = 206; o.Headers["Content-Range"] = $"bytes {a}-{body.Length - 1}/{body.Length}"; } o.ContentLength64 = body.Length - a; if (cuts-- > 0) { o.OutputStream.Write(body, a, 5 << 20); o.OutputStream.Flush(); await Task.Delay(300); o.Abort(); continue; } o.OutputStream.Write(body, a, body.Length - a); } else o.StatusCode = 404; o.Close(); } catch (Exception) { } } });
            Updates.Page = new Releases($"http://127.0.0.1:{port}/r"); Check("the note comes from the page", await Updates.Page.Note() is { } b && UpdateNote.Read(b) is { Version: "9.9", Files.Count: 4 }); string to = Path.Combine(dir, "to"); Directory.CreateDirectory(to); string got = await Updates.Fetch("", item, to, null, default, "9.9"); Check("a download that breaks off goes on by itself", UpdateNote.ShaOf(got) == item.Sha && asked == 2 && from != null, $"{asked} requests, the second from {from}"); File.Delete(got);
            body[3] ^= 1; string no = await Fails(() => Updates.Fetch("", item, to, null, default, "9.9")); Check("a file that is not the signed one is thrown away", no != null && Directory.GetFiles(to).Length == 0, no); body[3] ^= 1; gone = true; Check("a page that is not public says nothing", await Updates.Page.Note() == null); no = await Fails(() => Updates.Fetch("", item, to, null, default, "9.9")); Check("without page and server it says so", no?.StartsWith("The download broke off") == true, no);
            var sv = new RoomServer(0, true); sv.Newest = new(note, new() { [item.Name] = file }); got = await Updates.Fetch($"127.0.0.1:{sv.At}", item, to, null, default, "9.9"); Check("then the room server hands it out", UpdateNote.ShaOf(got) == item.Sha); sv.Dispose();
        }
        finally { Updates.Page = was; UpdateNote.Key = wasKey; web.Stop(); Directory.Delete(dir, true); }
    }

    /// <summary>Two sides of different ages: a newer game, a newer server, and what each player gets to read.</summary>
    async Task Versions()
    {
        Check("the news belong to this version", Updates.NewsFor == Updates.Mine && Updates.News.Length > 0, $"news for {Updates.NewsFor}, game {Updates.Mine}");
        string s = Session.Differ("0.6.1/12", "0.6.1.1/12", "Ann"); Check("the older one reads: update yours", s.Contains("Ann plays version 6.1.1 and you play 6.1.") && s.Contains("Update your game first"), s); s = Session.Differ("0.6.1.1/12", "0.6.1/12", "Bob"); Check("the newer one reads: they have to", s == "Bob still plays version 6.1 and you play 6.1.1. They have to update first", s); s = Session.Differ("0.6.1.1/12", "0.6.1.1/13", "Bob"); Check("the same number, another build", s.Contains("another build"), s); s = Session.Differ("0.6.1.1/12", "", "Bob"); Check("a version that makes no sense breaks nothing", s != "", s);
        var was = Session.Pretend; Session.Pretend = "0.6.1.1/12"; Check("in the lists", Session.Differs("0.6.1.1/12") == null && Session.Differs("0.7/13").Contains("update your game") && Session.Differs("0.6.0.1/12") == "still plays version 6.0.1", Session.Differs("0.7/13")); Session.Pretend = was;
        // a room server from before 6.1 hangs up on the new greeting, but still gives new versions on the old one
        var l = new TcpListener(IPAddress.Loopback, 0); l.Start(); string at = $"127.0.0.1:{((IPEndPoint)l.LocalEndpoint).Port}"; _ = Task.Run(async () => { while (true) { TcpClient t; try { t = await l.AcceptTcpClientAsync(); } catch (Exception) { return; } using (t) { var q = t.GetStream(); string line = await RoomServer.ReadLine(q, 400, default); if (line == RoomServer.Old + "\tNEWEST") await q.WriteAsync(Encoding.UTF8.GetBytes("NO\tNothing\n")); } } });
        string no = await Fails(() => Rooms.List(at)); Check("a server that is older than the game", no == "The room server is older than this game. Whoever runs it has to update it", no); no = await Fails(() => Rooms.Join(at, "ABCDEF")); Check("the same when joining with a code", no?.Contains("older than this game") == true, no); using (var room = new RoomLine(at, true, "Harbor Mesa", "Ann", "0.9/12", 3, _ => { })) Check("and the host reads it at the room", await Until(() => room.Trouble?.Contains("older than this game") == true, 8), room.Trouble); Check("a search for updates there finds nothing and breaks nothing", await Fails(async () => await Rooms.Newest(at)) == null); l.Stop();
        // a server that only knows an older version than the game: rooms work, and nobody is sent backwards
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256); string kept = UpdateNote.Key; UpdateNote.Key = Convert.ToBase64String(key.ExportSubjectPublicKeyInfo()); try { var sv = new RoomServer(0, true); at = $"127.0.0.1:{sv.At}"; sv.Newest = new(UpdateNote.Sign(UpdateNote.Text("6.0", new[] { ("Windows", new UpdateNote.Item("City-Game-6.0-Windows.zip", 5, new string('a', 64))) }), key), new()); var n = await Rooms.Newest(at); Check("a server that is behind offers nothing newer", n?.Version == "6.0" && !UpdateNote.Newer(n.Version, Updates.Mine), n?.Version); using var room = new RoomLine(at, true, "Harbor Mesa", "Ann", "0.9/12", 3, _ => { }); Check("and its rooms still work", await Until(() => room.Up, 8) && (await Rooms.List(at)).Count == 1, room.Trouble); sv.Dispose(); } finally { UpdateNote.Key = kept; }
    }

    async Task Rude()
    {
        var sv = new RoomServer(0, true) { MostFrom = 12, Pick = TimeSpan.FromSeconds(2), MostAMinute = 400 }; string at = $"127.0.0.1:{sv.At}"; var r = new Random(9);
        async Task<int> Raw(byte[] b) { using var t = new TcpClient(); await t.ConnectAsync("127.0.0.1", sv.At); var s = t.GetStream(); s.ReadTimeout = 4000; var q = new byte[4000]; int n = 0, k; try { await s.WriteAsync(b); t.Client.Shutdown(SocketShutdown.Send); using var c = new CancellationTokenSource(4000); while ((k = await s.ReadAsync(q, c.Token)) > 0) n += k; } catch (IOException) { } catch (OperationCanceledException) { return -1; } return n; }
        var junk = new byte[3000]; r.NextBytes(junk); Check("junk gets no answer", await Raw(junk) == 0); Check("a line without end", await Raw(Encoding.UTF8.GetBytes(new string('x', 5000))) == 0); Check("a web browser", await Raw(Encoding.UTF8.GetBytes("GET / HTTP/1.1\r\nHost: x\r\n\r\n")) == 0); foreach (string s in new[] { "GET\t../../secret\t0", "GET\t/etc/passwd\t0", "TAKE\tABC", "OPEN\tpublic\tshort\ta\tb\tc\t3", "NEWEST", "OPEN", "JOIN", "GET\tx" }) { int n = await Raw(Encoding.UTF8.GetBytes(RoomServer.Hello + "\t" + s + "\n")); Check($"answers {s.Replace('\t', ' ')} with a refusal or nothing", n is >= 0 and < 100, $"{n} bytes"); }
        // a host that never picks up
        var (t0, s0) = await Rooms.Call(at, "OPEN\tprivate\tabcdefghijabcdefghijabcdef\tDeaf\tNobody\t1\t3"); var o = await Rooms.Hear(s0); string no = await Fails(() => Rooms.Join(at, o[1])); Check("a host that does not answer", no == "The host does not answer", no); no = null; for (int i = 0; i < 14; i++) no = await Fails(() => Rooms.Join(at, "ZZZZZ" + "ABCDEFGHJKMNPQ"[i])); Check("nobody can try out codes", no?.StartsWith("Too many wrong") == true, no); t0.Dispose();
        var many = new List<TcpClient>(); for (int i = 0; i < 30; i++) { var t = new TcpClient(); await t.ConnectAsync("127.0.0.1", sv.At); many.Add(t); } await Task.Delay(300); Check("one visitor can't take all lines", sv.Lines <= 12, $"{sv.Lines} of 30"); foreach (var t in many) t.Dispose(); Check("and they are free again after", await Until(() => sv.Lines == 0), $"{sv.Lines}"); Check("the server still works", (await Rooms.List(at)).Count == 0); sv.OneAddress(); many.Clear(); for (int i = 0; i < 30; i++) { var t = new TcpClient(); await t.ConnectAsync("127.0.0.1", sv.At); many.Add(t); } Check("with a VPN in front, many may come from one address", await Until(() => sv.Lines == 30), $"{sv.Lines} of 30, {sv.Addresses} address"); foreach (var t in many) t.Dispose(); sv.Dispose();
    }

    async Task Update()
    {
        string dir = Path.Combine(Path.GetTempPath(), "city rooms " + System.Environment.ProcessId); Directory.CreateDirectory(dir); try
        {
            foreach (var (a, b, yes) in new[] { ("5.2", "5.1", true), ("5.10", "5.9", true), ("5.2.1", "5.2", true), ("5.2", "5.2.0", false), ("5.1", "5.2", false), ("6", "5.9", true) }) Check($"{a} {(yes ? "is" : "is not")} newer than {b}", UpdateNote.Newer(a, b) == yes);
            using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256); using var other = ECDsa.Create(ECCurve.NamedCurves.nistP256); string pub = Convert.ToBase64String(key.ExportSubjectPublicKeyInfo()); string zip = Path.Combine(dir, "City-Game-9.9-Windows.zip"); var body = new byte[20 << 20]; new Random(3).NextBytes(body); using (var z = ZipFile.Open(zip, ZipArchiveMode.Create)) { foreach (var (n, b) in new[] { (Updates.Program, body), ("Read me.txt", Encoding.UTF8.GetBytes("new")), ("../evil.txt", new byte[5]) }) { using var s = z.CreateEntry(n, CompressionLevel.NoCompression).Open(); s.Write(b); } }
            var item = new UpdateNote.Item("City-Game-9.9-Windows.zip", new FileInfo(zip).Length, UpdateNote.ShaOf(zip)); string text = UpdateNote.Text("9.9", new[] { ("Windows", item), ("Mac", item) }); var note = UpdateNote.Sign(text, key); Check("a signed note is read", UpdateNote.Read(note, pub) is { Version: "9.9" } q && q.Files["Windows"] == item); var bad = (byte[])note.Clone(); bad[30] ^= 1; Check("a changed note is not", UpdateNote.Read(bad, pub) == null); Check("nor one signed by somebody else", UpdateNote.Read(UpdateNote.Sign(text, other), pub) == null); Check("nor one with a path in it", UpdateNote.Read(UpdateNote.Sign(UpdateNote.Text("9.9", new[] { ("Windows", item with { Name = "..\\x.zip" }) }), key), pub) == null); Check("nor one without a key", UpdateNote.Read(note, "") == null);
            string was = UpdateNote.Key; UpdateNote.Key = pub; try
            {
                var sv = new RoomServer(0, true); string at = $"127.0.0.1:{sv.At}"; Check("nothing to offer", await Rooms.Newest(at) == null); sv.Newest = new(note, new() { [item.Name] = zip }); var n = await Rooms.Newest(at); Check("the new version is offered", n?.Version == "9.9"); sv.Newest = new(bad, new() { [item.Name] = zip }); Check("a changed offer is ignored", await Rooms.Newest(at) == null); sv.Newest = new(note, new() { [item.Name] = zip });
                string to = Path.Combine(dir, "to"); Directory.CreateDirectory(to); string part = Path.Combine(to, item.Sha[..16] + ".part"); File.WriteAllBytes(part, File.ReadAllBytes(zip)[..(7 << 20)]); double first = -1; string got = await Updates.Fetch(at, item, to, x => { if (first < 0) first = x; }, default); Check("a broken-off download goes on where it was", first > 0.3 && UpdateNote.ShaOf(got) == item.Sha, $"began at {first:P0}");
                string wrong = Path.Combine(dir, "wrong.zip"); var w = File.ReadAllBytes(zip); w[5 << 20] ^= 1; File.WriteAllBytes(wrong, w); sv.Newest = new(note, new() { [item.Name] = wrong }); string no = await Fails(() => Updates.Fetch(at, item, to, null, default)); Check("a file with one wrong bit is thrown away", no?.StartsWith("The file that came is not") == true && Directory.GetFiles(to, "*").Length == 0, no); sv.Dispose();
                string exe = Path.Combine(dir, Updates.Program); File.WriteAllText(exe, "old"); File.WriteAllText(Path.Combine(dir, "Read me.txt"), "old"); if (!Game.Mac) { string fresh = Updates.Unpack(zip, exe); Check("unpacked beside the old one", new FileInfo(fresh).Length == body.Length && File.ReadAllText(exe) == "old" && File.ReadAllText(Path.Combine(dir, "Read me.txt")) == "new" && !File.Exists(Path.Combine(dir, "..", "evil.txt"))); } Check("the disk is asked first", Updates.Obstacle(exe, long.MaxValue / 2)?.Contains("too little space") == true && Updates.Obstacle(exe, 1000) == null);
            }
            finally { UpdateNote.Key = was; }
        }
        finally { Directory.Delete(dir, true); }
    }

    async Task Swap(bool mac)
    {
        string dir = Path.Combine(Path.GetTempPath(), "city swap & 100% ü " + System.Environment.ProcessId); Directory.CreateDirectory(dir); try
        {
            // a program that stands for the running game: the swap has to wait for it
            string exe = Path.Combine(dir, mac ? "City Game.app" : Updates.Program), fresh = exe + ".new"; void Make(string p, string s) { if (mac) { Directory.CreateDirectory(p); File.WriteAllText(Path.Combine(p, "x"), s); } else File.WriteAllText(p, s); } string Is(string p) => mac ? File.Exists(Path.Combine(p, "x")) ? File.ReadAllText(Path.Combine(p, "x")) : null : File.Exists(p) ? File.ReadAllText(p) : null; Make(exe, "old"); Make(fresh, "new");
            var psi = mac || Game.Linux ? new ProcessStartInfo("/bin/sleep", "3") : new ProcessStartInfo("ping", "-n 4 127.0.0.1") { CreateNoWindow = true, RedirectStandardOutput = true }; psi.UseShellExecute = false; using var run = Process.Start(psi); var held = mac || Game.Linux ? null : new FileStream(exe, FileMode.Open, System.IO.FileAccess.Read, FileShare.Read | FileShare.Delete); /* Windows holds a program that runs in the same way */ Updates.Swap(exe.Replace('\\', '/'), fresh.Replace('\\', '/'), /* as the engine writes them */ run.Id, false); await Task.Delay(1500); Check("waits while the game runs", Is(exe) == "old" && !run.HasExited); await run.WaitForExitAsync(); held?.Dispose(); Check("then the new one is in place", await Until(() => Is(exe) == "new" && Is(fresh) == null, 10), $"{Is(exe)}"); Check("the old one is kept until the new one runs", Is(exe + ".old") == "old");
            if (OperatingSystem.IsWindows()) { Make(exe, "old"); Make(fresh, "new"); var scan = new FileStream(fresh, FileMode.Open, System.IO.FileAccess.Read, FileShare.ReadWrite); Updates.Swap(exe.Replace('\\', '/'), fresh.Replace('\\', '/'), /* as the engine writes them */ run.Id, false); await Task.Delay(3000); scan.Dispose(); Check("a virus scanner that looks at the new one only delays it", await Until(() => Is(exe) == "new" && Is(fresh) == null, 10), Is(exe)); }
            Updates.Swap(exe.Replace('\\', '/'), fresh.Replace('\\', '/'), /* as the engine writes them */ run.Id, false); await Task.Delay(4000); Check("without a new one the game stays", Is(exe) == "new", $"{Is(exe)}");
        }
        finally { await Task.Delay(500); Directory.Delete(dir, true); }
    }
}
