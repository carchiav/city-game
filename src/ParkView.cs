using System;
using System.Collections.Generic;
using Godot;

namespace CityGame;

/// <summary>The parking map: roads in the color of how full their places are now, the ground by how easy it is to find one around there, and numbers for lots, garages and the streets close by.</summary>
public partial class Game
{
    /// <summary>Free share of all public places within a short walk of each square.</summary>
    float[] ParkField()
    {
        Array.Clear(_mapV); Array.Clear(_mapW); void Add(Vector2 p, float free, float n, int r) { int cx = (int)(p.X / 16), cz = (int)(p.Y / 16); for (int z = Math.Max(0, cz - r); z <= Math.Min(W.SimN - 1, cz + r); z++) for (int x = Math.Max(0, cx - r); x <= Math.Min(W.SimN - 1, cx + r); x++) { float w = 1 - ((x - cx) * (x - cx) + (z - cz) * (z - cz)) / ((r + 0.5f) * (r + 0.5f)); if (w <= 0) continue; int i = z * W.SimN + x; _mapV[i] += free * w; _mapW[i] += n * w; } }
        foreach (var e in City.Net.Edges.Values)
        {
            if (e.T.IsPath || e.T.Fast) continue; var (n, free) = City.KerbNow(e); float miss = City.ParkMiss(e); if (n <= 0 && miss <= 0) continue; float all = Math.Max(n, 2) * (1 + miss * 2); /* who finds none counts as well */ int k = Math.Max(1, (int)(e.Length / 40)); for (int i = 0; i < k; i++) Add(e.C.At(e.Length * (i + 0.5f) / k), free / k, all / k, 4);
        }
        foreach (var b in City.Buildings.Values) if (b.Civic?.Bays > 0 && City.LotNow(b) is { places: > 0 } u) Add(b.Center, u.free, u.places, 7);
        for (int i = 0; i < _mapV.Length; i++) _mapV[i] = _mapW[i] > 0.01f ? Math.Clamp(_mapV[i] / _mapW[i] * 1.6f, 0, 1) : 0; return _mapV;
    }
    /// <summary>Free places in lots and garages, and close up on every street.</summary>
    void Parks(Overlay o)
    {
        float reach = Math.Min(3200, Rig.Shown * 1.7f); var at = new Vector2(Rig.ShownFocus.X, Rig.ShownFocus.Z); var used = new List<Vector2>(); var l = new List<(Vector3 p, float near, float free, float n, bool lot)>();
        foreach (var b in City.Buildings.Values) if (b.Civic?.Bays > 0 && b.Center.DistanceTo(at) is var d && d < reach && City.LotNow(b) is { places: > 0 } u) l.Add((new Vector3(b.Center.X, b.Y + 5, b.Center.Y), d - 1e5f, u.free, u.places, true));
        if (Rig.Shown < 900) foreach (var e in City.Net.EdgesIn(new Rect2(at, Vector2.Zero).Grow(Math.Min(reach, 900)))) if (!e.T.IsPath && !e.T.Fast && e.Length > 30) { var m = e.C.At(e.Length / 2); float d = m.DistanceTo(at); if (d > reach) continue; var (n, free) = City.KerbNow(e); if (n >= 1) l.Add((e.Pos(e.Length / 2) + Vector3.Up * 2, d, free, n, false)); }
        l.Sort((a, b) => a.near.CompareTo(b.near)); int shown = 0; foreach (var (p, _, free, n, lot) in l)
        {
            if (shown > 60) break; if (Rig.Cam.IsPositionBehind(p)) continue; var sc = Rig.Cam.UnprojectPosition(p); bool hit = false; foreach (var q in used) hit |= MathF.Abs(q.X - sc.X) < 92 && MathF.Abs(q.Y - sc.Y) < 22; if (hit) continue; used.Add(sc); shown++;
            o.Label(p, lot ? $"P  {MathF.Floor(free):N0} of {n:N0} free" : $"{MathF.Floor(free):0} of {MathF.Round(n):0} free", Ramp(free / n * 1.8f, true).Lightened(0.35f), Vector2.Zero, lot ? 14 : 12);
        }
    }
}