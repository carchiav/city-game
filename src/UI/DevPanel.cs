using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Dev mode on the map: borders, the ways between neighborhoods, and the raw numbers of roads, junctions and buildings.</summary>
public partial class Game
{
    public bool DevLinks, DevRoads, DevNodes, DevBlds, DevFull; readonly Dictionary<(int, int), (Trip t, float f)> _links = new(); readonly Queue<(Hood a, Hood b, float f)> _linkTodo = new(); (int, int, int) _linkFor = (-1, -1, -1); double _linkAt = -99;

    void PaintDev(Overlay o)
    {
        if (!City.Free || MapOn) return; var at = new Vector2(Rig.ShownFocus.X, Rig.ShownFocus.Z); if (DevLinks) Links(o); if (DevFull) FullNodes(o); float reach = Math.Min(700, Rig.Shown * 1.1f); if (Rig.Shown < 900)
        {
            if (DevRoads) foreach (var e in City.Net.EdgesIn(new Rect2(at, Vector2.Zero).Grow(reach))) if (!e.T.IsPath && e.Length > 30) o.Tag(e.Pos(e.Length / 2) + Vector3.Up * 2, $"#{e.Id}  {(Junctions.Flow(e, 0, City.Hour) + Junctions.Flow(e, 1, City.Hour)) * Junctions.Real:0}/h  full {Math.Max(e.Fill[0], e.Fill[1]):0.00}  park {Math.Max(e.ParkDay, e.ParkNight):0.0}  worn {e.Wear:0.00}", RoadTool.Heat(Math.Max(e.Fill[0], e.Fill[1])).Lightened(0.3f), 11);
            if (DevNodes) foreach (var n in City.Net.Nodes.Values) if (n.Legs.Length > 2 && n.P.DistanceTo(at) < reach) o.Tag(n.Pos + Vector3.Up * 5, n.Control == NodeControl.Signals ? $"#{n.Id}  {n.Factor:0.00}  round {n.Cycle:0} s, green {n.Green * 100:0}%, arrows {n.Left0:0}/{n.Left1:0}, starts at {n.Offset:0}" : $"#{n.Id}  {n.Factor:0.00}  {n.Control}", new Color(0.8f, 0.9f, 1), 11);
            if (DevBlds) foreach (var b in City.BuildingsIn(new Rect2(at, Vector2.Zero).Grow(Math.Min(reach, 320)))) o.Tag(new Vector3(b.Center.X, b.Y + BuildingFactory.HeightFor(b.Look, b.Spec.Stage) + 1, b.Center.Y), $"{b.Look} {b.Spec.Stage}  L{b.Level}  {b.Count}/{b.Capacity}  want {b.Desirability:0.00}", new Color(0.86f, 0.8f, 1), 11);
        }
    }
    /// <summary>The three colors of the intersection view: green has room, yellow (0.75 to 1) is getting full, red (over 1) gets more traffic than it can let through.</summary>
    public static Color FullColor(float v) => v > 1 ? new Color(1f, 0.24f, 0.20f) : v >= 0.75f ? new Color(1f, 0.82f, 0.18f) : new Color(0.25f, 0.85f, 0.38f);
    /// <summary>A colored disc on every intersection, from any height; its number too when the camera is near enough to read it.</summary>
    void FullNodes(Overlay o)
    {
        float reach = Math.Min(6000, Rig.Shown * 2.4f); var at = new Vector2(Rig.ShownFocus.X, Rig.ShownFocus.Z); bool near = Rig.Shown < 1100; foreach (var n in City.Net.Nodes.Values.Where(n => n.Legs.Length > 2 && n.P.DistanceTo(at) < reach).OrderBy(n => n.Factor))
        {
            var p = n.Pos + Vector3.Up * 0.8f; var c = FullColor(n.Factor); if (Rig.Cam.IsPositionBehind(p)) continue; if (!near) { o.Dot(p, n.Factor > 1 ? 7 : 5, c, new Color(0, 0, 0, 0.45f), 1); continue; }
            float r = Math.Clamp(n.Legs.Max(l => l.Cut) + 2, 9, 24); _line.Clear(); for (int i = 0; i < 24; i++) { var u = Curve2.Unit(i * MathF.Tau / 24) * r; _line.Add(p + new Vector3(u.X, 0, u.Y)); } o.Fill3(_line, new Color(c, 0.5f)); o.Ring(p, r, c, 3); o.Tag(p + Vector3.Up * 4, $"{n.Factor:0.00}", c.Lightened(0.35f), 14);
        }
    }
    /// <summary>The ways the equations send people between neighborhoods: along the real roads, thicker for more trips. All of the busiest, or every one of the chosen neighborhood.</summary>
    void Links(Overlay o)
    {
        var key = (City.HoodVersion, City.RoadsVersion, SelH?.Id ?? 0); if (key != _linkFor || Math.Abs(City.Day - _linkAt) > 12) { _linkFor = key; _linkAt = City.Day; _links.Clear(); _linkTodo.Clear(); var l = new List<(Hood a, Hood b, float f)>(); for (int i = 0; i < City.Hoods.Count; i++) for (int j = i + 1; j < City.Hoods.Count; j++) { var a = City.Hoods[i]; var b = City.Hoods[j]; if (SelH != null && a != SelH && b != SelH) continue; float f = City.Flow(a, b) + City.Flow(b, a); if (f > 3) l.Add((a, b, f)); } foreach (var x in l.OrderByDescending(x => x.f).Take(SelH == null ? 70 : 40)) _linkTodo.Enqueue(x); }
        for (int k = 0; k < 4 && _linkTodo.TryDequeue(out var x); k++) { var t = City.Route(Middle(x.a), Middle(x.b), Mode.Car, Purpose.Work, false); if (t != null) _links[(x.a.Id, x.b.Id)] = (t, x.f); } float most = _links.Count == 0 ? 1 : _links.Values.Max(x => x.f);
        foreach (var ((ia, ib), (t, f)) in _links.OrderBy(x => x.Value.f)) { float s = MathF.Sqrt(f / most); _line.Clear(); foreach (int id in t.Edges) { if (!City.Net.Edges.TryGetValue(id, out var e)) break; int d = t.Dirs[Array.IndexOf(t.Edges, id)], q = e.C.IsArc ? 6 : 1; for (int i = 0; i <= q; i++) { float u = e.Length * i / q; _line.Add(e.Pos(d == 0 ? u : e.Length - u) + Vector3.Up * (1 + s)); } } o.Poly3(_line, new Color(0.3f + 0.7f * s, 0.85f - 0.45f * s, 1f - 0.75f * s, 0.55f + 0.4f * s), 1.5f + 7 * s); }
        foreach (var ((ia, ib), (t, f)) in _links.OrderByDescending(x => x.Value.f)) { if (_links.Count > 40 && f < most * 0.18f || !City.Net.Edges.TryGetValue(t.Edges[t.Edges.Length / 2], out var e)) continue; o.Tag(e.Pos(e.Length / 2) + Vector3.Up * 8, $"{City.HoodById(ia)?.Name} to {City.HoodById(ib)?.Name}: {f:N0} trips, {t.Seconds / 60:0.0} min, {Units.Len(t.Meters)}", Colors.White, 11); } foreach (var h in City.Hoods) o.Ring(Spot(h) - Vector3.Up * 22, 14, new Color(0.8f, 0.7f, 1), 3);
        static Building Middle(Hood h) { var e = h.Edges.Where(x => !x.T.IsPath).OrderBy(x => x.C.At(x.Length / 2).DistanceSquaredTo(h.Center)).FirstOrDefault() ?? h.Edges[0]; return new Building { Id = -9, Spec = new BuildingSpec(Look.House, 2, 3, 1, 1, 1), Edge = e, EdgeS = e.Length / 2 }; }
    }
}

/// <summary>The dev panel at the left, and the frame counter at the top right.</summary>
public partial class Hud
{
    PanelContainer _dev; VBoxContainer _devFacts; Label _fps; Button _devBtn; bool _devOpen; string _devFor; readonly List<(Label k, Label v)> _devRows = new(); double _devTick, _worst; int _devTab;
    void BuildDev(HBoxContainer side)
    {
        _fps = L("", 13, Theme_.Dim); _fps.CustomMinimumSize = new Vector2(52, 0); _fps.HorizontalAlignment = HorizontalAlignment.Right; _fps.VerticalAlignment = VerticalAlignment.Center; _fps.SizeFlagsVertical = SizeFlags.ShrinkCenter; side.AddChild(_fps); _devBtn = B("", () => { _devOpen ^= true; ShowDev(); }, "bug", "Dev panel: hidden numbers, overlays and tools (F9)", true); side.AddChild(_devBtn); side.MoveChild(_devBtn, 0); side.MoveChild(_fps, 0);
    }
    /// <summary>The button beside the speeds that moves the clock on by an hour, in dev mode only. The sun follows the clock again if the Daylight slider held it.</summary>
    Button _hour;
    void BuildHour(HBoxContainer speeds) { _hour = B("+1 hour", () => { if (!C.Free) return; C.DevHour(); _g.HoldHour = null; ShowClock(); }, null, "Moves the time of day on by one hour. The date, money and growth stay as they are"); _hour.Visible = false; speeds.AddChild(_hour); }
    void ShowHour(bool on) { if (_hour.Visible == on) return; _hour.Visible = on; _top.ResetSize(); /* the bar doesn't get narrower by itself */ }
    /// <summary>At the end of the settings: the code that brings dev mode into the menus.</summary>
    void CodeRow(VBoxContainer v)
    {
        var box = new VBoxContainer(); v.AddChild(box); Fill(); void Fill()
        {
            Wipe(box); if (Settings.Dev) { box.AddChild(Row(L("Dev mode is unlocked", 14, Theme_.Dim), Stretch(), B("Lock it again", () => { Settings.Lock(); Settings.Save(_g); Fill(); }, "close"))); return; }
            var e = new LineEdit { PlaceholderText = "Unlock code", Secret = true, MaxLength = 60, CustomMinimumSize = new Vector2(200, 0) }; Button ok = null; async void Done() { if (e.Text.Trim() == "" || ok.Disabled) return; ok.Disabled = true; string t = e.Text; string key = await System.Threading.Tasks.Task.Run(() => Settings.DevKey(t)); if (!IsInstanceValid(box)) return; ok.Disabled = false; if (!Settings.Unlock(key)) { Toast("That code does nothing", 0); return; } Settings.Save(_g); Toast("Dev mode is unlocked. It is in the menu and on F10", 1); Fill(); }
            ok = B("OK", Done); e.TextSubmitted += _ => Done(); box.AddChild(Row(e, ok));
        }
    }
    public void ToggleDevPanel() { if (!C.Free) return; _devOpen ^= true; ShowDev(); }
    void ShowDev()
    {
        if (_devBtn == null) return; bool free = C?.Free == true; ShowHour(free); _fps.Visible = _devBtn.Visible = free; _devBtn.SetPressedNoSignal(_devOpen && free); if (_dev != null) { _dev.QueueFree(); _dev = null; } _devRows.Clear(); if (!free || !_devOpen) { if (_leftBox != null) _leftBox.Visible = true; return; } if (_leftBox != null) _leftBox.Visible = false;
        _dev = new PanelContainer { Position = new Vector2(14, 84), CustomMinimumSize = new Vector2(392, 0), MouseForcePassScrollEvents = false }; AddChild(_dev); var v = new VBoxContainer(); v.AddThemeConstantOverride("separation", 5); _dev.AddChild(v); v.AddChild(Row(L("Dev", 16, null, true), Stretch(), B("", () => { _devOpen = false; ShowDev(); }, "close", "Close (F9)")));
        var f = new HFlowContainer(); v.AddChild(f); void T(string n, Func<bool> get, Action<bool> set, string tip) { var b = B(n, () => { }, null, tip, true); b.ButtonPressed = get(); b.Toggled += x => set(x); f.AddChild(b); }
        T("Zones", () => _g.DevZones, x => _g.DevZones = x, "Borders of every neighborhood, which are the zones the equations work with"); T("Paths between them", () => _g.DevLinks, x => _g.DevLinks = x, "The roads people take between zones, with trips a day, minutes and distance. Click a zone to see only its own"); T("Roads", () => _g.DevRoads, x => _g.DevRoads = x, "Raw numbers on every road near by"); T("Intersections", () => _g.DevFull, x => { _g.DevFull = x; if (x) { var l = C.Net.Nodes.Values.Where(n => n.Legs.Length > 2).ToList(); Toast($"{l.Count(n => n.Factor > 1)} red, {l.Count(n => n.Factor is >= 0.75f and <= 1)} yellow, {l.Count(n => n.Factor < 0.75f)} green", 0); } }, "Colors every intersection by how full it is right now: green under 0.75, yellow from 0.75 to 1, red over 1, which means more traffic arrives than it can let through"); T("Junction numbers", () => _g.DevNodes, x => _g.DevNodes = x, "Raw numbers of every junction near by: how full it is, and the timing of its lights"); T("Buildings", () => _g.DevBlds, x => _g.DevBlds = x, "What each building is, its level, and how much it wants to be there"); T("Comparison", () => _g.View == DataView.Hoods, x => _g.SetView(x ? DataView.Hoods : DataView.None), "Zones colored by any of their numbers");
        if (_g.Party.Hosting) T("Guests count traffic", () => C.GuestsCount, x => { C.GuestsCount = x; if (!x) C.StartTraffic(); }, "Off: this computer counts the traffic and sends the result, so everybody sees the same numbers and the others have little to do. On: every computer counts it by itself. Less is sent, but the others work harder and their numbers can differ a little");
        v.AddChild(new HSeparator()); f = new HFlowContainer(); v.AddChild(f); void Do(string n, Action a, string tip) { var b = B(n, () => { a(); Sfx.Play("click"); }, null, tip); f.AddChild(b); }
        Do("Next month", () => C.DevMonth(), "Runs the city to the end of the month at once"); Do("Traffic now", () => C.DevTraffic(), "Works out all trips again"); Do("Redraw zones", () => C.DevReshape(), "Lets the borders settle at once instead of a step every few days"); Do("Fire", () => { if (_g.SelB != null) C.Ignite(_g.SelB); else Toast("Click a building first", 0); }, "Sets the selected building on fire"); Do("Crash", () => { if (_g.SelE != null) C.DevCrash(_g.SelE); else Toast("Click a road first", 0); }, "A crash on the selected road"); Do("Level up", () => { if (_g.SelB != null) C.DevLevel(_g.SelB, 1); else Toast("Click a building first", 0); }, "Selected building"); Do("Level down", () => { if (_g.SelB != null) C.DevLevel(_g.SelB, -1); else Toast("Click a building first", 0); }, "Selected building"); Do("Wear out roads", () => C.DevWear(0.9f), "Every street, to see what neglect does"); Do("Mend roads", () => C.DevWear(0), "Every street like new"); Do("Finish building", () => C.FinishAll(), "Everything under construction");
        v.AddChild(new HSeparator()); var tabs = new HBoxContainer(); v.AddChild(tabs); string[] tn = { "Selected", "City", "Speed" }; for (int i = 0; i < 3; i++) { int k = i; var b = B(tn[i], () => { _devTab = k; ShowDev(); }, null, null, true); b.ButtonPressed = _devTab == i; tabs.AddChild(b); }
        var s = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, CustomMinimumSize = new Vector2(370, Math.Clamp(Size.Y - 84 - 420, 140, 420)) }; v.AddChild(s); _devFacts = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill }; _devFacts.AddThemeConstantOverride("separation", 1); s.AddChild(_devFacts); _devTick = 0;
    }
    VBoxContainer _leftBox;
    void DevFrame(double delta)
    {
        if (C == null || _fps == null || !C.Free) return; _worst = Math.Max(_worst * 0.98, delta * 1000); if ((_devTick -= delta) > 0) return; _devTick = 0.5; _fps.Text = $"{1000 / Math.Max(1, _g.FrameMs):0} fps"; _fps.AddThemeColorOverride("font_color", _g.FrameMs < 20 ? Theme_.Good : _g.FrameMs < 40 ? Theme_.Warn : Theme_.Bad); if (_dev == null) return;
        IEnumerable<(string k, string v)> facts = _devTab == 1 ? C.DevCity() : _devTab == 2 ? Speed() : _g.SelB != null ? C.DevOf(_g.SelB) : _g.SelE != null ? C.DevOf(_g.SelE) : _g.SelH != null ? C.DevOf(_g.SelH) : new[] { ("Nothing selected", "click a building, a road or a zone") }; int n = 0; foreach (var (k, x) in facts)
        {
            if (n == _devRows.Count) { var a = L("", 12, Theme_.Dim); a.CustomMinimumSize = new Vector2(132, 0); a.SizeFlagsVertical = SizeFlags.ShrinkBegin; var b = L("", 12, null, false, true); _devFacts.AddChild(Row(a, b)); _devRows.Add((a, b)); } var (kl, vl) = _devRows[n++]; if (kl.Text != k) kl.Text = k; if (vl.Text != x) vl.Text = x; ((Control)kl.GetParent()).Visible = true;
        }
        for (; n < _devRows.Count; n++) ((Control)_devRows[n].k.GetParent()).Visible = false;
    }
    IEnumerable<(string, string)> Speed()
    {
        ulong I(RenderingServer.RenderingInfo i) => RenderingServer.GetRenderingInfo(i); yield return ("Frame, worst lately", $"{_g.FrameMs:0.0} ms, {_worst:0} ms"); yield return ("Simulation", $"{_g.SimMs:0.00} ms a frame, worst lately {_g.SimWorst:0.0}"); yield return ("Traffic run", $"{C.Traffic.Millis:0} ms, on another thread"); yield return ("Cars and people", $"{Life.StepMs:0.00} ms: {_g.Life.Cars.Count} driving, {_g.Life.Walkers.Count} walking"); yield return ("Graphics", $"{Gfx.Preset}, {RenderingServer.GetVideoAdapterName()}"); yield return ("Drawn this frame", $"{I(RenderingServer.RenderingInfo.TotalDrawCallsInFrame):N0} batches, {I(RenderingServer.RenderingInfo.TotalPrimitivesInFrame) / 1e6:0.00} million triangles"); yield return ("Video memory", $"{I(RenderingServer.RenderingInfo.VideoMemUsed) / 1048576.0:N0} MB"); yield return ("Memory", $"{OS.GetStaticMemoryUsage() / 1048576.0:N0} MB engine, {GC.GetTotalMemory(false) / 1048576.0:N0} MB game"); yield return ("Camera", $"{_g.Rig.ShownFocus.X:0}, {_g.Rig.ShownFocus.Z:0}, {Units.Len(_g.Rig.Shown)} away");
    }
}
