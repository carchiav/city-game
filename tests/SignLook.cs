using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>With a window: puts signs over streets of a saved city with the real tool and takes pictures from the street. --city file --out folder --looks SgEncinitas,... --hours 14,21 --back 1 (also from the other side) --ghost 1 (before the click) --tray 1 (the menu) --dist 26.</summary>
public partial class SignLook : Node3D
{
	Game _g; City _c; string _dir; SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); async Task Wait(double s) { double t = 0; while (t < s) { await Frame(); t += Math.Min(0.1, GetProcessDeltaTime()); } }
	async Task Shot(string name) { await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SaveJpg(System.IO.Path.Combine(_dir, name + ".jpg"), 0.88f); }
	public override async void _Ready() { try { await All(); } catch (Exception e) { GD.Print("BAD  stopped: " + e); } GetTree().Quit(); }
	async Task All()
	{
		_dir = ShotRig.Arg("out"); System.IO.Directory.CreateDirectory(_dir); DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1500, 900)); string file = ShotRig.Arg("city"); Game.TestCity = () => SaveGame.Load(file); _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); _c = _g.City; while (_c.Current is { } q) _c.Answer(q, 0); _c.Free = true; _c.Speed = 1; Gfx.Set((GfxPreset)int.Parse(ShotRig.Arg("preset", "3"))); for (int i = 0; i < 20; i++) await Frame();
		var used = new System.Collections.Generic.HashSet<int>(); float dist = float.Parse(ShotRig.Arg("dist", "27")); bool tray = false; foreach (string w in ShotRig.Arg("looks", "SgEncinitas").Split(','))
		{
			var look = Enum.Parse<Look>(w); bool mid = Special.Of(look).Median; var best = _c.Net.Edges.Values.Where(e => !used.Contains(e.Id) && RoadNetwork.Fits(e.T, look) && !e.C.IsArc && e.Length > 80 && (mid || e.T.Kind is RoadKind.Road4 or RoadKind.Road or RoadKind.Avenue)).OrderByDescending(e => { var p = e.C.At(e.Length / 2); return _c.Buildings.Values.Count(b => b.Center.DistanceSquaredTo(p) < 4900 && b.Civic == null) - (e.T.Kind == RoadKind.Road4 ? 0 : 3) + (look == Look.SgOwn ? 0 : 0); }).Take(1).FirstOrDefault(); if (best == null) { GD.Print($"BAD  no street for {look}"); continue; } used.Add(best.Id);
			_g.HoldHour = 14; _c.SetHour(14); float s = best.Length / 2; var at = best.C.At(s); var d = best.C.Dir(s); float yaw = MathF.Atan2(-d.X, -d.Y); void Look3(float far, float pitch, float turn, float up) { _g.Rig.Focus = new Vector3(at.X, best.HeightAt(s) + up, at.Y); _g.Rig.Dist = far; _g.Rig.Pitch = pitch; _g.Rig.Yaw = yaw + turn; _g.Rig.Jump(); }
			if (ShotRig.Arg("tray") == "1" && !tray) { tray = true; Look3(120, 0.6f, 0.4f, 0); _g.Hud.OpenGroup("Unique"); _g.Hud.UniqueTab(Special.Signs); await Wait(1.5); await Shot("tray"); } _g.AssetT.Take(look); _g.SetTool(_g.AssetT); _g.Hud.Visible = false; if (ShotRig.Arg("ghost") == "1") { Look3(70, 0.35f, 0.25f, 3); await Wait(0.8); _g.AssetT.Hover(at, false); await Frame(); await Frame(); await Shot($"{look} ghost"); }
			_g.AssetT.Hover(at, false); _g.AssetT.Click(at, true); _g.AssetT.Click(at, false); _g.SetTool(null); GD.Print($"{(_c.HasUnique(look) || Special.Of(look).Many ? "ok  " : "BAD ")} {look} over {best.Name}, {best.T.Kind}, {at.X:0},{at.Y:0}: {string.Join(" ", best.Signs.Select(x => $"{x.Look} {x.S:0.0} {x.Words}"))}");
			foreach (string h in ShotRig.Arg("hours", "14").Split(',')) { float hour = float.Parse(h); _g.HoldHour = hour; _c.SetHour(hour); foreach (int side in ShotRig.Arg("back") == "1" ? new[] { 0, 1 } : new[] { 0 }) { Look3(dist, float.Parse(ShotRig.Arg("pitch", "0.05")), side * MathF.PI + float.Parse(ShotRig.Arg("turn", "0.12")), float.Parse(ShotRig.Arg("up", "4.4"))); await Wait(2.4); await Shot($"{look} {h}{(side == 1 ? " back" : "")}"); } }
		}
		GD.Print("[signlook] done");
	}
}
