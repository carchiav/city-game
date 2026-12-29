using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Heights of a track where the map says that it runs on bridges: a deck from bank to bank over a short gap, one that stays up for good where the bridges go on for a kilometre and more, and level at its raised stations.</summary>
public partial class RealCity
{
    float _realHigh; /* meters on bridges by the map data */
    /// <summary>Raises the lowest height allowed (lo) along every stretch on bridges. lv is the level by the map data, g the ground, want the height of a track on the ground, ds the distance between two places.</summary>
    void Viaduct(Tk t, int[] lv, float[] g, float[] want, float[] lo, float[] hi, float ds, float grade, Func<float, Vector2> at)
    {
        const float Up = 7.5f, Long = 900; int n = lv.Length; for (int i = 0; i < n; i++) if (lv[i] > 0) _realHigh += ds; int join = (int)(90 / ds); for (int i = 0; i < n;)
        {
            if (lv[i] <= 0) { i++; continue; } int j = i; for (int k = i; k < n && k - j <= join; k++) if (lv[k] > 0) j = k; float len = (j - i) * ds; int back = (int)(150 / ds); for (int k = i; k <= j; k++)
            {
                if (lo[k] == hi[k]) continue; float y; if (len < Long) y = Mathf.Lerp(want[i], want[j], (k - i) / (float)Math.Max(1, j - i)); else { float top = -1e9f; for (int m = -back; m <= back; m++) if (k + m >= 0 && k + m < n) top = Math.Max(top, g[k + m] - 0.02f * Math.Abs(m) * ds); float end = Math.Min(i == 0 ? 1e6f : (k - i) * ds, j == n - 1 ? 1e6f : (j - k) * ds); y = top + Math.Min(Up, end * grade * 0.7f); } if (y <= hi[k]) lo[k] = Math.Max(lo[k], y);
            }
            i = j + 1;
        }
        // a raised platform is level from end to end
        foreach (var h in _halts) { if (h.T != t || h.B != null) continue; int c = -1; float bd = 30; for (int i = 0; i < n; i++) if (at(i * ds).DistanceTo(h.P) is var d && d < bd) { bd = d; c = i; } if (c < 0 || lv[c] <= 0) continue; int r = (int)MathF.Ceiling(RaisedStops.Half / ds) + 1, a = Math.Max(0, c - r), b = Math.Min(n - 1, c + r); float y = -1e9f; for (int i = 0; i < n; i++) { float off = i < a ? a - i : i > b ? i - b : 0; if (off * ds < 700 && lo[i] > -1e5f) y = Math.Max(y, lo[i] - off * ds * grade); } if (y < -1e5f) continue; for (int i = a; i <= b; i++) if (lo[i] != hi[i] && hi[i] >= y) lo[i] = hi[i] = y; }
    }
    /// <summary>What became of the bridges and raised stations.</summary>
    void ViaductReport()
    {
        float high = 0, bare = 0, most = 0; int stop = 0, closed = 0; var tall = 0f; foreach (var e in _c.Rail.Edges.Values)
        {
            for (float s = 2; s < e.Length; s += 4) if (e.BridgeAt(s)) { high += 4; var p = e.C.At(s); tall = Math.Max(tall, e.HeightAt(s) - _c.Hf.Sample(p.X, p.Y)); } if (!e.AnyBridge) continue; var ps = RoadView.Piers(e, _c.Hf, _c.Rail, _c.Net); float was = 0; foreach (float s in ps.Select(p => p.s).Append(e.Length)) { most = Math.Max(most, s - was); if (s - was > 60) bare += s - was; was = s; }
        }
        var rows = new List<string>(); foreach (var (s, _) in _c.TrackStops()) { if (!RaisedStops.High(_c, s.Track, s.S)) continue; stop++; var p = s.Track.C.At(s.S); var w = RaisedStops.Ways(_c, s.Track, s.S); closed += w.Count(x => x == null); rows.Add($"{s.Name} at {p.Round()} {s.Track.HeightAt(s.S) - _c.Hf.Sample(p.X, p.Y):0.0} m up, stairs {string.Join(" and ", w.Select(x => x == null ? "none" : $"{x.Gap:0} m away"))}"); }
        Say($"track on bridges: {_realHigh:0} m in reality, {high:0} m in the game, up to {tall:0} m high; longest way without a pillar {most:0} m, {bare:0} m in such stretches over 60 m; {stop} raised stations, {closed} platforms without a stair"); foreach (var r in rows) GD.Print("    " + r);
    }
}