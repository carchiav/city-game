using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace CityGame;

/// <summary>Measures shadow shimmer: a still camera over a still town while the sun moves. Back-and-forth changes count, steady changes do not.</summary>
public partial class Dance : Node3D
{
    Game _g; SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    const int GW = 800, GH = 450;
    byte[] Grab() { var i = GetViewport().GetTexture().GetImage(); i.Resize(GW, GH, Image.Interpolation.Bilinear); i.Convert(Image.Format.L8); return i.GetData(); }

    async Task Measure(string name, float hoursPerSecond, float wind)
    {
        // 24 pictures over 6 seconds of play. For each point: how far it travelled beyond the straight way from first to last.
        const int N = 24; float h0 = 9.4f; _g.HoldHour = h0; EnvShared.Speed = wind; for (int k = 0; k < 40; k++) await Frame(); var f = new byte[N][];
        for (int k = 0; k < N; k++) { _g.HoldHour = h0 + hoursPerSecond * 0.25f * k; await Frame(); await Frame(); await Frame(); f[k] = Grab(); }
        double sum = 0; int wild = 0; for (int q = 0; q < GW * GH; q++) { int way = 0; for (int k = 1; k < N; k++) way += Math.Abs(f[k][q] - f[k - 1][q]); int extra = way - Math.Abs(f[N - 1][q] - f[0][q]); sum += extra; if (extra > 40) wild++; }
        if (hoursPerSecond > 0 && ShotRig.Arg("out") != "")
        {
            string o = ShotRig.Arg("out"); System.IO.Directory.CreateDirectory(o); var map = new byte[GW * GH]; for (int q = 0; q < map.Length; q++) { int way = 0; for (int k = 1; k < N; k++) way += Math.Abs(f[k][q] - f[k - 1][q]); map[q] = (byte)Math.Min(255, way - Math.Abs(f[N - 1][q] - f[0][q])); }
            string s0 = name.Split(",")[0]; Image.CreateFromData(GW, GH, false, Image.Format.L8, map).SavePng(System.IO.Path.Combine(o, s0 + " map.png")); for (int k = 10; k < 13; k++) Image.CreateFromData(GW, GH, false, Image.Format.L8, f[k]).SavePng(System.IO.Path.Combine(o, $"{s0} f{k}.png")); GD.Print("    mean light " + string.Join(" ", f.Select(z => (z.Sum(v => (long)v) / (double)z.Length).ToString("0"))));
        }
        GD.Print($"  {name,-34} dancing points {100.0 * wild / (GW * GH),6:0.00}%   average extra change {sum / (GW * GH),6:0.00}   {1000 / Math.Max(1, Engine.GetFramesPerSecond()):0.0} ms");
    }

    public override async void _Ready()
    {
        DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed); DisplayServer.WindowSetSize(new Vector2I(1600, 900)); Game.TestCity = CityGame.Show.Make; _g = new Game(); AddChild(_g);
        while (_g.Life == null || _g.Busy) await Frame(); while (_g.Blds.Waiting > 0) await Frame(); var c = _g.City; while (c.Current is { } l) c.Answer(l, 0); _g.Hud.CloseWindow(); _g.Hud.Visible = false; c.Paused = true; _g.HoldHour = 10.5f; _g.Life.ProcessMode = ProcessModeEnum.Disabled;
        string set = ShotRig.Arg("set"); if (ShotRig.Arg("preset") != "") { Gfx.Set((GfxPreset)int.Parse(ShotRig.Arg("preset"))); for (int k = 0; k < 20; k++) await Frame(); } if (ShotRig.Arg("atlas") != "") RenderingServer.DirectionalShadowAtlasSetSize(int.Parse(ShotRig.Arg("atlas")), true); if (ShotRig.Arg("soft") != "") RenderingServer.DirectionalSoftShadowFilterSetQuality((RenderingServer.ShadowQuality)int.Parse(ShotRig.Arg("soft"))); if (ShotRig.Arg("blur") != "") _g.Sky.Sun.ShadowBlur = ShotRig.Arg("blur").ToFloat();
        GD.Print($"shadows {Gfx.Preset} {set}"); string onlyD = ShotRig.Arg("view"); foreach (var (n, d, pitch) in new[] { ("far", 1150f, 0.62f), ("middle", 420f, 0.6f), ("near", 150f, 0.5f), ("street", 60f, 0.3f) })
        {
            if (onlyD != "" && onlyD != n) continue; _g.Rig.Focus = new Vector3(CityGame.Show.At.X + 420, 0, CityGame.Show.At.Y - (d < 100 ? 0 : 120)); _g.Rig.Dist = d; _g.Rig.Pitch = pitch; _g.Rig.Yaw = d < 100 ? 1.52f : 0.6f; _g.Rig.Jump(); for (int k = 0; k < 30; k++) await Frame();
            if (ShotRig.Arg("try") != "")
            {
                var sun = _g.Sky.Sun; float b0 = sun.ShadowBias; foreach (var (cn, bits16, size, bias, nb, q) in new[] { ("b0.2 n2", true, 2048, 0.2f, 2f, 1), ("b0.4 n2", true, 2048, 0.4f, 2f, 1), ("b0.8 n2", true, 2048, 0.8f, 2f, 1), ("b0.4 n4", true, 2048, 0.4f, 4f, 1), ("b0.2 n2 4096", true, 4096, 0.2f, 2f, 1), ("b0.4 n2 4096", true, 4096, 0.4f, 2f, 1), ("b0.4 n3 4096 soft", true, 4096, 0.4f, 3f, 2) })
                {
                    RenderingServer.DirectionalShadowAtlasSetSize(size, bits16); sun.ShadowBias = bias; sun.ShadowNormalBias = nb; RenderingServer.DirectionalSoftShadowFilterSetQuality((RenderingServer.ShadowQuality)q); await Measure($"{n}, {cn}", 0.022f, 0); System.IO.Directory.CreateDirectory(ShotRig.Arg("out")); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(ShotRig.Arg("out"), $"{n} {cn}.png"));
                }
                continue;
            }
            await Measure($"{n}, nothing moves", 0, 0); await Measure($"{n}, sun moves", 0.022f, 0); if (ShotRig.Arg("wind") != "") await Measure($"{n}, only wind", 0, 1);
            if (ShotRig.Arg("out") != "") { System.IO.Directory.CreateDirectory(ShotRig.Arg("out")); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(ShotRig.Arg("out"), n + ".png")); }
        }
        GetTree().Quit();
    }
}