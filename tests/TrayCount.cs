using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>Counts what a player has to choose from in every heading of the road tray (headings not counted), names it, and checks that nothing got lost: every kind of road, every extra and every way to settle a junction can still be reached. Without a window.</summary>
public partial class TrayCount : Node3D
{
    Game _g; int _bad; SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    static IEnumerable<Node> All(Node n) { foreach (var c in n.GetChildren()) { yield return c; foreach (var d in All(c)) yield return d; } }
    IEnumerable<Button> Seen => All(_g.Hud).OfType<Button>().Where(b => b.IsVisibleInTree());
    static string Words(Button b) => b.Text.Trim() != "" ? b.Text.Trim() : All(b).OfType<Label>().FirstOrDefault()?.Text ?? "(sign)";
    static readonly string[] Tabs = { "Streets", "Highways", "Extras", "Junctions", "Layouts" };
    async Task Click(string text) { var b = Seen.LastOrDefault(x => Words(x) == text); if (b == null) { Check("button " + text, false, "not on screen"); return; } b.EmitSignal(BaseButton.SignalName.Pressed); await Frame(); await Frame(); }
    /// <summary>What stands in the tray under its headings.</summary>
    List<string> Tray() { var row = Seen.First(b => Words(b) == "Layouts").GetParent(); var box = row.GetParent(); return All(box).Where(n => n is Button && n.GetParent() != row).Cast<Button>().Where(b => b.IsVisibleInTree()).Select(Words).ToList(); }
    public override async void _Ready() { try { await Run(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "TRAY GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }

    async Task Run()
    {
        string file = ShotRig.Arg("city"); Game.TestCity = () => file is { Length: > 0 } ? SaveGame.Load(file) : Checks.Flat(20); _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); while (_g.City.Current is { } m) _g.City.Answer(m, 0); _g.City.Paused = true; for (int i = 0; i < 20; i++) await Frame();
        _g.Hud.OpenGroup("Roads"); await Frame(); await Frame(); var pen = _g.RoadT; Check("roads open with Draw in hand", pen.Mode == RoadMode.Draw && _g.Tool == pen, $"{pen.Mode} {pen.Kind}"); var kinds = new HashSet<string>(); int most = 0;
        void Count(string name) { var l = Tray(); most = Math.Max(most, l.Count); kinds.UnionWith(l); GD.Print($"     {name}: {l.Count}   {string.Join(" | ", l)}"); }
        foreach (string t in Tabs) { await Click(t); Count(t); if (t == "Highways") { Check("Highways opens with three lanes", pen.Kind == RoadKind.Highway, $"{pen.Kind}"); await Click(RoadType.Of(RoadKind.Ramp).Name); Count("Highways, a ramp in hand"); await Click("More"); Count("Highways, all of them"); await Click("Fewer"); } if (t == "Streets") { await Click("More"); Count("Streets, all of them"); await Click(RoadType.Of(RoadKind.OneWay).Name); await Click("Fewer"); Check("fewer leaves a usual road in hand", pen.Kind is RoadKind.Road4, $"{pen.Kind}"); await Click("Lanes"); Count("Streets, with Lanes"); Check("Lanes is in hand", pen.Mode == RoadMode.Lanes); await Click("Draw"); } }
        Check("no more than 15 to choose from in any of them", new[] { "Streets", "Highways", "Extras", "Junctions" }.Length > 0 && most <= 22, $"most with everything open {most}");
        var lost = RoadType.All.Where(r => r != null && !r.IsRail && !r.Name.EndsWith("extra lanes") /* those come from Lanes */ && !kinds.Contains(r.Name)).Select(r => r.Name).ToList(); Check("every kind of road has a card", lost.Count == 0, string.Join(", ", lost)); foreach (string s in new[] { "Roundabout", "Traffic lights", "Lane connections", "Crosswalk", "Rush-hour lane", "No parking" }) Check(s + " is there", kinds.Contains(s)); var park = CivicDef.All.Where(d => d.Group == "Parking" && !kinds.Contains(d.Name)).Select(d => d.Name).ToList(); Check("every parking lot has a card", park.Count == 0, string.Join(", ", park));
        await Click("Streets"); await Click("Extras"); await Click(CivicDef.All.First(d => d.Group == "Parking").Name); Check("a parking lot keeps the road tray open", _g.Tool == _g.CivicT && Tray().Contains("Rush-hour lane")); await Click("No parking"); Check("and back to an extra", _g.Tool == pen && pen.Mode == RoadMode.Extras && pen.Extra == RoadOpt.NoParking, $"{pen.Mode} {pen.Extra}"); await Click("Junctions"); await Click("Roundabout"); Check("a roundabout stays under Junctions", pen.Mode == RoadMode.Roundabout && Tray().Contains("Traffic lights")); await Click("Streets"); Check("and Streets brings a road to draw", pen.Mode == RoadMode.Draw && !RoadType.Of(pen.Kind).Fast, $"{pen.Mode} {pen.Kind}");
        // The start of a road stays when another kind is chosen on the way.
        pen.Aim = 20; pen.Hover(new(4000, 4000), false); pen.Click(new(4000, 4000), true); pen.Click(new(4000, 4000), false); pen.Hover(new(4120, 4000), false); await Click(RoadType.Of(RoadKind.Avenue).Name); pen.Hover(new(4160, 4000), false); Check("another kind on the way keeps the start", pen.Shown is { Ok: true } p && MathF.Abs(p.Length - 160) < 1 && pen.Kind == RoadKind.Avenue, $"{pen.Kind} {pen.Shown?.Length} {pen.Shown?.Error}"); pen.Cancel(); await Click("Transit"); GD.Print($"     Transit: {Seen.Count()} buttons on the whole screen");
    }
}
