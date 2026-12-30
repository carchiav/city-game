using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>The line at the pointer while a road is drawn, with the real tool. --city file --out folder (with a window)</summary>
public partial class ForecastLook : Node3D
{
    Game _g; City _c; string _dir; int _bad; void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    async Task Wait(double secs) { ulong t = Time.GetTicksMsec(); while (Time.GetTicksMsec() - t < secs * 1000) { while (_c?.Current is { } m) _c.Answer(m, 0); await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); } }
    async Task Shot(string n) { await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SaveJpg(System.IO.Path.Combine(_dir, n + ".jpg"), 0.85f); GD.Print("picture " + n); }
    void See(Vector2 at, float dist) { _g.Rig.Focus = new Vector3(at.X, _c.Hf.Sample(at.X, at.Y), at.Y); _g.Rig.Dist = dist; _g.Rig.Pitch = 1.05f; _g.Rig.Yaw = 0.3f; _g.Rig.Jump(); } Vector2 On(Vector2 p, float y) => _g.Rig.Cam.UnprojectPosition(new Vector3(p.X, y, p.Y));
    public override async void _Ready() { try { await Run(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }
    async Task Run()
    {
        _dir = ShotRig.Arg("out"); System.IO.Directory.CreateDirectory(_dir); string file = ShotRig.Arg("city"); Game.TestCity = () => SaveGame.Load(file); Game.TestMouse = new Vector2(4, 4); _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); _c = _g.City; await Wait(1); _c.SetHour(17.5f); _g.HoldHour = 17.5f; _c.Paused = true; _c.Free = true; for (int i = 0; i < 3; i++) _c.TrafficNow(); await Wait(0.5);
        // A road worth drawing: from one junction to another, and somebody would gain by it.
        var nodes = _c.Net.Nodes.Values.Where(n => n.Legs.Length is 3 && n.Legs.All(l => !l.E.T.Fast) && n.Edges.Sum(e => e.TotalCars) > 900).OrderBy(n => n.Id).ToList(); RoadPlan best = null; Outlook says = null; foreach (var a in nodes) { foreach (var b in nodes) { float d = a.P.DistanceTo(b.P); if (b.Id <= a.Id || d is < 150 or > 420) continue; var p = _c.Planner.Plan(new List<Curve2> { Curve2.Line(a.P, b.P) }, RoadType.Of(RoadKind.Road), 0, 0); if (!p.Ok || p.Demolished > 3) continue; var o = _c.ForeseeNow(p); if (o?.Relief != null) { best = p; says = o; break; } } if (best != null) break; }
        Check("a road to draw", best != null); if (best == null) return; Vector2 from = best.At(0, out _), to = best.At(best.Length, out _); See((from + to) / 2, best.Length * 1.9f); await Wait(4); var t = _g.RoadT; t.Kind = RoadKind.Road; t.Mode = RoadMode.Straight; _g.SetTool(t); await Wait(0.3); string line = null; int asks = 0, net = _c.Net.Version; var real = t.Forecast; t.Forecast = p => { asks++; return line = real(p); };
        Game.TestMouse = On(from, best.HeightAt(0)); await Wait(0.3); t.Click(from, true); t.Click(from, false); Game.TestMouse = On(from.Lerp(to, 0.9f), best.HeightAt(best.Length)); await Wait(0.1); Check("nothing while the pointer has just moved", line == null, line); Game.TestMouse = On(to, best.HeightAt(best.Length)); await Wait(1.2); Check("the line is there once it rests", line != null && line.StartsWith("About"), $"\"{line}\", at once it was \"{says.Line}\""); await Shot("drawing");
        Check("nothing was built", _c.Net.Version == net); t.Exit(); _g.SetTool(null); Game.TestMouse = new Vector2(4, 4);

        // A dead end says nothing.
        See(from, 400); await Wait(1); _g.SetTool(t); line = "?"; Vector2 side = from; foreach (int k in Enumerable.Range(0, 16)) { var q = from + Curve2.Unit(k * MathF.PI / 8) * 90; if (_c.Net.Nearest(q, 30, out _) != null) continue; var p = _c.Planner.Plan(new List<Curve2> { Curve2.Line(from, q) }, RoadType.Of(RoadKind.Road), 0, 0); if (p.Ok && p.Cross.Count(x => !x.Over) < 2) { side = q; break; } }
        if (side == from) GD.Print("no room for a dead end here"); else { Game.TestMouse = On(from, _c.Hf.Sample(from.X, from.Y)); await Wait(0.2); t.Click(from, true); t.Click(from, false); Game.TestMouse = On(side, _c.Hf.Sample(side.X, side.Y)); await Wait(1.2); Check("nothing for a dead end", string.IsNullOrEmpty(line), line); t.Exit(); }
    }
}