using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

public enum ZoneBrush { Box, Brush, Fill }

/// <summary>Paints zones: drag a box, brush along a road, or fill a block. Hold Shift to clear.</summary>
public sealed class ZoneTool : ITool
{
    readonly City _c; readonly ZoneView _v; readonly Action<string, int> _toast; public Zone Zone = Zone.ResLow; public ZoneBrush Brush = ZoneBrush.Box; Vector2? _a; Vector2 _p; List<ZoneCell> _hit = new(); bool _down; float _yaw; public Func<float> Yaw = () => 0;
    public ZoneTool(City c, ZoneView v, Action<string, int> toast) { _c = c; _v = v; _toast = toast; }
    public string Hint => (Brush == ZoneBrush.Box ? "Drag a box over the plots" : Brush == ZoneBrush.Brush ? "Hold and paint" : "Click a plot to fill its side of the street") + "     Shift  clear";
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
            return c.St.Cells.Where(x => x != null && Free(x)).ToList();
        }
        if (_a is not { } a) { var one = _c.Zones.CellAt(_p); return one != null && Free(one) ? new() { one } : new(); }
        // The box turns with the camera, so it always looks square on screen.
        var u = Curve2.Unit(-_yaw); var w = Curve2.RightOf(u); var d = _p - a; float x0 = Math.Min(0, d.Dot(u)), x1 = Math.Max(0, d.Dot(u)), y0 = Math.Min(0, d.Dot(w)), y1 = Math.Max(0, d.Dot(w)); var r = new Rect2(a, Vector2.Zero).Expand(_p).Expand(a + u * d.Dot(u)).Expand(a + w * d.Dot(w));
        return _c.Zones.CellsIn(r).Where(c => { var q = c.C - a; float x = q.Dot(u), y = q.Dot(w); return x >= x0 && x <= x1 && y >= y0 && y <= y1 && Free(c); }).ToList();
    }
    bool Free(ZoneCell c) => c.B?.Civic == null;
    void Paint() { int n = _c.PaintZone(_hit, Use); if (n > 0) Sfx.Play("zone"); else if (n < 0) { _toast("Not enough money", 2); Sfx.Play("deny"); } }
    public void Click(Vector2 p, bool pressed)
    {
        if (pressed) { _yaw = MathF.Round(Yaw() / (MathF.PI / 4)) * MathF.PI / 4; _down = true; _a = Brush == ZoneBrush.Box ? p : null; Hover(p, false); if (Brush != ZoneBrush.Box) Paint(); }
        else if (_down) { _down = false; if (Brush == ZoneBrush.Box && _a != null) { Hover(p, false); Paint(); } _a = null; _hit.Clear(); _v.Preview(null, default); }
    }
    public void DrawOverlay(Overlay o)
    {
        if (_hit.Count == 0) return; var z = Use; int n = _hit.Count(c => c.Zone != z); if (n == 0 && !_down) return; float y = Math.Max(_c.Hf.Sample(_p.X, _p.Y), 0) + 1;
        o.Label(new Vector3(_p.X, y, _p.Y), z == Zone.None ? $"Clear {n} plots" : $"{n} plots    {City.Usd(n * City.ZoneCost[(int)z])}", Colors.White, new Vector2(18, -26));
        if (_a is { } a) { var u = Curve2.Unit(-_yaw); var w = Curve2.RightOf(u); var d = _p - a; Vector3 V(Vector2 q) => new(q.X, Math.Max(_c.Hf.Sample(q.X, q.Y), 0) + 0.6f, q.Y); var b = a + u * d.Dot(u); var e = a + w * d.Dot(w); foreach (var (s, t) in new[] { (a, b), (b, _p), (_p, e), (e, a) }) o.Line3(V(s), V(t), new Color(1, 1, 1, 0.8f), 1.6f); }
    }
}

/// <summary>Places utilities, services, parks and landmarks beside a road.</summary>
public sealed class CivicTool : ITool
{
    readonly City _c; readonly BuildingView _v; readonly Action<string, int> _toast; public CivicDef Def; City.Placement _pl; public event Action Placed;
    public CivicTool(City c, BuildingView v, Action<string, int> toast) { _c = c; _v = v; _toast = toast; }
    public string Hint => Def == null ? "" : Def.Group == "Parks" ? "Move along a road or foot path and click to place" : "Move along a road and click to place";
    public void Enter() { } public void Exit() { _v.Ghost(null, null, 0, false); _pl = null; } public bool Cancel() => false;
    public void Hover(Vector2 p, bool overUi) { if (Def == null || overUi) { _v.Ghost(null, null, 0, false); _pl = null; return; } _pl = _c.PlanCivic(Def, p); _v.Ghost(Def, _pl.Quad, _pl.Y, _pl.Error == null); }
    public void Click(Vector2 p, bool pressed)
    {
        if (!pressed || _pl == null) return; if (_pl.Error != null) { _toast(_pl.Error, 2); Sfx.Play("deny"); return; } _c.PlaceCivic(_pl); Sfx.Play("build"); Placed?.Invoke(); Hover(p, false);
    }
    public void DrawOverlay(Overlay o)
    {
        if (_pl == null) return; bool ok = _pl.Error == null; var col = ok ? new Color(0.45f, 0.80f, 1f) : new Color(1f, 0.42f, 0.34f); var l = _pl.Quad.Append(_pl.Quad[0]).Select(q => new Vector3(q.X, Math.Max(_pl.Y, _c.Hf.Sample(q.X, q.Y)) + 0.4f, q.Y)).ToList(); o.Poly3(l, col, 2);
        var c = (_pl.Quad[0] + _pl.Quad[2]) / 2; var at = new Vector3(c.X, _pl.Y + 0.5f, c.Y); if (Def.Radius > 0 && (Def.Police + Def.Fire + Def.Health + Def.School + Def.High + Def.College + Def.Culture + Def.Park > 0 || Def.Air > 0 || Def.Look == Look.BusDepot)) o.Ring(at, Def.Radius, new Color(col, 0.55f), 1.5f);
        o.Label(at + Vector3.Up * 6, ok ? $"{Def.Name}    {City.Usd(_pl.Cost)}" + (_pl.Lost > 0 ? $"    buys out {_pl.Lost}" : "") : _pl.Error, ok ? Colors.White : new Color(1, 0.6f, 0.5f), new Vector2(18, -26));
    }
}

/// <summary>Takes away buildings, roads, paths and trees. Click or drag.</summary>
public sealed class BulldozeTool : ITool
{
    readonly City _c; readonly BuildingView _v; readonly RoadView _r; Building _b; RoadEdge _e; bool _down; Vector2 _p; int _slot = -1; float _cool;
    public BulldozeTool(City c, BuildingView v, RoadView r) { _c = c; _v = v; _r = r; }
    public string Hint => "Click or drag to demolish.  Ctrl+Z brings it back"; public void Enter() { } public void Exit() { Mark(null, null); _down = false; } public bool Cancel() => false;
    void Mark(Building b, RoadEdge e) { _b = b; _e = e; _v.Highlight(b); int s = e?.Slot ?? -1; if (s != _slot) { if (_slot >= 0) _r.SetHighlight(_slot, 0); if (s >= 0) _r.SetHighlight(s, 1); _slot = s; _r.PushData(); } }
    public void Hover(Vector2 p, bool overUi)
    {
        if (overUi) { Mark(null, null); return; } _p = p; var e = _c.Net.Nearest(p, 14, out float s, x => true); if (e != null) { e.C.Closest(p, out float d); if (d > e.T.Half) e = null; } var b = e == null ? _c.BuildingAt(p) : null; Mark(b, e); if (_down && _cool <= 0) Hit();
    }
    public void Process(float dt) => _cool -= dt;
    void Hit() { if (_b == null && _c.PropAt(_p, 2.6f) is { } prop) { _c.Props.Remove(prop); _cool = 0.18f; Sfx.Play("bulldoze"); return; } if (_b != null) { var b = _b; Mark(null, null); _c.Bulldoze(b); } else if (_e != null) { var e = _e; Mark(null, null); _c.Bulldoze(e); } else { _c.BulldozeTrees(_p, 7); return; } _cool = 0.18f; Sfx.Play("bulldoze"); }
    public void Click(Vector2 p, bool pressed) { _down = pressed; if (pressed) { _cool = 0; Hover(p, false); } }
    public void DrawOverlay(Overlay o) { float y = Math.Max(_c.Hf.Sample(_p.X, _p.Y), 0) + 1; string t = _b != null ? People.PlaceName(_c, _b) + (_b.IsHome && _b.Count > 0 ? $"    {_b.Count} people move out" : "") + $"    {City.Usd(_c.BuyOut(_b))}" : _e != null ? $"{_e.Name}    {City.Usd(_c.ClearCost(_e))}" : null; if (t != null) o.Label(new Vector3(_p.X, y, _p.Y), t, new Color(1, 0.75f, 0.7f), new Vector2(18, -26)); else o.Ring(new Vector3(_p.X, y, _p.Y), 7, new Color(1, 0.5f, 0.4f, 0.8f), 1.6f); }
}

/// <summary>Dev mode: puts down any building, tree, car or person, anywhere.</summary>
public sealed class AssetTool : ITool
{
    public enum Kind { Building, Tree, Car, Person }
    readonly City _c; readonly BuildingView _v; Vector2 _p; bool _down, _ok; Vector2 _last; float _snapped; bool _near;
    public Kind What = Kind.Building; public Look Look = Look.OfficeTower; public int Type, Stage = 4, Wealth = 2, Seed = 1; public float Turn; public bool Snap = true, Level = true; public int W_ = 0, D_ = 0;
    public AssetTool(City c, BuildingView v) { _c = c; _v = v; }
    public string Hint => What == Kind.Building ? "Click to place     [ ]  turn     , .  size     Tab  another version     Shift  ignore roads" : What == Kind.Tree ? "Hold to plant     , .  height" : "Click to place     [ ]  turn     Tab  another one";
    public (int w, int d) Size() { if (CivicDef.Of(Look) != null) return _c.CivicSize(Look); var (w0, w1, d0, d1) = Lots.SizeWish(Look, Stage); return (Math.Clamp((w0 + w1 + 1) / 2 + W_, w0, w1), Math.Clamp(Math.Min(d1, d0 + 1) + D_, d0, d1)); }
    public void Enter() { } public void Exit() { _v.GhostAny(null, 0, null, 0); _down = false; } public bool Cancel() => false;
    public bool Key(Key k)
    {
        float step = MathF.PI / 12; switch (k) { case Godot.Key.Bracketleft: Turn -= step; return true; case Godot.Key.Bracketright: Turn += step; return true; case Godot.Key.Tab: Seed++; return true; case Godot.Key.Comma: Stage = Math.Max(1, Stage - 1); return true; case Godot.Key.Period: Stage = Math.Min(8, Stage + 1); return true; } return false;
    }
    float TreeHeight => (Type == 4 ? 0.6f : 3f) + Stage * (Type == 4 ? 0.35f : 1.9f);
    public void Hover(Vector2 p, bool overUi)
    {
        _ok = !overUi && _c.Free; if (!_ok) { _v.GhostAny(null, 0, null, 0); return; } _p = p; _near = false; _snapped = Turn;
        if (What == Kind.Building)
        {
            var (w, d) = Size(); if (Snap && !Input.IsKeyPressed(Godot.Key.Shift))
            {
                // Beside a road the lot turns to face it and lines up with the pavement.
                var e = _c.Net.Nearest(p, d * W.Cell * 0.5f + 26, out float s, x => x.T.Zonable); if (e != null) { var r = e.C.Right(s); float side = (p - e.C.At(s)).Dot(r) >= 0 ? 1 : -1; var o = r * side; _p = e.C.At(s) + o * (e.T.Half + d * W.Cell * 0.5f + 0.05f); _snapped = MathF.Atan2(-o.Y, -o.X) + MathF.Round(Turn / (MathF.PI / 2)) * MathF.PI / 2; _near = true; }
            }
            var q = City.FreeQuad(_p, _snapped, w, d); _v.GhostAny(new BuildingSpec(Look, (byte)w, (byte)d, (byte)Stage, (byte)Wealth, Seed), _c.FreeHeight(q), q, 1);
        }
        else { _v.GhostAny(null, 0, null, 0); if (_down && What == Kind.Tree && _p.DistanceTo(_last) > TreeHeight * 0.45f) Put(); }
    }
    void Put()
    {
        var r = new Random(Seed * 7919 + (int)(_p.X * 10)); _last = _p; float y = Math.Max(_c.Hf.Sample(_p.X, _p.Y), 0);
        switch (What)
        {
            case Kind.Building: { var (w, d) = Size(); _c.PlaceFree(Look, Stage, Wealth, Seed, _p, _snapped, w, d, Level); Seed++; Sfx.Play("build"); break; }
            case Kind.Tree: _c.PlaceTree(Type, _p + new Vector2((float)r.NextDouble() - 0.5f, (float)r.NextDouble() - 0.5f), TreeHeight * (0.85f + 0.3f * (float)r.NextDouble()), (float)r.NextDouble() * 6.28f); break;
            case Kind.Car: { var e = _c.Net.Nearest(_p, 9, out float s); if (e != null) y = e.HeightAt(s); _c.PlaceProp(PropKind.Car, Type, Seed % VehicleRenderer.PaintCount, new Vector3(_p.X, y, _p.Y), Turn); Sfx.Play("click"); break; }
            default: { var e = _c.Net.Nearest(_p, 9, out float s); if (e != null) y = e.HeightAt(s) + 0.14f; _c.PlaceProp(PropKind.Person, Type, Seed % 256, new Vector3(_p.X, y, _p.Y), Turn); Sfx.Play("click"); break; }
        }
    }
    public void Click(Vector2 p, bool pressed) { _down = pressed; if (pressed && _ok) Put(); }
    public void DrawOverlay(Overlay o)
    {
        if (!_ok) return; float y = Math.Max(_c.Hf.Sample(_p.X, _p.Y), 0) + 0.4f; var at = new Vector3(_p.X, y, _p.Y); var col = new Color(0.72f, 0.62f, 1f);
        if (What == Kind.Building) { var (w, d) = Size(); var q = City.FreeQuad(_p, _snapped, w, d); o.Poly3(q.Append(q[0]).Select(v => new Vector3(v.X, Math.Max(_c.Hf.Sample(v.X, v.Y), 0) + 0.5f, v.Y)).ToList(), col, 2); o.Label(at + Vector3.Up * 4, $"{(CivicDef.Of(Look)?.Name ?? People.Words(Look))}    {w * 8} x {d * 8} m{(CivicDef.Of(Look) == null ? $"    size {Stage}" : "")}", Colors.White, new Vector2(18, -26)); }
        else if (What == Kind.Tree) { o.Ring(at, 2.5f, col, 1.6f); o.Label(at, $"{TreeHeight:0.#} m", Colors.White, new Vector2(18, -26)); }
        else { var f = new Vector3(MathF.Cos(Turn), 0, MathF.Sin(Turn)); o.Ring(at, What == Kind.Car ? 2.4f : 0.8f, col, 1.6f); o.Line3(at, at + f * (What == Kind.Car ? 4 : 1.6f), col, 2); }
    }
}