using System;
using Godot;

namespace CityGame;

// A sign over a street in the hand: point at a street, click.
public sealed partial class AssetTool
{
    /// <summary>Shows and picks the signs. Set by the game.</summary>
    public SignView Signs; RoadEdge _signOn; float _signAt; string _signSays = "";
    bool Street => What == Kind.Building && Special.Of(Look) is { Street: true };

    void HoverSign(Vector2 p)
    {
        _ok = true; _p = p; _signOn = _c.Net.Nearest(p, 34, out float s, e => !e.T.IsPath && !e.T.IsSubway); _cost = _c.Free ? 0 : _c.SignCost(Look); if (_signOn == null) { _why = _c.HasUnique(Look) ? "Your city has this one already. There is only one of each" : "Point at a street"; Signs?.Ghost(null, 0, Look, "", false); return; }
        _signAt = City.SignSpot(_signOn, s); _signSays = _c.SignWords(_signOn, Look); _why = _c.WhyNoSign(_signOn, _signAt, Look) ?? (!_c.Free && _c.Purse < _cost ? "Not enough money" : null); Signs?.Ghost(_signOn, _signAt, Look, _signSays, _why == null);
    }
    void ClickSign()
    {
        if (!_ok) return; if (_why == null && _signOn != null) _why = _c.AddSign(_signOn, _signAt, Look); if (_why != null || _signOn == null) { Say(_why ?? "Point at a street", 2); Sfx.Play("deny"); return; } Sfx.Play("build"); Signs?.Ghost(null, 0, Look, "", false);
    }
    void DrawSign(Overlay o)
    {
        if (!_ok) return; float y = Math.Max(_c.Hf.Sample(_p.X, _p.Y), 0) + 1; var bad = new Color(1f, 0.42f, 0.34f); if (_signOn is { } e) { float w = e.T.Half; var a = e.Pos(_signAt, -w) + Vector3.Up * 0.3f; var b = e.Pos(_signAt, w) + Vector3.Up * 0.3f; o.Line3(a, b, _why == null ? new Color(0.72f, 0.62f, 1f) : bad, 2); y = a.Y + 1; }
        o.Label(new Vector3(_p.X, y, _p.Y), _why == "Not enough money" ? $"Not enough money: {City.Usd(_cost)}" : _why ?? $"{(_c.Free ? "" : City.Usd(_cost) + "    ")}{(_signSays != "" ? _signSays : Special.Of(Look).Name)}", _why == null ? Colors.White : bad, new Vector2(18, -26));
    }
}
