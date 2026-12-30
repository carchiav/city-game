using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

public enum ZoneBrush { Box, Brush, Fill }

/// <summary>Paints zones: drag a box, brush along a road, or fill a block. Hold Shift to clear.</summary>
public sealed class ZoneTool : ITool
{
    readonly City _c; readonly ZoneView _v; readonly Action<string, int> _toast; public Zone Zone = Zone.ResLow; /// <summary>Exact type: the one building type to ask for (Look + 1), 0 for any. Kept only as long as the zone can build it.</summary>
    public byte Only { get => _only != 0 && Lots.CanAsk(Zone, (Look)(_only - 1)) ? _only : (byte)0; set => _only = value; } byte _only; byte Ask => Use == Zone.None ? (byte)0 : Only; public ZoneBrush Brush = ZoneBrush.Box; Vector2? _a; Vector2 _p; List<ZoneCell> _hit = new(); bool _down; public Func<float> Yaw = () => 0;
    /// <summary>The box follows the street grid it starts on: origin on a plot corner, one side along the street, whole plots both ways.</summary>
    Vector2 _o, _u, _w; float _x0, _x1, _y0, _y1; const float C8 = W.Cell;
    public ZoneTool(City c, ZoneView v, Action<string, int> toast) { _c = c; _v = v; _toast = toast; }
    public string Hint => (Brush == ZoneBrush.Box ? "Click a plot, or drag a box over many" : Brush == ZoneBrush.Brush ? "Hold and paint" : "Click a plot to fill its side of the street") + "     Shift  clear";
    Zone Use => Input.IsKeyPressed(Key.Shift) ? Zone.None : Zone;
    public void Enter() { _v.Show(true, true); _a = null; } public void Exit() { _v.Preview(null, default); _v.Show(false); _a = null; _down = false; }
    public bool Cancel() { if (_a != null) { _a = null; _down = false; _v.Preview(null, default); return true; } return false; }

    public void Hover(Vector2 p, bool overUi)
    {
        if (overUi && !_down) { _hit.Clear(); _v.Preview(null, default); return; } _p = p; _hit = Pick();
        var col = Use == Zone.None ? new Color(1, 0.3f, 0.25f, 0.45f) : new Color(ZoneView.Col[(int)Use], 0.85f); _v.Preview(_hit, col); if (_down && Brush == ZoneBrush.Brush && _hit.Count > 0) Paint();
    }
    List<ZoneCell> Pick()
    {
        if (Brush == ZoneBrush.Brush) return _c.Zones.CellsIn(new Rect2(_p, Vector2.Zero).Grow(14)).Where(c => c.C.DistanceTo(_p) < 12 && Free(c)).ToList();
        if (Brush == ZoneBrush.Fill)
        {
            var c = _c.Zones.CellAt(_p); if (c == null) return new(); // the connected plots along this side, plus what touches them behind
            // as far as they really touch: not over a bridge, and not past a gap in the row.
            int lo = c.Col, hi = c.Col; while (Next(lo, lo - 1)) lo--; while (Next(hi, hi + 1)) hi++; return c.St.Cells.Where(x => x != null && x.Col >= lo && x.Col <= hi && Free(x)).ToList();
            bool Next(int a, int b) { var st = c.St; if (b < 0 || b >= st.Cols) return false; bool any = false; for (int q = 0; q < Strip.Rows && !any; q++) any = st.At(b, q) != null; if (!any) return false; float s0 = (st.S[a] + st.S[a + 1]) / 2, s1 = (st.S[b] + st.S[b + 1]) / 2; for (int q = 0; q <= 8; q++) if (st.E.BridgeAt(Mathf.Lerp(s0, s1, q / 8f))) return false; return true; }
        }
        if (_a is not { } a) { var one = _c.Zones.CellAt(_p); return one != null && Free(one) ? new() { one } : new(); }
        // A click without a drag means this one plot.
        if (a.DistanceTo(_p) < 5) { var one = _c.Zones.CellAt(_p) ?? _c.Zones.CellsIn(new Rect2(_p, Vector2.Zero).Grow(9)).Where(q => q.C.DistanceTo(_p) < 8).OrderBy(q => q.C.DistanceSquaredTo(_p)).FirstOrDefault(); _x0 = _x1 = _y0 = _y1 = 0; return one != null && Free(one) ? new() { one } : new(); }
        // Whole plots of the grid under the first corner, whatever way it runs.
        var s = a - _o; var t = _p - _o; float ax = s.Dot(_u), ay = s.Dot(_w), bx = t.Dot(_u), by = t.Dot(_w); _x0 = MathF.Floor(Math.Min(ax, bx) / C8) * C8; _x1 = MathF.Ceiling(Math.Max(ax, bx) / C8) * C8; _y0 = MathF.Floor(Math.Min(ay, by) / C8) * C8; _y1 = MathF.Ceiling(Math.Max(ay, by) / C8) * C8;
        var r = new Rect2(At(_x0, _y0), Vector2.Zero).Expand(At(_x1, _y0)).Expand(At(_x1, _y1)).Expand(At(_x0, _y1));
        var got = _c.Zones.CellsIn(r).Where(c => { var q = c.C - _o; float x = q.Dot(_u), y = q.Dot(_w); return x > _x0 && x < _x1 && y > _y0 && y < _y1 && Free(c); }).ToList();
        foreach (var q in new[] { a, _p }) if (_c.Zones.CellAt(q) is { } on && Free(on) && !got.Contains(on)) got.Add(on); return got; // the plots under both corners always belong to it
    }
    Vector2 At(float x, float y) => _o + _u * x + _w * y;
    void Align(Vector2 p)
    {
        var c = _c.Zones.CellAt(p) ?? _c.Zones.CellsIn(new Rect2(p, Vector2.Zero).Grow(40)).OrderBy(q => q.C.DistanceSquaredTo(p)).FirstOrDefault();
        if (c != null) { var e = c.St.E; float m = RoadPlanner.Tip(e) != null ? 0 /* a rounded corner lies askew: go by the street it comes from */ : (c.St.S[c.Col] + c.St.S[c.Col + 1]) * 0.5f; _u = e.C.Dir(m); _w = e.C.Right(m) * c.St.Side; _o = e.C.At(m) + _w * e.T.Half - _u * C8 / 2; return; }
        // Open ground: in line with the nearest road, or square to the view when there is none.
        var near = _c.Net.Nearest(p, 260, out float s); _u = near != null ? near.C.Dir(s) : Curve2.Unit(-MathF.Round(Yaw() / (MathF.PI / 4)) * MathF.PI / 4); _w = Curve2.RightOf(_u); _o = near != null ? near.C.At(s) + _w * near.T.Half : p;
    }
    /// <summary>What zoning these plots would do, for the label at the pointer: the count and price first, then anything the player should know before letting go. Nothing here changes the city.</summary>
    public static List<(string text, bool warn)> Tell(City c, IReadOnlyList<ZoneCell> hit, Zone z, byte only = 0)
    {
        string Plots(int k) => $"{k:N0} plot{(k == 1 ? "" : "s")}"; var l = new List<(string, bool)>(); var change = hit.Where(x => x.Zone != z || x.Only != only).ToList(); int outside = City.HighRise(z) ? change.RemoveAll(x => !c.TownAllowed(x.C)) : 0, n = change.Count; string name = z == Zone.None ? "" : (Hud.ZoneInfo.FirstOrDefault(i => i.z == z).name ?? "") + (only != 0 ? $", only {People.Words((Look)(only - 1)).ToLowerInvariant()}" : "");
        double cost = z == Zone.None ? 0 : (double)change.Count(x => x.Zone != z) * City.ZoneCost[(int)z]; if (n == 0) l.Add((outside > 0 ? "Only inside the circle of a city center" : z == Zone.None ? "Nothing to clear here" : $"Already {name}", outside > 0)); else l.Add((z == Zone.None ? $"Clear {Plots(n)}" : $"{name}    {Plots(n)}    {City.Usd(cost)}", false));
        if (n == 0) return l; if (c.CenterHere(z, change[0].C) is { } heart) l.Add((heart, false)); if (cost > c.Purse) l.Add(($"{City.Usd(cost - c.Purse)} more than you have", true)); if (outside > 0) l.Add(($"{Plots(outside)} outside a city center stay as they are", true));
        int other = z == Zone.None ? 0 : change.Count(x => x.Zone != Zone.None && x.Zone != z), stand = change.Where(x => x.B != null).Select(x => x.B).Distinct().Count(); if (other > 0) l.Add(($"{Plots(other)} change from another zone", true)); if (stand > 0) l.Add(($"{stand:N0} building{(stand == 1 ? " stays" : "s stay")} until demolished or outgrown", false)); return l;
    }
    bool Free(ZoneCell c) => c.B?.Civic == null;
    void Paint() { var z = Use; int n = _c.PaintZone(_hit, z, Ask); if (n > 0) { Sfx.Play("zone"); _c.WatchZone(_hit, z, (Hud.ZoneInfo.FirstOrDefault(i => i.z == z).name ?? "").ToLowerInvariant()); } else if (n < 0) { _toast(n == -2 ? "High-rises can only be zoned inside the circle of a city center" : "Not enough money", 2); Sfx.Play("deny"); } }
    public void Click(Vector2 p, bool pressed)
    {
        if (pressed) { _down = true; if (Brush == ZoneBrush.Box) Align(p); _a = Brush == ZoneBrush.Box ? p : null; Hover(p, false); if (Brush != ZoneBrush.Box) Paint(); }
        else if (_down) { _down = false; if (Brush == ZoneBrush.Box && _a != null) { Hover(p, false); Paint(); } _a = null; _hit.Clear(); _v.Preview(null, default); }
    }
    public void DrawOverlay(Overlay o)
    {
        if (City.HighRise(Zone)) CenterTool.Circles(o, _c, -1); if (_hit.Count == 0) return; var z = Use; int n = _hit.Count(c => c.Zone != z || c.Only != Ask); if (n == 0 && !_down) return; float y = Math.Max(_c.Hf.Sample(_p.X, _p.Y), 0) + 1;
        int row = 0; foreach (var (text, warn) in Tell(_c, _hit, z, Ask)) o.Label(new Vector3(_p.X, y, _p.Y), text, warn ? new Color(1, 0.72f, 0.42f) : Colors.White, new Vector2(18, -26 - 29 * row++), row == 1 ? 15 : 13);
        if (_a != null && _x1 > _x0) { Vector3 V(Vector2 q) => new(q.X, Math.Max(_c.Hf.Sample(q.X, q.Y), 0) + 0.6f, q.Y); var k = new[] { At(_x0, _y0), At(_x1, _y0), At(_x1, _y1), At(_x0, _y1) }; for (int i = 0; i < 4; i++) { var s = k[i]; var t = k[(i + 1) % 4]; var l = new List<Vector3>(); for (int q = 0; q <= 8; q++) l.Add(V(s.Lerp(t, q / 8f))); o.Poly3(l, new Color(1, 1, 1, 0.8f), 1.6f); } }
    }
}

/// <summary>Sets the hearts of the city: press where the skyline should peak and drag out how far it reaches. Pull an old one to resize it, click it to take it away.</summary>
public sealed class CenterTool : ITool
{
    readonly City _c; readonly Action<string, int> _toast; int _at = -1; bool _down, _fresh, _pulled, _ring; (float r, float ring) _counted; (int towers, int plots) _out; /* for tests: whether Ctrl is held */ public bool? Ctrl; Vector2 _p, _from; List<Center> _was; /// <summary>What the next center becomes.</summary>
    public CenterKind Kind; /* the zoning colors show while circles are drawn: plots that wait are faint */ public ZoneView View;
    /// <summary>For custom centers: how tall the next one may get and how that falls off. While one is chosen (a click on its heart) both belong to that one.</summary>
    public float Top = 120; public float[] Curve = CenterForm.Falls[0].curve; public event Action Changed; Vector2? _picked; readonly List<Vector2> _line = new(); bool _draw; List<Center> _edit;
    /// <summary>The custom center that is chosen, -1 for none.</summary>
    public int Picked { get { if (_picked is { } p) for (int i = 0; i < _c.Centers.Count; i++) if (_c.Centers[i].Form != null && _c.Centers[i].P.DistanceTo(p) < 1) return i; return -1; } }
    void Pick(int i) { _picked = i < 0 ? null : _c.Centers[i].P; if (i >= 0) { Top = _c.Centers[i].Form.Top; Curve = _c.Centers[i].Form.Curve; } Changed?.Invoke(); }
    /// <summary>Another height or curve, seen at once. Done makes one undo step of all that was moved since the last one.</summary>
    public void Shape(float? top = null, float[] curve = null) { Top = top ?? Top; Curve = curve ?? Curve; int i = Picked; if (i < 0) return; _edit ??= new(_c.Centers); _c.Centers[i] = _c.Centers[i] with { Form = _c.Centers[i].Form.With(Top, Curve) }; }
    public void Done() { if (_edit == null) return; var was = _edit; _edit = null; if (!was.SequenceEqual(_c.Centers)) _c.SetCenters(was); }
    public void Remove() { Done(); int i = Picked; if (i < 0) return; var was = new List<Center>(_c.Centers); _c.Centers.RemoveAt(i); _c.SetCenters(was); _picked = null; Sfx.Play("zone"); _toast("Custom center removed", 0); Changed?.Invoke(); } public CenterTool(City c, Action<string, int> toast) { _c = c; _toast = toast; }
    public string Hint => _draw ? "Draw around the area.  Let go and the line closes by itself" : Kind == CenterKind.Custom && !_down ? Picked >= 0 ? "Set its height and curve below.  Drag its heart to move it, with Ctrl for its dashed ring.  Draw around another area for a new one" : "Hold the mouse and draw around an area by hand.  Click the heart of a custom center to change its height or curve" : _down && _ring ? "Drag out how far the dashed ring reaches.  Taller Apartments in its inner half, parking below, no high-rises.  Pull it in to the circle for no ring" : _down ? "Drag out how far the high-rises reach.  The dashed ring keeps its share.  Towers left outside stay, empty high-rise plots wait" : _c.Centers.Count == 0 ? "Press where the skyline should peak, and drag out its circle.  Without a center high-rises grow anywhere" : $"Press and drag for a new {Center.Name(Kind).ToLowerInvariant()}.  Pull a center to resize it, with Ctrl for its dashed ring.  Click it to remove it, or click one of another kind to change it";
    public void Enter() { _down = false; View?.Show(true, true); } public void Exit() { Done(); Drop(); _picked = null; View?.Show(false); } public bool Cancel() { if (_down || _draw) { Drop(); return true; } if (Picked < 0) return false; Done(); Pick(-1); return true; }
    /// <summary>Undo, or another player, may have changed or taken away the chosen center: the tray follows.</summary>
    public void Process(float dt) { if (_picked == null || _edit != null || _down || _draw) return; int i = Picked; if (i < 0) { _picked = null; Changed?.Invoke(); } else if (_c.Centers[i].Form is var f && (f.Top != Top || !f.Curve.AsSpan().SequenceEqual(Curve))) Pick(i); }
    void Drop() { if (_down) { _c.Centers.Clear(); _c.Centers.AddRange(_was); } _down = _draw = false; _line.Clear(); _at = -1; }
    public void Hover(Vector2 p, bool overUi)
    {
        if (overUi && !_down && !_draw) return; _p = p; if (_draw) { if (_line[^1].DistanceTo(p) > Math.Max(4, Overlay.MetresPerPixel * 3) && _line.Count < 4000) _line.Add(p); return; } if (!_down || _at < 0) return; float r = _c.Centers[_at].P.DistanceTo(p); if (p.DistanceTo(_from) > 12) _pulled = true; if (!_pulled) return; var m = _c.Centers[_at]; if (_ring) { float k = Math.Clamp(r / m.R, City.RingMin, City.RingMax); _c.Centers[_at] = m with { Ring = k < 1.08f ? City.RingMin : k }; return; } if (m.Form != null) { /* the hand drew its shape, so pulling moves it */ _c.Centers[_at] = m with { P = p }; return; } _c.Centers[_at] = m = m with { R = Math.Clamp(r, City.CenterMin, City.CenterMax) }; if (MathF.Abs(m.R - _counted.r) > 6) { _counted = (m.R, m.Ring); _out = _c.Outside(); }
    }
    public void Click(Vector2 p, bool pressed)
    {
        if (pressed)
        {
            Done(); _from = p; _pulled = false; _down = true; _counted = default; _out = default; _was = new(_c.Centers); _at = _c.CenterNear(p, Math.Max(26, Overlay.MetresPerPixel * 24)); _ring = Ctrl ?? (Input.IsKeyPressed(Key.Ctrl) || Game.Mac && Input.IsKeyPressed(Key.Meta));
            if (_ring) { /* anywhere in a center or its ring will do */ float best = 9; if (_at < 0) for (int i = 0; i < _c.Centers.Count; i++) { var q = _c.Centers[i]; float d = q.Away(p); if (d < Math.Max(q.Ring, 1) + 0.15f && d < best) { best = d; _at = i; } } _fresh = false; if (_at < 0) { _down = false; _toast("Hold Ctrl on a center and drag to change its ring", 0); } return; } _fresh = _at < 0; if (!_fresh) return; if (_c.Centers.Count >= 60) { _down = false; _toast("Sixty centers are enough for any city", 2); return; } if (Kind == CenterKind.Custom) { _down = false; _draw = true; _line.Clear(); _line.Add(p); return; } _c.Centers.Add(new(p, Kind == CenterKind.Downtown ? 420 : Kind == CenterKind.Hub ? 320 : 240, Kind)); _at = _c.Centers.Count - 1; Sfx.Play("click"); return;
        }
        if (_draw) { Close(); return; } if (!_down) return; if (_ring && !_pulled) { Drop(); return; } _down = false; if (!_ring && !_pulled && !_fresh && _at >= 0 && _c.Centers[_at].Form != null) { int hit = _at; _at = -1; Kind = CenterKind.Custom; Sfx.Play("click"); Pick(hit); return; } if (_at >= 0 && _c.Centers[_at].Form != null && !_ring) _picked = _c.Centers[_at].P; if (!_fresh && !_pulled && _at >= 0) { if (_c.Centers[_at].Kind != Kind && Kind == CenterKind.Custom) { _at = -1; _toast("Draw around an area for a custom center. This circle keeps its kind", 0); return; } if (_c.Centers[_at].Kind != Kind) { _c.Centers[_at] = _c.Centers[_at] with { Kind = Kind }; _toast($"Now a {Center.Name(Kind).ToLowerInvariant()}", 1); } else { _c.Centers.RemoveAt(_at); _toast("City center removed", 0); } } Sfx.Play("zone"); _at = -1; int had = _ring ? 0 : Before(); int n = _c.SetCenters(_was); if (!_ring && n != had) _toast(n > had ? $"{n:N0} empty high-rise plots lie outside now. They keep their zoning and wait until a circle covers them" : $"{had - n:N0} high-rise plots are awake again", 0);
    }
    /// <summary>The mouse was let go: the line closes and becomes a center.</summary>
    void Close()
    {
        _draw = false; var line = _line.ToList(); _line.Clear(); if (line.Count < 3) { Pick(-1); _toast("Hold the mouse and draw around an area", 0); return; } if (CenterForm.Draw(line, Top, Curve) is not { } m) { _toast($"That is too narrow. A center needs room for a circle {Units.Len(2 * CenterForm.Thin)} wide", 2); return; }
        var was = new List<Center>(_c.Centers); _c.Centers.Add(m); Sfx.Play("zone"); int had = _c.Centers.Count, n; { var now = _c.Centers.ToList(); _c.Centers.Clear(); _c.Centers.AddRange(was); had = _c.Outside().plots; _c.Centers.Clear(); _c.Centers.AddRange(now); } n = _c.SetCenters(was); Pick(_c.Centers.Count - 1); if (n != had) _toast(n > had ? $"{n:N0} empty high-rise plots lie outside now. They keep their zoning and wait until a center covers them" : $"{had - n:N0} high-rise plots are awake again", 0);
    }
    public void DrawOverlay(Overlay o)
    {
        Circles(o, _c, _at >= 0 ? _at : Picked); if (_draw) { var l = _line.Select(q => Up(_c, q, 1)).ToList(); l.Add(Up(_c, _p, 1)); if (l.Count > 1) o.Poly3(l, new Color(1f, 0.86f, 0.35f), 3); o.Poly3(new List<Vector3> { l[^1], l[0] }, new Color(1f, 0.86f, 0.35f, 0.4f), 1.5f); return; } if (_down && _at >= 0) o.Label(Up(_c, _ring || _pulled ? _p : _c.Centers[_at].P, 3), Says(), Colors.White, new Vector2(18, -26)); else if (_c.CenterNear(_p, Math.Max(26, Overlay.MetresPerPixel * 24)) < 0) o.Ring(Up(_c, _p, 0.6f), 8, new Color(0.6f, 0.75f, 1f), 2);
    }
    /// <summary>How many plots waited with the circles as they were.</summary>
    int Before() { var now = _c.Centers.ToList(); _c.Centers.Clear(); _c.Centers.AddRange(_was); int n = _c.Outside().plots; _c.Centers.Clear(); _c.Centers.AddRange(now); return n; }
    /// <summary>What the drag would do, beside the pointer.</summary>
    string Says() { var m = _c.Centers[_at]; if (m.Form != null && !_ring) return "Move it here"; if (_ring) return m.Ring <= City.RingMin ? "No ring" : $"Ring {Units.Len(m.R * (m.Ring - 1))} wide"; var l = Units.Len(m.R); if (_out.towers > 0) l += $"    {_out.towers:N0} tower{(_out.towers == 1 ? "" : "s")} outside: they stay, but don't grow"; if (_out.plots > 0) l += $"    {_out.plots:N0} empty plot{(_out.plots == 1 ? "" : "s")} would wait"; return l; }
    /// <summary>A center drawn by hand: its outline, the lines where a quarter, half and three quarters of the way out are, and its ring in dashes.</summary>
    static void Drawn(Overlay o, City c, Center m, CenterForm f, bool lit)
    {
        var col = lit ? new Color(1f, 0.86f, 0.35f) : new Color(1f, 0.62f, 0.42f); foreach (var (away, l) in Lines_(m, f)) { var up = l.Select(q => Up(c, q + m.P, 0.8f)).ToList(); if (away > 1) { for (int i = 0; i + 1 < up.Count; i += 2) o.Poly3(new List<Vector3> { up[i], up[i + 1] }, new Color(0.62f, 0.86f, 0.62f, 0.9f), 2); } else o.Poly3(up, new Color(col, away == 1 ? 0.95f : 0.8f), away == 1 ? 2.6f : 2f); }
        o.Ring(Up(c, m.P, 1), 9, col, 3); o.Label(Up(c, m.P, 14), $"{Center.Name(m.Kind)}, up to {Units.Meters(f.Top)}", Colors.White, Vector2.Zero, 13); if (lit) foreach (var (away, l) in Lines_(m, f)) if (away <= 1 && l.Count > 2) { var q = l.MaxBy(x => x.X); o.Label(Up(c, q + m.P, 3), $"{f.Roof(away):0} m", col, new Vector2(8, -8), 12); }
    }
    static readonly Dictionary<CenterForm, (float ring, List<(float away, List<Vector2> l)> lines)> _drawn = new();
    /// <summary>Those lines, worked out once for each shape: from every point of the outline straight in towards the heart until the share is met, and straight out for the ring.</summary>
    static List<(float away, List<Vector2> l)> Lines_(Center m, CenterForm f)
    {
        if (_drawn.TryGetValue(f, out var had) && had.ring == m.Ring) return had.lines; var edge = new List<Vector2>(); for (int i = 0; i < f.Line.Length; i++) { Vector2 a = f.Line[i], b = f.Line[(i + 1) % f.Line.Length]; int n = Math.Clamp((int)(a.DistanceTo(b) / 40), 1, 40); for (int k = 0; k < n; k++) edge.Add(a.Lerp(b, k / (float)n)); } edge.Add(edge[0]);
        var all = new List<(float, List<Vector2>)> { (1, edge) }; foreach (float want in new[] { 0.5f, m.Ring }) { if (want == 1) continue; int R = 180; var l = new List<Vector2>(); for (int k = 0; k <= R; k++) { var d = Curve2.Unit(k * MathF.Tau / R); float lo = 0, hi = f.Far + 3 * m.R; for (int s = 0; s < 16; s++) { float mid = (lo + hi) / 2; if (f.Away(d * mid) < want) lo = mid; else hi = mid; } l.Add(d * lo); } all.Add((want, l)); }
        if (_drawn.Count > 200) _drawn.Clear(); _drawn[f] = (m.Ring, all); return all;
    }
    static Vector3 Up(City c, Vector2 p, float by) => new(p.X, Math.Max(c.Hf.Sample(p.X, p.Y), 0) + by, p.Y);
    public static void Circles(Overlay o, City c, int lit)
    {
        for (int i = 0; i < c.Centers.Count; i++)
        {
            if (c.Centers[i].Form is { } form) { Drawn(o, c, c.Centers[i], form, i == lit); continue; } var (q, r) = c.Centers[i]; var kind = c.Centers[i].Kind; var col = i == lit ? new Color(1f, 0.86f, 0.35f) : kind switch { CenterKind.Hub => new Color(0.80f, 0.62f, 1f), CenterKind.Suburban => new Color(0.45f, 0.86f, 0.86f), _ => new Color(0.55f, 0.70f, 1f) }; foreach (float k in new[] { 1f, 0.66f, 0.33f }) { var l = new List<Vector3>(); for (int s = 0; s <= 72; s++) l.Add(Up(c, q + Curve2.Unit(s * MathF.Tau / 72) * r * k, 0.8f)); o.Poly3(l, new Color(col, k == 1 ? 0.95f : 0.35f), k == 1 ? 2.4f : 1.2f); }
            float ring = c.Centers[i].Ring; if (ring > City.RingMin) for (int s = 0; s < 48; s++) { var l = new List<Vector3>(); for (int j = 0; j <= 2; j++) l.Add(Up(c, q + Curve2.Unit((s + j * 0.3f) * MathF.Tau / 48) * r * ring, 0.8f)); o.Poly3(l, new Color(0.62f, 0.86f, 0.62f, 0.9f), 2f); } // the ring around it: no high-rises, taller apartments, garages below
            if (ring > City.RingMin && (i == lit || c.Centers.Count == 1)) o.Label(Up(c, q + new Vector2(0, r * ring), 3), "Ring: no high-rises, taller Apartments, parking below", Colors.White, Vector2.Zero, 12);
            o.Ring(Up(c, q, 1), 9, col, 3); o.Label(Up(c, q, 14), $"{Center.Name(kind)}, {Units.Len(r)}", Colors.White, Vector2.Zero, 13);
        }
    }
}

/// <summary>Places utilities, services, parks and landmarks beside a road.</summary>
public sealed class CivicTool : ITool
{
    readonly City _c; readonly BuildingView _v; readonly Action<string, int> _toast; public CivicDef Def; City.Placement _pl; Vector2? _quiet; /* just placed here: nothing to say until the mouse moves on */ public event Action Placed;
    public CivicTool(City c, BuildingView v, Action<string, int> toast) { _c = c; _v = v; _toast = toast; }
    public string Hint => Def == null ? "" : Def.Group == "Parks" ? "Move along a road or foot path and click to place" : "Move along a road and click to place";
    public void Enter() { } public void Exit() { _v.Ghost(null, null, 0, false); _pl = null; } public bool Cancel() => false;
    public void Hover(Vector2 p, bool overUi) { if (_quiet is { } was && p.DistanceTo(was) > 10) _quiet = null; if (Def == null || overUi || _quiet != null) { _v.Ghost(null, null, 0, false); _pl = null; return; } _pl = _c.PlanCivic(Def, p); _v.Ghost(Def, _pl.Quad, _pl.Y, _pl.Error == null); }
    public void Click(Vector2 p, bool pressed)
    {
        if (!pressed || _pl == null) return; if (_pl.Error != null) { _toast(_pl.Error, 2); Sfx.Play("deny"); return; } _c.PlaceCivic(_pl); Sfx.Play("build"); _quiet = p; Placed?.Invoke(); Hover(p, false);
    }
    public void DrawOverlay(Overlay o)
    {
        if (_pl == null) return; bool ok = _pl.Error == null; var col = ok ? new Color(0.45f, 0.80f, 1f) : new Color(1f, 0.42f, 0.34f); var l = _pl.Quad.Append(_pl.Quad[0]).Select(q => new Vector3(q.X, Math.Max(_pl.Y, _c.Hf.Sample(q.X, q.Y)) + 0.4f, q.Y)).ToList(); o.Poly3(l, col, 2);
        if (Def.Stop == RoadKind.Subway && _c.PlatformOf(_pl) is { } deep) Below(o, _pl, deep.c, deep.y, col); var c = (_pl.Quad[0] + _pl.Quad[2]) / 2; var at = new Vector3(c.X, _pl.Y + 0.5f, c.Y); if (Def.Radius > 0 && (Def.Police + Def.Fire + Def.Health + Def.School + Def.High + Def.College + Def.Culture + Def.Park > 0 || Def.Air > 0 || Def.Look == Look.BusDepot)) o.Ring(at, Def.Radius, new Color(col, 0.55f), 1.5f); if (Def.Stop is { } track) { var k = City.KindOf(track); o.Ring(at, City.CircleOf(k), new Color(col, 0.7f), 1.8f); if (ok) { o.Label(at + Vector3.Up * 6, LineTool.InReach(_c, c, k), new Color(0.6f, 1f, 0.7f), new Vector2(18, -4), 13); o.Label(at + Vector3.Up * 6, $"Who lives inside the circle can walk here: up to {LineTool.Foot(k)}", new Color(0.7f, 0.9f, 1f), new Vector2(18, 18), 13); } }
        o.Label(at + Vector3.Up * 6, ok ? $"{Def.Name}    {City.Usd(_pl.Cost)}" + (_pl.Lost > 0 ? $"    buys out {_pl.Lost}" : "") : _pl.Error, ok ? Colors.White : new Color(1, 0.6f, 0.5f), new Vector2(18, -26));
    }
    /// <summary>The platform under a subway station that is not built yet, and the way down to it.</summary>
    public static void Below(Overlay o, City.Placement pl, Curve2 c, float y, Color col)
    {
        Vector3 P(float s, float side, float up) { var q = c.Offset(s, side); return new(q.X, y + up, q.Y); } foreach (float up in new[] { 0f, 5f }) o.Poly3(new() { P(0, -6.5f, up), P(c.Length, -6.5f, up), P(c.Length, 6.5f, up), P(0, 6.5f, up), P(0, -6.5f, up) }, new Color(col, up == 0 ? 0.95f : 0.5f), up == 0 ? 2.4f : 1.5f); foreach (float s in new[] { 0, c.Length }) foreach (float side in new[] { -6.5f, 6.5f }) o.Line3(P(s, side, 0), P(s, side, 5), new Color(col, 0.6f), 1.5f);
        float m = c.Length / 2; o.Line3(P(m, 0, 5), new Vector3(P(m, 0, 0).X, pl.Y, P(m, 0, 0).Z), new Color(1, 1, 1, 0.6f), 1.5f, true);
    }
}

/// <summary>Takes away buildings, roads, paths and trees. Click or drag.</summary>
public sealed class BulldozeTool : ITool
{
    readonly City _c; readonly BuildingView _v; readonly RoadView _r; Building _b; RoadEdge _e, _t; List<Building> _face = new(); int _faceFor; bool _down; Vector2 _p; List<RoadEdge> _all = new(); readonly List<int> _slots = new(); float _cool; public float? Aim; /// <summary>The tunnel under the pointer, as if the ground were glass, and whether tunnels are in view. Set by the game before each Hover.</summary>
    public RoadEdge Under; public bool Glass; bool _press, _wall; /// <summary>The tall building the pointer is on. Seen at a slant, the ground behind it belongs to somebody else.</summary>
    public Building Seen; /* the sign over a street that the pointer is on, and the one that would go */ public (RoadEdge e, RoadSign sign)? SeenSign, Sign; public SignView Signs; public bool Digs => _t is { T.IsSubway: true };
    readonly Action<string, int> _toast; bool _told; public BulldozeTool(City c, BuildingView v, RoadView r, Action<string, int> toast = null) { _c = c; _v = v; _r = r; _toast = toast; } /// <summary>Homes and shops have to be bought, and there is not enough money for it. What belongs to the city can always go: a poor city saves that way.</summary>
    bool Poor => (_b != null ? _b.Civic == null ? _c.BuyOut(_b) : 0 : _t == null && _e != null && _face.Any(b => b.Civic == null) ? _all.Sum(_c.ClearCost) + _face.Sum(_c.BuyOut) : 0) > Math.Max(0, _c.Purse);
    public string Hint => "Click or drag to demolish.  Ctrl+Z brings it back" + (_all.Count > 1 ? ".  Shift  only this piece of the ramp" : "") + (!_c.Rail.Edges.Values.Any(e => e.T.IsSubway) ? "" : Glass ? ".  Subway tunnels go first while the Transit view is on" : ".  For subway tunnels, turn on the Transit view"); public void Enter() { } public void Exit() { Mark(null, null); Sign = null; Signs?.Light(null); _t = null; _down = false; } public bool Cancel() => false;
    void Mark(Building b, RoadEdge e) { _b = b; if (e != null && (e != _e || _faceFor != _c.Buildings.Count)) { _face = _c.Facing(e); _faceFor = _c.Buildings.Count; } _e = e; _all = e == null ? new() : Input.IsKeyPressed(Godot.Key.Shift) ? new() { e } : City.RampOf(e); if (e != null) _v.HighlightAll(_face); else _v.Highlight(b); var now = _all.Select(x => x.Slot).Where(s => s >= 0).ToList(); if (!now.SequenceEqual(_slots)) { foreach (int s in _slots) _r.SetHighlight(s, 0); foreach (int s in now) _r.SetHighlight(s, 1); _slots.Clear(); _slots.AddRange(now); _r.PushData(); } }
    public void Hover(Vector2 p, bool overUi)
    {
        Sign = overUi || _down && !_press ? null : SeenSign; Signs?.Light(Sign); if (Sign != null) { Mark(null, null); _t = null; _p = p; if (_down && _press) { _c.RemoveSign(Sign.Value.e, Sign.Value.sign); Sign = SeenSign = null; _down = false; Sfx.Play("bulldoze"); } return; }
        if (overUi) { Mark(null, null); _t = null; return; } _p = p; if (_press) _wall = Seen != null; if (Seen != null && (_wall || !_down) && !(Glass && Under != null) && _c.Buildings.ContainsKey(Seen.Id)) { _t = null; Mark(Seen, null); if (_down && _cool <= 0) Hit(); return; } var e = _c.RoadAt(p, 20, Aim, out float s); if (e != null) { e.C.Closest(p, out float d); if (d > e.T.Half) e = null; } /* what is left of a ramp lies mostly inside its highway: it is easy to hit all the same */ if (e == null || e.T.TakesMergeLane) { var r = _c.RoadAt(p, 7, Aim, out float rs, x => x.T.Kind == RoadKind.Ramp && x.Length < 60 && City.RampOf(x).Sum(q => q.Length) < 60); if (r != null) { e = r; s = rs; } }
        // Tracks run above roads, on them or beside them: whichever is at the height of the pointer.
        _t = City.Pointed(_c.Rail, p, 6, Aim, out float ts); if (_t != null && e != null && Aim is { } y && MathF.Abs(_t.HeightAt(ts) - y) > MathF.Abs(e.HeightAt(s) - y) + 0.5f) _t = null; if (_t != null) e = null; var b = e == null && _t == null ? _c.BuildingAt(p) : null; if (Under != null && (Glass || (_press || !_down) && b == null && e == null && _t == null && _c.PropAt(p, 2.6f) == null && !_c.TreesAt(p, 7))) { _t = Under; b = null; e = null; } Mark(b, e); if (_down && _cool <= 0) Hit();
    }
    public void Process(float dt) => _cool -= dt;
    void Hit() { if (_b == null && _t is not { T.IsSubway: true } && _c.PropAt(_p, 2.6f) is { } prop) { _c.Props.Remove(prop); _cool = 0.18f; Sfx.Play("bulldoze"); return; } if (Poor) { _cool = 0.18f; if (!_told) { _toast?.Invoke("Not enough money to buy this out", 2); Sfx.Play("deny"); } _told = true; return; } if (_b != null) { var b = _b; Mark(null, null); _c.Bulldoze(b); } else if (_t != null) { var t = _t; _t = null; _c.BulldozeTrack(t); } else if (_e != null) { var l = _all; Mark(null, null); _c.Bulldoze(l); } else { _c.BulldozeTrees(_p, 7); return; } _cool = 0.18f; Sfx.Play("bulldoze"); }
    public void Click(Vector2 p, bool pressed) { _down = pressed; if (pressed) { _cool = 0; _told = false; _press = true; Hover(p, false); _press = false; } }
    public void DrawOverlay(Overlay o) { float y = Math.Max(_c.Hf.Sample(_p.X, _p.Y), 0) + 1; string t = Sign is { } sg ? $"{(sg.sign.Words != "" ? sg.sign.Words : Special.Of(sg.sign.Look).Name)}    {City.Usd(_c.SignClearCost)}" : _b != null ? People.PlaceName(_c, _b) + (_b.IsHome && _b.Count > 0 ? $"    {_b.Count} people move out" : "") + $"    {City.Usd(_c.BuyOut(_b))}" : _t != null ? $"{_t.Name}    {City.Usd(_c.TrackClearCost(_t))}" : _e != null ? $"{_e.Name}{(_face.Count > 0 ? $" and {(_face.Count == 1 ? "1 building" : $"{_face.Count} buildings")} on it" : "")}    {City.Usd(_all.Sum(_c.ClearCost) + _face.Sum(_c.BuyOut))}" : null; if (_t != null) { var l = new List<Vector3>(); for (int i = 0; i <= 12; i++) l.Add(_t.Pos(_t.Length * i / 12) + Vector3.Up * 0.6f); o.Poly3(l, new Color(1, 0.4f, 0.3f), 4); if (_t.T.IsSubway) { y = _t.HeightAt(_t.C.Closest(_p, out _)) + 6; t = $"{_t.Name}, below the ground    {City.Usd(_c.TrackClearCost(_t))}"; } } if (t != null) o.Label(new Vector3(_p.X, y, _p.Y), Poor ? t + "    not enough money" : t, new Color(1, 0.75f, 0.7f), new Vector2(18, -26)); else o.Ring(new Vector3(_p.X, y, _p.Y), 7, new Color(1, 0.5f, 0.4f, 0.8f), 1.6f); }
}

/// <summary>Puts down any house, shop, office or tree, one by one or a whole row along a street. In dev mode also cars and people, and anything anywhere.</summary>
public sealed partial class AssetTool : ITool
{
    public enum Kind { Building, Tree, Car, Person }
    readonly City _c; readonly BuildingView _v; Vector2 _p; bool _down, _ok; Vector2 _last; float _snapped; bool _near;
    public Kind What = Kind.Building; public Look Look = Look.House; public int Type, Stage = 2, Wealth = 2, Seed = 1; public float Turn; public bool Snap = true, Level = true; public int W_ = 0, D_ = 0;
    public AssetTool(City c, BuildingView v) { _c = c; _v = v; }
    /// <summary>One of the unique buildings in the hand.</summary>
    public void Take(Look l) { What = Kind.Building; Look = l; Stage = 4; Wealth = 2; Turn = 0; W_ = D_ = 0; Snap = Level = true; } bool Only => Special.Of(Look) != null;
    string _why; double _cost; (RoadEdge e, float s, float side)? _on, _row; public string Hint => Street ? "Click a street to put it up     Right click  done" : What == Kind.Building && Special.Of(Look) is { Water: true } ? "Click in the water off a street along the shore     Right click  done" : What == Kind.Building && Only ? "Click beside a street to put it up     [ ]  turn     Right click  done" : What == Kind.Building ? "Click to place, or hold and pull along a street for a row     [ ]  turn     , .  size     Tab  another version" + (_c.Free ? "     Shift  anywhere" : "") : What == Kind.Tree ? "Hold to plant     , .  height" : "Click to place     [ ]  turn     Tab  another one";
    public (int w, int d) Size() { if (CivicDef.Of(Look) != null) return _c.CivicSize(Look); var (w0, w1, d0, d1) = Lots.SizeWish(Look, Stage); return (Math.Clamp((w0 + w1 + 1) / 2 + W_, w0, w1), Math.Clamp(Math.Min(d1, d0 + 1) + D_, d0, d1)); }
    public void Enter() { } public void Exit() { _v.GhostAny(null, 0, null, 0); Signs?.Ghost(null, 0, Look, "", false); Drop(); } public bool Cancel() => false;
    public bool Key(Key k)
    {
        float step = MathF.PI / 12; switch (k) { case Godot.Key.Bracketleft: Turn -= step; return true; case Godot.Key.Bracketright: Turn += step; return true; case Godot.Key.Tab: Seed++; return true; case Godot.Key.Comma: Stage = Math.Max(1, Stage - 1); return true; case Godot.Key.Period: Stage = Math.Min(8, Stage + 1); return true; } return false;
    }
    float TreeHeight => (Type == 4 ? 0.6f : 3f) + Stage * (Type == 4 ? 0.35f : 1.9f);
    public void Hover(Vector2 p, bool overUi)
    {
        _ok = !overUi; _on = null; if (!_ok || !Street) Signs?.Ghost(null, 0, Look, "", false); if (!_ok) { _v.GhostAny(null, 0, null, 0); return; } if (Street) { _v.GhostAny(null, 0, null, 0); HoverSign(p); return; } _p = p; _near = false; _snapped = Turn;
        if (What == Kind.Building)
        {
            if (_down && _row != null) { Pull(p); return; } if (_quiet is { } was) { if (p.DistanceTo(was) < 9) { _ok = false; _v.GhostAny(null, 0, null, 0); return; } _quiet = null; } var (w, d) = Size(); bool any = _c.Free && Input.IsKeyPressed(Godot.Key.Shift); if ((Snap || !_c.Free) && !any)
            {
                // Beside a road the lot turns to face it and lines up with the pavement.
                var e = _c.Net.Nearest(p, d * W.Cell * 0.5f + 26, out float s, x => x.T.Zonable);
                if (Special.Of(Look) is { Water: true }) { /* out from the shore, its front to the nearest street */ e = _c.Net.Nearest(p, d * W.Cell * 0.5f + City.ShoreReach + 30, out s, x => x.T.Zonable); if (e != null) { var to = e.C.At(s) - p; float gap = to.Length() - d * W.Cell * 0.5f - e.T.Half; if (to.Length() > 1) { to = to.Normalized(); if (gap < 4) _p = e.C.At(s) - to * (d * W.Cell * 0.5f + e.T.Half + 0.05f); _snapped = MathF.Atan2(to.Y, to.X); } _near = gap <= City.ShoreReach; _on = (e, s, 1); } }
                else if (e != null) { var r = e.C.Right(s); float side = (p - e.C.At(s)).Dot(r) >= 0 ? 1 : -1; s = Math.Clamp(s, 0, e.Length); Line(e, s, side, d); }
            }
            var q = City.FreeQuad(_p, _snapped, w, d); _cost = _c.Free ? 0 : _c.PlaceCost(Look, Stage, Wealth, Seed, _p, w, d); _why = _c.HasUnique(Look) ? "Your city has this one already. There is only one of each" : any ? null : Error(q) ?? (!_c.Free && !_near ? "Needs a street next to it" : _c.Purse < _cost ? "Not enough money" : null); bool hill = Terraces.Of(Look) != null; float at = hill ? _c.FrontHeight(q) : _c.FreeHeight(q); _v.GhostAny(new BuildingSpec(Look, (byte)w, (byte)d, (byte)Stage, (byte)Wealth, hill ? Terraces.SeedFor(_c.Hf, Look, Seed, q, at) : Seed), at, q, 1);
        }
        else { _v.GhostAny(null, 0, null, 0); if (_down && What == Kind.Tree && _p.DistanceTo(_last) > TreeHeight * 0.45f) Put(); }
    }
    string Error(Vector2[] q) => _c.PlaceError(q, Look) ?? (_on is { } o && o.e.BridgeAt(o.s) ? "The street is a bridge here" : null);
    /// <summary>Beside this street, facing it.</summary>
    void Line(RoadEdge e, float s, float side, int d) { _on = (e, s, side); var o = e.C.Right(s) * side; _p = e.C.At(s) + o * (e.T.Half + d * W.Cell * 0.5f + 0.05f); _snapped = MathF.Atan2(-o.Y, -o.X) + MathF.Round(Turn / (MathF.PI / 2)) * MathF.PI / 2; _near = true; }
    /// <summary>A row pulled along a street: one lot beside the other as far as the mouse has come, leaving out what is taken. It goes round corners with the mouse.</summary>
    void Pull(Vector2 p)
    {
        var (w, d) = Size(); float wide = w * W.Cell + 0.02f, reach = d * W.Cell * 0.5f + 26; var row = _row.Value; _why = null;
        if (!_c.Net.Edges.ContainsKey(row.e.Id) || row.e.C.At(row.e.C.Closest(p, out _)).DistanceTo(p) > row.e.T.Half + d * W.Cell + 4) { var next = _c.Net.Nearest(p, reach, out float ns, x => x.T.Zonable); if (next == null) { _v.GhostAny(null, 0, null, 0); return; } if (next != row.e) { row = (next, Math.Clamp(ns, 0, next.Length), (p - next.C.At(ns)).Dot(next.C.Right(ns)) >= 0 ? 1 : -1); _first = true; } }
        float m = Math.Clamp(row.e.C.Closest(p, out _), 0, row.e.Length);
        while (_steps++ < 30)
        {
            float way = m >= row.s ? 1 : -1, s = _first ? row.s : row.s + way * wide; bool found = false;
            for (; way * (m - s) >= (_first ? 0 : -wide * 0.25f) && s >= 0 && s <= row.e.Length; s += way * 2) { Line(row.e, s, row.side, d); if (Error(City.FreeQuad(_p, _snapped, w, d)) == null) { found = true; break; } }
            if (!found) break; _cost = _c.Free ? 0 : _c.PlaceCost(Look, Stage, Wealth, Seed, _p, w, d); if (_c.Purse < _cost) { _why = "Not enough money"; break; } Put(); row.s = s; _first = false;
        }
        _row = row; Line(row.e, row.s, row.side, d); _v.GhostAny(null, 0, null, 0);
    }
    void Put()
    {
        var r = new Random(Seed * 7919 + (int)(_p.X * 10)); _last = _p; float y = Math.Max(_c.Hf.Sample(_p.X, _p.Y), 0);
        switch (What)
        {
            case Kind.Building: { var (w, d) = Size(); if (_c.PlaceFree(Look, Stage, Wealth, Seed, _p, _snapped, w, d, Level) == null) { Sfx.Play("deny"); break; } _made++; _paid += _cost; Seed = (Seed * 1103 + 12345) & 0xFFFF; /* the next one looks different */ Sfx.Play("build"); break; }
            case Kind.Tree: if (!(_c.Free && Input.IsKeyPressed(Godot.Key.Shift)) && !_c.TreeFits(_p, Type, TreeHeight)) { if (!_down) { Say("No room for a tree here", 2); Sfx.Play("deny"); } break; } if (!_c.PayTree()) { Sfx.Play("deny"); break; } _c.PlaceTree(Type, _p + new Vector2((float)r.NextDouble() - 0.5f, (float)r.NextDouble() - 0.5f), TreeHeight * (0.85f + 0.3f * (float)r.NextDouble()), (float)r.NextDouble() * 6.28f); break;
            case Kind.Car: { var e = _c.Net.Nearest(_p, 9, out float s); if (e != null) y = e.HeightAt(s); _c.PlaceProp(PropKind.Car, Type, Seed % VehicleRenderer.PaintCount, new Vector3(_p.X, y, _p.Y), Turn); Sfx.Play("click"); break; }
            default: { var e = _c.Net.Nearest(_p, 9, out float s); if (e != null) y = e.HeightAt(s) + 0.14f; _c.PlaceProp(PropKind.Person, Type, Seed % 256, new Vector3(_p.X, y, _p.Y), Turn); Sfx.Play("click"); break; }
        }
    }
    int _steps, _made; double _paid; bool _first; Vector2? _quiet; /* just placed here: nothing to say until the mouse moves on */ public Action<string, int> Say = (_, _) => { }; public void Click(Vector2 p, bool pressed)
    {
        if (Street) { if (pressed) ClickSign(); return; }
        if (!pressed) { if (_down && What == Kind.Building && _made > 0) _quiet = p; Drop(); return; } if (!_ok) return; Drop(); _steps = 0; _made = 0; _paid = 0; _first = false;
        if (What != Kind.Building) { Put(); _down = true; return; } _c.BeginGroup("asset"); _down = true;
        if (_why != null) { Say(_why + (_c.Free && !Only ? ". Hold Shift to build it anyway" : ""), 2); Sfx.Play("deny"); _first = true; /* taken here, but a pull goes on to the free spots further along */ } else Put(); _row = Only ? null : _on;
    }
    /// <summary>The button is up: everything placed in one pull is one step to undo.</summary>
    void Drop() { if (_down && What == Kind.Building) _c.EndGroup(); _down = false; _row = null; }
    public void Process(float dt) => _steps = 0;
    public void DrawOverlay(Overlay o)
    {
        if (Street) { DrawSign(o); return; } if (!_ok) return; float y = Math.Max(_c.Hf.Sample(_p.X, _p.Y), 0) + 0.4f; var at = new Vector3(_p.X, y, _p.Y); if (_down && _row != null && What == Kind.Building && _why == null && _made > 0) { o.Label(at + Vector3.Up * 4, $"{_made} {(_made == 1 ? "building" : "buildings")}" + (_c.Free ? "" : "    " + City.Usd(_paid)), Colors.White, new Vector2(18, -26)); return; } bool bad = What == Kind.Building && _why != null; var col = bad ? new Color(1f, 0.42f, 0.34f) : new Color(0.72f, 0.62f, 1f); if (bad) { var (w1, d1) = Size(); var q1 = City.FreeQuad(_p, _snapped, w1, d1); o.Poly3(q1.Append(q1[0]).Select(v => new Vector3(v.X, Math.Max(_c.Hf.Sample(v.X, v.Y), 0) + 0.5f, v.Y)).ToList(), col, 2); o.Label(at + Vector3.Up * 4, _why == "Not enough money" ? $"Not enough money: {City.Usd(_cost)}" : _why, col, new Vector2(18, -26)); return; }
        if (What == Kind.Building) { var (w, d) = Size(); var q = City.FreeQuad(_p, _snapped, w, d); o.Poly3(q.Append(q[0]).Select(v => new Vector3(v.X, Math.Max(_c.Hf.Sample(v.X, v.Y), 0) + 0.5f, v.Y)).ToList(), col, 2); o.Label(at + Vector3.Up * 4, $"{(CivicDef.Of(Look)?.Name ?? People.Words(Look))}    {Units.Size(w * 8, d * 8)}{(CivicDef.Of(Look) == null ? $"    size {Stage}" : "")}{(_c.Free ? "" : "    " + City.Usd(_cost))}", Colors.White, new Vector2(18, -26)); }
        else if (What == Kind.Tree) { o.Ring(at, 2.5f, col, 1.6f); o.Label(at, Units.Size(TreeHeight), Colors.White, new Vector2(18, -26)); }
        else { var f = new Vector3(MathF.Cos(Turn), 0, MathF.Sin(Turn)); o.Ring(at, What == Kind.Car ? 2.4f : 0.8f, col, 1.6f); o.Line3(at, at + f * (What == Kind.Car ? 4 : 1.6f), col, 2); }
    }
}

/// <summary>Picks up a building the player placed and puts it down somewhere else. Where there is none, it takes hold of roads (Roads/RoadGrab.cs).</summary>
public sealed class MoveTool : ITool
{
    readonly City _c; readonly BuildingView _v; readonly Action<string, int> _toast; Building _over, _b; City.Placement _pl; Vector2 _p; float _turn; bool _ok; /// <summary>The tall building the pointer is on.</summary>
    public Building Seen; /// <summary>The building in hand.</summary>
    public Building Held => _b; /// <summary>Junctions, ends and bends of roads.</summary>
    public RoadGrab Roads; bool RoadNow => _b == null && _over == null && Roads != null; public MoveTool(City c, BuildingView v, Action<string, int> toast) { _c = c; _v = v; _toast = toast; }
    bool Loose => _b != null && (_b.Civic == null || _c.Free && Input.IsKeyPressed(Godot.Key.Shift));
    public string Hint => RoadNow && (Roads.Held || Roads.Over) ? Roads.Hint : _b == null ? "Click a building you placed, or drag a junction, a bend or the end of a road" : _b.Civic == null ? "Click to put it down     [ ]  turn     right-click  put it back" : "Move along a road and click to put it down     right-click  put it back";
    /// <summary>Starts with this building already in hand.</summary>
    public void Take(Building b) { _b = City.CanMove(b) ? b : null; _over = null; if (_b != null) _turn = MathF.Atan2(_b.Front.Y, _b.Front.X); _v.Highlight(_b); }
    public void Enter() { } public void Exit() { Drop(); _v.Highlight(null); _over = null; Roads?.Drop(); } void Drop() { _b = null; _pl = null; _v.Ghost(null, null, 0, false); _v.GhostAny(null, 0, null, 0); }
    public bool Cancel() { if (Roads is { Held: true }) { Roads.Drop(); return true; } if (_b == null) return false; Drop(); _v.Highlight(null); return true; }
    public bool Key(Key k) { if (_b == null || k is not (Godot.Key.Bracketleft or Godot.Key.Bracketright)) return false; _turn += (k == Godot.Key.Bracketleft ? -1 : 1) * MathF.PI / 12; return true; }
    public void Hover(Vector2 p, bool overUi)
    {
        _ok = !overUi; _p = p; if (_b != null && !_c.Buildings.ContainsKey(_b.Id)) Drop(); if (overUi) { _v.Ghost(null, null, 0, false); _v.GhostAny(null, 0, null, 0); _pl = null; Roads?.Hide(); return; }
        if (Roads is { Held: true }) { Roads.Hover(p); return; } if (_b == null) { var o = Seen ?? _c.BuildingAt(p); if (!City.CanMove(o) || !_c.Buildings.ContainsKey(o.Id)) o = null; if (o != _over) { _over = o; _v.Highlight(o); } if (o == null) Roads?.Hover(p); else Roads?.Hide(); return; }
        if (Loose) { _pl = null; var q = City.FreeQuad(p, _turn, _b.Spec.WidthCells, _b.Spec.DepthCells); _v.GhostAny(_b.Spec, _c.FreeHeight(q), q, 1); return; } _pl = _c.PlanMove(_b, p); _v.Ghost(_b.Civic, _pl.Quad, _pl.Y, _pl.Error == null);
    }
    public void Click(Vector2 p, bool pressed)
    {
        if (RoadNow && (_ok || Roads.Held)) Roads.Click(p, pressed); if (!pressed || !_ok) return; if (_b == null) { if (_over != null) { Take(_over); Sfx.Play("click"); Hover(p, false); } return; } if (Loose) { if (_c.MoveFree(_b, p, _turn) == null) { _toast("Not enough money", 2); Sfx.Play("deny"); return; } Sfx.Play("build"); Drop(); _v.Highlight(null); return; }
        if (_pl == null) return; if (_pl.Error != null) { _toast(_pl.Error, 2); Sfx.Play("deny"); return; } _c.Move(_pl); Sfx.Play("build"); Drop(); _v.Highlight(null);
    }
    public void DrawOverlay(Overlay o)
    {
        if (RoadNow) { Roads.DrawOverlay(o); return; } if (_b == null) { if (_over != null && _ok) o.Label(new Vector3(_p.X, Math.Max(_c.Hf.Sample(_p.X, _p.Y), 0) + 1, _p.Y), $"{People.PlaceName(_c, _over)}    move for {(_over.Civic != null ? City.Usd(_c.PriceOf(_over.Civic) * City.MoveShare) : _c.Free ? "free" : City.Usd(_c.Worth(_over) * 0.6 * City.MoveShare))}", Colors.White, new Vector2(18, -26)); return; }
        var was = new Vector3(_b.Center.X, _b.Y + 1, _b.Center.Y); o.Line3(was, new Vector3(_p.X, Math.Max(_c.Hf.Sample(_p.X, _p.Y), 0) + 1, _p.Y), new Color(1, 1, 1, 0.5f), 1.5f, true); if (_pl == null) return; bool ok = _pl.Error == null; var col = ok ? new Color(0.45f, 0.80f, 1f) : new Color(1f, 0.42f, 0.34f); o.Poly3(_pl.Quad.Append(_pl.Quad[0]).Select(q => new Vector3(q.X, Math.Max(_pl.Y, _c.Hf.Sample(q.X, q.Y)) + 0.4f, q.Y)).ToList(), col, 2);
        if (_b.Civic.Stop == RoadKind.Subway && _c.PlatformOf(_pl) is { } deep) CivicTool.Below(o, _pl, deep.c, deep.y, col); var c = (_pl.Quad[0] + _pl.Quad[2]) / 2; var at = new Vector3(c.X, _pl.Y + 0.5f, c.Y); if (_b.Civic.Radius > 0 && _b.Civic.Group is "Safety" or "Health" or "Education" or "Parks") o.Ring(at, _b.Civic.Radius, new Color(col, 0.55f), 1.5f); if (_b.Civic.Stop is { } track) o.Label(at + Vector3.Up * 6, LineTool.InReach(_c, c, City.KindOf(track)), new Color(0.6f, 1f, 0.7f), new Vector2(18, -4), 13); o.Label(at + Vector3.Up * 6, ok ? $"{_b.Name ?? _b.Civic.Name}    {City.Usd(_pl.Cost)}" + (_pl.Lost > 0 ? $"    buys out {_pl.Lost}" : "") : _pl.Error, ok ? Colors.White : new Color(1, 0.6f, 0.5f), new Vector2(18, -26));
    }
}