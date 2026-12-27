using System;
using System.Collections.Generic;
using Godot;

namespace CityGame;

/// <summary>Paints trees: hold the button and move. Nothing is planted on a lot, a road, a track or in the water. Hold Shift to take trees out.</summary>
public sealed class TreeTool : ITool
{
    readonly City _c; readonly Action<string, int> _toast; public TreeTool(City c, Action<string, int> toast) { _c = c; _toast = toast; }
    public static readonly float[] Sizes = { 5, 10, 18, 30, 45 }; /// <summary>Metres from one tree to the next.</summary>
    public static readonly float[] Aparts = { 13, 8.5f, 5.5f }; public static readonly float[] Heights = { 0.6f, 1, 1.35f };
    /// <summary>Which tree: -1 is a mix of what grows here.</summary>
    public int Kind = -1, Size = 2, Thick = 1, Tall = 1; Vector2 _p; bool _down, _over, _told; int _n, _gone; double _paid; City.UndoStep _u;
    public float Radius => Sizes[Size]; float Apart => Kind is 4 or 8 ? Aparts[Thick] * 0.4f : Aparts[Thick]; static bool Out => Input.IsKeyPressed(Godot.Key.Shift);
    public string Hint => "Hold and move to plant     [ ]  brush size     , .  how close together     Shift  take trees out     Ctrl+Z  undo";
    public void Enter() { } public void Exit() { Stop(); } public bool Cancel() => false; void Stop() { _down = false; _u = null; _n = _gone = 0; _paid = 0; _told = false; }
    public bool Key(Key k)
    {
        switch (k) { case Godot.Key.Bracketleft: Size = Math.Max(0, Size - 1); return true; case Godot.Key.Bracketright: Size = Math.Min(Sizes.Length - 1, Size + 1); return true; case Godot.Key.Comma: Thick = Math.Max(0, Thick - 1); return true; case Godot.Key.Period: Thick = Math.Min(Aparts.Length - 1, Thick + 1); return true; } return false;
    }
    public bool TakeBack() { Stop(); return false; }
    public void Hover(Vector2 p, bool overUi) { _over = overUi; if (overUi) return; if (_down) { float step = Math.Max(2, Radius * 0.5f); var from = _p; int k = Math.Min(12, (int)(from.DistanceTo(p) / step)); for (int i = 1; i <= k; i++) Dab(from.Lerp(p, i / (k + 1f))); _p = p; Dab(p); } _p = p; }
    public void Click(Vector2 p, bool pressed) { if (!pressed) { if (_down && _n + _gone > 0) Sfx.Play("zone"); Stop(); return; } Stop(); _down = true; _p = p; Dab(p); }
    void Dab(Vector2 p)
    {
        if (Out) { _gone += _c.ClearTrees(ref _u, p, Radius); return; } var (n, cost, broke) = _c.BrushTrees(ref _u, p, Radius, Kind, Apart, Heights[Tall]); _n += n; _paid += cost; if (broke && !_told) { _told = true; _toast("Not enough money for more trees", 2); Sfx.Play("deny"); }
    }
    public void DrawOverlay(Overlay o)
    {
        if (_over && !_down) return; float r = Radius; var l = new List<Vector3>(); for (int i = 0; i <= 48; i++) { var q = _p + Curve2.Unit(i * MathF.Tau / 48) * r; l.Add(new Vector3(q.X, Math.Max(_c.Hf.Sample(q.X, q.Y), 0) + 0.6f, q.Y)); }
        o.Poly3(l, Out ? new Color(1, 0.5f, 0.4f, 0.95f) : new Color(0.55f, 0.95f, 0.5f, 0.95f), 2.2f); string t = _gone > 0 && Out ? $"{_gone:N0} tree{(_gone == 1 ? "" : "s")} taken out" : _n > 0 ? $"{_n:N0} tree{(_n == 1 ? "" : "s")}" + (_c.Free ? "" : "    " + City.Usd(_paid)) : null;
        if (t != null) o.Label(new Vector3(_p.X, Math.Max(_c.Hf.Sample(_p.X, _p.Y), 0) + 1, _p.Y), t, Colors.White, new Vector2(18, -26));
    }
}