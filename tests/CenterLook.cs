using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>Pictures of the city center tool on a saved city (--city file, --out folder): its tooltip, a circle being made smaller, a ring being pulled wider with Ctrl, and the plots that wait afterwards.</summary>
public partial class CenterLook : Node3D
{
    Game _g; SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    public override async void _Ready() { try { await All(); } catch (Exception e) { GD.Print("BAD  stopped: " + e); } GD.Print("CENTER LOOK DONE"); GetTree().Quit(); }
    async Task Wait(double s) { for (double t = 0; t < s; t += GetProcessDeltaTime()) await Frame(); }
    async Task Shot(string n) { await Wait(0.5); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(ShotRig.Arg("out") + "/" + n + ".png"); }
    void Mouse(Vector2 p) { var at = GetViewport().GetCamera3D().UnprojectPosition(new Vector3(p.X, 2, p.Y)); GetViewport().WarpMouse(at); GetViewport().PushInput(new InputEventMouseMotion { Position = at, GlobalPosition = at }); }
    async Task All()
    {
        string file = ShotRig.Arg("city"); System.IO.Directory.CreateDirectory(ShotRig.Arg("out")); Game.TestCity = () => SaveGame.Load(file); _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); var c = _g.City; while (c.Current is { } m) c.Answer(m, 0); c.Paused = true; _g.HoldHour = 12; int i = c.Centers.FindIndex(m => m.Kind == CenterKind.Downtown); var a = c.Centers[i];
        _g.Rig.Focus = new Vector3(a.P.X, c.Hf.Sample(a.P.X, a.P.Y), a.P.Y); _g.Rig.Dist = 1900; _g.Rig.Pitch = 1.3f; _g.Rig.Yaw = 0; _g.Rig.Jump(); await Wait(2); _g.FindChildren("*", "Button", true, false).OfType<Button>().Where(x => x.IsVisibleInTree() && (x.Text == "Zones" || x.FindChildren("*", "Label", true, false).OfType<Label>().Any(l => l.Text == "Zones"))).FirstOrDefault()?.EmitSignal(BaseButton.SignalName.Pressed); await Wait(1);
        var b = _g.FindChildren("*", "Button", true, false).OfType<Button>().FirstOrDefault(x => x.Text.Trim() == "City center" && x.IsVisibleInTree()); if (b != null) { GD.Print($"tip: {b.TooltipText.Split((char)10).Length} lines, longest {b.TooltipText.Split((char)10).Max(x => x.Length)}"); GD.Print(b.TooltipText); var at = b.GetGlobalRect().GetCenter(); GetViewport().WarpMouse(at); for (int k = 0; k < 3; k++) { GetViewport().PushInput(new InputEventMouseMotion { Position = at + new Vector2(k, 0), GlobalPosition = at + new Vector2(k, 0), Relative = Vector2.Right }); await Frame(); } await Wait(1.6); await Shot("1 tip"); } else GD.Print("no button");
        _g.SetTool(_g.CenterT); _g.Hud.RefreshTool(); var t = _g.CenterT; t.Ctrl = false; t.Hover(a.P, false); t.Click(a.P, true); Mouse(a.P + new Vector2(a.R * 0.6f, 0)); await Shot("2 smaller"); t.Hover(a.P + new Vector2(a.R * 0.6f, 0), false); t.Click(a.P + new Vector2(a.R * 0.6f, 0), false); await Shot("3 waiting"); t.Ctrl = true; var q = a.P + new Vector2(a.R * 1.5f, 0); t.Hover(a.P, false); t.Click(a.P, true); Mouse(q); await Shot("4 ring"); t.Click(q, false);
    }
}