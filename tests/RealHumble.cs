using System.Linq;

namespace CityGame;

public partial class RealCity
{
    /// <summary>
    /// The map says how large a house is, wealth comes from its neighborhood; neither knows the freeway next door. Where smoke, noise and the way to work leave a home less than people of its means would
    /// live with, people with less move in, as anywhere: in the game itself nobody would have built the dearer one there. Without this 17,000 homes beside freeways and busy streets were given up in a month.
    /// Asks the same score as the game, so it needs a counted day behind it.
    /// </summary>
    void Humbler()
    {
        int n = 0, to1 = 0, poor = 0; foreach (var b in _c.Buildings.Values.ToArray())
        {
            if (!b.IsHome || b.Fixed || b.Edge == null || b.State != BuildState.Active) continue; float now = _c.Score(b.Dev, b.Center, b.Edge); if (now >= 0.36f) continue;
            var best = b.Dev; float most = now; for (var d = b.Dev; d > Dev.R1;) { d--; if (d == Dev.R1 && b.Look == Look.Mansion) break; float s = _c.Score(d, b.Center, b.Edge); if (s > most + 0.03f) { most = s; best = d; } if (most >= 0.45f) break; }
            if (most < 0.26f) poor++; if (best == b.Dev) continue; b.Dev = best; b.Spec = b.Spec with { Wealth = (byte)Lots.WealthOf(best) }; b.Desirability = most; b.Unhappy = 0; n++; if (best == Dev.R1) to1++;
        }
        Say($"{n} homes beside smoke and noise or far from work went to people with less, {to1} of them to the lowest income; {poor} spots nobody likes");
    }
    /// <summary>The same for a finished city.</summary>
    void HumblerNow() { for (int k = 0; k < 2; k++) { for (int d = 0; d < 4; d++) { _c.StepDay(); while (_c.Current is { } l) _c.Answer(l, 0); } _c.TrafficNow(); _c.TrafficDone(); Humbler(); } }
}
