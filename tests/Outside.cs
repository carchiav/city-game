using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>
/// People on balconies, porches, terraces and in parks. --what table (how many by hour), geo (feet on the floor, nobody inside anything), pop (nobody
/// appears or vanishes in view), shots (pictures, with --out), cost (milliseconds with and without). Several with commas. Needs a window.
/// </summary>
public partial class Outside : Node3D
{
    Game _g; City _c; string _dir; int _bad; SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    public override async void _Ready() { try { await All(); } catch (Exception e) { GD.Print("BAD  stopped: " + e); } GetTree().Quit(); }
    void Say(bool ok, string s) { if (!ok) _bad++; GD.Print((ok ? "ok   " : "BAD  ") + s); }
    async Task Wait(int n) { for (int i = 0; i < n; i++) await Frame(); }

    static readonly Look[] Homes = { Look.CottageLow, Look.House, Look.Duplex, Look.Triplex, Look.Fourplex, Look.RowHouse, Look.LiveWork, Look.Mansion, Look.CottageCourt, Look.WalkUp, Look.GardenApartment, Look.CourtyardApartment, Look.ApartmentSlab, Look.ApartmentTower };
    static readonly Look[] Parks = { Look.SmallPark, Look.Playground, Look.Plaza, Look.DogPark, Look.CommunityGarden, Look.SportsCourts, Look.SkatePark, Look.LinearPark, Look.WaterfrontPark, Look.SportsField, Look.LargePark, Look.NatureReserve };
    const float X0 = 3400, Z0 = 3500, Pz = Z0 + 7 * 76 + 40; static float Shore => Pz + 630 + 12 + BuildingFactory.CivicSize(Look.WaterfrontPark).d * 8;
    /// <summary>Streets with every kind of home, small to big, and every kind of park behind them. Some lots are not quite straight.</summary>
    static City Make()
    {
        var c = City.Founded(Difficulty.Relaxed, 4); c.Name = "Outside"; c.CivicSize = BuildingFactory.CivicSize; c.NameMaker = Names.Make; c.Free = true; c.ChapterDay = 1; for (int i = 0; i < c.Hf.H.Length; i++) c.Hf.H[i] = i / W.HN * W.Size / (W.HN - 1f) > Shore ? -4 : 14; c.Prepare(); int k = 0, n = 0; for (int z = 0; z < 7; z++) SimTest.Road(c, RoadKind.Road, new Vector2(X0 - 20, Z0 + z * 76), new Vector2(X0 + 460, Z0 + z * 76));
        for (int z = 0; z < 7; z++) for (float x = X0; x < X0 + 440;)
            {
                var look = z < 3 ? Homes[k % 7] : z == 3 ? Homes[7 + k % 2] : z == 4 ? Homes[9 + k % 3] : z == 5 ? Homes[11 + k % 2] : Homes[12 + k % 2]; int stage = look == Look.ApartmentTower ? 6 + k % 3 : look == Look.ApartmentSlab ? 4 + k % 3 : 2 + k % 4; var (w0, w1, d0, d1) = Lots.SizeWish(look, stage); int w = w0 + k % (w1 - w0 + 1), d = Math.Min(d1, d0 + 1 + k % 2);
                var b = c.PlaceFree(look, stage, 1 + k % 3, 3 + k * 7, new Vector2(x + w * 4, Z0 + z * 76 + RoadType.Of(RoadKind.Road).Half + d * 4), -MathF.PI / 2, w, d, false); x += w * 8 + 1; k++; if (b == null) continue; b.State = BuildState.Active; b.Occupancy = 1; b.Powered = b.Watered = true; n++;
                if (k % 3 == 0) { var q = b.Ground.ToArray(); var mid = b.Center; for (int i = 0; i < 4; i++) q[i] = mid + (q[i] - mid) * (1 - 0.012f * (i + k % 4)); b.SetGround(q); }
            }
        float pz = Pz; for (int r = 0; r < 4; r++) SimTest.Road(c, RoadKind.Road, new Vector2(X0 - 220, pz + r * 210), new Vector2(X0 + 700, pz + r * 210)); SimTest.Road(c, RoadKind.Road, new Vector2(X0 - 220, Z0), new Vector2(X0 - 220, pz + 630)); SimTest.Road(c, RoadKind.Road, new Vector2(X0 - 220, Z0), new Vector2(X0 - 20, Z0)); for (int g = 0; g < 3; g++) if (SimTest.Civic(c, Look.GasPlant, new Vector2(X0 - 300, Z0 + 150 + g * 200)) is { } gp) { gp.State = BuildState.Active; gp.Progress = 1; }
        for (int r = 0; r < 4; r++) for (float x = X0 - 180; x < X0 + 640; x += 50) { var l = (k % 5) switch { 0 => Look.House, 1 => Look.WalkUp, 2 => Look.Triplex, 3 => Look.ApartmentSlab, _ => Look.RowHouse }; int st = 3 + k % 3; var (w0, w1, d0, d1) = Lots.SizeWish(l, st); var b = c.PlaceFree(l, st, 1 + k % 3, 5 + k * 7, new Vector2(x + 24, pz + r * 210 - RoadType.Of(RoadKind.Road).Half - 16), MathF.PI / 2, w1, 4, false); k++; if (b != null) { b.State = BuildState.Active; b.Occupancy = 1; n++; } } int p = 0; foreach (var l in Parks) { var b = SimTest.Civic(c, l, l == Look.WaterfrontPark ? new Vector2(X0 + 200, pz + 630 + 30) : new Vector2(X0 - 100 + p % 4 * 200, pz + p / 4 * 210 + 60)); if (b == null) GD.Print("  no place for " + l); else { b.State = BuildState.Active; b.Progress = 1; } p++; }
        c.Utilities(); GD.Print($"  {n} homes, {c.Buildings.Values.Count(b => b.Civic?.Group == "Parks")} parks"); return c;
    }

    async Task GoSee(Vector3 at, float dist, float pitch, float yaw)
    {
        var r = _g.Rig; r.Follow = r.Focus = at; r.Dist = dist; r.Pitch = pitch; r.Yaw = yaw; r.Jump(); await Wait(4); for (int i = 0; i < 1500 && (_g.Blds.Waiting > 0 || _g.Yards.Waiting > 0); i++) await Frame(); await Wait(70);
    }
    async Task SetTime(float hour, int weekday) { _g.HoldHour = hour; Life.HoldWeekday = weekday; _g.Life.Refill(); await Wait(3); }
    Vector3 Mid(float z, float y = 14) => new(X0 + 220, y, Z0 + z * 76 + 20);
    Building Of(Look l) => _c.Buildings.Values.First(b => b.Look == l);
    Vector3 At(Building b) => new(b.Center.X, b.Y, b.Center.Y);

    async Task All()
    {
        _dir = ShotRig.Arg("out"); if (_dir != "") System.IO.Directory.CreateDirectory(_dir); DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.NoFocus, true); DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1600, 900)); DisplayServer.WindowSetPosition(new Vector2I(-4000, 100));
        Game.TestCity = Make; _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); _c = _g.City; while (_c.Current is { } m) _c.Answer(m, 0); _g.Hud.Visible = false; GraphicsSettings.Apply(Enum.Parse<GfxPreset>(ShotRig.Arg("preset", "High")), GetViewport(), _g.Sky);
        foreach (string w in ShotRig.Arg("what", "table,geo,pop").Split(',')) switch (w) { case "table": await Table(); break; case "geo": await Geo(); break; case "pop": await Pop(); break; case "shots": await Shots(); break; case "cost": await Cost(); break; case "spots": await Spots(); break; case "park": await Park(); break; case "click": await Click(); break; }
        GD.Print(_bad == 0 ? "All good" : $"{_bad} BAD");
    }

    // ------------------------------------------------------------ how many, when

    async Task Table()
    {
        Life.HoldMost = 5000; int homes = 0, parks = 0; var rows = new List<string>(); var sums = new Dictionary<(int, bool), float[]>(); foreach (bool park in new[] { false, true })
        {
            _g.Rig.Follow = null; if (park) await GoSee(new Vector3(X0 + 200, 14, Pz + 240), 230, 0.7f, 0); else await GoSee(Mid(3), 170, 0.7f, 0); foreach (int wd in new[] { 2, 5 }) { var s = sums[(wd, park)] = new float[24]; for (int h = 0; h < 24; h++) { await SetTime(h + 0.5f, wd); s[h] = _g.Life.Idlers.Count(i => i.Home != park); if (park) parks = Math.Max(parks, (int)s[h]); else homes = Math.Max(homes, (int)s[h]); } }
        }
        Life.HoldMost = null; GD.Print($"  hour        " + string.Join("", Enumerable.Range(0, 24).Select(h => $"{h,4}"))); foreach (var ((wd, park), s) in sums) GD.Print($"  {(park ? "parks" : "homes")} {(wd == 5 ? "Sat" : "Wed")}   " + string.Join("", s.Select(x => $"{x,4:0}")));
        float[] a = sums[(2, false)], b = sums[(5, false)], q = sums[(2, true)], z = sums[(5, true)]; Say(a[2..5].Sum() + b[2..5].Sum() + q[1..5].Sum() + z[1..5].Sum() == 0, "nobody out in the small hours"); Say(a[17..20].Sum() > 4 * a[9..12].Sum(), "weekday evenings beat mornings at home"); Say(b[17..22].Sum() > a[17..22].Sum(), "more on Saturday evening than on Wednesday"); Say(z[11..18].Sum() > q[11..18].Sum(), "fuller parks on Saturday"); Say(q[21..24].Sum() < q[16] / 2 && q[15] > q[8], "parks fill in the day and empty after dark");
    }

    // ------------------------------------------------------------ feet on the floor, nobody inside anything

    /// <summary>The triangles of one bent building, by square metre.</summary>
    sealed class Model
    {
        public readonly Vector3[] V; public readonly int[] I; readonly Dictionary<(int, int), List<int>> _by = new(); readonly Transform3D _in;
        public Model(Building b) { _in = b.Xform().AffineInverse(); var a = BuildingView.Bent(b).SurfaceGetArrays(0); V = a[(int)Mesh.ArrayType.Vertex].AsVector3Array(); I = a[(int)Mesh.ArrayType.Index].AsInt32Array(); for (int i = 0; i + 2 < I.Length; i += 3) { Vector3 p = V[I[i]], q = V[I[i + 1]], r = V[I[i + 2]]; int x0 = (int)MathF.Floor(MathF.Min(p.X, MathF.Min(q.X, r.X))), x1 = (int)MathF.Floor(MathF.Max(p.X, MathF.Max(q.X, r.X))), z0 = (int)MathF.Floor(MathF.Min(p.Z, MathF.Min(q.Z, r.Z))), z1 = (int)MathF.Floor(MathF.Max(p.Z, MathF.Max(q.Z, r.Z))); for (int x = x0; x <= x1; x++) for (int z = z0; z <= z1; z++) { if (!_by.TryGetValue((x, z), out var l)) _by[(x, z)] = l = new(); l.Add(i); } } }
        /// <summary>Height of the nearest floor below the hips here, against the feet; and whether anything comes closer than r between lo and hi above the feet.</summary>
        public (float floor, bool hit) Test(Vector3 world, float r, float lo, float hi)
        {
            var p = _in * world; float floor = -99; bool hit = false; var seen = new HashSet<int>(); for (int x = (int)MathF.Floor(p.X - r); x <= (int)MathF.Floor(p.X + r); x++) for (int z = (int)MathF.Floor(p.Z - r); z <= (int)MathF.Floor(p.Z + r); z++) if (_by.TryGetValue((x, z), out var l)) foreach (int i in l)
                        {
                            if (!seen.Add(i)) continue; Vector3 a = V[I[i]], b = V[I[i + 1]], c = V[I[i + 2]]; float den = (b.Z - c.Z) * (a.X - c.X) + (c.X - b.X) * (a.Z - c.Z); if (MathF.Abs(den) > 1e-6f) { float u = ((b.Z - c.Z) * (p.X - c.X) + (c.X - b.X) * (p.Z - c.Z)) / den, v = ((c.Z - a.Z) * (p.X - c.X) + (a.X - c.X) * (p.Z - c.Z)) / den; if (u >= -1e-4f && v >= -1e-4f && u + v <= 1.0001f) { float y = u * a.Y + v * b.Y + (1 - u - v) * c.Y - p.Y; if (y < 0.35f && y > floor) floor = y; } }
                            if (hit || MathF.Max(a.Y, MathF.Max(b.Y, c.Y)) < p.Y + lo || MathF.Min(a.Y, MathF.Min(b.Y, c.Y)) > p.Y + hi) continue; int n = Math.Clamp((int)(Math.Max(a.DistanceTo(b), Math.Max(b.DistanceTo(c), c.DistanceTo(a))) / 0.06f), 1, 400); for (int j = 0; j <= n && !hit; j++) for (int k = 0; k <= n - j; k++) { var q = a + (b - a) * j / n + (c - a) * k / n; if (q.Y > p.Y + lo && q.Y < p.Y + hi && (q.X - p.X) * (q.X - p.X) + (q.Z - p.Z) * (q.Z - p.Z) < r * r) { hit = true; break; } }
                        } return (floor, hit);
        }
    }

    async Task Geo()
    {
        var models = new Dictionary<int, Model>(); var kinds = new Dictionary<string, (int n, int off, int hit)>(); int shown = 0; var near = new List<string>(); foreach (var (at, dist) in new[] { (Mid(1), 150f), (Mid(4.5f), 150f), (new Vector3(X0 + 60, 14, Z0 + 7 * 76 + 90), 190f), (new Vector3(X0 + 260, 14, Z0 + 7 * 76 + 300), 190f), (new Vector3(X0 + 60, 14, Z0 + 7 * 76 + 520), 190f), (new Vector3(X0 + 460, 14, Z0 + 7 * 76 + 520), 190f) })
        {
            await GoSee(at, dist, 0.8f, 0); foreach (var (h, wd) in new[] { (19.2f, 5), (15f, 5), (19.5f, 6) })
            {
                await SetTime(h, wd); if (h == 15f) await Wait(90); foreach (var p in _g.Life.Idlers.ToList())
                {
                    if (!models.TryGetValue(p.Of.Id, out var m)) models[p.Of.Id] = m = new Model(p.Of); var (floor, hit) = p.Seated ? m.Test(p.Pos - p.Dir * 0.02f, 0.10f, 0.66f, 1.4f) : m.Test(p.Pos, 0.2f, 0.32f, 1.75f); if (p.Seated) floor = m.Test(p.Pos + p.Dir * 0.42f, 0.1f, 0.6f, 1.3f).floor; string kind = p.Where + (p.Seated ? " seat" : p.Walks ? " walking" : ""); var (n, off, bad) = kinds.GetValueOrDefault(kind); bool wrong = MathF.Abs(floor) > 0.035f; kinds[kind] = (n + 1, off + (wrong ? 1 : 0), bad + (hit ? 1 : 0)); if ((wrong || hit) && shown++ < 25) GD.Print($"    {kind} at {p.Of.Look} {p.Of.Spec.Stage} seed {p.Of.Spec.Seed}: floor {floor:+0.00;-0.00}, {(hit ? "touches something" : "")} local {p.Of.Xform().AffineInverse() * p.Pos}");
                    foreach (var o in _g.Life.Idlers) if (o != p && o.Pos.DistanceSquaredTo(p.Pos) < 0.16f) near.Add($"{p.Where} {p.Of.Look}");
                }
            }
        }
        foreach (var (k, (n, off, hit)) in kinds.OrderBy(k => k.Key)) GD.Print($"  {k,-18} {n,4} looked at, {off} not on the floor, {hit} touch something"); Say(kinds.Values.Sum(v => v.off) == 0, "feet on the floor"); Say(kinds.Values.Sum(v => v.hit) == 0, "nobody inside a railing, wall or furniture"); Say(near.Count == 0, $"nobody inside somebody else ({near.Count}: {string.Join(", ", near.Distinct().Take(5))})");
    }

    /// <summary>What places each kind of building has.</summary>
    async Task Spots()
    {
        if (ShotRig.Arg("plan") is { Length: > 0 } one) { var q = Of(Enum.Parse<Look>(one)); await GoSee(At(q), 120, 0.8f, 0); var o = BuildingFactory.Outdoors(q.Shape); foreach (var a in o.Parties) GD.Print($"  {a.What} {a.Count}{(o.Posts[a.From].Seat ? " seats" : "")}{(a.Lit ? " lit" : "")} at {o.Posts[a.From].Pos.X:0} {o.Posts[a.From].Pos.Z:0}"); foreach (var w in o.Strolls) GD.Print($"  path {w.Pts[0].X:0} {w.Pts[0].Z:0} to {w.Pts[^1].X:0} {w.Pts[^1].Z:0}, {w.Pts.Length / 2} m{(w.Wide ? " wide" : "")}{(w.Loop ? " round" : "")}"); return; }
        foreach (float z in new[] { 0f, 1, 2, 3, 4, 5, 6, 9, 12 }) await GoSee(Mid(z), 120, 0.8f, 0); foreach (var g in _c.Buildings.Values.Where(b => b.IsHome || b.Civic?.Group == "Parks").GroupBy(b => b.Look)) GD.Print($"  {g.Key}: " + string.Join(" | ", g.Take(9).Select(b => BuildingFactory.Outdoors(b.Shape) is { } o ? $"{string.Join(",", o.Parties.GroupBy(p => p.What).Select(q => $"{q.Key} {q.Count()}/{q.Sum(p => p.Count)}"))} seats {o.Posts.Count(p => p.Seat)} paths {o.Strolls.Length} {o.Strolls.Sum(s => s.Pts.Length) / 2}m" : "none yet")));
    }

    // ------------------------------------------------------------ nobody appears or vanishes in view

    async Task Pop()
    {
        int came = 0, went = 0, bad = 0, most = 0; foreach (bool park in new[] { false, true })
        {
            if (park) await GoSee(new Vector3(X0 + 100, 14, Z0 + 7 * 76 + 90), 130, 0.45f, 0.4f); else await GoSee(Mid(4), 110, 0.4f, 0.3f); await SetTime(park ? 9 : 15, 5); await Wait(60); var cam = GetViewport().GetCamera3D(); var was = _g.Life.Idlers.ToDictionary(i => i, i => i.Shown); float h0 = park ? 9 : 15; for (int f = 0; f < 1100; f++)
            {
                _g.HoldHour = h0 + f * 0.008f; if (f % 400 > 200) { _g.Rig.Yaw += 0.004f; _g.Rig.Follow += new Vector3(0.05f, 0, 0); } await Frame(); bool Seen(Vector3 p) => cam.IsPositionInFrustum(p + Vector3.Up); var now = _g.Life.Idlers; most = Math.Max(most, now.Count);
                foreach (var i in now) if (!was.ContainsKey(i)) { came++; if (i.Shown > 0.2f && Seen(i.Pos)) bad++; } else if (Math.Abs(i.Shown - was[i]) > 0.3f && Seen(i.Pos)) bad++; foreach (var (i, s) in was) if (!now.Contains(i)) { went++; if (s > 0.2f && Seen(i.Pos)) bad++; } was = now.ToDictionary(i => i, i => i.Shown);
            }
        }
        Say(came > 10 && went > 5, $"{came} came out and {went} went in, at most {most} at once"); Say(bad == 0, $"{bad} appeared or vanished in view");
    }

    // ------------------------------------------------------------ clicking on somebody

    /// <summary>Clicks on people outside and reads their panel, then sends them in. Nobody the player knows may be in two places.</summary>
    async Task Click()
    {
        var life = _g.Life; var lines = new HashSet<string>(); int missed = 0, tried = 0; foreach (bool park in new[] { false, true })
        {
            if (park) await GoSee(At(Of(Look.SmallPark)), 45, 0.6f, 0.4f); else await GoSee(Mid(4.4f, 16), 48, 0.25f, 0.2f); await SetTime(18.4f, 5); await Wait(20); var cam = GetViewport().GetCamera3D(); foreach (var i in life.Idlers.Where(i => cam.IsPositionInFrustum(i.Pos + Vector3.Up) && i.Pos.DistanceTo(cam.GlobalPosition) < 90).Take(25).ToList())
            {
                var at = i.Pos + Vector3.Up * (i.Seated ? 0.7f : 1); var o = cam.GlobalPosition; tried++; if (life.PickAt(o, (at - o).Normalized(), 500) is not Idler hit) { missed++; continue; } life.Select(hit); lines.Add(System.Text.RegularExpressions.Regex.Replace(life.Doing(), ":.*", ""));
            }
        }
        Say(tried > 10 && missed == 0, $"{tried} people clicked, {missed} missed: {string.Join(", ", lines)}"); var who = life.Idlers.First(i => i.Home || !i.Walks); life.Select(who); _g.Hud.Visible = true; await GoSee(who.Pos + Vector3.Up, 9, 0.35f, YawTo(who.Dir) + 0.5f); if (_dir != "") await Shoot("clicked"); _g.Hud.Visible = false;
        var person = who.P; int twice = 0; ulong began = Time.GetTicksMsec(); for (int f = 0; Time.GetTicksMsec() - began < 14000; f++) { await Frame(); int n = life.Idlers.Count(i => i.P.Home == person.Home && i.P.Index == person.Index) + life.Walkers.Count(w => w.P.Home == person.Home && w.P.Index == person.Index) + life.Cars.Count(v => v.P != null && v.P.Home == person.Home && v.P.Index == person.Index); if (n > 1) twice++; if (f == 60) { _g.HoldHour = 3.2f; } }
        Say(twice == 0, $"somebody known is in one place only; now: {life.Doing()}"); Say(life.Who == person && life.Selected is not Idler, "they went in at night and are still selected"); life.Select(null);
    }

    // ------------------------------------------------------------ cost

    async Task Cost()
    {
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled); Engine.MaxFps = 0; RenderingServer.ViewportSetMeasureRenderTime(GetViewport().GetViewportRid(), true); foreach (var preset in new[] { GfxPreset.High, GfxPreset.Low })
        {
            GraphicsSettings.Apply(preset, GetViewport(), _g.Sky); foreach (bool park in new[] { false, true })
            {
                if (park) { var b = Of(Look.LargePark); await GoSee(At(b), 90, 0.4f, 0.5f); } else await GoSee(Mid(5.4f, 22), 95, 0.35f, 0.3f); await SetTime(park ? 15 : 19.3f, 5); await Wait(80); var ms = new double[2, 6]; var card = new double[2, 6]; int n = 0, drawn = 0; double choose = 0, worst = 0, move = 0, fill = 0; int frames = 0; for (int r = 0; r < 6; r++) foreach (int off in r % 2 == 0 ? new[] { 0, 1 } : new[] { 1, 0 })
                    {
                        _g.Life.NobodyOut = off == 1; if (off == 0) { Life.OutWorst = 0; _g.Life.Refill(); } await Wait(25); if (off == 0) fill = Math.Max(fill, Life.OutWorst); n = Math.Max(n, _g.Life.Idlers.Count); double gpu = 0; ulong t0 = Time.GetTicksUsec(); for (int k = 0; k < 70; k++) { await Frame(); gpu += RenderingServer.ViewportGetMeasuredRenderTimeGpu(GetViewport().GetViewportRid()); } card[off, r] = gpu / 70; ms[off, r] = (Time.GetTicksUsec() - t0) / 70000.0; if (off == 0) { drawn = _g.Life.Idlers.Count(i => GetViewport().GetCamera3D().IsPositionInFrustum(i.Pos)); }
                    }
                _g.Life.NobodyOut = false; await Wait(30); Life.OutChoose = Life.OutWorst = Life.OutMove = 0; ulong c0 = Time.GetTicksUsec(); for (frames = 0; Time.GetTicksUsec() - c0 < 3000000; frames++) await Frame(); choose = Life.OutChoose; move = Life.OutMove; worst = Life.OutWorst; double Med(int o, double[,] of = null) { var l = Enumerable.Range(0, 6).Select(r => (of ?? ms)[o, r]).OrderBy(x => x).ToArray(); return (l[2] + l[3]) / 2; } GD.Print($"  {preset,-6} {(park ? "big park" : "balconies")}: {Med(1):0.00} ms a picture without, {Med(0):0.00} with ({n} people, {drawn} in view), graphics card {Med(1, card):0.00} and {Med(0, card):0.00}; own work {(choose + move) / frames:0.000} ms a picture, {worst:0.00} in the one picture every half second that chooses, {fill:0.0} once when the camera arrives");
            }
        }
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Enabled); GraphicsSettings.Apply(GfxPreset.High, GetViewport(), _g.Sky);
    }

    // ------------------------------------------------------------ pictures

    async Task Shoot(string name) { await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(_dir, name + ".png")); }
    static float YawTo(Vector3 d) => MathF.Atan2(d.X, d.Z);
    /// <summary>Close to somebody of this kind, seen from where they look.</summary>
    async Task<bool> Close(string name, Func<Idler, bool> who, float dist, float pitch = 0.12f, float turn = 0.5f, float up = 1.1f)
    {
        var p = _g.Life.Idlers.Where(who).OrderByDescending(i => i.At.On.Count(o => o.Party == i.Party)).ThenBy(i => i.Pos.Y).FirstOrDefault(); if (p == null) { GD.Print($"  nobody for {name}"); return false; } GD.Print($"  {name}: {p.Where} {p.Anim} at {p.Of.Look} {p.Of.Spec.Stage} seed {p.Of.Spec.Seed}, {_g.Life.Idlers.Count} out"); var at = p.Pos + Vector3.Up * up; float yaw = YawTo(p.Dir); foreach (float f in ShotRig.Arg("turns", "1").Split(",").Select(float.Parse)) { await GoSee(at, dist, pitch, yaw + turn * f); await Shoot(name + (f == 1 ? "" : $" {f:0.#}")); } return true;
    }
    async Task Shots()
    {
        string only = ShotRig.Arg("only"); bool On(string s) => only == "" || only.Split('+').Contains(s);
        if (On("tower")) { await GoSee(Mid(6.1f, 30), 62, 0.12f, 3.5f); await SetTime(18.6f, 5); await Wait(30); await Shoot("towers evening"); await Close("balcony close", i => i.What == Haunt.Balcony && i.Of.Look == Look.ApartmentTower && i.Pos.Y > 18, 7.5f); await Close("balcony rail", i => i.Anim == PedAnim.Rail || i.Anim == PedAnim.RailLow, 5.5f, 0.1f, 0.9f); var (f, d, y, q) = (_g.Rig.Follow.Value, _g.Rig.Dist, _g.Rig.Yaw, _g.Rig.Pitch); await GoSee(Mid(6.1f, 30), 62, 0.12f, 3.5f); await SetTime(3, 5); await Wait(30); await Shoot("towers 3 at night"); }
        if (On("flats")) { await GoSee(Mid(5.3f, 17), 42, 0.2f, 3.4f); await SetTime(18.6f, 5); await Wait(30); await Shoot("flats evening"); await Close("flats balcony", i => i.What == Haunt.Balcony && i.Of.Look is Look.WalkUp or Look.GardenApartment, 8); await Close("roof", i => i.What == Haunt.Roof, 9, 0.3f); await Close("court", i => i.What == Haunt.Court, 8, 0.3f); }
        if (On("house")) { await GoSee(Mid(1.05f, 16), 38, 0.35f, 3.4f); await SetTime(18.4f, 5); await Wait(30); await Shoot("houses evening"); await Close("porch", i => i.What == Haunt.Porch, 7, 0.15f, 0.6f); await Close("patio", i => i.What == Haunt.Patio && !i.Seated, 8, 0.35f, 0.7f); await Close("patio seats", i => i.What == Haunt.Patio && i.Seated, 5, 0.25f, 0.7f, 0.8f); await GoSee(Mid(1.05f, 16), 38, 0.35f, 3.4f); await SetTime(3, 5); await Wait(30); await Shoot("houses 3 at night"); }
        if (On("park")) await Park();
    }
    async Task Park()
    {
        var b = Of(Look.LargePark); await GoSee(At(b), 75, 0.45f, 0.4f); await SetTime(12.5f, 5); await Wait(40); await Shoot("big park noon"); await Close("park friends", i => i.What == Haunt.Lawn && i.Anim == PedAnim.Talk, 7, 0.2f, 1.2f); await Close("park bench", i => i.Seated && i.Of.Look == Look.LargePark, 4.2f, 0.15f, 0.8f, 0.7f); await Close("park bench phone", i => i.Anim == PedAnim.SitPhone, 4.5f, 0.15f, 0.5f, 0.8f); await Close("park stroll", i => i.Walks, 8, 0.2f, 0.4f); await GoSee(At(b), 75, 0.45f, 0.4f); await SetTime(21.4f, 5); await Wait(30); await Shoot("big park after dark"); await SetTime(3, 5); await Wait(30); await Shoot("big park 3 at night");
        foreach (var l in new[] { Look.Playground, Look.Plaza, Look.SmallPark, Look.WaterfrontPark, Look.SportsField }) { var q = Of(l); await GoSee(At(q), l is Look.SportsField or Look.WaterfrontPark ? 80 : 42, 0.5f, 0.4f); await SetTime(15.5f, 5); await Wait(30); await Shoot(l + " afternoon"); }
    }
}