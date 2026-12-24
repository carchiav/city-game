using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>Looks at the place where driveways cross the pavement: straight, curved and sloped streets, every kind of verge, an avenue; by day and at night. Then takes a lot and a road away.</summary>
public partial class Crossings : Node3D
{
    int _bad; SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    public override async void _Ready() { try { await All(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "CROSSINGS GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }

    /// <summary>Every driveway of the city that opens onto its own street.</summary>
    public static IEnumerable<(Building b, RoadEdge e, float s, int side, Vector2 at)> Mouths(City c)
    {
        foreach (var b in c.Buildings.Values)
        {
            if (b.Edge == null || b.State == BuildState.Construction) continue; var (wf, wb) = b.Warp(); var x = b.Xform(); foreach (var w in BuildingFactory.Parking(b.Shape, wf, wb).Drives) { var p = x * w[0]; var q = new Vector2(p.X, p.Z); float s = b.Edge.C.Closest(q, out float d); if (d < b.Edge.T.Half + 9) yield return (b, b.Edge, s, (q - b.Edge.C.At(s)).Dot(b.Edge.C.Right(s)) >= 0 ? 1 : -1, q); }
        }
    }
    public static City Flat(string name) { var c = City.Founded(Difficulty.Relaxed, 4); c.Name = name; c.CivicSize = BuildingFactory.CivicSize; c.NameMaker = Names.Make; c.Free = true; c.ChapterDay = 1; for (int i = 0; i < c.Hf.H.Length; i++) c.Hf.H[i] = 14; return c; }
    /// <summary>Lots with driveways along both sides of a road.</summary>
    public static List<Building> Line(City c, RoadEdge e, (Look l, int w, int d, int st)[] looks, float from, int seed, bool level = false)
    {
        var put = new List<Building>(); foreach (int side in new[] { 1, -1 })
        {
            float s = from; foreach (var (l, w, d, st) in side > 0 ? looks : looks.Reverse())
            {
                float half = w * 4, mid = s + half; s += w * 8 + 3; if (mid + half > e.Length - 8) break; float push = 0; if (e.C.IsArc) { bool inside = MathF.Sign(e.C.Sweep) == side; float r = e.C.R + (inside ? -e.T.Half : e.T.Half); if (inside) push = r - MathF.Sqrt(Math.Max(1, r * r - half * half)); }
                var o = e.C.Right(mid) * side; var at = e.C.At(mid) + o * (e.T.Half + d * 4 + 0.05f + push); var b = c.PlaceFree(l, st, 2, seed++, at, MathF.Atan2(-o.Y, -o.X), w, d, level); if (b == null) continue; b.State = BuildState.Active; b.Occupancy = 0.5f; put.Add(b);
            }
        }
        return put;
    }

    async Task All()
    {
        string dir = ProjectSettings.GlobalizePath(ShotRig.Arg("out", "user://crossings")), only = ShotRig.Arg("only"); System.IO.Directory.CreateDirectory(dir); DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1600, 900)); const float X = 3960;
        var looks = new (Look l, int w, int d, int st)[] { (Look.House, 2, 4, 1), (Look.Fourplex, 3, 5, 3), (Look.WalkUp, 4, 6, 3), (Look.OfficeSmall, 3, 5, 2), (Look.StripMall, 7, 5, 3) };
        var rows = new (string name, RoadKind kind, RoadOpt opt)[] { ("straight", RoadKind.Road, 0), ("curve", RoadKind.Street, 0), ("slope", RoadKind.Road, RoadOpt.Paved), ("grass", RoadKind.Street, RoadOpt.Grass), ("shrubs", RoadKind.Street, RoadOpt.Verge), ("paved", RoadKind.Street, RoadOpt.Paved), ("avenue", RoadKind.Avenue, 0), ("road4", RoadKind.Road4, RoadOpt.Grass) }; var put = new Dictionary<string, List<Building>>();
        Game.TestCity = () =>
        {
            var c = Flat("Crossings"); float zs = 3300 + 2 * 200; for (int z = 0; z < W.HN; z++) for (int x = 0; x < W.HN; x++) { float w = Math.Clamp((100 - MathF.Abs(z * 4 - zs)) / 30, 0, 1); if (w > 0) c.Hf.H[z * W.HN + x] += w * Math.Clamp((x * 4 - X) * 0.075f, 0, 22); }
            c.Prepare(); for (int i = 0; i < rows.Length; i++)
            {
                var (name, kind, opt) = rows[i]; var a = new Vector2(X, 3300 + i * 200); if (name == "curve") { var pl = c.Planner.Plan(new List<Curve2> { Curve2.ArcFrom(a + new Vector2(0, 40), Curve2.Unit(-0.95f), 105, 1.95f) }, RoadType.Of(kind), 0, 0); if (pl.Ok) c.BuildRoad(pl); else GD.Print("     curve: " + pl.Error); } else SimTest.Road(c, kind, a, a + new Vector2(270, 0));
                var e = c.Net.EdgesIn(new Rect2(a - Vector2.One * 60, new Vector2(390, 120))).OrderByDescending(q => q.Length).First(); if (opt != 0) { c.Net.SetOpt(e, opt); c.Net.Commit(); } put[name] = Line(c, e, looks, 14, 5 + i * 10, name == "slope");
            }
            c.FinishAll(); c.StepDay(); return c;
        };
        var g = new Game(); AddChild(g); if (ShotRig.Arg("preset") != "") Gfx.Set((GfxPreset)int.Parse(ShotRig.Arg("preset"))); GD.Print($"     graphics: {Gfx.Preset}"); while (g.Life == null || g.Busy) await Frame(); var c = g.City; while (c.Current is { } m) c.Answer(m, 0); g.Hud.Visible = false; g.HoldHour = 13; g.Life.Empty = true; c.Speed = 0; for (int i = 0; i < 60; i++) await Frame();
        var cam = new Camera3D { Fov = 50, Far = 9000, Near = 0.3f }; AddChild(cam); cam.MakeCurrent(); async Task See(string n, Vector3 from, Vector3 to, List<Image> sheet = null) { g.Rig.Focus = to; g.Rig.Dist = 60; g.Rig.Jump(); cam.GlobalPosition = from; cam.LookAt(to, Vector3.Up); cam.MakeCurrent(); for (int i = 0; i < 9; i++) await Frame(); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); var img = GetViewport().GetTexture().GetImage(); img.SavePng(System.IO.Path.Combine(dir, n + ".png")); if (sheet != null) { img.Resize(800, 450); sheet.Add(img); } }
        void Sheet(string n, List<Image> l) { if (l.Count == 0) return; int rowsOf = (l.Count + 1) / 2; var big = Image.CreateEmpty(1600, 450 * rowsOf, false, Image.Format.Rgb8); for (int i = 0; i < l.Count; i++) { l[i].Convert(Image.Format.Rgb8); big.BlitRect(l[i], new Rect2I(0, 0, 800, 450), new Vector2I(i % 2 * 800, i / 2 * 450)); } big.SavePng(System.IO.Path.Combine(dir, "sheet " + n + ".png")); }
        while (g.Yards.Waiting > 0) await Frame(); double t0 = Time.GetTicksMsec(); while (Time.GetTicksMsec() - t0 < 2500) await Frame(); var mouths = Mouths(c).ToList(); GD.Print($"     {c.Buildings.Count} lots, {mouths.Count} driveways");
        foreach (var (name, kind, opt) in rows)
        {
            if (only != "" && !only.Split(',').Contains(name)) continue; var sheet = new List<Image>(); var set = put[name]; int k = 0; foreach (var b in set)
            {
                var own = mouths.Where(q => q.b == b).ToArray(); if (own.Length == 0) { GD.Print($"     {name} {b.Look}: no driveway"); continue; } if (k++ is not (1 or 2 or 4 or 5 or 8)) continue; var (_, e, s, side, _) = own[0]; Vector3 At(float ds, float lat, float up) { var q = e.C.Offset(s + ds, side * lat); return new Vector3(q.X, e.HeightAt(s + ds) + up, q.Y); }
                var to = At(0, e.T.Asphalt + 1.2f, 0.2f); bool low = k % 2 == 0; await See($"{name} {b.Look} {(low ? "low" : "high")}", low ? At(-7, -Math.Min(e.T.Asphalt * 0.3f, 3), 1.7f) : At(-4, -7, 21), to, sheet); if (k == 3) await See($"{name} {b.Look} low", At(5.5f, e.T.Asphalt - 3.2f, 1.6f), to, sheet);
            }
            Sheet(name, sheet);
        }
        // Night.
        g.HoldHour = 22; for (int i = 0; i < 60; i++) await Frame(); { var sheet = new List<Image>(); foreach (string name in new[] { "straight", "grass", "avenue", "slope" }) { if (only != "" && !only.Split(',').Contains(name)) continue; foreach (var b in new[] { put[name][2], put[name][^1] }) { var own = mouths.Where(q => q.b == b).ToArray(); if (own.Length == 0) continue; var (_, e, s, side, _) = own[0]; Vector3 At(float ds, float lat, float up) { var q = e.C.Offset(s + ds, side * lat); return new Vector3(q.X, e.HeightAt(s + ds) + up, q.Y); } await See($"night {name} {b.Look}", At(-9, -2, b == put[name][2] ? 2.2f : 19), At(0, e.T.Asphalt + 1.2f, 0.2f), sheet); } } Sheet("night", sheet); }
        g.HoldHour = 13; for (int i = 0; i < 60; i++) await Frame();

        // What the patches measure: on the kerb line, on the walk, facing up, nothing below the pavement.
        var tris = Patches(g.Yards); int down = 0, under = 0, bare = 0; int blind = 0, seen = 0; string where = ""; float worst = 0, least = 9; foreach (var (a, b2, d) in tris) { var nn = (d - a).Cross(b2 - a); if (nn.LengthSquared() > 1e-8f && nn.Normalized().Y < -0.02f) down++; }
        var bareAt = new HashSet<string>(); foreach (var group in mouths.GroupBy(q => q.e))
        {
            var e = group.Key; var buf = new RoadBuf(); RoadMesher.Edge(buf, e, RoadMesher.EdgeFlags(e)); var pave = new List<(Vector3, Vector3, Vector3)>(); for (int i = 0; i + 2 < buf.I.Count; i += 3) pave.Add((buf.P[buf.I[i]], buf.P[buf.I[i + 1]], buf.P[buf.I[i + 2]]));
            foreach (var (b, _, s, side, _) in group) for (float lat = e.T.Asphalt - 0.3f; lat < e.T.Half; lat += 0.3f) foreach (float ds in new[] { -1.1f, 0, 1.1f }) { var q = e.C.Offset(s + ds, side * lat); float top = Top(tris, q); if (float.IsNaN(top)) { bare++; bareAt.Add($"{put.First(x => x.Value.Contains(b)).Key} {b.Look} {b.Spec.Seed}"); continue; } float over = top - Top(pave, q); if (float.IsNaN(over)) { blind++; continue; } seen++; if (over > worst) { worst = over; where = $"{put.First(x => x.Value.Contains(b)).Key} {b.Look}, {lat - e.T.Asphalt:0.0} m from the curb"; } if (over < 0.004f) under++; least = Math.Min(least, over); }
        }
        Check("every driveway has its patch over the pavement", bare == 0, $"{bare} points without, {tris.Count} triangles; {string.Join(", ", bareAt.Take(6))}"); Check("patches lie on top of the pavement", under == 0 && blind == 0 && seen > 100, $"{under} of {seen} points below, {blind} without pavement under them, {least:0.000} to {worst:0.000} m above ({where})"); Check("patches face up", down == 0, $"{down} of {tris.Count} upside down");
        // Without the lot, and without the road.
        {
            var b = put["straight"][2]; var (_, e, s, side, _) = mouths.First(q => q.b == b); var spot = e.C.Offset(s, side * (e.T.Asphalt + 0.6f)); bool was = !float.IsNaN(Top(Patches(g.Yards), spot)); c.Bulldoze(b); await Settle(); Check("a demolished lot takes its patch along", was && float.IsNaN(Top(Patches(g.Yards), spot)), $"was there: {was}"); await See("gone lot", new Vector3(spot.X - 7, 15.8f, e.C.At(s).Y - side * 2), new Vector3(spot.X, 14.2f, spot.Y));
            c.Undo(); await Settle(); Check("undo brings it back", !float.IsNaN(Top(Patches(g.Yards), spot)));
            var b2 = put["paved"][2]; var (_, e2, s2, side2, _) = mouths.First(q => q.b == b2); var spot2 = e2.C.Offset(s2, side2 * (e2.T.Asphalt + 0.6f)); was = !float.IsNaN(Top(Patches(g.Yards), spot2)); c.Bulldoze(e2); await Settle(); Check("a removed road leaves no patches", was && float.IsNaN(Top(Patches(g.Yards), spot2)), $"was there: {was}"); await See("gone road", new Vector3(spot2.X - 9, 24, spot2.Y - side2 * 14), new Vector3(spot2.X, 14.2f, spot2.Y));
        }
        async Task Settle() { double t = Time.GetTicksMsec(); while (g.Yards.Waiting > 0 || Time.GetTicksMsec() - t < 900) await Frame(); }
    }
    /// <summary>All triangles of the patches near the ground.</summary>
    static List<(Vector3 a, Vector3 b, Vector3 c)> Patches(Node yards)
    {
        var l = new List<(Vector3, Vector3, Vector3)>(); foreach (var n in yards.GetChildren()) if (n is MeshInstance3D m && !m.IsQueuedForDeletion() && m.Mesh is ArrayMesh am && am.GetSurfaceCount() > 0 && am.SurfaceGetMaterial(0) is ShaderMaterial sm && sm.Shader.ResourcePath.EndsWith("road.gdshader")) { var arr = am.SurfaceGetArrays(0); var v = (Vector3[])arr[(int)Mesh.ArrayType.Vertex]; var ix = (int[])arr[(int)Mesh.ArrayType.Index]; for (int i = 0; i + 2 < ix.Length; i += 3) l.Add((v[ix[i]] + m.Position, v[ix[i + 1]] + m.Position, v[ix[i + 2]] + m.Position)); } return l;
    }
    /// <summary>Height of the highest patch over a point, NaN where there is none.</summary>
    static float Top(List<(Vector3 a, Vector3 b, Vector3 c)> tris, Vector2 q)
    {
        float top = float.NaN; foreach (var (a, b, c) in tris) { if (Math.Min(a.X, Math.Min(b.X, c.X)) > q.X || Math.Max(a.X, Math.Max(b.X, c.X)) < q.X || Math.Min(a.Z, Math.Min(b.Z, c.Z)) > q.Y || Math.Max(a.Z, Math.Max(b.Z, c.Z)) < q.Y) continue; float d = (b.Z - c.Z) * (a.X - c.X) + (c.X - b.X) * (a.Z - c.Z); if (MathF.Abs(d) < 1e-7f) continue; float u = ((b.Z - c.Z) * (q.X - c.X) + (c.X - b.X) * (q.Y - c.Z)) / d, v = ((c.Z - a.Z) * (q.X - c.X) + (a.X - c.X) * (q.Y - c.Z)) / d; if (u < -1e-4f || v < -1e-4f || u + v > 1.0001f) continue; float y = a.Y * u + b.Y * v + c.Y * (1 - u - v); if (float.IsNaN(top) || y > top) top = y; } return top;
    }
}
