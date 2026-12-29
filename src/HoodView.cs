using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Neighborhoods on the map: their borders, their colors, and what is wrong with the one the player clicked.</summary>
public partial class Game
{
    public Hood SelH { get; private set; } public NeedKind? SelNeed { get; private set; } int _selHoodId; public int HoodStat; public bool Borders; double _tintAt; int _tintFor = -1; bool _tinted;
    /// <summary>Every number neighborhoods can be compared by: name, value, how to write it, and whether more is better.</summary>
    public static readonly (string name, Func<City, Hood, float> of, Func<float, string> show, bool good)[] HoodStats =
    {
        ("People and jobs, by density", (c, h) => c.FactsOf(h).Dense, v => Units.Density(v, 10000), true), ("Residents", (c, h) => h.People, v => $"{v:N0}", true), ("Jobs", (c, h) => h.Jobs, v => $"{v:N0}", true), ("Out of work", (c, h) => h.Labour < 5 ? float.NaN : h.Unemployed / h.Labour, v => $"{v * 100:0.0}%", false), ("Pay", (c, h) => h.Labour < 5 ? float.NaN : (float)c.PayOf(h), v => City.Usd(v), true), ("Education", (c, h) => h.People < 5 ? float.NaN : h.Education, v => $"{v:0}", true), ("Children in school", (c, h) => h.Kids < 5 ? float.NaN : h.InSchool / h.Kids, v => $"{v * 100:0}%", true),
        ("Price of a home", (c, h) => h.Homes < 1 ? float.NaN : c.FactsOf(h).Value, v => City.Usd(v), true), ("Rent, two bedrooms", (c, h) => h.Homes < 1 ? float.NaN : c.FactsOf(h).Rent, v => $"${v:N0}", true), ("Trip to work", (c, h) => h.People < 5 ? float.NaN : c.FactsOf(h).Commute, v => $"{v:0} min", false), ("Land value", (c, h) => c.FactsOf(h).Land, v => $"{v * 100:0}", true), ("Crime", (c, h) => c.FactsOf(h).Crime, v => $"{v * 100:0}", false), ("Air pollution", (c, h) => c.FactsOf(h).Air, v => $"{v * 100:0}", false), ("Fire cover", (c, h) => c.FactsOf(h).Fire, v => $"{v * 100:0}%", true), ("Health care", (c, h) => c.FactsOf(h).Health, v => $"{v * 100:0}%", true),
        ("Drivers who find no parking", (c, h) => c.FactsOf(h).Lack, v => $"{v * 100:0}%", false), ("Can walk to a stop", (c, h) => c.FactsOf(h).Transit, v => $"{v * 100:0}%", true), ("Trips by transit", (c, h) => h.People < 5 ? float.NaN : h.Riding, v => $"{v * 100:0}%", true), ("Homes without a car", (c, h) => h.Homes < 1 ? float.NaN : h.WithoutCar, v => $"{v * 100:0}%", true), ("Cars a home", (c, h) => h.Homes < 1 ? float.NaN : h.CarsAHome, v => $"{v:0.0}", false), ("How full transit is", (c, h) => c.FactsOf(h).Crowd, v => $"{v * 100:0}%", false), ("Jammed streets", (c, h) => c.FactsOf(h).Jam, v => $"{v * 100:0}%", false), ("Street wear", (c, h) => c.FactsOf(h).Wear, v => $"{v * 100:0}%", false), ("How tall people build", (c, h) => c.Ceiling(h, out _), v => $"{v:0} of 8", true)
    };
    public void SelectHood(Hood h, NeedKind? need = null, bool go = false)
    {
        Life?.Select(null); SelB = null; SelE = null; SelT = null; SelC = null; Blds?.Highlight(null); SelH = h; _selHoodId = h?.Id ?? 0; SelNeed = need; _tintFor = -1; if (h != null && go) { Rig.Follow = null; Life.Following = false; Rig.GoTo(new Vector3(h.Center.X, Math.Max(City.Hf.Sample(h.Center.X, h.Center.Y), 0), h.Center.Y), Math.Clamp(h.Span * 1.15f + 250, 420, 1900)); } PushRoads(); SelectionChanged?.Invoke();
    }
    void DropHood() { if (SelH == null) return; SelH = null; SelNeed = null; _tintFor = -1; }

    /// <summary>Keeps the chosen neighborhood when its borders move, and lays its colors on the ground.</summary>
    void HoodFrame(double delta)
    {
        if (SelH != null && !City.Hoods.Contains(SelH)) { SelH = City.HoodById(_selHoodId); if (SelH == null) { SelNeed = null; SelectionChanged?.Invoke(); } _tintFor = -1; }
        bool want = SelH != null && View == DataView.None || View == DataView.Hoods; if (!want) { if (_tinted) { _tinted = false; if (View is DataView.None or DataView.Traffic or DataView.Zones or DataView.Flows or DataView.Transit or DataView.Under) _terrain?.SetOverlay(null, 0); } return; }
        if (_tintFor == City.HoodVersion * 100 + HoodStat && (_tintAt -= delta) > 0) return; _tintFor = City.HoodVersion * 100 + HoodStat; _tintAt = 1.5; _tinted = true; Tint();
    }
    (float lo, float hi) _statRange; public (float lo, float hi) StatRange => _statRange;
    void Tint()
    {
        int G = City.HoodGrid; var map = City.HoodMap(); Array.Clear(_dataPx); int up = W.SimN / G; var col = new Color[City.Hoods.Count]; bool all = View == DataView.Hoods; if (all)
        {
            var (_, of, _, good) = HoodStats[HoodStat]; var v = City.Hoods.Select(h => h.People + h.Jobs < 5 ? float.NaN : of(City, h)).ToArray(); var ok = v.Where(x => !float.IsNaN(x)).OrderBy(x => x).ToArray(); float lo = ok.Length == 0 ? 0 : ok[(int)(ok.Length * 0.05f)], hi = ok.Length == 0 ? 1 : ok[Math.Min(ok.Length - 1, (int)(ok.Length * 0.95f))]; if (hi - lo < 1e-4f) hi = lo + 1e-4f; _statRange = (lo, hi); for (int i = 0; i < col.Length; i++) col[i] = float.IsNaN(v[i]) ? new Color(0.5f, 0.5f, 0.52f, 0.35f) : new Color(Ramp((v[i] - lo) / (hi - lo), good), City.Hoods[i] == SelH ? 0.95f : 0.78f);
        }
        float[] field = null; bool goodHigh = true; if (!all && SelNeed is { } k) (field, goodHigh) = k switch { NeedKind.Fire => (City.CovFire, true), NeedKind.Police => (City.Crime, false), NeedKind.Health => (City.CovHealth, true), NeedKind.School => (City.CovSchool, true), NeedKind.HighSchool => (City.CovHigh, true), NeedKind.Parks => (City.CovPark, true), NeedKind.Air => (City.Air, false), _ => (null, true) }; int me = SelH?.Index ?? -1; var accent = new Color(0.30f, 0.62f, 0.95f, 0.42f);
        for (int z = 0; z < W.SimN; z++) for (int x = 0; x < W.SimN; x++) { short h = map[z / up * G + x / up]; if (h < 0 || !all && h != me) continue; int i = z * W.SimN + x; var c = all ? col[h] : field != null ? new Color(Ramp(field[i], goodHigh), 0.62f) : accent; int q = i * 4; _dataPx[q] = (byte)(c.R * 255); _dataPx[q + 1] = (byte)(c.G * 255); _dataPx[q + 2] = (byte)(c.B * 255); _dataPx[q + 3] = (byte)(c.A * 255); }
        var img = Image.CreateFromData(W.SimN, W.SimN, false, Image.Format.Rgba8, _dataPx); if (_dataTex == null) _dataTex = ImageTexture.CreateFromImage(img); else _dataTex.Update(img); _terrain.SetOverlay(_dataTex, 0.9f);
    }

    /// <summary>From this camera distance on, neighborhoods show only a few light names.</summary>
    const float WideHoods = 1800;
    readonly Dictionary<int, List<Vector3[]>> _borderAt = new(); int _borderFor = -1;
    void PaintHoods(Overlay o)
    {
        bool all = View is DataView.Hoods or DataView.Flows || Borders && View != DataView.None || City.Free && DevZones; if (SelH == null && !all) return;
        if (all) foreach (var h in City.Hoods) if (h != SelH && h.Edges.Count > 1) foreach (var l in Lines(h)) { if (!Near(h)) break; _line.Clear(); _line.AddRange(l); _line.Add(l[0]); o.Poly3(_line, new Color(1, 1, 1, View == DataView.Flows ? 0.2f : 0.42f), View == DataView.Flows ? 1.1f : 1.6f); }
        if (SelH != null) foreach (var l in Lines(SelH)) { _line.Clear(); _line.AddRange(l); _line.Add(l[0]); o.Poly3(_line, new Color(1, 1, 1, 0.95f), 3.4f); }
        // From high up the colors are what counts: a few of the biggest names without a box. The full label is there for the one under the pointer and the chosen one, and for all of them closer by.
        if (View == DataView.Hoods)
        {
            bool wide = Rig.Shown > WideHoods; int names = 14; var under = _hasHover ? City.HoodAtSpot(_hover) : null; foreach (var h in City.Hoods.OrderByDescending(h => h == SelH ? 2e9f : h == under ? 1e9f : h.People + h.Jobs)) if (h.Name != null && h.People + h.Jobs > 20 && Near(h))
            {
                if (wide && h != SelH && h != under) { if (names > 0 && o.Faint(Spot(h), h.Name, new Color(1, 1, 1, 0.85f), 13, 70)) names--; continue; }
                float v = HoodStats[HoodStat].of(City, h); o.Tag(Spot(h), float.IsNaN(v) ? h.Name : $"{h.Name}    {HoodStats[HoodStat].show(v)}", h == SelH ? new Color(1, 0.92f, 0.6f) : Colors.White, 13);
            }
        }
        if (SelH != null && SelNeed is { } k) NeedOnMap(o, SelH, k);
        bool Near(Hood h) => Rig.Shown > 2600 || new Vector2(Rig.ShownFocus.X, Rig.ShownFocus.Z).DistanceTo(h.Center) < Rig.Shown * 2.2f + 900;
    }
    List<Vector3[]> Lines(Hood h) { if (_borderFor != City.HoodVersion) { _borderFor = City.HoodVersion; _borderAt.Clear(); } if (_borderAt.TryGetValue(h.Id, out var x)) return x; return _borderAt[h.Id] = City.Border(h).Select(l => l.Select(p => new Vector3(p.X, Math.Max(City.Hf.Sample(p.X, p.Y), 0) + 2.5f, p.Y)).ToArray()).ToList(); }
    public Vector3 Spot(Hood h) => new(h.Center.X, Math.Max(City.Hf.Sample(h.Center.X, h.Center.Y), 0) + 26, h.Center.Y);

    /// <summary>The streets or stops a need is about, drawn over the neighborhood.</summary>
    void NeedOnMap(Overlay o, Hood h, NeedKind k)
    {
        Func<RoadEdge, float> bad = k switch { NeedKind.Parking => e => City.KerbBays(e) < 1 && City.ParkLack(e) <= 0 ? -1 : Math.Max(e.ParkDay, e.ParkNight) * 0.6f + City.ParkLack(e) * 0.8f, NeedKind.Traffic => e => Math.Max(e.Fill[0], e.Fill[1]) * 0.8f, NeedKind.Roads => e => e.Wear * 1.2f, NeedKind.Jobs => e => e.Jobless * 4, _ => null };
        if (bad != null) foreach (var e in h.Edges) { if (e.T.IsPath) continue; float v = bad(e); if (v < 0) continue; _line.Clear(); int q = e.C.IsArc ? 8 : 1; for (int i = 0; i <= q; i++) _line.Add(e.Pos(e.Length * i / q) + Vector3.Up * 0.8f); o.Poly3(_line, new Color(Ramp(v, false), 0.9f), 5); }
        if (k is NeedKind.Transit or NeedKind.Crowded) foreach (var s in City.Stops) { float r = City.CircleOf(s.Kind); if (s.P.DistanceTo(h.Center) > r + h.Span) continue; var p = new Vector3(s.P.X, Math.Max(City.Hf.Sample(s.P.X, s.P.Y), 0) + 2, s.P.Y); o.Ring(p, 9, Ramp(1.3f - City.CrowdAt(s), true), 4); if (k == NeedKind.Crowded) { o.Tag(p + Vector3.Up * 8, $"{s.Name}  {City.CrowdAt(s) * 100:0}% full", Colors.White, 12); continue; } o.Ring(p, r, new Color(0.45f, 0.85f, 1f, 0.7f), 2); }
        if (k == NeedKind.Parking) foreach (var b in City.Buildings.Values) if (b.Civic?.Bays > 0 && b.Center.DistanceTo(h.Center) < h.Span + 300) { var p = new Vector3(b.Center.X, b.Y + 4, b.Center.Y); float u = City.LotUse.TryGetValue(b.Id, out var x) ? Math.Max(x.day, x.night) : 0; o.Label(p, $"P  {u * 100:0}% full", Ramp(u, false).Lightened(0.35f), Vector2.Zero, 12); }
    }
    /// <summary>In dev mode the borders show all the time.</summary>
    public bool DevZones; public bool MapOn => Map?.On == true;
}

/// <summary>Icons over neighborhoods that lack something, and the panel that explains it.</summary>
public partial class Hud
{
    Control _icons; readonly List<Button> _iconPool = new(); public bool ShowIcons = true; double _iconTick; readonly List<(Hood h, NeedKind k, float s)> _iconFor = new();
    void BuildIcons() { _icons = new Control { MouseFilter = MouseFilterEnum.Ignore }; AddChild(_icons); MoveChild(_icons, 0); _icons.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); }
    void PlaceIcons(double delta)
    {
        if (_icons == null) return; bool on = ShowIcons && _g.Playing && C != null && !_g.Busy && _g.Rig != null && _g.Tool == null && (_window == null || !IsInstanceValid(_window)) && _g.Rig.Shown > 130 && _g.View == DataView.None && !_g.MapOn; _icons.Visible = on; if (!on) return; var cam = _g.Rig.Cam; float scale = GetViewport().GetScreenTransform().Scale.X; if (scale <= 0) scale = 1;
        if ((_iconTick -= delta) <= 0) { _iconTick = 0.4; _iconFor.Clear(); int most = _g.Rig.Shown > 3200 ? 1 : _g.Rig.Shown > 1500 ? 2 : 4; foreach (var h in C.Hoods) { if (h.People + h.Jobs < 20) continue; if (h != _g.SelH) { /* a county has hundreds of them, and what each needs is a lot of counting: only those in the picture and close to it */ var sp = _g.Spot(h) + Vector3.Up * 14; if (cam.IsPositionBehind(sp)) continue; var on2 = cam.UnprojectPosition(sp); if (on2.X < -Size.X * 0.5f || on2.Y < -Size.Y * 0.5f || on2.X > Size.X * 1.5f || on2.Y > Size.Y * 1.5f) continue; } foreach (var k in C.NeedsShown(h).OrderByDescending(k => C.NeedOf(h, k)).Take(h == _g.SelH ? 8 : most)) _iconFor.Add((h, k, C.NeedOf(h, k))); } }
        int n = 0; Hood last = null; int at = 0, of = 0; foreach (var (h, k, s) in _iconFor)
        {
            if (h != last) { last = h; at = 0; of = _iconFor.Count(x => x.h == h); } var p = _g.Spot(h) + Vector3.Up * 14; int slot = at++; if (cam.IsPositionBehind(p)) continue; var q = cam.UnprojectPosition(p); if (q.X < -60 || q.Y < -60 || q.X > Size.X + 60 || q.Y > Size.Y + 60) continue; if (n >= _iconPool.Count) { var nb = new Button { FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(34, 34), Size = new Vector2(34, 34) }; int id = n; nb.Pressed += () => { var (hh, kk) = _iconIs[id]; Sfx.Play("click"); _g.SelectHood(hh, kk, true); }; nb.AddChild(new Icon("fire", 20)); ((Control)nb.GetChild(0)).SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect, LayoutPresetMode.Minsize, 7); _icons.AddChild(nb); _iconPool.Add(nb); _iconIs.Add(default); }
            var b = _iconPool[n]; if (_iconIs[n] != (h, k)) { _iconIs[n] = (h, k); ((Icon)b.GetChild(0)).Name_ = City.NeedIcon[(int)k]; b.TooltipText = $"{h.Name}: {City.NeedName[(int)k].ToLower()}"; } b.SetMeta("s", s); var bg = Theme_.Bad.Lerp(Theme_.Warn, Math.Clamp((0.85f - s) / 0.5f, 0, 1)); if (!b.HasMeta("c") || b.GetMeta("c").AsColor() != bg) { b.SetMeta("c", bg); foreach (string st in new[] { "normal", "hover", "pressed" }) { var bx = Theme_.Box(new Color(bg.R * 0.62f, bg.G * 0.62f, bg.B * 0.62f, st == "hover" ? 1 : 0.92f), 17, 0, 0); b.AddThemeStyleboxOverride(st, bx); } } b.Position = q + new Vector2((slot - (of - 1) * 0.5f) * 38 - 17, -17); b.Visible = true; n++;
        }
        for (; n < _iconPool.Count; n++) _iconPool[n].Visible = false;
    }
    readonly List<(Hood, NeedKind)> _iconIs = new();

    void HoodInfo(Hood h)
    {
        var f = C.FactsOf(h); Head(h.Name ?? "New streets", "Neighborhood", "hood"); var needs = C.NeedsShown(h).OrderByDescending(k => C.NeedOf(h, k)).ToList(); if (_g.SelNeed is { } sel && !needs.Contains(sel)) needs.Insert(0, sel);
        if (needs.Count > 0)
        {
            Section("What is missing"); var row = new HFlowContainer(); _infoBox.AddChild(row); foreach (var k in needs) { var q = k; var b = B(City.NeedName[(int)k], () => _g.SelectHood(h, _g.SelNeed == q ? null : q), City.NeedIcon[(int)k], null, true); b.ButtonPressed = _g.SelNeed == k; row.AddChild(b); }
            if (_g.SelNeed is { } now) { var (what, cost, help) = C.NeedText(h, now); foreach (var (t, x) in new[] { ("", what), ("What it does", cost), ("What helps", help) }) { if (t != "") _infoBox.AddChild(L(t, 13, Theme_.Dim)); var l = L(x, 14, null, false, true); l.CustomMinimumSize = new Vector2(320, 0); _infoBox.AddChild(l); } }
        }
        else _infoBox.AddChild(L("Nothing is badly missing here.", 14, Theme_.Good)); if (C.Ceiling(h, out string why) is var top && top < 8 && why != null && _g.SelNeed == null) { var l = L($"New buildings stay low, because {why}.", 14, Theme_.Warn, false, true); l.CustomMinimumSize = new Vector2(320, 0); _infoBox.AddChild(l); }
        Section("Who is here"); _infoBox.AddChild(LiveFact("People living here", () => $"{h.People:N0} in {h.Homes:N0} homes")); _infoBox.AddChild(LiveFact("Jobs here", () => $"{h.Jobs:N0}")); _infoBox.AddChild(LiveFact("Density", () => Units.Density(C.FactsOf(h).Dense, 10000))); if (h.Labour > 5) { _infoBox.AddChild(LiveFact("Out of work", () => $"{h.Unemployed / Math.Max(1, h.Labour) * 100:0.0}%")); _infoBox.AddChild(LiveFact("Average pay", () => $"{Cash(C.PayOf(h))} a year")); } if (h.People > 5) { _infoBox.AddChild(LiveFact("Education", () => $"{h.Education:0}")); _infoBox.AddChild(LiveFact("Trip to work", () => $"{C.FactsOf(h).Commute:0} min")); _infoBox.AddChild(LiveFact("Price of a home", () => Cash(C.FactsOf(h).Value))); _infoBox.AddChild(LiveFact("Rent, two bedrooms", () => $"${C.FactsOf(h).Rent:N0} a month")); }
        if (h.People > 5)
        {
            Section("How they get around"); _infoBox.AddChild(LiveFact("Walk, ride, drive", () => $"{h.OnFoot * 100:0}, {h.Riding * 100:0}, {h.Driving * 100:0}%")); _infoBox.AddChild(LiveFact("Homes without a car", () => $"{h.WithoutCar * 100:0}%, {h.CarsAHome:0.0} cars a home")); _infoBox.AddChild(LiveFact("Low, middle, high income", () => $"{h.Pop[1] / Math.Max(1, h.People) * 100:0}, {h.Pop[2] / Math.Max(1, h.People) * 100:0}, {h.Pop[3] / Math.Max(1, h.People) * 100:0}%")); _infoBox.AddChild(LiveFact("Door to door, ride or drive", () => h.RideMin <= 0 ? "no line goes anywhere useful" : $"{h.RideMin:0} or {h.DriveMin:0} min")); if (C.FactsOf(h) is { Late: > 0.3f, WorstJam: not null }) { _infoBox.AddChild(LiveFact("Their drives take", () => $"{1 + C.FactsOf(h).Late:0.0}x as long as when empty", () => C.FactsOf(h).Late > 1 ? Theme_.Bad : C.FactsOf(h).Late > 0.6f ? Theme_.Warn : Theme_.Text)); _infoBox.AddChild(LiveFact("Most time lost on", () => C.FactsOf(h).WorstJam?.Name ?? "no road in particular")); } _infoBox.AddChild(LiveFact("Parking where they go", () => h.SearchMin < 0.3f ? "easy to find" : $"{h.SearchMin:0.0} min of looking", () => h.SearchMin > 3 ? Theme_.Warn : Theme_.Text)); _infoBox.AddChild(LiveFact("Fullest at rush hour", () => C.FactsOf(h) is { WorstStop: not null } q ? $"{q.Crowd * 100:0}%" : "no transit here", () => C.FactsOf(h).Crowd > 1 ? Theme_.Bad : C.FactsOf(h).Crowd > 0.85f ? Theme_.Warn : Theme_.Text));
        }
        Section("The place"); _infoBox.AddChild(LiveMeter("Land value", () => C.FactsOf(h).Land)); _infoBox.AddChild(LiveMeter("Crime", () => C.FactsOf(h).Crime, false)); _infoBox.AddChild(LiveMeter("Air pollution", () => C.FactsOf(h).Air, false)); _infoBox.AddChild(LiveMeter("Fire cover", () => C.FactsOf(h).Fire)); _infoBox.AddChild(LiveMeter("Health care", () => C.FactsOf(h).Health)); _infoBox.AddChild(LiveMeter("Near a stop", () => C.FactsOf(h).Transit)); _infoBox.AddChild(LiveMeter("No parking found", () => C.FactsOf(h).Lack, false)); _infoBox.AddChild(LiveMeter("Street wear", () => C.FactsOf(h).Wear, false));
        var to = C.Hoods.Where(o => o != h && o.Name != null).Select(o => (o, f: C.Flow(h, o) + C.Flow(o, h))).Where(x => x.f > 3).OrderByDescending(x => x.f).Take(4).ToList(); if (to.Count > 0) { Section("Trips a day to and from"); foreach (var (o, n) in to) { var q = o; var b = B($"{o.Name}    {n:N0}", () => _g.SelectHood(q, null, true)); b.Alignment = HorizontalAlignment.Left; _infoBox.AddChild(b); } var fl = B("Show on the map", () => _g.SetView(_g.View == DataView.Flows ? DataView.None : DataView.Flows), "road", null, true); fl.ButtonPressed = _g.View == DataView.Flows; _infoBox.AddChild(fl); }
    }
}
