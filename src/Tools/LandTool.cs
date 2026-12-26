using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Buys land. Drag over the squares around the city to choose them, then buy them in the tray. The land itself is only shaped once it is bought.</summary>
public sealed class LandTool : ITool
{
    readonly City _c; readonly Action<string, int> _toast; public LandTool(City c, Action<string, int> toast) { _c = c; _toast = toast; }
    public readonly HashSet<(int x, int z)> Picked = new(); public double Price { get; private set; } public List<RoadNode> Cut { get; private set; } = new(); public string CutText { get; private set; }
    (int x, int z) _at, _from; bool _down, _off; List<(int x, int z)> _drag = new(); double _dragPrice; bool _far;
    public string Hint => _down ? "Let go to choose these squares" : Picked.Count == 0 ? "Drag over the squares around your city to choose land.  Each is a quarter of the first map" : "Drag to choose more, or drag over chosen ones to let them go.  Buy them in the panel below";
    public void Enter() { Clear(); } public void Exit() { Clear(); }
    public void Clear() { Picked.Clear(); _drag.Clear(); _down = false; Count(); }
    public bool Cancel() { if (_down) { _down = false; _drag.Clear(); return true; } if (Picked.Count == 0) return false; Clear(); return true; }
    static (int, int) Of(Vector2 p) => ((int)MathF.Floor(p.X / W.Tile), (int)MathF.Floor(p.Y / W.Tile));
    public void Hover(Vector2 p, bool overUi)
    {
        if (overUi && !_down) return; var t = Of(p); if (t == _at && (_down == _drag.Count > 0 || _off)) return; _at = t; if (_down) Drag();
    }
    void Drag()
    {
        var box = new List<(int x, int z)>(); for (int z = Math.Min(_from.z, _at.z); z <= Math.Max(_from.z, _at.z); z++) for (int x = Math.Min(_from.x, _at.x); x <= Math.Max(_from.x, _at.x); x++) if (box.Count < 600) box.Add((x, z));
        if (_off) { _drag = box.Where(Picked.Contains).ToList(); return; } _drag = City.Reachable(box.Concat(Picked), out _far); _dragPrice = _c.LandPrice(_drag);
    }
    public void Click(Vector2 p, bool pressed)
    {
        if (pressed) { _at = _from = Of(p); _off = Picked.Contains(_at); _down = true; Drag(); return; } if (!_down) return; _down = false;
        if (_off) { foreach (var t in _drag) Picked.Remove(t); var left = City.Reachable(Picked.ToList(), out _); Picked.Clear(); foreach (var t in left) Picked.Add(t); }
        else { bool any = _drag.Any(t => !Picked.Contains(t)); Picked.Clear(); foreach (var t in _drag) Picked.Add(t); if (_far) _toast($"This computer can carry land {W.Most} squares long, no more", 2); else if (!any) _toast(W.Owned(_at.x, _at.z) ? "That land is yours already" : "New land has to touch yours along a side", 0); }
        _drag.Clear(); Sfx.Play(Picked.Count > 0 ? "zone" : "click"); Count();
    }
    void Count() { Price = Picked.Count == 0 ? 0 : _c.LandPrice(Picked); Cut = Picked.Count == 0 ? new() : _c.CutOff(Picked); CutText = City.CutText(Cut); }

    float Y(float x, float z) { if (x >= 0 && z >= 0 && x <= W.Size && z <= W.Size) return Math.Max(_c.Hf.Sample(x, z), 0) + 4; var a = new Vector2(x, z) + W.Origin; return Math.Max((_c.Land ??= _c.MakeLand()).At(a.X, a.Y, out _), 0) + 14; }
    readonly Dictionary<(int, int), Vector3[]> _pts = new();
    /// <summary>Points around a tile, on the ground.</summary>
    Vector3[] Around(int x, int z)
    {
        if (_pts.TryGetValue((x, z), out var l)) return l; const int n = 12; l = new Vector3[n * 4 + 1]; for (int i = 0; i <= n * 4; i++) { int s = Math.Min(i / n, 3); float t = (i - s * n) / (float)n, u = s switch { 0 => t, 1 => 1, 2 => 1 - t, _ => 0 }, v = s switch { 0 => 0, 1 => t, 2 => 1, _ => 1 - t }; float px = (x + u) * W.Tile, pz = (z + v) * W.Tile; l[i] = new Vector3(px, Y(px, pz), pz); } return _pts[(x, z)] = l;
    }
    void Square(Overlay o, int x, int z, Color fill, Color line, float w)
    {
        var l = Around(x, z); if (fill.A > 0) { var q = new Vector3[l.Length - 1]; Array.Copy(l, q, q.Length); o.Fill3(q, fill); } o.Poly3(l.ToList(), line, w);
    }
    public void DrawOverlay(Overlay o)
    {
        int reach = Overlay.MetresPerPixel > 9 ? 4 : 3, m = W.Tiles; for (int z = -reach; z < m + reach; z++) for (int x = -reach; x < m + reach; x++)
        {
            if (W.Owned(x, z)) continue; bool near = false; for (int j = -1; j <= 1 && !near; j++) for (int i = -1; i <= 1; i++) near |= W.Owned(x + i, z + j); Square(o, x, z, default, new Color(1, 1, 1, near ? 0.42f : 0.20f), near ? 1.6f : 1);
        }
        Border(o, new Color(0.45f, 0.95f, 0.60f, 0.95f), 3); var on = new Color(0.30f, 0.62f, 1f); foreach (var t in _down && !_off ? _drag : Picked.ToList()) if (!(_down && _off && _drag.Contains(t))) Square(o, t.x, t.z, new Color(on, 0.26f), on, 2.6f);
        foreach (var n in Cut) o.Ring(new Vector3(n.P.X, n.Y + 6, n.P.Y), Math.Max(40, Overlay.MetresPerPixel * 9), new Color(1f, 0.45f, 0.30f), 3);
        Vector3 Mid(int x, int z) { float px = (x + 0.5f) * W.Tile, pz = (z + 0.5f) * W.Tile; return new Vector3(px, Y(px, pz), pz); }
        if (_down) { int n = _drag.Count; o.Label(Mid(_at.x, _at.z), _off ? $"Let go of {n}" : n == 0 ? _far ? $"No: your land can be {W.Most} squares long at most" : W.Owned(_at.x, _at.z) ? "Yours already" : "New land has to touch yours along a side" : $"{n} square{(n == 1 ? "" : "s")}    {City.Usd(_dragPrice)}", Colors.White, Vector2.Zero); }
        else if (!W.Owned(_at.x, _at.z)) { bool ok = City.Reachable(Picked.Append(_at), out _).Contains(_at); if (ok) { Square(o, _at.x, _at.z, new Color(1, 1, 1, 0.10f), new Color(1, 1, 1, 0.9f), 2); o.Label(Mid(_at.x, _at.z), City.Usd(_c.LandPrice(new[] { _at })), Colors.White, Vector2.Zero); } }
    }
    /// <summary>The line around the land that is the city's.</summary>
    public void Border(Overlay o, Color c, float w)
    {
        for (int z = 0; z < W.Tiles; z++) for (int x = 0; x < W.Tiles; x++) if (W.Owned(x, z)) for (int s = 0; s < 4; s++) if (!W.Owned(x + (s == 1 ? 1 : s == 3 ? -1 : 0), z + (s == 0 ? -1 : s == 2 ? 1 : 0))) o.Poly3(Around(x, z).Skip(s * 12).Take(13).ToList(), c, w);
    }
}