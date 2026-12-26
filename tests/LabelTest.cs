using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>Names of neighborhoods in the Neighborhoods layer (request 175), with a window: --city file --out folder. High up a few quiet names, a full label only under the pointer and for the chosen one; closer by all labels. Pictures of each.</summary>
public partial class LabelTest : Node3D
{
    int _bad; Game _g; string _dir; void Must(bool ok, string what) { if (!ok) _bad++; GD.Print((ok ? "GOOD  " : "BAD  ") + what); }
    SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); async Task Wait(int n) { for (int i = 0; i < n; i++) await Frame(); }
    async Task Shot(string n) { await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(_dir, n + ".png")); }
    public override async void _Ready() { try { await All(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "LABELS GOOD" : $"FOUND {_bad} PROBLEMS"); GetTree().Quit(); }
    Vector3 Ground(Vector2 p) => new(p.X, Math.Max(_g.City.Hf.Sample(p.X, p.Y), 0), p.Y);
    async Task At(Vector2 p, float dist) { _g.Rig.Focus = Ground(p); _g.Rig.Dist = dist; _g.Rig.Pitch = 1.05f; _g.Rig.Yaw = 0; _g.Rig.Jump(); await Wait(12); }

    async Task All()
    {
        _dir = ProjectSettings.GlobalizePath(ShotRig.Arg("out", "user://labels")); System.IO.Directory.CreateDirectory(_dir); DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1600, 900));
        string file = ShotRig.Arg("city"); Game.TestCity = () => SaveGame.Load(file); Game.TestMouse = new Vector2(4, 4); _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); var c = _g.City; while (c.Current is { } m) c.Answer(m, 0); c.Paused = true; _g.HoldHour = 11; _g.SetView(DataView.Hoods);
        var named = c.Hoods.Where(h => h.Name != null && h.People + h.Jobs > 20).ToList(); var mid = Game.Centre(c); var town = new Vector2(mid.X, mid.Z); GD.Print($"{named.Count} neighborhoods with a name");
        int Seen() { var r = new Rect2(Vector2.Zero, _g.Ov.Size).Grow(-70); return named.Count(h => !_g.Rig.Cam.IsPositionBehind(_g.Spot(h)) && r.HasPoint(_g.Rig.Cam.UnprojectPosition(_g.Spot(h)))); }

        foreach (float d in new[] { 2000f, 3300, 5000 }) { await At(town, d); Must(_g.Ov.Names is > 0 and <= 14 && _g.Ov.Boxes <= 1, $"from {d:0} m: {_g.Ov.Names} quiet names and {_g.Ov.Boxes} boxes, {Seen()} neighborhoods in view"); await Shot($"wide {d:0}"); }

        // Away from the biggest ones: names that are not on the screen must not use up the places.
        int bare = 0, looked = 0; foreach (var h in named.OrderByDescending(h => h.Center.DistanceTo(town)).Take(12)) { await At(h.Center, 2000); if (Seen() < 4) continue; looked++; if (_g.Ov.Names == 0) { bare++; GD.Print($"   no name around {h.Name}, {Seen()} in view"); } } Must(looked > 0 && bare == 0, $"at the edge of town: names in {looked - bare} of {looked} views"); await Shot("edge");

        await At(town, 3300); var over = named.Where(h => c.HoodAtSpot(h.Center) == h).OrderBy(h => h.Center.DistanceTo(town)).Take(2).ToArray(); Must(over.Length == 2, "two neighborhoods to point at"); if (over.Length < 2) return;
        Game.TestMouse = _g.Rig.Cam.UnprojectPosition(Ground(over[0].Center)); await Wait(5); Must(_g.Ov.Boxes == 1, $"pointing at {over[0].Name}: {_g.Ov.Boxes} full label"); await Shot("pointer");
        _g.SelectHood(over[1]); await Wait(5); Must(_g.Ov.Boxes is 1 or 2 && _g.Ov.Names <= 14, $"{over[1].Name} chosen as well: {_g.Ov.Boxes} full labels"); await Shot("chosen"); Game.TestMouse = new Vector2(4, 4); await Wait(5); Must(_g.Ov.Boxes >= 1, "the chosen one keeps its label without the pointer"); _g.SelectHood(null);
        await At(town, 1200); Must(_g.Ov.Names == 0 && _g.Ov.Boxes > 1, $"closer by, 1200 m: {_g.Ov.Boxes} full labels"); await Shot("near");
    }
}