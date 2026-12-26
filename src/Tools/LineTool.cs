using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Draws a transit line stop by stop, and changes it later: click to add, click a stop to take it out, pull one to move it.</summary>
public sealed class LineTool : ITool
{
    readonly City _c; readonly Action<string, int> _toast; public TransitKind Kind = TransitKind.Bus; public MyLine Line; /* still drawing: new stops go to the end */ bool _drawing; Vector2 _p; LineStop _spot; string _why; int _over = -1, _drag = -1; bool _ui, _pulled; readonly List<Vector3> _pts = new();
    public LineTool(City c, Action<string, int> toast) { _c = c; _toast = toast; }
    public string Hint => Line == null ? $"Click the first stop of the new {City.KindName(Kind).ToLower()} line.  {(_left.Count > 0 ? "Orange rings: the most people and jobs no stop reaches yet" : _c.Population > 100 ? "Everybody already has a stop near by" : "")}" : _drawing ? "Click the next stop.  Click the first one again for a loop.  Enter or right-click when done, Backspace takes one back" : "Click to add a stop, click a stop to take it out, pull one to move it.  Right-click when done";
    public void Start(TransitKind k) { Kind = k; Line = null; _drawing = false; } public void Edit(MyLine l) { Kind = l.Kind; Line = l; _drawing = false; }
    public void Enter() { Count(); } public void Exit() { Finish(); } void Finish() { if (Line != null && Line.Stops.Count < 2) _c.DropLine(Line); Line = null; _drawing = false; _drag = -1; }
    public bool Cancel() { if (Line == null) return false; bool done = Line.Stops.Count > 1; var l = Line; Finish(); if (done) _toast(l.Trouble == null ? $"{l.Name} runs, {l.Stops.Count} stops" : $"{l.Name}: {l.Trouble}", l.Trouble == null ? 1 : 2); return true; }
    public bool Key(Key k) { if (k is Godot.Key.Enter or Godot.Key.KpEnter && Line != null) { Cancel(); return true; } if (k == Godot.Key.Backspace && Line != null) { TakeBack(); return true; } return false; }
    public bool TakeBack() { if (Line == null || Line.Stops.Count == 0) return false; Line.Stops.RemoveAt(Line.Stops.Count - 1); if (Line.Stops.Count == 0) { _c.DropLine(Line); Line = null; _drawing = false; } else _c.LineChanged(); return true; }
    public void Hover(Vector2 p, bool overUi)
    {
        _ui = overUi; _p = p; if (Line != null && !_c.MyLines.Contains(Line)) { Line = null; _drawing = false; } _spot = overUi ? null : _c.StopAt(Kind, p, out _why); _over = -1; if (Line != null && !overUi) for (int i = 0; i < Line.Stops.Count; i++) if (Line.Stops[i].At.DistanceTo(p) < (Kind is TransitKind.Train or TransitKind.Subway ? 40 : 16)) { _over = i; break; } if (_drag >= 0 && _spot != null && _spot.P.DistanceTo(Line.Stops[_drag].At) > 18) _pulled = true;
    }
    public void Click(Vector2 p, bool pressed)
    {
        if (!pressed)
        {
            if (_drag < 0) return; int d = _drag; _drag = -1; if (Line == null || d >= Line.Stops.Count) return; if (_pulled) { if (_spot != null) { Line.Stops[d] = _spot; _c.LineChanged(); Sfx.Play("click"); } return; } if (Line.Stops.Count > 2) { Line.Stops.RemoveAt(d); _c.LineChanged(); Sfx.Play("bulldoze"); } else _toast("A line needs two stops. Delete it in the Lines window", 0); return;
        }
        if (_ui) return; if (_over >= 0 && Line != null) { if (_drawing) { if (_over == 0 && Line.Stops.Count > 2) { Line.Loop = true; _c.LineChanged(); Sfx.Play("build"); Cancel(); } return; } _drag = _over; _pulled = false; return; }
        if (_spot == null) { _toast(_why ?? "Nothing to stop at here", 0); Sfx.Play("deny"); return; } if (Line == null) { Line = _c.NewLine(Kind); _drawing = true; } Line.Stops.Insert(_drawing ? Line.Stops.Count : Slot(_spot.P), _spot); _c.LineChanged(); Sfx.Play("click"); if (Line.Trouble != null && Line.Stops.Count > 1 && !Line.Trouble.StartsWith("Needs")) _toast(Line.Trouble, 2);
    }
    /// <summary>Where in the order a new stop costs the least detour.</summary>
    int Slot(Vector2 p) { var s = Line.Stops; int best = s.Count; float bd = Line.Loop ? s[^1].P.DistanceTo(p) + p.DistanceTo(s[0].P) - s[^1].P.DistanceTo(s[0].P) : s[^1].P.DistanceTo(p); if (!Line.Loop && s[0].P.DistanceTo(p) < bd) { bd = s[0].P.DistanceTo(p); best = 0; } for (int i = 1; i < s.Count; i++) { float d = s[i - 1].P.DistanceTo(p) + p.DistanceTo(s[i].P) - s[i - 1].P.DistanceTo(s[i].P); if (d < bd) { bd = d; best = i; } } return best; }
    /// <summary>People and jobs that no stop of any kind reaches on foot, in squares of 160 m, and who lives and works within reach of the line in hand.</summary>
    readonly List<(Vector2 p, float n)> _left = new(); (int v, double t) _leftFor = (-1, -9); int _homes, _jobs, _moreHomes, _moreJobs; string _countFor = "";
    void Count()
    {
        if (_leftFor.v != _c.LinesVersion || Math.Abs(_c.Day - _leftFor.t) > 2)
        {
            _leftFor = (_c.LinesVersion, _c.Day); _left.Clear(); var at = new Dictionary<(int, int), (Vector2 s, float n)>(); var stops = _c.Stops.Select(s => (P: s.P, r: City.CircleOf(s.Kind))).Concat(_c.MyLines.SelectMany(l => l.Stops.Where(s => !s.Lost).Select(s => (P: s.P, r: City.CircleOf(l.Kind))))).ToArray();
            foreach (var b in _c.Buildings.Values) { float n = b.Count; if (n < 1 || Array.Exists(stops, s => s.P.DistanceSquaredTo(b.Center) < s.r * s.r)) continue; var k = ((int)(b.Center.X / 160), (int)(b.Center.Y / 160)); var (sum, m) = at.GetValueOrDefault(k); at[k] = (sum + b.Center * n, m + n); }
            foreach (var (s, n) in at.Values.OrderByDescending(v => v.n).Where(v => v.n > 25).Take(24)) _left.Add((s / n, n));
        }
        string key = $"{_c.LinesVersion}|{Line?.Id}|{Line?.Stops.Count}|{(_spot == null || _over >= 0 ? default : _spot.P)}"; if (key == _countFor) return; _countFor = key; _homes = _jobs = _moreHomes = _moreJobs = 0; float r = City.CircleOf(Kind); r *= r; var own = Line?.Stops.Select(s => s.P).ToArray() ?? Array.Empty<Vector2>(); Vector2? next = _spot != null && _over < 0 ? _spot.P : null;
        foreach (var b in _c.Buildings.Values) { int n = b.Count; if (n < 1) continue; if (Array.Exists(own, p => p.DistanceSquaredTo(b.Center) < r)) { if (b.IsHome) _homes += n; else _jobs += n; } else if (next is { } q && q.DistanceSquaredTo(b.Center) < r) { if (b.IsHome) _moreHomes += n; else _moreJobs += n; } }
    }
    static (Vector2 p, TransitKind k, double day, int people, int jobs) _within;
    /// <summary>Who lives and who works inside the circle of a stop or station at this spot, counted anew when it moves.</summary>
    public static (int people, int jobs) Within(City c, Vector2 p, TransitKind k)
    {
        if (_within.p == p && _within.k == k && _within.day == c.Day) return (_within.people, _within.jobs); float r = City.CircleOf(k); r *= r; int people = 0, jobs = 0; foreach (var b in c.Buildings.Values) if (b.Count > 0 && b.Center.DistanceSquaredTo(p) < r) { if (b.IsHome) people += b.Count; else jobs += b.Count; } _within = (p, k, c.Day, people, jobs); return (people, jobs);
    }
    /// <summary>The same in words, homes and jobs apart.</summary>
    public static string InReach(City c, Vector2 p, TransitKind k) { var (people, jobs) = Within(c, p, k); return people + jobs == 0 ? "Nobody lives or works within reach" : $"In reach:  {people:N0} {(people == 1 ? "person" : "people")} at home    {jobs:N0} {(jobs == 1 ? "job" : "jobs")}"; }
    /// <summary>How far people walk to this kind of stop, in words.</summary>
    public static string Foot(TransitKind k) => $"{Units.Len(City.ReachOf(k))} to {(k switch { TransitKind.Train => "a train", TransitKind.Subway => "the subway", TransitKind.Streetcar => "a streetcar", _ => "a bus" })}, about {City.ReachOf(k) / City.OnFoot / 60:0} min";
    /// <summary>The round reach of a stop, laid on the ground.</summary>
    void Reach(Overlay o, Vector2 p, Color col) { float r = City.CircleOf(Kind); var l = new List<Vector3>(); for (int i = 0; i <= 64; i++) { var q = p + Curve2.Unit(i * MathF.Tau / 64) * r; l.Add(new(q.X, Math.Max(_c.Hf.Sample(q.X, q.Y), 0) + 1, q.Y)); } o.Poly3(l, col, 1.4f); }

    public void DrawOverlay(Overlay o)
    {
        if (Kind == TransitKind.Streetcar) RoadTool.Flow(o, _c);
        Count(); foreach (var (p, n) in _left) o.Ring(new Vector3(p.X, Math.Max(_c.Hf.Sample(p.X, p.Y), 0) + 2, p.Y), Math.Clamp(MathF.Sqrt(n) * 2.6f, 18, 95), new Color(1f, 0.60f, 0.20f, 0.95f), 4); if (Line != null) foreach (var s in Line.Stops) Reach(o, s.At, new Color(1, 1, 1, 0.28f));
        if (!_ui && _spot != null && _over < 0) { Reach(o, _spot.P, new Color(0.45f, 0.8f, 1f, 0.7f)); o.Label(new Vector3(_spot.P.X, _spot.Y + 3, _spot.P.Y), _moreHomes + _moreJobs > 0 ? $"+{_moreHomes:N0} {(_moreHomes == 1 ? "person" : "people")} at home    +{_moreJobs:N0} {(_moreJobs == 1 ? "job" : "jobs")}" : "Reaches nobody new", _moreHomes + _moreJobs > 0 ? new Color(0.6f, 1f, 0.7f) : new Color(1, 0.8f, 0.7f), new Vector2(18, 16), 13); o.Label(new Vector3(_spot.P.X, _spot.Y + 3, _spot.P.Y), $"Who lives inside the blue circle can walk here: up to {Foot(Kind)}", new Color(0.7f, 0.9f, 1f), new Vector2(18, 38), 13); }
        Vector3 V(LineStop s, float up = 2) => new(s.At.X, s.AtY + up, s.At.Y); var col = RailRenderer.LineColor(Line?.Paint ?? 0).Lightened(0.15f); if (Line != null)
        {
            for (int i = 0; i < Line.Stops.Count; i++) { var s = Line.Stops[i]; if (i == _drag && _pulled) continue; bool hot = i == _over; o.Ring(V(s), hot ? 13 : 10, s.Lost ? new Color(1, 0.4f, 0.3f) : hot ? Colors.White : col, 4); o.Label(V(s, 7), $"{i + 1}{(hot ? _drawing ? i == 0 && Line.Stops.Count > 2 ? "  close the loop" : "" : "  click to take out, pull to move" : "")}", Colors.White, new Vector2(0, -8), 13); }
            if (_drawing && _spot != null && _over < 0) o.Line3(V(Line.Stops[^1]), V(_spot), new Color(col, 0.7f), 3, true); if (_drag >= 0 && _pulled && _spot != null) o.Ring(V(_spot), 13, Colors.White, 4);
            if (Line.Stops.Count > 0) { var at = V(Line.Stops[^1], 16); o.Label(at, Line.Trouble != null && Line.Stops.Count > 1 ? $"{Line.Name}: {Line.Trouble}" : Line.Runs is { } r ? $"{Line.Name}    {Units.Len(r.Length / (r.Ring ? 1 : 2))}, {r.Vehicles} {(r.Vehicles == 1 ? "vehicle" : "vehicles")}, one every {Math.Max(1, r.Headway / 60):0} min, round trip {r.Trip / 60:0} min" : Line.Name, Line.Trouble != null && Line.Stops.Count > 1 ? new Color(1, 0.7f, 0.6f) : Colors.White, new Vector2(20, -46), 13); if (Line.Stops.Count > 1) o.Label(at, $"{_homes:N0} people and {_jobs:N0} jobs in reach", new Color(0.6f, 1f, 0.7f), new Vector2(20, -20), 13); }
        }
        if (_ui || _over >= 0) return; if (_spot != null) { o.Ring(V(_spot), 11, Colors.White, 3); if (Kind is TransitKind.Train or TransitKind.Subway && _c.Buildings.TryGetValue(_spot.B, out var b)) o.Label(V(_spot, 10), b.Name ?? "Station", Colors.White, new Vector2(16, -20)); } else if (_why != null) o.Label(new Vector3(_p.X, Math.Max(_c.Hf.Sample(_p.X, _p.Y), 0) + 1, _p.Y), _why, new Color(1, 0.8f, 0.7f), new Vector2(18, -22), 13);
        // Places to call at, so nobody has to guess.
        if (Kind is TransitKind.Train or TransitKind.Subway) foreach (var q in _c.Buildings.Values) if (q.Civic?.Stop is { } k && City.KindOf(k) == Kind) o.Ring(new Vector3(q.Center.X, q.Y + 1, q.Center.Y), 26, new Color(1, 1, 1, 0.4f), 2);
    }
}

/// <summary>The window with all lines, and the cards that start new ones.</summary>
public partial class Hud
{
    static string KindIcon(TransitKind k) => k switch { TransitKind.Train => "train", TransitKind.Subway => "subway", TransitKind.Streetcar => "tram", _ => "bus" };
    void DrawLine(TransitKind k) { _open = "Transit"; _g.LineT.Start(k); _g.SetTool(null); _g.SetTool(_g.LineT); _open = "Transit"; _built = null; RefreshTool(); }
    void LineCards(HBoxContainer cards)
    {
        foreach (var k in new[] { TransitKind.Train, TransitKind.Subway, TransitKind.Streetcar, TransitKind.Bus }) { var q = k; string need = k switch { TransitKind.Bus => "Needs a bus depot. Stops can be on any street.", TransitKind.Streetcar => "Needs a streetcar depot, and rails in the streets it runs on.", TransitKind.Subway => "Between subway stations whose tunnels are joined.", _ => "Between train stations whose tracks are joined." }; cards.AddChild(Card("line", City.KindName(k) + " line", C.OwnLines(k) ? $"{C.MyLines.Count(l => l.Kind == k)} of yours" : "draw one", $"Click its stops in order. {need} People walk up to {LineTool.Foot(k)}.", () => DrawLine(q), _g.Tool == _g.LineT && _g.LineT.Kind == k)); }
        cards.AddChild(Card("layers", "All lines", null, "Riders, vehicles, crowding, names and colors of every line", OpenLines, false));
    }
    void OpenLines()
    {
        var v = Window("Transit lines", 980); v.AddChild(L($"{C.RailRiders + C.BusRidersAll:N0} riders a day. {(C.Traffic.BusShare + C.Traffic.RailShare) * 100:0}% of all trips. Lines cost {Cash(C.TransitMoney().cost)} a month to run and bring in {Cash(C.TransitMoney().fares)} in fares.", 14, Theme_.Dim)); foreach (var (k, d, w) in new[] { (TransitKind.Bus, "bus depot", "buses"), (TransitKind.Streetcar, "streetcar depot", "streetcars") }) { var (now, most) = C.FleetOf(k); if (most > 0 && now >= most) v.AddChild(L($"All {most} {w} are out. Build another {d} to run more of them.", 14, C.Lines.Any(l => l.Kind == k && C.CrowdOn(l).full > 0.85f) ? Theme_.Warn : Theme_.Dim)); } var s = new ScrollContainer { CustomMinimumSize = new Vector2(950, 400), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled }; v.AddChild(s); var box = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill }; s.AddChild(box);
        Control Cell(Control c, float w) { c.CustomMinimumSize = new Vector2(w, 0); return c; } var head = new HBoxContainer(); head.AddThemeConstantOverride("separation", 8); foreach (var (t, w) in new[] { ("", 30f), ("Name", 176), ("Stops", 104), ("Riders a day", 92), ("Fullest", 66), ("Vehicles", 128), ("One every", 74), ("", 200) }) head.AddChild(Cell(L(t, 13, Theme_.Dim), w)); box.AddChild(head);
        foreach (var l in C.MyLines) { var m = l; Add(m, m.Runs, m.Name); } foreach (var l in C.Lines.Where(l => l.Mine == null || l.Mine.Auto).ToList()) Add(null, l, l.Name); if (C.Lines.Count + C.MyLines.Count == 0) box.AddChild(L("No lines yet. Nothing runs until you draw a line: start one below.", 14, Theme_.Dim)); var row = new HBoxContainer(); v.AddChild(row); foreach (var k in new[] { TransitKind.Train, TransitKind.Subway, TransitKind.Streetcar, TransitKind.Bus }) { var q = k; row.AddChild(B($"New {City.KindName(k).ToLower()} line", () => { CloseWindow(); DrawLine(q); }, KindIcon(k))); } row.AddChild(Stretch()); row.AddChild(B("Show on the map", () => { CloseWindow(); _g.SetView(DataView.Transit); }, "eye"));
        void Add(MyLine m, TransitLine run, string name)
        {
            var kind = m?.Kind ?? run.Kind; TransitLine Now() => m != null ? m.Runs : C.Lines.Contains(run) ? run : C.Lines.FirstOrDefault(x => x.Kind == kind && x.Name == name); var r = new HBoxContainer(); r.AddThemeConstantOverride("separation", 8); box.AddChild(r); var sw = new Button { FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(30, 28), TooltipText = m != null ? "Change its color" : City.KindName(kind) }; var ic = new Icon(KindIcon(kind), 18); sw.AddChild(ic); ic.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect, LayoutPresetMode.Minsize, 5); void Tint(byte p) { var c = RailRenderer.LineColor(p); foreach (string st in new[] { "normal", "hover", "pressed" }) sw.AddThemeStyleboxOverride(st, Theme_.Box(st == "hover" ? c.Lightened(0.15f) : c, 6, 0, 0)); } Tint(m?.Paint ?? run.Paint); sw.Pressed += () => { if (m == null) return; m.Paint = (byte)((m.Paint + 1) % 8); Tint(m.Paint); C.LineChanged(); }; r.AddChild(sw);
            if (m != null) { var e = new LineEdit { Text = m.Name, CustomMinimumSize = new Vector2(176, 0) }; e.TextChanged += t => { m.Name = t; if (m.Runs != null) m.Runs.Name = t; }; r.AddChild(e); } else r.AddChild(Cell(L(name, 14), 176));
            Label T(float w, Func<string> f, Func<Color> c = null) { var l = L("", 14); l.ClipText = true; l.SizeFlagsVertical = SizeFlags.ShrinkCenter; Cell(l, w); _live.Add(() => { l.Text = f(); if (c != null) l.AddThemeColorOverride("font_color", c()); }); r.AddChild(l); return l; }
            T(104, () => m?.Trouble is { } bad ? m.Paused ? bad : "Not running" : Now() is { } x ? $"{x.Stops.Count}, {Units.Len(x.Length / (m?.Loop == true ? 1 : 2))}" : "", () => m?.Trouble != null ? Theme_.Warn : Theme_.Text).TooltipText = m?.Trouble ?? ""; T(92, () => $"{Now()?.Riders ?? 0:N0}"); T(66, () => Now() is { } x ? $"{C.CrowdOn(x).full * 100:0}%" : "", () => Now() is { } x && C.CrowdOn(x).full > 1 ? Theme_.Bad : Now() is { } y && C.CrowdOn(y).full > 0.85f ? Theme_.Warn : Theme_.Text);
            if (m != null) { var w = new HBoxContainer { CustomMinimumSize = new Vector2(128, 0) }; w.AddChild(B("-", () => { m.Vehicles = Math.Max(0, (m.Vehicles == 0 ? m.Runs?.Vehicles ?? 1 : m.Vehicles) - 1); C.LineChanged(); }, null, "Fewer. Down to none lets the line decide by itself")); var n = L("", 14); n.CustomMinimumSize = new Vector2(52, 0); n.HorizontalAlignment = HorizontalAlignment.Center; _live.Add(() => n.Text = m.Vehicles == 0 ? $"{m.Runs?.Vehicles ?? 0} auto" : $"{m.Runs?.Vehicles ?? m.Vehicles}"); w.AddChild(n); w.AddChild(B("+", () => { m.Vehicles = Math.Min(40, (m.Vehicles == 0 ? m.Runs?.Vehicles ?? 0 : m.Vehicles) + 1); C.LineChanged(); }, null, $"One more costs {Cash(City.VehicleCost(kind) * C.Here.Pay * C.CostScale * C.Prices)} a month")); r.AddChild(w); } else T(128, () => $"{Now()?.Vehicles ?? 0}, by itself");
            T(74, () => Now() is { Vehicles: > 0 } x ? $"{Math.Max(1, x.Headway / 60):0.#} min" : ""); if (m != null) { r.AddChild(B("Stops", () => { CloseWindow(); _open = "Transit"; _g.SetTool(null); _g.LineT.Edit(m); _g.SetTool(_g.LineT); _open = "Transit"; _built = null; RefreshTool(); }, null, "Add, move or take out stops on the map")); var pa = B("Pause", () => { }, null, "Stops running and costs nothing until you start it again", true); pa.ButtonPressed = m.Paused; pa.Toggled += x => { m.Paused = x; C.LineChanged(); }; r.AddChild(pa); r.AddChild(B("", () => { C.DropLine(m); OpenLines(); }, "close", "Delete the line")); } r.AddChild(B("", () => { if (Now() is { Stops.Count: > 0 } x) { CloseWindow(); _g.SetView(DataView.Transit); var p = x.Stops[x.Stops.Count / 2]; _g.Rig.GoTo(new Vector3(p.P.X, 0, p.P.Y), Math.Clamp(x.Length * 0.4f, 500, 3000)); } }, "eye", "Show it")); if (m is { Trouble: { } why, Paused: false }) { var no = Row(Gap(0), L($"{why}. Until that changes the line stands still and costs nothing.", 13, Theme_.Warn), Stretch(), B("Delete this line", () => { C.DropLine(m); OpenLines(); }, "close")); ((Control)no.GetChild(0)).CustomMinimumSize = new Vector2(34, 0); box.AddChild(no); }
        }
    }
}
