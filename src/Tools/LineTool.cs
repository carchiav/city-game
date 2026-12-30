using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// Draws a transit line: click where people should get on, and the way there, rails, stations and the depot come with it. Changes one too: pull a stop or the route, click the route for one more stop,
/// click a stop to take it out. What a stop needs is worked out in LineDraw.cs, who would ride in LineGuess.cs.
/// </summary>
public sealed class LineTool : ITool
{
    readonly City _c; readonly Action<string, int> _toast; public TransitKind Kind = TransitKind.Bus; public MyLine Line; public BuildingView View; /* the first stop of a new line: nothing is built before the second */ LineStep _first, _began; /* new stops go to the end */ bool _drawing;
    Vector2 _p, _planned = new(-1e6f, 0); LineStep _step; int _at, _plannedFor; bool _swap, _ui, _pulled; int _over = -1, _drag = -1, _into = -1; (MyLine l, int at, bool stop)? _grab; Vector2 _down; bool _pressed; string _told, _hint; /// <summary>The line of help changed.</summary>
    public event Action Changed; readonly List<Vector3> _pts = new(); readonly MeshInstance3D[] _models = new MeshInstance3D[3];
    public LineTool(City c, Action<string, int> toast) { _c = c; _toast = toast; }
    bool Rail => Kind is TransitKind.Train or TransitKind.Subway; int Have => Line?.Stops.Count ?? (_first != null ? 1 : 0); /// <summary>For tests: what a click here would do.</summary>
    public LineStep Next => _step;
    public string Hint => Have == 0 ? $"Click where people should get on.{(_c.OwnLines(Kind) ? "  Pull a stop or a route to change a line." : "")}{(_left.Count > 0 ? "  Orange: people and jobs without a stop" : "")}" : _drawing ? Have < 3 ? "Click the next stop.  Right-click when done" : "Click the next stop.  Right-click when done, or click the first stop to close the loop" : "Click the route to add a stop.  Click a stop to take it out, pull it to move it.  Right-click when done";
    public void Start(TransitKind k) { Finish(); Kind = k; } public void Edit(MyLine l) { Finish(); Kind = l.Kind; Line = l; }
    public void Enter() { Count(); } public void Exit() { Finish(); foreach (var m in _models) if (m != null && GodotObject.IsInstanceValid(m)) m.Visible = false; }
    void Finish() { Line = null; _first = _began = _step = null; _drawing = _pressed = _pulled = false; _drag = _into = _over = -1; _grab = null; _told = null; _planned = new(-1e6f, 0); }
    public bool Cancel() { if (Have == 0) return false; var l = Line; Finish(); if (l != null) _toast(l.Trouble == null ? $"{l.Name} runs, {l.Stops.Count} stops" : City.OnlyWaits(l) ? $"{l.Name} {char.ToLower(l.Trouble[0])}{l.Trouble[1..]}" : $"{l.Name}: {l.Trouble}", l.Trouble == null || City.OnlyWaits(l) ? 1 : 2); return true; }
    public bool Key(Key k) { if (k is Godot.Key.Enter or Godot.Key.KpEnter && Have > 0) { Cancel(); return true; } if (k == Godot.Key.Backspace && Have > 0) { TakeBack(); return true; } return false; }
    public bool TakeBack()
    {
        if (_first != null) { Finish(); return true; } if (Line == null || _c.LastStep is not { } u || !u.LineWas.Exists(w => w.was.Id == Line.Id)) return false; _planned = new(-1e6f, 0);
        if (_c.Undo() == "changed") _toast("Somebody has changed this line since, so it stays", 0); if (!_c.MyLines.Contains(Line)) { Line = null; _first = _drawing ? _began : null; _drawing = _first != null; } return true;
    }
    public void Hover(Vector2 p, bool overUi)
    {
        _ui = overUi; _p = p; if (Line != null && !_c.MyLines.Contains(Line)) Finish(); _over = -1; if (overUi) { _step = null; _planned = new(-1e6f, 0); return; }
        if (Line != null) for (int i = 0; i < Line.Stops.Count; i++) if (Line.Stops[i].At.DistanceTo(p) < (Rail ? 40 : 16)) { _over = i; break; }
        if (_pressed && !_pulled && _down.DistanceTo(p) > (Rail ? 45 : 18)) { _pulled = true; if (_grab is { } g) { Line = g.l; _drawing = false; if (g.stop) _drag = g.at; else _into = g.at; _grab = null; } }
        Plan(p); if (Hint is var h && h != _hint) { _hint = h; Changed?.Invoke(); }
    }
    /// <summary>What a click or letting go here would do. Asked again only when the pointer has moved a little or the city has changed.</summary>
    void Plan(Vector2 p)
    {
        int now = HashCode.Combine(_c.LinesVersion, _c.RoadsVersion, _c.RailVersion, _drag, _into, _pulled, _over >= 0 && !_pulled, Have); if (_planned.DistanceTo(p) < (Rail ? 6 : 2) && now == _plannedFor) return; _planned = p; _plannedFor = now; _swap = false;
        if (_over >= 0 && !_pulled || _drag >= 0 && !_pulled) { _step = null; return; } if (_drag >= 0) { _swap = true; _at = _drag; } else if (_into >= 0) _at = _into; else if (Line == null || _drawing) _at = Have; else _at = _c.RouteAt(Kind, p, Rail ? 40 : 14, out int on, Line) != null ? on : Slot(p);
        _step = _c.PlanStop(Kind, Line, _first, _at, p, _swap);
    }
    public void Click(Vector2 p, bool pressed)
    {
        if (pressed)
        {
            if (_ui) return; _down = p; _pressed = true; _pulled = false; if (Line != null && _over >= 0) { _drag = _over; return; } if (Have == 0) { _grab = Near(p); return; }
            if (!_drawing) { _into = _at; return; } Put(); return;
        }
        bool was = _pressed, pulled = _pulled; int d = _drag, into = _into; _pressed = _pulled = false; _drag = _into = -1; _grab = null; if (!was) return;
        if (d < 0) { if (Have == 0 || into >= 0) Put(); return; } if (Line == null || d >= Line.Stops.Count) return; if (pulled) { Put(); return; }
        if (_drawing) { if (d == 0 && Line.Stops.Count > 2) { if (_c.CloseLoop(Line, out string no)) { Sfx.Play("build"); Cancel(); } else if (no != null) { _toast(no, 2); Sfx.Play("deny"); } } else if (d == Line.Stops.Count - 1) Cancel(); return; }
        if (Line.Stops.Count > 2) { var l = Line; _c.ChangeLine(l, () => l.Stops.RemoveAt(d)); _planned = new(-1e6f, 0); Sfx.Play("bulldoze"); } else _toast("A line needs two stops. Delete it in the Lines window", 0);
    }
    void Put()
    {
        var s = _step; _planned = new(-1e6f, 0); if (s is not { Ok: true }) { _toast(s?.Error ?? "Nothing to stop at here", 0); Sfx.Play("deny"); return; }
        if (Have == 0) { _first = _began = s; _step = null; _drawing = true; Sfx.Play("click"); return; } if (_c.AddStop(s, Line, _first, _at, _swap, out string why) is not { } l) { _toast(why ?? "Nothing to stop at here", 2); Sfx.Play("deny"); return; }
        Line = l; _first = _step = null; Sfx.Play(s.Builds ? "build" : "click"); if (l.Trouble != null && !City.OnlyWaits(l) && l.Trouble != _told) _toast(_told = l.Trouble, 2);
    }
    /// <summary>The stop or the route of a line of this kind under the pointer, for whoever starts to pull there.</summary>
    (MyLine l, int at, bool stop)? Near(Vector2 p) { float r = Rail ? 40 : 14; foreach (var l in _c.MyLines) if (l.Kind == Kind) for (int i = 0; i < l.Stops.Count; i++) if (!l.Stops[i].Lost && l.Stops[i].At.DistanceTo(p) < r) return (l, i, true); return _c.RouteAt(Kind, p, r, out int at) is { } m ? (m, at, false) : null; }
    /// <summary>Where in the order a new stop costs the least detour. A new station goes to the nearer end.</summary>
    int Slot(Vector2 p) { var s = Line.Stops; if (Rail) return s[0].P.DistanceTo(p) < s[^1].P.DistanceTo(p) ? 0 : s.Count; int best = s.Count; float bd = Line.Loop ? s[^1].P.DistanceTo(p) + p.DistanceTo(s[0].P) - s[^1].P.DistanceTo(s[0].P) : s[^1].P.DistanceTo(p); if (!Line.Loop && s[0].P.DistanceTo(p) < bd) { bd = s[0].P.DistanceTo(p); best = 0; } for (int i = 1; i < s.Count; i++) { float d = s[i - 1].P.DistanceTo(p) + p.DistanceTo(s[i].P) - s[i - 1].P.DistanceTo(s[i].P); if (d < bd) { bd = d; best = i; } } return best; }

    /// <summary>People and jobs that no stop of any kind reaches on foot, in squares of 160 m.</summary>
    readonly List<(Vector2 p, float n)> _left = new(); (int v, double t) _leftFor = (-1, -9);
    void Count()
    {
        if (_leftFor.v == _c.LinesVersion && Math.Abs(_c.Day - _leftFor.t) < 2) return; _leftFor = (_c.LinesVersion, _c.Day); _left.Clear(); var at = new Dictionary<(int, int), (Vector2 s, float n)>(); var stops = _c.Stops.Select(s => (P: s.P, r: City.CircleOf(s.Kind))).Concat(_c.MyLines.SelectMany(l => l.Stops.Where(s => !s.Lost).Select(s => (P: s.P, r: City.CircleOf(l.Kind))))).ToArray();
        foreach (var b in _c.Buildings.Values) { float n = b.Count; if (n < 1 || Array.Exists(stops, s => s.P.DistanceSquaredTo(b.Center) < s.r * s.r)) continue; var k = ((int)(b.Center.X / 160), (int)(b.Center.Y / 160)); var (sum, m) = at.GetValueOrDefault(k); at[k] = (sum + b.Center * n, m + n); }
        foreach (var (s, n) in at.Values.OrderByDescending(v => v.n).Where(v => v.n > 25).Take(24)) _left.Add((s / n, n));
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
    void Reach(Overlay o, Vector2 p, Color col) { float r = City.CircleOf(Kind); var l = new List<Vector3>(); for (int i = 0; i <= 64; i++) { var q = p + Curve2.Unit(i * MathF.Tau / 64) * r; l.Add(new(q.X, Up(q, 1), q.Y)); } o.Poly3(l, col, 1.4f); }
    float Up(Vector2 q, float by) => Math.Max(_c.Hf.Sample(q.X, q.Y), 0) + by;

    // ------------------------------------------------------------ who would ride

    System.Threading.Tasks.Task<LineGuess> _asking, _asIs; (int, int, int, int) _askedFor, _asIsFor, _guessFor; LineGuess _guess, _guessWas;
    /// <summary>One question at a time, and the next one only when the answer is there. The line as it stands is asked about as well, for what the stop adds.</summary>
    LineGuess Guess()
    {
        if (_step is not { Ok: true } s || Have == 0) return null; (int, int, int, int) key = ((int)(s.Stop.P.X / 12), (int)(s.Stop.P.Y / 12), HashCode.Combine(_at, _swap, _c.LinesVersion, (int)Kind), Line?.Id ?? -1), still = (0, 0, _c.LinesVersion, Line?.Id ?? -1);
        if (_asIs is { IsCompleted: true } b) { _guessWas = b.IsCompletedSuccessfully ? b.Result : null; _asIs = null; } if (_asking is { IsCompleted: true } a) { _guess = a.IsCompletedSuccessfully ? a.Result : null; _guessFor = _askedFor; _asking = null; }
        if (Line != null && still != _asIsFor && _asIs == null) { _asIsFor = still; _guessWas = null; _asIs = _c.Guess(Kind, Line, null, 0, false, null); }
        else if (_asking == null && _guessFor != key) { _askedFor = key; _asking = _c.Guess(Kind, Line, _first, _at, _swap, s); if (_asking == null) { _guess = null; _guessFor = key; } } return _guess;
    }
    /// <summary>A guess is not told to the last person.</summary>
    static float Rough(float n) { float a = MathF.Abs(n), to = a < 200 ? 10 : a < 2000 ? 50 : a < 20000 ? 500 : 5000; return MathF.Round(n / to) * to; }
    string Says(LineGuess g)
    {
        float n = Rough(g.Riders); if (n < 10) return "Hardly anybody would ride this"; string more = ""; if (Line != null && _guessWas != null) { float by = Rough(g.Riders - _guessWas.Riders); if (MathF.Abs(by) >= 10) more = by > 0 ? $" (+{by:N0})" : $" (-{-by:N0})"; }
        return $"About {n:N0} riders a day{more}, {(g.Month > 0 ? "costs" : "earns")} {City.Usd(Math.Abs(g.Month))} a month";
    }

    // ------------------------------------------------------------ on the map

    void Way(Overlay o, LineStep s, Color col)
    {
        for (int w = 0; w < s.Ways.Count; w++)
        {
            _pts.Clear(); var way = s.Ways[w]; for (int i = 0; i < way.Count; i++) { var (e, d) = way[i]; float a = i == 0 ? s.From[w] : d == 0 ? 0 : e.Length, b = i == way.Count - 1 ? s.To[w] : d == 0 ? e.Length : 0; int q = e.C.IsArc || e.AnyBridge ? 8 : 1; for (int k = i == 0 ? 0 : 1; k <= q; k++) { var v = e.Pos(Mathf.Lerp(a, b, k / (float)q)); if (e.T.IsSubway) v.Y = Up(new Vector2(v.X, v.Z), 0); _pts.Add(v + Vector3.Up * 1.4f); } } o.Poly3(_pts, col, 5);
        }
        foreach (var t in s.Tracks) { _pts.Clear(); int n = Math.Max(4, (int)(t.Length / 14)); for (int i = 0; i <= n; i++) { var q = t.At(t.Length * i / n, out _); _pts.Add(new Vector3(q.X, t.Type.IsSubway ? Up(q, 2) : Math.Max(t.HeightAt(t.Length * i / n), Up(q, 0)) + 1.4f, q.Y)); } o.Poly3(_pts, col, 5); }
    }
    /// <summary>A building that comes with the stop: its outline, which other players see too, and the model.</summary>
    void Stands(Overlay o, int i, City.Placement pl)
    {
        if (pl != null) { _pts.Clear(); for (int k = 0; k <= 4; k++) _pts.Add(new Vector3(pl.Quad[k % 4].X, pl.Y + 0.6f, pl.Quad[k % 4].Y)); o.Poly3(_pts, new Color(0.6f, 0.9f, 1f, 0.9f), 2.5f); }
        if (View == null) return; if (pl == null) { if (_models[i] != null && GodotObject.IsInstanceValid(_models[i])) _models[i].Visible = false; return; }
        var (w, d) = _c.CivicSize(pl.Def.Look); _models[i] = View.Stand(_models[i], new BuildingSpec(pl.Def.Look, (byte)w, (byte)d, 4, 2, (int)(pl.Quad[0].X * 13 + pl.Quad[0].Y * 7)), pl.Y, pl.Quad, 0.5f, 0);
    }
    public void DrawOverlay(Overlay o)
    {
        if (Kind == TransitKind.Streetcar) RoadTool.Flow(o, _c); Count(); foreach (var (p, n) in _left) o.Ring(new Vector3(p.X, Up(p, 2), p.Y), Math.Clamp(MathF.Sqrt(n) * 2.6f, 18, 95), new Color(1f, 0.60f, 0.20f, 0.95f), 4);
        var col = RailRenderer.LineColor(Line?.Paint ?? _c.NextPaint).Lightened(0.15f); var s = _ui ? null : _step; bool ok = s is { Ok: true }; Stands(o, 0, _first?.Station); Stands(o, 1, ok ? s.Station : null); Stands(o, 2, ok ? s.Depot : null); Vector3 V(LineStop x, float up = 2) => new(x.At.X, x.AtY + up, x.At.Y);
        if (_first != null) { Reach(o, _first.Stop.At, new Color(1, 1, 1, 0.28f)); o.Ring(V(_first.Stop), 10, col, 4); o.Label(V(_first.Stop, 7), "1", Colors.White, new Vector2(0, -26), 13); }
        if (Line != null) for (int i = 0; i < Line.Stops.Count; i++)
        {
            var x = Line.Stops[i]; Reach(o, x.At, new Color(1, 1, 1, 0.28f)); if (i == _drag && _pulled) continue; bool hot = i == _over && _drag < 0, gone = x.Lost && _c.Buildings.GetValueOrDefault(x.B)?.State != BuildState.Construction; o.Ring(V(x), hot ? 13 : 10, gone ? new Color(1, 0.4f, 0.3f) : hot ? Colors.White : col, 4);
            o.Label(V(x, 7), $"{i + 1}{(!hot ? "" : !_drawing ? "  click to take out, pull to move" : i == 0 && Line.Stops.Count > 2 ? "  close the loop" : i == Line.Stops.Count - 1 ? "  end here" : "")}", Colors.White, new Vector2(0, -26), 13);
        }
        if (Line is { Trouble: { } bad } && !City.OnlyWaits(Line)) o.Label(V(Line.Stops[^1], 16), bad, new Color(1, 0.7f, 0.6f), new Vector2(20, -46), 13);
        // Places to call at, so nobody has to guess.
        if (Rail) foreach (var q in _c.Buildings.Values) if (q.Civic?.Stop is { } k && City.KindOf(k) == Kind) o.Ring(new Vector3(q.Center.X, q.Y + 1, q.Center.Y), 26, new Color(1, 1, 1, 0.4f), 2);
        if (s == null) return; if (!ok) { o.Label(new Vector3(_p.X, Up(_p, 1), _p.Y), s.Error, new Color(1, 0.8f, 0.7f), new Vector2(18, -22), 13); return; }
        Reach(o, s.Stop.P, new Color(0.45f, 0.8f, 1f, 0.7f)); o.Ring(V(s.Stop), 11, Colors.White, 4); Way(o, s, new Color(col, 0.8f)); var at = V(s.Stop, 3); int row = 0; void Say(string t, Color c) => o.Label(at, t, c, new Vector2(18, -26 + 24 * row++), 14);
        if (s.Cost > 0) Say($"{City.Usd(s.Cost)} for {s.What(Have == 1 && _first?.Station != null)}{(s.Lost > 0 ? $"    {s.Lost} {(s.Lost == 1 ? "building goes" : "buildings go")}" : "")}", Colors.White);
        if (Have == 0) { var (people, jobs) = Within(_c, s.Stop.P, Kind); Say(people + jobs == 0 ? "Nobody lives or works near here" : $"{people:N0} people and {jobs:N0} jobs near here", new Color(0.6f, 1f, 0.7f)); } else if (Guess() is { } g) Say(Says(g), g.Month > 0 ? Colors.White : new Color(0.6f, 1f, 0.7f));
    }
}

/// <summary>The window with all lines, and the cards that start new ones.</summary>
public partial class Hud
{
    static string KindIcon(TransitKind k) => k switch { TransitKind.Train => "train", TransitKind.Subway => "subway", TransitKind.Streetcar => "tram", _ => "bus" };
    void DrawLine(TransitKind k) { _open = "Transit"; _g.LineT.Start(k); _g.SetTool(null); _g.SetTool(_g.LineT); _open = "Transit"; _built = null; RefreshTool(); }
    void LineCards(HBoxContainer cards)
    {
        foreach (var k in new[] { TransitKind.Train, TransitKind.Subway, TransitKind.Streetcar, TransitKind.Bus }) { var q = k; string comes = k switch { TransitKind.Bus => "The first depot comes with it.", TransitKind.Streetcar => "Rails and the first depot come with it.", TransitKind.Subway => "Stations and tunnels come with it.", _ => "Stations and track come with it." }; cards.AddChild(Card("line", City.KindName(k) + " line", C.OwnLines(k) ? $"{C.MyLines.Count(l => l.Kind == k)} of yours" : "draw one", $"Click where people should get on. {comes} People walk up to {LineTool.Foot(k)}.", () => DrawLine(q), _g.Tool == _g.LineT && _g.LineT.Kind == k)); }
        cards.AddChild(Card("layers", "All lines", null, "Riders, vehicles, crowding, names and colors of every line", OpenLines, false));
    }
    void OpenLines()
    {
        var v = Window("Transit lines", 980); v.AddChild(L($"{C.RailRiders + C.BusRidersAll:N0} riders a day. {(C.Traffic.BusShare + C.Traffic.RailShare) * 100:0}% of all trips. Lines cost {Cash(C.TransitMoney().cost)} a month to run and bring in {Cash(C.TransitMoney().fares)} in fares.", 14, Theme_.Dim)); foreach (var (k, d, w) in new[] { (TransitKind.Bus, "bus depot", "buses"), (TransitKind.Streetcar, "streetcar depot", "streetcars") }) { var (now, most) = C.FleetOf(k); if (most > 0 && now >= most) v.AddChild(L($"All {most} {w} are out. Build another {d} to run more of them.", 14, C.Lines.Any(l => l.Kind == k && C.CrowdOn(l).full > 0.85f) ? Theme_.Warn : Theme_.Dim)); } var s = new ScrollContainer { CustomMinimumSize = new Vector2(950, 400), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled }; v.AddChild(s); var box = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill }; s.AddChild(box);
        Control Cell(Control c, float w) { c.CustomMinimumSize = new Vector2(w, 0); return c; } var head = new HBoxContainer(); head.AddThemeConstantOverride("separation", 8); foreach (var (t, w) in new[] { ("", 30f), ("Name", 156), ("Stops", 104), ("Riders a day", 92), ("State", 92), ("Vehicles", 128), ("One every", 74), ("", 200) }) { var h = Cell(L(t, 13, Theme_.Dim), w); if (t == "State") { h.MouseFilter = MouseFilterEnum.Stop; h = Explain(h, t, () => Meaning[t]); } head.AddChild(h); } box.AddChild(head);
        foreach (var l in C.MyLines) { var m = l; Add(m, m.Runs, m.Name); } foreach (var l in C.Lines.Where(l => l.Mine == null || l.Mine.Auto).ToList()) Add(null, l, l.Name); if (C.Lines.Count + C.MyLines.Count == 0) box.AddChild(L("No lines yet. Nothing runs until you draw a line: start one below.", 14, Theme_.Dim)); var row = new HBoxContainer(); v.AddChild(row); foreach (var k in new[] { TransitKind.Train, TransitKind.Subway, TransitKind.Streetcar, TransitKind.Bus }) { var q = k; row.AddChild(B($"New {City.KindName(k).ToLower()} line", () => { CloseWindow(); DrawLine(q); }, KindIcon(k))); } row.AddChild(Stretch()); row.AddChild(B("Show on the map", () => { CloseWindow(); _g.SetView(DataView.Transit); }, "eye"));
        void Add(MyLine m, TransitLine run, string name)
        {
            var kind = m?.Kind ?? run.Kind; TransitLine Now() => m != null ? m.Runs : C.Lines.Contains(run) ? run : C.Lines.FirstOrDefault(x => x.Kind == kind && x.Name == name); var r = new HBoxContainer(); r.AddThemeConstantOverride("separation", 8); box.AddChild(r); var sw = new Button { FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(30, 28), TooltipText = m != null ? "Change its color" : City.KindName(kind) }; var ic = new Icon(KindIcon(kind), 18); sw.AddChild(ic); ic.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect, LayoutPresetMode.Minsize, 5); void Tint(byte p) { var c = RailRenderer.LineColor(p); foreach (string st in new[] { "normal", "hover", "pressed" }) sw.AddThemeStyleboxOverride(st, Theme_.Box(st == "hover" ? c.Lightened(0.15f) : c, 6, 0, 0)); } Tint(m?.Paint ?? run.Paint); sw.Pressed += () => { if (m == null) return; m.Paint = (byte)((m.Paint + 1) % 8); Tint(m.Paint); C.LineChanged(); }; r.AddChild(sw);
            if (m != null) { var e = new LineEdit { Text = m.Name, CustomMinimumSize = new Vector2(156, 0) }; e.TextChanged += t => { m.Name = t; if (m.Runs != null) m.Runs.Name = t; }; r.AddChild(e); } else r.AddChild(Cell(L(name, 14), 156));
            Label T(float w, Func<string> f, Func<Color> c = null) { var l = L("", 14); l.ClipText = true; l.SizeFlagsVertical = SizeFlags.ShrinkCenter; Cell(l, w); _live.Add(() => { l.Text = f(); if (c != null) l.AddThemeColorOverride("font_color", c()); }); r.AddChild(l); return l; }
            T(104, () => m?.Trouble is { } bad ? m.Paused ? bad : "Not running" : Now() is { } x ? $"{x.Stops.Count}, {Units.Len(x.Length / (m?.Loop == true ? 1 : 2))}" : "", () => m?.Trouble != null ? Theme_.Warn : Theme_.Text).TooltipText = m?.Trouble ?? ""; T(92, () => $"{Now()?.Riders ?? 0:N0}"); var state = Now() is { } y ? C.StateOf(y) : null; T(92, () => state?.Word ?? "", () => state?.Bad > 1 ? Theme_.Bad : state?.Bad > 0 ? Theme_.Warn : Theme_.Text);
            if (m != null) { var w = new HBoxContainer { CustomMinimumSize = new Vector2(128, 0) }; w.AddChild(B("-", () => { m.Vehicles = Math.Max(0, (m.Vehicles == 0 ? m.Runs?.Vehicles ?? 1 : m.Vehicles) - 1); C.LineChanged(); }, null, "Fewer. At none the number is chosen for you")); var n = L("", 14); n.CustomMinimumSize = new Vector2(52, 0); n.HorizontalAlignment = HorizontalAlignment.Center; _live.Add(() => n.Text = m.Vehicles == 0 ? $"{m.Runs?.Vehicles ?? 0} auto" : $"{m.Runs?.Vehicles ?? m.Vehicles}"); w.AddChild(n); w.AddChild(B("+", () => { m.Vehicles = Math.Min(40, (m.Vehicles == 0 ? m.Runs?.Vehicles ?? 0 : m.Vehicles) + 1); C.LineChanged(); }, null, $"One more costs {Cash(City.VehicleCost(kind) * C.Here.Pay * C.CostScale * C.Prices)} a month")); r.AddChild(w); } else T(128, () => $"{Now()?.Vehicles ?? 0}, by itself");
            T(74, () => Now() is { Vehicles: > 0 } x ? $"{Math.Max(1, x.Headway / 60):0.#} min" : ""); if (m != null) { r.AddChild(B("Stops", () => { CloseWindow(); _open = "Transit"; _g.SetTool(null); _g.LineT.Edit(m); _g.SetTool(_g.LineT); _open = "Transit"; _built = null; RefreshTool(); }, null, "Add, move or take out stops on the map")); var pa = B("Pause", () => { }, null, "Stops running and costs nothing until you start it again", true); pa.ButtonPressed = m.Paused; pa.Toggled += x => { m.Paused = x; C.LineChanged(); }; r.AddChild(pa); r.AddChild(B("", () => { C.DeleteLine(m); OpenLines(); }, "close", "Delete the line")); } r.AddChild(B("", () => { if (Now() is { Stops.Count: > 0 } x) { CloseWindow(); _g.SetView(DataView.Transit); var p = x.Stops[x.Stops.Count / 2]; _g.Rig.GoTo(new Vector3(p.P.X, 0, p.P.Y), Math.Clamp(x.Length * 0.4f, 500, 3000)); } }, "eye", "Show it")); if (m is { Trouble: { } why, Paused: false }) { var no = Row(Gap(0), L($"{why}. Until that changes the line stands still and costs nothing.", 13, Theme_.Warn), Stretch(), B("Delete this line", () => { C.DeleteLine(m); OpenLines(); }, "close")); ((Control)no.GetChild(0)).CustomMinimumSize = new Vector2(34, 0); box.AddChild(no); }
            else if (state is { Bad: > 0, Why: { } hint }) { var tip = Row(Gap(0), L(hint + ".", 13, Theme_.Dim)); ((Control)tip.GetChild(0)).CustomMinimumSize = new Vector2(34, 0); box.AddChild(tip); }
        }
    }
}
