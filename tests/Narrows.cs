using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>
/// Where a wide road goes on as a narrow one at an angle (Old Birch Drive, 4.5): is the asphalt whole from one road to the other, and does the walkway on each side go all the way around? Headless.
/// Without --city every pair of roads at several angles, to the left and to the right. --city file lists the joints of that kind in a saved city and checks them, --street name only those of one street.
/// </summary>
public partial class Narrows : Node
{
    int _bad, _soft, _all; void Bad(string s) { if (_bad++ < 40) GD.Print("BAD  " + s); }
    public override void _Ready() { try { All(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "NARROWS GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }

    void All()
    {
        if (ShotRig.Arg("city", "") is { Length: > 0 } file)
        {
            var c = SaveGame.Load(file); string street = ShotRig.Arg("street", "").Replace('_', ' '); foreach (var n in c.Net.Nodes.Values.Where(n => n.Legs.Length == 2 && n.Shape is JunctionShape.Taper or JunctionShape.Merge && (street == "" || n.Legs.Any(l => l.E.Name?.Contains(street, StringComparison.OrdinalIgnoreCase) == true))).ToList())
            {
                string name = $"({n.P.X:0}, {n.P.Y:0}) {string.Join(" to ", n.Legs.Select(l => $"{l.E.Name} {l.E.T.Kind}, cut {l.Cut:0.0}"))}, bend {Bend(n):0} degrees, {n.Shape}"; if (n.Soft || street != "") GD.Print($"   {name}{(n.Soft ? ", soft" : "")}"); Look(n, name);
            }
            GD.Print($"{c.Name}: {_all} joints of two different roads, {_soft} of them soft"); return;
        }
        var kinds = new[] { RoadKind.Street, RoadKind.Road, RoadKind.Road4, RoadKind.Avenue, RoadKind.Boulevard, RoadKind.Angled, RoadKind.OneWay, RoadKind.AngledOneWay, RoadKind.Highway1, RoadKind.Highway2 }; const int Side = 23;
        var sites = (from a in kinds from b in kinds where a != b from deg in new[] { 18f, 26, 35, 44, 53, 62 } from way in new[] { -1, 1 } select (a, b, deg: deg * way)).ToArray(); int built = 0;
        for (int from = 0; from < sites.Length; from += Side * Side)
        {
            var c = Checks.Flat(); var made = new List<(string name, Vector2 p)>(); for (int q = from; q < Math.Min(sites.Length, from + Side * Side); q++)
            {
                var (a, b, deg) = sites[q]; int cell = q - from; var p = new Vector2(560 + cell % Side * 300, 560 + cell / Side * 300); if (SimTest.Road(c, a, p - new Vector2(110, 0), p) && SimTest.Road(c, b, p, p + Curve2.Unit(deg * MathF.PI / 180) * 110)) made.Add(($"{a} into {b} at {deg:0} degrees", p));
            }
            foreach (var (name, p) in made) if (c.Net.NearestNode(p, 3) is { } n) { built++; Look(n, name); } else Bad($"{name}: no joint");
        }
        GD.Print($"{built} joints built, {_soft} of them soft"); if (_soft == 0) Bad("none of them was the kind this test is for");
    }
    static float Bend(RoadNode n) => 180 - Mathf.RadToDeg(Math.Min(n.Legs[0].Gap, n.Legs[1].Gap));

    void Look(RoadNode n, string name)
    {
        if (n.Legs.Length != 2) { Bad($"{name}: {n.Legs.Length} arms"); return; } _all++; var L = n.Legs; if (n.Shape == JunctionShape.Merge && Bend(n) < 90 && !L.Any(l => l.E.T.Merges)) { Bad($"{name}: laid like two roads that part"); return; } if (!n.Soft) return; _soft++;
        var m = new RoadBuf(); RoadMesher.Node(m, n); var road = new List<(Vector2 a, Vector2 b, Vector2 c)>(); var walk = new List<(Vector2 a, Vector2 b, Vector2 c)>(); var root = new Dictionary<Vector2I, Vector2I>();
        Vector2I Root(Vector2I k) { while (root.TryGetValue(k, out var up) && up != k) k = up; return k; } static Vector2I Key(Vector2 p) => new((int)MathF.Round(p.X * 100), (int)MathF.Round(p.Y * 100)); Vector2 At(int i) => new(m.P[i].X, m.P[i].Z);
        for (int i = 0; i + 2 < m.I.Count; i += 3)
        {
            int v = m.I[i]; float surf = m.Uv2[v].X; if (m.N[v].Y < 0.9f) continue; var t = (a: At(v), b: At(m.I[i + 1]), c: At(m.I[i + 2])); bool flat = MathF.Abs((t.b - t.a).Cross(t.c - t.a)) < 0.01f; /* no area: it covers nothing */ if (!flat && surf is RoadMesher.SAsphalt or RoadMesher.SPlain) road.Add(t); if (surf != RoadMesher.SWalk) continue; if (!flat) walk.Add(t);
            foreach (var k in new[] { Key(t.a), Key(t.b), Key(t.c) }) if (!root.ContainsKey(k)) root[k] = k; var r = Root(Key(t.a)); root[Root(Key(t.b))] = r; root[Root(Key(t.c))] = r;
        }
        static bool In((Vector2 a, Vector2 b, Vector2 c) t, Vector2 p) { float x = (t.b - t.a).Cross(p - t.a), y = (t.c - t.b).Cross(p - t.b), z = (t.a - t.c).Cross(p - t.c); const float E = 0.02f; return x >= -E && y >= -E && z >= -E || x <= E && y <= E && z <= E; }
        // Right across the end of each road, and in a strip that both have room for all the way over.
        int holes = 0; foreach (var l in L) for (float x = -l.E.T.Asphalt + 0.2f; x < l.E.T.Asphalt - 0.2f; x += 0.4f) if (!road.Any(t => In(t, l.Off(l.Cut - 0.1f, x)))) holes++; if (holes > 0) Bad($"{name}: {holes} holes in the asphalt where it joins the roads");
        var p0 = L[0].At(L[0].Cut); var p1 = L[1].At(L[1].Cut); var d0 = -L[0].Dir(L[0].Cut); var d1 = L[1].Dir(L[1].Cut); float far = p0.DistanceTo(p1) * 0.38f, half = Math.Min(L[0].E.T.Asphalt, L[1].E.T.Asphalt) - 1; holes = 0;
        for (int q = 1; q < 40; q++) { float t = q / 40f, u = 1 - t; var c0 = p0 + d0 * far; var c1 = p1 - d1 * far; var p = p0 * (u * u * u) + c0 * (3 * u * u * t) + c1 * (3 * u * t * t) + p1 * (t * t * t); var right = Curve2.RightOf(((c0 - p0) * (u * u) + (c1 - c0) * (2 * u * t) + (p1 - c1) * (t * t)).Normalized()); for (float x = -half; x <= half; x += 0.5f) if (!road.Any(z => In(z, p + right * x))) holes++; }
        if (holes > 0) Bad($"{name}: {holes} holes in the asphalt along the way");
        if (!L[0].E.T.HasWalk || !L[1].E.T.HasWalk) return; for (int i = 0; i < 2; i++)
        {
            var a = L[i]; var b = L[1 - i]; Vector2I? Piece(Vector2 p) { foreach (var t in walk) if (In(t, p)) return Root(Key(t.a)); return null; } var from = Piece(a.Off(a.Cut - 0.1f, (a.E.T.Asphalt + a.E.T.Half) * 0.5f)); var to = Piece(b.Off(b.Cut - 0.1f, -(b.E.T.Asphalt + b.E.T.Half) * 0.5f)); string side = a.Gap < MathF.PI ? "inside" : "outside";
            if (from == null || to == null) Bad($"{name}: the walkway on the {side} stops before the road"); else if (from != to) Bad($"{name}: the walkway on the {side} is in two pieces"); if (Piece(a.WalkCorner) == null) { float off = 1e9f; foreach (var t in walk) foreach (var (q, z) in new[] { (t.a, t.b), (t.b, t.c), (t.c, t.a) }) { float u = Math.Clamp((a.WalkCorner - q).Dot(z - q) / Math.Max(1e-6f, (z - q).LengthSquared()), 0, 1); off = Math.Min(off, a.WalkCorner.DistanceTo(q + (z - q) * u)); } Bad($"{name}: people on the {side} walk {off:0.00} m beside the walkway"); }
        }
    }
}
