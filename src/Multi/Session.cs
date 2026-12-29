using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>
/// Several players in one city: three, or as many as the room server allows. The host has the saved city and runs it; the others get all of it when they join, and from then on what changes (Sync.cs). Everybody sees where the others look,
/// what they point at, and what they are about to build (SessionView.cs). The menus are in HudParty.cs.
/// </summary>
public sealed partial class Session : Node
{
    public const int Port = 27520, Usual = RoomServer.Usual, Top = RoomServer.Top; /* Top: colors, shaders and the numbers of new roads are made for that many */ /// <summary>Tests stay on this computer: then no firewall asks anything.</summary>
    public static bool Home; public static readonly Color[] Paint = { new(1f, 0.70f, 0.25f), new(0.98f, 0.45f, 0.78f), new(0.35f, 0.92f, 0.72f), new(0.70f, 0.58f, 1f), new(0.86f, 0.92f, 0.32f), new(0.36f, 0.80f, 1f), new(1f, 0.47f, 0.38f), new(0.93f, 0.90f, 0.82f) }; /// <summary>The same colors as light, for the shaders.</summary>
    public static Vector3[] Lights => Paint.Select(c => c.SrgbToLinear()).Select(c => new Vector3(c.R, c.G, c.B)).ToArray();
    /// <summary>The game blinks in the bar of the desktop when something waits for the player while they are in another program.</summary>
    static void Call() { if (DisplayServer.GetName() != "headless" && !DisplayServer.WindowIsFocused()) DisplayServer.WindowRequestAttention(); }
    /// <summary>6.1.1 out of 0.6.1.1/12, the way the player knows it.</summary>
    public static string Shown_(string v) { v = (v ?? "").Split('/')[0]; return v.StartsWith("0.") ? v[2..] : v; }
    /// <summary>Why somebody with another version can't play in the same city, and which of the two has to do something. Said to whoever plays the first one.</summary>
    public static string Differ(string mine, string theirs, string who)
    {
        string a = Shown_(mine), b = Shown_(theirs); if (UpdateNote.Newer(a, b)) return $"{who} still plays version {b} and you play {a}. They have to update first"; return UpdateNote.Newer(b, a) ? $"{who} plays version {b} and you play {a}. Update your game first: the button is on the title screen" : $"{who} plays another build of version {b}. Both need the same one";
    }
    /// <summary>What makes two games fit together: another version may build another city from the same data.</summary>
    public static string Version => Pretend ?? (string)ProjectSettings.GetSetting("application/config/version") + "/" + SaveGame.Format; /// <summary>For tests: a game that says it is another version.</summary>
    public static string Pretend;
    /// <summary>What a list of cities says about one that is played with another version, or null.</summary>
    public static string Differs(string theirs) => theirs == Version ? null : UpdateNote.Newer(Shown_(theirs), Shown_(Version)) ? $"plays version {Shown_(theirs)}: update your game to join" : UpdateNote.Newer(Shown_(Version), Shown_(theirs)) ? $"still plays version {Shown_(theirs)}" : "plays another build of this version";

    public sealed class Player
    {
        public int Seat; public string Name = "Player", Wish; /* the name before it became "... 2" */ public Link L; /* let in, and has the city */ public bool Wants, In; /* the city is open on the other screen */ public bool Set; /* traffic was counted meanwhile */ public bool Missed; public long Size; public uint Ack; public byte Turn; public double Since; public Color C => Paint[Math.Clamp(Seat, 0, Top - 1)];
        /// <summary>Where the camera is, where it looks, and what the pointer is on; Seen is what is drawn, which follows smoothly.</summary>
        public Vector3 Cam, SeenCam; public Quaternion Look = Quaternion.Identity, SeenLook = Quaternion.Identity; public Vector3 Focus; public float Fov = 48, Aspect = 1.7f, Dist = 500, SeenDist = 500; public Vector3? Cursor; public Vector3 SeenCursor; public string Doing = ""; public bool Here, Fresh; public byte[] Ghost; public bool GhostNew; /// <summary>What this player has selected, see Game.Picked.</summary>
        public (byte kind, int id, Vector2 at) Pick;
    }
    readonly Game _g; public Session(Game g) { _g = g; Name = "Party"; } City C => _g.City; City _c; City.Sync _sync; Action _off;
    public bool Hosting { get; private set; } public bool Joined { get; private set; } public bool Joining { get; private set; } public bool On => Hosting || Joined; public Player Me { get; private set; } = new(); public readonly List<Player> Others = new(), Knocking = new(); /// <summary>Counts up when somebody comes, goes or knocks.</summary>
    public int Changes { get; private set; } public string Status { get; private set; } = ""; public int At { get; private set; } public string Address => $"{(Home ? "127.0.0.1" : Finder.Here())}:{At}"; public City.Sync Sync => _sync; public Link Host_ => _host;
    TcpListener _door; Finder _bell; readonly ConcurrentQueue<Link> _came = new(); Link _host; byte _turn; double _pulse, _here; bool _free; int _asked, _pulses; Task<byte[]> _count, _first; byte[] _newest; string _last;

    public static string Clean(string s, int most) { s = new string((s ?? "").Where(ch => !char.IsControl(ch)).ToArray()).Trim(); return s.Length > most ? s[..most] : s; }
    static string Named(string s) { s = Clean(s, 24); return s == "" ? "Player" : s; }

    // ------------------------------------------------------------ opening and leaving

    /// <summary>Opens the city that is played to others. Null when that worked, else why not.</summary>
    public string Host(int port = Port)
    {
        if (Hosting) return null; if (Joined) return "You are a guest in this city"; if (C == null || !_g.Playing) return "Open a city first"; TcpListener l = null; for (int i = 0; i < 10 && l == null; i++) try { l = new TcpListener(Home ? IPAddress.Loopback : IPAddress.Any, port + i) { ExclusiveAddressUse = true }; l.Start(4); At = port + i; } catch (SocketException) { l = null; }
        if (l == null) return "No free port for the others to connect to"; _door = l; Hosting = true; _g.Hud.DevChanged(); Me = new Player { Seat = 0, Name = Named(Settings.Player) }; string v = Version; try { _bell = new Finder(() => $"CityGame!\n{At}\n{_heads}\n{v}\n{Me.Name}\n{_title}\n{_limit}", Home); } catch (SocketException) { /* they can still type the address */ }
        _ = Answer(l); Adopt(C); Changes++; return null;
    }
    RoomLine _room; int _roomSeen; /// <summary>The room on the server this city is open in, if any.</summary>
    public RoomLine Room => _room; volatile int _limit = Usual; /// <summary>How many players may be in this city, the host included: what the room server allows while the city is open there, else three.</summary>
    public int Most => _limit = _room?.Most ?? Usual;
    /// <summary>Opens a room on the room server: a public one that everybody sees in the list, or a private one for whoever has the code. Opens the city to others too if it is not yet. Null when that worked, else why not.</summary>
    public string OpenRoom(bool open) { if (Rooms.Server == "") return "No room server is set"; if (Host() is { } why) return why; CloseRoom(); _room = new RoomLine(Rooms.Server, open, C.Name, Me.Name, Version, Top, l => { if (_came.Count > 8) l.Dispose(); else _came.Enqueue(l); }); _roomSeen = -1; Changes++; return null; }
    public void CloseRoom() { if (_room == null) return; _room.Dispose(); _room = null; Changes++; }
    volatile int _heads = 1; volatile string _title = "";
    async Task Answer(TcpListener l) { while (true) try { var t = await l.AcceptTcpClientAsync(); if (_came.Count > 8) { t.Dispose(); continue; } _came.Enqueue(new Link(t)); } catch (ObjectDisposedException) { return; } catch (Exception) { if (_door != l) return; await Task.Delay(200); } }
    /// <summary>Ends playing together. The host's city goes on, a guest goes back to the title.</summary>
    public void Stop(bool title = true)
    {
        bool guest = Joined; foreach (var p in Others.Concat(Knocking)) { p.L?.Send(Msg.Bye, Array.Empty<byte>()); p.L?.Dispose(); } if (Joined || Joining) { _host?.Send(Msg.Bye, Array.Empty<byte>()); _host?.Dispose(); } _host = null; CloseRoom(); var door = _door; _door = null; door?.Stop(); _bell?.Dispose(); _bell = null; while (_came.TryDequeue(out var l)) l.Dispose(); Others.Clear(); Knocking.Clear(); Drop(); Hosting = Joined = Joining = false; Status = ""; Changes++; ClearView(); if (guest && title) _g.Title();
    }
    void Drop() { _sync?.Stop(); _sync = null; _off?.Invoke(); _off = null; _count = _first = null; if (_c != null) { _c.Shared = false; _c.GuestsCount = false; if (Hosting) _c.TakeSeat(0, 1); } _c = null; }
    /// <summary>Joins somebody's city: an address, with or without a port.</summary>
    public async void Join(string at)
    {
        if (On || Joining) return; at = at.Trim(); if (at == "") return; Joining = true; _last = at; Status = "Connecting"; Changes++; string host = at; int port = Port; int k = at.LastIndexOf(':'); if (k > 0 && at.IndexOf(':') == k && int.TryParse(at[(k + 1)..], out int q) && q is > 0 and < 65536) { host = at[..k]; port = q; }
        Link l; if (RoomServer.Code(at) is { } code && Rooms.Server != "") { Status = "Asking for the room"; try { l = await Rooms.Join(Rooms.Server, code); } catch (Exception e) { if (!Joining) return; Joining = false; Status = e is Rooms.Says ? e.Message : "The room server does not answer"; Changes++; return; } } else try { l = await Link.To(host, port); } catch (Exception) { if (!Joining) return; Joining = false; Status = AtHome(host) ? "Nobody answers at that address. Addresses like this one only work in the same home network. Over the internet you need the code of the host's room, like ABC-DEF, or the outside address of their home" : "Nobody answers at that address. The host has to open their city first, and their router has to pass the port on. How to play, Playing with friends says how"; Changes++; return; }
        if (!Joining || !IsInstanceValid(this)) { l.Dispose(); return; } l.Trusted = true; _host = l; Me = new Player { Name = Named(Settings.Player) }; var w = new Wire(); w.W.Write("CityGame"); w.W.Write(Version); w.W.Write(Me.Name); l.Send(Msg.Hello, w.Bytes); Status = "Waiting to be let in"; Changes++;
    }
    /// <summary>An address that means something only inside one home.</summary>
    static bool AtHome(string host) => IPAddress.TryParse(host, out var a) && a.AddressFamily == AddressFamily.InterNetwork && a.GetAddressBytes() is var b && (b[0] == 10 || b[0] == 192 && b[1] == 168 || b[0] == 172 && b[1] is >= 16 and < 32 || b[0] == 169 && b[1] == 254);
    public void Again() { string at = _last; if (at != null) Join(at); }
    /// <summary>A guest who lost the others: what is on the screen is only a copy of the host's city. It stands still and nothing can be built in it, until they are back in or leave it.</summary>
    public bool Adrift => !On && _g.Playing && !_g.Busy && C is { Guest: true }; /// <summary>Whose city this player was in last.</summary>
    public string HostWas { get; private set; } = "the host"; bool _adrift;
    void Drift() { if (Adrift) { _adrift = true; C.Paused = true; if (_g.Tool != null) _g.SetTool(null); } else if (_adrift && !_g.Busy) { _adrift = false; if (Joining) Stop(false); } } /* left the copy for the title or another city: nobody waits any more */
    public void Let(Player p, bool yes)
    {
        if (!Knocking.Remove(p)) return; Changes++; if (!yes || Others.Count >= Most - 1) { Refuse(p.L, yes ? "The city is full" : $"{Me.Name} did not let you in"); return; }
        if (p.Wish != null && Me.Name != p.Wish && !Others.Concat(Knocking).Any(o => o != p && o.Name == p.Wish)) p.Name = p.Wish; /* their old line was still open when they knocked */ p.Seat = SeatFor(p.Name); p.L.Trusted = true; p.Wants = true; Others.Add(p); _heads = Others.Count + 1; Tell(); _g.Hud.Toast($"{p.Name} is joining", 1);
    }
    static void Refuse(Link l, string why) { var w = new Wire(); w.W.Write(why); l.Send(Msg.No, w.Bytes); l.Dispose(); }
    /// <summary>The host sends somebody away.</summary>
    public void Remove(Player p) { if (Hosting) Gone(p, "The host ended your visit", $"{p.Name} is out"); }
    /// <summary>Who had which seat, and with it which color. Whoever comes back gets it again; the seat of somebody who left goes to another only when no other is free.</summary>
    readonly Dictionary<string, int> _seats = new();
    int SeatFor(string name)
    {
        var free = Enumerable.Range(1, Top - 1).Where(s => Others.All(o => o.Seat != s)).ToList(); int seat = _seats.TryGetValue(name, out int had) && free.Contains(had) ? had : free.Where(s => !_seats.ContainsValue(s)).Append(free[0]).First();
        foreach (var o in _seats.Where(x => x.Value == seat).Select(x => x.Key).ToArray()) _seats.Remove(o); _seats[name] = seat; return seat;
    }
    void Gone(Player p, string tell, string say) { if (!Others.Remove(p)) return; if (tell != null) Refuse(p.L, tell); else p.L.Dispose(); _heads = Others.Count + 1; Forget(p); Changes++; Tell(); _g.Hud.Toast(say, 0); if (Others.Count == 0) { _sync?.Stop(); _sync = null; if (_c != null) _c.Shared = false; } }
    /// <summary>Tells everybody who is there.</summary>
    void Tell() { var w = new Wire(); w.W.Write((byte)(Others.Count + 1)); foreach (var p in Others.Prepend(Me)) { w.W.Write((byte)p.Seat); w.W.Write(p.Name); } foreach (var p in Others) if (p.In) p.L.Send(Msg.Who, w.Bytes); }
    void ReadWho(byte[] b) { var f = new Wire(b); int n = f.R.ReadByte(); var l = new List<(int seat, string name)>(); for (int i = 0; i < n; i++) l.Add((f.R.ReadByte(), Named(f.R.ReadString()))); foreach (var p in Others.ToArray()) if (!l.Any(x => x.seat == p.Seat && x.name == p.Name)) { Others.Remove(p); Forget(p); if (Joined) _g.Hud.Toast($"{p.Name} has left", 0); } foreach (var (seat, name) in l) if (seat != Me.Seat && Others.All(o => o.Seat != seat)) { Others.Add(new Player { Seat = seat, Name = name }); if (Joined && seat > 0) _g.Hud.Toast($"{name} is here", 1); } Changes++; }

    // ------------------------------------------------------------ the host

    void Adopt(City c)
    {
        Drop(); _c = c; if (!Hosting) return; _title = c.Name; void News(News n) { var w = new Wire(); w.W.Write(n.Text); w.W.Write((byte)n.Kind); w.W.Write(n.Where != null); var p = n.Where ?? default; w.X(ref p); All(Msg.News, w.Bytes); } void Counted() { if (!c.GuestsCount && Others.Any(p => p.In)) _count = c.SendTraffic(); } c.Newsflash += News; c.TrafficUpdated += Counted; _off = () => { c.Newsflash -= News; c.TrafficUpdated -= Counted; };
    }
    void All(Msg m, byte[] b, Player but = null) { foreach (var p in Others) if (p.In && p != but) p.L.Send(m, b); }
    byte[] Head(Player p, byte[] body) { var w = new Wire(); w.W.Write(p.Ack); w.W.Write(body); return w.Bytes; }
    /// <summary>What changed goes to everybody who has the city.</summary>
    void Spread() { if (_sync == null || !Others.Any(p => p.In)) return; var body = _sync.Pulse(); foreach (var p in Others) if (p.In) p.L.Send(Msg.Diff, Head(p, body)); }
    void HostStep(double dt)
    {
        while (_came.TryDequeue(out var l)) { if (Knocking.Count >= 6) { l.Dispose(); continue; } Knocking.Add(new Player { L = l, Name = "" }); }
        foreach (var p in Knocking.ToArray()) { p.Since += dt; if (p.L.Dead || p.Name == "" && p.Since > 15) { Knocking.Remove(p); p.L.Dispose(); Changes++; continue; } while (p.L.Next(out var m, out var b)) { if (m == Msg.Bye) { Knocking.Remove(p); p.L.Dispose(); Changes++; break; } if (m == Msg.Hello && p.Name == "") Hello(p, b); } }
        if (_g.Busy || !_g.Playing || C == null) return; if (C != _c) { Adopt(C); _turn++; foreach (var p in Others) { p.Wants = true; p.In = false; } }
        // The city goes to whoever waits for it: first the traffic is written down, then everything in one moment.
        if (Others.Any(p => p.Wants)) { _first ??= C.SendTraffic() ?? Task.FromResult(Array.Empty<byte>()); if (_first.IsCompleted) { var t = _first.IsCompletedSuccessfully ? _first.Result : Array.Empty<byte>(); _first = null; Hand(t); } }
        if (_count is { IsCompleted: true } done) { _count = null; if (done.IsCompletedSuccessfully) foreach (var p in Others) if (!p.In) continue; else if (!p.Set) { p.Missed = true; _newest = done.Result; } else if (p.L.Waiting < 24 << 20) p.L.Send(Msg.Traffic, done.Result); }
        _ = Most; if (_room != null) { _room.Set(_heads, C.Name); if (_room.Changes != _roomSeen) { _roomSeen = _room.Changes; Changes++; } } if ((_pulse -= dt) <= 0) { _pulse = 0.25; _title = C.Name; Spread(); }
        foreach (var p in Others.ToArray())
        {
            if (p.L.Dead) { Gone(p, null, $"{p.Name} has left"); continue; } if (p.L.Waiting > 200 << 20 && p.In) { Gone(p, "The connection is too slow", $"{p.Name} could not keep up and is out"); continue; }
            try { for (int n = 0; n < 60 && p.L.Next(out var m, out var b); n++) if (!Take(p, m, b)) break; } catch (Exception e) { GD.PushWarning($"Playing together: {e}"); Gone(p, "The games did not understand each other", $"{p.Name} is out: the games did not understand each other"); }
        }
    }
    void Hello(Player p, byte[] b)
    {
        string v; try { var f = new Wire(b); if (f.R.ReadString() != "CityGame") throw new InvalidDataException(); v = Clean(f.R.ReadString(), 24); p.Name = Named(f.R.ReadString()); } catch (Exception) { Knocking.Remove(p); p.L.Dispose(); return; }
        if (v != Version) _g.Hud.Toast($"{p.Name} could not join. {Differ(Version, v, p.Name)}", 3); string why = v != Version ? Differ(v, Version, Me.Name) : Others.Count >= Most - 1 ? "The city is full" : null; if (why != null) { Knocking.Remove(p); Refuse(p.L, why); return; } foreach (var o in Others.Concat(Knocking)) if (o != p && o.Name == p.Name || Me.Name == p.Name) { p.Wish = p.Name; p.Name = Named(p.Name.Length > 22 ? p.Name[..22] : p.Name) + " 2"; break; } Changes++; Sfx.Play("news"); Call();
    }
    /// <summary>For tests: send the tables too that a guest has no use for.</summary>
    public static bool FullTables;
    void Hand(byte[] traffic)
    {
        if (_sync == null) { _c.Shared = true; _c.TakeSeat(0, Top); _sync = new City.Sync(_c, false); } else Spread(); var city = traffic.Length > 0 && !_c.GuestsCount && !FullTables ? SaveGame.Lean(_c) : SaveGame.Bytes(_c); var to = new List<Player>(); foreach (var p in Others) if (p.Wants) { p.Wants = p.Set = p.Missed = false; p.In = true; p.Size = 0; p.Ack = 0; p.Turn = _turn; var w = new Wire(); w.W.Write(_turn); w.W.Write(city.Length); w.W.Write(traffic.Length); w.W.Write((byte)p.Seat); w.W.Write(_c.GuestsCount); w.W.Write(Me.Name); p.L.Send(Msg.City, w.Bytes); to.Add(p); } Tell();
        // Said first, packed on other threads. What changes in the city meanwhile goes in between and waits over there until the city is open.
        byte turn = _turn; int row = (W.TileN + 1) * 2; _ = Task.Run(() => { try { var z = Parcel.Pack(turn, city, traffic, row); foreach (var p in to) { p.Size = z.Sum(x => (long)x.Length); for (int i = 0; i < z.Length; i++) p.L.Send(Msg.Piece, z[i]); } } catch (Exception e) { GD.PushError(e.ToString()); foreach (var p in to) p.L.Dispose(); } });
    }
    /// <summary>How far somebody is who was let in. Nothing once they are in the city.</summary>
    public string Progress(Player p) => !Hosting || p == Me || p.Set ? null : p.Wants || p.Size == 0 ? "packing the city" : p.L.Pieces > 0 ? $"getting the city, {100 * Math.Clamp(1 - p.L.Waiting / (double)p.Size, 0, 0.99):0}%" : "opening the city";
    /// <summary>A line of text to everybody in the city, so players (and programs that play) can agree on things.</summary>
    public void Say(string text) { text = Clean(text, 3000); while (text.Length > 300) { int cut = text.LastIndexOf(' ', 299); if (cut < 150) cut = 299; Say(text[..cut]); text = text[cut..].Trim(); } if (text == "" || !On) return; Hear(Me.Name, text); var w = new Wire(); w.W.Write(Me.Name); w.W.Write(text); if (Hosting) All(Msg.Say, w.Bytes); else _host?.Send(Msg.Say, w.Bytes); }
    public readonly List<(string who, string text)> Said = new(); void Hear(string who, string text) { if (Said.Count < 5000) Said.Add((who, text)); if (who != Me.Name) Call(); } // Hud.ChatFrame shows it
    bool Take(Player p, Msg m, byte[] b)
    {
        if (m == Msg.Say) { if (!p.In || b.Length > 2000) return true; var f = new Wire(b); f.R.ReadString(); string t = Clean(f.R.ReadString(), 300); if (t == "") return true; Hear(p.Name, t); var w = new Wire(); w.W.Write(p.Name); w.W.Write(t); All(Msg.Say, w.Bytes, p); return true; }
        if (m == Msg.Bye) { Gone(p, null, $"{p.Name} has left"); return false; } if (m is Msg.Here or Msg.Ghost) { if (b.Length < 200000) { Note(p, m, b); var w = new Wire(); w.W.Write((byte)p.Seat); w.W.Write(b); All(m, w.Bytes, p); } return true; }
        if (_sync == null || !p.In || b.Length == 0 || b[0] != p.Turn) return true; /* about a city that is not played any more */ b = b[1..]; switch (m)
        {
            case Msg.Ready: _sync.TellAll(); if (!p.Set) _g.Hud.Toast($"{p.Name} is in the city", 1); p.Set = true; if (p.Missed && _newest != null) p.L.Send(Msg.Traffic, _newest); p.Missed = false; Changes++; break; case Msg.Diff: p.Ack = _sync.FromGuest(b); break;
            case Msg.Ask: Spread(); if (_sync.Answer(b, out int wrong, p.Seat) is { } fix) { Mended += wrong; p.L.Send(Msg.Fix, Head(p, fix)); } break;
            case Msg.Wish: { var f = new Wire(b); var w = (City.Wish)f.R.ReadByte(); string s = f.R.ReadString(); double x = f.R.ReadDouble(); if (w == City.Wish.Land) { Land(s); return false; } if (double.IsFinite(x)) { _c.Grant(w, s, x); if (w == City.Wish.Wear) _sync.Soon(Sect.Wear); } break; }
        }
        return true;
    }
    /// <summary>How many drawers of a guest's city had to be put right.</summary>
    public int Mended { get; private set; }
    /// <summary>A guest buys land: the host's city grows, and everybody gets it anew.</summary>
    void Land(string s) { var l = new List<(int, int)>(); foreach (var q in s.Split(';')) { var k = q.Split(','); if (k.Length == 2 && int.TryParse(k[0], out int x) && int.TryParse(k[1], out int z) && l.Count < 200) l.Add((x, z)); } var ok = City.Reachable(l, out _); if (ok.Count == 0) return; double cost = _c.LandPrice(ok); if (!_c.Free) { if (_c.Money < cost) return; _c.Money -= cost; } var c = _c; _g.Grow(ok, () => _g.Hud.Toast($"{ok.Count} new square{(ok.Count == 1 ? "" : "s")} of land", 1), () => { if (!c.Free) c.Money += cost; }); }

    // ------------------------------------------------------------ a guest

    void GuestStep(double dt)
    {
        if (_host == null) return; if (_g.Busy) return; if (_c != null && (_pulse -= dt) <= 0) { _pulse = 0.25; Mine(); _pulses++; int n = _asked < City.Sync.Parts ? 4 : _pulses % 4 == 0 ? 1 : 0; for (int i = 0; i < n; i++, _asked++) To(Msg.Ask, _sync.Question()); }
        try { while (_host != null && _host.Next(out var m, out var b)) if (!Hear(m, b)) return; } catch (Exception e) { GD.PushWarning($"Playing together: {e}"); Lost("The games did not understand each other"); return; }
        if (_host is { Dead: true }) Lost(Joined ? "The connection was lost" : "The host is gone");
    }
    void Mine() { if (_sync.Pulse() is { } b) To(Msg.Diff, b); }
    void To(Msg m, byte[] b) { var w = new Wire(); w.W.Write(_turn); w.W.Write(b); _host.Send(m, w.Bytes); }
    void Lost(string why) { bool was = Joined; Stop(false); Status = why; Changes++; if (was) { C.Paused = true; _g.Hud.OpenLost(); } }
    /// <summary>False when nothing more may be read for now.</summary>
    bool Hear(Msg m, byte[] b)
    {
        switch (m)
        {
            case Msg.No: Lost(Clean(new Wire(b).R.ReadString(), 200)); return false; case Msg.Bye: Lost("The host has closed the city"); return false; case Msg.City: Enter(b); return false; case Msg.Who: ReadWho(b); return true; case Msg.Say: { var f = new Wire(b); string who = Named(f.R.ReadString()); Hear(who, Clean(f.R.ReadString(), 300)); return true; }
            case Msg.Here or Msg.Ghost: { int seat = b[0]; if (Others.Find(p => p.Seat == seat) is { } o) Note(o, m, b[1..]); return true; }
        }
        if (_sync == null) return true; switch (m)
        {
            case Msg.Diff: case Msg.Fix: Mine(); _sync.FromHost(BitConverter.ToUInt32(b), b[4..]); if (m == Msg.Fix) Mended++; break; case Msg.Traffic: _c.TakeTraffic(b); break;
            case Msg.News: { var f = new Wire(b); string t = f.R.ReadString(); int kind = f.R.ReadByte(); bool at = f.R.ReadBoolean(); var p = Vector3.Zero; f.X(ref p); _g.Hud.News(new News(t, at ? p : null, kind)); break; }
        }
        return true;
    }
    void Enter(byte[] b)
    {
        var f = new Wire(b); _turn = f.R.ReadByte(); f.R.ReadInt32(); bool counted = f.R.ReadInt32() > 0; int seat = f.R.ReadByte(); bool own = f.R.ReadBoolean(); string host = Named(f.R.ReadString()); byte turn = _turn; var link = _host; var box = link.Coming(turn) ?? throw new InvalidDataException("no city"); Me.Seat = seat; Status = "Opening the city"; Changes++;
        var was = Joined ? C : null; var o = W.Origin; var (focus, dist, yaw, pitch) = (_g.Rig.Focus, _g.Rig.Dist, _g.Rig.Yaw, _g.Rig.Pitch); Drop(); if (was == null) Others.Clear(); if (Others.All(p => p.Seat != 0)) Others.Add(new Player { Seat = 0, Name = host }); Joined = true; Joining = false; HostWas = host;
        City Make() { try { var c = SaveGame.FromStream(box); c.Guest = c.Shared = true; c.GuestsCount = own; c.TakeSeat(seat, Top); var t = box.Traffic(); if (counted) c.TakeTraffic(t); return c; } finally { link.Done(turn); } }
        Opening.Coming = () => { var (got, size) = box.Come; return box.Whole ? (null, 1) : size == 0 ? ($"{host} is packing the city", 0) : ($"Getting the city, {got / 1e6:0} of {size / 1e6:0} MB", got / (float)size); };
        _g.Open(Make, true, was == null ? $"Joining {host}" : "Getting the city again", () => { _c = C; _asked = _pulses = 0; _c.Ask = (w, s, x) => { var q = new Wire(); q.W.Write((byte)w); q.W.Write(s ?? ""); q.W.Write(x); To(Msg.Wish, q.Bytes); }; _sync = new City.Sync(_c, true); To(Msg.Ready, Array.Empty<byte>()); Status = ""; Changes++; if (was == null) _g.Hud.Toast($"You are in {_c.Name} with {host}", 1); }, () => Lost(box.Lost ? "The connection was lost while the city was on its way" : "The city could not be opened"),
            () => { if (was == null || C.Name != was.Name) return; var by = o - W.Origin; _g.Rig.Focus = focus + new Vector3(by.X, 0, by.Y); _g.Rig.Dist = dist; _g.Rig.Yaw = yaw; _g.Rig.Pitch = pitch; _g.Rig.Jump(); });
    }

    // ------------------------------------------------------------ every frame

    public override void _Process(double delta)
    { using var _lapse = City.Lapse("frame Session");
        Drift(); if (Hosting) HostStep(delta); else if (Joined || Joining) GuestStep(delta); if (On && !_g.Busy && C != null) { if (C.Free != _free) { _free = C.Free; if (Joined) _g.Hud.DevChanged(); } if ((_here -= delta) <= 0) { _here = 0.05; Send(); } View((float)delta); }
    }
    public override void _ExitTree() { if (On || Joining) Stop(false); }
}