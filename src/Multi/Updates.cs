using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>New versions from inside the game: the title screen asks the room server, and on the player's click the file is fetched, checked against the signed note and put in place of the running game, which then starts again.</summary>
public static class Updates
{
    public static string Mine => Shown(Session.Version.Split('/')[0]); static string Shown(string v) => v.StartsWith("0.") ? v[2..] : v; // the project calls 5.1 0.5.1
    public static string System_ => Game.Mac ? "Mac" : Game.Linux ? "Linux" : "Windows"; /// <summary>What the game is called in the zip, on a Mac the app is looked for instead.</summary>
    public static string Program => Game.Linux ? "CityGame.x86_64" : "CityGame.exe"; static bool Built => !OS.HasFeature("editor");
    /// <summary>The newest version when it is newer than this one and there is a file for this computer, else null.</summary>
    public static UpdateNote Found { get; private set; } static bool _asked; /// <summary>Whether GitHub or the room server said anything the last time.</summary>
    public static bool Answered { get; private set; }
    /// <summary>What the player gets to read once after an update, and any time from the title screen. Written anew for every version; RoomTest complains when it was forgotten.</summary>
    public const string NewsFor = "8.0"; public static readonly string[] News =
    {
        "New in 8: one Draw tool for every road. Two clicks, or a pull, and pull at the end to bend it. The pointer shows the price, the length and about how many cars will come. Bridges over highways and tracks come by themselves.",
        "Lanes adds or takes away a lane along any part of a road, Move takes a junction, an end or a bend somewhere else, and drawing along a road turns it into the kind in your hand.",
        "Highways of up to six lanes each way part and join lane by lane. Merge lanes come only where you ask for one.",
        "Transit lines are drawn from stop to stop, and the game guesses how many people will ride before you pay.",
        "Earthquakes and wildfires. You choose how often, or start one yourself.",
        "From about 2,000 people on, a town without schools, doctors and safety loses families.",
        "More of San Diego to build in any city: signs that hang over streets, the Leucadian, Captain Keno's, the Kraken, the Del Mar racetrack with its stables and fair halls, the airport, three malls, the state university and more. They stand at their real places in the new finished San Diego, a file of its own on GitHub.",
        "Big cities save, open and change faster, and use less memory. In very big ones the traffic could suddenly stand still for no reason; that is mended.",
        "In 7.3: two one-way roads, or two highways, join one two-way road side by side, each in its own half. Roads you have already stay as they are.",
        "Seven more landmarks of San Diego to build in any city, among them the Central Library with its dome, The Shell on the bay, the Air and Space Museum and the Balboa Theatre. The Santa Fe Depot is new from the ground up.",
        "The finished San Diego is new as well, a file of its own beside this version on GitHub: freeways that were missing in the east, better bridges and ramps, all the new landmarks at their real places. Your own San Diego stays as it is.",
        "At driveways cars leave a gap only where they would come to stand. Nobody parks right behind an intersection in a rush-hour lane, and nobody waits on the tracks at a level crossing.",
        "Train stops without a building keep clear of the streets.",
        "In the menus: the wheel over a window no longer moves the city, more numbers explain themselves, Borrow is gray while nobody lends, and the school icon waits until a town has 500 people.",
        "In 7.2: cars turn into a lot, and out of it, from the lane beside the middle of the road, those that turn around keep to one lane, and intersections share out their lanes better. A landmark: the offices of McParlane & Associates.",
        "In 7.1: the real San Diego. As land to build on: New city, San Diego, then The real San Diego. And as a finished city with 1.29 million people, a file of its own beside this version on GitHub. The finished one needs a strong computer.",
        "Landmarks of San Diego: 23 to build in any city, from the big hotel on the beach to an aircraft carrier in the harbor. Ships and the pier go into the water, off a street along the shore.",
        "Much smoother in very big cities, and they use far less of the processor.",
        "Tutorial, on the title screen: a small town, step by step, that shows you each button. Side goals beside the chapters give you more to do, and each says how to reach it.",
        "Places outside the map: say how many people come in from there to work, and how many go out.",
        "Custom city center: draw its shape by hand, set how many meters tall it may get, and pull at a curve for how the height falls off.",
        "The day on the streets is five times shorter: 6 minutes at the fastest speed, 40 at normal speed. Growth, money and the cars keep their pace.",
        "A parking map (City maps, Free parking) shows how many places are free in every street, lot and garage at this hour. Abandoned buildings have a map of their own too, instead of labels over the city.",
        "Parked cars drive out of a rush-hour lane before it opens, and nobody parks where that lane is needed for turning right.",
        "Buildings have proper backs, and open sides are closed.",
        "Since 7: unique buildings, a tab with 28 of them, from a donut bakery to a twisting tower. Your city can have one of each.",
        "Exact type, at the right end of the zone tray: say which building may come, for example only cottage courts.",
        "Homes and small shops look like the wealth of their street, and now and then something odd turns up.",
        "A rush-hour lane that is parking the rest of the day, a merge lane that runs all the way to the next ramp, and a tree brush.",
        "Trucks and cars turn side by side, cars get in from merge lanes at any speed, and arrows on the road show what a lane really does.",
        "Red on the map means cars in the streets. Jam warnings only stand where the jam is, and the road panel says how much a road can take.",
        "Lights give time to whoever needs it, green waves work both ways, and drivers choose their way by both.",
        "Drivers also park in the next neighborhood. Without a car, a lift costs money, so more people take the bus.",
        "A police headquarters for dense centers, and a fourth speed.",
        "Cities saved with this version do not open in older ones."
    };
    /// <summary>The first start with this version on a computer that had an older one.</summary>
    public static bool JustUpdated => Built && Settings.Seen != Mine;
    /// <summary>Where the releases lie for everybody to see, or null: tests with a server of their own ask only that one.</summary>
    public static Releases Page = Rooms.Use == null ? new() : null;
    /// <summary>Asks once each time the game runs; true when there is something new. Never complains: without a server there is just nothing to offer.</summary>
    public static async Task<bool> Look(bool again = false) { if (Found != null) return true; if (_asked && !again || !Built && Rooms.Use == null) return false; _asked = true; Answered = false;
        async Task<UpdateNote> Server() { try { return Rooms.Server == "" ? null : await Rooms.Newest(Rooms.Server); } catch (Rooms.Says) { return null; } } async Task<UpdateNote> Web() => Rooms.Use == null && Page != null && await Page.Note() is { } b ? UpdateNote.Read(b) : null;
        foreach (var n in await Task.WhenAll(Task.Run(Web), Task.Run(Server))) if (n != null) { Answered = true; if (n.Files.ContainsKey(System_) && UpdateNote.Newer(n.Version, Found?.Version ?? Mine)) Found = n; } return Found != null;
    }

    /// <summary>What is replaced: the program on Windows and Linux, the app on a Mac.</summary>
    public static string Target { get { string exe = OS.GetExecutablePath(); if (!Game.Mac) return exe; int at = exe.IndexOf(".app/", StringComparison.Ordinal); return at < 0 ? exe : exe[..(at + 4)]; } }
    /// <summary>Why it cannot be replaced where it lies, or null.</summary>
    public static string Obstacle(string target, long need)
    {
        if (target.Contains("/AppTranslocation/")) return "macOS runs the game from a hidden place. Quit, move City Game to the Applications folder in Finder and start it from there"; string dir = Path.GetDirectoryName(target);
        try { string t = Path.Combine(dir, ".city game " + System.Environment.ProcessId); File.WriteAllText(t, ""); File.Delete(t); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return $"The game may not change files in {dir}. Move it to a folder of your own first"; }
        try { long free = new DriveInfo(Path.GetFullPath(dir)).AvailableFreeSpace; if (free < need) return $"There is too little space on the disk: {need / 1e9:0.0} GB are needed, {free / 1e9:0.0} GB are free"; } catch (Exception e) when (e is IOException or ArgumentException or UnauthorizedAccessException) { } return null;
    }

    /// <summary>Fetches the file into a folder, goes on where an earlier try stopped, and checks it. Gives back the path. From GitHub when a version is given, from the room server when there is none or GitHub does not hand it out.</summary>
    public static async Task<string> Fetch(string server, UpdateNote.Item f, string dir, Action<double> at, CancellationToken stop, string version = null)
    {
        Directory.CreateDirectory(dir); string part = Path.Combine(dir, f.Sha[..16] + ".part"), done = Path.Combine(dir, f.Name); foreach (string old in Directory.GetFiles(dir, "*.part")) if (old != part) File.Delete(old); if (File.Exists(done)) File.Delete(done); int tries = 0; bool all = false; for (int i = 0; i < 3 && !all && version != null && Page != null; i++) { if (i > 0) await Task.Delay(1500, stop); all = await Page.Get(version, f, part, at, stop); } if (!all && server == "") throw new Rooms.Says("The download broke off. What is here already is kept: try again later");
        while (true)
        {
            long have = File.Exists(part) ? new FileInfo(part).Length : 0; if (have > f.Size) { File.Delete(part); have = 0; } if (have == f.Size) break; long was = have;
            try
            {
                var (t, s) = await Rooms.Call(server, $"GET\t{f.Name}\t{have}"); using (t)
                {
                    var p = await Rooms.Hear(s); if (p[0] != "SEND") throw new Rooms.Says(p.Length > 1 ? Session.Clean(p[1], 120) : "The room server gave an odd answer"); var b = new byte[1 << 17]; using var file = new FileStream(part, FileMode.Append, System.IO.FileAccess.Write);
                    while (have < f.Size) { using var c = CancellationTokenSource.CreateLinkedTokenSource(stop); c.CancelAfter(30000); int n = await s.ReadAsync(b.AsMemory(0, (int)Math.Min(b.Length, f.Size - have)), c.Token); if (n == 0) break; await file.WriteAsync(b.AsMemory(0, n), stop); have += n; at?.Invoke((double)have / f.Size); }
                }
            }
            catch (Exception e) when (e is IOException or OperationCanceledException && !stop.IsCancellationRequested) { }
            stop.ThrowIfCancellationRequested(); if (have == f.Size) break; tries = have > was ? 0 : tries + 1; if (tries >= 4) throw new Rooms.Says("The download keeps breaking off. What is here already is kept: try again later"); await Task.Delay(1500, stop);
        }
        string sha = await Task.Run(() => UpdateNote.ShaOf(part), stop); if (sha != f.Sha) { File.Delete(part); throw new Rooms.Says("The file that came is not the right one. Nothing was changed"); } File.Move(part, done); return done;
    }

    /// <summary>Takes the game out of the zip and lays it beside the one that runs. Only the game and its read-me are taken, whatever else is in there.</summary>
    public static string Unpack(string zip, string target)
    {
        string fresh = target + ".new"; Remove(fresh); if (!target.EndsWith(".app"))
        {
            using var z = ZipFile.OpenRead(zip); var e = z.Entries.FirstOrDefault(e => e.FullName == Program) ?? throw new Rooms.Says("The game is not in the file that came"); e.ExtractToFile(fresh); if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(fresh, File.GetUnixFileMode(fresh) | UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute); var read = z.GetEntry("Read me.txt"); string me = Path.Combine(Path.GetDirectoryName(target), "Read me.txt"); if (read != null && File.Exists(me)) try { read.ExtractToFile(me, true); } catch (Exception x) when (x is IOException or UnauthorizedAccessException) { } return fresh;
        }
        string dir = target + ".unpacked"; Remove(dir); var psi = new ProcessStartInfo("/usr/bin/ditto") { UseShellExecute = false }; foreach (string a in new[] { "-x", "-k", zip, dir }) psi.ArgumentList.Add(a); using (var p = Process.Start(psi)) p.WaitForExit(); // keeps rights and signature, a plain unzip does not
        string app = Directory.Exists(dir) ? Directory.GetDirectories(dir, "*.app", SearchOption.AllDirectories).OrderBy(x => x.Length).FirstOrDefault() : null; if (app == null) { Remove(dir); throw new Rooms.Says("The game is not in the file that came"); } Directory.Move(app, fresh); Remove(dir); return fresh;
    }
    static void Remove(string p) { if (File.Exists(p)) File.Delete(p); else if (Directory.Exists(p)) Directory.Delete(p, true); }

    /// <summary>Starts a little helper that waits until this game has ended, swaps the two and starts the new one. If the swap fails, the old one comes back.</summary>
    public static void Swap(string target, string fresh, int pid, bool start = true)
    {
        target = Path.GetFullPath(target); fresh = Path.GetFullPath(fresh); /* the engine writes paths with /, which "move" takes for an option */ string dir = Path.Combine(Path.GetTempPath(), "City Game update"); Directory.CreateDirectory(dir); ProcessStartInfo psi; if (!Game.Mac && !Game.Linux)
        {
            string f = Path.Combine(dir, "swap.cmd"); File.WriteAllText(f, string.Join("\r\n", "@echo off", "set P=\"%SystemRoot%\\System32\\ping.exe\" -n 2 127.0.0.1", "set /a N=0", ":wait", /* nobody can write to a program that runs */ "2>nul (call ) >>\"%CG_EXE%\" && goto free", "set /a N+=1", "%P% >nul", "if %N% lss 90 goto wait", "exit /b 1", ":free", "if not exist \"%CG_NEW%\" goto go", "set /a N=0", ":out", /* a virus scanner may hold a file for a moment: try again for a while */ "move /y \"%CG_EXE%\" \"%CG_EXE%.old\" >nul 2>nul", "if not exist \"%CG_EXE%\" goto in", "set /a N+=1", "%P% >nul", "if %N% lss 30 goto out", "goto go", ":in", "set /a N=0", ":put", "move /y \"%CG_NEW%\" \"%CG_EXE%\" >nul 2>nul", "if exist \"%CG_EXE%\" goto go", "set /a N+=1", "%P% >nul", "if %N% lss 30 goto put", "move /y \"%CG_EXE%.old\" \"%CG_EXE%\" >nul", ":go", "if \"%CG_GO%\"==\"1\" start \"\" \"%CG_EXE%\"", ""));
            psi = new ProcessStartInfo("cmd.exe") { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = dir, Arguments = $"/s /c \"\"{f}\"\"" }; // the whole path: some computers do not start a script by its name alone
        }
        else
        {
            string f = Path.Combine(dir, "swap.sh"); File.WriteAllText(f, "n=0; while kill -0 \"$CG_PID\" 2>/dev/null; do sleep 0.3; n=$((n+1)); [ $n -gt 400 ] && exit 1; done\nrm -rf \"$CG_EXE.old\"; mv \"$CG_EXE\" \"$CG_EXE.old\" || exit 1\nmv \"$CG_NEW\" \"$CG_EXE\" || mv \"$CG_EXE.old\" \"$CG_EXE\"\n[ \"$CG_GO\" = 1 ] || exit 0\ncase \"$CG_EXE\" in *.app) open \"$CG_EXE\";; *) cd \"$(dirname \"$CG_EXE\")\"; nohup \"$CG_EXE\" >/dev/null 2>&1 & ;; esac\n");
            psi = new ProcessStartInfo("/bin/sh") { UseShellExecute = false, WorkingDirectory = dir }; psi.ArgumentList.Add(f);
        }
        psi.Environment["CG_PID"] = pid.ToString(); psi.Environment["CG_EXE"] = target; psi.Environment["CG_NEW"] = fresh; psi.Environment["CG_GO"] = start ? "1" : "0"; Process.Start(psi);
    }
    /// <summary>The game before this one goes once the new one has reached its title screen.</summary>
    public static void Tidy() { if (!Built) return; string t = Target; Task.Run(() => { try { Remove(t + ".old"); Remove(t + ".new"); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } }); }
    public static string Folder => Path.Combine(OS.GetUserDataDir(), "update");
}
