using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace CityGame;

/// <summary>A resident the player has met. Everyone else is worked out on the spot; these keep their name, home, job and history, and their life goes on.</summary>
public sealed class Known
{
    public Person P; public double Met, Seen, Born, Moved, JobSince, GoneSince; public bool Keep; public byte Kids; public string Address = "", WorkName = "";
    /// <summary>Empty while they live here. "away" can come back, "dead" can't.</summary>
    public string Gone = "";
    public readonly List<(double day, string text)> Life = new();
    public void Note(double day, string text) { Life.Add((day, text)); if (Life.Count > 30) Life.RemoveAt(1); }
}

public sealed partial class City
{
    public readonly List<Known> Friends = new(); readonly Dictionary<(int, int), Known> _knownAt = new();
    public Known KnownAt(int home, int index) => _knownAt.Count == 0 ? null : _knownAt.GetValueOrDefault((home, index));
    public event Action<Known, string> FriendNews;

    /// <summary>Remembers someone from now on. Makes room by forgetting whoever was looked at longest ago, but never anyone marked to keep.</summary>
    public Known Meet(Person p)
    {
        if (p == null) return null; var k = p.Tie ?? KnownAt(p.Home, p.Index); if (k != null) { k.Seen = Day; return k; } if (!Buildings.TryGetValue(p.Home, out var h)) return null;
        if (!TrimFriends(Settings.PeopleLimit - 1)) return null;
        k = new Known { P = p, Met = Day, Seen = Day, Born = Day - p.Age * 365 - p.Seed % 365, Moved = Day - p.Since * 365 - p.Seed % 200, JobSince = Day - p.Seed % 1400, Address = People.PlaceName(this, h) }; p.Tie = k;
        if (Buildings.TryGetValue(p.Work, out var w)) k.WorkName = People.PlaceName(this, w); Friends.Add(k); _knownAt[(p.Home, p.Index)] = k; k.Note(Day, $"You met {p.First}."); return k;
    }
    public bool TrimFriends(int limit)
    {
        while (Friends.Count > Math.Max(0, limit)) { var old = Friends.Where(x => !x.Keep).OrderBy(x => x.Gone == "" ? 1 : 0).ThenBy(x => x.Seen).FirstOrDefault(); if (old == null) return false; Forget(old); } return true;
    }
    public void Forget(Known k) { Friends.Remove(k); if (KnownAt(k.P.Home, k.P.Index) == k) _knownAt.Remove((k.P.Home, k.P.Index)); k.P.Tie = null; }

    void Tell(Known k, string text) { k.Note(Day, text); if (k.Keep) FriendNews?.Invoke(k, text); }

    /// <summary>One month in the lives of everyone the player knows, driven by the numbers of the street and neighborhood they live in.</summary>
    void FriendsMonth() { foreach (var k in Friends.ToArray()) LiveOn(k); }
    /// <summary>Losing a home or a workplace is felt the same day, not at the end of the month.</summary>
    void FriendsDay() { foreach (var k in Friends.ToArray()) if (k.Gone == "" && (!Buildings.ContainsKey(k.P.Home) || k.P.Work != 0 && !Buildings.ContainsKey(k.P.Work))) LiveOn(k); }

    void LiveOn(Known k)
    {
        do
        {
            var p = k.P; var r = new Random(People.Mix(People.Mix((int)Day, p.Seed), Seed + 17)); if (k.Gone == "dead") continue; p.Age = (int)((Day - k.Born) / 365);
            if (k.Gone == "away") { if (Day - k.GoneSince > 300 && r.Next(30) == 0 && Vacancy(p, null, r) is { } back) { k.Gone = ""; Settle(k, back, r); Tell(k, $"Came back to the city and moved into {k.Address}."); } continue; }
            if (p.Age >= 74 && r.NextDouble() < 0.0016 * Math.Exp((p.Age - 74) * 0.11)) { Leave(k, "dead", $"Died at {p.Age}."); continue; }

            // Home: they lose it with the building, and now and then they move because the street wears them down or life changes.
            bool lost = !Buildings.TryGetValue(p.Home, out var h) || h.State != BuildState.Active || h.Count < 1; bool fedUp = !lost && (h.Desirability < 0.33f || (h.Edge?.CommuteMin ?? 0) > 40);
            if (lost || r.NextDouble() < (fedUp ? 0.06 : 0.006))
            {
                var to = Vacancy(p, h, r); string from = k.Address;
                if (to != null) { Settle(k, to, r); h = to; Tell(k, lost ? $"Had to leave {from} and found a place at {k.Address}." : fedUp ? $"Had enough of {from} and moved to {k.Address}." : $"Moved from {from} to {k.Address}."); }
                else if (lost) { Leave(k, "away", $"Lost {p.Their} home at {from}, found nothing affordable and left the city."); continue; }
            }
            if (!lost) k.Address = People.PlaceName(this, h); p.Since = (int)((Day - k.Moved) / 365); float idle = HoodOf(h)?.JoblessOf(p.Wealth) ?? Unemployment;

            // Work: the same shortage or surplus of jobs that the neighborhood has.
            if (!p.Retired && p.Age >= 67) { Tell(k, p.Work != 0 ? $"Retired from {k.WorkName}{Years(k.JobSince)}." : "Retired."); p.Retired = true; p.Work = 0; p.Job = "Retired"; }
            else if (p.Work != 0)
            {
                if (!Buildings.TryGetValue(p.Work, out var w) || w.State != BuildState.Active || w.Count < 1) { Tell(k, $"Lost {p.Their} job when {k.WorkName} closed."); Jobless(p); }
                else if (r.NextDouble() < 0.0022 * (1 + 9 * idle) / Math.Max(0.5f, Region)) { Tell(k, $"Was let go at {k.WorkName}{Years(k.JobSince)}."); Jobless(p); }
                else k.WorkName = People.PlaceName(this, w);
            }
            else if (!p.Retired)
            {
                bool idleNow = p.Job == "Between jobs"; if (r.NextDouble() < (idleNow ? 0.36 * Math.Clamp(1 - 3 * idle, 0.08, 1) : 0.03))
                {
                    if (People.Workplace(this, h, p.Wealth, r.Next(1 << 20)) is { } w) { p.Work = w.Id; p.Job = People.JobTitle(w, p.Wealth, r); k.WorkName = People.PlaceName(this, w); k.JobSince = Day; Tell(k, $"Started as {(("AEIOU".Contains(p.Job[0])) ? "an" : "a")} {p.Job.ToLower()} at {k.WorkName}."); }
                    else if (idleNow && r.Next(3) == 0) { p.Job = "Works outside the city"; k.JobSince = Day; Tell(k, "Found work outside the city."); }
                }
            }
            // School and family. Night classes need a school with places in it.
            if (p.Wealth < 3 && p.Age < 50 && Seats[p.Wealth] > 0 && r.NextDouble() < 0.004) { p.Wealth++; Tell(k, p.Wealth == 2 ? "Finished high school in evening classes." : "Earned a degree after years of studying."); }
            if (p.Age is > 23 and < 42 && k.Kids < 3 && r.NextDouble() < 0.0035) { k.Kids++; Tell(k, k.Kids == 1 ? "Had a first child." : "Had another child."); }
        } while (false);
        string Years(double since) { int y = (int)((Day - since) / 365); return y < 1 ? "" : y == 1 ? " after a year" : $" after {y} years"; } static void Jobless(Person p) { p.Work = 0; p.Job = "Between jobs"; }
    }

    void Leave(Known k, string how, string text) { _knownAt.Remove((k.P.Home, k.P.Index)); k.Gone = how; k.GoneSince = Day; k.P.Work = 0; Tell(k, text); }
    void Settle(Known k, Building to, Random r)
    {
        _knownAt.Remove((k.P.Home, k.P.Index)); int n = Math.Max(1, to.Count), i = r.Next(n); for (int t = 0; t < n && _knownAt.ContainsKey((to.Id, i)); t++) i = (i + 1) % n; k.P.Home = to.Id; k.P.Index = i; k.Moved = Day; k.P.Since = 0; k.Address = People.PlaceName(this, to); _knownAt[(to.Id, i)] = k;
    }
    /// <summary>A home they could really get: right price, room in it, pleasant, and not too far from work.</summary>
    Building Vacancy(Person p, Building not, Random r)
    {
        Building best = null; float bs = -9; var l = _grown.Where(b => b.IsHome && b != not && b.State == BuildState.Active && b.Wealth == p.Wealth && b.Count > 0 && (b.Count < b.Capacity || b.Count > 2 && b.Id % 4 == (int)Day % 4)).ToList(); if (l.Count == 0) return null; Buildings.TryGetValue(p.Work, out var w);
        for (int i = 0; i < 14; i++) { var b = l[r.Next(l.Count)]; float s = b.Desirability + (float)r.NextDouble() * 0.25f - (w == null ? 0 : b.Center.DistanceTo(w.Center) / 6000); if (s > bs) { bs = s; best = b; } } return best;
    }

    void WriteFriends(BinaryWriter w)
    {
        w.Write(Friends.Count); foreach (var k in Friends)
        {
            var p = k.P; w.Write(p.Home); w.Write(p.Index); w.Write(p.Seed); w.Write(p.Work); w.Write(p.First); w.Write(p.Last); w.Write(p.Age); w.Write(p.Since); w.Write(p.Female); w.Write(p.Retired); w.Write(p.Avatar); w.Write(p.Tint); w.Write(p.Wealth); w.Write(p.Paint); w.Write(p.Scale); w.Write(p.Job); w.Write((int)p.Car);
            w.Write(k.Met); w.Write(k.Seen); w.Write(k.Born); w.Write(k.Moved); w.Write(k.JobSince); w.Write(k.GoneSince); w.Write(k.Keep); w.Write(k.Kids); w.Write(k.Address); w.Write(k.WorkName); w.Write(k.Gone); w.Write(k.Life.Count); foreach (var (d, t) in k.Life) { w.Write(d); w.Write(t); }
        }
    }
    void ReadFriends(BinaryReader r)
    {
        for (int n = r.ReadInt32(); n > 0; n--)
        {
            var p = new Person { Home = r.ReadInt32(), Index = r.ReadInt32(), Seed = r.ReadInt32(), Work = r.ReadInt32(), First = r.ReadString(), Last = r.ReadString(), Age = r.ReadInt32(), Since = r.ReadInt32(), Female = r.ReadBoolean(), Retired = r.ReadBoolean(), Avatar = r.ReadByte(), Tint = r.ReadByte(), Wealth = r.ReadByte(), Paint = r.ReadByte(), Scale = r.ReadSingle(), Job = r.ReadString(), Car = (VehicleKind)r.ReadInt32() };
            var k = new Known { P = p, Met = r.ReadDouble(), Seen = r.ReadDouble(), Born = r.ReadDouble(), Moved = r.ReadDouble(), JobSince = r.ReadDouble(), GoneSince = r.ReadDouble(), Keep = r.ReadBoolean(), Kids = r.ReadByte(), Address = r.ReadString(), WorkName = r.ReadString(), Gone = r.ReadString() }; for (int i = r.ReadInt32(); i > 0; i--) k.Life.Add((r.ReadDouble(), r.ReadString())); p.Tie = k; Friends.Add(k); if (k.Gone == "") _knownAt[(p.Home, p.Index)] = k;
        }
    }
}