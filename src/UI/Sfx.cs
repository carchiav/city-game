using System;
using System.Collections.Generic;
using Godot;

namespace CityGame;

/// <summary>Short interface sounds made in code, so the game ships no audio files.</summary>
public static class Sfx
{
    static readonly Dictionary<string, AudioStreamWav> _s = new(); static readonly List<AudioStreamPlayer> _p = new(); static int _next; public static float Volume = 0.6f;
    const int Rate = 44100;

    public static void Init(Node root)
    {
        for (int i = 0; i < 6; i++) { var a = new AudioStreamPlayer(); root.AddChild(a); _p.Add(a); }
        _s["click"] = Make(0.05f, (t, r) => MathF.Sin(t * 5200) * MathF.Exp(-t * 90) * 0.35f);
        _s["zone"] = Make(0.12f, (t, r) => (MathF.Sin(t * 3300) + 0.5f * MathF.Sin(t * 4950)) * MathF.Exp(-t * 38) * 0.22f);
        _s["deny"] = Make(0.20f, (t, r) => MathF.Sign(MathF.Sin(t * 880)) * MathF.Exp(-t * 16) * 0.10f);
        float lp = 0; _s["road"] = Make(0.42f, (t, r) => { lp += (r - lp) * 0.12f; return (lp * 1.7f * MathF.Exp(-t * 9) + MathF.Sin(t * 420) * MathF.Exp(-t * 26) * 0.5f) * 0.55f; });
        float lq = 0; _s["build"] = Make(0.6f, (t, r) => { lq += (r - lq) * 0.2f; float k = t % 0.16f; return (lq * MathF.Exp(-k * 45) + MathF.Sin(t * 700) * MathF.Exp(-k * 60) * 0.3f) * 0.5f * MathF.Exp(-t * 3); });
        float lb = 0; _s["bulldoze"] = Make(0.7f, (t, r) => { lb += (r - lb) * 0.07f; return lb * 2.4f * MathF.Exp(-t * 5) * 0.7f; });
        _s["news"] = Make(0.5f, (t, r) => (MathF.Sin(t * 4147) + (t > 0.09f ? MathF.Sin(t * 5529) : 0)) * MathF.Exp(-t * 8) * 0.11f);
        float lr = 0, lr2 = 0; _s["rumble"] = Make(9f, (t, r) => { lr += (r - lr) * 0.012f; lr2 += (lr - lr2) * 0.03f; return Math.Clamp(lr2 * 16, -0.9f, 0.9f) * Math.Min(1, t * 1.4f) * MathF.Exp(-t * 0.30f) * (0.8f + 0.2f * MathF.Sin(t * 23)); });
        _s["cash"] = Make(0.3f, (t, r) => (MathF.Sin(t * 9400) + MathF.Sin(t * 12500)) * MathF.Exp(-t * 17) * 0.12f);
    }

    static AudioStreamWav Make(float len, Func<float, float, float> f)
    {
        int n = (int)(len * Rate); var d = new byte[n * 2]; var rng = new Random(7);
        for (int i = 0; i < n; i++) { float t = i / (float)Rate, v = f(t, (float)rng.NextDouble() * 2 - 1) * Math.Min(1, (n - i) / 400f); short s = (short)(Math.Clamp(v, -1, 1) * 32000); d[i * 2] = (byte)s; d[i * 2 + 1] = (byte)(s >> 8); }
        return new AudioStreamWav { Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = Rate, Data = d };
    }

    public static void Play(string name)
    {
        if (_p.Count == 0 || Volume <= 0.01f || !_s.TryGetValue(name, out var s)) return; var a = _p[_next++ % _p.Count];
        if (!GodotObject.IsInstanceValid(a)) return; a.Stream = s; a.VolumeDb = Mathf.LinearToDb(Volume); a.PitchScale = 0.96f + 0.08f * (float)Random.Shared.NextDouble(); a.Play();
    }
}
