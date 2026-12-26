using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>The News window over a saved city: what is on the page, and whether it fits.  --city file [--city2 file] --out folder</summary>
public partial class Paper : Node
{
    int _bad; void Check(string n, bool ok, string d = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {d}"); }
    async Task Wait(double s) => await ToSignal(GetTree().CreateTimer(s, true, false, true), SceneTreeTimer.SignalName.Timeout);
    public override async void _Ready()
    {
        string dir = ShotRig.Arg("out"); int k = 0; foreach (string f in new[] { ShotRig.Arg("city"), ShotRig.Arg("city2") }.Where(x => x != ""))
        {
            var c = SaveGame.Load(f); Game.TestCity = () => c; var g = new Game(); AddChild(g); while (g.Life == null || g.Busy || g.City != c) await Wait(0.1); await Wait(1); c.Paused = false;
            for (int part = 0; part < 3; part++)
            {
                if (part == 1) { c.Free = false; var b = c.Buildings.Values.First(x => x.IsJob && x.State == BuildState.Active); c.Ignite(b); }
                if (part == 2) { foreach (var h in c.Hoods) for (int i = 0; i < h.Need.Length; i++) { h.Need[i] = 0; h.Seen[i] = 0; } c.Blazes.Clear(); c.Free = true; }
                var page = c.FrontPage(); foreach (var s in page) GD.Print($"   {s.Weight:0.00} [{s.Desk}] {s.Head} | {s.Text}"); Check("never more than five", page.Count <= City.PageStories, $"{page.Count}"); Check("one story a subject", page.Select(s => s.Desk).Distinct().Count() == page.Count);
                g.Hud.Show("news"); await Wait(1.2); if (dir != "") GetViewport().GetTexture().GetImage().SavePng($"{dir}/{k}{part}.png"); g.Hud.CloseWindow(); await Wait(0.2);
            }
            g.QueueFree(); await Wait(0.5); k++;
        }
        GD.Print(_bad == 0 ? "PAPER GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit();
    }
}
