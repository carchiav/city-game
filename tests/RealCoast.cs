using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

// Two roads the map does not give the way they are: the coast road, wide all the way from Oceanside to Del Mar, and the road in front of the airport.
public partial class RealCity
{
    static readonly HashSet<string> CoastNames = new(StringComparer.OrdinalIgnoreCase) { "Coast Highway 101", "North Coast Highway", "South Coast Highway", "North Coast Highway 101", "South Coast Highway 101", "Coast Highway", "Highway 101", "North Highway 101", "South Highway 101", "Camino Del Mar", "South Camino del Mar", "North Camino del Mar", "Pacific Coast Highway", "Carlsbad Boulevard" };
    static Vector2 Corner => new Vector2(W.TX, W.TZ) * W.Tile;
    bool OnCoast(St s) => !s.Main && !s.Link && s.Name != null && CoastNames.Contains(s.Name.Trim()) && (s.A.P + Corner) is { X: < -1500, Y: < -19000 };

    /// <summary>--only coast: what the map says about these two places, nothing is built.</summary>
    void CoastList()
    {
        foreach (var g in _s.Where(OnCoast).GroupBy(s => (s.Name, s.T.Kind))) GD.Print($"COAST {g.Key.Name} {g.Key.Kind}: {g.Count()} pieces, {g.Sum(s => Along(s.P)):0} m, z {g.Min(s => s.A.P.Y) + Corner.Y:0} to {g.Max(s => s.A.P.Y) + Corner.Y:0}");
        foreach (var g in _s.Where(s => !s.Main && !s.Link && !OnCoast(s) && s.Name != null && (s.A.P + Corner) is { X: < -1500, Y: < -19000 } && (s.Name.Contains("101") || s.Name.Contains("Highway") || s.Name.Contains("Torrey") || s.Rank >= 5)).GroupBy(s => s.Name)) GD.Print($"OTHER {g.Key}: {g.Sum(s => Along(s.P)):0} m, around {(g.First().A.P + Corner).Round()}, {string.Join(" ", g.Select(s => s.T.Kind).Distinct())}");
        foreach (var s in _s.Where(s => s.Name == "Airport Terminal Road" || s.Name == "North Harbor Drive" && (s.A.P + Corner).DistanceTo(new(1900, 3000)) < 1500)) { var o1 = new Vector2(1216, 2122) - Corner; GD.Print($"PATH {s.Name}: " + string.Join(" ", s.P.Select(p => $"{(p - o1).Dot(new(0.9607f, 0.2775f)):0},{(p - o1).Dot(new(-0.2775f, 0.9607f)):0}"))); }
        foreach (var s in _s.Where(s => OnCoast(s) && s.T.OneWay)) GD.Print($"ONE {s.Name} {s.T.Kind} {(s.A.P + Corner).Round()} to {(s.B.P + Corner).Round()} {Along(s.P):0} m, partner {Partner(s):0} m");
        var a = new Vector2(1216, 2122) - Corner; var u = new Vector2(0.9607f, 0.2775f); var v = new Vector2(-0.2775f, 0.9607f); (float u, float v) L(Vector2 p) => ((p - a).Dot(u), (p - a).Dot(v));
        foreach (var s in _s) { bool near = false; for (float d = 0; d <= Along(s.P) && !near; d += 15) { var q = L(At(s.P, d).p); near = q.u is > -330 and < 1900 && q.v is > 60 and < 900; } if (near) { var p = L(s.A.P); var q = L(s.B.P); GD.Print($"AIR {s.T.Kind} rank {s.Rank} '{s.Name}' uv {p.u:0},{p.v:0} to {q.u:0},{q.v:0} {Along(s.P):0} m level {s.L.Min()}..{s.L.Max()}"); } }
    }
    /// <summary>How far away the other half of a divided road is: a one-way street of the coast road that runs the opposite way beside this one.</summary>
    float Partner(St s)
    {
        float l = Along(s.P), sum = 0; int n = 0, hit = 0; foreach (float f in new[] { 0.15f, 0.35f, 0.5f, 0.65f, 0.85f }) { n++; var (p, d) = At(s.P, l * f); float best = 1e9f; foreach (var o in _s) { if (o == s || !o.T.OneWay || !OnCoast(o) || o.A.P.DistanceTo(p) > 2500) continue; float ol = Along(o.P); for (float t = 0; t <= ol; t += 12) { var (q, e) = At(o.P, t); if (e.Dot(d) < -0.8f) best = MathF.Min(best, q.DistanceTo(p)); } } if (best < 110) { hit++; sum += best; } } return hit * 2 > n ? sum / hit : 1e9f;
    }

    // ------------------------------------------------------------ what is done about it, before the lots and curves

    /// <summary>The coast road is an avenue all the way (the user's wish). Where it really has two halves apart from each other these stay one-way streets; a half whose other half is closed for building work on the map becomes the whole road.</summary>
    void Coast()
    {
        int n = 0, whole = 0, halves = 0; float len = 0; foreach (var (s, far) in _s.Where(OnCoast).Select(s => (s, s.T.OneWay ? Partner(s) : 1e9f)).ToList()) { len += Along(s.P); if (far < 1e8f) { halves++; continue; } if (s.T.OneWay) whole++; if (s.T.Kind != RoadKind.Avenue) n++; s.T = RoadType.Of(RoadKind.Avenue); }
        Say($"coast road: {len / 1000:0.0} km, {n} pieces made an avenue, {whole} of them had only one half, {halves} are halves of their own");
    }

    /// <summary>--crop 1, with --tiles: only the streets on this part of the land, for a quick trial with the roads of the whole county.</summary>
    void Crop() { int n = 0; foreach (var s in _s.ToList()) if (!W.Inside(s.A.P.X, s.A.P.Y, 30) || !W.Inside(s.B.P.X, s.B.P.Y, 30) || s.P.Exists(p => !W.Inside(p.X, p.Y, 20))) { Drop(s); s.A.Edge = s.B.Edge = true; n++; } _k.RemoveAll(k => k.S.Count == 0); Say($"{n} streets of the rest of the county left out"); }

    /// <summary>The junction of a street nearest to a place, made there if none is near enough.</summary>
    Kn JoinAt(St s, Vector2 p)
    {
        float l = Along(s.P), best = 1e9f, at = 0; for (float d = 0; d <= l; d += 2) { float q = At(s.P, d).p.DistanceTo(p); if (q < best) { best = q; at = d; } } if (at < 22) return s.A; if (at > l - 22) return s.B;
        var k = new Kn { P = At(s.P, at).p }; _k.Add(k); int cut = 1; float sum = 0; while (cut < s.P.Count - 1 && sum + s.P[cut].DistanceTo(s.P[cut - 1]) < at) { sum += s.P[cut].DistanceTo(s.P[cut - 1]); cut++; }
        var rest = new St { A = k, B = s.B, T = s.T, Rank = s.Rank, Name = s.Name, P = s.P.Skip(cut).Prepend(k.P).ToList(), L = s.L.Skip(cut).Prepend(s.L[cut]).ToList() }; if (rest.P[1].DistanceTo(k.P) < 0.5f && rest.P.Count > 2) { rest.P.RemoveAt(1); rest.L.RemoveAt(1); }
        s.P = s.P.Take(cut).Append(k.P).ToList(); s.L = s.L.Take(cut).Append(s.L[cut - 1]).ToList(); if (s.P[^2].DistanceTo(k.P) < 0.5f && s.P.Count > 2) { s.P.RemoveAt(s.P.Count - 2); s.L.RemoveAt(s.L.Count - 2); } s.B.S.Remove(s); s.B = k; k.S.Add(s); k.S.Add(rest); rest.B.S.Add(rest); _s.Add(rest); return k;
    }
    St NewStreet(Kn a, Kn b, RoadKind kind, string name, params Vector2[] between) { var p = between.Prepend(a.P).Append(b.P).ToList(); var s = new St { A = a, B = b, T = RoadType.Of(kind), Rank = 5, Name = name, P = p, L = p.Select(_ => (sbyte)0).ToList() }; _s.Add(s); a.S.Add(s); b.S.Add(s); GD.Print($"   {name}: {kind}, {Along(p):0} m from {(a.P + Corner).Round()} to {(b.P + Corner).Round()}"); return s; }
    Kn NewEnd(Vector2 p) { var k = new Kn { P = p }; _k.Add(k); return k; }
    /// <summary>The street of that name nearest to a place.</summary>
    St Nearby(string name, Vector2 p, float most) { St best = null; float least = most; foreach (var s in _s) { if (s.Main || s.Link || !string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase)) continue; for (float d = 0, l = Along(s.P); d <= l; d += 6) { float q = At(s.P, d).p.DistanceTo(p); if (q < least) { least = q; best = s; } } } return best; }
    void Drop(St s) { _s.Remove(s); s.A.S.Remove(s); s.B.S.Remove(s); }

    /// <summary>The airport: the web of ramps in front of the terminals makes way for one road along both fronts, from the end of the road that comes in, with two ways to North Harbor Drive and one to McCain Road.</summary>
    void AirportRoad()
    {
        var a = new Vector2(1216, 2122) - Corner; Vector2 At2(float u, float v) => a + new Vector2(0.9607f, 0.2775f) * u + new Vector2(-0.2775f, 0.9607f) * v; if (!W.Inside(At2(600, 500).X, At2(600, 500).Y, 1500)) return;
        var web = _s.Where(s => s.Link && s.Name != null && (s.Name.StartsWith("Ramp to Terminal") || s.Name.StartsWith("Ramp to Airport exit")) && s.A.P.DistanceTo(At2(700, 500)) < 1500 || s.Name == "Airport Terminal Road" && s.A.P.DistanceTo(At2(1339, 466)) < 60).ToList(); foreach (var s in web) Drop(s); var road = RoadType.Of(RoadKind.Road4); float off = road.Half + 2;
        // whatever led into the web alone leads nowhere now
        int more = 0; for (bool again = true; again;) { again = false; foreach (var k in web.SelectMany(s => new[] { s.A, s.B }).Distinct()) if (k.S.Count > 0 && k.P.DistanceTo(At2(1339, 466)) > 60 && !k.Edge && (k.S.TrueForAll(s => s.T.OneWay && s.A == k) || k.S.TrueForAll(s => s.T.OneWay && s.B == k)) && !k.S.Exists(s => s.Main)) { GD.Print($"   {k.S[0].T.Kind} {k.S[0].Name} at {(k.P + Corner).Round()} leads nowhere without the ramps, left out"); web.Add(k.S[0]); Drop(k.S[0]); more++; again = true; break; } }
        var harbor = Nearby("North Harbor Drive", At2(1326, 526), 60); var east = _k.Where(k => k.S.Exists(s => s.Name == "Airport Terminal Road")).OrderBy(k => k.P.DistanceTo(At2(1339, 466))).FirstOrDefault(); if (harbor == null || east == null || east.P.DistanceTo(At2(1339, 466)) > 60) { GD.Print("BAD  the airport road finds nothing to join"); return; }
        NewStreet(east, JoinAt(harbor, At2(1326, 526)), RoadKind.Road4, "Airport Terminal Road"); float v1 = 424 + off, v2 = 656.6f + off; var turn = NewEnd(At2(636, v2)); var way = new List<Vector2> { At2(1300, 452), At2(1272, v1 + 3), At2(1240, v1) }; for (int i = 0; i <= 4; i++) { float t = i / 4f * MathF.PI / 2; way.Add(At2(664 - 28 * MathF.Sin(t), v1 + 28 - 28 * MathF.Cos(t))); }
        NewStreet(east, turn, RoadKind.Road4, "Airport Terminal Road", way.ToArray()); if (Nearby("North Harbor Drive", At2(636, 709), 60) is { } h2) NewStreet(turn, JoinAt(h2, At2(636, 709)), RoadKind.Road4, "Airport Terminal Road"); if (Nearby("Mc Cain Road", At2(-214, 698), 80) is { } mc) NewStreet(turn, JoinAt(mc, At2(-214, 698)), RoadKind.Road4, "Airport Terminal Road", At2(-120, v2), At2(-160, v2 + 5)); else GD.Print("BAD  no McCain Road for the west end of the airport road");
        foreach (var k in _k.Where(k => k.S.Count == 0).ToList()) _k.Remove(k); Say($"airport: {web.Count} pieces of ramps and roads out ({more} that led nowhere), {_s.Count(s => s.Name == "Airport Terminal Road")} pieces of its own road");
    }

    /// <summary>A short street along the front of a landmark that has none, and from there the shortest way to a street of that name.</summary>
    void FrontStreet(Look look, string name, string to, float half)
    {
        foreach (var m in MarkSites().Where(m => m.Look == look)) { var d = Curve2.Unit(m.Angle); var t = Curve2.RightOf(d); var mid = m.P + d * (m.Def.D * 4 + RoadType.Of(RoadKind.Road).Half + 2); if (Nearby(to, mid, 600) is not { } st) { GD.Print($"BAD  no {to} near {name}"); continue; } float best = 1e9f; Vector2 on = default; for (float s = 0, l = Along(st.P); s <= l; s += 4) { var q = At(st.P, s).p; if (q.DistanceTo(mid) < best) { best = q.DistanceTo(mid); on = q; } } if ((on - mid).Dot(t) < 0) t = -t; var k = JoinAt(st, on); var corner = NewEnd(mid + t * Math.Clamp((k.P - mid).Dot(t), 20, half)); NewStreet(NewEnd(mid - t * half), corner, RoadKind.Road, name); NewStreet(corner, k, RoadKind.Road, name); }
    }

    static readonly HashSet<Look> Cleared = new() { Look.LmFashion, Look.LmMissionMall, Look.LmUtcMall, Look.LmElCamino, Look.LmSdsu, Look.LmRunwayW, Look.LmRunwayE, Look.LmTermTwo };
    /// <summary>Takes the inner streets off the biggest lots: whatever lies mostly on one goes, whatever only comes in ends before it, and what hangs on nothing afterwards goes too. A street that just clips a corner stays, the lot moves a little then. Freeways, ramps and big roads are never touched, only told.</summary>
    void ClearLots()
    {
        foreach (var site in MarkSites().Where(m => Cleared.Contains(m.Look)))
        {
            var d = Curve2.Unit(site.Angle); var t = Curve2.RightOf(d); float hx = site.Def.W * 4, hz = site.Def.D * 4; bool In(Vector2 p, float more) => MathF.Abs((p - site.P).Dot(t)) < hx + more && MathF.Abs((p - site.P).Dot(d)) < hz + more;
            int gone = 0, cut = 0; var touched = new HashSet<Kn>(); foreach (var s in _s.Where(s => s.A.P.DistanceTo(site.P) < 2200 && s.P.Exists(p => In(p, 40))).ToList())
            {
                float l = Along(s.P), more = s.T.Half + 1.5f, inside = 0, first = -1, last = 0; for (float q = 0; q <= l; q += 2) if (In(At(s.P, q).p, more)) { inside += 2; if (first < 0) first = q; last = q; } if (inside < 4) continue; bool a = In(s.A.P, more), b = In(s.B.P, more);
                if (Stays(s, site.Look) || !a && !b && inside < 110) { GD.Print($"   {site.Def.Name}: {s.T.Kind} {s.Name} rank {s.Rank}{(s.Link ? " (ramp)" : "")} at {(At(s.P, (first + last) / 2).p + Corner).Round()} has {inside:0} of {l:0} m on its lot, level {s.L.Min()}..{s.L.Max()}, stays"); continue; }
                touched.Add(s.A); touched.Add(s.B); Drop(s); gone++; if (inside > l * 0.8f || s.T.OneWay) continue;
                void Rest(float from, float to, Kn end, bool atStart) { if (to - from < 30) return; var p = Part(s.P, from, to); var k = NewEnd(atStart ? p[^1] : p[0]); var r = new St { A = atStart ? end : k, B = atStart ? k : end, T = s.T, Rank = s.Rank, Name = s.Name, P = p, L = p.Select(_ => (sbyte)0).ToList() }; _s.Add(r); r.A.S.Add(r); r.B.S.Add(r); cut++; }
                if (!a) Rest(0, first - 6, s.A, true); if (!b) Rest(last + 6, l, s.B, false);
            }
            // what is left hanging on nothing, and one-way streets that lead nowhere now
            for (bool again = true; again;) { again = false; foreach (var k in touched.ToList()) if (!k.Edge && k.S.Count > 0 && (k.S.TrueForAll(s => s.T.OneWay && s.A == k) || k.S.TrueForAll(s => s.T.OneWay && s.B == k)) && !k.S.Exists(s => s.Main || s.Link)) { var s = k.S[0]; touched.Add(s.A); touched.Add(s.B); Drop(s); gone++; again = true; } }
            foreach (var k in touched) { if (k.S.Count == 0) continue; var seen = new HashSet<Kn> { k }; var q = new Queue<Kn>(); q.Enqueue(k); bool big = false; while (q.TryDequeue(out var c) && !big) foreach (var s in c.S) foreach (var o in new[] { s.A, s.B }) if (seen.Add(o)) { q.Enqueue(o); big |= seen.Count > 60 || o.Edge; } if (big) continue; foreach (var s in seen.SelectMany(c => c.S).Distinct().ToList()) { Drop(s); gone++; } }
            GD.Print($"   {site.Def.Name}: {gone} inner streets taken off its lot, {cut} ends left beside it");
        }
        _k.RemoveAll(k => k.S.Count == 0);
    }

    static readonly string[] InnerToo = { "Town Center Drive", "Via Cantebria" };
    bool Stays(St s, Look l) => s.Main || s.Link || s.Rank > 4 && !(l == Look.LmElCamino && InnerToo.Contains(s.Name));
    /// <summary>--only fit: how big each of these lots may be, and where, between the streets that stay.</summary>
    void FitLots()
    {
        foreach (var site in MarkSites().Where(m => Cleared.Contains(m.Look) || m.Look is Look.LmLafayette or Look.LmDelMar or Look.LmTermOne))
        {
            var d = Curve2.Unit(site.Angle); var t = Curve2.RightOf(d); float hx = site.Def.W * 4, hz = site.Def.D * 4; var pts = new List<(float x, float z, float r)>(); foreach (var s in _s.Where(s => s.A.P.DistanceTo(site.P) < 2600 && (Stays(s, site.Look) || site.Look == Look.LmLafayette))) for (float q = 0, l = Along(s.P); q <= l; q += 4) { var p = At(s.P, q).p - site.P; float x = p.Dot(t), z = p.Dot(d); if (MathF.Abs(x) < hx + 110 && MathF.Abs(z) < hz + 110) pts.Add((x, z, s.T.Half + 1.5f)); }
            float best = 1e9f; string say = "nothing found"; for (int a = 0; a <= 9; a++) for (int b = 0; b <= 9; b++) { float ax = hx - a * 4, az = hz - b * 4, lost = (hx * hz - ax * az) / (hx * hz) * 1600 + (site.Look == Look.LmMissionMall && a + b > 0 ? 500 : 0); if (lost >= best) continue; int runs = site.Look == Look.LmRunwayE ? 0 : 36; for (float mx = -runs * 2; mx <= runs * 2; mx += 2) for (float mz = -runs * 2; mz <= runs * 2; mz += 2) { float c = lost + (MathF.Abs(mx) + MathF.Abs(mz)) * 0.25f; if (c >= best) continue; bool ok = true; foreach (var (px, pz, r) in pts) if (MathF.Abs(px - mx) < ax + r && MathF.Abs(pz - mz) < az + r) { ok = false; break; } if (!ok) continue; float gap = 60; foreach (var (px, pz, r) in pts) if (pz > mz + az - 4 && MathF.Abs(px - mx) < 24) gap = MathF.Min(gap, pz - mz - az - r + 1.5f); if (!site.Look.ToString().StartsWith("LmRunway")) c += MathF.Max(0, gap - 3) * 1.5f; if (c >= best) continue; best = c; var at = site.P + t * mx + d * mz + Corner; say = $"{site.Def.W - a} x {site.Def.D - b} cells (from {site.Def.W} x {site.Def.D}) at {at.Round()}, moved {mx:0} along and {mz:0} toward the front; nearest street in front of the middle {pts.Where(q => q.z > mz + az - 4 && MathF.Abs(q.x - mx) < 24).Select(q => q.z - mz - az - q.r + 1.5f).DefaultIfEmpty(999).Min():0.0} m"; } }
            GD.Print($"FIT {site.Def.Name}: {say}");
        }
    }
}
