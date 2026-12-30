using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// A lane that belongs to the traffic in rush hour and to parked cars the rest of the day. The road is the one with extra lanes; outside rush hour its outer lane is shut (RoadEdge.LaneShut),
/// so junctions, queues, signals and the cars on screen all have one lane less then, exactly as if it was not there. Routes are planned by the two rush hours and always count it.
/// </summary>
public static class RushLane
{
    public const float From1 = 7, To1 = 10, From2 = 15, To2 = 19; /// <summary>Clock hours before the lane opens in which nobody parks there any more and the others drive off.</summary>
    public const float Clear = 0.75f;
    /// <summary>Share of the places that is worth anything in the daytime. Whoever comes for work is there when the lane opens at the latest, so only short stops around noon are left.</summary>
    public const float ByDay = 0.1f;
    public static bool Rush(float hour) => hour >= From1 && hour < To1 || hour >= From2 && hour < To2;
    /// <summary>Roads that have lanes in place of their parking, or could.</summary>
    public static bool Fits(RoadType t) => t.IsWide || t.Kind == RoadKind.OneWay3;
    /// <summary>How far the places may fill at this hour: nothing while traffic has the lane, less and less shortly before that, and more and more once it is over.</summary>
    public static float Room(float hour)
    {
        if (Rush(hour)) return 0; float to = Mathf.PosMod((hour < From1 || hour >= To2 ? From1 : From2) - hour, 24), since = Mathf.PosMod(hour - (hour < From1 || hour >= To2 ? To2 : To1), 24); return Math.Clamp((to - 0.1f) / Clear, 0, 1) * Math.Clamp(since / 0.5f, 0, 1);
    }
    /// <summary>Clock hours until the lane opens next.</summary>
    public static float Until(float hour) => Mathf.PosMod((hour < From1 || hour >= To2 ? From1 : From2) - hour, 24);
    /// <summary>Whether anybody still parks there: not once the others are leaving, and not right after rush hour.</summary>
    public static bool Takes(float hour) => !Rush(hour) && Until(hour) > Clear && Room(hour) > 0.4f;
    public const string Hours = "7 to 10 am and 3 to 7 pm";
    /// <summary>For tests: cars park right behind a junction too, as up to 7.2.</summary>
    public static bool OldOut;
    /// <summary>Metres behind a junction where nobody may park in the lane at any hour: whoever comes over in it gets into the lane beside it there, and not in the middle of the junction. 0 where there is no junction, or the road is too short.</summary>
    public static float OutRoom(RoadEdge e, int way) { if (OldOut || !e.Flex || way == 1 && e.T.OneWay) return 0; var n = way == 0 ? e.A : e.B; if (n == null || n.Legs.Length < 3 || n.Shape != JunctionShape.Junction) return 0; float len = e.Length - e.CutA - e.CutB; return len < 55 ? 0 : Math.Min(35, len * 0.3f); }
    /// <summary>Metres before the stop line where nobody may park in the lane, because whoever turns right there needs it, at any hour. 0 where nobody can turn right, or the road is too short.</summary>
    public static float RightRoom(RoadEdge e, int way)
    {
        if (!e.Flex || way == 1 && e.T.OneWay) return 0; var n = way == 0 ? e.B : e.A; if (n == null || n.Legs.Length < 3 || n.Shape != JunctionShape.Junction) return 0; float len = e.Length - e.CutA - e.CutB; if (len < 55) return 0;
        var L = n.Legs; int leg = -1; for (int i = 0; i < L.Length; i++) if (L[i].E == e && L[i].AtStart == (way == 1)) leg = i; if (leg < 0) return 0; var into = -L[leg].Dir(0);
        for (int j = 0; j < L.Length; j++) { if (j == leg || !L[j].CanLeave || !n.May(leg, j)) continue; var o = L[j].Dir(0); if (into.Dot(o) < 0.82f && into.X * o.Y - into.Y * o.X > 0) return Math.Min(45, len * 0.4f); } return 0;
    }
}

public sealed partial class City
{
    RoadEdge[] _flex = Array.Empty<RoadEdge>(); int _flexFor = -1;
    /// <summary>Opens and shuts the rush-hour lanes by the clock.</summary>
    void TurnLanes() { if (_flexFor != RoadsVersion && !Touched(_flexFor, e => e.Flex || Array.IndexOf(_flex, e) >= 0)) _flexFor = RoadsVersion; if (_flexFor != RoadsVersion) { _flexFor = RoadsVersion; _flex = Net.Edges.Values.Where(e => e.Flex).ToArray(); } if (_flex.Length == 0) return; bool parks = !RushLane.Rush(Hour); foreach (var e in _flex) e.Parks = parks; }
    /// <summary>Runs one step of a junction by the lanes that are open at its own hour, which need not be the one on the clock.</summary>
    void Pass(RoadNode n, float h, float dt, bool plan) { RoadEdge.AtHour = RushLane.Rush(h) ? (sbyte)1 : (sbyte)2; try { Pass1(n, h, dt, plan); Sound(n, h, plan); } finally { RoadEdge.AtHour = 0; } }

    public static string WhyNoRushLane(RoadEdge e) => RushLane.Fits(e.T) || e.T.Wider != null ? null : e.T.IsPath || e.T.Fast ? "Only on ordinary roads" : e.T.Kind == RoadKind.Street ? "Too narrow for more lanes. Change it into a road first" : e.T.Slant ? "This street is all about its parking. Change it into a four-lane road instead" : "No room for more lanes here";
    public static double RushLaneCost(RoadEdge e) => (RushLane.Fits(e.T) ? 0 : e.T.Wider is { } k ? UpgradeCost(e, RoadType.Of(k)) : 0) + 45 * e.Length * RoadType.Of(RoadKind.Road).CostPerM / 7200; /* signs along the kerb */
    /// <summary>Gives a road an outer lane for rush hour that is parking the rest of the time, or makes it an ordinary road with parking again.</summary>
    public bool SetRushLane(RoadEdge e, bool on, out string why)
    {
        why = on ? WhyNoRushLane(e) : null; if (why != null) return false; if (e.Flex == on) { why = "It already works that way"; return false; } if (Purse < (on ? RushLaneCost(e) : 0)) { why = "Not enough money"; return false; }
        if (!on) return SetLanes(e, false, out why);
        var mid = e.C.At(e.Length / 2); bool wide = RushLane.Fits(e.T); if (!wide && !SetLanes(e, true, out why)) return false; e = Net.Nearest(mid, 1.5f, out _); if (e == null) return true;
        var u = Begin("upgrade", e.C.Bounds(60)); Spend(u, 45 * e.Length * RoadType.Of(RoadKind.Road).CostPerM / 7200); Net.SetOpt(e, e.Opt & ~RoadOpt.BusLane | RoadOpt.RushLane); Net.Commit(); _flexFor = -1; TurnLanes(); return true;
    }
}