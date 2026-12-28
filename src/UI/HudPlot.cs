using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>The panel of an empty plot: why nothing stands there, what helps, and how each kind of building sees it (Core/PlotWhy.cs).</summary>
public partial class Hud
{
    void PlotInfo(ZoneCell c)
    {
        var info = ZoneInfo.FirstOrDefault(z => z.z == c.Zone); Head("Empty plot", $"{info.name}{(c.Asked is { } ask ? $", only {People.Words(ask).ToLowerInvariant()}" : "")}, {c.St.E.Name ?? "no street"}", info.icon ?? "homes"); var now = C.WhyEmpty(c);
        Label Text(Color? col) { var l = L("", 14, col, false, true); l.CustomMinimumSize = new Vector2(320, 0); _infoBox.AddChild(l); return l; }
        Section("Why it is empty"); var what = Text(null); _infoBox.AddChild(L("What helps", 13, Theme_.Dim)); var help = Text(null); double told = C.Day;
        // Looking at it again takes a moment in a big city, so that happens every few days and not all the time.
        PlotAnswer Now() { if (C.Day - told < 3 && c.B == null) return now; told = C.Day; return now = C.WhyEmpty(c); }
        _live.Add(() => { var a = Now(); what.Text = a?.What ?? (c.B != null ? "Something is being built here now." : "This plot has changed. Click it again."); what.AddThemeColorOverride("font_color", a == null || a.Open ? Theme_.Good : Theme_.Warn); help.Text = a?.Help ?? ""; });
        // Under each kind the numbers behind it, where the zone has only a few: each may stay away for a reason of its own, and one rating for the whole plot would hide that.
        if (now == null) return; bool each = now.Kinds.Length is > 1 and <= 4; if (now.Kinds.Length > 0)
        {
            Section("What may come here"); foreach (var k in now.Kinds)
            {
                var d = k.Dev; _infoBox.AddChild(LiveFact(Lots.DevName[(int)d], () => now == null || now.Kinds.Length == 0 ? "" : now.Kinds.FirstOrDefault(x => x.Dev == d).Short, () => now != null && now.Kinds.Any(x => x.Dev == d && x.Bar == PlotBar.Open) ? Theme_.Good : Theme_.Text)); if (!each) continue;
                var facts = L("", 12, Theme_.Dim, false, true); facts.CustomMinimumSize = new Vector2(320, 0); facts.MouseFilter = MouseFilterEnum.Stop; _infoBox.AddChild(facts); _live.Add(() => { int at = now == null ? -1 : Array.FindIndex(now.Kinds, x => x.Dev == d); facts.Text = at >= 0 && at < now.Facts.Length ? now.Facts[at] : ""; });
                Explain(facts, Lots.DevName[(int)d], () => "What this neighborhood wants is its own share of what the city wants, and may be less than what already stands. The rating is for this kind on this spot alone: land, trucks, air, crime and more. Builders also count neighbors and demand, and need free plots side by side for the smallest lot.");
            }
        }
        int i = W.SimIndex(c.C.X, c.C.Y); Section("The spot"); if (!each && now.Dev is { } main) _infoBox.AddChild(LiveMeter("Desirability", () => C.Score(main, c.C, c.St.E))); _infoBox.AddChild(LiveMeter("Land value", () => C.LandValue[i])); _infoBox.AddChild(LiveMeter("Air pollution", () => C.Air[i], false)); _infoBox.AddChild(LiveMeter("Noise", () => C.Noise[i], false)); _infoBox.AddChild(LiveMeter("Crime", () => C.Crime[i], false));
    }
}
