using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>The map of abandoned buildings: red ground where many of the buildings are given up, their lots in red from close by, and one number for each cluster.</summary>
public partial class Game
{
    readonly List<(Vector3 p, int n)> _emptyAt = new(); readonly List<Building> _empty = new(); float _emptyCell; ulong _emptyTime; City _emptyOf;
    public IReadOnlyList<(Vector3 p, int n)> EmptyClusters => _emptyAt;
    /// <summary>How many buildings stand abandoned, for the legend.</summary>
    public int EmptyNow => City?.Buildings.Values.Count(b => b.State == BuildState.Abandoned) ?? 0;

    /// <summary>Share of abandoned buildings among all around each square.</summary>
    float[] EmptyField()
    {
        Array.Clear(_mapV); Array.Clear(_mapW); foreach (var b in City.Buildings.Values)
        {
            if (b.State == BuildState.Construction) continue; bool gone = b.State == BuildState.Abandoned; int cx = (int)(b.Center.X / 16), cz = (int)(b.Center.Y / 16);
            for (int z = Math.Max(0, cz - 3); z <= Math.Min(W.SimN - 1, cz + 3); z++) for (int x = Math.Max(0, cx - 3); x <= Math.Min(W.SimN - 1, cx + 3); x++) { float w = 1 - ((x - cx) * (x - cx) + (z - cz) * (z - cz)) / 11f; if (w <= 0) continue; int i = z * W.SimN + x; if (gone) _mapV[i] += w; _mapW[i] += w; }
        }
        for (int i = 0; i < _mapV.Length; i++) if (_mapV[i] > 0) _mapV[i] = Math.Min(1, 0.4f + _mapV[i] / _mapW[i]); return _mapV;
    }

    /// <summary>One number for each cluster, larger clusters the farther away the camera is. Looked up twice a second: a big city has hundreds of thousands of buildings.</summary>
    void Empties(Overlay o)
    {
        float cell = MathF.Pow(2, MathF.Round(MathF.Log2(Math.Clamp(Rig.Shown * 0.22f, 40, 4000)))); ulong now = Time.GetTicksMsec();
        if (_emptyOf != City || cell != _emptyCell || now - _emptyTime > 500)
        {
            int was = _empty.Count; bool first = _emptyOf != City; _emptyOf = City; _emptyCell = cell; _emptyTime = now; _empty.Clear(); foreach (var b in City.Buildings.Values) if (b.State == BuildState.Abandoned) _empty.Add(b); if (first || was != _empty.Count) Hud.RefreshView();
            var all = new Dictionary<(int, int), (Vector3 s, int n)>(); foreach (var b in _empty) { var k = ((int)MathF.Floor(b.Center.X / cell), (int)MathF.Floor(b.Center.Y / cell)); var (s, n) = all.GetValueOrDefault(k); all[k] = (s + new Vector3(b.Center.X, b.Y + 6, b.Center.Y), n + 1); }
            _emptyAt.Clear(); foreach (var (s, n) in all.Values) _emptyAt.Add((s / n, n)); _emptyAt.Sort((a, b) => b.n.CompareTo(a.n));
        }
        var at = new Vector2(Rig.ShownFocus.X, Rig.ShownFocus.Z); var red = new Color(0.86f, 0.14f, 0.12f, 0.5f); int drawn = 0;
        if (Rig.Shown < 1600) foreach (var b in _empty) { if (b.Center.DistanceTo(at) > Rig.Shown * 1.6f) continue; if (++drawn > 500) break; o.Fill3(b.Ground.Select(q => new Vector3(q.X, b.Y + 0.4f, q.Y)).ToArray(), red); }
        float reach = Rig.Shown * 3; int shown = 0; foreach (var (p, n) in _emptyAt) { if (shown >= 60) break; if (new Vector2(p.X, p.Z).DistanceTo(at) > reach || Rig.Cam.IsPositionBehind(p)) continue; shown++; o.Apart(p, n == 1 ? "Abandoned" : $"{n:N0} abandoned", new Color(1, 0.62f, 0.52f), Vector2.Zero, 13); }
    }
}