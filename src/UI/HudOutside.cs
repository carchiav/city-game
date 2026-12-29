using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>The window "Outside the city": the places beyond the map, how much work they have, who comes from there, and which road leads to which.</summary>
public partial class Hud
{
    void OpenOutside()
    {
        var v = Window("Outside the city", 1040); var h = new HBoxContainer(); h.AddThemeConstantOverride("separation", 28); v.AddChild(h); var left = new VBoxContainer { CustomMinimumSize = new Vector2(600, 0) }; h.AddChild(left); var right = new VBoxContainer { CustomMinimumSize = new Vector2(400, 0) }; h.AddChild(right);
        Label Words(string t, float w) { var l = L(t, 14, Theme_.Dim, false, true); l.CustomMinimumSize = new Vector2(w, 0); return l; }
        if (C.Exits == 0) { left.AddChild(Words("No road leads off the map yet. Build one to the edge, and people can work outside and come in from there.", 600)); return; }
        if (C.Areas.Count == 0)
        {
            left.AddChild(Words("What lies beyond the map follows the roads off it by itself: every road brings workers and opens jobs outside, a highway more than a street.", 600)); left.AddChild(LiveFact("Leave the city for work each day", () => $"{C.OutCommuters:N0}")); left.AddChild(LiveFact("Come in from outside", () => $"{C.InCommuters:N0}"));
            left.AddChild(Gap(4)); left.AddChild(Words("You can also say what is out there: name the places around the city, and set for each how many jobs it has and how many workers it sends. It begins with today's numbers, shared among the sides of the map.", 600)); left.AddChild(B("Set it by hand", () => { C.NameAreas(); OpenOutside(); }, "map")); return;
        }
        var sl = new ScrollContainer { CustomMinimumSize = new Vector2(600, 520), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled }; left.AddChild(sl); var list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill }; list.AddThemeConstantOverride("separation", 10); sl.AddChild(list);
        _live.Add(C.ShareAreas); C.ShareAreas();
        foreach (var a in C.Areas.ToList())
        {
            var p = new PanelContainer(); p.AddThemeStyleboxOverride("panel", Theme_.Box(Theme_.Raised, 8, 14, 12)); list.AddChild(p); var c = new VBoxContainer(); c.AddThemeConstantOverride("separation", 4); p.AddChild(c);
            var name = new LineEdit { Text = a.Name, MaxLength = 40, CustomMinimumSize = new Vector2(280, 0) }; name.TextChanged += t => { if (t.Trim() == "") return; a.Name = t.Trim(); C.AreasChanged(); };
            c.AddChild(Row(name, Stretch(), C.Areas.Count > 1 ? B("", () => { C.Areas.Remove(a); C.AreasChanged(); OpenOutside(); }, "close", "Take this place away. Its roads lead to the nearest other one") : new Control()));
            Control Number(string what, float val, float most, float step, Action<float> set) { var s = new SpinBox { MinValue = 0, MaxValue = most, Step = step, Value = val, CustomMinimumSize = new Vector2(130, 0) }; s.ValueChanged += x => { set((float)x); C.AreasChanged(); }; return Told(Row(L(what, 14), Stretch(), s), what); }
            c.AddChild(Number("Jobs for people from here", a.Jobs, Beyond.Most, 1, x => a.Jobs = x)); c.AddChild(Number("Workers who would come", a.Workers, Beyond.Most, 1, x => a.Workers = x)); c.AddChild(Number("Minutes beyond the edge", a.Minutes, Beyond.Farthest, 1, x => a.Minutes = x));
            c.AddChild(LiveFact("Go there to work", () => $"{a.Out:N0}")); c.AddChild(LiveFact("Come here to work", () => $"{a.In:N0}")); var none = L("No road leads there, so nobody goes and nobody comes.", 13, Theme_.Warn); c.AddChild(none); _live.Add(() => { int i = C.Areas.IndexOf(a); none.Visible = i >= 0 && !C.Reached(i); }); none.Visible = !C.Reached(C.Areas.IndexOf(a));
        }
        left.AddChild(Row(B("Add a place", () => { if (C.AddArea() == null) Toast($"{City.MostAreas} places are the most", 0); OpenOutside(); }, "plus"), Stretch(), B("Let it follow the roads again", () => { C.Areas.Clear(); C.AreasChanged(); OpenOutside(); }, "undo", "Takes the places away. Jobs and workers outside follow the roads off the map again")));
        var ways = C.WaysOut().OrderByDescending(w => w.n.Legs[0].E.T.Rank).ThenBy(w => w.name).ToList(); right.AddChild(L("Roads off the map", 14, Theme_.Accent, true)); right.AddChild(Words("Where each one leads. The eye shows the spot.", 400));
        var sr = new ScrollContainer { CustomMinimumSize = new Vector2(400, 470), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled }; right.AddChild(sr); var rl = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill }; sr.AddChild(rl);
        foreach (var (n, road, spot) in ways)
        {
            var pick = new OptionButton { FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(150, 0), ClipText = true }; foreach (var a in C.Areas) pick.AddItem(a.Name); pick.Selected = C.AreaAt(spot); pick.ItemSelected += i => { if (i >= 0 && i < C.Areas.Count) C.Leads(spot, C.Areas[(int)i]); };
            var l = L(road, 14); l.CustomMinimumSize = new Vector2(180, 0); l.ClipText = true; rl.AddChild(Row(B("", () => { CloseWindow(); _g.Rig.GoTo(new Vector3(n.P.X, 0, n.P.Y), 400); }, "eye", "Show it"), l, Stretch(), pick));
        }
    }
}
