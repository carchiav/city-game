using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>What can happen to a city. Saved as numbers: new ones go at the end.</summary>
public enum Doom : byte { None, Quake, Wildfire, Flood }
/// <summary>How often disasters come by themselves. Cities from before there were any open as Off.</summary>
public enum Often : byte { Off, Rare, Normal }
/// <summary>What becomes of the plots where a building came down.</summary>
public enum Ruins : byte { Asked, Rebuild, Owners, Empty }

/// <summary>One disaster, from the warning to the letter with the tally. Everything in it is saved and shared.</summary>
public sealed class Disaster
{
    /// <summary>Warned: people know it is coming. Struck: it is doing its damage. Passing: it goes on in the city's own time (a fire that burns, aftershocks). Told: the letter is on the desk or answered.</summary>
    public const byte Warned = 0, Struck = 1, Passing = 2, Told = 3;
    public Doom Kind; public byte Stage; /* magnitude of an earthquake; 1 to 5 for everything else */ public float Strength; public int Seed; public Vector2 At; public bool ByHand; /* when crews from other cities were called, in event hours; 0: not */ public double HelpAt; public bool Help => HelpAt > 0; /* counted in event hours, City.EventHour */ public double Began, Strikes, Ends, Letter;
    /// <summary>Aftershocks that have come, and for the view: how many shakes there were in all.</summary>
    public byte Shocks; public int Cracked, Damaged, Unsafe, Destroyed, Homes, Jobs, Roads, Bridges, Dark; /* homes that stood empty when the letter was written: it says the same to everybody, and tomorrow too */ public int Empty = -1; /* what the public has to pay for, and the value of the buildings that are gone */ public double Bill, Lost;
    public string Name => Kind switch { Doom.Quake => "earthquake", Doom.Wildfire => "wildfire", Doom.Flood => "flood", _ => "" };
    /// <summary>The size in words: magnitude 6.1, or strong.</summary>
    public string Size => Kind == Doom.Quake ? $"magnitude {Strength:0.0}" : Strength switch { < 1.5f => "light", < 2.5f => "moderate", < 3.5f => "strong", < 4.5f => "severe", _ => "extreme" };
}

/// <summary>
/// Natural disasters. Each is worked out by equations on the maps the city has anyway, from its own seed and never from the city's dice, so the same one does the same damage at every speed and on every
/// computer. This file is what they all share: when they come, damage and repairs, roads and power that are out, the letter, the money. The host of a shared city works all of it out; guests see it.
/// Time is counted in event hours, two for every date of the calendar (about ten seconds at normal speed).
/// </summary>
public sealed partial class City
{
    public Often Often;
    /// <summary>The disaster that is coming, going on or being tidied up after. Null most of the time.</summary>
    public Disaster Trouble; /// <summary>When the last one ended, so that there is quiet after it.</summary>
    public double LastTrouble = -1e9; public Ruins Plan; /* points off how content people are; fades */ public float Gloom; /* no red months count until then */ public double Mercy;
    /* what the city still has to pay for repairs */ double _bill; int _billMonths; public double BillLeft => _bill;
    /// <summary>Damaged buildings and roads that are out. The first is in the order of the damage, both only on the computer that runs the city; a guest reads the buildings and roads themselves.</summary>
    readonly List<Building> _harmed = new(); readonly List<RoadEdge> _outs = new(); public IReadOnlyList<RoadEdge> Outs => _outs; public int OutsVersion; public int HarmedCount => _harmed.Count; public int RuinCount { get; private set; }
    /// <summary>Squares of 256 m without power, and until which event hour.</summary>
    readonly Dictionary<int, float> _dark = new(); public const float DarkSide = 256;
    /// <summary>Something struck: a building view, the sounds and the news want to know. Again for every aftershock.</summary>
    public event Action<Disaster> Strikes; public event Action TroubleChanged; /* the seconds a shake is felt */ public event Action<float, float, Vector2> Shakes;

    public double EventHour => (Day + (_beatHeld ? 0 : Math.Min(_acc, 0.999f) / Beats)) * 2; bool _beatHeld;
    /// <summary>Whether anything at all of this file has work to do. In a city where disasters are off and none was started by hand nothing here ever runs.</summary>
    bool Shaken => Trouble != null || _harmed.Count > 0 || _outs.Count > 0 || _dark.Count > 0 || Gloom > 0 || ScarsFade;

    // ------------------------------------------------------------ luck

    /// <summary>0 to 1, always the same for the same two numbers.</summary>
    public static double Luck(int seed, int id) { ulong z = ((ulong)(uint)seed << 32 | (uint)id) + 0x9E3779B97F4A7C15UL; z = (z ^ z >> 30) * 0xBF58476D1CE4E5B9UL; z = (z ^ z >> 27) * 0x94D049BB133111EBUL; z ^= z >> 31; return (z >> 11) * (1.0 / (1UL << 53)); }
    /// <summary>The same, spread like a bell around 0 with a width of 1.</summary>
    public static double Bell(int seed, int id) => Math.Sqrt(-2 * Math.Log(1 - Luck(seed, id))) * Math.Cos(2 * Math.PI * Luck(seed ^ 0x5bd1e995, id));

    // ------------------------------------------------------------ when they come

    public const int QuietMonths = 6;
    /// <summary>Once a month: does one come by itself? In season, one at a time, and with half a year of quiet after the last.</summary>
    void RollTrouble()
    {
        if (Often == Often.Off || Guided || Over || Trouble != null || Population < 300 || Day - LastTrouble < QuietMonths * 30.4) return; int month = (int)(Day / 30.4), roll = Seed ^ 0x2f6b1d; if (Luck(roll, month) >= (Often == Often.Rare ? 1 / 60.0 : 1 / 18.0)) return;
        var can = new List<(Doom k, double w)> { (Doom.Quake, 1) }; if (MapKindId >= (int)MapKind.SanDiegoCoast && Date.Month is >= 9 and <= 12) can.Add((Doom.Wildfire, 2.5));
        double u = Luck(roll + 1, month) * can.Sum(x => x.w); foreach (var (k, w) in can) if ((u -= w) < 0) { float size = (float)Luck(roll + 2, month); int seed = HashSeed(roll, month); bool small = Population < 5000 || Day < 365; if (k == Doom.Quake) { float m = QuakeSize(size); Start(k, small ? Math.Min(m, 5.4f) : m, QuakeSpot(seed), seed, false); } else if (FireSpot(seed, null) is { } at) Start(k, small ? Math.Min(2, 1 + size * 4) : 1 + 3.6f * size * size, at, seed, false); return; }
    }
    internal void RollForTest() => RollTrouble();
    static int HashSeed(int a, int b) => (int)(Luck(a + 77, b) * int.MaxValue);

    /// <summary>Begins a disaster. Only one at a time; null when it may not begin, with the reason in Refused.</summary>
    public Disaster Start(Doom kind, float strength, Vector2 at, int seed, bool byHand)
    {
        Refused = null; if (Guest) { Ask?.Invoke(Wish.Trouble, FormattableString.Invariant($"start {(int)kind} {strength} {at.X} {at.Y}"), 0); return null; } if (Guided) { Refused = "Not in the tutorial"; return null; } if (Trouble is { Stage: < Disaster.Told }) { Refused = $"Wait until the {Trouble.Name} is over"; return null; }
        // The next beat of the city is the first moment it can strike. Beats come at the same dates at every speed, so nothing depends on how fast the clock runs.
        double now = Math.Ceiling(EventHour * 2) / 2; var d = new Disaster { Kind = kind, Strength = strength, Seed = seed, At = at, ByHand = byHand, Began = now }; double notice = byHand ? kind == Doom.Quake ? 0.5 : 1 : kind == Doom.Quake ? 0 : WarningFor(kind); d.Strikes = now + notice; d.Ends = d.Strikes;
        if (kind == Doom.Wildfire && !FireBegin(d)) { Refused = "Nothing burns there. Pick dry grass or brush outside town"; return null; }
        Trouble = d; if (kind != Doom.Quake) { if (!byHand) Warn(d); Slow(); } TroubleChanged?.Invoke(); return d;
    }
    public string Refused; double WarningFor(Doom k) => k switch { Doom.Wildfire => 2, _ => 1 };
    void Warn(Disaster d) { if (d.Kind == Doom.Wildfire) Say("Hot, dry wind from the east. A brush fire would spread fast.", 2, In3(d.At)); }
    /// <summary>The city slows down to normal speed when something begins, so that nobody misses it. The camera stays where it is.</summary>
    void Slow() { if (Speed > 1) Speed = 1; }
    Vector3 In3(Vector2 p) => new(p.X, Math.Max(0, Hf.Sample(p.X, p.Y)), p.Y);

    // ------------------------------------------------------------ the moment it strikes

    sealed class Blow { public (Building b, float harm)[] Hits; public (RoadEdge e, float days, bool broken)[] Roads; public int[] Sparks; public Building[] Crews; public (int square, float until)[] Dark; public int At, RoadAt, SparkAt, DarkAt; }
    Task<Blow> _scoring; Blow _blow; /// <summary>Milliseconds a frame that a disaster may take on the main thread, and what it took at most. For tests.</summary>
    public const double Budget = 2.5; public double TroubleWorst, TroubleScored;
    bool Due => Trouble != null && (_scoring != null || _blow != null || Trouble.Stage == Disaster.Warned && Day * 2 >= Trouble.Strikes || Trouble.Kind == Doom.Quake && Trouble.Stage == Disaster.Passing && Trouble.Shocks < Shocks.Length && Day * 2 >= Trouble.Strikes + Shocks[Trouble.Shocks]);
    static readonly double[] Shocks = { 6, 20, 60 };

    /// <summary>What a disaster has to do in this frame. True while the calendar waits for it: the damage falls between two beats of the city, never in the middle of one.</summary>
    bool Troubled()
    {
        long t = System.Diagnostics.Stopwatch.GetTimestamp(); double Spent() => System.Diagnostics.Stopwatch.GetElapsedTime(t).TotalMilliseconds; bool wait = false;
        if (Due) { wait = _beatHeld = true; if (_jobs.Count == 0) { if (_scoring == null && _blow == null) Aim(false); else if (_blow == null && _scoring.IsCompleted) { _blow = _scoring.Result; _scoring = null; Landed(); } if (_blow != null && Calm(() => Fall(() => Spent() < Budget))) { _blow = null; wait = _beatHeld = false; After(); } } }
        else { _beatHeld = false; if (_sparks.Count > 0) Spark(_sparks.Dequeue()); else if (Trouble is { Kind: Doom.Wildfire, Stage: Disaster.Struck or Disaster.Passing } && _jobs.Count == 0) Calmly(() => FireRun(EventHour, () => Spent() < Budget)); }
        TroubleWorst = Math.Max(TroubleWorst, Spent()); return wait;
    }
    /// <summary>The same in one go, for StepDay.</summary>
    void TroubledNow()
    {
        for (int guard = 0; Due && guard < 9; guard++) { if (_blow == null) { if (_scoring == null) Aim(true); else { _blow = _scoring.Result; _scoring = null; Landed(); } } Calmly(() => Fall(() => true)); _blow = null; After(); }
        while (_sparks.Count > 0) Spark(_sparks.Dequeue()); if (Trouble is { Kind: Doom.Wildfire, Stage: Disaster.Struck or Disaster.Passing }) Calmly(() => FireRun(Day * 2, () => true));
    }
    /* the fires an earthquake starts do not each get a message */ bool _hush; int _hurtBefore; void Spark(int id) { using var _lapse = Lapse("disaster fire starts"); if (Buildings.TryGetValue(id, out var b) && b.Harm < 1) { _hush = _close = true; _at = b.Center; Ignite(b); _hush = _close = false; } }
    bool Calm(Func<bool> f) { bool r = false; Calmly(() => r = f()); return r; } readonly Queue<int> _sparks = new();

    /// <summary>Works out what the blow does, beside the game or at once. Nothing in the city changes yet.</summary>
    void Aim(bool now)
    {
        using var _lapse = Lapse("disaster begins");
        var d = Trouble; if (d.Kind == Doom.Wildfire) { d.Stage = Disaster.Struck; Strikes?.Invoke(d); Say("A wildfire is burning, and the wind drives it west.", 3, In3(d.At)); _blow = new Blow { Hits = Array.Empty<(Building, float)>(), Roads = Array.Empty<(RoadEdge, float, bool)>(), Sparks = Array.Empty<int>(), Dark = Array.Empty<(int, float)>() }; ForgetUndo(); TroubleChanged?.Invoke(); return; }
        // In a city like San Diego the list of 368,000 buildings alone takes a few milliseconds: it is written over some frames, and anew when a player builds in between.
        if (!now && _everything == null) { try { if (_gather == null) { _gathered = new(Buildings.Count); _gather = Buildings.Values.GetEnumerator(); } for (int i = 0; i < 60000; i++) if (_gather.MoveNext()) _gathered.Add(_gather.Current); else { _everything = _gathered.ToArray(); break; } } catch (InvalidOperationException) { _gather = null; return; } if (_everything != null) (_gather, _gathered) = (null, null); return; }
        int shock = d.Stage == Disaster.Warned ? -1 : d.Shocks; float m = shock < 0 ? d.Strength : Math.Max(3.5f, d.Strength - 1.2f - 0.6f * (float)Luck(d.Seed + 31, shock)); if (shock >= 0) d.Shocks++;
        if (shock < 0) { d.Stage = Disaster.Struck; Slow(); ForgetUndo(); } var all = _everything ?? Buildings.Values.ToArray(); _everything = null; var roads = Net.Edges.Values.ToArray(); double before = EventHour; int seed = shock < 0 ? d.Seed : d.Seed + 1000 * (shock + 1); var at = d.At;
        Shakes?.Invoke(m, ShakeSeconds(m), at); if (now) { _blow = ScoreQuake(m, at, seed, all, roads, before, shock >= 0, d.ByHand); Landed(); } else { var clock = System.Diagnostics.Stopwatch.StartNew(); _scoring = Task.Run(() => { var b = ScoreQuake(m, at, seed, all, roads, before, shock >= 0, d.ByHand); TroubleScored = clock.Elapsed.TotalMilliseconds; return b; }); }
    }
    Building[] _everything; IEnumerator<Building> _gather; List<Building> _gathered;
    /// <summary>The first word that goes out, when it is known what happened and before the first wall cracks.</summary>
    void Landed()
    {
        _houses = _blow.Crews; var d = Trouble; if (d.Stage == Disaster.Struck) { Strikes?.Invoke(d); Say($"Earthquake, magnitude {d.Strength:0.0}. Crews are looking at the damage.", 3, In3(d.At)); } _hurtBefore = d.Damaged; TroubleChanged?.Invoke();
    }

    /// <summary>Lets the damage happen, the nearest places first, as long as there is time in this frame. True when all of it is done.</summary>
    bool Fall(Func<bool> room)
    {
        using var _lapse = Lapse("disaster damage");
        var k = _blow; var d = Trouble; while (k.At < k.Hits.Length) { for (int i = 0; i < 64 && k.At < k.Hits.Length; i++, k.At++) { var (b, harm) = k.Hits[k.At]; if (Buildings.GetValueOrDefault(b.Id) == b) Harm(b, harm, d.Kind, d); } if (!room()) return false; }
        while (k.RoadAt < k.Roads.Length) { for (int i = 0; i < 64 && k.RoadAt < k.Roads.Length; i++, k.RoadAt++) { var (e, days, broken) = k.Roads[k.RoadAt]; if (Net.Edges.GetValueOrDefault(e.Id) == e) Block(e, days, broken, d); } if (!room()) return false; }
        foreach (var (sq, until) in k.Dark) if (_dark.GetValueOrDefault(sq) < until) { _dark[sq] = until; d.Dark++; } foreach (int id in k.Sparks) _sparks.Enqueue(id); return true;
    }
    /// <summary>All the damage is done: the traffic is counted anew, the power goes out, and people begin to put things right.</summary>
    void After()
    {
        using var _lapse = Lapse("disaster after");
        var d = Trouble; if (d.Stage == Disaster.Struck) { d.Stage = Disaster.Passing; if (d.Kind == Doom.Quake) { d.Letter = Day * 2 + 4; d.Ends = d.Letter; Sadden(d); Paper(d); } } else if (d.Damaged - _hurtBefore > Math.Max(2, _grown.Count / 500)) Say("An aftershock did more damage.", 2, In3(d.At));
        ServicesDirty = true; _jobs.Enqueue(Utilities); _jobs.Enqueue(StartTraffic); TroubleChanged?.Invoke();
    }

    // ------------------------------------------------------------ damage

    /// <summary>From here on a building is not safe to be in, and from 1 on it is down: only the ground and rubble are left, and the plot waits for its owner.</summary>
    public const float UnsafeFrom = 0.7f, HurtFrom = 0.3f;
    /// <summary>Damages a building. Damage never adds up, the worst counts.</summary>
    public void Harm(Building b, float harm, Doom by, Disaster d = null)
    {
        harm = Math.Min(harm, MostHarm(b)); if (b.Base || harm <= b.Harm || b.State == BuildState.Construction && harm < 1) return; float was = b.Harm; if (d != null) { if (was < 0.15f && harm < HurtFrom) d.Cracked++; if (was < HurtFrom && harm >= HurtFrom) { d.Damaged++; if (was >= 0.15f) d.Cracked = Math.Max(0, d.Cracked - 1); } if (was < UnsafeFrom && harm >= UnsafeFrom) d.Unsafe++; if (was < 1 && harm >= 1) { d.Destroyed++; d.Homes += b.Homes; if (!b.IsHome) d.Jobs += b.Count; d.Lost += b.Civic != null ? 0 : Worth(b); } if (b.Civic != null && !b.Gift) d.Bill += PriceOf(b.Civic) * (Math.Min(1, harm) - was) * 0.5; }
        if (was <= 0) _harmed.Add(b); if (harm >= 1 && was < 1) RuinCount++; b.Harm = harm; b.Cause = (byte)by; if (harm >= 1) { b.State = BuildState.Construction; b.Progress = 0; b.Occupancy = 0; b.Burnt = 0; } else if (b.Civic == null) b.Occupancy = Math.Min(b.Occupancy, RoomIn(b)); if (b.Civic != null) ServicesDirty = true; if (DarkAt(b)) b.Powered = false; BuildingChanged?.Invoke(b);
    }
    /// <summary>No disaster takes the last power plant, City Hall, a landmark, or what the player put up by hand: those are damaged at most.</summary>
    static float MostHarm(Building b) => b.Base ? 0 : b.Fixed || b.Civic is { Power: > 0 } or { Water: > 0 } || b.Look == Look.CityHall || Special.Of(b.Look) != null ? 0.6f : 1;
    /// <summary>The share of a damaged building that can still be used.</summary>
    static float RoomIn(Building b) => RoomAt(b.Harm); static float RoomAt(float harm) => harm < HurtFrom ? 1 : harm < UnsafeFrom ? 1 - harm : 0;
    /// <summary>For Age: a building with real damage neither fills nor empties by what people think of the place. True when that is all there is to do.</summary>
    bool Hurting(Building b) { if (b.Harm < HurtFrom) return false; b.Occupancy = Math.Min(b.Occupancy, RoomIn(b)); b.Unhappy = Math.Min(b.Unhappy, 6); return true; }
    /// <summary>For Utilities: the power is out in this part of town, or the building is closed until it is safe.</summary>
    bool DarkAt(Building b) => b.Harm >= UnsafeFrom || _dark.Count > 0 && _dark.TryGetValue(DarkIndex(b.Center), out float until) && Day * 2 < until && b.Civic is not { Power: > 0 };
    /// <summary>No power because of a disaster: it comes back by itself, so nobody has to be told at every house.</summary>
    public bool OutFor(Building b) => b.Harm >= UnsafeFrom || IsDark(b.Center); static int DarkIndex(Vector2 p) { int n = W.Tiles * 16; return Math.Clamp((int)(p.Y / DarkSide), 0, n - 1) * n + Math.Clamp((int)(p.X / DarkSide), 0, n - 1); }
    public bool IsDark(Vector2 p) => _dark.Count > 0 && _dark.ContainsKey(DarkIndex(p)); public int DarkSquares => _dark.Count;

    /// <summary>Shuts a road until it is repaired. Cars go around it; whoever has no other way is let through one at a time, which takes an hour.</summary>
    void Block(RoadEdge e, float days, bool broken, Disaster d)
    {
        if (e.Closed || e.T.IsSubway) return; if (e.ShutFor <= 0) { _outs.Add(e); if (d != null) { d.Roads++; if (broken) d.Bridges++; d.Bill += e.Length * e.T.CostPerM * Prices * 0.5 * (e.AnyBridge ? 3 : 1); } } e.ShutFor = Math.Max(e.ShutFor, days); e.Broken |= broken; OutsVersion++;
    }
    /// <summary>Seconds that a road which is out costs anybody who has no other way, and the share of its cars it lets through.</summary>
    public const float OutDelay = 3600, OutShare = 0.02f;

    /// <summary>One method that makes everybody forget what could be undone: a step from before would bring back what is no longer there.</summary>
    void ForgetUndo() { EndGroup(); ClearUndo(); }

    // ------------------------------------------------------------ putting things right

    /// <summary>Once a beat while anything is left to repair.</summary>
    void Mend()
    {
        bool date = Day == Math.Floor(Day); double now = Day * 2; var d = Trouble; if (Gloom > 0) { Gloom *= 0.9971f; /* half of it in 60 dates */ if (Gloom < 0.05f) Gloom = 0; }
        if (_dark.Count > 0) { var back = _dark.Where(x => x.Value <= now).Select(x => x.Key).ToArray(); foreach (int s in back) _dark.Remove(s); if (back.Length > 0) _jobs.Enqueue(Utilities); }
        if (date && _outs.Count > 0) { int was = _outs.Count; for (int i = _outs.Count - 1; i >= 0; i--) { var e = _outs[i]; if (Net.Edges.GetValueOrDefault(e.Id) == e && (e.ShutFor -= 1) > 0) continue; e.ShutFor = 0; e.Broken = false; _outs.RemoveAt(i); } if (_outs.Count < was) { OutsVersion++; if (_outs.Count == 0) _jobs.Enqueue(StartTraffic); } }
        if (_harmed.Count > 0) { int slot = _beat & 15; var some = _harmed.Where(b => (b.Id & 15) == slot).ToArray(); const int Part = 2000; for (int from = 0; from < some.Length; from += Part) { int at = from; _jobs.Enqueue(() => Repair(some, at, Math.Min(some.Length, at + Part))); } if (slot == 15) _harmed.RemoveAll(b => b.Harm <= 0 || Buildings.GetValueOrDefault(b.Id) != b); }
        if (date && RuinCount > 0 && Plan != Ruins.Asked) _jobs.Enqueue(Clear); FadeScars(date);
        if (d == null) return; if (d.Stage == Disaster.Passing && now >= d.Letter && d.Letter > 0) { d.Stage = Disaster.Told; d.Empty = ShutHomes; LastTrouble = Day; AskAfter(d); TroubleChanged?.Invoke(); }
        if (d.Stage == Disaster.Told && (d.Kind != Doom.Quake || d.Shocks >= Shocks.Length || now > d.Strikes + 80) && _outs.Count == 0 && _dark.Count == 0 && RuinCount == 0 && !_harmed.Any(b => b.Harm >= HurtFrom)) { Trouble = null; Say($"The last damage from the {d.Name} is repaired.", 1); TroubleChanged?.Invoke(); }
    }
    /// <summary>Four dates of work on some of the damaged buildings: cracks take a month, real damage three, and what is unsafe four.</summary>
    void Repair(Building[] some, int from, int to)
    {
        for (int i = from; i < to; i++) { var b = some[i]; if (b.Harm <= 0 || b.Harm >= 1 || Buildings.GetValueOrDefault(b.Id) != b) continue; bool shut = b.Harm >= UnsafeFrom; b.Harm = Math.Max(0, b.Harm - (b.Harm < HurtFrom ? 0.040f : 0.030f)); if (b.Harm < 0.01f) { b.Harm = 0; b.Cause = 0; } if (shut && b.Harm < UnsafeFrom) { if (!DarkAt(b)) b.Powered = true; if (b.Civic != null) ServicesDirty = true; } BuildingChanged?.Invoke(b); }
    }
    /// <summary>One date of clearing plots, and of what comes after by the plan the player chose.</summary>
    void Clear()
    {
        int n = Math.Max(5, (_ruinsAtFirst = Math.Max(_ruinsAtFirst, RuinCount)) / 50); foreach (var b in _harmed.Where(b => b.Harm >= 1 && Buildings.GetValueOrDefault(b.Id) == b).Take(n).ToArray())
        {
            RuinCount--; if (Plan == Ruins.Rebuild || b.Civic != null) { b.Harm = 0; b.Cause = 0; b.Progress = 0; b.Age = 0; b.Planted = false; BuildingChanged?.Invoke(b); continue; }
            b.Harm = 0; if (Plan == Ruins.Empty) { foreach (var c in b.Cells) (c.Zone, c.Only) = (Zone.None, 0); Zones.Touch(b.Box.Grow(12)); } Unregister(b);
        }
        if (RuinCount <= 0 || !_harmed.Any(b => b.Harm >= 1)) { RuinCount = 0; _ruinsAtFirst = 0; Plan = Ruins.Asked; }
    }
    int _ruinsAtFirst;

    // ------------------------------------------------------------ people, news and money

    /// <summary>How hard it hits people: by the share of buildings that are damaged, never more than 15 points.</summary>
    void Sadden(Disaster d) => Gloom = Math.Max(Gloom, Math.Min(15, 2 + 40f * d.Damaged / Math.Max(1, _grown.Count)));
    void Paper(Disaster d)
    {
        string what = d.Kind == Doom.Quake ? $"Magnitude {d.Strength:0.0} earthquake" : char.ToUpper(d.Name[0]) + d.Name[1..]; Print("City", d.Kind == Doom.Wildfire && d.Damaged == 0 ? "Wildfire burns the hills, homes are safe" : d.Damaged > 0 ? $"{what} damages {d.Damaged:N0} building{(d.Damaged == 1 ? "" : "s")}" : $"{what}, little damage", TollOf(d), d.Damaged > 0 ? 3 : 2, 4, 40, In3(d.At));
    }
    /// <summary>Homes nobody can live in until the building is repaired.</summary>
    /* damage in whole hundredths, as guests have it: host and guests have to read the same letter */ int ShutHomes => (Guest ? Buildings.Values : _harmed.Where(b => Buildings.GetValueOrDefault(b.Id) == b)).Where(b => b.IsHome && b.Harm < 1).Sum(b => (int)MathF.Round(b.Homes * (1 - RoomAt(MathF.Round(b.Harm * 100) * 0.01f))));
    /// <summary>What happened, in two short sentences.</summary>
    public string TollOf(Disaster d)
    {
        string s = d.Damaged == 0 ? "No serious damage" : $"{d.Damaged:N0} building{(d.Damaged == 1 ? " is" : "s are")} damaged"; if (d.Destroyed > 0) s += $", {d.Destroyed:N0} of them beyond repair"; return s + "." + (d.Roads > 0 ? $" {d.Roads:N0} road{(d.Roads == 1 ? " is" : "s are")} shut." : "");
    }
    /// <summary>When it is over: a letter if there is something to decide, otherwise a message. The city never has to pay more than a month of its income for repairs, and another one to help people rebuild: no disaster may ruin it for good.</summary>
    void AskAfter(Disaster d)
    {
        if (RuinCount > 0 && !Over && !Guided) { Plan = Ruins.Asked; Send("trouble"); return; } if (Over || Guided) { Settle(d, Ruins.Owners); return; }
        Say(d.Damaged == 0 && d.Bill < 1 ? $"The {d.Name} did no serious damage." : RepairCost(d) >= 1e4 ? $"The {d.Name} is over. Repairs cost the city {InWords(RepairCost(d))}." : $"The {d.Name} is over. {TollOf(d)}", 1, In3(d.At)); Settle(d, Ruins.Owners);
    }
    /// <summary>Money as one says it: $4.2 million.</summary>
    public static string InWords(double v) => v >= 9.95e8 ? $"${v / 1e9:0.#} billion" : v >= 9.95e6 ? $"${v / 1e6:0} million" : v >= 9.95e5 ? $"${v / 1e6:0.#} million" : $"${Math.Round(v / 1000) * 1000:N0}";
    /// <summary>After a real disaster the country pays three quarters, the state three quarters of the rest.</summary>
    public const double CityShare = 0.0625; double MonthsIncome => Math.Max(130000, Income.Values.Sum()); public double RepairCost(Disaster d) => Math.Min(d.Bill * CityShare, MonthsIncome); public double RebuildCost(Disaster d) => Math.Min(d.Lost * 0.04, MonthsIncome); public double BuyCost(Disaster d) => d.Lost * 0.6;
    Letter TroubleLetter(string id)
    {
        if (Trouble is not { } d || Guest && d.Empty < 0 /* the numbers are still on their way */) { _openTrouble = true; return null; } int shut = d.Empty >= 0 ? d.Empty : ShutHomes, empty = shut + d.Homes; string text = TollOf(d) + (empty > 0 ? $" {empty:N0} home{(empty == 1 ? " stands" : "s stand")} empty{(shut > d.Homes ? ", most of them only until they are repaired" : "")}." : "") + (RepairCost(d) >= 1e4 ? $" Repairs cost the city {InWords(RepairCost(d))} over six months. The state pays the rest." : "");
        var l = new Letter { Id = id, From = Ines, Role = RoleOf(Ines), Title = $"After the {d.Name}", Bad = true, Text = text + "\n\nWhat do we do with the empty plots?" };
        l.Choices.Add(($"Help people rebuild, {(RepairCost(d) >= 1e4 ? "another " : "")}{InWords(RebuildCost(d))}", "The same homes and shops come back", () => Settle(d, Ruins.Rebuild))); l.Choices.Add(("Leave it to the owners", "The plots are cleared, and something new grows there", () => Settle(d, Ruins.Owners)));
        if (d.Kind != Doom.Quake && Purse >= BuyCost(d)) l.Choices.Add(($"Buy the land, {InWords(BuyCost(d))}", "Nobody builds there again", () => Settle(d, Ruins.Empty))); return l;
    }
    void Settle(Disaster d, Ruins plan)
    {
        if (RuinCount > 0) { Plan = plan; _ruinsAtFirst = RuinCount; } if (d.Damaged > 0 || d.Bill > 0) Mercy = Day + 365; if (Free) return; _bill += RepairCost(d) + (plan == Ruins.Rebuild ? RebuildCost(d) : plan == Ruins.Empty ? BuyCost(d) : 0); _billMonths = 6;
    }
    /// <summary>For Month: a sixth of the repairs.</summary>
    void TroubleMonth() { double x = _bill / _billMonths--; _bill -= x; if (x >= 1) Expense["Disaster repairs"] = x; }
    /// <summary>For Story: while real disasters are on, or one has just been, the letter about a storm that nobody saw does not come.</summary>
    bool RealStorms => Often != Often.Off || Trouble != null || Day - LastTrouble < 180;
    /// <summary>For Solvency: in the year after a disaster nobody counts the months in the red.</summary>
    bool Spared() { if (Money >= 0 || Day >= Mercy) return false; if (RedMonths != 0) RedMonths = 0; return true; }

    /// <summary>The fire stations, in the order of all buildings. Kept, because an earthquake sets a dozen fires in a row, and one look through 368,000 buildings takes longer than a frame has.</summary>
    IEnumerable<Building> FireHouses() { if (_close && _at is { } p) return AllFireHouses().Where(s => s.State == BuildState.Active && Blazes.Count(x => x.Station == s) < 3).OrderBy(s => s.Center.DistanceSquaredTo(p)).ThenBy(s => s.Id).Take(1); return AllFireHouses(); }
    /* looking for the way from every station takes too long for a dozen fires at once: the nearest one goes */ bool _close; Vector2? _at;
    /// <summary>Fire stations that work, for the engines on the streets.</summary>
    public IEnumerable<Building> FireHousesNear(Vector2 p, float far) => AllFireHouses().Where(s => s.State == BuildState.Active && s.Harm < HurtFrom && s.Edge != null && s.Center.DistanceTo(p) < far);
    IEnumerable<Building> AllFireHouses() { if (_close && _houses != null) return _houses.Where(s => Buildings.GetValueOrDefault(s.Id) == s); var now = (_beat, Buildings.Count, _nextBuilding); if (_houses == null || _housesAt != now) { _housesAt = now; _houses = Buildings.Values.Where(s => s.Look is Look.FireStation or Look.FireHouse).ToArray(); } return _houses; }
    Building[] _houses; (int, int, int) _housesAt;

    /// <summary>What another player asked for, in words.</summary>
    void GrantTrouble(string s)
    {
        var q = s.Split(' '); float F(int i) => i < q.Length && float.TryParse(q[i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float f) && float.IsFinite(f) ? f : 0;
        switch (q[0])
        {
            case "start": { var k = (Doom)(int)F(1); if (k is not (Doom.Quake or Doom.Wildfire)) break; var at = new Vector2(Math.Clamp(F(3), 0, W.Size), Math.Clamp(F(4), 0, W.Size)); Start(k, k == Doom.Quake ? Math.Clamp(F(2), 5, 6.9f) : Math.Clamp(F(2), 1, 5), at, NewSeed(), true); break; }
            case "often": SetOften((Often)Math.Clamp((int)F(1), 0, 2)); break; case "help": SendHelp(); break;
        }
    }
    public void SetOften(Often o) { if (Wishes(Wish.Trouble, $"often {(int)o}")) return; Often = o; TroubleChanged?.Invoke(); }
    /// <summary>A number for a disaster begun by hand: another one each time, and the same again in a city loaded from the copy made before.</summary>
    public int NewSeed() => HashSeed(Seed ^ 0x77a1, (int)(Day * 4) * 31 + (int)Math.Clamp(LastTrouble, -1, 1e8));
}
