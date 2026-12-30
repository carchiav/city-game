using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>The Goals window: the chapter and the side goals the city works on, with what is missing, what counts, why, ways to get there, the time left and the money; below them what is still to come and what has been.</summary>
public partial class Hud
{
    VBoxContainer _aimBox; readonly List<Action> _aimLive = new(); string _aimKey; const float AimWide = 900;

    public void OpenGoals()
    {
        if (!_g.Playing || C.Guided) return; var v = Window("Goals", AimWide + 40); var s = new ScrollContainer { CustomMinimumSize = new Vector2(AimWide + 22, 620), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled }; v.AddChild(s); var box = new VBoxContainer { CustomMinimumSize = new Vector2(AimWide, 0) }; box.AddThemeConstantOverride("separation", 12); s.AddChild(box); _aimBox = box; _aimKey = null;
        void Live() { if (!IsInstanceValid(box) || box != _aimBox) return; string key = $"{C.Free} {C.ChapterNo} {string.Join(",", C.Aims.Select(a => a.K))} {string.Join(",", C.SideLog.Select(x => x.How))}"; if (key != _aimKey) { _aimKey = key; FillGoals(); } foreach (var a in _aimLive) a(); float high = Math.Clamp(box.GetCombinedMinimumSize().Y, 80, 620); /* no taller than what stands in it */ if (Math.Abs(s.CustomMinimumSize.Y - high) > 1) s.CustomMinimumSize = new Vector2(AimWide + 22, high); }
        _live.Add(Live); Live();
    }

    Label AimText(string t, int size = 14, Color? c = null, float less = 32) { var l = L(Units.Fill(t), size, c, false, true); l.CustomMinimumSize = new Vector2(AimWide - less, 0); return l; }
    void AimHead(string t) { _aimBox.AddChild(Gap(2)); _aimBox.AddChild(L(t, 15, Theme_.Accent, true)); }
    VBoxContainer AimCard(string icon, string kind, string title, Func<string> left)
    {
        var p = new PanelContainer(); p.AddThemeStyleboxOverride("panel", Theme_.Box(Theme_.Raised, 8, 14, 12)); _aimBox.AddChild(p); var v = new VBoxContainer(); v.AddThemeConstantOverride("separation", 6); p.AddChild(v); var time = L("", 14, Theme_.Dim); _aimLive.Add(() => time.Text = left()); var names = new VBoxContainer(); names.AddThemeConstantOverride("separation", 0); names.AddChild(L(kind, 13, Theme_.Dim)); names.AddChild(L(title, 19, null, true));
        var r = Row(new Icon(icon, 28) { SizeFlagsVertical = SizeFlags.ShrinkCenter }, names, Stretch(), Told(Row(time), "Time left")); r.AddThemeConstantOverride("separation", 12); v.AddChild(r); return v;
    }
    /// <summary>One number that has to be reached: how it stands, a bar, and what is still missing.</summary>
    void AimLine(VBoxContainer v, string name, Func<(string now, string need, string missing, float share, bool there)> f)
    {
        var a = L("", 14); var m = L("", 14); var bar = Meter(0, Theme_.Accent, 7); v.AddChild(Told(Row(L(name, 14), Stretch(), a, Gap(0), m), name)); v.AddChild(bar);
        _aimLive.Add(() => { var (now, need, missing, share, there) = f(); a.Text = need == "" ? now : $"{now}, needed {need}   "; m.Text = there ? "Done" : missing; m.AddThemeColorOverride("font_color", there ? Theme_.Good : Theme_.Warn); bar.Value = Math.Clamp(share, 0, 1); });
    }
    void AimPart(VBoxContainer v, string head, string text, float wide = 150) { var k = L(head, 14, Theme_.Dim); k.CustomMinimumSize = new Vector2(wide, 0); k.SizeFlagsVertical = SizeFlags.ShrinkBegin; var r = Row(k, AimText(text, 14, null, wide + 50)); r.AddThemeConstantOverride("separation", 12); v.AddChild(r); }
    void AimWays(VBoxContainer v, string[] ways, (string name, Action act)[] go)
    {
        v.AddChild(L("Ways to get there", 14, Theme_.Dim)); for (int i = 0; i < ways.Length; i++) { var t = AimText($"{i + 1}. {ways[i]}", 14, null, go.Length > i ? 260 : 32); t.SizeFlagsVertical = SizeFlags.ShrinkCenter; var r = Row(t); if (i < go.Length) { var (name, act) = go[i]; r.AddChild(Stretch()); r.AddChild(Go(B(name, () => { CloseWindow(); act(); }))); } v.AddChild(r); }
    }
    /// <summary>Months in words, and how long that is at the speed the game runs at now.</summary>
    string AimTime(int months) { double min = months * City.MonthSeconds[Math.Clamp(C.Speed, 1, City.Fastest) - 1] / 60; return $"{months} month{(months == 1 ? "" : "s")} left, about {(min >= 90 ? $"{min / 60:0.#} hours" : $"{Math.Max(1, min):0} minutes")} at this speed"; }

    void FillGoals()
    {
        Wipe(_aimBox); _aimLive.Clear(); if (C.Free) { _aimBox.AddChild(AimText("This city builds without money, so there are no grants to earn and no dates to keep.", 15)); return; }
        if (C.Now is { } ch)
        {
            int k = C.ChapterNo; var (why, pay, miss, ways) = AimStory[k]; var v = AimCard("star", $"Chapter {k + 1} of {City.Chapters.Length}", ch.Title, () => AimTime(C.MonthsLeft)); v.AddChild(AimText(ch.Intro, 14, Theme_.Dim));
            foreach (var g in ch.Goals) { var q = g; string unit = q.text.EndsWith(", %") ? "%" : ""; AimLine(v, unit != "" ? q.text[..^3] : q.text.EndsWith("reserve") ? q.text + ", in months" : q.text, () => { var (n, need) = q.f(C); bool yes = n >= need; return need <= 1 ? (yes ? "yes" : "not yet", "", "", yes ? 1 : 0, yes) : ($"{n:N0}{unit}", $"{need:N0}{unit}", $"{Math.Max(1, need - MathF.Round(n)):N0}{unit} missing", n / Math.Max(0.001f, need), yes); }); }
            AimPart(v, "Why it is worth it", why); AimPart(v, "What we get", pay); AimPart(v, "If we miss it", miss); AimWays(v, ways, AimStoryGo(k));
        }
        else _aimBox.AddChild(AimText("All chapters are done. The city is yours. There are still offers for side goals now and then.", 15));
        foreach (var x in C.Aims)
        {
            int k = x.K; var g = x.G; SideRun R() => C.Aims.Find(a => a.K == k) ?? x; var v = AimCard(AimIcon[k], "Side goal", g.Title, () => AimTime(C.SideLeft(R()))); string hold = g.Hold > 1 ? $" It has to stay there for {g.Hold} months in a row." : "";
            AimLine(v, g.Measure, () => { var r = R(); float gap = Math.Abs(r.Need - r.Now), way = r.Need - r.Start; return (g.Show(r.Now), (g.High ? "" : "at most ") + g.Show(r.Need), g.Hold > 1 && r.There ? $"{r.Good} of {g.Hold} months" : $"{g.Show(gap)} {(g.High ? "missing" : "too much")}", Math.Abs(way) < 0.0001f ? 1 : (r.Now - r.Start) / way, r.There && r.Good >= g.Hold); });
            AimPart(v, "What counts", g.Counts + hold); AimPart(v, "Why it is worth it", g.Why); AimPart(v, "What we get", $"{Cash(x.Grant)} in all. {Cash(x.Paid)} is in the account already. The other {Cash(x.Grant - x.Paid)} comes at the end of the month in which it is reached."); AimPart(v, "If we miss it", $"The {Cash(x.Paid)} goes back to whoever gave it. It comes out of the treasury at the end of the last month. Nothing else happens."); AimWays(v, g.Ways, AimGo(k));
        }
        if (C.Aims.Count < C.SideMost) _aimBox.AddChild(AimText($"{(C.Aims.Count == 0 ? "No side goal at the moment." : "There is room for another side goal.")} A letter comes when somebody has an offer that fits the city. You can say no, that costs nothing.", 14, Theme_.Dim));
        if (C.ChapterNo + 1 < City.Chapters.Length) { AimHead("Chapters to come"); for (int i = C.ChapterNo + 1; i < City.Chapters.Length; i++) { var c = City.Chapters[i]; AimPart(_aimBox, $"{i + 1}. {c.Title}", string.Join(". ", c.Goals.Select(g => { float need = g.f(C).need; return need <= 1 || g.text.EndsWith("reserve") ? g.text : g.text.EndsWith(", %") ? $"{g.text[..^3]}: {need:N0}%" : $"{g.text}: {need:N0}"; })) + ". What it brings: " + AimStory[i].pay, 200); } }
        var past = Enumerable.Range(0, Math.Min(C.ChapterNo, City.Chapters.Length)).Select(i => $"{i + 1}. {City.Chapters[i].Title}").ToList(); if (past.Count > 0) { AimHead("Chapters behind us"); _aimBox.AddChild(AimText(string.Join(",   ", past), 14)); }
        var log = C.SideLog.Where(l => l.How is City.SideWon or City.SideMissed).ToList(); if (log.Count > 0) { AimHead("Side goals so far"); foreach (var (k, day, how) in log) _aimBox.AddChild(Row(L(City.SideGoals[k].Title, 14), Stretch(), L(how == City.SideWon ? "Reached" : "Missed", 14, how == City.SideWon ? Theme_.Good : Theme_.Warn))); }
    }

    static readonly string[] AimIcon = { "bus", "people", "train", "walk", "signal", "road", "tree", "heart", "home", "fire", "homes", "heart", "school", "shop" };
    (string, Action)[] AimGo(int k) => k switch
    {
        0 => new[] { Tray("Transit"), ("All lines", OpenLines), MapOf("Where people travel", DataView.Flows) },
        1 => new[] { ("All lines", OpenLines), MapOf("Transit map", DataView.Transit), Tray("Zones") },
        2 => new[] { MapOf("Where people travel", DataView.Flows), RoadsAt("Extras"), Tray("Transit") },
        3 => new[] { Tray("Zones"), MapOf("Traffic map", DataView.Traffic), RoadsAt("Streets") },
        4 => new[] { MapOf("Traffic map", DataView.Traffic), RoadsAt("Junctions"), RoadsAt("Streets") },
        5 => new[] { ("Open the money window", OpenBudget), RoadsAt("Junctions"), Tray("Transit") },
        6 => new[] { MapOf("Parks map", DataView.Parks), Tray("Parks"), Tray("Parks") },
        7 => new[] { MapOf("Air pollution map", DataView.Air), Tray("Utilities"), Tray("Zones") },
        8 => new[] { RoadsAt("Streets"), Tray("Zones"), Tray("Transit") },
        9 => new[] { MapOf("Fire cover", DataView.Fire), Tray("Services"), ("Open the money window", (Action)OpenBudget) },
        10 => new[] { Tray("Zones"), Tray("Zones"), ("What my city needs", () => OpenHelp("now")) },
        11 => new[] { MapOf("Health map", DataView.Health), Tray("Services"), Tray("Services") },
        12 => new[] { Tray("Services"), ("People and work", OpenPeople), MapOf("Transit map", DataView.Transit) },
        _ => new[] { Tray("Zones"), Tray("Zones"), ("Open the money window", (Action)OpenBudget) }
    };
    (string, Action)[] AimStoryGo(int k) => k switch
    {
        0 => new[] { RoadsAt("Streets"), Tray("Zones"), Tray("Utilities") },
        1 => new[] { ("Open the money window", (Action)OpenBudget), Tray("Zones"), Tray("Services") },
        2 => new[] { Tray("Services"), ("People and work", OpenPeople), Tray("Zones") },
        3 => new[] { Tray("Zones"), ("People and work", OpenPeople), ("What my city needs", () => OpenHelp("now")) },
        4 => new[] { ("Open the money window", (Action)OpenBudget), ("Open the money window", OpenBudget), ("People and work", OpenPeople) },
        5 => new[] { ("Open the money window", (Action)OpenBudget), ("Open the money window", OpenBudget), Tray("Zones") },
        6 => new[] { Tray("Zones"), MapOf("Land value map", DataView.Land), ("What my city needs", () => OpenHelp("now")) },
        _ => new[] { ("Open the money window", (Action)OpenBudget), ("Open the money window", OpenBudget), Tray("Zones") }
    };
    /// <summary>For each chapter: why, what it brings, what happens if it is missed, and ways to get there.</summary>
    static readonly (string why, string pay, string miss, string[] ways)[] AimStory =
    {
        ("People who live and work here pay the taxes that pay for everything else.", "$5 million at once.", "The rate on the founding loan goes up by 2.5 points and its monthly payment by 14%. We get a second try, then the next chapter begins.", new[] { "Bring a road in from the edge, then two or three side streets.", "Zone homes along the quiet ones, shops and industry where the traffic is.", "Give them power and water, or nobody moves in." }),
        ("As long as more goes out than comes in, the city lives on borrowed money.", "$2 million at once, and new loans cost half a point less.", "$1.2 million to the auditors, and a mark with the lenders. We get a second try, then the next chapter begins.", new[] { "Look at what costs the most each month. Close what nobody needs.", "More homes and shops bring more taxes. Zone when the bars at the bottom left stand high.", "Wait with new services until people miss them." }),
        ("Children who go to school fill the better jobs later. Those pay more, and so do their taxes.", "$140,000 a month for four years, $6.7 million in all.", "No money. The next chapter begins.", new[] { "Build an elementary school near the homes, then a high school.", "Look at the table of schools: are there enough places?", "Zone more homes, so that the city grows to 1,500 people." }),
        ("A city with many kinds of work doesn't fall with one company.", "$7 million at once.", "Two marks with the lenders, so new loans cost more. We get a second try, then the next chapter begins.", new[] { "Zone offices and shops, not industry alone.", "Look which jobs stand empty and who has no work.", "See what holds the city back, and mend that first." }),
        ("A slump passes. Whoever still has people and money then grows first.", "The state forgives $8 million of debt. If we owe less, the rest comes as money.", "Two marks with the lenders, so new loans cost more. The next chapter begins.", new[] { "Cut what costs the most, a little everywhere rather than one thing entirely.", "Borrow before the treasury is empty, not after.", "Keep businesses here: lower their tax a little while it lasts." }),
        ("Worn streets cause crashes, and mending them later costs more than mending them now.", "New loans cost a full point less.", "A mark with the lenders. We get a second try, then the next chapter begins.", new[] { "Give streets their full money, and have the worst ones repaved.", "Put money aside each month: the reserve should pay six months of costs.", "Zone more homes, so that the city grows to 7,000 people." }),
        ("The people who clean, drive and cook live here too, or nobody does that work.", "$20 million at once.", "No money. We get a second try, then the next chapter begins.", new[] { "Zone middle and high density homes. Small apartments are cheaper than houses.", "Keep some land plain: where land value climbs, rents climb with it.", "Contentment follows short trips, parks, clean air and work." }),
        ("No more payments to anybody, and a full year in hand for bad times.", "Nothing but our own money. The debt payments stop.", "Nothing. We get a second try.", new[] { "Pay loans off early in the money window. Start with the one with the highest rate.", "Then put money aside: the reserve should pay a year of costs.", "Zone more homes, so that the city grows to 25,000 people." })
    };
}