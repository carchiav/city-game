using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Copies a piece of the city and puts layouts down: drag a box to pick up what is in it, move, turn, click to build.</summary>
public sealed class LayoutTool : ITool
{
    readonly City _c; readonly RoadView _view; readonly Node3D _root; readonly Action<string, int> _toast;
    public Layout Held; public bool Zones = true, Buildings = true; public event Action Changed; public Func<float> Yaw = () => 0;
    float _turn, _shown; Vector2 _p, _at; bool _ui = true, _down; Vector2 _a, _u, _w; City.Stamping _plan; string _key = ""; readonly List<Node3D> _ghosts = new(); (Vector2 from, Vector2 to)? _tie; Vector2? _quiet; (Vector2 at, float turn) _free;
    public LayoutTool(City c, RoadView v, Node3D root, Action<string, int> toast) { _c = c; _view = v; _root = root; _toast = toast; }
    /// <summary>A layout that was just copied and is not on the shelf yet.</summary>
    public bool CanKeep => Held != null && !Held.Ready && !LayoutShelf.Mine.Contains(Held);
    public string Hint => Held == null ? "Drag a box over the streets you want to copy" : "Click to build it     [ ]  turn     Tab  quarter turn     Right-click  put it away     Ctrl+Z  undo";
    public void Take(Layout l) { Held = l; _turn = 0; _key = ""; _quiet = null; _plan = null; Clear(); Changed?.Invoke(); }
    public void Enter() { _key = ""; } public void Exit() { Clear(); _plan = null; _down = false; _key = ""; }
    public bool Cancel() { if (_down) { _down = false; return true; } if (Held == null) return false; Held = null; Exit(); Changed?.Invoke(); return true; }
    public bool Key(Key k) { if (Held == null) return false; float by = k switch { Godot.Key.Bracketleft => -MathF.PI / 12, Godot.Key.Bracketright => MathF.PI / 12, Godot.Key.Tab => MathF.PI / 2, _ => 0 }; if (by == 0) return false; _turn += by; _key = ""; _quiet = null; Hover(_p, _ui); return true; }
    void Clear() { foreach (var g in _ghosts) g.QueueFree(); _ghosts.Clear(); }

    public void Hover(Vector2 p, bool overUi)
    {
        _ui = overUi; _p = p; if (Held == null) return; if (_quiet is { } was && p.DistanceTo(was) > 25) _quiet = null; if (overUi || _quiet != null) { Clear(); _key = ""; _plan = null; return; }
        Aim(p, out _at, out _shown); string key = $"{_at.X:0.0},{_at.Y:0.0},{_shown:0.000},{_c.Net.Version},{(int)(_c.Purse / 1000)}"; if (key == _key) return; _key = key;
        _plan = _c.PlanLayout(Held, _at, _shown);
        if (_tie is { } pulled && _plan.Error is not (null or "Not enough money")) { /* joined to that road it does not fit; loose, just under the mouse, it may */ var loose = _c.PlanLayout(Held, _free.at, _free.turn); if (loose.Error is null or "Not enough money") { _plan = loose; _at = _free.at; _shown = _free.turn; _tie = null; } }
        Clear(); foreach (var (_, q) in _plan.Plans) if (RoadTool.GhostOf(q, q.Ok ? new Color(0.30f, 0.68f, 1f, 0.72f) : new Color(1f, 0.25f, 0.18f, 0.72f), _view, _root) is { } g) _ghosts.Add(g);
    }
    /// <summary>In line with the streets around, and with one of its loose ends on the nearest road end when that is close.</summary>
    void Aim(Vector2 p, out Vector2 at, out float turn)
    {
        _tie = null; var near = _c.Net.Nearest(p, 400, out float s); float line = near == null ? 0 : MathF.Atan2(near.C.Dir(s).Y, near.C.Dir(s).X); line = Mathf.PosMod(line, MathF.PI / 2); if (line > MathF.PI / 4) line -= MathF.PI / 2; turn = _turn + line;
        at = near == null ? new(MathF.Round(p.X / 8) * 8, MathF.Round(p.Y / 8) * 8) : new(MathF.Round(p.X / 2) * 2, MathF.Round(p.Y / 2) * 2); float reach = Math.Clamp(Overlay.MetresPerPixel * 30, 16, 50), best = reach; var ends = Held.Ends().ToList(); if (ends.Count == 0) return;
        Vector2 R(Vector2 v, float t) => new(v.X * MathF.Cos(t) - v.Y * MathF.Sin(t), v.X * MathF.Sin(t) + v.Y * MathF.Cos(t)); var a0 = at; float t0 = turn; _free = (at, turn);
        foreach (var (q, d) in ends)
        {
            var w = a0 + R(q, t0); foreach (var e in _c.Net.EdgesIn(new Rect2(w, Vector2.Zero).Grow(reach))) foreach (bool start in new[] { true, false })
            {
                var n = start ? e.A : e.B; if (n.Edges.Count != 1) continue; float far = n.P.DistanceTo(w); if (far >= best) continue; var o = start ? -e.C.Dir(0) : e.C.Dir(e.Length); /* the end looks this way, so the layout's own end has to look back at it */ float skew = Mathf.AngleDifference(MathF.Atan2(R(d, t0).Y, R(d, t0).X), MathF.Atan2(-o.Y, -o.X)); if (MathF.Abs(skew) > 0.3f) continue;
                best = far; turn = t0 + skew; at = n.P - R(q, turn); _tie = (w, n.P);
            }
        }
        if (_tie != null) return; best = Math.Min(reach, 14); foreach (var (q, _) in ends) { var w = a0 + R(q, t0); var e = _c.Net.Nearest(w, best, out float es, x => !x.T.IsPath && !x.T.Fast); if (e == null) continue; if (es < 12) es = 0; else if (es > e.Length - 12) es = e.Length; var to = e.C.At(es); if (to.DistanceTo(w) > best) continue; best = to.DistanceTo(w); at = a0 + (to - w); _tie = (w, to); }
    }

    public void Click(Vector2 p, bool pressed)
    {
        if (Held == null)
        {
            if (pressed) { _down = true; _a = p; var near = _c.Net.Nearest(p, 200, out float s); _u = near != null ? near.C.Dir(s) : Curve2.Unit(-MathF.Round(Yaw() / (MathF.PI / 4)) * MathF.PI / 4); _w = Curve2.RightOf(_u); return; }
            if (!_down) return; _down = false; var v = p - _a; var half = new Vector2(MathF.Abs(v.Dot(_u)), MathF.Abs(v.Dot(_w))) / 2; if (half.X < 12 || half.Y < 12) { _toast("Drag a bigger box", 0); return; } if (half.X > 700 || half.Y > 700) { _toast($"That is too much at once. A box can be {Units.Len(1400)} wide", 2); Sfx.Play("deny"); return; }
            var l = _c.CopyLayout((_a + p) / 2, MathF.Atan2(_u.Y, _u.X), half, Zones, Buildings); if (l.Roads.Count == 0) { _toast("No roads in that box", 0); Sfx.Play("deny"); return; } Take(l); Sfx.Play("click"); _toast($"Copied {l.About}", 1); return;
        }
        if (!pressed || _ui) return; Hover(p, false); if (_plan == null) return; if (_plan.Error != null) { _toast(_plan.Error, 2); Sfx.Play("deny"); return; }
        int no = _c.BuildLayout(Held, _plan, out int built); _key = ""; _quiet = p; Sfx.Play("road"); if (no > 0) _toast($"{no} of its roads found no room here", 2); Hover(p, false);
    }

    public void DrawOverlay(Overlay o)
    {
        Vector3 V(Vector2 q, float up = 0.8f) => new(q.X, Math.Max(_c.Hf.Sample(q.X, q.Y), 0) + up, q.Y); void Box(Vector2[] k, Color col, float w) { for (int i = 0; i < 4; i++) { var l = new List<Vector3>(); for (int q = 0; q <= 12; q++) l.Add(V(k[i].Lerp(k[(i + 1) % 4], q / 12f))); o.Poly3(l, col, w); } }
        if (Held == null) { if (!_down) { if (!_ui) o.Ring(V(_p), 4, new Color(0.45f, 0.8f, 1f), 2); return; } var v = _p - _a; float x = v.Dot(_u), y = v.Dot(_w); Box(new[] { _a, _a + _u * x, _p, _a + _w * y }, new Color(1, 1, 1, 0.9f), 2); o.Label(V(_p, 2), $"{Units.Len(MathF.Abs(x))} by {Units.Len(MathF.Abs(y))}", Colors.White, new Vector2(18, -26)); return; }
        if (_plan == null) return; var s = _plan.At; var h = Held.Half; bool ok = _plan.Error == null; var c = ok ? new Color(0.45f, 0.80f, 1f) : new Color(1f, 0.42f, 0.34f); Box(new[] { s.Out(-h), s.Out(new Vector2(h.X, -h.Y)), s.Out(h), s.Out(new Vector2(-h.X, h.Y)) }, new Color(c, 0.35f), 1.3f);
        foreach (var b in Held.Lots) { var f = s.Dir(b.Front); var q = City.FreeQuad(s.Out(b.P), MathF.Atan2(f.Y, f.X), b.W, b.D); o.Poly3(q.Append(q[0]).Select(p => V(p, 0.6f)).ToList(), new Color(0.72f, 0.62f, 1f), 1.6f); }
        foreach (var (e, _) in Held.Ends()) o.Ring(V(s.Out(e), 1.2f), 4, new Color(1f, 0.86f, 0.35f, 0.8f), 1.6f); if (_tie is { } t) o.Ring(V(t.to, 1.4f), 9, new Color(1f, 0.86f, 0.35f), 3);
        o.Label(V(_p, 3), ok ? $"{Held.Name}    {City.Usd(_plan.Cost)}" + (_plan.Lost > 0 ? $"    takes {_plan.Lost} {(_plan.Lost == 1 ? "building" : "buildings")}" : "") : _plan.Error == "Not enough money" ? $"Not enough money: {City.Usd(_plan.Cost)}" : _plan.Error, ok ? Colors.White : c, new Vector2(20, -30));
    }
}