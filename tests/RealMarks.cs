using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Part of RealCity: the landmarks of San Diego where they really stand, turned as they really are.</summary>
public partial class RealCity
{
    /// <summary>Up to 29 December a street built beside a ship filled the sea under it with sand. Puts the real ground back around everything that stands in the water, but for what lies under roads and other lots.</summary>
    void Sea()
    {
        int q = (W.HN - 1) / W.Tiles, n = 0; var tiles = new Dictionary<(int, int), int[]>();
        foreach (var b in _c.Buildings.Values.Where(b => Special.Of(b.Look) is { Water: true }).ToArray())
        {
            var box = b.Box.Grow(16); int x0 = Math.Max(0, (int)(box.Position.X / W.HStep)), z0 = Math.Max(0, (int)(box.Position.Y / W.HStep)), x1 = Math.Min(W.HN - 2, (int)(box.End.X / W.HStep) + 1), z1 = Math.Min(W.HN - 2, (int)(box.End.Y / W.HStep) + 1), here = 0; float most = 0; var others = _c.BuildingsIn(box).Where(o => o != b).ToArray();
            for (int z = z0; z <= z1; z++) for (int x = x0; x <= x1; x++)
            {
                var p = new Vector2(x, z) * W.HStep; if (Off(b.Ground, p) > 14 || others.Any(o => Off(o.Ground, p) < 3)) continue; bool road = false; foreach (var net in new[] { _c.Net, _c.Rail }) foreach (var e in net.EdgesIn(new Rect2(p, Vector2.Zero).Grow(4))) { if (e.T.IsSubway) continue; float s = e.C.Closest(p, out float d); if (d < e.Side + 4 && !e.BridgeAt(s)) road = true; } if (road) continue;
                var t = (x / q, z / q); if (!tiles.TryGetValue(t, out var real)) tiles[t] = real = SaveGame.Real(_c, W.TX + t.Item1, W.TZ + t.Item2, 14); if (real == null) continue; float h = real[z % q * (q + 1) + x % q] / 100f - 100; ref float now = ref _c.Hf.H[z * W.HN + x]; if (now < h + 0.05f) continue; most = Math.Max(most, now - h); now = h; here++;
            }
            n += here; if (here > 0) _c.Hf.NotifyChanged(new Rect2I(x0, z0, x1 - x0 + 1, z1 - z0 + 1)); GD.Print($"   {b.Name ?? b.Look.ToString()}: {here} points lowered by up to {most:0.0} m, its middle now {_c.Hf.Sample(b.Center.X, b.Center.Y):0.0} m");
        }
        Say($"the sea is back at {n} points");
        static float Off(Vector2[] a, Vector2 p) { if (Poly.Contains(a, p)) return 0; float d = 1e9f; for (int i = 0; i < a.Length; i++) d = Math.Min(d, p.DistanceTo(Geometry2D.GetClosestPointToSegment(p, a[i], a[(i + 1) % a.Length]))); return d; }
    }
    /// <summary>What a finished city still lacks: landmarks that something else took the place of, the way to the Shell, and the platforms of America Plaza on their own side of the street.</summary>
    void Touch()
    {
        var o = new Vector2(W.TX, W.TZ) * W.Tile; _c.Free = true; foreach (var site in MarkSites().Where(s => !_c.HasUnique(s.Look)).ToList()) { var q = City.FreeQuad(site.P, site.Angle, site.Def.W, site.Def.D); foreach (var b in _c.BuildingsIn(Poly.Bounds(q)).Where(b => Poly.Penetration(b.Ground, q) > 0.4f).ToList()) { bool goes = !b.Fixed && (b.Civic == null || Poly.Area(b.Ground) <= 2600); GD.Print($"   on the spot of {site.Def.Name}: {b.Name ?? b.Look.ToString()} ({b.Look}, {Poly.Area(b.Ground):0} m2) at {b.Center.Round()}, {(goes ? "goes" : "stays")}"); if (goes) _c.TearDown(b); } } Marks(); foreach (var b in _c.BuildingsIn(new Rect2(new Vector2(5040, 5640) - o, Vector2.Zero).Grow(150)).Where(b => b.Civic != null)) GD.Print($"   by the way to the Shell: {b.Look} {b.Name} corners {string.Join(" ", b.Ground.Select(p => p.Round()))}");
        ShellWay(); PlazaStop();
    }
    /// <summary>Marina Park Way, from Harbor Drive out to the Shell: laid before the parks, or the waterfront park takes its place.</summary>
    void ShellWay()
    {
        var o = new Vector2(W.TX, W.TZ) * W.Tile; if (!W.Inside((new Vector2(5122, 5582) - o).X, (new Vector2(5122, 5582) - o).Y, 200) || _c.Net.Edges.Values.Any(e => e.Name == "Marina Park Way" && e.C.At(0).DistanceTo(new Vector2(4990, 5716) - o) < 90)) return;
        var way = new[] { new Vector2(5122, 5582), new Vector2(5066, 5602), new Vector2(5010, 5677), new Vector2(4990, 5716), new Vector2(4915, 5722) }.Select(p => p - o).ToArray(); if (_c.Net.Nearest(way[0], 140, out float s0, x => x.T.Zonable && !x.T.Fast) is { } from) { if (from.C.At(s0).DistanceTo(way[0]) > 12) way = way.Prepend(from.C.At(s0)).ToArray(); else way[0] = from.C.At(s0); }
        for (int i = 0; i + 1 < way.Length; i++) { var pl = _c.Planner.Plan(new List<Curve2> { Curve2.Line(way[i], way[i + 1]) }, RoadType.Of(RoadKind.Street), 0, 0); var made = pl.Ok ? _c.BuildRoad(pl) : null; if (made != null) foreach (var e in made) e.Name = "Marina Park Way"; GD.Print($"   Marina Park Way {way[i].Round()} to {way[i + 1].Round()}: {(made != null ? "laid" : pl.Error)}"); }
    }
    void PlazaStop()
    {
        var o = new Vector2(W.TX, W.TZ) * W.Tile;
        // the real America Plaza lies east of Kettner Boulevard, beside the tower
        var plaza = new Vector2(4525, 4457) - o; foreach (var st in _c.MyLines.Where(l => l.Kind == TransitKind.Train).SelectMany(l => l.Stops).Where(q => q.B == 0 && q.P.DistanceTo(plaza) < 25)) { float least = 1e9f; Vector2 best = st.P; foreach (var e in _c.Rail.EdgesIn(new Rect2(plaza, Vector2.Zero).Grow(90))) for (float s = 2; s < e.Length && e.T.Kind == RoadKind.Rail; s += 3) { var p = e.C.At(s); float d = p.DistanceTo(plaza); if (p.X > plaza.X + 4 && d < least && _c.BareHits(e, s) == 0) { least = d; best = p; } } GD.Print($"   America Plaza: {st.P.Round()} to {best.Round()}"); st.P = best; } _c.LineChanged();
    }
    /// <summary>Which way the front of each looks (degrees on the map: 0 east, 90 south, 180 west, 270 north), and the middle of its lot in coordinates of the first map where that is not the middle of the outline in the map data.
    /// The outline says how exactly it is turned (Snap); a shape with no clear long side, or one that lies crosswise, gets the plain angle.</summary>
    static readonly Dictionary<Look, (float Front, float X, float Z, bool Snap)> Turned = new()
    {
        [Look.LmHotelDel] = (315, 3654, 8351, true), [Look.LmMidway] = (0, 3944, 4710, false), [Look.LmStarOfIndia] = (0, 4078, 3995, false), [Look.LmCrystalPier] = (344.4f, -3813, -4415, false), [Look.LmCalifornia] = (90, 6086, 2726, false), [Look.LmBotanical] = (90, 6383, 2682, false), [Look.LmOrgan] = (270, 6271, 2955, false),
        [Look.LmMission] = (135, 0, 0, true), [Look.LmCabrillo] = (90, -2043, 9121, false), [Look.LmSalk] = (0, 0, 0, false), [Look.LmGeisel] = (90, 0, 0, false), [Look.LmCoaster] = (0, -3278, -1592, false), [Look.LmDepot] = (90, 4466.5f, 4360, false), [Look.LmBallpark] = (90, 0, 0, false), [Look.LmConvention] = (303, 0, 0, true),
        [Look.LmCounty] = (0, 0, 0, false), [Look.LmElCortez] = (90, 0, 0, false), [Look.LmObelisk] = (90, 4551, 4444, false), [Look.LmEmerald] = (90, 0, 0, false), [Look.LmHarborHotels] = (302, 0, 0, true),
        [Look.UcUnion] = (180, -1756, -13702, false), [Look.UcPortal] = (136, 0, 0, true), [Look.UcArena] = (90, 0, 0, true), [Look.UcHospital] = (280, 0, 0, true), [Look.UcTheater] = (60, 0, 0, true), [Look.UcSunBird] = (0, -2063, -13554, false)
    };
    /// <summary>Landmarks since 7.3: the middle of the lot in coordinates of the first map and which way the front looks. From the outlines in the map data; the bank from its address.</summary>
    static readonly (Look look, float X, float Z, float Front)[] Added = { (Look.LmLibrary, 5914, 5261, 0), (Look.LmShell, 4827, 5718, 42), (Look.LmAirSpace, 5899, 3334, 270), (Look.LmSerra, 2247, -358, 165), (Look.LmImmaculata, 2500, -1769, 77), (Look.LmBalboa, 5244, 4655, 0), (Look.LmLouisBank, 5385, 4687, 180), (Look.LmLeucadian, -8195, -35326, 345), (Look.LmDieguito, -5310, -31270, 90), (Look.LmCostaCanyon, -1089, -35098, 240),
        (Look.LmPaloma, -7048, -32196, 174), (Look.LmKeno, -7217, -32778, 342), (Look.LmAlila, -8543, -36111, 340.7f), (Look.LmKraken, -5765, -28549, 164), (Look.LmChartHouse, -5782, -28414, 344), (Look.LmKook, -6036, -29177, 334), (Look.LmDelMar, -4159, -24395, 106), (Look.LmTermOne, 2222, 2668, 106.11f), (Look.LmTermTwo, 1312.7f, 2529.4f, 106.11f), (Look.LmRunwayW, 1896, 2276, 106.11f), (Look.LmRunwayE, 3275.3f, 2675.2f, 106.11f), (Look.LmOrchid, 9535, -802, 90), (Look.LmLestatA, 8940, -749, 270), (Look.LmLestatB, 6643, -286, 0), (Look.LmLestatC, 5917, 901, 270), (Look.LmFashion, 4709, -1300, 262), (Look.LmMissionMall, 6527, -1394, 253), (Look.LmUtcMall, 645, -12644, 180), (Look.LmLafayette, 7188, 193, 270), (Look.LmNorthPark, 8068, 922, 270), (Look.LmSeaport, 4382, 5194, 270), (Look.LmSdsu, 13722, -2235, 0), (Look.LmElCamino, -4356, -34346, 0) };
    readonly record struct MarkSite(Place M, Look Look, SpecialDef Def, Vector2 P, float Angle, bool Known);
    IEnumerable<MarkSite> MarkSites()
    {
        foreach (var m in _places.Where(p => p.Kind.StartsWith("mark:")))
        {
            if (!Enum.TryParse<Look>(m.Kind[5..], out var look) || Special.Of(look) is not { } def) continue; if (look == Look.LmDepot) def = def with { W = 5 }; /* the real tracks run beside it */ float a = m.Angle * MathF.PI / 180; var p = m.P; bool known = Turned.TryGetValue(look, out var t); if (!known) { yield return new(m, look, def, p, def.W >= def.D ? a + MathF.PI / 2 : a, false); continue; }
            float front = t.Front * MathF.PI / 180; if (t.X != 0) p = new Vector2(t.X, t.Z) - new Vector2(W.TX, W.TZ) * W.Tile; if (t.Snap) { float best = 9; for (int k = 0; k < 4; k++) { float off = MathF.Abs(Mathf.AngleDifference(a + k * MathF.PI / 2, front)); if (off < best) { best = off; a += 0; front = off < MathF.PI / 4 ? a + k * MathF.PI / 2 : front; } } } yield return new(m, look, def, p, front, true);
        }
		// the map data has no name for this one: the offices of McParlane & Associates, 4830 Viewridge Avenue
		foreach (var (look, x, z, front) in Added) { if (_places.Any(p => p.Kind == "mark:" + look)) continue; var p = new Vector2(x, z) - new Vector2(W.TX, W.TZ) * W.Tile; var def = Special.Of(look); if (def != null && W.Inside(p.X, p.Y, 60)) yield return new(new("mark:" + look, def.Name, p, 0, def.W * 8, def.D * 8), look, def, p, front * MathF.PI / 180, true); }
		if (!_places.Any(p => p.Kind == "mark:LmMcParlane")) { var p = new Vector2(8981, -7697) - new Vector2(W.TX, W.TZ) * W.Tile; var def = Special.Of(Look.LmMcParlane); if (W.Inside(p.X, p.Y, 40)) yield return new(new("mark:LmMcParlane", def.Name, p, 0, 50, 34), Look.LmMcParlane, def, p, 0, true); }
    }

    /// <summary>The map draws the drives on the grounds of a landmark as streets. Dead ends that reach into its lot stop at its edge; a little street that lies in it for the most part goes, if one gets around without it.</summary>
    void Yards()
    {
        int gone = 0, cut = 0; foreach (var site in MarkSites())
        {
            var q = City.FreeQuad(site.P, site.Angle, site.Def.W, site.Def.D); bool In(Vector2 p, float wide) { for (int i = 0, j = 3; i < 4; j = i++) { var d = (q[i] - q[j]).Normalized(); if ((p - q[j]).Dot(Curve2.RightOf(d)) * Side(q) > wide) return false; } return true; }
            for (int pass = site.Look >= Look.LmLeucadian ? 3 : 1; pass > 0; pass--) /* a street may be a dead end only once another one is gone */ foreach (var s in _s.Where(s => !s.Main && !s.Link && s.Rank <= 4 && (s.A.P.DistanceTo(site.P) < 900 || s.B.P.DistanceTo(site.P) < 900)).ToList())
            {
                if (!_s.Contains(s)) continue;
                float l = Along(s.P), wide = s.T.Half * 0.8f, inside = 0; var on = new List<float>(); for (float d = 0; d <= l; d += 3) if (In(At(s.P, d).p, wide)) { inside += 3; on.Add(d); } if (inside < 9) continue; if (site.Def.Water && inside > l * 0.3f) { var ends = new[] { s.A, s.B }; Out(s); gone++; GD.Print($"   {site.Def.Name}: {s.T.Kind} {s.Name}, {inside:0} of {l:0} m on its lot, left out: the pier comes with it"); foreach (var k in ends) Loose(k); continue; } bool endA = s.A.S.Count == 1 && !s.A.Edge, endB = s.B.S.Count == 1 && !s.B.Edge; string what = $"   {site.Def.Name}: {s.T.Kind} {s.Name} at {At(s.P, on[on.Count / 2]).p.Round()}, {inside:0} of {l:0} m on its lot";
                if (endA || endB)
                {
                    float left = endB ? on[0] - 3 : l - on[^1] - 3; if (left < 45) { Out(s); gone++; GD.Print(what + ", left out"); continue; } var k = new Kn { P = At(s.P, endB ? left : l - left).p }; _k.Add(k); var part = endB ? Part(s.P, 0, left) : Part(s.P, l - left, l); var lev = part.Select((_, i) => (sbyte)0).ToList(); s.P = part; s.L = lev; if (endB) { s.B.S.Remove(s); s.B = k; } else { s.A.S.Remove(s); s.A = k; } k.S.Add(s); cut++; GD.Print(what + ", ends before it"); continue;
                }
                if (inside > l * 0.45f && s.Rank <= 3 && Around(s)) { Out(s); gone++; GD.Print(what + ", left out"); } else GD.Print(what + ", stays");
            }
        }
        _k.RemoveAll(k => k.S.Count == 0); if (gone + cut > 0) Say($"{gone} drives on the lots of landmarks left out, {cut} end before them");
        void Out(St s) { _s.Remove(s); s.A.S.Remove(s); s.B.S.Remove(s); }
        static float Side(Vector2[] q) => (q[2] - q[1]).Dot(Curve2.RightOf((q[1] - q[0]).Normalized())) > 0 ? -1 : 1;
        // a one-way street that leads nowhere now, or comes from nowhere
        void Loose(Kn k) { while (k.S.Count > 0 && !k.Edge && (k.S.TrueForAll(s => s.T.OneWay && s.A == k) || k.S.TrueForAll(s => s.T.OneWay && s.B == k)) && !k.S.Exists(s => s.Main)) { var s = k.S[0]; var o = s.A == k ? s.B : s.A; Out(s); gone++; GD.Print($"   {s.T.Kind} {s.Name} leads nowhere without it, left out"); Loose(o); } }
        // whether its two ends still hang together near by when it is gone
        static bool Around(St s) { var seen = new Dictionary<Kn, float> { [s.A] = 0 }; var work = new PriorityQueue<Kn, float>(); work.Enqueue(s.A, 0); while (work.TryDequeue(out var k, out float at)) { if (k == s.B) return true; if (at > 900) return false; foreach (var t in k.S) { if (t == s || t.T.OneWay) continue; var o = t.A == k ? t.B : t.A; float d = at + Along(t.P); if (seen.TryGetValue(o, out float was) && was <= d) continue; seen[o] = d; work.Enqueue(o, d); } } return false; }
    }

    /// <summary>Each landmark at its real spot, or as near to it as there is room, its front the way it really looks. The big ones first.</summary>
    void Marks()
    {
        int n = 0; foreach (var site in MarkSites().OrderByDescending(s => s.Def.W * s.Def.D).ToList())
        {
            var (m, look, def, at, angle, known) = site; if (_c.HasUnique(look)) continue; var best = default((Vector2 p, float a)); float least = 1e9f; string why = null; var edge = known ? null : _c.Net.Nearest(at, 400, out float es, x => x.T.Zonable); var to = edge == null ? Vector2.Zero : (edge.C.At(edge.C.Closest(at, out _)) - at).Normalized();
            for (int turn = 0; turn < 4; turn++)
            {
                float front = angle + turn * MathF.PI / 2, base0 = known ? turn == 0 ? 0 : 90 : (turn % 2 == 1 && Math.Abs(def.W - def.D) > 1 ? 60 : 0) + 30 - 30 * Curve2.Unit(front).Dot(to);
                for (float r = 0; r <= 160 && r + base0 < least; r += r < 48 ? 4 : 8) for (int k = 0, all = r == 0 ? 1 : r < 24 ? 12 : 24; k < all; k++) { var p = at + Curve2.Unit(k * MathF.Tau / all) * r; if (r + base0 >= least) break; if (_c.PlaceError(City.FreeQuad(p, front, def.W, def.D), look) is { } e) { if (r == 0 && turn == 0) why = e; continue; } least = r + base0; best = (p, front); }
            }
            if (least > 1e8f) { GD.Print($"BAD  no room for {def.Name} at {at.Round()}: {why}"); continue; } var b = _c.PlaceFree(look, 4, Lots.WealthOf(def.Dev), 7, best.p, best.a, def.W, def.D, true); if (b == null) { GD.Print($"BAD  {def.Name} was refused"); continue; } n++; if (look is Look.LmRunwayW or Look.LmRunwayE) _c.Enclose(b); // no street leads to a runway: closed ground with power of its own
            GD.Print($"   {def.Name} at {best.p.Round()}, {best.p.DistanceTo(at):0} m from its spot{(why == null ? "" : $" ({why})")}, front to {Compass(best.a)}{(known && MathF.Abs(Mathf.AngleDifference(best.a, angle)) > 0.1f ? ", which is not its real side" : "")}, ground {b.Y:0.0} m, street {(b.Edge == null ? "none" : b.Edge.Name)}");
        }
        Say($"{n} landmarks"); static string Compass(float a) => new[] { "east", "southeast", "south", "southwest", "west", "northwest", "north", "northeast" }[(int)MathF.Round(Mathf.PosMod(a, MathF.Tau) / (MathF.PI / 4)) % 8];
    }
}
