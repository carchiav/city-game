using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>
/// How far from the place the player looks at the driving cars reach before FarCars takes over, and what that costs. --city file, --at x,z;x,z, --caps 0,2200,3200 (cars beyond the streets, 0 as it is), --hour 17, --dist 420, --preset 3, --secs 6 each, --out folder for a picture of each
/// </summary>
public partial class TrafficEdge : Node3D
{
    Game _g; City _c; static float Num(string k, string d) => float.Parse(ShotRig.Arg(k, d), System.Globalization.CultureInfo.InvariantCulture); SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    public override async void _Ready() { try { await All(); } catch (Exception e) { GD.Print("BAD  stopped: " + e); } GD.Print("TRAFFIC EDGE DONE"); GetTree().Quit(); }
    static double Total() { double s = 0; for (int i = 0; i < Life.Laps.Length; i++) if (i != 8) s += Life.Laps[i]; return s; }
    /// <summary>Which share of the cars within 1.5 miles stand on roads that nobody draws, and how many cars the whole city has at this hour.</summary>
    string Lacking(Vector2 at)
    {
        float all = 0; foreach (var e in _c.Net.Edges.Values) if (!e.T.IsPath) for (int w = 0; w < (e.T.OneWay ? 1 : 2); w++) { var (a, b, c) = Life.OnRoad(e, w, _c.Hour); all += a + b + c; }
        var drawn = _g.Far.Roads(); float want = 0, bare = 0; foreach (var e in _c.Net.Edges.Values) { if (e.T.IsPath || e.Length < 8) continue; float d = e.C.At(e.Length / 2).DistanceTo(at); if (d > 2414 || d < (e.T.Fast ? Life.FreewayReal : _g.Life.Real)) continue; float n = 0; for (int w = 0; w < (e.T.OneWay ? 1 : 2); w++) { var (a, b, _) = Life.OnRoad(e, w, _c.Hour); n += a + b; } if (n < 2) continue; want += n; if (!drawn.Contains(e.Id)) bare += n; }
        return $"{all:0} cars in the whole city; beyond the driving ones and within 1.5 miles {want:0}, {bare:0} of them on roads that stay empty";
    }
    async Task All()
    {
        string file = ShotRig.Arg("city"), dir = ShotRig.Arg("out", ""); if (dir != "") { System.IO.Directory.CreateDirectory(dir); DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.NoFocus, true); DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1920, 1080)); }
        FarCars.Note = true; Engine.MaxFps = 60; Game.TestCity = () => SaveGame.Load(file); _g = new Game(); AddChild(_g); while (_g.Life == null || _g.Busy) await Frame(); Gfx.Set((GfxPreset)(int)Num("preset", "3")); _c = _g.City; while (_c.Current is { } m) _c.Answer(m, 0); _c.Paused = false; _c.Speed = 1; if (dir != "") _g.Hud.Visible = false;
        if (dir != "" && ShotRig.Arg("early", "") == "1") { ulong s0 = Time.GetTicksMsec(); int k = 0; foreach (int ms in new[] { 0, 60, 150, 300, 500, 800, 1200, 1700, 2300, 3000, 4000, 5500 }) { while (Time.GetTicksMsec() - s0 < (ulong)ms) await Frame(); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); var im = GetViewport().GetTexture().GetImage(); im.Resize(960, 540); im.SavePng($"{dir}/early{k++:00}.png"); GD.Print($"EARLY {k - 1}: {Time.GetTicksMsec() - s0} ms after opening, counted {_c.Counted}, {_g.Life.Cars.Count} cars, streets to {_g.Life.Real:0}, freeways to {Life.FreewayReal:0}, {_g.Far.Shown} far cars, {_g.Blds.Waiting} buildings to draw"); } }
        for (int i = 0; i < 3000 && !_c.Counted; i++) await Frame(); if (ShotRig.Arg("hour", "") != "") { _c.SetHour(Num("hour", "17")); _c.WarmUp(); }
        int shot = 0; foreach (string a in ShotRig.Arg("at", "4930,9700").Split(';')) foreach (string cap in ShotRig.Arg("caps", "0,2200,3200").Split(','))
        {
            if (ShotRig.Arg("near", "") != "") { FarCars.Near = Num("near", "0"); _g.Life.Visible = false; } FarCars.OldOrder = ShotRig.Arg("old", "") == "1"; Life.MoreFreeway = int.Parse(cap); var q = a.Split(',').Select(s => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); _g.Rig.Focus = new Vector3(q[0], _c.Hf.Sample(q[0], q[1]), q[1]); _g.Rig.Dist = Num("dist", "420"); _g.Rig.Pitch = Num("pitch", "0.32"); _g.Rig.Yaw = Num("yaw", "0.1"); _g.Rig.Jump(); _g.Life.Clear();
            ulong t0 = Time.GetTicksMsec(); float secs = Num("secs", "6"); while (Time.GetTicksMsec() - t0 < secs * 600) { await Frame(); while (_c.Current is { } m) _c.Answer(m, 0); } var ms = new List<double>(); double free = 0; t0 = Time.GetTicksMsec();
            while (Time.GetTicksMsec() - t0 < secs * 400) { double was = Total(), f = Life.Laps[11]; await Frame(); while (_c.Current is { } m) _c.Answer(m, 0); ms.Add(Total() - was); free += Life.Laps[11] - f; } ms.Sort(); var s = _g.Life.FreewayState;
            GD.Print($"EDGE {a}, hour {_c.Hour:0.0}, {Gfx.Preset}, at most {(cap == "0" ? "as it is" : cap)}: freeways to {Life.FreewayReal:0} m (loaded {s.radius:0}, {s.beyond} cars beyond the streets, {s.waiting} of {s.roads} wait), streets to {_g.Life.Real:0} m, {_g.Life.Cars.Count} cars; Life {ms.Average():0.0} ms a frame, 99% {ms[(int)(ms.Count * 0.99f)]:0.0}, freeways {free / ms.Count:0.00}; {_g.Far?.Shown ?? 0} far cars, every road has its own up to {_g.Far?.Full ?? 0:0} m; {Lacking(new Vector2(q[0], q[1]))}");
            if (dir != "") { await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng($"{dir}/edge{shot++}.png"); }
        }
        Life.MoreFreeway = 0;
    }
}