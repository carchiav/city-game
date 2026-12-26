using System;
using System.Collections.Generic;
using Godot;

namespace CityGame;

/// <summary>Measures distances like an online map: every click adds a point, the total stands at the last one. Points can be pulled along; a click on one takes it out. Changes nothing in the city.</summary>
public sealed class MeasureTool : ITool
{
    readonly City _c; readonly List<Vector2> _pts = new(); Vector2 _p, _from; bool _over, _moved; int _held = -1;
    public MeasureTool(City c) => _c = c;
    /// <summary>The points, for tests.</summary>
    public IReadOnlyList<Vector2> Points => _pts;
    public string Hint => _pts.Count == 0 ? "Click where to start measuring" : "Click to add a point.  Pull a point to move it, click it to remove it.  Right click starts over";
    public void Enter() { _pts.Clear(); _held = -1; } public void Exit() { _pts.Clear(); _held = -1; }
    public bool Cancel() { if (_pts.Count == 0) return false; _pts.Clear(); _held = -1; return true; }
    public bool TakeBack() { if (_pts.Count == 0) return false; _pts.RemoveAt(_pts.Count - 1); _held = -1; return true; }
    /// <summary>Along the points, level like on a map, in metres.</summary>
    public float Total { get { float m = 0; for (int i = 1; i < _pts.Count; i++) m += _pts[i].DistanceTo(_pts[i - 1]); return m; } }
    int At(Vector2 p) { float best = Math.Max(3, Overlay.MetresPerPixel * 13); int at = -1; for (int i = 0; i < _pts.Count; i++) if (_pts[i].DistanceTo(p) is var d && d < best) { best = d; at = i; } return at; }

    public void Hover(Vector2 p, bool overUi) { _over = overUi; _p = p; if (_held < 0) return; if (p.DistanceTo(_from) > Overlay.MetresPerPixel * 5) _moved = true; if (_moved) _pts[_held] = p; }
    public void Click(Vector2 p, bool pressed)
    {
        if (pressed) { _from = p; _moved = false; _held = At(p); if (_held < 0) { _pts.Add(p); Sfx.Play("click"); } return; }
        if (_held >= 0 && !_moved) { _pts.RemoveAt(_held); Sfx.Play("click"); } _held = -1;
    }

    /// <summary>A measured length: feet, and from a tenth of a mile on miles with the feet behind; or metres and kilometres.</summary>
    public static string Say(float m)
    {
        if (Units.Metric) return m < 1000 ? $"{m:0} m" : $"{m / 1000:0.00} km"; float ft = m * 3.28084f; return ft < 528 ? $"{ft:0} ft" : $"{m / 1609.344f:0.00} mi  ({ft:N0} ft)";
    }
    Vector3 Up(Vector2 q) => new(q.X, Math.Max(_c.Hf.Sample(q.X, q.Y), 0) + 1, q.Y);
    void Along(Overlay o, Vector2 a, Vector2 b, Color c, float w) { int n = Math.Clamp((int)(a.DistanceTo(b) / 25), 1, 160); var l = new List<Vector3>(n + 1); for (int i = 0; i <= n; i++) l.Add(Up(a.Lerp(b, i / (float)n))); o.Poly3(l, c, w); }

    public void DrawOverlay(Overlay o)
    {
        var line = new Color(0.13f, 0.14f, 0.17f); int on = _over ? -1 : _held >= 0 ? _held : At(_p);
        for (int i = 1; i < _pts.Count; i++) { Along(o, _pts[i - 1], _pts[i], Colors.White, 6); Along(o, _pts[i - 1], _pts[i], line, 2.6f); }
        // From the last point to the pointer: what the next click would add.
        bool next = _pts.Count > 0 && !_over && on < 0; if (next) { Along(o, _pts[^1], _p, new Color(1, 1, 1, 0.75f), 3); Along(o, _pts[^1], _p, new Color(line, 0.8f), 1.4f); }
        for (int i = 0; i < _pts.Count; i++) o.Dot(Up(_pts[i]), i == on ? 6 : 4.5f, i == on ? new Color(1f, 0.86f, 0.35f) : Colors.White, line, 2);
        if (_pts.Count > 2) for (int i = 1; i < _pts.Count; i++) if (_pts[i].DistanceTo(_pts[i - 1]) > Overlay.MetresPerPixel * 130) o.Label(Up((_pts[i] + _pts[i - 1]) / 2), Say(_pts[i].DistanceTo(_pts[i - 1])), new Color(0.85f, 0.88f, 0.92f), new Vector2(10, -8), 12);
        if (next) o.Label(Up(_p), Say(Total + _pts[^1].DistanceTo(_p)), Colors.White, new Vector2(18, -26), 15); else if (_pts.Count > 1) o.Label(Up(_pts[^1]), Say(Total), Colors.White, new Vector2(14, -26), 15);
    }
}