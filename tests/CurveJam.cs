using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>
/// A curve in front of a light, in a saved city: who stands there, in which lane, wanting which, and what holds them.
/// --city file, --by "Mission Street" --number 662 (an address near by), --road "Lincoln Boulevard", --reach 260, --hour 17, --secs 60, --speed 1, --part find (only lists the pieces), --old 1 (bends count as turns, as up to 6.1.2), --out folder (pictures, with a window).
/// </summary>
public partial class CurveJam : Node3D
{
    Game _g; City _c; int _bad; SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); static float Num(string a, string or) => float.Parse(ShotRig.Arg(a, or), System.Globalization.CultureInfo.InvariantCulture);
    public override async void _Ready() { try { await All(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "CURVE GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }
    /// <summary>Degrees the road turns over its length, and its tightest radius.</summary>
    static (float turn, float radius) Bend(RoadEdge e) { float turn = 0, tight = 1e9f; for (float s = 0; s + 4 <= e.Length; s += 4) { float a = MathF.Abs(e.C.Dir(s).AngleTo(e.C.Dir(s + 4))); turn += a; if (a > 1e-4f) tight = Math.Min(tight, 4 / a); } return (turn * 180 / MathF.PI, tight); }
    async Task All()
    {
        string file = ShotRig.Arg("city"), by = ShotRig.Arg("by", "Mission Street").Replace('_', ' '), road = ShotRig.Arg("road", "Lincoln Boulevard").Replace('_', ' '), dir = ShotRig.Arg("out", ""); int number = (int)Num("number", "662"); bool find = ShotRig.Arg("part", "") == "find"; Life.OldBends = ShotRig.Arg("old", "") == "1";
        if (find) _c = SaveGame.Load(file);
        else { Game.TestCity = () => SaveGame.Load(file); _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); _c = _g.City; while (_c.Current is { } m) _c.Answer(m, 0); _c.Paused = false; _c.Speed = (int)Num("speed", "1"); _c.SetHour(Num("hour", "17")); for (int i = 0; i < 3000 && !_c.Counted; i++) await Frame(); }
        var shop = _c.Buildings.Values.Where(b => b.Edge?.Name != null && b.Edge.Name.Contains(by, StringComparison.OrdinalIgnoreCase)).OrderBy(b => Math.Abs(People.HouseNumber(b) - number)).FirstOrDefault(); if (shop == null) { _bad++; GD.Print("BAD  no such address"); return; }
        GD.Print($"   {People.HouseNumber(shop)} {shop.Edge.Name} at ({shop.Center.X:0},{shop.Center.Y:0})"); float reach = Num("reach", "260"); var near = _c.Net.Edges.Values.Where(e => !e.T.IsPath && Enumerable.Range(0, 9).Any(k => e.C.At(e.Length * k / 8f).DistanceTo(shop.Center) < reach)).ToList();
        foreach (var e in near.Where(e => e.Name == road)) for (int w = 0; w < (e.T.OneWay ? 1 : 2); w++) { var n = w == 0 ? e.B : e.A; var (turn, tight) = Bend(e); int leg = Array.FindIndex(n.Legs, l => l.E == e && l.Way == w); GD.Print($"   {e.Name} {e.Id}/{w} {e.T.Kind} {e.Length:0} m, bends {turn:0} degrees, tightest {tight:0} m, lanes {e.CarLanes(w)}, ends at {n.Id} ({n.P.X:0},{n.P.Y:0}) {n.Shape} {n.Control}, cut {(w == 0 ? e.CutB : e.CutA):0}{(leg >= 0 && n.Linked(leg) ? ", lanes joined by hand" : "")}, goes on {string.Join(", ", n.Legs.Where(l => l.E != e).Select(l => $"{l.E.Name} {l.E.Id} {l.E.Length:0} m"))}; {Junctions.Flow(e, w, _c.Hour):0} cars an hour, fill {e.Fill[w]:0.00}"); }
        if (find) return;
        var at = near.Where(e => e.Name == road).OrderByDescending(e => Bend(e).turn).First(); if (Num("edge", "0") > 0) at = _c.Net.Edges[(int)Num("edge", "0")]; var mid = at.C.At(at.Length / 2); var watch = _c.Net.Edges.Values.Where(e => !e.T.IsPath && e.C.At(e.Length / 2).DistanceTo(mid) < Num("round", "130")).Select(e => e.Id).ToHashSet(); GD.Print($"   watching {string.Join(", ", watch)} around ({mid.X:0},{mid.Y:0})");
        _g.Rig.Focus = new Vector3(mid.X, _c.Hf.Sample(mid.X, mid.Y), mid.Y); _g.Rig.Dist = Num("dist", "110"); _g.Rig.Pitch = 1.15f; _g.Rig.Jump(); double t = 0, shot = 0; float secs = Num("secs", "60"), pace = Life.Pace[_c.Speed - 1]; int touch = 0, looks = 0; var stood = new Dictionary<Car, float>(); var longest = new Dictionary<Car, float>(); var said = new Dictionary<Car, double>(); int lines = 0; var held = new Dictionary<string, float>(); var pairs = new HashSet<(Car, Car)>(); var left = new Dictionary<(int, int), int>(); var was = new Dictionary<Car, (int, int)>(); var used = new Dictionary<int, int>();
        while (t < secs)
        {
            await Frame(); while (_c.Current is { } m) _c.Answer(m, 0); if (_c.Paused) _c.Paused = false; float dt = (float)Math.Min(0.1, GetProcessDeltaTime()); t += dt; var here = _g.Life.Cars.Where(v => !v.Gone && !v.Off && watch.Contains(v.Edge)).ToList(); looks++;
            foreach (var v in here)
            {
                if (was.TryGetValue(v, out var q) && q != (v.Edge, v.Way)) left[q] = left.GetValueOrDefault(q) + 1; if ((!was.TryGetValue(v, out var q2) || q2.Item1 != v.Edge) && v.Edge == at.Id && v.Way == 0) used[v.Lane] = used.GetValueOrDefault(v.Lane) + 1; was[v] = (v.Edge, v.Way); if (v.V > 0.3f || v.Parking != 0) { stood.Remove(v); continue; }
                float r = stood[v] = stood.GetValueOrDefault(v) + dt * pace; longest[v] = Math.Max(longest.GetValueOrDefault(v), r); string why = $"{v.For}/{v.Why}"; held[why] = held.GetValueOrDefault(why) + dt * pace;
                if (r > 25 && v.Lane != v.Want && t - said.GetValueOrDefault(v, -99) > 20 && lines++ < 40) { said[v] = t; var e = _c.Net.Edges[v.Edge]; GD.Print($"   {t,4:0} s {v.Kind} {v.Len:0.0} m on {v.Edge}/{v.Way} s {v.S:0} of {e.Length:0}, lane {v.Lane}{(v.Between ? " (between two)" : "")} wants {v.Want}, stands {r:0} s, room {(v.Room > 1e8f ? "free" : v.Room.ToString("0.0"))}, held by {v.For}/{v.Why}: {_g.Life.WhyStands(v)}"); }
            }
            foreach (var a in here) foreach (var b in here) if (a != b && a.P.Seed < b.P.Seed && a.Pos.DistanceTo(b.Pos) < (a.Len + b.Len) / 2 && Over(a, b)) { touch++; if (pairs.Add((a, b))) { string At(Car v) => $"{v.Kind} {(v.Crossing ? $"in node {v.Node?.Id} at {v.U:0} of {v.L:0}" : $"on {v.Edge}/{v.Way} at {v.S:0}")} lane {v.Lane}>{v.Want}{(v.Between ? " between" : "")} {v.V:0.0} m/s{(v.Fade > 0 ? " fading" : "")}{(v.Parking != 0 ? " parking" : "")}"; GD.Print($"   {t,4:0} s touch: {At(a)}  AND  {At(b)}"); } }
            if (dir != "" && (shot -= dt) <= 0) { shot = secs / 5; GetViewport().GetTexture().GetImage().SavePng($"{dir}/curve {t:00}.png"); }
        }
        foreach (var g in watch) { var e = _c.Net.Edges[g]; for (int w = 0; w < 2; w++) { var l = _g.Life.Cars.Where(v => !v.Gone && !v.Off && v.Edge == g && v.Way == w).ToList(); GD.Print($"   {g}/{w} {e.Length:0} m: {l.Count} cars, {l.Count(v => v.V < 0.3f)} stand, {l.Count(v => v.Len > 7)} large, {l.Count(v => v.Lane != v.Want)} want another lane; {left.GetValueOrDefault((g, w)) * 3600 / (secs * pace):0} an hour drove on, the equations let {e.Now.Out[w] * Junctions.Real:0} through and could {e.Now.Can[w] * Junctions.Real:0}"); } }
        if (at.Length > 0) { int lanes = at.CarLanes(0); GD.Print($"   lanes used on {at.Id}/0: {string.Join(" ", Enumerable.Range(-1, lanes + 1).Select(k => $"{k}: {used.GetValueOrDefault(k)}"))}"); } GD.Print("   stands because (what/why): " + string.Join(", ", held.OrderByDescending(q => q.Value).Take(8).Select(q => $"{q.Key} {q.Value:0} s"))); int over = longest.Count(q => q.Value > 90);
        void Check(string what, bool ok, string how) { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {what}   {how}"); } Check("cars do not run into each other", (float)touch / Math.Max(1, looks) < 0.05f, $"{(float)touch / Math.Max(1, looks):0.00} pairs at any moment, {pairs.Count} pairs: {string.Join("; ", pairs.Take(6).Select(p => $"{p.Item1.Kind} and {p.Item2.Kind}"))}"); Check("nobody stands for long", over == 0, $"{over} cars stood longer than 90 s, longest {(longest.Count > 0 ? longest.Values.Max() : 0):0} s");
    }
    static bool Over(Car a, Car b)
    {
        if (MathF.Abs(a.Pos.Y - b.Pos.Y) > 2) return false; Vector2[] Box(Car v) { var f = new Vector2(v.Dir.X, v.Dir.Z).Normalized(); var r = new Vector2(-f.Y, f.X); float l = v.Len / 2 - 0.25f, w = VehicleRenderer.Info(v.Kind).Width / 2 - 0.15f; var p = new Vector2(v.Pos.X, v.Pos.Z); return new[] { p + f * l + r * w, p + f * l - r * w, p - f * l - r * w, p - f * l + r * w }; }
        return Poly.Penetration(Box(a), Box(b)) > 0;
    }
}