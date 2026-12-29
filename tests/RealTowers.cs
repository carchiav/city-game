using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>The skyline of RealCity: each real tower on its spot before anything else takes the ground, and what stands between them in downtown.</summary>
public partial class RealCity
{
    bool Central(Vector2 p) { _heart ??= CenterForm.Draw(Downtown.Select(q => q - new Vector2(W.TX, W.TZ) * W.Tile).ToArray(), 152, new[] { 1f }); return _heart is { } c && c.Away(p) <= 1; }
    Center? _heart; readonly List<(Place p, Building b)> _towers = new();

    void Skyline()
    {
        int n = 0, late = 0; float off = 0; var missed = new List<string>(); foreach (var t in _places.Where(p => p.Kind.StartsWith("tower:")).OrderByDescending(p => int.Parse(p.Name)))
        {
            if (!W.Inside(t.P.X, t.P.Y, 20) || _c.Buildings.Values.Any(b => Special.Of(b.Look) != null && (Poly.Contains(b.Ground, t.P, -6) || b.Center.DistanceTo(t.P) < 30))) { late++; continue; } // a landmark stands for it
            int floors = int.Parse(t.Name); bool home = t.Kind == "tower:home", hotel = t.Kind == "tower:hotel", town = Central(t.P); var zone = town ? home ? Zone.ResTower : hotel ? Zone.ComHigh : Zone.ComTower : home ? Zone.ResHigh : hotel ? Zone.ComMed : Zone.OffMed;
            var b = _c.TowerAt(t.P, t.Angle * MathF.PI / 180, t.W, t.D, floors, home, hotel, 152.5f, 55, zone, _r); if (b == null) { missed.Add($"{t.P.Round()} {floors} floors"); continue; } n++; off += b.Center.DistanceTo(t.P); _towers.Add((t, b));
        }
        Say($"{n} towers, {off / Math.Max(1, n):0} m from their real spot on average, {late} are landmarks, no room for {missed.Count}" + (missed.Count > 0 ? ": " + string.Join(", ", missed.Take(12)) : ""));
        int lots = 0, shut = 0; foreach (var p in _places.Where(p => p.Kind is "garage" or "lot").OrderByDescending(p => p.W * p.D)) { float area = p.W * p.D; var look = p.Kind == "garage" ? Look.ParkingGarage : area > 1900 ? Look.ParkingLot : Look.ParkingSmall; if (Open(look, p) || look != Look.ParkingSmall && p.Kind == "lot" && Open(Look.ParkingSmall, p)) lots++; else shut++; } Say($"{lots} parking lots and garages downtown, no room for {shut}");
        bool Open(Look look, Place at) { var def = CivicDef.Of(look); City.Placement best = null; float least = 34; for (float r = 0; r <= 24; r += 8) for (int k = 0; k < (r == 0 ? 1 : 8); k++) { var pl = _c.PlanCivic(def, at.P + Curve2.Unit(k * MathF.PI / 4) * r); if (pl.Error != null || pl.Lost > 0) continue; float far = ((pl.Quad[0] + pl.Quad[2]) / 2).DistanceTo(at.P); if (far < least) { least = far; best = pl; } } if (best == null || _c.PlaceCivic(best) is not { } b) return false; b.State = BuildState.Active; b.Progress = 1; return true; }
    }

    /// <summary>The ground of a tower that its lot leaves over is no ground for another one: its base, shops or flats.</summary>
    void Bases()
    {
        var by = new Dictionary<Zone, List<ZoneCell>>(); foreach (var c in Plots()) if (c.B == null && City.HighRise(c.Zone) && Central(c.C)) { var z = c.Zone == Zone.ResTower ? Zone.ResHigh : c.Zone == Zone.ComTower ? Zone.OffMed : Zone.ComMed; if (!by.TryGetValue(z, out var l)) by[z] = l = new(); l.Add(c); } foreach (var (z, l) in by) _c.PaintZone(l, z);
    }
    /// <summary>Floors between the towers: what the map says, and three to five where a tower stands on that ground.</summary>
    int BlockFloors(int floors) => floors is > 0 and < 9 ? floors : 3 + _r.Next(3);

    /// <summary>Large buildings beside a street whose ground nobody has taken yet: free on their real spot, as wide and tall as they are, a long one in two or three parts.</summary>
    void Middles()
    {
        int n = 0, shut = 0; foreach (var m in _places.Where(p => p.Kind.StartsWith("block:")).OrderByDescending(p => p.W * p.D))
        {
            int f = int.Parse(m.Name); float a = m.Angle * MathF.PI / 180; var u = Curve2.Unit(a); int parts = m.W > 74 ? Math.Min(3, (int)(m.W / 46)) : 1; for (int k = 0; k < parts; k++)
            {
                var p = m.P + u * ((k + 0.5f) / parts - 0.5f) * m.W; if (!W.Inside(p.X, p.Y, 20) || _c.BuildingsIn(new Rect2(p, Vector2.Zero).Grow(16)).Any(b => b.Center.DistanceTo(p) < 22 || Poly.Contains(b.Ground, p))) continue; var look = m.Kind switch { "block:home" => f >= 6 ? Look.ApartmentSlab : Look.WalkUp, "block:hotel" => f >= 6 ? Look.Hotel : Look.MixedUse, "block:shop" => f >= 3 ? Look.MixedUse : Look.Flagship, _ => f >= 8 ? Look.OfficeBlock : Look.OfficeLow }; var (w0, w1, d0, d1) = BuildingFactory.SizeRange(look);
                int stage = Enumerable.Range(1, 8).OrderBy(s => Math.Abs(BuildingFactory.Floors(look, s) - f)).First(), wide = Math.Clamp((int)(m.W / parts / W.Cell), w0, w1), deep = Math.Clamp((int)(m.D / W.Cell), d0, d1); var e = _c.Net.Nearest(p, 200, out float s1, x => x.T.Zonable); bool back = e != null && (e.C.At(s1) - p).Dot(new Vector2(-u.Y, u.X)) < 0; bool ok = false;
                for (int small = 0; small < 4 && !ok; small++) { int w = Math.Max(w0, wide - small), d = Math.Max(d0, deep - small); foreach (var off in new[] { Vector2.Zero, u * 8, -u * 8, new Vector2(-u.Y, u.X) * 8, new Vector2(u.Y, -u.X) * 8 }) { float face = back ? a - MathF.PI / 2 : a + MathF.PI / 2; var q = City.FreeQuad(p + off, face, w, d); if (!_c.OnStreet(q) || _c.PlaceError(q, look) != null || _c.RoadThrough(q)) continue; if (_c.PlaceFree(look, stage, 2, _r.Next(1, 1 << 20), p + off, face, w, d, true) is { } b) { b.Stage0 = (byte)stage; b.Age = 400; ok = true; } break; } }
                if (ok) n++; else shut++;
            }
        }
        Say($"{n} large buildings inside the blocks, no room for {shut}");
    }

    /// <summary>--check file.city --uses file: only counts the skyline of a finished city.</summary>
    void CheckOnly(string city, string uses) { BuildingFactory.Init(); _c = SaveGame.Load(city); ReadUses(uses); SkylineCheck(); }

    /// <summary>Real floors against floors in the game, for downtown, and how many towers of one have one of the other near them.</summary>
    void SkylineCheck()
    {
        if (!W.Inside(Downtown[0].X - W.TX * W.Tile, Downtown[0].Y - W.TZ * W.Tile, 0)) return; int Floors(Building b) => Special.Of(b.Look) is { } odd ? odd.Look == Look.LmBallpark || odd.Look == Look.LmConvention || odd.Look == Look.LmMidway || odd.Look == Look.LmStarOfIndia ? 2 : (int)(odd.Height / 3.8f) : b.Civic != null ? 2 : BuildingFactory.Floors(b.Look, b.Spec.Stage);
        var real = _places.Where(p => p.Kind.StartsWith("tower:") && Central(p.P)).Select(p => (p.P, f: int.Parse(p.Name))).ToList(); var here = _c.Buildings.Values.Where(b => Central(b.Center)).Select(b => (P: b.Center, f: Floors(b), b.Look)).ToList(); string Row(IEnumerable<int> l) { var q = l.ToList(); return $"4-9: {q.Count(f => f is >= 4 and < 10)}, 10-19: {q.Count(f => f is >= 10 and < 20)}, 20-29: {q.Count(f => f is >= 20 and < 30)}, 30+: {q.Count(f => f >= 30)}"; }
        var low = Row(here.Select(h => h.f)); int hit = real.Count(r => here.Any(h => h.P.DistanceTo(r.P) < 40 && h.f > r.f * 0.75f && h.f < r.f * 1.3f + 1)), hit20 = real.Count(r => r.f >= 20 && here.Any(h => h.P.DistanceTo(r.P) < 40 && h.f > r.f * 0.75f && h.f < r.f * 1.3f + 1)), odd = here.Count(h => h.f >= 10 && !real.Any(r => r.P.DistanceTo(h.P) < 60)), odd20 = here.Count(h => h.f >= 20 && !real.Any(r => r.P.DistanceTo(h.P) < 60));
        Say($"skyline, real (towers of nine floors and more only): {Row(real.Select(r => r.f))}"); Say($"skyline, game: {low}; {hit} of {real.Count} real towers have one of their height within 40 m, {hit20} of {real.Count(r => r.f >= 20)} with 20 floors and more; {odd} towers of ten floors and more where there is none, {odd20} of them with 20 and more; tallest {_c.Buildings.Values.Where(b => Central(b.Center)).Max(b => BuildingFactory.HeightFor(b.Look, b.Spec.Stage)):0} m");
        int bare = 0, all = 0; foreach (var c in Plots()) if (Central(c.C)) { all++; if (c.B == null) bare++; } int dark = _c.Buildings.Values.Count(b => Central(b.Center) && b.Edge == null); Say($"{dark} buildings downtown without a street"); Say($"plots downtown: {all}, empty {bare}; buildings {here.Count}: " + string.Join(", ", here.GroupBy(h => h.Look).OrderByDescending(g => g.Count()).Take(24).Select(g => $"{g.Key} {g.Count()}")));
        foreach (var r in real.Where(r => r.f >= 20 && !here.Any(h => h.P.DistanceTo(r.P) < 40 && h.f > r.f * 0.75f && h.f < r.f * 1.3f + 1)).Take(12)) GD.Print($"   missing: {r.f} floors at {r.P.Round()}, there: " + string.Join(", ", here.Where(h => h.P.DistanceTo(r.P) < 45).Select(h => $"{h.Look} {h.f}")));
    }
}