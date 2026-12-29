using System; using System.Linq; using System.Threading.Tasks; using Godot;

namespace CityGame;

/// <summary>Pictures of the lanes the city joins by itself where a wide road goes on as a narrow one, with the tool for lane connections and as arrows on the road, as up to 7.1 and now. Needs a window. --out folder, --road BoulevardWide --cross Road4 --on Street, --turnlane 1</summary>
public partial class LaneLook : Node3D
{
    SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    async Task Wait(double s) { double t = 0; while (t < s) { await Frame(); t += Math.Min(0.1, GetProcessDeltaTime()); } }
    public override async void _Ready() { try { await All(); } catch (Exception e) { GD.Print("BAD  stopped: " + e); } GetTree().Quit(); }
    async Task All()
    {
        string dir = ShotRig.Arg("out"); System.IO.Directory.CreateDirectory(dir); DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1600, 900)); RoadKind Kind(string k, string d) => Enum.Parse<RoadKind>(ShotRig.Arg(k, d)); var p = new Vector2(3000, 3200);
        Game.TestCity = () =>
        {
            var c = City.Founded(Difficulty.Relaxed, 4); c.Name = "Lanes"; c.CivicSize = BuildingFactory.CivicSize; c.NameMaker = Names.Make; c.Free = true; c.ChapterDay = 1; for (int i = 0; i < c.Hf.H.Length; i++) c.Hf.H[i] = 14; c.Prepare(); SimTest.Road(c, Kind("road", "BoulevardWide"), p - new Vector2(240, 0), p); SimTest.Road(c, Kind("on", "Street"), p, p + new Vector2(200, 0)); SimTest.Road(c, Kind("cross", "Road4"), p - new Vector2(0, 160), p); SimTest.Road(c, Kind("cross", "Road4"), p, p + new Vector2(0, 160)); return c;
        };
        var g = new Game(); AddChild(g); while (g.Life == null || g.Busy) await Frame(); var c = g.City; while (c.Current is { } m) c.Answer(m, 0); c.Paused = true; g.Hud.Visible = false; g.HoldHour = 13; Gfx.Set((GfxPreset)3); RoadNode N() => c.Net.NearestNode(p, 12, x => x.Legs.Length > 2);
        foreach (int now in new[] { 0, 1 })
        {
            LaneRules.Narrow = now; c.Net.SetControl(N(), 1 + (int)NodeControl.Signals); c.Net.Commit(); if (ShotRig.Arg("turnlane") == "1") c.SetPockets(N(), true); c.ClearLinks(N()); c.Net.SetControl(N(), 1 + (int)NodeControl.Signals); c.Net.Commit(); var n = N(); string word = now == 0 ? "before" : "now";
            g.Rig.Focus = new Vector3(n.P.X - 8, n.Y, n.P.Y); g.Rig.Dist = 70; g.Rig.Pitch = 1.35f; g.Rig.Yaw = 0; g.Rig.Jump(); g.SetTool(null); await Wait(2.5); await Shot(word + " arrows");
            g.SetTool(g.RoadT); g.RoadT.Mode = RoadMode.Junction; g.RoadT.Control = RoadTool.ByHand; var at = g.Rig.Cam.UnprojectPosition(new Vector3(n.P.X, n.Y, n.P.Y)); Game.TestMouse = at; var win = GetWindow().GetFinalTransform() * at; for (int i = 0; i < 4; i++) { Input.ParseInputEvent(new InputEventMouseMotion { Position = win + new Vector2(i, 0), GlobalPosition = win + new Vector2(i, 0) }); await Frame(); } await Wait(0.6); await Shot(word + " tool");
            for (int i = 0; i < n.Legs.Length; i++) if (n.Legs[i].CanArrive) GD.Print($"{word}: {n.Legs[i].E.T.Kind}: {string.Join(" ", LaneRules.Of(n, i).Select(k => $"{k.Lane}>{n.Legs.First(x => x.E.Id == k.To).E.T.Kind}.{k.Into}"))}");
        }
        async Task Shot(string n) { await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(dir, n + ".png")); }
    }
}