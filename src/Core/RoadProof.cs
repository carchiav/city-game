using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// Before and after for road work. When a player changes a road, the streets around it are written down as they are; two weeks and a few traffic counts later they are looked at again, and one line says what became of the street that was worked on. A street beside it is named only after a big project, and if it changed a lot.
/// Work close together is one project, and every new piece starts the wait again. Each computer does this for the work of its own player; what the host finds out goes to all as news.
/// </summary>
public sealed partial class City
{
    /// <summary>A street before the work: how long a drive along the part near by took, and its vehicles a day.</summary>
    public sealed class StreetWas { public string Name; public Rect2 Box; public float Meters, Secs, Cars, SumSecs, SumCars; public int Seen; /* it is the street that was worked on */ public bool Own, Fast; }
    public sealed class RoadWork { public Rect2 Area; public double Day, Cost; public int People, Counts; public readonly List<StreetWas> Streets = new(); internal readonly HashSet<UndoStep> Steps = new(); public double Paid => Cost + Steps.Sum(u => u.Cost); }
    public readonly List<RoadWork> Works = new();
    const double WorkDays = 14; const int WorkMost = 20, WorkSeen = 5; const float WorkNear = 150, WorkWide = 700; /* vehicles a day a street needs to be of interest */ const float WorkBusy = 800;
    /// <summary>From this price on the player also hears that nothing changed.</summary>
    const double WorkBig = 1e6;
    int WorkCounts => Net.Edges.Count >= BigFrom ? 8 : 6;

    /// <summary>The streets with these names in a place, as they are now: metres, seconds for a drive along them, vehicles a day.</summary>
    Dictionary<string, (float m, float secs, float cars, bool fast)> StreetsIn(Rect2 box, HashSet<string> names)
    {
        var by = new Dictionary<string, (float len, float time, float cars, bool both, bool fast)>(); foreach (var e in Net.EdgesIn(box))
        {
            if (e.T.IsPath || e.T.IsRail || e.T.IsRamp || e.Closed || !names.Contains(e.Name)) continue; int n = e.T.OneWay ? 1 : 2; var x = by.GetValueOrDefault(e.Name); by[e.Name] = (x.len + e.Length * n, x.time + e.Time[0] + (n > 1 ? e.Time[1] : 0), x.cars + e.TotalCars * e.Length, x.both || n > 1 || e.T.Fast, x.fast || e.T.Fast);
        }
        return by.ToDictionary(x => x.Key, x => { float m = x.Value.both ? x.Value.len / 2 : x.Value.len; return (m, x.Value.time / Math.Max(1, x.Value.len) * m, Junctions.Daily(x.Value.cars / Math.Max(1, m)), x.Value.fast); });
    }

    /// <summary>Called before a player changes roads here.</summary>
    void BeforeWork(Rect2 area, UndoStep u)
    {
        if (Guided || !Counted) return; using var _ = Lapse("road work"); var near = area.Grow(WorkNear); var w = Works.Find(x => x.Area.Intersects(near, true)); if (w == null) { w = new RoadWork { Area = area, People = Population }; Works.Add(w); if (Works.Count > WorkMost) Works.RemoveAt(0); }
        w.Area = w.Area.Merge(area); w.Day = Day; w.Counts = 0; w.Steps.Add(u); foreach (var s in w.Streets) { s.SumSecs = s.SumCars = 0; s.Seen = 0; }
        string own = MainStreet(Inner(area)); foreach (var s in w.Streets) s.Own |= s.Name == own; var names = new HashSet<string>(); foreach (var e in Net.EdgesIn(near)) if (!e.T.IsPath && !e.T.IsRail && !e.T.IsRamp && !string.IsNullOrEmpty(e.Name) && Junctions.Daily(e.TotalCars) >= WorkBusy) names.Add(e.Name); names.ExceptWith(w.Streets.Select(s => s.Name)); if (names.Count == 0) return;
        var box = area.Grow(WorkWide); foreach (var (name, x) in StreetsIn(box, names)) w.Streets.Add(new StreetWas { Name = name, Box = box, Meters = x.m, Secs = x.secs, Cars = x.cars, Own = own == name, Fast = x.fast });
    }
    /// <summary>The street with the most of it in a place: the one that is worked on, not those that only meet it there.</summary>
    string MainStreet(Rect2 core)
    {
        var by = new Dictionary<string, int>(); foreach (var e in Net.EdgesIn(core)) if (!e.T.IsPath && !e.T.IsRail && !e.T.IsRamp && !string.IsNullOrEmpty(e.Name)) for (float s = 6; s < e.Length; s += 12) if (core.HasPoint(e.C.At(s))) by[e.Name] = by.GetValueOrDefault(e.Name) + 1; return by.Count == 0 ? null : by.MaxBy(x => x.Value).Key;
    }
    /// <summary>The place of the work without the wide edge that each step has around it.</summary>
    static Rect2 Inner(Rect2 a) { float x = Math.Min(115, a.Size.X / 2 - 5), y = Math.Min(115, a.Size.Y / 2 - 5); return a.GrowIndividual(-x, -y, -x, -y); }
    /// <summary>A step was taken back. Work of which nothing is left is forgotten.</summary>
    void TookBack(UndoStep u) { foreach (var w in Works.ToArray()) if (w.Steps.Remove(u)) { w.Day = Day; w.Counts = 0; foreach (var s in w.Streets) { s.SumSecs = s.SumCars = 0; s.Seen = 0; } if (w.Steps.Count == 0 && w.Cost <= 0) Works.Remove(w); } }

    /// <summary>After each traffic count: work that has had its time is looked at.</summary>
    void AfterWork()
    {
        foreach (var one in Works) { var w = one; _arriving.Enqueue(() => { if (Works.Contains(w)) Clocked("road work", () => Look(w)); }); } // a frame each
        void Look(RoadWork w)
        {
            if (Day < w.Day + WorkDays * 0.4 || ++w.Counts <= WorkCounts - WorkSeen) return; foreach (var g in w.Streets.GroupBy(s => s.Box)) { var now = StreetsIn(g.Key, g.Select(s => s.Name).ToHashSet()); foreach (var s in g) if (now.TryGetValue(s.Name, out var x) && x.m > s.Meters * 0.6f) { s.SumSecs += x.secs / x.m * s.Meters; s.SumCars += x.cars; s.Seen++; } }
            if (Day < w.Day + WorkDays || w.Counts < WorkCounts) return; Works.Remove(w); if (WorkLine(w) is { } l) Say(l.text, l.good ? 1 : 0, l.at);
        }
    }

    /// <summary>What became of it, in one line, or nothing if there is nothing to tell. A town that grows has more cars everywhere: only what goes beyond that counts as a change.</summary>
    public (string text, bool good, Vector3? at)? WorkLine(RoadWork w)
    {
        float grown = Math.Clamp(Population / (float)Math.Max(1, w.People), 0.7f, 1.6f); (string text, bool good, string name, Rect2 box, float much, bool own)? best = null; foreach (var s in w.Streets)
        {
            if (s.Seen == 0 || s.Fast && (!s.Own || w.Paid < WorkBig) /* its traffic comes from far away */ || !s.Own && (w.Paid < WorkBig || best is { own: true })) continue; float ask = s.Own ? 1 : 2, secs = s.SumSecs / s.Seen, cars = s.SumCars / s.Seen, dt = s.Secs - secs, dc = cars - s.Cars, beyond = cars / grown - s.Cars; bool time = Math.Abs(dt) >= Math.Max(30, s.Secs * 0.06f) * ask, flow = Math.Abs(beyond) >= Math.Max(500, s.Cars * 0.15f) * ask && Math.Abs(dc) >= 500 && beyond > 0 == dc > 0; float much = Math.Abs(s.Secs * s.Cars - secs * cars / grown);
            if (!time && !flow || best is { } b && b.own == s.Own && b.much >= much) continue; string say = time ? $"{Lasts(Math.Abs(dt))} {(dt > 0 ? "faster" : "slower")}" : $"{Tidy(Math.Abs(dc)):N0} {(dc > 0 ? "more" : "fewer")} cars a day"; best = ($"{s.Name}: {say}", time ? dt > 0 : dc < 0, s.Name, s.Box, much, s.Own);
        }
        if (best == null && w.Paid >= WorkBig && w.Streets.Where(s => s.Seen > 0).MaxBy(s => (s.Own, s.Secs * s.Cars)) is { } same) best = ($"{same.Name}: about the same as before", false, same.Name, same.Box, 0, true); if (best is not { } r) return null;
        var mid = w.Area.GetCenter(); var e = Net.EdgesIn(r.box).Where(x => x.Name == r.name && !x.T.IsRamp).MinBy(x => x.C.At(x.Length / 2).DistanceSquaredTo(mid)); if (e == null) return null; var p = e.C.At(e.Length / 2); return (r.text + ".", r.good, new Vector3(p.X, e.HeightAt(e.Length / 2), p.Y));
    }
    static string Lasts(float secs) => secs < 90 ? $"{Math.Round(secs / 10) * 10:0} seconds" : $"{secs / 60:0} minutes"; static double Tidy(float x) { double k = Math.Pow(10, Math.Max(1, Math.Floor(Math.Log10(Math.Max(1, x))) - 1)); return Math.Round(x / k) * k; }

    // Last of all in a saved city, and only when some work still waits for its line: a city without any is saved as before.
    const byte WorkMark = 0xB7;
    internal void WriteWorks(BinaryWriter w)
    {
        if (Works.Count == 0 || LeanFlow /* on its way to another player: each looks after their own work */) return; void F(float x) => w.Write(x); void R(Rect2 r) { F(r.Position.X); F(r.Position.Y); F(r.Size.X); F(r.Size.Y); } w.Write(WorkMark); w.Write((byte)Works.Count); foreach (var k in Works) { R(k.Area); w.Write(k.Day); w.Write(k.Paid); w.Write(k.People); w.Write(k.Counts); w.Write((ushort)k.Streets.Count); foreach (var s in k.Streets) { w.Write(s.Name); R(s.Box); F(s.Meters); F(s.Secs); F(s.Cars); F(s.SumSecs); F(s.SumCars); w.Write(s.Seen); w.Write(s.Own); w.Write(s.Fast); } }
    }
    internal void ReadWorks(BinaryReader r)
    {
        Works.Clear(); try
        {
            if (r.ReadByte() != WorkMark) return; Rect2 R() => new(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); for (int n = r.ReadByte(); n > 0; n--) { var k = new RoadWork { Area = R(), Day = r.ReadDouble(), Cost = r.ReadDouble(), People = r.ReadInt32(), Counts = r.ReadInt32() }; for (int m = r.ReadUInt16(); m > 0; m--) k.Streets.Add(new StreetWas { Name = r.ReadString(), Box = R(), Meters = r.ReadSingle(), Secs = r.ReadSingle(), Cars = r.ReadSingle(), SumSecs = r.ReadSingle(), SumCars = r.ReadSingle(), Seen = r.ReadInt32(), Own = r.ReadBoolean(), Fast = r.ReadBoolean() }); Works.Add(k); }
        }
        catch (EndOfStreamException) { }
    }
}
