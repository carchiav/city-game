using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>The map of abandoned buildings (EmptyView.cs). Gives up a block and some single buildings, then looks: nothing over the city in the normal view, numbers and red ground on the map. With a window: --city file --out folder.</summary>
public partial class EmptyMapTest : Node3D
{
    int _bad; Game _g; City _c; SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    void Check(string n, bool ok, string more = "") { if (!ok) _bad++; GD.Print($"{(ok ? "ok  " : "BAD ")} {n}   {more}"); }
    public override async void _Ready() { try { await Run(); } catch (Exception e) { _bad++; GD.Print("BAD  stopped: " + e); } GD.Print(_bad == 0 ? "EMPTY MAP GOOD" : $"{_bad} PROBLEMS"); GetTree().Quit(); }
    async Task Wait(int n) { for (int i = 0; i < n; i++) { while (_c.Current is { } m) _c.Answer(m, 0); await Frame(); } }
    void Shot(string name) { string dir = ShotRig.Arg("out", ""); if (dir == "") return; System.IO.Directory.CreateDirectory(dir); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(dir, name + ".png")); }
    async Task Run()
    {
        string file = ShotRig.Arg("city"); Game.TestCity = () => SaveGame.Load(file); _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); _c = _g.City; _c.Paused = true; for (int i = 0; i < 3000 && !_c.Counted; i++) await Frame();
        int had = _g.EmptyNow; var homes = _c.Buildings.Values.Where(b => b.Civic == null && !b.Fixed && b.State == BuildState.Active).ToList(); var mid = homes.OrderByDescending(b => homes.Count(x => x.Center.DistanceTo(b.Center) < 90)).First().Center; var gone = homes.Where(b => b.Center.DistanceTo(mid) < 90).Concat(homes.Where((_, i) => i % 400 == 0)).Distinct().ToList();
        foreach (var b in gone) _c.GiveUp(b);
        Check("all counted", _g.EmptyNow == had + gone.Count, $"{_g.EmptyNow} of {had + gone.Count}"); _g.HoldHour = 13; _g.Rig.Focus = new Vector3(mid.X, gone[0].Y, mid.Y); _g.Rig.Pitch = 0.8f;
        foreach (var (name, dist) in new[] { ("close", 420f), ("town", 5200f) }) { _g.Rig.Dist = dist; _g.SetView(DataView.None); await Wait(140); Shot($"empty {name} normal"); _g.SetView(DataView.Empty); await Wait(140); Shot($"empty {name} map"); Check($"numbers {name}", _emptySum() == _g.EmptyNow, $"{_emptySum()} in {_g.EmptyClusters.Count} clusters"); }
        _g.SetView(DataView.None);
        int _emptySum() => _g.EmptyClusters.Sum(x => x.n);
    }
}