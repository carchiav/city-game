using System;
using System.Linq;
using Godot;

namespace CityGame;

/// <summary>Lots that lie under the sidewalk of a bend in a saved city, before and after they are moved off it. --city file</summary>
public partial class Corners : Node3D
{
    public override void _Ready()
    {
        int bad = 0; try
        {
            var c = SaveGame.Load(ShotRig.Arg("city")); var was = c.CornerLots(); GD.Print($"{was.Count} lots reach over the sidewalk of a bend"); foreach (var (b, n) in was.Take(12)) GD.Print($"   {People.HouseNumber(b)} {b.Edge?.Name} {b.Look}{(b.Civic != null ? " (service)" : "")}{(b.Fixed ? " (by hand)" : "")} at ({b.Center.X:0},{b.Center.Y:0}), bend at ({n.P.X:0},{n.P.Y:0})");
            var at = was.ToDictionary(q => q.b, q => q.b.Center); int all = c.Buildings.Count; c.ClearCorners(); var now = c.CornerLots(); foreach (var (b, p) in at) if (b.Center.DistanceTo(p) > 0.2f && b.State != BuildState.Construction) GD.Print($"   {b.Look} {b.Edge?.Name} moved {b.Center.DistanceTo(p):0.0} m"); GD.Print($"{now.Count} left: {string.Join(", ", now.Take(8).Select(q => $"{q.b.Look} {q.b.Edge?.Name} at ({q.b.Center.X:0},{q.b.Center.Y:0})"))}");
            void Check(string n, bool ok, string how) { if (!ok) bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {how}"); } Check("the lots stand clear of the bends", now.Count <= was.Count / 3, $"{was.Count} to {now.Count}"); Check("no building is lost", c.Buildings.Count == all, $"{all} to {c.Buildings.Count}"); var hit = at.Keys.Where(b => c.Buildings.Values.Any(o => o != b && o.Center.DistanceTo(b.Center) < 120 && Poly.Penetration(o.Ground, b.Ground) > 0.5f)).ToList(); Check("nobody stands on somebody else's lot", hit.Count == 0, $"{hit.Count}");
        }
        catch (Exception e) { bad++; GD.Print("BAD  stopped: " + e); } GD.Print(bad == 0 ? "CORNERS GOOD" : $"{bad} PROBLEMS"); GetTree().Quit();
    }
}