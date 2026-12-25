using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>Takes nice pictures of a saved city. --city file, --out folder, --shots "name:where:hour:distance:pitch:yaw;..." where = middle, tall, jam, knot or x,y; --hud 1 leaves the menus on, --both 1 saves each picture with and without them. A seventh part of a shot is a view: map, maptraffic, maptransit, junctions or a DataView. --speed 2 lets time run faster.</summary>
public partial class Postcards : Node3D
{
    Game _g; async Task Frame() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    public override async void _Ready() { try { await Run(); } catch (Exception e) { GD.Print("BAD  stopped: " + e); } GetTree().Quit(); }
    async Task Run()
    {
        DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.NoFocus, true); DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1920, 1080)); string dir = ShotRig.Arg("out"); System.IO.Directory.CreateDirectory(dir); string file = ShotRig.Arg("city"); Game.TestCity = () => { var q = SaveGame.Load(file); q.CivicSize = BuildingFactory.CivicSize; q.NameMaker = Names.Make; return q; };
        _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); Gfx.Set(GfxPreset.Ultra); var c = _g.City; while (c.Current is { } m) { c.Answer(m, 0); await Frame(); } _g.Hud.Visible = ShotRig.Arg("hud") == "1"; c.Speed = 1; var inv = System.Globalization.CultureInfo.InvariantCulture; GD.Print($"{c.Name}: {c.Population} people");
        var mid = c.Buildings.Values.Aggregate(Vector2.Zero, (a, b) => a + b.FrontMid) / Math.Max(1, c.Buildings.Count);
        foreach (var one in ShotRig.Arg("shots").Split(';'))
        {
            var p = one.Split(':'); float hour = float.Parse(p[2], inv); double day = Math.Floor(c.Day); for (int i = 0; i < 124; i++) { c.Day = day + i * 0.25; if (MathF.Abs(c.Hour - hour) < 0.3f) break; } double hold = c.Day; _g.HoldHour = hour; c.Paused = false; c.TrafficNow(); c.WarmUp(); for (int i = 0; i < 3; i++) await Frame();
            Vector2 at = p[1] switch
            {
                "middle" => mid,
                "tall" => c.Buildings.Values.OrderByDescending(b => b.Capacity).Take(8).Aggregate(Vector2.Zero, (a, b) => a + b.Center) / 8,
                "jam" => c.Net.Nodes.Values.Where(n => n.Legs.Count() >= 4).OrderByDescending(n => n.Legs.Sum(l => l.E.Queue[0] + l.E.Queue[1])).First().P,
                "knot" => c.Net.Nodes.Values.Where(n => n.Legs.Any(l => l.E.T.Kind == RoadKind.Ramp)).Select(n => n.P).OrderByDescending(q => c.Net.Nodes.Values.Count(n => n.P.DistanceTo(q) < 260 && n.Legs.Any(l => l.E.T.Kind == RoadKind.Ramp))).DefaultIfEmpty(mid).First(),
                _ => new Vector2(float.Parse(p[1].Split(',')[0], inv), float.Parse(p[1].Split(',')[1], inv)),
            };
            _g.Rig.Focus = new Vector3(at.X, c.Hf.Sample(at.X, at.Y), at.Y); _g.Rig.Dist = float.Parse(p[3], inv); _g.Rig.Pitch = float.Parse(p[4], inv); _g.Rig.Yaw = float.Parse(p[5], inv); _g.Rig.Jump();
            ulong t0 = Time.GetTicksUsec(); while (Time.GetTicksUsec() - t0 < 7_000_000 || _g.Blds.Waiting > 0 && Time.GetTicksUsec() - t0 < 20_000_000) { if (MathF.Abs(c.Hour - hour) > 0.8f) c.Day = hold; while (c.Current is { } m) c.Answer(m, 0); if (c.Paused) c.Paused = false; await Frame(); }
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); string view = p.Length > 6 ? p[6] : ""; async Task Snap(string end) { for (int i = 0; i < 4; i++) await Frame(); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(dir, p[0] + end + ".png")); }
            if (view.StartsWith("map")) { _g.Map.On = true; _g.Map.Traffic = view == "maptraffic"; _g.Map.Transit = view == "maptransit"; } else if (view == "junctions") _g.DevFull = c.Free = true; else if (view != "") _g.SetView(Enum.Parse<DataView>(view)); if (view != "") { t0 = Time.GetTicksUsec(); while (Time.GetTicksUsec() - t0 < 3_500_000) await Frame(); }
            if (ShotRig.Arg("both") == "1") { _g.Hud.Visible = true; for (int i = 0; i < 20; i++) await Frame(); await Snap(" with menus"); _g.Hud.Visible = false; await Snap(""); } else await Snap("");
            if (view.StartsWith("map")) _g.Map.On = false; else if (view == "junctions") _g.DevFull = c.Free = false; else if (view != "") _g.SetView(DataView.None); GD.Print($"{p[0]}: at {at.X:0},{at.Y:0}, {_g.Life.Cars.Count} cars, {_g.Life.Walkers.Count} people near by");
        }
    }
}