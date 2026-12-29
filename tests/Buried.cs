using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>Opens a saved city (--city file) and finds the roads that lie under ground, with the reason for each: which point of the ground holds it up, and which roads that point belongs to. --again 1 shapes the ground there once more and looks again; --file out saves the city after that.</summary>
public partial class Buried : Node
{
    City _c;
    public override void _Ready() { bool good = false; try { good = All(); } catch (Exception e) { GD.Print("BAD  stopped: " + e); } GD.Print(good ? "BURIED GOOD" : "1 PROBLEMS"); GetTree().Quit(); }
    static float Wide(RoadEdge e) => e.T.HasWalk ? e.Side : e.T.Asphalt + e.Side - e.T.Half;

    List<(float up, RoadEdge e, float s, Vector2 p)> Look()
    {
        var over = new ConcurrentBag<(float, RoadEdge, float, Vector2)>();
        Parallel.ForEach(_c.Net.Edges.Values.Concat(_c.Rail.Edges.Values).Where(e => !e.T.IsSubway).ToArray(), e =>
        {
            float worst = -9, at = 0; Vector2 w = default;
            for (float s = e.CutA + 0.1f; s < e.Length - e.CutB; s += 1) { if (e.BridgeAt(s)) continue; float y = e.HeightAt(s); float wide = Math.Max(e.T.Asphalt, e.T.Half - 1); for (float x = -wide; x <= wide; x += 1.5f) { var p = e.C.Offset(s, x); float up = _c.Hf.Sample(p.X, p.Y) - y; if (up > worst) { worst = up; at = s; w = p; } } }
            if (worst > -0.02f) over.Add((worst, e, at, w));
        });
        return over.OrderByDescending(o => o.Item1).ToList();
    }

    string Why((float up, RoadEdge e, float s, Vector2 p) o, bool say)
    {
        var (up, e, s, p) = o; int ix = (int)(p.X / W.HStep), iz = (int)(p.Y / W.HStep); float y = e.HeightAt(s); int bx = ix, bz = iz; float top = -1e9f;
        for (int a = 0; a < 2; a++) for (int b = 0; b < 2; b++) { float h = _c.Hf.H[(iz + b) * W.HN + ix + a], fx = p.X / W.HStep - ix, fz = p.Y / W.HStep - iz, w = (a == 0 ? 1 - fx : fx) * (b == 0 ? 1 - fz : fz), gain = (h - y) * w; if (gain > top) { top = gain; bx = ix + a; bz = iz + b; } }
        var v = new Vector2(bx, bz) * W.HStep; float hv = _c.Hf.H[bz * W.HN + bx]; float q = e.C.Closest(v, out float d), beside = d - Wide(e); bool own = e.BridgeAt(q);
        var near = _c.Net.EdgesIn(new Rect2(v, Vector2.Zero).Grow(40)).Concat(_c.Rail.EdgesIn(new Rect2(v, Vector2.Zero).Grow(40))).Where(f => f != e && !f.T.IsSubway).Select(f => { float z = f.C.Closest(v, out float dd); return (f, z, dd, y: f.HeightAt(z), br: f.BridgeAt(z), pad: f.Side + 4.4f); }).Where(f => f.dd < f.pad + 6).OrderBy(f => f.dd - f.pad).ToList();
        var lot = _c.BuildingsIn(new Rect2(v, Vector2.Zero).Grow(4)).FirstOrDefault(b => Poly.Contains(b.Ground, v, -2.9f));
        float cap = beside <= 0 ? e.HeightAt(q) - 0.2f : e.HeightAt(q) - 0.1f + 0.2f * beside / Math.Max(0.1f, W.HStep + 0.6f - beside);
        string why = own ? "its own bridge begins there" : beside >= W.HStep + 0.5f ? "beyond the edge" : hv > cap + 0.03f ? lot != null ? "raised later, a lot" : near.Any(f => f.dd < f.pad && !f.br && MathF.Abs(f.y - 0.2f - hv) < 0.05f) ? "raised later, at the height of another road" : "raised later, else" : "as wanted";
        if (say) GD.Print($"   {up:0.00} m {e.T.Kind} {e.Id} {e.Name} at {s:0} of {e.Length:0} ({p.X:0},{p.Y:0}), road {y:0.0}: {why}; point {d:0.0} off, half {Wide(e):0.0}, land {hv:0.0}, limit {cap:0.0}; {string.Join(", ", near.Take(4).Select(f => $"{f.f.T.Kind} {f.f.Id} {f.dd:0.0} off (pad {f.pad:0.0}) at {f.y:0.0}{(f.br ? " bridge" : "")}"))}{(lot != null ? $"; lot {lot.Look} {lot.Y:0.0}" : "")}");
        return why;
    }

    void Tell(string when, List<(float up, RoadEdge e, float s, Vector2 p)> l)
    {
        GD.Print($"{when}: {l.Count} of {_c.Net.Edges.Count} roads have ground over them, {l.Count(o => o.up > 0.1f)} by more than 0.1 m, {l.Count(o => o.up > 0.5f)} by more than 0.5 m, worst {(l.Count > 0 ? l[0].up : 0):0.00} m");
        int k = 0; foreach (var (up, e, s, p) in l.Where(o => o.e.T.IsRail).Take(12)) Why((up, e, s, p), true); GD.Print($"      tracks: {l.Count(o => o.e.T.IsRail)} of {_c.Rail.Edges.Count}"); foreach (var g in l.Select(o => (o.up, why: Why(o, k++ < 14))).GroupBy(o => o.why).OrderByDescending(g => g.Count())) GD.Print($"      {g.Count()} {g.Key}, worst {g.Max(o => o.up):0.00} m");
    }

    bool All()
    {
        var t0 = DateTime.Now; BuildingFactory.Init(); _c = SaveGame.Load(ShotRig.Arg("city")); GD.Print($"open after {(DateTime.Now - t0).TotalSeconds:0} s"); var a = Look(); Tell("as saved", a);
        if (ShotRig.Arg("again") != "1") return a.Count == 0;
        var bad = a.Select(o => o.e).Distinct().ToList(); foreach (var rail in new[] { false, true }) foreach (var g in bad.Where(e => e.T.IsRail == rail).GroupBy(e => ((int)(e.C.At(e.Length / 2).X / 384), (int)(e.C.At(e.Length / 2).Y / 384))).ToList()) _c.ShapeAgain(g.ToList(), rail); var b = Look(); Tell($"shaped again, {(DateTime.Now - t0).TotalSeconds:0} s", b);
        if (ShotRig.Arg("file") is { Length: > 3 } f) { SaveGame.Save(_c, "San Diego").Wait(); System.IO.File.Copy(System.IO.Path.Combine(SaveGame.Dir, "San Diego.city"), f, true); GD.Print($"saved {f}"); } return b.Count == 0;
    }
}
public sealed partial class City
{
    /// <summary>The ground under these roads or tracks once more, and level again under the lots beside them.</summary>
    internal void ShapeAgain(List<RoadEdge> l, bool rail) => HoldLots(RoadPlanner.Conform(Hf, rail ? Rail : Net, l, null, rail ? Net : Rail), null);
}
