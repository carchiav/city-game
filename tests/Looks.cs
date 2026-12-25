using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>What the look of the city costs, and where to look at it. --city file; --find 1 names places (also headless); otherwise --at "x,z:distance:pitch:yaw;..." --preset 0..3 --secs 3 --hour 13 prints the time the graphics card needs (median) and the time of a frame; --out folder also saves a picture of each.</summary>
public partial class Looks : Node3D
{
    Game _g; async Task Frame() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    public override async void _Ready() { try { if (ShotRig.Arg("find") == "1") Find(); else await Cost(); } catch (Exception e) { GD.Print("BAD  stopped: " + e); } GetTree().Quit(); }

    static City Load() { var q = SaveGame.Load(ShotRig.Arg("city")); q.CivicSize = BuildingFactory.CivicSize; q.NameMaker = Names.Make; return q; }

    void Find()
    {
        var c = Load(); GD.Print($"{c.Name}: {c.Population:N0} people, {c.Buildings.Count:N0} buildings, land {W.Size:0} m");
        void Top(string what, IEnumerable<Vector2> at, float cell = 200) { foreach (var g in at.GroupBy(p => ((int)(p.X / cell), (int)(p.Y / cell))).OrderByDescending(g => g.Count()).Take(5)) { var m = g.Aggregate(Vector2.Zero, (a, b) => a + b) / g.Count(); GD.Print($"{what}: {g.Count()} around {m.X:0},{m.Y:0}"); } }
        Top("free plots", c.Zones.CellsIn(new Rect2(0, 0, W.Size, W.Size)).Where(z => z.B == null && z.Zone is not (Zone.None or Zone.Civic)).Select(z => z.C));
        Top("houses", c.Buildings.Values.Where(b => b.IsHome && b.Homes <= 2).Select(b => b.Center)); Top("factories", c.Buildings.Values.Where(b => b.Dev is Dev.ID or Dev.IM).Select(b => b.Center)); Top("farms", c.Buildings.Values.Where(b => b.Dev == Dev.IR).Select(b => b.Center)); Top("offices", c.Buildings.Values.Where(b => b.Dev is Dev.CO2 or Dev.CO3).Select(b => b.Center));
        var tall = c.Buildings.Values.OrderByDescending(b => b.Capacity).Take(8).Aggregate(Vector2.Zero, (a, b) => a + b.Center) / 8; GD.Print($"tall: {tall.X:0},{tall.Y:0}");
        var iron = c.Trees.Chunks.SelectMany(l => l).Where(t => City.InPavement(t)).ToArray(); int laid = iron.Count(t => City.Grate(c.Trees, t, out _)); GD.Print($"trees in the pavement: {iron.Length}, with a grate {laid}"); foreach (var t in iron.OrderBy(t => new Vector2(t.X, t.Z).DistanceTo(tall)).Take(400).Where((_, i) => i % 100 == 0)) GD.Print($"  one at {t.X:0.0},{t.Z:0.0}");
        foreach (var g in c.Net.Edges.Values.Where(e => e.T.HasWalk && !e.T.IsPath && e.Length > 60).GroupBy(e => (e.T.Kind, e.Opt & RoadOpt.Verge))) { var e = g.OrderBy(x => x.C.At(x.Length / 2).DistanceTo(tall)).First(); var m = e.C.At(e.Length / 2); var d = e.C.Dir(e.Length / 2); GD.Print($"street {g.Key.Kind} {g.Key.Item2}: {g.Count()}, one at {m.X:0},{m.Y:0} towards {d.X:0.00},{d.Y:0.00}, divided {e.T.Divided}, {e.T.Asphalt} m of {e.T.Half} m, {e.Name}"); }
    }

    async Task Cost()
    {
        DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.NoFocus, true); DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1600, 900)); Game.TestCity = Load; string dir = ShotRig.Arg("out"); if (dir != "") System.IO.Directory.CreateDirectory(dir); var inv = System.Globalization.CultureInfo.InvariantCulture; float secs = float.Parse(ShotRig.Arg("secs", "3"), inv);
        _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); Gfx.Set((GfxPreset)int.Parse(ShotRig.Arg("preset", "3"))); var c = _g.City; while (c.Current is { } m) { c.Answer(m, 0); await Frame(); } _g.Hud.Visible = false; DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled); Engine.MaxFps = 0; var vp = GetViewport().GetViewportRid(); RenderingServer.ViewportSetMeasureRenderTime(vp, true);
        _g.HoldHour = float.Parse(ShotRig.Arg("hour", "13"), inv); c.Paused = true; int n = 0; foreach (var one in ShotRig.Arg("at").Split(';'))
        {
            var p = one.Split(':'); float x = float.Parse(p[0].Split(',')[0], inv), z = float.Parse(p[0].Split(',')[1], inv); _g.Rig.Focus = new Vector3(x, c.Hf.Sample(x, z), z); _g.Rig.Dist = float.Parse(p[1], inv); _g.Rig.Pitch = float.Parse(p[2], inv); _g.Rig.Yaw = float.Parse(p[3], inv); _g.Rig.Jump();
            ulong t0 = Time.GetTicksUsec(); while (Time.GetTicksUsec() - t0 < 2_500_000 || _g.Blds.Waiting > 0 && Time.GetTicksUsec() - t0 < 25_000_000) await Frame(); var gpu = new List<double>(); var ms = new List<double>(); t0 = Time.GetTicksUsec(); ulong last = t0; while (Time.GetTicksUsec() - t0 < secs * 1e6) { await Frame(); ulong now = Time.GetTicksUsec(); ms.Add((now - last) / 1000.0); last = now; gpu.Add(RenderingServer.ViewportGetMeasuredRenderTimeGpu(vp)); }
            gpu.Sort(); ms.Sort(); GD.Print($"{Gfx.Preset} {one}: graphics card {gpu[gpu.Count / 2]:0.00} ms (best tenth {gpu[gpu.Count / 10]:0.00}), a frame {ms[ms.Count / 2]:0.0} ms, {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame) / 1e6:0.0}M triangles, {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame)} draws"); if (dir != "") { await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(dir, $"{Gfx.Preset} {n++}.png")); }
        }
    }
}
