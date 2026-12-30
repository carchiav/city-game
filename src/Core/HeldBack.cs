using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// The one thing that holds the city back the most right now, as a plain sentence. Everything is measured as the share of growth or of people it touches, 0 to 1, from numbers the city has already worked out.
/// The line at the left shows the first of this list, the help page "What my city needs now" all of it (Hud.Lacks). Nothing here is saved or shared: a guest works it out from what the host has sent.
/// </summary>
public sealed partial class City
{
    /// <summary>What it is, in a word for the button; the sentence; how much, 0 to 1; and the place, where it has one.</summary>
    public sealed record Brake(string Key, string Text, float Much, Hood H = null, NeedKind Need = NeedKind.Count, RoadEdge At = null);
    /// <summary>From this on it gets the line at the left, which stays until it has fallen below the second number or something else is this much stronger.</summary>
    const float BrakeShow = 0.20f, BrakeKeep = 0.15f, BrakeSwap = 1.3f; string _brake;
    static string InWords(NeedKind k, string at) => k switch
    {
        NeedKind.Fire => $"{at} has no fire cover.", NeedKind.Police => $"Crime is high in {at}.", NeedKind.Health => $"{at} has no doctor nearby.", NeedKind.School => $"Children in {at} have no place at school.", NeedKind.HighSchool => $"{at} has no high school nearby.", NeedKind.Parks => $"{at} has too few parks.",
        NeedKind.Parking => $"There is nowhere to park in {at}.", NeedKind.Transit => $"{at} has no transit.", NeedKind.Traffic => $"The streets in {at} are jammed.", NeedKind.Roads => $"The streets in {at} are worn out.", NeedKind.Garbage => $"Garbage is piling up in {at}.", NeedKind.Air => $"The air in {at} is dirty.", NeedKind.Jobs => $"Many people in {at} are out of work.", _ => $"Transit in {at} is packed."
    };

    /// <summary>The biggest thing in the way, or nothing.</summary>
    public Brake HeldBack() { var l = Brakes(); return _brake != null ? l[0] : null; }
    /// <summary>Everything that holds the city back, the biggest first. The first one keeps its place until something else is clearly bigger.</summary>
    public List<Brake> Brakes()
    {
        var l = AllBrakes().OrderByDescending(b => b.Much).ToList(); if (Population < 100 || Hoods.Count == 0 || l.Count == 0) { _brake = null; return l; }
        int i = l.FindIndex(b => b.Key == _brake); if (i >= 0 && l[i].Much >= BrakeKeep && l[0].Much < l[i].Much * BrakeSwap) { var old = l[i]; l.RemoveAt(i); l.Insert(0, old); } else _brake = l[0].Much >= BrakeShow ? l[0].Key : null; return l;
    }
    List<Brake> AllBrakes()
    {
        var l = new List<Brake>(); void Add(string key, string text, float much, Hood h = null, NeedKind need = NeedKind.Count, RoadEdge at = null) { if (much > 0) l.Add(new(key, text, much, h, need, at)); }
        // Without these nothing goes on at all.
        if (Exits == 0) Add("exit", "No road leads out of the city, so nobody can move in.", 5); if (!Free && Money < 0) Add("money", "The city is out of money.", 3); else if (!Free && Net_ < 0 && Expense.Count > 0 && Money / -Net_ < 24) Add("money", $"The money lasts about {(Money / -Net_ < 1.5 ? "one more month" : $"{Money / -Net_:0} more months")}.", (float)(1 - Money / -Net_ / 30));
        if (PowerUsed > PowerMade) Add("power", "The city needs more power than it makes.", 2 + Math.Min(1, 1 - PowerMade / Math.Max(1e-6f, PowerUsed))); if (WaterUsed > WaterMade) Add("water", "The city needs more water than it has.", 1.5f + Math.Min(0.4f, 1 - WaterMade / Math.Max(1e-6f, WaterUsed)));
        // People, jobs and land.
        if (Population > 200 && Unemployment > 0.10f) Add("jobs", $"Too few jobs: {Unemployment * 100:0}% of the workers have none.", (Unemployment - 0.06f) * 2.5f);
        float open = Jobs > 100 ? OpenJobs / Jobs : 0; if (open > 0.10f && Unemployment < 0.08f) Add("staff", "Businesses can\u2019t find enough workers.", (open - 0.05f) * 2);
        void Group(string what, Dev from, Dev to) { float want = 0, have = 0, room = 0; for (int d = (int)from; d <= (int)to; d++) { want += Math.Max(0, Demand[d]); have += Supply[d]; foreach (var h in Hoods) room += h.Room[d]; } if (want > Math.Max(30, have * 0.05f) && room < 3) Add("land" + (int)from, $"No empty land is left for {what}.", 0.3f + 0.7f * want / (want + have + 100)); }
        if (Population >= 100) { Group("homes", Dev.R1, Dev.R3); Group("shops", Dev.CS1, Dev.CS3); }
        if (Capped[(int)Dev.R1] || Capped[(int)Dev.R2]) Add("parks", "New families wait for more parks or landmarks.", Math.Clamp((open - 0.04f) * 5, 0.05f, 0.5f)); if (Capped[(int)Dev.CO2] || Capped[(int)Dev.IM]) Add("links", "New businesses wait for more roads out of the city.", Math.Clamp((Unemployment - 0.04f) * 5, 0.05f, 0.5f)); // a limit alone is no trouble while jobs and people match
        float tax = 0; for (int d = 0; d < Tax.Length && d < (int)Dev.Count; d++) tax = Math.Max(tax, (Tax[d] - 9) * 0.062f); if (tax > 0.12f && Population >= 100) Add("tax", "High taxes keep people and businesses away.", tax);
        // What neighborhoods lack: how much of the city has it, and how badly. The worst place stands for all of them.
        float all = 0; foreach (var h in Hoods) all += h.People + h.Jobs; if (all < 1) return l; var sum = new float[(int)NeedKind.Count]; var worst = new (float much, Hood h)[(int)NeedKind.Count];
        foreach (var h in Hoods) { float w = h.People + h.Jobs; if (w < 20) continue; foreach (var k in NeedsShown(h)) { float x = NeedOf(h, k) * w; sum[(int)k] += x; if (x > worst[(int)k].much) worst[(int)k] = (x, h); } }
        for (int i = 0; i < sum.Length; i++)
        {
            var k = (NeedKind)i; if (worst[i].h is not { } h || k is NeedKind.Power or NeedKind.Water || k == NeedKind.Jobs && l.Exists(b => b.Key == "jobs")) continue; float much = sum[i] / all;
            if (k == NeedKind.Traffic && FactsOf(h).Held is { } e) { string at = Spot(e, FactsOf(h).HeldWay); Add("need" + i, $"{char.ToUpper(at[0])}{at[1..]} can\u2019t take all the traffic.", much, h, k, e); } else Add("need" + i, InWords(k, h.Name), much, h, k);
        }
        return l;
    }
}
